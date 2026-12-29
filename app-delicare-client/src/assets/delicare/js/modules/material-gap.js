/* MH-1.2 (D-217 a, b): tab "Nguyên liệu" dùng chung cho Đăng ký suất tuần (chi tiết tuần) và Đơn hàng theo ngày.
 * Một nguồn số với Mua hàng: PurchasePlan/GetMaterialShortage (máy chủ luôn tính lũy kế từ ngày mai → cùng nguyên liệu × ngày, số thiếu ở tuần = ở ngày).
 * Tải riêng (không làm chậm tab số suất): APP.materialGap.load(from, to) → dải báo "Thiếu n nguyên liệu" + bảng. Nút Lập phiếu mua theo quyền Thêm Mua hàng. */
(function () {
  const esc = s => String(s == null ? '' : s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const U = window.UTIL, q = v => U.num(Math.round((Number(v) || 0) * 100) / 100, 2);
  const dm = d => { const s = String(d || '').slice(0, 10); return s ? s.slice(8, 10) + '/' + s.slice(5, 7) : ''; };
  const WD = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
  const dl = d => { const s = String(d || '').slice(0, 10); const w = s ? WD[new Date(s + 'T00:00:00').getDay()] : ''; return (w ? w + ' ' : '') + dm(s); };
  const cache = {};
  const open = new Set();

  function load(from, to, force) {
    const key = from + '|' + to + '|' + (window.Store.ctx.branch || '');
    const c = cache[key];
    if (!force && c && Date.now() - c.at < 60000) return Promise.resolve(c.data);
    return window.Store.query('PurchasePlan/GetMaterialShortage', { FromDate: from, ToDate: to }).then(x => {
      const data = x.ok && x.data ? x.data : { error: x.message || 'Không tải được nguyên liệu' };
      if (x.ok) cache[key] = { at: Date.now(), data };
      return data;
    });
  }
  // OW-PM-1: chỉ ô còn lập phiếu được (chưa quá giờ chốt) – ô đã có phiếu chờ duyệt phủ máy chủ đã trả thiếu = 0.
  const cells = d => (d.listItem || []).flatMap(i => (i.listDay || []).filter(c => c.short > 0 && !c.isLate).map(c => i.ingredientId + '|' + String(c.date).slice(0, 10)));
  /** OW-PM-1: phần đã lên phiếu chờ duyệt (bấm số phiếu mở phiếu) và phần quá giờ chốt – nêu riêng, không gộp vào "Thiếu". */
  const slipLinks = d => (d.listPendingSlip || []).slice(0, 3).map(p => `<a href="#/scm-purchase?pm=${encodeURIComponent(p.id)}">${esc(p.number || 'phiếu')}</a>`).join(', ') + ((d.listPendingSlip || []).length > 3 ? ` và ${U.num(d.listPendingSlip.length - 3)} phiếu khác` : '');
  const pendingText = d => d.pendingCount > 0 ? `${U.num(d.pendingCount)} nguyên liệu đã lên phiếu mua chờ duyệt${(d.listPendingSlip || []).length ? ': ' + slipLinks(d) : ''}.` : '';
  const lateText = d => d.lateShortCount > 0 ? `${U.num(d.lateShortCount)} nguyên liệu thiếu ở ngày đã quá giờ chốt đặt NCC (${esc(d.cutoffTime || '20:00')} hôm trước) – không lập phiếu được nữa, báo Mua hàng mua gấp.` : '';
  const slipBtn = (d, label) => d.canCreateSlip && d.shortCount ? `<button class="btn primary" data-mgslip>${esc(label || `Lập phiếu mua (${U.num(d.shortCount)} nguyên liệu)`)}</button>` : '';

  /** Dải báo ở tab số suất (OW-PM-1): còn thiếu lập phiếu được → cam + nút Lập phiếu mua; chỉ còn phần chờ duyệt → xanh dương, không nút;
   *  chỉ còn phần quá giờ chốt → cam, không nút; đủ → xanh. Phần chờ duyệt / quá giờ luôn ghi riêng. */
  function band(d, note, compact) {
    if (!d || d.error) return d && d.error ? `<div class="notice warn mg-band"><div>${esc(d.error)}</div></div>` : '';
    if (!(d.listItem || []).length) return '';
    // KHT-FIX-1 (D-228 t): nhúng trong Kế hoạch tuần – một hàng, chỉ khi có việc (thiếu / chờ duyệt / quá giờ chốt); đủ thì không hiện.
    if (compact) {
      if (!d.shortCount && !d.pendingCount && !d.lateShortCount) return '';
      const bits = [d.shortCount ? `<b>Thiếu ${U.num(d.shortCount)} nguyên liệu</b>${d.shortAmount > 0 ? ' · ước tính ' + U.money(d.shortAmount) : ''}` : '', d.pendingCount ? `${d.shortCount ? '' : '<b>'}${U.num(d.pendingCount)} nguyên liệu đã lên phiếu mua chờ duyệt${d.shortCount ? '' : '</b>'}${(d.listPendingSlip || []).length ? ': ' + slipLinks(d) : ''}` : '', d.lateShortCount ? `<span class="bad">${U.num(d.lateShortCount)} nguyên liệu thiếu đã quá giờ chốt đặt NCC</span>` : ''].filter(Boolean);
      return `<div class="mg-line ${d.shortCount || d.lateShortCount ? 'warn' : 'info'}"><span class="mg-lt">${bits.join(' · ')}</span><button class="btn sm" data-mgtab>Xem nguyên liệu</button>${slipBtn(d, 'Lập phiếu mua').replace('class="btn primary"', 'class="btn sm primary"')}</div>`;
    }
    const extra = [pendingText(d), lateText(d)].filter(Boolean).map(t => `<div class="small mg-x" style="margin-top:4px">${t}</div>`).join('');
    if (!d.shortCount && d.lateShortCount) return `<div class="notice warn mg-band"><div style="flex:1"><b>Không còn nguyên liệu nào lập phiếu được</b>${extra}</div><span class="row-flex" style="gap:8px"><button class="btn" data-mgtab>Xem nguyên liệu</button></span></div>`;
    if (!d.shortCount && d.pendingCount) return `<div class="notice info mg-band"><div style="flex:1"><b>Đã lên phiếu mua đủ phần thiếu – chờ duyệt</b>${extra}</div><span class="row-flex" style="gap:8px"><button class="btn" data-mgtab>Xem nguyên liệu</button></span></div>`;
    if (!d.shortCount) return `<div class="notice ok mg-band"><div><b>Đủ nguyên liệu</b> theo số suất hiện tại.${note ? ' ' + esc(note) : ''}</div></div>`;
    const un = d.uncertainAmount > 0 ? ` · trong đó ${U.money(d.uncertainAmount)} theo số khách chưa xác nhận` : '';
    return `<div class="notice warn mg-band"><div style="flex:1"><b>Thiếu ${U.num(d.shortCount)} nguyên liệu</b>${d.shortAmount > 0 ? ` · ước tính ${U.money(d.shortAmount)}${un}` : ''}.
      <span class="small muted">Tính từ thực đơn, số suất và công thức, đã trừ tồn kho, đơn mua đang về và phiếu mua chờ duyệt.${note ? ' ' + esc(note) : ''}</span>${extra}</div>
      <span class="row-flex" style="gap:8px"><button class="btn" data-mgtab>Xem nguyên liệu</button>${slipBtn(d, 'Lập phiếu mua')}</span></div>`;
  }

  function useText(u, unit) {
    const per = Number(u.perPortion) || 0, small = unit === 'kg' ? [per * 1000, 'g'] : unit === 'lít' || unit === 'l' ? [per * 1000, 'ml'] : [per, unit || ''];
    return `${esc(u.dishName || 'Món')}: ${U.num(u.portions)} suất × ${U.num(Math.round(small[0] * 100) / 100, 2)} ${esc(small[1])} = ${q(u.quantity)} ${esc(unit || '')}`;
  }

  /** Bảng tab Nguyên liệu. */
  function table(d) {
    if (!d) return '<div class="muted small mg-pad">Đang tính nguyên liệu…</div>';
    if (d.error) return `<div class="notice warn"><div>${esc(d.error)}</div></div>`;
    const list = d.listItem || [];
    const past = (d.listPastDay || []).length ? `<div class="small muted mg-pad">Ngày đã qua / hôm nay chỉ để xem số suất, không tính thiếu nguyên liệu.</div>` : '';
    // Nhu cầu chỉ tính 31 ngày tới: tuần xa hơn (hoặc vắt qua mốc) phải nói rõ, không để hiểu là chưa có thực đơn.
    const lim = d.today ? new Date(String(d.today).slice(0, 10) + 'T00:00:00') : new Date(); lim.setDate(lim.getDate() + 31);
    const limS = `${lim.getFullYear()}-${String(lim.getMonth() + 1).padStart(2, '0')}-${String(lim.getDate()).padStart(2, '0')}`, to = String(d.toDate || '').slice(0, 10), fr = String(d.fromDate || '').slice(0, 10);
    if (!list.length && fr > limS) return '<div class="empty">Nguyên liệu chỉ tính trong 31 ngày tới (đến ' + dm(limS) + '). Tuần này xa hơn, đến gần ngày sẽ có số cần mua.</div>';
    const far = to > limS ? `<div class="notice info mg-pad"><div>Nguyên liệu chỉ tính đến ${dm(limS)} (31 ngày tới); các ngày sau đó chưa tính.</div></div>` : '';
    if (!list.length) return past + far + '<div class="empty">Chưa có nhu cầu nguyên liệu trong kỳ này (chưa có thực đơn hoặc số suất).</div>';
    const rows = list.map(i => {
      const k = i.ingredientId, on = open.has(k), u = esc(i.unitName || '');
      const short = i.short > 0 ? `<b class="mg-short">${q(i.short)} ${u}</b>` : i.surplus > 0 ? `<span class="badge purple">dư ${q(i.surplus)}</span>` : '<span class="badge green">Đủ</span>';
      const note = i.uncertain > 0 ? `<span class="badge orange">${q(i.uncertain)} ${u} theo khách chưa xác nhận</span>`
        : i.surplus > 0 ? '<span class="small muted">Nhiều hơn nhu cầu, xem lại ở Mua hàng</span>' : i.pending > 0 ? `<span class="small muted">${q(i.pending)} ${u} đang chờ duyệt</span>` : '';
      let h = `<tr class="${on ? 'mg-on' : ''}"><td><button type="button" class="mg-tog" data-mgtog="${k}" aria-expanded="${on}">${on ? '▾' : '▸'} <b>${esc(i.ingredientName || '')}</b></button>`
        + `${i.supplierName ? `<div class="small muted">${esc(i.supplierName)}</div>` : ''}${i.portionWarning ? `<div class="small bad">⚠ ${esc(i.portionWarning)}</div>` : ''}</td>`
        + `<td class="num" data-l="Cần">${q(i.need)} ${u}</td><td class="num" data-l="Tồn dùng được">${q(i.available)}</td><td class="num" data-l="Đơn mua đang về">${q(i.incoming)}</td>`
        + `<td class="num" data-l="Thiếu">${short}</td><td data-l="Ghi chú">${note}</td></tr>`;
      if (on) h += (i.listDay || []).filter(c => c.need > 0 || c.incoming > 0 || c.short > 0).map(c => `<tr class="mg-sub"><td colspan="2"><b>${dl(c.date)}</b>`
        + `<div class="small muted">${(c.listUse || []).map(x => useText(x, i.unitName)).join('<br>') || `Cần ${q(c.need)} ${u}`}</div></td>`
        + `<td></td><td class="num" data-l="Đang về">${q(c.incoming)}</td><td class="num" data-l="Thiếu">${c.short > 0 ? q(c.short) : c.surplus > 0 ? 'dư ' + q(c.surplus) : '0'}</td><td>${c.short > 0 && c.isLate ? '<span class="badge orange">quá giờ chốt</span>' : c.pending > 0 ? `<span class="small muted">${q(c.pending)} chờ duyệt</span>` : ''}</td></tr>`).join('');
      return h;
    }).join('');
    return past + far + `<div class="table-wrap"><table class="table dc-table mg-table"><thead><tr><th>Nguyên liệu</th><th class="num">Cần</th><th class="num">Tồn dùng được</th><th class="num">Đơn mua đang về</th><th class="num">Thiếu</th><th>Ghi chú</th></tr></thead><tbody>${rows}</tbody></table></div>`
      + `<div class="mg-foot"><span class="small muted">Tồn dùng được = tồn kho trừ mức an toàn và phần đã cần cho các ngày trước. Đơn mua quá ngày hẹn chưa giao không tính là đang về.</span>${slipBtn(d)}</div>`;
  }

  /** Gắn sự kiện: mở dòng, Lập phiếu mua, nút "Xem nguyên liệu" ở dải báo (onTab). */
  function bind(root, d, redraw, onTab) {
    if (!root) return;
    root.querySelectorAll('[data-mgtog]').forEach(b => b.onclick = () => { const k = b.dataset.mgtog; open.has(k) ? open.delete(k) : open.add(k); redraw(); });
    root.querySelectorAll('[data-mgslip]').forEach(b => b.onclick = () => {
      const c = cells(d);
      if (!c.length) return window.UI.toast('Không còn ô thiếu lập phiếu được (đã lên phiếu chờ duyệt hoặc quá giờ chốt)', 'warn');
      // OW-PM-1: gửi kèm kỳ đang xem → cột ngày của trang Lập phiếu = đúng tuần / ngày này (máy chủ mở rộng nếu ô nằm ngoài).
      const from = String(d.fromDate).slice(0, 10), to = String(d.toDate).slice(0, 10);
      window.APP.go('scm-purchase?view=new&src=' + (from === to ? 'day' : 'week') + '&from=' + from + '&to=' + to + '&cells=' + encodeURIComponent(c.join(',')));
    });
    if (onTab) root.querySelectorAll('[data-mgtab]').forEach(b => b.onclick = onTab);
  }
  const tabLabel = d => d && !d.error && (d.shortCount || d.lateShortCount) ? `<span class="dl-c w">thiếu ${U.num((d.shortCount || 0) + (d.lateShortCount || 0))}</span>` : '';

  window.APP.materialGap = { load, band, table, bind, tabLabel };
})();

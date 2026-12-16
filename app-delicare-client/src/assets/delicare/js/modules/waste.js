/* SCB-1.5 (D-161 i – mockup M6 prep-kitchen-store): Điều hành › Hao hụt & nhà cung cấp (#/dash-waste) – chỉ đọc.
 * Thẻ chỉ số (hao hụt sơ chế TB so tháng trước, tiền hao hụt, giao thiếu so phiếu giao NCC, phiếu thiếu số cân), biểu đồ hao hụt sơ chế theo NCC × 6 tháng
 * (chọn nguyên liệu, đường TB chung nét đứt), bảng so NCC theo giá thực sau sơ chế (giá mua ÷ (1 − hao hụt)), cảnh báo lệch TB 30 ngày > ngưỡng, Xuất Excel.
 * SCB-4 (D-161 j, D-162 d): 4 tab – Tổng quan · Chuẩn hao hụt (số liệu đề xuất trung vị ± K × MAD, Mua hàng gửi đề xuất → lãnh đạo duyệt) ·
 * Định mức vs thực xuất (theo nguyên liệu / món) · Kiểm kê & hao hụt (chênh lệch kiểm kê + hủy hàng). Cảnh báo theo dải chuẩn.
 * API: WasteReport/GetDashboard · GetIssueVariance · GetStockLoss · Export · WasteStandard/GetProposal · Propose. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'dash-waste';
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'SCB', grp: 'Điều hành', fn: 'Hao hụt theo khâu và nhà cung cấp, quy ra tiền', id: ID, name: 'Hao hụt & nhà cung cấp', types: ['DB'], table: null, rel: [], st: 'MAPPED', note: '' };
  const st = { month: null, ing: null, tab: 'ov', stage: '', ivFrom: null, ivTo: null, ivBy: 'ing', sel: new Set() };
  const TABS = [['ov', 'Tổng quan'], ['std', 'Chuẩn hao hụt'], ['iv', 'Định mức vs thực xuất'], ['loss', 'Kiểm kê & hao hụt']];
  const day = d => { const x = new Date(d); return `${x.getFullYear()}-${String(x.getMonth() + 1).padStart(2, '0')}-${String(x.getDate()).padStart(2, '0')}`; };
  const signPct = v => (v === null || v === undefined ? '–' : (v > 0 ? '+' : '') + U.num(v, 1) + ' %');
  const pct = v => (v === null || v === undefined ? '–' : U.num(v, 1) + ' %');
  const ym = d => { const x = new Date(d); return `${x.getFullYear()}-${String(x.getMonth() + 1).padStart(2, '0')}-01`; };

  APP.register(ID, (el, f) => {
    f = f || FN[ID];
    const perm = Store.perm(ID), rerender = () => APP.SCREENS[ID](el, f, {});
    const p = APP.params || {};
    if (p.tab && TABS.some(t => t[0] === p.tab) && !st.tabOpened) { st.tab = p.tab; st.tabOpened = true; }
    el.innerHTML = APP.header(f, perm.exp !== false ? `<button class="btn" id="wsExp">${I('export')} Xuất Excel</button>` : '', { noNote: true })
      + `<div class="tabs" role="tablist">${TABS.map(t => `<button class="tab ${st.tab === t[0] ? 'active' : ''}" role="tab" aria-selected="${st.tab === t[0]}" data-wt="${t[0]}">${t[1]}</button>`).join('')}</div>`
      + '<div id="wsBody"><div class="muted small">Đang tải…</div></div>';
    el.querySelectorAll('[data-wt]').forEach(b => b.onclick = () => { st.tab = b.dataset.wt; rerender(); });
    const q = {};
    if (st.month) q.month = st.month;
    if (st.ing) q.ingredientId = st.ing;
    const exp = el.querySelector('#wsExp');
    if (exp) exp.onclick = () => Store.download('WasteReport/Export', q).then(x => { if (x.ok) UI.toast('Đã tải file Excel hao hụt', 'ok'); });
    if (st.tab === 'std') return stdTab(el.querySelector('#wsBody'), perm, rerender);
    if (st.tab === 'iv') return ivTab(el.querySelector('#wsBody'), rerender);
    if (st.tab === 'loss') return lossTab(el.querySelector('#wsBody'), rerender);
    Store.query('WasteReport/GetDashboard', q).then(x => {
      if (!el.isConnected) return;
      const body = el.querySelector('#wsBody'); if (!body) return;   // đã rời màn trước khi tải xong (#content dùng chung) – DMTC-4.13
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được số liệu hao hụt')}</div>`; return; }
      const d = x.data, month = new Date(d.month);
      st.month = ym(d.month);
      const diff = d.prepWastePercent != null && d.prevPrepWastePercent != null ? d.prepWastePercent - d.prevPrepWastePercent : null;
      const prevSub = diff === null ? '' : `${diff > 0 ? '▲' : '▼'} ${U.num(Math.abs(diff), 1)} điểm`;
      const shift = n => { const m = new Date(month); m.setMonth(m.getMonth() + n); st.month = ym(m); rerender(); };
      const now = new Date(), isCur = month.getFullYear() === now.getFullYear() && month.getMonth() === now.getMonth();
      let html = `<div class="row-flex mb" style="gap:8px;flex-wrap:wrap;align-items:center"><button class="btn sm" id="wsPrev" aria-label="Tháng trước">◀</button><b style="font-size:16px">Tháng ${String(month.getMonth() + 1).padStart(2, '0')}/${month.getFullYear()}</b><span class="small muted">đến ${U.date(d.toDate)}</span><button class="btn sm" id="wsNext" aria-label="Tháng sau" ${isCur ? 'disabled' : ''}>▶</button>`
        + (d.prepMode === 'OFF' && !d.prepOrderCount ? '<span class="small muted" style="margin-left:auto">Bản cài chưa bật sơ chế – số hao hụt sơ chế có khi bếp cân sau sơ chế.</span>' : '') + '</div>';
      // KH-TEST-1.4 (D-199 – T2): 4 khâu theo luồng – Nhận hàng · Sơ chế · Nấu · Chia & giao (số đã có ở tab / sổ tương ứng, không tính lại).
      const stages = d.listStage || [];
      if (stages.length) html += `<div class="card panel mb"><div class="spread mb" style="gap:8px;flex-wrap:wrap"><b>Hao hụt theo khâu</b>${d.noRecipeDishCount ? `<span class="tag orange">${U.num(d.noRecipeDishCount)} món chưa có công thức – không vào tỷ lệ Nấu</span>` : ''}</div>
        <div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Khâu (theo thứ tự luồng)</th><th class="num">Tỷ lệ hao hụt</th><th class="num">Lượng</th><th>Cách tính</th><th></th></tr></thead><tbody>${stages.map(s => `<tr><td><b>${esc(s.name)}</b>${s.note ? `<div class="small muted">${esc(s.note)}</div>` : ''}</td><td class="num"><b>${pct(s.percent)}</b>${s.percent < 0 ? '<div class="small warn">xuất ít hơn định mức – kiểm phiếu xuất / ghi dư</div>' : ''}</td><td class="num">${s.quantity != null ? U.num(s.quantity, 1) + ' ' + esc(s.unitName || '') : s.amount ? U.moneyShort(s.amount) : '–'}</td><td class="small muted" style="white-space:normal">${esc(s.basis)}</td><td class="actions">${s.detail === 'iv' || s.detail === 'book' ? `<button class="btn xs" data-wsd="${esc(s.detail)}">Xem chi tiết ›</button>` : ''}</td></tr>`).join('')}</tbody></table></div></div>`;
      html += UI.kpis([
        UI.kpi('Hao hụt sơ chế TB', pct(d.prepWastePercent), prevSub, 'chart', diff > 0 ? 'orange' : 'green'),
        UI.kpi('Tiền hao hụt sơ chế', U.moneyShort(d.prepWasteAmount), `${U.num(d.prepOrderCount)} phiếu`, 'down', 'orange'),
        UI.kpi('Giao thiếu (NCC)', U.moneyShort(d.deliveryShortAmount), d.deliveryShortPercent != null ? pct(d.deliveryShortPercent) : '', 'package', d.deliveryShortAmount > 0 ? 'red' : 'green'),
        UI.kpi('Phiếu chưa cân', U.num(d.missingWeighCount), d.missingWeighCount ? 'cần cân' : 'đủ dữ liệu', 'alert', d.missingWeighCount ? 'red' : 'green', d.missingWeighCount ? 'scm-prep' : null),
      ]);
      // Biểu đồ NCC × tháng
      const opts = (d.listIngredient || []).map(i => `<option value="${esc(i.id)}" ${i.id === d.ingredientId ? 'selected' : ''}>${esc(i.name || '')}</option>`).join('');
      const series = (d.listSeries || []).map(s => ({ name: s.name || 'NCC', values: s.listValue }));
      if (d.overall) series.push({ name: 'TB chung', values: d.overall.listValue, dashed: true, color: '#9AA58C' });
      if (d.standardPercent != null) series.push({ name: 'Chuẩn đã duyệt', values: (d.listMonth || []).map(() => d.standardPercent), dashed: true, color: '#F07825' });
      const chart = d.ingredientId ? UI.chart({ type: 'line', title: d.ingredientName || 'Hao hụt sơ chế', labels: d.listMonth, series, labelHead: 'Tháng', unit: '%' })
        : '<div class="muted small mt">Chưa có phiếu sơ chế đã nhập kho trong 6 tháng.</div>';
      const sup = d.listSupplier || [];
      const supRows = sup.map((r, i) => {
        const first = i === 0 || sup[i - 1].ingredientId !== r.ingredientId;
        const tags = (r.isPreppedPurchase ? ' <span class="tag blue" title="NCC giao sẵn mã đã sơ chế – không qua phiếu sơ chế">mua sơ chế sẵn</span>' : '') + (r.isBest ? ' <span class="tag green">rẻ nhất</span>' : '') + (r.fewSamples ? ' <span class="tag gray" title="Ít phiếu trong tháng – số chưa đủ tin cậy">ít mẫu</span>' : '');
        return `<tr><td>${first ? `<b>${esc(r.ingredientName || '')}</b>` : ''}</td><td>${esc(r.supplierName || '')}${tags}</td><td class="num">${U.num(r.purchasePrice, 0)}</td><td class="num">${pct(r.wastePercent)}</td><td class="num"><b class="${r.isBest ? 'good' : ''}">${U.num(r.realPrice, 0)}</b></td><td class="num">${U.num(r.sampleCount)}</td></tr>`;
      }).join('');
      // Bảng so NCC đặt trước, rộng hết trang (tên NCC dài, 6 cột); biểu đồ bên dưới.
      html += `<div class="card panel mt"><b>So NCC theo giá thực sau sơ chế</b><div class="small muted mb">giá mua ÷ (1 − hao hụt) = tiền mua ÷ kg sau sơ chế · đ / ${esc((sup[0] && sup[0].unitName) || 'kg')} · chỉ phiếu 1 NCC hoặc đo đối chứng${d.mixedOrderCount ? ` (${U.num(d.mixedOrderCount)} phiếu gộp nhiều NCC không dùng để so)` : ''}</div>`
        + (sup.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Nguyên liệu</th><th>Nhà cung cấp</th><th class="num">Giá mua</th><th class="num">Hao hụt</th><th class="num">Giá thực</th><th class="num">Số phiếu</th></tr></thead><tbody>${supRows}</tbody></table></div>`
          : '<div class="muted small">Chưa có phiếu sơ chế đã nhập kho trong tháng.</div>') + '</div>'
        + `<div class="card panel mt"><div class="spread mb" style="gap:8px;flex-wrap:wrap"><div><b>Hao hụt sơ chế theo nhà cung cấp – 6 tháng</b>${d.bandBasis ? `<div class="small muted">Dải bình thường hiện tại: ${pct(d.bandLow)} – ${pct(d.bandHigh)} (${esc(d.bandBasis)})</div>` : ''}</div>${opts ? `<select class="input" id="wsIng" style="max-width:240px" aria-label="Chọn nguyên liệu">${opts}</select>` : ''}</div>${chart}</div>`;
      const al = d.listAlert || [];
      html += `<div class="card panel mt"><b>Cảnh báo bất thường</b> <span class="small muted">ngoài dải bình thường: chuẩn đã duyệt ± K × độ lệch trung vị · chưa có chuẩn → trung vị 60 ngày, hoặc TB 30 ngày ± ${U.num(d.alertDeltaPct, 1)} điểm</span>`
        + (al.length ? `<div class="table-wrap mt"><table class="table dc-table"><thead><tr><th>Khâu</th><th>Ngày</th><th>Nguyên liệu · NCC</th><th>Chi tiết</th><th class="num">Hao hụt</th><th></th></tr></thead><tbody>${al.map((a, i) => `<tr><td>${UI.tag(a.stageName || '', a.stage === 'PREP' ? 'red' : 'orange')}</td><td>${U.date(a.date)}</td><td>${esc(a.ingredientName || '')}<div class="small muted">${esc(a.supplierName || '')}</div></td><td class="small">${esc(a.documentNumber || '')} · ${esc(a.detail || '')}</td><td class="num"><b class="bad">${pct(a.value)}</b>${a.basis ? `<div class="small muted">${esc(a.basis)}</div>` : ''}</td><td class="num"><button class="btn sm" data-al="${i}">Xem phiếu</button></td></tr>`).join('')}</tbody></table></div>`
          : '<div class="small muted mt">Không có bất thường trong tháng.</div>') + '</div>';
      body.innerHTML = html;
      body.querySelector('#wsPrev').onclick = () => shift(-1);
      body.querySelectorAll('[data-wsd]').forEach(b => b.onclick = () => {
        if (b.dataset.wsd === 'book') return APP.go('prod-book?tab=waste');
        const a = new Date(month), z = new Date(a.getFullYear(), a.getMonth() + 1, 0), nowD = new Date();
        st.ivFrom = ym(a); st.ivTo = U.iso(z < nowD ? z : nowD).slice(0, 10); st.tab = 'iv'; rerender();
      });
      body.querySelector('#wsNext').onclick = () => shift(1);
      const sel = body.querySelector('#wsIng');
      if (sel) sel.onchange = () => { st.ing = sel.value; rerender(); };
      body.querySelectorAll('[data-al]').forEach(b => b.onclick = () => {
        const a = al[+b.dataset.al];
        location.hash = APP.href(a.stage === 'DELIVERY' ? 'scm-gr-detail?id=' + encodeURIComponent(a.documentId) : 'scm-prep');
      });
      body.querySelectorAll('[data-go]').forEach(c => c.onclick = () => { location.hash = APP.href(c.dataset.go); });
    });
  });
  // ===== SCB-4.2: Chuẩn hao hụt – số liệu đề xuất (trung vị, độ lệch trung vị) + gửi đề xuất cho lãnh đạo duyệt
  function stdTab(body, perm, rerender) {
    const q = st.stage ? { stage: st.stage } : {};
    Store.query('WasteStandard/GetProposal', q).then(x => {
      if (!body.isConnected) return;
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được số liệu chuẩn hao hụt')}</div>`; return; }
      const d = x.data, rows = d.listRow || [], canAdd = perm.add !== false;
      const keyOf = r => [r.ingredientId, r.supplierId || '', r.stageCode].join('|');
      const pickable = r => canAdd && r.eligible && !r.pending;
      [...st.sel].forEach(k => { if (!rows.some(r => keyOf(r) === k && pickable(r))) st.sel.delete(k); });
      const withStd = rows.filter(r => r.currentPercent != null).length, ready = rows.filter(r => r.eligible && !r.pending).length;
      const chips = [['', 'Tất cả'], ['PREP', 'Sơ chế'], ['DELIVERY', 'Giao']].map(c => `<button class="chip ${st.stage === c[0] ? 'on' : ''}" data-stg="${c[0]}">${c[1]}</button>`).join('');
      const tr = rows.map((r, i) => {
        const k = keyOf(r), on = st.sel.has(k);
        const status = r.pending ? UI.tag('Chờ duyệt', 'orange') : r.eligible ? '' : `<span class="small muted" title="Cần ít nhất ${d.minSamples} phiếu đo">ít phiếu</span>`;
        return `<tr><td>${pickable(r) ? `<input type="checkbox" data-pk="${esc(k)}" ${on ? 'checked' : ''} aria-label="Chọn dòng">` : ''}</td>`
          + `<td><b>${esc(r.ingredientName || '')}</b><div class="small muted">${r.supplierId ? esc(r.supplierName || '') : 'Chung mọi NCC'}</div></td><td>${esc(r.stageName || '')}</td>`
          + `<td class="num">${U.num(r.sampleCount)}</td><td class="num">${pct(r.medianPercent)}<div class="small muted">± ${U.num(r.madPercent, 1)}</div></td>`
          + `<td class="num">${r.currentPercent != null ? `<b>${pct(r.currentPercent)}</b><div class="small muted">từ ${U.date(r.currentFrom)}</div>` : '<span class="muted">chưa có</span>'}</td>`
          + `<td class="num">${pickable(r) ? `<input class="input num" style="width:84px" type="number" min="0" max="99.99" step="0.1" data-pv="${i}" value="${r.suggestedPercent != null ? Math.round(r.suggestedPercent * 10) / 10 : ''}" aria-label="Chuẩn đề xuất (%)">` : pct(r.suggestedPercent)}</td>`
          + `<td class="small">${r.bandLow != null ? `${U.num(r.bandLow, 1)} – ${U.num(r.bandHigh, 1)} %` : '–'}</td><td>${status}</td></tr>`;
      }).join('');
      body.innerHTML = UI.kpis([
        UI.kpi('Khóa có số đo', U.num(rows.length), `${U.date(d.fromDate)} – ${U.date(d.toDate)}`, 'chart', 'green'),
        UI.kpi('Đã có chuẩn', U.num(withStd), rows.length ? Math.round(withStd * 100 / rows.length) + ' %' : '', 'check', 'green'),
        UI.kpi('Đủ phiếu để đề xuất', U.num(ready), `≥ ${d.minSamples} phiếu`, 'plus', ready ? 'orange' : 'green'),
      ])
        + `<div class="card panel mt"><div class="spread mb" style="gap:8px;flex-wrap:wrap"><div><b>Chuẩn hao hụt theo nguyên liệu × NCC × khâu</b><div class="small muted">Đề xuất = trung vị số đo ${U.num((new Date(d.toDate) - new Date(d.fromDate)) / 864e5 + 1)} ngày; dải bình thường = chuẩn ± ${U.num(d.alertK, 0)} × độ lệch trung vị. Mua hàng gửi đề xuất – lãnh đạo duyệt mới áp dụng.</div></div>`
        + `<div class="row-flex" style="gap:6px;flex-wrap:wrap">${chips}${canAdd ? `<button class="btn primary" id="wsPropose" ${st.sel.size ? '' : 'disabled'}>Gửi đề xuất${st.sel.size ? ` (${st.sel.size})` : ''}</button>` : ''}</div></div>`
        + (rows.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>${canAdd ? '<input type="checkbox" id="wsAll" aria-label="Chọn tất cả dòng đủ phiếu">' : ''}</th><th>Nguyên liệu · NCC</th><th>Khâu</th><th class="num">Số phiếu</th><th class="num">Trung vị</th><th class="num">Chuẩn hiện tại</th><th class="num">Đề xuất</th><th>Dải bình thường</th><th></th></tr></thead><tbody>${tr}</tbody></table></div>`
          : '<div class="muted small">Chưa có phiếu sơ chế / phiếu giao có số đo trong kỳ.</div>') + '</div>';
      body.querySelectorAll('[data-stg]').forEach(b => b.onclick = () => { st.stage = b.dataset.stg; rerender(); });
      const btn = body.querySelector('#wsPropose');
      const sync = () => { if (btn) { btn.disabled = !st.sel.size; btn.textContent = 'Gửi đề xuất' + (st.sel.size ? ` (${st.sel.size})` : ''); } };
      body.querySelectorAll('[data-pk]').forEach(c => c.onchange = () => { if (c.checked) st.sel.add(c.dataset.pk); else st.sel.delete(c.dataset.pk); sync(); });
      const all = body.querySelector('#wsAll');
      if (all) all.onchange = () => { body.querySelectorAll('[data-pk]').forEach(c => { c.checked = all.checked; if (all.checked) st.sel.add(c.dataset.pk); else st.sel.delete(c.dataset.pk); }); sync(); };
      if (btn) btn.onclick = () => {
        const lines = [];
        let bad = null;
        rows.forEach((r, i) => {
          if (!st.sel.has(keyOf(r))) return;
          const inp = body.querySelector(`[data-pv="${i}"]`), v = inp ? parseFloat(inp.value) : NaN;
          if (!(v >= 0 && v < 100)) bad = r.ingredientName;
          lines.push({ ingredientId: r.ingredientId, supplierId: r.supplierId || null, stageCode: r.stageCode, standardPercent: v, _r: r });
        });
        if (bad) { UI.toast('Nhập chuẩn từ 0 đến dưới 100 % cho ' + esc(bad || ''), 'err'); return; }
        UI.modal({
          title: 'Gửi đề xuất chuẩn hao hụt', sub: `${lines.length} dòng – lãnh đạo duyệt ở Phê duyệt › Chuẩn hao hụt`, size: 'md',
          body: `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Nguyên liệu · NCC</th><th>Khâu</th><th class="num">Hiện tại</th><th class="num">Đề xuất</th></tr></thead><tbody>${lines.map(l => `<tr><td>${esc(l._r.ingredientName || '')}<div class="small muted">${l._r.supplierId ? esc(l._r.supplierName || '') : 'Chung mọi NCC'}</div></td><td>${esc(l._r.stageName || '')}</td><td class="num">${pct(l._r.currentPercent)}</td><td class="num"><b>${pct(l.standardPercent)}</b></td></tr>`).join('')}</tbody></table></div>`
            + `<div class="grid2 mt"><div class="field"><label>Ngày áp dụng <span class="req">*</span></label><input type="date" class="input" id="wsEff" value="${day(new Date())}" min="${day(new Date())}"></div><div class="field"><label>Ghi chú</label><input class="input" id="wsNote" maxlength="400" placeholder="Lý do / căn cứ"></div></div>`,
          foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="wsSend">Gửi đề xuất</button>',
          onMount: (m, close) => m.querySelector('#wsSend').onclick = () => {
            const eff = m.querySelector('#wsEff').value;
            if (!eff) { UI.toast('Chọn ngày áp dụng', 'err'); return; }
            Store.act('WasteStandard/Propose', { json: { effectiveFrom: eff, note: m.querySelector('#wsNote').value || null, listLine: lines.map(({ _r, ...l }) => l) } }).then(y => {
              if (y.ok) { close(); st.sel.clear(); UI.toast(esc((y.res && y.res.responseMessage) || 'Đã gửi đề xuất'), 'ok'); rerender(); }
            });
          },
        });
      };
    });
  }

  // ===== SCB-4.3: Định mức vs thực xuất
  function ivTab(body, rerender) {
    const q = {};
    if (st.ivFrom) q.fromDate = st.ivFrom;
    if (st.ivTo) q.toDate = st.ivTo;
    Store.query('WasteReport/GetIssueVariance', q).then(x => {
      if (!body.isConnected) return;
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được số liệu định mức')}</div>`; return; }
      const d = x.data, byIng = st.ivBy === 'ing', list = byIng ? d.listIngredient || [] : d.listDish || [];
      st.ivFrom = day(d.fromDate); st.ivTo = day(d.toDate);
      const over = (d.listIngredient || []).filter(r => r.variancePercent > 0), under = (d.listIngredient || []).filter(r => r.variancePercent < 0);
      const cell = r => r.unitMismatch ? '<span class="small muted" title="Đơn vị công thức khác đơn vị kho">khác đơn vị</span>'
        : `<b class="${r.variancePercent > 5 ? 'bad' : r.variancePercent < -5 ? 'warn' : ''}">${signPct(r.variancePercent)}</b><div class="small muted">${r.varianceQuantity > 0 ? '+' : ''}${U.num(r.varianceQuantity, 2)}</div>`;
      const tr = list.map((r, i) => {
        const first = byIng || i === 0 || list[i - 1].dishId !== r.dishId;
        return `<tr>${byIng ? '' : `<td>${first ? `<b>${esc(r.dishName || '')}</b>` : ''}</td>`}<td>${byIng ? `<b>${esc(r.ingredientName || '')}</b>` : esc(r.ingredientName || '')}</td><td>${esc(r.unitName || '')}</td><td class="num">${U.num(r.requiredQuantity, 2)}</td><td class="num">${U.num(r.actualQuantity, 2)}${r.leftoverQuantity ? `<div class="small muted" title="Thành phẩm dư nhận vào kho bảo quản, quy về nguyên liệu = kg chín ÷ hệ số chín">đã trừ dư ${U.num(r.leftoverQuantity, 2)}</div>` : ''}</td><td class="num">${cell(r)}</td><td class="num">${U.num(r.batchCount)}</td></tr>`;
      }).join('');
      body.innerHTML = `<div class="row-flex mb" style="gap:8px;flex-wrap:wrap;align-items:flex-end"><div class="field" style="margin:0"><label>Từ ngày</label><input type="date" class="input" id="ivFrom" value="${st.ivFrom}"></div><div class="field" style="margin:0"><label>Đến ngày</label><input type="date" class="input" id="ivTo" value="${st.ivTo}"></div><span class="small muted">tối đa 31 ngày</span></div>`
        + UI.kpis([
          UI.kpi('Mẻ trong kỳ', U.num(d.batchCount), `${U.date(d.fromDate)} – ${U.date(d.toDate)}`, 'chart', 'green'),
          UI.kpi('Xuất vượt định mức', U.num(over.length), 'nguyên liệu', 'alert', over.length ? 'red' : 'green'),
          UI.kpi('Xuất dưới định mức', U.num(under.length), 'nguyên liệu', 'down', under.length ? 'orange' : 'green'),
        ])
        + `<div class="card panel mt"><div class="spread mb" style="gap:8px;flex-wrap:wrap"><div><b>Định mức vs thực xuất</b><div class="small muted">Định mức = công thức × suất kế hoạch của mẻ (gồm % hao hụt công thức). Thực = phiếu xuất đã ghi sổ + cấp từ kho bảo quản − trả lại − thành phẩm dư quy đổi (kg chín ÷ hệ số chín).</div></div>`
        + `<div class="row-flex" style="gap:6px"><button class="chip ${byIng ? 'on' : ''}" data-ivb="ing">Theo nguyên liệu</button><button class="chip ${byIng ? '' : 'on'}" data-ivb="dish">Theo món</button></div></div>`
        + (list.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr>${byIng ? '' : '<th>Món</th>'}<th>Nguyên liệu</th><th>Đơn vị</th><th class="num">Định mức</th><th class="num">Thực xuất</th><th class="num">Chênh</th><th class="num">Số mẻ</th></tr></thead><tbody>${tr}</tbody></table></div>`
          : '<div class="muted small">Chưa có mẻ sản xuất trong kỳ.</div>') + '</div>';
      const go = () => { st.ivFrom = body.querySelector('#ivFrom').value || null; st.ivTo = body.querySelector('#ivTo').value || null; rerender(); };
      body.querySelector('#ivFrom').onchange = go;
      body.querySelector('#ivTo').onchange = go;
      body.querySelectorAll('[data-ivb]').forEach(b => b.onclick = () => { st.ivBy = b.dataset.ivb; rerender(); });
    });
  }

  // ===== SCB-4.3: Kiểm kê & hao hụt (chênh lệch kiểm kê đã ghi sổ + hủy hàng) – theo tháng
  function lossTab(body, rerender) {
    const q = st.month ? { month: st.month } : {};
    Store.query('WasteReport/GetStockLoss', q).then(x => {
      if (!body.isConnected) return;
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được số liệu kiểm kê')}</div>`; return; }
      const d = x.data, month = new Date(d.month), now = new Date();
      st.month = ym(d.month);
      const isCur = month.getFullYear() === now.getFullYear() && month.getMonth() === now.getMonth();
      const money = v => `<b class="${v < 0 ? 'bad' : ''}">${U.num(v, 0)}</b>`;
      const table = (title, head, rows, fn, empty) => `<div class="card panel mt"><b>${title}</b>` + (rows.length ? `<div class="table-wrap mt"><table class="table dc-table"><thead><tr>${head}</tr></thead><tbody>${rows.map(fn).join('')}</tbody></table></div>` : `<div class="small muted mt">${empty}</div>`) + '</div>';
      body.innerHTML = `<div class="row-flex mb" style="gap:8px;align-items:center"><button class="btn sm" id="lsPrev" aria-label="Tháng trước">◀</button><b style="font-size:16px">Tháng ${String(month.getMonth() + 1).padStart(2, '0')}/${month.getFullYear()}</b><button class="btn sm" id="lsNext" aria-label="Tháng sau" ${isCur ? 'disabled' : ''}>▶</button></div>`
        + UI.kpis([
          UI.kpi('Chênh lệch kiểm kê', U.moneyShort(d.countVarianceValue), `${U.num(d.stockCountCount)} phiếu đã ghi sổ`, 'chart', d.countVarianceValue < 0 ? 'red' : 'green'),
          UI.kpi('Trong đó thiếu', U.moneyShort(d.countShortValue), 'giá trị hụt', 'down', d.countShortValue < 0 ? 'red' : 'green'),
          UI.kpi('Hủy hàng', U.moneyShort(d.disposalValue), `${U.num((d.listDisposal || []).length)} mặt hàng`, 'alert', d.disposalValue > 0 ? 'orange' : 'green'),
        ])
        + '<div class="grid2">'
        + table('Theo kho', '<th>Kho</th><th class="num">Chênh lệch (đ)</th><th class="num">Số phiếu</th>', d.listWarehouse || [], r => `<tr><td>${esc(r.name || '')}</td><td class="num">${money(r.value)}</td><td class="num">${U.num(r.count)}</td></tr>`, 'Chưa có phiếu kiểm kê đã ghi sổ trong tháng.')
        + table('Theo nhóm hàng', '<th>Nhóm hàng</th><th class="num">Chênh lệch (đ)</th><th class="num">Số dòng</th>', d.listCategory || [], r => `<tr><td>${esc(r.name || '')}</td><td class="num">${money(r.value)}</td><td class="num">${U.num(r.count)}</td></tr>`, 'Không có chênh lệch.')
        + '</div>'
        + table('Mặt hàng chênh nhiều nhất', '<th>Mặt hàng</th><th class="num">Chênh SL</th><th class="num">Chênh lệch (đ)</th>', d.listTopItem || [], r => `<tr><td>${esc(r.name || '')}<div class="small muted">${esc(r.group || '')}</div></td><td class="num">${U.num(r.quantity, 2)} ${esc(r.unitName || '')}</td><td class="num">${money(r.value)}</td></tr>`, 'Không có chênh lệch.')
        + table('Hủy hàng trong tháng', '<th>Mặt hàng</th><th class="num">Số lượng</th><th class="num">Giá trị (đ)</th>', d.listDisposal || [], r => `<tr><td>${esc(r.name || '')}<div class="small muted">${esc(r.group || '')}</div></td><td class="num">${U.num(r.quantity, 2)} ${esc(r.unitName || '')}</td><td class="num">${U.num(r.value, 0)}</td></tr>`, 'Không có hàng hủy trong tháng.');
      const shift = n => { const m = new Date(month); m.setMonth(m.getMonth() + n); st.month = ym(m); rerender(); };
      body.querySelector('#lsPrev').onclick = () => shift(-1);
      body.querySelector('#lsNext').onclick = () => shift(1);
    });
  }
})();

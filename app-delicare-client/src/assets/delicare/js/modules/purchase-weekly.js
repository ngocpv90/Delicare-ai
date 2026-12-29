/* SCB-3.2 (D-161 f): tab "Đơn tuần" của màn Kế hoạch mua (scm-requirement) – chỉ hiện khi công tắc BusinessRules:Purchase:WeeklyOrder bật (head.weeklyOrder).
 * Mockup M5 (docs/frontend-handoff/assets/prep-kitchen-store/index.html): một đơn tuần (số DT-…) cho cả tuần T2–CN, chia theo nhà cung cấp, chốt 17:00 Thứ 7 tuần trước.
 * Phần trên: tuần ◀ ▶ · nhãn trạng thái (Nháp – chốt lúc … / Đã chốt DT-…) · mốc thực đơn + báo giá tháng · Xuất Excel · Chốt đơn tuần ngay · Ghi đã gửi NCC.
 * Mỗi NCC một bảng: Nguyên liệu · Tồn · Giá · T2..CN · Tổng · Thành tiền; bấm dòng → ngăn "Cách ra số".
 * Đơn phát sinh (khách tăng suất sau khi chốt) + báo giảm · Điều chỉnh dự kiến theo khách (% + lý do bắt buộc).
 * API: PurchasePlan/GetWeeklyOrder, LockWeek, MarkWeekSent, SetForecastAdjust, ExportWeek. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const SCREEN = 'scm-requirement';
  const TABLES = ['PurchaseRequest', 'PurchaseRequestLine', 'PurchaseOrder', 'PurchaseOrderLine'];
  const WD = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  const st = { host: null, week: null, data: null, busy: false };
  const ymd = v => String(v || '').slice(0, 10);
  const dm = v => U.date(ymd(v)).slice(0, 5);
  const hm = v => String(v || '').slice(11, 16);
  const when = v => v ? `${hm(v)} ${['CN', 'Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7'][new Date(ymd(v) + 'T00:00').getDay()]} ${dm(v)}` : '';
  const qty = v => v ? U.num(Math.round(v * 100) / 100, 2) : '';
  const money = v => U.num(Math.round(v || 0));
  const tr = v => (v >= 1e6 ? U.num(Math.round(v / 1e5) / 10, 1) + ' tr' : money(v) + ' đ');
  const perm = () => Store.perm(SCREEN) || {};
  const PILL = { Draft: 'n', PendingApproval: 'o', Approved: 'r', Sent: 'b', Confirmed: 'g', PartiallyReceived: 'g', Received: 'g', Closed: 'g', Cancelled: 'n', Rejected: 'n' };

  function style() {
    if (document.getElementById('pwStyle')) return;
    const s = document.createElement('style'); s.id = 'pwStyle';
    s.textContent = `
.pw-bar{display:flex;gap:10px;align-items:center;flex-wrap:wrap;padding:12px 16px;border-bottom:1px solid #F0F3EB}
.pw-nav{display:inline-flex;gap:6px;align-items:center}.pw-nav b{font-size:15px;white-space:nowrap}.pw-nav button{width:36px;height:36px;border:1px solid #E4E9DC;border-radius:9px;background:#fff;cursor:pointer}
.pw-bar .sp{flex:1}.pw-info{display:flex;gap:6px;flex-wrap:wrap;padding:10px 16px 0;font-size:13px}
.pw-info span{border:1px solid #E4E9DC;border-radius:20px;padding:3px 12px;background:#fff;white-space:nowrap}.pw-info .ok{color:var(--net-green-t,#3F8A1C)}.pw-info .no{color:#B8560F;border-color:#F3C9A6}
.pw-sec{padding:4px 16px 14px}.pw-sec h3{font-size:15px;margin:14px 0 6px}
.pw-sup{border:1px solid #E4E9DC;border-radius:14px;margin:12px 0;overflow:hidden;background:#fff}
.pw-sh{display:flex;gap:10px;align-items:center;flex-wrap:wrap;padding:10px 14px;background:#FAFBF7;border-bottom:1px solid #F0F3EB}.pw-sh h4{margin:0;font-size:15px;flex:1;min-width:180px}.pw-sh .amt{font-weight:700;white-space:nowrap}
.pw-t{width:100%;border-collapse:collapse;font-size:13px}.pw-t th{font-size:12px;color:#5E6853;font-weight:600;text-align:left;padding:8px;border-bottom:1px solid #E4E9DC;white-space:nowrap;background:#fff}
.pw-t td{padding:8px;border-bottom:1px solid #F4F6F1;vertical-align:middle}.pw-t .num{text-align:right;white-space:nowrap;font-variant-numeric:tabular-nums}.pw-t tbody tr[data-ln]{cursor:pointer}.pw-t tbody tr[data-ln]:hover td{background:#F7FAF1}
.pw-t tfoot td{font-weight:600;background:#FAFBF7}.pw-t td.z{color:#C3C9BB}
.pw-dec td{background:#FFF8F2}`;
    document.head.appendChild(s);
  }

  function monday(d) { const x = new Date(ymd(d) + 'T00:00'); const k = (x.getDay() + 6) % 7; x.setDate(x.getDate() - k); return U.ymd ? U.ymd(x) : x.toLocaleDateString('sv-SE'); }
  function shift(w, days) { const x = new Date(ymd(w) + 'T00:00'); x.setDate(x.getDate() + days); return x.toLocaleDateString('sv-SE'); }

  function load() {
    st.busy = true; draw();
    const q = { OrganizationUnitId: Store.ctx.branch };
    if (st.week) q.WeekStart = st.week;
    Store.query('PurchasePlan/GetWeeklyOrder', q).then(x => { st.busy = false; st.data = x; if (x.ok && x.data) st.week = ymd(x.data.weekStart); draw(); });
  }

  function pill(status, name) { return `<span class="pp3-pill ${PILL[status] || 'n'}">${esc(name || '')}</span>`; }

  function bar(d) {
    const p = perm(), btn = [];
    if (p.export) btn.push(`<button class="btn" data-w="xlsx">${I('down')} Xuất Excel</button>`);
    if (p.add && !d.locked) btn.push(`<button class="btn primary" data-w="lock">Chốt đơn tuần ngay</button>`);
    if (p.edit && d.locked && d.toSendCount > 0) btn.push(`<button class="btn primary" data-w="sent">Ghi đã gửi NCC (${d.toSendCount})</button>`);
    const tag = d.locked ? `<span class="pp3-pill g">Đã chốt ${esc(d.weeklyOrderNo || '')}${d.lockedAt ? ' · ' + esc(when(d.lockedAt)) : ''}</span>`
      : `<span class="pp3-pill o">Nháp · tự chốt ${esc(when(d.cutoffAt))}</span>`;
    return `<div class="pw-bar"><span class="pw-nav"><button data-w="prev" aria-label="Tuần trước">◀</button><b>Tuần ${dm(d.weekStart)} – ${dm(d.weekEnd)}</b><button data-w="next" aria-label="Tuần sau">▶</button></span>${tag}<span class="sp"></span>${btn.join('')}</div>`;
  }

  function info(d) {
    const parts = [];
    if (d.menuLocked != null) parts.push(d.menuLocked ? `<span class="ok">✓ Thực đơn đã khóa</span>` : `<span class="no">Thực đơn khóa lúc ${esc(when(d.menuLockAt))}</span>`);
    if (d.quoteMonthLabel) parts.push(`<span class="${d.quoteLocked ? 'ok' : 'no'}">${d.quoteLocked ? '✓ ' : ''}${esc(d.quoteMonthLabel)}</span>`);
    parts.push(`<span>Bình quân ${U.num(Math.round(d.avgPortionsPerDay || 0))} suất / ngày</span>`);
    return `<div class="pw-info">${parts.join('')}</div>`;
  }

  function kpis(d) {
    const adhoc = (d.listAdhoc || []).filter(a => !a.isDecrease);
    return UI.kpis([
      UI.kpi('Nhà cung cấp', U.num((d.listSupplier || []).length), tr(d.totalAmount) + ' tiền hàng', 'package', 'green'),
      UI.kpi('Chờ gửi NCC', U.num(d.toSendCount || 0), d.pendingCount ? `${d.pendingCount} đơn chờ duyệt` : 'đơn đã duyệt', 'msg', 'red'),
      UI.kpi('Đã gửi NCC', U.num(d.sentCount || 0), 'đơn của đơn tuần', 'check', 'blue'),
      UI.kpi('Đơn phát sinh', U.num(adhoc.length), adhoc.length ? tr(adhoc.reduce((s, a) => s + (a.totalAmount || 0), 0)) : 'khách tăng suất sau khi chốt', 'plus', 'orange'),
    ], 'compact');
  }

  function supTable(s, si, days) {
    const lines = s.listLine || [];
    const body = lines.map((l, li) => `<tr data-ln="${si}:${li}" title="Bấm để xem cách ra số"><td><b>${esc(l.ingredientName || '')}</b> <span class="muted small">${esc(l.unitName || '')}</span></td><td class="num">${l.stock != null ? qty(l.stock) : ''}</td><td class="num">${l.unitPrice != null ? money(l.unitPrice) : '<span class="pp3-od">chưa có giá</span>'}</td>${days.map((_, i) => { const v = (l.listQuantity || [])[i] || 0; return `<td class="num ${v ? '' : 'z'}">${v ? qty(v) : '–'}</td>`; }).join('')}<td class="num"><b>${qty(l.total)}</b></td><td class="num">${money(l.amount)}</td></tr>`).join('');
    const pos = (s.listPurchaseOrder || []).map(p => `<span title="Giao ${esc(dm(p.deliveryDate))}">${esc(p.purchaseOrderNumber || '')} ${pill(p.status, p.statusName)}</span>`).join(' ');
    return `<div class="pw-sup"><div class="pw-sh"><h4>${esc(s.supplierName || 'Chưa có nhà cung cấp')}</h4><span class="small">${pos}</span><span class="amt">${money(s.totalAmount)} đ</span></div>
      <div class="table-wrap"><table class="pw-t"><thead><tr><th>Nguyên liệu</th><th class="num">Tồn</th><th class="num">Giá</th>${days.map((x, i) => `<th class="num">${WD[i]} ${dm(x)}</th>`).join('')}<th class="num">Tổng</th><th class="num">Thành tiền</th></tr></thead>
      <tbody>${body || `<tr><td colspan="${days.length + 5}" class="empty">Không có nguyên liệu</td></tr>`}</tbody></table></div></div>`;
  }

  function adhocSec(d) {
    const L = d.listAdhoc || [];
    if (!L.length) return '';
    return `<div class="pw-sec"><h3>Đơn phát sinh & báo giảm sau khi chốt</h3><div class="table-wrap"><table class="pw-t"><thead><tr><th>Số đơn</th><th>Nhà cung cấp</th><th>Ngày giao</th><th>Lý do</th><th>Hàng</th><th class="num">Tiền</th><th>Trạng thái</th></tr></thead><tbody>
      ${L.map(a => `<tr class="${a.isDecrease ? 'pw-dec' : ''}"><td><b>${esc(a.purchaseOrderNumber || '')}</b>${a.isDecrease ? ' <span class="pp3-tag">báo giảm</span>' : ''}</td><td>${esc(a.supplierName || '')}</td><td>${esc(dm(a.deliveryDate))}</td><td>${esc(a.reason || '')}</td><td class="small">${esc(a.lineSummary || '')}</td><td class="num">${money(a.totalAmount)}</td><td>${pill(a.status, a.statusName)}</td></tr>`).join('')}
      </tbody></table></div></div>`;
  }

  function adjustSec(d) {
    const L = d.listAdjust || [], p = perm();
    if (!L.length) return '';
    return `<div class="pw-sec"><h3>Điều chỉnh dự kiến theo khách</h3><div class="small muted">Khách chưa xác nhận số suất → hệ thống lấy số gợi ý (tuần gần nhất). Biết trước khách tăng / giảm thì điều chỉnh % ở đây, kèm lý do.</div>
      <div class="table-wrap"><table class="pw-t"><thead><tr><th>Khách hàng</th><th class="num">Suất cả tuần</th><th class="num">Trong đó gợi ý</th><th class="num">Điều chỉnh</th><th>Lý do</th><th></th></tr></thead><tbody>
      ${L.map((a, i) => `<tr><td><b>${esc(a.customerName || '')}</b></td><td class="num">${U.num(Math.round(a.portions || 0))}</td><td class="num">${U.num(Math.round(a.forecastPortions || 0))}</td><td class="num">${a.pct ? `<b>${a.pct > 0 ? '+' : ''}${U.num(a.pct, 1)} %</b>` : '–'}</td><td class="small">${esc(a.reason || '')}${a.byName ? `<span class="sub">${esc(a.byName)}${a.at ? ' · ' + esc(dm(a.at)) + ' ' + esc(hm(a.at)) : ''}</span>` : ''}</td><td>${p.edit && a.forecastPortions > 0 ? `<button class="btn sm" data-adj="${i}">Điều chỉnh</button>` : ''}</td></tr>`).join('')}
      </tbody></table></div></div>`;
  }

  function draw() {
    const host = st.host; if (!host || !host.isConnected) return;
    style();
    const x = st.data;
    if (!x) { host.innerHTML = '<div class="empty" style="padding:24px">Đang tải đơn tuần…</div>'; return; }
    if (!x.ok) { host.innerHTML = `<div class="notice gap" style="margin:12px">${I('alert')}<div><b>Không tải được đơn tuần</b>${esc(x.message || '')}</div></div>`; return; }
    const d = x.data || {};
    if (!d.enabled) { host.innerHTML = '<div class="empty" style="padding:24px">Đặt hàng theo tuần đang tắt – kế hoạch mua chạy theo ngày.</div>'; return; }
    const days = d.listDay || [];
    const warn = (d.listWarning || []).map(w => `<div class="notice warn small" style="margin:8px 16px 0">${I('alert')}<div>${esc(w)}</div></div>`).join('');
    const sups = (d.listSupplier || []).map((s, i) => supTable(s, i, days)).join('');
    host.innerHTML = bar(d) + info(d) + warn + `<div class="pw-sec">${kpis(d)}</div>`
      + `<div class="pw-sec">${sups || `<div class="empty">${d.locked ? 'Đơn tuần không có nguyên liệu cần mua' : 'Chưa có nhu cầu nguyên liệu cho tuần này (chưa có thực đơn / số suất)'}</div>`}</div>`
      + adhocSec(d) + adjustSec(d) + (st.busy ? '<div class="small muted" style="padding:0 16px 12px">Đang cập nhật…</div>' : '');
  }

  function explain(l) {
    UI.drawer({
      title: esc(l.ingredientName || ''), width: 520,
      tabs: [{ label: 'Cách ra số', html: `<div class="pp3-eq" style="white-space:pre-line">${esc(l.explain || 'Không có giải thích')}</div>` }],
    });
  }

  function adjust(d, a) {
    UI.modal({
      title: 'Điều chỉnh dự kiến – ' + esc(a.customerName || ''), size: 'sm',
      body: `<div class="small muted mb">Áp lên số suất gợi ý của tuần ${dm(d.weekStart)} – ${dm(d.weekEnd)} (${U.num(Math.round(a.forecastPortions || 0))} suất). Đơn khách đã xác nhận không bị đổi.</div>
        <div class="field"><label>Tăng / giảm (%) <span class="req">*</span></label><input class="input" type="number" id="pwPct" min="-100" max="100" step="1" value="${a.pct || 0}"><span class="small muted">Ví dụ 20 = tăng 20 %, −10 = giảm 10 %, 0 = bỏ điều chỉnh</span></div>
        <div class="field"><label>Lý do <span class="req">*</span></label><textarea class="input" rows="3" id="pwWhy">${esc(a.reason || '')}</textarea><span class="err hide" id="pwErr">Vui lòng nhập lý do</span></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="pwOk">Lưu</button>',
      onMount: (m, close) => m.querySelector('#pwOk').onclick = () => {
        const pct = Number(m.querySelector('#pwPct').value || 0), why = m.querySelector('#pwWhy').value.trim();
        if (pct !== 0 && !why) { m.querySelector('#pwErr').classList.remove('hide'); return; }
        Store.act('PurchasePlan/SetForecastAdjust', { form: { WeekStart: ymd(d.weekStart), CustomerId: a.customerId, Pct: pct, Reason: why }, tables: TABLES })
          .then(r => { if (r.ok) { close(); UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lưu điều chỉnh'), 'ok'); load(); if (APP.purchasePlanReload) APP.purchasePlanReload(); } });
      },
    });
  }

  function onClick(e) {
    const t = e.target.closest('[data-w],[data-ln],[data-adj]');
    if (!t || !st.host || !st.host.contains(t)) return;
    const d = (st.data && st.data.ok && st.data.data) || {};
    if (t.dataset.ln) { const [si, li] = t.dataset.ln.split(':').map(Number); const l = ((d.listSupplier || [])[si] || {}).listLine; return l && explain(l[li]); }
    if (t.dataset.adj) return adjust(d, (d.listAdjust || [])[+t.dataset.adj]);
    const w = t.dataset.w;
    if (w === 'prev' || w === 'next') { st.week = shift(st.week || monday(new Date().toLocaleDateString('sv-SE')), w === 'prev' ? -7 : 7); return load(); }
    if (w === 'xlsx') return Store.download('PurchasePlan/ExportWeek', { WeekStart: ymd(d.weekStart), OrganizationUnitId: Store.ctx.branch || '' }).then(r => { if (r.ok) UI.toast('Đã tải ' + esc(r.fileName || 'đơn tuần'), 'ok'); });
    if (w === 'lock') return UI.confirm(`Chốt đơn tuần ${dm(d.weekStart)} – ${dm(d.weekEnd)} ngay (không chờ ${esc(when(d.cutoffAt))})? Hệ thống lập đơn mua cho cả tuần theo từng nhà cung cấp; khách tăng suất sau đó đi bằng đơn phát sinh.`
      + (d.menuLocked === false ? '<br><b>Lưu ý: thực đơn tuần này chưa khóa.</b>' : '') + (d.quoteMonthLabel && !d.quoteLocked ? `<br><b>Lưu ý: ${esc(d.quoteMonthLabel)}.</b>` : ''),
      () => Store.act('PurchasePlan/LockWeek', { form: { WeekStart: ymd(d.weekStart), OrganizationUnitId: Store.ctx.branch || '' }, tables: TABLES })
        .then(r => { if (r.ok) { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã chốt đơn tuần'), 'ok'); load(); if (APP.purchasePlanReload) APP.purchasePlanReload(); } }), { ok: 'Chốt đơn tuần' });
    if (w === 'sent') return UI.modal({
      title: 'Ghi đã gửi nhà cung cấp', size: 'sm',
      body: `<p style="margin-top:0">Ghi đã gửi cho <b>${d.toSendCount}</b> đơn của đơn tuần ${esc(d.weeklyOrderNo || '')}. Gửi tin / file Excel cho nhà cung cấp trước, rồi ghi ở đây.</p>
        <div class="field"><label>Kênh đã gửi <span class="req">*</span></label><select class="input" id="pwCh"><option value="ZALO">Zalo</option><option value="PHONE">Điện thoại</option><option value="EMAIL">Email</option><option value="OTHER">Khác</option></select></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="pwOk">Ghi đã gửi</button>',
      onMount: (m, close) => m.querySelector('#pwOk').onclick = () => Store.act('PurchasePlan/MarkWeekSent', { form: { WeekStart: ymd(d.weekStart), Channel: m.querySelector('#pwCh').value }, tables: TABLES })
        .then(r => { if (r.ok) { close(); UI.toast(esc((r.res && r.res.responseMessage) || 'Đã ghi gửi NCC'), 'ok'); load(); if (APP.purchasePlanReload) APP.purchasePlanReload(); } }),
    });
  }

  /** Vẽ tab Đơn tuần vào el. week = yyyy-MM-dd (thứ Hai) hoặc rỗng (tuần sau). */
  APP.purchaseWeekly = (el, week, fresh) => {
    st.host = el; el.onclick = onClick;
    if (week && /^\d{4}-\d{2}-\d{2}$/.test(week)) { st.week = monday(week); st.data = null; }
    if (fresh) st.data = null;
    if (!st.data && !st.busy) load(); else draw();
  };
})();

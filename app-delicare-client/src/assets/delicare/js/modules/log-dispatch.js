/* GH-2.2 (D-198 c, d – mockup docs/frontend-handoff/assets/dong-goi-giao-hang bản 2, màn 1): "Chia suất & đóng gói" (#/log-packing-order) cho Bếp.
 * - Một khung, tab trong khung: Cần chia (n) · Theo món (n) · Đã đủ thực đơn (n); thanh công cụ một hàng: tìm → Ngày ‹ › → nút Ca (số điểm chưa đủ) → phải "x / y phần đã chia".
 * - Chỉ số cạnh tên màn: món đã chia · điểm đủ thực đơn · "n hỏng / thiếu ›" (mở Sổ sản xuất › Chia suất – MENU-6, D-201 h).
 * - Cần chia / Đã đủ: dòng = điểm giao nhóm theo chuyến của ca (xuất bến sớm trước, "Chưa gán chuyến" cuối), cột = món của ca; ô chờ mẻ / sẵn sàng / ✓ đã chia / thiếu;
 *   bấm ô sẵn sàng → ghi hỏng / thiếu (số nguyên với món đếm được) + lý do; "Xong điểm giao". Điện thoại: bảng thành thẻ từng điểm (khuôn dt-card).
 * - Theo món: mẻ đạt · phần cần · đã chia · tiến độ · "Xong món này · n điểm" (hỏi lại một lần).
 * - Phiếu chia (DLM-7, D-230 x – chỉ khi máy chủ trả listServe = công tắc định lượng bật): món × định lượng 1 suất, dòng chia riêng đứng trước; In phiếu A4 kèm tem dán thùng cho điểm chia riêng.
 * - GYSD-1: bữa Sáng, Đêm ghi tên lựa chọn (optionText do máy chủ trả) ở cột món, điểm giao, Theo món, Phiếu chia, phiếu in và tem; chỉ thêm chữ, không đổi số.
 * Bỏ (D-198 c): nút đổi 2 màn, dải 4 bước, 4 thẻ chỉ số, ô ngày + Hôm nay, "Tra cứu lệnh theo mẻ", dòng mô tả.
 * API: PackingOrder/GetBoard · RecordResultMany. Màn Giao hàng hôm nay ở log-today.js. */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, esc = U.esc;
  const ID = 'log-packing-order';
  const st = { day: null, shift: null, tab: 'need' };
  const today = () => U.day(Store.ctx.date || new Date());
  const hhmm = v => String(v || '').slice(11, 16);
  const TABLES = ['PackingOrder', 'PackingResult', 'ProductionBatche', 'DeliveryRoute', 'DeliveryOrder', 'DeliveryStop', 'DeliveryLoading'];
  const DONE = ['PACKED', 'DAMAGED'];

  function css() {
    if (document.getElementById('lpCss')) return;
    const s = document.createElement('style'); s.id = 'lpCss';
    s.textContent = `
.lp-day{display:inline-flex;align-items:center;gap:4px}.lp-day b{min-width:96px;text-align:center;font-size:13px}
.lp-ca{display:inline-flex;gap:4px;flex-wrap:wrap}.lp-ca button{min-height:38px;padding:4px 12px;border:1px solid var(--line);border-radius:10px;background:#fff;font-size:13px;font-weight:600;display:inline-flex;align-items:center;gap:6px}
.lp-ca button small{font-weight:400;color:var(--muted)}.lp-ca button.on{background:#EFF5E5;border-color:#91AF42;color:var(--net-green-t,#4E6B1F)}
.lp-ca button i{font-style:normal;font-size:11px;background:#FFF4E5;color:#B45309;border-radius:9px;padding:0 6px}
.lp-cell{min-width:72px;min-height:34px;border-radius:8px;border:1px solid #ddd;background:#fff;font-size:13px;font-weight:600;padding:2px 8px}
.lp-cell.r{border:2px solid #7DA33C;cursor:pointer}.lp-cell.r:hover{background:#F7FAF2}
.lp-cell.p{background:#EEF6E8;border-color:#B9D79E;color:var(--net-green-t,#3F5A17)}.lp-cell.d{background:#FDECEC;border-color:#E3A3A3;color:#B42318}
.lp-cell.w{background:#F1F2EF;color:var(--net-muted,#8a918a);font-weight:500}.lp-cell:disabled{cursor:default}
.lp-gh{display:flex;flex-wrap:wrap;gap:4px 14px;align-items:center}
.lp-bar{display:inline-block;width:110px;height:6px;border-radius:3px;background:#EEF1E9;vertical-align:middle;overflow:hidden}.lp-bar i{display:block;height:100%;background:#7DA33C}
small.lp-opt,th small.lp-opt{display:block;font-family:inherit!important;font-weight:600!important;font-size:12px!important;color:var(--net-green-t,#4E6B1F)!important}
small.lp-dh{display:block;font-weight:400;font-size:11px;color:var(--muted)}`;
    document.head.appendChild(s);
  }
  const chipsInto = (el, html) => {
    const h1 = el.querySelector('.page-heading h1'); if (!h1) return;
    let c = h1.querySelector('#lpChips'); if (!c) { h1.insertAdjacentHTML('beforeend', '<span class="ks-chips" id="lpChips"></span>'); c = h1.querySelector('#lpChips'); }
    c.innerHTML = html;
  };
  const optTag = x => x.optionText ? `<small class="lp-opt">${esc(x.optionText)}</small>` : '';
  const qty = (d, v) => U.num(v || 0, d && d.counted ? 0 : 2);

  // DLM-7 (D-230 x): phiếu A4 + tem cắt dán thùng cho từng điểm giao chia riêng. Cửa sổ mới, trình duyệt in (như phiếu lĩnh nguyên liệu của mẻ).
  function printServe(b, day, shiftName) {
    const w = window.open('', '_blank');
    if (!w) return UI.toast('Trình duyệt chặn cửa sổ in – cho phép cửa sổ bật lên', 'warn');
    const rows = b.listServe, d = U.date(day), who = x => x.special ? x.listPoint.map(p => `${esc(p.customerName || '')} · ${esc(p.locationName || '')} (${U.num(p.meals)} suất)`).join('<br>') : x.allPoints ? 'Tất cả' : 'Các điểm còn lại';
    const tags = rows.filter(x => x.special).flatMap(x => x.listPoint.map(p => `<div class="tag"><b class="c">${esc(p.customerName || '')}</b><div>${esc(p.locationName || '')}</div><div class="m">${esc(x.dishName || '')}</div>${p.optionText ? `<div>${esc(p.optionText)}</div>` : ''}<div class="z">${esc(x.sizeText || '')} / suất</div><div>${U.num(p.meals)} suất${p.totalText ? ' · ' + esc(p.totalText) : ''}</div><small>${esc(shiftName)} ${esc(d)} · chia riêng</small></div>`));
    w.document.write(`<!DOCTYPE html><html lang="vi"><head><meta charset="utf-8"><title>Phiếu chia suất ${esc(shiftName)} ${esc(d)}</title><style>@page{size:A4;margin:12mm}body{font:14px "Be Vietnam Pro",system-ui,sans-serif;margin:0;color:#111}h1{font-size:20px;margin:0 0 4px}h2{font-size:16px;margin:22px 0 8px}table{width:100%;border-collapse:collapse;margin-top:12px}th,td{border:1px solid #888;padding:7px 9px;text-align:left;vertical-align:top}thead{display:table-header-group}tr{break-inside:avoid}.n{text-align:right;white-space:nowrap}tr.sp td{border-top:3px solid #111;border-bottom:3px solid #111;font-weight:700}tr.sp td:first-child{border-left:3px solid #111}tr.sp td:last-child{border-right:3px solid #111}tr.sp .z{font-size:20px}.tags{display:grid;grid-template-columns:repeat(3,1fr);gap:0}.tag{border:1px dashed #666;padding:10px 12px;break-inside:avoid;min-height:120px}.tag .c{font-size:16px}.tag .m{margin-top:6px;font-weight:700}.tag .z{font-size:24px;font-weight:800}.tag small{color:#444}</style></head><body>
      <h1>PHIẾU CHIA SUẤT – ${esc(shiftName.toUpperCase())} ${esc(d)}</h1><div>${tags.length ? 'Dòng có khung chia trước, để riêng thùng cho điểm giao.' : 'Cả ca chia theo chuẩn.'}</div>
      <table><thead><tr><th>Món</th><th class="n">Mỗi suất</th><th class="n">Số suất</th><th class="n">Tổng</th><th>Giao cho</th></tr></thead><tbody>${rows.map(x => `<tr class="${x.special ? 'sp' : ''}"><td>${esc(x.dishName || '')}${x.optionText ? `<br><small>${esc(x.optionText)}</small>` : ''}</td><td class="n z">${esc(x.sizeText || '–')}</td><td class="n">${U.num(x.meals)}</td><td class="n">${esc(x.totalText || '–')}</td><td>${who(x)}</td></tr>`).join('')}</tbody></table>
      ${tags.length ? `<h2>Tem dán thùng</h2><div class="tags">${tags.join('')}</div>` : ''}<script>window.onload=()=>window.print()<\/script></body></html>`);
    w.document.close();
  }

  APP.register(ID, (el, f, p) => {
    css();
    if (p && /^\d{4}-\d{2}-\d{2}$/.test(p.date || '')) st.day = p.date;
    if (p && p.shift) st.shift = p.shift;
    if (p && ['need', 'dish', 'done', 'serve'].includes(p.tab)) st.tab = p.tab;
    const day = st.day || today();
    const re = () => APP.SCREENS[ID](el, f, {});
    el.innerHTML = APP.header(f, '', { noNote: true, noSub: true })
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="lpBody"><div class="muted small" style="padding:16px">Đang tải…</div></div><div class="ks-leg small muted" id="lpLeg"></div></div>';
    Store.query('PackingOrder/GetBoard', { date: day, shiftId: st.shift || null }).then(x => {
      const body = el.querySelector('#lpBody'); if (!body) return;
      if (!x.ok) { body.innerHTML = `<div class="muted" style="padding:16px">${esc(x.message || 'Không tải được bảng chia suất')}</div>`; return; }
      const b = x.data || {}, dishes = b.listDish || [], all = b.listRow || [], canEdit = Store.perm(ID).edit !== false;
      st.shift = b.shiftId || st.shift;
      const shifts = b.listShift || [], shiftName = (shifts.find(s => s.id === b.shiftId) || {}).name || 'Ca';
      const dishOf = id => dishes.find(d => d.dishId === id) || {};
      const cellOf = (r, d) => (r.listCell || []).find(c => c.dishId === d.dishId) || { status: 'NA' };
      const readyCells = r => (r.listCell || []).filter(c => c.status === 'READY');
      // Chỉ số cạnh tên màn (D-198 c).
      const dPacked = dishes.filter(d => d.allPacked).length, dmgN = all.reduce((a, r) => a + (r.listCell || []).filter(c => c.status === 'DAMAGED').length, 0);
      chipsInto(el, `<span class="ks-chip g">${esc(shiftName)}: ${U.num(dPacked)} / ${U.num(dishes.length)} món đã chia</span><span class="ks-chip b">${U.num(b.pointsComplete || 0)} / ${U.num(b.pointsTotal || 0)} điểm đủ thực đơn</span>`
        + (dmgN ? `<button type="button" class="ks-chip r" data-lpdmg title="Xem ở Sổ sản xuất › Chia suất">${U.num(dmgN)} hỏng / thiếu ›</button>` : ''));
      const dm = el.querySelector('[data-lpdmg]'); if (dm) dm.onclick = () => APP.go('prod-book?tab=chia-suat&dmg=1&date=' + day);
      // Thanh công cụ: Ngày ‹ › → nút Ca (số điểm chưa đủ thực đơn).
      const pre = `<span class="lp-day"><button type="button" class="btn sm icon" data-lpd="-1" aria-label="Ngày trước">‹</button><b>${day === today() ? 'Hôm nay ' : ''}${esc(U.date(day).slice(0, 5))}</b><button type="button" class="btn sm icon" data-lpd="1" aria-label="Ngày sau">›</button></span>`
        + (shifts.length ? `<span class="lp-ca" role="group" aria-label="Ca">${shifts.map(s => `<button type="button" class="${s.id === b.shiftId ? 'on' : ''}" data-lps="${esc(s.id)}">${esc(s.name || '')}${s.startTime ? ` <small>${esc(s.startTime)}</small>` : ''}${s.pointsOpen ? `<i>${U.num(s.pointsOpen)}</i>` : ''}</button>`).join('')}</span>` : '');
      const res = () => `<b>${U.num(b.portionsPacked || 0)}</b> / ${U.num(b.portionsTotal || 0)} phần đã chia`;
      const need = all.filter(r => !r.complete), done = all.filter(r => r.complete);
      const tabsEl = el.querySelector('[data-dltabs]');
      const serve = b.listServe && b.listServe.length ? b.listServe : null, nSp = serve ? serve.filter(x => x.special).length : 0;
      if (serve) serve.forEach((x, i) => { x.Id = 'sv' + i; }); else if (st.tab === 'serve') st.tab = 'need';
      const tabs = [...(serve ? [['serve', 'Phiếu chia', nSp, true]] : []), ['need', 'Cần chia', need.length, true], ['dish', 'Theo món', dishes.length, false], ['done', 'Đã đủ thực đơn', done.length, false]]
        .map(([k, label, count, warn]) => ({ k, label, count, warn, pred: () => true, go: () => { st.tab = k; history.replaceState(null, '', APP.href(ID + '?tab=' + k)); draw(); } }));
      const send = (cells, label) => Store.act('PackingOrder/RecordResultMany', { json: { date: day, shiftId: b.shiftId, listCell: cells }, tables: TABLES }).then(r => {
        if (!r.ok) return;
        UI.toast(esc((r.res && r.res.responseMessage) || label), 'ok');
        const w = (r.data && r.data.listWarning) || []; if (w.length) UI.toast(esc([...new Set(w)].join(' · ')), 'warn');
        re();
      });
      const cellBtn = (r, d) => {
        const c = cellOf(r, d);
        if (c.status === 'NA') return '<span class="small muted">–</span>';
        const cls = { READY: 'r', PACKED: 'p', DAMAGED: 'd', WAITING: 'w' }[c.status] || 'w';
        const txt = c.status === 'WAITING' ? 'chờ mẻ' : c.status === 'PACKED' ? '✓ ' + qty(d, c.quantity) : c.status === 'DAMAGED' ? 'thiếu ' + qty(d, c.damaged) : qty(d, c.quantity);
        return `<button type="button" class="lp-cell ${cls}" ${c.status === 'READY' && canEdit ? `data-cell="${esc(r.orderId)}|${esc(d.dishId)}"` : 'disabled'} title="${esc(d.dishName || '')}${d.unitName ? ' (' + esc(d.unitName) + ')' : ''}">${txt}</button>${c.sizeText ? `<span class="lp-sz">${esc(c.sizeText)}</span>` : ''}`;
      };
      const groupKey = r => r.routeNo ? '0' + (r.routePlannedStart || '') + r.routeNo : '9';
      const group = {
        key: r => groupKey(r), order: r => groupKey(r),
        head: r => {
          if (!r.routeNo) return '<div class="lp-gh"><b>Chưa gán chuyến</b><span class="small muted">đơn bổ sung / chốt muộn – chia sau cùng</span></div>';
          const pts = all.filter(z => z.routeNo === r.routeNo);
          return `<div class="lp-gh"><b>${esc(r.routeNo)}</b><span class="small">${r.routePlannedStart ? 'xuất bến <b>' + esc(hhmm(r.routePlannedStart)) + '</b>' : 'chưa có giờ xuất bến'}${r.routeVehicle ? ' · ' + esc(r.routeVehicle) : ''}</span><span class="small muted">${U.num(pts.filter(z => z.complete).length)}/${U.num(pts.length)} điểm đủ</span></div>`;
        },
      };
      // GV-1.7 (D-213 e): cột Điểm giao có nhãn đơn đổi số – bếp thấy ngay khi xếp hàng.
      const pointCols = () => [
        { k: 'pt', label: 'Điểm giao', render: r => `<b>${esc(r.customerName || '')}</b><div class="small muted">${esc(r.locationName || '')}${r.orderNumber ? ' · ' + esc(r.orderNumber) : ''}</div>${optTag(r)}${r.orderChange ? `<div>${UI.tag(esc(r.orderChange), 'orange')}</div>` : ''}`, text: r => [r.customerName, r.locationName, r.orderNumber, r.routeNo, r.optionText].join(' '), sortv: r => groupKey(r) + (r.customerName || '') },
        { k: 'ml', label: 'Suất ca', num: true, render: r => r.meals == null ? '<span class="muted">–</span>' : U.num(r.meals), text: r => String(r.meals ?? ''), sortv: r => +(r.meals || 0) },
        ...dishes.map(d => ({ k: 'd' + d.dishId, nosort: true, label: `<span data-raw>${esc(d.dishName || '')}</span>${d.unitName && d.counted ? ` (${esc(d.unitName)})` : ''}${optTag(d)}<small class="lp-dh">${U.num(d.batchesPassed)}/${U.num(d.batchesTotal)} mẻ đạt</small>`, render: r => cellBtn(r, d), text: () => '' })),
        { k: 'st', label: 'Trạng thái', nosort: true, render: r => r.complete ? UI.tag('Đủ thực đơn', 'green') : canEdit && readyCells(r).length ? `<button type="button" class="btn xs primary" data-point="${esc(r.orderId)}">Xong điểm giao</button>` : UI.tag((r.listCell || []).some(c => c.status === 'WAITING') ? 'Chờ mẻ' : 'Đang chia', 'orange'), text: r => r.complete ? 'Đủ thực đơn' : 'Đang chia' },
      ];
      const dishCols = [
        { k: 'n', label: 'Món của ' + esc(shiftName.toLowerCase()), render: d => `<b>${esc(d.dishName || '')}</b>${d.counted && d.unitName ? ` <span class="small muted">· đếm theo ${esc(d.unitName)}</span>` : ''}${optTag(d)}`, text: d => [d.dishName, d.optionText].join(' ') },
        { k: 'm', label: 'Mẻ đạt', render: d => `${U.num(d.batchesPassed)}/${U.num(d.batchesTotal)}` },
        { k: 'need', label: 'Phần cần', num: true, render: d => qty(d, d._need), sortv: d => d._need },
        { k: 'got', label: 'Đã chia', num: true, render: d => qty(d, d._got), sortv: d => d._got },
        { k: 'pg', label: 'Tiến độ', nosort: true, render: d => `<span class="lp-bar"><i style="width:${d._need ? Math.round(100 * d._got / d._need) : 0}%"></i></span> <span class="small muted">${U.num(d._donePts)}/${U.num(d._pts)} điểm</span>` },
        { k: 'st', label: 'Trạng thái', nosort: true, render: d => d.allPacked ? UI.tag('Đã chia', 'green') : !d.ready ? UI.tag('Chờ đủ mẻ', '') : canEdit && d._ready ? `<button type="button" class="btn xs primary" data-dish="${esc(d.dishId)}">Xong món này · ${U.num(d._ready)} điểm</button>` : UI.tag('Sẵn sàng chia', 'orange'), text: d => d.allPacked ? 'Đã chia' : d.ready ? 'Sẵn sàng chia' : 'Chờ đủ mẻ' },
      ];
      const serveCols = [
        { k: 'n', label: 'Món', nosort: true, render: x => `<b${x.special ? ' data-sp' : ''}>${esc(x.dishName || '')}</b>${optTag(x)}`, text: x => [x.dishName, x.optionText].join(' ') },
        { k: 'z', label: 'Mỗi suất', num: true, nosort: true, render: x => x.sizeText ? `<span class="${x.special ? 'hl big' : 'big2'}">${esc(x.sizeText)}</span>` : '<span class="small muted">chưa khai</span>' },
        { k: 'm', label: 'Số suất', num: true, nosort: true, render: x => U.num(x.meals) },
        { k: 't', label: 'Tổng', num: true, nosort: true, render: x => x.totalText ? `<b>${esc(x.totalText)}</b>` : '–' },
        { k: 'g', label: 'Giao cho', nosort: true, render: x => x.special ? `<span class="hl">${x.listPoint.map(p => esc(p.customerName || '') + ' · ' + esc(p.locationName || '') + (x.listPoint.length > 1 ? ' · ' + U.num(p.meals) + ' suất' : '')).join('<br>')}</span>` : x.allPoints ? 'Tất cả' : 'Các điểm còn lại', text: x => x.listPoint.map(p => [p.customerName, p.locationName].join(' ')).join(' ') },
      ];
      const resServe = () => `${nSp ? `<b>${U.num(nSp)}</b> dòng chia riêng` : 'Cả ca chia theo chuẩn'} <button type="button" class="btn sm" data-lpprint>In phiếu</button>`;
      dishes.forEach(d => {
        const cs = all.map(r => cellOf(r, d)).filter(c => c.status !== 'NA');
        Object.assign(d, { Id: d.dishId, _pts: cs.length, _need: cs.reduce((a, c) => a + (c.quantity || 0), 0), _got: cs.filter(c => DONE.includes(c.status)).reduce((a, c) => a + (c.quantity || 0), 0), _donePts: cs.filter(c => DONE.includes(c.status)).length, _ready: cs.filter(c => c.status === 'READY').length });
      });
      all.forEach(r => { r.Id = r.orderId; });
      const leg = el.querySelector('#lpLeg');
      function draw() {
        const tab = st.tab;
        UI.table(body, {
          rows: tab === 'serve' ? serve : tab === 'dish' ? dishes : tab === 'done' ? done : need, navKey: ID, cols: tab === 'serve' ? serveCols : tab === 'dish' ? dishCols : pointCols(), group: tab === 'dish' || tab === 'serve' ? null : group,
          list2: { item: tab === 'serve' ? 'dòng' : tab === 'dish' ? 'món' : 'điểm giao', unit: tab === 'serve' ? 'dòng' : tab === 'dish' ? 'món' : 'điểm', placeholder: tab === 'serve' ? 'Tìm món, khách, điểm giao' : 'Tìm khách, điểm giao, chuyến', tabsEl, tabs, pre, res: tab === 'serve' ? resServe : res },
          after: root => {
            tabsEl.querySelectorAll('[data-dltab]').forEach(t => t.classList.toggle('active', t.dataset.dltab === tab));
            root.classList.toggle('lp-sv', tab === 'serve');
            root.querySelectorAll('[data-sp]').forEach(x => { const tr = x.closest('tr'); if (tr) tr.classList.add('sp'); });
            const pr = root.querySelector('[data-lpprint]'); if (pr) pr.onclick = () => printServe(b, day, shiftName);
            root.querySelectorAll('[data-lpd]').forEach(bt => bt.onclick = () => { st.day = U.addDays(day, +bt.dataset.lpd); st.shift = null; re(); });
            root.querySelectorAll('[data-lps]').forEach(bt => bt.onclick = () => { st.shift = bt.dataset.lps; re(); });
            root.querySelectorAll('[data-point]').forEach(bt => bt.onclick = () => { const r = all.find(z => z.orderId === bt.dataset.point); send(readyCells(r).map(c => ({ orderId: r.orderId, dishId: c.dishId })), 'Đã chia xong điểm giao'); });
            root.querySelectorAll('[data-dish]').forEach(bt => bt.onclick = () => {
              const d = dishOf(bt.dataset.dish), cells = all.filter(r => cellOf(r, d).status === 'READY').map(r => ({ orderId: r.orderId, dishId: d.dishId }));
              UI.confirm(`Ghi đủ số "${esc(d.dishName || '')}" cho ${U.num(cells.length)} điểm giao còn lại (hỏng = 0)?`, () => send(cells, 'Đã chia xong món'), { ok: 'Xong món này' });
            });
            root.querySelectorAll('[data-cell]').forEach(bt => bt.onclick = () => damageDlg(bt.dataset.cell));
            if (tab === 'need' && !need.length) { const e2 = root.querySelector('td.empty'); if (e2) e2.textContent = all.length ? `${shiftName} đã chia đủ mọi điểm giao – xem tab Đã đủ thực đơn.` : 'Chưa có đơn đã chốt cho ngày / ca này.'; }
            if (tab === 'done' && !done.length) { const e2 = root.querySelector('td.empty'); if (e2) e2.textContent = all.length ? `${shiftName}: chưa có điểm giao nào đủ thực đơn.` : 'Chưa có đơn đã chốt cho ngày / ca này.'; }
          },
        });
        leg.innerHTML = tab === 'serve' ? 'Dòng nền cam chia trước, để riêng thùng cho điểm giao.' : tab === 'dish' ? 'Món chỉ mở chia khi đủ mọi mẻ của món. "Xong món này" ghi đủ số cho mọi điểm còn lại của món (hỏng = 0).'
          : 'Ô xanh = đã chia · ô viền xanh = sẵn sàng (bấm để ghi hỏng / thiếu, mặc định chia đủ) · ô xám = chờ đủ mẻ. Món đếm được (quả, cái, hộp) luôn là số nguyên.';
      }
      function damageDlg(key) {
        const [orderId, dishId] = key.split('|'), r = all.find(z => z.orderId === orderId), d = dishOf(dishId), c = cellOf(r, d);
        const unit = d.counted && d.unitName ? d.unitName : 'phần';
        UI.modal({ title: esc(d.dishName || '') + ' – ' + esc(r.customerName || ''), sub: `${qty(d, c.quantity)} ${esc(unit)} · mặc định chia đủ`, size: 'sm',
          body: `<div class="field"><label>Hỏng / thiếu (${esc(unit)})</label><input class="input" type="number" min="0" step="${d.counted ? '1' : '0.01'}" max="${c.quantity}" id="pcD" value="0" inputmode="${d.counted ? 'numeric' : 'decimal'}"></div><div class="field mt"><label>Lý do (khi có hỏng / thiếu)</label><input class="input" id="pcR" maxlength="300"></div>`,
          foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="pcGo">Ghi đã chia</button>',
          onMount: (m, close) => m.querySelector('#pcGo').onclick = () => {
            const dmg = Number(m.querySelector('#pcD').value) || 0, reason = m.querySelector('#pcR').value.trim();
            if (dmg < 0 || dmg > c.quantity) return UI.toast('Số hỏng / thiếu phải từ 0 đến ' + qty(d, c.quantity), 'err');
            if (d.counted && dmg !== Math.floor(dmg)) return UI.toast('Món đếm theo ' + esc(unit) + ' – nhập số nguyên', 'err');
            if (dmg > 0 && reason.length < 2) return UI.toast('Ghi lý do hỏng / thiếu', 'err');
            close(); send([{ orderId, dishId, damaged: dmg || null, reason: reason || null }], 'Đã ghi');
          } });
      }
      draw();
    }).catch(e => { console.error(e); const body = el.querySelector('#lpBody'); if (body) body.innerHTML = `<div class="muted" style="padding:16px">Không hiển thị được bảng chia suất – tải lại trang.</div>`; });
  });
})();

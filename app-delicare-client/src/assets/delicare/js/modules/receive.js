/* UI-6.50 (D-132 – anh chốt 2026-11-26): Nhận hàng theo nhà cung cấp – như mô phỏng docs/frontend-handoff/assets/receive-mockup.html.
 * - Màn Nhận hàng (scm-gr): ◀ ngày ▶ · ô tìm "Tìm NCC, số đơn mua, số hóa đơn NCC…" (Enter → form gộp của NCC đó; KHÔNG trình quét QR trong web) · 4 chỉ số ·
 *   thẻ theo NCC (số đơn, số dòng, giờ hẹn, quá hẹn đỏ, đã nhận đủ làm mờ + Xem phiếu) – thay khối "Đơn mua hẹn giao" của UI-6.29. API PurchaseOrder/GetDueBySupplier.
 * - Form "Nhận hàng – <NCC>": một form cho mọi đơn còn mở của NCC (tick bỏ đơn không giao hôm nay), dòng theo nguyên liệu (cộng các đơn), thanh chung: kho nhận ·
 *   số hóa đơn NCC ("[HĐ NCC]" trong ghi chú) · nhiệt độ thùng xe · Excel phiếu giao NCC (tải mẫu / tải lên điền form, không lưu tệp) · "✓ Nhận đủ – Đạt tất cả".
 *   Lô NCC / hạn dùng chỉ khi nguyên liệu quản lý lô / hạn ("↓ áp dòng dưới"); nhiệt độ "theo xe" / sửa; kết quả + nhận xét. Lưu → GoodsReceipt/CreateMany
 *   (máy chủ chia về từng đơn – đơn cũ trước, mỗi đơn 1 phiếu, tự đạt nhập kho ngay, cần QA gửi QA; QA tại cửa kho: "Kết luận & nhập kho").
 * - Điện thoại 390: thẻ NCC → form dạng thẻ (CSS .rcv-*), nút to "Nhận đủ – Đạt tất cả". Không dùng camera trên web (QR in trên đơn mua mở bot).
 * - SCB-1.3 (D-161 h, D-163 c #6 #24): nhân viên kho chỉ ghi số đo – ô Kết quả chỉ hiện với QA (quyền Duyệt Kiểm tra hàng nhập); nhiệt độ vùng loại → "Tự Không đạt"
 *   + nhận xét bắt buộc; kho nhận theo dòng (mặc định theo kiểu bảo quản); cột "Số trên phiếu giao NCC" (tùy chọn, chênh hiện ngay); nhận < số đến hẹn → hỏi
 *   Chờ NCC giao bù / Đóng phần thiếu (máy chủ lập sự cố "Giao thiếu"); thông báo sự cố chỉ theo listIssue máy chủ trả.
 * Phiếu chờ QA vẫn mở form kiểm tra của kho.js (APP.khoReceive). Tải SAU kho.js. */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc;
  const has = v => v !== null && v !== undefined && v !== '';
  const STORAGE = { CHILLED: 'Mát', FROZEN: 'Đông lạnh', DRY: 'Khô', AMBIENT: 'Khô' };
  const RESULT = [['DAT', 'Đạt'], ['DAT_MOT_PHAN', 'Đạt một phần'], ['KHONG_DAT', 'Không đạt']];
  const TABLES = ['GoodsReceipt', 'GoodsReceiptLine', 'QCInspection', 'QCInspectionLine', 'PurchaseOrder', 'PurchaseOrderLine', 'MaterialLot', 'InventoryBalance', 'InventoryTransaction', 'SupplierIssue'];
  const st = { day: null, q: '' };
  const today = () => U.day(Store.ctx.date || new Date());
  const shortNo = n => String(n || '').split('-').pop();
  const hhmm = d => { if (!d) return ''; const t = new Date(d); return t.getHours() || t.getMinutes() ? String(t.getHours()).padStart(2, '0') + ':' + String(t.getMinutes()).padStart(2, '0') : U.date(d).slice(0, 5); };
  const late = m => (m >= 1440 ? `quá hẹn ${Math.floor(m / 1440)} ngày` : m >= 120 ? `quá hẹn ${Math.floor(m / 60)} giờ${m % 60 ? ' ' + (m % 60) + ' phút' : ''}` : `quá hẹn ${m} phút`);
  const num = v => (has(v) && v !== '' ? Number(String(v).replace(',', '.')) : null);

  // ================= Màn Nhận hàng: thẻ NCC + ô tìm + 4 chỉ số =================
  APP.rcvDue = el => {
    let box = el.querySelector('#grDue');
    const h = el.querySelector('.page-heading');
    if (!box && h) { h.insertAdjacentHTML('afterend', '<div class="card panel mb" id="grDue"></div>'); box = el.querySelector('#grDue'); }
    if (!box) return;
    const day = st.day || today(), isToday = day === today();
    box.innerHTML = `<div class="rcv-top"><div class="row-flex" style="gap:6px"><button class="btn sm" data-dd="-1" aria-label="Ngày trước">◀</button><b>${isToday ? 'Hôm nay ' : ''}${U.date(day).slice(0, 5)}</b><button class="btn sm" data-dd="1" aria-label="Ngày sau">▶</button>${isToday ? '' : '<button class="btn sm" data-dd="0">Hôm nay</button>'}</div>
      <div class="rcv-search">${I('search')}<input class="input" id="rcvQ" placeholder="Tìm NCC, số đơn mua, số hóa đơn NCC…" value="${esc(st.q)}"><button class="btn primary" id="rcvGo">Nhận hàng</button></div></div>
      <div id="rcvKpi" class="mt"><div class="muted small">Đang tải…</div></div><div id="rcvCards" class="rcv-cards mt"></div>
      <div class="small muted mt">Đơn mua của NCC khác / ngày khác: gõ tên NCC, số đơn mua hoặc số hóa đơn NCC ở ô tìm – hệ thống tự gom các đơn còn mở của cùng NCC. NCC mang đơn mua in theo → quét QR trên phiếu bằng camera điện thoại → mở bot nhận hàng.</div>`;
    box.querySelectorAll('[data-dd]').forEach(b => b.onclick = () => { const n = +b.dataset.dd; st.day = n === 0 ? null : U.addDays(day, n); APP.rcvDue(el); });
    const q = box.querySelector('#rcvQ'), go = () => { st.q = q.value.trim(); if (!st.q) return UI.toast('Gõ tên NCC, số đơn mua hoặc số hóa đơn NCC', 'warn'); APP.rcvOpen({ keyword: st.q, date: day }); };
    q.onkeydown = e => { if (e.key === 'Enter') go(); };
    box.querySelector('#rcvGo').onclick = go;
    Store.query('PurchaseOrder/GetDueBySupplier', { date: day }).then(x => {
      if (!box.isConnected) return;
      if (!x.ok || !x.data) { box.querySelector('#rcvKpi').innerHTML = `<div class="muted small">${esc(x.message || 'Không tải được NCC hẹn giao')}</div>`; return; }
      const d = x.data, cards = d.listSupplier || [], over = cards.filter(c => has(c.overdueMinutes)), full = cards.filter(c => c.receivedFull);
      box.querySelector('#rcvKpi').innerHTML = UI.kpis([
        UI.kpi(`NCC hẹn giao ${isToday ? 'hôm nay' : U.date(day).slice(0, 5)}`, U.num(d.supplierCount || 0), `${U.num(d.orderCount || 0)} đơn mua · ${U.num(d.lineCount || 0)} dòng`, 'truck', 'blue'),
        UI.kpi('Đã nhận đủ', U.num(d.receivedFullCount || 0), full.map(c => c.supplierName).slice(0, 2).join(', '), 'check', 'green'),
        UI.kpi('Quá hẹn chưa nhận', U.num(d.overdueCount || 0), over.slice(0, 1).map(c => `${c.supplierName} · ${late(c.overdueMinutes)}`).join(''), 'alert', d.overdueCount ? 'red' : 'green'),
        UI.kpi('Chờ QA kết luận', U.num(d.qcPendingCount || 0), 'phiếu', 'shield', d.qcPendingCount ? 'orange' : 'green'),
      ]);
      box.querySelector('#rcvCards').innerHTML = cards.length ? cards.map((c, i) => `<div class="rcv-card ${c.receivedFull ? 'done' : ''} ${has(c.overdueMinutes) ? 'late' : ''}">
          <div class="spread"><b>${esc(c.supplierName || '')}</b>${c.earliestExpected ? `<span class="small">${hhmm(c.earliestExpected)}</span>` : ''}</div>
          <div class="small muted">${c.receivedFull ? `Đã nhận đủ · ${U.num(c.receiptCount)} phiếu` : `${U.num(c.orderCount)} đơn · ${U.num(c.lineCount)} dòng · ${esc((c.listOrderNumber || []).map(shortNo).join(', '))}`}</div>
          ${has(c.overdueMinutes) ? `<div class="small" style="color:var(--red,#c62828);font-weight:600">${late(c.overdueMinutes)}</div>` : ''}
          <div class="mt">${c.receivedFull ? (c.lastReceiptId ? `<a class="btn sm" href="${esc(APP.detailHref ? APP.detailHref('GoodsReceipt', c.lastReceiptId) : '#/scm-gr')}">Xem phiếu</a>` : '') : `<button class="btn sm primary" data-rcv="${i}">${I('package')} Nhận hàng</button>`}</div></div>`).join('')
        : '<div class="muted small">Không có NCC nào hẹn giao / quá hẹn chưa nhận.</div>';
      box.querySelectorAll('[data-rcv]').forEach(b => b.onclick = () => APP.rcvOpen({ supplierId: cards[+b.dataset.rcv].supplierId, date: day }));
    });
  };

  // ================= Form "Nhận hàng – <NCC>" (gộp nhiều đơn mua) =================
  APP.rcvOpen = src => {
    const qa = Store.canApprove('qc-inspection');
    Promise.all([Store.query('PurchaseOrder/GetReceivingBundle', src), Store.ensure('Warehouse')]).then(([x]) => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được đơn mua của NCC'), 'err');
      const b = x.data, orders = b.listOrder || [];
      const sel = new Set(orders.filter(o => o.due || o.matched).map(o => o.purchaseOrderId));
      if (!sel.size && orders.length) sel.add(orders[0].purchaseOrderId);
      const whs = Store.rows('Warehouse').filter(w => !w.IsDeleted && (!w.Status || w.Status === 'Active'));
      const defWh = b.defaultWarehouseId || APP.rawWarehouseId && APP.rawWarehouseId() || (whs.find(w => /nguyên liệu|NL/i.test(w.Name || '')) || whs[0] || {}).Id;
      const rows = (b.listLine || []).map(l => ({ l, q: '', lot: '', exp: '', mfg: '', temp: null, tempOwn: false, res: 'DAT', aq: '', rm: '', touched: false, decl: '', prep: true, wh: whs.some(w => w.Id === l.defaultWarehouseId) ? l.defaultWarehouseId : defWh }));
      const dueSet = new Set(orders.filter(o => o.due).map(o => o.purchaseOrderId));
      const dueRemOf = r => partsOf(r).filter(p => dueSet.has(p.purchaseOrderId)).reduce((s, p) => s + p.remaining, 0);
      // SCB-1.3: vùng nhiệt độ của dòng (nhiệt độ riêng hoặc theo xe) – REJECT = máy chủ tự Không đạt.
      const zoneOf = r => { if (!has(r.l.tempAcceptMax)) return ''; const t = r.tempOwn ? num(r.temp) : num((document.getElementById('rcvVt') || {}).value); if (!has(t)) return ''; return has(r.l.tempConditionalMax) && t > r.l.tempConditionalMax ? 'REJECT' : t > r.l.tempAcceptMax ? 'CONDITIONAL' : 'ACCEPT'; };
      const partsOf = r => (r.l.listPart || []).filter(p => sel.has(p.purchaseOrderId));
      const remainOf = r => partsOf(r).reduce((s, p) => s + p.remaining, 0);
      const visible = () => rows.filter(r => partsOf(r).length);
      const cold = r => has(r.l.tempAcceptMax);
      const matchedOther = (b.matchedBy === 'order' || b.matchedBy === 'invoice' || b.matchedBy === 'keyword') && b.matchedText ? orders.filter(o => !o.matched).length : 0;
      // Số phiếu sẽ lập = số đơn mua nhận được hàng (chia đơn cũ trước như máy chủ).
      const receiptCount = () => {
        const pos = new Set();
        visible().forEach(r => { let left = num(r.q) || 0; partsOf(r).forEach((p, i, arr) => { const take = i === arr.length - 1 ? left : Math.min(left, p.remaining); if (take > 0) pos.add(p.purchaseOrderId); left -= take; }); });
        return pos.size;
      };
      UI.modal({
        title: 'Nhận hàng – ' + esc(b.supplierName || ''), size: 'xl',
        body: `<div id="rcvHead"></div>
          <div class="rcv-bar mb">
            <label class="small">Kho nhận (chung)<select class="select" id="rcvWh">${whs.map(w => `<option value="${w.Id}" ${w.Id === defWh ? 'selected' : ''}>${esc(Store.label('Warehouse', w))}</option>`).join('')}</select></label>
            <label class="small">Số hóa đơn / phiếu giao NCC<input class="input" id="rcvInv" placeholder="tùy chọn"></label>
            ${b.needsVehicleTemperature ? '<label class="small">Nhiệt độ thùng xe (°C)<input class="input" id="rcvVt" type="number" step="0.1" placeholder="áp cho hàng mát / đông"></label>' : ''}
            <div class="small"><div>Phiếu giao của NCC (Excel)</div><div class="row-flex" style="gap:6px"><button class="btn sm" id="rcvTpl">${I('down')} Mẫu</button><button class="btn sm" id="rcvUp">${I('up')} Tải lên</button><input type="file" id="rcvFile" accept=".xlsx" hidden></div></div>
            <button class="btn primary rcv-all" id="rcvAll">${I('check')} Nhận đủ – Đạt tất cả</button>
          </div>
          <div id="rcvXls"></div><div id="rcvBody"></div>
          <div class="small muted mt" id="rcvNote"></div>`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="rcvSave"></button>`,
        onMount: (m, close) => {
          const $ = s => m.querySelector(s);
          const paintHead = () => {
            const vis = visible();
            $('#rcvHead').innerHTML = (matchedOther ? `<div class="notice info mb">${I('search')}<div>Tìm <b>${esc(b.matchedText)}</b> → tự gom ${matchedOther} đơn còn mở khác của cùng NCC. Bỏ chọn đơn không giao hôm nay.</div></div>` : '')
              + `<div class="small mb">Gộp <b>${sel.size}</b> đơn mua · ${vis.reduce((s, r) => s + partsOf(r).length, 0)} dòng → <b>${vis.length}</b> nguyên liệu</div>`
              + `<div class="rcv-orders mb">${orders.map(o => `<label class="rcv-chip ${sel.has(o.purchaseOrderId) ? 'on' : ''}"><input type="checkbox" data-po="${o.purchaseOrderId}" ${sel.has(o.purchaseOrderId) ? 'checked' : ''}> ${esc(o.purchaseOrderNumber || '')}<span class="muted"> · ${o.expectedDate ? 'hẹn ' + esc(U.date(o.expectedDate).slice(0, 5)) : 'chưa hẹn'} · ${U.num(o.lineCount)} dòng</span></label>`).join('')}</div>`;
            m.querySelectorAll('[data-po]').forEach(c => c.onchange = () => { if (c.checked) sel.add(c.dataset.po); else sel.delete(c.dataset.po); paintHead(); paint(); });
          };
          const lotCell = (r, i) => (r.l.lotControl ? `<input class="input" data-f="lot" data-i="${i}" value="${esc(r.lot)}" placeholder="Lô NCC (trống = lô nội bộ)"><a href="javascript:void 0" class="small" data-apply="${i}">↓ áp dòng dưới</a>` : '<span class="small muted">không quản lý lô</span>');
          const expCell = (r, i) => (r.l.expiryControl ? `<input class="input" type="date" data-f="exp" data-i="${i}" value="${esc(r.exp)}">` : '<span class="small muted">tự tính</span>');
          const tempCell = (r, i) => (!cold(r) ? '<span class="small muted">–</span>' : r.tempOwn ? `<input class="input" type="number" step="0.1" data-f="temp" data-i="${i}" value="${has(r.temp) ? r.temp : ''}" style="width:80px">`
            : `<span class="small">theo xe</span> <a href="javascript:void 0" class="small" data-own="${i}">sửa</a>`);
          // SCB-1.3 (#6): nhân viên kho không chọn kết quả – trạng thái tự động; QA tại cửa kho vẫn kết luận (dòng vùng loại khóa Không đạt).
          const autoCell = r => { const z = zoneOf(r); return z === 'REJECT' ? '<span class="tag red">Tự không đạt</span><div class="small muted">vượt ngưỡng nhiệt độ</div>' : z === 'CONDITIONAL' ? '<span class="tag orange">Có điều kiện</span><div class="small muted">QA kết luận</div>' : r.l.qcRequired ? '<span class="tag blue">Chờ QA</span>' : '<span class="tag green">Tự đạt</span>'; };
          const resCell = (r, i) => (zoneOf(r) === 'REJECT' ? autoCell(r) : !qa ? autoCell(r) : `<select class="select" data-f="res" data-i="${i}">${RESULT.map(([k, l]) => `<option value="${k}" ${r.res === k ? 'selected' : ''}>${l}</option>`).join('')}</select>${r.res === 'DAT_MOT_PHAN' ? `<input class="input mt" type="number" min="0" step="any" data-f="aq" data-i="${i}" value="${esc(r.aq)}" placeholder="Số đạt">` : ''}`);
          const resOf = r => (zoneOf(r) === 'REJECT' ? 'KHONG_DAT' : qa ? r.res : 'DAT');
          const whCell = (r, i) => `<select class="select" data-f="wh" data-i="${i}">${whs.map(w => `<option value="${w.Id}" ${w.Id === r.wh ? 'selected' : ''}>${esc(w.Name || Store.label('Warehouse', w))}</option>`).join('')}</select>`;
          const declCell = (r, i) => { const d = num(r.decl), q = num(r.q); const diff = has(d) && has(q) ? +(q - d).toFixed(3) : null; return `<input class="input" type="number" min="0" step="any" data-f="decl" data-i="${i}" value="${esc(r.decl)}" placeholder="tùy chọn" style="width:90px">${diff ? `<div class="small ${diff < 0 ? 'bad' : 'warn'}">chênh ${diff > 0 ? '+' : ''}${U.num(diff, 3)}</div>` : ''}`; };
          const cls = r => { const q = num(r.q) || 0, need = (r.l.lotControl && !r.lot) || (r.l.expiryControl && !r.exp); return resOf(r) !== 'DAT' || (q > 0 && q < dueRemOf(r)) ? 'rcv-bad' : q > 0 && need ? 'rcv-need' : ''; };
          // KHO-3.3 (D-182 c): chế độ sơ chế đầy đủ – dòng cần sơ chế có ô "Giao sơ chế" (mặc định tích = tự giao Tổ sơ chế khi nhập kho / QA Đạt; bỏ tích = để lại, giao sau ở Kho hôm nay).
          const prepCol = !!b.prepFull && (b.listLine || []).some(l => l.requiresPrep);
          const paint = () => {
            const vis = visible();
            $('#rcvBody').innerHTML = vis.length ? `<div class="table-wrap rcv-table"><table class="table dc-table"><thead><tr><th>Nguyên liệu</th><th>Đơn mua</th><th class="num">Số đặt (còn)</th><th>Số nhận</th><th>Số trên phiếu giao NCC</th><th>Kho nhận</th><th>Lô NCC</th><th>Hạn dùng</th><th>Nhiệt độ</th><th>${qa ? 'Kết quả' : 'Trạng thái'}</th>${prepCol ? '<th>Giao sơ chế</th>' : ''}<th>Nhận xét</th></tr></thead><tbody>`
              + vis.map(r => { const i = rows.indexOf(r), parts = partsOf(r); return `<tr class="${cls(r)}" data-row="${i}">
                <td data-l="Nguyên liệu"><b>${esc(r.l.ingredientName || '')}</b><div class="small muted">${esc(STORAGE[String(r.l.storageType || '').toUpperCase()] || 'Khô')} · ${esc(r.l.unitName || '')}${r.l.qcRequired ? ' · cần QA' : ''}</div></td>
                <td data-l="Đơn mua" class="small">${esc(parts.map(p => shortNo(p.purchaseOrderNumber)).join(' + '))}</td>
                <td data-l="Số đặt (còn)" class="num">${U.num(remainOf(r), 2)}</td>
                <td data-l="Số nhận"><input class="input" type="number" min="0" step="any" data-f="q" data-i="${i}" value="${esc(r.q)}" placeholder="0" style="width:90px"></td>
                <td data-l="Số trên phiếu giao NCC">${declCell(r, i)}</td><td data-l="Kho nhận">${whCell(r, i)}</td>
                <td data-l="Lô NCC">${lotCell(r, i)}</td><td data-l="Hạn dùng">${expCell(r, i)}</td><td data-l="Nhiệt độ">${tempCell(r, i)}</td>
                <td data-l="Kết quả">${resCell(r, i)}</td>${prepCol ? `<td data-l="Giao sơ chế">${r.l.requiresPrep ? `<label class="small" style="display:inline-flex;gap:6px;align-items:center;min-height:36px"><input type="checkbox" data-prep="${i}" ${r.prep ? 'checked' : ''}> Giao</label>` : '<span class="small muted">–</span>'}</td>` : ''}<td data-l="Nhận xét"><input class="input" data-f="rm" data-i="${i}" value="${esc(r.rm)}" placeholder="${resOf(r) === 'DAT' ? '' : 'bắt buộc'}"></td></tr>`; }).join('')
              + '</tbody></table></div>' : '<div class="muted small">Chọn ít nhất một đơn mua.</div>';
            const lotRows = vis.filter(r => r.l.lotControl || r.l.expiryControl).length, n = receiptCount();
            $('#rcvNote').innerHTML = `Chỉ nguyên liệu có quản lý lô / hạn dùng mới hỏi Lô NCC và Hạn dùng (${lotRows} / ${vis.length} dòng); lô trống = lô nội bộ, hạn trống = ngày nhận + hạn bảo quản. Kho nhận mặc định theo kiểu bảo quản (sửa được từng dòng). Dòng vàng = cần nhập, đỏ = thiếu / không đạt. Nhiệt độ vượt ngưỡng loại → hệ thống tự Không đạt, ghi nhận xét. Lưu xong: tách ${n || 'N'} phiếu nhập theo đơn mua và kho (đơn cũ trước), tự đạt nhập kho ngay, cần QA gửi QA.`;
            $('#rcvSave').textContent = `${qa ? 'Kết luận & nhập kho' : 'Nhận hàng'} (${n} phiếu)`;
            $('#rcvSave').disabled = !n;
            m.querySelectorAll('[data-f]').forEach(e => e.addEventListener(e.tagName === 'SELECT' ? 'change' : 'input', () => {
              const r = rows[+e.dataset.i], f = e.dataset.f; r[f] = e.value; if (f === 'q') r.touched = true;
              if (f === 'res' || f === 'q' || f === 'decl' || f === 'temp') { const pos = e.selectionStart; paint(); const again = m.querySelector(`[data-f="${f}"][data-i="${e.dataset.i}"]`); if (again && f !== 'res') { again.focus(); try { again.setSelectionRange(pos, pos); } catch (_) { /* number input */ } } }
              else { const tr = e.closest('tr'); if (tr) tr.className = cls(r); }
            }));
            m.querySelectorAll('[data-prep]').forEach(c => c.onchange = () => { rows[+c.dataset.prep].prep = c.checked; });
            // Enter ở ô Số nhận → sang ô Số nhận dòng dưới (gõ số cân liên tục).
            m.querySelectorAll('[data-f="q"]').forEach(e => e.addEventListener('keydown', ev => { if (ev.key !== 'Enter') return; ev.preventDefault(); const all = [...m.querySelectorAll('[data-f="q"]')], nx = all[all.indexOf(e) + 1]; if (nx) { nx.focus(); nx.select && nx.select(); } else $('#rcvSave').focus(); }));
            m.querySelectorAll('[data-own]').forEach(a => a.onclick = () => { const r = rows[+a.dataset.own]; r.tempOwn = true; r.temp = num(($('#rcvVt') || {}).value); paint(); });
            m.querySelectorAll('[data-apply]').forEach(a => a.onclick = () => {
              const i = +a.dataset.apply, src = rows[i], after = visible().filter(r => rows.indexOf(r) > i && (r.l.lotControl || r.l.expiryControl));
              after.forEach(r => { if (r.l.lotControl) r.lot = src.lot; if (r.l.expiryControl && src.exp) r.exp = src.exp; });
              paint(); UI.toast(`Đã chép lô / hạn dùng cho ${after.length} dòng dưới`, 'ok');
            });
          };
          paintHead(); paint();
          if ($('#rcvVt')) $('#rcvVt').addEventListener('change', paint);
          $('#rcvAll').onclick = () => { visible().forEach(r => { if (!r.touched) { r.q = String(remainOf(r)); r.res = 'DAT'; } }); paint(); UI.toast('Đã đặt mọi dòng = số còn phải nhận, kết quả Đạt (giữ dòng đã sửa)', 'ok'); };
          $('#rcvTpl').onclick = () => Store.download('PurchaseOrder/DeliveryNoteTemplate', { supplierId: b.supplierId });
          $('#rcvUp').onclick = () => $('#rcvFile').click();
          $('#rcvFile').onchange = () => {
            const file = $('#rcvFile').files[0]; $('#rcvFile').value = ''; if (!file) return;
            const fd = new FormData(); fd.append('file', file); fd.append('supplierId', b.supplierId);
            Store.act('PurchaseOrder/ParseDeliveryNote', { json: fd }).then(r => {
              if (!r.ok) return;
              const list = (r.res && r.res.data) || r.data || [], bad = [], sum = {};
              list.forEach(d => {
                const row = d.purchaseOrderLineId && rows.find(x => (x.l.listPart || []).some(p => p.purchaseOrderLineId === d.purchaseOrderLineId));
                if (!row || d.problem) { bad.push(d); return; }
                (row.l.listPart || []).forEach(p => { if (p.purchaseOrderLineId === d.purchaseOrderLineId) sel.add(p.purchaseOrderId); });
                sum[rows.indexOf(row)] = (sum[rows.indexOf(row)] || 0) + (Number(d.quantity) || 0); // số trên phiếu giao NCC = số gợi ý nhận
                if (d.supplierLotNumber && row.l.lotControl) row.lot = d.supplierLotNumber;
                if (d.expiryDate && row.l.expiryControl) row.exp = U.day(d.expiryDate);
              });
              Object.entries(sum).forEach(([i, q]) => { rows[+i].q = String(q); rows[+i].decl = String(q); rows[+i].touched = true; });
              $('#rcvXls').innerHTML = `<div class="notice ${bad.length ? 'warn' : 'ok'} mb">${I('file')}<div>Phiếu giao NCC: điền ${Object.keys(sum).length} nguyên liệu${bad.length ? ` · <b>${bad.length} dòng không khớp</b> – nhập tay:<br>` + bad.slice(0, 8).map(d => `Dòng ${d.row}: ${esc([d.purchaseOrderNumber, d.itemCode, d.itemName].filter(Boolean).join(' · '))} – ${esc(d.problem || 'không khớp')}`).join('<br>') : ''}</div></div>`;
              paintHead(); paint();
            });
          };
          const save = shortDecision => {
            const vt = num(($('#rcvVt') || {}).value), out = [], short = [];
            for (const r of visible()) {
              const q = num(r.q) || 0; if (q <= 0) continue;
              const name = r.l.ingredientName || '';
              if (q > remainOf(r) * 1.5) return UI.toast(`${esc(name)}: số nhận ${U.num(q, 2)} vượt xa số còn phải nhận (${U.num(remainOf(r), 2)})`, 'err');
              const res = resOf(r);
              if (zoneOf(r) === 'REJECT' && String(r.rm || '').trim().length < 3) return UI.toast(`${esc(name)}: nhiệt độ vượt ngưỡng loại – hàng tự Không đạt, ghi nhận xét (tình trạng hàng, đã báo NCC…)`, 'err');
              if (res !== 'DAT' && String(r.rm || '').trim().length < 3) return UI.toast(`${esc(name)}: nhập nhận xét khi kết quả không phải Đạt`, 'err');
              const aq = num(r.aq);
              if (res === 'DAT_MOT_PHAN' && !(aq > 0 && aq < q)) return UI.toast(`${esc(name)}: số đạt phải lớn hơn 0 và nhỏ hơn số nhận (${U.num(q, 2)})`, 'err');
              if (has(num(r.decl)) && num(r.decl) < 0) return UI.toast(`${esc(name)}: số trên phiếu giao NCC không được âm`, 'err');
              if (q < dueRemOf(r) - 0.0005) short.push(`${esc(name)}: còn phải nhận ${U.num(dueRemOf(r), 2)}, nhận ${U.num(q, 2)}`);
              out.push({ ingredientId: r.l.ingredientId, listPurchaseOrderLineId: partsOf(r).map(p => p.purchaseOrderLineId), receivedQuantity: q, supplierLotNumber: r.l.lotControl && r.lot ? r.lot : null,
                expiryDate: r.l.expiryControl && r.exp ? r.exp : null, temperatureC: cold(r) && r.tempOwn ? num(r.temp) : null, result: qa ? res : null, acceptedQuantity: qa && res === 'DAT_MOT_PHAN' ? aq : null, remark: r.rm || null,
                supplierDeclaredQuantity: num(r.decl), warehouseId: r.wh || null, sendToPrep: prepCol && r.l.requiresPrep ? !!r.prep : null });
            }
            if (!out.length) return UI.toast('Nhập số nhận cho ít nhất một dòng (hoặc bấm "Nhận đủ – Đạt tất cả")', 'err');
            // SCB-1.3 (#24): nhận ít hơn số đến hẹn → hỏi Chờ NCC giao bù / Đóng phần thiếu (cả hai đều lập sự cố "Giao thiếu").
            if (short.length && !shortDecision) {
              return UI.modal({
                title: 'Nhận thiếu so với đơn mua', size: 'sm',
                body: `<p style="margin-top:0">Các dòng nhận ít hơn số còn phải nhận của đơn đã đến hẹn:</p><div class="small">${short.join('<br>')}</div><p class="small muted">Hệ thống lập sự cố nhà cung cấp "Giao thiếu". Chọn cách xử lý phần thiếu:</p>`,
                foot: '<button class="btn" data-close>Quay lại sửa</button><button class="btn" id="shClose">Đóng phần thiếu</button><button class="btn primary" id="shTop">Chờ NCC giao bù</button>',
                onMount: (mm, cl) => { mm.querySelector('#shTop').onclick = () => { cl(); save('TOP_UP'); }; mm.querySelector('#shClose').onclick = () => { cl(); save('CLOSE'); }; },
              });
            }
            $('#rcvSave').disabled = true;
            Store.act('GoodsReceipt/CreateMany', { json: { warehouseId: $('#rcvWh').value, receiptDate: U.iso(new Date()), vehicleTemperatureC: vt, supplierInvoiceNo: $('#rcvInv').value.trim() || null, conclude: qa, shortDecision: shortDecision || null, listLine: out }, tables: TABLES }).then(r => {
              if (!r.ok) { $('#rcvSave').disabled = false; return; }
              const d = (r.res && r.res.data) || r.data || {}, w = d.listWarning || [], iss = d.listIssue || [];
              const issTxt = iss.length ? '<br>Đã lập sự cố nhà cung cấp: ' + iss.map(i => esc((i.issueTypeName || i.issueType || '') + (i.purchaseOrderNumber ? ' – ' + i.purchaseOrderNumber : ''))).join(', ') : '';
              const prepTxt = b.prepFull ? (out.some(o => o.sendToPrep) ? '<br>Hàng cần sơ chế đã giao Tổ sơ chế (hàng chờ QA: giao khi QA Đạt)' : '') : d.prepSuggested ? '<br>Có hàng cần sơ chế đã nhập kho – mở phiếu nhập, bấm "Giao sơ chế"' : '';
              const msg = esc((r.res && r.res.responseMessage) || 'Đã nhận hàng') + issTxt + prepTxt + (w.length ? '<br><span class="small">' + w.slice(0, 6).map(esc).join('<br>') + '</span>' : '');
              close(); APP.refresh();
              // KHO-3.3 (D-182 b): không hộp xác nhận – Hoàn tác 10 giây (GoodsReceipt/Undo: gỡ sổ, lô, phiếu sơ chế tự giao nếu chưa sang bước sau).
              const ids = (d.listReceipt || []).map(x => (x.goodsReceipt || {}).id).filter(Boolean);
              if (ids.length && !w.length && !iss.length) UI.undoToast(msg, () => Store.act('GoodsReceipt/Undo', { json: { listId: ids }, tables: TABLES }).then(u => { if (u.ok) APP.refresh(); }), 10);
              else UI.toast(msg, w.length || iss.length ? 'warn' : 'ok');
              if (APP.lotLabelsAfterReceive) APP.lotLabelsAfterReceive(d.listReceipt || []); // LOT-TAG-1 (D-152 d)
            });
          };
          $('#rcvSave').onclick = () => save(null);
        },
      });
    });
  };
})();

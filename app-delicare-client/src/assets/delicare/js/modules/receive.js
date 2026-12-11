/* Form "Nhận hàng – <NCC>" (UI-6.50, D-132; sửa KHO-3.6 – D-184 c, d, e, f, g). Mở từ Kho hôm nay (dòng nhóm NCC → Nhận hàng) – không còn màn / ô tìm "Nhận hàng" riêng.
 * - Một form cho mọi đơn còn mở của NCC (tick bỏ đơn không giao hôm nay), dòng theo nguyên liệu (cộng các đơn). Lưu → GoodsReceipt/CreateMany
 *   (máy chủ chia về từng đơn – đơn cũ trước, mỗi đơn 1 phiếu; tự đạt nhập kho ngay, cần QA gửi QA).
 * - Cột chính: Mặt hàng (+ cần QA / cần sơ chế) · Còn phải nhận · Cân nhận * · Giao sơ chế (FULL) · Nhiệt độ (hàng mát / đông) · Lô NCC / HSD (khi quản lý lô / hạn).
 *   Cột phụ (Số trên phiếu giao NCC, Kho nhận theo dòng, Nhận xét) trong "Thêm thông tin" của dòng – tự mở khi dòng lỗi (chênh phiếu giao, nhiệt độ vùng loại).
 * - "Nhận đủ hàng đóng gói" chỉ điền dòng KHÔNG cần sơ chế (đếm bao / thùng); dòng cần sơ chế bắt buộc cân. Excel phiếu giao NCC (menu ⋯) chỉ điền "Số trên phiếu giao NCC"
 *   (+ lô / HSD) – có số phiếu giao mà chưa cân → "Chưa cân …", không lưu (máy chủ cũng chặn ở chế độ sơ chế đầy đủ).
 * - Kho nhận: chỉ kho nhận hàng NCC (không có kho bảo quản – máy chủ chặn); một kho → ẩn ô. Người nhận KHÔNG kết luận QA (không cột Kết quả) – hàng cần QA về Chờ QA.
 * - Chân form: ô "In tem khi lưu" (dùng chung công tắc Tự in tem – APP.autoLabelOn) + "Lưu". Lưu xong: Hoàn tác 10 giây (cả khi có cảnh báo / sự cố tự lập –
 *   máy chủ hủy luôn sự cố đó). 390 px: dạng thẻ (CSS .rcv-*). Không dùng camera trên web (QR in trên đơn mua mở bot). */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc;
  const has = v => v !== null && v !== undefined && v !== '';
  const STORAGE = { CHILLED: 'Mát', FROZEN: 'Đông lạnh', DRY: 'Khô', AMBIENT: 'Khô' };
  const TABLES = ['GoodsReceipt', 'GoodsReceiptLine', 'QCInspection', 'QCInspectionLine', 'PurchaseOrder', 'PurchaseOrderLine', 'MaterialLot', 'InventoryBalance', 'InventoryTransaction', 'SupplierIssue'];
  const shortNo = n => String(n || '').split('-').pop();
  const num = v => (has(v) ? Number(String(v).replace(',', '.')) : null);
  /** KHO-3.6 (D-184 d): kho nhận hàng NCC = kho đang dùng, không phải kho bảo quản (WarehouseType KITCHEN). */
  APP.receivingWarehouses = () => Store.rows('Warehouse').filter(w => !w.IsDeleted && (!w.Status || w.Status === 'Active') && String(w.WarehouseType || '').toUpperCase() !== 'KITCHEN');

  APP.rcvOpen = src => {
    Promise.all([Store.query('PurchaseOrder/GetReceivingBundle', src), Store.ensure('Warehouse')]).then(([x]) => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được đơn mua của NCC'), 'err');
      const b = x.data, orders = b.listOrder || [];
      const sel = new Set(orders.filter(o => o.due || o.matched).map(o => o.purchaseOrderId));
      if (!sel.size && orders.length) sel.add(orders[0].purchaseOrderId);
      const whs = APP.receivingWarehouses(), oneWh = whs.length <= 1;
      const raw = APP.rawWarehouseId && APP.rawWarehouseId();
      const defWh = [b.defaultWarehouseId, raw, (whs.find(w => w.WarehouseType === 'RAW') || {}).Id, (whs[0] || {}).Id].find(id => id && whs.some(w => w.Id === id));
      const rows = (b.listLine || []).map(l => ({ l, q: '', lot: '', exp: '', temp: null, tempOwn: false, rm: '', touched: false, decl: '', prep: true, more: false, wh: whs.some(w => w.Id === l.defaultWarehouseId) ? l.defaultWarehouseId : defWh }));
      const dueSet = new Set(orders.filter(o => o.due).map(o => o.purchaseOrderId));
      const partsOf = r => (r.l.listPart || []).filter(p => sel.has(p.purchaseOrderId));
      const dueRemOf = r => partsOf(r).filter(p => dueSet.has(p.purchaseOrderId)).reduce((s, p) => s + p.remaining, 0);
      const remainOf = r => partsOf(r).reduce((s, p) => s + p.remaining, 0);
      const visible = () => rows.filter(r => partsOf(r).length);
      const cold = r => has(r.l.tempAcceptMax);
      const lotish = r => r.l.lotControl || r.l.expiryControl;
      // Vùng nhiệt độ của dòng (nhiệt độ riêng hoặc theo xe) – REJECT = máy chủ tự Không đạt.
      const zoneOf = r => { if (!cold(r)) return ''; const t = r.tempOwn ? num(r.temp) : num((document.getElementById('rcvVt') || {}).value); if (!has(t)) return ''; return has(r.l.tempConditionalMax) && t > r.l.tempConditionalMax ? 'REJECT' : t > r.l.tempAcceptMax ? 'CONDITIONAL' : 'ACCEPT'; };
      const declDiff = r => { const d = num(r.decl), q = num(r.q); return has(d) && has(q) ? +(q - d).toFixed(3) : null; };
      const unweighed = r => !(num(r.q) > 0) && num(r.decl) > 0;
      const moreOpen = r => r.more || zoneOf(r) === 'REJECT' || !!declDiff(r);
      const matchedOther = (b.matchedBy === 'order' || b.matchedBy === 'invoice' || b.matchedBy === 'keyword') && b.matchedText ? orders.filter(o => !o.matched).length : 0;
      const prepCol = !!b.prepFull && (b.listLine || []).some(l => l.requiresPrep);
      const autoOn = !APP.autoLabelOn || APP.autoLabelOn();
      UI.modal({
        title: 'Nhận hàng – ' + esc(b.supplierName || ''), size: 'xl',
        body: `<div id="rcvHead"></div>
          <div class="rcv-bar mb">
            ${oneWh ? '' : `<label class="small">Kho nhận<select class="select" id="rcvWh">${whs.map(w => `<option value="${w.Id}" ${w.Id === defWh ? 'selected' : ''}>${esc(Store.label('Warehouse', w))}</option>`).join('')}</select></label>`}
            <label class="small">Số hóa đơn NCC<input class="input" id="rcvInv" placeholder="tùy chọn"></label>
            ${b.needsVehicleTemperature ? '<label class="small">Nhiệt độ thùng xe (°C)<input class="input" id="rcvVt" type="number" step="0.1" placeholder="áp cho hàng mát / đông"></label>' : ''}
            <button class="btn primary rcv-all" id="rcvAll">${I('check')} Nhận đủ hàng đóng gói</button>
            <span class="rcv-mwrap"><button class="btn" id="rcvMore" aria-label="Thao tác khác" aria-haspopup="menu">⋯</button>
              <span class="rcv-pop" id="rcvPop" role="menu"><button type="button" id="rcvTpl">${I('down')} Excel phiếu giao NCC – tải mẫu</button><button type="button" id="rcvUp">${I('up')} Excel phiếu giao NCC – tải lên</button></span>
              <input type="file" id="rcvFile" accept=".xlsx" hidden></span>
          </div>
          <div id="rcvXls"></div><div id="rcvBody"></div>
          <div class="small muted mt" id="rcvNote"></div>`,
        foot: `<label class="small" style="margin-right:auto;display:inline-flex;gap:8px;align-items:center;min-height:36px"><input type="checkbox" id="rcvTem" ${autoOn ? 'checked' : ''}> In tem khi lưu</label><button class="btn" data-close>Hủy</button><button class="btn primary" id="rcvSave">Lưu</button>`,
        onMount: (m, close) => {
          const $ = s => m.querySelector(s);
          const paintHead = () => {
            const vis = visible();
            $('#rcvHead').innerHTML = (matchedOther ? `<div class="notice info mb">${I('search')}<div>Tìm <b>${esc(b.matchedText)}</b> → tự gom ${matchedOther} đơn còn mở khác của cùng NCC. Bỏ chọn đơn không giao hôm nay.</div></div>` : '')
              + `<div class="small mb">Gộp <b>${sel.size}</b> đơn mua · ${vis.reduce((s, r) => s + partsOf(r).length, 0)} dòng → <b>${vis.length}</b> mặt hàng · cân từng mặt hàng, gõ số, Enter sang dòng dưới</div>`
              + `<div class="rcv-orders mb">${orders.map(o => `<label class="rcv-chip ${sel.has(o.purchaseOrderId) ? 'on' : ''}"><input type="checkbox" data-po="${o.purchaseOrderId}" ${sel.has(o.purchaseOrderId) ? 'checked' : ''}> ${esc(o.purchaseOrderNumber || '')}<span class="muted"> · ${o.expectedDate ? 'hẹn ' + esc(U.date(o.expectedDate).slice(0, 5)) : 'chưa hẹn'} · ${U.num(o.lineCount)} dòng</span></label>`).join('')}</div>`;
            m.querySelectorAll('[data-po]').forEach(c => c.onchange = () => { if (c.checked) sel.add(c.dataset.po); else sel.delete(c.dataset.po); paintHead(); paint(); });
          };
          const stateTag = r => { const z = zoneOf(r); return z === 'REJECT' ? UI.tag('Tự không đạt – vượt ngưỡng nhiệt độ', 'red') : z === 'CONDITIONAL' ? UI.tag('Có điều kiện – QA kết luận', 'orange') : r.l.qcRequired ? UI.tag('Chờ QA', 'blue') : ''; };
          const lotCell = (r, i) => (!lotish(r) ? '<span class="small muted">tự tính</span>'
            : `<div class="row-flex" style="gap:6px;flex-wrap:wrap">${r.l.lotControl ? `<input class="input" data-f="lot" data-i="${i}" value="${esc(r.lot)}" placeholder="Lô NCC" style="width:120px">` : ''}${r.l.expiryControl ? `<input class="input" type="date" data-f="exp" data-i="${i}" value="${esc(r.exp)}" style="width:150px" aria-label="Hạn dùng">` : ''}</div><a href="javascript:void 0" class="small" data-apply="${i}">↓ áp dòng dưới</a>`);
          const tempCell = (r, i) => (!cold(r) ? '<span class="small muted">–</span>' : r.tempOwn ? `<input class="input" type="number" step="0.1" data-f="temp" data-i="${i}" value="${has(r.temp) ? r.temp : ''}" style="width:80px">`
            : `<span class="small">theo xe</span> <a href="javascript:void 0" class="small" data-own="${i}">sửa</a>`);
          const cls = r => { const q = num(r.q) || 0; return zoneOf(r) === 'REJECT' || unweighed(r) || (q > 0 && q < dueRemOf(r) - 0.0005) || declDiff(r) ? 'rcv-bad' : q > 0 && ((r.l.lotControl && !r.lot) || (r.l.expiryControl && !r.exp)) ? 'rcv-need' : ''; };
          const paint = () => {
            const vis = visible(), showTemp = vis.some(cold), showLot = vis.some(lotish), cols = 3 + (prepCol ? 1 : 0) + (showTemp ? 1 : 0) + (showLot ? 1 : 0);
            $('#rcvBody').innerHTML = vis.length ? `<div class="table-wrap rcv-table"><table class="table dc-table"><thead><tr><th>Mặt hàng</th><th class="num">Còn phải nhận</th><th>Cân nhận <span class="req">*</span></th>${prepCol ? '<th>Giao sơ chế</th>' : ''}${showTemp ? '<th>Nhiệt độ</th>' : ''}${showLot ? '<th>Lô NCC / HSD</th>' : ''}</tr></thead><tbody>`
              + vis.map(r => {
                const i = rows.indexOf(r), parts = partsOf(r), d = declDiff(r), open = moreOpen(r);
                const need = [r.l.qcRequired ? 'cần QA' : '', r.l.requiresPrep ? 'cần sơ chế' : ''].filter(Boolean).join(' · ');
                return `<tr class="${cls(r)}" data-row="${i}">
                <td data-l="Mặt hàng"><b>${esc(r.l.ingredientName || '')}</b><div class="small muted">${esc(STORAGE[String(r.l.storageType || '').toUpperCase()] || 'Khô')} · ${esc(r.l.unitName || '')} · ${esc(parts.map(p => shortNo(p.purchaseOrderNumber)).join(' + '))}${need ? ' · <b>' + need + '</b>' : ''}</div>
                  <div class="row-flex" style="gap:6px;flex-wrap:wrap">${stateTag(r)}${d ? UI.tag(`Chênh phiếu giao ${d > 0 ? '+' : ''}${U.num(d, 3)}`, d < 0 ? 'red' : 'orange') : ''}<a href="javascript:void 0" class="small" data-more="${i}">${open ? 'Ẩn thông tin thêm ▴' : 'Thêm thông tin ▾'}</a></div></td>
                <td data-l="Còn phải nhận" class="num">${U.num(remainOf(r), 2)}</td>
                <td data-l="Cân nhận *"><input class="input" type="number" min="0" step="any" inputmode="decimal" data-f="q" data-i="${i}" value="${esc(r.q)}" placeholder="${r.l.requiresPrep ? 'cân' : '0'}" style="width:100px">${unweighed(r) ? '<div class="small bad">chưa cân</div>' : ''}</td>
                ${prepCol ? `<td data-l="Giao sơ chế">${r.l.requiresPrep ? `<label class="small" style="display:inline-flex;gap:6px;align-items:center;min-height:36px"><input type="checkbox" data-prep="${i}" ${r.prep ? 'checked' : ''}> ${r.l.qcRequired ? 'khi QA Đạt' : 'Giao ngay'}</label>` : '<span class="small muted">không cần</span>'}</td>` : ''}
                ${showTemp ? `<td data-l="Nhiệt độ">${tempCell(r, i)}</td>` : ''}${showLot ? `<td data-l="Lô NCC / HSD">${lotCell(r, i)}</td>` : ''}</tr>`
                  + (open ? `<tr class="rcv-more"><td colspan="${cols}"><div class="rcv-more-grid">
                    <label class="small">Số trên phiếu giao NCC<input class="input" type="number" min="0" step="any" data-f="decl" data-i="${i}" value="${esc(r.decl)}" placeholder="tùy chọn"></label>
                    ${oneWh ? '' : `<label class="small">Kho nhận dòng này<select class="select" data-f="wh" data-i="${i}">${whs.map(w => `<option value="${w.Id}" ${w.Id === r.wh ? 'selected' : ''}>${esc(w.Name || Store.label('Warehouse', w))}</option>`).join('')}</select></label>`}
                    <label class="small">Nhận xét${zoneOf(r) === 'REJECT' ? ' <span class="req">*</span>' : ''}<input class="input" data-f="rm" data-i="${i}" value="${esc(r.rm)}" placeholder="${zoneOf(r) === 'REJECT' ? 'bắt buộc – tình trạng hàng, đã báo NCC…' : 'tùy chọn'}"></label></div></td></tr>` : '');
              }).join('') + '</tbody></table></div>' : '<div class="muted small">Chọn ít nhất một đơn mua.</div>';
            $('#rcvNote').innerHTML = 'Hàng cần sơ chế phải cân số thực nhận. Lô trống = lô nội bộ, hạn trống = ngày nhận + hạn bảo quản. Dòng vàng = cần nhập lô / hạn, đỏ = thiếu / chênh / chưa cân / vượt ngưỡng nhiệt độ. Người nhận không kết luận QA – hàng cần QA về Chờ QA.';
            $('#rcvSave').disabled = !vis.length;
            m.querySelectorAll('[data-f]').forEach(e => e.addEventListener(e.tagName === 'SELECT' ? 'change' : 'input', () => {
              const r = rows[+e.dataset.i], f = e.dataset.f; r[f] = e.value; if (f === 'q') r.touched = true;
              if (f === 'q' || f === 'decl' || f === 'temp') { const pos = e.selectionStart; paint(); const again = m.querySelector(`[data-f="${f}"][data-i="${e.dataset.i}"]`); if (again) { again.focus(); try { again.setSelectionRange(pos, pos); } catch (_) { /* number input */ } } }
              else { const tr = e.closest('tr'); if (tr && !tr.classList.contains('rcv-more')) tr.className = cls(r); }
            }));
            m.querySelectorAll('[data-prep]').forEach(c => c.onchange = () => { rows[+c.dataset.prep].prep = c.checked; });
            m.querySelectorAll('[data-more]').forEach(a => a.onclick = () => { const r = rows[+a.dataset.more]; r.more = !moreOpen(r); paint(); });
            // Enter ở ô Cân nhận → sang ô Cân nhận dòng dưới (gõ số cân liên tục), dòng cuối → nút Lưu.
            m.querySelectorAll('[data-f="q"]').forEach(e => e.addEventListener('keydown', ev => { if (ev.key !== 'Enter') return; ev.preventDefault(); const all = [...m.querySelectorAll('[data-f="q"]')], nx = all[all.indexOf(e) + 1]; if (nx) { nx.focus(); nx.select(); } else $('#rcvSave').focus(); }));
            m.querySelectorAll('[data-own]').forEach(a => a.onclick = () => { const r = rows[+a.dataset.own]; r.tempOwn = true; r.temp = num(($('#rcvVt') || {}).value); paint(); });
            m.querySelectorAll('[data-apply]').forEach(a => a.onclick = () => {
              const i = +a.dataset.apply, src = rows[i], after = visible().filter(r => rows.indexOf(r) > i && lotish(r));
              after.forEach(r => { if (r.l.lotControl) r.lot = src.lot; if (r.l.expiryControl && src.exp) r.exp = src.exp; });
              paint(); UI.toast(`Đã chép lô / hạn dùng cho ${after.length} dòng dưới`, 'ok');
            });
          };
          paintHead(); paint();
          setTimeout(() => { const f0 = m.querySelector('[data-f="q"]'); if (f0) f0.focus(); }, 0);
          if ($('#rcvVt')) $('#rcvVt').addEventListener('change', paint);
          // D-184 c: chỉ điền dòng không cần sơ chế (hàng đóng gói đếm bao / thùng) – dòng cần sơ chế vẫn phải cân.
          $('#rcvAll').onclick = () => {
            let k = 0; visible().forEach(r => { if (!r.l.requiresPrep && !r.touched) { r.q = String(remainOf(r)); k++; } });
            const left = visible().filter(r => r.l.requiresPrep && !(num(r.q) > 0)).length;
            paint(); UI.toast(k ? `Đã điền ${k} dòng hàng đóng gói = số còn phải nhận${left ? ` – ${left} dòng cần sơ chế vẫn phải cân` : ''}` : 'Không có dòng hàng đóng gói – mọi dòng phải cân', k ? 'ok' : 'warn');
          };
          const pop = $('#rcvPop');
          $('#rcvMore').onclick = e => { e.stopPropagation(); pop.classList.toggle('on'); };
          m.addEventListener('click', e => { if (!e.target.closest('.rcv-mwrap')) pop.classList.remove('on'); });
          $('#rcvTpl').onclick = () => { pop.classList.remove('on'); Store.download('PurchaseOrder/DeliveryNoteTemplate', { supplierId: b.supplierId }); };
          $('#rcvUp').onclick = () => { pop.classList.remove('on'); $('#rcvFile').click(); };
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
                sum[rows.indexOf(row)] = (sum[rows.indexOf(row)] || 0) + (Number(d.quantity) || 0);
                if (d.supplierLotNumber && row.l.lotControl) row.lot = d.supplierLotNumber;
                if (d.expiryDate && row.l.expiryControl) row.exp = U.day(d.expiryDate);
              });
              // D-184 c: chỉ điền "Số trên phiếu giao NCC" – số nhận vẫn phải cân / đếm (hàng đóng gói: "Nhận đủ hàng đóng gói").
              Object.entries(sum).forEach(([i, q]) => { rows[+i].decl = String(q); });
              $('#rcvXls').innerHTML = `<div class="notice ${bad.length ? 'warn' : 'ok'} mb">${I('file')}<div>Phiếu giao NCC: điền số trên phiếu giao cho ${Object.keys(sum).length} mặt hàng – cân / nhập số nhận rồi Lưu${bad.length ? ` · <b>${bad.length} dòng không khớp</b> – nhập tay:<br>` + bad.slice(0, 8).map(d => `Dòng ${d.row}: ${esc([d.purchaseOrderNumber, d.itemCode, d.itemName].filter(Boolean).join(' · '))} – ${esc(d.problem || 'không khớp')}`).join('<br>') : ''}</div></div>`;
              paintHead(); paint();
            });
          };
          const save = shortDecision => {
            const vt = num(($('#rcvVt') || {}).value), out = [], short = [];
            for (const r of visible()) {
              const q = num(r.q) || 0, name = r.l.ingredientName || '';
              if (q <= 0) {
                if (unweighed(r)) return UI.toast(`Chưa ${r.l.requiresPrep ? 'cân' : 'nhập số nhận'} ${esc(name)} – ${r.l.requiresPrep ? 'hàng cần sơ chế phải cân số thực nhận' : 'nhập số nhận hoặc bấm "Nhận đủ hàng đóng gói"'}`, 'err');
                continue;
              }
              if (q > remainOf(r) * 1.5) return UI.toast(`${esc(name)}: số nhận ${U.num(q, 2)} vượt xa số còn phải nhận (${U.num(remainOf(r), 2)})`, 'err');
              if (zoneOf(r) === 'REJECT' && String(r.rm || '').trim().length < 3) { r.more = true; paint(); return UI.toast(`${esc(name)}: nhiệt độ vượt ngưỡng loại – hàng tự Không đạt, ghi nhận xét (tình trạng hàng, đã báo NCC…)`, 'err'); }
              if (has(num(r.decl)) && num(r.decl) < 0) return UI.toast(`${esc(name)}: số trên phiếu giao NCC không được âm`, 'err');
              if (q < dueRemOf(r) - 0.0005) short.push(`${esc(name)}: còn phải nhận ${U.num(dueRemOf(r), 2)}, nhận ${U.num(q, 2)}`);
              out.push({ ingredientId: r.l.ingredientId, listPurchaseOrderLineId: partsOf(r).map(p => p.purchaseOrderLineId), receivedQuantity: q, supplierLotNumber: r.l.lotControl && r.lot ? r.lot : null,
                expiryDate: r.l.expiryControl && r.exp ? r.exp : null, temperatureC: cold(r) && r.tempOwn ? num(r.temp) : null, result: null, acceptedQuantity: null, remark: r.rm || null,
                supplierDeclaredQuantity: num(r.decl), warehouseId: oneWh ? null : r.wh || null, sendToPrep: prepCol && r.l.requiresPrep ? !!r.prep : null });
            }
            if (!out.length) return UI.toast('Cân / nhập số nhận cho ít nhất một dòng (hàng đóng gói: "Nhận đủ hàng đóng gói")', 'err');
            // SCB-1.3 (#24): nhận ít hơn số đến hẹn → hỏi Chờ NCC giao bù / Đóng phần thiếu (cả hai đều lập sự cố "Giao thiếu").
            if (short.length && !shortDecision) {
              return UI.modal({
                title: 'Nhận thiếu so với đơn mua', size: 'sm',
                body: `<p style="margin-top:0">Các dòng nhận ít hơn số còn phải nhận của đơn đã đến hẹn:</p><div class="small">${short.join('<br>')}</div><p class="small muted">Hệ thống lập sự cố nhà cung cấp "Giao thiếu". Chọn cách xử lý phần thiếu:</p>`,
                foot: '<button class="btn" data-close>Quay lại sửa</button><button class="btn" id="shClose">Đóng phần thiếu</button><button class="btn primary" id="shTop">Chờ NCC giao bù</button>',
                onMount: (mm, cl) => { mm.querySelector('#shTop').onclick = () => { cl(); save('TOP_UP'); }; mm.querySelector('#shClose').onclick = () => { cl(); save('CLOSE'); }; },
              });
            }
            const tem = $('#rcvTem').checked;
            if (APP.autoLabelSet) APP.autoLabelSet(tem);
            $('#rcvSave').disabled = true;
            Store.act('GoodsReceipt/CreateMany', { json: { warehouseId: ($('#rcvWh') || {}).value || defWh, receiptDate: U.iso(new Date()), vehicleTemperatureC: vt, supplierInvoiceNo: $('#rcvInv').value.trim() || null, conclude: false, shortDecision: shortDecision || null, listLine: out }, tables: TABLES }).then(r => {
              if (!r.ok) { $('#rcvSave').disabled = false; return; }
              const d = (r.res && r.res.data) || r.data || {}, w = d.listWarning || [], iss = d.listIssue || [];
              const issTxt = iss.length ? '<br>Đã lập sự cố nhà cung cấp: ' + iss.map(i => esc((i.issueTypeName || i.issueType || '') + (i.purchaseOrderNumber ? ' – ' + i.purchaseOrderNumber : ''))).join(', ') : '';
              const prepTxt = b.prepFull ? (out.some(o => o.sendToPrep) ? '<br>Hàng cần sơ chế đã giao Tổ sơ chế (hàng chờ QA: giao khi QA Đạt)' : '') : '';
              const msg = esc((r.res && r.res.responseMessage) || 'Đã nhận hàng') + issTxt + prepTxt + (w.length ? '<br><span class="small">' + w.slice(0, 6).map(esc).join('<br>') + '</span>' : '');
              close(); APP.refresh();
              // D-184 g: Hoàn tác 10 giây cả khi có cảnh báo / sự cố tự lập (máy chủ hủy luôn sự cố do chính lần lưu lập, chưa ai xử lý).
              const ids = (d.listReceipt || []).map(z => (z.goodsReceipt || {}).id).filter(Boolean);
              if (ids.length) UI.undoToast(msg, () => Store.act('GoodsReceipt/Undo', { json: { listId: ids }, tables: TABLES }).then(u => { if (u.ok) APP.refresh(); }), 10);
              else UI.toast(msg, w.length || iss.length ? 'warn' : 'ok');
              if (APP.lotLabelsAfterReceive) APP.lotLabelsAfterReceive(d.listReceipt || []); // LOT-TAG-1 (D-152 d) – theo ô "In tem khi lưu"
            });
          };
          $('#rcvSave').onclick = () => save(null);
        },
      });
    });
  };

  // ================= Sổ "Phiếu nhận hàng" (KHO-3.6 – D-184 a; D-185 d: dùng lại cho tab Nhận hàng của Chứng từ kho) =================
  // Chỉ tra cứu: tab Tất cả · Hôm nay · Chờ QA · Đang nhập – sơ chế · Đã nhập kho (+ Đã hủy khi có); ô tìm (số phiếu, NCC, số hóa đơn NCC, số đơn mua, mặt hàng)
  // → Nhà cung cấp → Ngày nhận; bấm dòng → trang chi tiết phiếu (‹ n / N ›). Tải 1 lần phiếu 90 ngày gần nhất (GoodsReceipt/GetAll – tối đa 500), lọc tại trình duyệt.
  const STAGE = { QC: 'Chờ QA', INTAKE: 'Đang nhập – sơ chế', POSTED: 'Đã nhập kho', CANCELLED: 'Không nhập kho' };
  const stageOf = r => (r.status === 'Cancelled' || r.status === 'Rejected' ? 'CANCELLED' : r.status === 'QCPending' ? 'QC' : r.inIntake || r.status === 'Accepted' || r.status === 'PartiallyAccepted' ? 'INTAKE' : r.status === 'Posted' ? 'POSTED' : 'OTHER');
  APP.grStage = { of: r => stageOf(r), label: STAGE }; // KHO-4.3: Chứng từ kho › Nhận hàng dùng chung chặng
  const hm = d => (d ? String(d).slice(11, 16) : '');
  APP.grBook = (body, tabsEl, opt) => {
    opt = opt || {};
    const t = U.day(Store.ctx.date || new Date()), yd = U.addDays(t, -1), d7 = U.addDays(t, -6), d30 = U.addDays(t, -29);
    const PD = { today: 'Hôm nay', yd: 'Hôm qua', d7: '2 – 7 ngày trước', d30: '8 – 30 ngày trước', old: '31 – 90 ngày trước' };
    return Store.query('GoodsReceipt/GetAll', { Page: 1, PageSize: 500, FromReceiptDate: U.addDays(t, -89), SortField: 'receiptDate', SortOrder: 'descend' }).then(x => {
      if (!body.isConnected) return null;
      if (!x.ok) { body.innerHTML = `<div class="muted">${esc(x.message || 'Không tải được phiếu nhận hàng')}</div>`; return null; }
      const rows = (x.list || (Array.isArray(x.data) ? x.data : [])).map(r => Object.assign({ Id: r.id }, r));
      const day = r => U.day(r.receiptDate);
      const qtyTxt = (v, r) => (has(v) && r.unitName ? `${U.num(v, 2)} ${esc(r.unitName)}` : has(v) ? `${U.num(r.lineCount || 0)} dòng` : '–');
      const stockCell = r => { const s = stageOf(r); return s === 'POSTED' ? qtyTxt(r.acceptedTotal, r) : s === 'INTAKE' ? '<span class="small">đang nhập</span>' : s === 'CANCELLED' ? '0' : '<span class="muted">–</span>'; };
      const stTag = r => { const s = stageOf(r); return s === 'INTAKE' ? UI.tag(STAGE.INTAKE, 'blue') : s === 'QC' ? UI.tag(STAGE.QC, 'orange') : UI.badge(r.status, 'GoodsReceipt', 'Status'); };
      const tabs = [{ k: 'all', label: 'Tất cả', pred: () => true }, { k: 'today', label: 'Hôm nay', pred: r => day(r) === t },
        { k: 'QC', label: STAGE.QC, warn: true, pred: r => stageOf(r) === 'QC' }, { k: 'INTAKE', label: STAGE.INTAKE, pred: r => stageOf(r) === 'INTAKE' },
        { k: 'POSTED', label: STAGE.POSTED, pred: r => stageOf(r) === 'POSTED' }];
      if (rows.some(r => stageOf(r) === 'CANCELLED')) tabs.push({ k: 'CANCELLED', label: STAGE.CANCELLED, pred: r => stageOf(r) === 'CANCELLED' });
      const tbl = UI.table(body, {
        rows, navKey: 'scm-gr', sort: 'at', dir: -1,
        list2: { item: 'phiếu nhận', unit: 'phiếu', placeholder: 'Tìm số phiếu, NCC, số hóa đơn NCC, số đơn mua, mặt hàng…', tabsEl,
          tabs, filters: [{ k: 'sup', label: 'Nhà cung cấp', get: r => r.supplierName || 'Khác' },
            { k: 'pd', label: 'Ngày nhận', get: r => { const v = day(r); return v === t ? 'today' : v === yd ? 'yd' : v >= d7 ? 'd7' : v >= d30 ? 'd30' : 'old'; }, order: Object.keys(PD), fmt: v => PD[v] }],
          searchText: r => [r.receiptNumber, r.supplierName, r.note, r.purchaseOrderNumber, r.itemNames].join(' ') },
        cols: [{ k: 'receiptNumber', label: 'Số phiếu', render: r => `<span class="dl-code">${esc(r.receiptNumber || '')}</span>${r.purchaseOrderNumber ? `<div class="small muted">${esc(r.purchaseOrderNumber)}</div>` : ''}` },
          { k: 'supplierName', label: 'Nhà cung cấp' },
          { k: 'at', label: 'Nhận lúc', text: r => U.date(r.receiptDate), sortv: r => r.receiptDate || '', render: r => `${U.date(r.receiptDate).slice(0, 5)} ${hm(r.receiptDate)}` },
          { k: 'itemNames', label: 'Mặt hàng', render: r => `<div class="dl-one" title="${esc(r.itemNames || '')}">${esc(r.itemNames || '–')}</div>${r.lineCount > 1 ? `<div class="small muted">${U.num(r.lineCount)} mặt hàng</div>` : ''}` },
          { k: 'rcv', label: 'Cân nhận', num: true, text: () => '', sortv: r => +r.receivedTotal || 0, render: r => qtyTxt(r.receivedTotal, r) },
          { k: 'stock', label: 'Nhập kho', num: true, text: () => '', sortv: r => +r.acceptedTotal || 0, render: stockCell },
          { k: 'st', label: 'Trạng thái', text: r => STAGE[stageOf(r)] || UI.statusVi('GoodsReceipt', 'Status', r.status) || '', sortv: r => ['QC', 'INTAKE', 'POSTED', 'OTHER', 'CANCELLED'].indexOf(stageOf(r)), render: stTag }],
        onRow: id => { if (APP.D360 && APP.D360.rememberList) APP.D360.rememberList(); APP.go('scm-gr-detail?id=' + encodeURIComponent(id)); },
      });
      const want = opt.tab && tabs.some(z => z.k === opt.tab) ? opt.tab : null;
      if (want && tbl.state.tab !== want && APP._restoreList !== 'scm-gr') { tbl.state.tab = want; tbl.render(); }
      return tbl;
    });
  };
  const baseGr = APP.SCREENS['scm-gr'];
  APP.register('scm-gr', (el, f, p) => {
    if (!Store.isLive) return baseGr(el, f, p);
    if (p && p.id) return APP.go('scm-gr-detail?id=' + encodeURIComponent(p.id)); // link cũ #/scm-gr?id=
    el.innerHTML = APP.header(f, '', { noNote: true, sub: 'Sổ phiếu nhận hàng – chỉ tra cứu. Nhận hàng làm ở Kho hôm nay; QA kết luận ở Phê duyệt › Kiểm tra hàng nhập.' })
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="grBook"><div class="small muted">Đang tải…</div></div></div>';
    APP.grBook(el.querySelector('#grBook'), el.querySelector('[data-dltabs]'), { tab: p && p.tab });
  });
})();

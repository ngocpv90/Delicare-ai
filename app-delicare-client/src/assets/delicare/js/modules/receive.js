/* Form "Nhận hàng · <NCC>" – KHO-3.7 (D-186 – anh chốt 11/12/2026 22:41): NHẬN THEO NGOẠI LỆ (phương án B), làm lại theo mockup
 * docs/frontend-handoff/assets/form-nhan-hang/index.html (bản 8). Mở từ Kho hôm nay (dòng nhóm NCC → Nhận hàng). Lưu → GoodsReceipt/CreateMany (máy chủ chia về từng đơn).
 * - Dòng đúng không phải làm gì, chỉ sửa dòng sai. 2 khối: ① Hàng cân (máy chủ phân loại – Cần sơ chế / đơn vị khối lượng) điền sẵn số còn phải nhận (chữ xám
 *   "chờ xác nhận") → "✓ khớp" / "Đã cân – khớp n dòng" hoặc gõ số (gõ = xác nhận); dòng "Cân thật" (máy chủ chọn ngẫu nhiên) ô trống, bắt buộc gõ.
 *   ② Hàng đóng gói điền sẵn (số trên phiếu giao NCC nếu đã tải Excel, không thì số còn phải nhận), gập khi nhiều dòng: chip dòng khác số, tìm (Enter nhảy ô số),
 *   "Chỉ dòng chênh lệch", "Dán cột số từ Excel…" (xem trước, mã không khớp báo đỏ không áp dụng), tối đa 60 dòng / lần.
 * - Cách nhập từng dòng gửi máy chủ (entryMethod TYPED / CONFIRMED – ghi nhật ký; dòng Cân thật gửi xác nhận → máy chủ từ chối).
 * - Giữ cổng chặn D-184: chỉ kho nhận hàng NCC (không kho bảo quản), người nhận không kết luận QA, Hoàn tác 10 giây (hủy cả sự cố tự lập), giao sơ chế mặc định, In tem khi lưu.
 * - Phím: Enter sang ô số dòng dưới, Ctrl + Enter lưu. 390 px: mỗi mặt hàng một thẻ (CSS .rcv8). Quét mã vạch NSX: GAP-BARCODE-1 (chưa có cột) – tìm theo mã hàng. */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc;
  const has = v => v !== null && v !== undefined && v !== '';
  const TABLES = ['GoodsReceipt', 'GoodsReceiptLine', 'QCInspection', 'QCInspectionLine', 'PurchaseOrder', 'PurchaseOrderLine', 'MaterialLot', 'InventoryBalance', 'InventoryTransaction', 'SupplierIssue'];
  const num = v => (has(v) ? Number(String(v).replace(',', '.')) : null);
  /** Số gõ trong ô: "12,5" / "12.5" / "1.234,5"; trống = null; sai / âm = NaN. */
  const parse = s => { const t0 = String(s ?? '').trim(); if (!t0) return null; const t = t0.includes(',') ? t0.replace(/\./g, '').replace(',', '.') : t0; const v = Number(t); return isFinite(v) && v >= 0 ? v : NaN; };
  const toIn = v => (has(v) ? String(Math.round(Number(v) * 1000) / 1000).replace('.', ',') : '');
  const fold = s => String(s || '').normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/[đĐ]/g, 'd').toLowerCase();
  const eq0 = d => Math.abs(d) < 0.0005;
  const COLD = { CHILLED: 'Hàng mát', FROZEN: 'Hàng đông' };
  const PAGE = 60, OPEN_MAX = 10;
  /** KHO-3.6 (D-184 d): kho nhận hàng NCC = kho đang dùng, không phải kho bảo quản (WarehouseType KITCHEN). */
  // PREP-2.2 (WH-E11-3): kho [DEMO] không lẫn vào ô Kho nhận (chỉ còn kho demo thì vẫn hiện để màn demo dùng được).
  APP.receivingWarehouses = () => {
    const all = Store.rows('Warehouse').filter(w => !w.IsDeleted && (!w.Status || w.Status === 'Active') && String(w.WarehouseType || '').toUpperCase() !== 'KITCHEN');
    const real = all.filter(w => !/^\s*\[DEMO\]/i.test(w.Name || ''));
    return real.length ? real : all;
  };

  APP.rcvOpen = src => {
    Promise.all([Store.query('PurchaseOrder/GetReceivingBundle', src), Store.ensure('Warehouse')]).then(([x]) => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được đơn mua của NCC'), 'err');
      const b = x.data, orders = b.listOrder || [];
      const sel = new Set(orders.filter(o => o.due || o.matched).map(o => o.purchaseOrderId));
      if (!sel.size && orders.length) sel.add(orders[0].purchaseOrderId);
      const whs = APP.receivingWarehouses();
      const raw = APP.rawWarehouseId && APP.rawWarehouseId();
      const defWh = [b.defaultWarehouseId, raw, (whs.find(w => w.WarehouseType === 'RAW') || {}).Id, (whs[0] || {}).Id].find(id => id && whs.some(w => w.Id === id));
      const prepCol = !!b.prepFull && (b.listLine || []).some(l => l.requiresPrep);
      const S = { wh: defWh, inv: '', vt: '', vca: '', src: 'ord', hasDecl: false, open: null, q: '', onlyDiff: false, xls: '', tried: false };
      const rows = (b.listLine || []).map((l, k) => ({ k, l, w: l.weigh !== false, spot: !!l.spotCheck, q: '', pre: false, chk: false, touched: false, decl: '', lot: '', exp: '', temp: '', rm: '', sq: '', prep: true, more: false,
        wh: whs.some(w => w.Id === l.defaultWarehouseId) ? l.defaultWarehouseId : null }));
      const dueSet = new Set(orders.filter(o => o.due).map(o => o.purchaseOrderId));
      const partsOf = r => (r.l.listPart || []).filter(p => sel.has(p.purchaseOrderId));
      const dueRemOf = r => partsOf(r).filter(p => dueSet.has(p.purchaseOrderId)).reduce((s, p) => s + p.remaining, 0);
      const remainOf = r => partsOf(r).reduce((s, p) => s + p.remaining, 0);
      // MH-1.7 (D-217 h): phần đã gộp vào đơn nhưng chưa báo NCC – NCC có thể chưa giao → không điền sẵn, không tính thiếu.
      const waitOf = r => (partsOf(r).length ? Number(r.l.notNotified) || 0 : 0);
      const expOf = r => Math.max(0, remainOf(r) - waitOf(r));
      const waitHtml = r => (r.l.waitText ? `<span class="rcv-wait">${esc(r.l.waitText)}</span>` : '');
      const visible = () => rows.filter(r => partsOf(r).length);
      const unit = r => r.l.unitName || '';
      const cold = r => has(r.l.tempAcceptMax);
      const zoneOf = r => { if (!cold(r)) return ''; const t = has(r.temp) ? num(r.temp) : num(S.vt); if (!has(t) || isNaN(t)) return ''; return has(r.l.tempConditionalMax) && t > r.l.tempConditionalMax ? 'REJECT' : t > r.l.tempAcceptMax ? 'CONDITIONAL' : 'ACCEPT'; };
      const declDiff = r => { const d = num(r.decl), v = parse(r.q); return has(d) && !isNaN(d) && v !== null && !isNaN(v) && !eq0(v - d) ? v - d : null; };
      // Điền sẵn (D-186 b, e): hàng cân = số còn phải nhận (chờ xác nhận), dòng Cân thật để trống; đóng gói = phiếu giao NCC / còn phải nhận. Dòng đã sửa giữ nguyên.
      const prefill = () => rows.forEach(r => {
        if (r.touched) return;
        const rem = expOf(r);
        if (r.w) { r.chk = false; r.pre = !r.spot && rem > 0; r.q = r.pre ? toIn(rem) : ''; }
        else { const d = num(r.decl); r.q = toIn(S.src === 'dn' && has(d) ? d : rem); }
      });
      const st = r => {
        const v = parse(r.q); if (v === null) return { k: 'empty' }; if (isNaN(v)) return { k: 'err' };
        const rem = expOf(r), d = v - rem;
        if (r.w && r.pre && !r.chk) return { k: 'pre', v, d };
        return { k: 'ok', v, d, pct: rem ? d / rem * 100 : 0 };
      };
      const diffHtml = (r, s) => {
        if (s.k !== 'ok') return '<span class="rcv-nil">—</span>';
        if (eq0(s.d)) return '<span class="rcv-dok">✓ Đủ</span>';
        const p = Math.round(Math.abs(s.pct) * 10) / 10;
        // UF2-Y (WH2-E11-2): thiếu nhưng phần đã tới hẹn đã đủ (giao sớm một phần) → máy chủ không lập sự cố Giao thiếu (SCB-1.3) – ghi rõ để kho không chờ sự cố.
        const early = s.d < 0 && r.l.dueRemaining != null && s.v >= Number(r.l.dueRemaining) - 1e-6;
        return `<span class="${s.d < 0 && p >= 5 && !early ? 'rcv-dbad' : 'rcv-dwarn'} num">${s.d > 0 ? '+' : '−'}${U.num(Math.abs(s.d), 2)} ${esc(unit(r))}<small>${s.d < 0 ? 'thiếu' : 'dư'} ${U.num(p, 1)}%${early ? ' · chưa tới hẹn giao – chưa lập sự cố' : ''}</small></span>`;
      };
      const needExp = r => r.l.expiryControl && !r.exp && (parse(r.q) || 0) > 0;
      // QA-1.1 (D-190 b ②): QA hậu kiểm – vùng có điều kiện kho tự xử lý, bắt buộc ghi khắc phục.
      const pr = !!b.qcPostReview, needRm = z => z === 'REJECT' || (pr && z === 'CONDITIONAL');
      // PREP-2.2 (WH-E11-2): dòng lấy nhiệt độ thùng xe (không đo riêng) ở vùng có điều kiện → dùng 1 ô khắc phục chung cho cả xe.
      const byVehicle = r => cold(r) && !has(r.temp) && has(S.vt);
      const sharedCa = r => pr && byVehicle(r) && zoneOf(r) === 'CONDITIONAL' && String(S.vca || '').trim().length >= 3;
      const rmOf = r => String(r.rm || '').trim() || (sharedCa(r) ? String(S.vca).trim() : '');
      const needRowRm = r => needRm(zoneOf(r)) && !sharedCa(r);
      const vehCond = () => pr && visible().some(r => byVehicle(r) && zoneOf(r) === 'CONDITIONAL');
      const needSq = r => !!r.l.needsStockQuantity && (parse(r.q) || 0) > 0;
      const moreOpen = r => r.more || needRowRm(r) || declDiff(r) !== null || (needSq(r) && !(num(r.sq) > 0));
      const ordersOf = r => (sel.size > 1 ? `<span class="muted"> · ${esc(partsOf(r).map(p => String(p.purchaseOrderNumber || '').split('-').pop()).join(' + '))}</span>` : '');
      // XNK-1.5 (D-218 b, l): mỗi dòng ghi rõ loại hàng; danh mục khai thiếu → cảnh báo (máy chủ giữ lô chờ sơ chế + giao việc); đơn vị mua ≠ đơn vị kho → hiện cả hai.
      const kindTag = r => UI.tag(r.l.prepKindName || (r.l.requiresPrep ? 'Cần sơ chế' : 'Không cần sơ chế'), r.l.prepKind === 'PREP' || r.l.requiresPrep ? 'green' : '')
        + (r.l.catalogProblem ? ' ' + `<span class="tag red" title="${esc(r.l.catalogProblem)}">Danh mục khai thiếu – giữ chờ sơ chế</span>` : '')
        + (r.l.stockFactor && r.l.stockUnitName ? ' ' + UI.tag(`1 ${unit(r)} = ${U.num(r.l.stockFactor, 3)} ${r.l.stockUnitName}`) : r.l.needsStockQuantity ? ' ' + UI.tag(`Chưa khai quy đổi – nhập số ${r.l.stockUnitName || 'đơn vị kho'}`, 'orange') : '');
      const tagsOf = r => (r.l.splitOrderId ? UI.tag('Đơn tách – giao riêng', 'purple') + ' ' : '') + (r.w ? [kindTag(r), r.l.qcRequired ? UI.tag(pr ? 'Hậu kiểm ưu tiên' : 'Cần QA', 'blue') : '', COLD[String(r.l.storageType || '').toUpperCase()] ? UI.tag(COLD[String(r.l.storageType).toUpperCase()], 'orange') : '', r.spot ? UI.tag('Cân thật', 'red') : '']
        : [UI.tag('Đóng gói'), kindTag(r), r.l.qcRequired ? UI.tag(pr ? 'Hậu kiểm ưu tiên' : 'Cần QA', 'blue') : '', COLD[String(r.l.storageType || '').toUpperCase()] ? UI.tag(COLD[String(r.l.storageType).toUpperCase()], 'orange') : '', `<span class="muted">${esc(r.l.supplierMaterialCode || r.l.ingredientCode || '')}</span>`]).filter(Boolean).join(' ');
      const qcls = (r, s) => ['rcv-qty', s.k === 'err' ? 'err' : '', s.k === 'pre' ? 'pre' : '', s.k === 'empty' && r.w ? 'req' : ''].filter(Boolean).join(' ');
      const msgOf = (r, s) => (s.k === 'err' ? 'Số không hợp lệ' : s.k === 'empty' && r.w && S.tried ? (r.spot ? 'Dòng Cân thật – bắt buộc gõ số cân' : 'Chưa cân') : '');
      const rowHtml = r => {
        const s = st(r), cols = r.w ? 4 + (prepCol ? 1 : 0) + 1 : 5;
        const z = zoneOf(r), dd = declDiff(r);
        return `<tr class="rcv-row" data-r="${r.k}"><td class="l" data-l="Mặt hàng"><div class="rcv-nm">${esc(r.l.ingredientName || '')}${ordersOf(r)}<small>${tagsOf(r)}${z === 'REJECT' ? ' ' + UI.tag('Vượt ngưỡng nhiệt độ – tự Không đạt', 'red') : z === 'CONDITIONAL' ? ' ' + UI.tag(pr ? 'Nhiệt độ có điều kiện – ghi khắc phục' : 'Nhiệt độ có điều kiện – QA kết luận', 'orange') : ''}${dd !== null ? ' ' + UI.tag(`Chênh phiếu giao ${dd > 0 ? '+' : '−'}${U.num(Math.abs(dd), 2)}`, dd < 0 ? 'red' : 'orange') : ''}</small></div></td>
          <td class="num" data-l="Còn phải nhận">${U.num(expOf(r), 2)} ${esc(unit(r))}${waitHtml(r)}</td>
          <td data-l="Thực nhận"><span class="${qcls(r, s)}"><input inputmode="decimal" autocomplete="off" data-q="${r.k}" value="${esc(r.q)}" placeholder="${r.w ? 'Cân' : ''}" aria-label="Thực nhận ${esc(r.l.ingredientName || '')}"><span>${esc(unit(r))}</span></span>${s.k === 'pre' ? `<button type="button" class="rcv-mini" data-ok="${r.k}" title="Đã cân, khớp số này">✓ khớp</button>` : ''}<span class="rcv-msg">${msgOf(r, s)}</span></td>
          <td class="rcv-d" data-l="Chênh lệch">${diffHtml(r, s)}</td>
          ${r.w && prepCol ? `<td data-l="Giao sơ chế">${r.l.requiresPrep ? `<input type="checkbox" class="rcv-chk" data-prep="${r.k}" ${r.prep ? 'checked' : ''} title="${r.l.qcRequired && !pr ? 'Giao sơ chế khi QA Đạt' : 'Giao Tổ sơ chế ngay khi lưu'}" aria-label="Giao sơ chế">` : ''}</td>` : ''}
          <td class="rcv-mc"><button type="button" class="rcv-more ${needRowRm(r) ? 'on' : ''}" data-more="${r.k}" title="Lô NCC, hạn dùng, số trên phiếu giao, nhận xét" aria-label="Thông tin thêm">⋯</button></td></tr>`
          + (moreOpen(r) ? `<tr class="rcv-ex" data-x="${r.k}"><td colspan="${cols}"><div class="rcv-exg">
            ${r.l.lotControl ? `<label>Lô NCC<input class="input" data-f="lot" data-i="${r.k}" value="${esc(r.lot)}" placeholder="Trống = lô nội bộ"></label>` : ''}
            ${r.l.needsStockQuantity ? `<label>Số theo đơn vị kho (${esc(r.l.stockUnitName || '')}) <span class="req">*</span><input class="input ${needSq(r) && !(num(r.sq) > 0) ? 'req' : ''}" inputmode="decimal" data-f="sq" data-i="${r.k}" value="${esc(r.sq)}" placeholder="Chưa khai quy đổi ${esc(unit(r))} → ${esc(r.l.stockUnitName || '')}"></label>` : ''}
            ${r.l.expiryControl ? `<label>Hạn dùng<input class="input ${needExp(r) ? 'req' : ''}" type="date" data-f="exp" data-i="${r.k}" value="${esc(r.exp)}"></label>` : ''}
            <label>Số trên phiếu giao<input class="input" inputmode="decimal" data-f="decl" data-i="${r.k}" value="${esc(r.decl)}" placeholder="Không bắt buộc"></label>
            ${cold(r) ? `<label>Nhiệt độ riêng (°C)<input class="input" inputmode="decimal" data-f="temp" data-i="${r.k}" value="${esc(r.temp)}" placeholder="Theo thùng xe"></label>` : ''}
            ${whs.length > 1 ? `<label>Kho nhận dòng này<select class="select" data-f="wh" data-i="${r.k}"><option value="">Theo kho nhận chung</option>${whs.map(w => `<option value="${w.Id}" ${w.Id === r.wh ? 'selected' : ''}>${esc(w.Name || Store.label('Warehouse', w))}</option>`).join('')}</select></label>` : ''}
            <label>${pr && z === 'CONDITIONAL' ? 'Khắc phục' + (sharedCa(r) ? ' (trống = dùng khắc phục chung cả xe)' : '') : 'Nhận xét'}${needRowRm(r) ? ' <span class="req">*</span>' : ''}<input class="input" data-f="rm" data-i="${r.k}" value="${esc(r.rm)}" placeholder="${z === 'REJECT' ? 'Bắt buộc – tình trạng hàng, đã báo NCC…' : pr && z === 'CONDITIONAL' ? 'Bắt buộc – vd chuyển tủ đông, dùng trước ca' : 'Không bắt buộc'}"></label>
          </div></td></tr>` : '');
      };
      const head = () => {
        const os = orders.filter(o => sel.has(o.purchaseOrderId)), vis = visible(), W = vis.filter(r => r.w).length;
        const today = new Date(); today.setHours(0, 0, 0, 0);
        const late = os.map(o => o.expectedDate ? { o, d: new Date(o.expectedDate) } : null).filter(Boolean).sort((a, z) => a.d - z.d)[0];
        let lateDays = 0, when = 'chưa hẹn giờ giao';
        if (late) {
          const d0 = new Date(late.d); d0.setHours(0, 0, 0, 0);
          lateDays = Math.round((today - d0) / 864e5);
          const hm = late.d.getHours() || late.d.getMinutes() ? String(late.d.getHours()).padStart(2, '0') + ':' + String(late.d.getMinutes()).padStart(2, '0') : '';
          when = 'hẹn ' + (lateDays === 0 ? (hm ? hm + ' ' : '') + 'hôm nay' : (hm ? hm + ' ' : '') + U.date(late.o.expectedDate).slice(0, 5));
        }
        return { os, late, lateDays, title: `Nhận hàng · ${esc(b.supplierName || '')}${lateDays > 0 ? ' ' + UI.tag(`Quá hẹn ${lateDays} ngày`, 'red') : ''}`,
          sub: `${os.length} đơn mua · ${vis.length} mặt hàng (${W} hàng cân · ${vis.length - W} hàng đóng gói) · ${when}` };
      };
      prefill();
      const h0 = head();
      UI.modal({
        title: h0.title, sub: h0.sub, size: 'lg',
        body: '<div class="rcv8" id="rcvRoot"></div><input type="file" id="rcvFile" accept=".xlsx" hidden>',
        foot: `<span class="rcv-prog" id="rcvProg"></span><label class="rcv-tgl"><input type="checkbox" class="rcv-chk" id="rcvTem" ${!APP.autoLabelOn || APP.autoLabelOn() ? 'checked' : ''}> In tem khi lưu</label><button class="btn" data-close>Hủy</button><button class="btn primary" id="rcvSave">Lưu</button>`,
        onMount: (m, close) => {
          const $ = s => m.querySelector(s);
          const dlg = m.closest('.modal-dialog'); if (dlg) dlg.classList.add('rcv8-dlg');
          const rowOf = k => rows[+k];
          const packOpen = P => S.open !== null ? S.open || !!S.q || S.onlyDiff : P.length <= OPEN_MAX || !!S.q || S.onlyDiff;
          const isPDiff = r => { const s = st(r); return s.k === 'ok' && !eq0(s.d); };
          const pShown = P => { const q = fold(S.q); return P.filter(r => (!q || fold([r.l.ingredientName, r.l.ingredientCode, r.l.supplierMaterialCode].join(' ')).includes(q)) && (!S.onlyDiff || isPDiff(r))); };
          const packBody = P => {
            const list = pShown(P);
            return `<div class="rcv-pwrap"><table class="rcv-t"><thead><tr><th class="l">Mặt hàng</th><th>Còn phải nhận</th><th>Thực nhận</th><th>Chênh lệch</th><th class="rcv-mc"></th></tr></thead><tbody>${list.slice(0, PAGE).map(rowHtml).join('') || '<tr><td colspan="5" class="l muted">Không có dòng phù hợp.</td></tr>'}</tbody></table>${list.length > PAGE ? `<div class="small muted rcv-more-n">Hiện ${PAGE} / ${U.num(list.length)} dòng – gõ tìm để thu hẹp.</div>` : ''}</div>`;
          };
          const chips = P => { const d = P.filter(isPDiff); return d.length ? d.slice(0, 3).map(r => { const s = st(r); return `<span class="rcv-chip">${esc(r.l.ingredientName || '')} · <b class="${s.d < 0 ? 'rcv-dbad' : 'rcv-dwarn'}">${s.d > 0 ? '+' : '−'}${U.num(Math.abs(s.d), 2)} ${esc(unit(r))}</b></span>`; }).join('') + (d.length > 3 ? `<span class="small muted">+${d.length - 3} dòng</span>` : '') : '<span class="small muted">Không có dòng nào khác số đặt.</span>'; };
          const render = () => {
            const h = head(), vis = visible(), W = vis.filter(r => r.w), P = vis.filter(r => !r.w), open = packOpen(P);
            const t = m.querySelector('.modal-title'), sd = m.querySelector('.modal-header .panel-desc'); if (t) t.innerHTML = h.title; if (sd) sd.innerHTML = h.sub;
            $('#rcvRoot').innerHTML = (h.lateDays > 0 ? `<div class="notice warn rcv-alert">${I('alert')}<div>Đơn mua <b style="display:inline">${esc(h.late.o.purchaseOrderNumber || '')}</b> hẹn giao ${esc(U.date(h.late.o.expectedDate).slice(0, 5))} – đã quá hẹn ${h.lateDays} ngày. Kiểm tra lại số lượng, chất lượng với NCC trước khi nhận.</div></div>` : '')
              + (orders.length >= 2 ? `<div class="rcv-pos"><span class="small muted">Đơn mua chờ nhận (hôm nay và sắp tới):</span>${orders.map(o => `<label class="rcv-po ${sel.has(o.purchaseOrderId) ? 'on' : ''}"><input type="checkbox" data-po="${o.purchaseOrderId}" ${sel.has(o.purchaseOrderId) ? 'checked' : ''}> ${esc(o.purchaseOrderNumber || '')}<span class="muted"> · ${o.expectedDate ? 'hẹn ' + esc(U.date(o.expectedDate).slice(0, 5)) : 'chưa hẹn'} · ${U.num(o.lineCount)} dòng${o.isSplit ? ' · đơn tách' + (o.splitOfNumber ? ' khỏi ' + esc(o.splitOfNumber) : '') + ', giao riêng' : ''}</span></label>`).join('')}</div>` : '')
              + `<div class="rcv-meta">
                  <label>Kho nhận<select class="select" id="rcvWh">${whs.map(w => `<option value="${w.Id}" ${w.Id === S.wh ? 'selected' : ''}>${esc(Store.label('Warehouse', w))}</option>`).join('')}</select></label>
                  <label>Số hóa đơn / phiếu giao NCC<input class="input" id="rcvInv" value="${esc(S.inv)}" placeholder="Không bắt buộc"></label>
                  ${b.needsVehicleTemperature ? `<label>Nhiệt độ thùng xe (°C)<input class="input" id="rcvVt" inputmode="decimal" value="${esc(S.vt)}" placeholder="Hàng mát / đông"></label>` : '<span></span>'}
                  ${vehCond() ? `<label class="full">Khắc phục chung cho cả xe <span class="req">*</span><input class="input" id="rcvVca" value="${esc(S.vca)}" placeholder="Nhiệt độ thùng ở vùng có điều kiện – vd chuyển ngay tủ mát, dùng trước ca"></label>` : ''}
                </div>`
              // KHO-6.2 (D-192 d): bản cài chưa bật FULL → báo rõ ở form nhận.
              + (b.prepFull ? '' : `<div class="notice info rcv-prepoff">${I('info')}<div>Bản cài chưa bật sơ chế đầy đủ – hàng nhận xong vào thẳng kho hàng hóa, không có bước giao Tổ sơ chế (quản trị viên bật trong cài đặt Sơ chế).</div></div>`)
              + (vis.length ? '' : '<div class="small muted">Chọn ít nhất một đơn mua.</div>')
              + (W.length ? `<div class="rcv-sec" id="rcvW"><div class="rcv-th"><h3>① Hàng cân · ${W.length} mặt hàng</h3><span class="rcv-pill" id="rcvWPill"></span><span class="rcv-sp"></span><span id="rcvOkAll"></span><span class="rcv-kbd">Gõ số · <kbd>Enter</kbd> sang dòng dưới</span></div>
                  <div class="rcv-hint">Điền sẵn theo số đặt (chữ xám). Cân xong bấm “Đã cân – khớp”, chỉ gõ dòng lệch. Dòng <b>“Cân thật”</b> do hệ thống chọn ngẫu nhiên – bắt buộc gõ số cân.</div>
                  <table class="rcv-t"><thead><tr><th class="l">Mặt hàng</th><th>Còn phải nhận</th><th>Thực nhận</th><th>Chênh lệch</th>${prepCol ? '<th>Giao sơ chế</th>' : ''}<th class="rcv-mc"></th></tr></thead><tbody>${W.map(rowHtml).join('')}</tbody></table></div>` : '')
              + (P.length ? `<div class="rcv-sec" id="rcvP"><div class="rcv-th"><h3>${W.length ? '② ' : ''}Hàng đóng gói · ${P.length} mặt hàng</h3><span class="rcv-pill" id="rcvPPill"></span><span class="rcv-sp"></span>
                    ${P.length > OPEN_MAX || S.open !== null ? `<button type="button" class="btn sm rcv-txt" id="rcvTog">${open ? 'Thu gọn ▴' : 'Xem / sửa ▾'}</button>` : ''}</div>
                  <div class="rcv-hint">Đã điền sẵn theo <select class="rcv-src" id="rcvSrc" aria-label="Nguồn số điền sẵn"><option value="ord" ${S.src === 'ord' ? 'selected' : ''}>số còn phải nhận của đơn</option><option value="dn" ${S.src === 'dn' ? 'selected' : ''}>${S.hasDecl ? 'số trên phiếu giao NCC' : 'số trên phiếu giao NCC – tải Excel…'}</option></select>. <b>Dòng đúng không cần làm gì</b> – chỉ tìm và sửa dòng NCC giao thiếu / hỏng. <a href="javascript:void 0" id="rcvTpl">Tải mẫu Excel phiếu giao</a></div>
                  ${S.xls}
                  <div class="rcv-tool"><input class="input rcv-srch" id="rcvQ" placeholder="Tìm tên hoặc mã hàng…" value="${esc(S.q)}" autocomplete="off">
                    <label class="rcv-tgl"><input type="checkbox" class="rcv-chk" id="rcvOnly" ${S.onlyDiff ? 'checked' : ''}><span>Chỉ dòng chênh lệch (<span id="rcvPDn">0</span>)</span></label><span class="rcv-sp"></span>
                    <button type="button" class="btn sm" id="rcvPaste">Dán cột số từ Excel…</button></div>
                  <div id="rcvPBody">${open ? packBody(P) : `<div class="rcv-chips" id="rcvChips">${chips(P)}</div>`}</div></div>` : '');
            bind(); sums();
          };
          const renderPack = () => { const P = visible().filter(r => !r.w), box = $('#rcvPBody'); if (!box) return; const open = packOpen(P); box.innerHTML = open ? packBody(P) : `<div class="rcv-chips" id="rcvChips">${chips(P)}</div>`; const tg = $('#rcvTog'); if (tg) tg.textContent = open ? 'Thu gọn ▴' : 'Xem / sửa ▾'; bindRows(box); sums(); };
          const updRow = r => {
            const tr = m.querySelector(`tr[data-r="${r.k}"]`); if (!tr) return;
            const s = st(r), box = tr.querySelector('.rcv-qty'); if (box) box.className = qcls(r, s);
            const mini = tr.querySelector('[data-ok]'); if (mini && s.k !== 'pre') mini.remove();
            const d = tr.querySelector('.rcv-d'); if (d) d.innerHTML = diffHtml(r, s);
            const mg = tr.querySelector('.rcv-msg'); if (mg) mg.textContent = msgOf(r, s);
            const mo = tr.querySelector('[data-more]'); if (mo) mo.classList.toggle('on', needRowRm(r));
          };
          const sums = () => {
            const vis = visible(), W = vis.filter(r => r.w), P = vis.filter(r => !r.w), sW = W.map(st), sP = P.map(st);
            const wPre = sW.filter(s => s.k === 'pre').length, wNeed = sW.filter(s => s.k !== 'ok').length, errs = [...sW, ...sP].filter(s => s.k === 'err').length;
            const pDiff = P.filter(isPDiff).length, ready = [...sW, ...sP].filter(s => s.k === 'ok').length, total = vis.length;
            const saveN = vis.filter(r => { const s = st(r); return s.k === 'ok' && s.v > 0; }).length, canSave = !wNeed && !errs && saveN > 0;
            const wp = $('#rcvWPill'); if (wp) { wp.className = 'rcv-pill ' + (wNeed ? 'w' : 'ok'); wp.textContent = wNeed ? `${wPre} chờ xác nhận · ${wNeed - wPre} phải cân` : '✓ Đã cân đủ'; }
            const ok = $('#rcvOkAll'); if (ok) { ok.innerHTML = wPre ? `<button type="button" class="btn sm" id="rcvOkBtn">Đã cân – khớp ${wPre} dòng</button>` : ''; const bt = $('#rcvOkBtn'); if (bt) bt.onclick = okAll; }
            const pp = $('#rcvPPill'); if (pp) { pp.className = 'rcv-pill ' + (pDiff ? 'w' : 'ok'); pp.textContent = pDiff ? `${pDiff} dòng khác số đặt` : '✓ Đủ theo đơn'; }
            const pn = $('#rcvPDn'); if (pn) pn.textContent = pDiff;
            const ch = $('#rcvChips'); if (ch) ch.innerHTML = chips(P);
            $('#rcvProg').innerHTML = `<span class="rcv-bar"><i style="width:${total ? ready / total * 100 : 0}%"></i></span><b>${ready}/${total}</b> mặt hàng có số${wNeed ? ` · <span class="rcv-dbad">${wNeed} hàng cân chưa xác nhận</span>` : ''}${pDiff ? ` · <span class="rcv-dwarn">${pDiff} đóng gói chênh</span>` : ''}${errs ? ` · <span class="rcv-dbad">${errs} số sai</span>` : ''}`;
            const sv = $('#rcvSave'); sv.disabled = !canSave; sv.textContent = `Lưu ${saveN} mặt hàng`; sv.title = canSave ? 'Ctrl + Enter' : wNeed ? 'Xác nhận / cân xong các hàng cân để lưu' : errs ? 'Sửa ô số sai để lưu' : 'Chưa có mặt hàng nào có số';
          };
          const okAll = () => { const n = visible().filter(r => r.w && st(r).k === 'pre'); n.forEach(r => { r.chk = true; }); render(); UI.toast(`Đã xác nhận ${n.length} dòng cân khớp${visible().some(r => r.spot) ? ' – dòng “Cân thật” vẫn phải gõ số' : ''}`, 'ok'); };
          const focusQ = k => { const n = m.querySelector(`[data-q="${k}"]`); if (n) { n.focus(); n.select(); } };
          const bindRows = root => {
            root.querySelectorAll('[data-q]').forEach(inp => {
              inp.addEventListener('input', () => { const r = rowOf(inp.dataset.q); r.q = inp.value; r.touched = true; r.pre = false; updRow(r); sums(); });
              inp.addEventListener('keydown', e => {
                if (e.key !== 'Enter' || e.ctrlKey || e.metaKey) return;
                e.preventDefault(); const all = [...m.querySelectorAll('[data-q]')], nx = all[all.indexOf(inp) + 1]; if (nx) { nx.focus(); nx.select(); } else $('#rcvSave').focus();
              });
            });
            root.querySelectorAll('[data-ok]').forEach(bt => bt.onclick = () => { const r = rowOf(bt.dataset.ok); r.chk = true; updRow(r); sums(); });
            root.querySelectorAll('[data-prep]').forEach(c => c.onchange = () => { rowOf(c.dataset.prep).prep = c.checked; });
            root.querySelectorAll('[data-more]').forEach(bt => bt.onclick = () => { const r = rowOf(bt.dataset.more); r.more = !moreOpen(r); if (r.w) render(); else renderPack(); });
            root.querySelectorAll('[data-f]').forEach(e => e.addEventListener(e.tagName === 'SELECT' ? 'change' : 'input', () => { const r = rowOf(e.dataset.i); r[e.dataset.f] = e.value; updRow(r); if (e.dataset.f !== 'rm' && e.dataset.f !== 'lot') sums(); }));
          };
          const bind = () => {
            bindRows($('#rcvRoot'));
            m.querySelectorAll('[data-po]').forEach(c => c.onchange = () => { if (c.checked) sel.add(c.dataset.po); else sel.delete(c.dataset.po); prefill(); render(); });
            $('#rcvWh').onchange = e => { S.wh = e.target.value; };
            $('#rcvInv').oninput = e => { S.inv = e.target.value; };
            if ($('#rcvVt')) $('#rcvVt').oninput = e => { S.vt = e.target.value; visible().filter(cold).forEach(updRow); };
            if ($('#rcvVt')) $('#rcvVt').onchange = () => render();
            // UF2-Y (WH2-E11-1): không vẽ lại cả form khi rời ô (change) – vẽ lại lúc bấm Lưu làm mất cú bấm đầu; cập nhật dòng + tổng tại chỗ.
            if ($('#rcvVca')) { $('#rcvVca').oninput = e => { S.vca = e.target.value; visible().filter(cold).forEach(updRow); sums(); }; }
            const tg = $('#rcvTog'); if (tg) tg.onclick = () => { const P = visible().filter(r => !r.w); if (packOpen(P)) { S.open = false; S.q = ''; S.onlyDiff = false; } else S.open = true; render(); };
            const only = $('#rcvOnly'); if (only) only.onchange = () => { S.onlyDiff = only.checked; renderPack(); };
            const q = $('#rcvQ');
            if (q) {
              q.oninput = () => { S.q = q.value; renderPack(); };
              q.onkeydown = e => {
                if (e.key !== 'Enter') return; e.preventDefault();
                const v = fold(q.value.trim()), P = visible().filter(r => !r.w);
                const hit = P.find(r => [r.l.ingredientCode, r.l.supplierMaterialCode].some(c => c && fold(c) === v)) || pShown(P)[0];
                if (hit) { if (!packOpen(P)) { S.open = true; renderPack(); } focusQ(hit.k); } else UI.toast('Không tìm thấy mặt hàng phù hợp', 'warn');
              };
            }
            const srcSel = $('#rcvSrc');
            if (srcSel) srcSel.onchange = () => { if (srcSel.value === 'dn' && !S.hasDecl) { srcSel.value = S.src; $('#rcvFile').click(); return; } S.src = srcSel.value; rows.filter(r => !r.w).forEach(r => { r.touched = false; }); prefill(); render(); UI.toast(S.src === 'dn' ? 'Đã điền theo số trên phiếu giao NCC' : 'Đã điền theo số còn phải nhận của đơn', 'ok'); };
            const tpl = $('#rcvTpl'); if (tpl) tpl.onclick = () => Store.download('PurchaseOrder/DeliveryNoteTemplate', { supplierId: b.supplierId });
            const pa = $('#rcvPaste'); if (pa) pa.onclick = pasteBox;
          };
          // Excel phiếu giao NCC (D-184 f, D-186 e): điền "Số trên phiếu giao" (+ lô / hạn); hàng đóng gói điền sẵn theo số này, hàng cân vẫn phải cân / xác nhận.
          $('#rcvFile').onchange = () => {
            const file = $('#rcvFile').files[0]; $('#rcvFile').value = ''; if (!file) return;
            const fd = new FormData(); fd.append('file', file); fd.append('supplierId', b.supplierId);
            Store.act('PurchaseOrder/ParseDeliveryNote', { json: fd }).then(r => {
              if (!r.ok) return;
              const list = (r.res && r.res.data) || r.data || [], bad = [], sum = {};
              list.forEach(d => {
                const row = d.purchaseOrderLineId && rows.find(z => (z.l.listPart || []).some(p => p.purchaseOrderLineId === d.purchaseOrderLineId));
                if (!row || d.problem) { bad.push(d); return; }
                (row.l.listPart || []).forEach(p => { if (p.purchaseOrderLineId === d.purchaseOrderLineId) sel.add(p.purchaseOrderId); });
                sum[row.k] = (sum[row.k] || 0) + (Number(d.quantity) || 0);
                if (d.supplierLotNumber && row.l.lotControl) row.lot = d.supplierLotNumber;
                if (d.expiryDate && row.l.expiryControl) row.exp = U.day(d.expiryDate);
              });
              Object.entries(sum).forEach(([k, q]) => { rows[+k].decl = toIn(q); });
              S.hasDecl = true; S.src = 'dn'; rows.filter(z => !z.w).forEach(z => { z.touched = false; });
              S.xls = `<div class="notice ${bad.length ? 'warn' : 'ok'} rcv-alert">${I('file')}<div>Phiếu giao NCC: ${Object.keys(sum).length} mặt hàng có số trên phiếu giao${bad.length ? ` · <b style="display:inline">${bad.length} dòng không khớp</b> – nhập tay:<br>` + bad.slice(0, 8).map(d => `Dòng ${d.row}: ${esc([d.purchaseOrderNumber, d.itemCode, d.itemName].filter(Boolean).join(' · '))} – ${esc(d.problem || 'không khớp')}`).join('<br>') : ''}</div></div>`;
              prefill(); render();
            });
          };
          // "Dán cột số từ Excel…" (D-186 e): 2 cột mã / tên + số thực nhận – xem trước, dòng không khớp báo đỏ, không áp dụng.
          const pasteBox = () => UI.modal({
            title: 'Dán cột số từ Excel', sub: 'Dán 2 cột: <b>mã hàng</b> (hoặc tên) và <b>số thực nhận</b> – chỉ cần các dòng khác số đặt', size: 'sm',
            body: '<textarea class="input rcv-paste" id="pt" rows="6" placeholder="Mã hàng&#9;Số thực nhận"></textarea><div id="pv" class="small mt"></div>',
            foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="pok" disabled>Áp dụng</button>',
            onMount: (pm, pclose) => {
              const vis = visible(), match = c => { const f = fold(String(c || '').trim()); return f ? vis.find(r => [r.l.ingredientCode, r.l.supplierMaterialCode].some(x => x && fold(x) === f)) || vis.find(r => fold(r.l.ingredientName) === f) : null; };
              let ok = [];
              const preview = () => {
                const lines = pm.querySelector('#pt').value.split(/\r?\n/).map(s => s.trim()).filter(Boolean);
                ok = [];
                pm.querySelector('#pv').innerHTML = lines.length ? `<table class="rcv-t rcv-pv"><tbody>${lines.map(l => {
                  const cells = l.split(/\t|;/).map(s => s.trim()), r = match(cells[0]), v = parse(cells[1]);
                  const good = r && v !== null && !isNaN(v); if (good) ok.push({ r, v });
                  return `<tr><td class="l">${esc(cells[0] || '')}</td><td class="l">${r ? esc(r.l.ingredientName || '') : '<span class="rcv-dbad">Không tìm thấy mã</span>'}</td><td>${v === null || isNaN(v) ? '<span class="rcv-dbad">Số sai</span>' : esc(U.num(v, 3)) + (r ? ' ' + esc(unit(r)) : '')}</td></tr>`;
                }).join('')}</tbody></table><div class="muted mt">${ok.length} / ${lines.length} dòng áp dụng được – dòng báo đỏ bỏ qua.</div>` : '<span class="muted">Xem trước: dòng không tìm thấy mã sẽ báo đỏ, không áp dụng.</span>';
                pm.querySelector('#pok').disabled = !ok.length;
              };
              pm.querySelector('#pt').addEventListener('input', preview); preview();
              setTimeout(() => pm.querySelector('#pt').focus(), 0);
              pm.querySelector('#pok').onclick = () => { ok.forEach(({ r, v }) => { r.q = toIn(v); r.touched = true; r.pre = false; }); pclose(); S.onlyDiff = true; render(); UI.toast(`Đã áp dụng ${ok.length} dòng – đang lọc dòng chênh lệch`, 'ok'); };
            },
          });
          const save = shortDecision => {
            S.tried = true;
            const out = [], short = [];
            for (const r of visible()) {
              const s = st(r), name = r.l.ingredientName || '';
              if (r.w && s.k !== 'ok') { render(); focusQ(r.k); return UI.toast(`${esc(name)}: ${r.spot ? 'dòng Cân thật phải gõ số cân' : 'chưa xác nhận số cân'}`, 'err'); }
              if (s.k === 'err') { focusQ(r.k); return UI.toast(`${esc(name)}: số thực nhận không hợp lệ`, 'err'); }
              if (s.k !== 'ok' || !(s.v > 0)) continue;
              const rem = remainOf(r);
              if (s.v > rem * 1.5) { focusQ(r.k); return UI.toast(`${esc(name)}: số nhận ${U.num(s.v, 2)} vượt xa số còn phải nhận (${U.num(rem, 2)})`, 'err'); }
              if (zoneOf(r) === 'REJECT' && String(r.rm || '').trim().length < 3) { r.more = true; render(); return UI.toast(`${esc(name)}: nhiệt độ vượt ngưỡng loại – hàng tự Không đạt, ghi nhận xét (tình trạng hàng, đã báo NCC…)`, 'err'); }
              if (pr && zoneOf(r) === 'CONDITIONAL' && rmOf(r).length < 3) {
                const miss = visible().filter(x => (parse(x.q) || 0) > 0 && zoneOf(x) === 'CONDITIONAL' && rmOf(x).length < 3);
                if (miss.some(byVehicle)) { render(); const f = $('#rcvVca'); if (f) f.focus(); return UI.toast('Nhiệt độ thùng xe ở vùng nhận có điều kiện – ghi một khắc phục chung cho cả xe (vd chuyển tủ mát, dùng trước ca)', 'err'); }
                miss.forEach(x => { x.more = true; }); render();
                return UI.toast(`Ghi khắc phục (nhiệt độ ở vùng nhận có điều kiện) cho: ${miss.map(x => esc(x.l.ingredientName || '')).join(', ')} – hoặc bỏ dòng`, 'err');
              }
              if (r.l.expiryControl && r.exp && r.exp < U.day(new Date())) { r.more = true; render(); return UI.toast(`${esc(name)}: hạn dùng ${esc(U.date(r.exp))} đã qua ngày nhận – không nhận, để số 0 và trả lại NCC`, 'err'); }
              if (needSq(r) && !(num(r.sq) > 0)) { r.more = true; render(); return UI.toast(`${esc(name)}: chưa khai quy đổi ${esc(unit(r))} → ${esc(r.l.stockUnitName || '')} – nhập số theo đơn vị kho`, 'err'); }
              const dl = num(r.decl); if (has(dl) && (isNaN(dl) || dl < 0)) { r.more = true; render(); return UI.toast(`${esc(name)}: số trên phiếu giao NCC không hợp lệ`, 'err'); }
              const dueExp = Math.max(0, dueRemOf(r) - waitOf(r));
              if (s.v < dueExp - 0.0005) short.push({ k: r.k, text: `${esc(name)}: còn phải nhận ${U.num(dueExp, 2)}, nhận ${U.num(s.v, 2)} ${esc(unit(r))}` });
              out.push({
                ingredientId: r.l.ingredientId, listPurchaseOrderLineId: partsOf(r).map(p => p.purchaseOrderLineId), receivedQuantity: s.v,
                entryMethod: r.w ? (r.chk && !r.touched ? 'CONFIRMED' : 'TYPED') : (r.touched ? 'TYPED' : 'CONFIRMED'),
                supplierLotNumber: r.l.lotControl && r.lot ? r.lot : null, expiryDate: r.l.expiryControl && r.exp ? r.exp : null,
                temperatureC: cold(r) && has(r.temp) ? num(r.temp) : null, result: null, acceptedQuantity: null, remark: rmOf(r) || null,
                supplierDeclaredQuantity: has(r.decl) ? num(r.decl) : null, warehouseId: r.wh || null, sendToPrep: prepCol && r.l.requiresPrep ? !!r.prep : null,
                stockQuantity: r.l.needsStockQuantity ? num(r.sq) : null, shortDecision: shortDecision && shortDecision[r.k] ? shortDecision[r.k] : null, _k: r.k,
              });
            }
            if (!out.length) return UI.toast('Chưa có mặt hàng nào có số thực nhận', 'err');
            // SCB-1.3 (#24) + XNK-1.5 (D-218 l): nhận ít hơn số đến hẹn → chọn TỪNG MÓN Chờ NCC giao bù / Đóng phần thiếu (không đóng cả đơn; đều lập sự cố "Giao thiếu").
            if (short.length && !shortDecision) {
              const pick = {}; short.forEach(x => { pick[x.k] = 'TOP_UP'; });
              return UI.modal({
                title: 'Nhận thiếu so với đơn mua', size: 'md',
                body: `<p style="margin-top:0">Các món nhận ít hơn số còn phải nhận của đơn đã đến hẹn – chọn cách xử lý phần thiếu từng món:</p>
                  <table class="rcv-t"><tbody>${short.map(x => `<tr><td class="l">${x.text}</td><td><select class="select" data-sh="${x.k}" aria-label="Xử lý phần thiếu"><option value="TOP_UP">Chờ NCC giao bù</option><option value="CLOSE">Đóng phần thiếu</option></select></td></tr>`).join('')}</tbody></table>
                  <p class="small muted">Hệ thống lập sự cố nhà cung cấp "Giao thiếu". "Đóng phần thiếu" chỉ đóng phần thiếu của món đó – đơn còn món chờ giao bù vẫn mở.</p>`,
                foot: '<button class="btn" data-close>Quay lại sửa</button><button class="btn" id="shAllClose">Đóng phần thiếu tất cả</button><button class="btn primary" id="shOk">Lưu</button>',
                onMount: (mm, cl) => {
                  mm.querySelectorAll('[data-sh]').forEach(sl => { sl.onchange = () => { pick[sl.dataset.sh] = sl.value; }; });
                  mm.querySelector('#shAllClose').onclick = () => { mm.querySelectorAll('[data-sh]').forEach(sl => { sl.value = 'CLOSE'; pick[sl.dataset.sh] = 'CLOSE'; }); };
                  mm.querySelector('#shOk').onclick = () => { cl(); save(pick); };
                },
              });
            }
            out.forEach(o => { delete o._k; });
            const tem = $('#rcvTem').checked;
            if (APP.autoLabelSet) APP.autoLabelSet(tem);
            $('#rcvSave').disabled = true;
            Store.act('GoodsReceipt/CreateMany', { json: { warehouseId: S.wh || defWh, receiptDate: U.iso(new Date()), vehicleTemperatureC: num(S.vt), supplierInvoiceNo: S.inv.trim() || null, conclude: false, shortDecision: null, listLine: out }, tables: TABLES }).then(r => {
              if (!r.ok) { sums(); return; }
              const d = (r.res && r.res.data) || r.data || {}, w = d.listWarning || [], iss = d.listIssue || [];
              const issTxt = iss.length ? '<br>Đã lập sự cố nhà cung cấp: ' + iss.map(i => esc((i.issueTypeName || i.issueType || '') + (i.purchaseOrderNumber ? ' – ' + i.purchaseOrderNumber : ''))).join(', ') : '';
              const catTxt = (d.listCatalogProblem || []).length ? '<br><b>Danh mục khai thiếu:</b> ' + d.listCatalogProblem.map(esc).join('<br>') : '';
              const prepTxt = b.prepFull && !pr && out.some(o => o.sendToPrep) ? '<br>Hàng cần sơ chế đã giao Tổ sơ chế (hàng chờ QA: giao khi QA Đạt)' : ''; // KHO-6: POST_REVIEW – máy chủ báo "n dòng đã giao Tổ sơ chế"
              const msg = esc(`Đã lưu ${out.length} mặt hàng`) + ' · ' + esc((r.res && r.res.responseMessage) || '') + issTxt + catTxt + prepTxt + (w.length ? '<br><span class="small">' + w.slice(0, 6).map(esc).join('<br>') + '</span>' : '');
              close(); APP.refresh();
              // D-184 g / D-182 e: Hoàn tác 10 giây cả khi có cảnh báo / sự cố tự lập (máy chủ hủy luôn sự cố do chính lần lưu lập, chưa ai xử lý).
              const ids = (d.listReceipt || []).map(z => (z.goodsReceipt || {}).id).filter(Boolean);
              // PREP-2.2 (WH-E11-4): Hoàn tác có thông báo; tem tự in chỉ khi hết thời gian hoàn tác mà chưa hoàn tác (không in tem cho lô vừa hủy).
              let undone = false;
              const nos = (d.listReceipt || []).map(z => (z.goodsReceipt || {}).receiptNumber).filter(Boolean).join(', ');
              const labels = () => { if (!undone && APP.lotLabelsAfterReceive) APP.lotLabelsAfterReceive(d.listReceipt || []); }; // LOT-TAG-1 (D-152 d) – theo ô "In tem khi lưu"
              if (ids.length) {
                UI.undoToast(msg, () => { undone = true; return Store.act('GoodsReceipt/Undo', { json: { listId: ids }, tables: TABLES }).then(u => { if (u.ok) { UI.toast('Đã hoàn tác phiếu nhập ' + esc(nos) + ' – hàng về Chờ nhận, tem chưa in', 'ok'); APP.refresh(); } else undone = false; }); }, 10);
                setTimeout(labels, 10500);
              } else { UI.toast(msg, w.length || iss.length || catTxt ? 'warn' : 'ok'); labels(); }
            });
          };
          $('#rcvSave').onclick = () => save(null);
          m.addEventListener('keydown', e => { if (e.key === 'Enter' && (e.ctrlKey || e.metaKey) && !$('#rcvSave').disabled) { e.preventDefault(); save(null); } });
          render();
          setTimeout(() => { const f = m.querySelector('.rcv-qty.req input') || m.querySelector('[data-q]'); if (f) f.focus(); }, 0);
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

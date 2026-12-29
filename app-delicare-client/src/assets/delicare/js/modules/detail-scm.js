/* UI-6 (D-80) nhóm B – trang chi tiết toàn màn MUA HÀNG / KHO (khung APP.D360.page, modules/detail-page.js; mẫu: detail-stockcount.js):
 *   Đơn mua (#/scm-po-detail?id=)       – PurchaseOrder/GetOverview: dòng + VAT, tiến độ nhận, phiếu nhập kèm QC, yêu cầu duyệt mới nhất.
 *   Phiếu nhập (#/scm-gr-detail?id=)    – GoodsReceipt/GetOverview: dòng + QC + nhiệt độ + lô đã tạo.
 *   Đề nghị mua (#/scm-pr-detail?id=)   – PurchaseRequest/GetOverview: dòng + NCC gợi ý + PO đã lập, yêu cầu duyệt mới nhất.
 *   Lô hàng (#/scm-lot-detail?id=)      – MaterialLot/GetOverview: nguồn, tồn theo kho, hạn dùng / chặn xuất, giao dịch kho; tab Truy xuất = MaterialLot/Trace.
 *   Nguyên liệu (#/scm-ingredient-detail?id=) – Ingredient/GetOverview: tồn, lô, giá mua gần nhất, bảng giá NCC, lịch sử giá, giao dịch kho.
 * Nút phần đầu gọi lại đúng thao tác của danh sách (modules/scm.js – APP.scmPo / APP.scmGr / APP.scmPr / APP.scmLot). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, D = APP.D360;
  const has = v => v !== null && v !== undefined;
  const q3 = v => U.num(v || 0, 2); // KHM-1.3: 2 số lẻ – "414,821 kg" dễ đọc nhầm thành hàng nghìn (D-163 g)
  // Liên kết sang trang chi tiết khác (nếu bảng có trang + người dùng có quyền xem màn gốc), không thì chữ thường.
  const link = (t, id, text) => {
    const h = id && APP.detailHref(t, id), p = APP.detailPageOf(t), fn = p && APP.FN[p];
    return h && (!fn || !fn.detailOf || D.can(fn.detailOf)) ? `<a href="${h}">${esc(text || '')}</a>` : esc(text || '');
  };
  const st = (t, s) => UI.statusVi(t, 'Status', s) || s || '';
  const badge = (t, s) => (s ? UI.badge(s, t, 'Status') : '');
  const warns = w => (w && w.length ? `<div class="notice warn">${I('alert')}<div>${w.map(x => esc(x)).join('<br>')}</div></div>` : '');
  const inbox = d => (d && (d.pendingApproval || d.pendingApprovalId) ? `<button data-h="inbox">Mở màn Phê duyệt</button>` : '');
  const pendingBlock = p => (p ? D.block('Đang chờ duyệt', D.kv([['Cấp', `${p.stepNo}/${p.stepCount} – ${esc(p.stepName || '')}`], ['Hạn', p.dueAt ? esc(U.dt(p.dueAt)) : '']])) : '');
  const TX_TYPE = t => UI.statusVi('InventoryTransaction', 'TransactionType', t) || t || '';
  const txTable = rows => D.table(rows, [
    { label: 'Số giao dịch', html: t => `<b>${esc(t.transactionNumber || '')}</b>` },
    { label: 'Loại', html: t => esc(TX_TYPE(t.transactionType)) },
    { label: 'Ngày', html: t => esc(U.dt(t.transactionDate)) },
    { label: 'Kho', html: t => esc(t.warehouseName || '') },
    { label: 'Lô', html: t => (t.materialLotId ? link('MaterialLot', t.materialLotId, t.lotNumber || '') : '–') },
    { label: 'Nhập', num: true, html: t => (t.quantityIn ? U.num(t.quantityIn, 3) : '') },
    { label: 'Xuất', num: true, html: t => (t.quantityOut ? U.num(t.quantityOut, 3) : '') },
    { label: 'Lý do / ghi chú', html: t => esc(t.reason || '') },
  ]);
  const balTable = rows => D.table(rows, [
    { label: 'Kho', html: b => esc(b.warehouseName || '') },
    { label: 'Tồn thực', num: true, html: b => q3(b.onHandQuantity) },
    { label: 'Đã giữ', num: true, html: b => q3(b.reservedQuantity) },
    { label: 'Khả dụng', num: true, html: b => `<b>${q3(b.availableQuantity)}</b>` },
  ]);

  // ================= Đơn mua (PO) =================
  const PO_FLOW = ['Draft', 'PendingApproval', 'Approved', 'Sent', 'PartiallyReceived', 'Received', 'Closed'];
  const poRef = d => ({ Id: (d.purchaseOrder || {}).id, PurchaseOrderNumber: (d.purchaseOrder || {}).purchaseOrderNumber, Status: (d.purchaseOrder || {}).status, SupplierId: (d.purchaseOrder || {}).supplierId, ExpectedDeliveryDate: (d.purchaseOrder || {}).expectedDeliveryDate || (d.purchaseOrder || {}).expectedDate });
  const poLines = lines => D.table(lines, [
    { label: 'Nguyên liệu', html: l => `<b>${link('Ingredient', l.ingredientId, l.ingredientName)}</b><span class="sub">${esc(l.ingredientCode || '')}</span>` },
    { label: 'Đặt', num: true, html: l => q3(l.quantity) + ' ' + esc(l.unitName || '') },
    { label: 'Đơn giá', num: true, html: l => U.money(l.unitPrice) },
    { label: 'Thành tiền', num: true, html: l => U.money(l.lineAmount) },
    { label: 'VAT', num: true, html: l => U.num(l.vatPct, 1) + '%' },
    { label: 'Đã nhận', num: true, html: l => q3(l.receivedQuantity) },
    { label: 'Chờ QC', num: true, html: l => (l.pendingQuantity ? q3(l.pendingQuantity) : '') },
    { label: 'Còn lại', num: true, html: l => (l.remainingQuantity > 0 ? `<b class="warn">${q3(l.remainingQuantity)}</b>` : '<span class="up">0</span>') },
  ]);
  D.page({
    id: 'scm-po-detail', screen: 'scm-po', table: 'PurchaseOrder', kind: 'doc', api: 'PurchaseOrder/GetOverview', resource: 'PurchaseOrder',
    nav: true, // DMTC-4.5: ‹ n / N › theo danh sách đơn mua đang lọc
    head: o => {
      const d = o.detail || {}, po = d.purchaseOrder || {}, acts = d.allowedActions || [], edit = D.can('scm-po', 'edit');
      return {
        title: 'Đơn mua ' + (po.purchaseOrderNumber || ''), no: po.purchaseOrderNumber, avatar: 'PO', avatarCls: 'biz',
        tags: [badge('PurchaseOrder', po.status), d.needsDirectorApproval ? UI.tag('Giám đốc duyệt', 'orange') : '', d.supplementOf ? UI.tag('Đơn bổ sung cho ' + esc(d.supplementOf), 'orange') : '',
          (d.listSourceRequestNumber || []).length > 1 ? UI.tag('Gộp ' + d.listSourceRequestNumber.length + ' đề nghị', 'blue') : ''],
        meta: [esc(d.supplierName || ''), po.orderDate && 'Đặt ' + D.dmy(po.orderDate), (po.expectedDeliveryDate || po.expectedDate) && 'Giao dự kiến ' + esc(U.dt(po.expectedDeliveryDate || po.expectedDate)),
          (d.listSourceRequestNumber || []).length > 1 ? 'Từ đề nghị ' + esc(d.listSourceRequestNumber.join(', ')) : d.purchaseRequestNumber && 'Từ đề nghị ' + link('PurchaseRequest', po.purchaseRequestId, d.purchaseRequestNumber)],
        steps: D.stepsOf(PO_FLOW, po.status, ['Cancelled'], s => st('PurchaseOrder', s)),
        buttons: [
          // PM-2 (D-183 d): bỏ nút Nhận hàng (form cũ) – nhận ở Kho hôm nay (ghi chú dưới phần tổng quan).
          { act: 'submit', icon: 'approve', label: 'Gửi duyệt', ok: edit && acts.includes('submit'), primary: true },
          { act: 'copySend', icon: 'up', label: po.status === 'Approved' ? 'Gửi NCC' : 'Gửi lại NCC', ok: edit && acts.includes('copySend'), primary: po.status === 'Approved' }, // KD-1.6
          { act: 'confirmSupplier', icon: 'check', label: 'NCC đã xác nhận', ok: edit && acts.includes('confirmSupplier') },
          { act: 'close', icon: 'check', label: 'Đóng PO', ok: edit && acts.includes('close') },
          { act: 'print', icon: 'export', label: 'In đơn (PDF, có QR)', ok: acts.includes('export') },
          { act: 'deliveryNote', icon: 'export', label: 'Phiếu giao NCC (Excel)', ok: acts.includes('receive') || acts.includes('export') }, // UI-6.50
        ],
        more: [inbox(d), edit && acts.includes('cancel') ? `<button data-h="cancel">Hủy đơn mua</button>` : ''],
      };
    },
    kpis: o => {
      const d = o.detail || {};
      return UI.kpi('Giá trị gồm VAT', U.moneyShort(d.totalAmountInclVat || 0), 'chưa VAT ' + U.moneyShort(d.subtotalAmount || 0), 'calc', 'blue')
        + UI.kpi('Đã nhận', U.num(o.receivedPercent || 0, 1) + '%', o.remainingLineCount ? `${U.num(o.remainingLineCount)} dòng còn chờ` : 'đủ hàng', 'package', o.receivedPercent >= 100 ? 'green' : 'orange')
        + UI.kpi('Phiếu nhập', U.num(o.receiptCount || 0), `${U.num(o.lineCount || 0)} dòng hàng`, 'clipboard', 'blue')
        + UI.kpi('Bị loại QC', q3(o.rejectedQuantity), '', 'alert', o.rejectedQuantity > 0 ? 'red' : 'green');
    },
    overview: (box, o) => {
      const d = o.detail || {}, po = d.purchaseOrder || {};
      const canToday = (d.allowedActions || []).includes('receive'), todayLk = D.can('scm-today') ? `<a class="lk" data-gotoday>Mở Kho hôm nay ›</a>` : '';
      box.innerHTML = warns(d.listWarning) + (canToday ? `<div class="notice info mb">${I('package')}<div><div>Nhận hàng làm ở <b>Kho hôm nay</b> (cân bắt buộc, giao sơ chế, Hoàn tác). ${todayLk}</div></div></div>` : '') + D.split(
        D.block('Thông tin đơn', D.kv([['Số PO', esc(po.purchaseOrderNumber || '')], ['Nhà cung cấp', esc([d.supplierCode, d.supplierName].filter(Boolean).join(' – '))],
          ['Điện thoại', esc(d.supplierPhone || '')], ['Email', esc(d.supplierEmail || '')], ['Địa chỉ', esc(d.supplierAddress || '')], ['Ngày đặt', D.dmy(po.orderDate)],
          ['Gửi NCC', d.sentAt ? esc(U.dt(d.sentAt)) + (d.sentChannelName ? ' qua ' + esc(d.sentChannelName) : '') + (d.sentByName ? ' · ' + esc(d.sentByName) : '') : '<span class="muted">Chưa gửi</span>'],
          ['NCC xác nhận', d.supplierConfirmedAt ? esc(U.dt(d.supplierConfirmedAt)) + (d.supplierConfirmedByName ? ' · ' + esc(d.supplierConfirmedByName) : '') : d.sentAt ? '<span class="warn">Chưa xác nhận</span>' : ''],
          ['Giao dự kiến', esc(U.dt(po.expectedDeliveryDate || po.expectedDate) || '')], ['Đề nghị mua', (d.listSourceRequestNumber || []).length > 1 ? esc(d.listSourceRequestNumber.join(', ')) + ' <span class="small muted">(gộp cùng NCC + ngày giao)</span>' : d.purchaseRequestNumber ? link('PurchaseRequest', po.purchaseRequestId, d.purchaseRequestNumber) : ''],
          ...(d.supplementOf ? [['Đơn bổ sung cho', esc(d.supplementOf) + ' <span class="small muted">(đơn gốc đã gửi NCC – gửi riêng)</span>']] : []),
          ['Trạng thái', esc(d.statusName || st('PurchaseOrder', po.status))], ['Mức duyệt', d.needsDirectorApproval ? 'Giám đốc (vượt ngưỡng)' : 'Quản lý mua hàng'],
          ['Tổng chưa VAT', U.money(d.subtotalAmount || 0)], ['Tiền VAT', U.money(d.vatAmount || 0)], ['Tổng gồm VAT', `<b>${U.money(d.totalAmountInclVat || 0)}</b>`], ['Ghi chú', esc(po.note || '')]])),
        D.block('Dòng hàng', (d.listLine || []).length ? poLines(d.listLine.slice(0, 8)) + (d.listLine.length > 8 ? `<div class="small muted mt">… và ${d.listLine.length - 8} dòng khác – xem tab Dòng hàng.</div>` : '') : D.none)
        + pendingBlock(d.pendingApproval));
      const gt = box.querySelector('[data-gotoday]'); if (gt) gt.onclick = () => APP.goToday(po.supplierId, d.supplierName);
    },
    tabs: [
      { label: 'Dòng hàng', render: (box, o) => { box.innerHTML = poLines((o.detail || {}).listLine || []); } },
      { label: 'Phiếu nhập & QC', render: (box, o) => {
        box.innerHTML = D.table(o.listReceiptQc || [], [
          { label: 'Số phiếu', html: r => `<b>${link('GoodsReceipt', r.id, r.receiptNumber)}</b>` },
          { label: 'Ngày nhận', html: r => D.dmy(r.receiptDate) },
          { label: 'Kho', html: r => esc(r.warehouseName || '') },
          { label: 'Phiếu QC', html: r => esc(r.inspectionNumber || '–') },
          { label: 'Kết quả QC', html: r => (r.qcResult ? UI.tag(r.qcResultName || r.qcResult, r.qcResult === 'DAT' ? 'green' : r.qcResult === 'KHONG_DAT' ? 'red' : 'orange') : '<span class="muted">Chưa kết luận</span>') },
          { label: 'Nhận', num: true, html: r => q3(r.receivedQuantity) },
          { label: 'Đạt', num: true, html: r => q3(r.acceptedQuantity) },
          { label: 'Loại', num: true, html: r => (r.rejectedQuantity ? `<span class="bad">${q3(r.rejectedQuantity)}</span>` : '0') },
          { label: 'Trạng thái', html: r => badge('GoodsReceipt', r.status) },
        ]);
      } },
    ],
    onAct: (act, o) => {
      const r = poRef(o.detail || {}), A = APP.scmPo;
      if (act === 'inbox') return APP.go('wf-inbox');
      if (A && A[act]) A[act](r);
    },
  });

  // ================= Phiếu nhập kho =================
  const grRef = d => ({ Id: (d.goodsReceipt || {}).id, ReceiptNumber: (d.goodsReceipt || {}).receiptNumber, Status: (d.goodsReceipt || {}).status });
  const grSteps = s => {
    const qcDone = ['Accepted', 'PartiallyAccepted', 'Rejected', 'Posted'].includes(s);
    if (s === 'Cancelled') return [{ label: 'Chờ QC', state: 'done' }, { label: st('GoodsReceipt', s), state: 'bad' }];
    return [{ label: st('GoodsReceipt', 'QCPending'), state: s === 'QCPending' ? 'cur' : qcDone ? 'done' : '' },
      { label: qcDone && s !== 'Posted' ? st('GoodsReceipt', s) : 'QC kết luận', state: s === 'Posted' ? 'done' : qcDone ? (s === 'Rejected' ? 'bad' : 'cur') : '' },
      { label: st('GoodsReceipt', 'Posted'), state: s === 'Posted' ? 'cur' : '' }];
  };
  // XNK-1.7 (D-218 i): người làm (tên · vai trò · giờ) – GoodsReceipt/GetOverview → detail.listActorStep + từng dòng; không có dữ liệu → "–".
  // XNK-1.9: khối "Người làm" là dòng nhãn – giá trị (D.kv), không phải ô bảng – vai trò · giờ và ghi chú xuống dòng riêng (span.sub chỉ xuống dòng trong bảng → dính chữ "GiangNhân viên kho").
  const who = a => (a ? esc(a.fullName || '–') + (a.roleName || a.date ? `<div class="small muted">${esc([a.roleName, a.date ? U.dt(a.date) : ''].filter(Boolean).join(' · '))}</div>` : '') : '–');
  const whoShort = a => (a ? esc(a.fullName || '–') + (a.date ? ' ' + esc(U.dt(a.date)) : '') : '–');
  const grActors = steps => D.kv((steps || []).map(s => [s.stepName, who(s.actor) + (s.note && s.actor ? `<div class="small muted">${esc(s.note)}</div>` : '')]));
  const tempCell = l => (has(l.temperature) ? `<span class="${l.temperatureZone === 'REJECT' ? 'bad' : l.temperatureZone === 'CONDITIONAL' ? 'warn' : ''}">${U.num(l.temperature, 1)} °C</span>${l.temperatureZoneName ? `<span class="sub">${esc(l.temperatureZoneName)}</span>` : ''}` : (l.temperatureZone === 'MISSING' ? '<span class="muted">Chưa đo</span>' : '–'));
  const grLines = lines => D.table(lines, [
    { label: 'Nguyên liệu', html: l => `<b>${link('Ingredient', l.ingredientId, l.ingredientName)}</b><span class="sub">${esc(l.ingredientCode || '')}</span>` },
    { label: 'Đặt', num: true, html: l => (has(l.orderedQuantity) ? q3(l.orderedQuantity) : '–') },
    { label: 'Nhận', num: true, html: l => q3(l.receivedQuantity) + ' ' + esc(l.unitName || '') + (has(l.supplierDeclaredQuantity) ? `<span class="sub ${l.declaredDifference ? 'warn' : ''}">phiếu giao NCC ${q3(l.supplierDeclaredQuantity)}${l.declaredDifference ? ' · chênh ' + (l.declaredDifference > 0 ? '+' : '') + q3(l.declaredDifference) : ''}</span>` : '') + (l.quantityEditedBy ? `<span class="sub warn">Sửa ${esc(l.quantityEditNote || '')} · ${whoShort(l.quantityEditedBy)}</span>` : '') }, // SCB-1.3 (D-161 h – điểm A) · XNK-1.7 người sửa số nhận
    { label: 'Đạt', num: true, html: l => q3(l.acceptedQuantity) },
    { label: 'Loại', num: true, html: l => (l.rejectedQuantity ? `<span class="bad">${q3(l.rejectedQuantity)}</span>` : '0') },
    { label: 'Nhiệt độ', html: tempCell },
    { label: 'Lô NCC / HSD', html: l => esc(l.supplierLotNumber || '–') + (l.expiryDate ? `<span class="sub">HSD ${D.dmy(l.expiryDate)}</span>` : '') },
    { label: 'QC', html: l => (l.qualityStatus ? esc(l.qualityStatusName || l.qualityStatus) : '<span class="muted">–</span>') + (l.useFirst ? ' <span class="tag orange">Dùng trước</span>' : '') },
    { label: 'Lô nội bộ', html: l => (l.materialLotId ? link('MaterialLot', l.materialLotId, l.lotNumber) : '–') + (l.prepOrderNumber ? `<span class="sub">Sơ chế ${esc(l.prepOrderNumber)}</span>` : l.requiresPrep ? '<span class="sub">Cần sơ chế</span>' : '')
      + (l.prepWeighedBy ? `<span class="sub">Cân sau sơ chế: ${whoShort(l.prepWeighedBy)}</span>` : '') + (l.prepStockedBy ? `<span class="sub">Nhập kho: ${whoShort(l.prepStockedBy)}</span>` : '') }, // XNK-1.7
  ]);
  // SCB-1.3 (D-161 h): Giao sơ chế – chọn dòng Cần sơ chế đã nhập kho → tạo / thêm vào phiếu sơ chế Nháp trong ngày theo nguyên liệu.
  const grPrep = d => {
    const gr = d.goodsReceipt || {}, ok = (d.listLine || []).filter(l => l.requiresPrep && !l.prepOrderNumber && l.materialLotId && l.acceptedQuantity > 0);
    if (!ok.length) return UI.toast('Không còn dòng cần sơ chế chưa giao', 'warn');
    UI.modal({
      title: 'Giao sơ chế – phiếu ' + esc(gr.receiptNumber || ''), size: 'sm',
      body: `<p class="small muted" style="margin-top:0">Chọn dòng giao khu sơ chế. Hệ thống gom vào phiếu sơ chế trong ngày theo nguyên liệu (giữ lô, nhà cung cấp, đơn giá để tính hao hụt).</p>`
        + ok.map(l => `<label class="row-flex" style="gap:8px;min-height:40px${l.hasPreppedForm ? '' : ';opacity:.6'}"><input type="checkbox" data-pl="${l.id}" ${l.hasPreppedForm ? 'checked' : 'disabled'}> <b>${esc(l.ingredientName || '')}</b><span class="muted small">${q3(l.acceptedQuantity)} ${esc(l.unitName || '')} · lô ${esc(l.lotNumber || '')}${l.hasPreppedForm ? '' : ' · chưa có mã sơ chế (tạo ở trang nguyên liệu, tab Dạng & sơ chế)'}</span></label>`).join(''),
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="prepGo">${UTIL.icon('package')} Giao sơ chế</button>`,
      onMount: (m, close) => m.querySelector('#prepGo').onclick = () => {
        const ids = [...m.querySelectorAll('[data-pl]:checked')].map(c => c.dataset.pl);
        if (!ids.length) return UI.toast('Chọn ít nhất một dòng', 'warn');
        Store.act('GoodsReceipt/SendToPrep', { json: { id: gr.id, listGoodsReceiptLineId: ids }, tables: ['GoodsReceipt', 'GoodsReceiptLine'] }).then(r => {
          if (!r.ok) return;
          UI.toast(esc((r.res && r.res.responseMessage) || 'Đã giao sơ chế'), 'ok'); close(); APP.refresh();
        });
      },
    });
  };
  D.page({
    id: 'scm-gr-detail', screen: 'scm-gr', table: 'GoodsReceipt', kind: 'doc', api: 'GoodsReceipt/GetOverview', resource: 'GoodsReceipt',
    nav: true, // KHO-3.6 (D-184 a): ‹ n / N › theo sổ Phiếu nhận hàng đang lọc
    head: o => {
      const d = o.detail || {}, gr = d.goodsReceipt || {}, acts = d.allowedActions || [], edit = D.can('scm-gr', 'edit');
      return {
        title: 'Phiếu nhập ' + (gr.receiptNumber || ''), no: gr.receiptNumber, avatar: 'PN', avatarCls: 'biz',
        tags: [badge('GoodsReceipt', gr.status), d.qcResult ? UI.tag('QC: ' + (d.qcResultName || d.qcResult), d.qcResult === 'DAT' ? 'green' : d.qcResult === 'KHONG_DAT' ? 'red' : 'orange') : ''],
        meta: [esc(d.supplierName || ''), esc(d.warehouseName || ''), gr.receiptDate && 'Nhận ' + D.dmy(gr.receiptDate), d.purchaseOrderNumber && 'PO ' + link('PurchaseOrder', gr.purchaseOrderId, d.purchaseOrderNumber)],
        steps: grSteps(gr.status),
        buttons: [
          { act: 'post', icon: 'check', label: 'Ghi sổ nhập kho', ok: edit && acts.includes('post'), primary: true },
          // KHO-3.3 (D-182 c): bỏ nút "Giao sơ chế" ở chi tiết phiếu nhận – tự giao khi lưu / QA Đạt, giao sau ở Kho hôm nay (dòng / chọn nhiều).
          // KHO-3.6 (D-184 e): form kết luận đầy đủ của QA chỉ mở ở đây (người có quyền Duyệt Kiểm tra hàng nhập; người lập phiếu bị máy chủ chặn).
          { act: 'qc', icon: 'shield', label: 'Kiểm tra & kết luận', ok: gr.status === 'QCPending' && Store.canApprove('qc-inspection'), primary: true },
          { act: 'print', icon: 'export', label: 'In phiếu', ok: ['Accepted', 'PartiallyAccepted', 'Rejected', 'Posted'].includes(gr.status) },
          // KHO-3.3 (mockup bản 4 – gom "In tem"): bỏ nút In tem lô ở chi tiết phiếu – in ở Kho hôm nay (tự in khi lưu / nhập kho, hoặc chọn dòng → In tem, kể cả in lại).
          { act: 'supplierReturn', icon: 'down', label: 'Trả hàng NCC', ok: gr.status === 'Posted' && D.can('scm-supplier-return', 'add') }, // ACC-5
          { act: 'issue', icon: 'alert', label: 'Lập sự cố NCC', ok: !!gr.supplierId && !!APP.qcIssueNew && D.can('qc-supplier-issue', 'add') }, // QA-1.2b (QA-E14-4)
        ],
        more: [edit && acts.includes('cancel') ? `<button data-h="cancel">Hủy phiếu nhập</button>` : ''],
      };
    },
    kpis: o => UI.kpi('Số dòng', U.num(o.lineCount || 0), `${U.num(o.lotCount || 0)} lô đã tạo`, 'clipboard', 'blue')
      + UI.kpi('Dòng bị loại', U.num(o.rejectedLineCount || 0), '', 'alert', o.rejectedLineCount ? 'red' : 'green')
      + UI.kpi('Lệch nhiệt độ', U.num(o.temperatureIssueCount || 0), 'có điều kiện / loại / thiếu số đo', 'alert', o.temperatureIssueCount ? 'orange' : 'green')
      + UI.kpi('Giá trị đạt', U.moneyShort(o.acceptedValue || 0), 'nhận ' + U.moneyShort(o.receivedValue || 0), 'calc', 'blue'),
    overview: (box, o) => {
      const d = o.detail || {}, gr = d.goodsReceipt || {}, lines = d.listLine || [];
      const lots = lines.filter(l => l.materialLotId);
      box.innerHTML = warns(d.listWarning) + D.split(
        D.block('Thông tin phiếu', D.kv([['Số phiếu', esc(gr.receiptNumber || '')], ['Nhà cung cấp', esc([d.supplierCode, d.supplierName].filter(Boolean).join(' – '))],
          ['Kho nhận', esc(d.warehouseName || '')], ['Ngày nhận', D.dmy(gr.receiptDate)], ['Đơn mua', d.purchaseOrderNumber ? link('PurchaseOrder', gr.purchaseOrderId, d.purchaseOrderNumber) : ''],
          ['Phiếu QC', esc(d.inspectionNumber || '')], ['Kết luận QC', esc(d.qcResultName || (d.qcInspectionId ? 'Chưa kết luận' : ''))],
          ['Sự cố NCC', (d.listIssue || []).length ? esc(d.listIssue.map(i => i.issueTypeName || i.issueType).join(', ')) : d.supplierIssueId ? 'Đã ghi nhận sự cố' : ''], ['Trạng thái', esc(d.statusName || st('GoodsReceipt', gr.status))], ['Ghi chú', esc(gr.note || '')]])),
        D.block('Người làm', grActors(d.listActorStep)) // XNK-1.7 (D-218 i)
        + D.block('Dòng nhận hàng', lines.length ? grLines(lines.slice(0, 8)) : D.none)
        + (lots.length ? D.block('Lô đã tạo', lots.map(l => `${link('MaterialLot', l.materialLotId, l.lotNumber)} · ${esc(l.ingredientName || '')} · ${q3(l.acceptedQuantity)} ${esc(l.unitName || '')}${l.lotStatus ? ' ' + badge('MaterialLot', l.lotStatus) : ''}`).join('<br>')) : ''));
    },
    tabs: [
      { label: 'Dòng & QC', render: (box, o) => { box.innerHTML = grLines((o.detail || {}).listLine || []); } },
      { label: 'Kiểm tra cảm quan', render: (box, o) => {
        box.innerHTML = D.table((o.detail || {}).listLine || [], [
          { label: 'Nguyên liệu', html: l => esc(l.ingredientName || '') },
          { label: 'Bảo quản', html: l => esc(l.storageType || '') },
          { label: 'Khối lượng', num: true, html: l => (has(l.weight) ? U.num(l.weight, 3) : '–') },
          { label: 'Cảm quan', html: l => esc(l.appearance || '') },
          { label: 'Bao bì', html: l => esc(l.packaging || '') },
          { label: 'Gợi ý', html: l => esc(l.suggestedResult || '') },
          { label: 'Ghi chú', html: l => esc(l.remark || '') },
        ]);
      } },
    ],
    onAct: (act, o) => {
      if (act === 'labels') { const seen = {}; return APP.lotLabels(((o.detail || {}).listLine || []).filter(l => l.materialLotId && !seen[l.materialLotId] && (seen[l.materialLotId] = 1)).map(l => ({ id: l.materialLotId, lotNumber: l.lotNumber, ingredientName: l.ingredientName, expiryDate: l.expiryDate }))); }
      if (act === 'prep') return grPrep(o.detail || {});
      if (act === 'issue') { const g = (o.detail || {}).goodsReceipt || {}; return APP.qcIssueNew({ supplierId: g.supplierId, goodsReceiptId: g.id, purchaseOrderId: g.purchaseOrderId, description: 'Phiếu nhập ' + (g.receiptNumber || '') + ': ' }); }
      if (act === 'supplierReturn') { const g = (o.detail || {}).goodsReceipt || {}; APP.go('scm-supplier-return?find=' + encodeURIComponent(g.receiptNumber || '')); return; } const A = APP.scmGr; if (A && A[act]) A[act](grRef(o.detail || {})); },
  });

  // ================= Đề nghị mua =================
  const PR_FLOW = ['Draft', 'PendingApproval', 'Approved', 'Converted'];
  const prRef = d => ({ Id: (d.purchaseRequest || {}).id, RequestNumber: (d.purchaseRequest || {}).requestNumber, Status: (d.purchaseRequest || {}).status });
  const prLines = lines => D.table(lines, [
    { label: 'Nguyên liệu', html: l => `<b>${link('Ingredient', l.ingredientId, l.ingredientName)}</b><span class="sub">${esc(l.ingredientCode || '')}</span>` },
    { label: 'Số lượng', num: true, html: l => q3(l.quantity) + ' ' + esc(l.unitName || '') },
    { label: 'Ngày cần', html: l => D.dmy(l.requiredDate) },
    { label: 'NCC gợi ý', html: l => (l.supplierName ? esc(l.supplierName) : '<span class="warn">Chưa có NCC</span>') },
    { label: 'Đơn giá', num: true, html: l => (has(l.unitPrice) ? U.money(l.unitPrice) + (l.purchaseUnitName ? `<span class="sub">/${esc(l.purchaseUnitName)}</span>` : '') : '–') },
    { label: 'Ước tính', num: true, html: l => (has(l.estimatedAmount) ? U.money(l.estimatedAmount) : '–') },
    { label: 'Ghi chú', html: l => esc(l.note || '') },
  ]);
  const poBrief = rows => D.table(rows, [
    { label: 'Số PO', html: p => `<b>${link('PurchaseOrder', p.id, p.purchaseOrderNumber)}</b>` },
    { label: 'Nhà cung cấp', html: p => esc(p.supplierName || '') },
    { label: 'Số dòng', num: true, html: p => U.num(p.lineCount || 0) },
    { label: 'Giá trị', num: true, html: p => U.money(p.totalAmount || 0) },
    { label: 'Trạng thái', html: p => badge('PurchaseOrder', p.status) },
  ]);
  D.page({
    id: 'scm-pr-detail', screen: 'scm-pr', table: 'PurchaseRequest', kind: 'doc', api: 'PurchaseRequest/GetOverview', resource: 'PurchaseRequest',
    nav: true, // DMTC-4.6: ‹ n / N › theo danh sách đề nghị mua đang lọc
    head: o => {
      const d = o.detail || {}, pr = d.purchaseRequest || {}, acts = d.allowedActions || [], edit = D.can('scm-pr', 'edit');
      return {
        title: 'Đề nghị mua ' + (pr.requestNumber || pr.requestNo || ''), no: pr.requestNumber || pr.requestNo, avatar: 'DN', avatarCls: 'biz',
        tags: [badge('PurchaseRequest', pr.status)],
        meta: [pr.requestDate && 'Ngày ' + D.dmy(pr.requestDate), pr.requiredDate && 'Cần hàng ' + D.dmy(pr.requiredDate), o.requesterName && esc('Người đề nghị: ' + o.requesterName)],
        steps: D.stepsOf(PR_FLOW, pr.status, ['Rejected', 'Cancelled'], s => st('PurchaseRequest', s)),
        buttons: [
          { act: 'convert', icon: 'plus', label: 'Lập PO', ok: edit && acts.includes('convertToPurchaseOrder'), primary: true },
          { act: 'submit', icon: 'approve', label: 'Gửi duyệt', ok: edit && acts.includes('submit'), primary: true },
          { act: 'editLines', icon: 'edit', label: 'Sửa dòng', ok: edit && pr.status === 'Draft' },
        ],
        more: [inbox(d), edit && acts.includes('cancel') ? `<button data-h="cancel">Hủy đề nghị mua</button>` : ''],
      };
    },
    kpis: o => {
      const d = o.detail || {};
      return UI.kpi('Số dòng', U.num(o.lineCount || 0), '', 'clipboard', 'blue')
        + UI.kpi('Giá trị ước tính', U.moneyShort(d.estimatedAmount || 0), 'theo bảng giá NCC', 'calc', 'blue')
        + UI.kpi('NCC gợi ý', U.num(o.supplierCount || 0), o.noSupplierLineCount ? `${U.num(o.noSupplierLineCount)} dòng chưa có giá` : 'đủ giá', 'building', o.noSupplierLineCount ? 'orange' : 'green')
        + UI.kpi('PO đã lập', U.num(o.purchaseOrderCount || 0), '', 'package', o.purchaseOrderCount ? 'green' : 'blue');
    },
    overview: (box, o) => {
      const d = o.detail || {}, pr = d.purchaseRequest || {};
      box.innerHTML = D.split(
        D.block('Thông tin đề nghị', D.kv([['Số đề nghị', esc(pr.requestNumber || pr.requestNo || '')], ['Ngày lập', D.dmy(pr.requestDate)], ['Ngày cần hàng', D.dmy(pr.requiredDate)],
          ['Người đề nghị', esc(o.requesterName || '')], ['Trạng thái', esc(d.statusName || st('PurchaseRequest', pr.status))], ['Giá trị ước tính', U.money(d.estimatedAmount || 0)], ['Ghi chú', esc(pr.note || '')]])),
        D.block('Dòng đề nghị', (d.listLine || []).length ? prLines(d.listLine.slice(0, 8)) : D.none)
        + ((d.listPurchaseOrder || []).length ? D.block('Đơn mua đã lập', poBrief(d.listPurchaseOrder)) : '')
        + pendingBlock(d.pendingApproval));
    },
    tabs: [
      { label: 'Dòng đề nghị', render: (box, o) => { box.innerHTML = prLines((o.detail || {}).listLine || []); } },
      { label: 'Đơn mua đã lập', render: (box, o) => { const r = (o.detail || {}).listPurchaseOrder || []; box.innerHTML = r.length ? poBrief(r) : '<div class="muted small">Chưa lập đơn mua.</div>'; } },
    ],
    onAct: (act, o, id, reload) => {
      if (act === 'editLines' && APP.prForm) return APP.prForm({ Id: (o.detail || {}).purchaseRequest.id }, { onSave: () => reload && reload() }); // UI-6.18 A: sửa dòng đề nghị Nháp
      if (act === 'inbox') return APP.go('wf-inbox');
      const A = APP.scmPr; if (A && A[act]) A[act](prRef(o.detail || {}));
    },
  });

  // ================= Lô hàng =================
  const TRACE = [['listSupplier', 'Nhà cung cấp'], ['listPurchaseOrder', 'Đơn mua'], ['listGoodsReceipt', 'Phiếu nhập'], ['listLot', 'Lô nguyên liệu'], ['listIssue', 'Phiếu xuất kho'], ['listProductionOrder', 'Lệnh sản xuất'], ['listBatch', 'Mẻ sản xuất'], ['listTemperature', 'Nhiệt độ đã đo'], ['listPackingOrder', 'Lệnh đóng gói'], ['listOrder', 'Đơn hàng'], ['listDeliveryOrder', 'Đơn giao hàng'], ['listCustomer', 'Khách hàng nhận suất ăn']];
  const expiryTag = (days, expired) => (expired ? UI.tag('Đã hết hạn', 'red') : has(days) && days <= 3 ? UI.tag(`Còn ${days} ngày`, 'orange') : '');
  D.page({
    id: 'scm-lot-detail', screen: 'scm-lot', table: 'MaterialLot', kind: 'profile', api: 'MaterialLot/GetOverview', resource: 'MaterialLot',
    head: o => {
      const l = o.lot || {}, canQa = Store.canApprove('scm-lot');
      return {
        title: 'Lô ' + (l.lotNumber || l.lotNo || ''), no: l.lotNumber || l.lotNo, avatar: 'LÔ', avatarCls: 'biz',
        tags: [badge('MaterialLot', l.status), l.qcStatus ? UI.badge(l.qcStatus, 'MaterialLot', 'QcStatus') : '', expiryTag(o.daysToExpiry, o.isExpired)],
        meta: [link('Ingredient', l.ingredientId, [o.ingredientCode, o.ingredientName].filter(Boolean).join(' – ')), esc(o.supplierName || ''), l.receivedDate && 'Nhận ' + D.dmy(l.receivedDate), l.expiryDate && 'HSD ' + D.dmy(l.expiryDate)],
        buttons: [
          { act: 'trace', icon: 'link', label: 'Truy xuất', ok: true, primary: true },
          // LOT-TAG-1 (D-152 d, e): in lại tem; mở từ QR trên điện thoại khi đang soạn phiếu xuất → quét lô vào phiếu.
          { act: 'scanIssue', icon: 'check', label: 'Quét vào phiếu ' + ((APP.lotActiveIssue && APP.lotActiveIssue()) || {}).no, ok: !!(APP.lotActiveIssue && APP.lotActiveIssue()) && D.can('scm-issue', 'edit') && l.status === 'Available', primary: true },
          { act: 'labels', icon: 'lot', label: 'In tem', ok: !!APP.lotLabels && (D.can('scm-lot', 'print') || D.can('scm-gr', 'print')) },
          { act: 'hold', icon: 'alert', label: 'Tạm giữ', ok: canQa && l.status === 'Available' },
          { act: 'release', icon: 'check', label: 'Mở tạm giữ', ok: canQa && l.status === 'OnHold' },
          { act: 'supplierReturn', icon: 'down', label: 'Trả hàng NCC', ok: (o.onHandQuantity || 0) > 0 && !!l.supplierId && D.can('scm-supplier-return', 'add') }, // ACC-5
          { act: 'issue', icon: 'alert', label: 'Lập sự cố NCC', ok: !!o.supplierId && !!APP.qcIssueNew && D.can('qc-supplier-issue', 'add') }, // QA-1.2b (QA-E14-4): điền sẵn NCC + phiếu nhập + lô
        ],
      };
    },
    kpis: o => UI.kpi('Tồn thực', q3(o.onHandQuantity), esc(o.unitName || ''), 'package', 'blue')
      + UI.kpi('Khả dụng', q3(o.availableQuantity), o.reservedQuantity ? 'đã giữ ' + q3(o.reservedQuantity) : '', 'check', o.blockReason ? 'red' : 'green')
      + UI.kpi('Đã xuất', q3(o.issuedQuantity), has(o.acceptedQuantity) ? 'nhập ' + q3(o.acceptedQuantity) : '', 'down', 'blue')
      + UI.kpi('Hạn dùng', has(o.daysToExpiry) ? (o.isExpired ? 'Hết hạn' : U.num(o.daysToExpiry) + ' ngày') : '–', (o.lot || {}).expiryDate ? D.dmy(o.lot.expiryDate) : '', 'calendar', o.isExpired ? 'red' : has(o.daysToExpiry) && o.daysToExpiry <= 3 ? 'orange' : 'green'),
    overview: (box, o) => {
      const l = o.lot || {};
      box.innerHTML = (o.blockReason ? `<div class="notice warn">${I('alert')}<div><b>Không xuất được</b>${esc(o.blockReason)}</div></div>` : '') + D.split(
        D.block('Thông tin lô', D.kv([['Số lô', esc(l.lotNumber || l.lotNo || '')], ['Nguyên liệu', link('Ingredient', l.ingredientId, [o.ingredientCode, o.ingredientName].filter(Boolean).join(' – '))],
          ['Nhà cung cấp', esc(o.supplierName || '')], ['Phiếu nhập', o.goodsReceiptId ? link('GoodsReceipt', o.goodsReceiptId, o.goodsReceiptNumber) : ''],
          ['Đơn mua', o.purchaseOrderId ? link('PurchaseOrder', o.purchaseOrderId, o.purchaseOrderNumber) : ''], ['Ngày sản xuất', D.dmy(l.manufactureDate)], ['Ngày nhận', D.dmy(l.receivedDate)],
          ['Hạn dùng', D.dmy(l.expiryDate)], ['Đơn giá nhập', has(l.unitCost) ? U.money(l.unitCost) : ''], ['Số nhận / đạt', has(o.receivedQuantity) ? `${q3(o.receivedQuantity)} / ${q3(o.acceptedQuantity)} ${esc(o.unitName || '')}` : ''],
          ['Trạng thái', esc(o.statusName || st('MaterialLot', l.status))], ['Ghi chú', esc((l.note || '').replace(/\[KIEN:[0-9.]+\]\s*/g, ''))]])),
        D.block('Tồn theo kho', balTable(o.listBalance || []))
        + D.block('Giao dịch gần nhất', txTable((o.listTransaction || []).slice(0, 6))));
    },
    tabs: [
      { label: 'Giao dịch kho', render: (box, o) => { const t = o.listTransaction || []; box.innerHTML = t.length ? txTable(t) : '<div class="muted small">Lô chưa có giao dịch kho.</div>'; } },
      { label: 'Truy xuất', render: (box, o, id) => D.run(box, Store.query('MaterialLot/Trace', { id }), x => {
        const d = x.data || {};
        const node = n => `${esc(n.number || n.name || '')}${n.number && n.name ? ' – ' + esc(n.name) : ''}${has(n.quantity) ? ' · ' + U.num(n.quantity, 2) : ''}${n.date ? ' · ' + U.date(n.date) : ''}${n.inferred ? ' <span class="badge orange" title="Suy ra theo ngày và ca sản xuất">suy ra</span>' : ''}`;
        box.innerHTML = warns(d.listWarning) + `<div class="timeline">${TRACE.map(([k, lb]) => { const items = d[k] || []; return `<div class="tl ${items.length ? '' : 'orange'}"><b>${lb} <span class="muted small">${items.length || ''}</span></b><small>${items.length ? items.slice(0, 12).map(node).join('<br>') + (items.length > 12 ? `<br>… và ${items.length - 12} dòng khác` : '') : 'Không có dữ liệu'}</small></div>`; }).join('')}</div>`;
      }) },
    ],
    onAct: (act, o, id) => {
      const l = o.lot || {}, A = APP.scmLot; if (!A) return;
      if (act === 'trace') A.trace(id);
      else if (act === 'labels') APP.lotLabels([{ id, lotNumber: l.lotNumber || l.lotNo, ingredientName: o.ingredientName, expiryDate: l.expiryDate }]);
      else if (act === 'scanIssue') APP.lotScanToActive(l.lotNumber || l.lotNo || id, () => APP.refresh());
      else if (act === 'supplierReturn') APP.go('scm-supplier-return?find=' + encodeURIComponent(l.lotNumber || l.lotNo || ''));
      else if (act === 'issue') APP.qcIssueNew({ supplierId: o.supplierId, goodsReceiptId: o.goodsReceiptId, purchaseOrderId: o.purchaseOrderId, description: 'Lô ' + (l.lotNumber || l.lotNo || '') + ' – ' + (o.ingredientName || '') + ': ' });
      else if (A[act]) A[act]({ Id: id, LotNumber: l.lotNumber || l.lotNo });
    },
  });

  // ================= Nguyên liệu (khuôn hồ sơ) =================
  // DMTC-1.4 (D-168, mockup danh-muc-tra-cuu bản 2): cột trái 1/3 = Thông tin chung + Chỉ số; phải 2/3 = tab Giá nhà cung cấp (rẻ → đắt, thanh so sánh)
  // · Dùng trong món · Tồn kho · Dạng & sơ chế · tab chuẩn. ‹ n/N › theo danh sách vừa lọc. Không thêm API: "Dùng trong món" tính ở trình duyệt từ Recipe / RecipeLine.
  const storageVi = g => g.storageType && (UI.statusVi('Ingredient', 'StorageType', g.storageType) || g.storageType);
  const effPrices = o => (o.listSupplierPrice || []).filter(p => p.isEffective && has(p.unitPrice)).sort((a, b) => a.unitPrice - b.unitPrice);
  const prefPrice = o => { const e = effPrices(o); return e.find(p => p.isPreferred) || e[0] || null; };
  const ingUse = id => {
    const act = Store.rows('Recipe').filter(r => r.IsActive), dish = {};
    act.forEach(r => { dish[r.Id] = r; });
    const seen = {}, out = [];
    Store.rows('RecipeLine').filter(l => String(l.IngredientId) === String(id) && dish[l.RecipeId]).forEach(l => {
      const r = dish[l.RecipeId], k = r.DishId; if (seen[k]) { seen[k].qty += +l.Quantity || 0; return; }
      const d = Store.rows('Dishe').find(x => x.Id === k) || {};
      out.push(seen[k] = { dishId: k, code: d.Code, name: d.Name || '', cat: Store.label('DishCategorie', d.DishCategoryId), qty: +l.Quantity || 0, unit: Store.label('UnitMeasure', l.UnitId || l.UnitMeasureId) });
    });
    return out.sort((a, b) => b.qty - a.qty);
  };
  const ingNeed = () => Promise.all(['Recipe', 'RecipeLine', 'Dishe', 'DishCategorie', 'UnitMeasure'].map(t => Store.ensure(t)));
  D.page({
    id: 'scm-ingredient-detail', screen: 'scm-ingredient', table: 'Ingredient', kind: 'profile', api: 'Ingredient/GetOverview', resource: 'Ingredient',
    nav: true, noOverview: true,
    head: o => {
      const g = o.ingredient || {};
      return {
        title: g.name || '', no: g.code, avatarCls: 'ind',
        tags: [g.status ? UI.badge(g.status, 'Ingredient', 'Status') : '', g.processState && g.processState !== 'RAW' ? UI.tag(UI.statusVi('Ingredient', 'ProcessState', g.processState) || g.processState, 'purple') : '', g.requiresPrep ? UI.tag('Cần sơ chế', 'blue') : '', o.belowMinimum ? UI.tag('Dưới ngưỡng an toàn', 'red') : '', o.expiringLotCount ? UI.tag(`${o.expiringLotCount} lô sắp hết hạn`, 'orange') : ''],
        meta: [esc(g.code || ''), esc(o.categoryName || '')],
        buttons: [
          { act: 'edit', icon: 'edit', label: 'Sửa', ok: D.can('scm-ingredient', 'edit'), primary: true },
          { act: 'lots', icon: 'lot', label: 'Danh sách lô', ok: D.can('scm-lot') },
        ],
      };
    },
    alerts: o => {
      const e = effPrices(o), p = prefPrice(o), out = [];
      if (!D.can('scm-supplier-material')) return out; // PM-2: cảnh báo giá chỉ cho người có quyền giá
      const g = o.ingredient || {};
      if (!e.length && g.processState && g.processState !== 'RAW') out.push({ tone: 'warn', text: '<b>Chưa có giá mua trực tiếp dạng này.</b> Giá thành công thức tính theo giá dạng thô và hao hụt sơ chế.', btn: { label: 'Xem dạng & sơ chế', tab: 'Dạng & sơ chế' } });
      else if (!e.length) out.push({ tone: 'warn', text: '<b>Chưa có giá nhà cung cấp đang hiệu lực.</b> Công thức dùng nguyên liệu này chưa tính được giá thành – thêm giá ở tab Giá nhà cung cấp.' });
      else if (p && p.isPreferred && e[0] !== p && e[0].unitPrice < p.unitPrice) out.push({ tone: 'warn', text: `NCC ưu tiên <b>${esc(p.supplierName || '')}</b> (${U.money(p.unitPrice)}) đắt hơn <b>${esc(e[0].supplierName || '')}</b> (${U.money(e[0].unitPrice)}) – chênh ${U.num((p.unitPrice - e[0].unitPrice) / e[0].unitPrice * 100, 1)} %.`, btn: { label: 'Xem giá', tab: 'Giá nhà cung cấp' } });
      return out;
    },
    side: o => {
      const g = o.ingredient || {}, e = effPrices(o), p = prefPrice(o), unit = esc(o.baseUnitName || '');
      const sv = storageVi(g);
      return D.side([
        { title: 'Thông tin chung', rows: [['Mã', `<span class="dl-code">${esc(g.code || '')}</span>`], ['Nhóm', esc(o.categoryName || '')], ['ĐVT kho', unit], ['Quy cách', esc(g.specification || '')],
          ['Bảo quản', [sv && UI.tag(sv, g.storageType === 'FROZEN' ? 'purple' : g.storageType === 'CHILLED' || g.storageType === 'COOL' ? 'blue' : ''), esc(g.storageCondition || '')].filter(Boolean).join(' ')],
          ['Hạn dùng', has(g.shelfLifeDays) ? U.num(g.shelfLifeDays) + ' ngày' : ''], ['Tồn tối thiểu', has(o.minimumStock) ? q3(o.minimumStock) + ' ' + unit : 'chưa đặt'],
          ['Tồn an toàn', has(o.safetyStock) ? q3(o.safetyStock) + ' ' + unit : ''], ['Ghi chú', esc(g.note || '')]] },
        // PM-2 (D-183 e): không có quyền giá NCC (Nhân viên kho, QA…) → không hiện các chỉ số giá.
        { title: 'Chỉ số', stats: (D.can('scm-supplier-material') ? [
          ['Giá NCC ưu tiên', p ? U.money(p.unitPrice) : '–', p ? esc(p.supplierName || '') + (p.purchaseUnitName ? ' · /' + esc(p.purchaseUnitName) : '') : 'chưa có giá'],
          ['NCC có giá', U.num(e.length), ''],
          ['Chênh rẻ nhất – đắt nhất', e.length > 1 ? U.money(e[e.length - 1].unitPrice - e[0].unitPrice) : '–', e.length > 1 ? U.num((e[e.length - 1].unitPrice - e[0].unitPrice) / e[0].unitPrice * 100, 1) + ' %' : ''],
        ] : []).concat([['Tồn khả dụng', q3(o.availableQuantity) + ' ' + unit, o.belowMinimum ? '<span class="tag red">Dưới ngưỡng an toàn</span>' : U.num(o.activeLotCount || 0) + ' lô còn tồn']])
          .concat(D.can('scm-supplier-material') ? [['Giá mua gần nhất', has(o.lastPurchasePrice) ? U.money(o.lastPurchasePrice) : '–', o.lastPurchaseDate ? D.dmy(o.lastPurchaseDate) : 'chưa mua']] : []) },
      ]);
    },
    tabs: [
      // PM-2 (D-183 c): tab Giá NCC theo quyền scm-supplier-material – giá đang hiệu lực rẻ → đắt quy về ĐVT kho (SupplierMaterial/GetMatrix), so giá trước,
      // tỷ lệ chia, đúng hẹn; Đặt ưu tiên, Chia tỷ lệ NCC…, + Thêm giá (chức năng của màn Bảng giá NCC đã bỏ). Giá cũ + lịch sử giá mua giữ bên dưới.
      { label: 'Giá nhà cung cấp', screen: 'scm-supplier-material', render: (box, o) => {
        const g = o.ingredient || {}, ingId = String(g.id || '').toLowerCase(), unit = esc(o.baseUnitName || '');
        const canEdit = D.can('scm-supplier-material', 'edit'), canAdd = D.can('scm-supplier-material', 'add'), upPct = (APP.rules && APP.rules.approvalFlagPricePct) || 10;
        const e = effPrices(o), old = (o.listSupplierPrice || []).filter(p => !e.includes(p));
        const done = () => APP.refresh();
        const below = (old.length ? `<h3 class="mt">Giá hết hiệu lực / chưa áp dụng</h3>` + D.table(old, [
            { label: 'Nhà cung cấp', html: p => link('Supplier', p.supplierId, p.supplierName) },
            { label: 'Đơn giá', num: true, html: p => (has(p.unitPrice) ? U.money(p.unitPrice) : '–') + (p.purchaseUnitName ? ` / ${esc(p.purchaseUnitName)}` : '') },
            { label: 'Hiệu lực', html: p => `${D.dmy(p.effectiveFrom) || '…'} – ${D.dmy(p.effectiveTo) || '…'}` },
          ]) : '')
          + `<h3 class="mt">Lịch sử giá mua (dòng đơn mua)</h3>` + ((o.listPriceHistory || []).length ? D.table(o.listPriceHistory, [
            { label: 'Ngày đặt', html: h => D.dmy(h.orderDate) },
            { label: 'Số PO', html: h => `<b>${link('PurchaseOrder', h.purchaseOrderId, h.purchaseOrderNumber)}</b>` },
            { label: 'Nhà cung cấp', html: h => esc(h.supplierName || '') },
            { label: 'Số lượng', num: true, html: h => q3(h.quantity) + ' ' + esc(h.unitName || '') },
            { label: 'Đơn giá', num: true, html: h => U.money(h.unitPrice) },
            { label: 'Trạng thái', html: h => badge('PurchaseOrder', h.status) },
          ]) : '<div class="muted small">Chưa có đơn mua.</div>');
        box.innerHTML = '<div class="muted small">Đang tải…</div>';
        return (APP.priceMatrix ? APP.priceMatrix() : Promise.resolve(null)).then(m => {
          if (!box.isConnected) return;
          const row = m && m.listRow.find(r => String(r.ingredientId).toLowerCase() === ingId), sups = (m && m.listSupplier) || [];
          const sup = id => sups.find(s => String(s.supplierId).toLowerCase() === String(id).toLowerCase()) || {};
          const cells = ((row && row.listCell) || []).slice().sort((x, y) => (x.pricePerBase ?? 1e15) - (y.pricePerBase ?? 1e15));
          const split = cells.filter(c => c.allocationPct > 0);
          const tool = `<div class="row-flex mb" style="flex-wrap:wrap;gap:8px"><span class="small muted">Giá đang hiệu lực · rẻ → đắt · quy về ${unit || 'ĐVT kho'}</span>${split.length ? UI.tag('Đang chia ' + split.map(c => (sup(c.supplierId).supplierName || '') + ' ' + U.num(c.allocationPct, 0) + '%').join(' · '), 'blue') : ''}<span class="grow"></span>`
            + (canEdit && cells.length > 1 && APP.priceAlloc ? `<button class="btn sm" data-palloc>Chia tỷ lệ NCC…</button>` : '') + (canAdd && APP.priceNew ? `<button class="btn sm primary" data-padd>${I('plus')} Thêm giá</button>` : '') + '</div>';
          const chg = c => (c.changePct == null ? '<span class="muted">mới</span>' : c.changePct ? `<span class="${c.changePct >= upPct ? 'bad' : ''}">${c.changePct > 0 ? '+' : ''}${U.num(c.changePct, 1)}%</span>` : '<span class="muted">giữ giá</span>');
          box.innerHTML = tool + (cells.length ? D.table(cells, [
            { label: 'Nhà cung cấp', html: c => `${link('Supplier', c.supplierId, sup(c.supplierId).supplierName)}${c.isPreferred ? ' ' + UI.tag('Ưu tiên', 'green') : ''}${c.isCheapest && cells.length > 1 ? ' ' + UI.tag('Rẻ nhất', 'blue') : ''}` },
            { label: 'Giá / ' + (unit || 'ĐVT kho'), num: true, html: c => `${c.noConversion ? UI.tag('Chưa quy đổi', 'red') : '<b>' + U.money(c.pricePerBase) + '</b>'}<span class="sub">${U.money(c.unitPrice)} / ${esc(c.unitName || '')}</span>` },
            { label: 'So giá trước', html: chg },
            { label: 'Tỷ lệ chia', num: true, html: c => (c.allocationPct > 0 ? U.num(c.allocationPct, 0) + '%' : '<span class="muted">–</span>') },
            { label: 'Hiệu lực', html: c => `${D.dmy(c.effectiveFrom) || '…'} – ${c.effectiveTo ? D.dmy(c.effectiveTo) : 'không hạn'}` },
            { label: 'Tối thiểu', num: true, html: c => (has(c.minimumOrderQty) ? q3(c.minimumOrderQty) : '') },
            { label: 'Đúng hẹn', num: true, html: c => (has(sup(c.supplierId).onTimePct) ? U.num(sup(c.supplierId).onTimePct, 0) + '%' : '<span class="muted">–</span>') },
            { label: '', html: c => (canEdit ? `${c.isPreferred ? '' : `<button class="btn xs" data-ppref="${esc(c.priceId)}">Đặt ưu tiên</button> `}<button class="btn xs" data-pedit="${esc(c.priceId)}">Sửa</button>` : '') },
          ]) : `<div class="muted small mb">Chưa có giá đang hiệu lực.</div>`) + below;
          box.querySelectorAll('[data-ppref]').forEach(b2 => b2.onclick = () => APP.pricePref(b2.dataset.ppref, done));
          box.querySelectorAll('[data-pedit]').forEach(b2 => b2.onclick = () => APP.priceOpen(b2.dataset.pedit, done));
          const pa = box.querySelector('[data-padd]'); if (pa) pa.onclick = () => APP.priceNew({ IngredientId: g.id }, done);
          const al = box.querySelector('[data-palloc]'); if (al) al.onclick = () => APP.priceAlloc(Object.assign({}, row, { listCell: cells }), sups, done);
        });
      } },
      // PM-2 (D-183 b): đơn mua có nguyên liệu này (đặt / đã nhận / còn chờ) + phiếu nhận gần nhất – thay khung "Lọc theo nguyên liệu" ở các danh sách.
      { label: 'Đơn mua & nhận hàng', screen: 'scm-po', render: (box, o) => {
        const g = o.ingredient || {}, unit = esc(o.baseUnitName || ''), td = Store.ctx.date, OPEN = ['PendingApproval', 'Approved', 'Sent', 'PartiallyReceived'];
        box.innerHTML = '<div class="muted small">Đang tải…</div>';
        return Promise.all([Store.query('PurchaseOrder/GetAll', { IngredientId: g.id, Page: 1, PageSize: 200 }),
          D.can('scm-gr') ? Store.query('GoodsReceipt/GetAll', { IngredientId: g.id, Page: 1, PageSize: 200 }) : Promise.resolve(null)]).then(([po, gr]) => {
          if (!box.isConnected) return;
          if (!po.ok) { box.innerHTML = '<div class="muted small">' + esc(po.message || 'Không tải được đơn mua') + '</div>'; return; }
          const pos = (po.list || []).slice().sort((a, b) => String(b.expectedDeliveryDate || b.orderDate || '').localeCompare(String(a.expectedDeliveryDate || a.orderDate || ''))), ord = r => +r.ingredientQuantity || 0, rcv = r => +r.ingredientReceivedQuantity || 0, wait = r => (['Cancelled', 'Closed'].includes(r.status) ? 0 : Math.max(0, ord(r) - rcv(r)));
          const qu = esc((pos.find(r => r.ingredientUnitName) || {}).ingredientUnitName || o.baseUnitName || ''), open = pos.filter(r => OPEN.includes(r.status)), late = r => ['Approved', 'Sent', 'PartiallyReceived'].includes(r.status) && r.expectedDeliveryDate && U.day(r.expectedDeliveryDate) < td;
          box.innerHTML = `<div class="row-flex mb"><span><b>${U.num(open.length)}</b> đơn đang mở · còn chờ nhận <b>${q3(open.reduce((a, r) => a + wait(r), 0))} ${qu}</b></span></div>`
            + (pos.length ? D.table(pos, [
              { label: 'Đơn mua', html: r => `<b>${link('PurchaseOrder', r.id, r.purchaseOrderNumber)}</b>` },
              { label: 'Nhà cung cấp', html: r => esc(r.supplierName || '') },
              { label: 'Giao dự kiến', html: r => D.dmy(r.expectedDeliveryDate) + (late(r) ? ' ' + UI.tag('trễ', 'red') : '') },
              { label: 'Đặt' + (qu ? ' (' + qu + ')' : ''), num: true, html: r => q3(ord(r)) },
              { label: 'Đã nhận', num: true, html: r => q3(rcv(r)) },
              { label: 'Còn chờ', num: true, html: r => (wait(r) > 0 ? '<b>' + q3(wait(r)) + '</b>' : '0') },
              { label: 'Trạng thái', html: r => badge('PurchaseOrder', r.status) },
            ], true) : '<div class="muted small">Chưa có đơn mua có nguyên liệu này.</div>')
            + (gr ? `<h3 class="mt">Phiếu nhận gần nhất</h3>` + (gr.ok && (gr.list || []).length ? D.table(gr.list.slice().sort((a, b) => String(b.receiptDate || '').localeCompare(String(a.receiptDate || ''))).slice(0, 10), [
              { label: 'Phiếu nhận', html: r => `<b>${link('GoodsReceipt', r.id, r.receiptNumber)}</b>` },
              { label: 'Đơn mua', html: r => esc(r.purchaseOrderName || '') },
              { label: 'Ngày', html: r => D.dmy(r.receiptDate) },
              { label: 'Số nhận' + (qu ? ' (' + qu + ')' : ''), num: true, html: r => q3(r.ingredientQuantity) },
              { label: 'Trạng thái', html: r => (r.ingredientInIntake ? UI.tag('Đang nhập – sơ chế', 'blue') : badge('GoodsReceipt', r.status)) },
            ]) : '<div class="muted small">Chưa có phiếu nhận.</div>') : '');
          D.bindRows(box, pos, r => APP.go('scm-po-detail?id=' + encodeURIComponent(r.id)));
        });
      } },
      { label: 'Dùng trong món', screen: 'menu-recipe', render: (box, o) => ingNeed().then(() => {
        const rows = ingUse((o.ingredient || {}).id);
        box.innerHTML = rows.length ? `<div class="small muted mb">${U.num(rows.length)} món có công thức đang áp dụng dùng nguyên liệu này.</div>` + D.table(rows, [
          { label: 'Mã', html: r => `<span class="dl-code">${esc(r.code || '')}</span>` },
          { label: 'Món', html: r => link('Dishe', r.dishId, r.name) },
          { label: 'Nhóm món', html: r => esc(r.cat || '') },
          { label: 'Định lượng trong công thức', num: true, html: r => U.num(r.qty, 3) + ' ' + esc(r.unit || '') },
        ]) : '<div class="muted small">Chưa món nào có công thức đang áp dụng dùng nguyên liệu này.</div>';
      }) },
      { label: 'Tồn kho', render: (box, o) => {
        const lots = (o.listLot || []).filter(l => l.onHandQuantity > 0);
        box.innerHTML = `<h3>Tồn theo kho</h3>` + ((o.listWarehouse || []).length ? balTable(o.listWarehouse) : '<div class="muted small">Chưa có tồn kho.</div>')
          + `<h3 class="mt">Lô còn tồn (hết hạn trước xuất trước)</h3>` + (lots.length ? lotTable(lots) : '<div class="muted small">Không còn lô tồn kho.</div>')
          + (D.can('scm-inv-txn') && (o.listTransaction || []).length ? `<h3 class="mt">Giao dịch kho gần đây</h3>` + txTable(o.listTransaction) : '');
      } },
      // SCB-1.2 (D-161 a – mockup M1): chuỗi dạng Thô → Đã sơ chế → Đã nấu + cài đặt sơ chế / kho bảo quản + công thức dùng dạng sơ chế.
      { label: 'Dạng & sơ chế', render: (box, o) => formsTab(box, (o.ingredient || {}).id) },
      { label: 'Lô', screen: 'scm-lot', render: (box, o) => { box.innerHTML = (o.listLot || []).length ? lotTable(o.listLot) : '<div class="muted small">Chưa có lô.</div>'; } },
    ],
    onAct: (act, o, id, reload) => {
      // UI-6.20 (D-101): Sửa = form Nguyên liệu mới (đọc bản ghi đầy đủ qua Ingredient/GetById).
      if (act === 'edit') return Store.query('Ingredient/GetById', { id }).then(x => { if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được nguyên liệu'), 'err'); const row = {}; Object.keys(x.data).forEach(k => { row[k.charAt(0).toUpperCase() + k.slice(1)] = x.data[k]; }); APP.ingredientForm(row, { onSave: reload }); });
      else if (act === 'lots') APP.go('scm-lot');
    },
  });
  const FORM_HEAD = { RAW: 'Thô – mua vào', PREPPED: 'Đã sơ chế – công thức dùng', COOKED: 'Đã nấu – chỉ khi dư' };
  function formsTab(box, id) {
    box.innerHTML = '<div class="muted small">Đang tải…</div>';
    Store.query('Ingredient/GetForms', { id }).then(x => {
      if (!box.isConnected) return;
      if (!x.ok || !x.data) { box.innerHTML = '<div class="muted small">' + esc(x.message || 'Không tải được dạng nguyên liệu') + '</div>'; return; }
      const d = x.data, canAdd = D.can('scm-ingredient', 'add'), hours = h => (has(h) ? U.num(h) + ' giờ' : '');
      const card = f => {
        const cur = f.id && f.id === d.currentId;
        const body = f.id
          ? `<div class="if-fc-name">${f.id === d.currentId ? esc(f.name || '') : link('Ingredient', f.id, f.name)}</div><div class="small muted">${esc(f.code || '')}${f.status === 'Inactive' ? ' · ' + esc(UI.statusVi('Ingredient', 'Status', 'Inactive')) : ''}</div>
            <div class="if-fc-kv"><span>Tồn (mọi kho)</span><b>${q3(f.onHandQuantity)} ${esc(f.unitName || '')}</b></div>
            ${f.processState === 'PREPPED' ? `<div class="if-fc-kv"><span>Hao hụt sơ chế TB 30 ngày</span><b>${has(f.avgWastePercent30) ? U.num(f.avgWastePercent30, 1) + ' %' : '–'}</b></div><div class="small muted">${f.prepCount30 ? U.num(f.prepCount30) + ' phiếu sơ chế' : 'Chưa có phiếu sơ chế trong 30 ngày'}</div>${has(f.realUnitCost30) ? `<div class="if-fc-kv"><span>Giá thực sau sơ chế</span><b>${U.money(f.realUnitCost30)}/${esc(f.unitName || 'kg')}</b></div>` : ''}${has(f.directPrice) ? `<div class="if-fc-kv"><span>Mua sơ chế sẵn${f.directSupplierName ? ' · ' + esc(f.directSupplierName) : ''}</span><b>${U.money(f.directPrice)}/${esc(f.unitName || 'kg')}</b></div>` : ''}${has(f.rawRealPrice) ? `<div class="if-fc-kv"><span>Mua thô ÷ (1 − hao hụt)</span><b>${U.money(f.rawRealPrice)}/${esc(f.unitName || 'kg')}</b></div>` : ''}${f.cheaperWay ? `<div class="small ${f.cheaperWay === 'PREPPED' ? 'warn' : 'good'}">${f.cheaperWay === 'PREPPED' ? 'Mua sơ chế sẵn đang rẻ hơn tự sơ chế' : 'Mua thô rồi tự sơ chế đang rẻ hơn'}</div>` : ''}` : ''}
            ${f.processState !== 'RAW' ? `<div class="if-fc-kv"><span>Giờ giữ ở kho bảo quản</span><b>${hours(f.kitchenHoldHours) || 'Mặc định ' + hours(f.processState === 'COOKED' ? d.defaultHoldHoursCooked : d.defaultHoldHoursPrepped)}</b></div>` : ''}`
          : `<div class="muted small mb">Chưa có mã ${esc((f.processStateName || '').toLowerCase())}.</div>${canAdd ? `<button class="btn sm" data-mkform="${esc(f.processState)}">${I('plus')} Tạo mã ${esc((f.processStateName || '').toLowerCase())}</button>` : ''}`;
        return `<div class="if-fc${cur ? ' cur' : ''}${f.id ? '' : ' none'}"><div class="if-fc-h">${esc(FORM_HEAD[f.processState] || f.processStateName || '')}</div>${body}</div>`;
      };
      const mode = { OFF: 'Chưa bật (chỉ cài đặt trước)', MEASURE: 'Chỉ đo hao hụt (chưa tách tồn)', FULL: 'Đầy đủ (tách tồn thô / sơ chế)' }[d.prepMode] || d.prepMode;
      const rec = d.listRecipe || [];
      box.innerHTML = D.block('Chuỗi dạng nguyên liệu', `<div class="if-forms">${(d.listForm || []).map(card).join('<div class="if-fa" aria-hidden="true">→</div>')}</div>`)
        + D.split(
          D.block('Cài đặt sơ chế & kho bảo quản', D.kv([['Cần sơ chế trước khi nấu', d.requiresPrep ? 'Có' : 'Không'], ['Giờ giữ kho bảo quản – dạng sơ chế', hours(d.preppedHoldHours) || 'Mặc định ' + hours(d.defaultHoldHoursPrepped)],
            ['Giờ giữ kho bảo quản – dạng đã nấu', hours(d.cookedHoldHours) || 'Mặc định ' + hours(d.defaultHoldHoursCooked)], ['Quản lý sơ chế của hệ thống', esc(mode)]])),
          D.block('Công thức dùng dạng sơ chế', rec.length ? D.table(rec, [
            { label: 'Món', html: r => link('Dishe', r.dishId, r.dishName) },
            { label: 'Định mức', num: true, html: r => q3(r.quantity) + ' ' + esc(r.unitName || '') },
            { label: 'Phiên bản', html: r => esc(r.versionCode || '') },
          ]) : '<div class="muted small">Chưa có công thức đang dùng dạng sơ chế – bếp trưởng rà định mức theo hàng đã sơ chế (R1).</div>'));
      box.querySelectorAll('[data-mkform]').forEach(b => b.onclick = () => {
        b.disabled = true; APP._wantTab = 'Dạng & sơ chế'; APP._wantTabAt = Date.now(); // trang vẽ lại sau khi tải lại bảng Ingredient → mở lại đúng tab
        Store.act('Ingredient/CreateForm', { form: { Id: d.rootId, ProcessState: b.dataset.mkform }, tables: ['Ingredient'] }).then(r => {
          b.disabled = false; if (!r.ok) return; UI.toast(esc((r.res && r.res.responseMessage) || 'Đã tạo mã'), 'ok'); formsTab(box, id);
        });
      });
    });
  }
  function lotTable(rows) {
    return D.table(rows, [
      { label: 'Số lô', html: l => `<b>${link('MaterialLot', l.id, l.lotNumber)}</b>` },
      { label: 'NCC', html: l => esc(l.supplierName || '') },
      { label: 'Ngày nhận', html: l => D.dmy(l.receivedDate) },
      { label: 'HSD', html: l => `<span class="${has(l.daysToExpiry) && l.daysToExpiry <= 3 && l.onHandQuantity > 0 ? 'bad' : ''}">${D.dmy(l.expiryDate) || '–'}</span>` },
      { label: 'Tồn', num: true, html: l => q3(l.onHandQuantity) },
      { label: 'Khả dụng', num: true, html: l => q3(l.availableQuantity) },
      { label: 'QC', html: l => (l.qcStatus ? UI.badge(l.qcStatus, 'MaterialLot', 'QcStatus') : '') },
      { label: 'Trạng thái', html: l => badge('MaterialLot', l.status) + (l.isBlocked && l.onHandQuantity > 0 ? ' <span class="tag red">Chặn xuất</span>' : '') },
    ]);
  }
})();

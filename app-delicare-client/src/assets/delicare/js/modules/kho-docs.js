/* KHO-4 (D-185, mockup docs/frontend-handoff/assets/chung-tu-kho bản 6): Quản lý Kho theo cách làm việc.
 * - Chứng từ kho (#/scm-docs): một màn tra cứu thay 6 mục – tab Nhận hàng · Xuất kho · Chuyển kho · Kiểm kê · Trả NCC · Hủy hàng (chỉ tab có quyền Xem
 *   của loại đó; số trên tab = chứng từ đang dở). Thanh công cụ: tìm → Kho → Trạng thái (Đang dở / Đã xong + trạng thái riêng) → Ngày → số chứng từ.
 *   Bấm dòng → trang / hộp chi tiết đang có của từng loại (‹ n / N › theo danh sách đang lọc). Xuất Excel theo tab (quyền Xuất của loại).
 *   Dữ liệu = API danh sách sẵn có của từng loại (GoodsReceipt/GetAll, MaterialIssue, StockTransfer/GetList, StockCount, SupplierReturn/GetList, StockDisposal/GetList).
 * - Route cũ #/scm-gr, #/scm-issue, #/scm-transfer, #/scm-stockcount, #/scm-supplier-return, #/scm-disposal (không ?id) → tab tương ứng; có ?id → chi tiết như cũ.
 * - Việc khác (APP.khoOtherWork): việc dở của chứng từ khác ở kho của mình – Nhận chuyển · Kiểm kê đang đếm · Chờ hủy · Trả NCC chờ NCC nhận
 *   (Kho hôm nay: tab "Việc khác"; Kho bảo quản hôm nay: khung "Việc khác").
 * - Tồn kho › Lô & hạn dùng (APP.khoLotTab): chọn lô → Chuyển kho (phiếu 2 bước, xuất chuyển ngay) · Đề xuất hủy · Kiểm kê (Đột xuất) · Trả NCC · In tem.
 * Không bảng / cột mới, không API ghi mới. Tải SAU kho-today.js (đăng ký cuối cùng thắng). */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'scm-docs';
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'KHO', grp: 'Quản lý Kho', fn: 'Chứng từ kho', id: ID, name: 'Chứng từ kho', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  const pad = n => String(n).padStart(2, '0');
  const today = () => { const d = new Date(); return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`; };
  const dayOf = v => (v ? String(v).slice(0, 10) : '');
  const dhm = v => { if (!v) return ''; const d = new Date(v); return isNaN(d) ? '' : `${pad(d.getHours())}:${pad(d.getMinutes())} ${pad(d.getDate())}/${pad(d.getMonth() + 1)}`; };
  const listOf = x => (x && x.list && x.list.length ? x.list : x && Array.isArray(x.data) ? x.data : (x && x.data && (x.data.listData || x.data.listItem)) || []);
  const num = v => { const t = String(v == null ? '' : v).trim().replace(/\s/g, ''); if (!t) return null; const n = Number(t.includes(',') ? t.replace(/\./g, '').replace(',', '.') : t); return isFinite(n) ? n : null; };
  const KITCHEN = 'KITCHEN';
  const whKind = type => (String(type || '').toUpperCase() === KITCHEN ? 'Kho bảo quản' : 'Kho hàng hóa');
  const whTypeOf = id => { const w = id && Store.get('Warehouse', id); return w ? w.WarehouseType : null; };
  const whTypeByName = name => { const w = name && Store.rows('Warehouse').find(x => x.Name === name); return w ? w.WarehouseType : null; };
  const can = (screen, k) => Store.perm(screen)[k || 'access'] === true;
  const OPEN = 'Đang dở', DONE = 'Đã xong';
  const DATE_B = ['Hôm nay', '7 ngày', 'Tháng này', 'Cũ hơn'];
  const dateBuckets = at => {
    const d = dayOf(at), t = today(); if (!d) return ['Cũ hơn'];
    const out = []; if (d === t) out.push('Hôm nay');
    if (d >= U.addDays(t, -6)) out.push('7 ngày');
    if (d.slice(0, 7) === t.slice(0, 7)) out.push('Tháng này');
    return out.length ? out : ['Cũ hơn'];
  };

  // ================= Cấu hình 6 loại chứng từ =================
  // row chuẩn: { Id, no, at, c3, wh, kinds[], text, st, tone, open }
  const TYPES = [
    { k: 'gr', screen: 'scm-gr', label: 'Nhận hàng', c3: 'Nhà cung cấp', nav: 'scm-gr',
      load: () => Store.query('GoodsReceipt/GetAll', { Page: 1, PageSize: 500, FromReceiptDate: U.addDays(today(), -89) }).then(x => {
        if (!x.ok) throw x.message; const G = APP.grStage || { of: () => 'OTHER', label: {} };
        return listOf(x).map(r => { const s = G.of(r); return { Id: r.id, no: r.receiptNumber, at: r.receiptDate || r.createdDate, c3: r.supplierName, wh: r.warehouseName, kinds: [whKind(whTypeOf(r.warehouseId))],
          text: r.itemNames || '', st: G.label[s] || UI.statusVi('GoodsReceipt', 'Status', r.status) || r.status, tone: s === 'QC' ? 'orange' : s === 'INTAKE' ? 'blue' : s === 'POSTED' ? 'green' : 'gray', open: s === 'QC' || s === 'INTAKE', raw: r }; });
      }),
      open: r => APP.go('scm-gr-detail?id=' + r.Id) },
    { k: 'issue', screen: 'scm-issue', label: 'Xuất kho', c3: 'Cho',
      load: () => Store.ensure(['MaterialIssue', 'MaterialIssueLine', 'ProductionOrder', 'Ingredient']).then(() => {
        const from = U.addDays(today(), -89), lines = {};
        Store.rows('MaterialIssueLine').forEach(l => { (lines[l.MaterialIssueId] = lines[l.MaterialIssueId] || []).push(l); });
        return Store.rows('MaterialIssue').filter(r => !r.IsDeleted && dayOf(r.IssueDate || r.CreatedDate) >= from).map(r => ({ Id: r.Id, no: r.IssueNumber || r.IssueNo, at: r.IssueDate || r.CreatedDate,
          c3: r.ProductionOrderId ? Store.label('ProductionOrder', r.ProductionOrderId) : (r.Note || ''), wh: Store.label('Warehouse', r.WarehouseId), kinds: [whKind(whTypeOf(r.WarehouseId))],
          text: [...new Set((lines[r.Id] || []).map(l => Store.label('Ingredient', l.IngredientId)))].join(', '), st: UI.statusVi('MaterialIssue', 'Status', r.Status) || r.Status,
          tone: r.Status === 'Draft' ? 'orange' : r.Status === 'Cancelled' ? 'gray' : 'green', open: r.Status === 'Draft', raw: r, lines: lines[r.Id] || [] }));
      }),
      open: r => issueDlg(r) },
    { k: 'transfer', screen: 'scm-transfer', label: 'Chuyển kho', c3: 'Người lập', nav: 'scm-transfer',
      load: () => Store.query('StockTransfer/GetList', { page: 1, pageSize: 500 }).then(x => {
        if (!x.ok) throw x.message;
        return listOf(x).map(r => ({ Id: r.id, no: r.transferNumber, at: r.shippedAt || r.createdDate, c3: r.createdByName, wh: `${r.fromWarehouseName || ''} → ${r.toWarehouseName || ''}`,
          kinds: [whKind(r.fromWarehouseType), whKind(r.toWarehouseType)], text: r.itemSummary || '', st: UI.statusVi('StockTransfer', 'Status', r.status) || r.status,
          tone: r.status === 'InTransit' ? 'orange' : r.status === 'Draft' ? 'blue' : r.status === 'Cancelled' ? 'gray' : 'green', open: r.status === 'InTransit' || r.status === 'Draft', raw: r }));
      }),
      open: r => APP.go('scm-transfer?id=' + r.Id) },
    { k: 'count', screen: 'scm-stockcount', label: 'Kiểm kê', c3: 'Người phụ trách', nav: 'scm-stockcount',
      load: () => Store.ensure(['StockCount', 'Employee']).then(() => Store.rows('StockCount').filter(r => !r.IsDeleted).map(r => ({ Id: r.Id, no: r.CountNumber || r.CountNo, at: r.CountDate || r.CreatedDate,
        c3: r.ResponsibleEmployeeId ? Store.label('Employee', r.ResponsibleEmployeeId) : '', wh: Store.label('Warehouse', r.WarehouseId), kinds: [whKind(whTypeOf(r.WarehouseId))],
        text: [COUNT_TYPE[r.CountType] || r.CountType, r.Note].filter(Boolean).join(' – '), st: UI.statusVi('StockCount', 'Status', r.Status) || r.Status,
        tone: r.Status === 'Posted' ? 'green' : r.Status === 'Cancelled' ? 'gray' : r.Status === 'PendingApproval' ? 'orange' : 'blue', open: !['Posted', 'Cancelled'].includes(r.Status), raw: r }))),
      open: r => APP.go('scm-stockcount-detail?id=' + r.Id) },
    { k: 'return', screen: 'scm-supplier-return', label: 'Trả NCC', c3: 'Nhà cung cấp',
      load: () => Store.query('SupplierReturn/GetList', { state: 'all' }).then(x => {
        if (!x.ok || !x.data) throw x.message;
        return (x.data.listData || []).map(r => ({ Id: r.id, no: r.number, at: r.reportedAt, c3: r.supplierName, wh: r.warehouseName, kinds: [whKind(whTypeByName(r.warehouseName))],
          text: `${r.ingredientName || ''}${r.lotNo ? ' · lô ' + r.lotNo : ''} · ${U.num(r.quantity, 2)} ${r.unitName || ''}`, st: r.stateName || r.state,
          tone: r.state === 'RETURN_POSTED' ? 'green' : r.state === 'RETURN_AGREED' ? 'blue' : r.state === 'RETURN_PENDING' ? 'orange' : 'gray',
          open: r.state === 'RETURN_PENDING' || r.state === 'RETURN_AGREED', raw: r }));
      }),
      open: (r, re) => APP.srDetail && APP.srDetail(r.Id, re) },
    { k: 'disposal', screen: 'scm-disposal', label: 'Hủy hàng', c3: 'Người đề xuất',
      load: () => Store.query('StockDisposal/GetList', {}).then(x => {
        if (!x.ok || !x.data) throw x.message;
        return (x.data.listItem || []).map(r => ({ Id: r.id, no: r.requestNo, at: r.requestedAt, c3: r.requestedByName, wh: r.warehouseName, kinds: [whKind(whTypeOf(r.warehouseId))],
          text: `${r.ingredientName || ''} ${U.num(r.quantity, 2)} ${r.unitName || ''}${r.reason ? ' – ' + r.reason : ''}`, st: r.statusName || r.status,
          tone: r.status === 'Pending' || r.status === 'Approved' ? 'orange' : r.status === 'Done' ? 'green' : 'gray', open: r.status === 'Pending' || r.status === 'Approved', raw: r }));
      }),
      open: (r, re) => disposalDlg(r.raw, re) },
  ];
  const COUNT_TYPE = { ADHOC: 'Đột xuất', DAILY: 'Hằng ngày', WEEKLY: 'Hằng tuần', MONTHLY: 'Hằng tháng' };
  const TYPE_OF_SCREEN = Object.fromEntries(TYPES.map(t => [t.screen, t]));
  APP.khoDocTypes = TYPES;

  // KHO-5.0: Ghi sổ / Hủy / Quét lô phiếu xuất Nháp + Ghi sổ cả ca (cùng API như scm.js issueScreenLive).
  const ISS_TABLES = ['MaterialLot', 'InventoryBalance', 'InventoryTransaction', 'MaterialIssue', 'MaterialIssueLine', 'MaterialReservation', 'ProductionOrder', 'ProductionBatche'];
  const issMsg = (z, def) => { const m = z.res && z.res.responseMessage; return esc(m && m !== 'Lưu thông tin thành công' ? m : def); };
  function issueAct(a, r, re) {
    const no = esc(r.no || '');
    if (a === 'scan') return APP.issueScan(r.Id);
    if (a === 'post') return UI.confirm(`Ghi sổ phiếu xuất <b>${no}</b>? Tồn kho bị trừ theo từng lô, không sửa được sau khi ghi.`,
      () => Store.act('MaterialIssue/Post', { form: { Id: r.Id }, tables: ISS_TABLES }).then(z => { if (!z.ok) return; UI.toast(issMsg(z, 'Đã ghi sổ xuất kho'), 'ok'); re(); }), { ok: 'Ghi sổ xuất kho' });
    if (a === 'cancel') return UI.confirm(`Hủy phiếu xuất nháp <b>${no}</b>?`,
      note => Store.act('MaterialIssue/Cancel', { form: { Id: r.Id, Reason: note }, tables: ISS_TABLES }).then(z => { if (!z.ok) return; UI.toast(issMsg(z, 'Đã hủy phiếu xuất'), 'ok'); re(); }),
      { input: 'Lý do', required: true, ok: 'Xác nhận', danger: true });
  }
  function issueShiftBox(box, re) {
    if (!box) return;
    box.innerHTML = '<div class="card panel mb"><div class="panel-title">Phiếu xuất theo ca</div><div class="small muted">Đang tải…</div></div>';
    Store.query('MaterialIssue/GetShiftGroups', { fromDate: U.addDays(today(), -7) }).then(x => { // 7 ngày: ca quá hạn chưa ghi sổ vẫn hiện
      if (!box.isConnected) return;
      const rows = (x && (x.list || x.listData || (Array.isArray(x.data) ? x.data : null))) || [];
      const open = rows.filter(g => g.draftCount);
      if (!open.length) { box.innerHTML = ''; return; } // không có ca chờ ghi sổ → không chiếm chỗ
      const MAXR = 5, more = open.length - MAXR;
      const drafts = g => (g.listIssue || []).filter(it => it.status !== 'Issued').map(it => esc(it.issueNumber || '') + ' · ' + esc(it.productionOrderNumber || '') + ' (' + it.lineCount + ' dòng)').join('<br>');
      box.innerHTML = `<div class="card panel mb"><div class="panel-title">Phiếu xuất theo ca – Ghi sổ cả ca</div><div class="panel-desc">Phiếu Nháp do hệ thống tạo khi phát hành kế hoạch sản xuất. Kiểm (quét lô từng phiếu ở bảng dưới) rồi Ghi sổ cả ca.</div><div class="table-wrap mt"><table class="table dc-table"><thead><tr><th>Kế hoạch</th><th>Ca</th><th>Phiếu</th><th class="num">Nháp</th><th class="num">Đã xuất</th><th></th></tr></thead><tbody>${open.map((g, i) => `<tr${i >= MAXR ? ' data-more hidden' : ''}><td>${esc(g.planNumber || '')}</td><td><b>${esc(g.shiftName || g.shiftCode || '')}</b></td><td class="small">${drafts(g)}</td><td class="num">${U.num(g.draftCount)}</td><td class="num">${U.num(g.issuedCount)}</td><td class="actions"><button class="btn xs primary" data-shp="${i}">Ghi sổ cả ca</button></td></tr>`).join('')}</tbody></table></div>${more > 0 ? `<button type="button" class="btn sm mt" id="cdShMore">Xem tất cả ${U.num(open.length)} ca</button>` : ''}</div>`;
      const mb = box.querySelector('#cdShMore');
      if (mb) mb.onclick = () => { box.querySelectorAll('[data-more]').forEach(tr => tr.hidden = false); mb.remove(); };
      box.querySelectorAll('[data-shp]').forEach(b => b.onclick = () => {
        const g = open[+b.dataset.shp];
        UI.confirm(`Ghi sổ <b>${U.num(g.draftCount)}</b> phiếu xuất Nháp của ca <b>${esc(g.shiftName || g.shiftCode || '')}</b> (kế hoạch ${esc(g.planNumber || '')})? Tồn kho bị trừ, giữ chỗ giảm theo số xuất.`,
          () => Store.act('MaterialIssue/PostShift', { form: { Tag: g.tag }, tables: ISS_TABLES }).then(z => { if (!z.ok) return; const m = (z.res && z.res.responseMessage) || z.message || 'Đã ghi sổ cả ca'; UI.toast(esc(m), /lỗi/.test(m) || (z.res && z.res.data === 0) ? 'warn' : 'ok'); re(); }), { ok: 'Ghi sổ cả ca' });
      });
    });
  }

  function issueDlg(r) {
    const lines = r.lines || [];
    UI.modal({ title: 'Phiếu xuất kho ' + esc(r.no || ''), sub: esc([r.wh, r.c3, dhm(r.at)].filter(Boolean).join(' · ')), size: 'lg',
      body: `<div class="mb">${UI.tag(esc(r.st), r.tone)}</div>` + (lines.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Mặt hàng</th><th>Lô</th><th class="num">Số lượng</th></tr></thead><tbody>${lines.map(l => `<tr><td>${esc(Store.label('Ingredient', l.IngredientId))}</td><td>${esc(l.MaterialLotId ? Store.label('MaterialLot', l.MaterialLotId) : '–')}</td><td class="num">${U.num(l.Quantity != null ? l.Quantity : l.IssuedQuantity, 2)}</td></tr>`).join('')}</tbody></table></div>` : '<div class="muted">Phiếu chưa có dòng.</div>'),
      foot: '<button class="btn" data-close>Đóng</button>' });
  }

  // Hủy hàng: chi tiết + Duyệt / Từ chối (người duyệt – giữ cùng API Phê duyệt) · Xác nhận đã hủy · Rút đề xuất.
  function disposalDlg(d, re) {
    const appr = d.status === 'Pending' && Store.canApprove('scm-disposal');
    UI.modal({ title: 'Đề xuất hủy ' + esc(d.requestNo || ''), sub: esc(`${d.warehouseName || ''} · ${dhm(d.requestedAt)}`),
      body: `<div class="mb">${UI.tag(esc(d.statusName || d.status || ''), d.status === 'Done' ? 'green' : d.status === 'Pending' || d.status === 'Approved' ? 'orange' : 'gray')}</div>
        <div class="form-grid"><div><div class="small muted">Mặt hàng</div><b>${esc(d.ingredientName || '')}</b>${d.lotNumber ? `<div class="small muted">Lô ${esc(d.lotNumber)}</div>` : ''}</div>
        <div><div class="small muted">Số lượng</div><b>${U.num(d.quantity, 2)} ${esc(d.unitName || '')}</b>${d.amount != null ? `<div class="small muted">${U.num(d.amount)} ₫</div>` : ''}</div>
        <div><div class="small muted">Lý do</div>${esc(d.reason || '–')}</div><div><div class="small muted">Người đề xuất</div>${esc(d.requestedByName || '')}</div></div>
        ${appr ? '<input class="input mt" id="dpNote" placeholder="Ghi chú (bắt buộc khi từ chối)">' : ''}`,
      foot: '<button class="btn" data-close>Đóng</button>' + (d.canCancel ? '<button class="btn" id="dpX">Rút đề xuất</button>' : '')
        + (appr ? '<button class="btn danger" id="dpNo">Từ chối</button><button class="btn primary" id="dpOk">Duyệt</button>' : '')
        + (d.canConfirm ? '<button class="btn primary" id="dpDone">Xác nhận đã hủy</button>' : ''),
      onMount: (m, close) => {
        const decide = ok => { const note = (m.querySelector('#dpNote') || {}).value || ''; if (!ok && note.trim().length < 3) return UI.toast('Nhập lý do từ chối', 'warn');
          Store.act('ApprovalRequest/Decide', { form: { Id: d.id, Approve: ok, Note: note.trim() }, tables: ['ApprovalRequest'] }).then(z => { if (!z.ok) return; close(); UI.toast(ok ? 'Đã duyệt – nhân viên kho xác nhận hủy ở Việc khác.' : 'Đã từ chối.', 'ok'); if (re) re(); }); };
        const b = id => m.querySelector(id);
        if (b('#dpOk')) b('#dpOk').onclick = () => decide(true);
        if (b('#dpNo')) b('#dpNo').onclick = () => decide(false);
        if (b('#dpX')) b('#dpX').onclick = () => Store.act('ApprovalRequest/Cancel', { form: { Id: d.id, Reason: 'Người đề xuất rút lại' }, tables: ['ApprovalRequest'] }).then(z => { if (!z.ok) return; close(); UI.toast('Đã rút đề xuất', 'ok'); if (re) re(); });
        if (b('#dpDone')) b('#dpDone').onclick = () => { close(); confirmDisposal(d, re); };
      } });
  }
  // Hủy là việc vật lý đã làm – chưa có API hoàn tác → giữ hộp xác nhận (như stock-disposal.js).
  function confirmDisposal(r, re) {
    UI.confirm(`Đã đổ bỏ <b>${U.num(r.quantity, 2)} ${esc(r.unitName || '')} ${esc(r.ingredientName || '')}</b>${r.lotNumber ? ' (lô ' + esc(r.lotNumber) + ')' : ''}?<br><span class="small muted">Máy chủ ghi sổ hủy và trừ tồn ngay.</span>`,
      () => Store.act('StockDisposal/Confirm', { form: { Id: r.id }, tables: ['InventoryBalance', 'InventoryTransaction', 'MaterialLot', 'ApprovalRequest'] }).then(z => { if (!z.ok) return; UI.toast(esc((z.res && z.res.responseMessage) || `Đã xác nhận hủy ${r.requestNo || ''}`), 'ok'); if (re) re(); }),
      { title: 'Xác nhận hủy hàng', ok: 'Đã hủy – ghi sổ' });
  }

  // ================= Màn Chứng từ kho =================
  const st = { tab: null, cache: {}, at: {} };
  const visibleTypes = () => TYPES.filter(t => can(t.screen));
  const loadType = (t, force) => {
    if (!force && t.k !== 'issue' && st.cache[t.k] && Date.now() - st.at[t.k] < 30000) return st.cache[t.k];
    st.at[t.k] = Date.now();
    return (st.cache[t.k] = t.load().catch(e => { delete st.cache[t.k]; throw e; }));
  };
  APP.register(ID, (el, f, p) => {
    f = f || FN[ID];
    const types = visibleTypes();
    if (p && p.tab && types.some(t => t.k === p.tab)) st.tab = p.tab;
    if (!types.some(t => t.k === st.tab)) st.tab = types.length ? types[0].k : null;
    const re = () => { st.at = {}; APP.SCREENS[ID](el, f, {}); };
    el.innerHTML = APP.header(f, '<button class="btn" id="cdX">' + I('export') + ' Xuất Excel</button>', { noNote: true, sub: 'Tra cứu chứng từ kho. Việc mới bắt đầu ở Tồn kho / Kho hôm nay; việc dở ở Kho hôm nay › Việc khác; duyệt ở Phê duyệt.' })
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" id="cdTabs"></div><div id="cdBody"><div class="muted small">Đang tải…</div></div></div>';
    const tabsEl = el.querySelector('#cdTabs'), body = el.querySelector('#cdBody');
    if (!types.length) { body.innerHTML = '<div class="muted">Tài khoản chưa được cấp quyền xem loại chứng từ kho nào.</div>'; el.querySelector('#cdX').remove(); return; }
    const counts = {};
    const paintTabs = () => {
      tabsEl.innerHTML = types.map(t => `<button type="button" class="tab ${st.tab === t.k ? 'active' : ''}" data-cd="${t.k}">${esc(t.label)}<span class="dl-c ${counts[t.k] ? 'w' : ''}">${counts[t.k] == null ? '' : U.num(counts[t.k])}</span></button>`).join('');
      tabsEl.querySelectorAll('[data-cd]').forEach(b => b.onclick = () => { if (st.tab === b.dataset.cd) return; st.tab = b.dataset.cd; history.replaceState(null, '', APP.href(ID + '?tab=' + st.tab)); paint(); });
    };
    types.forEach(t => loadType(t).then(rows => { counts[t.k] = rows.filter(r => r.open).length; if (el.isConnected) paintTabs(); }, () => {}));
    let tbl = null, cur = null;
    const paint = () => {
      paintTabs();
      const t = types.find(x => x.k === st.tab); cur = t;
      body.innerHTML = '<div class="muted small">Đang tải…</div>';
      loadType(t).then(rows => {
        if (!el.isConnected || cur !== t) return;
        // KHO-5.0 (D-188 o): người có quyền Sửa Xuất kho thấy lại khối Phiếu xuất theo ca + nút trên dòng phiếu Nháp (bỏ khi KHO-5.3 xong).
        const issEdit = t.k === 'issue' && can('scm-issue', 'edit');
        let host = body;
        if (issEdit) { body.innerHTML = '<div id="cdShift"></div><div id="cdTbl"></div>'; host = body.querySelector('#cdTbl'); issueShiftBox(body.querySelector('#cdShift'), re); }
        const stOrder = [OPEN, DONE, ...new Set(rows.map(r => r.st))];
        tbl = UI.table(host, {
          rows, navKey: t.nav || null, sort: 'at', dir: -1,
          list2: { item: 'chứng từ', unit: 'chứng từ', placeholder: 'Tìm số chứng từ, NCC, mặt hàng…',
            searchText: r => [r.no, r.c3, r.wh, r.text, r.st].join(' '),
            filters: [{ k: 'wh', label: 'Kho', get: r => [...new Set([...(r.kinds || []), ...String(r.wh || '').split(' → ').filter(Boolean)])], order: ['Kho hàng hóa', 'Kho bảo quản'] },
              { k: 'st', label: 'Trạng thái', get: r => [r.open ? OPEN : DONE, r.st], order: stOrder },
              { k: 'day', label: 'Ngày', get: r => dateBuckets(r.at), order: DATE_B }] },
          cols: [{ k: 'no', label: 'Số chứng từ', render: r => `<b class="dl-code">${esc(r.no || '')}</b>` },
            { k: 'at', label: 'Lúc', text: r => dhm(r.at), sortv: r => r.at || '', render: r => esc(dhm(r.at)) },
            { k: 'c3', label: t.c3, render: r => esc(r.c3 || '–') },
            { k: 'wh', label: 'Kho', render: r => esc(r.wh || '') },
            { k: 'text', label: 'Nội dung', render: r => `<div class="dl-one" title="${esc(r.text || '')}">${esc(r.text || '–')}</div>` },
            { k: 'st', label: 'Trạng thái', sortv: r => (r.open ? 0 : 1) + r.st, render: r => UI.tag(esc(r.st || ''), r.tone) }],
          onRow: id => { const r = rows.find(x => String(x.Id) === String(id)); if (!r) return;
            if (t.nav) APP._back = { screen: t.nav, hash: location.hash, scroll: window.scrollY }; t.open(r, re); },
          actions: issEdit ? r => (r.raw.Status === 'Draft' ? `${APP.issueScan ? `<button class="btn xs orange" data-ia="scan" data-id="${esc(r.Id)}">Quét lô</button>` : ''}<button class="btn xs primary" data-ia="post" data-id="${esc(r.Id)}">Ghi sổ</button><button class="btn xs danger" data-ia="cancel" data-id="${esc(r.Id)}">Hủy</button>` : '') : null,
          after: issEdit ? root => root.querySelectorAll('[data-ia]').forEach(b => b.onclick = e => { e.stopPropagation(); const r = rows.find(x => String(x.Id) === b.dataset.id); if (r) issueAct(b.dataset.ia, r, re); }) : null,
        });
        if (p && p.st === 'open' && !st.stApplied) { st.stApplied = true; tbl.setMulti('st', [OPEN]); }
      }, msg => { if (el.isConnected && cur === t) body.innerHTML = `<div class="muted">${esc(msg || 'Không tải được danh sách')}</div>`; });
    };
    paint();
    // Xuất Excel theo tab (CSV, theo dòng đang lọc) – quyền Xuất của loại chứng từ.
    el.querySelector('#cdX').onclick = () => {
      const t = types.find(x => x.k === st.tab); if (!t) return;
      if (Store.perm(t.screen).exp === false) return UI.toast('Tài khoản không có quyền xuất ' + esc(t.label.toLowerCase()), 'warn');
      loadType(t).then(all => {
        const ids = new Set((UI._nav && t.nav && UI._nav[t.nav]) || []), rows = t.nav && ids.size ? all.filter(r => ids.has(r.Id)) : all;
        U.csv(rows, [{ k: 'no', label: 'Số chứng từ' }, { k: 'at', label: 'Lúc', text: r => dhm(r.at) }, { k: 'c3', label: t.c3 }, { k: 'wh', label: 'Kho' }, { k: 'text', label: 'Nội dung' }, { k: 'st', label: 'Trạng thái' }],
          `${U.fileName('Chung tu kho ' + t.label)}_${today()}.csv`);
        UI.toast('Đã xuất ' + U.num(rows.length) + ' chứng từ', 'ok');
      });
    };
  });

  // Route cũ: không ?id → tab của Chứng từ kho; có ?id → chi tiết như cũ (link cũ trong bot, thông báo, Việc của tôi vẫn mở được).
  TYPES.forEach(t => {
    const base = APP.SCREENS[t.screen];
    APP.register(t.screen, (el, f, p) => {
      if (!Store.isLive) return base && base(el, f, p);
      if (p && p.id && base) return base(el, f, p);
      if (t.k === 'return' && p && p.find && base) return base(el, f, p); // ACC-5: mở lập phiếu trả từ phiếu nhận / lô
      if (t.k === 'issue' && p && p.tab === 'res' && base) return base(el, f, p); // Giữ chỗ nguyên liệu (Xuất kho) giữ nguyên
      APP.go(ID + '?tab=' + t.k + (p && (p.tab === 'Pending' || p.tab === 'Approved' || p.tab === 'wait') ? '&st=open' : ''));
    });
  });
  APP.disposalList = () => APP.go(ID + '?tab=disposal');

  // ================= Việc khác (Kho hôm nay / Kho bảo quản hôm nay) =================
  // kitchen = true: việc của kho bảo quản (WarehouseType KITCHEN); false: các kho còn lại. Trả về Promise<số việc>.
  APP.khoOtherWork = (box, opt) => {
    opt = opt || {};
    const mine = type => (String(type || '').toUpperCase() === KITCHEN) === !!opt.kitchen;
    const jobs = [];
    const q = (screen, fn) => (can(screen) ? fn().catch(() => []) : Promise.resolve([]));
    return Promise.all([
      Store.ensure('Warehouse'),
      q('scm-transfer', () => Store.query('StockTransfer/GetList', { page: 1, pageSize: 500 }).then(x => listOf(x).filter(r => r.canReceive && mine(r.toWarehouseType)).map(r => ({
        Id: 'tf' + r.id, kind: 'Nhận chuyển', tone: 'orange', no: r.transferNumber, text: `${r.fromWarehouseName || ''} → ${r.toWarehouseName || ''}: ${r.itemSummary || ''}`, at: r.shippedAt || r.createdDate,
        btn: r.kind === 'RETURN' ? 'Nhận lại' : 'Nhận chuyển', primary: true, go: done => APP.transferReceive(r.id, done) })))),
      q('scm-stockcount', () => Store.ensure('StockCount').then(() => Store.rows('StockCount').filter(r => !r.IsDeleted && ['Draft', 'Counting'].includes(r.Status) && mine(whTypeOf(r.WarehouseId))).map(r => ({
        Id: 'sc' + r.Id, kind: 'Kiểm kê đang đếm', tone: 'blue', no: r.CountNumber || r.CountNo, text: `${COUNT_TYPE[r.CountType] || r.CountType || ''} · ${Store.label('Warehouse', r.WarehouseId)}`, at: r.CountDate || r.CreatedDate,
        btn: 'Đếm tiếp', go: () => APP.scmStockCount && APP.scmStockCount.countModal(r.Id) })))),
      q('scm-disposal', () => Store.query('StockDisposal/GetList', {}).then(x => ((x.data && x.data.listItem) || []).filter(r => r.canConfirm && mine(whTypeOf(r.warehouseId))).map(r => ({
        Id: 'dp' + r.id, kind: 'Chờ hủy', tone: 'orange', no: r.requestNo, text: `${r.ingredientName || ''} ${U.num(r.quantity, 2)} ${r.unitName || ''}${r.reason ? ' – ' + r.reason : ''}`, at: r.requestedAt,
        btn: 'Xác nhận đã hủy', primary: true, go: done => confirmDisposal(r, done) })))),
      q('scm-supplier-return', () => Store.query('SupplierReturn/GetList', { state: 'all' }).then(x => ((x.data && x.data.listData) || []).filter(r => r.state === 'RETURN_AGREED' && r.canPost && mine(whTypeByName(r.warehouseName))).map(r => ({
        Id: 'sr' + r.id, kind: 'Trả NCC', tone: 'blue', no: r.number, text: `${r.supplierName || ''}: ${r.ingredientName || ''} ${U.num(r.quantity, 2)} ${r.unitName || ''}`, at: r.reportedAt,
        btn: 'NCC đã nhận', go: done => APP.srDetail(r.id, done) })))),
    ]).then(([, ...lists]) => {
      lists.forEach(l => jobs.push(...l));
      if (box && box.isConnected) {
        const where = opt.kitchen ? 'Kho bảo quản' : 'Kho';
        box.innerHTML = `<div class="small muted mb">Việc dở của các chứng từ khác ở ${where} – bấm để làm tiếp; tra lại ở Chứng từ kho.</div><div data-ow></div>`;
        UI.table(box.querySelector('[data-ow]'), { rows: jobs, sort: 'at', dir: -1,
          list2: { item: 'việc', unit: 'việc', placeholder: 'Tìm chứng từ, mặt hàng…', searchText: r => [r.kind, r.no, r.text].join(' ') },
          cols: [{ k: 'kind', label: 'Loại việc', render: r => UI.tag(esc(r.kind), r.tone) }, { k: 'no', label: 'Chứng từ', render: r => `<b>${esc(r.no || '')}</b>` },
            { k: 'text', label: 'Nội dung', render: r => `<div class="dl-one" title="${esc(r.text)}">${esc(r.text)}</div>` }, { k: 'at', label: 'Lúc', sortv: r => r.at || '', text: r => dhm(r.at), render: r => esc(dhm(r.at)) }],
          actions: r => `<button class="btn xs ${r.primary ? 'primary' : ''}" data-ow="${esc(r.Id)}">${esc(r.btn)}</button>`,
          after: root => root.querySelectorAll('[data-ow]').forEach(b => b.onclick = e => { e.stopPropagation(); const j = jobs.find(x => x.Id === b.dataset.ow); if (j) j.go(() => (opt.done ? opt.done() : APP.refresh())); }) });
      }
      return jobs.length;
    });
  };

  // ================= Tồn kho › Lô & hạn dùng: chọn lô → hành động =================
  const lotSel = new Set();
  // KHO-4.6 (D-187 d, e): cấu hình "chọn lô → thao tác" dùng chung – tab Theo lô (kho-stock.js) + trang chi tiết mặt hàng tồn › Lô (FEFO).
  // rows: dòng GetByLot có Id; null = tài khoản không có thao tác nào.
  APP.khoLotSelect = (rows, reload, set) => {
    const pT = can('scm-transfer', 'add') || can('scm-transfer', 'edit'), pD = APP.canDispose && APP.canDispose(), pC = can('scm-stockcount', 'add'), pR = can('scm-supplier-return', 'add');
    const pP = !!(APP.lotLabels && (Store.perm('scm-lot').print || Store.perm('scm-inv-balance').print || Store.perm('scm-gr').print));
    if (!(pT || pD || pC || pR || pP)) return null;
    const pick = ids => rows.filter(r => ids.includes(String(r.Id)));
    const oneSup = s => s.length && s.every(r => r.supplierId) && new Set(s.map(r => r.supplierId)).size === 1;
    return { set: set || new Set(), can: r => !r.isIntake,
      bar: ids => { const s = pick(ids), n = U.num(s.length), sup = oneSup(s);
        return (pT ? `<button class="btn sm primary" data-lb="tf">Chuyển kho ${n}</button>` : '') + (pD ? `<button class="btn sm" data-lb="dp">Đề xuất hủy ${n}</button>` : '')
          + (pC ? `<button class="btn sm" data-lb="sc">Kiểm kê ${n}</button>` : '') + (pR ? `<button class="btn sm" data-lb="sr" ${sup ? '' : 'disabled title="Chỉ lô cùng 1 NCC, chưa nấu"'}>Trả NCC${sup ? ' ' + n : ''}</button>` : '')
          + (pP ? `<button class="btn sm" data-lb="lb">In tem ${n}</button>` : ''); },
      wire: (bar, ids, clear) => bar.querySelectorAll('[data-lb]').forEach(b => b.onclick = () => {
        const s = pick(ids), a = b.dataset.lb;
        if (a === 'tf') return transferLots(s, () => { clear(); reload(); });
        if (a === 'dp') return disposeLots(s, () => { clear(); reload(); });
        if (a === 'sc') return countLots(s, () => { clear(); reload(); });
        if (a === 'sr') return returnLots(s, () => { clear(); reload(); });
        if (a === 'lb') { const l = s.filter(r => r.materialLotId); if (!l.length) return UI.toast('Các dòng chọn không có lô để in tem', 'warn'); APP.lotLabels(l.map(r => ({ id: r.materialLotId, lotNumber: r.lotNumber, ingredientName: r.ingredientName, expiryDate: r.expiryDate }))); clear(); }
      }) };
  };
  // KHO-4.6 (D-187 c): Kiểm kê n mặt hàng = phiếu Đột xuất mọi lô của các mặt hàng chọn (cùng hộp với chọn lô).
  APP.khoCountLots = (s, done) => countLots(s, done);
  APP.khoLotTab = (box, el) => {
    const pT = can('scm-transfer', 'add') || can('scm-transfer', 'edit'), pD = APP.canDispose && APP.canDispose(), pC = can('scm-stockcount', 'add'), pR = can('scm-supplier-return', 'add');
    const pP = !!(APP.lotLabels && (Store.perm('scm-lot').print || Store.perm('scm-inv-balance').print || Store.perm('scm-gr').print));
    const any = pT || pD || pC || pR || pP;
    const reload = () => APP.refresh();
    lotSel.clear();
    Store.ensure('Warehouse').then(() => Store.query('InventoryBalance/GetByLot', { IncludeZero: false })).then(x => {
      if (!box.isConnected) return;
      if (!x.ok) { box.innerHTML = `<div class="muted">${esc(x.message || 'Không tải được tồn theo lô')}</div>`; return; }
      // Hàng Đang nhập – sơ chế không nằm ở đây (tab riêng) – không chuyển / hủy / trả được.
      const rows = listOf(x).filter(r => r.onHandQuantity > 0 && !r.isIntake).map(r => Object.assign({ Id: r.balanceId }, r));
      const hot = r => r.isExpired || (r.daysToExpiry != null && r.daysToExpiry <= 2);
      const pick = ids => rows.filter(r => ids.includes(String(r.Id)));
      const oneSup = s => s.length && s.every(r => r.supplierId) && new Set(s.map(r => r.supplierId)).size === 1;
      UI.table(box, {
        rows, sort: 'expiryDate', dir: 1,
        list2: { item: 'lô', unit: 'lô', placeholder: 'Tìm mặt hàng, lô, NCC…', searchText: r => [r.lotNumber, r.ingredientName, r.ingredientCode, r.supplierName, r.warehouseName].join(' '),
          filters: [{ k: 'kho', label: 'Kho', get: r => [whKind(r.warehouseType), r.warehouseName], order: ['Kho hàng hóa', 'Kho bảo quản'] },
            { k: 'hsd', label: 'Hạn dùng', get: r => (hot(r) ? 'Sắp / quá hạn (< 48 giờ)' : null) },
            { k: 'sup', label: 'Nhà cung cấp', get: r => r.supplierName || null }] },
        cols: [{ k: 'lotNumber', label: 'Lô', render: r => `<b>${esc(r.lotNumber || 'Không lô')}</b>` },
          { k: 'ingredientName', label: 'Mặt hàng', render: r => `${esc(r.ingredientName || '')}${r.isBlocked ? `<div class="small bad">${esc(r.blockReason)}</div>` : ''}` },
          { k: 'warehouseName', label: 'Kho' },
          { k: 'onHandQuantity', label: 'Tồn', num: true, render: r => `${U.num(r.onHandQuantity, 2)} ${esc(r.unitName || '')}` },
          { k: 'expiryDate', label: 'Hạn dùng', sortv: r => r.expiryDate || '9999', text: r => (r.expiryDate ? U.date(r.expiryDate) : ''),
            render: r => (r.expiryDate ? U.date(r.expiryDate) : '<span class="muted">–</span>') + (r.isExpired ? ' ' + UI.tag('Quá hạn', 'red') : hot(r) ? ' ' + UI.tag('< 48 giờ', 'orange') : '') },
          { k: 'supplierName', label: 'Nhà cung cấp', render: r => esc(r.supplierName || '–') },
          { k: 'labelPending', label: 'Tem', text: r => (r.labelPending ? 'Chưa in' : 'Đã in'), render: r => (r.materialLotId ? (r.labelPending ? '<span class="warn-t" style="color:#c2620f">Chưa in</span>' : 'Đã in') : '<span class="muted">–</span>') }],
        onRow: id => { const r = rows.find(z => String(z.Id) === String(id)); if (r && r.materialLotId) APP.go('scm-lot-detail?id=' + r.materialLotId); },
        select: any ? { set: lotSel, can: r => !r.isIntake,
          bar: ids => { const s = pick(ids), n = U.num(s.length), sup = oneSup(s);
            return (pT ? `<button class="btn sm primary" data-lb="tf">Chuyển kho ${n}</button>` : '') + (pD ? `<button class="btn sm" data-lb="dp">Đề xuất hủy ${n}</button>` : '')
              + (pC ? `<button class="btn sm" data-lb="sc">Kiểm kê ${n}</button>` : '') + (pR ? `<button class="btn sm" data-lb="sr" ${sup ? '' : 'disabled title="Chỉ lô cùng 1 NCC, chưa nấu"'}>Trả NCC${sup ? ' ' + n : ''}</button>` : '')
              + (pP ? `<button class="btn sm" data-lb="lb">In tem ${n}</button>` : ''); },
          wire: (bar, ids, clear) => bar.querySelectorAll('[data-lb]').forEach(b => b.onclick = () => {
            const s = pick(ids), a = b.dataset.lb;
            if (a === 'tf') return transferLots(s, () => { clear(); reload(); });
            if (a === 'dp') return disposeLots(s, () => { clear(); reload(); });
            if (a === 'sc') return countLots(s, () => { clear(); reload(); });
            if (a === 'sr') return returnLots(s, () => { clear(); reload(); });
            if (a === 'lb') { const l = s.filter(r => r.materialLotId); if (!l.length) return UI.toast('Các dòng chọn không có lô để in tem', 'warn'); APP.lotLabels(l.map(r => ({ id: r.materialLotId, lotNumber: r.lotNumber, ingredientName: r.ingredientName, expiryDate: r.expiryDate }))); clear(); }
          }) } : null,
      });
      if (!box.querySelector('.kho-lot-note')) box.insertAdjacentHTML('beforeend', '<div class="small muted mt kho-lot-note">Hành động bắt đầu từ lô đang xem · Chuyển kho là phiếu 2 bước (kho đến nhận ở Việc khác) · Hàng Đang nhập – sơ chế không chuyển / hủy / trả được ở đây.</div>');
    });
  };
  APP.khoLotHead = () => (can('scm-stockcount', 'add') && APP.scmStockCount && APP.scmStockCount.create ? `<button class="btn" id="ivCount">${I('check')} Kiểm kê…</button>` : '');
  APP.khoLotHeadWire = el => { const b = el.querySelector('#ivCount'); if (b) b.onclick = () => APP.scmStockCount.create(); };

  const sameWh = (s, msg) => { if (new Set(s.map(r => r.warehouseId)).size > 1) { UI.toast(msg, 'warn'); return false; } return true; };
  const lotLine = r => `<b>${esc(r.lotNumber || 'Không lô')}</b> · ${esc(r.ingredientName || '')}<div class="small muted">${esc(r.warehouseName || '')} · còn ${U.num(r.onHandQuantity, 2)} ${esc(r.unitName || '')}</div>`;
  const qtyRows = (s, head, def) => `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Lô</th>${head}</tr></thead><tbody>${s.map((r, i) => `<tr><td>${lotLine(r)}</td>${def(r, i)}</tr>`).join('')}</tbody></table></div>`;
  const qIn = (i, v) => `<td class="num"><input class="input" data-q="${i}" inputmode="decimal" value="${v == null ? '' : +(+v).toFixed(3)}" style="width:110px"></td>`;
  const readQty = (m, s, max) => {
    const out = [];
    for (let i = 0; i < s.length; i++) {
      const v = num(m.querySelector(`[data-q="${i}"]`).value), lim = max(s[i]);
      if (!(v > 0) || v > lim + 1e-9) { UI.toast(`${esc(s[i].lotNumber || s[i].ingredientName || '')}: số lượng phải > 0 và không vượt tồn lô.`, 'warn'); return null; }
      out.push(v);
    }
    return out;
  };

  function transferLots(s, done) {
    if (!sameWh(s, 'Chọn lô của cùng một kho đi.')) return;
    const from = s[0];
    Store.query('StockTransfer/GetWarehouses').then(x => {
      const whs = (x.list || []).filter(w => w.id !== from.warehouseId);
      if (!whs.length) return UI.toast('Không có kho đến', 'warn');
      const fromKitchen = String(from.warehouseType || '').toUpperCase() === KITCHEN;
      const def = (whs.find(w => (String(w.warehouseType || '').toUpperCase() === KITCHEN) !== fromKitchen) || whs[0]).id;
      UI.modal({ title: 'Chuyển kho – phiếu 2 bước', size: 'lg', sub: 'Từ ' + esc(from.warehouseName || '') + ' · Xuất chuyển xong, bên nhận bấm Nhận chuyển ở mục Việc khác',
        body: `<div class="field"><label>Kho đến <span class="req">*</span></label><select class="input" id="ltTo">${whs.map(w => `<option value="${esc(w.id)}" ${w.id === def ? 'selected' : ''}>${esc(w.name || w.code || '')}</option>`).join('')}</select></div>`
          + qtyRows(s, '<th class="num">Số chuyển</th>', (r, i) => qIn(i, r.availableQuantity > 0 ? r.availableQuantity : r.onHandQuantity)),
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="ltGo">Xuất chuyển</button>',
        onMount: (m, close) => m.querySelector('#ltGo').onclick = () => {
          const q = readQty(m, s, r => (r.availableQuantity > 0 ? r.availableQuantity : 0)); if (!q) return;
          const to = m.querySelector('#ltTo').value, toName = (whs.find(w => w.id === to) || {}).name || '';
          Store.act('StockTransfer/Create', { json: { fromWarehouseId: from.warehouseId, toWarehouseId: to, note: null, ship: true, listLine: s.map((r, i) => ({ ingredientId: r.ingredientId, lotId: r.materialLotId || null, quantity: q[i], unitId: r.unitId })) },
            tables: ['InventoryBalance', 'InventoryTransaction', 'MaterialLot'] }).then(z => {
            if (!z.ok) return; close(); st.at = {};
            UI.toast(esc((z.res && z.res.responseMessage) || `Đã xuất chuyển – hàng “Đang chuyển”, chờ ${toName} nhận.`), 'ok'); done();
          });
        } });
    });
  }

  const DISPOSE_WHY = ['Quá hạn giữ', 'Hỏng / biến chất', 'Kiểm tra không đạt', 'Khác'];
  function disposeLots(s, done) {
    UI.modal({ title: 'Đề xuất hủy', size: 'lg', sub: `${U.num(s.length)} lô · COO duyệt → nhân viên kho xác nhận đã hủy`,
      body: qtyRows(s, '<th class="num">Số hủy</th>', (r, i) => qIn(i, r.onHandQuantity))
        + `<div class="form-grid mt"><div class="field"><label>Lý do <span class="req">*</span></label><select class="input" id="ldWhy">${DISPOSE_WHY.map(w => `<option>${esc(w)}</option>`).join('')}</select></div>
          <div class="field"><label>Ghi chú</label><input class="input" id="ldNote" maxlength="1000" placeholder="Bắt buộc khi chọn Khác"></div>
          <div class="field"><label>Ảnh hàng hỏng (không bắt buộc)</label><input type="file" accept="image/*" id="ldImg" class="input"></div></div>
          <div class="small muted mt">Chưa trừ tồn khi gửi. Mỗi lô một đề xuất.</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="ldGo">Gửi duyệt</button>',
      onMount: (m, close) => m.querySelector('#ldGo').onclick = () => {
        const q = readQty(m, s, r => r.onHandQuantity); if (!q) return;
        const why = m.querySelector('#ldWhy').value, note = m.querySelector('#ldNote').value.trim();
        if (why === 'Khác' && note.length < 3) return UI.toast('Ghi rõ lý do ở ô Ghi chú', 'warn');
        const file = (m.querySelector('#ldImg').files || [])[0];
        const go = (i, ok) => (i >= s.length ? Promise.resolve(ok) : Store.act('StockDisposal/Propose', { json: { warehouseId: s[i].warehouseId, ingredientId: s[i].ingredientId, materialLotId: s[i].materialLotId, storageLocationId: s[i].storageLocationId, quantity: q[i], reason: why === 'Khác' ? note : why, note: why === 'Khác' ? null : note || null }, tables: ['ApprovalRequest'] })
          .then(res => { if (!res.ok) return ok; const d = res.data || {};
            if (file && d.id) { const fd = new FormData(); fd.append('File', file); fd.append('Category', 'other'); fd.append('Resource', 'ApprovalRequest'); fd.append('RecordId', d.id); Store.act('DocumentFile/Upload', { json: fd, quiet: true }); }
            return go(i + 1, ok + 1); }));
        go(0, 0).then(n => { if (!n) return; close(); st.at = {}; UI.toast(`Đã gửi ${U.num(n)} đề xuất hủy – chờ COO duyệt.`, 'ok'); done(); });
      } });
  }

  const COUNT_WHY = ['Cân lại phát hiện chênh', 'Hàng đổ vỡ', 'Khác'];
  function countLots(s, done) {
    if (!sameWh(s, 'Kiểm kê từng kho – chọn lô của cùng một kho.')) return;
    UI.modal({ title: 'Kiểm kê đột xuất các lô đã chọn', size: 'lg', sub: esc(s[0].warehouseName || '') + ' · gõ số thực đếm · người lập không tự duyệt',
      body: `<div class="field"><label>Lý do</label><select class="input" id="lcWhy">${COUNT_WHY.map(w => `<option>${esc(w)}</option>`).join('')}</select></div>`
        + qtyRows(s, '<th class="num">Sổ sách</th><th class="num">Thực đếm</th>', (r, i) => `<td class="num">${U.num(r.onHandQuantity, 2)}</td><td class="num"><input class="input" data-q="${i}" inputmode="decimal" value="${+(+r.onHandQuantity).toFixed(3)}" style="width:110px"></td>`),
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="lcGo">Gửi duyệt</button>',
      onMount: (m, close) => m.querySelector('#lcGo').onclick = () => {
        const q = []; for (let i = 0; i < s.length; i++) { const v = num(m.querySelector(`[data-q="${i}"]`).value); if (v == null || v < 0) return UI.toast(`${esc(s[i].lotNumber || '')}: nhập số thực đếm (≥ 0)`, 'warn'); q.push(v); }
        const why = m.querySelector('#lcWhy').value, T = ['StockCount', 'StockCountLine'];
        Store.act('StockCount/Create', { form: { WarehouseId: s[0].warehouseId, CountType: 'ADHOC', CountDate: today(), Note: 'Kiểm kê đột xuất từ Tồn kho – ' + why, ListIngredientId: [...new Set(s.map(r => r.ingredientId))] }, tables: T }).then(r => {
          const id = r.ok && r.data && r.data.stockCount && r.data.stockCount.id; if (!id) return;
          close(); st.at = {};
          Store.query('StockCount/GetDetail', { id }).then(x => {
            const d = x.ok && x.data; if (!d) return done();
            const key = l => `${l.ingredientId}|${l.materialLotId || ''}`, want = {}; s.forEach((r, i) => { want[`${r.ingredientId}|${r.materialLotId || ''}`] = q[i]; });
            const listLine = (d.listLine || []).map(l => { const v = want[key(l)]; const phys = v != null ? v : l.systemQuantity; return { id: l.id, physicalQuantity: phys, varianceReason: Math.abs(phys - l.systemQuantity) > 1e-9 ? why : null }; });
            Store.act('StockCount/RecordCounts', { method: 'PUT', json: { id, listLine }, tables: T }).then(rc => {
              if (!rc.ok) { done(); return APP.scmStockCount.countModal(id); }
              Store.act('StockCount/Submit', { form: { Id: id }, tables: T, quiet: true }).then(sb => {
                const no = d.stockCount && (d.stockCount.countNumber || d.stockCount.CountNumber) || '';
                if (sb.ok) UI.toast(`Đã gửi ${esc(no)} – chờ duyệt cấp 1.`, 'ok');
                else { UI.toast(`Đã ghi số đếm ${esc(no)} – mở phiếu để gửi duyệt / ghi sổ.`, 'ok'); APP.scmStockCount.countModal(id); }
                done();
              });
            });
          });
        });
      } });
  }

  function returnLots(s, done) {
    if (!(s.length && s.every(r => r.supplierId) && new Set(s.map(r => r.supplierId)).size === 1)) return UI.toast('Chỉ lô cùng 1 NCC, chưa nấu', 'warn');
    Store.query('SupplierReturn/GetList', { state: 'open' }).then(x => {
      const reasons = (x.ok && x.data && x.data.listReason) || [];
      UI.modal({ title: 'Trả hàng nhà cung cấp', size: 'lg', sub: `${esc(s[0].supplierName || '')} · ${U.num(s.length)} lô · lập sự cố NCC`,
        body: qtyRows(s, '<th class="num">Số trả</th>', (r, i) => qIn(i, r.onHandQuantity))
          + `<div class="form-grid mt"><div class="field"><label>Lý do <span class="req">*</span></label><select class="input" id="lrWhy"><option value="">– Chọn lý do –</option>${reasons.map(r => `<option value="${esc(r.code)}">${esc(r.label)}</option>`).join('')}</select></div>
            <div class="field"><label>Ghi chú</label><input class="input" id="lrNote" maxlength="1000"></div></div>
            <div class="small muted mt">Lập xong lô chuyển Tạm giữ (không xuất cho sản xuất) – Mua hàng hỏi NCC; NCC đồng ý → Kho ghi "NCC đã nhận" ở Việc khác.</div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="lrGo">Lập phiếu trả</button>',
        onMount: (m, close) => m.querySelector('#lrGo').onclick = () => {
          const q = readQty(m, s, r => r.onHandQuantity); if (!q) return;
          const rs = m.querySelector('#lrWhy').value; if (!rs) return UI.toast('Chọn lý do trả', 'warn');
          const note = m.querySelector('#lrNote').value.trim() || null, nos = [];
          const go = i => (i >= s.length ? Promise.resolve() : Store.act('SupplierReturn/Create', { json: { materialLotId: s[i].materialLotId, warehouseId: s[i].warehouseId, quantity: q[i], reason: rs, note }, tables: ['MaterialLot'] })
            .then(r => { if (!r.ok) return; if (r.data && r.data.number) nos.push(r.data.number); return go(i + 1); }));
          go(0).then(() => { if (!nos.length && !s.length) return; close(); st.at = {}; UI.toast(`Đã lập ${esc(nos.join(', ') || 'phiếu trả')} – chờ NCC nhận lại (Việc khác ở Kho hôm nay).`, 'ok'); done(); });
        } });
    });
  }
})();

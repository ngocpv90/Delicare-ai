/* UI-3 (D-67) – Màn chi tiết nhà cung cấp cả trang: #/…/scm-supplier-360?id=<SupplierId>.
 * Mở khi bấm dòng ở danh sách NCC; mở từ màn khác vẫn là hộp Tổng quan + nút "Mở hồ sơ đầy đủ" (modules/scm.js).
 * Quyền = quyền xem scm-supplier (Store.perm alias). Tab hiện theo quyền xem màn tương ứng, tải khi mở lần đầu. Khung dùng chung: modules/detail360.js. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const ID = 'scm-supplier-360';
  APP.FN[ID] = { ph: 'P4', grp: 'Mua hàng & Kho', fn: 'Nhà cung cấp', id: ID, name: 'Nhà cung cấp', types: ['DT'], table: null, rel: [], st: 'MAPPED', note: '' };
  const { pas, failBox, loading, none, can, initials, dmy, pct, table, bindRows, filterBar, statusOpts, run, demoNote, alertBox, bindGo, meter } = APP.D360;
  const live = () => Store.isLive;
  const today = () => Store.ctx.date;
  const PO_ST = ['Draft', 'PendingApproval', 'Approved', 'Sent', 'PartiallyReceived', 'Received', 'Closed', 'Cancelled'];
  const GR_ST = ['QCPending', 'Accepted', 'PartiallyAccepted', 'Rejected', 'Posted', 'Cancelled'];
  const LOT_ST = ['Available', 'OnHold', 'Expired', 'Consumed'];
  const ISSUE_ST = ['Open', 'InProgress', 'Resolved', 'Closed'];
  const daysLate = v => { if (!v) return 0; const n = Math.round((new Date(today()) - new Date(U.day(v))) / 86400000); return n > 0 ? n : 0; };

  // 4 thẻ chỉ số (D-67 b, chuẩn thẻ D-64 c).
  APP.supplierKpis = d => UI.kpi('PO đang mở', d ? U.num(d.openPoCount || 0) : '–', d ? '· ' + U.moneyShort(d.openPoAmount || 0) : '', 'clipboard', 'blue', can('scm-po') ? 'scm-po' : '')
    + UI.kpi('Giao đúng hạn 90 ngày', d ? pct(d.onTimeRate) : '–', d ? `${U.num(d.receiptCount90d || 0)} lần nhận` : '', 'truck', 'green')
    + UI.kpi('Hàng bị loại 90 ngày', d ? pct(d.rejectRate) : '–', d && d.lastReceiptDate ? 'gần nhất ' + dmy(d.lastReceiptDate) : '', 'alert', d && d.rejectRate > 0 ? 'red' : 'green')
    + UI.kpi('Sự cố đang mở', d ? U.num(d.openIssueCount || 0) : '–', d ? `/ ${U.num(d.issueCount || 0)}${d.overdueIssueCount ? ' · ' + U.num(d.overdueIssueCount) + ' quá hạn' : ''}` : '', 'shield', d && d.overdueIssueCount ? 'red' : 'orange', can('qc-supplier-issue') ? 'qc-supplier-issue' : '');

  APP.register(ID, (el, f, params) => {
    const id = params && params.id ? String(params.id).toLowerCase() : '';   // Guid từ máy chủ là chữ thường – so sánh nhất quán
    if (!id) { el.innerHTML = APP.header(f, '', { noNote: true }) + failBox('Chưa chọn nhà cung cấp – mở từ danh sách nhà cung cấp.'); return; }
    const local = Store.get('Supplier', id);
    // PM-2 (D-183 g): ?tab=price[&eff=exp] (cảnh báo Giá sắp hết hạn) → mở thẳng tab Bảng giá nguyên liệu, lọc hiệu lực.
    if (params.tab === 'waste') { APP._wantTab = 'Hao hụt'; APP._wantTabAt = Date.now(); } // HHN-1
    if (params.tab === 'price') { APP._wantTab = 'Bảng giá nguyên liệu'; APP._wantTabAt = Date.now(); if (APP.supplierPriceEff) APP.supplierPriceEff(params.eff === 'exp' ? 'exp' : 'act'); }
    el.innerHTML = `<div class="page-head net-dup"><div><div class="breadcrumb small"><a href="javascript:void 0" data-back>${I('down')} Danh sách nhà cung cấp</a> / <span data-s360code>${esc(local ? local.Code || '' : '')}</span></div></div></div>
      <!-- UI-2R fix (D-80 d): 1 khung bọc dòng tên + hàng chỉ số gọn (.kpis.compact) --><div class="card d360-top"><div data-s360head>${local ? headHtml({ supplier: local }, true) : loading}</div>
      <div class="kpis compact" data-s360kpi>${APP.supplierKpis(null)}</div></div>
      <div class="tabs c360-tabs" data-s360tabs></div><div data-s360pane></div>`;
    el.querySelector('[data-back]').onclick = () => (APP.D360.goBack ? APP.D360.goBack('scm-supplier') : APP.go('scm-supplier')); // DMTC-3.3: quay về đúng tab / lọc / trang
    const ov = live() ? Store.query('Supplier/GetOverview', { id }) : Promise.resolve({ ok: true, data: demoOverview(id) });
    // UI-2R: màn có thể được vẽ lại trước khi API trả về – chỉ lần vẽ mới nhất dựng tab (tránh 2 bộ tab chồng nhau).
    const tok = el.dataset.d360 = String(Date.now() + Math.random());
    ov.then(x => {
      if (!el.isConnected || el.dataset.d360 !== tok) return;
      if (!x.ok || !x.data) { el.querySelector('[data-s360head]').innerHTML = failBox(x.message); return; }
      const d = x.data;
      el.querySelector('[data-s360head]').innerHTML = headHtml(d, false);
      el.querySelector('[data-s360code]').textContent = (d.supplier && (d.supplier.code || d.supplier.Code)) || '';
      el.querySelector('[data-s360kpi]').innerHTML = APP.supplierKpis(d);
      bindGo(el.querySelector('[data-s360kpi]'));
      bindHead(el, d, id);
      APP.D360.buildTabs(el.querySelector('[data-s360tabs]'), el.querySelector('[data-s360pane]'), TABS, d, id);
    });
  });

  // ---------- Phần đầu (D-67 b) – không có "Tạo PO" (PO chỉ lập từ đề nghị mua) ----------
  const sup = d => (d.supplier ? (d.supplier.Code !== undefined || d.supplier.Name !== undefined ? d.supplier : pas(d.supplier)) : {});
  function headHtml(d, partial) {
    const s = sup(d), p = Store.perm('scm-supplier');
    // Thông tin phụ 1 dòng: mã · MST · người liên hệ · SĐT · email (bỏ ô trống; địa chỉ xem ở tab Tổng quan).
    return APP.D360.headRow({ navKey: 'scm-supplier', avatar: initials(s.Name), avatarCls: 'biz', actions: !partial,
      title: `${esc(s.Name || '')} ${s.SupplierType ? UI.tag(s.SupplierType, 'blue') : ''} ${s.Status ? UI.tag(s.Status === 'Inactive' ? 'Ngừng giao dịch' : s.Status === 'Active' ? 'Đang giao dịch' : s.Status, s.Status === 'Inactive' ? 'gray' : 'green') : ''}`,
      meta: [esc(s.Code || ''), s.TaxCode && esc('MST ' + s.TaxCode), s.ContactName && esc('Liên hệ: ' + [s.ContactName, s.ContactPhone].filter(Boolean).join(' – ')),
        s.Phone && `${I('phone')} ${esc(s.Phone)}`, s.Email && esc(s.Email)],
      buttons: [{ act: 'edit', icon: 'settings', label: 'Sửa', ok: p.edit !== false }, { act: 'quote', icon: 'file', label: 'Nhập báo giá Excel', ok: !!APP.quoteImport && (can('scm-supplier-material', 'edit') || can('scm-supplier-material', 'imp')) }, { act: 'price', icon: 'plus', label: 'Thêm giá', ok: can('scm-supplier-material', 'add'), primary: true }, // PM-2 (D-183 c)
        { act: 'issue', icon: 'alert', label: 'Ghi sự cố', ok: can('qc-supplier-issue', 'add') }],
      more: ['<button data-h="print">In hồ sơ</button>', p.edit !== false && s.Status !== 'Inactive' && '<button data-h="inactive">Ngừng giao dịch</button>'] });
  }
  const priceForm = (id, row) => UI.form('SupplierMaterial', row || null, { title: 'Giá nguyên liệu của NCC', defaults: row ? undefined : { SupplierId: id, IsPreferred: false, Status: 'Active', EffectiveFrom: today() }, onSave: () => { if (APP.priceMatrix) APP.priceMatrix(true); APP.refresh(); } });
  function bindHead(el, d, id) {
    APP.D360.bindMore(el.querySelector('[data-s360head]'), act => {
      const row = Store.get('Supplier', id) || sup(d);
      if (act === 'edit') UI.form('Supplier', row, { title: 'Nhà cung cấp', onSave: () => APP.refresh() });
      else if (act === 'price') priceForm(id);
      else if (act === 'quote') APP.quoteImport({ id, name: row.Name || '' }, () => APP.refresh());
      else if (act === 'issue') UI.form('SupplierIssue', null, { title: 'Ghi sự cố nhà cung cấp', defaults: { SupplierId: id, IssueStatus: 'Open' }, onSave: () => APP.refresh() });
      else if (act === 'print') window.print();
      else if (act === 'inactive') UI.confirm(`Ngừng giao dịch với <b>${esc(row.Name || '')}</b>? NCC ngừng giao dịch không lập đơn mua mới được.`, () => {
        Store.save('Supplier', 'Update', Object.assign({}, row, { Status: 'Inactive' })).then(r => { if (!r.ok) { UI.toast(esc(r.message || 'Không lưu được'), 'err'); return; } UI.toast('Đã ngừng giao dịch nhà cung cấp', 'ok'); APP.refresh(); });
      }, { danger: true, ok: 'Ngừng giao dịch' });
    });
  }

  // ---------- Tab Tổng quan (D-67 d → UI-2R, D-69 e–f): trái 1/3 khối thông tin rút gọn, phải 2/3 khối nghiệp vụ ----------
  const ST_VI = { Active: 'Đang giao dịch', Inactive: 'Ngừng giao dịch' };
  function infoCfg(d, id) {
    const s = sup(d), t = today();
    const join = (...a) => a.filter(Boolean).join(' · ');
    const mats = d.listMaterial || [];
    const current = mats.filter(m => (!m.effectiveFrom || U.day(m.effectiveFrom) <= t) && (!m.effectiveTo || U.day(m.effectiveTo) >= t));
    const ingCount = new Set(mats.map(m => m.ingredientId)).size, prefCount = new Set(current.filter(m => m.isPreferred).map(m => m.ingredientId)).size;
    const at = (dt, by) => join(dt && U.date(dt), by);
    const since = d.firstTradeDate ? U.day(d.firstTradeDate).slice(5, 7) + '/' + U.day(d.firstTradeDate).slice(0, 4) : '';
    return {
      key: 'supplier', title: 'Thông tin nhà cung cấp', canEdit: Store.perm('scm-supplier').edit !== false,
      onEdit: () => UI.form('Supplier', Store.get('Supplier', id) || s, { title: 'Nhà cung cấp', onSave: () => APP.refresh() }),
      core: [
        { icon: 'user', html: s.ContactName ? `<b>${esc(s.ContactName)}</b> <span class="ip-muted">· người liên hệ</span>` : '' },
        { icon: 'phone', html: [UI.tel(s.ContactPhone, 'liên hệ'), s.Phone !== s.ContactPhone ? UI.tel(s.Phone, 'công ty') : ''].filter(Boolean).join(' · ') },
        { icon: 'mail', html: UI.mail(s.Email) },
        { icon: 'pin', html: esc(s.Address) },
        { icon: 'tag', html: s.SupplierType || ingCount ? `${esc(s.SupplierType || 'Chưa phân loại')}${ingCount ? ` <span class="ip-muted">· ${U.num(ingCount)} nguyên liệu${prefCount ? ' · ' + U.num(prefCount) + ' ưu tiên' : ''}</span>` : ''}` : '' },
        { icon: 'truck', html: d.lastReceiptDate ? `Nhận hàng gần nhất ${dmy(d.lastReceiptDate)}${d.lastReceiptNumber ? ` <span class="ip-muted">· ${esc(d.lastReceiptNumber)}</span>` : ''}` : '' },
      ],
      groups: [
        { key: 'legal', title: 'Pháp lý', open: true, summary: s.TaxCode ? 'MST ' + s.TaxCode : '',
          rows: [['Tên đầy đủ', esc(s.Name)], ['Mã số thuế', s.TaxCode ? esc(s.TaxCode) + UI.copyBtn(s.TaxCode) : ''], ['Địa chỉ đăng ký', esc(s.Address)]] },
        { key: 'class', title: 'Phân loại', summary: join(s.SupplierType, ST_VI[s.Status] || s.Status),
          rows: [['Loại NCC', esc(s.SupplierType)], ['Trạng thái', esc(ST_VI[s.Status] || s.Status || '')], ['Bắt đầu giao dịch', esc(since)]] },
        { key: 'note', title: 'Ghi chú', html: esc(s.Note || ''), summary: String(s.Note || '').split('\n')[0].slice(0, 60) },
        { key: 'sys', title: 'Hệ thống', rows: [['Tạo lúc / bởi', esc(at(s.CreatedDate, d.createdByName))], ['Cập nhật gần nhất', esc(at(s.ModifiedDate, d.modifiedByName))]],
          summary: s.ModifiedDate ? 'Cập nhật ' + at(s.ModifiedDate, d.modifiedByName) : s.CreatedDate ? 'Tạo ' + at(s.CreatedDate, d.createdByName) : '' },
      ],
    };
  }
  function overview(box, d, id) {
    const t = today();
    const daysTo = v => Math.round((new Date(U.day(v)) - new Date(t)) / 86400000);
    const current = (d.listMaterial || []).filter(m => (!m.effectiveFrom || U.day(m.effectiveFrom) <= t) && (!m.effectiveTo || U.day(m.effectiveTo) >= t))
      .sort((a, b) => (b.isPreferred - a.isPreferred) || ((a.effectiveTo ? daysTo(a.effectiveTo) : 9999) - (b.effectiveTo ? daysTo(b.effectiveTo) : 9999)) || String(a.ingredientName || '').localeCompare(b.ingredientName || ''));
    const matHtml = current.length ? current.slice(0, 6).map(m => {
      const left = m.effectiveTo ? daysTo(m.effectiveTo) : null;
      const sub = [m.effectiveTo ? `Hiệu lực đến ${dmy(m.effectiveTo)}${left !== null && left <= 15 ? ` · <span class="dc-warn">còn ${left} ngày</span>` : ''}` : 'Không thời hạn',
        m.isLowest && m.supplierCount > 1 ? `thấp nhất trong ${m.supplierCount} NCC` : ''].filter(Boolean).join(' · ');
      return `<div class="dc-it"><div class="top"><b>${esc(m.ingredientName || '')}${m.isPreferred ? ' ' + UI.tag('Ưu tiên', 'green') : ''}</b><span class="ip-muted">${U.money(m.unitPrice || 0)}</span></div><div class="sub">${sub}</div></div>`;
    }).join('') + `<div class="ip-muted mt">${U.num(current.length)} giá đang hiệu lực${can('scm-supplier-material') ? ' · <a href="javascript:void 0" data-tabprice>Xem bảng giá</a>' : ''}</div>` : '<div class="muted small">Chưa có giá đang hiệu lực</div>';
    const pos = (d.listOpenPurchaseOrder || []).map(p => (p.PurchaseOrderNumber !== undefined ? p : pas(p)));
    const cfg = infoCfg(d, id);
    box.innerHTML = `<div class="dc-two">${UI.infoPanel(cfg)}<div class="dc-col">${alertBox(d.listAlert)}
      <div class="dc-pair">
        <div class="card panel"><div class="spread"><h3>Nguyên liệu cung cấp</h3>${can('scm-supplier-material', 'add') ? `<button class="btn xs" data-price>${I('plus')} Thêm giá</button>` : ''}</div>${matHtml}</div>
        <div class="card panel"><div class="spread"><h3>Đánh giá nhà cung cấp</h3><span class="ip-muted">90 ngày</span></div>
          ${meter('Giao đúng hạn', d.onTimeRate, '', 90)}
          ${meter('Đạt QC đầu vào', d.qcPassRate, '', 95)}
          ${meter('Sự cố xử lý đúng hạn', d.issueOnTimePct, '', 90)}
          <div class="ip-muted">${U.num(d.receiptCount90d || 0)} lần nhận hàng · ${U.num(d.issueCount || 0)} sự cố${d.openIssueCount ? ` (${U.num(d.openIssueCount)} đang mở)` : ''}</div></div>
      </div>
      <div class="card panel"><div class="spread"><h3>Giá trị mua 6 tháng</h3><div class="c360-legend" data-legend></div></div><div data-trend>${loading}</div></div>
      <div class="card panel"><div class="spread"><h3>Đơn mua đang mở</h3>${can('scm-purchase') ? `<button class="btn xs" data-go="scm-purchase">Xem ở Mua hàng</button>` : ''}</div><div data-pos></div></div>
    </div></div>`;
    APP.D360.netLayout(box); // NET-1.4
    UI.wireInfoPanel(box, cfg);
    bindGo(box);
    const addPrice = box.querySelector('[data-price]'); if (addPrice) addPrice.onclick = () => priceForm(id);
    const tabPrice = box.querySelector('[data-tabprice]'); if (tabPrice) tabPrice.onclick = () => { const b = [...document.querySelectorAll('[data-s360tabs] .tab')].find(x => /Bảng giá/.test(x.textContent)); if (b) b.click(); else APP.go('scm-supplier-material'); };
    const posBox = box.querySelector('[data-pos]');
    posBox.innerHTML = table(pos, [{ label: 'Số PO', html: p => `<b>${esc(p.PurchaseOrderNumber || p.PONo || '')}</b>` },
      { label: 'Hẹn giao', html: p => dmy(p.ExpectedDeliveryDate || p.ExpectedDate) },
      { label: 'Giá trị', num: true, html: p => U.money(p.TotalAmount || 0) },
      { label: 'Trạng thái', num: true, html: p => { const late = ['Approved', 'Sent', 'PartiallyReceived'].includes(p.Status) ? daysLate(p.ExpectedDeliveryDate || p.ExpectedDate) : 0; return late ? `<span class="badge red">Trễ ${late} ngày</span>` : UI.badge(p.Status, 'PurchaseOrder', 'Status'); } }], true);
    bindRows(posBox, pos, p => APP.openDetail('PurchaseOrder', p.Id));
    // Giá trị mua theo tháng (Supplier/GetTrend) – cột, tháng hiện tại đậm.
    const trendBox = box.querySelector('[data-trend]'), legend = box.querySelector('[data-legend]');
    (live() ? Store.query('Supplier/GetTrend', { id }) : Promise.resolve({ ok: false, message: 'Chế độ DEMO không có số liệu xu hướng' })).then(x => {
      if (!trendBox.isConnected) return;
      if (!x.ok || !x.data) { trendBox.innerHTML = failBox(x.message); return; }
      const ms = x.data.listMonth || [];
      if (!ms.some(m => m.poAmount || m.receivedAmount)) { trendBox.innerHTML = none; return; }
      const mil = v => Math.round((v || 0) / 100000) / 10;   // triệu đồng, 1 chữ số thập phân
      const S = [{ name: 'PO đặt (triệu đ)', values: ms.map(m => mil(m.poAmount)), color: '#4C83B6' }, { name: 'Đã nhận – ghi sổ (triệu đ)', values: ms.map(m => mil(m.receivedAmount)), color: '#91AF42' }];
      const labels = ms.map(m => { const v = U.day(m.month); return 'T' + (+v.slice(5, 7)); });
      const cur = ms[ms.length - 1];
      legend.innerHTML = S.map(v => `<span><i style="background:${v.color}"></i>${v.name}</span>`).join('');
      trendBox.innerHTML = `${UI.bars(labels, S, { h: 220, title: 'Giá trị mua 6 tháng', unit: '₫', labelHead: 'Tháng' })}<div class="ip-muted">${esc(labels[0] + ' → ' + labels[labels.length - 1])} · theo phiếu nhập đã ghi sổ · tháng này <b>${U.money(cur ? cur.receivedAmount || 0 : 0)}</b></div>`;
    });
  }

  // Chế độ DEMO: dựng hồ sơ từ Store.
  function demoOverview(id) {
    const s = Store.get('Supplier', id) || {};
    const lc = o => { const r = {}; Object.entries(o || {}).forEach(([k, v]) => { r[k.charAt(0).toLowerCase() + k.slice(1)] = v; }); return r; };
    const mats = Store.by('SupplierMaterial', 'SupplierId', id).map(m => Object.assign(lc(m), { ingredientName: Store.label('Ingredient', m.IngredientId) }));
    const pos = Store.by('PurchaseOrder', 'SupplierId', id).filter(p => !['Received', 'Closed', 'Cancelled'].includes(p.Status));
    const iss = Store.by('SupplierIssue', 'SupplierId', id);
    return { supplier: s, listMaterial: mats, listOpenPurchaseOrder: pos, openPoCount: pos.length, openPoAmount: U.sum(pos, 'TotalAmount'), issueCount: iss.length,
      openIssueCount: iss.filter(x => ['Open', 'InProgress'].includes(x.IssueStatus)).length, listAlert: [] };
  }

  // ---------- Các tab còn lại (D-67 e) ----------
  // PM-2 (D-183 c): tab Bảng giá nguyên liệu nhận chức năng của màn Bảng giá NCC đã bỏ – Hiệu lực (đang / sắp hết hạn / tăng giá / tất cả), quy về ĐVT kho,
  // thấp nhất NCC khác, so giá trước, chọn dòng → Gia hạn, Mẫu báo giá. Nguồn: SupplierMaterial/GetMatrix (giá hôm nay); "Tất cả" = GetAll của NCC (cả giá cũ).
  const pst = { eff: 'act', q: '', sel: new Set(), sup: '' };
  APP.supplierPriceEff = v => { pst.eff = v || 'act'; };
  function priceTab(box, d, id) {
    if (!live()) { box.innerHTML = demoNote; return; }
    if (pst.sup !== id) { pst.sup = id; pst.sel.clear(); pst.q = ''; }
    const canEdit = can('scm-supplier-material', 'edit'), soon = U.addDays(today(), 7), upPct = (APP.rules && APP.rules.approvalFlagPricePct) || 10;
    const EFF = [['act', 'Đang hiệu lực'], ['exp', 'Sắp hết hạn (7 ngày)'], ['up', 'Tăng ≥ ' + upPct + '% so giá trước'], ['all', 'Tất cả (cả giá cũ)']];
    const done = () => APP.refresh();
    box.innerHTML = `<div class="row-flex mb" style="flex-wrap:wrap;gap:8px" data-ptool><input class="input" data-pq placeholder="Tìm nguyên liệu…" value="${esc(pst.q)}" style="max-width:240px" aria-label="Tìm nguyên liệu">
      <select class="select" data-peff style="max-width:240px" aria-label="Hiệu lực">${EFF.map(([k, l]) => `<option value="${k}" ${pst.eff === k ? 'selected' : ''}>${esc(l)}</option>`).join('')}</select>
      ${canEdit && APP.quoteTemplate ? `<button class="btn sm" data-ptpl>${I('down')} Mẫu báo giá</button>` : ''}<span class="grow"></span><span class="small muted" data-pcount></span></div>
      <div class="row-flex mb hide" data-psel style="flex-wrap:wrap;gap:8px"><span class="small" data-pseln></span><button class="btn sm primary" data-pext>Gia hạn</button><button class="btn sm" data-pclr>Bỏ chọn</button></div><div data-pbody>${loading}</div>`;
    const body = box.querySelector('[data-pbody]');
    const tp = box.querySelector('[data-ptpl]'); if (tp) tp.onclick = () => APP.quoteTemplate(id);
    let rows = [];
    const selBar = () => { const n = [...pst.sel].filter(k => rows.some(r => r.id === k)).length, bar = box.querySelector('[data-psel]'); bar.classList.toggle('hide', !n || !canEdit); box.querySelector('[data-pseln]').innerHTML = `Đã chọn <b>${U.num(n)}</b> dòng giá`; box.querySelector('[data-pext]').textContent = 'Gia hạn ' + U.num(n); };
    const draw = () => {
      const q = pst.q.toLowerCase(), list = rows.filter(r => !q || String(r.name || '').toLowerCase().includes(q) || String(r.code || '').toLowerCase().includes(q));
      box.querySelector('[data-pcount]').textContent = U.num(list.length) + ' dòng giá';
      const chg = r => (r.chg == null ? '<span class="muted">mới</span>' : r.chg > 0 ? UI.tag('+' + U.num(r.chg, 1) + '%', r.chg >= upPct ? 'red' : 'orange') : r.chg < 0 ? UI.tag(U.num(r.chg, 1) + '%', 'green') : '<span class="muted">giữ giá</span>');
      body.innerHTML = table(list, [
        ...(canEdit ? [{ label: '', html: r => `<input type="checkbox" data-psel1="${esc(r.id)}" ${pst.sel.has(r.id) ? 'checked' : ''} aria-label="Chọn dòng giá">` }] : []),
        { label: 'Nguyên liệu', html: r => `<b>${esc(r.name || '')}</b>${r.pref ? ' ' + UI.tag('Ưu tiên', 'green') : ''}${r.old ? ' ' + UI.tag('Hết hiệu lực', 'gray') : ''}` },
        { label: 'Đơn giá NCC', num: true, html: r => `${U.money(r.price || 0)}<span class="sub">/ ${esc(r.unit || '')}</span>` },
        { label: 'Quy về ĐVT kho', num: true, html: r => (r.noConv ? UI.tag('Chưa quy đổi', 'red') : r.perBase == null ? '<span class="muted">–</span>' : `${U.money(r.perBase)}<span class="sub">/ ${esc(r.base || '')}</span>`) },
        { label: 'Thấp nhất NCC khác', num: true, html: r => (r.other ? `<span class="${r.perBase != null && r.other.p < r.perBase ? 'bad' : ''}" title="${esc(r.other.n)}">${U.money(r.other.p)}</span><span class="sub">${esc(r.other.n)}</span>` : '<span class="muted">–</span>') },
        { label: 'So giá trước', html: chg },
        { label: 'Hiệu lực', html: r => `${dmy(r.from) || '…'} – ${r.to ? dmy(r.to) : 'không hạn'}${!r.old && r.to && U.day(r.to) <= soon ? ' ' + UI.tag('sắp hết hạn', 'orange') : ''}` },
        { label: 'Đặt tối thiểu', num: true, html: r => (r.min ? U.num(r.min) : '') }, { label: 'Giao sau (ngày)', num: true, html: r => (r.lead ?? '') },
        { label: '', html: r => (canEdit ? `${r.pref || r.old ? '' : `<button class="btn xs" data-pref="${esc(r.id)}">Ưu tiên</button> `}<button class="btn xs" data-ep="${esc(r.id)}">Sửa</button>` : '') }], true);
      body.querySelectorAll('[data-ep]').forEach(b => b.onclick = () => APP.priceOpen(b.dataset.ep, done));
      body.querySelectorAll('[data-pref]').forEach(b => b.onclick = () => APP.pricePref(b.dataset.pref, done));
      body.querySelectorAll('[data-psel1]').forEach(c => c.onchange = () => { if (c.checked) pst.sel.add(c.dataset.psel1); else pst.sel.delete(c.dataset.psel1); selBar(); });
      bindRows(body, list, r => (canEdit ? APP.priceOpen(r.id, done) : APP.openDetail('SupplierMaterial', r.id)));
      selBar();
    };
    let tq; box.querySelector('[data-pq]').oninput = e => { clearTimeout(tq); tq = setTimeout(() => { pst.q = e.target.value.trim(); draw(); }, 200); };
    box.querySelector('[data-peff]').onchange = e => { pst.eff = e.target.value; pst.sel.clear(); priceTab(box, d, id); };
    box.querySelector('[data-pclr]').onclick = () => { pst.sel.clear(); draw(); };
    box.querySelector('[data-pext]').onclick = () => { const ids = [...pst.sel].filter(k => rows.some(r => r.id === k)); if (ids.length) APP.priceExtend(ids, () => { pst.sel.clear(); done(); }); };
    const same = x => String(x || '').toLowerCase() === id;
    const load = pst.eff === 'all'
      ? Store.query('SupplierMaterial/GetAll', { SupplierId: id, Page: 1, PageSize: 1000 }).then(x => { if (!x.ok) throw new Error(x.message || 'Không tải được bảng giá'); const t = today();
        return (x.list || []).map(r => ({ id: r.id, name: r.ingredientName, code: r.ingredientCode, price: r.unitPrice, unit: (r.purchaseUomId && Store.label('UnitMeasure', r.purchaseUomId)) || '', perBase: null, pref: r.isPreferred, chg: null, from: r.effectiveFrom, to: r.effectiveTo, min: r.minimumOrderQuantity, lead: r.leadTimeDays,
          old: (r.status && r.status !== 'Active') || (r.effectiveTo && U.day(r.effectiveTo) < t) || (r.effectiveFrom && U.day(r.effectiveFrom) > t) })).sort((a, b) => String(a.name || '').localeCompare(b.name || '') || String(b.from || '').localeCompare(a.from || '')); })
      : APP.priceMatrix().then(m => { if (!m) throw new Error('Không tải được bảng giá'); const sn = {}; m.listSupplier.forEach(s => { sn[String(s.supplierId).toLowerCase()] = s.supplierName; });
        const out = []; m.listRow.forEach(r => { const c = r.listCell.find(x => same(x.supplierId)); if (!c) return;
          const o = r.listCell.filter(x => !same(x.supplierId) && x.pricePerBase != null).sort((x, y) => x.pricePerBase - y.pricePerBase)[0];
          out.push({ id: c.priceId, name: r.ingredientName, code: r.ingredientCode, price: c.unitPrice, unit: c.unitName, perBase: c.pricePerBase, base: r.baseUnitName, noConv: c.noConversion, pref: c.isPreferred, chg: c.changePct, from: c.effectiveFrom, to: c.effectiveTo, min: c.minimumOrderQty, lead: c.leadTimeDays,
            other: o ? { p: o.pricePerBase, n: sn[String(o.supplierId).toLowerCase()] || '' } : null }); });
        return out.filter(r => pst.eff === 'act' || (pst.eff === 'exp' && r.to && U.day(r.to) <= soon) || (pst.eff === 'up' && r.chg != null && r.chg >= upPct)).sort((a, b) => String(a.name || '').localeCompare(b.name || '')); });
    return load.then(r => { if (!body.isConnected) return; rows = r; draw(); }, e => { if (body.isConnected) body.innerHTML = failBox(e && e.message); });
  }
  function poTab(box, d, id) {
    if (!live()) { box.innerHTML = demoNote; return; }
    filterBar(box, { from: U.addDays(today(), -90), to: today(), statuses: statusOpts('PurchaseOrder', 'Status', PO_ST) }, (st, body) => {
      body.innerHTML = loading;
      run(body, Store.query('PurchaseOrder/GetAll', { SupplierId: id, FromOrderDate: st.from, ToOrderDate: st.to, Status: st.status, Page: 1, PageSize: 200, SortField: 'orderDate', SortOrder: 'descend' }), x => {
        const rows = x.list || [];
        body.innerHTML = `<div class="small muted mb">${U.num(x.res && x.res.totalRecords || rows.length)} đơn mua · ${U.money(U.sum(rows, 'totalAmount'))}</div>` + table(rows, [
          { label: 'Số PO', html: r => `<b>${esc(r.purchaseOrderNumber || '')}</b>` }, { label: 'Ngày đặt', html: r => dmy(r.orderDate) },
          { label: 'Hẹn giao', html: r => { const late = ['Approved', 'Sent', 'PartiallyReceived'].includes(r.status) ? daysLate(r.expectedDeliveryDate) : 0; return `${dmy(r.expectedDeliveryDate)}${late ? ` <span class="bad">trễ ${late} ngày</span>` : ''}`; } },
          { label: 'Đề nghị mua', html: r => esc(r.purchaseRequestName || '') }, { label: 'Giá trị', num: true, html: r => U.money(r.totalAmount || 0) }, { label: 'Trạng thái', html: r => UI.badge(r.status, 'PurchaseOrder', 'Status') }], true);
        bindRows(body, rows, r => APP.openDetail('PurchaseOrder', r.id));
      });
    });
  }
  function receiptTab(box, d, id) {
    if (!live()) { box.innerHTML = demoNote; return; }
    filterBar(box, { from: U.addDays(today(), -90), to: today(), statuses: statusOpts('GoodsReceipt', 'Status', GR_ST) }, (st, body) => {
      body.innerHTML = loading;
      run(body, Store.query('GoodsReceipt/GetAll', { SupplierId: id, FromReceiptDate: st.from, ToReceiptDate: st.to, Status: st.status, Page: 1, PageSize: 200, SortField: 'receiptDate', SortOrder: 'descend' }), x => {
        const rows = x.list || [];
        body.innerHTML = table(rows, [{ label: 'Phiếu nhập', html: r => `<b>${esc(r.receiptNumber || '')}</b>` }, { label: 'Ngày nhận', html: r => dmy(r.receiptDate) },
          { label: 'Đơn mua', html: r => esc(r.purchaseOrderName || '') }, { label: 'Kho', html: r => esc(r.warehouseName || '') }, { label: 'Kết quả QC / trạng thái', html: r => UI.badge(r.status, 'GoodsReceipt', 'Status') }], true);
        bindRows(body, rows, r => APP.openDetail('GoodsReceipt', r.id));
      });
    });
  }
  function lotTab(box, d, id) {
    if (!live()) { box.innerHTML = demoNote; return; }
    filterBar(box, { dates: false, statuses: statusOpts('MaterialLot', 'Status', LOT_ST) }, (st, body) => {
      body.innerHTML = loading;
      run(body, Store.query('MaterialLot/GetAll', { SupplierId: id, Status: st.status, Page: 1, PageSize: 200, SortField: 'receivedDate', SortOrder: 'descend' }), x => {
        const rows = x.list || [];
        const soon = r => r.expiryDate && r.status === 'Available' && U.day(r.expiryDate) <= U.addDays(today(), 2);
        body.innerHTML = table(rows, [{ label: 'Số lô', html: r => `<b>${esc(r.lotNumber || '')}</b>` }, { label: 'Nguyên liệu', html: r => esc(r.ingredientName || '') },
          { label: 'Ngày nhận', html: r => dmy(r.receivedDate) }, { label: 'Hạn dùng', html: r => `${dmy(r.expiryDate)}${soon(r) ? ' <span class="bad">cận date</span>' : ''}` },
          { label: 'QC', html: r => { const q = r.qualityStatus || r.qcStatus || ''; return esc(({ DAT: 'Đạt', PASS: 'Đạt', KHONG_DAT: 'Không đạt', REJECT: 'Từ chối', HOLD: 'Tạm giữ' })[q] || q); } }, { label: 'Trạng thái', html: r => UI.badge(r.status, 'MaterialLot', 'Status') }], true);
        bindRows(body, rows, r => APP.openDetail('MaterialLot', r.id));
      });
    });
  }
  function issueTab(box, d, id) {
    if (!live()) { box.innerHTML = demoNote; return; }
    const canEdit = can('qc-supplier-issue', 'edit');
    const BTN = { InProgress: 'Nhận xử lý', Resolved: 'Đã xử lý', Closed: 'Đóng' };
    filterBar(box, { dates: false, statuses: statusOpts('SupplierIssue', 'IssueStatus', ISSUE_ST) }, (st, body) => {
      body.innerHTML = loading;
      run(body, Store.query('SupplierIssue/GetList', { SupplierId: id, Status: st.status, Page: 1, PageSize: 200 }), x => {
        const rows = (x.data && x.data.listItem) || [];
        body.innerHTML = table(rows, [{ label: 'Ghi nhận', html: r => esc(U.dt((r.issue || {}).reportedAt)) }, { label: 'Loại', html: r => esc((r.issue || {}).issueType || '') },
          { label: 'Mức độ', html: r => esc(r.severityName || (r.issue || {}).severity || '') }, { label: 'Nội dung', html: r => esc(String((r.issue || {}).description || '').slice(0, 90)) },
          { label: 'Chứng từ', html: r => esc([r.purchaseOrderNumber, r.goodsReceiptNumber].filter(Boolean).join(' · ')) },
          { label: 'Hạn xử lý', html: r => `${esc(U.dt((r.issue || {}).dueAt))}${r.isOverdue ? ' <span class="bad">quá hạn</span>' : ''}` }, { label: 'Phụ trách', html: r => esc(r.ownerName || '') },
          { label: 'Trạng thái', html: r => UI.tag(r.statusName || (r.issue || {}).issueStatus || '', r.isOverdue ? 'red' : 'orange') },
          { label: '', html: r => (canEdit && APP.supplierIssueTransit ? (r.allowedTransitions || []).map(to => `<button class="btn xs ${to === 'Resolved' ? 'orange' : ''}" data-to="${esc(to)}" data-iid="${esc((r.issue || {}).id)}">${to === 'InProgress' && (r.issue || {}).issueStatus === 'Resolved' ? 'Mở lại' : BTN[to] || esc(to)}</button>`).join(' ') : '') }], true);
        const byId = {}; rows.forEach(r => { if (r.issue) byId[r.issue.id] = r; });
        body.querySelectorAll('[data-to]').forEach(b => b.onclick = () => APP.supplierIssueTransit(pas(byId[b.dataset.iid].issue), b.dataset.to));
        bindRows(body, rows, r => APP.openDetail('SupplierIssue', (r.issue || {}).id));
      });
    });
  }

  const TABS = [
    { label: 'Tổng quan', render: overview },
    { label: 'Bảng giá nguyên liệu', screen: 'scm-supplier-material', render: priceTab },
    { label: 'Đơn mua', screen: 'scm-po', render: poTab },
    { label: 'Nhận hàng và QC', screen: 'scm-gr', render: receiptTab },
    { label: 'Lô nguyên liệu', screen: 'scm-lot', render: lotTab },
    { label: 'Sự cố', screen: 'qc-supplier-issue', render: issueTab },
    { label: 'Hao hụt', screen: 'dash-waste', render: (box, d, id) => APP.supplierWasteTab ? APP.supplierWasteTab(box, d, id) : (box.innerHTML = '<div class="muted small">Tính năng chưa được nâng cấp. Vui lòng liên hệ quản trị viên.</div>') }, // HHN-1 (D-203 k)
    { label: 'Tri thức', render: (box, d, id) => APP.D360.knowledgeTab('supplier')(box, d, id) }, // AI-17 (D-133)
    { label: 'Tài liệu', render: (box, d, id) => APP.D360.documentsTab('Supplier', Store.perm('scm-supplier').edit !== false)(box, d, id) },
    { label: 'Lịch sử', render: APP.D360.historyTab('Supplier') },
  ];
})();

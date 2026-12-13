/* UI-6.33 (D-114):
 * A. "Sự cố nhà cung cấp" (qc-supplier-issue): chip trạng thái có số đếm (mặc định chưa đóng), quá hạn lên đầu, cột mô tả ngắn, nút bước tiếp trên dòng
 *    (Nhận xử lý / Đã xử lý – chọn hướng xử lý / Đóng / Mở lại), lọc NCC · Loại · Mức độ · kỳ, ngăn chi tiết (mô tả, chứng từ, lịch sử), 4 chỉ số;
 *    form lập tay gọn (NCC, Loại trong danh mục, Mức độ 3 nút, Mô tả, chứng từ của NCC) – không ô trạng thái / cách xử lý / ngày.
 * B. "Bộ kiểm tra ATTP": form bộ gọn (mã tự sinh từ tên, khu vực / tần suất chọn danh mục, phiên bản tự sinh), nhãn "Bộ hệ thống", nút "Tạo phiên bản mới"
 *    – dùng trong tab "Bộ kiểm tra" của màn Kiểm tra theo ca / mẻ (qc-shift.js gọi APP.qcChecklistSets).
 * Chế độ DEMO giữ màn cũ. Tải SAU qc.js, qc-shift.js. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const st = { supplier: '' };  // NCC đặt sẵn (?supplier=) – form Lập sự cố chọn sẵn NCC này
  const STATUS = [['Open', 'Mới', 'blue'], ['InProgress', 'Đang xử lý', 'orange'], ['Resolved', 'Đã xử lý', 'green'], ['Closed', 'Đóng', '']];
  const SEV = [['High', 'Cao', 'red'], ['Medium', 'Trung bình', 'orange'], ['Low', 'Thấp', '']];
  const ref = n => (Store.refList ? Store.refList(n) : []) || [];
  const refName = (n, c) => (ref(n).find(x => x.code === c) || {}).name || c || '';
  const sevTag = s => { const x = SEV.find(v => v[0] === s); return x ? UI.tag(x[1], x[2]) : esc(s || ''); };
  const stTag = s => { const x = STATUS.find(v => v[0] === s); return x ? UI.tag(x[1], x[2]) : esc(s || ''); };
  const TABLES = ['SupplierIssue'];
  // DMTC-4.10: bỏ thẻ dữ liệu máy cuối mô tả (vd [TRA_NCC:{json}] của phiếu trả NCC – ACC-5) khi hiển thị; phiếu mới không còn thẻ (GAP-COL-1 P2 – dữ liệu ở cột), giữ để hiển thị sạch dữ liệu cũ.
  const descOf = s => String((s && s.description) || '').replace(/\s*\[[A-Z_]+:\{[\s\S]*\}\]\s*$/, '');

  // ================= A. Sự cố nhà cung cấp =================
  const base = APP.SCREENS['qc-supplier-issue'];
  APP.register('qc-supplier-issue', (el, f, p) => {
    if (!Store.isLive) return base(el, f, p);
    st.supplier = (p && p.supplier) || '';
    const perm = Store.perm('qc-supplier-issue');
    // DMTC-4.10 (D-174 h): khuôn danh sách gọn (list2) – 4 thẻ + chip → tab Tất cả · Mới · Đang xử lý · Quá hạn; lọc Trạng thái · NCC · Loại · Mức độ · Thời gian báo;
    // tải 1 lần (giữ thứ tự máy chủ: quá hạn lên đầu), lọc / tìm tại trình duyệt. Giữ nút bước (hướng xử lý D-114), ngăn chi tiết, Lập sự cố; không có xóa.
    el.innerHTML = APP.header(f, perm.add !== false ? `<button class="btn primary" id="siNew">${I('plus')} Lập sự cố</button>` : '')
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="siBody"><div class="small muted">Đang tải…</div></div></div>';
    const view = { rows: [], tbl: null }, re = () => draw(el, view);
    const nb = el.querySelector('#siNew'); if (nb) nb.onclick = () => issueForm(null, re);
    Promise.all([Store.ensure('Supplier'), Store.loadRefLists ? Store.loadRefLists() : Promise.resolve()]).then(re, re);
  });
  const DONE = ['Resolved', 'Closed'], ST_VI = v => (STATUS.find(x => x[0] === v) || [])[1] || v, SEV_VI = v => (SEV.find(x => x[0] === v) || [])[1] || v;
  let drawSeq = 0;
  function draw(el, view) {
    const body = el.querySelector('#siBody'); if (!body) return;
    const seq = ++drawSeq, re = () => draw(el, view), perm = Store.perm('qc-supplier-issue'), t = U.day(Store.ctx.date || new Date());
    Store.query('SupplierIssue/GetList', { Page: 1, PageSize: 500 }).then(x => {
      if (!body.isConnected || seq !== drawSeq) return;
      if (!x.ok) { body.innerHTML = `<div class="muted">${esc(x.message || 'Không tải được sự cố')}</div>`; return; }
      view.rows = ((x.data || {}).listItem || []).map(i => Object.assign({ Id: (i.issue || {}).id }, i));
      if (view.tbl) { view.tbl.render(); return; }
      const S = r => r.issue || {}, byId = id => view.rows.find(r => String(r.Id) === String(id));
      const d30 = U.addDays(t, -29), d90 = U.addDays(t, -89), PD = { d30: '30 ngày qua', d90: '31 – 90 ngày', old: 'Trước 90 ngày' };
      const supName = {}; view.rows.forEach(r => { if (S(r).supplierId) supName[S(r).supplierId] = r.supplierName || ''; });
      const docs = r => `${r.goodsReceiptNumber ? `<a href="${APP.href('scm-gr-detail?id=' + S(r).goodsReceiptId)}">${esc(r.goodsReceiptNumber)}</a>` : ''}${r.purchaseOrderNumber ? `${r.goodsReceiptNumber ? '<br>' : ''}<a href="${APP.href('scm-po-detail?id=' + S(r).purchaseOrderId)}">${esc(r.purchaseOrderNumber)}</a>` : ''}`;
      const btnLabel = (r, to) => (to === 'InProgress' && S(r).issueStatus === 'Resolved' ? 'Mở lại' : to === 'InProgress' ? 'Nhận xử lý' : to === 'Resolved' ? 'Đã xử lý' : 'Đóng');
      view.tbl = UI.table(body, {
        rows: () => view.rows, navKey: 'qc-supplier-issue',
        list2: { item: 'sự cố', unit: 'sự cố', placeholder: 'Tìm mô tả, nhà cung cấp, số phiếu…', tabsEl: el.querySelector('[data-dltabs]'),
          tabs: [{ k: 'all', label: 'Tất cả', pred: () => true }, { k: 'new', label: ST_VI('Open'), pred: r => S(r).issueStatus === 'Open' }, { k: 'doing', label: ST_VI('InProgress'), pred: r => S(r).issueStatus === 'InProgress' },
            { k: 'late', label: 'Quá hạn', warn: true, pred: r => !!r.isOverdue && !DONE.includes(S(r).issueStatus) }],
          filters: [{ k: 'st', label: 'Trạng thái', get: r => S(r).issueStatus, order: STATUS.map(x => x[0]), fmt: ST_VI },
            { k: 'sup', label: 'Nhà cung cấp', get: r => S(r).supplierId || '__none', fmt: v => (v === '__none' ? 'Khác' : supName[v] || 'Khác') },
            { k: 'type', label: 'Loại', get: r => r.issueTypeName || S(r).issueType || 'Khác' },
            { k: 'sev', label: 'Mức độ', get: r => S(r).severity, order: SEV.map(x => x[0]), fmt: SEV_VI },
            { k: 'pd', label: 'Thời gian báo', get: r => { const v = String(S(r).reportedAt || ''); return v >= d30 ? 'd30' : v >= d90 ? 'd90' : 'old'; }, order: ['d30', 'd90', 'old'], fmt: v => PD[v] }],
          searchText: r => [r.supplierName, S(r).description, r.issueTypeName, r.goodsReceiptNumber, r.purchaseOrderNumber, r.ownerName, r.resolutionTypeName].join(' ') },
        cols: [{ k: 'sup', label: 'Nhà cung cấp', text: r => r.supplierName || '', sortv: r => r.supplierName || '', render: r => `<b>${esc(r.supplierName || '')}</b>` },
          { k: 'desc', label: 'Mô tả', text: r => descOf(S(r)), sortv: r => descOf(S(r)), render: r => `<div class="dl-one" style="max-width:200px" title="${esc(descOf(S(r)))}">${esc(descOf(S(r)))}</div>` },
          { k: 'type', label: 'Loại', text: r => r.issueTypeName || '', sortv: r => r.issueTypeName || '', render: r => esc(r.issueTypeName || S(r).issueType || '') },
          { k: 'sev', label: 'Mức độ', text: r => SEV_VI(S(r).severity), sortv: r => SEV.findIndex(x => x[0] === S(r).severity), render: r => sevTag(S(r).severity) },
          { k: 'doc', label: 'Phiếu nhập / đơn mua', text: r => [r.goodsReceiptNumber, r.purchaseOrderNumber].join(' '), sortv: r => r.goodsReceiptNumber || r.purchaseOrderNumber || 'zz', render: r => `<span class="small">${docs(r) || '<span class="muted">–</span>'}</span>` },
          { k: 'due', label: 'Hạn xử lý', text: () => '', sortv: r => S(r).dueAt || 'zz', render: r => U.date(S(r).dueAt) + (r.isOverdue ? ' ' + UI.tag('Quá hạn', 'red') : '') },
          { k: 'owner', label: 'Phụ trách', text: r => r.ownerName || '', sortv: r => r.ownerName || 'zz', render: r => `<span class="small">${esc(r.ownerName || '')}</span>` },
          { k: 'status', label: 'Trạng thái', text: r => ST_VI(S(r).issueStatus) + ' ' + (r.resolutionTypeName || ''), sortv: r => STATUS.findIndex(x => x[0] === S(r).issueStatus),
            render: r => stTag(S(r).issueStatus) + (r.resolutionTypeName ? `<br><span class="small muted">${esc(r.resolutionTypeName)}</span>` : '') }],
        actions: perm.edit !== false ? r => (r.allowedTransitions || []).map(to => `<button class="btn xs ${to === 'Resolved' ? 'orange' : ''}" data-to="${to}" data-id="${esc(r.Id)}">${btnLabel(r, to)}</button>`).join(' ') : null,
        onRow: id => { const r = byId(id); if (r) drawer(r, re); },
        after: tb => tb.querySelectorAll('[data-to]').forEach(b => b.onclick = e => { e.stopPropagation(); transit(byId(b.dataset.id), b.dataset.to, re); }),
      });
      if (st.supplier) view.tbl.setMulti('sup', [st.supplier]);
    });
  }
  function transit(i, to, done) {
    const s = i.issue || {}, reopen = to === 'InProgress' && s.issueStatus === 'Resolved';
    if (to !== 'Resolved' && !reopen) {
      return UI.confirm(to === 'InProgress' ? `Nhận xử lý sự cố của <b>${esc(i.supplierName || '')}</b>? Bạn là người phụ trách.` : `Đóng sự cố của <b>${esc(i.supplierName || '')}</b>?`,
        () => Store.act('SupplierIssue/Transition', { form: { Id: s.id, To: to }, tables: TABLES }).then(r => { if (r.ok) { UI.toast(to === 'Closed' ? 'Đã đóng sự cố' : 'Đã nhận xử lý', 'ok'); done(); } }), { ok: to === 'Closed' ? 'Đóng' : 'Nhận xử lý' });
    }
    UI.modal({
      title: reopen ? 'Mở lại sự cố' : 'Đã xử lý sự cố', sub: esc(i.supplierName || '') + ' · ' + esc(i.issueTypeName || ''), size: 'md',
      body: `${reopen ? '' : `<div class="field"><label>Hướng xử lý <span class="req">*</span></label><div class="row-flex" style="flex-wrap:wrap;gap:6px">${ref('SupplierIssueResolutionType').map(r => `<button type="button" class="chip" data-rt="${esc(r.code)}">${esc(r.name)}</button>`).join('')}</div></div>`}
        <div class="field mt"><label>${reopen ? 'Lý do mở lại' : 'Ghi chú xử lý'} <span class="req">*</span></label><textarea class="input" rows="3" id="trN"></textarea></div>`,
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="trGo">${reopen ? 'Mở lại' : 'Đã xử lý'}</button>`,
      onMount: (m, close) => {
        let rt = '';
        m.querySelectorAll('[data-rt]').forEach(b => b.onclick = () => { rt = b.dataset.rt; m.querySelectorAll('[data-rt]').forEach(x => x.classList.toggle('active', x === b)); });
        m.querySelector('#trGo').onclick = () => {
          const note = m.querySelector('#trN').value.trim();
          if (!reopen && !rt) return UI.toast('Chọn hướng xử lý', 'err');
          if (note.length < 3) return UI.toast('Ghi chú bắt buộc', 'err');
          Store.act('SupplierIssue/Transition', { form: { Id: s.id, To: to, ResolutionType: rt || null, Resolution: note }, tables: TABLES }).then(r => { if (r.ok) { UI.toast(reopen ? 'Đã mở lại sự cố' : 'Đã ghi xử lý', 'ok'); close(); done(); } });
        };
      }
    });
  }
  function drawer(i, done) {
    const s = i.issue || {};
    UI.drawer({
      title: esc(i.supplierName || ''), badge: stTag(s.issueStatus), width: 560,
      tabs: [
        { label: 'Chi tiết', html: `<div style="display:grid;grid-template-columns:140px 1fr;gap:6px 12px">${[['Loại', esc(i.issueTypeName || '')], ['Mức độ', sevTag(s.severity)], ['Báo lúc', U.dt ? U.dt(s.reportedAt) : U.date(s.reportedAt)], ['Hạn xử lý', U.date(s.dueAt) + (i.isOverdue ? ' ' + UI.tag('Quá hạn', 'red') : '')],
          ['Phụ trách', esc(i.ownerName || '–')], ['Phiếu nhập', i.goodsReceiptNumber ? `<a href="${APP.href('scm-gr-detail?id=' + s.goodsReceiptId)}">${esc(i.goodsReceiptNumber)}</a>` : '–'], ['Đơn mua', i.purchaseOrderNumber ? `<a href="${APP.href('scm-po-detail?id=' + s.purchaseOrderId)}">${esc(i.purchaseOrderNumber)}</a>` : '–'],
          ['Mô tả', esc(descOf(s))], ['Hướng xử lý', esc(i.resolutionTypeName || '–')], ['Ghi chú xử lý', esc(i.resolutionNote || s.resolution || '–')], ['Đóng lúc', s.closedAt ? U.date(s.closedAt) : '–']]
          .map(([k, v]) => `<div class="muted small">${k}</div><div>${v}</div>`).join('')}</div>` },
        { label: 'Lịch sử', html: pane => { UI.history('SupplierIssue', s.id, pane); return '<div class="small muted">Đang tải…</div>'; } },
      ],
      foot: ['Open', 'InProgress'].includes(s.issueStatus) && Store.perm('qc-supplier-issue').edit !== false ? '<button class="btn" data-ed>Sửa</button>' : '',
      onMount: (d, close) => { const b = d.parentNode.querySelector('[data-ed]'); if (b) b.onclick = () => { close(); issueForm(i, done); }; }
    });
  }
  // Form lập / sửa: NCC, Loại (danh mục), Mức độ, Mô tả, chứng từ của NCC; trạng thái / xử lý / ngày do máy chủ.
  // QA-1.2b (QA-E14-4): mở từ trang lô / phiếu nhập – điền sẵn NCC + chứng từ + mô tả (preset { supplierId, goodsReceiptId, purchaseOrderId, description }).
  APP.qcIssueNew = (preset, done) => Promise.all([Store.ensure('Supplier'), Store.loadRefLists ? Store.loadRefLists() : Promise.resolve()])
    .then(() => issueForm({ issue: {}, preset: preset || {} }, done || (() => APP.refresh && APP.refresh())));
  const fold = v => String(v || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
  function issueForm(i, done) {
    const pre = (i && i.preset) || {}, s = Object.assign({}, pre, (i && i.issue) || {}), editing = !!s.id;
    Promise.all([Store.ensure('GoodsReceipt'), Store.ensure('PurchaseOrder')]).then(() => {
      let sev = s.severity || 'Medium';
      const docs = sup => `<option value="">Không gắn</option>` + Store.rows('GoodsReceipt').filter(r => r.SupplierId === sup).filter((r, k, a) => k >= a.length - 60 || r.Id === s.goodsReceiptId).reverse().map(r => `<option value="gr:${r.Id}" ${s.goodsReceiptId === r.Id ? 'selected' : ''}>Phiếu nhập ${esc(r.ReceiptNumber || '')}</option>`).join('')
        + Store.rows('PurchaseOrder').filter(r => r.SupplierId === sup).slice(-60).reverse().map(r => `<option value="po:${r.Id}" ${s.purchaseOrderId === r.Id && !s.goodsReceiptId ? 'selected' : ''}>Đơn mua ${esc(r.PurchaseOrderNumber || '')}</option>`).join('');
      UI.modal({
        title: editing ? 'Sửa sự cố nhà cung cấp' : 'Lập sự cố nhà cung cấp', size: 'md',
        body: `<div class="field"><label>Nhà cung cấp <span class="req">*</span></label>${editing || pre.supplierId ? '' : '<input type="search" class="input mb" id="ifSupQ" placeholder="Tìm nhà cung cấp…" autocomplete="off">'}<select class="select" id="ifSup" ${editing ? 'disabled' : ''}><option value="">Chọn nhà cung cấp</option>${Store.rows('Supplier').map(r => `<option value="${r.Id}" ${(s.supplierId || st.supplier) === r.Id ? 'selected' : ''}>${esc(Store.label('Supplier', r))}</option>`).join('')}</select></div>
          <div class="field mt"><label>Loại <span class="req">*</span></label><select class="select" id="ifType"><option value="">Chọn loại</option>${ref('SupplierIssueType').map(r => `<option value="${esc(r.code)}" ${s.issueType === r.code ? 'selected' : ''}>${esc(r.name)}</option>`).join('')}</select></div>
          <div class="field mt"><label>Mức độ</label><div class="row-flex" style="gap:6px">${SEV.map(v => `<button type="button" class="chip ${sev === v[0] ? 'active' : ''}" data-sv="${v[0]}">${v[1]}</button>`).join('')}</div></div>
          <div class="field mt"><label>Mô tả <span class="req">*</span></label><textarea class="input" rows="3" id="ifDesc">${esc(s.description || pre.description || '')}</textarea></div>
          <div class="field mt"><label>Phiếu nhập / đơn mua</label><select class="select" id="ifDoc">${docs(s.supplierId || st.supplier)}</select></div>
          <div class="small muted mt">${editing ? 'Hạn xử lý: ' + U.date(s.dueAt) : 'Trạng thái Mới; hạn xử lý tính tự động từ lúc lập.'}</div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="ifGo">Lưu</button>',
        onMount: (m, close) => {
          m.querySelectorAll('[data-sv]').forEach(b => b.onclick = () => { sev = b.dataset.sv; m.querySelectorAll('[data-sv]').forEach(x => x.classList.toggle('active', x === b)); });
          m.querySelector('#ifSup').onchange = e => { m.querySelector('#ifDoc').innerHTML = docs(e.target.value); };
          const sq = m.querySelector('#ifSupQ'); if (sq) sq.oninput = () => { const sel = m.querySelector('#ifSup'), q = fold(sq.value.trim());
            [...sel.options].forEach((o, k) => { o.hidden = k > 0 && !!q && !fold(o.textContent).includes(q) && !o.selected; });
            const hits = [...sel.options].filter((o, k) => k > 0 && !o.hidden); if (q && hits.length === 1 && sel.value !== hits[0].value) { sel.value = hits[0].value; sel.onchange({ target: sel }); } };
          if (!editing && pre.description) { const d = m.querySelector('#ifDesc'); d.focus(); d.setSelectionRange(d.value.length, d.value.length); }
          m.querySelector('#ifGo').onclick = () => {
            const sup = m.querySelector('#ifSup').value, type = m.querySelector('#ifType').value, desc = m.querySelector('#ifDesc').value.trim(), doc = m.querySelector('#ifDoc').value;
            if (!sup) return UI.toast('Chọn nhà cung cấp', 'err');
            if (!type) return UI.toast('Chọn loại sự cố', 'err');
            if (desc.length < 3) return UI.toast('Nhập mô tả sự cố', 'err');
            const gr = doc.startsWith('gr:') ? doc.slice(3) : null, grRow = gr && Store.get('GoodsReceipt', gr);
            const form = { SupplierId: sup, IssueType: type, Severity: sev, Description: desc, GoodsReceiptId: gr || '', PurchaseOrderId: doc.startsWith('po:') ? doc.slice(3) : (grRow && grRow.PurchaseOrderId) || '' };
            if (editing) Object.assign(form, { Id: s.id, ReportedAt: s.reportedAt, DueAt: s.dueAt, IssueStatus: s.issueStatus });
            Store.act(editing ? 'SupplierIssue/Update' : 'SupplierIssue/Insert', { form, method: editing ? 'PUT' : 'POST', tables: TABLES }).then(r => { if (r.ok) { UI.toast(editing ? 'Đã lưu sự cố' : 'Đã lập sự cố – trạng thái Mới', 'ok'); close(); done(); } });
          };
        }
      });
    });
  }

  // ================= B. Bộ kiểm tra ATTP =================
  // Bộ hệ thống (khớp máy chủ FoodSafetyRules.IsSystem: mã có giờ hạn, vệ sinh khay, công đoạn / lưu mẫu, SystemChecklistCodes) – chỉ để hiện nhãn; máy chủ chặn.
  const SYSTEM = new Set(['PREP', 'PREP_AREA_CLEAN', 'BLAST_CHILL', 'KITCHEN_CLEAN', 'VS-KHAY', 'PRD_STAGE', 'PRD_BATCH', 'QA_FG']);
  const OFFSET = { PREP: '150 phút trước giờ xuất bếp', PREP_AREA_CLEAN: '90 phút trước giờ xuất bếp', BLAST_CHILL: '20 phút trước giờ xuất bếp', KITCHEN_CLEAN: '90 phút sau giờ xuất bếp' };
  const baseForm = UI.form;
  UI.form = (t, row, opt = {}) => {
    if (t !== 'FoodSafetyChecklist' || !Store.isLive || opt.fields) return baseForm(t, row, opt);
    const sys = row && SYSTEM.has(row.Code);
    const fields = ['Name', 'AreaCode', 'FrequencyCode', 'EffectiveFrom', 'EffectiveTo', 'Note'].concat(sys ? [] : ['Status']);
    // Mã tự sinh từ tên (BKT_…) khi thêm; sửa giữ mã. Phiên bản do máy chủ.
    const defaults = Object.assign({}, opt.defaults || {}, row ? {} : { Code: 'BKT', VersionNo: 1, Status: 'Active' });
    const close = baseForm(t, row, Object.assign({}, opt, { fields, defaults, optional: ['EffectiveFrom', 'EffectiveTo', 'Note'] }));
    if (!row) setTimeout(() => {
      const all = document.querySelectorAll('[name="Name"]'), name = all[all.length - 1];
      if (name) name.addEventListener('input', () => { defaults.Code = ('BKT_' + Store.userCode(name.value.trim().replace(/\s+/g, '_'))).slice(0, 40); });
    }, 50);
    return close;
  };
  APP.qcChecklistSets = el => {
    const canAdd = Store.perm('qc-checklist').add !== false;
    APP.rowExtra(el, tr => {
      const r = Store.get('FoodSafetyChecklist', tr.dataset.row), td = tr.querySelector('.actions'); if (!r || !td || td.dataset.v633) return; td.dataset.v633 = '1';
      const nameCell = tr.querySelector('td'); if (nameCell && SYSTEM.has(r.Code)) nameCell.insertAdjacentHTML('beforeend', ' ' + UI.tag('Bộ hệ thống', 'blue'));
      if (SYSTEM.has(r.Code)) td.querySelectorAll('[data-act="del"]').forEach(b => b.remove());
      if (!canAdd) return;
      const b = document.createElement('button'); b.className = 'btn xs'; b.textContent = 'Tạo phiên bản mới';
      b.onclick = e => { e.stopPropagation(); newVersion(r); }; td.insertBefore(b, td.firstChild);
    });
    const h = el.querySelector('.page-heading');
    if (h && !el.querySelector('#ckDue')) h.insertAdjacentHTML('afterend', `<div class="notice info mb" id="ckDue">${I('info')}<div>Hạn làm: Sơ chế ${OFFSET.PREP}; Vệ sinh khu sơ chế ${OFFSET.PREP_AREA_CLEAN}; Làm lạnh nhanh ${OFFSET.BLAST_CHILL}; Vệ sinh bếp ${OFFSET.KITCHEN_CLEAN}; bộ tự tạo – trong ca (hạn = hết ca). Bộ hệ thống không đổi mã / ngừng / xóa – sửa bằng nút «Tạo phiên bản mới».</div></div>`);
  };
  function newVersion(r) {
    const tomorrow = U.addDays(U.day(Store.ctx.date || new Date()), 1);
    UI.modal({ title: 'Tạo phiên bản mới – ' + esc(r.Name || r.Code || ''), sub: `Phiên bản hiện tại ${U.num(r.VersionNo || 1)} – chép toàn bộ tiêu chí sang phiên bản mới; bản cũ hết hiệu lực trước ngày áp dụng.`, size: 'sm',
      body: `<div class="field"><label>Áp dụng từ ngày <span class="req">*</span></label><input type="date" class="input" id="nvFrom" min="${tomorrow}" value="${tomorrow}"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="nvGo">Tạo phiên bản</button>',
      onMount: (m, close) => m.querySelector('#nvGo').onclick = () => Store.act('FoodSafetyChecklist/NewVersion', { form: { id: r.Id, effectiveFrom: m.querySelector('#nvFrom').value }, tables: ['FoodSafetyChecklist', 'FoodSafetyChecklistItem'] })
        .then(x => { if (x.ok) { UI.toast(esc(x.message || 'Đã tạo phiên bản mới'), 'ok'); close(); APP.refresh(); } }) });
  }
})();

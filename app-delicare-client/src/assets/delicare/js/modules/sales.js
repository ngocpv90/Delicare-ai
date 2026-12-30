/* P1/P3 – Khách hàng 360°, Đơn hàng, Đối soát, Hợp đồng, Dự báo */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  // Thứ tự buổi (BUSINESS_RULES §0): Sáng, Trưa, Tối, Đêm.
  const mealRank = t => { const i = ['SANG', 'TRUA', 'TOI', 'DEM'].indexOf(String(t || '').toUpperCase()); return i < 0 ? 9 : i; };
  const ORDER_FLOW = ['Draft', 'Submitted', 'Confirmed', 'Locked', 'InProduction', 'Delivered', 'Reconciled'];
  // ---------- Tiện ích cục bộ cho chế độ API ----------
  // API trả camelCase → đổi sang tên cột PascalCase để dùng chung hàm vẽ với dữ liệu trong Store.
  const pas = o => { const r = {}; Object.entries(o || {}).forEach(([k, v]) => { r[k.charAt(0).toUpperCase() + k.slice(1)] = v; }); return r; };
  // Màn hình được vẽ lại mỗi khi có bảng tải xong → giữ kết quả đọc vài giây để không gọi lặp; bust() sau mỗi thao tác ghi.
  const qc = {};
  function cq(key, run, ttl) { const c = qc[key]; if (c && Date.now() - c.at < (ttl || 5000)) return c.p; const p = run(); qc[key] = { at: Date.now(), p }; return p; }
  function bust() { Object.keys(qc).forEach(k => delete qc[k]); }
  const lastDrawer = () => [...document.querySelectorAll('.drawer-wrap')].pop();
  const mealTypes = cid => { const cts = cid ? new Set(Store.by('Contract', 'CustomerId', cid).map(c => c.Id)) : null; return [...new Set(Store.rows('ContractMeal').filter(m => !cts || cts.has(m.ContractId)).map(m => m.MealType).filter(Boolean))].sort(); };
  const opts = (list, lbl, first) => `<option value="">${first}</option>${list.map(r => `<option value="${esc(r.Id)}">${esc(lbl(r))}</option>`).join('')}`;
  const failBox = msg => `<div class="notice warn">${I('alert')}<div>${esc(msg || 'Không tải được dữ liệu')}</div></div>`;
  // ---------- Khách hàng 360° ----------
  // DMTC-3.1 (D-174 c): ngưỡng tab "Sắp hết hợp đồng" (số ngày còn lại của hợp đồng hiệu lực).
  const CONTRACT_EXPIRING_DAYS = 60;
  // Đơn Đã giao / Đã đối soát 7 ngày gần nhất (không gồm hôm nay) ÷ 7 – giống Customer/GetSummary.
  const avgMeals7d = cusIds => {
    const today = Store.ctx.date, since = U.addDays(today, -7);
    const ords = Store.rows('Order').filter(o => (!cusIds || cusIds.has(o.CustomerId)) && ['Delivered', 'Reconciled'].includes(o.Status) && U.day(o.MealDate) >= since && U.day(o.MealDate) < today);
    return U.sum(ords, 'TotalQuantity') / 7;
  };
  // UI-1.3 (D-64): Hợp đồng hiệu lực (còn N ngày) · Suất TB/ngày (7 ngày) · Doanh thu đã đối soát (N đơn) · Khiếu nại đang mở (/ tổng · % đúng hạn).
  // compact = hàng chỉ số gọn ở phần đầu màn 360 (UI-2R fix – D-80 d): tiền ≥ 10 triệu rút gọn, số phụ cùng dòng.
  APP.customerKpis = (d, compact) => UI.kpi('Hợp đồng hiệu lực', d ? U.num(d.activeContractCount || 0) : '–', d && d.daysToContractEnd !== null && d.daysToContractEnd !== undefined ? `còn ${d.daysToContractEnd} ngày` : '', 'file', 'green', 'crm-contract')
    + UI.kpi('Suất TB/ngày (7 ngày)', d ? U.num(d.avgMealsPerDay7d || 0, 0) : '–', '', 'utensils', 'orange')
    + UI.kpi('Doanh thu đã đối soát', d ? (compact ? U.moneyShort : U.money)(d.reconciledRevenue || 0) : '–', d ? `${compact ? '· ' : ''}${U.num(d.reconciledOrderCount || 0)} đơn` : '', 'calc', 'blue', 'crm-reconciliation')
    + UI.kpi('Phản ánh đang mở', d ? U.num(d.openComplaintCount || 0) : '–', d ? `/ ${U.num(d.complaintCount || 0)}${d.complaintOnTimePct === null || d.complaintOnTimePct === undefined ? '' : ' · ' + U.num(d.complaintOnTimePct, 0) + '% đúng hạn'}` : '', 'msg', 'red', 'log-complaint');
  APP.customerAvgMeals7d = ids => avgMeals7d(ids);
  // DMTC-3.1 (D-174 c): danh sách khách hàng theo khuôn Món ăn / Nguyên liệu (genericList list2) – bỏ 4 thẻ chỉ số (Customer/GetSummary giữ cho nơi khác),
  // tab việc cần xử lý (3 tab việc chỉ đếm khách Đang phục vụ), lọc thả xuống, bấm dòng → hồ sơ 360 có ‹ n / N ›.
  APP.register('crm-customer', (el, f) => {
    // CUST-1.B (D-205 m): crm-customer?import=<id> → chỉ khách tạo / cập nhật trong lần nhập đó.
    const impId = APP.params && APP.params.import, imp = impId && APP.customerImportFilter ? APP.customerImportFilter(impId) : null;
    const listRows = () => Store.rows('Customer').filter(c => (!Store.ctx.branch || c.BranchId === Store.ctx.branch) && (!imp || imp.ids.has(String(c.Id))));
    const today = Store.ctx.date;
    // Chỉ mục 1 lần mỗi lượt vẽ: hợp đồng hiệu lực (hạn xa nhất), số điểm giao, suất TB 7 ngày theo khách.
    let ix = null;
    const index = () => {
      if (ix) return ix;
      const hd = {}, loc = {}, meals = {}, pc = {}, since = U.addDays(today, -7);
      // CUST-1.A (D-205): cột Liên hệ chính = người liên hệ chính (CustomerContact) – không còn đọc cột cũ của Customer.
      Store.rows('CustomerContact').filter(x => !x.Status || x.Status === 'Active').forEach(x => { const o = pc[x.CustomerId]; if (!o || (x.IsPrimary && !o.IsPrimary) || (!!x.IsPrimary === !!o.IsPrimary && (x.SortOrder || 999) < (o.SortOrder || 999))) pc[x.CustomerId] = x; });
      // Hợp đồng hiệu lực = Đang hiệu lực và EffectiveFrom ≤ hôm nay ≤ EffectiveTo (trống = không hạn) – cùng cách lọc cột Hợp đồng FIX-E2E-1.6 #46.
      Store.rows('Contract').filter(c => c.Status === 'Active' && (!c.EffectiveFrom || U.day(c.EffectiveFrom) <= today) && (!c.EffectiveTo || U.day(c.EffectiveTo) >= today)).forEach(c => {
        const o = hd[c.CustomerId], to = c.EffectiveTo ? U.day(c.EffectiveTo) : '9999-12-31';
        if (!o || to > o.to) hd[c.CustomerId] = { no: c.ContractNumber || c.Name || '', to, left: c.EffectiveTo ? Math.round((new Date(to) - new Date(today)) / 864e5) : null };
      });
      Store.rows('CustomerDeliveryLocation').forEach(l => { loc[l.CustomerId] = (loc[l.CustomerId] || 0) + 1; });
      // Đơn Đã giao / Đã đối soát 7 ngày gần nhất (không gồm hôm nay) ÷ 7 – giống Customer/GetSummary.
      Store.rows('Order').filter(o => ['Delivered', 'Reconciled'].includes(o.Status) && U.day(o.MealDate) >= since && U.day(o.MealDate) < today).forEach(o => { meals[o.CustomerId] = (meals[o.CustomerId] || 0) + (+o.TotalQuantity || 0); });
      return (ix = { hd, loc, meals, pc });
    };
    const pcOf = r => index().pc[r.Id] || null, pcName = r => { const c = pcOf(r); return c ? c.FullName || c.Name || '' : ''; };
    const act = r => r.Status === 'Active', hdOf = r => index().hd[r.Id] || null, nLoc = r => index().loc[r.Id] || 0, avg = r => (index().meals[r.Id] || 0) / 7;
    const disp = r => r.DisplayName || r.Name || '', legal = r => r.LegalName || r.Name || '';
    const stVi = v => UI.statusVi('Customer', 'Status', v) || v, tpVi = v => UI.statusVi('Customer', 'CustomerType', v) || v;
    const tabs = [{ k: 'all', label: 'Tất cả', pred: () => true },
      { k: 'exp', label: 'Sắp hết hợp đồng', pred: r => act(r) && !!hdOf(r) && hdOf(r).left !== null && hdOf(r).left <= CONTRACT_EXPIRING_DAYS, warn: true },
      { k: 'nohd', label: 'Chưa có hợp đồng hiệu lực', pred: r => act(r) && !hdOf(r), warn: true },
      // Thiếu mã số thuế: chỉ khách Doanh nghiệp (xuất hóa đơn / AMIS – D-131).
      { k: 'tax', label: 'Thiếu mã số thuế', pred: r => act(r) && String(r.CustomerType || '').toUpperCase() === 'BUSINESS' && !String(r.TaxCode || '').trim(), warn: true }];
    const branches = [...new Set(listRows().map(r => r.BranchId).filter(Boolean))], brT = Store.target('Customer', 'BranchId');
    const filters = [{ k: 'st', label: 'Trạng thái', get: r => r.Status, fmt: stVi },
      { k: 'tp', label: 'Loại khách', get: r => r.CustomerType, fmt: tpVi },
      { k: 'loc', label: 'Điểm giao', get: r => (nLoc(r) ? 'yes' : 'no'), order: ['yes', 'no'], fmt: v => (v === 'yes' ? 'Có điểm giao' : 'Chưa có điểm giao') }]
      .concat(branches.length > 1 ? [{ k: 'br', label: 'Chi nhánh', get: r => r.BranchId, fmt: v => (brT ? Store.label(brT, v) : v) }] : []);
    APP.genericList(el, f, {
      list2: { item: 'khách hàng', unit: 'khách hàng', placeholder: 'Tìm tên, mã khách hàng, người liên hệ…', tabs, filters, searchText: r => [r.Code, r.DisplayName, r.Name, r.LegalName, pcName(r)].join(' ') },
      addLabel: 'Thêm khách hàng', sort: 'Code', dir: 1,
      headBtns: APP.customerImportBtn ? APP.customerImportBtn() : '',
      aboveTable: imp ? (imp.loading ? '<div class="muted small">Đang tải danh sách khách vừa nhập…</div>' : '<div class="small">Đang xem <b>' + U.num(imp.ids.size) + '</b> khách hàng của một lần nhập Excel · <a href="' + APP.href('crm-customer') + '">Xem tất cả khách hàng</a></div>') : undefined,
      onRow: id => { if (APP.D360.rememberList) APP.D360.rememberList(); APP.go('crm-customer-360?id=' + encodeURIComponent(id)); },
      cols: [{ k: 'Code', label: 'Mã', render: r => `<span class="dl-code">${esc(r.Code || '')}</span>` },
        { k: 'DisplayName', label: 'Khách hàng', text: r => disp(r) + ' ' + legal(r), sortv: disp, render: r => `<span class="dl-nm">${esc(disp(r))}</span>${legal(r) && legal(r) !== disp(r) ? `<div class="muted small">${esc(legal(r))}</div>` : ''}` },
        { k: 'pc', label: 'Liên hệ chính', hide: 'md', col: false, text: pcName, sortv: pcName, render: r => { const c = pcOf(r); return c ? `${esc(c.FullName || c.Name || '')}${c.Phone ? `<div class="muted small">${esc(c.Phone)}</div>` : ''}` : '<span class="muted">–</span>'; } },
        { k: 'CustomerType', label: 'Loại', hide: 'lg', text: r => tpVi(r.CustomerType), sortv: r => tpVi(r.CustomerType), render: r => `<span class="nw">${esc(tpVi(r.CustomerType) || '')}</span>` },
        { k: 'hd', label: 'Hợp đồng hiệu lực', col: false, text: r => (hdOf(r) ? hdOf(r).no : ''), sortv: r => (hdOf(r) ? hdOf(r).to : ''),
          render: r => { const h = hdOf(r); if (!h) return act(r) ? UI.tag('Chưa có', 'orange') : '<span class="muted">–</span>'; return `${esc(h.no)}${h.left !== null ? `<div class="muted small">đến ${U.date(h.to)}${h.left <= CONTRACT_EXPIRING_DAYS ? ' ' + UI.tag('còn ' + h.left + ' ngày', 'orange') : ''}</div>` : '<div class="muted small">không thời hạn</div>'}`; } },
        { k: 'loc', label: 'Điểm giao', col: false, num: true, text: () => '', sortv: nLoc, render: r => (nLoc(r) ? U.num(nLoc(r)) : act(r) ? UI.tag('0', 'orange') : '<span class="muted">0</span>') },
        { k: 'meals', label: 'Suất TB / ngày (7 ngày)', col: false, num: true, text: () => '', sortv: avg, render: r => (avg(r) ? U.num(avg(r), 0) : '<span class="muted">–</span>') },
        { k: 'Status', label: 'Trạng thái', text: r => stVi(r.Status), render: r => UI.badge(r.Status, 'Customer', 'Status') }],
      rows: listRows
    });
  });
  // drawer 360 khi mở Customer từ bất kỳ đâu
  const baseDetail = APP.openDetail;
  APP.openDetail = (t, id, f, opt) => {
    if (t === 'Customer') return customer360(id, f);
    if (t === 'Order') return orderDetail(id);
    if (t === 'Contract' && Store.isLive && !opt) return contractDetail(id, f);
    return baseDetail(t, id, f, opt);
  };
  // D-78 (2) – GAP-BIZ-01: cách tính tiền đối soát theo hợp đồng (Contract.ConfigJson).
  const BILLING_BASIS = [['', 'Theo cấu hình chung'], ['RECEIVED', 'Theo số khách nhận (trừ suất lỗi Delicare)'], ['SERVED', 'Theo suất ăn thực tế'], ['ORDERED', 'Theo số đặt / chốt']];
  const billingSelect = (id, v) => `<select class="select" id="${id}">${BILLING_BASIS.map(([c, l]) => `<option value="${c}" ${(v || '') === c ? 'selected' : ''}>${l}</option>`).join('')}</select>`;
  // Chế độ API: ngăn chi tiết hợp đồng thêm tab loại suất & đơn giá, yêu cầu duyệt đang chờ, cảnh báo (Contract/GetDetail).
  function contractDetail(id, f) {
    const canEdit = Store.perm('crm-contract').edit !== false;
    const billBox = d => `<div class="card panel mt"><div class="spread"><div><div class="small muted">Cách tính tiền đối soát</div><b>${esc(d.billingBasisName || 'Theo cấu hình chung')}</b></div>${canEdit && d.contract && d.contract.status !== 'Expired' ? `<div class="row-flex">${billingSelect('cdBill', d.billingBasis)}<button class="btn sm" id="cdBillOk">Đổi</button></div>` : ''}</div><div class="small muted mt">Áp cho các lần đối soát sau; trống = theo cấu hình chung của hệ thống.</div></div>`;
    const bindBill = (p, d) => { const b = p && p.querySelector('#cdBillOk'); if (!b || !d) return; b.onclick = () => contractBilling(d.contract.id, p.querySelector('#cdBill').value).then(r => { if (!r.ok) return; p.innerHTML = html(r.data) + billBox(r.data); bindBill(p, r.data); }); };
    const row = Store.get('Contract', id);
    const q = Store.query('Contract/GetDetail', { id });
    const html = d => `${(d.listWarning || []).map(w => `<div class="notice warn">${I('alert')}<div>${esc(w)}</div></div>`).join('')}
      <div class="kv mb"><div><label>Khách hàng</label><span>${esc(d.customerName || '')}</span></div><div><label>Trạng thái</label><span>${esc(d.statusName || '')}</span></div><div><label>Yêu cầu duyệt đang chờ</label><span>${esc(d.pendingApprovalNo || '–')}</span></div><div><label>Đơn hàng đang mở</label><span>${U.num(d.openOrderCount || 0)}</span></div></div>
      <table class="table dc-table dt"><thead><tr><th>Loại suất</th><th>Tên suất</th><th>Hình thức phục vụ</th><th class="num">Đơn giá</th><th>Trạng thái</th></tr></thead><tbody>${(d.listMeal || []).map(m => `<tr><td>${UI.tag(m.mealType || '')}</td><td>${esc(m.mealName || '')}</td><td>${esc(m.serviceType || '')}</td><td class="num">${U.money(m.unitPrice)}</td><td>${UI.badge(m.status, 'ContractMeal', 'Status')}</td></tr>`).join('') || '<tr><td colspan="5" class="empty">Hợp đồng chưa có loại suất</td></tr>'}</tbody></table>`;
    return baseDetail('Contract', id, f, {
      noEdit: !row || row.Status !== 'Draft',   // backend chỉ cho sửa hợp đồng Nháp
      tabs: [{ label: 'Loại suất & đơn giá', html: p => { q.then(x => { if (p && p.isConnected) { p.innerHTML = x.ok && x.data ? html(x.data) + billBox(x.data) : failBox(x.message); bindBill(p, x.data); } }); return '<div class="muted small">Đang tải…</div>'; } }]
    });
  }
  function customer360(id, f) {
    const L = Store.isLive, tech = s => (L ? '' : s);
    const ords = Store.by('Order', 'CustomerId', id).sort((a, b) => b.MealDate.localeCompare(a.MealDate));
    const none = '<div class="muted small">Chưa có dữ liệu</div>';
    const kpiHtml = APP.customerKpis;
    const localKpi = () => {
      const today = Store.ctx.date, cpl = Store.by('CustomerComplaint', 'CustomerId', id);
      const recon = ords.filter(o => Store.by('OrderReconciliation', 'OrderId', o.Id).length);
      return {
        activeContractCount: Store.by('Contract', 'CustomerId', id).filter(c => c.Status === 'Active' && U.day(c.EffectiveFrom) <= today && (!c.EffectiveTo || U.day(c.EffectiveTo) >= today)).length,
        avgMealsPerDay7d: avgMeals7d(new Set([id])),
        reconciledRevenue: U.sum(ords.flatMap(o => Store.by('OrderReconciliation', 'OrderId', o.Id)), 'FinalAmount'), reconciledOrderCount: recon.length,
        openComplaintCount: cpl.filter(c => !['Resolved', 'Closed', 'Rejected'].includes(c.ComplaintStatus)).length, complaintCount: cpl.length, complaintOnTimePct: null,
      };
    };
    const contactHtml = (cts, locs) => `<h3>Người liên hệ${tech(' (CustomerContact)')}</h3>${cts.map(x => `<div class="spread" style="padding:7px 0;border-bottom:1px solid #F0F2ED"><span><b>${esc(x.FullName)}</b> · ${esc(x.Position || '')}${x.IsPrimary ? ' <span class="tag green">Chính</span>' : ''}</span><span class="small muted">${esc(x.Phone || '')} · ${esc(x.Email || '')}</span></div>`).join('') || (L ? none : '')}<h3 class="mt">Điểm giao hàng${tech(' (CustomerDeliveryLocation)')}</h3>${locs.map(x => `<div style="padding:7px 0;border-bottom:1px solid #F0F2ED"><b>${esc(x.Name)}</b> ${UI.badge(x.Status, 'CustomerDeliveryLocation', 'Status')}<div class="small muted">${esc(x.Address)} · Nhận ${U.time(x.DeliveryWindowFrom)}–${U.time(x.DeliveryWindowTo)} · ${esc(x.ContactName)} ${esc(x.ContactPhone)}</div></div>`).join('') || (L ? none : '')}`;
    const contractHtml = list => list.map(({ ct, meals }) => `<div class="card panel mb"><div class="spread"><b>${esc(ct.ContractNumber)} · ${esc(ct.Name)}</b>${UI.badge(ct.Status, 'Contract', 'Status')}</div><div class="small muted">${['Hiệu lực ' + U.date(ct.EffectiveFrom) + ' – ' + U.date(ct.EffectiveTo), esc(ct.PaymentTerm || ''), 'Giá trị ' + U.money(ct.ContractValue)].filter(Boolean).join(' · ')}</div><table class="table dc-table dt mt"><thead><tr><th>Loại suất${tech('<small>ContractMeal.MealType</small>')}</th><th>Tên</th><th class="num">Đơn giá</th><th>Trạng thái</th></tr></thead><tbody>${meals.map(m => `<tr><td>${UI.tag(m.MealType)}</td><td>${esc(m.MealName)}</td><td class="num">${U.money(m.UnitPrice)}</td><td>${UI.badge(m.Status, 'ContractMeal', 'Status')}</td></tr>`).join('')}</tbody></table></div>`).join('') || (L ? none : '');
    const orderHtml = list => `<table class="table dc-table dt"><thead><tr><th>Số đơn</th><th>Ngày ăn</th><th class="num">Suất</th><th class="num">Thành tiền</th><th>Trạng thái</th></tr></thead><tbody>${list.map(o => `<tr><td><a href="javascript:void 0" data-open="Order" data-id="${o.Id}">${esc(o.OrderNumber)}</a></td><td>${U.date(o.MealDate)}</td><td class="num">${U.num(o.TotalQuantity)}</td><td class="num">${U.money(o.TotalAmount)}</td><td>${UI.badge(o.Status, 'Order', 'Status')}</td></tr>`).join('')}</tbody></table>`;
    // Chế độ API: Customer/GetOverview trả đủ hồ sơ 360° trong 1 lần gọi – vẽ ngay bản cục bộ, có kết quả thì thay.
    const ov = L ? cq('cus|' + id, () => Store.query('Customer/GetOverview', { id })) : null;
    const late = (p, fn) => { if (ov) ov.then(x => { if (x.ok && x.data && p && p.isConnected) p.innerHTML = fn(x.data); }); };
    UI.detail('Customer', id, {
      screen: 'crm-customer',
      foot: () => `<button class="btn" data-act="open360">${I('eye')} Mở hồ sơ đầy đủ</button>`,
      onAct: (act, row, close) => { if (act === 'open360') { close(); APP.go('crm-customer-360?id=' + encodeURIComponent(id)); } },
      top: `<div class="kpis" data-c360="${esc(id)}">${kpiHtml(L ? null : localKpi())}</div>`,
      tabs: [
        { label: 'Liên hệ & điểm giao', html: p => { late(p, d => contactHtml((d.listContact || []).map(pas), (d.listLocation || []).map(pas))); return contactHtml(Store.by('CustomerContact', 'CustomerId', id), Store.by('CustomerDeliveryLocation', 'CustomerId', id)); } },
        { label: 'Hợp đồng & giá', html: p => { late(p, d => contractHtml((d.listContract || []).map(x => ({ ct: Object.assign(pas(x), { EffectiveFrom: x.startDate, EffectiveTo: x.endDate }), meals: (x.listMeal || []).map(pas) })))); return contractHtml(Store.by('Contract', 'CustomerId', id).map(ct => ({ ct, meals: Store.by('ContractMeal', 'ContractId', ct.Id) }))); } },
        { label: 'Đơn hàng', html: p => { late(p, d => orderHtml((d.listRecentOrder || []).map(pas))); return orderHtml(ords.slice(0, 15)); } }
      ]
    });
    if (ov) ov.then(x => { const k = [...document.querySelectorAll('[data-c360]')].find(n => n.dataset.c360 === String(id)); if (x.ok && x.data && k) k.innerHTML = kpiHtml(x.ok && x.data ? x.data : localKpi()); });
  }
  // ---------- Đơn hàng theo ngày – DHN-1 (D-233), mô phỏng docs/frontend-handoff/assets/don-hang-theo-ngay-v4 ----------
  // Thanh 7 ngày + đồng hồ giờ chốt (giờ máy chủ) → ô tìm + lọc Tình trạng → tổng cả ngày, khách (gập), điểm giao × bữa. Gõ số tại ô trước 20:00 hôm trước (Order/SaveDayMeal,
  // Hoàn tác Order/UndoDayMeal); 20:00 – 23:59 bấm số mở khung Đổi số; tuần chưa qua mốc chốt chỉ xem, sửa ở Kế hoạch tuần. Trang chi tiết, Đổi số, Đổi menu, Thêm đơn phát sinh, Phê duyệt giữ nguyên.
  // Địa chỉ: date (kể cả "tomorrow"), tab (need · none · wait · appr · ok · cook · done · other · extra · cancel · nl), loc, customer, at (cuộn tới điểm giao). Mở không ngày = ngày mai theo giờ máy chủ.
  const od = { day: '', def: false, tab: 'all', q: '', data: null, key: '', closed: new Set(), cus: '', loc: '', at: '', pop: '', px: null, kd: 0, off: 0, pend: {}, chain: Promise.resolve(), busy: 0, wait: null, seq: 0, el: null, f: null, week: {}, gap: null, gapOf: null };
  const OD_MEAL = { SANG: 'Sáng', TRUA: 'Trưa', TOI: 'Tối', DEM: 'Đêm' };
  const OD_REASON = [['EVENT', 'Sự kiện / tiệc'], ['ADDON', 'Khách đặt thêm'], ['COMPENSATION', 'Đơn bù do phản ánh'], ['OTHER', 'Khác']];
  const WDAY = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];
  const TDAY = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
  const odWd = d => new Date(d + 'T00:00').getDay();
  const odHm = v => { const x = new Date(v); return String(x.getHours()).padStart(2, '0') + ':' + String(x.getMinutes()).padStart(2, '0'); };
  const odDm = v => { const x = new Date(v); return String(x.getDate()).padStart(2, '0') + '/' + String(x.getMonth() + 1).padStart(2, '0'); };
  const odIso = v => { const x = new Date(v); return x.getFullYear() + '-' + String(x.getMonth() + 1).padStart(2, '0') + '-' + String(x.getDate()).padStart(2, '0'); };
  const odLow = s => s.charAt(0).toLowerCase() + s.slice(1);
  // Dùng chung cho thanh ngày và thanh tuần (order-week-table.js): biểu tượng, thông báo có Hoàn tác, ô xanh trượt.
  const OI = { se: '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="11" cy="11" r="6.5"/><path d="m16 16 4.5 4.5"/></svg>', cal: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 6h16v14H4zM4 10h16M8 3v4M16 3v4"/></svg>',
    go: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>', mn: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 8h14l-3.5-3.5M20 16H6l3.5 3.5"/></svg>',
    lock: '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="5" y="11" width="14" height="9" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/></svg>', clock: '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="8.5"/><path d="M12 7.5V12l3 2"/></svg>',
    ok: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>' };
  let odTb = null;
  function odToast(text, undo, opt = {}) {
    // Đang chờ xác nhận đơn: thông báo có Hoàn tác của đơn đó giữ nguyên, thông báo mới xếp lên trên (không che mất nút Hoàn tác).
    const wt = od.wait && od.wait.e && od.wait.e.isConnected ? od.wait.e : null;
    if (odTb && odTb.e !== wt) { clearTimeout(odTb.t); odTb.e.remove(); }
    const e = document.createElement('div'); e.className = 'odn-tb' + (opt.bad ? ' bad' : ''); e.setAttribute('role', opt.bad ? 'alert' : 'status');
    const s = document.createElement('span'); s.textContent = text; e.append(s);
    if (undo) { const b = document.createElement('button'); b.type = 'button'; b.textContent = 'Hoàn tác'; b.onclick = () => { e.remove(); undo(); }; e.append(b); }
    if (wt) e.style.bottom = (innerHeight - wt.getBoundingClientRect().top + 8) + 'px'; document.body.append(e); odTb = { e, t: setTimeout(() => e.remove(), opt.ms || (undo ? 9000 : opt.bad ? 7000 : 3600)) };
    return e;
  }
  const odPill = (box, st) => { cancelAnimationFrame(st.pf); st.pf = requestAnimationFrame(() => odPillNow(box, st)); }; // đo ở khung hình kế – không ép tính bố cục hai lần khi vẽ bảng
  const odPillNow = (box, st) => { const p = box.querySelector('.pl'), b = box.querySelector('.ds .on'); if (!p) return; p.hidden = !b; if (!b) return; const x = b.offsetLeft, w = b.offsetWidth, o = st.px; p.style.width = w + 'px'; p.style.transition = 'none'; p.style.transform = `translateX(${o == null ? x : o}px)`; void p.offsetWidth; p.style.transition = ''; p.style.transform = `translateX(${x}px)`; st.px = x; const d = p.closest('.ds'); if (d && st.ds !== d) { if (st.ds) odRo.unobserve(st.ds); st.ds = d; d._w = d.offsetWidth; odRo.observe(d); } };
  // Nút Ngày / Tuần cạnh tên màn; đầu trang chỉ hiện 1 nút + ⋯ (data-max).
  const odHead = (el, week, go) => {
    const h1 = el.querySelector('.page-heading h1'), ha = el.querySelector('.heading-actions'); if (ha) ha.dataset.max = '1';
    if (!h1) return;
    h1.insertAdjacentHTML('afterend', `<span class="odn-md" role="group" aria-label="Chế độ xem"><button type="button" class="${week ? '' : 'on'}" aria-pressed="${!week}">Ngày</button><button type="button" class="${week ? 'on' : ''}" aria-pressed="${!!week}">Tuần</button></span>`);
    h1.parentElement.classList.add('odn-h'); const b = h1.parentElement.querySelectorAll('.odn-md button'); b[week ? 0 : 1].onclick = go;
  };
  // Thanh ngày / tuần đổi bề ngang (xoay máy, thu gọn menu): đặt lại ô xanh ngay, không trượt.
  const odRo = new ResizeObserver(es => es.forEach(({ target: d }) => { const p = d.isConnected && d.querySelector('.pl'), b = p && d.querySelector('.on'); if (!b || d._w === d.offsetWidth) return; d._w = d.offsetWidth; p.style.transition = 'none'; p.style.width = b.offsetWidth + 'px'; p.style.transform = `translateX(${b.offsetLeft}px)`; }));
  APP.orderDayKit = { I: OI, toast: odToast, pill: odPill, head: odHead, DAY: TDAY, FULL: WDAY };

  // ----- tình trạng, lọc -----
  const odHas = (r, code) => (r.listAttention || []).find(a => a.code === code);
  const odSt = r => r.status === 'Cancelled' ? 'cancel' : !r.orderId ? ((odHas(r, 'NO_NUMBER') || {}).tone === 'warn' ? 'none' : 'gone') : odHas(r, 'PENDING_APPROVAL') ? 'appr' : r.progress <= 0 ? 'wait' : r.progress < 3 ? 'ok' : r.progress === 3 ? 'cook' : 'done';
  const odOther = r => (r.listMeal || []).some(m => (m.listOption || []).some(o => o.otherMenu && Number(o.quantity)));
  const odNeed = r => ['none', 'wait', 'appr'].includes(odSt(r)) || (r.status !== 'Cancelled' && ['APPROVAL_EXPIRED', 'BOT_REFUSED', 'NO_DISH'].some(c => odHas(r, c)));
  const OD_F = [['all', 'Tất cả', r => r.status !== 'Cancelled'], ['need', 'Chưa xong', odNeed], ['none', 'Chưa có số', r => odSt(r) === 'none'], ['wait', 'Chưa xác nhận', r => odSt(r) === 'wait'], ['appr', 'Chờ duyệt', r => odSt(r) === 'appr'],
    ['ok', 'Đã xác nhận', r => odSt(r) === 'ok'], ['cook', 'Đang nấu', r => odSt(r) === 'cook'], ['done', 'Đã giao', r => odSt(r) === 'done'], ['other', 'Khác thực đơn chính', r => r.status !== 'Cancelled' && odOther(r)],
    ['extra', 'Đơn phát sinh', r => r.status !== 'Cancelled' && r.source === 'EXTRA'], ['cancel', 'Đã hủy', r => r.status === 'Cancelled']];
  const odF = () => OD_F.find(t => t[0] === od.tab) || OD_F[0];
  const odPass = (c, r, skip) => {
    if (!skip && !odF()[2](r)) return false;
    if (od.cus && String(c.customerId).toLowerCase() !== od.cus) return false;
    if (od.loc && String(r.deliveryLocationId || '').toLowerCase() !== od.loc) return false;
    const t = U.foldToks(od.q); if (!t.length) return true;
    const s = U.fold([c.customerName, r.locationName, r.locationCode, r.orderNumber].join(' '));
    return t.every(x => s.includes(x));
  };
  const odRows = () => (od.data && od.data.listCustomer || []).map(c => ({ c, rows: c.listRow.filter(r => odPass(c, r)) })).filter(x => x.rows.length);
  const odKey = r => r.orderId || r.deliveryLocationId;
  const odFind = key => { for (const c of (od.data && od.data.listCustomer) || []) { const r = c.listRow.find(x => String(odKey(x)) === key); if (r) return { c, r }; } return {}; };
  const odMealOf = (r, m) => (r.listMeal || []).find(x => x.mealType === m) || (r.listEmptyMeal || []).find(x => x.mealType === m);
  const odQty = (r, m) => { const p = od.pend[r.deliveryLocationId + '|' + m]; if (p !== undefined && r.editable) return p; const x = odMealOf(r, m); return x ? Number(x.quantity) || 0 : 0; };
  const odTot = r => odMeals().reduce((a, m) => a + odQty(r, m), 0);
  const odMeals = () => { const b = ['SANG', 'TRUA', 'TOI', 'DEM']; return b.concat(((od.data || {}).listMealType || []).filter(m => !b.includes(m))); };

  // ----- địa chỉ, tải số -----
  const odHref = (day, tab) => APP.href('crm-order?date=' + day + (tab && tab !== 'all' ? '&tab=' + tab : '') + (od.cus ? '&customer=' + encodeURIComponent(od.cus) : '') + (od.loc ? '&loc=' + od.loc : ''));
  const odUrl = push => { try { history[push ? 'pushState' : 'replaceState'](push ? null : history.state, '', odHref(od.day, od.tab)); } catch (_) { } };
  const odNow = () => Date.now() + od.off;
  const odToday = () => odIso(odNow());
  function odGo(day) {
    if (!day || day === od.day) return;
    odFlush(); od.day = day; od.def = false; if (od.tab !== 'nl') od.tab = 'all'; od.loc = ''; od.at = ''; od.pop = ''; od.data = null; od.key = ''; od.gap = null; od.gapOf = null;
    odUrl(true); if (od.el && od.el.isConnected && od.el.querySelector('#odV')) { odDraw(); odLoad(); }
  }
  const odSetTab = t => { od.tab = t; od.pop = ''; if (t !== 'all') od.closed.clear(); odUrl(); odDraw(); };
  // Tải số của ngày (giữ bảng đang xem, ô đang gõ, vị trí cuộn).
  function odLoad() {
    const my = ++od.seq, el = od.el, req = { BranchId: Store.ctx.branch }; if (!od.def) req.MealDate = od.day;
    return Store.query('Order/GetDay', req).then(x => {
      if (my !== od.seq || APP.current !== 'crm-order' || !el.isConnected || !el.querySelector('#odV')) return;
      if (!x.ok || !x.data) { if (od.data) return odToast(x.message || 'Không tải được số mới', null, { bad: 1 }); el.querySelector('#odV').innerHTML = `<section class="ls">${odBar()}<div id="odErr">${failBox(x.message)}</div></section>`; odBindBar(el.querySelector('#odV')); return; }
      const d = x.data, sg = JSON.stringify({ ...d, now: 0 }); od.off = new Date(d.now) - Date.now();
      if (od.data && od.sig === sg && el.querySelector('.odn .gd')) { od.mark = odMark(); if (od.gap && !od.gapNew) odGap(od.data); return; } // số không đổi so với bản đang hiện → không vẽ lại
      od.sig = sg; od.data = d; od.day = U.day(d.mealDate); od.key = od.day + '|' + (Store.ctx.branch || ''); od.def = false; od.mark = odMark();
      (d.listWeekDay || []).forEach(w => { od.week[U.day(w.date)] = w; });
      odDraw();
    });
  }
  const odReload = () => odLoad();
  // Mốc giờ của ngày đang xem: đổi mốc (chốt tuần, 20:00, 00:00) → tự tải lại.
  const odMark = () => { const d = od.data; if (!d) return ''; const n = odNow(); return [d.weekLockAt, d.cutoffAt, d.closedAt].map(v => v && n >= +new Date(v) ? 1 : 0).join('') + odToday(); };
  function orderDay(el, f, params) {
    const perm = Store.perm(f.id), hp = Object.fromEntries(new URLSearchParams(location.hash.split('?')[1] || ''));
    if (!(params && params.keep)) {
      const had = od.day, dated = /^\d{4}-\d{2}-\d{2}$/.test(hp.date || '');
      od.def = !dated; od.day = dated ? hp.date : U.addDays(Store.ctx.date, 1);
      if (od.day !== had) { od.data = null; od.key = ''; od.gap = null; od.gapOf = null; }
      od.tab = hp.tab === 'nl' || OD_F.some(t => t[0] === hp.tab) ? hp.tab : 'all'; if (od.tab !== 'all') od.closed.clear();
      od.cus = (hp.customer || '').toLowerCase(); // Hồ sơ khách → "Tạo đơn"
      od.loc = /^[0-9a-f-]{36}$/i.test(hp.loc || '') ? hp.loc.toLowerCase() : ''; // DKT-3.2 (D-211 n)
      od.at = /^[0-9a-f-]{36}$/i.test(hp.at || '') ? hp.at.toLowerCase() : ''; if (od.at) { od.q = ''; od.tab = 'all'; }
    }
    if (od.key !== od.day + '|' + (Store.ctx.branch || '')) od.data = null;
    od.el = el; od.f = f; od.pop = ''; od.px = null;
    const canLock = perm.edit !== false && Store.canApprove && Store.canApprove('crm-order');
    el.innerHTML = APP.header(f, `${perm.add === false ? '' : '<button class="btn primary" id="odNew">+ Thêm đơn phát sinh</button>'}<button class="btn" id="odXls">Xuất Excel</button>${APP.materialGap ? '<button class="btn" id="odNl">Nguyên liệu của ngày</button>' : ''}<button class="btn" id="odWeek">Mở Kế hoạch tuần</button>${canLock ? '<button class="btn" id="odLock">Chốt đơn theo ngày</button>' : ''}`, { noNote: true, noSub: true }) + '<div id="odGap"></div><div class="odn" id="odV"></div>';
    odHead(el, false, () => { location.hash = APP.href('crm-order?mode=week&week=' + mondayOf(od.day)); });
    const g = s => el.querySelector(s);
    if (g('#odNew')) g('#odNew').onclick = () => odExtra(el, f);
    g('#odWeek').onclick = () => APP.go('crm-order-week?week=' + mondayOf(od.day));
    g('#odXls').onclick = () => odExport();
    if (g('#odNl')) g('#odNl').onclick = () => odSetTab('nl');
    if (g('#odLock')) g('#odLock').onclick = () => lockByDay(od.day);
    odWire(); odDraw(); odLoad();
  }
  let odWired = false;
  function odWire() {
    if (odWired) return; odWired = true;
    const on = () => od.el && od.el.isConnected && od.el.querySelector('#odV');
    document.addEventListener('click', e => { if (od.pop && on() && e.target.isConnected && !e.target.closest('.odn .ppw')) { od.pop = ''; odDraw(); } });
    document.addEventListener('keydown', e => { if (e.key === 'Escape' && od.pop && on()) { od.pop = ''; odDraw(); const b = od.el.querySelector('#odFb'); if (b) b.focus(); } });
    setInterval(() => { if (!on() || !od.data) return; odClock(); if (od.mark !== odMark()) { od.mark = odMark(); odFlush(); odLoad(); } }, 1000);
    addEventListener('hashchange', () => odFlush()); addEventListener('pagehide', () => odFlush()); document.addEventListener('visibilitychange', () => { if (document.hidden) odFlush(); });
    addEventListener('beforeunload', e => { if (od.wait || od.busy) { odFlush(); e.preventDefault(); e.returnValue = ''; } });
  }

  // ----- thanh ngày, đồng hồ -----
  function odBar() {
    const d = od.day, t = odToday(), mon = mondayOf(d), days = [...Array(7)].map((_, i) => U.addDays(mon, i)), rel = d === t ? 'Hôm nay' : d === U.addDays(t, 1) ? 'Ngày mai' : '', x = new Date(d + 'T00:00'), dl = x.getDate() + ' tháng ' + (x.getMonth() + 1) + (x.getFullYear() !== new Date(t + 'T00:00').getFullYear() ? ', ' + x.getFullYear() : '');
    return `<div class="dy"><span class="dtw"><button type="button" class="dt" id="odDt" title="Chọn ngày bất kỳ" aria-label="${rel || WDAY[odWd(d)]}, ${dl}. Chọn ngày khác"><b>${rel || WDAY[odWd(d)]}</b><span>${rel ? WDAY[odWd(d)] + ', ' : ''}${dl}</span></button><input type="date" id="odDate" value="${d}" tabindex="-1" aria-label="Chọn ngày ăn"></span>
      <div class="wk"><button type="button" class="ar" data-odw="-7" title="Tuần trước" aria-label="Tuần trước">${OI.go}</button><div class="ds" role="tablist" aria-label="Chọn ngày"><i class="pl"></i>${days.map(k => { const w = od.week[k], n = w ? Number(w.quantity) || 0 : null, no = w && w.noServe && !n, tx = no ? ', không phục vụ' : n ? ', ' + U.num(n) + ' suất' : w ? ', chưa có suất' : '';
        return `<button type="button" role="tab" tabindex="${k === d ? 0 : -1}" aria-selected="${k === d}" aria-label="${WDAY[odWd(k)]} ${odDm(k + 'T00:00')}${k === t ? ', hôm nay' : ''}${tx}" title="${WDAY[odWd(k)]} ${odDm(k + 'T00:00')}${tx}" class="${k === d ? 'on' : ''}${k < t || (w && !n) ? ' dm' : ''}${k === t ? ' td' : ''}" data-odd="${k}"><small>${TDAY[odWd(k)]}</small><b>${+k.slice(8)}</b></button>`; }).join('')}</div><button type="button" class="ar nx" data-odw="7" title="Tuần sau" aria-label="Tuần sau">${OI.go}</button></div><div class="ck" id="odCk"></div></div>`;
  }
  function odBindBar(box) {
    const di = box.querySelector('#odDate'); if (!di) return;
    box.querySelector('#odDt').onclick = () => { try { di.showPicker(); } catch (_) { di.focus(); di.click(); } };
    di.onchange = () => { if (di.value) odGo(di.value); };
    box.querySelectorAll('[data-odw]').forEach(b => b.onclick = () => { od.px = null; odGo(U.addDays(od.day, +b.dataset.odw)); });
    box.querySelectorAll('[data-odd]').forEach(b => b.onclick = () => { od.kd = 1; odGo(b.dataset.odd); });
    box.querySelector('.ds').onkeydown = e => { const k = { ArrowLeft: -1, ArrowRight: 1 }[e.key]; if (!k) return; e.preventDefault(); od.kd = 1; odGo(U.addDays(od.day, k)); };
    odPill(box, od); odClock();
  }
  const odSpan = ms => { const s = Math.max(0, Math.floor(ms / 1000)), h = Math.floor(s / 3600), m = Math.floor(s % 3600 / 60); return h ? `${h} giờ ${String(m).padStart(2, '0')} phút` : `${m} phút`; };
  function odClock() {
    const e = od.el && od.el.querySelector('#odCk'), d = od.data; if (!e) return;
    if (!d) { e.className = 'ck'; e.innerHTML = ''; e.dataset.h = ''; return; }
    const n = odNow(), t = odToday(), cut = +new Date(d.cutoffAt), end = +new Date(d.closedAt), w = od.week[od.day], edit = Store.perm('crm-order').edit !== false;
    const ring = (p, c) => `<svg class="rg ${c}" viewBox="0 0 36 36" aria-hidden="true"><circle cx="18" cy="18" r="14.5"/><circle cx="18" cy="18" r="14.5" pathLength="100" stroke-dasharray="${Math.max(1, Math.min(100, p * 100)).toFixed(1)} 100" transform="rotate(-90 18 18)"/></svg>`;
    let h, c = '';
    if (w && w.noServe && !Number(d.totalQuantity)) h = `${OI.clock}<div><b>Không phục vụ</b></div>`;
    else if (d.dayState === 'DELIVERED') h = `${OI.ok}<div><b>Đã giao</b><span>Chỉ xem</span></div>`;
    else if (od.day < t) h = `${OI.lock}<div><b>Đã qua ngày ăn</b><span>Chỉ xem</span></div>`;
    else if (n >= end) h = `${OI.lock}<div><b>Đã khóa số</b><span>Cần thêm suất: Thêm đơn phát sinh</span></div>`;
    else if (n >= cut) { c = 'or'; h = ring((end - n) / Math.max(1, end - cut), 'or') + `<div><b>Đã chốt, sửa phải duyệt</b><span>Còn ${odSpan(end - n)} để gửi duyệt</span></div>`; }
    else if (!d.weekLocked) { const at = d.weekLockAt; h = `${OI.lock}<div><b>Tuần chưa chốt</b><span>${at ? `Chốt ${odHm(at)} ${WDAY[new Date(at).getDay()]} ${odDm(at)}` : ''}</span></div>${edit ? '<button type="button" class="btn sm" data-odplan>Sửa ở Kế hoạch tuần</button>' : ''}`; c = 'wp'; }
    else if (cut - n > 86400e3 || odIso(cut) !== t) h = `${OI.clock}<div><b>Đang mở</b><span>Chốt ${odHm(cut)} ${WDAY[new Date(cut).getDay()]} ${odDm(cut)}</span></div>`;
    else { const l = Math.floor((cut - n) / 1000), hot = l < 1800; c = hot ? 'or' : 'gr2'; h = ring(l / 43200, c) + `<div><b>${hot ? `Còn ${Math.floor(l / 60)}:${String(l % 60).padStart(2, '0')}` : 'Còn ' + odSpan(cut - n)}</b><span>Chốt ${odHm(cut)} hôm nay</span></div>`; }
    if (d.dayState === 'OVERDUE' && od.day >= t) h = h.replace('</div>', `<span class="ovd">Quá giờ chốt, còn ${U.num(d.unlockedCount || 0)} đơn chưa chốt</span></div>`);
    if (e.dataset.h !== h) { e.className = 'ck ' + c; e.innerHTML = h; e.dataset.h = h; const b = e.querySelector('[data-odplan]'); if (b) b.onclick = () => { location.hash = APP.href('crm-order-week?week=' + mondayOf(od.day)); }; }
  }

  // ----- bảng -----
  const odMn = (o, v) => { if (o.noDish) return `<span class="mn nd">Chưa có món${v != null ? ` <b>${U.num(v)}</b>` : ''}</span>`;
    const nm = o.mainName || o.optionName || o.setName || 'Lựa chọn ' + o.optionNo, tip = [o.optionName || (o.isDefault ? 'Menu chính' : 'Lựa chọn ' + o.optionNo), o.dishText].filter(Boolean).join(': ') + (o.otherMenu ? '. Khác thực đơn chính' : '') + (o.fcPct != null ? `. FC ${U.num(o.fcPct, 0)} %${o.fcOver ? ', vượt mức' : ''}` : '');
    return `<span class="mn${o.otherMenu ? ' ot' : ''}" title="${esc(tip)}">${esc(nm)}${v != null ? ` <b>${U.num(v)}</b>` : ''}</span>`; };
  function odCell(c, r, m, ctx) {
    const x = odMealOf(r, m), v = odQty(r, m), nm = OD_MEAL[m] || m, none = !r.orderId;
    if (!x) return '<span class="no">–</span>';
    const pt = esc(r.locationName || ''), miss = none && odSt(r) === 'none' && !v;
    let n;
    if (ctx.edit && r.editable && x.contractMealId && ctx.win === 'FREE') n = `<input class="qi${miss ? ' mi' : ''}" inputmode="numeric" autocomplete="off" value="${v || ''}" placeholder="${none ? '' : 0}" data-odq="${esc(odKey(r))}|${m}" aria-label="${nm}, ${pt}, ${esc(c.customerName || '')}${none ? ', chưa có số' : ''}">`;
    else if (ctx.edit && ctx.locked && ctx.win !== 'CLOSED' && r.status !== 'Cancelled' && odSt(r) !== 'appr' && r.progress < 4 && (r.orderId ? v > 0 || r.source !== 'EXTRA' : ctx.add)) n = `<button type="button" class="qi qb${miss || (none && !v) ? ' mi' : ''}" data-odch="${esc(odKey(r))}" title="${none ? 'Chưa có số, bấm để nhập' : 'Bấm để đổi số'}" aria-label="${none ? 'Nhập số' : 'Đổi số'} ${nm}, ${pt}${v ? ', đang ' + U.num(v) + ' suất' : ''}">${v ? U.num(v) : ''}</button>`;
    else { if (!v && !miss) return '<span class="no">–</span>'; n = `<span class="pv${odSt(r) === 'wait' ? ' uw' : ''}"${odSt(r) === 'wait' ? ' title="Chưa xác nhận"' : ''}>${v ? U.num(v) : '–'}</span>`; }
    const ops = (x.listOption || []).filter(o => none || Number(o.quantity)), many = ops.length > 1;
    return n + `<div class="ml">${ops.map(o => odMn(o, many ? o.quantity : null)).join('')}${none && x.suggestion ? `<span class="lw">Gợi ý ${U.num(x.suggestion)}</span>` : none && x.lastWeek ? `<span class="lw">Tuần trước ${U.num(x.lastWeek)}</span>` : ''}</div>`;
  }
  function odState(r, ctx) {
    const s = odSt(r), ap = odHas(r, 'PENDING_APPROVAL'), out = [], pl = (r.listPending || []).filter(p => Number(p.oldQuantity) !== Number(p.newQuantity));
    const nn = odHas(r, 'NO_NUMBER');
    if (s === 'cancel') out.push('<span class="st">Đã hủy</span>');
    else if (s === 'none') out.push(`<span class="st r" title="${esc(r.weekStateText || '')}">Chưa có số</span>${/đã nhắc/.test(nn.label) ? '<span class="st sx">Đã nhắc 18:00</span>' : ''}`);
    else if (s === 'gone') out.push(`<span class="st">${/đã hủy/.test((nn || {}).label || '') ? 'Đơn cũ đã hủy' : 'Không có đơn'}</span>`);
    else if (s === 'appr') {
      out.push(`<span class="st b" title="${esc(ap.label)}">Chờ duyệt${pl.length ? ' ' + pl.map(p => `${odLow(OD_MEAL[p.mealType] || p.mealType)} ${U.num(p.oldQuantity)} → ${U.num(p.newQuantity)}`).join(', ') : /Thêm đơn/.test(ap.label) ? ' thêm đơn' : ''}</span>`);
      if (ap.action === 'APPROVE' && ap.approvalRequestId && Store.canApprove && Store.canApprove('crm-order')) out.push(`<button type="button" class="btn sm primary" data-odap="${esc(ap.approvalRequestId)}" data-odlbl="${esc(r.locationName || '')}" aria-label="Duyệt ${esc(r.locationName || '')}">Duyệt</button>`);
      else if (/người gửi/.test(ap.label)) out.push('<span class="st sx">Bạn gửi, người khác duyệt</span>');
    } else if (s === 'wait') {
      const cf = od.wait && od.wait.ids.includes(r.orderId);
      out.push(cf ? '<span class="st">Đang xác nhận…</span>' : '<span class="st w">Chưa xác nhận</span>');
      if (!cf && ctx.edit && ctx.locked && (odHas(r, 'UNCONFIRMED') || {}).action === 'CONFIRM') out.push(`<button type="button" class="btn sm" data-odok="${esc(r.orderId)}" aria-label="Xác nhận ${esc(r.locationName || '')}">Xác nhận</button>`);
    } else out.push(`<span class="st${s === 'done' ? ' g' : ''}">${r.progress === 1 ? 'Đã xác nhận' : r.progress === 2 ? 'Đã chốt' : r.progress === 3 ? 'Đang nấu' : r.progress === 5 ? 'Đã đối soát' : 'Đã giao'}</span>`);
    if (s !== 'cancel') {
      if (odHas(r, 'NO_DISH')) out.push(`<span class="st r">${esc(odHas(r, 'NO_DISH').label)}</span>`);
      if (odHas(r, 'APPROVAL_EXPIRED')) out.push('<span class="st w">Hết hạn duyệt</span>');
      if (odHas(r, 'BOT_REFUSED')) out.push('<span class="st r">Bot đã từ chối</span>');
      if (odHas(r, 'FC_OVER')) out.push(`<span class="st sx" title="${esc(odHas(r, 'FC_OVER').label)}: giá nguyên liệu cao so với giá khách trả">Vượt FC</span>`);
    }
    return out.join('');
  }
  function odRow(c, r, sub, ctx) {
    const nm = esc(r.locationName || r.locationCode || ''), cn = esc(c.customerName || ''), t = odTot(r), dv = odHas(r, 'DEVIATION'), pct = dv && r.lastWeek ? Math.round((t - r.lastWeek) / r.lastWeek * 100) : 0;
    const real = r.deliveryLocationId && !/^0{8}-/.test(r.deliveryLocationId);
    const menu = ctx.edit && ctx.locked && ctx.win === 'FREE' && (r.orderId ? r.status !== 'Cancelled' && r.source !== 'EXTRA' && r.progress < 3 : odSt(r) === 'none') && real && APP.owMenuDialog;
    return `<div class="rw${sub ? ' sub' : ''}${r.status === 'Cancelled' ? ' cx' : ''}" data-odr="${esc(odKey(r))}" data-loc="${esc(String(r.deliveryLocationId || '').toLowerCase())}"><div class="nb"><button type="button" class="nm" data-odo="${esc(odKey(r))}" title="${cn}, ${nm}${r.orderNumber ? '. Đơn ' + esc(r.orderNumber) : ''}${r.extraReason ? ', ' + esc(r.extraReason) : ''}. ${r.orderId ? 'Mở chi tiết đơn' : 'Chưa có đơn'}" aria-label="Xem ${nm}, ${cn}"><b>${sub ? nm : cn}</b>${sub ? '' : `<span>${nm}</span>`}${r.source === 'EXTRA' ? '<span class="xt">Đơn phát sinh</span>' : ''}</button><span class="ics">${menu ? `<button type="button" class="ii" data-odmk="${esc(odKey(r))}" title="Đổi menu" aria-label="Đổi menu ${nm}">${OI.mn}</button>` : ''}${real ? `<button type="button" class="ii" data-odwk="${esc(r.deliveryLocationId)}" title="Xem cả tuần" aria-label="Xem cả tuần ${nm}">${OI.cal}</button>` : ''}</span></div>${odMeals().map(m => { const h = odCell(c, r, m, ctx); return `<div class="c${h.includes('class="no"') ? ' z' : ''}" data-l="${OD_MEAL[m] || esc(m)}">${h}</div>`; }).join('')}<div class="c t" data-l="Tổng"><span class="pv">${t ? U.num(t) : '–'}</span>${pct ? `<span class="dv">${pct > 0 ? 'Tăng' : 'Giảm'} ${Math.abs(pct)} % so tuần trước</span>` : ''}</div><div class="s">${odState(r, ctx)}</div><button type="button" class="gx" data-odo="${esc(odKey(r))}" title="${r.orderId ? 'Chi tiết đơn' : 'Chưa có đơn'}" aria-label="${r.orderId ? 'Mở chi tiết đơn' : 'Chưa có đơn,'} ${nm}">${OI.go}</button></div>`;
  }
  // Lọc Khác thực đơn chính: mọi số tổng chỉ còn suất khác thực đơn (D-227 l, D-233 h).
  const odPart = (r, m) => od.tab !== 'other' ? odQty(r, m) : ((odMealOf(r, m) || {}).listOption || []).filter(o => o.otherMenu).reduce((a, o) => a + Number(o.quantity || 0), 0);
  function odSum(title, rows, o) {
    const rs = rows.filter(r => r.status !== 'Cancelled' || od.tab === 'cancel'), all = odMeals().map(m => rs.reduce((a, r) => a + odPart(r, m), 0)), T = all.reduce((a, b) => a + b, 0);
    const split = m => { const g = new Map(); rs.forEach(r => ((odMealOf(r, m) || {}).listOption || []).forEach(x => { const q = Number(x.quantity) || 0; if (!q || (od.tab === 'other' && !x.otherMenu)) return; const k = [x.noDish ? '-' : x.mainName || x.optionName || x.setName || x.optionNo, !!x.otherMenu].join('|'), y = g.get(k); if (y) y.q += q; else g.set(k, { x, q }); }));
      return [...g.values()].sort((a, b) => !!a.x.otherMenu - !!b.x.otherMenu || a.x.optionNo - b.x.optionNo || b.q - a.q).map(y => odMn(y.x, y.q)).join(''); };
    return `<div class="rw ${o.c}"><div class="nm0"${o.tip ? ` title="${esc(o.tip)}"` : ''}>${title}</div>${odMeals().map((m, i) => `<div class="c${all[i] ? '' : ' z'}" data-l="${OD_MEAL[m] || esc(m)}"><span class="pv">${all[i] ? U.num(all[i]) : '–'}</span>${o.m ? `<div class="ml">${split(m)}</div>` : ''}</div>`).join('')}<div class="c t" data-l="Tổng"><span class="pv">${T ? U.num(T) : '–'}</span></div><div class="s">${o.s || ''}</div><span></span></div>`;
  }
  function odGap(d, first) {
    const el = od.el, day = od.day, MG = APP.materialGap; if (!MG) return; od.gapNew = true;
    MG.load(day, day, !first).then(x => { od.gapNew = false; if (od.gapOf !== d || od.day !== day || APP.current !== 'crm-order' || !el.isConnected) return; od.gap = x; if (od.tab === 'nl') odDraw(); else odBand(); });
  }
  // Số thiếu ở ⋯ và dải báo thiếu nguyên liệu (không đụng bảng đơn).
  function odBand() {
    const el = od.el, MG = APP.materialGap, h1 = el.querySelector('#odNl'), gb = el.querySelector('#odGap'); if (!MG) return;
    if (h1) h1.innerHTML = 'Nguyên liệu của ngày' + (od.gap ? MG.tabLabel(od.gap) : '');
    if (gb && od.data) { gb.innerHTML = od.tab !== 'nl' && od.gap && (od.gap.error || od.gap.shortCount || od.gap.pendingCount || od.gap.lateShortCount) ? MG.band(od.gap, od.gap.shortCount ? `Phải gửi NCC trước ${od.gap.cutoffTime || '20:00'} ngày hôm trước.` : '') : ''; MG.bind(gb, od.gap, odDraw, () => odSetTab('nl')); }
  }
  function odDraw() {
    const el = od.el, f = od.f, box = el && el.querySelector('#odV'); if (!box) return;
    const d = od.data, MG = APP.materialGap, perm = Store.perm('crm-order');
    // Giữ ô đang gõ, con trỏ, vị trí cuộn khi vẽ lại.
    const ae = document.activeElement, fk = box.contains(ae) && ae.dataset ? { q: ae.dataset.odq, dirty: ae.value !== ae.defaultValue, caret: ae.dataset.caret, sel: ae.dataset.sel, v: ae.value, a: ae.selectionStart, b: ae.selectionEnd, id: ae.id, g: ae.dataset.odg, ds: !!ae.dataset.odd } : null, sy = window.scrollY;
    od.drawing = true;
    try {
      if (MG && d) {
        if (od.gapOf !== d) {
          const first = !od.gapOf; od.gapOf = d; odGap(d, first);
        }
        odBand();
      } else { const gb = el.querySelector('#odGap'); if (gb && !d) gb.innerHTML = ''; }
      if (!d) { box.innerHTML = `<section class="ls">${odBar()}<div class="em" role="status">Đang tải…</div></section>`; odBindBar(box); if (od.kd) { od.kd = 0; const b = box.querySelector('.ds .on'); if (b) b.focus({ preventScroll: true }); } return; }
      if (od.tab === 'nl' && MG) { box.innerHTML = `<section class="ls">${odBar()}<div class="tlb"><b>Nguyên liệu của ngày</b><span class="gr"></span><button type="button" class="btn" id="odBack">Danh sách đơn</button></div><div class="nlb">${MG.table(od.gap)}</div></section>`; odBindBar(box); MG.bind(box.querySelector('.nlb'), od.gap, odDraw); box.querySelector('#odBack').onclick = () => odSetTab('all'); return; }
      const ctx = { edit: perm.edit !== false, add: perm.add !== false, win: d.changeWindow || 'FREE', locked: !!d.weekLocked };
      const list = odRows(), rows = list.flatMap(x => x.rows), every = (d.listCustomer || []).flatMap(c => c.listRow.filter(r => odPass(c, r, 1)).map(r => r));
      // ‹ n / N › của trang chi tiết đơn: các đơn đang hiện theo lọc (D-178 f).
      UI._nav = UI._nav || {}; UI._nav['crm-order'] = rows.filter(r => r.orderId).map(r => r.orderId);
      const FO = OD_F.map(t => [t[0], t[1], every.filter(t[2]).length]).filter(x => x[0] === 'all' || x[2] || x[0] === od.tab), cur = odF(), on = od.tab !== 'all';
      const cfm = od.tab === 'wait' && ctx.edit && ctx.locked ? rows.filter(r => (odHas(r, 'UNCONFIRMED') || {}).action === 'CONFIRM' && !(od.wait && od.wait.ids.includes(r.orderId))) : [];
      const multi = list.filter(x => x.rows.length > 1 || x.c.pointCount > 1), anyCl = list.some(x => od.closed.has(x.c.customerId)), pts = new Set(rows.map(r => r.deliveryLocationId)).size;
      const chip = od.loc ? '1 điểm giao' : od.cus ? ((d.listCustomer || []).find(c => String(c.customerId).toLowerCase() === od.cus) || {}).customerName || '1 khách hàng' : '';
      const tipTot = `${U.num(d.pointsWithOrder)}/${U.num(d.pointCount)} điểm có đơn · ${U.money(d.totalAmount)} chưa VAT · ${d.lastWeekDeviationPct == null ? 'tuần trước chưa có đơn' : 'so tuần trước ' + (d.lastWeekDeviationPct > 0 ? '+' : '') + U.num(d.lastWeekDeviationPct, 1) + ' %'}`;
      const filt = on || od.q || od.cus || od.loc;
      box.innerHTML = `<section class="ls">${odBar()}<div class="tlb"><label class="sr">${OI.se}<input id="odQ" placeholder="Tìm khách, điểm giao" value="${esc(od.q)}" aria-label="Tìm khách, điểm giao, số đơn"></label>${chip ? `<button type="button" class="btn act" id="odLocX" title="Bấm để xem tất cả" aria-label="Bỏ lọc ${esc(chip)}">${esc(chip)} ✕</button>` : ''}<span class="ppw"><button type="button" class="btn${on ? ' act' : ''}" id="odFb" aria-haspopup="true" aria-expanded="${od.pop === 'f'}">Tình trạng${on ? ': ' + cur[1] : ''} ▾</button>${od.pop === 'f' ? `<span class="pp">${FO.map(x => `<button type="button" data-odt="${x[0]}" class="${od.tab === x[0] ? 'on' : ''}" aria-pressed="${od.tab === x[0]}">${x[1]}<i>${U.num(x[2])}</i></button>`).join('')}</span>` : ''}</span>${cfm.length > 1 ? `<button type="button" class="btn primary" id="odCfAll">Xác nhận cả ${U.num(cfm.length)} đơn</button>` : ''}<span class="gr"></span>${list.length > 1 ? `<button type="button" class="lk" id="odAll">${anyCl ? 'Mở tất cả' : 'Thu gọn tất cả'}</button>` : ''}<span class="rs"><span class="mn ot">Chữ cam</span>: khác thực đơn chính<i></i>${U.num(pts)} điểm giao</span></div>
      <div class="gd"><div class="rw th"><span>Khách hàng, điểm giao</span>${odMeals().map(m => `<span class="c">${OD_MEAL[m] || esc(m)}</span>`).join('')}<span class="c t">Tổng</span><span class="s">Tình trạng</span><span></span></div>
      ${rows.length ? odSum(od.tab === 'other' ? '<b>Tổng khác thực đơn chính</b>' : filt ? '<b>Tổng đang lọc</b>' : '<b>Tổng cả ngày</b>', rows, { c: 'ft', m: 1, tip: filt ? '' : tipTot }) + list.map(({ c, rows: rs }) => { const cl = od.closed.has(c.customerId); if (cl || rs.length > 1 || c.pointCount > 1) { const wa = new Set(rs.filter(odNeed).map(r => r.deliveryLocationId)).size;
        return odSum(`<button type="button" class="gt" data-odg="${esc(c.customerId)}" aria-expanded="${!cl}">${OI.go}<div title="${esc(c.customerName || '')}"><b>${esc(c.customerName || '')}</b> <span>${U.num(new Set(rs.map(r => r.deliveryLocationId)).size)} điểm giao</span></div></button>`, rs, { c: 'gp', s: cl && wa ? `<span class="st w">${U.num(wa)} điểm chưa xong</span>` : '' }) + (cl ? '' : rs.map(r => odRow(c, r, 1, ctx)).join('')); } return odRow(c, rs[0], 0, ctx); }).join('') : `<p class="em">${filt ? 'Không có điểm giao nào khớp.' : 'Không có khách có hợp đồng hiệu lực cho ngày này.'}</p>`}
      </div></section>`;
      void multi; odBindBar(box); odBind(el, f, box, d, ctx, cfm);
      if (od.kd) { od.kd = 0; const b = box.querySelector('.ds .on'); if (b) b.focus({ preventScroll: true }); }
      else if (fk) { const n = fk.ds ? box.querySelector('.ds .on') : fk.q ? box.querySelector(`[data-odq="${CSS.escape(fk.q)}"]`) : fk.g ? box.querySelector(`[data-odg="${CSS.escape(fk.g)}"]`) : fk.id ? box.querySelector('#' + CSS.escape(fk.id)) : null; if (n) { n.focus({ preventScroll: true }); if (fk.q && n.tagName === 'INPUT') { if (fk.sel) n.dataset.sel = fk.sel; if (fk.caret) n.dataset.caret = fk.caret; if (fk.dirty) n.value = fk.v; } /* ô chưa gõ: giữ số mới từ máy chủ, không trả lại số cũ */ if (fk.q && !fk.dirty && !fk.caret) n.select(); else if (fk.v !== undefined && n.tagName === 'INPUT' && n.type !== 'date') { try { n.setSelectionRange(fk.a, fk.b); } catch (_) { } } } }
    } finally { od.drawing = false; }
    if (sy && Math.abs(window.scrollY - sy) > 1) window.scrollTo(0, sy);
    if (od.at) { const n = box.querySelector(`[data-loc="${CSS.escape(od.at)}"]`); if (!n) { const own = (d.listCustomer || []).find(c => c.listRow.some(r => String(r.deliveryLocationId).toLowerCase() === od.at)); if (own && od.closed.delete(own.customerId)) return odDraw(); } od.at = ''; if (n) { n.classList.add('fl'); n.scrollIntoView({ block: 'center', behavior: 'instant' }); const b = n.querySelector('.nm'); if (b) b.focus({ preventScroll: true }); } }
  }
  function odBind(el, f, box, d, ctx, cfm) {
    const g = s => box.querySelector(s), all = (s, fn) => box.querySelectorAll(s).forEach(b => b.onclick = e => { e.stopPropagation(); fn(b); });
    g('#odQ').oninput = e => { od.q = e.target.value; if (od.q) od.closed.clear(); clearTimeout(od.tq); od.tq = setTimeout(odDraw, 150); };
    if (g('#odLocX')) g('#odLocX').onclick = () => { od.loc = ''; od.cus = ''; odUrl(); odDraw(); };
    g('#odFb').onclick = e => { e.stopPropagation(); od.pop = od.pop ? '' : 'f'; odDraw(); if (od.pop) { const b = el.querySelector('.odn .pp .on'); if (b) b.focus({ preventScroll: true }); } };
    all('[data-odt]', b => { odSetTab(b.dataset.odt); const n = el.querySelector('#odFb'); if (n) n.focus({ preventScroll: true }); });
    if (g('#odCfAll')) g('#odCfAll').onclick = () => odConfirm(cfm);
    if (g('#odAll')) g('#odAll').onclick = () => { if (odRows().some(x => od.closed.has(x.c.customerId))) od.closed.clear(); else odRows().forEach(x => od.closed.add(x.c.customerId)); odDraw(); };
    all('[data-odg]', b => { const k = b.dataset.odg; od.closed.has(k) ? od.closed.delete(k) : od.closed.add(k); odDraw(); });
    all('[data-odo]', b => { const { r } = odFind(b.dataset.odo); if (r && r.orderId) { odFlush(); return APP.openDetail('Order', r.orderId, f); } odToast(ctx.edit && ctx.locked && ctx.win === 'FREE' ? 'Điểm chưa có đơn: gõ số vào ô, hoặc mở Kế hoạch tuần.' : 'Điểm chưa có đơn của ngày này.'); });
    all('[data-odwk]', b => { location.hash = APP.href(`crm-order-week?week=${mondayOf(od.day)}&loc=${b.dataset.odwk}`); });
    // YCD-5 (D-230 k – q): hộp Đổi menu dùng chung với Kế hoạch tuần; tắt Kế hoạch tuần → màn tuần cũ.
    all('[data-odmk]', b => { const { c, r } = odFind(b.dataset.odmk); if (!r) return; if (!APP.weekPlanOn()) { location.hash = APP.href(`crm-order-week?week=${mondayOf(od.day)}&loc=${r.deliveryLocationId}`); return; }
      APP.owMenuDialog(mondayOf(od.day), c.customerId, { meal: ((r.listMeal || [])[0] || {}).mealType || undefined, day: { [od.day]: '' }, only: r.deliveryLocationId }, odReload); });
    all('[data-odch]', b => { const { c, r } = odFind(b.dataset.odch); if (r) odChange(c, r); });
    // APR-SELF-1: Duyệt / Từ chối ngay trên dòng (ApprovalRequest/Decide – máy chủ kiểm quyền + người gửi không tự duyệt).
    all('[data-odap]', b => UI.modal({ title: 'Phê duyệt đơn' + (b.dataset.odlbl ? ' · ' + esc(b.dataset.odlbl) : ''), size: 'sm',
      body: `<div class="field"><label>Ý kiến phê duyệt</label><textarea class="input" id="odApN" rows="3" placeholder="Bắt buộc khi từ chối"></textarea></div>`,
      foot: '<button class="btn" data-close>Đóng</button><button class="btn danger" id="odApNo">Từ chối</button><button class="btn primary" id="odApOk">Duyệt</button>',
      onMount: (m, close) => {
        const go = ok => { const note = m.querySelector('#odApN').value.trim(); if (!ok && !note) return UI.toast('Nhập lý do từ chối', 'warn');
          Store.act('ApprovalRequest/Decide', { form: { Id: b.dataset.odap, Approve: ok, Note: note || null }, tables: ['Order', 'OrderLine', 'ApprovalRequest'] })
            .then(x => { if (!x.ok) return; close(); UI.toast(ok ? 'Đã duyệt' : 'Đã từ chối', ok ? 'ok' : 'warn'); bust(); odReload(); }); };
        m.querySelector('#odApOk').onclick = () => go(true); m.querySelector('#odApNo').onclick = () => go(false);
      } }));
    all('[data-odok]', b => { const { r } = odFind(b.dataset.odok); if (r) odConfirm([r]); });
    box.querySelectorAll('[data-odq]').forEach(x => {
      x.onfocus = () => { if (!od.drawing) x.select(); };
      x.onclick = () => { if (!x.dataset.sel) { x.dataset.sel = '1'; x.select(); } else x.dataset.caret = '1'; }; // bấm chuột lần đầu: nhả chuột làm mất vùng chọn → chọn lại cả số, gõ là thay, không chèn thêm
      // Ô chưa sửa và người dùng chưa tự đặt con trỏ (bấm lần hai, phím mũi tên): chữ đầu tiên luôn thay cả số, kể cả khi bảng vừa vẽ lại.
      const whole = () => !x.dataset.caret && x.value === x.defaultValue && !(x.selectionStart === 0 && x.selectionEnd === x.value.length);
      x.addEventListener('beforeinput', e => { if (e.inputType !== 'insertText' || !e.data || !whole()) return; e.preventDefault(); x.dataset.caret = '1'; x.value = e.data; x.setSelectionRange(x.value.length, x.value.length); });
      x.oninput = () => { x.dataset.caret = '1'; };
      x.onkeydown = e => {
        if (/^(Arrow(Left|Right)|Home|End)$/.test(e.key)) x.dataset.caret = '1';
        if (e.key === 'Enter') { e.preventDefault(); const m = x.dataset.odq.split('|')[1], a = [...box.querySelectorAll('[data-odq]')].filter(y => y.dataset.odq.endsWith('|' + m)), k = (a[a.indexOf(x) + 1] || {}).dataset; const nk = k && k.odq; odCommit(x); const z = nk && el.querySelector(`[data-odq="${CSS.escape(nk)}"]`); if (z) { z.focus(); z.select(); } else { const s = el.querySelector(`[data-odq="${CSS.escape(x.dataset.odq)}"]`); if (s) s.blur(); } }
        if (e.key === 'Escape') { x.value = x.defaultValue; delete x.dataset.caret; delete x.dataset.sel; x.select(); }
      };
      x.onblur = () => { delete x.dataset.sel; delete x.dataset.caret; if (!od.drawing && x.isConnected) odCommit(x); };
    });
  }
  const odChange = (c, r) => APP.orderChange(r.orderId
    ? { title: (c.customerName || '') + ' · ' + (r.locationName || ''), mealDate: od.data.mealDate, orderIds: [r.orderId], onDone: odReload }
    : { title: (c.customerName || '') + ' · ' + (r.locationName || ''), mealDate: od.data.mealDate, customerId: c.customerId, locationId: r.deliveryLocationId, suggestion: r.suggestion, changeWindow: od.data.changeWindow, onDone: odReload, onExtra: () => odExtra(od.el, od.f, { customerId: c.customerId, locationId: r.deliveryLocationId }) });

  // ----- lưu số tại ô (D-233 d) -----
  function odCommit(x) {
    const [key, m] = x.dataset.odq.split('|'), { c, r } = odFind(key); if (!r) return;
    const raw = x.value.trim(), cur = odQty(r, m); if (raw === x.defaultValue) return;
    if (raw && !/^(\d{1,3}([.\s]\d{3})+|\d+)$/.test(raw)) { x.value = x.defaultValue; return odToast('Số suất phải là số nguyên từ 0 trở lên. Chưa lưu.', null, { bad: 1 }); }
    const v = Number(raw.replace(/[.\s]/g, '')) || 0; if (v === cur) { x.value = x.defaultValue; return; }
    const pk = r.deliveryLocationId + '|' + m, loc = r.deliveryLocationId, name = r.locationName || c.customerName || '', day = od.day;
    const queued = od.pend[pk] !== undefined; od.pend[pk] = v; od.busy++; odDraw();
    od.chain = od.chain.then(() => odSave(day, loc, m, v, name, queued)).catch(() => { }).then(() => { od.busy--; if (od.pend[pk] === v) delete od.pend[pk]; if (!od.busy) od.pend = {}; odDraw(); });
  }
  const odRowAt = loc => { for (const c of (od.data && od.data.listCustomer) || []) { const r = c.listRow.find(x => x.deliveryLocationId === loc && x.source !== 'EXTRA' && x.status !== 'Cancelled') || c.listRow.find(x => x.deliveryLocationId === loc && !x.orderId); if (r) return { c, r }; } return {}; };
  async function odSave(day, loc, m, v, name, queued) {
    if (od.day !== day || !od.data) return odToast(`Chưa lưu ${name}: đã chuyển sang ngày khác.`, null, { bad: 1 });
    const { c, r } = odRowAt(loc), x = r && odMealOf(r, m); if (!x || !x.contractMealId) return odToast(`Chưa lưu ${name}: bảng vừa đổi, xem lại số.`, null, { bad: 1 });
    const old = Number(x.quantity) || 0, nm = odLow(OD_MEAL[m] || m); if (v === old) return;
    const res = await Store.act('Order/SaveDayMeal', { json: { deliveryLocationId: loc, mealDate: day, contractMealId: x.contractMealId, quantity: v, oldQuantity: old, listSeen: r.orderId ? (x.listOption || []).filter(o => Number(o.quantity)).map(o => ({ optionNo: o.optionNo, quantity: o.quantity })) : null }, tables: ORDER_T, quiet: true });
    const s = res.data || {}; bust(); if (od.day === day) await odLoad();
    const at = `${name}, ${nm}`;
    if (!res.ok) {
      odToast(`Chưa lưu ${at}. ${res.message || 'Không kết nối được máy chủ.'}`, null, { bad: 1 });
      if (s.code === 'AFTER_CUTOFF' && od.day === day) { const y = odRowAt(loc); if (y.r) odChange(y.c, y.r); }
      return;
    }
    if (s.approvalRequested) return odToast(`Đã gửi duyệt ${at}: ${U.num(old)} → ${U.num(v)} suất. Chưa ghi số mới.${(s.listWarning || []).length ? ' ' + s.listWarning.join(' ') : ''}`, null, { ms: 7000 });
    const undo = s.undoId ? () => odUndo(s.undoId, at) : null, oth = Number(s.suggestedOther) ? ` Các bữa khác lấy theo số gợi ý: ${U.num(s.suggestedOther)} suất.` : '', w = (s.listWarning || []).join(' ');
    void c; odToast(w ? `${at}: ${U.num(old)} → ${U.num(s.quantity)} suất. Lưu ý: ${w}${oth}` : `Đã lưu ${at}: ${U.num(old)} → ${U.num(s.quantity)} suất.${oth}`, undo);
  }
  function odUndo(id, at) {
    od.busy++;
    od.chain = od.chain.then(async () => { const r = await Store.act('Order/UndoDayMeal', { json: { undoId: id }, tables: ORDER_T, quiet: true }); bust(); await odLoad(); odToast(r.ok ? `Đã hoàn tác ${at}: ${U.num((r.data || {}).quantity)} suất` : r.message || 'Không hoàn tác được', null, { bad: !r.ok }); }).catch(() => { }).then(() => { od.busy--; });
  }
  // ----- xác nhận đơn: chờ 6 giây cho Hoàn tác rồi mới gửi (trạng thái đơn không có bước lùi); rời màn, đổi ngày hoặc sát giờ chốt thì gửi ngay. -----
  function odConfirm(rows) {
    if (!rows.length) return;
    odFlush();
    const w = { ids: rows.map(r => r.orderId), rows, day: od.day }, tot = rows.reduce((a, r) => a + (Number(r.total) || 0), 0), one = rows.length === 1, left = +new Date(od.data.cutoffAt) - odNow();
    od.wait = w; odDraw();
    if (left < 30000) return odFlush();
    const e = odToast(one ? `Xác nhận ${rows[0].locationName || rows[0].orderNumber}, ${U.num(tot)} suất` : `Xác nhận ${U.num(rows.length)} đơn, ${U.num(tot)} suất`, () => { clearTimeout(w.t); if (od.wait === w) od.wait = null; odDraw(); odToast('Đã hoàn tác, đơn vẫn chưa xác nhận'); }, { ms: 6500 });
    w.e = e; w.t = setTimeout(() => { if (od.wait === w) odFlush(); }, 6000);
  }
  function odFlush() {
    const w = od.wait; if (!w) return; od.wait = null; clearTimeout(w.t); if (w.e) w.e.remove(); od.busy++;
    od.chain = od.chain.then(async () => {
      let ok = 0; const errs = [], warn = [];
      for (const r of w.rows) {
        const x = await Store.act('Order/Confirm', { form: { Id: r.orderId }, tables: ORDER_T, quiet: true });
        if (x.ok) { ok++; ((x.data || {}).listWarning || []).forEach(m => warn.push((r.locationName || r.orderNumber || '') + ': ' + m)); } else errs.push((r.orderNumber || '') + ' · ' + (r.locationName || '') + ': ' + (x.message || 'không xác nhận được'));
      }
      bust();
      if (ok) odToast((w.rows.length === 1 ? `Đã xác nhận ${w.rows[0].locationName || w.rows[0].orderNumber}, ${U.num(w.rows[0].total)} suất` : `Đã xác nhận ${U.num(ok)} / ${U.num(w.rows.length)} đơn`) + (warn.length ? `. Lưu ý: ${warn.slice(0, 2).join(' ')}${warn.length > 2 ? ` và ${warn.length - 2} lưu ý khác` : ''}` : ''), null, { ms: warn.length ? 7000 : 0 });
      if (errs.length) UI.modal({ title: 'Đơn chưa xác nhận được', body: `<div class="bad small">${errs.map(esc).join('<br>')}</div>`, foot: '<button class="btn primary" data-close>Đóng</button>' });
      if (od.tab === 'wait' && !errs.length && od.day === w.day && !((od.data || {}).listCustomer || []).some(c => c.listRow.some(r => odSt(r) === 'wait' && !w.ids.includes(r.orderId)))) { od.tab = 'all'; if (/date=/.test(location.hash)) odUrl(); }
      if (od.el && od.el.isConnected && od.day === w.day) await odLoad();
    }).catch(() => { }).then(() => { od.busy--; });
  }
  // Xuất Excel đúng bảng đang xem (lọc + tìm hiện tại); DHN1-5: thêm món chính từng bữa.
  function odExport() {
    const d = od.data; if (!d) return;
    const meals = d.listMealType || [], rows = [];
    const main = (r, m) => { const ops = ((odMealOf(r, m) || {}).listOption || []).filter(o => Number(o.quantity)); return ops.map(o => (o.noDish ? 'Chưa có món' : o.mainName || o.optionName || o.setName || 'Lựa chọn ' + o.optionNo) + (ops.length > 1 ? ' ' + U.num(o.quantity) : '')).join('; '); };
    odRows().forEach(({ c, rows: rs }) => rs.forEach(r => { const o = { kh: c.customerName, dg: r.locationName, nguon: r.source === 'EXTRA' ? 'Đơn phát sinh' : r.source === 'WEEK' ? 'Kế hoạch tuần' : 'Chưa có đơn', so: r.orderNumber || '', tt: r.statusName || '', tong: r.orderId ? r.total : '', du: r.orderId ? (r.lastWeek || '') : (r.suggestion || ''), cy: r.listAttention.map(a => a.label).join('; ') }; meals.forEach(m => { const x = (r.listMeal || []).find(y => y.mealType === m); o[m] = x ? x.quantity : ''; o['mc_' + m] = r.orderId ? main(r, m) : ''; }); rows.push(o); }));
    const cols = [{ k: 'kh', label: 'Khách hàng' }, { k: 'dg', label: 'Điểm giao' }, { k: 'nguon', label: 'Nguồn' }, { k: 'so', label: 'Số đơn' }].concat(meals.map(m => ({ k: m, label: OD_MEAL[m] || m }))).concat([{ k: 'tong', label: 'Tổng' }, { k: 'du', label: 'Tuần trước / gợi ý' }, { k: 'tt', label: 'Trạng thái' }, { k: 'cy', label: 'Cần chú ý' }]).concat(meals.map(m => ({ k: 'mc_' + m, label: 'Món chính ' + (OD_MEAL[m] || m) })));
    U.csv(rows, cols.map(c => ({ k: c.k, label: c.label, col: c.k, text: r => r[c.k] })), 'DonHang_' + od.day.replace(/-/g, '') + '.csv');
    UI.toast('Đã xuất ' + rows.length + ' dòng', 'ok');
  }
  // "Thêm đơn phát sinh": khách → điểm giao → ngày ăn → lý do → số suất theo buổi × lựa chọn (món + đơn giá theo hợp đồng) → "Tạo đơn · N suất · tiền".
  function odExtra(el, f, pre) {
    const cus = (od.data ? od.data.listCustomer : []).map(c => ({ id: c.customerId, name: c.customerName }));
    UI.modal({ title: 'Thêm đơn phát sinh', sub: 'Đơn ngoài đăng ký tuần: sự kiện, khách đặt thêm, đơn bù. Giá lấy theo hợp đồng, món theo thực đơn tuần.', size: 'lg',
      body: `<div class="form-grid"><div class="field"><label>Khách hàng <span class="req">*</span></label><select class="select" id="exC"><option value="">— Chọn —</option>${cus.map(c => `<option value="${esc(c.id)}">${esc(c.name || '')}</option>`).join('')}</select></div>
        <div class="field"><label>Ngày ăn <span class="req">*</span></label><input type="date" class="input" id="exD" value="${od.day}"></div>
        <div class="field"><label>Điểm giao <span class="req">*</span></label><select class="select" id="exL"><option value="">— Chọn khách trước —</option></select></div>
        <div class="field"><label>Lý do <span class="req">*</span></label><div class="row-flex" id="exR">${OD_REASON.map(([k, l], i) => `<label class="chip-radio"><input type="radio" name="exR" value="${k}" ${i === 0 ? 'checked' : ''}> ${l}</label>`).join('')}</div></div>
        <div class="field" style="grid-column:1/-1"><label>Ghi chú</label><input class="input" id="exN" placeholder="vd. Tiệc kỷ niệm 10 năm"></div></div>
        <div id="exWarn"></div><div id="exLines" class="mt"><div class="muted small">Chọn khách hàng và ngày ăn để tải loại suất theo hợp đồng.</div></div><div id="exCut" class="small muted mt"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="exOk" disabled>Tạo đơn</button>',
      onMount: (m, close) => {
        let tpl = null, seq = 0;
        const sel = s => m.querySelector(s);
        const sum = () => {
          let n = 0, money = 0;
          m.querySelectorAll('[data-exq]').forEach(i => { const q = Math.max(0, +i.value || 0); n += q; money += q * (+i.dataset.p || 0); });
          const ok = sel('#exOk'); ok.disabled = !n || !sel('#exL').value; ok.textContent = n ? `Tạo đơn · ${U.num(n)} suất · ${U.money(money)}` : 'Tạo đơn';
        };
        const warn = () => {
          const loc = sel('#exL').value, box = sel('#exWarn'); box.innerHTML = '';
          const l = tpl && (tpl.listLocation || []).find(x => x.deliveryLocationId === loc);
          if (l && l.existingOrderId) box.innerHTML = `<div class="notice warn">${I('alert')}<div><div>Điểm này đã có đơn <b>${esc(l.existingOrderNumber || '')}</b> từ đăng ký tuần – đơn này là đơn thêm.</div></div></div>`;
          sum();
        };
        const load = () => {
          const cid = sel('#exC').value, day = sel('#exD').value, box = sel('#exLines');
          tpl = null; sel('#exL').innerHTML = '<option value="">— Chọn —</option>';
          if (!cid || !day) { box.innerHTML = '<div class="muted small">Chọn khách hàng và ngày ăn để tải loại suất theo hợp đồng.</div>'; return sum(); }
          const my = ++seq; box.innerHTML = '<div class="muted small">Đang tải…</div>';
          Store.query('Order/GetNewTemplate', { customerId: cid, mealDate: day }).then(x => {
            if (my !== seq || !box.isConnected) return;
            if (!x.ok || !x.data) { box.innerHTML = failBox(x.message); return; }
            tpl = x.data;
            sel('#exL').innerHTML = '<option value="">— Chọn —</option>' + (tpl.listLocation || []).map(l => `<option value="${esc(l.deliveryLocationId)}">${esc(l.locationName || l.locationCode || '')}</option>`).join('');
            if ((tpl.listLocation || []).length === 1) sel('#exL').value = tpl.listLocation[0].deliveryLocationId;
            if (pre && pre.locationId && (tpl.listLocation || []).some(l => l.deliveryLocationId === pre.locationId)) sel('#exL').value = pre.locationId;
            const lines = ((tpl.listLocation || [])[0] || {}).listLine || [];
            box.innerHTML = lines.map(ln => { const ops = (ln.listOption || []).length ? ln.listOption : [{ optionNo: 1, dishText: '' }];
              return `<h3 class="mt">${esc(ln.mealName || OD_MEAL[ln.mealType] || ln.mealType || '')} <span class="small muted">(hợp đồng ${esc(tpl.contractNumber || '')} · ${U.money(ln.unitPrice)}/suất)</span></h3>${ops.map(o => `<div class="spread od-opt"><div><b>Lựa chọn ${o.optionNo}</b> <span class="small muted">${esc(o.dishText || '')}</span></div><input type="number" min="0" class="input" style="width:110px;text-align:right" data-exq data-m="${esc(ln.contractMealId)}" data-s="${esc(ln.shiftId || '')}" data-o="${o.optionNo}" data-p="${ln.unitPrice || 0}" value="0"></div>`).join('')}`; }).join('') || '<div class="muted small">Hợp đồng chưa có loại suất.</div>';
            sel('#exCut').innerHTML = tpl.isAfterCutoff ? `<span class="bad">Đã quá giờ chốt (${esc(U.dt(tpl.cutoffAt))}): hệ thống tự gửi Trưởng KD duyệt và báo bếp.</span>` : `Trước ${esc(U.dt(tpl.cutoffAt))}: đơn vào thẳng kế hoạch, không cần duyệt. Sau giờ chốt: hệ thống tự gửi Trưởng KD duyệt và báo bếp.`;
            box.querySelectorAll('[data-exq]').forEach(i => i.oninput = sum);
            warn();
          });
        };
        sel('#exC').onchange = load; sel('#exD').onchange = load; sel('#exL').onchange = warn;
        if (pre && pre.customerId) { sel('#exC').value = pre.customerId; load(); }
        sel('#exOk').onclick = () => {
          const lines = [...m.querySelectorAll('[data-exq]')].filter(i => +i.value > 0).map(i => ({ contractMealId: i.dataset.m, shiftId: i.dataset.s || null, menuOptionNo: +i.dataset.o, quantity: +i.value }));
          const reason = (m.querySelector('[name=exR]:checked') || {}).value;
          if (!lines.length || !sel('#exL').value) return UI.toast('Chọn điểm giao và nhập số suất', 'err');
          Store.act('Order/CreateExtra', { json: { customerId: sel('#exC').value, deliveryLocationId: sel('#exL').value, mealDate: sel('#exD').value, reason, note: sel('#exN').value.trim() || null, listLine: lines }, tables: ORDER_T }).then(r => {
            if (!r.ok || !r.data || !r.data.order) return;
            close(); bust();
            UI.toast('Đã tạo đơn ' + esc(r.data.order.orderNumber || '') + (r.data.approvalRequested ? ' – đã gửi Trưởng KD duyệt' : r.data.order.status === 'Confirmed' ? ' – đã xác nhận' : ''), r.data.approvalRequested ? 'warn' : 'ok');
            const nd = U.day(r.data.order.mealDate) || od.day; if (nd !== od.day) odGo(nd); else odReload();
          });
        };
      } });
  }
  // ---------- Đơn hàng (chế độ DEMO – bảng Kanban cũ; chế độ API dùng orderDay ở trên) ----------
  const os = { view: 'board', date: null };   // date: null = chưa chọn, '' = Tất cả
  APP.register('crm-order', (el, f, params) => {
    // MKT-4 (D-227 k, m): ?mode=week → bảng tuần (modules/order-week-table.js); màn ngày giữ nguyên.
    if (Store.isLive && APP.orderWeekTable && /(^|&)mode=week(&|$)/.test(location.hash.split('?')[1] || '')) return APP.orderWeekTable(el, f);
    if (Store.isLive) { if (params && params.id) setTimeout(() => APP.openDetail('Order', params.id), 50); return orderDay(el, f, params); }
    const perm = Store.perm(f.id);
    const dates = [...new Set(Store.rows('Order').map(o => U.day(o.MealDate)))].sort();
    // Ngày mặc định (chỉ đặt 1 lần, khi đã có dữ liệu): ngày mai nếu có đơn, không thì ngày gần nhất từ hôm nay có đơn, không có thì Tất cả.
    // Bấm "Tất cả" (date = '') được giữ nguyên, không bị đặt lại.
    if (os.date === null && dates.length) { const tm = U.addDays(Store.ctx.date, 1); os.date = dates.includes(tm) ? tm : (dates.find(d => d >= Store.ctx.date) || ''); }
    const rows = Store.rows('Order').filter(o => (!os.date || U.day(o.MealDate) === os.date) && (!Store.ctx.branch || (Store.get('Customer', o.CustomerId) || {}).BranchId === Store.ctx.branch));
    el.innerHTML = APP.header(f, `${Store.isLive && perm.edit !== false ? `<button class="btn" id="oLock" title="Chốt mọi đơn Đã xác nhận của 1 ngày ăn (khi đã tới giờ chốt)">${I('key')} Chốt đơn theo ngày</button>` : ''}<button class="btn" id="oView">${I(os.view === 'board' ? 'clipboard' : 'layers')} ${os.view === 'board' ? 'Dạng bảng' : 'Dạng Kanban'}</button><button class="btn primary" id="oNew" ${perm.add === false ? 'disabled' : ''}>${I('plus')} Tạo đơn hàng</button>`) + `
    <div class="card panel mb"><div class="row-flex"><span class="small muted">Ngày ăn (Order.MealDate):</span><button class="chip ${!os.date ? 'active' : ''}" data-d="">Tất cả</button>${dates.map(d => `<button class="chip ${d === os.date ? 'active' : ''}" data-d="${d}">${U.date(d).slice(0, 5)}${d === Store.ctx.date ? ' · hôm nay' : ''}</button>`).join('')}</div>
    <div class="mt">${UI.stepper(ORDER_FLOW.map(s => ({ l: UI.statusVi('Order', 'Status', s), s: rows.filter(o => o.Status === s).length + ' đơn' })), -1)}</div><div class="small muted mt">Luồng trạng thái Order.Status – PROPOSED – BA/PO CONFIRM. BRD: chỉ đơn Confirmed mới vào kế hoạch sản xuất.</div></div>
    <div id="oBody"></div>`;
    el.querySelectorAll('[data-d]').forEach(b => b.onclick = () => { os.date = b.dataset.d; APP.refresh(); });
    el.querySelector('#oView').onclick = () => { os.view = os.view === 'board' ? 'list' : 'board'; APP.refresh(); };
    el.querySelector('#oNew').onclick = newOrder;
    const lk = el.querySelector('#oLock'); if (lk) lk.onclick = lockByDay;
    const body = el.querySelector('#oBody');
    if (os.view === 'board') {
      const paint = (box, cols) => {
        box.innerHTML = `<div class="kanban">${cols.map(k => `<div class="kcol"><div class="kcol-head"><span>${esc(k.name)}</span><span class="tag"${k.qty === undefined ? '' : ` title="${U.num(k.qty)} suất"`}>${k.count}</span></div>${k.items.map(o => `<div class="kcard" data-o="${esc(o.id)}"><b>${esc(o.no)}</b><small>${esc(o.cus)}</small>${o.loc ? `<small class="muted">${esc(o.loc)}</small>` : ''}<div class="kc-row"><span class="small">${U.date(o.date)}</span><b>${U.num(o.qty)} suất</b></div></div>`).join('') || '<div class="small muted">—</div>'}</div>`).join('')}</div>`;
        box.querySelectorAll('[data-o]').forEach(c => c.onclick = () => APP.openDetail('Order', c.dataset.o));   // UI-6: trang chi tiết (DEMO: ngăn trượt)
      };
      paint(body, ORDER_FLOW.concat(['Cancelled']).map(s => { const r = rows.filter(o => o.Status === s); return { name: UI.statusVi('Order', 'Status', s), count: r.length, items: r.map(o => ({ id: o.Id, no: o.OrderNumber, cus: Store.get('Customer', o.CustomerId).DisplayName, date: o.MealDate, qty: o.TotalQuantity })) }; }));
      // Chế độ API: bảng Kanban lấy từ Order/GetBoard (8 cột theo trạng thái, kèm điểm giao và tổng suất mỗi cột).
      if (Store.isLive) {
        const key = os.boardKey = 'board|' + (os.date || '') + '|' + (Store.ctx.branch || '');
        cq(key, () => Store.query('Order/GetBoard', { MealDate: os.date || null, BranchId: Store.ctx.branch })).then(x => {
          const box = document.getElementById('oBody');
          if (!x.ok || !x.data || !box || APP.current !== 'crm-order' || os.view !== 'board' || os.boardKey !== key) return;
          paint(box, (x.data.listColumn || []).map(k => ({ name: k.statusName || UI.statusVi('Order', 'Status', k.status), count: k.count, qty: k.totalQuantity, items: (k.listItem || []).map(o => ({ id: o.id, no: o.orderNumber, cus: o.customerName, loc: o.locationName, date: o.mealDate, qty: o.totalQuantity })) })));
        });
      }
    } else {
      body.innerHTML = '<div class="card panel" id="oTbl"></div>';
      UI.table(body.querySelector('#oTbl'), { table: 'Order', rows, onRow: id => APP.openDetail('Order', id), cols: [{ k: 'OrderNumber', label: 'Số đơn' }, { k: 'CustomerId', label: 'Khách hàng' }, { k: 'ContractId', label: 'Hợp đồng' }, { k: 'MealDate', label: 'Ngày ăn' }, { k: 'TotalQuantity', label: 'Tổng suất', num: true }, { k: 'TotalAmount', label: 'Thành tiền', num: true }, { k: 'Status', label: 'Trạng thái' }], filters: [{ k: 'Status', label: 'Trạng thái', options: ORDER_FLOW.map(s => ({ v: s, l: UI.statusVi('Order', 'Status', s) })) }] });
    }
    if (params.id) setTimeout(() => APP.openDetail('Order', params.id), 50);
  });
  function recalc(oid) { const ls = Store.by('OrderLine', 'OrderId', oid); Store.get('Order', oid).TotalQuantity = U.sum(ls, 'Quantity'); Store.get('Order', oid).TotalAmount = U.sum(ls, 'LineAmount'); }
  function orderDetail(id) {
    const o = Store.get('Order', id); if (!o) return UI.toast('Không tìm thấy đơn hàng – tải lại trang rồi thử lại', 'err');
    const c = Store.get('Customer', o.CustomerId) || {};
    const lines = Store.by('OrderLine', 'OrderId', id);
    const fc = Store.rows('Forecast').filter(x => x.CustomerId === o.CustomerId && U.day(x.ForecastDate) === U.day(o.MealDate));
    const i = ORDER_FLOW.indexOf(o.Status);
    const editable = ['Draft', 'Submitted'].includes(o.Status);
    const dvs = Store.by('DeliveryOrder', 'OrderId', id);
    const rec = Store.one('OrderReconciliation', 'OrderId', id);
    // BIZ-2.1: đơn nhân viên nhập Nháp → Xác nhận thẳng (bỏ Gửi); Đã gửi = đơn khách tự đăng ký.
    const actions = { Draft: ['confirm', 'Xác nhận'], Submitted: ['confirm', 'Xác nhận'], Confirmed: ['lock', 'Chốt số lượng'] }[o.Status];
    UI.detail('Order', id, {
      screen: 'crm-order', noEdit: !editable,
      top: `${UI.stepper(ORDER_FLOW.map(s => UI.statusVi('Order', 'Status', s)), i, o.Status === 'Cancelled')}<div data-odlive></div><div class="small muted mt">Khách hàng: <b>${esc(c.DisplayName || c.Name || '')}</b>${c.CustomerType ? ' · ' + esc(UI.statusVi('Customer', 'CustomerType', c.CustomerType) || '') : ''}</div><div class="kpis mt">${UI.kpi('Số dòng suất', U.num(Store.by('OrderLine', 'OrderId', id).length), '', 'clipboard', 'green')}${UI.kpi('Tổng suất', U.num(o.TotalQuantity), '', 'utensils', 'blue')}${UI.kpi('Thành tiền', U.money(o.TotalAmount), '', 'calc', 'orange')}</div>
        <h3>Chi tiết theo ca / loại suất / điểm giao (OrderLine)</h3><table class="table dc-table dt"><thead><tr><th>Ca<small>ShiftId</small></th><th>Loại suất<small>MealType</small></th><th>Lựa chọn<small>MenuOptionNo</small></th><th>Điểm giao<small>Note</small></th><th class="num">Số lượng<small>Quantity</small></th><th class="num">Dự báo<small>Forecast</small></th><th class="num">Đơn giá</th><th class="num">Thành tiền<small>LineAmount</small></th></tr></thead><tbody>${lines.slice().sort((a, b) => mealRank(a.MealType) - mealRank(b.MealType) || (a.MenuOptionNo || 0) - (b.MenuOptionNo || 0)).map(l => { const fq = U.sum(fc.filter(x => x.MealType === l.MealType), 'ForecastQuantity'); return `<tr><td>${esc(Store.label('Shift', l.ShiftId))}</td><td>${UI.tag(l.MealType)}</td><td data-op="${l.Id}">${l.MenuOptionNo ? `<b>Lựa chọn ${l.MenuOptionNo}</b>` : '<span class="muted">–</span>'}</td><td class="small">${esc(l.Note || '')}</td><td class="num">${editable ? `<input type="number" class="input" style="width:90px;text-align:right" data-ql="${l.Id}" value="${l.Quantity}">` : U.num(l.Quantity)}</td><td class="num muted" data-fq="${l.Id}">${fq ? U.num(fq) : '–'}</td><td class="num">${U.money(l.UnitPrice)}</td><td class="num">${U.money(l.LineAmount)}</td></tr>`; }).join('')}</tbody></table>
        ${editable ? '<div class="small muted mt">Có thể sửa số lượng khi đơn ở trạng thái Nháp / Đã gửi. Sau khi chốt, thay đổi phải qua Yêu cầu đổi món / phê duyệt.</div>' : ''}
        ${dvs.length ? `<h3 class="mt">Đơn giao hàng (DeliveryOrder)</h3>${dvs.map(d => `<div class="spread" style="padding:6px 0;border-bottom:1px solid #F0F2ED"><a href="javascript:void 0" data-open="DeliveryOrder" data-id="${d.Id}">${esc(d.DeliveryNumber)}</a><span class="small">${esc(Store.label('CustomerDeliveryLocation', d.CustomerDeliveryLocationId))}</span>${UI.badge(d.Status, 'DeliveryOrder', 'Status')}</div>`).join('')}` : ''}
        ${rec ? `<h3 class="mt">Đối soát (OrderReconciliation)</h3><div class="kv"><div><label>Đặt</label><span>${U.num(rec.OrderedQuantity)}</span></div><div><label>Sản xuất</label><span>${U.num(rec.ProducedQty)}</span></div><div><label>Giao</label><span>${U.num(rec.DeliveredQuantity)}</span></div><div><label>Nhận</label><span>${U.num(rec.AcceptedQuantity)} (${U.pct(rec.VariancePercent, 2)})</span></div></div>` : ''}`,
      foot: () => `${editable ? `<button class="btn" data-act="saveq">${I('ok')} Lưu số lượng</button>` : ''}${actions ? `<button class="btn orange" data-act="${actions[0]}">${I('approve')} ${actions[1]}</button>` : ''}${['Draft', 'Submitted', 'Confirmed'].includes(o.Status) ? `<button class="btn danger" data-act="cancel">Hủy đơn</button>` : ''}`,
      onAct: (a, row, close, btn) => {
        const d = btn.closest('.drawer');
        if (a === 'saveq') {
          const qty = [...d.querySelectorAll('[data-ql]')].map(inp => ({ id: inp.dataset.ql, quantity: Math.max(0, Number(inp.value) || 0) }));
          saveOrderLines(id, qty, () => { close(); orderDetail(id); APP.refresh(); });
        }
        if (a === 'submit' && (!lines.length || !lines.every(l => l.ShiftId && l.MealType))) return UI.toast('Đơn phải có ít nhất 1 dòng với Ca và Loại suất', 'err');
        if (['submit', 'confirm', 'lock', 'cancel'].includes(a)) orderStep(a, o, U.sum(fc, 'ForecastQuantity'), done);
        function done(m) { close(); UI.toast(m + (Store.isLive ? '' : ' (Order.Status · DEMO)'), 'ok'); APP.refresh(); orderDetail(id); }
      }
    });
    // Chế độ API: Order/GetDetail – hạn chốt, yêu cầu duyệt đang chờ, dự báo theo dòng; chỉ giữ nút mà backend cho phép (allowedActions).
    if (Store.isLive) {
      const dw = lastDrawer();
      Store.query('Order/GetDetail', { id }).then(x => {
        if (!x.ok || !x.data || !dw || !dw.isConnected) return;
        const d = x.data, acts = d.allowedActions || [], info = [], has = v => v !== null && v !== undefined;
        if (d.cutoffAt && !['Cancelled', 'InProduction', 'Delivered', 'Reconciled'].includes(o.Status)) info.push('Hạn chốt đơn: <b>' + esc(U.dt(d.cutoffAt)) + '</b>' + (d.changeWindow === 'CLOSED' ? ' – <b>đã quá thời gian thay đổi</b>, giao theo số đã chốt' : d.isAfterCutoff ? ' – đã quá giờ chốt, sửa số phải gửi duyệt trước 23:59' : ''));
        if (d.pendingApprovalNo) info.push('Đang chờ duyệt: <b>' + esc(d.pendingApprovalNo) + '</b>' + ({ ORDER_DEVIATION: ' (lệch suất so với dự báo)', ORDER_CHANGE_AFTER_CUTOFF: ' (thay đổi sau giờ chốt)' }[d.pendingApprovalType] || ''));
        if (has(d.forecastQuantity)) info.push('Dự báo: ' + U.num(d.forecastQuantity) + ' suất' + (has(d.forecastVariancePercent) ? ' · lệch <span class="' + (d.forecastVarianceExceeded ? 'bad' : 'muted') + '">' + U.pct(d.forecastVariancePercent) + '</span>' : ''));
        if (acts.includes('requestChange')) info.push('Sau giờ chốt, thay đổi số lượng phải gửi yêu cầu duyệt.');
        (d.listWarning || []).forEach(w => info.push(esc(w)));
        const box = dw.querySelector('[data-odlive]');
        if (box && info.length) box.innerHTML = `<div class="notice ${d.isAfterCutoff || d.pendingApprovalNo || (d.listWarning || []).length ? 'warn' : 'info'} mt">${I('alert')}<div><div>${info.join('<br>')}</div></div></div>`;
        // Bảng OrderLine chưa tải về (mở ngay sau khi tạo đơn / từ màn khác) → dựng dòng từ Order/GetDetail.
        if (!lines.length && (d.listLine || []).length) {
          const tb = [...dw.querySelectorAll('table')].find(t => t.querySelector('th') && /Lựa chọn/.test(t.querySelector('thead').innerText));
          if (tb) tb.querySelector('tbody').innerHTML = d.listLine.map(l => `<tr><td>${esc(l.shiftName || '')}</td><td>${UI.tag(l.mealType)}</td><td data-op="${l.id}">${l.menuOptionNo ? `<b>Lựa chọn ${l.menuOptionNo}</b>` : '<span class="muted">–</span>'}</td><td class="small">${esc(l.note || '')}</td><td class="num">${acts.includes('updateLines') ? `<input type="number" class="input" style="width:90px;text-align:right" data-ql="${l.id}" value="${l.quantity}">` : U.num(l.quantity)}</td><td class="num muted" data-fq="${l.id}">–</td><td class="num">${U.money(l.unitPrice)}</td><td class="num">${U.money(l.lineAmount)}</td></tr>`).join('');
        }
        (d.listLine || []).forEach(l => { const td = [...dw.querySelectorAll('[data-fq]')].find(n => n.dataset.fq === String(l.id)); if (td) td.textContent = has(l.forecastQuantity) ? U.num(l.forecastQuantity) : '–';
          // ORD-OPT-1.8: dòng theo lựa chọn hiện món trong set.
          const op = [...dw.querySelectorAll('[data-op]')].find(n => n.dataset.op === String(l.id)); if (op && l.menuOptionNo) op.innerHTML = `<b>Lựa chọn ${l.menuOptionNo}</b>${l.optionDishText ? `<div class="small muted">${esc(l.optionDishText)}</div>` : ''}`; });
        const need = { saveq: 'updateLines', submit: 'submit', confirm: 'confirm', lock: 'lock', cancel: 'cancel' };
        // UG-1 C-01: 'Yêu cầu sửa sau chốt' (modules/ghep.js gx-order-change) chỉ khi máy chủ cho phép (đã quá giờ chốt).
        need['gx-order-change'] = 'requestChange';
        dw.querySelectorAll('.drawer-foot [data-act]').forEach(b => { const k = need[b.dataset.act]; if (k && !acts.includes(k)) b.remove(); });
        if (!acts.includes('updateLines')) dw.querySelectorAll('[data-ql]').forEach(inp => { inp.disabled = true; });
      });
    }
  }
  APP.orderDetail = orderDetail;
  // Thao tác nghiệp vụ của đơn – dùng chung cho ngăn chi tiết (DEMO) và trang chi tiết (UI-6, modules/detail-sales.js gọi qua APP.crmOrder).
  // Chế độ API: action Order/* (backend kiểm tra giờ chốt, hợp đồng, dự báo…); DEMO: đổi trạng thái tại chỗ. o = { Id, OrderNumber, TotalQuantity }, fq = Σ dự báo (0 = không có).
  const ORDER_T = ['Order', 'OrderLine', 'ApprovalRequest'];
  function orderStep(a, o, fq, after) {
    const id = o.Id;
    const step = (action, form, status, msg) => Store.act('Order/' + action, { form: Object.assign({ Id: id }, form), tables: ORDER_T, demo: () => Store.update('Order', id, Object.assign({ Status: status }, form && form.Reason ? { Note: form.Reason } : {})) }).then(r => { if (r.ok) { bust(); after(msg); } });
    if (a === 'submit') step('Submit', null, 'Submitted', 'Đã gửi đơn');
    if (a === 'confirm') { const diff = fq ? (o.TotalQuantity - fq) / fq * 100 : 0; UI.confirm(`Xác nhận đơn <b>${esc(o.OrderNumber)}</b> – ${U.num(o.TotalQuantity)} suất.<br><span class="small ${Math.abs(diff) > 10 ? 'bad' : 'muted'}">So với dự báo: ${fq ? U.pct(diff) : 'không có dự báo'}</span>`, () => step('Confirm', null, 'Confirmed', 'Đã xác nhận – đơn sẵn sàng vào kế hoạch sản xuất')); }
    if (a === 'lock') UI.confirm('Chốt số lượng? Sau khi chốt, mọi thay đổi phải qua Yêu cầu đổi món / phê duyệt.' + (Store.isLive ? '' : '<div class="notice gap mt small">GAP-F-07: SQL chưa có cột giờ chốt (cut-off). Mockup cho phép chốt thủ công.</div>'), () => step('Lock', null, 'Locked', 'Đã chốt số lượng'));
    if (a === 'cancel') UI.confirm('Hủy đơn hàng này?', r => step('Cancel', { Reason: r }, 'Cancelled', 'Đã hủy đơn'), { input: 'Lý do hủy', required: true, danger: true, ok: 'Hủy đơn' });
  }
  // qty = [{ id: OrderLine.Id, quantity }].
  function saveOrderLines(id, qty, after) {
    return Store.act('Order/UpdateLines', { method: 'PUT', json: { id, listLine: qty }, tables: ORDER_T, demo: () => { qty.forEach(x => { const l = Store.get('OrderLine', x.id); Store.update('OrderLine', l.Id, { Quantity: x.quantity, LineAmount: x.quantity * (l.UnitPrice || 0) }); }); recalc(id); } })
      .then(r => { if (!r.ok) return; bust(); UI.toast(Store.isLive ? (r.data && r.data.approvalRequested ? 'Số suất lệch dự báo – đã gửi duyệt, chưa ghi số mới' : 'Đã cập nhật số lượng') : 'Đã cập nhật số lượng – OrderLine.Quantity (DEMO)', r.data && r.data.approvalRequested ? 'warn' : 'ok'); after(r); });
  }
  APP.crmOrder = { act: orderStep, saveLines: saveOrderLines };
  // UG-1 C-05: chốt đơn theo ngày ăn (Order/LockByMealDate – thay job 20:00 khi cần chốt tay): chọn ngày → xác nhận lần 2 → báo số đơn đã chốt / chưa xác nhận / chờ duyệt.
  function lockByDay(day0) {
    const def = day0 || U.addDays(Store.ctx.date, 1);
    UI.modal({ title: 'Chốt đơn theo ngày ăn', size: 'sm',
      body: `<div class="field"><label>Ngày ăn <span class="req">*</span></label><input type="date" class="input" id="lkDay" value="${def}"></div><div class="small muted mt">Khóa mọi đơn <b>Đã xác nhận</b> của ngày ăn – chỉ làm được khi đã tới giờ chốt (20:00 hôm trước). Đơn đã chốt chỉ sửa được qua Yêu cầu sửa sau chốt.</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn orange" id="lkOk">Chốt đơn</button>',
      onMount: (m, close) => m.querySelector('#lkOk').onclick = () => {
        const day = m.querySelector('#lkDay').value; if (!day) return UI.toast('Chọn ngày ăn', 'err');
        close();
        UI.confirm(`Chốt mọi đơn Đã xác nhận của ngày ăn <b>${esc(U.date(day))}</b>? Thao tác không hoàn tác.`, () => Store.act('Order/LockByMealDate', { form: { MealDate: day }, tables: ['Order', 'OrderLine'] }).then(res => {
          if (!res.ok) return;
          const d = res.data || {}, nc = (d.listNotConfirmedNumber || []).length, pa = (d.listPendingApprovalNumber || []).length;
          const extra = [nc ? nc + ' đơn chưa xác nhận' : '', pa ? pa + ' đơn đang chờ duyệt' : ''].filter(Boolean).join(' · ');
          UI.toast('Đã chốt ' + U.num(d.lockedCount || 0) + ' đơn ngày ' + esc(U.date(day)) + (extra ? ' – còn ' + extra : ''), extra ? 'warn' : 'ok'); bust(); APP.refresh();
          // BIZ-2.4: kế hoạch SX tự lập / phát hành sau chốt.
          const ap = d.autoPlan; if (ap) { const T = { RELEASED: ['ok', 'Hệ thống đã lập và phát hành kế hoạch ' + (ap.planNumber || '') + ' (' + U.num(ap.productionOrderCount || 0) + ' lệnh SX)'], HELD: ['warn', 'Kế hoạch ' + (ap.planNumber || '') + ' chưa tự phát hành – chờ COO: ' + (ap.listReason || []).join('; ')], SKIPPED: ['info', (ap.listReason || []).join('; ')], NONE: ['info', 'Chưa lập kế hoạch: ' + (ap.listReason || []).join('; ')] }[ap.status]; if (T) setTimeout(() => UI.toast(esc(T[1]), T[0]), 600); }
        }), { danger: true, ok: 'Chốt đơn' });
      } });
  }
  function newOrder() {
    const cus = Store.rows('Customer').filter(c => c.Status === 'Active');
    UI.modal({
      title: 'Tạo đơn đặt suất', sub: Store.isLive ? 'Loại suất theo hợp đồng hiệu lực · mỗi điểm giao một đơn · số lượng gợi ý từ dự báo đã công bố' : 'Order + OrderLine · lấy loại suất từ ContractMeal, điểm giao từ CustomerDeliveryLocation, gợi ý số lượng từ Forecast', size: 'lg',
      body: `<div class="form-grid"><div class="field"><label>Khách hàng <span class="req">*</span><code>CustomerId</code></label><select class="select" id="nC"><option value="">— Chọn —</option>${cus.map(c => `<option value="${c.Id}">${esc(c.DisplayName)}</option>`).join('')}</select></div><div class="field"><label>Ngày ăn <span class="req">*</span><code>MealDate</code></label><input type="date" class="input" id="nD" value="${U.addDays(Store.ctx.date, 1)}"></div></div><div id="nLines" class="mt"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="nSave">Tạo đơn (Nháp)</button>',
      onMount: (m, close) => {
        // Chế độ API: Order/GetNewTemplate dựng sẵn dòng theo hợp đồng hiệu lực tại ngày ăn × điểm giao (mỗi điểm giao = 1 đơn),
        // ca mặc định, đơn giá áp dụng và số lượng gợi ý từ dự báo đã công bố.
        let seq = 0, tpl = null;
        const drawLive = () => {
          const cid = m.querySelector('#nC').value, dte = m.querySelector('#nD').value, box = m.querySelector('#nLines');
          tpl = null; delete box.dataset.ct;
          if (!cid || !dte) { box.innerHTML = '<div class="muted small">Chọn khách hàng và ngày ăn để tải hợp đồng, loại suất và số lượng gợi ý.</div>'; return; }
          const my = ++seq; box.innerHTML = '<div class="muted small">Đang tải hợp đồng và số lượng gợi ý…</div>';
          Store.query('Order/GetNewTemplate', { customerId: cid, mealDate: dte }).then(x => {
            if (my !== seq || !box.isConnected) return;
            if (!x.ok || !x.data) { box.innerHTML = failBox(x.message || 'Không tải được mẫu tạo đơn'); return; }
            tpl = x.data; box.dataset.ct = tpl.contractId || '';
            const locs = tpl.listLocation || [];
            box.innerHTML = `<div class="notice ok">${I('ok')}<div>Hợp đồng ${esc(tpl.contractNumber || '')}${tpl.contractName ? ' · ' + esc(tpl.contractName) : ''} · hạn chốt đơn ${esc(U.dt(tpl.cutoffAt))}</div></div>
              ${tpl.isAfterCutoff ? `<div class="notice warn">${I('alert')}<div>Đã quá giờ chốt của ngày ăn này. Đơn tạo mới sẽ ở trạng thái Nháp và được gửi duyệt.</div></div><div class="field"><label>Lý do thêm đơn sau giờ chốt <span class="req">*</span></label><textarea class="input" rows="2" id="nReason"></textarea></div>` : ''}
              ${(() => { const sh = {}; locs.forEach(l => (l.listLine || []).forEach(ln => { (sh[ln.mealType] = sh[ln.mealType] || new Set()).add(ln.shiftId || ''); })); window.__ncShowShift = Object.values(sh).some(x => x.size > 1); return ''; })()}${locs.map(l => `<h3 class="mt">${esc(l.locationName || l.locationCode || 'Điểm giao')}</h3>${l.existingOrderId ? `<div class="small muted">Điểm giao này đã có đơn <b>${esc(l.existingOrderNumber || '')}</b> cho ngày ăn đã chọn – mở đơn đó để sửa số lượng.</div>` : `<table class="table dc-table dt"><thead><tr><th>Loại suất</th>${window.__ncShowShift ? '<th>Ca</th>' : ''}<th class="num">Đơn giá</th><th class="num">Dự báo</th><th class="num">Số lượng</th></tr></thead><tbody>${(l.listLine || []).map(ln => { const ops = ln.listOption || []; const inp = (o, v) => `<input type="number" min="0" class="input" style="width:90px;text-align:right" data-m="${esc(ln.contractMealId)}" data-l="${esc(l.deliveryLocationId)}" data-s="${esc(ln.shiftId || '')}" data-o="${o || ''}" value="${v}">`;
                // ORD-OPT-1.3 / 1.8: buổi nhiều lựa chọn → mỗi lựa chọn 1 ô số suất (món trong set); dự báo là của cả buổi.
                if (ops.length > 1) return ops.map((op, k) => `<tr><td>${k ? '' : `${UI.tag(ln.mealType || '')} ${esc(ln.mealName || '')}`}<div><b>Lựa chọn ${op.optionNo}</b> <span class="small muted">${esc(op.dishText || '')}</span></div></td>${window.__ncShowShift ? `<td>${esc(ln.shiftName || ln.shiftCode || '')}</td>` : ''}<td class="num">${U.money(ln.unitPrice)}</td><td class="num muted">${!k && ln.suggestedQuantity ? U.num(ln.suggestedQuantity) + ' (cả buổi)' : ''}</td><td class="num">${inp(op.optionNo, 0)}</td></tr>`).join('');
                return `<tr><td>${UI.tag(ln.mealType || '')} ${esc(ln.mealName || '')}${ops.length === 1 && ops[0].dishText ? `<div class="small muted">${esc(ops[0].dishText)}</div>` : ''}</td>${window.__ncShowShift ? `<td>${esc(ln.shiftName || ln.shiftCode || '')}</td>` : ''}<td class="num">${U.money(ln.unitPrice)}</td><td class="num muted">${ln.suggestedQuantity ? U.num(ln.suggestedQuantity) : '–'}</td><td class="num">${inp(ops.length === 1 ? ops[0].optionNo : '', Number(ln.suggestedQuantity) || 0)}</td></tr>`; }).join('')}</tbody></table>`}`).join('') || '<div class="muted small">Khách hàng chưa có điểm giao hàng.</div>'}`;
          });
        };
        const drawDemo = () => {
          const cid = m.querySelector('#nC').value, box = m.querySelector('#nLines'); if (!cid) { box.innerHTML = '<div class="muted small">Chọn khách hàng để tải hợp đồng & loại suất.</div>'; return; }
          const ct = Store.rows('Contract').find(x => x.CustomerId === cid && x.Status === 'Active');
          if (!ct) { box.innerHTML = '<div class="notice gap">Khách hàng chưa có hợp đồng hiệu lực (Contract.Status = Active) – không thể tạo đơn.</div>'; return; }
          const meals = Store.by('ContractMeal', 'ContractId', ct.Id), locs = Store.by('CustomerDeliveryLocation', 'CustomerId', cid), dte = m.querySelector('#nD').value;
          box.innerHTML = `<div class="notice ok">${I('ok')}<div>Hợp đồng ${esc(ct.ContractNumber)} · hiệu lực ${U.date(ct.EffectiveFrom)}–${U.date(ct.EffectiveTo)}</div></div><table class="table dc-table dt"><thead><tr><th>Loại suất</th><th>Điểm giao</th><th>Ca</th><th class="num">Dự báo</th><th class="num">Số lượng</th></tr></thead><tbody>${meals.flatMap(ml => locs.map(l => { const fq = U.sum(Store.rows('Forecast').filter(x => x.CustomerId === cid && x.MealType === ml.MealType && U.day(x.ForecastDate) === dte), 'ForecastQuantity'); const shf = Store.rows('Shift')[{ BREAKFAST: 0, LUNCH: 1, DIET: 1, DINNER: 2, NIGHT: 3 }[ml.MealType] || 1]; return `<tr><td>${UI.tag(ml.MealType)} ${esc(ml.MealName)}</td><td class="small">${esc(l.Name)}</td><td>${esc(shf.Code)}</td><td class="num muted">${fq ? U.num(Math.round(fq / locs.length)) : '–'}</td><td class="num"><input type="number" class="input" style="width:90px;text-align:right" data-m="${ml.Id}" data-l="${l.Id}" data-s="${shf.Id}" value="${fq ? Math.round(fq / locs.length) : 0}"></td></tr>`; })).join('')}</tbody></table>`;
          box.dataset.ct = ct.Id;
        };
        const draw = Store.isLive ? drawLive : drawDemo;
        m.querySelector('#nC').onchange = draw; m.querySelector('#nD').onchange = draw; draw();
        m.querySelector('#nSave').onclick = () => {
          const cid = m.querySelector('#nC').value, box = m.querySelector('#nLines'), dte = m.querySelector('#nD').value;
          if (!cid || !box.dataset.ct) return UI.toast('Chọn khách hàng có hợp đồng hiệu lực', 'err');
          const ins = [...box.querySelectorAll('[data-m]')].filter(x => +x.value > 0); if (!ins.length) return UI.toast('Nhập ít nhất 1 dòng số lượng > 0', 'err');
          if (Store.isLive) {
            // Order/Create: backend tự sinh số đơn, tra đơn giá, kiểm tra hợp đồng hiệu lực và giờ chốt. Mỗi điểm giao tạo 1 đơn (theo mẫu GetNewTemplate).
            const reasonEl = m.querySelector('#nReason'), reason = reasonEl ? reasonEl.value.trim() : '';
            if (tpl && tpl.isAfterCutoff && !reason) return UI.toast('Nhập lý do thêm đơn sau giờ chốt', 'err');
            const byLoc = {}; ins.forEach(x => { (byLoc[x.dataset.l] = byLoc[x.dataset.l] || []).push(x); });
            const btn = m.querySelector('#nSave'), made = []; btn.disabled = true;
            return Object.entries(byLoc).reduce((p, [locId, list]) => p.then(() => Store.act('Order/Create', { json: { customerId: cid, contractId: box.dataset.ct, deliveryLocationId: locId, mealDate: dte, listLine: list.map(x => ({ contractMealId: x.dataset.m, shiftId: x.dataset.s || null, menuOptionNo: x.dataset.o ? +x.dataset.o : null, quantity: +x.value, deliveryLocationId: locId })), afterCutoffReason: reason || null }, tables: ['Order', 'OrderLine', 'ApprovalRequest'] }).then(r => { if (r.ok && r.data && r.data.order) made.push(r.data.order); })), Promise.resolve())
              .then(() => {
                btn.disabled = false; if (!made.length) return;
                bust(); close(); os.date = dte;
                UI.toast('Đã tạo ' + (made.length > 1 ? made.length + ' đơn: ' : 'đơn ') + esc(made.map(x => x.orderNumber).join(', ')) + (reason ? ' – đã gửi duyệt' : ''), 'ok');
                APP.go('crm-order'); APP.refresh(); if (made.length === 1) setTimeout(() => APP.openDetail('Order', made[0].id), 80);
              });
          }
          const n = Store.rows('Order').filter(o => U.day(o.MealDate) === dte).length + 1;
          const o = Store.add('Order', { CustomerId: cid, ContractId: box.dataset.ct, DeliveryLocationId: Store.by('CustomerDeliveryLocation', 'CustomerId', cid)[0].Id, OrderNumber: 'DH-' + dte.slice(2).replace(/-/g, '') + '-' + String(n).padStart(2, '0'), OrderDate: U.iso(new Date()), MealDate: dte, DeliveryDate: dte + 'T10:00', Status: 'Draft' });
          ins.forEach(x => { const ml = Store.get('ContractMeal', x.dataset.m); const q = +x.value; Store.add('OrderLine', { OrderId: o.Id, MenuId: (Store.rows('Menu').find(mn => U.day(mn.EffectiveFrom) <= dte && dte <= U.day(mn.EffectiveTo)) || {}).Id, MealType: ml.MealType, ShiftId: x.dataset.s, Quantity: q, UnitPrice: ml.UnitPrice, LineAmount: q * ml.UnitPrice, ContractMealId: ml.Id, Note: Store.get('CustomerDeliveryLocation', x.dataset.l).Name }); });
          recalc(o.Id); close(); os.date = dte; UI.toast('Đã tạo đơn ' + esc(o.OrderNumber) + ' (Draft · DEMO)', 'ok'); APP.go('crm-order'); APP.refresh(); setTimeout(() => orderDetail(o.Id), 80);
        };
      }
    });
  }
  // ---------- Đối soát ----------
  // ---------- Đối soát suất ăn – DSX-1 (D-176): bảng điều khiển đối soát + bảng nhập, mô phỏng docs/frontend-handoff/assets/doi-soat-suat-an/index.html ----------
  // Đầu trang: Kỳ 7 ngày / 30 ngày / Tháng này + ‹ › + Khách hàng (áp cho cả biểu đồ và bảng) · Bảng kê tháng · Xuất Excel.
  // Hàng 1: Doanh thu đối soát (4 số tiền + thanh chia) + Việc đối soát (①②③ + nút chính theo quyền). Hàng 2: 2 biểu đồ giữ (UI-6.8) + % / chấm / số hụt,
  // bấm để lọc bảng. Hàng 3: Điểm giao hụt nhiều nhất + Giảm trừ lỗi Delicare theo lý do. Bảng "Đơn đối soát": tab trong khung (D-173 b2), tìm không dấu,
  // thẻ lọc từ biểu đồ, thanh thao tác khi chọn, cột Giao, dòng tổng, chân bảng D-173 e2. Cách nhập giữ nguyên UI-6.8 (D-86 b, c): Phục vụ mặc định = khách nhận,
  // Enter xuống dòng cùng cột, lỗi > 0 bắt buộc lý do, dòng sửa tô vàng + tự chọn, xác nhận hàng loạt, chốt theo lô, in biên bản đơn đã chốt.
  const ymd = d => d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
  const RC_SIZE_KEY = 'dl.size.crm-reconciliation';
  const rcSize0 = () => { try { const v = +localStorage.getItem(RC_SIZE_KEY); return [10, 20, 50, 100].includes(v) ? v : 20; } catch (e) { return 20; } };
  const rcb = { mode: '7', end: null, cus: '', tab: null, q: '', flt: {}, page: 1, size: 0, data: null, key: '', edits: {}, sel: new Set(), open: new Set() };
  // Trạng thái hiển thị (D-176 f): Đã chốt → Đã xác nhận (Chờ chốt – kể cả đơn chênh lệch đã xác nhận) → Chênh lệch → Chờ xác nhận.
  const rcSt = r => r.tab === 'CLOSED' ? 'CLOSED' : r.confirmed && r.reconciliationId ? 'CONFIRMED' : r.tab === 'VARIANCE' ? 'VARIANCE' : 'PENDING';
  const RC_TAB = [['PENDING', 'Chờ xác nhận', 1], ['VARIANCE', 'Có chênh lệch', 1], ['CONFIRMED', 'Chờ chốt', 1], ['CLOSED', 'Đã chốt'], ['all', 'Tất cả']];
  const RC_ST = { CLOSED: ['Đã chốt', 'gray'], CONFIRMED: ['Đã xác nhận', 'green'], VARIANCE: ['Chênh lệch', 'orange'], PENDING: ['Chờ xác nhận', 'blue'] };
  const RC_SRC = { POD: 'bàn giao', BOT: 'bot điểm phát', WEB: 'nhập web', AUTO: 'tự chốt' };
  const RC_GAP = { pack: 'Đóng gói → Giao', recv: 'Giao → Nhận' };
  const RC_NO_REASON = '__none';
  function rcRange() {
    const end = rcb.end || Store.ctx.date;
    if (rcb.mode === 'M') { const d = new Date(end + 'T00:00'), a = ymd(new Date(d.getFullYear(), d.getMonth(), 1)), b = ymd(new Date(d.getFullYear(), d.getMonth() + 1, 0)); return [a, b]; }
    const n = rcb.mode === '30' ? 30 : 7; return [U.addDays(end, -(n - 1)), end];
  }
  function rcShift(dir) {
    const end = rcb.end || Store.ctx.date;
    if (rcb.mode === 'M') { const d = new Date(end + 'T00:00'); rcb.end = ymd(new Date(d.getFullYear(), d.getMonth() + dir + 1, 0)); }
    else rcb.end = U.addDays(end, dir * (rcb.mode === '30' ? 30 : 7));
  }
  const rcVal = (r, k) => { const e = rcb.edits[r.orderId]; return e && e[k] !== undefined ? e[k] : r[k]; };
  const rcEdited = r => !!rcb.edits[r.orderId] && Object.keys(rcb.edits[r.orderId]).length > 0;
  const rcFault = r => Number(rcVal(r, 'fault')) || 0;
  const rcBilled = r => Math.max(0, (Number(r.accepted) || 0) - rcFault(r));
  const rcAmount = r => rcEdited(r) ? Math.round(rcBilled(r) * (Number(r.unitAmount) || 0)) : (Number(r.amount) || 0);
  const rcMoney = v => { v = Number(v) || 0; const a = Math.abs(v); return a >= 1e9 ? U.num(Math.round(v / 1e7) / 100) + ' tỷ' : a >= 1e6 ? U.num(Math.round(v / 1e5) / 10) + ' tr' : U.num(Math.round(v)); };
  const rcPct = (a, b, d = 1) => b ? U.num(a / b * 100, d) + '%' : '–';
  const rcDm = x => U.date(U.day(x)).slice(0, 5);
  const rcGapOf = r => Number(r.delivered) < Number(r.ordered) ? 'pack' : Number(r.accepted) < Number(r.delivered) ? 'recv' : '';
  const rcReasonName = code => code ? ((((rcb.data || {}).listFaultReason || []).find(x => x.code === code) || {}).name || code) : 'Chưa chọn lý do';
  // Bộ lọc đến từ biểu đồ / khối phân tích (thẻ lọc ✕).
  const RC_FL = {
    day: ['Ngày ăn', r => U.day(r.mealDate), v => U.date(v).slice(0, 5)],
    loc: ['Điểm giao', r => r.locationName || '', v => v],
    reason: ['Lý do lỗi', r => rcFault(r) > 0 ? (rcVal(r, 'faultReason') || RC_NO_REASON) : '', v => v === RC_NO_REASON ? 'Chưa chọn lý do' : rcReasonName(v)],
    gap: ['Lệch ở khâu', rcGapOf, v => RC_GAP[v] || v]
  };
  const rcPass = (r, skipTab) => {
    if (!skipTab && rcb.tab !== 'all' && rcSt(r) !== rcb.tab) return false;
    if (rcb.q) { const t = U.foldToks(rcb.q), s = U.fold([r.orderNumber, r.customerName, r.locationName].join(' ')); if (!t.every(x => s.includes(x))) return false; }
    for (const k in rcb.flt) if (RC_FL[k][1](r) !== rcb.flt[k]) return false;
    return true;
  };
  function reconBoard(el, f, params) {
    const canEdit = Store.perm(f.id).edit !== false;
    // Quyền chốt (D-176 c, g): người sửa được đối soát và xem được Bảng kê tháng (Kế toán) – PROPOSED – BA/PO CONFIRM (máy chủ vẫn cho mọi người có quyền Sửa chốt như cũ).
    const canBill = Store.perm('crm-billing').access !== false, canClose = canEdit && canBill;
    if (params && params.tab && RC_TAB.some(t => t[0] === params.tab)) rcb.tab = params.tab;
    // MENU-SET-6 (D-209 a ⑤): Thực đơn tuần › Đối chiếu với suất đã phục vụ → 7 ngày kết thúc Chủ nhật của tuần.
    if (params && /^\d{4}-\d{2}-\d{2}$/.test(params.end || '') && rcb.end !== params.end) { rcb.mode = '7'; rcb.end = params.end; rcb.flt = {}; rcb.page = 1; }
    if (!rcb.tab) rcb.tab = canClose ? 'VARIANCE' : canEdit ? 'PENDING' : 'all';
    if (!rcb.size) rcb.size = rcSize0();
    const [a, b] = rcRange();
    const cus = Store.rows('Customer').filter(c => c.Status !== 'Inactive').sort((x, y) => String(x.DisplayName || x.Name || '').localeCompare(String(y.DisplayName || y.Name || ''), 'vi'));
    const ctl = `<div class="rc-ctl"><span class="rc-seg">${[['7', '7 ngày'], ['30', '30 ngày'], ['M', 'Tháng này']].map(([k, l]) => `<button type="button" class="${rcb.mode === k ? 'on' : ''}" data-rcm="${k}">${l}</button>`).join('')}</span>
      <span class="rc-per"><button type="button" id="rcPrev" aria-label="Kỳ trước">‹</button><b>${U.date(a).slice(0, 5)} – ${U.date(b)}</b><button type="button" id="rcNext" aria-label="Kỳ sau">›</button></span>
      <select class="select" id="rcCus" aria-label="Khách hàng"><option value="">Tất cả khách hàng</option>${cus.map(c => `<option value="${c.Id}" ${c.Id === rcb.cus ? 'selected' : ''}>${esc(c.DisplayName || c.Name || c.Code)}</option>`).join('')}</select></div>`;
    const acts = (canBill ? `<button class="btn" id="rcBill">${I('file')} Bảng kê tháng</button>` : '') + `<button class="btn" id="rcXls">${I('export')} Xuất Excel</button>`;
    el.innerHTML = APP.header(f, acts, { noNote: true, noSub: true }).replace('<div class="heading-actions">', ctl + '<div class="heading-actions">') + `
      <div id="rcDash"><div class="card panel mb"><div class="muted small">Đang tải…</div></div></div>
      <div class="card panel dl-card dl-in rc-work" id="rcWork"><div class="tabs dl-tabs" id="rcTabs"></div><div id="rcBody"><div class="muted small" style="padding:12px 16px">Đang tải…</div></div></div>`;
    el.querySelectorAll('[data-rcm]').forEach(c => c.onclick = () => { rcb.mode = c.dataset.rcm; rcb.end = null; rcb.flt = {}; rcb.page = 1; reconBoard(el, f); });
    el.querySelector('#rcPrev').onclick = () => { rcShift(-1); rcb.flt = {}; rcb.page = 1; reconBoard(el, f); };
    el.querySelector('#rcNext').onclick = () => { rcShift(1); rcb.flt = {}; rcb.page = 1; reconBoard(el, f); };
    el.querySelector('#rcCus').onchange = e => { rcb.cus = e.target.value; rcb.flt = {}; rcb.page = 1; reconBoard(el, f); };
    const bill = el.querySelector('#rcBill'); if (bill) bill.onclick = () => APP.go('crm-billing');
    el.querySelector('#rcXls').onclick = () => rcExport();
    const key = [a, b, rcb.cus, Store.ctx.branch || ''].join('|');
    if (rcb.key === key && rcb.data) return rcDraw(el, f, canEdit, canClose);
    rcb.key = key; rcb.data = null;
    Store.query('OrderReconciliation/GetBoard', { From: a, To: b, CustomerId: rcb.cus || null, BranchId: Store.ctx.branch }).then(x => {
      if (rcb.key !== key || !el.isConnected) return;
      const body = el.querySelector('#rcBody'); if (!body) return;
      if (!x.ok || !x.data) { el.querySelector('#rcDash').innerHTML = ''; body.innerHTML = failBox(x.message); return; }
      rcb.data = x.data; rcb.edits = {}; rcb.sel = new Set(); rcDraw(el, f, canEdit, canClose);
    });
  }
  function rcReload(el, f) { rcb.key = ''; bust(); reconBoard(el, f); }
  // Lọc từ biểu đồ: bấm lần nữa = bỏ; chuyển bảng sang Tất cả (mọi trạng thái của ngày / điểm / lý do đó) và cuộn tới bảng.
  function rcSetF(el, f, canEdit, canClose, k, v) {
    if (rcb.flt[k] === v) delete rcb.flt[k]; else rcb.flt[k] = v;
    rcb.tab = 'all'; rcb.page = 1; rcTable(el, f, canEdit, canClose);
    const w = el.querySelector('#rcWork'); if (w) w.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }
  function rcGoTab(el, f, canEdit, canClose, t) {
    rcb.tab = t; rcb.flt = {}; rcb.page = 1; rcTable(el, f, canEdit, canClose);
    const w = el.querySelector('#rcWork'); if (w) w.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }
  function rcDraw(el, f, canEdit, canClose) {
    const d = rcb.data, rows = d.listRow || [], dash = el.querySelector('#rcDash'); if (!dash) return;
    const S = (list, fn) => list.reduce((s, r) => s + (Number(fn(r)) || 0), 0), by = k => rows.filter(r => rcSt(r) === k);
    const unit = r => Number(r.unitAmount) || 0;
    const vOrd = S(rows, r => r.ordered * unit(r)), vClosed = S(by('CLOSED'), rcAmount), vConf = S(by('CONFIRMED'), rcAmount);
    const vOpen = S(rows.filter(r => ['PENDING', 'VARIANCE'].includes(rcSt(r))), rcAmount);
    const vFault = S(rows, r => rcFault(r) * unit(r)), sFault = S(rows, rcFault), vShort = S(rows, r => Math.max(0, r.ordered - r.accepted) * unit(r));
    const tot = vClosed + vConf + vOpen, w = v => vOrd > 0 ? Math.max(0, Math.min(100, v / vOrd * 100)) : 0;
    const nP = by('PENDING').length, nV = by('VARIANCE').length, nC = by('CONFIRMED').length;
    const money = `<div class="card panel rc-money"><div class="panel-title">Doanh thu đối soát trong kỳ <span class="rc-desc">tiền = (khách nhận − lỗi Delicare) × đơn giá lúc chốt đơn</span></div>
      <div class="rc-m4"><button type="button" class="rc-m" data-rctab="all"><span class="l">Theo số đặt</span><b>${rcMoney(vOrd)}</b><span class="s">${U.num(S(rows, r => r.ordered))} suất · ${U.num(rows.length)} đơn</span></button>
        <button type="button" class="rc-m" data-rctab="CLOSED"><span class="l">Đã chốt</span><b class="ok">${rcMoney(vClosed)}</b><span class="s">${rcPct(vClosed, tot, 0)} · vào bảng kê</span></button>
        <button type="button" class="rc-m" data-rctab="CONFIRMED"><span class="l">Chờ chốt</span><b>${rcMoney(vConf)}</b><span class="s">${U.num(nC)} đơn đã xác nhận</span></button>
        <button type="button" class="rc-m" data-rctab="${nV || !nP ? 'VARIANCE' : 'PENDING'}"><span class="l">Còn treo</span><b class="warn">${rcMoney(vOpen)}</b><span class="s">${U.num(nP + nV)} đơn chưa xác nhận</span></button></div>
      <div class="rc-bar" role="img" aria-label="Thanh chia doanh thu"><i style="width:${w(vClosed)}%;background:#6F9131"></i><i style="width:${w(vConf)}%;background:#A9C27A"></i><i style="width:${w(vOpen)}%;background:#F0B567"></i><i style="width:${w(vShort)}%;background:#E8C9C5"></i><i style="width:${w(vFault)}%;background:#B42318"></i></div>
      <div class="rc-legend"><span style="--c:#6F9131">Đã chốt</span><span style="--c:#A9C27A">Chờ chốt</span><span style="--c:#F0B567">Còn treo</span><span style="--c:#E8C9C5">Khách nhận ít hơn đặt ${rcMoney(vShort)}</span><span style="--c:#B42318">Giảm trừ lỗi Delicare ${rcMoney(vFault)} (${U.num(sFault)} suất)</span></div></div>`;
    const okAll = rows.filter(r => rcSt(r) === 'PENDING' && r.hasPod && r.orderStatus === 'Delivered' && !rcEdited(r));
    const conf = by('CONFIRMED');
    const btn = canClose ? `<button class="btn sm orange" id="rcClose" ${conf.length ? '' : 'disabled'}>${I('approve')} Chốt ${U.num(conf.length)} đơn – ${rcMoney(vConf)}</button>`
      : canEdit ? `<button class="btn sm primary" id="rcOkAll" ${okAll.length ? '' : 'disabled'}>${I('check')} Xác nhận ${U.num(okAll.length)} đơn khớp số</button>` : '';
    const step = (k, n, t, ds) => `<button type="button" class="rc-st ${n ? 'w' : ''}" data-rctab="${k}"><b class="${n ? '' : 'z'}">${U.num(n)}</b><span class="t">${t}</span><span class="d">${ds}</span></button>`;
    const left = nP + nV + nC;
    const work = `<div class="card panel rc-job"><div class="panel-title rc-jt">Việc đối soát ${btn}</div>
      <div class="rc-steps">${step('PENDING', nP, '① Chờ xác nhận', 'Điểm phát / bot "Đã phục vụ đủ"')}${step('VARIANCE', nV, '② Có chênh lệch', 'Nhận ≠ đặt hoặc lỗi Delicare – kiểm, chọn lý do')}${step('CONFIRMED', nC, '③ Chờ chốt', 'Kế toán chốt · khớp số tự chốt sau 24 giờ')}</div>
      <div class="small muted mt">${left ? 'Bảng kê tháng chỉ lấy đơn đã chốt – còn ' + U.num(left) + ' đơn chưa chốt trong kỳ.' : rows.length ? 'Kỳ này đã chốt hết – sẵn sàng bảng kê tháng.' : 'Chưa có đơn giao trong kỳ.'}</div></div>`;
    // Biểu đồ theo ngày (giữ UI-6.8) + % nhận so đặt trên cột + chấm cam ngày còn đơn chưa chốt; bấm cột → lọc ngày.
    const days = d.listDay || [], dk = days.map(x => U.day(x.date)), ord = days.map(x => Number(x.ordered) || 0), acc = days.map(x => Number(x.accepted) || 0);
    const dayRows = dk.map(k => rows.filter(r => U.day(r.mealDate) === k)), open = dayRows.map(l => l.filter(r => rcSt(r) !== 'CLOSED').length), dFault = dayRows.map(l => S(l, rcFault));
    const chartDay = `<div class="card panel"><div class="panel-title">Đặt – Giao – Nhận theo ngày ăn <span class="rc-desc">% = khách nhận so với đặt · chấm cam = ngày còn đơn chưa chốt · bấm cột để lọc đơn ngày đó</span></div>` + UI.combo(dk.map(k => U.date(k).slice(0, 5)),
      [{ name: 'Đặt', type: 'bar', role: 'order', values: ord }, { name: 'Giao', type: 'line', role: 'deliver', values: days.map(x => Number(x.delivered) || 0) }, { name: 'Khách nhận', type: 'line', role: 'receive', dashed: true, values: acc }],
      { title: 'Đặt – Giao – Nhận theo ngày ăn', unit: 'suất', h: 250,
        topText: i => { if (!ord[i]) return null; const p = (acc[i] - ord[i]) / ord[i] * 100; return Math.abs(p) >= 0.05 ? { t: (p > 0 ? '+' : '') + U.num(p, 2) + '%', c: p < 0 ? '#B42318' : 'var(--net-green-t,#4F6B1F)' } : null; },
        marks: i => open[i] > 0, onPick: i => dk[i] && rcSetF(el, f, canEdit, canClose, 'day', dk[i]),
        tipExtra: i => { const g = acc[i] - ord[i]; return 'Nhận − Đặt: ' + (g > 0 ? '+' : '') + U.num(g) + (ord[i] ? ' (' + U.num(g / ord[i] * 100, 2) + '%)' : '') + (dFault[i] ? '\nLỗi Delicare: ' + U.num(dFault[i]) + ' suất' : '') + (open[i] ? '\n' + U.num(open[i]) + ' đơn chưa chốt' : '') + '\nBấm để lọc đơn ngày này'; } }) + '</div>';
    // Chuỗi 5 khâu (giữ) + số hụt / dư giữa khâu; bấm Giao / Khách nhận → lọc đơn hụt ở khâu đó (khâu sản xuất chỉ có số tổng).
    const CH = ['Đặt', 'Sản xuất', 'Đóng gói', 'Giao', 'Khách nhận'], tc = (d.listChain || [0, 0, 0, 0, 0]).map(v => Number(v) || 0), aSum = S(rows, r => r.accepted), oSum = S(rows, r => r.ordered);
    const gaps = tc.map((v, i) => { if (!i) return null; const g = v - tc[i - 1]; return { t: CH[i - 1] + ' → ' + CH[i] + ': ' + (g > 0 ? '+' : '') + U.num(g) + ' (' + rcPct(g, tc[i - 1], 2) + ')' + (i === 1 && g > 0 ? ' · nấu dư' : ''), c: g < 0 ? '#C2620A' : '#7D8590' }; });
    const loss = [3, 4].map(i => { const g = tc[i] - tc[i - 1], k = i === 3 ? 'pack' : 'recv'; return `<button type="button" class="rc-loss ${g < 0 ? 'bad' : ''} ${rcb.flt.gap === k ? 'on' : ''}" data-rcgap="${k}" ${g < 0 ? '' : 'disabled'}><span class="small muted">${CH[i - 1]} → ${CH[i]}</span><b>${g > 0 ? '+' : ''}${U.num(g)}</b><span class="small muted">${rcPct(g, tc[i - 1], 2)}${g < 0 ? ' · bấm xem đơn hụt' : ''}</span></button>`; }).join('');
    const chain = `<div class="card panel"><div class="panel-title">Chuỗi Đặt → Sản xuất → Đóng gói → Giao → Nhận <span class="rc-desc">suất cả kỳ · bấm khoản hụt để xem đơn bị hụt ở khâu đó</span></div>` + UI.hbars(CH, [{ name: 'Suất cả kỳ', values: tc, colors: ['#8DBBE8', '#2F6FC4', '#2F6FC4', '#2F6FC4', '#5E7F22'] }],
      { title: 'Chuỗi Đặt → Sản xuất → Đóng gói → Giao → Nhận', unit: 'suất', h: 250, labelHead: 'Khâu', legend: false, gaps, topText: i => ({ t: U.num(tc[i]), c: '#29352D' }),
        onPick: i => { if (i === 3 && tc[3] < tc[2]) rcSetF(el, f, canEdit, canClose, 'gap', 'pack'); else if (i === 4 && tc[4] < tc[3]) rcSetF(el, f, canEdit, canClose, 'gap', 'recv'); },
        tipExtra: i => i > 0 && tc[i - 1] ? 'So với ' + CH[i - 1] + ': ' + U.num(tc[i] - tc[i - 1]) + ' (' + rcPct(tc[i] - tc[i - 1], tc[i - 1], 2) + ')' : '' })
      + `<div class="rc-losses">${loss}</div><div class="small muted mt">Khách nhận so với đặt: <b>${rcPct(aSum, oSum, 2)}</b> · Hụt từ Giao → Nhận là khách từ chối / trả lại khi bàn giao.</div></div>`;
    // Hàng 3: điểm giao hụt nhiều nhất (khách nhận − lỗi Delicare − đặt) + giảm trừ lỗi Delicare theo lý do – tính từ listRow.
    const byL = {}; rows.forEach(r => { const k = r.locationName || '(không rõ điểm giao)', o = byL[k] || (byL[k] = { k, cus: r.customerName, o: 0, g: 0, c: 0 }); o.o += Number(r.ordered) || 0; o.g += (Number(r.accepted) || 0) - rcFault(r) - (Number(r.ordered) || 0); if (Number(r.accepted) !== Number(r.ordered) || rcFault(r)) o.c++; });
    const L = Object.values(byL).filter(x => x.g < 0).sort((p, q) => p.g - q.g).slice(0, 6);
    const locs = `<div class="card panel"><div class="panel-title">Điểm giao hụt nhiều nhất <span class="rc-desc">suất (khách nhận − lỗi Delicare) so với đặt · bấm để lọc</span></div>${L.length ? UI.hbars(L.map(x => x.k), [{ name: 'Suất hụt', values: L.map(x => -x.g), color: '#D9822B' }],
      { title: 'Điểm giao hụt nhiều nhất', unit: 'suất', h: Math.max(140, 40 + L.length * 34), legend: false, labelHead: 'Điểm giao', topText: i => ({ t: U.num(L[i].g) + ' · ' + rcPct(-L[i].g, L[i].o, 1) + ' · ' + U.num(L[i].c) + ' đơn', c: '#29352D' }),
        onPick: i => L[i] && rcSetF(el, f, canEdit, canClose, 'loc', L[i].k), tipExtra: i => L[i] ? (L[i].cus || '') + '\n' + rcPct(-L[i].g, L[i].o, 1) + ' so với đặt · ' + U.num(L[i].c) + ' đơn lệch' : '' }) : '<div class="muted small mt">Không có điểm giao hụt trong kỳ.</div>'}</div>`;
    const byR = {}; rows.filter(r => rcFault(r) > 0).forEach(r => { const k = rcVal(r, 'faultReason') || RC_NO_REASON, o = byR[k] || (byR[k] = { k, s: 0, v: 0, c: 0 }); o.s += rcFault(r); o.v += rcFault(r) * unit(r); o.c++; });
    const R = Object.values(byR).sort((p, q) => q.v - p.v);
    const rsn = `<div class="card panel"><div class="panel-title">Giảm trừ do lỗi Delicare theo lý do <span class="rc-desc">tiền không thu được · bấm để lọc</span></div>${R.length ? UI.hbars(R.map(x => RC_FL.reason[2](x.k)), [{ name: 'Tiền giảm trừ', values: R.map(x => Math.round(x.v)), colors: R.map(x => x.k === RC_NO_REASON ? '#F0B567' : '#B42318') }],
      { title: 'Giảm trừ do lỗi Delicare theo lý do', unit: '₫', h: Math.max(140, 40 + R.length * 34), legend: false, labelHead: 'Lý do', topText: i => ({ t: rcMoney(R[i].v) + ' ₫ · ' + U.num(R[i].s) + ' suất · ' + U.num(R[i].c) + ' đơn', c: '#29352D' }),
        onPick: i => R[i] && rcSetF(el, f, canEdit, canClose, 'reason', R[i].k) }) : '<div class="muted small mt">Không có lỗi Delicare trong kỳ.</div>'}</div>`;
    dash.innerHTML = rows.length ? `<div class="rc-r1">${canEdit && !canClose ? work + money : money + work}</div><div class="rc-r2">${chartDay}${chain}</div><div class="rc-r3">${locs}${rsn}</div>`
      : `<div class="rc-r1">${canEdit && !canClose ? work + money : money + work}</div>`;
    dash.querySelectorAll('[data-rctab]').forEach(b => b.onclick = () => rcGoTab(el, f, canEdit, canClose, b.dataset.rctab));
    dash.querySelectorAll('[data-rcgap]').forEach(b => b.onclick = () => rcSetF(el, f, canEdit, canClose, 'gap', b.dataset.rcgap));
    const ok = dash.querySelector('#rcOkAll'); if (ok) ok.onclick = () => rcConfirm(el, f, okAll.map(r => ({ orderId: r.orderId })), `Xác nhận <b>${okAll.length}</b> đơn khớp số (khách nhận = đặt, không lỗi)? Phục vụ ghi bằng số khách nhận.`);
    const cl = dash.querySelector('#rcClose'); if (cl) cl.onclick = () => UI.confirm(`Chốt <b>${U.num(conf.length)}</b> đơn – <b>${U.money(Math.round(vConf))}</b>. Sau khi chốt không sửa được số liệu; đơn vào bảng kê tháng.`, note => Store.act('OrderReconciliation/CloseMany', { json: { listReconciliationId: conf.map(r => r.reconciliationId), remark: note || null }, tables: ['OrderReconciliation', 'Order'] }).then(x => { if (!x.ok) return; rcResult(x); rcReload(el, f); }), { input: 'Ghi chú (bắt buộc khi chênh lệch vượt ngưỡng)', ok: 'Chốt đối soát', title: 'Chốt đối soát' });
    rcTable(el, f, canEdit, canClose);
  }
  function rcExport() {
    const d = rcb.data; if (!d) return UI.toast('Chưa tải xong dữ liệu', 'err');
    const rows = (d.listRow || []).filter(r => rcPass(r));
    const cols = [['so', 'Số đơn', r => r.orderNumber || ''], ['ngay', 'Ngày ăn', r => U.date(U.day(r.mealDate))], ['kh', 'Khách hàng', r => r.customerName || ''], ['dg', 'Điểm giao', r => r.locationName || ''],
      ['dat', 'Đặt', r => r.ordered], ['giao', 'Giao', r => r.delivered], ['nhan', 'Khách nhận', r => r.accepted], ['pv', 'Phục vụ', r => rcVal(r, 'served') != null ? rcVal(r, 'served') : r.accepted], ['tra', 'Trả về', r => rcVal(r, 'returned') || 0],
      ['loi', 'Lỗi Delicare', rcFault], ['ly', 'Lý do lỗi', r => rcFault(r) > 0 ? rcReasonName(rcVal(r, 'faultReason')) : ''], ['tinh', 'Tính tiền', rcBilled], ['tien', 'Thành tiền', rcAmount], ['tt', 'Trạng thái', r => RC_ST[rcSt(r)][0]], ['nguon', 'Nguồn', r => RC_SRC[r.source] || '']];
    const [a, b] = rcRange();
    U.csv(rows, cols.map(([k, label, fn]) => ({ k, label, col: k, text: fn })), 'DoiSoat_' + a.replace(/-/g, '') + '_' + b.replace(/-/g, '') + '.csv');
    UI.toast('Đã xuất ' + U.num(rows.length) + ' đơn', 'ok');
  }
  function rcTable(el, f, canEdit, canClose) {
    const tabsEl = el.querySelector('#rcTabs'), box = el.querySelector('#rcBody'); if (!tabsEl || !box || !rcb.data) return;
    const all = rcb.data.listRow || [];
    tabsEl.innerHTML = RC_TAB.map(([k, l, warn]) => { const n = all.filter(r => rcPass(r, 1) && (k === 'all' || rcSt(r) === k)).length; return `<button type="button" class="tab ${rcb.tab === k ? 'active' : ''}" data-rct="${k}">${l}<span class="dl-c ${warn && n ? 'w' : ''}">${U.num(n)}</span></button>`; }).join('');
    tabsEl.querySelectorAll('[data-rct]').forEach(t => t.onclick = () => { rcb.tab = t.dataset.rct; rcb.page = 1; rcb.sel = new Set(); rcTable(el, f, canEdit, canClose); });
    const rows = all.filter(r => rcPass(r)), total = rows.length, pages = Math.max(1, Math.ceil(total / rcb.size));
    if (rcb.page > pages) rcb.page = pages;
    const from = total ? (rcb.page - 1) * rcb.size + 1 : 0, to = Math.min(rcb.page * rcb.size, total), view = rows.slice(from ? from - 1 : 0, to);
    const reasons = rcb.data.listFaultReason || [];
    const edit = r => canEdit && rcSt(r) !== 'CLOSED' && r.orderStatus === 'Delivered';
    const inp = (r, k) => edit(r) ? `<input class="rc-in ${rcVal(r, k) == null || (k === 'served' && !rcEdited(r) && r.served == null) ? 'pre' : ''}" data-rcin="${r.orderId}|${k}" inputmode="decimal" value="${rcVal(r, k) != null ? rcVal(r, k) : k === 'served' ? r.accepted : ''}" aria-label="${k === 'served' ? 'Phục vụ' : k === 'returned' ? 'Trả về' : 'Lỗi Delicare'}">` : `<span>${rcVal(r, k) != null && rcVal(r, k) !== 0 ? U.num(rcVal(r, k)) : (k === 'served' ? U.num(r.accepted) : '<span class="muted">–</span>')}</span>`;
    const body = view.map(r => {
      const fault = rcFault(r), lines = r.listLine || [], opened = rcb.open.has(r.orderId), st = RC_ST[rcSt(r)];
      const tr = `<tr class="${rcEdited(r) ? 'chg' : ''}${rcb.sel.has(r.orderId) ? ' dl-on' : ''}" data-rcr="${r.orderId}">
        <td class="dl-ck">${edit(r) ? `<input type="checkbox" data-rcs="${r.orderId}" ${rcb.sel.has(r.orderId) ? 'checked' : ''} aria-label="Chọn dòng">` : ''}</td>
        <td class="nw">${lines.length ? `<span class="rc-chev" data-rco="${r.orderId}" title="Xem theo buổi / lựa chọn">${opened ? '▾' : '▸'}</span>` : '<span class="rc-chev"></span>'}<a href="javascript:void 0" data-rcd="${r.orderId}">${esc(r.orderNumber || '')}</a><div class="small muted rc-ind">${rcDm(r.mealDate)}</div></td>
        <td>${esc(r.customerName || '')}<div class="small muted">${esc(r.locationName || '')}</div></td>
        <td class="num">${U.num(r.ordered)}</td>
        <td class="num">${Number(r.delivered) !== Number(r.ordered) ? `<span class="bad">${U.num(r.delivered)}</span>` : U.num(r.delivered)}</td>
        <td class="num"><b class="${Number(r.accepted) !== Number(r.delivered) ? 'bad' : ''}">${U.num(r.accepted)}</b>${(r.listPhoto || []).length ? `<div><button type="button" class="lk small" data-rcph="${r.orderId}" title="Ảnh biên bản giao nhận">${U.num(r.listPhoto.length)} ảnh</button></div>` : ''}</td>
        <td class="num">${lines.length ? `<span>${U.num(rcVal(r, 'served') != null ? rcVal(r, 'served') : r.accepted)}</span>` : inp(r, 'served')}</td>
        <td class="num">${inp(r, 'returned')}</td>
        <td class="num">${inp(r, 'fault')}</td>
        <td>${fault > 0 ? (edit(r) ? `<select class="rc-sel ${rcVal(r, 'faultReason') ? '' : 'need'}" data-rcin="${r.orderId}|faultReason" aria-label="Lý do lỗi"><option value="">— Chọn lý do —</option>${reasons.map(x => `<option value="${x.code}" ${rcVal(r, 'faultReason') === x.code ? 'selected' : ''}>${esc(x.name)}</option>`).join('')}</select>` : esc(rcReasonName(r.faultReason))) : '<span class="muted">–</span>'}</td>
        <td class="num"><b>${U.num(rcBilled(r))}</b></td>
        <td class="num nw">${U.num(rcAmount(r), 0)}</td>
        <td class="nw"><span class="badge ${st[1]}">${st[0]}</span>${r.reconciliationId && rcSt(r) === 'CLOSED' ? ` <button class="btn xs" data-rcp="${r.reconciliationId}" title="In biên bản đối soát" aria-label="In biên bản đối soát">${I('print')}</button>` : ''}<div class="small muted">${esc(RC_SRC[r.source] || '')}</div></td></tr>`;
      const sub = lines.length && opened ? lines.map(l => `<tr class="opt"><td></td><td colspan="2" class="rc-ind2">${esc(MEAL_VI2(l.mealType))}${l.menuOptionNo ? ' · Lựa chọn ' + l.menuOptionNo : ''} · ${U.money(l.unitPrice)}/suất</td><td class="num">${U.num(l.quantity)}</td><td></td><td></td><td class="num">${edit(r) ? `<input class="rc-in" data-rcl="${r.orderId}|${l.orderLineId}" inputmode="decimal" value="${rcLine(r, l)}" aria-label="Phục vụ theo buổi">` : U.num(rcLine(r, l))}</td><td colspan="6"></td></tr>`).join('') : '';
      return tr + sub;
    }).join('');
    const sum = fn => rows.reduce((s, r) => s + (Number(fn(r)) || 0), 0);
    const toks = Object.entries(rcb.flt).map(([k, v]) => `<span class="dl-tok"><b>${RC_FL[k][0]}:</b> <span>${esc(RC_FL[k][2](v))}</span><button type="button" data-rcunf="${k}" aria-label="Bỏ lọc">✕</button></span>`).join('');
    const selN = rcb.sel.size;
    const tool = selN && canEdit ? `<div class="dl-bulk rc-bulk"><span class="dl-bn">Đã chọn <b>${U.num(selN)}</b> đơn</span><span class="dl-bb"><button class="btn sm primary" id="rcSel">${I('check')} Xác nhận ${U.num(selN)} đơn</button></span><button type="button" class="btn sm" id="rcUnsel">Bỏ chọn</button></div>`
      : `<div class="toolbar dl-tool"><div class="dl-search">${U.icon('search')}<input class="input" id="rcQ" placeholder="Tìm số đơn, khách, điểm giao…" value="${esc(rcb.q)}" aria-label="Tìm kiếm">${rcb.q ? '<button type="button" class="dl-qx" id="rcQx" aria-label="Xóa tìm">✕</button>' : ''}</div>${toks ? '' : '<span class="small muted rc-hint">Bấm vào biểu đồ phía trên để lọc theo ngày, điểm giao, lý do, khâu hụt</span>'}<span class="grow"></span><span class="dl-res">${U.num(total)} đơn</span></div>${toks ? `<div class="dl-toks">${toks}<button type="button" class="lk" id="rcClr">Xóa lọc</button></div>` : ''}`;
    const nums = Array.from({ length: pages }, (_, i) => i + 1).filter(p => p === 1 || p === pages || Math.abs(p - rcb.page) <= 1).map((p, i, a) => (i && p - a[i - 1] > 1 ? '<span>…</span>' : '') + `<button data-rcpg="${p}" class="${p === rcb.page ? 'active' : ''}">${p}</button>`).join('');
    const cnt = `<span class="dl-cnt"><b>${U.num(from)}–${U.num(to)}</b> / ${U.num(total)} đơn</span>`;
    const pager = !total ? '' : total <= 10 ? `<div class="pager dl-pager">${cnt}</div>` : `<div class="pager dl-pager"><span class="dl-left">${cnt}<span class="dl-sep">·</span><select class="select" id="rcSize" aria-label="Số dòng mỗi trang">${[10, 20, 50, 100].map(s => `<option ${s === rcb.size ? 'selected' : ''}>${s}</option>`).join('')}</select> dòng/trang</span><span class="pages"><button data-rcpg="${rcb.page - 1}" ${rcb.page <= 1 ? 'disabled' : ''} aria-label="Trang trước">‹</button>${nums}<button data-rcpg="${rcb.page + 1}" ${rcb.page >= pages ? 'disabled' : ''} aria-label="Trang sau">›</button></span></div>`;
    const viewEditable = view.filter(edit), allSel = viewEditable.length && viewEditable.every(r => rcb.sel.has(r.orderId));
    box.innerHTML = `${tool}
      ${total ? `<div class="table-wrap"><table class="table dc-table rc-grid no-card"><thead><tr><th class="dl-ck">${canEdit && viewEditable.length ? `<input type="checkbox" id="rcSelAll" ${allSel ? 'checked' : ''} aria-label="Chọn cả trang">` : ''}</th><th>Đơn · ngày ăn</th><th>Khách / điểm giao</th><th class="num">Đặt</th><th class="num">Giao</th><th class="num">Khách nhận</th><th class="num" title="Mặc định = khách nhận; để dự báo, không tính tiền">Phục vụ ⓘ</th><th class="num">Trả về</th><th class="num">Lỗi do Delicare</th><th>Lý do lỗi</th><th class="num">Tính tiền</th><th class="num">Thành tiền</th><th>Trạng thái</th></tr></thead><tbody>${body}</tbody>
        <tfoot><tr><td></td><td colspan="2">Tổng ${U.num(total)} đơn</td><td class="num">${U.num(sum(r => r.ordered))}</td><td class="num">${U.num(sum(r => r.delivered))}</td><td class="num">${U.num(sum(r => r.accepted))}</td><td></td><td class="num">${U.num(sum(r => rcVal(r, 'returned')))}</td><td class="num">${U.num(sum(rcFault))}</td><td></td><td class="num">${U.num(sum(rcBilled))}</td><td class="num nw">${U.num(sum(rcAmount), 0)}</td><td></td></tr></tfoot></table></div>`
        : `<div class="empty">${rcb.tab === 'VARIANCE' && !Object.keys(rcb.flt).length && !rcb.q ? 'Không còn đơn chênh lệch trong kỳ.' : 'Không có đơn phù hợp.'}${Object.keys(rcb.flt).length || rcb.q ? ' <button type="button" class="lk" id="rcClr2">Xóa tìm kiếm và bộ lọc</button>' : ''}</div>`}
      ${pager}
      <div class="small muted rc-foot"><span class="rc-sw"></span> dòng đã sửa (tự chọn) · Tiền = (Khách nhận − Lỗi Delicare) × đơn giá cố định lúc chốt đơn · Phục vụ mặc định = khách nhận, chỉ để dự báo · Enter = xuống dòng dưới cùng cột · Điểm phát bấm "Đã phục vụ đủ" trên bot sau bữa → đơn tự xác nhận.</div>`;
    const redraw = () => rcTable(el, f, canEdit, canClose);
    // GV-1.8 (D-213 i): KD xem ảnh biên bản ngay ở Đối soát.
    box.querySelectorAll('[data-rcph]').forEach(b => b.onclick = e => { e.stopPropagation(); const r = all.find(z => z.orderId === b.dataset.rcph); if (r && APP.gvTrip) APP.gvTrip.photos({ customerName: r.customerName, locationName: r.locationName, accepted: r.accepted, traysReturned: 0, listPhoto: r.listPhoto }); });
    const q = box.querySelector('#rcQ'); if (q) q.oninput = () => { rcb.q = q.value; rcb.page = 1; redraw(); const n = el.querySelector('#rcQ'); if (n) { n.focus(); n.setSelectionRange(n.value.length, n.value.length); } };
    const qx = box.querySelector('#rcQx'); if (qx) qx.onclick = () => { rcb.q = ''; rcb.page = 1; redraw(); };
    [box.querySelector('#rcClr'), box.querySelector('#rcClr2')].forEach(b => { if (b) b.onclick = () => { rcb.flt = {}; rcb.q = ''; rcb.page = 1; redraw(); }; });
    box.querySelectorAll('[data-rcunf]').forEach(b => b.onclick = () => { delete rcb.flt[b.dataset.rcunf]; rcb.page = 1; redraw(); });
    box.querySelectorAll('[data-rcpg]').forEach(b => b.onclick = () => { rcb.page = +b.dataset.rcpg; redraw(); el.querySelector('#rcWork').scrollIntoView({ block: 'start' }); });
    const sz = box.querySelector('#rcSize'); if (sz) sz.onchange = () => { rcb.size = +sz.value; rcb.page = 1; try { localStorage.setItem(RC_SIZE_KEY, rcb.size); } catch (e) { /* bỏ qua */ } redraw(); };
    box.querySelectorAll('[data-rcd]').forEach(a => a.onclick = () => APP.openDetail('Order', a.dataset.rcd));
    box.querySelectorAll('[data-rcp]').forEach(b => b.onclick = () => Store.download('OrderReconciliation/Print', { id: b.dataset.rcp }));
    box.querySelectorAll('[data-rco]').forEach(s => s.onclick = () => { const id = s.dataset.rco; rcb.open.has(id) ? rcb.open.delete(id) : rcb.open.add(id); redraw(); });
    if (!canEdit) return;
    const byId = id => all.find(r => r.orderId === id);
    // Sửa số → dòng tô vàng + tự chọn; vẽ lại khối tiền / lý do theo số đang sửa.
    const afterEdit = () => rcDraw(el, f, canEdit, canClose);
    box.querySelectorAll('[data-rcs]').forEach(c => c.onchange = () => { c.checked ? rcb.sel.add(c.dataset.rcs) : rcb.sel.delete(c.dataset.rcs); redraw(); });
    const sa = box.querySelector('#rcSelAll'); if (sa) sa.onchange = () => { viewEditable.forEach(r => sa.checked ? rcb.sel.add(r.orderId) : rcb.sel.delete(r.orderId)); redraw(); };
    const un = box.querySelector('#rcUnsel'); if (un) un.onclick = () => { rcb.sel = new Set(); redraw(); };
    box.querySelectorAll('[data-rcin]').forEach(x => {
      const [id, k] = x.dataset.rcin.split('|');
      const apply = () => {
        const r = byId(id); if (!r) return;
        const v = k === 'faultReason' ? x.value : (x.value.trim() === '' ? null : Number(x.value.replace(',', '.')));
        const base = k === 'served' ? (r.served != null ? r.served : r.accepted) : r[k];
        const e = rcb.edits[id] || (rcb.edits[id] = {});
        if ((v ?? null) === (base ?? null)) delete e[k]; else e[k] = v;
        if (!Object.keys(e).length) delete rcb.edits[id];
        if (rcEdited(r)) rcb.sel.add(id);
      };
      x.onchange = () => { apply(); afterEdit(); };
      x.onkeydown = ev => {
        if (ev.key !== 'Enter') return; ev.preventDefault(); apply();
        const list = [...box.querySelectorAll(`[data-rcin$="|${k}"]`)], i = list.indexOf(x), next = list[i + 1];
        const nid = next && next.dataset.rcin; afterEdit();
        if (nid) { const n = el.querySelector(`[data-rcin="${nid}"]`); if (n) { n.focus(); n.select && n.select(); } }
      };
    });
    box.querySelectorAll('[data-rcl]').forEach(x => x.onchange = () => {
      const [id, lid] = x.dataset.rcl.split('|'), r = byId(id), e = rcb.edits[id] || (rcb.edits[id] = {});
      e.lines = Object.assign({}, e.lines, { [lid]: Number(x.value) || 0 });
      e.served = (r.listLine || []).reduce((s, l) => s + rcLine(r, l), 0); rcb.sel.add(id); afterEdit();
    });
    const item = r => {
      const e = rcb.edits[r.orderId] || {}, o = { orderId: r.orderId };
      if (e.served !== undefined) o.servedQuantity = e.served;
      const ret = rcVal(r, 'returned'), fault = rcVal(r, 'fault');
      if (ret != null) o.returnedQuantity = ret;
      if (fault != null) { o.delicareFaultQuantity = fault; o.faultReason = rcVal(r, 'faultReason') || null; }
      if (r.listLine && r.listLine.length && (e.lines || r.listLine.some(l => l.served != null))) o.listLine = r.listLine.map(l => ({ orderLineId: l.orderLineId, servedQuantity: rcLine(r, l) }));
      return o;
    };
    const sel = box.querySelector('#rcSel'); if (sel) sel.onclick = () => {
      const list = [...rcb.sel].map(byId).filter(r => r && edit(r));
      if (!list.length) return UI.toast('Chưa chọn dòng nào', 'err');
      const bad = list.find(r => rcFault(r) > 0 && !rcVal(r, 'faultReason'));
      if (bad) return UI.toast('Đơn ' + esc(bad.orderNumber) + ': chọn lý do lỗi Delicare', 'err');
      rcConfirm(el, f, list.map(item), `Xác nhận <b>${list.length}</b> đơn đã chọn?`);
    };
  }
  const MEAL_VI2 = t => ({ SANG: 'Sáng', TRUA: 'Trưa', TOI: 'Tối', DEM: 'Đêm' })[String(t || '').toUpperCase()] || t || '';
  function rcLine(r, l) { const e = rcb.edits[r.orderId]; return e && e.lines && e.lines[l.orderLineId] !== undefined ? e.lines[l.orderLineId] : l.served != null ? Number(l.served) : Number(l.quantity); }
  function rcResult(x) {
    const d = x.data || {};
    UI.toast(esc((x.res && x.res.responseMessage) || 'Đã lưu'), d.failed ? 'warn' : 'ok');
    if ((d.listError || []).length) {
      const no = id => ((rcb.data.listRow || []).find(r => r.orderId === id || r.reconciliationId === id) || {}).orderNumber || id;
      UI.modal({ title: 'Dòng chưa lưu được', body: `<div class="small">${d.listError.map(e => `<div class="mb"><b>${esc(no(e.id))}</b>: ${esc(e.message || '')}</div>`).join('')}</div>`, foot: '<button class="btn primary" data-close>Đóng</button>' });
    }
  }
  function rcConfirm(el, f, items, msg) {
    if (!items.length) return UI.toast('Chưa chọn dòng nào', 'err');
    UI.confirm(msg, () => Store.act('OrderReconciliation/ReconcileMany', { json: { listItem: items }, tables: ['OrderReconciliation', 'Order'] }).then(x => {
      if (!x.ok) return; rcResult(x); rcb.sel = new Set(); rcReload(el, f);
    }), { ok: 'Xác nhận', title: 'Xác nhận đối soát' });
  }
  APP.register('crm-reconciliation', (el, f, params) => {
    if (Store.isLive) return reconBoard(el, f, params);

    const rows = Store.rows('OrderReconciliation');
    // Chuỗi Đặt → SX → Đóng → Giao → Nhận theo ngày ăn – 10 ngày ăn gần nhất có đối soát (SX / đóng gói: máy chủ tính từ kế hoạch, mẻ, lệnh đóng gói của đơn).
    const byDay = U.group(rows.filter(r => (Store.get('Order', r.OrderId) || {}).MealDate), r => U.day(Store.get('Order', r.OrderId).MealDate));
    const days = Object.keys(byDay).sort().slice(-10);
    const CHAIN = [['Đặt', 'OrderedQuantity', UI.CHART_COLORS.order], ['Sản xuất', 'ProducedQty', UI.CHART_SEQ[2]], ['Đóng gói', 'PackedQty', UI.CHART_SEQ[3]], ['Giao', 'DeliveredQuantity', UI.CHART_COLORS.deliver], ['Nhận', 'AcceptedQuantity', UI.CHART_COLORS.receive]];
    // CHART-1 (D-94, D-86 b): 2 biểu đồ cạnh nhau (≥ 1200px; nhỏ hơn xếp dọc).
    function reconCharts(days, byDay, CHAIN) {
      const val = (d, k) => U.sum(byDay[d], k), ord = days.map(d => val(d, 'OrderedQuantity')), acc = days.map(d => val(d, 'AcceptedQuantity'));
      const left = UI.combo(days.map(d => U.date(d).slice(0, 5)), [
        { name: 'Đặt', type: 'bar', role: 'order', values: ord },
        { name: 'Giao', type: 'line', role: 'deliver', values: days.map(d => val(d, 'DeliveredQuantity')) },
        { name: 'Nhận', type: 'line', role: 'receive', dashed: true, values: acc }],
        { title: 'Đặt – Giao – Nhận theo ngày ăn', unit: 'suất', h: 240, tipExtra: i => { const g = acc[i] - ord[i]; return 'Chênh Nhận − Đặt: ' + (g > 0 ? '+' : '') + U.num(g) + (ord[i] ? ' (' + U.num(g / ord[i] * 100, 1) + '%)' : ''); } });
      const tot = CHAIN.map(([, k]) => days.reduce((a, d) => a + val(d, k), 0));
      const right = UI.hbars(CHAIN.map(([n]) => n), [{ name: 'Suất cả kỳ', values: tot, color: UI.CHART_COLORS.deliver }],
        { title: 'Chuỗi Đặt → Sản xuất → Đóng gói → Giao → Nhận', unit: 'suất', h: 240, labelHead: 'Khâu', tipExtra: i => i > 0 ? 'Hao hụt so với ' + CHAIN[i - 1][0] + ': ' + U.num(tot[i] - tot[i - 1]) + (tot[i - 1] ? ' (' + U.num((tot[i] - tot[i - 1]) / tot[i - 1] * 100, 1) + '%)' : '') : '' });
      return `<div class="dc-chart-pair"><div>${left}</div><div>${right}</div></div>`;
    }
    APP.genericList(el, f, {
      noAdd: true,
      top: `<div class="card panel mb"><div class="panel-head"><div><div class="panel-title">Chuỗi đối soát Đặt → Sản xuất → Đóng gói → Giao → Nhận</div><div class="panel-desc">Σ suất theo ngày ăn · ${days.length ? days.length + ' ngày ăn gần nhất có đối soát (' + U.date(days[0]) + ' – ' + U.date(days[days.length - 1]) + ')' : 'chưa có đối soát'} · chênh lệch = Nhận − Đặt</div></div></div>${days.length ? reconCharts(days, byDay, CHAIN) : '<div class="empty">Chưa có bản đối soát</div>'}</div>`,
      cols: [{ k: 'OrderId', label: 'Đơn hàng' }, { k: 'OrderedQuantity', label: 'Đặt', num: true }, { k: 'ProducedQty', label: 'Sản xuất', num: true }, { k: 'PackedQty', label: 'Đóng gói', num: true }, { k: 'DeliveredQuantity', label: 'Giao', num: true }, { k: 'AcceptedQuantity', label: 'Nhận', num: true }, { k: 'VariancePercent', label: 'Chênh lệch %', num: true, render: r => `<span class="${Math.abs(r.VariancePercent) > 1 ? 'bad' : 'up'}">${U.pct(r.VariancePercent, 2)}</span>` }, { k: 'FinalAmount', label: 'Giá trị chốt', num: true }, { k: 'Status', label: 'Trạng thái' }]
    });
    // Chế độ API: in biên bản đối soát (PDF) và chốt đối soát qua action nghiệp vụ.
    const canEdit = Store.perm(f.id).edit !== false;
    // Chế độ API: ghi suất thực tế phục vụ cho đơn Đã giao (OrderReconciliation/Reconcile) – nút đầu trang mở danh sách đơn chờ đối soát.
    if (Store.isLive && canEdit) {
      const ha = el.querySelector('.heading-actions');
      if (ha && !ha.querySelector('#rcNew')) { ha.insertAdjacentHTML('afterbegin', `<button class="btn primary" id="rcNew">${I('plus')} Ghi suất phục vụ</button>`); ha.querySelector('#rcNew').onclick = pendingReconcile; }
    }
    if (Store.isLive) APP.rowExtra(el, tr => {
      const r = Store.get('OrderReconciliation', tr.dataset.row), td = tr.querySelector('.actions'); if (!r || !td) return;
      td.insertAdjacentHTML('afterbegin', `<button class="btn xs" data-prt title="In biên bản đối soát (PDF)">${I('export')} In</button> ${r.Status !== 'Closed' && canEdit ? '<button class="btn xs" data-rec title="Ghi lại suất thực tế phục vụ">Ghi lại</button> ' : ''}${r.Status !== 'Closed' ? '<button class="btn xs orange" data-cls>Chốt</button> ' : ''}${r.Status === 'Closed' && canEdit ? '<button class="btn xs" data-reo title="Gửi yêu cầu mở lại đối soát – COO duyệt">Mở lại</button> ' : ''}`);
      // ACC-3 (D-131 g): mở lại đối soát đã chốt – lý do bắt buộc, COO duyệt (Phê duyệt › Mở lại đối soát).
      const reo = td.querySelector('[data-reo]');
      if (reo) reo.onclick = () => UI.modal({ title: 'Mở lại đối soát ' + esc(Store.label('Order', r.OrderId)), body: '<div class="small muted mb">Đối soát về Khớp / Chênh lệch, đơn về Đã giao sau khi COO duyệt. Kỳ kế toán đã khóa thì không mở được – lập chứng từ điều chỉnh.</div><textarea class="input" id="rcRe" rows="3" placeholder="Lý do mở lại (bắt buộc)…"></textarea>',
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="rcReOk">Gửi duyệt</button>',
        onMount: (m, close) => m.querySelector('#rcReOk').onclick = () => { const why = m.querySelector('#rcRe').value.trim(); if (!why) { UI.toast('Nhập lý do mở lại', 'warn'); return; }
          Store.act('OrderReconciliation/RequestReopen', { form: { Id: r.Id, Reason: why } }).then(x => { if (x.ok) { close(); UI.toast(esc((x.res && x.res.responseMessage) || 'Đã gửi duyệt'), 'ok'); } }); } });
      const rb = td.querySelector('[data-rec]'); if (rb) rb.onclick = () => reconcileForm({ orderId: r.OrderId, label: Store.label('Order', r.OrderId), ordered: r.OrderedQuantity, delivered: r.DeliveredQuantity, served: r.AcceptedQuantity });
      td.querySelector('[data-prt]').onclick = () => Store.download('OrderReconciliation/Print', { id: r.Id });
      const c = td.querySelector('[data-cls]'); if (c) c.onclick = () => UI.confirm('Chốt đối soát đơn <b>' + esc(Store.label('Order', r.OrderId)) + '</b>? Sau khi chốt không sửa được số liệu.', note => Store.act('OrderReconciliation/Close', { form: { Id: r.Id, Remark: note }, tables: ['OrderReconciliation', 'Order'] }).then(x => { if (x.ok) { UI.toast('Đã chốt đối soát', 'ok'); APP.refresh(); } }), { input: 'Ghi chú', ok: 'Chốt đối soát' });
    });
  });
  // Đơn Đã giao chờ đối soát → chọn đơn để ghi suất phục vụ.
  function pendingReconcile() {
    UI.modal({
      title: 'Đơn đã giao chờ đối soát', sub: 'Chọn đơn để ghi số suất thực tế phục vụ', size: 'lg',
      body: '<div id="rcList" class="muted small">Đang tải…</div>',
      onMount: (m, close) => Store.query('OrderReconciliation/GetPendingOrders').then(x => {
        const box = m.querySelector('#rcList'); if (!box || !box.isConnected) return;
        if (!x.ok) { box.innerHTML = failBox(x.message); return; }
        const list = x.list.filter(o => o.reconciliationStatus !== 'Closed');
        if (!list.length) { box.className = 'empty'; box.textContent = 'Không có đơn Đã giao nào đang chờ đối soát'; return; }
        box.className = 'table-wrap';
        box.innerHTML = `<table class="table dc-table dt"><thead><tr><th>Số đơn</th><th>Ngày ăn</th><th>Khách hàng</th><th class="num">Đặt</th><th class="num">Giao</th><th class="num">Khách nhận</th><th>Đối soát</th><th></th></tr></thead><tbody>${list.map((o, i) => `<tr><td>${esc(o.orderNumber || '')}</td><td>${U.date(o.mealDate)}</td><td>${esc(o.customerName || '')}</td><td class="num">${U.num(o.orderedQuantity)}</td><td class="num">${U.num(o.deliveredQuantity)}</td><td class="num">${U.num(o.podAcceptedQuantity)}</td><td>${o.reconciliationStatus ? UI.badge(o.reconciliationStatus, 'OrderReconciliation', 'Status') : '<span class="muted">Chưa ghi</span>'}</td><td class="actions"><button class="btn xs primary" data-i="${i}">Ghi suất</button></td></tr>`).join('')}</tbody></table>`;
        box.querySelectorAll('[data-i]').forEach(b => b.onclick = () => { const o = list[+b.dataset.i]; close(); reconcileForm({ orderId: o.orderId, label: o.orderNumber, ordered: o.orderedQuantity, delivered: o.deliveredQuantity, pod: o.podAcceptedQuantity }); });
      })
    });
  }
  // BIZ-1.4: lý do lỗi Delicare (khớp DeliveryCode.FaultReasons máy chủ).
  const RC_FAULT = [['SHORTAGE', 'Thiếu suất'], ['DAMAGED', 'Hỏng / đổ vỡ'], ['TEMPERATURE', 'Không đạt nhiệt độ'], ['WRONG_DISH', 'Sai món'], ['QUALITY', 'Chất lượng không đạt']];
  // Form ghi suất thực tế phục vụ: 0 ≤ phục vụ ≤ suất khách nhận; phục vụ + trả về + hủy ≤ suất khách nhận (backend kiểm tra lại).
  function reconcileForm(o) {
    const has = v => v !== null && v !== undefined;
    const def = has(o.served) ? o.served : (has(o.pod) ? o.pod : '');
    // ORD-OPT-1.7 (D-74 i): đơn đặt theo lựa chọn → ghi suất phục vụ từng dòng (loại suất × lựa chọn); tổng tự cộng, tiền = Σ suất × giá buổi.
    const optLines = Store.by('OrderLine', 'OrderId', o.orderId).filter(l => !l.IsDeleted).sort((a, b) => mealRank(a.MealType) - mealRank(b.MealType) || (a.MenuOptionNo || 0) - (b.MenuOptionNo || 0));
    const byLine = Store.isLive && optLines.length > 1 && optLines.some(l => l.MenuOptionNo);
    const lineHtml = byLine ? `<h3 class="mt">Suất phục vụ theo lựa chọn</h3><table class="table dc-table dt"><thead><tr><th>Loại suất</th><th>Lựa chọn</th><th class="num">Đặt</th><th class="num">Đơn giá</th><th class="num">Phục vụ</th></tr></thead><tbody>${optLines.map(l => `<tr><td>${UI.tag(l.MealType)}</td><td>${l.MenuOptionNo ? 'Lựa chọn ' + l.MenuOptionNo : '–'}</td><td class="num">${U.num(l.Quantity)}</td><td class="num">${U.money(l.UnitPrice)}</td><td class="num"><input type="number" min="0" step="any" class="input" style="width:100px;text-align:right" data-rcl="${l.Id}" value="${l.Quantity}"></td></tr>`).join('')}</tbody></table>` : '';
    UI.modal({
      title: 'Ghi suất thực tế phục vụ', sub: 'Đơn ' + esc(o.label || ''), size: byLine ? 'lg' : undefined,
      body: `<div class="kv mb"><div><label>Suất đặt</label><span>${U.num(o.ordered)}</span></div><div><label>Suất giao</label><span>${U.num(o.delivered)}</span></div>${has(o.pod) ? `<div><label>Khách nhận khi bàn giao</label><span>${U.num(o.pod)}</span></div>` : ''}</div>
        <div class="form-grid"><div class="field"><label>Suất phục vụ thực tế <span class="req">*</span></label><input type="number" min="0" step="any" class="input" id="rcServed" value="${def}"></div><div class="field"><label>Suất trả về</label><input type="number" min="0" step="any" class="input" id="rcRet"></div><div class="field"><label>Suất hủy</label><input type="number" min="0" step="any" class="input" id="rcWaste"></div><div class="field"><label>Suất trả lại / hủy do lỗi Delicare</label><input type="number" min="0" step="any" class="input" id="rcFault"></div><div class="field"><label>Lý do lỗi Delicare</label><select class="select" id="rcFaultReason"><option value="">— Chọn khi có suất lỗi —</option>${RC_FAULT.map(([c, l]) => `<option value="${c}">${l}</option>`).join('')}</select></div><div class="field full"><label>Ghi chú</label><textarea class="input" rows="2" id="rcNote" maxlength="2000"></textarea></div></div>${lineHtml}
        <div class="notice info mt small" id="rcBill"></div>
        <div class="small muted mt">Tính tiền theo <b>số khách ký nhận trừ suất lỗi Delicare</b> (thiếu, hỏng, không đạt nhiệt độ, sai món); khách không dùng hết không giảm tiền. Suất phục vụ thực tế chỉ để tham khảo và làm dự báo.${byLine ? ' Suất phục vụ = tổng các lựa chọn; tiền = Σ suất phục vụ × giá buổi.' : ''} Có thể ghi lại cho tới khi chốt đối soát.</div>`,
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="rcSave">${I('ok')} Lưu đối soát</button>`,
      onMount: (m, close) => {
        // KTS-1 (CS-E21-2): mở từ phản ánh (Ghi giảm trừ) / ghi lại đối soát – điền sẵn số đã ghi + lý do + ghi chú.
        const pre = (sel, v) => { if (has(v) && v !== '') m.querySelector(sel).value = v; };
        pre('#rcRet', o.ret); pre('#rcWaste', o.waste); pre('#rcFault', o.fault); pre('#rcFaultReason', o.faultReason); pre('#rcNote', o.note);
        const lineInputs = [...m.querySelectorAll('[data-rcl]')];
        const sumLines = () => { m.querySelector('#rcServed').value = lineInputs.reduce((a, x) => a + (Number(x.value) || 0), 0); };
        if (lineInputs.length) { m.querySelector('#rcServed').readOnly = true; lineInputs.forEach(x => x.addEventListener('input', sumLines)); sumLines(); }
        // BIZ-1.4 (D-77 d): hộp tính tiền – nhận · trả lại do lỗi Delicare · tính tiền · phục vụ (tham khảo).
        const bill = () => { const pod = Number(o.pod) || 0, f = Number(m.querySelector('#rcFault').value) || 0, sv = m.querySelector('#rcServed').value; m.querySelector('#rcBill').innerHTML = `${I('calc')}<div>Khách nhận <b>${U.num(pod)}</b> − lỗi Delicare <b>${U.num(f)}</b> = tính tiền <b>${U.num(Math.max(0, pod - f))}</b> suất · phục vụ (tham khảo) ${sv === '' ? '–' : U.num(Number(sv))}</div>`; };
        ['#rcFault', '#rcServed'].forEach(s => m.querySelector(s).addEventListener('input', bill)); lineInputs.forEach(x => x.addEventListener('input', bill)); bill();
        m.querySelector('#rcSave').onclick = () => {
        const val = sel => { const v = m.querySelector(sel).value; return v === '' ? null : Number(v); };
        const served = val('#rcServed'), ret = val('#rcRet'), waste = val('#rcWaste'), fault = val('#rcFault'), faultReason = m.querySelector('#rcFaultReason').value;
        if (fault !== null && (fault < 0 || (has(o.pod) && fault > Number(o.pod)))) return UI.toast('Suất lỗi Delicare từ 0 đến số suất khách nhận', 'err');
        if (fault > 0 && !faultReason) return UI.toast('Chọn lý do lỗi Delicare', 'err');
        if (served === null || isNaN(served) || served < 0) return UI.toast('Nhập số suất phục vụ thực tế (≥ 0)', 'err');
        if ((ret !== null && ret < 0) || (waste !== null && waste < 0)) return UI.toast('Suất trả về / hủy không được âm', 'err');
        if (has(o.pod) && served + (ret || 0) + (waste || 0) > Number(o.pod)) return UI.toast('Phục vụ + trả về + hủy không được vượt số suất khách nhận (' + U.num(o.pod) + ')', 'err');
        const form = { OrderId: o.orderId, ServedQuantity: served, ReturnedQuantity: ret, WastedQuantity: waste, DelicareFaultQuantity: fault, FaultReason: fault > 0 ? faultReason : null, Remark: m.querySelector('#rcNote').value.trim() };
        lineInputs.forEach((x, k) => { form[`ListLine[${k}].OrderLineId`] = x.dataset.rcl; form[`ListLine[${k}].ServedQuantity`] = Math.max(0, Number(x.value) || 0); });
        Store.act('OrderReconciliation/Reconcile', { form, tables: ['OrderReconciliation', 'Order'] })
          .then(r => { if (!r.ok) return; bust(); close(); UI.toast('Đã ghi đối soát đơn ' + esc(o.label || ''), 'ok'); APP.refresh(); });
        };
      }
    });
  }
  // KTS-1 (D-194 gói 7, CS-E21-2): phản ánh Thiếu suất / Hỏng / Không đạt nhiệt độ có đơn gốc → "Ghi giảm trừ": mở form đối soát của đơn, lý do lỗi Delicare
  // theo phân loại phản ánh, ghi chú số phản ánh – người dùng nhập số suất giảm trừ (trừ khỏi số tính tiền của Bảng kê). Đối soát đã chốt → phải mở lại ở Đối soát suất ăn.
  APP.reconDeduct = c => {
    if (!c || !c.OrderId) return UI.toast('Phản ánh chưa gắn đơn hàng – không ghi giảm trừ được', 'warn');
    const reason = String(c.CategoryCode || '').toUpperCase(), code = RC_FAULT.some(x => x[0] === reason) ? reason : 'SHORTAGE';
    Store.query('OrderReconciliation/GetByOrder', { orderId: c.OrderId }).then(x => {
      const d = x.ok ? x.data : null, rec = d && d.reconciliation;
      if (rec && rec.status === 'Closed') { UI.toast('Đối soát đơn ' + esc(d.orderNumber || '') + ' đã chốt – vào Đối soát suất ăn gửi yêu cầu mở lại rồi ghi giảm trừ', 'warn'); return APP.go('crm-reconciliation'); }
      const tag = 'Giảm trừ theo phản ánh ' + (c.ComplaintNo || '');
      const old = rec && rec.remark ? String(rec.remark) : '';
      const note = old ? (old.includes(tag) ? old : old + ' · ' + tag) : tag;
      reconcileForm({ orderId: c.OrderId, label: (d && d.orderNumber) || Store.label('Order', c.OrderId), ordered: d ? d.orderedQuantity : undefined, delivered: d ? d.deliveredQuantity : undefined,
        pod: d ? d.podAcceptedQuantity : undefined, served: d ? d.servedQuantity : undefined, ret: d ? d.returnedQuantity : undefined, waste: d ? d.wastedQuantity : undefined,
        fault: d ? d.delicareFaultQuantity : undefined, faultReason: (d && d.faultReason) || code, note });
    });
  };
  // Chế độ API: tạo hợp đồng kèm các loại suất trong 1 lần (Contract/Create) – hợp đồng luôn bắt đầu ở Nháp, số tự sinh nếu để trống.
  // Lỗi UAT 2026-11-21: loại suất chọn từ danh mục ReferenceLists:MealType (không gõ chữ tự do); Tên suất tự điền theo loại suất, sửa được.
  // CT-FROM-360 (anh 21/12/2026): opt.customerId → mở từ chi tiết khách hàng: khách điền sẵn + khóa; opt.customerName dùng khi danh mục khách chưa tải; opt.after() sau khi tạo.
  function newContract(opt) {
    opt = opt && opt.customerId ? opt : {};
    if (Store.isLive && !Store.mealTypes().length) return Store.loadMealTypes().then(() => Store.mealTypes().length ? newContract(opt) : UI.toast('Chưa tải được danh mục loại suất – thử lại sau', 'err'));
    const preId = opt.customerId ? String(opt.customerId) : '';
    const cus = Store.rows('Customer').filter(c => c.Status !== 'Inactive' || (preId && String(c.Id).toLowerCase() === preId.toLowerCase()));
    const pre = preId ? cus.find(c => String(c.Id).toLowerCase() === preId.toLowerCase()) : null;
    const cusField = preId
      ? `<select class="select" id="ctCus" disabled data-no-search><option value="${esc(pre ? pre.Id : preId)}" selected>${esc((pre && (pre.DisplayName || pre.Code)) || opt.customerName || preId)}</option></select>`
      : `<select class="select" id="ctCus">${opts(cus, c => c.DisplayName || c.Code, '— Chọn —')}</select>`;
    const cat = Store.mealTypes();
    const mtInput = () => cat.length
      ? `<select class="select" data-mt><option value="">— Chọn loại suất —</option>${cat.map(x => `<option value="${esc(x.code)}" data-label="${esc(x.name)}">${esc(x.name)} (${esc(x.code)})</option>`).join('')}</select>`
      : `<input class="input" data-mt list="ctMealTypes" maxlength="50" placeholder="Mã loại suất">`;
    const mealRow = () => `<tr><td>${mtInput()}</td><td><input class="input" data-mn maxlength="250" placeholder="Tự điền theo loại suất"></td><td><input type="number" min="0" step="any" class="input" data-mp style="text-align:right" placeholder="Đơn giá"></td><td class="actions"><button class="btn xs danger" data-rm title="Bỏ dòng">${I('trash')}</button></td></tr>`;
    UI.modal({
      title: 'Tạo hợp đồng', sub: 'Hợp đồng mới ở trạng thái Nháp – gửi duyệt để có hiệu lực', size: 'lg',
      body: `<div class="form-grid">
          <div class="field"><label>Khách hàng <span class="req">*</span></label>${cusField}</div>
          <div class="field"><label>Tên hợp đồng <span class="req">*</span></label><input class="input" id="ctName" maxlength="250"></div>
          <div class="field"><label>Số hợp đồng</label><input class="input mono" id="ctNo" placeholder="(tự sinh khi lưu)" readonly title="MA-1 (D-63): HD-YYMMDD-NNN – số hợp đồng giấy của khách ghi vào Ghi chú"></div>
          <div class="field"><label>Ngày ký</label><input type="date" class="input" id="ctSigned"></div>
          <div class="field"><label>Hiệu lực từ <span class="req">*</span></label><input type="date" class="input" id="ctFrom" value="${Store.ctx.date}"></div>
          <div class="field"><label>Hiệu lực đến</label><input type="date" class="input" id="ctTo"></div>
          <div class="field"><label>Điều khoản thanh toán</label><input class="input" id="ctPay" maxlength="250"></div>
          <div class="field"><label>Cách tính tiền đối soát</label>${billingSelect('ctBill', '')}</div><div class="field"><label><input type="checkbox" id="ctStd"> Khách chỉ dùng nguyên liệu chuẩn</label><span class="small muted">Phần suất của khách không dùng nguyên liệu thay thế</span></div>
          <div class="field"><label>Giá trị hợp đồng</label><input type="number" min="0" step="any" class="input" id="ctVal"></div>
          <div class="field full"><label>Ghi chú</label><textarea class="input" rows="2" id="ctNote"></textarea></div></div>
        <div class="spread mt"><h3 style="margin:0">Loại suất & đơn giá <span class="req">*</span></h3><button class="btn xs" id="ctAdd">${I('plus')} Thêm loại suất</button></div>
        ${cat.length ? '' : `<datalist id="ctMealTypes">${mealTypes().map(t => `<option value="${esc(t)}">`).join('')}</datalist>`}
        <table class="table dc-table dt mt"><thead><tr><th>Loại suất</th><th>Tên suất</th><th class="num">Đơn giá</th><th></th></tr></thead><tbody id="ctMeals">${mealRow()}</tbody></table>
        <div class="small muted mt">Loại suất chọn trong danh mục (Sáng / Trưa / Tối / Đêm); mỗi loại suất chỉ một lần trong hợp đồng; đơn giá (nếu nhập) phải lớn hơn 0.</div>`,
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="ctSave">${I('ok')} Tạo hợp đồng</button>`,
      onMount: (m, close) => {
        const tb = m.querySelector('#ctMeals'), v = sel => m.querySelector(sel).value.trim();
        m.querySelector('#ctAdd').onclick = () => tb.insertAdjacentHTML('beforeend', mealRow());
        tb.addEventListener('click', e => { const b = e.target.closest('[data-rm]'); if (b && tb.rows.length > 1) b.closest('tr').remove(); });
        // Chọn loại suất → Tên suất = nhãn danh mục khi ô còn trống / vẫn là giá trị tự điền.
        tb.addEventListener('change', e => { const s = e.target.closest('select[data-mt]'); if (!s) return; const mn = s.closest('tr').querySelector('[data-mn]'), o = s.selectedOptions[0], lb = o && o.value ? 'Suất ' + (o.dataset.label || o.value).toLowerCase() : ''; if (!mn.value || mn.value === mn.dataset.auto) { mn.value = lb; mn.dataset.auto = lb; } });
        m.querySelector('#ctSave').onclick = () => {
          const meals = [...tb.rows].map(tr => ({ mealType: tr.querySelector('[data-mt]').value.trim(), mealName: tr.querySelector('[data-mn]').value.trim() || null, unitPrice: tr.querySelector('[data-mp]').value === '' ? null : Number(tr.querySelector('[data-mp]').value) })).filter(x => x.mealType || x.mealName || x.unitPrice !== null);
          if (!v('#ctCus')) return UI.toast('Chọn khách hàng', 'err');
          if (!v('#ctName')) return UI.toast('Nhập tên hợp đồng', 'err');
          if (!v('#ctFrom')) return UI.toast('Nhập ngày bắt đầu hiệu lực', 'err');
          if (v('#ctTo') && v('#ctTo') < v('#ctFrom')) return UI.toast('Ngày hết hiệu lực phải sau ngày bắt đầu', 'err');
          if (!meals.length) return UI.toast('Nhập ít nhất 1 loại suất', 'err');
          if (meals.some(x => !x.mealType)) return UI.toast('Mỗi dòng phải chọn loại suất', 'err');
          if (new Set(meals.map(x => x.mealType.toLowerCase())).size !== meals.length) return UI.toast('Mỗi loại suất chỉ được xuất hiện một lần', 'err');
          if (meals.some(x => x.unitPrice !== null && !(x.unitPrice > 0))) return UI.toast('Đơn giá phải lớn hơn 0', 'err');
          // JSON vì có danh sách loại suất lồng trong hợp đồng.
          Store.act('Contract/Create', { json: { customerId: v('#ctCus'), name: v('#ctName'), signedDate: v('#ctSigned') || null, effectiveFrom: v('#ctFrom'), effectiveTo: v('#ctTo') || null, paymentTerm: v('#ctPay') || null, billingBasis: v('#ctBill') || null, standardIngredientOnly: !!(m.querySelector('#ctStd') || {}).checked, contractValue: v('#ctVal') === '' ? null : Number(v('#ctVal')), note: v('#ctNote') || null, listMeal: meals }, tables: ['Contract', 'ContractMeal'] })
            .then(r => { if (!r.ok) return; bust(); close(); const ct = r.data && r.data.contract; UI.toast('Đã tạo hợp đồng ' + esc(ct ? ct.contractNumber || '' : '') + ' (Nháp)', 'ok'); (opt.after || APP.refresh)(ct); });
        };
      }
    });
  }
  // Chế độ API: chuyển hợp đồng Hiệu lực đã quá ngày hết hiệu lực sang Hết hạn (xem trước rồi mới xác nhận) – cùng hàm với job tự động ban đêm.
  function expireContracts() {
    Store.act('Contract/ExpireOverdue', { form: { Preview: true } }).then(r => {
      if (!r.ok) return;
      const d = r.data || {}, nos = d.listContractNumber || [];
      if (!d.expiredCount) return UI.toast('Không có hợp đồng Hiệu lực nào đã quá ngày hết hiệu lực', 'ok');
      UI.confirm(`Có <b>${U.num(d.expiredCount)}</b> hợp đồng đang Hiệu lực nhưng đã quá ngày hết hiệu lực:<br><span class="small">${nos.slice(0, 20).map(esc).join(', ')}${nos.length > 20 ? ' …' : ''}</span><br>Chuyển các hợp đồng này sang <b>Hết hạn</b>? Thao tác không hoàn tác được.`,
        () => Store.act('Contract/ExpireOverdue', { form: { Preview: false }, tables: ['Contract'] }).then(x => { if (!x.ok) return; bust(); UI.toast('Đã chuyển ' + U.num((x.data || {}).expiredCount || 0) + ' hợp đồng sang Hết hạn', 'ok'); APP.refresh(); }),
        { danger: true, ok: 'Chuyển sang Hết hạn' });
    });
  }
  // ---------- Hợp đồng: gửi phê duyệt ----------
  APP.register('crm-contract', (el, f) => {
    // DMTC-4.1 (D-174 b, h): danh sách gọn theo khuôn Món ăn / Khách hàng – 4 thẻ (FIX-E2E-1.6 #49) chuyển thành tab việc; giữ nút dòng Gửi duyệt / Thanh lý,
    // Quét hợp đồng hết hạn, form Tạo mới; bấm dòng → trang chi tiết hợp đồng (‹ n / N ›).
    const today = Store.ctx.date, to = r => r.EffectiveTo || r.EndDate || null;
    const left = r => (to(r) ? Math.round((new Date(U.day(to(r))) - new Date(today)) / 864e5) : null);
    // KH-TEST-1.1 (D-199 d – T7): khách đã xóa (ngoài màn hình) còn hợp đồng – Contract/GetDeletedCustomers (mã + tên cũ). Mặc định ẩn hợp đồng của các khách đó;
    // ô "Hiện hợp đồng của khách đã xóa" bật lại; bộ lọc Khách hàng gộp một dòng "Khách đã xóa (n)"; cột Khách hàng in "Khách đã xóa · mã tên cũ".
    if (Store.isLive && !APP._ctDel) { APP._ctDel = {}; Store.query('Contract/GetDeletedCustomers').then(x => { APP._ctDel = {}; (x.ok ? x.list || [] : []).forEach(d => { APP._ctDel[String(d.customerId).toLowerCase()] = d; }); if (APP.current === 'crm-contract' && Object.keys(APP._ctDel).length) { APP._restoreList = 'crm-contract'; APP.refresh(); } }); }
    const DEL = APP._ctDel || {}, isDel = id => !!(id && DEL[String(id).toLowerCase()]), nDel = Store.rows('Contract').filter(r => isDel(r.CustomerId)).length;
    const delName = id => { const d = DEL[String(id).toLowerCase()] || {}; return [d.code, d.name].filter(Boolean).join(' '); };
    const stVi = v => UI.statusVi('Contract', 'Status', v) || v, cusName = id => (!id ? '' : isDel(id) ? 'Khách đã xóa · ' + delName(id) : Store.label('Customer', id));
    let meals = null;
    const mealsOf = r => { if (!meals) { meals = {}; Store.rows('ContractMeal').filter(m => !m.Status || m.Status === 'Active').forEach(m => { (meals[m.ContractId] = meals[m.ContractId] || new Set()).add(m.MealType); }); } return [...(meals[r.Id] || [])].filter(Boolean).sort((a, b) => mealRank(a) - mealRank(b)); };
    const mealVi = v => UI.statusVi('ContractMeal', 'MealType', v) || v;
    const tabs = [{ k: 'all', label: 'Tất cả', pred: () => true },
      { k: 'pend', label: stVi('PendingApproval'), pred: r => r.Status === 'PendingApproval', warn: true },
      { k: 'draft', label: stVi('Draft'), pred: r => r.Status === 'Draft', warn: true },
      { k: 'exp', label: 'Sắp hết hạn', pred: r => r.Status === 'Active' && left(r) !== null && left(r) >= 0 && left(r) <= CONTRACT_EXPIRING_DAYS, warn: true }];
    const filters = [{ k: 'st', label: 'Trạng thái', get: r => r.Status, fmt: stVi },
      { k: 'cus', label: 'Khách hàng', get: r => (isDel(r.CustomerId) ? '__del' : r.CustomerId), fmt: v => (v === '__del' ? 'Khách đã xóa' : cusName(v)) },
      { k: 'term', label: 'Thời hạn', get: r => (to(r) ? 'yes' : 'no'), order: ['yes', 'no'], fmt: v => (v === 'yes' ? 'Có thời hạn' : 'Không thời hạn') }];
    APP.genericList(el, f, {
      noTransit: true, addLabel: 'Tạo hợp đồng',
      rows: () => Store.rows('Contract').filter(r => APP._ctShowDel || !isDel(r.CustomerId)),
      list2: { item: 'hợp đồng', unit: 'hợp đồng', placeholder: 'Tìm số, tên hợp đồng, khách hàng…', tabs, filters, searchText: r => [r.ContractNumber, r.Name, cusName(r.CustomerId)].join(' '),
        pre: nDel ? `<label class="ct-del small" title="Khách đã bị xóa nhưng hợp đồng vẫn còn – mặc định ẩn"><input type="checkbox" data-showdel ${APP._ctShowDel ? 'checked' : ''}> Hiện hợp đồng của khách đã xóa (${U.num(nDel)})</label>` : '' },
      cols: [{ k: 'ContractNumber', label: 'Số hợp đồng', text: r => (r.ContractNumber || '') + ' ' + (r.Name || ''), render: r => `<span class="dl-nm">${esc(r.ContractNumber || '')}</span>${r.Name ? `<div class="muted small">${esc(r.Name)}</div>` : ''}` },
        { k: 'CustomerId', label: 'Khách hàng', text: r => cusName(r.CustomerId), sortv: r => cusName(r.CustomerId), render: r => (isDel(r.CustomerId) ? `<span class="warn">Khách đã xóa</span> <span class="small muted">· ${esc(delName(r.CustomerId))}</span>` : esc(cusName(r.CustomerId))) },
        { k: 'EffectiveTo', label: 'Hiệu lực', text: () => '', sortv: r => (to(r) ? U.day(to(r)) : '9999'),
          render: r => { const n = left(r); return `<span class="nw">${r.EffectiveFrom ? 'từ ' + U.date(r.EffectiveFrom) : ''}</span><div class="muted small">${to(r) ? 'đến ' + U.date(to(r)) : 'không thời hạn'}${r.Status === 'Active' && n !== null && n >= 0 && n <= CONTRACT_EXPIRING_DAYS ? ' ' + UI.tag('còn ' + n + ' ngày', 'orange') : ''}</div>`; } },
        { k: 'meal', label: 'Loại suất', col: false, text: r => mealsOf(r).map(mealVi).join(' '), sortv: r => mealsOf(r).length, render: r => (mealsOf(r).length ? mealsOf(r).map(v => esc(mealVi(v))).join(', ') : '<span class="muted">–</span>') },
        { k: 'Status', label: 'Trạng thái', text: r => stVi(r.Status), render: r => UI.badge(r.Status, 'Contract', 'Status') }],
    });
    if (!el._ctDelWired) { el._ctDelWired = true; el.addEventListener('change', e => { const c = e.target.closest && e.target.closest('[data-showdel]'); if (!c) return; APP._ctShowDel = c.checked; APP._restoreList = 'crm-contract'; APP.refresh(); }); }
    if (Store.isLive) {
      const perm = Store.perm(f.id), add = el.querySelector('[data-act="add"]'), ha = el.querySelector('.heading-actions');
      if (add) add.onclick = newContract;
      if (ha && perm.edit !== false && !ha.querySelector('#ctExp')) { ha.insertAdjacentHTML('afterbegin', `<button class="btn" id="ctExp" title="Chuyển hợp đồng Hiệu lực đã quá ngày hết hiệu lực sang Hết hạn">${I('calendar')} Quét hợp đồng hết hạn</button>`); ha.querySelector('#ctExp').onclick = expireContracts; }
    }
    // GOLIVE-1.2 (PMO-3.12-1): Gửi duyệt / Thanh lý chỉ hiện khi có quyền Sửa Hợp đồng (máy chủ cũng chặn 403 – Contract/Submit, Terminate = Sửa).
    APP.rowExtra(el, tr => { const r = Store.get('Contract', tr.dataset.row); if (Store.perm(f.id).edit === false) return; if (r.Status === 'Draft') { const td = tr.querySelector('.actions'); td.insertAdjacentHTML('afterbegin', `<button class="btn xs orange" data-sub="${r.Id}">Gửi duyệt</button> `); td.querySelector('[data-sub]').onclick = () => contractSubmit(r); }
      if (r.Status === 'Active' && Store.isLive) { const td = tr.querySelector('.actions'); td.insertAdjacentHTML('afterbegin', `<button class="btn xs danger" data-term="${r.Id}">Thanh lý</button> `); td.querySelector('[data-term]').onclick = () => contractTerminate(r); } });
  });
  // Gửi duyệt / thanh lý / đổi cách tính tiền đối soát – dùng chung cho danh sách và trang chi tiết (UI-6, modules/detail-sales.js gọi qua APP.crmContract).
  // r = { Id, ContractNumber }; after() sau khi ghi xong (mặc định vẽ lại màn).
  function contractSubmit(r, after) {
    return Store.act('Contract/Submit', { form: { Id: r.Id }, tables: ['Contract', 'ApprovalRequest', 'ApprovalStep', 'ApprovalItem'], demo: () => { APP.submitApproval('CONTRACT', 'Contract', r.Id, [['Ban giám đốc']], 'Duyệt hợp đồng ' + r.ContractNumber); Store.update('Contract', r.Id, { Status: 'PendingApproval' }); } })
      .then(x => { if (!x.ok) return; if (!x.demo) UI.toast('Đã gửi duyệt hợp đồng ' + esc(r.ContractNumber), 'ok'); bust(); (after || APP.refresh)(); });
  }
  function contractTerminate(r, after) {
    UI.confirm('Thanh lý hợp đồng <b>' + esc(r.ContractNumber) + '</b>?', note => Store.act('Contract/Terminate', { form: { Id: r.Id, Reason: note }, tables: ['Contract'] }).then(x => { if (x.ok) { UI.toast('Đã thanh lý hợp đồng', 'ok'); bust(); (after || APP.refresh)(); } }), { input: 'Lý do thanh lý', required: true, danger: true, ok: 'Thanh lý' });
  }
  function contractBilling(id, basis) {
    return Store.act('Contract/UpdateBillingBasis', { method: 'PUT', form: { Id: id, BillingBasis: basis || null }, tables: ['Contract'] }).then(r => { if (r.ok) UI.toast('Đã đổi cách tính tiền: ' + esc((r.data || {}).billingBasisName || ''), 'ok'); return r; });
  }
  APP.crmContract = { submit: contractSubmit, terminate: contractTerminate, setBilling: contractBilling, billingSelect, create: newContract };
  // ---------- Bảng kê thanh toán – UI-6.9 (D-87), mô phỏng docs/frontend-handoff/assets/billing-mockup.html ----------
  // Tháng ◀ ▶ (mặc định tháng trước) · tự tính mọi khách khi mở (bỏ "Lập bảng kê") · 3 bước · 4 chỉ số · tab Theo khách hàng / Chờ đối soát / Lịch sử xuất ·
  // Excel / PDF trên từng dòng · chọn nhiều → Excel 1 tệp nhiều sheet / PDF tệp nén · "Gửi khách xác nhận" chưa nâng cấp (D-87 c).
  const bkm = { month: '', tab: 'cus', data: null, key: '', sel: new Set(), open: new Set(), detail: {}, hist: null };
  const BK_ST = { READY: ['green', 'Sẵn sàng'], PENDING: ['orange', 'Chờ đối soát'], NONE: ['gray', 'Không phát sinh'] };
  const bkMonth = () => { if (!bkm.month) { const d = new Date(Store.ctx.date + 'T00:00'); d.setDate(1); d.setMonth(d.getMonth() - 1); bkm.month = d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-01'; } return bkm.month; };
  const bkShift = n => { const d = new Date(bkMonth() + 'T00:00'); d.setMonth(d.getMonth() + n); bkm.month = d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-01'; };
  const bkShort = v => { v = Number(v) || 0; return v >= 1e9 ? U.num(Math.round(v / 1e7) / 100) + ' tỷ' : v >= 1e6 ? U.num(Math.round(v / 1e5) / 10) + ' tr' : U.num(v); };
  const bkNotYet = () => UI.toast('Tính năng chưa được nâng cấp. Vui lòng liên hệ quản trị viên.', 'warn');
  function bkExport(ids, fmt) {
    if (!ids.length) return UI.toast('Chưa chọn khách hàng nào', 'err');
    const one = ids.length === 1, m = bkMonth(), to = U.addDays(U.addDays(m, 32).slice(0, 8) + '01', -1);
    const p = one ? Store.download(fmt === 'pdf' ? 'BillingStatement/PrintStatement' : 'BillingStatement/ExportStatement', { CustomerId: ids[0], From: m, To: to })
      : Store.download(fmt === 'pdf' ? 'BillingStatement/PrintStatementBatch' : 'BillingStatement/ExportStatementBatch', null, { month: m, listCustomerId: ids });
    return p.then(r => { if (r && r.ok) { UI.toast('Đã tải ' + esc(r.fileName || ''), 'ok'); bkm.hist = null; } });
  }
  function bkBilling(el, f) {
    const perm = Store.perm(f.id), m = bkMonth(), d0 = new Date(m + 'T00:00');
    el.innerHTML = APP.header(f, '', { noNote: true }) + `
      <div class="notice info mb">${I('help')}<div>Tổng hợp tiền phải thu từng khách trong tháng (suất tính tiền đã chốt đối soát × đơn giá + phí thất thoát khay + VAT) để gửi khách xác nhận, rồi xuất hóa đơn ở phần mềm kế toán. Hệ thống tự lập cho mọi khách – không cần bấm "Lập".</div></div>
      <div class="card panel mb"><div class="fw-week"><button class="btn sm" id="bkPrev" aria-label="Tháng trước">◀</button><span>Tháng ${String(d0.getMonth() + 1).padStart(2, '0')}/${d0.getFullYear()}</span><button class="btn sm" id="bkNext" aria-label="Tháng sau">▶</button></div>
        <div class="fw-steps ow-steps" id="bkSteps"></div><div id="bkKpis"></div></div>
      <div class="card panel"><div class="tabs" id="bkTabs"></div><div id="bkBody"><div class="muted small">Đang tính bảng kê mọi khách…</div></div></div>
      <div class="bk-bar" id="bkBar" hidden></div>`;
    el.querySelector('#bkPrev').onclick = () => { bkShift(-1); bkm.sel = new Set(); bkBilling(el, f); };
    el.querySelector('#bkNext').onclick = () => { bkShift(1); bkm.sel = new Set(); bkBilling(el, f); };
    const key = m + '|' + (Store.ctx.branch || '');
    if (bkm.key === key && bkm.data) return bkDraw(el, f, perm);
    bkm.key = key; bkm.data = null; bkm.detail = {};
    Store.query('BillingStatement/GetMonthOverview', { Month: m, BranchId: Store.ctx.branch }).then(x => {
      if (bkm.key !== key || !el.isConnected) return;
      if (!x.ok || !x.data) { el.querySelector('#bkBody').innerHTML = failBox(x.message); return; }
      bkm.data = x.data; bkDraw(el, f, perm);
    });
  }
  function bkDraw(el, f, perm) {
    const d = bkm.data, ready = d.listCustomer.filter(c => c.status === 'READY');
    el.querySelector('#bkSteps').innerHTML = `
      <div class="fw-step"><span class="n s1">1</span><div><b>Chốt hết đối soát của tháng</b><span class="small muted">Khách còn đơn chờ đối soát thì chưa sẵn sàng</span></div><button class="btn sm" id="bkS1" ${d.pendingOrders ? '' : 'disabled'}>${U.num(d.pendingOrders)} đơn chờ đối soát (${U.num(d.pendingCustomers)} khách)</button></div>
      <div class="fw-step"><span class="n s2">2</span><div><b>Kiểm tra</b><span class="small muted">Bấm dòng để xem chi tiết; ⚠ = lệch &gt; ${U.num(d.deviationPct)}% so tháng trước</span></div></div>
      <div class="fw-step"><span class="n s3">3</span><div><b>Xuất / in hàng loạt</b><span class="small muted">Chọn nhiều khách hoặc tất cả khách sẵn sàng</span></div><button class="btn sm primary" id="bkS3" ${ready.length && perm.exp !== false ? '' : 'disabled'}>${I('export')} Xuất tất cả khách sẵn sàng (${ready.length})</button></div>
      <div class="fw-step"><span class="n s3">4</span><div><b>Khách xác nhận</b><span class="small muted">Gửi khách (email – chưa nâng cấp) hoặc xuất gửi tay, rồi chọn khách → Ghi nhận đã xác nhận</span><span class="small"><b>${U.num(d.listCustomer.filter(c => ['CONFIRMED', 'INVOICED'].includes(c.confirmState)).length)}</b> / ${U.num(ready.length)} khách đã xác nhận</span></div></div>`;
    el.querySelector('#bkKpis').innerHTML = UI.kpis([
      UI.kpi('Tổng phải thu (có VAT)', bkShort(d.grandTotal), '', 'calc', 'green'),
      UI.kpi('Khách sẵn sàng', U.num(d.readyCount), '/ ' + U.num(d.activeCount) + ' khách', 'check', d.readyCount === d.activeCount ? 'green' : 'orange'),
      UI.kpi('Đơn chờ đối soát', U.num(d.pendingOrders), U.num(d.pendingCustomers) + ' khách' + (d.upcomingOrders ? ' · chưa tới ngày ăn ' + U.num(d.upcomingOrders) + ' đơn' : ''), 'alert', d.pendingOrders ? 'orange' : 'green'),
      UI.kpi('Phí thất thoát khay', bkShort(d.containerFee), 'đã gồm trong tổng', 'package', 'blue')], 'compact');
    el.querySelector('#bkS1').onclick = () => { bkm.tab = 'pend'; bkTab(el, f, perm); };
    el.querySelector('#bkS3').onclick = () => bkExport(ready.map(c => c.customerId), 'xlsx');
    bkTab(el, f, perm);
  }
  function bkTab(el, f, perm) {
    const d = bkm.data;
    el.querySelector('#bkTabs').innerHTML = [['cus', 'Theo khách hàng'], ['pend', `Chờ đối soát (${U.num(d.pendingOrders)})`], ['hist', 'Lịch sử xuất']].map(([k, l]) => `<button class="tab ${bkm.tab === k ? 'active' : ''}" data-bkt="${k}">${l}</button>`).join('');
    el.querySelectorAll('[data-bkt]').forEach(t => t.onclick = () => { bkm.tab = t.dataset.bkt; bkTab(el, f, perm); });
    const box = el.querySelector('#bkBody');
    el.querySelector('#bkBar').hidden = bkm.tab !== 'cus' || !bkm.sel.size;
    if (bkm.tab === 'pend') {
      box.innerHTML = d.listPendingGroup.length ? d.listPendingGroup.map(g => `<div class="mb"><div class="spread"><b>${esc(g.customerName || '')}</b><span class="small muted">${g.listOrder.length} đơn</span></div><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Đơn</th><th>Ngày ăn</th><th>Trạng thái</th><th class="num">Suất đặt</th></tr></thead><tbody>${g.listOrder.map(o => `<tr><td><a href="javascript:void 0" data-bko="${o.orderId}">${esc(o.orderNumber || '')}</a></td><td>${U.date(U.day(o.mealDate))}</td><td>${esc(o.statusName || '')}</td><td class="num">${U.num(o.orderedQuantity)}</td></tr>`).join('')}</tbody></table></div></div>`).join('') + `<button class="btn primary" id="bkGoRc">${I('check')} Mở màn Đối soát để xác nhận / chốt</button>` : '<div class="empty">Tháng này không còn đơn chờ đối soát.</div>';
      box.querySelectorAll('[data-bko]').forEach(a => a.onclick = () => APP.openDetail('Order', a.dataset.bko));
      const g = box.querySelector('#bkGoRc'); if (g) g.onclick = () => APP.go('crm-reconciliation');
      return;
    }
    if (bkm.tab === 'hist') {
      box.innerHTML = '<div class="muted small">Đang tải…</div>';
      const load = bkm.hist ? Promise.resolve(bkm.hist) : Store.query('BillingStatement/GetExportHistory', { Month: bkMonth() }).then(x => (bkm.hist = x.ok ? x.list || [] : []));
      load.then(list => { if (!box.isConnected || bkm.tab !== 'hist') return; box.innerHTML = list.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Lúc</th><th>Người</th><th>Khách hàng</th><th>Thao tác</th><th>Chi tiết</th></tr></thead><tbody>${list.map(h => `<tr><td>${U.dt(h.at)}</td><td>${esc(h.byName || '')}</td><td>${esc(h.customerName || '')}</td><td>${esc(h.action || '')}</td><td class="small muted">${esc(h.detail || '')}</td></tr>`).join('')}</tbody></table></div>` : '<div class="empty">Chưa có lần xuất / in nào trong tháng.</div>'; });
      return;
    }
    const rows = d.listCustomer, sum = k => rows.reduce((s, r) => s + (Number(r[k]) || 0), 0);
    const can = { exp: perm.exp !== false, prt: perm.print !== false };
    box.innerHTML = `<div class="fw-legend">${Object.entries(BK_ST).map(([k, [c, l]]) => `<span><span class="badge ${c}">${l}</span> ${k === 'READY' ? 'đã chốt hết đối soát trong tháng' : k === 'PENDING' ? 'còn đơn chưa chốt – số tiền tạm tính' : ''}</span>`).join('')}<span>Biểu tượng Excel · PDF trên từng dòng – không cần lập trước</span></div>
      <div class="table-wrap"><table class="table dc-table bk-grid"><thead><tr><th style="width:28px"><input type="checkbox" id="bkAll" aria-label="Chọn tất cả"></th><th>Khách hàng</th><th class="num">Suất tính tiền</th><th class="num">Tiền suất ăn</th><th class="num">Phí khay</th><th class="num">VAT</th><th class="num">Tổng thanh toán</th><th>Trạng thái</th><th></th></tr></thead><tbody>
      ${rows.map(r => { const [c, l] = BK_ST[r.status] || ['gray', r.status], open = bkm.open.has(r.customerId);
        return `<tr class="bk-row ${open ? 'open' : ''}" data-bkr="${r.customerId}"><td><input type="checkbox" data-bks="${r.customerId}" ${bkm.sel.has(r.customerId) ? 'checked' : ''} ${r.status === 'NONE' ? 'disabled' : ''} aria-label="Chọn khách"></td>
          <td><b>${esc(r.customerName || '')}</b><div class="small muted">${esc(r.customerCode || '')}${r.contractNumber ? ' · ' + esc(r.contractNumber) : ''}</div></td>
          <td class="num">${U.num(r.billedQuantity)}</td><td class="num">${U.num(r.mealAmount, 0)}${r.warn ? ` <span class="ow-warn" title="Lệch ${U.num(r.changePct)}% so tháng trước (${U.num(r.previousMealAmount, 0)})">⚠</span>` : ''}</td>
          <td class="num">${r.containerFee ? U.num(r.containerFee, 0) : '–'}</td><td class="num">${U.num(r.vatAmount, 0)}</td><td class="num"><b>${U.num(r.grandTotal, 0)}</b></td>
          <td><span class="badge ${c}">${l}${r.status === 'PENDING' ? ' · ' + r.pendingOrders + ' đơn' : ''}</span>${r.upcomingOrders ? `<div class="small muted">Chưa tới ngày ăn: ${U.num(r.upcomingOrders)} đơn</div>` : ''}${r.status !== 'NONE' ? `<div class="small ${r.confirmState === 'DISPUTED' ? 'bad' : ['CONFIRMED', 'INVOICED'].includes(r.confirmState) ? 'good' : 'muted'}" title="${esc(r.confirmNote || '')}">${esc(r.confirmStateName || '')}${r.confirmAt ? ' · ' + U.date(r.confirmAt) : ''}</div>` : ''}</td>
          <td class="actions">${r.status !== 'NONE' ? `${can.exp ? `<button class="btn xs" data-bkx="${r.customerId}" title="Xuất Excel" aria-label="Xuất Excel">XLS</button>` : ''} ${can.prt ? `<button class="btn xs" data-bkp="${r.customerId}" title="In PDF" aria-label="In PDF">PDF</button>` : ''} <button class="btn xs" data-bkg title="Gửi khách xác nhận" aria-label="Gửi khách xác nhận">${I('mail')}</button>` : ''}</td></tr>`
          + (open ? `<tr class="bk-det"><td></td><td colspan="8" data-bkdet="${r.customerId}"><div class="muted small">Đang tải chi tiết…</div></td></tr>` : ''); }).join('')}
      </tbody><tfoot><tr class="fw-foot"><td></td><td><b>Tổng</b></td><td class="num">${U.num(sum('billedQuantity'))}</td><td class="num">${U.num(sum('mealAmount'), 0)}</td><td class="num">${U.num(sum('containerFee'), 0)}</td><td class="num">${U.num(sum('vatAmount'), 0)}</td><td class="num"><b>${U.num(sum('grandTotal'), 0)}</b></td><td colspan="2"></td></tr></tfoot></table></div>`;
    const bar = el.querySelector('#bkBar');
    const drawBar = () => {
      const sel = rows.filter(r => bkm.sel.has(r.customerId)), pend = sel.filter(r => r.status === 'PENDING').length;
      bar.hidden = !sel.length;
      bar.innerHTML = `<span>Đã chọn <b>${sel.length}</b> khách · <b>${U.money(sel.reduce((s, r) => s + (Number(r.grandTotal) || 0), 0))}</b>${pend ? ` <span class="bad small">· ${pend} khách còn chờ đối soát (số tạm tính)</span>` : ''}</span><span class="row-flex">${can.exp ? `<button class="btn sm" id="bkBx">${I('export')} Excel (1 tệp, mỗi khách 1 sheet)</button>` : ''}${can.prt ? `<button class="btn sm" id="bkBp">${I('print')} PDF (tệp nén, mỗi khách 1 tệp)</button>` : ''}<button class="btn sm" id="bkBg">${I('mail')} Gửi khách xác nhận</button>${perm.edit !== false ? `<button class="btn sm primary" id="bkBk">${I('check')} Ghi nhận khách đã xác nhận</button><button class="btn sm" id="bkBd">Khách phản hồi lệch</button>` : ''}<button class="btn sm" id="bkBc">Bỏ chọn</button></span>`;
      const ids = sel.map(r => r.customerId);
      if (bar.querySelector('#bkBx')) bar.querySelector('#bkBx').onclick = () => bkExport(ids, 'xlsx');
      if (bar.querySelector('#bkBp')) bar.querySelector('#bkBp').onclick = () => bkExport(ids, 'pdf');
      bar.querySelector('#bkBg').onclick = () => Store.act('BillingStatement/SendToCustomers', { json: { month: bkMonth(), listCustomerId: ids } });
      // ACC-3 (D-131 f): ghi nhận hàng loạt khách đã xác nhận → phiếu bán tháng Sẵn sàng ở Kế toán › Chứng từ kế toán.
      const bk = bar.querySelector('#bkBk');
      if (bk) bk.onclick = () => UI.confirm(`Ghi nhận <b>${ids.length}</b> khách đã xác nhận bảng kê tháng? Chỉ khách Sẵn sàng (đã chốt hết đối soát) được ghi nhận.`, note =>
        Store.act('BillingStatement/ConfirmCustomers', { json: { month: bkMonth(), listCustomerId: ids, note: note || null } }).then(x => { if (x.ok) { UI.toast(esc((x.res && x.res.responseMessage) || 'Đã ghi nhận'), 'ok'); bkm.sel = new Set(); bkm.key = null; bkBilling(el, f); } }), { input: 'Ghi chú (vd. khách xác nhận qua email ngày …)' });
      const bd = bar.querySelector('#bkBd');
      if (bd) bd.onclick = () => UI.modal({ title: 'Khách phản hồi lệch bảng kê', body: `<div class="small muted mb">${ids.length} khách đã chọn. Ghi nội dung khách phản hồi (bắt buộc) – kiểm tra lại đối soát, mở lại đối soát nếu cần (COO duyệt).</div><textarea class="input" id="bkDn" rows="3" placeholder="Nội dung khách phản hồi…"></textarea>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="bkDok">Ghi nhận</button>',
        onMount: (m, close) => m.querySelector('#bkDok').onclick = () => { const n = m.querySelector('#bkDn').value.trim(); if (!n) { UI.toast('Nhập nội dung khách phản hồi', 'warn'); return; }
          Store.act('BillingStatement/DisputeCustomer', { json: { month: bkMonth(), listCustomerId: ids, note: n } }).then(x => { if (x.ok) { close(); UI.toast(esc((x.res && x.res.responseMessage) || 'Đã ghi'), 'ok'); bkm.sel = new Set(); bkm.key = null; bkBilling(el, f); } }); } });
      bar.querySelector('#bkBc').onclick = () => { bkm.sel = new Set(); bkTab(el, f, perm); };
    };
    drawBar();
    box.querySelector('#bkAll').onchange = e => { rows.filter(r => r.status !== 'NONE').forEach(r => e.target.checked ? bkm.sel.add(r.customerId) : bkm.sel.delete(r.customerId)); bkTab(el, f, perm); };
    box.querySelectorAll('[data-bks]').forEach(c => { c.onclick = e => e.stopPropagation(); c.onchange = () => { c.checked ? bkm.sel.add(c.dataset.bks) : bkm.sel.delete(c.dataset.bks); drawBar(); }; });
    box.querySelectorAll('[data-bkx]').forEach(b => b.onclick = e => { e.stopPropagation(); bkExport([b.dataset.bkx], 'xlsx'); });
    box.querySelectorAll('[data-bkp]').forEach(b => b.onclick = e => { e.stopPropagation(); bkExport([b.dataset.bkp], 'pdf'); });
    box.querySelectorAll('[data-bkg]').forEach(b => b.onclick = e => { e.stopPropagation(); bkNotYet(); });
    box.querySelectorAll('tr.bk-row').forEach(tr => tr.onclick = () => { const id = tr.dataset.bkr; bkm.open.has(id) ? bkm.open.delete(id) : bkm.open.add(id); bkTab(el, f, perm); });
    // Chi tiết ngay dưới dòng: theo buổi (suất tính tiền, lỗi đã trừ, đơn giá, thành tiền) + ghi chú đơn bù / số tạm tính.
    box.querySelectorAll('[data-bkdet]').forEach(cell => {
      const id = cell.dataset.bkdet, m = bkMonth(), to = U.addDays(U.addDays(m, 32).slice(0, 8) + '01', -1);
      const p = bkm.detail[id] || (bkm.detail[id] = Store.query('BillingStatement/GetStatement', { CustomerId: id, From: m, To: to }));
      p.then(x => {
        if (!cell.isConnected) return;
        if (!x.ok || !x.data) { cell.innerHTML = failBox(x.message); return; }
        const s = x.data, by = {};
        (s.listRow || []).forEach(r => { const k = (r.mealName || r.mealType || '') + '|' + r.unitPrice; const g = by[k] || (by[k] = { meal: r.mealName || r.mealType || '', price: r.unitPrice, billed: 0, fault: 0, amount: 0 }); g.billed += r.billedQuantity; g.fault += r.faultQuantity; g.amount += r.amount; });
        cell.innerHTML = `<table class="table dc-table"><thead><tr><th>Buổi</th><th class="num">Suất tính tiền</th><th class="num">Suất lỗi (đã trừ)</th><th class="num">Đơn giá</th><th class="num">Thành tiền</th></tr></thead><tbody>${Object.values(by).map(g => `<tr><td>${esc(g.meal)}</td><td class="num">${U.num(g.billed)}</td><td class="num">${g.fault ? U.num(g.fault) : '–'}</td><td class="num">${U.money(g.price)}</td><td class="num">${U.num(g.amount, 0)}</td></tr>`).join('') || '<tr><td colspan="5" class="muted">Chưa có suất tính tiền</td></tr>'}${(s.listContainerFee || []).map(c => `<tr><td>Phí thất thoát khay ${esc(c.packagingType)}</td><td class="num">${U.num(c.overQuantity)}</td><td></td><td class="num">${U.money(c.feePerUnit)}</td><td class="num">${U.num(c.amount, 0)}</td></tr>`).join('')}</tbody></table>`
          + `${s.compensationOrderCount ? `<div class="small muted">${s.compensationOrderCount} đơn bù do lỗi Delicare (giá 0) không tính tiền.</div>` : ''}${(s.listPending || []).length ? `<div class="notice warn small mt">${I('alert')}<div>Số tạm tính – còn ${s.listPending.length} đơn chờ đối soát: ${s.listPending.slice(0, 10).map(o => esc(o.orderNumber)).join(', ')}</div></div>` : ''}`;
      });
    });
  }
  APP.register('crm-billing', (el, f) => {
    if (!Store.isLive) { el.innerHTML = APP.header(f, '', { noNote: true }) + `<div class="notice gap">${I('alert')}<div>Bảng kê thanh toán dùng dữ liệu API – chuyển sang chế độ API.</div></div>`; return; }
    bkBilling(el, f);
  });
  // ---------- Dự báo suất ăn theo tuần (UI-6.5, D-84) ----------
  // Khách có hợp đồng hiệu lực tự hiện; khách → điểm giao · buổi × 7 ngày, một số mỗi ô. Sửa ô = lưu Nháp (Forecast/SaveCell, Enter / rời ô);
  // ô khách đã đăng ký chỉ đọc (dùng số đăng ký); ngày ngoài hiệu lực hợp đồng khóa. Vòng tự động: T4 22:00 gợi ý → T5 08:00 báo → T6 12:00 nhắc → T6 16:00 tự công bố.
  const dayCount = (a, b) => Math.round((new Date(b + 'T00:00') - new Date(a + 'T00:00')) / 86400000) + 1;
  const MEAL_VI = { SANG: 'Sáng', TRUA: 'Trưa', TOI: 'Tối', DEM: 'Đêm', CHIEU: 'Chiều', PHU: 'Phụ' };
  const mealVi = t => MEAL_VI[String(t || '').toUpperCase()] || t || 'Chung';
  const DOW = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
  const mondayOf = iso => { const d = new Date(iso + 'T00:00'), wd = d.getDay(); return U.addDays(iso, wd === 0 ? -6 : 1 - wd); };
  const fw = { week: null, tab: 'week', closed: new Set(), data: null, key: null, q: '', init: null };
  const nextMonday = () => U.addDays(mondayOf(Store.ctx.date), 7);
  const FW_CLS = { PUBLISHED: 'pub', DRAFT: 'draft', REGISTERED: 'reg', MISSING: 'miss', LOCKED: 'lock', EMPTY: '' };
  const has = v => v !== null && v !== undefined;
  function fwTip(c) {
    const h = (c.listHistory || []).map((v, i) => (c.listHistoryDate && c.listHistoryDate[i] ? U.date(U.day(c.listHistoryDate[i])).slice(0, 5) : 'tuần -' + (i + 1)) + ': ' + (has(v) ? U.num(v) : '– (không có đơn)'));
    const st = { PUBLISHED: 'Đã công bố', DRAFT: 'Nháp – chưa công bố', REGISTERED: 'Khách đã đăng ký – dùng số này', MISSING: 'Thiếu dữ liệu – nhập tay', LOCKED: 'Ngoài hiệu lực hợp đồng', EMPTY: 'Chưa có số' }[c.status] || '';
    return st + (has(c.published) && c.status === 'DRAFT' ? ' · đang công bố ' + U.num(c.published) : '') + (has(c.suggested) ? ' · gợi ý ' + U.num(c.suggested) : '') + (h.length ? '\nSuất thực nhận cùng thứ: ' + h.join(' · ') : '');
  }
  function fwHint(c) {
    if (c.status === 'LOCKED') return 'ngoài hợp đồng';
    if (c.status === 'REGISTERED') return 'đã đăng ký';
    if (c.status === 'MISSING') return 'thiếu dữ liệu';
    return has(c.average) ? 'TB ' + U.num(c.average) + (c.draftEdited ? ' · đã sửa' : '') : (c.draftEdited ? 'đã sửa' : '&nbsp;');
  }
  function fwInput(c, key, canEdit) {
    if (c.status === 'LOCKED') return '<span class="fw-q lock">–</span>';
    const ro = c.status === 'REGISTERED' || !canEdit;
    return `<input class="fw-q ${FW_CLS[c.status] || ''}" type="number" min="0" inputmode="numeric" data-fw="${key}" value="${has(c.value) ? c.value : ''}" ${c.status === 'MISSING' ? 'placeholder="nhập"' : ''} ${ro ? 'readonly' : ''} aria-label="${esc(fwTip(c).split('\n')[0])}">`;
  }
  function fwDraw(el, f) {
    const box = el.querySelector('#fwBody'), d = fw.data; if (!box || !d) return;
    const canEdit = Store.perm(f.id).edit !== false, days = (d.listDate || []).map(U.day);
    const head = days.map(k => `<th>${DOW[new Date(k + 'T00:00').getDay()]} ${U.date(k).slice(0, 5)}</th>`).join('');
    const all = d.listCustomer || [], qq = U.norm ? U.norm(fw.q) : fw.q.toLowerCase(), nm = c => (c.customerName || '') + ' ' + (c.customerCode || '');
    const cus = qq ? all.filter(c => (U.norm ? U.norm(nm(c)) : nm(c).toLowerCase()).includes(qq)) : all;
    if (fw.init !== fw.week) { fw.init = fw.week; fw.closed = new Set(all.length > 10 ? all.map(c => c.customerId) : []); }
    const tools = `<div class="fw-tools"><input class="input" id="fwQ" placeholder="Lọc khách hàng…" value="${esc(fw.q)}"><button class="btn sm" id="fwOpenAll">Mở tất cả</button><button class="btn sm" id="fwCloseAll">Thu gọn tất cả</button><span class="small muted">${U.num(cus.length)} / ${U.num(all.length)} khách · bấm dòng khách để mở / thu gọn</span></div>`;
    if (!all.length) { box.innerHTML = '<div class="empty">Tuần này không có khách nào có hợp đồng hiệu lực.</div>'; return; }
    const sum = a => (a || []).reduce((s, v) => s + (Number(v) || 0), 0);
    const desk = `<div class="table-wrap"><table class="fw-table"><colgroup><col class="name">${days.map(() => '<col>').join('')}<col class="tot"></colgroup><thead><tr><th class="l">Khách hàng · điểm giao · buổi</th>${head}<th>Tổng</th></tr></thead><tbody>${cus.map((c, ci) => {
      const closed = fw.closed.has(c.customerId);
      return `<tr class="fw-cus${closed ? ' closed' : ''}" data-fwc="${ci}"><td class="l fw-name"><span class="fw-chev">▾</span> ${esc(c.customerName || c.customerCode || '')} <span class="small muted">(${c.listRow.length})</span></td>${(c.listTotal || []).map(v => `<td class="tot">${U.num(v)}</td>`).join('')}<td class="tot">${U.num(sum(c.listTotal))}${canEdit ? ` <button class="btn xs fw-more" data-fws="${ci}" title="Tạo lại gợi ý cho riêng khách này" aria-label="Tạo lại gợi ý cho riêng khách này">⋯</button>` : ''}</td></tr>`
        + (closed ? '' : c.listRow.map((r, ri) => `<tr class="fw-sub"><td class="l">${esc(r.deliveryLocationName || 'Chung cho khách')} · ${esc(mealVi(r.mealType))}</td>${r.listCell.map((x, di) => `<td title="${esc(fwTip(x))}"><div class="fw-cell">${fwInput(x, ci + '|' + ri + '|' + di, canEdit)}<span class="fw-hint">${fwHint(x)}</span></div></td>`).join('')}<td class="tot">${U.num(sum(r.listCell.map(x => x.value)))}</td></tr>`).join(''));
    }).join('')}</tbody><tfoot><tr class="fw-foot"><td class="l">Tổng cộng</td>${(d.listTotal || []).map(v => `<td>${U.num(v)}</td>`).join('')}<td>${U.num(d.totalWeek)}</td></tr></tfoot></table></div>`;
    const mob = `<div class="fw-mob">${cus.map((c, ci) => `<div class="fw-card${fw.closed.has(c.customerId) ? ' closed' : ''}"><div class="fw-card-h" data-fwm="${ci}"><b><span class="fw-chev">▾</span> ${esc(c.customerName || c.customerCode || '')}</b><span class="small muted">${U.num(sum(c.listTotal))} suất${canEdit ? ` <button class="btn xs fw-more" data-fws="${ci}" title="Tạo lại gợi ý cho riêng khách này">⋯ Gợi ý</button>` : ''}</span></div>${fw.closed.has(c.customerId) ? '' : c.listRow.map((r, ri) => `<div class="fw-card-r"><div class="small"><b>${esc(r.deliveryLocationName || 'Chung cho khách')} · ${esc(mealVi(r.mealType))}</b></div><div class="fw-days">${r.listCell.map((x, di) => `<label title="${esc(fwTip(x))}"><span class="small muted">${DOW[new Date(days[di] + 'T00:00').getDay()]} ${U.date(days[di]).slice(0, 5)}</span>${fwInput(x, ci + '|' + ri + '|' + di, canEdit)}<span class="fw-hint">${fwHint(x)}</span></label>`).join('')}</div></div>`).join('')}</div>`).join('')}</div>`;
    box.innerHTML = tools + `<div class="fw-legend"><span><i class="fw-sw pub"></i>Đã công bố</span><span><i class="fw-sw draft"></i>Nháp (chưa công bố)</span><span><i class="fw-sw reg"></i>Khách đã đăng ký (dùng số này)</span><span><i class="fw-sw miss"></i>Thiếu dữ liệu – nhập tay</span><span><i class="fw-sw lock"></i>Ngoài hiệu lực hợp đồng</span><span>Chữ nhỏ dưới ô: TB 4 tuần · rê chuột xem 4 số</span></div><div class="fw-desk">${desk}</div>${mob}`;
    const q = box.querySelector('#fwQ'); q.oninput = () => { fw.q = q.value; clearTimeout(fw.t); fw.t = setTimeout(() => { fwDraw(el, f); const n = el.querySelector('#fwQ'); n.focus(); n.setSelectionRange(n.value.length, n.value.length); }, 250); };
    box.querySelector('#fwOpenAll').onclick = () => { cus.forEach(c => fw.closed.delete(c.customerId)); fwDraw(el, f); };
    box.querySelector('#fwCloseAll').onclick = () => { cus.forEach(c => fw.closed.add(c.customerId)); fwDraw(el, f); };
    box.querySelectorAll('tr.fw-cus').forEach(tr => tr.onclick = e => { if (e.target.closest('button')) return; const id = cus[+tr.dataset.fwc].customerId; fw.closed.has(id) ? fw.closed.delete(id) : fw.closed.add(id); fwDraw(el, f); });
    box.querySelectorAll('[data-fwm]').forEach(h => h.onclick = e => { if (e.target.closest('button')) return; const id = cus[+h.dataset.fwm].customerId; fw.closed.has(id) ? fw.closed.delete(id) : fw.closed.add(id); fwDraw(el, f); });
    box.querySelectorAll('[data-fws]').forEach(b => b.onclick = () => fwSuggest(el, f, cus[+b.dataset.fws]));
    box.querySelectorAll('input[data-fw]:not([readonly])').forEach(inp => {
      const [ci, ri, di] = inp.dataset.fw.split('|').map(Number), c = cus[ci], r = c.listRow[ri], x = r.listCell[di];
      const save = () => {
        const raw = inp.value.trim(), q = raw === '' ? null : Number(raw);
        if (q === (has(x.value) ? Number(x.value) : null)) return;
        if (q !== null && !(q >= 0)) { UI.toast('Số suất không được âm', 'err'); inp.value = has(x.value) ? x.value : ''; return; }
        inp.disabled = true;
        Store.act('Forecast/SaveCell', { json: { customerId: c.customerId, deliveryLocationId: r.deliveryLocationId || null, mealType: r.mealType || null, date: U.day(x.date), quantity: q }, quiet: false }).then(z => {
          inp.disabled = false; if (!z.ok) { inp.value = has(x.value) ? x.value : ''; return; }
          bust(); UI.toast(q === null ? 'Đã xóa bản Nháp của ô' : 'Đã lưu ' + U.num(q) + ' suất (bản Nháp)', 'ok'); fwLoad(el, f, true);
        });
      };
      inp.onchange = save; inp.onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); inp.blur(); } };
    });
  }
  function fwHead(el, f) {
    const d = fw.data, h = el.querySelector('#fwHead'); if (!h) return;
    const nm = nextMonday(), rel = fw.week === nm ? ' (tuần sau)' : fw.week === U.addDays(nm, -7) ? ' (tuần này)' : '';
    h.querySelector('#fwLbl').textContent = 'Tuần ' + U.date(fw.week).slice(0, 5) + ' – ' + U.date(U.addDays(fw.week, 6)) + rel;
    const draft = d ? d.draftCells : 0, canEdit = Store.perm(f.id).edit !== false;
    h.querySelector('#fwDraftN').textContent = U.num(draft) + ' ô Nháp chờ công bố';
    const pb = h.querySelector('#fwPub'); pb.disabled = !canEdit || !draft; pb.title = !canEdit ? 'Tài khoản không có quyền Sửa' : !draft ? 'Không còn ô Nháp' : '';
    h.querySelector('#fwSug').disabled = !canEdit;
    const k = el.querySelector('#fwKpis'); if (!k) return;
    const pct = v => has(v) ? U.num(v) + '%' : '–';
    k.innerHTML = d ? UI.kpis([
      UI.kpi('Tổng suất tuần', U.num(d.totalWeek), U.num((d.listCustomer || []).length) + ' khách', 'calc', 'green'),
      UI.kpi('Ô Nháp', U.num(d.draftCells), 'chưa công bố · đã công bố ' + U.num(d.publishedCells) + ' · đã đăng ký ' + U.num(d.registeredCells), 'edit', d.draftCells ? 'orange' : 'green'),
      UI.kpi('Ô thiếu dữ liệu', U.num(d.missingCells), 'nhập tay – dưới 2 tuần có đơn', 'alert', d.missingCells ? 'red' : 'green'),
      UI.kpi('Sai số 4 tuần', pct(d.mape4Weeks), 'dự báo so với thực nhận', 'chart', 'blue')], 'compact') : '';
  }
  function fwLoad(el, f, force) {
    const key = fw.key = 'fw|' + fw.week + '|' + (Store.ctx.branch || '');
    if (force) bust();
    const body = el.querySelector('#fwBody'); if (body && !fw.data) body.innerHTML = '<div class="muted small">Đang tải…</div>';
    cq(key, () => Store.query('Forecast/GetWeek', { WeekStart: fw.week, BranchId: Store.ctx.branch })).then(x => {
      if (fw.key !== key || !el.isConnected) return;
      if (!x.ok || !x.data) { fw.data = null; fwHead(el, f); const b = el.querySelector('#fwBody'); if (b) b.innerHTML = failBox(x.message); return; }
      fw.data = x.data; fwHead(el, f); if (fw.tab === 'week') fwDraw(el, f);
    });
  }
  function fwSuggest(el, f, cus) {
    const who = cus ? '<b>' + esc(cus.customerName || cus.customerCode || '') + '</b>' : 'mọi khách có hợp đồng hiệu lực';
    UI.confirm(`Tạo gợi ý tuần ${U.date(fw.week).slice(0, 5)} – ${U.date(U.addDays(fw.week, 6)).slice(0, 5)} cho ${who}?<div class="small muted mt">Hệ thống lấy trung bình suất thực nhận cùng thứ 4 tuần gần nhất, ghi vào ô Nháp. Ô người đã sửa và ô khách đã đăng ký được giữ nguyên.</div>`, () =>
      Store.act('Forecast/SuggestWeek', { form: { WeekStart: fw.week, CustomerId: cus ? cus.customerId : null } }).then(r => {
        if (!r.ok) return; const d = r.data || {};
        // FIX-E2E-1.6 #69: luôn báo kết quả – N ô Nháp, M ô thiếu dữ liệu (không có suất thực nhận 4 tuần); 0 ô → nói rõ vì sao (hộp thông báo, không chỉ toast).
        const made = (d.created || 0) + (d.refreshed || 0), msg = 'Đã tạo ' + U.num(made) + ' ô Nháp' + (d.skippedEdited ? ' · giữ ' + U.num(d.skippedEdited) + ' ô đã sửa' : '') + (d.insufficientData ? ' · ' + U.num(d.insufficientData) + ' ô thiếu dữ liệu (không có suất thực nhận 4 tuần cùng thứ)' : '');
        if (made) UI.toast(msg, 'ok');
        else UI.modal({ title: 'Tạo gợi ý dự báo', size: 'sm', body: `<p>${esc(msg)}.</p><p class="small muted">${d.insufficientData ? 'Khách chưa có suất thực nhận trong 4 tuần gần nhất – nhập số dự báo trực tiếp vào ô.' : 'Mọi ô của tuần đã có số (khách đăng ký hoặc người đã sửa) – không có ô nào cần gợi ý.'}</p>` });
        fwLoad(el, f, true);
      }), { ok: 'Tạo gợi ý', title: 'Tạo gợi ý dự báo' });
  }
  function fwPublish(el, f) {
    const d = fw.data || {};
    UI.confirm(`Công bố <b>${U.num(d.draftCells || 0)}</b> ô Nháp tuần ${U.date(fw.week).slice(0, 5)} – ${U.date(U.addDays(fw.week, 6)).slice(0, 5)}?<div class="small muted mt">Số đã công bố cũ cùng ô được thay thế. Ô khách đã đăng ký giữ số đăng ký, không công bố. Ô thiếu dữ liệu để trống.</div>`, () =>
      Store.act('Forecast/PublishWeek', { form: { WeekStart: fw.week } }).then(r => {
        if (!r.ok) return; const x = r.data || {};
        UI.toast('Đã công bố ' + U.num(x.published || 0) + ' ô' + (x.skippedRegistered ? ' · bỏ qua ' + U.num(x.skippedRegistered) + ' ô đã đăng ký' : '') + (x.missing ? ' · ' + U.num(x.missing) + ' ô còn trống' : ''), 'ok');
        fwLoad(el, f, true);
      }), { ok: 'Công bố', title: 'Công bố dự báo tuần' });
  }
  function fwHistory(el, f) {
    const p = el.querySelector('#fwBody'); if (!p) return;
    p.innerHTML = '<div class="small muted mb">Các số gợi ý đã công bố (mới nhất trước) – hệ thống tự tạo hằng đêm cho 14 ngày tới từ số đơn cùng thứ của tuần gần nhất.</div><div id="fwHist"></div>';
    const cusName = id => { const c = Store.get('Customer', id); return c ? (c.DisplayName || c.Name || c.Code) : ''; };
    const locName = id => { const l = id && Store.get('CustomerDeliveryLocation', id); return l ? l.Name : 'Chung cho khách'; };
    UI.table(p.querySelector('#fwHist'), {
      cols: [{ k: 'ForecastDate', label: 'Ngày', render: r => U.date(U.day(r.ForecastDate)) }, { k: 'CustomerId', label: 'Khách hàng', render: r => esc(cusName(r.CustomerId)) }, { k: 'DeliveryLocationId', label: 'Điểm giao', render: r => esc(locName(r.DeliveryLocationId)) }, { k: 'MealType', label: 'Buổi', render: r => esc(mealVi(r.MealType)) }, { k: 'ForecastQuantity', label: 'Số suất', num: true, render: r => U.num(r.ForecastQuantity) }, { k: 'VersionNo', label: 'Phiên bản', num: true }, { k: 'Note', label: 'Ghi chú', render: r => esc(r.Note || '') }],
      rows: () => Store.rows('Forecast').filter(r => r.Status === 'Published').sort((a, b) => String(b.ModifiedDate || b.CreatedDate || '').localeCompare(String(a.ModifiedDate || a.CreatedDate || ''))), pageSize: 15
    });
  }
  function fwTab(el, f) {
    el.querySelectorAll('[data-fwtab]').forEach(t => t.classList.toggle('active', t.dataset.fwtab === fw.tab));
    const p = el.querySelector('#fwBody'); if (!p) return;
    if (fw.tab === 'week') { if (fw.data) fwDraw(el, f); else fwLoad(el, f); }
    else if (fw.tab === 'acc') { p.innerHTML = '<div id="fcAcc"><div class="muted small">Đang tải…</div></div>'; loadAccuracy(); }
    else fwHistory(el, f);
  }
  // FC-1.5: độ chính xác dự báo – 4 tuần đã qua gần nhất, theo khách (sai số % = Σ|dự báo − thực nhận| / Σ thực nhận).
  function loadAccuracy() {
    const box = document.getElementById('fcAcc'); if (!box) return;
    APP.fcAccuracy().then(x => {
      const el = document.getElementById('fcAcc'); if (!el) return;
      if (!x.ok || !x.data) { el.innerHTML = failBox(x.message); return; }
      const a = x.data, rows = a.listCustomer || [], warn = a.warningPct;
      const pct = v => v === null || v === undefined ? '–' : U.num(v) + '%';
      el.innerHTML = UI.kpis([UI.kpi('Sai số dự báo', pct(a.errorPct), U.date(U.day(a.from)).slice(0, 5) + ' – ' + U.date(U.day(a.to)).slice(0, 5), 'calc', a.errorPct > warn ? 'red' : 'green'), UI.kpi('Lệch chung', pct(a.biasPct), a.biasPct > 0 ? 'dự báo cao' : a.biasPct < 0 ? 'dự báo thấp' : '', 'chart', 'blue'), UI.kpi('Khách sai số > ' + U.num(warn) + '%', U.num(a.customerOverWarning || 0), '/ ' + U.num(a.customerCount || 0) + ' khách', 'alert', a.customerOverWarning ? 'orange' : 'green')])
        + (rows.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Khách hàng</th><th class="num">Số ngày</th><th class="num">Dự báo</th><th class="num">Thực nhận</th><th class="num">Sai số</th><th class="num">Lệch</th></tr></thead><tbody>${rows.map(r => { const wk = (a.listWeek || []).filter(w => w.customerId === r.customerId); return `<tr title="${esc(wk.map(w => 'Tuần ' + U.date(U.day(w.weekStart)).slice(0, 5) + ': ' + pct(w.errorPct)).join(' · '))}"><td>${esc(r.customerName || r.customerCode || '')}</td><td class="num">${r.days}</td><td class="num">${U.num(r.forecast)}</td><td class="num">${U.num(r.actual)}</td><td class="num">${r.errorPct > warn ? `<b style="color:var(--net-red-t,var(--red,#D64545))">${pct(r.errorPct)}</b>` : pct(r.errorPct)}</td><td class="num">${pct(r.biasPct)}</td></tr>`; }).join('')}</tbody></table></div><div class="small muted mt">So dự báo đã công bố với suất thực nhận (đối soát → POD → số đặt đã chốt). Rê chuột vào dòng để xem từng tuần.</div>` : '<div class="muted small">Chưa có dự báo đã công bố cho các ngày đã qua.</div>');
    });
  }
  // Chế độ API: nhập dự báo theo khách × loại suất × khoảng ngày (Forecast/Import) → bản Nháp phiên bản mới.
  function importForecast() {
    const cus = Store.rows('Customer').filter(c => c.Status !== 'Inactive'), shifts = Store.rows('Shift');
    const d1 = U.addDays(Store.ctx.date, 1);
    UI.modal({
      title: 'Nhập dự báo suất ăn', sub: 'Mỗi lần nhập tạo phiên bản mới ở trạng thái Nháp – bấm Công bố để áp dụng', size: 'lg',
      body: `<div class="form-grid">
          <div class="field"><label>Khách hàng <span class="req">*</span></label><select class="select" id="fiCus">${opts(cus, c => c.DisplayName || c.Code, '— Chọn —')}</select></div>
          <div class="field"><label>Điểm giao</label><select class="select" id="fiLoc"><option value="">Chung cho khách hàng</option></select></div>
          <div class="field"><label>Loại suất <span class="req">*</span></label>${UI.refSelect('fiMeal', 'MealType', { required: true, placeholder: '— Chọn loại suất —' })}</div>
          <div class="field"><label>Ca</label><select class="select" id="fiShift">${opts(shifts, s => Store.label('Shift', s), 'Mọi ca')}</select></div>
          <div class="field"><label>Từ ngày <span class="req">*</span></label><input type="date" class="input" id="fiFrom" value="${d1}"></div>
          <div class="field"><label>Đến ngày <span class="req">*</span></label><input type="date" class="input" id="fiTo" value="${U.addDays(d1, 6)}"></div>
          <div class="field"><label>Điền nhanh số suất mỗi ngày</label><input type="number" min="0" class="input" id="fiAll" placeholder="Nhập rồi áp cho mọi ngày"></div>
          <div class="field"><label>Ghi chú</label><input class="input" id="fiNote" maxlength="500"></div></div>
        <div id="fiDays" class="mt"></div><div class="small muted mt">Ngày để trống sẽ không được nhập.</div>`,
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="fiSave">${I('ok')} Nhập dự báo</button>`,
      onMount: (m, close) => {
        const g = sel => m.querySelector(sel);
        const drawDays = () => {
          const a = g('#fiFrom').value, b = g('#fiTo').value, box = g('#fiDays'), keep = {};
          box.querySelectorAll('[data-day]').forEach(i => { keep[i.dataset.day] = i.value; });
          if (!a || !b || b < a || dayCount(a, b) > 62) { box.innerHTML = '<div class="muted small">Chọn khoảng ngày hợp lệ (tối đa 62 ngày).</div>'; return; }
          const days = Array.from({ length: dayCount(a, b) }, (_, i) => U.addDays(a, i));
          box.innerHTML = `<div class="row-flex">${days.map(k => `<label class="small" style="display:inline-flex;flex-direction:column;gap:3px">${U.date(k).slice(0, 5)}<input type="number" min="0" class="input" style="width:84px;text-align:right" data-day="${k}" value="${esc(keep[k] || '')}"></label>`).join('')}</div>`;
        };
        const onCus = () => { const cid = g('#fiCus').value; g('#fiLoc').innerHTML = opts(cid ? Store.by('CustomerDeliveryLocation', 'CustomerId', cid) : [], l => l.Name, 'Chung cho khách hàng'); };
        g('#fiCus').onchange = onCus; g('#fiFrom').onchange = drawDays; g('#fiTo').onchange = drawDays;
        g('#fiAll').oninput = e => g('#fiDays').querySelectorAll('[data-day]').forEach(i => { i.value = e.target.value; });
        onCus(); drawDays();
        g('#fiSave').onclick = () => {
          const cid = g('#fiCus').value, meal = g('#fiMeal').value.trim();
          if (!cid) return UI.toast('Chọn khách hàng', 'err');
          if (!meal) return UI.toast('Nhập loại suất', 'err');
          const ins = [...g('#fiDays').querySelectorAll('[data-day]')].filter(i => i.value !== '');
          if (!ins.length) return UI.toast('Nhập số suất cho ít nhất 1 ngày', 'err');
          if (ins.some(i => !(Number(i.value) >= 0))) return UI.toast('Số suất không được âm', 'err');
          // JSON vì là danh sách dòng dự báo.
          Store.act('Forecast/Import', { json: { note: g('#fiNote').value.trim() || null, listItem: ins.map(i => ({ customerId: cid, deliveryLocationId: g('#fiLoc').value || null, forecastDate: i.dataset.day, shiftId: g('#fiShift').value || null, mealType: meal, forecastQuantity: Number(i.value) })) }, tables: ['Forecast'] })
            .then(r => { if (!r.ok) return; bust(); close(); const d = r.data || {}; UI.toast('Đã nhập ' + U.num(d.created || ins.length) + ' dòng dự báo (bản Nháp' + (d.versionNo ? ', phiên bản ' + d.versionNo : '') + ') – bấm Công bố để áp dụng', 'ok'); APP.refresh(); });
        };
      }
    });
  }
  // DBX-1.2 (D-175 a): bỏ màn "Độ chính xác dự báo" (crm-forecast) – link cũ #/crm-forecast chuyển sang Đăng ký suất tuần (core/app.js renderScreen).
  // Số lệch gợi ý 4 tuần dùng chung cho tab Dự báo hồ sơ khách (DBX-1.3) và ô Bảng điều hành (DBX-1.4) – cache 60 giây theo chi nhánh / khách.
  APP.fcAccuracy = customerId => cq('fcacc|' + (Store.ctx.branch || '') + '|' + (customerId || ''),
    () => Store.query('Forecast/GetAccuracy', customerId ? { CustomerId: customerId } : { BranchId: Store.ctx.branch }), 60000);
  // ---------- Chính sách giá: tra đơn giá áp dụng ----------
  // Chế độ API: PricePolicy/Resolve trả đơn giá áp dụng cho (khách, hợp đồng, loại suất, ngày) – ưu tiên chính sách theo hợp đồng → theo khách → đơn giá trong hợp đồng.
  function resolvePrice() {
    const cus = UI.liveRows('Customer'); // GOLIVE-1.4: bỏ khách Ngừng hoạt động
    const SRC = { 'PricePolicy:Contract': 'Chính sách giá theo hợp đồng', 'PricePolicy:Customer': 'Chính sách giá theo khách hàng', ContractMeal: 'Đơn giá loại suất trong hợp đồng' };
    UI.modal({
      title: 'Tra đơn giá áp dụng', sub: 'Đơn giá hệ thống sẽ dùng khi tạo dòng đơn hàng',
      body: `<div class="form-grid">
          <div class="field"><label>Khách hàng <span class="req">*</span></label><select class="select" id="rpCus">${opts(cus, c => c.DisplayName || c.Code, '— Chọn —')}</select></div>
          <div class="field"><label>Hợp đồng</label><select class="select" id="rpCt"><option value="">Không chọn</option></select></div>
          <div class="field"><label>Loại suất</label>${UI.refSelect('rpMeal', 'MealType', { placeholder: '— Mọi loại suất —' })}</div>
          <div class="field"><label>Ngày áp dụng</label><input type="date" class="input" id="rpDate" value="${Store.ctx.date}"></div></div>
        <div id="rpOut" class="mt"></div>`,
      foot: `<button class="btn" data-close>Đóng</button><button class="btn primary" id="rpGo">${I('calc')} Tra giá</button>`,
      onMount: m => {
        const g = sel => m.querySelector(sel);
        g('#rpCus').onchange = () => { const cid = g('#rpCus').value; g('#rpCt').innerHTML = opts(cid ? Store.by('Contract', 'CustomerId', cid) : [], c => (c.ContractNumber || '') + (c.Name ? ' · ' + c.Name : ''), 'Không chọn'); g('#rpOut').innerHTML = ''; };
        g('#rpGo').onclick = () => {
          const cid = g('#rpCus').value, out = g('#rpOut'); if (!cid) return UI.toast('Chọn khách hàng', 'err');
          out.innerHTML = '<div class="muted small">Đang tra…</div>';
          Store.query('PricePolicy/Resolve', { CustomerId: cid, ContractId: g('#rpCt').value, MealType: g('#rpMeal').value.trim(), Date: g('#rpDate').value }).then(x => {
            if (!out.isConnected) return;
            if (!x.ok || !x.data) { out.innerHTML = failBox(x.message || 'Không tìm thấy đơn giá áp dụng'); return; }
            out.innerHTML = `<div class="notice ok">${I('ok')}<div><b>${U.money(x.data.unitPrice)}</b> / suất<div class="small">Nguồn: ${esc(SRC[x.data.source] || x.data.source || '')}</div></div></div>`;
          });
        };
      }
    });
  }
  APP.register('crm-price-policy', (el, f) => {
    APP.genericList(el, f);
    if (!Store.isLive) return;
    const ha = el.querySelector('.heading-actions');
    if (ha && !ha.querySelector('#rpOpen')) { ha.insertAdjacentHTML('afterbegin', `<button class="btn" id="rpOpen">${I('calc')} Tra đơn giá áp dụng</button>`); ha.querySelector('#rpOpen').onclick = resolvePrice; }
  });
  // ---------- Gửi phê duyệt dùng chung ----------
  APP.submitApproval = (btype, table, id, steps, title) => {
    const n = Store.rows('ApprovalRequest').length + 1;
    const ar = Store.add('ApprovalRequest', { RequestNo: 'PD-2611-' + String(n).padStart(3, '0'), BusinessType: btype, BusinessId: id, RequestedBy: Store.user.id, RequestedAt: U.iso(new Date()), RequestStatus: 'Pending', CurrentStepNo: 1, PriorityCode: 'NORMAL', DueAt: U.addDays(Store.ctx.date, 1) + 'T17:00', PayloadJson: JSON.stringify({ title }) });
    steps.forEach((s, i) => { const g = Store.one('UserGroup', 'Name', s[0]); const uc = g && Store.one('UserClaim', 'UserGroupId', g.Id); Store.add('ApprovalStep', { ApprovalRequestId: ar.Id, StepNo: i + 1, ApproverUserId: uc ? uc.UserId : null, ApproverRoleCode: s[0], DecisionStatus: 'Waiting', AssignedAt: U.iso(new Date()), DueAt: ar.DueAt }); });
    Store.add('ApprovalItem', { ApprovalRequestId: ar.Id, ItemType: btype, ItemId: id, ActionCode: 'APPROVE', ItemStatus: 'Pending' });
    UI.toast(`Đã gửi phê duyệt ${esc(ar.RequestNo)} – ${steps.length} cấp (ApprovalRequest/ApprovalStep · DEMO)`, 'ok');
    return ar;
  };
})();

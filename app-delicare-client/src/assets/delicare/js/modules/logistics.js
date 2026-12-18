/* P7 – Phản ánh (log-complaint) + tiện ích giao hàng dùng chung: APP.logPick (xe / tài xế), APP.logRoute (thao tác trang chuyến), APP.logComplaint.
 * GH-2.3 (D-198 l): đã bỏ các màn cũ Đóng gói / Đơn giao / Tuyến giao / Thực hiện giao / Thu hồi khay / Kiểm khay / Sổ bao bì – thay bằng log-dispatch.js, log-today.js. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const EX = ['READY', 'LOADED', 'DISPATCHED', 'ARRIVED', 'DELIVERED'];
  const ls = { date: null };
  // Bảng tải lại sau action giao hàng (backend ghi nhiều bảng trong một giao dịch).
  const LT = ['DeliveryRoute', 'DeliveryStop', 'DeliveryOrder', 'DeliveryExecution', 'DeliveryLoading', 'DeliveryEvent', 'ProofOfDeliverie', 'Order', 'CustomerComplaint', 'ComplaintHistory', 'TemperatureLog'];
  const stopOf = x => Store.one('DeliveryStop', 'DeliveryOrderId', x.DeliveryOrderId);
  // Hộp nhập nhiệt độ + hành động khắc phục; run(tc, ca) trả Promise { ok } – chỉ đóng hộp khi thành công.
  function tempPrompt(title, run) {
    UI.modal({ title, size: 'sm',
      body: `<div class="field"><label>Nhiệt độ thùng giữ nhiệt (°C)</label><input type="number" step="0.1" class="input" id="tpC"></div><div class="field mt"><label>Hành động khắc phục (khi dưới ngưỡng) <code>CorrectiveAction</code></label><input class="input" id="tpA"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="tpOk">Xác nhận</button>',
      onMount: (m, close) => m.querySelector('#tpOk').onclick = () => { const v = m.querySelector('#tpC').value; Promise.resolve(run(v === '' ? null : Number(v), m.querySelector('#tpA').value.trim())).then(r => { if (r && r.ok) close(); }); } });
  }
  // ================= CHẾ ĐỘ DỮ LIỆU THẬT – tiện ích dùng chung của module (docs/frontend-handoff/BE2.1.md, BE2.5.md, BE3.1.md, P8.md) =================
  const PT = ['PackingOrder', 'PackingResult', 'ProductionBatche', 'MealWasteRecord'];
  const CT = ['ContainerReturn', 'ReturnInspection', 'PackagingLedger', 'CleaningBatche'];
  // Đọc qua action riêng có nhớ tạm 30 giây: trả kết quả đã có (hoặc null khi đang tải) và tự vẽ lại màn hình khi có kết quả mới.
  const qc = {};
  function live(path, params) {
    const k = path + '|' + JSON.stringify(params || {}), c = qc[k];
    if (c && c.x && !c.busy && Date.now() - c.at < 30000) return c.x;
    if (!c || !c.busy) {
      const scr = APP.current, e = qc[k] = { busy: true, x: c ? c.x : null, at: 0 };
      Store.query(path, params).then(x => { e.busy = false; e.x = x; e.at = Date.now(); if (qc[k] === e && APP.current === scr && !document.querySelector('.overlay, .drawer-wrap')) APP.refresh(); });
    }
    return c ? c.x : null;
  }
  const bust = () => Object.keys(qc).forEach(k => delete qc[k]);
  // Tải trước các bảng mà hộp nhập liệu của màn hình cần (danh sách chọn), để bấm nút là có dữ liệu.
  const need = (...ts) => ts.forEach(t => Store.ensure(t));
  const warnHtml = w => (w || []).length ? '<br><span class="small">' + w.map(s => esc(s)).join('<br>') + '</span>' : '';
  // Sau thao tác ghi thành công: bỏ dữ liệu nhớ tạm, báo kết quả (kèm cảnh báo của máy chủ) và vẽ lại.
  const done = (x, msg) => { bust(); const w = (x.data && x.data.listWarning) || []; UI.toast(msg + warnHtml(w), w.length ? 'warn' : 'ok'); APP.refresh(); };
  const rowBtn = (td, cls, text, fn) => { const b = document.createElement('button'); b.className = 'btn xs ' + cls; b.textContent = text; b.onclick = e => { e.stopPropagation(); fn(); }; td.insertBefore(document.createTextNode(' '), td.firstChild); td.insertBefore(b, td.firstChild); };
  const headBtn = (el, html) => { const h = el.querySelector('.heading-actions'); if (h) h.insertAdjacentHTML('afterbegin', html); };
  const val = (m, id) => { const e = m.querySelector('#' + id); return e ? e.value.trim() : ''; };
  const numOr = v => v === '' ? null : Number(v);
  const opt = (v, l, sel) => `<option value="${esc(v)}" ${sel ? 'selected' : ''}>${esc(l)}</option>`;
  const fld = (label, html, full) => `<div class="field ${full ? 'full' : ''}"><label>${label}</label>${html}</div>`;
  const dtOf = (day, time) => time ? day + 'T' + time + ':00' : null;
  const orderLabel = o => (o.OrderNumber || o.OrderNo || '') + ' · ' + Store.label('Customer', o.CustomerId) + ' · ' + U.date(o.DeliveryDate || o.MealDate);
  const doLabel = d => (d.DeliveryNumber || d.DeliveryNo || '') + ' · ' + Store.label('Customer', d.CustomerId) + ' · ' + U.date(d.DeliveryDate);
  function dlg(title, body, ok, onOk, o = {}) {
    return UI.modal({ title, sub: o.sub, size: o.size === undefined ? 'sm' : o.size, body: `<div class="form-grid">${body}</div>`, foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="lgOk">${ok}</button>`,
      onMount: (m, close) => { m.querySelector('#lgOk').onclick = () => onOk(m, close); if (o.mount) o.mount(m); } });
  }

  // ---------- Chuyến xe: DeliveryRoute/Plan · Create · UpdateStops ----------
  const vehicles = () => Store.rows('Vehicle').filter(v => !/^(maintenance|inactive)$/i.test(v.Status || ''));
  const vehLabel = v => (v.LicensePlate || v.Code || '') + (v.VehicleType ? ' · ' + v.VehicleType : '') + (v.Capacity ? ' · ' + U.num(v.Capacity) + ' suất' : '');
  // FIX-E2E-1.6 (D-163 f – #25): ô Tài xế chỉ nhân viên đang làm có chức vụ Tài xế / Lái xe hoặc là tài xế mặc định của xe (chưa có ai → toàn bộ nhân viên đang làm).
  const drivers = () => {
    const all = Store.rows('Employee').filter(e => !e.Status || e.Status === 'Active');
    const def = new Set(Store.rows('Vehicle').map(v => v.DefaultDriverEmployeeId).filter(Boolean));
    const d = all.filter(e => def.has(e.Id) || /tài xế|lái xe/i.test(Store.label('Position', e.PositionId) || ''));
    return (d.length ? d : all).sort((a, b) => String(a.FullName || '').localeCompare(String(b.FullName || ''), 'vi'));
  };
  const driverOpts = () => opt('', '— Chưa chọn tài xế —', true) + drivers().map(e => opt(e.Id, Store.label('Employee', e))).join('');
  // GH-1.2: màn Giao hàng hôm nay (log-today.js) dùng chung nguồn xe / tài xế.
  APP.logPick = { vehicles, vehLabel, drivers };
  function routeStops(r) {
    const stops = Store.by('DeliveryStop', 'DeliveryRouteId', r.Id).filter(s => s.DeliveryOrderId).sort((a, b) => a.SequenceNo - b.SequenceNo);
    if (!stops.length) return UI.toast('Chuyến chưa có điểm dừng', 'warn');
    UI.modal({ title: 'Sắp xếp điểm dừng – ' + esc(r.RouteNo || ''), sub: 'Đổi thứ tự và giờ đến dự kiến. Điểm có số thứ tự lớn nhất là điểm cuối.',
      body: `<div class="table-wrap"><table class="table dc-table dt"><thead><tr><th style="width:90px">Thứ tự</th><th>Điểm giao</th><th class="num">Suất</th><th style="width:130px">Giờ đến dự kiến</th></tr></thead><tbody>${stops.map(s => `<tr data-stop="${esc(s.Id)}"><td><input type="number" min="1" class="input" data-sq value="${esc(s.SequenceNo)}"></td><td>${esc(Store.label('CustomerDeliveryLocation', s.DeliveryLocationId))}</td><td class="num">${U.num(s.PlannedMealQty)}</td><td><input type="time" class="input" data-sa value="${esc(U.time(s.PlannedArrival))}"></td></tr>`).join('')}</tbody></table></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="lgOk">Lưu thứ tự</button>',
      onMount: (m, close) => m.querySelector('#lgOk').onclick = () => {
        const listStop = stops.map(s => { const tr = m.querySelector(`[data-stop="${s.Id}"]`); return { deliveryOrderId: s.DeliveryOrderId, sequenceNo: Number(tr.querySelector('[data-sq]').value), plannedArrival: dtOf(U.day(s.PlannedArrival) || U.day(r.DeliveryDate), tr.querySelector('[data-sa]').value) }; });
        if (listStop.some(s => !Number.isInteger(s.sequenceNo) || s.sequenceNo < 1)) return UI.toast('Thứ tự phải là số nguyên từ 1', 'err');
        if (new Set(listStop.map(s => s.sequenceNo)).size !== listStop.length) return UI.toast('Thứ tự điểm dừng không được trùng nhau', 'err');
        Store.act('DeliveryRoute/UpdateStops', { method: 'PUT', json: { id: r.Id, listStop }, tables: LT }).then(x => { if (!x.ok) return; close(); done(x, 'Đã lưu thứ tự điểm dừng'); });
      } });
  }
  // Tài xế ghi vị trí hiện tại của xe (sổ sự kiện giao – chỉ ghi thêm). Chỉ khi chuyến Đang xếp / Đang giao.
  function recordPosition(routeId) {
    if (!navigator.geolocation) return UI.toast('Thiết bị không hỗ trợ định vị', 'err');
    UI.toast('Đang lấy vị trí của thiết bị…');
    navigator.geolocation.getCurrentPosition(
      p => Store.act('DeliveryEvent/RecordPosition', { form: { RouteId: routeId, Latitude: p.coords.latitude.toFixed(6), Longitude: p.coords.longitude.toFixed(6) }, tables: ['DeliveryEvent'] }).then(x => { if (x.ok) UI.toast('Đã ghi vị trí xe', 'ok'); }),
      e => UI.toast(e && e.code === 1 ? 'Chưa cho phép trình duyệt dùng vị trí của thiết bị' : 'Không lấy được vị trí của thiết bị', 'err'),
      { enableHighAccuracy: true, timeout: 15000, maximumAge: 30000 });
  }

  // UI-6 (D-80): trang chi tiết chuyến (modules/detail-prod.js – APP.logRoute) gọi lại đúng các thao tác của màn Tuyến giao.
  APP.logRoute = {
    load: id => Promise.all(['DeliveryRoute', 'DeliveryOrder', 'DeliveryStop', 'Vehicle'].map(t => Store.ensure(t))).then(() => routeLoad(id)),
    dispatch: id => Store.ensure('DeliveryRoute').then(() => routeDispatch(id)),
    stops: id => Promise.all(['DeliveryRoute', 'DeliveryStop', 'CustomerDeliveryLocation'].map(t => Store.ensure(t))).then(() => routeStops(Store.get('DeliveryRoute', id))),
    position: id => recordPosition(id),
    print: id => Store.download('Common/PrintBatch', null, { deliveryRouteId: id }),
    note: id => Store.download('DeliveryRoute/ExportDeliveryNote', { id }).then(x => { if (x.ok) UI.toast('Đã xuất ' + esc(x.fileName || 'biên bản giao hàng'), 'ok'); }),
  };
  function routeLoad(id) {
    const r = Store.get('DeliveryRoute', id); if (!r) return UI.toast('Đang tải dữ liệu chuyến – thử lại sau giây lát.', 'warn'); const v = Store.get('Vehicle', r.VehicleId);
      // Chế độ API: DeliveryRoute/Load – backend ghi DeliveryLoading + DeliveryExecution và kiểm tra lệnh đóng gói.
      if (Store.isLive) return Store.act('DeliveryRoute/Load', { json: { id: r.Id, listItem: Store.by('DeliveryOrder', 'DeliveryRouteId', r.Id).map(d => ({ deliveryOrderId: d.Id, loadedQty: U.sum(Store.by('DeliveryStop', 'DeliveryOrderId', d.Id), 'PlannedMealQty') || null })) }, tables: LT }).then(x => { if (x.ok) { bust(); UI.toast('Đã xếp hàng lên xe', 'ok'); APP.refresh(); } });
Store.by('DeliveryOrder', 'DeliveryRouteId', r.Id).forEach(d => { if (!Store.one('DeliveryLoading', 'DeliveryOrderId', d.Id)) Store.add('DeliveryLoading', { DeliveryRouteId: r.Id, DeliveryOrderId: d.Id, LoadedQty: U.sum(Store.by('DeliveryStop', 'DeliveryOrderId', d.Id), 'PlannedMealQty'), LoadingTime: U.iso(new Date()), LoadingDate: U.iso(new Date()), VehicleCode: v && v.Code, Status: 'Loaded' }); if (!Store.one('DeliveryExecution', 'DeliveryOrderId', d.Id)) Store.add('DeliveryExecution', { DeliveryOrderId: d.Id, DeliveryRouteId: r.Id, Status: 'LOADED', VehicleCode: v && v.Code, DriverName: Store.label('Employee', r.DriverId) }); }); Store.update('DeliveryRoute', r.Id, { Status: 'Loading' }); UI.toast('Đã xếp hàng – DeliveryLoading + DeliveryExecution (LOADED). GAP-C-03: chưa liên kết PackingOrder.', 'ok'); APP.refresh();
  }
  function routeDispatch(id) {
    const r = Store.get('DeliveryRoute', id); if (!r) return UI.toast('Đang tải dữ liệu chuyến – thử lại sau giây lát.', 'warn');
      // Chế độ API: DeliveryRoute/Dispatch – ghi nhiệt độ lúc xuất bến (backend chặn khi dưới ngưỡng mà không có hành động khắc phục).
      if (Store.isLive) return tempPrompt('Xuất bến tuyến ' + esc(r.RouteNo), (tc, ca) => Store.act('DeliveryRoute/Dispatch', { form: { Id: r.Id, TemperatureC: tc, CorrectiveAction: ca }, tables: LT }).then(x => { if (x.ok) { bust(); UI.toast('Tuyến đã xuất bến', 'ok'); APP.refresh(); } return x; }));
      Store.update('DeliveryRoute', r.Id, { Status: 'InTransit', ActualStart: U.iso(new Date()) }); Store.by('DeliveryExecution', 'DeliveryRouteId', r.Id).forEach(x => { if (['READY', 'LOADED'].includes(x.Status)) { Store.update('DeliveryExecution', x.Id, { Status: 'DISPATCHED', DispatchedAt: U.iso(new Date()), DepartedAt: U.iso(new Date()) }); Store.add('DeliveryEvent', { DeliveryRouteId: r.Id, DeliveryOrderId: x.DeliveryOrderId, EventType: 'DISPATCHED', EventAt: U.iso(new Date()), Latitude: 21.1388, Longitude: 105.8464, Description: 'Xe xuất bến', SourceChannel: 'WEB' }); } }); UI.toast('Tuyến đã xuất bến – DeliveryEvent DISPATCHED', 'ok'); APP.refresh();
  }
  // Tạo phản ánh qua CustomerComplaint/Create: máy chủ tự sinh số, tính hạn xử lý theo mức độ và ghi lịch sử.
  function complaintCreate() {
    const cs = UI.liveRows('Customer'); // GOLIVE-1.4: bỏ khách Ngừng hoạt động if (!cs.length) return UI.toast('Chưa có khách hàng', 'warn');
    // GOLIVE-1.3 (POS-E20-1): chỉ đơn đã tới ngày ăn (hôm nay trở về trước – phản ánh là về suất đã giao), mới nhất lên đầu (hôm nay, hôm qua…);
    // đơn tương lai / đã hủy không có trong danh sách → không gắn nhầm. Ô chọn dài tự có ô tìm (UI.enhanceSelects).
    const dayOf = o => U.day(o.DeliveryDate || o.MealDate || '');
    const orders = cid => opt('', '— Không gắn đơn hàng —', true) + Store.by('Order', 'CustomerId', cid)
      .filter(o => dayOf(o) && dayOf(o) <= Store.ctx.date && !['Cancelled', 'Canceled', 'Draft'].includes(o.Status))
      .sort((a, b) => dayOf(b).localeCompare(dayOf(a))).slice(0, 100)
      .map(o => opt(o.Id, (o.OrderNumber || o.OrderNo || '') + ' · ' + U.date(o.DeliveryDate || o.MealDate) + (dayOf(o) === Store.ctx.date ? ' (hôm nay)' : dayOf(o) === U.addDays(Store.ctx.date, -1) ? ' (hôm qua)' : ''))).join('');
    dlg('Tạo phản ánh của khách hàng', fld('Khách hàng *', `<select class="select" id="ccC">${cs.map(c => opt(c.Id, Store.label('Customer', c))).join('')}</select>`, true) + fld('Đơn hàng liên quan', `<select class="select" id="ccO">${orders(cs[0].Id)}</select>`, true) +
      fld('Kênh tiếp nhận', UI.refSelect('ccS', 'ComplaintChannel', { placeholder: '— Chọn kênh —' })) + fld('Phân loại', UI.refSelect('ccK', 'ComplaintCategory', { placeholder: '— Chọn phân loại —' })) +
      fld('Mức độ', `<select class="select" id="ccV">${opt('High', 'Cao')}${opt('Medium', 'Trung bình', true)}${opt('Low', 'Thấp')}</select>`, true) + fld('Nội dung phản ánh *', '<textarea class="input" rows="3" id="ccD" maxlength="1800"></textarea>', true),
      'Tạo phản ánh', (m, close) => {
        const desc = val(m, 'ccD'); if (!desc) return UI.toast('Nhập nội dung phản ánh', 'err');
        Store.act('CustomerComplaint/Create', { form: { CustomerId: val(m, 'ccC'), OrderId: val(m, 'ccO'), SourceChannel: val(m, 'ccS'), CategoryCode: val(m, 'ccK'), Severity: val(m, 'ccV'), Description: desc }, tables: ['CustomerComplaint', 'ComplaintHistory'] })
          .then(x => { if (!x.ok) return; close(); done(x, 'Đã tạo phản ánh ' + esc((x.data && x.data.complaint && x.data.complaint.complaintNo) || '')); });
      }, { size: '', mount: m => { m.querySelector('#ccC').onchange = e => { m.querySelector('#ccO').innerHTML = orders(e.target.value); }; } });
  }
  APP.register('log-complaint', (el, f) => {
    // Chế độ API: CustomerComplaint/GetList – quá hạn / số giờ còn lại do máy chủ tính, đếm số phản ánh quá hạn.
    if (Store.isLive) need('Customer', 'Order');
    const cl = Store.isLive ? live('CustomerComplaint/GetList', { Page: 1, PageSize: 500 }) : null, ci = {};
    const cd = cl && cl.ok && cl.data ? cl.data : null;
    if (cd) (cd.listItem || []).forEach(i => { if (i.complaint) ci[i.complaint.id] = i; });
    const overdue = r => ci[r.Id] ? !!ci[r.Id].isOverdue : !!(r.SlaDueAt && r.SlaDueAt < U.iso(new Date()) && !['Resolved', 'Closed'].includes(r.ComplaintStatus));
    const due = r => { const i = ci[r.Id]; if (!i || i.hoursToDue == null || ['Resolved', 'Closed', 'Rejected'].includes(r.ComplaintStatus)) return ''; const h = Math.round(Math.abs(Number(i.hoursToDue))); return `<div class="small ${i.isOverdue ? 'bad' : 'muted'}">${i.isOverdue ? 'Quá hạn ' : 'Còn '}${h} giờ</div>`; };
    // DMTC-4.7 (D-174 h): khuôn danh sách gọn – thẻ / chip trạng thái + khung "n phản ánh quá hạn" → tab (Quá hạn theo máy chủ – hạn theo mức độ, BUSINESS_FLOW_MAP 7.1).
    const DONE = ['Resolved', 'Closed', 'Rejected'], SEV = { High: 'Cao', Medium: 'Trung bình', Low: 'Thấp' };
    const stVi = v => UI.statusVi('CustomerComplaint', 'ComplaintStatus', v) || v, cus = r => (ci[r.Id] && ci[r.Id].customerName) || Store.label('Customer', r.CustomerId) || '';
    const txt = (list, v) => (Store.refList(list).find(x => x.code === v) || {}).name || (UI.STATUS_VI && UI.STATUS_VI[v]) || v; // nhãn theo danh mục máy chủ (như cột)
    const L2 = Store.isLive ? { item: 'phản ánh', unit: 'phản ánh', placeholder: 'Tìm số phản ánh, khách hàng, nội dung…', searchText: r => [r.ComplaintNo, cus(r), r.Description].join(' '),
      tabs: [{ k: 'all', label: 'Tất cả', pred: () => true }, { k: 'open', label: stVi('Open'), pred: r => r.ComplaintStatus === 'Open' },
        { k: 'prog', label: stVi('InProgress'), pred: r => r.ComplaintStatus === 'InProgress' }, { k: 'late', label: 'Quá hạn', warn: true, pred: r => !DONE.includes(r.ComplaintStatus) && overdue(r) }],
      filters: [{ k: 'st', label: 'Trạng thái', get: r => r.ComplaintStatus, fmt: stVi },
        { k: 'sev', label: 'Mức độ', get: r => r.Severity, order: ['High', 'Medium', 'Low'], fmt: v => SEV[v] || v },
        { k: 'cat', label: 'Phân loại', get: r => r.CategoryCode || '__none', fmt: v => (v === '__none' ? 'Chưa phân loại' : txt('ComplaintCategory', v)) },
        { k: 'ch', label: 'Kênh tiếp nhận', get: r => r.SourceChannel || '__none', fmt: v => (v === '__none' ? 'Chưa ghi kênh' : txt('ComplaintChannel', v)) },
        { k: 'cus', label: 'Khách hàng', get: r => r.CustomerId, fmt: v => Store.label('Customer', v) || 'Khác' }] } : null;
    APP.genericList(el, f, { noTransit: true, noAdd: Store.isLive, list2: L2, sort: Store.isLive ? 'ReceivedAt' : undefined, dir: -1,
      cols: [{ k: 'ComplaintNo', label: 'Số phản ánh', render: r => `<span class="dl-code">${esc(r.ComplaintNo || '')}</span>` }, { k: 'CustomerId', label: 'Khách hàng', text: cus, sortv: r => cus(r) || 'zz', render: r => `<span class="dl-nm">${esc(cus(r))}</span>${Store.isLive && r.Description ? `<div class="muted small dl-one" style="max-width:260px" title="${esc(r.Description)}">${esc(r.Description)}</div>` : ''}` },
        { k: 'CategoryCode', label: 'Phân loại' }, { k: 'Severity', label: 'Mức độ', text: r => (ci[r.Id] && ci[r.Id].severityName) || SEV[r.Severity] || r.Severity || '', sortv: r => ['High', 'Medium', 'Low'].indexOf(r.Severity), render: r => UI.badge((ci[r.Id] && ci[r.Id].severityName) || r.Severity) },
        { k: 'ReceivedAt', label: 'Tiếp nhận' }, { k: 'SlaDueAt', label: Store.isLive ? 'Hạn xử lý' : 'Hạn SLA', text: r => (r.SlaDueAt ? U.dt(r.SlaDueAt) : ''), sortv: r => r.SlaDueAt || '', render: r => `<span class="${overdue(r) ? 'bad' : ''}">${U.dt(r.SlaDueAt)}</span>${due(r)}` }, { k: 'ComplaintStatus', label: 'Trạng thái' }],
      top: Store.isLive ? '' : `<div class="notice warn">${I('alert')}<div><b>GAP-F-02 (SLA):</b> chỉ có cột CustomerComplaint.SlaDueAt – chưa có đặc tả SLA theo hợp đồng.</div></div>` });
    if (Store.isLive && Store.perm(f.id).add !== false) { headBtn(el, `<button class="btn primary" id="ccNew">${I('plus')} Tạo phản ánh</button>`); el.querySelector('#ccNew').onclick = complaintCreate; }
    // BIZ-3.1 (D-77 – A6): phản ánh Thiếu suất / Hỏng / Không đạt nhiệt độ có đơn gốc → nút Tạo đơn bù (đơn Đã chốt, giá 0 khi lỗi Delicare).
    // MENU-5.2 (D-79): cần Thêm Phản ánh VÀ Thêm Đơn đặt suất (CSKH ghi phản ánh nhưng không tạo đơn bù – Trưởng KD / SAL-CON / quản trị tạo).
    if (Store.isLive && Store.perm(f.id).add === true && Store.perm('crm-order').add === true) APP.rowExtra(el, tr => {
      const r = Store.get('CustomerComplaint', tr.dataset.row); if (!r || !r.OrderId || !['SHORTAGE', 'DAMAGED', 'TEMPERATURE'].includes(String(r.CategoryCode || '').toUpperCase()) || !['Open', 'InProgress'].includes(r.ComplaintStatus)) return;
      const td = tr.querySelector('.actions'); if (!td || td.querySelector('[data-bu]')) return;
      td.insertAdjacentHTML('afterbegin', '<button class="btn xs danger" data-bu>Tạo đơn bù</button> ');
      td.querySelector('[data-bu]').onclick = e => { e.stopPropagation(); complaintCompensate(r); };
    });
    // KTS-1 (D-194 gói 7, CS-E21-2): Ghi giảm trừ vào đối soát của đơn gốc (suất lỗi Delicare – trừ khỏi số tính tiền Bảng kê) – người có Sửa Đối soát suất ăn.
    if (Store.isLive && Store.perm('crm-reconciliation').edit === true && APP.reconDeduct) APP.rowExtra(el, tr => {
      const r = Store.get('CustomerComplaint', tr.dataset.row); if (!r || !r.OrderId || !['SHORTAGE', 'DAMAGED', 'TEMPERATURE'].includes(String(r.CategoryCode || '').toUpperCase()) || ['Closed', 'Rejected'].includes(r.ComplaintStatus)) return;
      const td = tr.querySelector('.actions'); if (!td || td.querySelector('[data-gt]')) return;
      td.insertAdjacentHTML('afterbegin', '<button class="btn xs" data-gt>Ghi giảm trừ</button> ');
      td.querySelector('[data-gt]').onclick = e => { e.stopPropagation(); APP.reconDeduct(r); };
    });
    APP.rowExtra(el, tr => { const r = Store.get('CustomerComplaint', tr.dataset.row); const nx = APP.nextStatus('CustomerComplaint', 'ComplaintStatus', r.ComplaintStatus); if (!nx) return; const td = tr.querySelector('.actions'); td.insertAdjacentHTML('afterbegin', `<button class="btn xs orange" data-nx>→ ${esc(UI.statusVi('CustomerComplaint', 'ComplaintStatus', nx))}</button> `); td.querySelector('[data-nx]').onclick = () => complaintNext(r, nx); });
  });
  // Tạo đơn bù / chuyển bước xử lý – dùng chung cho danh sách và trang chi tiết (UI-6, modules/detail-sales.js gọi qua APP.logComplaint).
  // r = dòng PascalCase { Id, ComplaintNo, ComplaintStatus }; nx = trạng thái tiếp theo.
  function complaintCompensate(r) {
    UI.modal({ title: 'Tạo đơn bù – ' + esc(r.ComplaintNo || ''), size: 'sm',
      body: '<p style="margin-top:0">Đơn bù cùng ngày ăn, cùng điểm giao, loại suất / lựa chọn theo đơn gốc; <b>đã chốt ngay</b>, bếp được báo nấu ưu tiên.</p><div class="field"><label>Số suất bù</label><input type="number" min="1" class="input" id="buQ" placeholder="Trống = số khách từ chối khi bàn giao"></div><label class="row-flex small"><input type="checkbox" id="buC"> Khách đặt thêm – tính tiền (mặc định lỗi Delicare, giá 0)</label><div class="field mt"><label>Ghi chú</label><input class="input" id="buN" maxlength="500"></div>',
      foot: '<button class="btn" data-close>Hủy</button><button class="btn danger" id="buOk">Tạo đơn bù</button>',
      onMount: (m, close) => m.querySelector('#buOk').onclick = () => { const q = m.querySelector('#buQ').value; if (q !== '' && !(Number(q) > 0)) return UI.toast('Số suất phải lớn hơn 0', 'err');
        Store.act('CustomerComplaint/CreateCompensationOrder', { form: { Id: r.Id, Quantity: q === '' ? null : Number(q), ChargeCustomer: m.querySelector('#buC').checked, Note: m.querySelector('#buN').value.trim() || null }, tables: ['CustomerComplaint', 'ComplaintHistory', 'Order', 'OrderLine'] })
          .then(x => { if (!x.ok) return; close(); bust(); UI.toast(esc(x.message || 'Đã tạo đơn bù'), 'ok'); APP.refresh(); }); } });
  }
  function complaintNext(r, nx) {
    UI.confirm(`Chuyển phản ánh ${esc(r.ComplaintNo)} sang ${UI.badge(nx, 'CustomerComplaint', 'ComplaintStatus')}? Lịch sử phản ánh được ghi lại.`, note => { const old = r.ComplaintStatus;
      // Chế độ API: CustomerComplaint/Assign · Resolve · Close · Reject (backend ghi ComplaintHistory, tính SLA).
      const act = { InProgress: 'Assign', Resolved: 'Resolve', Closed: 'Close', Rejected: 'Reject' }[nx];
      if (Store.isLive && act) return Store.act('CustomerComplaint/' + act, { form: { Id: r.Id, Comment: note }, tables: ['CustomerComplaint', 'ComplaintHistory'] }).then(x => { if (x.ok) { bust(); UI.toast('Đã cập nhật phản ánh', 'ok'); APP.refresh(); } });
      Store.update('CustomerComplaint', r.Id, Object.assign({ ComplaintStatus: nx }, nx === 'Resolved' ? { ResolvedAt: U.iso(new Date()), Resolution: note } : {})); Store.add('ComplaintHistory', { ComplaintId: r.Id, EventType: 'STATUS_CHANGED', OldStatus: old, NewStatus: nx, Comment: note, EventAt: U.iso(new Date()), ActorId: Store.user.id }); UI.toast('Đã cập nhật phản ánh và lịch sử xử lý', 'ok'); APP.refresh(); }, { input: 'Nội dung xử lý', required: true });
  }
  APP.logComplaint = { compensate: complaintCompensate, next: complaintNext };
})();

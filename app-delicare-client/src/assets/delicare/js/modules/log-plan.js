/* GV-2 / GV-3 (D-213 – mockup docs/frontend-handoff/assets/ke-hoach-giao-van, màn "Kế hoạch giao vận"): lập kế hoạch xe tuần, duyệt, công bố.
 * - #/log-plan: tab Các tuần (DeliveryPlan/GetWeeks) · Tuyến cố định (GetTemplates / SaveTemplate / DeleteTemplate) · Tọa độ gợi ý (GPS các lần giao – GAP-GV-03).
 * - #/log-plan?id=: chi tiết 1 tuần – tab Cả tuần · Theo ngày · Xe & tài xế · Cảnh báo · Nhật ký.
 *   Quản lý giao vận: thêm / sửa chuyến (xe nhà, xe ngoài, vòng), xếp điểm, ▲▼, sắp theo đường đi, chép ngày, san tải, gửi duyệt, rút lại, công bố.
 *   Người duyệt (COO): Duyệt / Trả lại qua cùng engine phê duyệt (ApprovalRequest/Decide).
 * Mọi cảnh báo KHÔNG chặn (D-213 m, p3): công bố được cả khi chưa duyệt / còn cảnh báo – máy chủ chỉ ghi rõ "(chưa được duyệt)".
 * Bản đồ: không vẽ SVG (§4.5) – mở Google Maps theo tọa độ các điểm. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  // Mục menu #/log-plan (Seeds.Menu5) – khai báo màn để engine không gắn màn giữ chỗ.
  if (!FN['log-plan']) FN['log-plan'] = { extra: true, ph: 'LOG', grp: 'Giao vận', fn: 'Kế hoạch giao vận', id: 'log-plan', name: 'Kế hoạch giao vận', types: ['LS', 'DT'], table: null, rel: [], st: 'MAPPED', note: '' };
  const TABLES = ['DeliveryRoute', 'DeliveryOrder', 'DeliveryStop'];
  const n = v => U.num(v || 0);
  const ymd = v => String(v || '').slice(0, 10);
  const dd = v => U.date(ymd(v)).slice(0, 5);
  const hm = v => (v ? String(v).slice(0, 5) : '');
  const DOW = ['Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy', 'Chủ nhật'];
  const dow = v => DOW[(new Date(ymd(v) + 'T00:00:00').getDay() + 6) % 7];
  const ST_COLOR = { DRAFT: '', PENDING: 'orange', RETURNED: 'red', APPROVED: 'blue', PUBLISHED: 'green' };
  const st = { id: '', tab: 'week', day: '', shift: '', list: 'weeks' };
  const opt = (v, l, sel) => `<option value="${esc(v)}"${sel ? ' selected' : ''}>${esc(l)}</option>`;
  const sk = v => v || '';

  function css() {
    if (document.getElementById('gpCss')) return;
    const s = document.createElement('style'); s.id = 'gpCss';
    s.textContent = `
.gp-tabs{display:flex;gap:6px;flex-wrap:wrap;margin:12px 0}.gp-tabs button,.gp-chip{min-height:40px;padding:4px 14px;border:1px solid var(--line);border-radius:10px;background:#fff;font-weight:600}
.gp-tabs button.on,.gp-chip.on{background:#EFF5E5;border-color:#91AF42;color:var(--net-green-t,#4E6B1F)}.gp-tabs i{font-style:normal;font-weight:400;margin-left:4px;background:#FFF4E5;color:#B45309;border-radius:9px;padding:0 6px}
.gp-week{display:grid;grid-template-columns:repeat(7,minmax(0,1fr));gap:8px}
@media(max-width:1199px){.gp-week{grid-template-columns:repeat(2,minmax(0,1fr))}}@media(max-width:600px){.gp-week{grid-template-columns:1fr}}
.gp-day{border:1px solid var(--line);border-radius:12px;background:#fff;padding:10px}.gp-day h4{margin:0 0 6px;font-size:14px}.gp-day h4 small{color:var(--muted);font-weight:400}
.gp-ca{display:block;width:100%;text-align:left;border:1px solid var(--line);border-radius:10px;background:#F6F8F4;padding:8px;margin-top:6px;min-height:44px}
.gp-ca:hover{border-color:#91AF42}.gp-ca b{display:block;font-size:13px}.gp-ca small{color:var(--muted);font-size:12px}.gp-ca.none{background:#fff;border-style:dashed}
.gp-bar{height:6px;border-radius:3px;background:#E8ECE5;overflow:hidden;margin-top:4px}.gp-bar span{display:block;height:100%;background:#91AF42}.gp-bar.over span{background:#D95C4F}
.gp-w{display:inline-block;font-size:11px;border-radius:8px;padding:0 6px;margin-left:4px;background:#FFF4E5;color:#B45309}.gp-w.r{background:#FDECEA;color:#B42318}
.gp-nav{display:flex;gap:8px;align-items:center;flex-wrap:wrap;margin-bottom:10px}.gp-nav .lbl{min-width:130px;text-align:center;font-weight:700}
.gp-acts{display:flex;gap:6px;flex-wrap:wrap;margin:8px 0}
.gp-trip{border:1px solid var(--line);border-left:4px solid #91AF42;border-radius:12px;background:#fff;padding:10px 12px;margin-top:10px}.gp-trip.ext{border-left-color:#F07825}.gp-trip.over{border-left-color:#D95C4F}
.gp-th{display:flex;gap:8px;justify-content:space-between;align-items:flex-start;flex-wrap:wrap}.gp-th b{font-size:14px}
.gp-pt{display:flex;gap:8px;align-items:center;padding:6px 0;border-top:1px solid var(--line);flex-wrap:wrap}.gp-pt .nm{flex:1 1 180px;min-width:0}.gp-pt .no{min-width:22px;text-align:center;font-weight:700;color:var(--muted)}
.gp-pt select{max-width:170px;min-height:36px}.gp-pt .btn{min-height:36px;min-width:36px;padding:2px 8px}
.gp-loose{border:1px dashed #F07825;border-radius:12px;background:#FFFBF5;padding:10px 12px;margin-top:10px}
.gp-tpl{display:grid;grid-template-columns:repeat(auto-fill,minmax(260px,1fr));gap:10px}.gp-tpl .card{padding:12px;margin:0}
.gp-sel{border:1px solid var(--line);border-radius:10px;padding:6px 8px;max-height:260px;overflow:auto}
.gp-days{display:flex;gap:6px;flex-wrap:wrap}.gp-days label{display:flex;gap:4px;align-items:center;border:1px solid var(--line);border-radius:8px;padding:4px 8px;min-height:36px}
@media(max-width:1199px){.gp-wrap .btn{min-height:44px}}
@media(max-width:820px){.gp-tabs{flex-wrap:nowrap;overflow-x:auto;scrollbar-width:none}.gp-tabs button{flex:none}}`;
    document.head.appendChild(s);
  }

  const bar = (a, b) => { const p = b > 0 ? Math.min(100, Math.round(a * 100 / b)) : (a > 0 ? 100 : 0); return `<div class="gp-bar ${b > 0 && a > b ? 'over' : ''}"><span style="width:${p}%"></span></div>`; };
  const warnChips = list => { const r = list.filter(w => w.level === 'r').length, o = list.length - r; return (r ? `<span class="gp-w r">${n(r)} cần xử lý</span>` : '') + (o ? `<span class="gp-w">${n(o)} lưu ý</span>` : ''); };
  const msgOf = r => (r && r.res && (r.res.responseMessage || r.res.ResponseMessage)) || '';
  const mapsUrl = stops => { const pts = stops.filter(s => s.latitude != null && s.longitude != null).map(s => s.latitude + ',' + s.longitude); if (!pts.length) return ''; const dest = pts.pop(); return 'https://www.google.com/maps/dir/?api=1&destination=' + encodeURIComponent(dest) + (pts.length ? '&waypoints=' + encodeURIComponent(pts.join('|')) : ''); };

  // ================================================================ danh sách
  function listScreen(el, f) {
    const canEdit = Store.perm('log-plan').edit === true;
    el.innerHTML = APP.header(f, canEdit ? `<button class="btn primary" id="lpNew">${I('plus')} Lập kế hoạch tuần</button>` : '', { noNote: true, sub: 'Xếp xe, tài xế và điểm giao cho cả tuần theo đăng ký suất – gửi duyệt rồi công bố cho tài xế.' })
      + `<div class="gp-wrap"><div class="gp-tabs" role="tablist"><button type="button" data-lpl="weeks" class="${st.list === 'weeks' ? 'on' : ''}">Các tuần</button><button type="button" data-lpl="tpl" class="${st.list === 'tpl' ? 'on' : ''}">Tuyến cố định</button>${canEdit ? `<button type="button" data-lpl="gps" class="${st.list === 'gps' ? 'on' : ''}">Tọa độ gợi ý</button>` : ''}</div><div id="lpBody"><div class="card panel small muted">Đang tải…</div></div></div>`;
    const re = () => listScreen(el, f);
    el.querySelectorAll('[data-lpl]').forEach(b => b.onclick = () => { st.list = b.dataset.lpl; re(); });
    const body = el.querySelector('#lpBody');
    Store.query('DeliveryPlan/GetWeeks', {}).then(x => {
      const weeks = x.list || (x.ok && x.data) || [];
      const nb = el.querySelector('#lpNew'); if (nb) nb.onclick = () => newPlanDlg(weeks);
      if (!body.isConnected) return;
      if (st.list === 'tpl') return tplTab(body, canEdit);
      if (st.list === 'gps' && canEdit) return gpsTab(body);
      if (!x.ok) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được danh sách tuần')}</div>`; return; }
      body.innerHTML = `<div class="card panel"><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Tuần</th><th>Trạng thái</th><th class="num">Chuyến</th><th class="num">Suất</th><th class="num">Xe nhà / thuê</th><th>Còn việc</th><th></th></tr></thead><tbody>${weeks.map(w => `<tr>
          <td><b>${dd(w.weekStart)} – ${dd(w.weekEnd)}</b><div class="small muted">${n(w.registeredPoints)} điểm · ${n(w.registeredCustomers)} khách · ${n(w.registeredMeals)} suất đăng ký</div></td>
          <td>${w.planId ? UI.tag(w.statusName || '', ST_COLOR[w.status] || '') + (w.hasUnapplied ? ' ' + UI.tag('Có thay đổi chưa áp dụng', 'orange') : '') : '<span class="muted">Chưa lập</span>'}</td>
          <td class="num">${w.planId ? n(w.tripCount) : ''}</td><td class="num">${w.planId ? n(w.meals) : ''}</td><td class="num">${w.planId ? n(w.homeVehicles) + ' / ' + n(w.externalTrips) : ''}</td>
          <td>${w.planId && w.warningCount ? `<span class="gp-w">${n(w.warningCount)} cảnh báo</span>` : ''}</td>
          <td style="text-align:right">${w.planId ? `<button class="btn sm" data-lpo="${esc(w.planId)}">Mở</button>` : (canEdit && !w.isPast ? `<button class="btn sm primary" data-lpc="${esc(ymd(w.weekStart))}">Lập</button>` : '')}</td></tr>`).join('') || '<tr><td colspan="7" class="muted">Chưa có tuần nào.</td></tr>'}</tbody></table></div></div>`;
      body.querySelectorAll('[data-lpo]').forEach(b => b.onclick = () => APP.go('log-plan?id=' + b.dataset.lpo));
      body.querySelectorAll('[data-lpc]').forEach(b => b.onclick = () => newPlanDlg(weeks, b.dataset.lpc));
    });
  }

  function newPlanDlg(weeks, week) {
    const free = weeks.filter(w => !w.planId && !w.isPast);
    if (!free.length) return UI.toast('Các tuần sắp tới đều đã có kế hoạch', 'warn');
    UI.modal({ title: 'Lập kế hoạch giao vận tuần', size: 'sm',
      body: `<div class="field"><label>Tuần</label><select class="select" id="lpW">${free.map(w => opt(ymd(w.weekStart), dd(w.weekStart) + ' – ' + dd(w.weekEnd) + ' · ' + n(w.registeredMeals) + ' suất đăng ký', ymd(w.weekStart) === week)).join('')}</select></div>
        <div class="field mt"><label>Ngày lập</label><div class="gp-days">${DOW.map((d, i) => `<label><input type="checkbox" value="${i}" ${i < 6 ? 'checked' : ''}> ${d}</label>`).join('')}</div></div>
        <div class="field mt"><label>Cách xếp điểm mới (chưa có trong tuyến cố định)</label>
          <label class="row-flex" style="gap:6px;margin-top:4px"><input type="radio" name="lpM" value="TPL" checked> Theo tuyến cố định – điểm mới để tôi tự xếp</label>
          <label class="row-flex" style="gap:6px;margin-top:4px"><input type="radio" name="lpM" value="NEAR"> Xếp điểm mới vào xe gần nhất (cần tọa độ)</label></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="lpOk">Lập kế hoạch</button>',
      onMount: (m, close) => m.querySelector('#lpOk').onclick = () => {
        const days = [...m.querySelectorAll('.gp-days input:checked')].map(c => +c.value);
        if (!days.length) return UI.toast('Chọn ít nhất 1 ngày', 'err');
        Store.act('DeliveryPlan/Create', { json: { weekStart: m.querySelector('#lpW').value + 'T00:00:00', listDay: days, mode: (m.querySelector('[name=lpM]:checked') || {}).value || 'TPL' }, tables: TABLES }).then(r => {
          if (!r.ok) return; close(); UI.toast(msgOf(r) || 'Đã lập kế hoạch', 'ok'); st.tab = 'week'; st.day = ''; APP.go('log-plan?id=' + ((r.data && r.data.id) || ''));
        });
      } });
  }

  // ---------------------------------------------------------------- tuyến cố định
  function tplTab(body, canEdit) {
    Promise.all([Store.query('DeliveryPlan/GetTemplates', {}), ...['Vehicle', 'Employee', 'Position', 'Shift', 'CustomerDeliveryLocation'].map(t => Store.ensure(t))]).then(([x]) => {
      if (!body.isConnected) return;
      const list = x.list || (x.ok && x.data) || [];
      const re = () => tplTab(body, canEdit);
      body.innerHTML = `<div class="small muted mb">Tuyến cố định = nhóm điểm giao thường đi cùng một xe theo ca. Khi lập kế hoạch tuần, mỗi tuyến thành 1 chuyến; điểm có suất mà không thuộc tuyến nào hiện ở "Chưa có xe".</div>`
        + (canEdit ? `<div class="gp-acts"><button class="btn primary" id="lpTa">${I('plus')} Thêm tuyến</button></div>` : '')
        + `<div class="gp-tpl">${list.map(t => `<div class="card"><div class="gp-th"><div><b>${esc(t.name || '')}</b><div class="small muted">${esc(t.shiftName || 'Mọi ca')} · ${esc(t.vehicleName || 'Chưa chọn xe')}${t.driverName ? ' · ' + esc(t.driverName) : ''}</div></div>${t.status && t.status !== 'Active' ? UI.tag('Ngừng hoạt động', '') : ''}</div>
            <ol class="small" style="margin:8px 0 0 18px;padding:0">${(t.listStop || []).map(s => `<li>${esc(s.customerName || '')}${s.locationName ? ' – ' + esc(s.locationName) : ''}</li>`).join('') || '<li class="muted">Chưa có điểm</li>'}</ol>
            ${canEdit ? `<div class="gp-acts"><button class="btn sm" data-lpte="${esc(t.id)}">Sửa</button><button class="btn sm danger" data-lptd="${esc(t.id)}">Xóa</button></div>` : ''}</div>`).join('') || '<div class="card panel empty">Chưa có tuyến cố định nào.</div>'}</div>`;
      const ta = body.querySelector('#lpTa'); if (ta) ta.onclick = () => tplDlg(null, re);
      body.querySelectorAll('[data-lpte]').forEach(b => b.onclick = () => tplDlg(list.find(t => t.id === b.dataset.lpte), re));
      body.querySelectorAll('[data-lptd]').forEach(b => b.onclick = () => UI.confirm('Xóa tuyến cố định này? Kế hoạch đã lập không bị ảnh hưởng.', () => Store.act('DeliveryPlan/DeleteTemplate', { form: { id: b.dataset.lptd } }).then(r => { if (r.ok) { UI.toast('Đã xóa tuyến', 'ok'); re(); } }), { danger: true, ok: 'Xóa' }));
    });
  }

  function tplDlg(t, done) {
    const pick = APP.logPick || { vehicles: () => [], vehLabel: v => v.LicensePlate || '', drivers: () => [] };
    const locs = Store.rows('CustomerDeliveryLocation').filter(l => !l.Status || l.Status === 'Active');
    const locName = id => { const l = locs.find(z => z.Id === id); return l ? Store.label('Customer', l.CustomerId) + ' – ' + (l.LocationName || l.Name || '') : ''; };
    let ids = ((t && t.listStop) || []).map(s => s.locationId);
    UI.modal({ title: t ? 'Sửa tuyến cố định' : 'Thêm tuyến cố định',
      body: `<div class="form-grid"><div class="field full"><label>Tên tuyến <span class="req">*</span></label><input class="input" id="lpTn" maxlength="200" value="${esc((t && t.name) || '')}"></div>
        <div class="field"><label>Ca</label><select class="select" id="lpTs">${opt('', 'Mọi ca')}${Store.rows('Shift').map(s => opt(s.Id, s.Name || s.ShiftName || '', t && t.shiftId === s.Id)).join('')}</select></div>
        <div class="field"><label>Xe mặc định</label><select class="select" id="lpTv">${opt('', '— Chưa chọn xe —')}${pick.vehicles().map(v => opt(v.Id, pick.vehLabel(v), t && t.defaultVehicleId === v.Id)).join('')}</select></div>
        <div class="field"><label>Tài xế mặc định</label><select class="select" id="lpTd">${opt('', '— Chưa chọn tài xế —')}${pick.drivers().map(e => opt(e.Id, Store.label('Employee', e), t && t.defaultDriverEmployeeId === e.Id)).join('')}</select></div>
        <div class="field"><label>Trạng thái</label><select class="select" id="lpTst">${opt('Active', 'Đang hoạt động', !t || t.status !== 'Inactive')}${opt('Inactive', 'Ngừng hoạt động', t && t.status === 'Inactive')}</select></div>
        <div class="field full"><label>Điểm giao theo thứ tự đi</label><div class="row-flex" style="gap:6px"><select class="select" id="lpTa2" style="flex:1">${opt('', '— Thêm điểm giao —')}${locs.map(l => opt(l.Id, locName(l.Id))).join('')}</select></div><div class="gp-sel mt" id="lpTl"></div></div></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="lpTok">Lưu tuyến</button>',
      onMount: (m, close) => {
        const draw = () => { m.querySelector('#lpTl').innerHTML = ids.map((id, i) => `<div class="gp-pt"><span class="no">${i + 1}</span><span class="nm">${esc(locName(id) || 'Điểm giao')}</span><button class="btn sm" data-up="${i}" aria-label="Lên">▲</button><button class="btn sm" data-dn="${i}" aria-label="Xuống">▼</button><button class="btn sm" data-rm="${i}" aria-label="Bỏ">✕</button></div>`).join('') || '<div class="small muted">Chưa có điểm.</div>';
          m.querySelectorAll('[data-up]').forEach(b => b.onclick = () => { const i = +b.dataset.up; if (i > 0) { [ids[i - 1], ids[i]] = [ids[i], ids[i - 1]]; draw(); } });
          m.querySelectorAll('[data-dn]').forEach(b => b.onclick = () => { const i = +b.dataset.dn; if (i < ids.length - 1) { [ids[i + 1], ids[i]] = [ids[i], ids[i + 1]]; draw(); } });
          m.querySelectorAll('[data-rm]').forEach(b => b.onclick = () => { ids.splice(+b.dataset.rm, 1); draw(); }); };
        draw();
        m.querySelector('#lpTa2').onchange = e => { const v = e.target.value; if (v && !ids.includes(v)) { ids.push(v); draw(); } e.target.value = ''; };
        m.querySelector('#lpTok').onclick = () => {
          const name = m.querySelector('#lpTn').value.trim(); if (!name) return UI.toast('Nhập tên tuyến', 'err');
          Store.act('DeliveryPlan/SaveTemplate', { json: { id: (t && t.id) || null, name, shiftId: m.querySelector('#lpTs').value || null, defaultVehicleId: m.querySelector('#lpTv').value || null, defaultDriverEmployeeId: m.querySelector('#lpTd').value || null, listLocationId: ids, status: m.querySelector('#lpTst').value } }).then(r => { if (r.ok) { close(); UI.toast('Đã lưu tuyến', 'ok'); done(); } });
        };
      } });
  }

  // ---------------------------------------------------------------- tọa độ gợi ý (GAP-GV-03)
  function gpsTab(body) {
    Store.query('CustomerDeliveryLocation/GetGpsSuggestions', {}).then(x => {
      if (!body.isConnected) return;
      const list = x.list || (x.ok && x.data) || [];
      body.innerHTML = `<div class="small muted mb">Vị trí trung bình từ GPS các lần tài xế giao tại điểm. Chọn các điểm muốn dùng rồi bấm "Dùng tọa độ đã chọn" – tọa độ giúp gợi ý xe gần nhất và sắp đường đi.</div>`
        + (list.length ? `<div class="card panel"><div class="table-wrap"><table class="table dc-table"><thead><tr><th><input type="checkbox" id="lpGa" aria-label="Chọn tất cả"></th><th>Điểm giao</th><th class="num">Số lần ghi</th><th>Đang lưu</th><th>Gợi ý</th><th class="num">Lệch</th></tr></thead><tbody>${list.map(g => `<tr><td><input type="checkbox" data-lpg="${esc(g.locationId)}" ${g.currentLatitude == null ? 'checked' : ''} aria-label="Chọn"></td><td><b>${esc(g.customerName || '')}</b><div class="small muted">${esc(g.locationName || '')}${g.address ? ' · ' + esc(g.address) : ''}</div></td><td class="num">${n(g.count)}</td><td class="small">${g.currentLatitude != null ? esc(g.currentLatitude + ', ' + g.currentLongitude) : '<span class="muted">Chưa có</span>'}</td><td class="small"><a target="_blank" rel="noopener" href="https://www.google.com/maps?q=${encodeURIComponent(g.latitude + ',' + g.longitude)}">${esc(g.latitude + ', ' + g.longitude)}</a></td><td class="num">${g.distanceMeters != null ? n(g.distanceMeters) + ' m' : ''}</td></tr>`).join('')}</tbody></table></div><div class="gp-acts"><button class="btn primary" id="lpGo">Dùng tọa độ đã chọn</button></div></div>`
          : '<div class="card panel empty">Chưa có gợi ý tọa độ nào (cần các lần giao có ghi GPS).</div>');
      const all = body.querySelector('#lpGa'); if (all) all.onchange = () => body.querySelectorAll('[data-lpg]').forEach(c => c.checked = all.checked);
      const go = body.querySelector('#lpGo'); if (go) go.onclick = () => { const ids = [...body.querySelectorAll('[data-lpg]:checked')].map(c => c.dataset.lpg); if (!ids.length) return UI.toast('Chọn ít nhất 1 điểm', 'err');
        Store.act('CustomerDeliveryLocation/ApplyGpsSuggestions', { json: ids, tables: ['CustomerDeliveryLocation'] }).then(r => { if (r.ok) { UI.toast(msgOf(r) || 'Đã cập nhật tọa độ', 'ok'); gpsTab(body); } }); };
    });
  }

  // ================================================================ chi tiết tuần
  function detailScreen(el, f, id) {
    if (st.id !== id) { st.id = id; st.tab = 'week'; st.day = ''; st.shift = ''; }
    el.innerHTML = APP.header(f, '', { noNote: true, noSub: true }) + '<div class="gp-wrap" id="lpD"><div class="card panel small muted">Đang tải…</div></div>';
    Promise.all([Store.query('DeliveryPlan/GetDetail', { id }), ...['Vehicle', 'Employee', 'Position'].map(t => Store.ensure(t))]).then(([x]) => {
      if (!el.isConnected) return;
      if (!x.ok || !x.data) { el.querySelector('#lpD').innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tìm thấy kế hoạch')}</div>`; return; }
      draw(el, f, x.data);
    });
  }

  function draw(el, f, d) {
    const re = () => detailScreen(el, f, d.id);
    const put = r => { if (r && r.ok) { const m = msgOf(r); if (m) UI.toast(m, 'ok'); if (r.data && r.data.id) draw(el, f, r.data); else re(); } };
    const S = d.status, can = d.canEdit, appr = d.canApprove && S === 'PENDING' && d.approvalId;
    const btn = [];
    if (appr) { btn.push(`<button class="btn primary" data-lpa="ok">${I('check')} Duyệt</button>`); btn.push('<button class="btn" data-lpa="rj">Trả lại</button>'); }
    if (can) {
      if (S === 'DRAFT' || S === 'RETURNED') btn.push(`<button class="btn primary" data-lpa="sub">Gửi duyệt…</button>`);
      if (S === 'APPROVED') btn.push(`<button class="btn primary" data-lpa="pub">Công bố…</button>`);
      if (S === 'PUBLISHED' && d.hasUnapplied) { btn.push('<button class="btn primary" data-lpa="sub">Gửi duyệt lại…</button>'); btn.push('<button class="btn" data-lpa="pub">Áp dụng luôn</button>'); }
    }
    if (Store.perm('log-plan').edit === true && S === 'PENDING') btn.push('<button class="btn" data-lpa="rec">Rút lại</button>');
    if (can && (S === 'DRAFT' || S === 'RETURNED')) btn.push('<button class="btn" data-lpa="pub">Công bố ngay (chưa duyệt)</button>');
    btn.push(`<button class="btn" data-go="log-plan">‹ Các tuần</button>`);
    const title = `Kế hoạch tuần ${dd(d.weekStart)} – ${dd(d.weekEnd)}`;
    const days = d.listDay || [];
    if (!st.day || !days.some(x => ymd(x.date) === st.day)) st.day = ymd((days.find(x => ymd(x.date) >= U.day(new Date())) || days[0] || {}).date);
    const keepKey = 'dc.lpKeep.' + d.id, sig = (d.listDiff || []).map(z => z.stopId + ':' + z.currentMeals).join(','), kept = localStorage.getItem(keepKey) === sig;
    const notes = [
      S === 'RETURNED' && d.returnReason ? `<div class="notice warn mb">${I('alert')}<div><b>Bị trả lại:</b> ${esc(d.returnReason)}</div></div>` : '',
      S === 'PENDING' ? `<div class="notice info mb">${I('clock')}<div>Đang chờ duyệt – muốn sửa thì bấm "Rút lại".</div></div>` : '',
      S === 'APPROVED' ? `<div class="notice info mb">${I('check')}<div>Đã duyệt – bấm "Công bố…" để tài xế thấy lịch và hệ thống tạo chuyến cho các ngày đã chốt đơn.</div></div>` : '',
      S === 'PUBLISHED' && d.hasUnapplied ? `<div class="notice warn mb">${I('alert')}<div>Kế hoạch đã công bố và vừa được sửa – thay đổi chưa áp dụng cho tài xế. "Gửi duyệt lại" hoặc "Áp dụng luôn".</div></div>` : '',
      (d.listDiff || []).length && !kept ? `<div class="notice warn mb">${I('alert')}<div style="flex:1"><b>${n(d.listDiff.length)} điểm có đơn đổi số so với kế hoạch</b><div class="small">${d.listDiff.slice(0, 6).map(z => `${esc(dow(z.date))} ${esc(z.shiftName || '')} · ${esc(z.locationName || '')}: ${n(z.plannedMeals)} → <b>${n(z.currentMeals)}</b>`).join('<br>')}${d.listDiff.length > 6 ? '<br>…' : ''}</div>${can ? `<div class="gp-acts"><button class="btn sm primary" data-lpa="sync">Cập nhật theo đơn</button><button class="btn sm" data-lpa="keep">Giữ số kế hoạch</button></div>` : ''}</div></div>` : '',
      d.pointsNoCoordinate ? `<div class="notice mb">${I('info')}<div>${n(d.pointsNoCoordinate)} điểm giao chưa có tọa độ – gợi ý xe gần nhất / sắp đường đi bỏ qua các điểm này. Xem tab "Tọa độ gợi ý" ở danh sách tuần.</div></div>` : ''].join('');
    const wr = d.listWarning || [];
    const kp = UI.kpis([UI.kpi('Chuyến', n(d.tripCount), '', 'truck', 'green'), UI.kpi('Suất', n(d.meals), '', 'box', 'blue'), UI.kpi('Chuyến xe thuê', n(d.externalTrips), '', 'truck', 'orange'), UI.kpi('Cảnh báo', n(wr.length), wr.length ? 'Không chặn – nên xử lý' : '', 'alert', wr.length ? 'red' : 'green')], 'compact');
    const TABS = [['week', 'Cả tuần'], ['day', 'Theo ngày'], ['car', 'Xe & tài xế'], ['warn', 'Cảnh báo' + (wr.length ? ` <i>${n(wr.length)}</i>` : '')], ['log', 'Nhật ký']];
    el.innerHTML = APP.header(f, btn.join(''), { noNote: true, title, sub: `${UI.tag(d.statusName || '', ST_COLOR[S] || '')}${d.hasUnapplied ? ' ' + UI.tag('Có thay đổi chưa áp dụng', 'orange') : ''} ${warnChips(wr)}` })
      + `<div class="gp-wrap">${notes}${kp}<div class="gp-tabs" role="tablist">${TABS.map(([k, l]) => `<button type="button" data-lpt="${k}" class="${st.tab === k ? 'on' : ''}">${l}</button>`).join('')}</div><div id="lpTab"></div></div>`;
    el.querySelectorAll('[data-lpt]').forEach(b => b.onclick = () => { st.tab = b.dataset.lpt; draw(el, f, d); });
    el.querySelectorAll('[data-go]').forEach(b => b.onclick = () => APP.go(b.dataset.go));

    el.querySelectorAll('[data-lpa]').forEach(b => b.onclick = () => {
      const k = b.dataset.lpa;
      if (k === 'keep') { localStorage.setItem(keepKey, sig); draw(el, f, d); return; }
      if (k === 'sync') return Store.act('DeliveryPlan/SyncOrders', { form: { Id: d.id }, tables: TABLES }).then(put);
      if (k === 'rec') return UI.confirm('Rút kế hoạch về để sửa? Yêu cầu duyệt đang chờ sẽ bị hủy.', () => Store.act('DeliveryPlan/Recall', { form: { Id: d.id }, tables: TABLES }).then(put), { ok: 'Rút lại' });
      if (k === 'sub') return UI.confirm(`Gửi kế hoạch tuần ${dd(d.weekStart)} – ${dd(d.weekEnd)} cho người duyệt?${wr.length ? `<br><span class="small muted">Còn ${n(wr.length)} cảnh báo – vẫn gửi được, người duyệt sẽ thấy.</span>` : ''}`, v => Store.act('DeliveryPlan/Submit', { form: { Id: d.id, Note: v || '' }, tables: TABLES }).then(put), { ok: 'Gửi duyệt', input: 'Ghi chú cho người duyệt (không bắt buộc)', size: 'sm' });
      if (k === 'pub') return UI.confirm(`${S === 'APPROVED' ? '' : '<b>Kế hoạch chưa được duyệt.</b> '}Công bố cho tài xế và tạo chuyến cho các ngày đã chốt đơn?${S === 'PENDING' ? ' Yêu cầu duyệt đang chờ sẽ được hủy.' : ''}`, () => Store.act('DeliveryPlan/Publish', { form: { Id: d.id }, tables: TABLES }).then(put), { ok: 'Công bố' });
      if (k === 'ok') return Store.act('ApprovalRequest/Decide', { form: { Id: d.approvalId, Approve: true, Note: '' }, tables: ['ApprovalRequest'] }).then(r => { if (r.ok) { UI.toast('Đã duyệt kế hoạch', 'ok'); re(); } });
      if (k === 'rj') return UI.confirm('Trả lại kế hoạch cho Quản lý giao vận sửa?', v => Store.act('ApprovalRequest/Decide', { form: { Id: d.approvalId, Approve: false, Note: v }, tables: ['ApprovalRequest'] }).then(r => { if (r.ok) { UI.toast('Đã trả lại', 'ok'); re(); } }), { ok: 'Trả lại', input: 'Lý do trả lại', required: true, danger: true });
    });

    const box = el.querySelector('#lpTab');
    const goCell = (date, shift) => { st.tab = 'day'; st.day = ymd(date); st.shift = sk(shift); draw(el, f, d); };
    if (st.tab === 'week') return weekTab(box, d, goCell);
    if (st.tab === 'day') return dayTab(box, d, put, () => draw(el, f, d));
    if (st.tab === 'car') return carTab(box, d);
    if (st.tab === 'warn') { box.innerHTML = wr.length ? `<div class="card panel"><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Ngày</th><th>Ca</th><th>Mức</th><th>Nội dung</th><th></th></tr></thead><tbody>${wr.map((w, i) => `<tr><td>${esc(dow(w.date))} ${dd(w.date)}</td><td>${esc(w.shiftName || '')}</td><td>${UI.tag(w.level === 'r' ? 'Cần xử lý' : 'Lưu ý', w.level === 'r' ? 'red' : 'orange')}</td><td>${esc(w.text || '')}</td><td style="text-align:right"><button class="btn sm" data-lpw="${i}">Mở ca này</button></td></tr>`).join('')}</tbody></table></div></div>` : '<div class="card panel empty">Không có cảnh báo.</div>';
      box.querySelectorAll('[data-lpw]').forEach(b => b.onclick = () => { const w = wr[+b.dataset.lpw]; goCell(w.date, w.shiftId); }); return; }
    box.innerHTML = `<div class="card panel">${(d.listLog || []).map(l => `<div class="gp-pt"><span class="small muted" style="min-width:110px">${esc(U.date(ymd(l.at)))} ${esc(String(l.at || '').slice(11, 16))}</span><span class="nm"><b>${esc(l.who || '')}</b> ${esc(l.text || '')}</span></div>`).join('') || '<div class="muted">Chưa có nhật ký.</div>'}</div>`;
  }

  function weekTab(box, d, goCell) {
    box.innerHTML = `<div class="gp-week">${(d.listDay || []).map(day => `<div class="gp-day"><h4>${esc(dow(day.date))} <small>${dd(day.date)}</small></h4>${(day.listCell || []).map(c => `<button type="button" class="gp-ca ${c.planned ? '' : 'none'}" data-lpd="${esc(ymd(c.date))}" data-lps="${esc(sk(c.shiftId))}"><b>${esc(c.shiftName || 'Cả ngày')}${warnChips(c.listWarning || [])}</b><small>${c.planned ? `${n((c.listTrip || []).length)} chuyến · ${n(c.meals)}/${n(c.needMeals)} suất` : `Chưa có kế hoạch xe · ${n(c.needMeals)} suất`}${(c.listLoose || []).length ? ` · ${n(c.listLoose.length)} điểm chưa có xe` : ''}</small>${c.planned ? bar(c.meals, c.capacity) : ''}</button>`).join('') || '<div class="small muted">Không có suất</div>'}</div>`).join('')}</div>`;
    box.querySelectorAll('[data-lpd]').forEach(b => b.onclick = () => goCell(b.dataset.lpd, b.dataset.lps));
  }

  function carTab(box, d) {
    const trips = []; (d.listDay || []).forEach(day => (day.listCell || []).forEach(c => (c.listTrip || []).forEach(t => trips.push({ t, c, date: ymd(day.date) }))));
    const dates = (d.listDay || []).map(x => ymd(x.date));
    box.innerHTML = `<div class="card panel"><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Xe</th>${dates.map(x => `<th>${esc(dow(x))}<div class="small muted">${dd(x)}</div></th>`).join('')}</tr></thead><tbody>${(d.listVehicle || []).map(v => `<tr><td><b>${esc(v.name || '')}</b>${v.external ? ' ' + UI.tag('Xe thuê', 'orange') : ''}<div class="small muted">${v.capacity ? n(v.capacity) + ' suất' : ''}${v.defaultDriverName ? ' · ' + esc(v.defaultDriverName) : ''}</div>${v.off ? `<div class="small" style="color:#B42318">${esc(v.off)}</div>` : ''}</td>${dates.map(x => `<td class="small">${trips.filter(z => z.date === x && z.t.vehicleId === v.id).map(z => `<div><b>${esc(z.c.shiftName || '')}</b>${z.t.loopNo > 1 ? ' · vòng ' + z.t.loopNo : ''}<br>${esc(z.t.driverName || 'Chưa có tài xế')} · ${n(z.t.meals)} suất</div>`).join('<hr style="margin:4px 0">') || '<span class="muted">—</span>'}</td>`).join('')}</tr>`).join('') || `<tr><td colspan="${dates.length + 1}" class="muted">Chưa có xe.</td></tr>`}</tbody></table></div></div>`;
  }

  // ---------------------------------------------------------------- theo ngày
  function dayTab(box, d, put, redraw) {
    const day = (d.listDay || []).find(x => ymd(x.date) === st.day) || (d.listDay || [])[0];
    if (!day) { box.innerHTML = '<div class="card panel empty">Tuần này không có ngày nào có suất.</div>'; return; }
    const cells = day.listCell || [];
    if (!cells.some(c => sk(c.shiftId) === st.shift)) st.shift = sk((cells[0] || {}).shiftId);
    const c = cells.find(z => sk(z.shiftId) === st.shift);
    const di = (d.listDay || []).indexOf(day), can = d.canEdit;
    const nav = `<div class="gp-nav"><button class="btn sm" data-lpn="-1" ${di <= 0 ? 'disabled' : ''} aria-label="Ngày trước">‹</button><span class="lbl">${esc(dow(day.date))} ${dd(day.date)}</span><button class="btn sm" data-lpn="1" ${di >= d.listDay.length - 1 ? 'disabled' : ''} aria-label="Ngày sau">›</button>${cells.map(z => `<button type="button" class="gp-chip ${sk(z.shiftId) === st.shift ? 'on' : ''}" data-lpsh="${esc(sk(z.shiftId))}">${esc(z.shiftName || 'Cả ngày')}</button>`).join('')}</div>`;
    if (!c) { box.innerHTML = nav + '<div class="card panel empty">Ngày này không có suất.</div>'; wireNav(); return; }
    const trips = c.listTrip || [], loose = c.listLoose || [];
    const base = { PlanId: d.id, Date: ymd(c.date) + 'T00:00:00', ShiftId: c.shiftId || '' };
    const tripOpts = (cur, label) => opt('', label) + trips.filter(t => t.id !== cur).map(t => opt(t.id, (t.vehicleName || 'Xe') + (t.loopNo > 1 ? ' · vòng ' + t.loopNo : ''))).join('');
    const head = `<div class="card panel"><div class="gp-th"><div><b>${esc(c.shiftName || 'Cả ngày')} – ${n(c.needMeals)} suất cần giao</b><div class="small muted">Đã xếp ${n(c.meals)} suất · sức chở ${c.capacity ? n(c.capacity) + ' suất' : 'chưa rõ'}</div>${bar(c.meals, c.capacity)}</div><div>${warnChips(c.listWarning || [])}</div></div>
      ${(c.listWarning || []).length ? `<ul class="small" style="margin:8px 0 0 18px;padding:0">${c.listWarning.map(w => `<li>${esc(w.text || '')}</li>`).join('')}</ul>` : ''}
      ${can ? `<div class="gp-acts">${c.planned ? '' : `<button class="btn primary" data-lpx="tpl">Lập ca này theo tuyến cố định</button><button class="btn" data-lpx="near">Xếp xe gần nhất</button>`}<button class="btn ${c.planned ? 'primary' : ''}" data-lpx="add">${I('plus')} Thêm chuyến</button>${trips.length ? '<button class="btn" data-lpx="copy">Chép sang ngày khác…</button><button class="btn" data-lpx="bal">San tải tự động…</button>' : ''}</div>` : ''}</div>`;
    const looseHtml = loose.length ? `<div class="gp-loose"><b>${n(loose.length)} điểm có suất nhưng chưa có xe</b>${loose.map(p => `<div class="gp-pt"><span class="nm"><b>${esc(p.customerName || '')}</b> – ${esc(p.locationName || '')}<div class="small muted">${n(p.meals)} suất${p.hasCoordinate ? '' : ' · chưa có tọa độ'}${p.suggestVehicle ? ` · gần nhất: ${esc(p.suggestVehicle)}${p.suggestKm != null ? ' (' + U.num(p.suggestKm) + ' km)' : ''}` : ''}</div></span>${can ? `${p.suggestTripId ? `<button class="btn sm primary" data-lpm="${esc(p.locationId)}" data-to="${esc(p.suggestTripId)}">Xếp vào ${esc(p.suggestVehicle || 'xe gợi ý')}</button>` : ''}<select class="select" data-lpms="${esc(p.locationId)}" aria-label="Chọn xe">${tripOpts('', 'Chọn xe…')}</select>${p.hasCoordinate ? `<button class="btn sm" data-lpall="${esc(p.locationId)}">Gần nhất cả tuần</button>` : ''}` : ''}</div>`).join('')}</div>` : '';
    const tripHtml = trips.map(t => { const over = t.capacity && t.meals > t.capacity, url = mapsUrl(t.listStop || []);
      return `<div class="gp-trip ${t.external ? 'ext' : ''} ${over ? 'over' : ''}"><div class="gp-th"><div><b>${esc(t.vehicleName || 'Chưa chọn xe')}</b>${t.external ? ' ' + UI.tag('Xe thuê', 'orange') : ''}${t.loopNo > 1 ? ' ' + UI.tag('Vòng ' + t.loopNo, 'blue') : ''}${t.routeNo ? ' ' + UI.tag('Chuyến ' + t.routeNo, 'green') : ''}
          <div class="small muted">${esc(t.driverName || 'Chưa có tài xế')}${t.departTime ? ' · xuất bến ' + esc(hm(t.departTime)) : ''}${t.templateName ? ' · tuyến ' + esc(t.templateName) : ''}${t.km != null ? ' · ~' + U.num(t.km) + ' km' : ''}</div></div>
        <div class="small" style="min-width:140px;text-align:right"><b>${n(t.meals)}</b>${t.capacity ? ' / ' + n(t.capacity) : ''} suất${bar(t.meals, t.capacity || 0)}</div></div>
        ${(t.listStop || []).map((s, i) => `<div class="gp-pt"><span class="no">${i + 1}</span><span class="nm">${esc(s.customerName || '')} – ${esc(s.locationName || '')}<div class="small muted">${n(s.plannedMeals)} suất${s.currentMeals !== s.plannedMeals ? ` · <span style="color:#B45309">đơn hiện ${n(s.currentMeals)}</span>` : ''}</div></span>${can ? `<button class="btn sm" data-lpu="${esc(t.id)}" data-i="${i}" aria-label="Lên" ${i ? '' : 'disabled'}>▲</button><button class="btn sm" data-lpdn="${esc(t.id)}" data-i="${i}" aria-label="Xuống" ${i < t.listStop.length - 1 ? '' : 'disabled'}>▼</button><select class="select" data-lpms="${esc(s.locationId)}" aria-label="Chuyển xe">${tripOpts(t.id, 'Chuyển xe…')}${opt('-', 'Bỏ khỏi xe')}</select>` : ''}</div>`).join('') || '<div class="small muted mt">Chưa có điểm.</div>'}
        <div class="gp-acts">${can ? `<button class="btn sm" data-lpe="${esc(t.id)}">Xe / tài xế…</button>${(t.listStop || []).length > 1 ? `<button class="btn sm" data-lpord="${esc(t.id)}">Sắp theo đường đi</button>` : ''}<button class="btn sm" data-lploop="${esc(t.id)}">Chạy thêm vòng</button><button class="btn sm danger" data-lpdel="${esc(t.id)}">Xóa chuyến</button>` : ''}${url ? `<a class="btn sm" target="_blank" rel="noopener" href="${url}">Xem trên bản đồ</a>` : ''}</div></div>`; }).join('');
    box.innerHTML = nav + head + looseHtml + (tripHtml || (c.planned ? '' : '<div class="card panel empty mt">Ca này chưa có kế hoạch xe.</div>'));
    wireNav();
    const move = (loc, to) => Store.act('DeliveryPlan/MoveStop', { form: Object.assign({}, base, { LocationId: loc, ToTripId: to || '', AllWeek: false }), tables: TABLES }).then(put);
    box.querySelectorAll('[data-lpm]').forEach(b => b.onclick = () => move(b.dataset.lpm, b.dataset.to));
    box.querySelectorAll('[data-lpms]').forEach(s => s.onchange = () => { if (s.value) move(s.dataset.lpms, s.value === '-' ? '' : s.value); });
    box.querySelectorAll('[data-lpall]').forEach(b => b.onclick = () => Store.act('DeliveryPlan/MoveStop', { form: Object.assign({}, base, { LocationId: b.dataset.lpall, ToTripId: '', AllWeek: true }), tables: TABLES }).then(put));
    const order = (tid, i, dir) => { const t = trips.find(z => z.id === tid); const ids = t.listStop.map(s => s.locationId); const j = i + dir; [ids[i], ids[j]] = [ids[j], ids[i]]; Store.act('DeliveryPlan/OrderStops', { json: { tripId: tid, listLocationId: ids, auto: false }, tables: TABLES }).then(put); };
    box.querySelectorAll('[data-lpu]').forEach(b => b.onclick = () => order(b.dataset.lpu, +b.dataset.i, -1));
    box.querySelectorAll('[data-lpdn]').forEach(b => b.onclick = () => order(b.dataset.lpdn, +b.dataset.i, 1));
    box.querySelectorAll('[data-lpord]').forEach(b => b.onclick = () => Store.act('DeliveryPlan/OrderStops', { json: { tripId: b.dataset.lpord, listLocationId: [], auto: true }, tables: TABLES }).then(put));
    box.querySelectorAll('[data-lpe]').forEach(b => b.onclick = () => tripDlg(d, c, trips.find(t => t.id === b.dataset.lpe), put));
    box.querySelectorAll('[data-lploop]').forEach(b => b.onclick = () => { const t = trips.find(z => z.id === b.dataset.lploop); const loop = Math.max(...trips.filter(z => z.vehicleId === t.vehicleId).map(z => z.loopNo || 1)) + 1;
      Store.act('DeliveryPlan/SaveTrip', { form: Object.assign({}, base, { VehicleId: t.vehicleId || '', DriverEmployeeId: t.driverEmployeeId || '', LoopNo: loop }), tables: TABLES }).then(put); });
    box.querySelectorAll('[data-lpdel]').forEach(b => b.onclick = () => UI.confirm('Xóa chuyến này? Các điểm của chuyến chuyển về "chưa có xe".', () => Store.act('DeliveryPlan/DeleteTrip', { form: { id: b.dataset.lpdel }, tables: TABLES }).then(put), { danger: true, ok: 'Xóa chuyến' }));
    box.querySelectorAll('[data-lpx]').forEach(b => b.onclick = () => {
      const k = b.dataset.lpx;
      if (k === 'tpl' || k === 'near') return Store.act('DeliveryPlan/RebuildCell', { form: Object.assign({}, base, { Apply: k === 'near' }), tables: TABLES }).then(put);
      if (k === 'add') return tripDlg(d, c, null, put);
      if (k === 'copy') return copyDlg(d, c, put);
      if (k === 'bal') return balDlg(d, c, base, put);
    });
    function wireNav() {
      box.querySelectorAll('[data-lpn]').forEach(b => b.onclick = () => { const x = d.listDay[di + +b.dataset.lpn]; if (x) { st.day = ymd(x.date); redraw(); } });
      box.querySelectorAll('[data-lpsh]').forEach(b => b.onclick = () => { st.shift = b.dataset.lpsh; redraw(); });
    }
  }

  function tripDlg(d, c, t, put) {
    const pick = APP.logPick || { drivers: () => [] };
    const home = (d.listVehicle || []).filter(v => !v.external), drv = pick.drivers();
    UI.modal({ title: t ? 'Xe / tài xế của chuyến' : 'Thêm chuyến', sub: `${esc(dow(c.date))} ${dd(c.date)} · ${esc(c.shiftName || 'Cả ngày')}`, size: 'sm',
      body: `<div class="field"><label>Xe</label><select class="select" id="lpV">${opt('', '— Chưa chọn xe —')}${home.map(v => opt(v.id, v.name + (v.capacity ? ' · ' + n(v.capacity) + ' suất' : '') + (v.off ? ' · ' + v.off : ''), t && t.vehicleId === v.id)).join('')}${(d.listVehicle || []).filter(v => v.external).map(v => opt(v.id, v.name + ' · xe thuê', t && t.vehicleId === v.id)).join('')}${opt('EXT', 'Xe thuê ngoài mới…')}</select></div>
        <div id="lpExt" hidden><div class="field mt"><label>Tên xe / nhà xe thuê <span class="req">*</span></label><input class="input" id="lpEn" maxlength="200"></div><div class="field mt"><label>Chở được (suất) <span class="req">*</span></label><input class="input" id="lpEc" type="number" min="1" step="1"></div></div>
        <div class="field mt"><label>Tài xế</label><select class="select" id="lpDr">${opt('', '— Chưa chọn tài xế —')}${t && t.driverEmployeeId && !drv.some(e => e.Id === t.driverEmployeeId) ? opt(t.driverEmployeeId, t.driverName || '', true) : ''}${drv.map(e => opt(e.Id, Store.label('Employee', e), t && t.driverEmployeeId === e.Id)).join('')}${opt('EXT', 'Tài xế của xe thuê…')}</select></div>
        <div class="field mt" id="lpDx" hidden><label>Tên tài xế xe thuê</label><input class="input" id="lpDn" maxlength="200"></div>
        <div class="form-grid mt"><div class="field"><label>Giờ xuất bến</label><input class="input" id="lpT" type="time" value="${esc(hm(t && t.departTime))}"></div><div class="field"><label>Vòng</label><input class="input" id="lpL" type="number" min="1" step="1" value="${(t && t.loopNo) || 1}"></div></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="lpOk">Lưu</button>',
      onMount: (m, close) => {
        const v = m.querySelector('#lpV'), dr = m.querySelector('#lpDr');
        v.onchange = () => { m.querySelector('#lpExt').hidden = v.value !== 'EXT'; };
        dr.onchange = () => { m.querySelector('#lpDx').hidden = dr.value !== 'EXT'; };
        m.querySelector('#lpOk').onclick = () => {
          const ext = v.value === 'EXT', dext = dr.value === 'EXT';
          if (ext && (!m.querySelector('#lpEn').value.trim() || !(+m.querySelector('#lpEc').value > 0))) return UI.toast('Nhập tên xe thuê và số suất chở được', 'err');
          Store.act('DeliveryPlan/SaveTrip', { form: { PlanId: d.id, TripId: (t && t.id) || '', Date: ymd(c.date) + 'T00:00:00', ShiftId: c.shiftId || '', VehicleId: ext ? '' : v.value, ExternalVehicleName: ext ? m.querySelector('#lpEn').value.trim() : '', ExternalCapacityMeals: ext ? m.querySelector('#lpEc').value : '',
            DriverEmployeeId: dext ? '' : dr.value, ExternalDriverName: dext ? m.querySelector('#lpDn').value.trim() : '', DepartTime: m.querySelector('#lpT').value || '', LoopNo: m.querySelector('#lpL').value || '' }, tables: TABLES }).then(r => { if (r.ok) { close(); put(r); } });
        };
      } });
  }

  function copyDlg(d, c, put) {
    const others = (d.listDay || []).filter(x => ymd(x.date) !== ymd(c.date));
    UI.modal({ title: 'Chép ca sang ngày khác', sub: `Chép xe, tài xế, nhóm điểm và thứ tự của ${esc(dow(c.date))} ${dd(c.date)} · ${esc(c.shiftName || '')} – số suất lấy theo ngày được chép tới.`, size: 'sm',
      body: `<div class="gp-days">${others.map(x => `<label><input type="checkbox" value="${esc(ymd(x.date))}" checked> ${esc(dow(x.date))} ${dd(x.date)}</label>`).join('') || '<span class="muted">Tuần không còn ngày khác.</span>'}</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="lpOk">Chép</button>',
      onMount: (m, close) => m.querySelector('#lpOk').onclick = () => { const to = [...m.querySelectorAll('input:checked')].map(x => x.value + 'T00:00:00'); if (!to.length) return UI.toast('Chọn ít nhất 1 ngày', 'err');
        Store.act('DeliveryPlan/CopyDay', { json: { planId: d.id, fromDate: ymd(c.date) + 'T00:00:00', shiftId: c.shiftId || null, listToDate: to }, tables: TABLES }).then(r => { if (r.ok) { close(); put(r); } }); } });
  }

  function balDlg(d, c, base, put) {
    Store.query('DeliveryPlan/GetBalance', { planId: d.id, date: ymd(c.date), shiftId: c.shiftId || '' }).then(x => {
      if (!x.ok) return UI.toast(x.message || 'Không tính được đề xuất san tải', 'err');
      const b = x.data || {}, mv = b.listMove || [];
      UI.modal({ title: 'San tải tự động', sub: esc(b.message || ''), size: 'sm',
        body: mv.length ? `<div class="small muted mb">Đề xuất chuyển ít điểm nhất để không xe nào quá tải:</div>${mv.map(z => `<div class="gp-pt"><span class="nm"><b>${esc(z.locationName || '')}</b> · ${n(z.meals)} suất<div class="small muted">${esc(z.fromVehicle || 'Chưa có xe')} → <b>${esc(z.toVehicle || '')}</b></div></span></div>`).join('')}` : `<p>${esc(b.message || 'Không cần chuyển điểm nào.')}</p>`,
        foot: `<button class="btn" data-close>Đóng</button>${mv.length && b.possible ? '<button class="btn primary" id="lpOk">Áp dụng đề xuất</button>' : ''}`,
        onMount: (m, close) => { const ok = m.querySelector('#lpOk'); if (ok) ok.onclick = () => Store.act('DeliveryPlan/ApplyBalance', { form: Object.assign({}, base, { Apply: true }), tables: TABLES }).then(r => { if (r.ok) { close(); put(r); } }); } });
    });
  }

  APP.register('log-plan', (el, f, p) => {
    f = f || FN['log-plan']; css();
    if (p && p.id) return detailScreen(el, f, p.id);
    st.id = '';
    listScreen(el, f);
  });
})();

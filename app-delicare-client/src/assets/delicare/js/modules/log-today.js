/* GH-1.2 (D-194 gói 3 – mockup docs/frontend-handoff/assets/giao-hang-theo-ca): giao hàng theo ca.
 * - Giao hàng hôm nay (#/log-route – gộp Điều phối giao hàng + phần điều phối của Theo dõi giao hàng): Ngày ‹ › · Ca · tìm; 4 tab
 *   Xếp xe (nhóm theo chuyến của ca: Xếp lên xe / xếp có điều kiện / Xuất bến…; điểm chưa gán chỉ gán vào chuyến cùng ca) · Đang giao (dải điểm, trễ theo giờ của ca)
 *   · Cần giao lại (giao lại bằng chuyến cùng ca) · Đã xong (khay thu theo chuyến). "+ Lập chuyến" có ô Ca, chỉ liệt kê điểm chưa gán của ca, ẩn xe Ngừng / [DEMO].
 * - Chuyến của tôi (#/log-my-trip – tài xế, điện thoại): chọn ca, thẻ từng điểm, nút cao ≥ 44 px: Đã đến · Bàn giao… · Giao thất bại · Chỉ đường; Đo nhiệt độ & xuất bến.
 * - Sổ giao hàng (#/log-execution – tra cứu, GH-2.2 D-198 g): tab Chuyến (GetBook) · Giao nhận (ảnh) · Khay hộp (khay tại bếp, khách × loại, thất thoát) · Bản đồ.
 *   MENU-6 (D-201 h): tab Chia suất chuyển sang Sổ sản xuất (#/prod-book?tab=chia-suat) – link cũ ?tab=pack chuyển hướng.
 * GH-2.2 (D-198 e): Ca = nút trên thanh công cụ (số việc chờ của ca); mỗi chuyến MỘT nút theo trạng thái (Xếp lên xe / Gửi duyệt xếp… / Xếp lên xe (đã duyệt) / Xuất bến…) + ⋯
 *   (Xe / tài xế · In phiếu giao · Biên bản Excel · Mở trang chuyến); nhãn Chờ duyệt xếp / Đã duyệt xếp (loadApproval); bấm chuyến → trang #/log-route-detail (‹ n / N ›) thay hộp nổi.
 *   Bỏ nhánh "Chuyến cũ (cả ngày)" + nút Tách chuyến cũ (dữ liệu đã tách bằng DeliveryRoute/ConvertToShifts – API giữ); đơn giao cũ không ca (đã chạy xong) hiện ở ca đầu ngày.
 * API: DeliveryRoute/GetDispatchBoard · GetTrackBoard · GetMyTrack · GetReadyOrders · Create · Load · Dispatch · MovePoint; DeliveryStop/Arrive · Fail · Deliver (APP.logTrack.handover). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const TABLES = ['DeliveryRoute', 'DeliveryOrder', 'DeliveryStop', 'DeliveryLoading', 'DeliveryEvent', 'ProofOfDeliverie', 'ContainerReturn', 'PackagingLedger'];
  if (!FN['log-my-trip']) FN['log-my-trip'] = { extra: true, ph: 'LOG', grp: 'Giao hàng', fn: 'Chuyến của tôi', id: 'log-my-trip', name: 'Chuyến của tôi', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  // GH-1.3: tên màn mới (catalog.js chỉ đổi fn theo MenuRenames; tiêu đề trang đọc name).
  if (FN['log-route']) FN['log-route'].name = 'Giao hàng hôm nay';
  if (FN['log-execution']) FN['log-execution'].name = 'Sổ giao hàng';
  const OPEN = ['Planned', 'Loading'];
  const st = { date: '', shift: '', tab: 'load', data: null, key: '', mine: { date: '', shift: '' }, book: { from: '', tab: 'route' } };
  const today = () => U.day(Store.ctx.date || new Date());
  const hm = v => (v ? String(v).slice(11, 16) : '');
  // Đơn giao / chuyến cũ không ca (lập trước GH-1, đã chạy xong – ConvertToShifts giữ nguyên) → xếp vào ca đầu ngày.
  let firstShift = '';
  const sk = x => (x && x.shiftId) || firstShift;

  function css() {
    if (document.getElementById('ltdCss')) return;
    const s = document.createElement('style'); s.id = 'ltdCss';
    s.textContent = `
.ks-chip.b{background:#E8F0FB;color:#2F5F8F;cursor:default}
.ltd-sel{height:36px;min-width:0;max-width:220px;width:auto}
.ltd-dots{display:inline-flex;flex-wrap:wrap;gap:3px}.ltd-dots span{display:inline-flex;align-items:center;justify-content:center;min-width:26px;height:26px;border-radius:13px;background:#f1f2ef;border:2px solid #bbb;font-size:11px}
.ltd-dots .dl{background:#eef6e8;border-color:#7DA33C}.ltd-dots .ar{background:#e8f0fb;border-color:#4C83B6}.ltd-dots .fl{background:#fdecec;border-color:#D95C4F}.ltd-dots .lt{border-color:#E8892B}
.ltd-gh{display:flex;flex-wrap:wrap;gap:6px 14px;align-items:center}.ltd-gh .grow{flex:1}
.ltd-stop{border:1px solid var(--line);border-left:4px solid #bbb;border-radius:12px;background:#fff;padding:12px;margin-top:10px}
.ltd-stop.cur{border-left-color:#4C83B6;box-shadow:0 1px 4px rgba(0,0,0,.06)}.ltd-stop.dl{border-left-color:#7DA33C}.ltd-stop.fl{border-left-color:#D95C4F}
.ltd-stop .bt{display:flex;flex-wrap:wrap;gap:8px;margin-top:10px}.ltd-stop .bt .btn,.ltd-big{min-height:44px;flex:1 1 auto}
.ltd-n{display:inline-flex;align-items:center;justify-content:center;width:26px;height:26px;border-radius:13px;background:#EFF5E5;font-weight:700;font-size:12px;margin-right:8px}
.ltd-cas{display:inline-flex;gap:6px;flex-wrap:wrap}.ltd-cas button{min-height:44px;padding:4px 14px;border:1px solid var(--line);border-radius:10px;background:#fff;font-weight:600}
.ltd-cas button.on{background:#EFF5E5;border-color:#91AF42;color:var(--net-green-t,#4E6B1F)}
.ltd-ca{display:inline-flex;gap:4px;flex-wrap:wrap}.ltd-ca button{min-height:38px;padding:4px 12px;border:1px solid var(--line);border-radius:10px;background:#fff;font-size:13px;font-weight:600;display:inline-flex;align-items:center;gap:6px}
.ltd-ca button small{font-weight:400;color:var(--muted)}.ltd-ca button.on{background:#EFF5E5;border-color:#91AF42;color:var(--net-green-t,#4E6B1F)}
.ltd-ca button i{font-style:normal;font-size:11px;background:#FFF4E5;color:#B45309;border-radius:9px;padding:0 6px}
.ltd-gh .hdr-over{display:inline-flex;gap:4px;align-items:center}
.ltd-kit{padding:12px 16px;border-bottom:1px solid var(--line);background:#FBFCFA}.ltd-kith{display:flex;gap:8px;align-items:center;flex-wrap:wrap;margin-bottom:6px}.ltd-kith .grow{flex:1}
.ltd-kitr{display:flex;flex-wrap:wrap;gap:4px 16px;align-items:center;font-size:13px;padding:4px 0}
.ltd-tdh{display:flex;gap:10px;align-items:center;flex-wrap:wrap;padding:12px 16px;border-bottom:1px solid var(--line)}.ltd-tdh .grow{flex:1}
.ltd-cp{border:1px solid var(--line);border-radius:10px;padding:10px 12px}.ltd-cph{display:flex;flex-wrap:wrap;gap:4px 14px;align-items:center}.ltd-cp ol{list-style:decimal;margin:8px 0 0;padding-left:26px;columns:2 260px;column-gap:24px}.ltd-cp li{break-inside:avoid;padding:1px 0}
.ltd-ck{display:flex;gap:8px;align-items:flex-start;padding:6px 0;border-bottom:1px solid var(--line)}.ltd-ck input{width:18px;height:18px;margin-top:2px;flex:none}`;
    document.head.appendChild(s);
  }
  const chipsInto = (el, html) => {
    const h1 = el.querySelector('.page-heading h1'); if (!h1) return;
    let c = h1.querySelector('#ltdChips'); if (!c) { h1.insertAdjacentHTML('beforeend', '<span class="ks-chips" id="ltdChips"></span>'); c = h1.querySelector('#ltdChips'); }
    c.innerHTML = html;
  };
  const dayPre = (date, attr) => `<span class="row-flex" style="gap:4px"><button type="button" class="btn sm" ${attr}="-1" aria-label="Ngày trước">‹</button><span class="small" style="min-width:92px;text-align:center"><b>${date === today() ? 'Hôm nay ' : ''}${esc(U.date(date).slice(0, 5))}</b></span><button type="button" class="btn sm" ${attr}="1" aria-label="Ngày sau">›</button></span>`;

  // ---------------------------------------------------------------- dữ liệu Giao hàng hôm nay
  function shiftsOf(d) {
    const list = (d.disp.listShift || []).map(s => ({ id: s.id, name: s.name || s.code || '', start: s.startTime || '', waiting: s.waitingCount || 0 }));
    (d.track.listRoute || []).forEach(r => { if (r.shiftId && !list.some(s => s.id === r.shiftId)) list.push({ id: r.shiftId, name: r.shiftName || '', start: '' }); });
    firstShift = (list[0] || {}).id || '';
    return list;
  }
  function load(el, f, p) {
    const key = st.date;
    st.key = key; st.data = null;
    const body = el.querySelector('#ltdBody'); if (body) body.innerHTML = '<div class="muted small" style="padding:16px">Đang tải…</div>';
    Promise.all([Store.query('DeliveryRoute/GetDispatchBoard', { date: st.date }), Store.query('DeliveryRoute/GetTrackBoard', { date: st.date }), Store.query('DeliveryRoute/GetTrayPending', {}), Promise.all(['Employee', 'Position'].map(t => Store.ensure(t))).catch(() => null)]).then(([a, b, c]) => {
      if (st.key !== key || !el.isConnected) return;
      const bd = el.querySelector('#ltdBody'); if (!bd) return;
      if (!a.ok || !b.ok) { bd.innerHTML = `<div class="muted" style="padding:16px">${esc((!a.ok ? a.message : b.message) || 'Không tải được bảng giao hàng')}</div>`; return; }
      st.data = { disp: a.data || {}, track: b.data || {}, trays: (c && c.ok && c.data) || [] };
      const shifts = shiftsOf(st.data);
      if (!shifts.some(s => s.id === st.shift)) {
        // Mặc định ca đang cần làm: ca đầu tiên còn chuyến chưa xong / điểm chưa gán; hết thì ca cuối.
        const busy = s => s.waiting || (st.data.disp.listRoute || []).some(r => sk(r) === s.id && r.status !== 'Completed') || (st.data.disp.listUnassigned || []).some(x => sk(x) === s.id);
        st.shift = ((shifts.find(busy) || shifts[shifts.length - 1]) || {}).id || '';
      }
      draw(el, f, p);
    }).catch(e => { const bd = el.querySelector('#ltdBody'); if (bd) bd.innerHTML = '<div class="muted" style="padding:16px">Không hiển thị được bảng giao hàng – thử tải lại trang.</div>'; console.error(e); });
  }
  function rowsOf(d, shift) {
    const disp = d.disp, track = d.track, R = { load: [], run: [], redo: [], done: [], khay: [] };
    const trackOf = id => (track.listRoute || []).find(t => t.id === id);
    (disp.listRoute || []).filter(r => sk(r) === shift && OPEN.includes(r.status)).forEach(r => {
      const pts = r.listPoint || [];
      if (!pts.length) R.load.push({ Id: 'e:' + r.id, r, pt: null, g: r.id, go: '0' + (r.plannedStart || '') + r.routeNo });
      pts.forEach(pt => R.load.push({ Id: 'p:' + pt.deliveryOrderId, r, pt, g: r.id, go: '0' + (r.plannedStart || '') + r.routeNo }));
    });
    (disp.listUnassigned || []).filter(pt => sk(pt) === shift).forEach(pt => R.load.push({ Id: 'p:' + pt.deliveryOrderId, r: null, pt, g: '~', go: '9' }));
    const failInfo = id => { for (const t of track.listRoute || []) { const s = (t.listStop || []).find(z => z.deliveryOrderId === id && z.status === 'FAILED'); if (s) return { reason: s.failReason, from: t.routeNo }; } return {}; };
    (disp.listRedeliver || []).filter(pt => sk(pt) === shift).forEach(pt => R.redo.push(Object.assign({ Id: 'f:' + pt.deliveryOrderId, pt }, failInfo(pt.deliveryOrderId))));
    (track.listRoute || []).filter(t => sk(t) === shift).forEach(t => {
      if (t.status === 'InTransit') R.run.push({ Id: 'r:' + t.id, t });
      if (t.status === 'Completed') R.done.push({ Id: 'd:' + t.id, t });
    });
    R.open = (disp.listRoute || []).filter(r => sk(r) === shift && OPEN.includes(r.status));
    R.trackOf = trackOf;
    R.khay = (d.trays || []).map(z => Object.assign({ Id: 'k:' + z.locationId }, z));
    return R;
  }

  // ---------------------------------------------------------------- vẽ Giao hàng hôm nay
  function draw(el, f, p) {
    const d = st.data, body = el.querySelector('#ltdBody'); if (!body || !d) return;
    const canEdit = Store.perm('log-route').edit !== false, canAdd = Store.perm('log-route').add !== false;
    const shifts = shiftsOf(d), shiftName = id => (shifts.find(s => s.id === id) || {}).name || '';
    const R = rowsOf(d, st.shift), trackOf = R.trackOf;
    const caPts = R.load.filter(x => x.pt).concat((d.disp.listRoute || []).filter(r => sk(r) === st.shift && !OPEN.includes(r.status)).flatMap(r => (r.listPoint || []).map(pt => ({ pt }))));
    const okN = caPts.filter(x => x.pt.complete).length;
    const caRoutes = (d.disp.listRoute || []).filter(r => sk(r) === st.shift);
    const goneN = caRoutes.filter(r => ['InTransit', 'Completed'].includes(r.status)).length;
    const lateN = R.run.reduce((a, x) => a + (x.t.listStop || []).filter(s => s.late && s.status !== 'DELIVERED' && s.status !== 'FAILED').length, 0);
    chipsInto(el, (st.shift ? `<span class="ks-chip g">${esc(shiftName(st.shift))}: ${U.num(okN)} / ${U.num(caPts.length)} điểm đủ thực đơn</span><span class="ks-chip b">${U.num(goneN)} / ${U.num(caRoutes.length)} chuyến đã xuất bến</span>` : '')
      + (lateN ? `<button type="button" class="ks-chip o" data-lc="run">${U.num(lateN)} điểm trễ</button>` : '')
      + (chgPts(d).length ? `<button type="button" class="ks-chip o" data-ldo="*">${U.num(chgPts(d).length)} điểm đơn đổi số</button>` : ''));
    const hd = el.querySelector('.heading-actions');
    // GH-2.5 (D-199 j – T10): "Lập chuyến giống lần trước…" cho khách có lịch xe cố định (chép xe, tài xế, nhóm điểm, thứ tự, giờ xuất bến).
    if (hd) { hd.innerHTML = canAdd ? `<button class="btn primary" id="ltdNew">${I('plus')} Lập chuyến</button><button class="btn" id="ltdCopy">Lập chuyến giống lần trước…</button>` : ''; const nb = hd.querySelector('#ltdNew'); if (nb) nb.onclick = () => createDlg(el, f); const cb = hd.querySelector('#ltdCopy'); if (cb) cb.onclick = () => copyDlg(el, f, shifts); }
    const reload = () => load(el, f);
    const moveOpts = cur => R.open.filter(r => r.id !== cur).map(r => `<option value="${esc(r.id)}">${esc(r.routeNo || '')}${r.vehicleName ? ' · ' + esc(String(r.vehicleName).split(' · ')[0]) : ''}</option>`).join('');
    const tabsEl = el.querySelector('[data-dltabs]');
    // Nút Ca: số việc chờ của ca = điểm chưa gán chuyến + chuyến đủ hàng chưa xếp (mockup bản 2).
    const caCount = id => (d.disp.listUnassigned || []).filter(x => sk(x) === id).length + ((shifts.find(s => s.id === id) || {}).waiting || 0) + (d.disp.listRoute || []).filter(r => sk(r) === id && r.status === 'Planned' && r.canLoad && !r.loaded).length;
    const pre = dayPre(st.date, 'data-ld2') + (shifts.length ? `<span class="ltd-ca" role="group" aria-label="Ca giao">${shifts.map(s => { const n = caCount(s.id); return `<button type="button" class="${s.id === st.shift ? 'on' : ''}" data-lca="${esc(s.id)}">${esc(s.name)}${s.start ? ` <small>${esc(String(s.start).slice(0, 5))}</small>` : ''}${n ? `<i>${U.num(n)}</i>` : ''}</button>`; }).join('')}</span>` : '');
    const TABS = [['load', 'Xếp xe', true], ['run', 'Đang giao', false], ['redo', 'Cần giao lại', true], ['done', 'Đã xong', false], ['khay', 'Khay chờ thu', true]];
    const tab = TABS.some(t => t[0] === st.tab) ? st.tab : 'load';
    const tabs = TABS.map(([k, label, warn]) => ({ k, label, warn, count: k === 'load' ? R.open.length + (R.load.some(x => !x.r) ? 1 : 0) : (R[k] || []).length, pred: () => true, active: k === tab, go: () => { st.tab = k; draw(el, f); } }));
    const dots = t => `<span class="ltd-dots">${(t.listStop || []).map(s => `<span class="${{ DELIVERED: 'dl', ARRIVED: 'ar', FAILED: 'fl' }[s.status] || ''} ${s.late && s.status !== 'DELIVERED' ? 'lt' : ''}" title="#${s.sequenceNo} ${esc(s.customerName || '')}${s.late ? ' – trễ' : ''}">${s.sequenceNo}</span>`).join('')}</span>`;
    const ptCell = pt => `<b>${esc(pt.customerName || '')}</b><div class="small muted">${esc(pt.locationName || '')}${pt.deliveryNumber ? ' · ' + esc(pt.deliveryNumber) : ''}</div>${pt.orderChange ? `<div>${UI.tag(esc(pt.orderChange), 'orange')}</div>` : ''}`;
    const tempOf = t => t.dispatchTemperature != null ? U.num(t.dispatchTemperature, 1) + ' °C' : '–';
    const COLS = {
      load: [
        { k: 'pt', label: 'Chuyến · điểm giao', render: x => x.pt ? ptCell(x.pt) : '<span class="small muted">Chuyến chưa có điểm giao</span>', text: x => x.pt ? [x.pt.customerName, x.pt.locationName, x.pt.deliveryNumber, x.r && x.r.routeNo].join(' ') : (x.r && x.r.routeNo) || '' },
        { k: 'meals', label: 'Suất ca', num: true, render: x => x.pt ? U.num(x.pt.meals) : '', sortv: x => x.pt ? x.pt.meals : 0 },
        { k: 'time', label: 'Giờ giao', render: x => x.pt ? esc(hm(x.pt.plannedTime)) : '', sortv: x => x.pt ? x.pt.plannedTime : '' },
        { k: 'menu', label: 'Thực đơn của ca', nosort: true, render: x => !x.pt ? '' : x.pt.complete ? UI.tag('Đủ thực đơn', 'green') : UI.tag('Còn thiếu', 'orange') + `<div class="small muted">${(x.pt.listMissing || []).map(esc).join(', ')}</div>`, text: x => x.pt && x.pt.complete ? 'Đủ thực đơn' : 'Còn thiếu' },
      ],
      run: [
        { k: 'no', label: 'Chuyến', render: x => `<b>${esc(x.t.routeNo || '')}</b><div class="small muted">${esc(x.t.driverName || 'Chưa có tài xế')}</div>`, text: x => [x.t.routeNo, x.t.driverName].join(' ') },
        { k: 'veh', label: 'Xe', render: x => esc(x.t.vehicleName || '–') },
        { k: 'go', label: 'Xuất bến', render: x => esc(hm(x.t.actualStart) || hm(x.t.plannedStart) || '–') },
        { k: 'pts', label: 'Điểm theo thứ tự', nosort: true, render: x => `${dots(x.t)}<div class="small muted">${U.num((x.t.listStop || []).filter(s => s.status === 'DELIVERED').length)}/${U.num((x.t.listStop || []).length)} điểm đã giao</div>` },
        { k: 'temp', label: 'Nhiệt độ xuất bến', render: x => tempOf(x.t) },
        { k: 'warn', label: 'Cần chú ý', nosort: true, render: x => (x.t.listStop || []).filter(s => s.late && !['DELIVERED', 'FAILED'].includes(s.status)).map(s => UI.tag(`Điểm ${s.sequenceNo} trễ (hẹn ${hm(s.windowEnd)})`, 'orange')).join(' ') },
      ],
      redo: [
        { k: 'pt', label: 'Điểm giao', render: x => ptCell(x.pt), text: x => [x.pt.customerName, x.pt.locationName].join(' ') },
        { k: 'meals', label: 'Suất', num: true, render: x => U.num(x.pt.meals), sortv: x => x.pt.meals },
        { k: 'why', label: 'Lý do', render: x => `${esc(x.reason || '–')}${x.from ? `<div class="small muted">từ chuyến ${esc(x.from)}</div>` : ''}`, text: x => x.reason || '' },
      ],
      done: [
        { k: 'no', label: 'Chuyến', render: x => `<b>${esc(x.t.routeNo || '')}</b><div class="small muted">${esc(x.t.driverName || '')}</div>`, text: x => [x.t.routeNo, x.t.driverName].join(' ') },
        { k: 'veh', label: 'Xe', render: x => esc(x.t.vehicleName || '–') },
        { k: 'tm', label: 'Xuất bến → về', render: x => { const back = (x.t.listStop || []).map(s => s.actualArrival).filter(Boolean).sort().pop(); return `${esc(hm(x.t.actualStart) || '–')} → ${esc(hm(back) || '–')}`; } },
        { k: 'pts', label: 'Điểm đã giao', render: x => `${U.num((x.t.listStop || []).filter(s => s.status === 'DELIVERED').length)}/${U.num((x.t.listStop || []).length)}` },
        { k: 'temp', label: 'Nhiệt độ xuất bến', render: x => tempOf(x.t) },
        { k: 'tray', label: 'Khay hộp', render: x => `Khay thu ${U.num((x.t.listStop || []).reduce((a, s) => a + (s.traysReturned || 0), 0))}${x.t.trayWaitPoints ? `<div class="small muted">${U.num(x.t.trayWaitPoints)} điểm chờ khay</div>` : ''}` },
      ],
      khay: [
        { k: 'pt', label: 'Điểm giao', render: x => `<b>${esc(x.customerName || '')}</b><div class="small muted">${esc(x.locationName || '')}${x.address ? ' · ' + esc(x.address) : ''}</div>`, text: x => [x.customerName, x.locationName, x.address].join(' ') },
        { k: 'n', label: 'Khay còn ở điểm', num: true, render: x => U.num(x.trays), sortv: x => x.trays },
        { k: 'from', label: 'Từ chuyến', render: x => `${esc(x.fromRouteNo || '–')}${x.since ? `<div class="small muted">${esc(U.date(x.since))}</div>` : ''}`, sortv: x => x.since || '', text: x => x.fromRouteNo || '' },
        { k: 'why', label: 'Lý do để lại', render: x => esc(x.reason || '–') + (x.overdue ? ' ' + UI.tag('Quá hạn thu', 'orange') : ''), text: x => x.reason || '' },
        { k: 'drv', label: 'Tài xế lấy', render: x => esc(x.driverName || 'Chưa giao'), text: x => x.driverName || '' },
      ],
    };
    // GH-2.2 (D-198 e): nhãn + MỘT nút theo trạng thái chuyến; yêu cầu duyệt xếp thiếu (DELIVERY_LOAD_SHORT) đọc từ loadApproval của bảng điều phối.
    const canApprove = Store.perm('log-load-short').approve === true || Store.perm('wf-inbox?type=log-load-short').edit === true;
    const routeTag = r => r.loaded ? UI.tag('Đã xếp lên xe', 'blue') : r.canLoad ? UI.tag('Đủ hàng', 'green') : r.loadApproval === 'PENDING' ? UI.tag('Chờ duyệt xếp', 'orange') : r.loadApproval === 'APPROVED' ? UI.tag('Đã duyệt xếp', 'blue') : UI.tag('Chờ chia', 'orange');
    const routeBtn = r => {
      if (!canEdit) return '';
      // GV-1.1 (D-213 f): xếp xong → tài xế đếm và nhận suất (điều phối nhận thay được) → mới xuất bến.
      if (r.loaded && !(trackOf(r.id) || {}).picked) return `<button type="button" class="btn sm primary" data-ldk="${esc(r.id)}">Nhận suất…</button>`;
      if (r.loaded) return `<button type="button" class="btn sm primary" data-ldp="${esc(r.id)}">Xuất bến…</button>`;
      if (r.canLoad) return `<button type="button" class="btn sm primary" data-ldl="${esc(r.id)}">Xếp lên xe</button>`;
      if (r.loadApproval === 'APPROVED') return `<button type="button" class="btn sm primary" data-lda="${esc(r.id)}">Xếp lên xe (đã duyệt)</button>`;
      if (r.loadApproval === 'PENDING' && !canApprove) return `<span class="small muted" title="${esc(r.loadApprovalNo || '')}">chờ duyệt ở Phê duyệt › Xếp xe chưa đủ hàng</span>`;
      return `<button type="button" class="btn sm" data-ldl="${esc(r.id)}">${canApprove ? 'Xếp có điều kiện…' : 'Gửi duyệt xếp…'}</button>`;
    };
    const routeMore = r => `<span class="hdr-over"><button type="button" class="btn sm more acts-more" aria-label="Thao tác khác" aria-haspopup="menu">⋯</button><div class="acts-menu" role="menu">${canEdit && OPEN.includes(r.status) ? `<button type="button" class="btn" data-ldr="${esc(r.id)}">Xe / tài xế…</button>` : ''}<button type="button" class="btn" data-lpr="${esc(r.id)}">In phiếu giao</button><button type="button" class="btn" data-lnt="${esc(r.id)}">Biên bản Excel</button><button type="button" class="btn" data-rd="${esc(r.id)}">Mở trang chuyến</button></div></span>`;
    const group = tab !== 'load' ? null : {
      key: x => x.g, order: x => x.go,
      head: x => {
        if (!x.r) return `<div class="ltd-gh"><b>Chưa gán chuyến</b><span class="small muted">đơn chốt muộn / bổ sung của ${esc(shiftName(st.shift).toLowerCase())}; chỉ gán được vào chuyến cùng ca</span>${UI.tag(U.num(R.load.filter(z => !z.r).length), 'orange')}</div>`;
        const r = x.r, pts = r.listPoint || [], sum = pts.reduce((a, z) => a + (z.meals || 0), 0);
        const chg = pts.filter(z => z.orderChange).length;
        return `<div class="ltd-gh"><a href="#/log-route-detail?id=${esc(r.id)}" data-rd="${esc(r.id)}"><b>${esc(r.routeNo || '')}</b></a><span class="small">${esc(r.vehicleName || 'Chưa có xe')} · ${r.driverName ? esc(r.driverName) : UI.tag('Chưa có tài xế', 'red')}</span><span class="small">xuất bến <b>${esc(hm(r.plannedStart) || '–')}</b> · ${U.num(sum)} suất · ${U.num(r.pointsComplete)}/${U.num(pts.length)} điểm đủ</span>${routeTag(r)}${chg && canEdit ? `<button type="button" class="btn xs" data-ldo="${esc(r.id)}">${U.num(chg)} điểm đơn đổi…</button>` : ''}<span class="grow"></span>${routeBtn(r)}${routeMore(r)}</div>`;
      },
    };
    const acts = {
      load: x => canEdit && x.pt && moveOpts(x.r && x.r.id) ? `<select class="input ltd-sel" data-mv="${esc(x.pt.deliveryOrderId)}" aria-label="Chuyển chuyến"><option value="">${x.r ? 'Chuyển xe…' : 'Gán chuyến…'}</option>${moveOpts(x.r && x.r.id)}</select>` : '',
      redo: x => canEdit && moveOpts(null) ? `<select class="input ltd-sel" data-mv="${esc(x.pt.deliveryOrderId)}" aria-label="Giao lại bằng chuyến"><option value="">Giao lại bằng chuyến…</option>${moveOpts(null)}</select>` : (canAdd ? '<span class="small muted">Lập chuyến mới của ca để giao lại</span>' : ''),
      run: x => `${canEdit ? `<button type="button" class="btn xs" data-lfn="${esc(x.t.id)}">Kết thúc chuyến…</button>` : ''}<button type="button" class="btn xs" data-rd="${esc(x.t.id)}">Mở trang chuyến</button>`,
      khay: x => canEdit ? `<select class="input ltd-sel" data-ktx="${esc(x.locationId)}" aria-label="Giao tài xế lấy khay"><option value="">${x.driverId ? 'Bỏ giao tài xế' : 'Giao tài xế lấy…'}</option>${drvOpts(x.driverId)}</select>` : '',
      done: x => `<button type="button" class="btn xs" data-rd="${esc(x.t.id)}">Mở trang chuyến</button>`,
    };
    const drvOpts = cur => (APP.logPick ? APP.logPick.drivers() : []).filter(e => e.Id !== cur).map(e => `<option value="${esc(e.Id)}">${esc(Store.label('Employee', e))}</option>`).join('');
    const waitN = (shifts.find(s => s.id === st.shift) || {}).waiting || 0;
    const empty = { load: caRoutes.length || !canAdd ? `${esc(shiftName(st.shift) || 'Ca này')} không còn chuyến chờ xếp – xem tab Đang giao / Đã xong.`
      : `${esc(shiftName(st.shift) || 'Ca này')} chưa có chuyến${waitN ? ` – ${U.num(waitN)} đơn đã chốt chờ xếp` : ''}. Hệ thống lập chuyến theo khu vực sau chốt đơn; khách có lịch xe cố định: bấm "Lập chuyến giống lần trước…".`,
      khay: 'Không còn điểm nào chờ thu khay sau khi chuyến kết thúc.' };
    UI.table(body, {
      rows: R[tab], navKey: 'log-route', cols: COLS[tab], group, actions: acts[tab],
      list2: { item: tab === 'load' ? 'điểm giao' : tab === 'redo' || tab === 'khay' ? 'điểm' : 'chuyến', unit: tab === 'load' || tab === 'redo' || tab === 'khay' ? 'điểm' : 'chuyến', placeholder: 'Tìm khách, điểm giao, chuyến, xe', tabsEl, tabs, pre },
      after: root => {
        root.querySelectorAll('[data-ld2]').forEach(b => b.onclick = () => { st.date = U.addDays(st.date, +b.dataset.ld2); st.shift = ''; load(el, f); });
        root.querySelectorAll('[data-lca]').forEach(b => b.onclick = () => { st.shift = b.dataset.lca; draw(el, f); });
        root.querySelectorAll('[data-mv]').forEach(s => s.onchange = () => { if (!s.value) return; Store.act('DeliveryRoute/MovePoint', { form: { DeliveryOrderId: s.dataset.mv, DeliveryRouteId: s.value }, tables: TABLES }).then(r => { if (r.ok) UI.toast('Đã chuyển điểm giao', 'ok'); reload(); }); });
        root.querySelectorAll('[data-ldl]').forEach(b => b.onclick = e => { e.stopPropagation(); loadRoute((d.disp.listRoute || []).find(r => r.id === b.dataset.ldl), reload); });
        root.querySelectorAll('[data-ldk]').forEach(b => b.onclick = e => { e.stopPropagation(); const t = trackOf(b.dataset.ldk); if (t && APP.gvTrip) APP.gvTrip.pick(t, reload); });
        root.querySelectorAll('[data-lfn]').forEach(b => b.onclick = e => { e.stopPropagation(); const t = trackOf(b.dataset.lfn); if (t && APP.gvTrip) APP.gvTrip.finish(t, reload); });
        root.querySelectorAll('[data-ktx]').forEach(s => s.onchange = () => { const x = R.khay.find(z => z.locationId === s.dataset.ktx); if (!s.value && !(x && x.driverId)) return; Store.act('DeliveryRoute/AssignTrayPending', { form: { DeliveryLocationId: s.dataset.ktx, DriverId: s.value || '' }, tables: TABLES }).then(r => { if (r.ok) UI.toast(s.value ? 'Đã giao tài xế lấy khay' : 'Đã bỏ giao tài xế', 'ok'); reload(); }); });
        root.querySelectorAll('[data-ldp]').forEach(b => b.onclick = e => { e.stopPropagation(); dispatchDlg(b.dataset.ldp, (d.disp.listRoute || []).find(r => r.id === b.dataset.ldp), reload); });
        // Trang chuyến (‹ n / N › theo thứ tự chuyến của ca đang xem) thay hộp nổi.
        const routeIds = [...new Set(R[tab].map(x => (x.r && x.r.id) || (x.t && x.t.id)).filter(Boolean))];
        root.querySelectorAll('[data-rd]').forEach(b => b.onclick = e => { e.preventDefault(); e.stopPropagation(); UI._nav['log-route'] = routeIds; APP.go('log-route-detail?id=' + b.dataset.rd); });
        root.querySelectorAll('[data-lpr]').forEach(b => b.onclick = () => APP.logRoute && APP.logRoute.print(b.dataset.lpr));
        root.querySelectorAll('[data-lnt]').forEach(b => b.onclick = () => APP.logRoute && APP.logRoute.note(b.dataset.lnt));
        root.querySelectorAll('[data-lda]').forEach(b => b.onclick = e => { e.stopPropagation(); const r = (d.disp.listRoute || []).find(z => z.id === b.dataset.lda); Store.act('DeliveryRoute/Load', { json: { id: r.id, overrideReason: 'Đã duyệt xếp có điều kiện' + (r.loadApprovalNo ? ' (' + r.loadApprovalNo + ')' : '') }, tables: TABLES }).then(x => { if (x.ok) { UI.toast('Đã xếp ' + esc(r.routeNo || '') + ' lên xe (đã duyệt)', 'ok'); reload(); } }); });
        root.querySelectorAll('[data-ldr]').forEach(b => b.onclick = e => { e.stopPropagation(); reassignDlg((d.disp.listRoute || []).find(r => r.id === b.dataset.ldr), reload); });
        root.querySelectorAll('[data-ldo]').forEach(b => b.onclick = e => { e.stopPropagation(); changeDlg(chgPts(d, b.dataset.ldo), reload); });
        if (!R[tab].length && empty[tab]) { const e2 = root.querySelector('td.empty'); if (e2) e2.textContent = empty[tab]; }
      },
    });
    tabsEl.querySelectorAll('[data-dltab]').forEach(b => b.classList.toggle('active', b.dataset.dltab === tab));
    el.querySelectorAll('[data-lc]').forEach(c => c.onclick = () => { st.tab = c.dataset.lc; draw(el, f); });
    el.querySelectorAll('.ks-chip[data-ldo]').forEach(c => c.onclick = () => changeDlg(chgPts(d, '*'), reload));
  }

  /** GV-1.7 (D-213 e, p3): điểm còn nhãn "Đơn đổi a → b" (của 1 chuyến hoặc cả ca – '*'). */
  const chgPts = (d, routeId) => (d.disp.listRoute || []).filter(r => sk(r) === st.shift && (!routeId || routeId === '*' || r.id === routeId)).flatMap(r => (r.listPoint || []).filter(pt => pt.orderChange).map(pt => Object.assign({ routeNo: r.routeNo, picked: !OPEN.includes(r.status) || r.loaded }, pt)));
  /** Hàng loạt: Giữ số kế hoạch (về số trước khi đơn đổi – chỉ chuyến chưa nhận suất) hoặc Cập nhật theo đơn (giữ số mới, tắt nhãn). Mặc định hệ thống đã cập nhật theo đơn. */
  function changeDlg(list, reload) {
    if (!list.length) return UI.toast('Không còn điểm nào có đơn đổi', 'info');
    UI.modal({ title: 'Đơn đổi số suất', sub: `${U.num(list.length)} điểm`, size: 'md',
      body: `<p class="small muted" style="margin-top:0">Hệ thống đã cập nhật chuyến theo đơn mới. Chọn <b>Giữ số kế hoạch</b> nếu muốn chở số cũ (chỉ chuyến chưa nhận suất), hoặc <b>Cập nhật theo đơn</b> để xác nhận số mới.</p>`
        + list.map(pt => `<label class="gv-ck" style="display:flex;gap:8px;align-items:flex-start;margin-top:8px"><input type="checkbox" data-oc="${esc(pt.deliveryOrderId)}" checked style="width:20px;height:20px"><span><b>${esc(pt.customerName || '')}</b> · ${esc(pt.routeNo || '')}<br><span class="small">${esc(pt.orderChange)}</span></span></label>`).join(''),
      foot: '<button class="btn" data-close>Đóng</button><button class="btn" id="ocK">Giữ số kế hoạch</button><button class="btn primary" id="ocA">Cập nhật theo đơn</button>',
      onMount: (m, close) => ['K', 'A'].forEach(k => m.querySelector('#oc' + k).onclick = () => {
        const ids = [...m.querySelectorAll('[data-oc]:checked')].map(i => i.dataset.oc); if (!ids.length) return UI.toast('Chọn ít nhất một điểm', 'err');
        Store.act('DeliveryStop/ResolveOrderChange', { json: { listDeliveryOrderId: ids, mode: k === 'K' ? 'KEEP' : 'ACK' }, tables: TABLES }).then(x => { if (x.ok) { UI.toast(esc((x.res && x.res.responseMessage) || 'Đã xử lý'), 'ok'); close(); reload(); } });
      }) });
  }

  function loadRoute(r, reload, asked) {
    if (!r) return;
    // GV-1.7 (D-213 e, p3): còn điểm đơn đổi → hỏi lại một lần, không chặn.
    const chg = (r.listPoint || []).filter(pt => pt.orderChange);
    if (chg.length && !asked) return UI.confirm(`Chuyến ${esc(r.routeNo || '')} còn ${U.num(chg.length)} điểm đơn đổi số:<br>${chg.map(pt => esc((pt.customerName || '') + ': ' + pt.orderChange)).join('<br>')}<br><br>Vẫn xếp lên xe với số hiện tại?`, () => loadRoute(r, reload, true));
    if (r.canLoad) return Store.act('DeliveryRoute/Load', { json: { id: r.id }, tables: TABLES }).then(x => { if (x.ok) { UI.toast('Đã xếp ' + esc(r.routeNo || '') + ' lên xe', 'ok'); reload(); } });
    // LOG2-E19-1: không có quyền duyệt "Xếp xe chưa đủ hàng" → nút gửi yêu cầu duyệt (máy chủ lập yêu cầu DELIVERY_LOAD_SHORT).
    const canOk = Store.perm('log-load-short').approve === true || Store.perm('wf-inbox?type=log-load-short').edit === true;
    const lacks = (r.listPoint || []).filter(pt => !pt.complete).map(pt => `${esc(pt.customerName || '')}: thiếu ${(pt.listMissing || []).map(esc).join(', ')}`);
    UI.modal({ title: 'Chuyến ' + esc(r.routeNo || '') + ' chưa đủ thực đơn của ca', size: 'md',
      body: `<div class="notice warn">${I('alert')}<div>${lacks.join('<br>')}</div></div><div class="field mt"><label>${canOk ? 'Xếp có điều kiện – lý do' : 'Lý do xếp có điều kiện – gửi Phê duyệt › Xếp xe chưa đủ hàng (COO duyệt xong bấm Xếp lên xe lại)'}</label><textarea class="input" rows="2" id="ltdWhy"></textarea></div>`,
      foot: `<button class="btn" data-close>Đóng</button><button class="btn danger" id="ltdForce">${canOk ? 'Xếp có điều kiện' : 'Gửi duyệt xếp có điều kiện'}</button>`,
      onMount: (m, close) => m.querySelector('#ltdForce').onclick = () => { const why = m.querySelector('#ltdWhy').value.trim(); if (why.length < 3) return UI.toast('Ghi lý do xếp có điều kiện', 'err'); Store.act('DeliveryRoute/Load', { json: { id: r.id, overrideReason: why }, tables: TABLES, quiet: true }).then(x => { if (x.ok) { UI.toast('Đã xếp ' + esc(r.routeNo || '') + ' có điều kiện', 'warn'); close(); reload(); return; } const sentReq = /gửi yêu cầu xếp có điều kiện|đang chờ duyệt xếp có điều kiện/.test(x.message || ''); UI.toast(esc(x.message || 'Không xếp được'), sentReq ? 'info' : 'err'); if (sentReq) { close(); reload(); } }); } });
  }
  // Đổi xe / gán tài xế cho chuyến chưa xuất bến (mockup: chuyến chưa có tài xế) – DeliveryRoute/Reassign.
  function reassignDlg(r, reload) {
    const pick = APP.logPick; if (!r || !pick) return;
    Promise.all(['Vehicle', 'Employee', 'Position'].map(t => Store.ensure(t))).then(() => {
      const vs = pick.vehicles().filter(v => v.Id === r.vehicleId || (!/\[DEMO\]/i.test([v.Code, v.LicensePlate, v.Note].join(' ')) && !/^(stopped|ngung)$/i.test(v.Status || '')));
      const opt = (v, l, sel) => `<option value="${esc(v)}"${sel ? ' selected' : ''}>${esc(l)}</option>`, drv = pick.drivers();
      UI.modal({ title: 'Xe / tài xế', sub: esc(r.routeNo || ''), size: 'sm',
        body: `<div class="field"><label>Xe *</label><select class="select" id="raV">${vs.map(v => opt(v.Id, pick.vehLabel(v), v.Id === r.vehicleId)).join('')}</select></div>
          <div class="field"><label>Tài xế</label><select class="select" id="raD">${opt('', '— Chưa chọn tài xế —')}${r.driverId && !drv.some(e => e.Id === r.driverId) ? opt(r.driverId, r.driverName || '', true) : ''}${drv.map(e => opt(e.Id, Store.label('Employee', e), e.Id === r.driverId)).join('')}</select></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="raGo">Lưu</button>',
        onMount: (m, close) => { m.querySelector('#raGo').onclick = () => Store.act('DeliveryRoute/Reassign', { form: { Id: r.id, VehicleId: m.querySelector('#raV').value, DriverId: m.querySelector('#raD').value || '' }, tables: TABLES })
          .then(x => { if (x.ok) { close(); UI.toast('Đã cập nhật xe / tài xế', 'ok'); reload(); } }); },
      });
    });
  }

  /** Xuất bến: nhiệt độ thùng; dưới ngưỡng → bắt ghi khắc phục (máy chủ chặn khi thiếu, kiểm lưu mẫu mẻ của ca). */
  function dispatchDlg(id, r, reload) {
    const min = 60;
    UI.modal({ title: 'Xuất bến ' + esc((r && r.routeNo) || ''), size: 'sm',
      body: `<div class="field"><label>Nhiệt độ thùng lúc xuất (°C) *</label><input class="input" type="number" step="0.1" inputmode="decimal" id="ltdT"></div><div class="field mt" id="ltdCW" hidden><label>Hành động khắc phục * <span class="small muted">(dưới ${min} °C – hâm lại, đo lại…)</span></label><input class="input" id="ltdC" maxlength="500"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="ltdGo">Xuất bến</button>',
      onMount: (m, close) => {
        const t = m.querySelector('#ltdT'), low = () => t.value !== '' && Number(t.value) < min;
        t.oninput = () => { m.querySelector('#ltdCW').hidden = !low(); };
        m.querySelector('#ltdGo').onclick = () => {
          if (t.value === '') return UI.toast('Nhập nhiệt độ thùng lúc xuất bến', 'err');
          if (low() && !m.querySelector('#ltdC').value.trim()) return UI.toast(`Dưới ${min} °C – ghi hành động khắc phục`, 'err');
          Store.act('DeliveryRoute/Dispatch', { form: { Id: id, TemperatureC: Number(t.value), CorrectiveAction: low() ? m.querySelector('#ltdC').value.trim() : '' }, tables: TABLES }).then(x => { if (x.ok) { UI.toast('Đã xuất bến', 'ok'); close(); reload(); } });
        };
      } });
  }
  /**
   * GH-2.5 (D-199 j): Lập chuyến giống lần trước cùng ca – chọn ngày chép (cùng thứ tuần trước / gần nhất), xem trước chuyến · điểm chưa gán · cảnh báo,
   * rồi "Lập n chuyến" (DeliveryRoute/GetCopyPreview → CreateFromPrevious). Điểm không có đơn → bỏ; điểm mới / xe Ngừng → Chưa gán chuyến.
   */
  function copyDlg(el, f, shifts) {
    const all = (shifts && shifts.length ? shifts : Store.rows('Shift').filter(s => !s.IsDeleted).map(s => ({ id: s.Id, name: s.Name || s.Code || '' })));
    if (!all.length) return UI.toast('Chưa có ca giao hàng', 'warn');
    const opt = (v, l, sel) => `<option value="${esc(v)}"${sel ? ' selected' : ''}>${esc(l)}</option>`;
    let shift = all.some(s => s.id === st.shift) ? st.shift : all[0].id, source = '', plan = null, replace = false;
    UI.modal({ title: 'Lập chuyến giống lần trước', sub: 'Ngày giao ' + esc(U.date(st.date)), size: 'lg',
      body: `<div class="form-grid"><div class="field"><label>Ca *</label><select class="select" id="lcpS">${all.map(s => opt(s.id, s.name, s.id === shift)).join('')}</select></div>
        <div class="field"><label>Chép từ</label><select class="select" id="lcpF"></select></div></div>
        <div class="small muted mt">Chép: xe, tài xế, nhóm điểm giao, thứ tự, giờ xuất bến. Điểm lần trước không có đơn → bỏ; điểm mới → Chưa gán chuyến; xe Ngừng / Bảo trì → báo đổi xe.</div>
        <label class="ltd-ck mt" id="lcpRW" hidden><input type="checkbox" id="lcpR"><span id="lcpRT"></span></label>
        <div id="lcpB" class="mt">Đang tải…</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="lcpGo" disabled>Lập chuyến</button>',
      onMount: (m, close) => {
        const box = m.querySelector('#lcpB'), go = m.querySelector('#lcpGo'), src = m.querySelector('#lcpF');
        const show = () => {
          go.disabled = true; box.innerHTML = 'Đang tải…';
          Store.query('DeliveryRoute/GetCopyPreview', { DeliveryDate: st.date, ShiftId: shift, SourceDate: source || '', ReplacePlanned: replace }).then(x => {
            if (!box.isConnected) return;
            plan = x.ok ? x.data : null;
            // Ca đã có chuyến Kế hoạch chưa xếp hàng (vd tự lập theo khu vực sau chốt) → cho thay bằng lịch xe lần trước.
            const rep = (plan && plan.listReplaceableRouteNo) || [];
            m.querySelector('#lcpRW').hidden = !rep.length;
            m.querySelector('#lcpRT').innerHTML = `Thay ${U.num(rep.length)} chuyến kế hoạch của ca (${rep.map(esc).join(', ')}) – chưa xếp hàng, chưa giao; điểm của các chuyến này được xếp lại theo lần trước`;
            if (!plan) { src.innerHTML = ''; src.disabled = true; box.innerHTML = `<div class="notice warn">${I('alert')}<div>${esc(x.message || 'Không lập được')}</div></div>`; go.textContent = 'Lập chuyến'; return; }
            src.disabled = false;
            src.innerHTML = (plan.listSource || []).map(s => opt(String(s.date).slice(0, 10), `${s.label} · ${U.num(s.routeCount)} chuyến`, String(s.date).slice(0, 10) === String(plan.sourceDate).slice(0, 10))).join('');
            const R = plan.listRoute || [], N = plan.listUnassigned || [], W = plan.listWarning || [];
            const pts = R.reduce((a, r) => a + (r.listStop || []).length, 0);
            box.innerHTML = `<div class="notice ${R.length ? 'info' : 'warn'}"><div><b>${U.num(R.length)} chuyến · ${U.num(pts)} điểm</b>${N.length ? ` · ${U.num(N.length)} điểm chưa gán` : ''}${plan.routedStopCount ? ` · ${U.num(plan.routedStopCount)} điểm đã có chuyến` : ''}${plan.skippedStopCount ? ` · bỏ ${U.num(plan.skippedStopCount)} điểm lần trước không có đơn` : ''}</div></div>`
              + (W.length ? `<div class="notice warn mt">${I('alert')}<div>${W.map(esc).join('<br>')}</div></div>` : '')
              + R.map(r => `<div class="ltd-cp mt"><div class="ltd-cph"><b>Xe ${esc(r.vehicleCode || '')}</b><span>${r.driverName ? esc(r.driverName) : UI.tag('Chưa có tài xế', 'orange')}</span><span>xuất bến <b>${esc(hm(r.plannedStart) || '–')}</b></span><span>${U.num(r.mealQuantity)} suất</span><span class="small muted">như chuyến ${esc(r.sourceRouteNo || '')}</span></div><ol class="small">${(r.listStop || []).map(s => `<li>${esc(s)}</li>`).join('')}</ol></div>`).join('')
              + (N.length ? `<div class="mt"><b>Chưa gán chuyến</b> <span class="small muted">– điều phối gán tay sau khi lập</span><div class="small">${N.map(u => `${esc(u.name)} · ${U.num(u.mealQuantity)} suất <span class="muted">(${esc(u.reason || '')})</span>`).join('<br>')}</div></div>` : '');
            go.textContent = R.length ? 'Lập ' + U.num(R.length) + ' chuyến' : 'Lập chuyến';
            go.disabled = !R.length;
          });
        };
        m.querySelector('#lcpS').onchange = e => { shift = e.target.value; source = ''; replace = false; m.querySelector('#lcpR').checked = false; show(); };
        src.onchange = () => { source = src.value; show(); };
        m.querySelector('#lcpR').onchange = e => { replace = e.target.checked; show(); };
        go.onclick = () => {
          if (!plan || !(plan.listRoute || []).length) return;
          go.disabled = true;
          Store.act('DeliveryRoute/CreateFromPrevious', { form: { DeliveryDate: st.date, ShiftId: shift, SourceDate: String(plan.sourceDate || '').slice(0, 10), ReplacePlanned: replace }, tables: TABLES }).then(x => {
            if (!x.ok) { go.disabled = false; return; }
            const d = x.data || {}, w = d.listWarning || [];
            close(); UI.toast('Đã lập ' + U.num((d.listCreatedRouteNo || []).length) + ' chuyến ' + esc((all.find(s => s.id === shift) || {}).name || '') + (w.length ? ' – ' + esc(w.join('; ')) : ''), w.length ? 'warn' : 'ok');
            st.shift = shift; st.tab = 'load'; load(el, f);
          });
        };
        show();
      } });
  }
  /** + Lập chuyến: ô Ca bắt buộc; chỉ điểm chưa gán của ca (mặc định chọn hết); xe bỏ xe Ngừng / [DEMO]. */
  function createDlg(el, f) {
    const pick = APP.logPick; if (!pick) return UI.toast('Đang tải danh mục xe – thử lại sau giây lát', 'warn');
    Promise.all(['Vehicle', 'Employee', 'Position', 'Shift'].map(t => Store.ensure(t))).then(() => {
      const vs = pick.vehicles().filter(v => !/\[DEMO\]/i.test([v.Code, v.LicensePlate, v.Note].join(' ')) && !/^(stopped|ngung)$/i.test(v.Status || ''));
      if (!vs.length) return UI.toast('Chưa có xe nào sẵn sàng', 'warn');
      const shifts = shiftsOf(st.data || { disp: {}, track: {} });
      const all = shifts.length ? shifts : Store.rows('Shift').filter(s => !s.IsDeleted).map(s => ({ id: s.Id, name: s.Name || s.Code || '' }));
      const cur = all.some(s => s.id === st.shift) ? st.shift : (all[0] || {}).id || '';
      const opt = (v, l, sel) => `<option value="${esc(v)}"${sel ? ' selected' : ''}>${esc(l)}</option>`;
      UI.modal({ title: 'Lập chuyến', sub: 'Ngày giao ' + esc(U.date(st.date)) + ' · một chuyến chỉ chở một ca', size: 'md',
        body: `<div class="form-grid"><div class="field"><label>Ca *</label><select class="select" id="lcS">${all.map(s => opt(s.id, s.name, s.id === cur)).join('')}</select></div>
          <div class="field"><label>Xe *</label><select class="select" id="lcV">${vs.map(v => opt(v.Id, pick.vehLabel(v))).join('')}</select></div>
          <div class="field"><label>Tài xế</label><select class="select" id="lcD">${opt('', '— Chưa chọn tài xế —')}${pick.drivers().map(e => opt(e.Id, Store.label('Employee', e))).join('')}</select></div>
          <div class="field"><label>Giờ xuất bến dự kiến</label><input type="time" class="input" id="lcT"><div class="small muted">Để trống = giờ giao sớm nhất của ca − thời gian vận chuyển</div></div>
          <div class="field full"><label>Điểm giao chưa gán của ca</label><div id="lcP" class="small muted">Đang tải…</div></div></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="lcGo">Lập chuyến</button>',
        onMount: (m, close) => {
          const box = m.querySelector('#lcP');
          const fill = () => {
            const sid = m.querySelector('#lcS').value; box.innerHTML = 'Đang tải…';
            Store.query('DeliveryRoute/GetReadyOrders', { DeliveryDate: st.date, ShiftId: sid }).then(x => {
              if (!box.isConnected) return;
              const ords = x.ok ? (x.list || []).filter(o => !o.shiftId || o.shiftId === sid) : [];
              const dos = ((st.data && st.data.disp.listUnassigned) || []).filter(p => p.shiftId === sid || !p.shiftId);
              const ck = (attr, id, label) => `<label class="ltd-ck"><input type="checkbox" ${attr}="${esc(id)}" checked><span>${label}</span></label>`;
              box.classList.remove('muted');
              box.innerHTML = ords.map(o => ck('data-lo', o.orderId, `<b>${esc(o.customerName || '')}</b>${o.locationName ? ' – ' + esc(o.locationName) : ''} · ${U.num(o.mealQuantity)} suất${o.deliveryWindowFrom ? ' · nhận từ ' + esc(String(o.deliveryWindowFrom).slice(0, 5)) : ''}`)).join('')
                + dos.map(p => ck('data-lp', p.deliveryOrderId, `<b>${esc(p.customerName || '')}</b>${p.locationName ? ' – ' + esc(p.locationName) : ''} · ${U.num(p.meals)} suất · ${esc(p.deliveryNumber || '')}`)).join('')
                || '<span class="muted">Ca này không còn điểm chưa gán chuyến.</span>';
            });
          };
          m.querySelector('#lcS').onchange = fill; fill();
          m.querySelector('#lcGo').onclick = () => {
            const ids = a => [...m.querySelectorAll('[' + a + ']')].filter(c => c.checked).map(c => c.getAttribute(a));
            const lo = ids('data-lo'), lp = ids('data-lp'), t = m.querySelector('#lcT').value;
            if (!lo.length && !lp.length) return UI.toast('Chọn ít nhất một điểm giao', 'err');
            Store.act('DeliveryRoute/Create', { json: { deliveryDate: st.date + 'T00:00:00', shiftId: m.querySelector('#lcS').value || null, vehicleId: m.querySelector('#lcV').value, driverId: m.querySelector('#lcD').value || null,
              plannedStart: t ? st.date + 'T' + t + ':00' : null, plannedEnd: null, name: null, description: null, listOrderId: lo, listDeliveryOrderId: lp }, tables: TABLES })
              .then(x => { if (!x.ok) return; close(); const w = (x.data && x.data.listWarning) || []; UI.toast('Đã lập chuyến ' + esc((x.data && x.data.route && x.data.route.routeNo) || '') + (w.length ? ' – ' + esc(w.join('; ')) : ''), w.length ? 'warn' : 'ok'); st.shift = m.querySelector('#lcS').value; st.tab = 'load'; load(el, f); });
          };
        } });
    });
  }

  APP.register('log-route', (el, f, p) => {
    css();
    if (!st.date) st.date = today();
    if (p && /^\d{4}-\d{2}-\d{2}$/.test(p.date || '')) { if (p.date !== st.date) st.shift = ''; st.date = p.date; }
    if (p && p.tab) st.tab = p.tab;
    if (p && p.shift) st.shift = p.shift;
    el.innerHTML = APP.header(f, '', { noNote: true, noSub: true })
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="ltdBody"><div class="muted small" style="padding:16px">Đang tải…</div></div></div>'
      + '<div class="small muted mt">Chuyến chỉ chở một ca. "Đủ thực đơn" tính theo món của ca đó – ca sáng chia đủ là xếp xe đi được, không chờ ca khác. Thiếu → "Xếp có điều kiện" (ghi lý do, cần quyền duyệt điều phối). Xuất bến dưới 60 °C phải ghi khắc phục; mẻ của ca chưa lưu mẫu thì không xuất bến được.</div>';
    load(el, f, p);
  });

  // Chuyến của tôi (tài xế) – GV-1.8: chuyển sang modules/log-trip.js (nhận suất · giao suất · thu khay linh hoạt).
  APP.logToday = Object.assign(APP.logToday || {}, { dispatch: (id, r, re) => dispatchDlg(id, r, re) });

  // ================================================================ Sổ giao hàng (tra cứu) – GH-2.2 (D-198 g)
  // Tab: Chuyến (DeliveryRoute/GetBook, tuần ‹ ›) · Giao nhận (GetPodBook, có ảnh) – Chia suất sang Sổ sản xuất (MENU-6, D-201 h)
  //      · Khay hộp (quyền "Khay hộp" log-packaging-ledger: khay tại bếp + khách × loại, chọn dòng → Ghi thất thoát, bấm dòng → sổ khách × loại) · Bản đồ.
  // Chỉ số cạnh tên: n khách quá hạn thu · n vượt ngưỡng (khi có quyền Khay hộp).
  const can = (s, k) => Store.perm(s)[k || 'access'] === true;
  const pkName = t => ((Store.refList ? Store.refList('PackagingType') || [] : []).find(z => z.code === t) || {}).name || t || '';
  const photoBtn = url => { const m = /[?&]id=([0-9a-f-]{36})/i.exec(url || ''); return m ? `<button type="button" class="btn xs" data-photo="${esc(m[1])}">Xem ảnh</button>` : ''; };
  const wirePhoto = root => root.querySelectorAll('[data-photo]').forEach(b => b.onclick = e => { e.stopPropagation(); APP.logTrack.photo(b.dataset.photo); });
  APP.register('log-execution', (el, f, p) => {
    css();
    const B = st.book;
    // Mã cũ: chế độ tài xế → Chuyến của tôi; tab board (Chuyến hôm nay) → Giao hàng hôm nay tab Đang giao.
    if (p && p.mode === 'driver') return APP.go('log-my-trip');
    if (p && p.tab === 'board') return APP.go('log-route?tab=run');
    if (p && p.tab === 'pack') { location.replace(APP.href('prod-book?tab=chia-suat' + (p.dmg ? '&dmg=1' : '') + (p.date ? '&date=' + encodeURIComponent(p.date) : ''))); return; }
    const canExec = can('log-execution'), canTray = can('log-packaging-ledger');
    const TABS = [...(canExec ? [['route', 'Chuyến'], ['pod', 'Giao nhận']] : []), ...(canTray ? [['khay', 'Khay hộp']] : []), ...(canExec ? [['map', 'Bản đồ'], ['km', 'Km & nhiên liệu']] : [])];
    if (p && p.tab) B.tab = { balance: 'khay', returns: 'khay', book: 'khay', tray: 'khay' }[p.tab] || p.tab;
    if (p && /^\d{4}-\d{2}-\d{2}$/.test(p.date || '')) { const t = new Date(p.date + 'T00:00:00'); B.from = U.addDays(p.date, -((t.getDay() + 6) % 7)); }
    B.cust = p && p.c ? { c: p.c, t: p.t || '' } : (p && Object.keys(p).length ? null : B.cust);
    if (!TABS.some(t => t[0] === B.tab)) B.tab = (TABS[0] || ['route'])[0];
    if (!B.from) { const t = new Date(today() + 'T00:00:00'); B.from = U.addDays(today(), -((t.getDay() + 6) % 7)); }
    const to = U.addDays(B.from, 6);
    el.innerHTML = APP.header(f, '', { noNote: true, noSub: true })
      + `<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist">${TABS.map(([k, l]) => `<button type="button" class="tab ${B.tab === k ? 'active' : ''}" data-bt="${k}">${l}${k === 'map' || k === 'km' ? '' : `<span class="dl-c" data-btc="${k}"></span>`}</button>`).join('')}</div><div id="ltdBook"><div class="muted small" style="padding:16px">Đang tải…</div></div><div class="ks-leg small muted" id="ltdLeg"></div></div>`;
    const re = () => APP.SCREENS['log-execution'](el, f, {});
    el.querySelectorAll('[data-bt]').forEach(b => b.onclick = () => { B.tab = b.dataset.bt; B.cust = null; history.replaceState(null, '', APP.href('log-execution?tab=' + B.tab)); re(); });
    const body = el.querySelector('#ltdBook'), leg = el.querySelector('#ltdLeg');
    const week = `<span class="row-flex" style="gap:4px"><button type="button" class="btn sm icon" data-bw="-7" aria-label="Tuần trước">‹</button><span class="small" style="min-width:110px;text-align:center"><b>${esc(U.date(B.from).slice(0, 5))} – ${esc(U.date(to).slice(0, 5))}</b></span><button type="button" class="btn sm icon" data-bw="7" aria-label="Tuần sau">›</button></span>`;
    const wireWeek = root => root.querySelectorAll('[data-bw]').forEach(b => b.onclick = () => { B.from = U.addDays(B.from, +b.dataset.bw); re(); });
    // GH-2b (D-198 g): số đếm cạnh tên tab theo tuần đang xem – một lần gọi (Chuyến · Giao nhận); Khay hộp = số dòng khách × loại (GetBalance).
    const setCount = (k, n) => { const c = el.querySelector('[data-btc="' + k + '"]'); if (c) c.textContent = U.num(n || 0); };
    if (canExec) Store.query('DeliveryRoute/GetBookCounts', { from: B.from, to }).then(x => {
      if (!x.ok || !el.isConnected) return;
      setCount('route', x.data.routes); setCount('pod', x.data.pods);
    });
    // Chỉ số cạnh tên màn (quyền Khay hộp).
    if (canTray) Store.query('PackagingLedger/GetBalance', {}).then(x => {
      if (!x.ok || !el.isConnected) return;
      const items = (x.data && x.data.listItem) || []; setCount('khay', items.length); const od = new Set(items.filter(i => i.overdueQuantity > 0).map(i => i.customerId)).size, ov = items.filter(i => i.isOverThreshold).length;
      chipsInto(el, (od ? `<button type="button" class="ks-chip o" data-bk="od">${U.num(od)} khách quá hạn thu</button>` : '') + (ov ? `<button type="button" class="ks-chip r" data-bk="ov">${U.num(ov)} vượt ngưỡng</button>` : ''));
      el.querySelectorAll('[data-bk]').forEach(c => c.onclick = () => { B.tab = 'khay'; B.cust = null; B.kf = c.dataset.bk; re(); });
    });
    if (B.tab === 'map') { body.style.padding = '12px'; return APP.logTrack ? APP.logTrack.mapTab(body, today()) : null; }
    if (B.tab === 'km') { body.style.padding = '12px'; return APP.logTrack && APP.logTrack.fuelTab ? APP.logTrack.fuelTab(body) : null; } // DRV-KM-1
    if (B.tab === 'khay') return trayTab(body, leg, re);
    if (B.tab === 'pod') return Store.query('DeliveryRoute/GetPodBook', { from: B.from, to }).then(x => {
      if (!body.isConnected) return;
      if (!x.ok) { body.innerHTML = `<div class="muted" style="padding:16px">${esc(x.message || 'Không tải được sổ giao nhận')}</div>`; return; }
      const rows = (x.data || []).map(r => Object.assign({ Id: r.id }, r));
      leg.textContent = 'Ghi khi tài xế bấm "Giao suất" tại điểm (bắt buộc ảnh biên bản) – chỉ xem, in phiếu giao nhận. Số khác kế hoạch có lý do lệch.';
      UI.table(body, {
        rows, navKey: 'log-execution-pod',
        cols: [
          { k: 'at', label: 'Lúc nhận', render: r => `${esc(U.date(r.receivedAt).slice(0, 5))} ${esc(hm(r.receivedAt))}`, sortv: r => r.receivedAt },
          { k: 'kh', label: 'Khách · điểm giao', render: r => `<b>${esc(r.customerName || '')}</b><div class="small muted">${esc(r.locationName || '')}</div>`, text: r => [r.customerName, r.locationName].join(' ') },
          { k: 'no', label: 'Chuyến · đơn giao', render: r => `${esc(r.routeNo || '')}<div class="small muted">${esc(r.deliveryNumber || '')}</div>`, text: r => [r.routeNo, r.deliveryNumber].join(' ') },
          { k: 'pl', label: 'Kế hoạch', num: true, render: r => U.num(r.planned), sortv: r => r.planned },
          { k: 'ld', label: 'Nhận đi', num: true, render: r => (r.loaded == null ? '–' : U.num(r.loaded)), sortv: r => r.loaded || 0 },
          { k: 'dl', label: 'Giao', num: true, render: r => U.num(r.delivered), sortv: r => r.delivered },
          { k: 'ac', label: 'Khách nhận', num: true, render: r => U.num(r.accepted) + (r.rejected > 0 ? ` <span class="small bad">trả ${U.num(r.rejected)}</span>` : ''), sortv: r => r.accepted },
          { k: 'why', label: 'Lý do lệch', render: r => (r.accepted !== r.planned ? esc(r.remark || '–') : '<span class="small muted">Đúng kế hoạch</span>'), text: r => r.remark || '' },
          { k: 'rc', label: 'Người nhận', render: r => esc(r.receiverName || '') },
          { k: 't', label: 'Nhiệt độ', num: true, render: r => (r.temperature == null ? '–' : U.num(r.temperature, 1) + ' °C') },
          { k: 'ph', label: 'Ảnh biên bản', nosort: true, render: r => (r.photoCount ? `<button type="button" class="btn xs" data-gvpods="${esc(r.id)}">${U.num(r.photoCount)} ảnh</button>` : photoBtn(r.photoUrl) || '<span class="small muted">–</span>'), sortv: r => r.photoCount || 0 },
        ],
        actions: r => `<button type="button" class="btn xs" data-pp="${esc(r.id)}">${I('print')} In</button>`,
        list2: { item: 'lần giao nhận', unit: 'lần', placeholder: 'Tìm khách, điểm giao, chuyến', pre: week, filters: [{ k: 'ph', label: 'Ảnh', get: r => (r.photoCount || r.photoUrl ? 'Có ảnh' : 'Chưa có ảnh') }, { k: 'why', label: 'Kế hoạch', get: r => (r.accepted !== r.planned ? 'Khác kế hoạch' : 'Đúng kế hoạch') }] },
        after: root => { wireWeek(root); wirePhoto(root); root.querySelectorAll('[data-gvpods]').forEach(b => b.onclick = e => { e.stopPropagation(); const r = rows.find(z => String(z.id) === b.dataset.gvpods); if (r && APP.gvTrip) APP.gvTrip.photos({ customerName: r.customerName, locationName: r.locationName, receiverName: r.receiverName, accepted: r.accepted, traysReturned: 0, remark: r.remark, listPhoto: r.listPhoto || [] }); }); root.querySelectorAll('[data-pp]').forEach(b => b.onclick = () => Store.download('ProofOfDelivery/Print', { id: b.dataset.pp })); },
      });
    });
    Store.query('DeliveryRoute/GetBook', { from: B.from, to }).then(x => {
      if (!body.isConnected) return;
      if (!x.ok) { body.innerHTML = `<div class="muted" style="padding:16px">${esc(x.message || 'Không tải được sổ chuyến')}</div>`; return; }
      const rows = ((x.data && x.data.listRoute) || []).map(t => ({ Id: t.id, day: U.day(t.deliveryDate), t }));
      const shifts = [...new Set(rows.map(r => r.t.shiftName || 'Chưa có ca'))];
      leg.textContent = 'Bấm chuyến để mở trang chuyến (điểm giao, nhiệt độ & sự kiện, ảnh bàn giao).';
      UI.table(body, {
        rows, navKey: 'log-route', onRow: id => APP.go('log-route-detail?id=' + encodeURIComponent(id)),
        cols: [
          { k: 'day', label: 'Ngày', render: r => esc(U.date(r.day).slice(0, 5)), sortv: r => r.day },
          { k: 'no', label: 'Chuyến', render: r => `<b>${esc(r.t.routeNo || '')}</b>`, text: r => r.t.routeNo || '' },
          { k: 'ca', label: 'Ca', render: r => esc(r.t.shiftName || '–'), text: r => r.t.shiftName || '' },
          { k: 'veh', label: 'Xe · tài xế', render: r => `${esc(r.t.vehicleName || '–')}<div class="small muted">${esc(r.t.driverName || '')}</div>`, text: r => [r.t.vehicleName, r.t.driverName].join(' ') },
          { k: 'pts', label: 'Điểm đã giao', render: r => `${U.num((r.t.listStop || []).filter(s => s.status === 'DELIVERED').length)}/${U.num((r.t.listStop || []).length)}` },
          { k: 'pk', label: 'Nhận đi', num: true, render: r => (r.t.picked || ['InTransit', 'Completed'].includes(r.t.status) ? U.num(r.t.pickedMeals != null ? r.t.pickedMeals : r.t.loadedMeals) : '–'), sortv: r => r.t.pickedMeals || 0 },
          { k: 'acc', label: 'Khách nhận', num: true, render: r => U.num((r.t.listStop || []).reduce((a, s) => a + (s.accepted || 0), 0)), sortv: r => (r.t.listStop || []).reduce((a, s) => a + (s.accepted || 0), 0) },
          { k: 'temp', label: 'Nhiệt độ xuất bến', render: r => (r.t.dispatchTemperature != null ? U.num(r.t.dispatchTemperature, 1) + ' °C' : '–') },
          { k: 'tray', label: 'Khay thu', num: true, render: r => U.num((r.t.listStop || []).reduce((a, s) => a + (s.traysReturned || 0), 0)) + (r.t.trayWaitPoints ? `<div class="small muted">${U.num(r.t.trayWaitPoints)} điểm chờ khay</div>` : ''), sortv: r => (r.t.listStop || []).reduce((a, s) => a + (s.traysReturned || 0), 0) },
          { k: 'st', label: 'Trạng thái', render: r => UI.tag(r.t.statusName || '', r.t.status === 'Completed' ? 'green' : r.t.status === 'InTransit' ? 'blue' : ''), text: r => r.t.statusName || '' },
        ],
        list2: { item: 'chuyến', unit: 'chuyến', placeholder: 'Tìm chuyến, khách, xe, tài xế', searchText: r => (r.t.listStop || []).map(s => s.customerName).join(' '), pre: week,
          filters: [{ k: 'ca', label: 'Ca', get: r => r.t.shiftName || 'Chưa có ca', order: shifts }, { k: 'st', label: 'Trạng thái', get: r => r.t.statusName || '' }] },
        after: wireWeek,
      });
    });
  });

  // ---------------------------------------------------------------- Sổ giao hàng › Khay hộp (D-198 g, h)
  function trayTab(body, leg, re) {
    const B = st.book, canAdd = Store.perm('log-packaging-ledger').add === true;
    if (B.cust) return trayDetail(body, leg, re);
    if (!B.kv) B.kv = 'loc';
    body.innerHTML = '<div id="ltdKit" class="ltd-kit"></div><div class="ltd-cas" role="group" aria-label="Cách xem khay" style="margin:8px 12px"><button type="button" data-kv="loc" class="' + (B.kv === 'loc' ? 'on' : '') + '">Theo điểm giao</button><button type="button" data-kv="cust" class="' + (B.kv === 'cust' ? 'on' : '') + '">Theo khách × loại</button></div><div id="ltdTray"><div class="muted small" style="padding:16px">Đang tải…</div></div>';
    body.querySelectorAll('[data-kv]').forEach(b => b.onclick = () => { B.kv = b.dataset.kv; re(); });
    if (B.kv === 'loc') locTray(body, leg);
    // Dải "Khay tại bếp": sạch · đang vệ sinh · chờ kiểm · cần ngày mai → đủ / thiếu (PackagingLedger/GetCleanStock).
    Store.query('PackagingLedger/GetCleanStock', {}).then(x => {
      const kit = body.querySelector('#ltdKit'); if (!kit) return;
      const types = (x.ok && x.data && x.data.listType) || [];
      kit.innerHTML = `<div class="ltd-kith"><b>Khay tại bếp</b>${canAdd ? '<span class="grow"></span><button type="button" class="btn sm" id="ltdKIn">Khai tồn / nhập khay mới…</button><button type="button" class="btn sm" id="ltdKLoss">Loại khay hỏng…</button>' : ''}</div>`
        + (types.length ? types.map(t => `<div class="ltd-kitr"><b>${esc(t.label || pkName(t.packagingType))}</b><span>sạch <b>${U.num(t.ready)}</b></span><span>đang vệ sinh <b>${U.num(t.cleaning)}</b></span><span>chờ kiểm <b>${U.num(t.waitingInspection)}</b></span><span>cần ngày mai <b>${U.num(t.needed)}</b></span>${t.shortage > 0 ? UI.tag('thiếu ' + U.num(t.shortage), 'red') : UI.tag('đủ', 'green')}</div>`).join('')
          : `<div class="small muted">${esc(x.ok ? 'Chưa có số khay tại bếp – bấm "Khai tồn / nhập khay mới…" để ghi số khay sạch đang có.' : x.message || 'Không tải được khay tại bếp')}</div>`);
      const ki = kit.querySelector('#ltdKIn'); if (ki) ki.onclick = () => kitchenDlg('AVAILABLE', types, re);
      const kl = kit.querySelector('#ltdKLoss'); if (kl) kl.onclick = () => kitchenDlg('LOSS', types, re);
    });
    if (B.kv === 'loc') return;
    Promise.all([Store.query('PackagingLedger/GetBalance', {}), Store.query('PackagingType/GetAll', { Page: 1, PageSize: 200 })]).then(([x, ty]) => {
      const box = body.querySelector('#ltdTray');
      const fees = {}; ((ty.ok && ty.list) || []).forEach(r => { const t = r.packagingType || r; fees[t.code] = +t.lossFee || 0; }); if (!box) return;
      if (!x.ok) { box.innerHTML = `<div class="muted" style="padding:16px">${esc(x.message || 'Không tải được số dư khay hộp')}</div>`; return; }
      const rows = ((x.data && x.data.listItem) || []).map(i => Object.assign({ Id: i.customerId + '|' + i.packagingType }, i));
      const sel = new Set();
      leg.textContent = 'Khay giao đi và thu về ghi tự động khi tài xế bàn giao. Ghi tay: thất thoát (khách làm mất / hỏng không trả) – chọn dòng rồi bấm Ghi thất thoát. Bấm dòng xem sổ khách × loại.';
      const init = B.kf === 'od' ? ['od', 'Quá hạn thu'] : B.kf === 'ov' ? ['ov', 'Vượt ngưỡng'] : null; B.kf = null;
      const t = UI.table(box, {
        rows, navKey: 'log-execution-tray', onRow: id => { const i = id.indexOf('|'); B.cust = { c: id.slice(0, i), t: id.slice(i + 1) }; re(); },
        cols: [
          { k: 'kh', label: 'Khách hàng', render: i => `<b>${esc(i.customerName || '')}</b>${i.customerCode ? `<div class="small muted">${esc(i.customerCode)}</div>` : ''}`, text: i => [i.customerName, i.customerCode].join(' ') },
          { k: 'ty', label: 'Loại', render: i => esc(pkName(i.packagingType)), text: i => pkName(i.packagingType) },
          { k: 'out', label: 'Đã giao', num: true, render: i => U.num(i.outQuantity), sortv: i => i.outQuantity },
          { k: 'in', label: 'Đã thu', num: true, render: i => U.num(i.inQuantity), sortv: i => i.inQuantity },
          { k: 'dm', label: 'Hỏng', num: true, render: i => U.num(i.damagedInQuantity), sortv: i => i.damagedInQuantity },
          { k: 'ls', label: 'Thất thoát', num: true, render: i => U.num(i.lossQuantity), sortv: i => i.lossQuantity },
          { k: 'os', label: 'Còn ở khách', num: true, render: i => `<b>${U.num(i.outstanding)}</b>`, sortv: i => i.outstanding },
          { k: 'odq', label: 'Quá hạn thu', num: true, render: i => (i.overdueQuantity > 0 ? `<span class="warn">${U.num(i.overdueQuantity)}</span>` : '0'), sortv: i => i.overdueQuantity },
          { k: 'rt', label: 'Tỷ lệ thất thoát', num: true, render: i => `<span class="${i.isOverThreshold ? 'bad' : ''}">${i.lossRatePct == null ? '–' : U.pct(i.lossRatePct, 2)}</span>`, sortv: i => i.lossRatePct || 0 },
          { k: 'fee', label: 'Phí thất thoát / cái', num: true, render: i => (fees[i.packagingType] ? U.num(fees[i.packagingType]) + '\u00a0đ' : '–'), sortv: i => fees[i.packagingType] || 0 },
        ],
        select: canAdd ? { set: sel, bar: ids => `<button type="button" class="btn sm danger" data-kloss>Ghi thất thoát ${U.num(ids.length)} dòng…</button>`, wire: (bar, ids, clear) => { const b = bar.querySelector('[data-kloss]'); if (b) b.onclick = () => lossMany(rows.filter(r => ids.includes(String(r.Id))), () => { clear(); re(); }); } } : null,
        list2: { item: 'dòng khách × loại', unit: 'dòng', placeholder: 'Tìm khách hàng, loại khay',
          filters: [{ k: 'ty', label: 'Loại', get: i => pkName(i.packagingType) }, { k: 'od', label: 'Quá hạn', get: i => (i.overdueQuantity > 0 ? 'Quá hạn thu' : 'Trong hạn') }, { k: 'ov', label: 'Ngưỡng', get: i => (i.isOverThreshold ? 'Vượt ngưỡng' : 'Trong ngưỡng') }] },
      });
      if (init) t.setMulti(init[0], [init[1]]);
    });
  }
  /** GV-1.3 (D-213 i): khay theo điểm giao (PackagingLedger.DeliveryLocationId) – đầu ngày · giao · thu · thất thoát · còn lại (PackagingLedger/GetLocationBalance). */
  function locTray(body, leg) {
    const B = st.book; if (!B.kd) B.kd = today();
    Store.query('PackagingLedger/GetLocationBalance', { date: B.kd }).then(x => {
      const box = body.querySelector('#ltdTray'); if (!box) return;
      if (!x.ok) { box.innerHTML = `<div class="muted" style="padding:16px">${esc(x.message || 'Không tải được khay theo điểm giao')}</div>`; return; }
      const rows = (x.data || []).map(i => Object.assign({ Id: (i.locationId || i.customerId) + '|' + i.packagingType }, i));
      leg.textContent = 'Khay đếm theo điểm giao: còn lại = đầu ngày + giao − thu − thất thoát. "Chưa rõ điểm giao" là khay ghi trước khi tách theo điểm.';
      UI.table(box, {
        rows, navKey: 'log-execution-tray-loc',
        cols: [
          { k: 'kh', label: 'Khách · điểm giao', render: i => `<b>${esc(i.customerName || '')}</b><div class="small muted">${esc(i.locationName || 'Chưa rõ điểm giao')}</div>`, text: i => [i.customerName, i.locationName].join(' ') },
          { k: 'ty', label: 'Loại', render: i => esc(pkName(i.packagingType)), text: i => pkName(i.packagingType) },
          { k: 'bf', label: 'Đầu ngày', num: true, render: i => U.num(i.before), sortv: i => i.before },
          { k: 'out', label: 'Giao', num: true, render: i => U.num(i.outToday), sortv: i => i.outToday },
          { k: 'in', label: 'Thu', num: true, render: i => U.num(i.inToday), sortv: i => i.inToday },
          { k: 'ls', label: 'Thất thoát', num: true, render: i => U.num(i.lossToday), sortv: i => i.lossToday },
          { k: 'rm', label: 'Còn lại', num: true, render: i => `<b>${U.num(i.remaining)}</b>`, sortv: i => i.remaining },
        ],
        list2: { item: 'dòng điểm × loại', unit: 'dòng', placeholder: 'Tìm khách, điểm giao', pre: dayPre(B.kd, 'data-kd'),
          filters: [{ k: 'ty', label: 'Loại', get: i => pkName(i.packagingType) }, { k: 'rm', label: 'Còn lại', get: i => (i.remaining > 0 ? 'Còn khay ở điểm' : 'Đã thu hết') }] },
        after: root => root.querySelectorAll('[data-kd]').forEach(b => b.onclick = () => { B.kd = U.addDays(B.kd, +b.dataset.kd); locTray(body, leg); }),
      });
    });
  }
  /** Bấm dòng Khay hộp → sổ khách × loại (PackagingLedger/GetAll) – ‹ Khay hộp, ‹ n / N › theo danh sách vừa xem. */
  function trayDetail(body, leg, re) {
    const B = st.book, ids = (UI._nav || {})['log-execution-tray'] || [], key = B.cust.c + '|' + B.cust.t, k = ids.indexOf(key);
    body.innerHTML = `<div class="ltd-tdh"><button type="button" class="btn sm" data-tback>‹ Khay hộp</button><b id="ltdTdT">…</b><span class="grow"></span>${ids.length > 1 && k >= 0 ? `<button type="button" class="btn sm icon" data-tn="-1" ${k <= 0 ? 'disabled' : ''} aria-label="Dòng trước">‹</button><span class="small muted">${k + 1} / ${ids.length}</span><button type="button" class="btn sm icon" data-tn="1" ${k >= ids.length - 1 ? 'disabled' : ''} aria-label="Dòng sau">›</button>` : ''}</div><div id="ltdTdB"><div class="muted small" style="padding:16px">Đang tải…</div></div>`;
    body.querySelector('[data-tback]').onclick = () => { B.cust = null; re(); };
    body.querySelectorAll('[data-tn]').forEach(b => b.onclick = () => { const n = ids[k + +b.dataset.tn]; if (!n) return; const i = n.indexOf('|'); B.cust = { c: n.slice(0, i), t: n.slice(i + 1) }; re(); });
    leg.textContent = 'Sổ chỉ ghi thêm – không sửa / xóa; sai thì ghi bút toán điều chỉnh.';
    Store.query('PackagingLedger/GetAll', { CustomerId: B.cust.c, PackagingType: B.cust.t, Page: 1, PageSize: 500 }).then(x => {
      const box = body.querySelector('#ltdTdB'); if (!box) return;
      if (!x.ok) { box.innerHTML = `<div class="muted" style="padding:16px">${esc(x.message || 'Không tải được sổ khay hộp')}</div>`; return; }
      const rows = (x.list || (x.data && x.data.listData) || []).map(r => Object.assign({ Id: r.id }, r));
      const tt = body.querySelector('#ltdTdT'); if (tt) tt.textContent = ((rows[0] && rows[0].customerName) || '') + ' · ' + pkName(B.cust.t);
      const TX = { OUT: ['Giao đi', 'blue'], IN: ['Thu về', 'green'], LOSS: ['Thất thoát', 'red'], AVAILABLE: ['Tại bếp', ''] };
      const txName = r => (TX[r.transactionType] || ['Khác'])[0];
      UI.table(box, {
        rows, navKey: 'log-execution-tray-d', sort: 'at', dir: -1,
        cols: [
          { k: 'at', label: 'Lúc', render: r => esc(U.dt(r.transactionAt)), sortv: r => r.transactionAt },
          { k: 'tx', label: 'Phát sinh', render: r => UI.tag(txName(r), (TX[r.transactionType] || [])[1] || ''), text: txName },
          { k: 'q', label: 'Số lượng', num: true, render: r => U.num(r.quantity || 0), sortv: r => r.quantity },
          { k: 'rt', label: 'Chuyến', render: r => esc(r.deliveryRouteName || '–'), text: r => r.deliveryRouteName || '' },
          { k: 'ref', label: 'Chứng từ', render: r => esc(r.referenceNo || '–'), text: r => r.referenceNo || '' },
          { k: 'nt', label: 'Ghi chú', render: r => esc(r.note || ''), text: r => r.note || '' },
        ],
        list2: { item: 'dòng sổ', unit: 'dòng', placeholder: 'Tìm chuyến, chứng từ, ghi chú', filters: [{ k: 'tx', label: 'Phát sinh', get: txName }] },
      });
    });
  }
  /** D-198 h: khai tồn / nhập khay mới (AVAILABLE) hoặc loại khay hỏng (LOSS) TẠI BẾP – không chọn khách; máy chủ chặn loại quá số sạch. */
  function kitchenDlg(type, types, re) {
    const isIn = type === 'AVAILABLE';
    // Điền sẵn loại đang thiếu nhiều nhất (khai tồn) / có nhiều khay sạch nhất (loại hỏng) – §4.5.6 giảm thao tác.
    const pick = [...types].sort((x, y) => isIn ? (y.shortage || 0) - (x.shortage || 0) : (y.ready || 0) - (x.ready || 0))[0];
    UI.modal({ title: isIn ? 'Khai tồn / nhập khay mới' : 'Loại khay hỏng tại bếp', size: 'sm',
      body: `<div class="field"><label>Loại *</label>${UI.refSelect('kdP', 'PackagingType', { required: true, placeholder: '— Chọn loại —', value: pick ? pick.packagingType : '' })}</div>${isIn ? `<div class="field mt"><label>Cách ghi</label><div class="row-flex" style="gap:16px;flex-wrap:wrap"><label class="row-flex" style="gap:6px"><input type="radio" name="kdM" value="count" checked> Đếm thực tế (khai tồn)</label><label class="row-flex" style="gap:6px"><input type="radio" name="kdM" value="add"> Nhập thêm khay mới</label></div></div>` : ''}<div class="field mt"><label id="kdQL">${isIn ? 'Số khay sạch đếm được tại bếp *' : 'Số lượng *'}</label><input class="input" type="number" min="${isIn ? 0 : 1}" step="1" inputmode="numeric" id="kdQ"></div>${isIn ? '<div class="small muted" id="kdQH">Hệ thống ghi phần chênh với sổ (đếm nhiều hơn → thêm, ít hơn → trừ). Sổ chỉ ghi thêm, không sửa dòng cũ.</div>' : ''}<div class="field mt"><label>Lý do *</label><input class="input" id="kdR" maxlength="500" placeholder="${isIn ? 'Khai tồn đầu kỳ / mua khay mới…' : 'Móp, nứt, mất khóa…'}"></div>${isIn ? '' : `<div class="small muted mt">Chỉ loại được tối đa số khay sạch tại bếp${types.length ? ' (' + types.map(t => esc(t.label || pkName(t.packagingType)) + ': ' + U.num(t.ready)).join(' · ') + ')' : ''}.</div>`}`,
      foot: `<button class="btn" data-close>Hủy</button><button class="btn ${isIn ? 'primary' : 'danger'}" id="kdGo">${isIn ? 'Ghi khay tại bếp' : 'Loại khay hỏng'}</button>`,
      onMount: (m, close) => {
        const mode = () => (m.querySelector('[name=kdM]:checked') || {}).value || 'add';
        m.querySelectorAll('[name=kdM]').forEach(r => r.onchange = () => { const cnt = mode() === 'count'; m.querySelector('#kdQL').textContent = cnt ? 'Số khay sạch đếm được tại bếp *' : 'Số khay mới nhập *'; m.querySelector('#kdQ').min = cnt ? 0 : 1; const hh = m.querySelector('#kdQH'); if (hh) hh.hidden = !cnt; });
        m.querySelector('#kdGo').onclick = () => {
        const v = id => m.querySelector('#' + id).value, q = Number(v('kdQ')), cnt = isIn && mode() === 'count';
        if (!v('kdP')) return UI.toast('Chọn loại khay / hộp', 'err');
        if (v('kdQ') === '' || q < (cnt ? 0 : 1) || q !== Math.floor(q)) return UI.toast(cnt ? 'Số khay đếm được là số nguyên ≥ 0' : 'Số lượng là số nguyên lớn hơn 0', 'err');
        if (v('kdR').trim().length < 2) return UI.toast('Nhập lý do', 'err');
        Store.act('PackagingLedger/Record', { form: { TransactionType: type, PackagingType: v('kdP'), Quantity: q, Reason: v('kdR').trim(), Stocktake: cnt }, tables: ['PackagingLedger'] }).then(r => { if (r.ok) { UI.toast(esc(cnt ? ((r.res && r.res.responseMessage) || 'Đã khai tồn') : isIn ? 'Đã ghi khay tại bếp' : 'Đã loại khay hỏng'), 'ok'); close(); re(); } });
        };
      } });
  }
  /** Ghi thất thoát cho các dòng khách × loại đã chọn – điền sẵn số quá hạn thu, sửa từng dòng; một lý do chung. */
  function lossMany(rows, done) {
    UI.modal({ title: 'Ghi thất thoát khay hộp', sub: U.num(rows.length) + ' dòng khách × loại', size: 'md',
      body: `<table class="table dc-table"><thead><tr><th>Khách hàng</th><th>Loại</th><th class="num">Còn ở khách</th><th class="num">Thất thoát</th></tr></thead><tbody>${rows.map((r, i) => `<tr><td>${esc(r.customerName || '')}</td><td>${esc(pkName(r.packagingType))}</td><td class="num">${U.num(r.outstanding)}</td><td class="num"><input class="input" style="width:90px" type="number" min="0" step="1" max="${r.outstanding}" data-lq="${i}" value="${Math.max(0, Math.floor(r.overdueQuantity || 0))}"></td></tr>`).join('')}</tbody></table><div class="field mt"><label>Lý do *</label><textarea class="input" rows="2" id="lmR" maxlength="1000" placeholder="Khách làm mất / hỏng không trả…"></textarea></div><div class="small muted mt">Dòng sổ không sửa / xóa được. Dòng để 0 sẽ bỏ qua.</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn danger" id="lmGo">Ghi thất thoát</button>',
      onMount: (m, close) => m.querySelector('#lmGo').onclick = () => {
        const reason = m.querySelector('#lmR').value.trim(); if (reason.length < 2) return UI.toast('Nhập lý do', 'err');
        const list = rows.map((r, i) => ({ r, q: Number(m.querySelector(`[data-lq="${i}"]`).value) || 0 })).filter(z => z.q > 0);
        if (!list.length) return UI.toast('Nhập số thất thoát cho ít nhất một dòng', 'err');
        const over = list.find(z => z.q > z.r.outstanding || z.q !== Math.floor(z.q)); if (over) return UI.toast(`${esc(over.r.customerName || '')}: số thất thoát phải là số nguyên ≤ ${U.num(over.r.outstanding)}`, 'err');
        list.reduce((pr, z) => pr.then(ok => !ok ? false : Store.act('PackagingLedger/Record', { form: { CustomerId: z.r.customerId, TransactionType: 'LOSS', PackagingType: z.r.packagingType, Quantity: z.q, Reason: reason }, tables: ['PackagingLedger'], quiet: true })
          .then(x => { if (!x.ok) UI.toast(esc((z.r.customerName || '') + ': ' + (x.message || 'không ghi được')), 'err'); return x.ok; })), Promise.resolve(true))
          .then(ok => { if (ok) { UI.toast('Đã ghi thất thoát ' + U.num(list.length) + ' dòng', 'ok'); close(); done(); } });
      } });
  }
})();

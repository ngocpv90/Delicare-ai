/* Tiện ích giao hàng dùng chung (APP.logTrack) cho log-today.js: hộp "Bàn giao" của tài xế (DeliveryStop/GetHandover + Deliver – số suất, người nhận,
 * nhiệt độ, khay để lại, thu khay kỳ trước, ảnh bàn giao GH-2.2), sổ giao nhận một ngày (GetPodBook), bản đồ vị trí xe (DeliveryEvent/GetVehiclePositions), lấy tọa độ.
 * GH-2.3 (D-198 l): đã bỏ màn cũ "Theo dõi giao hàng" (log-execution), chế độ tài xế driver(), "Khay hộp theo khách" (log-packaging-ledger) – thay bằng
 * Giao hàng hôm nay / Chuyến của tôi / Sổ giao hàng › Khay hộp (log-today.js). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const hhmm = v => String(v || '').slice(11, 16);
  
  function podBook(body, day) {
    Store.query('DeliveryRoute/GetPodBook', { from: day, to: day }).then(x => {
      if (!body.isConnected) return;
      if (!x.ok) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được sổ giao nhận')}</div>`; return; }
      const rows = x.data || [];
      body.innerHTML = `<div class="card panel"><div class="panel-head"><div><div class="panel-title">Sổ giao nhận ${U.date(day)}</div><div class="panel-desc">Ghi khi tài xế bấm "Bàn giao" tại điểm – chỉ xem, in phiếu giao nhận.</div></div></div>
        ${rows.length ? `<div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Lúc nhận</th><th>Chuyến</th><th>Đơn giao</th><th>Khách · điểm</th><th class="num">Giao</th><th class="num">Nhận</th><th class="num">Trả lại</th><th>Người nhận</th><th class="num">°C</th><th></th></tr></thead><tbody>${rows.map(r => `<tr><td>${hhmm(r.receivedAt)}</td><td>${esc(r.routeNo || '')}</td><td>${esc(r.deliveryNumber || '')}</td><td><b>${esc(r.customerName || '')}</b>${r.locationName ? '<br><span class="small muted">' + esc(r.locationName) + '</span>' : ''}</td><td class="num">${U.num(r.delivered)}${r.recountDiff ? `<div class="small muted" title="${esc(r.recountReason || '')}">đếm trên xe ${r.recountDiff > 0 ? '+' : ''}${U.num(r.recountDiff)}</div>` : ''}</td><td class="num">${U.num(r.accepted)}</td><td class="num ${r.rejected > 0 ? 'bad' : ''}">${U.num(r.rejected)}</td><td>${esc(r.receiverName || '')}</td><td class="num">${r.temperature == null ? '–' : U.num(r.temperature, 1)}</td><td><button class="btn xs" data-pp="${r.id}">${I('print')} In</button></td></tr>`).join('')}</tbody></table></div>` : '<div class="empty">Chưa có xác nhận giao trong ngày.</div>'}</div>`;
      body.querySelectorAll('[data-pp]').forEach(b => b.onclick = () => Store.download('ProofOfDelivery/Print', { id: b.dataset.pp }));
    });
  }
  // DRV-TRACK-1: bảng theo dõi xe – mỗi chuyến một dòng: tài xế, đã đi bao nhiêu km, vị trí gần nhất (mở bản đồ), tự tải lại mỗi phút.
  function mapTab(body, day) {
    const load = () => Store.query('DeliveryEvent/GetVehiclePositions', { DeliveryDate: day }).then(x => {
      if (!body.isConnected) return;
      if (!x.ok) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được vị trí xe')}</div>`; return; }
      const latest = (x.data && x.data.listLatest) || [], travel = (x.data && x.data.listTravel) || [];
      const tv = id => travel.find(t => t.deliveryRouteId === id) || {};
      const now = Date.now(), isToday = day === U.day(new Date());
      const ago = v => { const m = Math.round((now - new Date(v).getTime()) / 60000); return m < 1 ? 'vừa xong' : m < 60 ? m + ' phút trước' : hhmm(v); };
      body.innerHTML = `<div class="card panel"><div class="panel-head"><div><div class="panel-title">Vị trí xe</div><div class="panel-desc">Điện thoại tài xế tự gửi vị trí khoảng mỗi phút khi chuyến đang giao và màn Chuyến của tôi đang mở. Quãng đường tính theo các vị trí đã nhận – là số ước lượng, thấp hơn thực tế khi mất tín hiệu.</div></div></div>
        ${latest.length ? `<div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Chuyến</th><th>Xe</th><th>Tài xế</th><th class="num">Đã đi (km)</th><th>Sự kiện gần nhất</th><th>Cập nhật</th><th>Vị trí</th></tr></thead><tbody>${latest.map(e => { const t = tv(e.deliveryRouteId); return `<tr><td><b>${esc(e.routeNumber || '')}</b></td><td>${esc(e.vehiclePlate || '')}</td><td>${esc(e.driverName || '')}</td><td class="num"><b>${U.num(t.distanceKm || 0, 1)}</b>${t.gapCount ? `<div class="small muted">mất tín hiệu ${U.num(t.gapCount)} lần</div>` : ''}</td><td>${esc(e.eventTypeName || e.eventType || '')}${e.stopSequenceNo ? ' · điểm #' + e.stopSequenceNo : ''}</td><td>${isToday ? ago(e.eventAt) : hhmm(e.eventAt)}<div class="small muted">${U.num(t.positionCount || 0)} lần ghi</div></td><td><a target="_blank" rel="noopener" href="https://www.google.com/maps?q=${e.latitude},${e.longitude}">Xem bản đồ</a></td></tr>`; }).join('')}</tbody></table></div>` : '<div class="empty">Chưa có chuyến nào ghi vị trí trong ngày.</div>'}</div>`;
      if (isToday) setTimeout(() => { if (body.isConnected) load(); }, 60000);
    });
    load();
  }

  // DRV-KM-1 (anh yêu cầu 22/12/2026): báo cáo quãng đường + nhiên liệu ước tính – DeliveryEvent/GetTripFuelReport · ExportTripFuelReport.
  // Kỳ mặc định = tháng này; xem theo Chuyến / Xe / Tài xế; chuyến đứt quãng / không có định vị được đánh dấu để không lấy nhầm số thiếu làm căn cứ thanh toán.
  const FU = { from: '', to: '', view: 'trip' };
  function fuelTab(body) {
    const today = U.day(new Date());
    if (!FU.from) { FU.from = today.slice(0, 8) + '01'; FU.to = today; }
    const q = () => ({ From: FU.from, To: FU.to });
    const relTag = r => (r.reliability === 'OK' ? UI.tag('Đủ dữ liệu', 'green') : r.reliability === 'GAP' ? UI.tag(r.reliabilityName, 'orange') : UI.tag('Không có định vị', 'gray'));
    const n1 = v => (v == null ? '–' : U.num(v, 1)), n2 = v => (v == null ? '–' : U.num(v, 2)), mo = v => (v == null ? '–' : U.money(v));
    const warn = g => (g.gapTrips || g.noDataTrips ? [g.gapTrips ? g.gapTrips + ' chuyến đứt quãng' : '', g.noDataTrips ? g.noDataTrips + ' chuyến không có định vị' : ''].filter(Boolean).join(' · ') : '');
    const load = () => Store.query('DeliveryEvent/GetTripFuelReport', q()).then(x => {
      if (!body.isConnected) return;
      const tool = `<div class="hm-tool fu-tool"><label class="field"><span>Từ ngày</span><input type="date" class="input" id="fuF" value="${esc(FU.from)}"></label><label class="field"><span>Đến ngày</span><input type="date" class="input" id="fuT" value="${esc(FU.to)}"></label>
        <div class="tabs" role="tablist">${[['trip', 'Theo chuyến'], ['vehicle', 'Theo xe'], ['driver', 'Theo tài xế']].map(([k, l]) => `<button type="button" class="tab ${FU.view === k ? 'active' : ''}" data-fuv="${k}">${l}</button>`).join('')}</div>
        <button type="button" class="btn" data-fux style="margin-left:auto">${I('export')} Xuất Excel</button></div>`;
      const wire = () => {
        body.querySelector('#fuF').onchange = e => { FU.from = e.target.value || FU.from; load(); };
        body.querySelector('#fuT').onchange = e => { FU.to = e.target.value || FU.to; load(); };
        body.querySelectorAll('[data-fuv]').forEach(b => b.onclick = () => { FU.view = b.dataset.fuv; load(); });
        body.querySelector('[data-fux]').onclick = () => Store.download('DeliveryEvent/ExportTripFuelReport', q());
      };
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel">${tool}<div class="muted">${esc(x.message || 'Không tải được báo cáo')}</div></div>`; wire(); return; }
      const d = x.data, trips = d.listTrip || [];
      const kp = UI.kpis([UI.kpi('Số chuyến', U.num(d.tripCount), '', 'truck'), UI.kpi('Quãng đường', n1(d.distanceKm) + ' km', '', 'route'),
        d.hasNorm ? UI.kpi('Nhiên liệu ước tính', n2(d.fuelLiters) + ' lít', d.pricePerLiter ? mo(d.fuelAmount) : 'Chưa đặt giá nhiên liệu', 'chart') : null,
        UI.kpi('Chuyến thiếu dữ liệu', U.num((d.gapTrips || 0) + (d.noDataTrips || 0)), (d.gapTrips || 0) + ' đứt quãng · ' + (d.noDataTrips || 0) + ' không có định vị', 'alert', (d.gapTrips || d.noDataTrips) ? 'orange' : '')]);
      const fuelHead = d.hasNorm ? '<th class="num">Nhiên liệu (lít)</th><th class="num">Thành tiền</th>' : '';
      const fuelCell = r => (d.hasNorm ? `<td class="num" data-lb="Nhiên liệu (lít)">${n2(r.fuelLiters)}</td><td class="num" data-lb="Thành tiền">${mo(r.fuelAmount)}</td>` : '');
      let table;
      if (FU.view === 'trip') table = trips.length ? `<table class="table dc-table dt"><thead><tr><th>Ngày giao</th><th>Chuyến</th><th>Xe</th><th>Tài xế</th><th class="num">Điểm giao</th><th class="num">Quãng đường (km)</th><th>Độ tin cậy</th>${fuelHead}</tr></thead><tbody>${trips.map(r => `<tr>
          <td data-lb="Ngày giao">${esc(U.date(String(r.deliveryDate).slice(0, 10)))}</td><td data-lb="Chuyến"><b>${esc(r.routeNumber || '')}</b><span class="sub">${esc(r.statusName || '')}${r.actualStart ? ' · ' + hhmm(r.actualStart) + (r.actualEnd ? ' – ' + hhmm(r.actualEnd) : '') : ''}</span></td>
          <td data-lb="Xe">${esc(r.vehiclePlate || '–')}${r.vehicleType ? `<span class="sub">${esc(r.vehicleType)}</span>` : ''}</td><td data-lb="Tài xế">${esc(r.driverName || '–')}</td>
          <td class="num" data-lb="Điểm giao">${U.num(r.stopCount)}</td><td class="num" data-lb="Quãng đường (km)"><b>${r.reliability === 'NONE' ? '–' : n1(r.distanceKm)}</b></td><td data-lb="Độ tin cậy">${relTag(r)}</td>${fuelCell(r)}</tr>`).join('')}</tbody></table>` : '';
      else {
        const list = (FU.view === 'vehicle' ? d.listVehicle : d.listDriver) || [], first = FU.view === 'vehicle' ? 'Xe' : 'Tài xế';
        table = list.length ? `<table class="table dc-table dt"><thead><tr><th>${first}</th><th class="num">Số chuyến</th><th class="num">Quãng đường (km)</th>${fuelHead}<th>Lưu ý</th></tr></thead><tbody>${list.map(g => `<tr>
          <td data-lb="${first}"><b>${esc(g.name)}</b>${g.sub ? `<span class="sub">${esc(g.sub)}</span>` : ''}</td><td class="num" data-lb="Số chuyến">${U.num(g.tripCount)}</td><td class="num" data-lb="Quãng đường (km)"><b>${n1(g.distanceKm)}</b></td>${fuelCell(g)}
          <td data-lb="Lưu ý">${warn(g) ? UI.tag(warn(g), 'orange') : UI.tag('Đủ dữ liệu', 'green')}</td></tr>`).join('')}</tbody></table>` : '';
      }
      body.innerHTML = `<div class="card panel"><div class="panel-head"><div><div class="panel-title">Quãng đường và nhiên liệu</div><div class="panel-desc">Quãng đường tính từ vị trí điện thoại tài xế tự gửi trong chuyến. Dùng để đối chiếu hóa đơn xăng dầu theo xe / tài xế.</div></div></div>
        ${tool}${kp}${(d.gapTrips || d.noDataTrips) ? '<div class="notice warn">' + I('alert') + '<div><b>Có chuyến thiếu dữ liệu định vị</b>Số km của các chuyến này thấp hơn thực tế (tài xế tắt màn hình hoặc mất mạng). Đối chiếu thêm đồng hồ xe trước khi dùng làm căn cứ thanh toán.</div></div>' : ''}
        ${d.hasNorm ? '' : '<div class="notice info">' + I('alert') + '<div><b>Chưa đặt định mức nhiên liệu</b>Báo cáo hiện chỉ có số km. Liên hệ quản trị viên để đặt định mức (lít / 100 km) và giá nhiên liệu.</div></div>'}
        ${table ? '<div class="table-wrap">' + table + '</div>' : '<div class="mt-empty">Không có chuyến nào trong khoảng ngày đã chọn.</div>'}</div>`;
      wire();
    });
    body.innerHTML = '<div class="card panel muted small">Đang tải…</div>';
    load();
  }

  // DRV-TRACK-1: điện thoại tài xế tự gửi vị trí khi chuyến của mình Đang giao (DeliveryEvent/TrackPosition – máy chủ giãn tối thiểu 60 giây một dòng sổ).
  // Trình duyệt chỉ định vị được khi ứng dụng đang mở trên màn hình → giữ màn hình sáng (Wake Lock) trong lúc gửi; tắt màn hình / chuyển ứng dụng thì tạm ngưng.
  const TRK = { route: null, watch: null, sentAt: 0, km: null, at: '', paused: false, err: '', lock: null, n: 0, checked: 0 };
  const trkPaint = () => document.querySelectorAll('[data-trk]').forEach(box => {
    if (!TRK.route || box.dataset.trk !== TRK.route.id) { box.hidden = true; return; }
    box.hidden = false;
    box.className = 'notice mt ' + (TRK.paused || TRK.err ? 'warn' : 'ok');
    const line = TRK.paused ? '<b>Đã tạm dừng gửi vị trí</b> – điều phối không thấy xe đang ở đâu.'
      : TRK.err ? '<b>Chưa gửi được vị trí</b> – ' + esc(TRK.err)
        : '<b>Đang gửi vị trí cho điều phối</b>' + (TRK.at ? ' · gần nhất ' + esc(TRK.at) : ' · đang lấy vị trí…') + (TRK.km != null ? ' · đã đi <b>' + U.num(TRK.km, 1) + ' km</b>' : '');
    box.innerHTML = `${I('pin')}<div style="flex:1">${line}<div class="small">Giữ màn hình này mở trong lúc chạy xe để vị trí được gửi liên tục.</div></div><button type="button" class="btn sm" data-trk-t>${TRK.paused ? 'Tiếp tục' : 'Tạm dừng'}</button>`;
    box.querySelector('[data-trk-t]').onclick = () => { TRK.paused = !TRK.paused; TRK.err = ''; if (TRK.paused) trkOff(); else trkOn(); trkPaint(); };
  });
  const trkLock = () => { if (!TRK.route || TRK.paused || !navigator.wakeLock || document.visibilityState !== 'visible') return; navigator.wakeLock.request('screen').then(l => { TRK.lock = l; }).catch(() => {}); };
  const trkSend = pos => {
    if (!TRK.route || TRK.paused) return;
    const c = pos.coords, now = Date.now();
    if (c.accuracy > 150 && TRK.n) return; // tín hiệu kém – chờ điểm tốt hơn (điểm đầu vẫn gửi để điều phối thấy xe)
    if (now - TRK.sentAt < 60000) return;
    TRK.sentAt = now;
    const id = TRK.route.id;
    Store.act('DeliveryEvent/TrackPosition', { form: { RouteId: id, Latitude: c.latitude.toFixed(6), Longitude: c.longitude.toFixed(6) }, quiet: true }).then(r => {
      if (!TRK.route || TRK.route.id !== id) return;
      if (r.ok) { TRK.err = ''; TRK.n++; TRK.km = r.data.distanceKm; TRK.at = hhmm(r.data.lastAt); }
      else if (/đang giao|không phải|không tìm thấy/i.test(r.message || '')) { trkStop(); return; } // chuyến đã xong / không còn của mình
      else TRK.err = r.message || 'mất kết nối, sẽ thử lại';
      trkPaint();
    });
  };
  function trkOn() {
    if (TRK.watch != null || !navigator.geolocation) { if (!navigator.geolocation) { TRK.err = 'máy không hỗ trợ định vị'; } return; }
    TRK.watch = navigator.geolocation.watchPosition(trkSend, e => { TRK.err = e.code === 1 ? 'chưa cho phép ứng dụng dùng vị trí – bật quyền Vị trí trong cài đặt trình duyệt' : 'chưa lấy được vị trí (bật định vị, ra chỗ thoáng)'; trkPaint(); },
      { enableHighAccuracy: true, maximumAge: 15000, timeout: 30000 });
    trkLock();
  }
  function trkOff() { if (TRK.watch != null) { navigator.geolocation.clearWatch(TRK.watch); TRK.watch = null; } if (TRK.lock) { TRK.lock.release().catch(() => {}); TRK.lock = null; } }
  function trkStop() { trkOff(); TRK.route = null; TRK.km = null; TRK.at = ''; TRK.err = ''; TRK.n = 0; TRK.sentAt = 0; trkPaint(); }
  /** Màn Chuyến của tôi gọi sau mỗi lần tải: có chuyến hôm nay Đang giao → bật gửi vị trí; hết → tắt. */
  function trkSync(routes, isToday) {
    TRK.checked = Date.now();
    const r = isToday ? (routes || []).find(x => x.status === 'InTransit') : null;
    if (!r) { if (isToday) trkStop(); return; }
    if (!TRK.route || TRK.route.id !== r.id) { trkStop(); TRK.route = { id: r.id, no: r.routeNo }; }
    if (!TRK.paused) trkOn();
    trkPaint();
  }
  document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'visible') { trkLock(); if (TRK.route && !TRK.paused) { TRK.sentAt = 0; } } });
  // Tài xế mở màn khác (Trang chủ, Việc…) vẫn gửi: mỗi lần đổi màn, quá 5 phút chưa kiểm thì hỏi lại chuyến của tôi hôm nay.
  const trkAuto = () => {
    try {
      if (Date.now() - TRK.checked < 300000 || !Store.perm || Store.perm('log-my-trip').access !== true) return;
      TRK.checked = Date.now();
      const d = U.day(new Date());
      Store.query('DeliveryRoute/GetMyTrack', { date: d }).then(x => { if (x.ok) trkSync((x.data && x.data.listRoute) || [], true); });
    } catch (e) { /* chưa đăng nhập */ }
  };
  window.addEventListener('hashchange', trkAuto);
  setTimeout(trkAuto, 4000);

  const geo = () => new Promise(res => { if (!navigator.geolocation) return res({}); navigator.geolocation.getCurrentPosition(p => res({ Latitude: p.coords.latitude.toFixed(6), Longitude: p.coords.longitude.toFixed(6) }), () => res({}), { timeout: 6000, maximumAge: 60000 }); });
  // GH-1.2: Giao hàng hôm nay / Chuyến của tôi / Sổ giao hàng (log-today.js) dùng lại hộp bàn giao + sổ giao nhận + bản đồ.
  /** GH-2 (D-198 f): xem ảnh phiếu giao ngay trên màn (không tải tệp) – nút Tải về khi cần lưu. */
  const photo = id => {
    UI.modal({ title: 'Ảnh phiếu giao', size: 'md', body: '<div class="ltd-ph"><div class="muted small">Đang tải ảnh…</div></div>',
      foot: '<button class="btn" data-close>Đóng</button><button class="btn" id="phDl">Tải về</button>',
      onMount: m => {
        m.querySelector('#phDl').onclick = () => Store.download('DocumentFile/Download', { id });
        Store.blob('DocumentFile/Download', { id }).then(b => {
          const box = m.querySelector('.ltd-ph'); if (!box) return;
          if (!b) { box.innerHTML = '<div class="muted">Không mở được ảnh – bấm Tải về.</div>'; return; }
          const img = document.createElement('img'); img.alt = 'Ảnh phiếu giao'; img.style.cssText = 'max-width:100%;max-height:70vh;display:block;margin:0 auto;border-radius:8px';
          img.src = URL.createObjectURL(b); box.replaceChildren(img);
        });
      } });
  };
  // GV-1.8 (D-213 h, i): hộp "Bàn giao" cũ (điền sẵn thu đủ khay, ảnh không bắt buộc) thay bằng hộp Giao suất của Chuyến của tôi (log-trip.js).
  APP.logTrack = { handover: (id, re) => APP.gvTrip && APP.gvTrip.give(id, re), podBook: (b, d) => podBook(b, d), mapTab: (b, d) => mapTab(b, d), fuelTab: b => fuelTab(b), geo: () => geo(), photo, track: (routes, isToday) => trkSync(routes, isToday) }; // DRV-TRACK-1: tự gửi vị trí khi chuyến Đang giao

})();

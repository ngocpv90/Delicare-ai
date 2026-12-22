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
  function mapTab(body, day) {
    Store.query('DeliveryEvent/GetVehiclePositions', { DeliveryDate: day }).then(x => {
      if (!body.isConnected) return;
      if (!x.ok) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được vị trí xe')}</div>`; return; }
      const latest = (x.data && x.data.listLatest) || [];
      body.innerHTML = `<div class="card panel"><div class="panel-head"><div><div class="panel-title">Vị trí xe</div><div class="panel-desc">Theo sự kiện có tọa độ (đến điểm, giao thất bại, tài xế gửi vị trí) – không phải định vị liên tục.</div></div></div>
        ${latest.length ? `<div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Chuyến</th><th>Xe</th><th>Tài xế</th><th>Sự kiện gần nhất</th><th>Lúc</th><th>Tọa độ</th></tr></thead><tbody>${latest.map(e => `<tr><td><b>${esc(e.routeNumber || '')}</b></td><td>${esc(e.vehiclePlate || '')}</td><td>${esc(e.driverName || '')}</td><td>${esc(e.eventTypeName || e.eventType || '')}${e.stopSequenceNo ? ' · điểm #' + e.stopSequenceNo : ''}</td><td>${hhmm(e.eventAt)}</td><td><a target="_blank" rel="noopener" href="https://www.google.com/maps?q=${e.latitude},${e.longitude}">${U.num(e.latitude, 5)}, ${U.num(e.longitude, 5)}</a></td></tr>`).join('')}</tbody></table></div>` : '<div class="empty">Chưa có chuyến nào ghi tọa độ trong ngày.</div>'}</div>`;
    });
  }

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
  APP.logTrack = { handover: (id, re) => APP.gvTrip && APP.gvTrip.give(id, re), podBook: (b, d) => podBook(b, d), mapTab: (b, d) => mapTab(b, d), geo: () => geo(), photo };

})();

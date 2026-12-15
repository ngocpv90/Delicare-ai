/* Tiện ích giao hàng dùng chung (APP.logTrack) cho log-today.js: hộp "Bàn giao" của tài xế (DeliveryStop/GetHandover + Deliver – số suất, người nhận,
 * nhiệt độ, khay để lại, thu khay kỳ trước, ảnh bàn giao GH-2.2), sổ giao nhận một ngày (GetPodBook), bản đồ vị trí xe (DeliveryEvent/GetVehiclePositions), lấy tọa độ.
 * GH-2.3 (D-198 l): đã bỏ màn cũ "Theo dõi giao hàng" (log-execution), chế độ tài xế driver(), "Khay hộp theo khách" (log-packaging-ledger) – thay bằng
 * Giao hàng hôm nay / Chuyến của tôi / Sổ giao hàng › Khay hộp (log-today.js). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const hhmm = v => String(v || '').slice(11, 16);
  const ref = n => (Store.refList ? Store.refList(n) : []) || [];
  const pkName = c => (ref('PackagingType').find(x => x.code === c) || {}).name || c || '';
  const TABLES = ['DeliveryRoute', 'DeliveryOrder', 'DeliveryStop', 'DeliveryEvent', 'ProofOfDeliverie', 'ContainerReturn', 'PackagingLedger'];

  function podBook(body, day) {
    Store.query('DeliveryRoute/GetPodBook', { from: day, to: day }).then(x => {
      if (!body.isConnected) return;
      if (!x.ok) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được sổ giao nhận')}</div>`; return; }
      const rows = x.data || [];
      body.innerHTML = `<div class="card panel"><div class="panel-head"><div><div class="panel-title">Sổ giao nhận ${U.date(day)}</div><div class="panel-desc">Ghi khi tài xế bấm "Bàn giao" tại điểm – chỉ xem, in phiếu giao nhận.</div></div></div>
        ${rows.length ? `<div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Lúc nhận</th><th>Chuyến</th><th>Đơn giao</th><th>Khách · điểm</th><th class="num">Giao</th><th class="num">Nhận</th><th class="num">Trả lại</th><th>Người nhận</th><th class="num">°C</th><th></th></tr></thead><tbody>${rows.map(r => `<tr><td>${hhmm(r.receivedAt)}</td><td>${esc(r.routeNo || '')}</td><td>${esc(r.deliveryNumber || '')}</td><td><b>${esc(r.customerName || '')}</b>${r.locationName ? '<br><span class="small muted">' + esc(r.locationName) + '</span>' : ''}</td><td class="num">${U.num(r.delivered)}</td><td class="num">${U.num(r.accepted)}</td><td class="num ${r.rejected > 0 ? 'bad' : ''}">${U.num(r.rejected)}</td><td>${esc(r.receiverName || '')}</td><td class="num">${r.temperature == null ? '–' : U.num(r.temperature, 1)}</td><td><button class="btn xs" data-pp="${r.id}">${I('print')} In</button></td></tr>`).join('')}</tbody></table></div>` : '<div class="empty">Chưa có xác nhận giao trong ngày.</div>'}</div>`;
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
  APP.logTrack = { handover: (id, re) => handover(id, re), podBook: (b, d) => podBook(b, d), mapTab: (b, d) => mapTab(b, d), geo: () => geo(), photo };
  function handover(stopId, re) {
    Store.query('DeliveryStop/GetHandover', { id: stopId }).then(x => {
      if (!x.ok) return UI.toast(esc(x.message || 'Không tải được dữ liệu bàn giao'), 'err');
      const h = x.data || {}, trays = h.listTray || [];
      UI.modal({ title: 'Bàn giao – ' + esc(h.customerName || ''), sub: esc(h.locationName || ''), size: 'md',
        body: `<div class="form-grid"><div class="field"><label>Số suất giao *</label><input class="input" type="number" min="0" id="hvD" value="${h.plannedMeals || 0}"></div><div class="field"><label>Khách nhận *</label><input class="input" type="number" min="0" id="hvA" value="${h.plannedMeals || 0}"></div>
          <div class="field"><label>Người nhận *</label><input class="input" id="hvN" value="${esc(h.contactName || '')}" maxlength="500"></div><div class="field"><label>Điện thoại</label><input class="input" id="hvP" value="${esc(h.contactPhone || '')}" maxlength="100"></div>
          <div class="field"><label>Nhiệt độ lúc giao (°C) *</label><input class="input" type="number" step="0.1" id="hvT"></div><div class="field" id="hvCW" hidden><label>Hành động khắc phục *</label><input class="input" id="hvC" maxlength="500" placeholder="Dưới ${U.num(h.tempMinC || 60)} °C – ghi việc đã làm (hâm lại, báo bếp…)"></div><div class="field"><label>Khay / hộp để lại</label><input class="input" type="number" min="0" step="1" id="hvK" value="${Math.round((h.plannedMeals || 0) * (h.packagingUnitsPerMeal || 0))}"><div class="small muted">Điền sẵn = suất × định mức; sửa theo số thực để lại</div></div><div class="field"><label>Ghi chú</label><input class="input" id="hvR" maxlength="2000"></div><div class="field"><label>Ảnh phiếu giao / suất ăn tại điểm</label><input class="input" type="file" accept="image/*" capture="environment" id="hvF"><div class="small muted">Không bắt buộc – ảnh hiện ở Sổ giao hàng › Giao nhận và trang chuyến</div></div><div class="field" id="hvRjW" hidden><label>Lý do khách không nhận *</label><select class="select" id="hvRj"><option value="">— Chọn lý do —</option>${ref('ComplaintCategory').map(z => `<option value="${esc(z.code)}">${esc(z.name || z.code)}</option>`).join('')}</select><div class="small muted">Hệ thống tự lập phản ánh theo lý do này</div></div></div>
          <div class="panel-title mt">Thu khay kỳ trước</div><div class="small muted mb">Số điền sẵn = khay còn ở khách. Sửa theo số thực thu; ghi số hỏng nếu có. Để 0 khi không thu.</div>
          ${trays.length ? `<table class="table dc-table"><thead><tr><th>Loại</th><th class="num">Còn ở khách</th><th class="num">Thu về</th><th class="num">Trong đó hỏng</th></tr></thead><tbody>${trays.map((t, i) => `<tr><td>${esc(t.label || t.packagingType)}</td><td class="num">${U.num(t.atCustomer)}</td><td class="num"><input class="input" style="width:80px" type="number" min="0" max="${t.atCustomer}" data-rq="${i}" value="${t.atCustomer}"></td><td class="num"><input class="input" style="width:80px" type="number" min="0" data-dq="${i}" value="0"></td></tr>`).join('')}</tbody></table>` : '<div class="small muted">Khách không còn khay nào cần thu.</div>'}`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="hvGo">Ghi bàn giao</button>',
        onMount: (m, close) => { const rjw = () => { m.querySelector('#hvRjW').hidden = !(Number(m.querySelector('#hvA').value) < Number(m.querySelector('#hvD').value)); }; m.querySelector('#hvA').oninput = m.querySelector('#hvD').oninput = rjw;
          const low = () => { const t = m.querySelector('#hvT').value; return t !== '' && Number(t) < (h.tempMinC || 60); }; m.querySelector('#hvT').oninput = () => { m.querySelector('#hvCW').hidden = !low(); }; m.querySelector('#hvGo').onclick = () => {
          const v = id => m.querySelector('#' + id).value, dq = Number(v('hvD')), aq = Number(v('hvA')), rn = v('hvN').trim(), t = v('hvT');
          if (!rn) return UI.toast('Nhập người nhận', 'err'); if (!(dq >= 0) || !(aq >= 0) || aq > dq) return UI.toast('Số khách nhận phải từ 0 đến số suất giao', 'err');
          if (aq < dq && !v('hvRj')) return UI.toast('Chọn lý do khách không nhận đủ suất', 'err');
          if (low() && !v('hvC').trim()) return UI.toast('Nhiệt độ dưới ngưỡng – ghi hành động khắc phục', 'err');
          const kq = v('hvK'); if (kq !== '' && !(Number(kq) >= 0)) return UI.toast('Số khay / hộp để lại phải ≥ 0', 'err');
          const form = { Id: stopId, DeliveredQuantity: dq, AcceptedQuantity: aq, ReceiverName: rn, ReceiverPhone: v('hvP'), Remark: v('hvR'), TemperatureC: t === '' ? '' : Number(t), RejectReasonCode: aq < dq ? v('hvRj') : '', CorrectiveAction: low() ? v('hvC').trim() : '', PackagingQuantity: kq === '' ? '' : Number(kq) };
          let bad = '', k = 0;
          trays.forEach((tr, i) => { const rq = Number(m.querySelector(`[data-rq="${i}"]`).value) || 0, dm = Number(m.querySelector(`[data-dq="${i}"]`).value) || 0; if (rq < 0 || dm < 0 || dm > rq) bad = 'Số hỏng phải từ 0 đến số thu về'; if (rq > tr.atCustomer) bad = `Thu ${rq} vượt số còn ở khách (${tr.atCustomer})`; if (rq > 0) { form[`ListReturn[${k}].PackagingType`] = tr.packagingType; form[`ListReturn[${k}].ReturnedQty`] = rq; form[`ListReturn[${k}].DamagedQty`] = dm; k++; } });
          if (bad) return UI.toast(bad, 'err');
          // GH-2.2 (D-198 f): ảnh (không bắt buộc) tải lên kho tài liệu của đơn giao trước → PhotoUrl của biên nhận giao hàng.
          const file = (m.querySelector('#hvF').files || [])[0], go = m.querySelector('#hvGo');
          const deliver = photo => Store.act('DeliveryStop/Deliver', { form: Object.assign(form, photo ? { PhotoUrl: photo } : {}), tables: TABLES }).then(r => { go.disabled = false; if (!r.ok) return; close(); UI.toast(esc(r.res && r.res.responseMessage || 'Đã bàn giao'), 'ok'); re(); });
          go.disabled = true;
          if (!file || !h.deliveryOrderId) return deliver(null);
          const fd = new FormData(); fd.append('File', file); fd.append('Category', 'photo'); fd.append('Resource', 'DeliveryOrder'); fd.append('RecordId', h.deliveryOrderId);
          Store.act('DocumentFile/Upload', { json: fd, quiet: true }).then(u => {
            if (!u.ok || !u.data || !u.data.id) { go.disabled = false; return UI.toast(esc(u.message || 'Không tải được ảnh – bỏ chọn ảnh để bàn giao không ảnh'), 'err'); }
            deliver('api/DocumentFile/Download?id=' + u.data.id);
          });
        }; } });
    });
  }

})();

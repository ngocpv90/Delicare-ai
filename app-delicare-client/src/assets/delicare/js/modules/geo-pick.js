/* ORG-LOC-1 (D-159 e): đặt vị trí Điểm chấm công.
 * - window.DCGEO: hàm thuần (không đụng DOM – test bằng node tools/ui-check/geo-parse.test.mjs):
 *   parse(text)  → { lat, lng } | { error } | null (trống). Nhận "21.0285, 105.8542", "21.0285 105.8542", link Google Maps có @lat,lng · q= / query= / ll= /
 *                  destination= / center= · !3dLAT!4dLNG; link rút gọn maps.app.goo.gl / goo.gl → báo cách lấy tọa độ.
 *   inVN(lat, lng), distance(lat1, lng1, lat2, lng2) (m, haversine), mapsUrl(lat, lng).
 * - APP.geoPickDialog(point, onSaved): hộp "Đặt vị trí" – Cách 1 lấy vị trí thiết bị (navigator.geolocation, độ chính xác cao, chờ ≤ 15 s, sai số ± m,
 *   > 50 m chặn Lưu), Cách 2 dán tọa độ / link; bán kính 50 · 100 · 150 · 200 · Khác (20 – 1.000 m); Mở Google Maps; Lưu → AttendanceQr/SavePoint.
 */
(function (root) {
  const MAX_ACC = 50, RMIN = 20, RMAX = 1000;
  const num = s => { const v = Number(String(s).trim()); return Number.isFinite(v) ? v : NaN; };
  const ok = (lat, lng) => Number.isFinite(lat) && Number.isFinite(lng) && Math.abs(lat) <= 90 && Math.abs(lng) <= 180;
  const pair = (a, b) => { const lat = num(a), lng = num(b); return ok(lat, lng) ? { lat: Math.round(lat * 1e7) / 1e7, lng: Math.round(lng * 1e7) / 1e7 } : null; };
  const D = '(-?\\d{1,3}(?:\\.\\d+)?)';
  const GEO = {
    MAX_ACC, RMIN, RMAX,
    parse(text) {
      const t = String(text || '').trim();
      if (!t) return null;
      let s = t; try { s = decodeURIComponent(t); } catch (e) { /* giữ nguyên */ }
      if (/^https?:\/\//i.test(s) || /maps\.|goo\.gl/i.test(s)) {
        if (/(maps\.app\.goo\.gl|goo\.gl\/maps|g\.co\/kgs)/i.test(s)) return { error: 'Link rút gọn không chứa tọa độ – mở link trên Google Maps, bấm giữ đúng điểm để hiện tọa độ, chép tọa độ đó rồi dán vào đây' };
        const pats = [new RegExp('!3d' + D + '!4d' + D), new RegExp('[?&](?:q|query|ll|destination|center|daddr)=(?:loc:)?' + D + '\\s*,\\s*' + D), new RegExp('@' + D + ',' + D), new RegExp('/place/' + D + ',\\s*' + D)];
        for (const re of pats) { const m = s.match(re); if (m) { const p = pair(m[1], m[2]); if (p) return p; } }
        return { error: 'Không thấy tọa độ trong link – dùng link có dạng …@21.0285,105.8542… hoặc dán thẳng tọa độ' };
      }
      const m = s.match(new RegExp('^\\(?\\s*' + D + '\\s*[,; ]\\s*' + D + '\\s*\\)?$'));
      if (!m) return { error: 'Chưa đúng dạng tọa độ – vd 21.0285, 105.8542 (vĩ độ trước, kinh độ sau, dấu chấm thập phân)' };
      const p = pair(m[1], m[2]);
      return p || { error: 'Tọa độ không hợp lệ (vĩ độ −90 … 90, kinh độ −180 … 180)' };
    },
    // Khung lãnh thổ VN gồm Hoàng Sa, Trường Sa – khớp máy chủ (AttendanceQrMessages.InVietnam).
    inVN: (lat, lng) => lat >= 8 && lat <= 23.5 && lng >= 102 && lng <= 117.5,
    distance(lat1, lng1, lat2, lng2) {
      const R = 6371000, r = x => x * Math.PI / 180, dp = r(lat2 - lat1), dl = r(lng2 - lng1);
      const a = Math.sin(dp / 2) ** 2 + Math.cos(r(lat1)) * Math.cos(r(lat2)) * Math.sin(dl / 2) ** 2;
      return 2 * R * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
    },
    mapsUrl: (lat, lng) => `https://www.google.com/maps?q=${lat},${lng}`,
    fmt: v => (v === null || v === undefined || v === '' ? '' : String(Math.round(Number(v) * 1e5) / 1e5)),
  };
  root.DCGEO = GEO;

  if (typeof APP === 'undefined' || typeof UI === 'undefined') return; // node test chỉ cần DCGEO
  const U = UTIL, esc = U.esc;
  const RADII = [50, 100, 150, 200];
  // Sơ đồ nhỏ: vòng bán kính (xanh) + vòng sai số (cam, khi lấy từ thiết bị sai số lớn) – tỉ lệ tương đối, không nhúng bản đồ ngoài.
  const mini = (radius, acc) => {
    const big = Math.max(radius, acc || 0) || 100, sc = 54 / big, r = Math.max(8, radius * sc), a = acc ? Math.max(10, acc * sc) : 0;
    return `<svg viewBox="0 0 500 160" aria-label="Sơ đồ bán kính"><path d="M0 110 L500 90" stroke="#fff" stroke-width="12"/><circle cx="250" cy="85" r="${r}" fill="rgba(79,107,31,.12)" stroke="#4F6B1F" stroke-dasharray="5 4"/>${a && acc > radius ? `<circle cx="250" cy="85" r="${a}" fill="rgba(181,89,15,.08)" stroke="#B5590F" stroke-dasharray="2 4"/>` : ''}<circle cx="250" cy="85" r="6" fill="#4F6B1F" stroke="#fff" stroke-width="3"/><text x="250" y="${Math.max(16, 85 - r - 8)}" text-anchor="middle" font-size="12" fill="#1C2414">${radius} m</text></svg>`;
  };

  /* KH-TEST-1.3 (D-199 h – T9): opt.onPick({ lat, lng }) → dùng cho ô Vị trí của form điểm giao: không có bán kính, không gọi AttendanceQr/SavePoint,
   * "Dùng vị trí này" trả tọa độ cho form (form lưu cùng điểm giao). Không áp bán kính chấm công. */
  APP.geoPickDialog = (pt, onSaved, opt) => {
    const pick = opt && opt.onPick;
    const st = { cand: null, src: null, acc: null, at: null, radius: Number(pt.radiusSet || pt.radiusMeters) || 100, busy: false };
    if (pt.latitude !== null && pt.latitude !== undefined && pt.longitude !== null && pt.longitude !== undefined) st.cand = { lat: Number(pt.latitude), lng: Number(pt.longitude) }, st.src = 'OLD';
    const custom = !RADII.includes(st.radius);
    UI.modal({
      title: 'Đặt vị trí – ' + esc(pt.name || pt.code || ''), sub: esc([pt.organizationUnitName, pt.code].filter(Boolean).join(' · ')), size: 'md',
      body: `<div class="gp">
        <label class="gp-l">Cách 1 – Đứng tại ${pick ? "điểm giao" : "cổng"}, lấy vị trí của thiết bị</label>
        <div class="gp-box"><button class="btn primary gp-big" data-gp-get>📍 Lấy vị trí hiện tại</button><div data-gp-acc></div><div class="gp-mini" data-gp-mini></div>
          <div class="small mt"><a href="#" target="_blank" rel="noopener" data-gp-map>Mở Google Maps để kiểm tra</a></div></div>
        <div class="gp-or">hoặc</div>
        <label class="gp-l" for="gpPaste">Cách 2 – Dán tọa độ hoặc link Google Maps</label>
        <input class="input" id="gpPaste" inputmode="url" autocomplete="off" placeholder="vd 20.97154, 105.77702 hoặc https://maps.google.com/…@20.97,105.77…">
        <div class="small" data-gp-pmsg></div>
        ${pick && opt.locationId ? '<div data-gp-gps></div>' : ''}
        ${pick ? '' : `<label class="gp-l">Bán kính cho phép</label>
        <div class="chips gp-rad">${RADII.map(r => `<button type="button" class="chip ${!custom && st.radius === r ? 'active' : ''}" data-gp-r="${r}">${r} m</button>`).join('')}<button type="button" class="chip ${custom ? 'active' : ''}" data-gp-r="x">Khác…</button>
          <input class="input gp-rx" type="number" min="${RMIN}" max="${RMAX}" step="10" inputmode="numeric" data-gp-rx value="${custom ? st.radius : ''}" placeholder="20 – 1.000" style="${custom ? '' : 'display:none'}"></div>
        <div class="small muted mt">Bếp có tường bao: 50 – 100 m. Khu rộng / nhiều cổng: 150 – 200 m.</div>`}</div>`,
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" data-gp-save disabled>${pick ? 'Dùng vị trí này' : 'Lưu vị trí'}</button>`,
      onMount: (m, close) => {
        const ov = m.closest('.modal'); if (ov) ov.classList.add('gp-modal');
        // GV-1.7 / GAP-GV-03 (D-213 p2): Cách 3 – tọa độ từ GPS các lần giao trước ở điểm này (người dùng bấm dùng mới ghi).
        const gpsBox = m.querySelector('[data-gp-gps]');
        if (gpsBox) Store.query('CustomerDeliveryLocation/GetGpsSuggest', { id: opt.locationId }).then(x => {
          const g = x.ok && x.data; if (!gpsBox.isConnected || !g || g.latitude == null) return;
          gpsBox.innerHTML = `<div class="gp-or">hoặc</div><label class="gp-l">Cách 3 – Theo GPS các lần giao trước</label><div class="gp-box"><div class="small">${GEO.fmt(g.latitude)}, ${GEO.fmt(g.longitude)} · ${g.count} lần giao${g.lastAt ? ', gần nhất ' + esc(UTIL.date(g.lastAt)) : ''}${g.distanceMeters != null ? ` · cách vị trí đang lưu ${Math.round(g.distanceMeters)} m` : ''}</div><button type="button" class="btn sm mt" data-gp-use>Dùng vị trí này</button></div>`;
          gpsBox.querySelector('[data-gp-use]').onclick = () => { opt.onPick({ lat: Number(g.latitude), lng: Number(g.longitude) }); close(); };
        });
        const $ = s => m.querySelector(s), accBox = $('[data-gp-acc]'), save = m.querySelector('[data-gp-save]') || ov.querySelector('[data-gp-save]');
        const time = d => String(d.getHours()).padStart(2, '0') + ':' + String(d.getMinutes()).padStart(2, '0');
        const weak = () => st.src === 'DEVICE' && (st.acc === null || st.acc > MAX_ACC);
        const radOk = () => !!pick || (Number.isFinite(st.radius) && st.radius >= RMIN && st.radius <= RMAX);
        const draw = () => {
          const c = st.cand;
          $('[data-gp-mini]').innerHTML = c ? mini(radOk() ? st.radius : 100, st.src === 'DEVICE' ? st.acc : 0) : '';
          const a = $('[data-gp-map]'); a.style.display = c ? '' : 'none'; if (c) a.href = GEO.mapsUrl(c.lat, c.lng);
          if (st.src === 'DEVICE' && c) accBox.innerHTML = weak()
            ? `<div class="gp-acc warn">⚠ Đã lấy: ${GEO.fmt(c.lat)}, ${GEO.fmt(c.lng)} · sai số ± ${Math.round(st.acc)} m – máy tính lấy vị trí theo mạng, không chính xác. Hãy mở màn này trên <b>điện thoại</b> đứng ngay tại cổng rồi lấy lại, hoặc dùng Cách 2.</div>`
            : `<div class="gp-acc ok">✓ Đã lấy: ${GEO.fmt(c.lat)}, ${GEO.fmt(c.lng)} · sai số ± ${Math.round(st.acc)} m · lúc ${time(st.at)}</div>`;
          else if (st.src === 'OLD' && c) accBox.innerHTML = `<div class="gp-acc">Vị trí đang lưu: ${GEO.fmt(c.lat)}, ${GEO.fmt(c.lng)}</div>`;
          save.disabled = st.busy || !c || weak() || !radOk() || (st.src === 'OLD' && (pick || Number(pt.radiusSet || 0) === st.radius));
          save.title = weak() ? 'Sai số > 50 m – không lưu được vị trí này' : !radOk() ? 'Bán kính 20 – 1.000 m' : '';
        };
        $('[data-gp-get]').onclick = () => {
          if (!window.isSecureContext || !navigator.geolocation) { accBox.innerHTML = '<div class="gp-acc warn">Trình duyệt chỉ cho lấy vị trí khi mở bằng địa chỉ <b>https</b> (hoặc localhost). Mở hệ thống bằng địa chỉ https, hoặc dùng Cách 2 – dán tọa độ.</div>'; return; }
          const b = $('[data-gp-get]'); b.disabled = true; b.textContent = 'Đang lấy vị trí… (tối đa 15 giây)';
          navigator.geolocation.getCurrentPosition(p => {
            b.disabled = false; b.textContent = '📍 Lấy lại vị trí';
            st.cand = { lat: Math.round(p.coords.latitude * 1e7) / 1e7, lng: Math.round(p.coords.longitude * 1e7) / 1e7 }; st.src = 'DEVICE'; st.acc = p.coords.accuracy; st.at = new Date();
            if (!GEO.inVN(st.cand.lat, st.cand.lng)) { st.cand = null; st.src = null; accBox.innerHTML = '<div class="gp-acc warn">Vị trí thiết bị nằm ngoài lãnh thổ Việt Nam – kiểm tra lại định vị của máy.</div>'; }
            $('#gpPaste').value = ''; $('[data-gp-pmsg]').textContent = ''; draw();
          }, e => {
            b.disabled = false; b.textContent = '📍 Lấy vị trí hiện tại';
            accBox.innerHTML = `<div class="gp-acc warn">${e.code === 1 ? 'Trình duyệt đang chặn quyền vị trí – bấm biểu tượng ổ khóa cạnh địa chỉ web → cho phép Vị trí, rồi thử lại.' : e.code === 3 ? 'Quá 15 giây chưa lấy được vị trí – ra chỗ thoáng (gần cổng, ngoài trời) rồi thử lại.' : 'Không xác định được vị trí – bật Định vị / GPS của máy rồi thử lại.'}</div>`;
          }, { enableHighAccuracy: true, timeout: 15000, maximumAge: 0 });
        };
        $('#gpPaste').oninput = e => {
          const r = GEO.parse(e.target.value), msg = $('[data-gp-pmsg]');
          if (!r) { msg.textContent = ''; return; }
          if (r.error) { msg.innerHTML = `<span class="bad">${esc(r.error)}</span>`; return; }
          if (!GEO.inVN(r.lat, r.lng)) { msg.innerHTML = '<span class="bad">Tọa độ nằm ngoài lãnh thổ Việt Nam – kiểm tra lại (vĩ độ trước, kinh độ sau).</span>'; return; }
          msg.innerHTML = `<span class="good">→ ${GEO.fmt(r.lat)}, ${GEO.fmt(r.lng)}</span>`;
          st.cand = r; st.src = 'PASTE'; st.acc = null; accBox.innerHTML = ''; draw();
        };
        m.querySelectorAll('[data-gp-r]').forEach(b => b.onclick = () => {
          m.querySelectorAll('[data-gp-r]').forEach(x => x.classList.toggle('active', x === b));
          const rx = $('[data-gp-rx]');
          if (b.dataset.gpR === 'x') { rx.style.display = ''; rx.focus(); st.radius = Number(rx.value) || NaN; } else { rx.style.display = 'none'; st.radius = Number(b.dataset.gpR); }
          draw();
        });
        const rxi = $('[data-gp-rx]'); if (rxi) rxi.oninput = e => { st.radius = Number(e.target.value) || NaN; draw(); };
        save.onclick = () => {
          if (save.disabled) return;
          if (pick) { pick({ lat: st.cand.lat, lng: st.cand.lng, src: st.src }); close(); return; }
          st.busy = true; draw();
          const body = { id: pt.id, radiusMeters: st.radius };
          if (st.src !== 'OLD') Object.assign(body, { latitude: st.cand.lat, longitude: st.cand.lng, locationSource: st.src, accuracyMeters: st.src === 'DEVICE' ? Math.round(st.acc) : null });
          Store.act('AttendanceQr/SavePoint', { json: body, tables: ['KitchenWorkstation'] }).then(r => {
            st.busy = false; draw();
            if (!r.ok) return;
            UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lưu vị trí'), 'ok'); close(); onSaved && onSaved();
          });
        };
        draw();
      },
    });
  };
  // Ô Vị trí của form điểm giao (core/ui.js UI.form): mở hộp Đặt vị trí, ghi tọa độ vào 2 ô ẩn của form.
  if (typeof document !== 'undefined') document.addEventListener('click', e => {
    const b = e.target.closest && e.target.closest('[data-geo-loc], [data-geo-clr]'); if (!b) return;
    const box = b.closest('.geo-loc'), la = box.querySelector('#f_Latitude'), lo = box.querySelector('#f_Longitude'), v = box.querySelector('[data-geo-v]'), clr = box.querySelector('[data-geo-clr]');
    const set = (a, o) => { la.value = a ?? ''; lo.value = o ?? ''; v.textContent = a != null && a !== '' ? GEO.fmt(a) + ', ' + GEO.fmt(o) : 'chưa đặt'; clr.classList.toggle('hide', a == null || a === ''); };
    if (b.dataset.geoClr !== undefined) { set(null, null); return; }
    const nm = (b.closest('.modal-content') || document).querySelector('#f_Name');
    APP.geoPickDialog({ name: (nm && nm.value) || 'Điểm giao', latitude: la.value === '' ? null : la.value, longitude: lo.value === '' ? null : lo.value }, null, { onPick: p => set(p.lat, p.lng), locationId: box.dataset.geoId || null });
  });
})(typeof window !== 'undefined' ? window : globalThis);

/* LOT-TAG-1 (D-152 c–g): tem lô QR + quét tem.
 * - APP.lotLabels(lots): hộp "In tem lô" – mỗi lô 1 dòng, số tem = số kiện (mặc định 1, sửa được), MaterialLot/PrintLabels → PDF 50 × 30 mm cho máy in nhiệt.
 *   QR chứa link <địa chỉ web>/l/<mã lô>; điện thoại quét → mở trang lô (index.html chuyển /l/<mã> → #/quan-tri/l/<mã>, core/app.js tra MaterialLot/GetByCode).
 * - APP.lotScanBox(host, onCode, opt): ô quét – máy quét cầm tay "gõ" mã / link rồi Enter; ô tự giữ con trỏ để quét liên tục.
 * - APP.issueScan(id): quét tem trên phiếu xuất Nháp (MaterialIssue/ScanLot) – đúng lô → xác nhận; lô khác khi còn lô hạn sớm hơn → hỏi lý do
 *   (lô gợi ý hỏng · không tìm thấy · khác); lô hết hạn / tạm giữ / nhầm nguyên liệu → chặn, báo ngay. Ghi sổ từ đây (cảnh báo dòng chưa quét).
 *   LOTX-1 (D-197): quét = lô thực lấy; ô "Số lấy từ lô này" → lấy từ 2 lô thì dòng tự tách; chỉ hỏi lý do khi lệch hạn vượt ngưỡng (khô > 30 ngày, tươi ≥ 1 ngày);
 *   hàng tươi / sơ chế phải quét trước ghi sổ (chưa quét → tách phiếu Nháp mới), hàng khô không quét → "trừ tự động"; sau xuất còn bao dở → In tem bao dở.
 * - APP.lotOpenPackLabels(lots): in tem BAO DỞ (cùng mã lô / QR, "mở ngày dd/mm", không ghi kg).
 * - Phiếu xuất đang quét được nhớ 2 giờ (localStorage) → trang lô mở từ QR điện thoại có nút "Quét vào phiếu xuất …".
 */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const ACTIVE_KEY = 'dc.lotScanIssue', ACTIVE_MS = 2 * 3600 * 1000;
  const REASONS = [['BROKEN', 'Lô gợi ý hỏng / hư bao bì'], ['NOT_FOUND', 'Không tìm thấy lô gợi ý'], ['OTHER', 'Lý do khác']];
  const TABLES = ['MaterialIssue', 'MaterialIssueLine'];

  APP.lotActiveIssue = () => {
    try {
      const a = JSON.parse(localStorage.getItem(ACTIVE_KEY) || 'null');
      return a && a.id && Date.now() - a.at < ACTIVE_MS ? a : null;
    } catch (e) { return null; }
  };
  const setActive = (id, no) => { try { localStorage.setItem(ACTIVE_KEY, JSON.stringify({ id, no, at: Date.now() })); } catch (e) { /* bỏ qua */ } };
  const clearActive = id => { const a = APP.lotActiveIssue(); if (a && a.id === id) try { localStorage.removeItem(ACTIVE_KEY); } catch (e) { /* bỏ qua */ } };

  // ================= Ô quét (KHO-FIX-2.4 – D-222 e: thêm camera, dùng chung mọi nơi gọi) =================
  // Hai cách: "Quét bằng camera" · "Máy quét / gõ mã" – nhớ lựa chọn lần trước (localStorage). Điện thoại / máy tính bảng mặc định camera sau (facingMode environment),
  // máy tính mặc định ô nhập. Quét liên tục: tem giữ trong khung chỉ tính 1 lần; rung nhẹ khi đọc được; đèn pin nếu máy hỗ trợ. Đọc cả link /l/<lô> lẫn mã trần
  // (máy chủ LotCodeRules.Parse). Đóng hộp / đổi tab / ẩn ứng dụng → tắt camera. BarcodeDetector có sẵn thì dùng; không có → jsQR 1.4.0 (Apache-2.0) đóng gói
  // trong ứng dụng (assets/delicare/vendor/jsqr.min.js), chỉ nạp khi mở camera – không gọi mạng ngoài.
  const MODE_KEY = 'dc.scanMode', JSQR_SRC = 'assets/delicare/vendor/jsqr.min.js?v=1.4.0';
  const touch = () => { try { return matchMedia('(pointer:coarse)').matches || /Android|iPhone|iPad|Mobile/i.test(navigator.userAgent); } catch (e) { return false; } };
  const camOk = () => !!(navigator.mediaDevices && navigator.mediaDevices.getUserMedia);
  const modeOf = opt => { if (opt.camera === false || !camOk()) return 'key'; try { const m = localStorage.getItem(MODE_KEY); if (m === 'cam' || m === 'key') return m; } catch (e) { /* bỏ qua */ } return touch() ? 'cam' : 'key'; };
  let jsqrP = null;
  const loadJsQR = () => jsqrP || (jsqrP = new Promise((ok, no) => {
    if (window.jsQR) return ok(window.jsQR);
    const s = document.createElement('script'); s.src = JSQR_SRC; s.async = true;
    s.onload = () => (window.jsQR ? ok(window.jsQR) : no(new Error('jsQR'))); s.onerror = () => { jsqrP = null; no(new Error('jsQR')); };
    document.head.appendChild(s);
  }));
  const detectorP = () => {
    if (!('BarcodeDetector' in window)) return Promise.resolve(null);
    const BD = window.BarcodeDetector;
    return Promise.resolve(BD.getSupportedFormats ? BD.getSupportedFormats() : ['qr_code']).then(f => ((f || []).indexOf('qr_code') >= 0 ? new BD({ formats: ['qr_code'] }) : null), () => null);
  };
  const CAM_ERR = e => {
    const n = e && e.name;
    if (n === 'NotAllowedError' || n === 'SecurityError') return 'Chưa cho phép dùng camera. iPhone: Cài đặt › Safari › Camera › Cho phép (web app đã cài: Cài đặt › tên ứng dụng › Camera). Android: bấm biểu tượng khóa cạnh địa chỉ › Quyền › Camera › Cho phép. Rồi bấm Thử lại.';
    if (n === 'NotFoundError' || n === 'OverconstrainedError' || n === 'DevicesNotFoundError') return 'Máy không có camera dùng được.';
    if (n === 'NotReadableError' || n === 'TrackStartError' || n === 'AbortError') return 'Camera đang được ứng dụng khác dùng – đóng ứng dụng đó rồi bấm Thử lại.';
    return 'Không mở được camera của máy.';
  };
  if (!document.getElementById('ltCamStyle')) {
    const s = document.createElement('style'); s.id = 'ltCamStyle';
    s.textContent = `.lt-seg{display:inline-flex;border:1px solid var(--line,#E8ECE5);border-radius:10px;overflow:hidden;margin-bottom:8px;max-width:100%}.lt-seg button{border:0;background:#fff;padding:7px 13px;min-height:40px;font-size:13px;color:#59665D}.lt-seg button.on{background:#EFF5E5;color:var(--net-green-t,#3F5A17);font-weight:700}
.lt-cam{position:relative;background:#1B2429;border-radius:14px;height:min(290px,38vh);overflow:hidden;display:grid;place-items:center;color:#fff;text-align:center;margin-bottom:8px}.lt-cam video{position:absolute;inset:0;width:100%;height:100%;object-fit:cover}
.lt-cam .fr{position:relative;width:min(190px,60%);aspect-ratio:1;max-height:78%;border-radius:16px;border:3px solid rgba(255,255,255,.9);box-shadow:0 0 0 400px rgba(0,0,0,.35);z-index:1;pointer-events:none}.lt-cam.hit .fr{border-color:#B7DB5C}
.lt-cam .tip{position:absolute;left:0;right:0;bottom:10px;font-size:13px;z-index:2;padding:0 8px}.lt-cam .fl2{position:absolute;right:10px;top:10px;z-index:2;border:0;border-radius:10px;min-height:40px;padding:6px 12px;background:rgba(255,255,255,.92);color:var(--net-ink,#263238);font-size:13px;font-weight:600}
.lt-cam .no{position:relative;padding:20px;max-width:440px;z-index:2;font-size:13.5px}.lt-cam .no .btn{margin:8px 4px 0}@media(max-width:767px){.lt-seg{width:100%}.lt-seg button{flex:1;min-height:44px}}`;
    document.head.appendChild(s);
  }
  APP.lotScanBox = (host, onCode, opt = {}) => {
    const camAllowed = opt.camera !== false && camOk();
    host.innerHTML = (camAllowed ? '<div class="lt-seg" role="group" aria-label="Cách quét"><button type="button" data-sm="cam">Quét bằng camera</button><button type="button" data-sm="key">Máy quét / gõ mã</button></div>' : '')
      + '<div class="lt-cam" data-cam hidden><video playsinline muted></video><div class="fr"></div><div class="tip" data-cam-tip>Đưa tem lô vào khung</div><button type="button" class="fl2" data-torch hidden>Đèn pin</button></div>'
      + `<div class="lt-scan" style="display:flex;gap:8px;align-items:center;flex-wrap:wrap"><span style="flex:0 0 auto">${I('search')}</span><input class="input" data-scan placeholder="${esc(opt.placeholder || 'Bấm cò máy quét, hoặc gõ mã lô rồi Enter')}" autocomplete="off" autocapitalize="characters" spellcheck="false" style="flex:1 1 220px;min-width:0"><button class="btn sm" data-scan-go>Tìm</button></div><div class="small mt" data-scan-msg></div>`
      // KHO-FIX-2.9 (AC 8): trình duyệt chỉ cho camera trên https / localhost – vào bằng http thì nói rõ, không để người dùng tưởng máy hỏng.
      + (!camAllowed && opt.camera !== false && !window.isSecureContext && touch() ? '<div class="small muted mt" data-cam-insecure>Camera chỉ mở được khi vào ứng dụng bằng địa chỉ https:// – tạm dùng máy quét hoặc gõ mã lô.</div>' : '');
    const input = host.querySelector('[data-scan]'), msg = host.querySelector('[data-scan-msg]'), cam = host.querySelector('[data-cam]'), video = cam.querySelector('video');
    const tip = cam.querySelector('[data-cam-tip]'), torchB = cam.querySelector('[data-torch]');
    let busy = false, mode = camAllowed ? modeOf(opt) : 'key', stream = null, timer = null, held = '', heldAt = 0, torch = false, gen = 0;
    const go = (code, fromCam) => {
      code = String(code || '').trim(); if (!code || busy) return;
      busy = true; if (!fromCam) input.value = '';
      Promise.resolve(onCode(code)).finally(() => { busy = false; if (!fromCam && opt.keepFocus !== false && mode === 'key') input.focus(); });
    };
    input.onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); go(input.value); } };
    host.querySelector('[data-scan-go]').onclick = () => go(input.value);
    const stop = () => {
      gen++; clearTimeout(timer); timer = null;
      if (stream) stream.getTracks().forEach(t => t.stop()); stream = null; torch = false;
      if (video) video.srcObject = null;
    };
    const fail = e => {
      stop();
      cam.querySelectorAll('.no').forEach(n => n.remove());
      cam.insertAdjacentHTML('beforeend', `<div class="no">${esc(CAM_ERR(e))}<div><button type="button" class="btn sm" data-cam-retry>Thử lại</button><button type="button" class="btn sm" data-cam-key>Gõ mã</button></div></div>`);
      cam.querySelector('[data-cam-retry]').onclick = () => start();
      cam.querySelector('[data-cam-key]').onclick = () => setMode('key');
      tip.hidden = true;
    };
    const start = () => {
      stop(); const my = gen;
      cam.querySelectorAll('.no').forEach(n => n.remove()); tip.hidden = false; tip.textContent = 'Đang mở camera…'; torchB.hidden = true;
      navigator.mediaDevices.getUserMedia({ video: { facingMode: { ideal: 'environment' }, width: { ideal: 1280 }, height: { ideal: 720 } }, audio: false }).then(st => {
        if (my !== gen || !host.isConnected || mode !== 'cam') { st.getTracks().forEach(t => t.stop()); return; }
        stream = st; video.srcObject = st; const p = video.play(); if (p && p.catch) p.catch(() => {});
        tip.textContent = 'Đưa tem lô vào khung – đọc được sẽ rung nhẹ';
        const tr = st.getVideoTracks()[0], caps = tr && tr.getCapabilities ? tr.getCapabilities() : {};
        if (caps && caps.torch) { torchB.hidden = false; torchB.onclick = () => { torch = !torch; tr.applyConstraints({ advanced: [{ torch }] }).catch(() => {}); torchB.textContent = torch ? 'Tắt đèn' : 'Đèn pin'; }; }
        return detectorP().then(det => (det ? { det } : loadJsQR().then(q => ({ q })))).then(eng => loop(my, eng));
      }).catch(fail);
    };
    const canvas = document.createElement('canvas'), ctx = canvas.getContext('2d', { willReadFrequently: true });
    const read = eng => {
      if (!video.videoWidth) return Promise.resolve(null);
      if (eng.det) return eng.det.detect(video).then(r => (r && r[0] ? r[0].rawValue : null), () => null);
      const k = Math.min(1, 640 / Math.max(video.videoWidth, video.videoHeight));
      canvas.width = Math.round(video.videoWidth * k); canvas.height = Math.round(video.videoHeight * k);
      ctx.drawImage(video, 0, 0, canvas.width, canvas.height);
      const img = ctx.getImageData(0, 0, canvas.width, canvas.height), r = eng.q(img.data, img.width, img.height, { inversionAttempts: 'dontInvert' });
      return Promise.resolve(r ? r.data : null);
    };
    const loop = (my, eng) => {
      if (my !== gen) return;
      if (!host.isConnected) { stop(); return; } // hộp đóng / đổi tab → tắt camera
      read(eng).then(code => {
        if (my !== gen) return;
        const now = Date.now();
        if (code) {
          if (code !== held) { // tem mới vào khung – tem giữ nguyên trong khung chỉ tính 1 lần
            held = code; heldAt = now;
            cam.classList.add('hit'); setTimeout(() => cam.classList.remove('hit'), 450);
            try { if (navigator.vibrate) navigator.vibrate(60); } catch (e) { /* bỏ qua */ }
            go(code, true);
          } else heldAt = now;
        } else if (held && now - heldAt > 1200) held = '';
        timer = setTimeout(() => loop(my, eng), 160);
      });
    };
    const setMode = m => {
      mode = m; try { localStorage.setItem(MODE_KEY, m); } catch (e) { /* bỏ qua */ }
      host.querySelectorAll('[data-sm]').forEach(b => { b.classList.toggle('on', b.dataset.sm === m); b.setAttribute('aria-pressed', b.dataset.sm === m); });
      cam.hidden = m !== 'cam';
      if (m === 'cam') start(); else { stop(); setTimeout(() => input.focus(), 30); }
    };
    host.querySelectorAll('[data-sm]').forEach(b => b.onclick = () => { if (mode !== b.dataset.sm) setMode(b.dataset.sm); });
    // Ẩn ứng dụng (chuyển ứng dụng / khóa máy) → tắt camera; hiện lại → mở lại nếu hộp còn.
    const vis = () => { if (!host.isConnected) { document.removeEventListener('visibilitychange', vis); stop(); return; } if (document.hidden) stop(); else if (mode === 'cam' && !stream) start(); };
    document.addEventListener('visibilitychange', vis);
    if (mode === 'cam') setMode('cam');
    else { host.querySelectorAll('[data-sm]').forEach(b => b.classList.toggle('on', b.dataset.sm === 'key')); if (opt.focus !== false) setTimeout(() => input.focus(), 60); }
    return {
      input, stop,
      say: (html, kind) => { msg.className = 'small mt ' + (kind === 'ok' ? 'good' : kind === 'err' ? 'bad' : kind === 'warn' ? 'warn' : 'muted'); msg.innerHTML = html || ''; },
    };
  };

  // ================= KHO-FIX-2.7 (D-222 e): quét cho từng việc kho + Quét tìm lô =================
  /** Tra lô theo mã / link /l/<lô> (MaterialLot/GetByCode) → { id, lotNumber, ingredientId, ingredientName, unitName, expiryDate, blockReason, listBalance[] }. */
  APP.lotLookup = code => Store.query('MaterialLot/GetByCode', { code }).then(x => {
    if (x && x.ok && x.data) return x.data;
    throw new Error((x && x.message) || 'Không tìm thấy lô');
  });
  /** Câu "lô đang ở đâu" – dùng khi tem quét không thuộc việc đang làm (không nhận, chỉ báo chỗ của lô). */
  APP.lotWhere = d => {
    const bal = (d && d.listBalance) || [];
    const at = bal.length ? bal.map(b => `${esc(b.warehouseName || 'Kho')}${b.storageLocationName ? ' · ' + esc(b.storageLocationName) : ''} còn ${U.num(b.onHandQuantity, 3)} ${esc(d.unitName || '')}`).join('; ') : 'không còn tồn ở kho nào (đã xuất hết hoặc chưa nhập kho)';
    return `Lô <b>${esc(d.lotNumber || '')}</b> – ${esc(d.ingredientName || '')}: ${at}${d.blockReason ? ` · <b class="bad">${esc(d.blockReason)}</b>` : ''}`;
  };
  /**
   * Ô quét cho một việc: quét → tra lô → match(lô) trả mục của việc (null = tem của việc khác → báo lô đang ở đâu, không nhận) → take(mục, lô, box).
   * manual = câu hướng dẫn "Chọn tay" khi mất tem (việc nào cũng có đường chọn tay).
   */
  APP.lotTaskScan = (host, o) => {
    host.innerHTML = '<div data-lts></div>' + (o.manual ? `<div class="small muted mt">${o.manual}</div>` : '');
    const box = APP.lotScanBox(host.querySelector('[data-lts]'), code => APP.lotLookup(code).then(d => {
      const hit = o.match(d);
      if (hit == null || hit === false) return box.say(`${I('alert')} Tem này không thuộc việc này – không nhận. ${APP.lotWhere(d)}`, 'warn');
      return o.take(hit, d, box);
    }, e => box.say(`${I('alert')} ${esc(e.message || 'Không tìm thấy lô')}`, 'err')), { placeholder: o.placeholder, focus: o.focus === true, keepFocus: false });
    return box;
  };
  /** Ca nào (hôm nay, ngày mai) cần nguyên liệu này ở Xuất cho bếp → mở đúng ngày + ca, tô dòng. */
  APP.khoFindShift = (ingredientId, name) => {
    const day0 = U.day(Store.ctx.date || new Date()), days = [day0, U.addDays(day0, 1)];
    const has = (m, ing) => (m.listItem || []).some(it => it.ingredientId === ing);
    const look = i => {
      if (i >= days.length) return Promise.resolve(null);
      return Store.query('WarehouseToday/GetKitchenOut', { date: days[i] }).then(x => {
        const m = (x && x.ok && x.data) || {}, shifts = (m.listShift || []).map(sh => sh.shiftCode || '');
        if (has(m, ingredientId)) return { day: days[i], shift: m.shiftCode || '' };
        return shifts.filter(c => c !== (m.shiftCode || '')).reduce((p, c) => p.then(f => f || Store.query('WarehouseToday/GetKitchenOut', { date: days[i], shiftCode: c })
          .then(y => (y && y.ok && y.data && has(y.data, ingredientId) ? { day: days[i], shift: c } : null))), Promise.resolve(null));
      }).then(f => f || look(i + 1));
    };
    UI.toast('Đang tìm ca cần mặt hàng này…', 'info');
    return look(0).then(f => {
      if (!f) return UI.toast('Hôm nay và ngày mai chưa ca nào cần <b>' + esc(name || '') + '</b> – hàng nằm trong tồn kho, tự vào phiếu khi có ca cần.', 'warn');
      APP.go('scm-today?tab=out&day=' + encodeURIComponent(f.day) + '&shift=' + encodeURIComponent(f.shift) + '&hl=' + encodeURIComponent(ingredientId));
    });
  };
  /** Quét tìm lô (Việc kho hôm nay, Tình trạng kho): lô ở đâu, đang ở bước nào hôm nay, và nút tới đúng việc của lô. */
  APP.lotFind = () => UI.modal({
    title: 'Quét tìm lô', size: 'md',
    body: '<div id="lfBox"></div><div id="lfRes" class="mt"></div>',
    foot: '<button class="btn" data-close>Đóng</button>',
    onMount: (m, close) => {
      const res = m.querySelector('#lfRes');
      const STAGE = { WAIT_RECEIVE: 'Chờ nhận hàng', WAIT_GIVE: 'Đã nhận – chưa giao sơ chế', WAIT_PREP: 'Đang sơ chế', WAIT_POST: 'Đã cân – chờ nhập kho', POSTED: 'Đã nhập kho' };
      const box = APP.lotScanBox(m.querySelector('#lfBox'), code => APP.lotLookup(code).then(d => {
        box.say('', '');
        const acts = [`<button class="btn sm" data-lf="lot">Xem lô</button>`];
        if (Store.perm('scm-issue').access === true && (d.listBalance || []).length) acts.push('<button class="btn sm" data-lf="shift">Tìm ca cần lô này</button>');
        if (APP.canDispose && APP.canDispose() && (d.listBalance || []).length && APP.disposalPropose) acts.push('<button class="btn sm" data-lf="dispose">Đề xuất hủy</button>');
        res.innerHTML = `<div class="notice ${d.blockReason ? 'warn' : 'info'}">${I('lot')}<div><div>${APP.lotWhere(d)}</div>${d.expiryDate ? `<div class="small">Hạn dùng ${U.date(d.expiryDate)}</div>` : ''}<div class="small" id="lfStage"></div></div></div><div class="row-flex" style="gap:8px;flex-wrap:wrap">${acts.join('')}</div>`;
        res.querySelectorAll('[data-lf]').forEach(b => b.onclick = () => {
          const k = b.dataset.lf; close();
          if (k === 'lot') APP.go('scm-lot-detail?id=' + d.id);
          else if (k === 'shift') APP.khoFindShift(d.ingredientId, d.ingredientName);
          else APP.disposalPropose({ materialLotId: d.id }, () => APP.refresh && APP.refresh());
        });
        // Lô đang trong luồng nhận / sơ chế / nhập kho hôm nay → bước hiện tại + nút mở đúng dòng.
        if (Store.perm('scm-today').access === true) Store.query('WarehouseToday/GetIntake', { date: U.day(Store.ctx.date || new Date()) }).then(x => {
          const r = ((x && x.ok && x.data && x.data.listRow) || []).find(z => z.lotId === d.id || z.labelLotId === d.id), el = res.querySelector('#lfStage');
          if (!r || !el) return;
          el.innerHTML = `Hôm nay: <b>${esc(STAGE[r.stage] || r.stage || '')}</b> <button type="button" class="btn xs" data-lfk>Mở việc của lô</button>`;
          el.querySelector('[data-lfk]').onclick = () => { close(); APP.go('scm-today?key=' + encodeURIComponent(r.key)); };
        });
      }, e => { res.innerHTML = ''; box.say(`${I('alert')} ${esc(e.message || 'Không tìm thấy lô')}`, 'err'); }), { placeholder: 'Quét tem hoặc gõ mã lô rồi Enter' });
    },
  });

  // ================= In tem =================
  /** Xem trước tem trên màn hình – không ghi "đã in". items: [{ materialLotId, copies }] */
  APP.lotLabelPreview = items => Store.act('MaterialLot/GetLabels', { json: { listItem: items, baseUrl: location.origin } }).then(r => {
    if (!r.ok) return;
    const labels = Array.isArray(r.data) ? r.data : [], shown = labels.slice(0, 24);
    UI.modal({
      title: 'Xem trước tem', size: 'lg',
      sub: `${U.num(labels.length)} tem · khổ 50 × 30 mm${labels.length > shown.length ? ` · hiện ${shown.length} tem đầu` : ''}`,
      body: '<div style="display:grid;grid-template-columns:repeat(auto-fill,minmax(190px,1fr));gap:10px">' + shown.map(t => `<div style="border:2px solid var(--net-ink,#263238);border-radius:6px;padding:8px 10px;aspect-ratio:5/3;font-size:13px;overflow:hidden"><b>${esc(t.lotNumber || '')}</b><div>${esc(t.ingredientName || '')}</div>`
        + `<div class="small">HSD ${t.expiryDate ? U.date(t.expiryDate) : '—'} · ${esc(t.storageName || '')}</div>`
        + (t.openPackText ? `<div class="small" style="font-weight:700;color:#C62828">${esc(t.openPackText)}</div>` : `<div class="small muted">${esc(t.quantityText || '')}${t.copies > 1 ? ` · ${t.copyNo}/${t.copies}` : ''}</div>`)
        + (t.useFirst ? '<div class="small" style="font-weight:600">ƯU TIÊN DÙNG TRƯỚC</div>' : '') + '</div>').join('') + '</div>',
      foot: '<button class="btn" data-close>Đóng</button>',
    });
  });
  /** lots: [{ id, lotNumber, ingredientName, expiryDate, copies }] */
  APP.lotLabels = lots => {
    const list = (lots || []).filter(l => l && l.id);
    if (!list.length) return UI.toast('Chưa có lô để in tem', 'warn');
    UI.modal({
      title: 'In tem lô', sub: 'Tem 50 × 30 mm cho máy in nhiệt – mỗi kiện dán 1 tem, mọi kiện của một lô dùng chung 1 mã. QR mở trang lô trên điện thoại.', size: 'lg',
      body: `<div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Lô</th><th>Nguyên liệu</th><th>HSD</th><th>Số tem (số kiện)</th></tr></thead><tbody>${list.map((l, i) => `<tr><td><b>${esc(l.lotNumber || '')}</b></td><td>${esc(l.ingredientName || '')}</td><td>${l.expiryDate ? U.date(l.expiryDate) : '–'}</td><td><input class="input" type="number" min="1" max="500" step="1" data-cp="${i}" value="${l.copies || 1}" style="width:90px"></td></tr>`).join('')}</tbody></table></div>
        <div class="small muted mt">Khung tem theo vùng bảo quản: <b style="color:var(--net-blue-t,#1E88E5)">Mát</b> · <b style="color:#5E35B1">Đông</b> · <b style="color:var(--net-orange-t,#EF6C00)">Khô</b>. Lô nhận có điều kiện in thêm "ƯU TIÊN DÙNG TRƯỚC".</div>`,
      foot: `<button class="btn" data-close>Đóng</button><button class="btn" id="ltPv">Xem tem</button><button class="btn" id="ltDl">Tải PDF</button><button class="btn primary" id="ltGo">${I('export')} In tem</button>`,
      onMount: m => {
        // Xem tem: chỉ xem (MaterialLot/GetLabels – không ghi "đã in"). In tem: mở hộp thoại in để chọn máy in. Tải PDF: lưu tệp như cũ.
        const read = () => {
          const items = list.map((l, i) => ({ materialLotId: l.id, copies: Math.round(Number(m.querySelector(`[data-cp="${i}"]`).value)) }));
          if (items.some(x => !(x.copies >= 1 && x.copies <= 500))) { UI.toast('Số tem mỗi lô từ 1 đến 500', 'err'); return null; }
          const total = items.reduce((s, x) => s + x.copies, 0);
          if (total > 500) { UI.toast('Mỗi lần in tối đa 500 tem', 'err'); return null; }
          return { items, total };
        };
        const send = print => {
          const r = read(); if (!r) return;
          // XNK-1.8 (yêu cầu chéo làn C – D-218 n): chỉ ghi "Đã in" khi người dùng xác nhận tem ra đủ (APP.labelPrintAndConfirm – kho-today.js).
          if (APP.labelPrintAndConfirm) return APP.labelPrintAndConfirm(r.items, null, print);
          Store.download('MaterialLot/PrintLabels', {}, { listItem: r.items, baseUrl: location.origin }, { print }).then(x => { if (x.ok) UI.toast(x.printed ? `Đã gửi ${U.num(r.total)} tem ra hộp thoại in – chọn máy in tem` : `Đã tải ${U.num(r.total)} tem – mở PDF và in bằng máy in tem`, 'ok'); });
        };
        m.querySelector('#ltGo').onclick = () => send(true);
        m.querySelector('#ltDl').onclick = () => send(false);
        m.querySelector('#ltPv').onclick = () => { const r = read(); if (r) APP.lotLabelPreview(r.items); };
      }
    });
  };

  /** LOTX-1 (D-197 f): tem bao dở – 1 tem / lô, cùng mã lô + QR, in "BAO DỞ – mở ngày dd/mm", không ghi kg. lots: [{ id, lotNumber }] */
  APP.lotOpenPackLabels = lots => {
    const list = (lots || []).filter(l => l && l.id);
    if (!list.length) return;
    const items = list.map(l => ({ materialLotId: l.id, copies: 1, openPack: true }));
    UI.modal({
      title: 'In tem bao dở', sub: 'Bao đã mở còn hàng: dán tem mới lên bao, để bao dở phía trước để lần sau lấy trước.',
      body: `<div class="notice">${I('lot')}<div><div>${list.map(l => `<b>${esc(l.lotNumber || '')}</b>${l.ingredientName ? ' – ' + esc(l.ingredientName) : ''}`).join('<br>')}</div><div class="small muted mt">Tem giữ nguyên mã lô / QR, ghi "BAO DỞ – mở ngày …", không ghi số kg.</div></div></div>`,
      foot: `<button class="btn" data-close>Để sau</button><button class="btn" id="opPv">Xem tem</button><button class="btn" id="opDl">Tải PDF</button><button class="btn primary" id="opGo">${I('export')} In tem</button>`,
      onMount: (m, close) => {
        // LOTX-1b: In tem = hộp thoại in (chọn máy in); Tải PDF = lưu tệp (như hộp In tem lô) – cùng MaterialLot/PrintLabels.
        const send = print => Store.download('MaterialLot/PrintLabels', {}, { listItem: items, baseUrl: location.origin }, { print })
          .then(x => { if (x.ok) { UI.toast(x.printed ? `Đã gửi ${U.num(items.length)} tem bao dở ra hộp thoại in` : `Đã tải ${U.num(items.length)} tem bao dở – mở PDF và in bằng máy in tem`, 'ok'); close(); } });
        m.querySelector('#opPv').onclick = () => APP.lotLabelPreview(items);
        m.querySelector('#opDl').onclick = () => send(false);
        m.querySelector('#opGo').onclick = () => send(true);
      }
    });
  };
  const lineTag = l => !l.materialLotId ? ''
    : l.lotConfirmed ? (l.lotDeviation ? UI.tag('Lệch hạn dùng: ' + l.lotDeviation, 'orange') : UI.tag('Đã quét', 'green'))
    : l.lotAuto ? UI.tag('Trừ tự động', 'blue')
    : l.fresh ? UI.tag('Hàng tươi – cần quét', 'red') : UI.tag('Chưa quét – sẽ trừ tự động', '');
  APP.issueLineTag = lineTag;

  // ================= Quét tem trên phiếu xuất Nháp =================
  APP.issueScan = (id, done) => { // KHO-5.3: done = vẽ lại tab Xuất cho bếp sau khi ghi sổ (mặc định APP.refresh)
    Store.query('MaterialIssue/GetDetail', { id }).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được phiếu xuất'), 'err');
      let d = x.data;
      const mi = () => d.materialIssue || {};
      if (mi().status !== 'Draft') return UI.toast('Chỉ quét tem trên phiếu xuất Nháp', 'warn');
      setActive(id, mi().issueNumber);
      let pending = null; // { code } chờ chọn lý do lệch FEFO
      const rowsHtml = () => (d.listLine || []).map(l => `<tr><td><b>${esc(l.ingredientName || '')}</b><span class="sub">${esc(l.ingredientCode || '')}</span></td><td>${esc(l.lotNumber || 'Không theo lô')}${l.expiryDate ? `<span class="sub">HSD ${U.date(l.expiryDate)}</span>` : ''}${!l.materialLotId ? '' : '<div class="mt">' + lineTag(l) + (l.openPackAfter ? ' ' + UI.tag('Còn bao dở sau xuất', 'orange') : '') + '</div>'}</td><td class="num">${U.num(l.quantity, 3)} ${esc(l.unitName || '')}</td></tr>`).join('');
      const progress = () => { const ls = (d.listLine || []).filter(l => l.materialLotId), ok = ls.filter(l => l.lotConfirmed).length, fresh = ls.filter(l => !l.lotConfirmed && l.fresh).length; return { ok, all: ls.length, fresh, dry: ls.length - ok - fresh }; };
      UI.modal({
        title: 'Quét tem lô – phiếu ' + esc(mi().issueNumber || ''), sub: esc(d.warehouseName || '') + ' · quét tem kiện thực lấy – lấy từ 2 lô: nhập số lấy từ lô này rồi quét. Hàng tươi / sơ chế bắt buộc quét; hàng khô không quét thì trừ tự động theo hạn dùng.', size: 'lg',
        body: `<div class="card panel mb" id="isScanBox"></div><div id="isReason"></div><div class="small mb" id="isProg"></div><div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Nguyên liệu</th><th>Lô · xác nhận</th><th class="num">Số lượng</th></tr></thead><tbody id="isRows"></tbody></table></div>`,
        foot: `<button class="btn" data-close>Đóng</button>${Store.perm('scm-issue').edit ? '<button class="btn primary" id="isPost">Ghi sổ xuất kho</button>' : ''}`,
        onMount: (m, close) => {
          const draw = () => {
            m.querySelector('#isRows').innerHTML = rowsHtml();
            const p = progress();
            m.querySelector('#isProg').innerHTML = `Đã quét <b>${p.ok}</b> / ${p.all} dòng có lô${p.fresh ? ` · <span class="bad">${p.fresh} dòng hàng tươi chưa quét</span>` : ''}${p.dry ? ` · <span class="muted">${p.dry} dòng hàng khô sẽ trừ tự động</span>` : ''}${p.all && p.ok === p.all ? ' · <span class="good">đủ</span>' : ''}`;
          };
          const box = APP.lotScanBox(m.querySelector('#isScanBox'), code => send(code));
          // LOTX-1 (D-197 b): số lấy từ lô quét (cân / đếm) – trống = phần còn lại của dòng; nhỏ hơn → dòng tự tách theo lô.
          m.querySelector('#isScanBox').insertAdjacentHTML('beforeend', '<div class="row-flex mt" style="align-items:center;gap:8px;flex-wrap:wrap"><label class="small" for="isQty">Số lấy từ lô này</label><input class="input" id="isQty" type="number" min="0" step="0.001" inputmode="decimal" placeholder="Trống = cả dòng" style="width:170px"><span class="small muted">Lấy từ 2 lô: nhập số cân được của lô này rồi quét tem.</span></div>');
          const qtyIn = m.querySelector('#isQty');
          const reasonBox = m.querySelector('#isReason');
          const send = (code, reason, note) => Store.act('MaterialIssue/ScanLot', { form: { Id: id, Code: code, Reason: reason || '', ReasonNote: note || '', Quantity: Number(qtyIn.value) > 0 ? Number(qtyIn.value) : '' }, tables: TABLES, quiet: true }).then(r => {
            if (!r.ok) { box.say(`${I('alert')} ${esc(r.message || 'Không quét được')}`, 'err'); return; }
            const s = r.data || {};
            if (s.status === 'NEED_REASON') {
              pending = { code };
              box.say('', '');
              reasonBox.innerHTML = `<div class="notice warn mb">${I('alert')}<div><b>${esc(s.message || '')}</b><div class="row-flex mt">${REASONS.map(([k, lb]) => `<button class="btn sm ${k === 'OTHER' ? '' : 'orange'}" data-rs="${k}">${lb}</button>`).join('')}<button class="btn sm" data-rs="">Quét lại lô đúng</button></div><div class="mt" id="isOther" hidden><input class="input" id="isOtherNote" placeholder="Ghi rõ lý do (ít nhất 3 ký tự)"><button class="btn sm orange mt" id="isOtherGo">Dùng lô ${esc(s.lotNumber || '')}</button></div></div></div>`;
              reasonBox.querySelectorAll('[data-rs]').forEach(b => b.onclick = () => {
                const k = b.dataset.rs;
                if (!k) { pending = null; reasonBox.innerHTML = ''; box.input.focus(); return; }
                if (k === 'OTHER') { reasonBox.querySelector('#isOther').hidden = false; reasonBox.querySelector('#isOtherNote').focus(); return; }
                send(pending.code, k);
              });
              const og = reasonBox.querySelector('#isOtherGo');
              og.onclick = () => { const n = reasonBox.querySelector('#isOtherNote').value.trim(); if (n.length < 3) return UI.toast('Ghi rõ lý do (ít nhất 3 ký tự)', 'err'); send(pending.code, 'OTHER', n); };
              return;
            }
            pending = null; reasonBox.innerHTML = ''; qtyIn.value = '';
            if (s.detail) d = s.detail;
            box.say(`${I('check')} ${esc(s.message || 'Đã xác nhận')}`, 'ok');
            draw(); box.input.focus();
          });
          draw();
          const bp = m.querySelector('#isPost');
          if (bp) bp.onclick = () => {
            const p = progress(), no = esc(mi().issueNumber || '');
            // LOTX-1 (D-197 e): cả phiếu chỉ còn hàng tươi chưa quét → chưa ghi sổ được, báo ngay.
            if (p.fresh && p.fresh === (d.listLine || []).filter(l => l.quantity > 0).length) { box.say(`${I('alert')} Phiếu chỉ có hàng tươi / sơ chế chưa quét tem – quét tem lô thực lấy rồi ghi sổ (truy xuất ATTP)`, 'err'); return UI.toast('Hàng tươi / sơ chế chưa quét tem lô – chưa ghi sổ được. Quét tem lô thực lấy trước.', 'warn'); }
            UI.confirm(`Ghi sổ phiếu xuất <b>${no}</b>?${p.fresh ? `<div class="bad mt"><b>${p.fresh}</b> dòng hàng tươi / sơ chế chưa quét tem – chưa ghi sổ, tách sang phiếu Nháp mới để quét sau.</div>` : ''}${p.dry ? `<div class="warn mt"><b>${p.dry}</b> dòng hàng khô chưa quét – trừ tự động theo hạn dùng (ghi "trừ tự động").</div>` : ''}<div class="mt">Tồn kho bị trừ theo từng lô, không sửa được sau khi ghi.</div>`,
              () => Store.act('MaterialIssue/Post', { form: { Id: id }, tables: ['MaterialLot', 'InventoryBalance', 'InventoryTransaction', 'MaterialIssue', 'MaterialIssueLine', 'MaterialReservation'] }).then(r => {
                if (!r.ok) return;
                clearActive(id); close();
                const w = (r.data && r.data.listWarning) || [];
                UI.toast('Đã ghi sổ xuất kho' + (w.length ? ' – ' + esc(w.join('; ')) : ''), w.length ? 'warn' : 'ok'); (done || APP.refresh)();
                // LOTX-1 (D-197 f): lô còn bao dở sau xuất → mời in tem bao dở.
                const seen = {}, open = ((r.data && r.data.listLine) || []).filter(l => l.openPackAfter && l.materialLotId && !seen[l.materialLotId] && (seen[l.materialLotId] = 1));
                if (open.length && APP.lotOpenPackLabels) setTimeout(() => APP.lotOpenPackLabels(open.map(l => ({ id: l.materialLotId, lotNumber: l.lotNumber, ingredientName: l.ingredientName }))), 250);
              }), { ok: 'Ghi sổ xuất kho' });
          };
        }
      });
    });
  };

  /** Sau khi nhận hàng tạo lô (ghi sổ / kết luận QC): hỏi in tem ngay. receipts: [GoodsReceiptDetailModel]. */
  APP.lotLabelsAfterReceive = receipts => {
    const seen = {}, lots = [];
    (receipts || []).forEach(d => ((d && d.listLine) || []).forEach(l => {
      if (!l.materialLotId || seen[l.materialLotId]) return; seen[l.materialLotId] = 1;
      lots.push({ id: l.materialLotId, lotNumber: l.lotNumber, ingredientName: l.ingredientName, expiryDate: l.expiryDate });
    }));
    if (!lots.length || !(Store.perm('scm-today').print || Store.perm('scm-gr').print || Store.perm('scm-lot').print || Store.perm('scm-inv-balance').print)) return;
    // KHO-3.3 (D-182, mockup bản 4): in tem là thao tác, không phải bước – bật "Tự in tem" (nhớ theo người dùng) → tải PDF ngay; tắt → in sau ở Kho hôm nay (lọc Tem: Chưa in tem).
    if (APP.autoLabelOn && APP.autoLabelOn() && APP.printLotIds) return setTimeout(() => APP.printLotIds(lots.map(l => l.id)), 300);
    setTimeout(() => UI.toast(`Đã tạo ${lots.length} lô – in tem sau ở <b>Kho hôm nay</b> (lọc Tem: Chưa in tem).`, 'ok'), 300);
  };

  /** Trang lô mở từ QR (điện thoại): quét lô vào phiếu xuất đang soạn. */
  APP.lotScanToActive = (code, after) => {
    const a = APP.lotActiveIssue(); if (!a) return UI.toast('Không có phiếu xuất đang quét – mở phiếu xuất Nháp, bấm "Quét lô" trước', 'warn');
    const send = (reason, note) => Store.act('MaterialIssue/ScanLot', { form: { Id: a.id, Code: code, Reason: reason || '', ReasonNote: note || '' }, tables: TABLES, quiet: true }).then(r => {
      if (!r.ok) return UI.toast(esc(r.message || 'Không quét được'), 'err');
      const s = r.data || {};
      if (s.status === 'NEED_REASON') {
        return UI.modal({
          title: 'Lô nên xuất trước', sub: esc(a.no || ''), body: `<div class="notice warn">${I('alert')}<div>${esc(s.message || '')}</div></div><div class="row-flex mt">${REASONS.filter(x => x[0] !== 'OTHER').map(([k, lb]) => `<button class="btn orange" data-rs="${k}">${lb}</button>`).join('')}</div>`,
          onMount: (m, close) => m.querySelectorAll('[data-rs]').forEach(b => b.onclick = () => { close(); send(b.dataset.rs); })
        });
      }
      UI.toast(esc(s.message || 'Đã xác nhận') + ' – phiếu ' + esc(a.no || ''), 'ok');
      if (after) after();
    });
    send();
  };
})();

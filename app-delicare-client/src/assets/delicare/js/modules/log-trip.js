/* GV-1.8 (D-213 – mockup docs/frontend-handoff/assets/ke-hoach-giao-van, màn "Chuyến của tôi"): tài xế nhận suất · giao suất · thu khay linh hoạt + ảnh biên bản.
 * - Chuyến của tôi (#/log-my-trip – thay bản GH-1.2 trong log-today.js): tab Hôm nay · Khay cần lấy; ô "Việc bây giờ"; thanh 4 giai đoạn (Nhận suất → Xuất bến
 *   → Giao và thu khay → Xong chuyến); lọc điểm Tất cả / Chưa giao / Còn khay / Đã xong; mọi điểm chưa giao có nút như nhau (đi điểm nào trước cũng được);
 *   "Gợi ý: đang gần nhất" chỉ khi có tọa độ; khối suất (nhận đi / khách nhận / còn trên xe) và khay (ở điểm / đã thu / còn).
 * - APP.gvTrip: hộp Nhận suất · Giao suất · Thu khay · Kết thúc chuyến · Cập nhật lại số · Xem ảnh biên bản – dùng chung cho Giao hàng hôm nay / trang chuyến.
 * Ảnh: chụp từ máy ảnh (input capture) → DocumentFile/Upload → PhotoUrl; máy chủ chặn khi thiếu ảnh (D-213 n).
 * GV-1.6 / 1.7 / GV-2.5 / GAP-GV-04: đếm lại trên xe (CountedQuantity + lý do), nhãn đơn đổi số, tab Lịch tuần (DeliveryPlan/GetMyWeek),
 *   mất sóng → lưu tạm localStorage dc.gvQueue + ClientEventId (máy chủ bỏ trùng), có sóng tự gửi; GPS gửi kèm (không chặn khi không lấy được).
 * API: DeliveryRoute/GetMyTrack · Pick · Dispatch · Finish · GetMyTrayPending; DeliveryStop/GetHandover · Deliver · CollectTrays · Correct · Fail. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const TABLES = ['DeliveryRoute', 'DeliveryOrder', 'DeliveryStop', 'DeliveryLoading', 'DeliveryEvent', 'ProofOfDeliverie', 'ContainerReturn', 'PackagingLedger', 'WorkTask'];
  const hm = v => (v ? String(v).slice(11, 16) : '');
  const today = () => U.day(Store.ctx.date || new Date());
  const ref = n => (Store.refList ? Store.refList(n) : []) || [];
  const n = v => U.num(v || 0);
  const st = { date: '', shift: '', tab: 'now', flt: 'all' };

  function css() {
    if (document.getElementById('gvCss')) return;
    const s = document.createElement('style'); s.id = 'gvCss';
    s.textContent = `
.gv-wrap{max-width:720px}
.gv-tabs{display:flex;gap:6px;margin-bottom:12px;flex-wrap:nowrap;overflow-x:auto;scrollbar-width:none}.gv-tabs button{flex:0 0 auto;white-space:nowrap}.gv-tabs button,.gv-cas button,.gv-flt button{min-height:44px;padding:4px 14px;border:1px solid var(--line);border-radius:10px;background:#fff;font-weight:600}
.gv-tabs button.on,.gv-cas button.on,.gv-flt button.on{background:#EFF5E5;border-color:#91AF42;color:var(--net-green-t,#4E6B1F)}.gv-tabs i,.gv-flt small{font-style:normal;font-weight:400;color:var(--muted);margin-left:4px}
.gv-tabs i.w{background:#FFF4E5;color:#B45309;border-radius:9px;padding:0 6px}
.gv-cas,.gv-flt{display:flex;gap:6px;flex-wrap:wrap;margin-bottom:10px}
.gv-now{border-radius:14px;background:#EFF5E5;border:1px solid #CFE0AE;padding:14px 16px;margin-bottom:12px}.gv-now small{display:block;color:var(--net-green-t,#4E6B1F);font-weight:600;text-transform:none}
.gv-now b{display:block;font-size:17px;margin:2px 0}.gv-now p{margin:0 0 8px;color:var(--net-ink,#3b4a2a)}.gv-now .btn{min-height:48px}
.gv-two{display:flex;gap:8px;flex-wrap:wrap;margin-top:8px}.gv-two .btn{flex:1 1 140px;min-height:44px}
.gv-mini{display:flex;gap:6px;flex-wrap:wrap;margin-top:6px}.gv-mini .btn{min-height:40px}
.gv-steps{display:grid;grid-template-columns:repeat(4,1fr);gap:6px;list-style:none;padding:0;margin:0 0 12px}
.gv-steps li{border:1px solid var(--line);border-radius:10px;padding:8px;background:#fff;font-size:12px;display:flex;gap:6px;align-items:flex-start}
.gv-steps li span{display:inline-flex;align-items:center;justify-content:center;min-width:22px;height:22px;border-radius:11px;background:#f1f2ef;font-weight:700}
.gv-steps li b{display:block;font-size:13px}.gv-steps li small{color:var(--muted)}
.gv-steps li.y{background:#F6F9F0}.gv-steps li.y span{background:var(--net-btn,#91AF42);color:#fff}.gv-steps li.on{border-color:#91AF42;box-shadow:0 0 0 2px #EFF5E5}.gv-steps li.on span{background:var(--net-orange,#F07825);color:#fff}
@media(max-width:600px){.gv-steps{grid-template-columns:repeat(2,1fr)}.gv-steps li small{display:none}}
.gv-flow{display:grid;grid-template-columns:repeat(3,1fr);gap:6px;margin:8px 0}.gv-flow div{border-radius:10px;background:#F6F8F4;padding:6px 8px;text-align:center}
.gv-flow b{display:block;font-size:18px}.gv-flow small{color:var(--muted);font-size:12px}
.gv-stop{border:1px solid var(--line);border-left:4px solid #bbb;border-radius:12px;background:#fff;padding:12px;margin-top:10px}
.gv-stop.ok{border-left-color:#7DA33C}.gv-stop.tr{border-left-color:#F07825}.gv-stop.fl{border-left-color:#D95C4F}
.gv-stop .hd{display:flex;gap:8px;align-items:flex-start;justify-content:space-between}
.gv-stop .lbl{font-size:12px;font-weight:600;color:var(--muted);margin-top:8px}
.gv-cks{display:flex;gap:10px;flex-wrap:wrap;font-size:13px;margin-top:6px;align-items:center}.gv-cks .y{color:var(--net-green-t,#4E6B1F)}
.gv-ph{display:grid;grid-template-columns:repeat(auto-fill,minmax(150px,1fr));gap:8px}.gv-ph figure{margin:0}.gv-ph img{width:100%;border-radius:8px}.gv-ph figcaption{font-size:12px;color:var(--muted)}
.gv-pv{max-width:160px;max-height:120px;border-radius:8px;margin-top:6px;display:block}
.gv-pt{display:flex;gap:8px;align-items:center;padding:6px 0;border-bottom:1px solid var(--line)}.gv-pt .nm{flex:1}.gv-pt input{width:96px}
.gv-ck{display:flex;gap:8px;align-items:flex-start;margin-top:10px}.gv-ck input{width:20px;height:20px;flex:none;margin-top:2px}
.gv-cam{display:inline-flex;align-items:center;gap:6px;min-height:44px;cursor:pointer}.gv-box{border:1px dashed var(--line);border-radius:10px;padding:10px;margin-top:8px}
@media(max-width:1199px){.gv-wrap .btn,.gv-modal .btn{min-height:44px}}`;
    document.head.appendChild(s);
  }

  // ---------------------------------------------------------------- dùng chung
  const flow = (a, b, c, labels) => `<div class="gv-flow"><div><b>${a}</b><small>${labels[0]}</small></div><div><b>${b}</b><small>${labels[1]}</small></div><div><b>${c}</b><small>${labels[2]}</small></div></div>`;
  const SUAT = ['Nhận lên xe', 'Khách nhận', 'Còn trên xe'], KHAY = ['Khay ở điểm', 'Thu được', 'Còn lại'];
  const photoField = (label) => `<div class="field mt"><label>${esc(label)} *</label><label class="btn gv-cam">${I('file')} <span data-gvpn>Chụp ảnh biên bản</span><input type="file" accept="image/*" capture="environment" data-gvph hidden></label><img class="gv-pv" data-gvpv hidden alt="Ảnh vừa chụp"><div class="small muted">Chụp ảnh biên bản – bắt buộc để xác nhận</div></div>`;
  const wirePhoto = m => { const f = m.querySelector('[data-gvph]'), pv = m.querySelector('[data-gvpv]'); if (f && pv) f.onchange = () => { const x = (f.files || [])[0]; pv.hidden = !x; if (x) pv.src = URL.createObjectURL(x); const t = m.querySelector('[data-gvpn]'); if (t) t.textContent = x ? 'Chụp lại ảnh' : 'Chụp ảnh biên bản'; }; };
  /** Tải ảnh lên kho tài liệu của đơn giao → đường dẫn PhotoUrl; không có ảnh → null (máy chủ chặn). */
  const upload = (m, deliveryOrderId) => {
    const file = ((m.querySelector('[data-gvph]') || {}).files || [])[0];
    if (!file) return Promise.resolve(null);
    const fd = new FormData(); fd.append('File', file); fd.append('Category', 'photo'); fd.append('Resource', 'DeliveryOrder'); fd.append('RecordId', deliveryOrderId || '');
    return Store.act('DocumentFile/Upload', { json: fd, quiet: true }).then(u => (u.ok && u.data && u.data.id ? 'api/DocumentFile/Download?id=' + u.data.id : (UI.toast(esc(u.message || 'Không tải được ảnh – chụp lại'), 'err'), undefined)));
  };
  const needPhoto = m => !(((m.querySelector('[data-gvph]') || {}).files || [])[0]);
  const ok = (r, msg, re, close) => { if (!r.ok) return false; if (close) close(); UI.toast(esc(msg || (r.res && r.res.responseMessage) || 'Đã lưu'), 'ok'); if (re) re(); return true; };

  // ---------------------------------------------------------------- GV-1.7 / GAP-GV-04 (D-213 p2, p3): GPS + lưu tạm khi mất sóng
  /** Mã thao tác phía máy (chống ghi trùng khi gửi lại – DeliveryEvent.ExternalEventId): chữ, số, gạch nối ≤ 64. */
  const clientId = () => 'gv-' + Date.now().toString(36) + '-' + Math.random().toString(36).slice(2, 10);
  /** Vị trí lúc giao / thu khay – chờ tối đa 3 giây, không có thì bỏ qua (không chặn). */
  const gps = () => Promise.race([(APP.logTrack && APP.logTrack.geo ? APP.logTrack.geo() : Promise.resolve({})), new Promise(r => setTimeout(() => r({}), 3000))]);
  const QKEY = 'dc.gvQueue';
  const qGet = () => { try { return JSON.parse(localStorage.getItem(QKEY) || '[]'); } catch (e) { return []; } };
  const qSet = l => { try { localStorage.setItem(QKEY, JSON.stringify(l)); return true; } catch (e) { return false; } };
  /** Ảnh → JPEG ≤ 1280 px (dataURL) để giữ trong máy khi mất sóng. */
  const shrink = file => new Promise(res => { const img = new Image(); img.onload = () => { const k = Math.min(1, 1280 / Math.max(img.width, img.height)); const c = document.createElement('canvas'); c.width = Math.round(img.width * k); c.height = Math.round(img.height * k); c.getContext('2d').drawImage(img, 0, 0, c.width, c.height); res(c.toDataURL('image/jpeg', 0.7)); }; img.onerror = () => res(null); img.src = URL.createObjectURL(file); });
  const offline = () => navigator.onLine === false;
  /** Lưu tạm 1 thao tác (giao suất / thu khay) kèm ảnh; trả true khi đã lưu. */
  function enqueue(m, item) {
    const file = ((m.querySelector('[data-gvph]') || {}).files || [])[0];
    return (file ? shrink(file) : Promise.resolve(null)).then(photo => {
      const l = qGet(); l.push(Object.assign({ at: new Date().toISOString(), photo }, item));
      if (!qSet(l)) { UI.toast('Máy hết chỗ lưu tạm – chờ có sóng rồi bấm lại', 'err'); return false; }
      UI.toast('Mất sóng – đã lưu tạm trên máy, tự gửi khi có sóng', 'warn'); return true;
    });
  }
  /** Gửi lại các thao tác lưu tạm (máy chủ bỏ qua thao tác đã ghi – cùng mã thao tác). Dừng khi còn mất sóng. */
  let flushing = false;
  function flush(re) {
    if (flushing || offline() || !qGet().length) return Promise.resolve();
    flushing = true;
    const next = () => {
      const l = qGet(); if (!l.length) return Promise.resolve();
      const it = l[0];
      const up = it.photo ? fetch(it.photo).then(b => b.blob()).then(b => { const fd = new FormData(); fd.append('File', b, 'bien-ban.jpg'); fd.append('Category', 'photo'); fd.append('Resource', 'DeliveryOrder'); fd.append('RecordId', it.deliveryOrderId || '');
        return Store.act('DocumentFile/Upload', { json: fd, quiet: true }); }) : Promise.resolve({ ok: true, data: null });
      return up.then(u => {
        if (!u.ok) return offline() ? 'stop' : (UI.toast('Không gửi được ảnh lưu tạm: ' + esc(u.message || ''), 'err'), 'stop');
        const url = u.data && u.data.id ? 'api/DocumentFile/Download?id=' + u.data.id : null;
        const opt = { quiet: true, tables: TABLES };
        if (it.form) { opt.form = Object.assign({}, it.form, url ? { PhotoUrl: url } : {}); } else { opt.json = Object.assign({}, it.json, url ? { photoUrl: url } : {}); }
        return Store.act(it.path, opt).then(r => {
          if (!r.ok && offline()) return 'stop';
          if (!r.ok) UI.toast(`Thao tác lưu tạm lúc ${esc(String(it.at).slice(11, 16))} không ghi được: ${esc(r.message || '')}`, 'err');
          qSet(qGet().slice(1));
          return 'next';
        });
      }).then(x => (x === 'next' ? next() : null));
    };
    return next().finally(() => { flushing = false; if (re) re(); });
  }
  let lastRe = null;
  window.addEventListener('online', () => { if (qGet().length) flush(() => { if (lastRe && document.getElementById('gvMine')) lastRe(); }); });
  /** Gửi 1 thao tác có ảnh: mất sóng (trước / trong khi gửi) → lưu tạm, không chặn thao tác tiếp. */
  function send(m, go, item, done) {
    if (offline()) return enqueue(m, item).then(saved => { go.disabled = false; if (saved) done(null); });
    return upload(m, item.deliveryOrderId).then(url => {
      if (!url) { if (offline()) return send(m, go, item, done); go.disabled = false; return; }
      const opt = { tables: TABLES, quiet: true };
      if (item.form) opt.form = Object.assign({}, item.form, { PhotoUrl: url }); else opt.json = Object.assign({}, item.json, { photoUrl: url });
      return Store.act(item.path, opt).then(r => {
        if (!r.ok && offline()) return enqueue(m, item).then(saved => { go.disabled = false; if (saved) done(null); });
        go.disabled = false;
        if (!r.ok) return UI.toast(esc(r.message || 'Không ghi được'), 'err');
        done(r);
      });
    });
  }

  /** Nhận suất (D-213 f): tổng đếm được; khác số đã xếp → số từng điểm (tổng phải khớp) + lý do. */
  function pick(route, re) {
    const stops = (route.listStop || []).filter(s => ['PLANNED', 'ARRIVED'].includes(s.status));
    const sum = stops.reduce((a, s) => a + (s.loadedMeals != null ? s.loadedMeals : s.plannedMeals || 0), 0);
    UI.modal({ title: 'Đếm và nhận suất', sub: esc(route.routeNo || ''), size: 'md', cls: 'gv-modal',
      body: `<div class="field"><label>Đếm được tổng bao nhiêu suất trên xe? *</label><input class="input" type="number" min="0" step="1" inputmode="numeric" id="gvT"><div class="small muted">Đã xếp lên xe: <b>${n(sum)}</b> suất · ${n(stops.length)} điểm</div></div>
        <div id="gvD" hidden><div class="notice warn mt">${I('alert')}<div id="gvDm"></div></div>
        ${stops.map(s => `<div class="gv-pt"><div class="nm"><b>${esc(s.customerName || '')}</b><div class="small muted">${esc(s.locationName || '')} · đã xếp ${n(s.loadedMeals != null ? s.loadedMeals : s.plannedMeals)}</div></div><input class="input" type="number" min="0" step="1" inputmode="numeric" data-gvq="${esc(s.deliveryOrderId)}" value="${s.loadedMeals != null ? s.loadedMeals : s.plannedMeals || 0}" aria-label="Số suất nhận ${esc(s.customerName || '')}"></div>`).join('')}
        <div class="field mt"><label>Lý do lệch *</label><input class="input" id="gvW" maxlength="500"></div></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="gvGo">Xác nhận đã nhận</button>',
      onMount: (m, close) => {
        const t = m.querySelector('#gvT');
        const diff = () => { const v = t.value; const d = v !== '' && Number(v) !== sum; m.querySelector('#gvD').hidden = !d; if (d) m.querySelector('#gvDm').textContent = `${Number(v) < sum ? 'Thiếu' : 'Thừa'} ${n(Math.abs(Number(v) - sum))} suất so với số đã xếp (${n(sum)}). Đếm lại, hoặc ghi số của từng điểm và lý do.`; };
        t.oninput = diff;
        m.querySelector('#gvGo').onclick = () => {
          if (t.value === '' || !(Number(t.value) > 0)) return UI.toast('Nhập tổng số suất đếm được', 'err');
          const total = Number(t.value), body = { id: route.id, totalQuantity: total };
          if (total !== sum) {
            const items = [...m.querySelectorAll('[data-gvq]')].map(i => ({ deliveryOrderId: i.dataset.gvq, loadedQty: Number(i.value) }));
            if (items.some(i => !(i.loadedQty >= 0))) return UI.toast('Ghi số của từng điểm', 'err');
            if (items.reduce((a, i) => a + i.loadedQty, 0) !== total) return UI.toast('Tổng các điểm chưa bằng tổng đã đếm', 'err');
            const w = m.querySelector('#gvW').value.trim(); if (w.length < 3) return UI.toast('Ghi lý do lệch', 'err');
            Object.assign(body, { listItem: items, reason: w });
          }
          Store.act('DeliveryRoute/Pick', { json: body, tables: TABLES }).then(r => ok(r, 'Đã nhận ' + n(total) + ' suất lên xe', re, close));
        };
      } });
  }

  /** Giao suất (D-213 g, h): khách nhận đủ / số khác; khác kế hoạch → lý do; người nhận chọn từ danh bạ điểm; ảnh bắt buộc; thu khay luôn (tùy chọn, không điền sẵn). */
  function give(stopId, re) {
    Store.query('DeliveryStop/GetHandover', { id: stopId }).then(x => {
      if (!x.ok) return UI.toast(esc(x.message || 'Không tải được dữ liệu giao suất'), 'err');
      const h = x.data || {}, took = h.loadedMeals != null ? h.loadedMeals : h.plannedMeals, plan = h.plannedMeals || 0, trays = (h.listTray || []);
      const people = [...new Set([h.contactName, ...(h.listReceiver || [])].filter(Boolean))];
      UI.modal({ title: 'Giao suất – ' + esc(h.customerName || ''), sub: esc(h.locationName || ''), size: 'md', cls: 'gv-modal',
        body: `<div id="gvF"></div>
          <div class="field"><label>Khách nhận *</label><div class="gv-two" style="margin-top:4px"><label class="btn"><input type="radio" name="gvR" value="full"> Đủ ${n(took)}</label><label class="btn"><input type="radio" name="gvR" value="diff"> Số khác</label></div>${h.orderChange ? `<div class="small mt">${UI.tag(esc(h.orderChange), 'orange')}</div>` : ''}<a href="#" class="lk small" id="gvRc">Đếm trên xe khác số ${n(took)}?</a></div>
          <div id="gvRb" class="gv-box" hidden><div class="form-grid"><div class="field"><label>Đếm trên xe được (suất) *</label><input class="input" type="number" min="0" step="1" inputmode="numeric" id="gvRn"></div><div class="field"><label>Lý do *</label><input class="input" id="gvRw" maxlength="500" placeholder="Bếp cho thêm, rơi vỡ, đếm nhầm lúc nhận…"></div></div><div class="small muted">Không bắt buộc – chỉ ghi khi số thật trên xe khác số máy đã nhận.</div></div>
          <div id="gvDb" hidden><div class="form-grid"><div class="field"><label>Đã giao *</label><input class="input" type="number" min="0" step="1" inputmode="numeric" id="gvQ" value="${took}"><div class="small muted">Không quá ${n(took)} suất đã nhận lên xe</div></div><div class="field"><label>Khách nhận *</label><input class="input" type="number" min="0" step="1" inputmode="numeric" id="gvA"></div></div></div>
          <div class="field" id="gvWb" hidden><label>Lý do khác kế hoạch (${n(plan)} suất) *</label><select class="select" id="gvW"><option value="">— Chọn lý do —</option>${ref('ComplaintCategory').map(z => `<option value="${esc(z.code)}">${esc(z.name || z.code)}</option>`).join('')}</select></div>
          <div class="form-grid"><div class="field"><label>Người nhận *</label><select class="select" id="gvN"><option value="">— Chọn —</option>${people.map(p => `<option>${esc(p)}</option>`).join('')}<option value="*">Người khác…</option></select></div>
          <div class="field"><label>Nhiệt độ lúc giao (°C) *</label><input class="input" type="number" step="0.1" inputmode="decimal" id="gvTp"></div></div>
          <div class="field" id="gvNb" hidden><label>Tên người nhận *</label><input class="input" id="gvNx" maxlength="500"></div>
          <div class="field" id="gvCw" hidden><label>Hành động khắc phục *</label><input class="input" id="gvC" maxlength="500" placeholder="Dưới ${n(h.tempMinC || 60)} °C – hâm lại, báo bếp…"></div>
          <div class="field"><label>Khay / hộp để lại</label><input class="input" type="number" min="0" step="1" inputmode="numeric" id="gvK" value="${Math.ceil(plan * (h.packagingUnitsPerMeal || 0))}"><div class="small muted">Điền sẵn = suất × định mức – sửa theo số thực để lại</div></div>
          ${photoField('Ảnh biên bản giao nhận')}
          ${trays.length ? `<label class="gv-ck"><input type="checkbox" id="gvTc"><span><b>Thu khay luôn tại đây</b><br><span class="small muted">Bỏ trống nếu sẽ quay lại lấy khay sau.</span></span></label>
          <div id="gvTb" class="gv-box" hidden>${trays.map((t, i) => `<div class="gv-pt"><div class="nm"><b>${esc(t.label || t.packagingType)}</b><div class="small muted">Đang ở điểm: ${n(t.atCustomer)}</div></div><input class="input" type="number" min="0" max="${t.atCustomer}" step="1" inputmode="numeric" data-gvr="${i}" placeholder="Thu"><input class="input" type="number" min="0" step="1" inputmode="numeric" data-gvb="${i}" value="0" aria-label="Trong đó hỏng"></div>`).join('')}<div class="small muted">Ô thứ hai: trong đó hỏng</div></div>` : '<div class="small muted mt">Điểm này không còn khay cần thu.</div>'}`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="gvGo">Xác nhận đã giao</button>',
        onMount: (m, close) => {
          wirePhoto(m);
          const $ = s => m.querySelector(s), mode = () => (m.querySelector('[name=gvR]:checked') || {}).value;
          const cid = clientId(), cnt = () => ($('#gvRb').hidden || $('#gvRn').value === '' ? null : Number($('#gvRn').value)), has = () => (cnt() != null && cnt() !== took ? cnt() : took);
          const nums = () => { const d = mode() === 'diff', t = has(); return { q: d ? Number($('#gvQ').value) : t, a: d ? ($('#gvA').value === '' ? null : Number($('#gvA').value)) : t }; };
          const f = () => { $('#gvDb').hidden = mode() !== 'diff'; const v = nums(), t = has(); m.querySelector('[name=gvR][value=full]').parentElement.lastChild.textContent = ' Đủ ' + n(t); $('#gvWb').hidden = !(mode() && v.a != null && v.a !== plan); $('#gvF').innerHTML = flow(n(t), v.a == null || !mode() ? '?' : n(v.a), v.a == null || !mode() ? '?' : n(t - v.a), SUAT); };
          f(); m.querySelectorAll('[name=gvR]').forEach(e => e.onchange = f); $('#gvA').oninput = $('#gvQ').oninput = $('#gvRn').oninput = f;
          $('#gvRc').onclick = e => { e.preventDefault(); $('#gvRb').hidden = !$('#gvRb').hidden; f(); };
          $('#gvN').onchange = () => { $('#gvNb').hidden = $('#gvN').value !== '*'; };
          const low = () => $('#gvTp').value !== '' && Number($('#gvTp').value) < (h.tempMinC || 60); $('#gvTp').oninput = () => { $('#gvCw').hidden = !low(); };
          if ($('#gvTc')) $('#gvTc').onchange = e => { $('#gvTb').hidden = !e.target.checked; };
          $('#gvGo').onclick = () => {
            if (!mode()) return UI.toast('Chọn khách nhận đủ hay số khác', 'err');
            const v = nums();
            if (mode() === 'diff' && (!(v.q > 0) || v.a == null || v.a < 0 || v.a > v.q)) return UI.toast('Khách nhận phải từ 0 đến số đã giao', 'err');
            const c = cnt(); if (c != null && (c < 0 || !Number.isFinite(c))) return UI.toast('Số đếm trên xe không hợp lệ', 'err');
            if (c != null && c !== took && $('#gvRw').value.trim().length < 3) return UI.toast(`Số đếm khác ${n(took)} suất đã nhận – ghi lý do`, 'err');
            if (v.q > has()) return UI.toast(`Không giao quá ${n(has())} suất ${c != null && c !== took ? 'đếm được' : 'đã nhận lên xe'}`, 'err');
            if (v.a !== plan && !$('#gvW').value) return UI.toast('Số nhận khác kế hoạch – chọn lý do', 'err');
            const who = $('#gvN').value === '*' ? $('#gvNx').value.trim() : $('#gvN').value; if (!who) return UI.toast('Chọn hoặc ghi tên người nhận', 'err');
            if ($('#gvTp').value === '') return UI.toast('Nhập nhiệt độ lúc giao', 'err');
            if (low() && !$('#gvC').value.trim()) return UI.toast('Nhiệt độ dưới ngưỡng – ghi hành động khắc phục', 'err');
            if (needPhoto(m)) return UI.toast('Chụp ảnh biên bản giao nhận để xác nhận', 'err');
            const form = { Id: stopId, DeliveredQuantity: v.q, AcceptedQuantity: v.a, ReceiverName: who, TemperatureC: Number($('#gvTp').value), RejectReasonCode: v.a !== plan ? $('#gvW').value : '',
              CorrectiveAction: low() ? $('#gvC').value.trim() : '', PackagingQuantity: $('#gvK').value === '' ? '' : Number($('#gvK').value), ClientEventId: cid };
            if (c != null && c !== took) Object.assign(form, { CountedQuantity: c, CountReason: $('#gvRw').value.trim() });
            let bad = '', k = 0;
            if ($('#gvTc') && $('#gvTc').checked) trays.forEach((t, i) => { const rq = Number(m.querySelector(`[data-gvr="${i}"]`).value) || 0, dm = Number(m.querySelector(`[data-gvb="${i}"]`).value) || 0; if (rq < 0 || rq > t.atCustomer || dm < 0 || dm > rq) bad = `Số khay thu từ 0 đến ${n(t.atCustomer)}, số hỏng không quá số thu`; if (rq > 0) { form[`ListReturn[${k}].PackagingType`] = t.packagingType; form[`ListReturn[${k}].ReturnedQty`] = rq; form[`ListReturn[${k}].DamagedQty`] = dm; k++; } });
            if (bad) return UI.toast(bad, 'err');
            const go = $('#gvGo'); go.disabled = true;
            gps().then(g => send(m, go, { path: 'DeliveryStop/Deliver', form: Object.assign(form, g), deliveryOrderId: h.deliveryOrderId, label: 'Giao suất – ' + (h.customerName || '') },
              r => { if (!r) { close(); if (re) re(); return; } ok(r, r.res && r.res.responseMessage && /gửi lại/.test(r.res.responseMessage) ? r.res.responseMessage : 'Đã giao suất' + (k ? ' và thu khay' : ''), re, close); }));
          };
        } });
    });
  }

  /** Thu khay (D-213 i, j): một phần / nhiều lần / trước hay sau khi giao; không điền sẵn "thu đủ" (nút Thu đủ n chỉ điền khi bấm); còn lại → để ngỏ hoặc để lượt sau. */
  function tray(stopId, re, opt) {
    opt = opt || {};
    Store.query('DeliveryStop/GetHandover', { id: stopId }).then(x => {
      if (!x.ok) return UI.toast(esc(x.message || 'Không tải được khay ở điểm'), 'err');
      const h = x.data || {}, trays = h.listTray || [], at = trays.reduce((a, t) => a + (t.atCustomer || 0), 0);
      if (!trays.length) return UI.toast('Điểm này không còn khay nào cần thu', 'info');
      const REASONS = ['Khách chưa ăn xong', 'Khách chưa rửa khay', 'Không gặp người giao khay', 'Xe hết chỗ'];
      UI.modal({ title: 'Thu khay – ' + esc(h.customerName || ''), sub: esc(h.locationName || ''), size: 'md', cls: 'gv-modal',
        body: `<div id="gvKf"></div>${trays.map((t, i) => `<div class="gv-pt"><div class="nm"><b>${esc(t.label || t.packagingType)}</b><div class="small muted">Đang ở điểm: ${n(t.atCustomer)}</div></div><input class="input" type="number" min="0" max="${t.atCustomer}" step="1" inputmode="numeric" data-gvr="${i}" placeholder="Thu"><input class="input" type="number" min="0" step="1" inputmode="numeric" data-gvb="${i}" value="0" aria-label="Trong đó hỏng"></div>`).join('')}
          <div class="small muted">Ô thứ hai: trong đó hỏng.</div><button class="btn sm mt" type="button" id="gvKa">Thu đủ ${n(at)}</button>
          <div id="gvKr" hidden class="field mt"><label>Còn <span id="gvKl"></span> khay</label><select class="select" id="gvKh"><option value="">Để ngỏ, thu tiếp lúc nào cũng được</option>${REASONS.map(w => `<option>Để lượt sau: ${esc(w.toLowerCase())}</option>`).join('')}</select></div>
          ${photoField('Ảnh biên bản thu khay')}`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="gvGo">Xác nhận khay</button>',
        onMount: (m, close) => {
          wirePhoto(m);
          const cid = clientId(), rows = () => trays.map((t, i) => ({ t, q: m.querySelector(`[data-gvr="${i}"]`).value, b: Number(m.querySelector(`[data-gvb="${i}"]`).value) || 0 }));
          const f = () => { const r = rows(), got = r.some(z => z.q !== '') ? r.reduce((a, z) => a + (Number(z.q) || 0), 0) : null; m.querySelector('#gvKf').innerHTML = flow(n(at), got == null ? '?' : n(got), got == null ? '?' : n(at - got), KHAY); m.querySelector('#gvKr').hidden = !!opt.early || got == null || got >= at; m.querySelector('#gvKl').textContent = got == null ? '' : n(at - got); };
          f(); m.querySelectorAll('[data-gvr]').forEach(e => e.oninput = f);
          m.querySelector('#gvKa').onclick = () => { trays.forEach((t, i) => { m.querySelector(`[data-gvr="${i}"]`).value = t.atCustomer; }); f(); };
          if (opt.full) m.querySelector('#gvKa').click();
          m.querySelector('#gvGo').onclick = () => {
            const r = rows();
            if (r.every(z => z.q === '')) return UI.toast(`Nhập số khay thu được (0 đến ${n(at)})`, 'err');
            const bad = r.find(z => Number(z.q) < 0 || Number(z.q) > z.t.atCustomer || z.b < 0 || z.b > (Number(z.q) || 0));
            if (bad) return UI.toast(`Số khay thu từ 0 đến ${n(bad.t.atCustomer)}, số hỏng không quá số thu`, 'err');
            const leave = m.querySelector('#gvKr').hidden ? '' : m.querySelector('#gvKh').value;
            const list = r.filter(z => Number(z.q) > 0).map(z => ({ packagingType: z.t.packagingType, returnedQty: Number(z.q), damagedQty: z.b }));
            if (!list.length && !leave) return UI.toast('Nhập số khay thu được, hoặc chọn để lượt sau', 'err');
            if (needPhoto(m)) return UI.toast('Chụp ảnh biên bản thu khay để xác nhận', 'err');
            const go = m.querySelector('#gvGo'); go.disabled = true;
            gps().then(g => send(m, go, { path: 'DeliveryStop/CollectTrays', deliveryOrderId: h.deliveryOrderId, label: 'Thu khay – ' + (h.customerName || ''),
              json: { id: stopId, listReturn: list, leaveReason: leave || null, collectorRouteId: opt.collectorRouteId || null, clientEventId: cid, latitude: g.Latitude || null, longitude: g.Longitude || null } },
              x2 => { if (!x2) { close(); if (re) re(); return; } ok(x2, list.length ? 'Đã ghi khay thu về' : 'Đã ghi khay để lượt sau', re, close); }));
          };
        } });
    });
  }

  /** Kết thúc chuyến (D-213 l): điểm chưa giao → Cần giao lại (lý do bắt buộc); khay còn ở điểm → Khay chờ thu. */
  function finish(route, re) {
    const open = (route.listStop || []).filter(s => ['PLANNED', 'ARRIVED'].includes(s.status)), tr = (route.listStop || []).filter(s => !['PLANNED', 'ARRIVED'].includes(s.status) && !s.trayDone && s.traysAtPoint > 0);
    UI.modal({ title: 'Kết thúc chuyến', sub: esc(route.routeNo || ''), size: 'sm', cls: 'gv-modal',
      body: (open.length ? `<div class="notice warn">${I('alert')}<div><b>${n(open.length)} điểm chưa giao</b> sẽ chuyển sang Cần giao lại:<br>${open.map(s => esc(s.customerName + (s.locationName ? ' – ' + s.locationName : ''))).join('<br>')}</div></div><div class="field mt"><label>Lý do chưa giao *</label><input class="input" id="gvX" maxlength="500"></div>` : '')
        + (tr.length ? `<p class="small mt">Khay ở ${n(tr.length)} điểm chuyển sang danh sách Khay cần lấy – tài xế nào lấy cũng được.</p>` : '')
        + (!open.length && !tr.length ? '<p class="small">Mọi điểm đã xong suất và khay.</p>' : ''),
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="gvGo">Kết thúc chuyến</button>',
      onMount: (m, close) => m.querySelector('#gvGo').onclick = () => {
        const w = open.length ? m.querySelector('#gvX').value.trim() : '';
        if (open.length && w.length < 3) return UI.toast('Ghi lý do chưa giao', 'err');
        Store.act('DeliveryRoute/Finish', { form: { Id: route.id, Reason: w }, tables: TABLES }).then(r => ok(r, 'Đã kết thúc chuyến', re, close));
      } });
  }

  /** Cập nhật lại số (D-213 i, j): lý do + ảnh; khóa số suất khi KD đã xác nhận đối soát, khóa khay khi bếp đã kiểm. */
  function correct(route, s, re) {
    const plan = s.plannedMeals || 0;
    UI.modal({ title: 'Cập nhật lại số – ' + esc(s.customerName || ''), sub: esc(s.locationName || ''), size: 'sm', cls: 'gv-modal',
      body: `<div class="form-grid"><div class="field"><label>Khách nhận (suất) *</label><input class="input" type="number" min="0" step="1" inputmode="numeric" id="gvEa" value="${s.accepted != null ? s.accepted : ''}" ${s.mealsLocked ? 'disabled' : ''}><div class="small muted">${s.mealsLocked ? 'Kinh doanh đã xác nhận đối soát – không sửa ở đây' : 'Nhận lên xe cho điểm này: ' + n(s.loadedMeals != null ? s.loadedMeals : plan)}</div></div>
        <div class="field"><label>Khay đã thu *</label><input class="input" type="number" min="0" step="1" inputmode="numeric" id="gvEk" value="${s.traysReturned || 0}" ${s.traysLocked ? 'disabled' : ''}><div class="small muted">${s.traysLocked ? 'Khay đã qua bước kiểm ở bếp – không sửa ở đây' : 'Trong đó hỏng giữ theo lần trước'}</div></div></div>
        <div class="field" id="gvEwb" hidden><label>Lý do khác kế hoạch (${n(plan)}) *</label><select class="select" id="gvEc"><option value="">— Chọn lý do —</option>${ref('ComplaintCategory').map(z => `<option value="${esc(z.code)}">${esc(z.name || z.code)}</option>`).join('')}</select></div>
        <div class="field mt"><label>Lý do sửa *</label><input class="input" id="gvEw" maxlength="500"></div>${photoField('Ảnh biên bản đã sửa')}`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="gvGo">Lưu số mới</button>',
      onMount: (m, close) => {
        wirePhoto(m);
        const a = m.querySelector('#gvEa'), k = m.querySelector('#gvEk'), fx = () => { m.querySelector('#gvEwb').hidden = s.mealsLocked || a.value === '' || Number(a.value) === plan; };
        a.oninput = fx; fx();
        m.querySelector('#gvGo').onclick = () => {
          const av = Number(a.value), kv = Number(k.value), dA = !s.mealsLocked && av !== s.accepted, dK = !s.traysLocked && kv !== (s.traysReturned || 0);
          if (!dA && !dK) return UI.toast('Chưa đổi số nào', 'err');
          if (dA && (a.value === '' || av < 0)) return UI.toast('Số khách nhận không hợp lệ', 'err');
          if (dA && av !== plan && !m.querySelector('#gvEc').value) return UI.toast('Số nhận khác kế hoạch – chọn lý do', 'err');
          const w = m.querySelector('#gvEw').value.trim(); if (w.length < 3) return UI.toast('Ghi lý do sửa', 'err');
          if (needPhoto(m)) return UI.toast('Chụp ảnh biên bản đã sửa để xác nhận', 'err');
          const body = { id: s.stopId, reason: w };
          if (dA) Object.assign(body, { acceptedQuantity: av, rejectReasonCode: av !== plan ? m.querySelector('#gvEc').value : null });
          upload(m, s.deliveryOrderId).then(url => { if (!url) return; body.photoUrl = url;
            const go = () => Store.act('DeliveryStop/Correct', { json: body, tables: TABLES }).then(r => ok(r, 'Đã lưu số mới', re, close));
            if (!dK) return go();
            // Khay: số mới theo loại đầu tiên của điểm (khay một loại là thường gặp) – lấy loại từ GetHandover.
            Store.query('DeliveryStop/GetHandover', { id: s.stopId }).then(x => { const t = ((x.data || {}).listTray || [])[0]; body.listTray = [{ packagingType: t ? t.packagingType : null, returnedQty: kv, damagedQty: 0 }]; go(); });
          });
        };
      } });
  }

  /** Ảnh biên bản của điểm (giao suất, thu khay, sửa số) + lịch sử sửa. */
  function photos(s) {
    const list = s.listPhoto || [];
    UI.modal({ title: 'Biên bản – ' + esc(s.customerName || ''), sub: esc(s.locationName || ''), size: 'md',
      body: `<p class="small muted" style="margin-top:0">${s.receiverName ? 'Người nhận ' + esc(s.receiverName) + ' · ' : ''}khách nhận ${n(s.accepted)} suất · khay thu ${n(s.traysReturned)}${s.remark ? ' · ' + esc(s.remark) : ''}</p>
        <div class="gv-ph">${list.map((p, i) => `<figure><div data-gvimg="${i}" class="small muted">Đang tải ảnh…</div><figcaption>${esc(p.kind || '')} · ${esc(hm(p.at))}</figcaption></figure>`).join('') || '<div class="muted">Chưa có ảnh.</div>'}</div>
        ${(s.listCorrection || []).length ? `<p class="small mt"><b>Lịch sử sửa</b><br>${s.listCorrection.map(esc).join('<br>')}</p>` : ''}`,
      foot: '<button class="btn" data-close>Đóng</button>',
      onMount: m => list.forEach((p, i) => { const id = (/[?&]id=([0-9a-f-]{36})/i.exec(p.url || '') || [])[1]; const box = m.querySelector(`[data-gvimg="${i}"]`);
        if (!id) { box.textContent = 'Không mở được ảnh'; return; }
        Store.blob('DocumentFile/Download', { id }).then(b => { if (!box.isConnected) return; if (!b) { box.textContent = 'Không mở được ảnh'; return; } const img = document.createElement('img'); img.alt = 'Ảnh biên bản ' + (p.kind || ''); img.src = URL.createObjectURL(b); box.replaceWith(img); }); }) });
  }
  APP.gvTrip = { pick, give, tray, finish, correct, photos, TABLES };

  // ---------------------------------------------------------------- Chuyến của tôi
  const STEPS = [['Nhận suất', 'Đếm suất trên xe, ghi tổng số'], ['Xuất bến', 'Đo nhiệt độ thùng, từ 60 °C mới đi'], ['Giao và thu khay', 'Đi điểm nào trước cũng được; thu khay trước, cùng lúc hoặc sau khi giao'], ['Xong chuyến', 'Khay chưa lấy để lượt sau']];
  const steps = k => `<ol class="gv-steps" aria-label="Các bước của chuyến">${STEPS.map((x, i) => `<li class="${i < k ? 'y' : i === k ? 'on' : ''}"><span>${i < k ? I('check') : i + 1}</span><div><b>${x[0]}</b><small>${x[1]}</small></div></li>`).join('')}</ol>`;
  const phase = r => r.status === 'Planned' ? 'PLAN' : r.status === 'Loading' ? (r.picked ? 'TOOK' : 'LOADED') : r.status === 'InTransit' ? ((r.listStop || []).some(s => ['PLANNED', 'ARRIVED'].includes(s.status)) ? 'GO' : 'TRAY') : 'DONE';
  const dist = (a, b) => Math.hypot((a.latitude || 0) - (b.latitude || 0), (a.longitude || 0) - (b.longitude || 0));

  APP.register('log-my-trip', (el, f, p) => {
    f = f || FN['log-my-trip']; css();
    if (!st.date) st.date = today();
    if (p && /^\d{4}-\d{2}-\d{2}$/.test(p.date || '')) st.date = p.date;
    if (p && p.tab) st.tab = ['back', 'week'].includes(p.tab) ? p.tab : 'now';
    el.innerHTML = APP.header(f, '', { noNote: true, noSub: true }) + '<div id="gvMine" class="gv-wrap"><div class="card panel small muted">Đang tải…</div></div>';
    const re = () => APP.SCREENS['log-my-trip'](el, f, {});
    lastRe = re;
    const box = el.querySelector('#gvMine');
    flush(); // GAP-GV-04: còn thao tác lưu tạm mà đã có sóng → gửi lại
    const canGo = Store.perm('log-route').edit === true || Store.perm('log-my-trip').edit === true;
    Promise.all([Store.query('DeliveryRoute/GetMyTrack', { date: st.date }), Store.query('DeliveryRoute/GetMyTrayPending', {})]).then(([x, y]) => {
      if (!box.isConnected) return;
      const back = (y.ok && y.data) || [];
      const q = qGet();
      const queued = q.length ? `<div class="notice warn mb">${I('alert')}<div><b>${n(q.length)} thao tác đang lưu tạm trên máy</b> (${q.map(z => esc(z.label || '')).join(', ')}) – tự gửi khi có sóng.${offline() ? '' : ' <a href="#" class="lk" id="gvQf">Gửi ngay</a>'}</div></div>` : '';
      const tabs = queued + `<div class="gv-tabs" role="tablist"><button type="button" class="${st.tab === 'now' ? 'on' : ''}" data-gvt="now">Hôm nay</button><button type="button" class="${st.tab === 'back' ? 'on' : ''}" data-gvt="back">Khay cần lấy${back.length ? ` <i class="w">${n(back.length)}</i>` : ''}</button><button type="button" class="${st.tab === 'week' ? 'on' : ''}" data-gvt="week">Lịch tuần</button></div>`;
      const wireTabs = () => { box.querySelectorAll('[data-gvt]').forEach(b => b.onclick = () => { st.tab = b.dataset.gvt; re(); }); const qf = box.querySelector('#gvQf'); if (qf) qf.onclick = e => { e.preventDefault(); flush(re); }; };
      if (st.tab === 'week') { box.innerHTML = tabs + '<div id="gvWk"><div class="card panel small muted">Đang tải…</div></div>'; wireTabs(); weekTab(box.querySelector('#gvWk')); return; }
      if (st.tab === 'back') {
        const routesNow = ((x.ok && x.data && x.data.listRoute) || []).filter(r => r.status === 'InTransit');
        box.innerHTML = tabs + (back.map(z => `<div class="gv-stop tr"><div class="hd"><div><b>${esc(z.customerName || '')}${z.locationName ? ' – ' + esc(z.locationName) : ''}</b><div class="small muted">Còn ${n(z.trays)} khay${z.fromRouteNo ? ' · từ chuyến ' + esc(z.fromRouteNo) : ''}${z.reason ? ' · ' + esc(z.reason) : ''}</div>${z.address ? `<div class="small muted">${esc(z.address)}</div>` : ''}</div>${z.driverId ? UI.tag('Giao cho tôi', 'blue') : ''}${z.overdue ? ' ' + UI.tag('Quá hạn thu', 'orange') : ''}</div>
          <div class="gv-two">${z.stopId && canGo ? `<button class="btn primary" data-gvbk="${esc(z.stopId)}">${I('box')} Ghi khay đã lấy</button>` : ''}${z.address ? `<a class="btn" target="_blank" rel="noopener" href="https://www.google.com/maps/dir/?api=1&destination=${encodeURIComponent(z.address)}">Chỉ đường</a>` : ''}</div></div>`).join('')
          || '<div class="card panel empty">Không còn khay nào cần quay lại lấy.</div>');
        wireTabs();
        box.querySelectorAll('[data-gvbk]').forEach(b => b.onclick = () => tray(b.dataset.gvbk, re, { collectorRouteId: (routesNow[0] || {}).id }));
        return;
      }
      const nav = `<div class="row-flex mb" style="gap:8px;flex-wrap:wrap"><span class="row-flex" style="gap:4px"><button type="button" class="btn sm" data-gvd="-1" aria-label="Ngày trước">‹</button><span class="small" style="min-width:92px;text-align:center"><b>${st.date === today() ? 'Hôm nay ' : ''}${esc(U.date(st.date).slice(0, 5))}</b></span><button type="button" class="btn sm" data-gvd="1" aria-label="Ngày sau">›</button></span></div>`;
      const wire = () => { wireTabs(); box.querySelectorAll('[data-gvd]').forEach(b => b.onclick = () => { st.date = U.addDays(st.date, +b.dataset.gvd); st.shift = ''; re(); }); };
      if (!x.ok) { box.innerHTML = tabs + nav + `<div class="card panel muted">${esc(x.message || 'Không tải được chuyến của bạn')}</div>`; wire(); return; }
      const routes = (x.data && x.data.listRoute) || [];
      if (APP.logTrack && APP.logTrack.track) APP.logTrack.track(routes, st.date === U.day(new Date())); // DRV-TRACK-1: điện thoại tài xế tự gửi vị trí khi chuyến Đang giao
      if (!routes.length) {
        box.innerHTML = tabs + nav + `<div class="gv-now"><small>Việc bây giờ</small><b>Chưa có chuyến, anh / chị chưa phải làm gì</b><p>Chuyến hiện ở đây sau khi Quản lý giao vận lập chuyến và gán tài xế. Tài khoản chưa gắn với nhân viên tài xế thì báo quản trị.</p></div>` + steps(-1);
        wire(); return;
      }
      const sk = r => r.shiftId || '-';
      const cas = []; routes.forEach(r => { if (!cas.some(c => c.k === sk(r))) cas.push({ k: sk(r), n: r.shiftName || 'Cả ngày', r }); });
      if (!cas.some(c => c.k === st.shift)) st.shift = (cas.find(c => routes.some(r => sk(r) === c.k && r.status !== 'Completed')) || cas[cas.length - 1]).k;
      const mine = routes.filter(r => sk(r) === st.shift);
      const casBar = cas.length > 1 ? `<div class="gv-cas" role="group" aria-label="Ca giao">${cas.map(c => `<button type="button" class="${c.k === st.shift ? 'on' : ''}" data-gvc="${esc(c.k)}">${esc(c.n)}</button>`).join('')}</div>` : '';
      box.innerHTML = tabs + nav + casBar + mine.map(r => (r.status === 'InTransit' ? `<div class="notice mt" data-trk="${esc(r.id)}" hidden></div>` : '') + tripHtml(r, canGo)).join(''); // DRV-TRACK-1: dòng "Đang gửi vị trí" + tạm dừng
      wire();
      box.querySelectorAll('[data-gvc]').forEach(b => b.onclick = () => { st.shift = b.dataset.gvc; st.flt = 'all'; re(); });
      box.querySelectorAll('[data-gvf]').forEach(b => b.onclick = () => { st.flt = b.dataset.gvf; re(); });
      const R = id => routes.find(r => r.id === id), S = (rid, sid) => (R(rid).listStop || []).find(s => s.stopId === sid);
      box.querySelectorAll('[data-gva]').forEach(b => b.onclick = () => {
        const [a, rid, sid] = b.dataset.gva.split(':'), r = R(rid);
        if (a === 'pick') return pick(r, re);
        if (a === 'go') return APP.logToday && APP.logToday.dispatch ? APP.logToday.dispatch(r.id, r, re) : null;
        if (a === 'end') return finish(r, re);
        if (a === 'give') return give(sid, re);
        if (a === 'tray') return tray(sid, re, { early: S(rid, sid).status !== 'DELIVERED' });
        if (a === 'full') return tray(sid, re, { full: true });
        if (a === 'edit') return correct(r, S(rid, sid), re);
        if (a === 'view') return photos(S(rid, sid));
        if (a === 'fail') return failDlg(sid, re);
      });
    });
  });

  function tripHtml(r, can) {
    const stops = r.listStop || [], ph = phase(r);
    const wait = stops.filter(s => ['PLANNED', 'ARRIVED'].includes(s.status)), trayWait = stops.filter(s => !['PLANNED', 'ARRIVED'].includes(s.status) && !s.trayDone);
    const took = stops.reduce((a, s) => a + (s.loadedMeals != null ? s.loadedMeals : s.plannedMeals || 0), 0), acc = stops.reduce((a, s) => a + (s.accepted || 0), 0);
        const bt = (a, label, cls) => can ? `<button type="button" class="btn ${cls || ''}" data-gva="${a}">${label}</button>` : '';
    const NOW = {
      PLAN: ['Chờ xếp xe, chưa phải làm gì', 'Bếp chia đủ suất và điều phối xếp lên xe thì nút nhận suất hiện ở đây.', ''],
      LOADED: ['Đếm và nhận suất', 'Đếm số suất trên xe rồi ghi tổng số vào máy.', bt('pick:' + r.id, 'Đếm và nhận suất', 'primary')],
      TOOK: ['Đo nhiệt độ và xuất bến', `Đã nhận ${n(r.pickedMeals != null ? r.pickedMeals : took)} suất. Đo nhiệt độ thùng trước khi đi (từ 60 °C).`, bt('go:' + r.id, 'Đo nhiệt độ và xuất bến', 'primary') + `<div class="gv-two">${bt('pick:' + r.id, 'Đếm lại số đã nhận', 'sm')}</div>`],
      GO: [`Còn ${n(wait.length)} điểm chưa giao${trayWait.length ? `, ${n(trayWait.length)} điểm chờ khay` : ''}`, 'Chọn điểm nào trước cũng được. Khay thu trước, cùng lúc hoặc sau khi giao đều được.', `<div class="gv-two">${bt('end:' + r.id, 'Kết thúc chuyến…')}</div>`],
      TRAY: [`Đã giao hết suất, còn ${n(trayWait.length)} điểm chờ khay`, 'Lấy khay điểm nào trước cũng được, hoặc kết thúc chuyến và để lượt sau.', `<div class="gv-two">${bt('end:' + r.id, 'Kết thúc chuyến…')}</div>`],
      DONE: ['Chuyến đã xong', r.trayWaitPoints ? `Khay ở ${n(r.trayWaitPoints)} điểm để lượt sau – xem tab Khay cần lấy.` : 'Không còn việc nào ở chuyến này.', ''],
    }[ph];
    const tag = { PLAN: UI.tag('Chờ xếp xe', 'orange'), LOADED: UI.tag('Đã xếp – chờ nhận suất', 'orange'), TOOK: UI.tag('Đã nhận suất', 'blue'), GO: UI.tag('Đang giao', 'blue'), TRAY: UI.tag('Đã giao hết – còn chờ khay', 'orange'), DONE: UI.tag('Đã xong', 'green') }[ph];
    const go = ph === 'GO' || ph === 'TRAY', FL = { all: () => true, wait: s => ['PLANNED', 'ARRIVED'].includes(s.status), tray: s => s.traysAtPoint > 0 && !s.trayDone, done: s => s.status === 'FAILED' || (s.status === 'DELIVERED' && s.trayDone) };
    const flt = go && FL[st.flt] ? st.flt : 'all', shown = stops.filter(FL[flt]);
    // Gợi ý "đang gần nhất": từ điểm vừa giao (hoặc điểm đầu) – chỉ khi các điểm có tọa độ.
    const last = stops.filter(s => s.status === 'DELIVERED' && s.latitude != null).sort((a, b) => String(b.actualArrival || '').localeCompare(String(a.actualArrival || '')))[0];
    const withGeo = wait.filter(s => s.latitude != null && s.longitude != null);
    const near = ph === 'GO' && last && withGeo.length ? withGeo.sort((a, b) => dist(a, last) - dist(b, last))[0] : null;
    const card = s => {
      const open = ['PLANNED', 'ARRIVED'].includes(s.status), at = s.traysAtPoint || 0;
      const c = s.status === 'FAILED' ? 'fl' : s.status === 'DELIVERED' ? (s.trayDone ? 'ok' : 'tr') : '';
      const tg = s.status === 'FAILED' ? UI.tag('Không giao được', 'red') : s.status === 'DELIVERED' ? (s.trayDone ? UI.tag('Xong điểm', 'green') : UI.tag('Chờ khay', 'orange')) : ph === 'GO' ? UI.tag(s.late ? 'Chưa giao · trễ' : 'Chưa giao', s.late ? 'orange' : '') : '';
      const meals = s.loadedMeals != null ? s.loadedMeals : s.plannedMeals;
      let h = `<div class="gv-stop ${c}"><div class="hd"><div><b>${esc(s.customerName || '')}${s.locationName ? ' – ' + esc(s.locationName) : ''}</b><div class="small muted">${n(meals)} suất${at ? ' · khay ở điểm: ' + n(at) : ''}${s.windowEnd ? ' · nhận đến ' + esc(hm(s.windowEnd)) : ''}</div>${s.address ? `<div class="small muted">${esc(s.address)}</div>` : ''}${s.orderChange ? `<div class="mt">${UI.tag(esc(s.orderChange), 'orange')}</div>` : ''}${s.recountDiff ? `<div class="small muted">Đếm trên xe ${s.recountDiff > 0 ? '+' : ''}${n(s.recountDiff)} suất${s.recountReason ? ' – ' + esc(s.recountReason) : ''}</div>` : ''}</div>${tg}</div>`;
      if (s === near && flt !== 'tray') h += '<div class="small muted mt">Gợi ý: đang gần nhất</div>';
      if (s.status === 'DELIVERED') {
        h += `<div class="lbl">Suất ăn</div>${flow(n(meals), n(s.accepted), n((meals || 0) - (s.accepted || 0)), SUAT)}`
          + `<div class="lbl">Khay</div>${flow(n(at + (s.traysReturned || 0)), n(s.traysReturned), n(at), KHAY)}`
          + `<div class="gv-cks"><span class="y">${I('check')} Đã xác nhận suất</span><span class="${s.trayDone ? 'y' : ''}">${s.trayDone ? I('check') + ' Đã xác nhận khay' : s.traysReturned ? I('box') + ' Khay chưa đủ' : I('box') + ' Chưa xác nhận khay'}</span>${(s.listPhoto || []).length ? `<a href="#" class="lk" data-gva="view:${r.id}:${s.stopId}">${n(s.listPhoto.length)} ảnh biên bản</a>` : ''}</div>`
          + ((s.listCorrection || []).length ? `<div class="small muted">Đã sửa: ${esc(s.listCorrection[s.listCorrection.length - 1])}</div>` : '');
      } else if (s.traysReturned) h += `<div class="lbl">Khay thu trước khi giao</div>${flow(n(at + s.traysReturned), n(s.traysReturned), n(at), KHAY)}`;
      if (s.status === 'FAILED' && s.failReason) h += `<div class="small bad mt">${esc(s.failReason)}</div>`;
      if (go && open) h += `<div class="gv-two">${bt(`give:${r.id}:${s.stopId}`, I('check') + ' Giao suất', 'primary')}${at ? bt(`tray:${r.id}:${s.stopId}`, I('box') + ' Thu khay') : ''}</div><div class="gv-mini">${s.address ? `<a class="btn" target="_blank" rel="noopener" href="https://www.google.com/maps/dir/?api=1&destination=${encodeURIComponent(s.address)}">Chỉ đường</a>` : ''}${bt(`fail:${r.id}:${s.stopId}`, 'Không giao được', 'danger')}</div>`;
      if ((go || ph === 'DONE') && s.status === 'FAILED' && at) h += `<div class="gv-two">${bt(`tray:${r.id}:${s.stopId}`, I('box') + ' Thu khay')}</div>`;
      if ((go || ph === 'DONE') && s.status === 'DELIVERED' && !s.trayDone && at) h += `<div class="gv-two">${bt(`full:${r.id}:${s.stopId}`, I('box') + ' Thu đủ ' + n(at), 'primary')}${bt(`tray:${r.id}:${s.stopId}`, 'Số khác…')}</div>`;
      if (s.status === 'DELIVERED' && !(s.mealsLocked && s.traysLocked)) h += `<div class="gv-two">${bt(`edit:${r.id}:${s.stopId}`, 'Cập nhật lại số', 'sm')}</div>`;
      return h + '</div>';
    };
    return `<div class="gv-now"><small>Việc bây giờ</small><b>${NOW[0]}</b><p>${NOW[1]}</p>${NOW[2]}</div>`
      + steps({ PLAN: 0, LOADED: 0, TOOK: 1, GO: 2, TRAY: 2, DONE: 4 }[ph])
      + `<div class="card panel mb"><div class="spread"><b style="font-size:16px">${esc(r.routeNo || '')}</b>${tag}</div><div class="small muted">${esc(r.vehicleName || '')}${r.actualStart ? ' · xuất bến ' + hm(r.actualStart) : r.plannedStart ? ' · xuất bến dự kiến ' + hm(r.plannedStart) : ''} · ${n(stops.length)} điểm · ${n(stops.reduce((a, s) => a + (s.plannedMeals || 0), 0))} suất${r.dispatchTemperature != null ? ' · ' + U.num(r.dispatchTemperature, 1) + ' °C' : ''}</div>
        ${r.picked || ['InTransit', 'Completed'].includes(r.status) ? flow(n(took), n(acc), n(Math.max(0, took - acc)), ['Suất nhận đi', 'Khách đã nhận', 'Còn trên xe']) : ''}</div>`
      + (go ? `<div class="gv-flt" role="group" aria-label="Lọc điểm giao">${[['all', 'Tất cả'], ['wait', 'Chưa giao'], ['tray', 'Còn khay'], ['done', 'Đã xong']].map(z => `<button type="button" class="${flt === z[0] ? 'on' : ''}" data-gvf="${z[0]}">${z[1]} <small>${n(stops.filter(FL[z[0]]).length)}</small></button>`).join('')}</div>` : '')
      + (shown.length ? shown.map(card).join('') : '<div class="card panel empty">Không có điểm nào trong mục này.</div>');
  }

  /** GV-2.5: Lịch tuần – chuyến của tôi theo kế hoạch giao vận đã công bố (◀ ▶ tuần). */
  function weekTab(box) {
    const monday = d => { const x = new Date(d + 'T00:00:00'); const k = (x.getDay() + 6) % 7; return U.addDays(d, -k); };
    if (!st.week) st.week = monday(st.date || today());
    Store.query('DeliveryPlan/GetMyWeek', { weekStart: st.week }).then(x => {
      if (!box.isConnected) return;
      const w = (x.ok && x.data) || {}, trips = w.listTrip || [];
      const nav = `<div class="row-flex mb" style="gap:4px"><button type="button" class="btn sm" data-gvw="-7" aria-label="Tuần trước">‹</button><span class="small" style="min-width:150px;text-align:center"><b>Tuần ${esc(U.date(st.week).slice(0, 5))} – ${esc(U.date(U.addDays(st.week, 6)).slice(0, 5))}</b></span><button type="button" class="btn sm" data-gvw="7" aria-label="Tuần sau">›</button></div>`;
      const body = !x.ok ? `<div class="card panel muted">${esc(x.message || 'Không tải được lịch tuần')}</div>`
        : !w.published ? '<div class="card panel empty">Kế hoạch giao vận tuần này chưa công bố – lịch hiện ở đây khi Quản lý giao vận công bố.</div>'
        : !trips.length ? '<div class="card panel empty">Tuần này anh / chị không có chuyến nào trong kế hoạch.</div>'
        : trips.map(t => `<div class="gv-stop"><div class="hd"><div><b>${esc(U.date(t.date).slice(0, 5))} · ${esc(t.shiftName || 'Cả ngày')}${t.loopNo > 1 ? ' · vòng ' + n(t.loopNo) : ''}</b><div class="small muted">${esc(t.vehicleName || '')}${t.departTime ? ' · xuất bến ' + esc(String(t.departTime).slice(0, 5)) : ''} · ${n(t.points)} điểm · ${n(t.meals)} suất</div><div class="small">${(t.listPoint || []).map(esc).join(' → ')}</div></div></div></div>`).join('');
      box.innerHTML = nav + body + '<p class="small muted mt">Lịch theo kế hoạch tuần – chuyến thật trong ngày có thể đổi, xem tab Hôm nay.</p>';
      box.querySelectorAll('[data-gvw]').forEach(b => b.onclick = () => { st.week = U.addDays(st.week, +b.dataset.gvw); weekTab(box); });
    });
  }

  function failDlg(stopId, re) {
    const reasons = ref('DeliveryFailReason');
    UI.modal({ title: 'Không giao được', size: 'sm', cls: 'gv-modal',
      body: `<div class="field"><label>Lý do *</label><select class="select" id="gvFr"><option value="">— Chọn lý do —</option>${reasons.map(z => `<option value="${esc(z.name || z.code)}">${esc(z.name || z.code)}</option>`).join('')}</select></div><div class="field mt"><label>Ghi chú</label><input class="input" id="gvFn" maxlength="500"></div><div class="small muted mt">Điểm chuyển sang tab "Cần giao lại" của Giao hàng hôm nay; điều phối được báo ngay.</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn danger" id="gvGo">Ghi nhận</button>',
      onMount: (m, close) => m.querySelector('#gvGo').onclick = () => {
        const r = m.querySelector('#gvFr').value, nt = m.querySelector('#gvFn').value.trim(); if (!r) return UI.toast('Chọn lý do', 'err');
        const geo = APP.logTrack ? APP.logTrack.geo : () => Promise.resolve({});
        geo().then(g => Store.act('DeliveryStop/Fail', { form: Object.assign({ Id: stopId, Reason: nt ? r + ' – ' + nt : r }, g), tables: TABLES }).then(x => ok(x, 'Đã báo điều phối – điểm sang Cần giao lại', re, close)));
      } });
  }
})();

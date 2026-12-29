/* NOTIFY-WEB-1 (D-208 e, f – docs/claude/NOTIFY_WEB_CHANNEL.md): hộp Thông báo của chính người đăng nhập.
 * Bot Telegram đã bỏ → mọi tin nhắc / báo cho từng người nằm ở kênh WEB; chuông hiện tab "Thông báo" (tin của tôi) cạnh tab "Cảnh báo".
 *  - Đọc: OutboundMessage/GetMine (chỉ tin của mình, 30 ngày). Đánh dấu đã đọc: OutboundMessage/MarkRead (1 tin hoặc tất cả).
 *  - Bấm tin → mở màn theo mã mẫu / tiền tố khóa sự kiện (§4); không có màn hoặc không có quyền → Trang chủ.
 *  PUSH-1: đẩy ra điện thoại qua Firebase – OutboundMessage/GetPushConfig · RegisterPush · UnregisterPush.
 *  - Thư viện Firebase nằm trong assets/vendor/firebase (không phụ thuộc mạng ngoài), chỉ nạp khi cần lấy mã máy.
 *  - Chưa cho phép → hộp Thông báo có nút "Bật thông báo trên máy này" (phải do người dùng bấm – trình duyệt yêu cầu).
 *  - Đã cho phép → mỗi lần mở ứng dụng tự làm mới mã máy. Tin tới lúc ứng dụng đang mở → tải lại hộp + báo nổi.
 *  - Tin tới lúc ứng dụng đóng → sw.js hiện thông báo; bấm vào mở Trang chủ kèm ?thongbao=1 → tự mở hộp Thông báo. */
(function () {
  const { esc, icon: I } = UTIL;
  const box = { list: null, unread: 0, at: 0, busy: false };
  // Mã mẫu → màn (so khớp theo tiền tố, dòng trên ưu tiên).
  const BY_TYPE = [['WORK_TASK', 'home'], ['APPROVAL', 'wf-inbox'], ['QC_HOLD', 'home'], ['QC_REVIEW', 'home'], ['QC_INCOMING', 'qc-inspection'], ['CORE_TEMP', 'prod-kitchen-today'],
    ['FOODSAFETY', 'qc-checklist-result'], ['CHECKLIST', 'qc-checklist-result'], ['IOT_', 'qc-temperature'], ['TRIP_', 'log-route'], ['ROUTE_', 'log-my-trip'], ['PO_', 'scm-purchase'],
    ['MENU_', 'menu-menu'], ['PLAN_', 'prod-plan'], ['COMPLAINT', 'log-complaint'], ['SHIFT', 'hr-my?me=1'], ['SWAP', 'hr-my?me=1'], ['LEAVE', 'hr-my?me=1'], ['ATTENDANCE', 'hr-attendance'], ['AGENT', 'int-log']];
  // Tiền tố khóa sự kiện của tin soạn sẵn (MANUAL_TEXT) → màn (§4).
  const BY_KEY = [['ACCOUNT_LOCK_DAILY', 'adm-user'], ['SHIFT_WEEK_REMIND', 'hr-shift-assign'], ['SWAP_CONSENT_RESULT', 'hr-leave'], ['ORDER_MISSING_CUTOFF', 'crm-order'], ['ORDER_WEEK_AUTO', 'crm-order-week'],
    ['MENU_SUBMIT', 'menu-menu'], ['MENU_CHANGE_RELEASED', 'menu-change-request'], ['BILLING_', 'crm-billing'], ['ACC_VOUCHER_DIGEST', 'acc-voucher'], ['ACC_PERIOD_REMIND', 'acc-period'],
    ['PR_AUTO_PO', 'scm-purchase'], ['PACKAGING_', 'log-packaging-norm'], ['SUPPLIER_RETURN', 'scm-supplier-return'], ['RECON_PROMPT', 'crm-reconciliation'], ['MINSTOCK', 'scm-inv-balance'],
    ['KSHOLD', 'scm-kstore'], ['KLEFT', 'scm-kstore'], ['KRECV', 'scm-kstore'], ['PCHK', 'scm-prep'], ['WASTEALERT', 'prod-waste']];
  const hit = (map, v) => { const k = String(v || '').toUpperCase(); const m = k && map.find(x => k.startsWith(x[0])); return m ? m[1] : ''; };
  function target(m) {
    // U21 (KHT-ALL): tin có link nội bộ (#/màn?tuần&bước) → mở đúng chỗ; không có quyền màn đó → theo bảng khóa / mẫu như cũ.
    const own = /^#\/[\w-]+/.test(m.link || '') ? m.link.slice(2) : '';
    if (own && APP.FN && APP.FN[own.split('?')[0]] && Store.perm(own.split('?')[0]).access !== false) return own;
    const to = hit(BY_KEY, m.eventKey) || hit(BY_TYPE, m.messageType) || 'home';
    const id = to.split('?')[0];
    return APP.FN && APP.FN[id] && Store.perm(id).access !== false ? to : 'home';
  }
  const two = n => (n < 10 ? '0' : '') + n;
  function when(v) {
    const d = new Date(v); if (isNaN(d)) return '';
    const mins = Math.round((Date.now() - d) / 60000);
    if (mins < 1) return 'Vừa xong'; if (mins < 60) return mins + ' phút trước'; if (mins < 24 * 60 && d.getDate() === new Date().getDate()) return two(d.getHours()) + ':' + two(d.getMinutes()) + ' hôm nay';
    return two(d.getHours()) + ':' + two(d.getMinutes()) + ' ' + two(d.getDate()) + '/' + two(d.getMonth() + 1);
  }
  function pull(force) {
    if (!Store.isLive || box.busy || (!force && Date.now() - box.at < 27000)) return Promise.resolve();
    if (((window.DC_HOST || {}).user || {}).mustChangePassword) return Promise.resolve();
    box.busy = true;
    return Store.query('OutboundMessage/GetMine', { take: 50 }).then(x => {
      box.busy = false; box.at = Date.now();
      const d = x && x.ok && (x.data || (x.raw && x.raw.data)); if (!d) return;
      box.list = d.listItem || []; box.unread = d.unread || 0;
      APP.inboxUnread = box.unread; APP.updateCounts && APP.updateCounts();
    }).catch(() => { box.busy = false; });
  }
  const row = m => `<div class="alert nb-item ${m.isRead ? 'nb-read' : ''}" data-nb="${m.id}" role="button" tabindex="0"><div class="alert-ico ${m.level === 'URGENT' ? 'red' : m.isRead ? 'gray' : 'green'}">${I(m.level === 'URGENT' ? 'alert' : 'bell')}</div><div class="alert-copy"><b>${esc(m.title || 'Thông báo')}</b>${(m.lines || []).slice(0, 4).map(l => `<small>${esc(l)}</small>`).join('')}<small class="nb-time">${m.level === 'URGENT' ? 'Khẩn · ' : ''}${when(m.queuedAt)}</small></div>${m.isRead ? '' : '<span class="nb-dot" title="Chưa đọc"></span>'}</div>`;
  function html() {
    if (!box.list) return '<div class="empty">Đang tải thông báo…</div>';
    if (!box.list.length) return pushBar() + '<div class="empty">Chưa có thông báo nào trong 30 ngày gần đây</div>';
    return pushBar() + `<div class="nb-bar"><span class="small muted">${box.unread ? box.unread + ' tin chưa đọc' : 'Đã đọc hết'}</span>${box.unread ? '<button class="btn sm" data-nb-all>Đánh dấu đã đọc hết</button>' : ''}</div><div class="alert-list">${box.list.map(row).join('')}</div>`;
  }
  function mark(id) {
    // Store.act nhận đối tượng thường ở form (tự dựng biểu mẫu) – không đưa FormData.
    return Store.act('OutboundMessage/MarkRead', { form: id ? { id } : {}, quiet: true }).then(() => {
      (box.list || []).forEach(m => { if (!id || m.id === id) { if (!m.isRead) box.unread = Math.max(0, box.unread - 1); m.isRead = true; } });
      if (!id) box.unread = 0;
      APP.inboxUnread = box.unread; APP.updateCounts && APP.updateCounts();
    });
  }
  function mount(pane, close) {
    if (!pane) return;
    const draw = () => { pane.innerHTML = html(); };
    pane.onclick = e => {
      if (e.target.closest('[data-nb-push]')) { pushOn(true).then(draw); return; }
      const tb = e.target.closest('[data-nb-test]'); if (tb) { tb.disabled = true; Store.act('OutboundMessage/TestPush', { form: {} }).then(r => { tb.disabled = false; if (r && r.ok) { UI.toast(esc(r.message || (r.raw && r.raw.responseMessage) || 'Đã gửi tin thử – thông báo sẽ hiện trong khoảng 30 giây'), 'ok'); setTimeout(() => pull(true).then(draw), 25000); } }); return; }
      if (e.target.closest('[data-nb-all]')) { mark(null).then(draw); return; }
      const it = e.target.closest('[data-nb]'); if (!it) return;
      const m = (box.list || []).find(x => x.id === it.dataset.nb); if (!m) return;
      const go = target(m);
      (m.isRead ? Promise.resolve() : mark(m.id)).then(() => { close(); if (m.url && /^https?:\/\//.test(m.url) && go === 'home') window.open(m.url, '_blank', 'noopener'); else APP.go(go); });
    };
    pane.onkeydown = e => { if (e.key === 'Enter' && e.target.dataset && e.target.dataset.nb) e.target.click(); };
    pull(true).then(draw); pushCfg().then(() => pushOn(false)).then(draw);
  }
  // ---------- PUSH-1: thông báo đẩy ra điện thoại ----------
  const push = { cfg: null, asked: false, busy: false, token: null, msg: null };
  const pushOk = () => 'Notification' in window && 'serviceWorker' in navigator && 'PushManager' in window && window.isSecureContext;
  const isIos = () => /iphone|ipad|ipod/i.test(navigator.userAgent);
  const standalone = () => (window.matchMedia && matchMedia('(display-mode: standalone)').matches) || navigator.standalone === true;
  function pushCfg() {
    if (push.cfg || !Store.isLive) return Promise.resolve(push.cfg);
    return Store.query('OutboundMessage/GetPushConfig').then(x => { push.cfg = (x && x.ok && (x.data || (x.raw && x.raw.data))) || { enabled: false }; return push.cfg; }).catch(() => null);
  }
  function pushBar() {
    if (!push.cfg || !push.cfg.enabled) return '';
    if (!pushOk()) return isIos() && !standalone() ? '<div class="notice info nb-push">' + I('bell') + '<div><b>Nhận thông báo trên iPhone</b>Bấm nút Chia sẻ của Safari → "Thêm vào MH chính", rồi mở DELI-CARE từ màn hình chính để bật thông báo.</div></div>' : '';
    if (Notification.permission === 'granted') return push.token ? '<div class="nb-push nb-on small"><span class="muted">' + I('bell') + ' Máy này đang nhận thông báo</span><button class="btn sm" data-nb-test>Gửi thử thông báo</button></div>' : '<div class="notice info nb-push">' + I('bell') + '<div><b>Máy này chưa đăng ký nhận thông báo</b>Bấm nút bên cạnh để đăng ký lại.</div><button class="btn sm primary" data-nb-push>Bật thông báo trên máy này</button></div>';
    if (Notification.permission === 'denied') return '<div class="notice warn nb-push">' + I('bell') + '<div><b>Máy này đang chặn thông báo</b>Mở cài đặt của trình duyệt cho trang này → cho phép Thông báo, rồi mở lại ứng dụng.</div></div>';
    return '<div class="notice info nb-push">' + I('bell') + '<div><b>Nhận thông báo ngay cả khi không mở ứng dụng</b>Việc được giao, cảnh báo khẩn sẽ báo thẳng lên máy này.</div><button class="btn sm primary" data-nb-push>Bật thông báo trên máy này</button></div>';
  }
  const load = src => new Promise((ok, bad) => { if (document.querySelector('script[data-fb="' + src + '"]')) return ok(); const el = document.createElement('script'); el.src = src; el.dataset.fb = src; el.onload = ok; el.onerror = bad; document.head.appendChild(el); });
  function device() { const u = navigator.userAgent; return (/iphone|ipad/i.test(u) ? 'iPhone / iPad' : /android/i.test(u) ? 'Điện thoại Android' : 'Máy tính') + (standalone() ? ' · ứng dụng' : ' · trình duyệt'); }
  // ask = true: do người dùng bấm (được phép hỏi quyền). ask = false: chỉ làm mới mã máy khi đã cho phép.
  function pushOn(ask) {
    if (push.busy) return Promise.resolve();
    return pushCfg().then(cfg => {
      if (!cfg || !cfg.enabled || !pushOk()) return;
      if (Notification.permission !== 'granted' && !ask) return;
      push.busy = true;
      const perm = Notification.permission === 'granted' ? Promise.resolve('granted') : Notification.requestPermission();
      return perm.then(p => {
        if (p !== 'granted') { if (ask) UI.toast('Máy này chưa cho phép thông báo', 'warn'); return; }
        return load('assets/vendor/firebase/firebase-app-compat.js').then(() => load('assets/vendor/firebase/firebase-messaging-compat.js')).then(() => navigator.serviceWorker.ready).then(reg => {
          const fb = window.firebase; if (!fb.apps.length) fb.initializeApp({ apiKey: cfg.apiKey, authDomain: cfg.authDomain, projectId: cfg.projectId, storageBucket: cfg.storageBucket, messagingSenderId: cfg.messagingSenderId, appId: cfg.appId });
          if (!push.msg) { push.msg = fb.messaging(); push.msg.onMessage(m => { const d = (m && (m.data || m.notification)) || {}; pull(true); if (d.title) UI.toast(d.title + (d.body ? ' – ' + String(d.body).split('\n')[0] : ''), 'info'); }); }
          return push.msg.getToken({ vapidKey: cfg.vapidKey, serviceWorkerRegistration: reg });
        }).then(token => {
          if (!token) return;
          return Store.act('OutboundMessage/RegisterPush', { form: { token, deviceName: device() }, quiet: !ask }).then(r => { if (!r || !r.ok) return; push.token = token; if (ask) UI.toast('Đã bật thông báo trên máy này', 'ok'); try { localStorage.setItem('dc.push.token', token); } catch (_) {} });
        });
      }).catch(() => { if (ask) UI.toast('Chưa bật được thông báo trên máy này – thử lại sau', 'warn'); }).then(() => { push.busy = false; });
    });
  }
  // Đăng xuất: thu hồi mã máy để người sau dùng chung máy không nhận tin của người trước.
  function pushOff() {
    let t = push.token; try { t = t || localStorage.getItem('dc.push.token'); localStorage.removeItem('dc.push.token'); } catch (_) {}
    if (!t) return Promise.resolve();
    return Store.act('OutboundMessage/UnregisterPush', { form: { token: t }, quiet: true }).catch(() => {});
  }
  // Mở từ thông báo đẩy (…/home?thongbao=1) → mở hộp Thông báo.
  function fromPush() { if (/[?&]thongbao=1/.test(location.hash)) { history.replaceState(null, '', location.href.replace(/[?&]thongbao=1/, '')); setTimeout(() => { const b = document.getElementById('notificationBtn'); if (b) b.click(); }, 600); } }
  (function () { const H = window.DC_HOST; if (!H || !H.logout || H._pushWrapped) return; const out = H.logout.bind(H); H._pushWrapped = true; H.logout = () => { let done = false; const go = () => { if (!done) { done = true; out(); } }; pushOff().then(go, go); setTimeout(go, 1500); }; })();
  window.addEventListener('hashchange', fromPush);
  // PUSH-3: popup mời bật thông báo – tự hiện khi mở ứng dụng mà máy này chưa được hỏi quyền (người dùng không phải tự tìm trong chuông).
  // "Để sau" → 7 ngày sau mới mời lại. Máy đã cho phép / đã chặn thì không hiện (đã chặn: hướng dẫn nằm trong hộp Thông báo).
  const ASK_KEY = 'dc.push.later';
  function invite() {
    if (!Store.isLive || ((window.DC_HOST || {}).user || {}).mustChangePassword) return;
    pushCfg().then(cfg => {
      if (!cfg || !cfg.enabled || !pushOk() || Notification.permission !== 'default') return;
      let later = 0; try { later = +localStorage.getItem(ASK_KEY) || 0; } catch (_) {}
      if (Date.now() - later < 7 * 86400000) return;
      if (document.querySelector('.modal-wrap, .drawer-wrap, .modal.show') || /^(INPUT|TEXTAREA|SELECT)$/.test((document.activeElement || {}).tagName || '')) { setTimeout(invite, 15000); return; }   // đang mở hộp khác / đang gõ dở – chờ rồi mời
      UI.modal({ title: 'Bật thông báo trên máy này', size: 'sm',
        body: '<div class="nb-invite"><div class="nb-invite-ico">' + I('bell') + '</div><p><b>Nhận việc và cảnh báo ngay cả khi không mở ứng dụng.</b></p><ul><li>Việc được giao cho bạn, nhắc việc sắp tới hạn</li><li>Cảnh báo khẩn: nhiệt độ, an toàn thực phẩm, xe chưa xuất bến</li><li>Đổi ca sát giờ</li></ul><p class="small muted">Bấm "Bật thông báo", rồi chọn <b>Cho phép</b> khi điện thoại hỏi. Tắt lại bất cứ lúc nào trong cài đặt của máy.</p></div>',
        foot: '<button class="btn" id="nbLater">Để sau</button><button class="btn primary" id="nbNow">Bật thông báo</button>',
        onMount: (m, close) => {
          const later = () => { try { localStorage.setItem(ASK_KEY, String(Date.now())); } catch (_) {} };
          m.querySelector('#nbLater').onclick = () => { later(); close(); };
          m.querySelector('#nbNow').onclick = () => { later(); close(); pushOn(true); };
        } });
    });
  }
  setTimeout(() => { fromPush(); pushOn(false); }, 2500);
  // PUSH-6: mỗi lần quay lại ứng dụng (mở từ nền / bật màn hình) → làm mới mã máy và kéo hộp Thông báo ngay.
  // Trình duyệt có thể đổi mã máy bất cứ lúc nào; không đăng ký lại thì máy chủ đẩy vào mã cũ và tin không tới.
  let lastWake = 0;
  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState !== 'visible' || !Store.isLive || Date.now() - lastWake < 60000) return;
    lastWake = Date.now(); pull(true); pushOn(false);
  });
  window.addEventListener('online', () => { if (Store.isLive) { pull(true); pushOn(false); } });
  setTimeout(invite, 6000);
  APP.inbox = { pull, html, mount, get unread() { return box.unread; }, pushOn, pushOff };
})();

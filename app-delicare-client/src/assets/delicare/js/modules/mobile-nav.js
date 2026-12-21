/* PWA-2: thanh điều hướng dưới kiểu ứng dụng (điện thoại / máy tính bảng dọc ≤ 820 px – app.css ẩn ở màn rộng).
 *  [Mục theo vai trò] · Chấm công · Trợ lý AI · Thông báo · Menu (PWA-5, anh chốt 21/12/2026: Chấm công là nút thứ hai, không còn nút tròn giữa). Trang chủ = bấm logo đầu trang (anh chốt 20/12/2026).
 *  PWA-4 (anh chốt 21/12/2026): bỏ mục "Việc" – mục đầu là màn làm việc chính của vai trò, mỗi vai trò một biểu tượng riêng
 *    (tài xế → Chuyến, bếp → Bếp, đóng gói, sơ chế, kho…); quản trị / quản lý (xem được Bảng điều hành) → Báo cáo.
 *    Chọn theo quyền màn đang có (Store.perm), không theo tên nhóm; không khớp vai trò nào → giữ "Việc". Việc cần làm vẫn ở Trang chủ (logo).
 *  PWA-7 (anh chốt 21/12/2026): nút tròn ở giữa = Trang chủ. Thứ tự: [Mục theo vai trò] · Chấm công · [Trang chủ] · Thông báo · Menu.
 *    Trợ lý AI trở lại nút robot nổi (góc phải, phía trên thanh dưới) vì thanh chỉ có 5 chỗ.
 *  PWA-10 (anh chốt 21/12/2026): tài khoản quản trị (IsAdmin) không chấm công – vị trí thứ hai của quản trị là Trợ lý AI (nút robot nổi ẩn); mọi tài khoản khác là Chấm công.
 *  PWA-12 (anh chốt 21/12/2026): chỉ quản trị / quản lý (xem được Bảng điều hành) có Trợ lý AI trên điện thoại. Quản lý (không phải quản trị) vẫn chấm công:
 *    Báo cáo · Chấm công · [logo] · Trợ lý AI · Menu – chuông thông báo của quản lý nằm ở đầu trang. Vai trò khác: không có nút Trợ lý AI (nút robot nổi ẩn).
 *  - Trợ lý AI (cũ): mở khung trò chuyện có sẵn (APP.assistOpen – ai-assist.js, toàn màn hình ở điện thoại); nút robot nổi ẩn ở điện thoại vì đã có mục này.
 *  - Chấm công: hỏi AttendanceEvent/GetMine xem lúc này Vào ca hay Ra ca rồi gọi APP.selfCheck (hr.js) – báo vị trí trước khi ghi.
 *    Tài khoản không gắn nhân viên / hôm nay không có ca → báo bằng lời, không ghi gì.
 *  - Thông báo / Menu: bấm hộ đúng nút chuông và nút ☰ của khung (không dựng danh sách thứ hai). Số trên chuông lấy từ #notifyCount. */
(function () {
  if (!window.APP || !window.Store || document.getElementById('dcTabbar')) return;
  const wrap = document.getElementById('main-wrapper'); if (!wrap) return;
  const I = UTIL.icon;
  const bar = document.createElement('nav');
  bar.id = 'dcTabbar'; bar.className = 'dc-tabbar'; bar.setAttribute('aria-label', 'Điều hướng nhanh');
  bar.innerHTML = `<a class="tb-i" data-tb="role" href="${APP.href('home?tab=todo')}">${I('clipboard')}<span>Việc</span></a>
    <button type="button" class="tb-i" data-tb="ck" id="tbCheck">${I('pin')}<span>Chấm công</span></button>
    <div class="tb-mid"><a class="tb-ck tb-logo" data-tb="home" href="${APP.href('home')}" aria-label="Trang chủ"><img src="/icons/icon-192.png" alt="" width="58" height="58"></a></div>
    <button type="button" class="tb-i" data-tb="bell">${I('bell')}<span>Thông báo</span><b class="tb-n" id="tbCount" hidden></b></button>
    <button type="button" class="tb-i" data-tb="menu">${I('menu')}<span>Menu</span></button>`;
  wrap.appendChild(bar);
  document.body.classList.add('dc-has-tabbar');

  const click = id => { const e = document.getElementById(id); if (e) e.click(); };
  const bell = bar.querySelector('[data-tb="bell"]');
  let mgrBar = false;
  bell.onclick = () => (mgrBar ? openAi() : click('notificationBtn'));
  const setMgr = on => {
    if (on === mgrBar) return;
    mgrBar = on;
    bell.innerHTML = on ? I('msg') + '<span>Trợ lý AI</span>' : I('bell') + '<span>Thông báo</span><b class="tb-n" id="tbCount" hidden></b>';
    document.body.classList.toggle('dc-tb-mgr', on);
    if (!on && typeof sync === 'function') sync();
  };
  bar.querySelector('[data-tb="menu"]').onclick = e => { e.stopPropagation(); click('collapseBtn'); };

  const ck = bar.querySelector('#tbCheck');
  let adminBar = false;
  const openAi = () => { if (!APP.assistOpen || APP.assistOpen() === false) UI.toast('Tài khoản chưa được cấp quyền dùng Trợ lý AI. Vui lòng liên hệ quản trị viên.', 'warn'); };
  const setAdmin = on => {
    if (on === adminBar) return;
    adminBar = on;
    ck.innerHTML = on ? I('msg') + '<span>Trợ lý AI</span>' : I('pin') + '<span>Chấm công</span>';
    document.body.classList.toggle('dc-tb-admin', on);
  };
  ck.onclick = () => {
    if (adminBar) return openAi();
    if (!Store.isLive) return UI.toast('Chấm công cần dữ liệu thật', 'warn');
    if (!APP.selfCheck) return APP.go('home');
    ck.disabled = true;
    Store.query('AttendanceEvent/GetMine').then(x => {
      ck.disabled = false;
      if (!x.ok || !x.data) return UI.toast(UTIL.esc(x.message || 'Tài khoản chưa gắn với nhân viên nên không tự chấm công được'), 'warn');
      const acts = x.data.allowedActions || [];
      if (acts.includes('checkOut')) return APP.selfCheck(false, ck);
      if (acts.includes('checkIn')) return APP.selfCheck(true, ck);
      // PWA-14: không còn lần chấm nào hôm nay → vẫn mở hộp Chấm công để xin nghỉ / xem đơn.
      UI.modal({ title: 'Chấm công', size: 'sm', body: `<div class="ck-near ck-ok">${I('pin')}<div>${(x.data.listAssignment || []).length ? 'Hôm nay bạn đã chấm đủ công.' : 'Hôm nay bạn không có ca được phân.'}</div></div>`,
        foot: '<button class="btn" id="ckMine">Đơn của tôi</button><button class="btn primary" id="ckLv">Xin nghỉ</button>',
        onMount: (m, close) => { m.querySelector('#ckLv').onclick = () => { close(); if (APP.leaveNew) APP.leaveNew(); }; m.querySelector('#ckMine').onclick = () => { close(); APP.go('hr-my?me=1'); }; } });
    });
  };

  // PWA-4: mục đầu theo vai trò – lấy màn đầu tiên tài khoản được vào theo thứ tự dưới đây.
  const ROLE = [['log-my-trip', 'truck', 'Chuyến'], ['prod-kitchen-today', 'chef', 'Bếp'], ['log-packing-order', 'package', 'Đóng gói'], ['scm-prep', 'utensils', 'Sơ chế'],
    ['scm-today', 'warehouse', 'Kho'], ['log-route', 'route', 'Giao hàng'], ['qc-inspection', 'shield', 'Kiểm tra'], ['scm-po', 'file', 'Mua hàng'], ['crm-order', 'clipboard', 'Đơn hàng'], ['hr-shift-assign', 'users', 'Nhân sự']];
  const REPORT = ['dash-exec', 'chart', 'Báo cáo'];
  const first = bar.querySelector('[data-tb="role"]');
  let roleId = '';
  const pickRole = () => {
    let pick = null;
    try {
      const seen = id => APP.FN[id] && (APP._navIds ? APP._navIds.has(id) : true) && Store.perm(id).access === true;
      const admin = !!(window.DC_HOST && DC_HOST.user && DC_HOST.user.isAdmin);
      setAdmin(admin);
      setMgr(!admin && seen(REPORT[0]));
      pick = (admin || seen(REPORT[0])) && APP.FN[REPORT[0]] ? REPORT : ROLE.find(q => seen(q[0])) || null;
    } catch (_) { /* quyền chưa tải xong – thử lại ở lần đổi màn sau */ }
    const id = pick ? pick[0] : '';
    if (id === roleId) return;
    roleId = id;
    first.href = APP.href(id || 'home?tab=todo');
    first.innerHTML = I(pick ? pick[1] : 'clipboard') + '<span>' + (pick ? pick[2] : 'Việc') + '</span>';
  };
  setTimeout(() => { pickRole(); mark(); }, 1500);

  // Mục đang mở: mục theo vai trò (các màn khác không tô mục nào).
  const mark = () => {
    pickRole();
    const h = location.hash.slice(APP.base().length), on = (roleId ? h.split('?')[0] === roleId : /^home\?tab=(?!assigned)/.test(h)) ? 'role' : '';
    bar.querySelectorAll('[data-tb]').forEach(a => { const act = a.dataset.tb === on; a.classList.toggle('on', act); if (a.tagName === 'A') { if (act) a.setAttribute('aria-current', 'page'); else a.removeAttribute('aria-current'); } });
  };
  window.addEventListener('hashchange', mark); mark();

  // Số thông báo theo chuông của khung.
  const src = document.getElementById('notifyCount');
  function sync() { const out = bar.querySelector('#tbCount'); if (!out) return; const n = parseInt((src && src.textContent) || '0', 10) || 0; out.hidden = !n; out.textContent = n > 99 ? '99+' : String(n); }
  if (src && window.MutationObserver) new MutationObserver(sync).observe(src, { childList: true, characterData: true, subtree: true });
  sync();
})();

/* PWA-2: thanh điều hướng dưới kiểu ứng dụng (điện thoại / máy tính bảng dọc ≤ 820 px – app.css ẩn ở màn rộng).
 *  [Mục theo vai trò] · Chấm công · Trợ lý AI · Thông báo · Menu (PWA-5, anh chốt 21/12/2026: Chấm công là nút thứ hai, không còn nút tròn giữa). Trang chủ = bấm logo đầu trang (anh chốt 20/12/2026).
 *  PWA-4 (anh chốt 21/12/2026): bỏ mục "Việc" – mục đầu là màn làm việc chính của vai trò, mỗi vai trò một biểu tượng riêng
 *    (tài xế → Chuyến, bếp → Bếp, đóng gói, sơ chế, kho…); quản trị / quản lý (xem được Bảng điều hành) → Báo cáo.
 *    Chọn theo quyền màn đang có (Store.perm), không theo tên nhóm; không khớp vai trò nào → giữ "Việc". Việc cần làm vẫn ở Trang chủ (logo).
 *  PWA-6 (anh chốt 21/12/2026): nút thứ hai đổi tên "Nhân sự" – mở bảng chọn: Vào ca / Ra ca (nút to), Công · ca · đơn nghỉ · đổi ca của tôi;
 *    người có quyền màn thấy thêm Duyệt nghỉ & đổi ca (hr-leave), Phân ca (hr-shift-assign), Bảng chấm công (hr-attendance). Tăng ca: chưa có (GAP – chờ anh duyệt bảng).
 *  - Trợ lý AI: mở khung trò chuyện có sẵn (APP.assistOpen – ai-assist.js, toàn màn hình ở điện thoại); nút robot nổi ẩn ở điện thoại vì đã có mục này.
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
    <button type="button" class="tb-i" data-tb="hr" id="tbHr">${I('users')}<span>Nhân sự</span></button>
    <button type="button" class="tb-i" data-tb="ai">${I('msg')}<span>Trợ lý AI</span></button>
    <button type="button" class="tb-i" data-tb="bell">${I('bell')}<span>Thông báo</span><b class="tb-n" id="tbCount" hidden></b></button>
    <button type="button" class="tb-i" data-tb="menu">${I('menu')}<span>Menu</span></button>`;
  wrap.appendChild(bar);
  document.body.classList.add('dc-has-tabbar');

  const click = id => { const e = document.getElementById(id); if (e) e.click(); };
  bar.querySelector('[data-tb="bell"]').onclick = () => click('notificationBtn');
  bar.querySelector('[data-tb="menu"]').onclick = e => { e.stopPropagation(); click('collapseBtn'); };
  bar.querySelector('[data-tb="ai"]').onclick = () => { if (!APP.assistOpen || APP.assistOpen() === false) UI.toast('Tài khoản chưa được cấp quyền dùng Trợ lý AI. Vui lòng liên hệ quản trị viên.', 'warn'); };

  // PWA-6: bảng chọn Nhân sự.
  const can = id => { try { return !!APP.FN[id] && Store.perm(id).access === true; } catch (_) { return false; } };
  bar.querySelector('#tbHr').onclick = () => {
    const mgr = [['hr-leave', 'check', 'Duyệt nghỉ & đổi ca', 'Đơn chờ duyệt, lịch nghỉ của tổ'], ['hr-shift-assign', 'calendar', 'Phân ca', 'Xếp người vào ca, lấp ca trống'], ['hr-attendance', 'clipboard', 'Bảng chấm công', 'Công của nhân viên, sửa công']].filter(m => can(m[0]));
    const row = (href, ic, t, d) => `<a class="tb-hr-i" href="${href}" data-close>${I(ic)}<span><b>${t}</b><small>${d}</small></span></a>`;
    UI.modal({ title: 'Nhân sự', size: 'sm',
      body: `<button type="button" class="btn primary tb-hr-ck" id="tbCheck">${I('pin')} Chấm công vào ca / ra ca</button>
        <div class="tb-hr-h">Của tôi</div>${row(APP.href('hr-my?me=1'), 'calendar', 'Công, ca và đơn của tôi', 'Xem công hôm nay, ca 14 ngày tới, xin nghỉ, đổi ca')}
        ${mgr.length ? '<div class="tb-hr-h">Quản lý</div>' + mgr.map(m => row(APP.href(m[0]), m[1], m[2], m[3])).join('') : ''}`,
      foot: '<button class="btn" data-close>Đóng</button>',
      onMount: (m, close) => { const b = m.querySelector('#tbCheck'); b.onclick = () => check(b, close); m.querySelectorAll('a[data-close]').forEach(a => a.addEventListener('click', () => close())); } });
  };
  const check = (ck, close) => {
    if (!Store.isLive) return UI.toast('Chấm công cần dữ liệu thật', 'warn');
    if (!APP.selfCheck) return APP.go('home');
    ck.disabled = true;
    Store.query('AttendanceEvent/GetMine').then(x => {
      ck.disabled = false;
      if (!x.ok || !x.data) return UI.toast(UTIL.esc(x.message || 'Tài khoản chưa gắn với nhân viên nên không tự chấm công được'), 'warn');
      const acts = x.data.allowedActions || [];
      if (acts.includes('checkOut') || acts.includes('checkIn')) { if (close) close(); return APP.selfCheck(!acts.includes('checkOut'), bar.querySelector('#tbHr')); }
      UI.toast((x.data.listAssignment || []).length ? 'Hôm nay bạn đã chấm đủ công' : 'Hôm nay bạn không có ca được phân', 'ok');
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
  const src = document.getElementById('notifyCount'), out = bar.querySelector('#tbCount');
  const sync = () => { const n = parseInt((src && src.textContent) || '0', 10) || 0; out.hidden = !n; out.textContent = n > 99 ? '99+' : String(n); };
  if (src && window.MutationObserver) new MutationObserver(sync).observe(src, { childList: true, characterData: true, subtree: true });
  sync();
})();

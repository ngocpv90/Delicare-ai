/* PWA-2: thanh điều hướng dưới kiểu ứng dụng (điện thoại / máy tính bảng dọc ≤ 820 px – app.css ẩn ở màn rộng).
 *  Việc · Trợ lý AI · [Chấm công – nút tròn giữa] · Thông báo · Menu. Trang chủ = bấm logo đầu trang (anh chốt 20/12/2026).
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
  bar.innerHTML = `<a class="tb-i" data-tb="todo" href="${APP.href('home?tab=todo')}">${I('clipboard')}<span>Việc</span></a>
    <button type="button" class="tb-i" data-tb="ai">${I('msg')}<span>Trợ lý AI</span></button>
    <div class="tb-mid"><button type="button" class="tb-ck" id="tbCheck" aria-label="Chấm công">${I('pin')}</button><span>Chấm công</span></div>
    <button type="button" class="tb-i" data-tb="bell">${I('bell')}<span>Thông báo</span><b class="tb-n" id="tbCount" hidden></b></button>
    <button type="button" class="tb-i" data-tb="menu">${I('menu')}<span>Menu</span></button>`;
  wrap.appendChild(bar);
  document.body.classList.add('dc-has-tabbar');

  const click = id => { const e = document.getElementById(id); if (e) e.click(); };
  bar.querySelector('[data-tb="bell"]').onclick = () => click('notificationBtn');
  bar.querySelector('[data-tb="menu"]').onclick = e => { e.stopPropagation(); click('collapseBtn'); };
  bar.querySelector('[data-tb="ai"]').onclick = () => { if (!APP.assistOpen || APP.assistOpen() === false) UI.toast('Tài khoản chưa được cấp quyền dùng Trợ lý AI. Vui lòng liên hệ quản trị viên.', 'warn'); };

  const ck = bar.querySelector('#tbCheck');
  ck.onclick = () => {
    if (!Store.isLive) return UI.toast('Chấm công cần dữ liệu thật', 'warn');
    if (!APP.selfCheck) return APP.go('home');
    ck.disabled = true;
    Store.query('AttendanceEvent/GetMine').then(x => {
      ck.disabled = false;
      if (!x.ok || !x.data) return UI.toast(UTIL.esc(x.message || 'Tài khoản chưa gắn với nhân viên nên không tự chấm công được'), 'warn');
      const acts = x.data.allowedActions || [];
      if (acts.includes('checkOut')) return APP.selfCheck(false, ck);
      if (acts.includes('checkIn')) return APP.selfCheck(true, ck);
      UI.toast((x.data.listAssignment || []).length ? 'Hôm nay bạn đã chấm đủ công' : 'Hôm nay bạn không có ca được phân', 'ok');
    });
  };

  // Mục đang mở: Việc (các màn khác không tô mục nào).
  const mark = () => {
    const h = location.hash.slice(APP.base().length), on = /^home\?tab=(?!assigned)/.test(h) ? 'todo' : '';
    bar.querySelectorAll('[data-tb]').forEach(a => { const act = a.dataset.tb === on; a.classList.toggle('on', act); if (a.tagName === 'A') { if (act) a.setAttribute('aria-current', 'page'); else a.removeAttribute('aria-current'); } });
  };
  window.addEventListener('hashchange', mark); mark();

  // Số thông báo theo chuông của khung.
  const src = document.getElementById('notifyCount'), out = bar.querySelector('#tbCount');
  const sync = () => { const n = parseInt((src && src.textContent) || '0', 10) || 0; out.hidden = !n; out.textContent = n > 99 ? '99+' : String(n); };
  if (src && window.MutationObserver) new MutationObserver(sync).observe(src, { childList: true, characterData: true, subtree: true });
  sync();
})();

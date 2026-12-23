/* MENU-6 (D-201 – mockup docs/frontend-handoff/assets/gom-menu bản 2): gom menu theo vai – chỉ đổi cách hiện, KHÔNG đổi quyền.
 * Màn chủ trên thanh bên có thanh tab; mỗi tab là một màn cũ (giữ mã + dòng quyền, không lên thanh bên – core/app.js APP.MENU6, máy chủ MenuTabs):
 *   - Chốt sổ tháng (#/acc-period): Đối chiếu AMIS (acc-amis-recon) · Khóa kỳ.
 *   - Nhật ký hệ thống (#/adm-audit): Thay đổi dữ liệu · Truy cập (adm-access-log) · Tích hợp (int-log) · Tính chỉ số (kpi-refresh).
 *   - Kênh tin nhắn (#/int-outbound – BOT-OFF-4, D-208 k): Tin đi · Tin đến (int-inbound) · Kênh (int-channel) · Bot (int-bot) · Liên kết chat (int-identity).
 * Tab hiện theo quyền Xem mã của tab (CEO / COO chỉ thấy Tin đi). Link cũ (#/int-bot…) chuyển hướng ở core/app.js (D-201 j).
 * Tải SAU acc.js, ghep.js, integration.js, admin.js (bọc màn đã đăng ký). */
(function () {
  const U = UTIL, esc = U.esc, M = APP.MENU6;
  if (!M) return;
  // D-201 (g): tên màn chủ mới (tiêu đề trang, đường dẫn, tìm kiếm) – khớp tên menu máy chủ (Seeds.Menu5NewItems / MenuRenames).
  const NAMES = { 'acc-period': 'Chốt sổ tháng', 'adm-audit': 'Nhật ký hệ thống', 'int-outbound': 'Kênh tin nhắn', 'scm-purchase': 'Mua hàng' /* MH-1.9 (D-217 c) */, 'sys-catalog': 'Danh mục' };
  Object.entries(NAMES).forEach(([id, n]) => { if (APP.FN[id]) { APP.FN[id].name = n; APP.FN[id].fn = n; } });
  const has = code => { const p = Store.perm(code); return p.access !== false && !p.tabsOnly; };
  // Thanh tab đặt TRONG khung danh sách như các màn tab khác (KHO-3, D-173): màn chưa có khung → gói các khối sau tiêu đề vào một khung.
  function placeTabs(el, html) {
    const h = el.querySelector('.page-heading'); if (!h || el.querySelector('[data-m6tabs]')) return false;
    const tmp = document.createElement('div'); tmp.innerHTML = html; const tabs = tmp.firstElementChild;
    let card = el.querySelector('.dl-card');
    if (!card) {
      card = document.createElement('div'); card.className = 'card panel dl-card dl-wrap';
      const rest = []; for (let n = h.nextElementSibling; n; n = n.nextElementSibling) rest.push(n);
      h.after(card); rest.forEach(x => { if (x.classList.contains('card')) x.classList.add('dl-flat'); card.appendChild(x); });
    }
    card.classList.add('dl-in'); card.insertBefore(tabs, card.firstChild);
    return true;
  }
  Object.entries(M.tabs).forEach(([host, tabs]) => {
    const base = APP.SCREENS[host];
    const st = { tab: null };
    APP.register(host, (el, f, p) => {
      p = p || {};
      const vis = tabs.filter(t => has(t[2]));
      if (!vis.length) return base ? base(el, f, p) : APP.genericList(el, f, {});
      if (p.tab && vis.some(t => t[0] === p.tab)) st.tab = p.tab;
      if (!vis.some(t => t[0] === st.tab)) st.tab = vis[0][0];
      const code = vis.find(t => t[0] === st.tab)[2];
      const sub = Object.assign({}, p); delete sub.tab;
      // Màn của tab chạy với mã quyền của chính nó (nút Thêm / Sửa theo quyền tab), tiêu đề + đường dẫn theo màn chủ.
      const meta = Object.assign({}, APP.FN[code] || {}, { id: code, name: f.name, grp: f.grp });
      const top = `<div class="tabs dl-tabs" role="tablist" data-m6tabs>${vis.map(([k, l]) => `<button type="button" class="tab ${k === st.tab ? 'active' : ''}" data-m6="${k}">${esc(l)}</button>`).join('')}</div>`;
      const bind = () => el.querySelectorAll('[data-m6]').forEach(b => b.onclick = () => {
        history.replaceState(null, '', APP.href(host + '?tab=' + b.dataset.m6));
        APP.SCREENS[host](el, f, { tab: b.dataset.m6 });
      });
      // Màn tab vẽ lại nội dung sau khi tải (Promise) → gắn lại thanh tab khi bị thay (chỉ khi vẫn đang ở màn chủ).
      if (el._m6mo) el._m6mo.disconnect();
      const put = () => { if (vis.length > 1 && placeTabs(el, top)) bind(); };
      const mo = new MutationObserver(() => {
        if (APP.current !== host || !el.isConnected) { mo.disconnect(); return; }
        if (!el.querySelector('[data-m6tabs]')) put();
      });
      el._m6mo = mo;
      const draw = () => {
        const fn = code === host ? base : APP.SCREENS[code];
        (fn || ((e, ff) => APP.genericList(e, ff, { noAdd: UI.viewOnly(meta.table) })))(el, meta, sub);
        put();
        mo.observe(el, { childList: true, subtree: true });
      };
      return meta.table && Store.ensure ? Store.ensure(meta.table).then(draw, draw) : draw();
    });
  });
})();

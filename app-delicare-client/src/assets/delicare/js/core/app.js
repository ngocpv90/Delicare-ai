/* DELICARE – Khung ứng dụng: sidebar, header, router, màn hình chung theo schema */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, CAT = Store.cat;
  const FN = {}; CAT.funcs.forEach(f => FN[f.id] = f);
  // Màn hình điều hướng (không phải bảng) – bổ sung vào menu
  FN['flow-e2e'] = { ph: '—', grp: 'Điều hành', fn: '9 luồng nghiệp vụ', id: 'flow-e2e', name: '9 luồng nghiệp vụ', types: ['DB'], table: null, rel: [], st: 'NAV', note: '' };
  // MENU-6 (D-201 – mockup gom-menu bản 2): màn chủ trên thanh bên → tab [khóa ?tab=, nhãn, mã quyền của tab]. Tab hiện theo quyền Xem mã của tab;
  // mã tab giữ dòng ObjectMenu + UserRole (IsActive = 1, khớp máy chủ MenuTabs.ParentOf) nhưng không lên thanh bên. Danh mục: mã danh mục = thẻ ở #/sys-catalog.
  const MENU6_TABS = {
    'acc-period': [['recon', 'Đối chiếu AMIS', 'acc-amis-recon'], ['lock', 'Khóa kỳ', 'acc-period']],
    'adm-audit': [['data', 'Thay đổi dữ liệu', 'adm-audit'], ['access', 'Truy cập', 'adm-access-log'], ['int', 'Tích hợp', 'int-log'], ['kpi', 'Tính chỉ số', 'kpi-refresh']],
    'int-outbound': [['out', 'Tin đi', 'int-outbound'], ['in', 'Tin đến', 'int-inbound'], ['channel', 'Kênh', 'int-channel'], ['bot', 'Bot', 'int-bot'], ['identity', 'Liên kết chat', 'int-identity']],
  };
  const CATALOG_CARDS = ['adm-orgunit', 'adm-position', 'hr-shift', 'scm-uom', 'scm-warehouse', 'prod-line', 'log-vehicle', 'log-packaging-type', 'log-packaging-norm', 'adm-reference', 'adm-admin-unit', 'kpi-definition']; // MENU-7 (D-212 h): bỏ thẻ Mã AMIS (chỉ là tab của Chốt sổ tháng)
  const MENU6_OLD = {}; // mã tab cũ → màn chủ?tab= (chuyển hướng D-201 j)
  Object.entries(MENU6_TABS).forEach(([host, tabs]) => tabs.forEach(([k, , code]) => { if (code !== host) MENU6_OLD[code] = host + '?tab=' + k; }));
  const CHILD = new Set([...Object.keys(MENU6_OLD), ...CATALOG_CARDS, 'acc-amis-code' /* MENU-7 (D-212 h): Mã AMIS = tab của Chốt sổ tháng */, 'user-guide' /* MENU-6 (D-201 b, c, d, f): tab / thẻ / Hướng dẫn (nút ? mọi màn) – giữ quyền, không lên sidebar */, 'scm-gr', 'scm-issue', 'scm-transfer', 'scm-stockcount', 'scm-supplier-return', 'scm-disposal' /* KHO-4.3 (D-185 e): 6 loại chứng từ kho = tab của Chứng từ kho (MenuTabs) – giữ quyền, không lên sidebar */, 'qc-checklist-result', 'qc-temperature', 'qc-cleaning', 'qc-cleaning-result', 'qc-inspection' /* QA-1.5 (D-190): tab của Ghi ATTP hôm nay / Sổ ATTP – giữ quyền, không lên sidebar */, 'scm-kstore', 'scm-prep', 'scm-wh-status' /* KHO-5.5 (D-188 b): tab / nút của Việc kho hôm nay – giữ quyền, không lên sidebar */, 'log-packaging-ledger' /* GH-2 (D-198 b): Khay hộp = tab của Sổ giao hàng (MenuTabs) – giữ quyền, không lên sidebar */, 'scm-po' /* MH-1.6 (D-217 c): bỏ mục Đơn mua hàng – đơn mua xem ở Mua hàng (MenuTabs); vai chỉ có Xem đơn mua: dbNav đổi mục thành Mua hàng */, 'scm-supplier-material' /* PM-2 (D-183 e): Bảng giá NCC gộp vào trang NCC / Nguyên liệu – không lên sidebar, giữ dòng quyền (MenuTabs) */, 'crm-order-line', 'scm-pr-line', 'scm-po-line', 'scm-gr-line', 'scm-issue-line', 'scm-stockcount-line', 'prod-plan-line', 'qc-inspection-line', 'qc-checklist-item', 'menu-recipe-line', 'menu-recipe' /* CT-1 (D-181 a): mục quyền công thức – không lên sidebar, công thức ở chi tiết món › tab Công thức */, 'menu-menu-line', 'wf-step', 'wf-decision', 'wf-item', 'log-stop', 'log-event', 'log-complaint-history', 'crm-contract-meal', 'crm-contact', 'crm-location', 'scm-ingredient-cat', 'menu-dish-cat', 'scm-uom-conversion',
    'ai-agent-log', 'ai-flow', 'ai-tasks', 'ai-schedule', 'ai-cost', 'ai-ban-tin-sang', 'ai-ban-tin-chieu', 'ai-ban-tin-kho', 'ai-ban-tin-bep', 'ai-ban-tin-kd', 'ai-bot-tro-ly', 'ai-bao-cao-ngay', 'ai-phan-tich-tep', // AI-25.4: mục quyền nhận bản tin; AI-23.1: Dùng bot Trợ lý
    'kpi-daily', 'kpi-monthly', 'cost-meal', 'dash-pl']); // UI-6.52 (D-139 a) / RPT-1: tab của Bảng điều hành – không lên sidebar, giữ dòng quyền // AI-21 (D-138 b): 5 mục là tab của Trung tâm Agent – không lên sidebar, giữ dòng quyền // MENU-5 (D-79): Người liên hệ nhập ở Khách hàng 360
  // Ẩn tạm khỏi menu + tìm kiếm khi chạy với dữ liệu thật (chế độ DEMO vẫn hiện đủ như mockup). Bỏ id khỏi danh sách để hiện lại.
  //  - Chưa có API: màn tĩnh / GAP (danh mục tham chiếu, chuyển kho, điều chỉnh tồn) và 2 màn tra cứu cấu trúc database (D-58).
  //  - Tích hợp bot: kênh, bot, nhật ký – backend mới có CRUD thô. Định danh, tin vào / ra đã có action nghiệp vụ (BOT-1.1, BOT-1.2) → hiện, nối ở modules/ghep.js.
  // FE-E.3 (D-65): int-channel / int-bot / int-log đã hiện lại – quyền theo ma trận UserRole (khóa bí mật trong ConfigJson máy chủ đã che).
  // MENU-4.6: adm-reference = màn chỉ xem danh mục thật (modules/admin.js) – không ẩn nữa. MENU-4 (D-75 e): adm-person ẩn (trùng Tài khoản).
  // UI-6.33 (D-114): Bộ kiểm tra ATTP là tab của Kiểm tra theo ca / mẻ – mục DB giữ (quyền riêng), không lên sidebar.
  const HIDDEN_LIVE = new Set(['scm-adjustment', 'dbx-explorer', 'dbx-gap', 'adm-person', 'qc-checklist']);
  // KHT-GO-2 (D-228 v): bật Kế hoạch tuần → Thực đơn tuần, Đăng ký suất tuần không lên menu (dòng menu + quyền giữ – bước 1, 2 vẫn dùng), địa chỉ cũ mở Kế hoạch tuần.
  // Công tắc tắt → hai mục hiện lại, địa chỉ cũ mở màn cũ (máy chủ báo qua User/GetCurrent.weekPlanOn – một lần khởi động là đổi).
  const WP_OLD = new Set(['menu-menu', 'crm-order-week']);
  // KHT-ALL U30 (QĐ tự chọn 49): công tắc tắt = quay lui → menu như product: Kế hoạch tuần không lên menu (dòng + quyền giữ; #/week-plan vẫn mở màn xem tình trạng cho liên kết tin cũ).
  // MENU-4.2: màn ẩn (bảng con / chưa làm / trùng) → màn cha; [màn cha, bảng con, cột trỏ về chứng từ cha] để mở đúng bản ghi cha khi link có ?id=.
  const PARENT_OF = {
    'crm-contract-meal': ['crm-contract', 'ContractMeal', 'ContractId'], 'crm-order-line': ['crm-order', 'OrderLine', 'OrderId'],
    'menu-recipe-line': ['menu-recipe', 'RecipeLine', 'RecipeId'], 'menu-menu-line': ['menu-menu', 'MenuLine', 'MenuId'],
    'scm-pr-line': ['scm-pr', 'PurchaseRequestLine', 'PurchaseRequestId'], 'scm-po-line': ['scm-po', 'PurchaseOrderLine', 'PurchaseOrderId'],
    'scm-gr-line': ['scm-gr', 'GoodsReceiptLine', 'GoodsReceiptId'], 'scm-issue-line': ['scm-issue', 'MaterialIssueLine', 'MaterialIssueId'],
    'scm-stockcount-line': ['scm-stockcount', 'StockCountLine', 'StockCountId'], 'prod-plan-line': ['prod-plan', 'ProductionPlanLine', 'ProductionPlanId'],
    'qc-inspection-line': ['qc-inspection', 'QCInspectionLine', 'QCInspectionId'], 'qc-checklist-item': ['qc-checklist', 'FoodSafetyChecklistItem', 'ChecklistId'],
    'log-stop': ['log-route', 'DeliveryStop', 'DeliveryRouteId'], 'log-event': ['log-execution'], 'log-complaint-history': ['log-complaint', 'ComplaintHistory', 'ComplaintId'],
    'wf-step': ['wf-inbox', 'ApprovalStep', 'ApprovalRequestId'], 'wf-decision': ['wf-inbox'], 'wf-item': ['wf-inbox', 'ApprovalItem', 'ApprovalRequestId'],
    'adm-person': ['adm-user'], 'scm-adjustment': ['scm-inv-balance'],
    'crm-contact': ['crm-customer', 'CustomerContact', 'CustomerId'], // MENU-5 (D-79): link cũ → hồ sơ khách hàng
    'crm-location': ['crm-customer'],
    'scm-ingredient-cat': ['scm-ingredient', 'IngredientCategorie', '_'], 'menu-dish-cat': ['menu-dish', 'DishCategorie', '_'], 'scm-uom-conversion': ['scm-uom', 'UomConversion', '_'], // UI-6.21 (D-102): nhóm quản lý ở cột trái màn cha // UI-6.16 (D-97): link cũ → danh sách Khách hàng; ?id= → trang chi tiết điểm giao (xử lý trong route)
    'crm-price-policy': ['crm-contract', 'PricePolicie', 'ContractId'], // UI-6.4 (D-83): điều chỉnh giá làm trong hợp đồng (tab Loại suất & đơn giá)
  };
  window.DC_PARENT_OF = PARENT_OF;
  // Ngoài danh sách trên: màn có bảng chính mà backend đang nối chưa có API (404) hoặc API đang lỗi → cũng ẩn (Store.probe dò lúc mở app).
  const hiddenNow = id => Store.isLive && (HIDDEN_LIVE.has(id) || !!(FN[id] && FN[id].table && Store.isBroken(FN[id].table)));
  const SCREENS = {};
  // Màn đọc id trên URL để vẽ (không phải mở-bản-ghi-rồi-dọn) → giữ ?id= khi tải lại (UI-2).
  const KEEP_ID = new Set(['crm-customer-360', 'scm-supplier-360', 'adm-employee-360']);
  // UI-6 (D-80): trang chi tiết toàn màn (#/<screen>-detail?id=) thêm vào KEEP_ID qua APP.keepId (modules/detail-page.js).
  const APP = { FN, SCREENS, current: null, params: {} };
  APP.weekPlanOn = () => !!(Store.isLive && window.DC_HOST && DC_HOST.user && DC_HOST.user.weekPlanOn);
  // Địa chỉ cũ → bước tương ứng: Thực đơn tuần = bước 1 (tab Giá vốn & biên = bước 4 Theo menu); Đăng ký suất tuần = bước 2 (tab Nguyên liệu = bước 4 Nguyên liệu).
  APP.weekPlanLink = (id, p) => {
    const q = Object.assign({}, p || {}), out = [], tabU = String(q.tab || '').toUpperCase();
    // KHT-ALL U28: màn cũ đọc tab không phân biệt hoa thường (Nhu cầu nguyên liệu của phiếu mua gửi tab=nl) và thiếu tuần thì mở tuần sau (Đăng ký suất tuần nextMonday).
    let week = q.week;
    if (!week && q.tab && id === 'crm-order-week' && Store.ctx && Store.ctx.date) { const d = new Date(Store.ctx.date + 'T00:00'); week = U.addDays(Store.ctx.date, 7 - ((d.getDay() + 6) % 7)); }
    if (week) out.push('week=' + encodeURIComponent(week));
    if (id === 'menu-menu') {
      if (tabU === 'MARGIN') out.push('step=4', 't=menu', 'tab=margin');
      else if (week || q.tab) { out.push('step=1'); if (q.tab) out.push('tab=' + encodeURIComponent(q.tab)); }
    } else {
      if (tabU === 'NL') out.push('step=4', 't=nl', 'tab=NL');
      else if (week || q.loc) { out.push('step=2'); if (q.loc) out.push('loc=' + encodeURIComponent(q.loc)); if (q.tab && tabU !== 'ALL') out.push('tab=' + encodeURIComponent(q.tab)); }
    }
    return 'week-plan' + (out.length ? '?' + out.join('&') : '');
  };
  APP.MENU6 = { tabs: MENU6_TABS, catalog: new Set(CATALOG_CARDS), old: MENU6_OLD };
  // NET-2 (ROADMAP NET-2, bảng "Phủ hết menu"): nhóm bố cục theo màn THẬT (mã cũ tự chuyển hướng về các màn này).
  //  A hiện trường (mẫu Việc kho hôm nay) · B kế hoạch (mẫu Đăng ký suất tuần) · K kế toán = bảng riêng NET-1.6, đầu trang theo B · C điều hành (mẫu Trang chủ).
  APP.NET_KIND = Object.assign(Object.create(null),
    ...['scm-today', 'prod-kitchen-today', 'log-packing-order', 'qc-record', 'log-my-trip'].map(id => ({ [id]: 'A' })),
    ...['menu-menu', 'crm-order-week', 'week-plan', 'crm-order', 'scm-purchase', 'prod-plan', 'log-plan', 'hr-shift-assign', 'hr-attendance'].map(id => ({ [id]: 'B' })),
    ...['crm-reconciliation', 'crm-billing', 'acc-voucher', 'acc-period', 'acc-amis-code'].map(id => ({ [id]: 'K' })),
    ...['wf-inbox', 'dash-exec', 'dash-waste', 'dash-pl', 'ai-ban-tin-sang', 'ai-ban-tin-chieu', 'ai-ban-tin-kho', 'ai-ban-tin-bep', 'ai-ban-tin-kd', 'ai-bao-cao-ngay', 'ai-bot-tro-ly', 'home', 'wf-task'].map(id => ({ [id]: 'C' })));
  APP.keepId = id => KEEP_ID.add(id);
  APP.register = (id, fn) => SCREENS[id] = fn;
  APP.screen = id => SCREENS[id]; // HOME-1: Trang chủ ?tab= dựng lại màn hr-my
  // Tiền tố hash: '#/' khi chạy độc lập, '#/quan-tri/' khi chạy trong Angular (Angular cũng dùng hash routing).
  APP.base = () => (window.DC_HOST && window.DC_HOST.hashBase) || '#/';
  APP.href = id => APP.base() + id;
  APP.go = id => { location.hash = APP.href(id); };
  // FIX-1.5: trang chủ theo quyền – không xem được Bảng điều hành → Việc của tôi.
  // KHO-2.2 (D-164 c): không có Bảng điều hành mà vào được Kho hôm nay (Nhân viên kho) → trang đầu = Kho hôm nay.
  // ROLE-MULTI-1.4 (D-163 l): người kiêm nhiệm – trang đầu theo Vai trò chính (User.PrimaryGroupId → homeScreen máy chủ tính), còn quyền mới dùng.
  // KHO-5.5 (D-188 q): Kho hôm nay / Kho bảo quản hôm nay gộp thành Việc kho hôm nay – trang đầu của người làm kho (Sửa scm-today / scm-kstore); tab mở sẵn theo vai (kho-work.js).
  // HOME-1.4 (D-200 a – thay VCT-1 / KHO-5.5 / QA-1.5): Trang chủ (#/home) là trang đầu của MỌI tài khoản; Bảng điều hành, Hậu kiểm QA, Việc kho hôm nay mở từ menu.
  // Dự phòng (bản dựng thiếu modules/home.js): thứ tự cũ.
  const MY = new Set(['home', 'hr-my']); // nhóm "Trang chủ" luôn đầu sidebar
  APP.home = () => { if (FN.home) return 'home'; let hs = ((window.DC_HOST || {}).user || {}).homeScreen; if (hs === 'scm-kstore') hs = 'scm-today'; if (hs && FN[hs] && Store.perm(hs).access !== false) return hs; return Store.perm('dash-exec').access !== false ? 'dash-exec' : FN['qc-review'] && Store.perm('qc-review').edit ? 'qc-review' : 'hr-my'; }; // QA-1.5: QA → Hậu kiểm QA · VCT-1: máy chủ quyết trang đầu (Bảng điều hành chỉ khi Xem + Xuất, còn lại Việc của tôi)
  // ---------- Sidebar ----------
  function buildNav() {
    const nav = document.getElementById('navGroups');
    const db = dbNav(), list = db || catalogNav();
    navNotice(db);
    // Tìm kiếm chức năng dùng cùng danh sách với sidebar (chế độ menu theo DB).
    APP._navIds = db ? new Set(db.flatMap(g => g.items.map(i => i.f.id))) : null;
    if (db) (window.DC_HOST.menu || []).forEach(g => (g.items || []).forEach(i => { const id = String(i.link || '').split('?')[0]; if (id && id !== 'wf-inbox') GRP_OF[id] = g.name; })); // MENU-7: tên nhóm theo DB (đường dẫn đầu trang)
    // MENU-5 (D-79): nhóm 1 mục cùng tên ("Việc của tôi") hiện thành 1 dòng bấm thẳng, không mở / đóng.
    const single = (g, items) => items.length === 1 && (items[0].label === g || ['Phê duyệt', 'Danh mục & tài liệu', 'Danh mục hệ thống', 'Tài liệu & Tri thức'].includes(g)); // MENU-7 (D-212 b): Phê duyệt một mục đơn
    // MENU-7 (D-212 d): mục chỉ xem (không Thêm / Sửa / Xóa / Nhập) có biểu tượng 👁 – chỉ chế độ thật, không với admin / Phê duyệt.
    const isAdmNav = !!(window.DC_HOST && DC_HOST.user && DC_HOST.user.isAdmin);
    // MENU-7 (D-212 d, mockup menu-12-nhom): Phê duyệt có 👁 khi người đó chỉ xem hộp duyệt chung, không duyệt loại nào (vd Trợ lý CEO).
    const eyeSpan = `<span class="nav-eye" title="Chỉ xem" aria-label="Chỉ xem">${I('eye')}</span>`;
    const aprNone = () => { const h = window.DC_HOST; return !!(h && h.perm) && !(h.menu || []).flatMap(g => g.items).some(i => i.link.startsWith('wf-inbox?type=') && i.link !== 'wf-inbox?type=wf-inbox' && h.perm(i.link).edit === true); };
    const eye = link => { const id = String(link || '').split('?')[0]; if (!db || isAdmNav) return ''; if (id === 'wf-inbox') return aprNone() ? eyeSpan : ''; if (id === 'ai-bot-tro-ly') return ''; /* AI-28.9b: Trợ lý chỉ cần quyền Xem nhưng vẫn hỏi được – không gắn dấu "chỉ xem" */ const p = Store.perm(id); return p.access !== false && !p.add && !p.edit && !p.del && !p.imp ? eyeSpan : ''; }; // MENU-6 (mockup gom-menu): nhóm còn 1 mục (Danh mục, Kho tri thức) hiện thẳng mục, nhãn = tên mục
    const gIcon = (g, icon) => (icon && U.hasIcon(icon) ? icon : U.GROUP_ICON[g] || 'clipboard'); // UI-6.53.2: biểu tượng nhóm chọn ở Cấu hình menu (ObjectMenu.IconName)
    nav.innerHTML = list.map(({ name: g, items, icon, lookupStart }) => (lookupStart ? '<li class="dc-nav-label" aria-hidden="true">Tra cứu</li>' : '') + (single(g, items) ? `<li class="dc-group dc-single" data-g="${esc(g)}"><a class="ai-icon" href="${APP.href(items[0].link || items[0].f.id)}" data-nav="${esc(items[0].link || items[0].f.id)}" title="${esc(g)}"><div class="menu-icon">${I(gIcon(g, icon))}</div><span class="nav-text ms-2 me-1">${esc(items[0].label)}</span>${(items[0].link || items[0].f.id) === 'wf-inbox' ? '<span class="badge badge-sm badge-secondary ms-auto" id="inboxCount"></span>' : ''}${eye(items[0].link || items[0].f.id)}</a></li>` : `<li class="dc-group" data-g="${esc(g)}"><a class="has-arrow ai-icon" href="javascript:void(0)" aria-expanded="false"><div class="menu-icon">${I(gIcon(g, icon))}</div><span class="nav-text ms-2 me-1">${esc(g)}</span></a><ul class="mm-collapse" aria-expanded="false">${items.map(({ f, label, link }) => `<li><a href="${APP.href(link || f.id)}" data-nav="${esc(link || f.id)}" title="${esc(label)}">${esc(label)}${eye(link || f.id)}${f.st === 'GAP' && !Store.isLive ? '<i class="gap-dot">GAP</i>' : ''}${(link || f.id) === 'wf-inbox' ? `<span class="badge badge-sm badge-secondary ms-2" id="inboxCount"></span>` : ''}</a></li>`).join('')}</ul></li>`)).join('');
    nav.querySelectorAll('li.dc-group:not(.dc-single) > a').forEach(a => a.onclick = () => openGroup(a.parentElement, !a.nextElementSibling.classList.contains('mm-show')));
    markNav(APP.current);
    updateCounts();
  }
  // FIX-1.4 (D-92): chế độ thật không âm thầm dùng menu cứng – admin thấy thông báo khi máy chủ không trả menu, hoặc DB còn nhóm tên cũ (chưa chạy script MENU-5).
  const OLD_GROUPS = ['Mua hàng & Kho', 'Sản xuất & Giá thành', 'Tích hợp & Chỉ số', 'Nhân sự & Phê duyệt', 'Tích hợp & KPI'];
  function navNotice(db) {
    const old = document.getElementById('navNotice'); if (old) old.remove();
    if (!Store.isLive || !(window.DC_HOST && DC_HOST.user && DC_HOST.user.isAdmin)) return;
    const msg = !db ? 'Không tải được menu từ máy chủ – đang hiện menu dự phòng.' : db.some(g => OLD_GROUPS.includes(g.name)) ? 'DB chưa chạy script menu MENU-5 (còn nhóm tên cũ).' : '';
    if (!msg) { configCheck(); return; }
    const nav = document.getElementById('navGroups'); if (!nav) return;
    nav.insertAdjacentHTML('beforebegin', `<div id="navNotice" class="nav-notice" role="alert" style="margin:8px 12px;padding:8px 10px;border-radius:8px;background:#fff4e5;color:#8a4b00;font-size:12px;line-height:1.4">${esc(msg)}</div>`);
  }
  // DEPLOY-SYNC-1.5 (D-134): admin thấy cảnh báo khi DB lệch bản chuẩn menu / quyền (chưa chạy quy trình cập nhật) – kiểm 1 lần / phiên (máy chủ nhớ 10 phút).
  let configChecked = false, configResult = null;
  function configCheck() {
    if (configChecked) { showConfigCheck(); return; }
    if (Store.isLive && (window.DC_HOST.user || {}).mustChangePassword) return; // FIX-E2E-1.5 (#66)
    configChecked = true;
    Store.query('ConfigCheck/Get').then(x => { configResult = x.ok && x.data; showConfigCheck(); });
  }
  // Sidebar dựng lại nhiều lần (khi tải dữ liệu) → vẽ lại cảnh báo từ kết quả đã nhớ.
  function showConfigCheck() {
    {
      const d = configResult; if (!d || !d.supported || !d.count) return;
      const nav = document.getElementById('navGroups'); if (!nav || document.getElementById('navNotice')) return;
      const tip = (d.listRow || []).slice(0, 8).map(r => r.kind + ': ' + r.item + (r.detail ? ' – ' + r.detail : '')).join(' · ');
      nav.insertAdjacentHTML('beforebegin', `<div id="navNotice" class="nav-notice" role="alert" title="${esc(tip)}" style="margin:8px 12px;padding:8px 10px;border-radius:8px;background:#fff4e5;color:#8a4b00;font-size:12px;line-height:1.4">Menu / quyền lệch bản chuẩn ${d.count} dòng – chạy cập nhật DB (Deploy-Database / db-init, deploy/README mục 9b).</div>`);
    }
  }
  APP._navNotice = navNotice;
  // Menu dự phòng (chế độ DEMO, hoặc khi máy chủ không trả menu): nhóm + thứ tự sinh từ cùng nguồn Seeds.Menu5Groups (CodeGen → catalog.menuGroups, D-93).
  function catalogNav() {
    if (CAT.menuGroups) {
      const ok = id => FN[id] && !CHILD.has(id) && !hiddenNow(id) && Store.perm(id).access !== false;
      return CAT.menuGroups.map(g => ({ name: g.name, items: g.items.filter(ok).map(id => ({ f: FN[id], label: MY.has(id) ? g.name : id === 'wf-inbox' ? 'Phê duyệt' : FN[id].fn, link: id })) })).filter(g => g.items.length);
    }
    const groups = {};
    Object.values(FN).forEach(f => { if (CHILD.has(f.id) || hiddenNow(f.id) || Store.perm(f.id).access === false) return; (groups[f.grp] = groups[f.grp] || []).push({ f, label: f.fn }); });
    const dash = groups['Điều hành'] || []; dash.sort(a => (a.f.id === 'dash-exec' ? -1 : 1));
    return CAT.menuOrder.filter(g => groups[g]).map(g => ({ name: g, items: groups[g] }));
  }
  // Mục "Phê duyệt" trên thanh bên (dbNav) và điều kiện mở #/wf-inbox bằng link (MENU-6 D-201 k – G2-QY-3) dùng CHUNG một hàm:
  // null = không hiện / không mở; 'Phê duyệt' = có quyền duyệt hoặc Hộp phê duyệt; 'Yêu cầu đã gửi' = chỉ gửi yêu cầu.
  // KD-1.8 (D-165 n): người xử lý đơn chỉ duyệt "Lệnh của agent" không có mục (vẫn mở được link ?type=ai-agent-cmd – xem route).
  APP.aprMenu = () => {
    if (!FN['wf-inbox'] || Store.perm('wf-inbox').access === false) return null;
    const host = window.DC_HOST;
    if (!host || !host.perm) return 'Phê duyệt';
    const aprTypes = (host.menu || []).flatMap(g => g.items).filter(i => i.link.startsWith('wf-inbox?type=') && i.link !== 'wf-inbox?type=wf-inbox' && host.perm(i.link).edit === true).map(i => i.link);
    const agentOnly = Store.perm('wf-inbox').approverOnly && !window.DC_APR_SENT && aprTypes.length > 0 && aprTypes.every(l => l === 'wf-inbox?type=ai-agent-cmd') && Store.perm('crm-order').edit === true;
    if (agentOnly) return null;
    return !aprTypes.length && !host.perm('wf-inbox').access && !!window.DC_APR_SENT ? 'Yêu cầu đã gửi' : 'Phê duyệt';
  };
  // Menu theo DATABASE (ObjectMenu × UserRole – api/User/GetCurrent → DC_HOST.menu): nhóm, tên mục, thứ tự, hiện / ẩn theo cấu hình ở màn
  // "Menu chức năng" (IsActive) + ma trận quyền (AllowAccess). FE KHÔNG tự ẩn mục nào: mọi mục máy chủ trả về đều lên sidebar,
  // kể cả màn dòng chi tiết, mục duyệt theo loại (wf-inbox?type=…) và mục chưa có màn hình (hiện trang báo "chưa có trên giao diện").
  function dbNav() {
    const menu = Store.isLive && window.DC_HOST && window.DC_HOST.menu;
    if (!menu || !menu.length) return null;
    const used = new Set();
    // MENU-4.2: bỏ bảng con / màn chưa làm / mục trùng kể cả khi DB chưa chạy script MENU4 (máy chủ vẫn trả mục IsActive = 1).
    // MENU-5 (D-79): #/bot-van-hanh, #/bot-dieu-hanh là quyền VÀO BOT (D-62) – không phải màn hình, không lên sidebar.
    // APR-1.1 (D-81 a): mọi mục "Phê duyệt › …" (wf-inbox?type=…) và "Hộp phê duyệt" cũ KHÔNG lên sidebar / tìm kiếm (DB giữ – là quyền duyệt);
    // thay bằng 1 mục "Phê duyệt" (màn tổng) trong nhóm Điều hành dưới Bảng điều hành (D-93) cho người có quyền duyệt / xem hộp chung / đã gửi yêu cầu.
    const skip = link => { const id = link.split('?')[0]; return (link === id && (CHILD.has(id) || HIDDEN_LIVE.has(id) || (WP_OLD.has(id) && APP.weekPlanOn()) || (id === 'week-plan' && Store.isLive && !APP.weekPlanOn()))) || id === 'wf-inbox' || /^bot-/.test(id) || (id === 'knowledge' && link !== id) || MY.has(id) || id === 'wf-task'; }; // MENU-7 (D-212 a, e): Trang chủ không còn là mục menu (về bằng logo / ⌂), Giao việc = nút trên Trang chủ – dòng + quyền giữ // MENU-6 (mockup gom-menu: Giao việc theo danh sách HOME-1.0): mục Giao việc chỉ cho người được giao việc (Thêm wf-task) – người khác xem việc của mình ở Trang chủ ④ / link // AI-6: mục quyền thư mục kho (knowledge?folder=…) không lên sidebar
    // MH-1.6 (D-217 c): mục Đơn mua hàng (#/scm-po) của vai không có quyền Mua hàng → mục "Mua hàng" (chế độ chỉ xem đơn mua – Store.perm poOnly).
    const hasBuy = menu.some(g => g.items.some(i => i.link === 'scm-purchase'));
    const poItem = i => (i.link === 'scm-po' && !hasBuy ? Object.assign({}, i, { link: 'scm-purchase', name: (FN['scm-purchase'] && FN['scm-purchase'].fn) || 'Mua hàng' }) : i);
    // PORTAL-BV-1 (D-234 b): mục quyền Bài viết không đứng riêng – có Nội dung trang khách thì ẩn, chưa có thì mở màn đó (chỉ tab Bài viết).
    const hasPortal = menu.some(g => g.items.some(i => i.link === 'sal-portal-content'));
    const artItem = i => (i.link === 'sal-portal-article' ? Object.assign({}, i, { link: 'sal-portal-content', name: 'Nội dung trang khách' }) : i);
    // MH-1.9 (D-217 c): mục Đơn mua hàng không lên thanh bên khi đã có Mua hàng (DB giữ IsActive = 1 để quyền Xem đơn mua còn tính).
    const out = menu.map(g => ({ name: g.name, icon: g.icon, items: g.items.filter(i => !(i.link === 'scm-po' && hasBuy) && !(i.link === 'sal-portal-article' && hasPortal)).map(poItem).map(artItem).filter(i => !skip(i.link)).filter(i => !used.has(i.link)).map(i => {
      used.add(i.link); const id = i.link.split('?')[0]; used.add(id);
      // Mục DB có mà FE chưa có màn: đăng ký màn giữ chỗ để bấm vào không rơi về trang tổng quan.
      if (!FN[id]) { FN[id] = { id, fn: i.name, name: i.name, grp: g.name, ph: '', types: [], table: null, rel: [], st: 'MAPPED', note: '' }; SCREENS[id] = (el, f) => { el.innerHTML = APP.header(f, '', { noNote: true }) + `<div class="card panel empty">${I('clipboard')}<h2 class="mt">Mục này chưa có màn hình trên giao diện</h2><p class="muted">Mục menu được cấu hình trong hệ thống nhưng giao diện chưa có màn hình tương ứng.</p></div>`; }; }
      return { f: FN[id], label: i.name || FN[id].fn, link: i.link };
    }) }));
    // Dự phòng khi DB CHƯA chạy seed / script MENU-5 (chưa có dòng ObjectMenu #/hr-my, #/adm-job, #/sys-import): màn FE đã có (f.extra) tạm thêm vào
    // nhóm của nó khi tài khoản được vào (adm-job: chỉ admin / người có quyền mục – FIN-IT). DB đã có dòng → mục lấy theo DB, không thêm.
    // "Việc của tôi" luôn đầu sidebar (nhóm riêng 1 mục).
    // FIX-1.5: chỉ hr-my (mọi người) và admin – sys-import nằm trong OPEN_SCREENS của host nên perm() luôn cho vào, không dùng làm điều kiện hiện menu.
    const isAdm = !!(window.DC_HOST && DC_HOST.user && DC_HOST.user.isAdmin);
    // HOME-1.4 (D-200 a): "Trang chủ" thay "Việc của tôi" (hr-my ẩn khỏi menu – #/hr-my chuyển hướng #/home); Giao việc (wf-task) cùng nhóm.
    // MENU-7 (D-212 a): Trang chủ / Giao việc không lên thanh bên – chỉ còn dự phòng cho màn quản trị (admin) khi DB chưa có dòng.
    Object.values(FN).forEach(f => { if (!f.extra || MY.has(f.id) || f.id === 'wf-task' || CHILD.has(f.id) || HIDDEN_LIVE.has(f.id) || used.has(f.id) || Store.perm(f.id).access === false || !isAdm) return; let g = out.find(x => x.name === f.grp); if (!g) { g = { name: f.grp, items: [] }; out.push(g); } g.items.push({ f, label: f.fn, link: f.id }); });
    const res = out.filter(g => g.items.length);
    // UI-6.40 (D-121): nhóm Danh mục hệ thống – mục đầu là trang tổng (thẻ theo quyền từng danh mục).
    // MENU-6 (D-201 b): "Danh mục" (#/sys-catalog) là dòng ObjectMenu thật – không chèn mục FE nữa; DB chưa chạy script MENU-6 (chưa có dòng) → chèn tạm khi nhóm còn mục.
    { const cg = res.find(g => g.name === 'Danh mục & tài liệu' || g.name === 'Danh mục hệ thống'); if (cg && FN['sys-catalog'] && Store.perm('sys-catalog').access !== false && !cg.items.some(i => i.link === 'sys-catalog')) cg.items.unshift({ f: FN['sys-catalog'], label: 'Danh mục', link: 'sys-catalog' }); }
    // MENU-7 (D-212 b, d – thay D-93 / D-109 / GOLIVE-1.2 G-QY-3): "Phê duyệt" là MỤC ĐẦU thanh bên (một dòng, số chờ duyệt) – chỉ với người có quyền duyệt
    // hoặc xem hộp phê duyệt chung; người chỉ GỬI yêu cầu theo dõi ở màn của mình + Trang chủ › Việc tôi cần làm (#/wf-inbox vẫn mở được bằng link – APP.aprMenu).
    // KD-1.8 (D-165 n): người xử lý đơn chỉ có quyền duyệt "Lệnh của agent" → không hiện mục (thẻ việc ở Trang chủ; vẫn mở được link #/wf-inbox?type=ai-agent-cmd).
    if (APP.aprMenu() === 'Phê duyệt') res.unshift({ name: 'Phê duyệt', items: [{ f: FN['wf-inbox'], label: 'Phê duyệt', link: 'wf-inbox' }] });
    const boardGroup = () => res.find(x => x.items.some(i => i.link === 'dash-exec')) || res.find(x => x.name === 'Ban điều hành' || x.name === 'Điều hành');
    const addBoard = item => { const at = res.length && res[0].name === 'Phê duyệt' ? 1 : 0; res.splice(at, 0, { name: 'Ban điều hành', items: [item] }); };
    // UI-6.52 (D-139 b): người chỉ có quyền tab Chỉ số / Giá vốn (không có Tổng quan) vẫn thấy mục Bảng điều hành, đầu nhóm Điều hành.
    if (FN['dash-exec'] && Store.perm('dash-exec').access !== false && !res.some(x => x.items.some(i => i.link === 'dash-exec'))) {
      const item = { f: FN['dash-exec'], label: 'Bảng điều hành', link: 'dash-exec' };
      const g = boardGroup();
      if (g) g.items.unshift(item); else addBoard(item);
    }
    // AI-28.9b (D-215 a): Vận hành trợ lý (ai-agents) nằm đúng chỗ DB trả (Quản trị hệ thống, sau Cấu hình menu) – không còn đẩy vào Ban điều hành.
    // Trợ lý (ai-bot-tro-ly – nhóm Trang chủ, không lên thanh bên) = mục đơn NGAY TRÊN Phê duyệt cho người có quyền "Trợ lý".
    if (FN['ai-bot-tro-ly'] && Store.perm('ai-bot-tro-ly').access === true) res.unshift({ name: 'Trợ lý', icon: 'msg', items: [{ f: FN['ai-bot-tro-ly'], label: 'Trợ lý', link: 'ai-bot-tro-ly' }] });
    for (let k = res.length - 1; k >= 0; k--) if (!res[k].items.length) res.splice(k, 1);
    // FIX-E2E-1.7 (D-163 j): menu lãnh đạo (có Bảng điều hành) theo việc – Điều hành / Phê duyệt / báo cáo ở trên; nhóm nghiệp vụ mà người đó CHỈ XEM
    // (không Thêm / Sửa / Xóa / Nhập mục nào) dời xuống cuối dưới tiêu đề "Tra cứu". Chỉ đổi cách hiện – dữ liệu menu / quyền giữ nguyên.
    if (Store.perm('dash-exec').access !== false && !isAdm) {
      const viewOnly = g => g.items.every(i => { const p = Store.perm(i.f.id); return !p.add && !p.edit && !p.del && !p.imp; });
      const keep = g => g.items.some(i => ['home', 'hr-my', 'wf-inbox', 'ai-bot-tro-ly'].includes(i.link)); // AI-28.9b: Trợ lý cũng giữ trên // MENU-7 (mockup menu-12-nhom split): chỉ Phê duyệt giữ trên – Ban điều hành chỉ xem cũng xuống "Tra cứu"
      const look = res.filter(g => !keep(g) && viewOnly(g));
      if (look.length >= 2) { const act = res.filter(g => !look.includes(g)); res.length = 0; res.push(...act, ...look.map((g, i) => Object.assign(g, { lookupStart: i === 0 }))); }
    }
    return res;
  }
  // Mở một nhóm menu (đóng các nhóm khác – kiểu metismenu của theme).
  function openGroup(li, on) {
    document.querySelectorAll('#navGroups > li.dc-group:not(.dc-single)').forEach(x => { const o = x === li && on; x.querySelector('ul').classList.toggle('mm-show', o); x.firstElementChild.setAttribute('aria-expanded', o ? 'true' : 'false'); });
  }
  // MENU-7 (D-212 d): màn chủ của tab con / màn gộp / thẻ danh mục / trang chi tiết (không có mục menu riêng).
  const navHost = h => (MENU6_OLD[h] || '').split('?')[0] || (Store.hostOf && Store.hostOf(h)) || (PARENT_OF[h] || [])[0] || (CATALOG_CARDS.includes(h) ? 'sys-catalog' : '') || (/-(detail|360)$/.test(h) ? h.replace(/-(detail|360)$/, '') : '');
  // MENU-7 (D-212 c): nhóm của màn cho đường dẫn đầu trang = nhóm trên menu thật (thanh bên DB), dự phòng menuGroups của catalog (CodeGen) – không dựa grp cũ module tự gán.
  const GRP_OF = {};
  (CAT.menuGroups || []).forEach(g => g.items.forEach(i => { if (!GRP_OF[i]) GRP_OF[i] = g.name; }));
  APP.grpOf = f => { if (!f) return ''; let h = f.id; for (let n = 0; n < 5 && h; n++) { if (GRP_OF[h]) return GRP_OF[h]; h = navHost(h); } return f.grp; };
  // Tô mục đang mở + mở nhóm chứa nó.
  function markNav(id) {
    if (!id) return;
    let act = null;
    // Mục có tham số (wf-inbox?type=…): tô đúng mục theo tham số đang mở; không có mục khớp thì tô mục cùng màn hình.
    const links = [...document.querySelectorAll('#navGroups [data-nav]')];
    const typed = APP.params && APP.params.type ? id + '?type=' + APP.params.type : id;
    let key = links.some(a => a.dataset.nav === typed) ? typed : links.some(a => a.dataset.nav === id) ? id : ((links.find(a => a.dataset.nav.split('?')[0] === id) || {}).dataset || {}).nav;
    // MENU-7 (D-212 d): đang xem tab con / màn gộp / thẻ danh mục / trang chi tiết (không có mục riêng) → tô mục của màn chủ, mở đúng nhóm.
    if (!key) {
      let h = id;
      for (let n = 0; n < 4 && h && !key; n++) {
        h = navHost(h);
        if (h && links.some(a => a.dataset.nav === h)) key = h;
      }
    }
    links.forEach(a => { const on = a.dataset.nav === key; a.classList.toggle('mm-active', on); a.parentElement.classList.toggle('mm-active', on); if (on) act = a; });
    document.querySelectorAll('#navGroups > li.dc-group').forEach(li => { const on = !!act && li.contains(act); li.classList.toggle('mm-active', on); if (on) openGroup(li, true); });
  }
  // RESP-1.2 (D-156 a, b): 2 mốc chung – máy tính ≥ 1200 menu trái đầy đủ; máy tính bảng + điện thoại (< 1200) menu thành
  // NGĂN KÉO (nút ☰, phủ lên nội dung, chạm nền / chọn mục / Esc để đóng – body.dc-navdrawer, CSS app.css "Khung app").
  // Chỉ đổi kiểu khi vượt mốc: bàn phím điện thoại bật lên (resize) không đóng ngăn kéo đang mở.
  const wrapEl = () => document.getElementById('main-wrapper');
  let sideStyle = null;
  const SIDE_KEY = 'dc.sideCollapsed';
  const sideCollapsed = () => { try { return localStorage.getItem(SIDE_KEY) === '1'; } catch (e) { return false; } };
  const syncCollapseBtn = () => { const b = document.getElementById('sideCollapse'), el = wrapEl(); if (!b || !el) return; const on = el.classList.contains('menu-toggle'); b.innerHTML = on ? '<span aria-hidden="true">›</span>' : '<span aria-hidden="true">‹</span> Thu gọn'; b.title = on ? 'Mở rộng menu' : 'Thu gọn menu'; b.setAttribute('aria-label', b.title); };
  function toggleSidebar() {
    const el = wrapEl(); el.classList.toggle('menu-toggle'); el.classList.remove('iconhover-toggle');
    el.querySelector('.hamburger').classList.toggle('is-active', el.classList.contains('menu-toggle'));
    if (sideStyle === 'full') { try { localStorage.setItem(SIDE_KEY, el.classList.contains('menu-toggle') ? '1' : '0'); } catch (e) { /* trình duyệt chặn lưu – bỏ qua */ } }
    syncCollapseBtn();
  }
  function syncSidebar() {
    const w = innerWidth, el = wrapEl(); if (!el) return;
    const style = w < 1200 ? 'overlay' : 'full';
    if (style !== sideStyle) {
      sideStyle = style;
      document.body.setAttribute('data-sidebar-style', style);
      document.body.classList.toggle('dc-navdrawer', style === 'overlay');
      el.classList.remove('menu-toggle', 'iconhover-toggle');
      // DMTC-1.5 (D-168): máy tính nhớ trạng thái thu gọn menu (localStorage); ngăn kéo < 1200 luôn bắt đầu đóng.
      const keep = style === 'full' && sideCollapsed();
      if (keep) el.classList.add('menu-toggle');
      const hb = el.querySelector('.nav-header .hamburger'); if (hb) hb.classList.toggle('is-active', keep);
      syncCollapseBtn();
    }
    const cb = document.querySelector('.content-body'); if (cb) cb.style.minHeight = (innerHeight - 75) + 'px';
  }
  // FIX-E2E-1.5 (#66): mật khẩu tạm → không đếm cảnh báo / chờ duyệt (máy chủ chặn mọi API khác; trước đây GetAlerts 403 → tự tính từ 7 bảng → 403 hàng loạt).
  const forcedPwd = () => Store.isLive && !!((window.DC_HOST || {}).user || {}).mustChangePassword;
  function updateCounts() {
    if (forcedPwd()) return;
    const list = APP.alerts();
    // Chế độ API có kết quả chuông: số chờ duyệt = cảnh báo APPROVAL_PENDING (đúng hộp duyệt của người đăng nhập), không cần tải bảng ApprovalRequest.
    const pendAlert = live.alerts && list.find(a => a.code === 'APPROVAL_PENDING');
    // APR-1.1: số trên mục "Phê duyệt" = số Chờ tôi duyệt (ApprovalRequest/GetMyPending – modules/hr.js, làm mới 30 giây) khi đã có.
    // SCB-1.2: chế độ API chưa có kết quả chuông → 0 (không tải bảng ApprovalRequest – vai trò không có quyền duyệt bị 403 ở lượt vẽ đầu).
    const n = APP.aprCount != null ? APP.aprCount : live.alerts ? (pendAlert ? pendAlert.n : 0) : Store.isLive ? 0 : Store.rows('ApprovalRequest').filter(a => ['Pending', 'InProgress'].includes(a.RequestStatus)).length;
    const c = document.getElementById('inboxCount'); if (c) { c.textContent = n; c.style.display = n ? '' : 'none'; }
    // FIX-E2E-1.6 #50: số trên chuông = số LOẠI cảnh báo (đã gộp theo loại, lọc theo quyền ở máy chủ); tổng mục ở chú thích.
    const nc = document.getElementById('notifyCount'); if (nc) { nc.textContent = list.length + (APP.inboxUnread || 0); nc.title = live.alerts ? (APP.inboxUnread ? APP.inboxUnread + ' thông báo chưa đọc · ' : '') + list.reduce((s, a) => s + (a.n || 0), 0) + ' mục trong ' + list.length + ' loại cảnh báo' : ''; }
  }
  APP.updateCounts = updateCounts;
  // ---------- RETAIL-2: đơn khách lẻ mới (anh báo 2026-11-27: đặt đơn xong trang quản trị không có thông báo, không biết xem ở đâu) ----------
  // Nguồn: cảnh báo RETAIL_ORDER_NEW của Common/GetAlerts (chỉ người có quyền Xem màn Đơn khách lẻ). Có đơn mới → khung báo nổi giữ tới khi bấm,
  // số đếm cạnh menu Bán lẻ › Đơn khách lẻ; đang mở màn đó thì tự tải lại danh sách.
  const RETAIL_SCREEN = 'sal-retail-order';
  function retailCount() { const a = live.alerts && live.alerts.find(x => x.code === 'RETAIL_ORDER_NEW'); return a ? a.n : 0; }
  function retailBadge() {
    const n = retailCount();
    const link = document.querySelector('#navGroups [data-nav="' + RETAIL_SCREEN + '"]');
    const targets = link ? [link, link.closest('li.dc-group') && link.closest('li.dc-group').querySelector(':scope > a')].filter(Boolean) : [];
    targets.forEach(a => {
      let b = a.querySelector(':scope > .dc-nav-count');
      if (!b) { b = document.createElement('span'); b.className = 'badge badge-sm badge-danger ms-auto dc-nav-count'; b.title = 'Đơn khách lẻ mới chờ xác nhận'; a.appendChild(b); }
      b.textContent = n; b.style.display = n ? '' : 'none';
    });
  }
  function retailNotice(added, total) {
    let el = document.getElementById('dcRetailNotice');
    if (!el) { el = document.createElement('div'); el.id = 'dcRetailNotice'; el.className = 'dc-toast warn dc-retail-notice'; el.setAttribute('role', 'status'); (document.getElementById('toasts') || document.body).appendChild(el); }
    el.innerHTML = I('bell') + '<div><b>' + (added > 0 ? 'Có ' + added + ' đơn khách lẻ mới' : 'Có đơn khách lẻ chờ xác nhận') + '</b>'
      + '<div class="small">' + total + ' đơn đặt trên web đang chờ gọi khách xác nhận</div>'
      + '<div class="mt-1"><button type="button" class="btn xs primary" data-rgo>Xem đơn</button> <button type="button" class="btn xs" data-rx>Để sau</button></div></div>';
    el.querySelector('[data-rgo]').onclick = () => { el.remove(); APP.go(RETAIL_SCREEN + '?status=New'); };
    el.querySelector('[data-rx]').onclick = () => el.remove();
    // Điện thoại / máy tính bảng dọc: khung nổi che nội dung màn đang làm → tự ẩn sau 15 giây (số đếm đỏ cạnh menu Bán lẻ + chuông vẫn còn).
    if (window.matchMedia && matchMedia('(max-width: 900px)').matches) { clearTimeout(el._hide); el._hide = setTimeout(() => el.remove(), 15000); }
  }
  function retailWatch() {
    if (!live.alerts) return;
    const n = retailCount();
    let seen = null; try { seen = sessionStorage.getItem('dcRetailNew'); } catch (e) { /* trình duyệt chặn lưu trữ */ }
    const prev = live.retailN != null ? live.retailN : seen != null ? +seen : null;
    if (n > 0 && (prev == null || n > prev)) {
      // Đang mở sẵn màn Đơn khách lẻ: không cần khung báo (danh sách tự tải lại ngay dưới).
      if (APP.current !== RETAIL_SCREEN) retailNotice(prev == null ? 0 : n - prev, n);
      if (APP.current === RETAIL_SCREEN && !overlayOpen()) APP.refresh();
    }
    live.retailN = n; try { sessionStorage.setItem('dcRetailNew', String(n)); } catch (e) { /* bỏ qua */ }
    retailBadge();
  }
  APP.retailBadge = retailBadge;
  // ---------- Cảnh báo ----------
  // Chế độ API (BE3.3): Common/GetAlerts – server tính theo quyền Xem + chi nhánh đang chọn, cache 60 giây; giao diện hỏi lại mỗi 30 giây.
  // Chưa có kết quả → danh sách rỗng (không kéo 7 bảng về trình duyệt). API lỗi / backend cũ chưa có → tính cục bộ như mockup.
  const SEV_COLOR = { HIGH: 'red', MEDIUM: 'orange', LOW: 'blue' };
  const ALERT_ICON = { RETAIL_ORDER_NEW: 'bell', STOCK_BELOW_MIN: 'alert', APPROVAL_PENDING: 'approve', QC_INCOMING_PENDING: 'shield', LOT_ON_HOLD: 'shield', TEMPERATURE_OUT_OF_RANGE: 'thermo', COMPLAINT_OVERDUE: 'msg', COMPLAINT_OPEN: 'msg', OUTBOUND_FAILED: 'bot', LOT_EXPIRING: 'lot', ACCOUNT_RESIGNED_OPEN: 'key', SHIFT_SHORT: 'users', CLEAN_TRAYS_SHORT: 'recycle', ROUTE_NOT_READY: 'truck', SALES_TASKS: 'clipboard' }; // UI-6.46
  const live = { alerts: null, at: 0, busy: false, branch: null, failed: false };
  // RETAIL-2: hỏi chuông mỗi 30 giây (máy chủ vẫn đệm 60 giây, đơn khách lẻ mới làm mới đệm ngay) – đơn mới hiện trong ≤ 30 giây.
  const ALERT_TTL = 30000;
  function pullAlerts() {
    if (Store.isLive && APP.inbox) APP.inbox.pull();   // NOTIFY-WEB-1 (D-208): tin của tôi trên kênh WEB – cùng nhịp 30 giây với chuông
    if (!Store.isLive || live.busy) return;
    const br = Store.ctx.branch || '';
    if (live.branch === br && Date.now() - live.at < ALERT_TTL - 3000) return; // chừa 3 giây: hẹn giờ lệch vài ms không làm mất trọn một lượt hỏi
    live.busy = true;
    Store.query('Common/GetAlerts', { branchId: br }).then(x => {
      live.busy = false; live.at = Date.now(); live.branch = br; live.failed = !x.ok;
      const SEV_ORD = { HIGH: 0, MEDIUM: 1, LOW: 2 };
      live.alerts = x.ok ? [...x.list].sort((p, q) => (SEV_ORD[p.severity] ?? 1) - (SEV_ORD[q.severity] ?? 1)).map(a => ({ code: a.code, c: SEV_COLOR[a.severity] || 'orange', i: ALERT_ICON[a.code] || 'alert', t: a.title || a.code, s: a.detail || '', go: String(a.route || '').replace(/^#\//, ''), n: a.count || 0 })) : null;
      updateCounts();
      retailWatch();
      if (APP.current === 'dash-exec' && !overlayOpen() && !cycleActive) APP.refresh();
    });
  }
  APP.alerts = () => {
    if (forcedPwd()) return [];
    if (Store.isLive) {
      pullAlerts();
      if (live.alerts) return live.alerts;
      if (!live.failed) return [];
    }
    const a = [];
    const bal = U.group(Store.rows('InventoryBalance'), 'IngredientId');
    const low = Store.rows('InventoryPolicie').filter(p => U.sum(bal[p.IngredientId] || [], 'AvailableQuantity') < (p.MinimumStock || 0));
    if (low.length) a.push({ c: 'red', i: 'alert', t: low.length + ' nguyên liệu dưới ngưỡng an toàn', s: low.slice(0, 4).map(p => Store.label('Ingredient', p.IngredientId)).join(', ') + (low.length > 4 ? '…' : '') + ' · InventoryBalance vs InventoryPolicie', go: 'scm-inv-balance' });
    const pend = Store.rows('ApprovalRequest').filter(r => ['Pending', 'InProgress'].includes(r.RequestStatus)); if (pend.length) a.push({ c: 'orange', i: 'approve', t: pend.length + ' yêu cầu chờ phê duyệt', s: 'ApprovalRequest.RequestStatus = Pending/InProgress', go: 'wf-inbox' });
    Store.rows('QCInspectionLine').filter(l => l.Result === 'HOLD').forEach(l => a.push({ c: 'red', i: 'shield', t: 'QC tạm giữ: ' + Store.label('Ingredient', l.IngredientId), s: (l.Remark || '') + ' · QCInspectionLine.Result = HOLD', go: 'qc-inspection' }));
    const tl = Store.rows('TemperatureLog').filter(x => x.IsWithinRange === 0); if (tl.length) a.push({ c: 'orange', i: 'thermo', t: tl.length + ' lần đo nhiệt độ ngoài ngưỡng (48h)', s: 'TemperatureLog.IsWithinRange = 0', go: 'qc-temperature' });
    const cp = Store.rows('CustomerComplaint').filter(x => ['Open', 'InProgress'].includes(x.ComplaintStatus)); if (cp.length) a.push({ c: 'orange', i: 'msg', t: cp.length + ' phản ánh đang mở', s: 'CustomerComplaint.ComplaintStatus', go: 'log-complaint' });
    const om = Store.rows('OutboundMessage').filter(x => x.MessageStatus === 'Failed'); if (om.length) a.push({ c: 'red', i: 'bot', t: om.length + ' tin nhắn gửi lỗi', s: 'OutboundMessage.MessageStatus = Failed', go: 'int-outbound' });
    const exp = Store.rows('MaterialLot').filter(l => l.Status === 'Available' && l.ExpiryDate && l.ExpiryDate.slice(0, 10) <= U.addDays(Store.ctx.date, 2)); if (exp.length) a.push({ c: 'orange', i: 'lot', t: exp.length + ' lô sắp hết hạn trong 2 ngày', s: 'MaterialLot.ExpiryDate (FEFO)', go: 'scm-lot' });
    return a;
  };
  // ---------- Header ----------
  // Chế độ API: bỏ các câu "dữ liệu demo" cố định trong mô tả màn hình của mockup.
  APP.liveText = html => (Store.hasHost && Store.mode === 'api') ? html.replace(/\s*\(DỮ LIỆU DEMO\)/g, '').replace(/;?\s*số liệu trên mockup là DEMO\.?/g, '.') : html;
  // Chế độ dữ liệu thật: bỏ các phần chỉ để trình diễn của mockup (tên bảng / cột, ghi chú GAP, truy vết DB) – CLAUDE.md 4.4.
  const LIVE = () => Store.isLive;
  // NET-2 (anh: không dòng mô tả dưới tiêu đề): dòng phụ chỉ lặp lại tên màn (vd Chấm công / Chấm công) → bỏ khi bật lớp net; bỏ net là như cũ.
  const NET_DUP_SUB = (f, opt) => document.documentElement.classList.contains('net') && String(f.fn || '').trim().toLowerCase() === String(opt.title || f.name || '').trim().toLowerCase();
  APP.header = (f, actions, opt = {}) => APP.liveText(APP._header(f, actions, opt));
  // MENU-7 (D-212 a): đầu đường dẫn là biểu tượng ⌂ (về Trang chủ – aria-label / title "Trang chủ"); màn Trang chủ: ⌂ + chữ, không link.
  APP._header = (f, actions, opt = {}) => `<div class="breadcrumb">${f.id === 'home' ? `<span class="bc-home" aria-hidden="true">${I('home')}</span><strong>Trang chủ</strong>` : `<a class="bc-home" href="${APP.href(APP.home())}" aria-label="Trang chủ" title="Trang chủ">${I('home')}</a><span>›</span>${APP.MENU6.catalog.has(f.id) && LIVE() ? `<a href="${APP.href('sys-catalog')}">‹ Danh mục</a><span>›</span>` : (g => g && g !== 'Trang chủ' && g !== f.name ? `<span>${esc(g)}</span><span>›</span>` : '')(f.id === 'wf-inbox' ? '' : APP.grpOf(f))}<strong>${esc(f.name)}</strong>`}</div>
    <div class="page-heading"><div><h1>${esc(opt.title || f.name)}<button class="help-q" type="button" data-help-open="${esc(f.id || '')}" title="Hướng dẫn sử dụng màn này" aria-label="Hướng dẫn sử dụng">?</button></h1>${opt.noSub || (!opt.sub && NET_DUP_SUB(f, opt)) ? '' : `<div class="subtitle">${opt.sub || esc(f.fn) + (!LIVE() && f.rel && f.rel.length ? ' · Liên quan: ' + f.rel.join(', ') : '')}</div>`}</div><div class="heading-actions">${actions || ''}${f.table && !LIVE() ? `<button class="btn" data-trace="${f.table}">${I('database')} Truy vết DB</button>` : ''}</div></div>${opt.noNote || LIVE() ? '' : UI.gapNote(f)}`;
  // ---------- Màn hình chung theo schema (dùng cho chức năng chưa có màn hình chuyên biệt) ----------
  const PREF_NO = ['OrderNumber', 'ContractNumber', 'RequestNumber', 'PurchaseOrderNumber', 'ReceiptNumber', 'LotNumber', 'IssueNumber', 'CountNumber', 'PlanNumber', 'ProductionOrderNumber', 'BatchNumber', 'PackingOrderNumber', 'DeliveryNumber', 'RouteNo', 'InspectionNumber', 'CleaningBatchNumber', 'TransactionNumber', 'RequirementNo', 'RequestNo', 'ComplaintNo', 'Code', 'MetricCode', 'ChannelCode', 'BotCode', 'ItemCode', 'LicensePlate', 'VersionCode', 'UserName'];
  APP.pickCols = (t, max = 8) => {
    const M = Store.colmeta[t]; const cand = Object.values(M).filter(m => !Store.isDeprecated(t, m.name) && !UI.hidden(t, m.name) && ['Form / Hiển thị', 'Trạng thái (badge + lọc)', 'Lookup (tham chiếu)'].includes(m.usage) && !/Note|Description|Remark|Json|Url|Instructions|Hash|Secret|Address|Email|Phone|IdempotencyKey|Correlation|External|Provider|Watermark|Changes|Specification|Condition|Latitude|Longitude|Avatar|Has$|^CompanyId$|DateOfBirth|Gender/.test(m.name)
      && !(Store.isLive && !Store.target(t, m.name) && Store.rows(t).slice(0, 5).some(r => /^[0-9a-f]{8}-[0-9a-f]{4}-/i.test(String(r[m.name] || ''))))); // FIX-E2E-1.6 (#75): bỏ cột mã GUID không tham chiếu
    const out = []; const push = m => { if (m && !out.includes(m) && out.length < max) out.push(m); };
    push(cand.find(m => PREF_NO.includes(m.name)));
    push(cand.find(m => ['Name', 'FullName', 'DisplayName', 'MetricName', 'ChannelName', 'BotName', 'ItemName', 'NameVN', 'MealName', 'FileName'].includes(m.name)));
    cand.filter(m => m.usage.startsWith('Lookup') && Store.target(t, m.name)).slice(0, 3).forEach(push);
    cand.filter(m => /Date|At$|Time$/.test(m.name)).slice(0, 1).forEach(push);
    cand.filter(m => /decimal|int/.test(m.type) && !m.name.endsWith('Id')).slice(0, 2).forEach(push);
    cand.filter(m => !m.usage.startsWith('Trạng thái')).forEach(push);
    const s = cand.find(m => m.usage.startsWith('Trạng thái')); if (s) { if (out.length >= max) out.pop(); out.push(s); }
    // RESP-1.3 (D-156 c): từ cột thứ 6 (trừ trạng thái) là cột phụ – ẩn ở máy tính bảng / điện thoại, xem đủ ở trang chi tiết.
    return out.map((m, i) => ({ k: m.name, label: U.colLabel(m.name), num: /decimal|int/.test(m.type) && !m.name.endsWith('Id') && m.usage !== 'Trạng thái (badge + lọc)', minor: i >= 5 && !m.usage.startsWith('Trạng thái') }));
  };
  APP.nextStatus = (t, col, v) => { const d = Store.statusDef(t, col); if (!d || !d.flow) return null; /* FIX-1.5: định nghĩa trạng thái từ máy chủ có thể không có flow */ const flow = d.flow.split(';')[0]; const main = flow.split('→').map(s => s.trim().split('/')[0].trim()); const i = main.indexOf(v); return i >= 0 && i < main.length - 1 ? main[i + 1] : null; };
  // UI-6.10 (D-88 b): chỉ số mặc định của màn danh sách chung – Tổng bản ghi, trạng thái (tối đa 2 nhóm nhiều nhất), Thêm mới 30 ngày (CreatedDate),
  // Sửa gần nhất (ModifiedDate); tối đa 4 thẻ; bảng chỉ ra < 2 chỉ số thì hàng chỉ số tự ẩn (CSS data-n).
  APP.defaultKpis = (t, rows, sc, statusChips) => {
    const cards = [UI.kpi('Tổng bản ghi', U.num(rows.length), '', 'clipboard', 'green')];
    (statusChips || []).slice(0, 2).forEach(([k, v], i) => cards.push(UI.kpi(UI.statusVi(t, sc, String(k).startsWith('__in:') ? String(k).slice(5).split('|')[0] : k) || '(trống)', U.num(v.length), '', 'layers', ['blue', 'orange'][i])));
    const since = U.addDays(Store.ctx.date, -30);
    if (rows.some(r => r.CreatedDate)) cards.push(UI.kpi('Thêm mới 30 ngày', U.num(rows.filter(r => r.CreatedDate && U.day(r.CreatedDate) >= since).length), '', 'plus', 'purple'));
    const mod = rows.map(r => r.ModifiedDate).filter(Boolean).sort().pop();
    if (mod && cards.length < 4) cards.push(UI.kpi('Sửa gần nhất', U.date(mod), '', 'edit', 'gray'));
    return cards.slice(0, 4).join('');
  };
  const CLOSED_ST = new Set(['Terminated', 'Expired', 'Cancelled', 'Canceled', 'Closed', 'Received', 'FullyReceived', 'Completed', 'Rejected', 'Superseded', 'Obsolete', 'Delivered']); // FIX-E2E-1.8: 'Resolved' (Đã xử lý) chưa Đóng – vẫn hiện ở Còn hiệu lực
  // DMTC-4.11–4.25 (D-174 h, Đợt 3 – danh mục nhỏ): khuôn danh sách gọn tự động cho màn danh mục (chế độ thật) – tab Tất cả · Đang hoạt động · Ngừng hoạt động
  // (ROADMAP ghi "Đang dùng / Ngừng dùng" – dùng đúng từ điển trạng thái D-88 c cho khớp cột Trạng thái) chỉ khi bảng có cột trạng thái (Status… / IsActive);
  // lọc Trạng thái + cột tham chiếu (tên) + cột loại trong danh mục dùng chung – chỉ cột có ≥ 2 giá trị; tìm theo mọi cột hiện.
  APP.CAT_L2 = new Set(['log-packaging-type', 'scm-uom', 'scm-warehouse', 'scm-zone', 'scm-location', 'prod-line', 'prod-workstation', 'adm-position', 'hr-shift', 'log-vehicle', 'adm-admin-unit', 'kpi-definition', 'adm-document', 'int-channel', 'int-bot', 'int-identity', 'adm-job', 'adm-reference']);
  const viOr = (t, k, v) => { const x = UI.statusVi(t, k, v); return x && !/^\(chưa dịch/.test(x) ? x : v; };   // mã ngoài danh mục → hiện như cột (không "(chưa dịch…)")
  APP.catL2 = (t, cols, item, rows) => {
    const meta = Store.colmeta[t] || {}, sc = Store.statusCol(t) || (meta.IsActive ? 'IsActive' : null);
    const on = v => v === 'Active' || v === true || v === 1 || v === '1' || v === 'true';
    const L2 = { item: item || 'bản ghi', unit: 'dòng', placeholder: 'Tìm…', filters: [] };
    if (sc) {
      L2.tabs = [{ k: 'all', label: 'Tất cả', pred: () => true }, { k: 'on', label: UI.STATUS_VI.Active || 'Đang hoạt động', pred: r => on(r[sc]) }, { k: 'off', label: UI.STATUS_VI.Inactive || 'Ngừng hoạt động', pred: r => !on(r[sc]) }];
      L2.filters.push({ k: 'st', label: 'Trạng thái', get: r => String(r[sc] ?? ''), fmt: v => (sc === 'IsActive' ? (on(v) ? L2.tabs[1].label : L2.tabs[2].label) : UI.statusVi(t, sc, v) || v || '(trống)') });
    }
    // Cột loại: thuộc danh mục dùng chung, hoặc tên …Type / …Kind có 2 – 12 giá trị – không phụ thuộc danh mục đã tải hay chưa (nhãn tính lúc vẽ).
    const nv = k => (rows ? new Set(rows.map(r => r[k] ?? '')).size : 2);
    cols.filter(c => c.k !== sc && nv(c.k) > 1 && (Store.target(t, c.k) || ((Store.isRefCol(t, c.k) || /(Type|Kind)$/.test(c.k)) && nv(c.k) <= 12))).slice(0, 3).forEach(c => {
      const dst = Store.target(t, c.k);
      L2.filters.push({ k: 'f_' + c.k, label: c.label, get: r => (r[c.k] == null || r[c.k] === '' ? '__none' : String(r[c.k])), fmt: v => (v === '__none' ? 'Chưa chọn' : dst ? Store.label(dst, v) || 'Khác' : viOr(t, c.k, v)) });
    });
    return L2;
  };
  APP.genericList = (el, f, opt = {}) => {
    const autoCat = !opt.list2 && Store.isLive && APP.CAT_L2.has(f.id) && f.table;
    if (autoCat) opt = Object.assign({}, opt, { list2: APP.catL2(f.table, opt.cols || APP.pickCols(f.table), opt.item || String(f.name || '').toLowerCase(), (opt.rows || (() => Store.rows(f.table)))()) });
    const t = f.table, perm = Store.perm(f.id), sc = Store.statusCol(t);
    const rowsFn = opt.rows || (() => Store.rows(t));
    const cols = opt.cols || APP.pickCols(t);
    const stat = sc ? U.group(rowsFn(), sc) : {};
    // GOLIVE-1.3 (IT-3.19-1): mã khác nhau cùng nhãn tiếng Việt (vd Success / Succeeded = Thành công) → một chip (lọc '__in:a|b').
    const statusChips = sc ? Object.values(Object.entries(stat).reduce((m, [k, v]) => { const lb = UI.statusVi(t, sc, k) || k; (m[lb] = m[lb] || [[], []])[0].push(k); m[lb][1].push(...v); return m; }, {}))
      .map(([ks, v]) => [ks.length > 1 ? '__in:' + ks.join('|') : ks[0], v]).sort((a, b) => b[1].length - a[1].length) : [];
    // FIX-E2E-1.6 (D-163 f – #12, #60): chứng từ có trạng thái đóng (chấm dứt / hủy / nhận đủ…) → mặc định chip "Còn hiệu lực" (ẩn đã đóng), mới nhất lên đầu.
    const closedIn = sc && opt.openChip !== false ? Object.keys(stat).filter(k => CLOSED_ST.has(k)) : [];
    const openChip = closedIn.length && closedIn.length < Object.keys(stat).length ? '__notin:' + closedIn.join('|') : '';
    const openCount = openChip ? rowsFn().filter(r => !closedIn.includes(String(r[sc]))).length : 0;
    // DMTC-1.1 (D-168 b): opt.list2 = khung danh sách gọn (UI.table cfg.list2) – tab lọc nhanh nằm TRONG khung bảng (DMTC-2.6, D-173 b2: tab → thông báo aboveTable → thanh công cụ → bảng) thay thẻ chỉ số + chip trạng thái;
    // opt.headBtns (nút thêm ở đầu trang, vd. Quản lý nhóm), opt.headSub (dòng phụ dưới tiêu đề), opt.addLabel, opt.aboveTable (thông báo đặt trên bảng).
    const L2 = opt.list2 || null;
    if (L2) {
      el.innerHTML = APP.header(f, `${opt.headBtns || ''}${perm.exp !== false ? `<button class="btn" data-act="export">${I('export')} Xuất CSV</button>` : ''}${opt.noAdd || UI.viewOnly(t) || perm.add === false ? '' : `<button class="btn primary" data-act="add">${I('plus')} ${esc(opt.addLabel || 'Tạo mới')}</button>`}`, opt.headSub ? { sub: opt.headSub } : (L2.tabs ? { noSub: true } : {}))
        + (opt.top || '') + `<div class="card panel dl-card${L2.tabs ? ' dl-in' : ''}">${L2.tabs ? '<div class="tabs dl-tabs" role="tablist" data-dltabs></div>' : ''}${opt.aboveTable ? '<div class="dl-above">' + opt.aboveTable + '</div>' : ''}<div id="gt"></div></div>`;
    } else el.innerHTML = APP.header(f, `${perm.exp !== false ? `<button class="btn" data-act="export">${I('export')} Xuất CSV</button>` : ''}${opt.noAdd || UI.viewOnly(t) || perm.add === false ? '' : `<button class="btn primary" data-act="add">${I('plus')} Tạo mới</button>`}`) + (opt.top || '') +
      `<div class="kpis" data-kpis>${opt.kpis !== undefined ? opt.kpis : APP.defaultKpis(t, rowsFn(), sc, statusChips)}</div>
      <div class="card panel">${sc ? `<div class="row-flex mb"><span class="small muted">${LIVE() ? 'Lọc nhanh:' : 'Lọc nhanh ' + sc + ':'}</span>${openChip ? `<button class="chip active" data-st="${openChip}">Còn hiệu lực · ${openCount}</button>` : ''}<button class="chip ${openChip ? '' : 'active'}" data-st="">Tất cả</button>${statusChips.map(([k, v]) => `<button class="chip" data-st="${esc(k)}">${esc(UI.statusVi(t, sc, k.startsWith('__in:') ? k.slice(5).split('|')[0] : k) || '(trống)')} · ${v.length}</button>`).join('')}</div>` : ''}<div id="gt"></div></div>`;
    const fks = cols.filter(c => Store.target(t, c.k)).slice(0, 1).map(c => { const vals = [...new Set(rowsFn().map(r => r[c.k]).filter(Boolean))]; return { k: c.k, label: c.label, options: vals.map(v => ({ v, l: Store.label(Store.target(t, c.k), v) })).sort((a, b) => a.l.localeCompare(b.l)) }; });
    const ref = {}; APP._lastTbl = ref;
    const tbl = UI.table(el.querySelector('#gt'), {
      table: t, cols, rows: rowsFn, filters: L2 ? [] : fks, pageSize: L2 ? 20 : 10, initFilter: openChip && !L2 ? { [sc]: openChip } : null, navKey: APP.current,
      list2: L2 ? Object.assign({ tabsEl: el.querySelector('[data-dltabs]') }, L2) : null,
      sort: opt.sort || (rowsFn().some(r => r.CreatedDate) ? 'CreatedDate' : null), dir: opt.sort ? (opt.dir || 1) : -1, onRow: id => (opt.onRow ? opt.onRow(id) : APP.openDetail(t, id, f)),
      actions: r => { const nx = sc && !LIVE() && APP.nextStatus(t, sc, r[sc]); return `${L2 ? '' : `<button class="btn xs" data-view="${r.Id}" title="Xem chi tiết">${I('eye')}</button>`}${UI.readOnly(t) ? '' : ` <button class="btn xs" data-edit="${r.Id}" title="Sửa" ${perm.edit === false ? 'disabled' : ''}>${I('edit')}</button>`}${nx && !opt.noTransit && !LIVE() ? ` <button class="btn xs" data-next="${r.Id}" data-to="${nx}" ${perm.edit === false ? 'disabled' : ''} title="${sc}: ${r[sc]} → ${nx}">→ ${esc(UI.statusVi(t, sc, nx))}</button>` : ''}${perm.del && !UI.readOnly(t) ? ` <button class="btn xs danger" data-del="${r.Id}" title="Xóa">${I('trash')}</button>` : ''}`; },
      after: tb => {
        tb.querySelectorAll('[data-view]').forEach(b => b.onclick = () => APP.openDetail(t, b.dataset.view, f));
        tb.querySelectorAll('[data-edit]').forEach(b => b.onclick = () => (opt.onEdit ? opt.onEdit(b.dataset.edit) : UI.form(t, Store.get(t, b.dataset.edit), { title: f.name, onSave: () => APP.refresh() })));
        tb.querySelectorAll('[data-next]').forEach(b => b.onclick = () => { const r = Store.get(t, b.dataset.next); UI.confirm(`Chuyển <b>${esc(Store.label(t, r))}</b> từ ${UI.badge(r[sc], t, sc)} sang ${UI.badge(b.dataset.to, t, sc)}?<div class="small muted mt">Ghi vào <code>${t}.${sc}</code> và <code>AuditChange</code>. Trạng thái PROPOSED – BA/PO CONFIRM.</div>`, note => { Store.update(t, r.Id, { [sc]: b.dataset.to }, note); UI.toast('Đã chuyển trạng thái (DEMO)', 'ok'); APP.refresh(); }, { input: 'Ghi chú', ok: 'Chuyển trạng thái' }); });
        tb.querySelectorAll('[data-del]').forEach(b => b.onclick = () => UI.confirm(LIVE() ? 'Xóa bản ghi này?' : 'Xóa mềm bản ghi này? (IsDeleted = 1)', () => { Store.remove(t, b.dataset.del); UI.toast(LIVE() ? 'Đã xóa' : 'Đã xóa mềm (DEMO)', 'ok'); APP.refresh(); }, { danger: true, ok: 'Xóa' }));
        if (ref.extra) tb.querySelectorAll('tr[data-row]').forEach(ref.extra);
      }
    });
    // DMTC-4.11–4.25: danh mục dùng chung (tên loại kho, loại xe…) về sau lúc vẽ → chỉ vẽ lại bảng (giữ tab / lọc / trang) cho cột + lọc loại có nhãn tiếng Việt.
    if (autoCat && Store.loadRefLists) Store.loadRefLists().then(() => { if (el.isConnected && tbl && tbl.render) tbl.render(); });
    // UI-1.2: màn tự nạp số liệu dải thẻ từ máy chủ (vd. Customer/GetSummary).
    if (opt.afterKpis) opt.afterKpis(el.querySelector('[data-kpis]'));
    el.querySelectorAll('[data-st]').forEach(c => c.onclick = () => { el.querySelectorAll('[data-st]').forEach(x => x.classList.toggle('active', x === c)); tbl.setFilter(sc, c.dataset.st); });
    el.querySelector('[data-act="add"]') && (el.querySelector('[data-act="add"]').onclick = () => UI.form(t, null, { title: f.name, defaults: opt.defaults, onSave: () => APP.refresh() }));
    el.querySelector('[data-act="export"]') && (el.querySelector('[data-act="export"]').onclick = () => { U.csv(rowsFn(), cols.map(c => ({ k: c.k, label: c.label, col: c.k, text: r => UI.text(t, c.k, r[c.k]) })), `${U.fileName(f.name)}_${LIVE() ? '' : 'DEMO_'}${Store.ctx.date}.csv`); UI.toast('Đã xuất CSV ' + rowsFn().length + ' dòng' + (LIVE() ? '' : ' (DỮ LIỆU DEMO)'), 'ok'); });
    // Chế độ API: Common/ExportList xuất Excel từ server (đủ dòng, đúng quyền Xuất) cho các bảng backend có đăng ký.
    if (Store.isLive && perm.exp !== false) APP.resources().then(set => {
      const b = el.querySelector('[data-act="export"]'), key = Store.controllerOf(t);
      if (!b || !b.isConnected || !set.has(key.toLowerCase()) || el.querySelector('[data-act="xlsx"]')) return;
      b.insertAdjacentHTML('afterend', `<button class="btn" data-act="xlsx">${I('export')} Xuất Excel</button>`);
      el.querySelector('[data-act="xlsx"]').onclick = () => Store.download('Common/ExportList', { Resource: key, Format: 'xlsx' }).then(r => { if (r.ok) UI.toast('Đã xuất ' + esc(r.fileName || 'Excel'), 'ok'); });
    });
    return tbl;
  };
  // Danh sách resource dùng chung của backend (Common/GetResources) – tải 1 lần.
  APP.resources = () => APP._res || (APP._res = Store.query('Common/GetResources').then(x => new Set((x.ok ? (Array.isArray(x.data) ? x.data : x.list) : []).map(r => String(r.resource || '').toLowerCase()))));
  // Gắn nút thao tác riêng theo dòng – giữ nguyên khi lọc/sắp xếp/phân trang
  APP.rowExtra = (el, fn) => { const r = APP._lastTbl; if (r) r.extra = fn; el.querySelectorAll('#gt tr[data-row]').forEach(fn); };
  // Kho nguyên liệu mặc định: WH-RM (dữ liệu mẫu) → kho nguyên liệu đầu tiên → kho đầu tiên.
  APP.rawWarehouseId = () => (Store.one('Warehouse', 'Code', 'WH-RM') || Store.rows('Warehouse').find(w => /RAW/i.test(w.WarehouseType || '')) || Store.rows('Warehouse')[0] || {}).Id || null;
  APP.openDetail = (t, id, f, opt) => UI.detail(t, id, Object.assign({ screen: f && f.id, onChange: () => APP.refresh() }, opt || {}));
  // ---------- Màn hình GAP ----------
  function gapScreen(el, f) {
    const g = (CAT.gaps.func || []).concat(CAT.gaps.col || []).find(x => (x[5] || '').includes(f.id)) || null;
    let extra = '';
    if (f.id === 'adm-reference') extra = `<div class="card panel"><div class="panel-head"><div><div class="panel-title">15 danh mục tham chiếu theo BRD</div><div class="panel-desc">Giá trị PROPOSED dùng cho mockup – lưu dạng text trong các cột liệt kê</div></div></div><div id="rt"></div></div>`;
    // MENU-4.2: chạy thật – Vị trí xe chỉ còn khung dữ liệu thật DeliveryEvent/GetVehiclePositions (modules/be3.js), bỏ bản đồ minh họa + thông báo GAP.
    if (f.id === 'log-gps' && Store.isLive) { el.innerHTML = APP.header(f, '', { noNote: true, sub: 'Tọa độ xe theo sự kiện giao hàng (đến điểm, giao không thành công, tài xế ghi vị trí) – không phải định vị liên tục.' }); return; }
    if (f.id === 'log-gps') extra = gpsMock();
    if (f.id === 'scm-adjustment') extra = `<div class="card panel"><div class="panel-title mb">Dữ liệu hiện có trong DB: sổ cái InventoryTransaction</div><div id="rt"></div></div>`;
    el.innerHTML = APP.header(f, '', { noNote: true }) + `<div class="notice gap">${I('alert')}<div><b>DATABASE GAP${g ? ' · ' + g[0] : ''} – chưa có bảng/cột hỗ trợ trong SQL nguồn</b>${esc(f.note)}${g ? `<div class="mt small"><b>Đề xuất xử lý:</b> ${esc(g[6])} · Ưu tiên: ${esc(g[7])} · Cần xác nhận: ${esc(g[8])}</div>` : ''}<div class="small mt">Mockup KHÔNG giả lập bảng mới. Màn hình chỉ minh họa nhu cầu và dữ liệu sẵn có để BA/PO quyết định.</div></div></div>${extra}`;
    if (f.id === 'adm-reference') UI.table(el.querySelector('#rt'), { cols: [{ k: 0, label: 'Mã' }, { k: 1, label: 'Danh mục' }, { k: 2, label: 'Bảng SQL' }, { k: 3, label: 'Cột đang lưu' }, { k: 4, label: 'Giá trị đề xuất' }, { k: 6, label: 'Trạng thái', render: r => UI.badge(r[6] === 'Có bảng' ? 'Active' : r[6] === 'Open' ? 'Open' : 'OK') }], rows: CAT.gaps.ref.map((r, i) => Object.assign({ Id: 'ref' + i }, r)), pageSize: 15 });
    if (f.id === 'scm-adjustment') UI.table(el.querySelector('#rt'), { table: 'InventoryTransaction', cols: APP.pickCols('InventoryTransaction', 8), rows: () => Store.rows('InventoryTransaction').filter(r => f.id === 'scm-transfer' ? /TRANSFER/.test(r.TransactionType) : ['ADJUSTMENT', 'WASTE'].includes(r.TransactionType)), pageSize: 8 });
  }
  APP.gapScreen = gapScreen;
  function gpsMock() {
    const ev = Store.rows('DeliveryEvent').filter(e => e.EventAt && e.EventAt.startsWith(Store.ctx.date) && e.Latitude);
    const xs = ev.map(e => +e.Longitude), ys = ev.map(e => +e.Latitude);
    const mnx = Math.min(...xs, 105.74), mxx = Math.max(...xs, 105.97), mny = Math.min(...ys, 20.99), mxy = Math.max(...ys, 21.22);
    const X = v => 30 + (v - mnx) / (mxx - mnx) * 580, Y = v => 270 - (v - mny) / (mxy - mny) * 240;
    return `<div class="card panel"><div class="panel-head"><div><div class="panel-title">Tọa độ sẵn có: DeliveryEvent.Latitude / Longitude (theo sự kiện, hôm nay)</div><div class="panel-desc">Không phải tracking liên tục – minh họa để BA/PO xác nhận phạm vi GPS</div></div></div><svg class="chart" viewBox="0 0 640 300" style="background:#F7FAF3;border-radius:12px"><rect x="20" y="20" width="600" height="260" fill="none" stroke="#E2E7DC" stroke-dasharray="4 4"/><circle cx="${X(105.8464)}" cy="${Y(21.1388)}" r="9" fill="#91AF42"/><text x="${X(105.8464) + 12}" y="${Y(21.1388) + 4}" style="fill:#4E5C51;font-weight:700">Bếp trung tâm</text>${ev.map(e => `<circle cx="${X(+e.Longitude)}" cy="${Y(+e.Latitude)}" r="5" fill="${e.EventType === 'DELIVERED' ? '#4C83B6' : '#F07825'}"><title>${esc(e.EventType)} · ${esc(e.Description || '')} · ${U.dt(e.EventAt)}</title></circle>`).join('')}</svg><div class="chart-legend mt"><span><i class="legend-dot" style="background:#F07825"></i>ARRIVED</span><span><i class="legend-dot" style="background:#4C83B6"></i>DELIVERED</span><span>${ev.length} sự kiện có tọa độ</span></div></div>`;
  }
  // ---------- Nguồn dữ liệu của màn hình (API thật / DEMO) ----------
  const API_MODE = () => Store.hasHost && Store.mode === 'api';
  APP.srcText = t => {
    if (!t) return 'DỮ LIỆU DEMO';
    const s = Store.srcOf(t);
    return s === 'api' ? 'API ' + Store.controllerOf(t) : s === 'error' ? 'LỖI API ' + Store.controllerOf(t) : s === 'pending' || s === 'idle' ? 'Đang tải API…' : 'DỮ LIỆU DEMO';
  };
  let screenTables = [];
  function setRibbon() {
    const rb = document.getElementById('dataRibbon'); if (!rb) return;
    const tabs = screenTables.filter(t => Store.schema.tables[t]);
    const api = tabs.filter(t => Store.srcOf(t) === 'api'), demo = tabs.filter(t => Store.srcOf(t) === 'demo'), err = tabs.filter(t => Store.srcOf(t) === 'error');
    let text, cls;
    if (!API_MODE()) { text = 'DỮ LIỆU DEMO'; cls = ''; }
    else if (err.length) { text = 'LỖI TẢI ' + err.length + ' BẢNG'; cls = 'err'; }
    else if (api.length && !demo.length) { text = 'DỮ LIỆU THẬT · API'; cls = 'live'; }
    else if (api.length && demo.length) { text = 'API + DEMO'; cls = 'mixed'; }
    else if (!tabs.length) { text = 'MÀN HÌNH TĨNH (HTML)'; cls = 'static'; }
    else { text = 'DỮ LIỆU DEMO'; cls = ''; }
    rb.textContent = text; rb.className = 'demo-ribbon ' + cls;
    rb.title = (api.length ? 'Đọc từ API: ' + api.map(Store.controllerOf).join(', ') + '\n' : '') + (demo.length ? 'Dữ liệu DEMO (chưa có API): ' + demo.join(', ') + '\n' : '') + (err.length ? 'Lỗi API: ' + err.map(t => t + ' – ' + Store.errorOf(t)).join('; ') : '');
  }
  const overlayOpen = () => !!document.querySelector('#content ~ * .overlay, .overlay, .drawer-wrap');
  function setLoading(on) { document.getElementById('main-wrapper').classList.toggle('dc-loading', !!on); }
  // ---------- Router ----------
  let routeSeq = 0, cycleActive = false, navErrKey = '';
  // Tải nhanh: nhớ các bảng mỗi màn đã đọc (localStorage, chỉ tên bảng) → lần sau mở màn đó gọi API TẤT CẢ một lượt
  // trước khi vẽ, thay vì vẽ → thấy thiếu bảng → tải → vẽ lại → thấy thêm bảng khóa ngoại… (tối đa 6 vòng nối đuôi).
  // FIX-E2E-1.5: nhớ theo từng tài khoản (máy dùng chung – người sau không tải trước bảng của người trước → 403); bỏ bảng đã lỗi / không có quyền.
  const TABLES_KEY = 'dc-screen-tables2:' /* GOLIVE-1.2: đổi khóa – bỏ bảng đã nhớ nhầm (tải không có quyền → 403) */ + (((window.DC_HOST || {}).user || {}).userId || ((window.DC_HOST || {}).user || {}).userName || '');
  let screenMemo = {};
  try { screenMemo = JSON.parse(localStorage.getItem(TABLES_KEY) || '{}') || {}; } catch (e) { screenMemo = {}; }
  let memoTimer = null;
  function rememberTables(id, tables) {
    if (!Store.isLive || !tables.length) return;
    const old = screenMemo[id] || [];
    const merged = [...new Set([...old, ...tables])].filter(t => !Store.isBroken(t));
    if (merged.length === old.length && merged.every(t => old.includes(t))) return;
    screenMemo[id] = merged;
    clearTimeout(memoTimer);
    memoTimer = setTimeout(() => { try { localStorage.setItem(TABLES_KEY, JSON.stringify(screenMemo)); } catch (e) { /* đầy bộ nhớ: bỏ qua */ } }, 500);
  }
  function prefetchTables(id) {
    if (!Store.isLive) return;
    (screenMemo[id] || []).forEach(t => { if (Store.schema.tables[t]) Store.ensure(t); });
  }
  function route() {
    const seq = ++routeSeq;
    const base = APP.base(), raw = location.hash;
    const h = (raw.startsWith(base) ? raw.slice(base.length) : raw.replace(/^#\/?/, '')) || APP.home();
    const [id, qs] = h.split('?'); const params = Object.fromEntries(new URLSearchParams(qs || ''));
    renderScreen(id, params);
    settle(seq, 0, id, params);
  }
  // Màn hình đọc bảng chưa tải → chờ API rồi vẽ lại (lặp tối đa vài vòng khi khóa ngoại kéo thêm bảng).
  function settle(seq, round, id, params) {
    if (!Store.pendingCount()) { cycleActive = false; setLoading(false); setRibbon(); return; }
    cycleActive = true; setLoading(true);
    Store.idle().then(() => {
      if (seq !== routeSeq) return;
      if (overlayOpen() || round >= 6) { cycleActive = false; setLoading(false); setRibbon(); updateCounts(); return; }
      const y = window.scrollY; renderScreen(id, Object.assign({}, params)); window.scrollTo(0, y);
      settle(seq, round + 1, id, params);
    });
  }
  function renderScreen(id, params) {
    // LOT-TAG-1 (D-152 e): QR trên tem lô = <web>/l/<mã lô> (index.html chuyển thành #/quan-tri/l/<mã>) → tra lô → trang chi tiết lô.
    if (/^l\/./.test(id)) {
      const code = (() => { try { return decodeURIComponent(id.slice(2)); } catch (e) { return id.slice(2); } })();
      const box = document.getElementById('content');
      if (box) box.innerHTML = `<div class="card panel"><div class="muted">Đang tìm lô <b>${UTIL.esc(code)}</b>…</div></div>`;
      if (!Store.isLive) { if (box) box.innerHTML = '<div class="notice warn">Tra lô theo mã cần dữ liệu API.</div>'; return; }
      Store.query('MaterialLot/GetByCode', { code }).then(x => {
        if (x.ok && x.data && x.data.id) { location.replace(APP.href('scm-lot-detail?id=' + encodeURIComponent(x.data.id))); return; }
        const b = document.getElementById('content');
        if (b) b.innerHTML = `<div class="notice warn">${UTIL.icon('alert')}<div><b>Không mở được lô ${UTIL.esc(code)}</b>${UTIL.esc(x.message || 'Không tìm thấy lô hoặc chưa có quyền xem lô')}</div></div>`;
      });
      return;
    }
    // MENU-4.2: link cũ tới màn đã ẩn (tìm kiếm, thông báo, đánh dấu trang) → màn cha; có ?id= của dòng con thì mở bản ghi cha.
    if (Store.isLive && (id === 'scm-ingredient-cat' || id === 'menu-dish-cat') && params.id && APP.setGroup) APP.setGroup(PARENT_OF[id][0], params.id);
    if (Store.isLive && id === 'crm-location' && params.id) { location.replace(APP.href('crm-location-detail?id=' + encodeURIComponent(params.id))); return; }
    // UI-6.24 (D-105): menu Sản xuất 7 → 4 – link cũ Lệnh sản xuất (?id= → trang chi tiết lệnh, không id → Kế hoạch sản xuất), Sản lượng → Mẻ nấu tab Sản lượng, Trạm bếp → Dây chuyền tab Trạm bếp.
    if (Store.isLive && id === 'prod-order') { location.replace(APP.href(params.id ? 'prod-order-detail?id=' + encodeURIComponent(params.id) : 'prod-plan')); return; }
    if (Store.isLive && id === 'prod-output') { location.replace(APP.href('prod-batch?tab=output')); return; }
    // DBX-1.2 (D-175 a): bỏ màn Độ chính xác dự báo – link cũ (đánh dấu trang, thông báo) → Đăng ký suất tuần.
    if (id === 'crm-forecast') { location.replace(APP.href('crm-order-week')); return; }
    // HOME-1.4 (D-200 a): Việc của tôi → Trang chủ (chuông, bot, tin, tài liệu, dấu trang cũ); ?tab= giữ (todo / wait / news / done → danh sách đủ).
    if (id === 'hr-my' && FN.home) { location.replace(APP.href('home' + (params.tab ? '?tab=' + encodeURIComponent(params.tab) : ''))); return; }
    // PM-1 (D-180): Kế hoạch mua / Đề nghị mua / 4 mục duyệt mua cũ → màn Mua hàng / Phê duyệt › Phiếu mua (modules/purchase-slip.js).
    if (Store.isLive && APP.purchaseRedirect) { const to = APP.purchaseRedirect(id); if (to) { location.replace(APP.href(to)); return; } }
    // KHT-GO-2 (D-228 v): Thực đơn tuần / Đăng ký suất tuần → Kế hoạch tuần đúng tuần, đúng bước (?id= mở một thực đơn cụ thể – giữ màn cũ).
    if (WP_OLD.has(id) && APP.weekPlanOn() && !params.id) { location.replace(APP.href(APP.weekPlanLink(id, params))); return; }
    // UI-6.27 (D-108): Giá thành chuẩn / thực tế → Giá vốn & lãi gộp tab Theo món.
    if (Store.isLive && (id === 'cost-standard' || id === 'cost-actual')) { location.replace(APP.href('cost-meal?tab=dish')); return; }
    // UI-6.28 (D-109): Chỉ số theo tháng → Chỉ số kinh doanh chế độ tháng.
    if (Store.isLive && id === 'kpi-monthly') { location.replace(APP.href('kpi-daily?view=month')); return; }
    // UI-6.29 (D-110): Kho 12 → 5 mục – link cũ mở đúng màn / tab (?id= của lô → Tồn kho tab Theo lô + truy xuất).
    const KHO_OLD = { 'scm-zone': 'scm-warehouse?tab=zone', 'scm-location': 'scm-warehouse?tab=location', 'scm-lot': 'scm-inv-balance?tab=lot', 'scm-inv-txn': 'scm-inv-balance?tab=txn', 'scm-inv-policy': 'scm-inv-balance?tab=policy', 'scm-reservation': 'scm-issue?tab=res', 'scm-consumption-var': 'cost-meal?tab=dish',
      'qc-cleaning-result': 'qc-cleaning?tab=book', 'log-return-inspection': 'qc-cleaning', // UI-6.32 (D-113)
      'qc-checklist': 'qc-checklist-result?tab=sets', // UI-6.33 (D-114)
      'log-packing-result': 'log-packing-order', 'log-delivery-order': 'log-route', 'log-loading': 'log-route', // UI-6.34 (D-115)
      'log-gps': 'log-execution?tab=map', 'log-pod': 'log-execution?tab=pod', 'log-container-return': 'log-execution?tab=khay', 'log-packaging-ledger': 'log-execution?tab=khay', // UI-6.35 (D-116); GH-2 (D-198 b): Khay hộp → Sổ giao hàng › Khay hộp
      'hr-swap': 'hr-leave?type=SWAP', // UI-6.39 (D-120)
      'adm-company': 'adm-orgunit?company=1', // UI-6.41 (D-122)
      'adm-permission': 'adm-usergroup', // UI-6.43 (D-124)
      'prod-batch': 'prod-kitchen-today?tab=time', 'prod-waste': 'prod-book?tab=waste' }; // SX-1.4 (D-191): Mẻ nấu → Bếp hôm nay (Theo giờ), Hao hụt → Sổ sản xuất
    if (Store.isLive && id === 'prod-batch' && (params.id || params.date)) { location.replace(APP.href(params.id ? 'prod-batch-detail?id=' + encodeURIComponent(params.id) : 'prod-kitchen-today?tab=time&date=' + encodeURIComponent(params.date))); return; } // SX-1.4
    { const qo = APP.qcOldRoute && APP.qcOldRoute(id, params); if (qo) { location.replace(APP.href(qo)); return; } } // QA-1.4 / 1.5 (D-190): 3 màn ghi ATTP + Kiểm tra hàng nhập → Ghi ATTP hôm nay / Sổ ATTP
    // MENU-6 (D-201 j): mã đã thành tab → màn chủ đúng tab (giữ tham số khác, vd ?user= của Nhật ký truy cập); Trung tâm Agent › Giao việc không có quyền ai-agents → Trang chủ ④.
    if (Store.isLive && MENU6_OLD[id]) { const rest = Object.entries(params).filter(([k]) => k !== 'tab').map(([k, v]) => '&' + encodeURIComponent(k) + '=' + encodeURIComponent(v)).join(''); location.replace(APP.href(MENU6_OLD[id] + rest)); return; }
    if (Store.isLive && id === 'ai-agents' && params.tab === 'tasks' && window.DC_HOST && DC_HOST.perm && !(DC_HOST.user || {}).isAdmin && DC_HOST.perm('ai-agents').access !== true) { location.replace(APP.href('home?tab=assigned')); return; }
    // AI-28.12: liên kết cũ tab Chat → màn Trợ lý TRƯỚC khi kiểm quyền ai-agents (người dùng thường không có quyền Vận hành trợ lý; màn Trợ lý tự kiểm quyền ai-bot-tro-ly).
    if (id === 'ai-agents' && params.tab === 'chat') { const q = ['conv', 'q', 'quick'].filter(k => params[k]).map(k => k + '=' + encodeURIComponent(params[k])).join('&'); location.replace(APP.href('ai-bot-tro-ly') + (q ? '?' + q : '')); return; }
    if (Store.isLive && KHO_OLD[id]) { location.replace(APP.href(KHO_OLD[id] + (params.id && id === 'scm-lot' ? '&id=' + encodeURIComponent(params.id) : params.id && id === 'hr-swap' ? '&swap=' + encodeURIComponent(params.id) : params.g && id === 'adm-permission' ? '?id=' + encodeURIComponent(params.g) : ''))); return; } // ADM-GRP-1: #/adm-permission?g= → trang nhóm
    if (Store.isLive && id === 'prod-workstation') { location.replace(APP.href('prod-line?tab=ws' + (params.id ? '&id=' + encodeURIComponent(params.id) : ''))); return; }
    const up = Store.isLive && PARENT_OF[id];
    if (up) {
      const row = params.id && up[1] && Store.get(up[1], params.id), pid = row ? row[up[2]] : (up[1] ? null : params.id);
      location.replace(APP.href(up[0]) + (pid ? '?id=' + encodeURIComponent(pid) : '')); return;
    }
    const f = FN[id] || FN[APP.home()]; /* FIX-1.5: #/quan-tri/trang-chu và mã lạ → trang chủ theo quyền */
    // UI-6: rời danh sách đang chờ khôi phục (quay lại từ trang chi tiết) sang màn khác → thôi khôi phục.
    if (APP._restoreList && APP._restoreList !== f.id) { APP._restoreList = null; APP._restoreScroll = null; APP._restoreHl = null; }
    APP.current = f.id; APP.params = params;
    markNav(f.detailOf || (APP.MENU6.catalog.has(f.id) ? 'sys-catalog' : f.id));   // UI-6: trang chi tiết tô mục menu của màn gốc; MENU-6: màn danh mục tô "Danh mục"
    const el = document.getElementById('content');
    // NET-2 (D-219 h): gắn mã màn + nhóm bố cục lên vùng nội dung – net.css áp khuôn nhóm dưới html.net #content[data-net=…]; không lớp net thì không có tác dụng.
    el.dataset.screen = f.id; el.dataset.net = APP.NET_KIND[f.id] || '';
    document.title = f.name + ' | DELI-CARE';
    let p = Store.perm(f.id);
    Store.touched.clear();
    // MENU-6 (D-201 k – G2-QY-3): #/wf-inbox mở bằng link chỉ khi thanh bên có mục Phê duyệt / Yêu cầu đã gửi (trừ link loại duyệt ?type= của người duyệt "Lệnh của agent").
    // Chưa biết có yêu cầu đã gửi (lần đầu vào trang) → hỏi máy chủ rồi mở lại.
    if (Store.isLive && f.id === 'wf-inbox' && !(window.DC_HOST && DC_HOST.user && DC_HOST.user.isAdmin)) {
      if (p.access === false && window.DC_APR_SENT === undefined) {
        el.innerHTML = APP.header(f, '', { noNote: true }) + '<div class="card panel muted small">Đang tải…</div>';
        Store.query('ApprovalRequest/GetMySent').then(x => { window.DC_APR_SENT = !!(x.ok && (x.list || []).length); if (APP.current === 'wf-inbox') { if (window.DC_APR_SENT && APP._buildNav) APP._buildNav(); route(); } });
        return;
      }
      if (p.access !== false && !APP.aprMenu() && !params.type) p = { access: false };
    }
    if (p.access === false) {
      el.innerHTML = APP.header(f, '', { noNote: true }) + (API_MODE()
        ? `<div class="card panel empty">${I('key')}<h2 class="mt">Tài khoản chưa được cấp quyền truy cập màn hình này</h2><p class="muted">Nhóm quyền của anh/chị chưa được cấp mục «${esc(f.fn || f.name || f.id)}». Liên hệ quản trị hệ thống để được cấp quyền.</p></div>`
        : `<div class="card panel empty">${I('key')}<h2 class="mt">Vai trò "${esc(Store.user.group)}" không có quyền truy cập màn hình này</h2><p class="muted">Theo ma trận quyền của nhóm (mục «${esc(f.fn || f.name || f.id)}»).</p><button class="btn primary" data-role>Đổi vai trò</button></div>`);
      screenTables = []; return finish(el);
    }
    prefetchTables(f.id); Store.touched.clear();   // touched chỉ ghi bảng màn hình thật sự đọc
    try {
      if (SCREENS[f.id]) SCREENS[f.id](el, f, params);
      else if (!f.table) gapScreen(el, f);
      else APP.genericList(el, f);
    } catch (err) {
      const used = [...Store.touched];
      if (Store.pendingCount()) { el.innerHTML = APP.header(f, '', { noNote: true }) + `<div class="card panel empty">${I('database')}<h2 class="mt">Đang tải dữ liệu…</h2></div>`; }
      else {
        const empty = used.filter(t => Store.schema.tables[t] && !Store.rows(t).length);
        if (empty.length) el.innerHTML = APP.header(f, '', { noNote: true }) + UI.emptyData(empty);
        else { console.error(err); el.innerHTML = `<div class="notice gap">${I('alert')}<div><b>Lỗi hiển thị màn hình</b>${esc(err.message)}</div></div>`; }
      }
    }
    screenTables = [...Store.touched];
    rememberTables(f.id, screenTables);
    // Chỉ báo lỗi khi chính bảng của màn hình đang xem bị lỗi thật. Bảng phụ lỗi / backend chưa có API (404) → bỏ qua (menu của bảng đó đã ẩn), ghi console.
    const failed = screenTables.filter(t => Store.srcOf(t) === 'error');
    const errs = failed.filter(t => t === f.table && !Store.isMissing(t));
    if (failed.length) { const key = failed.join(','); if (key !== navErrKey) { navErrKey = key; buildNav(); } }
    if (f.table && Store.isMissing(f.table)) el.innerHTML = APP.header(f, '', { noNote: true }) + `<div class="card panel empty">${I('database')}<h2 class="mt">Chức năng này chưa có trên máy chủ đang kết nối</h2><p class="muted">Máy chủ chưa có API cho màn hình này nên mục menu đã được ẩn.</p></div>`;
    if (errs.length) el.insertAdjacentHTML('afterbegin', `<div class="notice gap">${I('alert')}<div><b>Không tải được dữ liệu từ API</b>${errs.map(t => `<code>${esc(Store.controllerOf(t))}</code>: ${esc(Store.errorOf(t))}`).join('<br>')}</div></div>`);
    finish(el);
  }
  // Chế độ dữ liệu thật: dọn phần chữ kỹ thuật của mockup còn nằm trong các màn riêng (CLAUDE.md 4.4) –
  // khung ghi chú GAP / PARTIAL / PROPOSED, tên Bảng.Cột trong ngoặc, hậu tố "PROPOSED – BA/PO CONFIRM".
  const TECH_NOTICE = /^\s*(GAP-[A-Z]|DATABASE GAP|PARTIAL\s*[–-])|BA\/PO CONFIRM|SQL DEFAULT|SQL (chưa|không) có|Mockup/;
  const TECH_PAREN = /\s*\((?:dbo\.)?[A-Z][A-Za-z0-9_]*\.[A-Z][A-Za-z0-9_]*(?:\s*[=<>!]+\s*[^()]*)?\)/g;
  const TECH_WORD = /PROPOSED|BA\/PO CONFIRM|BRD\s*:/;
  function cleanDemoText(root) {
    if (!API_MODE() || !root) return;
    root.querySelectorAll('.notice').forEach(n => { if (TECH_NOTICE.test(n.textContent || '') && !/Không tải được|Lỗi/.test(n.textContent || '')) n.remove(); });
    // Chú thích dưới thẻ số liệu / mô tả khối mà nội dung là tên cột kiểu "QcStatus = PASS", "Σ PlannedQuantity" → bỏ chú thích đó.
    root.querySelectorAll('.kpi-foot, .panel-desc').forEach(n => { if (!n.children.length && /\b[A-Z][a-z]+[A-Z][A-Za-z]+\b/.test(n.textContent || '')) n.textContent = ''; });
    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
    const edits = [];
    while (walker.nextNode()) {
      const node = walker.currentNode, p = node.parentElement;
      if (!p || p.closest('script,style,textarea,input,select,svg,code,.mono')) continue;
      const v = node.nodeValue; if (!v || v.length < 6) continue;
      // Bỏ cả câu có nhãn kỹ thuật (tách câu theo dấu chấm + khoảng trắng để không cắt nhầm "Order.Status").
      const nv = (TECH_WORD.test(v) ? v.split(/(?<=[.!?])\s+/).filter(s => !TECH_WORD.test(s)).join(' ') : v).replace(TECH_PAREN, '');
      if (nv !== v) edits.push([node, nv]);
    }
    edits.forEach(([node, nv]) => { const p = node.parentElement; node.nodeValue = nv; if (p && !p.textContent.trim() && !p.children.length && p !== root) p.remove(); });
  }
  APP.cleanDemoText = cleanDemoText;
  function finish(el) {
    cleanDemoText(el);
    if (UI.netWatch) { UI.netWatch(el); setTimeout(UI.netFitAll, 0); } // NET-2: tiêu đề cột đứng yên cho bảng vừa khung ở màn có nhóm bố cục
    if (APP.afterRender) { try { APP.afterRender(el, APP.current); } catch (e) { console.error(e); } }   // FE-E.2: nút In QR theo màn (modules/ghep.js)
    el.insertAdjacentHTML('beforeend', API_MODE()
      ? '<div class="footer-note">DELI-CARE · ENTERPRISE MANAGEMENT</div>'
      : '<div class="footer-note">DELI-CARE · ENTERPRISE MOCKUP · DỮ LIỆU DEMO – KHÔNG PHẢI DỮ LIỆU THẬT · Cấu trúc theo 20261113_structure_db_appdelicare.sql</div>');
    el.querySelectorAll('[data-trace]').forEach(b => b.onclick = () => UI.trace(b.dataset.trace, APP.current));
    el.querySelectorAll('[data-go]').forEach(b => b.onclick = () => APP.go(b.dataset.go));
    if (APP.params.id && !KEEP_ID.has(APP.current)) { history.replaceState(history.state, '', location.pathname + location.search + APP.href(APP.current)); APP.params = {}; }
    closeMobile();
    updateCounts();
    setRibbon();
    // UI-6: quay lại từ trang chi tiết → giữ vị trí cuộn của danh sách (bộ lọc / trang: UI.table – core/ui.js).
    if (APP._restoreList === APP.current && APP._restoreScroll != null) window.scrollTo(0, APP._restoreScroll);
    else if (!cycleActive) window.scrollTo(0, 0);
  }
  APP.refresh = () => { const y = window.scrollY; route(); window.scrollTo(0, y); };
  // Dữ liệu API về sau khi màn hình đã vẽ xong (ghi xong tải lại, mở chi tiết…) → vẽ lại nếu không có hộp thoại đang mở.
  let lateTimer = null;
  Store.onLoaded(() => {
    if (cycleActive) return;
    clearTimeout(lateTimer);
    lateTimer = setTimeout(() => { if (!cycleActive && !Store.pendingCount() && !overlayOpen()) APP.refresh(); else updateCounts(); }, 120);
  });
  // ---------- Header controls ----------
  function closeMobile() { if (document.body.getAttribute('data-sidebar-style') === 'overlay') { const el = wrapEl(); if (el) { el.classList.remove('menu-toggle'); const hb = el.querySelector('.nav-header .hamburger'); if (hb) hb.classList.remove('is-active'); } } }
  function setUserUi() {
    if (Store.hasHost) {
      const u = window.DC_HOST.user || {};
      const name = u.fullName || u.userName || 'Người dùng';
      document.getElementById('userName').textContent = name;
      document.getElementById('userRole').textContent = (u.userGroupName || (u.isAdmin ? 'Quản trị hệ thống' : '')) + (u.userName ? ' · ' + u.userName : '');
      document.querySelectorAll('.user-copy b').forEach(b => b.textContent = name);
      document.querySelectorAll('.user-copy small').forEach(b => b.textContent = 'Tài khoản');
      document.querySelectorAll('.js-avatar').forEach(a => a.textContent = U.initials(name));
      return;
    }
    const g = Store.user.group; document.getElementById('userName').textContent = g; document.getElementById('userRole').textContent = Store.user.label || 'admin';
    document.querySelectorAll('.js-avatar').forEach(a => a.textContent = U.initials(g));
  }
  // Menu tài khoản thật (khi chạy trong Angular): thông tin, đổi mật khẩu, đăng xuất. Chế độ DEMO vẫn cho đổi vai trò.
  function accountMenu() {
    const H = window.DC_HOST, u = H.user || {};
    UI.modal({
      title: 'Tài khoản', sub: (u.userName || '') + (u.userGroupName ? ' · ' + u.userGroupName : ''), size: 'sm',
      body: `<div class="kv"><div><label>Họ tên</label><span>${esc(u.fullName || '–')}</span></div><div><label>Tên đăng nhập</label><span>${esc(u.userName || '–')}</span></div><div><label>Nhóm người dùng</label><span>${esc(u.userGroupName || (u.isAdmin ? 'Quản trị hệ thống' : '–'))}</span></div><div><label>Quản trị</label><span>${u.isAdmin ? UI.badge('Active') : 'Không'}</span></div></div>
        <div class="grid mt">${Store.mode === 'demo' ? `<button class="btn" id="accRole">${I('users')} Đổi vai trò xem (DEMO)</button>` : ''}<button class="btn" id="accPwd">${I('key')} Đổi mật khẩu</button><button class="btn danger" id="accOut">${I('reset')} Đăng xuất</button></div>`,
      onMount: (m, close) => {
        const r = m.querySelector('#accRole'); if (r) r.onclick = () => { close(); chooseRole(); };
        m.querySelector('#accPwd').onclick = () => { close(); changePassword(); };
        m.querySelector('#accOut').onclick = () => { close(); H.logout(); };
      }
    });
  }
  // forced (T45R.8 / D-39): đăng nhập bằng mật khẩu tạm → bắt buộc đổi trước khi dùng (máy chủ cũng chặn mọi API khác).
  function changePassword(forced) {
    const H = window.DC_HOST;
    UI.modal({
      title: 'Đổi mật khẩu', sub: forced ? 'Bạn đang dùng mật khẩu tạm – đặt mật khẩu mới để tiếp tục' : 'API User/ChangePassword', size: 'sm', locked: !!forced,
      body: `<div class="form-grid" style="grid-template-columns:1fr"><div class="field"><label for="pwOld">Mật khẩu hiện tại</label><input class="input" type="password" id="pwOld" autocomplete="current-password"></div><div class="field"><label for="pwNew">Mật khẩu mới (từ 9 ký tự)</label><input class="input" type="password" id="pwNew" autocomplete="new-password"></div><div class="field"><label for="pwNew2">Nhập lại mật khẩu mới</label><input class="input" type="password" id="pwNew2" autocomplete="new-password"></div></div>`,
      foot: forced ? `<button class="btn" id="pwOut">Đăng xuất</button><button class="btn primary" id="pwSave">Lưu</button>` : `<button class="btn" data-close>Hủy</button><button class="btn primary" id="pwSave">Lưu</button>`,
      onMount: (m, close) => { const out = m.querySelector('#pwOut'); if (out) out.onclick = () => H.logout(); m.querySelector('#pwSave').onclick = async () => {
        const o = m.querySelector('#pwOld').value, n = m.querySelector('#pwNew').value, n2 = m.querySelector('#pwNew2').value;
        const errs = [];
        if (!o || !n) errs.push('Nhập đủ mật khẩu hiện tại và mật khẩu mới');
        if (o && o === n) errs.push('Mật khẩu mới không được trùng mật khẩu hiện tại');
        if (n !== n2) errs.push('Mật khẩu nhập lại chưa khớp');
        if (n && n.length < 9) errs.push('Mật khẩu mới phải từ 9 ký tự');
        if (errs.length) return UI.toast(errs.join('<br>'), 'err');
        // Backend tìm tài khoản theo Id trong form (ChangePasswordRequest : BaseRequest) – thiếu Id → "Tài khoản của bạn không tồn tại".
        const me = H.user || {};
        const fd = new FormData(); fd.append('Id', me.userId || me.id || ''); fd.append('passWordOld', o); fd.append('passWordNew', n);
        try {
          const res = await H.send('PUT', 'User/ChangePassword', fd);
          if (res && res.responseCode !== undefined && res.responseCode !== 200) return UI.toast(esc(res.responseMessage || 'Không đổi được mật khẩu'), 'err');
          close(); UI.toast('Đã đổi mật khẩu', 'ok');
          if (forced) { if (H.user) H.user.mustChangePassword = false; setTimeout(() => window.location.reload(), 600); }
        } catch (e) { UI.toast(esc(H.errorText(e)), 'err'); }
      }; }
    });
  }
  function chooseRole() {
    const groups = Store.rows('UserGroup');
    UI.modal({
      title: 'Xem mockup theo vai trò', sub: 'Menu & quyền thao tác lấy từ UserRole × ObjectMenu (DEMO)', size: 'sm',
      body: `<div class="grid">${groups.map(g => { const n = Store.by('UserRole', 'UserGroupId', g.Id).length; return `<button class="btn ${g.Name === Store.user.group ? 'primary' : ''}" data-g="${esc(g.Name)}" style="justify-content:space-between">${esc(g.Name)}<span class="small">${n} chức năng</span></button>`; }).join('')}</div>`,
      onMount: (m, close) => m.querySelectorAll('[data-g]').forEach(b => b.onclick = () => {
        Store.user.group = b.dataset.g; const g = Store.one('UserGroup', 'Name', b.dataset.g); const uc = Store.one('UserClaim', 'UserGroupId', g.Id); const u = uc && Store.get('User', uc.UserId);
        Store.user.id = u ? u.Id : null; Store.user.label = u ? u.UserName : 'demo'; close(); setUserUi(); buildNav(); route(); UI.toast('Đang xem với vai trò: ' + esc(b.dataset.g), 'ok');
      })
    });
  }
  function chooseBranch() {
    const br = Store.rows('OrganizationUnit').filter(o => o.UnitType === 'BRANCH');
    UI.modal({ title: 'Chọn đơn vị làm việc', sub: LIVE() ? 'Số liệu trên các màn hình sẽ lọc theo đơn vị đã chọn' : 'dbo.OrganizationUnit (UnitType = BRANCH) · PO xác nhận là nguồn Chi nhánh', size: 'sm', body: `<div class="grid"><button class="btn ${!Store.ctx.branch ? 'primary' : ''}" data-b="">Tất cả đơn vị</button>${br.map(b => `<button class="btn ${Store.ctx.branch === b.Id ? 'primary' : ''}" data-b="${b.Id}">${esc(b.Name)} <span class="small muted">${b.Code}</span></button>`).join('')}</div>`,
      onMount: (m, close) => m.querySelectorAll('[data-b]').forEach(x => x.onclick = () => { Store.ctx.branch = x.dataset.b || null; const nm = x.dataset.b ? Store.get('OrganizationUnit', x.dataset.b).Name : 'Tất cả đơn vị'; document.getElementById('topBranch').textContent = nm; close(); route(); UI.toast('Đã chuyển ngữ cảnh: ' + esc(nm), 'ok'); }) });
  }
  function notifications() {
    const a = APP.alerts();
    const nb = Store.isLive && APP.inbox;   // NOTIFY-WEB-1 (D-208 f): tab Thông báo = tin gửi riêng cho tôi (thay tin bot); tab Cảnh báo = việc chung theo quyền
    UI.drawer({ title: nb ? 'Thông báo' : 'Cảnh báo & công việc', sub: a.length + (live.alerts ? ' loại cảnh báo · cập nhật mỗi 30 giây' : ' mục · tính từ dữ liệu DEMO'), width: 480, tabs: [...(nb ? [{ label: 'Thông báo' + (APP.inbox.unread ? ' (' + APP.inbox.unread + ')' : ''), html: '<div data-nb-pane>' + APP.inbox.html() + '</div>' }] : []), { label: nb ? 'Cảnh báo (' + a.length + ')' : 'Tất cả', html: `<div class="alert-list">${a.map((x, i) => `<div class="alert"><div class="alert-ico ${x.c}">${I(x.i)}</div><div class="alert-copy"><b>${esc(x.t)}</b><small>${esc(x.s)}</small></div><button class="btn sm" data-go2="${x.go}">Xử lý →</button></div>`).join('') || '<div class="empty">Không có cảnh báo</div>'}</div>` }],
      onMount: (d, close) => { d.querySelectorAll('[data-go2]').forEach(b => b.onclick = () => { close(); APP.go(b.dataset.go2); }); if (nb) APP.inbox.mount(d.querySelector('[data-nb-pane]'), close); } });
  }
  function help() {
    const live = API_MODE();
    UI.modal({ title: 'Hướng dẫn sử dụng', size: 'lg', body: (Store.hasHost ? `<div class="notice ${live ? 'info' : 'warn'}">${I('database')}<div><b>Nguồn dữ liệu: ${live ? 'API thật (backend .NET)' : 'DỮ LIỆU DEMO trong trình duyệt'}</b>${live ? 'Bảng có API được đọc / ghi qua <code>api/&lt;Controller&gt;/GetAllData · Insert · Update · Delete</code>. Bảng chưa có API hiển thị dữ liệu DEMO. Nhãn góc trên cho biết nguồn dữ liệu của màn hình đang xem.' : 'Thao tác chỉ lưu trong bộ nhớ trình duyệt, mất khi tải lại trang. Không ghi gì xuống database.'}${!live || (window.DC_HOST && window.DC_HOST.user && window.DC_HOST.user.isAdmin) ? `<div class="mt"><button class="btn sm" id="swMode">${live ? 'Chuyển sang dữ liệu DEMO (trình diễn)' : 'Chuyển về dữ liệu thật (API)'}</button></div>` : ''}</div></div>` : `<div class="notice warn">${I('alert')}<div><b>Toàn bộ số liệu là DỮ LIỆU DEMO</b>Sinh tự động theo đúng tên bảng/cột trong SQL nguồn; lưu trong bộ nhớ trình duyệt và mất khi tải lại trang.</div></div>`) + `
      <h3>Kịch bản demo gợi ý</h3><ol class="small" style="line-height:1.9"><li><b>Bảng điều hành</b>: đổi ngày / ca / đơn vị → KPI thay đổi.</li><li><b>Luồng nghiệp vụ E2E</b>: chọn 1 trong 9 luồng, bấm từng bước để mở màn hình.</li><li><b>Đơn hàng</b>: mở đơn Submitted → Xác nhận → Chốt số lượng.</li><li><b>Nhu cầu vật tư (MRP)</b>: tính thiếu hụt → Tạo đề nghị mua → <b>Hộp phê duyệt</b> duyệt 2 cấp.</li><li><b>Nhập kho</b>: phiếu chờ QC → <b>Phiếu QC</b> kết luận PASS/HOLD/REJECT → Ghi sổ nhập kho sinh Lô + Giao dịch kho.</li><li><b>Mẻ sản xuất</b>: bảng điều độ ca × dây chuyền, chuyển trạng thái mẻ, QC thành phẩm.</li><li><b>Thực hiện giao hàng</b>: READY → … → DELIVERED và ghi POD.</li><li><b>Phân ca</b>: bấm ô để phân ca; <b>Phân quyền</b>: tick quyền, sau đó đổi vai trò (bấm avatar) để thấy menu thay đổi.</li><li><b>Database Architecture Explorer</b>: 124 bảng, 2.264 cột, quan hệ logic & GAP.</li></ol>
      <h3>Phím tắt</h3><p class="small">Ô tìm kiếm trên cùng: tìm chức năng, bảng DB, khách hàng, đơn hàng, nguyên liệu, lô.</p>`,
      foot: `<button class="btn danger" id="rst">${I('reset')} ${live ? 'Tải lại dữ liệu từ API' : 'Khôi phục dữ liệu demo'}</button><button class="btn primary" data-close>Đã hiểu</button>`, onMount: (m, close) => {
        m.querySelector('#rst').onclick = () => { Store.reset(); close(); buildNav(); route(); UI.toast(live ? 'Đang tải lại dữ liệu từ API' : 'Đã khôi phục dữ liệu demo ban đầu', 'ok'); };
        const sw = m.querySelector('#swMode'); if (sw) sw.onclick = () => Store.setMode(live ? 'demo' : 'api');
      } });
  }
  // Bỏ dấu tiếng Việt để tìm "don hang" khớp "Đơn hàng".
  const fold = s => String(s || '').toLowerCase().normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd');
  const screenHits = q => {
    const k = fold(q);
    const out = Object.values(FN).filter(f => (APP._navIds ? APP._navIds.has(f.id) : (!CHILD.has(f.id) && !hiddenNow(f.id))) && Store.perm(f.id).access !== false && fold(f.name + ' ' + f.fn + ' ' + f.id).includes(k)).map(f => ({ h: APP.href(f.id), t: f.name, s: 'Chức năng · ' + APP.grpOf(f), i: 'clipboard' }));
    // MENU-6 (D-201 j): mục rời thanh bên vẫn tìm được – tab hiện "Màn chủ › Tab" (mở đúng tab), thẻ danh mục "Danh mục › …", Hướng dẫn sử dụng.
    const can = id => { const p = Store.perm(id); return p.access !== false && !p.tabsOnly; };
    Object.entries(MENU6_TABS).forEach(([host, tabs]) => tabs.forEach(([key, label, code]) => {
      if (!FN[host] || !can(code) || (code === host && fold(FN[host].name + ' ' + host).includes(k))) return;   // tab chính của màn chủ: chỉ thêm khi gõ tên tab (vd "khóa kỳ")
      const t = FN[host].name + ' › ' + label;
      if (fold(t + ' ' + ((FN[code] || {}).name || '') + ' ' + code).includes(k)) out.push({ h: APP.href(host + '?tab=' + key), t, s: 'Chức năng · ' + FN[host].grp, i: 'clipboard' });
    }));
    CATALOG_CARDS.concat(['user-guide']).forEach(code => {
      const f = FN[code]; if (!f || !can(code) || out.some(o => o.h === APP.href(code))) return;
      if (fold(f.name + ' ' + f.fn + ' ' + code).includes(k)) out.push({ h: APP.href(code), t: code === 'user-guide' ? f.name : 'Danh mục › ' + f.name, s: 'Chức năng · ' + (code === 'user-guide' ? 'Tài liệu & Tri thức' : 'Danh mục'), i: 'clipboard' });
    });
    return out;
  };
  function showResults(res, note) {
    const box = document.getElementById('searchResults');
    box.innerHTML = (res.slice(0, 30).map((r, i) => `<a href="${r.h || 'javascript:void 0'}" data-i="${i}">${I(r.i)}<span>${esc(r.t)}</span><small>${esc(r.s)}</small></a>`).join('') || (note ? '' : '<div class="empty">Không tìm thấy</div>')) + (note ? `<div class="empty">${esc(note)}</div>` : '');
    box.classList.add('show');
    box.querySelectorAll('a').forEach(a => a.onclick = () => {
      const r = res[+a.dataset.i]; box.classList.remove('show'); document.getElementById('globalSearch').value = '';
      if (r.open) { const [t, id, sid] = r.open; APP.go(sid); Store.ensure(t).then(() => setTimeout(() => UI.detail(t, id, { screen: sid }), 60)); }
    });
  }
  function localSearch(q) {
    const res = [];
    Object.values(FN).forEach(f => { if ((f.name + ' ' + f.fn + ' ' + f.id).toLowerCase().includes(q)) res.push({ h: APP.href(f.id), t: f.name, s: 'Chức năng · ' + (f.grp || f.ph), i: 'clipboard' }); });
    Object.keys(Store.schema.tables).forEach(t => { if (t.toLowerCase().includes(q)) res.push({ h: APP.href('dbx-explorer?t=' + t), t: 'dbo.' + t, s: 'Bảng DB', i: 'database' }); });
    [['Customer', 'crm-customer'], ['Order', 'crm-order'], ['Ingredient', 'scm-ingredient'], ['Dishe', 'menu-dish'], ['Supplier', 'scm-supplier'], ['MaterialLot', 'scm-lot'], ['Employee', 'adm-employee'], ['PurchaseOrder', 'scm-po']].forEach(([t, sid]) => Store.rows(t).forEach(r => { const l = Store.label(t, r); if (l.toLowerCase().includes(q) && res.length < 40) res.push({ t: l, s: t + ' · mở chi tiết', i: 'eye', open: [t, r.Id, sid] }); }));
    showResults(res);
  }
  // Chế độ API (BE3.3): Common/GlobalSearch – server tìm 8 loại bản ghi theo quyền Xem (mỗi loại ≤ 5). Màn hình lọc tại chỗ theo quyền.
  // Loại bản ghi của API → bảng của giao diện (bảng legacy giữ tên cũ).
  const SEARCH_TABLE = { Dish: 'Dishe' };
  let searchTimer = null, searchSeq = 0, searchLiveOff = false;
  function search(q) {
    const box = document.getElementById('searchResults'); q = q.trim();
    clearTimeout(searchTimer); const seq = ++searchSeq;
    if (!q) { box.classList.remove('show'); return; }
    if (!Store.isLive || searchLiveOff) return localSearch(q.toLowerCase());
    const screens = screenHits(q);
    if (q.length < 2) return showResults(screens, 'Nhập từ 2 ký tự để tìm bản ghi');
    showResults(screens, 'Đang tìm…');
    searchTimer = setTimeout(() => Store.query('Common/GlobalSearch', { q }).then(x => {
      if (seq !== searchSeq) return;
      // Backend cũ chưa có API tìm kiếm → dùng cách tìm tại chỗ cho cả phiên.
      if (!x.ok) { if (/404/.test(x.message || '')) { searchLiveOff = true; return localSearch(q.toLowerCase()); } return showResults(screens, x.message || 'Không tìm được'); }
      const recs = ((x.data && x.data.records) || []).map(r => { const sid = String(r.route || '').replace(/^#\//, ''); return { t: (r.code ? r.code + ' · ' : '') + (r.label || ''), s: (r.typeTitle || r.type) + (r.statusName ? ' · ' + r.statusName : ''), i: 'eye', open: [SEARCH_TABLE[r.type] || r.type, r.id, sid] }; });
      showResults(screens.concat(recs));
    }), 300);
  }
  APP._buildNav = () => { buildNav(); retailBadge(); }; APP._setUserUi = () => setUserUi();
  // UI-6.53.3: sau khi lưu Cấu hình menu – tải lại menu của chính người lưu (User/GetCurrent) rồi dựng lại sidebar, không cần tải lại trang.
  APP.reloadNav = () => (Store.isLive && window.DC_HOST && typeof DC_HOST.reloadMenu === 'function' ? DC_HOST.reloadMenu() : Promise.resolve(false)).then(ok => { buildNav(); return ok; }, () => false);
  // UI-6.53.1: mục là tab / bảng con của màn khác (không lên sidebar) – màn Cấu hình menu lồng dưới màn cha.
  APP.isChild = id => CHILD.has(id); APP.isHiddenLive = id => HIDDEN_LIVE.has(id);
  // UI-6.53.3: màn có thay đổi chưa lưu đặt APP.leaveGuard = () => 'lời nhắc' (hoặc null) – đổi màn / đóng trang sẽ hỏi xác nhận.
  APP.leaveGuard = null;
  let guardHash = null, guardSkip = false;
  function guardedRoute() {
    if (guardSkip) { guardSkip = false; return; }
    const msg = typeof APP.leaveGuard === 'function' ? APP.leaveGuard() : null, cur = APP.current, next = location.hash;
    const nextId = (next.startsWith(APP.base()) ? next.slice(APP.base().length) : next.replace(/^#\/?/, '')).split('?')[0];
    // PORTAL-BV-1: màn có trang con theo tham số (leaveGuard.same) – đổi trang trong cùng màn cũng hỏi; leaveGuard.hash = địa chỉ của trang đang sửa.
    if (msg && APP.leaveGuard.hash) guardHash = APP.leaveGuard.hash;
    if (!msg || !guardHash || (nextId === cur && !APP.leaveGuard.same)) { if (!msg) { APP.leaveGuard = null; APP.leaveDiscard = null; } guardHash = next; route(); return; }
    guardSkip = true; location.hash = guardHash; // ở lại màn, hỏi
    UI.confirm(msg, () => { if (typeof APP.leaveDiscard === 'function') APP.leaveDiscard(); APP.leaveGuard = null; APP.leaveDiscard = null; guardHash = next; location.hash = next; }, { ok: 'Rời màn, bỏ thay đổi', danger: true });
  }
  // Gỡ toàn bộ sự kiện gắn vào document/window – Angular gọi khi rời màn hình chính (đăng xuất).
  const docHandlers = [];
  const onDoc = (target, ev, fn, cap) => { target.addEventListener(ev, fn, !!cap); docHandlers.push([target, ev, fn, !!cap]); };
  let alertTimer = null;
  APP.stop = () => { routeSeq++; clearInterval(alertTimer); clearTimeout(searchTimer); docHandlers.splice(0).forEach(([t, ev, fn, cap]) => t.removeEventListener(ev, fn, cap)); document.body.classList.remove('dc-live'); document.querySelectorAll('.overlay, .drawer-wrap').forEach(x => x.remove()); };
  APP.start = () => {
    if (Store.hasHost && Store.mode === 'api') {
      const u = window.DC_HOST.user || {};
      Store.user.id = u.userId || u.id || null; Store.user.group = u.userGroupName || (u.isAdmin ? 'Quản trị hệ thống' : 'Người dùng'); Store.user.label = u.userName;
    } else {
      const g = Store.one('UserGroup', 'Name', 'Quản trị hệ thống'); const uc = g && Store.one('UserClaim', 'UserGroupId', g.Id); Store.user.id = uc ? uc.UserId : null; Store.user.label = 'admin';
    }
    const roleOrAccount = () => (Store.hasHost ? accountMenu() : chooseRole());
    document.body.classList.toggle('dc-live', Store.isLive);
    buildNav(); setUserUi();
    // Khung W3CRM: nút hamburger thu gọn / mở menu (class menu-toggle; < 1200 = mở ngăn kéo), rê chuột vào menu thu nhỏ thì bung ra (iconhover-toggle, chỉ máy tính).
    const side = document.getElementById('sidebar');
    // DMTC-1.5: nút "Thu gọn" cuối menu (chỉ máy tính – CSS ẩn khi ngăn kéo).
    if (side && !document.getElementById('sideCollapse')) { const b = document.createElement('button'); b.type = 'button'; b.id = 'sideCollapse'; b.className = 'dc-side-collapse'; b.onclick = e => { e.stopPropagation(); toggleSidebar(); }; side.appendChild(b); }
    syncSidebar(); onDoc(window, 'resize', syncSidebar); syncCollapseBtn();
    document.getElementById('collapseBtn').onclick = toggleSidebar;
    // Rê chuột bung menu thu nhỏ chỉ ở máy tính (menu đầy đủ đang thu gọn); ngăn kéo < 1200 không dùng rê chuột (D-156 e).
    side.onmouseover = () => { if (sideStyle === 'full' && matchMedia('(hover:hover)').matches) wrapEl().classList.add('iconhover-toggle'); }; side.onmouseout = () => wrapEl().classList.remove('iconhover-toggle');
    // Lớp nền của ngăn kéo: chạm ra ngoài để đóng.
    const bd = document.createElement('div'); bd.className = 'dc-nav-backdrop'; bd.setAttribute('aria-hidden', 'true'); bd.onclick = closeMobile; wrapEl().appendChild(bd);
    onDoc(document, 'keydown', ev => { if (ev.key === 'Escape' && sideStyle === 'overlay' && wrapEl().classList.contains('menu-toggle') && !document.querySelector('.modal.overlay, .drawer-wrap')) closeMobile(); });
    document.getElementById('brandLink').onclick = () => APP.go(APP.home());
    document.getElementById('branchSelect').onclick = chooseBranch;
    // FIX-E2E-1.1 (D-163 h, #2): bản cài 0 – 1 chi nhánh → ẩn ô "Đơn vị làm việc" (không có gì để chọn; số liệu không lọc).
    if (LIVE() && !forcedPwd()) Store.query('OrganizationUnit/GetBranches').then(x => { const n = x.ok ? (Array.isArray(x.data) ? x.data : (x.data && (x.data.listItem || x.data.listData)) || x.list || []).length : 2; const el = document.getElementById('branchSelect'); if (el && n <= 1) { el.style.display = 'none'; Store.ctx.branch = null; } });
    document.getElementById('notificationBtn').onclick = notifications; document.getElementById('helpBtn').onclick = () => (API_MODE() && APP.help ? APP.help(APP.current || '') : help()); // GOLIVE-1.3 (G8-2): chế độ thật → Hướng dẫn sử dụng của màn đang mở (HDSD, modules/help.js) – hộp "Kịch bản demo / nguồn dữ liệu" chỉ còn ở chế độ trình diễn
    document.querySelectorAll('[data-role-btn]').forEach(b => b.onclick = roleOrAccount);
    onDoc(document, 'click', e => { if (e.target.closest('[data-role]')) chooseRole(); const sr = document.getElementById('searchResults'); if (sr && !e.target.closest('.dc-search-area')) sr.classList.remove('show'); });
    const gs = document.getElementById('globalSearch'); gs.oninput = e => search(e.target.value); gs.onkeydown = e => { if (e.key === 'Escape') { gs.value = ''; search(''); } };
    onDoc(document, 'keydown', e => { if (e.key === 'Escape') { const d = document.querySelector('.drawer-wrap:last-of-type, .overlay:last-of-type'); if (d && !d.dataset.locked) d.remove(); } });
    // Liên kết '#/screen-id' trong HTML của mockup → đổi sang tiền tố hash của Angular.
    onDoc(document, 'click', e => {
      const a = e.target.closest && e.target.closest('a[href^="#/"]'); if (!a || a.onclick) return;
      const href = a.getAttribute('href'), base = APP.base(); if (base === '#/' || href.startsWith(base)) return;
      e.preventDefault(); location.hash = base + href.slice(2);
    }, true);
    // T45R.8 (D-39): mật khẩu tạm → chỉ hiện hộp đổi mật khẩu bắt buộc; không vẽ màn / dò API (máy chủ trả 403 cho mọi API khác).
    if (forcedPwd()) { changePassword(true); return; }
    // Chuông cảnh báo: hỏi lại mỗi 60 giây khi người dùng đứng yên trên một màn hình.
    if (Store.isLive) alertTimer = setInterval(() => { if (!document.hidden) pullAlerts(); }, ALERT_TTL);
    onDoc(window, 'hashchange', guardedRoute); guardHash = location.hash;
    onDoc(window, 'beforeunload', e => { if (typeof APP.leaveGuard === 'function' && APP.leaveGuard()) { e.preventDefault(); e.returnValue = ''; } });
    route();
    // GOLIVE-1.2 (D-194 gói 8 – G7-1, G-TB-1): BỎ lượt dò API mọi màn lúc mở app (~70–100 lượt <Controller>/GetById?id=0… mỗi lần nạp,
    // 403 / 400 nền ở vai trò không có quyền, tranh kết nối làm Phê duyệt / đăng nhập tài khoản nhiều nhóm > 3 giây). Backend R1 đã đủ controller;
    // màn nào API trả 404 khi mở vẫn được đánh dấu thiếu (Store.ensure) như trước. Store.probe giữ để chẩn đoán tay: APP.probeAll().
    APP.probeAll = () => Store.probe(Object.values(FN).filter(f => f.table && !CHILD.has(f.id) && !HIDDEN_LIVE.has(f.id)).map(f => f.table)).then(() => buildNav());
  };
  window.APP = APP;
})();

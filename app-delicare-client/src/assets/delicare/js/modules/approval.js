/* APR-UI-2 (D-145, anh chốt 2026-11-29; thay một phần APR-UI-1 / D-81) – màn PHÊ DUYỆT TỔNG (wf-inbox, chế độ dữ liệu thật).
 * Mockup: docs/frontend-handoff/assets/apr-ui-2/Main.dc.html. Một bộ vẽ cho mọi loại theo khuôn tóm tắt chung của máy chủ
 * (summary: title, typeName, moduleName, documentNo, mainValue, reason, flags ≤ 3, info, lineHeaders, lines, changes, openLink, edit).
 * Danh sách toàn chiều rộng (bỏ ngăn xem nhanh / lớp phủ): mỗi dòng có Xem chi tiết ▾ · Từ chối · Duyệt (luôn thấy). Chi tiết mở NGAY DƯỚI dòng, mặc định ẩn,
 * mở nhiều dòng cùng lúc được (so sánh); "Duyệt & mở việc tiếp" trong chi tiết đóng dòng hiện tại và mở dòng kế. Dòng có cảnh báo: "Xem & duyệt" → phải tích
 * "Tôi đã xem cảnh báo". Ô chọn ở mọi dòng (trừ loại máy chủ khai bulkBlockReason) + Chọn tất cả theo bộ lọc → thanh cố định đáy: Bỏ chọn · Từ chối N… · Duyệt N
 * (ApprovalRequest/DecideBulk – máy chủ kiểm lại từng yêu cầu, báo kết quả từng dòng, giữ lại dòng lỗi).
 * Tab: Chờ tôi duyệt (GetMyPending – gồm kế hoạch SX giữ Nháp chờ COO) · Tôi đã gửi (GetMySent + Nhắc người duyệt) · Tôi đã duyệt (GetMyDecided) ·
 * Tất cả (chỉ người có Xem #/wf-inbox). Lọc nhanh theo phân hệ có số, tìm tại chỗ, ?type= cũ áp làm bộ lọc. Chế độ DEMO giữ màn cũ (modules/hr.js). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const legacy = APP.SCREENS['wf-inbox'];
  const LOADING = '<div class="empty">Đang tải…</div>';
  const MODULES = ['Kinh doanh', 'Thực đơn', 'Mua hàng', 'Kho', 'Sản xuất', 'Chất lượng', 'Giao hàng', 'Kế toán', 'Nhân sự', 'Quản trị hệ thống', 'Khác']; /* FIX-1.1: + Quản trị hệ thống (3 loại duyệt tài khoản HR-ACC-1), Chất lượng (QC / mẻ / lô) */
  // Tên loại cho tab Tất cả (máy chủ trả typeName ở các tab khác).
  const TYPE_VI = { PURCHASE_ORDER: 'Đơn mua hàng', PURCHASE_REQUEST: 'Đề nghị mua', ORDER_CHANGE_AFTER_CUTOFF: 'Sửa đơn sau chốt', ORDER_DEVIATION: 'Lệch suất đơn đặt', CONTRACT: 'Hợp đồng',
    RECIPE_VERSION: 'Công thức chế biến', MENU_CHANGE: 'Yêu cầu đổi món', STOCK_COUNT: 'Kiểm kê', STOCK_ADJUSTMENT: 'Điều chỉnh tồn', STOCK_DISPOSAL: 'Đề xuất hủy hàng', WASTE_STANDARD: 'Chuẩn hao hụt', LEAVE_REQUEST: 'Đơn xin nghỉ', SHIFT_SWAP: 'Đơn đổi ca', RECON_REOPEN: 'Mở lại đối soát', PERIOD_UNLOCK: 'Mở khóa kỳ kế toán', DELIVERY_LOAD_SHORT: 'Xếp xe chưa đủ hàng', PORTAL_ARTICLE: 'Bài viết trang khách' };
  const SCREEN_VI = { 'scm-disposal': 'Đề xuất hủy hàng', 'dash-waste-std': 'Chuẩn hao hụt', 'log-load-short': 'Xếp xe chưa đủ hàng', 'sal-portal-article': 'Bài viết trang khách' }; // KHO-2.4b: loại duyệt không có màn riêng (nhãn chip lọc)
  // UF2-Y (COO2-E19-2): nhãn 'Đang lọc' = tên mục duyệt trên menu → tên màn → nhãn riêng; không bao giờ in mã kỹ thuật (dùng chung cho hr.js).
  APP.aprTypeName = typ => { const nav = document.querySelector(`#navGroups [data-nav="wf-inbox?type=${typ}"]`); return (nav && nav.title) || (APP.FN[typ] && APP.FN[typ].fn) || SCREEN_VI[typ] || 'Loại duyệt khác'; };
  const STATUS_VI = { Pending: 'Chờ duyệt', InProgress: 'Đang duyệt', Approved: 'Đã duyệt', Rejected: 'Từ chối', Cancelled: 'Đã hủy', Expired: 'Hết hạn' };
  // open: dòng đang mở chi tiết · seen: đã tích "Tôi đã xem cảnh báo" · notes: ý kiến theo dòng · picked: ô chọn hàng loạt.
  const H = { tab: 'mine', g: '', q: '', open: new Set(), seen: new Set(), notes: {}, picked: new Set(), mine: null, mineAt: 0, sent: null, done: null, all: null, busy: false, gone: new Set() };
  APP.aprState = H;

  const live = () => Store.isLive;
  const canAll = () => !!(window.DC_HOST && (window.DC_HOST.user && window.DC_HOST.user.isAdmin || window.DC_HOST.perm('wf-inbox').access === true));
  const hoursTo = d => (new Date(d) - Date.now()) / 36e5;
  const hrs = h => (Math.abs(h) >= 48 ? Math.round(Math.abs(h) / 24) + ' ngày' : Math.max(1, Math.round(Math.abs(h))) + ' giờ');
  const dueLabel = i => !i.dueAt ? { t: 'Không hạn', c: 'ok' } : i.isOverdue ? { t: 'Quá hạn ' + hrs(hoursTo(i.dueAt)), c: 'over' } : { t: 'Còn ' + hrs(hoursTo(i.dueAt)), c: i.dueSoon ? 'soon' : 'ok' };
  const sum = i => i.summary || {};
  const flags = i => (sum(i).flags || []).filter(f => f && f.text);
  const typeOf = i => sum(i).typeName || i.stepName || TYPE_VI[i.businessType] || 'Yêu cầu duyệt';
  const noOf = i => sum(i).documentNo || i.requestNo || '';
  const isPlan = i => i.source === 'PLAN';
  // NAP-1 (D-222): đợt nạp dữ liệu gốc duyệt ở màn riêng (xem từng số khác thường + đánh dấu đã sao lưu) – không duyệt / từ chối tại đây.
  const isImport = i => i.businessType === 'MASTER_IMPORT';
  const importLink = i => sum(i).openLink || 'sys-import?batch=' + (i.businessId || '');
  const byId = id => (H.mine || []).find(x => x.id === id);

  // ---------- dữ liệu ----------
  function loadMine(force) {
    // Đang tải dở → dùng chung lần tải đó (trả Promise rỗng ngay sẽ làm màn vẽ lại khi H.mine còn null → vòng lặp vô hạn).
    if (H.busy) return H.busy;
    if (!live() || (!force && H.mine && Date.now() - H.mineAt < 30000)) return Promise.resolve();
    return H.busy = Store.query('ApprovalRequest/GetMyPending').then(x => {
      H.busy = false; H.mineAt = Date.now();
      const before = H.mine ? H.mine.map(i => i.id).join() : null;
      H.mine = x.ok ? x.list : [];
      APP.aprCount = H.mine.length; if (APP.updateCounts) APP.updateCounts();
      const keep = new Set(H.mine.map(i => i.id));
      [H.picked, H.open, H.seen].forEach(s => s.forEach(id => { if (!keep.has(id)) s.delete(id); }));
      return before !== H.mine.map(i => i.id).join();
    });
  }
  const loadSent = () => Store.query('ApprovalRequest/GetMySent').then(x => { H.sent = x.ok ? x.list : []; window.DC_APR_SENT = H.sent.length > 0; });
  const loadDone = () => Store.query('ApprovalRequest/GetMyDecided', { page: 1, pageSize: 50 }).then(x => { H.done = x.ok ? x.list : []; });
  const loadAll = () => Store.query('ApprovalRequest/GetAll', { Page: 1, PageSize: 200, SortField: 'RequestedAt', SortOrder: 'desc' }).then(x => { H.all = x.ok ? x.list : []; });

  // Đang gõ ý kiến / đang mở hộp xác nhận → không vẽ lại khi làm mới nền.
  const busyUi = () => { const a = document.activeElement; return !!(a && a.closest && a.closest('.apr-item textarea, .apr-item input')) || !!document.querySelector('.modal-backdrop, .modal.show, .dc-modal'); };
  // Số "chờ tôi duyệt" trên sidebar + quyền vào màn của người chỉ gửi yêu cầu: làm mới 30 giây (D-81 a).
  function tick() {
    if (!live() || !window.DC_HOST || (window.DC_HOST.user || {}).mustChangePassword) return; // FIX-E2E-1.5 (#66): mật khẩu tạm – không hỏi máy chủ
    const wasSent = window.DC_APR_SENT;
    const access = Store.perm('wf-inbox').access !== false;
    (access ? loadMine(true) : Promise.resolve(false)).then(changed => { if (changed && APP.current === 'wf-inbox' && H.tab === 'mine' && !busyUi()) APP.refresh(); });
    if (H.sent === null || !access) loadSent().then(() => { if (!wasSent && window.DC_APR_SENT && APP._buildNav) APP._buildNav(); });
  }
  setTimeout(tick, 2500); setInterval(tick, 30000);

  // ---------- lọc ----------
  function filtered(p) {
    const typ = p && p.type && p.type !== 'wf-inbox' ? String(p.type) : '';
    const q = H.q.trim().toLowerCase();
    // UI-6.39 (D-120): "Nghỉ & đổi ca" – type=hr-leave / hr-swap hiện cả 2 loại (danh sách chỉ gồm yêu cầu người dùng được duyệt).
    const typs = typ === 'hr-leave' || typ === 'hr-swap' ? ['hr-leave', 'hr-swap'] : [typ];
    return (H.mine || []).filter(i => (!typ || typs.includes(i.screenId) || typs.includes(String(i.screenId || '').replace(/-(l\d+|director)$/, '')))
      && (!H.g || (sum(i).moduleName || 'Khác') === H.g)
      && (!q || [i.requestNo, sum(i).documentNo, sum(i).title, i.title, i.requestedByName, sum(i).counterparty, typeOf(i)].some(v => String(v || '').toLowerCase().includes(q))));
  }

  // ---------- vẽ ----------
  APP.register('wf-inbox', (el, f, p) => {
    if (!live()) return legacy && legacy(el, f, p);
    document.querySelectorAll('.apr-bulkbar').forEach(x => x.remove());
    // D-81 (a): 1 mục "Phê duyệt" (tên menu cũ "Hộp phê duyệt" thuộc nhóm Nhân sự không còn dùng ở giao diện).
    f.fn = f.name = (APP.aprMenu && APP.aprMenu()) || 'Phê duyệt'; f.grp = 'Điều hành'; /* D-93: mục Phê duyệt thuộc nhóm Điều hành; MENU-6 (G2-QY-3): người chỉ gửi yêu cầu → tiêu đề 'Yêu cầu đã gửi' như mục menu */ document.title = f.name + ' | DELI-CARE';
    if (p && p.type && p.type !== 'wf-inbox' && H.lastType !== p.type) { H.lastType = p.type; H.tab = 'mine'; H.g = ''; }
    if (H.mine === null) { el.innerHTML = APP.header(f, '', { noNote: true }) + `<div class="card panel">${LOADING}</div>`; loadMine(true).then(() => APP.current === 'wf-inbox' && APP.refresh()); if (H.sent === null) loadSent(); return; }
    if (H.sent === null) { loadSent().then(() => APP.current === 'wf-inbox' && APP.refresh()); }
    const mine = H.mine, sent = H.sent || [];
    const flagged = mine.filter(i => flags(i).length).length, over = mine.filter(i => i.isOverdue).length, soon = mine.filter(i => i.dueSoon);
    const maxWait = sent.reduce((m, s) => Math.max(m, s.waitingHours || 0), 0);
    const user = (window.DC_HOST && window.DC_HOST.user) || {};
    const tabs = [['mine', `Chờ tôi duyệt (${mine.length})`], ['sent', `Tôi đã gửi (${sent.length})`], ['done', 'Tôi đã duyệt']].concat(canAll() ? [['all', 'Tất cả']] : []);
    if (!tabs.some(t => t[0] === H.tab)) H.tab = 'mine';
    el.innerHTML = APP.header(f, `<label class="apr-search">${I('search')}<input type="search" id="aprQ" placeholder="Số chứng từ, khách, NCC, người gửi" value="${esc(H.q)}" aria-label="Tìm yêu cầu duyệt"></label>`,
      { noNote: true, sub: `Duyệt ngay trên dòng, chọn nhiều để duyệt một lần. Bấm "Xem chi tiết" khi cần đọc kỹ · ${esc(user.fullName || user.userName || '')}${user.fullName || user.userName ? ' · ' : ''}cập nhật ${new Date(H.mineAt || Date.now()).toTimeString().slice(0, 5)}` })
      + `${UI.kpis([UI.kpi('Chờ tôi duyệt', U.num(mine.length), `${flagged} cảnh báo · ${mine.length - flagged} bình thường`, 'approve', 'orange'), UI.kpi('Quá hạn', U.num(over), over ? 'đã leo thang theo hạn' : '', 'alert', over ? 'red' : 'green'), UI.kpi('Hết hạn trong 8 giờ', U.num(soon.length), soon[0] ? typeOf(soon[0]) : '', 'clock', soon.length ? 'orange' : 'green'), UI.kpi('Tôi gửi đang chờ', U.num(sent.length), sent.length ? 'lâu nhất ' + hrs(maxWait) : '', 'export', 'blue')], 'compact hm-kpis')}`
      + `<section class="card apr-main"><div class="apr-tabs" role="tablist">${tabs.map(([k, l]) => `<button role="tab" aria-selected="${H.tab === k}" class="${H.tab === k ? 'on' : ''}" data-tab="${k}">${esc(l)}</button>`).join('')}</div><div id="aprBody"></div></section>`;
    const body = el.querySelector('#aprBody');
    if (H.tab === 'mine') mineTab(el, body, p);
    else if (H.tab === 'sent') sentTab(body);
    else if (H.tab === 'done') doneTab(body);
    else allTab(body);
    el.querySelectorAll('[data-tab]').forEach(b => b.onclick = () => { H.tab = b.dataset.tab; APP.refresh(); });
    const q = el.querySelector('#aprQ'); if (q) q.oninput = () => { H.q = q.value; clearTimeout(H.qt); H.qt = setTimeout(() => { APP.refresh(); const n = document.getElementById('aprQ'); if (n) { n.focus(); n.setSelectionRange(n.value.length, n.value.length); } }, 250); };
  });

  // ---------- tab Chờ tôi duyệt ----------
  function mineTab(el, body, p) {
    const mine = H.mine, list = filtered(p);
    const typ = p && p.type && p.type !== 'wf-inbox' ? String(p.type) : '';
    const counts = {}; mine.forEach(i => { const m = sum(i).moduleName || 'Khác'; counts[m] = (counts[m] || 0) + 1; });
    const pickable = list.filter(i => i.canBulk);
    const allOn = pickable.length > 0 && pickable.every(i => H.picked.has(i.id));
    body.innerHTML = `<div id="aprSp"></div><div class="apr-chips">${typ ? `<span class="tag orange">Đang lọc: ${esc(APP.aprTypeName(typ))}</span><a class="btn xs" href="${APP.href('wf-inbox')}">Bỏ lọc</a>` : ''}
        <button class="chip ${H.g ? '' : 'active'}" data-g="" aria-pressed="${!H.g}">Tất cả <b>${mine.length}</b></button>${MODULES.concat(Object.keys(counts).filter(m => !MODULES.includes(m))).filter(m => counts[m]).map(m => `<button class="chip ${H.g === m ? 'active' : ''}" data-g="${esc(m)}" aria-pressed="${H.g === m}">${esc(m)} <b>${counts[m]}</b></button>`).join('')}</div>
      ${list.length ? `<div class="apr-allbar">${pickable.length ? `<label class="apr-all"><input type="checkbox" id="aprAll" ${allOn ? 'checked' : ''}> Chọn tất cả ${pickable.length} / ${list.length} yêu cầu đang hiện</label>${pickable.length < list.length ? `<span class="small muted" style="margin-left:8px">· ${list.length - pickable.length} yêu cầu phải mở duyệt từng cái (rê chuột vào ô chọn để xem lý do)</span>` : ''}` : (list.length ? `<span class="small muted">${list.length} yêu cầu đang hiện đều phải mở duyệt từng cái</span>` : '<span></span>')}<span class="grow"></span><span class="apr-sortnote">Xếp: quá hạn → sắp hết hạn → cũ nhất</span></div>` : ''}
      <div class="apr-rows" id="aprRows">${list.length ? list.map(rowHtml).join('') : `<div class="empty apr-empty">${I('ok')}<div class="mt">${mine.length ? 'Không có yêu cầu khớp bộ lọc' : 'Không còn yêu cầu nào chờ bạn duyệt'}</div></div>`}</div>`;
    // YCD-3 (D-230 n): yêu cầu đặc biệt (tăng định lượng / đổi menu) của Tổng giám đốc – thẻ riêng đầu tab (approval-special.js).
    if (APP.aprSpecial && !typ) APP.aprSpecial(body.querySelector('#aprSp'));
    body.querySelectorAll('[data-g]').forEach(b => b.onclick = () => { H.g = b.dataset.g; APP.refresh(); });
    const all = body.querySelector('#aprAll');
    if (all) all.onchange = () => { pickable.forEach(i => all.checked ? H.picked.add(i.id) : H.picked.delete(i.id)); APP.refresh(); };
    body.querySelectorAll('.apr-item').forEach(row => bindRow(row, list));
    bulkBar(list);
  }

  function rowHtml(i) {
    const fl = flags(i), d = dueLabel(i), s = sum(i), open = H.open.has(i.id), warn = fl.length > 0;
    const okText = warn && !(open && H.seen.has(i.id)) ? 'Xem &amp; duyệt' : 'Duyệt';
    const pick = i.canBulk
      ? `<input type="checkbox" data-pick ${H.picked.has(i.id) ? 'checked' : ''} aria-label="Chọn ${esc(noOf(i))} để duyệt / từ chối nhiều">`
      : `<input type="checkbox" disabled aria-label="Không chọn hàng loạt được" title="${esc(i.bulkBlockReason || 'Loại này phải duyệt từng yêu cầu')}">`;
    return `<article class="apr-item ${open ? 'open' : ''} ${H.gone.has(i.id) ? 'gone' : ''}" data-id="${esc(i.id)}">
      <div class="apr-line">
        <label class="apr-pick">${pick}</label>
        <div class="apr-what">
          <div class="apr-type"><b>${esc(typeOf(i))}</b><span class="small muted">${esc(noOf(i))}</span><span class="apr-flag ${warn ? 'warn' : 'okf'}">${warn ? `⚠ ${fl.length} cảnh báo` : '✓ Bình thường'}</span>${i.isDelegate ? '<span class="apr-flag warn" title="Anh/chị không có quyền duyệt cấp này – được duyệt thay theo nhóm duyệt thay (Lịch sử ghi «Duyệt thay»)">Duyệt thay</span>' : ''}</div>
          <div class="apr-title">${esc(s.title || i.title || '')}</div>
          <div class="small muted">${esc(i.requestedByName || '–')} · gửi ${esc(U.dt(i.requestedAt))} · cấp ${i.stepNo}/${i.stepCount}</div>
        </div>
        <span class="apr-due ${d.c}">${d.t}</span>
        <div class="apr-btns">
          <button type="button" class="btn apr-more" data-tog aria-expanded="${open}">${open ? 'Ẩn chi tiết ▴' : 'Xem chi tiết ▾'}</button>
          ${isImport(i) ? `<a class="btn primary" href="${APP.href(importLink(i))}">Mở để duyệt</a>` : `${isPlan(i) ? `<a class="btn" href="${APP.href(s.openLink || 'prod-plan')}">Sửa kế hoạch</a>` : '<button type="button" class="btn danger" data-rej>Từ chối</button>'}
          <button type="button" class="btn primary" data-ok>${okText}</button>`}
        </div>
      </div>
      ${open ? detailHtml(i) : ''}
    </article>`;
  }

  // ---------- chi tiết tại chỗ ----------
  function detailHtml(i) {
    const s = sum(i), fl = flags(i), plan = isPlan(i);
    const lines = s.lines || [], heads = s.lineHeaders || [], changes = s.changes || [];
    return `<div class="apr-detail">
      <div class="apr-drow"><div class="apr-why"><div class="apr-cap">Vì sao cần duyệt</div><div>${esc(s.reason || '')}</div>${s.mainValue ? `<div class="apr-main-v">${esc(s.mainValue)}</div>` : ''}</div>
        ${fl.length ? `<div class="apr-box warn"><div class="apr-cap">Cảnh báo (${fl.length})</div>${fl.map(x => `<div>• ${esc(x.text)}</div>`).join('')}</div>` : ''}</div>
      ${(s.info || []).length ? `<div class="apr-info">${s.info.map(x => `<div><div class="muted small">${esc(x.label)}</div><div class="apr-iv">${esc(x.value == null ? '–' : x.value)}</div></div>`).join('')}</div>` : ''}
      ${lines.length ? `<div class="apr-lines"><table><thead><tr>${heads.map(h => `<th>${esc(h)}</th>`).join('')}</tr></thead><tbody>${lines.map(l => `<tr class="${l.highlight ? 'hl' : ''}">${(l.cells || []).map(c => `<td>${esc(c == null ? '–' : c)}</td>`).join('')}</tr>`).join('')}</tbody></table>${s.lineCount > lines.length ? `<div class="small muted apr-lmore">${s.openLink ? `<a href="${APP.href(s.openLink)}">Xem đủ ${s.lineCount} dòng ở chứng từ gốc ↗</a>` : `Còn ${s.lineCount - lines.length} dòng`}</div>` : ''}</div>` : ''}
      ${changes.length ? `<div class="apr-changes"><div class="apr-cap">Thay đổi</div>${changes.map(c => `<div><span class="muted">${esc(c.label)}:</span> ${esc(c.before || '–')} → <b>${esc(c.after || '–')}</b></div>`).join('')}</div>` : ''}
      ${editHtml(i, s)}
      <div class="small muted" data-progress>Tiến trình: ${esc(i.stepName || '')} – cấp ${i.stepNo}/${i.stepCount}, đang chờ bạn</div>
      ${isImport(i) ? '' : `<div class="apr-decide">
        <label class="apr-note">Ý kiến ${plan ? '' : reasonLines(i).length ? '(bắt buộc – có dòng bất thường)' : '(bắt buộc khi từ chối)'}<textarea rows="2" data-note maxlength="1000" placeholder="Ctrl + Enter = Duyệt &amp; mở việc tiếp">${esc(H.notes[i.id] || '')}</textarea></label>
        ${fl.length ? `<label class="apr-seen"><input type="checkbox" data-seen ${H.seen.has(i.id) ? 'checked' : ''}> Tôi đã xem cảnh báo</label>` : ''}
        ${s.openLink ? `<a class="apr-doc" href="${APP.href(s.openLink)}">Mở chứng từ ↗</a>` : ''}
      </div>
      <div class="apr-dacts">${plan ? '' : '<button type="button" class="btn danger" data-rej-confirm>Xác nhận từ chối</button>'}<span class="grow"></span><button type="button" class="btn primary" data-ok-next>${I('approve')} Duyệt &amp; mở việc tiếp</button></div>`}
    </div>`;
  }
  // HR-ACC-1.8 (D-82 f): người duyệt sửa đề xuất trước khi Duyệt – hiện tại: nhóm quyền của tài khoản (summary.edit.kind = groups).
  H.edit = H.edit || {}; H.user = H.user || {};
  function editHtml(i, s) {
    const e = s.edit; if (!e || e.kind !== 'groups') return '';
    const sel = H.edit[i.id] || (e.selected || []);
    // FIX-E2E-1.6 #65: yêu cầu cấp tài khoản – sửa tên đăng nhập ngay trong thẻ duyệt (kiểm trùng User/CheckUserName).
    let p = {}; try { p = JSON.parse(e.proposalJson || "{}"); } catch (_) { p = {}; }
    const un = i.businessType === "USER_ACCOUNT_CREATE" ? (H.user[i.id] != null ? H.user[i.id] : (p.userName || p.UserName || "")) : null;
    return `${un != null ? `<div class="apr-box"><div class="apr-cap">Tên đăng nhập sẽ tạo</div><input class="input mono" data-eu value="${esc(un)}" style="max-width:240px" aria-label="Tên đăng nhập"> <span class="small" data-eum></span></div>` : ""}<div class="apr-box"><div class="apr-cap">${esc(e.label || 'Sửa trước khi duyệt')}</div><div class="row-flex" style="flex-wrap:wrap;gap:6px 14px">${(e.options || []).map(o =>
      `<label class="small" style="display:inline-flex;gap:4px;align-items:center"><input type="checkbox" data-eg="${esc(o)}" ${sel.includes(o) ? 'checked' : ''}> ${esc(o)}</label>`).join('')}</div></div>`;
  }
  const editedProposal = i => {
    const e = sum(i).edit; if (!e || e.kind !== 'groups' || (!H.edit[i.id] && H.user[i.id] == null)) return null;
    let p = {}; try { p = JSON.parse(e.proposalJson || '{}'); } catch (_) { p = {}; }
    delete p.Groups; p.groups = H.edit[i.id] || e.selected || [];
    if (H.user[i.id] != null) { delete p.UserName; p.userName = H.user[i.id].trim().toLowerCase(); }
    return JSON.stringify(p);
  };
  // Sau khi duyệt cấp tài khoản: mật khẩu tạm hiện 1 lần cho IT (D-208 h – User/TakeCreatedAccount).
  const afterAccount = i => {
    if (i.businessType !== 'USER_ACCOUNT_CREATE' || !i.businessId) return;
    Store.query('User/TakeCreatedAccount', { employeeId: i.businessId }).then(x => {
      if (!x.ok || !x.data) return;
      const a = x.data;
      UI.modal({ title: 'Đã cấp tài khoản ' + (a.userName || ''), size: 'md', body: `<div class="apr-kv"><span class="muted">Tên đăng nhập</span><span><b>${esc(a.userName || '')}</b></span>
        <span class="muted">Nhóm quyền</span><span>${esc((a.groups || []).join(', '))}</span>${a.temporaryPassword ? `<span class="muted">Mật khẩu tạm</span><span><b class="mono">${esc(a.temporaryPassword)}</b></span>` : ''}</div>
        <div class="small muted mt">${a.temporaryPassword ? 'Báo trực tiếp mật khẩu tạm cho nhân viên (chỉ hiện 1 lần, hạn 24 giờ, bắt đổi khi đăng nhập lần đầu).' : 'Đã cấp tài khoản.'}</div>` });
    });
  };

  // Vẽ lại 1 dòng tại chỗ (mở / đóng chi tiết, tích đã xem) – không vẽ lại cả màn.
  function redrawRow(id, list, focus) {
    const old = document.querySelector(`.apr-item[data-id="${CSS.escape(id)}"]`), i = byId(id);
    if (!old || !i) return null;
    const tmp = document.createElement('div'); tmp.innerHTML = rowHtml(i).trim();
    const row = tmp.firstElementChild; old.replaceWith(row); bindRow(row, list);
    if (focus) { const n = row.querySelector(focus); if (n) { n.focus(); if (n.tagName === 'TEXTAREA') n.setSelectionRange(n.value.length, n.value.length); } }
    return row;
  }
  function openRow(id, list, focus) {
    H.open.add(id);
    const row = redrawRow(id, list, focus);
    if (row && (row.getBoundingClientRect().top < 70 || row.getBoundingClientRect().top > innerHeight - 160)) row.scrollIntoView({ block: 'start', behavior: 'smooth' });
  }
  function bindRow(row, list) {
    const id = row.dataset.id, i = byId(id); if (!i) return;
    const q = s => row.querySelector(s);
    const pick = q('[data-pick]'); if (pick) pick.onchange = () => { pick.checked ? H.picked.add(id) : H.picked.delete(id); syncPicks(list); };
    q('[data-tog]').onclick = () => { if (H.open.has(id)) { H.open.delete(id); redrawRow(id, list); } else openRow(id, list); };
    const warn = flags(i).length > 0;
    const rej = q('[data-rej]'); if (rej) rej.onclick = () => openRow(id, list, '[data-note]');
    if (!isImport(i)) q('[data-ok]').onclick = () => {
      if (warn && !(H.open.has(id) && H.seen.has(id))) { openRow(id, list, '[data-seen]'); UI.toast('Yêu cầu có cảnh báo – đọc và tích "Tôi đã xem cảnh báo" rồi bấm Duyệt', 'warn'); return; }
      decide(i, true, list, false);
    };
    if (!H.open.has(id)) return;
    // Tiến trình các cấp + người quyết định (GetDetail) – nạp sau, không chặn duyệt.
    Store.query('ApprovalRequest/GetDetail', { id }).then(x => {
      const pg = row.querySelector('[data-progress]'); if (!pg || !x.ok || !x.data) return;
      const steps = x.data.listStepInfo || [];
      if (steps.length) pg.innerHTML = 'Tiến trình: ' + steps.map(st => `${st.stepNo}. ${esc(st.stepName || '')} – ${esc(st.decisionStatusName || '')}${st.approverName ? ' (' + esc(st.approverName) + ')' : ''}${st.isCurrent ? ' <b>← đang chờ bạn</b>' : ''}`).join(' → ');
    });
    if (isImport(i)) return;
    const note = q('[data-note]');
    note.oninput = () => { H.notes[id] = note.value; };
    note.onkeydown = e => { if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) { e.preventDefault(); q('[data-ok-next]').click(); } };
    const seen = q('[data-seen]'); if (seen) seen.onchange = () => { seen.checked ? H.seen.add(id) : H.seen.delete(id); q('[data-ok]').innerHTML = seen.checked ? 'Duyệt' : 'Xem &amp; duyệt'; };
    const eu = row.querySelector('[data-eu]'); let euT;
    if (eu) eu.oninput = () => { H.user[id] = eu.value; clearTimeout(euT); const i = byId(id); euT = setTimeout(() => Store.query('User/CheckUserName', { userName: eu.value.trim().toLowerCase(), employeeId: i && i.businessId }).then(x => { const c = x.data || {}, m = row.querySelector('[data-eum]'); if (m) { m.className = 'small ' + (c.ok ? 'up' : 'bad'); m.textContent = c.message || ''; } }), 300); };
    row.querySelectorAll('[data-eg]').forEach(c => c.onchange = () => { H.edit[id] = [...row.querySelectorAll('[data-eg]:checked')].map(x => x.dataset.eg); });
    const rc = q('[data-rej-confirm]'); if (rc) rc.onclick = () => decide(i, false, list, false);
    q('[data-ok-next]').onclick = () => {
      if (warn && !H.seen.has(id)) { UI.toast('Tích "Tôi đã xem cảnh báo" trước khi duyệt', 'err'); const s2 = q('[data-seen]'); if (s2) s2.focus(); return; }
      decide(i, true, list, true);
    };
  }

  // ---------- duyệt / từ chối 1 yêu cầu ----------
  // MUA-01.2: yêu cầu có dòng bất thường (summary.listReasonLine) → duyệt phải ghi lý do; hộp xác nhận liệt kê đủ dòng. Máy chủ kiểm lại.
  const reasonLines = i => sum(i).listReasonLine || [];
  const reasonList = rows => `<div class="apr-blist">${rows.map(i => reasonLines(i).map(t => `<div class="apr-bwarn"><b>${esc(noOf(i))}</b> ⚠ ${esc(t)}</div>`).join('')).join('')}</div>`;
  const REASON_OPT = { size: 'md', ok: 'Vẫn duyệt', input: 'Lý do vẫn duyệt', required: true, minLength: 3, placeholder: 'vd: đã hỏi Bếp trưởng, đúng lọ nhỏ 1 suất' };
  function decide(i, ok, list, next) {
    const note = (H.notes[i.id] || '').trim();
    if (ok && reasonLines(i).length && note.length < 3) {
      UI.confirm(`Duyệt <b>${esc(typeOf(i))} ${esc(noOf(i))}</b>? Có <b>${reasonLines(i).length}</b> dòng bất thường:${reasonList([i])}`, v => { H.notes[i.id] = v; decide(i, ok, list, next); }, Object.assign({ title: 'Duyệt yêu cầu có dòng bất thường' }, REASON_OPT));
      return;
    }
    if (!ok && !note) { UI.toast('Nhập lý do từ chối', 'err'); openRow(i.id, list, '[data-note]'); return; }
    const proposal = ok ? editedProposal(i) : null;
    if (ok && proposal && !(JSON.parse(proposal).groups || []).length) { UI.toast('Chọn ít nhất 1 nhóm quyền', 'err'); return; }
    const row = document.querySelector(`.apr-item[data-id="${CSS.escape(i.id)}"]`);
    if (row) row.querySelectorAll('button').forEach(b => { b.disabled = true; });
    Store.act('ApprovalRequest/Decide', { form: Object.assign({ Id: i.id, Approve: ok, Note: note || null }, proposal ? { Proposal: proposal } : {}), tables: [] }).then(x => {
      if (!x.ok) { if (row) row.querySelectorAll('button').forEach(b => { b.disabled = false; }); return; }
      delete H.edit[i.id]; delete H.user[i.id]; delete H.notes[i.id]; H.done = null;
      if (ok) afterAccount(i);
      UI.toast(ok ? `Đã duyệt ${esc(noOf(i))}` : `Đã từ chối ${esc(noOf(i))}`, ok ? 'ok' : 'warn');
      // "Duyệt & mở việc tiếp": mở dòng kế (theo danh sách đang lọc) – dòng vừa duyệt biến khỏi danh sách (hiệu ứng ngắn).
      const idx = list.findIndex(y => y.id === i.id), nx = next ? list.slice(idx + 1).concat(list.slice(0, idx)).find(y => y.id !== i.id) : null;
      if (nx) H.open.add(nx.id);
      removeRows([i.id], nx ? nx.id : null);
      setTimeout(() => loadMine(true), 1500);
    });
  }
  // Dòng đã xử lý: mờ dần rồi bỏ khỏi danh sách; số trên tab / thẻ / chuông cập nhật.
  function removeRows(ids, focusId) {
    ids.forEach(id => { H.open.delete(id); H.seen.delete(id); H.picked.delete(id); const r = document.querySelector(`.apr-item[data-id="${CSS.escape(id)}"]`); if (r) r.classList.add('gone'); });
    setTimeout(() => {
      H.mine = (H.mine || []).filter(y => !ids.includes(y.id));
      APP.aprCount = H.mine.length; if (APP.updateCounts) APP.updateCounts();
      if (APP.current !== 'wf-inbox') return;
      APP.refresh();
      if (focusId) { const r = document.querySelector(`.apr-item[data-id="${CSS.escape(focusId)}"]`); if (r) { r.scrollIntoView({ block: 'start', behavior: 'smooth' }); const b = r.querySelector('[data-ok-next]'); if (b) b.focus({ preventScroll: true }); } }
    }, 260);
  }

  // ---------- hàng loạt ----------
  function syncPicks(list) {
    const pickable = list.filter(i => i.canBulk), all = document.getElementById('aprAll');
    if (all) all.checked = pickable.length > 0 && pickable.every(i => H.picked.has(i.id));
    bulkBar(list);
  }
  function bulkBar(list) {
    document.querySelectorAll('.apr-bulkbar').forEach(x => x.remove());
    const rows = list.filter(i => H.picked.has(i.id));
    document.body.classList.toggle('apr-has-bulk', rows.length > 0);
    if (!rows.length || APP.current !== 'wf-inbox') return;
    const warn = rows.filter(i => flags(i).length);
    const bar = document.createElement('div'); bar.className = 'apr-bulkbar'; bar.setAttribute('role', 'region'); bar.setAttribute('aria-label', 'Duyệt hàng loạt');
    bar.innerHTML = `<div class="apr-bulkin"><b>Đã chọn ${rows.length} yêu cầu</b><span class="${warn.length ? 'warnc' : 'muted'}">${warn.length ? `có ${warn.length} cảnh báo – sẽ hỏi xác nhận đã xem` : 'không có cảnh báo'}</span><span class="grow"></span>
      <button type="button" class="btn" data-b="clear">Bỏ chọn</button><button type="button" class="btn danger" data-b="no">Từ chối ${rows.length}…</button><button type="button" class="btn primary" data-b="ok">${I('approve')} Duyệt ${rows.length}</button></div>`;
    document.body.appendChild(bar);
    bar.querySelector('[data-b="clear"]').onclick = () => { H.picked.clear(); APP.refresh(); };
    bar.querySelector('[data-b="no"]').onclick = () => UI.confirm(`Từ chối <b>${rows.length}</b> yêu cầu đã chọn với một lý do chung?<div class="apr-blist">${rows.map(i => `<div>• ${esc(typeOf(i))} <b>${esc(noOf(i))}</b> – ${esc(sum(i).title || '')}</div>`).join('')}</div>`,
      note => runBulk(rows, false, note, false), { title: 'Từ chối hàng loạt', input: 'Lý do từ chối (gửi cho từng người gửi)', required: true, danger: true, ok: 'Từ chối ' + rows.length });
    bar.querySelector('[data-b="ok"]').onclick = () => {
      const need = rows.filter(i => reasonLines(i).length), other = warn.filter(i => !reasonLines(i).length);
      if (need.length) {
        UI.confirm(`Duyệt <b>${rows.length}</b> yêu cầu đã chọn? Có <b>${need.length}</b> yêu cầu chứa dòng bất thường:${reasonList(need)}${other.length ? `<div class="mt">Cảnh báo khác:</div><div class="apr-blist">${other.map(i => `<div class="apr-bwarn"><b>${esc(typeOf(i))} ${esc(noOf(i))}</b>${flags(i).map(x => `<div>⚠ ${esc(x.text)}</div>`).join('')}</div>`).join('')}</div>` : ''}`,
          v => runBulk(rows, true, v, true), Object.assign({ title: 'Duyệt hàng loạt – có dòng bất thường' }, REASON_OPT, { ok: 'Vẫn duyệt ' + rows.length }));
        return;
      }
      if (!warn.length) { UI.confirm(`Duyệt <b>${rows.length}</b> yêu cầu đã chọn?<div class="small muted mt">Máy chủ kiểm lại quyền và quy tắc của từng yêu cầu – cái nào không duyệt được sẽ báo riêng và giữ lại.</div>`, () => runBulk(rows, true, null, false), { title: 'Duyệt hàng loạt', ok: 'Duyệt ' + rows.length }); return; }
      UI.modal({ title: 'Duyệt hàng loạt – có yêu cầu cảnh báo', size: 'md',
        body: `<p style="margin-top:0">Trong <b>${rows.length}</b> yêu cầu đã chọn có <b>${warn.length}</b> yêu cầu có cảnh báo:</p>
          <div class="apr-blist">${warn.map(i => `<div class="apr-bwarn"><b>${esc(typeOf(i))} ${esc(noOf(i))}</b> – ${esc(sum(i).title || '')}${flags(i).map(x => `<div>⚠ ${esc(x.text)}</div>`).join('')}</div>`).join('')}</div>
          <label class="apr-seen mt"><input type="checkbox" id="aprAck"> Tôi đã xem các cảnh báo trên</label>`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="aprAckOk" disabled>Duyệt ${rows.length}</button>`,
        onMount: (m, close) => { const c = m.querySelector('#aprAck'), b = m.querySelector('#aprAckOk'); c.onchange = () => { b.disabled = !c.checked; }; b.onclick = () => { if (!c.checked) return; close(); runBulk(rows, true, null, true); }; } });
    };
  }
  function runBulk(rows, ok, note, ack) {
    const ids = rows.map(i => i.id);
    document.querySelectorAll('.apr-bulkbar button').forEach(b => { b.disabled = true; });
    Store.act('ApprovalRequest/DecideBulk', { json: { listId: ids, approve: ok, note: note || null, acknowledgeWarnings: !!ack }, tables: [] }).then(x => {
      document.querySelectorAll('.apr-bulkbar button').forEach(b => { b.disabled = false; });
      if (!x.ok) return;
      H.done = null;
      const res = (x.res && (x.res.listData || x.res.ListData)) || [];
      const good = res.filter(r => r.ok).map(r => r.id), bad = res.filter(r => !r.ok);
      const head = `${ok ? 'Đã duyệt' : 'Đã từ chối'} ${good.length} / ${ids.length}`;
      UI.toast(esc(head) + (bad.length ? ` – ${bad.length} không ${ok ? 'duyệt' : 'từ chối'} được:<br>` + bad.map(r => { const i = rows.find(y => y.id === r.id); return esc((r.requestNo || (i && noOf(i)) || '') + ': ' + (r.message || '')); }).join('<br>') : ''), bad.length ? 'warn' : 'ok');
      if (ok) rows.filter(i => good.includes(i.id)).forEach(afterAccount);
      // Giữ lại (và vẫn chọn) dòng lỗi để xử lý tiếp.
      removeRows(good, null);
      setTimeout(() => loadMine(true).then(() => APP.current === 'wf-inbox' && !busyUi() && APP.refresh()), 1500);
    });
  }

  // ---------- tab khác ----------
  function sentTab(body) {
    const sent = H.sent || [];
    body.innerHTML = `<div class="apr-rows">${sent.length ? sent.map(s => `<div class="apr-row sent"><span class="apr-type"><b>${esc(s.summary && s.summary.typeName || TYPE_VI[s.businessType] || '')}</b><span class="small muted">${esc(s.summary && s.summary.documentNo || s.requestNo || '')}</span></span>
        <span class="apr-what"><span class="apr-title">${esc(s.summary && s.summary.title || '')}</span>${s.isOverdue ? '<span class="apr-flag warn">Quá hạn</span>' : ''}</span>
        <span class="small muted">Đang chờ: <b class="ink">${esc(s.holderNames || '–')}</b><br>đã chờ ${hrs(s.waitingHours || 0)} · cấp ${s.stepNo}/${s.stepCount}${s.lastRemindAt ? ' · đã nhắc ' + esc(U.dt(s.lastRemindAt)) : ''}</span>
        <span class="apr-sent-acts"><button class="btn sm" data-remind="${s.id}" ${s.canRemind ? '' : 'disabled title="Mỗi yêu cầu nhắc tối đa 1 lần / 4 giờ"'}>${I('bell')} Nhắc người duyệt</button><button class="btn xs" data-cancel="${s.id}" data-no="${esc(s.requestNo || '')}">Hủy</button></span></div>`).join('')
      : `<div class="empty">${I('ok')}<div class="mt">Bạn không có yêu cầu nào đang chờ duyệt</div></div>`}</div>
      <div class="small muted apr-foot">Nhắc tối đa 1 lần / 4 giờ cho mỗi yêu cầu. Yêu cầu do bạn gửi không hiện ở "Chờ tôi duyệt" (người gửi không tự duyệt – D-79).</div>`;
    body.querySelectorAll('[data-remind]').forEach(b => b.onclick = () => Store.act('ApprovalRequest/Remind', { form: { Id: b.dataset.remind }, tables: [] }).then(x => { if (!x.ok) return; UI.toast(esc((x.res && x.res.responseMessage) || 'Đã nhắc'), 'ok'); loadSent().then(() => APP.refresh()); }));
    body.querySelectorAll('[data-cancel]').forEach(b => b.onclick = () => UI.confirm(`Hủy yêu cầu duyệt <b>${esc(b.dataset.no)}</b>?<div class="small muted mt">Chứng từ về Nháp, không còn chờ duyệt. Không hoàn tác được.</div>`,
      note => Store.act('ApprovalRequest/Cancel', { form: { Id: b.dataset.cancel, Reason: note }, tables: [] }).then(x => { if (!x.ok) return; UI.toast('Đã hủy yêu cầu duyệt', 'ok'); loadSent().then(() => APP.refresh()); }),
      { input: 'Lý do hủy', required: true, danger: true, ok: 'Hủy yêu cầu' }));
  }
  function doneTab(body) {
    if (H.done === null) { body.innerHTML = LOADING; loadDone().then(() => APP.current === 'wf-inbox' && APP.refresh()); return; }
    body.innerHTML = `<div class="apr-rows">${H.done.length ? H.done.map(d => `<div class="apr-row done"><span class="apr-type"><b>${esc(d.typeName || '')}</b><span class="small muted">${esc(d.requestNo || '')}</span></span>
        <span class="apr-what"><span class="apr-title">${esc(d.title || '')}</span>${d.comment ? `<span class="small muted">Ý kiến: ${esc(d.comment)}</span>` : ''}</span>
        <span class="small muted">${esc(U.dt(d.decidedAt))} · cấp ${d.stepNo}</span><span class="apr-res ${d.decisionCode === 'APPROVE' ? 'okf' : 'nof'}">${esc(d.decisionName || '')}</span></div>`).join('')
      : `<div class="empty">Chưa có quyết định nào</div>`}</div><div class="small muted apr-foot">Hậu kiểm (hệ thống tự duyệt việc bình thường, hoàn tác 24 giờ) chỉ bật sau UAT khi anh chốt danh sách loại – D-81 k.</div>`;
  }
  function allTab(body) {
    if (H.all === null) { body.innerHTML = LOADING; loadAll().then(() => APP.current === 'wf-inbox' && APP.refresh()); return; }
    const q = H.q.trim().toLowerCase();
    const rows = H.all.filter(a => !q || [a.requestNo, a.businessType, TYPE_VI[a.businessType]].some(v => String(v || '').toLowerCase().includes(q)));
    body.innerHTML = `<div class="apr-rows">${rows.length ? rows.map(a => `<div class="apr-row done"><span class="apr-type"><b>${esc(TYPE_VI[a.businessType] || a.businessType || '')}</b><span class="small muted">${esc(a.requestNo || '')}</span></span>
        <span class="apr-what"><span class="apr-title">${a.currentStepNo ? 'Cấp ' + a.currentStepNo : ''}</span></span><span class="small muted">gửi ${esc(U.dt(a.requestedAt))}</span>
        <span class="apr-res ${a.requestStatus === 'Approved' ? 'okf' : a.requestStatus === 'Rejected' ? 'nof' : ''}">${esc(STATUS_VI[a.requestStatus] || a.requestStatus || '')}</span></div>`).join('') : '<div class="empty">Không có yêu cầu</div>'}</div>
      <div class="small muted apr-foot">Tab Tất cả chỉ xem (CEO / CEO-PMO / COO / FIN-IT) – có quyền xem không làm người có nó duyệt được mọi loại.</div>`;
  }

  // Rời màn Phê duyệt → bỏ thanh hàng loạt cố định.
  window.addEventListener('hashchange', () => { if (!/wf-inbox/.test(location.hash)) { document.querySelectorAll('.apr-bulkbar').forEach(x => x.remove()); document.body.classList.remove('apr-has-bulk'); } });
})();

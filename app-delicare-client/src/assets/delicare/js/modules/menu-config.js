/* UI-6.53 (D-144): "Cấu hình menu" (adm-objectmenu) – chế độ dữ liệu thật. Mockup: docs/frontend-handoff/assets/menu-config/Main.dc.html.
 * Tab Cây menu (mặc định): cây 3 cấp nhóm › màn › tab của màn (Store.tabOf / DC_PARENT_OF / CHILD – nhãn "Tab của màn · không lên menu"),
 *   ▸ / ▾ mở – thu từng nhóm và từng màn có tab (giữ trong phiên), Mở hết / Thu gọn hết, tìm không dấu, chip lọc, kéo ⋮⋮ (HTML5 drag & drop) hoặc ▲▼;
 *   khung chi tiết bên phải (tên, tên ngắn, nhóm, biểu tượng nhóm, hiện trên menu, đường dẫn chỉ đọc, nhóm quyền đang xem, xem trước nhóm trên thanh menu).
 *   Mọi thao tác chỉ đổi BẢN NHÁP; thanh "N thay đổi chưa lưu" + Hoàn tác / Lưu thay đổi (ObjectMenu/SaveBatch – một giao dịch); rời màn khi còn nháp → hỏi.
 * Tab Danh sách: bảng genericList cũ. Tab Lịch sử thay đổi: ObjectMenu/GetHistory (AuditChange).
 * Quyền: Xem = vào màn; Sửa = kéo / sửa / lưu (không Sửa → cây chỉ đọc). Không đổi MetaLink. Chế độ DEMO giữ màn cũ (modules/admin.js). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const base = APP.SCREENS['adm-objectmenu'];
  const fold = s => String(s || '').normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
  const idOf = link => String(link || '').replace(/^#\//, '').split('?')[0];
  const isGroupLink = link => /^#\/group\//i.test(String(link || ''));
  const ICON_LABEL = { approve: 'Duyệt', bot: 'Trợ lý', building: 'Tòa nhà', calc: 'Máy tính', chart: 'Biểu đồ', database: 'Dữ liệu', down: 'Nhập về', factory: 'Sản xuất', file: 'Tài liệu',
    flow: 'Luồng', history: 'Lịch sử', home: 'Trang chủ', layers: 'Danh mục', settings: 'Cài đặt', shield: 'An toàn', truck: 'Giao hàng', user: 'Cá nhân', users: 'Nhân sự', utensils: 'Bếp',
    warehouse: 'Kho', clipboard: 'Bảng kẹp', thermo: 'Nhiệt độ', msg: 'Tin nhắn', lot: 'Lô hàng', key: 'Khóa', link: 'Liên kết' };
  const FIELD = { Name: 'Tên hiển thị', ShortName: 'Tên ngắn', ParentId: 'Nhóm', OrderShow: 'Thứ tự', IconName: 'Biểu tượng', IsActive: 'Hiện trên menu', MetaLink: 'Đường dẫn', IsDeleted: 'Đã xóa' };
  // Trạng thái giữ trong phiên (đổi tab / vẽ lại không mất nháp, trạng thái mở).
  const mc = { tab: 'tree', base: null, draft: null, loadedAt: 0, loading: false, open: new Set(), sel: null, q: '', f: 'all', drag: null, showAll: false,
    hist: { from: null, to: null, data: null, busy: false, err: null } };

  const snapshot = m => ({ id: m.id, name: m.name || '', shortName: m.shortName || '', metaLink: m.metaLink || '', parentId: m.parentId || null, orderShow: m.orderShow == null ? 0 : +m.orderShow,
    iconName: m.iconName || '', isActive: m.isActive !== false, viewGroups: m.viewGroups || [] });
  function load() {
    if (mc.loading) return Promise.resolve();
    mc.loading = true;
    return Store.query('ObjectMenu/GetTree', { includeInactive: true }).then(x => {
      mc.loading = false;
      if (!x.ok) { mc.err = x.message || 'Không tải được cây menu'; return; }
      const flat = []; const walk = list => (list || []).forEach(n => { flat.push(snapshot(n)); walk(n.children); });
      walk(Array.isArray(x.data) ? x.data : x.list);
      mc.err = null; mc.base = new Map(flat.map(m => [m.id, m])); mc.draft = new Map(flat.map(m => [m.id, Object.assign({}, m)])); mc.loadedAt = Date.now();
    });
  }

  // ---------- Dựng cây từ bản nháp ----------
  const byOrder = (a, b) => (a.orderShow || 0) - (b.orderShow || 0) || a.name.localeCompare(b.name, 'vi');
  /** Màn cha nếu mục là tab / mục quyền của một màn khác (không lên menu). */
  function tabParentOf(m, byScreen) {
    const id = idOf(m.metaLink), link = String(m.metaLink || '').replace(/^#\//, '');
    const p = Store.tabOf(id) || (APP.isChild(id) && (window.DC_PARENT_OF || {})[id] && DC_PARENT_OF[id][0]) || (link !== id && link ? id : null);
    return p && p !== id && byScreen.has(p) ? byScreen.get(p) : null;
  }
  function build(map) {
    const all = [...map.values()];
    const byScreen = new Map(all.filter(m => !isGroupLink(m.metaLink) && m.metaLink).map(m => [String(m.metaLink).replace(/^#\//, ''), m]));
    const groups = all.filter(m => !m.parentId).sort(byOrder);
    const tabsOf = new Map(), tabIds = new Set();
    all.forEach(m => { if (!m.parentId) return; const p = tabParentOf(m, byScreen); if (!p || p.id === m.id) return; tabIds.add(m.id); (tabsOf.get(p.id) || tabsOf.set(p.id, []).get(p.id)).push(m); });
    tabsOf.forEach(l => l.sort(byOrder));
    // Mục quyền không có màn cha trên cây (vd. quyền vào bot) vẫn là "mục quyền – không lên menu".
    const permOnly = m => tabIds.has(m.id) || (!!m.parentId && (APP.isChild(idOf(m.metaLink)) || /^bot-/.test(idOf(m.metaLink)) || String(m.metaLink).includes('?')));
    const kids = new Map(groups.map(g => [g.id, all.filter(m => m.parentId === g.id && !tabIds.has(m.id)).sort(byOrder)]));
    return { groups, kids, tabsOf, tabIds, permOnly, byScreen };
  }
  const kindOf = (m, t) => !m.parentId ? 'group' : t.tabIds.has(m.id) || t.permOnly(m) ? 'tab' : 'item';
  const parentScreenOf = (m, t) => { for (const [pid, l] of t.tabsOf) if (l.some(x => x.id === m.id)) return mc.draft.get(pid); return null; };
  /** Danh sách anh em cùng chỗ (để ▲▼ / kéo thả): nhóm ↔ nhóm, màn trong nhóm, tab trong màn cha. */
  function siblingsOf(m, t) {
    if (!m.parentId) return t.groups;
    const ps = t.tabIds.has(m.id) ? parentScreenOf(m, t) : null;
    return ps ? t.tabsOf.get(ps.id) : t.kids.get(m.parentId) || [];
  }

  // ---------- Thay đổi so với lúc tải ----------
  function changes() {
    const out = [];
    if (!mc.draft) return out;
    const t = build(mc.draft), tb = build(mc.base);
    const pos = (m, tree) => siblingsOf(m, tree).findIndex(x => x.id === m.id) + 1;
    mc.draft.forEach(d => {
      const b = mc.base.get(d.id); if (!b) return;
      const diff = [];
      if (d.parentId !== b.parentId) diff.push(`Chuyển "${d.name}" sang nhóm ${(mc.draft.get(d.parentId) || {}).name || '–'}`);
      else if (d.orderShow !== b.orderShow) { const np = pos(d, t), op = pos(b, tb); if (np !== op) diff.push(`Đổi thứ tự "${d.name}" ${op} → ${np}`); else diff.push(`Đổi thứ tự "${d.name}"`); }
      if (d.name.trim() !== b.name) diff.push(`Đổi tên "${b.name}" → "${d.name.trim()}"`);
      if (d.shortName.trim() !== b.shortName) diff.push(`Đổi tên ngắn "${d.name}"`);
      if (d.iconName !== b.iconName) diff.push(`Đổi biểu tượng nhóm "${d.name}"`);
      if (d.isActive !== b.isActive) diff.push(`${d.isActive ? 'Bật' : 'Tắt'} "${d.name}"`);
      if (diff.length) out.push({ id: d.id, text: diff });
    });
    return out;
  }
  const pendingCount = () => changes().length;

  /** Đặt lại thứ tự 1 chỗ theo danh sách id mới – dùng lại các giá trị OrderShow đang có (ít dòng đổi nhất); trùng / thiếu → đánh số lại liên tiếp. */
  function applyOrder(ids, parentId, moveInId, movedId) {
    const items = ids.map(id => mc.draft.get(id));
    // Ít dòng đổi nhất: chỉ mục vừa kéo nhận một số còn trống giữa 2 mục kề (hoặc trước mục đầu / sau mục cuối) – các mục khác giữ nguyên.
    const mv = movedId || moveInId;
    if (mv) {
      const k = ids.indexOf(mv), prev = items[k - 1], next = items[k + 1], others = new Set(items.filter(m => m.id !== mv).map(m => m.orderShow));
      const lo = prev ? prev.orderShow : (next ? next.orderShow - 10 : 0), hi = next ? next.orderShow : (prev ? prev.orderShow + 10 : 2);
      const sorted = items.filter(m => m.id !== mv).every((m, i, a) => !i || a[i - 1].orderShow < m.orderShow);
      if (sorted && hi - lo >= 2) {
        let v = prev && !next ? lo + 1 : !prev && next ? hi - 1 : Math.floor((lo + hi) / 2);
        if (v < 1) v = hi - 1;
        if (v > lo && v < hi && v >= 1 && !others.has(v)) { items[k].orderShow = v; return; }
      }
    }
    let vals = items.filter(m => m.id !== moveInId).map(m => m.orderShow).sort((a, b) => a - b);
    if (moveInId) vals.push(vals.length ? vals[vals.length - 1] + 1 : 1);
    if (new Set(vals).size !== vals.length) { const s = vals.length ? Math.max(1, vals[0]) : 1; vals = items.map((_, i) => s + i); }
    items.forEach((m, i) => { m.orderShow = vals[i]; if (parentId !== undefined) m.parentId = parentId; });
  }
  function moveTo(dragId, targetId, where) {
    const t = build(mc.draft), d = mc.draft.get(dragId), tg = mc.draft.get(targetId); if (!d || !tg || d.id === tg.id) return false;
    const dk = kindOf(d, t), tk = kindOf(tg, t);
    if (dk === 'group') {
      if (tk !== 'group') return false;
      const ids = t.groups.map(g => g.id).filter(id => id !== d.id); ids.splice(ids.indexOf(tg.id) + (where === 'after' ? 1 : 0), 0, d.id);
      applyOrder(ids, undefined, null, d.id); return true;
    }
    if (dk === 'tab') {
      const ps = parentScreenOf(d, t); if (tk !== 'tab' || parentScreenOf(tg, t) !== ps) return false;
      const ids = t.tabsOf.get(ps.id).map(x => x.id).filter(id => id !== d.id); ids.splice(ids.indexOf(tg.id) + (where === 'after' ? 1 : 0), 0, d.id);
      applyOrder(ids, undefined, null, d.id); return true;
    }
    // Màn: thả lên màn khác (trước / sau, nhận nhóm của màn đó) hoặc thả vào nhóm (cuối nhóm).
    let gid, ids;
    if (tk === 'group') { gid = tg.id; ids = (t.kids.get(gid) || []).map(x => x.id).filter(id => id !== d.id); ids.push(d.id); }
    else if (tk === 'item') { gid = tg.parentId; ids = (t.kids.get(gid) || []).map(x => x.id).filter(id => id !== d.id); ids.splice(ids.indexOf(tg.id) + (where === 'after' ? 1 : 0), 0, d.id); }
    else return false;
    const moved = d.parentId !== gid;
    applyOrder(ids, undefined, moved ? d.id : null, d.id); d.parentId = gid;
    mc.open.add(gid); return true;
  }
  function step(id, dir) {
    const t = build(mc.draft), m = mc.draft.get(id); if (!m) return;
    const sib = siblingsOf(m, t), i = sib.findIndex(x => x.id === id), j = i + dir; if (i < 0 || j < 0 || j >= sib.length) return;
    const o = sib[j]; if (o.orderShow !== m.orderShow) { const v = m.orderShow; m.orderShow = o.orderShow; o.orderShow = v; return; } // ▲▼: đổi chỗ 2 mục = đổi số thứ tự của nhau
    const ids = sib.map(x => x.id); ids[i] = ids[j]; ids[j] = id; applyOrder(ids);
  }

  // ---------- Vẽ ----------
  APP.register('adm-objectmenu', (el, f, p) => {
    if (!Store.isLive || !base) return base && base(el, f, p);
    const canEdit = Store.perm(f.id).edit !== false;
    if (p && p.tab && ['tree', 'list', 'hist'].includes(p.tab)) mc.tab = p.tab;
    APP.leaveDiscard = () => { mc.draft = null; mc.loadedAt = 0; };
    APP.leaveGuard = () => { const n = pendingCount(); return n ? `Còn <b>${n} thay đổi chưa lưu</b> ở Cấu hình menu. Rời màn sẽ bỏ các thay đổi này?` : null; };
    const tabsHtml = `<nav class="mc-tabs" aria-label="Các tab">${[['tree', 'Cây menu'], ['list', 'Danh sách'], ['hist', 'Lịch sử thay đổi']].map(([k, l]) => `<button type="button" data-mtab="${k}" ${mc.tab === k ? 'aria-current="page" class="on"' : ''}>${l}</button>`).join('')}</nav>`;
    const wireTabs = () => el.querySelectorAll('[data-mtab]').forEach(b => b.onclick = () => { mc.tab = b.dataset.mtab; APP.SCREENS['adm-objectmenu'](el, f, { _re: 1 }); });
    if (mc.tab === 'list') {
      APP.genericList(el, f, { rows: () => Store.rows('ObjectMenu').filter(m => !Store.tabOf(m.MetaLink)) });
      const h = el.querySelector('.page-heading'); if (h) h.insertAdjacentHTML('afterend', tabsHtml); wireTabs(); return;
    }
    const n = mc.tab === 'tree' ? pendingCount() : 0;
    const acts = mc.tab === 'tree' && canEdit ? `<button class="btn" data-undo ${n ? '' : 'disabled'}>Hoàn tác</button><button class="btn primary" data-save ${n ? '' : 'disabled'}>Lưu thay đổi${n ? ` (${n})` : ''}</button>` : '';
    el.innerHTML = APP.header(f, acts, { noNote: true, sub: 'Sắp xếp nhóm và mục trên thanh menu, đổi tên, bật / tắt hiển thị. Người dùng thấy thay đổi từ lần mở trang sau.' }) + tabsHtml + '<div id="mcBody"></div>';
    wireTabs();
    const body = el.querySelector('#mcBody');
    if (mc.tab === 'hist') return history(body);
    if (!mc.draft || (!pendingCount() && Date.now() - mc.loadedAt > 30000)) {
      body.innerHTML = '<div class="card panel small muted">Đang tải cây menu…</div>';
      if (!mc.loading) load().then(() => { if (el.isConnected && APP.current === f.id) APP.SCREENS['adm-objectmenu'](el, f, { _re: 1 }); });
      if (!mc.draft) return;
    }
    if (mc.err && !mc.draft) { body.innerHTML = `<div class="notice gap">${I('alert')}<div><b>Không tải được cây menu</b>${esc(mc.err)}</div></div>`; return; }
    tree(el, body, f, canEdit);
  });

  function tree(el, body, f, canEdit) {
    const t = build(mc.draft);
    if (!mc.sel || !mc.draft.has(mc.sel)) { const me = [...mc.draft.values()].find(m => idOf(m.metaLink) === 'adm-objectmenu'); mc.sel = me ? me.id : (t.groups[0] || {}).id; }
    const selM = mc.draft.get(mc.sel);
    if (selM && selM.parentId && !mc.open.size) mc.open.add(selM.parentId);
    const q = fold(mc.q.trim()), filtering = !!q || mc.f !== 'all';
    let total = 0, nOn = 0, nOff = 0, nTab = 0;
    const pass = (m, kind) => (mc.f === 'all' || (mc.f === 'on' && kind === 'item' && m.isActive) || (mc.f === 'off' && !m.isActive) || (mc.f === 'tab' && kind === 'tab')) && (!q || fold(m.name).includes(q) || fold(m.shortName).includes(q) || fold(m.metaLink).includes(q));
    const rows = [];
    const tag = (txt, cls) => `<span class="mc-tag ${cls}">${txt}</span>`;
    const ctrl = (m, sib) => { if (!canEdit) return ''; const i = sib.findIndex(x => x.id === m.id); return `<span class="mc-steps"><button class="mc-step" data-step="-1" data-id="${m.id}" ${i <= 0 ? 'disabled' : ''} aria-label="Lên trên" title="Lên trên">▲</button><button class="mc-step" data-step="1" data-id="${m.id}" ${i < 0 || i >= sib.length - 1 ? 'disabled' : ''} aria-label="Xuống dưới" title="Xuống dưới">▼</button></span>`; };
    const row = (m, lvl, extra) => `<div class="mc-row l${lvl}${m.id === mc.sel ? ' sel' : ''}${m.isActive ? '' : ' off'}" data-id="${m.id}" data-kind="${extra.kind}" ${canEdit ? 'draggable="true"' : ''} role="treeitem" aria-level="${lvl + 1}" ${extra.tog ? `aria-expanded="${extra.open}"` : ''} tabindex="-1">
        ${canEdit ? '<span class="mc-grip" aria-hidden="true" title="Kéo để đổi thứ tự">⋮⋮</span>' : ''}
        ${extra.tog ? `<button type="button" class="mc-tog${lvl ? ' sm' : ''}" data-tog="${m.id}" aria-label="${lvl ? 'Mở hoặc thu tab của màn' : 'Mở hoặc thu nhóm'}">${extra.open ? '▾' : '▸'}</button>` : (lvl === 1 ? '<span class="mc-tog-sp"></span>' : '')}
        ${lvl === 0 ? `<span class="mc-gi">${I(m.iconName && U.hasIcon(m.iconName) ? m.iconName : U.GROUP_ICON[m.name] || 'clipboard')}</span>` : ''}
        <span class="mc-name" data-name="${m.id}">${esc(m.name || '(chưa đặt tên)')}</span>
        ${lvl === 0 ? `<span class="mc-cnt">${extra.count} mục</span>` : ''}${extra.tags || ''}
        <span class="mc-sp"></span>${lvl ? `<span class="mc-link">${esc(m.metaLink)}</span>` : ''}${ctrl(m, extra.sib)}</div>`;
    t.groups.forEach(g => {
      const items = t.kids.get(g.id) || [], sub = [];
      items.forEach(m => {
        const kind = kindOf(m, t), tabs = t.tabsOf.get(m.id) || [];
        total++; if (kind === 'tab') nTab++; else if (m.isActive) nOn++; if (!m.isActive) nOff++;
        const tabRows = tabs.filter(x => { total++; nTab++; if (!x.isActive) nOff++; return pass(x, 'tab'); });
        if (!pass(m, kind) && !tabRows.length) return;
        const tOpen = mc.open.has(m.id) || !!q || mc.f === 'tab';
        sub.push(row(m, 1, { kind, tog: tabs.length > 0, open: tOpen, sib: items, tags: (kind === 'tab' ? tag('Tab / mục quyền · không lên menu', 'mc-t-tab') : '') + (m.isActive ? '' : tag('Đang tắt', 'mc-t-off')) + (tabs.length ? `<span class="mc-cnt">${tabs.length} tab</span>` : '') }));
        if (tOpen) tabRows.forEach(x => sub.push(row(x, 2, { kind: 'tab', sib: tabs, tags: tag('Tab của màn · không lên menu', 'mc-t-tab') + (x.isActive ? '' : tag('Đang tắt', 'mc-t-off')) })));
      });
      if (!sub.length && filtering) return;
      const gOpen = mc.open.has(g.id) || filtering;
      rows.push(row(g, 0, { kind: 'group', tog: true, open: gOpen, count: items.filter(m => kindOf(m, t) !== 'tab').length, sib: t.groups, tags: g.isActive ? '' : tag('Đang tắt', 'mc-t-off') }));
      if (gOpen) rows.push(...sub);
    });
    const chip = (k, l, c) => `<button type="button" class="chip${mc.f === k ? ' active' : ''}" data-f="${k}" aria-pressed="${mc.f === k}">${l} <b>${c}</b></button>`;
    const ch = changes();
    body.innerHTML = `${canEdit ? '' : `<div class="notice info">${I('key')}<div><b>Chỉ xem</b>Tài khoản không có quyền Sửa màn Cấu hình menu – không kéo / sửa / lưu được.</div></div>`}
      <div class="mc-bar"><label class="mc-search"><span>Tìm</span><input id="mcQ" value="${esc(mc.q)}" placeholder="Tên mục, gõ không dấu được" autocomplete="off"></label>
        <div class="mc-chips" role="group" aria-label="Lọc">${chip('all', 'Tất cả', total)}${chip('on', 'Đang hiện', nOn)}${chip('off', 'Đang tắt', nOff)}${chip('tab', 'Tab / mục quyền', nTab)}</div>
        <span class="mc-sp"></span><button class="btn" data-openall>Mở hết</button><button class="btn" data-closeall>Thu gọn hết</button></div>
      <div class="mc-wrap">
        <section class="mc-tree card" aria-label="Cây menu"><div class="mc-head"><span>${canEdit ? 'Kéo ⋮⋮ để đổi thứ tự hoặc thả sang nhóm khác · bấm ▸ để mở / thu nhóm' : 'Bấm ▸ để mở / thu nhóm'}</span><span>${total} mục · ${t.groups.length} nhóm</span></div>
          <div role="tree" id="mcRows">${rows.join('') || '<div class="mc-empty">Không có mục nào khớp bộ lọc.</div>'}</div></section>
        <aside class="mc-side" aria-label="Chi tiết mục">${detail(t, canEdit)}</aside>
      </div>
      ${canEdit && ch.length ? `<div class="mc-pend" role="status"><b>${ch.length} thay đổi chưa lưu</b><span class="mc-pend-list">${pendText(ch)}</span><span class="mc-sp"></span><button class="btn" data-undo>Hoàn tác</button><button class="btn primary" data-save>Lưu thay đổi</button></div>` : ''}`;
    wire(el, body, f, canEdit, t);
  }
  function pendText(ch) {
    const lines = ch.flatMap(c => c.text);
    const shown = mc.showAll ? lines : lines.slice(0, 4);
    return shown.map(esc).join(' · ') + (lines.length > 4 ? ` <button type="button" class="linkbtn" data-more>${mc.showAll ? 'thu gọn' : `+${lines.length - 4} thay đổi khác`}</button>` : '');
  }

  function detail(t, canEdit) {
    const m = mc.draft.get(mc.sel); if (!m) return '<section class="card mc-card muted">Chọn một mục trên cây để xem chi tiết.</section>';
    const kind = kindOf(m, t), ps = kind === 'tab' ? parentScreenOf(m, t) : null;
    const sib = siblingsOf(m, t), i = sib.findIndex(x => x.id === m.id) + 1;
    const pos = kind === 'group' ? `${i} / ${sib.length} nhóm` : ps ? `trong màn ${esc(ps.name)}` : `${i} / ${sib.length} trong nhóm`;
    const dis = canEdit ? '' : 'disabled';
    const icons = [...new Set(Object.values(U.GROUP_ICON).concat(Object.keys(ICON_LABEL)))].filter(U.hasIcon);
    const curIcon = m.iconName && U.hasIcon(m.iconName) ? m.iconName : '';
    const vg = m.viewGroups || [];
    const note = ps ? `Mục này là một tab bên trong màn "${esc(ps.name)}" – chỉ dùng để phân quyền, không bao giờ lên thanh menu. Tắt "Hiện trên thanh menu" ở đây sẽ thu quyền tab, không ẩn tab.`
      : kind === 'tab' ? 'Mục quyền – không lên thanh menu. Tắt "Hiện trên thanh menu" ở đây sẽ thu quyền này.'
      : !m.isActive ? (kind === 'group' ? 'Nhóm đang tắt: cả nhóm không lên thanh menu.' : 'Mục đang tắt: không lên thanh menu và người dùng không mở được màn này.') : '';
    // Xem trước nhóm trên thanh menu: đúng thứ tự nháp, bỏ mục tắt / tab.
    const g = kind === 'group' ? m : mc.draft.get(kind === 'tab' && ps ? ps.parentId : m.parentId);
    const prevItems = g ? (t.kids.get(g.id) || []).filter(x => x.isActive && kindOf(x, t) === 'item' && !APP.isHiddenLive(idOf(x.metaLink))) : [];
    const selIn = ps ? ps.id : m.id;
    return `<section class="card mc-card">
        <div><div class="small muted">${kind === 'group' ? 'Nhóm menu (cấp 1)' : kind === 'tab' ? 'Tab của màn · mục quyền' : 'Màn hình'}</div><h2 class="mc-title" data-title>${esc(m.name || '(chưa đặt tên)')}</h2></div>
        <label class="mc-field">Tên hiển thị<input class="input" data-fld="name" value="${esc(m.name)}" maxlength="200" ${dis}></label>
        <label class="mc-field">Tên ngắn<input class="input" data-fld="shortName" value="${esc(m.shortName)}" maxlength="100" ${dis}></label>
        ${kind === 'item' ? `<label class="mc-field">Thuộc nhóm<select class="select" data-parent ${dis}>${t.groups.map(x => `<option value="${x.id}" ${x.id === m.parentId ? 'selected' : ''}>${esc(x.name)}</option>`).join('')}</select></label>` : ''}
        <div class="mc-two">
          ${kind === 'group' ? `<div class="mc-field">Biểu tượng<div class="mc-icons" role="radiogroup" aria-label="Biểu tượng nhóm"><button type="button" class="mc-ic${curIcon ? '' : ' on'}" data-icon="" title="Mặc định theo tên nhóm" ${dis}>${I(U.GROUP_ICON[m.name] || 'clipboard')}<small>Mặc định</small></button>${icons.map(k => `<button type="button" class="mc-ic${curIcon === k ? ' on' : ''}" data-icon="${k}" title="${esc(ICON_LABEL[k] || 'Biểu tượng')}" ${dis}>${I(k)}</button>`).join('')}</div></div>` : ''}
          <div class="mc-field">Vị trí<div class="mc-val">${pos}</div></div>
        </div>
        <label class="mc-switch">Hiện trên thanh menu<input type="checkbox" data-active ${m.isActive ? 'checked' : ''} ${dis}></label>
        ${kind !== 'group' ? `<div class="mc-field">Đường dẫn<div class="mc-linkrow"><code>${esc(m.metaLink)}</code><a href="${APP.href(String(m.metaLink).replace(/^#\//, ''))}">Mở màn</a></div><span class="small muted">Chỉ đọc – đường dẫn gắn với quyền, không đổi ở đây.</span></div>` : ''}
        <div class="mc-perm"><span><b>${vg.length}</b> nhóm quyền đang được xem${kind === 'group' ? ' (ít nhất 1 mục)' : ''}</span>${vg.length && Store.perm('adm-usergroup').access !== false ? `<a href="javascript:void(0)" data-matrix="${vg[0].id}">Mở ma trận quyền ›</a>` : ''}
          ${vg.length ? `<div class="mc-vg">${vg.map(x => `<button type="button" class="chip xs" data-matrix="${x.id}" title="Mở ma trận quyền của nhóm">${esc(x.name || '')}</button>`).join('')}</div>` : ''}</div>
        ${note ? `<div class="mc-note">${note}</div>` : ''}
      </section>
      <section class="card mc-card mc-prev"><div class="small muted">Xem trước nhóm trên thanh menu</div><div class="mc-prev-g">${g ? `${I(g.iconName && U.hasIcon(g.iconName) ? g.iconName : U.GROUP_ICON[g.name] || 'clipboard')} ${esc(g.name)}${g.isActive ? '' : ' <span class="mc-tag mc-t-off">Đang tắt</span>'}` : '–'}</div>
        ${prevItems.map(x => `<div class="mc-prev-i${x.id === selIn ? ' on' : ''}">${esc(x.name)}</div>`).join('') || '<div class="small muted">Nhóm chưa có mục nào hiện.</div>'}</section>`;
  }

  function wire(el, body, f, canEdit, t) {
    const re = () => APP.SCREENS['adm-objectmenu'](el, f, { _re: 1 });
    const keepFocus = sel => { re(); const x = el.querySelector(sel); if (x) { x.focus(); const v = x.value; x.value = ''; x.value = v; } };
    const q = body.querySelector('#mcQ'); let qt; q.oninput = () => { clearTimeout(qt); qt = setTimeout(() => { mc.q = q.value; keepFocus('#mcQ'); }, 250); };
    body.querySelectorAll('[data-f]').forEach(b => b.onclick = () => { mc.f = b.dataset.f; re(); });
    body.querySelector('[data-openall]').onclick = () => { t.groups.forEach(g => mc.open.add(g.id)); t.tabsOf.forEach((_, id) => mc.open.add(id)); re(); };
    body.querySelector('[data-closeall]').onclick = () => { mc.open.clear(); mc.open.add('_'); re(); };
    const rowsEl = body.querySelector('#mcRows');
    rowsEl.addEventListener('click', e => {
      const tog = e.target.closest('[data-tog]'); if (tog) { e.stopPropagation(); const id = tog.dataset.tog; mc.open.has(id) ? mc.open.delete(id) : mc.open.add(id); re(); return; }
      const st = e.target.closest('[data-step]'); if (st) { e.stopPropagation(); step(st.dataset.id, +st.dataset.step); mc.sel = st.dataset.id; re(); return; }
      const r = e.target.closest('.mc-row'); if (r) { mc.sel = r.dataset.id; re(); }
    });
    // Kéo thả HTML5 (không thư viện): nhóm ↔ nhóm; màn trước / sau màn khác hoặc vào nhóm; tab chỉ trong màn cha.
    if (canEdit) {
      const clear = () => rowsEl.querySelectorAll('.drop-before,.drop-after,.drop-into').forEach(x => x.classList.remove('drop-before', 'drop-after', 'drop-into'));
      const allowed = (dk, tr) => { if (!tr) return false; const tk = tr.dataset.kind; if (dk === 'group') return tk === 'group'; if (dk === 'tab') { const d = mc.draft.get(mc.drag), tg = mc.draft.get(tr.dataset.id); return tk === 'tab' && parentScreenOf(d, t) && parentScreenOf(d, t) === parentScreenOf(tg, t); } return tk === 'item' || tk === 'group'; };
      rowsEl.addEventListener('dragstart', e => { const r = e.target.closest('.mc-row'); if (!r) return; mc.drag = r.dataset.id; r.classList.add('dragging'); e.dataTransfer.effectAllowed = 'move'; try { e.dataTransfer.setData('text/plain', r.dataset.id); } catch { } });
      rowsEl.addEventListener('dragend', e => { mc.drag = null; clear(); const r = e.target.closest('.mc-row'); if (r) r.classList.remove('dragging'); });
      rowsEl.addEventListener('dragover', e => {
        const r = e.target.closest('.mc-row'); const d = mc.drag && mc.draft.get(mc.drag); if (!r || !d || r.dataset.id === d.id) return;
        const dk = kindOf(d, t); if (!allowed(dk, r)) { clear(); return; }
        e.preventDefault(); e.dataTransfer.dropEffect = 'move'; clear();
        if (dk !== 'group' && r.dataset.kind === 'group') { r.classList.add('drop-into'); return; }
        const b = r.getBoundingClientRect(); r.classList.add(e.clientY < b.top + b.height / 2 ? 'drop-before' : 'drop-after');
      });
      rowsEl.addEventListener('drop', e => {
        const r = e.target.closest('.mc-row'); if (!r || !mc.drag) return; e.preventDefault();
        const where = r.classList.contains('drop-after') ? 'after' : 'before', id = mc.drag; clear(); mc.drag = null;
        if (moveTo(id, r.dataset.id, where)) { mc.sel = id; re(); }
      });
    }
    // Khung chi tiết
    const side = body.querySelector('.mc-side'), m = mc.draft.get(mc.sel);
    if (m && canEdit) {
      side.querySelectorAll('[data-fld]').forEach(inp => inp.oninput = () => {
        m[inp.dataset.fld] = inp.value;
        if (inp.dataset.fld === 'name') { const nm = rowsEl.querySelector(`[data-name="${m.id}"]`); if (nm) nm.textContent = inp.value || '(chưa đặt tên)'; const h = side.querySelector('[data-title]'); if (h) h.textContent = inp.value || '(chưa đặt tên)'; }
        refreshPending(el, body, f);
      });
      const par = side.querySelector('[data-parent]'); if (par) par.onchange = () => { const gid = par.value; if (gid === m.parentId) return; const ids = (t.kids.get(gid) || []).map(x => x.id).concat(m.id); applyOrder(ids, undefined, m.id); m.parentId = gid; mc.open.add(gid); re(); };
      side.querySelectorAll('[data-icon]').forEach(b => b.onclick = () => { m.iconName = b.dataset.icon; re(); });
      const act = side.querySelector('[data-active]'); if (act) act.onchange = () => { m.isActive = act.checked; re(); };
    }
    side.querySelectorAll('[data-matrix]').forEach(a => a.onclick = () => APP.go(`adm-usergroup?id=${encodeURIComponent(a.dataset.matrix)}&tab=role&rq=${encodeURIComponent((m && m.name) || '')}`));
    wireSave(el, body, f);
  }
  function refreshPending(el, body, f) {
    const ch = changes(), n = ch.length;
    el.querySelectorAll('.page-heading [data-save]').forEach(b => { b.disabled = !n; b.textContent = 'Lưu thay đổi' + (n ? ` (${n})` : ''); });
    el.querySelectorAll('.page-heading [data-undo]').forEach(b => b.disabled = !n);
    let bar = body.querySelector('.mc-pend');
    if (!n) { if (bar) bar.remove(); return; }
    if (!bar) { body.insertAdjacentHTML('beforeend', '<div class="mc-pend" role="status"></div>'); bar = body.querySelector('.mc-pend'); }
    bar.innerHTML = `<b>${n} thay đổi chưa lưu</b><span class="mc-pend-list">${pendText(ch)}</span><span class="mc-sp"></span><button class="btn" data-undo>Hoàn tác</button><button class="btn primary" data-save>Lưu thay đổi</button>`;
    wireSave(el, body, f);
  }
  function wireSave(el, body, f) {
    const re = () => APP.SCREENS['adm-objectmenu'](el, f, { _re: 1 });
    el.querySelectorAll('[data-more]').forEach(b => b.onclick = () => { mc.showAll = !mc.showAll; refreshPending(el, body, f); });
    el.querySelectorAll('[data-undo]').forEach(b => b.onclick = () => {
      const n = pendingCount(); if (!n) return;
      UI.confirm(`Bỏ <b>${n} thay đổi chưa lưu</b> và trả cây menu về như lúc tải?`, () => { mc.draft = new Map([...mc.base.values()].map(x => [x.id, Object.assign({}, x)])); mc.showAll = false; re(); UI.toast('Đã hoàn tác – cây menu như lúc tải', 'ok'); }, { ok: 'Hoàn tác' });
    });
    el.querySelectorAll('[data-save]').forEach(b => b.onclick = () => {
      const ch = changes(); if (!ch.length) return;
      const bad = ch.map(c => mc.draft.get(c.id)).find(x => !x.name.trim()); if (bad) { UI.toast('Tên hiển thị không được để trống', 'err'); mc.sel = bad.id; re(); return; }
      const payload = ch.map(c => { const x = mc.draft.get(c.id); return { id: x.id, parentId: x.parentId, orderShow: x.orderShow, name: x.name.trim(), shortName: x.shortName.trim() || null, iconName: x.iconName || null, isActive: x.isActive }; });
      el.querySelectorAll('[data-save]').forEach(x => x.disabled = true);
      Store.act('ObjectMenu/SaveBatch', { method: 'PUT', json: payload, tables: ['ObjectMenu'], quiet: true }).then(x => {
        if (!x.ok) { el.querySelectorAll('[data-save]').forEach(y => y.disabled = false); UI.toast('Chưa lưu được – không mục nào thay đổi. ' + esc(x.message || ''), 'err'); return; }
        UI.toast(esc((x.res && x.res.responseMessage) || `Đã lưu ${payload.length} mục menu`), 'ok');
        mc.showAll = false; mc.draft = null; mc.loadedAt = 0; mc.hist.data = null;
        load().then(() => APP.reloadNav()).then(() => { if (el.isConnected && APP.current === f.id) re(); });
      });
    });
  }

  // ---------- Tab Lịch sử thay đổi ----------
  function history(body) {
    const h = mc.hist, now = new Date(), today = U.addDays(`${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`, 0);
    if (!h.to) h.to = today; if (!h.from) h.from = U.addDays(today, -30);
    const val = (c, v) => c.Field === 'IsActive' ? (v === 'True' ? 'Bật' : v === 'False' ? 'Tắt' : v || '–') : v == null || v === '' ? '–' : v;
    const draw = () => {
      if (!body.isConnected) return;
      const list = (h.data || []);
      body.innerHTML = `<div class="card panel"><div class="row-flex mb" style="gap:10px;flex-wrap:wrap;align-items:flex-end">
          <label class="mc-field">Từ ngày<input class="input" type="date" id="mhF" value="${esc(h.from)}" max="${esc(today)}"></label>
          <label class="mc-field">Đến ngày<input class="input" type="date" id="mhT" value="${esc(h.to)}" max="${esc(today)}"></label>
          <button class="btn primary" id="mhGo">Xem</button><span class="small muted">${h.busy ? 'Đang tải…' : `${list.length} lần đổi${list.length >= 500 ? ' (hiện 500 lần gần nhất – thu hẹp khoảng ngày)' : ''}`}</span></div>
        ${h.err ? `<div class="notice gap">${I('alert')}<div><b>Không tải được lịch sử</b>${esc(h.err)}</div></div>` : ''}
        <div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Lúc</th><th>Người đổi</th><th>Mục</th><th>Thay đổi (cũ → mới)</th></tr></thead><tbody>
        ${list.map(r => `<tr><td class="nowrap">${esc(U.date(r.at))} ${esc(U.time(r.at))}</td><td>${esc(r.fullName || r.userName || '–')}${r.fullName && r.userName ? `<div class="small muted">${esc(r.userName)}</div>` : ''}</td>
          <td>${esc(r.menuName || '(mục đã xóa)')}<div class="small muted mono">${esc(r.metaLink || '')}</div></td>
          <td>${r.action === 'Added' ? '<b>Thêm mục</b> · ' : ''}${(r.changes || []).map(c => `<div><span class="muted">${esc(FIELD[c.Field || c.field] || c.field)}:</span> ${r.action === 'Added' ? '' : `${esc(val({ Field: c.field }, c.old))} → `}<b>${esc(val({ Field: c.field }, c.new))}</b></div>`).join('')}</td></tr>`).join('') || `<tr><td colspan="4" class="empty">${h.busy ? 'Đang tải…' : 'Không có thay đổi menu nào trong khoảng ngày này'}</td></tr>`}
        </tbody></table></div></div>`;
      body.querySelector('#mhGo').onclick = () => { const a = body.querySelector('#mhF').value, b = body.querySelector('#mhT').value; if (!a || !b) return UI.toast('Chọn đủ Từ ngày và Đến ngày', 'err'); if (a > b) return UI.toast('Từ ngày phải trước Đến ngày', 'err'); h.from = a; h.to = b; h.data = null; fetch(); };
    };
    const fetch = () => { h.busy = true; h.err = null; draw(); Store.query('ObjectMenu/GetHistory', { fromDate: h.from, toDate: h.to }).then(x => { h.busy = false; h.data = x.ok ? (Array.isArray(x.data) ? x.data : x.list) || [] : []; h.err = x.ok ? null : x.message; draw(); }); };
    if (h.data) draw(); else fetch();
  }
})();

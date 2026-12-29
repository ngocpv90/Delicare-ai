/* KHT-3 (D-228 – anh chốt 2026-12-26; mockup docs/frontend-handoff/assets/ke-hoach-tuan): Kế hoạch tuần.
 * Danh sách: một dòng / một tuần (Tuần · Tình trạng · Việc tiếp theo · Suất · Doanh thu · FC · Lãi · nút theo vai trò), tab Tất cả / Đang lập / Chờ duyệt / Đã duyệt / Đang chạy / Đã qua.
 * Chi tiết: thanh 4 bước (xem được mọi bước; bước khóa xám + lý do). Ghép khung – KHÔNG viết lại màn cũ:
 *   Bước 1 = cả màn Thực đơn tuần (APP.SCREENS['menu-menu'] – tab Lịch tuần) · Bước 2 = cả màn Đăng ký suất tuần (APP.SCREENS['crm-order-week'])
 *   Bước 3 = tab Menu thêm theo khách của Thực đơn tuần + "Lấy menu riêng tuần trước cho tất cả khách"
 *   Bước 4 = Tổng hợp (khác biệt, cần chú ý, trình / duyệt hai cấp) · Theo khách hàng / Theo menu (tab Giá vốn & biên cũ) · Nguyên liệu (tab NL cũ) · Lịch sử duyệt.
 * KHT-FIX-1 (D-228 p → t, mockup ke-hoach-tuan-gon): phần đầu một hàng = tên màn · ‹ chọn tuần › (ô chọn: tuần gần + "Xem danh sách tuần") ·
 *   một nhãn tình trạng + hạn · nút (gồm nút của bước). Màn cũ nhận f.embed = {step, tab, lockAt, due} → KHÔNG vẽ phần trùng (tiêu đề tuần, nhãn,
 *   hạn, dải tình trạng, tab Menu thêm / Giá vốn & biên ở bước 1); mở riêng thì giữ nguyên. Thanh bước một hàng ≤ 48 px, lý do khóa ngắn + câu đầy đủ khi bấm.
 *   Địa chỉ cũ ?step=1&tab=extra → bước 3; tab=margin → bước 4 (Theo khách hàng).
 * URL giữ tuần / bước / tab / điểm giao (#/week-plan?week=…&step=…&t=…&loc=…). Link nội bộ của hai màn cũ (?week=, ?loc=, ?tab=) ở lại trong khung (móc APP.href khi đang ở màn này).
 * Máy chủ: WeekPlan/GetList · GetDetail · Submit · Recall · Decide · GetCopyAllSets · CopyAllSets. Doanh thu / lãi: máy chủ chỉ trả cho người có quyền (D-228 l). */
(function () {
  const U = UTIL, esc = U.esc, I = U.icon, SID = 'week-plan';
  const st = { tab: 'all', list: null, listBusy: false, week: null, step: null, t: 'tong', d: null, dKey: '', other: 0 };
  const LTABS = [['all', 'Tất cả'], ['lap', 'Đang lập'], ['cho', 'Chờ duyệt'], ['ok', 'Đã duyệt'], ['run', 'Đang chạy'], ['past', 'Đã qua']];
  const T4 = [['tong', 'Tổng hợp'], ['kh', 'Theo khách hàng'], ['menu', 'Theo menu'], ['nl', 'Nguyên liệu'], ['yc', 'Yêu cầu đặc biệt'], ['hist', 'Lịch sử duyệt']];
  // YCD-4 [w1]: tab Yêu cầu đặc biệt kèm số yêu cầu của tuần.
  const t4l = (k, l) => l + (k === 'yc' && st.d && st.d.specialCount ? ' ' + st.d.specialCount : '');
  const COLOR = { MENU_DRAFT: 'gray', MENU_BACK: 'red', MENU_WAIT: 'orange', PORTION: 'blue', PLAN_DRAFT: 'blue', PLAN_WAIT: 'orange', PLAN_BACK: 'red', PLAN_ADJ: 'purple', PLAN_OK: 'green', RUN: 'green', PAST: 'gray' };
  const dm = d => d ? U.date(U.day(d)).slice(0, 5) : '';
  const range = w => `${dm(w)} – ${dm(U.addDays(w, 6))}`;
  const dt = d => d ? U.dt(d) : '';
  const money = v => v === null || v === undefined ? '–' : U.num(Math.round(v));
  const pct = v => v === null || v === undefined ? '–' : (Math.round(v * 10) / 10).toLocaleString('vi-VN') + ' %';
  const iso = d => String(d || '').slice(0, 10);
  const go = q => { location.hash = baseHref(SID + (q ? '?' + q : '')); };

  // ------------------------------------------------------------ giữ link của màn cũ trong khung
  const baseHref = APP.href;
  APP.href = id => {
    if (APP.current === SID && typeof id === 'string') {
      const m = /^(menu-menu|crm-order-week)(?:\?(.*))?$/.exec(id);
      if (m) {
        const q = new URLSearchParams(m[2] || ''), w = q.get('week');
        if (!w && !q.get('loc')) return baseHref(SID);
        let step = m[1] === 'menu-menu' ? 1 : 2, t = st.t;
        // KHT-FIX-1.1: tab Menu thêm theo khách / Giá vốn & biên không còn ở bước 1 → luôn mở bước 3 / bước 4.
        if (step === 1 && q.get('tab') === 'extra') step = 3;
        if (step === 1 && q.get('tab') === 'margin') { step = 4; if (t !== 'kh' && t !== 'menu') t = 'kh'; }
        if (st.step === 4 && step === 2 && q.get('tab') === 'NL') { step = 4; t = 'nl'; }
        q.delete('week');
        const rest = q.toString();
        return baseHref(`${SID}?week=${w || st.week}&step=${step}${step === 4 ? '&t=' + t : ''}${rest ? '&' + rest : ''}`);
      }
    }
    return baseHref(id);
  };

  // ------------------------------------------------------------ danh sách
  function loadList() {
    st.listBusy = true; st.pastFull = false;
    return Store.query('WeekPlan/GetList', {}).then(x => { st.listBusy = false; if (x.ok) st.list = x.data; return x; });
  }
  // Tab Đã qua: lần đầu mở mới tính đủ số suất các tuần cũ (danh sách chính chỉ tính từ 4 tuần trước – cho nhanh); giữ số đếm các tab khác.
  function loadPast() {
    if (st.pastFull || !st.list) return Promise.resolve();
    return Store.query('WeekPlan/GetList', { Tab: 'past' }).then(x => {
      if (!x.ok || !st.list) return;
      st.pastFull = true;
      st.list.listData = st.list.listData.filter(r => r.tab !== 'past').concat(x.data.listData || [])
        .sort((a, b) => String(b.weekStart).localeCompare(String(a.weekStart)));
    });
  }

  // KHT-GO-3: số theo Kinh doanh phụ trách (Order/GetWeeks OwnerId) – không lọc thì số của Kế hoạch tuần.
  function loadOwnerWeeks() {
    const key = st.owner || ''; st.owBusy = key;
    return Store.query('Order/GetWeeks', { PageSize: 500, OwnerId: st.owner || null, BranchId: Store.ctx.branch }).then(x => {
      st.owBusy = null;
      if (!x.ok || !x.data) { st.ow = { key, map: {} }; return; }
      const map = {}; (x.data.listData || []).forEach(w => { map[iso(w.weekStart)] = w; });
      st.ow = { key, map }; if (!st.owners) st.owners = x.data.listOwner || [];
    });
  }
  function qtyOf(r) {
    const o = st.owner && st.ow && st.ow.key === st.owner ? st.ow.map[r.Id] : null;
    return o ? { portions: o.totalWeek, points: o.pointCount, confirmed: o.confirmedPoints } : { portions: r.portions, points: r.points, confirmed: r.confirmedPoints };
  }
  // Đối chiếu suất đã phục vụ (biên bản giao) với suất kế hoạch – như cột Đã giao của Đăng ký suất tuần cũ.
  function servedCell(o, plan) {
    if (!o || o.deliveredTotal === null || o.deliveredTotal === undefined) return '<span class="muted">–</span>';
    const dv = Number(o.deliveredTotal), diff = dv - Number(o.totalWeek || plan || 0);
    return `${U.num(dv)}<div class="small ${diff < 0 ? 'red-text' : 'muted'}">${diff === 0 ? 'Khớp' : (diff > 0 ? '+' : '') + U.num(diff) + ' suất'}</div>`;
  }

  function actionBtn(r) {
    const lbl = r.action === 'APPROVE' ? 'Duyệt' : r.action === 'DO' ? 'Làm tiếp' : 'Xem';
    const cls = r.action === 'APPROVE' ? 'orange' : r.action === 'DO' ? 'primary' : '';
    return `<button class="btn sm ${cls}" data-wpopen="${iso(r.weekStart)}" data-wpstep="${r.actionStep}">${lbl}</button>`;
  }

  function nextCell(r) {
    if (!r.nextWhat) return '<span class="muted">–</span>';
    return `<div><b>${esc(r.nextWho || '')}</b>${r.nextWho ? ' · ' : ''}${esc(r.nextWhat)}</div>${r.nextDue ? `<div class="small ${r.overdue ? 'red-text wp-late' : 'muted'}">Hạn ${esc(dueText(r))}${r.overdue ? ' – quá hạn' : ''}</div>` : ''}`;
  }

  // KHT-LIST-1 (anh 28/12): danh sách theo khung chung list2 như Thực đơn tuần – ô tìm, chọn Năm (một năm, mặc định năm nay) · lọc Tháng · Tình trạng, tab có số, phân trang.
  const MONTHS = ['01', '02', '03', '04', '05', '06', '07', '08', '09', '10', '11', '12'];
  const STATE_ORDER = ['MENU_DRAFT', 'MENU_BACK', 'MENU_WAIT', 'PORTION', 'PLAN_DRAFT', 'PLAN_WAIT', 'PLAN_BACK', 'PLAN_ADJ', 'PLAN_OK', 'RUN', 'PAST'];
  // Tên cố định cho ô lọc Tình trạng: đủ mọi mã trong STATE_ORDER, kể cả tình trạng chưa có tuần nào (trước đây hiện mã MENU_BACK, PLAN_WAIT…). Khớp WeekPlanService.BuildItem.
  const STATE_NAME = { MENU_DRAFT: 'Đang lập thực đơn', MENU_BACK: 'Thực đơn bị trả lại', MENU_WAIT: 'Chờ duyệt thực đơn', PORTION: 'Đang nhập suất', PLAN_DRAFT: 'Chờ trình kế hoạch', PLAN_WAIT: 'Chờ duyệt kế hoạch', PLAN_BACK: 'Kế hoạch bị trả lại', PLAN_ADJ: 'Đang điều chỉnh', PLAN_OK: 'Đã duyệt', RUN: 'Đang chạy', PAST: 'Đã qua' };
  function listView(el, f) {
    // KHT-LIST-1: quay về danh sách từ một tuần → tắt bộ gắn hàng đầu / thanh 4 bước của trang tuần (trước đây gắn lại lên danh sách – điện thoại hiện 'Tuần … NaN').
    if (el._wpmo) { el._wpmo.disconnect(); el._wpmo = null; }
    const d = st.list, money2 = d && d.canSeeMoney;
    const newBtn = Store.perm('menu-menu').add !== false && APP.menuWeekCreate ? `<button class="btn primary" id="wpNew">${I('plus')} Lập kế hoạch tuần</button>` : '';
    // KHT-GO-3 (D-228 v): Xuất Excel danh sách (cùng số với màn; lọc Kinh doanh phụ trách → số của khách người đó).
    const expBtn = Store.perm(SID).exp !== false ? `<button class="btn" id="wpExp">${I('down')} Xuất Excel</button>` : '';
    let h = APP.header(f, newBtn + expBtn, { noNote: true, noSub: true });
    if (d && !d.enabled) h += `<div class="notice warn">${I('alert')}<div>Kế hoạch tuần đang <b>tắt</b> – thực đơn và đăng ký suất chạy theo luật cũ (một cấp duyệt). Màn này chỉ để xem tình trạng.</div></div>`;
    h += '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="wpBody" class="wp-ltb"></div></div>';
    el.innerHTML = h;
    const nb = el.querySelector('#wpNew');
    if (nb) nb.onclick = () => APP.menuWeekCreate(el, APP.FN['menu-menu'], d && d.nextWeek ? iso(d.nextWeek) : null);
    const eb = el.querySelector('#wpExp');
    if (eb) eb.onclick = () => Store.download('WeekPlan/ExportList', { Year: st.year || new Date().getFullYear(), ownerId: st.owner || null });
    const body = el.querySelector('#wpBody');
    if (!d) {
      body.innerHTML = UI.listLoading('Đang tải danh sách tuần…');
      if (!st.listBusy) loadList().then(() => st.tab === 'past' ? loadPast() : null).then(() => el.isConnected && APP.current === SID && !st.week && listView(el, f));
      return;
    }
    const all = (d.listData || []).map(r => Object.assign(r, { Id: iso(r.weekStart) }));
    const sun = r => U.addDays(r.Id, 6);
    const yearNow = String(new Date().getFullYear());
    const years = [...new Set(all.flatMap(r => [r.Id.slice(0, 4), sun(r).slice(0, 4)]).concat(yearNow))].sort().reverse();
    // Năm: ô chọn MỘT năm (anh 28/12), luôn có giá trị – mặc định năm nay; tuần vắt hai năm hiện ở cả hai năm.
    if (!st.year || !years.includes(st.year)) st.year = yearNow;
    // KHT-GO-3: Kinh doanh phụ trách + Đã phục vụ (Order/GetWeeks – cùng hàm danh sách Đăng ký suất tuần cũ); tìm theo tên món (Menu/GetWeeks – Match, D-209 a).
    // KHT-FIX-2: Order/GetWeeks cần quyền xem Đơn hàng (crm-order) – vai chỉ có Kế hoạch tuần (QA, Bếp) không gọi (tránh 403), ẩn cột Đã phục vụ + ô Kinh doanh phụ trách.
    const canOrd = !!Store.perm('crm-order').access;
    if (canOrd && (!st.ow || st.ow.key !== (st.owner || '')) && st.owBusy !== (st.owner || '')) loadOwnerWeeks().then(() => { if (APP.current === SID && !st.week && el.isConnected) listView(el, f); });
    const ow = st.ow && st.ow.key === (st.owner || '') ? st.ow.map : null;
    const rows = () => all.filter(r => (r.Id.slice(0, 4) === st.year || sun(r).slice(0, 4) === st.year) && (!st.owner || !ow || ow[r.Id]));
    const ownerOpts = st.owners || [];
    const cols = [
      { k: 'wk', label: 'Tuần', text: r => `Tuần ${r.weekNo} ${range(r.Id)} ${r.weekTag || ''}`, sortv: r => r.Id,
        render: r => `<b>Tuần ${r.weekNo}</b> · ${range(r.Id)}${r.weekTag ? ` ${UI.tag(r.weekTag, r.weekTag === 'Tuần này' ? 'green' : 'blue')}` : ''}` },
      { k: 'st', label: 'Tình trạng', text: r => r.stateName || '', sortv: r => STATE_ORDER.indexOf(r.state), render: r => UI.tag(r.stateName || '', r.runUnapproved ? 'red' : COLOR[r.state] || 'gray') },
      { k: 'nx', label: 'Việc tiếp theo', text: r => `${r.nextWho || ''} ${r.nextWhat || ''}`, sortv: r => (r.nextDue || '9'), render: nextCell },
      { k: 'qty', label: 'Suất', num: true, text: () => '', sortv: r => qtyOf(r).portions || 0, render: r => { const q = qtyOf(r); return `${q.portions ? U.num(q.portions) : '–'}${q.points ? `<div class="small muted">${q.confirmed}/${q.points} điểm đã chốt</div>` : ''}`; } },
    ].concat(canOrd ? [{ k: 'dv', label: 'Đã phục vụ', num: true, text: () => '', sortv: r => (ow && ow[r.Id] && ow[r.Id].deliveredTotal) ?? -1, render: r => servedCell(ow && ow[r.Id], qtyOf(r).portions) }] : [], money2 ? [
      { k: 'rev', label: 'Doanh thu', num: true, text: () => '', sortv: r => r.revenue ?? -1, render: r => money(r.revenue) },
      { k: 'fc', label: 'FC', num: true, text: () => '', sortv: r => r.fcPct ?? -1, render: r => pct(r.fcPct) },
      { k: 'pf', label: 'Lãi sau nguyên liệu', num: true, text: () => '', sortv: r => r.profit ?? -1e18, render: r => money(r.profit) },
    ] : []);
    const tabs = LTABS.map(([k, l]) => ({ k, label: l, pred: r => k === 'all' || r.tab === k || (k === 'run' && !!r.runUnapproved), warn: k === 'cho' }));
    let tbl = null, ready = false;
    tbl = UI.table(body, {
      rows, navKey: SID, sort: 'wk', dir: -1,
      list2: { item: 'tuần', unit: 'tuần', placeholder: 'Tìm tuần, ngày, tình trạng, việc tiếp theo…', tabsEl: el.querySelector('[data-dltabs]'), tabs,
        get pre() { return `<select class="select wp-year" data-wpyear aria-label="Năm">${years.map(y => `<option value="${y}" ${y === st.year ? 'selected' : ''}>Năm ${y}</option>`).join('')}</select>${ownerOpts.length ? `<select class="select wp-year" data-wpowner aria-label="Kinh doanh phụ trách"><option value="">Mọi Kinh doanh phụ trách</option>${ownerOpts.map(o => `<option value="${o.id}" ${o.id === st.owner ? 'selected' : ''}>${esc(o.name || '')} (${o.customerCount} khách)</option>`).join('')}</select>` : ''}`; },
        filters: [{ k: 'mo', label: 'Tháng', get: r => [r.Id.slice(5, 7), sun(r).slice(5, 7)], order: MONTHS, fmt: v => 'Tháng ' + (+v) },
          { k: 'ws', label: 'Tình trạng', get: r => r.state, order: STATE_ORDER, fmt: v => STATE_NAME[v] || 'Khác' }],
        searchText: r => [U.date(r.Id), U.date(sun(r)), r.menuCode || '', r.planRequestNo || '', st.dish && st.dish.q === (tbl && tbl.state.q) ? st.dish.hit[r.Id] || '' : ''].join(' ') },
      cols,
      actions: actionBtn,
      onRow: id => { const r = all.find(x => x.Id === id); if (r) go(`week=${id}&step=${r.actionStep}`); },
      after: tb => {
        const ys = tb.querySelector('[data-wpyear]'); if (ys) ys.onchange = () => { st.year = ys.value; tbl.state.page = 1; tbl.render(); };
        const os = tb.querySelector('[data-wpowner]'); if (os) os.onchange = () => { st.owner = os.value || ''; tbl.state.page = 1; listView(el, f); };
        // Tìm theo tên món: hỏi máy chủ (Menu/GetWeeks tìm cả món trong thực đơn) khi gõ từ 2 ký tự, ghép chữ khớp vào ô tìm của dòng.
        const q = tbl ? String(tbl.state.q || '').trim() : '';
        if (tbl && q.length >= 2 && (!st.dish || st.dish.q !== tbl.state.q)) { clearTimeout(st.dishT); const qq = tbl.state.q; st.dishT = setTimeout(() => Store.query('Menu/GetWeeks', { SearchText: q, Tab: 'all', PageSize: 500 }).then(x => {
          if (!x.ok || tbl.state.q !== qq) return; const hit = {}; ((x.data && x.data.listData) || []).forEach(w => { if (w.match) hit[iso(w.weekStart)] = w.match + ' ' + q; }); st.dish = { q: qq, hit }; tbl.render(); }), 350); }
        tb.querySelectorAll('[data-wpopen]').forEach(b => b.onclick = e => { e.stopPropagation(); go(`week=${b.dataset.wpopen}&step=${b.dataset.wpstep}`); });
        const t = ready ? tbl.state.tab : st.tab;
        if (t !== st.tab) {
          st.tab = t; history.replaceState(history.state, '', baseHref(SID + (t !== 'all' ? '?tab=' + t : '')));
          if (t === 'past' && !st.pastFull) loadPast().then(() => { if (APP.current === SID && !st.week && el.isConnected) listView(el, f); });
        }
      },
    });
    // Giữ tìm / lọc / trang qua các lần vẽ lại; lần đầu: lọc năm nay.
    const keep = st.ts;
    if (keep) Object.assign(tbl.state, { q: keep.q, sort: keep.sort, dir: keep.dir, page: keep.page, size: keep.size, mf: keep.mf });
    else tbl.state.mf = {};
    tbl.state.tab = st.tab;
    st.ts = tbl.state; ready = true;
    tbl.render();
  }

  // ------------------------------------------------------------ chi tiết
  function loadDetail(force) {
    const key = st.week;
    if (!force && st.d && st.dKey === key) return Promise.resolve();
    return Store.query('WeekPlan/GetDetail', { WeekStart: key }).then(x => { if (st.week !== key) return; if (x.ok) { st.d = x.data; st.dKey = key; } else UI.toast(esc(x.message || 'Không tải được kế hoạch tuần'), 'err'); });
  }

  // ------------------------------------------------------------ KHT-FIX-1 (D-228 p, q, r): hàng đầu + thanh 4 bước – mỗi thông tin một chỗ
  const DOW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  const NAMES = ['Thực đơn tuần', 'Đăng ký suất', 'Khách hàng và món ăn', 'Duyệt kế hoạch'];
  const LOCK = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" aria-hidden="true"><rect x="5" y="11" width="14" height="9" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/></svg>';
  const dowOf = d => DOW[(new Date(U.day(d) + 'T00:00:00').getDay() + 6) % 7];
  const isoWeekNo = mon => { const t = new Date(U.addDays(mon, 3) + 'T00:00:00'), y0 = new Date(t.getFullYear() + '-01-04T00:00:00'); const m0 = U.addDays(U.day(y0.toISOString()), -((y0.getDay() + 6) % 7)); return Math.round((new Date(mon + 'T00:00:00') - new Date(m0 + 'T00:00:00')) / 6048e5) + 1; };
  // D-228 (u): hạn bước 1 là cả ngày (máy chủ báo nextDueAllDay) → "T4 03/03", không giờ; hạn khác (chốt tuần) giữ giờ "T6 05/03 20:00".
  const dueText = it => !it || !it.nextDue ? '' : `${dowOf(it.nextDue)} ${dm(it.nextDue)}${it.nextDueAllDay ? '' : ' ' + String(it.nextDue).slice(11, 16)}`;
  const curWeekNo = () => (st.d && st.d.item && st.d.item.weekNo) || isoWeekNo(st.week);

  // Một nhãn tình trạng kèm hạn; việc tiếp theo (ai, làm gì) ở chữ rê chuột.
  function stateTag() {
    const it = st.d && st.d.item; if (!it) return '<span class="tag wp-tg gray">Đang tải…</span>';
    const due = dueText(it), tip = it.nextWhat ? `Việc tiếp theo: ${it.nextWho ? it.nextWho + ' · ' : ''}${it.nextWhat}${due ? ' · hạn ' + due : ''}` : it.stateName;
    return `<span class="tag wp-tg ${it.overdue || it.runUnapproved ? 'red' : COLOR[it.state] || 'gray'}" title="${esc(tip || '')}">${esc(it.stateName || '')}${due ? ` · hạn ${esc(due)}${it.overdue ? ' – quá hạn' : ''}` : ''}</span>`;
  }
  function headHtml() {
    return `<span class="wp-hd" data-wphd><span class="wp-wk"><button type="button" class="wp-wa" data-wpweek="-7" aria-label="Tuần trước" title="Tuần trước">‹</button><button type="button" class="wp-wn" data-wppick aria-haspopup="listbox" aria-expanded="${!!st.pick}">Tuần ${curWeekNo()} · ${range(st.week)} ▾</button><button type="button" class="wp-wa" data-wpweek="7" aria-label="Tuần sau" title="Tuần sau">›</button>${st.pick ? pickHtml() : ''}</span>${stateTag()}</span>`;
  }
  // Ô chọn tuần: các tuần gần đó kèm tình trạng + Xem danh sách tuần (danh sách tải khi mở lần đầu).
  function pickHtml() {
    const rows = st.list ? (st.list.listData || []).slice().sort((a, b) => String(a.weekStart).localeCompare(String(b.weekStart))) : null;
    let near = [];
    if (rows) { let i = rows.findIndex(r => iso(r.weekStart) >= st.week); if (i < 0) i = rows.length - 1; near = rows.slice(Math.max(0, i - 3), i + 4); }
    return `<div class="wp-pop" role="listbox" aria-label="Chọn tuần">${!rows ? '<div class="small muted wp-pl">Đang tải các tuần…</div>' : near.map(r => `<button type="button" role="option" class="${iso(r.weekStart) === st.week ? 'on' : ''}" aria-selected="${iso(r.weekStart) === st.week}" data-wpgo="${iso(r.weekStart)}"><span>Tuần ${r.weekNo} · ${range(iso(r.weekStart))}</span>${UI.tag(r.stateName || '', COLOR[r.state] || 'gray')}</button>`).join('')}<button type="button" class="wp-all" data-wplist>Xem danh sách tuần</button></div>`;
  }
  function stepBar() {
    const d = st.d;
    const steps = (d && d.listStep) || NAMES.map((n, i) => ({ no: i + 1, name: n, state: 'wait' }));
    return `<nav class="wp-gs" role="tablist" aria-label="Các bước" data-wpbar>${steps.map(s => {
      const lock = s.state === 'lock', done = s.state === 'done', short = s.lockShort || s.summary || '', full = s.lockReason || s.summary || '';
      return `<a role="tab" href="${baseHref(`${SID}?week=${st.week}&step=${s.no}`)}" data-wpstepgo="${s.no}" aria-selected="${st.step === s.no}" class="${st.step === s.no ? 'on' : ''} ${lock ? 'lk' : ''} ${done ? 'ok' : ''}" title="${esc(s.name + (full ? ': ' + full : ''))}"><i>${done ? '✓' : lock ? LOCK : s.no}</i><span><b>${esc(s.name)}</b><small>${esc(short) || '&nbsp;'}</small></span></a>`;
    }).join('')}</nav>`;
  }
  // Nút của Kế hoạch tuần ở bước dùng tab màn cũ không có nút riêng (bước 3, bước 4 Theo khách / Theo menu / Nguyên liệu).
  function stepButtons() {
    const d = st.d; if (!d) return '';
    if (st.step === 3) {
      const lock = d.locks && d.locks.customerMenu;
      const pm = Store.perm('crm-order-week');
      return pm.access !== false && pm.edit !== false ? `<button class="btn primary" data-wpcopyall ${lock ? `disabled title="${esc(lock)}"` : ''}>${I('copy')} Lấy menu riêng tuần trước cho tất cả khách</button>` : '';
    }
    if (st.step === 4 && st.t === 'nl') return step4Buttons(d);
    return '';
  }
  // Lý do khóa đầy đủ của bước đang mở (D-228 r: bấm vào bước thì thấy câu đầy đủ – điện thoại không cần rê chuột).
  function lockNote() {
    const s = st.d && (st.d.listStep || []).find(x => x.no === st.step);
    if (st.step === 4 && st.d && st.d.board && !st.d.board.published) return ''; // câu của bước 4 đã nói đủ (APP.wpSum.top)
    return s && s.state === 'lock' && s.lockReason ? `<div class="notice warn wp-lock" data-wplock>${I('lock')}<div>${esc(s.lockReason)}</div></div>` : '';
  }
  // D-228 t: kế hoạch bị trả lại → lý do trả lại hiện đủ ở bước 4 (mọi tab), không phải rê chuột / mở Lịch sử duyệt.
  function backNote() {
    const d = st.d; if (!d || st.step !== 4 || d.item.state !== 'PLAN_BACK') return '';
    const h = (d.listHistory || []).find(x => x.type === 'Kế hoạch' && x.what === 'Trả lại');
    return `<div class="notice bad wp-lock" data-wpback>${I('alert')}<div><b>Kế hoạch bị trả lại</b>${h ? ` ${esc(dt(h.at))}${h.who ? ' – ' + esc(h.who) : ''}${h.note ? `: “${esc(h.note)}”` : ''}` : ''}. Sửa theo góp ý rồi trình duyệt lại.</div></div>`;
  }

  // Mockup ke-hoach-tuan (D-228 g, i): đang chờ duyệt / đang điều chỉnh báo ở mọi bước vì ảnh hưởng việc sửa; đã duyệt thì chỉ báo ở bước 4.
  function stateNote() {
    const d = st.d; if (!d || !d.item) return '';
    const it = d.item, due = it.weekLockAt ? `${String(it.weekLockAt).slice(11, 16)} ${dowOf(it.weekLockAt)} ${dm(it.weekLockAt)}` : 'hạn chốt tuần';
    const box = t => `<div class="notice info wp-lock" data-wpnote>${I('alert')}<div>${t}</div></div>`;
    if (it.state === 'PLAN_WAIT') return d.canRecall ? box('Kế hoạch đang chờ duyệt nên khóa sửa. Muốn sửa thì bấm Rút lại để sửa ở bước 4.') : '';
    if (it.state === 'PLAN_ADJ') return box(`Kế hoạch đã duyệt đang được điều chỉnh. Sửa xong thì trình duyệt lại ở bước 4. Tới ${esc(due)} chưa duyệt lại thì vẫn mua, nấu theo số hiện có và báo COO, Tổng giám đốc.`);
    if (it.state === 'PLAN_OK' && st.step === 4) return box(it.afterCutoff ? 'Đã qua hạn chốt tuần: đổi món, tăng giảm suất làm như hiện nay, không phải trình lại.' : `Trước ${esc(due)} sửa thì trình lại kế hoạch; sau đó đổi món, tăng giảm suất làm như hiện nay, không phải trình lại.`);
    return '';
  }

  // Màn cũ vẽ lại (tải xong, bấm tab…) → gắn lại hàng đầu + thanh 4 bước ngay sau tiêu đề trang (MutationObserver chạy trước khi trình duyệt vẽ – không chớp, không nhảy).
  function mount(el, f) {
    const put = () => {
      if (el.querySelector('[data-wpbar]')) return;
      const hd = el.querySelector('.page-heading');
      if (hd) {
        const t = hd.firstElementChild; t.classList.add('wp-title');
        const h1 = t.querySelector('h1'); (h1 || t).insertAdjacentHTML(h1 ? 'afterend' : 'beforeend', headHtml());
        // KHT-FIX-1.5 (AC6): màn nhúng đang tải chưa có khối nút → thêm khối rỗng giữ chỗ (CSS min-height) để hàng đầu không cao lên khi nút vẽ muộn.
        if (!hd.querySelector(':scope > .heading-actions')) hd.insertAdjacentHTML('beforeend', '<div class="heading-actions"></div>');
        const acts = hd.querySelector('.heading-actions'), extra = stepButtons();
        if (acts && extra && !acts.querySelector('[data-wpcopyall], [data-wp4]')) { delete acts.dataset.rc; acts.insertAdjacentHTML('afterbegin', extra); }
      }
      const tmp = document.createElement('div');
      tmp.innerHTML = stepBar() + lockNote() + backNote() + stateNote() + (st.step === 4 && st.d ? APP.wpSum.top(st.d) + (st.t === 'nl' ? step4Tabs() : '') : '');
      const nodes = [...tmp.children];
      if (hd) nodes.reverse().forEach(n => hd.after(n)); else nodes.reverse().forEach(n => el.prepend(n));
      bindBar(el, f);
    };
    if (el._wpmo) el._wpmo.disconnect();
    const mo = new MutationObserver(() => { if (APP.current !== SID || !el.isConnected || !st.week) { mo.disconnect(); return; } if (!el.querySelector('[data-wpbar]')) put(); });
    el._wpmo = mo;
    put();
    mo.observe(el, { childList: true, subtree: false });
  }
  // Vẽ lại riêng hàng đầu (mở / đóng ô chọn tuần, danh sách tuần tải xong) – không đụng màn nhúng.
  function redrawHead(el, f) {
    const old = el.querySelector('[data-wphd]'); if (!old) return;
    const tmp = document.createElement('span'); tmp.innerHTML = headHtml(); old.replaceWith(tmp.firstElementChild); bindBar(el, f);
  }

  // KHT-FIX-3 (D-232 d – một nguồn số): lưu món / số suất ở bước 1–3 xong thì thanh bước và nhãn tình trạng lấy lại số – không để "0 suất" cạnh bảng đã có 300.
  let savT = 0, savN = 0;
  document.addEventListener('dc:saved', () => {
    if (APP.current !== SID || !st.week || !(st.step < 4)) return;
    const n = ++savN; clearTimeout(savT);
    savT = setTimeout(() => loadDetail(true).then(() => {
      const el = document.querySelector('#content'), bar = el && el.querySelector('[data-wpbar]');
      if (n !== savN || APP.current !== SID || !bar || !(st.step < 4)) return;
      const tmp = document.createElement('div'); tmp.innerHTML = stepBar();
      const at = document.activeElement && document.activeElement.dataset ? document.activeElement.dataset.wpstepgo : null;
      bar.replaceWith(tmp.firstElementChild); redrawHead(el, APP.FN[SID]); bindBar(el, APP.FN[SID]);
      if (at) { const a = el.querySelector(`[data-wpstepgo="${at}"]`); if (a) a.focus({ preventScroll: true }); }
    }), 500);
  });

  function bindBar(el, f) {
    el.querySelectorAll('[data-wplist]').forEach(b => b.onclick = () => { st.pick = false; go(st.tab !== 'all' ? 'tab=' + st.tab : ''); });
    el.querySelectorAll('[data-wpweek]').forEach(b => b.onclick = () => { st.pick = false; go(`week=${U.addDays(st.week, Number(b.dataset.wpweek))}&step=${st.step}${st.step === 4 ? '&t=' + st.t : ''}`); });
    el.querySelectorAll('[data-wpgo]').forEach(b => b.onclick = () => { st.pick = false; if (b.dataset.wpgo === st.week) return redrawHead(el, f); go(`week=${b.dataset.wpgo}&step=${st.step}${st.step === 4 ? '&t=' + st.t : ''}`); });
    el.querySelectorAll('[data-wppick]').forEach(b => b.onclick = e => {
      e.stopPropagation(); st.pick = !st.pick; redrawHead(el, f);
      // KHT-FIX-1.5 (AC9 bàn phím): mở bằng Enter → tiêu điểm vào tuần đang chọn (cả khi danh sách tải muộn).
      const focusPick = () => { const p = el.querySelector('.wp-pop button.on') || el.querySelector('.wp-pop button'); if (p) p.focus(); };
      if (st.pick && !st.list && !st.listBusy) loadList().then(() => { if (st.pick && el.isConnected) { redrawHead(el, f); focusPick(); } });
      if (st.pick) focusPick();
    });
    el.querySelectorAll('[data-wpcopyall]').forEach(b => b.onclick = () => copyAll(el, f));
    el.querySelectorAll('[data-wpt4] [data-wpt]').forEach(b => b.onclick = () => go(t4Link(b.dataset.wpt)));
    el.querySelectorAll('[data-wp4]').forEach(b => b.onclick = () => act4(el, f, b.dataset.wp4));
    if (st.step === 4 && st.d && st.d.board) APP.wpSum.bind(el, st.d, sumCtx(el, f));
  }
  // Đóng ô chọn tuần khi bấm ra ngoài / Esc.
  document.addEventListener('click', e => { if (st.pick && APP.current === SID && !e.target.closest('.wp-wk')) { st.pick = false; const el = document.querySelector('#content'); if (el) redrawHead(el, APP.FN[SID]); } });
  document.addEventListener('keydown', e => { if (e.key === 'Escape' && st.pick && APP.current === SID) { st.pick = false; const el = document.querySelector('#content'); if (el) { redrawHead(el, APP.FN[SID]); const b = el.querySelector('[data-wppick]'); if (b) b.focus(); } } });

  function copyAll(el, f) {
    Store.query('WeekPlan/GetCopyAllSets', { WeekStart: st.week }).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không xem trước được'), 'err');
      const d = x.data, ok = d.listPoint.filter(p => p.result === 'OK');
      const table = list => `<div class="table-wrap"><table class="table"><thead><tr><th>Khách – điểm giao</th><th>Kết quả</th><th class="num">Menu</th></tr></thead><tbody>${list.map(p => `<tr><td>${esc(p.customerName || '')} – ${esc(p.locationName || '')}</td><td>${p.result === 'OK' ? UI.tag('Lấy được', 'green') : p.result === 'SKIP' ? UI.tag('Bỏ qua', 'gray') : UI.tag('Lỗi', 'red')}${p.message ? `<div class="small muted">${esc(p.message)}</div>` : ''}</td><td class="num">${p.setCount || ''}</td></tr>`).join('')}</tbody></table></div>`;
      UI.modal({ title: 'Lấy menu riêng tuần trước cho tất cả khách', size: 'lg',
        body: `<p class="small">Xem trước: <b>${ok.length}</b> điểm giao lấy được, ${d.skipCount} bỏ qua, ${d.errorCount} lỗi. Chạy lại không cộng trùng (menu đã có tuần này được bỏ qua).</p>${table(d.listPoint)}`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="wpCaOk" ${ok.length ? '' : 'disabled'}>Áp dụng ${ok.length} điểm giao</button>`,
        onMount: (m, close) => {
          const b = m.querySelector('#wpCaOk');
          b.onclick = () => { b.disabled = true; Store.act('WeekPlan/CopyAllSets', { form: { WeekStart: st.week }, tables: ['Order', 'OrderLine'] }).then(r => {
            b.disabled = false; if (!r.ok || !r.data) return; close();
            UI.toast(esc(`Đã lấy menu riêng cho ${r.data.okCount} điểm giao` + (r.data.errorCount ? ` – ${r.data.errorCount} điểm lỗi` : '')), r.data.errorCount ? 'warn' : 'ok');
            st.d = null; APP.refresh();
          }); };
        } });
    });
  }

  // ------------------------------------------------------------ bước 4 – tổng hợp
  function step4(el, f) {
    const d = st.d;
    let h = APP.header(f, step4Buttons(d), { noNote: true, noSub: true });
    h += `<div class="card panel dl-card dl-wrap dl-in"><div class="tabs dl-tabs" role="tablist">${T4.map(([k, l]) => `<button type="button" class="tab ${st.t === k ? 'active' : ''}" data-wpt="${k}">${t4l(k, l)}</button>`).join('')}<span class="wb-ok small muted">${APP.wpSum.confirmed(d)}</span></div><div class="wb-okm small muted">${APP.wpSum.confirmed(d)}</div><div id="wp4"${st.t === 'hist' || st.t === 'yc' ? ' class="wp4-pad"' : ''}></div></div>`;
    el.innerHTML = h;
    const box = el.querySelector('#wp4');
    if (st.t === 'hist') box.innerHTML = histTable(d);
    else if (st.t === 'yc') box.innerHTML = specialTab();
    else box.innerHTML = APP.wpSum.body(d, st.t);
    // YCD-4: danh sách yêu cầu đặc biệt của tuần nạp một lần (dùng cho tab và dòng «gồm … yêu cầu đặc biệt»).
    const spKey = [st.week, d.specialCount, d.specialPending, d.specialApproved].join('|');
    if (d.specialCount && st.spKey !== spKey) { st.spKey = spKey; st.sp = null;
      Store.query('MealSpecialRequest/GetList', { WeekStart: st.week }).then(r => { st.sp = r.ok ? (r.list || []) : []; if (st.d === d && el.isConnected && st.step === 4) step4(el, f); }); }
    el.querySelectorAll('[data-wpt]').forEach(b => b.onclick = () => go(t4Link(b.dataset.wpt)));
    el.querySelectorAll('[data-wp4]').forEach(b => b.onclick = () => act4(el, f, b.dataset.wp4));
  }

  const sumCtx = (el, f) => ({ go: k => go(t4Link(k)), step: n => go(`week=${st.week}&step=${n}`), redraw: () => { const y = window.scrollY; step4(el, f); mount(el, f); window.scrollTo(0, y); } });
  // Bước 4 tab Nguyên liệu dùng màn cũ: thanh tab của bước 4 gắn cùng thanh bước.
  function step4Tabs() {
    return `<div class="card panel wp-t4" data-wpt4><div class="tabs dl-tabs" role="tablist">${T4.map(([k, l]) => `<button type="button" class="tab ${st.t === k ? 'active' : ''}" data-wpt="${k}">${t4l(k, l)}</button>`).join('')}</div>${st.t === 'nl' ? NL_NOTE : ''}</div>`;
  }
  // AC6 (KHT): giải thích vì sao tiền ở tab Nguyên liệu khác «Tiền nguyên liệu» của Tổng hợp.
  const NL_NOTE = '<div class="small muted wp-nl-note">Tab này là tiền nguyên liệu <b>còn phải mua</b>: nhu cầu từ ngày mai, đã trừ tồn kho dùng được, hàng đang về và tồn an toàn, tính theo đơn giá nhà cung cấp. «Tiền nguyên liệu» ở Tổng hợp là giá vốn món theo công thức × số suất cả tuần (gồm cả ngày đã qua). Hai số chênh nhau do tồn kho / hàng đang về, ngày đã qua, hao hụt trong định mức và đơn giá mua khác giá vốn món.</div>';
  const t4Link = k => `week=${st.week}&step=4&t=${k}${k === 'nl' ? '&tab=NL' : ''}`;

  function step4Buttons(d) {
    const b = [];
    if (d.canDecide) b.push(`<button class="btn orange" data-wp4="approve">${I('check')} Duyệt kế hoạch</button>`, `<button class="btn" data-wp4="reject">Trả lại</button>`);
    if (d.canSubmit) b.push(`<button class="btn primary" data-wp4="submit">${I('msg')} ${d.item.state === 'PLAN_ADJ' || d.item.state === 'PLAN_BACK' ? 'Trình duyệt lại kế hoạch' : 'Trình duyệt toàn bộ kế hoạch'}</button>`);
    else if (!d.canDecide && d.locks && d.locks.submitPlan && Store.perm('crm-order-week').edit !== false) b.push(`<button class="btn" disabled title="${esc(d.locks.submitPlan)}">Trình duyệt kế hoạch</button>`);
    if (d.canRecall) b.push(`<button class="btn" data-wp4="recall">Rút lại để sửa</button>`);
    return b.join('');
  }

  const SP_TAG = { PENDING: ['Chờ TGĐ duyệt', 'orange'], APPROVED: ['TGĐ đã duyệt', 'green'], REJECTED: ['TGĐ không duyệt', 'red'], EXPIRED: ['Hết hạn', 'gray'], WITHDRAWN: ['Đã rút', 'gray'] };
  // YCD-4 [w1]: bảng Yêu cầu đặc biệt – mỗi dòng một yêu cầu (định lượng / menu) của một khách.
  function specialTab() {
    const d = st.d;
    if (!d.specialCount) return '<div class="muted p">Tuần này không có yêu cầu đặc biệt – mọi suất tính theo định lượng và menu chuẩn.</div>';
    if (st.sp == null) return '<div class="muted p">Đang tải…</div>';
    const can = d.canSeeMoney, rows = [];
    st.sp.forEach(c => (c.listLine || []).forEach(l => {
      const tg = SP_TAG[c.status] || [c.statusLabel || c.status, 'gray'];
      const what = l.requestType === 'PORTION'
        ? `${esc(l.dishName || '')}: ${U.num(l.standardSize)} → <b>${U.num(l.requestedSize)}</b> ${esc(l.unitName || '')}`
        : APP.aprMenuText ? APP.aprMenuText(l, dm) : esc(l.requestTypeLabel || 'Đổi menu');
      rows.push(`<tr><td><b>${esc(c.customerName || '')}</b><div class="small muted">${esc((l.listLocation || []).map(x => x.name).join(', '))}</div></td>
        <td class="kh3-in"><div><span class="small muted">${esc(l.mealName || '')}</span> ${what}${l.requestType === 'PORTION' ? `<div class="small muted">${(l.listDate || []).map(dm).join(', ')}</div>` : ''}</div></td>
        ${can ? `<td class="num">${l.costMissing ? `Chưa tính được<div class="small muted">${esc(l.costMissingText || '')}</div>` : money(l.extraCost)}</td><td class="num">${pct(c.fcBefore)} → ${pct(c.fcAfter)}</td>` : ''}
        <td>${esc(l.reason || '')}</td>
        <td>${UI.tag(tg[0], tg[1])}${l.decisionNote ? `<div class="small muted">${esc(l.decisionNote)}</div>` : ''}</td></tr>`);
    }));
    if (!rows.length) return '<div class="muted p">Không có yêu cầu đặc biệt.</div>';
    return `<div class="table-wrap"><table class="table dc-table kh3-sp"><thead><tr><th>Điểm giao</th><th>Yêu cầu</th>${can ? '<th class="num">Chi phí thêm</th><th class="num">FC trước → sau</th>' : ''}<th>Lý do</th><th>Kết quả</th></tr></thead><tbody>${rows.join('')}</tbody></table></div>`;
  }

  function histTable(d) {
    const list = d.listHistory || [];
    return list.length ? `<div class="table-wrap"><table class="table"><thead><tr><th>Thời điểm</th><th>Loại</th><th>Việc</th><th>Người</th><th>Ghi chú</th></tr></thead><tbody>${list.map(x => `<tr><td>${esc(dt(x.at))}</td><td>${esc(x.type || '')}</td><td>${esc(x.what || '')}</td><td>${esc(x.who || '')}</td><td class="small">${esc(x.note || '')}</td></tr>`).join('')}</tbody></table></div>`
      : '<div class="empty">Chưa có lần trình / duyệt nào.</div>';
  }

  function act4(el, f, a) {
    const d = st.d, done = msg => { UI.toast(esc(msg), 'ok'); st.d = null; st.list = null; loadDetail(true).then(() => APP.refresh()); };
    const warn = (d.listWarn || []).length || ((d.board && d.board.listAttention) || []).length;
    if (a === 'submit') {
      return UI.modal({ title: 'Trình duyệt kế hoạch tuần ' + range(st.week), size: 'md',
        body: `${APP.wpSum.brief(d)}${warn ? `<ul class="wp-warn">${d.listWarn.map(w => `<li>${esc(w)}</li>`).join('')}</ul><label class="check"><input type="checkbox" id="wpSeen"> ${APP.wpSum.seen(d)}</label>` : '<p class="small">Không có cảnh báo.</p>'}
          <div class="field mt"><label>Ghi chú cho COO (không bắt buộc)</label><input class="input" id="wpNote" maxlength="300"></div><p class="small muted">Duyệt hai cấp: COO → Tổng giám đốc. Trong lúc chờ duyệt, Kinh doanh không sửa kế hoạch; khách vẫn trả lời số bình thường.</p>`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="wpOk" ${warn ? 'disabled' : ''}>Trình duyệt</button>`,
        onMount: (m, close) => {
          const ok = m.querySelector('#wpOk'), ck = m.querySelector('#wpSeen'); if (ck) ck.onchange = () => { ok.disabled = !ck.checked; };
          ok.onclick = () => { ok.disabled = true; Store.act('WeekPlan/Submit', { form: { WeekStart: st.week, Note: m.querySelector('#wpNote').value || '', WarningsSeen: true } }).then(x => { ok.disabled = false; if (x.ok) { close(); done((x.res && x.res.responseMessage) || 'Đã trình duyệt'); } }); };
        } });
    }
    if (a === 'recall') return UI.confirm('Rút lại kế hoạch tuần ' + range(st.week) + ' để sửa? Yêu cầu duyệt đang chờ sẽ hủy.', () => Store.act('WeekPlan/Recall', { form: { WeekStart: st.week, Reason: 'Rút lại để sửa' } }).then(x => x.ok && done('Đã rút lại – sửa xong trình duyệt lại')));
    if (a === 'approve' || a === 'reject') {
      const appr = a === 'approve', changed = d.diffBase === 'SUBMITTED' && (d.listDiff || []).length;
      return UI.modal({ title: (appr ? 'Duyệt' : 'Trả lại') + ' kế hoạch tuần ' + range(st.week), size: appr && changed ? 'lg' : 'md',
        body: `${appr ? APP.wpSum.brief(d) : ''}${appr && changed ? `<div class="notice warn">${I('alert')}<div>Số liệu đã đổi ${changed} chỗ từ lúc trình – xem trước khi duyệt.</div></div>${APP.wpSum.diffRows(d.listDiff)}${APP.wpSum.diffLine(d)}<label class="check mt"><input type="checkbox" id="wpChg"> Tôi đã xem các thay đổi</label>` : ''}
          ${appr && warn ? `<ul class="wp-warn mt">${d.listWarn.map(w => `<li>${esc(w)}</li>`).join('')}</ul><label class="check"><input type="checkbox" id="wpSeen"> ${APP.wpSum.seen(d)}</label>` : ''}
          <div class="field mt"><label>${appr ? 'Ghi chú (không bắt buộc)' : 'Lý do trả lại (bắt buộc)'}</label><input class="input" id="wpNote" maxlength="300"></div>`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn ${appr ? 'orange' : 'red'}" id="wpOk">${appr ? 'Duyệt' : 'Trả lại'}</button>`,
        onMount: (m, close) => {
          const ok = m.querySelector('#wpOk'), c1 = m.querySelector('#wpChg'), c2 = m.querySelector('#wpSeen');
          const upd = () => { ok.disabled = !!((c1 && !c1.checked) || (c2 && !c2.checked)); }; [c1, c2].forEach(c => c && (c.onchange = upd)); upd();
          ok.onclick = () => {
            const note = (m.querySelector('#wpNote').value || '').trim();
            if (!appr && note.length < 3) return UI.toast('Nhập lý do trả lại', 'err');
            ok.disabled = true;
            Store.act('WeekPlan/Decide', { form: { WeekStart: st.week, Approve: appr, Note: note, ChangesSeen: !!(c1 && c1.checked), WarningsSeen: !!(c2 ? c2.checked : true) } })
              .then(x => { ok.disabled = false; if (x.ok) { close(); done(appr ? 'Đã duyệt kế hoạch tuần' : 'Đã trả lại kế hoạch'); } });
          };
        } });
    }
  }

  // ------------------------------------------------------------ nhúng màn cũ
  // KHT-FIX-1 (D-228 p): màn cũ nhận cờ embed = { step, tab } → KHÔNG vẽ phần đầu trang riêng (‹ Danh sách, ‹ › tuần, trạng thái, dải duyệt, hạn, ô chỉ số lớn);
  // tab: màn cũ chỉ hiện đúng tab đó (bước 3 = Menu thêm theo khách, bước 4 = Giá vốn & biên / Nguyên liệu), không thanh tab, không nút riêng.
  function embed(el, f, code, params, tab) {
    const fn = APP.SCREENS[code], meta = APP.FN[code];
    if (!fn || !meta || Store.perm(code).access === false) {
      el.innerHTML = APP.header(f, '', { noNote: true, noSub: true });
      mount(el, f);
      const acts = el.querySelector('.heading-actions'); if (acts) acts.classList.add('none'); // không có nút nào → không giữ chỗ
      el.insertAdjacentHTML('beforeend', `<div class="notice">${I('shield')}<div>Bạn chỉ xem được tình trạng bước này (chưa có quyền màn ${esc(meta ? meta.name : code)}).</div></div>`);
      return;
    }
    fn(el, Object.assign({}, meta, { name: f.name, grp: f.grp, embed: { step: st.step, tab: tab || null, lockAt: st.d && st.d.item ? st.d.item.weekLockAt : null, due: st.d && st.d.item ? st.d.item.nextDue : null } }), params);
    mount(el, f);
  }

  // Bước 1, 3, Theo khách / Theo menu của bước 4 dùng tab của Thực đơn tuần (đọc ?tab= trong đường dẫn) → đặt đúng tab trước khi vẽ.
  function ensureTab(tab) {
    const qs = new URLSearchParams((location.hash.split('?')[1]) || '');
    if (qs.get('tab') === tab) return;
    qs.set('tab', tab);
    try { history.replaceState(history.state, '', baseHref(SID + '?' + qs.toString())); } catch (_) { }
  }

  // KHT-LIST-1: rời sang màn khác → lần vào lại từ menu lọc về mặc định (năm nay), kể cả khi lần trước đang mở một tuần.
  window.addEventListener('hashchange', () => { if (!new RegExp('/' + SID + '(\\?|$)').test(location.hash)) st.left = true; });
  APP.register(SID, (el, f, params) => {
    params = params || {};
    const left = st.left; st.left = false;
    if (!Store.isLive) { el.innerHTML = APP.header(f, '', { noNote: true }) + `<div class="notice gap">${I('alert')}<div>Kế hoạch tuần dùng dữ liệu API.</div></div>`; return; }
    if (!/^\d{4}-\d{2}-\d{2}$/.test(params.week || '')) {
      // Vào màn từ menu / nơi khác → lọc về mặc định (năm nay); quay lại từ một tuần → giữ năm, tháng, tìm, trang.
      if (!st.week || left) { st.ts = null; st.year = null; }
      st.week = null; st.step = null;
      if (LTABS.some(t => t[0] === params.tab)) st.tab = params.tab;
      return listView(el, f);
    }
    const w = U.addDays(params.week, -((new Date(params.week + 'T00:00:00').getDay() + 6) % 7));
    if (w !== st.week) { st.week = w; st.d = null; st.other = 0; st.pick = false; }
    // KHT-ALL U20: sang bước khác → tải lại chi tiết (sửa suất ở bước 2 xong, bước 4 phải thấy ngay Đang điều chỉnh + bảng so sánh).
    else if (st.d && st.step && Number(params.step) && Number(params.step) !== st.step) st.d = null;
    // KHT-FIX-1.1: địa chỉ cũ tới tab Menu thêm theo khách / Giá vốn & biên của bước 1 → bước 3 / bước 4 (hai tab này không còn ở bước 1).
    if (Number(params.step) === 1 && (params.tab === 'extra' || params.tab === 'margin')) {
      history.replaceState(history.state, '', baseHref(`${SID}?week=${w}&step=${params.tab === 'extra' ? 3 : '4&t=kh'}`));
      params = Object.assign({}, params, params.tab === 'extra' ? { step: '3' } : { step: '4', t: 'kh' }); delete params.tab;
    }
    if (!st.d) {
      // Khung chờ cùng chỗ với lúc vẽ xong (hàng đầu + thanh 4 bước) – không nhảy chỗ khi dữ liệu về.
      st.step = Number(params.step) || st.step || 1;
      el.innerHTML = APP.header(f, '', { noNote: true, noSub: true }) + '<div class="card panel muted small">Đang tải…</div>';
      mount(el, f);
      return loadDetail().then(() => {
        // KHT-FIX-3 (D-232 k): tuần Nháp kiểu cũ → chuyển sang nhiều lựa chọn (giữ món, suất) trước khi vẽ bước nào; mỗi tuần chỉ thử một lần.
        if (st.week !== w || !st.d || !st.d.needConvert || st.conv === w || !APP.menuWeekConvert) return null;
        st.conv = w; return APP.menuWeekConvert(st.d.item.menuId).then(x => (x ? loadDetail(true) : null));
      }).then(() => { if (APP.current === SID && st.week === w && el.isConnected) APP.SCREENS[SID](el, f, params); });
    }
    // Mỗi vai trò mở thẳng bước của mình (D-228 – Việc của tôi, Phê duyệt, thông báo cũng truyền ?step=).
    st.step = Number(params.step) || st.d.item.actionStep || st.d.item.step || 1;
    if (st.step === 4) st.t = T4.some(t => t[0] === params.t) ? params.t : 'tong';
    if (st.step === 1) { if (!params.tab || !['grid', 'chg', 'hist'].includes(params.tab)) ensureTab('grid'); return embed(el, f, 'menu-menu', {}); }
    if (st.step === 2) return embed(el, f, 'crm-order-week', { week: st.week, loc: params.loc, tab: params.tab || 'ALL' });
    // YCD-2 (D-230 u): bước 3 = lưới Khách hàng và món ăn (week-plan-kh.js) – thay bảng chỉ xem Menu thêm theo khách.
    if (st.step === 3 && Store.perm('crm-order-week').access === false) return embed(el, f, 'crm-order-week', params, '');
    if (st.step === 3) return APP.wpStep3(el, f, { week: st.week, d: st.d, mount, reload: () => { st.d = null; APP.refresh(); } });
    if (st.t === 'nl') return embed(el, f, 'crm-order-week', { week: st.week, tab: 'NL' }, 'NL');
    step4(el, f);
    mount(el, f);
  });
})();

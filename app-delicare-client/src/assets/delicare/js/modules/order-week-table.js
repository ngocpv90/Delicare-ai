/* MKT-4 (D-227 k, l, m) – Đơn hàng theo ngày, chế độ Tuần: một API cả tuần (Order/GetWeekMeals – món dùng chung hàm "món sau đổi" của kế hoạch sản xuất).
 * 3 tab: Bữa và món · Theo món · Theo khách hàng; 4 ô chỉ số; lọc (tìm, tuần ‹ ›, bữa, khách) + "Hiển thị" (Chỉ menu khác mặc định · Gồm suất chưa xác nhận · Hiện đủ món – nhớ trên máy);
 * bấm số suất → khách / điểm giao của ô; bấm tên ngày → chi tiết ngày; Excel 3 trang (Order/ExportWeekMeals), in A3 ngang. Chỉ xem – không có thành tiền.
 * Địa chỉ giữ chế độ / tuần / tab: #/crm-order?mode=week&week=yyyy-MM-dd&tab=bua|mon|kh. Mô phỏng: docs/frontend-handoff/assets/doi-menu-va-don-tuan. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const DOW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  const TABS = [['bua', 'Bữa và món'], ['mon', 'Theo món'], ['kh', 'Theo khách hàng']];
  const SHOW_KEY = 'dc.orderWeek.show';
  const mondayOf = iso => { const d = new Date(iso + 'T00:00'), wd = d.getDay(); return U.addDays(iso, wd === 0 ? -6 : 1 - wd); };
  const dm = d => U.date(U.day(d)).slice(0, 5);
  const isoWeek = ymd => { const d = new Date(ymd + 'T00:00'); d.setDate(d.getDate() + 3 - ((d.getDay() + 6) % 7)); const y = new Date(d.getFullYear(), 0, 4); return 1 + Math.round(((d - y) / 864e5 - 3 + ((y.getDay() + 6) % 7)) / 7); };
  const ot = { week: '', tab: 'bua', q: '', cus: '', meal: '', data: null, key: '', mob: 0, show: null, op: false, wo: false, el: null, f: null };
  // MKT-FIX-1.1 (D-227 o): hộp chọn tuần / hộp Hiển thị – Esc hoặc bấm ra ngoài thì đóng (gắn một lần cho cả màn).
  let docWired = false;
  function wireDoc() {
    if (docWired) return; docWired = true;
    document.addEventListener('click', e => {
      if (!ot.el || !ot.el.isConnected || !e.target.isConnected) return;
      let ch = false;
      if (ot.wo && !e.target.closest('.otw-wk')) { ot.wo = false; ch = true; }
      if (ot.op && !e.target.closest('.otw-opw')) { ot.op = false; ch = true; }
      if (ch) tool(ot.el, ot.f);
    });
    document.addEventListener('keydown', e => {
      if (e.key !== 'Escape' || !ot.el || !ot.el.isConnected) return;
      const id = ot.wo ? '#otWk' : ot.op ? '#otOp' : null; if (!id) return;
      ot.wo = false; ot.op = false; tool(ot.el, ot.f); const b = ot.el.querySelector(id); if (b) b.focus();
    });
  }
  const loadShow = () => { try { const v = JSON.parse(localStorage.getItem(SHOW_KEY) || 'null'); if (v && typeof v === 'object') return { only: !!v.only, sug: v.sug !== false, dish: v.dish !== false }; } catch (_) { } return { only: false, sug: true, dish: true }; };
  const saveShow = () => { try { localStorage.setItem(SHOW_KEY, JSON.stringify(ot.show)); } catch (_) { } };
  const href = () => APP.href(`crm-order?mode=week&week=${ot.week}${ot.tab !== 'bua' ? '&tab=' + ot.tab : ''}`);
  const setUrl = () => { try { history.replaceState(history.state, '', href()); } catch (_) { } };
  const num = v => Number(v) ? U.num(v) : '<span class="muted">–</span>';
  const menuName = x => x.name ? esc(String(x.name)) : (x.listDish || []).length ? esc(x.listDish.slice(0, 3).join(' · ')) : 'Thực đơn tuần';
  const shortName = x => x.name ? esc(String(x.name).replace(/^Menu\s+/i, '')) : (x.listDish || []).length ? esc(x.listDish[0]) : 'Thực đơn tuần';

  APP.orderWeekTable = function (el, f) {
    const hp = Object.fromEntries(new URLSearchParams(location.hash.split('?')[1] || ''));
    const wk = /^\d{4}-\d{2}-\d{2}$/.test(hp.week || '') ? mondayOf(hp.week) : mondayOf(Store.ctx.date);
    if (wk !== ot.week) { ot.week = wk; ot.data = null; ot.key = ''; }
    ot.tab = TABS.some(t => t[0] === hp.tab) ? hp.tab : 'bua';
    if (!ot.show) ot.show = loadShow();
    ot.el = el; ot.f = f; ot.wo = false; ot.op = false; wireDoc();
    const perm = Store.perm(f.id);
    el.innerHTML = APP.header(f, `<button class="btn" id="otWeek">Mở Đăng ký suất tuần</button><button class="btn" id="otXls" ${perm.exp === false ? 'disabled title="Tài khoản không có quyền Xuất"' : ''}>${I('export')} Xuất Excel</button><button class="btn" id="otPrint">${I('down')} In bảng tuần</button>`, { noNote: true, noSub: true })
      + `<div id="otKpi"></div><div class="card panel dl-card dl-in otw-card"><div class="tabs dl-tabs" id="otTabs" role="tablist"></div><div id="otTool"></div><div id="otBody"><div class="muted small ow4-pad">Đang tải…</div></div></div>`;
    const h1 = el.querySelector('.page-heading h1');
    if (h1) h1.insertAdjacentHTML('beforeend', `<span class="od-mode" role="group" aria-label="Chế độ xem"><button type="button" class="btn sm" data-odm="day" aria-pressed="false">Ngày</button><button type="button" class="btn sm on" data-odm="week" aria-pressed="true">Tuần</button></span>`);
    el.querySelectorAll('[data-odm="day"]').forEach(b => b.onclick = () => { location.hash = APP.href('crm-order?date=' + (Store.ctx.date >= ot.week && Store.ctx.date <= U.addDays(ot.week, 6) ? Store.ctx.date : ot.week)); });
    el.querySelector('#otWeek').onclick = () => APP.go('crm-order-week?week=' + ot.week);
    el.querySelector('#otXls').onclick = () => Store.download('Order/ExportWeekMeals', params());
    el.querySelector('#otPrint').onclick = () => printWeek();
    tool(el, f);
    load(el, f);
  };

  const params = () => ({ WeekStart: ot.week, CustomerId: ot.cus || null, MealType: ot.meal || null, Search: ot.q || null, OnlyExtra: ot.show.only, WithUnconfirmed: ot.show.sug, BranchId: Store.ctx.branch || null });
  function load(el, f) {
    const p = params(), key = JSON.stringify(p);
    if (ot.key === key && ot.data) return draw(el, f);
    ot.key = key;
    const body = el.querySelector('#otBody'); if (body && !ot.data) body.innerHTML = '<div class="muted small ow4-pad">Đang tải…</div>';
    Store.query('Order/GetWeekMeals', p).then(x => {
      if (ot.key !== key || !el.isConnected) return;
      if (!x.ok || !x.data) { const b = el.querySelector('#otBody'); if (b) b.innerHTML = `<div class="notice warn">${I('alert')}<div>${esc(x.message || 'Không tải được bảng tuần')}</div></div>`; return; }
      ot.data = x.data; draw(el, f);
    });
  }
  function tool(el, f) {
    const box = el.querySelector('#otTool'); if (!box) return;
    const d = ot.data || {}, sh = ot.show, n = (sh.only ? 1 : 0) + (sh.sug ? 1 : 0) + (ot.tab === 'bua' && sh.dish ? 1 : 0);
    const cus = (d.listCustomerOption || []), meals = (d.listMealType || []);
    box.innerHTML = `<div class="dl-toolbar otw-tool"><input class="input" id="otQ" placeholder="Tìm khách, điểm giao…" aria-label="Tìm khách, điểm giao" value="${esc(ot.q)}">
      <span class="otw-wk"><button class="btn icon" id="otPrev" aria-label="Tuần trước" title="Tuần trước">‹</button><button type="button" class="btn otw-wkb" id="otWk" aria-haspopup="dialog" aria-expanded="${ot.wo}" title="Chọn tuần bất kỳ"><span class="wk">Tuần ${isoWeek(ot.week)} · ${dm(ot.week)} – ${dm(U.addDays(ot.week, 6))}</span> ▾</button><button class="btn icon" id="otNext" aria-label="Tuần sau" title="Tuần sau">›</button>${ot.wo ? '<div class="otw-wkp" id="otWkp" role="dialog" aria-label="Chọn tuần"></div>' : ''}</span>
      <select class="select" id="otMeal" aria-label="Lọc bữa"><option value="">Mọi bữa</option>${meals.map(m => `<option value="${esc(m.code)}" ${ot.meal === m.code ? 'selected' : ''}>${esc(m.name || m.code)}</option>`).join('')}${ot.meal && !meals.some(m => m.code === ot.meal) ? `<option value="${esc(ot.meal)}" selected>${esc(ot.meal)}</option>` : ''}</select>
      <select class="select" id="otCus" aria-label="Lọc khách hàng" title="${esc((cus.find(c => c.customerId === ot.cus) || {}).name || 'Mọi khách hàng')}"><option value="">Mọi khách hàng</option>${cus.map(c => `<option value="${c.customerId}" ${ot.cus === c.customerId ? 'selected' : ''} title="${esc(c.name || '')}">${esc(c.name || '')}</option>`).join('')}</select>
      <span class="otw-opw"><button type="button" class="btn" id="otOp" aria-haspopup="true" aria-expanded="${ot.op}">Hiển thị <span class="tag ok">${n}</span> ▾</button>${ot.op ? `<div class="otw-opp" role="group" aria-label="Tùy chọn hiển thị">
        <label><input type="checkbox" id="otOnly" ${sh.only ? 'checked' : ''}><span>Chỉ menu khác mặc định<small>Ẩn suất ăn menu mặc định</small></span></label>
        <label><input type="checkbox" id="otSug" ${sh.sug ? 'checked' : ''}><span>Gồm suất chưa xác nhận<small>Bỏ tích để xem số đã xác nhận trở đi</small></span></label>
        ${ot.tab === 'bua' ? `<label><input type="checkbox" id="otDish" ${sh.dish ? 'checked' : ''}><span>Hiện đủ món<small>Bỏ tích chỉ còn tên menu</small></span></label>` : ''}
        <div class="otw-opf"><button type="button" class="btn sm" id="otOpR">Về mặc định</button><button type="button" class="btn sm primary" id="otOpX">Xong</button></div></div>` : ''}</span></div>
      <div class="otw-chip" role="group" aria-label="Chọn ngày">${DOW.map((x, i) => `<button type="button" class="${ot.mob === i ? 'on' : ''}" data-otmob="${i}">${x}<br>${dm(U.addDays(ot.week, i))}</button>`).join('')}</div>`;
    const g = s => box.querySelector(s);
    let tm = null;
    g('#otQ').oninput = e => { clearTimeout(tm); tm = setTimeout(() => { ot.q = e.target.value.trim(); load(el, f); }, 400); };
    g('#otPrev').onclick = () => goWeek(el, f, U.addDays(ot.week, -7));
    g('#otNext').onclick = () => goWeek(el, f, U.addDays(ot.week, 7));
    g('#otMeal').onchange = e => { ot.meal = e.target.value; load(el, f); };
    g('#otCus').onchange = e => { ot.cus = e.target.value; load(el, f); };
    g('#otOp').onclick = () => { ot.wo = false; ot.op = !ot.op; tool(el, f); };
    g('#otWk').onclick = () => { ot.op = false; ot.wo = !ot.wo; tool(el, f); const b = el.querySelector(ot.wo ? '#otWkp button.sel, #otWkp button' : '#otWk'); if (b) b.focus(); };
    if (ot.wo) UI.weekPick(g('#otWkp'), { allowPast: true, thisWeek: true, start: ot.week, pick: ot.week, legend: '',
      onChange: p => { if (!p) return; ot.wo = false; goWeek(el, f, p); const b = el.querySelector('#otWk'); if (b) b.focus(); } });
    // Hộp rộng 520 px: nhóm tuần nằm giữa thanh lọc (máy tính bảng) → dịch sang trái cho khỏi lòi mép phải màn.
    const wp = g('#otWkp'); if (wp) { const r = wp.getBoundingClientRect(), over = r.right - (window.innerWidth - 12); if (over > 0) wp.style.left = -Math.min(over, Math.max(r.left - 12, 0)) + 'px'; }
    const opt = (id, k, reload) => { const c = g(id); if (c) c.onchange = () => { ot.show[k] = c.checked; saveShow(); tool(el, f); if (reload) load(el, f); else draw(el, f); }; };
    opt('#otOnly', 'only', 1); opt('#otSug', 'sug', 1); opt('#otDish', 'dish', 0);
    if (g('#otOpR')) g('#otOpR').onclick = () => { const re = ot.show.only || !ot.show.sug; ot.show = { only: false, sug: true, dish: true }; saveShow(); tool(el, f); if (re) load(el, f); else draw(el, f); };
    if (g('#otOpX')) g('#otOpX').onclick = () => { ot.op = false; tool(el, f); };
    box.querySelectorAll('[data-otmob]').forEach(b => b.onclick = () => { ot.mob = +b.dataset.otmob; tool(el, f); const w = el.querySelector('.otw-wrap'); if (w) w.className = 'table-wrap otw-wrap m' + ot.mob; });
  }
  function goWeek(el, f, wk) { ot.week = wk; ot.data = null; ot.key = ''; setUrl(); tool(el, f); load(el, f); }

  function draw(el, f) {
    const d = ot.data; if (!d) return;
    // 4 ô chỉ số (D-227 k): tổng suất · khách · điểm giao · bữa có suất nhưng chưa có món · suất chưa xác nhận.
    el.querySelector('#otKpi').innerHTML = UI.kpis([
      UI.kpi(ot.show.only ? 'Suất ăn menu khác' : 'Tổng suất tuần', U.num(d.totalPortions), ot.show.only ? 'không tính menu mặc định' : [d.previousWeekTotal != null ? `tuần trước ${U.num(d.previousWeekTotal)}` : '', Number(d.extraOrderPortions) ? `gồm ${U.num(d.extraOrderPortions)} phát sinh` : (ot.show.sug ? '' : 'chỉ suất đã xác nhận')].filter(Boolean).join(' · ')),
      UI.kpi('Khách · điểm giao', `${U.num(d.customerCount)} · ${U.num(d.pointCount)}`, 'có trong bảng đang lọc'),
      UI.kpi('Bữa có suất nhưng chưa có món', U.num(d.noDishMeals) + ' bữa', d.noDishMeals ? esc(d.noDishText || '') + ' · ' + U.num(d.noDishPortions) + ' suất' : 'đủ món', 'alert', d.noDishMeals ? 'red' : 'gray'),
      UI.kpi('Suất chưa xác nhận', U.num(d.unconfirmedPortions), `${U.num(d.unconfirmedPoints)} điểm giao${ot.show.sug ? '' : ' · đang ẩn khỏi bảng'}`),
    ]);
    el.querySelector('#otTabs').innerHTML = TABS.map(([k, t]) => `<button type="button" class="tab ${ot.tab === k ? 'active' : ''}" data-ott="${k}" role="tab" aria-selected="${ot.tab === k}">${t}</button>`).join('');
    el.querySelectorAll('[data-ott]').forEach(b => b.onclick = () => { ot.tab = b.dataset.ott; setUrl(); tool(el, f); draw(el, f); });
    tool(el, f);
    const days = d.listDate.map(U.day);
    const th = days.map((k, i) => `<th data-d="${i}"><a href="javascript:void 0" data-otday="${k}" title="Mở chi tiết ngày ${dm(k)}">${DOW[i]} ${dm(k)}</a>${(d.listDayLocked || [])[i] != null ? `<div class="otw-ds${d.listDayLocked[i] ? ' x' : ''}">${d.listDayLocked[i] ? 'Đã chốt' : 'Còn sửa được'}</div>` : ''}</th>`).join('');
    const body = ot.tab === 'mon' ? tabDish(d, th) : ot.tab === 'kh' ? tabCus(d, th) : tabMeal(d, th);
    const box = el.querySelector('#otBody');
    box.innerHTML = `<div class="table-wrap otw-wrap m${ot.mob}">${body}</div><div class="otw-leg small muted"><span><span class="otw-mn">Vạch xanh</span> menu mặc định của thực đơn tuần</span><span><span class="otw-mn x">Vạch cam</span> menu khác do khách chọn</span><span><span class="otw-bad">Đỏ</span> có suất nhưng chưa có món</span><span>Bấm số suất: xem khách, điểm giao · Bấm tên ngày: mở chi tiết ngày</span></div>`;
    box.querySelectorAll('[data-otday]').forEach(a => a.onclick = () => { location.hash = APP.href('crm-order?date=' + a.dataset.otday); });
    box.querySelectorAll('[data-otc]').forEach(b => b.onclick = () => { const [m, i] = b.dataset.otc.split('|'); cellDetail(m, +i); });
  }
  const empty = (n) => `<tr><td colspan="${n}" class="empty">Tuần này không có suất nào khớp bộ lọc.</td></tr>`;
  function tabMeal(d, th) {
    const rows = d.listMeal.map(m => `<tr><td class="l"><b>${esc(m.mealName || m.mealType)}</b></td>${m.listDay.map((x, i) => {
      if (x.noServe && !Number(x.total)) return `<td data-d="${i}"><span class="tag gray">Không phục vụ</span></td>`;
      if (!Number(x.total)) return `<td data-d="${i}"><span class="muted">–</span></td>`;
      const menus = x.listMenu || [];
      return `<td data-d="${i}" class="${x.noDish ? 'otw-nd' : ''}"><button type="button" class="otw-cl" data-otc="${esc(m.mealType)}|${i}" title="Xem khách và điểm giao"><span class="q">${U.num(x.total)}</span> <small>suất</small></button>`
        + (Number(x.extraOrder) ? `<div class="otw-ex">gồm ${U.num(x.extraOrder)} phát sinh</div>` : '')
        + (x.noDish ? `<div class="otw-bad">Chưa có món · ${U.num(x.noDishQuantity)} suất</div>` : '')
        + menus.slice(0, 3).map(y => `<div class="otw-mn ${y.isDefault ? '' : 'x'}"><div class="n" title="${menuName(y)} · ${U.num(y.quantity)} suất"><b>${menuName(y)}</b> · ${U.num(y.quantity)}</div>${ot.show.dish && y.name && (y.listDish || []).length ? `<div class="d">${y.listDish.map((z, j) => j ? esc(z) : `<em>${esc(z)}</em>`).join(' · ')}</div>` : ''}</div>`).join('')
        + (menus.length > 3 ? `<button type="button" class="otw-cl otw-more" data-otc="${esc(m.mealType)}|${i}">+${menus.length - 3} menu khác · ${U.num(menus.slice(3).reduce((a, y) => a + Number(y.quantity), 0))} suất</button>` : '') + '</td>';
    }).join('')}<td class="num"><b>${U.num(m.total)}</b></td></tr>`).join('');
    const tot = i => d.listMeal.reduce((a, m) => a + Number(m.listDay[i].total || 0), 0);
    return `<table class="table otw-t"><colgroup><col class="a">${d.listDate.map(() => '<col>').join('')}<col class="t"></colgroup><thead><tr><th class="l">Bữa</th>${th}<th class="num">Cả tuần</th></tr></thead><tbody>${rows || empty(9)}</tbody>`
      + `<tfoot><tr><td class="l">Tổng suất</td>${d.listDate.map((_, i) => `<td data-d="${i}">${num(tot(i))}</td>`).join('')}<td class="num">${U.num(d.totalPortions)}</td></tr></tfoot></table>`;
  }
  function tabDish(d, th) {
    const rows = d.listDishGroup.map(g => `<tr class="otw-gr"><td class="l">${esc(g.name || '')} <span class="small muted">· ${g.listDish.length} món</span></td>${d.listDate.map((_, i) => `<td data-d="${i}"></td>`).join('')}<td></td></tr>`
      + g.listDish.map(x => `<tr><td class="l">${esc(x.name || '')}</td>${x.listQuantity.map((v, i) => `<td class="num" data-d="${i}">${num(v)}</td>`).join('')}<td class="num"><b>${U.num(x.total)}</b></td></tr>`).join('')).join('');
    return `<table class="table otw-t"><colgroup><col class="a2">${d.listDate.map(() => '<col>').join('')}<col class="t"></colgroup><thead><tr><th class="l">Món ăn</th>${th}<th class="num">Cả tuần</th></tr></thead><tbody>${rows || empty(9)}</tbody></table>`
      + '<div class="small muted ow4-pad">Số phần món = số suất × số phần món của suất, sau đổi món / đổi menu đã duyệt – cùng cách tính của kế hoạch sản xuất.</div>';
  }
  function tabCus(d, th) {
    const rows = d.listCustomer.map(c => `<tr class="otw-cu"><td class="l"><b>${esc(c.name || '')}</b> <span class="small muted">· ${c.listPoint.length} điểm</span></td>${c.listQuantity.map((v, i) => `<td data-d="${i}">${num(v)}</td>`).join('')}<td class="num"><b>${U.num(c.total)}</b></td></tr>`
      + c.listPoint.map(p => p.listMeal.map((m, mi) => `<tr><td class="l">${mi ? '' : `<b class="otw-pt">${esc(p.name || '')}</b>${p.unconfirmed ? ' <span class="tag warn">Chưa xác nhận</span>' : ''}<br>`}<span class="small muted">${esc(m.mealName || m.mealType)}</span></td>${m.listCell.map((x, i) => {
        if (!Number(x.quantity)) return `<td data-d="${i}"><span class="muted">–</span></td>`;
        const menus = (x.listMenu || []).filter(y => !y.isDefault || x.listMenu.length > 1);
        return `<td data-d="${i}" class="${x.noDish ? 'otw-nd' : ''}"><b class="${x.unconfirmed ? 'otw-sug' : ''}">${U.num(x.quantity)}</b>${x.noDish ? '<div class="otw-bad">Chưa có món</div>' : ''}${menus.map(y => `<div class="${y.isDefault ? 'small muted' : 'otw-nx'}">${shortName(y)}${(x.listMenu || []).length > 1 ? ' ' + U.num(y.quantity) : ''}</div>`).join('')}${Number(x.extraOrder) ? `<div class="otw-ex">+${U.num(x.extraOrder)} phát sinh</div>` : ''}</td>`;
      }).join('')}<td class="num">${U.num(m.total)}</td></tr>`).join('')).join('')).join('');
    return `<table class="table otw-t"><colgroup><col class="a2">${d.listDate.map(() => '<col>').join('')}<col class="t"></colgroup><thead><tr><th class="l">Khách hàng / điểm giao</th>${th}<th class="num">Cả tuần</th></tr></thead><tbody>${rows || empty(9)}</tbody></table>`;
  }
  // Bấm số suất của bữa × ngày → khách / điểm giao / menu của ô (lấy từ dữ liệu tab Theo khách hàng – không gọi thêm API).
  function cellDetail(meal, i) {
    const d = ot.data, mm = d.listMeal.find(m => m.mealType === meal); if (!mm) return;
    const x = mm.listDay[i], day = U.day(d.listDate[i]);
    const rows = [];
    d.listCustomer.forEach(c => c.listPoint.forEach(p => p.listMeal.filter(m => m.mealType === meal).forEach(m => { const cl = m.listCell[i]; if (!Number(cl.quantity)) return; const ms = cl.listMenu.length ? cl.listMenu : [{ name: null, quantity: cl.quantity, isDefault: true, noDish: true }]; ms.forEach((y, j) => rows.push(`<tr><td>${j ? '' : esc(c.name || '') + ' · ' + esc(p.name || '')}${!j && cl.unconfirmed ? ' <span class="tag warn">Chưa xác nhận</span>' : ''}</td><td>${cl.noDish && !cl.listMenu.length ? '<span class="otw-bad">Chưa có món</span>' : `<span class="${y.isDefault ? '' : 'otw-nx'}">${menuName(y)}</span>`}</td><td class="num">${U.num(y.quantity)}</td></tr>`)); })));
    UI.modal({ title: `${esc(mm.mealName || meal)} ${DOW[i]} ${dm(day)} – ${U.num(x.total)} suất`, size: 'md',
      body: (x.noDish ? `<div class="notice danger mb">${I('alert')}<div>Bữa này đã có suất nhưng thực đơn tuần chưa có món. Kinh doanh cần bổ sung món trước 18:00 hôm trước.</div></div>` : '')
        + `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Khách hàng · điểm giao</th><th>Menu</th><th class="num">Suất</th></tr></thead><tbody>${rows.join('') || '<tr><td colspan="3" class="empty">Không có suất</td></tr>'}</tbody></table></div>`,
      foot: `<button class="btn" data-close>Đóng</button><button class="btn primary" id="otOpenDay">Mở chi tiết ngày</button>`,
      onMount: (m, close) => { m.querySelector('#otOpenDay').onclick = () => { close(); location.hash = APP.href('crm-order?date=' + day); }; } });
  }
  // In A3 ngang: khổ giấy chỉ đặt lúc in bảng tuần (không ảnh hưởng bản in khác).
  function printWeek() {
    const st = document.createElement('style'); st.id = 'otwPage'; st.textContent = '@page{size:A3 landscape;margin:10mm}';
    document.head.appendChild(st); document.body.classList.add('otw-printing');
    const done = () => { st.remove(); document.body.classList.remove('otw-printing'); window.removeEventListener('afterprint', done); };
    window.addEventListener('afterprint', done);
    window.print();
    setTimeout(done, 60000);
  }
})();

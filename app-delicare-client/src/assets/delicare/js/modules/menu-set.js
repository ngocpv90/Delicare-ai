/* MENU-SET-1 (D-207 a, b – anh duyệt mockup "thuc-don-theo-menu" bản 2, 20/12/2026): Danh sách menu (#/menu-set).
 * Menu = bộ món cho MỘT bữa, gắn một hoặc nhiều bữa (Sáng · Trưa · Tối · Đêm); chỉ món có công thức khóa; giá NL / suất = Σ giá thành chuẩn món.
 * Trần của bữa = giá suất chuẩn × FC mục tiêu (BusinessRules:Menu + KpiIngredientToRevenueMaxPct) – chưa đặt giá chuẩn → chỉ hiện giá NL, không chặn.
 * Không duyệt. Vượt trần không lưu được ở trạng thái Đang dùng. NV kinh doanh / TP kinh doanh sửa; Bếp trưởng, COO, QA xem.
 * API: Menu/GetSetList · GetSetDetail · GetSetDishes · PreviewSet · InsertSet · UpdateSet · CopySet · SaveSetActive. Chỉ chạy dữ liệu thật. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || {};
  const SCREEN = 'menu-set';
  // Màn mới chưa có trong catalog mockup (funcs) → khai ở đây, nếu không app.js thay bằng màn giữ chỗ "chưa có màn hình".
  if (!FN[SCREEN]) FN[SCREEN] = { id: SCREEN, fn: 'Danh sách menu', name: 'Danh sách menu', grp: 'Thực đơn & Món ăn', ph: 'MENU-SET', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  if (UI.STATUS_VI && !UI.STATUS_VI.OverCap) UI.STATUS_VI.OverCap = 'Vượt trần';
  const MEALS = [['SANG', 'Sáng'], ['TRUA', 'Trưa'], ['TOI', 'Tối'], ['DEM', 'Đêm']];
  const MEAL_NAME = Object.fromEntries(MEALS);
  // Cặp bữa dùng chung menu trong thực đơn tuần – khớp Menu/GetSetList (PairLunchDinner / PairBreakfastNight: menu đang dùng, không vượt trần).
  const PAIRS = [['LD', 'Trưa + Tối', ['TRUA', 'TOI'], 'pairLunchDinner'], ['BN', 'Sáng + Đêm', ['SANG', 'DEM'], 'pairBreakfastNight']];
  const pairLabel = (d, v) => { const p = PAIRS.find(x => x[0] === v); if (!p) return v; const need = (d && d.needPerPair) || 14, n = d ? +d[p[3]] || 0 : 0; return `${p[1]} · ${n >= need ? 'đủ 1 tuần' : 'thiếu ' + (need - n) + ' menu'}`; };
  // Gợi ý nhóm món theo bữa (D-207 a) – tên nhóm thật trong danh mục món; dòng gợi ý chỉ là nhãn, chọn được mọi món có công thức khóa.
  const GROUPS = { day: ['Món ăn sáng', 'Món phụ', 'Tráng miệng'], main: ['Món chính', 'Món phụ', 'Rau', 'Canh', 'Cơm', 'Tráng miệng'] };
  const vnd = n => U.num(Math.round(+n || 0));
  const pct = n => (n === null || n === undefined ? '' : (Math.round(+n * 10) / 10).toLocaleString('vi-VN') + ' %');
  const ST = { Active: ['Đang dùng', 'green'], OverCap: ['Vượt trần', 'red'], Inactive: ['Ngừng', ''] };
  const stTag = s => UI.tag((ST[s] || [s])[0], (ST[s] || [])[1]);
  const mealTags = (ms, fc) => (ms || []).map(m => { const f = (fc || []).find(x => x.mealType === m); return UI.tag(MEAL_NAME[m] || m, f && f.over ? 'red' : 'blue'); }).join(' ');
  const fcCell = r => (r.listFc || []).map(f => f.fcPct === null || f.fcPct === undefined
    ? `<span class="small muted">${esc(f.mealName)}: chưa có giá chuẩn</span>`
    : UI.tag(`${f.mealName} ${pct(f.fcPct)}`, f.over ? 'red' : 'green')).join(' ');
  const lastUsed = r => (r.lastUsed ? `${r.daysSinceUsed === 0 ? 'Hôm nay' : U.num(r.daysSinceUsed) + ' ngày trước'}<div class="small muted">${U.date ? U.date(r.lastUsed) : esc(String(r.lastUsed).slice(0, 10))}</div>` : '<span class="muted">Chưa dùng</span>');
  const notReady = (box, msg) => { box.innerHTML = `<div class="notice warn">${I('alert')}<div class="ag-in">${esc(msg || 'Tính năng chưa được nâng cấp. Vui lòng liên hệ quản trị viên.')}</div></div>`; };

  APP.register(SCREEN, (el, f) => {
    f = f || FN[SCREEN] || { id: SCREEN, name: 'Danh sách menu', fn: 'Danh sách menu', grp: 'Thực đơn & Món ăn' };
    if (!Store.isLive) { el.innerHTML = APP.header(f, '', { noNote: true }) + '<div class="card panel empty"><h2>Màn này chỉ chạy với dữ liệu thật.</h2></div>'; return; }
    const perm = Store.perm(SCREEN), canAdd = perm.add !== false, canEdit = perm.edit !== false;
    el.innerHTML = APP.header(f, canAdd ? `<button class="btn primary" id="msNew">${I('plus')} Tạo menu</button>` : '',
      { noNote: true, sub: 'Bộ món lập sẵn cho một bữa, gắn một hoặc nhiều bữa. Thực đơn tuần chọn menu từ danh sách này. Menu không cần duyệt – dùng được ngay nếu trong trần giá.' })
      + '<div id="msHead"></div><div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="msBody"><div class="small muted">Đang tải…</div></div></div>';
    const st = { data: null, tbl: null, over: APP.params && APP.params.over === '1' };
    const re = () => load(el, st);
    const nb = el.querySelector('#msNew'); if (nb) nb.onclick = () => setForm(null, re);
    re();
  });

  let seq = 0;
  function load(el, st) {
    const body = el.querySelector('#msBody'), head = el.querySelector('#msHead'); if (!body) return;
    const my = ++seq;
    Store.query('Menu/GetSetList', { Status: 'ALL' }).then(x => {
      if (!body.isConnected || my !== seq) return;
      if (!x.ok || !x.data) return notReady(body, x.message);
      st.data = x.data;
      head.innerHTML = headHtml(x.data);
      if (st.tbl) { st.tbl.render(); return; }
      drawTable(el, st, body);
    });
  }

  function headHtml(d) {
    const need = d.needPerPair || 14;
    const caps = (d.listCap || []).filter(c => c.cap);
    const capLine = caps.length
      ? `Trần = giá suất chuẩn × FC ${pct(d.fcTargetPct)}: ${caps.map(c => `${esc(c.mealName)} ${vnd(c.cap)} đ`).join(' · ')}`
      : `Chưa đặt giá suất chuẩn của bữa – chưa tính trần, chỉ hiện giá nguyên liệu (FC mục tiêu ${pct(d.fcTargetPct)}).`;
    // MENU-SET-UI (anh 21/12/2026): bỏ hàng thẻ chỉ số – Đang dùng / Vượt trần là tab (có số), Menu Trưa + Tối / Sáng + Đêm là bộ lọc "Cặp bữa" (số + đủ / thiếu 1 tuần).
    return `<div class="small muted ms-cap">${capLine} Cần ≥ ${need} menu mỗi cặp bữa để 1 tuần không lặp.</div>`;
  }

  function drawTable(el, st, body) {
    const rows = () => (st.data && st.data.listData) || [];
    const byId = id => rows().find(r => String(r.id) === String(id));
    const tabs = [{ k: 'use', label: 'Đang dùng', pred: r => r.status !== 'Inactive' }, { k: 'over', label: 'Vượt trần', pred: r => r.status === 'OverCap', warn: true },
      { k: 'off', label: 'Ngừng', pred: r => r.status === 'Inactive' }, { k: 'all', label: 'Tất cả', pred: () => true }];
    if (st.over) tabs.unshift(tabs.splice(1, 1)[0]); // mở từ Việc của tôi (Menu vượt trần) → tab Vượt trần trước
    const re = () => load(el, st);
    st.tbl = UI.table(body, {
      rows, navKey: SCREEN, sort: 'name', dir: 1,
      list2: { item: 'menu', unit: 'menu', placeholder: 'Tìm menu, mã, món…', tabsEl: el.querySelector('[data-dltabs]'), tabs,
        filters: [{ k: 'meal', label: 'Bữa', get: r => r.mealTypes || [], order: MEALS.map(m => m[0]), fmt: v => MEAL_NAME[v] || v },
          { k: 'pair', label: 'Cặp bữa', get: r => PAIRS.filter(p => (r.mealTypes || []).some(m => p[2].includes(m))).map(p => p[0]), order: PAIRS.map(p => p[0]), fmt: v => pairLabel(st.data, v) }],
        searchText: r => (r.listDish || []).map(d => d.dishName).join(' ') },
      cols: [
        { k: 'name', label: 'Menu', text: r => r.name || '', sortv: r => r.name || '', render: r => `<span class="dl-nm">${esc(r.name || '')}</span><div class="muted small dl-one" title="${esc((r.listDish || []).map(d => d.dishName).join(' · '))}">${esc((r.listDish || []).map(d => d.dishName).join(' · '))}</div>` },
        { k: 'code', label: 'Mã', render: r => `<span class="dl-code">${esc(r.code || '')}</span>` },
        { k: 'meal', label: 'Bữa', text: r => (r.mealTypes || []).map(m => MEAL_NAME[m]).join(' '), sortv: r => (r.mealTypes || []).join(','), render: r => mealTags(r.mealTypes, r.listFc) },
        { k: 'cost', label: 'Giá NL / suất', num: true, text: () => '', sortv: r => +r.cost || 0, render: r => `<b>${vnd(r.cost)}</b>${r.costIncomplete ? '<div class="small muted" title="Có món chưa có giá thành chuẩn">chưa đủ giá</div>' : ''}` },
        { k: 'fc', label: 'FC theo bữa', text: () => '', sortv: r => Math.max(0, ...(r.listFc || []).map(f => +f.fcPct || 0)), render: fcCell },
        { k: 'used', label: 'Dùng gần nhất', text: () => '', sortv: r => (r.lastUsed ? -(+r.daysSinceUsed) : -99999), render: lastUsed },
        { k: 'status', label: 'Trạng thái', text: r => (ST[r.status] || [r.status])[0], sortv: r => r.status || '', render: r => stTag(r.status) }],
      actions: r => rowActs(r),
      after: tb => {
        tb.querySelectorAll('[data-ms]').forEach(b => b.onclick = () => {
          const [k, id] = b.dataset.ms.split('|'), r = byId(id); if (!r) return;
          if (k === 'edit') return setForm(r, re);
          if (k === 'view') return setView(r, re);
          if (k === 'copy') return UI.confirm(`Sao chép <b>${esc(r.name)}</b> thành menu mới? Bản sao để Ngừng – sửa tên / món rồi bật Đang dùng.`,
            () => Store.act('Menu/CopySet', { form: { id: r.id } }).then(y => { if (y.ok) { UI.toast(esc(y.res && y.res.responseMessage || 'Đã sao chép'), 'ok'); re(); } }), { ok: 'Sao chép' });
          if (k === 'off' || k === 'on') return toggle(r, k === 'on', re);
        });
      }
    });
  }

  function rowActs(r) {
    const canEdit = Store.perm(SCREEN).edit !== false, canAdd = Store.perm(SCREEN).add !== false, who = esc(r.name || '');
    const acts = [['edit', 'Sửa menu', 'edit', canEdit], ['view', 'Xem món, công thức và lịch dùng', 'eye', true], ['copy', 'Sao chép thành menu mới', 'copy', canAdd],
      r.status === 'Inactive' ? ['on', 'Dùng lại', 'check', canEdit] : ['off', 'Ngừng dùng', 'lock', canEdit]].filter(a => a[3]);
    const out = acts.length > 3 ? acts.slice(0, 2) : acts, more = acts.slice(out.length);
    const dz = k => (k === 'off' ? ' danger' : '');
    return `<span class="ac-acts">${out.map(([k, l, ic]) => `<button type="button" class="btn sm icon${dz(k)}" data-ms="${k}|${esc(r.id)}" title="${l}" aria-label="${l} ${who}">${I(ic)}</button>`).join('')}`
      + (more.length ? `<span class="hdr-over ag-more"><button type="button" class="btn sm more acts-more" title="Thao tác khác" aria-label="Thao tác khác ${who}" aria-haspopup="menu">⋯</button><div class="acts-menu" role="menu">${more.map(([k, l, ic]) => `<button type="button" class="btn${dz(k)}" data-ms="${k}|${esc(r.id)}">${I(ic)} ${l}</button>`).join('')}</div></span>` : '') + '</span>';
  }

  function toggle(r, on, done) {
    UI.confirm(on ? `Dùng lại menu <b>${esc(r.name)}</b>? Menu vượt trần hoặc có món chưa khóa công thức sẽ không bật được.`
      : `Ngừng menu <b>${esc(r.name)}</b>? Thực đơn tuần đã chọn menu này giữ nguyên; menu thôi được gợi ý và chọn mới.`,
    () => Store.act('Menu/SaveSetActive', { form: { id: r.id, active: on } }).then(y => { if (y.ok) { UI.toast(on ? 'Đã bật Đang dùng' : 'Đã ngừng menu', 'ok'); done(); } }),
    { ok: on ? 'Dùng lại' : 'Ngừng dùng', danger: !on });
  }

  // ---------- Xem menu: món + công thức + lịch dùng ----------
  function setView(r, done) {
    Store.query('Menu/GetSetDetail', { id: r.id }).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được menu'), 'err');
      const s = x.data.set, use = x.data.listUsage || [];
      const canEdit = Store.perm(SCREEN).edit !== false, canAdd = Store.perm(SCREEN).add !== false;
      UI.modal({
        title: `${esc(s.name)} <span class="dl-code">${esc(s.code || '')}</span>`, sub: `${(s.mealTypes || []).map(m => MEAL_NAME[m]).join(', ')} · ${vnd(s.cost)} đ / suất · ${stTag(s.status)}`, size: 'md',
        body: `<div class="tbl-wrap"><table class="table"><thead><tr><th>Món</th><th>Nhóm</th><th class="num">Giá NL / suất</th><th>Công thức</th></tr></thead><tbody>${(s.listDish || []).map(d => `<tr><td>${esc(d.dishName || '')}</td><td class="small">${esc(d.categoryName || '')}</td><td class="num">${d.cost === null || d.cost === undefined ? '<span class="muted">chưa có</span>' : vnd(d.cost)}</td><td>${d.hasLockedRecipe ? UI.tag('Đã khóa', 'green') : UI.tag('Chưa khóa', 'red')}</td></tr>`).join('')}</tbody></table></div>
          <div class="mt">${fcCell(s)}</div>
          <h4 class="mt">Lịch dùng gần đây</h4>${use.length ? `<ul class="small">${use.map(u => `<li>${U.date ? U.date(u.date) : esc(String(u.date).slice(0, 10))} · ${esc(u.mealName || '')}${u.optionNo > 1 ? ' · lựa chọn ' + u.optionNo : ''} · thực đơn ${esc(u.menuCode || '')}</li>`).join('')}</ul>` : '<div class="small muted">Chưa dùng trong thực đơn tuần nào.</div>'}`,
        foot: `<button class="btn" data-close>Đóng</button>${canAdd ? '<button class="btn" id="mvCopy">Sao chép thành menu mới</button>' : ''}${canEdit ? `<button class="btn ${s.status === 'Inactive' ? '' : 'danger'}" id="mvTg">${s.status === 'Inactive' ? 'Dùng lại' : 'Ngừng dùng'}</button><button class="btn primary" id="mvEd">Sửa</button>` : ''}`,
        onMount: (m, close) => {
          const c = m.querySelector('#mvCopy'); if (c) c.onclick = () => Store.act('Menu/CopySet', { form: { id: s.id } }).then(y => { if (y.ok) { UI.toast(esc(y.res && y.res.responseMessage || 'Đã sao chép'), 'ok'); close(); done(); } });
          const t = m.querySelector('#mvTg'); if (t) t.onclick = () => { close(); toggle(s, s.status === 'Inactive', done); };
          const e = m.querySelector('#mvEd'); if (e) e.onclick = () => { close(); setForm(s, done); };
        }
      });
    });
  }

  // ---------- Form Tạo / Sửa menu: tính giá NL / FC ngay (Menu/PreviewSet) ----------
  let dishCache = null;
  const loadDishes = () => (dishCache ? Promise.resolve(dishCache) : Store.query('Menu/GetSetDishes').then(x => (dishCache = x.ok ? (x.list || []) : [])));
  Store.onLoaded && Store.onLoaded(t => { if (!t || t === 'Dishe' || t === 'Recipe' || t === 'StandardCost') dishCache = null; });

  function setForm(r, done) {
    loadDishes().then(dishes => {
      const editing = !!(r && r.id);
      const meals = editing ? [...(r.mealTypes || [])] : ['TRUA', 'TOI'];
      const groupsFor = ms => (ms.some(m => m === 'TRUA' || m === 'TOI') ? GROUPS.main : GROUPS.day);
      // dòng: { label, dishId }
      let lines = editing ? (r.listDish || []).map(d => ({ label: d.categoryName || 'Món', dishId: d.dishId }))
        : groupsFor(meals).map(g => ({ label: g, dishId: '' }));
      let active = editing ? r.status !== 'Inactive' : true;
      const cats = [...new Set(dishes.map(d => d.categoryName || 'Khác'))];
      const opts = (sel, label) => {
        const first = cats.filter(c => c === label), rest = cats.filter(c => c !== label);
        return '<option value="">Chọn món</option>' + [...first, ...rest].map(c => `<optgroup label="${esc(c)}">${dishes.filter(d => (d.categoryName || 'Khác') === c).map(d => `<option value="${esc(d.dishId)}" ${String(d.dishId) === String(sel) ? 'selected' : ''} ${d.hasLockedRecipe ? '' : 'disabled'}>${esc(d.name)}${d.hasLockedRecipe ? (d.cost ? ' · ' + vnd(d.cost) + ' đ' : '') : ' – chưa có công thức khóa'}</option>`).join('')}</optgroup>`).join('');
      };
      UI.modal({
        title: editing ? 'Sửa menu – ' + esc(r.name) : 'Tạo menu', sub: editing ? 'Mã ' + esc(r.code || '') : 'Mã menu máy chủ tự sinh. Menu không cần duyệt.', size: 'md',
        body: `<div class="field"><label>Tên menu <span class="req">*</span></label><input class="input" id="msName" maxlength="200" placeholder="VD: Cá kho tộ" value="${esc(editing ? r.name || '' : '')}"></div>
          <div class="field mt"><label>Gắn bữa <span class="req">*</span> <span class="small muted">(chọn một hoặc nhiều)</span></label><div class="row-flex" style="flex-wrap:wrap;gap:6px">${MEALS.map(([k, l]) => `<button type="button" class="chip ${meals.includes(k) ? 'active' : ''}" data-ml="${k}" aria-pressed="${meals.includes(k)}">${l}</button>`).join('')}</div></div>
          <div class="field mt"><label>Món <span class="req">*</span> <span class="small muted">chỉ chọn được món có công thức khóa</span></label><div id="msLines"></div>
            <button type="button" class="btn sm mt" id="msAdd">${I('plus')} Thêm món</button></div>
          <div class="field mt"><label>Trạng thái</label><div class="row-flex" style="gap:6px"><button type="button" class="chip ${active ? 'active' : ''}" data-act="1">Đang dùng</button><button type="button" class="chip ${active ? '' : 'active'}" data-act="0">Ngừng</button></div></div>
          <div id="msPrev" class="mt"></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="msGo">Lưu menu</button>',
        onMount: (m, close) => {
          const box = m.querySelector('#msLines'), prev = m.querySelector('#msPrev'), go = m.querySelector('#msGo');
          const req = () => ({ id: editing ? r.id : null, name: m.querySelector('#msName').value.trim(), mealTypes: meals.join(','), active, lines: lines.filter(l => l.dishId).map(l => ({ dishId: l.dishId })) });
          const drawLines = () => {
            box.innerHTML = lines.map((l, i) => `<div class="ms-line"><span class="small muted ms-lb">${esc(l.label)}</span><select class="select" data-ln="${i}" aria-label="${esc(l.label)}">${opts(l.dishId, l.label)}</select><button type="button" class="btn sm icon" data-rm="${i}" title="Bỏ dòng" aria-label="Bỏ dòng ${esc(l.label)}">${I('x')}</button></div>`).join('');
            box.querySelectorAll('[data-ln]').forEach(s => s.onchange = () => { lines[+s.dataset.ln].dishId = s.value; preview(); });
            box.querySelectorAll('[data-rm]').forEach(b => b.onclick = () => { lines.splice(+b.dataset.rm, 1); drawLines(); preview(); });
          };
          let pseq = 0, ptimer = null;
          const preview = () => {
            clearTimeout(ptimer);
            ptimer = setTimeout(() => {
              const my = ++pseq, body = req();
              if (!body.lines.length || !meals.length) { prev.innerHTML = '<div class="small muted">Chọn bữa và món để tính giá nguyên liệu.</div>'; go.disabled = true; return; }
              Store.act('Menu/PreviewSet', { json: body, quiet: true }).then(y => {
                if (my !== pseq || !prev.isConnected) return;
                const d = y.ok && y.data; if (!d) { prev.innerHTML = ''; go.disabled = false; return; }
                const errs = (d.listError || []).filter(e => !/^Nhập tên menu$/.test(e));
                prev.innerHTML = `<div class="tbl-wrap"><table class="table"><thead><tr><th>Bữa</th><th class="num">Giá NL / suất</th><th class="num">Trần</th><th class="num">FC</th></tr></thead><tbody>${(d.listFc || []).map(fc => `<tr><td>${esc(fc.mealName)}</td><td class="num">${vnd(d.cost)}</td><td class="num">${fc.cap ? vnd(fc.cap) : '<span class="muted">chưa đặt</span>'}</td><td class="num">${fc.fcPct === null || fc.fcPct === undefined ? '<span class="muted">–</span>' : UI.tag(pct(fc.fcPct), fc.over ? 'red' : 'green')}</td></tr>`).join('')}</tbody></table></div>`
                  + `<div class="small muted">Giá NL = tổng giá thành chuẩn các món (tự tính lại khi đổi giá NCC / công thức).${d.costIncomplete ? ' Có món chưa có giá thành chuẩn.' : ''}</div>`
                  + (errs.length ? `<div class="notice warn mt">${I('alert')}<div class="ag-in">${errs.map(esc).join('<br>')}</div></div>` : '');
                go.disabled = errs.length > 0;
              });
            }, 250);
          };
          m.querySelectorAll('[data-ml]').forEach(b => b.onclick = () => {
            const k = b.dataset.ml, i = meals.indexOf(k);
            const before = groupsFor(meals);
            if (i >= 0) meals.splice(i, 1); else meals.push(k);
            meals.sort((a, c) => MEALS.findIndex(x => x[0] === a) - MEALS.findIndex(x => x[0] === c));
            b.classList.toggle('active', i < 0); b.setAttribute('aria-pressed', String(i < 0));
            // Đổi nhóm bữa (sáng / đêm ↔ trưa / tối) khi chưa chọn món nào → đổi bộ dòng gợi ý.
            if (!lines.some(l => l.dishId) && groupsFor(meals) !== before) { lines = groupsFor(meals).map(g => ({ label: g, dishId: '' })); drawLines(); }
            preview();
          });
          m.querySelectorAll('[data-act]').forEach(b => b.onclick = () => { active = b.dataset.act === '1'; m.querySelectorAll('[data-act]').forEach(y => y.classList.toggle('active', y === b)); preview(); });
          m.querySelector('#msAdd').onclick = () => { lines.push({ label: 'Món thêm', dishId: '' }); drawLines(); const s = box.querySelector(`[data-ln="${lines.length - 1}"]`); if (s) s.focus(); };
          go.onclick = () => {
            const body = req();
            if (body.name.length < 2) return UI.toast('Nhập tên menu', 'err');
            if (!meals.length) return UI.toast('Chọn ít nhất một bữa gắn', 'err');
            if (!body.lines.length) return UI.toast('Chọn ít nhất một món', 'err');
            go.disabled = true;
            Store.act(editing ? 'Menu/UpdateSet' : 'Menu/InsertSet', { method: editing ? 'PUT' : 'POST', json: body }).then(y => {
              go.disabled = false;
              if (y.ok) { UI.toast(esc(y.res && y.res.responseMessage || 'Đã lưu menu'), 'ok'); close(); done(); }
            });
          };
          drawLines(); preview();
        }
      });
    });
  }
})();

/* UI-6.21 (D-102): nhóm (nguyên liệu / món ăn) quản lý ngay ở cột trái của màn Nguyên liệu / Món ăn – mục menu nhóm riêng đã ẩn.
 * UI.groupPanel(box, opts): danh sách nhóm + số bản ghi đang dùng, "Tất cả" / "Chưa phân nhóm", bấm = lọc bảng (giữ khi quay lại), ⋯ Đổi tên (tại chỗ,
 * Enter lưu / Esc hủy) · Ngừng dùng (khóa khi còn bản ghi đang dùng) · Dùng lại, "+ Thêm nhóm" (dòng mới gõ tên). Bảng nhóm không có cột thứ tự → sắp theo tên,
 * không kéo thả (không thêm cột). Điện thoại: dải chip cuộn ngang trên bảng. Dùng lại được cho danh mục nhóm khác.
 * APP.groupList(el, f, listOpt, groupOpt): APP.genericList + cột nhóm bên trái + lọc theo nhóm + tiêu đề bảng theo nhóm (giữ cho màn khác dùng lại).
 * DMTC-1 (D-168, 2026-12-10): màn Nguyên liệu / Món ăn chuyển sang danh sách gọn (genericList list2) – bỏ cột trái; UI.groupPanel mở trong hộp thoại
 * "Quản lý nhóm" (APP.groupsModal), cùng API / cùng khóa "nhóm còn bản ghi không ngừng được". */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const sel = {};   // nhóm đang chọn theo màn (giữ khi quay lại)
  APP.setGroup = (screen, id) => { sel[screen] = id; };
  UI.groupPanel = (box, o) => {
    const can = a => { const p = Store.perm(o.screen); return p.access !== false && p[a] !== false; };
    const draw = () => Store.query(o.api).then(x => {
      if (!box.isConnected) return;
      if (!x.ok || !x.data) { box.innerHTML = `<div class="small muted">${esc(x.message || 'Không tải được nhóm')}</div>`; return; }
      const d = x.data, groups = d.listGroup || [];
      o.onData && o.onData(d);
      const cur = o.selected();
      const lineOf = g => !o.lineAssign || !g ? '' : `<span class="grp-line ${!g.productionLineId || g.productionLineInactive ? 'warn' : ''}" title="Dây chuyền nấu các món của nhóm (UI-6.26)">${g.productionLineId ? esc(g.productionLineName || '') + (g.productionLineInactive ? ' (đã ngừng)' : '') : 'Chưa gán dây chuyền'}</span>`;
      const item = (id, name, n, extra, off, g) => `<div class="grp-it ${cur === id ? 'on' : ''} ${off ? 'off' : ''}" data-g="${esc(id)}"><span class="nm" title="${esc(name)}">${esc(name)}${lineOf(g)}</span><span class="n">${U.num(n)}</span>${extra || ''}</div>`;
      box.innerHTML = `<div class="spread grp-head"><b>${esc(o.label)}</b>${can('add') ? `<button class="btn xs" data-gadd>${I('plus')} Thêm nhóm</button>` : ''}</div>
        <div class="grp-list">${item('', 'Tất cả nhóm', d.totalActive)}${groups.map(g => item(g.id, g.name || g.code || '', g.activeCount, can('edit') ? `<button class="grp-more" data-gm="${esc(g.id)}" aria-label="Thao tác nhóm">⋯</button>` : '', g.status === 'Inactive', g)).join('')}${d.ungrouped ? item('__none', 'Chưa phân nhóm', d.ungrouped) : ''}</div>
        <div class="small muted mt grp-hint">Bấm nhóm để lọc. ${can('edit') ? '⋯ để đổi tên / ngừng dùng – nhóm còn ' + esc(o.itemLabel) + ' đang dùng thì không ngừng được.' : ''}</div>`;
      box.querySelectorAll('[data-g]').forEach(r => r.onclick = e => { if (e.target.closest('button,input')) return; o.onSelect(r.dataset.g); });
      const save = (g, patch) => Store.act(o.ctl + '/Update', { method: 'PUT', form: Object.assign({ Id: g.id, Code: g.code, Name: g.name, Status: g.status }, patch), tables: [o.table] }).then(r => { if (r.ok) { UI.toast('Đã lưu nhóm', 'ok'); draw(); o.onChanged && o.onChanged(); } });
      box.querySelectorAll('[data-gm]').forEach(b => b.onclick = e => {
        e.stopPropagation();
        const g = groups.find(x => x.id === b.dataset.gm), row = b.closest('[data-g]');
        box.querySelectorAll('.grp-menu').forEach(m => m.remove());
        row.insertAdjacentHTML('beforeend', `<div class="grp-menu"><button data-ga="rename">Đổi tên</button>${o.lineAssign && g.status !== 'Inactive' ? '<button data-ga="line">Gán dây chuyền</button>' : ''}${g.status === 'Inactive' ? '<button data-ga="on">Dùng lại</button>' : g.activeCount ? `<button disabled title="Chuyển ${esc(o.itemLabel)} sang nhóm khác trước">Ngừng dùng (còn ${U.num(g.activeCount)} ${esc(o.itemLabel)})</button>` : '<button data-ga="off">Ngừng dùng</button>'}</div>`);
        row.querySelectorAll('[data-ga]').forEach(a => a.onclick = ev => {
          ev.stopPropagation(); const act = a.dataset.ga; row.querySelector('.grp-menu').remove();
          if (act === 'off') return save(g, { Status: 'Inactive' });
          if (act === 'on') return save(g, { Status: 'Active' });
          if (act === 'line') return Store.query('ProductionLine/GetOverview').then(x => {
            const lines = ((x.ok && x.data && x.data.listLine) || []).filter(l => l.status !== 'Inactive');
            UI.modal({ title: 'Gán dây chuyền cho nhóm ' + esc(g.name || ''), size: 'sm',
              body: `<p class="small muted" style="margin-top:0">Món của nhóm sẽ được chia mẻ theo công suất và thời gian mỗi mẻ của dây chuyền khi ra lệnh sản xuất. Chưa gán → nấu 1 mẻ.</p>
                <div class="field"><label>Dây chuyền</label><select class="select" id="gpLine"><option value="00000000-0000-0000-0000-000000000000">— Chưa gán —</option>${lines.map(l => `<option value="${esc(l.id)}" ${l.id === g.productionLineId ? 'selected' : ''}>${esc(l.name || l.code)} · ${U.num(l.capacityMealPerBatch)} suất / mẻ · ${U.num(l.minutesPerBatch)} phút</option>`).join('')}</select></div>`,
              foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="gpOk">Lưu</button>',
              onMount: (m, close) => { m.querySelector('#gpOk').onclick = () => { close(); save(g, { ProductionLineId: m.querySelector('#gpLine').value }); }; } });
          });
          const nm = row.querySelector('.nm'); nm.innerHTML = `<input class="input grp-in" value="${esc(g.name || '')}">`;
          const inp = nm.querySelector('input'); inp.focus(); inp.select();
          inp.onkeydown = k => { if (k.key === 'Escape') draw(); if (k.key === 'Enter') { const v = inp.value.trim(); if (!v) return UI.toast('Nhập tên nhóm', 'err'); if (v === g.name) return draw(); save(g, { Name: v }); } };
        });
        document.addEventListener('click', () => box.querySelectorAll('.grp-menu').forEach(m => m.remove()), { once: true });
      });
      const add = box.querySelector('[data-gadd]');
      if (add) add.onclick = () => {
        const list = box.querySelector('.grp-list');
        if (list.querySelector('.grp-new')) return;
        list.insertAdjacentHTML('beforeend', `<div class="grp-it grp-new"><input class="input grp-in" placeholder="Tên nhóm mới – Enter để lưu"></div>`);
        const inp = list.querySelector('.grp-new input'); inp.focus();
        inp.onkeydown = k => {
          if (k.key === 'Escape') return draw();
          if (k.key !== 'Enter') return; const v = inp.value.trim(); if (!v) return;
          Store.act(o.ctl + '/Insert', { form: { Name: v, Status: 'Active' }, tables: [o.table] }).then(r => { if (r.ok) { UI.toast('Đã thêm nhóm ' + esc(v), 'ok'); draw(); o.onChanged && o.onChanged(); } });
        };
      };
    });
    draw();
    return { reload: draw };
  };
  // Danh sách + cột nhóm bên trái. groupOpt: { fields: [cột nhóm, cột cũ], api, ctl, table, screen, label, itemLabel, title(id, name, count) → Promise<string> }
  APP.groupList = (el, f, opt, g) => {
    const groupOf = r => r[g.fields[0]] || (g.fields[1] ? r[g.fields[1]] : null);
    const cur = () => sel[f.id] || '';
    const base = opt.rows || (() => Store.rows(f.table));
    const rows = () => { const s = cur(); return base().filter(r => !s || (s === '__none' ? !groupOf(r) : groupOf(r) === s)); };
    const defaults = cur() && cur() !== '__none' ? Object.assign({}, opt.defaults || {}, { [g.fields[0]]: cur() }) : opt.defaults;
    const tbl = APP.genericList(el, f, Object.assign({}, opt, { rows, defaults }));
    const card = el.querySelector('#gt') && el.querySelector('#gt').closest('.card');
    if (!card) return tbl;
    const wrap = document.createElement('div'); wrap.className = 'grp-layout';
    card.parentNode.insertBefore(wrap, card);
    const side = document.createElement('div'); side.className = 'card panel grp-side';
    wrap.appendChild(side); wrap.appendChild(card);
    const head = document.createElement('div'); head.className = 'grp-title'; card.insertBefore(head, card.firstChild);
    let names = {};
    UI.groupPanel(side, Object.assign({}, g, {
      selected: cur,
      onSelect: id => { sel[f.id] = id; APP.refresh(); },
      onChanged: () => Store.reload([g.table]).then(() => APP.refresh()),
      onData: d => {
        names = {}; (d.listGroup || []).forEach(x => { names[x.id] = x; });
        const s = cur(), n = rows().length;
        if (!s) { head.innerHTML = ''; return; }
        if (s === '__none') { head.innerHTML = `<div class="spread mb"><b>Chưa phân nhóm · ${U.num(n)} ${esc(g.itemLabel)}</b></div>`; return; }
        const x = names[s]; if (!x) { sel[f.id] = ''; return; }
        head.innerHTML = `<div class="spread mb"><b>${esc(x.name || '')} · ${U.num(x.activeCount)} ${esc(g.itemLabel)}</b><span class="small muted" data-gt></span></div>${!n && Store.perm(f.id).add !== false ? `<div class="notice info mb">${I('help')}<div>Nhóm chưa có ${esc(g.itemLabel)}. <button class="btn xs primary" data-gfirst>${I('plus')} Thêm ${esc(g.itemLabel)} vào nhóm này</button></div></div>` : ''}`;
        const fb = head.querySelector('[data-gfirst]'); if (fb) fb.onclick = () => UI.form(f.table, null, { title: f.name, defaults, onSave: () => APP.refresh() });
        if (g.title) g.title(s).then(t => { const sp = head.querySelector('[data-gt]'); if (sp && t) sp.textContent = t; });
      },
    }));
    return tbl;
  };

  // ---------- DMTC-1.2 / 1.3 (D-168 f): Quản lý nhóm = hộp thoại (thay cột trái D-102) – dùng lại UI.groupPanel (đổi tên, ngừng khóa khi còn bản ghi, thêm, gán dây chuyền) ----------
  // Bấm 1 nhóm trong hộp thoại → lọc danh sách theo nhóm đó (nút lọc Nhóm) và đóng hộp thoại.
  APP.groupsModal = (g, onPick) => UI.modal({
    title: 'Quản lý ' + g.label.toLowerCase(), sub: 'Bấm nhóm để lọc danh sách · ⋯ để đổi tên' + (g.lineAssign ? ', gán dây chuyền' : '') + ', ngừng dùng', size: 'md',
    body: '<div class="grp-modal" data-gbox></div>',
    foot: `<span class="small muted" style="margin-right:auto">Nhóm còn ${esc(g.itemLabel)} đang dùng thì không ngừng được.</span><button class="btn primary" data-close>Xong</button>`,
    onMount: (m, close) => UI.groupPanel(m.querySelector('[data-gbox]'), Object.assign({}, g, {
      selected: () => '', onSelect: id => { close(); onPick && onPick(id); },
      onChanged: () => Store.reload([g.table]).then(() => { if (!document.querySelector('.grp-modal')) APP.refresh(); }),
    })),
  });

  // ---------- Nguyên liệu chính của món (D-168 c) – tính ở giao diện, một bảng từ khóa chung ----------
  // Ưu tiên con vật cụ thể (xuất hiện sớm nhất trong tên), rồi đến từ chỉ phần thịt / giò chả (→ Lợn), rồi Đậu, nấm · Rau củ · Khác.
  const MAIN_ORDER = ['Gà, vịt', 'Lợn', 'Bò', 'Cá, hải sản', 'Trứng', 'Đậu, nấm', 'Rau củ', 'Khác'];
  const PROTEIN = new Set(['Gà, vịt', 'Lợn', 'Bò', 'Cá, hải sản', 'Trứng']);
  const KW_ANIMAL = [['Gà, vịt', ['gà', 'vịt', 'ngan', 'ngỗng', 'chim cút', 'trứng cút']], ['Bò', ['bò', 'trâu', 'bê']], ['Cá, hải sản', ['cá', 'tôm', 'mực', 'cua', 'ghẹ', 'ngao', 'hến', 'sò', 'ốc', 'hàu', 'bạch tuộc', 'hải sản', 'lươn', 'ếch', 'tép']], ['Trứng', ['trứng']], ['Lợn', ['lợn', 'heo']]];
  const KW_CUT = ['ba chỉ', 'ba rọi', 'sườn', 'nạc', 'giò', 'chả', 'nem', 'xúc xích', 'lạp xưởng', 'xá xíu', 'thịt', 'móng giò', 'lòng'];
  const KW_VEG = [['Đậu, nấm', ['đậu', 'đỗ', 'nấm', 'tàu hũ', 'phù trúc']], ['Rau củ', ['rau', 'củ', 'cải', 'bí', 'bầu', 'mướp', 'su su', 'khoai', 'ngô', 'giá', 'măng', 'dưa', 'nộm', 'salad', 'cà', 'mồng tơi', 'muống', 'ngót', 'súp lơ', 'bắp cải', 'đỗ']]];
  const wordAt = (s, w) => { const m = new RegExp('(^|[^\\p{L}])' + w.replace(/ /g, '\\s+') + '(?![\\p{L}])', 'u').exec(s); return m ? m.index + m[1].length : -1; };
  const firstOf = (s, groups) => { let best = null, at = Infinity; groups.forEach(([lab, ws]) => ws.forEach(w => { const i = wordAt(s, w); if (i >= 0 && i < at) { at = i; best = lab; } })); return best; };
  /** Nhãn nguyên liệu chính theo chữ (tên món / tên nguyên liệu). protein = chỉ trả nhóm thịt / cá / trứng (null nếu không có). */
  APP.mainOfText = (text, proteinOnly) => {
    const s = String(text || '').toLowerCase();
    const a = firstOf(s, KW_ANIMAL); if (a) return a;
    if (KW_CUT.some(w => wordAt(s, w) >= 0)) return 'Lợn';
    if (proteinOnly) return null;
    return firstOf(s, KW_VEG) || 'Khác';
  };
  // Nhóm nguyên liệu → nhãn (nguồn chính – REAL-1: Thịt gia cầm · Thịt lợn · Thịt trâu bò · Thủy hải sản · Trứng · Giò chả); nhóm khác (rau, gia vị…) không tính.
  const CAT_MAIN = [[/gia cầm/i, 'Gà, vịt'], [/trâu|bò/i, 'Bò'], [/thủy|thuỷ|hải sản/i, 'Cá, hải sản'], [/trứng/i, 'Trứng'], [/lợn|heo|giò|chả/i, 'Lợn']];
  const catMain = cat => { const m = CAT_MAIN.find(([rx]) => rx.test(cat || '')); return m ? m[1] : null; };
  /** Món → { main, nameMain, mismatch, lines }: dòng công thức đang dùng nặng nhất thuộc nhóm thịt / cá / trứng / giò chả; không có → theo tên món. */
  APP.dishMainBuilder = () => {
    // GOLIVE-1.2 (G-QY-2): không có quyền Công thức → không đọc Nhóm NL / Công thức / Dòng công thức (máy chủ 403) – nhóm chính theo tên món.
    const canR = Store.perm('menu-recipe').access !== false;
    const catName = {}; if (canR) Store.rows('IngredientCategorie').forEach(c => { catName[c.Id] = c.Name || ''; });
    const ingMain = {};
    const ingLabel = id => {
      if (ingMain[id] !== undefined) return ingMain[id];
      const i = Store.get('Ingredient', id) || {}, src = i.SourceIngredientId ? Store.get('Ingredient', i.SourceIngredientId) || {} : {};
      const cat = catName[i.IngredientCategoryId || i.CategoryId] || catName[src.IngredientCategoryId || src.CategoryId] || '';
      // Có nhóm → theo nhóm (nước mắm cá ở nhóm Gia vị không tính); chưa phân nhóm → theo tên nguyên liệu.
      return (ingMain[id] = cat ? catMain(cat) : APP.mainOfText(i.Name, true));
    };
    const active = {}; if (canR) Store.rows('Recipe').filter(r => r.IsActive).forEach(r => { active[r.DishId] = r; });
    const memo = {};
    return d => {
      if (memo[d.Id]) return memo[d.Id];
      const rc = active[d.Id], lines = rc ? Store.by('RecipeLine', 'RecipeId', rc.Id) : [];
      const nameMain = APP.mainOfText(d.Name);
      let best = null, bq = -1; lines.forEach(l => { const lab = ingLabel(l.IngredientId); const q = Number(l.Quantity) || 0; if (lab && q > bq) { bq = q; best = lab; } });
      const main = best || nameMain;
      return (memo[d.Id] = { main, nameMain, recipeMain: best, mismatch: !!(best && PROTEIN.has(nameMain) && nameMain !== best), recipe: rc || null, lines });
    };
  };

  const ST_TAG = { CHILLED: ['Mát', 'blue'], FROZEN: ['Đông lạnh', 'purple'], DRY: ['Khô / thường', 'gray'], AMBIENT: ['Khô / thường', 'gray'] };
  const stName = r => (ST_TAG[String(r.StorageType || '').toUpperCase()] || ['Chưa đặt'])[0];
  const catOf = (r, a, b) => r[a] || r[b] || '__none';
  const NONE = 'Chưa phân nhóm';
  const actFilter = { k: 'st', label: 'Trạng thái', get: r => (r.Status === 'Inactive' ? 'Inactive' : 'Active'), order: ['Active', 'Inactive'], fmt: v => (v === 'Inactive' ? 'Ngừng dùng' : 'Đang dùng') };
  const today = () => Store.ctx.date;
  const effective = m => m.Status !== 'Inactive' && +m.UnitPrice > 0 && (!m.EffectiveFrom || U.day(m.EffectiveFrom) <= today()) && (!m.EffectiveTo || U.day(m.EffectiveTo) >= today());

  // ---------- DMTC-1.3 (D-168 d): Màn Nguyên liệu (scm-ingredient) – danh sách gọn ----------
  const base = APP.SCREENS['scm-ingredient'];
  const ingMx = { data: null, at: 0 }; // PM-2 (D-183 c): cờ giá NCC theo nguyên liệu (SupplierMaterial/GetMatrix) – tải sau, vẽ lại 1 lần
  APP.register('scm-ingredient', (el, f, p) => {
    if (!Store.isLive) return base ? base(el, f, p) : APP.genericList(el, f);
    const canPrice = Store.perm('scm-supplier-material').access !== false, canRecipe = Store.perm('menu-recipe').access !== false;
    const all = Store.rows('Ingredient');
    // Giá NCC đang hiệu lực theo nguyên liệu (rẻ → đắt); NCC ưu tiên = cờ ưu tiên, không có → rẻ nhất.
    const prices = {};
    if (canPrice) Store.rows('SupplierMaterial').filter(effective).forEach(m => { (prices[m.IngredientId] = prices[m.IngredientId] || []).push(m); });
    Object.values(prices).forEach(a => a.sort((x, y) => +x.UnitPrice - +y.UnitPrice));
    const prefOf = id => { const a = prices[id] || []; return a.find(m => m.IsPreferred) || a[0] || null; };
    const supsOf = id => [...new Set((prices[id] || []).map(m => m.SupplierId))];
    // Tên NCC đầy đủ (Store.label đổi sang mã khi tên > 46 ký tự – lọc / tìm theo tên quen dùng).
    const supName = id => { const r = Store.get('Supplier', id); return (r && r.Name) || Store.label('Supplier', id); };
    // Dùng trong (số món): dòng công thức đang dùng (Recipe.IsActive).
    const usedIn = {};
    if (canRecipe) { const act = new Set(Store.rows('Recipe').filter(r => r.IsActive).map(r => r.Id)); const dishOf = {}; Store.rows('Recipe').forEach(r => { dishOf[r.Id] = r.DishId; }); Store.rows('RecipeLine').filter(l => act.has(l.RecipeId)).forEach(l => { (usedIn[l.IngredientId] = usedIn[l.IngredientId] || new Set()).add(dishOf[l.RecipeId]); }); }
    const nUsed = id => (usedIn[id] ? usedIn[id].size : 0);
    const psOf = r => String(r.ProcessState || 'RAW').toUpperCase();
    const multi = all.some(r => psOf(r) !== 'RAW'), anyPrep = multi || all.some(r => r.RequiresPrep);
    const catName = id => (id === '__none' ? NONE : Store.label('IngredientCategorie', id));
    const unitOf = id => Store.label('UnitMeasure', id) || '';
    // PM-2 (D-183 c): "Chưa có giá NCC" chuyển vào ô lọc Giá NCC (6 cờ việc cần làm về giá – trước ở màn Bảng giá NCC đã bỏ).
    const flagsOf = r => { const m = ingMx.data && ingMx.data[String(r.Id).toLowerCase()]; return m || []; };
    const FL = APP.PRICE_FLAGS || [];
    const tabs = [{ k: 'all', label: 'Tất cả', pred: () => true }]
      .concat(canRecipe ? [{ k: 'nu', label: 'Chưa dùng trong công thức', pred: r => !nUsed(r.Id), warn: true }] : [])
      .concat(canPrice ? [{ k: 'n1', label: 'Chỉ 1 NCC', pred: r => supsOf(r.Id).length === 1, warn: true }] : []);
    const filters = [{ k: 'g', label: 'Nhóm', get: r => catOf(r, 'IngredientCategoryId', 'CategoryId'), fmt: catName, foot: Store.perm(f.id).edit !== false || Store.perm(f.id).add !== false ? '<button type="button" class="lk" data-gmng>Quản lý nhóm…</button>' : '' },
      { k: 'sn', label: 'Bảo quản', get: stName, order: ['Mát', 'Đông lạnh', 'Khô / thường', 'Chưa đặt'] }]
      .concat(canPrice ? [{ k: 'sup', label: 'Nhà cung cấp', get: r => supsOf(r.Id), fmt: id => supName(id) }] : [])
      .concat(canPrice && FL.length ? [{ k: 'gp', label: 'Giá NCC', get: flagsOf, order: FL.map(x => x[0]), fmt: v => { const x = FL.find(y => y[0] === v); return x ? x[1] : v; } }] : [])
      .concat(multi ? [{ k: 'ps', label: 'Dạng', get: psOf, order: ['RAW', 'PREPPED', 'COOKED'], fmt: v => (v === 'RAW' ? 'Thô' : UI.statusVi('Ingredient', 'ProcessState', v) || v) }] : [])
      .concat([actFilter]);
    const grp = { fields: ['IngredientCategoryId', 'CategoryId'], api: 'IngredientCategory/GetWithCount', ctl: 'IngredientCategory', table: 'IngredientCategorie', screen: 'scm-ingredient', label: 'Nhóm nguyên liệu', itemLabel: 'nguyên liệu' };
    const tbl = APP.genericList(el, f, {
      list2: { item: 'nguyên liệu', unit: 'nguyên liệu', placeholder: 'Tìm tên, mã nguyên liệu, NCC…', tabs, filters, searchText: r => supsOf(r.Id).map(id => supName(id)).join(' ') },
      headBtns: Store.perm(f.id).edit !== false || Store.perm(f.id).add !== false ? `<button class="btn" data-gm>${I('settings')} Quản lý nhóm</button>` : '',
      addLabel: 'Tạo nguyên liệu', aboveTable: '<div data-prepbtn></div>', sort: 'Name', dir: 1,
      cols: [{ k: 'Code', label: 'Mã', render: r => `<span class="dl-code">${esc(r.Code || '')}</span>` },
        { k: 'Name', label: 'Tên nguyên liệu', render: r => `<span class="dl-nm">${esc(r.Name || '')}</span>${anyPrep && psOf(r) !== 'RAW' ? ' ' + UI.tag(UI.statusVi('Ingredient', 'ProcessState', psOf(r)) || psOf(r), 'purple') : anyPrep && r.RequiresPrep ? ' ' + UI.tag('Cần sơ chế', 'blue') : ''}${r.Status === 'Inactive' ? ' ' + UI.tag('Ngừng dùng', 'gray') : ''}` },
        { k: 'IngredientCategoryId', label: 'Nhóm', text: r => catName(catOf(r, 'IngredientCategoryId', 'CategoryId')), sortv: r => catName(catOf(r, 'IngredientCategoryId', 'CategoryId')), render: r => esc(catName(catOf(r, 'IngredientCategoryId', 'CategoryId'))) },
        { k: 'BaseUnitId', label: 'ĐVT', text: r => unitOf(r.BaseUnitId), sortv: r => unitOf(r.BaseUnitId), render: r => esc(unitOf(r.BaseUnitId)) },
        { k: 'StorageType', label: 'Bảo quản', text: stName, sortv: stName, render: r => { const t = ST_TAG[String(r.StorageType || '').toUpperCase()]; return t ? UI.tag(t[0], t[1]) : '<span class="muted">–</span>'; } }]
        .concat(canPrice ? [
          { k: 'pref', label: 'NCC ưu tiên', col: false, text: r => { const m = prefOf(r.Id); return m ? supName(m.SupplierId) : ''; }, sortv: r => { const m = prefOf(r.Id); return m ? supName(m.SupplierId) : 'zz'; },
            render: r => { const m = prefOf(r.Id), n = supsOf(r.Id).length; return m ? `${esc(supName(m.SupplierId))}${n > 1 ? ` <span class="muted small">+${n - 1}</span>` : ''}` : UI.tag('Chưa có giá', 'orange'); } },
          { k: 'price', label: 'Đơn giá', col: false, num: true, sortv: r => { const m = prefOf(r.Id); return m ? +m.UnitPrice : -1; }, text: () => '',
            render: r => { const m = prefOf(r.Id); return m ? `<span class="nw">${U.money(m.UnitPrice)}</span><span class="muted small"> / ${esc(unitOf(m.PurchaseUomId || m.PurchaseUnitId || r.BaseUnitId))}</span>` : '<span class="muted">–</span>'; } }] : [])
        .concat(canPrice && APP.priceFlagTag ? [{ k: 'att', label: 'Cần chú ý (giá)', col: false, nosort: true, text: r => flagsOf(r).map(k => (FL.find(y => y[0] === k) || [k, k])[1]).join(' '),
          render: r => (ingMx.data ? flagsOf(r).map(APP.priceFlagTag).join(' ') || '<span class="muted">–</span>' : '<span class="muted small">…</span>') }] : [])
        .concat(canRecipe ? [{ k: 'used', label: 'Dùng trong', col: false, num: true, sortv: r => nUsed(r.Id), text: () => '', render: r => (nUsed(r.Id) ? U.num(nUsed(r.Id)) + ' món' : '<span class="muted">–</span>') }] : []),
      onEdit: id => Store.query('Ingredient/GetById', { id }).then(x => { if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được nguyên liệu'), 'err'); const row = {}; Object.keys(x.data).forEach(k => { row[k.charAt(0).toUpperCase() + k.slice(1)] = x.data[k]; }); APP.ingredientForm ? APP.ingredientForm(row, { onSave: () => APP.refresh() }) : UI.form('Ingredient', Store.get('Ingredient', id), { title: f.name, onSave: () => APP.refresh() }); }),
    });
    const openG = () => APP.groupsModal(grp, id => tbl.setMulti('g', [id]));
    const gm = el.querySelector('[data-gm]'); if (gm) gm.onclick = openG;
    el.addEventListener('click', e => { if (e.target.closest('[data-gmng]')) { e.stopPropagation(); el.querySelector('#gt')._dlClose && el.querySelector('#gt')._dlClose(); openG(); } });
    // SCB-1.2: thông báo "Tạo mã sơ chế (n)" giữ, đặt trên bảng.
    if (Store.perm(f.id).add !== false) Store.query('Ingredient/GetFormOptions', {}).then(x => {
      const d = x && x.ok && x.data, box = el.querySelector('[data-prepbtn]');
      if (!d || !box || !box.isConnected || !d.prepMode || d.prepMode === 'OFF' || !d.missingPreppedCount) return;
      box.innerHTML = `<div class="notice warn mb">${I('alert')}<div>${U.num(d.missingPreppedCount)} nguyên liệu thô cần sơ chế chưa có mã dạng Đã sơ chế. <button class="btn sm primary" data-mkprep>${I('plus')} Tạo mã sơ chế (${U.num(d.missingPreppedCount)})</button></div></div>`;
      box.querySelector('[data-mkprep]').onclick = ev => { ev.target.disabled = true; Store.act('Ingredient/CreatePreppedForms', { form: {}, tables: ['Ingredient'] }).then(r => { if (r.ok) UI.toast(esc((r.res && r.res.responseMessage) || 'Đã tạo mã sơ chế'), 'ok'); APP.refresh(); }); };
    });
    if (canPrice && APP.priceMatrix && (!ingMx.data || Date.now() - ingMx.at > 20000)) APP.priceMatrix().then(d => {
      if (!d) return; const mp = {}; d.listRow.forEach(r => { mp[String(r.ingredientId).toLowerCase()] = r.listFlag || []; });
      const first = !ingMx.data; ingMx.data = mp; ingMx.at = Date.now();
      if (APP.current === 'scm-ingredient') { APP._restoreList = 'scm-ingredient'; APP.refresh(); } else if (first) ingMx.at = 0;
    });
    const need = ['IngredientCategorie', 'UnitMeasure'].concat(canPrice ? ['SupplierMaterial', 'Supplier'] : []).concat(canRecipe ? ['Recipe', 'RecipeLine'] : []);
    if (!APP._ingLoaded) { APP._ingLoaded = true; Promise.all(need.map(t => Store.ensure(t))).then(() => { if (APP.current === 'scm-ingredient') { APP._restoreList = 'scm-ingredient'; APP.refresh(); } }); }
  });

  // ---------- DMTC-1.2 (D-168 c): Màn Món ăn (menu-dish) – danh sách gọn ----------
  const baseDish = APP.SCREENS['menu-dish'];
  APP.dishListOpt = APP.dishListOpt || null;
  APP.register('menu-dish', (el, f, p) => {
    if (!Store.isLive || !APP.dishListOpt) return baseDish(el, f, p);
    const all = Store.rows('Dishe'), cost = APP.canCost ? APP.canCost() : false;
    // GOLIVE-1.2 (G-QY-2): vai không xem được Công thức (Kinh doanh) → không tải công thức / nhóm nguyên liệu (trước: 403 nền), bỏ tab / cột / lọc theo công thức.
    const canRecipe = Store.perm('menu-recipe').access !== false;
    const mainOf = APP.dishMainBuilder();
    const catName = id => (id === '__none' ? NONE : Store.label('DishCategorie', id));
    const missingPrice = d => { const m = mainOf(d); return !!m.recipe && m.lines.some(l => !APP.lineHasPrice(l)); };
    // KHT-FINAL: món có thịt / cá chưa khai hao hụt nấu, đồ khô chưa khai tỷ lệ nở – máy chủ tính, cùng quy tắc với tab Công thức.
    const gaps = APP._cookGaps || (APP._cookGaps = { on: false, by: {}, at: 0, key: '' });
    if (canRecipe && Date.now() - gaps.at > 15000) {
      gaps.at = Date.now();
      APP.portionCfg().then(() => APP.portionOn ? Store.query('Recipe/GetCookGaps') : null).then(x => {
        if (!x || !x.ok) return;
        const list = x.list || [], key = list.map(g => g.dishId + (g.listCook || []).join() + '|' + (g.listSwell || []).join()).sort().join(';');
        const changed = !gaps.on || key !== gaps.key; gaps.on = true; gaps.key = key; gaps.by = {}; list.forEach(g => { gaps.by[g.dishId] = g; });
        if (changed && APP.current === 'menu-dish') { APP._restoreList = 'menu-dish'; APP.refresh(); }
      });
    }
    const gapTip = d => { const g = gaps.by[d.Id]; return g ? [(g.listCook || []).length ? 'Chưa khai hao hụt nấu: ' + g.listCook.join(', ') : '', (g.listSwell || []).length ? 'Chưa khai tỷ lệ nở: ' + g.listSwell.join(', ') : ''].filter(Boolean).join('. ') : ''; };
    const tabs = [{ k: 'all', label: 'Tất cả', pred: () => true }].concat(canRecipe ? [{ k: 'nr', label: 'Chưa có công thức', pred: d => !mainOf(d).recipe, warn: true }, { k: 'nw', label: 'Tên lệch công thức', pred: d => mainOf(d).mismatch, warn: true }] : [])
      .concat(canRecipe && gaps.on ? [{ k: 'ng', label: 'Chưa khai hao nấu, nở', pred: d => !!gaps.by[d.Id], warn: true }] : [])
      .concat(cost && canRecipe ? [{ k: 'nc', label: 'Thiếu giá NCC', pred: missingPrice, warn: true }] : []);
    const filters = [{ k: 'g', label: 'Nhóm món', get: r => catOf(r, 'DishCategoryId', 'CategoryId'), fmt: catName, foot: Store.perm(f.id).edit !== false || Store.perm(f.id).add !== false ? '<button type="button" class="lk" data-gmng>Quản lý nhóm…</button>' : '' },
      { k: 'm', label: 'Nguyên liệu chính', get: r => mainOf(r).main, order: MAIN_ORDER },
      { k: 'rc', label: 'Công thức', get: r => (mainOf(r).recipe ? 'yes' : 'no'), order: ['yes', 'no'], fmt: v => (v === 'yes' ? 'Có công thức' : 'Chưa có công thức') }, actFilter]
      .filter(x => canRecipe || x.k !== 'rc');
    const grp = { fields: ['DishCategoryId', 'CategoryId'], api: 'DishCategory/GetWithCount', ctl: 'DishCategory', table: 'DishCategorie', screen: 'menu-dish', label: 'Nhóm món', itemLabel: 'món', lineAssign: true };
    const tbl = APP.genericList(el, f, Object.assign({}, APP.dishListOpt, {
      list2: { item: 'món', unit: 'món', placeholder: 'Tìm tên món, mã món…', tabs, filters },
      headBtns: Store.perm(f.id).edit !== false || Store.perm(f.id).add !== false ? `<button class="btn" data-gm>${I('settings')} Quản lý nhóm</button>` : '',
      addLabel: 'Tạo món', sort: 'Name', dir: 1,
      cols: [{ k: 'Code', label: 'Mã', render: r => `<span class="dl-code">${esc(r.Code || '')}</span>` },
        { k: 'Name', label: 'Tên món', render: r => `<span class="dl-nm">${esc(r.Name || '')}</span>${r.Status === 'Inactive' ? ' ' + UI.tag('Ngừng dùng', 'gray') : ''}` },
        { k: 'DishCategoryId', label: 'Nhóm món', text: r => catName(catOf(r, 'DishCategoryId', 'CategoryId')), sortv: r => catName(catOf(r, 'DishCategoryId', 'CategoryId')), render: r => esc(catName(catOf(r, 'DishCategoryId', 'CategoryId'))) },
        { k: 'main', label: 'Nguyên liệu chính', col: false, text: r => mainOf(r).main, sortv: r => MAIN_ORDER.indexOf(mainOf(r).main), render: r => { const m = mainOf(r); return esc(m.main) + (m.mismatch ? ` <span class="tag orange" title="Tên món gợi ý ${esc(m.nameMain)}, công thức dùng chủ yếu ${esc(m.recipeMain)}">lệch tên</span>` : ''); } },
        { k: 'rcp', label: 'Công thức', col: false, text: () => '', sortv: r => mainOf(r).lines.length, render: r => { const m = mainOf(r); return m.recipe ? UI.tag(U.num(m.lines.length) + ' nguyên liệu', 'green') + (gaps.by[r.Id] ? ` <span class="tag orange" title="${esc(gapTip(r))}">thiếu hao nấu, nở</span>` : '') : UI.tag('Chưa có', 'orange'); } }]
        .filter(c => canRecipe || c.k !== 'rcp').concat(cost && canRecipe ? [{ k: 'cpp', label: 'CP NVL / suất', col: false, num: true, text: () => '', sortv: r => { const m = mainOf(r); return m.recipe && !missingPrice(r) ? APP.recipeCost(m.recipe.Id) : -1; }, render: r => { const m = mainOf(r); return !m.recipe ? '<span class="muted">–</span>' : missingPrice(r) ? '<span class="muted">thiếu giá</span>' : U.money(APP.recipeCost(m.recipe.Id)); } }] : []),
    }));
    const openG = () => APP.groupsModal(grp, id => tbl.setMulti('g', [id]));
    const gm = el.querySelector('[data-gm]'); if (gm) gm.onclick = openG;
    // KH-TEST-1.3 (D-199 i – T16): tab "Tên lệch công thức" – mỗi dòng "Sửa công thức": món đã có bản Nháp / Chờ duyệt → mở bản đó; chưa có → tạo bản nháp
    // sao chép bản đang dùng (Recipe/CreateVersion) rồi mở tab Công thức của món ở dòng nguyên liệu chính. Duyệt giữ nguyên (Phê duyệt › Công thức).
    const canFix = canRecipe && Store.perm('menu-recipe').add !== false;
    const fixRecipe = d => {
      const m = mainOf(d), open = Store.rows('Recipe').filter(r => r.DishId === d.Id && ['Draft', 'PendingApproval'].includes(r.Status));
      const mainLine = m.lines.slice().sort((a, b) => (Number(b.Quantity) || 0) - (Number(a.Quantity) || 0))[0];
      const go = () => { APP._wantTab = 'Công thức'; APP._wantTabAt = Date.now(); APP._wantRecipeIng = mainLine ? mainLine.IngredientId : null; APP._wantRecipeIngAt = Date.now(); UI.rememberRow && UI.rememberRow(d.Id); location.hash = APP.href('menu-dish-detail?id=' + encodeURIComponent(d.Id)); };
      if (open.length) { UI.toast(open[0].Status === 'Draft' ? 'Món đã có bản nháp – mở bản đó' : 'Món có bản đang chờ duyệt – mở để xem', 'info'); return go(); }
      if (!m.recipe) return go();
      Store.act('Recipe/CreateVersion', { form: { DishId: d.Id, CopyFromRecipeId: m.recipe.Id }, tables: ['Recipe', 'RecipeLine'] }).then(r => { if (!r.ok) return; UI.toast('Đã tạo bản nháp sao chép bản đang dùng – sửa dòng nguyên liệu chính rồi gửi duyệt', 'ok'); go(); });
    };
    if (canFix) APP.rowExtra(el, tr => { const d = Store.get('Dishe', tr.dataset.row); if (!d || !mainOf(d).mismatch) return; const td = tr.querySelector('.actions'); if (!td) return; td.insertAdjacentHTML('afterbegin', `<button class="btn xs orange" data-fixrc="${esc(d.Id)}" title="Tạo / mở bản nháp công thức để sửa nguyên liệu chính">Sửa công thức</button> `); td.querySelector('[data-fixrc]').onclick = e => { e.stopPropagation(); fixRecipe(d); }; });
    el.addEventListener('click', e => { if (e.target.closest('[data-gmng]')) { e.stopPropagation(); el.querySelector('#gt')._dlClose && el.querySelector('#gt')._dlClose(); openG(); } });
    const need = ['DishCategorie'].concat(canRecipe ? ['Recipe', 'RecipeLine', 'Ingredient', 'IngredientCategorie'] : []).concat(cost && canRecipe ? ['SupplierMaterial'] : []);
    if (!APP._dishLoaded) { APP._dishLoaded = true; Promise.all(need.map(t => Store.ensure(t))).then(() => { if (APP.current === 'menu-dish') { APP._restoreList = 'menu-dish'; APP.refresh(); } }); }
  });
})();

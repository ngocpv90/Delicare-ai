/* P2/P3 – Món ăn, Công thức (version trên bảng Recipe), Thực đơn dạng lịch, Phân công thực đơn */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  // FIX-E2E-1.8: không có quyền xem giá NCC (bếp, kế hoạch) → không đọc bảng giá (tránh 403 nền SupplierMaterial/GetAllData); giá vốn lấy ở nút Tính giá vốn (máy chủ).
  const ingPrice = id => { if (!canCost()) return 0; const sm = Store.rows('SupplierMaterial').filter(s => s.IngredientId === id && s.IsPreferred); return sm.length ? sm[0].UnitPrice : 0; };
  // BIZ-1.1 (D-77 a): hao hụt 2 tầng, công thức chia như file thật – sau sơ chế = tinh ÷ (1 − % chế biến); lượng mua = sau sơ chế ÷ (1 − % sơ chế).
  // % sơ chế = RecipeLine.WastePercent (trống = Ingredient.StandardWastePercent), % chế biến = RecipeLine.ExpectedWasteRate. Khớp WasteRules máy chủ.
  const pct = v => { const n = Number(v); return n > 0 && n < 100 ? n : 0; };
  // SCB-2.4 (D-161 b): dòng trỏ dạng sơ chế → % sơ chế để quy về mã gốc (ước tính trên màn: % dòng → % chuẩn mã gốc; máy chủ dùng số đo phiếu sơ chế), giá theo mã gốc.
  const rootOf = l => { const i = Store.get('Ingredient', l.IngredientId); return i && String(i.ProcessState || '').toUpperCase() === 'PREPPED' && i.SourceIngredientId ? Store.get('Ingredient', i.SourceIngredientId) : null; };
  const prepPct = l => l.WastePercent !== null && l.WastePercent !== undefined && l.WastePercent !== '' ? l.WastePercent : ((rootOf(l) || Store.get('Ingredient', l.IngredientId)) || {}).StandardWastePercent;
  const afterPrep = l => Number(l.Quantity || 0) / (1 - pct(l.ExpectedWasteRate) / 100);
  const grossQty = l => afterPrep(l) / (1 - pct(prepPct(l)) / 100);
  const canCost = () => !Store.isLive || (Store.perm('menu-recipe').access !== false && Store.perm('scm-supplier-material').access !== false);
  const recipeCost = rid => U.sum(Store.by('RecipeLine', 'RecipeId', rid), l => grossQty(l) * ingPrice((rootOf(l) || {}).Id || l.IngredientId) / 100);
  // DMTC-1.2 (D-168 c): dùng chung cho danh sách Món ăn (CP NVL / suất, tab Thiếu giá NCC) – cùng cách tính, cùng điều kiện quyền giá.
  APP.canCost = canCost; APP.recipeCost = recipeCost; APP.lineHasPrice = l => ingPrice((rootOf(l) || {}).Id || l.IngredientId) > 0;
  // ---------- Chế độ API: số liệu do server tính (giá vốn công thức, danh sách + lịch thực đơn) ----------
  // Lưu tạm theo khóa; bảng liên quan tải lại từ server (sau khi ghi) thì bỏ để hỏi lại.
  const live = { ver: {}, list: null, cal: {} };
  const overlayOpen = () => !!document.querySelector('.overlay, .drawer-wrap');
  const redraw = id => { if (APP.current === id && !overlayOpen()) APP.refresh(); };
  Store.onLoaded(t => {
    if (!t || t === 'Recipe' || t === 'RecipeLine') live.ver = {};
    if (!t || t === 'Menu' || t === 'MenuLine' || t === 'MenuAssignment') { live.list = null; live.cal = {}; }
  });
  // Recipe/GetByDishId: các phiên bản của món kèm giá vốn nguyên liệu / suất. Trả { [recipeId]: { costPerMeal, costComplete } } hoặc null khi chưa có.
  const rs = { dish: null };
  const versionCosts = dishId => {
    if (!Store.isLive || !dishId) return null;
    let c = live.ver[dishId];
    if (!c) {
      c = live.ver[dishId] = { map: null };
      Store.query('Recipe/GetByDishId', { dishId }).then(x => {
        c.map = {}; if (x.ok) x.list.forEach(v => { if (v.recipe && v.recipe.id) c.map[v.recipe.id] = v; });
        if (live.ver[dishId] === c && rs.dish === dishId) redraw('menu-recipe');
      });
    }
    return c.map;
  };
  // Menu/GetList: số dòng món, số khách được gán, số suất đã đặt của từng thực đơn.
  const menuList = () => {
    if (!Store.isLive) return null;
    let c = live.list;
    if (!c) {
      c = live.list = { map: null };
      Store.query('Menu/GetList').then(x => {
        c.map = {}; if (x.ok) x.list.forEach(it => { if (it.menu && it.menu.id) c.map[it.menu.id] = it; });
        if (live.list === c) redraw('menu-menu');
      });
    }
    return c;
  };
  // Menu/GetCalendar: lịch tuần theo loại suất kèm giá vốn / suất từng món và từng ngày.
  const menuCalendar = (menuId, mealType) => {
    if (!Store.isLive || !menuId || !mealType) return null;
    const key = menuId + '|' + mealType; let c = live.cal[key];
    if (!c) {
      c = live.cal[key] = { data: null };
      Store.query('Menu/GetCalendar', { id: menuId, mealType }).then(x => {
        c.data = x.ok ? x.data : null;
        if (live.cal[key] === c && x.ok) redraw('menu-menu');
      });
    }
    return c.data;
  };
  // Recipe/CalculateCost: bảng giá vốn nguyên liệu của một phiên bản cho số suất nhập vào.
  const costModal = r => UI.modal({
    title: 'Giá vốn nguyên liệu – ' + esc(r.VersionCode || 'V' + r.VersionNo), sub: esc(Store.label('Dishe', r.DishId)), size: 'lg',
    body: `<div class="row-flex mb"><span class="small muted">Số suất cần tính:</span><input type="number" min="1" step="1" class="input" id="ccN" value="100" style="width:120px;text-align:right"><button class="btn primary" id="ccRun">${I('calc')} Tính</button></div><div id="ccOut"></div>`,
    onMount: m => {
      const out = m.querySelector('#ccOut');
      const run = () => {
        const n = Number(m.querySelector('#ccN').value);
        if (!(n > 0)) return UI.toast('Số suất phải lớn hơn 0', 'err');
        out.innerHTML = '<div class="empty">Đang tính…</div>';
        Store.query('Recipe/CalculateCost', { id: r.Id, mealCount: n }).then(x => {
          if (!out.isConnected) return;
          if (!x.ok || !x.data) { out.innerHTML = `<div class="notice warn">${I('alert')}<div>${esc(x.message || 'Không tính được giá vốn')}</div></div>`; return; }
          const d = x.data, ls = d.listLine || [];
          out.innerHTML = `<div class="kv mb"><div><label>Giá vốn nguyên liệu / suất</label><span><b>${U.money(d.costPerMeal)}</b></span></div><div><label>Tổng cho ${U.num(d.mealCount)} suất</label><span><b>${U.money(d.totalMaterialCost)}</b></span></div></div>
            ${ls.some(l => l.portionWarning) ? `<div class="notice danger mb">${I('alert')}<div>Có nguyên liệu định lượng / suất bất thường (xem cột Ghi chú) – kiểm lại đơn vị rồi lập phiên bản mới.</div></div>` : ''}
            ${d.complete === false ? `<div class="notice warn mb">${I('alert')}<div>Có nguyên liệu chưa tính được chi phí – giá vốn đang thấp hơn thực tế.</div></div>` : ''}
            <div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>#</th><th>Nguyên liệu</th><th class="num">Định lượng / ${U.num(d.standardServings)} suất</th><th>ĐVT</th><th class="num">Đơn giá</th><th>ĐVT giá</th><th class="num">Thành tiền / ${U.num(d.standardServings)} suất</th><th>Ghi chú</th></tr></thead>
            <tbody>${ls.map((l, i) => `<tr><td>${i + 1}</td><td>${esc(l.ingredientName || Store.label('Ingredient', l.ingredientId))}</td><td class="num">${U.num(l.quantity, 3)}</td><td>${esc(Store.label('UnitMeasure', l.unitId))}</td><td class="num">${l.unitPrice == null ? '–' : U.money(l.unitPrice)}</td><td>${l.priceUnitId ? esc(Store.label('UnitMeasure', l.priceUnitId)) : '–'}</td><td class="num">${l.amount == null ? '–' : U.money(l.amount)}</td><td>${l.warning ? `<span class="warn small">${esc(l.warning)}</span>` : ''}${l.portionWarning ? `<span class="bad small">${l.warning ? '<br>' : ''}Định lượng bất thường: ${esc(l.portionWarning)} – kiểm lại đơn vị</span>` : ''}</td></tr>`).join('') || '<tr><td colspan="8" class="empty">Công thức chưa có nguyên liệu</td></tr>'}</tbody></table></div>`;
        });
      };
      m.querySelector('#ccRun').onclick = run; run();
    }
  });
  // ---------- Công thức & phiên bản ----------
  // FIX-E2E-1.6 (D-163 f – #17): nguyên liệu thực phẩm (bỏ nhóm vật tư / bao bì / hóa chất / dụng cụ – PROPOSED theo tên nhóm), sắp theo tên.
  const NON_FOOD = /vật tư|bao bì|hóa chất|hoá chất|dụng cụ|tiêu hao|vệ sinh|văn phòng/i;
  APP.foodIngredients = () => Store.rows('Ingredient').filter(i => i.Status !== 'Inactive' && !NON_FOOD.test(Store.label('IngredientCategorie', i.IngredientCategoryId || i.CategoryId) || ''))
    .sort((a, b) => String(a.Name || '').localeCompare(String(b.Name || ''), 'vi'));
  // SCB-2.4 (D-161 b, D-163 #17): ô nguyên liệu của công thức – bỏ mã Đã nấu (hàng dư) và mã thô đã có dạng sơ chế (dòng công thức trỏ dạng sơ chế; máy chủ cũng chặn khi bật sơ chế).
  APP.recipeIngredients = () => {
    const all = APP.foodIngredients(), hasPrepped = new Set(all.filter(i => String(i.ProcessState || '').toUpperCase() === 'PREPPED' && i.SourceIngredientId).map(i => i.SourceIngredientId));
    return all.filter(i => { const ps = String(i.ProcessState || 'RAW').toUpperCase(); return ps !== 'COOKED' && !(ps === 'RAW' && hasPrepped.has(i.Id)); });
  };
  const isPrepped = i => !!i && String(i.ProcessState || '').toUpperCase() === 'PREPPED' && !!i.SourceIngredientId;
  // Thêm nguyên liệu vào công thức (màn Công thức, chế độ API): ô gõ tìm, ĐVT tự theo nguyên liệu, % sơ chế mặc định theo nguyên liệu.
  // FIX-E2E-1.8: mở hộp thoại khi danh sách nguyên liệu đã tải xong (trước đây bấm sớm → ô tìm trống).
  function addLineModal(rid) { return Store.ensure('Ingredient').then(() => addLineModalNow(rid)); }
  function addLineModalNow(rid) {
    const ings = APP.recipeIngredients(), lines = Store.by('RecipeLine', 'RecipeId', rid);
    const pick = v => { const code = String(v || '').split(' · ').pop(); return ings.find(i => i.Code === code) || ings.find(i => (i.Name || '').toLowerCase() === String(v || '').trim().toLowerCase()); };
    UI.modal({ title: 'Thêm nguyên liệu vào công thức', size: 'sm',
      body: `<div class="field"><label>Nguyên liệu <span class="req">*</span></label><input class="input" id="alIng" placeholder="Gõ tên hoặc mã nguyên liệu (không cần dấu)" autocomplete="off"></div>
        <div class="form-grid"><div class="field"><label>Định lượng tinh /100 suất <span class="req">*</span></label><input class="input" id="alQ" type="number" step="any" min="0"></div>
        <div class="field"><label>Đơn vị tính</label><input class="input" id="alU" readonly placeholder="(theo nguyên liệu)"></div>
        <div class="field" id="alWf"><label>Hao hụt sơ chế % <small class="muted">(nhặt, gọt, rửa)</small></label><input class="input" id="alW" type="number" step="any" min="0" max="99" placeholder="(theo nguyên liệu)"></div>
        <div class="field"><label>Hao hụt chế biến % <small class="muted">(khi nấu)</small></label><input class="input" id="alE" type="number" step="any" min="0" max="99" value="0"></div></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="alOk">Thêm</button>',
      onMount: (m, close) => {
        const g = s => m.querySelector(s);
        // DMTC-1 (D-168): gợi ý tìm không dấu thay datalist – chọn vẫn ghi "Tên · Mã" như trước.
        UI.suggest(g('#alIng'), ings.map(i => ({ value: (i.Name || '') + ' · ' + (i.Code || ''), text: i.Name || '', sub: i.Code || '' })));
        g('#alIng').onchange = () => { const i = pick(g('#alIng').value); g('#alU').value = i ? Store.label('UnitMeasure', i.BaseUnitId || i.BaseUomId) : ''; g('#alW').placeholder = i && i.StandardWastePercent != null ? 'theo nguyên liệu: ' + U.num(i.StandardWastePercent) + '%' : '(theo nguyên liệu)';
          // SCB-2.4: dạng sơ chế – hao hụt sơ chế lấy theo số cân phiếu sơ chế, không nhập ở công thức.
          g('#alWf').style.display = isPrepped(i) ? 'none' : ''; if (isPrepped(i)) g('#alW').value = ''; };
        g('#alOk').onclick = () => {
          const i = pick(g('#alIng').value), q = g('#alQ').value;
          if (!i) return UI.toast('Chọn nguyên liệu trong danh sách', 'err');
          if (lines.some(l => l.IngredientId === i.Id)) return UI.toast('Nguyên liệu đã có trong công thức', 'warn');
          if (!(Number(q) > 0)) return UI.toast('Nhập định lượng lớn hơn 0', 'err');
          const unit = i.BaseUnitId || i.BaseUomId || null, w = g('#alW').value;
          Store.act('RecipeLine/Insert', { form: { RecipeId: rid, IngredientId: i.Id, Quantity: q, UnitId: unit, UomId: unit, ExpectedWasteRate: g('#alE').value || 0, WastePercent: w === '' ? '' : w, SequenceNo: lines.length + 1, SortOrder: lines.length + 1 }, tables: ['RecipeLine'] })
            .then(x => { if (x.ok) { close(); UI.toast('Đã thêm nguyên liệu', 'ok'); APP.refresh(); } });
        };
      } });
  }
  APP.register('menu-recipe', (el, f) => {
    // CT-1 (D-181 a): bỏ màn Công thức chế biến – link cũ / thẻ việc / bot (#/menu-recipe[?id=<công thức>]) mở chi tiết món › tab Công thức; không có id → Món ăn.
    if (Store.isLive) {
      const rid = APP.params && APP.params.id;
      el.innerHTML = '<div class="muted small">Đang mở công thức…</div>';
      // Lúc tải trang khung Angular có thể chuẩn hóa địa chỉ và vẽ lại màn KHÔNG còn ?id= → nhớ lượt mở có id (5 giây) và chờ lượt tra cứu đó, không về danh sách.
      if (rid) APP._rtGo = { rid, at: Date.now() };
      const open = dish => { APP._rtGo = null; if (!dish) return APP.go('menu-dish'); APP._wantTab = 'Công thức'; APP._wantTabAt = Date.now(); location.replace(APP.href('menu-dish-detail?id=' + encodeURIComponent(dish))); };
      // SX-1 (D-191 b): thẻ việc "Món chờ công thức" / Bếp hôm nay / Kế hoạch sản xuất mở theo món (#/menu-recipe?dishId=<món>).
      const did = APP.params && APP.params.dishId;
      if (did && !rid) return open(did);
      if (!rid) { if (!(APP._rtGo && Date.now() - APP._rtGo.at < 5000)) setTimeout(() => open(null)); return; }
      Store.query('Recipe/GetById', { id: rid }).then(x => { if (APP._rtGo && APP._rtGo.rid === rid) open(x && x.ok && x.data ? (x.data.dishId || x.data.DishId) : null); });
      return;
    }
    const perm = Store.perm(f.id);
    const dishes = Store.rows('Dishe');
    if (!rs.dish) rs.dish = dishes[0].Id;
    const recs = Store.by('Recipe', 'DishId', rs.dish).sort((a, b) => b.VersionNo - a.VersionNo);
    const d = Store.get('Dishe', rs.dish);
    const vc = versionCosts(rs.dish);   // chế độ API: giá vốn / suất do server tính
    el.innerHTML = APP.header(f, perm.add === false ? '' /* FIX-E2E-1.8: chỉ xem (kế hoạch) – ẩn nút tạo phiên bản */ : `<button class="btn primary" id="rNew">${I('plus')} Tạo phiên bản mới</button>`) + `
    <div class="grid rcp-layout">
      <div class="card panel" style="min-width:0"><input class="input" style="width:100%" placeholder="Tìm món…" id="rQ"><div class="tlist mt" id="rList">${dishes.map(x => { const n = Store.by('Recipe', 'DishId', x.Id); const pend = n.some(r => ['Draft', 'PendingApproval'].includes(r.Status)); return `<div class="titem ${x.Id === rs.dish ? 'active' : ''}" data-dish="${x.Id}" data-s="${esc(x.Name.toLowerCase())}"><div><b style="font-family:inherit">${esc(x.Name)}</b><small>${esc(x.Code)} · ${n.length} phiên bản</small></div>${pend ? '<span class="n tag orange">chờ</span>' : ''}</div>`; }).join('')}</div></div>
      <div style="min-width:0">
        <div class="card panel mb"><div class="spread"><div><h2>${esc(d.Name)}${Store.isLive && APP.detailHref ? ` <a class="small" href="${APP.detailHref('Dishe', d.Id)}">Mở trang món</a>` : ''}</h2><div class="small muted">${esc(d.Description || '')}</div></div><div class="row-flex">${UI.tag(Store.label('DishCategorie', d.DishCategoryId))} ${UI.badge(d.Status, 'Dishe', 'Status')}</div></div>
          ${Store.isLive ? '' : `<div class="notice info mt small">${I('database')}<div><b>Không tạo bảng RecipeVersion.</b> Mỗi phiên bản là một dòng <code>Recipe</code> cùng <code>DishId</code>, phân biệt bằng <code>VersionNo</code>/<code>VersionCode</code>; hiệu lực <code>EffectiveFrom/To</code>; duyệt <code>ApprovedBy/At</code>; khóa <code>LockedAt/By</code> + <code>SnapshotJson</code>.</div></div>`}</div>
        ${recs.map(r => { const lines = Store.by('RecipeLine', 'RecipeId', r.Id); const cost = recipeCost(r.Id); return `<div class="card panel mb"><div class="spread"><div><b>${esc(r.VersionCode || 'V' + r.VersionNo)}</b> · Phiên bản ${r.VersionNo} ${UI.badge(r.Status, 'Recipe', 'Status')} ${r.IsActive ? '<span class="tag green">Đang áp dụng</span>' : ''}<div class="small muted">Hiệu lực ${U.date(r.EffectiveFrom) || '–'} → ${U.date(r.EffectiveTo) || 'nay'} · Tỷ lệ thành phẩm ${U.num(r.YieldPercent)}% · ${r.ApprovedAt ? 'Duyệt ' + U.dt(r.ApprovedAt) : 'Chưa duyệt'}${r.LockedAt ? ' · Khóa ' + U.dt(r.LockedAt) : ''}</div></div>
          <div class="row-flex">${r.Status === 'Draft' && perm.edit !== false /* FIX-E2E-1.7: chỉ người lập / sửa công thức (bếp trưởng) – kế hoạch chỉ xem */ ? `<button class="btn sm orange" data-sub="${r.Id}">Gửi duyệt</button><button class="btn sm" data-addl="${r.Id}">${I('plus')} Thêm nguyên liệu</button>` : ''}${r.Status === 'Approved' && Store.canApprove('menu-recipe') ? `<button class="btn sm primary" data-lock="${r.Id}">${I('key')} Áp dụng</button>` : ''}${r.Status === 'PendingApproval' ? `<a class="btn sm" href="${APP.href('wf-inbox')}">Xem hộp phê duyệt →</a>` : ''}${Store.isLive ? `<button class="btn sm" data-cost="${r.Id}">${I('calc')} Tính giá vốn</button>` : ''}<button class="btn sm" data-open="Recipe" data-id="${r.Id}">${I('eye')}</button></div></div>
          <div class="table-wrap mt"><table class="table dc-table dt"><thead><tr><th>#</th><th>Nguyên liệu</th><th class="num">Định lượng tinh /100 suất</th><th>ĐVT</th><th class="num">Hao hụt chế biến %</th><th class="num">Sau sơ chế</th><th class="num">Hao hụt sơ chế %</th><th class="num">Lượng mua (trước sơ chế)</th><th class="num">Giá NCC ưu tiên</th><th class="num">Chi phí /100 suất</th>${(r.Status === 'Draft' && perm.edit !== false) ? '<th></th>' : ''}</tr></thead><tbody>${lines.map((l, i) => `<tr><td>${l.SequenceNo || i + 1}</td><td>${esc(Store.label('Ingredient', l.IngredientId))}</td><td class="num">${(r.Status === 'Draft' && perm.edit !== false) ? `<input type="number" step="any" class="input" style="width:90px;text-align:right" data-rl="${l.Id}" value="${l.Quantity}">` : U.num(l.Quantity, 3)}</td><td>${esc(Store.label('UnitMeasure', l.UnitId))}</td><td class="num">${U.num(l.ExpectedWasteRate)}</td><td class="num">${U.num(afterPrep(l), 3)}</td><td class="num">${U.num(prepPct(l))}${(l.WastePercent === null || l.WastePercent === undefined || l.WastePercent === '') && prepPct(l) ? '<span class="sub">theo NL</span>' : ''}</td><td class="num"><b>${U.num(grossQty(l), 3)}</b></td><td class="num">${U.money(ingPrice((rootOf(l) || {}).Id || l.IngredientId))}</td><td class="num">${U.money(grossQty(l) * ingPrice((rootOf(l) || {}).Id || l.IngredientId))}</td>${(r.Status === 'Draft' && perm.edit !== false) ? `<td><button class="btn xs danger" data-rmv="${l.Id}">${I('trash')}</button></td>` : ''}</tr>`).join('')}</tbody></table></div>
          ${Store.isLive ? (() => { const v = vc && vc[r.Id]; return `<div class="spread mt small"><span class="muted">Giá vốn nguyên liệu / suất theo giá nhà cung cấp ưu tiên${v && v.costComplete === false ? ' · <span class="warn">còn nguyên liệu thiếu giá hoặc thiếu quy đổi đơn vị</span>' : ''}</span><b>${v ? U.money(v.costPerMeal) : vc ? U.money(cost) : '…'} / suất</b></div>`; })() : `<div class="spread mt small"><span class="muted">Chi phí NVL ước tính / suất = Σ(Quantity × giá) ÷ 100</span><b>${U.money(cost)} / suất</b></div>`}</div>`; }).join('') || '<div class="card panel empty">Món chưa có công thức</div>'}
      </div></div>`;
    // FIX-E2E-1.6 (#56): lọc xong mà món đang xem không còn trong kết quả → tự mở món đầu tiên của kết quả.
    el.querySelector('#rQ').oninput = e => {
      const q = e.target.value.toLowerCase(); let first = null, cur = false;
      el.querySelectorAll('[data-dish]').forEach(x => { const ok = x.dataset.s.includes(q); x.style.display = ok ? '' : 'none'; if (ok && !first) first = x.dataset.dish; if (ok && x.dataset.dish === rs.dish) cur = true; });
      if (q && !cur && first) { rs.dish = first; rs.q = e.target.value; APP.refresh(); }
    };
    if (rs.q) { const qi = el.querySelector('#rQ'); qi.value = rs.q; qi.dispatchEvent(new Event('input')); qi.focus(); rs.q = null; }
    el.querySelectorAll('[data-dish]').forEach(x => x.onclick = () => { rs.dish = x.dataset.dish; APP.refresh(); });
    el.querySelectorAll('[data-rl]').forEach(inp => inp.onchange = () => { Store.update('RecipeLine', inp.dataset.rl, { Quantity: Number(inp.value) }); UI.toast('Đã cập nhật định lượng', 'ok'); APP.refresh(); });
    el.querySelectorAll('[data-rmv]').forEach(b => b.onclick = () => { Store.remove('RecipeLine', b.dataset.rmv); APP.refresh(); });
    el.querySelectorAll('[data-addl]').forEach(b => b.onclick = () => Store.isLive ? addLineModal(b.dataset.addl) : UI.form('RecipeLine', null, { title: 'Thêm nguyên liệu vào công thức', fields: ['IngredientId', 'Quantity', 'UnitId', 'ExpectedWasteRate', 'WastePercent', 'SequenceNo', 'PreparationNote'], defaults: { RecipeId: b.dataset.addl, SortOrder: 99 }, onSave: () => APP.refresh() }));
    el.querySelectorAll('[data-cost]').forEach(b => b.onclick = () => costModal(Store.get('Recipe', b.dataset.cost)));
    // Gửi duyệt – chế độ API: Recipe/Submit (Nháp → Chờ duyệt, backend tạo yêu cầu duyệt phiên bản công thức).
    el.querySelectorAll('[data-sub]').forEach(b => b.onclick = () => {
      const id = b.dataset.sub, r = Store.get('Recipe', id);
      if (!Store.by('RecipeLine', 'RecipeId', id).length) return UI.toast('Công thức phải có ít nhất 1 nguyên liệu', 'err');
      // BIZ-2.3: chọn ngày áp dụng khi gửi – duyệt cấp cuối là khóa & áp dụng luôn.
      UI.modal({ title: 'Gửi duyệt phiên bản ' + esc(r.VersionCode || 'V' + r.VersionNo), size: 'sm',
        body: `<p style="margin-top:0">Sau khi gửi không sửa được định lượng cho tới khi có kết quả duyệt. <b>Duyệt xong là khóa và áp dụng ngay</b> từ ngày dưới đây (phiên bản đang dùng ngừng áp dụng, giá thành chuẩn tính lại).</p><div class="field"><label>Áp dụng từ ngày <span class="req">*</span></label><input type="date" class="input" id="sbFrom" value="${esc(U.addDays(Store.ctx.date, 1))}"></div>`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn orange" id="sbOk">Gửi duyệt</button>`,
        onMount: (m, close) => m.querySelector('#sbOk').onclick = () => { const from = m.querySelector('#sbFrom').value; if (!from) return UI.toast('Chọn ngày áp dụng', 'err'); close();
        Store.act('Recipe/Submit', { form: { id, effectiveFrom: from }, tables: ['Recipe', 'ApprovalRequest', 'ApprovalStep', 'ApprovalItem'], demo: () => { Store.update('Recipe', id, { Status: 'PendingApproval' }); APP.submitApproval('RECIPE_VERSION', 'Recipe', id, [['Quản lý bếp']], 'Duyệt phiên bản công thức'); } })
          .then(x => { if (!x.ok) return; if (!x.demo) { const w = x.res && /Cảnh báo/.test(x.res.responseMessage || '') ? x.res.responseMessage : ''; UI.toast(w ? esc(w) : 'Đã gửi duyệt phiên bản công thức – duyệt xong tự áp dụng', w ? 'warn' : 'ok'); } APP.refresh(); }); } });
    });
    // Khóa & áp dụng – chế độ API: Recipe/Lock (chỉ bản Đã duyệt; bản đang dùng ngừng áp dụng, tính lại giá thành chuẩn của món).
    el.querySelectorAll('[data-lock]').forEach(b => b.onclick = () => {
      const r = Store.get('Recipe', b.dataset.lock);
      UI.modal({
        title: 'Áp dụng ' + esc(r.VersionCode || 'V' + r.VersionNo), size: 'sm',
        body: `<p style="margin-top:0">${Store.isLive ? 'Phiên bản đang dùng của món sẽ ngừng áp dụng từ ngày trước đó và giá thành chuẩn được tính lại. Sau khi khóa không sửa được công thức.' : 'Khóa phiên bản này và áp dụng? Phiên bản đang dùng sẽ chuyển Obsolete và EffectiveTo = hôm trước ngày áp dụng.'}</p><div class="field"><label>Áp dụng từ ngày <span class="req">*</span></label><input type="date" class="input" id="lkFrom" value="${esc(Store.ctx.date)}"></div>`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="lkOk">${I('key')} Áp dụng</button>`,
        onMount: (m, close) => m.querySelector('#lkOk').onclick = () => {
          const from = m.querySelector('#lkFrom').value; if (!from) return UI.toast('Chọn ngày áp dụng', 'err');
          Store.act('Recipe/Lock', { form: { Id: r.Id, EffectiveFrom: from }, tables: ['Recipe', 'StandardCost', 'Dishe'], demo: () => {
            Store.by('Recipe', 'DishId', r.DishId).filter(x => x.IsActive && x.Id !== r.Id).forEach(x => Store.update('Recipe', x.Id, { IsActive: 0, Status: 'Obsolete', EffectiveTo: U.addDays(from, -1) }));
            Store.update('Recipe', r.Id, { Status: 'Locked', IsActive: 1, LockedAt: U.iso(new Date()), LockedBy: Store.user.id, EffectiveFrom: from, SnapshotJson: JSON.stringify(Store.by('RecipeLine', 'RecipeId', r.Id).map(l => ({ i: l.IngredientId, q: l.Quantity }))) });
          } }).then(x => { if (!x.ok) return; close(); UI.toast('Đã khóa & áp dụng phiên bản ' + esc(r.VersionCode || ''), 'ok'); APP.refresh(); });
        }
      });
    });
    // Tạo phiên bản mới – chế độ API: Recipe/CreateVersion (bản nháp, chép định lượng từ phiên bản mới nhất; backend chặn khi món còn bản nháp / chờ duyệt).
    if (el.querySelector('#rNew')) el.querySelector('#rNew').onclick = () => {
      const last = recs[0];
      Store.act('Recipe/CreateVersion', { form: { DishId: rs.dish, CopyFromRecipeId: last ? last.Id : null }, tables: ['Recipe', 'RecipeLine'], demo: () => {
        const v = (last ? last.VersionNo : 0) + 1;
        const r = Store.add('Recipe', { DishId: rs.dish, VersionNo: v, VersionCode: d.Code + '-V' + v, YieldPercent: last ? last.YieldPercent : 92, YieldQuantity: 100, StandardOutputQty: 100, YieldUnitId: last && last.YieldUnitId, Status: 'Draft', IsActive: 0, Instructions: last && last.Instructions, Note: 'Sao chép từ ' + (last ? last.VersionCode : '') });
        if (last) Store.by('RecipeLine', 'RecipeId', last.Id).forEach(l => Store.add('RecipeLine', { RecipeId: r.Id, IngredientId: l.IngredientId, Quantity: l.Quantity, UnitId: l.UnitId, WastePercent: l.WastePercent, YieldPercent: l.YieldPercent, SequenceNo: l.SequenceNo, SortOrder: l.SortOrder }));
        UI.toast('Đã tạo phiên bản nháp ' + esc(r.VersionCode) + ' (sao chép định lượng)', 'ok');
      } }).then(x => { if (!x.ok) return; if (!x.demo) UI.toast('Đã tạo phiên bản nháp ' + esc((x.data && x.data.versionCode) || '') + (last ? ' (sao chép định lượng)' : ''), 'ok'); APP.refresh(); });
    };
  });
  // ---------- UI-6.11 (D-89): Thực đơn tuần – hệ thống tự lập nháp, bếp chỉ sửa chỗ được đánh dấu (mô phỏng menu-week-mockup.html) ----------
  // Tuần ◀ ▶ (mặc định tuần sau) · 1 thực đơn chung / tuần (D-90) · 4 bước · 4 chỉ số · lưới buổi → lựa chọn (giá vốn + FC%) → nhóm món × 7 ngày ·
  // bấm ô → 5 gợi ý (Enter lưu + sang ngày kế, Delete xóa, gõ để tìm) · ⋯ Điền cả hàng · Chép ngày · Gửi duyệt khóa khi còn đánh dấu.
  const mw = { week: '', data: null, key: '', tab: 'cal', closed: new Set(), focus: -1, hist: null, q: '', meals: new Set(), flags: new Set() };
  const MW_DOW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  // RESP-1.5: khung chọn / đổi món luôn nằm trong màn – mở xuống nếu đủ chỗ (≥ 380 px hoặc nhiều hơn phía trên), không thì mở lên trên ô;
  // cao tối đa = phần còn trống, cuộn trong khung; không tràn mép phải / trái (điện thoại, máy tính bảng dọc).
  const mwTouch = () => matchMedia('(hover: none)').matches;
  function mwPlace(pop, r, w) {
    const below = innerHeight - r.bottom - 12, above = r.top - 12;
    pop.style.left = (Math.max(8, Math.min(r.left, innerWidth - w - 8)) + scrollX) + 'px'; pop.style.maxWidth = 'calc(100vw - 16px)'; pop.style.overflowY = 'auto';
    if (below >= 380 || below >= above) { pop.style.top = (r.bottom + scrollY + 4) + 'px'; pop.style.transform = ''; pop.style.maxHeight = below + 'px'; }
    else { pop.style.top = (r.top + scrollY - 4) + 'px'; pop.style.transform = 'translateY(-100%)'; pop.style.maxHeight = above + 'px'; }
  }
  const MW_FLAG = { EMPTY: ['mw-empty', 'Ô trống'], NO_RECIPE: ['mw-norec', 'Món chưa có công thức khóa'], DUPLICATE: ['mw-dup', 'Món chính trùng trong 7 ngày'] };
  const mwMonday = d => { const x = new Date(d + 'T00:00'); return U.addDays(d, -((x.getDay() + 6) % 7)); };
  const mwNum = v => v === null || v === undefined ? '–' : U.num(v);
  function mwLoad(el, f, force) {
    const key = mw.week;
    if (!force && mw.key === key && mw.data) return Promise.resolve(mw.data);
    mw.key = key;
    return Store.query('Menu/GetWeek', { WeekStart: mw.week }).then(x => { if (mw.key !== key) return null; mw.data = x.ok ? x.data : null; if (!x.ok) UI.toast(esc(x.message || 'Không tải được thực đơn tuần'), 'err'); return mw.data; });
  }
  // TDT-1 (D-179): khuôn màn Nguyên liệu – đầu trang = tên + "?" + nhãn trạng thái / hạn + 1 nút chính theo bước + ⋯ (respHead);
  // tab trong khung (Lịch tuần · n cần xử lý / Đổi món · n chờ duyệt / Duyệt & lịch sử); thanh công cụ một hàng: tìm món → Tuần ‹ › → Buổi → Cần xử lý · n + ↓ → FC TB.
  // Lọc chỉ ẩn / hiện hàng, không đổi dữ liệu; lưới, hộp gợi ý, chép ngày, Điền cả hàng, đổi món sau công bố giữ nguyên (D-179 e).
  const MW_NEED = [['EMPTY', 'Ô trống', 'emptyCells'], ['NO_RECIPE', 'Món chưa có công thức khóa', 'missingRecipe'], ['FC', 'Suất FC vượt mục tiêu', 'fcOver'], ['DUPLICATE', 'Món chính trùng trong 7 ngày', 'duplicateMain']];
  const mwNeed = d => d && d.menuId ? (d.emptyCells || 0) + (d.missingRecipe || 0) + (d.fcOver || 0) + (d.duplicateMain || 0) : 0;
  const mwDow = s => MW_DOW[(new Date(U.day(s) + 'T00:00').getDay() + 6) % 7];
  function menuWeek(el, f, keep) {
    if (!keep) {
      // Địa chỉ: ?week=YYYY-MM-DD (tuần chứa ngày) · ?tab=cal|chg|hist · ?flag=need (mọi loại) hoặc EMPTY,NO_RECIPE,FC,DUPLICATE – cho thẻ việc / bot nhắc.
      const hp = Object.fromEntries(new URLSearchParams(location.hash.split('?')[1] || ''));
      if (/^\d{4}-\d{2}-\d{2}$/.test(hp.week || '')) { const w = mwMonday(hp.week); if (w !== mw.week) { mw.week = w; mw.data = null; mw.hist = null; } }
      if (['cal', 'chg', 'hist'].includes(hp.tab)) mw.tab = hp.tab;
      if (hp.flag) { mw.tab = 'cal'; mw.flags = new Set(hp.flag === 'need' ? MW_NEED.map(x => x[0]) : hp.flag.split(',').filter(k => MW_NEED.some(x => x[0] === k))); }
    }
    if (!mw.week) mw.week = U.addDays(mwMonday(Store.ctx.date), 7);
    el.innerHTML = APP.header(f, `<button class="btn primary hide" id="mwMain"></button><button class="btn hide" id="mwXlsOut">${I('down')} Tải mẫu Excel</button><button class="btn hide" id="mwXlsIn">${I('file')} Tải Excel lên</button><button class="btn hide" id="mwExp">${I('export')} Xuất gửi khách</button><button class="btn hide" id="mwNow">Về tuần sau</button>`, { noNote: true, noSub: true }) + `
      <div class="card panel dl-card dl-in ow4-card mw2-card"><div class="tabs dl-tabs" id="mwTabs" role="tablist"></div><div id="mwTool"></div><div id="mwBody"><div class="muted small ow4-pad">Đang tải…</div></div><input type="file" id="mwXlsFile" accept=".xlsx" hidden></div>`;
    const h1 = el.querySelector('.page-heading h1'); if (h1) h1.insertAdjacentHTML('beforeend', '<span id="mwCut" class="ow4-cut mw-cut"></span>');
    const g = s => el.querySelector(s);
    g('#mwNow').onclick = () => mwGo(el, f, U.addDays(mwMonday(Store.ctx.date), 7));
    g('#mwXlsOut').onclick = () => Store.download('Menu/GetWeekTemplate', { WeekStart: mw.week });
    const fileIn = g('#mwXlsFile');
    g('#mwXlsIn').onclick = () => fileIn.click();
    fileIn.onchange = () => { const fl = fileIn.files[0]; fileIn.value = ''; if (fl && mw.data && mw.data.menuId) mwImport(el, f, fl); };
    g('#mwExp').onclick = () => mw.data && mw.data.menuId && Store.download('Menu/ExportForCustomer', { id: mw.data.menuId });
    g('#mwMain').onclick = () => mwMain(el, f);
    if (mw.data) mwDraw(el, f); else { mwHead(el, f); mwTool(el, f); }
    mwLoad(el, f).then(() => el.isConnected && mwDraw(el, f));
  }
  const mwGo = (el, f, w) => { mw.week = w; mw.data = null; mw.focus = -1; mw.hist = null; menuWeek(el, f, true); };
  // Nút chính theo bước + vai trò (D-179 b) – dùng lại các lệnh cũ: CreateWeek / SubmitWeek / Approve / Publish / sang Đăng ký suất tuần.
  function mwMainState(f) {
    const d = mw.data, perm = Store.perm(f.id), canEdit = perm.edit !== false, canApprove = Store.canApprove(f.id);
    if (!d) return null;
    if (!d.menuId) return perm.add !== false ? { act: 'create', label: `${I('plus')} Tạo thực đơn tuần` } : null;
    // MENU-FC: máy chủ cho gửi / duyệt khi chỉ còn FC vượt (cờ MenuFcBlocksSubmit = false) → nút mở, ghi số suất FC vượt để COO xem khi duyệt.
    const fcWarn = d.canSubmit && (d.fcOver || 0) > 0;
    const n = (d.emptyCells || 0) + (d.missingRecipe || 0) + (fcWarn ? 0 : (d.fcOver || 0)), more = n ? ` (còn ${U.num(n)} việc)` : fcWarn ? ` · ${U.num(d.fcOver)} suất FC vượt` : '', tip = n ? `Còn ${d.emptyCells} ô trống · ${d.missingRecipe} món thiếu công thức · ${d.fcOver} suất FC vượt – xử lý hết mới gửi / duyệt được` : fcWarn ? `${d.fcOver} suất FC vượt mục tiêu ${d.fcTargetPct} % – vẫn gửi / duyệt được, người duyệt xem FC từng ô trước khi duyệt` : '';
    if (d.status === 'Draft') {
      if (canApprove && (d.canSubmit || !canEdit)) return { act: 'approve', label: `${I('check')} Duyệt${more}`, off: !d.canSubmit, tip };
      if (canEdit) return { act: 'submit', label: `${I('approve')} Gửi duyệt${more}`, off: !d.canSubmit, tip };
      return null;
    }
    if (d.status === 'Approved') return canApprove ? { act: 'publish', label: `${I('approve')} Công bố` } : null;
    if (d.status === 'Published' && Store.perm('crm-order-week').access !== false) return { act: 'slip', label: `${I('down')} Gửi phiếu đăng ký` };
    return null;
  }
  function mwMain(el, f) {
    const s = mwMainState(f), d = mw.data; if (!s || s.off) return;
    const reload = msg => { UI.toast(msg, 'ok'); mwLoad(el, f, true).then(() => el.isConnected && mwDraw(el, f)); };
    if (s.act === 'create') return mwCreate(el, f);
    // MENU-FC-1 (D-196): Gửi duyệt khi còn FC vượt → hộp tóm tắt + ô ghi chú cho COO (không bắt buộc, MenuActionRequest.Note); Duyệt → COO thấy số suất vượt, cao nhất, bảng chi tiết, ghi chú người gửi.
    const fcBox = d.fcOver > 0 ? `<div class="notice warn mt small">${I('alert')}<div><b>${esc(d.fcOverSummary || U.num(d.fcOver) + ' suất FC vượt mục tiêu')}</b>Chỉ cảnh báo – vẫn gửi / duyệt được.</div></div>` : '';
    if (s.act === 'submit') return UI.confirm(`Gửi COO duyệt thực đơn <b>${esc(d.menuCode)}</b>?${fcBox}`, note => Store.act('Menu/SubmitWeek', { form: { Id: d.menuId, Note: note || null } }).then(x => { if (x.ok) { if (x.data) mw.data = x.data; reload(esc(x.res.responseMessage || 'Đã gửi duyệt')); } }),
      { ok: 'Gửi duyệt', input: 'Ghi chú cho COO (không bắt buộc)', placeholder: d.fcOver > 0 ? 'Vì sao giữ các suất FC vượt (vd. món đặc biệt, giá bán tăng từ tuần sau…)' : '' });
    if (s.act === 'approve') return UI.confirm(`Duyệt thực đơn <b>${esc(d.menuCode)}</b>?${fcBox}${d.submitNote ? `<div class="small mt"><b>Ghi chú người gửi:</b> ${esc(d.submitNote)}</div>` : ''}${d.fcOver > 0 ? mwFcTable(d) + '<div class="small muted mt">Hệ thống lưu vết "Duyệt với ' + U.num(d.fcOver) + ' suất FC vượt mục tiêu".</div>' : ''}`,
      () => Store.act('Menu/Approve', { form: { Id: d.menuId }, tables: ['Menu'] }).then(x => { if (x.ok) reload('Đã duyệt'); }), { ok: 'Duyệt', title: d.fcOver > 0 ? 'Duyệt thực đơn còn suất FC vượt' : undefined, size: d.fcOver > 0 ? 'md' : 'sm' });
    if (s.act === 'publish') return UI.confirm(`Công bố thực đơn <b>${esc(d.menuCode)}</b>? Khách đăng ký suất theo thực đơn này.`, () => Store.act('Menu/Publish', { form: { Id: d.menuId }, tables: ['Menu'] }).then(x => { if (x.ok) reload('Đã công bố'); }), { ok: 'Công bố' });
    if (s.act === 'slip') return APP.go('crm-order-week?week=' + mw.week);
  }
  function mwHead(el, f) {
    const d = mw.data, g = s => el.querySelector(s), edit = Store.perm(f.id).edit !== false && d && d.menuId && d.editable;
    const s = mwMainState(f), main = g('#mwMain');
    if (main) { main.classList.toggle('hide', !s); if (s) { main.innerHTML = s.label; main.disabled = !!s.off; main.title = s.tip || ''; const og = s.act === 'approve' || s.act === 'publish'; main.classList.toggle('orange', og); main.classList.toggle('primary', !og); } }
    g('#mwXlsOut').classList.toggle('hide', !edit); g('#mwXlsIn').classList.toggle('hide', !edit);
    g('#mwExp').classList.toggle('hide', !(d && d.menuId && (d.status === 'Approved' || d.status === 'Published')));
    g('#mwNow').classList.toggle('hide', mw.week === U.addDays(mwMonday(Store.ctx.date), 7));
    const cut = g('#mwCut'); if (!cut) return;
    if (!d) { cut.innerHTML = ''; return; }
    const pub = d.publishDeadline ? `Công bố trước ${mwDow(d.publishDeadline)} ${U.date(U.day(d.publishDeadline)).slice(0, 5)}` : '';
    const lock = d.lockAt ? `khóa sửa ${mwDow(d.lockAt)} ${U.date(String(d.lockAt).slice(0, 10)).slice(0, 5)} ${String(d.lockAt).slice(11, 16)}` : '';
    const st = { Draft: 'orange', Approved: 'blue', Published: 'green', Expired: 'gray' }[d.status] || 'gray';
    const badge = d.menuId ? `<span class="badge ${st}" title="${esc(d.menuCode || '')}">${esc(d.statusName || '')}</span>` : '<span class="badge gray">Chưa có thực đơn</span>';
    const dl = d.lockNote ? `<span class="ow3-tag od-x2" title="${esc(d.lockNote)}">Đã khóa sửa – chỉ đổi món có duyệt</span>`
      : d.status === 'Published' || d.status === 'Expired' ? '' : `<span class="ow3-tag" title="Thứ Hai 06:00 hệ thống tự lập nháp tuần sau (chu kỳ 4 tuần) – bếp sửa ô được đánh dấu, gửi duyệt, COO duyệt, công bố trước thứ Năm; khóa sửa để chốt đơn mua tuần.">${esc([pub, lock].filter(Boolean).join(' · '))}</span>`;
    cut.innerHTML = badge + dl;
  }
  function mwDraw(el, f) {
    const d = mw.data, canEdit = Store.perm(f.id).edit !== false;
    mwHead(el, f);
    const need = mwNeed(d), pend = d && d.menuId ? d.listMeal.reduce((s, m) => s + m.listOption.reduce((s2, o) => s2 + o.listRow.reduce((s3, r) => s3 + r.listCell.filter(c => c.changePending).length, 0), 0), 0) : 0;
    const tabs = el.querySelector('#mwTabs');
    tabs.innerHTML = [['cal', 'Lịch tuần', d && d.menuId ? `<span class="dl-c ${need ? 'w' : ''}">${U.num(need)} cần xử lý</span>` : ''], ['chg', 'Đổi món', d && d.menuId ? `<span class="dl-c ${pend ? 'w' : ''}">${U.num(pend)} chờ duyệt</span>` : ''], ['hist', 'Duyệt &amp; lịch sử', '']]
      .map(t => `<button type="button" class="tab ${mw.tab === t[0] ? 'active' : ''}" data-mwt="${t[0]}" role="tab" aria-selected="${mw.tab === t[0]}">${t[1]}${t[2]}</button>`).join('');
    tabs.querySelectorAll('[data-mwt]').forEach(t => t.onclick = () => { mw.tab = t.dataset.mwt; try { history.replaceState(history.state, '', APP.href('menu-menu?week=' + mw.week + (mw.tab !== 'cal' ? '&tab=' + mw.tab : ''))); } catch (_) { } mwDraw(el, f); });
    mwTool(el, f);
    if (!d) { el.querySelector('#mwBody').innerHTML = '<div class="empty">Không tải được thực đơn tuần.</div>'; return; }
    if (mw.tab === 'hist') return mwHist(el, f);
    if (mw.tab === 'chg') return mwChanges(el, f);
    mwGrid(el, f, canEdit);
  }
  function mwTool(el, f) {
    const box = el.querySelector('#mwTool'), d = mw.data, cal = mw.tab === 'cal' && d && d.menuId, need = mwNeed(d);
    const nm = U.addDays(mwMonday(Store.ctx.date), 7);
    const dd = (id, label, n, cls) => `<button type="button" class="dl-dd${n ? ' on' : ''}${cls ? ' ' + cls : ''}" id="${id}" aria-haspopup="dialog">${label}${n ? ` <span class="n">${n}</span>` : ''} <span class="dl-car">▾</span></button>`;
    const fcBad = d && d.avgFcPct != null && d.avgFcPct > d.fcTargetPct;
    box.innerHTML = `<div class="toolbar dl-tool ow4-tool">${cal ? `<div class="dl-search">${I('search')}<input class="input" id="mwFind" placeholder="Tìm món trong tuần…" value="${esc(mw.q)}" aria-label="Tìm món trong tuần">${mw.q ? '<button type="button" class="dl-qx" id="mwFindX" aria-label="Xóa tìm">✕</button>' : ''}</div>` : ''}
      <span class="ow4-wk"><button class="btn sm icon" id="mwPrev" title="Tuần trước" aria-label="Tuần trước">‹</button><span class="ow4-wl">Tuần ${U.date(mw.week).slice(0, 5)} – ${U.date(U.addDays(mw.week, 6)).slice(0, 5)}${mw.week === nm ? ' <span class="small muted">tuần sau</span>' : ''}</span><button class="btn sm icon" id="mwNext" title="Tuần sau" aria-label="Tuần sau">›</button></span>
      ${cal ? `${dd('mwMealDd', 'Buổi', mw.meals.size)}<span class="mw-needg">${dd('mwFlagDd', 'Cần xử lý · ' + U.num(need), 0, (need ? 'mw-warn' : '') + (mw.flags.size ? ' on' : ''))}${need ? `<button type="button" class="btn sm icon" id="mwDown" title="Đến ô cần xử lý tiếp theo" aria-label="Đến ô cần xử lý tiếp theo">↓</button>` : ''}</span>` : ''}
      <span class="grow"></span>${d && d.menuId ? `<span class="dl-res ow4-res" title="FC% trung bình tuần so với mục tiêu · ${U.num(d.customerCount)} khách áp dụng (hợp đồng hiệu lực)">FC TB <b class="${fcBad ? 'bad' : ''}">${d.avgFcPct != null ? U.num(d.avgFcPct) + '%' : '–'}</b> <span class="small muted">/ ≤ ${U.num(d.fcTargetPct)}%</span></span>` : ''}
      <div class="dl-pop hide" id="mwPop" role="dialog"></div></div>`;
    const g = s => box.querySelector(s);
    g('#mwPrev').onclick = () => mwGo(el, f, U.addDays(mw.week, -7)); g('#mwNext').onclick = () => mwGo(el, f, U.addDays(mw.week, 7));
    if (!cal) return;
    let tq; g('#mwFind').oninput = e => { clearTimeout(tq); tq = setTimeout(() => { mw.q = e.target.value; mwTool(el, f); mwGrid(el, f, Store.perm(f.id).edit !== false); const n = el.querySelector('#mwFind'); if (n) { n.focus(); n.setSelectionRange(n.value.length, n.value.length); } }, 200); };
    if (g('#mwFindX')) g('#mwFindX').onclick = () => { mw.q = ''; mwDraw(el, f); };
    if (g('#mwDown')) g('#mwDown').onclick = () => { const SEL = { EMPTY: '.mw-cell.mw-empty', NO_RECIPE: '.mw-cell.mw-norec', DUPLICATE: '.mw-cell.mw-dup', FC: '.mw-fc.bad' }; const cs = [...el.querySelectorAll((mw.flags.size ? [...mw.flags] : Object.keys(SEL)).map(k => SEL[k]).join(', '))]; if (!cs.length) return; mw.focus = (mw.focus + 1) % cs.length; const c = cs[mw.focus]; c.scrollIntoView({ behavior: 'smooth', block: 'center' }); c.classList.add('mw-pulse'); setTimeout(() => c.classList.remove('mw-pulse'), 1200); };
    const pop = g('#mwPop'); pop.onclick = e => e.stopPropagation();
    const open = (btn, set, opts) => e => {
      e.stopPropagation();
      if (!pop.classList.contains('hide') && pop.dataset.k === btn.id) { pop.classList.add('hide'); return; }
      pop.dataset.k = btn.id;
      pop.innerHTML = `<div class="dl-pl">${opts.map(o => `<label class="${o[2] || set.has(o[0]) ? '' : 'dis'}"><input type="checkbox" value="${esc(o[0])}" ${set.has(o[0]) ? 'checked' : ''}><span>${esc(o[1])}</span><span class="n">${o[2] === '' ? '' : U.num(o[2])}</span></label>`).join('')}</div><div class="dl-pf"><button type="button" class="lk" data-clr>Bỏ chọn</button><button type="button" class="btn sm primary" data-ok>Xong</button></div>`;
      const tb = box.querySelector('.ow4-tool').getBoundingClientRect(), b = btn.getBoundingClientRect();
      pop.style.left = Math.max(0, Math.min(b.left - tb.left, tb.width - 300)) + 'px'; pop.style.top = (b.bottom - tb.top + 6) + 'px';
      pop.classList.remove('hide');
      pop.querySelectorAll('.dl-pl input').forEach(c => c.onchange = () => { c.checked ? set.add(c.value) : set.delete(c.value); });
      const done = () => { pop.classList.add('hide'); mw.focus = -1; mwTool(el, f); mwGrid(el, f, Store.perm(f.id).edit !== false); };
      pop.querySelector('[data-clr]').onclick = () => { set.clear(); done(); };
      pop.querySelector('[data-ok]').onclick = done;
      document.addEventListener('click', () => { if (pop.isConnected && !pop.classList.contains('hide')) done(); }, { once: true });
    };
    g('#mwMealDd').onclick = open(g('#mwMealDd'), mw.meals, d.listMeal.map(m => [m.mealType, m.mealName || m.mealType, '']));
    g('#mwFlagDd').onclick = open(g('#mwFlagDd'), mw.flags, MW_NEED.map(x => [x[0], x[1], d[x[2]] || 0]));
  }
  function mwGrid(el, f, canEdit) {
    const d = mw.data, box = el.querySelector('#mwBody'), edit = canEdit && d.editable;
    // UI-6.13 (D-91): thực đơn đã công bố / đã duyệt → bấm ô món để "Đổi món ngày này" (quyền Thêm của màn Thực đơn tuần).
    const changeable = !d.editable && (d.status === 'Published' || d.status === 'Approved') && Store.perm(f.id).add !== false;
    if (!d.menuId) { box.innerHTML = `<div class="empty">Tuần này chưa có thực đơn chung. ${Store.perm(f.id).add !== false ? 'Bấm <b>Tạo thực đơn tuần</b> ở đầu trang.' : ''}</div>`; return; }
    const days = d.listDate.map(U.day);
    // TDT-1.2: lọc Buổi / Cần xử lý / tìm món – chỉ ẩn hàng (chỉ số ô giữ nguyên để hộp gợi ý, Điền cả hàng dùng đúng ô).
    const toks = U.foldToks(mw.q), flt = mw.flags.size > 0 || toks.length > 0;
    const hitOf = c => toks.length > 0 && !!(c.changedDishName || c.dishName) && toks.every(t => U.fold(c.changedDishName || c.dishName).includes(t));
    let shown = 0;
    let h = `<div class="table-wrap"><table class="mw-table"><colgroup><col class="name">${days.map(() => '<col>').join('')}<col style="width:40px"></colgroup><thead><tr><th class="l">Buổi · lựa chọn · nhóm món</th>${days.map((k, i) => `<th>${MW_DOW[i]} ${U.date(k).slice(0, 5)}${edit ? ` <button class="btn xs mw-copy" data-mwcd="${i + 1}" title="Chép cả ngày này sang ngày khác" aria-label="Chép ngày">⧉</button>` : ''}</th>`).join('')}<th></th></tr></thead><tbody>`;
    d.listMeal.forEach((m, mi) => {
      if (mw.meals.size && !mw.meals.has(m.mealType)) return;
      const closed = mw.closed.has(m.mealType);
      let mh = '';
      m.listOption.forEach((o, oi) => {
        const fcBadOpt = o.listFcPct.some(fc => fc != null && fc > d.fcTargetPct);
        let rh = '';
        o.listRow.forEach((r, ri) => {
          const vis = !flt || ((!mw.flags.size || (mw.flags.has('FC') && fcBadOpt) || r.listCell.some(c => !c.changedDishName && mw.flags.has(c.flag))) && (!toks.length || r.listCell.some(hitOf)));
          if (!vis) return;
          shown++;
          rh += `<tr><td class="l mw-cat">${esc(r.categoryName || 'Món')}${r.slot ? ' ' + (r.slot + 1) : ''}</td>${r.listCell.map((c, di) => { const fl = MW_FLAG[c.flag]; const canChg = changeable && c.dishId && !c.changePending; const tip = c.changedDishName ? c.changeNote || '' : (c.dishName || '') + (c.cost != null ? ' · giá vốn ' + U.num(c.cost) : '') + (fl ? ' · ' + fl[1] : '') + (canChg ? ' · bấm để đổi món ngày này' : '');
            return `<td><button class="mw-cell ${fl && !c.changedDishName ? fl[0] : ''} ${c.changedDishName ? 'mw-changed' : ''} ${hitOf(c) ? 'mw-hl' : ''}" data-mwc="${mi}|${oi}|${ri}|${di}" title="${esc(tip)}" ${edit || canChg ? '' : 'disabled'}>${c.changedDishName ? `${esc(c.changedDishName)}<span class="mw-tag">đã đổi</span>` : c.dishName ? esc(c.dishName) : '<span class="muted">+ chọn món</span>'}${c.changePending ? '<span class="mw-tag pend">chờ duyệt đổi</span>' : ''}</button></td>`; }).join('')}<td>${edit ? `<button class="btn xs" data-mwf="${mi}|${oi}|${ri}" title="Điền cả hàng (7 ngày cùng món)" aria-label="Điền cả hàng">⋯</button>` : ''}</td></tr>`;
        });
        if (flt && !rh) return;
        mh += `<tr class="mw-opt"><td class="l">${m.listOption.length > 1 ? 'Lựa chọn ' + o.optionNo : 'Giá vốn / FC%'}</td>${o.listCost.map((c, i) => { const fc = o.listFcPct[i], bad = fc != null && fc > d.fcTargetPct, miss = (o.listMissingCost || [])[i] || 0; return `<td class="mw-fc ${bad ? 'bad' : fc != null ? 'good' : ''}" ${bad && edit ? `data-mwfc="${mi}|${oi}|${i}" title="Vượt ngưỡng – bấm để đổi món đắt nhất của ngày (gợi ý món rẻ hơn cùng nhóm trước)" style="cursor:pointer"` : ''}>${miss ? '–' : c ? U.num(c) : '–'}<div class="small">${miss ? `<span class="muted">thiếu giá ${miss} món</span>` : fc != null ? U.num(fc) + '%' : ''}</div></td>`; }).join('')}<td></td></tr>` + rh;
      });
      if (flt && !mh) return;
      h += `<tr class="mw-meal ${closed ? 'closed' : ''}" data-mwm="${esc(m.mealType)}"><td class="l" colspan="9"><span class="fw-chev">▾</span> <b>${esc(m.mealName || m.mealType)}</b> <span class="small muted">· ${m.price != null ? 'giá bán ' + U.money(m.price) : 'chưa có giá bán'} · ${m.listOption.length} lựa chọn</span></td></tr>` + (closed ? '' : mh);
    });
    if (flt && !shown) h += `<tr><td class="l muted ow4-pad" colspan="9">Không có ô phù hợp bộ lọc / từ tìm.</td></tr>`;
    // Chú giải màu ô + hướng dẫn xuống chân khung (D-179 d).
    const foot = `<div class="ow4-foot"><span class="fw-legend mw-leg"><span><i class="mw-sw mw-empty"></i>Ô trống</span><span><i class="mw-sw mw-norec"></i>Món chưa có công thức khóa</span><span><i class="mw-sw mw-fcbad"></i>Suất FC vượt mục tiêu</span><span><i class="mw-sw mw-dup"></i>Món chính trùng trong 7 ngày</span><span><i class="mw-sw mw-chg"></i>Ô vừa sửa</span>${toks.length ? '<span><i class="mw-sw mw-hlsw"></i>Món khớp từ tìm</span>' : ''}${d.editable ? '' : '<span><span class="mw-tag">đã đổi</span> món đã đổi</span>'}</span>
      <span class="small muted ow4-hint">${d.editable ? 'Bấm ô → 5 gợi ý (cùng nhóm → có công thức → chưa dùng 14 ngày → giữ FC); gõ để tìm món khác; <b>Enter</b> lưu và sang ngày kế; phím <b>xóa</b> bỏ món; <b>Esc</b> đóng. ⧉ ở đầu cột = chép cả ngày.' : changeable ? 'Đã duyệt / công bố – bấm ô món để <b>đổi món ngày này</b> (mọi khách, có duyệt).' : ''}</span></div>`;
    box.innerHTML = mwFcBand(d) + h + '</tbody></table></div>' + foot;
    mwFcBandBind(el, f, box);
    box.querySelectorAll('[data-mwm]').forEach(tr => tr.onclick = () => { const k = tr.dataset.mwm; mw.closed.has(k) ? mw.closed.delete(k) : mw.closed.add(k); mwGrid(el, f, canEdit); });
    if (changeable) box.querySelectorAll('[data-mwc]:not([disabled])').forEach(btn => btn.onclick = () => mwChange(el, f, btn));
    if (!edit) return;
    box.querySelectorAll('[data-mwc]').forEach(btn => btn.onclick = () => mwPick(el, f, canEdit, btn, false));
    // UI-6.27 (D-108): ngày vượt ngưỡng FC → mở chọn món cho món đắt nhất của ngày, gợi ý món rẻ hơn cùng nhóm trước.
    box.querySelectorAll('[data-mwfc]').forEach(td => td.onclick = () => {
      const [mi, oi, di] = td.dataset.mwfc.split('|').map(Number), o = mw.data.listMeal[mi].listOption[oi];
      let best = -1, cost = -1; o.listRow.forEach((r, ri) => { const c = r.listCell[di]; if (c && c.dishId && (c.cost || 0) > cost) { cost = c.cost || 0; best = ri; } });
      const btn = best >= 0 && box.querySelector(`[data-mwc="${mi}|${oi}|${best}|${di}"]`);
      if (btn) { mw.cheaper = true; btn.click(); }
    });
    box.querySelectorAll('[data-mwf]').forEach(btn => btn.onclick = () => mwPick(el, f, canEdit, btn, true));
    box.querySelectorAll('[data-mwcd]').forEach(btn => btn.onclick = () => {
      const from = +btn.dataset.mwcd;
      UI.modal({ title: 'Chép ngày ' + MW_DOW[from - 1], size: 'sm', body: `<div class="field"><label>Chép mọi buổi của ${MW_DOW[from - 1]} sang</label><select class="select" id="mwTo">${MW_DOW.map((x, i) => i + 1 === from ? '' : `<option value="${i + 1}">${x} ${U.date(days[i]).slice(0, 5)}</option>`).join('')}</select></div><div class="small muted">Món của ngày đích bị thay toàn bộ.</div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="mwCdOk">Chép</button>',
        onMount: (mm, close) => mm.querySelector('#mwCdOk').onclick = () => Store.act('Menu/CopyDay', { json: { menuId: mw.data.menuId, fromDay: from, toDay: +mm.querySelector('#mwTo').value }, tables: ['MenuLine'] }).then(x => { if (!x.ok) return; close(); mw.data = x.data; UI.toast('Đã chép ngày', 'ok'); mwDraw(el, f); }) });
    });
  }
  // MENU-FC-1 (D-196): FC vượt chỉ cảnh báo – dải trên lưới: số suất vượt · FC tuần / mục tiêu · cao nhất (câu máy chủ fcOverSummary – cùng câu Việc của tôi / bot),
  // nút "Xem n suất vượt" (lọc ?flag=FC), "Chi tiết" (bảng ngày · buổi · lựa chọn · giá vốn · giá bán · FC % · chênh), ghi chú người gửi cho COO.
  const mwCap = s => s ? s.charAt(0) + s.slice(1).toLocaleLowerCase('vi') : '';
  const mwFcRows = d => (d.listFcOver || []).map(x => `<tr><td class="l">${mwDow(x.date)} ${U.date(U.day(x.date)).slice(0, 5)}</td><td class="l">${esc(mwCap(x.mealName))}</td><td>Lựa chọn ${x.optionNo}</td><td class="r">${U.money(x.cost)}</td><td class="r">${x.price != null ? U.money(x.price) : '–'}</td><td class="r"><b class="bad">${U.num(x.fcPct)}%</b></td><td class="r">+${U.num(x.diffPct)} điểm</td></tr>`).join('');
  const mwFcTable = d => `<div class="table-wrap mt"><table class="table mw-fct"><thead><tr><th class="l">Ngày</th><th class="l">Buổi</th><th>Lựa chọn</th><th class="r">Giá vốn / suất</th><th class="r">Giá bán</th><th class="r">FC</th><th class="r">Chênh mục tiêu</th></tr></thead><tbody>${mwFcRows(d)}</tbody></table></div>`;
  const mwSubmitLine = d => d.submittedAt ? `<div class="small mt">Gửi duyệt lúc ${String(d.submittedAt).slice(11, 16)} ${U.date(U.day(d.submittedAt)).slice(0, 5)}${d.submitNote ? ` · <strong>Ghi chú người gửi:</strong> ${esc(d.submitNote)}` : ''}</div>` : '';
  function mwFcBand(d) {
    if (!d || !d.menuId || !(d.fcOver > 0)) return d && d.menuId && d.status === 'Draft' ? mwSubmitLine(d).replace('small mt', 'small muted ow4-pad') : '';
    const open = mw.fcOpen;
    return `<div class="notice warn mw-fcband" role="status">${I('alert')}<div class="grow"><b>${U.num(d.fcOver)} suất FC vượt mục tiêu</b>FC tuần ${d.avgFcPct != null ? U.num(d.avgFcPct) + '%' : '–'} / mục tiêu ≤ ${U.num(d.fcTargetPct)}%${d.listFcOver && d.listFcOver[0] ? ` · cao nhất <strong>${U.num(d.listFcOver[0].fcPct)}%</strong> (${esc(mwCap(d.listFcOver[0].mealName))} ${mwDow(d.listFcOver[0].date)} ${U.date(U.day(d.listFcOver[0].date)).slice(0, 5)})` : ''}
      <span class="small muted"> – chỉ cảnh báo, vẫn gửi / duyệt được.</span>${mwSubmitLine(d)}
      <div class="row-flex mt"><button type="button" class="btn sm" id="mwFcOnly">${mw.flags.has('FC') && mw.flags.size === 1 ? 'Hiện cả tuần' : `Xem ${U.num(d.fcOver)} suất vượt`}</button><button type="button" class="btn sm" id="mwFcDet" aria-expanded="${!!open}">${open ? 'Ẩn chi tiết' : 'Chi tiết'}</button></div>
      ${open ? mwFcTable(d) : ''}</div></div>`;
  }
  function mwFcBandBind(el, f, box) {
    const only = box.querySelector('#mwFcOnly'), det = box.querySelector('#mwFcDet'), redraw = () => { mwTool(el, f); mwGrid(el, f, Store.perm(f.id).edit !== false); };
    if (only) only.onclick = () => { if (mw.flags.has('FC') && mw.flags.size === 1) mw.flags.clear(); else mw.flags = new Set(['FC']); redraw(); };
    if (det) det.onclick = () => { mw.fcOpen = !mw.fcOpen; redraw(); };
  }
  // Hộp chọn món ngay dưới ô (không hộp thoại): 5 gợi ý + tìm; Enter lưu + sang ngày kế; Delete xóa.
  function mwPick(el, f, canEdit, anchor, fillRow) {
    document.querySelectorAll('.mw-pop').forEach(p => p.remove());
    const cheaper = !!mw.cheaper; mw.cheaper = false;
    const [mi, oi, ri, di0] = (anchor.dataset.mwc || anchor.dataset.mwf + '|0').split('|').map(Number);
    const d = mw.data, meal = d.listMeal[mi], opt = meal.listOption[oi], row = opt.listRow[ri];
    let di = di0;
    const pop = document.createElement('div'); pop.className = 'mw-pop';
    const r = anchor.getBoundingClientRect();
    mwPlace(pop, r, 330);
    pop.innerHTML = `<div class="small muted mb">${fillRow ? 'Điền cả hàng – ' : ''}${esc(meal.mealName)} · ${opt.optionNo > 1 || meal.listOption.length > 1 ? 'LC ' + opt.optionNo + ' · ' : ''}${esc(row.categoryName || '')}${row.slot ? ' ' + (row.slot + 1) : ''}${fillRow ? '' : ' · ' + MW_DOW[di]}</div><input class="input" id="mwQ" placeholder="Gõ để tìm món khác…" autocomplete="off"><div id="mwList" class="mw-list"><div class="muted small">Đang gợi ý…</div></div>`;
    document.body.appendChild(pop);
    const q = pop.querySelector('#mwQ'); if (!mwTouch()) q.focus(); // RESP-1.5: chạm mở khung không tự bật bàn phím (che danh sách gợi ý)
    let items = [], sel = 0, t = null;
    const close = () => { pop.remove(); document.removeEventListener('mousedown', outside, true); };
    const outside = e => { if (!pop.contains(e.target) && e.target !== anchor) close(); };
    document.addEventListener('mousedown', outside, true);
    const paint = () => { pop.querySelector('#mwList').innerHTML = items.length ? items.map((s, i) => `<button class="mw-opt-btn ${i === sel ? 'on' : ''}" data-i="${i}"><b>${esc(s.dishName)}</b><span class="small muted">${s.hasRecipe ? '' : '⚠ chưa có công thức · '}giá vốn ${mwNum(s.cost)}${s.newFcPct != null ? ` · FC <span class="${s.newFcPct > d.fcTargetPct ? 'bad' : 'up'}">${U.num(s.newFcPct)}%</span>` : ''}${s.daysSinceUsed != null ? ' · dùng ' + s.daysSinceUsed + ' ngày trước' : ''}</span></button>`).join('') : '<div class="muted small">Không có món phù hợp</div>'; pop.querySelectorAll('[data-i]').forEach(b => b.onmousedown = e => { e.preventDefault(); sel = +b.dataset.i; choose(); }); };
    const load = () => Store.query('Menu/SuggestDish', { MenuId: d.menuId, WeekStart: mw.week, MealType: meal.mealType, OptionNo: opt.optionNo, CategoryId: row.categoryId, Day: di + 1, Search: q.value.trim() || null, CheaperFirst: cheaper || null }).then(x => { items = x.ok ? x.list || [] : []; sel = 0; paint(); });
    const after = x => { if (!x.ok) return; mw.data = x.data; mwDraw(el, f); }; // TDT-1: vẽ lại cả tab / thanh công cụ (số cần xử lý) + lưới
    const save = dishId => Store.act('Menu/SaveCell', { json: { menuId: d.menuId, mealType: meal.mealType, optionNo: opt.optionNo, categoryId: row.categoryId, slot: row.slot || 0, day: di + 1, dishId }, tables: ['MenuLine'] });
    function choose() {
      const s = items[sel]; if (!s) return;
      if (fillRow) return Store.act('Menu/FillRow', { json: { menuId: d.menuId, mealType: meal.mealType, optionNo: opt.optionNo, categoryId: row.categoryId, slot: row.slot || 0, dishId: s.dishId }, tables: ['MenuLine'] }).then(x => { close(); after(x); });
      save(s.dishId).then(x => { close(); after(x); if (x.ok && di < 6) { const next = el.querySelector(`[data-mwc="${mi}|${oi}|${ri}|${di + 1}"]`); if (next) { next.classList.add('mw-chgd'); mwPick(el, f, canEdit, next, false); } } });
    }
    q.oninput = () => { clearTimeout(t); t = setTimeout(load, 250); };
    q.onkeydown = e => {
      if (e.key === 'ArrowDown') { e.preventDefault(); sel = Math.min(items.length - 1, sel + 1); paint(); }
      else if (e.key === 'ArrowUp') { e.preventDefault(); sel = Math.max(0, sel - 1); paint(); }
      else if (e.key === 'Enter') { e.preventDefault(); choose(); }
      else if (e.key === 'Escape') close();
      else if ((e.key === 'Delete' || e.key === 'Backspace') && !q.value && !fillRow) { e.preventDefault(); save(null).then(x => { close(); after(x); }); }
    };
    load();
  }
  const MW_REASON = [['SHORTAGE', 'Thiếu nguyên liệu'], ['PRICE', 'Giá tăng'], ['SUPPLIER', 'NCC giao lỗi'], ['QUALITY', 'Chất lượng nguyên liệu'], ['OTHER', 'Khác']];
  // Hộp "Đổi món ngày này" ngay dưới ô: 5 gợi ý (như lập thực đơn) + lý do + ảnh hưởng (N khách · M suất) + tự duyệt hay cần COO → Gửi.
  function mwChange(el, f, anchor) {
    const cheaper = !!mw.cheaper; mw.cheaper = false;
    document.querySelectorAll('.mw-pop').forEach(p => p.remove());
    const [mi, oi, ri, di] = anchor.dataset.mwc.split('|').map(Number), d = mw.data, meal = d.listMeal[mi], opt = meal.listOption[oi], row = opt.listRow[ri], cell = row.listCell[di];
    const pop = document.createElement('div'); pop.className = 'mw-pop';
    const r = anchor.getBoundingClientRect();
    mwPlace(pop, r, 360);
    pop.innerHTML = `<div class="mb"><b>Đổi món ngày này</b><div class="small muted">${esc(meal.mealName)} · ${MW_DOW[di]} ${U.date(U.day(d.listDate[di])).slice(0, 5)} · đang là <b>${esc(cell.dishName || '')}</b> · áp cho mọi khách</div></div>
      <input class="input" id="mcQ" placeholder="Gõ để tìm món khác…" autocomplete="off"><div id="mcList" class="mw-list"><div class="muted small">Đang gợi ý…</div></div>
      <div class="field mt"><label>Lý do <span class="req">*</span></label><select class="select" id="mcR"><option value="">— Chọn —</option>${MW_REASON.map(([k, l]) => `<option value="${k}">${l}</option>`).join('')}</select></div>
      <input class="input mt" id="mcN" placeholder="Ghi chú (tùy chọn)" maxlength="300"><div id="mcImpact" class="small mt muted">Chọn món thay để xem ảnh hưởng</div>
      <div class="row-flex mt mw-pop-acts" style="justify-content:flex-end"><button class="btn sm" id="mcX">Hủy</button><button class="btn sm primary" id="mcGo" disabled>Gửi</button></div>`;
    document.body.appendChild(pop);
    let items = [], sel = -1, t = null;
    const close = () => { pop.remove(); document.removeEventListener('mousedown', outside, true); };
    const outside = e => { if (!pop.contains(e.target) && e.target !== anchor) close(); };
    document.addEventListener('mousedown', outside, true);
    const g = q => pop.querySelector(q);
    const ready = () => { g('#mcGo').disabled = !(sel >= 0 && g('#mcR').value); };
    const impact = () => {
      const s2 = items[sel]; if (!s2) return;
      g('#mcImpact').innerHTML = 'Đang tính ảnh hưởng…';
      Store.query('MenuChangeRequest/GetCellPreview', { MenuId: d.menuId, WeekStart: mw.week, MealType: meal.mealType, OptionNo: opt.optionNo, Day: di + 1, OriginalDishId: cell.dishId, RequestedDishId: s2.dishId }).then(x => {
        if (!pop.isConnected) return; if (!x.ok || !x.data) { g('#mcImpact').innerHTML = '<span class="bad">' + esc(x.message || 'Không tính được ảnh hưởng') + '</span>'; return; }
        const p2 = x.data;
        g('#mcImpact').innerHTML = `Ảnh hưởng <b>${U.num(p2.customers)} khách · ${U.num(p2.quantity)} suất</b> (${U.num(p2.orders)} đơn)${p2.fcPct != null ? ' · FC suất ' + U.num(p2.fcPct) + '%' : ''}<br>${p2.autoApprove ? '<span class="up"><b>✓ Hệ thống tự duyệt</b> (cùng nhóm, có công thức, FC đạt, trước giờ chốt)</span>' : '<span class="bad">Cần COO duyệt: ' + esc(p2.listBlock.join('; ')) + '</span>'}`;
      });
    };
    const paint = () => { g('#mcList').innerHTML = items.length ? items.map((s2, i) => `<button class="mw-opt-btn ${i === sel ? 'on' : ''}" data-i="${i}"><b>${esc(s2.dishName)}</b><span class="small muted">${s2.hasRecipe ? '' : '⚠ chưa có công thức · '}giá vốn ${mwNum(s2.cost)}${s2.newFcPct != null ? ' · FC ' + U.num(s2.newFcPct) + '%' : ''}</span></button>`).join('') : '<div class="muted small">Không có món phù hợp</div>';
      pop.querySelectorAll('[data-i]').forEach(b => b.onmousedown = e => { e.preventDefault(); sel = +b.dataset.i; paint(); impact(); ready(); }); };
    const load = () => Store.query('Menu/SuggestDish', { MenuId: d.menuId, WeekStart: mw.week, MealType: meal.mealType, OptionNo: opt.optionNo, CategoryId: row.categoryId, Day: di + 1, Search: g('#mcQ').value.trim() || null, CheaperFirst: cheaper || null })
      .then(x => { items = (x.ok ? x.list || [] : []).filter(s2 => s2.dishId !== cell.dishId); sel = -1; paint(); ready(); });
    g('#mcQ').oninput = () => { clearTimeout(t); t = setTimeout(load, 250); };
    g('#mcR').onchange = ready; g('#mcX').onclick = close;
    g('#mcGo').onclick = () => {
      const s2 = items[sel]; if (!s2) return;
      g('#mcGo').disabled = true;
      Store.act('MenuChangeRequest/CreateForCell', { json: { menuId: d.menuId, weekStart: mw.week, mealType: meal.mealType, optionNo: opt.optionNo, day: di + 1, originalDishId: cell.dishId, requestedDishId: s2.dishId, reasonCode: g('#mcR').value, note: g('#mcN').value.trim() || null }, tables: ['MenuChangeRequest'] })
        .then(x => { if (!x.ok) { g('#mcGo').disabled = false; return; } close(); UI.toast(esc((x.res && x.res.responseMessage) || 'Đã gửi'), 'ok'); mwLoad(el, f, true).then(() => mwDraw(el, f)); });
    };
    load();
  }
  function mwChanges(el, f) {
    const box = el.querySelector('#mwBody');
    box.innerHTML = '<div class="muted small">Đang tải…</div>';
    Store.query('MenuChangeRequest/GetWeekChanges', { WeekStart: mw.week }).then(x => {
      if (!box.isConnected || mw.tab !== 'chg') return;
      const list = x.ok ? x.list || [] : [];
      const cls = { Approved: 'green', Pending: 'orange', Rejected: 'red', Cancelled: 'gray' };
      box.innerHTML = list.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Số</th><th>Ngày ăn</th><th>Món cũ → món mới</th><th>Phạm vi</th><th class="num">Suất</th><th>Lý do</th><th>Trạng thái</th><th>Người duyệt</th></tr></thead><tbody>${list.map(r => `<tr><td>${esc(r.requestNo || '')}</td><td>${U.date(U.day(r.mealDate))}</td><td>${esc(r.originalDish || '')} → <b>${esc(r.requestedDish || '')}</b></td><td>${esc(r.scope || '')}</td><td class="num">${r.quantity != null ? U.num(r.quantity) : '–'}</td><td class="small">${esc(r.reason || '')}</td><td><span class="badge ${cls[r.status] || 'gray'}">${esc(r.statusName || '')}</span></td><td class="small">${esc(r.approvedBy || '')}${r.approvedAt ? ' · ' + U.dt(r.approvedAt) : ''}</td></tr>`).join('')}</tbody></table></div>` : '<div class="empty">Tuần này chưa có yêu cầu đổi món. Đổi món cho mọi khách: bấm ô món trên Lịch tuần của thực đơn đã công bố.</div>';
    });
  }
  // UI-6.11: tải Excel – xem trước khớp tên món (xanh = khớp, đỏ = chưa khớp + chọn món gợi ý) → Ghi.
  function mwImport(el, f, file) {
    const send = (apply, picks) => { const fd = new FormData(); fd.append('menuId', mw.data.menuId); fd.append('apply', apply ? 'true' : 'false'); if (picks) fd.append('picks', JSON.stringify(picks)); fd.append('file', file); return Store.act('Menu/ImportWeek', { json: fd, tables: ['MenuLine'], quiet: !apply }); };
    send(false).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không đọc được tệp'), 'err');
      const d = x.data, picks = {};
      UI.modal({ title: 'Tải Excel thực đơn tuần', sub: `Khớp ${d.matched} ô · ${d.unmatched} ô chưa khớp tên món`, size: 'lg',
        body: `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Buổi · LC</th><th>Thứ</th><th>Trong tệp</th><th>Món trong danh mục</th></tr></thead><tbody>${d.listCell.map(c => `<tr class="${c.dishId ? '' : 'mw-miss'}"><td>${esc(c.mealType)} · ${c.optionNo}</td><td>${MW_DOW[c.day - 1]}</td><td>${esc(c.text)}</td><td>${c.dishId ? '<span class="up">✓ ' + esc(c.dishName) + '</span>' : `<select class="select" data-pk="${esc(c.key)}"><option value="">— Bỏ qua (chưa khớp) —</option>${(c.listSuggestion || []).map(s2 => `<option value="${s2.dishId}">${esc(s2.dishName)}</option>`).join('')}</select>`}</td></tr>`).join('')}</tbody></table></div><div class="small muted mt">Ô chưa khớp: chọn món gần giống hoặc bỏ qua; ô trống trong tệp giữ nguyên món đang có.</div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="mwXlsOk">Ghi vào thực đơn</button>',
        onMount: (m, close) => {
          m.querySelectorAll('[data-pk]').forEach(sel => sel.onchange = () => { if (sel.value) picks[sel.dataset.pk] = sel.value; else delete picks[sel.dataset.pk]; });
          m.querySelector('#mwXlsOk').onclick = () => send(true, picks).then(y => { if (!y.ok) return; close(); UI.toast(esc((y.res && y.res.responseMessage) || 'Đã ghi'), 'ok'); mwLoad(el, f, true).then(() => mwDraw(el, f)); });
        } });
    });
  }
  function mwCreate(el, f) {
    const menus = Store.rows('Menu').filter(m => m.MenuType === 'COMMON' && m.Status !== 'Draft').sort((a, b) => String(b.EffectiveFrom || '').localeCompare(String(a.EffectiveFrom || ''))).slice(0, 20);
    UI.modal({ title: 'Tạo thực đơn tuần ' + U.date(mw.week).slice(0, 5), size: 'sm',
      body: `<label class="mw-radio"><input type="radio" name="mwm" value="auto" checked> <b>Nhân bản tuần cùng vị trí chu kỳ 4 tuần</b><div class="small muted">Như hệ thống tự lập thứ Hai</div></label>
        <label class="mw-radio"><input type="radio" name="mwm" value="pick"> <b>Nhân bản tuần chọn</b>${menus.length ? `<select class="select mt" id="mwSrc">${menus.map(m => `<option value="${m.Id}">${esc(m.Code || '')} · ${U.date(U.day(m.EffectiveFrom))}</option>`).join('')}</select>` : '<div class="small muted">Chưa có thực đơn chung nào đã công bố để nhân bản</div>'}</label>
        <label class="mw-radio"><input type="radio" name="mwm" value="blank"> <b>Khung trống mẫu chuẩn</b><div class="small muted">Sáng 3 lựa chọn × Món chính – Ăn kèm – Đồ uống; Trưa / Tối 7 nhóm món; Đêm Món chính – Đồ uống</div></label>
        <div class="small muted">Tải Excel: tạo <b>khung trống</b> (hoặc nhân bản) rồi bấm <b>Tải Excel lên</b> trên Lịch tuần (mẫu sheet "1. Menu").</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="mwCOk">Tạo</button>',
      onMount: (m, close) => m.querySelector('#mwCOk').onclick = e => {
        const btn = e.currentTarget, mode = (m.querySelector('[name=mwm]:checked') || {}).value, form = { weekStart: mw.week };
        if (mode === 'pick') { form.sourceId = (m.querySelector('#mwSrc') || {}).value; if (!form.sourceId) return UI.toast('Chưa có thực đơn nào để nhân bản – chọn cách khác', 'err'); }
        if (mode === 'blank') form.blank = true;
        if (btn.disabled) return; btn.disabled = true;
        Store.act('Menu/CreateWeek', { form, tables: ['Menu', 'MenuLine'] }).then(x => { btn.disabled = false; if (!x.ok) return; close(); UI.toast(esc((x.data && x.data.message) || 'Đã tạo'), 'ok'); mwLoad(el, f, true).then(() => mwDraw(el, f)); });
      } });
  }
  function mwHist(el, f) {
    const box = el.querySelector('#mwBody'), d = mw.data;
    if (!d.menuId) { box.innerHTML = '<div class="empty">Chưa có thực đơn.</div>'; return; }
    box.innerHTML = '<div class="muted small">Đang tải…</div>';
    (mw.hist ? Promise.resolve(mw.hist) : Store.query('Common/GetHistory', { resource: 'Menu', id: d.menuId }).then(x => (mw.hist = x.ok ? x.list : []))).then(list => {
      if (!box.isConnected) return;
      box.innerHTML = list.length ? `<div class="timeline">${list.slice(0, 80).map(h => `<div class="tl ${/REJECT|DELETE/i.test(h.action || '') ? 'red' : 'orange'}"><b>${esc(h.actionName || h.action || '')}${h.entityName === 'MenuLine' ? ' · món' : ''}</b><small>${esc(U.dt(String(h.at || '').replace(/\.\d+$/, '')))} · ${esc(h.byName || '')}${(h.listChange || []).filter(c => c.field === 'Status').map(c => ' · ' + esc((c.from || '') + ' → ' + c.to)).join('')}</small></div>`).join('')}</div>` : '<div class="empty">Chưa có lịch sử.</div>';
    });
  }
  // ---------- Thực đơn dạng lịch tuần ----------
  const ms = { menu: null, mt: 'LUNCH' };
  APP.register('menu-menu', (el, f) => {
    if (Store.isLive) return menuWeek(el, f);
    const menus = Store.rows('Menu'); if (!ms.menu || !Store.get('Menu', ms.menu)) ms.menu = (menus[0] || {}).Id;
    if (!ms.menu) return APP.genericList(el, f);
    const mn = Store.get('Menu', ms.menu);
    const lines = Store.by('MenuLine', 'MenuId', mn.Id);
    const mts = [...new Set(lines.map(l => l.MealType))];
    const DOW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
    if (mts.length && !mts.includes(ms.mt)) ms.mt = mts[0];
    // Chế độ API: số liệu thẻ lấy từ Menu/GetList, lịch tuần + giá vốn lấy từ Menu/GetCalendar; chưa có / lỗi thì tính cục bộ như cũ.
    const ml = menuList(), info = ml && ml.map && ml.map[mn.Id], waiting = !!ml && !ml.map;
    const cal = menuCalendar(mn.Id, ms.mt);
    const useLocal = !info && !waiting;
    const meals = info ? info.orderedMeals : useLocal ? U.sum(Store.rows('OrderLine').filter(l => l.MenuId === mn.Id), 'Quantity') : null;
    const assigned = info ? info.assignedCustomerCount : useLocal ? new Set(Store.by('MenuAssignment', 'MenuId', mn.Id).map(a => a.CustomerId)).size : null;
    const calRows = cal ? (cal.listRow || []).filter(r => r.mealType === ms.mt) : [];
    const calOpts = [...new Set(calRows.map(r => r.optionNo))].sort((a, b) => a - b);
    const optLabel = o => calOpts.length > 1 ? ` · Lựa chọn ${o}` : '';
    const calHtml = () => calRows.map(r => `<div class="rowh">${esc(r.dishCategoryName || 'Khác')}${esc(optLabel(r.optionNo))}</div>${DOW.map((_, i) => `<div class="c">${((r.cells || {})[i + 1] || []).map(x => `<div><a href="javascript:void 0" data-open="MenuLine" data-id="${esc(x.menuLineId)}">${esc(x.dishName || x.dishCode || '')}</a> ${x.costPerMeal == null ? '<small class="warn" title="Món chưa có công thức đang áp dụng">chưa có giá vốn</small>' : `<small class="muted">${U.money(x.costPerMeal)}</small>`}</div>`).join('') || '<span class="muted">–</span>'}</div>`).join('')}`).join('') +
      calOpts.map(o => `<div class="rowh">Giá vốn / suất${esc(optLabel(o))}</div>${DOW.map((_, i) => { const t = (cal.listTotal || []).find(x => x.mealType === ms.mt && x.optionNo === o && x.dayOfWeek === i + 1); return `<div class="c">${t ? `<div><b>${U.money(t.costPerMeal)}</b>${t.costComplete === false ? ' <small class="warn">thiếu giá</small>' : ''}</div>${t.foodCostPercent == null ? '' : `<div class="${t.foodCostOverTarget ? 'bad' : 'muted'}">${U.num(t.foodCostPercent, 1)}% giá bán</div>`}` : '<span class="muted">–</span>'}</div>`; }).join('')}`).join('');
    const next = APP.nextStatus('Menu', 'Status', mn.Status);
    el.innerHTML = APP.header(f, `${next && (next !== 'Approved' || Store.canApprove('menu-menu')) ? `<button class="btn orange" id="mNext">${I('approve')} Chuyển sang ${UI.statusVi('Menu', 'Status', next)}</button>` : ''}<button class="btn primary" id="mAdd">${I('plus')} Thêm món</button>`) + `
    <div class="row-flex mb">${menus.map(m => `<button class="chip ${m.Id === mn.Id ? 'active' : ''}" data-m="${m.Id}">${esc(m.Code)} ${UI.badge(m.Status, 'Menu', 'Status')}</button>`).join('')}</div>
    <div class="small muted mb">${String(mn.MenuType || '').toUpperCase() === 'COMMON' ? UI.tag('Thực đơn chung', 'orange') + ' ' : ''}<b>${esc(mn.Name)}</b> · hiệu lực ${U.date(mn.EffectiveFrom)} – ${U.date(mn.EffectiveTo)}</div>
    <div class="kpis">${UI.kpi('Số ngày hiệu lực', mn.EffectiveFrom && mn.EffectiveTo ? U.num(Math.round((new Date(U.day(mn.EffectiveTo)) - new Date(U.day(mn.EffectiveFrom))) / 86400000) + 1) : '–', '', 'calendar', 'green')}${UI.kpi('Số dòng món', info ? U.num(info.lineCount) : lines.length, info ? U.num(info.dishCount) + ' món' : '', 'utensils', 'blue')}${UI.kpi('Suất đã đặt theo thực đơn', meals === null ? '…' : U.num(meals), '', 'clipboard', 'purple')}</div>
    <div class="card panel"><div class="row-flex mb"><span class="small muted">Loại suất (MenuLine.MealType):</span>${mts.map(m => `<button class="chip ${m === ms.mt ? 'active' : ''}" data-mt="${m}">${m}</button>`).join('')}</div>
      <div class="cal"><div class="h">Nhóm món</div>${DOW.map((d, i) => `<div class="h">${d} · ${U.date(U.addDays(U.day(mn.EffectiveFrom), i)).slice(0, 5)}</div>`).join('')}
      ${cal && calRows.length ? calHtml() : Store.rows('DishCategorie').map(cat => { const any = lines.some(l => l.MealType === ms.mt && (Store.get('Dishe', l.DishId) || {}).DishCategoryId === cat.Id); if (!any) return ''; return `<div class="rowh">${esc(cat.Name)}</div>${DOW.map((_, i) => `<div class="c">${lines.filter(l => l.MealType === ms.mt && l.DayOfWeek === i + 1 && (Store.get('Dishe', l.DishId) || {}).DishCategoryId === cat.Id).map(l => `<div><a href="javascript:void 0" data-open="MenuLine" data-id="${l.Id}">${esc(Store.label('Dishe', l.DishId))}</a></div>`).join('') || '<span class="muted">–</span>'}</div>`).join('')}`; }).join('')}</div>
      <div class="small muted mt">${Store.isLive ? 'Bấm vào món để xem/sửa chi tiết.' + (cal && calRows.length ? ' Giá vốn / suất tính theo công thức đang áp dụng và giá nhà cung cấp ưu tiên.' : '') : 'Ô = MenuLine (MenuId, DishId, MealType, DayOfWeek). Bấm vào món để xem/sửa chi tiết.'}</div></div>`;
    el.querySelectorAll('[data-m]').forEach(b => b.onclick = () => { ms.menu = b.dataset.m; APP.refresh(); });
    el.querySelectorAll('[data-mt]').forEach(b => b.onclick = () => { ms.mt = b.dataset.mt; APP.refresh(); });
    el.querySelector('#mAdd').onclick = () => UI.form('MenuLine', null, { title: 'Thêm món vào thực đơn', fields: ['DishId', 'MealType', 'DayOfWeek', 'SequenceNo', 'PortionQty', 'IsRequired', 'Note'], defaults: { MenuId: mn.Id, MealType: ms.mt, SortOrder: 99 }, validate: o => (o.DayOfWeek < 1 || o.DayOfWeek > 7) ? 'DayOfWeek phải từ 1 (T2) đến 7 (CN)' : null, onSave: () => APP.refresh() });
    const nb = el.querySelector('#mNext'); if (nb) nb.onclick = () => UI.confirm(`Chuyển thực đơn sang <b>${UI.statusVi('Menu', 'Status', next)}</b>?`, () => {
      // Chế độ API: Menu/Approve · Publish · Expire (backend kiểm tra công thức hiệu lực, giá vốn, trùng kỳ); trạng thái khác dùng Update chung.
      const action = { Approved: 'Approve', Published: 'Publish', Expired: 'Expire' }[next];
      const local = () => Store.update('Menu', mn.Id, { Status: next });
      if (!action) { local(); UI.toast('Đã cập nhật Menu.Status', 'ok'); return APP.refresh(); }
      Store.act('Menu/' + action, { form: { Id: mn.Id }, tables: ['Menu', 'MenuLine', 'MenuAssignment'], demo: local }).then(r => { if (r.ok) { UI.toast('Đã cập nhật Menu.Status', 'ok'); APP.refresh(); } });
    });
    // Chế độ API: xuất thực đơn gửi khách + nhân bản thực đơn sang kỳ mới.
    if (Store.isLive) {
      const bar = el.querySelector('#mAdd');
      bar.insertAdjacentHTML('beforebegin', `<button class="btn" id="mExp">${I('export')} Xuất gửi khách</button><button class="btn" id="mSlip" title="ORD-OPT-1.5: phiếu theo khách + điểm giao + tuần, có ô Số suất dưới mỗi lựa chọn">${I('print')} In phiếu đăng ký</button><button class="btn" id="mClone">${I('layers')} Nhân bản</button>`);
      el.querySelector('#mExp').onclick = () => Store.download('Menu/ExportForCustomer', { id: mn.Id });
      // ORD-OPT-1.5 (D-74 h): phiếu đăng ký suất (Excel có mã ẩn) – chọn khách + điểm giao; tuần = tuần bắt đầu hiệu lực của thực đơn.
      el.querySelector('#mSlip').onclick = () => {
        const cus = Store.rows('Customer').filter(c => c.Status === 'Active');
        const monday = (() => { const s = U.day(mn.EffectiveFrom) || Store.ctx.date; const d = new Date(s + 'T00:00'); return U.addDays(s, -((d.getDay() + 6) % 7)); })();
        UI.modal({ title: 'In phiếu đăng ký suất', sub: `Tuần ${U.date(monday)} – ${U.date(U.addDays(monday, 6))} · thực đơn áp dụng của từng khách (riêng hoặc chung)`, size: 'sm',
          body: `<div class="field"><label>Khách hàng <span class="req">*</span></label><select class="select" id="sC"><option value="">— Chọn —</option>${cus.map(c => `<option value="${c.Id}">${esc((c.Code ? c.Code + ' · ' : '') + (c.DisplayName || c.Name || ''))}</option>`).join('')}</select></div><div class="field mt"><label>Điểm giao <span class="req">*</span></label><select class="select" id="sL"><option value="">— Chọn khách hàng trước —</option></select></div>`,
          foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="sOk">Tải phiếu (Excel)</button>',
          onMount: (m, close) => {
            m.querySelector('#sC').onchange = e => { const ls = Store.by('CustomerDeliveryLocation', 'CustomerId', e.target.value); m.querySelector('#sL').innerHTML = ls.map(l => `<option value="${l.Id}">${esc((l.Code ? l.Code + ' · ' : '') + (l.Name || ''))}</option>`).join('') || '<option value="">Khách chưa có điểm giao</option>'; };
            m.querySelector('#sOk').onclick = () => { const c = m.querySelector('#sC').value, l = m.querySelector('#sL').value; if (!c || !l) return UI.toast('Chọn khách hàng và điểm giao', 'err'); Store.download('Order/ExportWeekSlip', { customerId: c, deliveryLocationId: l, weekStart: monday }).then(r => { if (r.ok) close(); }); };
          } });
      };
      el.querySelector('#mClone').onclick = () => UI.modal({ title: 'Nhân bản thực đơn ' + esc(mn.Code), sub: 'Menu/Clone · chép toàn bộ MenuLine sang kỳ mới (Nháp)', size: 'sm',
        body: `<div class="field"><label>Mã</label><input class="input mono" id="cCode" value="" placeholder="(tự sinh khi lưu)" readonly title="MA-1 (D-63): mã NU-YYMMDD-NNN theo ngày hiệu lực"></div><div class="field mt"><label>Tên <code>Name</code></label><input class="input" id="cName" value="${esc(mn.Name)}"></div><div class="field mt"><label>Hiệu lực từ <span class="req">*</span> <code>EffectiveFrom</code></label><input type="date" class="input" id="cFrom" value="${U.addDays(U.day(mn.EffectiveTo || Store.ctx.date), 1)}"></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="cOk">Nhân bản</button>',
        onMount: (m, close) => m.querySelector('#cOk').onclick = () => { const from = m.querySelector('#cFrom').value; if (!from) return UI.toast('Chọn ngày hiệu lực', 'err'); Store.act('Menu/Clone', { form: { Id: mn.Id, Name: m.querySelector('#cName').value.trim(), EffectiveFrom: from }, tables: ['Menu', 'MenuLine'] }).then(r => { if (!r.ok) return; close(); const nid = r.data && (r.data.id || (r.data.menu && r.data.menu.id)); if (nid) ms.menu = nid; UI.toast(esc((r.res && r.res.responseMessage) || 'Đã nhân bản thực đơn'), 'ok'); APP.refresh(); }); } });
    }
  });
  // ---------- Món ăn: thêm cột giá thành ----------
  // UI-6.21: tùy chọn danh sách món dùng chung (group-panel.js thêm cột nhóm bên trái ở chế độ API).
  const dishListOpt = {
    cols: [{ k: 'Code', label: 'Mã' }, { k: 'Name', label: 'Món ăn' }, { k: 'DishCategoryId', label: 'Nhóm món' }, { k: 'StandardCost', label: 'Giá thành chuẩn', num: true },
      { k: 'x', label: 'Công thức đang dùng', col: false, nosort: true, render: r => { const rc = Store.by('Recipe', 'DishId', r.Id).find(x => x.IsActive); return rc ? `${esc(rc.VersionCode)} ${UI.badge(rc.Status, 'Recipe', 'Status')}` : '<span class="bad small">Chưa có công thức hiệu lực</span>'; } },
      // FIX-E2E-1.5: cột tính từ dòng công thức × giá NCC – chỉ hiện với người xem được công thức và giá NCC (KD / bếp không có quyền giá → không tải, không 403).
      { k: 'y', label: 'CP NVL ước tính', col: false, num: true, nosort: true, render: r => { const rc = Store.by('Recipe', 'DishId', r.Id).find(x => x.IsActive) || Store.by('Recipe', 'DishId', r.Id)[0]; return rc ? U.money(recipeCost(rc.Id)) : '–'; } }, { k: 'Status', label: 'Trạng thái' }].filter(c => c.k !== 'y' || canCost())
  };
  APP.dishListOpt = dishListOpt;
  APP.register('menu-dish', (el, f) => APP.genericList(el, f, dishListOpt));
  // ---------- UI-6.17 (D-98): form Món ăn gọn (5 ô) + "Thêm món ăn" kèm công thức + tab Công thức sửa được trong trang chi tiết món ----------
  // Form dùng cho mọi chỗ gọi UI.form('Dishe') ở chế độ API (danh sách Món ăn, nút Sửa trang chi tiết). Mã tự sinh (MA-1), giá thành chuẩn chỉ đọc.
  // Công thức: cùng API màn "Công thức chế biến" (Recipe/CreateVersion, RecipeLine Insert / Update / Delete, Recipe/Submit / Approve / Reject / Lock, Recipe/CalculateCost).
  const dsh = { mode: 'copy' };
  const nilv = v => v === null || v === undefined || v === '';
  function dishForm(row, opt) {
    if (!row && opt && opt.defaults) row = Object.assign({}, opt.defaults);
    const isNew = !row || !row.Id, cats = () => Store.rows('DishCategorie').filter(c => c.Status !== 'Inactive' || (row && c.Id === row.DishCategoryId));
    const units = Store.rows('UnitMeasure').filter(u => u.Status !== 'Inactive');
    const canCat = Store.perm('menu-dish-cat').add !== false && Store.perm('menu-dish-cat').access !== false;
    const r = row || {};
    const catOpts = sel => `<option value="">— Chọn nhóm món —</option>${cats().map(c => `<option value="${esc(c.Id)}" ${c.Id === sel ? 'selected' : ''}>${esc(c.Name || c.Code || '')}</option>`).join('')}`;
    const srcDishes = () => {
      const cat = document.getElementById('dfCat') ? document.getElementById('dfCat').value : '';
      return Store.rows('Dishe').filter(x => x.Id !== r.Id && Store.by('Recipe', 'DishId', x.Id).some(rc => rc.IsActive || ['Approved', 'Locked'].includes(rc.Status)))
        .sort((a, b) => (b.DishCategoryId === cat) - (a.DishCategoryId === cat) || String(a.Name || '').localeCompare(String(b.Name || '')));
    };
    const srcLabel = x => { const rc = Store.by('Recipe', 'DishId', x.Id).find(y => y.IsActive) || Store.by('Recipe', 'DishId', x.Id).find(y => ['Approved', 'Locked'].includes(y.Status)); const n = rc ? Store.by('RecipeLine', 'RecipeId', rc.Id).length : 0; return `${x.Name || ''} · ${x.Code || ''}${rc ? ' · ' + (rc.VersionCode || 'V' + rc.VersionNo) + ' đang dùng · ' + n + ' nguyên liệu' : ''}`; };
    UI.modal({ title: isNew ? 'Thêm món ăn' : 'Sửa món ăn', sub: isNew ? 'Mã món hệ thống tự sinh khi lưu' : esc(r.Code || ''), size: isNew ? 'lg' : 'md',
      body: `<div class="form-grid">
        <div class="field"><label>Tên món <span class="req">*</span></label><input class="input" id="dfName" value="${esc(r.Name || '')}"></div>
        <div class="field"><label>Nhóm món <span class="req">*</span>${canCat ? ' <a href="javascript:void 0" id="dfCatNew" class="small">+ Thêm nhóm món</a>' : ''}</label><select class="select" id="dfCat">${catOpts(r.DishCategoryId || r.CategoryId)}</select></div>
        <div class="field"><label>Định lượng 1 suất</label><div class="row-flex"><input type="number" min="0" step="any" class="input" id="dfSize" style="max-width:140px" value="${nilv(r.StandardServingSize) ? '' : r.StandardServingSize}"><select class="select" id="dfUnit" style="max-width:140px"><option value="">— Đơn vị —</option>${units.map(u => `<option value="${esc(u.Id)}" ${u.Id === r.DefaultUnitId ? 'selected' : ''}>${esc(u.Code || u.Name || '')}</option>`).join('')}</select></div></div>
        <div class="field"><label>Trạng thái</label><select class="select" id="dfSt"><option value="Active" ${r.Status !== 'Inactive' ? 'selected' : ''}>Đang dùng</option><option value="Inactive" ${r.Status === 'Inactive' ? 'selected' : ''}>Ngừng dùng</option></select></div>
        <div class="field" style="grid-column:1/-1"><label>Mô tả</label><textarea class="input" rows="2" id="dfDesc">${esc(r.Description || r.Note || '')}</textarea></div>
        <div class="field"><label>Mã món</label><input class="input" value="${esc(r.Code || 'Tự sinh khi lưu')}" disabled></div>
        <div class="field"><label>Giá thành chuẩn</label><div class="small muted" style="padding-top:8px">${nilv(r.StandardCost) ? 'Hệ thống tự tính khi công thức được duyệt' : '<b>' + U.money(r.StandardCost) + '</b> · tính từ công thức đang dùng'}</div></div></div>
        ${isNew ? `<h3 class="mt">Công thức chế biến</h3><div class="df-modes">
          <label class="chip-radio"><input type="radio" name="dfM" value="copy" ${dsh.mode === 'copy' ? 'checked' : ''}> Chép từ món có sẵn</label>
          <label class="chip-radio"><input type="radio" name="dfM" value="new" ${dsh.mode === 'new' ? 'checked' : ''}> Nhập mới</label>
          <label class="chip-radio"><input type="radio" name="dfM" value="later" ${dsh.mode === 'later' ? 'checked' : ''}> Để sau</label></div>
          <div class="field mt" id="dfSrcBox"><label>Món nguồn (ưu tiên cùng nhóm)</label><input class="input" id="dfSrcQ" placeholder="Tìm theo tên / mã món"><select class="select mt" id="dfSrc" size="6"></select></div>
          <div class="small muted mt" id="dfHint"></div>` : ''}`,
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="dfOk">${isNew ? 'Lưu và mở công thức' : 'Lưu'}</button>`,
      onMount: (m, close) => {
        const g = s => m.querySelector(s);
        const drawSrc = () => {
          if (!isNew) return;
          const q = (g('#dfSrcQ').value || '').toLowerCase(), cur = g('#dfSrc').value;
          g('#dfSrc').innerHTML = srcDishes().filter(x => !q || String(x.Name || '').toLowerCase().includes(q) || String(x.Code || '').toLowerCase().includes(q)).slice(0, 80).map(x => `<option value="${esc(x.Id)}" ${x.Id === cur ? 'selected' : ''}>${esc(srcLabel(x))}</option>`).join('');
        };
        const mode = () => (m.querySelector('[name=dfM]:checked') || {}).value || 'later';
        const sync = () => {
          if (!isNew) return;
          dsh.mode = mode(); g('#dfSrcBox').classList.toggle('hide', dsh.mode !== 'copy');
          g('#dfOk').textContent = dsh.mode === 'later' ? 'Lưu' : 'Lưu và mở công thức';
          g('#dfHint').textContent = dsh.mode === 'copy' ? 'Tạo món → tạo phiên bản V1 Nháp chép định lượng từ công thức đang dùng của món nguồn → mở tab Công thức để chỉnh.' : dsh.mode === 'new' ? 'Tạo món → tạo phiên bản V1 Nháp trống → mở tab Công thức để nhập nguyên liệu.' : 'Món gắn nhãn "Chưa có công thức" – Thực đơn tuần chưa chọn được món này cho tới khi có công thức hiệu lực.';
        };
        if (isNew) { m.querySelectorAll('[name=dfM]').forEach(x => x.onchange = sync); g('#dfSrcQ').oninput = drawSrc; g('#dfCat').addEventListener('change', drawSrc); Store.ensure('Recipe').then(() => Store.ensure('RecipeLine')).then(drawSrc); sync(); }
        const cn = g('#dfCatNew');
        if (cn) cn.onclick = () => UI.form('DishCategorie', null, { title: 'Nhóm món', onSave: () => Store.reload(['DishCategorie']).then(() => { const list = Store.rows('DishCategorie'); const last = list[0]; g('#dfCat').innerHTML = catOpts(last && last.Id); }) });
        g('#dfOk').onclick = () => {
          const name = g('#dfName').value.trim(), cat = g('#dfCat').value;
          if (!name) return UI.toast('Nhập tên món', 'err');
          if (!cat) return UI.toast('Chọn nhóm món', 'err');
          const size = g('#dfSize').value;
          if (size !== '' && !(+size > 0)) return UI.toast('Định lượng 1 suất phải lớn hơn 0', 'err');
          const form = { Name: name, DishCategoryId: cat, StandardServingSize: size === '' ? null : +size, DefaultUnitId: g('#dfUnit').value || null, Description: g('#dfDesc').value.trim() || null, Status: g('#dfSt').value };
          if (!isNew) {
            return Store.act('Dish/Update', { method: 'PUT', form: Object.assign({ Id: r.Id, Code: r.Code }, form), tables: ['Dishe'] }).then(x => { if (!x.ok) return; close(); UI.toast('Đã lưu món ăn', 'ok'); if (opt && opt.onSave) opt.onSave(); });
          }
          const md = mode(), src = md === 'copy' ? g('#dfSrc').value : '';
          if (md === 'copy' && !src) return UI.toast('Chọn món nguồn để chép công thức (hoặc chọn Nhập mới / Để sau)', 'err');
          const btn = g('#dfOk'); btn.disabled = true;
          Store.act('Dish/Create', { form, tables: ['Dishe'] }).then(x => {
            if (!x.ok || !x.data) { btn.disabled = false; return; }
            const id = x.data.id;
            const next = md === 'later' ? Promise.resolve(null) : (md === 'copy' ? Store.query('Dish/GetActiveRecipe', { id: src }).then(y => (y.ok && y.data && y.data.recipe ? y.data.recipe.id : null)) : Promise.resolve(null))
              .then(rid => Store.act('Recipe/CreateVersion', { form: { DishId: id, CopyFromRecipeId: rid || null }, tables: ['Recipe', 'RecipeLine'] }));
            next.then(v => {
              close(); UI.toast('Đã tạo món ' + esc(x.data.code || name) + (v && v.ok ? ' + công thức V1 Nháp' : ''), 'ok');
              if (md === 'later') { if (opt && opt.onSave) opt.onSave(); return; }
              APP._wantTab = 'Công thức'; APP._wantTabAt = Date.now(); location.hash = APP.href('menu-dish-detail?id=' + encodeURIComponent(id));
            });
          });
        };
      } });
  }
  APP.dishForm = dishForm;
  const baseForm = UI.form;
  UI.form = (t, row, opt) => (t === 'Dishe' && Store.isLive ? Promise.all(['DishCategorie', 'UnitMeasure', 'Dishe'].map(x => Store.ensure(x))).then(() => dishForm(row, opt || {})) : baseForm(t, row, opt));

  // CT-1 (D-181 b – mockup docs/frontend-handoff/assets/cong-thuc-dang-cay): tab "Công thức" của chi tiết món = BẢNG CÂY theo phiên bản.
  // Dòng cha = phiên bản (trạng thái, hiệu lực, tóm tắt so với bản đang áp dụng, giá vốn / suất, nút theo trạng thái); dòng con = nguyên liệu.
  // Bản Nháp sửa ngay trên dòng; "+ Phiên bản mới" (Chép từ + Nháp / Áp dụng ngay); hộp Áp dụng: ngày (Recipe/CheckApply: ⛔ đã phát hành kế hoạch SX,
  // ⚠ lệch phiếu mua) + lý do → Recipe/ApplyNow. Bản Chờ duyệt / hậu kiểm duyệt qua ApprovalRequest/Decide (cùng engine Phê duyệt).
  APP.dishRecipeTab = (box, o, dishId, reload) => {
    const P = x => { const y = {}; Object.keys(x || {}).forEach(k => { y[k.charAt(0).toUpperCase() + k.slice(1)] = x[k]; }); return y; };
    const st = APP._rtState && APP._rtState.dish === dishId ? APP._rtState : (APP._rtState = { dish: dishId, open: null, cmp: true, instant: null });
    const perm = Store.perm('menu-recipe');
    const canAdd = perm.access !== false && perm.add !== false, canEdit = perm.access !== false && perm.edit !== false;
    const canFinal = !!(Store.canApprove && Store.canApprove('menu-recipe')), canInstant = canFinal || !!(Store.canApprove && Store.canApprove('menu-recipe-l1'));
    const showCost = canCost(), costs = {};
    const pad = n => String(n).padStart(2, '0');
    const today = (() => { const d = new Date(); return d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate()); })();
    const ymd = s => (s ? String(s).slice(0, 10) : '');
    const dmy = s => (s ? ymd(s).split('-').reverse().join('/') : '');
    const dm = s => dmy(s).slice(0, 5);
    const vcode = r => r.VersionCode || 'V' + r.VersionNo;
    const OPEN_ST = ['Draft', 'PendingApproval', 'Approved'];
    const isSub = l => !!l.SubstituteGroup && !(+l.Quantity > 0);
    const statusOf = (r, v) => r.Status === 'Draft' ? (/Từ chối:/.test(r.Note || '') ? ['Bị từ chối', 'red'] : st.instant === r.Id ? ['Nháp – áp dụng ngay khi lưu', 'orange'] : ['Nháp', 'orange'])
      : r.Status === 'PendingApproval' ? ['Chờ duyệt' + (v.ApprovalScreenId === 'menu-recipe-l1' ? ' cấp 1' : ''), 'blue']
      : r.Status === 'Approved' ? ['Đã duyệt – chờ hiệu lực', 'blue']
      : r.Status === 'Locked' && r.IsActive ? (ymd(r.EffectiveFrom) > today ? ['Áp dụng từ ' + dm(r.EffectiveFrom), 'green'] : ['Đang áp dụng', 'green'])
      : ['Hết hiệu lực', ''];
    const effOf = r => r.Status === 'Locked' || r.Status === 'Obsolete'
      ? (r.EffectiveTo && ymd(r.EffectiveTo) < ymd(r.EffectiveFrom) ? 'không áp dụng' : dmy(r.EffectiveFrom) + ' → ' + (r.EffectiveTo ? dmy(r.EffectiveTo) : ''))
      : r.EffectiveFrom && r.Status !== 'Draft' ? 'từ ' + dmy(r.EffectiveFrom) : '–';
    const loadCost = id => costs[id] !== undefined ? Promise.resolve() : Store.query('Recipe/CalculateCost', { id, mealCount: 100 }).then(c => { costs[id] = c && c.ok ? c.data : null; });
    const costLine = (rid, l) => { const c = costs[rid]; return c ? (c.listLine || []).find(x => x.lineId === l.Id) || null : null; };
    const unitOf = l => Store.label('UnitMeasure', l.UnitId || l.UomId) || '';
    const lineKey = l => [+l.Quantity || 0, +(l.ExpectedWasteRate ?? 0) || 0, l.WastePercent === null || l.WastePercent === undefined || l.WastePercent === '' ? '' : +l.WastePercent].join('|');

    let vers = [], act = null;
    const draw = () => Promise.all([Store.query('Recipe/GetByDishId', { dishId }), Store.ensure('UnitMeasure'), Store.ensure('Ingredient')]).then(([q]) => {
      vers = (q && q.ok ? q.list || [] : []).map(v => Object.assign(P(v), { r: P(v.recipe), lines: (v.listLine || []).map(P) })).sort((a, b) => b.r.VersionNo - a.r.VersionNo);
      act = vers.find(v => v.r.IsActive) || null;
      if (!st.open) st.open = new Set(vers.filter(v => OPEN_ST.includes(v.r.Status) || v === act).map(v => v.r.Id));
      const need = vers.filter(v => st.open.has(v.r.Id) || v === act).map(v => v.r.Id);
      return Promise.all(need.map(loadCost)).then(render);
    });

    const summary = v => {
      if (!st.cmp || !act || v === act || v.r.Status === 'Obsolete') return '';
      const a = act.lines.filter(l => !isSub(l)), b = v.lines.filter(l => !isSub(l));
      const add = b.filter(l => !a.some(x => x.IngredientId === l.IngredientId)).length, rem = a.filter(x => !b.some(l => l.IngredientId === x.IngredientId)).length;
      const chg = b.filter(l => { const x = a.find(y => y.IngredientId === l.IngredientId); return x && lineKey(x) !== lineKey(l); }).length;
      return `So với ${esc(vcode(act.r))}: <span class="rt-add">+${add}</span> · <span class="rt-rem">−${rem}</span> · <span class="rt-chg">${chg} đổi</span>`;
    };

    const buttons = v => {
      const r = v.r, b = (a, t, cls) => `<button type="button" class="btn sm ${cls || ''}" data-a="${a}" data-id="${esc(r.Id)}">${t}</button>`;
      const busy = vers.some(x => OPEN_ST.includes(x.r.Status) && x !== v);
      if (r.Status === 'Draft' && canEdit) {
        if (st.instant === r.Id && canInstant) return b('apply', 'Lưu &amp; áp dụng', 'primary') + b('save', 'Lưu nháp');
        return b('save', 'Lưu nháp') + (!canFinal || !canInstant ? b('submit', 'Gửi duyệt', canInstant ? '' : 'primary') : '') + (canInstant ? b('apply', 'Áp dụng ngay', 'primary') : '');
      }
      if (r.Status === 'PendingApproval') return v.ApprovalCanDecide ? b('reject', 'Từ chối', 'danger') + b('approve', v.ApprovalScreenId === 'menu-recipe-l1' ? 'Duyệt cấp 1' : 'Duyệt &amp; áp dụng', 'primary')
        : `<span class="small muted">Chờ ${esc(v.ApprovalStepName || 'duyệt')}</span>`;
      if (r.Status === 'Approved' && canInstant) return b('apply', 'Áp dụng ngay', 'primary');
      if (r.Status === 'Locked' && v.ReviewRequestId && v.ReviewCanDecide) {
        const prev = vers.find(x => x.r.Status === 'Obsolete' && ymd(x.r.EffectiveTo) === U.addDays(ymd(r.EffectiveFrom), -1));
        return b('undo', 'Hoàn tác' + (prev ? ' về ' + esc(vcode(prev.r)) : '')) + b('agree', 'Đồng ý', 'primary');
      }
      if ((r.Status === 'Locked' || r.Status === 'Obsolete') && canAdd) return `<button type="button" class="btn sm" data-a="copy" data-id="${esc(r.Id)}" ${busy ? 'disabled title="Đang có bản nháp / chờ duyệt – sửa tiếp bản đó"' : ''}>Chép thành bản mới</button>`;
      return '';
    };

    const lineRows = v => {
      const r = v.r, ed = r.Status === 'Draft' && canEdit, cmp = st.cmp && act && v !== act && r.Status !== 'Obsolete';
      const base = cmp ? act.lines : [];
      const rows = v.lines.slice().sort((a, b) => (a.SequenceNo || 0) - (b.SequenceNo || 0) || (a.SortOrder || 0) - (b.SortOrder || 0));
      const ordered = []; rows.filter(l => !isSub(l)).forEach(l => { ordered.push(l); if (l.SubstituteGroup) rows.filter(s => isSub(s) && s.SubstituteGroup === l.SubstituteGroup).forEach(s => ordered.push(s)); });
      rows.filter(l => isSub(l) && !ordered.includes(l)).forEach(l => ordered.push(l));
      const cols = showCost ? 10 : 8;
      const html = ordered.map(l => {
        const c = costLine(r.Id, l), o = cmp && !isSub(l) ? base.find(x => x.IngredientId === l.IngredientId && !isSub(x)) : null;
        const kind = !cmp || isSub(l) ? '' : !o ? 'add' : lineKey(o) !== lineKey(l) ? 'chg' : '';
        const was = (k, d) => kind === 'chg' && +(o[k] ?? 0) !== +(l[k] ?? 0) ? `<span class="rt-was">${U.num(o[k] ?? 0, d)}</span>` : '';
        const name = (c && c.ingredientName) || Store.label('Ingredient', l.IngredientId);
        const w = +(l.ExpectedWasteRate ?? 0) || 0, prep = c && c.prepWastePercent !== null && c.prepWastePercent !== undefined ? c.prepWastePercent : pct(prepPct(l));
        const gross = c ? c.grossQuantity : grossQty(l);
        const nb = kind === 'add' ? '<span class="rt-nb a">mới</span>' : kind === 'chg' ? '<span class="rt-nb c">đổi</span>' : '';
        if (isSub(l)) return `<tr class="rt-l rt-sub" data-l="${esc(l.Id)}" data-sub="1"><td class="l">⇄ ${esc(name)}<span class="sub">thay thế khi rẻ hơn – dùng tối đa ${ed ? `<input type="number" min="1" max="100" step="5" class="input rt-q" data-mx value="${l.MaxSharePct ?? 50}">` : U.num(l.MaxSharePct, 0)}%</span></td>
          <td colspan="${cols - 2}" class="l muted small">theo kế hoạch mua từng ngày</td><td class="rt-act">${ed ? `<button type="button" class="btn xs danger" data-del="${esc(l.Id)}" title="Bỏ nguyên liệu">✕</button>` : ''}</td></tr>`;
        return `<tr class="rt-l ${kind ? 'rt-' + kind : ''}" data-l="${esc(l.Id)}"><td class="l">${esc(name)}${nb}${c && c.priceIngredientName ? `<span class="sub">giá theo ${esc(c.priceIngredientName)}</span>` : ''}${ed && +l.Quantity > 0 ? ` <a href="javascript:void 0" class="small" data-addsub="${esc(l.Id)}">+ thay thế</a>` : ''}</td>
          <td></td><td></td>
          <td class="num nowrap">${ed ? `<input type="number" min="0" step="any" class="input rt-q" data-q value="${l.Quantity ?? ''}">` : U.num(l.Quantity, 3)} <span class="small muted">${esc(unitOf(l))}</span>${was('Quantity', 3)}</td>
          <td class="num">${ed ? `<input type="number" min="0" max="99" step="any" class="input rt-q rt-qs" data-w value="${w}">` : U.num(w, 1)}${was('ExpectedWasteRate', 1)}</td>
          <td class="num">${U.num(prep, 1)}${c && c.prepWasteSource === 'MEASURED' ? ' <span class="small muted">đo</span>' : ''}</td>
          <td class="num">${U.num(gross, 3)}</td>
          ${showCost ? `<td class="num">${c && c.unitPrice !== null && c.unitPrice !== undefined ? U.money(c.unitPrice) : c ? '<span class="bad small">thiếu giá</span>' : '–'}</td><td class="num">${c && c.amount !== null && c.amount !== undefined ? U.money(c.amount) : '–'}</td>` : ''}
          <td class="rt-act">${ed ? `<button type="button" class="btn xs danger" data-del="${esc(l.Id)}" title="Bỏ nguyên liệu">✕</button>` : ''}</td></tr>`;
      }).join('');
      const removed = cmp ? base.filter(x => !isSub(x) && !v.lines.some(l => l.IngredientId === x.IngredientId)).map(x => `<tr class="rt-l rt-rem"><td class="l">${esc(Store.label('Ingredient', x.IngredientId))}<span class="rt-nb r">bỏ</span></td><td></td><td></td>
          <td class="num">${U.num(x.Quantity, 3)} <span class="small muted">${esc(unitOf(x))}</span></td><td class="num">${U.num(+(x.ExpectedWasteRate ?? 0) || 0, 1)}</td><td colspan="${cols - 5}"></td></tr>`).join('') : '';
      const add = ed ? `<tr class="rt-l"><td class="l" colspan="${cols}"><input class="input rt-addin" data-add="${esc(r.Id)}" placeholder="+ Gõ tên nguyên liệu để thêm (không cần dấu)" autocomplete="off">${Store.perm('scm-ingredient').add !== false && Store.perm('scm-ingredient').access !== false ? ' <a href="javascript:void 0" class="small" data-ingnew>+ Tạo nguyên liệu mới</a>' : ''}</td></tr>` : '';
      return html + removed + add + (!ordered.length && !ed ? `<tr class="rt-l"><td class="l muted small" colspan="${cols}">Chưa có nguyên liệu.</td></tr>` : '');
    };

    const render = () => {
      if (!box.isConnected) return;
      if (!vers.length) {
        box.innerHTML = `<div class="notice warn">${I('alert')}<div>Món chưa có công thức. ${canAdd ? '<button type="button" class="btn sm primary" data-a="new">+ Phiên bản mới</button>' : ''}</div></div>`;
        bind(); return;
      }
      const hasOpen = vers.some(v => OPEN_ST.includes(v.r.Status));
      const ac = act ? +act.CostPerMeal || 0 : 0;
      const rows = vers.map(v => {
        const r = v.r, op = st.open.has(r.Id), [lab, col] = statusOf(r, v), d = act && v !== act && ac > 0 && r.Status !== 'Obsolete' ? ((+v.CostPerMeal || 0) - ac) / ac * 100 : null;
        const who = r.Status === 'Locked' || r.Status === 'Obsolete' ? (r.LockedAt ? 'áp dụng ' + dmy(r.LockedAt) : '') : r.CreatedDate ? 'lập ' + dmy(r.CreatedDate) : '';
        const why = v.ReviewReason ? `<span class="sub">Lý do: ${esc(v.ReviewReason)}</span>` : '';
        return `<tr class="rt-v ${r.IsActive ? 'act' : ''} ${r.Status === 'Draft' ? 'dr' : ''}" data-v="${esc(r.Id)}"><td class="l"><span class="rt-cv">${op ? '▾' : '▸'}</span><b>${esc(vcode(r))}</b> <span class="small muted">· ${U.num(v.lines.filter(l => !isSub(l)).length)} nguyên liệu</span><span class="sub">${esc(who)}</span></td>
          <td class="l">${UI.tag(lab, col)}${v.ReviewRequestId ? ' ' + UI.tag('Chờ COO hậu kiểm', 'orange') : ''}${why}</td>
          <td class="l nowrap">${esc(effOf(r))}</td>
          <td colspan="4" class="l small rt-sum">${summary(v)}</td>
          ${showCost ? `<td></td><td class="num"><b>${U.money(+v.CostPerMeal || 0)}</b><span class="sub">/ suất${d !== null ? ` · <span class="${d > 0 ? 'rt-up' : 'rt-dn'}">${(d > 0 ? '+' : '') + U.num(d, 1)}%</span>` : ''}${v.CostComplete === false ? ' · thiếu giá' : ''}</span></td>` : ''}
          <td class="rt-act" data-stop>${buttons(v)}</td></tr>${op ? lineRows(v) : ''}`;
      }).join('');
      const busyTip = hasOpen ? 'disabled title="Đang có bản nháp / chờ duyệt – sửa tiếp bản đó"' : '';
      box.innerHTML = `<div class="rt-bar">${canAdd ? `<button type="button" class="btn sm primary" data-a="new" ${busyTip}>+ Phiên bản mới</button>` : ''}
          <label class="rt-sw ${st.cmp ? 'on' : ''}" data-cmp><i></i> So sánh với bản đang áp dụng</label>
          <button type="button" class="btn sm" data-all>Mở tất cả</button><button type="button" class="btn sm" data-none>Thu gọn</button>
          ${showCost && act ? `<span class="rt-res">Giá vốn đang áp dụng <b>${U.money(ac)}</b> / suất</span>` : ''}</div>
        <div class="table-wrap rt-wrap"><table class="table dc-table rt-table"><thead><tr><th class="l" style="min-width:200px">Phiên bản / nguyên liệu</th><th class="l">Trạng thái</th><th class="l">Hiệu lực</th>
          <th class="num">Định lượng tinh / 100 suất</th><th class="num" title="Hao hụt khi nấu">Hao hụt chế biến %</th><th class="num" title="Theo số cân phiếu sơ chế (dạng sơ chế) hoặc % chuẩn của nguyên liệu">Hao hụt sơ chế %</th><th class="num">Lượng cần mua / 100 suất</th>
          ${showCost ? '<th class="num">Đơn giá</th><th class="num">Thành tiền / 100 suất</th>' : ''}<th></th></tr></thead><tbody>${rows}</tbody></table></div>
        <div class="rt-leg small muted"><span>▸ bấm dòng phiên bản để mở / gập nguyên liệu</span><span><span class="rt-nb a">mới</span> <span class="rt-nb r">bỏ</span> <span class="rt-nb c">đổi</span> so với bản đang áp dụng (số cũ gạch ngang)</span></div>`;
      bind();
    };

    // Lưu các ô đã sửa của bản Nháp (định lượng, hao hụt chế biến, % dùng tối đa của dòng thay thế).
    const saveDraft = rid => {
      const v = vers.find(x => x.r.Id === rid); if (!v) return Promise.resolve(true);
      const byId = {}; v.lines.forEach(l => { byId[l.Id] = l; });
      const ops = [...box.querySelectorAll('tr.rt-l[data-l]')].map(tr => {
        const l = byId[tr.dataset.l]; if (!l) return null;
        if (tr.dataset.sub) { const mx = +tr.querySelector('[data-mx]').value; return mx === +(l.MaxSharePct ?? 0) ? null : () => Store.act('RecipeLine/Update', { method: 'PUT', form: Object.assign({}, l, { Quantity: 0, MaxSharePct: mx }) }); }
        const qi = tr.querySelector('[data-q]'), wi = tr.querySelector('[data-w]'); if (!qi || !wi) return null;
        const q = +qi.value, w = +wi.value;
        return q === +l.Quantity && w === +(l.ExpectedWasteRate ?? 0) ? null : () => Store.act('RecipeLine/Update', { method: 'PUT', form: Object.assign({}, l, { Quantity: q, ExpectedWasteRate: w, WastePercent: l.WastePercent ?? '' }) });
      }).filter(Boolean);
      return ops.reduce((p, f) => p.then(ok => ok ? f().then(x => !!x.ok) : false), Promise.resolve(true));
    };
    const after = msg => { if (msg) UI.toast(msg, 'ok'); Object.keys(costs).forEach(k => delete costs[k]); return draw().then(() => { if (reload) reload(); }); };

    // Hộp Áp dụng: ngày (⛔ / ⚠) + lý do → Recipe/ApplyNow; hoặc COO Duyệt & áp dụng bản Chờ duyệt (ngày đã chọn khi gửi) → ApprovalRequest/Decide.
    const applyDlg = (v, viaApproval) => {
      const r = v.r;
      UI.modal({
        title: (viaApproval ? 'Duyệt & áp dụng ' : 'Áp dụng ') + vcode(r), size: 'sm',
        body: `<div class="field"><label>Áp dụng từ ngày</label><input type="date" class="input" id="apD" ${viaApproval ? 'disabled' : ''}><div class="small muted mt" id="apE"></div></div>
          <div id="apW"></div><div class="field hide" id="apRw"><label>${viaApproval ? 'Ghi chú duyệt' : 'Lý do'} <span class="req">*</span></label><textarea class="input" rows="3" id="apR"></textarea><div class="small muted" id="apRn"></div></div>`,
        foot: `<button type="button" class="btn" data-close>Hủy</button><button type="button" class="btn primary" id="apOk" disabled>${viaApproval ? 'Duyệt &amp; áp dụng' : 'Áp dụng'}</button>`,
        onMount: (m, close) => {
          const dI = m.querySelector('#apD'), ok = m.querySelector('#apOk'), rI = m.querySelector('#apR');
          let chk = null;
          const sync = () => { ok.disabled = !chk || chk.blocked || (chk.reasonRequired && !rI.value.trim()); ok.textContent = (viaApproval ? 'Duyệt & áp dụng' : 'Áp dụng') + (chk && !chk.blocked ? ' từ ' + dmy(chk.effectiveFrom) : ''); };
          const check = d => Store.query('Recipe/CheckApply', d ? { id: r.Id, effectiveFrom: d } : { id: r.Id }).then(x => {
            if (!m.isConnected) return;
            chk = x && x.ok ? x.data : null;
            if (!chk) { m.querySelector('#apW').innerHTML = '<div class="notice err">Không kiểm được ngày áp dụng.</div>'; return sync(); }
            if (!d && !viaApproval) dI.value = ymd(chk.effectiveFrom);
            if (viaApproval) dI.value = ymd(chk.effectiveFrom);
            m.querySelector('#apE').innerHTML = `Sớm nhất <b>${dmy(chk.earliestDate)}</b> – các ngày trước đã có kế hoạch sản xuất phát hành.`;
            const imp = chk.listImpact || [];
            m.querySelector('#apW').innerHTML = (chk.blocked ? `<div class="notice err mb">⛔ ${esc(chk.blockMessage || '')}</div>` : '')
              + (imp.length ? (() => {
                // .notice b là khối (tiêu đề) → chỉ 1 thẻ b làm tiêu đề, phần còn lại là chữ thường; cột Giao muộn khi có phần không đặt kịp.
                const late = imp.some(i => +i.lateQuantity);
                return `<div class="notice warn mb">${I('alert')}<div class="grow" style="min-width:0"><b>${dm(chk.impactFrom)} – ${dm(chk.impactTo)}: đã có phiếu mua đã duyệt / đã gửi nhà cung cấp</b>Đổi công thức làm lệch nguyên liệu (${U.num(chk.impactMeals)} suất):
                <div class="table-wrap mt"><table class="table dc-table rt-imp"><thead><tr><th>Nguyên liệu</th><th class="num">Lệch</th><th class="num">Thành tiền</th>${late ? '<th class="num">Giao muộn</th>' : ''}</tr></thead><tbody>${imp.map(i => `<tr><td>${esc(i.ingredientName || '')}</td>
                <td class="num ${i.quantity > 0 ? 'rt-up' : 'rt-dn'}">${(i.quantity > 0 ? '+' : '') + U.num(i.quantity, 2)} ${esc(i.unitName || '')}</td><td class="num">${(i.amount > 0 ? '+' : '') + U.money(i.amount)}</td>${late ? `<td class="num">${+i.lateQuantity ? U.num(i.lateQuantity, 2) + ' ' + esc(i.unitName || '') : '–'}</td>` : ''}</tr>`).join('')}</tbody></table></div>
                ${chk.hasLate ? `<div class="bad small mt">Phần giao muộn: hàng giao ngày mai sau ${esc(chk.supplierCutoffTime || '20:00')} (hoặc đã giao) không đặt kịp – dùng tồn kho hoặc xử lý tại bếp.</div>` : ''}
                <div class="small mt">Thiếu → Mua hàng lập phiếu mua bổ sung; dư → báo nhà cung cấp giảm (hệ thống tạo việc cho Mua hàng).</div></div></div>`;
              })() : '');
            m.querySelector('#apRw').classList.toggle('hide', !chk.reasonRequired);
            m.querySelector('#apRn').textContent = !viaApproval && chk.needsReview ? 'Hệ thống báo COO hậu kiểm – COO có thể đồng ý hoặc hoàn tác về bản trước.' : '';
            sync();
          });
          dI.onchange = () => { if (dI.value) check(dI.value); };
          rI.oninput = sync;
          ok.onclick = () => {
            ok.disabled = true;
            const reason = rI.value.trim();
            const run = viaApproval
              ? Store.act('ApprovalRequest/Decide', { form: { Id: v.ApprovalRequestId, Approve: true, Note: reason || null }, tables: ['Recipe', 'ApprovalRequest', 'StandardCost', 'Dishe'] })
              : saveDraft(r.Id).then(saved => saved ? Store.act('Recipe/ApplyNow', { form: { Id: r.Id, EffectiveFrom: dI.value, Reason: reason }, tables: ['Recipe', 'RecipeLine', 'StandardCost', 'Dishe', 'ApprovalRequest'] }) : { ok: false });
            run.then(x => { if (!x.ok) { sync(); return; } close(); if (st.instant === r.Id) st.instant = null; after(x.message || 'Đã áp dụng'); });
          };
          check(viaApproval ? ymd(r.EffectiveFrom) : null);
        },
      });
    };

    // + Phiên bản mới: Chép từ (bản nào / trống) · Cách lưu Nháp / Áp dụng ngay.
    const newDlg = from => {
      const src = from || (act ? act.r.Id : '');
      UI.modal({
        title: 'Tạo phiên bản công thức mới', size: 'sm',
        body: `<div class="field"><label>Chép nguyên liệu từ</label><select class="select" id="nvF">${vers.map(v => `<option value="${esc(v.r.Id)}" ${v.r.Id === src ? 'selected' : ''}>${esc(vcode(v.r) + ' · ' + statusOf(v.r, v)[0])}</option>`).join('')}<option value="" ${!src ? 'selected' : ''}>Trống – nhập từ đầu</option></select></div>
          <div class="field"><label>Cách lưu</label>
            <label class="rt-opt"><input type="radio" name="nvM" value="draft" checked><span><b>Nháp</b><span class="sub">Sửa xong bấm Gửi duyệt – duyệt xong tự áp dụng.</span></span></label>
            <label class="rt-opt ${canInstant ? '' : 'dis'}"><input type="radio" name="nvM" value="now" ${canInstant ? '' : 'disabled'}><span><b>Áp dụng ngay</b><span class="sub">${canInstant ? (canFinal ? 'Sửa xong bấm "Lưu & áp dụng", chọn ngày áp dụng.' : 'Sửa xong bấm "Lưu & áp dụng" – ghi lý do, COO hậu kiểm.') : 'Chỉ COO hoặc Bếp trưởng.'}</span></span></label></div>`,
        foot: '<button type="button" class="btn" data-close>Hủy</button><button type="button" class="btn primary" id="nvOk">Tạo phiên bản</button>',
        onMount: (m, close) => m.querySelector('#nvOk').onclick = () => {
          const copy = m.querySelector('#nvF').value, mode = (m.querySelector('[name="nvM"]:checked') || {}).value;
          Store.act('Recipe/CreateVersion', { form: Object.assign({ DishId: dishId }, copy ? { CopyFromRecipeId: copy } : {}), tables: ['Recipe', 'RecipeLine'] }).then(x => {
            if (!x.ok) return; close();
            const id = x.data && (x.data.id || x.data.Id);
            if (id) { st.open.add(id); if (mode === 'now') st.instant = id; }
            after(mode === 'now' ? 'Đã tạo phiên bản – sửa rồi bấm "Lưu & áp dụng"' : 'Đã tạo phiên bản Nháp');
          });
        },
      });
    };

    const bind = () => {
      box.querySelectorAll('tr.rt-v').forEach(tr => tr.onclick = e => {
        if (e.target.closest('[data-stop]')) return;
        const id = tr.dataset.v; st.open.has(id) ? st.open.delete(id) : st.open.add(id);
        loadCost(id).then(render);
      });
      // KH-TEST-1.3 (D-199 i – T16): mở từ "Sửa công thức" của tab Tên lệch → tô + đặt con trỏ ở dòng nguyên liệu chính của bản nháp (1 lần).
      const wantIng = APP._wantRecipeIng && Date.now() - (APP._wantRecipeIngAt || 0) < 20000 ? APP._wantRecipeIng : null;
      if (wantIng) { const dv = vers.find(x => x.r.Status === 'Draft' && st.open.has(x.r.Id)), ln = dv && dv.lines.find(l => String(l.IngredientId) === String(wantIng)), tr = ln && box.querySelector(`tr[data-l="${ln.Id}"]`);
        if (tr) { APP._wantRecipeIng = null; UI.flashRow ? UI.flashRow(tr) : tr.scrollIntoView({ block: 'center' }); const q = tr.querySelector('[data-q]'); if (q) setTimeout(() => q.focus({ preventScroll: true }), 120); } }
      const cmp = box.querySelector('[data-cmp]'); if (cmp) cmp.onclick = () => { st.cmp = !st.cmp; render(); };
      const all = box.querySelector('[data-all]'); if (all) all.onclick = () => { st.open = new Set(vers.map(v => v.r.Id)); Promise.all(vers.map(v => loadCost(v.r.Id))).then(render); };
      const none = box.querySelector('[data-none]'); if (none) none.onclick = () => { st.open.clear(); render(); };
      box.querySelectorAll('[data-a]').forEach(b => b.onclick = e => {
        e.stopPropagation();
        const v = vers.find(x => x.r.Id === b.dataset.id), a = b.dataset.a;
        if (a === 'new') return newDlg();
        if (a === 'copy') return newDlg(v.r.Id);
        if (a === 'save') return saveDraft(v.r.Id).then(ok => ok && after('Đã lưu nháp công thức'));
        if (a === 'apply') return applyDlg(v, false);
        if (a === 'approve') return v.ApprovalScreenId === 'menu-recipe-l1'
          ? UI.confirm('Duyệt cấp 1 phiên bản ' + esc(vcode(v.r)) + '? Bản chuyển COO duyệt và áp dụng.', note => Store.act('ApprovalRequest/Decide', { form: { Id: v.ApprovalRequestId, Approve: true, Note: note || null }, tables: ['Recipe', 'ApprovalRequest'] }).then(x => x.ok && after('Đã duyệt cấp 1')), { input: 'Ghi chú (không bắt buộc)', ok: 'Duyệt cấp 1' })
          : applyDlg(v, true);
        if (a === 'reject') return UI.confirm('Từ chối phiên bản ' + esc(vcode(v.r)) + '? Bản trở về Nháp để bếp sửa.', note => Store.act('ApprovalRequest/Decide', { form: { Id: v.ApprovalRequestId, Approve: false, Note: note }, tables: ['Recipe', 'ApprovalRequest'] }).then(x => x.ok && after('Đã từ chối')), { input: 'Lý do từ chối', required: true, danger: true, ok: 'Từ chối' });
        if (a === 'agree') return Store.act('ApprovalRequest/Decide', { form: { Id: v.ReviewRequestId, Approve: true, Note: null }, tables: ['ApprovalRequest'] }).then(x => x.ok && after('Đã đồng ý ' + vcode(v.r)));
        if (a === 'undo') return UI.confirm('Hoàn tác ' + esc(vcode(v.r)) + ' về bản trước? Bản trước áp dụng lại, giá vốn chuẩn và kế hoạch mua tính lại.', note => Store.act('ApprovalRequest/Decide', { form: { Id: v.ReviewRequestId, Approve: false, Note: note }, tables: ['Recipe', 'ApprovalRequest', 'StandardCost', 'Dishe'] }).then(x => x.ok && after('Đã hoàn tác ' + vcode(v.r))), { input: 'Lý do hoàn tác', required: true, danger: true, ok: 'Hoàn tác' });
        if (a === 'submit') {
          if (!v.lines.length) return UI.toast('Công thức phải có ít nhất 1 nguyên liệu', 'err');
          return saveDraft(v.r.Id).then(ok => ok && UI.confirm('Gửi duyệt phiên bản ' + esc(vcode(v.r)) + '? Sau khi gửi không sửa được định lượng; duyệt xong là áp dụng.',
            () => Store.act('Recipe/Submit', { form: { id: v.r.Id, effectiveFrom: U.addDays(today, 1) }, tables: ['Recipe', 'ApprovalRequest'] }).then(x => { if (!x.ok) return; const w = x.res && /Cảnh báo/.test(x.res.responseMessage || '') ? x.res.responseMessage : ''; if (w) UI.toast(esc(w), 'warn'); return after(w ? '' : 'Đã gửi duyệt'); }), { ok: 'Gửi duyệt' }));
        }
      });
      box.querySelectorAll('[data-del]').forEach(b => b.onclick = e => { e.stopPropagation(); UI.confirm('Bỏ nguyên liệu này khỏi công thức?', () => Store.act('RecipeLine/Delete?id=' + encodeURIComponent(b.dataset.del), { method: 'DELETE', tables: ['RecipeLine'] }).then(x => x.ok && after()), { danger: true, ok: 'Bỏ' }); });
      // Enter xuống dòng cùng cột.
      box.querySelectorAll('.rt-q').forEach(inp => inp.onkeydown = e => { if (e.key !== 'Enter') return; e.preventDefault(); const col = inp.hasAttribute('data-q') ? '[data-q]' : '[data-w]'; const all = [...box.querySelectorAll(col)]; const nx = all[all.indexOf(inp) + 1]; if (nx) nx.focus(); });
      box.querySelectorAll('[data-add]').forEach(add => {
        const rid = add.dataset.add, v = vers.find(x => x.r.Id === rid);
        UI.suggest(add, () => APP.recipeIngredients().map(i => ({ value: (i.Name || '') + ' · ' + (i.Code || ''), text: i.Name || '', sub: i.Code || '' })));
        add.onchange = () => {
          const val = add.value.trim(), code = val.split(' · ').pop();
          const ing = Store.rows('Ingredient').find(i => i.Code === code) || Store.rows('Ingredient').find(i => (i.Name || '').toLowerCase() === val.toLowerCase());
          if (!ing) return UI.toast('Không có nguyên liệu này trong danh mục' + (Store.perm('scm-ingredient').add !== false ? ' – bấm "+ Tạo nguyên liệu mới"' : ''), 'warn');
          if (v.lines.some(l => l.IngredientId === ing.Id)) return UI.toast('Nguyên liệu đã có trong công thức', 'warn');
          saveDraft(rid).then(ok => ok && Store.act('RecipeLine/Insert', { form: { RecipeId: rid, IngredientId: ing.Id, Quantity: 0, UnitId: ing.BaseUnitId || ing.UnitId || null, UomId: ing.BaseUnitId || ing.UnitId || null, ExpectedWasteRate: 0, WastePercent: '', SequenceNo: v.lines.length + 1, SortOrder: v.lines.length + 1 }, tables: ['RecipeLine'] }))
            .then(x => { if (!x || !x.ok) return; after().then(() => { const qs = [...box.querySelectorAll(`tr.rt-l[data-l] [data-q]`)]; if (qs.length) qs[qs.length - 1].focus(); }); });
        };
      });
      const ni = box.querySelector('[data-ingnew]'); if (ni) ni.onclick = () => UI.form('Ingredient', null, { title: 'Nguyên liệu', onSave: () => Store.reload(['Ingredient']).then(draw) });
      // UI-6.51 (D-137 e): "+ thay thế" – nguyên liệu cùng đơn vị cơ sở, định lượng 0, dùng tối đa %.
      box.querySelectorAll('[data-addsub]').forEach(a => a.onclick = e => {
        e.stopPropagation();
        const tr = a.closest('tr[data-l]'), v = vers.find(x => x.lines.some(l => l.Id === tr.dataset.l)), std = v && v.lines.find(l => l.Id === tr.dataset.l); if (!std) return;
        const stdIng = Store.get('Ingredient', std.IngredientId) || {}, base = stdIng.BaseUnitId || stdIng.UnitId;
        const cand = Store.rows('Ingredient').filter(i => i.Status !== 'Inactive' && i.Id !== std.IngredientId && !v.lines.some(l => l.IngredientId === i.Id));
        const same = cand.filter(i => !base || (i.BaseUnitId || i.UnitId) === base);
        UI.modal({
          title: 'Thêm nguyên liệu thay thế', size: 'sm', sub: `Thay cho ${esc(Store.label('Ingredient', std.IngredientId))} khi rẻ hơn theo giá trên 1 kg dùng được (đã trừ hao sơ chế).`,
          body: `<div class="field"><label>Nguyên liệu thay thế <span class="req">*</span></label><select class="select" id="sbIng">${(same.length ? same : cand).map(i => `<option value="${esc(i.Id)}">${esc((i.Name || '') + ' · ' + (i.Code || ''))}</option>`).join('')}</select></div>
            <div class="field"><label>Dùng tối đa (% phần dùng được) <span class="req">*</span></label><input class="input" type="number" min="1" max="100" step="5" id="sbMax" value="50"><span class="small muted">50 = trộn tối đa một nửa · 100 = được thay hẳn</span></div>`,
          foot: '<button type="button" class="btn" data-close>Hủy</button><button type="button" class="btn primary" id="sbOk">Thêm</button>',
          onMount: (m, cl) => m.querySelector('#sbOk').onclick = () => {
            const ingId = m.querySelector('#sbIng').value, mx = +m.querySelector('#sbMax').value, ing = Store.get('Ingredient', ingId) || {};
            if (!ingId || !(mx > 0 && mx <= 100)) return UI.toast('Chọn nguyên liệu và % từ 1 đến 100', 'warn');
            const group = std.SubstituteGroup || ('NL' + (std.SequenceNo || std.SortOrder || 1));
            const ensure = std.SubstituteGroup ? Promise.resolve({ ok: true }) : Store.act('RecipeLine/Update', { method: 'PUT', form: Object.assign({}, std, { SubstituteGroup: group }) });
            ensure.then(x => x.ok && Store.act('RecipeLine/Insert', { form: { RecipeId: v.r.Id, IngredientId: ingId, Quantity: 0, UnitId: std.UnitId || std.UomId, UomId: std.UnitId || std.UomId, WastePercent: ing.StandardWastePercent || 0, ExpectedWasteRate: 0, SequenceNo: std.SequenceNo, SortOrder: (std.SortOrder || 0) + 1, SubstituteGroup: group, MaxSharePct: mx }, tables: ['RecipeLine'] }))
              .then(x => { if (x && x.ok) { cl(); after('Đã thêm nguyên liệu thay thế'); } });
          },
        });
      });
    };
    return draw();
  };
  // ---------- Dùng chung cho các hộp thoại chế độ API ----------
  const opts = (rows, label, sel) => rows.map(r => `<option value="${esc(r.Id)}" ${r.Id === sel ? 'selected' : ''}>${esc(label(r))}</option>`).join('');
  const hasTable = t => !!Store.schema.tables[t];
  const mealTypes = () => [...new Set(['ContractMeal', 'MenuLine', 'MenuAssignment'].filter(hasTable).flatMap(t => Store.rows(t).map(r => r.MealType)).filter(Boolean))].sort();
  // ---------- Giá thành chuẩn: tính lại theo giá nhà cung cấp hiện hành (StandardCost/Recalculate) ----------
  APP.register('cost-standard', (el, f) => {
    APP.genericList(el, f);
    if (!Store.isLive || Store.perm(f.id).edit === false) return;
    const recalc = (dishId, msg) => UI.confirm(msg, () => Store.act('StandardCost/Recalculate', { form: { ListDishId: dishId || '' }, tables: ['StandardCost', 'Dishe'] }).then(x => {
      if (!x.ok) return;
      const n = Number(x.data) || 0;
      UI.toast(n ? `Đã tính lại giá thành chuẩn cho ${U.num(n)} món` : 'Không có món nào có công thức đang áp dụng để tính lại', n ? 'ok' : 'warn'); APP.refresh();
    }), { ok: 'Tính lại' });
    const bar = el.querySelector('.heading-actions');
    if (bar) {
      bar.insertAdjacentHTML('afterbegin', `<button class="btn orange" id="scAll">${I('calc')} Tính lại giá thành</button>`);
      el.querySelector('#scAll').onclick = () => recalc(null, 'Tính lại giá thành chuẩn của <b>mọi món có công thức đang áp dụng</b> theo giá nhà cung cấp hiện hành? Bản giá thành đang dùng sẽ ngừng hiệu lực và được thay bằng bản mới.');
    }
    APP.rowExtra(el, tr => {
      const r = Store.get('StandardCost', tr.dataset.row), td = tr.querySelector('.actions');
      if (!r || !td || r.Status !== 'Active' || !r.DishId || td.querySelector('[data-rc]')) return;
      td.insertAdjacentHTML('afterbegin', '<button class="btn xs" data-rc title="Tính lại theo giá nhà cung cấp hiện hành">Tính lại</button> ');
      td.querySelector('[data-rc]').onclick = () => recalc(r.DishId, `Tính lại giá thành chuẩn của món <b>${esc(Store.label('Dishe', r.DishId))}</b> theo giá nhà cung cấp hiện hành?`);
    });
  });
  // ---------- Phân công thực đơn: tra thực đơn đang áp dụng (MenuAssignment/Resolve) ----------
  APP.register('menu-assignment', (el, f) => {
    APP.genericList(el, f);
    if (!Store.isLive) return;
    const bar = el.querySelector('.heading-actions'); if (!bar) return;
    bar.insertAdjacentHTML('afterbegin', `<button class="btn" id="maRes">${I('link')} Tra thực đơn áp dụng</button>`);
    const LOC = 'CustomerDeliveryLocation';
    el.querySelector('#maRes').onclick = () => Promise.all(['Customer', LOC, 'ContractMeal', 'MenuLine'].filter(hasTable).map(t => Store.ensure(t))).then(() => UI.modal({
      title: 'Tra thực đơn áp dụng', sub: 'Thực đơn mà khách / điểm giao đang được gán cho một loại suất tại một ngày', size: 'sm',
      body: `<div class="field"><label>Khách hàng <span class="req">*</span></label><select class="select" id="rvCus"><option value="">— Chọn khách hàng —</option>${opts(UI.liveRows('Customer'), r => Store.label('Customer', r))}</select></div>
        <div class="field mt"><label>Điểm giao</label><select class="select" id="rvLoc"><option value="">— Mọi điểm giao của khách —</option></select></div>
        <div class="field mt"><label>Loại suất <span class="req">*</span></label>${UI.refSelect('rvMt', 'MealType', { required: true, value: ms.mt || '', placeholder: '— Chọn loại suất —' })}</div>
        <div class="field mt"><label>Ngày ăn <span class="req">*</span></label><input type="date" class="input" id="rvDate" value="${esc(Store.ctx.date)}"></div>
        <div class="mt" id="rvOut"></div>`,
      foot: '<button class="btn" data-close>Đóng</button><button class="btn primary" id="rvOk">Tra cứu</button>',
      onMount: (m, close) => {
        const cus = m.querySelector('#rvCus'), loc = m.querySelector('#rvLoc'), out = m.querySelector('#rvOut');
        cus.onchange = () => { loc.innerHTML = '<option value="">— Mọi điểm giao của khách —</option>' + (hasTable(LOC) && cus.value ? opts(Store.by(LOC, 'CustomerId', cus.value), r => Store.label(LOC, r)) : ''); };
        m.querySelector('#rvOk').onclick = () => {
          const mt = m.querySelector('#rvMt').value.trim(), date = m.querySelector('#rvDate').value;
          if (!cus.value || !mt || !date) return UI.toast('Chọn khách hàng, loại suất và ngày ăn', 'err');
          out.innerHTML = '<div class="empty">Đang tra cứu…</div>';
          Store.query('MenuAssignment/Resolve', { customerId: cus.value, deliveryLocationId: loc.value, mealType: mt, date }).then(x => {
            if (!out.isConnected) return;
            if (!x.ok || !x.data) { out.innerHTML = `<div class="notice warn">${I('alert')}<div><b>Chưa có thực đơn áp dụng</b>${esc(x.message || 'Khách hàng chưa được gán thực đơn cho loại suất và ngày này.')}</div></div>`; return; }
            const d = x.data;
            out.innerHTML = `<div class="kv"><div><label>Thực đơn</label><span><a href="javascript:void 0" id="rvGo"><b>${esc(d.menuCode || '')}</b></a> · ${esc(d.menuName || '')}</span></div><div><label>Cấp phân công</label><span>${d.level === 'LOCATION' ? UI.tag('Gán theo điểm giao', 'green') : d.level === 'COMMON' ? UI.tag('Thực đơn chung', 'orange') : UI.tag('Gán theo khách hàng', 'blue')}</span></div></div>`;
            out.querySelector('#rvGo').onclick = () => { ms.menu = d.menuId; ms.mt = mt; close(); APP.go('menu-menu'); };
          });
        };
      }
    }));
  });
  // ---------- Yêu cầu đổi món: tạo + gửi duyệt (MenuChangeRequest/Create) ----------
  APP.register('menu-change-request', (el, f) => {
    // UI-6.13 (D-91): mục menu đã ẩn – link cũ / thông báo mở màn Thực đơn tuần, tab Đổi món.
    if (Store.isLive) { mw.tab = 'chg'; return APP.go('menu-menu'); }
    if (!Store.isLive) return APP.genericList(el, f);
    const perm = Store.perm(f.id);
    APP.genericList(el, f, { noAdd: true });
    const bar = el.querySelector('.heading-actions'); if (!bar) return;
    bar.insertAdjacentHTML('beforeend', `<button class="btn primary" id="mcNew" ${perm.add === false ? 'disabled title="Tài khoản không có quyền Thêm"' : ''}>${I('plus')} Tạo yêu cầu đổi món</button>`);
    const RT = ['MenuChangeRequest', 'ApprovalRequest', 'ApprovalStep', 'ApprovalItem'];
    el.querySelector('#mcNew').onclick = () => Promise.all(['Order', 'Menu', 'Dishe', 'Shift', 'Customer'].map(t => Store.ensure(t))).then(() => {
      const orders = Store.rows('Order').filter(o => !['Cancelled', 'Delivered', 'Completed', 'Closed'].includes(o.Status)).sort((a, b) => String(b.MealDate || '').localeCompare(String(a.MealDate || ''))).slice(0, 300);
      const dishes = Store.rows('Dishe').slice().sort((a, b) => String(a.Name || '').localeCompare(String(b.Name || '')));
      const dishLabel = r => (r.Name || '') + (r.Code ? ' · ' + r.Code : '');
      UI.modal({
        title: 'Tạo yêu cầu đổi món', sub: 'Yêu cầu được gửi duyệt ngay sau khi tạo', size: 'lg',
        body: `<form class="form-grid" novalidate>
          <div class="field full"><label>Đơn hàng</label><select class="select" id="mcOrd"><option value="">— Không theo đơn: áp dụng cho mọi đơn của ngày / ca —</option>${opts(orders, o => (o.OrderNumber || Store.label('Order', o)) + ' · ' + U.date(o.MealDate) + (o.CustomerId ? ' · ' + Store.label('Customer', o.CustomerId) : ''))}</select></div>
          <div class="field"><label>Món hiện tại <span class="req">*</span></label><select class="select" id="mcFrom"><option value="">— Chọn món —</option>${opts(dishes, dishLabel)}</select></div>
          <div class="field"><label>Món thay thế <span class="req">*</span></label><select class="select" id="mcTo"><option value="">— Chọn món —</option>${opts(dishes, dishLabel)}</select></div>
          <div class="field"><label>Ngày ăn <span class="req" id="mcDateReq">*</span></label><input type="date" class="input" id="mcDate"></div>
          <div class="field"><label>Ca</label><select class="select" id="mcShift"><option value="">— Theo đơn / mọi ca —</option>${opts(Store.rows('Shift'), r => Store.label('Shift', r))}</select></div>
          <div class="field"><label>Số suất đổi <span class="req" id="mcQtyReq">*</span></label><input type="number" min="0" step="any" class="input" id="mcQty" placeholder=""></div>
          <div class="field"><label>Thực đơn</label><select class="select" id="mcMenu"><option value="">— Theo thực đơn của đơn —</option>${opts(Store.rows('Menu'), r => (r.Code || '') + ' · ' + (r.Name || ''))}</select></div>
          <div class="field full"><label>Lý do <span class="req">*</span></label><textarea class="input" rows="2" id="mcReason" maxlength="1000"></textarea></div>
        </form>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="mcOk">Tạo & gửi duyệt</button>',
        onMount: (m, close) => {
          const q = s => m.querySelector(s), ord = q('#mcOrd'), date = q('#mcDate'), qty = q('#mcQty');
          // Có đơn: ngày ăn lấy theo đơn; số suất để trống = toàn bộ suất của đơn theo thực đơn đó.
          ord.onchange = () => {
            const o = ord.value && Store.get('Order', ord.value);
            date.value = o && o.MealDate ? U.day(o.MealDate) : date.value; date.disabled = !!o;
            q('#mcDateReq').classList.toggle('hide', !!o); q('#mcQtyReq').classList.toggle('hide', !!o);
            qty.placeholder = o ? 'Để trống = toàn bộ suất của đơn' : '';
          };
          q('#mcOk').onclick = () => {
            const from = q('#mcFrom').value, to = q('#mcTo').value, reason = q('#mcReason').value.trim(), n = qty.value === '' ? null : Number(qty.value);
            const err = !from || !to ? 'Chọn món hiện tại và món thay thế'
              : from === to ? 'Món thay thế phải khác món hiện tại'
              : reason.length < 3 ? 'Nhập lý do đổi món (ít nhất 3 ký tự)'
              : n !== null && !(n > 0) ? 'Số suất đổi phải lớn hơn 0'
              : !ord.value && (!date.value || n === null) ? 'Yêu cầu không theo đơn cần có ngày ăn và số suất đổi'
              : null;
            if (err) return UI.toast(err, 'err');
            Store.act('MenuChangeRequest/Create', { form: { OrderId: ord.value, MenuId: q('#mcMenu').value, OriginalDishId: from, RequestedDishId: to, MealDate: date.value, ShiftId: q('#mcShift').value, Quantity: n, Reason: reason }, tables: RT })
              .then(x => { if (!x.ok) return; close(); UI.toast('Đã tạo yêu cầu đổi món và gửi duyệt', 'ok'); APP.refresh(); });
          };
        }
      });
    });
  });
})();

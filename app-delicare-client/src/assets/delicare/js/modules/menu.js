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
  // MUA-01.2: công thức có dòng định lượng / suất khác thường (Recipe/CheckApply.listPortionWarning) → hỏi lý do trước khi gửi duyệt / khóa; bình thường → null, không thêm bước.
  APP.askPortionReason = (recipeId, action, note) => !Store.isLive || /Lý do định lượng khác thường: /.test(note || '') ? Promise.resolve(null)
    : Store.query('Recipe/CheckApply', { id: recipeId }).then(x => {
      const w = (x.ok && x.data && x.data.listPortionWarning) || [];
      if (!w.length) return null;
      return new Promise(done => UI.confirm(`Định lượng khác thường:<br>${w.map(t => '⚠ ' + esc(t)).join('<br>')}<br>Hủy để sửa nếu nhầm đơn vị; nếu đúng, ghi lý do (người duyệt sẽ thấy).`, done,
        { title: 'Kiểm lại định lượng', size: 'md', ok: action, input: 'Lý do định lượng này đúng', required: true, minLength: 3, placeholder: 'vd: lọ nhỏ 5 g, mỗi suất một lọ' }));
    });
  // DLM-4 (D-230 h): công tắc "định lượng 1 suất" – hỏi máy chủ một lần; lỗi / tắt → mọi màn như cũ.
  let portionCfg = null;
  APP.portionOn = false;
  APP.portionCfg = () => (!Store.isLive ? Promise.resolve(null) : portionCfg || (portionCfg = Store.query('Recipe/GetPortionConfig').then(x => {
    if (!x.ok || !x.data) { portionCfg = null; return null; }
    APP.portionOn = !!x.data.enabled; return x.data;
  })));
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
        APP.askPortionReason(id, 'Gửi duyệt').then(pr => { if (pr === false) return; Store.act('Recipe/Submit', { form: { id, effectiveFrom: from, reason: pr }, tables: ['Recipe', 'ApprovalRequest', 'ApprovalStep', 'ApprovalItem'], demo: () => { Store.update('Recipe', id, { Status: 'PendingApproval' }); APP.submitApproval('RECIPE_VERSION', 'Recipe', id, [['Quản lý bếp']], 'Duyệt phiên bản công thức'); } })
          .then(x => { if (!x.ok) return; if (!x.demo) { const w = x.res && /Cảnh báo/.test(x.res.responseMessage || '') ? x.res.responseMessage : ''; UI.toast(w ? esc(w) : 'Đã gửi duyệt phiên bản công thức – duyệt xong tự áp dụng', w ? 'warn' : 'ok'); } APP.refresh(); }); }); } });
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
          APP.askPortionReason(r.Id, 'Khóa & áp dụng', r.Note).then(pr => { if (pr === false) return; Store.act('Recipe/Lock', { form: { Id: r.Id, EffectiveFrom: from, Reason: pr }, tables: ['Recipe', 'StandardCost', 'Dishe'], demo: () => {
            Store.by('Recipe', 'DishId', r.DishId).filter(x => x.IsActive && x.Id !== r.Id).forEach(x => Store.update('Recipe', x.Id, { IsActive: 0, Status: 'Obsolete', EffectiveTo: U.addDays(from, -1) }));
            Store.update('Recipe', r.Id, { Status: 'Locked', IsActive: 1, LockedAt: U.iso(new Date()), LockedBy: Store.user.id, EffectiveFrom: from, SnapshotJson: JSON.stringify(Store.by('RecipeLine', 'RecipeId', r.Id).map(l => ({ i: l.IngredientId, q: l.Quantity }))) });
          } }).then(x => { if (!x.ok) return; close(); UI.toast('Đã khóa & áp dụng phiên bản ' + esc(r.VersionCode || ''), 'ok'); APP.refresh(); }); });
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
  // ---------- MENU-SET-2 (D-207 c, d): Thực đơn tuần theo menu (28 ô) – chế độ dữ liệu thật ở modules/menu-week.js (APP.menuWeekSet).
  // Bỏ lưới theo từng món của UI-6.11 / TDT-1 (gợi ý 5 món, Điền cả hàng, Chép ngày, Excel theo món).
  // ---------- Thực đơn dạng lịch tuần ----------
  const ms = { menu: null, mt: 'LUNCH' };
  APP.register('menu-menu', (el, f) => {
    if (Store.isLive) return APP.menuWeekSet(el, f);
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
        ${APP.portionOn ? `<div class="field"><label>Định lượng 1 suất</label><div class="row-flex"><span class="input pz-ro">${nilv(r.StandardServingSize) ? 'Chưa khai' : U.num(r.StandardServingSize)}</span><select class="select" id="dfUnit" style="max-width:140px" ${nilv(r.StandardServingSize) ? '' : 'disabled'}><option value="">gam</option>${units.map(u => `<option value="${esc(u.Id)}" ${u.Id === r.DefaultUnitId ? 'selected' : ''}>${esc(u.Code || u.Name || '')}</option>`).join('')}</select></div><div class="small muted">Bếp đổi ở tab Công thức của món.</div></div>` : `<div class="field"><label>Định lượng 1 suất</label><div class="row-flex"><input type="number" min="0" step="any" class="input" id="dfSize" style="max-width:140px" value="${nilv(r.StandardServingSize) ? '' : r.StandardServingSize}"><select class="select" id="dfUnit" style="max-width:140px"><option value="">— Đơn vị —</option>${units.map(u => `<option value="${esc(u.Id)}" ${u.Id === r.DefaultUnitId ? 'selected' : ''}>${esc(u.Code || u.Name || '')}</option>`).join('')}</select></div></div>`}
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
          const size = g('#dfSize') ? g('#dfSize').value : nilv(r.StandardServingSize) ? '' : r.StandardServingSize;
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
  UI.form = (t, row, opt) => (t === 'Dishe' && Store.isLive ? Promise.all(['DishCategorie', 'UnitMeasure', 'Dishe'].map(x => Store.ensure(x)).concat(APP.portionCfg())).then(() => dishForm(row, opt || {})) : baseForm(t, row, opt));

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

    // DLM-3 (D-230 a–g): công tắc bật → khối "định lượng 1 suất" ở trên, bảng cây phiên bản cũ chỉ để xem trong "Lịch sử công thức".
    let bindActs = null, on = false, pt = null, pzErr = '', pzSeq = 0, pzTimer = null;
    const pzNew = () => { st.pz = { size: null, l: {}, mx: {}, date: null }; };
    if (!st.pz) pzNew();

    let vers = [], act = null;
    const draw = () => loadVers().then(() => {
      const need = vers.filter(v => st.open.has(v.r.Id) || (!on && v === act)).map(v => v.r.Id);
      return Promise.all(need.map(loadCost)).then(render);
    });
    const loadVers = () => APP.portionCfg().then(() => { on = APP.portionOn; return Promise.all([Store.query('Recipe/GetByDishId', { dishId }), Store.ensure('UnitMeasure'), Store.ensure('Ingredient'), on ? pzLoad() : null]); }).then(([q]) => {
      vers = (q && q.ok ? q.list || [] : []).map(v => Object.assign(P(v), { r: P(v.recipe), lines: (v.listLine || []).map(P) })).sort((a, b) => b.r.VersionNo - a.r.VersionNo);
      act = vers.find(v => v.r.IsActive) || null;
      if (!st.open) st.open = new Set(on ? [] : vers.filter(v => OPEN_ST.includes(v.r.Status) || v === act).map(v => v.r.Id));
    });

    const summary = v => {
      if (!st.cmp || !act || v === act || v.r.Status === 'Obsolete') return '';
      const a = act.lines.filter(l => !isSub(l)), b = v.lines.filter(l => !isSub(l));
      const add = b.filter(l => !a.some(x => x.IngredientId === l.IngredientId)).length, rem = a.filter(x => !b.some(l => l.IngredientId === x.IngredientId)).length;
      const chg = b.filter(l => { const x = a.find(y => y.IngredientId === l.IngredientId); return x && lineKey(x) !== lineKey(l); }).length;
      return `So với ${esc(vcode(act.r))}: <span class="rt-add">+${add}</span> · <span class="rt-rem">−${rem}</span> · <span class="rt-chg">${chg} đổi</span>`;
    };

    const buttons = (v, top) => {
      if (on && !top && !['Locked', 'Obsolete'].includes(v.r.Status)) return '';
      const r = v.r, b = (a, t, cls) => `<button type="button" class="btn sm ${cls || ''}" data-a="${a}" data-id="${esc(r.Id)}">${t}</button>`;
      const busy = vers.some(x => OPEN_ST.includes(x.r.Status) && x !== v);
      if (r.Status === 'Draft' && canEdit) {
        if (st.instant === r.Id && canInstant) return b('apply', 'Lưu &amp; áp dụng', 'primary') + b('save', 'Lưu nháp');
        return b('save', 'Lưu nháp') + (!canFinal || !canInstant ? b('submit', 'Gửi duyệt', canInstant ? '' : 'primary') : '') + (canInstant ? b('apply', 'Áp dụng ngay', 'primary') : '');
      }
      if (r.Status === 'PendingApproval') return v.ApprovalCanDecide ? b('reject', 'Từ chối', 'danger') + b('approve', v.ApprovalScreenId === 'menu-recipe-l1' ? 'Duyệt cấp 1' : 'Duyệt &amp; áp dụng', 'primary')
        : `<span class="small muted">Chờ ${esc(v.ApprovalStepName || 'duyệt')}</span>`;
      if (r.Status === 'Approved' && canInstant) return b('apply', 'Áp dụng ngay', 'primary');
      if (r.Status === 'Locked' && v.ReviewRequestId && v.ReviewCanDecide && (!on || top)) {
        const prev = vers.find(x => x.r.Status === 'Obsolete' && ymd(x.r.EffectiveTo) === U.addDays(ymd(r.EffectiveFrom), -1));
        return b('undo', 'Hoàn tác' + (prev ? ' về ' + esc(vcode(prev.r)) : '')) + b('agree', 'Đồng ý', 'primary');
      }
      if ((r.Status === 'Locked' || r.Status === 'Obsolete') && canAdd && !top) return `<button type="button" class="btn sm" data-a="copy" data-id="${esc(r.Id)}" ${busy ? 'disabled title="Đang có bản nháp / chờ duyệt – sửa tiếp bản đó"' : ''}>Chép thành bản mới</button>`;
      return '';
    };

    // Lịch sử khi bật: đổi số ghi theo suất chuẩn của công thức → 1 suất, đơn vị g / ml.
    const per1 = (v, l, q) => { if (!on || q === null || q === undefined) return [q, unitOf(l)]; const [k, u] = pzUnit(unitOf(l)); return [(+q || 0) * k / (+v.r.StandardOutputQty || 100), u]; };
    const lineRows = v => {
      const r = v.r, ed = r.Status === 'Draft' && canEdit && !on, cmp = st.cmp && act && v !== act && r.Status !== 'Obsolete';
      const base = cmp ? act.lines : [];
      const rows = v.lines.slice().sort((a, b) => (a.SequenceNo || 0) - (b.SequenceNo || 0) || (a.SortOrder || 0) - (b.SortOrder || 0));
      const ordered = []; rows.filter(l => !isSub(l)).forEach(l => { ordered.push(l); if (l.SubstituteGroup) rows.filter(s => isSub(s) && s.SubstituteGroup === l.SubstituteGroup).forEach(s => ordered.push(s)); });
      rows.filter(l => isSub(l) && !ordered.includes(l)).forEach(l => ordered.push(l));
      const cols = showCost ? 10 : 8;
      const html = ordered.map(l => {
        const c = costLine(r.Id, l), o = cmp && !isSub(l) ? base.find(x => x.IngredientId === l.IngredientId && !isSub(x)) : null;
        const kind = !cmp || isSub(l) ? '' : !o ? 'add' : lineKey(o) !== lineKey(l) ? 'chg' : '';
        const was = (k, d) => kind === 'chg' && +(o[k] ?? 0) !== +(l[k] ?? 0) ? `<span class="rt-was">${U.num(k === 'Quantity' ? per1(act, o, o[k] ?? 0)[0] : o[k] ?? 0, d)}</span>` : '';
        const name = (c && c.ingredientName) || Store.label('Ingredient', l.IngredientId);
        const w = +(l.ExpectedWasteRate ?? 0) || 0, prep = c && c.prepWastePercent !== null && c.prepWastePercent !== undefined ? c.prepWastePercent : pct(prepPct(l));
        const gross = c ? c.grossQuantity : grossQty(l);
        const nb = kind === 'add' ? '<span class="rt-nb a">mới</span>' : kind === 'chg' ? '<span class="rt-nb c">đổi</span>' : '';
        if (isSub(l)) return `<tr class="rt-l rt-sub" data-l="${esc(l.Id)}" data-sub="1"><td class="l">⇄ ${esc(name)}<span class="sub">thay thế khi rẻ hơn – dùng tối đa ${ed ? `<input type="number" min="1" max="100" step="5" class="input rt-q" data-mx value="${l.MaxSharePct ?? 50}">` : U.num(l.MaxSharePct, 0)}%</span></td>
          <td colspan="${cols - 2}" class="l muted small">theo kế hoạch mua từng ngày</td><td class="rt-act">${ed ? `<button type="button" class="btn xs danger" data-del="${esc(l.Id)}" title="Bỏ nguyên liệu">✕</button>` : ''}</td></tr>`;
        return `<tr class="rt-l ${kind ? 'rt-' + kind : ''}" data-l="${esc(l.Id)}"><td class="l">${esc(name)}${nb}${c && c.priceIngredientName ? `<span class="sub">giá theo ${esc(c.priceIngredientName)}</span>` : ''}${ed && +l.Quantity > 0 ? ` <a href="javascript:void 0" class="small" data-addsub="${esc(l.Id)}">+ thay thế</a>` : ''}</td>
          <td></td><td></td>
          <td class="num nowrap">${ed ? `<input type="number" min="0" step="any" class="input rt-q" data-q value="${l.Quantity ?? ''}">` : U.num(per1(v, l, l.Quantity)[0], 3)} <span class="small muted">${esc(per1(v, l, 0)[1])}</span>${was('Quantity', 3)}</td>
          <td class="num">${ed ? `<input type="number" min="0" max="99" step="any" class="input rt-q rt-qs" data-w value="${w}">` : U.num(w, 1)}${was('ExpectedWasteRate', 1)}</td>
          <td class="num">${U.num(prep, 1)}${c && c.prepWasteSource === 'MEASURED' ? ' <span class="small muted">đo</span>' : ''}</td>
          <td class="num">${U.num(per1(v, l, gross)[0], 3)}</td>
          ${showCost ? `<td class="num">${c && c.unitPrice !== null && c.unitPrice !== undefined ? U.money(c.unitPrice) : c ? '<span class="bad small">thiếu giá</span>' : '–'}</td><td class="num">${c && c.amount !== null && c.amount !== undefined ? U.money(on ? c.amount / (+c.servings || +r.StandardOutputQty || 100) : c.amount) : '–'}</td>` : ''}
          <td class="rt-act">${ed ? `<button type="button" class="btn xs danger" data-del="${esc(l.Id)}" title="Bỏ nguyên liệu">✕</button>` : ''}</td></tr>`;
      }).join('');
      const removed = cmp ? base.filter(x => !isSub(x) && !v.lines.some(l => l.IngredientId === x.IngredientId)).map(x => `<tr class="rt-l rt-rem"><td class="l">${esc(Store.label('Ingredient', x.IngredientId))}<span class="rt-nb r">bỏ</span></td><td></td><td></td>
          <td class="num">${U.num(per1(act, x, x.Quantity)[0], 3)} <span class="small muted">${esc(per1(act, x, 0)[1])}</span></td><td class="num">${U.num(+(x.ExpectedWasteRate ?? 0) || 0, 1)}</td><td colspan="${cols - 5}"></td></tr>`).join('') : '';
      const add = ed ? `<tr class="rt-l"><td class="l" colspan="${cols}"><input class="input rt-addin" data-add="${esc(r.Id)}" placeholder="+ Gõ tên nguyên liệu để thêm (không cần dấu)" autocomplete="off">${Store.perm('scm-ingredient').add !== false && Store.perm('scm-ingredient').access !== false ? ' <a href="javascript:void 0" class="small" data-ingnew>+ Tạo nguyên liệu mới</a>' : ''}</td></tr>` : '';
      return html + removed + add + (!ordered.length && !ed ? `<tr class="rt-l"><td class="l muted small" colspan="${cols}">Chưa có nguyên liệu.</td></tr>` : '');
    };

    const render = () => {
      if (!box.isConnected) return;
      if (!vers.length) {
        box.innerHTML = `<div class="notice warn">${I('alert')}<div>Món chưa có công thức. ${canAdd ? `<button type="button" class="btn sm primary" data-a="new">${on ? 'Lập công thức' : '+ Phiên bản mới'}</button>` : ''}</div></div>`;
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
      const tree = `<div class="rt-bar">${canAdd ? `<button type="button" class="btn sm primary" data-a="new" ${busyTip}>+ Phiên bản mới</button>` : ''}
          <label class="rt-sw ${st.cmp ? 'on' : ''}" data-cmp><i></i> So sánh với bản đang áp dụng</label>
          <button type="button" class="btn sm" data-all>Mở tất cả</button><button type="button" class="btn sm" data-none>Thu gọn</button>
          ${showCost && act && !on ? `<span class="rt-res">Giá vốn đang áp dụng <b>${U.money(ac)}</b> / suất</span>` : ''}</div>
        <div class="table-wrap rt-wrap"><table class="table dc-table rt-table"><thead><tr><th class="l" style="min-width:200px">Phiên bản / nguyên liệu</th><th class="l">Trạng thái</th><th class="l">Hiệu lực</th>
          <th class="num">${on ? 'Chín 1 suất' : 'Định lượng tinh / 100 suất'}</th><th class="num" title="Hao hụt khi nấu">Hao hụt chế biến %</th><th class="num" title="Theo số cân phiếu sơ chế (dạng sơ chế) hoặc % chuẩn của nguyên liệu">Hao hụt sơ chế %</th><th class="num">${on ? 'Sống cần 1 suất' : 'Lượng cần mua / 100 suất'}</th>
          ${showCost ? `<th class="num">Đơn giá</th><th class="num">${on ? 'Chi phí 1 suất' : 'Thành tiền / 100 suất'}</th>` : ''}<th></th></tr></thead><tbody>${rows}</tbody></table></div>
        <div class="rt-leg small muted"><span>▸ bấm dòng phiên bản để mở / gập nguyên liệu</span><span><span class="rt-nb a">mới</span> <span class="rt-nb r">bỏ</span> <span class="rt-nb c">đổi</span> so với bản đang áp dụng (số cũ gạch ngang)</span></div>`;
      if (!on || !pt || !pt.recipeId) { box.innerHTML = tree; bind(); return; }
      box.innerHTML = `<div class="pz" data-pz>${pzHtml()}</div><details class="pz-his" ${st.his ? 'open' : ''}><summary>Lịch sử công thức <span class="muted">(${U.num(vers.length)} bản)</span></summary><div class="pz-hb">${tree}</div></details>`;
      const dt = box.querySelector('.pz-his'); dt.ontoggle = () => { st.his = dt.open; };
      bind(); pzBind();
    };

    // ===== DLM-3 (D-230 a–g, mockup docs/frontend-handoff/assets/dinh-luong-mon "Món ăn (Bếp)"): định lượng 1 suất sửa thẳng trên công thức đang áp dụng =====
    // Mọi số theo 1 suất đã nấu chín, máy chủ tính (Recipe/GetPortion, PreviewPortion – cùng hàm với giá thành chuẩn). Lưu → máy chủ tự lập bản nháp (Recipe/SavePortion);
    // gửi duyệt, áp dụng, hậu kiểm, hoàn tác dùng đúng luồng cũ.
    const pzUnit = n => { const u = String(n || '').trim().toLowerCase(); return /^(kg|kilogram|kilogam|ki-lô-gam|kí-lô-gam)$/.test(u) ? [1000, 'g'] : /^(g|gam|gram)$/.test(u) ? [1, 'g'] : /^(l|lít|lit)$/.test(u) ? [1000, 'ml'] : [1, u]; };
    const pzPrice = n => { const [k, u] = pzUnit(n); return k === 1000 ? (u === 'g' ? 'kg' : 'lít') : u; };
    const nv = t => { const x = String(t ?? '').trim().replace(/\s/g, '').replace(',', '.'); return x === '' || isNaN(x) ? NaN : +x; };
    const iv = n => String(+(+n || 0).toFixed(2)).replace('.', ',');
    const qf = v => U.num(v, Math.abs(v) >= 100 ? 0 : Math.abs(v) >= 10 ? 1 : 2);
    const pzVer = () => vers.find(v => v.r.Id === pt.recipeId);
    const pzDirty = () => st.pz.size !== null || Object.keys(st.pz.l).length > 0 || Object.keys(st.pz.mx).length > 0;
    const pzCanEdit = () => { const v = pzVer(); return canEdit && !!v && (v.r.Status === 'Draft' || (v.r.Status === 'Locked' && v.r.IsActive)); };
    const pzSize = () => (st.pz.size !== null && nv(st.pz.size) > 0 ? nv(st.pz.size) : pt.size);
    // Lượng chín gõ tay đi theo định lượng nếu sau đó đổi định lượng (trừ nguyên liệu giữ nguyên số, món khai lần đầu).
    const pzCooked = (l, x) => { const v = pzVer(), n = nv(x.cooked); return l && !l.fixed && v && +v.r.PortionSize > 0 && x.at > 0 ? n * pzSize() / x.at : n; };
    const pzBad = () => (st.pz.size !== null && !(nv(st.pz.size) > 0)) || Object.values(st.pz.l).some(x => ['cooked', 'cook', 'swell', 'prep'].some(k => x[k] !== undefined && isNaN(nv(x[k]))));
    const pzBody = () => ({
      dishId, size: st.pz.size === null ? null : nv(st.pz.size),
      listLine: Object.keys(st.pz.l).map(id => { const x = st.pz.l[id], l = pt && pt.listLine.find(z => z.ingredientId === id && !z.isSubstitute), o = { ingredientId: id };
        if (x.cooked !== undefined) o.cooked = +pzCooked(l, x).toFixed(4);
        if (x.cook !== undefined) o.cookWastePercent = nv(x.cook);
        if (x.swell !== undefined) o.swell = nv(x.swell);
        if (x.prep !== undefined) o.prepWastePercent = nv(x.prep);
        return o; }),
    });
    const pzLoad = () => Store.query('Recipe/GetPortion', { dishId }).then(x => {
      pt = x.ok ? x.data : null; pzErr = '';
      return pt && pt.recipeId && pzDirty() && !pzBad() ? Store.act('Recipe/PreviewPortion', { json: pzBody(), quiet: true }).then(y => { if (y.ok && y.data) pt = y.data; else pzErr = y.message || ''; }) : null;
    });

    const pzWas = (o, w, f) => (pt.changed && o !== null && o !== undefined && f(o) !== f(w) ? `<s>${f(o)}</s> ` : '') + f(w);
    const pzBar = () => {
      const v = pzVer(), dirty = pzDirty(), draft = v.r.Status === 'Draft';
      if (!pzCanEdit() || !(dirty || draft || !pt.declared)) return '';
      const min = ymd(pt.earliestDate), b = (a, t, cls) => `<button type="button" class="btn ${cls || ''}" data-p="${a}" ${pzErr || pzBad() ? 'disabled' : ''}>${t}</button>`;
      return `<div class="pz-sv"><label for="pzD">Áp dụng từ</label><input type="date" class="input" id="pzD" value="${esc(st.pz.date || min)}" min="${esc(min)}"><span class="pz-nh">Ngày đã phát hành kế hoạch nấu giữ số cũ.</span><span class="sp"></span><span class="pz-bt">`
        + (dirty ? '<button type="button" class="btn" data-p="cancel">Hủy</button>' : draft && act ? '<button type="button" class="btn" data-p="drop">Bỏ bản nháp</button>' : '')
        + (dirty || !draft ? b('save', 'Lưu nháp') : '') + (!canFinal || !canInstant ? b('submit', canInstant ? 'Gửi COO duyệt' : 'Gửi duyệt', canInstant ? '' : 'primary') : '') + (canInstant ? b('apply', 'Áp dụng ngay', 'primary') : '') + '</span></div>';
    };
    const pzMsg = () => pzErr ? `<div class="pz-er" role="alert">${esc(pzErr)}</div>` : '';
    // KHT-FINAL: định lượng luôn là cân chín – thiếu hao hụt nấu / tỷ lệ nở thì lượng sống = lượng chín. Chỉ nhắc, không chặn, không tự điền.
    const pzGap = () => {
      const by = k => pt.listLine.filter(l => l.cookGap === k).map(l => esc(l.ingredientName || '')), a = by('COOK'), b = by('SWELL');
      return a.length || b.length ? `<div class="notice warn mb">${I('alert')}<div><b>Lượng sống có thể chưa đúng</b>${a.length ? `Chưa khai hao hụt nấu: ${a.join(', ')}. ` : ''}${b.length ? `Chưa khai tỷ lệ nở: ${b.join(', ')}. ` : ''}Bếp cân thử rồi nhập ở cột Hao hụt hoặc nở khi nấu.</div></div>` : '';
    };
    const pzFacts = () => {
      const DOW = ['Chủ nhật', 'Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7'];
      const it = (t, d) => `<div><dt>${t}</dt><dd>${d}</dd></div>`, m = v => U.money(v), p = v => U.num(v, 1) + ' %';
      return it('Nguyên liệu sống cần', pzWas(pt.currentRawWeight, pt.rawWeight, v => qf(v) + ' g'))
        + (showCost && pt.costPerServing !== null ? it('Chi phí 1 suất' + (pt.costComplete ? '' : ' <span class="bad">thiếu giá</span>'), pzWas(pt.currentCostPerServing, pt.costPerServing, m)) : '')
        + (showCost ? (pt.listMeal || []).filter(x => x.fcPct !== null).map(x => it(`FC suất ${esc(String(x.mealName || '').toLowerCase())}${x.optionNo > 1 ? ' ' + x.optionNo : ''} ${DOW[new Date(ymd(x.date) + 'T00:00:00').getDay()]} ${dm(x.date)}`, `<span title="Chi phí nguyên liệu trên giá bán ${U.money(x.sellPrice)}" class="${x.over ? 'bad' : ''}">${pzWas(x.currentFcPct, x.fcPct, p)}</span>`)).join('') : '');
    };
    const pzRows = () => {
      const ed = pzCanEdit(), v = pzVer(), ls = pt.listLine, std = ls.filter(l => !l.isSubstitute), out = [];
      std.forEach(l => { out.push(l); if (l.substituteGroup) ls.filter(s => s.isSubstitute && s.substituteGroup === l.substituteGroup).forEach(s => out.push(s)); });
      ls.filter(s => s.isSubstitute && !out.includes(s)).forEach(s => out.push(s));
      const span = showCost ? 6 : 4;
      const rm = l => ed ? `<td class="pz-x"><button type="button" class="btn xs" data-rm="${esc(l.ingredientId)}" title="Bỏ nguyên liệu" aria-label="Bỏ ${esc(l.ingredientName || '')}">✕</button></td>` : '';
      const html = out.map(l => {
        const id = l.ingredientId, x = st.pz.l[id] || {}, nm = esc(l.ingredientName || '');
        const inp = (k, val, lab, isC) => `<input class="pz-i ${isC ? 'c' : ''} ${x[k] !== undefined && isNaN(nv(x[k])) ? 'e' : ''}" inputmode="decimal" autocomplete="off" data-k="${k}|${esc(id)}" value="${esc(val)}" aria-label="${lab} ${nm}">`;
        if (l.isSubstitute) return `<tr class="sub"><td><b>⇄ ${nm}</b><small>thay thế khi rẻ hơn</small></td><td colspan="${span}" data-l="Dùng tối đa">${ed ? `<input class="pz-i" inputmode="numeric" data-k="mx|${esc(id)}" value="${esc(st.pz.mx[id] ?? iv(l.maxSharePct ?? 50))}" aria-label="Dùng tối đa ${nm}">` : U.num(l.maxSharePct, 0)} %</td>${rm(l)}</tr>`;
        const isNew = act && v !== act && l.currentCooked === null, u = esc(l.unitName || ''), qu = q => qf(q) + ' ' + (l.unitName || '');
        const old = (o, w, f) => (pt.changed && o !== null && o !== undefined && f(o) !== f(w) ? `<s>${esc(f(o))}</s>` : '');
        const lockPrep = l.prepWasteSource === 'MEASURED' || isPrepped(Store.get('Ingredient', id)), swell = x.swell !== undefined ? nv(x.swell) !== 0 : l.swell !== null;
        const cookV = swell ? x.swell ?? iv(l.swell || 0) : x.cook ?? iv(l.cookWastePercent);
        return `<tr><td><b>${nm}</b>${isNew ? '<span class="rt-nb a">mới</span>' : ''}${l.fixed ? '<small>giữ nguyên khi đổi định lượng</small>' : ''}${l.warning ? `<small class="bad">${esc(l.warning)}</small>` : ''}<span data-o="g|${esc(id)}">${l.cookGap ? `<small class="bad">${l.cookGap === 'SWELL' ? 'chưa khai tỷ lệ nở' : 'chưa khai hao hụt nấu'}</small>` : ''}</span>${ed ? `<button type="button" class="pz-lk" data-psub="${esc(id)}">+ thay thế</button>` : ''}</td>
          <td class="n" data-l="Chín"><span data-o="oq|${esc(id)}">${old(l.currentCooked, l.cooked, qu)}</span> ${ed ? inp('cooked', x.cooked !== undefined && !x.at ? x.cooked : x.cooked !== undefined ? (nv(x.cooked) === pzCooked(l, x) || isNaN(nv(x.cooked)) ? x.cooked : iv(pzCooked(l, x))) : iv(l.cooked), 'Lượng chín', x.cooked !== undefined) + ` <span class="u">${u}</span>` : esc(qu(l.cooked))}</td>
          <td class="n" data-l="Khi nấu">${ed ? inp(swell ? 'swell' : 'cook', cookV, swell ? 'Tỷ lệ nở' : 'Hao hụt nấu', x.cook !== undefined || x.swell !== undefined) + `<select class="pz-m" data-md="${esc(id)}" aria-label="Cách tính khi nấu ${nm}"><option value="cook" ${swell ? '' : 'selected'}>% hao</option><option value="swell" ${swell ? 'selected' : ''}>lần nở</option></select>` : swell ? 'nở ' + U.num(l.swell, 2) + ' lần' : l.cookWastePercent ? U.num(l.cookWastePercent, 1) + ' %' : '–'}</td>
          <td class="n" data-l="Hao hụt sơ chế">${ed && !lockPrep ? inp('prep', x.prep ?? iv(l.prepWastePercent), 'Hao hụt sơ chế', x.prep !== undefined) + ' <span class="u">%</span>' : U.num(l.prepWastePercent, 1) + ' %' + (l.prepWasteSource === 'MEASURED' ? '<small>theo số cân</small>' : '')}</td>
          <td class="n" data-l="Sống cần"><span data-o="r|${esc(id)}">${old(l.currentRaw, l.raw, qu)} <b>${esc(qu(l.raw))}</b></span></td>
          ${showCost ? `<td class="n" data-l="Đơn giá">${l.unitPrice === null ? '<span class="bad">thiếu giá</span>' : U.money(l.unitPrice) + (l.priceUnitName ? '/' + esc(pzPrice(l.priceUnitName)) : '')}</td><td class="n" data-l="Chi phí"><span data-o="a|${esc(id)}">${l.amount === null ? '–' : old(l.currentAmount, l.amount, U.money) + ' ' + U.money(l.amount)}</span></td>` : ''}${rm(l)}</tr>`;
      }).join('');
      const gone = act && v !== act ? act.lines.filter(x => !isSub(x) && !std.some(l => l.ingredientId === x.IngredientId)).map(x => { const [q, u] = per1(act, x, x.Quantity); return `<tr class="gone"><td><s>${esc(Store.label('Ingredient', x.IngredientId))}</s><span class="rt-nb r">bỏ</span></td><td class="n" data-l="Chín"><s>${qf(q)} ${esc(u)}</s></td><td colspan="${span - 1 + (ed ? 1 : 0)}"></td></tr>`; }).join('') : '';
      return html + gone || `<tr><td colspan="${span + 2}" class="muted">Chưa có nguyên liệu.</td></tr>`;
    };
    const pzHtml = () => {
      const v = pzVer(), ed = pzCanEdit(), r = v.r, [lab, col] = statusOf(r, v), sz = pzSize(), u = esc(pt.unitName);
      const note = r.Status === 'Draft' ? (act ? 'Đang sửa bản nháp, bếp vẫn nấu theo công thức đang áp dụng.' : 'Bản nháp, món chưa có công thức đang áp dụng.') + (/Từ chối:/.test(r.Note || '') ? ' ' + esc((/Từ chối:[^\n]*/.exec(r.Note) || [''])[0]) : '')
        : r.Status === 'PendingApproval' || r.Status === 'Approved' ? 'Áp dụng từ ' + dmy(r.EffectiveFrom) + '. Duyệt xong hoặc từ chối mới sửa tiếp được.' : v.ReviewRequestId ? 'Lý do đổi: ' + esc(v.ReviewReason || 'không ghi') : '';
      return `<div class="pz-h">${UI.tag(lab, col)}${v.ReviewRequestId ? UI.tag('Chờ COO hậu kiểm', 'orange') : ''}${pt.declared || r.Status !== 'Locked' ? '' : UI.tag('Chưa khai định lượng', 'orange')}<span class="pz-nh">${note}</span><span class="sp"></span><span class="pz-bt" data-stop>${r.Status === 'Draft' ? '' : buttons(v, true)}</span></div>
        <div class="pz-top"><div><label for="pzS">Định lượng 1 suất, đã nấu chín</label>
          ${ed ? `<span class="pz-st ${pt.declared && sz !== pt.currentSize ? 'c' : ''}"><button type="button" data-gs="-1" aria-label="Giảm định lượng">−</button><input id="pzS" inputmode="decimal" autocomplete="off" data-k="size|" value="${esc(st.pz.size ?? iv(pt.size))}"><em>${u}</em><button type="button" data-gs="1" aria-label="Tăng định lượng">+</button></span>`
            : `<div class="pz-big">${pzWas(pt.declared ? pt.currentSize : null, pt.size, x => qf(x) + ' ' + pt.unitName)}</div>`}</div><dl data-o="facts">${pzFacts()}</dl></div>
        <div data-o="msg">${pzMsg()}</div>
        ${!pt.declared && ed && !(+r.PortionSize > 0) ? '<div class="pz-tip">Món chưa khai định lượng. Cân một suất đã nấu chín rồi nhập số cân; lần đầu chỉ ghi số, không đổi nguyên liệu.</div>' : ''}
        <div data-o="gap">${pzGap()}</div>
        <div data-o="bar">${pzBar()}</div>
        <div class="table-wrap pz-w"><table class="pz-t"><thead><tr><th>Nguyên liệu 1 suất</th><th class="n">Chín</th><th class="n">Hao hụt hoặc nở khi nấu</th><th class="n">Hao hụt sơ chế</th><th class="n">Sống cần</th>${showCost ? '<th class="n">Đơn giá</th><th class="n">Chi phí</th>' : ''}${ed ? '<th></th>' : ''}</tr></thead><tbody>${pzRows()}</tbody></table></div>
        ${ed ? `<div class="pz-add"><input class="input" id="pzAdd" placeholder="+ Thêm nguyên liệu: gõ tên" autocomplete="off" aria-label="Thêm nguyên liệu"><span id="pzAq" class="hide"><input class="pz-i" id="pzAn" inputmode="decimal" autocomplete="off" aria-label="Lượng chín 1 suất"> <span class="u" id="pzAu"></span> <button type="button" class="btn sm primary" id="pzAb">Thêm</button></span>${Store.perm('scm-ingredient').add !== false && Store.perm('scm-ingredient').access !== false ? '<a href="javascript:void 0" class="small" id="pzAi">Tạo nguyên liệu mới</a>' : ''}</div>` : ''}`;
    };

    const pzHost = () => box.querySelector('[data-pz]');
    // Số máy chủ vừa tính → chỉ thay các ô kết quả, giữ nguyên ô đang gõ.
    const pzPatch = () => {
      const host = pzHost(); if (!host) return;
      const tmp = document.createElement('div'); tmp.innerHTML = pzHtml();
      const key = r => [...r.querySelectorAll('[data-k]')].map(e => e.dataset.k).join(), cur = document.activeElement;
      if (key(tmp) !== key(host)) { const k = host.contains(cur) ? cur.dataset.k : null; host.innerHTML = tmp.innerHTML; pzBind(); bindActs(host); const n = k && host.querySelector(`[data-k="${k}"]`); if (n) n.focus({ preventScroll: true }); return; }
      host.querySelectorAll('[data-o]').forEach(e => { const n = tmp.querySelector(`[data-o="${e.dataset.o}"]`); if (n && !(e.dataset.o === 'bar' && e.contains(cur) && cur.type === 'date') && n.innerHTML !== e.innerHTML) e.innerHTML = n.innerHTML; });
      host.querySelectorAll('[data-k]').forEach(e => { const n = tmp.querySelector(`[data-k="${e.dataset.k}"]`); e.className = n.className; if (e !== cur) e.value = n.value; });
      const a = host.querySelector('.pz-st'), b = tmp.querySelector('.pz-st'); if (a && b) a.className = b.className;
      pzBindBar();
    };
    const pzPreview = now => {
      clearTimeout(pzTimer);
      if (pzBad()) { pzErr = 'Nhập số vào ô đang tô đỏ.'; return pzPatch(); }
      const n = ++pzSeq;
      pzTimer = setTimeout(() => Store.act('Recipe/PreviewPortion', { json: pzBody(), quiet: true }).then(x => { if (n !== pzSeq || !box.isConnected) return; if (x.ok && x.data) { pt = x.data; pzErr = ''; } else pzErr = x.message || 'Không tính được'; pzPatch(); }), now ? 0 : 300);
    };
    // Lưu phần đang sửa vào bản nháp (chưa có thì máy chủ tự lập) → trả bản nháp; null = lỗi (đã báo).
    const pzSave = () => {
      clearTimeout(pzTimer); pzSeq++;
      if (pzBad()) { pzErr = 'Nhập số vào ô đang tô đỏ.'; pzPatch(); return Promise.resolve(null); }
      const mx = st.pz.mx, date = st.pz.date, draft = pzVer().r.Status === 'Draft';
      const go = draft && st.pz.size === null && !Object.keys(st.pz.l).length ? Promise.resolve(pt.recipeId) : Store.act('Recipe/SavePortion', { json: pzBody(), tables: ['Recipe', 'RecipeLine'] }).then(x => (x.ok ? x.data : null));
      return go.then(id => {
        if (!id) return null;
        pzNew(); st.pz.date = date; Object.keys(costs).forEach(k => delete costs[k]);
        return loadVers().then(() => {
          const v = vers.find(x => x.r.Id === id);
          return Object.keys(mx).reduce((p, ing) => p.then(ok => { const l = v.lines.find(z => z.IngredientId === ing && isSub(z)), m = nv(mx[ing]); return !ok || !l || +l.MaxSharePct === m ? ok : Store.act('RecipeLine/Update', { method: 'PUT', form: Object.assign({}, l, { Quantity: 0, MaxSharePct: m }) }).then(x => !!x.ok); }), Promise.resolve(true)).then(ok => { render(); return ok ? v : null; });
        });
      });
    };
    const pzSubmit = v => {
      const from = st.pz.date || ymd(pt.earliestDate);
      const send = pr => Store.act('Recipe/Submit', { form: { id: v.r.Id, effectiveFrom: from, reason: pr }, tables: ['Recipe', 'ApprovalRequest'] }).then(x => { if (!x.ok) return; pzNew(); const w = x.res && /Cảnh báo/.test(x.res.responseMessage || '') ? x.res.responseMessage : ''; if (w) UI.toast(esc(w), 'warn'); return after(w ? '' : 'Đã gửi duyệt'); });
      if (!v.lines.length) return UI.toast('Công thức phải có ít nhất 1 nguyên liệu', 'err');
      return UI.confirm(`Gửi duyệt công thức áp dụng từ ${dmy(from)}? Trong lúc chờ duyệt không sửa được.`, () => APP.askPortionReason(v.r.Id, 'Gửi duyệt').then(pr => pr === false ? null : send(pr)), { ok: 'Gửi duyệt' });
    };
    const pzBindBar = () => {
      const host = pzHost(), d = host.querySelector('#pzD'); if (d) d.onchange = () => { st.pz.date = d.value && d.value >= d.min ? d.value : d.min; d.value = st.pz.date; };
      host.querySelectorAll('[data-p]').forEach(b => b.onclick = () => {
        const a = b.dataset.p;
        if (a === 'cancel') { pzNew(); return draw(); }
        if (a === 'drop') return UI.confirm('Bỏ bản nháp? Món giữ công thức đang áp dụng.', () => Store.act('Recipe/DiscardPortion?dishId=' + encodeURIComponent(dishId), { tables: ['Recipe', 'RecipeLine'] }).then(x => { if (!x.ok) return; pzNew(); after('Đã bỏ bản nháp'); }), { danger: true, ok: 'Bỏ bản nháp' });
        const date = st.pz.date || ymd(pt.earliestDate);
        b.disabled = true;
        pzSave().then(v => { if (!v) { if (b.isConnected) b.disabled = false; return; } if (a === 'save') return UI.toast('Đã lưu nháp công thức', 'ok'); return a === 'submit' ? pzSubmit(v) : applyDlg(v, false, date); });
      });
    };
    const pzBind = () => {
      const host = pzHost(); if (!host) return;
      pzBindBar();
      const line = id => pt.listLine.find(l => l.ingredientId === id && !l.isSubstitute);
      host.querySelectorAll('[data-k]').forEach(i => {
        const [k, id] = i.dataset.k.split('|');
        i.onfocus = () => i.select();
        i.oninput = () => {
          if (k === 'size') st.pz.size = i.value;
          else if (k === 'mx') { st.pz.mx[id] = i.value; return pzPatch(); }
          else { const x = st.pz.l[id] || (st.pz.l[id] = {}); x[k] = i.value; if (k === 'cooked') x.at = pzSize(); }
          pzPreview();
        };
        // Enter xuống ô cùng cột.
        i.onkeydown = e => { if (e.key !== 'Enter') return; e.preventDefault(); const all = [...host.querySelectorAll(`[data-k^="${k}|"]`)], nx = all[all.indexOf(i) + 1]; if (nx) nx.focus(); };
      });
      host.querySelectorAll('[data-gs]').forEach(b => b.onclick = () => {
        const step = pt.byPiece ? 1 : 10, c = pzSize(), n = +b.dataset.gs > 0 ? Math.floor(c / step + 1e-9) * step + step : Math.ceil(c / step - 1e-9) * step - step;
        st.pz.size = iv(Math.min(pt.maxSize, Math.max(pt.minSize, n))); pzPreview(true);
      });
      host.querySelectorAll('[data-md]').forEach(m => m.onchange = () => {
        const id = m.dataset.md, l = line(id), x = st.pz.l[id] || (st.pz.l[id] = {});
        if (m.value === 'swell') { delete x.cook; x.swell = l.swell ? iv(l.swell) : ''; } else { x.swell = '0'; x.cook = iv(l.cookWastePercent); }
        pzErr = ''; if (m.value === 'swell' && !x.swell) pzErr = 'Nhập tỷ lệ nở: 1 phần khô nấu ra mấy phần chín (gạo thường 2,3).';
        pzPatch(); const n = host.querySelector(`[data-k="${m.value}|${id}"]`); if (n) n.focus();
        if (m.value === 'cook' || x.swell) pzPreview(true);
      });
      host.querySelectorAll('[data-rm]').forEach(b => b.onclick = () => UI.confirm('Bỏ nguyên liệu này khỏi công thức?', () => pzSave().then(v => { const l = v && v.lines.find(z => z.IngredientId === b.dataset.rm); if (l) return Store.act('RecipeLine/Delete?id=' + encodeURIComponent(l.Id), { method: 'DELETE', tables: ['RecipeLine'] }).then(x => x.ok && after()); }), { danger: true, ok: 'Bỏ' }));
      host.querySelectorAll('[data-psub]').forEach(b => b.onclick = () => pzSave().then(v => { const l = v && v.lines.find(z => z.IngredientId === b.dataset.psub && !isSub(z)); if (l) subDlg(v, l); }));
      const add = host.querySelector('#pzAdd'); if (!add) return;
      const pick = () => { const t = add.value.trim(), code = t.split(' · ').pop(), rows = Store.rows('Ingredient'); return t ? rows.find(i => i.Code === code) || rows.find(i => (i.Name || '').toLowerCase() === t.toLowerCase()) : null; };
      UI.suggest(add, () => APP.recipeIngredients().map(i => ({ value: (i.Name || '') + ' · ' + (i.Code || ''), text: i.Name || '', sub: i.Code || '' })));
      add.onchange = () => {
        const ing = pick(), q = host.querySelector('#pzAq'); q.classList.toggle('hide', !ing);
        if (!ing) return add.value.trim() && UI.toast('Không có nguyên liệu này trong danh mục', 'warn');
        if (pt.listLine.some(l => l.ingredientId === ing.Id)) { add.value = ''; q.classList.add('hide'); return UI.toast('Nguyên liệu đã có trong công thức', 'warn'); }
        host.querySelector('#pzAu').textContent = pzUnit(Store.label('UnitMeasure', ing.BaseUnitId || ing.UnitId))[1] + ' chín 1 suất'; host.querySelector('#pzAn').focus();
      };
      const addGo = () => {
        const ing = pick(), n = nv(host.querySelector('#pzAn').value); if (!ing) return; if (!(n > 0)) return UI.toast('Nhập lượng chín cho 1 suất, lớn hơn 0', 'err');
        const unit = ing.BaseUnitId || ing.UnitId || null, k = pzUnit(Store.label('UnitMeasure', unit))[0];
        pzSave().then(v => v && Store.act('RecipeLine/Insert', { form: { RecipeId: v.r.Id, IngredientId: ing.Id, Quantity: +(n * (+v.r.StandardOutputQty || 100) / k).toFixed(6), UnitId: unit, UomId: unit, ExpectedWasteRate: 0, WastePercent: '', SequenceNo: v.lines.length + 1, SortOrder: v.lines.length + 1 }, tables: ['RecipeLine'] })
          // Ghi lại qua SavePortion: máy chủ tự quy đổi đúng đơn vị của nguyên liệu.
          .then(x => x.ok && Store.act('Recipe/SavePortion', { json: { dishId, listLine: [{ ingredientId: ing.Id, cooked: n }] }, tables: ['RecipeLine'] })).then(x => x && x.ok && after('Đã thêm ' + (ing.Name || 'nguyên liệu'))));
      };
      host.querySelector('#pzAb').onclick = addGo; host.querySelector('#pzAn').onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); addGo(); } };
      const ai = host.querySelector('#pzAi'); if (ai) ai.onclick = () => UI.form('Ingredient', null, { title: 'Nguyên liệu', onSave: () => Store.reload(['Ingredient']).then(draw) });
      const want = APP._wantRecipeIng && Date.now() - (APP._wantRecipeIngAt || 0) < 20000 ? APP._wantRecipeIng : null, wi = want && host.querySelector(`[data-k="cooked|${want}"]`);
      if (wi) { APP._wantRecipeIng = null; const tr = wi.closest('tr'); UI.flashRow ? UI.flashRow(tr) : tr.scrollIntoView({ block: 'center' }); setTimeout(() => wi.focus({ preventScroll: true }), 120); }
    };

    // Lưu các ô đã sửa của bản Nháp (định lượng, hao hụt chế biến, % dùng tối đa của dòng thay thế).
    const saveDraft = rid => {
      if (on) return Promise.resolve(true); // DLM-3: khối định lượng đã lưu trước khi mở hộp áp dụng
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
    const applyDlg = (v, viaApproval, d0) => {
      const r = v.r;
      UI.modal({
        title: (viaApproval ? 'Duyệt & áp dụng ' : 'Áp dụng ') + vcode(r), size: 'sm',
        body: `<div class="field"><label>Áp dụng từ ngày</label><input type="date" class="input" id="apD" ${viaApproval ? 'disabled' : ''}><div class="small muted mt" id="apE"></div></div>
          <div id="apW"></div><div class="field hide" id="apRw"><label>${viaApproval ? 'Ghi chú duyệt' : 'Lý do'} <span class="req">*</span></label><textarea class="input" rows="3" id="apR"></textarea><div class="small muted" id="apRn"></div></div>`,
        foot: `<button type="button" class="btn" data-close>Hủy</button><button type="button" class="btn primary" id="apOk" disabled>${viaApproval ? 'Duyệt &amp; áp dụng' : 'Áp dụng'}</button>`,
        onMount: (m, close) => {
          const dI = m.querySelector('#apD'), ok = m.querySelector('#apOk'), rI = m.querySelector('#apR');
          let chk = null;
          // MUA-01.2: có dòng định lượng khác thường → lý do bắt buộc khi Áp dụng (bản Chờ duyệt: người gửi đã ghi lý do, người duyệt chỉ xem).
          const needR = () => chk && (chk.reasonRequired || (!viaApproval && (chk.listPortionWarning || []).length > 0));
          const sync = () => { ok.disabled = !chk || chk.blocked || (needR() && rI.value.trim().length < (chk.reasonRequired ? 1 : 3)); ok.textContent = (viaApproval ? 'Duyệt & áp dụng' : 'Áp dụng') + (chk && !chk.blocked ? ' từ ' + dmy(chk.effectiveFrom) : ''); };
          const check = d => Store.query('Recipe/CheckApply', d ? { id: r.Id, effectiveFrom: d } : { id: r.Id }).then(x => {
            if (!m.isConnected) return;
            chk = x && x.ok ? x.data : null;
            if (!chk) { m.querySelector('#apW').innerHTML = '<div class="notice err">Không kiểm được ngày áp dụng.</div>'; return sync(); }
            if ((!d || d === d0) && !viaApproval) dI.value = d === d0 && d ? d : ymd(chk.effectiveFrom);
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
            if ((chk.listPortionWarning || []).length) m.querySelector('#apW').insertAdjacentHTML('afterbegin', `<div class="notice warn mb">${I('alert')}<div><b>Định lượng khác thường</b>${chk.listPortionWarning.map(esc).join('<br>')}<div class="small mt">Sửa lại nếu nhầm đơn vị; nếu đúng, ghi lý do.</div></div></div>`);
            m.querySelector('#apRw').classList.toggle('hide', !needR());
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
          check(viaApproval ? ymd(r.EffectiveFrom) : d0 || null);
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
      bindActs = root => root.querySelectorAll('[data-a]').forEach(b => b.onclick = e => {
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
          const send = pr => Store.act('Recipe/Submit', { form: { id: v.r.Id, effectiveFrom: U.addDays(today, 1), reason: pr }, tables: ['Recipe', 'ApprovalRequest'] }).then(x => { if (!x.ok) return; const w = x.res && /Cảnh báo/.test(x.res.responseMessage || '') ? x.res.responseMessage : ''; if (w) UI.toast(esc(w), 'warn'); return after(w ? '' : 'Đã gửi duyệt'); });
          return saveDraft(v.r.Id).then(ok => ok && UI.confirm('Gửi duyệt phiên bản ' + esc(vcode(v.r)) + '? Sau khi gửi không sửa được định lượng; duyệt xong là áp dụng.',
            () => APP.askPortionReason(v.r.Id, 'Gửi duyệt').then(pr => pr === false ? null : send(pr)), { ok: 'Gửi duyệt' }));
        }
      });
      bindActs(box);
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
        subDlg(v, std);
      });
    };
    const subDlg = (v, std) => {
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
            out.querySelector('#rvGo').onclick = () => { ms.menu = d.menuId; ms.mt = mt; close(); APP.go(Store.isLive ? 'menu-menu?week=' + U.addDays(date, -((new Date(date + 'T00:00').getDay() + 6) % 7)) : 'menu-menu'); };
          });
        };
      }
    }));
  });
  // ---------- Yêu cầu đổi món: tạo + gửi duyệt (MenuChangeRequest/Create) ----------
  APP.register('menu-change-request', (el, f) => {
    // UI-6.13 (D-91): mục menu đã ẩn – link cũ / thông báo mở màn Thực đơn tuần, tab Đổi món.
    // MENU-SET-6 (D-209 c): #/menu-menu trơn = danh sách tuần → mở thẳng tuần này, tab Đổi món.
    if (Store.isLive) { const t = Store.ctx.date, mon = U.addDays(t, -((new Date(t + 'T00:00').getDay() + 6) % 7)); return APP.go('menu-menu?week=' + mon + '&tab=chg'); }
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

/* TDM-3 (D-224, mockup lap-thuc-don-tuan): + hộp Lập thực đơn (năm / tháng / tuần ISO, 4 cách lập), cột Kiểu lập, kiểu “chọn từng món” (lưới nhóm món, + / − dòng),
 * Không phục vụ, thanh cảnh báo có lọc, hộp Gửi duyệt / Duyệt & công bố có ô “đã xem”, Hệ thống gợi ý (chỉ ô trống / cả tuần), Đổi kiểu lập.
 * MENU-SET-2 (D-207 c, d – mockup "thuc-don-theo-menu" bản 2, anh duyệt 20/12/2026): Thực đơn tuần theo menu (#/menu-menu, chế độ dữ liệu thật).
 * Lưới 7 ngày × 4 bữa = 28 ô, mỗi ô = một menu mặc định của Menu món ăn (tên · 3 món đầu · giá · FC · nhãn lặp · "+n menu thêm theo khách").
 * NV kinh doanh: Gợi ý cả tuần · bấm ô chọn menu (xếp lâu chưa dùng; vượt trần / đã dùng bữa khác trong ngày khóa) · Gửi duyệt (khóa sửa) · Rút lại để sửa.
 * COO: Duyệt & công bố (một lần bấm) · Trả lại (lý do bắt buộc). Tab: Lịch tuần · Menu thêm theo khách · Đổi món (sau công bố, chỉ ngày đó) · Lịch sử.
 * ≤ 760 px: thẻ theo ngày. Excel tuần theo mã menu. API: Menu/GetWeek · GetCellSets · SetCell · SuggestWeek · ClearWeek · SubmitWeek · RecallWeek ·
 * ReturnWeek · ApprovePublish · CreateWeek · GetWeekTemplate · ImportWeek · ExportForCustomer; Đổi món: Menu/SuggestDish + MenuChangeRequest/GetCellPreview · CreateForCell;
 * TDM-8 Đổi cả menu của bữa (kiểu Theo menu): Menu/GetCellSets + MenuChangeRequest/GetCellPreview · CreateForCell (requestedSetId). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const MEALS = [['SANG', 'Sáng'], ['TRUA', 'Trưa'], ['TOI', 'Tối'], ['DEM', 'Đêm']];
  const DOW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  const REASON = [['SHORTAGE', 'Thiếu nguyên liệu'], ['PRICE', 'Giá tăng'], ['SUPPLIER', 'NCC giao lỗi'], ['QUALITY', 'Chất lượng nguyên liệu'], ['OTHER', 'Khác']];
  const vnd = n => U.num(Math.round(+n || 0));
  const pct = n => (n === null || n === undefined ? '–' : (Math.round(+n * 10) / 10).toLocaleString('vi-VN') + ' %');
  const mondayOf = d => { const x = new Date(d + 'T00:00'); return U.addDays(d, -((x.getDay() + 6) % 7)); };
  const dm = d => U.date(U.day(d)).slice(0, 5);
  const hm = d => d ? String(d).slice(11, 16) : '';
  const st = { week: '', data: null, key: '', tab: 'grid', chg: null, mg: null, flag: '', want: {} };
  // MENU-SET-4 (D-207 j): tab Giá vốn & biên – theo menu và theo khách (Menu/GetWeekMargin).
  const TABS = [['grid', 'Lịch tuần'], ['extra', 'Menu thêm theo khách'], ['margin', 'Giá vốn & biên'], ['chg', 'Đổi món'], ['hist', 'Lịch sử']];

  function load(force) {
    const key = st.week;
    if (!force && st.key === key && st.data) return Promise.resolve(st.data);
    st.key = key; st.chg = null; st.mg = null;
    return Store.query('Menu/GetWeek', { WeekStart: st.week }).then(x => { if (st.key !== key) return null; st.data = x.ok ? x.data : null; if (!x.ok) UI.toast(esc(x.message || 'Không tải được thực đơn tuần'), 'err'); return st.data; })
      .then(d => (d && d.needConvert && Store.perm('menu-menu').edit !== false ? APP.menuWeekConvert(d.menuId).then(n => { if (n && st.key === key) st.data = n; return st.data; }) : d));
  }
  // KHT-FIX-3 (D-232 k): tuần Nháp lập kiểu cũ → chuyển sang bảng nhiều lựa chọn, giữ đủ món và suất đã nhập.
  // Hai nơi cùng gọi (khung Kế hoạch tuần và màn Thực đơn tuần nhúng bên trong) → một lần chuyển, một thông báo.
  const conv = {};
  APP.menuWeekConvert = menuId => conv[menuId] || (conv[menuId] = Store.act('Menu/ChangeWeekMode', { form: { Id: menuId, Mode: 'LC' }, tables: ['Menu', 'MenuLine', 'OrderLine'] })
    .then(x => { if (!x.ok) return null; UI.toast('Đã chuyển tuần này sang bảng nhiều lựa chọn. Món và số suất giữ nguyên.', 'ok'); return x.data; }).finally(() => setTimeout(() => { delete conv[menuId]; }, 5000)));

  // ================================================================ MENU-SET-6 (D-209 a, c): #/menu-menu = danh sách các tuần; ?week= mở thẳng chi tiết
  // Tải mọi tuần một lần (Menu/GetWeeks – mọi trạng thái, kể cả Hết hiệu lực; số của dòng cùng hàm với chi tiết) rồi lọc / tìm tại chỗ bằng bảng chung (list2):
  // tab Tất cả · Đang lập · Đang áp dụng · Đã qua, tìm theo tên menu / món / ngày (cột Khớp tìm khi tìm), lọc Năm · Trạng thái, nhớ trang khi quay lại.
  const lw = { data: null, busy: false, q: '' };
  const WK_ST = { DRAFT: ['Nháp', 'orange'], SUBMITTED: ['Chờ duyệt', 'blue'], RETURNED: ['Bị trả lại', 'red'], APPROVED: ['Đã duyệt', 'blue'], PUBLISHED: ['Đã công bố', 'green'], EXPIRED: ['Hết hiệu lực', ''], PAST: ['Đã qua', ''] };
  const WK_ORDER = ['DRAFT', 'SUBMITTED', 'RETURNED', 'APPROVED', 'PUBLISHED', 'PAST', 'EXPIRED'];
  const MAKING = ['DRAFT', 'SUBMITTED', 'RETURNED'];
  const wkTag = r => UI.tag((WK_ST[r.weekState] || [r.weekStateName || ''])[0], (WK_ST[r.weekState] || [])[1]) + (r.isCurrent ? ' ' + UI.tag('Tuần này', 'blue') : r.isNext ? ' ' + UI.tag('Tuần sau', 'green') : '');
  const wkName = r => `Tuần ${r.weekNo} · ${dm(r.Id)} – ${U.date(U.addDays(r.Id, 6))}`;
  const cellNames = c => (c.listDish || []).concat([c.setName]).filter(Boolean); // món trước, tên menu sau (giống máy chủ)
  const matchOf = (r, q) => {
    const toks = U.foldToks(q || ''); if (!toks.length) return '';
    for (const c of r.listCell || []) { const nm = cellNames(c).find(n => toks.every(t => U.fold(n).includes(t))); if (nm) return `${c.label}: ${nm}`; }
    return '';
  };
  const MATCH_COL = { k: 'match', label: 'Khớp tìm', nosort: true, text: () => '', render: r => { const m = matchOf(r, lw.q); return m ? `<span class="small">${esc(m)}</span>` : '<span class="muted small">–</span>'; } };

  // PERF-1: nhịp 1 lấy FIRST tuần đầu theo đúng thứ tự mặc định của bảng (máy chủ cùng thứ tự: ngày tạo sớm nhất trước) để hiện ngay; nhịp 2 lấy đủ ở nền
  // rồi vẽ lại bảng tại chỗ (giữ tab / ô tìm / trang). Quay lại danh sách: hiện dữ liệu lần trước, làm mới ở nền.
  const FIRST = 20;
  const prepWeeks = data => { (data.listData || []).concat(data.listChip || []).forEach(r => { r.Id = U.day(r.weekStart); }); return data; };
  function loadWeeks(force) {
    if (lw.data && !force) return Promise.resolve(lw.data);
    lw.partial = false; lw.loadingAll = false; const seq = lw.seq = (lw.seq || 0) + 1;
    return Store.query('Menu/GetWeeks', { PageSize: FIRST }).then(x => {
      if (lw.seq !== seq) return null;
      if (!x.ok || !x.data) { UI.toast(esc(x.message || 'Không tải được danh sách tuần'), 'err'); return null; }
      lw.data = prepWeeks(x.data); lw.stale = false;
      lw.partial = (x.data.listData || []).length < (x.data.totalRecords || 0);
      if (lw.partial) refreshWeeks();
      return lw.data;
    });
  }
  // Tải đủ ở nền (sau nhịp 1, hoặc làm mới khi quay lại) → thay dữ liệu TẠI CHỖ (bảng đọc lw.data qua hàm) rồi vẽ lại.
  function refreshWeeks() {
    const seq = lw.seq = (lw.seq || 0) + 1; lw.loadingAll = true; if (lw.onMore) lw.onMore();
    return Store.query('Menu/GetWeeks', { PageSize: 500 }).then(x => {
      if (lw.seq !== seq || !lw.data) return;
      lw.loadingAll = false;
      if (!x.ok || !x.data) { if (lw.onMore) lw.onMore(); return; }
      const keep = lw.data; Object.keys(keep).forEach(k => delete keep[k]); Object.assign(keep, prepWeeks(x.data));
      lw.partial = false; lw.stale = false; if (lw.onFull) lw.onFull();
    });
  }
  const openWeek = (id, tab) => { if (APP.D360 && APP.D360.rememberList) APP.D360.rememberList(id); location.hash = APP.href('menu-menu?week=' + id + (tab ? '&tab=' + tab : '')); };

  function weekList(el, f) {
    const perm = Store.perm(f.id), canAdd = perm.add !== false;
    const d = lw.data;
    const chips = d ? (d.listChip || []).map(r => `<button type="button" class="chip ${r.weekState === 'SUBMITTED' ? 'orange' : ''}" data-wkopen="${r.Id}">${r.isNext ? 'Tuần sau' : 'Tuần'} ${dm(r.Id)}: ${esc((WK_ST[r.weekState] || [r.weekStateName])[0].toLowerCase())}${r.filledCells < r.totalCells ? ` · còn ${r.totalCells - r.filledCells} ô` : ''}</button>`).join('') : '';
    el.innerHTML = APP.header(f, canAdd ? `<button class="btn primary" id="mwlNew">${I('plus')} Lập thực đơn</button>` : '', { noNote: true, noSub: true })
      + (chips ? `<div class="mwl-chips">${chips}</div>` : '')
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="mwlMore"></div><div id="mwlBody">' + UI.listLoading('Đang tải danh sách tuần…') + '</div></div>';
    el.querySelectorAll('[data-wkopen]').forEach(b => b.onclick = () => openWeek(b.dataset.wkopen));
    const nb = el.querySelector('#mwlNew');
    // TDM-3 (D-224 a, b): hộp Lập thực đơn – chọn năm / tháng / tuần + cách lập (thay nút “Lập tuần dd/MM” tạo ngay).
    if (nb) nb.onclick = () => createWeek(el, f, null);
    if (!d) { if (!lw.busy) { lw.busy = true; loadWeeks().then(x => { lw.busy = false; if (x && el.isConnected && APP.current === 'menu-menu' && !st.inDetail) weekList(el, f); }); } return; }
    const body = el.querySelector('#mwlBody');
    const yearsOf = () => [...new Set((d.listData || []).flatMap(r => [r.Id.slice(0, 4), U.addDays(r.Id, 6).slice(0, 4)]))].sort().reverse();
    const years = yearsOf();
    const cols = [
      { k: 'wk', label: 'Tuần', text: r => wkName(r) + ' ' + (r.menuCode || ''), sortv: r => r.Id, render: r => `<span class="dl-nm">${esc(wkName(r))}</span><div class="muted small">${esc(r.menuCode || '')}</div>` },
      { k: 'st', label: 'Trạng thái', text: r => (WK_ST[r.weekState] || [r.weekStateName])[0], sortv: r => WK_ORDER.indexOf(r.weekState), render: wkTag },
      { k: 'cells', label: 'Ô đã chọn', num: true, text: () => '', sortv: r => r.filledCells, render: r => `<b class="${r.filledCells < r.totalCells ? 'warn' : ''}">${U.num(r.filledCells)}/${U.num(r.totalCells)}</b>${r.repeatCells ? `<div class="small muted">lặp ${U.num(r.repeatCells)} ô</div>` : ''}` },
      { k: 'warn', label: 'Cảnh báo', num: true, text: () => '', sortv: r => r.warnCount || 0, render: r => (!r.isPast && r.warnCount ? UI.tag(U.num(r.warnCount) + ' cảnh báo', 'orange') : '<span class="muted">–</span>') },
      { k: 'fc', label: 'FC TB', num: true, text: () => '', sortv: r => r.avgFcPct == null ? -1 : r.avgFcPct, render: r => (r.avgFcPct == null ? '<span class="muted">–</span>' : pct(r.avgFcPct)) },
      { k: 'extra', label: 'Menu thêm theo khách', num: true, text: () => '', sortv: r => r.extraLocationCount, render: r => (r.extraLocationCount ? `${U.num(r.extraLocationCount)} điểm giao` : '<span class="muted">–</span>') },
      { k: 'chg', label: 'Đổi món', num: true, text: () => '', sortv: r => r.changeCount, render: r => (r.changeCount ? U.num(r.changeCount) : '<span class="muted">–</span>') },
      { k: 'qty', label: 'Suất đã đặt', num: true, text: () => '', sortv: r => r.orderedMeals, render: r => (r.orderedMeals ? U.num(r.orderedMeals) : '<span class="muted">–</span>') },
      { k: 'appr', label: 'Duyệt', text: r => r.approvedBy || '', sortv: r => r.approvedAt || '', render: r => (r.approvedBy ? `${esc(r.approvedBy)}<div class="small muted">${r.approvedAt ? U.date(U.day(r.approvedAt)) : ''}</div>` : '<span class="muted">–</span>') },
      // Anh 21/12: mặc định ngày tạo sớm nhất lên trước, cùng ngày tạo → ngày cập nhật (sửa thực đơn / ô) sớm nhất.
      { k: 'cu', label: 'Tạo / cập nhật', text: () => '', sortv: r => String(r.createdDate || '') + '|' + String(r.updatedDate || '') + '|' + r.Id, render: r => `<span class="small">${U.dt(r.createdDate)}</span>${r.updatedDate && r.updatedDate !== r.createdDate ? `<div class="small muted">sửa ${U.dt(r.updatedDate)}</div>` : ''}` },
    ];
    if (lw.q.trim()) cols.push(MATCH_COL);
    // PERF-1: đang tải dở (nhịp 1) và chưa tìm → số trên tab lấy số đếm của máy chủ (không đếm theo phần đã tải).
    const srv = c => () => (lw.partial && lw.data === d && !lw.q.trim() && d[c] != null ? d[c] : null);
    const tabs = [{ k: 'all', label: 'Tất cả', pred: () => true, total: srv('countAll') },
      { k: 'making', label: 'Đang lập', pred: r => !r.isPast && MAKING.includes(r.weekState), warn: true, total: srv('countMaking') },
      { k: 'active', label: 'Đang áp dụng', pred: r => !r.isPast && ['PUBLISHED', 'APPROVED'].includes(r.weekState), total: srv('countActive') },
      { k: 'past', label: 'Đã qua', pred: r => r.isPast, total: srv('countPast') }];
    const canRecon = Store.perm('crm-reconciliation').access !== false;
    const tbl = UI.table(body, {
      rows: () => d.listData || [], navKey: 'menu-menu', sort: 'cu', dir: 1,
      list2: { item: 'tuần', unit: 'tuần', placeholder: 'Tìm tuần có menu / món (vd Cá kho tộ) hoặc ngày', tabsEl: el.querySelector('[data-dltabs]'), tabs,
        filters: [{ k: 'yr', label: 'Năm', get: r => [r.Id.slice(0, 4), U.addDays(r.Id, 6).slice(0, 4)], order: years },
          { k: 'wst', label: 'Trạng thái', get: r => r.weekState, order: WK_ORDER, fmt: v => (WK_ST[v] || [v])[0] }],
        searchText: r => [dm(r.Id), U.date(r.Id), 'tuần ' + r.weekNo].concat((r.listCell || []).flatMap(cellNames)).join(' ') },
      cols,
      actions: r => `<button type="button" class="btn sm icon" data-wka="open|${r.Id}" title="Mở tuần" aria-label="Mở tuần ${esc(dm(r.Id))}">${I('eye')}</button>`
        + `<button type="button" class="btn sm icon" data-wka="xls|${r.Id}" title="Xuất Excel tuần (mã menu)" aria-label="Xuất Excel tuần ${esc(dm(r.Id))}">${I('down')}</button>`
        + (['APPROVED', 'PUBLISHED', 'PAST', 'EXPIRED'].includes(r.weekState) ? `<button type="button" class="btn sm icon" data-wka="print|${r.Id}" title="In thực đơn gửi khách" aria-label="In thực đơn gửi khách tuần ${esc(dm(r.Id))}">${I('print')}</button>` : '')
        + (canRecon && (r.isPast || r.isCurrent) ? `<button type="button" class="btn sm icon" data-wka="recon|${r.Id}" title="Đối chiếu với suất đã phục vụ" aria-label="Đối chiếu suất đã phục vụ tuần ${esc(dm(r.Id))}">${I('check')}</button>` : ''),
      onRow: id => openWeek(id),
      after: tb => tb.querySelectorAll('[data-wka]').forEach(b => b.onclick = e => {
        e.stopPropagation();
        const [a, id] = b.dataset.wka.split('|'), r = (d.listData || []).find(x => x.Id === id); if (!r) return;
        if (a === 'open') return openWeek(id);
        if (a === 'xls') return Store.download('Menu/GetWeekTemplate', { WeekStart: id });
        if (a === 'print') return Store.download('Menu/ExportForCustomer', { id: r.menuId });
        if (a === 'recon') return APP.go('crm-reconciliation?end=' + U.addDays(id, 6));
      }),
    });
    // PERF-1: dòng "đang tải thêm / đang cập nhật" + vẽ lại khi nhịp 2 về (chỉ khi vẫn đang ở danh sách này).
    const moreEl = el.querySelector('#mwlMore');
    const showMore = () => { if (!moreEl || !moreEl.isConnected) return; const left = (d.totalRecords || 0) - (d.listData || []).length; moreEl.innerHTML = lw.partial && left > 0 ? UI.listMore('Đang tải thêm ' + left + ' tuần…') : lw.loadingAll ? UI.listMore('Đang cập nhật số mới nhất…') : ''; };
    lw.onMore = showMore;
    lw.onFull = () => { if (!el.isConnected || APP.current !== 'menu-menu' || st.inDetail || lw.data !== d) return; years.splice(0, years.length, ...yearsOf()); tbl.render(); showMore(); };
    showMore();
    if (lw.stale && !lw.loadingAll) refreshWeeks();
    // Cột Khớp tìm chỉ hiện khi đang tìm: bắt ô tìm ở pha capture (trước khi bảng vẽ lại) để cột đi cùng lần vẽ.
    if (!body._mwlQ) {
      body._mwlQ = true;
      body.addEventListener('input', e => {
        if (!e.target.matches('[data-q]')) return;
        const had = !!lw.q.trim(); lw.q = e.target.value; const has = !!lw.q.trim();
        if (had !== has) { const cfgCols = cols; if (has) cfgCols.push(MATCH_COL); else cfgCols.splice(cfgCols.indexOf(MATCH_COL), 1); }
      }, true);
      body.addEventListener('click', e => { if (e.target.closest('[data-qx], [data-clrall]')) { lw.q = ''; const i = cols.indexOf(MATCH_COL); if (i >= 0) cols.splice(i, 1); } }, true);
    }
  }

  APP.menuWeekSet = (el, f, keep) => {
    if (!keep) {
      const hp = Object.fromEntries(new URLSearchParams(location.hash.split('?')[1] || ''));
      if (/^\d{4}-\d{2}-\d{2}$/.test(hp.week || '')) { const w = mondayOf(hp.week); if (w !== st.week) { st.week = w; st.data = null; } st.inDetail = true; }
      // MENU-SET-6 (D-209 c): không có ?week → danh sách các tuần (tải mới mỗi lần vào – số đã đổi ở chi tiết).
      else { st.inDetail = false; lw.stale = !!lw.data; return weekList(el, f); } // PERF-1: giữ danh sách lần trước, làm mới ở nền
      if (TABS.some(t => t[0] === hp.tab)) st.tab = hp.tab;
    }
    if (!st.week) st.week = U.addDays(mondayOf(Store.ctx.date), 7);
    draw(el, f);
    load().then(() => el.isConnected && draw(el, f));
  };
  const go = (el, f, w) => { st.week = w; st.data = null; st.flag = ''; st.want = {}; APP.menuWeekSet(el, f, true); };
  const reload = (el, f, msg) => { if (msg) UI.toast(esc(msg), 'ok'); load(true).then(() => el.isConnected && draw(el, f)); };

  // ---------------------------------------------------------------- đầu trang: nút theo bước + vai
  function buttons(f) {
    const d = st.data, perm = Store.perm(f.id), canEdit = perm.edit !== false, canAdd = perm.add !== false, canApprove = Store.canApprove(f.id);
    const b = [];
    if (!d) return '';
    if (f.embed && f.embed.tab) return ''; // KHT-FIX-1: nhúng ở bước 3 / 4 – nút của bước đó do Kế hoạch tuần đặt
    const s = d.weekState, lc = d.buildMode === 'LC', dish = d.buildMode === 'MON' || lc;
    // Thứ tự = ưu tiên (D-172: tối đa 3 nút, còn lại vào ⋯).
    if (s === 'NONE') { if (canAdd && !d.isPast) b.push(`<button class="btn primary" data-mw="create">${I('plus')} Lập thực đơn</button>`); }
    else if ((s === 'DRAFT' || s === 'RETURNED') && canEdit && d.editable) {
      b.push(`<button class="btn primary" data-mw="submit">${I('approve')} ${s === 'RETURNED' ? 'Gửi duyệt lại' : 'Gửi duyệt'}</button>`);
      b.push(`<button class="btn" data-mw="suggest">${I('reset')} ${lc ? 'Gợi ý cả tuần' : 'Hệ thống gợi ý ' + (dish ? 'món' : 'menu')}</button>`);
      if (lc) b.push(`<button class="btn" data-mw="copyprev">${I('clipboard')} Chép tuần trước</button>`);
      if (!lc && !d.lcNewWeeks) b.push(`<button class="btn" data-mw="mode">Đổi kiểu lập</button>`); // D-229 d: một bảng lập – không còn hai kiểu để đổi
    } else if (s === 'SUBMITTED') {
      if (canApprove) {
        const why = d.missingRecipe ? `${d.missingRecipe} món chưa có công thức khóa` : d.actorCanApprove === false ? d.approveBlockReason || '' : '';
        b.push(`<button class="btn orange" data-mw="approve" ${why ? `disabled title="${esc(why)}"` : ''}>${I('check')} Duyệt &amp; công bố</button>`);
        b.push(`<button class="btn danger" data-mw="return">Trả lại…</button>`);
      }
      if (canEdit) b.push(`<button class="btn" data-mw="recall">Rút lại để sửa</button>`);
    } else if (s === 'PUBLISHED' && Store.perm('crm-order-week').access !== false) b.push(`<button class="btn primary" data-mw="order">${I('clipboard')} Mở Đăng ký suất tuần</button>`);
    if (d.menuId) b.push(`<button class="btn" data-mw="xls">${I('down')} Xuất thực đơn tuần (Excel)</button>`);
    if (d.menuId && d.editable && canEdit && (!dish || lc)) b.push(`<button class="btn" data-mw="import">${I('file')} ${lc ? 'Nhập từ Excel' : 'Nhập từ Excel (theo mã menu)'}</button>`);
    if (d.menuId && d.editable && canEdit) b.push(`<button class="btn" data-mw="clear">Xóa trắng tuần</button>`);
    if (d.menuId && (s === 'APPROVED' || s === 'PUBLISHED')) b.push(`<button class="btn" data-mw="print">${I('print')} In thực đơn gửi khách</button>`);
    if (Store.perm('menu-set').access !== false) b.push(`<button class="btn" data-mw="sets">Mở Menu món ăn</button>`);
    return b.join('');
  }

  function band(d) {
    const steps = ['Nháp', 'Chờ COO duyệt', 'Đã công bố'], idx = { DRAFT: 0, RETURNED: 0, SUBMITTED: 1, APPROVED: 1, PUBLISHED: 2, EXPIRED: 2 }[d.weekState];
    // TDM-3: kiểu lập + số cảnh báo (chi tiết ở thanh cảnh báo trên lưới).
    const nw = (d.listWarn || []).filter(w => w.kind !== 'NO_SERVE').length;
    const tags = [nw ? UI.tag(`${U.num(nw)} cảnh báo`, 'orange') : UI.tag('Không có cảnh báo', 'green')];
    if (d.missingRecipe) tags.push(UI.tag(`${U.num(d.missingRecipe)} món chưa có công thức khóa`, 'red'));
    const who = [d.createdByName ? 'Người lập: ' + esc(d.createdByName) : '', 'COO duyệt'].filter(Boolean).join(' · ');
    return `<div class="mws-band">${idx === undefined ? '' : `<span class="mws-steps">${steps.map((t, i) => `<span class="mws-st ${i === idx ? 'on' : i < idx ? 'done' : ''}">${t}</span>`).join('<span class="mws-sep">›</span>')}</span>`}
      <span>Hạn duyệt <b>T5 ${dm(d.publishDeadline)}</b></span><span class="mws-tags">${tags.join(' ')}</span>
      ${fcWeek(d)}
      <span class="small muted mws-who">${who}</span></div>`;
  }

  function notices(d, f) {
    const s = d.weekState, approver = Store.canApprove(f.id), canEdit = Store.perm(f.id).edit !== false, out = [];
    // TDM-4 (D-224 g): bữa có suất mà Không phục vụ / chưa có món → báo đỏ đầu trang.
    if ((d.listAttention || []).length) out.push(`<div class="notice bad">${I('alert')}<div><b>Cần xem ngay:</b> ${d.listAttention.map(esc).join(' · ')}. Bếp sẽ không có món để nấu.</div></div>`);
    if (d.editable && d.lockedDays > 0 && d.lockedDays < 7) out.push(`<div class="notice info">${I('lock')}<div>Tuần đang chạy: hôm nay và các ngày đã qua đã khóa – món của các ngày này đổi qua <b>Yêu cầu đổi món</b>.</div></div>`);
    if (d.actorCanApprove === false && s === 'SUBMITTED' && d.approveBlockReason && Store.canApprove(f.id)) out.push(`<div class="notice warn">${I('lock')}<div>${esc(d.approveBlockReason)}</div></div>`);
    if (s === 'SUBMITTED') out.push(`<div class="notice info">${I('help')}<div>${approver ? `Gửi lúc ${hm(d.submittedAt)} ${dm(d.submittedAt)}${d.submittedBy ? ' – ' + esc(d.submittedBy) : ''}${d.submitNote ? ` · ghi chú: “${esc(d.submitNote)}”` : ''}. Xem lưới rồi <strong>Duyệt &amp; công bố</strong> hoặc <strong>Trả lại</strong> kèm lý do.` : `Đã gửi COO lúc ${hm(d.submittedAt)} ${dm(d.submittedAt)} – <strong>khóa sửa</strong>.${canEdit ? ' Muốn sửa: <strong>Rút lại để sửa</strong>.' : ''}`}${d.fcOverSummary ? `<div class="small mt">FC vượt: ${esc(d.fcOverSummary)} – chỉ cảnh báo.</div>` : ''}</div></div>`);
    if (s === 'RETURNED') out.push(`<div class="notice warn">${I('alert')}<div><b>COO trả lại ${hm(d.returnedAt)} ${d.returnedAt ? dm(d.returnedAt) : ''}${d.returnedBy ? ' – ' + esc(d.returnedBy) : ''}:</b> “${esc(d.returnReason || '')}”.${canEdit ? ' Sửa rồi gửi duyệt lại.' : ''}</div></div>`);
    // MENU-SET-6 (D-209 b): tuần đã qua – chỉ xem; tuần đang áp dụng – đổi món qua tab Đổi món.
    if (d.isPast) out.push(`<div class="notice info">${I('lock')}<div><b>Tuần đã qua – chỉ xem để tra soát.</b> Ô có nhãn “đã đổi món” là món thực tế đã thay so với bản công bố; xem chi tiết ở tab Đổi món.</div></div>`);
    else if ((s === 'PUBLISHED' || s === 'APPROVED') && st.week <= Store.ctx.date) out.push(`<div class="notice info">${I('help')}<div><b>Đang áp dụng</b> – đổi món qua tab <b style="display:inline">Đổi món</b> (có duyệt).</div></div>`);
    if (s === 'PUBLISHED' && !d.isPast) out.push(`<div class="notice info">${I('help')}<div>Đã công bố${d.publishedAt ? ` ${hm(d.publishedAt)} ${dm(d.publishedAt)}` : ''}. Khách đăng ký suất theo menu mặc định; NV kinh doanh thêm menu theo khách ở Đăng ký suất tuần. Đổi món trong ngày: bấm ô → <strong>Đổi món</strong> (chỉ ngày đó).</div></div>`);
    if (d.editable && d.repeatCells && d.buildMode !== 'MON') out.push(`<div class="notice warn">${I('alert')}<div>Có ${U.num(d.repeatCells)} ô lặp menu trong tuần (tô vàng) – Menu món ăn chưa đủ menu cho 1 tuần không lặp. Tạo thêm menu ở <a href="${APP.href('menu-set')}">Menu món ăn</a> hoặc chọn tay.</div></div>`);
    // MENU-SET-3 (D-207 f): bữa có > MaxSetsPerMeal menu (mặc định + menu thêm của các khách) – bếp nấu nhiều loại, chỉ cảnh báo.
    if ((d.listOverSets || []).length) out.push(`<div class="notice warn">${I('alert')}<div>Bữa có nhiều hơn ${U.num(d.maxSetsPerMeal || 3)} menu (gồm menu thêm theo khách): ${esc(d.listOverSets.join(' · '))} – bếp nấu nhiều loại, xem tab <strong>Menu thêm theo khách</strong>.</div></div>`);
    if (d.lockNote) out.push(`<div class="notice warn">${I('lock')}<div>${esc(d.lockNote)}</div></div>`);
    return out.join('');
  }

  // MENU-SET-6 (D-209 b): ‹ Danh sách + ‹ n / N › theo thứ tự danh sách tuần đang lọc (UI._nav['menu-menu'] do bảng ghi) – mở thẳng từ đường dẫn thì chỉ có ‹ Danh sách.
  function navHtml() {
    const nv = APP.D360 && APP.D360.navOf ? APP.D360.navOf('menu-menu', st.week) : null;
    return `<span class="mws-nav"><button type="button" class="btn sm" data-mwback aria-label="Về danh sách tuần">‹ Danh sách</button>${nv ? `<span class="mws-nn"><button type="button" class="btn sm icon" data-mwnav="${nv.prev || ''}" ${nv.prev ? '' : 'disabled'} title="Tuần trước trong danh sách" aria-label="Tuần trước trong danh sách">‹</button><span class="small">${nv.i + 1} / ${nv.n}</span><button type="button" class="btn sm icon" data-mwnav="${nv.next || ''}" ${nv.next ? '' : 'disabled'} title="Tuần sau trong danh sách" aria-label="Tuần sau trong danh sách">›</button></span>` : ''}</span>`;
  }
  function bindNav(el) {
    el.querySelectorAll('[data-mwback]').forEach(b => b.onclick = () => (APP.D360 && APP.D360.goBack ? APP.D360.goBack('menu-menu') : APP.go('menu-menu')));
    el.querySelectorAll('[data-mwnav]').forEach(b => b.onclick = () => { if (b.dataset.mwnav) location.hash = APP.href('menu-menu?week=' + b.dataset.mwnav); });
  }

  // ---------------------------------------------------------------- KHT-FIX-1 (D-228 p, s, t): nhúng trong Kế hoạch tuần (f.embed = { step, tab })
  // Không vẽ ‹ Danh sách / ‹ › tuần / trạng thái / dải Nháp › Chờ COO › Đã công bố / hạn duyệt (Kế hoạch tuần có một bộ ở hàng đầu).
  // Kiểu lập · FC trung bình · người lập = một dòng chữ cùng hàng tab. Thông báo chỉ giữ loại phải đọc ngay (bữa không có món, lý do trả lại, lý do không duyệt được, khóa).
  const embedTabs = f => (f.embed.tab ? [] : TABS.filter(t => t[0] !== 'extra' && t[0] !== 'margin'));
  // D-232 (l): FC cả tuần theo số suất ở bước 2; chưa có suất thì trung bình các lựa chọn.
  function fcWeek(d) {
    const bad = d.avgFcPct != null && d.avgFcPct > d.fcTargetPct;
    return `<span title="${d.fcByPortions ? 'Tiền nguyên liệu chia doanh thu, theo số suất đang có ở bước Đăng ký suất' : 'Chưa có số suất: trung bình FC của các lựa chọn, tính trên giá suất'}">${d.fcByPortions ? 'FC cả tuần' : 'FC trung bình'} <b class="${bad ? 'bad' : ''}">${pct(d.avgFcPct)}</b> / ${U.num(d.fcTargetPct)} %${d.fcMissingCost ? ` <span class="warn">thiếu giá ${U.num(d.fcMissingCost)} món</span>` : ''}</span>`;
  }
  function embedMeta(d) {
    return `${fcWeek(d)}${d.createdByName ? `<span>Người lập <b>${esc(d.createdByName)}</b></span>` : ''}${d.menuCode ? `<span class="muted">${esc(d.menuCode)}</span>` : ''}`;
  }
  function embedNotices(d, f) {
    const s = d.weekState, canEdit = Store.perm(f.id).edit !== false, out = [];
    if ((d.listAttention || []).length) out.push(`<div class="notice bad">${I('alert')}<div><b>Cần xem ngay:</b> ${d.listAttention.map(esc).join(' · ')}. Bếp sẽ không có món để nấu.</div></div>`);
    // KHT-FIX-1.4 (A17): tuần đang chạy – giữ dải khóa ngày đã qua như màn cũ (không có trong hàng đầu Kế hoạch tuần).
    if (d.editable && d.lockedDays > 0 && d.lockedDays < 7) out.push(`<div class="notice info">${I('lock')}<div>Tuần đang chạy: hôm nay và các ngày đã qua đã khóa – món của các ngày này đổi qua <b>Yêu cầu đổi món</b>.</div></div>`);
    if (d.actorCanApprove === false && s === 'SUBMITTED' && d.approveBlockReason && Store.canApprove(f.id)) out.push(`<div class="notice warn">${I('lock')}<div>${esc(d.approveBlockReason)}</div></div>`);
    if (s === 'SUBMITTED' && d.submitNote) out.push(`<div class="notice info">${I('help')}<div>Gửi duyệt ${hm(d.submittedAt)} ${dm(d.submittedAt)}${d.submittedBy ? ' – ' + esc(d.submittedBy) : ''} · ghi chú: “${esc(d.submitNote)}”</div></div>`);
    if (s === 'RETURNED') out.push(`<div class="notice warn">${I('alert')}<div><b>Trả lại ${hm(d.returnedAt)} ${d.returnedAt ? dm(d.returnedAt) : ''}${d.returnedBy ? ' – ' + esc(d.returnedBy) : ''}:</b> “${esc(d.returnReason || '')}”.${canEdit ? ' Sửa rồi gửi duyệt lại.' : ''}</div></div>`);
    if (d.lockNote) out.push(`<div class="notice warn">${I('lock')}<div>${esc(d.lockNote)}</div></div>`);
    return out.join('');
  }

  function draw(el, f) {
    const d = st.data, E = f.embed, tabs = E ? embedTabs(f) : TABS;
    const tabsHtml = d && d.menuId ? tabs.map(([k, l]) => { const c = k === 'extra' ? d.extraCount : 0; return `<button type="button" class="tab ${st.tab === k ? 'active' : ''}" data-tab="${k}" role="tab" aria-selected="${st.tab === k}">${l}${c ? `<span class="dl-c">${U.num(c)}</span>` : ''}</button>`; }).join('') : '';
    el.innerHTML = APP.header(f, buttons(f), { noNote: true, noSub: true }) + (E ? `
      <div class="card panel mws-card mws-emb"><div id="mwsNote">${d && d.menuId ? embedNotices(d, f) : ''}</div>
      ${E.tab ? '' : `<div class="mws-trow"><div class="tabs dl-tabs" role="tablist">${tabsHtml}</div>${d && d.menuId ? `<div class="mws-meta small">${embedMeta(d)}</div>` : ''}</div>`}` : `
      <div class="card panel mws-card"><div class="mws-top">${navHtml()}<span class="mws-wk"><button class="btn sm icon" data-wk="-7" title="Tuần trước" aria-label="Tuần trước">‹</button><b>Tuần ${dm(st.week)} – ${dm(U.addDays(st.week, 6))}</b><button class="btn sm icon" data-wk="7" title="Tuần sau" aria-label="Tuần sau">›</button>${st.week === U.addDays(mondayOf(Store.ctx.date), 7) ? '<span class="small muted">tuần sau</span>' : `<button class="btn sm" data-wk="now">Về tuần sau</button>`}</span>
      ${d && d.menuId ? `<span class="badge ${{ DRAFT: 'orange', RETURNED: 'red', SUBMITTED: 'blue', APPROVED: 'blue', PUBLISHED: 'green' }[d.weekState] || 'gray'}">${esc(d.weekStateName || '')}</span> <span class="small muted">${esc(d.menuCode || '')}</span>` : ''}</div>
      ${d && d.menuId ? band(d) : ''}<div id="mwsNote">${d && d.menuId ? notices(d, f) : ''}</div>
      <div class="tabs dl-tabs" role="tablist">${tabsHtml}</div>`) + `
      <div id="mwsBody">${d ? '' : '<div class="muted small mws-pad">Đang tải…</div>'}</div><input type="file" id="mwsFile" accept=".xlsx" hidden></div>`;
    bindNav(el);
    el.querySelectorAll('[data-wk]').forEach(b => b.onclick = () => go(el, f, b.dataset.wk === 'now' ? U.addDays(mondayOf(Store.ctx.date), 7) : U.addDays(st.week, +b.dataset.wk)));
    el.querySelectorAll('[data-tab]').forEach(b => b.onclick = () => { st.tab = b.dataset.tab; try { history.replaceState(history.state, '', APP.href('menu-menu?week=' + st.week + (st.tab !== 'grid' ? '&tab=' + st.tab : ''))); } catch (_) { } draw(el, f); });
    el.querySelectorAll('[data-mw]').forEach(b => b.onclick = () => action(el, f, b.dataset.mw));
    const file = el.querySelector('#mwsFile'); file.onchange = () => { const fl = file.files[0]; file.value = ''; if (fl) importXls(el, f, fl); };
    if (!d) return;
    const box = el.querySelector('#mwsBody');
    if (!d.menuId) { box.innerHTML = `<div class="empty">Tuần này chưa có thực đơn. ${Store.perm(f.id).add !== false ? 'Bấm <b>Lập thực đơn</b> – chọn gợi ý từ Menu món ăn, khung trống, chép tuần khác hoặc chọn từng món.' : ''}</div>`; return; }
    if (st.tab === 'extra') return extraTab(box, d);
    if (st.tab === 'margin') return marginTab(box, d);
    if (st.tab === 'chg') return chgTab(box, d);
    if (st.tab === 'hist') return histTab(box, d);
    gridTab(el, f, box, d);
  }

  // ---------------------------------------------------------------- Lịch tuần
  const cellOf = (d, meal, day) => d.listSetCell.find(c => c.mealType === meal && c.day === day);
  function cellHtml(c, clickable, edit, hit = true) {
    if (!c.listDish.length) return `<button type="button" class="mws-cell empty ${hit ? '' : 'dim'}" data-cell="${c.mealType}|${c.day}" ${clickable ? '' : 'disabled'}>${edit ? '+ Chọn menu' : 'Chưa có'}</button>`;
    const tags = [];
    tags.push(UI.tag(`${c.cost != null ? vnd(c.cost) : 'thiếu giá'} · ${pct(c.fcPct)}`, c.over ? 'red' : 'green'));
    if (c.repeat) tags.push(UI.tag('lặp trong tuần', 'orange'));
    if (c.dupMain) tags.push(UI.tag('món chính trùng', 'orange'));
    if (c.usedRecently) tags.push(UI.tag('dùng tuần trước', 'orange'));
    if (c.missingRecipe) tags.push(UI.tag('thiếu công thức khóa', 'red'));
    if (c.listDish.some(x => x.changedDishName)) tags.push(UI.tag('đã đổi món', 'blue'));
    if (c.listDish.some(x => x.changePending)) tags.push(UI.tag('chờ duyệt đổi', 'orange'));
    if (c.swapPending) tags.push(UI.tag('chờ duyệt đổi menu', 'orange'));
    else if (c.swapNote) tags.push(UI.tag('đã đổi menu', 'blue'));
    const name = c.legacy ? 'Món lẻ (chưa theo menu)' : c.setName || c.setCode || '';
    const dishes = c.listDish.slice(0, 3).map(x => x.changedDishName || x.dishName).join(' · ') + (c.listDish.length > 3 ? ' …' : '');
    return `<button type="button" class="mws-cell ${c.repeat || c.dupMain ? 'warn' : ''} ${c.over ? 'bad' : ''} ${hit ? '' : 'dim'}" data-cell="${c.mealType}|${c.day}" ${clickable ? '' : 'disabled'} title="${esc(name + ' – ' + c.listDish.map(x => x.dishName).join(', '))}">
      <span class="nm">${esc(name)}</span><span class="ds">${esc(dishes)}</span><span class="tg">${tags.join(' ')}</span>${c.extraCount ? `<span class="ex">+${c.extraCount} menu thêm theo khách</span>` : ''}</button>`;
  }
  function gridTab(el, f, box, d) {
    if (d.buildMode === 'MON') return dishGrid(el, f, box, d);
    if (d.buildMode === 'LC') return lcGrid(el, f, box, d);
    const perm = Store.perm(f.id), edit = d.editable && perm.edit !== false, ws = warnSet(d);
    // TDM-3: lọc theo loại cảnh báo – ô không thuộc loại đang lọc mờ đi.
    const hit = c => { const k = st.flag; if (!k) return true; if (k === 'NO_DISH') return !c.listDish.length; if (k === 'DUPLICATE') return c.repeat || c.dupMain; if (k === 'REPEAT') return c.repeat; if (k === 'NO_RECIPE') return c.missingRecipe; if (k === 'FC_OVER') return ws.has(`FC_OVER|${c.day}|${c.mealType}`) || c.over; return false; };
    const cellTd = (m, day) => { const c = cellOf(d, m, day); if (isNs(d, day, m)) return `<td class="off"><div class="mws-cell off"><b class="small">Không phục vụ</b>${nsLink(d, edit, day, m)}</div></td>`; return `<td>${c ? cellHtml(c, clickable(c) && !(edit && locked(d, day) && !c.listDish.length), edit && !locked(d, day), hit(c)) : ''}${c ? nsLink(d, edit, day, m) : ''}</td>`; };
    // MENU-SET-6 (D-209 b): tuần đã qua chỉ xem – bấm ô xem món / công thức, không đổi món.
    const view = !d.isPast && (d.weekState === 'PUBLISHED' || d.weekState === 'APPROVED');
    const clickable = c => edit || c.listDish.length > 0 || (view && perm.add !== false && !locked(d, c.day));
    const capOf = m => (d.listCap || []).find(x => x.mealType === m) || {};
    let h = warnBar(d, f) + `<div class="mws-desk table-wrap"><table class="mws-grid"><colgroup><col class="ml">${DOW.map(() => '<col>').join('')}</colgroup><thead><tr><th></th>${DOW.map((x, i) => `<th>${x} ${dm(d.listDate[i])}</th>`).join('')}</tr></thead><tbody>`;
    MEALS.forEach(([m, l]) => {
      const cap = capOf(m);
      h += `<tr><th class="ml">${l}<div class="small muted">${cap.cap != null ? 'trần ' + vnd(cap.cap) : 'chưa đặt giá chuẩn'}</div></th>${DOW.map((_, i) => cellTd(m, i + 1)).join('')}</tr>`;
    });
    h += '</tbody></table></div><div class="mws-cards">' + DOW.map((x, i) => `<div class="mws-day"><h4>${x} ${dm(d.listDate[i])}</h4>${MEALS.map(([m, l]) => { const c = cellOf(d, m, i + 1); return `<div class="mws-ml">${l}</div>${isNs(d, i + 1, m) ? '<div class="mws-cell off"><b class="small">Không phục vụ</b></div>' : c ? cellHtml(c, clickable(c), edit && !locked(d, i + 1), hit(c)) : ''}${nsLink(d, edit, i + 1, m)}`; }).join('')}</div>`).join('') + '</div>';
    h += `<div class="small muted mws-pad">${edit ? 'Bấm ô để chọn menu khác (xếp theo lâu chưa dùng). Gợi ý cả tuần: đúng bữa · không trùng trong ngày · không trùng trong tuần · tránh menu tuần trước · ưu tiên menu lâu chưa dùng · trong trần.' : view ? 'Bấm ô để xem món' + (perm.add !== false ? ' và <b>đổi món ngày này</b> (mọi khách, có duyệt).' : '.') : 'Bấm ô để xem món của menu.'}</div>`;
    box.innerHTML = h;
    bindWarnBar(el, f, box);
    box.querySelectorAll('[data-ns]').forEach(b => b.onclick = () => { const [day, m] = b.dataset.ns.split('|'); toggleNoServe(el, f, +day, m); });
    box.querySelectorAll('[data-cell]:not([disabled])').forEach(b => b.onclick = () => { const [m, day] = b.dataset.cell.split('|'); const c = cellOf(d, m, +day); if (edit && !locked(d, +day)) pickSet(el, f, c); else viewCell(el, f, c, view && perm.add !== false); });
  }

  // Chọn menu cho ô: menu gắn bữa, xếp lâu chưa dùng; vượt trần / đã dùng bữa khác trong ngày khóa; đã dùng ngày khác / tuần trước gắn nhãn.
  function pickSet(el, f, c) {
    const d = st.data, mealName = (MEALS.find(x => x[0] === c.mealType) || [])[1] || c.mealType;
    UI.modal({ title: `Chọn menu – ${mealName} ${DOW[c.day - 1]} ${dm(c.date)}${c.optionName ? ' · ' + esc(c.optionName) : ''}`, sub: c.optionName ? `Món của menu thay các món đã chọn của ${esc(c.optionName)} ngày này – lựa chọn khác không đổi` : 'Menu gắn bữa này, đang dùng · xếp theo lâu chưa dùng', size: 'md',
      body: '<input class="input mb" id="mwsQ" placeholder="Tìm tên, mã, món…" autocomplete="off"><div id="mwsList" class="mws-picks"><div class="muted small">Đang tải…</div></div>',
      foot: `${c.listDish.length ? '<button class="btn danger" id="mwsNone">Bỏ menu của ô</button>' : ''}<span class="grow"></span><button class="btn" data-close>Đóng</button>`,
      onMount: (m, close) => {
        let items = [];
        const paint = () => {
          const toks = U.foldToks(m.querySelector('#mwsQ').value);
          const list = items.filter(s => !toks.length || toks.every(t => U.fold([s.name, s.code, ...(s.listDish || [])].join(' ')).includes(t)));
          m.querySelector('#mwsList').innerHTML = list.length ? list.map(s => { const dis = s.over || s.usedSameDay; return `<button type="button" class="mws-pick ${dis ? 'dis' : ''} ${s.current ? 'cur' : ''}" data-p="${dis ? '' : s.setId}" ${dis ? 'disabled' : ''}>
            <span class="l"><b>${esc(s.name || '')}</b> <span class="small muted">${esc(s.code || '')}</span><span class="small muted ds">${esc((s.listDish || []).join(' · '))}</span>
            <span>${s.current ? UI.tag('đang chọn', 'blue') : ''}${s.over ? UI.tag('vượt trần', 'red') : ''}${s.usedSameDay ? UI.tag('đã dùng bữa khác trong ngày', 'red') : ''}${s.usedElsewhere && !s.usedSameDay ? UI.tag('đã dùng ' + s.usedElsewhere, 'orange') : ''}${s.usedRecently ? UI.tag('dùng tuần trước', 'orange') : ''}</span></span>
            <span class="r small"><b>${s.cost != null ? vnd(s.cost) : '–'}</b><br>${pct(s.fcPct)}<br><span class="muted">${s.daysSinceUsed != null ? U.num(s.daysSinceUsed) + ' ngày' : 'chưa dùng'}</span></span></button>`; }).join('')
            : `<div class="empty small">Không có menu gắn bữa ${esc(mealName)} đang dùng. Tạo thêm ở <a href="${APP.href('menu-set')}">Menu món ăn</a>.</div>`;
          m.querySelectorAll('[data-p]').forEach(b => b.onclick = () => { if (!b.dataset.p) return; save(b.dataset.p); });
        };
        const save = setId => Store.act('Menu/SetCell', { json: { menuId: d.menuId, mealType: c.mealType, optionNo: c.optionNo || 1, day: c.day, setId: setId || null }, tables: ['MenuLine'] })
          .then(x => { if (!x.ok) return; close(); st.data = x.data; keepScroll(el, f); });
        let t; m.querySelector('#mwsQ').oninput = () => { clearTimeout(t); t = setTimeout(paint, 150); };
        const none = m.querySelector('#mwsNone'); if (none) none.onclick = () => save(null);
        Store.query('Menu/GetCellSets', { MenuId: d.menuId, MealType: c.mealType, Day: c.day }).then(x => { items = x.ok ? x.list || [] : []; paint(); });
      } });
  }

  // Xem ô (đã gửi / đã công bố / chỉ xem): món + công thức; sau công bố → Đổi món ngày này (D-91, chỉ ngày đó).
  function viewCell(el, f, c, canChange) {
    const d = st.data, mealName = (MEALS.find(x => x[0] === c.mealType) || [])[1] || c.mealType;
    UI.modal({ title: `${esc(c.legacy ? 'Món lẻ (chưa theo menu)' : c.setName || '')} <span class="small muted">${esc(c.setCode || '')}</span>`, sub: `${mealName} ${DOW[c.day - 1]} ${dm(c.date)} · ${c.cost != null ? vnd(c.cost) + ' đ / suất' : 'thiếu giá'} · FC ${pct(c.fcPct)}`, size: 'md',
      body: `<div class="table-wrap"><table class="table"><thead><tr><th>Món</th><th>Nhóm</th><th>Công thức</th>${canChange ? '<th></th>' : ''}</tr></thead><tbody>${c.listDish.map((x, i) => `<tr><td>${x.changedDishName ? `<s class="muted">${esc(x.dishName || '')}</s> → <b>${esc(x.changedDishName)}</b>` : esc(x.dishName || '')}</td><td class="small">${esc(x.categoryName || '')}</td><td>${x.hasRecipe ? UI.tag('đã khóa', 'green') : UI.tag('chưa khóa', 'red')}</td>${canChange ? `<td>${x.changePending ? UI.tag('chờ duyệt đổi', 'orange') : `<button class="btn sm" data-chg="${i}">Đổi món</button>`}</td>` : ''}</tr>`).join('')}</tbody></table></div>
        ${c.listDish.length ? '' : '<div class="notice danger">' + I('alert') + '<div>Bữa này chưa có món.</div></div>'}
        ${c.swapNote ? `<div class="notice ${c.swapPending ? 'warn' : 'info'} mt">${I(c.swapPending ? 'clock' : 'help')}<div>${esc(c.swapNote)}</div></div>` : ''}
        ${c.extraCount ? `<div class="small mt">+${c.extraCount} menu thêm theo khách – xem tab <b>Menu thêm theo khách</b>.</div>` : ''}`,
      // TDM-8: tuần kiểu Theo menu – đổi cả menu của bữa (một yêu cầu), khi chưa có yêu cầu đổi menu đang chờ.
      foot: canChange && !locked(d, c.day) ? `<button class="btn" data-close>Đóng</button>${!c.legacy && c.listDish.length && !c.swapPending ? '<button class="btn" id="mcSwap">Đổi cả menu</button>' : ''}<button class="btn primary" id="mcAdd">+ Bổ sung món</button>` : undefined,
      onMount: (m, close) => { m.querySelectorAll('[data-chg]').forEach(b => b.onclick = () => { close(); changeDish(el, f, c, c.listDish[+b.dataset.chg]); });
        const add = m.querySelector('#mcAdd'); if (add) add.onclick = () => { close(); addDish(el, f, c, null); };
        const sw = m.querySelector('#mcSwap'); if (sw) sw.onclick = () => { close(); swapMenu(el, f, c); }; } });
  }

  // TDM-8 (D-224, TDM-QĐ19): đổi CẢ menu của bữa sau công bố (kiểu Theo menu) – một yêu cầu cho cả bữa, chỉ ngày này, mọi suất (kể cả suất tăng sau);
  // cùng luật duyệt đổi món (FC, trần, giờ chốt → tự duyệt, còn lại COO duyệt) và cảnh báo phiếu mua đã gom nguyên liệu món cũ.
  function swapMenu(el, f, c) {
    const d = st.data, mealName = (MEALS.find(x => x[0] === c.mealType) || [])[1] || c.mealType;
    UI.modal({ title: `Đổi cả menu – ${esc(mealName)} ${DOW[c.day - 1]} ${dm(c.date)}${c.optionName ? ' · ' + esc(c.optionName) : ''}`, sub: c.optionName ? `áp cho mọi suất của ${esc(c.optionName)} (kể cả suất tăng thêm), chỉ ngày này – lựa chọn khác không đổi` : `đang là <b>${esc(c.setName || '')}</b> · áp cho mọi suất của bữa này (kể cả suất tăng thêm), chỉ ngày này`, size: 'md',
      body: `<div class="small muted">Món đang có: ${esc(c.listDish.map(x => x.changedDishName || x.dishName).join(' · '))}</div>
        <input class="input mt" id="msQ" placeholder="Tìm tên, mã, món…" autocomplete="off"><div id="msList" class="mws-picks short mt"><div class="muted small">Đang tải…</div></div>
        <div class="field mt"><label>Lý do <span class="req">*</span></label><select class="select" id="msR"><option value="">— Chọn —</option>${REASON.map(([k, l]) => `<option value="${k}">${l}</option>`).join('')}</select></div>
        <div class="field mt"><label>Ghi chú</label><input class="input" id="msN" maxlength="300"></div><div id="msImpact" class="small mt muted">Chọn menu mới để xem ảnh hưởng</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="msGo" disabled>Gửi</button>',
      onMount: (m, close) => {
        const g = q => m.querySelector(q);
        let items = [], sel = null, ok = false, t;
        const ready = () => { g('#msGo').disabled = !(sel && ok && g('#msR').value); };
        const impact = () => {
          ok = false; ready(); g('#msImpact').innerHTML = 'Đang tính ảnh hưởng…';
          Store.query('MenuChangeRequest/GetCellPreview', { MenuId: d.menuId, WeekStart: st.week, MealType: c.mealType, OptionNo: c.optionNo || 1, Day: c.day, RequestedSetId: sel.setId }).then(x => {
            if (!m.isConnected) return; if (!x.ok || !x.data) { g('#msImpact').innerHTML = '<span class="bad">' + esc(x.message || 'Không tính được ảnh hưởng') + '</span>'; return; }
            const p = x.data; ok = true; ready();
            g('#msImpact').innerHTML = `<div class="table-wrap"><table class="table"><thead><tr><th>Menu đang có</th><th>Menu mới</th></tr></thead><tbody><tr><td><b>${esc(p.fromSetName || '')}</b><div class="small muted">${(p.listFromDish || []).map(esc).join(' · ')}</div></td><td><b>${esc(p.toSetName || '')}</b><div class="small muted">${(p.listToDish || []).map(esc).join(' · ')}</div></td></tr></tbody></table></div>`
              + `<div class="mt">Ảnh hưởng <b>${U.num(p.customers)} khách · ${U.num(p.quantity)} suất</b> (${U.num(p.orders)} đơn)${p.fcPct != null ? ' · FC suất ' + pct(p.fcPct) : ''}</div>`
              + `<div>${p.autoApprove ? '<span class="up"><b>✓ Hệ thống tự duyệt</b></span>' : '<span class="bad">Cần COO duyệt: ' + esc((p.listBlock || []).join('; ')) + '</span>'}</div>`
              + ((p.listSlip || []).length ? `<div class="notice warn mt">${I('alert')}<div>Phiếu mua đã gom nguyên liệu của menu cũ: <b>${(p.listSlip || []).map(esc).join(', ')}</b> – sau khi đổi, báo Mua hàng giảm / đổi nguyên liệu.</div></div>` : '');
          });
        };
        const paint = () => {
          const toks = U.foldToks(g('#msQ').value);
          const list = items.filter(s => !toks.length || toks.every(k => U.fold([s.name, s.code, ...(s.listDish || [])].join(' ')).includes(k)));
          g('#msList').innerHTML = list.length ? list.map(s => `<button type="button" class="mws-pick ${sel && sel.setId === s.setId ? 'cur' : ''}" data-p="${s.setId}">
            <span class="l"><b>${esc(s.name || '')}</b> <span class="small muted">${esc(s.code || '')}</span><span class="small muted ds">${esc((s.listDish || []).join(' · '))}</span>
            <span>${s.over ? UI.tag('vượt trần', 'red') : ''}${s.usedSameDay ? UI.tag('đã dùng bữa khác trong ngày', 'orange') : ''}${s.usedElsewhere && !s.usedSameDay ? UI.tag('đã dùng ' + s.usedElsewhere, 'orange') : ''}</span></span>
            <span class="r small"><b>${s.cost != null ? vnd(s.cost) : '–'}</b><br>${pct(s.fcPct)}</span></button>`).join('')
            : `<div class="empty small">Không có menu khác gắn bữa ${esc(mealName)} đang dùng.</div>`;
          m.querySelectorAll('[data-p]').forEach(b => b.onclick = () => { sel = items.find(x => x.setId === b.dataset.p); paint(); impact(); });
        };
        g('#msQ').oninput = () => { clearTimeout(t); t = setTimeout(paint, 150); };
        g('#msR').onchange = ready;
        g('#msGo').onclick = () => {
          if (!sel) return; g('#msGo').disabled = true;
          Store.act('MenuChangeRequest/CreateForCell', { json: { menuId: d.menuId, weekStart: st.week, mealType: c.mealType, optionNo: c.optionNo || 1, day: c.day, requestedSetId: sel.setId, reasonCode: g('#msR').value, note: g('#msN').value.trim() || null }, tables: ['MenuChangeRequest', 'MenuLine'] })
            .then(x => { if (!x.ok) { g('#msGo').disabled = false; return; } close(); reload(el, f, (x.res && x.res.responseMessage) || 'Đã gửi'); });
        };
        Store.query('Menu/GetCellSets', { MenuId: d.menuId, MealType: c.mealType, Day: c.day }).then(x => { items = (x.ok ? x.list || [] : []).filter(s => !s.current && s.setId !== c.setId); paint(); });
      } });
  }

  function changeDish(el, f, c, dish) {
    const d = st.data;
    // NLC-3: tuần nhiều lựa chọn – đổi món của đúng lựa chọn (c.optionNo); món của menu chính đổi theo cả menu phụ đang chép món đó.
    const lcOpt = c.optionName ? ` · <b>${esc(c.optionName)}</b>` : '';
    UI.modal({ title: 'Đổi món ngày này', sub: `${esc((MEALS.find(x => x[0] === c.mealType) || [])[1] || '')} ${DOW[c.day - 1]} ${dm(c.date)}${lcOpt} · đang là <b>${esc(dish.dishName || '')}</b> · áp cho mọi suất ${c.optionName ? 'ăn món này' : 'của bữa này'} (kể cả suất tăng thêm), chỉ ngày này`, size: 'md',
      body: `<input class="input" id="mcQ" placeholder="Gõ để tìm món khác…" autocomplete="off"><div id="mcList" class="mw-list mt"><div class="muted small">Đang gợi ý…</div></div>
        <div class="field mt"><label>Lý do <span class="req">*</span></label><select class="select" id="mcR"><option value="">— Chọn —</option>${REASON.map(([k, l]) => `<option value="${k}">${l}</option>`).join('')}</select></div>
        <div class="field mt"><label>Ghi chú</label><input class="input" id="mcN" maxlength="300"></div><div id="mcImpact" class="small mt muted">Chọn món thay để xem ảnh hưởng</div>`,
      foot: `${c.optionName && dish.slot !== 9 ? '<button class="btn" id="mcSwapLc">Đổi cả menu…</button><button class="btn" id="mcAddLc">+ Bổ sung món</button>' : ''}<span class="grow"></span><button class="btn" data-close>Hủy</button><button class="btn primary" id="mcGo" disabled>Gửi</button>`,
      onMount: (m, close) => {
        const g = q => m.querySelector(q);
        let items = [], sel = -1, t;
        const ready = () => { g('#mcGo').disabled = !(sel >= 0 && g('#mcR').value); };
        const swl = g('#mcSwapLc'); if (swl) swl.onclick = () => { close(); swapMenu(el, f, Object.assign({ listDish: lcOptionDishes(d, c) }, c)); };
        const adl = g('#mcAddLc'); if (adl) adl.onclick = () => { close(); addDish(el, f, c, null); };
        const impact = () => {
          const s = items[sel]; if (!s) return; g('#mcImpact').innerHTML = 'Đang tính ảnh hưởng…';
          Store.query('MenuChangeRequest/GetCellPreview', { MenuId: d.menuId, WeekStart: st.week, MealType: c.mealType, OptionNo: c.optionNo || 1, Day: c.day, OriginalDishId: dish.dishId, RequestedDishId: s.dishId }).then(x => {
            if (!m.isConnected) return; if (!x.ok || !x.data) { g('#mcImpact').innerHTML = '<span class="bad">' + esc(x.message || 'Không tính được ảnh hưởng') + '</span>'; return; }
            const p = x.data; g('#mcImpact').innerHTML = `Ảnh hưởng <b>${U.num(p.customers)} khách · ${U.num(p.quantity)} suất</b> (${U.num(p.orders)} đơn)${p.fcPct != null ? ' · FC suất ' + pct(p.fcPct) : ''}<br>${p.autoApprove ? '<span class="up"><b>✓ Hệ thống tự duyệt</b></span>' : '<span class="bad">Cần COO duyệt: ' + esc((p.listBlock || []).join('; ')) + '</span>'}`
              // TDM-1 (AC 3): phiếu mua đã gom nguyên liệu món cũ cho ngày này → báo để mua hàng điều chỉnh.
              + ((p.listSlip || []).length ? `<div class="notice warn mt">${I('alert')}<div>Phiếu mua đã gom nguyên liệu của <b>${esc(dish.dishName || '')}</b>: <b>${(p.listSlip || []).map(esc).join(', ')}</b> – sau khi đổi, báo Mua hàng giảm / đổi nguyên liệu.</div></div>` : '');
          });
        };
        const paint = () => { g('#mcList').innerHTML = items.length ? items.map((s, i) => `<button type="button" class="mw-opt-btn ${i === sel ? 'on' : ''}" data-i="${i}"><b>${esc(s.dishName)}</b><span class="small muted">${s.hasRecipe ? '' : 'chưa có công thức · '}giá vốn ${s.cost != null ? vnd(s.cost) : '–'}${s.newFcPct != null ? ' · FC ' + pct(s.newFcPct) : ''}</span></button>`).join('') : '<div class="muted small">Không có món phù hợp</div>';
          m.querySelectorAll('[data-i]').forEach(b => b.onclick = () => { sel = +b.dataset.i; paint(); impact(); ready(); }); };
        const load2 = () => Store.query('Menu/SuggestDish', { MenuId: d.menuId, WeekStart: st.week, MealType: c.mealType, OptionNo: c.optionNo || 1, CategoryId: dish.categoryId || null, Slot: dish.slot || 0, Day: c.day, Search: g('#mcQ').value.trim() || null })
          .then(x => { items = (x.ok ? x.list || [] : []).filter(s => s.dishId !== dish.dishId); sel = -1; paint(); ready(); });
        g('#mcQ').oninput = () => { clearTimeout(t); t = setTimeout(load2, 250); };
        g('#mcR').onchange = ready;
        g('#mcGo').onclick = () => {
          const s = items[sel]; if (!s) return; g('#mcGo').disabled = true;
          Store.act('MenuChangeRequest/CreateForCell', { json: { menuId: d.menuId, weekStart: st.week, mealType: c.mealType, optionNo: c.optionNo || 1, day: c.day, originalDishId: dish.dishId, requestedDishId: s.dishId, reasonCode: g('#mcR').value, note: g('#mcN').value.trim() || null }, tables: ['MenuChangeRequest'] })
            .then(x => { if (!x.ok) { g('#mcGo').disabled = false; return; } close(); reload(el, f, (x.res && x.res.responseMessage) || 'Đã gửi'); });
        };
        load2();
      } });
  }

  // TDM-4 (D-224 k, AC 9): bổ sung món vào bữa đã công bố – KD gửi, COO duyệt; mọi suất của bữa; sau giờ chốt 20:00 hôm trước → báo không kịp mua.
  function addDish(el, f, c, categoryId) {
    const d = st.data, meal = (MEALS.find(x => x[0] === c.mealType) || [])[1] || '';
    UI.modal({ title: 'Bổ sung món', sub: `${esc(meal)} ${DOW[c.day - 1]} ${dm(c.date)}${c.optionName ? ' · <b>' + esc(c.optionName) + '</b>' : ''} · thêm cho mọi suất ${c.optionName ? 'của lựa chọn này' : 'của bữa này'} (kể cả suất tăng thêm) · COO duyệt`, size: 'md',
      body: `<input class="input" id="maQ" placeholder="Gõ để tìm món…" autocomplete="off"><div id="maList" class="mw-list mt"><div class="muted small">Đang gợi ý…</div></div>
        <div class="field mt"><label>Ghi chú</label><input class="input" id="maN" maxlength="300"></div><div id="maImpact" class="small mt muted">Chọn món để xem ảnh hưởng</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="maGo" disabled>Gửi duyệt</button>',
      onMount: (m, close) => {
        const g = q => m.querySelector(q);
        let items = [], sel = -1, t;
        // Món đã có trong bữa (cả hai kiểu lập) – không gợi ý lại.
        const have = new Set((c.listDish || []).map(x => x.dishId));
        (d.listMeal || []).filter(x => x.mealType === c.mealType).forEach(x => (x.listOption || []).filter(o => !c.optionNo || o.optionNo === c.optionNo).forEach(o => (o.listRow || []).forEach(r => { const cc = (r.listCell || [])[c.day - 1]; if (cc && cc.dishId) have.add(cc.dishId); })));
        const impact = () => {
          const s = items[sel]; if (!s) return; g('#maImpact').innerHTML = 'Đang tính ảnh hưởng…'; g('#maGo').disabled = true;
          Store.query('MenuChangeRequest/GetCellPreview', { MenuId: d.menuId, WeekStart: st.week, MealType: c.mealType, OptionNo: c.optionNo || 1, Day: c.day, RequestedDishId: s.dishId, AddDish: true }).then(x => {
            if (!m.isConnected) return; if (!x.ok || !x.data) { g('#maImpact').innerHTML = '<span class="bad">' + esc(x.message || 'Không tính được ảnh hưởng') + '</span>'; return; }
            const p = x.data; g('#maGo').disabled = false;
            g('#maImpact').innerHTML = `Ảnh hưởng <b>${U.num(p.customers)} khách · ${U.num(p.quantity)} suất</b> (${U.num(p.orders)} đơn)${p.fcPct != null ? ' · FC suất ' + pct(p.fcPct) : ''}${p.hasRecipe ? '' : ' · <span class="bad">món chưa có công thức khóa</span>'}`
              + (p.tooLateToBuy ? `<div class="notice danger mt">${I('alert')}<div><b>Không kịp mua:</b> đã qua giờ chốt ${esc(U.time ? U.time(p.cutoffAt) : String(p.cutoffAt).slice(11, 16))} hôm trước – Mua hàng / bếp phải xử lý tay nguyên liệu cho món này.</div></div>` : '<div class="small mt muted">Duyệt xong: nhu cầu mua và sản xuất tính thêm phần còn thiếu, không cộng trùng phiếu đã lập.</div>');
          });
        };
        const paint = () => { g('#maList').innerHTML = items.length ? items.map((s, i) => `<button type="button" class="mw-opt-btn ${i === sel ? 'on' : ''}" data-i="${i}"><b>${esc(s.dishName)}</b><span class="small muted">${esc(s.categoryName || '')}${s.hasRecipe ? '' : ' · chưa có công thức'} · giá vốn ${s.cost != null ? vnd(s.cost) : '–'}</span></button>`).join('') : '<div class="muted small">Không có món phù hợp</div>';
          m.querySelectorAll('[data-i]').forEach(b => b.onclick = () => { sel = +b.dataset.i; paint(); impact(); }); };
        const load = () => Store.query('Menu/SuggestDish', { MenuId: d.menuId, WeekStart: st.week, MealType: c.mealType, OptionNo: c.optionNo || 1, CategoryId: categoryId || null, Day: c.day, Search: g('#maQ').value.trim() || null })
          .then(x => { items = (x.ok ? x.list || [] : []).filter(y => !have.has(y.dishId)); sel = -1; g('#maGo').disabled = true; paint(); });
        g('#maQ').oninput = () => { clearTimeout(t); t = setTimeout(load, 250); };
        g('#maGo').onclick = () => {
          const s = items[sel]; if (!s) return; g('#maGo').disabled = true;
          Store.act('MenuChangeRequest/CreateForCell', { json: { menuId: d.menuId, weekStart: st.week, mealType: c.mealType, optionNo: c.optionNo || 1, day: c.day, requestedDishId: s.dishId, addDish: true, note: g('#maN').value.trim() || null }, tables: ['MenuChangeRequest'] })
            .then(x => { if (!x.ok) { g('#maGo').disabled = false; return; } close(); reload(el, f, (x.res && x.res.responseMessage) || 'Đã gửi'); });
        };
        load();
      } });
  }

  // ---------------------------------------------------------------- các tab khác
  function extraTab(box, d) {
    const list = d.listExtra || [];
    box.innerHTML = `<div class="notice info">${I('help')}<div>Menu do NV kinh doanh thêm cho từng điểm giao ở Đăng ký suất tuần – tự thành lựa chọn của ngày, bếp nấu thêm; không cần COO duyệt lại.</div></div>` + (list.length
      ? `<div class="table-wrap"><table class="table"><thead><tr><th>Ngày</th><th>Bữa</th><th>Menu</th><th>Khách – điểm giao</th><th class="num">Suất</th></tr></thead><tbody>${list.map(x => `<tr><td>${DOW[x.day - 1]} ${dm(x.date)}</td><td>${esc(x.mealName || '')}</td><td><b>${esc(x.setName || '')}</b> <span class="small muted">${esc(x.setCode || '')}</span></td><td>${esc(x.customerName || '')}${x.locationName ? ' – ' + esc(x.locationName) : ''}</td><td class="num">${U.num(x.quantity)}</td></tr>`).join('')}</tbody></table></div>`
      : '<div class="empty">Tuần này chưa có menu thêm theo khách.</div>');
  }
  function marginTab(box, d) {
    const key = st.week;
    if (!st.mg || st.mg.key !== key) box.innerHTML = '<div class="muted small mws-pad">Đang tính giá vốn…</div>';
    (st.mg && st.mg.key === key ? Promise.resolve(st.mg.data) : Store.query('Menu/GetWeekMargin', { WeekStart: st.week }).then(x => { if (!x.ok) UI.toast(esc(x.message || 'Không tính được giá vốn'), 'err'); st.mg = { key, data: x.ok ? x.data : null }; return st.mg.data; })).then(m => {
      if (!box.isConnected || st.tab !== 'margin') return;
      if (!m || !m.portions) { box.innerHTML = '<div class="empty">Tuần này chưa có đơn đặt suất – chưa tính được giá vốn / biên.</div>'; return; }
      const fc = r => `<span class="ow-fc${r.fcOver ? ' over' : ''}">${pct(r.fcPct)}</span>`;
      const tbl = (list, first, note) => `<div class="table-wrap"><table class="table"><thead><tr><th>${first}</th><th>${note}</th><th class="num">Suất</th><th class="num">Doanh thu</th><th class="num">Giá vốn NL</th><th class="num">Biên</th><th class="num">FC</th></tr></thead><tbody>${list.map(r => `<tr><td><b>${esc(r.name || '')}</b> <span class="small muted">${esc(r.code || '')}</span></td><td class="small">${esc(r.note || '')}</td><td class="num">${U.num(r.portions)}</td><td class="num">${vnd(r.revenue)}</td><td class="num">${vnd(r.cost)}</td><td class="num">${pct(r.marginPct)}</td><td class="num">${fc(r)}</td></tr>`).join('')}</tbody></table></div>`;
      box.innerHTML = '<div class="mws-pad">' + UI.kpis([
        UI.kpi('Suất đặt', U.num(m.portions), 'đơn chưa hủy trong tuần', 'utensils', 'blue'),
        UI.kpi('Doanh thu', vnd(m.revenue), 'suất × đơn giá dòng đơn, chưa VAT', 'calc', 'green'),
        UI.kpi('Giá vốn NL', vnd(m.cost), 'giá nguyên liệu chuẩn của menu', 'package', 'orange'),
        UI.kpi('Biên', pct(m.marginPct), 'FC ' + pct(m.fcPct), 'chart', m.marginPct != null && m.marginPct < 0 ? 'red' : 'green'),
      ], 'compact') + `<div class="small muted mb">Giá vốn = số suất đặt × giá nguyên liệu chuẩn của menu (đơn chưa chọn menu tính theo menu mặc định). FC so với giá khách – chỉ cảnh báo.</div>
        <h3 class="mt">Theo menu</h3>${tbl(m.listBySet || [], 'Menu', 'Bữa')}<h3 class="mt">Theo khách</h3>${tbl(m.listByCustomer || [], 'Khách hàng', 'Menu thêm')}</div>`;
    });
  }
  function chgTab(box, d) {
    if (d.weekState !== 'PUBLISHED' && d.weekState !== 'APPROVED') { box.innerHTML = '<div class="notice info">' + I('help') + '<div>Đổi món chỉ có sau khi công bố. Trước đó sửa trực tiếp trên lưới.</div></div>'; return; }
    box.innerHTML = '<div class="muted small mws-pad">Đang tải…</div>';
    (st.chg ? Promise.resolve(st.chg) : Store.query('MenuChangeRequest/GetWeekChanges', { WeekStart: st.week }).then(x => (st.chg = x.ok ? x.list || [] : []))).then(list => {
      if (!box.isConnected || st.tab !== 'chg') return;
      const cls = { Approved: 'green', Pending: 'orange', Rejected: 'red', Cancelled: 'gray' };
      box.innerHTML = list.length ? `<div class="table-wrap"><table class="table"><thead><tr><th>Số</th><th>Ngày ăn</th><th>Bữa</th><th>Món cũ → món mới</th><th>Phạm vi</th><th class="num">Suất</th><th>Lý do</th><th>Trạng thái</th><th>Người duyệt</th></tr></thead><tbody>${list.map(r => `<tr><td>${esc(r.requestNo || '')}</td><td>${U.date(U.day(r.mealDate))}</td><td>${r.mealName === 'Chưa rõ bữa' ? UI.tag('Chưa rõ bữa', 'orange') : esc(r.mealName || '')}</td><td>${esc(r.originalDish || '')} → <b>${esc(r.requestedDish || '')}</b></td><td>${esc(r.scope || '')}</td><td class="num">${r.quantity != null ? U.num(r.quantity) : '–'}</td><td class="small">${esc(r.reason || '')}</td><td><span class="badge ${cls[r.status] || 'gray'}">${esc(r.statusName || '')}</span></td><td class="small">${esc(r.approvedBy || '')}${r.approvedAt ? ' · ' + U.dt(r.approvedAt) : ''}</td></tr>`).join('')}</tbody></table></div>`
        : '<div class="empty">Tuần này chưa có yêu cầu đổi món. Bấm ô trên Lịch tuần → Đổi món (chỉ ngày đó).</div>';
    });
  }
  function histTab(box, d) {
    const list = d.listHistory || [];
    box.innerHTML = list.length ? `<div class="table-wrap"><table class="table"><thead><tr><th>Lúc</th><th>Người</th><th>Việc</th><th>Ghi chú</th></tr></thead><tbody>${list.map(h => `<tr><td>${h.at ? DOW[(new Date(U.day(h.at) + 'T00:00').getDay() + 6) % 7] + ' ' + dm(h.at) + ' ' + hm(h.at) : ''}</td><td>${esc(h.by || '')}</td><td>${esc(h.action || '')}</td><td class="small">${esc(h.note || '')}</td></tr>`).join('')}</tbody></table></div>`
      : '<div class="empty">Chưa có lịch sử gửi / duyệt.</div>';
  }

  // ---------------------------------------------------------------- thao tác
  function action(el, f, a) {
    const d = st.data;
    const done = x => { if (!x.ok) return; if (x.data && x.data.listSetCell) st.data = x.data; reload(el, f, (x.res && x.res.responseMessage) || 'Đã lưu'); };
    const form = (path, extra) => Store.act(path, { form: Object.assign({ Id: d.menuId }, extra || {}), tables: ['Menu', 'MenuLine'] });
    if (a === 'create') return createWeek(el, f, st.week);
    if (a === 'suggest') return suggestDialog(el, f);
    if (a === 'mode') return changeMode(el, f);
    if (a === 'copyprev') return UI.confirm('Chép đủ mọi lựa chọn và đồ uống của tuần trước. Món đang có của các ngày chưa khóa sẽ được thay.', () => form('Menu/CopyPreviousWeek').then(done), { ok: 'Chép tuần trước', title: 'Chép tuần trước' });
    if (a === 'clear') return UI.confirm('Bỏ hết món / menu của các ngày chưa khóa trong tuần?', () => form('Menu/ClearWeek').then(done), { ok: 'Xóa trắng', danger: true, title: 'Xóa trắng tuần' });
    if (a === 'submit') return seenDialog(el, f, 'submit');
    if (a === 'approve') return seenDialog(el, f, 'approve');
    if (a === 'recall') return UI.confirm('Thực đơn về Nháp để sửa; COO thấy ở Lịch sử, thẻ chờ duyệt tự mất.', () => form('Menu/RecallWeek').then(done), { ok: 'Rút lại', title: 'Rút lại để sửa' });
    if (a === 'return') return UI.confirm('Người lập nhận ở Việc của tôi và trên màn này.', note => form('Menu/ReturnWeek', { Note: note }).then(done), { ok: 'Trả lại', danger: true, title: 'Trả lại thực đơn tuần', input: 'Lý do', required: true });
    if (a === 'order') return APP.go('crm-order-week?week=' + st.week);
    if (a === 'xls') return Store.download('Menu/GetWeekTemplate', { WeekStart: st.week });
    if (a === 'import') return el.querySelector('#mwsFile').click();
    if (a === 'print') return Store.download('Menu/ExportForCustomer', { id: d.menuId });
    if (a === 'sets') return APP.go('menu-set');
  }

  // ================================================================ TDM-3 (D-224, mockup lap-thuc-don-tuan): lập tuần · kiểu “chọn từng món” · cảnh báo · đã xem
  const WARN = [['NO_DISH', 'Bữa chưa có món', 'orange'], ['EMPTY', 'Món còn trống', 'orange'], ['NO_SERVE', 'Không phục vụ', ''], ['DUPLICATE', 'Món trùng trong tuần', 'orange'], ['FC_OVER', 'Bữa vượt FC', 'red'], ['NO_RECIPE', 'Thiếu công thức', 'red']];
  const warnLabel = (d, k) => { const w = WARN.find(x => x[0] === k) || [k, k]; return k === 'FC_OVER' ? `${w[1]} ${U.num(d.fcTargetPct)} %` : w[1]; };
  const warnSet = d => new Set((d.listWarn || []).map(w => `${w.kind}|${w.day}|${w.mealType}`));
  const isNs = (d, day, meal) => (d.listNoServe || []).includes(day + '|' + meal);
  const locked = (d, day) => day <= (d.lockedDays || 0);
  const mealName = m => (MEALS.find(x => x[0] === m) || [])[1] || m;
  const isoWeek = mon => { const t = new Date(U.addDays(mon, 3) + 'T00:00'), y = t.getFullYear(), j = U.addDays(y + '-01-04', 0), f = mondayOf(j); return [y, Math.round((new Date(mon + 'T00:00') - new Date(f + 'T00:00')) / 6048e5) + 1]; };

  // Thanh cảnh báo có lọc (D-224 h): bấm một loại → ô không thuộc loại đó mờ đi; bấm lại bỏ lọc.
  function warnBar(d, f) {
    const cnt = k => (d.listWarn || []).filter(w => w.kind === k).length;
    // KHT-FIX-1 (D-228 t): nhúng → một hàng, chỉ loại có số > 0; ô lặp menu thành nút lọc trong hàng; bữa quá nhiều menu → nút mở bước 3.
    if (f && f.embed) {
      const chip = (k, c, t, tip) => `<button type="button" class="chip ${c} ${st.flag === k ? 'active' : ''}" data-wf="${k}" aria-pressed="${st.flag === k}"${tip ? ` title="${esc(tip)}"` : ''}>${t}</button>`;
      const items = WARN.filter(([k]) => cnt(k) > 0).map(([k, , c]) => chip(k, c, `${esc(warnLabel(d, k))}: <b>${U.num(cnt(k))}</b>`));
      if (d.editable && d.repeatCells && d.buildMode !== 'MON') items.push(chip('REPEAT', 'orange', `Menu lặp: <b>${U.num(d.repeatCells)}</b>`, 'Menu món ăn chưa đủ menu cho 1 tuần không lặp – tạo thêm ở Menu món ăn hoặc chọn tay'));
      if ((d.listOverSets || []).length) items.push(`<button type="button" class="chip orange" data-wfx="extra" title="${esc('Bữa có nhiều hơn ' + (d.maxSetsPerMeal || 3) + ' menu (gồm menu thêm theo khách): ' + d.listOverSets.join(' · '))}">Bữa quá ${U.num(d.maxSetsPerMeal || 3)} menu: <b>${U.num(d.listOverSets.length)}</b></button>`);
      return items.length ? `<div class="mwd-bar mwd-emb" title="Bấm để lọc. Chỉ cảnh báo – riêng thiếu công thức khóa thì chưa gửi được."><span class="small muted">Cảnh báo:</span>${items.join('')}</div>` : '';
    }
    return `<div class="mwd-bar">${WARN.map(([k, , c]) => { const n = cnt(k); return `<button type="button" class="chip ${n ? c : ''} ${st.flag === k ? 'active' : ''}" data-wf="${k}" aria-pressed="${st.flag === k}" ${n ? '' : 'disabled'}>${esc(warnLabel(d, k))}: <b>${U.num(n)}</b></button>`; }).join('')}<span class="small muted">Bấm để lọc. Chỉ cảnh báo – riêng thiếu công thức khóa thì chưa gửi được.</span></div>`;
  }
  function bindWarnBar(el, f, box) { box.querySelectorAll('[data-wf]').forEach(b => b.onclick = () => { st.flag = st.flag === b.dataset.wf ? '' : b.dataset.wf; keepScroll(el, f); }); box.querySelectorAll('[data-wfx]').forEach(b => b.onclick = () => { location.hash = APP.href('menu-menu?week=' + st.week + '&tab=' + b.dataset.wfx); }); }
  // Vẽ lại giữ vị trí cuộn ngang của lưới và cuộn trang.
  function keepScroll(el, f) { const w = el.querySelector('.mwd-wrap, .mws-desk'), x = w ? w.scrollLeft : 0, y = window.scrollY; draw(el, f); const n = el.querySelector('.mwd-wrap, .mws-desk'); if (n) n.scrollLeft = x; window.scrollTo(0, y); }

  // Không phục vụ (D-224 g): khóa nhập suất của bữa; đặt cho bữa đang có món → xác nhận bỏ món.
  function toggleNoServe(el, f, day, meal) {
    const d = st.data, on = !isNs(d, day, meal);
    const send = () => Store.act('Menu/SetNoServe', { form: { Id: d.menuId, Day: day, MealType: meal, NoServe: on }, tables: ['Menu', 'MenuLine'] }).then(x => { if (!x.ok) return; if (x.data) st.data = x.data; UI.toast(esc((x.res && x.res.responseMessage) || 'Đã lưu'), 'ok'); keepScroll(el, f); });
    const has = d.buildMode === 'MON' || d.buildMode === 'LC' ? (d.listMeal || []).some(m => m.mealType === meal && m.listOption.some(o => o.listRow.some(r => r.listCell[day - 1] && r.listCell[day - 1].dishId)))
      : (d.listSetCell || []).some(c => c.mealType === meal && c.day === day && c.listDish.length);
    if (on && has) return UI.confirm(`Đặt <b>${mealName(meal)} ${DOW[day - 1]} ${dm(d.listDate[day - 1])}</b> là Không phục vụ: bỏ món đang chọn của bữa này, khách không đăng ký suất được.`, send, { ok: 'Không phục vụ', danger: true, title: 'Không phục vụ' });
    send();
  }
  const nsLink = (d, edit, day, meal) => (edit && !locked(d, day) ? `<button type="button" class="mwd-lnk" data-ns="${day}|${meal}">${isNs(d, day, meal) ? 'Phục vụ lại' : 'Không phục vụ'}</button>` : '');

  // Lưới kiểu “chọn từng món” (D-224 c, d): mỗi bữa một khối, dòng = nhóm món; + thêm dòng (tối đa theo nhóm), − bỏ dòng thêm; mọi dòng cùng lựa chọn 1.
  function dishGrid(el, f, box, d) {
    const perm = Store.perm(f.id), edit = d.editable && perm.edit !== false, ws = warnSet(d);
    const view = !d.isPast && (d.weekState === 'PUBLISHED' || d.weekState === 'APPROVED') && perm.add !== false;
    st.want = st.want || {};
    const meals = MEALS.map(([m]) => (d.listMeal || []).find(x => x.mealType === m)).filter(Boolean);
    let h = warnBar(d, f) + `<div class="table-wrap mwd-wrap"><table class="mwd-grid"><colgroup><col class="ml">${DOW.map(() => '<col>').join('')}</colgroup><thead><tr><th></th>${DOW.map((x, i) => `<th>${x} ${dm(d.listDate[i])}${locked(d, i + 1) ? '<div class="small muted">đã khóa</div>' : ''}</th>`).join('')}</tr></thead><tbody>`;
    meals.forEach(meal => {
      const m = meal.mealType, opt = meal.listOption[0] || { listRow: [], listFcPct: [] };
      h += `<tr class="mwd-m"><td class="ml">${esc(mealName(m))}${meal.price ? `<div class="small muted">giá ${vnd(meal.price)}</div>` : ''}</td>${DOW.map((_, i) => { const day = i + 1, ns = isNs(d, day, m), fc = (opt.listFcPct || [])[i];
        return `<td class="${ns ? 'off' : ''}">${ns ? '<b class="small">Không phục vụ</b>' : fc != null ? `<span class="mwd-fc ${fc > d.fcTargetPct ? 'bad' : ''}">FC ${pct(fc)}</span>` : ws.has(`NO_DISH|${day}|${m}`) ? '<span class="small warn">Chưa có món</span>' : '<span class="small muted">–</span>'}${nsLink(d, edit, day, m)}</td>`; }).join('')}</tr>`;
      // Nhóm dòng theo nhóm món; dòng thêm chưa có món chỉ ở giao diện (TDM-QĐ9) – st.want giữ số dòng muốn có.
      const groups = [];
      opt.listRow.forEach(r => { let g = groups.find(x => x.cat === r.categoryId); if (!g) groups.push(g = { cat: r.categoryId, name: r.categoryName, rows: [], max: r.max || 1 }); g.rows.push(r); });
      groups.forEach(g => { const want = Math.min(st.want[m + '|' + g.cat] || 0, g.max); while (g.rows.length < want) g.rows.push({ categoryId: g.cat, categoryName: g.name, slot: g.rows.length, extra: true, max: g.max, listCell: DOW.map((_, i) => ({ day: i + 1 })) }); });
      groups.forEach(g => g.rows.forEach((r, ri) => {
        const base = g.rows.filter(x => !x.extra).length, lastBase = !r.extra && ri === base - 1, num = (m === 'SANG' || m === 'DEM') ? ' ' + (ri + 1) : '';
        const btn = !edit ? '' : r.extra ? `<button type="button" class="mwd-ib del" data-rx="${m}|${g.cat}|${r.slot}" title="Bỏ dòng này" aria-label="Bỏ dòng ${esc(g.name)} thêm">−</button>`
          : lastBase && g.max > base ? `<button type="button" class="mwd-ib" data-ra="${m}|${g.cat}" ${g.rows.length >= g.max ? 'disabled' : ''} title="${g.rows.length >= g.max ? 'Đã đủ ' + g.max + ' dòng' : 'Thêm dòng ' + esc(g.name) + ' (' + g.rows.length + '/' + g.max + ')'}" aria-label="Thêm dòng ${esc(g.name)}">+</button>` : '';
        h += `<tr><td class="ml"><div class="mwd-rl"><span>${esc(g.name || 'Món')}${num}${r.extra ? '<div class="small muted">dòng thêm</div>' : ''}</span>${btn}</div></td>${r.listCell.map((c, i) => {
          const day = i + 1; if (isNs(d, day, m)) return '<td class="off"></td>';
          const has = !!c.dishId, lk = locked(d, day), nr = c.flag === 'NO_RECIPE', dup = c.flag === 'DUPLICATE', whole = ws.has(`NO_DISH|${day}|${m}`);
          const hit = { '': 1, EMPTY: !has && !r.extra && !whole, NO_DISH: whole && !r.extra, DUPLICATE: dup, NO_RECIPE: nr, FC_OVER: ws.has(`FC_OVER|${day}|${m}`), NO_SERVE: 0, REPEAT: 0 }[st.flag || ''];
          const can = (edit && !lk) || (view && (has || !lk));
          const txt = has ? esc(c.dishName || '') : edit && !lk ? (r.extra ? '+ Thêm nếu cần' : '+ Chọn món') : view && !lk ? '+ Bổ sung' : r.extra ? '–' : 'Trống';
          return `<td><button type="button" class="mwd-c ${has ? (nr ? 'nr' : dup ? 'dup' : '') : r.extra ? 'opt' : 'e'} ${hit ? '' : 'dim'}" data-dc="${m}|${g.cat}|${r.slot}|${day}" ${can ? '' : 'disabled'}>${txt}${nr ? '<small>Thiếu công thức</small>' : dup ? '<small>Trùng trong tuần</small>' : ''}</button></td>`;
        }).join('')}</tr>`;
      }));
    });
    h += `</tbody></table></div><div class="small muted mws-pad">${edit ? 'Bấm ô để chọn món (món chưa dùng trong tuần xếp trước, FC là của cả bữa sau khi chọn). Mọi suất ăn đủ các món của bữa. Dòng thêm để trống ở ngày nào thì ngày đó không có món thêm, không báo thiếu.' : view ? 'Bấm món để <b>đổi món ngày này</b> (mọi suất, có duyệt).' : 'Chỉ xem.'}</div>`;
    box.innerHTML = h;
    bindWarnBar(el, f, box);
    box.querySelectorAll('[data-ns]').forEach(b => b.onclick = () => { const [day, m] = b.dataset.ns.split('|'); toggleNoServe(el, f, +day, m); });
    const rowOf = (m, cat, slot) => { const meal = meals.find(x => x.mealType === m), rows = ((meal && meal.listOption[0]) || { listRow: [] }).listRow.filter(r => String(r.categoryId) === cat); return rows.find(r => String(r.slot) === slot) || { categoryId: cat, categoryName: (rows[0] || {}).categoryName, slot: +slot, extra: true, listCell: DOW.map((_, i) => ({ day: i + 1 })) }; };
    box.querySelectorAll('[data-dc]:not([disabled])').forEach(b => b.onclick = () => {
      const [m, cat, slot, day] = b.dataset.dc.split('|'), r = rowOf(m, cat, slot), c = r.listCell[+day - 1] || {};
      if (edit) return pickDish(el, f, m, r, +day, c);
      if (!c.dishId) return addDish(el, f, { mealType: m, day: +day, date: d.listDate[+day - 1] }, r.categoryId);
      changeDish(el, f, { mealType: m, day: +day, date: d.listDate[+day - 1] }, { dishId: c.dishId, dishName: c.dishName, categoryId: r.categoryId });
    });
    box.querySelectorAll('[data-ra]').forEach(b => b.onclick = () => {
      const [m, cat] = b.dataset.ra.split('|'), meal = meals.find(x => x.mealType === m), n = meal.listOption[0].listRow.filter(r => String(r.categoryId) === cat).length;
      st.want[m + '|' + cat] = Math.max(st.want[m + '|' + cat] || 0, n) + 1; keepScroll(el, f);
      UI.toast('Đã thêm dòng – chỉ chọn món cho ngày cần', 'ok');
    });
    box.querySelectorAll('[data-rx]').forEach(b => b.onclick = () => {
      const [m, cat, slot] = b.dataset.rx.split('|'), r = rowOf(m, cat, slot), withDish = r.listCell.filter(c => c.dishId);
      const key = m + '|' + cat, drop = () => { const meal = meals.find(x => x.mealType === m), n = meal.listOption[0].listRow.filter(x => String(x.categoryId) === cat).length; st.want[key] = Math.max(0, Math.max(st.want[key] || 0, n) - 1); };
      if (!withDish.length) { drop(); return keepScroll(el, f); }
      UI.confirm(`Dòng <b>${esc(r.categoryName || '')}</b> đang có ${withDish.length} món: ${withDish.map(c => esc(c.dishName || '')).join(' · ')}. Bỏ dòng thì các món này bị xóa khỏi tuần.`, () => {
        // Xóa lần lượt từng ngày (cùng dòng thứ slot của nhóm); xong vẽ lại theo dữ liệu máy chủ.
        withDish.reduce((p, c) => p.then(() => Store.act('Menu/SaveCell', { json: { menuId: d.menuId, mealType: m, optionNo: 1, categoryId: cat, day: c.day, slot: +slot, dishId: null }, tables: ['MenuLine'], quiet: true })
          .then(x => { if (x.ok && x.data) st.data = x.data; })), Promise.resolve()).then(() => { drop(); keepScroll(el, f); UI.toast('Đã bỏ dòng', 'ok'); });
      }, { ok: 'Bỏ dòng', danger: true, title: 'Bỏ dòng đã thêm' });
    });
  }

  // ================================================================ NLC-3 (D-229 d, mockup thuc-don-nhieu-lua-chon): bảng lập nhiều lựa chọn (tuần kiểu LC)
  // Tab theo bữa (số lựa chọn); sáng / đêm: dòng Đồ uống cả ngày + tối đa 5 lựa chọn (món chính, món kèm); trưa / tối: menu chính 7 dòng + tối đa 2 menu phụ
  // (ô chưa khai = "Như menu chính", mở thêm dòng). Dòng đầu mỗi lựa chọn: giá thành · FC từng ngày. Ô = nút mở hộp chọn món có ô tìm (D-98 e).
  const LC_ROWS = { SANG: [[1, 'Món chính'], [2, 'Món kèm']], DEM: [[1, 'Món chính'], [2, 'Món kèm']],
    TRUA: [[1, 'Món chính 1'], [2, 'Món chính 2'], [3, 'Món phụ'], [4, 'Món rau'], [5, 'Món canh'], [6, 'Cơm'], [7, 'Tráng miệng']] };
  LC_ROWS.TOI = LC_ROWS.TRUA;
  const isChoice = m => m === 'SANG' || m === 'DEM';
  const lcMealOf = (d, m) => (d.listMeal || []).find(x => x.mealType === m);
  const lcCell = (d, m, opt, row, day) => {
    const meal = lcMealOf(d, m); if (!meal) return {};
    if (row === 9) return ((meal.drinkRow || {}).listCell || [])[day - 1] || {};
    const o = meal.listOption.find(x => x.optionNo === opt), r = o && o.listRow.find(x => x.rowNo === row);
    return (r && r.listCell[day - 1]) || {};
  };
  function lcGrid(el, f, box, d) {
    const perm = Store.perm(f.id), edit = d.editable && perm.edit !== false, ws = warnSet(d);
    const view = !d.isPast && (d.weekState === 'PUBLISHED' || d.weekState === 'APPROVED') && perm.add !== false;
    if (!MEALS.some(([k]) => k === st.lcMeal)) st.lcMeal = 'SANG';
    const m = st.lcMeal, meal = lcMealOf(d, m) || { listOption: [] }, ch = isChoice(m);
    st.want = st.want || {};
    const btnCell = (opt, row, day, c, opts) => {
      const lk = locked(d, day), has = !!c.dishId, inh = !!c.inherited, flag = st.flag || '';
      const hit = { '': 1, EMPTY: c.flag === 'EMPTY', NO_DISH: 0, DUPLICATE: c.flag === 'DUPLICATE', NO_RECIPE: c.flag === 'NO_RECIPE', FC_OVER: ws.has(`FC_OVER|${day}|${m}`), NO_SERVE: 0, REPEAT: 0 }[flag];
      const can = (edit && !lk) || (view && !lk && (has || !inh));
      const cls = has ? (inh ? 'inh' : c.flag === 'NO_RECIPE' ? 'nr' : c.flag === 'DUPLICATE' ? 'dup' : '') : c.flag === 'EMPTY' || (edit && !lk && opts.need) ? 'e' : 'opt';
      const name = c.changedDishName ? `<s class="muted">${esc(c.dishName || '')}</s> ${esc(c.changedDishName)}` : esc(c.dishName || '');
      const txt = has ? name : edit && !lk ? (opts.optional ? '+ Không có' : '+ Chọn món') : view && !lk ? '+ Bổ sung' : opts.optional ? '–' : 'Trống';
      const tip = inh ? 'Như menu chính' : c.flag === 'NO_RECIPE' ? 'Thiếu công thức' : c.flag === 'DUPLICATE' ? (row === 9 ? 'Lặp ngày liền trước' : 'Trùng món chính trong ngày') : c.changePending ? 'Chờ duyệt đổi' : c.changedDishName ? 'Đã đổi món' : '';
      return `<td><button type="button" class="mwd-c ${cls} ${hit ? '' : 'dim'}" data-lc="${opt}|${row}|${day}" ${can ? '' : 'disabled'} aria-label="${esc(opts.label)}, ${DOW[day - 1]}">${txt}${tip ? `<small>${tip}</small>` : ''}</button></td>`;
    };
    const tabs = `<div class="tabs dl-tabs lcw-tabs" role="tablist" aria-label="Bữa">${MEALS.map(([k, l]) => { const x = lcMealOf(d, k), n = x ? x.listOption.length : 0; return `<button type="button" role="tab" class="tab ${k === m ? 'active' : ''}" aria-selected="${k === m}" data-lcm="${k}">${l}<span class="dl-c">${U.num(n)}</span></button>`; }).join('')}
      ${edit ? `<span class="grow"></span><button type="button" class="btn sm" data-lcsg>Gợi ý bữa ${esc(mealName(m).toLowerCase())}</button>` : view ? `<span class="grow"></span><span class="small muted">Mặc định mọi khách ăn ${ch ? 'Lựa chọn 1' : 'Menu chính'}</span>` : ''}</div>`;
    let h = warnBar(d, f) + tabs + `<div class="table-wrap mwd-wrap"><table class="mwd-grid lcw-grid"><colgroup><col class="ml">${DOW.map(() => '<col>').join('')}</colgroup><thead><tr><th>${esc(mealName(m))}${meal.price ? `<div class="small muted">giá ${vnd(meal.price)}</div>` : ''}</th>${DOW.map((x, i) => `<th>${x} ${dm(d.listDate[i])}${locked(d, i + 1) ? '<div class="small muted">đã khóa</div>' : ''}${isNs(d, i + 1, m) ? '<div class="small">Không phục vụ</div>' : ''}${nsLink(d, edit, i + 1, m)}</th>`).join('')}</tr></thead><tbody>`;
    if (ch && meal.drinkRow) h += `<tr class="lcw-dr"><td class="ml">Đồ uống cả ngày<div class="small muted">áp cho mọi lựa chọn</div></td>${meal.drinkRow.listCell.map((c, i) => isNs(d, i + 1, m) ? '<td class="off"></td>' : btnCell(1, 9, i + 1, c, { label: 'Đồ uống cả ngày' })).join('')}</tr>`;
    meal.listOption.forEach(o => {
      const sub = !ch && !o.isMain;
      const fcTd = i => { const day = i + 1, fc = (o.listFcPct || [])[i], cost = (o.listCost || [])[i], miss = (o.listMissingCost || [])[i] || 0;
        if (isNs(d, day, m)) return '<td class="off"></td>';
        // D-232 (l): món chưa có giá → ghi rõ, không hiện FC.
        if (miss) return `<td>${cost ? `<span class="small muted">${vnd(cost)} ₫ ·</span> ` : ''}<span class="mwd-fc warn">thiếu giá ${U.num(miss)} món</span></td>`;
        return `<td>${fc != null || cost ? `<span class="small muted">${cost ? vnd(cost) + ' ₫' + (fc != null ? ' ·' : '') : ''}</span> <span class="mwd-fc ${fc != null && fc > d.fcTargetPct ? 'bad' : 'ok'}">${fc != null ? pct(fc) : ''}</span>` : '<span class="small muted">–</span>'}</td>`; };
      const del = edit && !o.isMain ? `<button type="button" class="mwd-ib del" data-lcdel="${o.optionNo}" title="Bỏ ${esc(o.name)}" aria-label="Bỏ ${esc(o.name)}">−</button>` : '';
      h += `<tr class="mwd-m lcw-o ${sub ? 'sub' : ''}"><td class="ml"><div class="mwd-rl"><span>${esc(o.name)}${o.isMain ? ' <span class="small muted">mặc định</span>' : ''}</span>${del}</div></td>${DOW.map((_, i) => fcTd(i)).join('')}</tr>`;
      const want = st.want[m + '|' + o.optionNo] || [];
      const rows = o.listRow.slice();
      want.forEach(no => { if (!rows.some(r => r.rowNo === no)) { const def = (LC_ROWS[m] || []).find(x => x[0] === no); rows.push({ rowNo: no, categoryName: def ? def[1] : 'Món thêm', optional: true, inherit: true, listCell: DOW.map((_, i) => ({ day: i + 1 })) }); } });
      rows.sort((a, b) => a.rowNo - b.rowNo).forEach(r => {
        h += `<tr><td class="ml">${esc(r.categoryName || 'Món')}${r.extra ? '<div class="small muted">món thêm</div>' : ''}</td>${r.listCell.map((c, i) => isNs(d, i + 1, m) ? '<td class="off"></td>' : btnCell(o.optionNo, r.rowNo, i + 1, c, { label: `${o.name}, ${r.categoryName}`, optional: r.optional && !(sub && r.inherit), need: ch && !r.optional && rows.some(y => y.listCell.some(z => z.dishId)) })).join('')}</tr>`;
      });
      if (sub) {
        const hid = (LC_ROWS[m] || []).filter(([no]) => !rows.some(r => r.rowNo === no));
        if (hid.length) h += `<tr class="lcw-hid"><td colspan="8"><span class="small muted">Giống menu chính: ${hid.map(x => esc(x[1].toLowerCase())).join(', ')}.</span>${edit ? ` <span class="small muted">Đổi thêm:</span> ${hid.map(([no, l]) => `<button type="button" class="btn sm" data-lcrow="${o.optionNo}|${no}">+ ${esc(l)}</button>`).join(' ')}` : ''}</td></tr>`;
      }
    });
    h += '</tbody></table></div>';
    const addTxt = ch ? 'Thêm lựa chọn' : 'Thêm menu phụ';
    h += `<div class="lcw-add">${edit && meal.canAddOption ? `<button type="button" class="btn" data-lcadd>${I('plus')} ${addTxt}</button>` : ''}<span class="small muted">${ch ? `Tối đa ${U.num(meal.maxOptions || 5)} lựa chọn mỗi bữa. Đồ uống chọn một lần, áp cho mọi lựa chọn trong ngày. Món kèm được để trống.` : `Tối đa ${U.num(Math.max(0, (meal.maxOptions || 3) - 1))} menu phụ. Menu phụ chỉ chọn món khác, còn lại lấy theo menu chính.`}${edit ? ' Bấm ô để chọn món; trong hộp chọn món có nút điền nhanh bằng menu có sẵn.' : view ? ' Bấm món để đổi món ngày này (có duyệt).' : ''}</span></div>`;
    box.innerHTML = h;
    bindWarnBar(el, f, box);
    box.querySelectorAll('[data-ns]').forEach(b => b.onclick = () => { const [day, mm] = b.dataset.ns.split('|'); toggleNoServe(el, f, +day, mm); });
    box.querySelectorAll('[data-lcm]').forEach(b => b.onclick = () => { st.lcMeal = b.dataset.lcm; st.flag = ''; keepScroll(el, f); });
    const sg = box.querySelector('[data-lcsg]'); if (sg) sg.onclick = () => suggestDialog(el, f, m);
    const add = box.querySelector('[data-lcadd]');
    if (add) add.onclick = () => { add.disabled = true; Store.act('Menu/AddOption', { form: { Id: d.menuId, MealType: m }, tables: ['Menu', 'MenuLine'] }).then(x => { add.disabled = false; if (!x.ok) return; if (x.data) st.data = x.data; UI.toast(esc((x.res && x.res.responseMessage) || 'Đã thêm'), 'ok'); keepScroll(el, f); }); };
    box.querySelectorAll('[data-lcrow]').forEach(b => b.onclick = () => { const [opt, no] = b.dataset.lcrow.split('|'), k = m + '|' + opt; st.want[k] = (st.want[k] || []).concat(+no); keepScroll(el, f); });
    box.querySelectorAll('[data-lcdel]').forEach(b => b.onclick = () => lcRemoveOption(el, f, m, +b.dataset.lcdel));
    box.querySelectorAll('[data-lc]:not([disabled])').forEach(b => b.onclick = () => {
      const [opt, row, day] = b.dataset.lc.split('|').map(Number), c = lcCell(d, m, opt, row, day), o = meal.listOption.find(x => x.optionNo === opt) || {};
      const label = row === 9 ? 'Đồ uống cả ngày' : ((o.listRow || []).find(r => r.rowNo === row) || { categoryName: ((LC_ROWS[m] || []).find(x => x[0] === row) || [0, 'Món'])[1] }).categoryName;
      const cc = { mealType: m, day, date: d.listDate[day - 1], optionNo: opt, optionName: row === 9 ? 'cả ngày' : o.name };
      if (edit && !locked(d, day)) return lcPick(el, f, cc, row, label, c);
      if (!c.dishId) return addDish(el, f, cc, null);
      changeDish(el, f, cc, { dishId: c.dishId, dishName: c.dishName, slot: row });
    });
  }

  const lcOptionDishes = (d, c) => { const meal = lcMealOf(d, c.mealType), o = meal && meal.listOption.find(x => x.optionNo === c.optionNo); return o ? o.listRow.map(r => r.listCell[c.day - 1]).filter(x => x && x.dishId).map(x => ({ dishId: x.dishId, dishName: x.dishName, changedDishName: x.changedDishName })) : []; };
  // Bỏ một lựa chọn (D-229 d): có món → hỏi trước; máy chủ báo đang có suất → hỏi lần hai, suất chuyển về lựa chọn 1 / menu chính.
  function lcRemoveOption(el, f, m, no) {
    const d = st.data, meal = lcMealOf(d, m), o = meal && meal.listOption.find(x => x.optionNo === no); if (!o) return;
    const send = confirm => Store.act('Menu/RemoveOption', { form: { Id: d.menuId, MealType: m, OptionNo: no, Confirm: !!confirm }, tables: ['Menu', 'MenuLine', 'OrderLine'], quiet: !confirm })
      .then(x => {
        if (x.ok) { if (x.data) st.data = x.data; UI.toast(esc((x.res && x.res.responseMessage) || 'Đã bỏ'), 'ok'); return keepScroll(el, f); }
        if (!confirm && /xác nhận/.test(x.message || '')) return UI.confirm(esc(x.message), () => send(true), { ok: 'Bỏ và chuyển suất', danger: true, title: 'Bỏ ' + esc(o.name) });
        if (!confirm) UI.toast(esc(x.message || 'Không bỏ được'), 'err');
      });
    const own = o.listRow.reduce((a, r) => a + r.listCell.filter(c => c.dishId && !c.inherited).length, 0);
    if (!own) return send(false);
    UI.confirm(`Bỏ <b>${esc(o.name)}</b> bữa ${esc(mealName(m).toLowerCase())}: ${U.num(own)} món đã chọn của các ngày chưa khóa bị xóa.`, () => send(false), { ok: 'Bỏ', danger: true, title: 'Bỏ ' + esc(o.name) });
  }

  // Hộp chọn món của một ô LC: món theo nhóm của dòng (máy chủ lọc theo vị trí dòng), món chưa dùng trong tuần lên trước, FC của lựa chọn sau khi chọn.
  // Menu phụ: "Như menu chính" bỏ món tự khai. Điền nhanh cả lựa chọn của ngày bằng menu có sẵn (Menu món ăn).
  function lcPick(el, f, c, row, label, cur) {
    const d = st.data, m = c.mealType, sub = !isChoice(m) && c.optionNo > 1 && row !== 9, own = cur.dishId && !cur.inherited;
    UI.modal({ title: `${esc(label)} · ${esc(c.optionName || '')} · ${mealName(m)} ${DOW[c.day - 1]} ${dm(c.date)}`, size: 'md',
      body: `<input class="input mb" id="lcQ" placeholder="Tìm món" aria-label="Tìm món" autocomplete="off"><div class="small muted mb">Món chưa dùng trong tuần xếp trước. FC là của ${row === 9 ? 'lựa chọn 1' : esc(c.optionName || 'lựa chọn')} sau khi chọn.</div><div id="lcList" class="mws-picks"><div class="muted small">Đang tải…</div></div>`,
      foot: `${own ? `<button class="btn danger" id="lcNone">${sub ? 'Như menu chính' : 'Bỏ món'}</button>` : ''}${row !== 9 ? '<button class="btn" id="lcSet">Điền bằng menu có sẵn…</button>' : ''}<span class="grow"></span><button class="btn" data-close>Đóng</button>`,
      onMount: (mm, close) => {
        let t;
        const save = dishId => Store.act('Menu/SaveCell', { json: { menuId: d.menuId, mealType: m, optionNo: row === 9 ? 1 : c.optionNo, day: c.day, slot: row, dishId }, tables: ['MenuLine'] })
          .then(x => { if (!x.ok) return; close(); if (x.data) st.data = x.data; keepScroll(el, f); });
        const paint = list => {
          mm.querySelector('#lcList').innerHTML = list.length ? list.map(s => `<button type="button" class="mws-pick ${s.dishId === cur.dishId ? 'cur' : ''}" data-p="${s.dishId}"><span class="l"><b>${esc(s.dishName || '')}</b><span>${s.dishId === cur.dishId ? UI.tag(cur.inherited ? 'như menu chính' : 'đang chọn', 'blue') : ''}${(s.listUsedIn || []).length ? UI.tag('đã dùng ' + s.listUsedIn.slice(0, 2).join(', ') + (s.listUsedIn.length > 2 ? '…' : ''), 'orange') : ''}${s.hasRecipe ? '' : UI.tag('thiếu công thức', 'red')}</span></span><span class="r small">${s.cost != null ? vnd(s.cost) + ' đ' : '–'}<br><b class="${s.newFcPct != null && s.newFcPct > d.fcTargetPct ? 'bad' : ''}">${s.newFcPct != null ? 'FC ' + pct(s.newFcPct) : ''}</b></span></button>`).join('')
            : '<div class="empty small">Không có món phù hợp.</div>';
          mm.querySelectorAll('[data-p]').forEach(b => b.onclick = () => save(b.dataset.p));
        };
        const load2 = () => Store.query('Menu/SuggestDish', { MenuId: d.menuId, WeekStart: st.week, MealType: m, OptionNo: row === 9 ? 1 : c.optionNo, Slot: row, Day: c.day, Search: mm.querySelector('#lcQ').value.trim() || null, Limit: 80, CurrentDishId: cur.dishId || null })
          .then(x => { if (mm.isConnected) paint(x.ok ? x.list || [] : []); });
        mm.querySelector('#lcQ').oninput = () => { clearTimeout(t); t = setTimeout(load2, 250); };
        const none = mm.querySelector('#lcNone'); if (none) none.onclick = () => save(null);
        const set = mm.querySelector('#lcSet'); if (set) set.onclick = () => { close(); pickSet(el, f, Object.assign({ listDish: [] }, c)); };
        load2();
      } });
  }

  // Hộp chọn món của một ô: món cùng nhóm, món chưa dùng trong tuần lên trước, nhãn “đã dùng T3 Trưa”, FC cả bữa sau khi chọn.
  function pickDish(el, f, m, r, day, c) {
    const d = st.data;
    UI.modal({ title: `${esc(r.categoryName || 'Món')} · ${mealName(m)} ${DOW[day - 1]} ${dm(d.listDate[day - 1])}`, size: 'md',
      body: '<input class="input mb" id="mwdQ" placeholder="Tìm món" aria-label="Tìm món" autocomplete="off"><div class="small muted mb">Món chưa dùng trong tuần xếp trước. FC là của cả bữa sau khi chọn.</div><div id="mwdList" class="mws-picks"><div class="muted small">Đang tải…</div></div>',
      foot: `${c.dishId ? '<button class="btn danger" id="mwdNone">Bỏ món</button>' : ''}<span class="grow"></span><button class="btn" data-close>Đóng</button>`,
      onMount: (mm, close) => {
        let t;
        const save = dishId => Store.act('Menu/SaveCell', { json: { menuId: d.menuId, mealType: m, optionNo: 1, categoryId: r.categoryId, day, slot: r.slot || 0, dishId }, tables: ['MenuLine'] })
          .then(x => { if (!x.ok) return; close(); if (x.data) st.data = x.data; keepScroll(el, f); });
        const paint = list => {
          mm.querySelector('#mwdList').innerHTML = list.length ? list.map(s => `<button type="button" class="mws-pick ${s.dishId === c.dishId ? 'cur' : ''}" data-p="${s.dishId}"><span class="l"><b>${esc(s.dishName || '')}</b><span>${s.dishId === c.dishId ? UI.tag('đang chọn', 'blue') : ''}${(s.listUsedIn || []).length ? UI.tag('đã dùng ' + s.listUsedIn.slice(0, 2).join(', ') + (s.listUsedIn.length > 2 ? '…' : ''), 'orange') : ''}${s.hasRecipe ? '' : UI.tag('thiếu công thức', 'red')}</span></span><span class="r small">${s.cost != null ? vnd(s.cost) + ' đ' : '–'}<br><b class="${s.newFcPct != null && s.newFcPct > d.fcTargetPct ? 'bad' : ''}">FC ${pct(s.newFcPct)}</b></span></button>`).join('')
            : '<div class="empty small">Không có món phù hợp.</div>';
          mm.querySelectorAll('[data-p]').forEach(b => b.onclick = () => save(b.dataset.p));
        };
        const load2 = () => Store.query('Menu/SuggestDish', { MenuId: d.menuId, WeekStart: st.week, MealType: m, OptionNo: 1, CategoryId: r.categoryId, Day: day, Search: mm.querySelector('#mwdQ').value.trim() || null, Limit: 80, CurrentDishId: c.dishId || null })
          .then(x => { if (!mm.isConnected) return; paint((x.ok ? x.list || [] : []).filter(s => !r.categoryName || s.categoryName === r.categoryName)); });
        mm.querySelector('#mwdQ').oninput = () => { clearTimeout(t); t = setTimeout(load2, 250); };
        const none = mm.querySelector('#mwdNone'); if (none) none.onclick = () => save(null);
        load2();
      } });
  }

  // Gửi duyệt / Duyệt & công bố (D-224 h): liệt kê cảnh báo theo loại, phải tích “đã xem” – máy chủ ghi vào Lịch sử. Thiếu công thức khóa → không gửi được, nêu tên món.
  function seenDialog(el, f, kind) {
    const d = st.data, submit = kind === 'submit';
    if (d.missingRecipe) return UI.modal({ title: submit ? 'Chưa gửi được' : 'Chưa duyệt được', size: 'sm',
      body: `<div class="notice bad">${I('alert')}<div><b>Món chưa có công thức khóa: ${U.num(d.missingRecipe)}</b><br>${(d.listMissingRecipe || []).map(esc).join(' · ')}</div></div><p class="mt">Thiếu công thức thì không tính được nguyên liệu để mua và nấu. Chọn món khác, hoặc nhờ Bếp trưởng khóa công thức.</p>`,
      foot: '<button class="btn primary" data-close>Đã hiểu</button>' });
    const groups = WARN.filter(w => w[0] !== 'NO_RECIPE').map(([k, , c]) => [k, c, (d.listWarn || []).filter(w => w.kind === k)]).filter(g => g[2].length);
    const att = d.listAttention || [], any = groups.length || att.length;
    const sec = groups.map(([k, c, list]) => `<div class="notice ${c === 'red' ? 'bad' : c ? 'warn' : 'info'} mwd-sec"><div><b>${esc(warnLabel(d, k))}: ${U.num(list.length)}</b><br><span class="small">${list.slice(0, 6).map(w => esc(w.text)).join(' · ')}${list.length > 6 ? ` · và ${U.num(list.length - 6)} mục khác` : ''}</span></div></div>`).join('');
    UI.modal({ title: submit ? 'Gửi COO duyệt' : 'Duyệt & công bố', size: 'md',
      body: (!submit && d.submitNote ? `<div class="notice info"><div><b>Ghi chú người gửi:</b> ${esc(d.submitNote)}</div></div>` : '')
        + (att.length ? `<div class="notice bad">${I('alert')}<div><b>Có suất đặt nhưng không có món:</b> ${att.map(esc).join(' · ')}. Bếp sẽ không có món để nấu.</div></div>` : '')
        + (any ? sec + `<label class="mwd-chk"><input type="checkbox" id="mwdSeen"> ${submit ? 'Tôi đã xem các cảnh báo trên' : 'Tôi đã xem và chấp nhận các cảnh báo trên'}</label>` : '<p>Không có cảnh báo.</p>')
        + (submit ? '<div class="field mt"><label>Ghi chú cho COO (không bắt buộc)</label><input class="input" id="mwdNote" maxlength="300"></div>' : (d.approvalStepCount > 1 ? (d.approvalStepNo >= 2 ? '<p class="small muted">Cấp Tổng giám đốc: duyệt và công bố ngay – gắn thực đơn cho dòng đơn tuần, báo kinh doanh, bếp, kho.</p>' : '<p class="small muted">Cấp COO: duyệt xong chuyển Tổng giám đốc duyệt công bố – thực đơn CHƯA công bố, dòng đơn chưa gắn món.</p>') : '<p class="small muted">Một bước: duyệt và công bố ngay – gắn thực đơn cho dòng đơn tuần, báo kinh doanh, bếp, kho.</p>')),
      foot: `<button class="btn" data-close>Hủy</button><button class="btn ${submit ? 'primary' : 'orange'}" id="mwdOk" ${any ? 'disabled' : ''}>${submit ? 'Gửi duyệt' : 'Duyệt &amp; công bố'}</button>`,
      onMount: (m, close) => {
        const ok = m.querySelector('#mwdOk'), ck = m.querySelector('#mwdSeen');
        if (ck) ck.onchange = () => { ok.disabled = !ck.checked; };
        ok.onclick = () => {
          if (ok.disabled) return; ok.disabled = true;
          const note = submit ? (m.querySelector('#mwdNote').value || '').trim() : '';
          Store.act(submit ? 'Menu/SubmitWeek' : 'Menu/ApprovePublish', { form: { Id: d.menuId, Note: note, Seen: true }, tables: ['Menu', 'MenuLine'] })
            .then(x => { if (!x.ok) { ok.disabled = false; return; } close(); reload(el, f, submit ? ((x.res && x.res.responseMessage) || 'Đã gửi COO') : 'Đã duyệt và công bố thực đơn tuần – lưu lại các cảnh báo đã chấp nhận'); });
        };
      } });
  }

  // Hệ thống gợi ý (D-224 e): chỉ điền ô trống (mặc định) hoặc gợi ý lại cả tuần.
  // NLC-3 (D-229 e): tuần nhiều lựa chọn – Gợi ý cả tuần (đủ bốn bữa) hoặc Gợi ý bữa đang mở (meal).
  function suggestDialog(el, f, meal) {
    const d = st.data, lc = d.buildMode === 'LC', dish = d.buildMode === 'MON' || lc;
    const scope = lc ? (meal ? 'bữa ' + mealName(meal).toLowerCase() : 'cả bốn bữa') : 'cả tuần';
    UI.modal({ title: lc ? (meal ? `Gợi ý bữa ${mealName(meal).toLowerCase()} cả tuần` : 'Gợi ý cả tuần, đủ bốn bữa') : 'Hệ thống gợi ý ' + (dish ? 'món' : 'menu'), size: 'sm',
      body: `<label class="mw-radio"><input type="radio" name="mwdSg" value="1" checked> <b>Chỉ điền ô trống</b><div class="small muted">Giữ ${dish ? 'món' : 'menu'} đã chọn tay.</div></label>
        <label class="mw-radio"><input type="radio" name="mwdSg" value="0"> <b>${lc ? 'Gợi ý lại toàn bộ' : 'Gợi ý lại cả tuần'}</b><div class="small muted">Thay mọi ${dish ? 'món' : 'menu'} đang có ở ${scope} (trừ ngày đã khóa).</div></label>
        <div class="notice info mt"><div class="small">${lc ? `Quy tắc: trong một ngày các lựa chọn không trùng món chính · đồ uống không lặp ngày liền trước · trưa, tối: món chính không lặp trong tuần, tránh cuối tuần trước; menu phụ khác menu chính · cơm và đồ uống không tính trùng · bỏ qua bữa Không phục vụ và ngày đã khóa. Món kèm sáng, đêm chỉ điền khi gợi ý lại toàn bộ.` : `Quy tắc: không trùng ${dish ? 'món' : 'menu'} trong ngày và trong tuần (trừ cơm, đồ uống) · món chính tránh cuối tuần trước · cố giữ FC trong ${U.num(d.fcTargetPct)} % · bỏ qua bữa Không phục vụ và ngày đã khóa. Thiếu món thì xoay đều và cảnh báo.${dish ? ' Dòng thêm để trống thì không tự điền.' : ''}`}</div></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="mwdSgOk">Gợi ý</button>',
      onMount: (m, close) => m.querySelector('#mwdSgOk').onclick = e => {
        const b = e.currentTarget; if (b.disabled) return; b.disabled = true;
        const only = (m.querySelector('[name=mwdSg]:checked') || {}).value === '1';
        Store.act('Menu/SuggestWeek', { form: Object.assign({ Id: d.menuId, OnlyEmpty: only }, meal ? { MealType: meal } : {}), tables: ['Menu', 'MenuLine'] }).then(x => { b.disabled = false; if (!x.ok) return; close(); reload(el, f, (x.res && x.res.responseMessage) || 'Đã gợi ý'); });
      } });
  }

  // Đổi kiểu lập (D-224 b): chỉ ở Nháp, xóa món của các ngày chưa khóa – xác nhận trước.
  function changeMode(el, f) {
    const d = st.data, to = d.buildMode === 'MON' ? 'MENU' : 'MON', name = to === 'MON' ? 'Chọn từng món' : 'Theo menu';
    UI.confirm(`Chuyển sang kiểu <b>${name}</b>. Món đang có của các ngày chưa khóa sẽ bị xóa.`, () => Store.act('Menu/ChangeWeekMode', { form: { Id: d.menuId, Mode: to, Confirm: true }, tables: ['Menu', 'MenuLine'] })
      .then(x => { if (!x.ok) return; st.want = {}; st.flag = ''; if (x.data) st.data = x.data; reload(el, f, (x.res && x.res.responseMessage) || 'Đã đổi kiểu lập'); }), { ok: 'Xóa và đổi kiểu', danger: true, title: 'Đổi kiểu lập' });
  }

  // KHT-3 (D-228): Kế hoạch tuần › “Lập kế hoạch tuần” mở đúng hộp này (đủ 4 cách lập + 2 kiểu lập).
  APP.menuWeekCreate = (el, f, pre) => createWeek(el, f, pre);
  // Hộp “Lập thực đơn” (D-224 a, b): năm ‹ › + tháng (hoặc cả năm) + ô tuần ISO (cả tuần 53; tuần đã qua khóa; tuần đã có → mở) + 4 cách lập.
  // NLC-3 (D-229 o): công tắc Kế hoạch tuần bật → tuần lập mới là bảng nhiều lựa chọn (máy chủ báo qua lcNewWeeks).
  const lcOn = () => !!((lw.data && lw.data.lcNewWeeks) || (st.data && st.data.lcNewWeeks));
  function createWeek(el, f, pre) {
    const cw = { way: 'SUGGEST' };
    const rowsOf = () => ((lw.data && lw.data.listData) || []);
    UI.modal({ title: 'Lập thực đơn', size: 'md', body: '<h4 class="mwc-h">1. Chọn tuần</h4><div id="mwcPick"></div><div id="mwcBody"></div>', foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="mwcOk" disabled>Chọn tuần trước</button>',
      onMount: (m, close) => {
        const ok = m.querySelector('#mwcOk');
        // DKT-5: phần chọn tuần là UI.weekPick (dùng chung với Đăng ký suất tuần › Lập tuần).
        const pk = UI.weekPick(m.querySelector('#mwcPick'), { start: pre, pick: pre, legend: 'Tuần đã qua bị khóa · nền xanh: đã có thực đơn',
          info: w => { const h = rowsOf().find(r => r.Id === w); return h ? (WK_ST[h.weekState] || [h.weekStateName || ''])[0] : null; },
          onChange: () => paint(),
          onHas: w => { close(); UI.toast('Tuần này đã có thực đơn – mở để xem', 'ok'); openWeek(w); } });
        const paint = () => {
          const src = rowsOf().filter(r => r.weekState !== 'DRAFT').sort((a, b) => b.Id.localeCompare(a.Id)).slice(0, 40);
          if (!src.some(r => r.menuId === cw.src)) cw.src = (src[0] || {}).menuId;
          m.querySelector('#mwcBody').innerHTML = `${pk.pick && pk.pick === pk.thisMon ? '<div class="notice warn mt"><div>Tuần đang chạy: hôm nay và các ngày đã qua bị khóa, chỉ lập cho các ngày còn lại.</div></div>' : ''}
            <h4 class="mwc-h mt">2. Chọn cách lập</h4><div class="mwc-ways">${(lcOn() ? [['SUGGEST', 'Gợi ý cả tuần', 'Bảng nhiều lựa chọn – hệ thống điền món cho mọi lựa chọn của bốn bữa (sáng 3 lựa chọn, trưa menu chính và 2 menu phụ, tối menu chính và 1 menu phụ, đêm 2 lựa chọn).'], ['BLANK', 'Khung trống', 'Bảng nhiều lựa chọn – tự chọn món, hoặc điền nhanh bằng menu có sẵn.'], ['COPY', 'Nhân bản tuần khác', 'Chép món và giữ số lựa chọn của tuần được chép.']]
              : [['SUGGEST', 'Gợi ý cả tuần từ Menu món ăn', 'Kiểu theo menu – hệ thống chọn menu cho mọi bữa.'], ['BLANK', 'Khung trống theo menu', 'Kiểu theo menu – tự chọn menu hoặc nhập Excel.'], ['COPY', 'Nhân bản tuần khác', 'Giữ kiểu lập của tuần được chép.'], ['DISH', 'Tự chọn từng món', 'Kiểu từng món – chọn theo ngày, bữa, nhóm món; có nút hệ thống gợi ý.']])
              .map(([v, t, s]) => `<label class="mwc-way ${cw.way === v ? 'on' : ''}"><input type="radio" name="mwcWay" value="${v}" ${cw.way === v ? 'checked' : ''} ${v === 'COPY' && !src.length ? 'disabled' : ''}><span><b>${t}</b><br><span class="small muted">${s}</span>${v === 'COPY' ? (src.length ? `<select class="select mt" id="mwcSrc" aria-label="Tuần nguồn">${src.map(r => `<option value="${r.menuId}" ${cw.src === r.menuId ? 'selected' : ''}>${esc(wkName(r))}</option>`).join('')}</select>` : '<br><span class="small muted">Chưa có tuần để chép.</span>') : ''}</span></label>`).join('')}</div>`;
          ok.disabled = !pk.pick; ok.textContent = pk.pick ? 'Tạo tuần ' + dm(pk.pick) : 'Chọn tuần trước';
          m.querySelectorAll('[name=mwcWay]').forEach(r => r.onchange = () => { cw.way = r.value; paint(); });
          const sel = m.querySelector('#mwcSrc'); if (sel) sel.onchange = () => { cw.src = sel.value; };
        };
        ok.onclick = () => {
          if (ok.disabled || !pk.pick) return; const pick = pk.pick; ok.disabled = true;
          const form = { WeekStart: pick, Mode: cw.way }; if (cw.way === 'COPY') form.SourceId = cw.src;
          Store.act('Menu/CreateWeek', { form, tables: ['Menu', 'MenuLine'] }).then(x => {
            ok.disabled = false; if (!x.ok) return; close();
            UI.toast(esc((x.data && x.data.message) || 'Đã tạo bản nháp'), 'ok'); lw.data = null; st.want = {}; st.flag = '';
            if (st.inDetail && st.week === pick) return reload(el, f); openWeek(pick);
          });
        };
        paint();
        if (!lw.data) loadWeeks().then(() => { if (m.isConnected) { pk.paint(); paint(); } });
      } });
  }

  function importXls(el, f, file) {
    const send = apply => { const fd = new FormData(); fd.append('menuId', st.data.menuId); fd.append('apply', apply ? 'true' : 'false'); fd.append('file', file); return Store.act('Menu/ImportWeek', { json: fd, tables: ['MenuLine'], quiet: !apply }); };
    send(false).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không đọc được tệp'), 'err');
      const r = x.data, MN = Object.fromEntries(MEALS), lc = st.data.buildMode === 'LC';
      // NLC-3: tuần nhiều lựa chọn – từng ô là một món của một lựa chọn.
      const optName = c => { const meal = lcMealOf(st.data, c.mealType), o = meal && meal.listOption.find(y => y.optionNo === c.optionNo); return o ? o.name : (isChoice(c.mealType) ? 'Lựa chọn ' : c.optionNo > 1 ? 'Menu phụ ' : 'Menu chính') + (isChoice(c.mealType) ? c.optionNo : c.optionNo > 1 ? c.optionNo - 1 : ''); };
      UI.modal({ title: 'Nhập thực đơn tuần từ Excel', sub: `Khớp ${U.num(r.matched)} ô · ${U.num(r.unmatched)} ô lỗi (bỏ qua khi ghi) · ô trống trong tệp giữ ${lc ? 'món' : 'menu'} đang có`, size: 'lg',
        body: lc ? `<div class="table-wrap"><table class="table"><thead><tr><th>Bữa</th><th>Thứ</th><th>Lựa chọn</th><th>Dòng</th><th>Trong tệp</th><th>Món</th></tr></thead><tbody>${r.listCell.map(c => `<tr><td>${esc(MN[c.mealType] || '')}</td><td>${DOW[c.day - 1]}</td><td>${esc(optName(c))}</td><td class="small">${esc(c.category || '')}</td><td>${esc(c.text || '')}</td><td>${c.error ? `<span class="bad">${esc(c.error)}</span>` : `<span class="up">✓ ${esc(c.dishName || '')}</span>`}</td></tr>`).join('')}</tbody></table></div>`
          : `<div class="table-wrap"><table class="table"><thead><tr><th>Bữa</th><th>Thứ</th><th>Trong tệp</th><th>Menu</th></tr></thead><tbody>${r.listCell.map(c => `<tr><td>${esc(MN[c.mealType] || c.mealType || '')}</td><td>${DOW[c.day - 1]}</td><td>${esc(c.text || '')}</td><td>${c.error ? `<span class="bad">${esc(c.error)}</span>` : `<span class="up">✓ ${esc(c.setCode || '')} ${esc(c.setName || '')}</span>`}</td></tr>`).join('')}</tbody></table></div>`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="mwsXOk" ${r.matched ? '' : 'disabled'}>Ghi ${U.num(r.matched)} ô</button>`,
        onMount: (m, close) => m.querySelector('#mwsXOk').onclick = () => send(true).then(y => { if (!y.ok) return; close(); reload(el, f, (y.res && y.res.responseMessage) || 'Đã ghi'); }) });
    });
  }
})();

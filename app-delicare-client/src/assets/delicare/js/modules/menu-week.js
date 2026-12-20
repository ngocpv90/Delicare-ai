/* MENU-SET-2 (D-207 c, d – mockup "thuc-don-theo-menu" bản 2, anh duyệt 20/12/2026): Thực đơn tuần theo menu (#/menu-menu, chế độ dữ liệu thật).
 * Lưới 7 ngày × 4 bữa = 28 ô, mỗi ô = một menu mặc định của Danh sách menu (tên · 3 món đầu · giá · FC · nhãn lặp · "+n menu thêm theo khách").
 * NV kinh doanh: Gợi ý cả tuần · bấm ô chọn menu (xếp lâu chưa dùng; vượt trần / đã dùng bữa khác trong ngày khóa) · Gửi duyệt (khóa sửa) · Rút lại để sửa.
 * COO: Duyệt & công bố (một lần bấm) · Trả lại (lý do bắt buộc). Tab: Lịch tuần · Menu thêm theo khách · Đổi món (sau công bố, chỉ ngày đó) · Lịch sử.
 * ≤ 760 px: thẻ theo ngày. Excel tuần theo mã menu. API: Menu/GetWeek · GetCellSets · SetCell · SuggestWeek · ClearWeek · SubmitWeek · RecallWeek ·
 * ReturnWeek · ApprovePublish · CreateWeek · GetWeekTemplate · ImportWeek · ExportForCustomer; Đổi món: Menu/SuggestDish + MenuChangeRequest/GetCellPreview · CreateForCell. */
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
  const st = { week: '', data: null, key: '', tab: 'grid', chg: null, mg: null };
  // MENU-SET-4 (D-207 j): tab Giá vốn & biên – theo menu và theo khách (Menu/GetWeekMargin).
  const TABS = [['grid', 'Lịch tuần'], ['extra', 'Menu thêm theo khách'], ['margin', 'Giá vốn & biên'], ['chg', 'Đổi món'], ['hist', 'Lịch sử']];

  function load(force) {
    const key = st.week;
    if (!force && st.key === key && st.data) return Promise.resolve(st.data);
    st.key = key; st.chg = null; st.mg = null;
    return Store.query('Menu/GetWeek', { WeekStart: st.week }).then(x => { if (st.key !== key) return null; st.data = x.ok ? x.data : null; if (!x.ok) UI.toast(esc(x.message || 'Không tải được thực đơn tuần'), 'err'); return st.data; });
  }

  APP.menuWeekSet = (el, f, keep) => {
    if (!keep) {
      const hp = Object.fromEntries(new URLSearchParams(location.hash.split('?')[1] || ''));
      if (/^\d{4}-\d{2}-\d{2}$/.test(hp.week || '')) { const w = mondayOf(hp.week); if (w !== st.week) { st.week = w; st.data = null; } }
      if (TABS.some(t => t[0] === hp.tab)) st.tab = hp.tab;
    }
    if (!st.week) st.week = U.addDays(mondayOf(Store.ctx.date), 7);
    draw(el, f);
    load().then(() => el.isConnected && draw(el, f));
  };
  const go = (el, f, w) => { st.week = w; st.data = null; APP.menuWeekSet(el, f, true); };
  const reload = (el, f, msg) => { if (msg) UI.toast(esc(msg), 'ok'); load(true).then(() => el.isConnected && draw(el, f)); };

  // ---------------------------------------------------------------- đầu trang: nút theo bước + vai
  function buttons(f) {
    const d = st.data, perm = Store.perm(f.id), canEdit = perm.edit !== false, canAdd = perm.add !== false, canApprove = Store.canApprove(f.id);
    const b = [];
    if (!d) return '';
    const s = d.weekState;
    if (s === 'NONE') { if (canAdd) b.push(`<button class="btn primary" data-mw="create">${I('plus')} Tạo thực đơn tuần</button>`); }
    else if ((s === 'DRAFT' || s === 'RETURNED') && canEdit && d.editable) {
      const why = d.emptyCells ? `Còn ${d.emptyCells} ô trống` : d.missingRecipe ? `${d.missingRecipe} món chưa có công thức khóa` : '';
      b.push(`<button class="btn primary" data-mw="submit" ${d.canSubmit ? '' : `disabled title="${esc(why)}"`}>${I('approve')} ${s === 'RETURNED' ? 'Gửi duyệt lại' : 'Gửi duyệt'}</button>`);
      b.push(`<button class="btn" data-mw="suggest">${I('reset')} Gợi ý cả tuần</button>`);
    } else if (s === 'SUBMITTED') {
      if (canApprove) {
        b.push(`<button class="btn orange" data-mw="approve" ${d.canApprove ? '' : 'disabled title="Còn ô trống hoặc món chưa có công thức khóa"'}>${I('check')} Duyệt &amp; công bố</button>`);
        b.push(`<button class="btn danger" data-mw="return">Trả lại…</button>`);
      }
      if (canEdit) b.push(`<button class="btn" data-mw="recall">Rút lại để sửa</button>`);
    } else if (s === 'PUBLISHED' && Store.perm('crm-order-week').access !== false) b.push(`<button class="btn primary" data-mw="order">${I('clipboard')} Mở Đăng ký suất tuần</button>`);
    if (d.menuId) b.push(`<button class="btn" data-mw="xls">${I('down')} Xuất thực đơn tuần (Excel)</button>`);
    if (d.menuId && d.editable && canEdit) { b.push(`<button class="btn" data-mw="import">${I('file')} Nhập từ Excel (theo mã menu)</button>`); b.push(`<button class="btn" data-mw="clear">Xóa trắng tuần</button>`); }
    if (d.menuId && (s === 'APPROVED' || s === 'PUBLISHED')) b.push(`<button class="btn" data-mw="print">${I('print')} In thực đơn gửi khách</button>`);
    if (Store.perm('menu-set').access !== false) b.push(`<button class="btn" data-mw="sets">Mở Danh sách menu</button>`);
    return b.join('');
  }

  function band(d) {
    const steps = ['Nháp', 'Chờ COO duyệt', 'Đã công bố'], idx = { DRAFT: 0, RETURNED: 0, SUBMITTED: 1, APPROVED: 1, PUBLISHED: 2, EXPIRED: 2 }[d.weekState];
    const tags = [d.emptyCells ? UI.tag(`${U.num(d.emptyCells)} ô trống`, 'red') : UI.tag('Đủ 28 ô', 'green')];
    if (d.repeatCells) tags.push(UI.tag(`${U.num(d.repeatCells)} ô lặp menu`, 'orange'));
    if (d.dupMainCells) tags.push(UI.tag(`${U.num(d.dupMainCells)} ô món chính trùng`, 'orange'));
    if (d.missingRecipe) tags.push(UI.tag(`${U.num(d.missingRecipe)} món chưa có công thức khóa`, 'red'));
    const who = [d.createdByName ? 'Người lập: ' + esc(d.createdByName) : '', 'COO duyệt'].filter(Boolean).join(' · ');
    return `<div class="mws-band">${idx === undefined ? '' : `<span class="mws-steps">${steps.map((t, i) => `<span class="mws-st ${i === idx ? 'on' : i < idx ? 'done' : ''}">${t}</span>`).join('<span class="mws-sep">›</span>')}</span>`}
      <span>Hạn duyệt <b>T5 ${dm(d.publishDeadline)}</b></span><span class="mws-tags">${tags.join(' ')}</span>
      <span title="FC trung bình 28 ô = giá NL / giá suất chuẩn (chưa đặt giá chuẩn → giá bình quân hợp đồng)">FC TB <b class="${d.avgFcPct != null && d.avgFcPct > d.fcTargetPct ? 'bad' : ''}">${pct(d.avgFcPct)}</b> <span class="small muted">/ ≤ ${U.num(d.fcTargetPct)} %</span></span>
      <span class="small muted mws-who">${who}</span></div>`;
  }

  function notices(d, f) {
    const s = d.weekState, approver = Store.canApprove(f.id), canEdit = Store.perm(f.id).edit !== false, out = [];
    if (s === 'SUBMITTED') out.push(`<div class="notice info">${I('help')}<div>${approver ? `Gửi lúc ${hm(d.submittedAt)} ${dm(d.submittedAt)}${d.submittedBy ? ' – ' + esc(d.submittedBy) : ''}${d.submitNote ? ` · ghi chú: “${esc(d.submitNote)}”` : ''}. Xem lưới rồi <strong>Duyệt &amp; công bố</strong> hoặc <strong>Trả lại</strong> kèm lý do.` : `Đã gửi COO lúc ${hm(d.submittedAt)} ${dm(d.submittedAt)} – <strong>khóa sửa</strong>.${canEdit ? ' Muốn sửa: <strong>Rút lại để sửa</strong>.' : ''}`}${d.fcOverSummary ? `<div class="small mt">FC vượt: ${esc(d.fcOverSummary)} – chỉ cảnh báo.</div>` : ''}</div></div>`);
    if (s === 'RETURNED') out.push(`<div class="notice warn">${I('alert')}<div><b>COO trả lại ${hm(d.returnedAt)} ${d.returnedAt ? dm(d.returnedAt) : ''}${d.returnedBy ? ' – ' + esc(d.returnedBy) : ''}:</b> “${esc(d.returnReason || '')}”.${canEdit ? ' Sửa rồi gửi duyệt lại.' : ''}</div></div>`);
    if (s === 'PUBLISHED') out.push(`<div class="notice info">${I('help')}<div>Đã công bố${d.publishedAt ? ` ${hm(d.publishedAt)} ${dm(d.publishedAt)}` : ''}. Khách đăng ký suất theo menu mặc định; NV kinh doanh thêm menu theo khách ở Đăng ký suất tuần. Đổi món trong ngày: bấm ô → <strong>Đổi món</strong> (chỉ ngày đó).</div></div>`);
    if (d.editable && d.repeatCells) out.push(`<div class="notice warn">${I('alert')}<div>Có ${U.num(d.repeatCells)} ô lặp menu trong tuần (tô vàng) – Danh sách menu chưa đủ menu cho 1 tuần không lặp. Tạo thêm menu ở <a href="${APP.href('menu-set')}">Danh sách menu</a> hoặc chọn tay.</div></div>`);
    // MENU-SET-3 (D-207 f): bữa có > MaxSetsPerMeal menu (mặc định + menu thêm của các khách) – bếp nấu nhiều loại, chỉ cảnh báo.
    if ((d.listOverSets || []).length) out.push(`<div class="notice warn">${I('alert')}<div>Bữa có nhiều hơn ${U.num(d.maxSetsPerMeal || 3)} menu (gồm menu thêm theo khách): ${esc(d.listOverSets.join(' · '))} – bếp nấu nhiều loại, xem tab <strong>Menu thêm theo khách</strong>.</div></div>`);
    if (d.lockNote) out.push(`<div class="notice warn">${I('lock')}<div>${esc(d.lockNote)}</div></div>`);
    return out.join('');
  }

  function draw(el, f) {
    const d = st.data;
    el.innerHTML = APP.header(f, buttons(f), { noNote: true, noSub: true }) + `
      <div class="card panel mws-card"><div class="mws-top"><span class="mws-wk"><button class="btn sm icon" data-wk="-7" title="Tuần trước" aria-label="Tuần trước">‹</button><b>Tuần ${dm(st.week)} – ${dm(U.addDays(st.week, 6))}</b><button class="btn sm icon" data-wk="7" title="Tuần sau" aria-label="Tuần sau">›</button>${st.week === U.addDays(mondayOf(Store.ctx.date), 7) ? '<span class="small muted">tuần sau</span>' : `<button class="btn sm" data-wk="now">Về tuần sau</button>`}</span>
      ${d && d.menuId ? `<span class="badge ${{ DRAFT: 'orange', RETURNED: 'red', SUBMITTED: 'blue', APPROVED: 'blue', PUBLISHED: 'green' }[d.weekState] || 'gray'}">${esc(d.weekStateName || '')}</span> <span class="small muted">${esc(d.menuCode || '')}</span>` : ''}</div>
      ${d && d.menuId ? band(d) : ''}<div id="mwsNote">${d && d.menuId ? notices(d, f) : ''}</div>
      <div class="tabs dl-tabs" role="tablist">${d && d.menuId ? TABS.map(([k, l]) => { const c = k === 'extra' ? d.extraCount : 0; return `<button type="button" class="tab ${st.tab === k ? 'active' : ''}" data-tab="${k}" role="tab" aria-selected="${st.tab === k}">${l}${c ? `<span class="dl-c">${U.num(c)}</span>` : ''}</button>`; }).join('') : ''}</div>
      <div id="mwsBody">${d ? '' : '<div class="muted small mws-pad">Đang tải…</div>'}</div><input type="file" id="mwsFile" accept=".xlsx" hidden></div>`;
    el.querySelectorAll('[data-wk]').forEach(b => b.onclick = () => go(el, f, b.dataset.wk === 'now' ? U.addDays(mondayOf(Store.ctx.date), 7) : U.addDays(st.week, +b.dataset.wk)));
    el.querySelectorAll('[data-tab]').forEach(b => b.onclick = () => { st.tab = b.dataset.tab; try { history.replaceState(history.state, '', APP.href('menu-menu?week=' + st.week + (st.tab !== 'grid' ? '&tab=' + st.tab : ''))); } catch (_) { } draw(el, f); });
    el.querySelectorAll('[data-mw]').forEach(b => b.onclick = () => action(el, f, b.dataset.mw));
    const file = el.querySelector('#mwsFile'); file.onchange = () => { const fl = file.files[0]; file.value = ''; if (fl) importXls(el, f, fl); };
    if (!d) return;
    const box = el.querySelector('#mwsBody');
    if (!d.menuId) { box.innerHTML = `<div class="empty">Tuần này chưa có thực đơn. ${Store.perm(f.id).add !== false ? 'Bấm <b>Tạo thực đơn tuần</b> – hệ thống gợi ý cả tuần từ Danh sách menu.' : ''}</div>`; return; }
    if (st.tab === 'extra') return extraTab(box, d);
    if (st.tab === 'margin') return marginTab(box, d);
    if (st.tab === 'chg') return chgTab(box, d);
    if (st.tab === 'hist') return histTab(box, d);
    gridTab(el, f, box, d);
  }

  // ---------------------------------------------------------------- Lịch tuần
  const cellOf = (d, meal, day) => d.listSetCell.find(c => c.mealType === meal && c.day === day);
  function cellHtml(c, clickable, edit) {
    if (!c.listDish.length) return `<button type="button" class="mws-cell empty" data-cell="${c.mealType}|${c.day}" ${clickable ? '' : 'disabled'}>${edit ? '+ Chọn menu' : 'Chưa có'}</button>`;
    const tags = [];
    tags.push(UI.tag(`${c.cost != null ? vnd(c.cost) : 'thiếu giá'} · ${pct(c.fcPct)}`, c.over ? 'red' : 'green'));
    if (c.repeat) tags.push(UI.tag('lặp trong tuần', 'orange'));
    if (c.dupMain) tags.push(UI.tag('món chính trùng', 'orange'));
    if (c.usedRecently) tags.push(UI.tag('dùng tuần trước', 'orange'));
    if (c.missingRecipe) tags.push(UI.tag('thiếu công thức khóa', 'red'));
    if (c.listDish.some(x => x.changedDishName)) tags.push(UI.tag('đã đổi món', 'blue'));
    if (c.listDish.some(x => x.changePending)) tags.push(UI.tag('chờ duyệt đổi', 'orange'));
    const name = c.legacy ? 'Món lẻ (chưa theo menu)' : c.setName || c.setCode || '';
    const dishes = c.listDish.slice(0, 3).map(x => x.changedDishName || x.dishName).join(' · ') + (c.listDish.length > 3 ? ' …' : '');
    return `<button type="button" class="mws-cell ${c.repeat || c.dupMain ? 'warn' : ''} ${c.over ? 'bad' : ''}" data-cell="${c.mealType}|${c.day}" ${clickable ? '' : 'disabled'} title="${esc(name + ' – ' + c.listDish.map(x => x.dishName).join(', '))}">
      <span class="nm">${esc(name)}</span><span class="ds">${esc(dishes)}</span><span class="tg">${tags.join(' ')}</span>${c.extraCount ? `<span class="ex">+${c.extraCount} menu thêm theo khách</span>` : ''}</button>`;
  }
  function gridTab(el, f, box, d) {
    const perm = Store.perm(f.id), edit = d.editable && perm.edit !== false;
    const view = d.weekState === 'PUBLISHED' || d.weekState === 'APPROVED';
    const clickable = c => edit || c.listDish.length > 0;
    const capOf = m => (d.listCap || []).find(x => x.mealType === m) || {};
    let h = `<div class="mws-desk table-wrap"><table class="mws-grid"><colgroup><col class="ml">${DOW.map(() => '<col>').join('')}</colgroup><thead><tr><th></th>${DOW.map((x, i) => `<th>${x} ${dm(d.listDate[i])}</th>`).join('')}</tr></thead><tbody>`;
    MEALS.forEach(([m, l]) => {
      const cap = capOf(m);
      h += `<tr><th class="ml">${l}<div class="small muted">${cap.cap != null ? 'trần ' + vnd(cap.cap) : 'chưa đặt giá chuẩn'}</div></th>${DOW.map((_, i) => { const c = cellOf(d, m, i + 1); return `<td>${c ? cellHtml(c, clickable(c), edit) : ''}</td>`; }).join('')}</tr>`;
    });
    h += '</tbody></table></div><div class="mws-cards">' + DOW.map((x, i) => `<div class="mws-day"><h4>${x} ${dm(d.listDate[i])}</h4>${MEALS.map(([m, l]) => { const c = cellOf(d, m, i + 1); return `<div class="mws-ml">${l}</div>${c ? cellHtml(c, clickable(c), edit) : ''}`; }).join('')}</div>`).join('') + '</div>';
    h += `<div class="small muted mws-pad">${edit ? 'Bấm ô để chọn menu khác (xếp theo lâu chưa dùng). Gợi ý cả tuần: đúng bữa · không trùng trong ngày · không trùng trong tuần · tránh menu tuần trước · ưu tiên menu lâu chưa dùng · trong trần.' : view ? 'Bấm ô để xem món' + (perm.add !== false ? ' và <b>đổi món ngày này</b> (mọi khách, có duyệt).' : '.') : 'Bấm ô để xem món của menu.'}</div>`;
    box.innerHTML = h;
    box.querySelectorAll('[data-cell]:not([disabled])').forEach(b => b.onclick = () => { const [m, day] = b.dataset.cell.split('|'); const c = cellOf(d, m, +day); if (edit) pickSet(el, f, c); else viewCell(el, f, c, view && perm.add !== false); });
  }

  // Chọn menu cho ô: menu gắn bữa, xếp lâu chưa dùng; vượt trần / đã dùng bữa khác trong ngày khóa; đã dùng ngày khác / tuần trước gắn nhãn.
  function pickSet(el, f, c) {
    const d = st.data, mealName = (MEALS.find(x => x[0] === c.mealType) || [])[1] || c.mealType;
    UI.modal({ title: `Chọn menu – ${mealName} ${DOW[c.day - 1]} ${dm(c.date)}`, sub: 'Menu gắn bữa này, đang dùng · xếp theo lâu chưa dùng', size: 'md',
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
            : `<div class="empty small">Không có menu gắn bữa ${esc(mealName)} đang dùng. Tạo thêm ở <a href="${APP.href('menu-set')}">Danh sách menu</a>.</div>`;
          m.querySelectorAll('[data-p]').forEach(b => b.onclick = () => { if (!b.dataset.p) return; save(b.dataset.p); });
        };
        const save = setId => Store.act('Menu/SetCell', { json: { menuId: d.menuId, mealType: c.mealType, day: c.day, setId: setId || null }, tables: ['MenuLine'] })
          .then(x => { if (!x.ok) return; close(); st.data = x.data; draw(el, f); });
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
        ${c.extraCount ? `<div class="small mt">+${c.extraCount} menu thêm theo khách – xem tab <b>Menu thêm theo khách</b>.</div>` : ''}`,
      onMount: (m, close) => m.querySelectorAll('[data-chg]').forEach(b => b.onclick = () => { close(); changeDish(el, f, c, c.listDish[+b.dataset.chg]); }) });
  }

  function changeDish(el, f, c, dish) {
    const d = st.data;
    UI.modal({ title: 'Đổi món ngày này', sub: `${esc((MEALS.find(x => x[0] === c.mealType) || [])[1] || '')} ${DOW[c.day - 1]} ${dm(c.date)} · đang là <b>${esc(dish.dishName || '')}</b> · áp cho mọi khách, chỉ ngày này`, size: 'md',
      body: `<input class="input" id="mcQ" placeholder="Gõ để tìm món khác…" autocomplete="off"><div id="mcList" class="mw-list mt"><div class="muted small">Đang gợi ý…</div></div>
        <div class="field mt"><label>Lý do <span class="req">*</span></label><select class="select" id="mcR"><option value="">— Chọn —</option>${REASON.map(([k, l]) => `<option value="${k}">${l}</option>`).join('')}</select></div>
        <div class="field mt"><label>Ghi chú</label><input class="input" id="mcN" maxlength="300"></div><div id="mcImpact" class="small mt muted">Chọn món thay để xem ảnh hưởng</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="mcGo" disabled>Gửi</button>',
      onMount: (m, close) => {
        const g = q => m.querySelector(q);
        let items = [], sel = -1, t;
        const ready = () => { g('#mcGo').disabled = !(sel >= 0 && g('#mcR').value); };
        const impact = () => {
          const s = items[sel]; if (!s) return; g('#mcImpact').innerHTML = 'Đang tính ảnh hưởng…';
          Store.query('MenuChangeRequest/GetCellPreview', { MenuId: d.menuId, WeekStart: st.week, MealType: c.mealType, OptionNo: 1, Day: c.day, OriginalDishId: dish.dishId, RequestedDishId: s.dishId }).then(x => {
            if (!m.isConnected) return; if (!x.ok || !x.data) { g('#mcImpact').innerHTML = '<span class="bad">' + esc(x.message || 'Không tính được ảnh hưởng') + '</span>'; return; }
            const p = x.data; g('#mcImpact').innerHTML = `Ảnh hưởng <b>${U.num(p.customers)} khách · ${U.num(p.quantity)} suất</b> (${U.num(p.orders)} đơn)${p.fcPct != null ? ' · FC suất ' + pct(p.fcPct) : ''}<br>${p.autoApprove ? '<span class="up"><b>✓ Hệ thống tự duyệt</b></span>' : '<span class="bad">Cần COO duyệt: ' + esc((p.listBlock || []).join('; ')) + '</span>'}`;
          });
        };
        const paint = () => { g('#mcList').innerHTML = items.length ? items.map((s, i) => `<button type="button" class="mw-opt-btn ${i === sel ? 'on' : ''}" data-i="${i}"><b>${esc(s.dishName)}</b><span class="small muted">${s.hasRecipe ? '' : 'chưa có công thức · '}giá vốn ${s.cost != null ? vnd(s.cost) : '–'}${s.newFcPct != null ? ' · FC ' + pct(s.newFcPct) : ''}</span></button>`).join('') : '<div class="muted small">Không có món phù hợp</div>';
          m.querySelectorAll('[data-i]').forEach(b => b.onclick = () => { sel = +b.dataset.i; paint(); impact(); ready(); }); };
        const load2 = () => Store.query('Menu/SuggestDish', { MenuId: d.menuId, WeekStart: st.week, MealType: c.mealType, OptionNo: 1, CategoryId: dish.categoryId, Day: c.day, Search: g('#mcQ').value.trim() || null })
          .then(x => { items = (x.ok ? x.list || [] : []).filter(s => s.dishId !== dish.dishId); sel = -1; paint(); ready(); });
        g('#mcQ').oninput = () => { clearTimeout(t); t = setTimeout(load2, 250); };
        g('#mcR').onchange = ready;
        g('#mcGo').onclick = () => {
          const s = items[sel]; if (!s) return; g('#mcGo').disabled = true;
          Store.act('MenuChangeRequest/CreateForCell', { json: { menuId: d.menuId, weekStart: st.week, mealType: c.mealType, optionNo: 1, day: c.day, originalDishId: dish.dishId, requestedDishId: s.dishId, reasonCode: g('#mcR').value, note: g('#mcN').value.trim() || null }, tables: ['MenuChangeRequest'] })
            .then(x => { if (!x.ok) { g('#mcGo').disabled = false; return; } close(); reload(el, f, (x.res && x.res.responseMessage) || 'Đã gửi'); });
        };
        load2();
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
      box.innerHTML = list.length ? `<div class="table-wrap"><table class="table"><thead><tr><th>Số</th><th>Ngày ăn</th><th>Món cũ → món mới</th><th>Phạm vi</th><th class="num">Suất</th><th>Lý do</th><th>Trạng thái</th><th>Người duyệt</th></tr></thead><tbody>${list.map(r => `<tr><td>${esc(r.requestNo || '')}</td><td>${U.date(U.day(r.mealDate))}</td><td>${esc(r.originalDish || '')} → <b>${esc(r.requestedDish || '')}</b></td><td>${esc(r.scope || '')}</td><td class="num">${r.quantity != null ? U.num(r.quantity) : '–'}</td><td class="small">${esc(r.reason || '')}</td><td><span class="badge ${cls[r.status] || 'gray'}">${esc(r.statusName || '')}</span></td><td class="small">${esc(r.approvedBy || '')}${r.approvedAt ? ' · ' + U.dt(r.approvedAt) : ''}</td></tr>`).join('')}</tbody></table></div>`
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
    if (a === 'create') return createWeek(el, f);
    if (a === 'suggest') return UI.confirm('Xếp lại 28 ô theo quy tắc: đúng bữa · không trùng trong ngày · không trùng trong tuần · tránh menu tuần trước · ưu tiên menu lâu chưa dùng · trong trần. <b>Ô đã chọn tay sẽ bị thay.</b>', () => form('Menu/SuggestWeek').then(done), { ok: 'Gợi ý', title: 'Gợi ý cả tuần' });
    if (a === 'clear') return UI.confirm('Bỏ menu ở cả 28 ô của tuần?', () => form('Menu/ClearWeek').then(done), { ok: 'Xóa trắng', danger: true, title: 'Xóa trắng tuần' });
    if (a === 'submit') return UI.confirm(`Đủ 28 ô · ${U.num(d.repeatCells)} ô lặp menu · ${U.num(d.dupMainCells)} ô món chính trùng · FC TB ${pct(d.avgFcPct)}. Sau khi gửi, lưới <b>khóa sửa</b> tới khi COO duyệt hoặc trả lại.`,
      note => form('Menu/SubmitWeek', { Note: note || '' }).then(done), { ok: 'Gửi duyệt', title: 'Gửi COO duyệt', input: 'Ghi chú cho COO (không bắt buộc)' });
    if (a === 'recall') return UI.confirm('Thực đơn về Nháp để sửa; COO thấy ở Lịch sử, thẻ chờ duyệt tự mất.', () => form('Menu/RecallWeek').then(done), { ok: 'Rút lại', title: 'Rút lại để sửa' });
    if (a === 'return') return UI.confirm('Người lập nhận ở Việc của tôi và trên màn này.', note => form('Menu/ReturnWeek', { Note: note }).then(done), { ok: 'Trả lại', danger: true, title: 'Trả lại thực đơn tuần', input: 'Lý do', required: true });
    if (a === 'approve') return UI.confirm(`Một bước: <b>duyệt và công bố ngay</b> thực đơn ${esc(d.menuCode || '')}. Gắn thực đơn cho dòng đơn tuần, báo kinh doanh, bếp, kho.${d.fcOverSummary ? `<div class="notice warn mt small">${I('alert')}<div>FC vượt: ${esc(d.fcOverSummary)} – chỉ cảnh báo.</div></div>` : ''}${d.submitNote ? `<div class="small mt"><b>Ghi chú người gửi:</b> ${esc(d.submitNote)}</div>` : ''}`,
      () => form('Menu/ApprovePublish').then(x => { if (x.ok) reload(el, f, 'Đã duyệt và công bố thực đơn tuần'); }), { ok: 'Duyệt & công bố', title: 'Duyệt & công bố' });
    if (a === 'order') return APP.go('crm-order-week?week=' + st.week);
    if (a === 'xls') return Store.download('Menu/GetWeekTemplate', { WeekStart: st.week });
    if (a === 'import') return el.querySelector('#mwsFile').click();
    if (a === 'print') return Store.download('Menu/ExportForCustomer', { id: d.menuId });
    if (a === 'sets') return APP.go('menu-set');
  }

  function createWeek(el, f) {
    const menus = (Store.rows('Menu') || []).filter(m => String(m.MenuType || '').toUpperCase() === 'COMMON' && m.Status !== 'Draft').sort((a, b) => String(b.EffectiveFrom || '').localeCompare(String(a.EffectiveFrom || ''))).slice(0, 20);
    UI.modal({ title: 'Tạo thực đơn tuần ' + dm(st.week), size: 'sm',
      body: `<label class="mw-radio"><input type="radio" name="mwsm" value="auto" checked> <b>Gợi ý cả tuần từ Danh sách menu</b><div class="small muted">Như hệ thống tự lập thứ Hai 06:00 – sửa ô nào cần.</div></label>
        <label class="mw-radio"><input type="radio" name="mwsm" value="blank"> <b>Khung trống</b><div class="small muted">Tự chọn menu cho từng ô / nhập Excel theo mã menu.</div></label>
        ${menus.length ? `<label class="mw-radio"><input type="radio" name="mwsm" value="pick"> <b>Nhân bản tuần chọn</b><select class="select mt" id="mwsSrc">${menus.map(m => `<option value="${m.Id}">${esc(m.Code || '')} · ${U.date(U.day(m.EffectiveFrom))}</option>`).join('')}</select></label>` : ''}`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="mwsCOk">Tạo</button>',
      onMount: (m, close) => m.querySelector('#mwsCOk').onclick = e => {
        const btn = e.currentTarget, mode = (m.querySelector('[name=mwsm]:checked') || {}).value, form = { weekStart: st.week };
        if (mode === 'pick') form.sourceId = (m.querySelector('#mwsSrc') || {}).value;
        if (mode === 'blank') form.blank = true;
        if (btn.disabled) return; btn.disabled = true;
        Store.act('Menu/CreateWeek', { form, tables: ['Menu', 'MenuLine'] }).then(x => { btn.disabled = false; if (!x.ok) return; close(); reload(el, f, (x.data && x.data.message) || 'Đã tạo'); });
      } });
  }

  function importXls(el, f, file) {
    const send = apply => { const fd = new FormData(); fd.append('menuId', st.data.menuId); fd.append('apply', apply ? 'true' : 'false'); fd.append('file', file); return Store.act('Menu/ImportWeek', { json: fd, tables: ['MenuLine'], quiet: !apply }); };
    send(false).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không đọc được tệp'), 'err');
      const r = x.data, MN = Object.fromEntries(MEALS);
      UI.modal({ title: 'Nhập thực đơn tuần từ Excel', sub: `Khớp ${U.num(r.matched)} ô · ${U.num(r.unmatched)} ô lỗi (bỏ qua khi ghi) · ô trống trong tệp giữ menu đang có`, size: 'lg',
        body: `<div class="table-wrap"><table class="table"><thead><tr><th>Bữa</th><th>Thứ</th><th>Trong tệp</th><th>Menu</th></tr></thead><tbody>${r.listCell.map(c => `<tr><td>${esc(MN[c.mealType] || c.mealType || '')}</td><td>${DOW[c.day - 1]}</td><td>${esc(c.text || '')}</td><td>${c.error ? `<span class="bad">${esc(c.error)}</span>` : `<span class="up">✓ ${esc(c.setCode || '')} ${esc(c.setName || '')}</span>`}</td></tr>`).join('')}</tbody></table></div>`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="mwsXOk" ${r.matched ? '' : 'disabled'}>Ghi ${U.num(r.matched)} ô</button>`,
        onMount: (m, close) => m.querySelector('#mwsXOk').onclick = () => send(true).then(y => { if (!y.ok) return; close(); reload(el, f, (y.res && y.res.responseMessage) || 'Đã ghi'); }) });
    });
  }
})();

/* YCD-2, YCD-3 (D-230 k → v; mockup docs/frontend-handoff/assets/dinh-luong-mon – "Yêu cầu (Kinh doanh)"): bước 3 của Kế hoạch tuần "Khách hàng và món ăn".
 * Tab 4 bữa · chip Tất cả / Có yêu cầu riêng / Chờ TGĐ duyệt · ô tìm · bảng khách → điểm giao × 7 ngày (không ô tích – D-230 u).
 * Ô: ô chọn menu (Mặc định · menu phụ · menu riêng) + món kèm định lượng (bấm để xin tăng định lượng) + "n suất ăn <menu>" khi đổi một phần + FC.
 * Đổi menu: Sáng / Đêm hoặc "Mặc định" → dùng ngay + Hoàn tác; Trưa / Tối sang menu khác → hộp Đổi menu dùng chung (APP.owMenuDialog) vào thẳng Xem trước, lý do bắt buộc, Gửi duyệt.
 * Tăng định lượng: hộp riêng (cả tuần ± / từng ngày, điểm giao, lý do, "Điền như tuần trước", chi phí thêm từ MealSpecialRequest/Preview) → MealSpecialRequest/Submit.
 * Máy chủ: Order/GetCustomerMenu (chỉ đọc), Order/ApplyChangeMenu, Order/UndoChangeMenu, MealSpecialRequest/Preview · Submit · Withdraw · GetList. */
(function () {
  const U = UTIL, esc = U.esc, I = U.icon;
  const MEALS = [['SANG', 'Sáng'], ['TRUA', 'Trưa'], ['TOI', 'Tối'], ['DEM', 'Đêm']];
  const REASONS = ['Công nhân ca nặng', 'Khách phản ánh suất ít', 'Có người không ăn được món này', 'Khách giữ yêu cầu sau khi thương lượng'];
  const DOW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  const S = { meal: null, fl: 'all', q: '', data: null, key: '' };
  const day = d => U.day(d);
  const dm = d => U.date(day(d)).slice(0, 5);
  const dname = d => DOW[(new Date(day(d) + 'T00:00:00').getDay() + 6) % 7];
  const pct = v => v === null || v === undefined ? '' : (Math.round(v * 10) / 10).toLocaleString('vi-VN') + ' %';
  const IC = {
    mn: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M4 8h14l-3.5-3.5M20 16H6l3.5 3.5"/></svg>',
    dl: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M5 20h14l-1.6-10.5H6.6zM9 9.5a3 3 0 1 1 6 0M12 12.5v5M9.5 15h5"/></svg>',
  };
  IC.pr = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M7 9V3h10v6M7 17H4v-7h16v7h-3M7 14h10v7H7z"/></svg>';
  const REQ_COLOR = { PENDING: 'orange', APPROVED: 'green', REJECTED: 'red' };
  const TABLES = ['Order', 'OrderLine', 'MealSpecialRequest', 'ApprovalRequest'];

  // ctx = { week, d (WeekPlan/GetDetail), mount(el, f), reload() }
  APP.wpStep3 = (el, f, ctx) => {
    const lock = ctx.d && ctx.d.locks && ctx.d.locks.customerMenu;
    const canEdit = Store.perm('crm-order-week').edit !== false && !lock;
    const key = ctx.week + '|' + (S.meal || '') + '|' + (Store.ctx.branch || '');
    const add = canEdit ? `<button class="btn" data-khadd>${I('plus')} Thêm menu</button>` : '';
    el.innerHTML = APP.header(f, add, { noNote: true, noSub: true }) + '<div class="card panel dl-card dl-in kh3"><div id="kh3">' + UI.listLoading('Đang tải khách hàng và món ăn…') + '</div></div>';
    ctx.mount(el, f);
    const draw = () => paint(el, f, ctx, canEdit);
    if (S.data && S.key === key) return draw();
    S.key = key;
    Store.query('Order/GetCustomerMenu', { weekStart: ctx.week, mealType: S.meal || '', branchId: Store.ctx.branch }).then(x => {
      if (S.key !== key || !el.isConnected) return;
      if (!x.ok || !x.data) { const b = el.querySelector('#kh3'); if (b) b.innerHTML = `<div class="notice warn">${I('alert')}<div>${esc(x.message || 'Không tải được khách hàng và món ăn')}</div></div>`; return; }
      S.data = x.data; S.meal = x.data.mealType; S.key = ctx.week + '|' + S.meal + '|' + (Store.ctx.branch || '');
      draw();
    });
  };
  const reload = (el, f, ctx) => { S.data = null; S.key = ''; ctx.reload(); };

  function paint(el, f, ctx, canEdit) {
    const d = S.data, box = el.querySelector('#kh3'); if (!box || !d) return;
    const meals = MEALS.filter(m => (d.listMealType || []).includes(m[0]));
    const fq = U.fold(S.q.trim());
    const hasReq = p => !!p.requestState, wait = p => p.requestState === 'PENDING';
    const show = p => (S.fl === 'all' || (S.fl === 'has' && hasReq(p)) || (S.fl === 'wait' && wait(p)));
    const custs = d.listCustomer.map(c => ({ c, pts: c.listPoint.filter(p => show(p) && (!fq || U.fold(c.customerName + ' ' + p.locationName).includes(fq))) })).filter(x => x.pts.length);
    const hint = d.immediate ? 'Lựa chọn của thực đơn tuần đã duyệt ở bước 1 nên đổi là dùng ngay.' : 'Chọn menu ở ô xổ xuống – menu khác menu chính phải được Tổng giám đốc duyệt.' + (d.portionOn ? ' Bấm tên món để xin tăng định lượng.' : '');
    let h = `<div class="tabs dl-tabs" role="tablist" aria-label="Bữa">${meals.map(([k, n]) => `<button type="button" role="tab" class="tab ${k === d.mealType ? 'active' : ''}" aria-selected="${k === d.mealType}" data-khm="${k}">${n}</button>`).join('')}<span class="small muted kh3-hint">${esc(hint)}</span></div>`;
    h += `<div class="kh3-bar"><div class="kh3-fl" role="group" aria-label="Lọc">${[['all', 'Tất cả'], ['has', 'Có yêu cầu riêng ' + d.requestPoints], ['wait', 'Chờ TGĐ duyệt ' + d.pendingPoints]].map(([k, t]) => `<button type="button" class="btn sm${S.fl === k ? ' primary' : ''}" aria-pressed="${S.fl === k}" data-khf="${k}">${t}</button>`).join('')}</div><input class="input kh3-q" id="khQ" value="${esc(S.q)}" placeholder="Tìm khách hàng, điểm giao" aria-label="Tìm khách hàng, điểm giao"></div>`;
    const dates = d.listDate.map(day);
    h += `<div class="table-wrap kh3-wrap"><table class="table dc-table kh3-t"><thead><tr><th class="l">Khách hàng, điểm giao</th>${dates.map(x => `<th>${dname(x)} ${dm(x)}</th>`).join('')}<th class="num">Suất</th></tr></thead><tbody>`;
    if (!custs.length) h += `<tr><td colspan="${dates.length + 2}" class="empty">${d.listCustomer.length ? 'Không có điểm giao nào khớp.' : 'Tuần này chưa có khách nào ăn bữa ' + esc((d.mealName || '').toLowerCase()) + '.'}</td></tr>`;
    custs.forEach(({ c, pts }) => {
      const tot = dates.map((_, i) => pts.reduce((a, p) => a + (p.listCell[i] ? Number(p.listCell[i].quantity) + Number(p.listCell[i].suggested || 0) : 0), 0));
      h += `<tr class="kh3-cu"><td class="l"><div class="kh3-cn"><b>${esc(c.customerName || '')}</b>${canEdit ? `<button type="button" class="btn sm icon" data-khcm="${c.customerId}" title="Đổi menu cả khách" aria-label="Đổi menu cả khách ${esc(c.customerName || '')}">${IC.mn}</button>${d.portionOn && !d.immediate ? `<button type="button" class="btn sm icon" data-khcd="${c.customerId}" title="Tăng định lượng cả khách" aria-label="Tăng định lượng cả khách ${esc(c.customerName || '')}">${IC.dl}</button>` : ''}` : ''}${ctx.d && ctx.d.item && ctx.d.item.menuId && ctx.d.item.menuState === 'PUBLISHED' ? `<button type="button" class="btn sm icon" data-khpr="${c.customerId}" title="In thực đơn gửi khách (đúng định lượng của khách)" aria-label="In thực đơn gửi khách ${esc(c.customerName || '')}">${IC.pr}</button>` : ''}</div></td>${tot.map(t => `<td class="num muted">${t ? U.num(t) : ''}</td>`).join('')}<td class="num"><b>${U.num(tot.reduce((a, b) => a + b, 0))}</b></td></tr>`;
      pts.forEach(p => {
        const tag = p.requestState ? UI.tag(p.requestStateName || '', REQ_COLOR[p.requestState] || 'gray') : '';
        h += `<tr data-khp="${p.deliveryLocationId}"><td class="l"><b>${esc(p.locationName || '')}</b><div class="small muted">${U.num(p.typicalQuantity)} suất${p.unitPrice ? ' · ' + U.num(p.unitPrice) + ' ₫' : ''}</div><div class="small ${p.confirmed ? 'kh3-ok' : 'muted'}">${p.confirmed ? '✓ Khách đã chốt suất' : 'Khách chưa chốt suất'}</div>${tag ? `<div class="kh3-rq">${tag}${p.requestState === 'PENDING' && canEdit ? ` <button type="button" class="btn sm" data-khw="${p.deliveryLocationId}">Bỏ yêu cầu</button>` : ''}</div>` : ''}${p.decisionNote ? `<div class="small muted">${esc(p.decisionNote)}</div>` : ''}</td>${p.listCell.map((x, i) => `<td>${cell(c, p, x, c.listDay[i], canEdit)}</td>`).join('')}<td class="num">${U.num(p.total)}</td></tr>`;
      });
    });
    h += '</tbody></table></div>';
    box.innerHTML = h;
    bind(el, f, ctx, box, canEdit);
  }

  function cell(c, p, x, dd, canEdit) {
    if (!dd) return '';
    const d = S.data, parts = x.listPart || [], main = parts[0];
    const full = parts.length === 1 && main && !main.isDefault ? main.setId : '';
    const off = !canEdit || !!dd.reason || !Number(x.quantity);
    const opts = (dd.listOption || []).map(o => `<option value="${o.isDefault ? '' : o.setId}" ${(o.isDefault ? '' : o.setId) === (full || '') ? 'selected' : ''}>${esc(o.isDefault ? 'Mặc định' : o.name || '')}</option>`).join('');
    let h = !opts ? '' : `<select class="select sm kh3-s${full ? ' c' : ''}" data-khs="${p.deliveryLocationId}|${day(x.date)}|${c.customerId}" aria-label="Menu ${esc(p.locationName || '')} ${dname(x.date)} ${dm(x.date)}" ${off ? 'disabled' : ''} ${dd.reason ? `title="${esc(dd.reason)}"` : ''}>${opts}</select>`;
    const shown = main || null;
    (shown ? shown.listDish : []).forEach(m => {
      const can = canEdit && d.portionOn && !d.immediate && !dd.reason && Number(x.quantity) > 0;
      h += `<button type="button" class="kh3-d${m.changed ? ' c' : ''}${m.pendingText ? ' w' : ''}" data-khd="${p.deliveryLocationId}|${day(x.date)}|${c.customerId}" ${can ? '' : 'disabled'} ${can ? 'title="Bấm để xin tăng định lượng"' : ''}><span>${esc(m.dishName || '')}</span>${m.sizeText ? ` <b>${esc(m.sizeText)}</b>` : ''}${m.pendingText ? ` <i>→ ${esc(m.pendingText)}</i>` : ''}</button>`;
    });
    parts.slice(1).forEach(o => { h += `<small class="kh3-up">${U.num(o.quantity)} suất ăn ${esc(o.name || '')}</small>`; });
    if (x.pendingMenu) h += `<small class="kh3-wt">Chờ TGĐ duyệt: ${esc(x.pendingMenu)}</small>`;
    if (x.fcPct !== null && x.fcPct !== undefined && Number(x.quantity) + Number(x.suggested || 0) > 0) h += x.pendingFcPct ? ` <span title="Đang tính theo số đã duyệt; mũi tên là FC nếu yêu cầu được duyệt">${UI.tag(`FC ${pct(x.fcPct)} → ${pct(x.pendingFcPct)}`, x.pendingFcPct > d.fcWarnPct ? 'red' : 'green')}</span>` : ` ${UI.tag('FC ' + pct(x.fcPct), x.fcPct > d.fcWarnPct ? 'red' : 'green')}`;
    if (Number(x.suggested) > 0) h += `<small class="muted kh3-rs" title="Số gợi ý, chưa lưu – nhập hoặc xác nhận ở bước 2 rồi mới đổi menu được">${U.num(x.suggested)} suất gợi ý</small>`;
    if (dd.reason && !Number(x.quantity)) h += `<small class="muted kh3-rs">${esc(dd.reason)}</small>`;
    return h;
  }

  function bind(el, f, ctx, box, canEdit) {
    const d = S.data;
    box.querySelectorAll('[data-khm]').forEach(b => b.onclick = () => { if (b.dataset.khm === S.meal) return; S.meal = b.dataset.khm; S.data = null; APP.wpStep3(el, f, ctx); });
    box.querySelectorAll('[data-khf]').forEach(b => b.onclick = () => { S.fl = b.dataset.khf; paint(el, f, ctx, canEdit); });
    const q = box.querySelector('#khQ');
    if (q) q.oninput = () => { S.q = q.value; clearTimeout(S.qt); S.qt = setTimeout(() => { paint(el, f, ctx, canEdit); const n = el.querySelector('#khQ'); if (n) { n.focus(); n.setSelectionRange(n.value.length, n.value.length); } }, 250); };
    const cus = id => d.listCustomer.find(c => c.customerId === id);
    const done = () => reload(el, f, ctx);
    box.querySelectorAll('[data-khcm]').forEach(b => b.onclick = () => APP.owMenuDialog(ctx.week, b.dataset.khcm, { meal: d.mealType }, done));
    // YCD-5: thực đơn gửi khách in đúng định lượng TGĐ đã duyệt cho khách (cột Trọng lượng thành phẩm).
    box.querySelectorAll('[data-khpr]').forEach(b => b.onclick = () => { const c = cus(b.dataset.khpr); Store.download('Menu/ExportForCustomer', { id: ctx.d.item.menuId, customerId: c.customerId, project: c.customerName }); });
    box.querySelectorAll('[data-khcd]').forEach(b => b.onclick = () => portionDialog(cus(b.dataset.khcd), null, null, done));
    box.querySelectorAll('[data-khd]').forEach(b => b.onclick = () => { const [loc, dt, cid] = b.dataset.khd.split('|'); portionDialog(cus(cid), loc, dt, done); });
    box.querySelectorAll('[data-khw]').forEach(b => b.onclick = () => {
      const p = d.listCustomer.flatMap(c => c.listPoint).find(x => x.deliveryLocationId === b.dataset.khw);
      if (!p || !p.listPendingId.length) return;
      UI.confirm(`Bỏ ${p.listPendingId.length} dòng yêu cầu đang chờ Tổng giám đốc duyệt của ${esc(p.locationName || '')}? Điểm giao quay về định lượng / menu chuẩn.`, () =>
        Store.act('MealSpecialRequest/Withdraw', { json: { listId: p.listPendingId }, tables: TABLES, quiet: true }).then(r => { UI.toast(esc(r.ok ? 'Đã bỏ yêu cầu' : r.message || 'Không bỏ được'), r.ok ? 'ok' : 'err'); done(); }),
      { title: 'Bỏ yêu cầu', ok: 'Bỏ yêu cầu' });
    });
    box.querySelectorAll('[data-khs]').forEach(s => s.onchange = () => {
      const [loc, dt, cid] = s.dataset.khs.split('|'), v = s.value;
      // Sáng / Đêm, hoặc về Mặc định: dùng ngay + Hoàn tác (D-230 m). Trưa / Tối sang menu khác: hộp Đổi menu dùng chung → Xem trước → lý do → Gửi duyệt.
      if (!d.immediate && v) return APP.owMenuDialog(ctx.week, cid, { meal: d.mealType, day: { [dt]: v }, only: loc, auto: true }, done) || setTimeout(() => paint(el, f, ctx, canEdit), 0);
      s.disabled = true;
      const body = { customerId: cid, weekStart: ctx.week, mealType: d.mealType, mode: 'ALL', overwrite: true, listDay: [{ mealDate: dt, setId: v || null, toDefault: !v }], listPart: [], listLocationId: [loc] };
      Store.act('Order/ApplyChangeMenu', { json: body, tables: TABLES, quiet: true }).then(r => {
        if (!r.ok || !r.data) { UI.toast(esc(r.message || 'Không đổi được menu'), 'err'); return done(); }
        const bad = (r.data.listCell || []).find(c => c.error || (!c.ok && c.reason));
        if (!Number(r.data.appliedCount) && !Number(r.data.pendingCount)) { UI.toast(esc(bad ? bad.error || bad.reason : 'Không đổi được ô này'), 'warn'); return done(); }
        const id = r.data.batchId;
        if (id && Number(r.data.appliedCount)) UI.undoToast(esc((r.res && r.res.responseMessage) || 'Đã đổi menu'), () => Store.act('Order/UndoChangeMenu', { form: { batchId: id }, tables: TABLES, quiet: true }).then(u => { UI.toast(esc(u.ok ? 'Đã hoàn tác' : u.message || 'Không hoàn tác được'), u.ok ? 'ok' : 'err'); done(); }), 10);
        else UI.toast(esc((r.res && r.res.responseMessage) || 'Đã gửi'), 'ok');
        done();
      });
    });
    const addBtn = el.querySelector('[data-khadd]');
    if (addBtn) addBtn.onclick = () => {
      const list = d.listCustomer; if (!list.length) return UI.toast('Tuần này chưa có khách nào ăn bữa này', 'warn');
      if (list.length === 1) return APP.owMenuDialog(ctx.week, list[0].customerId, { meal: d.mealType }, done);
      UI.modal({ title: 'Thêm menu – chọn khách hàng', size: 'sm', body: `<div class="field"><label>Khách hàng</label><select class="select" id="khAc">${list.map(c => `<option value="${c.customerId}">${esc(c.customerName || '')}</option>`).join('')}</select></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="khAo">Tiếp tục</button>',
        onMount: (m, close) => { m.querySelector('#khAo').onclick = () => { const id = m.querySelector('#khAc').value; close(); APP.owMenuDialog(ctx.week, id, { meal: d.mealType }, done); }; } });
    };
  }

  // ---------------------------------------------------------------- YCD-3: hộp Tăng định lượng (D-230 c, e, k, l, n)
  function portionDialog(c, loc, date, done) {
    const d = S.data; if (!c || !d) return;
    const days = c.listDay.filter(x => !x.reason && (x.listOption || []).some(o => o.isDefault));
    if (!days.length) return UI.toast('Tuần này không còn ngày nào xin thêm định lượng được (đã qua giờ chốt hoặc ngoài hợp đồng)', 'warn');
    const pts = c.listPoint;
    const F = { pts: new Set(loc ? [loc] : pts.map(p => p.deliveryLocationId)), x: {}, why: '', pv: null, last: null };
    const dishesOf = x => ((x.listOption || []).find(o => o.isDefault) || { listDish: [] }).listDish;
    const roles = Math.max(...days.map(x => dishesOf(x).length));
    const roleName = (x, r) => { const ds = dishesOf(x), m = ds[r]; if (!m) return ''; const k = ds.slice(0, r + 1).filter(z => z.isMain === m.isMain).length; return (m.isMain ? 'Món chính ' : 'Món phụ ') + k; };
    const k = (x, m) => day(x.date) + '|' + m.dishId;
    const val = (x, m) => F.x[k(x, m)] ?? (m.size || 0);
    const stepOf = m => m.byPiece ? 1 : 10;
    const unit = m => m.byPiece ? (m.sizeText || '').replace(/^[\d.,\s]+/, '') || 'cái' : 'g';
    // Điểm đang có yêu cầu: điền sẵn số đang xin (sửa yêu cầu = gửi lại, máy chủ thay dòng cũ).
    pts.filter(p => F.pts.has(p.deliveryLocationId)).forEach(p => p.listCell.forEach(cl => ((cl.listPart || [])[0] || { listDish: [] }).listDish.forEach(m => { const t = m.pendingText || (m.changed ? m.sizeText : null); if (t) F.x[day(cl.date) + '|' + m.dishId] = Number(String(t).replace(/[^\d,]/g, '').replace(',', '.')) || undefined; })));
    let M = null, closeM = () => {}, pvT = null;
    const items = () => {
      const out = [];
      days.forEach(x => dishesOf(x).forEach(m => { const v = val(x, m); if (m.size && v && v !== m.size) F.pts.forEach(l => out.push({ deliveryLocationId: l, mealDate: day(x.date), mealType: d.mealType, dishId: m.dishId, requestedSize: v })); }));
      return out;
    };
    const req = () => ({ customerId: c.customerId, requestType: 'PORTION', reason: (F.why || '').trim(), listItem: items() });
    const preview = () => {
      clearTimeout(pvT);
      pvT = setTimeout(() => {
        const it = items(); if (!it.length) { F.pv = null; return foot(); }
        Store.act('MealSpecialRequest/Preview', { json: req(), quiet: true }).then(r => { if (!M || !M.isConnected) return; F.pv = r.ok && r.data ? r.data : { error: r.message }; foot(); });
      }, 300);
    };
    const stp = (x, m) => { const v = val(x, m), ch = m.size && v !== m.size; return `<span class="kh3-st${ch ? ' c' : ''}"><button type="button" data-ks="${k(x, m)}|-1" aria-label="Giảm ${esc(m.dishName || '')} ${dname(x.date)}">−</button><input inputmode="numeric" data-ki="${k(x, m)}" value="${m.byPiece ? v : v}" aria-label="${esc(m.dishName || '')} ${dname(x.date)}, ${m.byPiece ? 'số cái' : 'gam'}" ${m.size ? '' : 'disabled title="Món chưa khai định lượng – bếp khai ở Định lượng món"'}><em>${esc(unit(m))}</em><button type="button" data-ks="${k(x, m)}|1" aria-label="Tăng ${esc(m.dishName || '')} ${dname(x.date)}">+</button></span>`; };
    function body() {
      const dup = pts.filter(p => F.pts.has(p.deliveryLocationId) && p.requestState === 'PENDING');
      let h = `<div class="sec"><h6 class="ow-mkh">Điểm giao</h6><div class="ow-mkseg">${pts.map(p => `<button type="button" class="btn sm${F.pts.has(p.deliveryLocationId) ? ' primary' : ''}" aria-pressed="${F.pts.has(p.deliveryLocationId)}" data-kp="${p.deliveryLocationId}">${esc(p.locationName || '')}</button>`).join('')}</div>`
        + (dup.length ? `<div class="notice warn mt">${I('alert')}<div>${esc(dup.map(p => p.locationName).join(', '))} đã có yêu cầu đang chờ duyệt – gửi lại sẽ thay yêu cầu cũ.</div></div>` : '') + '</div>';
      h += `<div class="sec"><h6 class="ow-mkh">Định lượng mỗi suất</h6>${F.last ? `<div class="notice info mb">${I('history')}<div class="grow">${esc(F.last.text)}</div><button type="button" class="btn sm" id="kLast">Điền như tuần trước</button></div>` : ''}`;
      h += `<div class="kh3-all"><b>Cả tuần</b>${Array.from({ length: roles }, (_, r) => `<span>${esc(roleName(days.find(x => dishesOf(x)[r]) || days[0], r))} <button type="button" class="btn sm" data-ka="${r}|-1" aria-label="Giảm cả tuần">−</button><button type="button" class="btn sm" data-ka="${r}|1" aria-label="Tăng cả tuần">+</button></span>`).join('')}</div>`;
      h += `<div class="kh3-wk">${days.map(x => `<div><h6>${dname(x.date)} ${dm(x.date)}</h6>${dishesOf(x).map(m => { const v = val(x, m); return `<div class="kh3-it"><b title="${esc(m.dishName || '')}">${esc(m.dishName || '')}</b>${stp(x, m)}<small class="muted">${m.size && v !== m.size ? 'chuẩn ' + esc(m.sizeText || '') : m.size ? '' : 'chưa khai định lượng'}</small></div>`; }).join('')}</div>`).join('')}</div></div>`;
      h += `<div class="sec"><h6 class="ow-mkh">Lý do (bắt buộc)</h6><div class="ow-mkseg mb">${REASONS.map(t => `<button type="button" class="btn sm${F.why === t ? ' primary' : ''}" aria-pressed="${F.why === t}" data-kw="${esc(t)}">${esc(t)}</button>`).join('')}</div><input class="input" id="kWhy" value="${esc(F.why)}" placeholder="Hoặc ghi lý do khác" aria-label="Lý do"></div>`;
      return h;
    }
    function foot() {
      if (!M) return;
      const n = items().length, v = F.pv;
      const info = !n ? 'Chưa đổi định lượng món nào' : v && v.error ? `<span class="red-text">${esc(v.error)}</span>` : v ? `Chi phí thêm <b>${v.extraCost >= 0 ? '+' : '−'}${U.num(Math.abs(Math.round(v.extraCost)))} ₫</b>${v.fcBefore != null ? ` · FC ${pct(v.fcBefore)} → <b class="${v.fcOver ? 'red-text' : ''}">${pct(v.fcAfter)}</b>` : ''}` : 'Đang tính chi phí…';
      M.querySelector('.modal-footer').innerHTML = `<span class="small grow">${info}</span><button class="btn" data-close>Hủy</button><button class="btn primary" id="kGo" ${n && F.pts.size && !(v && v.error) ? '' : 'disabled'}>Gửi duyệt</button>`;
      M.querySelector('[data-close]').onclick = () => closeM();
      M.querySelector('#kGo').onclick = send;
    }
    function paintD() {
      if (!M) return;
      const bd = M.querySelector('.modal-body'), sc = bd.scrollTop; bd.innerHTML = body(); bd.scrollTop = sc; foot();
      bd.querySelectorAll('[data-kp]').forEach(b => b.onclick = () => { const id = b.dataset.kp; F.pts.has(id) ? F.pts.delete(id) : F.pts.add(id); paintD(); preview(); });
      bd.querySelectorAll('[data-kw]').forEach(b => b.onclick = () => { F.why = b.dataset.kw; paintD(); });
      const w = bd.querySelector('#kWhy'); w.oninput = () => { F.why = w.value; };
      const find = key => { const [dt, id] = key.split('|'); const x = days.find(z => day(z.date) === dt); return [x, x && dishesOf(x).find(m => m.dishId === id)]; };
      const clamp = (m, v) => Math.max(m.byPiece ? 1 : Math.ceil(m.size * 0.5 / 10) * 10, Math.min(m.size * 2, v));
      bd.querySelectorAll('[data-ks]').forEach(b => b.onclick = () => { const p = b.dataset.ks.split('|'), [x, m] = find(p[0] + '|' + p[1]); if (!m || !m.size) return; F.x[k(x, m)] = clamp(m, val(x, m) + Number(p[2]) * stepOf(m)); paintD(); preview(); });
      bd.querySelectorAll('[data-ki]').forEach(i => i.onchange = () => { const [x, m] = find(i.dataset.ki); if (!m || !m.size) return; F.x[k(x, m)] = clamp(m, Number(String(i.value).replace(',', '.')) || m.size); paintD(); preview(); });
      bd.querySelectorAll('[data-ka]').forEach(b => b.onclick = () => { const [r, dir] = b.dataset.ka.split('|').map(Number); days.forEach(x => { const m = dishesOf(x)[r]; if (m && m.size) F.x[k(x, m)] = clamp(m, val(x, m) + dir * stepOf(m)); }); paintD(); preview(); });
      const l = bd.querySelector('#kLast'); if (l) l.onclick = () => { F.last.apply(); paintD(); preview(); };
    }
    function send() {
      const r = req();
      if (!r.reason) { UI.toast('Chọn hoặc ghi lý do để gửi Tổng giám đốc duyệt', 'warn'); const w = M.querySelector('#kWhy'); if (w) w.focus(); return; }
      const b = M.querySelector('#kGo'); b.disabled = true;
      Store.act('MealSpecialRequest/Submit', { json: r, tables: TABLES, quiet: true }).then(x => {
        if (!x.ok || !x.data) { b.disabled = false; return UI.toast(esc(x.message || 'Không gửi được'), 'err'); }
        const sk = x.data.listSkipped || [];
        UI.toast(esc(`Đã gửi ${x.data.count} dòng chờ Tổng giám đốc duyệt – đơn và số mua chưa đổi tới khi được duyệt.`) + (sk.length ? '<br>' + sk.slice(0, 4).map(esc).join('<br>') : ''), sk.length ? 'warn' : 'ok');
        closeM(); done();
      });
    }
    closeM = UI.modal({ title: 'Tăng định lượng – ' + (c.customerName || ''), sub: `${d.mealName || ''} · tuần ${dm(S.data.weekStart)} – ${dm(U.addDays(day(S.data.weekStart), 6))}`, size: 'lg', body: '', foot: '',
      onMount: m => { M = m; m.classList.add('kh3-dlg'); paintD(); } });
    // D-230 l: tuần trước điểm này xin gì → nút "Điền như tuần trước" (chỉ yêu cầu đã được duyệt; không chép tự động).
    Store.query('MealSpecialRequest/GetList', { WeekStart: U.addDays(day(S.data.weekStart), -7), CustomerId: c.customerId, Status: 'APPROVED' }).then(x => {
      if (!x.ok || !M || !M.isConnected) return;
      const lines = (x.list || []).flatMap(cd => cd.listLine || []).filter(l => l.requestType === 'PORTION' && String(l.mealType || '').toUpperCase() === d.mealType && l.dishId && l.requestedSize);
      if (!lines.length) return;
      F.last = {
        text: 'Tuần trước khách xin: ' + [...new Map(lines.map(l => [l.dishId, `${l.dishName} ${U.num(l.requestedSize)} ${l.unitName || 'g'}`])).values()].join(', ') + '.',
        apply: () => lines.forEach(l => days.forEach(z => { const m = dishesOf(z).find(q => q.dishId === l.dishId); if (m && m.size) F.x[k(z, m)] = Number(l.requestedSize); })),
      };
      paintD();
    });
  }
})();

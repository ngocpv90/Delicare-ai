/* DHN-1 (D-233 h – m) – Đơn hàng theo ngày, chế độ Tuần: chỉ xem, một lần gọi cho cả tuần (Order/GetWeekMeals – cùng hàm món sau đổi của kế hoạch sản xuất).
 * Thanh tuần cùng kiểu thanh ngày (tổng suất, ngoài đăng ký, so tuần trước, biểu đồ 7 ngày) → tab Theo khách hàng (tổng cả tuần đầu bảng, khách gập) · Theo món → một nút Lọc (bữa + tình trạng).
 * Bấm số điểm giao / tên ngày → màn Ngày; bấm số hàng tổng → khách, điểm giao của ô. Excel 2 trang (Order/ExportWeekMeals), in A3 ngang đủ mọi khách.
 * Địa chỉ: #/crm-order?mode=week&week=yyyy-MM-dd&tab=kh|mon (tab=bua cũ mở Theo khách hàng). Mô phỏng: docs/frontend-handoff/assets/don-hang-theo-ngay-v4. */
(function () {
  const U = UTIL, esc = U.esc, K = APP.orderDayKit, OI = K.I;
  const TW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'], D7 = [0, 1, 2, 3, 4, 5, 6], MEALS = [['', 'Tất cả'], ['SANG', 'Sáng'], ['TRUA', 'Trưa'], ['TOI', 'Tối'], ['DEM', 'Đêm']];
  const mondayOf = iso => { const d = new Date(iso + 'T00:00'), wd = d.getDay(); return U.addDays(iso, wd === 0 ? -6 : 1 - wd); };
  const dm = d => U.date(U.day(d)).slice(0, 5);
  const isoWeek = ymd => { const d = new Date(ymd + 'T00:00'); d.setDate(d.getDate() + 3 - ((d.getDay() + 6) % 7)); const y = new Date(d.getFullYear(), 0, 4); return 1 + Math.round(((d - y) / 864e5 - 3 + ((y.getDay() + 6) % 7)) / 7); };
  const hm = v => { const x = new Date(v); return String(x.getHours()).padStart(2, '0') + ':' + String(x.getMinutes()).padStart(2, '0'); };
  const N = v => U.num(Number(v) || 0), num = v => Number(v) ? N(v) : '<span class="wz">–</span>', low = s => s.charAt(0).toLowerCase() + s.slice(1);
  const ot = { week: '', tab: 'kh', q: '', meal: '', filter: '', data: null, key: '', day: null, open: new Set(), all: false, shut: new Set(), pop: '', px: null, kd: 0, seq: 0, el: null, f: null, printing: false };
  let wired = false;
  function wire() {
    if (wired) return; wired = true;
    try { localStorage.removeItem('dc.orderWeek.show'); } catch (_) { } // hộp Hiển thị cũ (D-227 l) đã bỏ
    const on = () => ot.el && ot.el.isConnected && ot.el.querySelector('#otV') && ot.pop;
    document.addEventListener('click', e => { if (on() && e.target.isConnected && !e.target.closest('.odn .ppw, .odn .dtw')) { ot.pop = ''; draw(); } });
    document.addEventListener('keydown', e => { if (e.key === 'Escape' && on()) { const id = ot.pop === 'w' ? '#otDt' : '#otFb'; ot.pop = ''; draw(); const b = ot.el.querySelector(id); if (b) b.focus(); } });
  }
  const href = () => APP.href(`crm-order?mode=week&week=${ot.week}${ot.tab !== 'kh' ? '&tab=' + ot.tab : ''}`);
  const setUrl = push => { try { history[push ? 'pushState' : 'replaceState'](push ? null : history.state, '', href()); } catch (_) { } };
  const today = () => ot.data ? U.day(ot.data.now) : Store.ctx.date;

  APP.orderWeekTable = function (el, f) {
    const hp = Object.fromEntries(new URLSearchParams(location.hash.split('?')[1] || ''));
    const wk = /^\d{4}-\d{2}-\d{2}$/.test(hp.week || '') ? mondayOf(hp.week) : mondayOf(Store.ctx.date);
    if (wk !== ot.week) { ot.week = wk; ot.data = null; ot.key = ''; ot.day = null; }
    ot.tab = hp.tab === 'mon' ? 'mon' : 'kh';
    ot.el = el; ot.f = f; ot.pop = ''; ot.px = null; wire();
    const perm = Store.perm(f.id);
    el.innerHTML = APP.header(f, `<button class="btn" id="otXls" ${perm.exp === false ? 'disabled title="Tài khoản không có quyền Xuất"' : ''}>Xuất Excel</button><button class="btn" id="otPrint">In bảng tuần</button><button class="btn" id="otWeek">Mở Kế hoạch tuần</button>`, { noNote: true, noSub: true }) + '<div class="odn" id="otV"></div>';
    K.head(el, true, () => { const t = U.addDays(today(), 1), d = t >= ot.week && t <= U.addDays(ot.week, 6) ? t : ot.week; location.hash = APP.href('crm-order?date=' + d); });
    el.querySelector('#otWeek').onclick = () => APP.go('crm-order-week?week=' + ot.week);
    el.querySelector('#otXls').onclick = () => Store.download('Order/ExportWeekMeals', params());
    el.querySelector('#otPrint').onclick = printWeek;
    draw(); load();
  };
  const params = () => ({ WeekStart: ot.week, MealType: ot.meal || null, Search: ot.q.trim() || null, Filter: ot.filter || null, BranchId: Store.ctx.branch || null });
  function load() {
    const my = ++ot.seq, el = ot.el, key = JSON.stringify(params());
    if (ot.key !== key) ot.busy = true;
    Store.query('Order/GetWeekMeals', params()).then(x => {
      if (my !== ot.seq || !el.isConnected || !el.querySelector('#otV')) return;
      ot.busy = false;
      if (!x.ok || !x.data) { if (ot.data) { draw(); return K.toast(x.message || 'Không tải được bảng tuần', null, { bad: 1 }); } const b = el.querySelector('#otMain'); if (b) b.innerHTML = `<div class="em" role="alert">${esc(x.message || 'Không tải được bảng tuần')} <button type="button" class="lk" id="otRe">Thử lại</button></div>`; const r = el.querySelector('#otRe'); if (r) r.onclick = load; return; }
      const sg = JSON.stringify({ ...x.data, now: 0 }); if (ot.data && ot.key === key && ot.sig === sg && el.querySelector('.wtb')) { ot.data = x.data; return; } // số không đổi → không vẽ lại
      ot.data = x.data; ot.key = key; ot.sig = sg; draw();
    });
  }
  function goWeek(wk) { if (!wk || wk === ot.week) return; ot.week = wk; ot.data = null; ot.key = ''; ot.day = null; ot.pop = ''; setUrl(true); draw(); load(); }
  // Lọc, tìm → bảng tự mở; bỏ lọc → khách gập lại (D-233 f, k).
  function refilter() { ot.all = !!(ot.q.trim() || ot.filter || ot.meal); ot.open.clear(); ot.shut.clear(); load(); }
  const isOpen = id => ot.printing || (ot.all ? !ot.shut.has(id) : ot.open.has(id));

  // Nhãn ngày theo giờ máy chủ.
  function state(d, i) {
    const x = d.listDay[i], k = U.day(x.date), t = U.day(d.now);
    if (x.noServe && !Number(x.quantity)) return ['Không phục vụ', ''];
    if (k < t) return [x.delivered ? 'Đã giao' : 'Đã qua', ''];
    if (k === t) return ['Đã khóa số', ''];
    if (new Date(d.now) >= new Date(x.cutoffAt)) return ['Đã chốt', 'a'];
    return U.day(x.cutoffAt) === t ? [`Chốt ${hm(x.cutoffAt)} tối nay`, 'a'] : ['Đang mở', 'g'];
  }
  function bar() {
    const d = ot.data, t0 = mondayOf(today()), diff = Math.round((new Date(ot.week + 'T00:00') - new Date(t0 + 'T00:00')) / 6048e5), from = diff >= -3 && diff <= 2 ? -3 : diff - 3;
    const nm = diff === 0 ? 'Tuần này' : diff === 1 ? 'Tuần sau' : diff === -1 ? 'Tuần trước' : 'Tuần ' + isoWeek(ot.week), end = U.addDays(ot.week, 6);
    let sum = '';
    if (d) {
      const tt = Number(d.weekTotal) || 0, pv = Number(d.previousWeekTotal) || 0, df = pv && tt ? Math.round((tt - pv) / pv * 100) : 0, mx = Math.max(1, ...d.listDay.map(x => Number(x.quantity) || 0));
      sum = tt ? `<span class="wbar" role="img" aria-label="${esc(d.listDay.map((x, i) => TW[i] + ' ' + N(x.quantity)).join(', '))}">${d.listDay.map((x, i) => { const v = Number(x.quantity) || 0; return `<i style="height:${Math.max(2, Math.round(v / mx * 28))}px" class="${!v ? 'z' : /Đã/.test(state(d, i)[0]) ? 'k' : ''}" title="${TW[i]} ${dm(x.date)}: ${N(v)} suất"></i>`; }).join('')}</span><div><b>${N(tt)} suất</b><span>${Number(d.offPortions) ? `Gồm ${N(d.offPortions)} ngoài đăng ký<br>` : ''}${df ? `${df > 0 ? 'Tăng' : 'Giảm'} ${Math.abs(df)} % so tuần trước` : pv ? 'Bằng tuần trước' : ''}</span></div>` : '<div><b>Chưa có số</b></div>';
    }
    return `<div class="dy"><span class="dtw"><button type="button" class="dt" id="otDt" aria-haspopup="dialog" aria-expanded="${ot.pop === 'w'}" title="Chọn tuần bất kỳ" aria-label="${nm}, ${dm(ot.week)} – ${dm(end)}. Chọn tuần khác"><b>${nm}</b><span>${dm(ot.week)} – ${dm(end)}${end.slice(0, 4) !== today().slice(0, 4) ? '/' + end.slice(0, 4) : ''}</span></button>${ot.pop === 'w' ? '<div class="otw-wkp" id="otWkp" role="dialog" aria-label="Chọn tuần"></div>' : ''}</span>
      <div class="wk"><button type="button" class="ar" data-ww="-7" title="Tuần trước" aria-label="Tuần trước">${OI.go}</button><div class="ds ws" role="tablist" aria-label="Chọn tuần"><i class="pl"></i>${[0, 1, 2, 3, 4, 5].map(j => { const o = from + j, w = U.addDays(t0, o * 7), on = w === ot.week; return `<button type="button" role="tab" tabindex="${on ? 0 : -1}" aria-selected="${on}" aria-label="Tuần ${isoWeek(w)}, từ ${dm(w)}${o === 0 ? ', tuần này' : ''}" title="${dm(w)} – ${dm(U.addDays(w, 6))}" class="${on ? 'on' : ''}${o < 0 ? ' dm' : ''}${o === 0 ? ' td' : ''}" data-w="${w}"><small>Tuần ${isoWeek(w)}</small><b>${dm(w)}</b></button>`; }).join('')}</div><button type="button" class="ar nx" data-ww="7" title="Tuần sau" aria-label="Tuần sau">${OI.go}</button></div><div class="ck wsum" role="status">${sum}</div></div>`;
  }
  function draw() {
    const el = ot.el, box = el && el.querySelector('#otV'); if (!box) return;
    const d = ot.data, ae = document.activeElement, keep = box.contains(ae) ? { id: ae.id, wg: ae.dataset.wg, ds: !!ae.closest('.ds'), a: ae.selectionStart } : null, sy = window.scrollY;
    if (d && ot.day === null) { const t = d.listDay.findIndex(x => U.day(x.date) === U.addDays(U.day(d.now), 1)); ot.day = t >= 0 ? t : 0; }
    const tt = d && Number(d.weekTotal), lab = [(MEALS.find(m => m[0] === ot.meal) || [])[0] ? (MEALS.find(m => m[0] === ot.meal) || [])[1] : '', ot.filter && d ? (d.listFilter.find(x => x.code === ot.filter) || {}).name || '' : ''].filter(Boolean).join(', ');
    ot.first = ot.printing || sy || keep ? Infinity : 20; // mở màn: vẽ phần nhìn thấy trước, phần còn lại ở khung hình kế
    let main = '<div class="em" role="status">Đang tải…</div>';
    if (d && !tt) main = `<div class="em">Tuần này chưa có số suất. <button type="button" class="lk" id="otPlan">Mở Kế hoạch tuần</button></div>`;
    else if (d) {
      const any = d.listMeal.length || d.listCustomer.length, shown = d.listCustomer.some(c => isOpen(c.customerId)), sg = Number(d.suggestedPortions);
      main = `<div class="tlb"><span class="wtab" role="tablist">${[['kh', 'Theo khách hàng'], ['mon', 'Theo món']].map(x => `<button type="button" role="tab" data-wt="${x[0]}" aria-selected="${ot.tab === x[0]}" class="${ot.tab === x[0] ? 'on' : ''}">${x[1]}</button>`).join('')}</span><label class="sr">${OI.se}<input id="otQ" placeholder="Tìm khách, điểm giao" value="${esc(ot.q)}" aria-label="Tìm khách, điểm giao"></label><span class="ppw"><button type="button" class="btn${lab ? ' act' : ''}" id="otFb" aria-haspopup="true" aria-expanded="${ot.pop === 'f'}">Lọc${lab ? ': ' + esc(lab) : ''} ▾</button>${ot.pop === 'f' ? `<span class="pp"><em>Bữa</em><span class="wmc">${MEALS.concat((d.listMealType || []).filter(m => !MEALS.some(x => x[0] === m.code)).map(m => [m.code, m.name || m.code])).map(x => `<button type="button" data-wm="${esc(x[0])}" class="${ot.meal === x[0] ? 'on' : ''}" aria-pressed="${ot.meal === x[0]}">${esc(x[1])}</button>`).join('')}</span><em>Tình trạng</em>${d.listFilter.filter(x => !x.code || x.pointCount || x.code === ot.filter).map(x => `<button type="button" data-wf="${esc(x.code)}" class="${ot.filter === x.code ? 'on' : ''}" aria-pressed="${ot.filter === x.code}">${esc(x.name)}<i>${N(x.pointCount)} điểm</i></button>`).join('')}</span>` : ''}</span><span class="gr"></span>${sg ? `<span class="rs wsg" title="Kế hoạch tuần tính cả số gợi ý của điểm chưa có đơn; bảng này chỉ gồm đơn đã có">Chưa gồm ${N(sg)} suất gợi ý của điểm chưa có đơn</span>` : ''}${ot.tab === 'kh' && d.listCustomer.length ? `<button type="button" class="lk" id="otAll">${shown ? 'Thu gọn tất cả' : 'Mở tất cả'}</button>` : ''}</div>
      <div class="wdc" role="group" aria-label="Chọn ngày">${D7.map(i => `<button type="button" data-wx="${i}" class="${ot.day === i ? 'on' : ''}" aria-pressed="${ot.day === i}" aria-label="${TW[i]} ${dm(d.listDay[i].date)}">${TW[i]}<b>${+U.day(d.listDay[i].date).slice(8)}</b></button>`).join('')}</div>
      <div class="wwr m${ot.day}">${any ? (ot.tab === 'kh' ? byCustomer(d, lab) : byDish(d)) : '<p class="em">Không có suất nào khớp.</p>'}</div>
      ${ot.tab === 'mon' && Number(d.noDishPortions) ? `<div class="wleg"><span class="wn">Chưa tính ${N(d.noDishPortions)} suất vì bữa chưa có món: ${esc(d.listNoDish.map(low).map(s => s.replace(/ (t\d|cn)$/i, m => m.toUpperCase())).join(', '))}</span></div>` : ''}${any && ot.tab === 'kh' ? '<div class="wleg"><span><b class="ot">Chữ cam</b>: khác thực đơn chính</span><span><b class="a">Số nghiêng xám</b>: chưa xác nhận</span><span>Bấm số để mở đơn ngày đó</span></div>' : ''}`;
    }
    box.innerHTML = `<section class="ls wks">${bar()}<div id="otMain">${main}</div></section>`;
    bind(box); K.pill(box, ot);
    if (d && ot.tab === 'kh' && d.listCustomer.length > ot.first) { const tb = box.querySelector('.wtb'); requestAnimationFrame(() => setTimeout(() => { if (tb && tb.isConnected) tb.insertAdjacentHTML('beforeend', d.listCustomer.slice(20).map(c => custRows(d, c)).join('')); })); }
    if (ot.kd) { ot.kd = 0; const b = box.querySelector('.ds .on'); if (b) b.focus({ preventScroll: true }); }
    else if (keep) { const n = keep.ds ? box.querySelector('.ds .on') : keep.id ? box.querySelector('#' + CSS.escape(keep.id)) : keep.wg ? box.querySelector(`[data-wg="${CSS.escape(keep.wg)}"]`) : null; if (n) { n.focus({ preventScroll: true }); if (n.tagName === 'INPUT') try { n.setSelectionRange(keep.a, keep.a); } catch (_) { } } }
    if (sy && Math.abs(window.scrollY - sy) > 1) window.scrollTo(0, sy);
  }
  const isTd = (d, i) => U.day(d.listDay[i].date) === U.day(d.now);
  const td = (d, i, h, c = '') => `<td data-wd="${i}" class="${c}${isTd(d, i) ? ' tdy' : ''}">${h}</td>`;
  const hdr = (d, a, two, tip) => `<colgroup><col class="${two ? 'c1' : 'c0'}">${two ? '<col class="c2">' : ''}${d.listDay.map(x => `<col class="cd${Number(x.quantity) || !x.noServe ? '' : ' cz'}">`).join('')}<col class="ct"></colgroup><thead><tr><th class="l" colspan="${two ? 2 : 1}"${tip ? ` title="${esc(tip)}"` : ''}>${a}</th>${d.listDay.map((x, i) => { const s = state(d, i); return `<th data-wd="${i}" class="${isTd(d, i) ? 'tdy' : ''}"><button type="button" data-wgo="${U.day(x.date)}" title="Mở ngày ${dm(x.date)}"><b>${TW[i]} ${dm(x.date)}</b><small class="${s[1]}">${s[0]}</small></button></th>`; }).join('')}<th class="wt">Cả tuần</th></tr></thead>`;
  const menuNm = m => m.mainName || m.name || 'Lựa chọn ' + m.optionNo;
  const wm = (m, v, all) => { const nd = !(m.listDish || []).length; return `<div class="wm${m.otherMenu ? ' ot' : ''}${nd ? ' nd' : ''}" title="${esc((m.name || 'Lựa chọn ' + m.optionNo) + ': ' + ((m.listDish || []).join(', ') || 'chưa có món') + ', ' + N(v) + ' suất' + (m.otherMenu ? '. Khác thực đơn chính' : ''))}">${nd ? 'Chưa có món' : esc(menuNm(m))}${all ? ` <b>${N(v)}</b>` : ''}</div>`; };
  function byCustomer(d, lab) {
    const mealN = m => esc(m.mealName || m.mealType);
    const total = d.listMeal.map((m, j) => `<tr class="tr0${j ? ' in' : ' st1'}">${j ? '' : `<td class="l pn" rowspan="${d.listMeal.length + 1}"><b>${lab || ot.q.trim() ? 'Tổng đang lọc' : 'Tổng cả tuần'}</b></td>`}<td class="l mb">${mealN(m)}</td>${m.listDay.map((x, i) => !Number(x.total) ? td(d, i, num(0)) : td(d, i, `<button type="button" class="wv" data-otc="${esc(m.mealType)}|${i}" title="Xem khách, điểm giao" aria-label="${mealN(m)} ${TW[i]}: ${N(x.total)} suất. Xem khách, điểm giao">${N(x.total)}</button>${(x.listMenu || []).map(y => wm(y, y.quantity, true)).join('')}${x.noDish && !(x.listMenu || []).some(y => !(y.listDish || []).length) ? `<div class="wn">Chưa có món${Number(x.noDishQuantity) ? ' ' + N(x.noDishQuantity) : ''}</div>` : ''}${Number(x.extraOrder) ? `<div class="wx">gồm ${N(x.extraOrder)} phát sinh</div>` : ''}`)).join('')}<td class="wt">${N(m.total)}</td></tr>`).join('');
    const sumDay = D7.map(i => d.listMeal.reduce((a, m) => a + Number(m.listDay[i].total || 0), 0));
    const pts = d.listCustomer.reduce((a, c) => a + c.listPoint.length, 0);
    const head = `<tbody>${total}<tr class="tr0 sumr"><td class="l mb" title="${N(d.listCustomer.length)} khách, ${N(pts)} điểm giao">Cộng</td>${sumDay.map((v, i) => td(d, i, `<b>${num(v)}</b>`)).join('')}<td class="wt"><b>${N(d.totalPortions)}</b></td></tr></tbody>`;
    return `<table class="wtb">${hdr(d, 'Khách hàng, điểm giao', 1)}${d.listMeal.length ? head : ''}${d.listCustomer.slice(0, ot.first).map(c => custRows(d, c)).join('')}</table>`;
  }
  function custRows(d, c) {
    const op = isOpen(c.customerId);
    return `<tbody><tr class="wg"><td class="l" colspan="2"><button type="button" class="gt" data-wg="${esc(c.customerId)}" aria-expanded="${op}">${OI.go}<div title="${esc(c.name || '')}"><b>${esc(c.name || '')}</b> <span>${N(c.listPoint.length)} điểm giao</span></div></button></td>${c.listDay.map((x, i) => td(d, i, x.noNumber && !Number(x.quantity) ? '<span class="wn">Chưa có số</span>' : `${x.pending ? '<span class="wap">Chờ duyệt</span>' : ''}<b${x.unconfirmed ? ' class="a" title="Có điểm chưa xác nhận"' : ''}>${num(x.quantity)}</b>${x.noNumber ? '<div class="wn">Có điểm chưa có số</div>' : ''}`)).join('')}<td class="wt"><b>${N(c.total)}</b></td></tr>${op ? c.listPoint.map(p => point(d, c, p)).join('') : ''}</tbody>`;
  }
  function point(d, c, p) {
    const loc = String(p.deliveryLocationId || ''), first = `<span class="pnn" title="${esc(p.name || '')}">${esc(p.name || '')}</span><small>${N(p.total)} suất</small>${p.unconfirmedDays ? `<small class="a">${N(p.unconfirmedDays)} ngày chưa xác nhận</small>` : ''}`;
    return p.listMeal.map((m, j) => `<tr class="${j ? 'in' : 'st1'}">${j ? '' : `<td class="l pn" rowspan="${p.listMeal.length}">${first}</td>`}<td class="l mb">${esc(m.mealName || m.mealType)}</td>${m.listCell.map((x, i) => {
      if (!x) return td(d, i, num(0));
      const open = (h, tip) => `<button type="button" class="wv${x.unconfirmed ? ' w' : ''}" data-pt="${U.day(d.listDay[i].date)}|${esc(loc)}" title="${tip}" aria-label="${esc(p.name || '')}, ${esc(m.mealName || '')} ${TW[i]}: ${h} suất. ${tip}">${h}</button>`;
      const ap = x.pending ? `<div class="wap">Chờ duyệt${x.pendingQuantity != null ? ' ' + N(x.pendingQuantity) : ''}</div>` : '';
      if (!Number(x.quantity)) return td(d, i, ap || (x.noNumber ? `<button type="button" class="wv wn" data-pt="${U.day(d.listDay[i].date)}|${esc(loc)}" title="Mở đơn ngày này">Chưa có số</button>` : num(0)));
      const full = ((d.listMeal.find(y => y.mealType === m.mealType) || { listDay: [] }).listDay[i] || {}).listMenu || [], ms = (x.listMenu || []).map(y => [full[y.index], y.quantity]).filter(y => y[0]);
      return td(d, i, open(N(x.quantity), (x.unconfirmed ? 'Chưa xác nhận. ' : '') + 'Mở đơn ngày này') + ms.map(([y, v]) => wm(y, v, ms.length > 1)).join('') + (x.noDish && !ms.some(([y]) => !(y.listDish || []).length) ? '<div class="wn">Chưa có món</div>' : '') + ap + (Number(x.extraOrder) ? `<div class="wx">${Number(x.extraOrder) === Number(x.quantity) ? 'Đơn phát sinh' : `gồm ${N(x.extraOrder)} phát sinh`}</div>` : ''));
    }).join('')}<td class="wt">${num(m.total)}</td></tr>`).join('');
  }
  function byDish(d) {
    if (!d.listDishGroup.length) return '<p class="em">Chưa có món nào để tính.</p>';
    return `<table class="wtb mon">${hdr(d, 'Món ăn', 0, 'Số phần món = số suất × số phần món của suất, sau đổi món, đổi menu đã duyệt. Cùng cách tính của kế hoạch sản xuất.')}${d.listDishGroup.map((g, k) => { const op = ot.printing || !ot.shut.has('#' + g.name);
      return `<tbody><tr class="wg"><td class="l"><button type="button" class="gt" data-wg="#${esc(g.name || '')}" aria-expanded="${op}">${OI.go}<div><b>${esc(g.name || 'Khác')}</b> <span>${N(g.listDish.length)} món</span></div></button></td>${D7.map(i => td(d, i, '')).join('')}<td></td></tr>${op ? g.listDish.map(x => `<tr class="st1"><td class="l">${esc(x.name || '')}</td>${x.listQuantity.map((v, i) => td(d, i, num(v))).join('')}<td class="wt"><b>${N(x.total)}</b></td></tr>`).join('') : ''}</tbody>`; }).join('')}</table>`;
  }
  function bind(box) {
    const g = s => box.querySelector(s), on = (s, fn) => box.querySelectorAll(s).forEach(b => b.onclick = e => { e.stopPropagation(); fn(b); });
    on('[data-w]', b => { ot.kd = 1; goWeek(b.dataset.w); }); on('[data-ww]', b => goWeek(U.addDays(ot.week, +b.dataset.ww)));
    g('.ds').onkeydown = e => { const k = { ArrowLeft: -7, ArrowRight: 7 }[e.key]; if (!k) return; e.preventDefault(); ot.kd = 1; goWeek(U.addDays(ot.week, k)); };
    g('#otDt').onclick = e => { e.stopPropagation(); ot.pop = ot.pop === 'w' ? '' : 'w'; draw(); const b = ot.el.querySelector('#otWkp button.sel, #otWkp button'); if (b) b.focus(); };
    if (g('#otWkp')) UI.weekPick(g('#otWkp'), { allowPast: true, thisWeek: true, start: ot.week, pick: ot.week, legend: '', onChange: p => { if (!p) return; ot.pop = ''; if (p === ot.week) return draw(); goWeek(p); const b = ot.el.querySelector('#otDt'); if (b) b.focus(); } });
    if (g('#otPlan')) g('#otPlan').onclick = () => APP.go('crm-order-week?week=' + ot.week);
    if (!g('#otQ')) return;
    on('[data-wt]', b => { ot.tab = b.dataset.wt; ot.pop = ''; setUrl(); draw(); const n = ot.el.querySelector(`[data-wt="${ot.tab}"]`); if (n) n.focus({ preventScroll: true }); });
    let tm; g('#otQ').oninput = e => { ot.q = e.target.value; clearTimeout(ot.tq); tm = ot.tq = setTimeout(refilter, 350); void tm; };
    g('#otFb').onclick = e => { e.stopPropagation(); ot.pop = ot.pop === 'f' ? '' : 'f'; draw(); };
    on('[data-wm]', b => { ot.meal = b.dataset.wm; refilter(); draw(); }); on('[data-wf]', b => { ot.filter = b.dataset.wf; ot.pop = ''; refilter(); draw(); const n = ot.el.querySelector('#otFb'); if (n) n.focus({ preventScroll: true }); });
    on('[data-wx]', b => { ot.day = +b.dataset.wx; draw(); const n = ot.el.querySelector(`[data-wx="${ot.day}"]`); if (n) n.focus({ preventScroll: true }); });
    g('.wwr').onclick = e => { const b = e.target.closest('[data-wg], [data-pt]'); if (!b) return; if (b.dataset.wg) toggle(b); else { const [k, loc] = b.dataset.pt.split('|'); location.hash = APP.href(`crm-order?date=${k}${loc ? '&at=' + loc : ''}`); } };
    const toggle = b => { const c = b.dataset.wg, s = c[0] === '#' || ot.all ? ot.shut : ot.open; s.has(c) ? s.delete(c) : s.add(c); draw(); };
    if (g('#otAll')) g('#otAll').onclick = () => { const sh = ot.data.listCustomer.some(c => isOpen(c.customerId)); ot.all = !sh; ot.open.clear(); ot.shut = new Set([...ot.shut].filter(x => x[0] === '#')); draw(); };
    on('[data-wgo]', b => { location.hash = APP.href('crm-order?date=' + b.dataset.wgo); });
    on('[data-otc]', b => { const [m, i] = b.dataset.otc.split('|'); cellDetail(m, +i); });
  }
  // Bấm số ở hàng tổng → khách / điểm giao / menu của ô (từ dữ liệu đang có – không gọi thêm API).
  function cellDetail(meal, i) {
    const d = ot.data, mm = d.listMeal.find(m => m.mealType === meal); if (!mm) return;
    const x = mm.listDay[i], day = U.day(x.date), rows = [];
    d.listCustomer.forEach(c => c.listPoint.forEach(p => p.listMeal.filter(m => m.mealType === meal).forEach(m => { const cl = m.listCell[i]; if (!cl || !Number(cl.quantity)) return;
      const ms = (cl.listMenu || []).map(y => [x.listMenu[y.index], y.quantity]).filter(y => y[0]), all = ms.length ? ms : [[null, cl.quantity]];
      all.forEach(([y, v], j) => { const nd = !y || !(y.listDish || []).length; rows.push(`<tr><td>${esc(c.name || '')} · ${esc(p.name || '')}${!j && cl.unconfirmed ? ' <span class="tag warn">Chưa xác nhận</span>' : ''}${!j && Number(cl.extraOrder) ? ` <span class="tag purple">${N(cl.extraOrder)} phát sinh</span>` : ''}</td><td>${nd ? '<span class="otw-bad">Chưa có món</span>' : `<span class="${y.otherMenu ? 'otw-nx' : ''}" title="${esc((y.listDish || []).join(', '))}">${esc((y.name && y.name !== menuNm(y) ? y.name + ': ' : '') + menuNm(y))}</span>`}</td><td class="num">${N(v)}</td></tr>`); }); })));
    UI.modal({ title: `${esc(mm.mealName || meal)} ${TW[i]} ${dm(day)} – ${N(x.total)} suất`, size: 'md',
      body: (x.noDish ? `<div class="notice danger mb">${U.icon('alert')}<div>Bữa này đã có suất nhưng thực đơn tuần chưa có món. Kinh doanh cần bổ sung món trước 18:00 hôm trước.</div></div>` : '')
        + `<div class="table-wrap"><table class="table dc-table otw-dl"><thead><tr><th>Khách hàng · điểm giao</th><th>Menu</th><th class="num">Suất</th></tr></thead><tbody>${rows.join('') || '<tr><td colspan="3" class="empty">Không có suất</td></tr>'}</tbody></table></div>`,
      foot: `<button class="btn" data-close>Đóng</button><button class="btn primary" id="otOpenDay">Mở chi tiết ngày</button>`,
      onMount: (m, close) => { m.querySelector('#otOpenDay').onclick = () => { close(); location.hash = APP.href('crm-order?date=' + day); }; } });
  }
  // In A3 ngang: mở đủ mọi khách rồi in, xong trả lại như cũ; khổ giấy chỉ đặt lúc in bảng tuần.
  function printWeek() {
    if (!ot.data) return K.toast('Bảng đang tải, thử lại sau giây lát');
    const st = document.createElement('style'); st.id = 'otwPage'; st.textContent = '@page{size:A3 landscape;margin:10mm}';
    document.head.appendChild(st); document.body.classList.add('otw-printing'); ot.printing = true; draw();
    let end = false; const done = () => { if (end) return; end = true; st.remove(); document.body.classList.remove('otw-printing'); window.removeEventListener('afterprint', done); ot.printing = false; draw(); };
    window.addEventListener('afterprint', done);
    window.print();
    setTimeout(done, 60000);
  }
})();

/* DKT-2 (D-177) – Đăng ký suất tuần theo khuôn màn Nguyên liệu, mô phỏng docs/frontend-handoff/assets/dang-ky-suat-tuan-v4/index.html:
 * tiêu đề + "?" + nhãn đếm ngược chốt tuần · 1 nút chính đổi theo bước (+ ⋯ tự động: tải phiếu gửi khách / khách gửi lại, về tuần sau) ·
 * khung bảng: tab việc (Chưa có số · Chưa gửi · Khách sửa số · Chờ khách · Đã xác nhận · Tất cả) → thanh công cụ một hàng (tìm không dấu → Tuần ‹ › → Khách hàng → Buổi → tổng suất)
 * → ma trận tuần (D-169: mỗi ô 1 số – xám nghiêng gợi ý, cam khác gợi ý, xanh đã xác nhận, ? khách mới; bấm số sửa tại ô – Order/SaveWeekTotals),
 * KHT-FIX-3 (D-232 g, h): bỏ ô tích – Gửi khách, Tải phiếu, Chép số tuần gần nhất chạy theo bộ lọc đang chọn, Xác nhận thay khách ở từng dòng; Đổi menu là nút hình ⇄;
 * bữa Sáng, Đêm mở khung chia suất theo lựa chọn (orderweek-split.js). Chân khung: chú giải + Mở tất cả / Thu gọn tất cả; không phân trang.
 * Bấm tên điểm giao → trang chi tiết (?loc=): ‹ Danh sách (giữ tab / lọc / tuần) · ‹ n / N › · tab Số theo menu + Lịch sử.
 * MENU-SET-3 (D-207 e, f): danh sách có nhãn "+n menu" / "Vượt FC" + lọc Menu; chi tiết: dòng Mặc định / Menu thêm theo bữa, "+ Thêm menu" chuyển suất từ Mặc định (tổng bữa không đổi), FC theo giá khách (chỉ cảnh báo).
 * DKT-2.2: lọc Buổi – GetWeekOverview trả thêm ListMealType + ô ListMeal (số đơn / gợi ý theo buổi); đang lọc thì ô / tổng tính theo buổi, ẩn điểm không có buổi đó, tạm khóa sửa tại ô (số cả ngày).
 * DKT-3 (D-211, bản 2 – anh duyệt 22/12): #/crm-order-week (không ?week / ?loc / ?tab) = DANH SÁCH các tuần (Order/GetWeeks – tab Tất cả · Đang lập · Đã chốt · Đã qua,
 *   tìm khách / điểm giao, Năm, Khách phụ trách; nút Lập tuần – chọn tuần như Thực đơn tuần, DKT-5); ?week= mở thẳng chi tiết tuần: ‹ Danh sách + ‹ n / N › (thay ô Tuần ‹ ›), dải 4 ô
 *   (Tổng suất · thành tiền / Lập / Cập nhật / Chốt), nút + thông báo theo trạng thái tuần; ma trận THEO BỮA (D-211 l): hàng điểm giao in đậm = tổng ngày chỉ xem,
 *   mỗi bữa một hàng (giá riêng) sửa đúng ô bữa × ngày (Order/SaveWeek.ListMealTotal), cột Thành tiền; ô đã qua giờ chốt ngày khóa → Đơn hàng theo ngày đúng ngày + điểm;
 *   đơn phát sinh hiện riêng "+n"; tuần đã qua chỉ xem + cột Đã giao / Chênh.
 * API: Order/GetWeeks · GetWeekOverview · SendWeek · SaveWeekTotals · ConfirmWeekPoints · ImportWeekSlips · ExportWeekSlip · GetWeek · SaveWeek · CopyPreviousWeek · GetCopyPreviousSets · CopyPreviousSets (TDM-7) · Common/GetHistory. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const MEAL_LABEL = { SANG: 'Sáng', TRUA: 'Trưa', TOI: 'Tối', DEM: 'Đêm' };
  const DOW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  const mondayOf = ymd => { const d = new Date(ymd + 'T00:00'); return U.addDays(ymd, -((d.getDay() + 6) % 7)); };
  const mealName = r => MEAL_LABEL[String(r.mealType || '').toUpperCase()] || r.mealName || r.mealType || '';
  const has = v => v !== null && v !== undefined;
  const ST_VI = { NONE: 'Chưa đăng ký', DRAFT: 'Nháp', SUBMITTED: 'Khách gửi – chờ xác nhận', CONFIRMED: 'Đã xác nhận', LOCKED: 'Đã chốt', NOCONTRACT: 'Ngoài hợp đồng', MIXED: 'Nhiều trạng thái' };
  // DKT-1.4: trạng thái xác nhận của điểm giao (máy chủ trả ConfirmState) → chấm màu.
  const CF_DOT = { CONFIRMED: '#7FA43A', EDIT: '#E8833A', WAIT: '#C9CFC6', UNSENT: '#E24B4A', NEW: '#E24B4A', NONE: '#C9CFC6' };
  // DKT-2.1 (D-177 b): tab = việc cần xử lý (thay hàng chip + dòng tiến độ 4 bước); [mã, nhãn, điều kiện, tô cam khi > 0]. "Chưa có số" chỉ hiện khi có.
  const TABS = [['NEED', 'Chưa có số', s => s === 'NEW', 1], ['UNSENT', 'Chưa gửi', s => s === 'UNSENT', 1], ['EDIT', 'Khách sửa số', s => s === 'EDIT', 1],
    ['WAIT', 'Chờ khách', s => s === 'WAIT', 0], ['CONFIRMED', 'Đã xác nhận', s => s === 'CONFIRMED', 0], ['all', 'Tất cả', () => true, 0]];
  // Tham số mở tab từ thẻ việc / bot (?tab=): nhận cả mã cũ của chip (new / unsent / edit / wait / ok).
  const TAB_ALIAS = { NL: 'NL', NEW: 'NEED', NEED: 'NEED', UNSENT: 'UNSENT', EDIT: 'EDIT', WAIT: 'WAIT', OK: 'CONFIRMED', CONFIRMED: 'CONFIRMED', ALL: 'all' };
  const tabOf = k => TABS.find(t => t[0] === k) || TABS[TABS.length - 1];
  const CH_VI = { ZALO: 'Zalo', EXCEL: 'phiếu Excel', PHONE: 'điện thoại', EMAIL: 'email', SYSTEM: 'hệ thống' };
  // Trạng thái màn giữ khi vẽ lại (Store tải bảng xong gọi APP.refresh) và khi đi danh sách ⇄ chi tiết.
  const st = { week: '', tab: 'all', ov: null, ovKey: '', closed: new Set(), init: '', q: '', cus: new Set(), meal: new Set(), mf: new Set(), det: null, dtab: 'num', data: null, dataKey: '', qty: {}, dirty: false, collapsed: new Set(), hist: null, histKey: '' };
  const cellKey = (ri, di) => ri + '|' + di;
  // KD-1.4 (D-165 i, ①②): mốc chốt lịch tuần (chỉ nhãn – không khóa sửa) + yêu cầu sửa sau chốt đang chờ duyệt.
  const DOW_FULL = ['Chủ nhật', 'Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7'];
  const lockText = at => { const d = new Date(at); return U.time(at) + ' ' + DOW_FULL[d.getDay()] + ' ' + U.date(at).slice(0, 5); };
  const lockShort = at => { const d = new Date(at); return U.time(at) + ' ' + DOW[(d.getDay() + 6) % 7]; };
  const left = at => { const ms = new Date(at) - new Date(); if (!(ms > 0)) return ''; const h = Math.floor(ms / 36e5), dd = Math.floor(h / 24); return dd ? `${dd} ngày ${h % 24} giờ` : h ? `${h} giờ ${Math.floor(ms / 6e4) % 60} phút` : `${Math.max(1, Math.floor(ms / 6e4))} phút`; };
  const pendTip = x => has(x.pendingQuantity) ? `Đã chốt · chờ Trưởng phòng KD / COO duyệt ${U.num(x.quantity != null ? x.quantity : x.totalQuantity)} → ${U.num(x.pendingQuantity)}${x.pendingDueAt ? ', hạn ' + U.time(x.pendingDueAt) + ' ' + U.date(x.pendingDueAt).slice(0, 5) : ''}${x.pendingRequestNo ? ' (' + x.pendingRequestNo + ')' : ''}` : '';
  const nextMonday = () => U.addDays(mondayOf(Store.ctx.date), 7);
  // DKT-2.2: ô theo buổi đang lọc – số đơn = Σ dòng đơn các buổi chọn (có đơn mà không có buổi đó = 0), gợi ý = Σ dự báo các buổi chọn; gọi lại cho kết quả như cũ.
  // DKT-3.1b (D-211 l): lọc Bữa chỉ ẩn / hiện hàng bữa và tính tổng theo bữa đã chọn – vẫn sửa được tại ô.
  const mealOn = () => !st.det && st.meal.size > 0;
  const points = () => st.ov ? st.ov.listCustomer.flatMap(c => c.listPoint.map(p => Object.assign({ customerId: c.customerId, customerName: c.customerName, customerCode: c.customerCode }, p))) : [];
  const mealsOf = p => (p.listMealRow || []).filter(r => !mealOn() || st.meal.has(String(r.mealType || '').toUpperCase()));
  const mShown = (p, r, di) => { const c = p.listCell[di], m = r.listCell[di]; return !c || c.status === 'NOCONTRACT' ? 0 : has(m.quantity) ? Number(m.quantity) : has(m.forecast) ? Number(m.forecast) : 0; };
  const daySum = (p, di) => (p.listMealRow || []).length ? mealsOf(p).reduce((a, r) => a + mShown(p, r, di), 0) : shown(p.listCell[di]);
  const ptAmount = p => !mealOn() ? Number(p.amount) || 0 : mealsOf(p).reduce((a, r) => a + (Number(r.amount) || 0), 0);
  const hasMeal = p => !mealOn() || mealsOf(p).length > 0;
  const dm = v => v ? U.date(v).slice(0, 5) : '';
  // Số hiện trên ô: số đơn, chưa có đơn thì số gợi ý (ngoài hợp đồng = 0) – dùng cho cột Cả tuần / tổng (D-169: khách im lặng → số gợi ý thành số đơn).
  const shown = c => c.status === 'NOCONTRACT' ? 0 : has(c.quantity) ? Number(c.quantity) : has(c.forecast) ? Number(c.forecast) : 0;
  const ptTotal = p => p.listCell.reduce((a, _, di) => a + daySum(p, di), 0);
  const rawTotal = p => p.listCell.reduce((a, c) => a + shown(c), 0);
  const stamp = v => v ? U.time(v) + ' ' + dm(v) : '';
  const weekText = () => `${dm(st.week)} – ${U.date(U.addDays(st.week, 6))}`;
  // Lọc chung (tìm không dấu + khách hàng); skipTab: dùng để đếm số trên tab.
  const passQ = p => { const t = U.foldToks(st.q); if (!t.length) return true; const s = U.fold([p.customerName, p.customerCode, p.locationName, p.locationCode].join(' ')); return t.every(x => s.includes(x)); };
  // MENU-SET-3: lọc Menu (OR): EXTRA = có menu thêm · FC = có ô vượt FC theo giá khách.
  const passMf = p => !st.mf.size || (st.mf.has('EXTRA') && p.extraSets > 0) || (st.mf.has('FC') && p.fcOverCells > 0);
  const pass = (p, skipTab) => (skipTab || tabOf(st.tab)[2](p.confirmState)) && (!st.cus.size || st.cus.has(p.customerId)) && hasMeal(p) && passMf(p) && passQ(p);
  const visible = () => points().filter(p => pass(p));
  // DKT-3.1 (D-211 g ②): tuần đã qua – máy chủ chặn mọi lệnh ghi; giao diện chỉ xem.
  const canEditOf = f => Store.perm(f.id).edit !== false && !(st.ov && st.ov.editable === false);
  const WK_ST = { NEW: ['Chưa bắt đầu', 'blue'], MAKING: ['Đang lập', 'orange'], CLOSED: ['Đã chốt', 'green'], PAST: ['Đã qua', ''] };
  const wkTag = (s, name) => UI.tag((WK_ST[s] || [name || ''])[0], (WK_ST[s] || [])[1]);
  const isoWeek = ymd => { const d = new Date(ymd + 'T00:00'); d.setDate(d.getDate() + 3 - ((d.getDay() + 6) % 7)); const y = new Date(d.getFullYear(), 0, 4); return 1 + Math.round(((d - y) / 864e5 - 3 + ((y.getDay() + 6) % 7)) / 7); };
  const rangeText = m => `${dm(m)} – ${U.date(U.addDays(m, 6))}`;
  const openPoint = p => { location.hash = APP.href(`crm-order-week?week=${st.week}&loc=${p.deliveryLocationId}`); };
  const backToList = () => { location.hash = APP.href('crm-order-week?week=' + st.week); };

  // ================================================================ DKT-3.2 (D-211 a, b, c, h): danh sách các tuần
  // Tải mọi tuần một lần (Order/GetWeeks – đếm bằng chính GetWeekOverview) rồi lọc / tìm tại chỗ bằng bảng chung (list2): tab Tất cả · Đang lập (gồm Chưa bắt đầu) · Đã chốt · Đã qua,
  // tìm khách / điểm giao / số tuần / ngày (cột Khớp tìm), lọc Năm; "Khách phụ trách" (Customer.UserAssignId – tải lại từ máy chủ); nhớ trang khi quay lại.
  const lw = { data: null, busy: false, q: '', owner: undefined, key: '' };
  const wkName = r => `Tuần ${r.weekNo} · ${rangeText(r.Id)}`;
  // Điểm giao của tuần dùng để tìm: điểm có số trong tuần (tuần Chưa bắt đầu: mọi điểm còn hợp đồng – chưa ai lưu số).
  const wkPts = r => (r.listPoint || []).filter(p => r.weekState === 'NEW' || Number(p.total) > 0);
  const matchOf = (r, q) => {
    const toks = U.foldToks(q || ''); if (!toks.length) return '';
    const hit = wkPts(r).filter(p => toks.every(t => U.fold([p.customerName, p.customerCode, p.locationName].join(' ')).includes(t)));
    if (!hit.length) return '';
    const cus = [...new Set(hit.map(p => p.customerName || p.customerCode || ''))];
    return `${cus.length === 1 ? cus[0] : cus.length + ' khách'} · ${hit.length} điểm giao · ${U.num(hit.reduce((a, p) => a + (Number(p.total) || 0), 0))} suất`;
  };
  const MATCH_COL = { k: 'match', label: 'Khớp tìm', nosort: true, text: () => '', render: r => { const m = matchOf(r, lw.q); return m ? `<span class="small">${esc(m)}</span>` : '<span class="muted small">–</span>'; } };
  const pbar = r => {
    const n = Math.max(1, r.pointCount), seg = [[r.confirmedPoints, 'var(--green)'], [r.waitPoints, '#4C83B6'], [r.editPoints + r.unsentPoints, 'var(--orange)'], [r.newPoints, 'var(--red)']];
    return `<span class="ow5-pb" aria-hidden="true">${seg.map(([v, c]) => v ? `<i style="width:${v / n * 100}%;background:${c}"></i>` : '').join('')}</span>`;
  };
  const todoTags = r => {
    if (r.weekState === 'NEW') return r.pointCount ? UI.tag(r.newPoints === r.pointCount ? 'Chưa có số gợi ý' : 'Có số gợi ý', 'blue') : '';
    if (r.weekState === 'MAKING') return [r.newPoints && UI.tag(r.newPoints + ' chưa có số', 'red'), r.unsentPoints && UI.tag(r.unsentPoints + ' chưa gửi', 'orange'), r.editPoints && UI.tag(r.editPoints + ' khách sửa', 'orange'), r.waitPoints && UI.tag(r.waitPoints + ' chờ khách', 'blue')].filter(Boolean).join(' ');
    if (r.weekState === 'CLOSED') return r.pendingChangeCount ? UI.tag(r.pendingChangeCount + ' sửa sau chốt chờ duyệt', 'orange') : '';
    return has(r.deliveredTotal) ? `<span class="small muted">Đã giao ${U.num(r.deliveredTotal)}</span>` : '';
  };
  const cutOf = r => r.closedAt ? [stamp(r.closedAt), r.autoConfirmed ? 'tự xác nhận ' + r.autoConfirmed + ' điểm' : 'đã chốt'] : r.weekLockAt ? [lockShort(r.weekLockAt) + ' ' + dm(r.weekLockAt), left(r.weekLockAt) ? 'còn ' + left(r.weekLockAt) : ''] : ['–', ''];
  const whoOf = (nm, sys, at, none) => sys ? 'Hệ thống' : nm ? String(nm).replace(/\s*\([^)]*\)\s*$/, '') : at ? 'Hệ thống' : none;
  // PERF-1: nhịp 1 lấy FIRST tuần mới nhất (đúng thứ tự mặc định của bảng – cập nhật gần nhất trước, DKT-4) để hiện ngay; nhịp 2 lấy đủ ở nền rồi vẽ lại bảng tại chỗ
  // (giữ tab / ô tìm / trang). Lần đầu gửi Mine=true – máy chủ áp luôn "Khách tôi phụ trách" (không tải mọi khách rồi gọi lại). Quay lại danh sách: hiện dữ liệu lần trước, làm mới ở nền.
  const FIRST = 10; // = số dòng mỗi trang của bảng (pageSize 10)
  const prepWeeks = data => { (data.listData || []).forEach(r => { r.Id = U.day(r.weekStart); }); return data; };
  const getWeeks = (size, mine) => Store.query('Order/GetWeeks', { PageSize: size, OwnerId: lw.owner || null, Mine: mine ? true : null, BranchId: Store.ctx.branch });
  const weekKey = () => (lw.owner || '') + '|' + (Store.ctx.branch || '');
  function loadWeeks() {
    const mine = lw.owner === undefined, key = weekKey();
    if (lw.data && lw.key === key) return Promise.resolve(lw.data);
    lw.key = key; lw.partial = false; lw.loadingAll = false;
    return getWeeks(FIRST, mine).then(x => {
      if (lw.key !== key) return null;
      if (!x.ok || !x.data) { UI.toast(esc(x.message || 'Không tải được danh sách tuần'), 'err'); return null; }
      if (mine) { lw.owner = x.data.meIsOwner ? x.data.meId : ''; lw.key = weekKey(); }
      lw.data = prepWeeks(x.data); lw.stale = false;
      lw.partial = (x.data.listData || []).length < (x.data.totalRecords || 0);
      if (lw.partial) refreshWeeks();
      return lw.data;
    });
  }
  // Tải đủ ở nền (sau nhịp 1, hoặc làm mới khi quay lại) → thay dữ liệu TẠI CHỖ (bảng đọc lw.data qua hàm) rồi vẽ lại.
  function refreshWeeks() {
    const key = lw.key; lw.loadingAll = true; if (lw.onMore) lw.onMore();
    return getWeeks(500, false).then(x => {
      if (lw.key !== key || !lw.data) return;
      lw.loadingAll = false;
      if (!x.ok || !x.data) { if (lw.onMore) lw.onMore(); return; }
      const keep = lw.data; Object.keys(keep).forEach(k => delete keep[k]); Object.assign(keep, prepWeeks(x.data));
      lw.partial = false; lw.stale = false; if (lw.onFull) lw.onFull();
    });
  }
  const openWeek = id => { if (APP.D360 && APP.D360.rememberList) APP.D360.rememberList(id); location.hash = APP.href('crm-order-week?week=' + id); };
  function weekList(el, f) {
    const perm = Store.perm(f.id), canEdit = perm.edit !== false, d = lw.data, next = d ? U.day(d.nextWeek) : nextMonday();
    // DKT-5: một nút “Lập tuần” mở hộp chọn tuần (như Thực đơn tuần › Lập thực đơn) – thay “Làm tuần sau (dd/MM)” + “Lập tuần khác”.
    const acts = canEdit ? `<button class="btn primary" id="owlNew">${I('plus')} Lập tuần</button>` : `<button class="btn" id="owlNext">Xem tuần sau</button>`;
    el.innerHTML = APP.header(f, acts, { noNote: true, noSub: true }) + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="owlMore"></div><div id="owlBody">' + UI.listLoading('Đang tải danh sách tuần…') + '</div></div>';
    if (el.querySelector('#owlNext')) el.querySelector('#owlNext').onclick = () => openWeek(next);
    if (el.querySelector('#owlNew')) el.querySelector('#owlNew').onclick = () => newWeekDialog();
    const nr = d && (d.listData || []).find(r => r.Id === next), h1 = el.querySelector('.page-heading h1');
    if (h1 && nr && nr.weekLockAt && left(nr.weekLockAt)) h1.insertAdjacentHTML('beforeend', `<span class="ow4-cut"><span class="ow3-tag">Chốt tuần sau: còn ${esc(left(nr.weekLockAt))}</span></span>`);
    if (!d) { if (!lw.busy) { lw.busy = true; loadWeeks().then(x => { lw.busy = false; if (x && el.isConnected && APP.current === 'crm-order-week' && st.inList) weekList(el, f); }); } return; }
    const body = el.querySelector('#owlBody');
    const yearsOf = () => [...new Set((d.listData || []).flatMap(r => [r.Id.slice(0, 4), U.addDays(r.Id, 6).slice(0, 4)]))].sort().reverse();
    const years = yearsOf();
    const owners = d.listOwner || [], mine = d.meIsOwner;
    const ownerSel = `<select class="select ow5-own" id="owlOwner" aria-label="Khách phụ trách"><option value="">Mọi khách</option>${mine ? `<option value="${esc(d.meId)}" ${lw.owner === d.meId ? 'selected' : ''}>Khách tôi phụ trách</option>` : ''}${owners.filter(o => o.id !== d.meId).map(o => `<option value="${esc(o.id)}" ${lw.owner === o.id ? 'selected' : ''}>KD: ${esc(o.name || '')}</option>`).join('')}</select>`;
    const cols = [
      { k: 'wk', label: 'Tuần', text: r => wkName(r), sortv: r => r.Id, render: r => `<span class="dl-nm">Tuần ${r.weekNo}</span> ${r.isCurrent ? UI.tag('Tuần này', 'green') : r.isNext ? UI.tag('Tuần sau', 'blue') : ''}<div class="muted small">${esc(rangeText(r.Id))}</div>` },
      { k: 'st', label: 'Trạng thái', text: r => (WK_ST[r.weekState] || [r.weekStateName])[0], sortv: r => ['NEW', 'MAKING', 'CLOSED', 'PAST'].indexOf(r.weekState), render: r => wkTag(r.weekState, r.weekStateName) },
      { k: 'pt', label: 'Điểm giao', text: () => '', sortv: r => r.pointCount ? r.confirmedPoints / r.pointCount : 0, render: r => `<div class="ow5-pbw">${pbar(r)}<span class="small">${r.weekState === 'NEW' ? 'Chưa có điểm nào lưu số' : `<b>${U.num(r.confirmedPoints)}</b> / ${U.num(r.pointCount)} đã xác nhận`}</span></div>` },
      { k: 'tot', label: 'Tổng suất', num: true, text: () => '', sortv: r => r.totalWeek, render: r => r.weekState === 'NEW' && !r.totalWeek ? '<span class="muted small">Chưa lưu số</span>' : `<b>${U.num(r.totalWeek)}</b><div class="small muted">${U.moneyShort(r.weekAmount)}</div>${r.changePct != null ? `<div class="small ${r.changePct < 0 ? 'bad' : ''}">${r.changePct > 0 ? '+' : ''}${U.num(r.changePct, 1)}% so tuần trước</div>` : ''}${r.extraTotal ? `<div class="small muted">+${U.num(r.extraTotal)} phát sinh</div>` : ''}` },
      { k: 'todo', label: 'Còn việc', nosort: true, text: () => '', render: r => todoTags(r) || '<span class="muted small">–</span>' },
      { k: 'upd', label: 'Cập nhật gần nhất · Lập', text: r => [r.updatedByName, r.createdByName].join(' '), sortv: r => r.updatedAt ? new Date(r.updatedAt).getTime() : Infinity, render: r => r.updatedAt || r.createdAt ? `<span class="small"><b>${esc(whoOf(r.updatedByName, false, r.updatedAt, '–'))}</b> · ${esc(stamp(r.updatedAt))}${r.editorCount > 1 ? ' · ' + r.editorCount + ' người' : ''}</span><div class="small muted">Lập: ${esc(whoOf(r.createdByName, r.createdBySystem, r.createdAt, '–'))} · ${esc(stamp(r.createdAt))}</div>` : '<span class="muted small">Chưa lưu số</span>' },
      { k: 'cut', label: 'Chốt tuần', text: () => '', sortv: r => r.closedAt || r.weekLockAt || '', render: r => { const [a, b] = cutOf(r); return `<span class="small"><b>${esc(a)}</b></span>${b ? `<div class="small muted">${esc(b)}</div>` : ''}`; } },
    ];
    if (lw.q.trim()) cols.push(MATCH_COL);
    // PERF-1: đang tải dở (nhịp 1) và chưa tìm → số trên tab lấy số đếm của máy chủ (không đếm theo phần đã tải).
    const srv = c => () => (lw.partial && lw.data === d && !lw.q.trim() && d[c] != null ? d[c] : null);
    const tabs = [{ k: 'all', label: 'Tất cả', pred: () => true, total: srv('countAll') },
      { k: 'making', label: 'Đang lập', pred: r => r.weekState === 'NEW' || r.weekState === 'MAKING', warn: true, total: srv('countMaking') },
      { k: 'closed', label: 'Đã chốt', pred: r => r.weekState === 'CLOSED', total: srv('countClosed') },
      { k: 'past', label: 'Đã qua', pred: r => r.weekState === 'PAST', total: srv('countPast') }];
    const canRecon = Store.perm('crm-reconciliation').access !== false;
    // DKT-4 (D-211 p): mặc định tuần cập nhật gần nhất trước; cùng giờ cập nhật giữ thứ tự máy chủ (lập gần nhất trước); tuần chưa lưu số đứng đầu.
    const tbl = UI.table(body, {
      rows: () => d.listData || [], navKey: 'crm-order-week', sort: 'upd', dir: -1, pageSize: 10,
      list2: { item: 'tuần', unit: 'tuần', placeholder: 'Tìm khách, điểm giao, số tuần…', tabsEl: el.querySelector('[data-dltabs]'), tabs, pre: ownerSel,
        filters: [{ k: 'yr', label: 'Năm', get: r => [r.Id.slice(0, 4), U.addDays(r.Id, 6).slice(0, 4)], order: years }],
        searchText: r => [wkName(r), 'tuần ' + r.weekNo, dm(r.Id), U.date(r.Id)].concat(wkPts(r).flatMap(p => [p.customerName, p.customerCode, p.locationName])).join(' ') },
      cols,
      actions: r => `<button type="button" class="btn sm icon" data-owla="open|${r.Id}" title="Mở tuần" aria-label="Mở tuần ${esc(dm(r.Id))}">${I('eye')}</button>`
        + (canRecon && (r.isPast || r.isCurrent) ? `<button type="button" class="btn sm icon" data-owla="recon|${r.Id}" title="Đối soát suất ăn" aria-label="Đối soát suất ăn tuần ${esc(dm(r.Id))}">${I('check')}</button>` : ''),
      onRow: id => openWeek(id),
      after: tb => tb.querySelectorAll('[data-owla]').forEach(b => b.onclick = e => {
        e.stopPropagation(); const [a, id] = b.dataset.owla.split('|');
        if (a === 'open') return openWeek(id);
        if (a === 'recon') return APP.go('crm-reconciliation?end=' + U.addDays(id, 6));
      }),
    });
    // PERF-1: dòng "đang tải thêm / đang cập nhật" + vẽ lại khi nhịp 2 về (chỉ khi vẫn đang ở danh sách này).
    const moreEl = el.querySelector('#owlMore');
    const showMore = () => { if (!moreEl || !moreEl.isConnected) return; const left = (d.totalRecords || 0) - (d.listData || []).length; moreEl.innerHTML = lw.partial && left > 0 ? UI.listMore('Đang tải thêm ' + left + ' tuần nữa…') : lw.loadingAll ? UI.listMore('Đang cập nhật số mới nhất…') : ''; };
    lw.onMore = showMore;
    lw.onFull = () => { if (!el.isConnected || APP.current !== 'crm-order-week' || !st.inList || lw.data !== d) return; years.splice(0, years.length, ...yearsOf()); tbl.render(); showMore(); };
    showMore();
    if (lw.stale && !lw.loadingAll) refreshWeeks();
    // Khách phụ trách: tải lại từ máy chủ (đếm theo khách của người đó). Cột Khớp tìm chỉ hiện khi đang tìm (bắt ô tìm trước khi bảng vẽ lại).
    if (!body._owl) {
      body._owl = true;
      body.addEventListener('change', e => { if (e.target.id !== 'owlOwner') return; lw.owner = e.target.value; lw.data = null; weekList(el, f); });
      body.addEventListener('input', e => {
        if (!e.target.matches('[data-q]')) return;
        const had = !!lw.q.trim(); lw.q = e.target.value; const has2 = !!lw.q.trim();
        if (had !== has2) { if (has2) cols.push(MATCH_COL); else cols.splice(cols.indexOf(MATCH_COL), 1); }
      }, true);
      body.addEventListener('click', e => { if (e.target.closest('[data-qx], [data-clrall]')) { lw.q = ''; const i = cols.indexOf(MATCH_COL); if (i >= 0) cols.splice(i, 1); } }, true);
    }
  }
  // DKT-3.2 (D-211 h, g ⑤): "Lập tuần" – chỉ mở chi tiết tuần (Chưa bắt đầu: số gợi ý theo khách × điểm giao × bữa); không ghi gì cho tới khi sửa số / gửi khách.
  // DKT-5: chọn tuần giống Thực đơn tuần › Lập thực đơn (UI.weekPick – năm ‹ › + tháng / Cả năm + ô tuần ISO; tuần đã qua khóa; tuần đã có trên danh sách nền xanh, bấm → mở).
  function newWeekDialog() {
    const rows = () => (lw.data && lw.data.listData) || [];
    UI.modal({ title: 'Lập tuần', size: 'md',
      body: `<div class="small muted mb">Chọn tuần cần lập – tuần đã có trên danh sách (nền xanh) bấm là mở; tuần chưa có số mở ở trạng thái <b>Chưa bắt đầu</b>, số gợi ý theo từng khách × điểm giao × bữa (dự báo đã công bố; điểm chưa có gợi ý dùng <b>Chép số tuần gần nhất</b> trong chi tiết điểm giao).</div>
        <h4 class="mwc-h">Chọn tuần</h4><div id="owlPick"></div>
        <div class="notice info mt">${I('help')}<div>Chưa lưu gì cho tới khi sửa số hoặc gửi khách – mở xem rồi đóng không tạo dữ liệu.</div></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="owlGo" disabled>Chọn tuần trước</button>',
      onMount: (m, close) => {
        const go = m.querySelector('#owlGo');
        const pk = UI.weekPick(m.querySelector('#owlPick'), { legend: 'Tuần đã qua bị khóa · nền xanh: đã có trên danh sách',
          info: w => { const r = rows().find(x => x.Id === w); return r ? (WK_ST[r.weekState] || [r.weekStateName || ''])[0] : null; },
          onChange: p => { go.disabled = !p; go.textContent = p ? 'Mở tuần ' + dm(p) : 'Chọn tuần trước'; },
          onHas: w => { close(); openWeek(w); } });
        go.onclick = () => { if (!pk.pick) return; close(); openWeek(pk.pick); };
        if (!lw.data) loadWeeks().then(() => { if (m.isConnected) pk.paint(); });
      } });
  }

  APP.register('crm-order-week', (el, f, params) => {
    params = params || {};
    if (!Store.isLive) { el.innerHTML = APP.header(f, '', { noNote: true }) + `<div class="notice gap">${I('alert')}<div>Màn đăng ký suất tuần dùng dữ liệu API – chuyển sang chế độ API để nhập.</div></div>`; return; }
    // DKT-3.2 (D-211 a, d): không ?week / ?loc / ?tab → danh sách các tuần (tải mới mỗi lần vào – số đã đổi ở chi tiết).
    if (!params.week && !params.loc && !params.tab) { st.inList = true; if (lw.data && lw.key !== weekKey()) lw.data = null; else lw.stale = !!lw.data; return weekList(el, f); } // PERF-1: giữ danh sách lần trước, làm mới ở nền
    st.inList = false;
    // Tham số (?week= ?tab= từ thẻ việc / Đơn hàng theo ngày) áp 1 lần cho mỗi link; ?loc= = trang chi tiết điểm giao (kể cả link cũ tới tab "Nhập số theo điểm giao").
    const pk = (params.week || '') + '|' + (params.tab || '');
    if (pk !== '|' && pk !== st.lastParam) {
      st.lastParam = pk;
      if (params.week && params.week !== st.week) { st.week = params.week; st.ov = null; st.data = null; st.dataKey = ''; }
      if (params.tab) st.tab = TAB_ALIAS[String(params.tab).toUpperCase()] || 'all';
    }
    if (!st.week) st.week = nextMonday();
    const det = params.loc || null;
    if (det !== st.det) { st.det = det; st.dtab = 'num'; st.dataKey = ''; st.hist = null; st.histKey = ''; st.dirty = false; window.scrollTo(0, 0); }
    if (st.det) { detailPage(el, f); loadOv(el, f, false); return; }
    weekView(el, f);
  });
  // DKT-3.2 (D-211 e): chi tiết tuần – nút đầu trang theo trạng thái tuần (vẽ lại khi trạng thái tải về khác lần vẽ trước).
  function weekView(el, f) {
    const perm = Store.perm(f.id), canEdit = perm.edit !== false;
    const ws = st.ov && U.day(st.ov.weekStart) === st.week ? st.ov.weekState || 'MAKING' : 'MAKING';
    st.hdrState = ws;
    const btnMain = '<button class="btn primary" id="owMain">…</button>', btnDay = '<button class="btn" id="owDay">' + I('calendar') + ' Đơn hàng theo ngày</button>';
    const btnWk = `<button class="btn" id="owWeekOrd" title="Mở Đơn hàng theo ngày, chế độ Tuần, đúng tuần đang xem">${I("calendar")} Đơn hàng cả tuần</button>`;
    const btnSend = `<button class="btn" id="owSend">${I('export')} Tải phiếu gửi khách</button>`, btnUp = `<button class="btn" id="owUp">${I('upload')} Tải phiếu khách gửi lại</button>`;
    // KHT-FIX-3 (YCD dòng 16): chép số tuần gần nhất cho mọi điểm giao đang lọc – chỉ ngày chưa có đơn.
    const btnCopy = canEdit ? `<button class="btn" id="owCopyAll">${I('history')} Chép số tuần gần nhất</button>` : '';
    const btns = ws === 'PAST' ? `<button class="btn" id="owRecon">${I('check')} Đối soát suất ăn tuần này</button>` + btnWk + btnDay
      : ws === 'CLOSED' ? btnMain + btnWk + btnDay + btnSend + btnUp : btnMain + btnWk + btnSend + btnUp + btnCopy;
    // KHT-FIX-1 (D-228 p, s): nhúng trong Kế hoạch tuần → tiêu đề, tuần, trạng thái, hạn ở hàng đầu của Kế hoạch tuần; ô chỉ số thành một dòng chữ cùng hàng tab;
    // nhúng ở bước 4 (chỉ tab Nguyên liệu) → không thanh tab, không nút riêng.
    const E = f.embed;
    el.innerHTML = APP.header(f, E && E.tab ? '' : btns, E ? { noNote: true, noSub: true } : { noNote: true, noSub: true, title: `Tuần ${isoWeek(st.week)} · ${rangeText(st.week)}` }) + (E ? `
      <div id="owMk"></div><div id="owNote"></div><div id="owGap"></div>
      <input type="file" id="owFiles" accept=".xlsx,.xlsm" multiple hidden>
      <div class="card panel dl-card dl-in ow4-card">${E.tab ? '' : '<div class="mws-trow"><div class="tabs dl-tabs" id="owTabs" role="tablist"></div><div class="mws-meta small" id="owMeta"></div></div>'}<div id="owBody"></div></div>` : `
      <div class="ow5-top" id="owTop"></div><div id="owBand"></div><div id="owMk"></div><div id="owNote"></div><div id="owGap"></div>
      <input type="file" id="owFiles" accept=".xlsx,.xlsm" multiple hidden>
      <div class="card panel dl-card dl-in ow4-card"><div class="tabs dl-tabs" id="owTabs" role="tablist"></div><div id="owBody"></div></div>`);
    const h1 = el.querySelector('.page-heading h1'); if (h1 && !E) h1.insertAdjacentHTML('beforeend', '<span id="owSt"></span><span id="owCut" class="ow4-cut"></span>');
    const g = s => el.querySelector(s);
    if (g('#owMain')) g('#owMain').onclick = () => mainAct(el, f);
    if (g('#owDay')) g('#owDay').onclick = () => APP.go('crm-order?date=' + (Store.ctx.date >= st.week && Store.ctx.date <= U.addDays(st.week, 6) ? Store.ctx.date : st.week));
    if (g('#owWeekOrd')) g('#owWeekOrd').onclick = () => APP.go('crm-order?mode=week&week=' + st.week);
    if (g('#owCopyAll')) g('#owCopyAll').onclick = () => copyAll(el, f);
    if (g('#owRecon')) g('#owRecon').onclick = () => APP.go('crm-reconciliation?end=' + U.addDays(st.week, 6));
    if (!g('#owSend')) { draw(el, f); loadOv(el, f, false); return; }
    // Tải phiếu gửi khách (khách không dùng Zalo): chọn từng điểm giao, mỗi tệp tên theo khách · điểm giao · tuần (máy chủ đặt).
    g('#owSend').onclick = () => {
      const all = visible(), some = all.length < points().length;
      if (!all.length) return UI.toast(points().length ? 'Không có điểm giao nào khớp bộ lọc đang chọn' : 'Tuần này chưa có điểm giao nào cần đăng ký', 'ok');
      const todo = p => some || p.confirmState === 'UNSENT' || p.confirmState === 'NEW' || p.confirmState === 'WAIT';
      UI.modal({ title: 'Tải phiếu gửi khách', size: 'sm',
        body: `<div class="small muted mb">Chọn điểm giao cần tải phiếu (mỗi điểm một tệp Excel, tên tệp ghi rõ khách · điểm giao · tuần). ${some ? 'Danh sách theo bộ lọc đang chọn, chọn sẵn tất cả.' : 'Điểm chưa gửi / chờ khách được chọn sẵn.'}</div>
          <label class="row-flex mb" style="gap:8px;align-items:center;min-height:40px;border-bottom:1px solid var(--line, #E8ECE5)"><input type="checkbox" id="owSlAll"><b>Chọn tất cả</b><span class="small muted" id="owSlCnt"></span></label>
          <div style="max-height:52vh;overflow:auto">${all.map((p, i) => `<label class="row-flex" style="gap:8px;align-items:center;min-height:40px"><input type="checkbox" data-owsl="${i}" ${todo(p) ? 'checked' : ''}>
            <span style="flex:1">${esc(p.customerName)} · ${esc(p.locationName)}</span><span class="tag ${todo(p) ? 'warn' : ''}">${esc(p.confirmText || '')}</span></label>`).join('')}</div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="owSlGo">Tải phiếu</button>',
        onMount: (m, close) => {
          const boxes = [...m.querySelectorAll('[data-owsl]')], allBox = m.querySelector('#owSlAll'), btn = m.querySelector('#owSlGo');
          const sync = () => { const n = boxes.filter(b => b.checked).length; allBox.checked = n === boxes.length; allBox.indeterminate = n > 0 && n < boxes.length; m.querySelector('#owSlCnt').textContent = `· đã chọn ${n} / ${boxes.length}`; btn.textContent = n ? `Tải ${n} phiếu` : 'Tải phiếu'; btn.disabled = !n; };
          allBox.onchange = () => { boxes.forEach(b => b.checked = allBox.checked); sync(); };
          boxes.forEach(b => b.onchange = sync); sync();
          btn.onclick = async () => {
            const list = boxes.filter(b => b.checked).map(b => all[+b.dataset.owsl]);
            if (!list.length) return UI.toast('Chọn ít nhất một điểm giao', 'err');
            close();
            let ok = 0;
            for (const p of list) { const r = await Store.download('Order/ExportWeekSlip', { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week }); if (r && r.ok) ok++; }
            UI.toast(`Đã tải ${ok} / ${list.length} phiếu`, ok === list.length ? 'ok' : 'err');
          };
        } });
    };
    // Tải phiếu khách gửi lại: nhiều phiếu một lần – máy chủ tự nhận điểm qua mã ẩn, lưu Nháp.
    const files = g('#owFiles');
    g('#owUp').onclick = () => files.click();
    files.onchange = () => {
      const fl = [...files.files]; files.value = ''; if (!fl.length) return;
      if (fl.some(x => !/\.(xlsx|xlsm)$/i.test(x.name))) return UI.toast('Chỉ nhận tệp .xlsx / .xlsm', 'err');
      const fd = new FormData(); fd.append('weekStart', st.week); fl.forEach(x => fd.append('files', x));
      Store.act('Order/ImportWeekSlips', { json: fd, tables: ['Order'] }).then(r => {
        if (!r.ok || !r.data) return; const d = r.data;
        UI.modal({ title: 'Kết quả tải phiếu', size: 'lg', body: `<div class="mb"><b>${U.num(d.saved)}</b> / ${U.num(d.files)} phiếu đã lưu Nháp · lỗi ${U.num(d.failed)}</div><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Tệp</th><th>Khách · điểm giao</th><th class="num">Ô</th><th>Kết quả</th></tr></thead><tbody>${d.listFile.map(x => `<tr><td>${esc(x.fileName || '')}</td><td>${esc([x.customerName, x.locationName].filter(Boolean).join(' · ') || '–')}</td><td class="num">${U.num(x.cells)}</td><td>${x.ok && x.cells ? `<span class="badge green">Đã lưu Nháp</span>` : x.ok ? `<span class="badge gray">Phiếu trống</span>` : `<span class="badge red">Lỗi</span>`} <span class="small">${esc(x.message || '')}</span>${(x.listWarning || []).length ? `<div class="small warn">${x.listWarning.map(esc).join('<br>')}</div>` : ''}${(x.listError || []).length ? `<div class="small bad">${x.listError.map(esc).join('<br>')}</div>` : ''}</td></tr>`).join('')}</tbody></table></div>`, foot: '<button class="btn primary" data-close>Đóng</button>' });
        loadOv(el, f, true); st.dataKey = '';
      });
    };
    if (!canEdit) { g('#owUp').disabled = true; g('#owUp').title = 'Tài khoản không có quyền Sửa'; }
    if (canEdit && perm.imp === false) { g('#owUp').disabled = true; g('#owUp').title = 'Tài khoản không có quyền Nhập'; }
    if (perm.exp === false) { g('#owSend').disabled = true; g('#owSend').title = 'Tài khoản không có quyền Xuất'; }
    draw(el, f);
    loadOv(el, f, false);
  }
  function goWeek(el, f, wk) { st.week = wk; st.ov = null; st.data = null; st.dataKey = ''; st.hist = null; st.histKey = ''; draw(el, f); loadOv(el, f, true); }

  // Nút chính đổi theo bước (D-169 h giữ): còn điểm chưa gửi → gửi; khách mới → tab Chưa có số; khách sửa số / chờ khách → mở tab đó; xong → Đã xác nhận đủ.
  // KHT-ALL U5 (D-228 d): thực đơn tuần chưa được Tổng giám đốc duyệt công bố → không có nút Gửi khách (máy chủ cũng chặn); vẫn nhập, sửa số.
  const canSend = p => p.confirmState === 'UNSENT' && !(st.ov && st.ov.sendBlock) && (p.hasSuggestion || rawTotal(p) > 0);
  // DKT-LATE (anh báo 18/12): khách báo muộn qua điện thoại / Zalo – KD xác nhận thay khách cả điểm Chưa gửi (máy chủ lấy gợi ý cho ngày trống); sau chốt tuần vẫn gửi / xác nhận theo giờ chốt từng ngày (D-169 b ④).
  // DKT-LATE-4: ngày đã qua 20:00 nhưng chưa tới 00:00, điểm chưa có đơn mà có gợi ý → xác nhận được (tạo đơn chờ lãnh đạo duyệt).
  const lateGap = p => (p.listCell || []).some(c => c.lateOpen && c.status === 'NONE' && Number(c.forecast) > 0);
  const canConfirm = p => p.confirmState === 'WAIT' || p.confirmState === 'EDIT' || canSend(p) || lateGap(p);
  const toSend = () => points().filter(p => pass(p, 1) && canSend(p));
  function mainStep() {
    const d = st.ov; if (!d) return { t: '…', off: true };
    // D-232 g: gửi theo bộ lọc đang chọn (tìm, khách, bữa, menu) – nhãn nút đếm đúng số điểm sẽ gửi.
    const unsentReady = toSend().length;
    if (unsentReady) return { t: `Gửi khách ${unsentReady} điểm`, act: 'send' };
    if (d.newPoints) return { t: `Nhập số ${d.newPoints} điểm khách mới`, act: 'NEED' };
    if (d.editPoints) return { t: `Xem ${d.editPoints} điểm khách sửa số`, act: 'EDIT' };
    if (d.waitPoints) return { t: `Xem ${d.waitPoints} điểm chờ khách`, act: 'WAIT' };
    return { t: d.pointCount ? 'Đã xác nhận đủ cả tuần' : 'Không có điểm giao', off: true };
  }
  function mainAct(el, f) {
    const s = mainStep(); if (s.off) return;
    if (s.act === 'send') return sendDialog(el, f, toSend());
    st.tab = s.act; draw(el, f);
  }
  // Gửi khách bảng tuần: mỗi khách 1 lệnh SendWeek (máy chủ tự chọn Zalo khi khách đã liên kết, không thì phiếu Excel).
  function sendDialog(el, f, list) {
    if (!list.length) return UI.toast('Không có điểm nào chờ gửi', 'ok');
    const byCus = {}; list.forEach(p => (byCus[p.customerId] = byCus[p.customerId] || { name: p.customerName, ids: [], names: [] }, byCus[p.customerId].ids.push(p.deliveryLocationId), byCus[p.customerId].names.push(p.locationName)));
    const cus = Object.entries(byCus);
    UI.confirm(`Gửi khách số suất tuần ${weekText()} cho <b>${list.length}</b> điểm giao (${cus.length} khách):<ul class="small" style="margin:6px 0 0;padding-left:18px">${cus.slice(0, 8).map(([, c]) => `<li>${esc(c.name)} · ${c.names.map(esc).join(', ')}</li>`).join('')}${cus.length > 8 ? `<li>… và ${cus.length - 8} khách khác</li>` : ''}</ul><div class="small muted mt">Số gửi = số đã nhập, ngày trống lấy số gợi ý (tuần gần nhất). Khách đã liên kết Zalo nhận tin ngay; khách khác: bấm "Tải phiếu gửi khách" để gửi phiếu Excel. Khách im lặng → ${st.ov && st.ov.weekLockAt ? esc(lockText(st.ov.weekLockAt)) : 'giờ chốt tuần'} hệ thống tự xác nhận.</div>`, async () => {
      let pts = 0, zalo = 0; const errs = [];
      for (const [id, c] of cus) {
        const r = await Store.act('Order/SendWeek', { json: { weekStart: st.week, customerId: id, listDeliveryLocationId: c.ids }, tables: ['Order', 'OrderLine'], quiet: true });
        if (r.ok && r.data) { pts += r.data.points; zalo += r.data.zaloMessages; errs.push(...(r.data.listError || [])); } else errs.push(c.name + ': ' + (r.message || 'không gửi được'));
      }
      UI.toast(`Đã gửi ${pts} điểm giao${zalo ? ` · ${zalo} tin Zalo` : ''}${errs.length ? ` · ${errs.length} lỗi` : ''}`, errs.length ? 'warn' : 'ok');
      if (errs.length) UI.modal({ title: 'Kết quả gửi khách', body: `<div class="bad small">${errs.map(esc).join('<br>')}</div>`, foot: '<button class="btn primary" data-close>Đóng</button>' });
      loadOv(el, f, true); st.dataKey = '';
    }, { ok: `Gửi ${list.length} điểm`, title: 'Gửi khách số suất tuần' });
  }
  // KD xác nhận thay khách (khách báo qua điện thoại / email / phiếu / Zalo) – 1 hoặc nhiều điểm (DKT-2.3) – ghi kênh vào nhật ký tuần.
  function confirmDialog(el, f, list, edit) {
    if (!list.length) return UI.toast('Không có điểm nào chờ xác nhận trong các điểm đã chọn', 'ok');
    const p = list[0], one = list.length === 1;
    const ch = p.confirmChannel && p.confirmChannel !== 'SYSTEM' ? p.confirmChannel : p.sentChannel || 'PHONE';
    const diff = edit && one ? p.listCell.filter(c => has(c.quantity) && has(c.forecast) && Number(c.quantity) !== Number(c.forecast)) : [];
    const tot = list.reduce((a, x) => a + ptTotal(x), 0);
    UI.modal({ title: edit && one ? 'Xem & xác nhận số khách sửa' : 'Xác nhận thay khách', size: 'sm',
      body: `${one ? `<div class="mb"><b>${esc(p.customerName)} · ${esc(p.locationName)}</b> – ${U.num(tot)} suất cả tuần.</div>` : `<div class="mb"><b>${list.length}</b> điểm giao – ${U.num(tot)} suất cả tuần:<ul class="small" style="margin:6px 0 0;padding-left:18px">${list.slice(0, 8).map(x => `<li>${esc(x.customerName)} · ${esc(x.locationName)} (${esc(x.confirmText || '')})</li>`).join('')}${list.length > 8 ? `<li>… và ${list.length - 8} điểm khác</li>` : ''}</ul></div>`}
        ${diff.length ? `<div class="small mb">Khách sửa: ${diff.map(c => `<span class="ow3-v chg" style="min-width:0">${DOW[(new Date(U.day(c.date) + 'T00:00').getDay() + 6) % 7]} ${U.num(c.forecast)} → ${U.num(c.quantity)}</span>`).join(' ')}</div>` : ''}
        <div class="field"><label>Khách báo qua *</label><select class="select" id="owCh">${['PHONE', 'ZALO', 'EMAIL', 'EXCEL'].map(k => `<option value="${k}" ${k === ch ? 'selected' : ''}>${CH_VI[k][0].toUpperCase() + CH_VI[k].slice(1)}</option>`).join('')}</select></div>
        <div class="small muted mt">Mỗi ngày có số → đơn Đã xác nhận${list.some(canSend) ? ' (ngày còn trống lấy số gợi ý)' : ''}; ngày đã qua 20:00 hôm trước mà chưa có đơn → tạo đơn theo số gợi ý, chờ lãnh đạo duyệt trước 00:00; ngày đã qua 00:00 – dùng «Thêm đơn phát sinh» ở Đơn hàng theo ngày.${one && !st.det ? ` Cần sửa từng buổi / lựa chọn: <a href="javascript:void 0" id="owToPt">mở chi tiết điểm giao</a>.` : ''}</div>`,
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="owCfGo">Xác nhận${one ? '' : ' ' + list.length + ' điểm'}</button>`,
      onMount: (m, close) => {
        if (m.querySelector('#owToPt')) m.querySelector('#owToPt').onclick = () => { close(); openPoint(p); };
        m.querySelector('#owCfGo').onclick = () => Store.act('Order/ConfirmWeekPoints', { json: { weekStart: st.week, listDeliveryLocationId: list.map(x => x.deliveryLocationId), channel: m.querySelector('#owCh').value, fillSuggestion: list.some(x => canSend(x) || lateGap(x)) }, tables: ['Order', 'OrderLine'] }).then(r => {
          if (!r.ok || !r.data) return; close(); const d = r.data;
          UI.toast(esc((r.res && r.res.responseMessage) || 'Đã xác nhận'), d.failed ? 'warn' : 'ok');
          if (d.listError.length || d.listWarning.length) UI.modal({ title: 'Kết quả xác nhận', body: `${d.listError.length ? `<div class="bad small mb">${d.listError.map(esc).join('<br>')}</div>` : ''}${d.listWarning.length ? `<div class="small muted">${d.listWarning.map(esc).join('<br>')}</div>` : ''}`, foot: '<button class="btn primary" data-close>Đóng</button>' });
          loadOv(el, f, true); st.dataKey = ''; st.hist = null; st.histKey = '';
        });
      } });
  }

  // KHT-FIX-3 (YCD dòng 16, D-229 k): chép số tuần gần nhất cho mọi điểm giao đang lọc còn ngày trống – máy chủ ghi Nháp, gửi từng nhóm 10 điểm; ngày đã có số giữ nguyên.
  function copyAll(el, f) {
    const list = points().filter(p => pass(p) && p.listCell.some(c => c.status === 'NONE' && !c.afterCutoff));
    if (!list.length) return UI.toast('Các điểm giao đang lọc không còn ngày trống để chép', 'ok');
    const wk = st.week;
    UI.confirm(`Chép số tuần gần nhất cho <b>${U.num(list.length)}</b> điểm giao tuần ${weekText()}. Mỗi bữa, mỗi thứ lấy tuần gần nhất có số. Chỉ điền ngày chưa có đơn (lưu Nháp); ngày đã có số giữ nguyên. Không chép yêu cầu đặc biệt.`, async () => {
      const r = { points: 0, days: 0, portions: 0, err: [] }, btn = el.querySelector('#owCopyAll');
      if (btn) btn.disabled = true;
      for (let i = 0; i < list.length; i += 10) {
        if (list.length > 10) UI.toast(`Đang chép ${U.num(i)} / ${U.num(list.length)} điểm giao`, 'ok');
        const x = await Store.act('Order/CopyLatestWeek', { json: { weekStart: wk, branchId: Store.ctx.branch || null, listDeliveryLocationId: list.slice(i, i + 10).map(p => p.deliveryLocationId) }, tables: ['Order', 'OrderLine'], quiet: true });
        if (x.ok && x.data) { r.points += x.data.points; r.days += x.data.days; r.portions += Number(x.data.portions) || 0; r.err.push(...(x.data.listError || [])); } else { r.err.push(x.message || 'Không chép được'); break; }
      }
      UI.toast(r.points ? `Đã chép ${U.num(r.points)} điểm giao, ${U.num(r.days)} ngày, ${U.num(r.portions)} suất` : 'Không có số tuần cũ nào để chép vào ngày trống', r.err.length || !r.points ? 'warn' : 'ok');
      if (r.err.length) UI.modal({ title: 'Kết quả chép số', body: `<div class="bad small">${r.err.map(esc).join('<br>')}</div>`, foot: '<button class="btn primary" data-close>Đóng</button>' });
      if (btn) btn.disabled = false;
      if (st.week === wk) { st.dataKey = ''; loadOv(el, f, true); }
    }, { ok: `Chép ${U.num(list.length)} điểm`, title: 'Chép số tuần gần nhất' });
  }

  // DKT-3.2 (D-211 d, e): ‹ Danh sách (giữ tab / lọc / trang) + ‹ n / N › theo danh sách tuần đang lọc (UI._nav do bảng ghi); mở thẳng từ đường dẫn → chỉ ‹ Danh sách.
  function topBar(el) {
    const box = el.querySelector('#owTop'); if (!box) return;
    let nv = APP.D360 && APP.D360.navOf ? APP.D360.navOf('crm-order-week', st.week) : null;
    if (!nv && lw.data) { const ids = (lw.data.listData || []).map(r => r.Id), i = ids.indexOf(st.week); if (i >= 0) nv = { i, n: ids.length, prev: i > 0 ? ids[i - 1] : null, next: i < ids.length - 1 ? ids[i + 1] : null }; }
    if (!nv && !lw.data && !lw.busy) { lw.busy = true; loadWeeks().then(() => { lw.busy = false; if (!st.inList && el.isConnected) topBar(el); }); }
    box.innerHTML = `<span class="mws-nav"><button type="button" class="btn sm" data-owlb aria-label="Về danh sách tuần">‹ Danh sách</button>${nv ? `<span class="mws-nn"><button type="button" class="btn sm icon" data-ownav="${nv.prev || ''}" ${nv.prev ? '' : 'disabled'} title="Tuần trên trong danh sách" aria-label="Tuần trên trong danh sách">‹</button><span class="small">${nv.i + 1} / ${nv.n}</span><button type="button" class="btn sm icon" data-ownav="${nv.next || ''}" ${nv.next ? '' : 'disabled'} title="Tuần dưới trong danh sách" aria-label="Tuần dưới trong danh sách">›</button></span>` : ''}</span>`;
    box.querySelectorAll('[data-owlb]').forEach(b => b.onclick = () => (APP.D360 && APP.D360.goBack ? APP.D360.goBack('crm-order-week') : APP.go('crm-order-week')));
    box.querySelectorAll('[data-ownav]').forEach(b => b.onclick = () => { if (b.dataset.ownav) location.hash = APP.href('crm-order-week?week=' + b.dataset.ownav); });
  }
  // Dải 4 ô (UI.kpis gọn): Tổng suất · thành tiền / Lập / Cập nhật gần nhất / Chốt tuần + thông báo theo trạng thái tuần.
  function band(el, f) {
    const E = f.embed, box = el.querySelector(E ? '#owMeta' : '#owBand'), note = el.querySelector('#owNote'), d = st.ov; if (!note || (!box && !E)) return;
    if (!d) { if (box) box.innerHTML = ''; note.innerHTML = ''; return; }
    const pts = points(), tot = pts.reduce((a, p) => a + ptTotal(p), 0), money = pts.reduce((a, p) => a + ptAmount(p), 0); // cùng bữa đang lọc với số suất
    const lr = lw.data && (lw.data.listData || []).find(r => r.Id === st.week);
    const chg = lr && lr.changePct != null ? (lr.changePct > 0 ? '+' : '') + U.num(lr.changePct, 1) + '%' : '';
    // Giá trị lớn chỉ là số / ngày (không bị cắt); tên người đưa lên nhãn (tên tài khoản bỏ phần "(tên đăng nhập)"), giờ ở dòng phụ.
    const nm = (v, sys, at, none) => sys ? 'Hệ thống' : v ? String(v).replace(/\s*\([^)]*\)\s*$/, '') : at ? 'Hệ thống' : none;
    const hm = v => v ? U.time(v) : '', dow = v => DOW[(new Date(v).getDay() + 6) % 7];
    const lockAt = d.closedAt || d.weekLockAt, lk = d.weekLockAt && left(d.weekLockAt).replace(/^(\d+ ngày) .*/, '$1');
    if (!E) box.innerHTML = UI.kpis([
      UI.kpi('Tổng suất · thành tiền', U.num(tot), U.moneyShort(money) + (chg ? ' · ' + chg : ''), 'clipboard', 'green'),
      UI.kpi('Lập · ' + esc(nm(d.createdByName, d.createdBySystem, d.createdAt, 'chưa lưu số')), d.createdAt ? dm(d.createdAt) : '–', d.createdAt ? hm(d.createdAt) : 'chỉ số gợi ý', 'users', 'blue'),
      UI.kpi('Cập nhật · ' + esc(nm(d.updatedByName, false, d.updatedAt, 'chưa có')), d.updatedAt ? dm(d.updatedAt) : '–', d.updatedAt ? hm(d.updatedAt) + (d.editorCount > 1 ? ' · ' + d.editorCount + ' người' : '') : '', 'clock', 'purple'),
      UI.kpi((d.closedAt ? 'Đã chốt tuần' : 'Chốt tuần') + (lockAt ? ' · ' + dow(lockAt) + ' ' + hm(lockAt) : ''), lockAt ? dm(lockAt) : '–', d.closedAt ? '' : lk ? 'còn ' + lk : '', 'lock', 'orange'),
    ], 'compact');
    const canEdit = canEditOf(f), dayLink = `<a href="${APP.href('crm-order?date=' + st.week)}">Đơn hàng theo ngày</a>`, n = [];
    if (d.weekState === 'PAST') n.push(`<div class="notice info">${I('history')}<div><b>Tuần đã qua – chỉ xem để tra soát.</b> ${d.autoConfirmed ? 'Khi chốt tuần hệ thống tự xác nhận ' + d.autoConfirmed + ' điểm (khách không trả lời). ' : ''}Cột “Đã giao” lấy từ biên bản giao nhận; chênh lệch chi tiết xem ở <a href="${APP.href('crm-reconciliation?end=' + U.addDays(st.week, 6))}">Đối soát suất ăn</a>.</div></div>`);
    else if (d.weekState === 'NEW') n.push(`<div class="notice info">${I('help')}<div><div>Tuần chưa có số lưu. Ô xám nghiêng là <b>số gợi ý</b> theo từng khách × điểm giao × bữa (khách mới hiện “?”). Sửa số hoặc gửi khách thì số mới được lưu Nháp.</div></div></div>`);
    else if (d.weekState === 'CLOSED') n.push(`<div class="notice info">${I('lock')}<div><div>Đã chốt tuần${d.closedAt ? ' lúc <b>' + esc(stamp(d.closedAt)) + '</b>' : ''}${d.autoConfirmed ? ' (' + d.autoConfirmed + ' điểm hệ thống tự xác nhận vì khách không trả lời)' : ''}. Ô đã qua giờ chốt ngày (20:00 hôm trước) khóa – sửa ở ${dayLink} (cần Trưởng KD / COO duyệt).</div></div></div>`);
    const sendNote = d.sendBlock ? `<div class="notice warn">${I('lock')}<div>${esc(d.sendBlock)}</div><button type="button" class="btn sm ow5-sb" disabled title="${esc(d.sendBlock)}">Gửi khách</button></div>` : '';
    if (sendNote && !E) n.push(sendNote);
    if (d.extraTotal > 0) n.push(`<div class="notice info">${I('plus')}<div><div>Tuần có <b>${U.num(d.extraTotal)}</b> suất đơn phát sinh (tạo ở ${dayLink}) – hiện riêng “+n” dưới ngày, không gộp vào số đăng ký với khách.</div></div></div>`);
    if (Store.perm(f.id).edit === false && d.weekState !== 'PAST') n.push(`<div class="notice info">${I('help')}<div><div>Tài khoản chỉ xem số đăng ký; người làm là NV kinh doanh phụ trách khách.</div></div></div>`);
    if (!E) { note.innerHTML = n.join(''); return; }
    // Nhúng (D-228 s): tổng suất · thành tiền · lập · sửa gần nhất · chốt tuần = một dòng chữ; chốt tuần trùng hạn ở nhãn đầu trang thì không nhắc lại (một hạn).
    // Ghi chú thông tin (tuần đã qua / chưa có số / đã chốt / đơn phát sinh / chỉ xem) gọn vào nút ⓘ – bấm mở, không cần rê chuột.
    const at = v => v ? dm(v) + ' ' + hm(v) : '', sameDue = E.due && lockAt && String(E.due).slice(0, 16) === String(lockAt).slice(0, 16) && !d.closedAt;
    if (box) {
      // Tên người ở chữ rê chuột (dòng gọn để nằm cùng hàng tab ở máy tính).
      const who = (lb, v) => `${lb}: ${v}`;
      box.innerHTML = [`<span><b>${U.num(tot)}</b> suất · <b>${U.moneyShort(money)}</b>${chg ? ' · ' + esc(chg) : ''}</span>`,
        d.createdAt ? `<span title="${esc(who('Lập', nm(d.createdByName, d.createdBySystem, d.createdAt, '')))}">Lập <b>${esc(at(d.createdAt))}</b></span>` : '<span class="muted">Chưa lưu số – đang là số gợi ý</span>',
        d.updatedAt ? `<span title="${esc(who('Sửa gần nhất', nm(d.updatedByName, false, d.updatedAt, '')) + (d.editorCount > 1 ? ' · ' + d.editorCount + ' người sửa' : ''))}">Sửa <b>${esc(at(d.updatedAt))}</b></span>` : '',
        lockAt && !sameDue ? `<span title="${d.closedAt ? 'Đã chốt tuần' : 'Hạn chốt tuần'}">${d.closedAt ? 'Đã chốt' : 'Chốt tuần'} <b>${esc(dow(lockAt) + ' ' + at(lockAt))}</b></span>` : '',
        n.length ? `<button type="button" class="mws-ib" data-ownote aria-expanded="${!!st.noteOpen}" aria-label="${n.length} ghi chú của tuần" title="Ghi chú của tuần">ⓘ ${n.length}</button>` : ''].filter(Boolean).join('');
      const nb = box.querySelector('[data-ownote]'); if (nb) nb.onclick = () => { st.noteOpen = !st.noteOpen; band(el, f); };
    }
    // U5 (YCD/KHT): lý do chặn gửi khách luôn hiện, không gom vào nút ⓘ.
    note.innerHTML = sendNote + (st.noteOpen ? n.join('') : '');
  }
  function head(el, f) {
    const d = st.ov;
    const sEl = el.querySelector('#owSt'); if (sEl) sEl.innerHTML = d ? ' ' + wkTag(d.weekState, d.weekStateName) : '';
    topBar(el); band(el, f);
    const cut = el.querySelector('#owCut');
    if (cut) cut.innerHTML = !d || !d.weekLockAt || d.weekState === 'PAST' ? '' : d.weekLocked ? `<span class="ow3-tag g" title="Sau mốc vẫn sửa được theo giờ chốt từng ngày (20:00 hôm trước)">Đã chốt tuần · ${esc(lockText(d.weekLockAt))}</span>`
      : `<span class="ow3-tag" title="Chốt tuần ${esc(lockText(d.weekLockAt))} – dòng Chờ khách im lặng sẽ tự xác nhận theo số gợi ý">Chốt tuần ${left(d.weekLockAt) ? 'sau ' + left(d.weekLockAt) : esc(lockShort(d.weekLockAt))}</span>`;
    const btn = el.querySelector('#owMain'); if (!btn) return;
    const s = mainStep();
    btn.textContent = s.t; btn.disabled = !!s.off || (s.act === 'send' && !canEditOf(f)); // DKT-3: luôn giữ lớp primary – respHead (≤ 3 nút + ⋯) xếp nút chính theo lớp này; tắt bằng disabled
  }
  function draw(el, f) {
    head(el, f); drawMk(el, f);
    if (st.det) return drawDetail(el, f);
    const box = el.querySelector('#owBody'); if (!box) return;
    if (!st.ov) { const tb = el.querySelector('#owTabs'); if (tb) tb.innerHTML = ''; box.innerHTML = f.embed && f.embed.tab ? '<div class="muted small ow4-pad">Đang tải…</div>' : `${toolbar()}<div class="muted small ow4-pad">Đang tải…</div>`; if (!(f.embed && f.embed.tab)) bindTool(el, f, box); return; }
    drawOv(el, f, box);
  }
  // MH-1.2: nguyên liệu cả tuần – một lần mỗi tuần / lần tải lại số (lưu số suất → tải lại → phần thiếu đổi theo).
  function gapLoad(el, f, box) {
    const key = st.week + '|' + (Store.ctx.branch || '') + '|' + (st.gapRev || 0);
    if (st.gapKey === key) return;
    st.gapKey = key; st.gap = null;
    APP.materialGap.load(st.week, U.addDays(st.week, 6), !!st.gapRev).then(g => { if (st.gapKey !== key) return; st.gap = g; if (!st.det && box.isConnected && (APP.current === 'crm-order-week' || APP.current === 'week-plan')) drawOv(el, f, box); }); // KHT-3: nhúng trong Kế hoạch tuần
  }
  function loadOv(el, f, force) {
    if (force) st.gapRev = (st.gapRev || 0) + 1;
    const key = st.week + '|' + (Store.ctx.branch || '');
    if (!force && st.ovKey === key && st.ov) return draw(el, f);
    st.ovKey = key;
    Store.query('Order/GetWeekOverview', { WeekStart: st.week, BranchId: Store.ctx.branch }).then(x => {
      if (st.ovKey !== key || !el.isConnected) return;
      if (SP().busy()) return; // KHT-FIX-3: còn ô đang lưu – lưu xong sẽ tải lại, không vẽ đè số vừa gõ
      if (!x.ok || !x.data) { const b = el.querySelector('#owBody'); if (b) b.innerHTML = `<div class="notice warn">${I('alert')}<div>${esc(x.message || 'Không tải được tuần')}</div></div>`; return; }
      // Tuần đã qua: chỉ giữ điểm giao có đơn hoặc có giao (điểm không có gì chỉ gây nhiễu khi tra soát).
      if (x.data.isPast && !st.det) (x.data.listCustomer || []).forEach(c => { c.listPoint = (c.listPoint || []).filter(p => Number(p.totalWeek) > 0 || has(p.delivered) || Number(p.extraTotal) > 0); });
      if (x.data.isPast && !st.det) x.data.listCustomer = (x.data.listCustomer || []).filter(c => c.listPoint.length);
      st.ov = x.data; st.meal = new Set([...st.meal].filter(m => (x.data.listMealType || []).length > 1 && x.data.listMealType.includes(m)));
      if (st.init !== st.week) { st.init = st.week; st.closed = new Set(points().length > 80 ? st.ov.listCustomer.map(c => c.customerId) : []); } // DKT-2.5: không phân trang – mở sẵn khi ≤ 80 điểm giao
      if (!st.det && x.data.weekState !== 'PAST') loadMk(el, f); else st.mk = [];
      if (!st.det && (x.data.weekState || 'MAKING') !== st.hdrState) { weekView(el, f); return; }
      draw(el, f);
    });
  }

  // ---------- Danh sách: tab + thanh công cụ + ma trận tuần ----------
  // Một số mỗi ô: xám nghiêng = gợi ý (chưa xác nhận, bằng số gợi ý) · cam = khác gợi ý (số gợi ý gạch ngang bên dưới) · xanh = đã xác nhận · ? = khách mới · — = ngoài hợp đồng.
  // DKT-3.1b (D-211 l, n): ô bữa × ngày – sửa được khi có quyền + tuần chưa qua + máy chủ không khóa (quá giờ chốt ngày / đơn đã chốt / chờ duyệt / ngoài hợp đồng);
  // ô khóa bấm được → Đơn hàng theo ngày đúng ngày + điểm giao. Màu: xám nghiêng gợi ý · cam khác gợi ý · xanh đã xác nhận · ? khách mới.
  const mealLbl = r => MEAL_LABEL[String(r.mealType || '').toUpperCase()] || r.mealName || r.mealType || '';
  const priceLbl = r => has(r.unitPrice) ? U.num(r.unitPrice) + ' đ/suất' : 'chưa có giá';
  // NET-2 lỗi ②: "+n" phát sinh là của cả ngày → trên điện thoại chỉ gắn ở bữa đầu, không lặp từng bữa
  const extraTag = c => Number(c.extraQuantity) > 0 ? `<span class="ow5-ex" title="Đơn phát sinh ${U.num(c.extraQuantity)} suất (Đơn hàng theo ngày) – không gộp vào số đăng ký">+${U.num(c.extraQuantity)}</span>` : '';
  const SP = () => APP.owSplit;
  const pendTag = c => has(c.pendingQuantity) ? ` <span title="${esc(pendTip(c))}">⏳</span>` : '';
  function mcell(p, r, di, pi, ri, canEdit) {
    const c = p.listCell[di], m = r.listCell[di];
    if (!c || !m || c.status === 'NOCONTRACT') return '<span class="ow3-v off" title="Ngoài hợp đồng">—</span>';
    const ed = canEdit && !m.locked, lk = !ed && m.locked;
    const attr = ed ? ` data-owe="${pi}|${ri}|${di}" tabindex="0" role="button" aria-label="Sửa số ${esc(mealLbl(r))} ${DOW[di]}"` : lk ? ` data-owday="${pi}|${di}" tabindex="0" role="link"` : '';
    const cl = (ed ? ' ed' : '') + (lk ? ' lk' : '');
    if (!has(m.quantity) && !has(m.forecast)) { const nw = p.confirmState === 'NEW' && !(st.ov && st.ov.isPast); return `<span class="ow3-v ${nw ? 'new' : 'off'}${cl}"${attr} title="${esc(m.lockReason || (nw ? 'Khách mới – chưa có số tuần trước' : 'Chưa có số'))}">${nw ? '?' : '—'}</span>`; }
    const v = has(m.quantity) ? Number(m.quantity) : Number(m.forecast), ok = has(m.quantity) && (c.status === 'CONFIRMED' || c.status === 'LOCKED');
    const changed = has(m.quantity) && has(m.forecast) && Number(m.forecast) !== v;
    const cls = ok ? 'ok' : changed || (has(m.quantity) && !has(m.forecast)) ? 'chg' : 'sug';
    const tip = m.lockReason || (changed ? `Gợi ý ${U.num(m.forecast)} → ${U.num(v)}` : has(m.quantity) ? (ST_VI[c.status] || '') + (c.orderNumber ? ' · ' + c.orderNumber : '') : 'Số gợi ý – chưa có đơn');
    // MKT-3: menu khác mặc định của ô – chữ cam dưới số (số suất khi không phải cả bữa; rê chuột: món).
    // NLC-4: tuần nhiều lựa chọn – giữ nguyên tên lựa chọn ("Menu phụ 1", "Lựa chọn 3", "Menu riêng 6").
    const lc = SP().tag(r, di);
    const sets = lc !== null ? lc : (m.listSet || []).map(x => `<span class="ow-nx" title="${esc((x.name ? x.name + ': ' : '') + (x.dishText || ''))}">${esc(String(x.name || '').replace(/^Menu\s+(phụ|riêng)\s*/i, (_, g) => g[0].toUpperCase() + g.slice(1) + ' ').replace(/^Menu\s+(?!Phụ|Riêng)/i, ''))}${Number(x.quantity) < v ? ' ' + U.num(x.quantity) : ''}</span>`).join('');
    return `<span class="ow3-v ${cls}${cl}"${attr} title="${esc(tip)}">${U.num(v)}</span>${changed ? `<span class="ow3-old">${U.num(m.forecast)}</span>` : ''}${sets}`;
  }
  // Ô tổng ngày của điểm giao nhiều bữa (chỉ xem) + ⏳ chờ duyệt sửa sau chốt + "+n" phát sinh.
  function sumCell(p, di) {
    const c = p.listCell[di]; if (!c || c.status === 'NOCONTRACT') return '<span class="muted">—</span>';
    const v = daySum(p, di);
    return `<span class="ow5-sum">${v ? U.num(v) : '–'}</span>${pendTag(c)}${extraTag(c)}`;
  }
  // MENU-SET-3: nhãn menu thêm (rê chuột: T2 Trưa: tên menu số suất) + ô vượt FC theo giá khách.
  function setTags(p) {
    const a = [];
    if (p.extraSets > 0) a.push(`<span class="ow3-tag g ow4-mt" title="${esc((p.listExtraText || []).join('\n') || 'Có menu thêm')}">${st.ov && st.ov.lcWeek ? 'Có đổi menu' : `+${U.num(p.extraSets)} menu`}</span>`);
    if (p.fcOverCells > 0) a.push(`<span class="ow3-tag ow4-mt" title="${U.num(p.fcOverCells)} ô có giá nguyên liệu suất vượt FC mục tiêu theo giá khách – chỉ cảnh báo">Vượt FC</span>`);
    return a.join('');
  }
  function stateBox(p) {
    const meta = [];
    if (p.confirmState === 'WAIT') meta.push(`Gửi ${CH_VI[p.sentChannel] || ''} ${stamp(p.sentAt)}`.replace(/\s+/g, ' ').trim());
    else if (p.confirmState === 'NEW') meta.push('Khách mới – chưa có số tuần trước');
    else if (p.confirmState === 'UNSENT') meta.push(p.hasSuggestion ? `Có số gợi ý tuần ${dm(st.ov.suggestFrom)}` : rawTotal(p) > 0 ? 'Đã nhập số – chưa gửi khách' : 'Chưa có số gợi ý');
    else meta.push([p.confirmBy, p.confirmChannel && p.confirmChannel !== 'SYSTEM' ? 'qua ' + (CH_VI[p.confirmChannel] || '') : '', stamp(p.confirmAt)].filter(Boolean).join(' · '));
    const auto = p.confirmState === 'WAIT' && st.ov.weekLockAt && !st.ov.weekLocked ? `<div class="m">Im lặng → tự xác nhận ${esc(lockShort(st.ov.weekLockAt))}</div>` : '';
    return `<div class="ow3-st"><div class="w"><span class="ow3-dot" style="background:${CF_DOT[p.confirmState] || '#C9CFC6'}"></span>${esc(p.confirmText || '')}</div>${meta.filter(Boolean).map(m => `<div class="m">${esc(m)}</div>`).join('')}${auto}</div>`;
  }
  // Nút trên dòng theo tình huống; trên trang chi tiết bỏ nút chỉ để mở chính trang đó (Nhập số / Sửa).
  function rowBtn(p, pi, canEdit, inDetail) {
    if (!canEdit) return '';
    const b = (act, t, prim) => `<button class="btn sm${prim ? ' primary' : ''}" data-owa="${act}|${pi}">${t}</button>`;
    switch (p.confirmState) {
      case 'UNSENT': return canSend(p) ? (st.ov.weekLocked ? b('conf', 'Xác nhận thay khách', 1) : b('send', 'Gửi khách', 1)) : inDetail ? '' : b('pt', 'Nhập số', 1);
      case 'NEW': return inDetail ? '' : b('pt', 'Nhập số', 1);
      case 'WAIT': return b('conf', 'Xác nhận thay khách');
      case 'EDIT': return b('edit', 'Xem &amp; xác nhận', 1);
      case 'CONFIRMED': return lateGap(p) ? b('conf', 'Xác nhận thay khách', 1) : inDetail ? '' : b('pt', 'Sửa');
      default: return inDetail ? '' : b('pt', 'Nhập số');
    }
  }
  // DKT-2.2 (D-177 c, c2): ô tìm không dấu → Tuần ‹ › → Khách hàng (chọn nhiều) → bên phải tổng suất tuần (thành tiền + số điểm giao trong chú thích).
  // DKT-2.2: "Buổi" chỉ hiện khi tuần có từ 2 buổi trở lên.
  const mealTypes = () => (st.ov && st.ov.listMealType) || [];
  function toolbar() {
    const vis = st.ov ? visible() : [], all = vis.reduce((a, p) => a + ptTotal(p), 0), money = vis.reduce((a, p) => a + ptAmount(p), 0);
    const tip = st.ov ? `${U.num(all)} suất${mealOn() ? ' bữa ' + [...st.meal].map(m => MEAL_LABEL[m] || m).join(', ') : ''} (số đơn, ngày chưa có đơn lấy số gợi ý) · ${U.money(money)} chưa VAT (Σ số × đơn giá bữa) · ${U.num(vis.length)} điểm giao${st.ov.extraTotal ? ' · không gồm ' + U.num(st.ov.extraTotal) + ' suất phát sinh' : ''}` : '';
    return `<div class="toolbar dl-tool ow4-tool"><div class="dl-search">${I('search')}<input class="input" id="owQ" placeholder="Tìm khách, điểm giao…" value="${esc(st.q)}" aria-label="Tìm khách hàng, điểm giao">${st.q ? '<button type="button" class="dl-qx" id="owQx" aria-label="Xóa tìm">✕</button>' : ''}</div>
      <button type="button" class="dl-dd${st.cus.size ? ' on' : ''}" id="owCusDd" aria-haspopup="dialog">Khách hàng${st.cus.size ? ` <span class="n">${st.cus.size}</span>` : ''} <span class="dl-car">▾</span></button>
      ${mealTypes().length > 1 ? `<button type="button" class="dl-dd${st.meal.size ? ' on' : ''}" id="owMealDd" aria-haspopup="dialog">${st.meal.size === 1 ? 'Bữa: ' + esc(MEAL_LABEL[[...st.meal][0]] || [...st.meal][0]) : 'Bữa'}${st.meal.size > 1 ? ` <span class="n">${st.meal.size}</span>` : ''} <span class="dl-car">▾</span></button>` : ''}
      ${st.mf.size || points().some(p => p.extraSets > 0 || p.fcOverCells > 0) ? `<button type="button" class="dl-dd${st.mf.size ? ' on' : ''}" id="owMfDd" aria-haspopup="dialog">Menu${st.mf.size ? ` <span class="n">${st.mf.size}</span>` : ''} <span class="dl-car">▾</span></button>` : ''}
      <span class="grow"></span>${st.ov ? `<span class="dl-res ow4-res" title="${esc(tip)}"><b>${U.num(all)}</b> suất · <b>${U.moneyShort(money)}</b></span>` : ''}
      <div class="dl-pop hide" id="owPop" role="dialog"></div></div>`;
  }
  function bindTool(el, f, box) {
    const q = box.querySelector('#owQ');
    if (q) q.oninput = () => { st.q = q.value; clearTimeout(st.t); st.t = setTimeout(() => { head(el, f); drawOv(el, f, box); const n = box.querySelector('#owQ'); if (n) { n.focus(); n.setSelectionRange(n.value.length, n.value.length); } }, 200); };
    const qx = box.querySelector('#owQx'); if (qx) qx.onclick = () => { st.q = ''; head(el, f); drawOv(el, f, box); };
    const pv = box.querySelector('#owPrev'), nx = box.querySelector('#owNext');
    if (pv) pv.onclick = () => goWeek(el, f, U.addDays(st.week, -7));
    if (nx) nx.onclick = () => goWeek(el, f, U.addDays(st.week, 7));
    const dd = box.querySelector('#owCusDd'), pop = box.querySelector('#owPop');
    if (!dd || !pop) return;
    pop.onclick = e => e.stopPropagation();
    const mf = box.querySelector('#owMfDd');
    if (mf) mf.onclick = e => {
      e.stopPropagation();
      if (!pop.classList.contains('hide') && pop.dataset.k === 'mf') { pop.classList.add('hide'); return; }
      pop.dataset.k = 'mf';
      const n = k => points().filter(p => pass(p, 1) && tabOf(st.tab)[2](p.confirmState) && (k === 'EXTRA' ? p.extraSets > 0 : p.fcOverCells > 0)).length;
      pop.innerHTML = `<div class="dl-pl">${[['EXTRA', st.ov && st.ov.lcWeek ? 'Có đổi menu' : 'Có menu thêm'], ['FC', 'Vượt FC theo giá khách']].map(([k, t]) => `<label><input type="checkbox" value="${k}" ${st.mf.has(k) ? 'checked' : ''}><span>${t}</span><span class="n">${U.num(n(k))}</span></label>`).join('')}</div><div class="dl-pf"><button type="button" class="lk" data-clr>Bỏ chọn</button><button type="button" class="btn sm primary" data-ok>Xong</button></div>`;
      const tb = box.querySelector('.ow4-tool').getBoundingClientRect(), b = mf.getBoundingClientRect();
      pop.style.left = Math.max(0, Math.min(b.left - tb.left, tb.width - 300)) + 'px'; pop.style.top = (b.bottom - tb.top + 6) + 'px';
      pop.classList.remove('hide');
      pop.querySelectorAll('.dl-pl input').forEach(c => c.onchange = () => { c.checked ? st.mf.add(c.value) : st.mf.delete(c.value); });
      const done = () => { pop.classList.add('hide'); head(el, f); drawOv(el, f, box); };
      pop.querySelector('[data-clr]').onclick = () => { st.mf = new Set(); done(); };
      pop.querySelector('[data-ok]').onclick = done;
      document.addEventListener('click', () => { if (pop.isConnected && !pop.classList.contains('hide')) done(); }, { once: true });
    };
    const md = box.querySelector('#owMealDd');
    if (md) md.onclick = e => {
      e.stopPropagation();
      if (!pop.classList.contains('hide') && pop.dataset.k === 'meal') { pop.classList.add('hide'); return; }
      pop.dataset.k = 'meal';
      pop.innerHTML = `<div class="dl-pl">${mealTypes().map(m => `<label><input type="checkbox" value="${m}" ${st.meal.has(m) ? 'checked' : ''}><span>${esc(MEAL_LABEL[m] || m)}</span></label>`).join('')}</div><div class="small muted dl-none">Chỉ hiện các bữa đã chọn – vẫn sửa số tại ô.</div><div class="dl-pf"><button type="button" class="lk" data-clr>Bỏ chọn</button><button type="button" class="btn sm primary" data-ok>Xong</button></div>`;
      const tb = box.querySelector('.ow4-tool').getBoundingClientRect(), b = md.getBoundingClientRect();
      pop.style.left = Math.max(0, Math.min(b.left - tb.left, tb.width - 300)) + 'px'; pop.style.top = (b.bottom - tb.top + 6) + 'px';
      pop.classList.remove('hide');
      pop.querySelectorAll('.dl-pl input').forEach(c => c.onchange = () => { c.checked ? st.meal.add(c.value) : st.meal.delete(c.value); });
      const done = () => { pop.classList.add('hide'); head(el, f); drawOv(el, f, box); };
      pop.querySelector('[data-clr]').onclick = () => { st.meal = new Set(); done(); };
      pop.querySelector('[data-ok]').onclick = done;
      document.addEventListener('click', () => { if (pop.isConnected && !pop.classList.contains('hide')) done(); }, { once: true });
    };
    dd.onclick = e => {
      e.stopPropagation();
      if (!pop.classList.contains('hide') && pop.dataset.k === 'cus') { pop.classList.add('hide'); return; }
      pop.dataset.k = 'cus';
      const cus = st.ov ? st.ov.listCustomer : [];
      const cnt = c => c.listPoint.filter(p => tabOf(st.tab)[2](p.confirmState) && passQ(Object.assign({ customerName: c.customerName, customerCode: c.customerCode }, p))).length;
      const list = t => { const k = U.fold(t); return cus.filter(c => !k || U.fold(c.customerName + ' ' + (c.customerCode || '')).includes(k)).map(c => `<label class="${cnt(c) || st.cus.has(c.customerId) ? '' : 'dis'}"><input type="checkbox" value="${c.customerId}" ${st.cus.has(c.customerId) ? 'checked' : ''}><span>${esc(c.customerName || c.customerCode || '')}</span><span class="n">${U.num(cnt(c))}</span></label>`).join('') || '<div class="muted small dl-none">Không có lựa chọn</div>'; };
      pop.innerHTML = `${cus.length > 8 ? '<div class="dl-ps"><input class="input" placeholder="Tìm khách hàng…" aria-label="Tìm trong lựa chọn"></div>' : ''}<div class="dl-pl">${list('')}</div><div class="dl-pf"><button type="button" class="lk" data-clr>Bỏ chọn</button><button type="button" class="btn sm primary" data-ok>Xong</button></div>`;
      const tb = box.querySelector('.ow4-tool').getBoundingClientRect(), b = dd.getBoundingClientRect();
      pop.style.left = Math.max(0, Math.min(b.left - tb.left, tb.width - 300)) + 'px'; pop.style.top = (b.bottom - tb.top + 6) + 'px';
      pop.classList.remove('hide');
      const wire = () => pop.querySelectorAll('.dl-pl input').forEach(c => c.onchange = () => { c.checked ? st.cus.add(c.value) : st.cus.delete(c.value); });
      const pi = pop.querySelector('.dl-ps input'); if (pi) { pi.oninput = () => { pop.querySelector('.dl-pl').innerHTML = list(pi.value); wire(); }; pi.focus(); }
      wire();
      const done = () => { pop.classList.add('hide'); head(el, f); drawOv(el, f, box); };
      pop.querySelector('[data-clr]').onclick = () => { st.cus = new Set(); done(); };
      pop.querySelector('[data-ok]').onclick = done;
      document.addEventListener('click', () => { if (pop.isConnected && !pop.classList.contains('hide')) done(); }, { once: true });
    };
  }
  function drawOv(el, f, box) {
    const d = st.ov, days = d.listDate.map(U.day), canEdit = canEditOf(f), flat = points();
    // Tab: số theo tìm / khách đang lọc; "Chưa có số" ẩn khi 0 (đang đứng ở tab đó mà hết khách mới → sang Chưa gửi).
    const cntT = t => flat.filter(p => pass(p, 1) && t[2](p.confirmState)).length;
    if (st.tab === 'NEED' && !flat.some(p => p.confirmState === 'NEW')) st.tab = 'UNSENT';
    if (d.weekState === 'PAST') st.tab = 'all'; // tuần đã qua: không có việc – bỏ tab việc
    const only = f.embed && f.embed.tab; if (only) st.tab = only; // KHT-FIX-1: nhúng bước 4 – chỉ tab Nguyên liệu
    const tabsEl = el.querySelector('#owTabs') || document.createElement('div');
    tabsEl.innerHTML = d.weekState === 'PAST' ? '' : TABS.map(t => { const n = cntT(t); if (t[0] === 'NEED' && !n && st.tab !== 'NEED') return ''; return `<button type="button" class="tab ${st.tab === t[0] ? 'active' : ''}" data-owt="${t[0]}" role="tab" aria-selected="${st.tab === t[0]}">${t[1]}<span class="dl-c ${t[3] && n ? 'w' : ''}">${U.num(n)}</span></button>`; }).join('');
    // MH-1.2 (D-217 b): tab Nguyên liệu (tải riêng – không làm chậm tab số suất) + dải báo "Thiếu n nguyên liệu" ở các tab số suất.
    const MG = APP.materialGap, gapOn = MG && d.weekState !== 'PAST';
    if (!gapOn && st.tab === 'NL') st.tab = 'all';
    if (gapOn) {
      tabsEl.insertAdjacentHTML('beforeend', `<button type="button" class="tab ${st.tab === 'NL' ? 'active' : ''}" data-owt="NL" role="tab" aria-selected="${st.tab === 'NL'}">Nguyên liệu${MG.tabLabel(st.gap)}</button>`);
      gapLoad(el, f, box);
    }
    const gapBox = el.querySelector('#owGap');
    if (gapBox) { gapBox.innerHTML = gapOn && st.tab !== 'NL' ? MG.band(st.gap, null, !!f.embed) : ''; if (gapOn) MG.bind(gapBox, st.gap, () => drawOv(el, f, box), () => { st.tab = 'NL'; drawOv(el, f, box); }); }
    el.querySelectorAll('[data-owt]').forEach(b => b.onclick = () => { st.tab = b.dataset.owt; drawOv(el, f, box); });
    if (st.tab === 'NL') { box.innerHTML = MG.table(st.gap); MG.bind(box, st.gap, () => drawOv(el, f, box)); return; }
    const rows = flat.filter(p => pass(p)), byCus = [];
    rows.forEach(p => { let c = byCus.find(x => x.id === p.customerId); if (!c) byCus.push(c = { id: p.customerId, name: p.customerName || p.customerCode || '', pts: [] }); c.pts.push(p); });
    const idxOf = p => flat.findIndex(x => x.deliveryLocationId === p.deliveryLocationId);
    const sum = a => a.reduce((s, v) => s + (Number(v) || 0), 0);
    const past = d.weekState === 'PAST', cols = past ? 13 : 12;
    SP().use({ d, week: st.week, days, canEdit: canEdit && !past, points, idxOf, mealLbl, label: m => MEAL_LABEL[m] || m, dm, redraw: () => { if (box.isConnected) drawOv(el, f, box); }, reload: () => { st.dataKey = ''; st.hist = null; st.histKey = ''; loadOv(el, f, true); } });
    const tool = toolbar();
    const foot = `<div class="ow4-foot"><span class="ow3-leg small muted"><span><span class="ow3-v sug">123</span> gợi ý (chưa xác nhận)</span><span><span class="ow3-v chg">123</span> khác gợi ý</span><span><span class="ow3-v ok">123</span> đã xác nhận</span><span><span class="ow3-v new">?</span> chưa có số</span><span>⏳ đã chốt, chờ duyệt sửa</span><span><span class="ow5-ex" style="display:inline">+n</span> đơn phát sinh</span></span><span class="small muted ow4-hint">${d.weekState === 'PAST' ? 'Tuần đã qua – chỉ xem' : d.lcWeek ? 'Mặc định mọi khách ăn menu chính (Sáng, Đêm: Lựa chọn 1). Bấm số để sửa tổng suất. Sáng, Đêm: mở “lựa chọn” để chia suất.' : 'Bấm số của bữa để sửa tổng suất. Ô khóa mở Đơn hàng theo ngày.'}</span>${byCus.length > 1 ? `<span class="ow4-fb"><button class="btn sm" id="owOpenAll">Mở tất cả</button><button class="btn sm" id="owCloseAll">Thu gọn tất cả</button></span>` : ''}</div>`;
    if (!rows.length) { box.innerHTML = tool + `<div class="empty">${flat.length ? 'Không có điểm giao nào khớp tab / bộ lọc.' : 'Tuần này không có khách nào có hợp đồng hiệu lực.'}</div>`; bindOv(el, f, box, byCus, flat, rows); return; }
    const th = days.map(k => `<th><a href="javascript:void 0" class="ow5-dh" data-owdh="${k}" title="Mở Đơn hàng theo ngày ${dm(k)}">${DOW[(new Date(k + 'T00:00').getDay() + 6) % 7]} ${dm(k)}</a></th>`).join('');
    const tail = (p, pi) => past
      ? (() => { const dv = p.delivered, t = ptTotal(p); return `<td class="tot">${has(dv) ? U.num(dv) : '<span class="muted">–</span>'}</td><td class="l">${!has(dv) ? '<span class="small muted">Chưa có biên bản</span>' : Number(dv) === t ? '<span class="small">Khớp</span>' : `<span class="small ${Number(dv) < t ? 'bad' : ''}">${Number(dv) > t ? '+' : ''}${U.num(Number(dv) - t)} suất</span>`}</td><td></td>`; })()
      : `<td class="l">${stateBox(p)}</td><td class="r">${rowBtn(p, pi, canEdit)}</td>`;
    // D-232 h: Đổi menu là nút hình ⇄ ở dòng khách (≥ 2 điểm giao: áp cả khách) và dòng điểm giao, tên hiện khi rê chuột / dùng bàn phím.
    const mkOn = canEdit && !past;
    const mkCus = c => mkOn && flat.filter(p => p.customerId === c.id).length > 1 ? `<button type="button" class="ib mn" data-owmk="${c.id}" data-tip="Đổi menu cả khách" aria-label="Đổi menu cả khách ${esc(c.name)}">${SP().icon.mn}</button>` : '';
    const mkPt = p => mkOn ? `<button type="button" class="ib mn" data-owmkp="${p.deliveryLocationId}" data-tip="Đổi menu" aria-label="Đổi menu ${esc(p.locationName || '')}">${SP().icon.mn}</button>` : '';
    const ptName = (p, pi, sub) => `<a href="javascript:void 0" class="ow4-pt" data-owo="${pi}" title="Xem chi tiết điểm giao">${esc(p.locationName || '')}</a>${mkPt(p)}${setTags(p)}${sub ? `<div class="small muted ow5-sub">${sub}</div>` : ''}`;
    const ptRows = (p) => {
      const pi = idxOf(p), ms = mealsOf(p);
      const mrow = (r, single) => { const ri = p.listMealRow.indexOf(r), rt = days.reduce((a, _, di) => a + mShown(p, r, di), 0), ra = Number(r.amount) || 0;
        return single
          ? `<tr class="fw-sub ow5-pt"><td class="l">${ptName(p, pi, esc(mealLbl(r) + ' · ' + priceLbl(r)))}${SP().btn(p, r)}</td>${days.map((_, di) => `<td>${mcell(p, r, di, pi, ri, canEdit)}${pendTag(p.listCell[di])}${extraTag(p.listCell[di])}</td>`).join('')}<td class="tot">${U.num(rt)}</td><td class="tot">${U.moneyShort(ra)}</td>${tail(p, pi)}</tr>` + SP().frame(p, r, cols)
          : `<tr class="fw-sub ow5-ml"><td class="l"><span class="ow5-mlab">${esc(mealLbl(r))} · ${esc(priceLbl(r))}</span>${SP().btn(p, r)}</td>${days.map((_, di) => `<td>${mcell(p, r, di, pi, ri, canEdit)}</td>`).join('')}<td class="num">${U.num(rt)}</td><td class="num muted">${U.moneyShort(ra)}</td>${past ? '<td></td><td></td><td></td>' : '<td></td><td></td>'}</tr>` + SP().frame(p, r, cols); };
      if (ms.length === 1) return mrow(ms[0], true);
      return `<tr class="fw-sub ow5-pt"><td class="l">${ptName(p, pi, ms.length ? ms.length + ' bữa · tổng ngày chỉ xem' : '')}</td>${days.map((_, di) => `<td>${sumCell(p, di)}</td>`).join('')}<td class="tot">${U.num(ptTotal(p))}</td><td class="tot">${U.moneyShort(ptAmount(p))}</td>${tail(p, pi)}</tr>` + ms.map(r => mrow(r, false)).join('');
    };
    const head3 = past ? '<th>Đã giao</th><th class="l">Chênh</th><th></th>' : '<th class="l">Xác nhận</th><th></th>';
    const desk = `<div class="table-wrap"><table class="fw-table ow3-table ow4-table ow5-table"><colgroup><col class="name">${days.map(() => '<col>').join('')}<col class="tot"><col class="amt">${past ? '<col class="tot"><col class="cf">' : '<col class="cf">'}<col class="act"></colgroup><thead><tr><th class="l">Khách hàng / điểm giao / bữa</th>${th}<th>Cả tuần</th><th>Thành tiền</th>${head3}</tr></thead><tbody>${byCus.map((c, ci) => {
      const closed = st.closed.has(c.id), isNew = flat.filter(p => p.customerId === c.id).every(p => p.confirmState === 'NEW');
      const tot = days.map((_, di) => sum(c.pts.map(p => daySum(p, di))));
      return `<tr class="fw-cus${closed ? ' closed' : ''}" data-owc="${ci}"><td class="l fw-name"><span class="fw-chev">▾</span> ${esc(c.name)} <span class="small muted" style="font-weight:400">· ${c.pts.length} điểm</span>${isNew ? ' <span class="ow3-tag">khách mới</span>' : ''}${mkCus(c)}</td>${tot.map(v => `<td>${v ? U.num(v) : '<span class="muted">–</span>'}</td>`).join('')}<td class="tot">${U.num(sum(tot))}</td><td class="tot">${U.moneyShort(sum(c.pts.map(ptAmount)))}</td>${past ? '<td></td><td></td><td></td>' : '<td></td><td></td>'}</tr>`
        + (closed ? '' : c.pts.map(ptRows).join(''));
    }).join('')}</tbody><tfoot><tr class="fw-foot"><td class="l">Tổng ${U.num(rows.length)} điểm giao</td>${days.map((_, di) => `<td>${U.num(sum(rows.map(p => daySum(p, di))))}</td>`).join('')}<td>${U.num(sum(rows.map(ptTotal)))}</td><td>${U.moneyShort(sum(rows.map(ptAmount)))}</td>${past ? `<td>${U.num(sum(rows.map(p => Number(p.delivered) || 0)))}</td><td></td><td></td>` : '<td></td><td></td>'}</tr>${st.meal.size === 1 ? SP().kitchen(rows, [...st.meal][0], cols) : ''}</tfoot></table></div>`;
    const mob = `<div class="fw-mob">${byCus.map((c, ci) => `<div class="fw-card${st.closed.has(c.id) ? ' closed' : ''}"><div class="fw-card-h" data-owm="${ci}"><b><span class="fw-chev">▾</span> ${esc(c.name)}</b>${mkCus(c)}<span class="small muted">${U.num(sum(c.pts.map(ptTotal)))} suất</span></div>${st.closed.has(c.id) ? '' : c.pts.map(p => { const pi = idxOf(p); return `<div class="fw-card-r"><div class="spread"><span class="row-flex ow4-mn"><a href="javascript:void 0" class="ow4-pt" data-owo="${pi}"><b>${esc(p.locationName || '')}</b></a>${mkPt(p)}${setTags(p)}</span><span class="small muted">${U.num(ptTotal(p))} suất · ${U.moneyShort(ptAmount(p))}</span></div>${past ? `<div class="small">Đã giao: <b>${has(p.delivered) ? U.num(p.delivered) : '–'}</b></div>` : stateBox(p)}${mealsOf(p).map((r, mi) => { const ri = p.listMealRow.indexOf(r); return `<div class="ow5-mc"><div class="small"><b>${esc(mealLbl(r))}</b> <span class="muted">· ${esc(priceLbl(r))} · ${U.num(days.reduce((a, _, di) => a + mShown(p, r, di), 0))} suất</span></div><div class="fw-days">${p.listCell.map((x, di) => `<label><span class="small muted">${DOW[di]} ${dm(days[di])}</span>${mcell(p, r, di, pi, ri, canEdit)}${mi === 0 ? extraTag(x) : ''}</label>`).join('')}</div>${SP().mobile(p, r)}</div>`; }).join('')}<div class="ow3-mact">${rowBtn(p, pi, canEdit)}</div></div>`; }).join('')}</div>`).join('')}</div>`;
    const kept = SP().keep(box);
    box.innerHTML = tool + `<div class="fw-desk">${desk}</div>${mob}` + foot;
    bindOv(el, f, box, byCus, flat, rows);
    SP().restore(box, kept);
  }
  function bindOv(el, f, box, byCus, flat, rows) {
    const days = st.ov ? st.ov.listDate.map(U.day) : [];
    bindTool(el, f, box);
    const g = s => box.querySelector(s);
    if (g('#owOpenAll')) g('#owOpenAll').onclick = () => { byCus.forEach(x => st.closed.delete(x.id)); drawOv(el, f, box); };
    if (g('#owCloseAll')) g('#owCloseAll').onclick = () => { byCus.forEach(x => st.closed.add(x.id)); drawOv(el, f, box); };
    const toggle = i => { const id = byCus[i].id; st.closed.has(id) ? st.closed.delete(id) : st.closed.add(id); drawOv(el, f, box); };
    box.querySelectorAll('tr.fw-cus').forEach(tr => tr.onclick = () => toggle(+tr.dataset.owc));
    box.querySelectorAll('[data-owm]').forEach(h => h.onclick = () => toggle(+h.dataset.owm));
    box.querySelectorAll('[data-owmk]').forEach(b => b.onclick = e => { e.stopPropagation(); mkDialog(el, f, b.dataset.owmk); });
    box.querySelectorAll('[data-owmkp]').forEach(b => b.onclick = e => { e.stopPropagation(); const p = flat.find(x => x.deliveryLocationId === b.dataset.owmkp); if (p) mkDialog(el, f, p.customerId, { only: p.deliveryLocationId }); });
    box.querySelectorAll('[data-owo]').forEach(a => a.onclick = e => { e.stopPropagation(); const p = flat[+a.dataset.owo]; if (p) openPoint(p); });
    SP().bind(box);
    bindRowBtns(el, f, box, flat);
    // DKT-3.1b (D-211 l, m): sửa tại ô bữa × ngày → Order/SaveWeek.ListMealTotal (chỉ bữa đó; trong bữa giữ menu thêm, Mặc định bù) – không chia sang bữa khác.
    box.querySelectorAll('[data-owday]').forEach(a => { const go = e => { if (e) e.stopPropagation(); const [pi, di] = a.dataset.owday.split('|').map(Number), p = flat[pi]; if (p) location.hash = APP.href(`crm-order?date=${days[di]}&loc=${p.deliveryLocationId}`); }; a.onclick = go; a.onkeydown = e => { if (e.key === 'Enter') go(e); }; });
    box.querySelectorAll('[data-owdh]').forEach(a => a.onclick = e => { e.stopPropagation(); location.hash = APP.href('crm-order?date=' + a.dataset.owdh); });
    box.querySelectorAll('[data-owe]').forEach(sp => {
      const start = e => {
        if (e) e.stopPropagation(); if (sp.dataset.on) return; sp.dataset.on = '1';
        const [pi, ri, di] = sp.dataset.owe.split('|').map(Number), p = flat[pi], r = p.listMealRow[ri], m = r.listCell[di];
        const cur = has(m.quantity) ? Number(m.quantity) : has(m.forecast) ? Number(m.forecast) : '';
        const inp = document.createElement('input'); inp.className = 'input ow3-in'; inp.inputMode = 'numeric'; inp.value = cur; inp.dataset.owei = sp.dataset.owe; inp.setAttribute('aria-label', `Số suất ${mealLbl(r)} ${DOW[di]}`);
        sp.replaceWith(inp); inp.focus(); inp.select();
        let done = false;
        const finish = keep => {
          if (done) return; done = true; delete inp.dataset.owei;
          const v = inp.value.replace(/\D/g, '');
          if (!keep || v === '' || Number(v) === cur && has(m.quantity)) { drawOv(el, f, box); return; }
          drawOv(el, f, box); SP().saveTotal(p, r, di, Number(v));
        };
        inp.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); finish(true); } else if (e.key === 'Escape') { e.preventDefault(); finish(false); } });
        inp.addEventListener('blur', () => { if (!SP().drawing()) finish(true); });
        inp.addEventListener('click', e => e.stopPropagation());
      };
      sp.onclick = start;
      sp.onkeydown = e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); start(e); } };
    });
  }
  function bindRowBtns(el, f, root, flat) {
    root.querySelectorAll('[data-owa]').forEach(b => b.onclick = e => {
      e.stopPropagation(); const [act, i] = b.dataset.owa.split('|'), p = flat[+i]; if (!p) return;
      if (act === 'send') sendDialog(el, f, [p]);
      else if (act === 'conf') confirmDialog(el, f, [p], false);
      else if (act === 'edit') confirmDialog(el, f, [p], true);
      else openPoint(p);
    });
  }

  // ---------- Trang chi tiết điểm giao (DKT-2.4, D-177 f) ----------
  function detailPage(el, f) {
    el.innerHTML = `<div class="breadcrumb"><a class="bc-home" href="${APP.href(APP.home())}" aria-label="Trang chủ" title="Trang chủ">${I('home')}</a><span>›</span><span>${esc(f.grp)}</span><span>›</span><a href="javascript:void 0" data-owback>${esc(f.name)}</a><span>›</span><strong id="owDNo">…</strong></div>
      <div class="ow4-dh"><button class="btn sm" data-owback title="Về danh sách (giữ tab, bộ lọc, tuần)">‹ Danh sách</button><div class="ow4-dt"><h1 id="owDT">…</h1><div class="small muted" id="owDM"></div></div><span class="grow"></span><div class="dp-nav" id="owDNav"></div><div class="row-flex ow4-dact heading-actions" id="owDAct"></div></div>
      <div class="card panel dl-card dl-in ow4-card"><div class="tabs dl-tabs" role="tablist"><button type="button" class="tab" data-owdt="num">Số theo menu</button><button type="button" class="tab" data-owdt="hist">Lịch sử</button></div><div id="owBody" class="ow4-pad"></div></div>`;
    el.querySelectorAll('[data-owback]').forEach(b => b.onclick = () => { if (st.dirty && !window.confirm('Có số chưa lưu – bỏ qua và về danh sách?')) return; backToList(); });
    el.querySelectorAll('[data-owdt]').forEach(b => b.onclick = () => { st.dtab = b.dataset.owdt; drawDetail(el, f); });
    drawDetail(el, f);
  }
  // UI-HEAD-1: nút thao tác của trang chi tiết nằm ở đầu trang, bên phải, ngang tiêu đề (khuôn chung c360-head / heading-actions – tối đa 3 nút + ⋯).
  // tools = nút của tab đang mở (tab Số theo menu: Xác nhận / Lưu nháp / Chép / In phiếu); sau đó là nút theo tình huống của điểm giao (Gửi khách…).
  function setActs(el, f, p, tools) {
    const act = el.querySelector('#owDAct'); if (!act) return;
    const flat = points();
    delete act.dataset.rc;
    act.innerHTML = tools + rowBtn(p, flat.findIndex(x => x.deliveryLocationId === p.deliveryLocationId), canEditOf(f), true);
    bindRowBtns(el, f, act, flat);
  }
  function curPoint() { return points().find(x => x.deliveryLocationId === st.det) || null; }
  function drawDetail(el, f) {
    const box = el.querySelector('#owBody'); if (!box || !el.querySelector('#owDT')) return;
    el.querySelectorAll('[data-owdt]').forEach(t => t.classList.toggle('active', t.dataset.owdt === st.dtab));
    if (!st.ov) { box.innerHTML = '<div class="muted small">Đang tải…</div>'; return; }
    const p = curPoint();
    if (!p) { el.querySelector('#owDT').textContent = 'Không tìm thấy điểm giao'; el.querySelector('#owDNo').textContent = ''; box.innerHTML = `<div class="empty">Điểm giao không có trong tuần ${weekText()} (chưa có hợp đồng hiệu lực).</div>`; return; }
    const flat = points(), vis = visible(), list = vis.some(x => x.deliveryLocationId === p.deliveryLocationId) ? vis : flat, k = list.findIndex(x => x.deliveryLocationId === p.deliveryLocationId);
    el.querySelector('#owDNo').textContent = p.locationName || '';
    el.querySelector('#owDT').textContent = p.locationName || '';
    document.title = (p.locationName || '') + ' · ' + f.name + ' | DELI-CARE';
    el.querySelector('#owDM').innerHTML = `${esc(p.customerName || '')} · Tuần ${weekText()} · <span class="ow3-dot" style="background:${CF_DOT[p.confirmState] || '#C9CFC6'}"></span> ${esc(p.confirmText || '')} · <b>${U.num(ptTotal(p))}</b> suất`;
    const nav = el.querySelector('#owDNav'), go = j => { if (st.dirty && !window.confirm('Có số chưa lưu – bỏ qua và chuyển điểm?')) return; openPoint(list[j]); };
    nav.innerHTML = list.length > 1 ? `<button class="btn sm icon" data-owdn="-1" ${k <= 0 ? 'disabled' : ''} title="Điểm trước" aria-label="Điểm trước">‹</button><span class="small muted">${k + 1} / ${list.length}</span><button class="btn sm icon" data-owdn="1" ${k >= list.length - 1 ? 'disabled' : ''} title="Điểm sau" aria-label="Điểm sau">›</button>` : '';
    nav.querySelectorAll('[data-owdn]').forEach(b => b.onclick = () => go(k + Number(b.dataset.owdn)));
    setActs(el, f, p, '');
    if (st.dtab === 'hist') drawHist(el, f, box, p); else drawPoint(el, f, box, p);
  }

  // ---------- Trang chi tiết – tab Số theo menu (MENU-SET-3; nội dung tab "Nhập số theo điểm giao" cũ) ----------
  function loadPoint(el, f, p, force) {
    const key = [p.customerId, p.deliveryLocationId, st.week].join('|');
    if (!force && st.dataKey === key) return;
    st.dataKey = key; st.data = null;
    Store.query('Order/GetWeek', { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week }).then(x => {
      if (st.dataKey !== key || !el.isConnected) return;
      if (!x.ok || !x.data) { UI.toast(x.message || 'Không tải được lưới tuần', 'err'); return; }
      st.data = x.data; fill(); st.dirty = false; if (st.det && st.dtab === 'num') drawDetail(el, f);
    });
  }
  function fill() { st.qty = {}; st.src = {}; (st.data.listRow || []).forEach((r, ri) => r.listCell.forEach((c, di) => { st.qty[cellKey(ri, di)] = Number(c.quantity) || 0; })); }
  function groups() {
    const out = []; (st.data.listRow || []).forEach((r, ri) => { const k = r.contractMealId + '|' + (r.shiftId || ''); let g = out.find(x => x.k === k); if (!g) { g = { k, r, rows: [] }; out.push(g); } g.rows.push({ r, ri }); });
    return out;
  }
  function totals() {
    const day = Array(7).fill(0), money = Array(7).fill(0);
    (st.data.listRow || []).forEach((r, ri) => r.listCell.forEach((c, di) => { const v = Number(st.qty[cellKey(ri, di)]) || 0; day[di] += v; money[di] += v * (Number(c.unitPrice) || 0); }));
    return { day, money };
  }
  const warn = (v, avg) => has(avg) && avg > 0 && v > 0 && Math.abs(v - avg) / avg > 0.3;
  function drawPoint(el, f, box, p) {
    const canEdit = canEditOf(f);
    loadPoint(el, f, p, false);
    const nav = '';
    setActs(el, f, p, `${canEdit ? `<button class="btn primary" id="owConfPt">${I('check')} Xác nhận điểm này</button>${st.dirty ? `<button class="btn orange" id="owSaveAll">${I('ok')} Lưu nháp các ô đã điền</button>` : ''}<button class="btn" id="owCopy" title="Mỗi bữa, mỗi thứ lấy số của tuần gần nhất có số (bếp / khách nghỉ thì lùi tiếp); tổng mọi menu ghi vào menu chính">${I('history')} Chép số tuần gần nhất</button><button class="btn" id="owCopySet">${I('history')} Lấy menu riêng tuần trước</button><button class="btn" id="owMkPt" title="Mở hộp Đổi menu cả khách với menu của điểm đang xem">Áp cho điểm khác</button>` : ''}<button class="btn" id="owPrint">${I('down')} In phiếu</button>`);
    const d = st.data;
    if (!d) { box.innerHTML = nav + '<div class="muted small">Đang tải lưới tuần…</div>'; bindNav(el, f, box, p); return; }
    if (!d.listRow.length) { box.innerHTML = nav + `<div class="notice warn">${I('alert')}<div>${esc((d.listWarning || [])[0] || 'Khách chưa có hợp đồng hiệu lực trong tuần này.')}</div></div>`; bindNav(el, f, box, p); return; }
    const t = totals();
    // TDM-4 (D-224 g): bữa chưa có món → cảnh báo đỏ (vẫn nhập được); bữa Không phục vụ khóa ô.
    let h = ((d.listNoDish || []).length ? `<div class="notice danger mb">${I('alert')}<div><b>Bữa chưa có món:</b> ${d.listNoDish.map(esc).join(' · ')} – vẫn nhập suất được, báo Kinh doanh / COO bổ sung món trước 18:00 hôm trước.</div></div>` : '') + `<div class="table-wrap"><table class="table dc-table ow-grid"><colgroup><col class="ow-c0">${d.listDay.map(() => '<col>').join('')}</colgroup><thead><tr><th class="ow-first">Bữa / menu</th>${d.listDay.map((x, di) => `<th class="${x.locked ? 'ow-lock' : ''}" title="${esc(x.lockReason || '')}">${DOW[di]} ${U.date(x.mealDate).slice(0, 5)}${x.locked ? ' <span class="badge gray">Khóa</span>' : ''}${x.orderNumber ? `<span class="ow-ord"><a href="javascript:void 0" data-ow-order="${x.orderId}">${esc(x.orderNumber)}</a></span><span class="small muted">${esc(x.statusName || '')}</span>` : ''}${has(x.pendingQuantity) ? `<span class="small" title="${esc(pendTip(x))}">⏳ chờ duyệt → ${U.num(x.pendingQuantity)}</span>` : ''}</th>`).join('')}</tr></thead><tbody>`;
    groups().forEach(g => {
      const price = g.r.listCell.map(c => c.unitPrice).find(v => v != null), closed = st.collapsed.has(g.k);
      const gsum = di => g.rows.reduce((a, x) => a + (Number(st.qty[cellKey(x.ri, di)]) || 0), 0);
      h += `<tr class="ow-meal ow-meal-h${closed ? ' closed' : ''}" data-owg="${esc(g.k)}"><td class="ow-first"><span class="fw-chev">▾</span> ${esc(mealName(g.r))}${g.r.shiftName && g.r.shiftName.toLowerCase() !== mealName(g.r).toLowerCase() ? ` <span class="small muted">· ca ${esc(g.r.shiftName)}</span>` : ''}<div class="small muted" style="font-weight:400">${price != null ? U.money(price) + '/suất · ' + (d.fcTargetPct ? 'trần FC ' + U.money(Math.round(price * d.fcTargetPct / 100)) + ' · ' : '') : ''}${g.rows.length > 1 ? g.rows.length + ' menu' : '1 menu'}</div>${canEdit && g.rows.some(x => x.r.isDefault && x.r.menuOptionNo) && d.listDay.some((x, di) => !x.locked && g.rows.some(y => y.r.isDefault && y.r.listCell[di].available)) ? `<button type="button" class="btn sm ow-addset" data-owadd="${esc(g.k)}" title="Thêm menu khác cho bữa này – số suất chuyển từ menu mặc định, tổng bữa không đổi">+ Thêm menu</button>` : ''}</td>${d.listDay.map((_, di) => `<td class="num" data-ows="${esc(g.k)}|${di}"><b>${U.num(gsum(di))}</b></td>`).join('')}</tr>`;
      if (closed) return;
      g.rows.forEach(({ r, ri }) => {
        // NLC-4 (D-229 g): tuần nhiều lựa chọn – hàng mặc định = Menu chính / Lựa chọn 1; hàng lựa chọn của tuần ghi tên lựa chọn.
        const lcName = d.lcWeek ? (r.listCell.find(c => c.setName) || {}).setName : '';
        h += `<tr class="${r.isDefault ? '' : 'ow-extra'}"><td class="ow-first">${r.menuOptionNo ? (r.isDefault ? (d.lcWeek ? `${esc(lcName || 'Menu chính')}<div class="small muted" style="font-weight:400">mặc định của khách</div>` : 'Mặc định<div class="small muted" style="font-weight:400">theo thực đơn tuần</div>') : d.lcWeek && r.listCell.some(c => c.isWeekOption) ? `${esc(lcName)}<div class="small muted" style="font-weight:400">lựa chọn của tuần</div>` : (() => { const ns = [...new Set(r.listCell.filter(c => c.setName && Number(c.quantity) > 0).map(c => c.setName))]; return ns.length === 1 ? `${esc(ns[0])}<div class="small muted" style="font-weight:400">menu thêm</div>` : 'Menu thêm'; })()) : 'Chưa có thực đơn'}</td>${r.listCell.map((c, di) => {
          if (!c.available) return '<td class="ow-cell ow-na"><span class="muted">–</span></td>';
          const v = st.qty[cellKey(ri, di)] || 0, w = warn(v, c.average4Weeks);
          const tip = (c.setName ? c.setName + ': ' : '') + (c.dishText || '') + (has(c.fcPct) ? ` · FC ${U.num(c.fcPct, 1)}% giá khách${c.fcOver ? ' – vượt mục tiêu ' + U.num(st.data.fcTargetPct) + '%' : ''}` : '') + (has(c.average4Weeks) ? ' · TB 4 tuần ' + U.num(c.average4Weeks) : '') + (w ? ' · ⚠ lệch > 30%' : '');
          const fc = has(c.fcPct) ? `<span class="ow-fc${c.fcOver ? ' over' : ''}">FC ${U.num(c.fcPct, 0)}%</span>` : '';
          return `<td class="ow-cell ${c.locked ? 'ow-lock' : ''}" title="${esc(tip)}"><div class="row-flex" style="flex-wrap:nowrap;gap:3px;justify-content:center">${w ? '<span class="ow-warn" aria-label="Lệch hơn 30% so trung bình 4 tuần">⚠</span>' : ''}<input class="input ow-qty" inputmode="numeric" data-ow="${cellKey(ri, di)}" value="${v || ''}" ${c.locked || !canEdit ? 'disabled' : ''}></div>${st.src && st.src[cellKey(ri, di)] ? `<div class="small muted" title="Thứ này tuần gần hơn không có số – lấy từ ngày ${U.date(st.src[cellKey(ri, di)])}">lấy từ ${U.date(st.src[cellKey(ri, di)]).slice(0, 5)}</div>` : ''}${fc}${c.setName && !(d.lcWeek && (r.isDefault || c.isWeekOption)) ? `<div class="ow-set">${esc(c.setName)}</div>` : ''}${c.noServe ? '<div class="ow-dish">' + UI.tag('Không phục vụ', 'gray') + '</div>' : c.noDish ? '<div class="ow-dish">' + UI.tag('Chưa có món', 'red') + '</div>' : `<div class="ow-dish">${esc(c.dishText || (r.menuOptionNo ? '' : 'Chưa có thực đơn'))}</div>`}</td>`;
        }).join('')}</tr>`;
      });
    });
    h += `<tr class="ow-tot"><td class="ow-first">Tổng suất</td>${t.day.map((v, di) => `<td class="num" data-owt="${di}">${U.num(v)}</td>`).join('')}</tr>`;
    h += `<tr class="ow-tot"><td class="ow-first">Thành tiền</td>${t.money.map((v, di) => `<td class="num" data-owmn="${di}">${U.num(v, 0)}</td>`).join('')}</tr></tbody></table></div>`;
    box.innerHTML = nav + h + `<div class="small muted mt">Mỗi ô = số suất của menu; chữ nhỏ = tên menu + món (rê chuột xem đủ + FC + TB 4 tuần). "+ Thêm menu" chuyển suất từ Mặc định sang menu khác (tối đa ${U.num(d.maxSetsPerMeal || 3)} menu / bữa); sửa số menu thêm thì Mặc định tự bù, về 0 = bỏ menu đó. FC so với giá khách – chỉ cảnh báo. ⚠ lệch &gt; 30% so TB 4 tuần cùng thứ – chỉ cảnh báo. Gõ số rồi rời ô = lưu Nháp. Ngày đã chốt khóa – sửa qua "Yêu cầu thay đổi sau giờ chốt".</div>`;
    bindNav(el, f, box, p);
    bindGrid(el, f, box, p);
  }
  function cellsOf(filterFn) {
    const out = [];
    st.data.listRow.forEach((r, ri) => r.listCell.forEach((c, di) => { if (c.locked || !c.available || (filterFn && !filterFn(ri, di))) return; out.push({ mealDate: String(c.mealDate).slice(0, 10), contractMealId: r.contractMealId, shiftId: r.shiftId || null, menuOptionNo: r.menuOptionNo || null, quantity: Number(st.qty[cellKey(ri, di)]) || 0 }); }));
    return out;
  }
  function save(el, f, p, cells, confirm, zeroReasonCode) {
    return Store.act('Order/SaveWeek', { json: { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week, confirm, zeroReasonCode: zeroReasonCode || null, listCell: cells }, tables: ['Order', 'OrderLine', 'ApprovalRequest'], quiet: !confirm }).then(r => {
      if (!r.ok || !r.data) { if (!confirm) UI.toast(esc(r.message || 'Không lưu được'), 'err'); return r; }
      const bad = (r.data.listDay || []).filter(x => ['ERROR', 'APPROVAL', 'SKIPPED'].includes(x.action) && x.message);
      if (r.data.week) { st.data = r.data.week; fill(); st.dirty = false; }
      if (bad.length) UI.toast(bad.map(x => U.date(x.mealDate).slice(0, 5) + ': ' + esc(x.message)).join('<br>'), 'warn');
      else UI.toast(confirm ? esc((r.res && r.res.responseMessage) || 'Đã xác nhận') : 'Đã lưu Nháp', 'ok');
      loadOv(el, f, true); st.hist = null; st.histKey = '';
      return r;
    });
  }
  function bindNav(el, f, box, p) {
    const b = s => el.querySelector('#owDAct ' + s); // nút ở đầu trang (UI-HEAD-1)
    b('#owPrint').onclick = () => Store.download('Order/ExportWeekSlip', { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week });
    if (!st.data) return;
    const pull = (path, msg) => Store.query(path, { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week }).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không lấy được số'), 'err');
      let n = 0;
      (x.data.listRow || []).forEach(r => { const ri = st.data.listRow.findIndex(y => y.contractMealId === r.contractMealId && (y.shiftId || null) === (r.shiftId || null) && (y.menuOptionNo || null) === (r.menuOptionNo || null)); if (ri < 0) return;
        r.listCell.forEach((c, di) => { const own = st.data.listRow[ri].listCell[di]; if (own.locked || !own.available || !(Number(c.quantity) > 0) || (Number(st.qty[cellKey(ri, di)]) || 0) > 0) return; st.qty[cellKey(ri, di)] = Number(c.quantity); if (c.copySourceDate) (st.src = st.src || {})[cellKey(ri, di)] = c.copySourceDate; n++; }); });
      st.dirty = n > 0; UI.toast(n ? `${msg}: điền ${n} ô trống – bấm "Lưu nháp các ô đã điền"` : esc((x.data.listWarning || [])[0] || 'Không có số để điền vào ô trống'), n ? 'ok' : 'warn'); draw(el, f);
    });
    if (b('#owCopy')) b('#owCopy').onclick = () => pull('Order/CopyPreviousWeek', 'Chép số tuần gần nhất');
    if (b('#owCopySet')) b('#owCopySet').onclick = () => copySetsDialog(el, f, p);
    if (b('#owMkPt')) b('#owMkPt').onclick = () => mkFromPoint(el, f, p);
    if (b('#owSaveAll')) b('#owSaveAll').onclick = () => save(el, f, p, cellsOf(), false);
    if (b('#owConfPt')) b('#owConfPt').onclick = () => {
      const cells = cellsOf(), total = cells.reduce((a, c) => a + c.quantity, 0);
      // FIX-E2E-1.4 (#51): cả tuần 0 suất → cảnh báo + bắt chọn lý do (máy chủ kiểm lại, ghi nhật ký điểm giao).
      if (!total) return UI.modal({ title: 'Cả tuần 0 suất', size: 'sm',
        body: `<div class="notice warn"><div><div>Điểm <b>${esc(p.locationName)}</b> chưa có suất nào trong tuần – không đơn nào được tạo. Nếu khách thật sự không ăn, chọn lý do để ghi nhận; nếu chưa có số, bấm Hủy và nhập số.</div></div></div><div class="field mt"><label>Lý do *</label><select class="select" id="owZr"><option value="">— Chọn lý do —</option>${((Store.refList && Store.refList('OrderZeroWeekReason')) || []).map(z => `<option value="${esc(z.code)}">${esc(z.name || z.code)}</option>`).join('')}</select></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="owZrGo">Xác nhận 0 suất</button>',
        onMount: (m, close) => m.querySelector('#owZrGo').onclick = () => { const z = m.querySelector('#owZr').value; if (!z) return UI.toast('Chọn lý do tuần 0 suất', 'err'); save(el, f, p, cells, true, z).then(r => { if (r && r.ok) close(); }); } });
      UI.confirm(`Xác nhận <b>${esc(p.locationName)}</b>: ${U.num(total)} suất cả tuần. Mỗi ngày có số → 1 đơn <b>Đã xác nhận</b>; ngày đã chốt bỏ qua.`, () => save(el, f, p, cells, true), { ok: 'Xác nhận điểm này' });
    };
    box.querySelectorAll('[data-owadd]').forEach(b2 => b2.onclick = e => { e.stopPropagation(); addSetDialog(el, f, p, b2.dataset.owadd); });
    box.querySelectorAll('[data-owg]').forEach(tr => tr.onclick = () => { const k = tr.dataset.owg; st.collapsed.has(k) ? st.collapsed.delete(k) : st.collapsed.add(k); draw(el, f); });
    box.querySelectorAll('[data-ow-order]').forEach(a => a.onclick = () => APP.openDetail('Order', a.dataset.owOrder));
  }
  function bindGrid(el, f, box, p) {
    box.querySelectorAll('[data-ow]').forEach(inp => {
      const [ri, di] = inp.dataset.ow.split('|').map(Number);
      inp.addEventListener('input', () => {
        inp.value = inp.value.replace(/\D/g, ''); st.qty[inp.dataset.ow] = Number(inp.value) || 0;
        const t = totals();
        t.day.forEach((v, k) => { const a = box.querySelector(`[data-owt="${k}"]`); if (a) a.textContent = U.num(v); const m = box.querySelector(`[data-owmn="${k}"]`); if (m) m.textContent = U.num(t.money[k], 0); });
        groups().forEach(g => { const c = box.querySelector(`[data-ows="${g.k}|${di}"]`); if (c) c.innerHTML = `<b>${U.num(g.rows.reduce((a, x) => a + (Number(st.qty[cellKey(x.ri, di)]) || 0), 0))}</b>`; });
      });
      inp.onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); inp.blur(); } };
      // Lưu Nháp khi rời ô: gửi cả ngày đó (mọi lựa chọn) để đơn trong ngày đúng số.
      inp.onchange = () => {
        const row = st.data.listRow[ri], orig = Number(row.listCell[di].quantity) || 0, v = Number(st.qty[inp.dataset.ow]) || 0;
        if (v === orig) return;
        // MENU-SET-3: ô menu thêm → SaveWeekSet (Mặc định tự bù; 0 = bỏ menu). Còn ô khác chưa lưu thì lưu cả ngày như cũ.
        if (!row.isDefault && row.menuOptionNo && !dirtyOther(ri, di)) return saveSet(el, f, p, { mealDate: String(row.listCell[di].mealDate).slice(0, 10), contractMealId: row.contractMealId, shiftId: row.shiftId || null, menuOptionNo: row.menuOptionNo, quantity: v });
        save(el, f, p, cellsOf((r2, d2) => d2 === di), false);
      };
    });
  }

  // ---------- MENU-SET-3: thêm / sửa menu thêm ----------
  // Còn ô khác (ngoài ô đang sửa) đã gõ mà chưa lưu → không gọi SaveWeekSet (máy chủ tính Mặc định theo số đã lưu).
  function dirtyOther(ri0, di0) {
    return st.data.listRow.some((r, ri) => r.listCell.some((c, di) => !(ri === ri0 && di === di0) && c.available && !c.locked && (Number(st.qty[cellKey(ri, di)]) || 0) !== (Number(c.quantity) || 0)));
  }
  function saveSet(el, f, p, body) {
    return Store.act('Order/SaveWeekSet', { json: Object.assign({ customerId: p.customerId, deliveryLocationId: p.deliveryLocationId }, body), tables: ['Order', 'OrderLine', 'ApprovalRequest', 'Menu', 'MenuLine'], quiet: true }).then(r => {
      if (!r.ok || !r.data) { UI.toast(esc(r.message || 'Không lưu được'), 'err'); if (st.data) { fill(); draw(el, f); } return r; }
      const bad = (r.data.listDay || []).filter(x => ['ERROR', 'APPROVAL', 'SKIPPED'].includes(x.action) && x.message);
      if (r.data.week) { st.data = r.data.week; fill(); st.dirty = false; }
      UI.toast(bad.length ? bad.map(x => esc(x.message)).join('<br>') : esc((r.res && r.res.responseMessage) || 'Đã lưu'), bad.length ? 'warn' : 'ok');
      loadOv(el, f, true); st.hist = null; st.histKey = ''; draw(el, f);
      return r;
    });
  }
  // ---------- MKT-3 (D-227 a – i): Đổi menu cả khách – bữa → menu từng ngày → số suất → điểm giao → Xem trước (máy chủ kiểm từng ô) → Áp dụng → Hoàn tác ----------
  const MK_TABLES = ['Order', 'OrderLine', 'ApprovalRequest', 'Menu', 'MenuLine'];
  const MK_MEALS = ['SANG', 'TRUA', 'TOI', 'DEM'];
  // YCD (mockup C, D-230 m): lý do có sẵn khi xin Tổng giám đốc – thêm suất / đổi menu; ngoài ra ghi lý do khác.
  const YCD_REASONS = ['Công nhân ca nặng', 'Khách phản ánh suất ít', 'Có người không ăn được món này', 'Khách giữ yêu cầu sau khi thương lượng'];
  function mkMeals(cusId) {
    const out = [];
    points().filter(p => p.customerId === cusId).forEach(p => (p.listMealRow || []).forEach(r => { const k = String(r.mealType || '').toUpperCase(); if (k && !out.some(x => x.k === k)) out.push({ k, n: mealLbl(r) }); }));
    return out.sort((a, b) => MK_MEALS.indexOf(a.k) - MK_MEALS.indexOf(b.k));
  }
  // preset: { meal, day: { 'yyyy-MM-dd': setId | 'DEF' }, except: điểm giao đang xem (bỏ tích sẵn) } – từ nút "Áp cho điểm khác".
  function mkDialog(el, f, cusId, preset) {
    const meals = mkMeals(cusId);
    if (!meals.length) return UI.toast('Khách chưa có bữa nào trong hợp đồng tuần này', 'warn');
    const cus = points().find(p => p.customerId === cusId) || {};
    const F = { meal: preset && meals.some(x => x.k === preset.meal) ? preset.meal : (meals.find(x => x.k === 'TRUA') || meals[0]).k, day: Object.assign({}, (preset && preset.day) || {}), mode: 'ALL', part: {}, pts: null, ow: false, step: 1, meta: null, pv: null, qk: '', why: '' };
    let M = null, closeM = () => {};
    // YCD-2: hộp mở từ bước 3 Kế hoạch tuần (APP.owMenuDialog) → báo lại bước 3 thay vì tải lại màn Đăng ký suất tuần.
    const fin = () => (preset && preset.done ? preset.done() : loadOv(el, f, true));
    const dd = d => U.date(U.day(d)).slice(0, 5);
    const body = () => ({
      customerId: cusId, weekStart: st.week, mealType: F.meal, mode: F.mode, overwrite: F.ow,
      listDay: Object.entries(F.day).filter(([, v]) => v).map(([d, v]) => ({ mealDate: d, setId: v === 'DEF' ? null : v, toDefault: v === 'DEF' })),
      listPart: F.mode === 'PART' ? Object.entries(F.part).filter(([, v]) => Number(v) > 0).map(([id, v]) => ({ deliveryLocationId: id, quantity: Number(v) })) : [],
      listLocationId: [...(F.pts || [])],
      reason: String(F.why || '').trim() || null,
    });
    const loadMeta = () => {
      F.meta = null; paint();
      Store.act('Order/PreviewChangeMenu', { json: { customerId: cusId, weekStart: st.week, mealType: F.meal }, quiet: true }).then(r => {
        if (!M || !M.isConnected) return;
        if (!r.ok || !r.data) { UI.toast(esc(r.message || 'Không tải được thông tin đổi menu'), 'err'); closeM(); return; }
        F.meta = r.data;
        if (!F.pts) F.pts = new Set(r.data.listPoint.filter(p => !p.reason && !(preset && preset.except === p.deliveryLocationId) && !(preset && preset.only && preset.only !== p.deliveryLocationId)).map(p => p.deliveryLocationId));
        Object.keys(F.day).forEach(d => { const dm = r.data.listDay.find(x => U.day(x.mealDate) === d); if (!dm || dm.reason) delete F.day[d]; });
        // NLC-4 (D-229 h): tuần nhiều lựa chọn – điền sẵn menu phụ 1 (lựa chọn đầu danh sách) cho mọi ngày có lựa chọn đó, toàn bộ suất → thường chỉ Xem trước rồi Áp dụng.
        const w1 = r.data.lcWeek && (r.data.listSet || []).find(s => s.isWeekOption);
        if (w1 && !Object.keys(F.day).length && !(preset && preset.day)) r.data.listDay.forEach(x => { if (!x.reason && (x.listWeekOptionKey || []).includes(w1.setId) && ((x.listLocationWithQty || []).some(l => F.pts.has(l)) || !r.data.listDay.some(y => (y.listLocationWithQty || []).some(l => F.pts.has(l))))) F.day[U.day(x.mealDate)] = w1.setId; });
        if (w1 && !F.qk) F.qk = w1.setId;
        paint();
        // YCD-2: mở từ ô của bước 3 (đã chọn menu cho một điểm × ngày) → vào thẳng Xem trước.
        if (preset && preset.auto && Object.values(F.day).some(Boolean) && F.pts.size) { preset.auto = false; preview(); }
      });
    };
    // NLC-4: tuần nhiều lựa chọn – nhóm "Lựa chọn của tuần" đứng đầu (ngày không có lựa chọn đó: không chọn được), rồi menu soạn sẵn (= menu riêng của khách).
    const setOpt = (s, v, dm) => { const off = s.isWeekOption && dm && !(dm.listWeekOptionKey || []).includes(s.setId); return `<option value="${s.setId}" ${v === s.setId ? 'selected' : ''} ${off ? 'disabled' : ''}>${esc(s.name || s.code || '')}${off ? ' (ngày này không có)' : has(s.fcPct) ? ' · FC ' + U.num(s.fcPct, 1) + '%' : ''}${s.over ? ' (vượt mục tiêu)' : ''}</option>`; };
    const setOpts = (dm, v, first) => {
      const all = (F.meta.listSet || []).filter(s => !dm || s.setId !== dm.defaultSetId), wk = all.filter(s => s.isWeekOption), own = all.filter(s => !s.isWeekOption);
      const def = F.meta.lcWeek ? 'Về ' + String(dm && dm.defaultSetName || 'menu chính').toLowerCase() : 'Về menu mặc định';
      return `<option value="">${first || 'Giữ nguyên'}</option>${dm ? `<option value="DEF" ${v === 'DEF' ? 'selected' : ''}>${esc(def)}</option>` : ''}`
        + (wk.length ? `<optgroup label="Lựa chọn của tuần">${wk.map(s => setOpt(s, v, dm)).join('')}</optgroup><optgroup label="Menu riêng của khách">${own.map(s => setOpt(s, v, dm)).join('')}</optgroup>` : own.map(s => setOpt(s, v, dm)).join(''));
    };
    const ptTag = p => [p.confirmed ? UI.tag('Đã xác nhận', 'ok') : '', p.hasOwn ? UI.tag('Đã có menu riêng', 'warn') : '', p.reason ? UI.tag(p.reason, 'gray') : ''].join(' ');
    function step1() {
      const d = F.meta, nDay = Object.values(F.day).filter(Boolean).length, nPt = (F.pts || new Set()).size;
      const b = `<h6 class="ow-mkh">1. Bữa</h6><div class="ow-mkseg" role="group" aria-label="Bữa">${meals.map(x => `<button type="button" class="btn sm${x.k === F.meal ? ' primary' : ''}" data-mkm="${x.k}" aria-pressed="${x.k === F.meal}">${esc(x.n)}</button>`).join('')}</div>`
        + `<h6 class="ow-mkh">2. Menu từng ngày</h6><div class="ow-mkq"><select class="select" id="mkQk" aria-label="Menu dùng cho mọi ngày">${setOpts(null, F.qk, 'Chọn một menu cho mọi ngày…')}</select><button type="button" class="btn" id="mkFill">Điền mọi ngày</button><button type="button" class="btn" id="mkPrev" ${(d.listPrevious || []).length ? '' : 'disabled title="Tuần trước khách không ăn menu khác"'}>Lấy menu tuần trước</button></div>`
        + `<div class="ow-mkdg"><div class="h"><span>Ngày</span><span>${d.lcWeek ? 'Đang ăn' : 'Theo thực đơn tuần'}</span><span>Đổi sang</span></div>${d.listDay.map(x => { const k = U.day(x.mealDate); return `<div class="${F.day[k] ? 'ch' : ''}"><b>${esc(x.dayName || '')} ${dd(k)}</b><span>${x.defaultSetName ? esc(x.defaultSetName) + (x.defaultDishText ? `<span class="small muted d">${esc(x.defaultDishText)}</span>` : '') : '<span class="muted">–</span>'}</span>${x.reason ? `<span>${UI.tag(x.reason, 'gray')}</span>` : `<select class="select" data-mkd="${k}" aria-label="Menu ${esc(x.dayName || '')} ${dd(k)}">${setOpts(x, F.day[k] || '')}</select>`}</div>`; }).join('')}</div>`
        + `<h6 class="ow-mkh">3. Số suất</h6><div class="ow-mkrd"><label><input type="radio" name="mkMd" value="ALL" ${F.mode === 'ALL' ? 'checked' : ''}> Toàn bộ suất của bữa</label><label><input type="radio" name="mkMd" value="PART" ${F.mode === 'PART' ? 'checked' : ''}> Một phần – nhập số suất đổi cho từng điểm (mỗi ngày đã chọn)</label></div>`
        + `<h6 class="ow-mkh">4. Điểm giao</h6><div class="ow-mkpl">${d.listPoint.map(p => `<label><input type="checkbox" data-mkp="${p.deliveryLocationId}" ${F.pts && F.pts.has(p.deliveryLocationId) ? 'checked' : ''} ${p.reason ? 'disabled' : ''}><span class="n">${esc(p.locationName || '')} ${ptTag(p)}</span>${p.reason ? '' : F.mode === 'PART' ? `<input class="input" inputmode="numeric" data-mkq="${p.deliveryLocationId}" value="${esc(F.part[p.deliveryLocationId] || '')}" placeholder="suất" aria-label="Số suất đổi ${esc(p.locationName || '')}">` : `<span class="small muted">${U.num(p.typicalQuantity)} suất/ngày</span>`}</label>`).join('')}</div>`
        + `<label class="ow-mkow"><input type="checkbox" id="mkOw" ${F.ow ? 'checked' : ''}> Ghi đè cả điểm đã có menu riêng</label>`;
      const ft = `<span class="small grow">Đã chọn <b>${U.num(nDay)}</b> ngày · <b>${U.num(nPt)}</b> điểm giao</span><button class="btn" data-close>Hủy</button><button class="btn primary" id="mkNext" ${nDay && nPt ? '' : 'disabled'}>Xem trước</button>`;
      return [b, ft];
    }
    function step2() {
      const v = F.pv, days = v.listDay.filter(x => x.setId || x.toDefault), ids = [...new Set(v.listCell.map(c => c.deliveryLocationId))];
      const pts = v.listPoint.filter(p => ids.includes(p.deliveryLocationId));
      const cellOf = (id, k) => v.listCell.find(c => c.deliveryLocationId === id && U.day(c.mealDate) === k);
      // YCD-1 (D-230 k, m, n): ô sang menu phụ / menu ngoài thực đơn ở Trưa, Tối phải xin Tổng giám đốc – lý do bắt buộc; đơn và số mua chưa đổi tới khi duyệt.
      const need = Number(v.needApprovalCount) || 0, now = Math.max(0, (Number(v.changeCount) || 0) - need);
      const ask = need ? `<div class="notice warn mb">${I('alert')}<div><b>${U.num(need)} ô phải được Tổng giám đốc duyệt.</b> Đơn và số mua chưa đổi tới khi được duyệt; quá 20:00 hôm trước ngày giao thì yêu cầu tự hết hạn.</div></div>`
        + `<div class="ow-why mb"><div class="small"><b>Lý do</b> (bắt buộc)</div><div class="ow-mkseg" role="group" aria-label="Lý do có sẵn">${YCD_REASONS.map(t => `<button type="button" class="btn sm${F.why === t ? ' primary' : ''}" data-mkw="${esc(t)}" aria-pressed="${F.why === t}">${esc(t)}</button>`).join('')}</div><input class="input mt" id="mkWhy" value="${esc(F.why)}" placeholder="Hoặc ghi lý do khác" aria-label="Lý do đổi menu"></div>` : '';
      const b = (v.listWarning || []).map(w => `<div class="notice warn mb">${I('alert')}<div>${esc(w)}</div></div>`).join('') + ask
        + `<div class="table-wrap"><table class="table dc-table ow-mkpv"><thead><tr><th class="l">Điểm giao</th>${days.map(x => `<th>${esc(x.dayName || '')} ${dd(x.mealDate)}<div class="small muted">${x.toDefault ? esc(v.lcWeek ? x.defaultSetName || 'Menu chính' : 'Mặc định') : esc(x.setName || '')}${has(x.fcPct) ? ' · FC ' + U.num(x.fcPct, 1) + '%' : ''}</div></th>`).join('')}</tr></thead><tbody>${pts.map(p => `<tr><td class="l"><b>${esc(p.locationName || '')}</b></td>${days.map(x => { const c = cellOf(p.deliveryLocationId, U.day(x.mealDate)); if (!c) return '<td></td>'; return `<td>${c.ok ? UI.tag(U.num(c.quantity) + (Number(c.quantity) < Number(c.total) ? ' / ' + U.num(c.total) : ''), c.needApproval ? 'warn' : 'ok') + (c.needApproval ? '<div class="small muted">Chờ TGĐ duyệt</div>' : '') + (c.fromSuggestion ? '<div class="small muted">số gợi ý, lưu nháp</div>' : '') : `<span class="small muted">${esc(c.reason || '')}</span>`}</td>`; }).join('')}</tr>`).join('')}</tbody></table></div><div class="small muted mt">Nhãn xanh: số suất đổi ngay (đổi / tổng bữa).${need ? ' Nhãn cam: gửi Tổng giám đốc duyệt.' : ''} Chữ xám: bỏ qua, kèm lý do. Tổng suất, thành tiền và trạng thái xác nhận không đổi.</div>`;
      const go = need && now ? `Áp dụng ${U.num(now)} ô · gửi duyệt ${U.num(need)} ô` : need ? `Gửi duyệt ${U.num(need)} ô` : `Áp dụng ${U.num(v.changeCount)} ô`;
      const ft = `<span class="small grow">Đổi <b>${U.num(v.changeCount)}</b> ô · bỏ qua <b>${U.num(v.skipCount)}</b> ô</span><button class="btn" id="mkBack">Quay lại</button><button class="btn primary" id="mkGo" ${v.changeCount ? '' : 'disabled'}>${go}</button>`;
      return [b, ft];
    }
    function paint() {
      if (!M) return;
      const bd = M.querySelector('.modal-body'), ft = M.querySelector('.modal-footer'), sc = bd.scrollTop;
      const ttl = F.meta && F.meta.lcWeek ? (preset && preset.only ? 'Đổi menu – ' + (((F.meta.listPoint || []).find(p => p.deliveryLocationId === preset.only) || {}).locationName || '') + ' · ' : 'Đổi cả khách – ') : 'Đổi menu cả khách – ';
      M.querySelector('.modal-title').textContent = (F.step === 2 ? 'Xem trước – ' : ttl) + (cus.customerName || '') + (F.step === 2 ? ' · ' + ((meals.find(x => x.k === F.meal) || {}).n || '') : '');
      if (!F.meta) { bd.innerHTML = '<div class="muted small">Đang tải…</div>'; ft.innerHTML = '<button class="btn" data-close>Hủy</button>'; return; }
      const [b, t] = F.step === 2 && F.pv ? step2() : step1();
      bd.innerHTML = b; ft.innerHTML = t; bd.scrollTop = sc;
      const q = s => M.querySelector(s);
      if (F.step === 2) {
        q('#mkBack').onclick = () => { F.step = 1; paint(); };
        M.querySelectorAll('[data-mkw]').forEach(b => b.onclick = () => { F.why = b.dataset.mkw; paint(); });
        const wy = q('#mkWhy'); if (wy) wy.oninput = () => { F.why = wy.value; };
        q('#mkGo').onclick = () => {
          if (Number(F.pv.needApprovalCount) > 0 && !String(F.why || '').trim()) { UI.toast('Chọn hoặc ghi lý do để gửi Tổng giám đốc duyệt', 'warn'); if (wy) wy.focus(); return; }
          q('#mkGo').disabled = true; mkSend();
        };
        return;
      }
      M.querySelectorAll('[data-mkm]').forEach(b => b.onclick = () => { if (b.dataset.mkm === F.meal) return; F.meal = b.dataset.mkm; F.day = {}; F.pts = null; F.part = {}; F.qk = ''; loadMeta(); });
      q('#mkQk').onchange = e => { F.qk = e.target.value; };
      q('#mkFill').onclick = () => {
        if (!F.qk) return UI.toast('Chọn menu trước', 'warn');
        const wk = (F.meta.listSet || []).some(s => s.isWeekOption && s.setId === F.qk);
        F.meta.listDay.forEach(x => { if (!x.reason && x.defaultSetId !== F.qk && (!wk || (x.listWeekOptionKey || []).includes(F.qk))) F.day[U.day(x.mealDate)] = F.qk; }); paint();
      };
      q('#mkPrev').onclick = () => { let n = 0; (F.meta.listPrevious || []).forEach(x => { const k = U.day(x.mealDate), dm = F.meta.listDay.find(y => U.day(y.mealDate) === k); if (dm && !dm.reason && dm.defaultSetId !== x.setId) { F.day[k] = x.setId; n++; } }); paint(); UI.toast(n ? `Đã điền ${n} ngày khách ăn menu khác ở tuần trước – sửa lại được trước khi áp dụng` : 'Tuần trước không có ngày nào dùng được', n ? 'ok' : 'warn'); };
      M.querySelectorAll('[data-mkd]').forEach(s => s.onchange = () => { F.day[s.dataset.mkd] = s.value; paint(); });
      M.querySelectorAll('[name=mkMd]').forEach(r => r.onchange = () => { F.mode = r.value; paint(); });
      M.querySelectorAll('[data-mkp]').forEach(k => k.onchange = () => { k.checked ? F.pts.add(k.dataset.mkp) : F.pts.delete(k.dataset.mkp); paint(); });
      M.querySelectorAll('[data-mkq]').forEach(i => { i.onclick = e => e.preventDefault(); i.oninput = () => { F.part[i.dataset.mkq] = i.value.replace(/\D/g, ''); }; });
      q('#mkOw').onchange = e => { F.ow = e.target.checked; };
      q('#mkNext').onclick = preview;
    }
    // NLC-4: hai việc tách riêng – gửi yêu cầu (mkSend) rồi áp dụng (mkApplied). YCD-1 chèn bước duyệt: máy chủ trả "chờ duyệt" thì mkSend báo đã gửi, không gọi mkApplied.
    function mkSend() {
      Store.act('Order/ApplyChangeMenu', { json: body(), tables: MK_TABLES.concat(['MealSpecialRequest']), quiet: true }).then(r => {
        if (!r.ok || !r.data) { UI.toast(esc(r.message || 'Không áp dụng được'), 'err'); preview(); return; }
        // YCD-1: chỉ gửi duyệt (không ô nào áp ngay) → báo đã gửi, đơn chưa đổi.
        if (Number(r.data.pendingCount) > 0 && !Number(r.data.appliedCount)) { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã gửi Tổng giám đốc duyệt'), 'ok'); closeM(); st.dataKey = ''; fin(); return; }
        mkApplied(r);
      });
    }
    function mkApplied(r) {
      const bad = (r.data.listCell || []).filter(c => c.ok && !c.applied && c.error);
      UI.toast(esc((r.res && r.res.responseMessage) || 'Đã đổi menu') + (bad.length ? '<br>' + bad.slice(0, 5).map(c => esc((c.locationName || '') + ' ' + dd(c.mealDate) + ': ' + c.error)).join('<br>') : '') + '<br>Mở "Đơn hàng cả tuần" để xem lại.', bad.length ? 'warn' : 'ok');
      closeM(); st.dataKey = ''; st.hist = null; st.histKey = ''; fin();
    }
    function preview() {
      if (F.mode === 'PART' && !Object.values(F.part).some(v => Number(v) > 0)) return UI.toast('Nhập số suất đổi cho ít nhất một điểm giao', 'warn');
      const nx = M.querySelector('#mkNext, #mkGo'); if (nx) nx.disabled = true;
      Store.act('Order/PreviewChangeMenu', { json: body(), quiet: true }).then(r => {
        if (!M || !M.isConnected) return;
        if (!r.ok || !r.data) { UI.toast(esc(r.message || 'Không xem trước được'), 'err'); paint(); return; }
        F.pv = r.data; F.step = 2; paint();
      });
    }
    closeM = UI.modal({ title: 'Đổi menu cả khách', size: 'lg', body: '<div class="muted small">Đang tải…</div>', foot: '<button class="btn" data-close>Hủy</button>', onMount: m => { M = m; m.classList.add('ow-mk'); } });
    loadMeta();
  }
  // YCD-2 (D-230 u; YCD_DOI_CHIEU #72): bước 3 Kế hoạch tuần dùng CHUNG hộp Đổi menu này (không viết hộp thứ hai). preset: { meal, day, only, auto }.
  APP.owMenuDialog = (week, cusId, preset, done) => {
    const run = () => mkDialog(null, null, cusId, Object.assign({}, preset || {}, { done }));
    if (st.week === week && st.ov) return run();
    Store.query('Order/GetWeekOverview', { WeekStart: week, BranchId: Store.ctx.branch }).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được tuần'), 'err');
      st.week = week; st.ov = x.data; st.ovKey = ''; st.data = null; st.dataKey = ''; run();
    });
  };
  const wkKey = no => ('0000000' + Number(no).toString(16)).slice(-8) + '-0000-0000-0000-000000000000';
  // "Áp cho điểm khác" (trang điểm giao): menu khác mặc định của điểm đang xem → điền sẵn hộp đổi menu (bữa có nhiều ô nhất).
  function mkFromPoint(el, f, p) {
    const d = st.data; if (!d) return;
    const byMeal = {};
    // NLC-4: ô lựa chọn của tuần → khóa theo số lựa chọn (máy chủ: OrderService.WeekOptionKey).
    (d.listRow || []).filter(r => !r.isDefault && r.menuOptionNo).forEach(r => r.listCell.forEach(c => { const id = c.isWeekOption ? wkKey(r.menuOptionNo) : c.setId; if (Number(c.quantity) > 0 && id) { const k = String(r.mealType || '').toUpperCase(); (byMeal[k] = byMeal[k] || {})[U.day(c.mealDate)] = id; } }));
    const best = Object.entries(byMeal).sort((a, b) => Object.keys(b[1]).length - Object.keys(a[1]).length)[0];
    if (!best) return UI.toast('Điểm này chưa có menu khác mặc định để áp cho điểm khác', 'warn');
    mkDialog(el, f, p.customerId, { meal: best[0], day: best[1], except: p.deliveryLocationId });
  }
  // Dải Hoàn tác: lần đổi menu cả khách còn hoàn tác được trong tuần (máy chủ lọc: chưa hoàn tác).
  function loadMk(el, f) {
    const key = st.week + '|' + (Store.ctx.branch || '') + '|' + Date.now(); st.mkKey = key;
    Store.query('Order/GetChangeMenuLast', { weekStart: st.week }).then(x => { if (st.mkKey !== key || !el.isConnected) return; st.mk = x.ok ? (x.list || []) : []; drawMk(el, f); });
  }
  function drawMk(el, f) {
    const box = el.querySelector('#owMk'); if (!box) return;
    const list = st.det || !canEditOf(f) ? [] : (st.mk || []);
    box.innerHTML = list.slice(0, 3).map(b => `<div class="notice info ow-mkun">${I('history')}<div class="grow">Đã đổi menu <b>${U.num(b.cellCount)}</b> ô của <b>${esc(b.customerName || '')}</b> · ${esc(b.mealName || '')} · ${esc(stamp(b.at))}${b.byName ? ' · ' + esc(whoOf(b.byName)) : ''}</div><button class="btn sm" data-owun="${b.batchId}">Hoàn tác</button></div>`).join('');
    box.querySelectorAll('[data-owun]').forEach(b => b.onclick = () => UI.confirm('Trả lại đúng menu và số suất như trước khi đổi (kể cả menu riêng bị ghi đè)? Ô đã chốt hoặc đã có người sửa tiếp thì không hoàn tác được.', () => {
      Store.act('Order/UndoChangeMenu', { form: { batchId: b.dataset.owun }, tables: MK_TABLES, quiet: true }).then(r => {
        UI.toast(esc(r.ok ? ((r.res && r.res.responseMessage) || 'Đã hoàn tác') : (r.message || 'Không hoàn tác được')), r.ok ? 'ok' : 'err');
        st.dataKey = ''; st.hist = null; st.histKey = ''; loadOv(el, f, true);
      });
    }, { title: 'Hoàn tác đổi menu', ok: 'Hoàn tác' }));
  }
  // ---------- TDM-7 (D-224 o): lấy menu riêng của khách từ tuần trước – xem trước rồi chép ----------
  function copySetsDialog(el, f, p) {
    if (dirtyOther(-1, -1)) return UI.toast('Còn ô đã gõ chưa lưu – bấm "Lưu nháp các ô đã điền" trước', 'warn');
    const q = { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week };
    Store.query('Order/GetCopyPreviousSets', q).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không lấy được menu tuần trước'), 'err');
      const d = x.data, list = d.listItem || [];
      if (!list.length) return UI.toast(esc((x.res && x.res.responseMessage) || 'Tuần trước không có menu riêng nào để chép'), 'warn');
      const ok = list.filter(i => i.canCopy).length;
      const rows = list.map(i => `<tr class="${i.canCopy ? '' : 'muted'}"><td>${esc(i.dayName || '')} ${U.date(i.mealDate).slice(0, 5)}</td><td>${esc(i.mealName || '')}${i.shiftName && i.shiftName !== i.mealName ? ' · ' + esc(i.shiftName) : ''}</td><td>${esc(i.setName || '')}</td><td class="num">${U.num(i.quantity)}</td>`
        + `<td>${i.canCopy ? UI.tag('Chép', 'ok') : UI.tag('Không chép', 'gray')}${i.reason ? `<div class="small ${i.canCopy ? 'muted' : ''}">${esc(i.reason)}</div>` : ''}</td></tr>`).join('');
      UI.modal({ title: 'Lấy menu riêng tuần trước', size: 'lg',
        body: `<div class="small muted">Tuần ${U.date(d.previousWeekStart).slice(0, 5)} của <b>${esc(p.locationName || '')}</b> · chép <b>${U.num(ok)}</b> / ${U.num(list.length)} menu (chuyển suất từ Mặc định, tổng bữa không đổi).</div>`
          + `<div class="tbl-wrap mt"><table class="tbl"><thead><tr><th>Ngày</th><th>Bữa</th><th>Menu</th><th class="num">Số suất</th><th>Kết quả</th></tr></thead><tbody>${rows}</tbody></table></div>`,
        foot: `<button class="btn" data-close>Hủy</button>${ok ? `<button class="btn primary" id="owCsGo">Chép ${U.num(ok)} menu</button>` : ''}`,
        onMount: (m, close) => { const go = m.querySelector('#owCsGo'); if (go) go.onclick = () => {
          go.disabled = true;
          Store.act('Order/CopyPreviousSets', { form: q, tables: ['Order', 'OrderLine', 'ApprovalRequest', 'Menu', 'MenuLine'], quiet: true }).then(r => {
            go.disabled = false;
            if (!r.ok) return UI.toast(esc(r.message || 'Không chép được'), 'err');
            const failed = ((r.data && r.data.listItem) || []).filter(i => !i.canCopy && i.reason && list.some(o => o.canCopy && o.setId === i.setId && o.mealDate === i.mealDate));
            UI.toast(esc((r.res && r.res.responseMessage) || 'Đã chép') + (failed.length ? '<br>' + failed.map(i => esc(U.date(i.mealDate).slice(0, 5) + ' ' + (i.setName || '') + ': ' + i.reason)).join('<br>') : ''), failed.length ? 'warn' : 'ok');
            close(); loadOv(el, f, true); st.hist = null; st.histKey = ''; loadPoint(el, f, p, true);
          });
        }; } });
    });
  }
  function addSetDialog(el, f, p, gk) {
    if (dirtyOther(-1, -1)) return UI.toast('Còn ô đã gõ chưa lưu – bấm "Lưu nháp các ô đã điền" trước khi thêm menu', 'warn');
    const g = groups().find(x => x.k === gk); if (!g) return;
    const def = g.rows.find(x => x.r.isDefault && x.r.menuOptionNo); if (!def) return;
    const days = st.data.listDay.map((x, di) => ({ x, di })).filter(({ x, di }) => !x.locked && def.r.listCell[di].available);
    if (!days.length) return UI.toast('Không còn ngày nào chưa chốt để thêm menu', 'warn');
    const left = di => Number(def.r.listCell[di].quantity) || 0;
    const first = (days.find(({ di }) => left(di) > 0) || days[0]).di;
    UI.modal({ title: 'Thêm menu – ' + esc(mealName(g.r)), size: 'md',
      body: `<div class="small muted mb">Số suất chuyển từ menu mặc định sang menu chọn – tổng suất bữa không đổi. Tối đa ${U.num(st.data.maxSetsPerMeal || 3)} menu / bữa.</div>
        <div class="field"><label>Ngày *</label><select class="select" id="owSD">${days.map(({ x, di }) => `<option value="${di}" ${di === first ? 'selected' : ''}>${DOW[di]} ${U.date(x.mealDate).slice(0, 5)} – mặc định ${U.num(left(di))} suất</option>`).join('')}</select></div>
        <div class="field"><label>Menu *</label><div id="owSL" class="ow-setl"><div class="muted small">Đang tải danh sách menu…</div></div></div>
        <div class="field"><label>Số suất *</label><input class="input" id="owSQ" inputmode="numeric" placeholder="Số suất chuyển sang menu này"><div class="small muted" id="owSH"></div></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="owSGo">Thêm menu</button>',
      onMount: (m, close) => {
        let pick = null;
        const q = m.querySelector('#owSQ'), hint = () => { const di = Number(m.querySelector('#owSD').value); m.querySelector('#owSH').textContent = 'Mặc định còn ' + U.num(left(di) - (Number(q.value) || 0)) + ' suất'; };
        const load = () => {
          const di = Number(m.querySelector('#owSD').value), box = m.querySelector('#owSL'); pick = null; hint();
          box.innerHTML = '<div class="muted small">Đang tải danh sách menu…</div>';
          Store.query('Order/GetWeekSetOptions', { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, mealDate: String(def.r.listCell[di].mealDate).slice(0, 10), contractMealId: g.r.contractMealId, ...(g.r.shiftId ? { shiftId: g.r.shiftId } : {}) }).then(x => {
            const list = (x.ok && x.list) || [];
            if (!x.ok) { box.innerHTML = `<div class="notice warn"><div>${esc(x.message || 'Không lấy được danh sách menu')}</div></div>`; return; }
            if (!list.length) { box.innerHTML = '<div class="muted small">Chưa có menu Đang dùng nào cho bữa này (Menu món ăn).</div>'; return; }
            box.innerHTML = list.map((o, i) => { const dis = o.current; return `<label class="ow-seto${dis ? ' dis' : ''}"><input type="radio" name="owSet" value="${i}" ${dis ? 'disabled' : ''}><span class="t"><b>${esc(o.name || o.code || '')}</b>${o.current ? ' <span class="small muted">· đang là mặc định</span>' : o.usedSameDay ? ' <span class="small muted">· đã có – cộng thêm suất</span>' : ''}<span class="small muted d">${esc((o.listDish || []).join(', '))}</span></span><span class="ow-fc${o.over ? ' over' : ''}" title="Giá nguyên liệu suất so với giá khách">${has(o.fcPct) ? 'FC ' + U.num(o.fcPct, 0) + '%' : 'Chưa có FC'}</span></label>`; }).join('');
            box.querySelectorAll('input[name=owSet]').forEach(r => r.onchange = () => { pick = list[Number(r.value)]; });
          });
        };
        m.querySelector('#owSD').onchange = load; q.oninput = () => { q.value = q.value.replace(/\D/g, ''); hint(); };
        load();
        m.querySelector('#owSGo').onclick = () => {
          const di = Number(m.querySelector('#owSD').value), n = Number(q.value) || 0;
          if (!pick) return UI.toast('Chọn menu', 'err');
          if (n <= 0) return UI.toast('Nhập số suất', 'err');
          if (n > left(di)) return UI.toast(`Menu mặc định chỉ còn ${U.num(left(di))} suất`, 'err');
          saveSet(el, f, p, { mealDate: String(def.r.listCell[di].mealDate).slice(0, 10), contractMealId: g.r.contractMealId, shiftId: g.r.shiftId || null, setId: pick.setId, quantity: n }).then(r => { if (r && r.ok) close(); });
        };
      } });
  }
  // ---------- Trang chi tiết – tab Lịch sử (không phải chọn lại điểm) ----------
  // Tóm tắt thay đổi đơn: trạng thái (Nháp → Đã gửi → Đã xác nhận…), tổng suất, số suất từng dòng – số trước → sau.
  const ch = (x, f) => (x.listChange || []).find(c => c.field === f);
  const stv = v => (UI.statusVi && UI.statusVi('Order', 'Status', v)) || v || '–';
  const qv = v => has(v) && v !== '' ? U.num(Number(v)) : '–';
  function histTitle(x) {
    const s = ch(x, 'Status');
    if (x.entityName === 'OrderLine') return (x.action === 'Added' ? 'Thêm dòng' : x.action === 'Deleted' ? 'Bỏ dòng' : 'Sửa số dòng');
    if (s && s.to === 'Confirmed') return 'Xác nhận';
    if (s && s.to === 'Submitted') return 'Gửi';
    if (s && s.to === 'Locked') return 'Chốt';
    if (s && s.to === 'Cancelled') return 'Hủy';
    return x.action === 'Added' ? 'Tạo đơn' : (x.actionName || x.action || '');
  }
  function histDetail(x) {
    const parts = [], s = ch(x, 'Status'), t = ch(x, 'TotalQuantity'), q = ch(x, 'Quantity'), mt = ch(x, 'MealType'), op = ch(x, 'MenuOptionNo'), n = ch(x, 'Note');
    if (s) parts.push('Trạng thái: ' + (s.from ? stv(s.from) + ' → ' : '') + stv(s.to));
    if (t) parts.push('Tổng suất: ' + qv(t.from) + ' → ' + qv(t.to));
    if (q) parts.push((mt ? (MEAL_LABEL[String(mt.to || '').toUpperCase()] || mt.to) + (op && op.to ? ' LC' + op.to : '') + ': ' : 'Số suất: ') + qv(q.from) + ' → ' + qv(q.to));
    if (n && n.to) parts.push('Ghi chú: ' + String(n.to).slice(0, 140));
    return parts.length ? '<div class="small">' + parts.map(esc).join(' · ') + '</div>' : '';
  }
  function drawHist(el, f, box, p) {
    const ids = p.listCell.filter(c => c.orderId).map(c => ({ id: c.orderId, no: c.orderNumber, day: c.date }));
    box.innerHTML = `<div class="small muted mb">Ai nhập / sửa / xác nhận / tải phiếu / khách gửi qua bot, thời điểm, số trước → sau (lịch sử đơn của điểm giao trong tuần).</div><div id="owHist">${ids.length ? '<div class="muted small">Đang tải…</div>' : '<div class="empty">Điểm giao chưa có đơn nào trong tuần.</div>'}</div>`;
    if (!ids.length) return;
    const key = p.deliveryLocationId + '|' + st.week + '|' + ids.map(x => x.id).join(',');
    const render = list => { const h = box.querySelector('#owHist'); if (!h) return; h.innerHTML = list.length ? `<div class="timeline">${list.map(x => `<div class="tl ${/DELETE|REJECT|CANCEL/i.test(x.action || '') ? 'red' : /INSERT|CREATE/i.test(x.action || '') ? '' : 'orange'}"><b>${esc(x.no || '')} · ${U.date(U.day(x.day)).slice(0, 5)} – ${esc(histTitle(x))}</b>${histDetail(x)}<small>${esc(U.dt(String(x.at || '').replace(/\.\d+$/, '')))} · ${esc(x.byName || 'Hệ thống')}${x.comment ? ' · ' + esc(x.comment) : ''}</small></div>`).join('')}</div>` : '<div class="empty">Chưa có lịch sử.</div>'; };
    if (st.histKey === key && st.hist) return render(st.hist);
    st.histKey = key;
    Promise.all(ids.map(o => Store.query('Common/GetHistory', { resource: 'Order', id: o.id }).then(x => (x.ok ? x.list || [] : []).map(h => Object.assign({ no: o.no, day: o.day }, h))))).then(lists => {
      if (st.histKey !== key) return;
      st.hist = lists.flat().sort((a, b) => String(b.at || '').localeCompare(String(a.at || ''))); render(st.hist);
    });
  }
})();

/* KHO-5.3 (D-188 c–n, mockup docs/frontend-handoff/assets/kho-mot-nghiep-vu bản 2 – anh chốt 12/12): Quản lý Kho › Việc kho hôm nay (#/scm-today).
 * Kho là MỘT nghiệp vụ: một màn tab theo bước đi của hàng – Tất cả (Trưởng kho / COO) · Nhận hàng · Sơ chế · Nhập kho · Xuất cho bếp · Nhận dư & hạn giữ · Cuối ngày · Việc khác · Đã xong.
 * Thân tab dùng lại view cũ ở chế độ nhúng: APP.khoViews.intake (kho-today.js – rcv / post), .prep (prep.js), .keep (kstore.js); Việc khác = APP.khoOtherWork (kho-docs.js, all).
 * Xuất cho bếp (mới – gộp Cấp cho mẻ + Xuất kho): WarehouseToday/GetKitchenOut theo ca – nhóm theo mẻ: Cần · ① Kho bảo quản cấp (APP.kstoreApi.supply) · ② Kho xuất + lô (APP.issueScan)
 * · Bếp nhận (lệch tô cam); chân bảng "Ghi sổ xuất Ca n" (MaterialIssue/PostShift – máy chủ không có hàm hoàn tác ghi sổ ca → giữ hộp xác nhận).
 * XNK-1.2 (D-218 c–f): mặc định "Theo nguyên liệu" – tổng cả ca, mỗi kho một khối (Ghi sổ theo kho – MaterialIssue/PostShiftByWarehouse), Cần cả ca · Đã xuất · Xuất lần này · Lô · Còn thiếu + đang ở đâu;
 *   mở tab gọi MaterialIssue/SyncShiftIssues (chạy bù phiếu ca); giảm suất sau chốt → Lấy số mới / Giữ số cũ (MaterialIssue/ResolveShiftDecrease). "Theo mẻ" giữ bảng cũ.
 * Cuối ngày: Kiểm nhanh Kho (WarehouseToday/GetToday.listQuickCount → StockCount/Create → màn đếm) + Kiểm kê kho bảo quản (APP.kstoreApi.endCount). Đã xong: WarehouseToday/GetDone.
 * Tab theo quyền (D-188 d): người làm kho = có Sửa scm-today / scm-issue / scm-kstore hoặc xem scm-wh-status (Trưởng kho / COO); vai khác chỉ Sơ chế (quyền scm-prep) + Đã xong.
 * Ẩn theo cấu hình (D-188 l – WarehouseToday/GetSetup): Prep:Mode OFF ẩn Sơ chế + Nhập kho; MEASURE ẩn Nhập kho; không có kho bảo quản ẩn Nhận dư & hạn giữ + cột ①. */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'scm-today';
  const TABLES = ['GoodsReceipt', 'PrepOrder', 'MaterialIssue', 'MaterialIssueLine', 'StockCount', 'StockCountLine', 'InventoryBalance', 'InventoryTransaction', 'MaterialLot'];
  FN[ID] = Object.assign(FN[ID] || {}, { extra: true, ph: 'KHO', grp: 'Kho', fn: 'Việc kho trong ngày theo bước đi của hàng', id: ID, name: 'Việc kho hôm nay', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' });
  const st = { tab: null, day: null, shift: null, setup: null, counts: {}, pKey: '', outClosed: new Set() };
  const can = (s, a) => Store.perm(s)[a || 'access'] === true;
  const today = () => U.day(Store.ctx.date || new Date());
  const hm = v => (v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '');
  const q3 = v => (v == null ? '–' : U.num(v, 2)); // 2 chữ số thập phân như Kho hôm nay (3 chữ số dễ đọc nhầm kiểu Anh – D-163 g)
  const lead = () => can('scm-wh-status');
  const worker = () => lead() || can('scm-today', 'edit') || can('scm-issue', 'edit') || can('scm-kstore', 'edit');
  // Nhân viên kho hàng hóa (Nhận hàng · Nhập kho · Kiểm nhanh): Sửa scm-today – quyền Xem scm-today được cộng cho mọi vai có tab (Seeds.Menu5 KhoWorkTabs) nên không dùng Xem.
  const mainKho = () => lead() || can('scm-today', 'edit');

  if (!document.getElementById('kwStyle')) {
    const s = document.createElement('style'); s.id = 'kwStyle';
    s.textContent = `.kw-chips{display:flex;gap:6px;flex-wrap:wrap;margin-top:4px}.kw-chip{border:1px solid var(--line,#E8ECE5);background:#fff;border-radius:999px;padding:4px 12px;font-size:13px;min-height:32px;cursor:pointer}
.kw-chip.on{background:#EFF5E5;border-color:#91AF42;color:var(--net-green-t,#435F17);font-weight:600}.kw-chip.r{border-color:#f3c2c2;background:#fdf2f2;color:#b42318}.kw-chip.o{border-color:#f7d3b4;background:#fff6ee;color:#b54708}
.kw-who{font-size:12px;color:#6b7a70;margin:0 0 8px;padding:8px 16px 0}.kw-who:empty{display:none}.kw-bar{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin-bottom:10px}
.kw-gh{display:flex;gap:10px;align-items:center;flex-wrap:wrap}.kw-foot{display:flex;gap:10px;align-items:center;flex-wrap:wrap;justify-content:flex-end;margin-top:12px}
.kw-st{font-size:12px}.kw-grp{align-self:center;font-size:11px;font-weight:700;letter-spacing:.04em;color:var(--net-green-t,#6F9131);background:#EFF5E5;border-radius:6px;padding:2px 8px;margin:0 2px 0 10px;white-space:nowrap}.kw-sec{margin-bottom:16px}#kwExtra .kw-sec{padding:0 16px}.kw-sec h3{font-size:15px;font-weight:600;margin:0 0 6px}#kwOutT .tag,#kwExtra .tag{white-space:normal;max-width:100%}`;
    document.head.appendChild(s);
  }

  // ---------------------------------------------------------------- tab theo quyền + cấu hình
  const TABS = [
    { k: 'all', label: 'Tất cả', who: 'Trưởng kho / COO xem tổng mỗi bước', show: () => lead() },
    { k: 'rcv', label: 'Nhận hàng', who: 'Nhân viên kho', show: () => mainKho() },
    { k: 'prep', label: 'Sơ chế', who: 'Tổ sơ chế cân sau sơ chế', show: s => can('scm-prep') && s.prepMode !== 'OFF' },
    { k: 'post', label: 'Nhập kho', who: 'Nhân viên kho', show: s => mainKho() && s.prepMode === 'FULL' },
    { k: 'out', label: 'Xuất cho bếp', who: 'Kho bảo quản cấp trước · Nhân viên kho xuất phần thiếu', show: () => worker() && (can('scm-issue') || can('scm-kstore')) },
    { k: 'keep', label: 'Nhận dư & hạn giữ', who: 'Nhân viên kho bảo quản', show: s => worker() && can('scm-kstore') && s.hasKitchenStore },
    { k: 'end', label: 'Cuối ngày', who: 'Kho kiểm nhanh · Kho bảo quản kiểm kê', show: s => worker() && (mainKho() || (can('scm-kstore') && s.hasKitchenStore)) },
    // MH-1.8 (D-217 i, j): cảnh báo dưới ngưỡng an toàn + đề nghị mua của kho (trạng thái theo chuỗi) – modules/store-request.js.
    { k: 'req', label: 'Đề nghị mua', who: 'Nhân viên kho lập khi cần – kinh doanh đưa vào phiếu mua hoặc từ chối', show: () => worker() && !!APP.storeReq },
    { k: 'other', label: 'Việc khác', who: 'Theo từng loại chứng từ', show: () => worker() && !!APP.khoOtherWork },
    { k: 'done', label: 'Đã xong', who: 'Việc đã làm trong ngày', show: () => true },
  ];
  const WARN = new Set(['rcv', 'prep', 'post', 'out', 'keep', 'end', 'other', 'req']);
  // Tab cũ của Kho hôm nay / liên kết cũ → tab mới (PM-2 "Nhận ở Kho hôm nay ›", thẻ Việc của tôi).
  const OLD = { WAIT_RECEIVE: 'rcv', WAIT_GIVE: 'rcv', IN_PREP: 'prep', WAIT_POST: 'post', POSTED: 'done', sup: 'out', ret: 'keep', hold: 'keep', soon: 'keep' };
  const visible = s => TABS.filter(t => t.show(s));
  // D-195 a: tab chia nhóm NHẬP (Nhận hàng · Sơ chế · Nhập kho) và XUẤT (Xuất cho bếp · Nhận dư & hạn giữ) – nhãn trước tab đầu của nhóm.
  const GRP = { rcv: 'NHẬP', prep: 'NHẬP', post: 'NHẬP', out: 'XUẤT', keep: 'XUẤT' };
  const grpHead = (list, t) => { const g = GRP[t.k]; if (!g) return ''; const first = list.find(z => GRP[z.k] === g); return first === t ? `<span class="kw-grp" aria-hidden="true">${g}</span>` : ''; };
  const defTab = list => {
    const has = k => list.some(t => t.k === k);
    if (lead() && has('all')) return 'all';
    if (can('scm-today', 'edit') && has('rcv')) return 'rcv';
    if (can('scm-kstore', 'edit') && has('out')) return 'out';
    if (has('prep')) return 'prep';
    return (list[0] || TABS[TABS.length - 1]).k;
  };

  /** Cập nhật số việc trên tab – view nhúng gọi sau khi tải (kho-today.js / prep.js / kstore.js). */
  APP.khoTabCount = (k, n) => {
    st.counts[k] = n;
    const c = document.querySelector(`[data-kwt="${k}"] .dl-c`);
    if (c) { c.textContent = U.num(n); c.classList.toggle('w', WARN.has(k) && n > 0); }
  };

  // ---------------------------------------------------------------- đếm việc mỗi tab (song song, lỗi = bỏ qua)
  const safe = p => p.then(x => x, () => null);
  // Results<T> (ListData) – Store.query trả danh sách ở list / listData (như MaterialIssue/GetShiftGroups ở kho-docs.js).
  const listOf = x => (x && (x.list || x.listData || (Array.isArray(x.data) ? x.data : null))) || [];
  function loadCounts(s, list) {
    const has = k => list.some(t => t.k === k), day = st.day || today(), out = {};
    const jobs = [];
    if (has('rcv') || has('post')) jobs.push(safe(Store.query('WarehouseToday/GetIntake', { date: day })).then(x => {
      const rows = (x && x.ok && x.data && x.data.listRow) || [];
      out.rcv = rows.filter(r => r.stage === 'WAIT_RECEIVE' || r.stage === 'WAIT_GIVE').length; // QA-1.3: bỏ "Chờ QA"
      out.post = rows.filter(r => r.stage === 'WAIT_POST' && r.prepOrderId && !r.qcPending).length;
      out.overdue = rows.filter(r => r.stage !== 'POSTED' && (r.listAttention || []).some(a => /quá/i.test(a))).length;
    }));
    if (has('prep')) jobs.push(safe(Store.query('PrepOrder/GetBoard', { date: day })).then(x => {
      const b = (x && x.ok && x.data) || {}, full = b.mode === 'FULL', seen = new Set();
      out.prep = [].concat(b.listWaiting || [], b.listMissing || []).filter(o => { if (seen.has(o.id)) return false; seen.add(o.id); return o.status !== 'Posted' && !(full && o.outputQuantity != null); }).length;
    }));
    if (has('out')) jobs.push(safe(Store.query('WarehouseToday/GetKitchenOut', { date: day })).then(x => {
      // KHO-FIX-2.1 c: số trên tab = mặt hàng chờ xuất (không phải dòng phiếu) + yêu cầu bếp xin thêm của hôm nay.
      const d0 = (x && x.ok && x.data) || {};
      out.out = (d0.listShift || []).reduce((a, sh) => a + (sh.pendingItemCount || 0), 0) + (d0.listExtraRequest || []).filter(r => !r.batchDate || U.day(r.batchDate) === day).length;
    }));
    if (has('keep')) jobs.push(safe(Store.query('KitchenStore/GetToday', {})).then(x => {
      const m = (x && x.ok && x.data) || {};
      const ret = [].concat(...(m.listReturn || []).map(g => (g.listBatch || []).filter(b => !(b.done || g.done))));
      out.keep = ret.length + (m.listHolding || []).filter(h => h.holdState === 'OVERDUE' || h.holdState === 'SOON').length;
    }));
    if (has('end') && mainKho()) jobs.push(safe(Store.query('WarehouseToday/GetToday', {})).then(x => {
      const m = (x && x.ok && x.data) || {};
      out.end = m.quickCountStatus === 'Posted' || m.quickCountStatus === 'Approved' ? 0 : (m.listQuickCount || []).length ? 1 : 0;
    }));
    if (has('req')) jobs.push(safe(Store.query('InventoryBalance/GetBelowMin', {})).then(x => { out.req = ((x && x.ok && x.data && x.data.listItem) || []).length; }));
    if (has('other')) jobs.push(APP.khoOtherWork(null, { all: true }).then(n => { out.other = n; }, () => null));
    if (has('done')) jobs.push(safe(Store.query('WarehouseToday/GetDone', { date: day })).then(x => { out.done = listOf(x).length; }));
    if (lead()) jobs.push(safe(Store.query('WarehouseToday/GetStatus', {})).then(x => {
      out.weighing = ((x && x.ok && x.data && x.data.listWeighing) || []).filter(i => i.tone === 'danger');
    }));
    return Promise.all(jobs).then(() => out);
  }

  // ---------------------------------------------------------------- màn chính
  const view = (el, f, p) => {
    f = FN[ID];
    p = p || {};
    // Trang chi tiết mặt hàng nhập (‹ n / N ›) giữ ở kho-today.js.
    if (p.key && APP.khoViews && APP.khoViews.intake) return APP.khoViews.intake(el, f, { key: p.key });
    const pk = (p.tab || '') + '|' + (p.sup || '');
    if (p.tab && st.pKey !== pk) { st.pKey = pk; st.tab = OLD[p.tab] || p.tab; }
    else if (!p.tab) st.pKey = '';
    if (p.tab === 'out' && (p.day || p.shift || p.hl) && st.hlSeen !== pk + (p.day || '') + (p.shift || '') + (p.hl || '')) { st.hlSeen = pk + (p.day || '') + (p.shift || '') + (p.hl || ''); if (p.day) st.day = p.day; if (p.shift) st.shift = p.shift; st.hl = p.hl || null; st.outView = 'item'; st.outFlt = 'all'; st.tab = 'out'; }
    if (p.req && st.reqSeen !== p.req) { st.reqSeen = p.req; st.req = p.req; st.tab = 'out'; } // XK-1: thẻ Việc của tôi "Bếp xin xuất thêm" → mở form
    Store.query('WarehouseToday/GetSetup', {}).then(x => {
      if (!el.isConnected) return;
      const s = st.setup = (x && x.ok && x.data) || { prepMode: 'OFF', hasKitchenStore: false };
      const list = visible(s);
      if (!list.length) { el.innerHTML = APP.header(f, '', { noNote: true, noSub: true }) + '<div class="card panel muted">Anh/chị chưa được phân việc kho.</div>'; return; }
      if (!st.tab || !list.some(t => t.k === st.tab)) st.tab = defTab(list);
      const auto = APP.autoLabelOn ? APP.autoLabelOn() : true;
      const head = (APP.lotFind ? `<button class="btn" id="kwFind">${I('lot')} Quét tìm lô</button>` : '') + ((can(ID, 'edit') || can('scm-gr', 'edit')) && APP.autoLabelSet ? `<label class="btn" style="gap:6px"><input type="checkbox" id="kwAuto" ${auto ? 'checked' : ''}> Tự in tem khi lưu</label>` : '');
      el.innerHTML = APP.header(f, head, { noNote: true, sub: '<div class="kw-chips" id="kwChips"></div>' })
        // KHO-6.2 (D-192 d): bản cài chưa bật FULL → báo rõ, không ẩn im lặng.
        + (s.prepMode !== 'FULL' && mainKho() ? `<div class="notice info kw-prepoff">${I('info')}<div>Bản cài chưa bật sơ chế đầy đủ – hàng nhận xong vào thẳng kho hàng hóa, không có bước giao Tổ sơ chế (quản trị viên bật trong cài đặt Sơ chế).</div></div>` : '')
        + `<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" id="kwTabs">${list.map(t => grpHead(list, t) + `<button type="button" class="tab ${t.k === st.tab ? 'active' : ''}" data-kwt="${t.k}">${esc(t.label)}<span class="dl-c ${WARN.has(t.k) && st.counts[t.k] ? 'w' : ''}">${st.counts[t.k] != null ? U.num(st.counts[t.k]) : ''}</span></button>`).join('')}</div>`
        + `<div class="kw-who" id="kwWho"></div><div id="kwBody"><div class="muted small">Đang tải…</div></div></div>`;
      const fdb = el.querySelector('#kwFind'); if (fdb) fdb.onclick = () => APP.lotFind(); // KHO-FIX-2.7
      const ab = el.querySelector('#kwAuto'); if (ab) ab.onchange = () => { APP.autoLabelSet(ab.checked); UI.toast(ab.checked ? 'Bật tự in tem khi lưu / nhập kho' : 'Tắt tự in tem – in sau: chọn dòng → In tem', 'ok'); };
      el.querySelectorAll('[data-kwt]').forEach(b => b.onclick = () => { if (st.tab === b.dataset.kwt) return; st.tab = b.dataset.kwt; showTab(el, f, p, list); });
      showTab(el, f, p, list);
      loadCounts(s, list).then(c => {
        if (!el.isConnected) return;
        Object.keys(c).forEach(k => { if (typeof c[k] === 'number' && k !== 'overdue') APP.khoTabCount(k, c[k]); });
        st.counts.overdue = c.overdue || 0; st.counts.weighing = c.weighing || [];
        chips(el, s);
        if (st.tab === 'all') drawAll(el.querySelector('#kwBody'), list);
      });
    });
  };

  function chips(el, s) {
    const box = el.querySelector('#kwChips'); if (!box) return;
    const c = [];
    if (st.counts.overdue) c.push(`<button type="button" class="kw-chip r" data-kc="rcv">${U.num(st.counts.overdue)} việc quá giờ</button>`);
    if (st.counts.req && document.querySelector('[data-kwt="req"]')) c.push(`<button type="button" class="kw-chip o" data-kc="req">${U.num(st.counts.req)} mặt hàng dưới ngưỡng an toàn</button>`);
    if (s.kitchenDeviationCount && (lead() || can('scm-today', 'edit') || can('scm-issue', 'edit'))) c.push(`<button type="button" class="kw-chip o" data-kc="out">${U.num(s.kitchenDeviationCount)} dòng bếp nhận lệch</button>`);
    const w = st.counts.weighing || [];
    if (lead() && w.length) c.push(`<button type="button" class="kw-chip o" data-kc="weigh">${U.num(w.length)} người nghi không cân (7 ngày)</button>`);
    box.innerHTML = c.join('') + '<span id="kwQcDue"></span>';
    if (APP.qcDueChip) APP.qcDueChip(box.querySelector('#kwQcDue'), 'kw-chip'); // QA-1.3: n lượt ATTP đến hạn → Ghi ATTP hôm nay
    box.querySelectorAll('[data-kc]').forEach(b => b.onclick = () => {
      if (b.dataset.kc === 'weigh') return weighList(w);
      const t = el.querySelector(`[data-kwt="${b.dataset.kc}"]`); if (t) t.click();
    });
  }

  function weighList(list) {
    UI.modal({ title: 'Người nhận hàng nghi không cân (7 ngày)', size: 'lg',
      sub: 'Dòng cân thật lệch nhưng dòng xác nhận luôn khớp số đặt – kiểm tra lại cách ghi số cân (D-186 d).',
      body: list.map(i => `<div class="kt-ln"><div class="w"><b>${esc(i.title || '')}</b><div class="small muted">${esc(i.detail || '')}</div></div><span class="badge red">Nghi không cân</span></div>`).join(''),
      foot: '<button class="btn" data-close>Đóng</button>' });
  }

  function showTab(el, f, p, list) {
    const body = el.querySelector('#kwBody'); if (!body) return;
    el.querySelectorAll('[data-kwt]').forEach(b => b.classList.toggle('active', b.dataset.kwt === st.tab));
    const t = TABS.find(z => z.k === st.tab) || {};
    el.querySelector('#kwWho').textContent = t.who ? 'Người làm: ' + t.who : '';
    const hd = el.querySelector('.heading-actions'), fb = hd && hd.querySelector('#ktFind'); if (fb && st.tab !== 'rcv') fb.remove();
    const ob = hd && hd.querySelector('#kwIssue'); if (ob && st.tab !== 'out') ob.remove();
    if (st.tab === 'out' && hd && !ob && can('scm-issue', 'add') && APP.issueForm) { hd.insertAdjacentHTML('beforeend', `<button class="btn" id="kwIssue">Xuất bổ sung / khác</button>`); hd.querySelector('#kwIssue').onclick = () => extraIssue(); }
    const V = APP.khoViews || {};
    body.innerHTML = '';
    const sub = document.createElement('div'); body.appendChild(sub);
    if (st.tab === 'all') return drawAll(body, list);
    if ((st.tab === 'rcv' || st.tab === 'post') && V.intake) return V.intake(sub, f, { embed: st.tab, headEl: hd, sup: p.sup });
    if (st.tab === 'prep' && V.prep) return V.prep(sub, FN['scm-prep'], { embed: true });
    if (st.tab === 'keep' && V.keep) return V.keep(sub, FN['scm-kstore'], { embed: true });
    if (st.tab === 'out') return drawOut(sub);
    if (st.tab === 'end') return drawEnd(sub);
    if (st.tab === 'req') return APP.storeReq.whTab(sub, { count: n => APP.khoTabCount('req', n) });
    if (st.tab === 'other') return APP.khoOtherWork(sub, { all: true, done: () => showTab(el, f, p, list) }).then(n => APP.khoTabCount('other', n));
    if (st.tab === 'done') return drawDone(sub);
    sub.innerHTML = '<div class="muted">Tính năng chưa được nâng cấp. Vui lòng liên hệ quản trị viên.</div>';
  }

  // KHO-FIX-2.2 (nghi vấn xuất dư): ca đang xem còn phiếu chưa ghi sổ → báo trước; form nhắc từng nguyên liệu đang nằm trong phiếu ca.
  function extraIssue() {
    const m = st.outModel || {}, sh = ((m.listShift || []).find(z => z.shiftCode === m.shiftCode) || {}), pend = (m.listItem || []).filter(it => it.draftQuantity > 0);
    const shiftDraft = {}; pend.forEach(it => { shiftDraft[it.ingredientId] = { qty: it.draftQuantity, unitName: it.unitName, name: it.ingredientName, shiftName: sh.shiftName }; });
    const done = () => { const b2 = document.querySelector('[data-kwt="out"]'); if (b2) { st.tab = ''; b2.click(); } };
    APP.issueForm({ kind: 'EXTRA', batches: st.outBatches, done, shiftDraft,
      warn: pend.length ? `${esc(sh.shiftName || 'Ca này')} còn <b>${U.num(pend.length)} mặt hàng</b> chưa ghi sổ. Phiếu bổ sung dùng khi bếp cần thêm ngoài phiếu ca – ghi sổ phiếu ca trước để không xuất dư.` : '' });
  }

  // ---------------------------------------------------------------- Tất cả (Trưởng kho / COO)
  function drawAll(body, list) {
    if (!body || st.tab !== 'all') return;
    const rows = list.filter(t => t.k !== 'all').map(t => ({ Id: t.k, t, n: st.counts[t.k] }));
    body.innerHTML = '<div></div>';
    UI.table(body.firstChild, { rows,
      cols: [{ k: 'label', label: 'Bước', render: r => `<b>${esc(r.t.label)}</b>`, sortv: r => TABS.indexOf(r.t) },
        { k: 'n', label: 'Còn việc', num: true, render: r => (r.n == null ? '<span class="muted">…</span>' : r.t.k === 'done' ? `${U.num(r.n)} đã xong` : r.n ? `<b class="bad">${U.num(r.n)}</b>` : '<span class="good">0</span>'), sortv: r => r.n || 0 },
        { k: 'who', label: 'Người làm', render: r => esc(r.t.who || ''), nosort: true }],
      actions: r => `<button class="btn xs" data-ko="${esc(r.t.k)}">Mở</button>`,
      onRow: k => { const b = document.querySelector(`[data-kwt="${k}"]`); if (b) b.click(); },
      after: root => root.querySelectorAll('[data-ko]').forEach(b => b.onclick = e => { e.stopPropagation(); const t = document.querySelector(`[data-kwt="${b.dataset.ko}"]`); if (t) t.click(); }) });
  }

  // ---------------------------------------------------------------- Xuất cho bếp (theo ca)
  // KHO-FIX-2.2 (D-222, mockup xuat-kho-theo-ca-quet-tem bản 4): ngày + thẻ ca → MỘT dòng "Việc phát sinh" → bảng nguyên liệu cả ca → thanh việc tiếp theo luôn thấy.
  // Mỗi lúc một nút chính: "Quét tem n mặt hàng" (MaterialIssue/ScanShiftLot – một lần quét cho mọi phiếu ca cùng nguyên liệu) rồi "Ghi sổ xuất ca"
  // (hộp chọn kho → MaterialIssue/PostShiftByWarehouse từng kho, báo kho lỗi). Đã ghi sổ: dải xanh + "Hủy lần xuất này" (MaterialIssue/CancelShift – tất cả hoặc không).
  // Dưới vẫn là phiếu xuất theo lệnh SX (giá vốn theo lệnh). Phiếu đã xuất bổ sung / khác xem ở Chứng từ kho › Xuất kho.
  const ISS_TAG = { Draft: ['Nháp – chờ ghi sổ', 'orange'], Issued: ['Đã ghi sổ', 'green'], Cancelled: ['Đã hủy', 'gray'] };
  const KO_TABLES = ['MaterialIssue', 'MaterialIssueLine', 'InventoryBalance', 'InventoryTransaction', 'MaterialLot', 'MaterialReservation'];
  if (!document.getElementById('koStyle')) {
    const s = document.createElement('style'); s.id = 'koStyle';
    s.textContent = `.ko-top{display:flex;gap:10px 12px;align-items:stretch;flex-wrap:wrap;margin-bottom:10px}.ko-day{display:inline-flex;align-items:center;border:1px solid var(--line,#E8ECE5);border-radius:12px;flex:none;background:#fff}.ko-day button{border:0;background:none;width:40px;align-self:stretch;font-size:18px;color:#59665D;min-height:44px}.ko-dl{position:relative;display:flex;align-items:center;justify-content:center;min-width:150px;padding:0 6px;font-weight:600;cursor:pointer}.ko-dl input{position:absolute;inset:0;opacity:0;width:100%;cursor:pointer;border:0}
.ko-cas{display:flex;gap:8px;flex:1 1 420px;flex-wrap:wrap}.ko-ca{flex:0 1 224px;text-align:left;border:1px solid var(--line,#E8ECE5);background:#fff;border-radius:12px;padding:6px 14px;line-height:1.4;min-height:48px}.ko-ca b{display:block;font-size:14.5px}.ko-ca span{font-size:12.5px;color:#66727A}.ko-ca.on{border-color:#91AF42;background:#EFF5E5;box-shadow:inset 0 0 0 1px #91AF42}.ko-ca .td{color:#93500A;font-weight:600}.ko-ca .ok{color:var(--net-green-t,#4F7A22);font-weight:600}
.ko-ps{display:flex;align-items:center;gap:8px 12px;flex-wrap:wrap;margin:0 0 10px;padding:7px 14px;border-radius:11px;background:#FFF8EF;border:1px solid #F8D9B9;color:#7A4410;font-size:13px}
.ko-nt{display:flex;gap:12px;align-items:center;flex-wrap:wrap;margin:0 0 10px;padding:10px 14px;border-radius:11px;font-size:13px;border:1px solid #D8E8C2;background:#F4F9EE;color:var(--net-green-t,#3F5F1D)}.ko-nt.o{background:#FFF8EF;border-color:#F8D9B9;color:#7A4410}
.ko-lk{border:0;background:none;padding:0;color:var(--net-green-t,#4C6A1C);font-weight:600;text-decoration:underline;text-underline-offset:3px;min-height:32px}
.ko-fl{display:flex;gap:8px;align-items:center;flex-wrap:wrap;margin-bottom:10px}.ko-wh{display:flex;gap:10px;align-items:center;flex-wrap:wrap;padding:9px 12px;background:#F5F8EF;border:1px solid var(--line,#E8ECE5);border-bottom:0;border-radius:12px 12px 0 0;margin-top:6px}
.ko-it{width:100%;border-collapse:collapse;table-layout:fixed;background:#fff;border:1px solid var(--line,#E8ECE5)}.ko-it th{font-size:12px;color:#66727A;font-weight:600;text-align:left;padding:8px;border-bottom:1px solid var(--line,#E8ECE5);background:#FAFBF8}.ko-it td{padding:7px 8px;border-bottom:1px solid #F0F2ED;font-size:13px;vertical-align:top;overflow-wrap:anywhere}
.ko-it .r{text-align:right}.ko-it th:nth-child(1){width:24%}.ko-it th:nth-child(2){width:11%}.ko-it th:nth-child(3){width:9%}.ko-it th:nth-child(4){width:11%}.ko-it th:nth-child(5){width:20%}.ko-it th:nth-child(7){width:108px}.ko-it td small{display:block;color:#66727A;font-size:12px}.ko-it tr.hl td{background:#FFFBE8}
.ko-more{display:block;width:100%;border:1px solid var(--line,#E8ECE5);border-top:0;background:#fff;padding:10px 12px;text-align:left;color:var(--net-green-t,#4F7A22);font-weight:600;font-size:13px;min-height:40px}
#koBar{position:sticky;bottom:0;z-index:10}@media(max-width:820px){#koBar{bottom:calc(62px + var(--safe-b,env(safe-area-inset-bottom,0px)))}body.dc-kb #koBar{bottom:0}}.ko-bar .grow,.ko-fl .grow{flex:1 1 auto}.ko-bar{position:relative;display:flex;gap:10px 14px;align-items:center;flex-wrap:wrap;padding:12px 84px 12px 16px;margin:12px -16px -16px;border-top:1px solid var(--line,#E8ECE5);background:#fff;border-radius:0 0 16px 16px;box-shadow:0 -6px 18px rgba(32,50,25,.07)}
.ko-st{display:flex;gap:6px 14px;flex-wrap:wrap;font-size:13px;color:#66727A}.ko-st span{display:inline-flex;gap:6px;align-items:center}.ko-st i{font-style:normal;width:20px;height:20px;border-radius:50%;display:grid;place-items:center;font-size:11.5px;font-weight:700;background:#E9EDE5;color:#59665D}.ko-st .cur{color:var(--net-ink,#263238);font-weight:700}.ko-st .cur i{background:#F0A35F;color:#3B1E05}.ko-st .ok i{background:var(--net-btn,#91AF42);color:#fff}
.ko-ck{display:flex;gap:10px;align-items:center;border:1px solid var(--line,#E8ECE5);border-radius:12px;padding:10px 14px;margin:8px 0;cursor:pointer}.ko-ck input{width:19px;height:19px;accent-color:#6F9131}
.ko-ex{display:flex;gap:10px 14px;align-items:center;flex-wrap:wrap;border:1px solid var(--line,#E8ECE5);border-radius:12px;padding:12px 14px;margin:8px 0}.ko-ex>div:first-child{flex:1 1 260px}.ko-sh h3{font-size:14.5px;margin:16px 0 6px}.ko-sh h3:first-child{margin-top:0}
@media(max-width:1000px){.ko-it th:nth-child(7),.ko-it td.ko-act{display:none}.ko-it th:nth-child(1){width:27%}.ko-bar .ko-st{width:100%}}
@media(max-width:767px){.ko-day{width:100%;justify-content:space-between}.ko-dl{flex:1}.ko-cas{flex-basis:100%;gap:6px;flex-wrap:nowrap}.ko-ca{flex:1 1 0;padding:8px 10px}.ko-ca span{display:block;font-size:12px}
.ko-fl .seg{width:100%}.ko-fl .seg-b{flex:1;min-height:44px}.ko-it,.ko-it tbody{display:block;border:0}.ko-it thead{display:none}.ko-it tr{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:4px 8px;padding:12px;border:1px solid var(--line,#E8ECE5);border-top:0;background:#fff}
.ko-it td,.ko-it td.r{display:block;border:0;padding:0;text-align:left}.ko-it td.f{grid-column:1/-1}.ko-it td.l2{grid-column:span 2}.ko-it td[data-l]:before{content:attr(data-l);display:block;font-size:12px;color:#66727A}.ko-it td:empty{display:none}.ko-it td.ko-act{display:block;grid-column:1/-1}.ko-it .btn{min-height:44px;width:100%}
.ko-bar{margin:12px -12px -12px;border-radius:0;padding:10px 12px}.ko-bar .grow{display:none}.ko-st{width:100%;flex-wrap:nowrap;justify-content:space-between;gap:6px;font-size:12px}.ko-bar .btn{flex:2 1 0;min-height:48px;padding:8px 10px}.ko-bar .btn.sec{flex:1 1 0}.ko-ex .btn,.ko-ck{min-height:44px}}`;
    document.head.appendChild(s);
  }
  const outDay = m => U.day(m.date || st.day || today());
  const sameDay = (a, b) => !!a && U.day(a) === b;
  const pendingOf = items => items.filter(it => it.draftQuantity > 0 || it.shortQuantity > 0);
  const unscannedOf = items => items.filter(it => it.mustScan && it.unscannedQuantity > 0);
  const readyOf = items => items.filter(it => it.draftQuantity > 0 && !(it.mustScan && it.unscannedQuantity > 0));
  const tagOf = m => ((m.listStore || [])[0] || {}).tag || ((m.listPost || [])[0] || {}).tag || (m.lastPosted && m.lastPosted.tag) || '';

  function drawOut(box) {
    const day = st.day || today();
    box.innerHTML = '<div class="muted small">Đang tải…</div>';
    const ksNeed = can('scm-kstore') && st.setup && st.setup.hasKitchenStore;
    // XNK-1.2 (D-218 c): mở tab → chạy bù phiếu xuất ca (hàng vừa về được thêm vào phiếu Nháp) rồi mới đọc; chỉ người có quyền Sửa phiếu xuất, một lần mỗi ngày đang xem.
    const syncNeed = can('scm-issue', 'edit') && st.syncDay !== day && day >= today();
    const sync = syncNeed ? Store.act('MaterialIssue/SyncShiftIssues', { form: { Date: day }, quiet: true }).then(z => { st.syncDay = day; return z; }, () => null) : Promise.resolve(null);
    sync.then(() => Promise.all([Store.query('WarehouseToday/GetKitchenOut', Object.assign({ date: day }, st.shift ? { shiftCode: st.shift } : {})),
      ksNeed ? safe(Store.query('KitchenStore/GetToday', {})) : Promise.resolve(null)])).then(([x, k]) => {
      if (!box.isConnected) return;
      if (!x.ok || !x.data) { box.innerHTML = `<div class="muted">${esc(x.message || 'Không tải được việc xuất cho bếp')}</div>`; return; }
      const m = x.data, ks = k && k.ok && k.data && k.data.warehouseId ? k.data : null, re = () => drawOut(box);
      st.outBatches = m.listBatch || [];
      st.shift = m.shiftCode || st.shift;
      st.outModel = m;
      const shifts = m.listShift || [], view = st.outView === 'batch' ? 'batch' : 'item';
      const shName = (shifts.find(sh => sh.shiftCode === m.shiftCode) || {}).shiftName || m.shiftCode || '';
      const items = m.listItem || [], pend = pendingOf(items), uns = unscannedOf(pend), short = pend.filter(it => it.shortQuantity > 0);
      const flt = st.outFlt || 'all';
      // Thẻ ca: chờ xuất n · ca đang xem còn thiếu mà không còn phiếu chờ → chờ hàng về n · ca khác không còn phiếu chờ → không còn phiếu chờ.
      const caLbl = sh => sh.pendingItemCount ? `<span class="td">chờ xuất ${U.num(sh.pendingItemCount)}</span>`
        : sh.shiftCode === m.shiftCode ? (short.length ? `<span class="td">chờ hàng về ${U.num(short.length)}</span>` : '<span class="ok">đã xuất đủ</span>') : '<span>không còn phiếu chờ</span>';
      box.innerHTML = `<div class="ko-top"><span class="ko-day"><button type="button" data-kd="-1" aria-label="Ngày trước">‹</button><label class="ko-dl"><span>${day === today() ? 'Hôm nay ' + esc(U.date(day).slice(0, 5)) : esc(U.date(day))}</span><input type="date" id="kwDay" value="${day}" aria-label="Chọn ngày"></label><button type="button" data-kd="1" aria-label="Ngày sau">›</button></span>`
        + `<div class="ko-cas" role="group" aria-label="Ca">${shifts.map(sh => `<button type="button" class="ko-ca ${sh.shiftCode === m.shiftCode ? 'on' : ''}" data-ksh="${esc(sh.shiftCode || '')}" aria-pressed="${sh.shiftCode === m.shiftCode}"><b>${esc(sh.shiftName || sh.shiftCode || 'Ngoài ca')}</b><span>${caLbl(sh)}</span></button>`).join('') || '<span class="muted small" style="align-self:center">Ngày này chưa có mẻ nấu</span>'}</div></div>`
        + '<div id="koPs"></div><div id="koBand"></div>'
        + (view === 'item' && items.length ? `<div class="ko-fl"><button type="button" class="kw-chip ${flt === 'all' ? 'on' : ''}" data-kf="all">Tất cả ${U.num(pend.length)}</button><button type="button" class="kw-chip ${flt === 'scan' ? 'on' : ''}" data-kf="scan">Chưa quét tem ${U.num(uns.length)}</button><button type="button" class="kw-chip ${flt === 'short' ? 'on' : ''}" data-kf="short">Còn thiếu ${U.num(short.length)}</button><span class="grow"></span>` : '<div class="ko-fl"><span class="grow"></span>')
        + `<span class="seg" role="group" aria-label="Cách xem"><button type="button" class="seg-b ${view === 'item' ? 'on' : ''}" data-kvw="item" aria-pressed="${view === 'item'}">Theo nguyên liệu</button><button type="button" class="seg-b ${view === 'batch' ? 'on' : ''}" data-kvw="batch" aria-pressed="${view === 'batch'}">Theo mẻ</button></span></div>`
        + '<div id="kwOutT"></div><div id="koBar"></div>';
      box.querySelectorAll('[data-kd]').forEach(b => b.onclick = () => { st.day = U.addDays(day, +b.dataset.kd); st.shift = null; re(); });
      const di = box.querySelector('#kwDay'); if (di) di.onchange = () => { st.day = di.value || null; st.shift = null; re(); }; if (di) di.onclick = () => { try { di.showPicker(); } catch (e) { /* trình duyệt cũ: tự mở */ } };
      box.querySelectorAll('[data-ksh]').forEach(b => b.onclick = () => { if (b.dataset.ksh === (m.shiftCode || '')) return; st.shift = b.dataset.ksh; st.hl = null; re(); });
      box.querySelectorAll('[data-kvw]').forEach(b => b.onclick = () => { st.outView = b.dataset.kvw; re(); });
      box.querySelectorAll('[data-kf]').forEach(b => b.onclick = () => { st.outFlt = b.dataset.kf; re(); });
      drawPs(box.querySelector('#koPs'), m, day, re);
      drawBands(box.querySelector('#koBand'), m, shName, re);
      const tbox = box.querySelector('#kwOutT');
      const tbl = view === 'item' ? drawOutItems(tbox, m, shName, re) : drawOutBatches(tbox, box, m, ks, shName, re);
      if (view === 'item') drawBar(box.querySelector('#koBar'), m, shName, ks, re);
      const reqToday = (m.listExtraRequest || []).filter(r => !r.batchDate || sameDay(r.batchDate, day)).length;
      APP.khoTabCount('out', shifts.reduce((a, sh) => a + (sh.pendingItemCount || 0), 0) + reqToday);
      return tbl;
    });
  }

  // Việc phát sinh – MỘT dòng, bấm "Mở xử lý" ra hộp: bếp xin thêm (hôm nay / ngày khác) · bếp nhận lệch · phiếu bổ sung / khác còn nháp.
  function drawPs(el, m, day, re) {
    const reqs = m.listExtraRequest || [], today2 = reqs.filter(r => !r.batchDate || sameDay(r.batchDate, day)), other = reqs.filter(r => r.batchDate && !sameDay(r.batchDate, day));
    const drafts = (m.listExtraToday || []).filter(r => r.status === 'Draft' && !r.isKitchenRequest), diffs = (st.setup && st.setup.kitchenDeviationCount) || 0;
    const parts = [];
    if (today2.length) parts.push(`${U.num(today2.length)} yêu cầu bếp xin thêm`);
    if (diffs) parts.push(`${U.num(diffs)} dòng bếp nhận lệch`);
    if (drafts.length) parts.push(`${U.num(drafts.length)} phiếu bổ sung còn nháp`);
    if (other.length) parts.push(`${U.num(other.length)} yêu cầu của ngày khác`);
    if (!parts.length) { el.innerHTML = ''; return; }
    el.innerHTML = `<div class="ko-ps">${I('alert')}<span><b>Việc phát sinh:</b> ${parts.join(' · ')}</span><span class="grow"></span><button type="button" class="ko-lk" id="koPsGo">Mở xử lý</button></div>`;
    const open = () => openPs(m, day, today2, other, drafts, diffs, re);
    el.querySelector('#koPsGo').onclick = open;
    // XK-1: thẻ Việc của tôi "Bếp xin xuất thêm" → mở thẳng form của yêu cầu đó.
    if (st.req) { const r = reqs.find(z => z.id === st.req); st.req = null; if (r && can('scm-issue', 'edit') && APP.issueForm) APP.issueForm({ req: r, done: re }); else if (!r) UI.toast('Yêu cầu xin xuất thêm đã được xử lý', 'info'); }
  }
  function openPs(m, day, today2, other, drafts, diffs, re) {
    const canIss = can('scm-issue', 'edit') && !!APP.issueForm, hmS = v => (v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '');
    const reqRow = (r, i, g) => `<div class="ko-ex"><div><b>${esc(r.items || '')}</b>${r.isOverNorm ? ' <span class="badge red">Vượt định mức</span>' : ''}<div class="small muted">${esc(r.batchNumber || '')} ${esc(r.dishName || '')}${r.shiftName ? ' · ' + esc(r.shiftName) : ''}${r.batchDate && g === 'o' ? ' · nấu ' + esc(U.date(r.batchDate)) : ''} · ${esc(r.requestedByName || '')} ${hmS(r.requestedAt)}${r.reason ? ' · ' + esc(r.reason) : ''}</div></div>`
      + (canIss ? `<button type="button" class="btn sm" data-xn="${g}${i}">Không xuất</button><button type="button" class="btn sm primary" data-xr="${g}${i}">Lập phiếu xuất</button>` : '<span class="small muted">Nhân viên kho làm</span>') + '</div>';
    const pick = k => (k[0] === 't' ? today2 : other)[+k.slice(1)];
    UI.modal({ title: 'Việc phát sinh', size: 'lg',
      body: '<div class="ko-sh">'
        + (today2.length ? `<h3>Bếp xin thêm cho hôm nay</h3>${today2.map((r, i) => reqRow(r, i, 't')).join('')}` : '')
        + (diffs ? '<h3>Bếp nhận lệch số kho xuất</h3><div id="koDiff"></div>' : '')
        + (drafts.length ? `<h3>Phiếu bổ sung / khác còn nháp</h3>${drafts.map((r, i) => `<div class="ko-ex"><div><b>${esc(r.issueNumber || '')}</b> · ${esc(r.kindName || '')}<div class="small muted">${esc(r.items || '')}${r.reason ? ' · ' + esc(r.reason) : ''}</div></div>${canIss ? `<button type="button" class="btn sm" data-dx="${i}">Hủy nháp</button><button type="button" class="btn sm primary" data-dp="${i}">Ghi sổ</button>` : ''}</div>`).join('')}` : '')
        + (other.length ? `<h3>Bếp xin cho ngày khác</h3>${other.map((r, i) => reqRow(r, i, 'o')).join('')}` : '')
        + '</div><div class="small muted mt">Phiếu đã xuất xem ở <a href="#/scm-issue">Chứng từ kho › Xuất kho</a>.</div>',
      foot: '<button class="btn" data-close>Đóng</button>',
      onMount: (mm, close) => {
        const after = () => { close(); re(); };
        if (diffs && APP.khoKitchenDiff) APP.khoKitchenDiff(mm.querySelector('#koDiff'), { day, shift: m.shiftCode, reload: after });
        mm.querySelectorAll('[data-xr]').forEach(b => b.onclick = () => { close(); APP.issueForm({ req: pick(b.dataset.xr), done: re }); });
        mm.querySelectorAll('[data-xn]').forEach(b => b.onclick = () => { close(); APP.issueReject(pick(b.dataset.xn), re); });
        mm.querySelectorAll('[data-dp]').forEach(b => b.onclick = () => { close(); APP.issueScan(drafts[+b.dataset.dp].id, re); });
        mm.querySelectorAll('[data-dx]').forEach(b => b.onclick = () => { const r = drafts[+b.dataset.dx]; close();
          UI.confirm(`Hủy phiếu nháp <b>${esc(r.issueNumber || '')}</b>? Chưa trừ tồn nên không ảnh hưởng số kho.`, why => Store.act('MaterialIssue/Cancel', { form: { Id: r.id, Reason: why }, tables: KO_TABLES }).then(z => { if (z.ok) { UI.toast('Đã hủy phiếu nháp', 'ok'); re(); } }),
            { title: 'Hủy phiếu nháp', input: 'Lý do', required: true, ok: 'Hủy phiếu' }); });
      } });
  }

  // Dải trạng thái: giảm suất sau chốt (Giữ số cũ / Lấy số mới) · đã ghi sổ (Xem phiếu · In phiếu ca · Hủy lần xuất này).
  function drawBands(el, m, shName, re) {
    const parts = [], dec = m.listDecrease || [], lp = m.lastPosted, canPost = m.canPost && can('scm-issue', 'edit');
    if (dec.length) parts.push(`<div class="ko-nt o">${I('alert')}<span class="grow"><b>Khách giảm suất ${esc(shName)} ${U.num(m.decreasedPortions || 0)} suất sau chốt.</b> Phiếu đang nhiều hơn số bếp cần ở ${U.num(dec.length)} mặt hàng – xem cột Còn thiếu.</span>`
      + (canPost && m.productionPlanId ? '<button type="button" class="btn sm" data-kdc="1">Giữ số cũ</button><button type="button" class="btn sm primary" data-kdc="0">Lấy số mới</button>' : '<span class="small">Nhân viên kho chọn Giữ số cũ / Lấy số mới</span>') + '</div>');
    if (lp) {
      const at = lp.postedAt ? new Date(lp.postedAt).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) + (String(lp.postedAt).slice(0, 10) === today() ? '' : ' ' + U.date(lp.postedAt).slice(0, 5)) : '';
      parts.push(`<div class="ko-nt">${I('check')}<span class="grow">Đã xuất <b>${U.num(lp.itemCount)} mặt hàng</b>${at ? ' lúc ' + at : ''}${lp.postedByName ? ', ' + esc(lp.postedByName) : ''}. ${lp.kitchenReceived ? 'Bếp đã nhận.' : 'Bếp chưa nhận.'}</span>`
        + '<button type="button" class="ko-lk" data-kpv>Xem phiếu</button><button type="button" class="ko-lk" data-kpr>In phiếu ca</button>'
        + (canPost ? (lp.cancelBlockedReason ? `<span class="small muted">${esc(lp.cancelBlockedReason)}</span>` : '<button type="button" class="btn sm" data-kcx>Hủy lần xuất này</button>') : '') + '</div>');
    }
    el.innerHTML = parts.join('');
    el.querySelectorAll('[data-kdc]').forEach(b => b.onclick = () => {
      const keep = b.dataset.kdc === '1';
      Store.act('MaterialIssue/ResolveShiftDecrease', { form: { ProductionPlanId: m.productionPlanId, ShiftCode: m.shiftCode || '', Keep: keep }, tables: TABLES })
        .then(z => { if (!z.ok) return; UI.toast(esc((z.res && z.res.responseMessage) || (keep ? 'Đã giữ số cũ' : 'Đã lấy số mới')), 'ok'); re(); });
    });
    const pv = el.querySelector('[data-kpv]'); if (pv) pv.onclick = () => APP.go('scm-issue?q=' + encodeURIComponent(shName));
    const pr = el.querySelector('[data-kpr]'); if (pr) pr.onclick = () => printShift(m, shName);
    const cx = el.querySelector('[data-kcx]');
    if (cx) cx.onclick = () => UI.confirm(`Hủy lần xuất <b>${esc(shName)}</b> (${U.num(lp.issueCount)} phiếu, ${U.num(lp.itemCount)} mặt hàng)? Hàng về lại tồn kho và giữ chỗ lại cho ca. Bếp đã nhận hoặc mẻ đã nấu thì không hủy được.`,
      why => Store.act('MaterialIssue/CancelShift', { form: { Tag: lp.tag, Reason: why }, tables: KO_TABLES }).then(z => { if (!z.ok) return; UI.toast(esc((z.res && z.res.responseMessage) || 'Đã hủy lần xuất'), 'ok'); st.syncDay = null; re(); }), // chạy bù lại → phiếu Nháp của ca được lập lại để xuất lại
      { title: 'Hủy lần xuất này', input: 'Lý do hủy', required: true, ok: 'Hủy lần xuất', danger: true });
  }

  // KHO-FIX-2.1 f: in gộp một phiếu cho cả ca (mọi kho) – dữ liệu của màn, không cần chứng từ mới.
  function printShift(m, shName) {
    const w = window.open('', '_blank');
    if (!w) return UI.toast('Trình duyệt chặn cửa sổ in – cho phép cửa sổ bật lên', 'warn');
    const rows = (m.listItem || []).filter(it => it.issuedQuantity > 0 || it.draftQuantity > 0);
    const byWh = {}; rows.forEach(it => { const k = it.warehouseName || 'Kho'; (byWh[k] = byWh[k] || []).push(it); });
    let n = 0;
    const body = Object.keys(byWh).map(k => `<tr><td colspan="7" class="g">${esc(k)}</td></tr>` + byWh[k].map(it => `<tr><td>${++n}</td><td>${esc(it.ingredientName || '')}<div class="s">${esc(it.dishText || '')}</div></td><td class="n">${q3(it.needQuantity)}</td><td class="n">${q3(it.issuedQuantity)}</td><td class="n">${q3(it.draftQuantity)}</td><td>${esc(it.unitName || '')}</td><td>${esc(it.lotNumber || '')}</td></tr>`).join('')).join('');
    w.document.write(`<!DOCTYPE html><html lang="vi"><head><meta charset="utf-8"><title>Phiếu xuất ${esc(shName)} ${esc(U.date(outDay(m)))}</title><style>body{font:13px system-ui,sans-serif;margin:24px}h1{font-size:18px;margin:0 0 4px}table{width:100%;border-collapse:collapse;margin-top:12px}th,td{border:1px solid #999;padding:6px 8px;text-align:left;vertical-align:top}.n{text-align:right}.g{background:#eee;font-weight:700}.s{font-size:11px;color:#555}.sg{display:flex;justify-content:space-around;margin-top:40px}</style></head><body>
      <h1>PHIẾU XUẤT KHO CHO BẾP – ${esc(String(shName).toUpperCase())} NGÀY ${esc(U.date(outDay(m)))}</h1><div>In lúc ${esc(new Date().toLocaleString('vi-VN'))} · gộp mọi kho của ca</div>
      <table><thead><tr><th>#</th><th>Nguyên liệu</th><th class="n">Cần cả ca</th><th class="n">Đã xuất</th><th class="n">Chờ ghi sổ</th><th>Đơn vị</th><th>Lô</th></tr></thead><tbody>${body}</tbody></table>
      <div class="sg"><div>Bếp nhận</div><div>Nhân viên kho</div></div><script>window.onload=()=>window.print()<\/script></body></html>`);
    w.document.close();
  }

  // XNK-1.2 (D-218 d, e, f) + KHO-FIX-2.2: bảng nguyên liệu cả ca – mỗi kho một khối; mặt hàng đã xuất đủ gập lại.
  function drawOutItems(tbox, m, shName, re) {
    const items = m.listItem || [], stores = m.listStore || [], canScan = can('scm-issue', 'edit') && m.canPost;
    const flt = st.outFlt || 'all';
    const show = it => (flt === 'scan' ? it.mustScan && it.unscannedQuantity > 0 : flt === 'short' ? it.shortQuantity > 0 : true);
    const parts = [];
    if (!items.length) { tbox.innerHTML = '<div class="muted">Ca này chưa có nguyên liệu cần xuất.</div>'; return null; }
    const groups = [];
    items.forEach(it => { const key = it.warehouseId || ''; let g = groups.find(z => z.key === key); if (!g) groups.push(g = { key, name: it.warehouseName, rows: [] }); g.rows.push(it); });
    groups.sort((a, b) => (a.key ? 0 : 1) - (b.key ? 0 : 1));
    const unit = it => esc(it.unitName || '');
    const lotCell = it => {
      if (!it.draftQuantity && !it.issuedQuantity) return '<span class="muted">–</span>';
      const lot = it.lotNumber ? esc(it.lotNumber) : '<span class="muted">Tự trừ lô cũ nhất</span>';
      const tag = it.draftQuantity > 0 ? (it.mustScan ? (it.unscannedQuantity > 0 ? UI.tag('Chưa quét', 'orange') : UI.tag('Đã quét tem', 'green')) : '') : UI.tag('Đã xuất', 'green');
      return `${lot}${tag ? ' ' + tag : ''}`;
    };
    const shortCell = it => {
      if (it.shortQuantity > 0) return `<b class="bad">Thiếu ${q3(it.shortQuantity)} ${unit(it)}</b><div>${(it.listWhere || []).map(w => UI.tag(w.text || '', w.tone || 'gray')).join(' ')}</div>`;
      if (it.excessQuantity > 0) return `<span class="orange">Phiếu dư ${q3(it.excessQuantity)} ${unit(it)}</span>`;
      if (it.overQuantity > 0) return `<span class="small orange">Đã xuất dư ${q3(it.overQuantity)} ${unit(it)}, nhận lại qua Giao dư</span>`;
      return '<span class="good">Đủ</span>';
    };
    const row = it => `<tr data-ing="${esc(it.ingredientId)}" class="${st.hl && st.hl === it.ingredientId ? 'hl' : ''}"><td class="f"><b>${esc(it.ingredientName || '')}</b>${it.autoAdded ? ' ' + UI.tag('Vừa nhập kho, tự thêm', 'blue') : ''}${it.dishText ? `<small>${esc(it.dishText)}</small>` : ''}</td>`
      + `<td class="r" data-l="Cần cả ca">${q3(it.needQuantity)} ${unit(it)}${it.suppliedQuantity ? `<small>kho bảo quản cấp ${q3(it.suppliedQuantity)}</small>` : ''}${it.unitMissing ? '<small class="orange">Chưa quy được đơn vị</small>' : ''}</td>`
      + `<td class="r" data-l="Đã xuất">${it.issuedQuantity ? q3(it.issuedQuantity) : '<span class="muted">0</span>'}</td>`
      + `<td class="r" data-l="Xuất lần này">${it.draftQuantity ? `<b>${q3(it.draftQuantity)}</b>` : '<span class="muted">0</span>'}${it.partText ? `<small>${esc(it.partText)}</small>` : ''}</td>`
      + `<td class="l2" data-l="Lô">${lotCell(it)}</td><td class="f" data-l="Còn thiếu">${shortCell(it)}</td>`
      + `<td class="ko-act">${canScan && it.mustScan && it.unscannedQuantity > 0 ? `<button type="button" class="btn sm" data-kq="${esc(it.ingredientId)}">Quét tem</button>` : ''}</td></tr>`;
    const head = '<thead><tr><th>Nguyên liệu</th><th class="r">Cần cả ca</th><th class="r">Đã xuất</th><th class="r">Xuất lần này</th><th>Lô</th><th>Còn thiếu</th><th></th></tr></thead>';
    let shown = 0;
    groups.forEach(g => {
      const sm = stores.find(s => s.warehouseId === g.key);
      const todo = g.rows.filter(it => (it.draftQuantity > 0 || it.shortQuantity > 0) && show(it)), done = flt === 'all' ? g.rows.filter(it => !(it.draftQuantity > 0 || it.shortQuantity > 0)) : [];
      if (!todo.length && !done.length) return;
      shown += todo.length;
      const hd = g.key
        ? `<div class="ko-wh"><b>${esc(g.name || 'Kho')}</b>${sm ? `<span class="small muted">${U.num(sm.itemCount)} mặt hàng xuất lần này${sm.unscannedItemCount ? ` · <b class="orange">${U.num(sm.unscannedItemCount)} chưa quét tem</b>` : ''}</span>` : '<span class="small muted">Không còn phiếu chờ ghi sổ</span>'}</div>`
        : g.rows.some(it => it.shortQuantity > 0) ? '<div class="ko-wh"><b>Chưa có hàng trong kho</b><span class="small muted">Hàng về kho sẽ tự thêm vào ca</span></div>' : '<div class="ko-wh"><b>Đã xuất, không còn phiếu chờ</b></div>';
      const open = st.outDoneOpen && st.outDoneOpen[g.key];
      parts.push(`<div class="kw-sec">${hd}${todo.length || open ? `<table class="ko-it">${head}<tbody>${todo.map(row).join('')}${open ? done.map(row).join('') : ''}</tbody></table>` : ''}`
        + (done.length ? `<button type="button" class="ko-more" data-kmo="${esc(g.key)}">${U.num(done.length)} mặt hàng đã xuất đủ ${open ? '▴' : '▾'}</button>` : '') + '</div>');
    });
    if (!shown && flt !== 'all') parts.unshift(`<div class="muted mb">Không có mặt hàng ${flt === 'scan' ? 'chưa quét tem' : 'còn thiếu'}.</div>`);
    tbox.innerHTML = parts.join('');
    tbox.querySelectorAll('[data-kmo]').forEach(b => b.onclick = () => { st.outDoneOpen = st.outDoneOpen || {}; st.outDoneOpen[b.dataset.kmo] = !st.outDoneOpen[b.dataset.kmo]; re(); });
    tbox.querySelectorAll('[data-kq]').forEach(b => b.onclick = () => shiftScan(m, shName, re, b.dataset.kq));
    if (st.hl) { const r = tbox.querySelector(`tr[data-ing="${CSS.escape(st.hl)}"]`); if (r) setTimeout(() => r.scrollIntoView({ block: 'center', behavior: 'smooth' }), 60); else UI.toast('Mặt hàng này không có trong phiếu ca đang xem', 'info'); st.hl = null; }
    return null;
  }

  // Thanh việc tiếp theo (luôn thấy): 1 Quét tem · 2 Ghi sổ xuất · 3 Bếp nhận cả ca – mỗi lúc MỘT nút chính.
  function drawBar(el, m, shName, ks, re) {
    const items = m.listItem || [], pend = pendingOf(items), uns = unscannedOf(pend), ready = readyOf(pend), fresh = pend.filter(it => it.mustScan && it.draftQuantity > 0);
    const lp = m.lastPosted, canPost = m.canPost && can('scm-issue', 'edit');
    if (!items.length || (!pend.length && !lp)) { el.innerHTML = ''; return; }
    const step = uns.length ? 1 : ready.length ? 2 : 3;
    const cls = n => (n < step ? 'ok' : n === step ? 'cur' : '');
    const steps = `<div class="ko-st"><span class="${cls(1)}"><i>1</i>Quét tem ${U.num(fresh.length - uns.length)}/${U.num(fresh.length)}</span><span class="${cls(2)}"><i>2</i>Ghi sổ xuất</span><span class="${cls(3)}"><i>3</i>${lp && lp.kitchenReceived ? 'Bếp đã nhận' : 'Bếp nhận cả ca'}</span></div>`;
    let btns = '';
    if (!canPost) btns = '<span class="small muted">Nhân viên kho quét tem và ghi sổ</span>';
    else if (uns.length) btns = (ready.length ? `<button type="button" class="btn sec" data-kpost>Ghi sổ trước ${U.num(ready.length)} mặt hàng</button>` : '') + `<button type="button" class="btn primary" data-kscan>Quét tem ${U.num(uns.length)} mặt hàng</button>`;
    else if (ready.length) btns = `<button type="button" class="btn primary" data-kpost>Ghi sổ xuất ${esc(shName)} · ${U.num(ready.length)} mặt hàng</button>`;
    else btns = `<span class="small muted">${lp && lp.kitchenReceived ? 'Bếp đã nhận hàng của ca' : 'Chờ bếp nhận ở Bếp hôm nay'}${pend.some(it => it.shortQuantity > 0) ? ' · hàng thiếu về kho sẽ tự thêm vào ca' : ''}</span>`;
    el.innerHTML = `<div class="ko-bar">${steps}<span class="grow"></span>${btns}</div>`;
    const sb = el.querySelector('[data-kscan]'); if (sb) sb.onclick = () => shiftScan(m, shName, re);
    const pb = el.querySelector('[data-kpost]'); if (pb) pb.onclick = () => shiftPost(m, shName, ks, re);
  }

  // Quét tem cả ca: một lần quét → lô áp cho mọi phiếu ca cùng nguyên liệu (MaterialIssue/ScanShiftLot). Camera / máy quét qua APP.lotScanBox.
  const REASONS = [['BROKEN', 'Lô gợi ý hỏng / hư bao bì'], ['NOT_FOUND', 'Không tìm thấy lô gợi ý'], ['OTHER', 'Lý do khác']];
  function shiftScan(m0, shName, re, focusIng) {
    let m = m0, changed = false;
    const tag = tagOf(m);
    const list = () => (m.listItem || []).filter(it => it.mustScan && it.draftQuantity > 0);
    UI.modal({ title: `Quét tem ${esc(shName)}`, size: 'lg',
      body: '<div class="small mb" id="ssProg"></div><div id="ssBox"></div><div class="row-flex mt mb" style="align-items:center;gap:8px;flex-wrap:wrap"><label class="small" for="ssQty">Số lấy từ lô này</label><input class="input" id="ssQty" type="number" min="0" step="0.001" inputmode="decimal" placeholder="Để trống = đủ số cần" style="width:190px"></div><div id="ssReason"></div><div id="ssList"></div>',
      foot: '<button class="btn" data-close id="ssLater">Để sau</button><button class="btn primary" id="ssPost" hidden>Ghi sổ xuất ca</button>',
      onMount: (mm, close) => {
        const qty = mm.querySelector('#ssQty'), reasonBox = mm.querySelector('#ssReason');
        let pending = null;
        const draw = () => {
          const ls = list(), done = ls.filter(it => !(it.unscannedQuantity > 0)).length;
          mm.querySelector('#ssProg').innerHTML = `Đã quét <b>${U.num(done)}/${U.num(ls.length)}</b> mặt hàng tươi / sơ chế của ca. Hàng khô không cần quét – tự trừ lô cũ nhất.`;
          mm.querySelector('#ssList').innerHTML = ls.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Nguyên liệu</th><th>Lô gợi ý</th><th class="num">Số cần</th><th>Trạng thái</th></tr></thead><tbody>${ls.map(it => `<tr class="${focusIng === it.ingredientId ? 'hl' : ''}"><td><b>${esc(it.ingredientName || '')}</b><div class="small muted">${esc(it.warehouseName || '')}</div></td><td>${esc(it.lotNumber || '–')}</td><td class="num">${q3(it.unscannedQuantity > 0 ? it.unscannedQuantity : it.draftQuantity)} ${esc(it.unitName || '')}</td><td>${it.unscannedQuantity > 0 ? UI.tag('Chưa quét', 'orange') : UI.tag('Đã quét tem', 'green')}</td></tr>`).join('')}</tbody></table></div>` : '<div class="muted">Ca này không có hàng tươi / sơ chế cần quét.</div>';
          const all = ls.length && done === ls.length;
          mm.querySelector('#ssPost').hidden = !all;
        };
        const reload = () => Store.query('WarehouseToday/GetKitchenOut', { date: outDay(m), shiftCode: m.shiftCode || '' }).then(x => { if (x.ok && x.data) { m = x.data; draw(); } });
        const box = APP.lotScanBox(mm.querySelector('#ssBox'), code => send(code));
        const send = (code, reason, note) => Store.act('MaterialIssue/ScanShiftLot', { form: { Tag: tag, Code: code, Quantity: Number(qty.value) > 0 ? Number(qty.value) : '', Reason: reason || '', ReasonNote: note || '' }, tables: KO_TABLES, quiet: true }).then(r => {
          if (!r.ok) { box.say(`${I('alert')} ${esc(r.message || 'Không quét được')}`, 'err'); return; }
          const s = r.data || {};
          if (s.status === 'NEED_REASON') {
            pending = { code }; box.say('', '');
            reasonBox.innerHTML = `<div class="notice warn mb">${I('alert')}<div><b>${esc(s.message || '')}</b><div class="row-flex mt">${REASONS.map(([k, lb]) => `<button class="btn sm ${k === 'OTHER' ? '' : 'orange'}" data-rs="${k}">${lb}</button>`).join('')}<button class="btn sm" data-rs="">Quét lại lô đúng</button></div><div class="mt" id="ssOther" hidden><input class="input" id="ssOtherNote" placeholder="Ghi rõ lý do (ít nhất 3 ký tự)"><button class="btn sm orange mt" id="ssOtherGo">Dùng lô ${esc(s.lotNumber || '')}</button></div></div></div>`;
            reasonBox.querySelectorAll('[data-rs]').forEach(b => b.onclick = () => {
              const k = b.dataset.rs;
              if (!k) { pending = null; reasonBox.innerHTML = ''; return; }
              if (k === 'OTHER') { reasonBox.querySelector('#ssOther').hidden = false; reasonBox.querySelector('#ssOtherNote').focus(); return; }
              send(pending.code, k);
            });
            reasonBox.querySelector('#ssOtherGo').onclick = () => { const n = reasonBox.querySelector('#ssOtherNote').value.trim(); if (n.length < 3) return UI.toast('Ghi rõ lý do (ít nhất 3 ký tự)', 'err'); send(pending.code, 'OTHER', n); };
            return;
          }
          pending = null; reasonBox.innerHTML = ''; qty.value = ''; changed = true;
          box.say(`${I('check')} ${esc(s.message || 'Đã xác nhận')}`, 'ok');
          return reload();
        });
        draw();
        const end = () => { if (box.stop) box.stop(); };
        mm.querySelector('#ssLater').addEventListener('click', () => { end(); if (changed) re(); });
        mm.closest('.overlay').addEventListener('click', e => { if ((e.target.classList && e.target.classList.contains('overlay')) || (e.target.closest && e.target.closest('.btn-close'))) { end(); if (changed) re(); } });
        mm.querySelector('#ssPost').onclick = () => { end(); close(); re(); setTimeout(() => shiftPost(m, shName, null, re), 50); };
      } });
  }

  // Ghi sổ xuất ca: chọn kho (mặc định kho có hàng ghi sổ được) – báo hàng chưa quét / còn thiếu / kho bảo quản chưa cấp; chạy từng kho, báo kho lỗi.
  function shiftPost(m, shName, ks, re) {
    const stores = (m.listStore || []).filter(s => s.itemCount > 0), items = m.listItem || [], pend = pendingOf(items), uns = unscannedOf(pend), short = pend.filter(it => it.shortQuantity > 0);
    const readyIn = wid => readyOf(pend).filter(it => it.warehouseId === wid).length;
    const batchIds = new Set((m.listBatch || []).map(b => b.productionBatchId));
    const notSup = ks ? (ks.listSupply || []).filter(s => !s.done && batchIds.has(s.productionBatchId)) : [];
    const list = (arr, f) => arr.slice(0, 6).map(f).join(', ') + (arr.length > 6 ? ` và ${U.num(arr.length - 6)} mặt hàng khác` : '');
    UI.modal({ title: `Ghi sổ xuất ${esc(shName)}`, size: 'md',
      body: `<div class="mb">Xuất cho bếp nấu <b>${esc(shName)}</b> ngày ${esc(U.date(outDay(m)))}.</div>`
        + stores.map((s, i) => { const n = readyIn(s.warehouseId); return `<label class="ko-ck"><input type="checkbox" data-pw="${i}" ${n ? 'checked' : 'disabled'}><span><b>${esc(s.warehouseName || 'Kho')}</b> · ${U.num(n)} mặt hàng ghi sổ được${s.unscannedItemCount ? ` · <span class="orange">${U.num(s.unscannedItemCount)} chưa quét tem – để lại</span>` : ''}</span></label>`; }).join('')
        + (uns.length ? `<div class="notice warn mt">${I('alert')}<div>Chưa xuất ${U.num(uns.length)} mặt hàng chưa quét tem: ${list(uns, it => esc(it.ingredientName || ''))}. Sẽ phải ghi sổ thêm một lần nữa.</div></div>` : '')
        + (short.length ? `<div class="notice mt">${I('info')}<div>Còn thiếu: ${list(short, it => `${esc(it.ingredientName || '')} ${q3(it.shortQuantity)} ${esc(it.unitName || '')}`)}. Hàng về kho sẽ tự thêm vào ca.</div></div>` : '')
        + (notSup.length ? `<div class="notice warn mt">${I('alert')}<div>Kho bảo quản chưa cấp cho ${U.num(notSup.length)} mẻ – nên cấp trước để kho không xuất trùng phần đó.</div></div>` : '')
        + '<div class="small muted mt">Ghi sổ xuất vẫn hủy được khi bếp chưa nhận và mẻ chưa nấu.</div>',
      foot: '<button class="btn" data-close>Quay lại</button><button class="btn primary" id="spGo">Ghi sổ</button>',
      onMount: (mm, close) => {
        const go = mm.querySelector('#spGo');
        const label = () => { const n = [...mm.querySelectorAll('[data-pw]:checked')].reduce((a, c) => a + readyIn(stores[+c.dataset.pw].warehouseId), 0); go.textContent = `Ghi sổ ${U.num(n)} mặt hàng`; go.disabled = !n; };
        mm.querySelectorAll('[data-pw]').forEach(c => c.onchange = label); label();
        go.onclick = () => {
          const pick = [...mm.querySelectorAll('[data-pw]:checked')].map(c => stores[+c.dataset.pw]);
          if (!pick.length) return;
          go.disabled = true; go.textContent = 'Đang ghi sổ…'; // chặn bấm 2 lần; máy chủ khóa theo phiếu nên bấm lại không trừ trùng
          const ok = [], bad = [];
          pick.reduce((p, s) => p.then(() => Store.act('MaterialIssue/PostShiftByWarehouse', { form: { Tag: s.tag, WarehouseId: s.warehouseId }, tables: KO_TABLES, quiet: true })
            .then(z => { if (z.ok && !(z.res && z.res.data === 0)) ok.push(s.warehouseName); else bad.push(`${s.warehouseName}: ${(z.res && z.res.responseMessage) || z.message || 'không ghi sổ được'}`); }, () => bad.push(`${s.warehouseName}: mất kết nối – mở lại màn để xem kho đã ghi sổ chưa`))), Promise.resolve())
            .then(() => {
              close();
              if (ok.length) UI.toast(`Đã ghi sổ xuất ${esc(ok.join(', '))}` + (bad.length ? `<br>${bad.map(esc).join('<br>')}` : ''), bad.length ? 'warn' : 'ok');
              else UI.toast(bad.map(esc).join('<br>') || 'Chưa ghi sổ được', 'err');
              re();
            });
        };
      } });
  }

  function drawOutBatches(tbox, box, m, ks, shName, re) {
      const showKs = m.hasKitchenStore, canScan = can('scm-issue', 'edit') && !!APP.issueScan;
      const supOf = id => ks && (ks.listSupply || []).find(s2 => s2.productionBatchId === id && !s2.done);
      const rows = [];
      (m.listBatch || []).forEach(b => (b.listLine.length ? b.listLine : [null]).forEach((l, i) => rows.push({ Id: b.productionBatchId + '_' + i, b, l: l || {}, empty: !l })));
      const issueCell = r => {
        const l = r.l; if (r.empty) return '<span class="muted">Chưa có phiếu xuất</span>';
        if (!l.materialIssueId) return showKs ? '<span class="small muted">Kho bảo quản cấp đủ</span>' : '<span class="muted">–</span>';
        const tg = ISS_TAG[l.issueStatus] || [l.issueStatus || '', 'gray'];
        // KBEP-1: phiếu xuất cả ca lập theo lệnh – số trên dòng là phần của mẻ (chia theo suất), cùng số Bếp hôm nay.
        return `${q3(l.issueQuantity)} <span class="small muted">${esc(l.materialIssueNumber || '')}${l.sharedBatchCount ? ` · phiếu ca chung ${U.num(l.sharedBatchCount)} mẻ` : ''}</span><div class="small">${l.lotNumber ? 'Lô ' + esc(l.lotNumber) + (l.lotConfirmed ? ' ✓' : '') : '<span class="muted">Không theo lô</span>'}${l.fefoDeviationReason ? ' · lệch hạn: ' + esc(l.fefoDeviationReason) : ''}</div>${UI.tag(tg[0], tg[1])}`;
      };
      const cols = [{ k: 'ing', label: 'Nguyên liệu', render: r => (r.empty ? '<span class="muted">Mẻ chưa có dòng nguyên liệu</span>' : `<b>${esc(r.l.ingredientName || '')}</b>`), sortv: r => r.l.ingredientName || '' },
        { k: 'need', label: 'Cần cho mẻ', num: true, render: r => (r.empty ? '' : `${q3(r.l.needQuantity)} ${esc(r.l.unitName || '')}`), sortv: r => r.l.needQuantity || 0 }];
      if (showKs) cols.push({ k: 'sup', label: '① Kho bảo quản cấp', num: true, render: r => (r.empty ? '' : r.l.suppliedQuantity ? `<b>${q3(r.l.suppliedQuantity)}</b>` : supOf(r.b.productionBatchId) ? '<span class="small orange">Chờ cấp</span>' : '<span class="muted">Không có</span>'), sortv: r => r.l.suppliedQuantity || 0 });
      cols.push({ k: 'iss', label: '② Kho xuất', render: issueCell, sortv: r => r.l.issueQuantity || 0 },
        { k: 'rcv', label: 'Bếp nhận', num: true, render: r => (r.empty || r.l.receivedQuantity == null ? '<span class="muted">Chưa cân</span>' : `<b class="${r.l.deviation ? 'orange' : ''}">${q3(r.l.receivedQuantity)}</b>${r.l.deviation ? `<div class="small orange">lệch ${U.num(r.l.deviationPercent, 1)} %</div>` : ''}`), sortv: r => r.l.receivedQuantity || 0 });
      const tbl = UI.table(tbox, { rows,
        // Anh báo 12/12: nhóm mẻ nấu mở / gập như tab Nhận hàng (▾ + dòng con thụt lề), nhớ mẻ đang gập khi vẽ lại.
        group: { fold: true, closed: st.outClosed, key: r => r.b.productionBatchId, order: r => (r.b.startAt || '9') + '|' + (r.b.batchNumber || ''),
          head: (r, g) => { const b = r.b, sp = supOf(b.productionBatchId), dev = g.some(z => z.l.deviation);
            return `<div class="kw-gh"><b>${esc(b.batchNumber || '')}</b><span>${esc(b.dishName || '')}</span><span class="small muted">${b.startAt ? 'nấu ' + hm(b.startAt) + ' · ' : ''}${esc(b.productionOrderNumber || '')}</span>`
              + (dev ? `<button class="btn xs" data-kv="${esc(b.productionBatchId)}">Xem lệch</button>` : '') + '<span class="grow"></span>'
              + (sp && m.canSupply && APP.kstoreApi ? `<button class="btn xs primary" data-ks="${esc(b.productionBatchId)}">① Cấp cho mẻ</button>` : sp ? '<span class="small muted">Chờ kho bảo quản cấp</span>' : '') + '</div>'; } },
        cols,
        actions: r => (!r.empty && r.l.issueStatus === 'Draft' && r.l.materialIssueId ? (canScan ? `<button class="btn xs orange" data-kq="${esc(r.l.materialIssueId)}">Quét lô</button>` : '<span class="small muted">Nhân viên kho làm</span>') : ''),
        list2: { item: 'dòng', unit: 'dòng', placeholder: 'Tìm nguyên liệu, mẻ, món, số phiếu…',
          searchText: r => [r.b.batchNumber, r.b.dishName, r.b.productionOrderNumber, r.l.materialIssueNumber, r.l.lotNumber].filter(Boolean).join(' '),
          filters: [{ k: 'iss', label: 'Phiếu kho', get: r => (r.l.issueStatus ? (ISS_TAG[r.l.issueStatus] || [r.l.issueStatus])[0] : null) },
            { k: 'dev', label: 'Bếp nhận', get: r => (r.empty ? null : r.l.receivedQuantity == null ? 'Chưa cân' : r.l.deviation ? 'Lệch' : 'Khớp'), order: ['Lệch', 'Chưa cân', 'Khớp'] }] },
        after: root => {
          root.querySelectorAll('[data-kq]').forEach(b => b.onclick = e => { e.stopPropagation(); APP.issueScan(b.dataset.kq, re); });
          root.querySelectorAll('[data-ks]').forEach(b => b.onclick = e => { e.stopPropagation(); const sp = supOf(b.dataset.ks); if (sp) APP.kstoreApi.supply(ks, sp, re); });
          root.querySelectorAll('[data-kv]').forEach(b => b.onclick = e => { e.stopPropagation(); APP.go('prod-batch-detail?id=' + encodeURIComponent(b.dataset.kv)); });
        } });
      // Chân bảng: Ghi sổ xuất Ca n (MaterialIssue/PostShift) – theo từng nhóm kế hoạch × ca còn Nháp.
      const posts = (m.listPost || []).filter(g => g.draftCount);
      if (posts.length) {
        const foot = document.createElement('div'); foot.className = 'kw-foot';
        foot.innerHTML = posts.map((g, i) => `<span class="small muted">${esc(g.planNumber || '')}: ${U.num(g.draftCount)} phiếu nháp · ${U.num(g.draftLineCount)} dòng${g.unconfirmedLineCount ? ` · <b class="orange">${U.num(g.unconfirmedLineCount)} dòng chưa quét lô</b>` : ''}</span>`
          + (m.canPost ? `<button class="btn primary" data-kp="${i}">Ghi sổ xuất ${esc(shName)}${posts.length > 1 ? ' – ' + esc(g.planNumber || '') : ''}</button>` : '<span class="small muted">Nhân viên kho ghi sổ</span>')).join('');
        box.appendChild(foot);
        foot.querySelectorAll('[data-kp]').forEach(b => b.onclick = () => {
          const g = posts[+b.dataset.kp];
          UI.confirm(`Ghi sổ <b>${U.num(g.draftCount)}</b> phiếu xuất Nháp của <b>${esc(shName)}</b> (kế hoạch ${esc(g.planNumber || '')})?${g.unconfirmedLineCount ? `<div class="warn mt">Còn <b>${U.num(g.unconfirmedLineCount)}</b> dòng chưa quét lô: hàng khô trừ tự động theo hạn dùng; hàng tươi / sơ chế chưa quét <b>không ghi sổ</b> – để lại phiếu Nháp chờ quét tem (LOTX-1).</div>` : ''} Tồn kho bị trừ, giữ chỗ giảm theo số xuất; ghi sổ xong không hoàn tác được.`,
            () => Store.act('MaterialIssue/PostShift', { form: { Tag: g.tag }, tables: TABLES }).then(z => { if (!z.ok) return; const msg = (z.res && z.res.responseMessage) || z.message || 'Đã ghi sổ xuất ca'; UI.toast(esc(msg), /lỗi|chờ quét/i.test(msg) || (z.res && z.res.data === 0) ? 'warn' : 'ok'); re(); }),
            { title: 'Ghi sổ xuất kho cả ca', ok: 'Ghi sổ' });
        });
      }
      box.insertAdjacentHTML('beforeend', `<div class="small muted mt">${showKs ? 'Thứ tự: ① kho bảo quản cấp hàng dư trước' + (m.kitchenStoreEnabled ? ' (số cấp trừ vào phiếu Nháp của Kho)' : '') + ' → ② Kho xuất phần thiếu. ' : ''}Bếp nhận lệch quá ${U.num(m.tolerancePercent || 2, 1)} % tô cam – bấm Xem lệch mở mẻ.</div>`);
      return tbl;
  }

  // ---------------------------------------------------------------- Cuối ngày
  function drawEnd(box) {
    box.innerHTML = '<div class="muted small">Đang tải…</div>';
    const doKho = mainKho(), doKs = can('scm-kstore') && st.setup && st.setup.hasKitchenStore;
    Promise.all([doKho ? safe(Store.query('WarehouseToday/GetToday', {})) : null, doKs ? safe(Store.query('KitchenStore/GetToday', {})) : null]).then(([a, b]) => {
      if (!box.isConnected) return;
      const re = () => drawEnd(box), parts = [];
      const m = a && a.ok && a.data, ks = b && b.ok && b.data && b.data.warehouseId ? b.data : null;
      if (m) {
        const q = m.listQuickCount || [], posted = m.quickCountStatus === 'Posted' || m.quickCountStatus === 'Approved';
        const canC = m.canCount && can('scm-stockcount', 'add');
        parts.push(`<div class="kw-sec"><h3>Kiểm nhanh cuối ngày – Kho hàng hóa</h3><div class="small muted mb">Hệ thống chọn sẵn tối đa ${U.num(q.length || 12)} mặt hàng (có nhập / xuất hôm nay, giá trị cao). Kho bảo quản do nhân viên kho bảo quản kiểm.</div>`
          + (q.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Mặt hàng</th><th class="num">Tồn trên sổ</th><th>Lý do chọn</th></tr></thead><tbody>${q.map(i => `<tr><td><b>${esc(i.ingredientName || '')}</b><div class="small muted">${esc(i.ingredientCode || '')}</div></td><td class="num">${q3(i.systemQuantity)} ${esc(i.unitName || '')}</td><td>${esc(i.reason || '')}</td></tr>`).join('')}</tbody></table></div>` : '<div class="muted">Hôm nay không có mặt hàng cần kiểm nhanh.</div>')
          + `<div class="kw-foot">${m.quickCountNumber ? `<span class="small">Phiếu ${esc(m.quickCountNumber)} · ${posted ? UI.tag('Đã ghi sổ', 'green') : UI.tag('Đang đếm', 'blue')}</span>` : ''}`
          + (posted ? '' : canC && q.length ? `<button class="btn primary" id="kwQc">${m.quickCountId ? 'Đếm tiếp' : 'Bắt đầu đếm'}</button>` : q.length ? '<span class="small muted">Nhân viên kho kiểm</span>' : '') + '</div></div>');
      }
      if (ks) {
        const bq = (ks.listStage || []).find(s2 => s2.code === 'bqend'), counted = bq && bq.done > 0;
        parts.push(`<div class="kw-sec"><h3>Kiểm kê cuối ngày – Kho bảo quản</h3><div class="small muted mb">${U.num((ks.listHolding || []).length)} lô đang giữ – đếm toàn bộ hàng ở kho bảo quản, quét tem lô.</div>`
          + `<div class="kw-foot">${counted ? UI.tag('Đã kiểm kê hôm nay', 'green') : ks.canCount ? '<button class="btn primary" id="kwKs">Bắt đầu đếm</button>' : '<span class="small muted">Nhân viên kho bảo quản kiểm</span>'}</div></div>`);
      }
      box.innerHTML = parts.join('') || '<div class="muted">Không có việc cuối ngày.</div>';
      const qb = box.querySelector('#kwQc');
      if (qb) qb.onclick = () => {
        const open = id => (APP.scmStockCount ? APP.scmStockCount.countModal(id) : APP.go('scm-stockcount'));
        if (m.quickCountId) return open(m.quickCountId);
        Store.act('StockCount/Create', { form: { WarehouseId: m.warehouseId, CountType: 'DAILY', Note: 'Kiểm nhanh cuối ngày (Việc kho hôm nay)', ListIngredientId: m.listQuickCount.map(i => i.ingredientId) }, tables: TABLES, quiet: true })
          .then(r => { if (!r.ok) return UI.toast(esc(r.message || 'Không lập được phiếu kiểm'), 'err'); const id = r.res && r.res.data && r.res.data.stockCount && r.res.data.stockCount.id; re(); if (id) open(id); });
      };
      const kb = box.querySelector('#kwKs'); if (kb) kb.onclick = () => APP.kstoreApi.endCount(ks, re);
      let n = 0;
      if (m && !(m.quickCountStatus === 'Posted' || m.quickCountStatus === 'Approved') && (m.listQuickCount || []).length) n++;
      if (ks && !((ks.listStage || []).find(s2 => s2.code === 'bqend') || {}).done) n++;
      APP.khoTabCount('end', n);
    });
  }

  // ---------------------------------------------------------------- Đã xong
  const KIND = { RECEIVE: ['Nhận hàng', 'blue'], WEIGH: ['Cân sau sơ chế', 'blue'], POST: ['Nhập kho', 'green'], ISSUE: ['Xuất cho bếp', 'green'], SUPPLY: ['Kho bảo quản cấp', 'green'],
    LEFTOVER: ['Nhận dư', 'orange'], TRANSFER: ['Chuyển kho', 'blue'], COUNT: ['Kiểm kê', 'blue'], DISPOSAL: ['Hủy hàng', 'red'], OTHER: ['Việc khác', 'gray'] };
  function drawDone(box) {
    const day = st.day || today();
    box.innerHTML = '<div class="muted small">Đang tải…</div>';
    Store.query('WarehouseToday/GetDone', { date: day }).then(x => {
      if (!box.isConnected) return;
      if (!x.ok) { box.innerHTML = `<div class="muted">${esc(x.message || 'Không tải được việc đã xong')}</div>`; return; }
      const rows = listOf(x).map((r, i) => Object.assign({ Id: 'd' + i }, r)), re = () => drawDone(box), ksOn = st.setup && st.setup.hasKitchenStore;
      const pre = `<span class="row-flex" style="gap:4px"><button type="button" class="btn" data-kd="-1" aria-label="Ngày trước">‹</button><input type="date" class="input" id="kwDay" value="${day}" style="width:150px" aria-label="Ngày"><button type="button" class="btn" data-kd="1" aria-label="Ngày sau">›</button></span>`;
      UI.table(box, { rows, sort: 'at', dir: -1,
        cols: [{ k: 'at', label: 'Lúc', render: r => esc(hm(r.at)), sortv: r => r.at || '' },
          { k: 'kind', label: 'Việc', render: r => UI.tag((KIND[r.kind] || KIND.OTHER)[0], (KIND[r.kind] || KIND.OTHER)[1]), text: r => (KIND[r.kind] || KIND.OTHER)[0] },
          { k: 'title', label: 'Nội dung', render: r => `<div class="dl-one" title="${esc(r.title || '')}">${esc(r.title || '')}</div>` },
          { k: 'warehouseName', label: 'Kho', render: r => esc(r.warehouseName || '') },
          { k: 'byName', label: 'Người làm', render: r => esc(r.byName || '') }],
        onRow: k => { const r = rows.find(z => z.Id === k); if (r && r.link) APP.go(r.link.replace(/^#\//, '')); },
        list2: { item: 'việc', unit: 'việc', placeholder: 'Tìm việc, chứng từ, người làm…', pre, searchText: r => [r.title, r.byName, r.warehouseName].filter(Boolean).join(' '),
          filters: [{ k: 'kind', label: 'Việc', get: r => (KIND[r.kind] || KIND.OTHER)[0] }].concat(ksOn ? [{ k: 'wt', label: 'Loại kho', get: r => (r.kitchenStore ? 'Kho bảo quản' : 'Kho hàng hóa') }] : []) },
        after: root => {
          root.querySelectorAll('[data-kd]').forEach(b => b.onclick = () => { st.day = U.addDays(day, +b.dataset.kd); re(); });
          const di = root.querySelector('#kwDay'); if (di) di.onchange = () => { st.day = di.value || null; re(); };
        } });
      APP.khoTabCount('done', rows.length);
    });
  }

  APP.register(ID, view);
  // D-188 b, q: 3 màn cũ ẩn khỏi menu, giữ mã làm quyền – route cũ → đúng tab của Việc kho hôm nay.
  APP.register('scm-kstore', () => APP.go(ID + '?tab=keep'));
  APP.register('scm-prep', () => APP.go(ID + '?tab=prep'));
  APP.register('scm-wh-status', () => APP.go(ID + '?tab=all'));
})();

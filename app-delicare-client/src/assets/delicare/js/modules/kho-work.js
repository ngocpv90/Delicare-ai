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
.kw-chip.r{border-color:#f3c2c2;background:#fdf2f2;color:#b42318}.kw-chip.o{border-color:#f7d3b4;background:#fff6ee;color:#b54708}
.kw-who{font-size:12px;color:#6b7a70;margin:0 0 8px;padding:8px 16px 0}.kw-who:empty{display:none}.kw-bar{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin-bottom:10px}
.kw-gh{display:flex;gap:10px;align-items:center;flex-wrap:wrap}.kw-foot{display:flex;gap:10px;align-items:center;flex-wrap:wrap;justify-content:flex-end;margin-top:12px}
.kw-st{font-size:12px}.kw-grp{align-self:center;font-size:11px;font-weight:700;letter-spacing:.04em;color:#6F9131;background:#EFF5E5;border-radius:6px;padding:2px 8px;margin:0 2px 0 10px;white-space:nowrap}.kw-sec{margin-bottom:16px}#kwExtra .kw-sec{padding:0 16px}.kw-sec h3{font-size:15px;font-weight:600;margin:0 0 6px}#kwOutT .tag,#kwExtra .tag{white-space:normal;max-width:100%}`;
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
      out.out = ((x && x.ok && x.data && x.data.listShift) || []).reduce((a, sh) => a + (sh.draftLineCount || 0), 0);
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
    if (p.req && st.reqSeen !== p.req) { st.reqSeen = p.req; st.req = p.req; st.tab = 'out'; } // XK-1: thẻ Việc của tôi "Bếp xin xuất thêm" → mở form
    Store.query('WarehouseToday/GetSetup', {}).then(x => {
      if (!el.isConnected) return;
      const s = st.setup = (x && x.ok && x.data) || { prepMode: 'OFF', hasKitchenStore: false };
      const list = visible(s);
      if (!list.length) { el.innerHTML = APP.header(f, '', { noNote: true, noSub: true }) + '<div class="card panel muted">Anh/chị chưa được phân việc kho.</div>'; return; }
      if (!st.tab || !list.some(t => t.k === st.tab)) st.tab = defTab(list);
      const auto = APP.autoLabelOn ? APP.autoLabelOn() : true;
      const head = (can(ID, 'edit') || can('scm-gr', 'edit')) && APP.autoLabelSet ? `<label class="btn" style="gap:6px"><input type="checkbox" id="kwAuto" ${auto ? 'checked' : ''}> Tự in tem khi lưu</label>` : '';
      el.innerHTML = APP.header(f, head, { noNote: true, sub: '<div class="kw-chips" id="kwChips"></div>' })
        // KHO-6.2 (D-192 d): bản cài chưa bật FULL → báo rõ, không ẩn im lặng.
        + (s.prepMode !== 'FULL' && mainKho() ? `<div class="notice info kw-prepoff">${I('info')}<div>Bản cài chưa bật sơ chế đầy đủ – hàng nhận xong vào thẳng kho hàng hóa, không có bước giao Tổ sơ chế (quản trị viên bật trong cài đặt Sơ chế).</div></div>` : '')
        + `<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" id="kwTabs">${list.map(t => grpHead(list, t) + `<button type="button" class="tab ${t.k === st.tab ? 'active' : ''}" data-kwt="${t.k}">${esc(t.label)}<span class="dl-c ${WARN.has(t.k) && st.counts[t.k] ? 'w' : ''}">${st.counts[t.k] != null ? U.num(st.counts[t.k]) : ''}</span></button>`).join('')}</div>`
        + `<div class="kw-who" id="kwWho"></div><div id="kwBody"><div class="muted small">Đang tải…</div></div></div>`;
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
    if (st.tab === 'out' && hd && !ob && can('scm-issue', 'add') && APP.issueForm) { hd.insertAdjacentHTML('afterbegin', `<button class="btn primary" id="kwIssue">${I('plus')} Lập phiếu xuất</button>`); hd.querySelector('#kwIssue').onclick = () => APP.issueForm({ kind: 'EXTRA', batches: st.outBatches, done: () => { const b2 = document.querySelector('[data-kwt="out"]'); if (b2) { st.tab = ''; b2.click(); } } }); }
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
  const ISS_TAG = { Draft: ['Nháp – chờ ghi sổ', 'orange'], Issued: ['Đã ghi sổ', 'green'], Cancelled: ['Đã hủy', 'gray'] };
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
      box.innerHTML = '<div id="kwKdiff"></div><div id="kwExtra"></div><div id="kwOutBar" class="kw-bar"></div><div id="kwOutT"></div>';
      // XNK-1.0 (D-218 h): khối Bếp nhận lệch (làn B – kho-kitchen-diff.js); giữ điểm gắn này khi làn A sửa drawOut.
      if (APP.khoKitchenDiff) APP.khoKitchenDiff(box.querySelector('#kwKdiff'), { day, shift: st.shift, reload: re });
      drawExtra(box.querySelector('#kwExtra'), m, re);
      st.shift = m.shiftCode || st.shift;
      const shifts = m.listShift || [];
      const view = st.outView === 'batch' ? 'batch' : 'item';
      const bar = box.querySelector('#kwOutBar');
      bar.innerHTML = `<span class="row-flex" style="gap:4px"><button type="button" class="btn sm" data-kd="-1" aria-label="Ngày trước">‹</button><input type="date" class="input" id="kwDay" value="${day}" style="width:150px" aria-label="Ngày"><button type="button" class="btn sm" data-kd="1" aria-label="Ngày sau">›</button></span>`
        + (shifts.length ? `<select class="select" id="kwShift" style="max-width:220px" aria-label="Ca">${shifts.map(sh => `<option value="${esc(sh.shiftCode || '')}" ${sh.shiftCode === m.shiftCode ? 'selected' : ''}>${esc(sh.shiftName || sh.shiftCode || 'Không ca')}${sh.draftLineCount ? ` – còn ${U.num(sh.draftLineCount)} dòng nháp` : ''}</option>`).join('')}</select>` : '')
        + `<span class="seg" role="group" aria-label="Cách xem"><button type="button" class="seg-b ${view === 'item' ? 'on' : ''}" data-kvw="item" aria-pressed="${view === 'item'}">Theo nguyên liệu</button><button type="button" class="seg-b ${view === 'batch' ? 'on' : ''}" data-kvw="batch" aria-pressed="${view === 'batch'}">Theo mẻ</button></span>`;
      bar.querySelectorAll('[data-kd]').forEach(b => b.onclick = () => { st.day = U.addDays(day, +b.dataset.kd); st.shift = null; re(); });
      const di = bar.querySelector('#kwDay'); if (di) di.onchange = () => { st.day = di.value || null; st.shift = null; re(); };
      const ss = bar.querySelector('#kwShift'); if (ss) ss.onchange = () => { st.shift = ss.value; re(); };
      bar.querySelectorAll('[data-kvw]').forEach(b => b.onclick = () => { st.outView = b.dataset.kvw; re(); });
      const shName = (shifts.find(sh => sh.shiftCode === m.shiftCode) || {}).shiftName || m.shiftCode || '';
      const tbox = box.querySelector('#kwOutT');
      const tbl = view === 'item' ? drawOutItems(tbox, m, shName, re) : drawOutBatches(tbox, box, m, ks, shName, re);
      APP.khoTabCount('out', shifts.reduce((a, sh) => a + (sh.draftLineCount || 0), 0) + (m.listExtraRequest || []).length);
      return tbl;
    });
  }

  // XNK-1.2 (D-218 d, e, f): Xuất cho bếp theo tổng nguyên liệu cả ca – mỗi kho một khối (Ghi sổ theo kho), Còn thiếu + đang ở đâu, giảm suất Lấy số mới / Giữ số cũ.
  function drawOutItems(tbox, m, shName, re) {
    const items = m.listItem || [], stores = m.listStore || [], canScan = can('scm-issue', 'edit') && !!APP.issueScan;
    const parts = [];
    const dec = m.listDecrease || [];
    if (dec.length) {
      parts.push(`<div class="notice warn mb"><div><b>${esc(shName)} giảm ${U.num(m.decreasedPortions || 0)} suất sau chốt</b> – phiếu xuất Nháp đang nhiều hơn số bếp cần:`
        + `<div class="small">${dec.map(d => `${esc(d.ingredientName || '')}: bếp cần <b>${q3(d.needQuantity)}</b>, phiếu đang <b>${q3(d.onIssueQuantity)}</b> ${esc(d.unitName || '')}`).join(' · ')}</div>`
        + (m.canPost && m.productionPlanId ? `<div class="row-flex mt" style="gap:8px"><button type="button" class="btn sm primary" data-kdc="0">Lấy số mới</button><button type="button" class="btn sm" data-kdc="1">Giữ số cũ</button></div>` : '<div class="small muted">Nhân viên kho chọn Lấy số mới / Giữ số cũ</div>') + '</div></div>');
    }
    const auto = m.listAutoAdded || [];
    if (auto.length) parts.push(`<div class="notice info mb"><div><b>Phiếu tự thêm khi hàng vào kho</b><div class="small">${auto.slice(0, 6).map(a => esc(a.text || '')).join('<br>')}${auto.length > 6 ? `<br>… và ${U.num(auto.length - 6)} dòng khác` : ''}</div></div></div>`);
    if (!items.length) parts.push('<div class="muted">Ca này chưa có nguyên liệu cần xuất.</div>');
    const groups = [];
    items.forEach(it => { const key = it.warehouseId || ''; let g = groups.find(z => z.key === key); if (!g) groups.push(g = { key, name: it.warehouseName, rows: [] }); g.rows.push(it); });
    groups.sort((a, b) => (a.key ? 0 : 1) - (b.key ? 0 : 1));
    const unit = it => esc(it.unitName || '');
    const lotCell = it => {
      if (!it.draftQuantity && !it.issuedQuantity) return '<span class="muted">–</span>';
      const lot = it.lotNumber ? 'Lô ' + esc(it.lotNumber) + (it.lotConfirmed ? ' ✓' : '') : '<span class="small muted">Tự trừ lô cũ nhất</span>';
      const scan = canScan && it.draftQuantity > 0 ? (it.listDraftIssue || []).map(d => `<button type="button" class="btn xs ${it.lotConfirmed ? '' : 'orange'}" data-kq="${esc(d.id)}" title="${esc(d.issueNumber || '')}">Quét tem</button>`).join(' ') : '';
      return lot + (scan ? `<div class="mt">${scan}</div>` : '');
    };
    const shortCell = it => {
      if (it.shortQuantity > 0) return `<b class="bad">${q3(it.shortQuantity)} ${unit(it)}</b><div>${(it.listWhere || []).map(w => UI.tag(w.text || '', w.tone || 'gray')).join(' ')}</div>`;
      if (it.overQuantity > 0) return `<span class="small orange">Đã xuất dư ${q3(it.overQuantity)} ${unit(it)}, nhận lại qua Giao dư</span>`;
      return '<span class="good">Đủ</span>';
    };
    groups.forEach((g, gi) => {
      const sm = stores.find(s => s.warehouseId === g.key);
      const head = g.key
        ? `<div class="kw-gh"><h3 style="margin:0">${esc(g.name || 'Kho')}</h3>${sm ? `<span class="small muted">${U.num(sm.draftCount)} phiếu nháp · ${U.num(sm.draftLineCount)} dòng${sm.unconfirmedLineCount ? ` · <b class="orange">${U.num(sm.unconfirmedLineCount)} dòng chưa quét tem</b>` : ''}</span>` : '<span class="small muted">Không còn phiếu nháp</span>'}<span class="grow"></span>`
          + (sm && m.canPost ? `<button type="button" class="btn primary" data-kps="${gi}">Ghi sổ xuất ${U.num(sm.draftLineCount)} mặt hàng</button>` : sm ? '<span class="small muted">Nhân viên kho ghi sổ</span>' : '') + '</div>'
        : '<div class="kw-gh"><h3 style="margin:0">Chưa có hàng trong kho</h3><span class="small muted">Hệ thống tự thêm vào phiếu khi hàng nhập kho</span></div>';
      parts.push(`<div class="kw-sec">${head}<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Nguyên liệu</th><th class="num">Cần cả ca</th><th class="num">Đã xuất</th><th class="num">Xuất lần này</th><th>Lô</th><th>Còn thiếu</th></tr></thead><tbody>`
        + g.rows.map(it => `<tr><td><b>${esc(it.ingredientName || '')}</b></td>`
          + `<td class="num">${q3(it.needQuantity)} ${unit(it)}${it.suppliedQuantity ? `<div class="small muted">đã trừ kho bảo quản cấp ${q3(it.suppliedQuantity)}</div>` : ''}${it.unitMissing ? '<div class="small orange">Chưa quy được đơn vị – theo số trên phiếu</div>' : ''}</td>`
          + `<td class="num">${it.issuedQuantity ? q3(it.issuedQuantity) : '<span class="muted">0</span>'}</td>`
          + `<td class="num">${it.draftQuantity ? `<b>${q3(it.draftQuantity)}</b>` : '<span class="muted">0</span>'}${it.partText ? `<div class="small muted">${esc(it.partText)}</div>` : ''}</td>`
          + `<td>${lotCell(it)}</td><td>${shortCell(it)}</td></tr>`).join('') + '</tbody></table></div></div>');
    });
    tbox.innerHTML = parts.join('') + '<div class="small muted mt">Cần cả ca = công thức × số suất của ca, đã trừ phần kho bảo quản cấp. Hàng tươi / sơ chế quét tem trước khi ghi sổ; hàng khô tự trừ lô cũ nhất.</div>';
    tbox.querySelectorAll('[data-kq]').forEach(b => b.onclick = () => APP.issueScan(b.dataset.kq, re));
    tbox.querySelectorAll('[data-kdc]').forEach(b => b.onclick = () => {
      const keep = b.dataset.kdc === '1';
      Store.act('MaterialIssue/ResolveShiftDecrease', { form: { ProductionPlanId: m.productionPlanId, ShiftCode: m.shiftCode || '', Keep: keep }, tables: TABLES })
        .then(z => { if (!z.ok) return; UI.toast(esc((z.res && z.res.responseMessage) || (keep ? 'Đã giữ số cũ' : 'Đã lấy số mới')), 'ok'); re(); });
    });
    tbox.querySelectorAll('[data-kps]').forEach(b => b.onclick = () => {
      const g = groups[+b.dataset.kps], sm = stores.find(s => s.warehouseId === g.key); if (!sm) return;
      UI.confirm(`Ghi sổ <b>${U.num(sm.draftLineCount)}</b> mặt hàng xuất từ <b>${esc(sm.warehouseName || '')}</b> cho <b>${esc(shName)}</b>?${sm.unconfirmedLineCount ? `<div class="warn mt">Còn <b>${U.num(sm.unconfirmedLineCount)}</b> dòng chưa quét tem: hàng khô trừ tự động theo hạn dùng; hàng tươi / sơ chế chưa quét <b>không ghi sổ</b> – để lại phiếu Nháp chờ quét tem.</div>` : ''} Tồn kho bị trừ, giữ chỗ giảm theo số xuất; ghi sổ xong không hoàn tác được.`,
        () => Store.act('MaterialIssue/PostShiftByWarehouse', { form: { Tag: sm.tag, WarehouseId: sm.warehouseId }, tables: TABLES }).then(z => { if (!z.ok) return; const msg = (z.res && z.res.responseMessage) || 'Đã ghi sổ xuất kho'; UI.toast(esc(msg), /lỗi|chờ quét/i.test(msg) || (z.res && z.res.data === 0) ? 'warn' : 'ok'); re(); }),
        { title: 'Ghi sổ xuất kho theo kho', ok: 'Ghi sổ' });
    });
    return null;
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

  // XK-1 (D-195 c, e): Bếp xin xuất thêm (phiếu Nháp loại Bổ sung bếp lập) + Phiếu xuất bổ sung / khác hôm nay.
  function drawExtra(el, m, re) {
    const reqs = m.listExtraRequest || [], done = m.listExtraToday || [], canIss = can('scm-issue', 'edit') && !!APP.issueForm;
    const hmS = v => (v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '');
    const parts = [];
    if (reqs.length) parts.push(`<div class="kw-sec"><h3>Bếp xin xuất thêm <span class="badge orange">${U.num(reqs.length)}</span></h3><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Mẻ</th><th>Xin thêm</th><th>Lý do</th><th>Người xin</th><th></th></tr></thead><tbody>`
      + reqs.map((r, i) => `<tr><td><b>${esc(r.batchNumber || '')}</b><div class="small muted">${esc(r.dishName || '')}</div></td><td>${esc(r.items || '')}${r.isOverNorm ? ' <span class="badge red">Vượt định mức</span>' : ''}<div class="small muted">${esc(r.warehouseName || '')}</div></td><td>${esc(r.reason || '')}</td><td>${esc(r.requestedByName || '')}<div class="small muted">${hmS(r.requestedAt)}</div></td>`
        + `<td style="white-space:nowrap">${canIss ? `<button class="btn xs primary" data-xr="${i}">Lập phiếu xuất</button> <button class="btn xs" data-xn="${i}">Không xuất</button>` : '<span class="small muted">Nhân viên kho làm</span>'}</td></tr>`).join('') + '</tbody></table></div></div>');
    if (done.length) parts.push(`<div class="kw-sec"><h3>Phiếu xuất bổ sung / khác hôm nay</h3><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Số phiếu</th><th>Loại</th><th>Mẻ / lý do</th><th>Hàng xuất</th><th>Trạng thái</th></tr></thead><tbody>`
      + done.map(r => `<tr><td><a href="#/scm-issue?id=${esc(r.id)}">${esc(r.issueNumber || '')}</a><div class="small muted">${hmS(r.requestedAt)} · ${esc(r.requestedByName || '')}</div></td><td>${esc(r.kindName || '')}</td><td>${r.batchNumber ? '<b>' + esc(r.batchNumber) + '</b> ' + esc(r.dishName || '') : ''}<div class="small muted">${esc(r.reason || '')}${r.rejectReason ? ' · Không xuất: ' + esc(r.rejectReason) : ''}</div></td><td>${esc(r.items || '')}${r.isOverNorm ? ' <span class="badge red">Vượt định mức</span>' : ''}</td><td>${UI.tag(esc(r.statusName || ''), r.status === 'Issued' ? 'green' : r.status === 'Cancelled' ? 'gray' : 'orange')}</td></tr>`).join('') + '</tbody></table></div></div>');
    el.innerHTML = parts.join('');
    el.querySelectorAll('[data-xr]').forEach(b => b.onclick = () => APP.issueForm({ req: reqs[+b.dataset.xr], done: re }));
    el.querySelectorAll('[data-xn]').forEach(b => b.onclick = () => APP.issueReject(reqs[+b.dataset.xn], re));
    if (st.req) { const r = reqs.find(z => z.id === st.req); st.req = null; if (r && canIss) APP.issueForm({ req: r, done: re }); else if (!r) UI.toast('Yêu cầu xin xuất thêm đã được xử lý', 'info'); }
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
      const pre = `<span class="row-flex" style="gap:4px"><button type="button" class="btn sm" data-kd="-1" aria-label="Ngày trước">‹</button><input type="date" class="input" id="kwDay" value="${day}" style="width:150px" aria-label="Ngày"><button type="button" class="btn sm" data-kd="1" aria-label="Ngày sau">›</button></span>`;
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

/* KHO-4.6 (D-187, anh chốt 11/12/2026 – mockup docs/frontend-handoff/assets/ton-kho bản 9): màn Tồn kho (#/scm-inv-balance) viết lại theo khuôn danh sách mới.
 * - Một khung, tab trong khung: Theo mặt hàng (n) · Theo lô (n) · Đang nhập – sơ chế (n) · Sổ kho – mỗi tab thanh công cụ một hàng (UI.table list2), chân bảng D-177.
 * - Chỉ số cạnh tên màn: "n dưới ngưỡng an toàn" · "n lô quá / sắp hết hạn" – bấm là lọc. Nút đầu: Kiểm kê… · Xuất Excel (3 loại) · Tính lại tồn (quản trị).
 * - Theo mặt hàng: chọn → Kiểm kê n (phiếu Đột xuất mọi lô) · Yêu cầu mua n (NV kho) / Lập phiếu mua n (vai xem giá: tạo yêu cầu mua → mở Lập phiếu mua) · Xuất Excel n.
 * - Bấm dòng → trang chi tiết mặt hàng tồn #/scm-inv-detail?id=<kho>_<nguyên liệu> (‹ n / N ›): dải số + tab Lô (FEFO, chọn lô → thao tác D-185 b) ·
 *   Biến động · Đang về · Định mức (mức chung + "Đặt mức riêng cho kho này" – InventoryPolicy có sẵn). Thay hộp nổi lotsLive (scm.js) + tab "Định mức theo kho".
 * - Giá trị chỉ vai xem giá (máy chủ trả null cho vai khác – quyền Xem "Bảng giá nhà cung cấp").
 * API: InventoryBalance/GetSummary · GetByLot · GetItemOverview · ExportBelowMin · RebuildBalance (quản trị) · InventoryTransaction/GetLedger · PurchaseRequest/Create ·
 *      InventoryPolicy/Insert · Update. Không bảng / cột mới. Tải SAU kho.js, kho-docs.js (đăng ký cuối cùng thắng; dùng APP.khoLotSelect / APP.khoCountLots). */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc, D = APP.D360;
  const ID = 'scm-inv-balance', DET = 'scm-inv-detail';
  const KITCHEN = 'KITCHEN';
  const whKind = t => (String(t || '').toUpperCase() === KITCHEN ? 'Kho bảo quản' : 'Kho hàng hóa');
  const listOf = x => (x && x.list && x.list.length ? x.list : x && Array.isArray(x.data) ? x.data : (x && x.data && (x.data.listData || x.data.listItem)) || []);
  const q2 = v => U.num(v || 0, 2);
  const pad = n => String(n).padStart(2, '0');
  const today = () => { const d = new Date(); return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`; };
  const dm = v => { if (!v) return ''; const d = new Date(v); return isNaN(d) ? '' : `${pad(d.getDate())}/${pad(d.getMonth() + 1)}`; };
  const dhm = v => { if (!v) return ''; const d = new Date(v); return isNaN(d) ? '' : `${pad(d.getHours())}:${pad(d.getMinutes())} ${pad(d.getDate())}/${pad(d.getMonth() + 1)}`; };
  const can = (s, k) => Store.perm(s)[k || 'access'] === true;
  const isAdmin = () => !!(window.DC_HOST && window.DC_HOST.user && window.DC_HOST.user.isAdmin);
  // Hạn chỉ có ngày (00:00) = hết hạn cuối ngày đó; hạn có giờ (hàng sơ chế / đã nấu) tính theo giờ.
  const hrs = v => { if (!v) return null; const d = new Date(v); if (isNaN(d)) return null; if (!d.getHours() && !d.getMinutes()) d.setDate(d.getDate() + 1); return (d - Date.now()) / 3600e3; };
  const EXP = ['Quá hạn', '< 24 giờ', '< 48 giờ', '≤ 7 ngày'];
  const expOf = (v, expired) => { if (expired) return ['Quá hạn']; const h = hrs(v); if (h == null) return []; if (h < 0) return ['Quá hạn']; return h < 24 ? EXP.slice(1) : h < 48 ? EXP.slice(2) : h <= 168 ? EXP.slice(3) : []; };
  const expTag = (v, expired) => { const b = expOf(v, expired)[0]; return b ? ' ' + UI.tag(b, b === '≤ 7 ngày' ? 'gray' : b === '< 48 giờ' ? 'orange' : 'red') : ''; };
  const soon = (v, expired) => { const b = expOf(v, expired)[0]; return b === 'Quá hạn' || b === '< 24 giờ' || b === '< 48 giờ'; };
  const kindTag = s => (s === 'PREPPED' ? ' ' + UI.tag('Đã sơ chế', 'green') : s === 'COOKED' ? ' ' + UI.tag('Đã nấu', 'orange') : '');
  // KHO-5.4 (D-188 m): lọc Dạng hàng theo Ingredient.ProcessState (RAW / PREPPED / COOKED – máy chủ trả processState).
  const PS = { RAW: 'Thô', PREPPED: 'Đã sơ chế', COOKED: 'Đã nấu (thành phẩm)' };
  const psF = { k: 'ps', label: 'Dạng hàng', get: r => PS[r.processState || 'RAW'] || PS.RAW, order: Object.values(PS) };
  const LEVEL = { critical: ['Dưới ngưỡng an toàn', 'red'], reorder: ['Sắp chạm', 'orange'] };
  const ST = { low: 'Dưới ngưỡng an toàn', soon: 'Có lô quá / sắp hết hạn', block: 'Có hàng bị chặn', out: 'Hết hàng' };

  // ================= dữ liệu (đệm 30 giây – vẽ lại tab không gọi lại máy chủ) =================
  const st = { tab: 'ing', at: 0, data: null, sel: new Set(), lotSel: new Set() };
  const load = force => {
    if (!force && st.data && Date.now() - st.at < 30000) return st.data;
    st.at = Date.now();
    st.data = Promise.all([Store.query('InventoryBalance/GetSummary', {}), Store.query('InventoryBalance/GetByLot', { IncludeZero: false }), Store.query('InventoryBalance/GetSummary', { intake: true })]).then(([s, l, n]) => {
      if (!s.ok) throw s.message || 'Không tải được tồn kho';
      const lots = l.ok ? listOf(l).filter(r => r.onHandQuantity > 0).map(r => Object.assign({ Id: r.balanceId }, r)) : [];
      const usable = lots.filter(r => !r.isIntake), intake = lots.filter(r => r.isIntake);
      const byItem = {}; usable.forEach(r => { (byItem[r.warehouseId + '_' + r.ingredientId] = byItem[r.warehouseId + '_' + r.ingredientId] || []).push(r); });
      const items = listOf(s).map(r => {
        const Id = r.warehouseId + '_' + r.ingredientId, ls = byItem[Id] || [];
        const exp = ls.filter(x => x.expiryDate).map(x => x.expiryDate).sort()[0] || r.nearestExpiryDate || null;
        return Object.assign({ Id, lots: ls, exp, expExpired: ls.some(x => x.isExpired && x.expiryDate === exp), soonN: ls.filter(x => soon(x.expiryDate, x.isExpired)).length }, r);
      });
      // "Xuất trước" = lô còn hạn sớm nhất (PickRank 1) của mặt hàng × kho.
      return { items, lots: usable, intake, intakeN: n.ok ? listOf(n).length : intake.length, canValue: items.some(r => r.stockValue != null) };
    }).catch(e => { st.data = null; throw e; });
    return st.data;
  };
  APP.khoStockDirty = () => { st.at = 0; };

  // ================= màn Tồn kho =================
  APP.register(ID, (el, f, p) => {
    if (!Store.isLive) return;
    f = f || APP.FN[ID];
    if (p && p.dispose) return APP.go('scm-disposal');
    if (p && p.tab) st.tab = { ing: 'ing', lot: 'lot', intake: 'intake', txn: 'txn', policy: 'ing' }[p.tab] || st.tab;
    if (p && p.id && p.tab === 'lot') return APP.go('scm-lot-detail?id=' + p.id); // link cũ #/scm-lot?id=
    const canTxn = can('scm-inv-txn') || can(ID);
    const tabs = [['ing', 'Theo mặt hàng'], ['lot', 'Theo lô'], ['intake', 'Đang nhập – sơ chế'], ...(canTxn ? [['txn', 'Sổ kho']] : [])];
    if (!tabs.some(t => t[0] === st.tab)) st.tab = 'ing';
    const exp = Store.perm(ID).exp !== false;
    el.innerHTML = APP.header(f, `${APP.lotFind ? `<button class="btn" id="ksFind">${I('lot')} Quét tìm lô</button>` : ''}${APP.khoLotHead ? APP.khoLotHead() : ''}${exp ? `<button class="btn" id="ksX">${I('export')} Xuất Excel</button>` : ''}${isAdmin() ? `<button class="btn" id="ksRb">${I('calc')} Tính lại tồn</button>` : ''}`, { noNote: true, noSub: true })
      + '<div class="card panel dl-card dl-in ks-card"><div class="tabs dl-tabs" role="tablist" id="ksTabs"></div><div id="ksBody"><div class="muted small">Đang tải…</div></div><div class="ks-leg small muted" id="ksLeg"></div></div>';
    if (APP.khoLotHeadWire) APP.khoLotHeadWire(el);
    const kfd = el.querySelector('#ksFind'); if (kfd) kfd.onclick = () => APP.lotFind(); // KHO-FIX-2.7
    const h1 = el.querySelector('.page-heading h1'); if (h1) h1.insertAdjacentHTML('beforeend', '<span class="ks-chips" id="ksChips"></span>');
    const tabsEl = el.querySelector('#ksTabs'), body = el.querySelector('#ksBody'), leg = el.querySelector('#ksLeg');
    let tbl = null, D0 = null;
    const re = () => { st.at = 0; APP.SCREENS[ID](el, f, {}); };
    const paintTabs = () => {
      const n = D0 ? { ing: D0.items.length, lot: D0.lots.length, intake: D0.intakeN } : {};
      tabsEl.innerHTML = tabs.map(([k, l]) => `<button type="button" class="tab ${st.tab === k ? 'active' : ''}" data-ks="${k}">${esc(l)}${n[k] == null ? '' : `<span class="dl-c ${k === 'intake' && n[k] ? 'w' : ''}">${U.num(n[k])}</span>`}</button>`).join('');
      tabsEl.querySelectorAll('[data-ks]').forEach(b => b.onclick = () => { if (st.tab === b.dataset.ks) return; st.tab = b.dataset.ks; history.replaceState(null, '', APP.href(ID + '?tab=' + st.tab)); paint(); });
    };
    const paintChips = () => {
      const c = el.querySelector('#ksChips'); if (!c || !D0) return;
      const low = D0.items.filter(r => r.level === 'critical').length, sl = D0.lots.filter(r => soon(r.expiryDate, r.isExpired)).length;
      c.innerHTML = (low ? `<button type="button" class="ks-chip r" data-kq="low">${U.num(low)} dưới ngưỡng an toàn</button>` : '') + (sl ? `<button type="button" class="ks-chip o" data-kq="soon">${U.num(sl)} lô quá / sắp hết hạn</button>` : '');
      c.querySelectorAll('[data-kq]').forEach(b => b.onclick = () => {
        st.tab = b.dataset.kq === 'low' ? 'ing' : 'lot'; st.quick = b.dataset.kq; paint();
      });
    };
    const paint = () => {
      paintTabs(); body.innerHTML = '<div class="muted small">Đang tải…</div>'; leg.innerHTML = ''; const ksc = el.querySelector('#klScan'); if (ksc) ksc.remove(); // KHO-FIX-2.7: ô quét chỉ ở tab Theo lô
      const tab = st.tab;
      load().then(d => {
        if (!el.isConnected || st.tab !== tab) return;
        D0 = d; paintTabs(); paintChips();
        if (tab === 'ing') tbl = itemTab(body, leg, d, re);
        else if (tab === 'lot') tbl = lotTab(body, leg, d, re);
        else if (tab === 'intake') tbl = intakeTab(body, leg, d);
        else tbl = ledgerTab(body, leg);
        if (st.quick && tbl) { if (st.quick === 'low') tbl.setMulti('st', [ST.low]); else tbl.setMulti('hsd', ['Quá hạn', '< 48 giờ']); st.quick = null; }
      }, msg => { if (el.isConnected) body.innerHTML = `<div class="muted">${esc(msg || 'Không tải được tồn kho')}</div>`; });
    };
    paint();
    const xb = el.querySelector('#ksX'); if (xb) xb.onclick = () => exportDlg();
    const rb = el.querySelector('#ksRb');
    if (rb) rb.onclick = () => UI.confirm('Tính lại toàn bộ số tồn của <b>mọi kho</b> từ sổ cái giao dịch? Số tồn hiện tại sẽ được ghi đè theo sổ.', () => Store.act('InventoryBalance/RebuildBalance', { form: {}, tables: ['InventoryBalance'] }).then(r => {
      if (!r.ok) return; const x = r.data || {}; UI.toast(`Đã tính lại ${U.num(x.rows || 0)} dòng tồn, ${U.num(x.changed || 0)} dòng thay đổi`, 'ok'); re();
    }), { ok: 'Tính lại tồn' });
  });

  // ---------- tab Theo mặt hàng ----------
  function itemTab(box, leg, d, re) {
    const order = r => (r.level === 'critical' ? 0 : r.level === 'reorder' ? 1 : 2);
    // Xếp dưới ngưỡng an toàn lên đầu (D-187 c), rồi theo tên – thứ tự mặc định, bấm tiêu đề cột để xếp khác.
    const rows = d.items.slice().sort((a, b) => order(a) - order(b) || String(a.ingredientName || '').localeCompare(String(b.ingredientName || ''), 'vi')), val = d.canValue;
    const canIss = can('scm-issue', 'add') && !!APP.issueForm; // XK-1: chọn mặt hàng → Xuất kho n (phiếu Bổ sung / Khác)
    const canCount = can('scm-stockcount', 'add') && !!APP.khoCountLots, canBuy = can('scm-purchase', 'add'), canPr = canBuy || can('scm-stockcount', 'add'), buy = canBuy && val;
    const t = UI.table(box, {
      rows, navKey: ID,
      list2: { item: 'mặt hàng', unit: 'mặt hàng', placeholder: 'Tìm mặt hàng, mã…', searchText: r => [r.ingredientCode, r.categoryName].join(' '),
        filters: [{ k: 'kho', label: 'Kho', get: r => [whKind(r.warehouseType), r.warehouseName], order: ['Kho hàng hóa', 'Kho bảo quản'] },
          psF, { k: 'grp', label: 'Nhóm hàng', get: r => r.categoryName || null },
          { k: 'st', label: 'Tình trạng', order: Object.values(ST),
            get: r => [r.level === 'critical' ? ST.low : null, r.soonN ? ST.soon : null, r.blockedQuantity > 0 ? ST.block : null, r.usableQuantity <= 0 ? ST.out : null] }] },
      cols: [{ k: 'ingredientName', label: 'Mặt hàng', render: r => `<b>${esc(r.ingredientName || '')}</b>${kindTag(r.processState)}<div class="small muted">${esc([r.ingredientCode, r.categoryName].filter(Boolean).join(' · '))}</div>` },
        { k: 'warehouseName', label: 'Kho', render: r => esc(r.warehouseName || '') },
        { k: 'usableQuantity', label: 'Xuất được', num: true, render: r => `<b>${q2(r.usableQuantity)}</b> <span class="small muted">${esc(r.unitName || '')}</span>${r.blockedQuantity > 0 ? `<div class="small bad">bị chặn ${q2(r.blockedQuantity)}</div>` : ''}` },
        { k: 'reservedQuantity', label: 'Đã giữ', num: true, render: r => (r.reservedQuantity ? q2(r.reservedQuantity) : '<span class="muted">–</span>') },
        { k: 'onHandQuantity', label: 'Tồn thực', num: true, render: r => `<span class="muted">${q2(r.onHandQuantity)}</span>` },
        { k: 'minimumStock', label: 'Tối thiểu', num: true, sortv: r => r.minimumStock || 0, render: r => (r.minimumStock != null ? q2(r.minimumStock) + (LEVEL[r.level] ? `<div>${UI.tag(...LEVEL[r.level])}</div>` : '') : '<span class="muted">–</span>') },
        { k: 'exp', label: 'Hạn gần nhất', sortv: r => r.exp || '9999', text: r => dm(r.exp), render: r => (r.exp ? `<span class="nw">${dm(r.exp)}${expTag(r.exp, r.expExpired)}</span>` : '<span class="muted">–</span>') },
        ...(val ? [{ k: 'stockValue', label: 'Giá trị (đ)', num: true, render: r => U.num(Math.round(r.stockValue || 0)) }] : []),
        { k: 'go', label: '', nosort: true, text: () => '', render: () => '<span class="muted">›</span>' }],
      onRow: id => { D.rememberList(); location.hash = APP.href(DET + '?id=' + id); },
      select: canIss || canCount || canPr || Store.perm(ID).exp !== false ? { set: st.sel,
        bar: ids => { const n = U.num(ids.length);
          return (canIss ? `<button class="btn sm primary" data-ib="iss">Xuất kho ${n}</button>` : '') + (canCount ? `<button class="btn sm ${canIss ? '' : 'primary'}" data-ib="cnt">Kiểm kê ${n}</button>` : '') + (canPr ? `<button class="btn sm" data-ib="buy">${buy ? 'Lập phiếu mua' : 'Yêu cầu mua'} ${n}</button>` : '')
            + (Store.perm(ID).exp !== false ? `<button class="btn sm" data-ib="xls">Xuất Excel ${n}</button>` : ''); },
        wire: (bar, ids, clear) => bar.querySelectorAll('[data-ib]').forEach(b => b.onclick = () => {
          const s = rows.filter(r => ids.includes(String(r.Id)));
          if (b.dataset.ib === 'cnt') { const ls = s.flatMap(r => r.lots); if (!ls.length) return UI.toast('Các mặt hàng chọn không còn lô để kiểm kê', 'warn'); return APP.khoCountLots(ls, () => { clear(); re(); }); }
          if (b.dataset.ib === 'buy') return buyDlg(s, buy, () => { clear(); re(); });
          if (b.dataset.ib === 'iss') { if (new Set(s.map(r => r.warehouseId)).size > 1) return UI.toast('Chọn mặt hàng của cùng một kho để lập một phiếu xuất', 'warn'); return APP.issueForm({ warehouseId: s[0].warehouseId, lines: s.map(r => ({ ingredientId: r.ingredientId, qty: '', unitId: r.unitId, unitName: r.unitName })), done: () => { clear(); re(); } }); }
          csvItems(s, val); clear();
        }) } : null,
    });
    leg.innerHTML = '<span>Bấm dòng → trang chi tiết mặt hàng (lô FEFO, biến động, đang về, định mức)</span><span>Xếp: dưới ngưỡng an toàn lên đầu</span><span>Tồn tính từ sổ kho – không sửa trực tiếp</span>';
    return t;
  }
  function csvItems(rows, val) {
    U.csv(rows, [{ k: 'ingredientCode', label: 'Mã' }, { k: 'ingredientName', label: 'Mặt hàng' }, { k: 'categoryName', label: 'Nhóm hàng' }, { k: 'warehouseName', label: 'Kho' },
      { k: 'usableQuantity', label: 'Xuất được' }, { k: 'reservedQuantity', label: 'Đã giữ' }, { k: 'blockedQuantity', label: 'Bị chặn' }, { k: 'onHandQuantity', label: 'Tồn thực' },
      { k: 'unitName', label: 'Đơn vị' }, { k: 'minimumStock', label: 'Tối thiểu' }, { k: 'exp', label: 'Hạn gần nhất', text: r => dm(r.exp) }, ...(val ? [{ k: 'stockValue', label: 'Giá trị (đ)' }] : [])],
    `${U.fileName('Ton kho')}_${today()}.csv`);
    UI.toast('Đã xuất ' + U.num(rows.length) + ' mặt hàng', 'ok');
  }
  // Yêu cầu mua (NV kho) / Lập phiếu mua (vai xem giá): số gợi ý tới mức an toàn (không có → tối thiểu) − xuất được; gộp theo nguyên liệu.
  function buyDlg(s, buy, done) {
    // MH-1.8 (D-217 i, j): nhân viên kho → form Đề nghị mua hàng (số lượng không điền sẵn, ngày cần bắt buộc).
    if (!buy && APP.storeReq) { const seen = new Set(); return APP.storeReq.form({ ings: s.filter(r => !seen.has(r.ingredientId) && seen.add(r.ingredientId)).map(r => ({ ingredientId: r.ingredientId, name: r.ingredientName, unitId: r.unitId, unitName: r.unitName })), done }); }
    const by = {}; s.forEach(r => { const k = r.ingredientId, x = by[k] || (by[k] = { ingredientId: k, name: r.ingredientName, unitId: r.unitId, unit: r.unitName, use: 0, target: 0 }); x.use += r.usableQuantity || 0; x.target += r.safetyStock || r.minimumStock || 0; });
    const list = Object.values(by).map(x => Object.assign(x, { q: Math.max(0, Math.round((x.target - x.use) * 100) / 100) }));
    UI.modal({ title: buy ? 'Lập phiếu mua' : 'Yêu cầu mua', size: 'lg', sub: 'Số gợi ý = mức an toàn (không có thì tối thiểu) − xuất được · sửa nếu cần',
      body: `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Mặt hàng</th><th class="num">Xuất được</th><th class="num">Mức an toàn / tối thiểu</th><th class="num">Số cần mua</th></tr></thead><tbody>${list.map((x, i) => `<tr><td><b>${esc(x.name || '')}</b></td><td class="num">${q2(x.use)} ${esc(x.unit || '')}</td><td class="num">${x.target ? q2(x.target) : '<span class="muted">–</span>'}</td><td class="num"><input class="input" data-bq="${i}" inputmode="decimal" value="${x.q ? U.num(x.q, 2) : ''}" placeholder="Nhập số" style="width:110px;text-align:right"></td></tr>`).join('')}</tbody></table></div>`
        + `<div class="field mt" style="max-width:240px"><label>Ngày cần hàng <span class="req">*</span></label><input type="date" class="input" id="kbNeed" min="${Store.ctx.date || ''}"></div>`
        + `<div class="small muted mt">${buy ? 'Hệ thống tạo yêu cầu mua rồi mở trang Lập phiếu mua – các dòng này nằm trong phần còn thiếu để chọn nhà cung cấp.' : 'Yêu cầu mua hiện ở ô thiếu của Mua hàng › Kế hoạch mua tuần để Mua hàng đưa vào phiếu mua.'}</div>`,
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="kbGo">${buy ? 'Tạo và lập phiếu mua' : 'Tạo yêu cầu mua'}</button>`,
      onMount: (m, close) => m.querySelector('#kbGo').onclick = () => {
        const lines = []; for (let i = 0; i < list.length; i++) { const v = U.parseNum ? U.parseNum(m.querySelector(`[data-bq="${i}"]`).value) : Number(String(m.querySelector(`[data-bq="${i}"]`).value).replace(/\./g, '').replace(',', '.')); if (v > 0) lines.push({ ingredientId: list[i].ingredientId, quantity: v, unitId: list[i].unitId, note: `Tồn kho: xuất được ${q2(list[i].use)} / mức ${q2(list[i].target)}` }); }
        if (!lines.length) return UI.toast('Nhập số cần mua cho ít nhất một mặt hàng', 'warn');
        const need = m.querySelector('#kbNeed').value; if (!need) return UI.toast('Chọn ngày cần hàng', 'warn');
        Store.act('PurchaseRequest/Create', { json: { note: 'Từ Tồn kho', submit: false, requiredDate: need, listLine: lines }, tables: ['PurchaseRequest', 'PurchaseRequestLine'] }).then(r => {
          if (!r.ok) return; close();
          const no = r.data && r.data.purchaseRequest && (r.data.purchaseRequest.requestNumber || r.data.purchaseRequest.prNo);
          UI.toast(`Đã tạo yêu cầu mua${no ? ' ' + esc(no) : ''}${buy ? ' – mở Lập phiếu mua' : ' – Mua hàng đưa vào phiếu mua'}`, 'ok');
          done(); if (buy) APP.go('scm-purchase?view=new');
        });
      } });
  }

  // ---------- tab Theo lô ----------
  function lotTab(box, leg, d, re) {
    const rows = d.lots;
    const t = UI.table(box, {
      rows, sort: 'expiryDate', dir: 1,
      list2: { item: 'lô', unit: 'lô', placeholder: 'Tìm lô, mặt hàng, NCC…', searchText: r => [r.lotNumber, r.ingredientName, r.ingredientCode, r.supplierName].join(' '),
        filters: [{ k: 'kho', label: 'Kho', get: r => [whKind(r.warehouseType), r.warehouseName], order: ['Kho hàng hóa', 'Kho bảo quản'] },
          psF, { k: 'hsd', label: 'Hạn dùng', get: r => expOf(r.expiryDate, r.isExpired), order: EXP },
          { k: 'tem', label: 'Tem', get: r => (r.materialLotId ? (r.labelPending ? 'Chưa in' : 'Đã in') : null), order: ['Chưa in', 'Đã in'] }] },
      cols: lotCols(true),
      onRow: id => { const r = rows.find(z => String(z.Id) === String(id)); if (r && r.materialLotId) { D.rememberList(); APP.go('scm-lot-detail?id=' + r.materialLotId); } },
      select: APP.khoLotSelect ? APP.khoLotSelect(rows, re, st.lotSel) : null,
    });
    if (APP.khoLotScan) APP.khoLotScan(box, rows, re); // KHO-FIX-2.7: quét tem → chọn việc của lô
    leg.innerHTML = '<span>Xếp theo hạn dùng – “Xuất trước” = lô nên xuất đầu tiên (FEFO)</span><span>Chọn lô → Chuyển kho (2 bước) · Đề xuất hủy · Kiểm kê · Trả NCC · In tem</span><span>Bấm dòng → truy xuất lô</span>';
    return t;
  }
  const lotCols = withItem => [
    { k: 'lotNumber', label: 'Lô', render: r => `<b>${esc(r.lotNumber || 'Không lô')}</b>${r.pickRank === 1 ? ' ' + UI.tag('Xuất trước', 'green') : ''}${r.isBlocked && !r.isExpired ? `<div class="small bad">${esc(r.blockReason)}</div>` : ''}` },
    ...(withItem ? [{ k: 'ingredientName', label: 'Mặt hàng', render: r => esc(r.ingredientName || '') + kindTag(r.processState) }] : []),
    { k: 'warehouseName', label: 'Kho · vị trí', render: r => `${esc(r.warehouseName || '')}${r.storageLocationName ? `<div class="small muted">${esc(r.storageLocationName)}</div>` : ''}` },
    { k: 'onHandQuantity', label: 'Tồn', num: true, render: r => `<b>${q2(r.onHandQuantity)}</b> <span class="small muted">${esc(r.unitName || '')}</span>` },
    { k: 'reservedQuantity', label: 'Đã giữ', num: true, render: r => (r.reservedQuantity ? q2(r.reservedQuantity) : '<span class="muted">–</span>') },
    { k: 'expiryDate', label: 'Hạn dùng', sortv: r => r.expiryDate || '9999', text: r => dm(r.expiryDate), render: r => (r.expiryDate ? `<span class="nw">${esc(dhm(r.expiryDate).replace(/^00:00 /, ''))}${expTag(r.expiryDate, r.isExpired)}</span>` : '<span class="muted">–</span>') },
    { k: 'supplierName', label: 'Nhà cung cấp', render: r => esc(r.supplierName || '–') },
    { k: 'labelPending', label: 'Tem', text: r => (r.labelPending ? 'Chưa in' : 'Đã in'), render: r => (r.materialLotId ? (r.labelPending ? '<span class="small ks-warn nw">Chưa in</span>' : '<span class="small nw">Đã in</span>') : '<span class="muted">–</span>') },
  ];

  // ---------- tab Đang nhập – sơ chế (chỉ xem) ----------
  function intakeTab(box, leg, d) {
    const stage = r => (r.inPrepQuantity > 0 ? 'Đang sơ chế' : !r.qcStatus || /^(PENDING|CHO|WAIT)/i.test(r.qcStatus) ? 'Chờ QA' : 'Chờ nhập kho');
    const waitH = r => (r.receivedDate ? Math.max(0, (Date.now() - new Date(r.receivedDate)) / 3600e3) : null);
    const rows = d.intake;
    const t = UI.table(box, {
      rows, sort: 'receivedDate', dir: 1,
      list2: { item: 'lô', unit: 'lô', placeholder: 'Tìm mặt hàng, NCC, lô…', searchText: r => [r.lotNumber, r.ingredientName, r.supplierName].join(' '),
        filters: [{ k: 'at', label: 'Đang ở', get: stage, order: ['Chờ QA', 'Đang sơ chế', 'Chờ nhập kho'] }] },
      cols: [{ k: 'ingredientName', label: 'Mặt hàng', render: r => `<b>${esc(r.ingredientName || '')}</b>` },
        { k: 'lotNumber', label: 'Lô · NCC', render: r => `${esc(r.lotNumber || '')}<div class="small muted">${esc(r.supplierName || '')}</div>` },
        { k: 'intakeQuantity', label: 'Cân nhận', num: true, render: r => `${q2(r.intakeQuantity || r.onHandQuantity)} ${esc(r.unitName || '')}` },
        { k: 'qcStatus', label: 'Đang ở', text: stage, render: r => UI.tag(stage(r), stage(r) === 'Chờ nhập kho' ? 'orange' : 'blue') },
        { k: 'receivedDate', label: 'Nhận lúc', text: r => dhm(r.receivedDate), render: r => esc(dhm(r.receivedDate) || '–') },
        { k: 'wait', label: 'Đã chờ', num: true, sortv: r => waitH(r) || 0, render: r => { const h = waitH(r); return h == null ? '–' : `${U.num(h, 1)} giờ${h > 12 ? ' ' + UI.tag('Lâu', 'red') : ''}`; } },
        { k: 'go', label: '', nosort: true, text: () => '', render: () => `<a href="${APP.href('scm-today')}" class="small">Kho hôm nay ›</a>` }],
    });
    leg.innerHTML = '<span>Hàng đã nhận chưa nhập kho: chưa tính vào tồn, không xuất / chuyển / hủy được; làm tiếp ở Kho hôm nay</span>';
    return t;
  }

  // ---------- tab Sổ kho (chỉ xem) ----------
  const TX = { RECEIPT: 'Nhập', ISSUE: 'Xuất', ADJUSTMENT: 'Điều chỉnh', TRANSFER_IN: 'Chuyển đến', TRANSFER_OUT: 'Chuyển đi', WASTE: 'Hủy hàng', RETURN: 'Trả về kho' };
  const REF = { GoodsReceipt: 'Nhập mua', MaterialIssue: 'Xuất cho sản xuất', StockTransfer: 'Chuyển kho', StockCount: 'Chênh lệch kiểm kê', StockDisposal: 'Hủy hàng', LotExpiry: 'Hủy lô hết hạn',
    PrepOrder: 'Sơ chế', KitchenReturn: 'Bếp trả kho', KitchenSupply: 'Cấp cho bếp', KitchenLeftover: 'Bếp trả dư', ManualAdjustment: 'Điều chỉnh tồn', REVERSAL: 'Đảo bút toán', OpeningStock: 'Tồn đầu kỳ', SupplierReturn: 'Trả nhà cung cấp' };
  const txType = r => (r.referenceType === 'PrepOrder' ? (r.transactionType === 'RECEIPT' ? 'Nhập sau sơ chế' : 'Xuất đi sơ chế') : REF[r.referenceType] || TX[r.transactionType] || 'Khác');
  const DOC = { GoodsReceipt: 'scm-gr-detail?id=', StockTransfer: 'scm-transfer?id=', StockCount: 'scm-stockcount-detail?id=', PrepOrder: 'scm-prep?id=', StockDisposal: 'scm-disposal?id=' };
  const docLink = r => { const no = r.referenceName || r.transactionNumber || ''; const to = DOC[r.referenceType]; return to && r.referenceId ? `<a href="${APP.href(to + r.referenceId)}" class="ks-doc">${esc(no)}</a>` : esc(no || '–'); };
  const ledgerCols = withItem => [
    { k: 'transactionDate', label: 'Lúc', sortv: r => r.transactionDate || '', text: r => dhm(r.transactionDate), render: r => `<span class="nw">${esc(dhm(r.transactionDate))}</span>` },
    { k: 'referenceName', label: 'Chứng từ', text: r => r.referenceName || r.transactionNumber || '', render: docLink },
    { k: 'transactionType', label: 'Loại', text: txType, render: r => esc(txType(r)) },
    ...(withItem ? [{ k: 'ingredientName', label: 'Mặt hàng', render: r => esc(r.ingredientName || '') }] : []),
    { k: 'materialLotName', label: 'Lô', render: r => `<span class="small">${esc(r.materialLotName || '–')}</span>` },
    { k: 'quantityIn', label: 'Nhập', num: true, render: r => (r.quantityIn > 0 ? `<b class="ks-in">+${q2(r.quantityIn)}</b>` : '<span class="muted">–</span>') },
    { k: 'quantityOut', label: 'Xuất', num: true, render: r => (r.quantityOut > 0 ? `<b class="ks-out">−${q2(r.quantityOut)}</b>` : '<span class="muted">–</span>') },
    { k: 'createdByName', label: 'Người', render: r => `<span class="small">${esc(r.createdByName || '–')}</span>` },
  ];
  const DAY_B = ['Hôm nay', '7 ngày', 'Tháng này', 'Cũ hơn'];
  const dayOf = v => { const d = String(v || '').slice(0, 10), t = today(), out = []; if (!d) return ['Cũ hơn']; if (d === t) out.push('Hôm nay'); if (d >= U.addDays(t, -6)) out.push('7 ngày'); if (d.slice(0, 7) === t.slice(0, 7)) out.push('Tháng này'); return out.length ? out : ['Cũ hơn']; };
  function ledgerTab(box, leg) {
    box.innerHTML = '<div class="muted small">Đang tải…</div>';
    let tbl = null;
    const from = U.addDays(today(), -89);
    const ready = Store.query('InventoryTransaction/GetLedger', { FromDate: from, Page: 1, PageSize: 3000, SortField: 'transactionDate', SortOrder: 'descend' }).then(x => {
      if (!box.isConnected) return null;
      if (!x.ok) { box.innerHTML = `<div class="muted">${esc(x.message || 'Không tải được sổ kho')}</div>`; return null; }
      const rows = listOf(x).map(r => Object.assign({}, r, { Id: r.id, whType: (Store.get('Warehouse', r.warehouseId) || {}).WarehouseType }));
      tbl = UI.table(box, { rows, sort: 'transactionDate', dir: -1,
        list2: { item: 'dòng', unit: 'dòng', placeholder: 'Tìm chứng từ, mặt hàng, lô…', searchText: r => [r.transactionNumber, r.referenceName, r.ingredientName, r.materialLotName].join(' '),
          filters: [{ k: 'kho', label: 'Kho', get: r => [whKind(r.whType), r.warehouseName], order: ['Kho hàng hóa', 'Kho bảo quản'] },
            { k: 'type', label: 'Loại giao dịch', get: txType },
            { k: 'day', label: 'Ngày', get: r => dayOf(r.transactionDate), order: DAY_B }] },
        cols: ledgerCols(true) });
      tbl.setMulti('day', ['7 ngày']);
      return tbl;
    });
    leg.innerHTML = '<span>Sổ kho 90 ngày gần nhất – chỉ ghi thêm, sửa bằng bút toán đảo</span><span>Bấm số chứng từ → chi tiết ở Chứng từ kho</span>';
    // trả đối tượng có setMulti (chip đầu trang không dùng tab này)
    return { setMulti: (k, v) => ready.then(t => t && t.setMulti(k, v)) };
  }

  // ---------- Xuất Excel (3 loại) ----------
  function exportDlg() {
    UI.modal({ title: 'Xuất Excel', size: 'sm',
      body: '<div class="ks-xl"><button class="btn" data-xk="view">Tồn kho đang xem</button><button class="btn" data-xk="low">Dưới ngưỡng an toàn – gợi ý mua</button><button class="btn" data-xk="lot">Lô &amp; hạn dùng</button></div>',
      foot: '<button class="btn" data-close>Đóng</button>',
      onMount: (m, close) => m.querySelectorAll('[data-xk]').forEach(b => b.onclick = () => {
        close();
        if (b.dataset.xk === 'low') return Store.download('InventoryBalance/ExportBelowMin', {}).then(x => { if (x.ok) UI.toast('Đã tải file Excel dưới ngưỡng an toàn', 'ok'); });
        load().then(d => {
          if (b.dataset.xk === 'view') { const ids = new Set((UI._nav && UI._nav[ID]) || []); return csvItems(ids.size ? d.items.filter(r => ids.has(r.Id)) : d.items, d.canValue); }
          U.csv(d.lots, [{ k: 'lotNumber', label: 'Lô' }, { k: 'ingredientCode', label: 'Mã' }, { k: 'ingredientName', label: 'Mặt hàng' }, { k: 'warehouseName', label: 'Kho' }, { k: 'storageLocationName', label: 'Vị trí' },
            { k: 'onHandQuantity', label: 'Tồn' }, { k: 'reservedQuantity', label: 'Đã giữ' }, { k: 'unitName', label: 'Đơn vị' }, { k: 'expiryDate', label: 'Hạn dùng', text: r => dhm(r.expiryDate) },
            { k: 'supplierName', label: 'Nhà cung cấp' }, { k: 'labelPending', label: 'Tem', text: r => (r.labelPending ? 'Chưa in' : 'Đã in') }], `${U.fileName('Lo va han dung')}_${today()}.csv`);
          UI.toast('Đã xuất ' + U.num(d.lots.length) + ' lô', 'ok');
        }, msg => UI.toast(esc(msg), 'err'));
      }) });
  }

  // ================= Trang chi tiết mặt hàng tồn =================
  if (D && D.page) D.page({
    id: DET, screen: ID, table: null, kind: 'profile', api: 'InventoryBalance/GetItemOverview', nav: true, approval: false, related: false, docs: false, noOverview: true,
    head: o => {
      const r = o.item || {}, canBuy = can('scm-purchase', 'add'), canPr = canBuy || can('scm-stockcount', 'add');
      return { title: r.ingredientName || '', avatar: 'TK', avatarCls: 'biz', no: r.ingredientName,
        tags: [kindTag(r.processState), LEVEL[r.level] ? UI.tag(...LEVEL[r.level]) : ''],
        meta: [esc(r.ingredientCode || ''), esc(r.warehouseName || '')],
        buttons: [{ act: 'count', icon: 'check', label: 'Kiểm kê', ok: can('scm-stockcount', 'add') && !!APP.khoCountLots && (o.listLot || []).some(l => !l.isIntake), primary: true },
          { act: 'buy', icon: 'plus', label: canBuy && o.canSeeValue ? 'Lập phiếu mua' : 'Yêu cầu mua', ok: canPr }] };
    },
    kpis: o => {
      const r = o.item || {}, u = esc(r.unitName || ''), inc = (o.listIncoming || []).reduce((a, x) => a + (x.remaining || 0), 0);
      return UI.kpi('Xuất được', q2(r.usableQuantity), u, 'package', 'green') + UI.kpi('Đã giữ cho mẻ', q2(r.reservedQuantity), u, 'lock', 'blue')
        + UI.kpi('Bị chặn (quá hạn)', q2(r.blockedQuantity), u, 'alert', r.blockedQuantity > 0 ? 'red' : 'gray') + UI.kpi('Tồn thực', q2(r.onHandQuantity), u, 'database', 'blue')
        + UI.kpi('Tối thiểu', r.minimumStock != null ? q2(r.minimumStock) : '–', r.minimumIsGeneral ? 'mức chung' : r.minimumStock != null ? 'mức riêng kho' : '', 'down', r.level === 'critical' ? 'red' : 'gray')
        + UI.kpi('Đang về', inc ? q2(inc) : '–', inc ? u : '', 'truck', 'blue') + (o.canSeeValue ? UI.kpi('Giá trị', U.num(Math.round(r.stockValue || 0)) + ' đ', '', 'calc', 'green') : '');
    },
    tabs: [
      { label: 'Lô (FEFO)', render: (box, o, id) => {
        const rows = (o.listLot || []).filter(l => !l.isIntake && l.onHandQuantity > 0).map(l => Object.assign({ Id: l.balanceId }, l));
        if (!rows.length) { box.innerHTML = '<div class="muted small">Không còn lô tồn ở kho này.</div>'; return; }
        const host = document.createElement('div'); box.innerHTML = ''; box.appendChild(host);
        UI.table(host, { rows, sort: 'expiryDate', dir: 1, list2: { item: 'lô', unit: 'lô', placeholder: 'Tìm lô, NCC…', searchText: r => [r.lotNumber, r.supplierName].join(' ') },
          cols: lotCols(false), onRow: lid => { const r = rows.find(z => String(z.Id) === String(lid)); if (r && r.materialLotId) APP.go('scm-lot-detail?id=' + r.materialLotId); },
          select: APP.khoLotSelect ? APP.khoLotSelect(rows, () => { st.at = 0; APP.refresh(); }) : null });
        box.insertAdjacentHTML('beforeend', '<div class="small muted mt">Xếp theo hạn dùng – xuất lô “Xuất trước” trước. Chọn lô → Chuyển kho · Đề xuất hủy · Kiểm kê · Trả NCC · In tem.</div>');
        void id;
      } },
      { label: 'Biến động', render: (box, o) => {
        const r = o.item || {};
        box.innerHTML = '<div class="muted small">Đang tải…</div>';
        Store.query('InventoryTransaction/GetLedger', { WarehouseId: r.warehouseId, IngredientId: r.ingredientId, Page: 1, PageSize: 500, SortField: 'transactionDate', SortOrder: 'descend' }).then(x => {
          if (!box.isConnected) return;
          if (!x.ok) { box.innerHTML = `<div class="muted small">${esc(x.message || 'Không tải được sổ kho')}</div>`; return; }
          const rows = listOf(x).map(t => Object.assign({}, t, { Id: t.id }));
          if (!rows.length) { box.innerHTML = '<div class="muted small">Chưa có biến động.</div>'; return; }
          const host = document.createElement('div'); box.innerHTML = ''; box.appendChild(host);
          UI.table(host, { rows, sort: 'transactionDate', dir: -1, list2: { item: 'dòng', unit: 'dòng', placeholder: 'Tìm chứng từ, lô…', filters: [{ k: 'type', label: 'Loại giao dịch', get: txType }] }, cols: ledgerCols(false) });
        });
      } },
      { label: 'Đang về', render: (box, o) => {
        const r = o.item || {}, list = o.listIncoming || [];
        box.innerHTML = list.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Đơn mua</th><th>Nhà cung cấp</th><th>Giao dự kiến</th><th class="num">Đặt</th><th class="num">Còn chờ nhận</th></tr></thead><tbody>${list.map(x => `<tr><td><b><a href="${APP.href('scm-po-detail?id=' + x.purchaseOrderId)}">${esc(x.purchaseOrderNumber || '')}</a></b></td><td>${esc(x.supplierName || '')}</td><td>${esc(dm(x.expectedDate) || '–')}${x.expectedDate && String(x.expectedDate).slice(0, 10) < today() ? ' ' + UI.tag('trễ', 'red') : ''}</td><td class="num">${q2(x.ordered)}</td><td class="num"><b>${q2(x.remaining)}</b> ${esc(r.unitName || '')}</td></tr>`).join('')}</tbody></table></div>`
          + '<div class="small muted mt">Đơn mua đang mở có mặt hàng này (mọi kho) – cùng nguồn với Nguyên liệu › Đơn mua &amp; nhận hàng.</div>'
          : '<div class="muted small">Không có đơn mua đang mở có mặt hàng này.</div>';
      } },
      { label: 'Định mức', render: (box, o) => {
        const r = o.item || {}, u = esc(r.unitName || ''), canEdit = can(ID, 'edit') || can('scm-inv-policy', 'edit') || can('scm-inv-policy', 'add');
        const v = x => (x != null ? `${q2(x)} ${u}` : '<span class="muted">–</span>');
        box.innerHTML = D.kv([['Tối thiểu (mức chung)', v(o.generalMinimumStock)], ['An toàn (mức chung)', v(o.generalSafetyStock)],
          ['Riêng ' + esc(r.warehouseName || 'kho này'), o.policyId ? `tối thiểu ${v(o.policyMinimumStock)} · an toàn ${v(o.policySafetyStock)} · đặt hàng ${v(o.policyReorderPoint)} · tối đa ${v(o.policyMaximumStock)}` : '<span class="muted">Dùng mức chung</span>']])
          + (canEdit ? `<div class="mt"><button class="btn sm" data-pol>${o.policyId ? 'Sửa mức riêng cho kho này' : 'Đặt mức riêng cho kho này'}</button></div>` : '')
          + '<div class="small muted mt">Mức chung đặt ở Nguyên liệu. Mức riêng chỉ cần khi kho này cần mức khác mức chung (thay tab “Định mức theo kho” cũ).</div>';
        const b = box.querySelector('[data-pol]'); if (b) b.onclick = () => policyDlg(o);
      } },
    ],
    onAct: (act, o, id, reload) => {
      const r = o.item || {};
      if (act === 'count') return APP.khoCountLots((o.listLot || []).filter(l => !l.isIntake && l.onHandQuantity > 0), () => { st.at = 0; reload(); });
      if (act === 'buy') return buyDlg([r], can('scm-purchase', 'add') && o.canSeeValue, () => { st.at = 0; reload(); });
      void id;
    },
  });
  function policyDlg(o) {
    const r = o.item || {}, f = (k, l, v) => `<div class="field"><label>${l}</label><input class="input" data-pf="${k}" inputmode="decimal" value="${v != null ? +(+v).toFixed(3) : ''}"></div>`;
    UI.modal({ title: 'Mức tồn riêng – ' + esc(r.warehouseName || ''), size: 'sm', sub: esc(r.ingredientName || '') + ' · để trống = không đặt',
      body: `<div class="form-grid">${f('MinimumStock', 'Tối thiểu', o.policyMinimumStock)}${f('SafetyStock', 'An toàn', o.policySafetyStock)}${f('ReorderPoint', 'Điểm đặt hàng', o.policyReorderPoint)}${f('MaximumStock', 'Tối đa', o.policyMaximumStock)}</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="kpGo">Lưu</button>',
      onMount: (m, close) => m.querySelector('#kpGo').onclick = () => {
        const form = { IngredientId: r.ingredientId, WarehouseId: r.warehouseId, UseFefo: r.useFefo !== false, Status: 'Active' };
        m.querySelectorAll('[data-pf]').forEach(i => { const t = i.value.trim(); if (t) form[i.dataset.pf] = Number(t.replace(',', '.')); });
        if (o.policyId) form.Id = o.policyId;
        Store.act(o.policyId ? 'InventoryPolicy/Update' : 'InventoryPolicy/Insert', { form, method: o.policyId ? 'PUT' : 'POST', tables: ['InventoryPolicie'] }).then(x => {
          if (!x.ok) return; close(); st.at = 0; UI.toast('Đã lưu mức tồn riêng của kho', 'ok'); APP.refresh();
        });
      } });
  }
})();

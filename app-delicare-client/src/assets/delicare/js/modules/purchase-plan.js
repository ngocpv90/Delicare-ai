/* KHM-1.2 (D-166): màn "Kế hoạch mua" sắp xếp theo NHÀ CUNG CẤP – route / quyền scm-requirement giữ; mockup docs/frontend-handoff/assets/ke-hoach-mua-ncc/.
 * Đầu màn: tiêu đề nói việc ("Còn N NCC cần gửi · M báo giảm") · 1 dòng mốc giờ (14:00 · 15:00 nhắc gửi · 19:30 tính lần cuối · 20:00 NCC chốt – nhật ký job)
 *   · 3 số dẫn tới việc, bấm để lọc (Cần gửi NCC · Chờ duyệt · NCC chưa xác nhận) · ? Cách tính · ⋯ (Tính lại ngay, Lập đơn phần hôm nay, Đề nghị mua, Đơn mua hàng).
 * Tab "Gửi theo nhà cung cấp" (mặc định, cả điện thoại): mỗi khối = một NCC × một ngày giao – trạng thái 5 bước, tổng tiền, một nút chính
 *   (Xem tin & gửi NCC = sao chép KD-1.6 · NCC đã xác nhận · Báo NCC giảm KD-1.7 · Lập đơn ngay), dòng nguyên liệu hiện sẵn; ⋯ trên dòng → ngăn phải Chuyển NCC / Chia nhiều NCC
 *   (OverrideSplit, lý do, Chỉ lần này / Từ nay về sau); Cách tính = ngăn phải chỉ đọc. Deep link #/scm-requirement?sup=<id>&day=<yyyy-MM-dd> mở đúng khối (D-166 h).
 * Tab "Đơn tuần" (SCB-3.2, D-161 f – modules/purchase-weekly.js) chỉ hiện khi bật đặt hàng theo tuần.
 * Tab "Toàn cảnh 7 ngày" giữ (D-149 e): ma trận nguyên liệu × ngày cần, bấm tiêu đề ngày → khung ngày sản xuất.
 * API: PurchasePlan/GetBoard (listSupplierBlock, head), GetCell, Run, OrderToday, OverrideSplit; PurchaseOrder/GetSendText + MarkSent (APP.poCopySend), MarkSupplierConfirmed, DecreaseLine;
 *   MaterialRequirement/GetByDate, ExportPreProduction, CalculateTopUp. Lõi tính + job giữ nguyên. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const SCREEN = 'scm-requirement', PRICE = 'scm-supplier-material';
  const PUR_TABLES = ['PurchaseRequest', 'PurchaseRequestLine', 'PurchaseOrder', 'PurchaseOrderLine'];
  const st = { data: null, busy: false, host: null, f: null, tab: 'sup', filter: 'all', menu: false, deep: null, focus: null, open: new Set(), idx: new Map() };
  // 6 trạng thái ô (ma trận) → 4 nhóm màu của tab Toàn cảnh (D-149 c giữ cho ma trận).
  const GROUP = { LATE: 'todo', DUE_TODAY: 'todo', PENDING: 'doing', APPROVED: 'doing', DRAFT: 'doing', NEED_PICK: 'doing', ORDERED: 'done', PLANNED: 'plan', ENOUGH: 'enough' };
  const GN = { todo: 'Cần làm', doing: 'Đang xử lý', done: 'Đã đặt', plan: 'Chưa tới hạn', enough: 'Đủ hàng' };
  const SRC = { CONFIRMED_ORDER: '● đơn chốt', ACCEPTED_ORDER: '◐ đơn xác nhận', DRAFT_ORDER: '◔ đơn chờ khách', FORECAST: '○ dự báo' };
  const SRC_LONG = { CONFIRMED_ORDER: 'Số suất từ đơn khách đã chốt.', ACCEPTED_ORDER: 'Số suất từ đơn / đăng ký khách đã xác nhận – có thể đổi tới 20:00 hôm trước ngày giao.', DRAFT_ORDER: 'Số suất từ đơn đã gửi khách / khách sửa số, chưa xác nhận – im lặng thì hệ thống tự xác nhận lúc chốt tuần.', FORECAST: 'Số suất gợi ý (tuần gần nhất) – sẽ chính xác hơn khi khách xác nhận.' };
  // Trạng thái khối NCC (máy chủ) → màu nhãn.
  const BS = { PLANNED: 'n', PENDING: 'o', TO_SEND: 'r', SENT: 'b', CONFIRMED: 'g' };
  const FLT = { send: 'Cần gửi NCC', wait: 'Chờ duyệt', sent: 'NCC chưa xác nhận' };
  const WD = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
  const COL = ['var(--net-fill,#4F6B1F)', '#2B6CB0', '#D08A3A', '#8A63C9'];
  const ymd = v => String(v || '').slice(0, 10);
  const dd = v => U.date(ymd(v)).slice(0, 5);
  const wd = v => WD[new Date(ymd(v) + 'T00:00').getDay()];
  const num = (v, d = 2) => U.num(Math.round((v || 0) * 100) / 100, d);
  const money = v => U.num(Math.round(v || 0));
  const tr = v => (v >= 1e6 ? U.num(Math.round(v / 1e5) / 10, 1) + ' tr' : money(v) + ' đ');
  const perm = () => Store.perm(SCREEN) || {};
  const isPhone = () => window.matchMedia('(max-width: 640px)').matches || document.documentElement.clientWidth < 640;
  const grp = c => GROUP[c && c.status] || 'none';
  const sn = v => { const full = String(v || '').trim(); const t = full.replace(/^(công ty|cty)\s+(tnhh|cổ phần|cp)?\s*(một thành viên|mtv)?\s*/i, '').replace(/^((đầu tư|thương mại|dịch vụ|sản xuất|phát triển|xuất nhập khẩu|chế biến)\s+)+/i, '').trim(); return t || full; };
  const board = () => (st.data && st.data.ok && st.data.data) || {};
  const blocks = () => board().listSupplierBlock || [];
  const hasDec = b => (b.listDecrease || []).length > 0;

  function style() {
    if (document.getElementById('pp3Style')) return;
    const s = document.createElement('style'); s.id = 'pp3Style';
    s.textContent = `
.g-todo{--c:#C8372A;--bg:#FDECEA;--tx:var(--net-red-t,#A12B1F)}.g-doing{--c:#D69A12;--bg:#FFF4DA;--tx:#8A5A00}.g-done{--c:var(--net-fill,#3F8A1C);--bg:#E9F3DF;--tx:var(--net-green-t,#2E6B12)}.g-plan{--c:#B9C0B0;--bg:#F4F5F1;--tx:#5E6853}.g-enough{--c:#E4E9DC;--bg:#fff;--tx:#9AA391}.g-sub{--c:var(--net-fill,#4F6B1F);--bg:#EEF4E4;--tx:var(--net-green-t,#3A5115)}
.pp2-box{padding:0;overflow:hidden}
.pp2-tabs{display:flex;gap:4px;border-bottom:1px solid #E4E9DC;padding:0 12px;overflow-x:auto}.pp2-tabs button{padding:12px 14px;min-height:44px;border:0;background:none;font:inherit;font-size:14px;color:#5E6853;border-bottom:2px solid transparent;cursor:pointer;white-space:nowrap}
.pp2-tabs button.on{color:var(--net-green-t,#3A5115);font-weight:600;border-bottom-color:var(--net-fill,#4F6B1F)}
.pp2-tbl{width:100%;border-collapse:collapse}.pp2-tbl th,.pp2-tbl td{padding:9px 12px;border-bottom:1px solid #F0F3EB;text-align:left;vertical-align:middle}.pp2-tbl th{font-size:12px;color:#5E6853;font-weight:600;background:#FAFBF7;white-space:nowrap}
.pp2-tbl th:first-child,.pp2-tbl td:first-child{padding-left:16px}.pp2-tbl th:last-child,.pp2-tbl td:last-child{padding-right:16px}
.pp2-grid th:first-child,.pp2-grid td:first-child{position:sticky;left:0;z-index:1;background:#fff;box-shadow:1px 0 0 #F0F3EB}.pp2-grid thead th:first-child{background:#FAFBF7;z-index:2}.pp2-grid tr.grp td:first-child{background:#F7FAF1}
.pp2-tbl td.num,.pp2-tbl th.num{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}.pp2-tbl tr.grp td{background:#F7FAF1;font-weight:600;color:var(--net-green-t,#3A5115);font-size:13px}
.pp2-dot{width:10px;height:10px;border-radius:50%;background:var(--c);display:inline-block;flex:none;margin-right:8px;vertical-align:-1px}
.pp2-tag{font-size:11px;font-weight:600;border-radius:999px;padding:2px 8px;white-space:nowrap;background:var(--bg);color:var(--tx);display:inline-block}
.pp2-cell{width:100%;min-width:104px;min-height:48px;border:1px solid transparent;border-radius:10px;background:var(--bg);color:var(--tx);display:flex;flex-direction:column;align-items:flex-start;gap:1px;padding:5px 8px;text-align:left;font:inherit;cursor:pointer}
.pp2-cell b{font-size:14px;color:var(--net-ink-strong,#1C2414)}.pp2-cell span{font-size:11px;line-height:1.3}.pp2-cell:hover,.pp2-cell:focus-visible{border-color:var(--c);outline:none}.pp2-cell.dim{opacity:.3}
.pp2-thd{border:0;background:none;padding:0;text-align:left;font:inherit;color:inherit;cursor:pointer}.pp2-thd:hover b{text-decoration:underline}.pp2-thd small{display:block;font-weight:400;font-size:11px}
.pp2-src{font-size:11px;color:#5E6853}
.pp2-legend{display:flex;gap:10px;flex-wrap:wrap;align-items:center;padding:12px 16px;font-size:12px}.pp2-legend button{display:inline-flex;gap:6px;align-items:center;border:1px solid #E4E9DC;background:#fff;border-radius:999px;padding:4px 10px;font:inherit;cursor:pointer}
.pp2-legend button.on{border-color:var(--c)}.pp2-legend .pp2-dot{margin-right:0}
.pp2-act{position:relative;display:inline-flex}.pp2-menu{position:absolute;right:0;top:44px;z-index:30;width:260px;background:#fff;border:1px solid #DCE2D3;border-radius:12px;box-shadow:0 8px 24px rgba(28,36,20,.12);overflow:hidden}
.pp2-menu button{display:block;width:100%;text-align:left;padding:10px 14px;min-height:44px;border:0;background:none;font:inherit;color:inherit;cursor:pointer}.pp2-menu button:hover{background:#F4F8EC}.pp2-menu button:disabled{color:var(--net-muted,#9AA391);cursor:default}
.pp3-ms{display:flex;gap:6px;flex-wrap:wrap;align-items:center;margin:0 0 14px;font-size:13px}
.pp3-ms span{display:inline-flex;align-items:center;gap:6px;border:1px solid #E4E9DC;background:#fff;border-radius:20px;padding:4px 12px;white-space:nowrap}
.pp3-ms .done{color:var(--net-green-t,#3F8A1C)}.pp3-ms .next{border-color:#F07825;color:#B8560F;font-weight:600}.pp3-ms .error{border-color:#E7B2AB;color:var(--net-red-t,#A12B1F)}.pp3-ms .wait,.pp3-ms .off{color:var(--net-muted,#7C8673)}
.kpis [data-k]{cursor:pointer}.kpis [data-k].on{box-shadow:0 0 0 2px #91AF42 inset}
.pp3-sup{border:1px solid #E4E9DC;border-radius:14px;margin:12px;overflow:hidden;background:#fff}.pp3-sup.focus{box-shadow:0 0 0 3px rgba(145,175,66,.45)}
.pp3-sh{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:12px;align-items:center;padding:12px 16px;cursor:pointer}
.pp3-sh h3{margin:0;font-size:16px;line-height:1.3}.pp3-sh .meta{font-size:13px;color:#5E6853;margin-top:2px}
.pp3-sh .r{display:flex;gap:8px;align-items:center;flex-wrap:wrap;justify-content:flex-end}.pp3-sh .amt{font-weight:700;font-size:15px;white-space:nowrap;font-variant-numeric:tabular-nums}
.pp3-pill{display:inline-block;border-radius:20px;padding:2px 10px;font-size:12px;font-weight:600;white-space:nowrap}
.pp3-pill.g{background:#EEF6E7;color:var(--net-green-t,#4F7A22)}.pp3-pill.b{background:#EDF4FA;color:#3B6E9E}.pp3-pill.r{background:#FDECEA;color:var(--net-red-t,#A12B1F)}.pp3-pill.o{background:#FFF3E8;color:var(--net-orange-t,#B8560F)}.pp3-pill.n{background:#F1F3EF;color:#5E6853}
.pp3-tag{display:inline-block;border-radius:6px;padding:1px 7px;font-size:11.5px;font-weight:600;white-space:nowrap;background:#FFF3E8;color:var(--net-orange-t,#B8560F);margin-left:6px;vertical-align:2px}
.pp3-sb{border-top:1px solid #F1F3EE;padding:4px 16px 12px}.pp3-sup.done .pp3-sh{opacity:.75}
.pp3-lt{width:100%;border-collapse:collapse;font-size:14px}.pp3-lt th{font-size:12px;color:#5E6853;font-weight:600;text-align:left;padding:8px 6px;border-bottom:1px solid #E4E9DC}
.pp3-lt td{padding:8px 6px;border-bottom:1px solid #F4F6F1;vertical-align:middle}.pp3-lt tr:last-child td{border-bottom:0}.pp3-lt .num{text-align:right;white-space:nowrap;font-variant-numeric:tabular-nums}.pp3-lt tr.chg td{background:#FFFBF4}
.pp3-more{width:36px;height:36px;border-radius:9px;border:1px solid #E4E9DC;background:#fff;cursor:pointer;font-size:18px;line-height:1}
.pp3-sf{display:flex;justify-content:space-between;gap:10px;flex-wrap:wrap;align-items:center;padding-top:8px;font-size:13px;color:#5E6853}
.pp3-note{font-size:12px;color:#5E6853}.pp3-od{color:var(--net-red-t,#A12B1F);font-size:13px}
.pp3-eq{background:#FAFBF8;border:1px solid #E4E9DC;border-radius:12px;padding:12px 14px;font-size:14px;line-height:1.9}.pp3-eq b{font-size:15px}
.pp3-dw details{border:1px solid #E4E9DC;border-radius:12px;padding:10px 14px;margin-top:10px}.pp3-dw summary{cursor:pointer;font-weight:600;min-height:28px}
.pp3-opt{display:flex;align-items:center;gap:10px;border:1px solid #E4E9DC;border-radius:12px;padding:10px 12px;margin-bottom:8px;cursor:pointer}.pp3-opt.on{border-color:#91AF42;background:#FAFDF5}.pp3-opt .nm{flex:1;min-width:0}.pp3-opt small{display:block;color:#5E6853}
.pp2-bar{display:flex;height:22px;border-radius:8px;overflow:hidden;margin:8px 0;font-size:11px;color:#fff}.pp2-bar div{display:flex;align-items:center;padding:0 8px;white-space:nowrap;overflow:hidden}
.pp3-dw input[type=number]{width:70px;height:34px;text-align:right}.pp2-quick{display:flex;gap:6px;flex-wrap:wrap;margin-top:8px;align-items:center}.pp2-scope{display:flex;gap:16px;flex-wrap:wrap;margin-top:10px;font-size:13px}.pp2-scope label{display:inline-flex;gap:6px;align-items:center}
.pp2-help div{margin-bottom:10px;line-height:1.6}
@media(max-width:640px){.pp3-sup{margin:10px 8px}.pp3-sh{grid-template-columns:1fr}.pp3-sh .r{justify-content:flex-start}.pp3-sh .r .btn{min-height:44px}
 .pp3-lt thead{display:none}.pp3-lt tr{display:grid;grid-template-columns:1fr auto;gap:2px 10px;padding:8px 0;border-bottom:1px solid #F1F3EE}.pp3-lt td{border:0;padding:0}.pp3-lt td.c-n{grid-column:1}.pp3-lt td.c-more{grid-row:1/3;grid-column:2;align-self:center}
 .pp3-lt td.c-q,.pp3-lt td.c-p,.pp3-lt td.c-a{display:inline;font-size:13px;text-align:left}.pp3-lt td.c-note{grid-column:1;font-size:12px}.pp3-more{width:44px;height:44px}.pp3-sb{padding:4px 12px 12px}}`;
    document.head.appendChild(s);
  }

  function load(force) {
    if (st.busy) return; if (st.data && !force) return draw();
    st.busy = true; if (!st.data) draw();
    Store.query('PurchasePlan/GetBoard', { Days: 7, OrganizationUnitId: Store.ctx.branch }).then(x => { st.busy = false; st.data = x; index(); draw(); deepLink(); });
  }

  function index() {
    st.idx = new Map();
    (board().listRow || []).forEach(r => (r.listCell || []).forEach(c => st.idx.set(r.ingredientId + '|' + ymd(c.date), { r, c })));
    // Mặc định mở: báo giảm + chờ gửi NCC (việc phải làm ngay); khối đã xác nhận gập.
    if (!st.opened) { st.opened = true; blocks().forEach(b => { if (hasDec(b) || b.status === 'TO_SEND') st.open.add(b.key); }); }
  }

  function all() { return [...st.idx.values()].filter(x => x.c.status && x.c.status !== 'NONE'); }

  // ---------- đầu màn ----------
  function head(f, d) {
    const p = perm(), menu = [], h = (d && d.head) || {};
    if (p.add) menu.push(['run', `${I('reset')} Tính lại ngay`, true]);
    if (p.add) menu.push(['today', `Lập đơn phần đến hạn hôm nay (${(d && d.dueCount) || 0})`, !!(d && d.dueCount)]);
    // PM-2 (D-183 g): bỏ mục "Bảng giá & thời gian NCC giao" – giá NCC xem ở trang Nhà cung cấp / Nguyên liệu.
    if ((Store.perm('scm-pr') || {}).access) menu.push(['go:scm-pr', 'Đề nghị mua (tra cứu)', true]);
    if ((Store.perm('scm-po') || {}).access) menu.push(['go:scm-po', 'Đơn mua hàng', true]);
    const act = `<button class="btn" data-a="help">? Cách tính</button>`
      + (menu.length ? `<span class="pp2-act"><button class="btn" data-a="more" aria-label="Thao tác khác" aria-expanded="${st.menu}">⋯</button>${st.menu ? `<div class="pp2-menu" role="menu">${menu.map(([k, l, on]) => `<button role="menuitem" data-m="${k}" ${on ? '' : 'disabled'}>${l}</button>`).join('')}</div>` : ''}</span>` : '');
    return APP.header(f, act, { noNote: true, title: d ? esc(h.title || 'Kế hoạch mua') : 'Kế hoạch mua', sub: 'Kế hoạch mua · đặt theo nhà cung cấp · đặt trước 2 ngày, muộn nhất 20:00 hôm trước ngày giao' });
  }

  function milestones(d) {
    const h = d.head || {}, L = h.listMilestone || [], parts = String(h.milestoneText || '').split(' · ');
    if (!L.length) return '';
    const IC = { done: '✓', next: '●', error: '!', wait: '○', off: '–' };
    return `<div class="pp3-ms" aria-label="Mốc giờ hôm nay">${L.map((r, i) => `<span class="${esc(r.status)}" title="${esc(r.summary || '')}">${IC[r.status] || '○'} ${esc(parts[i] || r.time || '')}</span>`).join('')}</div>`;
  }

  function kpis(d) {
    const h = d.head || {};
    const card = (k, label, v, sub, icon, color) => UI.kpi(label, U.num(v), sub, icon, color).replace('<article ', `<article data-k="${k}" role="button" tabindex="0" aria-pressed="${st.filter === k}" `).replace('class="card kpi', `class="card kpi${st.filter === k ? ' on' : ''}`);
    return UI.kpis([
      card('send', 'Cần gửi NCC', h.toSend + h.decrease, tr(h.toSendAmount || 0) + (h.decrease ? ` · ${h.decrease} báo giảm` : ''), 'mail', 'red'),
      card('wait', 'Chờ duyệt', h.pending, 'Trưởng mua hàng', 'clock', 'orange'),
      card('sent', 'NCC chưa xác nhận', h.unconfirmed, 'gọi trước 20:00', 'phone', 'blue'),
    ]);
  }

  // ---------- tab Gửi theo nhà cung cấp ----------
  function blockAct(b, p) {
    // Khối còn đơn đã gửi NCC nhưng việc chính là việc khác (lập đơn phần đến hạn…) → thêm nút xác nhận phụ.
    const ok2 = (b.listConfirmId || []).length && b.primaryAction !== 'confirm' && p.edit ? ' <button class="btn" data-ok="' + esc(b.key) + '">NCC đã xác nhận</button>' : '';
    return blockMain(b, p) + ok2;
  }
  function blockMain(b, p) {
    if (b.primaryAction === 'decrease' && p.edit) return `<button class="btn primary" data-dec="${esc(b.key)}">Báo NCC giảm</button>`;
    // Quá giờ chốt: phần còn việc của người mua (lập đơn từ đề nghị đã duyệt / gửi duyệt nháp) vẫn giữ nút, chỉ thêm dòng cảnh báo.
    const od = b.isOverdue ? ` <span class="pp3-od">${esc(b.note || '')}</span>` : '';
    if (b.primaryAction === 'pick' && (Store.perm('scm-po') || {}).add) return `<button class="btn primary" data-pick="${esc(b.key)}">Lập đơn mua</button>` + od;
    if (b.primaryAction === 'submit' && (Store.perm('scm-po') || {}).edit) return `<button class="btn primary" data-submit="${esc(b.key)}">Gửi duyệt</button>` + od;
    if (b.isOverdue && b.status !== 'TO_SEND') return `<span class="pp3-od">${esc(b.note || '')}</span>`;
    if (b.primaryAction === 'send' && p.edit) return `<button class="btn primary" data-send="${esc(b.key)}">${b.isOverdue ? 'Xem tin & gửi NCC (quá giờ chốt)' : 'Xem tin & gửi NCC'}</button>`;
    if (b.primaryAction === 'confirm' && p.edit) return `<button class="btn primary" data-ok="${esc(b.key)}">NCC đã xác nhận</button>`;
    if (b.primaryAction === 'order' && p.add) return `<button class="btn primary" data-order="${esc(b.key)}">Lập đơn ngay</button>`;
    if (b.primaryAction === 'approve') return `<span class="small muted">${esc(b.primaryText || 'Chờ Trưởng mua hàng duyệt')}</span>`;
    if (b.status === 'PLANNED') return `<span class="small muted">hệ thống tự lập khi đến hạn đặt</span>`;
    return '';
  }

  function block(b, p) {
    const open = st.open.has(b.key), lines = b.listLine || [], dec = b.listDecrease || [];
    const meta = [`Giao ${wd(b.date)} ${dd(b.date)}`, `${b.itemCount} mặt hàng`, (b.listPurchaseOrderNumber || []).join(', ') || (b.listPurchaseRequestNumber || []).join(', '),
      b.phone ? 'Zalo / ĐT ' + b.phone : b.email ? b.email : ''].filter(Boolean).join(' · ');
    const editable = p.edit && ['PLANNED', 'PENDING', 'TO_SEND'].includes(b.status) && b.supplierId !== undefined;
    const rows = lines.map((l, i) => {
      const chg = dec.some(x => x.purchaseOrderLineId && x.purchaseOrderLineId === l.purchaseOrderLineId);
      const canMove = editable && l.kind !== 'PO' || (editable && l.kind === 'PO' && b.status !== 'SENT');
      return `<tr class="${chg ? 'chg' : ''}"><td class="c-n"><b>${esc(l.ingredientName || '')}</b></td><td class="num c-q"><b>${num(l.quantity, 2)}</b> ${esc(l.unitName || '')}</td>
        <td class="num c-p">${l.unitPrice ? money(l.unitPrice) : '–'}</td><td class="num c-a">${money(l.amount)}</td><td class="c-note pp3-note">${esc(l.note || '')}</td>
        <td class="num c-more">${canMove ? `<button class="pp3-more" data-line="${esc(b.key)}" data-i="${i}" aria-label="Đổi nhà cung cấp – ${esc(l.ingredientName || '')}">⋯</button>` : `<button class="btn sm" data-why="${esc(b.key)}" data-i="${i}">Cách tính</button>`}</td></tr>`;
    }).join('');
    const foot = b.status === 'TO_SEND' ? 'Dòng nào cần đổi NCC: bấm ⋯ → Chuyển sang NCC khác / Chia nhiều NCC.' : b.status === 'SENT' ? 'Đã gửi – chờ NCC trả lời. Chưa trả lời trước 20:00: gọi NCC.' : b.status === 'PENDING' ? 'Đề nghị / đơn mua chờ Trưởng mua hàng duyệt ở Phê duyệt.' : '';
    return `<section class="pp3-sup ${b.status === 'CONFIRMED' ? 'done' : ''} ${st.focus === b.key ? 'focus' : ''}" data-key="${esc(b.key)}">
      <div class="pp3-sh" data-tog="${esc(b.key)}" role="button" tabindex="0" aria-expanded="${open}"><div><h3>${esc(b.supplierName || '')}${b.isSupplement ? '<span class="pp3-tag">Bổ sung 19:30</span>' : ''}</h3><div class="meta">${esc(meta)}</div></div>
      <div class="r"><span class="pp3-pill ${BS[b.status] || 'n'}">${esc(b.statusName || '')}</span><span class="amt">${tr(b.total)}</span>${blockAct(b, p)}</div></div>
      ${open ? `<div class="pp3-sb">${b.isOverdue ? `<div class="notice warn small mt"><div>${esc(b.note || '')}</div></div>` : b.note ? `<div class="small muted mt">${esc(b.note)}</div>` : ''}
        ${dec.map(x => `<div class="notice warn small mt"><div><div>${esc(x.ingredientName || '')}: ${num(x.orderedQuantity)} → <b>${num(x.newQuantity)}</b> ${esc(x.unitName || '')} (dư ${num(x.pct, 0)} %). Báo NCC trước 20:00 rồi bấm "Báo NCC giảm" để giảm dòng trên đơn đã gửi.</div></div></div>`).join('')}
        <table class="pp3-lt"><thead><tr><th>Nguyên liệu</th><th class="num">Số lượng</th><th class="num">Đơn giá</th><th class="num">Thành tiền</th><th>Ghi chú</th><th></th></tr></thead><tbody>${rows}</tbody></table>
        <div class="pp3-sf"><span>${foot}</span><span>Tổng <b style="color:var(--net-ink,#263238)">${money(b.total)} đ</b></span></div></div>` : ''}</section>`;
  }

  function supTab(d) {
    const p = perm(), f = st.filter;
    const L = blocks().filter(b => f === 'all' || (f === 'send' && (b.status === 'TO_SEND' || hasDec(b))) || (f === 'wait' && b.status === 'PENDING') || (f === 'sent' && b.status === 'SENT'));
    const now = new Date(), cut = (d.head && d.head.listMilestone || []).find(m => m.jobCode === 'LockOrders');
    const after = cut && cut.time && (String(now.getHours()).padStart(2, '0') + ':' + String(now.getMinutes()).padStart(2, '0')) >= cut.time;
    return (after ? `<div class="notice warn small" style="margin:12px"><div>${esc(cut.time)} NCC đã chốt đơn ngày mai. Sửa suất được duyệt sau giờ này không đặt NCC – lấy từ tồn kho; thiếu thì Bếp trưởng + Mua hàng nhận thẻ việc.</div></div>` : '')
      + (f !== 'all' ? `<div class="notice info small" style="margin:12px"><div>Đang lọc: ${FLT[f]} · <a href="#" data-k="${f}">bỏ lọc</a></div></div>` : '')
      + (L.map(b => block(b, p)).join('') || `<div class="empty" style="padding:24px">${f === 'all' ? 'Chưa có nhà cung cấp nào cần đặt trong 7 ngày tới' : 'Không có khối nào ở mục này'}</div>`)
      + '<div class="small muted" style="padding:0 16px 14px">Mỗi khối = một nhà cung cấp × một ngày giao. Bấm tên nhà cung cấp để mở / gập.</div>';
  }

  // ---------- tab Toàn cảnh 7 ngày (giữ D-149 e) ----------
  function cellLabel(c) {
    if (c.status === 'LATE') return 'Quá hạn – đặt ngay';
    if (c.status === 'DUE_TODAY') return 'Đặt hôm nay';
    if (c.status === 'PLANNED') return c.dueDate || c.orderByDate ? 'đặt trước ' + dd(c.dueDate || c.orderByDate) : 'Dự kiến';
    if (c.status === 'ORDERED') return 'Đã đặt';
    if (c.status === 'ENOUGH') return 'Đủ hàng';
    return c.statusName || GN[grp(c)] || '';
  }

  function weekTab(d) {
    const days = d.listDay || [], rows = d.listRow || [];
    let last = null;
    const body = rows.map(r => {
      let g = '';
      if (!r.isSubstitute && (r.categoryName || 'Khác') !== last) { last = r.categoryName || 'Khác'; g = `<tr class="grp"><td colspan="${days.length + 1}">${esc(last)}</td></tr>`; }
      const cells = days.map(dy => {
        const c = (r.listCell || []).find(x => ymd(x.date) === ymd(dy.date));
        if (!c || c.status === 'NONE') return '<td class="muted" style="text-align:center">–</td>';
        const k = grp(c), dim = st.filter !== 'all' && st.filter !== k;
        return `<td><button class="pp2-cell g-${k} ${dim ? 'dim' : ''}" data-cell="${r.ingredientId}" data-d="${ymd(c.date)}" title="${esc([c.statusName, c.sub].filter(Boolean).join(' · '))}"><b>${num(c.quantity, 1)}</b><span>${esc(cellLabel(c))}</span>${SRC[c.source] ? `<span class="pp2-src">${SRC[c.source]}</span>` : ''}</button></td>`;
      }).join('');
      return g + `<tr><td style="min-width:200px"><b>${esc(r.ingredientName || '')}</b> <span class="muted small">${esc(r.unitName || '')}</span>${r.hasSubstitute || r.isSubstitute ? `<div style="font-size:11px;color:var(--net-green-t,#3A5115)">⇄ ${esc(r.note || '')}</div>` : ''}${r.leadTimeDays ? `<div class="muted" style="font-size:11px">NCC giao trước ${r.leadTimeDays} ngày</div>` : ''}</td>${cells}</tr>`;
    }).join('');
    const chips = ['todo', 'doing', 'done', 'plan'].map(k => `<button class="g-${k} ${st.filter === k ? 'on' : ''}" data-f="${k}" aria-pressed="${st.filter === k}"><span class="pp2-dot"></span>${GN[k]}</button>`).join('');
    return `<div class="pp2-legend">${chips}<span class="muted">· ● đơn chốt · ◐ đơn xác nhận · ○ dự báo · bấm tiêu đề ngày để xem theo ngày sản xuất</span></div>
      <div class="table-wrap"><table class="pp2-tbl pp2-grid"><thead><tr><th>Nguyên liệu</th>${days.map(dy => `<th><button class="pp2-thd" data-day="${ymd(dy.date)}"><b>${wd(dy.date)} ${dd(dy.date)}</b>${dy.isToday ? ' <span class="pp2-tag g-doing">hôm nay</span>' : ''}<small>ngày cần hàng ›</small></button></th>`).join('')}</tr></thead>
      <tbody>${body || `<tr><td colspan="${days.length + 1}" class="empty">Không có nhu cầu nguyên liệu trong 7 ngày</td></tr>`}</tbody></table></div>`;
  }

  function draw() {
    const host = st.host; if (!host || !host.isConnected) return;
    style();
    const x = st.data;
    if (!x) { host.innerHTML = head(st.f, null) + '<div class="card panel empty">Đang tính kế hoạch mua…</div>'; return; }
    if (!x.ok) { host.innerHTML = head(st.f, null) + `<div class="notice gap">${I('alert')}<div><b>Không tính được kế hoạch mua</b>${esc(x.message || '')}</div></div>`; return; }
    const d = x.data || {}, phone = isPhone();
    const weekly = !!(d.head && d.head.weeklyOrder);
    if (phone && st.tab === 'week') st.tab = 'sup';
    if (!weekly && st.tab === 'dt') st.tab = 'sup';
    const warn = (d.listWarning || []).slice(0, 3).map(w => `<div class="notice warn small">${I('alert')}<div>${esc(w)}</div></div>`).join('');
    host.innerHTML = head(st.f, d) + warn + milestones(d) + kpis(d)
      + `<section class="card pp2-box"><div class="pp2-tabs" role="tablist"><button role="tab" class="${st.tab === 'sup' ? 'on' : ''}" data-tab="sup" aria-selected="${st.tab === 'sup'}">Gửi theo nhà cung cấp</button>${phone ? '' : `<button role="tab" class="${st.tab === 'week' ? 'on' : ''}" data-tab="week" aria-selected="${st.tab === 'week'}">Toàn cảnh 7 ngày</button>`}${weekly ? `<button role="tab" class="${st.tab === 'dt' ? 'on' : ''}" data-tab="dt" aria-selected="${st.tab === 'dt'}">Đơn tuần</button>` : ''}</div>${st.tab === 'sup' ? supTab(d) : st.tab === 'dt' ? '<div id="pwHost"></div>' : weekTab(d)}</section>`;
    const pw = st.tab === 'dt' && host.querySelector('#pwHost');
    if (pw && APP.purchaseWeekly) { APP.purchaseWeekly(pw, st.dtWeek, st.dtFresh); st.dtWeek = null; st.dtFresh = false; }
  }

  const byKey = k => blocks().find(b => b.key === k);

  function onClick(e) {
    const t = e.target.closest('[data-a],[data-m],[data-k],[data-f],[data-tab],[data-cell],[data-day],[data-tog],[data-send],[data-ok],[data-dec],[data-order],[data-pick],[data-submit],[data-line],[data-why]');
    if (!t || !st.host.contains(t)) return;
    if (t.tagName === 'A') e.preventDefault();
    const d = board();
    if (t.dataset.a === 'more') { st.menu = !st.menu; draw(); return; }
    if (st.menu) st.menu = false;
    if (t.dataset.a === 'help') return help(d);
    if (t.dataset.m) {
      draw();
      if (t.dataset.m === 'run') return runPlan({ onlyDue: true }, 'Đã tính lại kế hoạch mua');
      if (t.dataset.m === 'today') return UI.confirm(`Lập đơn phần đến hạn hôm nay cho <b>${d.dueCount}</b> nguyên liệu? Đúng định mức tự duyệt + lập đơn mua, vượt định mức gửi Trưởng mua hàng.`,
        () => Store.act('PurchasePlan/OrderToday', { json: { organizationUnitId: Store.ctx.branch || null }, tables: PUR_TABLES }).then(after), { ok: 'Lập đơn' });
      return APP.go(t.dataset.m.slice(3));
    }
    if (t.dataset.k) { st.filter = st.filter === t.dataset.k ? 'all' : t.dataset.k; st.tab = 'sup'; return draw(); }
    if (t.dataset.f) { st.filter = st.filter === t.dataset.f ? 'all' : t.dataset.f; return draw(); }
    if (t.dataset.tab) { if (t.dataset.tab === 'dt' && st.tab !== 'dt') st.dtFresh = true; st.tab = t.dataset.tab; st.filter = 'all'; return draw(); }
    if (t.dataset.cell) return whyDrawer(t.dataset.cell, t.dataset.d);
    if (t.dataset.day) return openDay(t.dataset.day);
    const b = byKey(t.dataset.send || t.dataset.ok || t.dataset.dec || t.dataset.order || t.dataset.pick || t.dataset.submit || t.dataset.line || t.dataset.why || t.dataset.tog);
    if (!b) return;
    if (t.dataset.send) return sendBlock(b);
    if (t.dataset.ok) return confirmBlock(b);
    if (t.dataset.dec) return decreaseBlock(b);
    if (t.dataset.order) return orderBlock(b);
    if (t.dataset.pick) return pickBlock(b);
    if (t.dataset.submit) return UI.confirm(`Gửi duyệt ${(b.listSubmitId || []).length} đơn mua nháp của <b>${esc(b.supplierName || '')}</b> giao ${dd(b.date)}?`,
      () => seq(b.listSubmitId || [], id => Store.act('PurchaseOrder/Submit', { form: { Id: id }, tables: ['PurchaseOrder'] }).then(r => r.ok)).then(ok => { if (ok) UI.toast('Đã gửi duyệt đơn mua', 'ok'); load(true); }), { ok: 'Gửi duyệt' });
    if (t.dataset.line) return lineDrawer(b, b.listLine[+t.dataset.i]);
    if (t.dataset.why) { const l = b.listLine[+t.dataset.i]; return whyDrawer(l.ingredientId, b.date); }
    if (t.dataset.tog) { st.open.has(b.key) ? st.open.delete(b.key) : st.open.add(b.key); st.focus = null; return draw(); }
  }

  function onKey(e) {
    if ((e.key === 'Enter' || e.key === ' ') && e.target.dataset && (e.target.dataset.tog || e.target.dataset.k)) { e.preventDefault(); e.target.click(); }
  }

  function after(r) {
    if (!r || !r.ok) return;
    UI.toast(esc((r.res && r.res.responseMessage) || 'Đã chạy kế hoạch mua'), 'ok');
    load(true);
  }

  function runPlan(json, ok) {
    return Store.act('PurchasePlan/Run', { json: Object.assign({ organizationUnitId: Store.ctx.branch || null }, json), tables: PUR_TABLES }).then(r => { if (r.ok) { UI.toast(esc((r.res && r.res.responseMessage) || ok), 'ok'); load(true); } return r; });
  }

  // ---------- nút chính của khối ----------
  function sendBlock(b) {
    const ids = (b.listSendId || []).slice();
    const next = () => { const id = ids.shift(); if (!id) { load(true); APP.refresh && APP.refresh(); return; } APP.poCopySend(id, next); };
    next();
  }

  function seq(list, fn) { return list.reduce((p, x) => p.then(ok => (ok === false ? false : fn(x))), Promise.resolve(true)); }

  function confirmBlock(b) {
    const ids = b.listConfirmId || [];
    UI.confirm(`Ghi <b>${esc(b.supplierName || '')}</b> đã xác nhận ${ids.length > 1 ? ids.length + ' đơn mua' : 'đơn mua'} giao ${dd(b.date)}?`,
      () => seq(ids, id => Store.act('PurchaseOrder/MarkSupplierConfirmed', { form: { Id: id }, tables: ['PurchaseOrder'] }).then(r => r.ok)).then(ok => { if (ok) UI.toast('Đã ghi nhà cung cấp xác nhận', 'ok'); load(true); }),
      { ok: 'NCC đã xác nhận' });
  }

  function decreaseBlock(b) {
    const L = b.listDecrease || [];
    UI.confirm(`Đã báo <b>${esc(b.supplierName || '')}</b> giảm?<br>${L.map(x => `• ${esc(x.ingredientName || '')}: ${num(x.orderedQuantity)} → <b>${num(x.newQuantity)}</b> ${esc(x.unitName || '')}`).join('<br>')}<br><span class="small muted">Giảm dòng trên đơn đã gửi (chưa nhận hàng), lưu vết lý do.</span>`,
      why => seq(L, x => Store.act('PurchaseOrder/DecreaseLine', { form: { Id: x.purchaseOrderLineId, Quantity: x.newQuantity, Reason: why }, tables: PUR_TABLES }).then(r => r.ok))
        .then(ok => { if (ok) UI.toast('Đã giảm dòng trên đơn đã gửi', 'ok'); load(true); }),
      { ok: 'Báo NCC giảm', input: 'Lý do', required: true, placeholder: 'Ví dụ: khách giảm suất – NCC đồng ý' });
  }

  function orderBlock(b) {
    const ings = [...new Set((b.listLine || []).filter(l => l.kind === 'PLAN').map(l => l.ingredientId))];
    UI.confirm(`Lập đơn ngay cho <b>${ings.length}</b> nguyên liệu của <b>${esc(b.supplierName || '')}</b> giao ${dd(b.date)}? Đúng định mức tự duyệt + lập đơn mua, vượt định mức gửi Trưởng mua hàng.`,
      () => seq(ings, id => Store.act('PurchasePlan/Run', { json: { organizationUnitId: Store.ctx.branch || null, onlyDue: false, ingredientId: id, needDate: ymd(b.date) }, tables: PUR_TABLES }).then(r => r.ok))
        .then(ok => { if (ok) UI.toast('Đã lập đề nghị / đơn mua', 'ok'); load(true); }),
      { ok: 'Lập đơn ngay' });
  }

  function pickBlock(b) {
    const listLine = [].concat(...(b.listLine || []).map(l => (l.listPurchaseRequestLineId || []).map(id => ({ purchaseRequestLineId: id, supplierId: b.supplierId }))));
    UI.confirm(`Lập đơn mua cho <b>${esc(b.supplierName || '')}</b> giao ${dd(b.date)} từ ${listLine.length} dòng đề nghị đã duyệt? Đơn đúng định mức tự duyệt → chờ gửi NCC.`,
      () => Store.act('PurchaseOrder/CreateFromPick', { json: { listLine }, tables: PUR_TABLES }).then(r => { if (r.ok) { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lập đơn mua'), 'ok'); load(true); } }),
      { ok: 'Lập đơn mua' });
  }

  // ---------- ? Cách tính (5 dòng) ----------
  function help(d) {
    const rt = d.runTimes || ['14:00', '20:15'], cut = ((d.head && d.head.listMilestone) || []).find(m => m.jobCode === 'PurchasePlanSupplement');
    UI.modal({
      title: 'Hệ thống tính thế nào?',
      body: `<ol class="pp2-help" style="padding-left:18px;margin:0">
        <li>Số suất (đơn đã chốt → đơn đã xác nhận → đơn chờ khách xác nhận → số gợi ý) × định mức công thức → nguyên liệu cần mỗi ngày.</li>
        <li>Trừ tồn kho dùng được + hàng sắp về + đề nghị đang mở, cộng tồn an toàn – không bao giờ mua trùng.</li>
        <li>Gán nhà cung cấp theo Bảng giá (ưu tiên / tỷ lệ chia), dùng nguyên liệu thay thế nếu rẻ hơn trong giới hạn công thức.</li>
        <li>${esc(rt[0])} lập đơn phần đến hạn (đặt trước 2 ngày) · ${esc((cut && cut.time) || '19:30')} tính lần cuối (bổ sung / báo giảm) · 20:00 nhà cung cấp chốt đơn ngày mai.</li>
        <li>Gom theo nhà cung cấp × ngày giao → mỗi khối là một tin gửi nhà cung cấp (Xem tin & gửi NCC → dán Zalo / email).</li></ol>`,
    });
  }

  // ---------- Cách tính một dòng – ngăn phải chỉ đọc (D-166 d) ----------
  function whyDrawer(ing, date) {
    const hit = st.idx.get(ing + '|' + ymd(date)), bc = hit ? hit.c : {};
    UI.drawer({
      title: `${esc((hit && hit.r.ingredientName) || 'Nguyên liệu')} · giao ${wd(date)} ${dd(date)}`, width: 560,
      tabs: [{ label: 'Cách tính', html: '<div class="muted">Đang tính…</div>' }],
      onMount: dw => Store.query('PurchasePlan/GetCell', { IngredientId: ing, NeedDate: ymd(date), OrganizationUnitId: Store.ctx.branch }).then(x => {
        if (!dw.isConnected) return;
        const pane = dw.querySelector('[data-pane="0"]');
        if (!x.ok) { pane.innerHTML = `<div class="notice gap">${I('alert')}<div>${esc(x.message || 'Không tải được chi tiết')}</div></div>`; return; }
        const c = x.data || {}, s = c.substitution, n = (c.listNet || []).find(v => v.ingredientId === ing) || (c.listNet || [])[0], u = esc((n && n.unitName) || '');
        const eq = n ? `<div class="pp3-eq">Cần theo thực đơn <b>${num(n.required)}</b> + tồn an toàn <b>${num(n.safetyStock)}</b> − tồn dùng được <b>${num(n.available)}</b> − hàng sắp về <b>${num(n.incoming)}</b>${n.requested ? ` − đề nghị đang mở <b>${num(n.requested)}</b>` : ''}<br>= Phải mua <b style="color:var(--net-green-t,#3A5115)">${num(n.toBuy)} ${u}</b>${hit && hit.c.quantity && Math.abs(hit.c.quantity - n.toBuy) > 0.005 ? ` · trên kế hoạch <b>${num(hit.c.quantity)} ${u}</b> (gồm đề nghị / đơn đã lập)` : ''}</div>`
          : '<div class="muted">Không còn phần phải mua – đã đặt đủ.</div>';
        const dishes = c.listDish || [];
        const orders = c.listOrder || [];
        pane.innerHTML = `<div class="pp3-dw">${c.subtitle ? `<div class="small muted mb">${esc(c.subtitle)}</div>` : ''}${eq}
          <details ${dishes.length ? 'open' : ''}><summary>Món dùng nguyên liệu này (${dishes.length})</summary><div class="small" style="margin-top:8px;line-height:1.9">${dishes.map(m => `${esc(m.dishName || '')} · ${U.num(m.portions)} suất · ${esc(m.standardText || '')}${m.substituteText ? ' · thay: ' + esc(m.substituteText) : ''}`).join('<br>') || 'Chưa có món dùng nguyên liệu này trong ngày (hoặc ngày đã qua).'}</div></details>
          ${s ? `<details open><summary>Thay thế theo giá</summary><div class="small" style="margin-top:8px">${esc(s.reason || '')}${s.savingAmount ? ` · tiết kiệm dự kiến ${money(s.savingAmount)} đ` : ''} · công thức cho tối đa ${num(s.maxSharePct, 0)}%</div></details>` : ''}
          ${orders.length ? `<details><summary>Đề nghị / đơn mua (${orders.length})</summary><div class="small" style="margin-top:8px;line-height:1.9">${orders.map(o => `${esc(o.purchaseOrderNumber || o.purchaseRequestNumber || (o.planned ? 'Dự kiến' : ''))} · ${esc(o.supplierName || '')} · ${esc(o.content || '')} · ${esc(o.approvalText || '')}`).join('<br>')}</div></details>` : ''}
          <details><summary>Nguồn số liệu</summary><div class="small" style="margin-top:8px">${esc(SRC_LONG[bc.source] || 'Số suất theo đơn / dự báo của ngày cần.')}${c.message ? '<br>' + esc(c.message) : ''}</div></details></div>`;
      }),
    });
  }

  // ---------- ⋯ trên dòng: Chuyển sang NCC khác / Chia nhiều NCC (D-166 c) ----------
  function lineDrawer(b, l) {
    const date = ymd(b.date), ing = l.ingredientId;
    UI.drawer({
      title: `${esc(l.ingredientName || '')} · ${num(l.quantity)} ${esc(l.unitName || '')}`, width: 560,
      tabs: [{ label: 'Đổi nhà cung cấp', html: '<div class="muted">Đang tải…</div>' }],
      foot: '<button class="btn" data-close>Hủy</button><button class="btn" data-whyline="1">Cách tính</button><button class="btn primary" data-saveline="1" disabled>Chuyển</button>',
      onMount: (dw, close) => Store.query('PurchasePlan/GetCell', { IngredientId: ing, NeedDate: date, OrganizationUnitId: Store.ctx.branch }).then(x => {
        if (!dw.isConnected) return;
        const pane = dw.querySelector('[data-pane="0"]'), save = dw.querySelector('[data-saveline]');
        if (!x.ok) { pane.innerHTML = `<div class="notice gap">${I('alert')}<div>${esc(x.message || 'Không tải được')}</div></div>`; return; }
        const c = x.data || {}, sp = (c.listSplit || []).find(v => v.ingredientId === ing) || (c.listSplit || [])[0];
        if (sp && !sp.unitName) sp.unitName = l.unitName;
        dw.querySelector('[data-whyline]').onclick = () => { close(); whyDrawer(ing, date); };
        if (!sp) { pane.innerHTML = '<div class="muted">Không còn phần phải mua cho ngày này – không cần đổi nhà cung cấp.</div>'; return; }
        const L = (sp.listOption && sp.listOption.length ? sp.listOption : (sp.listPart || []).map(o => ({ supplierId: o.supplierId, supplierName: o.supplierName, unitPrice: o.unitPrice, minQuantity: o.minQuantity, isPreferred: o.isPreferred, pct: o.pct, eligible: true })));
        const canAlways = !!(Store.perm(PRICE) || {}).edit;
        const ed = { mode: 'move', pick: b.supplierId || (L[0] && L[0].supplierId), pct: Object.fromEntries(L.map(o => [o.supplierId, Math.round(o.pct || 0)])), scope: 'once', why: '' };
        const total = () => Math.round(L.reduce((a, o) => a + (Number(ed.pct[o.supplierId]) || 0), 0) * 100) / 100;
        const bar = () => { const on = L.filter(o => (ed.pct[o.supplierId] || 0) > 0); return on.length ? `<div class="pp2-bar">${on.map(o => `<div style="flex:${ed.pct[o.supplierId]};background:${COL[L.indexOf(o) % 4]}" title="${esc(o.supplierName || '')}">${esc(sn(o.supplierName))} ${num(ed.pct[o.supplierId], 0)}%</div>`).join('')}</div>` : ''; };
        const paint = () => {
          const locked = ed.scope === 'once' && sp.lockedMessage;
          const opts = L.map(o => `<label class="pp3-opt ${ed.pick === o.supplierId ? 'on' : ''}"><input type="radio" name="ppPick" value="${o.supplierId}" ${ed.pick === o.supplierId ? 'checked' : ''}><span class="nm"><b title="${esc(o.supplierName || '')}">${esc(sn(o.supplierName))}</b>
            <small>${o.unitPrice ? money(o.unitPrice) + ' đ / ' + esc(sp.unitName || '') : 'chưa có giá'}${o.minQuantity ? ' · mua tối thiểu ' + num(o.minQuantity) : ''}${o.isPreferred ? ' · ưu tiên' : ''}${o.supplierId === b.supplierId ? ' · đang chọn' : ''}${o.eligible === false && o.reason ? ' · ' + esc(o.reason) : ''}</small></span><span class="small">${o.unitPrice ? tr(sp.quantity * o.unitPrice) : ''}</span></label>`).join('') || '<div class="muted small">Chưa có nhà cung cấp có giá còn hiệu lực – bổ sung ở Nguyên liệu › Giá nhà cung cấp.</div>';
          const rows = L.map((o, k) => { const q = Math.round(sp.quantity * (Number(ed.pct[o.supplierId]) || 0)) / 100, low = q > 0 && o.minQuantity && q < o.minQuantity;
            return `<tr><td><span class="pp2-dot" style="--c:${COL[k % 4]}"></span>${esc(sn(o.supplierName))}</td><td class="num"><input class="input" type="number" min="0" max="100" step="5" data-sup="${o.supplierId}" value="${Number(ed.pct[o.supplierId]) || 0}" aria-label="Tỷ lệ ${esc(o.supplierName || '')}"> %</td><td class="num">${num(q)}${low ? '<div class="small" style="color:var(--net-red-t,#A12B1F)">dưới mức tối thiểu</div>' : ''}</td></tr>`; }).join('');
          pane.innerHTML = `<div class="pp3-dw"><div class="small muted mb">Đang ở: <b>${esc(b.supplierName || '')}</b> · giao ${wd(date)} ${dd(date)} · cần ${num(sp.quantity)} ${esc(sp.unitName || '')}${sp.manual ? ' · người mua đã sửa phần chia ngày này' : ''}</div>
            <h4 style="margin:6px 0 8px;font-size:15px">Chuyển sang nhà cung cấp khác</h4>${opts}
            <details ${ed.mode === 'split' ? 'open' : ''} data-splitbox><summary>Chia nhiều nhà cung cấp theo %</summary>
              <div class="pp2-quick">${L.length > 1 ? `<button class="btn sm" data-half="1">Chia đôi ${esc(sn(L[0].supplierName))} / ${esc(sn(L[1].supplierName))}</button>` : ''}</div>${bar()}
              <div class="table-wrap"><table class="pp2-tbl"><thead><tr><th>Nhà cung cấp</th><th class="num">Tỷ lệ</th><th class="num">Số lượng</th></tr></thead><tbody>${rows}</tbody></table></div>
              <div class="small" style="margin-top:6px;color:${total() === 100 ? '#2E6B12' : '#A12B1F'}">Tổng ${num(total(), 0)} %${total() === 100 ? ' ✓' : ' – phải bằng 100 %'}</div></details>
            <div class="field mt"><label for="ppWhy">Lý do <span class="req">*</span></label><input class="input" id="ppWhy" value="${esc(ed.why)}" placeholder="Ví dụ: nhà cung cấp ưu tiên hết hàng"></div>
            <div class="pp2-scope" role="radiogroup" aria-label="Phạm vi"><label><input type="radio" name="ppScope" value="once" ${ed.scope === 'once' ? 'checked' : ''}> Chỉ lần này (ngày ${dd(date)})</label>
              <label title="${canAlways ? '' : 'Cần quyền sửa giá nhà cung cấp'}"><input type="radio" name="ppScope" value="always" ${ed.scope === 'always' ? 'checked' : ''} ${canAlways ? '' : 'disabled'}> Từ nay về sau (lưu vào giá NCC)</label></div>
            <div class="notice ${locked ? 'warn' : 'info'} small mt"><div><div>${locked ? esc(sp.lockedMessage) : ed.scope === 'always' ? 'Lưu tỷ lệ cố định vào giá NCC (Nguyên liệu › Giá nhà cung cấp) – áp dụng cho các lần tính sau, đơn đã lập không đổi.'
              : 'Phần chia sửa tay cần <b>Trưởng mua hàng</b> duyệt.' + (sp.unsentOrderText ? ` Đơn mua <b>${esc(sp.unsentOrderText)}</b> chưa gửi NCC sẽ được hủy và lập lại.` : '')}</div></div></div></div>`;
          const ok = ed.mode === 'split' ? total() === 100 : !!ed.pick && (ed.pick !== b.supplierId || ed.scope === 'always');
          save.disabled = !(ok && !locked);
          save.textContent = ed.mode === 'split' ? 'Lưu phần chia' : 'Chuyển';
        };
        paint();
        pane.addEventListener('input', e => { if (e.target.id === 'ppWhy') ed.why = e.target.value; });
        pane.addEventListener('change', e => {
          const t = e.target;
          if (t.name === 'ppPick') { ed.mode = 'move'; ed.pick = t.value; return paint(); }
          if (t.dataset && t.dataset.sup) { ed.mode = 'split'; ed.pct[t.dataset.sup] = Math.max(0, Math.min(100, Number(t.value) || 0)); return paint(); }
          if (t.name === 'ppScope') { ed.scope = t.value; return paint(); }
        });
        pane.addEventListener('click', e => { if (e.target.closest('[data-half]')) { ed.mode = 'split'; L.forEach((o, k) => { ed.pct[o.supplierId] = k < 2 ? 50 : 0; }); paint(); } });
        save.onclick = () => {
          const why = (ed.why || '').trim();
          if (!why) { UI.toast('Nhập lý do đổi nhà cung cấp', 'warn'); const w = pane.querySelector('#ppWhy'); if (w) w.focus(); return; }
          const pct = {};
          if (ed.mode === 'split') Object.entries(ed.pct).forEach(([k, v]) => { if (Number(v) > 0) pct[k] = Number(v); }); else pct[ed.pick] = 100;
          Store.act('PurchasePlan/OverrideSplit', { json: { needDate: date, ingredientId: sp.ingredientId, pct, reason: why, scope: ed.scope }, tables: PUR_TABLES })
            .then(r => { if (r.ok) { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lưu – dòng chuyển sang khối nhà cung cấp mới'), 'ok'); close(); load(true); } });
        };
      }),
    });
  }

  // ---------- khung ngày sản xuất ----------
  function openDay(date) {
    const p = perm(), d = (st.data && st.data.data) || {}, day = (d.listDay || []).find(x => ymd(x.date) === ymd(date)) || {};
    const items = all().filter(x => ymd(x.c.date) === ymd(date)).sort((a, b) => String(a.r.ingredientName).localeCompare(String(b.r.ingredientName), 'vi'));
    const ingTable = `<div class="table-wrap"><table class="pp2-tbl"><thead><tr><th>Nguyên liệu</th><th class="num">Cần</th><th>Trạng thái</th></tr></thead><tbody>${items.map(({ r, c }) => { const k = grp(c); return `<tr><td>${esc(r.ingredientName || '')}</td><td class="num">${num(c.quantity, 1)} ${esc(r.unitName || '')}</td><td><span class="pp2-tag g-${k}" title="${esc(c.statusName || '')}"><span class="pp2-dot" style="margin-right:6px"></span>${GN[k] || ''}</span> <span class="small muted">${esc(c.statusName || '')}</span></td></tr>`; }).join('') || '<tr><td colspan="3" class="empty">Không có nguyên liệu cần trong ngày</td></tr>'}</tbody></table></div>`;
    UI.drawer({
      title: `Ngày sản xuất ${wd(date)} ${dd(date)}`, width: 640,
      tabs: [{ label: 'Nguyên liệu', html: '<div class="muted">Đang tải…</div>' }, { label: 'Món & số suất', html: '<div class="muted">Đang tải…</div>' }],
      onMount: (dw, close) => Store.query('MaterialRequirement/GetByDate', { productionDate: ymd(date), organizationUnitId: Store.ctx.branch }).then(x => {
        if (!dw.isConnected) return;
        const r = x.ok ? x.data : null;
        const pr = r && r.purchaseRequest, tops = (r && r.listTopUpPurchaseRequest) || [];
        const locked = [pr].concat(tops).filter(Boolean).some(q => ['PendingApproval', 'InProgress', 'Approved', 'Converted'].includes(q.status));
        const sum = r ? `${esc(r.planNumber ? 'Kế hoạch ' + r.planNumber : '')}${r.planNumber ? ' · ' : ''}${U.num(r.orderCount || 0)} đơn đã chốt · ${U.num(r.totalMeals || 0)} suất · ${U.num(r.dishCount || 0)} món`
          : `${esc(day.sourceName || 'Chưa có đơn')} – chưa có kế hoạch sản xuất của ngày (hệ thống tự tính lúc 20:30 ngày hôm trước).`;
        const btns = [r && r.productionPlanId ? `<button class="btn sm" data-print="1">🖨 In phiếu trước sản xuất</button>` : '',
          p.add && r && r.productionPlanId ? `<button class="btn sm" data-topup="1" ${locked ? '' : 'disabled'} title="${locked ? 'Tính phần tăng thêm sau khi đề nghị của kế hoạch đã gửi duyệt' : 'Chỉ dùng khi đề nghị mua của kế hoạch ngày này đã gửi duyệt'}">${I('plus')} Tính bổ sung</button>` : '',
          '<button class="btn sm" data-tab="1">Xem món & số suất</button>'].join('');
        dw.querySelector('[data-pane="0"]').innerHTML = `<div class="small muted mb">${sum}</div><div class="row-flex mb" style="flex-wrap:wrap">${btns}</div>${ingTable}
          <div class="small muted mt">Thay cho tab cũ "Tính nhu cầu theo ngày sản xuất": không cần bấm Tính nhu cầu – số đã được hệ thống tính sẵn; 20:30 tự bù phần thiếu cho ngày mai.</div>`;
        dw.querySelector('[data-pane="1"]').innerHTML = r && (r.listDish || []).length ? `<div class="table-wrap"><table class="pp2-tbl"><thead><tr><th>Món</th><th class="num">Số suất</th><th>Công thức</th><th>Ghi chú</th></tr></thead><tbody>${r.listDish.map(m => `<tr><td><b>${esc(m.dishName || '')}</b><span class="sub">${esc(m.dishCode || '')}</span></td><td class="num">${U.num(m.portions, 1)}${m.bufferPortions ? `<span class="sub">+${U.num(m.bufferPortions, 1)} dự phòng</span>` : ''}</td><td>${m.recipeVersion ? 'Phiên bản ' + esc(m.recipeVersion) : '<span class="muted">–</span>'}</td><td>${m.warning ? `<span class="warn">${esc(m.warning)}</span>` : ''}</td></tr>`).join('')}</tbody></table></div>`
          : '<div class="muted">Chưa có món & số suất của ngày sản xuất này.</div>';
        const pb = dw.querySelector('[data-print]');
        if (pb) pb.onclick = () => Store.download('MaterialRequirement/ExportPreProduction', { id: r.productionPlanId }).then(z => { if (z.ok) UI.toast('Đã tải ' + esc(z.fileName || 'phiếu trước sản xuất'), 'ok'); });
        const tb = dw.querySelector('[data-topup]');
        if (tb) tb.onclick = () => Store.act('MaterialRequirement/CalculateTopUp', { form: { ProductionDate: ymd(date), OrganizationUnitId: Store.ctx.branch }, tables: PUR_TABLES })
          .then(z => { if (z.ok) { UI.toast(esc((z.res && z.res.responseMessage) || 'Đã tính bổ sung'), 'ok'); close(); load(true); openDay(date); } });
      }),
    });
  }

  function deepLink() {
    const q = st.deep; st.deep = null;
    if (!q) return;
    if (q.sup || q.day) {
      st.tab = 'sup'; st.filter = 'all';
      const L = blocks().filter(b => (!q.day || ymd(b.date) === q.day) && (!q.sup || String(b.key).startsWith(String(q.sup).replace(/-/g, '').toLowerCase() + ':')));
      L.forEach(b => st.open.add(b.key));
      st.focus = L.length === 1 ? L[0].key : null;
      draw();
      const el = L[0] && st.host.querySelector(`[data-key="${CSS.escape(L[0].key)}"]`);
      if (el) el.scrollIntoView({ block: 'start', behavior: 'smooth' });
      else if (q.sup) UI.toast('Khối nhà cung cấp này không còn trong kế hoạch 7 ngày tới (đã xử lý xong hoặc đổi nhà cung cấp)', 'info');
      return;
    }
    if (/^\d{4}-\d{2}-\d{2}$/.test(q.date || '')) openDay(q.date);
  }

  /** Vẽ màn Kế hoạch mua vào khung el (màn scm-requirement). params: tab=sup|week, sup=<NCC id>&day=yyyy-MM-dd (mở đúng khối NCC), date=yyyy-MM-dd (khung ngày sản xuất – link cũ). */
  APP.purchasePlan = (el, f, params) => {
    st.host = el; st.f = f;
    el.onclick = onClick; el.onkeydown = onKey;
    params = params || {};
    if (params.tab === 'week' || params.tab === 'sup') st.tab = params.tab;
    if (params.tab === 'today') st.tab = 'sup';
    // SCB-3.2: link thông báo chốt đơn tuần #/scm-requirement?tab=weekly&week=yyyy-MM-dd.
    if (params.tab === 'weekly' || params.tab === 'dt') { st.tab = 'dt'; st.dtWeek = params.week || null; st.dtFresh = true; }
    if (params.sup || params.day) st.deep = { sup: params.sup, day: params.day };
    else if (params.date) st.deep = { date: params.date };
    if (st.deep && st.data) setTimeout(deepLink, 0);
    draw(); load(false);
  };
  APP.purchasePlanReload = () => load(true);
  document.addEventListener('click', e => { if (st.menu && st.host && st.host.isConnected && !e.target.closest('.pp2-act')) { st.menu = false; draw(); } });
  document.addEventListener('keydown', e => { if (e.key === 'Escape' && st.menu) { st.menu = false; draw(); } });
  // Đổi khổ màn (xoay điện thoại / thu cửa sổ) → vẽ lại: điện thoại chỉ tab Gửi theo nhà cung cấp.
  let rz = null, wasPhone = null;
  window.addEventListener('resize', () => { clearTimeout(rz); rz = setTimeout(() => { const ph = isPhone(); if (ph !== wasPhone && st.host && st.host.isConnected) draw(); wasPhone = ph; }, 200); });
})();

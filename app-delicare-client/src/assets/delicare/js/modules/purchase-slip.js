/* PM-1 (D-180) → MH-1.6 (D-217 c, anh chốt 22/12/2026): màn "Mua hàng" (scm-purchase) – mockup docs/frontend-handoff/assets/mua-hang-theo-chuoi/ (bản 6).
 * Tab: Tất cả · Chờ duyệt · Cần gửi NCC (?tab=send – link cũ giữ) · NCC trễ hẹn (?tab=late). Bỏ tab Kế hoạch mua tuần (→ tab Nguyên liệu của Đăng ký suất tuần /
 * Đơn hàng theo ngày, MH-1.2) và tab Gửi NCC cũ (gửi ngay ở chi tiết phiếu). Mục Đơn mua hàng (scm-po) bỏ: vai chỉ có quyền Xem đơn mua vào đây ở chế độ chỉ xem đơn mua.
 * Trang "Lập phiếu mua" (?view=new[&src=hand|…]) – modules/purchase-slip-edit.js (MH-1.4).
 * Chi tiết phiếu (?pm=<Id>) ‹ n / N ›: đơn mua theo NCC → từng ngày giao (1 NCC × 1 ngày = 1 đơn) – Gửi NCC (từng đơn / cả NCC: tin nhắn, Excel, PDF, ghi đã gửi),
 * Đã xác nhận, Báo giảm (NCC không đủ hàng → SupplierShort; khách giảm → DecreaseLine), Hẹn lại (chỉ đổi ngày giao dự kiến, lý do bắt buộc), Đóng đơn.
 * Người có quyền "Phê duyệt › Phiếu mua" (#/wf-inbox?type=scm-pm) duyệt cả phiếu hoặc từng NCC × ngày giao.
 * API: PurchaseRequest/GetSlips (Tab), GetSlipTabs, GetSlip, CreateSlip, DecideSlip · PurchaseOrder/GetGroupSendText, ExportGroup, Print, MarkSentGroup,
 *      MarkSupplierConfirmed, SupplierShort, DecreaseLine, Reschedule, Close, Cancel, GetDetail. Nhận hàng / QA / nhập kho không đổi. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const SCREEN = 'scm-purchase', APPROVAL = 'scm-pm';
  const WD = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
  const ymd = v => String(v || '').slice(0, 10);
  const dd = v => U.date(ymd(v)).slice(0, 5);
  const wd = v => WD[new Date(ymd(v) + 'T00:00').getDay()];
  const dl = v => `${wd(v)} ${dd(v)}`;
  const hm = v => String(v || '').slice(11, 16);
  const qty = v => U.num(Math.round((v || 0) * 100) / 100);
  const money = v => U.num(Math.round(v || 0));
  // pf.tab: all | pending | send | late (máy chủ GetSlips Tab = '' | PENDING | SEND | LATE).
  const st = { slips: null, tabs: null, pf: { tab: 'all', q: '', page: 1, size: 20 }, order: [], open: new Set(), sel: null, aq: { status: 'PENDING', q: '', page: 1, size: 20 } };
  const TABS = [['all', 'Tất cả', 'all'], ['pending', 'Chờ duyệt', 'pending'], ['send', 'Cần gửi NCC', 'toSend'], ['late', 'NCC trễ hẹn', 'late'], ['req', 'Đề nghị từ kho', 'store']];
  const TAB_OLD = { slips: 'all', all: 'all', pending: 'pending', send: 'send', late: 'late', req: 'req' };
  const ST_COLOR = { PENDING: 'orange', APPROVED: 'green', PARTIAL: 'blue', REJECTED: 'red' };
  const PO_COLOR = { Approved: 'orange', Sent: 'blue', PartiallyReceived: 'purple', Received: 'green', Closed: 'gray', ShortClosed: 'gray', Cancelled: 'red' };
  const hashParams = () => Object.fromEntries(new URLSearchParams(location.hash.split('?')[1] || ''));
  const perm = () => Store.perm(SCREEN) || {};
  const can = s => !!(Store.perm(s) || {}).access;
  const LOADING = '<div class="muted small pm-pad">Đang tải…</div>';
  function style() {
    if (document.getElementById('pmStyle')) return;
    const s = document.createElement('style'); s.id = 'pmStyle';
    s.textContent = `
.pm-pad{padding:14px 16px}
.pm-tbl{width:100%;border-collapse:collapse;font-size:13px}.pm-tbl th,.pm-tbl td{padding:8px 10px;border-bottom:1px solid #EEF1EA;text-align:left;vertical-align:middle;height:44px}
.pm-tbl th{font-size:12px;color:#5E6853;font-weight:600;background:#FAFBF7;white-space:nowrap;height:auto}
.pm-tbl .r{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}.pm-tbl tr.grp td{background:#F5F8EF;font-weight:600;color:var(--net-green-t,#3A5115);height:36px}
.pm-tbl tr.sub td{background:#FCFDFB;color:var(--net-ink,#37412F)}.pm-tbl tr.sub td:first-child{padding-left:42px}
.pm-tbl th:first-child,.pm-tbl td:first-child{padding-left:16px}.pm-tbl th:last-child,.pm-tbl td:last-child{padding-right:16px}
.pm-dt .r{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}.pm-dt tr.pm-row{cursor:pointer}
.dl-card .pm-dt>tbody>tr.sub>td{background:#FCFDFB;color:var(--net-ink,#37412F)}.dl-card .pm-dt>tbody>tr.sub>td:first-child{padding-left:58px}
.pm-day+.pm-day{border-top:1px solid #EEF1EA}.pm-day .pm-sec{background:#FAFBF7}
.pm-grid thead th:first-child{position:sticky;left:0;z-index:2;background:#FAFBF7;box-shadow:1px 0 0 #EEF1EA}.pm-grid td.ing{box-shadow:1px 0 0 #EEF1EA}
.pm-grid tr.grp td>span{position:sticky;left:16px}
.pm-grid th.dh{text-align:center;min-width:92px}.pm-grid th.dh small{display:block;font-weight:400;font-size:11px;color:var(--net-muted,#7A846F)}.pm-grid th.dh.tm{color:var(--net-red-t,#A12B1F)}.pm-grid th.dh.tm small{color:#C8372A;font-weight:600}.pm-grid th.dh.late small{color:var(--net-muted,#9AA391)}
.pm-grid td.ing{white-space:nowrap;position:sticky;left:0;background:#fff;z-index:1}.pm-grid td.ing small{color:var(--net-muted,#7A846F);margin-left:4px}
.pm-cell{display:flex;flex-direction:column;align-items:center;gap:2px;min-width:84px;border:1px solid transparent;border-radius:8px;padding:3px 4px;background:none;font:inherit;cursor:default;width:100%}
.pm-cell b{font-size:13px;color:var(--net-ink-strong,#1C2414);font-variant-numeric:tabular-nums}.pm-cell.act{cursor:pointer}.pm-cell.act:hover{border-color:#C9D3BB}
.pm-t{font-size:11px;font-weight:600;border-radius:6px;padding:0 6px;white-space:nowrap}.pm-t.s{background:#FDECEA;color:var(--net-red-t,#A12B1F)}.pm-t.x{background:#EFE8FA;color:#5B3E96}.pm-t.p{background:#FFF4DA;color:#8A5A00}.pm-t.o{color:var(--net-green-t,#3F8A1C)}.pm-t.n{color:#B0B8A6;font-weight:400}
.pm-t.rq{background:#E8F0FB;color:#2B5C9C}
.pm-legend{display:flex;gap:12px;flex-wrap:wrap;align-items:center;padding:10px 16px;font-size:12px;color:#5E6853;border-top:1px solid #EEF1EA}
.pm-bar{display:flex;gap:8px;align-items:center;flex-wrap:wrap;padding:12px 16px;border-top:1px solid #EEF1EA;background:#FAFBF7}.pm-bar .grow{flex:1}
.pm-chips{display:flex;gap:6px;flex-wrap:wrap;align-items:center;padding:10px 16px 0}.pm-chips .lbl{font-size:13px;color:#5E6853;margin-right:4px}
.pm-dc{border:1px solid #DCE2D3;background:#fff;border-radius:999px;padding:5px 12px;min-height:36px;font:inherit;font-size:13px;cursor:pointer}.pm-dc.on{background:#EFF5E5;border-color:#91AF42;color:var(--net-green-t,#3A5115);font-weight:600}.pm-dc:disabled{opacity:.45;cursor:default}
.pm-qty{width:96px;text-align:right}.pm-sup{min-width:180px;max-width:260px}
.pm-sec{display:flex;gap:10px;align-items:center;flex-wrap:wrap;padding:12px 16px;font-weight:600;color:var(--net-ink,#263238);border-bottom:1px solid #EEF1EA}.pm-sec .grow{flex:1}.pm-sec .muted{font-weight:400}
.pm-note{margin:12px 16px 0}
.pm-tg{border:0;background:none;font:inherit;cursor:pointer;width:32px;min-height:44px;color:#5E6853}
.pm-ck{display:inline-flex;align-items:center;justify-content:center;width:44px;height:44px;margin:-10px 0 -10px -8px;cursor:pointer;vertical-align:middle}
.pm-msg{width:100%;min-height:150px;font-family:inherit;font-size:13px;border:1px solid #DCE2D3;border-radius:8px;padding:8px}
.pm-head{display:flex;gap:10px;align-items:center;flex-wrap:wrap;margin:0 0 12px}.pm-head h1{font-size:20px;margin:0}.pm-head .grow{flex:1}.pm-nav{display:flex;gap:6px;align-items:center;font-size:13px;color:#5E6853}
.pm-reason{font-size:12px;color:var(--net-red-t,#A12B1F)}.pm-bad{display:block;max-height:40vh;overflow:auto;margin-top:8px;font-size:13px;color:var(--net-red-t,#A12B1F)}.pm-bad>span{display:block;padding:4px 0}
/* SCM-WEEK-NAV: ngày đã qua / hôm nay – chỉ xem */
.pm-grid th.dh.past{background:#F3F4F1;color:var(--net-muted,#7A846F)}.pm-grid td.past{background:#FAFAF8}.pm-t.ps{background:#EEF1EA;color:#5E6853}.pm-per{display:flex;gap:4px;align-items:center;flex-wrap:nowrap}.pm-per b{white-space:nowrap;text-align:center;font-size:14px;padding:0 4px}.pm-per .pm-dc{padding:4px 10px;white-space:nowrap}.pm-per .sep{width:1px;height:24px;background:#DCE2D3;margin:0 4px}
.pm-tool .dl-search{flex:0 1 240px;min-width:160px}.pm-tool #pmSup{max-width:200px}
@media (max-width:1180px){.pm-per{flex-wrap:wrap}}
@media (max-width:640px){.pm-qty{width:72px}.pm-sup{min-width:140px}}`;
    document.head.appendChild(s);
  }

  // ------------------------------------------------------------------ tải dữ liệu
  const todayStr = () => Store.ctx.date;
  const loadTabs = () => Store.query('PurchaseRequest/GetSlipTabs', {}).then(x => { st.tabs = x.ok ? x.data : null; return x; });
  const loadSlips = (o) => Store.query('PurchaseRequest/GetSlips', { SearchText: o.q, Status: o.status, Tab: o.tab && o.tab !== 'all' ? o.tab.toUpperCase() : '', Page: o.page, PageSize: o.size || 20 })
    .then(x => { st.slips = x; st.order = (x.list || []).map(r => r.id); return x; });
  const resetLists = () => { st.slips = null; st.tabs = null; };

  function setUrl(q) { try { history.replaceState(history.state, '', APP.href(SCREEN + (q ? '?' + q : ''))); } catch (_) { } }

  // ------------------------------------------------------------------ khung màn
  APP.register(SCREEN, (el, f) => {
    style();
    const hp = hashParams(), p = perm();
    // MH-1.6: vai chỉ có quyền Xem đơn mua (scm-po) – Mua hàng hiện danh sách đơn mua chỉ xem (khung danh sách của màn Đơn mua cũ).
    if (p.poOnly) return APP.SCREENS['scm-po'](el, Object.assign({}, APP.FN['scm-po'], { name: f.name, fn: f.fn }));
    if (hp.pm) return slipPage(el, f, hp.pm, false);
    if (hp.view === 'new') return newPage(el, f, hp);
    if (TAB_OLD[hp.tab] && TAB_OLD[hp.tab] !== st.pf.tab) { st.pf.tab = TAB_OLD[hp.tab]; st.pf.page = 1; st.slips = null; }
    if (!hp.tab && st.pf.tab !== 'all') { st.pf.tab = 'all'; st.pf.page = 1; st.slips = null; }
    el.innerHTML = APP.header(f, `${p.add !== false ? `<button class="btn primary" id="pmHand">${I('plus')} Lập phiếu thủ công</button>` : ''}<button class="btn" id="pmReload" title="Tải lại danh sách phiếu mua (không ghi gì)">${I('refresh')} Tải lại</button>`, { noNote: true, noSub: true })
      + `<div class="card panel dl-card dl-in ow4-card"><div class="tabs dl-tabs" id="pmTabs" role="tablist"></div><div id="pmTool"></div><div id="pmBody">${LOADING}</div></div>`;
    const hb = el.querySelector('#pmHand'); if (hb) hb.onclick = () => APP.go(SCREEN + '?view=new&src=hand');
    el.querySelector('#pmReload').onclick = () => { resetLists(); draw(el, f); };
    st.tabs = null;
    draw(el, f);
  });

  function drawTabs(el, f) {
    const tabs = el.querySelector('#pmTabs'); if (!tabs) return;
    const c = st.tabs || {};
    tabs.innerHTML = TABS.map(([k, label, key]) => {
      const n = c[key], badge = n == null ? '' : k === 'all' ? `<span class="dl-c">${U.num(n)}</span>` : n ? `<span class="dl-c w">${U.num(n)}</span>` : '';
      return `<a class="tab ${st.pf.tab === k ? 'active' : ''}" href="${APP.href(SCREEN + (k === 'all' ? '' : '?tab=' + k))}" data-pt="${k}" role="tab" aria-selected="${st.pf.tab === k}">${label}${badge}</a>`;
    }).join('');
    tabs.querySelectorAll('[data-pt]').forEach(b => b.onclick = e => { e.preventDefault(); if (st.pf.tab === b.dataset.pt) return; st.pf.tab = b.dataset.pt; st.pf.page = 1; st.slips = null; setUrl(st.pf.tab === 'all' ? '' : 'tab=' + st.pf.tab); draw(el, f); });
  }
  function draw(el, f) {
    drawTabs(el, f);
    if (!st.tabs) loadTabs().then(() => el.isConnected && drawTabs(el, f));
    const body = el.querySelector('#pmBody'), tool = el.querySelector('#pmTool'); if (!body) return;
    // MH-1.8 (D-217 j): tab Đề nghị từ kho – modules/store-request.js.
    if (st.pf.tab === 'req') return APP.storeReq ? APP.storeReq.salesTab(el, tool, body, () => loadTabs().then(() => el.isConnected && drawTabs(el, f))) : null;
    if (!st.slips) { body.innerHTML = LOADING; loadSlips(st.pf).then(() => el.isConnected && slipsTab(el, f, tool, body, false)); return; }
    slipsTab(el, f, tool, body, false);
  }

  // ------------------------------------------------------------------ trang Lập phiếu mua → MH-1.4 (D-217 e): một bảng, modules/purchase-slip-edit.js
  function newPage(el, f, hp) {
    if (perm().add === false) { el.innerHTML = APP.header(f, '', { noNote: true }) + '<div class="card panel pm-pad muted">Tài khoản không có quyền lập phiếu mua.</div>'; return; }
    APP.slipEditor.open(el, f, hp);
  }

  // ------------------------------------------------------------------ danh sách phiếu mua (+ Phê duyệt › Phiếu mua)
  const EMPTY = { all: 'Chưa có phiếu mua khớp bộ lọc', pending: 'Không còn phiếu mua chờ duyệt', send: 'Không còn đơn nào cần gửi nhà cung cấp', late: 'Không có nhà cung cấp nào trễ hẹn giao' };
  function slipsTab(el, f, tool, body, approver) {
    const o = approver ? st.aq : st.pf, x = st.slips;
    tool.innerHTML = `<div class="toolbar dl-tool ow4-tool"><div class="dl-search">${I('search')}<input class="input" id="psQ" placeholder="Tìm số phiếu, số đơn, nhà cung cấp…" value="${esc(o.q)}" aria-label="Tìm số phiếu, số đơn, nhà cung cấp"></div>
      ${approver ? `<select class="input" id="psSt" style="max-width:220px" aria-label="Trạng thái"><option value="">Trạng thái: tất cả</option>${[['PENDING', 'Chờ duyệt'], ['APPROVED', 'Đã duyệt'], ['PARTIAL', 'Duyệt một phần'], ['REJECTED', 'Từ chối']].map(s => `<option value="${s[0]}" ${o.status === s[0] ? 'selected' : ''}>${s[1]}</option>`).join('')}</select>` : ''}<span class="grow"></span></div>`;
    const reload = () => { body.innerHTML = LOADING; loadSlips(o).then(() => el.isConnected && slipsTab(el, f, tool, body, approver)); };
    let tq; tool.querySelector('#psQ').oninput = e => { clearTimeout(tq); tq = setTimeout(() => { o.q = e.target.value; o.page = 1; reload(); }, 350); };
    const ss = tool.querySelector('#psSt'); if (ss) ss.onchange = e => { o.status = e.target.value; o.page = 1; reload(); };
    if (!x.ok) { body.innerHTML = `<div class="pm-pad muted">${esc(x.message || 'Không tải được danh sách phiếu')}</div>`; return; }
    const list = x.list || [], total = (x.res && x.res.totalRecords) || list.length;
    // D-189 (PM-2.5): khuôn danh sách chung table.dt trong .dl-card; dòng dùng lớp riêng pm-row (không dùng "row" – trùng .row Bootstrap).
    const prog = r => [r.toSendCount ? `<span class="pm-t s">Cần gửi ${U.num(r.toSendCount)} đơn</span>` : '', r.lateCount ? `<span class="pm-t s">Trễ ${U.num(r.lateCount)} đơn</span>` : ''].filter(Boolean).join(' ') || '<span class="muted">–</span>';
    body.innerHTML = list.length ? `<div class="table-wrap"><table class="dt pm-dt"><thead><tr><th>Số phiếu</th><th>Lập từ</th><th>Lập lúc</th><th>Ngày giao</th><th class="r">Đơn mua</th><th class="r">Tổng tiền (đ)</th><th>Duyệt</th><th>Tiến độ</th></tr></thead><tbody>
      ${list.map(r => `<tr class="pm-row clickable" data-id="${esc(r.id)}"><td data-label="Số phiếu"><b>${esc(r.number || '')}</b>${r.hasDecrease ? ' <span class="pm-t x">Có giảm</span>' : ''}</td><td data-label="Lập từ">${r.sourceName ? `<span class="pm-t rq">${esc(r.sourceName)}</span>` : '<span class="muted">–</span>'}</td>
        <td class="nw" data-label="Lập lúc">${U.dt(r.createdDate)}<div class="small muted">${esc(r.createdByName || '')}</div></td><td data-label="Ngày giao">${(r.listDate || []).map(dd).join(', ')}</td><td class="r" data-label="Đơn mua">${U.num(r.groupCount)} đơn</td><td class="r" data-label="Tổng tiền (đ)">${money(r.totalAmount)}</td>
        <td data-label="Duyệt"><span class="badge ${ST_COLOR[r.status] || 'gray'}">${esc(r.statusName || '')}</span></td><td data-label="Tiến độ">${prog(r)}</td></tr>`).join('')}</tbody></table></div>
      ${pagerHtml(o, total, 'phiếu')}`
      : `<div class="empty pm-pad">${I('ok')}<p class="mt">${approver && o.status === 'PENDING' ? EMPTY.pending : EMPTY[o.tab] || EMPTY.all}</p></div>`;
    body.querySelectorAll('tr.pm-row').forEach(tr => tr.onclick = () => APP.go(approver ? `wf-inbox?type=${APPROVAL}&pm=${tr.dataset.id}` : `${SCREEN}?pm=${tr.dataset.id}`));
    body.querySelectorAll('.dl-pager [data-pg]').forEach(b => b.onclick = () => { o.page = +b.dataset.pg; reload(); });
    const sz = body.querySelector('.dl-pager [data-size]'); if (sz) sz.onchange = () => { o.size = +sz.value; o.page = 1; reload(); };
  }
  // Chân bảng D-177 (như UI.table list2): trái "1–20 / n phiếu · [20▾] dòng/trang", phải nút trang; ≤ 10 dòng chỉ dòng đếm (D-173 e).
  function pagerHtml(o, total, unit) {
    const size = o.size || 20, pages = Math.max(1, Math.ceil(total / size)), from = total ? (o.page - 1) * size + 1 : 0, to = Math.min(o.page * size, total);
    const cnt = `<span class="dl-cnt"><b>${U.num(from)}–${U.num(to)}</b> / ${U.num(total)} ${unit}</span>`;
    if (total <= 10) return `<div class="pager dl-pager">${cnt}</div>`;
    const nums = Array.from({ length: pages }, (_, i) => i + 1).filter(p => p === 1 || p === pages || Math.abs(p - o.page) <= 1).map((p, i, a) => (i && p - a[i - 1] > 1 ? '<span>…</span>' : '') + `<button data-pg="${p}" class="${p === o.page ? 'active' : ''}">${p}</button>`).join('');
    return `<div class="pager dl-pager"><span class="dl-left">${cnt}<span class="dl-sep">·</span><select class="select" data-size aria-label="Số dòng mỗi trang">${[10, 20, 50, 100].map(s => `<option ${s === size ? 'selected' : ''}>${s}</option>`).join('')}</select> dòng/trang</span>`
      + `<span class="pages"><button data-pg="${o.page - 1}" ${o.page <= 1 ? 'disabled' : ''} aria-label="Trang trước">‹</button>${nums}<button data-pg="${o.page + 1}" ${o.page >= pages ? 'disabled' : ''} aria-label="Trang sau">›</button></span></div>`;
  }

  // ------------------------------------------------------------------ chi tiết phiếu: đơn mua theo NCC → ngày giao (Mua hàng gửi / theo dõi · người duyệt duyệt)
  function slipPage(el, f, id, approver) {
    style();
    el.innerHTML = `<div id="pmSlip">${LOADING}</div>`;
    Store.query('PurchaseRequest/GetSlip', { id }).then(x => { if (el.isConnected) slipDraw(el, f, x, approver); });
  }
  const isLive = g => g.decision === 'APPROVED' && g.purchaseOrderId && !['Cancelled', 'Closed', 'ShortClosed', 'Received'].includes(g.orderStatus);
  const toSend = g => g.decision === 'APPROVED' && g.purchaseOrderId && !!g.sendKind;
  function orderState(g) {
    if (g.decision === 'PENDING') return '<span class="badge orange">Chờ duyệt</span>';
    if (g.decision === 'REJECTED') return `<span class="badge red">${esc(g.decisionName || 'Từ chối')}</span>${g.reason ? `<div class="pm-reason">Lý do: ${esc(g.reason)}</div>` : ''}`;
    if (!g.purchaseOrderId) return `<span class="badge green">${esc(g.decisionName || 'Đã duyệt')}</span>`;
    const name = toSend(g) ? (g.sendKindName || 'Cần gửi NCC') : g.orderStatusName || '';
    return `<span class="badge ${toSend(g) ? 'red' : PO_COLOR[g.orderStatus] || 'gray'}">${esc(name)}</span>${g.isLate ? ' <span class="pm-t s">Trễ hẹn</span>' : ''}${g.sentAt && !toSend(g) ? `<div class="small muted">gửi ${U.dt(g.sentAt)}</div>` : ''}`;
  }
  function slipDraw(el, f, x, approver) {
    const box = el.querySelector('#pmSlip'); if (!box) return;
    if (!x.ok) { box.innerHTML = `<div class="card panel pm-pad muted">${esc(x.message || 'Không tải được phiếu mua')}</div>`; return; }
    const d = x.data, s = d.slip, G = d.listGroup || [], wait = d.canDecide && s.status === 'PENDING';
    const canEdit = !approver && perm().edit !== false, poView = can('scm-po');
    const pend = G.filter(g => g.decision === 'PENDING');
    if (!st.sel || st.sel.id !== s.id) st.sel = { id: s.id, keys: new Set(pend.map(g => g.key)) };
    const sel = pend.filter(g => st.sel.keys.has(g.key));
    const ix = st.order.indexOf(s.id), back = approver ? `wf-inbox?type=${APPROVAL}` : SCREEN + (st.pf.tab === 'all' ? '' : '?tab=' + st.pf.tab);
    const go = i => APP.go(approver ? `wf-inbox?type=${APPROVAL}&pm=${st.order[i]}` : `${SCREEN}?pm=${st.order[i]}`);
    // KTS-1 (COO-E09-2): giao sớm nhất tính cùng tập phần với hạn gửi (máy chủ FirstDeadlineAt = phần còn chờ duyệt; hết phần chờ → mọi phần).
    const first = (pend.length ? pend : G).reduce((a, g) => (!a || String(g.date) < String(a.date) ? g : a), null), partial = pend.length && pend.length < G.length;
    const sups = [...new Set(G.map(g => g.supplierId))].map(id => G.filter(g => g.supplierId === id).sort((a, b) => String(a.date).localeCompare(String(b.date))))
      .sort((a, b) => String(a[0].supplierName || '').localeCompare(String(b[0].supplierName || ''), 'vi'));
    const kp = UI.kpis([
      UI.kpi('Tổng tiền phiếu', money(s.totalAmount) + ' đ', s.hasDecrease ? 'có dòng giảm' : '', 'money', 'green'),
      UI.kpi('Đơn mua', U.num(G.length) + ' đơn', pend.length ? `${pend.length} chờ duyệt` : `${sups.length} NCC`, 'truck', pend.length ? 'orange' : 'green'),
      UI.kpi('Lập từ', esc(s.sourceName || '–'), '', 'calendar', 'blue'),
      UI.kpi('Giao sớm nhất', first ? dd(first.date) : '–', (partial ? 'phần còn chờ · ' : '') + (d.firstDeadlineAt ? `hạn gửi ${hm(d.firstDeadlineAt)} ${dd(d.firstDeadlineAt)}` : ''), 'clock', 'orange'),
    ], 'compact');
    const ings = L => [...new Set(L.flatMap(g => g.listLine.map(l => l.ingredientName || '')))];
    const ck = (key, label) => `<label class="pm-ck"><input type="checkbox" data-pick="${esc(key)}" ${st.sel.keys.has(key) ? 'checked' : ''} aria-label="${esc(label)}"></label>`;
    const rows = sups.map(L => {
      const sup = L[0], gk = 'S|' + sup.supplierId, open = st.open.has(gk) || (!st.open.has('X|' + gk) && G.length <= 6), A = L.filter(toSend), B = L.filter(g => g.decision === 'PENDING');
      const states = [...new Set(L.map(orderState))], names = ings(L);
      const head = `<tr class="grp"><td data-label="Nhà cung cấp" style="white-space:nowrap">${wait && B.length ? `<label class="pm-ck"><input type="checkbox" data-picksup="${esc(sup.supplierId)}" ${B.every(g => st.sel.keys.has(g.key)) ? 'checked' : ''} aria-label="Chọn mọi đơn của ${esc(sup.supplierName || '')}"></label>` : ''}<button class="pm-tg" data-tgs="${esc(gk)}" aria-expanded="${open}" aria-label="Mở các đơn">${open ? '▾' : '▸'}</button><b>${esc(sup.supplierName || '')}</b></td>
        <td data-label="Ngày giao">${L.length > 1 ? `${L.length} đơn, ${dd(L[0].date)} – ${dd(L[L.length - 1].date)}` : dl(sup.date)}</td><td data-label="Mặt hàng" class="small">${esc(names.slice(0, 6).join(', '))}${names.length > 6 ? '…' : ''}</td>
        <td class="r" data-label="Tiền (đ)"><b>${money(L.reduce((a, g) => a + (g.amount || 0), 0))}</b></td><td data-label="Trạng thái">${states.length === 1 ? states[0] : '<span class="badge gray">Nhiều trạng thái</span>'}</td>
        <td class="r" style="white-space:nowrap">${canEdit && A.length ? `<button class="btn sm primary" data-sendsup="${esc(sup.supplierId)}">${A.every(g => g.sendKind === 'SUPPLEMENT') ? 'Báo bổ sung' : 'Gửi NCC'}${A.length > 1 ? ` (${A.length} đơn)` : ''}</button>` : ''}</td></tr>`;
      return head + (open ? L.map(g => {
        const op = st.open.has(g.key), no = g.purchaseOrderNumber, live = isLive(g), ts = toSend(g);
        const acts = !canEdit || g.decision !== 'APPROVED' || !g.purchaseOrderId ? '' : [
          ts && L.length > 1 ? `<button class="btn sm" data-send="${esc(g.key)}">Gửi đơn này</button>` : '',
          live && !ts && g.orderStatus === 'Sent' && !g.confirmedAt && !g.isLate ? `<button class="btn sm" data-cf="${esc(g.key)}">Đã xác nhận</button>` : '',
          live && !ts && ['Sent', 'PartiallyReceived'].includes(g.orderStatus) ? `<button class="btn sm" data-re="${esc(g.key)}">Hẹn lại</button>` : '',
          live && !ts && ['Sent', 'PartiallyReceived'].includes(g.orderStatus) && !g.isLate ? `<button class="btn sm danger" data-less="${esc(g.key)}">Báo giảm</button>` : '',
          live && g.isLate ? `<button class="btn sm danger" data-cls="${esc(g.key)}">Đóng đơn</button>` : ''].join(' ');
        return `<tr class="sub"><td data-label="Đơn" style="white-space:nowrap">${wait && g.decision === 'PENDING' ? ck(g.key, `Chọn ${g.supplierName || ''} giao ${dd(g.date)}`) : ''}<button class="pm-tg" data-tog="${esc(g.key)}" aria-expanded="${op}" aria-label="Mở dòng hàng">${op ? '▾' : '▸'}</button>${no ? (poView ? `<a class="lk" href="${APP.href('scm-po-detail?id=' + g.purchaseOrderId)}">${esc(no)}</a>` : esc(no)) : '<span class="muted">Đơn lập khi duyệt</span>'}${g.sentAlready && g.decision === 'PENDING' ? ' <span class="pm-t p">Đơn đã gửi NCC → báo bổ sung</span>' : ''}${g.warningCount ? ` <span class="pm-t s" title="Định lượng công thức, giá hoặc tiền bất thường">⚠ ${U.num(g.warningCount)}</span>` : ''}${g.hasDecrease ? ' <span class="pm-t x">Giảm</span>' : ''}</td>
          <td class="nw" data-label="Ngày giao">${g.orderDate && ymd(g.orderDate) !== ymd(g.date) ? `${dl(g.orderDate)}<div class="small muted">hẹn lại từ ${dd(g.date)}</div>` : dl(g.date)}</td><td data-label="Mặt hàng" class="small">${g.listLine.map(l => `${esc(l.ingredientName || '')} ${qty(l.quantity)} ${esc(l.unitName || '')}`).join(', ')}</td><td class="r" data-label="Tiền (đ)">${money(g.amount)}</td>
          <td data-label="Trạng thái">${orderState(g)}</td><td class="r pm-acts" style="white-space:nowrap">${acts}</td></tr>`
          + (op ? g.listLine.map(l => `<tr class="sub pm-ln"><td data-label="Nguyên liệu" style="padding-left:58px">${esc(l.ingredientName || '')}</td><td></td><td data-label="Số lượng" class="small">${qty(l.quantity)} ${esc(l.unitName || '')}${l.unitPrice != null ? ` · ${money(l.unitPrice)} đ/${esc(l.unitName || '')}` : ''}</td><td class="r" data-label="Tiền (đ)">${money(l.amount)}</td><td colspan="2">${l.pickBasisText ? `<div class="small muted">Căn cứ NCC: ${esc(l.pickBasisText)}</div>` : ''}${l.warning ? `<div class="pm-reason">⚠ ${esc(l.warning)}</div>` : ''}</td></tr>`).join('') : '');
      }).join('') : '');
    }).join('');
    const selAmt = sel.reduce((a, g) => a + (g.amount || 0), 0);
    box.innerHTML = `<div class="pm-head"><button class="btn sm" id="psBack">‹ ${approver ? 'Phiếu mua chờ duyệt' : 'Danh sách phiếu'}</button><h1>Phiếu mua ${esc(s.number || '')}</h1><span class="badge ${ST_COLOR[s.status] || 'gray'}">${esc(s.statusName || '')}</span><span class="small muted">Lập ${U.dt(s.createdDate)} · ${esc(s.createdByName || '')}</span><span class="grow"></span>
        ${ix >= 0 ? `<span class="pm-nav"><button class="btn sm icon" id="psP" ${ix > 0 ? '' : 'disabled'} aria-label="Phiếu trước">‹</button>${ix + 1} / ${st.order.length}<button class="btn sm icon" id="psN" ${ix < st.order.length - 1 ? '' : 'disabled'} aria-label="Phiếu sau">›</button></span>` : ''}</div>
      ${kp}${(d.listWarning || []).length ? `<div class="notice warn pm-note" style="margin:0 0 12px">${I('alert')}<div><b>${U.num(d.listWarning.length)} dòng mua bất thường – kiểm tra định lượng công thức, đơn vị và giá trước khi duyệt:</b><br>${d.listWarning.slice(0, 5).map(esc).join('<br>')}${d.listWarning.length > 5 ? `<br>… và ${U.num(d.listWarning.length - 5)} dòng khác (mở đơn có dấu ⚠)` : ''}</div></div>` : ''}${d.note ? `<div class="notice info pm-note" style="margin:0 0 12px">${I('info')}<div>${esc(d.note)}</div></div>` : ''}
      <div class="card panel dl-card"><div class="table-wrap"><table class="dt pm-dt pm-slip"><thead><tr><th>Đơn mua theo nhà cung cấp</th><th>Ngày giao</th><th>Mặt hàng</th><th class="r">Tiền (đ)</th><th>Trạng thái</th><th></th></tr></thead><tbody>${rows}</tbody></table></div>
      ${wait ? `<div class="pm-bar"><span>Đã chọn <b>${sel.length} / ${pend.length}</b> đơn · <b>${money(selAmt)} đ</b></span><span class="grow"></span><button class="btn danger" id="psRej" ${sel.length ? '' : 'disabled'}>Từ chối phần đã chọn</button><button class="btn" id="psOkSel" ${sel.length && sel.length < pend.length ? '' : 'disabled'}>Duyệt phần đã chọn</button><button class="btn primary" id="psOkAll">Duyệt tất cả</button></div>`
        : s.status === 'PENDING' ? `<div class="pm-bar"><span class="muted">${esc(d.decideBlockReason || 'Đang chờ người có quyền "Phê duyệt › Phiếu mua" duyệt.')}</span></div>` : ''}</div>`;
    const g = q => box.querySelector(q), byKey = k => G.find(y => y.key === k);
    const refresh = () => { resetLists(); Store.query('PurchaseRequest/GetSlip', { id: s.id }).then(y => { if (el.isConnected) slipDraw(el, f, y, approver); }); };
    g('#psBack').onclick = () => APP.go(back);
    if (g('#psP')) g('#psP').onclick = () => go(ix - 1); if (g('#psN')) g('#psN').onclick = () => go(ix + 1);
    box.querySelectorAll('[data-tgs]').forEach(b => b.onclick = () => { const k = b.dataset.tgs, isOpen = b.getAttribute('aria-expanded') === 'true'; st.open.delete(k); st.open.delete('X|' + k); st.open.add(isOpen ? 'X|' + k : k); slipDraw(el, f, x, approver); });
    box.querySelectorAll('[data-tog]').forEach(b => b.onclick = () => { const k = b.dataset.tog; st.open.has(k) ? st.open.delete(k) : st.open.add(k); slipDraw(el, f, x, approver); });
    box.querySelectorAll('[data-pick]').forEach(c => c.onchange = () => { c.checked ? st.sel.keys.add(c.dataset.pick) : st.sel.keys.delete(c.dataset.pick); slipDraw(el, f, x, approver); });
    box.querySelectorAll('[data-picksup]').forEach(c => c.onchange = () => { pend.filter(y => y.supplierId === c.dataset.picksup).forEach(y => c.checked ? st.sel.keys.add(y.key) : st.sel.keys.delete(y.key)); slipDraw(el, f, x, approver); });
    box.querySelectorAll('[data-sendsup]').forEach(b => b.onclick = () => sendModal(G.filter(y => y.supplierId === b.dataset.sendsup && toSend(y)), refresh));
    box.querySelectorAll('[data-send]').forEach(b => b.onclick = () => sendModal([byKey(b.dataset.send)], refresh));
    box.querySelectorAll('[data-cf]').forEach(b => b.onclick = () => { const y = byKey(b.dataset.cf); UI.confirm(`Ghi <b>${esc(y.supplierName)}</b> đã xác nhận đơn <b>${esc(y.purchaseOrderNumber)}</b> giao ${dl(y.date)}?`, () => Store.act('PurchaseOrder/MarkSupplierConfirmed', { form: { Id: y.purchaseOrderId } }).then(r => { if (r.ok) { UI.toast('Đã ghi nhà cung cấp xác nhận', 'ok'); refresh(); } }), { ok: 'Đã xác nhận' }); });
    box.querySelectorAll('[data-re]').forEach(b => b.onclick = () => rescheduleModal(byKey(b.dataset.re), refresh));
    box.querySelectorAll('[data-cls]').forEach(b => b.onclick = () => closeModal(byKey(b.dataset.cls), refresh));
    box.querySelectorAll('[data-less]').forEach(b => b.onclick = () => lessModal(byKey(b.dataset.less), refresh));
    const decide = (approve, keys, reason) => Store.act('PurchaseRequest/DecideSlip', { json: { id: s.id, approve, listGroupKey: keys || [], reason } }).then(r => {
      if (!r.ok) return;
      UI.toast(esc(r.res.responseMessage || 'Đã ghi quyết định'), 'ok');
      resetLists(); st.sel = null;
      slipDraw(el, f, { ok: true, data: r.data }, approver);
    });
    // MUA-01.2: đơn được duyệt có dòng bất thường → liệt kê dòng + lý do bắt buộc (máy chủ kiểm lại); đơn bình thường giữ nguyên số lần bấm.
    const askReason = (list, keys) => {
      const bad = list.flatMap(y => y.listReasonLine || []);
      if (!bad.length) return false;
      UI.confirm(`Duyệt <b>${U.num(list.length)}</b> đơn của phiếu <b>${esc(s.number)}</b> (${money(list.reduce((a, y) => a + (y.amount || 0), 0))} đ). Có <b>${U.num(bad.length)}</b> dòng bất thường:<span class="pm-bad">${bad.map(t => `<span>⚠ ${esc(t)}</span>`).join('')}</span>`,
        v => decide(true, keys, v), { title: 'Duyệt phiếu có dòng bất thường', size: 'md', ok: 'Vẫn duyệt', input: 'Lý do vẫn duyệt', required: true, minLength: 3, placeholder: 'vd: đã hỏi Bếp trưởng, đúng lọ nhỏ 1 suất' });
      return true;
    };
    if (g('#psOkAll')) g('#psOkAll').onclick = () => askReason(pend, null) || UI.confirm(`Duyệt toàn bộ <b>${pend.length}</b> đơn chờ duyệt của phiếu <b>${esc(s.number)}</b> (${money(pend.reduce((a, x2) => a + x2.amount, 0))} đ)?`, () => decide(true, null, null), { ok: 'Duyệt tất cả' });
    if (g('#psOkSel')) g('#psOkSel').onclick = () => askReason(sel, sel.map(x2 => x2.key)) || decide(true, sel.map(x2 => x2.key), null);
    if (g('#psRej')) g('#psRej').onclick = () => UI.confirm(`Từ chối <b>${sel.length}</b> đơn đã chọn. Phần bị từ chối hiện lại là "thiếu" ở tab Nguyên liệu để Mua hàng lập phiếu khác.`, v => decide(false, sel.map(x2 => x2.key), v), { ok: 'Từ chối', danger: true, input: 'Lý do từ chối', required: true, placeholder: 'vd: giá cao, đổi NCC khác cho đợt này' });
  }

  // ------------------------------------------------------------------ thao tác đơn mua ở chi tiết phiếu (MH-1.6)
  const idsQ = ids => ids.map(i => 'ids=' + encodeURIComponent(i)).join('&');
  const copyText = text => { try { return navigator.clipboard.writeText(text).then(() => true, () => false); } catch (_) { return Promise.resolve(false); } };
  // Gửi NCC – một đơn hoặc mọi đơn cần gửi của một NCC trong phiếu: tin nhắn (sao chép), Excel, PDF, ghi đã gửi (kênh).
  function sendModal(list, after) {
    if (!list.length) return;
    const ids = list.map(g => g.purchaseOrderId), sup = list[0].supplierName || '';
    UI.modal({ title: (list.every(g => g.sendKind === 'SUPPLEMENT') ? 'Báo bổ sung ' : 'Gửi ') + esc(sup), sub: `${list.length} đơn · ${list.map(g => esc(g.purchaseOrderNumber || '') + ' giao ' + dl(g.date)).join(' · ')}`,
      body: `<textarea class="pm-msg" id="pmMsg" readonly aria-label="Tin nhắn gửi nhà cung cấp">Đang soạn tin…</textarea>
        <div class="field mt"><label for="pmCh">Gửi qua kênh</label><select class="input" id="pmCh"><option value="ZALO">Zalo</option><option value="EMAIL">Email</option><option value="PHONE">Điện thoại</option><option value="OTHER">Khác</option></select></div>
        <div class="field mt"><label for="pmNt">Ghi chú (không bắt buộc)</label><input class="input" id="pmNt" placeholder="vd: gửi file Excel qua Zalo cá nhân anh Tâm"></div>`,
      foot: `<button class="btn" data-close>Đóng</button><button class="btn" id="pmXls">${I('down')} Excel</button><button class="btn" id="pmPdf">${I('down')} PDF</button><button class="btn" id="pmCopy">Sao chép</button><button class="btn primary" id="pmSentOk">Sao chép & ghi đã gửi</button>`,
      onMount: (m, close) => {
        const t = m.querySelector('#pmMsg');
        Store.query('PurchaseOrder/GetGroupSendText?' + idsQ(ids)).then(x => { if (t) t.value = x.ok ? x.data.text : (x.message || 'Không soạn được tin'); });
        m.querySelector('#pmXls').onclick = () => Store.download('PurchaseOrder/ExportGroup?' + idsQ(ids));
        m.querySelector('#pmPdf').onclick = () => ids.forEach(id => Store.download('PurchaseOrder/Print', { id }));
        m.querySelector('#pmCopy').onclick = () => copyText(t.value).then(ok => { if (!ok) { t.select(); try { document.execCommand('copy'); } catch (_) { } } UI.toast('Đã sao chép tin nhắn', 'ok'); });
        m.querySelector('#pmSentOk').onclick = () => {
          const ch = m.querySelector('#pmCh').value, nt = m.querySelector('#pmNt').value.trim();
          copyText(t.value).then(() => Store.act('PurchaseOrder/MarkSentGroup', { json: { listPurchaseOrderId: ids, channel: ch, note: nt } })).then(r => {
            if (!r || !r.ok) return; close(); UI.toast(esc(r.res.responseMessage || 'Đã ghi đã gửi nhà cung cấp'), 'ok'); after && after();
          });
        };
      } });
  }
  // Hẹn lại ngày giao – chỉ đổi ngày giao dự kiến của đơn, lý do bắt buộc (máy chủ ghi AuditChange + ghi chú đơn).
  function rescheduleModal(g, after) {
    UI.modal({ title: 'Hẹn lại ngày giao ' + esc(g.purchaseOrderNumber || ''), size: 'sm', sub: `${esc(g.supplierName || '')} · đang hẹn ${dl(g.orderDate || g.date)}`,
      body: `<div class="field"><label for="pmRd">Ngày giao mới <span class="req">*</span></label><input class="input" id="pmRd" type="date" min="${todayStr()}" value="${U.addDays(todayStr(), 1)}"></div>
        <div class="field mt"><label for="pmRr">Lý do <span class="req">*</span></label><input class="input" id="pmRr" placeholder="vd: NCC hẹn giao sáng mai vì xe hỏng"></div>
        <div class="small muted mt">Đơn hẹn lại được tính là hàng đang về cho ngày mới.</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="pmRok">Lưu ngày mới</button>',
      onMount: (m, close) => m.querySelector('#pmRok').onclick = () => {
        const dte = m.querySelector('#pmRd').value, why = m.querySelector('#pmRr').value.trim();
        if (!dte) return m.querySelector('#pmRd').focus();
        if (why.length < 3) { UI.toast('Ghi lý do hẹn lại (ít nhất 3 ký tự)', 'warn'); return m.querySelector('#pmRr').focus(); }
        Store.act('PurchaseOrder/Reschedule', { form: { Id: g.purchaseOrderId, ExpectedDate: dte, Reason: why } }).then(r => { if (!r.ok) return; close(); UI.toast(esc(r.res.responseMessage || 'Đã hẹn lại'), 'ok'); after && after(); });
      } });
  }
  // Đóng đơn – đã nhận một phần: đóng (phần chưa giao không nhận nữa); chưa nhận gì: hủy đơn kèm lý do.
  function closeModal(g, after) {
    const got = g.hasReceipt || g.orderStatus === 'PartiallyReceived';
    UI.confirm(`Đóng đơn <b>${esc(g.purchaseOrderNumber || '')}</b> của ${esc(g.supplierName || '')} giao ${dl(g.date)}? ${got ? 'Phần chưa giao sẽ không nhận nữa.' : 'Chưa nhận hàng nào – đơn được hủy, phần thiếu hiện lại ở tab Nguyên liệu để lập phiếu khác.'}`,
      v => Store.act(got ? 'PurchaseOrder/Close' : 'PurchaseOrder/Cancel', { form: got ? { Id: g.purchaseOrderId, Note: v } : { Id: g.purchaseOrderId, Reason: v } }).then(r => { if (r.ok) { UI.toast(esc(r.res.responseMessage || 'Đã đóng đơn'), 'ok'); after && after(); } }),
      { ok: 'Đóng đơn', danger: true, input: 'Lý do', required: true, placeholder: 'vd: NCC không giao được, đã mua nơi khác' });
  }
  // Báo giảm – NCC báo không đủ hàng (SupplierShort: phần thiếu hiện lại để lập phiếu mới) hoặc khách giảm suất / khác (DecreaseLine). Mỗi dòng nhập số mới.
  function lessModal(g, after) {
    Store.query('PurchaseOrder/GetDetail', { id: g.purchaseOrderId }).then(x => {
      if (!x.ok) { UI.toast(esc(x.message || 'Không tải được đơn mua'), 'err'); return; }
      const L = (x.data.listLine || []).filter(l => (l.quantity || 0) > 0);
      UI.modal({ title: 'Báo giảm ' + esc(g.purchaseOrderNumber || ''), sub: `${esc(g.supplierName || '')} · giao ${dl(g.date)} – sửa số ở dòng cần giảm`,
        body: L.map((l, i) => `<div class="field${i ? ' mt' : ''}"><label for="pmLq${i}">${esc(l.ingredientName || '')} – đang đặt ${qty(l.quantity)} ${esc(l.unitName || '')}</label><input class="input pm-qty" id="pmLq${i}" type="number" step="0.01" min="0" max="${l.quantity}" value="${l.quantity}"></div>`).join('')
          + `<div class="field mt"><label for="pmLw">Lý do <span class="req">*</span></label><select class="input" id="pmLw"><option value="SHORT">Nhà cung cấp báo không đủ hàng</option><option value="CUSTOMER">Khách giảm suất</option><option value="OTHER">Lý do khác</option></select></div>
          <div class="field mt"><label for="pmLn">Ghi chú</label><input class="input" id="pmLn" placeholder="vd: NCC chỉ còn 30 kg"></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn danger" id="pmLok">Lưu số mới</button>',
        onMount: (m, close) => m.querySelector('#pmLok').onclick = () => {
          const kind = m.querySelector('#pmLw').value, note = m.querySelector('#pmLn').value.trim();
          const reason = (kind === 'SHORT' ? 'Nhà cung cấp báo không đủ hàng' : kind === 'CUSTOMER' ? 'Khách giảm suất' : 'Lý do khác') + (note ? ': ' + note : '');
          const ch = L.map((l, i) => ({ l, v: parseFloat(String(m.querySelector('#pmLq' + i).value).replace(',', '.')) })).filter(c => isFinite(c.v) && c.v >= 0 && c.v < (c.l.quantity || 0) - 1e-9);
          if (!ch.length) { UI.toast('Chưa sửa số dòng nào', 'warn'); return; }
          if (kind === 'OTHER' && note.length < 3) { UI.toast('Ghi rõ lý do (ít nhất 3 ký tự)', 'warn'); m.querySelector('#pmLn').focus(); return; }
          const one = c => kind === 'SHORT' ? Store.act('PurchaseOrder/SupplierShort', { form: { PurchaseOrderLineId: c.l.id, Quantity: c.v, Reason: reason } })
            : Store.act('PurchaseOrder/DecreaseLine', { form: { Id: c.l.id, Quantity: c.v, Reason: reason } });
          ch.reduce((p, c) => p.then(n => one(c).then(r => n + (r.ok ? 1 : 0))), Promise.resolve(0)).then(n => {
            if (n) { close(); UI.toast(`Đã ghi ${n} / ${ch.length} dòng giảm`, n === ch.length ? 'ok' : 'warn'); after && after(); }
          });
        } });
    });
  }

  // ------------------------------------------------------------------ Phê duyệt › Phiếu mua (#/wf-inbox?type=scm-pm)
  const baseInbox = APP.SCREENS['wf-inbox'];
  APP.register('wf-inbox', (el, f, p) => {
    const hp = Object.assign({}, hashParams(), p || {});
    if (!Store.isLive || hp.type !== APPROVAL) return baseInbox(el, f, p);
    style();
    if (hp.pm) return slipPage(el, f, hp.pm, true);
    el.innerHTML = APP.header(Object.assign({}, f, { name: 'Phiếu mua chờ duyệt' }), `<a class="btn" href="${APP.href('wf-inbox')}">${I('approve')} Tất cả phê duyệt</a>`, { noNote: true, noSub: true })
      + `<div class="card panel dl-card dl-in ow4-card"><div id="paTool"></div><div id="paBody">${LOADING}</div></div>`;
    const tool = el.querySelector('#paTool'), body = el.querySelector('#paBody');
    loadSlips(st.aq).then(() => el.isConnected && slipsTab(el, f, tool, body, true));
  });

  // Link cũ (thẻ việc / bot / dấu trang / thông báo):
  //  Kế hoạch mua (scm-requirement, scm-purchase?tab=plan) → tab Nguyên liệu (Đăng ký suất tuần; không có quyền → Đơn hàng theo ngày → Mua hàng) – MH-1.6;
  //  Đề nghị mua (scm-pr) → Mua hàng; Đơn mua (scm-po) → Mua hàng (?id= → trang đơn); 4 mục duyệt mua cũ → Phê duyệt › Phiếu mua.
  APP.purchaseRedirect = id => {
    const hp = hashParams(), typ = hp.type || '';
    const need = week => can('crm-order-week') ? 'crm-order-week?' + (week ? 'week=' + week + '&' : '') + 'tab=nl' : can('crm-order') ? 'crm-order?date=' + Store.ctx.date + '&tab=nl' : SCREEN;
    if (id === 'scm-requirement') return need(hp.week || '');
    if (id === SCREEN && hp.tab === 'plan') return need(hp.from || '');
    if (id === 'crm-order-week' && String(hp.tab || '').toLowerCase() === 'nl' && !can(id)) return can('crm-order') ? 'crm-order?date=' + Store.ctx.date + '&tab=nl' : can(SCREEN) ? SCREEN : null;
    if (id === 'crm-order' && hp.tab === 'nl' && !can(id)) return can('crm-order-week') ? 'crm-order-week?tab=nl' : can(SCREEN) ? SCREEN : null;
    if (id === 'scm-pr') return SCREEN;
    if (id === 'scm-po') return hp.id ? 'scm-po-detail?id=' + encodeURIComponent(hp.id) : SCREEN;
    if (id === 'wf-inbox' && ['scm-pr-l1', 'scm-pr-l2', 'scm-po', 'scm-po-director', 'scm-pr'].includes(typ)) return 'wf-inbox?type=' + APPROVAL;
    return null;
  };
})();

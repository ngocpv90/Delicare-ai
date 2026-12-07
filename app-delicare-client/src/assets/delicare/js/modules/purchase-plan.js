/* UI-6.54 (D-149): màn "Kế hoạch mua" – MỘT màn (gộp Tính nhu cầu theo ngày sản xuất), giữ route / quyền scm-requirement; mockup docs/frontend-handoff/assets/purchase-plan-2/.
 * Đầu màn: ? Cách tính · Đặt phần hôm nay (N) · ⋯ (Tính lại ngay, Thời gian NCC giao hàng, Đề nghị mua, Đơn mua hàng).
 * Dải lịch tự động hôm nay (listRun: 14:00 tính + lập đề nghị · 15:00 gửi NCC · 20:00 khóa đơn · 20:15 tính lại · 20:30 bù thiếu – nhật ký job) → 4 thẻ bấm lọc + thẻ tiết kiệm thay thế.
 * Tab "Việc hôm nay" (mặc định; điện thoại chỉ tab này): Quá hạn / Phải đặt hôm nay / Đang xử lý – số lượng, ngày cần, HẠN ĐẶT, NCC (✎ đổi / chia), NGUỒN SỐ LIỆU, ước tính, Đặt ngay / Cách tính.
 * Tab "Toàn cảnh 7 ngày": ma trận nguyên liệu × ngày cần; bấm tiêu đề ngày → khung ngày sản xuất (món / suất, nguyên liệu + trạng thái, In phiếu trước sản xuất, Tính bổ sung).
 * 6 trạng thái máy chủ gộp 4 nhóm ở FE (tên chi tiết giữ trong ô / tooltip / Cách tính). Lõi tính + job giữ nguyên.
 * API: PurchasePlan/GetBoard, GetCell, Run, OrderToday, OverrideSubstitute, OverrideSplit (scope once | always); MaterialRequirement/GetByDate, ExportPreProduction, CalculateTopUp. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const SCREEN = 'scm-requirement', PRICE = 'scm-supplier-material';
  const PUR_TABLES = ['PurchaseRequest', 'PurchaseRequestLine', 'PurchaseOrder', 'PurchaseOrderLine'];
  const st = { data: null, busy: false, host: null, f: null, tab: 'today', filter: 'all', menu: false, deep: null, idx: new Map() };
  // 6 trạng thái máy chủ → 4 nhóm (D-149 c); ENOUGH (đủ tồn / hàng về) hiện nhạt, không đếm.
  const GROUP = { LATE: 'todo', DUE_TODAY: 'todo', PENDING: 'doing', APPROVED: 'doing', DRAFT: 'doing', NEED_PICK: 'doing', ORDERED: 'done', PLANNED: 'plan', ENOUGH: 'enough' };
  const GN = { todo: 'Cần làm', doing: 'Đang xử lý', done: 'Đã đặt', plan: 'Chưa tới hạn', enough: 'Đủ hàng' };
  const SRC = { CONFIRMED_ORDER: '● đơn chốt', ACCEPTED_ORDER: '◐ đơn xác nhận', FORECAST: '○ dự báo' };
  const SRC_LONG = { CONFIRMED_ORDER: 'số suất từ đơn khách đã chốt', ACCEPTED_ORDER: 'số suất từ đơn / đăng ký khách đã xác nhận – có thể đổi tới giờ chốt đơn', FORECAST: 'số suất dự báo – sẽ chính xác hơn khi khách chốt đơn' };
  const WD = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'], WDL = ['Chủ nhật', 'Thứ hai', 'Thứ ba', 'Thứ tư', 'Thứ năm', 'Thứ sáu', 'Thứ bảy'];
  const COL = ['#4F6B1F', '#2B6CB0', '#D08A3A', '#8A63C9'];
  const ymd = v => String(v || '').slice(0, 10);
  const dd = v => U.date(ymd(v)).slice(0, 5);
  const wd = v => WD[new Date(ymd(v) + 'T00:00').getDay()];
  const num = (v, d = 2) => U.num(Math.round((v || 0) * 100) / 100, d);
  const money = v => U.num(Math.round(v || 0));
  const tr = v => (v >= 1e6 ? U.num(Math.round(v / 1e5) / 10, 1) + ' tr' : money(v) + ' đ');
  const perm = () => Store.perm(SCREEN) || {};
  const isPhone = () => window.matchMedia('(max-width: 640px)').matches || document.documentElement.clientWidth < 640;
  const grp = c => GROUP[c && c.status] || 'none';
  // Tên NCC gọn cho hộp đổi / chia (bỏ loại hình doanh nghiệp) – tên đủ khi rê chuột.
  const sn = v => { const full = String(v || '').trim(); const t = full.replace(/^(công ty|cty)\s+(tnhh|cổ phần|cp)?\s*(một thành viên|mtv)?\s*/i, '').replace(/^((đầu tư|thương mại|dịch vụ|sản xuất|phát triển|xuất nhập khẩu|chế biến)\s+)+/i, '').trim(); return t || full; };

  function style() {
    if (document.getElementById('pp2Style')) return;
    const s = document.createElement('style'); s.id = 'pp2Style';
    s.textContent = `
.g-todo{--c:#C8372A;--bg:#FDECEA;--tx:#A12B1F}.g-doing{--c:#D69A12;--bg:#FFF4DA;--tx:#8A5A00}.g-done{--c:#3F8A1C;--bg:#E9F3DF;--tx:#2E6B12}.g-plan{--c:#B9C0B0;--bg:#F4F5F1;--tx:#5E6853}.g-enough{--c:#E4E9DC;--bg:#fff;--tx:#9AA391}.g-sub{--c:#4F6B1F;--bg:#EEF4E4;--tx:#3A5115}
.pp2-box{padding:0;overflow:hidden}.pp2-boxh{display:flex;justify-content:space-between;align-items:center;gap:8px;flex-wrap:wrap;padding:12px 16px;border-bottom:1px solid #EEF1E9}
.pp2-tl{display:grid;grid-template-columns:repeat(5,minmax(0,1fr))}.pp2-tl .st{display:flex;flex-direction:column;gap:4px;padding:12px 14px;border-right:1px solid #F0F3EB}.pp2-tl .st:last-child{border-right:0}
.pp2-tl .ic{width:26px;height:26px;border-radius:50%;display:inline-flex;align-items:center;justify-content:center;font-weight:700;font-size:13px;flex:none}
.pp2-tl .done .ic{background:#E9F3DF;color:#2E6B12}.pp2-tl .done .x{color:#2E6B12}.pp2-tl .error .ic{background:#FDECEA;color:#A12B1F}.pp2-tl .error .x{color:#A12B1F}
.pp2-tl .next .ic{background:#E6F0FA;color:#1E4E8C}.pp2-tl .next .x{color:#1E4E8C}.pp2-tl .wait .ic,.pp2-tl .off .ic{background:#F1F3EE;color:#9AA391}.pp2-tl .wait .x,.pp2-tl .off .x{color:#7C8673}
.pp2-tl .x{font-size:12px}.pp2-tl .h{display:flex;gap:8px;align-items:center}
.pp2-kpis{display:grid;grid-template-columns:repeat(auto-fit,minmax(200px,1fr));gap:12px;margin-bottom:16px}
.pp2-k{text-align:left;padding:14px 16px;border:1px solid #E4E9DC;border-left:4px solid var(--c,#4F6B1F);border-radius:14px;background:#fff;font:inherit;color:inherit;display:block;width:100%}
button.pp2-k{cursor:pointer}button.pp2-k:hover,.pp2-k.on{box-shadow:0 0 0 2px var(--c) inset}.pp2-k b{font-size:26px;display:block;line-height:1.25}.pp2-k .l,.pp2-k .s{font-size:12px;color:#5E6853}
.pp2-tabs{display:flex;gap:4px;border-bottom:1px solid #E4E9DC;padding:0 12px}.pp2-tabs button{padding:12px 14px;border:0;background:none;font:inherit;font-size:14px;color:#5E6853;border-bottom:2px solid transparent;cursor:pointer}
.pp2-tabs button.on{color:#3A5115;font-weight:600;border-bottom-color:#4F6B1F}
.pp2-tbl{width:100%;border-collapse:collapse}.pp2-tbl th,.pp2-tbl td{padding:9px 12px;border-bottom:1px solid #F0F3EB;text-align:left;vertical-align:middle}.pp2-tbl th{font-size:12px;color:#5E6853;font-weight:600;background:#FAFBF7;white-space:nowrap}
.pp2-tbl td.num,.pp2-tbl th.num{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}.pp2-tbl tr.grp td{background:#F7FAF1;font-weight:600;color:#3A5115;font-size:13px}
.pp2-tbl td.act{text-align:right;white-space:nowrap}.pp2-tbl td.act .btn+.btn{margin-left:6px}
.pp2-dot{width:10px;height:10px;border-radius:50%;background:var(--c);display:inline-block;flex:none;margin-right:8px;vertical-align:-1px}
.pp2-tag{font-size:11px;font-weight:600;border-radius:999px;padding:2px 8px;white-space:nowrap;background:var(--bg);color:var(--tx);display:inline-block}
.pp2-cell{width:100%;min-width:104px;min-height:48px;border:1px solid transparent;border-radius:10px;background:var(--bg);color:var(--tx);display:flex;flex-direction:column;align-items:flex-start;gap:1px;padding:5px 8px;text-align:left;font:inherit;cursor:pointer}
.pp2-cell b{font-size:14px;color:#1C2414}.pp2-cell span{font-size:11px;line-height:1.3}.pp2-cell:hover,.pp2-cell:focus-visible{border-color:var(--c);outline:none}.pp2-cell.dim{opacity:.3}
.pp2-thd{border:0;background:none;padding:0;text-align:left;font:inherit;color:inherit;cursor:pointer}.pp2-thd:hover b{text-decoration:underline}.pp2-thd small{display:block;font-weight:400;font-size:11px}
.pp2-src{font-size:11px;color:#5E6853}.pp2-sup{border:0;background:none;padding:0;color:#3A5115;font:inherit;font-size:13px;cursor:pointer;text-align:left}.pp2-sup:hover{text-decoration:underline}
.pp2-legend{display:flex;gap:10px;flex-wrap:wrap;align-items:center;padding:12px 16px;font-size:12px}.pp2-legend button{display:inline-flex;gap:6px;align-items:center;border:1px solid #E4E9DC;background:#fff;border-radius:999px;padding:4px 10px;font:inherit;cursor:pointer}
.pp2-legend button.on{border-color:var(--c)}.pp2-legend .pp2-dot{margin-right:0}
.pp2-act{position:relative;display:inline-flex}.pp2-menu{position:absolute;right:0;top:44px;z-index:30;width:250px;background:#fff;border:1px solid #DCE2D3;border-radius:12px;box-shadow:0 8px 24px rgba(28,36,20,.12);overflow:hidden}
.pp2-menu button{display:block;width:100%;text-align:left;padding:10px 14px;border:0;background:none;font:inherit;color:inherit;cursor:pointer}.pp2-menu button:hover{background:#F4F8EC}
.pp2-step{display:flex;gap:12px;margin-bottom:16px}.pp2-step>.n{width:26px;height:26px;border-radius:50%;background:#EEF4E4;color:#3A5115;font-weight:700;display:flex;align-items:center;justify-content:center;flex:none}.pp2-step>.b{flex:1;min-width:0}
.pp2-step .table-wrap{margin-top:6px}.pp2-bar{display:flex;height:22px;border-radius:8px;overflow:hidden;margin:8px 0;font-size:11px;color:#fff}.pp2-bar div{display:flex;align-items:center;padding:0 8px;white-space:nowrap;overflow:hidden}
.pp2-split{border:1px solid #B9CB9A;background:#FAFCF6;border-radius:12px;padding:12px 14px;margin-top:6px}.pp2-split td,.pp2-split th{white-space:normal}.pp2-split #ppWhy{width:100%}.pp2-split .notice b,.pp2-step .notice b{display:inline}.pp2-quick .btn{width:auto;max-width:100%;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.pp2-split input[type=number]{width:70px;height:30px;text-align:right}
.pp2-quick{display:flex;gap:6px;flex-wrap:wrap;margin-top:8px;align-items:center}.pp2-scope{display:flex;gap:16px;flex-wrap:wrap;margin-top:10px;font-size:13px}.pp2-scope label{display:inline-flex;gap:6px;align-items:center}
.pp2-help div{margin-bottom:10px;line-height:1.6}
@media(max-width:767.98px){.pp2-tl{grid-template-columns:1fr}.pp2-tl .st{border-right:0;border-bottom:1px solid #F0F3EB}.pp2-hm{display:none}}`;
    document.head.appendChild(s);
  }

  function load(force) {
    if (st.busy) return; if (st.data && !force) return draw();
    st.busy = true; if (!st.data) draw();
    Store.query('PurchasePlan/GetBoard', { Days: 7, OrganizationUnitId: Store.ctx.branch }).then(x => { st.busy = false; st.data = x; index(); draw(); deepLink(); });
  }

  function index() {
    st.idx = new Map();
    const d = (st.data && st.data.ok && st.data.data) || {};
    (d.listRow || []).forEach(r => (r.listCell || []).forEach(c => st.idx.set(r.ingredientId + '|' + ymd(c.date), { r, c })));
  }

  function all() { return [...st.idx.values()].filter(x => x.c.status && x.c.status !== 'NONE'); }

  function counts() {
    const n = { todo: 0, doing: 0, done: 0, plan: 0, amt: 0 };
    all().forEach(({ c }) => { const g = grp(c); if (g in n) n[g]++; if (g === 'todo') n.amt += c.amount || 0; });
    return n;
  }

  // ---------- đầu màn ----------
  function head(f, d) {
    const p = perm(), menu = [];
    if (p.add) menu.push(['run', `${I('reset')} Tính lại ngay`]);
    if ((Store.perm(PRICE) || {}).access) menu.push(['go:' + PRICE, '⚙ Thời gian NCC giao hàng']);
    if ((Store.perm('scm-pr') || {}).access) menu.push(['go:scm-pr', '📄 Đề nghị mua']);
    if ((Store.perm('scm-po') || {}).access) menu.push(['go:scm-po', '📦 Đơn mua hàng']);
    const act = `<button class="btn" data-a="help">? Cách tính</button>${p.add ? `<button class="btn primary" data-a="today" ${d && d.dueCount ? '' : 'disabled'}>Đặt phần hôm nay (${(d && d.dueCount) || 0})</button>` : ''}`
      + (menu.length ? `<span class="pp2-act"><button class="btn" data-a="more" aria-label="Thao tác khác" aria-expanded="${st.menu}">⋯</button>${st.menu ? `<div class="pp2-menu" role="menu">${menu.map(([k, l]) => `<button role="menuitem" data-m="${k}">${l}</button>`).join('')}</div>` : ''}</span>` : '');
    return APP.header(f, act, { noNote: true, title: 'Kế hoạch mua', sub: 'Nhu cầu nguyên liệu 7 ngày tới · hệ thống tự tính và tự đặt khi đến hạn' });
  }

  function timeline(d) {
    const IC = { done: '✓', error: '!', next: '›', wait: '', off: '–' };
    const now = new Date(), t = String(now.getHours()).padStart(2, '0') + ':' + String(now.getMinutes()).padStart(2, '0');
    const today = ymd(d.today);
    return `<section class="card pp2-box mb"><div class="pp2-boxh"><b>Hôm nay hệ thống đã làm gì</b><span class="small muted">${WDL[new Date(today + 'T00:00').getDay()]} ${dd(today)} · bây giờ ${t} · hệ thống tự chạy, anh / chị chỉ xử lý phần "Cần làm"</span></div>
      <div class="pp2-tl">${(d.listRun || []).map(r => `<div class="st ${esc(r.status)}"><div class="h"><span class="ic">${IC[r.status] || ''}</span><b>${esc(r.time || '')}</b></div><div style="font-size:13px">${esc(r.name || '')}</div><div class="x">${esc(r.summary || '')}</div></div>`).join('')}</div></section>`;
  }

  function kpis(d) {
    const n = counts(), k = d.kpi || {}, phone = isPhone();
    const K = [['todo', 'Cần làm', n.todo, `phải đặt hôm nay / quá hạn · ${tr(n.amt)}`], ['doing', 'Đang xử lý', n.doing, 'chờ duyệt / chờ gửi NCC'], ['done', 'Đã đặt', n.done, 'trong 7 ngày tới'], ['plan', 'Chưa tới hạn', n.plan, 'hệ thống tự đặt khi đến hạn']];
    const card = ([key, l, v, s]) => {
      const inner = `<div class="l">${l}</div><b>${U.num(v)}</b><div class="s">${s}</div>`;
      return phone && (key === 'done' || key === 'plan') ? `<div class="pp2-k g-${key}">${inner}</div>` : `<button class="pp2-k g-${key} ${st.filter === key ? 'on' : ''}" data-k="${key}" aria-pressed="${st.filter === key}">${inner}</button>`;
    };
    return `<div class="pp2-kpis">${K.map(card).join('')}<div class="pp2-k"><div class="l">Tiết kiệm nhờ thay thế · tháng ${esc(String(ymd(d.today)).slice(5, 7))}</div><b>${tr(k.savingMonth || 0)}</b><div class="s">${esc(k.savingNote || '')}</div></div></div>`;
  }

  // ---------- tab Việc hôm nay ----------
  function supCell(r, c, p) {
    const text = c.supplierText || (grp(c) === 'todo' ? 'chưa có NCC' : 'xem Cách tính');
    return p.edit ? `<button class="pp2-sup" data-split="${r.ingredientId}" data-d="${ymd(c.date)}" title="Đổi / chia nhà cung cấp">${esc(text)} ✎</button>` : esc(text);
  }

  function waitText(c, d) {
    if (c.status === 'PENDING') return 'chờ Trưởng mua hàng duyệt';
    if (c.status === 'APPROVED') return `chờ gửi NCC ${esc(d.sendTime || '15:00')}`;
    if (c.status === 'DRAFT') return 'nháp – chờ gửi duyệt';
    if (c.status === 'NEED_PICK') return '<a href="#/scm-pr">đề nghị đã duyệt – mở Đề nghị mua</a>';
    return esc(c.statusName || '');
  }

  function todayTab(d) {
    const p = perm(), only = st.filter === 'todo' || st.filter === 'doing' ? st.filter : null;
    const rows = all().filter(x => ['todo', 'doing'].includes(grp(x.c)) && (!only || grp(x.c) === only))
      .sort((a, b) => ymd(a.c.date).localeCompare(ymd(b.c.date)) || String(a.r.ingredientName).localeCompare(String(b.r.ingredientName), 'vi'));
    const G = [['Quá hạn đặt – đặt ngay', x => x.c.status === 'LATE', 'todo'], ['Phải đặt hôm nay', x => x.c.status === 'DUE_TODAY', 'todo'], ['Đang xử lý – chờ người khác', x => grp(x.c) === 'doing', 'doing']];
    const line = ({ r, c }) => {
      const g = grp(c);
      const due = c.status === 'LATE' ? `<span class="pp2-tag g-todo">quá hạn ${dd(c.dueDate || c.orderByDate)}</span>` : c.status === 'DUE_TODAY' ? '<span class="pp2-tag g-doing">hôm nay</span>'
        : c.dueDate || c.orderByDate ? `<span class="muted small">${dd(c.dueDate || c.orderByDate)}</span>` : '<span class="muted">–</span>';
      const tag = r.hasSubstitute ? ' <span class="pp2-tag g-sub">⇄ có thay thế</span>' : r.isSubstitute ? ' <span class="pp2-tag g-sub">⇄ dùng thay</span>' : '';
      const act = g === 'todo' ? (p.add ? `<button class="btn sm primary" data-order="${r.ingredientId}" data-d="${ymd(c.date)}">Đặt ngay</button>` : '') : `<span class="muted small" style="margin-right:6px" title="${esc(c.sub || '')}">${waitText(c, d)}</span>`;
      return `<tr><td><b>${esc(r.ingredientName || '')}</b>${tag}</td><td class="num"><b>${num(c.quantity, 1)}</b> ${esc(r.unitName || '')}</td><td>${wd(c.date)} ${dd(c.date)}</td><td>${due}</td>
        <td class="pp2-hm" style="font-size:13px">${supCell(r, c, p)}</td><td class="pp2-hm pp2-src">${SRC[c.source] || '–'}</td><td class="num">${c.amount != null ? tr(c.amount) : '–'}</td>
        <td class="act">${act}<button class="btn sm" data-cell="${r.ingredientId}" data-d="${ymd(c.date)}">Cách tính</button></td></tr>`;
    };
    const body = G.map(([t, fn, cls]) => { const g = rows.filter(fn); return g.length ? `<tr class="grp"><td colspan="8"><span class="pp2-dot g-${cls}"></span>${t} (${g.length})</td></tr>` + g.map(line).join('') : ''; }).join('');
    return `<div class="table-wrap"><table class="pp2-tbl"><thead><tr><th>Nguyên liệu</th><th class="num">Số lượng</th><th>Cần hàng</th><th>Hạn đặt</th><th class="pp2-hm">Nhà cung cấp</th><th class="pp2-hm">Nguồn số liệu</th><th class="num">Ước tính</th><th></th></tr></thead>
      <tbody>${body || '<tr><td colspan="8" class="empty">Không có việc cần làm hôm nay</td></tr>'}</tbody></table></div>`;
  }

  // ---------- tab Toàn cảnh 7 ngày ----------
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
      return g + `<tr><td style="min-width:200px"><b>${esc(r.ingredientName || '')}</b> <span class="muted small">${esc(r.unitName || '')}</span>${r.hasSubstitute || r.isSubstitute ? `<div style="font-size:11px;color:#3A5115">⇄ ${esc(r.note || '')}</div>` : ''}${r.leadTimeDays ? `<div class="muted" style="font-size:11px">NCC giao trước ${r.leadTimeDays} ngày</div>` : ''}</td>${cells}</tr>`;
    }).join('');
    const chips = ['todo', 'doing', 'done', 'plan'].map(k => `<button class="g-${k} ${st.filter === k ? 'on' : ''}" data-f="${k}" aria-pressed="${st.filter === k}"><span class="pp2-dot"></span>${GN[k]}</button>`).join('');
    return `<div class="pp2-legend">${chips}<span class="muted">· ● đơn chốt · ◐ đơn xác nhận · ○ dự báo · bấm tiêu đề ngày để xem theo ngày sản xuất</span></div>
      <div class="table-wrap"><table class="pp2-tbl"><thead><tr><th>Nguyên liệu</th>${days.map(dy => `<th><button class="pp2-thd" data-day="${ymd(dy.date)}"><b>${wd(dy.date)} ${dd(dy.date)}</b>${dy.isToday ? ' <span class="pp2-tag g-doing">hôm nay</span>' : ''}<small>ngày cần hàng ›</small></button></th>`).join('')}</tr></thead>
      <tbody>${body || `<tr><td colspan="${days.length + 1}" class="empty">Không có nhu cầu nguyên liệu trong 7 ngày</td></tr>`}</tbody></table></div>`;
  }

  function draw() {
    const host = st.host; if (!host || !host.isConnected) return;
    style();
    const x = st.data;
    if (!x) { host.innerHTML = head(st.f, null) + '<div class="card panel empty">Đang tính kế hoạch mua…</div>'; return; }
    if (!x.ok) { host.innerHTML = head(st.f, null) + `<div class="notice gap">${I('alert')}<div><b>Không tính được kế hoạch mua</b>${esc(x.message || '')}</div></div>`; return; }
    const d = x.data || {}, n = counts(), phone = isPhone();
    if (phone) st.tab = 'today';
    const warn = (d.listWarning || []).slice(0, 3).map(w => `<div class="notice warn small">${I('alert')}<div>${esc(w)}</div></div>`).join('');
    host.innerHTML = head(st.f, d) + warn + timeline(d) + kpis(d)
      + `<section class="card pp2-box"><div class="pp2-tabs" role="tablist"><button role="tab" class="${st.tab === 'today' ? 'on' : ''}" data-tab="today" aria-selected="${st.tab === 'today'}">Việc hôm nay (${n.todo + n.doing})</button>${phone ? '' : `<button role="tab" class="${st.tab === 'week' ? 'on' : ''}" data-tab="week" aria-selected="${st.tab === 'week'}">Toàn cảnh 7 ngày</button>`}</div>${st.tab === 'today' ? todayTab(d) : weekTab(d)}</section>`;
  }

  function onClick(e) {
    const t = e.target.closest('[data-a],[data-m],[data-k],[data-f],[data-tab],[data-cell],[data-split],[data-order],[data-day]');
    if (!t || !st.host.contains(t)) return;
    const d = (st.data && st.data.data) || {};
    if (t.dataset.a === 'more') { st.menu = !st.menu; draw(); return; }
    if (st.menu) st.menu = false;
    if (t.dataset.a === 'help') return help(d);
    if (t.dataset.a === 'today') return UI.confirm(`Đặt phần đến hạn hôm nay cho <b>${d.dueCount}</b> nguyên liệu? Hệ thống lập / cập nhật đề nghị mua theo ngày cần; đúng định mức tự duyệt + lập đơn mua, vượt định mức gửi Trưởng mua hàng.`,
      () => Store.act('PurchasePlan/OrderToday', { json: { organizationUnitId: Store.ctx.branch || null }, tables: PUR_TABLES }).then(after), { ok: 'Đặt phần hôm nay' });
    if (t.dataset.m) { draw(); if (t.dataset.m === 'run') return runPlan({ onlyDue: true }, 'Đã tính lại kế hoạch mua'); return APP.go(t.dataset.m.slice(3)); }
    if (t.dataset.k) { const k = t.dataset.k; st.filter = st.filter === k ? 'all' : k; if (st.filter !== 'all') st.tab = k === 'todo' || k === 'doing' ? 'today' : 'week'; return draw(); }
    if (t.dataset.f) { st.filter = st.filter === t.dataset.f ? 'all' : t.dataset.f; return draw(); }
    if (t.dataset.tab) { st.tab = t.dataset.tab; if (st.tab === 'today' && !['todo', 'doing'].includes(st.filter)) st.filter = 'all'; return draw(); }
    if (t.dataset.cell) return openCell(t.dataset.cell, t.dataset.d);
    if (t.dataset.split) return openCell(t.dataset.split, t.dataset.d, t.dataset.split);
    if (t.dataset.order) return runPlan({ onlyDue: false, ingredientId: t.dataset.order, needDate: t.dataset.d }, 'Đã đặt');
    if (t.dataset.day) return openDay(t.dataset.day);
  }

  function after(r) {
    if (!r || !r.ok) return;
    UI.toast(esc((r.res && r.res.responseMessage) || 'Đã chạy kế hoạch mua'), 'ok');
    load(true);
  }

  function runPlan(json, ok) {
    return Store.act('PurchasePlan/Run', { json: Object.assign({ organizationUnitId: Store.ctx.branch || null }, json), tables: PUR_TABLES }).then(r => { if (r.ok) { UI.toast(esc((r.res && r.res.responseMessage) || ok), 'ok'); load(true); } return r; });
  }

  // ---------- ? Cách tính ----------
  function help(d) {
    const rt = (d.runTimes || ['14:00', '20:15']), send = d.sendTime || '15:00';
    UI.modal({
      title: 'Kế hoạch mua tính thế nào?',
      body: `<div class="pp2-help">
        <div><b>1. Nhu cầu</b> = số suất (đơn chốt → đơn xác nhận → dự báo) × định mức công thức của từng món.</div>
        <div><b>2. Thay thế</b>: nếu nguyên liệu thay thế rẻ hơn trên 1 kg dùng được (đã trừ hao sơ chế), hệ thống dùng tới mức tối đa bếp trưởng cho phép trong công thức.</div>
        <div><b>3. Phải mua</b> = nhu cầu + tồn an toàn − tồn kho dùng được − đơn mua sắp về − đề nghị mua đang mở (không bao giờ mua trùng).</div>
        <div><b>4. Hạn đặt</b> = ngày cần hàng − số ngày NCC cần để giao − ngày dự phòng. Đến hạn, ${esc(rt[0])} hệ thống tự lập đề nghị; đúng định mức thì tự duyệt và ${esc(send)} tự gửi NCC.</div>
        <div><b>Đổi / chia nhà cung cấp</b>: bấm tên NCC (Việc hôm nay) hoặc mở Cách tính › ✎ Đổi / chia nhà cung cấp – chọn nhanh 1 NCC, chia đôi hoặc nhập %; chọn <i>Chỉ lần này</i> (Trưởng mua hàng duyệt) hay <i>Từ nay về sau</i> (lưu vào Bảng giá NCC).</div>
        <div><b>5. Buổi tối</b>: 20:00 khóa đơn ngày mai → ${esc(rt[1] || '20:15')} tính lại → 20:30 bù phần còn thiếu.</div>
        <div class="muted">Anh / chị chỉ cần xử lý mục <b>Cần làm</b> (quá hạn, phải đặt hôm nay) và theo dõi <b>Đang xử lý</b>.</div></div>`,
    });
  }

  // ---------- Cách tính một ô (5 bước) + đổi / chia NCC ----------
  function openCell(ing, date, editIng) {
    UI.modal({
      title: 'Đang tải…', foot: false, body: '<div class="muted">Đang tính chi tiết…</div>',
      onMount: (m, close) => Store.query('PurchasePlan/GetCell', { IngredientId: ing, NeedDate: date, OrganizationUnitId: Store.ctx.branch }).then(x => {
        if (!m.isConnected) return;
        if (!x.ok) { m.querySelector('.modal-body').innerHTML = `<div class="notice gap">${I('alert')}<div>${esc(x.message || 'Không tải được chi tiết')}</div></div>`; return; }
        renderCell(m, close, x.data || {}, ing, date, editIng);
      }),
    });
  }

  function renderCell(m, close, c, ing, date, editIng) {
    const p = perm(), s = c.substitution, hit = st.idx.get(ing + '|' + ymd(date)), bc = hit ? hit.c : {}, g = GROUP[c.status] || grp(bc);
    const due = c.orderByDate || bc.dueDate || bc.orderByDate, isDue = due && ymd(due) <= ymd((st.data && st.data.data || {}).today);
    m.querySelector('.modal-title').textContent = `${c.ingredientName || ''} · cần ${wd(date)} ${dd(date)}`;
    const hdr = m.querySelector('.modal-header > div');
    if (hdr && !hdr.querySelector('.panel-desc')) hdr.insertAdjacentHTML('beforeend', `<div class="panel-desc">${due ? `Hạn đặt <b>${dd(due)}</b> · ` : ''}${GN[g] ? `<span class="pp2-tag g-${g}" title="${esc(c.statusName || '')}">${GN[g]}</span> ` : ''}<span class="small">${esc(c.statusName || '')}</span><br><span class="small muted">${esc(c.subtitle || '')}</span></div>`);
    const edit = { i: null, pct: {}, scope: 'once', why: '' };
    const splits = c.listSplit || [];
    const step = (n, title, html) => `<div class="pp2-step"><span class="n">${n}</span><div class="b"><b>${title}</b>${html}</div></div>`;
    const s1 = `<div class="small muted">${SRC[bc.source] ? SRC[bc.source] + ' – ' + SRC_LONG[bc.source] : 'Số suất theo đơn / dự báo của ngày cần'}</div><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Món</th><th class="num">Suất</th><th>Chuẩn</th><th>Thay được</th></tr></thead><tbody>${(c.listDish || []).map(x => `<tr${x.standardOnly ? ' class="muted"' : ''}><td>${esc(x.dishName || '')}</td><td class="num">${U.num(x.portions)}</td><td>${esc(x.standardText || '')}</td><td>${x.substituteText ? esc(x.substituteText) : '<span class="muted">–</span>'}</td></tr>`).join('') || '<tr><td colspan="4" class="empty">Chưa có món dùng nguyên liệu này trong ngày (hoặc ngày đã qua)</td></tr>'}</tbody></table></div>`;
    const s2 = !s ? '' : `<div style="font-size:13px;margin-top:4px">${esc(s.reason || '')}${s.savingAmount ? ` · tiết kiệm dự kiến <b>${money(s.savingAmount)} đ</b>` : ''}${s.source === 'OVERRIDE' ? ' · <b>người mua đã sửa</b>' : ''}</div>
      <div class="small muted">${esc(s.stdIngredientName || '')}: ${s.stdUsablePrice ? money(s.stdUsablePrice) + ' đ / kg dùng được' : '–'} · ${esc(s.subIngredientName || '')}: ${s.subUsablePrice ? money(s.subUsablePrice) + ' đ / kg dùng được' : '–'}${s.savingPct != null ? ` (${s.savingPct > 0 ? 'rẻ hơn' : 'đắt hơn'} ${num(Math.abs(s.savingPct), 1)}%)` : ''} · công thức cho tối đa ${num(s.maxSharePct, 0)}%</div>
      ${p.edit ? `<div class="row-flex mt"><button class="btn sm" data-x="hold">Giữ 100% ${esc(s.stdIngredientName || 'chuẩn')}</button><button class="btn sm" data-x="ratio">Đổi tỷ lệ…</button></div>` : ''}`;
    const nets = c.listNet || [];
    const s3 = `<div class="table-wrap"><table class="table dc-table" style="max-width:${nets.length > 1 ? 640 : 440}px"><thead><tr><th></th>${nets.map(n => `<th class="num">${esc(n.ingredientName || '')}</th>`).join('')}</tr></thead><tbody>
      ${[['Cần (sau thay thế, lũy kế tới ngày)', 'required'], ['+ Tồn an toàn', 'safetyStock'], ['− Tồn kho dùng được', 'available'], ['− Đơn mua sắp về', 'incoming'], ['− Đề nghị mua đang mở', 'requested']].map(([l, f]) => `<tr><td>${l}</td>${nets.map(n => `<td class="num">${num(n[f])}</td>`).join('')}</tr>`).join('')}
      <tr><td><b>= Phải mua</b></td>${nets.map(n => `<td class="num"><b>${num(n.toBuy)} ${esc(n.unitName || '')}</b></td>`).join('')}</tr></tbody></table></div>`;
    const orders = c.listOrder || [];
    const resultText = g === 'done' ? 'Đã có đơn mua – đã gửi NCC.' : g === 'doing' ? 'Đề nghị / đơn mua đang chờ duyệt hoặc chờ gửi NCC.' : g === 'todo' ? 'Chưa đặt – bấm "Đặt ngay": đúng định mức sẽ tự duyệt và gửi NCC.'
      : g === 'plan' ? `Chưa tới hạn đặt – hệ thống tự lập đề nghị lúc ${esc(((st.data && st.data.data || {}).runTimes || ['14:00'])[0])} ngày ${due ? dd(due) : 'đến hạn'}.` : '';
    const s5 = `<div style="font-size:13px">${resultText}</div>${orders.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>NCC / đề nghị</th><th>Nội dung</th><th class="num">Thành tiền</th><th>Duyệt</th><th>Gửi NCC</th></tr></thead><tbody>${orders.map(o => `<tr><td><b>${esc(o.supplierName || o.purchaseRequestNumber || '')}</b>${o.purchaseOrderNumber ? `<span class="sub">${esc(o.purchaseOrderNumber)}</span>` : o.planned ? '<span class="sub">dự kiến</span>' : ''}</td><td>${esc(o.content || '')}</td><td class="num">${o.amount ? money(o.amount) : '–'}</td><td><span class="tag ${o.planned ? '' : 'blue'}">${esc(o.approvalText || '')}</span></td><td>${esc(o.sendText || '')}</td></tr>`).join('')}</tbody></table></div>` : ''}
      ${c.message ? `<div class="notice info small mt">${I('info') || ''}<div>${esc(c.message)}</div></div>` : ''}`;
    const paint = () => {
      let n = 1;
      const s4 = splits.map((sp, i) => `<div data-sp="${i}" class="${i ? 'mt' : ''}">${edit.i === i ? splitEdit(sp, i) : splitView(sp, i)}</div>`).join('') || '<div class="muted small">Không còn phần phải mua – đã đặt đủ (xem bước Kết quả).</div>';
      m.querySelector('.modal-body').innerHTML = step(n++, 'Nhu cầu theo công thức', s1) + (s ? step(n++, 'Nguyên liệu thay thế theo giá', s2) : '') + step(n++, 'Trừ hàng đã có', s3)
        + step(n++, 'Nhà cung cấp', s4) + step(n++, `Kết quả${orders.length ? ' – ' + orders.length + ' đề nghị / đơn mua' : ''}`, s5)
        + `<div class="row-flex mt" style="justify-content:flex-end"><button class="btn" data-close>Đóng</button>${p.add && c.canOrder && (g === 'todo' || g === 'plan') ? '<button class="btn primary" data-x="order">Đặt ngay</button>' : ''}</div>`;
    };
    const opts = sp => (sp.listOption && sp.listOption.length ? sp.listOption : (sp.listPart || []).map(x => ({ supplierId: x.supplierId, supplierName: x.supplierName, unitPrice: x.unitPrice, minQuantity: x.minQuantity, isPreferred: x.isPreferred, allocationPct: x.targetPct || null, pct: x.pct, eligible: true })));
    const bar = (L, pct) => { const on = L.filter(o => (pct[o.supplierId] || 0) > 0); return on.length ? `<div class="pp2-bar">${on.map(o => `<div style="flex:${pct[o.supplierId]};background:${COL[L.indexOf(o) % 4]}" title="${esc(o.supplierName || '')}">${esc(sn(o.supplierName))} ${num(pct[o.supplierId], 0)}%</div>`).join('')}</div>` : ''; };
    function splitView(sp, i) {
      const L = opts(sp), pct = Object.fromEntries(L.map(o => [o.supplierId, o.pct || 0])), qOf = o => ((sp.listPart || []).find(x => x.supplierId === o.supplierId) || {}).quantity || 0;
      return `<div class="spread" style="gap:8px;flex-wrap:wrap"><span class="small">${esc(sp.ingredientName || '')} · <b>${num(sp.quantity)} ${esc(sp.unitName || '')}</b>${sp.manual ? ' · <span class="pp2-tag g-doing">người mua đã sửa phần chia ngày này</span>' : ''}</span>
          <span class="row-flex">${p.edit && sp.manual ? `<button class="btn sm" data-reset="${i}">Về tỷ lệ tính</button>` : ''}${p.edit && L.length ? `<button class="btn sm" data-edit="${i}">✎ Đổi / chia nhà cung cấp</button>` : ''}</span></div>
        ${bar(L, pct)}<div class="table-wrap"><table class="table dc-table"><thead><tr><th>NCC</th><th class="num">Giá</th><th class="num">Tối thiểu</th><th class="num">Tỷ lệ</th><th class="num">Số lượng</th><th class="num">Tiền</th></tr></thead><tbody>
        ${L.map((o, k) => `<tr><td><span class="pp2-dot" style="--c:${COL[k % 4]}"></span><b title="${esc(o.supplierName || '')}">${esc(sn(o.supplierName))}</b>${o.isPreferred ? ' <span class="pp2-tag g-sub">ưu tiên</span>' : ''}${o.allocationPct == null && !o.pct ? ' <span class="muted small">có giá, chưa chia</span>' : ''}${o.eligible === false && o.reason ? `<span class="sub">${esc(o.reason)}</span>` : ''}</td>
          <td class="num">${o.unitPrice ? money(o.unitPrice) + ' đ' : '–'}</td><td class="num small">${o.minQuantity ? num(o.minQuantity) : '–'}</td><td class="num">${num(o.pct || 0, 0)} %</td><td class="num"><b>${num(qOf(o))}</b></td><td class="num">${o.unitPrice ? tr(qOf(o) * o.unitPrice) : '–'}</td></tr>`).join('') || '<tr><td colspan="6" class="empty">Chưa có NCC có giá còn hiệu lực</td></tr>'}</tbody></table></div>
        ${sp.note ? `<div class="small muted">${esc(sp.note)}</div>` : ''}${sp.lockedMessage ? `<div class="notice warn small mt">${I('alert')}<div>${esc(sp.lockedMessage)}</div></div>` : ''}
        <div class="small muted mt">Tỷ lệ cố định lấy từ Bảng giá NCC; lũy kế tháng tự bù lệch ±15 điểm.</div>`;
    }
    function splitEdit(sp, i) {
      const L = opts(sp), pct = edit.pct, tot = Math.round(L.reduce((a, o) => a + (Number(pct[o.supplierId]) || 0), 0) * 100) / 100;
      const canAlways = !!(Store.perm(PRICE) || {}).edit, locked = edit.scope === 'once' && sp.lockedMessage;
      const rows = L.map((o, k) => {
        const q = Math.round(sp.quantity * (Number(pct[o.supplierId]) || 0) / 100 * 100) / 100, low = q > 0 && o.minQuantity && q < o.minQuantity;
        return `<tr><td><span class="pp2-dot" style="--c:${COL[k % 4]}"></span><b title="${esc(o.supplierName || '')}">${esc(sn(o.supplierName))}</b>${o.isPreferred ? ' <span class="pp2-tag g-sub">ưu tiên</span>' : ''}${o.eligible === false && o.reason ? `<span class="sub">${esc(o.reason)}</span>` : ''}</td><td class="num">${o.unitPrice ? money(o.unitPrice) + ' đ' : '–'}</td>
          <td class="num small">${o.minQuantity ? 'tối thiểu ' + num(o.minQuantity) : ''}</td><td class="num"><input class="input" type="number" min="0" max="100" step="5" data-sup="${o.supplierId}" value="${Number(pct[o.supplierId]) || 0}" aria-label="Tỷ lệ ${esc(o.supplierName || '')}"> %</td>
          <td class="num"><b>${num(q)}</b> ${esc(sp.unitName || '')}${low ? '<div class="small" style="color:#A12B1F">dưới mức tối thiểu</div>' : ''}</td><td class="num">${o.unitPrice ? tr(q * o.unitPrice) : '–'}</td></tr>`;
      }).join('');
      const label = edit.scope === 'always' ? 'Lưu tỷ lệ cố định' : isDue || sp.unsentOrderText ? 'Lưu và gửi duyệt' : 'Lưu phần chia';
      const note = edit.scope === 'always' ? 'Lưu vào Bảng giá NCC (người có quyền sửa bảng giá) – áp dụng cho các lần tính sau, các đơn đã lập không đổi.'
        : locked ? esc(sp.lockedMessage)
          : 'Đề nghị có phần chia sửa tay cần <b>Trưởng mua hàng</b> duyệt.' + (sp.unsentOrderText ? ` Đơn mua <b>${esc(sp.unsentOrderText)}</b> chưa gửi NCC sẽ được hủy và lập lại.` : '') + (isDue || sp.unsentOrderText ? ' Lưu xong hệ thống lập đề nghị và gửi duyệt ngay.' : ' Hệ thống lập đề nghị khi đến hạn đặt.');
      return `<div class="pp2-split"><b>Đổi / chia nhà cung cấp · ${esc(sp.ingredientName || '')} ${num(sp.quantity)} ${esc(sp.unitName || '')} · cần ${dd(date)}</b>
        <div class="pp2-quick"><span class="muted small">Nhanh:</span>${L.slice(0, 4).map(o => `<button class="btn sm" data-one="${o.supplierId}" title="${esc(o.supplierName || '')}">Chỉ ${esc(sn(o.supplierName))}</button>`).join('')}${L.length > 1 ? `<button class="btn sm" data-half="1">Chia đôi ${esc(sn(L[0].supplierName))} / ${esc(sn(L[1].supplierName))}</button>` : ''}</div>
        ${bar(L, pct)}<div class="table-wrap"><table class="table dc-table"><thead><tr><th>NCC</th><th class="num">Giá</th><th></th><th class="num">Tỷ lệ</th><th class="num">Số lượng</th><th class="num">Tiền</th></tr></thead><tbody>${rows}</tbody></table></div>
        <div class="small" style="margin-top:6px;color:${tot === 100 ? '#2E6B12' : '#A12B1F'}">Tổng ${num(tot, 0)} %${tot === 100 ? ' ✓' : ' – phải bằng 100 %'}</div>
        <div class="pp2-scope" role="radiogroup" aria-label="Phạm vi"><label><input type="radio" name="ppScope" value="once" ${edit.scope === 'once' ? 'checked' : ''}> Chỉ lần này (ngày ${dd(date)})</label>
          <label title="${canAlways ? '' : 'Cần quyền sửa Bảng giá nhà cung cấp'}"><input type="radio" name="ppScope" value="always" ${edit.scope === 'always' ? 'checked' : ''} ${canAlways ? '' : 'disabled'}> Từ nay về sau (lưu tỷ lệ cố định vào Bảng giá NCC)${canAlways ? '' : ' <span class="muted small">– cần quyền sửa bảng giá</span>'}</label></div>
        <input class="input mt" id="ppWhy" placeholder="Lý do (bắt buộc) – vd: NCC báo thiếu hàng" value="${esc(edit.why)}" aria-label="Lý do đổi / chia nhà cung cấp">
        <div class="notice ${locked ? 'warn' : 'info'} small mt"><div>${note}</div></div>
        <div class="row-flex mt" style="justify-content:flex-end"><button class="btn sm" data-cancel="1">Hủy</button><button class="btn sm primary" data-save="${i}" ${tot === 100 && !locked ? '' : 'disabled'}>${label}</button></div></div>`;
    }
    const repaintSplit = i => { const box = m.querySelector(`[data-sp="${i}"]`); if (box) box.innerHTML = splitEdit(splits[i], i); };
    const startEdit = i => { const L = opts(splits[i]); edit.i = i; edit.pct = Object.fromEntries(L.map(o => [o.supplierId, Math.round(o.pct || 0)])); edit.scope = 'once'; edit.why = ''; paint(); };
    const reopen = () => { close(); load(true); openCell(ing, date); };
    paint();
    if (editIng && p.edit) { const i = splits.findIndex(x => x.ingredientId === editIng); if (i >= 0 || splits.length) startEdit(i >= 0 ? i : 0); }
    m.addEventListener('input', e => { if (e.target.id === 'ppWhy') edit.why = e.target.value; });
    m.addEventListener('change', e => {
      const t = e.target;
      if (t.dataset && t.dataset.sup && edit.i != null) { edit.pct[t.dataset.sup] = Math.max(0, Math.min(100, Number(t.value) || 0)); repaintSplit(edit.i); }
      if (t.name === 'ppScope' && edit.i != null) { edit.scope = t.value; repaintSplit(edit.i); }
    });
    m.addEventListener('click', e => {
      const b = e.target.closest('[data-x],[data-edit],[data-reset],[data-one],[data-half],[data-cancel],[data-save]'); if (!b) return;
      if (b.dataset.edit != null) return startEdit(+b.dataset.edit);
      if (b.dataset.cancel) { edit.i = null; return paint(); }
      if (b.dataset.one) { Object.keys(edit.pct).forEach(k => { edit.pct[k] = k === b.dataset.one ? 100 : 0; }); return repaintSplit(edit.i); }
      if (b.dataset.half) { opts(splits[edit.i]).forEach((o, k) => { edit.pct[o.supplierId] = k < 2 ? 50 : 0; }); return repaintSplit(edit.i); }
      if (b.dataset.save != null) {
        const sp = splits[+b.dataset.save], why = (edit.why || '').trim();
        if (!why) { UI.toast('Nhập lý do đổi / chia nhà cung cấp', 'warn'); const w = m.querySelector('#ppWhy'); if (w) w.focus(); return; }
        const pct = {}; Object.entries(edit.pct).forEach(([k, v]) => { if (Number(v) > 0) pct[k] = Number(v); });
        return Store.act('PurchasePlan/OverrideSplit', { json: { needDate: date, ingredientId: sp.ingredientId, pct, reason: why, scope: edit.scope }, tables: PUR_TABLES })
          .then(r => { if (r.ok) { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lưu'), 'ok'); reopen(); } });
      }
      if (b.dataset.reset != null) {
        const sp = splits[+b.dataset.reset];
        return UI.confirm(`Bỏ phần chia sửa tay của <b>${esc(sp.ingredientName || '')}</b> ngày ${dd(date)}, về tỷ lệ tính theo Bảng giá NCC?`, () => Store.act('PurchasePlan/OverrideSplit', { json: { needDate: date, ingredientId: sp.ingredientId, pct: null, scope: 'once' }, tables: PUR_TABLES })
          .then(r => { if (r.ok) { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lưu'), 'ok'); reopen(); } }), { ok: 'Về tỷ lệ tính' });
      }
      const x = b.dataset.x;
      const ov = (pctv, reason) => Store.act('PurchasePlan/OverrideSubstitute', { json: { needDate: date, stdIngredientId: s.stdIngredientId, subIngredientId: s.subIngredientId, sharePct: pctv, reason } })
        .then(r => { if (r.ok) { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lưu'), 'ok'); reopen(); } });
      if (x === 'hold') return UI.confirm(`Giữ 100% <b>${esc(s.stdIngredientName)}</b> cho ngày ${dd(date)}? Lý do được lưu vào lịch sử và ghi chú dòng đề nghị.`, v => ov(0, v), { input: 'Lý do', required: true, ok: 'Giữ chuẩn' });
      if (x === 'ratio') return UI.modal({
        title: 'Đổi tỷ lệ thay thế', size: 'sm', sub: `${esc(s.subIngredientName)} thay ${esc(s.stdIngredientName)} · ngày ${dd(date)} · công thức cho tối đa ${num(s.maxSharePct, 0)}%`,
        body: `<div class="field"><label>Tỷ lệ thay (%) <span class="req">*</span></label><input class="input" type="number" min="0" max="100" step="5" id="ppPct" value="${num(s.sharePct, 0)}"><span class="small muted">Vượt ${num(s.maxSharePct, 0)}% → đề nghị không tự duyệt</span></div><div class="field"><label>Lý do <span class="req">*</span></label><textarea class="input" rows="2" id="ppRatioWhy"></textarea></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="ppRatioSave">Lưu</button>',
        onMount: (mm, cl) => mm.querySelector('#ppRatioSave').onclick = () => { const v = Number(mm.querySelector('#ppPct').value), why = mm.querySelector('#ppRatioWhy').value.trim(); if (!(v >= 0 && v <= 100) || !why) return UI.toast('Nhập tỷ lệ 0–100 và lý do', 'warn'); cl(); ov(v, why); },
      });
      if (x === 'order') return runPlan({ onlyDue: false, ingredientId: ing, needDate: date }, 'Đã đặt').then(r => { if (r && r.ok) { close(); openCell(ing, date); } });
    });
  }

  // ---------- khung ngày sản xuất (thay tab "Tính nhu cầu theo ngày sản xuất") ----------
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
    if (q && /^\d{4}-\d{2}-\d{2}$/.test(q.date || '')) openDay(q.date);
  }

  /** Vẽ màn Kế hoạch mua vào khung <paramref name="el"/> (màn scm-requirement). params: tab=today|week, date=yyyy-mm-dd (mở khung ngày – link cũ tab "theo ngày sản xuất"). */
  APP.purchasePlan = (el, f, params) => {
    st.host = el; st.f = f;
    el.onclick = onClick;
    params = params || {};
    if (params.tab === 'week' || params.tab === 'today') st.tab = params.tab;
    if (params.date) { st.deep = { date: params.date }; if (st.data) setTimeout(deepLink, 0); }
    draw(); load(false);
  };
  APP.purchasePlanReload = () => load(true);
  document.addEventListener('click', e => { if (st.menu && st.host && st.host.isConnected && !e.target.closest('.pp2-act')) { st.menu = false; draw(); } });
  document.addEventListener('keydown', e => { if (e.key === 'Escape' && st.menu) { st.menu = false; draw(); } });
  // Đổi khổ màn (xoay điện thoại / thu cửa sổ) → vẽ lại: điện thoại chỉ tab Việc hôm nay.
  let rz = null, wasPhone = null;
  window.addEventListener('resize', () => { clearTimeout(rz); rz = setTimeout(() => { const ph = isPhone(); if (ph !== wasPhone && st.host && st.host.isConnected) draw(); wasPhone = ph; }, 200); });
})();

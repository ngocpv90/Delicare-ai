/* HHN-1 (D-203, mockup docs/frontend-handoff/assets/hao-hut-ncc bản 1): Điều hành › Hao hụt & nhà cung cấp (#/dash-waste).
 * Ba câu hỏi điều hành (D-176, D-200 – trạng thái trước, số sau, số to): tháng này mất bao nhiêu tiền vì hao hụt, ở khâu nào? · NCC nào làm mình mất tiền? · bất thường nào cần xử lý?
 * Đầu màn: chỉ số bấm được cạnh tên (khâu vượt chuẩn, bất thường, chuẩn chờ duyệt – người duyệt) · một kỳ chung ‹ Tháng › cho mọi tab · Xuất Excel (tab đang xem).
 * 6 tab trong khung (D-173 b2, ?tab=): Tổng quan (ov) · Nhà cung cấp (sup) · Nguyên liệu (ing) · Định mức vs thực xuất (iv) · Kiểm kê & hủy (loss) · Chuẩn hao hụt (std).
 * Tổng quan: kết luận to + chuỗi 5 khâu Nhận hàng · Sơ chế · Nấu · Chia & giao · Kho (tiền, %, chuẩn, lý do, so tháng trước) + cột chồng 6 tháng + Bất thường (Mở · Giao xử lý → WorkTask) + NCC cần xem lại.
 * API: WasteReport/GetOverview · GetTrend · GetSuppliers · GetDashboard (tab Nguyên liệu) · GetIssueVariance (month | khoảng ≤ 31 ngày) · GetStockLoss · Export(tab) ·
 *      WasteStandard/GetProposal · Propose · WorkTask/Create (SourceKey – HOME-1). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'dash-waste', APPROVE = 'wf-inbox?type=dash-waste-std';
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'SCB', grp: 'Điều hành', fn: 'Hao hụt theo khâu và nhà cung cấp, quy ra tiền', id: ID, name: 'Hao hụt & nhà cung cấp', types: ['DB'], table: null, rel: [], st: 'MAPPED', note: '' };
  const TABS = [['ov', 'Tổng quan'], ['sup', 'Nhà cung cấp'], ['ing', 'Nguyên liệu'], ['iv', 'Định mức vs thực xuất'], ['loss', 'Kiểm kê & hủy'], ['std', 'Chuẩn hao hụt']];
  const STAGE_COLOR = { RECEIVE: '#3B74B8', PREP: '#C0392B', COOK: '#E08A12', SERVE: '#5B8A3A', STOCK: '#8A6FB0' };
  const st = { month: null, tab: 'ov', ing: null, ivBy: 'ing', ivRange: false, ivFrom: null, ivTo: null, lossBy: 'count', wh: '', q: '', sf: '', stage: '', sel: new Set(), page: 1, size: 20, ov: null, ovKey: '' };
  const ym = d => { const x = new Date(d); return `${x.getFullYear()}-${String(x.getMonth() + 1).padStart(2, '0')}-01`; };
  const day = d => { const x = new Date(d); return `${x.getFullYear()}-${String(x.getMonth() + 1).padStart(2, '0')}-${String(x.getDate()).padStart(2, '0')}`; };
  const pct = v => (v === null || v === undefined ? '–' : U.num(v, 1) + ' %');
  const signPct = v => (v === null || v === undefined ? '–' : (v > 0 ? '+' : '') + U.num(v, 1) + ' %');
  const tr = v => { if (v === null || v === undefined) return '–'; const a = Math.abs(v); return a >= 1e9 ? U.num(v / 1e9, 2) + ' tỷ' : a >= 1e6 ? U.num(v / 1e6, 1) + ' tr' : U.num(Math.round(v)) + ' đ'; };
  const fold = s => String(s || '').normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
  const hit = (q, ...xs) => !q || xs.some(x => fold(x).includes(fold(q)));
  const LV = { BAD: ['bad', 'Vượt chuẩn', '✕'], WARN: ['warn', 'Cần chú ý', '!'], OK: ['ok', 'Đạt', '✓'], NONE: ['none', 'Chưa có số liệu', '–'] };
  const RATE = { BAD: ['Cần xem lại', 'red'], WARN: ['Theo dõi', 'orange'], OK: ['Tốt', 'green'] };
  const LOADING = '<div class="muted small hn-pad">Đang tải…</div>';
  const monthLabel = m => { const x = new Date(m); return `Tháng ${String(x.getMonth() + 1).padStart(2, '0')}/${x.getFullYear()}`; };

  function style() {
    if (document.getElementById('hnStyle')) return;
    const s = document.createElement('style'); s.id = 'hnStyle';
    s.textContent = `
.hn-pad{padding:14px 16px}.hn-fb{padding:14px 16px}
.hn-per{display:inline-flex;align-items:center;gap:6px;background:#fff;border:1px solid var(--line,#E8ECE5);border-radius:10px;padding:3px 6px;min-height:40px}.hn-per b{font-size:14px;white-space:nowrap}.hn-per .btn{min-height:32px;padding:2px 10px}
.hn-chips{display:inline-flex;gap:6px;flex-wrap:wrap;margin-left:10px;vertical-align:middle}
.hn-chip{border:0;border-radius:10px;padding:2px 10px;font-size:12.5px;font-weight:600;cursor:pointer;white-space:nowrap;background:#EEF3E4;color:var(--net-green-t,#4F6B1F)}.hn-chip.r{background:#FDECEA;color:#B42318}.hn-chip.o{background:#FFF4E5;color:#B45309}
.hn-vbig{display:flex;align-items:center;gap:14px;padding:12px 16px;border-radius:12px;margin-bottom:14px}.hn-vbig b{display:block;font-size:30px;line-height:1.15}.hn-vbig .t{font-size:14px}
.hn-vbig .vi{width:44px;height:44px;border-radius:50%;display:flex;align-items:center;justify-content:center;font-size:22px;font-weight:800;color:#fff;flex:none}
.hn-vbig.bad{background:#FDECEA;color:#B42318}.hn-vbig.bad .vi{background:#B42318}.hn-vbig.warn{background:#FFF4E5;color:#B45309}.hn-vbig.warn .vi{background:#E08A12}.hn-vbig.ok{background:#E7F5EC;color:var(--net-green-t,#1E7A3A)}.hn-vbig.ok .vi{background:var(--net-fill,#1E7A3A)}
.hn-sh{display:flex;justify-content:space-between;align-items:center;gap:6px 10px;flex-wrap:wrap;margin:4px 0 10px}.hn-sh h3{margin:0;font-size:15px}
.hn-stages{display:flex;align-items:stretch;gap:6px;margin-bottom:16px}.hn-arr{align-self:center;color:var(--net-muted,#A3AE95);font-size:18px;flex:none}
.hn-stg{flex:1;min-width:0;display:flex;flex-direction:column;gap:3px;text-align:left;border:1px solid var(--line,#E8ECE5);border-top:5px solid var(--net-fill,#1E7A3A);border-radius:12px;background:#fff;padding:10px 12px;font:inherit;color:inherit;cursor:pointer}
.hn-stg.warn{border-top-color:#E08A12;background:#FFFBF4}.hn-stg.bad{border-top-color:#B42318;background:#FFF7F6}.hn-stg.none{border-top-color:#C9CFC0}
.hn-stg .sn{font-size:13px;font-weight:700}.hn-stg b{font-size:26px;line-height:1.1}.hn-stg.bad b{color:#B42318}.hn-stg.warn b{color:#B45309}.hn-stg .sp{font-size:14px;font-weight:600}
.hn-stg .sr{font-size:12.5px;font-weight:600;color:var(--net-green-t,#1E7A3A)}.hn-stg.warn .sr{color:#B45309}.hn-stg.bad .sr{color:#B42318}.hn-stg.none .sr{color:var(--net-muted,#7A846F)}
@media (max-width:1023px){.hn-stages{display:grid;grid-template-columns:repeat(auto-fill,minmax(180px,1fr))}.hn-arr{display:none}}
@media (max-width:520px){.hn-stages{grid-template-columns:1fr 1fr}.hn-stg b{font-size:21px}.hn-vbig b{font-size:24px}}
.hn-g2{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:14px;align-items:start}.hn-g2.hn-ing{grid-template-columns:minmax(0,2fr) minmax(0,3fr)}@media (max-width:1279px){.hn-g2.hn-ing{grid-template-columns:1fr}}@media (max-width:1023px){.hn-g2{grid-template-columns:1fr}}
.hn-box{border:1px solid var(--line,#E8ECE5);border-radius:12px;padding:12px 14px;margin-bottom:14px;background:#fff}
.hn-al{display:flex;gap:10px;align-items:center;flex-wrap:wrap;border:1px solid var(--line,#E8ECE5);border-left:4px solid #E08A12;border-radius:10px;padding:8px 10px;margin-bottom:8px}.hn-al.bad{border-left-color:#B42318}
.hn-al .t{flex:1;min-width:200px}.hn-al .v{display:flex;flex-direction:column;align-items:flex-end;min-width:90px}.hn-al .v b{font-size:18px}.hn-al.bad .v b{color:#B42318}.hn-al.warn .v b{color:#B45309}
.hn-al .a{display:flex;gap:6px;flex-wrap:wrap;align-items:center}
.hn-sups{display:grid;grid-template-columns:repeat(auto-fill,minmax(260px,1fr));gap:10px}
.hn-supc{border:1px solid var(--line,#E8ECE5);border-left:4px solid #E08A12;border-radius:10px;padding:10px 12px;display:flex;flex-direction:column;gap:4px;align-items:flex-start}.hn-supc.bad{border-left-color:#B42318}.hn-supc.ok{border-left-color:var(--net-fill,#1E7A3A)}
.hn-big2{font-size:22px;font-weight:700}.hn-supc.bad .hn-big2{color:#B42318}.hn-supc.warn .hn-big2{color:#B45309}
.hn-t .r{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}.hn-t tr.cl{cursor:pointer}.hn-t tr.cl:hover td{background:#F7FAF2}.hn-t tfoot td{font-weight:600;background:#F7F9F3}
.hn-t td.l,.hn-t th.l{text-align:left}.hn-t td.hn-rs,.hn-t td.hn-rs .small{white-space:normal;min-width:180px;max-width:260px}.hn-t td.l:first-child{white-space:normal;min-width:160px;max-width:300px}.hn-ing .hn-t td.l:first-child{max-width:220px}.hn-bad{color:#B42318}.hn-warn{color:#B45309}.hn-good{color:var(--net-green-t,#1E7A3A)}
.hn-seg{display:inline-flex;border:1px solid var(--line,#E8ECE5);border-radius:8px;overflow:hidden;flex:none}.hn-seg button{border:0;border-right:1px solid var(--line,#E8ECE5);background:#fff;padding:6px 10px;font:inherit;font-size:13px;white-space:nowrap;min-height:36px;cursor:pointer}.hn-seg button:last-child{border-right:0}.hn-seg button.on{background:#EEF3E4;color:var(--net-green-t,#4F6B1F);font-weight:700}
.hn-seg i{font-style:normal;font-size:11px;font-weight:700;padding:0 6px;border-radius:9px;background:#EEF3E4;color:var(--net-green-t,#4F6B1F);margin-left:4px}
.hn-foot{font-size:12.5px;color:#66705C;padding:10px 16px 14px}
.hn-empty{padding:28px 16px;text-align:center;color:#66705C}`;
    document.head.appendChild(s);
  }

  const setUrl = () => { try { history.replaceState(history.state, '', APP.href(ID + '?tab=' + st.tab)); } catch (_) { } };
  const canTask = () => Store.perm('wf-task').add === true;
  const isApprover = () => Store.perm(APPROVE).edit === true;
  const openTask = a => a.taskNo && (a.taskStatus === 'NEW' || a.taskStatus === 'DOING');

  /** Đầu màn + khung tab. Tổng quan (GetOverview – đệm 5 phút ở máy chủ) luôn tải trước – cho chỉ số đầu màn + số trên tab. */
  APP.register(ID, (el, f) => {
    style();
    f = f || FN[ID];
    const p = APP.params || {};
    if (p.tab && TABS.some(t => t[0] === p.tab) && !st.tabOpened) { st.tab = p.tab; st.tabOpened = true; }
    if (!st.month) st.month = ym(new Date());
    const perm = Store.perm(ID);
    const now = new Date(), cur = ym(now) === st.month;
    const actions = `<span class="hn-per"><button class="btn sm" id="hnPrev" aria-label="Tháng trước">‹</button><b>${monthLabel(st.month)}</b>${cur ? `<span class="small muted">đến ${String(now.getDate()).padStart(2, '0')}/${String(now.getMonth() + 1).padStart(2, '0')}</span>` : ''}<button class="btn sm" id="hnNext" aria-label="Tháng sau" ${cur ? 'disabled' : ''}>›</button></span>`
      + (perm.exp !== false ? `<button class="btn" id="hnExp">${I('export')} Xuất Excel</button>` : '');
    el.innerHTML = APP.header(f, actions, { noNote: true, noSub: true })
      + `<div class="card panel dl-card dl-in ow4-card"><div class="tabs dl-tabs" id="hnTabs" role="tablist"></div><div id="hnBody">${LOADING}</div></div>`;
    const h1 = el.querySelector('.page-heading h1'); if (h1) h1.insertAdjacentHTML('beforeend', '<span class="hn-chips" id="hnChips"></span>');
    const shift = n => { const m = new Date(st.month); m.setMonth(m.getMonth() + n); st.month = ym(m); st.ivRange = false; st.page = 1; APP.SCREENS[ID](el, f, {}); };
    el.querySelector('#hnPrev').onclick = () => shift(-1);
    el.querySelector('#hnNext').onclick = () => shift(1);
    const exp = el.querySelector('#hnExp');
    if (exp) exp.onclick = () => Store.download('WasteReport/Export', Object.assign({ month: st.month, tab: st.tab }, st.ing ? { ingredientId: st.ing } : {})).then(x => { if (x.ok) UI.toast('Đã tải file Excel hao hụt', 'ok'); });
    const key = st.month;
    const go = () => { drawTabs(el, f); drawBody(el, f); };
    if (st.ov && st.ovKey === key) return go();
    drawTabs(el, f);
    Store.query('WasteReport/GetOverview', { month: st.month }).then(x => {
      if (!el.isConnected) return;
      st.ov = x; st.ovKey = key;
      go();
    });
  });

  const ovData = () => (st.ov && st.ov.ok && st.ov.data) || null;

  function drawTabs(el, f) {
    const tabs = el.querySelector('#hnTabs'); if (!tabs) return;
    const d = ovData();
    const open = d ? (d.listAlert || []).filter(a => !openTask(a)).length : 0;
    const cnt = { sup: d && d.supplierReviewCount, iv: d && d.ivOverCount, std: d && d.pendingStandardCount };
    const lbl = { sup: 'cần xem', iv: 'vượt', std: 'chờ duyệt' };
    tabs.innerHTML = TABS.map(t => `<a class="tab ${st.tab === t[0] ? 'active' : ''}" href="${APP.href(ID + '?tab=' + t[0])}" data-ht="${t[0]}" role="tab" aria-selected="${st.tab === t[0]}">${t[1]}${cnt[t[0]] ? ` <span class="dl-c w">${U.num(cnt[t[0]])} ${lbl[t[0]]}</span>` : ''}</a>`).join('');
    tabs.querySelectorAll('[data-ht]').forEach(b => b.onclick = e => { e.preventDefault(); st.tab = b.dataset.ht; st.q = ''; st.sf = ''; st.page = 1; setUrl(); drawTabs(el, f); drawBody(el, f); });
    const chips = el.querySelector('#hnChips');
    if (chips && d) {
      chips.innerHTML = (d.badCount ? `<button class="hn-chip r" data-hc="ov">${U.num(d.badCount)} khâu vượt chuẩn</button>` : '')
        + (open ? `<button class="hn-chip o" data-hc="alerts">${U.num(open)} bất thường</button>` : '')
        + (d.pendingStandardCount && isApprover() ? `<button class="hn-chip" data-hc="apv">${U.num(d.pendingStandardCount)} chuẩn chờ duyệt ›</button>` : '');
      chips.querySelectorAll('[data-hc]').forEach(b => b.onclick = () => {
        if (b.dataset.hc === 'apv') return APP.go(APPROVE);
        st.tab = 'ov'; setUrl(); drawTabs(el, f); drawBody(el, f);
        if (b.dataset.hc === 'alerts') setTimeout(() => { const a = el.querySelector('#hnAlerts'); if (a) a.scrollIntoView({ behavior: 'smooth', block: 'start' }); }, 50);
      });
    }
  }

  function drawBody(el, f) {
    const body = el.querySelector('#hnBody'); if (!body) return;
    if (!st.ov) { body.innerHTML = LOADING; return; }
    if (!ovData()) { body.innerHTML = `<div class="hn-pad muted">${esc(st.ov.message || 'Không tải được số liệu hao hụt')}</div>`; return; }
    const redraw = () => { drawTabs(el, f); drawBody(el, f); };
    const fn = { ov: ovTab, sup: supTab, ing: ingTab, iv: ivTab, loss: lossTab, std: stdTab }[st.tab] || ovTab;
    fn(body, redraw, el, f);
  }

  // Thanh công cụ (D-168): ô tìm trước, lọc sau; phần phải (số liệu kỳ / nút).
  const tool = (ph, extra, right) => `<div class="toolbar dl-tool ow4-tool"><div class="dl-search">${I('search')}<input class="input" id="hnQ" placeholder="${esc(ph)}" value="${esc(st.q)}" aria-label="${esc(ph)}"></div>${extra || ''}<span class="grow"></span>${right || ''}</div>`;
  const bindQ = (body, redraw) => {
    const q = body.querySelector('#hnQ'); if (!q) return;
    q.oninput = () => { clearTimeout(q._t); q._t = setTimeout(() => { st.q = q.value; st.page = 1; redraw(); setTimeout(() => { const n = document.getElementById('hnQ'); if (n) { n.focus(); n.setSelectionRange(n.value.length, n.value.length); } }, 300); }, 250); };
  };
  // Chân bảng D-177: "1–20 / n · [20▾] dòng/trang" + nút trang; ≤ 10 dòng chỉ dòng đếm (D-173 e).
  function pageRows(rows) { const pages = Math.max(1, Math.ceil(rows.length / st.size)); if (st.page > pages) st.page = pages; return rows.slice((st.page - 1) * st.size, st.page * st.size); }
  function pager(total, unit) {
    const pages = Math.max(1, Math.ceil(total / st.size)), from = total ? (st.page - 1) * st.size + 1 : 0, to = Math.min(st.page * st.size, total);
    const cnt = `<span class="dl-cnt"><b>${from}–${to}</b> / ${U.num(total)} ${esc(unit)}</span>`;
    if (total <= 10) return `<div class="pager dl-pager">${cnt}</div>`;
    const nums = Array.from({ length: pages }, (_, i) => i + 1).filter(p => p === 1 || p === pages || Math.abs(p - st.page) <= 1).map((p, i, a) => (i && p - a[i - 1] > 1 ? '<span>…</span>' : '') + `<button data-pg="${p}" class="${p === st.page ? 'active' : ''}">${p}</button>`).join('');
    return `<div class="pager dl-pager"><span class="dl-left">${cnt}<span class="dl-sep">·</span><select class="select" data-size aria-label="Số dòng mỗi trang">${[20, 50, 100].map(s => `<option ${s === st.size ? 'selected' : ''}>${s}</option>`).join('')}</select> dòng/trang</span><span class="pages"><button data-pg="${st.page - 1}" ${st.page <= 1 ? 'disabled' : ''} aria-label="Trang trước">‹</button>${nums}<button data-pg="${st.page + 1}" ${st.page >= pages ? 'disabled' : ''} aria-label="Trang sau">›</button></span></div>`;
  }
  function bindPager(body, redraw) {
    body.querySelectorAll('[data-pg]').forEach(b => b.onclick = () => { st.page = +b.dataset.pg; redraw(); });
    const s = body.querySelector('[data-size]'); if (s) s.onchange = () => { st.size = +s.value; st.page = 1; redraw(); };
  }

  // ===================================================== Tổng quan
  function ovTab(body, redraw, el, f) {
    const d = ovData(), stages = d.listStage || [];
    const v = (LV[d.status] || LV.OK)[0];
    const diff = d.prevTotalAmount != null ? d.totalAmount - d.prevTotalAmount : null;
    const toD = new Date(d.toDate), toTxt = `${String(toD.getDate()).padStart(2, '0')}/${String(toD.getMonth() + 1).padStart(2, '0')}`;
    let html = `<div class="hn-fb"><div class="hn-vbig ${v}"><span class="vi">${v === 'ok' ? '✓' : '!'}</span><div><span class="small">Hao hụt ${monthLabel(d.month).toLowerCase()}${d.isCurrent ? ` (đến ${toTxt})` : ''}</span><b>${tr(d.totalAmount)}</b>`
      + `<span class="t">${d.percentOfPurchase != null ? `${pct(d.percentOfPurchase)} giá trị nhập` : 'chưa có giá trị nhập trong tháng'}${diff !== null ? ` · ${diff > 0 ? '▲' : diff < 0 ? '▼' : '='} ${tr(Math.abs(diff))} so tháng trước` : ''}`
      + `${d.badCount ? ` · <strong>vượt chuẩn ở ${U.num(d.badCount)} khâu</strong>` : ''}${d.warnCount ? ` · ${U.num(d.warnCount)} khâu cần chú ý` : ''}${!d.badCount && !d.warnCount ? ' · mọi khâu trong chuẩn' : ''}</span></div></div>`;
    html += `<div class="hn-sh"><h3>Theo khâu – đi theo đường của hàng</h3><span class="small muted">Bấm khâu để xem chi tiết</span></div>`
      + `<div class="hn-stages">${stages.map((s, i) => {
        const lv = LV[s.status] || LV.NONE, pv = s.prevAmount != null && s.amount != null ? s.amount - s.prevAmount : null;
        return `<button class="hn-stg ${lv[0]}" data-stab="${esc(s.tab || '')}"><span class="sn">${i + 1}. ${esc(s.name)}</span><b>${s.amount != null ? tr(s.amount) : '–'}</b>`
          + `<span class="sp">${pct(s.percent)} <span class="small muted">· chuẩn ${pct(s.targetPercent)}</span></span><span class="small muted">${esc(s.description || '')}</span>`
          + `<span class="sr">${lv[2]} ${esc(s.reason || lv[1])}</span>${pv !== null ? `<span class="small muted">${pv > 0 ? '▲' : pv < 0 ? '▼' : '='} ${tr(Math.abs(pv))} so tháng trước</span>` : ''}</button>`;
      }).join('<span class="hn-arr" aria-hidden="true">→</span>')}</div>`;
    html += `<div class="hn-g2"><section class="hn-box"><div class="hn-sh"><h3>Tiền hao hụt 6 tháng</h3><span class="small muted">theo khâu${d.isCurrent ? ' · * tháng đang chạy' : ''}</span></div><div id="hnTrend">${LOADING}</div></section>`;
    const alerts = d.listAlert || [], open = alerts.filter(a => !openTask(a)), given = alerts.filter(openTask);
    html += `<section class="hn-box" id="hnAlerts"><div class="hn-sh"><h3>Bất thường cần xử lý ${open.length ? `<span class="dl-c w">${U.num(open.length)}</span>` : ''}</h3><span class="small muted">ngoài dải chuẩn ± độ lệch</span></div>`
      + (open.length ? open.slice(0, 8).map(a => alertRow(a, alerts.indexOf(a))).join('') + (open.length > 8 ? `<div class="small muted">… và ${U.num(open.length - 8)} bất thường khác (file Excel, sheet Cảnh báo)</div>` : '')
        : '<div class="hn-empty">Không có bất thường chưa giao xử lý trong tháng.</div>')
      + (given.length ? `<div class="small muted" style="margin-top:6px">Đã giao xử lý ${U.num(given.length)} việc (${given.slice(0, 3).map(a => esc(a.taskNo)).join(', ')}${given.length > 3 ? '…' : ''}) – theo dõi ở Trang chủ › Việc được giao</div>` : '')
      + '</section></div>';
    const rv = d.listSupplierReview || [];
    html += `<section class="hn-box"><div class="hn-sh"><h3>Nhà cung cấp cần xem lại</h3><button class="btn sm" data-stab="sup">Xem tất cả NCC ›</button></div>`
      + (rv.length ? `<div class="hn-sups">${rv.map(s => `<div class="hn-supc ${s.rating === 'BAD' ? 'bad' : 'warn'}"><div><b>${esc(s.supplierName || '')}</b> <span class="small muted">${esc(s.groupName || '')}</span></div><div class="hn-big2">${s.lostAmount ? tr(s.lostAmount) : '–'}<span class="small muted"> mất thêm trong tháng</span></div><div class="small muted">${esc(s.reason || '')}</div><button class="btn xs" data-sup="${esc(s.supplierId)}">Trang NCC ›</button></div>`).join('')}</div>`
        : '<div class="hn-empty">Không có nhà cung cấp cần xem lại trong tháng.</div>') + '</section>';
    if (d.noRecipeDishCount) html += `<div class="small muted">${U.num(d.noRecipeDishCount)} món chưa có công thức – không vào số khâu Nấu.</div>`;
    body.innerHTML = html + '</div>';
    body.querySelectorAll('[data-stab]').forEach(b => b.onclick = () => {
      const t = b.dataset.stab; if (!t) return;
      if (t === 'book') return APP.go('prod-book?tab=waste');
      st.tab = t; st.q = ''; st.page = 1; setUrl(); redraw();
    });
    bindSup(body);
    bindAlerts(body, alerts, redraw, el, f);
    Store.query('WasteReport/GetTrend', { month: st.month, months: 6 }).then(x => {
      const box = body.querySelector('#hnTrend'); if (!box) return;
      if (!x.ok || !x.data) { box.innerHTML = `<div class="muted small">${esc(x.message || 'Không tải được xu hướng')}</div>`; return; }
      const t = x.data, labels = t.listMonth.map((l, i) => i === t.listMonth.length - 1 && t.lastIsCurrent ? l + '*' : l);
      box.innerHTML = UI.chart({ type: 'bar', stacked: true, title: 'Tiền hao hụt theo khâu 6 tháng', labels, labelHead: 'Tháng', unit: 'đ', h: 230,
        series: t.listStage.map(s => ({ name: s.name, values: s.listValue, color: STAGE_COLOR[s.code] })),
        topText: i => ({ t: t.listTotal[i] ? UI.chartShort(t.listTotal[i]) : '' }) });
    });
  }
  function alertRow(a, i) {
    const lv = a.level === 'BAD' ? 'bad' : 'warn';
    return `<div class="hn-al ${lv}"><div class="t"><div>${UI.tag(a.stageName || '', lv === 'bad' ? 'red' : 'orange')} <b>${esc(a.ingredientName || '')}</b>${a.supplierName ? ` <span class="small muted">· ${esc(a.supplierName)}</span>` : ''}</div>`
      + `<div class="small muted">${esc(a.documentNumber || '')}${a.detail ? ' · ' + esc(a.detail) : ''} · ${U.date(a.date).slice(0, 5)}</div></div>`
      + `<div class="v"><b>${a.stage === 'COOK' ? signPct(a.value) : pct(a.value)}</b><span class="small muted">${esc(a.basis || '')}</span></div>`
      + `<div class="a"><button class="btn xs" data-alo="${i}">Mở</button>${canTask() ? `<button class="btn xs primary" data-alg="${i}">Giao xử lý</button>` : ''}</div></div>`;
  }
  function bindAlerts(body, alerts, redraw, el, f) {
    body.querySelectorAll('[data-alo]').forEach(b => b.onclick = () => {
      const a = alerts[+b.dataset.alo];
      if (a.stage === 'COOK') { st.tab = 'iv'; st.q = a.ingredientName || ''; st.page = 1; setUrl(); return redraw(); }
      if (a.stage === 'DELIVERY') return APP.go('scm-gr-detail?id=' + encodeURIComponent(a.documentId));
      if (a.stage === 'PREP') return APP.go('scm-prep?id=' + encodeURIComponent(a.documentId));
      return APP.go('scm-issue');
    });
    body.querySelectorAll('[data-alg]').forEach(b => b.onclick = () => {
      const a = alerts[+b.dataset.alg];
      if (!APP.workTaskAssign) return UI.toast('Tính năng chưa được nâng cấp. Vui lòng liên hệ quản trị viên.', 'warn');
      APP.workTaskAssign(() => { st.ov = null; APP.SCREENS[ID](el, f, {}); }, {
        title: `Xử lý hao hụt ${(a.stageName || '').toLowerCase()}: ${a.ingredientName || ''}${a.documentNumber ? ' (' + a.documentNumber + ')' : ''}`.slice(0, 500),
        description: [a.supplierName ? 'Nhà cung cấp: ' + a.supplierName : '', a.detail || '', `Hao hụt ${a.stage === 'COOK' ? signPct(a.value) : pct(a.value)} – ${a.basis || ''}`, 'Ghi rõ nguyên nhân và cách khắc phục khi báo xong.'].filter(Boolean).join('\n'),
        severity: a.level === 'BAD' ? 'HOT' : 'WARN', sourceKey: a.sourceKey, sourceRoute: '#/' + ID + '?tab=ov',
      });
    });
  }
  const bindSup = body => body.querySelectorAll('[data-sup]').forEach(b => b.onclick = e => { e.stopPropagation(); APP.go('scm-supplier-360?id=' + encodeURIComponent(b.dataset.sup) + '&tab=waste'); });

  // ===================================================== Nhà cung cấp
  function supTab(body, redraw) {
    body.innerHTML = LOADING;
    Store.query('WasteReport/GetSuppliers', { month: st.month }).then(x => {
      if (!body.isConnected || st.tab !== 'sup') return;
      if (!x.ok || !x.data) { body.innerHTML = `<div class="hn-pad muted">${esc(x.message || 'Không tải được số liệu nhà cung cấp')}</div>`; return; }
      const d = x.data, all = d.listSupplier || [];
      const rows = all.filter(s => hit(st.q, s.supplierName, s.groupName) && (!st.sf || (st.sf === '!ok' ? s.rating !== 'OK' : s.groupName === st.sf)));
      const opts = `<option value="">Mọi nhà cung cấp</option><option value="!ok" ${st.sf === '!ok' ? 'selected' : ''}>Cần xem lại / theo dõi</option>${(d.listGroup || []).map(g => `<option value="${esc(g)}" ${st.sf === g ? 'selected' : ''}>${esc(g)}</option>`).join('')}`;
      const tb = pageRows(rows).map(s => {
        const over = s.prepWastePercent != null && s.prepTargetPercent != null && s.prepWastePercent > s.prepTargetPercent;
        const rt = RATE[s.rating] || RATE.OK;
        return `<tr class="cl" data-sup="${esc(s.supplierId)}"><td class="l"><b>${esc(s.supplierName || '')}</b><div class="small muted">${esc(s.groupName || '')}</div></td>`
          + `<td class="r">${s.prepWastePercent != null ? `<b class="${over ? 'hn-bad' : ''}">${pct(s.prepWastePercent)}</b><div class="small muted">chuẩn ${pct(s.prepTargetPercent)}</div>` : `<span class="small muted">${s.preppedPurchase ? 'giao sơ chế sẵn' : 'không sơ chế'}</span>`}</td>`
          + `<td class="r ${s.shortPercent > 2 ? 'hn-bad' : ''}">${s.shortPercent != null ? pct(s.shortPercent) : '–'}${s.shortCount ? `<div class="small muted">${U.num(s.shortCount)} lần</div>` : ''}</td>`
          + `<td class="r">${s.openIssueCount ? UI.tag(U.num(s.openIssueCount), 'orange') : '0'}</td><td class="r">${s.onTimePct != null ? pct(s.onTimePct) : '–'}</td>`
          + `<td class="r">${s.lostAmount ? `<b>${tr(s.lostAmount)}</b>` : '–'}</td><td class="l hn-rs">${UI.tag(rt[0], rt[1])}${s.reason ? `<div class="small muted">${esc(s.reason)}</div>` : ''}</td></tr>`;
      }).join('');
      body.innerHTML = tool('Tìm nhà cung cấp', `<select class="select dl-dd" id="hnSf" aria-label="Lọc nhà cung cấp">${opts}</select>`)
        + (rows.length ? `<div class="table-wrap"><table class="table dc-table hn-t"><thead><tr><th class="l">Nhà cung cấp</th><th class="r">Hao hụt sơ chế</th><th class="r">Giao thiếu</th><th class="r">Sự cố chưa xong</th><th class="r">Giao đúng hạn</th><th class="r">Tiền mất thêm</th><th class="l">Đánh giá</th></tr></thead><tbody>${tb}</tbody></table></div>`
          : `<div class="hn-empty">${all.length ? 'Không có nhà cung cấp khớp bộ lọc.' : 'Chưa có phiếu nhập / phiếu sơ chế theo nhà cung cấp trong tháng.'}</div>`)
        + pager(rows.length, 'nhà cung cấp')
        + '<div class="hn-foot">Tiền mất thêm = phần hao hụt sơ chế vượt chuẩn × giá mua + tiền giao thiếu so phiếu giao (chưa trừ phần NCC đã bù). Sự cố chưa xong = sự cố NCC Mới / Đang xử lý. Bấm dòng → trang nhà cung cấp, tab Hao hụt.</div>';
      bindQ(body, redraw); bindPager(body, redraw); bindSup(body);
      body.querySelector('#hnSf').onchange = e => { st.sf = e.target.value; st.page = 1; redraw(); };
    });
  }

  // ===================================================== Nguyên liệu (chuyển từ Tổng quan cũ – D-203 e)
  function ingTab(body, redraw) {
    body.innerHTML = LOADING;
    Store.query('WasteReport/GetDashboard', Object.assign({ month: st.month }, st.ing ? { ingredientId: st.ing } : {})).then(x => {
      if (!body.isConnected || st.tab !== 'ing') return;
      if (!x.ok || !x.data) { body.innerHTML = `<div class="hn-pad muted">${esc(x.message || 'Không tải được số liệu nguyên liệu')}</div>`; return; }
      const d = x.data, ings = d.listIngredient || [];
      if (d.ingredientId) st.ing = d.ingredientId;
      const shown = ings.filter(i => hit(st.q, i.name) || i.id === d.ingredientId);
      const sel = `<select class="select dl-dd" id="hnIng" aria-label="Nguyên liệu" style="max-width:260px">${shown.map(i => `<option value="${esc(i.id)}" ${i.id === d.ingredientId ? 'selected' : ''}>${esc(i.name || '')}</option>`).join('')}</select>`;
      const series = (d.listSeries || []).map(s => ({ name: s.name || 'NCC', values: s.listValue }));
      if (d.overall) series.push({ name: 'Bình quân chung', values: d.overall.listValue, dashed: true, color: '#9AA58C' });
      const chart = d.ingredientId ? UI.chart({ type: 'line', title: (d.ingredientName || '') + ' – hao hụt sơ chế theo NCC', labels: d.listMonth, series, labelHead: 'Tháng', pct: true, h: 230,
        target: d.standardPercent != null ? { v: d.standardPercent, label: 'Chuẩn đã duyệt', color: '#F07825' } : undefined }) : '<div class="hn-empty">Chưa có phiếu sơ chế đã nhập kho trong 6 tháng.</div>';
      const sup = (d.listSupplier || []).filter(r => r.ingredientId === d.ingredientId);
      const best = sup.filter(r => r.realPrice != null).reduce((a, r) => (a == null || r.realPrice < a ? r.realPrice : a), null);
      const rows = sup.map(r => {
        const tags = (r.isPreppedPurchase ? ' ' + UI.tag('giao sơ chế sẵn', 'blue') : '') + (r.isBest ? ' ' + UI.tag('rẻ nhất thực', 'green') : '') + (r.fewSamples ? ' ' + UI.tag('ít mẫu', 'gray') : '');
        const more = best && r.realPrice != null && r.realPrice > best ? `<div class="small muted">+${U.num((r.realPrice / best - 1) * 100, 1)} %</div>` : '';
        return `<tr><td class="l"><b>${esc(r.supplierName || '')}</b>${tags}</td><td class="r">${U.num(r.purchasePrice, 0)}</td><td class="r">${pct(r.wastePercent)}</td><td class="r"><b class="${r.isBest ? 'hn-good' : ''}">${U.num(r.realPrice, 0)}</b>${more}</td><td class="r">${U.num(r.sampleCount)}</td></tr>`;
      }).join('');
      const canBuy = Store.perm('scm-purchase').access !== false && Store.perm(ID).add === true;
      body.innerHTML = tool('Tìm nguyên liệu', sel, d.bandBasis ? `<span class="small muted">Dải bình thường hiện tại ${pct(d.bandLow)} – ${pct(d.bandHigh)}</span>` : '')
        + `<div class="hn-fb"><div class="hn-g2 hn-ing"><section><div class="hn-sh"><h3>${esc(d.ingredientName || 'Nguyên liệu')} – hao hụt sơ chế theo NCC, 6 tháng</h3></div>${chart}</section>`
        + `<section><div class="hn-sh"><h3>So NCC theo giá thực sau sơ chế</h3><span class="small muted">${monthLabel(d.month)}</span></div>`
        + (sup.length ? `<div class="table-wrap"><table class="table dc-table hn-t"><thead><tr><th class="l">Nhà cung cấp</th><th class="r">Giá mua</th><th class="r">Hao hụt</th><th class="r">Giá thực</th><th class="r">Số phiếu</th></tr></thead><tbody>${rows}</tbody></table></div>`
          : '<div class="hn-empty">Chưa có phiếu sơ chế của nguyên liệu này trong tháng.</div>')
        + `<div class="small muted" style="margin-top:6px">Giá thực = giá mua ÷ (1 − hao hụt), đ / ${esc((sup[0] && sup[0].unitName) || 'kg')} sau sơ chế. Chỉ phiếu một NCC hoặc đo đối chứng${d.mixedOrderCount ? ` (${U.num(d.mixedOrderCount)} phiếu gộp nhiều NCC không dùng để so)` : ''}.</div>`
        + (canBuy && sup.length > 1 ? `<div style="margin-top:8px"><button class="btn sm primary" id="hnBuy">Đặt NCC ưu tiên…</button></div>` : '')
        + '</section></div></div>';
      bindQ(body, redraw);
      const s = body.querySelector('#hnIng'); if (s) s.onchange = () => { st.ing = s.value; redraw(); };
      const b = body.querySelector('#hnBuy'); if (b) b.onclick = () => APP.go('crm-order-week?tab=nl'); // MH-1.6: kế hoạch mua → tab Nguyên liệu
    });
  }

  // ===================================================== Định mức vs thực xuất (SCB-4.3 + tiền chênh – D-203 f)
  function ivTab(body, redraw) {
    body.innerHTML = LOADING;
    const q = st.ivRange && st.ivFrom && st.ivTo ? { fromDate: st.ivFrom, toDate: st.ivTo } : { month: st.month };
    Store.query('WasteReport/GetIssueVariance', q).then(x => {
      if (!body.isConnected || st.tab !== 'iv') return;
      if (!x.ok || !x.data) { body.innerHTML = `<div class="hn-pad muted">${esc(x.message || 'Không tải được số liệu định mức')}</div>`; return; }
      const d = x.data, byIng = st.ivBy === 'ing', list = (byIng ? d.listIngredient : d.listDish) || [];
      if (!st.ivRange) { st.ivFrom = day(d.fromDate); st.ivTo = day(d.toDate); }
      // Tiền xuất vượt nhiều nhất lên đầu (câu hỏi điều hành: mất tiền ở đâu); dòng không quy được tiền theo % chênh.
      const rows = list.filter(r => hit(st.q, r.ingredientName, r.dishName)).sort((x, y) => ((y.varianceValue ?? -1e15) - (x.varianceValue ?? -1e15)) || ((y.variancePercent ?? -1e9) - (x.variancePercent ?? -1e9)));
      const over = rows.filter(r => r.varianceValue > 0).reduce((a, r) => a + r.varianceValue, 0);
      const cell = r => r.unitMismatch ? '<span class="small muted" title="Đơn vị công thức khác đơn vị kho">khác đơn vị</span>'
        : `<b class="${r.variancePercent > 5 ? 'hn-bad' : r.variancePercent < -5 ? 'hn-warn' : ''}">${signPct(r.variancePercent)}</b><div class="small muted">${r.varianceQuantity > 0 ? '+' : ''}${U.num(r.varianceQuantity, 2)}</div>`;
      const tb = pageRows(rows).map(r => `<tr class="cl" data-ivr="1"><td class="l"><b>${esc((byIng ? r.ingredientName : r.dishName) || '')}</b>${byIng ? '' : `<div class="small muted">${esc(r.ingredientName || '')}</div>`}</td>`
        + `<td class="r">${U.num(r.requiredQuantity, 2)} ${esc(r.unitName || '')}</td><td class="r">${U.num(r.actualQuantity, 2)} ${esc(r.unitName || '')}${r.leftoverQuantity ? `<div class="small muted" title="Thành phẩm dư nhận vào kho bảo quản, quy về nguyên liệu = kg chín ÷ hệ số chín">đã trừ dư ${U.num(r.leftoverQuantity, 2)}</div>` : ''}</td>`
        + `<td class="r">${cell(r)}</td><td class="r">${r.varianceValue == null ? '–' : r.varianceValue > 0 ? `<b>${tr(r.varianceValue)}</b>` : tr(r.varianceValue)}</td><td class="r">${U.num(r.batchCount)}</td></tr>`).join('');
      const range = st.ivRange ? `<input type="date" class="input" id="ivFrom" value="${esc(st.ivFrom)}" aria-label="Từ ngày" style="max-width:150px"><input type="date" class="input" id="ivTo" value="${esc(st.ivTo)}" aria-label="Đến ngày" style="max-width:150px"><button class="btn sm" id="ivMonth">Theo tháng</button>`
        : `<button class="btn sm" id="ivRange" title="Xem khoảng ngày tối đa 31 ngày">Khoảng ngày</button>`;
      body.innerHTML = tool('Tìm nguyên liệu / món', `<span class="hn-seg"><button class="${byIng ? 'on' : ''}" data-ivb="ing">Theo nguyên liệu</button><button class="${byIng ? '' : 'on'}" data-ivb="dish">Theo món</button></span>${range}`,
        `<span class="small muted">${U.date(d.fromDate)} – ${U.date(d.toDate)} · ${U.num(d.batchCount)} mẻ</span>`)
        + (rows.length ? `<div class="table-wrap"><table class="table dc-table hn-t"><thead><tr><th class="l">${byIng ? 'Nguyên liệu' : 'Món · nguyên liệu'}</th><th class="r">Định mức</th><th class="r">Thực xuất</th><th class="r">Chênh</th><th class="r">Tiền chênh</th><th class="r">Số mẻ</th></tr></thead><tbody>${tb}</tbody>`
          + `<tfoot><tr><td class="l">Tổng tiền xuất vượt định mức</td><td></td><td></td><td></td><td class="r">${tr(over)}</td><td></td></tr></tfoot></table></div>`
          : `<div class="hn-empty">${list.length ? 'Không có dòng khớp ô tìm.' : 'Chưa có mẻ sản xuất trong kỳ.'}</div>`)
        + pager(rows.length, 'dòng')
        + `<div class="hn-foot">Định mức = công thức × suất kế hoạch của mẻ (gồm % hao hụt công thức). Thực = phiếu xuất đã ghi sổ + cấp từ kho bảo quản − trả lại − thành phẩm dư quy đổi. Tiền chênh = chênh × giá vốn bình quân đã xuất trong kỳ.${d.noRecipeDishCount ? ` ${U.num(d.noRecipeDishCount)} món chưa có công thức – không vào số.` : ''} Hao hụt suất (khâu Chia & giao) xem ở Sổ sản xuất › Hao hụt suất. Bấm dòng → Sổ sản xuất › Mẻ.</div>`;
      bindQ(body, redraw); bindPager(body, redraw);
      body.querySelectorAll('[data-ivb]').forEach(b => b.onclick = () => { st.ivBy = b.dataset.ivb; st.page = 1; redraw(); });
      body.querySelectorAll('[data-ivr]').forEach(r => r.onclick = () => APP.go('prod-book?tab=batch'));
      const rg = body.querySelector('#ivRange'); if (rg) rg.onclick = () => { st.ivRange = true; redraw(); };
      const mo = body.querySelector('#ivMonth'); if (mo) mo.onclick = () => { st.ivRange = false; redraw(); };
      const set = () => {
        const a = body.querySelector('#ivFrom').value, b = body.querySelector('#ivTo').value;
        if (a && b && (new Date(b) - new Date(a)) / 864e5 > 30) return UI.toast('Khoảng ngày tối đa 31 ngày', 'warn');
        st.ivFrom = a; st.ivTo = b; redraw();
      };
      ['#ivFrom', '#ivTo'].forEach(s => { const i = body.querySelector(s); if (i) i.onchange = set; });
    });
  }

  // ===================================================== Kiểm kê & hủy (D-203 g)
  function lossTab(body, redraw) {
    body.innerHTML = LOADING;
    Store.query('WasteReport/GetStockLoss', { month: st.month }).then(x => {
      if (!body.isConnected || st.tab !== 'loss') return;
      if (!x.ok || !x.data) { body.innerHTML = `<div class="hn-pad muted">${esc(x.message || 'Không tải được số liệu kiểm kê')}</div>`; return; }
      const d = x.data, c = st.lossBy === 'count';
      const src = c ? (d.listTopItem || []) : (d.listDisposal || []);
      const whs = [...new Set([...(d.listTopItem || []), ...(d.listDisposal || [])].map(r => r.warehouseName).filter(Boolean))].sort();
      const rows = src.filter(r => (!st.wh || r.warehouseName === st.wh) && hit(st.q, r.name, r.group));
      const tb = pageRows(rows).map(r => c
        ? `<tr class="cl" data-lr="scm-stockcount"><td class="l"><b>${esc(r.name || '')}</b><div class="small muted">${esc(r.group || '')}</div></td><td class="l">${esc(r.warehouseName || '')}</td><td class="r">${U.num(r.quantity, 2)} ${esc(r.unitName || '')}</td><td class="r"><b class="${r.value < 0 ? 'hn-bad' : ''}">${U.num(r.value, 0)}</b></td></tr>`
        : `<tr class="cl" data-lr="scm-disposal"><td class="l"><b>${esc(r.name || '')}</b></td><td class="l">${esc(r.warehouseName || '')}</td><td class="r">${U.num(r.quantity, 2)} ${esc(r.unitName || '')}</td><td class="r"><b>${U.num(r.value, 0)}</b></td><td class="r">${U.num(r.count)}</td></tr>`).join('');
      body.innerHTML = tool('Tìm mặt hàng', `<span class="hn-seg"><button class="${c ? 'on' : ''}" data-lb="count">Kiểm kê thiếu<i>${tr(Math.abs(d.countShortValue || 0))}</i></button><button class="${c ? '' : 'on'}" data-lb="dis">Hủy hàng<i>${tr(d.disposalValue)}</i></button></span>`
        + `<select class="select dl-dd" id="hnWh" aria-label="Kho"><option value="">Mọi kho</option>${whs.map(w => `<option ${st.wh === w ? 'selected' : ''}>${esc(w)}</option>`).join('')}</select>`,
        c ? `<span class="small muted">${U.num(d.stockCountCount)} phiếu kiểm kê đã ghi sổ</span>` : '')
        + (rows.length ? `<div class="table-wrap"><table class="table dc-table hn-t"><thead><tr><th class="l">Mặt hàng</th><th class="l">Kho</th><th class="r">${c ? 'Chênh số lượng' : 'Số lượng'}</th><th class="r">${c ? 'Chênh lệch (đ)' : 'Giá trị (đ)'}</th>${c ? '' : '<th class="r">Số lần</th>'}</tr></thead><tbody>${tb}</tbody></table></div>`
          : `<div class="hn-empty">${src.length ? 'Không có dòng khớp bộ lọc.' : c ? 'Chưa có phiếu kiểm kê đã ghi sổ có chênh lệch trong tháng.' : 'Không có hàng hủy trong tháng.'}</div>`)
        + pager(rows.length, 'dòng')
        + '<div class="hn-foot">Kiểm kê: phiếu đã ghi sổ trong tháng (âm = thiếu; khâu Kho chỉ tính phần thiếu). Hủy hàng: bút toán hủy theo giá vốn. Bấm dòng → Chứng từ kho.</div>';
      bindQ(body, redraw); bindPager(body, redraw);
      body.querySelectorAll('[data-lb]').forEach(b => b.onclick = () => { st.lossBy = b.dataset.lb; st.page = 1; redraw(); });
      body.querySelector('#hnWh').onchange = e => { st.wh = e.target.value; st.page = 1; redraw(); };
      body.querySelectorAll('[data-lr]').forEach(r => r.onclick = () => APP.go(r.dataset.lr));
    });
  }

  // ===================================================== Chuẩn hao hụt (SCB-4.2 – giữ cách làm, đưa về khuôn – D-203 h)
  function stdTab(body, redraw) {
    body.innerHTML = LOADING;
    const perm = Store.perm(ID);
    Store.query('WasteStandard/GetProposal', st.stage ? { stage: st.stage } : {}).then(x => {
      if (!body.isConnected || st.tab !== 'std') return;
      if (!x.ok || !x.data) { body.innerHTML = `<div class="hn-pad muted">${esc(x.message || 'Không tải được số liệu chuẩn hao hụt')}</div>`; return; }
      const d = x.data, all = d.listRow || [], canAdd = perm.add === true;
      const keyOf = r => [r.ingredientId, r.supplierId || '', r.stageCode].join('|');
      const pickable = r => canAdd && r.eligible && !r.pending;
      [...st.sel].forEach(k => { if (!all.some(r => keyOf(r) === k && pickable(r))) st.sel.delete(k); });
      const rows = all.filter(r => hit(st.q, r.ingredientName, r.supplierName)).sort((x, y) => (+!!y.pending - +!!x.pending) || (+!!y.eligible - +!!x.eligible) || (y.sampleCount - x.sampleCount)); // chờ duyệt, đủ phiếu lên đầu
      const chips = [['', 'Tất cả'], ['PREP', 'Sơ chế'], ['DELIVERY', 'Giao']].map(c => `<button class="${st.stage === c[0] ? 'on' : ''}" data-stg="${c[0]}">${c[1]}</button>`).join('');
      const right = canAdd ? `<button class="btn sm primary" id="wsPropose" ${st.sel.size ? '' : 'disabled'}>Gửi đề xuất${st.sel.size ? ` (${st.sel.size})` : ''}</button>`
        : isApprover() ? `<button class="btn sm" id="wsApv">Duyệt ở Phê duyệt ›</button>` : '';
      const tb = pageRows(rows).map(r => {
        const i = all.indexOf(r), k = keyOf(r);
        const status = r.pending ? UI.tag('Chờ duyệt', 'orange') : r.eligible ? UI.tag('Đủ phiếu', 'green') : `<span class="small muted" title="Cần ít nhất ${d.minSamples} phiếu đo">ít phiếu</span>`;
        return `<tr>${canAdd ? `<td>${pickable(r) ? `<input type="checkbox" data-pk="${esc(k)}" ${st.sel.has(k) ? 'checked' : ''} aria-label="Chọn dòng">` : ''}</td>` : ''}`
          + `<td class="l"><b>${esc(r.ingredientName || '')}</b><div class="small muted">${r.supplierId ? esc(r.supplierName || '') : 'Chung mọi NCC'}</div></td><td class="l">${esc(r.stageName || '')}</td>`
          + `<td class="r">${U.num(r.sampleCount)}</td><td class="r">${pct(r.medianPercent)} <span class="small muted">± ${U.num(r.madPercent, 1)}</span></td>`
          + `<td class="r">${r.currentPercent != null ? `<b>${pct(r.currentPercent)}</b><div class="small muted">từ ${U.date(r.currentFrom)}</div>` : '<span class="small muted">chưa có</span>'}</td>`
          + (canAdd ? `<td class="r">${pickable(r) ? `<input class="input num" style="width:84px" type="number" min="0" max="99.99" step="0.1" data-pv="${i}" value="${r.suggestedPercent != null ? Math.round(r.suggestedPercent * 10) / 10 : ''}" aria-label="Chuẩn đề xuất (%)">` : pct(r.suggestedPercent)}</td>` : '')
          + `<td class="l">${r.bandLow != null ? `<span class="small">${U.num(r.bandLow, 1)} – ${U.num(r.bandHigh, 1)} %</span><br>` : ''}${status}</td></tr>`;
      }).join('');
      body.innerHTML = tool('Tìm nguyên liệu / NCC', `<span class="hn-seg">${chips}</span>`, right)
        + (rows.length ? `<div class="table-wrap"><table class="table dc-table hn-t"><thead><tr>${canAdd ? '<th><input type="checkbox" id="wsAll" aria-label="Chọn tất cả dòng đủ phiếu"></th>' : ''}<th class="l">Nguyên liệu · NCC</th><th class="l">Khâu</th><th class="r">Số phiếu</th><th class="r">Trung vị ± lệch</th><th class="r">Chuẩn hiện tại</th>${canAdd ? '<th class="r">Đề xuất</th>' : ''}<th class="l">Dải bình thường · trạng thái</th></tr></thead><tbody>${tb}</tbody></table></div>`
          : '<div class="hn-empty">Chưa có phiếu sơ chế / phiếu giao có số đo trong kỳ.</div>')
        + pager(rows.length, 'khóa')
        + `<div class="hn-foot">Đề xuất = trung vị số đo ${U.num((new Date(d.toDate) - new Date(d.fromDate)) / 864e5 + 1)} ngày; dải bình thường = chuẩn ± ${U.num(d.alertK, 0)} × độ lệch trung vị. Mua hàng gửi đề xuất → CEO / COO duyệt ở Phê duyệt › Chuẩn hao hụt mới áp dụng.</div>`;
      bindQ(body, redraw); bindPager(body, redraw);
      body.querySelectorAll('[data-stg]').forEach(b => b.onclick = () => { st.stage = b.dataset.stg; st.page = 1; redraw(); });
      const apv = body.querySelector('#wsApv'); if (apv) apv.onclick = () => APP.go(APPROVE);
      const btn = body.querySelector('#wsPropose');
      const sync = () => { if (btn) { btn.disabled = !st.sel.size; btn.textContent = 'Gửi đề xuất' + (st.sel.size ? ` (${st.sel.size})` : ''); } };
      body.querySelectorAll('[data-pk]').forEach(c => c.onchange = () => { if (c.checked) st.sel.add(c.dataset.pk); else st.sel.delete(c.dataset.pk); sync(); });
      const allBox = body.querySelector('#wsAll');
      if (allBox) allBox.onchange = () => { body.querySelectorAll('[data-pk]').forEach(c => { c.checked = allBox.checked; if (allBox.checked) st.sel.add(c.dataset.pk); else st.sel.delete(c.dataset.pk); }); sync(); };
      if (btn) btn.onclick = () => propose(body, all, keyOf, redraw);
    });
  }
  function propose(body, rows, keyOf, redraw) {
    const lines = [];
    let bad = null;
    rows.forEach((r, i) => {
      if (!st.sel.has(keyOf(r))) return;
      const inp = body.querySelector(`[data-pv="${i}"]`), v = inp ? parseFloat(inp.value) : (r.suggestedPercent != null ? Math.round(r.suggestedPercent * 10) / 10 : NaN);
      if (!(v >= 0 && v < 100)) bad = r.ingredientName;
      lines.push({ ingredientId: r.ingredientId, supplierId: r.supplierId || null, stageCode: r.stageCode, standardPercent: v, _r: r });
    });
    if (bad) { UI.toast('Nhập chuẩn từ 0 đến dưới 100 % cho ' + esc(bad || ''), 'err'); return; }
    UI.modal({
      title: 'Gửi đề xuất chuẩn hao hụt', sub: `${lines.length} dòng – lãnh đạo duyệt ở Phê duyệt › Chuẩn hao hụt`, size: 'md',
      body: `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Nguyên liệu · NCC</th><th>Khâu</th><th class="num">Hiện tại</th><th class="num">Đề xuất</th></tr></thead><tbody>${lines.map(l => `<tr><td>${esc(l._r.ingredientName || '')}<div class="small muted">${l._r.supplierId ? esc(l._r.supplierName || '') : 'Chung mọi NCC'}</div></td><td>${esc(l._r.stageName || '')}</td><td class="num">${pct(l._r.currentPercent)}</td><td class="num"><b>${pct(l.standardPercent)}</b></td></tr>`).join('')}</tbody></table></div>`
        + `<div class="grid2 mt"><div class="field"><label>Ngày áp dụng <span class="req">*</span></label><input type="date" class="input" id="wsEff" value="${day(new Date())}" min="${day(new Date())}"></div><div class="field"><label>Ghi chú</label><input class="input" id="wsNote" maxlength="400" placeholder="Lý do / căn cứ"></div></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="wsSend">Gửi đề xuất</button>',
      onMount: (m, close) => m.querySelector('#wsSend').onclick = () => {
        const eff = m.querySelector('#wsEff').value;
        if (!eff) { UI.toast('Chọn ngày áp dụng', 'err'); return; }
        Store.act('WasteStandard/Propose', { json: { effectiveFrom: eff, note: m.querySelector('#wsNote').value || null, listLine: lines.map(({ _r, ...l }) => l) } }).then(y => {
          if (y.ok) { close(); st.sel.clear(); st.ov = null; UI.toast(esc((y.res && y.res.responseMessage) || 'Đã gửi đề xuất'), 'ok'); redraw(); }
        });
      },
    });
  }

  // ===================================================== Trang NCC › tab Hao hụt (D-203 k) – dùng lại GetSuppliers lọc 1 NCC
  APP.supplierWasteTab = (box, d, id) => {
    style();
    const s0 = { month: ym(new Date()) };
    const bind = () => box.querySelectorAll('[data-wm]').forEach(b => b.onclick = () => { const m = new Date(s0.month); m.setMonth(m.getMonth() + +b.dataset.wm); s0.month = ym(m); draw(); });
    const draw = () => {
      box.innerHTML = LOADING;
      Store.query('WasteReport/GetSuppliers', { month: s0.month, supplierId: id }).then(x => {
        if (!box.isConnected) return;
        if (!x.ok || !x.data) { box.innerHTML = `<div class="hn-pad muted">${esc(x.message || 'Không tải được số liệu hao hụt')}</div>`; return; }
        const cur = ym(new Date()) === s0.month, e = (x.data.listSupplier || [])[0];
        const per = `<span class="hn-per"><button class="btn sm" data-wm="-1" aria-label="Tháng trước">‹</button><b>${monthLabel(s0.month)}</b><button class="btn sm" data-wm="1" aria-label="Tháng sau" ${cur ? 'disabled' : ''}>›</button></span>`;
        if (!e) { box.innerHTML = `<div class="hn-fb"><div class="hn-sh"><h3>Hao hụt của nhà cung cấp</h3>${per}</div><div class="hn-empty">Không có phiếu nhập / phiếu sơ chế của nhà cung cấp trong tháng.</div></div>`; bind(); return; }
        const rt = RATE[e.rating] || RATE.OK, ings = e.listIngredient || [];
        const chart = ings.length ? UI.chart({ type: 'bar', title: 'Hao hụt sơ chế theo nguyên liệu', labels: ings.map(i => i.ingredientName || ''), labelHead: 'Nguyên liệu', pct: true, h: 220,
          series: [{ name: 'Hao hụt', values: ings.map(i => i.wastePercent), colors: ings.map(i => (i.wastePercent > i.targetPercent ? '#C0392B' : '#5B8A3A')) }, { name: 'Chuẩn', type: 'line', dashed: true, color: '#F07825', values: ings.map(i => i.targetPercent) }] }) : '';
        box.innerHTML = `<div class="hn-fb"><div class="hn-sh"><h3>Hao hụt của nhà cung cấp ${UI.tag(rt[0], rt[1])}</h3>${per}</div>`
          + `<div class="hn-supc ${e.rating === 'BAD' ? 'bad' : e.rating === 'WARN' ? 'warn' : 'ok'}" style="margin-bottom:12px"><div class="hn-big2">${e.lostAmount ? tr(e.lostAmount) : '0 đ'}<span class="small muted"> mất thêm trong tháng</span></div><div class="small muted">${esc(e.reason || 'Không có điểm cần lưu ý')}</div></div>`
          + `<div class="table-wrap"><table class="table dc-table hn-t"><thead><tr><th class="r">Hao hụt sơ chế</th><th class="r">Giao thiếu</th><th class="r">Sự cố chưa xong</th><th class="r">Giao đúng hạn</th><th class="r">Phiếu nhập</th></tr></thead><tbody><tr>`
          + `<td class="r">${e.prepWastePercent != null ? `${pct(e.prepWastePercent)} <span class="small muted">/ chuẩn ${pct(e.prepTargetPercent)}</span>` : `<span class="small muted">${e.preppedPurchase ? 'giao sơ chế sẵn' : 'không sơ chế'}</span>`}</td>`
          + `<td class="r">${e.shortPercent != null ? pct(e.shortPercent) : '–'} <span class="small muted">${tr(e.shortAmount)}</span></td><td class="r">${U.num(e.openIssueCount)}</td><td class="r">${pct(e.onTimePct)}</td><td class="r">${U.num(e.receiptCount)}</td></tr></tbody></table></div>`
          + (ings.length ? `<div class="hn-g2" style="margin-top:12px"><section>${chart}</section><section><div class="table-wrap"><table class="table dc-table hn-t"><thead><tr><th class="l">Nguyên liệu</th><th class="r">Kg trước</th><th class="r">Hao hụt</th><th class="r">Chuẩn</th><th class="r">Tiền vượt chuẩn</th></tr></thead><tbody>${ings.map(i => `<tr><td class="l">${esc(i.ingredientName || '')}</td><td class="r">${U.num(i.inputQuantity, 1)}</td><td class="r ${i.wastePercent > i.targetPercent ? 'hn-bad' : ''}">${pct(i.wastePercent)}</td><td class="r">${pct(i.targetPercent)}</td><td class="r">${i.excessAmount ? tr(i.excessAmount) : '–'}</td></tr>`).join('')}</tbody></table></div></section></div>` : '')
          + `<div class="hn-foot" style="padding-left:0">Cùng số với Điều hành › Hao hụt & nhà cung cấp › Nhà cung cấp. Tiền mất thêm = phần hao hụt sơ chế vượt chuẩn × giá mua + tiền giao thiếu.</div></div>`;
        bind();
      });
    };
    draw();
  };
})();

/* PM-1 (D-180, anh chốt 10/12/2026): màn "Mua hàng" (scm-purchase) – mockup docs/frontend-handoff/assets/phieu-mua-gui-ncc/.
 * 3 tab trong khung (D-173 b2): Kế hoạch mua tuần (?tab=plan) · Phiếu mua (?tab=slips) · Gửi NCC (?tab=send).
 * Trang "Lập phiếu mua" (?view=new[&scope=TOMORROW|ALL][&cells=<ing>|<yyyy-MM-dd>,…]) mở từ nút / ô thiếu – không phải tab.
 * Chi tiết phiếu (?pm=<Id>) ‹ n / N › – Mua hàng chỉ xem; người có quyền "Phê duyệt › Phiếu mua" (#/wf-inbox?type=scm-pm) duyệt cả phiếu hoặc từng NCC × ngày giao.
 * API: PurchasePlan/GetWeekPlan, GetSlipDraft · PurchaseRequest/CreateSlip, GetSlips, GetSlip, DecideSlip ·
 *      PurchaseOrder/GetSendBoard, GetGroupSendText, ExportGroup, MarkSentGroup, MarkSupplierConfirmed, SupplierShort. Nhận hàng / QA / nhập kho không đổi. */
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
  const st = { per: null, tab: 'plan', plan: null, slips: null, send: null, q: '', sup: '', only: false, pf: { status: '', q: '', page: 1, size: 20 }, order: [], draft: null, pick: null, open: new Set(), sel: null, msg: new Set(), aq: { status: 'PENDING', q: '', page: 1, size: 20 } };
  const ST_COLOR = { PENDING: 'orange', APPROVED: 'green', PARTIAL: 'blue', REJECTED: 'red' };
  const hashParams = () => Object.fromEntries(new URLSearchParams(location.hash.split('?')[1] || ''));
  const perm = () => Store.perm(SCREEN) || {};
  const LOADING = '<div class="muted small pm-pad">Đang tải…</div>';
  // SCM4-E08-1: cảnh báo dòng bất thường – cùng quy tắc máy chủ (PurchaseLineCheck): giá lệch bình quân các lần mua trước, tiền dòng gấp N lần bình quân / vượt trần. Chỉ cảnh báo.
  function warnOf(l, R) {
    const q = Number(l.qty) || 0, p = Number(l.price) || 0;
    if (!R || q <= 0 || p <= 0) return '';
    const amt = Math.round(q * p), u = l.unitName ? '/' + l.unitName : '', out = [];
    if (l.refUnitPrice > 0 && R.priceDeviationPct > 0) {
      const pct = Math.round((p - l.refUnitPrice) / l.refUnitPrice * 1000) / 10;
      if (Math.abs(pct) >= R.priceDeviationPct) out.push(`đơn giá ${money(p)} đ${u} ${pct > 0 ? 'cao hơn' : 'thấp hơn'} giá bình quân ${money(l.refUnitPrice)} đ${u} ${U.num(Math.abs(pct))} % – kiểm tra đơn vị tính của giá nhà cung cấp`);
    }
    let big = false;
    if (l.refAmount > 0 && R.amountMultiple > 0 && amt >= l.refAmount * R.amountMultiple) { big = true; out.push(`tiền dòng gấp ${U.num(Math.round(amt / l.refAmount * 10) / 10)} lần bình quân ${money(l.refAmount)} đ của ${U.num(l.refCount)} lần mua trước`); }
    if (!big && R.amountWarnMax > 0 && amt >= R.amountWarnMax) out.push(`tiền dòng ≥ ngưỡng cảnh báo ${money(R.amountWarnMax)} đ`);
    return out.join('; ');
  }

  function style() {
    if (document.getElementById('pmStyle')) return;
    const s = document.createElement('style'); s.id = 'pmStyle';
    s.textContent = `
.pm-pad{padding:14px 16px}
.pm-tbl{width:100%;border-collapse:collapse;font-size:13px}.pm-tbl th,.pm-tbl td{padding:8px 10px;border-bottom:1px solid #EEF1EA;text-align:left;vertical-align:middle;height:44px}
.pm-tbl th{font-size:12px;color:#5E6853;font-weight:600;background:#FAFBF7;white-space:nowrap;height:auto}
.pm-tbl .r{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}.pm-tbl tr.grp td{background:#F5F8EF;font-weight:600;color:#3A5115;height:36px}
.pm-tbl tr.sub td{background:#FCFDFB;color:#37412F}.pm-tbl tr.sub td:first-child{padding-left:42px}
.pm-tbl th:first-child,.pm-tbl td:first-child{padding-left:16px}.pm-tbl th:last-child,.pm-tbl td:last-child{padding-right:16px}
.pm-dt .r{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}.pm-dt tr.pm-row{cursor:pointer}
.dl-card .pm-dt>tbody>tr.sub>td{background:#FCFDFB;color:#37412F}.dl-card .pm-dt>tbody>tr.sub>td:first-child{padding-left:58px}
.pm-day+.pm-day{border-top:1px solid #EEF1EA}.pm-day .pm-sec{background:#FAFBF7}
.pm-grid thead th:first-child{position:sticky;left:0;z-index:2;background:#FAFBF7;box-shadow:1px 0 0 #EEF1EA}.pm-grid td.ing{box-shadow:1px 0 0 #EEF1EA}
.pm-grid tr.grp td>span{position:sticky;left:16px}
.pm-grid th.dh{text-align:center;min-width:92px}.pm-grid th.dh small{display:block;font-weight:400;font-size:11px;color:#7A846F}.pm-grid th.dh.tm{color:#A12B1F}.pm-grid th.dh.tm small{color:#C8372A;font-weight:600}.pm-grid th.dh.late small{color:#9AA391}
.pm-grid td.ing{white-space:nowrap;position:sticky;left:0;background:#fff;z-index:1}.pm-grid td.ing small{color:#7A846F;margin-left:4px}
.pm-cell{display:flex;flex-direction:column;align-items:center;gap:2px;min-width:84px;border:1px solid transparent;border-radius:8px;padding:3px 4px;background:none;font:inherit;cursor:default;width:100%}
.pm-cell b{font-size:13px;color:#1C2414;font-variant-numeric:tabular-nums}.pm-cell.act{cursor:pointer}.pm-cell.act:hover{border-color:#C9D3BB}
.pm-t{font-size:11px;font-weight:600;border-radius:6px;padding:0 6px;white-space:nowrap}.pm-t.s{background:#FDECEA;color:#A12B1F}.pm-t.x{background:#EFE8FA;color:#5B3E96}.pm-t.p{background:#FFF4DA;color:#8A5A00}.pm-t.o{color:#3F8A1C}.pm-t.n{color:#B0B8A6;font-weight:400}
.pm-t.rq{background:#E8F0FB;color:#2B5C9C}
.pm-legend{display:flex;gap:12px;flex-wrap:wrap;align-items:center;padding:10px 16px;font-size:12px;color:#5E6853;border-top:1px solid #EEF1EA}
.pm-bar{display:flex;gap:8px;align-items:center;flex-wrap:wrap;padding:12px 16px;border-top:1px solid #EEF1EA;background:#FAFBF7}.pm-bar .grow{flex:1}
.pm-chips{display:flex;gap:6px;flex-wrap:wrap;align-items:center;padding:10px 16px 0}.pm-chips .lbl{font-size:13px;color:#5E6853;margin-right:4px}
.pm-dc{border:1px solid #DCE2D3;background:#fff;border-radius:999px;padding:5px 12px;min-height:36px;font:inherit;font-size:13px;cursor:pointer}.pm-dc.on{background:#EFF5E5;border-color:#91AF42;color:#3A5115;font-weight:600}.pm-dc:disabled{opacity:.45;cursor:default}
.pm-qty{width:96px;text-align:right}.pm-sup{min-width:180px;max-width:260px}
.pm-sec{display:flex;gap:10px;align-items:center;flex-wrap:wrap;padding:12px 16px;font-weight:600;color:#263238;border-bottom:1px solid #EEF1EA}.pm-sec .grow{flex:1}.pm-sec .muted{font-weight:400}
.pm-note{margin:12px 16px 0}
.pm-tg{border:0;background:none;font:inherit;cursor:pointer;width:32px;min-height:44px;color:#5E6853}
.pm-ck{display:inline-flex;align-items:center;justify-content:center;width:44px;height:44px;margin:-10px 0 -10px -8px;cursor:pointer;vertical-align:middle}
.pm-msg{width:100%;min-height:150px;font-family:inherit;font-size:13px;border:1px solid #DCE2D3;border-radius:8px;padding:8px}
.pm-head{display:flex;gap:10px;align-items:center;flex-wrap:wrap;margin:0 0 12px}.pm-head h1{font-size:20px;margin:0}.pm-head .grow{flex:1}.pm-nav{display:flex;gap:6px;align-items:center;font-size:13px;color:#5E6853}
.pm-reason{font-size:12px;color:#A12B1F}
/* SCM-WEEK-NAV: ngày đã qua / hôm nay – chỉ xem */
.pm-grid th.dh.past{background:#F3F4F1;color:#7A846F}.pm-grid td.past{background:#FAFAF8}.pm-t.ps{background:#EEF1EA;color:#5E6853}.pm-per{display:flex;gap:4px;align-items:center;flex-wrap:nowrap}.pm-per b{white-space:nowrap;text-align:center;font-size:14px;padding:0 4px}.pm-per .pm-dc{padding:4px 10px;white-space:nowrap}.pm-per .sep{width:1px;height:24px;background:#DCE2D3;margin:0 4px}
.pm-tool .dl-search{flex:0 1 240px;min-width:160px}.pm-tool #pmSup{max-width:200px}
@media (max-width:1180px){.pm-per{flex-wrap:wrap}}
@media (max-width:640px){.pm-qty{width:72px}.pm-sup{min-width:140px}}`;
    document.head.appendChild(s);
  }

  // ------------------------------------------------------------------ tải dữ liệu
  // SCM-WEEK-NAV (anh chốt 18/12): kỳ từng tuần ◀ ▶ – st.per = thứ Hai (YYYY-MM-DD); null = 9 ngày tới (mặc định, để đặt hàng).
  const fmtD = d => d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
  const addDays = (v, n) => { const d = new Date(ymd(v) + 'T00:00'); d.setDate(d.getDate() + n); return fmtD(d); };
  const mondayOf = v => { const d = new Date(ymd(v) + 'T00:00'); return addDays(v, -((d.getDay() + 6) % 7)); };
  const todayStr = () => fmtD(new Date());
  const loadPlan = () => Store.query('PurchasePlan/GetWeekPlan', st.per ? { fromDate: st.per, days: 7 } : {}).then(x => { st.plan = x; return x; });
  const loadSend = () => Store.query('PurchaseOrder/GetSendBoard', {}).then(x => { st.send = x; return x; });
  const loadSlips = (o) => Store.query('PurchaseRequest/GetSlips', { SearchText: o.q, Status: o.status, Page: o.page, PageSize: o.size || 20 }).then(x => { st.slips = x; st.order = (x.list || []).map(r => r.id); return x; });
  const plan = () => (st.plan && st.plan.ok && st.plan.data) || null;

  function setUrl(q) { try { history.replaceState(history.state, '', APP.href(SCREEN + (q ? '?' + q : ''))); } catch (_) { } }

  // ------------------------------------------------------------------ khung màn
  APP.register(SCREEN, (el, f) => {
    style();
    const hp = hashParams();
    if (hp.pm) return slipPage(el, f, hp.pm, false);
    if (hp.view === 'new') return newPage(el, f, hp);
    if (['plan', 'slips', 'send'].includes(hp.tab)) st.tab = hp.tab;
    const p = perm();
    el.innerHTML = APP.header(f, `${p.add !== false ? `<button class="btn primary" id="pmNew">${I('plus')} Lập phiếu mua</button>` : ''}<button class="btn" id="pmReload" title="Tải lại kế hoạch mua, phiếu mua và việc gửi NCC (không ghi gì)">${I('refresh')} Tải lại</button>`, { noNote: true, noSub: true })
      + `<div class="card panel dl-card dl-in ow4-card"><div class="tabs dl-tabs" id="pmTabs" role="tablist"></div><div id="pmTool"></div><div id="pmBody">${LOADING}</div></div>`;
    const h1 = el.querySelector('.page-heading h1'); if (h1) h1.insertAdjacentHTML('beforeend', '<span id="pmCut" class="ow4-cut"></span>');
    const nb = el.querySelector('#pmNew'); if (nb) nb.onclick = () => APP.go(SCREEN + '?view=new');
    el.querySelector('#pmReload').onclick = () => { st.plan = null; st.send = null; st.slips = null; draw(el, f); };
    draw(el, f);
  });

  function draw(el, f) {
    const tabs = el.querySelector('#pmTabs'); if (!tabs) return;
    const pl = plan();
    const nSend = st.send && st.send.ok ? (st.send.data.listToSend || []).length : (pl ? pl.toSendCount : 0);
    const nPend = pl ? pl.pendingSlipCount : 0, nGap = pl ? pl.gapCount : 0;
    tabs.innerHTML = [['plan', 'Kế hoạch mua tuần', nGap ? `<span class="dl-c w">${U.num(nGap)} ô thiếu</span>` : ''], ['slips', 'Phiếu mua', nPend ? `<span class="dl-c w">${U.num(nPend)} chờ duyệt</span>` : ''], ['send', 'Gửi NCC', nSend ? `<span class="dl-c w">${U.num(nSend)} cần gửi</span>` : '']]
      .map(t => `<a class="tab ${st.tab === t[0] ? 'active' : ''}" href="${APP.href(SCREEN + '?tab=' + t[0])}" data-pt="${t[0]}" role="tab" aria-selected="${st.tab === t[0]}">${t[1]}${t[2]}</a>`).join('');
    tabs.querySelectorAll('[data-pt]').forEach(b => b.onclick = e => { e.preventDefault(); st.tab = b.dataset.pt; setUrl('tab=' + st.tab); draw(el, f); });
    const cut = el.querySelector('#pmCut');
    if (cut && pl) cut.innerHTML = pl.tomorrowGapCount ? `<span class="badge red">Ngày mai còn ${U.num(pl.tomorrowGapCount)} dòng chưa lên phiếu · hạn ${esc(pl.cutoffTime)} hôm nay</span>` : '';
    const nb = el.querySelector('#pmNew'); if (nb && pl) nb.innerHTML = `${I('plus')} Lập phiếu mua${nGap ? ` (${U.num(nGap)})` : ''}`;
    const body = el.querySelector('#pmBody'), tool = el.querySelector('#pmTool');
    if (st.tab === 'plan') {
      if (!st.plan) { tool.innerHTML = ''; body.innerHTML = LOADING; loadPlan().then(() => el.isConnected && draw(el, f)); return; }
      return planTab(el, f, tool, body);
    }
    if (!st.plan) loadPlan().then(() => el.isConnected && draw(el, f));
    if (st.tab === 'slips') {
      if (!st.slips) { tool.innerHTML = ''; body.innerHTML = LOADING; loadSlips(st.pf).then(() => el.isConnected && draw(el, f)); return; }
      return slipsTab(el, f, tool, body, false);
    }
    if (!st.send) { tool.innerHTML = ''; body.innerHTML = LOADING; loadSend().then(() => el.isConnected && draw(el, f)); return; }
    return sendTab(el, f, tool, body);
  }

  // ------------------------------------------------------------------ tab Kế hoạch mua tuần
  const TAG = c => c.status === 'SHORT' ? `<span class="pm-t s">thiếu ${qty(c.short)}</span>` : c.status === 'SURPLUS' ? `<span class="pm-t x">dư ${qty(c.surplus)}</span>`
    : c.status === 'PENDING' ? '<span class="pm-t p">chờ duyệt</span>' : c.status === 'OK' ? '<span class="pm-t o">✓ đủ</span>' : '<span class="pm-t n">–</span>';
  function cellTip(r, c) {
    const lines = [`Cần: ${qty(c.need)} ${r.unitName || ''}`, `Đã đặt (đơn đã duyệt / đã gửi): ${qty(c.approved)}`];
    if (c.pending) lines.push(`Chờ duyệt (trên phiếu): ${qty(c.pending)}`);
    if (c.pendingDecrease) lines.push(`Chờ duyệt giảm: ${qty(c.pendingDecrease)}`);
    if (c.short) lines.push(`Thiếu chưa lên phiếu: ${qty(c.short)}`);
    if (!c.need && c.short && !(c.listRequest || []).length) lines.push('Không có suất ngày này – phần bù tồn tối thiểu của kho');
    if (c.surplus) lines.push(`Dư so với nhu cầu: ${qty(c.surplus)}`);
    (c.listRequest || []).forEach(q => lines.push(`Yêu cầu mua ${q.number || ''} (${q.sourceName || ''}): ${qty(q.quantity)}`));
    return lines.join('\n');
  }
  function planTab(el, f, tool, body) {
    const x = st.plan;
    if (!x.ok) { tool.innerHTML = ''; body.innerHTML = `<div class="pm-pad muted">${esc(x.message || 'Không tải được kế hoạch mua')}</div>`; return; }
    const d = x.data, sups = [...new Set(d.listRow.map(r => r.supplierName || 'Chưa có nhà cung cấp'))].sort();
    tool.innerHTML = `<div class="toolbar dl-tool ow4-tool pm-tool"><div class="dl-search">${I('search')}<input class="input" id="pmQ" placeholder="Tìm nguyên liệu, nhà cung cấp…" value="${esc(st.q)}" aria-label="Tìm nguyên liệu, nhà cung cấp"></div>
      <select class="input" id="pmSup" aria-label="Nhà cung cấp" style="max-width:240px"><option value="">Nhà cung cấp: tất cả</option>${sups.map(s => `<option ${st.sup === s ? 'selected' : ''}>${esc(s)}</option>`).join('')}</select>
      <button type="button" class="dl-dd${st.only ? ' on' : ''}" id="pmOnly" aria-pressed="${st.only}">Chỉ thiếu / dư</button>
      <span class="grow"></span>
      <div class="pm-per"><button class="btn sm" id="pmPrev" aria-label="Tuần trước">‹</button><b>${st.per ? 'Tuần ' + dd(st.per) + ' – ' + dd(addDays(st.per, 6)) : '9 ngày tới'}</b><button class="btn sm" id="pmNext" aria-label="Tuần sau">›</button><span class="sep"></span><button type="button" class="pm-dc${!st.per ? ' on' : ''}" data-per="">9 ngày tới</button><button type="button" class="pm-dc${st.per === mondayOf(todayStr()) ? ' on' : ''}" data-per="0">Tuần này</button><button type="button" class="pm-dc${st.per === addDays(mondayOf(todayStr()), 7) ? ' on' : ''}" data-per="7">Tuần sau</button></div></div>`;
    const g = s => tool.querySelector(s);
    const setPer = v => { st.per = v; st.plan = null; draw(el, f); };
    g('#pmPrev').onclick = () => setPer(addDays(st.per || mondayOf(todayStr()), st.per ? -7 : 0));
    g('#pmNext').onclick = () => setPer(addDays(st.per || mondayOf(todayStr()), 7));
    tool.querySelectorAll('[data-per]').forEach(b => b.onclick = () => setPer(b.dataset.per === '' ? null : addDays(mondayOf(todayStr()), +b.dataset.per)));
    let tq; g('#pmQ').oninput = e => { clearTimeout(tq); tq = setTimeout(() => { st.q = e.target.value; planGrid(el, f, body); }, 200); };
    g('#pmSup').onchange = e => { st.sup = e.target.value; planGrid(el, f, body); };
    g('#pmOnly').onclick = () => { st.only = !st.only; planTab(el, f, tool, body); };
    planGrid(el, f, body);
  }
  function planGrid(el, f, body) {
    const d = st.plan.data, toks = U.foldToks(st.q), canAdd = perm().add !== false;
    const rows = d.listRow.filter(r => (!st.sup || (r.supplierName || 'Chưa có nhà cung cấp') === st.sup)
      && (!toks.length || toks.every(t => U.fold(r.ingredientName + ' ' + (r.supplierName || '')).includes(t)))
      && (!st.only || r.listCell.some(c => c.status === 'SHORT' || c.status === 'SURPLUS')));
    const by = U.group(rows, r => r.supplierName || 'Chưa có nhà cung cấp');
    const days = d.listDay;
    const head = `<tr><th>Nguyên liệu</th>${days.map(x => `<th class="dh ${x.isTomorrow && !x.isLate ? 'tm' : ''} ${x.isLate ? 'late' : ''} ${x.isPast ? 'past' : ''}">${dl(x.date)}<small>${x.isPast ? (ymd(x.date) === todayStr() ? 'hôm nay – chỉ xem' : 'đã qua – chỉ xem') : x.isLate ? 'đã quá hạn gửi' : 'hạn ' + hm(x.deadlineAt) + ' ' + dd(x.deadlineAt)}</small></th>`).join('')}</tr>`;
    const late = new Set(days.filter(x => x.isLate).map(x => ymd(x.date))), pastDays = new Set(days.filter(x => x.isPast).map(x => ymd(x.date)));
    const html = Object.keys(by).sort().map(s => `<tr class="grp"><td colspan="${days.length + 1}"><span>${esc(s)}</span></td></tr>` + by[s].map(r => `<tr><td class="ing">${esc(r.ingredientName || '')}<small>${esc(r.unitName || '')}</small></td>${r.listCell.map(c => {
      if (pastDays.has(ymd(c.date))) return `<td class="past"><span class="pm-cell" title="${esc('Cần: ' + qty(c.need) + ' ' + (r.unitName || '') + '\nĐã đặt: ' + qty(c.approved) + '\nĐã nhận: ' + qty(c.received))}"><b>${c.need ? qty(c.need) : '–'}</b>${c.status === 'PAST' ? `<span class="pm-t ps">đặt ${qty(c.approved)} · nhận ${qty(c.received)}</span>` : '<span class="pm-t n">–</span>'}</span></td>`;
      const act = canAdd && !late.has(ymd(c.date)) && (c.status === 'SHORT' || c.status === 'SURPLUS');
      return `<td><button type="button" class="pm-cell ${act ? 'act' : ''}" ${act ? `data-cell="${esc(r.ingredientId + '|' + ymd(c.date))}"` : 'tabindex="-1"'} title="${esc(cellTip(r, c))}"><b>${c.need ? qty(c.need) : (c.listRequest || []).length ? qty(c.listRequest.reduce((a, q) => a + (q.quantity || 0), 0)) : c.short ? qty(c.short) : '–'}</b>${TAG(c)}${(c.listRequest || []).length ? `<span class="pm-t rq">yêu cầu ${c.listRequest.length}</span>` : ''}</button></td>`;
    }).join('')}</tr>`).join('')).join('');
    body.innerHTML = rows.length ? `<div class="table-wrap"><table class="pm-tbl pm-grid">${'<thead>' + head + '</thead>'}<tbody>${html}</tbody></table></div>
      <div class="pm-legend">Giao ${dd(d.fromDate)} – ${dd(d.toDate)} ·${pastDays.size ? ' <span class="pm-t ps">đặt · nhận</span> ngày đã qua / hôm nay chỉ để xem (cần · đã đặt · đã nhận), không lập phiếu ·' : ''} hạn gửi nhà cung cấp ${esc(d.cutoffTime)} ngày trước ngày giao. Số lớn = cần mua theo suất đã chốt (đơn vị của nguyên liệu). <span class="pm-t o">✓ đủ</span> đã có đơn duyệt · <span class="pm-t p">chờ duyệt</span> đã lên phiếu · <span class="pm-t s">thiếu</span> chưa lên phiếu – bấm ô để lập phiếu · <span class="pm-t x">dư</span> đã đặt nhiều hơn cần – bấm ô để lập phiếu giảm · <span class="pm-t rq">yêu cầu</span> có yêu cầu mua (kho / kế hoạch) – rê chuột để xem</div>`
      : `<div class="empty pm-pad">${I('ok')}<p class="mt">${d.listRow.length ? 'Không có dòng khớp bộ lọc' : 'Chưa có nhu cầu nguyên liệu trong kỳ'}</p></div>`;
    if (d.listWarning && d.listWarning.length && !rows.length) body.insertAdjacentHTML('afterbegin', `<div class="notice warn pm-note">${I('alert')}<div>${d.listWarning.slice(0, 3).map(esc).join('<br>')}</div></div>`);
    // KIT4-E08-1: công thức có định lượng / suất bất thường (nhầm đơn vị) → luôn nhắc trên lưới, nhu cầu dòng đó có thể sai.
    const portion = rows.length ? [...new Set((d.listWarning || []).filter(w => /định lượng bất thường/.test(w)))] : [];
    if (portion.length) body.insertAdjacentHTML('afterbegin', `<div class="notice gap pm-note">${I('alert')}<div>${portion.slice(0, 5).map(esc).join('<br>')}${portion.length > 5 ? `<br>… và ${portion.length - 5} món khác` : ''}</div></div>`);
    body.querySelectorAll('[data-cell]').forEach(b => b.onclick = () => APP.go(SCREEN + '?view=new&cells=' + encodeURIComponent(b.dataset.cell)));
  }

  // ------------------------------------------------------------------ trang Lập phiếu mua
  function newPage(el, f, hp) {
    if (perm().add === false) { el.innerHTML = APP.header(f, '', { noNote: true }) + '<div class="card panel pm-pad muted">Tài khoản không có quyền lập phiếu mua.</div>'; return; }
    const cells = (hp.cells || '').split(',').filter(Boolean);
    const scope = cells.length ? 'CELLS' : (hp.scope || 'ALL').toUpperCase();
    el.innerHTML = `<div class="pm-head"><button class="btn sm" id="pmBack">‹ Kế hoạch mua tuần</button><h1>Lập phiếu mua</h1><span class="badge gray">Hệ thống điền sẵn phần còn thiếu / dư</span></div>
      <div class="card panel dl-card" id="pmNewBox">${LOADING}</div>`;
    el.querySelector('#pmBack').onclick = () => APP.go(SCREEN + '?tab=plan');
    Store.act('PurchasePlan/GetSlipDraft', { json: { scope: cells.length ? 'CELLS' : 'ALL', listCellKey: cells }, quiet: true }).then(x => {
      if (!el.isConnected) return;
      const box = el.querySelector('#pmNewBox');
      if (!x.ok) { box.innerHTML = `<div class="pm-pad muted">${esc(x.message || 'Không tải được phần thiếu')}</div>`; return; }
      const d = x.data, tomorrow = U.addDays(ymd(d.today), 1);
      const lines = d.listLine.map((l, i) => Object.assign({ key: i, qty: l.supplierId ? l.quantity : 0, sup: l.supplierId, autoSup: l.supplierId, price: l.unitPrice }, l)); // chưa có giá NCC → để 0 (không lên phiếu), người dùng thêm giá ở Nguyên liệu › Giá NCC rồi tính lại
      const has = new Set(lines.map(l => ymd(l.date)));
      const daysOpen = d.listDay.filter(x => !x.isLate).map(x => ymd(x.date));
      const pick = new Set(scope === 'TOMORROW' ? [tomorrow].filter(x => has.has(x)) : [...has]);
      st.pick = { d, lines, pick, sup: '', q: '', note: '' };
      newDraw(el, f);
      void daysOpen;
    });
  }
  // MH-1.3 (D-217 f): căn cứ hệ thống điền NCC – chỉ khi dòng còn giữ NCC hệ thống điền (đổi NCC → người lập chọn, máy chủ ghi lại khi lập phiếu).
  function basisHtml(l) {
    if (!l.pickBasisText || l.sup !== l.autoSup) return '';
    const over = l.priceOverCheapestPct > 0 ? ` · đắt hơn NCC rẻ nhất ${U.num(l.priceOverCheapestPct, 1)}%` : '';
    return `<div class="small muted pm-basis">${esc(l.pickBasisText)}${over}</div>${l.priceWarning ? `<div class="pm-reason">⚠ ${esc(l.priceWarning)}</div>` : ''}`;
  }
  function newDraw(el, f) {
    const P = st.pick, d = P.d, box = el.querySelector('#pmNewBox'); if (!box) return;
    const has = new Set(P.lines.map(l => ymd(l.date))), tomorrow = U.addDays(ymd(d.today), 1);
    const sups = [...new Set(P.lines.map(l => l.supplierName).filter(Boolean))].sort();
    const toks = U.foldToks(P.q);
    const vis = P.lines.filter(l => P.pick.has(ymd(l.date)) && (!P.sup || l.supplierName === P.sup) && (!toks.length || toks.every(t => U.fold(l.ingredientName).includes(t))));
    const amt = l => (Number(l.qty) || 0) * (l.price || 0);
    const total = vis.reduce((a, l) => a + amt(l), 0), noSup = vis.filter(l => l.qty && !l.sup).length, noPrice = vis.filter(l => !l.listSupplier.length).length;
    const nWarn = vis.filter(l => warnOf(l, d.checkRule)).length;
    const nextWeek = d.listDay.map(x => ymd(x.date)).filter(x => new Date(x + 'T00:00').getDay() !== 0 && x > U.addDays(tomorrow, 1));
    const quick = (t, ds) => `<button type="button" class="btn sm" data-quick="${esc(ds.filter(x => has.has(x)).join(','))}">${t}</button>`;
    box.innerHTML = `<div class="pm-chips"><span class="lbl">Ngày giao:</span>${d.listDay.map(x => { const k = ymd(x.date), ok = has.has(k) && !x.isLate; return `<button type="button" class="pm-dc ${P.pick.has(k) ? 'on' : ''}" data-day="${k}" ${ok ? '' : 'disabled'} title="${x.isLate ? 'Đã quá hạn gửi NCC' : ok ? 'hạn gửi ' + hm(x.deadlineAt) + ' ' + dd(x.deadlineAt) : 'Không còn thiếu / dư'}">${dl(k)}${ok ? '' : x.isLate ? ' · quá hạn' : ' · đủ'}</button>`; }).join('')}
        <span class="grow" style="flex:1"></span>${quick('Ngày mai', [tomorrow])}${quick('Tuần tới', nextWeek)}${quick('Tất cả còn thiếu', [...has])}</div>
      <div class="toolbar dl-tool ow4-tool"><div class="dl-search">${I('search')}<input class="input" id="pnQ" placeholder="Tìm nguyên liệu…" value="${esc(P.q)}" aria-label="Tìm nguyên liệu"></div>
        <select class="input" id="pnSup" style="max-width:240px" aria-label="Nhà cung cấp"><option value="">Nhà cung cấp: tất cả</option>${sups.map(s => `<option ${P.sup === s ? 'selected' : ''}>${esc(s)}</option>`).join('')}</select>
        <span class="grow"></span><input class="input" id="pnNote" placeholder="Ghi chú phiếu (không bắt buộc)" value="${esc(P.note)}" style="max-width:320px" aria-label="Ghi chú phiếu"></div>
      ${vis.length ? `<div class="table-wrap"><table class="dt pm-dt"><thead><tr><th>Ngày giao</th><th>Nguyên liệu</th><th class="r">Cần</th><th class="r">Đã có phiếu</th><th class="r">Lên phiếu này</th><th>Nhà cung cấp</th><th class="r">Đơn giá (đ)</th><th class="r">Thành tiền (đ)</th></tr></thead><tbody>
        ${vis.map(l => `<tr><td>${dl(l.date)}</td><td>${esc(l.ingredientName || '')}${l.qty < 0 ? ' <span class="pm-t x">Giảm</span>' : ''}${(l.listRequest || []).length ? ` <span class="pm-t rq" title="${esc(l.listRequest.map(q => (q.number || '') + ' · ' + (q.sourceName || '') + ': ' + qty(q.quantity)).join('\n'))}">yêu cầu ${l.listRequest.length}</span>` : ''}${warnOf(l, d.checkRule) ? `<div class="pm-reason">⚠ ${esc(warnOf(l, d.checkRule))}</div>` : ''}${l.noPriceReason && !l.listSupplier.length ? `<div class="pm-reason">${esc(l.noPriceReason)}</div>` : ''}</td>
          <td class="r">${qty(l.need)}</td><td class="r">${qty(l.covered)}</td>
          <td class="r"><input class="input pm-qty" type="number" step="0.01" data-q="${l.key}" value="${esc(l.qty)}" aria-label="Số lên phiếu ${esc(l.ingredientName || '')}"> ${esc(l.unitName || '')}</td>
          <td><select class="input pm-sup" data-s="${l.key}" aria-label="Nhà cung cấp ${esc(l.ingredientName || '')}">${l.listSupplier.length ? '' : '<option value="">Chưa có giá NCC</option>'}${l.listSupplier.map(o => `<option value="${esc(o.supplierId)}" ${o.supplierId === l.sup ? 'selected' : ''}>${esc(o.supplierName || '')}${o.suggested ? ' (gợi ý)' : ''}</option>`).join('')}</select>${basisHtml(l)}</td>
          <td class="r">${l.price != null ? money(l.price) : '–'}</td><td class="r">${l.price != null ? (warnOf(l, d.checkRule) ? `<b class="pm-reason">${money(amt(l))}</b>` : money(amt(l))) : '–'}</td></tr>`).join('')}</tbody></table></div>
        <div class="pm-bar"><span>${U.num(vis.length)} dòng · <b>${money(total)} đ</b>${nWarn ? ` · <span class="pm-reason">⚠ ${U.num(nWarn)} dòng giá / tiền bất thường – kiểm tra trước khi lập</span>` : ''}${noSup ? ` · <span class="pm-reason">${noSup} dòng chưa chọn nhà cung cấp – bỏ số hoặc thêm giá ở ${Store.perm('scm-ingredient').access !== false ? `<a class="lk" href="${APP.href('scm-ingredient')}">Nguyên liệu › Giá nhà cung cấp</a>` : 'Nguyên liệu › Giá nhà cung cấp'}</span>` : noPrice ? ` · <span class="small muted">${noPrice} dòng chưa có giá nhà cung cấp – không lên phiếu</span>` : ''}</span><span class="grow"></span><button class="btn" id="pnCancel">Hủy</button><button class="btn primary" id="pnOk" ${noSup || !vis.some(l => Number(l.qty)) ? 'disabled' : ''}>Lập phiếu &amp; gửi duyệt</button></div>`
        : `<div class="empty pm-pad">${I('ok')}<p class="mt">Không còn dòng thiếu / dư ở các ngày đã chọn.</p></div>`}`;
    const g = s => box.querySelector(s);
    box.querySelectorAll('[data-day]').forEach(b => b.onclick = () => { const k = b.dataset.day; P.pick.has(k) ? P.pick.delete(k) : P.pick.add(k); newDraw(el, f); });
    box.querySelectorAll('[data-quick]').forEach(b => b.onclick = () => { P.pick = new Set(b.dataset.quick.split(',').filter(Boolean)); newDraw(el, f); });
    let tq; g('#pnQ').oninput = e => { clearTimeout(tq); tq = setTimeout(() => { P.q = e.target.value; newDraw(el, f); const n = el.querySelector('#pnQ'); if (n) { n.focus(); n.setSelectionRange(n.value.length, n.value.length); } }, 250); };
    g('#pnSup').onchange = e => { P.sup = e.target.value; newDraw(el, f); };
    g('#pnNote').oninput = e => { P.note = e.target.value; };
    box.querySelectorAll('[data-q]').forEach(i => i.onchange = () => { const l = P.lines[+i.dataset.q]; l.qty = i.value === '' ? 0 : Number(i.value); newDraw(el, f); });
    box.querySelectorAll('[data-s]').forEach(s => s.onchange = () => { const l = P.lines[+s.dataset.s], o = l.listSupplier.find(x => x.supplierId === s.value); l.sup = s.value; l.price = o ? o.unitPrice : null; l.supplierName = o ? o.supplierName : l.supplierName; newDraw(el, f); });
    if (g('#pnCancel')) g('#pnCancel').onclick = () => APP.go(SCREEN + '?tab=plan');
    if (g('#pnOk')) g('#pnOk').onclick = () => {
      const send = vis.filter(l => Number(l.qty));
      const btn = g('#pnOk'); btn.disabled = true;
      Store.act('PurchaseRequest/CreateSlip', { json: { note: P.note, pickSeed: d.pickSeed || null, listLine: send.map(l => ({ ingredientId: l.ingredientId, requiredDate: ymd(l.date), quantity: Number(l.qty), unitId: l.unitId, supplierId: l.sup })) } }).then(r => {
        if (!r.ok) { btn.disabled = false; return; }
        UI.toast(esc(r.res.responseMessage || 'Đã lập phiếu mua'), 'ok');
        st.plan = null; st.slips = null; st.send = null;
        APP.go(SCREEN + '?pm=' + r.data.slip.id);
      });
    };
  }

  // ------------------------------------------------------------------ tab Phiếu mua (+ Phê duyệt › Phiếu mua)
  function slipsTab(el, f, tool, body, approver) {
    const o = approver ? st.aq : st.pf, x = st.slips;
    tool.innerHTML = `<div class="toolbar dl-tool ow4-tool"><div class="dl-search">${I('search')}<input class="input" id="psQ" placeholder="Tìm số phiếu, nhà cung cấp…" value="${esc(o.q)}" aria-label="Tìm số phiếu, nhà cung cấp"></div>
      <select class="input" id="psSt" style="max-width:220px" aria-label="Trạng thái"><option value="">Trạng thái: tất cả</option>${[['PENDING', 'Chờ duyệt'], ['APPROVED', 'Đã duyệt'], ['PARTIAL', 'Duyệt một phần'], ['REJECTED', 'Từ chối']].map(s => `<option value="${s[0]}" ${o.status === s[0] ? 'selected' : ''}>${s[1]}</option>`).join('')}</select><span class="grow"></span></div>`;
    const reload = () => { body.innerHTML = LOADING; loadSlips(o).then(() => el.isConnected && slipsTab(el, f, tool, body, approver)); };
    let tq; tool.querySelector('#psQ').oninput = e => { clearTimeout(tq); tq = setTimeout(() => { o.q = e.target.value; o.page = 1; reload(); }, 350); };
    tool.querySelector('#psSt').onchange = e => { o.status = e.target.value; o.page = 1; reload(); };
    if (!x.ok) { body.innerHTML = `<div class="pm-pad muted">${esc(x.message || 'Không tải được danh sách phiếu')}</div>`; return; }
    const list = x.list || [], total = (x.res && x.res.totalRecords) || list.length;
    // D-189 (PM-2.5): khuôn danh sách chung table.dt trong .dl-card (cột đầu / cuối 16 px) + chân bảng D-177; dòng dùng lớp riêng pm-row – không dùng "row" (trùng .row Bootstrap của style.css → mỗi ô thành một dòng).
    body.innerHTML = list.length ? `<div class="table-wrap"><table class="dt pm-dt"><thead><tr><th>Số phiếu</th><th>Lập lúc</th><th>Người lập</th><th>Ngày giao</th><th class="r">NCC × ngày</th><th class="r">Tổng tiền (đ)</th><th>Trạng thái</th></tr></thead><tbody>
      ${list.map(r => `<tr class="pm-row clickable" data-id="${esc(r.id)}"><td><b>${esc(r.number || '')}</b>${r.hasDecrease ? ' <span class="pm-t x">Có giảm</span>' : ''}</td><td class="nw">${U.dt(r.createdDate)}</td><td>${esc(r.createdByName || '')}</td><td>${(r.listDate || []).map(dd).join(', ')}</td><td class="r">${U.num(r.groupCount)}</td><td class="r">${money(r.totalAmount)}</td><td><span class="badge ${ST_COLOR[r.status] || 'gray'}">${esc(r.statusName || '')}</span></td></tr>`).join('')}</tbody></table></div>
      ${pagerHtml(o, total, 'phiếu')}`
      : `<div class="empty pm-pad">${I('ok')}<p class="mt">${approver && o.status === 'PENDING' ? 'Không còn phiếu mua chờ duyệt' : 'Chưa có phiếu mua khớp bộ lọc'}</p></div>`;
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

  // ------------------------------------------------------------------ chi tiết phiếu (Mua hàng xem · người duyệt duyệt)
  function slipPage(el, f, id, approver) {
    style();
    el.innerHTML = `<div id="pmSlip">${LOADING}</div>`;
    Store.query('PurchaseRequest/GetSlip', { id }).then(x => { if (el.isConnected) slipDraw(el, f, x, approver); });
  }
  function slipDraw(el, f, x, approver) {
    const box = el.querySelector('#pmSlip'); if (!box) return;
    if (!x.ok) { box.innerHTML = `<div class="card panel pm-pad muted">${esc(x.message || 'Không tải được phiếu mua')}</div>`; return; }
    const d = x.data, s = d.slip, G = d.listGroup || [], wait = d.canDecide && s.status === 'PENDING';
    const pend = G.filter(g => g.decision === 'PENDING');
    if (!st.sel || st.sel.id !== s.id) st.sel = { id: s.id, keys: new Set(pend.map(g => g.key)) };
    const sel = pend.filter(g => st.sel.keys.has(g.key));
    const ix = st.order.indexOf(s.id), back = approver ? `wf-inbox?type=${APPROVAL}` : `${SCREEN}?tab=slips`;
    const go = i => APP.go(approver ? `wf-inbox?type=${APPROVAL}&pm=${st.order[i]}` : `${SCREEN}?pm=${st.order[i]}`);
    // KTS-1 (COO-E09-2): giao sớm nhất tính cùng tập phần với hạn gửi (máy chủ FirstDeadlineAt = phần còn chờ duyệt; hết phần chờ → mọi phần).
    const first = (pend.length ? pend : G).reduce((a, g) => (!a || String(g.date) < String(a.date) ? g : a), null), partial = pend.length && pend.length < G.length;
    const kp = UI.kpis([
      UI.kpi('Tổng tiền phiếu', money(s.totalAmount) + ' đ', s.hasDecrease ? 'có dòng giảm' : '', 'money', 'green'),
      UI.kpi('NCC × ngày giao', U.num(G.length), `${pend.length} phần chờ duyệt`, 'truck', pend.length ? 'orange' : 'green'),
      UI.kpi('Dòng hàng', U.num(s.lineCount), '', 'list', 'blue'),
      UI.kpi('Giao sớm nhất', first ? dd(first.date) : '–', (partial ? 'phần còn chờ · ' : '') + (d.firstDeadlineAt ? `hạn gửi ${hm(d.firstDeadlineAt)} ${dd(d.firstDeadlineAt)}` : ''), 'clock', 'orange'),
    ], 'compact');
    const rows = G.map(g => {
      const open = st.open.has(g.key), dec = g.decision;
      return `<tr><td style="white-space:nowrap">${wait && dec === 'PENDING' ? `<label class="pm-ck"><input type="checkbox" data-pick="${esc(g.key)}" ${st.sel.keys.has(g.key) ? 'checked' : ''} aria-label="Chọn ${esc(g.supplierName || '')} giao ${dd(g.date)}"></label>` : ''}<button class="pm-tg" data-tog="${esc(g.key)}" aria-expanded="${open}" aria-label="Mở dòng hàng">${open ? '▾' : '▸'}</button><b>${esc(g.supplierName || '')}</b></td>
        <td>${dl(g.date)}</td><td class="r">${U.num(g.listLine.length)}</td><td class="r"><b>${money(g.amount)}</b></td>
        <td>${g.warningCount ? `<span class="pm-t s" title="Giá / tiền bất thường so các lần mua trước">⚠ ${U.num(g.warningCount)} dòng bất thường</span> ` : ''}${g.hasDecrease ? '<span class="pm-t x">Giảm</span> ' : ''}${g.sentAlready && dec === 'PENDING' ? '<span class="pm-t p">Đơn đã gửi NCC → sẽ gửi bổ sung</span>' : ''}${g.purchaseOrderNumber && dec !== 'PENDING' ? `<span class="small muted">${esc(g.purchaseOrderNumber)}</span>` : ''}</td>
        <td><span class="badge ${dec === 'APPROVED' ? 'green' : dec === 'REJECTED' ? 'red' : 'orange'}">${esc(g.decisionName || '')}</span>${g.reason ? `<div class="pm-reason">Lý do: ${esc(g.reason)}</div>` : ''}</td></tr>`
        + (open ? g.listLine.map(l => `<tr class="sub"><td>${esc(l.ingredientName || '')}</td><td></td><td class="r">${qty(l.quantity)} ${esc(l.unitName || '')}</td><td class="r">${money(l.amount)}</td><td class="small muted">${l.unitPrice != null ? money(l.unitPrice) + ' đ/' + esc(l.unitName || '') : ''}</td><td>${l.pickBasisText ? `<div class="small muted">Căn cứ NCC: ${esc(l.pickBasisText)}</div>` : ''}${l.warning ? `<div class="pm-reason">⚠ ${esc(l.warning)}</div>` : ''}</td></tr>`).join('') : '');
    }).join('');
    const selAmt = sel.reduce((a, g) => a + (g.amount || 0), 0);
    box.innerHTML = `<div class="pm-head"><button class="btn sm" id="psBack">‹ ${approver ? 'Phiếu mua chờ duyệt' : 'Phiếu mua'}</button><h1>Phiếu mua ${esc(s.number || '')}</h1><span class="badge ${ST_COLOR[s.status] || 'gray'}">${esc(s.statusName || '')}</span><span class="small muted">Lập ${U.dt(s.createdDate)} · ${esc(s.createdByName || '')}</span><span class="grow"></span>
        ${ix >= 0 ? `<span class="pm-nav"><button class="btn sm icon" id="psP" ${ix > 0 ? '' : 'disabled'} aria-label="Phiếu trước">‹</button>${ix + 1} / ${st.order.length}<button class="btn sm icon" id="psN" ${ix < st.order.length - 1 ? '' : 'disabled'} aria-label="Phiếu sau">›</button></span>` : ''}</div>
      ${kp}${(d.listWarning || []).length ? `<div class="notice warn pm-note" style="margin:0 0 12px">${I('alert')}<div><b>${U.num(d.listWarning.length)} dòng giá / tiền bất thường so các lần mua trước – kiểm tra đơn vị tính của giá nhà cung cấp trước khi duyệt:</b><br>${d.listWarning.slice(0, 5).map(esc).join('<br>')}${d.listWarning.length > 5 ? `<br>… và ${U.num(d.listWarning.length - 5)} dòng khác (mở nhóm có dấu ⚠)` : ''}</div></div>` : ''}${d.note ? `<div class="notice info pm-note" style="margin:0 0 12px">${I('info')}<div>${esc(d.note)}</div></div>` : ''}
      <div class="card panel dl-card"><div class="table-wrap"><table class="dt pm-dt"><thead><tr><th>Nhà cung cấp</th><th>Ngày giao</th><th class="r">Dòng</th><th class="r">Thành tiền (đ)</th><th>Ghi chú</th><th>Quyết định</th></tr></thead><tbody>${rows}</tbody></table></div>
      ${wait ? `<div class="pm-bar"><span>Đã chọn <b>${sel.length} / ${pend.length}</b> · <b>${money(selAmt)} đ</b></span><span class="grow"></span><button class="btn danger" id="psRej" ${sel.length ? '' : 'disabled'}>Từ chối phần đã chọn</button><button class="btn" id="psOkSel" ${sel.length && sel.length < pend.length ? '' : 'disabled'}>Duyệt phần đã chọn</button><button class="btn primary" id="psOkAll">Duyệt tất cả</button></div>`
        : s.status === 'PENDING' ? `<div class="pm-bar"><span class="muted">${esc(d.decideBlockReason || 'Đang chờ người có quyền "Phê duyệt › Phiếu mua" duyệt. Mua hàng chỉ xem.')}</span></div>`
        : `<div class="pm-bar"><span class="muted">Đã quyết định – phần đã duyệt chuyển sang tab Gửi NCC.</span><span class="grow"></span>${!approver && perm().access !== false ? `<button class="btn" id="psToSend">Tới Gửi NCC →</button>` : ''}</div>`}</div>`;
    const g = q => box.querySelector(q);
    g('#psBack').onclick = () => APP.go(back);
    if (g('#psP')) g('#psP').onclick = () => go(ix - 1); if (g('#psN')) g('#psN').onclick = () => go(ix + 1);
    if (g('#psToSend')) g('#psToSend').onclick = () => { st.tab = 'send'; st.send = null; APP.go(SCREEN + '?tab=send'); };
    box.querySelectorAll('[data-tog]').forEach(b => b.onclick = () => { const k = b.dataset.tog; st.open.has(k) ? st.open.delete(k) : st.open.add(k); slipDraw(el, f, x, approver); });
    box.querySelectorAll('[data-pick]').forEach(c => c.onchange = () => { c.checked ? st.sel.keys.add(c.dataset.pick) : st.sel.keys.delete(c.dataset.pick); slipDraw(el, f, x, approver); });
    const decide = (approve, keys, reason) => Store.act('PurchaseRequest/DecideSlip', { json: { id: s.id, approve, listGroupKey: keys, reason } }).then(r => {
      if (!r.ok) return;
      UI.toast(esc(r.res.responseMessage || 'Đã ghi quyết định'), 'ok');
      st.plan = null; st.send = null; st.slips = null; st.sel = null;
      slipDraw(el, f, { ok: true, data: r.data }, approver);
    });
    if (g('#psOkAll')) g('#psOkAll').onclick = () => UI.confirm(`Duyệt toàn bộ <b>${pend.length}</b> phần chờ duyệt của phiếu <b>${esc(s.number)}</b> (${money(pend.reduce((a, x2) => a + x2.amount, 0))} đ)?`, () => decide(true, null, null), { ok: 'Duyệt tất cả' });
    if (g('#psOkSel')) g('#psOkSel').onclick = () => decide(true, sel.map(x2 => x2.key), null);
    if (g('#psRej')) g('#psRej').onclick = () => UI.confirm(`Từ chối <b>${sel.length}</b> phần đã chọn. Phần bị từ chối hiện lại là "thiếu" trên kế hoạch để Mua hàng lập phiếu khác.`, v => decide(false, sel.map(x2 => x2.key), v), { ok: 'Từ chối', danger: true, input: 'Lý do từ chối', required: true, placeholder: 'vd: giá cao, đổi NCC khác cho đợt này' });
  }

  // ------------------------------------------------------------------ tab Gửi NCC
  const KIND_COLOR = { NEW: 'green', SUPPLEMENT: 'orange', DECREASE: 'blue' };
  const idsQ = ids => ids.map(i => 'ids=' + encodeURIComponent(i)).join('&');
  function sendTab(el, f, tool, body) {
    const x = st.send;
    tool.innerHTML = `<div class="toolbar dl-tool ow4-tool"><div class="dl-search">${I('search')}<input class="input" id="pgQ" placeholder="Tìm nhà cung cấp, số đơn, số phiếu…" value="${esc(st.q)}" aria-label="Tìm nhà cung cấp"></div><span class="grow"></span></div>`;
    let tq; tool.querySelector('#pgQ').oninput = e => { clearTimeout(tq); tq = setTimeout(() => { st.q = e.target.value; sendBody(el, f, body); }, 200); };
    if (!x.ok) { body.innerHTML = `<div class="pm-pad muted">${esc(x.message || 'Không tải được danh sách gửi NCC')}</div>`; return; }
    sendBody(el, f, body);
  }
  function sendBody(el, f, body) {
    const d = st.send.data, toks = U.foldToks(st.q), canEdit = perm().edit !== false, tomorrow = U.addDays(ymd(d.today), 1);
    const match = gp => !toks.length || toks.every(t => U.fold([gp.supplierName, ...(gp.listPurchaseOrderNumber || []), ...(gp.listSlipNumber || [])].join(' ')).includes(t));
    const ts = (d.listToSend || []).filter(match), sent = (d.listSent || []).filter(match);
    const days = [...new Set(ts.map(gp => ymd(gp.date)))].sort();
    const row = gp => {
      const open = st.open.has(gp.key), msg = st.msg.has(gp.key);
      return `<tr><td style="white-space:nowrap"><button class="pm-tg" data-tog="${esc(gp.key)}" aria-expanded="${open}" aria-label="Mở dòng hàng">${open ? '▾' : '▸'}</button><b>${esc(gp.supplierName || '')}</b></td><td><span class="badge ${KIND_COLOR[gp.kind] || 'gray'}">${esc(gp.kindName || '')}</span></td>
        <td class="small">${esc((gp.listSlipNumber || []).join(', ') || '–')}<div class="small muted">${esc((gp.listPurchaseOrderNumber || []).join(', '))}</div></td><td class="r">${U.num(gp.listLine.length)}</td><td class="r"><b>${money(gp.totalAmount)}</b></td>
        <td class="r" style="white-space:nowrap"><button class="btn sm" data-msg="${esc(gp.key)}" title="Xem / sao chép tin nhắn gửi NCC">✉ Tin nhắn</button> <button class="btn sm" data-xls="${esc(gp.key)}" title="Tải Excel mẫu gửi NCC (email, Zalo cá nhân…)">${I('down')} Excel</button>${canEdit ? ` <button class="btn sm primary" data-sent="${esc(gp.key)}">Ghi đã gửi</button>` : ''}</td></tr>`
        + (open ? gp.listLine.map(l => `<tr class="sub"><td>${esc(l.ingredientName || '')}${l.changeText ? `<div class="small muted">${esc(l.changeText)}</div>` : ''}</td><td></td><td></td><td class="r">${qty(l.quantity)} ${esc(l.unitName || '')}</td><td class="r">${money(l.amount)}</td><td></td></tr>`).join('') : '')
        + (msg ? `<tr class="sub"><td colspan="6"><div data-msgbox="${esc(gp.key)}" class="small muted">Đang soạn tin…</div></td></tr>` : '');
    };
    const sec = day => {
      const xs = ts.filter(gp => ymd(gp.date) === day), urgent = day === tomorrow, dline = xs[0] && xs[0].deadlineAt;
      return `<div class="pm-day"><div class="pm-sec">Giao ${dl(day)}<span class="badge ${urgent ? 'red' : 'gray'}">Hạn gửi ${hm(dline)} ${dd(dline)}${urgent ? ' (hôm nay)' : ''}</span><span class="grow"></span><span class="muted small">${xs.length} NCC · ${money(xs.reduce((a, gp) => a + gp.totalAmount, 0))} đ</span>${canEdit && xs.length > 1 ? `<button class="btn sm" data-copyday="${day}" title="Sao chép tin của ${xs.length} nhà cung cấp (nối liền) và ghi đã gửi qua Zalo">Sao chép cả ngày & ghi đã gửi</button> <button class="btn sm" data-sentday="${day}">Ghi đã gửi cả ngày</button>` : ''}</div>
        <div class="table-wrap"><table class="dt pm-dt"><thead><tr><th>Nhà cung cấp</th><th>Loại</th><th>Gộp từ phiếu</th><th class="r">Dòng</th><th class="r">Tổng (đ)</th><th></th></tr></thead><tbody>${xs.map(row).join('')}</tbody></table></div></div>`;
    };
    body.innerHTML = `${d.pendingSlipCount ? `<div class="notice warn pm-note">${I('alert')}<div>${U.num(d.pendingSlipCount)} phiếu mua còn chờ duyệt – phần đó chưa hiện ở đây.</div></div>` : ''}
      <div class="notice info pm-note" style="margin-bottom:12px">${I('info')}<div>Mỗi dòng = 1 nhà cung cấp × 1 ngày giao, <strong>gộp mọi phần đã duyệt chưa gửi</strong> từ các phiếu → nhà cung cấp nhận 1 tin. Đã gửi rồi thì phần duyệt sau là <strong>Đơn bổ sung</strong> / <strong>Báo giảm</strong>. Xếp theo hạn gửi.</div></div>
      <div class="pm-days">${ts.length ? days.map(sec).join('') : `<div class="empty pm-pad">${I('ok')}<p class="mt">Không còn phần nào chờ gửi nhà cung cấp.</p></div>`}
      ${sent.length ? `<div class="pm-day"><div class="pm-sec">Đã gửi – chờ nhà cung cấp xác nhận</div><div class="table-wrap"><table class="dt pm-dt"><tbody>${sent.map(gp => `<tr><td><b>${esc(gp.supplierName || '')}</b> · ${dl(gp.date)} <span class="badge gray">${esc(gp.kindName || '')}</span><div class="small muted">${esc((gp.listPurchaseOrderNumber || []).join(', '))}${gp.sentAt ? ` · gửi ${U.dt(gp.sentAt)}${gp.sentChannelName ? ' qua ' + esc(gp.sentChannelName) : ''}${gp.sentByName ? ' · ' + esc(gp.sentByName) : ''}` : ''}</div></td>
        <td class="r" style="white-space:nowrap">${canEdit ? `<button class="btn sm primary" data-cf="${esc(gp.key)}">Nhà cung cấp đã xác nhận</button> <button class="btn sm danger" data-short="${esc(gp.key)}">Báo thiếu</button>` : ''}</td></tr>`).join('')}</tbody></table></div></div>` : ''}</div>`;
    const all = [...ts, ...sent], byKey = k => all.find(gp => gp.key === k);
    body.querySelectorAll('[data-tog]').forEach(b => b.onclick = () => { const k = b.dataset.tog; st.open.has(k) ? st.open.delete(k) : st.open.add(k); sendBody(el, f, body); });
    body.querySelectorAll('[data-msg]').forEach(b => b.onclick = () => msgModal(byKey(b.dataset.msg), canEdit && ts.includes(byKey(b.dataset.msg)) ? () => { st.send = null; st.plan = null; draw(el, f); } : null));
    body.querySelectorAll('[data-copyday]').forEach(b => b.onclick = () => copyAndMark(ts.filter(gp => ymd(gp.date) === b.dataset.copyday), () => { st.send = null; st.plan = null; draw(el, f); }));
    body.querySelectorAll('[data-xls]').forEach(b => b.onclick = () => Store.download('PurchaseOrder/ExportGroup?' + idsQ(byKey(b.dataset.xls).listPurchaseOrderId)));
    body.querySelectorAll('[data-sent]').forEach(b => b.onclick = () => sentModal([byKey(b.dataset.sent)], el, f));
    body.querySelectorAll('[data-sentday]').forEach(b => b.onclick = () => sentModal(ts.filter(gp => ymd(gp.date) === b.dataset.sentday), el, f));
    body.querySelectorAll('[data-cf]').forEach(b => b.onclick = () => {
      const gp = byKey(b.dataset.cf);
      UI.confirm(`Ghi <b>${esc(gp.supplierName)}</b> đã xác nhận đơn giao ${dl(gp.date)}?`, () => Promise.all(gp.listPurchaseOrderId.map(id => Store.act('PurchaseOrder/MarkSupplierConfirmed', { form: { Id: id } }))).then(rs => {
        if (rs.every(r => r.ok)) UI.toast('Đã ghi nhà cung cấp xác nhận', 'ok');
        st.send = null; draw(el, f);
      }), { ok: 'Đã xác nhận' });
    });
    body.querySelectorAll('[data-short]').forEach(b => b.onclick = () => shortModal(byKey(b.dataset.short), el, f));
  }
  // GOLIVE-1.3 (SCM-E10-1): sao chép tin + ghi đã gửi (Zalo) trong 1 lần bấm – một NCC (hộp tin nhắn) hoặc cả ngày (nối tin các NCC).
  const copyText = text => { try { return navigator.clipboard.writeText(text).then(() => true, () => false); } catch (_) { return Promise.resolve(false); } };
  function copyAndMark(list, after) {
    Promise.all(list.map(gp => Store.query('PurchaseOrder/GetGroupSendText?' + idsQ(gp.listPurchaseOrderId)))).then(xs => {
      const bad = xs.findIndex(x => !x.ok);
      if (bad >= 0) { UI.toast(xs[bad].message || 'Không soạn được tin', 'err'); return; }
      const text = xs.map(x => x.data.text).join('\n\n────────\n\n');
      copyText(text).then(ok => {
        if (!ok) { UI.modal({ title: 'Sao chép tin nhắn', body: `<textarea class="pm-msg" readonly>${esc(text)}</textarea><div class="small muted mt">Trình duyệt chặn sao chép tự động – chọn toàn bộ rồi sao chép, sau đó bấm Ghi đã gửi.</div>`, foot: '<button class="btn primary" data-close>Đóng</button>' }); return; }
        Promise.all(list.map(gp => Store.act('PurchaseOrder/MarkSentGroup', { json: { listPurchaseOrderId: gp.listPurchaseOrderId, channel: 'ZALO', note: '' }, quiet: true }))).then(rs => {
          const n = rs.filter(r => r.ok).length;
          UI.toast(`Đã sao chép tin và ghi đã gửi qua Zalo: ${n} / ${list.length} nhà cung cấp – dán vào Zalo để gửi`, n === list.length ? 'ok' : 'warn');
          after && after();
        });
      });
    });
  }
  function msgModal(gp, afterSent) {
    UI.modal({ title: 'Tin nhắn gửi ' + esc(gp.supplierName || ''), sub: `${esc(gp.kindName)} · giao ${dl(gp.date)}${gp.supplierPhone ? ' · ' + esc(gp.supplierPhone) : ''}${gp.supplierEmail ? ' · ' + esc(gp.supplierEmail) : ''}`,
      body: `<textarea class="pm-msg" id="pmMsg" readonly>Đang soạn tin…</textarea>`, foot: '<button class="btn" data-close>Đóng</button><button class="btn" id="pmCopy">Sao chép</button>' + (afterSent ? '<button class="btn primary" id="pmCopySent">Sao chép & ghi đã gửi (Zalo)</button>' : ''),
      onMount: (m, close) => {
        const cs = m.querySelector('#pmCopySent'); if (cs) cs.onclick = () => { close(); copyAndMark([gp], afterSent); };
        Store.query('PurchaseOrder/GetGroupSendText?' + idsQ(gp.listPurchaseOrderId)).then(x => { const t = m.querySelector('#pmMsg'); if (t) t.value = x.ok ? x.data.text : (x.message || 'Không soạn được tin'); });
        m.querySelector('#pmCopy').onclick = () => { const t = m.querySelector('#pmMsg'); t.select(); try { navigator.clipboard.writeText(t.value).then(() => UI.toast('Đã sao chép tin nhắn', 'ok'), () => { document.execCommand('copy'); UI.toast('Đã sao chép tin nhắn', 'ok'); }); } catch (_) { document.execCommand('copy'); UI.toast('Đã sao chép tin nhắn', 'ok'); } };
      } });
  }
  function sentModal(list, el, f) {
    const names = list.map(gp => esc(gp.supplierName || '')).join(', ');
    UI.modal({ title: 'Ghi đã gửi nhà cung cấp', size: 'sm', sub: `${names} · giao ${dl(list[0].date)}`,
      body: `<div class="field"><label>Gửi qua kênh</label><select class="input" id="pmCh"><option value="ZALO">Zalo</option><option value="EMAIL">Email</option><option value="PHONE">Điện thoại</option><option value="OTHER">Khác</option></select></div>
        <div class="field mt"><label>Ghi chú (không bắt buộc)</label><input class="input" id="pmNt" placeholder="vd: gửi file Excel qua Zalo cá nhân anh Tâm"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="pmSentOk">Ghi đã gửi</button>',
      onMount: (m, close) => m.querySelector('#pmSentOk').onclick = () => {
        const ch = m.querySelector('#pmCh').value, nt = m.querySelector('#pmNt').value.trim();
        close();
        Promise.all(list.map(gp => Store.act('PurchaseOrder/MarkSentGroup', { json: { listPurchaseOrderId: gp.listPurchaseOrderId, channel: ch, note: nt } }))).then(rs => {
          const ok = rs.filter(r => r.ok); if (ok.length) UI.toast(esc(ok.map(r => r.res.responseMessage).join(' · ')), 'ok');
          st.send = null; st.plan = null; draw(el, f);
        });
      } });
  }
  function shortModal(gp, el, f) {
    UI.modal({ title: 'Nhà cung cấp báo thiếu', sub: `${esc(gp.supplierName || '')} · giao ${dl(gp.date)} – phần thiếu hiện lại "thiếu" trên kế hoạch để lập phiếu mới (có thể nhà cung cấp khác)`,
      body: `<div class="field"><label>Nguyên liệu</label><select class="input" id="pmSl">${gp.listLine.map((l, i) => `<option value="${i}">${esc(l.ingredientName || '')} – đã đặt ${qty(l.quantity)} ${esc(l.unitName || '')}</option>`).join('')}</select></div>
        <div class="field mt"><label>Số nhà cung cấp giao được <span class="req">*</span></label><input class="input" id="pmSq" type="number" step="0.01" min="0"></div>
        <div class="field mt"><label>Lý do</label><input class="input" id="pmSr" placeholder="vd: hết hàng, chỉ giao được một phần"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn danger" id="pmShOk">Ghi báo thiếu</button>',
      onMount: (m, close) => m.querySelector('#pmShOk').onclick = () => {
        const l = gp.listLine[+m.querySelector('#pmSl').value], q = m.querySelector('#pmSq').value;
        if (q === '') { m.querySelector('#pmSq').focus(); return; }
        Store.act('PurchaseOrder/SupplierShort', { form: { PurchaseOrderLineId: l.purchaseOrderLineId, Quantity: q, Reason: m.querySelector('#pmSr').value.trim() } }).then(r => {
          if (!r.ok) return; close(); UI.toast(esc(r.res.responseMessage || 'Đã ghi'), 'ok'); st.send = null; st.plan = null; draw(el, f);
        });
      } });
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

  // Link cũ (thẻ việc / bot / dấu trang): Kế hoạch mua → tab Kế hoạch; Đề nghị mua → tab Phiếu mua; 4 mục duyệt mua cũ → Phê duyệt › Phiếu mua.
  APP.purchaseRedirect = id => {
    const typ = (hashParams().type || '');
    if (id === 'scm-requirement') return SCREEN + '?tab=plan';
    if (id === 'scm-pr') return SCREEN + '?tab=slips';
    if (id === 'wf-inbox' && ['scm-pr-l1', 'scm-pr-l2', 'scm-po', 'scm-po-director', 'scm-pr'].includes(typ)) return 'wf-inbox?type=' + APPROVAL;
    return null;
  };
})();

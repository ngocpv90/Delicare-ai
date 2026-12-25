/* RPT-1 (D-140) + RPT-2 (D-148): tab "Kết quả kinh doanh" trong Bảng điều hành (#/dash-exec?tab=pl&date=…) – mục quyền ẩn dash-pl (CEO, COO, FIN-IT, FIN-ACC).
 * Tháng = tháng của ngày đang chọn ở bộ lọc chung (D-139). RPT-2 – 5 khối theo mockup docs/frontend-handoff/assets/rpt-2/index.html:
 *  (a) thanh điều khiển: lớp Chính thức · AMIS / Tạm tính áp cho CẢ tab (lưu theo phiên), nhãn kỳ / sổ AMIS, menu "Thao tác ▾" (Nhập sổ AMIS chỉ quyền Nhập; Xuất Excel / In PDF theo quyền Xuất);
 *  (b) 6 thẻ + đường 12 tháng + ± tháng trước / cùng kỳ (màu theo tốt / xấu); (c) báo cáo KQKD một bảng (Tháng · % DT · Tháng trước · ± · Lũy kế · % DT, ▸ chi tiết khoản mục, ROA / ROE chân bảng);
 *  (d) cột phải Nhận xét · Đối chiếu · Cơ cấu giá vốn; (e) một biểu đồ xu hướng Chart.js (Giá trị / Tỷ lệ · 12 tháng / Theo quý); (f) phân tích dạng tab (khách · NVL theo nhóm · cơ cấu giá vốn).
 * Đơn vị triệu đồng 1 chữ số, rê chuột xem số đủ (D-140 f). API Dashboard/GetPl + Dashboard/GetPlReport tải song song MỘT lần; đổi lớp / mở dòng / đổi tab vẽ lại tại chỗ. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const nil = v => v === null || v === undefined || (typeof v === 'number' && isNaN(v));
  const f1 = v => (+v).toLocaleString('vi-VN', { minimumFractionDigits: 1, maximumFractionDigits: 1 }); // luôn 1 chữ số – cột số thẳng hàng (D-140 f)
  const trd = v => (nil(v) ? '–' : f1(v / 1e6));
  const full = v => (nil(v) ? '' : U.num(Math.round(v)) + ' đ');
  const pct = v => (nil(v) ? '–' : f1(v) + '%');
  const pctOf = (a, b) => (nil(a) || nil(b) || !b ? null : a / b * 100);
  const sum = a => { const v = a.filter(x => !nil(x)); return v.length ? v.reduce((s, x) => s + x, 0) : null; };
  const MEAL = { SANG: 'Sáng', TRUA: 'Trưa', TOI: 'Tối', DEM: 'Đêm', KHAC: 'Khác' };
  const MEAL_C = { SANG: '#E3B04B', TRUA: 'var(--net-fill,#4F6B1F)', TOI: '#8FB04A', DEM: '#2B6CB0', KHAC: '#9AA391' };
  const MIX_C = ['var(--net-fill,#4F6B1F)', '#8FB04A', '#E3B04B', '#2B6CB0', '#C05621', '#6B46C1', '#C9D4B5'];
  const DOT = { good: '#3F8A1C', warn: '#D69A12', bad: '#C8372A', err: '#C8372A', info: '#9AA391' };
  const mm = m => m.slice(5) + '/' + m.slice(0, 4);   // 08/2026
  const mT = m => 'T' + m.slice(5);                   // T07
  const mLab = m => m.slice(5) + '/' + m.slice(2, 4); // 08/26
  const monthName = mm; // hộp thoại nhập / xem sổ AMIS (RPT-1.2) dùng tên cũ

  // Trạng thái tab (lưu theo phiên – D-148 a): lớp số, dòng đang mở, kiểu xu hướng, tab phân tích.
  const KEY = 'dc.rpt2';
  const DEF = () => ({ layer: 'AMIS', mode: 'val', per: 'm', tab: 'rev', open: {} });
  const rs = (() => { try { return Object.assign(DEF(), JSON.parse(sessionStorage.getItem(KEY) || '{}')); } catch (e) { return DEF(); } })();
  const save = () => { try { sessionStorage.setItem(KEY, JSON.stringify(rs)); } catch (e) { /* trình duyệt chặn lưu – bỏ qua */ } };

  /** ± so kỳ: % thay đổi (chỉ tiêu tỷ lệ: điểm %); màu theo tốt / xấu – lower = số tăng là xấu (chi phí). */
  function chg(cur, base, opt = {}) {
    if (nil(cur) || nil(base)) return { t: '–', c: 'muted' };
    const d = opt.pts ? cur - base : base === 0 ? null : (cur - base) / Math.abs(base) * 100;
    if (nil(d)) return { t: '–', c: 'muted' };
    const c = Math.abs(d) < 0.05 ? 'muted' : (opt.lower ? d < 0 : d > 0) ? 'rp-good' : 'rp-bad';
    return { t: (d > 0 ? '+' : d < 0 ? '−' : '') + f1(Math.abs(d)) + (opt.pts ? ' điểm' : '%'), c };
  }
  /** Đường 12 tháng thu nhỏ (SVG nhẹ – không trục); tháng chưa có số = đứt đoạn. */
  function spark(vals, color) {
    const ys = vals.filter(v => !nil(v));
    if (ys.length < 2) return '<div class="rp-spk"></div>';
    const mn = Math.min(...ys), mx = Math.max(...ys), n = vals.length - 1 || 1, segs = [];
    let cur = [];
    vals.forEach((v, i) => { if (nil(v)) { if (cur.length) segs.push(cur); cur = []; } else cur.push(`${(i * 160 / n).toFixed(1)},${(31 - (v - mn) / (mx - mn || 1) * 27).toFixed(1)}`); });
    if (cur.length) segs.push(cur);
    return `<svg class="rp-spk" viewBox="0 0 160 34" preserveAspectRatio="none" aria-hidden="true">${segs.map(s => s.length > 1 ? `<polyline points="${s.join(' ')}" fill="none" style="stroke:${color}" stroke-width="2" stroke-linejoin="round" vector-effect="non-scaling-stroke"/>` : `<circle cx="${s[0].split(',')[0]}" cy="${s[0].split(',')[1]}" r="2" fill="${color}"/>`).join('')}</svg>`;
  }

  /** Truy cập số: S = chuỗi 12 tháng GetPlReport; E = chuỗi Tạm tính (tháng đang xem lấy từ thẻ GetPl – tính trực tiếp, mới nhất); ya = cùng kỳ. */
  function model(pl, rp) {
    const ser = rp.series || {}, ya = rp.yearAgo || {}, blank = () => (rp.months || []).map(() => null);
    const card = code => (pl.listCard || []).find(c => c.code === code) || {};
    const S = k => (ser[k] || blank()).slice();
    const E = code => { const a = S('EST_' + code), c = card(code); if (a.length && !nil(c.value)) a[a.length - 1] = c.value; return a; };
    return { S, E, card, ya: k => (nil(ya[k]) ? null : ya[k]) };
  }

  // ---------- (a) thanh điều khiển ----------
  function secBar(D) {
    const { pl } = D, P = Store.perm('dash-pl') || {}, amis = rs.layer === 'AMIS';
    const acts = [P.imp ? ['imp', 'upload', 'Nhập sổ AMIS', 'pri'] : null, ['amis', 'database', 'Xem số AMIS tháng'], ['rules', 'settings', 'Quy tắc phân loại'],
      P.exp ? '-' : null, P.exp ? ['xls', 'export', 'Xuất Excel'] : null, P.exp ? ['pdf', 'print', 'In PDF'] : null].filter(Boolean);
    return `<div class="rp-ttl"><b>Kết quả kinh doanh · tháng ${esc(mm(pl.month))}</b><div class="rp-desc">Đơn vị triệu đồng · rê chuột xem số đủ · so tháng ${esc(mm(pl.prevMonth))} và cùng kỳ ${esc(mm(pl.yearAgoMonth))}</div></div>
      <div class="seg" role="group" aria-label="Lớp số"><button class="seg-b ${amis ? 'on' : ''}" data-ly="AMIS" aria-pressed="${amis}">Chính thức · AMIS</button><button class="seg-b ${amis ? '' : 'on'}" data-ly="EST" aria-pressed="${!amis}">Tạm tính</button></div>
      <span class="rp-state ${pl.hasAmis ? 'ok' : 'wait'}">${pl.periodLocked ? '✓ Kỳ đã khóa' : 'Kỳ đang mở'} · ${pl.hasAmis ? 'đã nhập sổ AMIS' : 'chưa nhập sổ AMIS'}</span>
      <div class="rp-act"><button class="btn" data-menu aria-haspopup="menu" aria-expanded="false">Thao tác ▾</button><div class="rp-menu" role="menu">${acts.map(a => a === '-' ? '<div class="rp-sep" role="separator"></div>' : `<button role="menuitem" class="${a[3] || ''}" data-act="${a[0]}">${I(a[1])}<span>${a[2]}</span></button>`).join('')}</div></div>`;
  }

  // ---------- (b) 6 thẻ chỉ số ----------
  function kpis(D) {
    const { pl } = D, M = D.M, amis = rs.layer === 'AMIS', prevLab = 'so ' + mT(pl.prevMonth);
    let list;
    if (amis) {
      const it = (name, key, color, lower) => { const a = M.S('AMIS_' + key); return { name, color, lower, unit: 'VND', a, v: a[a.length - 1], p: a[a.length - 2], y: M.ya('AMIS_' + key) }; };
      const R = M.S('AMIS_REVENUE'), mg = M.S('AMIS_PROFIT_BEFORE_TAX').map((v, i) => pctOf(v, R[i]));
      list = [it('Doanh thu', 'REVENUE', 'var(--net-fill,#4F6B1F)'), it('Giá vốn hàng bán', 'COGS', '#C05621', true), it('Lợi nhuận gộp', 'GROSS_PROFIT', '#2F855A'),
        it('CP bán hàng & quản lý', 'SELLING_ADMIN', '#B7791F', true), it('Lợi nhuận trước thuế', 'PROFIT_BEFORE_TAX', '#2B6CB0'),
        { name: 'Biên LN trước thuế', color: '#6B46C1', unit: 'PCT', a: mg, v: mg[mg.length - 1], p: mg[mg.length - 2], y: pctOf(M.ya('AMIS_PROFIT_BEFORE_TAX'), M.ya('AMIS_REVENUE')) }];
    } else {
      const it = (name, code, color, lower, unit = 'VND') => { const c = M.card(code); return { name, color, lower, unit, a: M.E(code), v: c.value, p: c.prev, y: c.yearAgo, note: c.note }; };
      list = [it('Doanh thu', 'PL_EST_REVENUE', 'var(--net-fill,#4F6B1F)'), it('Nguyên vật liệu', 'PL_EST_FOOD_COST', '#C05621', true), it('Lãi gộp theo NVL', 'PL_EST_FOOD_MARGIN', '#2F855A'),
        it('% NVL / doanh thu', 'PL_EST_FOOD_PCT', '#B7791F', true, 'PCT'), it('Bao bì', 'PL_EST_PACKAGING', '#2B6CB0', true), it('Số suất', 'PL_EST_MEALS', '#6B46C1', false, 'MEAL')];
    }
    return list.map(k => {
      const pts = k.unit === 'PCT', fmt = v => (nil(v) ? '–' : pts ? f1(v) + '%' : k.unit === 'MEAL' ? U.num(v) : trd(v));
      const tipOf = v => (nil(v) ? '' : k.unit === 'VND' ? full(v) : k.unit === 'MEAL' ? U.num(v) + ' suất' : fmt(v));
      const d1 = chg(k.v, k.p, { pts, lower: k.lower }), d2 = chg(k.v, k.y, { pts, lower: k.lower });
      return `<div class="card rp-k"${k.note ? ` title="${esc(k.note)}"` : ''}><div class="rp-kl">${esc(k.name)}</div>
        ${nil(k.v) ? `<div class="rp-kv none">${amis ? 'Chờ số AMIS' : '–'}</div>${amis ? '<div class="rp-kh">Có sau khi Kế toán nhập sổ AMIS tháng này (Thao tác ▾ › Nhập sổ AMIS)</div>' : ''}`
          : `<div class="rp-kv" title="${esc(tipOf(k.v))}">${esc(fmt(k.v))}${k.unit === 'VND' ? '<small>trđ</small>' : k.unit === 'MEAL' ? '<small>suất</small>' : ''}</div>`}
        ${spark(k.a, k.color)}
        ${nil(k.v) ? '' : `<div class="rp-kd"><span class="${d1.c}" title="${esc(mm(pl.prevMonth) + ': ' + tipOf(k.p))}">${d1.t} ${esc(prevLab)}</span><span class="${d2.c}" title="${esc(mm(pl.yearAgoMonth) + ': ' + (tipOf(k.y) || 'chưa có số'))}">${d2.t} cùng kỳ</span></div>`}</div>`;
    }).join('');
  }

  // ---------- (c) báo cáo KQKD một bảng ----------
  function plRows(D) {
    const st = D.rp.statement || [], by = c => st.find(l => l.code === c) || { code: c, name: c };
    const items = acc => st.filter(l => l.code.startsWith('PL_AMIS_I' + acc + '_') && (!nil(l.month) || !nil(l.prevMonth) || !nil(l.ytd)));
    const sub = (code, acc, lower) => { const l = by(code); return { key: code, name: l.name, acc, lower, m: l.month, p: l.prevMonth, y: l.ytd, kids: items(acc).map(i => ({ name: i.name, lower, m: i.month, p: i.prevMonth, y: i.ytd })) }; };
    const top = (code, name, cls, lower, kids) => { const l = by(code); return { key: code, name, cls, lower, m: l.month, p: l.prevMonth, y: l.ytd, kids }; };
    const oi = by('OTHER_INCOME'), oe = by('OTHER_EXPENSE'), net = (a, b) => (nil(a) && nil(b) ? null : (a || 0) - (b || 0));
    return [
      top('REVENUE', 'Doanh thu bán hàng', 'tot'),
      top('COGS', 'Giá vốn hàng bán', '', true, [sub('ACC_621', '621', true), sub('ACC_622', '622', true), sub('ACC_627', '627', true)]),
      top('GROSS_PROFIT', 'Lợi nhuận gộp', 'tot'),
      top('SELLING_ADMIN', 'Chi phí bán hàng & quản lý', '', true, [sub('ACC_641', '641', true), sub('ACC_642', '642', true)]),
      Object.assign(top('NET_OPERATING', 'Lợi nhuận thuần', 'tot'), { tip: 'Lợi nhuận thuần từ hoạt động kinh doanh' }),
      { key: 'OTH', name: 'Thu nhập − chi phí khác', tip: 'Thu nhập khác (TK 711) − chi phí khác (TK 811)', cls: '', m: net(oi.month, oe.month), p: net(oi.prevMonth, oe.prevMonth), y: net(oi.ytd, oe.ytd), kids: [sub('OTHER_INCOME', '711', false), sub('OTHER_EXPENSE', '811', true)] },
      top('PROFIT_BEFORE_TAX', 'Lợi nhuận trước thuế', 'key'),
    ];
  }
  const keysOf = rows => rows.flatMap(r => ((r.kids || []).length ? [r.key].concat(keysOf(r.kids)) : []));
  function flat(rows) {
    const out = [];
    const walk = (r, depth) => { const has = (r.kids || []).length > 0, o = has && !!rs.open[r.key]; out.push(Object.assign({}, r, { has, o, depth })); if (o) r.kids.forEach(k => walk(k, depth + 1)); };
    rows.forEach(r => walk(r, 0));
    return out;
  }
  function rowHtml(r, rev, revY) {
    const u = r.unit || 'VND', pts = u === 'PCT', c = chg(r.m, r.p, { lower: r.lower, pts });
    const f = v => (u === 'PCT' ? pct(v) : u === 'MEAL' ? (nil(v) ? '–' : U.num(v)) : trd(v)), t = v => (u === 'VND' ? full(v) : '');
    const share = v => (u === 'VND' ? pct(pctOf(v, rev)) : ''), shareY = v => (u === 'VND' ? pct(pctOf(v, revY)) : '');
    return `<tr class="lv${r.depth || 0} ${r.cls || ''} ${r.has ? 'exp' : ''}"${r.has ? ` data-tg="${esc(r.key)}" tabindex="0" aria-expanded="${r.o}"` : ''}><td${r.tip ? ` title="${esc(r.tip)}"` : ""}>${r.has ? `<span class="rp-car">${r.o ? '▾' : '▸'}</span>` : ''}${esc(r.name)}${r.acc ? `<span class="rp-acc">TK ${esc(r.acc)}</span>` : ''}</td>
      <td class="num" title="${esc(t(r.m))}">${f(r.m)}</td><td class="num mut">${share(r.m)}</td><td class="num mut" title="${esc(t(r.p))}">${f(r.p)}</td><td class="num ${c.c}">${c.t}</td><td class="num" title="${esc(t(r.y))}">${f(r.y)}</td><td class="num mut">${shareY(r.y)}</td></tr>`;
  }
  function secTable(D) {
    const { pl, rp } = D, amis = rs.layer === 'AMIS';
    const head = `<thead><tr><th>Chỉ tiêu</th><th class="num">Tháng ${esc(mm(pl.month))}</th><th class="num">% DT</th><th class="num">Tháng ${esc(pl.prevMonth.slice(5))}</th><th class="num">± so ${esc(mT(pl.prevMonth))}</th><th class="num">Lũy kế ${esc(String(rp.year))}</th><th class="num">% DT</th></tr></thead>`;
    if (amis) {
      const st = rp.statement || [], tree = plRows(D), keys = keysOf(tree), allOpen = keys.length && keys.every(k => rs.open[k]);
      const g = c => (st.find(l => l.code === c) || {}).month, rev = tree[0];
      const has = rp.hasAmis || st.some(l => !nil(l.ytd));
      return `<div class="rp-hd"><div><b>Báo cáo kết quả kinh doanh</b><div class="rp-desc">Tháng · tháng trước · lũy kế năm trên một bảng · bấm ▸ xem chi tiết khoản mục</div></div>${has ? `<button class="btn sm" data-all>${allOpen ? 'Thu gọn chi tiết' : 'Mở tất cả chi tiết'}</button>` : ''}</div>
        ${D.rpErr ? `<div class="notice warn m">${esc(D.rpErr)}</div>` : !has ? `<div class="notice info m">${I('help')}<div><div>Tháng ${esc(mm(pl.month))} chưa nhập sổ AMIS – Kế toán bấm <b>Thao tác ▾ › Nhập sổ AMIS</b>. Trong lúc chờ, chuyển sang lớp <b>Tạm tính</b> để xem số Delicare tự tính.</div></div></div>` : `<div class="rp-tw"><table class="rp-tb">${head}<tbody>${flat(tree).map(r => rowHtml(r, rev.m, rev.y)).join('')}</tbody></table></div>
        <div class="rp-foot"><span>ROA tháng <b>${pct(g('ROA'))}</b> (quy năm ≈ ${pct(g('ROA_Y'))})</span><span>ROE tháng <b>${pct(g('ROE'))}</b> (quy năm ≈ ${pct(g('ROE_Y'))})</span><span class="muted">Theo quý: Xu hướng › Theo quý</span></div>`}`;
    }
    // Lớp Tạm tính: bảng rút gọn các chỉ tiêu Delicare có (D-148 c).
    const c = D.M.card, ytd = code => { const a = D.M.E(code); return sum((rp.months || []).map((m, i) => (m.slice(0, 4) === String(rp.year) ? a[i] : null))); };
    const r = (code, name, cls, lower, unit = 'VND') => { const k = c(code); return { name, cls, lower, unit, m: k.value, p: k.prev, y: unit === 'PCT' ? pctOf(ytd('PL_EST_FOOD_COST'), ytd('PL_EST_REVENUE')) : ytd(code) }; };
    const rows = [r('PL_EST_REVENUE', 'Doanh thu (tạm tính)', 'tot'), r('PL_EST_FOOD_COST', 'Nguyên vật liệu', '', true), r('PL_EST_FOOD_MARGIN', 'Lãi gộp theo nguyên vật liệu', 'key'),
      r('PL_EST_PACKAGING', 'Bao bì', '', true), r('PL_EST_FOOD_PCT', '% nguyên vật liệu / doanh thu', '', true, 'PCT'), r('PL_EST_MEALS', 'Số suất', '', false, 'MEAL')];
    return `<div class="rp-hd"><div><b>Kết quả tạm tính (Delicare)</b><div class="rp-desc">Doanh thu theo bảng kê / đơn, nguyên vật liệu xuất kho, bao bì – cập nhật hằng ngày · báo cáo đầy đủ ở lớp Chính thức · AMIS</div></div></div>
      <div class="rp-tw"><table class="rp-tb">${head}<tbody>${rows.map(x => rowHtml(x, rows[0].m, rows[0].y)).join('')}</tbody></table></div>`;
  }

  // ---------- (d) cột phải ----------
  const noteBox = (title, list, empty) => `<section class="card rp-box"><b>${title}</b>${list.length ? list.map(c => `<div class="rp-note"><span class="rp-dot" style="background:${DOT[c.level] || DOT.info}"></span><span>${esc(c.text)}</span></div>`).join('') : `<div class="small muted mt">${empty}</div>`}</section>`;
  const topN = (list, n, label) => { const rest = list.slice(n); return rest.length ? list.slice(0, n).concat([{ item: rest.length + ' ' + label, account: '', value: rest.reduce((s, x) => s + (x.value || 0), 0), other: true }]) : list; };
  function secSide(D) {
    const { pl, rp } = D, amis = rs.layer === 'AMIS', mon = esc(mm(pl.month));
    let mix, title, subTxt;
    if (amis) {
      const cogs = (D.M.S('AMIS_COGS'))[11], rev = (D.M.S('AMIS_REVENUE'))[11];
      // Khung tóm tắt: NVL trực tiếp (621) gộp một khoản + nhân công (622) + từng khoản 627 – như mockup; chi tiết nhóm NVL ở tab Cơ cấu giá vốn.
      const cm = (rp.cogsMix || []).filter(x => x.value > 0), nvl = cm.filter(x => x.account === '621');
      const grouped = (nvl.length ? [{ item: 'Nguyên vật liệu trực tiếp', account: '621', value: U.sum(nvl, 'value') }] : []).concat(cm.filter(x => x.account !== '621')).sort((x, y) => y.value - x.value);
      mix = topN(grouped, 6, 'khoản khác'); title = 'Cơ cấu giá vốn';
      subTxt = nil(cogs) ? 'Có sau khi nhập sổ AMIS tháng ' + mon : `${trd(cogs)} trđ = ${pct(pctOf(cogs, rev))} doanh thu`;
    } else {
      mix = topN((pl.listGroup || []).filter(g => g.value > 0).map(g => ({ item: g.group, value: g.value })), 6, 'nhóm khác'); title = 'Cơ cấu nguyên vật liệu';
      subTxt = mix.length ? `${trd(U.sum(mix, 'value'))} trđ xuất kho tháng ${mon} (tạm tính)` : 'Chưa có phiếu xuất kho tháng ' + mon;
    }
    const tot = U.sum(mix, 'value') || 1;
    return noteBox('Nhận xét tháng', rp.comments || [], 'Chưa có nhận xét cho tháng này.')
      + noteBox('Đối chiếu số liệu', rp.checks || [], rp.hasAmis ? 'Không có điểm cần soát.' : 'Có sau khi nhập sổ AMIS tháng ' + mon + '.')
      + `<section class="card rp-box"><b>${title}</b><div class="rp-desc">${subTxt}</div>${mix.length ? `<div class="rp-bar100">${mix.map((x, i) => `<span title="${esc(x.item)} · ${trd(x.value)} trđ · ${pct(x.value / tot * 100)}" style="flex:${x.value};background:${MIX_C[i % MIX_C.length]}"></span>`).join('')}</div>
        ${mix.map((x, i) => `<div class="rp-mix"><span class="sw" style="background:${MIX_C[i % MIX_C.length]}"></span><span class="nm" title="${esc(x.item)}">${esc(x.item)}</span><span class="num" title="${esc(full(x.value))}">${trd(x.value)}</span><span class="pc">${pct(x.value / tot * 100)}</span></div>`).join('')}` : ''}</section>`;
  }

  // ---------- (e) xu hướng – một biểu đồ Chart.js kết hợp ----------
  function secTrend(D) {
    const { rp } = D, amis = rs.layer === 'AMIS', ms = rp.months || [], M = D.M;
    const src = amis ? { R: M.S('AMIS_REVENUE'), C: M.S('AMIS_COGS'), G: M.S('AMIS_GROSS_PROFIT'), X: M.S('AMIS_SELLING_ADMIN'), B: M.S('AMIS_PROFIT_BEFORE_TAX') }
      : { R: M.E('PL_EST_REVENUE'), C: M.E('PL_EST_FOOD_COST'), G: M.E('PL_EST_FOOD_MARGIN'), X: M.E('PL_EST_PACKAGING'), B: M.E('PL_EST_FOOD_MARGIN') };
    let labels = ms.map(mLab), agg = a => a;
    if (rs.per === 'q') {
      const qk = m => 'Q' + Math.ceil(+m.slice(5) / 3) + '/' + m.slice(2, 4), keys = [...new Set(ms.map(qk))];
      const idx = keys.map(k => ms.map((m, i) => (qk(m) === k ? i : -1)).filter(i => i >= 0));
      const n = idx.map(ix => ix.filter(i => !nil(src.R[i]) && src.R[i] !== 0).length), keep = idx.map((ix, j) => j).filter(j => n[j] > 0);
      agg = a => keep.map(j => sum(idx[j].map(i => a[i])));
      labels = keep.map(j => (n[j] < 3 ? `${keys[j]} (${n[j]} th)` : keys[j]));
    }
    const A = { R: agg(src.R), C: agg(src.C), G: agg(src.G), X: agg(src.X), B: agg(src.B) }, ratio = (a, b) => a.map((v, i) => { const p = pctOf(v, b[i]); return nil(p) ? null : Math.round(p * 10) / 10; });
    const val = rs.mode === 'val', per = rs.per === 'm' ? '12 tháng gần nhất' : 'theo quý';
    const series = val
      ? [{ name: 'Doanh thu', type: 'bar', color: 'var(--net-fill,#4F6B1F)', values: A.R }, { name: amis ? 'Giá vốn hàng bán' : 'Nguyên vật liệu', type: 'bar', color: '#C05621', values: A.C },
        { name: (amis ? 'Lợi nhuận trước thuế' : 'Lãi gộp theo NVL') + ' (trục phải)', type: 'line', axis: 'right', color: '#2B6CB0', values: A.B }]
      : amis ? [{ name: 'Biên lợi nhuận gộp', color: '#2F855A', values: ratio(A.G, A.R) }, { name: '% CP bán hàng & quản lý / DT', color: '#B7791F', values: ratio(A.X, A.R) }, { name: 'Biên lợi nhuận trước thuế', color: '#2B6CB0', values: ratio(A.B, A.R) }]
        : [{ name: '% NVL / doanh thu', color: '#C05621', values: ratio(A.C, A.R) }, { name: 'Biên lãi gộp theo NVL', color: '#2F855A', values: ratio(A.G, A.R) }, { name: '% bao bì / doanh thu', color: '#2B6CB0', values: ratio(A.X, A.R) }];
    const desc = val ? `${amis ? 'Doanh thu, giá vốn (cột, trục trái) và lợi nhuận trước thuế (đường, trục phải)' : 'Doanh thu, nguyên vật liệu (cột) và lãi gộp theo NVL (đường, trục phải) – tạm tính'} ${per} · rê chuột xem số đủ`
      : `Tỷ lệ trên doanh thu ${per}${amis ? ' · % GVHB / DT = 100% − biên lợi nhuận gộp' : ' – tạm tính'}`;
    return `<div class="rp-hd0"><div><b>Xu hướng</b><div class="rp-desc">${esc(desc)}</div></div>
      <div class="rp-tg"><div class="seg" role="group" aria-label="Giá trị hay tỷ lệ"><button class="seg-b ${val ? 'on' : ''}" data-mode="val">Giá trị</button><button class="seg-b ${val ? '' : 'on'}" data-mode="rat">Tỷ lệ</button></div>
      <div class="seg" role="group" aria-label="Theo tháng hay quý"><button class="seg-b ${rs.per === 'm' ? 'on' : ''}" data-per="m">12 tháng</button><button class="seg-b ${rs.per === 'q' ? 'on' : ''}" data-per="q">Theo quý</button></div></div></div>
      ${UI.chart({ type: val ? 'combo' : 'line', title: 'Xu hướng kết quả kinh doanh', labels, series, unit: val ? 'đ' : '', pct: !val, h: 280 })}`;
  }

  // ---------- (f) phân tích chi tiết dạng tab ----------
  function tabRev(D) {
    const { pl } = D, rows = pl.listRevenue || [], tot = U.sum(rows, 'total'), prevTot = U.sum(rows, 'prev'), unconf = rows.filter(r => r.unconfirmed).length;
    if (!rows.length) return '<div class="muted small m">Tháng này chưa có doanh thu suất (đơn chưa đối soát / chưa có giá vốn suất).</div>';
    const order = ['SANG', 'TRUA', 'TOI', 'DEM', 'KHAC'], used = order.filter(k => rows.some(r => (r.byMeal || {})[k] > 0));
    const ch = r => (r.prev ? chg(r.total, r.prev) : { t: 'mới', c: 'muted' });
    return `<div class="rp-tw"><table class="rp-tb"><thead><tr><th>Khách hàng</th><th style="width:30%">Cơ cấu bữa</th><th class="num">Suất</th><th class="num">Doanh thu</th><th class="num">% tổng</th><th class="num">± so ${esc(mT(pl.prevMonth))}</th></tr></thead><tbody>
      ${rows.map(r => { const c = ch(r), bm = r.byMeal || {}; return `<tr><td><b>${esc(r.customerName || '')}</b>${r.unconfirmed ? '<span class="rp-pill">chưa xác nhận</span>' : ''}</td>
        <td><div class="rp-split">${order.filter(k => bm[k] > 0).map(k => `<span title="${esc(MEAL[k])} ${U.num(bm[k] / (r.total || 1) * 100, 0)}% · ${trd(bm[k])} trđ" style="flex:${bm[k]};background:${MEAL_C[k]}"></span>`).join('')}</div></td>
        <td class="num">${U.num(r.meals)}</td><td class="num" title="${esc(full(r.total))}"><b>${trd(r.total)}</b></td><td class="num mut">${pct(pctOf(r.total, tot))}</td><td class="num ${c.c}" title="${esc(mm(pl.prevMonth) + ': ' + full(r.prev || 0))}">${c.t}</td></tr>`; }).join('')}</tbody>
      <tfoot><tr class="tot"><td>Cả tháng${unconf ? ` <span class="small muted">(${unconf} khách chưa xác nhận)</span>` : ''}</td><td></td><td class="num">${U.num(U.sum(rows, 'meals'))}</td><td class="num" title="${esc(full(tot))}">${trd(tot)}</td><td class="num">100%</td><td class="num ${chg(tot, prevTot).c}">${prevTot ? chg(tot, prevTot).t : '–'}</td></tr></tfoot></table></div>
      <div class="rp-leg">${used.map(k => `<span><i style="background:${MEAL_C[k]}"></i>${MEAL[k]}</span>`).join('')}${pl.customerGroupNote ? `<span class="muted">${esc(pl.customerGroupNote)}</span>` : ''}</div>`;
  }
  function groupsTop(pl) {
    const TOP = 12, all = pl.listGroup || [], rest = all.slice(TOP);
    return rest.length ? all.slice(0, TOP).concat([{ group: rest.length + ' nhóm khác', value: U.sum(rest, 'value'), prev: U.sum(rest, 'prev'), cumPct: 100, other: true }]) : all;
  }
  function tabNvl(D) {
    const { pl } = D, gs = groupsTop(pl), mx = Math.max(1, ...gs.map(g => Math.max(g.value || 0, g.prev || 0)));
    if (!gs.length) return '<div class="muted small m">Chưa có phiếu xuất kho nguyên vật liệu trong 2 tháng.</div>';
    const m = pl.month.slice(5), p = pl.prevMonth.slice(5);
    return `<div class="rp-tw"><table class="rp-tb"><thead><tr><th>Nhóm nguyên liệu</th><th style="width:34%">Tháng ${m} so tháng ${p}</th><th class="num">Tháng ${m}</th><th class="num">Tháng ${p}</th><th class="num">±</th><th class="num">% lũy kế</th></tr></thead><tbody>
      ${gs.map(g => { const c = g.prev ? chg(g.value, g.prev, { lower: true }) : { t: '–', c: 'muted' }; return `<tr class="${g.cumPct > 80.5 || g.other ? 'dim' : ''}"><td>${esc(g.group)}</td>
        <td><div class="rp-pair"><span class="p" style="width:${(g.prev / mx * 100).toFixed(1)}%"></span><span class="c" style="width:${(g.value / mx * 100).toFixed(1)}%"></span></div></td>
        <td class="num" title="${esc(full(g.value))}"><b>${trd(g.value)}</b></td><td class="num mut" title="${esc(full(g.prev))}">${trd(g.prev)}</td><td class="num ${c.c}">${c.t}</td><td class="num">${pct(g.cumPct)}</td></tr>`; }).join('')}</tbody></table></div>
      <div class="rp-leg"><span>Thanh đậm = tháng ${m}, thanh nhạt = tháng ${p} · dòng mờ = ngoài 80% chi phí · xuất kho × giá lô (không gồm bao bì)</span><button class="btn sm" data-heat>${I('chart')} Xem 12 tháng</button></div>`;
  }
  function tabCogs(D) {
    const { rp } = D, list = (rp.cogsMix || []).filter(x => x.value !== 0), tot = U.sum(list, 'value'), rev = D.M.S('AMIS_REVENUE')[11];
    if (!list.length) return `<div class="muted small m">Cơ cấu giá vốn có sau khi Kế toán nhập sổ AMIS tháng ${esc(mm(rp.month))} (sổ 621, 622, 627).</div>`;
    const rows = topN(list, 15, 'khoản khác'), mx = Math.max(...rows.map(x => x.value));
    return `<div class="rp-tw"><table class="rp-tb"><thead><tr><th>Khoản mục giá vốn</th><th>Tài khoản</th><th style="width:30%"></th><th class="num">Tháng ${esc(rp.month.slice(5))}</th><th class="num">% GVHB</th><th class="num">% DT</th></tr></thead><tbody>
      ${rows.map((x, i) => `<tr class="${x.other ? 'dim' : ''}"><td>${esc(x.item)}</td><td class="mut">${esc(x.account || '')}</td><td><div class="rp-wide"><div style="width:${(x.value / mx * 100).toFixed(1)}%;background:${MIX_C[Math.min(i, MIX_C.length - 1)]}"></div></div></td>
        <td class="num" title="${esc(full(x.value))}"><b>${trd(x.value)}</b></td><td class="num">${pct(pctOf(x.value, tot))}</td><td class="num mut">${pct(pctOf(x.value, rev))}</td></tr>`).join('')}</tbody>
      <tfoot><tr class="tot"><td>Giá vốn hàng bán</td><td></td><td></td><td class="num" title="${esc(full(tot))}">${trd(tot)}</td><td class="num">100%</td><td class="num">${pct(pctOf(tot, rev))}</td></tr></tfoot></table></div>`;
  }
  function secTabs(D) {
    const tabs = [['rev', 'Doanh thu theo khách'], ['nvl', 'Nguyên vật liệu theo nhóm'], ['cogs', 'Cơ cấu giá vốn']];
    const body = rs.tab === 'nvl' ? tabNvl(D) : rs.tab === 'cogs' ? tabCogs(D) : tabRev(D);
    return `<div class="rp-tabs" role="tablist">${tabs.map(([k, t]) => `<button role="tab" aria-selected="${rs.tab === k}" class="${rs.tab === k ? 'on' : ''}" data-tab="${k}">${t}</button>`).join('')}</div><div role="tabpanel">${body}</div>`;
  }
  /** Hộp thoại NVL theo nhóm 12 tháng – màu nhiệt theo giá trị (thay bảng 12 tháng cũ cuối trang). */
  function heat(pl) {
    const all = pl.listGroupMonth || [], rest = all.slice(15), ms = pl.months || [];
    const gm = rest.length ? all.slice(0, 15).concat([{ group: rest.length + ' nhóm khác', values: ms.map((m, i) => rest.reduce((s, g) => s + (g.values[i] || 0), 0)), other: true }]) : all;
    const mx = Math.max(1, ...gm.filter(g => !g.other).flatMap(g => g.values));
    const cell = v => { if (!v) return '<td class="num mut">–</td>'; const a = Math.min(1, v / mx); return `<td class="num" title="${esc(full(v))}" style="background:rgba(79,107,31,${(0.06 + 0.6 * a).toFixed(2)});${a > 0.55 ? 'color:#fff' : ''}">${trd(v)}</td>`; };
    UI.modal({ title: 'Nguyên vật liệu theo nhóm – 12 tháng (triệu đồng)', size: 'lg', foot: '<button class="btn" data-close>Đóng</button>',
      body: gm.length ? `<p class="small muted">Xuất kho × giá lô, không gồm bao bì · màu càng đậm = chi phí càng lớn · rê chuột xem số đủ.</p><div class="rp-tw"><table class="rp-tb rp-heat"><thead><tr><th>Nhóm</th>${ms.map(m => `<th class="num">${esc(mLab(m))}</th>`).join('')}</tr></thead><tbody>
        ${gm.map(g => `<tr class="${g.other ? 'dim' : ''}"><td>${esc(g.group)}</td>${g.values.map(cell).join('')}</tr>`).join('')}</tbody>
        <tfoot><tr class="tot"><td>Tổng</td>${ms.map((m, i) => `<td class="num">${trd(all.reduce((s, g) => s + (g.values[i] || 0), 0))}</td>`).join('')}</tr></tfoot></table></div>` : '<div class="muted">Chưa có dữ liệu 12 tháng.</div>' });
  }

  // ---------- vẽ + sự kiện ----------
  function draw(el, D) {
    el.innerHTML = `<div class="rp2">
      <section class="card rp-bar">${secBar(D)}</section>
      <div class="rp-kpis">${kpis(D)}</div>
      <div class="rp-main"><section class="card rp-pl" data-sec="pl">${secTable(D)}</section><aside class="rp-side" data-sec="side">${secSide(D)}</aside></div>
      <section class="card rp-trend" data-sec="trend">${secTrend(D)}</section>
      <section class="card rp-ana" data-sec="ana">${secTabs(D)}</section></div>`;
    const sec = (k, html) => { const h = el.querySelector(`[data-sec="${k}"]`); if (h) h.innerHTML = html; };
    const menu = (open) => { const m = el.querySelector('.rp-menu'), b = el.querySelector('[data-menu]'); if (!m) return; m.classList.toggle('open', open); b.setAttribute('aria-expanded', String(open)); if (open) { const f = m.querySelector('button'); if (f) f.focus(); } };
    const toggleRow = k => { rs.open[k] = !rs.open[k]; save(); sec('pl', secTable(D)); const r = el.querySelector(`[data-tg="${k}"]`); if (r) r.focus(); };
    el.onclick = e => {
      const t = e.target.closest('[data-ly],[data-menu],[data-act],[data-tg],[data-all],[data-mode],[data-per],[data-tab],[data-heat]');
      if (!t || !el.contains(t)) return;
      const ds = t.dataset;
      if (ds.ly) { if (rs.layer !== ds.ly) { rs.layer = ds.ly; save(); draw(el, D); } }
      else if (t.hasAttribute('data-menu')) menu(!el.querySelector('.rp-menu').classList.contains('open'));
      else if (ds.act) {
        menu(false);
        if (ds.act === 'imp') importAmis(D.pl.month, D.reload);
        else if (ds.act === 'amis') amisView(D.pl.month);
        else if (ds.act === 'rules') rulesEdit();
        else if (ds.act === 'xls' || ds.act === 'pdf') Store.download('Dashboard/ExportPl', { month: D.pl.month, format: ds.act === 'xls' ? 'xlsx' : 'pdf' }); // RPT-1.4: xuất tab
      }
      else if (ds.tg) toggleRow(ds.tg);
      else if (t.hasAttribute('data-all')) { const keys = keysOf(plRows(D)), all = keys.every(k => rs.open[k]); rs.open = {}; if (!all) keys.forEach(k => { rs.open[k] = true; }); save(); sec('pl', secTable(D)); }
      else if (ds.mode) { rs.mode = ds.mode; save(); sec('trend', secTrend(D)); }
      else if (ds.per) { rs.per = ds.per; save(); sec('trend', secTrend(D)); }
      else if (ds.tab) { rs.tab = ds.tab; save(); sec('ana', secTabs(D)); const b = el.querySelector(`[data-tab="${ds.tab}"]`); if (b) b.focus(); }
      else if (t.hasAttribute('data-heat')) heat(D.pl);
    };
    el.onkeydown = e => {
      const r = e.target.closest && e.target.closest('[data-tg]');
      if (r && (e.key === 'Enter' || e.key === ' ')) { e.preventDefault(); toggleRow(r.dataset.tg); }
      else if (e.key === 'Escape' && el.querySelector('.rp-menu.open')) { menu(false); el.querySelector('[data-menu]').focus(); }
    };
  }
  // Bấm ra ngoài menu "Thao tác ▾" → đóng.
  document.addEventListener('click', e => { document.querySelectorAll('.rp-menu.open').forEach(m => { const box = m.parentElement; if (!box.contains(e.target)) { m.classList.remove('open'); const b = box.querySelector('[data-menu]'); if (b) b.setAttribute('aria-expanded', 'false'); } }); });

  function render(el, p) {
    const date = (p && p._date) || U.day(U.iso(new Date())), month = date.slice(0, 7);
    el.innerHTML = `<div class="card panel empty">${I('chart')}<h2 class="mt">Đang tính kết quả kinh doanh tháng ${esc(mm(month))}…</h2></div>`;
    Promise.all([Store.query('Dashboard/GetPl', { month, branchId: Store.ctx.branch || null }), Store.query('Dashboard/GetPlReport', { month })]).then(([x, y]) => {
      if (!el.isConnected) return;
      if (!x.ok || !x.data) { el.innerHTML = `<div class="notice warn">${I('alert')}<div>${esc(x.message || 'Không tải được kết quả kinh doanh')}</div></div>`; return; }
      const okRp = y && y.ok && y.data;
      const rp = okRp ? y.data : { month: x.data.month, year: +x.data.month.slice(0, 4), months: x.data.months || [], series: {}, yearAgo: {}, statement: [], quarters: [], cogsMix: [], comments: [], checks: [], hasAmis: false };
      const D = { pl: x.data, rp, rpErr: okRp ? '' : ((y && y.message) || 'Không tải được báo cáo kết quả kinh doanh'), reload: () => render(el, p) };
      D.M = model(D.pl, D.rp);
      draw(el, D);
    });
  }

  // ---------- RPT-1.2 (D-140 d): nhập sổ AMIS · xem số AMIS tháng · bảng quy tắc phân loại ----------
  const ACC = { 511: 'Doanh thu', 621: 'NVL trực tiếp', 622: 'Nhân công trực tiếp', 627: 'Sản xuất chung', 641: 'Bán hàng', 642: 'Quản lý doanh nghiệp', 711: 'Thu nhập khác', 811: 'Chi phí khác' };
  const MAIN = [['REVENUE', 'Doanh thu'], ['COGS', 'Giá vốn hàng bán'], ['GROSS_PROFIT', 'Lợi nhuận gộp'], ['SELLING_ADMIN', 'Chi phí bán hàng & quản lý'], ['NET_OPERATING', 'Lợi nhuận thuần'],
    ['OTHER_INCOME', 'Thu nhập khác'], ['OTHER_EXPENSE', 'Chi phí khác'], ['PROFIT_BEFORE_TAX', 'Lợi nhuận trước thuế'], ['ROA', 'ROA (theo tháng)'], ['ROE', 'ROE (theo tháng)']];
  function monthBody(d) {
    const mt = d.metrics || {}, items = d.listItem || [], un = d.listUnclassified || [];
    if (!Object.keys(mt).length && !items.length) return '<div class="muted">Tháng này chưa nhập sổ AMIS.</div>';
    return `<div class="small muted mb">${d.importedAt ? 'Nhập lúc ' + esc(U.dt(d.importedAt)) + (d.importedBy ? ' · ' + esc(d.importedBy) : '') : ''}${d.accounts && d.accounts.length ? ' · sổ: ' + esc(d.accounts.join(', ')) : ''}${d.periodLocked ? ' · kỳ đã khóa' : ''}</div>
      <div class="table-wrap"><table class="table dc-table"><tbody>${MAIN.filter(([k]) => mt[k] !== undefined).map(([k, n]) => `<tr><td>${esc(n)}</td><td class="num"><b>${k === 'ROA' || k === 'ROE' ? U.num(mt[k], 2) + '%' : U.num(Math.round(mt[k])) + ' đ'}</b></td></tr>`).join('')}</tbody></table></div>
      ${Object.keys(ACC).filter(a => items.some(i => i.account === a)).map(a => `<details class="mt"><summary><b>${a} ${esc(ACC[a])}</b> · ${U.num(Math.round(U.sum(items.filter(i => i.account === a), 'value')))} đ</summary><div class="table-wrap"><table class="table dc-table"><tbody>${items.filter(i => i.account === a).map(i => `<tr><td>${esc(i.item)}</td><td class="num">${U.num(Math.round(i.value))}</td></tr>`).join('')}</tbody></table></div></details>`).join('')}
      ${un.length ? `<div class="notice warn mt">${I('alert')}<div><b>${un.length} nhóm dòng chưa phân loại</b> (đang tính vào "khác") – thêm quy tắc ở <b style="display:inline">Quy tắc phân loại</b> rồi nhập lại sổ.</div></div><div class="table-wrap"><table class="table dc-table"><thead><tr><th>TK</th><th>Diễn giải</th><th>TK đối ứng</th><th class="num">Số dòng</th><th class="num">Số tiền</th></tr></thead><tbody>${un.slice(0, 200).map(u => `<tr><td>${esc(u.account)}</td><td>${esc(u.description || '')}</td><td>${esc(u.counterAccount || '')}</td><td class="num">${u.count}</td><td class="num">${U.num(Math.round(u.amount))}</td></tr>`).join('')}</tbody></table></div>` : '<div class="small muted mt">Mọi dòng đã phân loại.</div>'}`;
  }
  function amisView(month) {
    UI.modal({ title: 'Số AMIS tháng ' + esc(monthName(month)), size: 'lg', body: '<div id="rpAm" class="muted small">Đang tải…</div>', foot: '<button class="btn" data-close>Đóng</button>',
      onMount: m => Store.query('Dashboard/GetAmisMonth', { month }).then(x => { const b = m.querySelector('#rpAm'); if (b) b.innerHTML = x.ok && x.data ? monthBody(x.data) : esc(x.message || 'Không tải được'); }) });
  }
  // ---------- RPT-3 (D-155): hộp thoại "Nhập sổ AMIS" – bảng 9 sổ của tháng, kiểm tệp trước khi nhập, tệp mẫu, nhập lại = cập nhật ----------
  const BNM = k => (k === 'B01' ? 'B01-DN' : 'TK ' + k);
  const dm = s => { const d = new Date(s); return isNaN(d) ? '' : String(d.getDate()).padStart(2, '0') + '/' + String(d.getMonth() + 1).padStart(2, '0'); };
  function monthOpts(cur) {
    const out = [], d = new Date(); d.setDate(1);
    for (let i = 0; i < 15; i++) { const v = d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0'); out.push(v); d.setMonth(d.getMonth() - 1); }
    if (cur && !out.includes(cur)) out.unshift(cur);
    return out.map(v => `<option value="${v}" ${v === cur ? 'selected' : ''}>Tháng ${esc(mm(v))}</option>`).join('');
  }
  function importAmis(month, done) {
    const st = { month, books: null, files: [], check: null, pick: {}, result: null, busy: false, how: false, err: '' };
    UI.modal({ title: 'Nhập sổ AMIS',
      body: `<div class="ai3"><div class="ai3-hd"><select class="select" id="ai3M" aria-label="Tháng">${monthOpts(month)}</select><div class="ai3-prog" id="ai3P"></div></div>
        <div class="ai3-pick" id="ai3Drop"><div class="t"><b>Kéo thả tệp Excel xuất từ AMIS vào đây</b><br>Chọn nhiều tệp một lần · tệp được kiểm ngay, chưa lưu cho tới khi bấm Nhập</div><button class="btn" id="ai3Pick" type="button">Chọn tệp…</button><input type="file" id="ai3F" multiple accept=".xlsx" hidden></div>
        <div class="ai3-help">Chưa biết xuất?<button class="ai3-ln" id="ai3How" type="button" aria-expanded="false">Cách xuất từ AMIS ▾</button><button class="ai3-ln" data-tpl="LEDGER" type="button">⬇ Tệp mẫu sổ chi tiết</button><button class="ai3-ln" data-tpl="B01" type="button">⬇ Tệp mẫu B01-DN</button></div>
        <div class="ai3-howbox" id="ai3HowBox" hidden></div>
        <div id="ai3X"></div>
        <div class="ai3-tbl"><table><thead><tr><th>Sổ</th><th>Trạng thái</th><th>Tệp / nguồn</th><th class="n">Dòng</th></tr></thead><tbody id="ai3T"><tr><td colspan="4" class="muted small">Đang tải…</td></tr></tbody></table></div></div>`,
      foot: '<span class="ai3-fs" id="ai3Fs"></span><span class="ai3-ft"><button class="btn" data-close>Đóng</button><button class="btn primary" id="ai3Go" disabled>Nhập</button></span>',
      onMount: (m, close) => {
        const $ = s => m.querySelector(s);
        m.classList.add('ai3-dlg');
        // Sổ → các tệp hợp lệ chứa sổ đó (tệp gộp nhiều TK ghim vào nhiều hàng).
        const cand = () => {
          const c = {};
          ((st.check && st.check.listFile) || []).forEach(f => (f.listBook || []).forEach(b => { if (b.ok) (c[b.book] = c[b.book] || []).push({ index: f.index, file: f.fileName, rows: b.rows }); }));
          return c;
        };
        const chosen = () => { const c = cand(), o = {}; Object.keys(c).forEach(k => { if (c[k].length === 1) o[k] = c[k][0]; else if (st.pick[k] !== undefined) o[k] = c[k].find(x => x.index === st.pick[k]); }); return o; };
        const prev = k => (st.books && st.books.listBook.find(b => b.book === k)) || {};
        const tag = (cls, t) => `<span class="ai3-tag t-${cls}">${t}</span>`;
        const row = b => {
          const k = b.book, c = cand()[k], ch = chosen()[k], done = st.result && (st.result.listResult || []).find(r => r.book === k && r.status === 'IMPORTED');
          let s, src, n = '';
          if (done) { s = tag('grn', '✓ Đã nhập'); src = `<span class="f">${esc(done.fileName || '')}</span> · vừa nhập`; n = done.rows; }
          else if (c && !st.result) {
            if (!ch) { s = tag('org', 'Trùng sổ'); src = `<span class="m">Có ở ${c.length} tệp – chọn 1 tệp bên trên</span>`; }
            else if (b.status === 'IMPORTED') { s = tag('org', 'Sẽ ghi đè'); src = `<span class="f">${esc(ch.file)}</span><span class="m" title="${esc('Bản đang dùng: ' + (b.file || '') + ' · ' + (b.importedBy || '') + (b.rows != null ? ' · ' + b.rows + ' dòng' : ''))}"> · thay bản ${esc(dm(b.importedAt))}</span>`; n = ch.rows; }
            else { s = tag('blu', 'Sẽ nhập'); src = `<span class="f">${esc(ch.file)}</span>`; n = ch.rows; }
          }
          else if (b.status === 'IMPORTED') { s = tag('grn', '✓ Đã nhập'); src = `${esc(dm(b.importedAt))}${b.importedBy ? ' · ' + esc(b.importedBy) : ''}${b.file ? `<div class="m">${esc(b.file)}</div>` : ''}`; n = b.rows; }
          else { s = b.required ? tag('red', 'Còn thiếu') : tag('gry', 'Không bắt buộc'); src = `<span class="m">${b.required ? 'Chưa có' : 'Chỉ nộp khi tháng có phát sinh'}</span>`; }
          return `<tr class="ai3-row"><td class="bk"><b>${esc(BNM(k))}</b> <span>${esc(b.name)}</span></td><td class="st">${s}</td><td class="src-c"><div class="ai3-src">${src}</div></td><td class="n">${n === null || n === undefined || n === '' ? (k === 'B01' && (done || c) ? '–' : '') : U.num(n)}</td></tr>`;
        };
        const draw = () => {
          const B = st.books; if (!B) return;
          const req = B.listBook.filter(b => b.required), opt = B.listBook.filter(b => !b.required), ch = chosen(), c = cand();
          $('#ai3T').innerHTML = req.map(row).join('') + `<tr class="ai3-grp"><td colspan="4">Nộp khi có phát sinh</td></tr>` + opt.map(row).join('');
          const has = b => b.status === 'IMPORTED' || (!st.result && ch[b.book]), ok = req.filter(has).length, old = req.filter(b => b.status === 'IMPORTED').length;
          const pct = x => Math.round(x * 100 / Math.max(1, req.length));
          $('#ai3P').innerHTML = `<span class="ai3-bar" aria-hidden="true"><i class="g" style="width:${pct(old)}%"></i><i class="b" style="width:${pct(ok - old)}%"></i></span><span><b>${ok} / ${req.length}</b> sổ bắt buộc ${!st.result && Object.keys(ch).length ? '(sau khi nhập)' : 'đã có'}</span>${B.periodLocked ? '<span class="ai3-lock">Kỳ đã khóa</span>' : ''}`;
          // Khối trên bảng: kết quả · tệp không dùng được · trùng sổ.
          let x = '';
          if (st.err) x += `<div class="notice warn">${I('alert')}<div>${esc(st.err)}</div></div>`;
          if (st.result) {
            const imp = (st.result.listResult || []).filter(r => r.status === 'IMPORTED'), un = (st.result.listUnclassified || []).reduce((s, u) => s + (u.count || 0), 0);
            x += `<div class="ai3-done"><span>Đã nhập <b>${imp.length} sổ</b> tháng ${esc(mm(st.month))}.${un ? ` <b>${U.num(un)} dòng</b> chưa phân loại khoản mục.` : ' Mọi dòng đã phân loại.'}</span>${un ? `<button class="btn sm" id="ai3Cls" type="button">Phân loại ${U.num(un)} dòng</button>` : ''}</div>`;
          }
          const bad = ((st.check && st.check.listFile) || []).filter(f => f.error);
          if (bad.length && !st.result) x += `<div class="ai3-bad"><h4>${bad.length} tệp không dùng được – sẽ bỏ qua</h4>${bad.map(f => `<div class="it"><div><b>${esc(f.fileName)}</b><div class="m">${esc(f.error)}</div>${f.suggestMonth ? `<button class="ai3-ln" data-mon="${esc(f.suggestMonth)}" type="button">Đổi sang tháng ${esc(mm(f.suggestMonth))}</button>` : ''}</div><button class="btn sm" data-rm="${f.index}" type="button">Bỏ</button></div>`).join('')}</div>`;
          const warn = ((st.check && st.check.listFile) || []).filter(f => !f.error && (f.warnings || []).length);
          if (warn.length && !st.result) x += `<div class="small muted mt">${warn.map(f => `${esc(f.fileName)}: ${esc(f.warnings.join(' '))}`).join('<br>')}</div>`;
          const dup = Object.keys(c).filter(k => c[k].length > 1);
          if (dup.length && !st.result) x += `<div class="ai3-dup"><h4>Trùng sổ – chọn 1 tệp cho mỗi sổ (không cộng hai lần)</h4>${dup.map(k => `<div class="it" role="radiogroup" aria-label="${esc(BNM(k))}"><b>${esc(BNM(k))}</b>${c[k].map(o => `<label><input type="radio" name="ai3d${k}" value="${o.index}" ${st.pick[k] === o.index ? 'checked' : ''} data-dup="${k}"> ${esc(o.file)} <span class="muted">· ${o.rows != null ? U.num(o.rows) + ' dòng' : 'B01'}</span></label>`).join('')}</div>`).join('')}</div>`;
          $('#ai3X').innerHTML = x;
          // Chân: tóm tắt + nút chính.
          const go = $('#ai3Go'), fs = $('#ai3Fs'), n = Object.keys(ch).length;
          if (st.result) { go.textContent = 'Xong – xem báo cáo'; go.disabled = false; fs.textContent = ok === req.length ? `Đủ ${ok} / ${req.length} sổ bắt buộc.` : `Còn thiếu ${req.length - ok} sổ bắt buộc của tháng ${mm(st.month)}.`; }
          else if (st.check) {
            const nw = Object.keys(ch).filter(k => prev(k).status !== 'IMPORTED').length, ow = n - nw, valid = ((st.check.listFile) || []).filter(f => !f.error).length;
            go.textContent = n ? `Nhập ${n} sổ` : 'Nhập'; go.disabled = !n || st.busy;
            fs.innerHTML = `${valid} tệp hợp lệ · ${nw} sổ mới${ow ? `, ${ow} sổ ghi đè` : ''}${dup.some(k => !ch[k]) ? ' · còn sổ trùng chưa chọn tệp' : ''}`;
          }
          else { go.textContent = 'Nhập'; go.disabled = true; const miss = req.length - ok; fs.textContent = miss ? `Còn thiếu ${miss} sổ bắt buộc của tháng ${mm(st.month)}.` : `Đủ ${ok} / ${req.length} sổ bắt buộc.`; }
          const how = $('#ai3HowBox');
          if (how && !how.dataset.ok) { how.innerHTML = `<ol>${(B.exportSteps || []).map(s => `<li>${esc(s)}</li>`).join('')}</ol>${B.requirement ? `<div class="k">${esc(B.requirement)}</div>` : ''}`; how.dataset.ok = '1'; }
        };
        const loadBooks = () => Store.query('Dashboard/GetAmisBooks', { month: st.month }).then(x => { if (!m.isConnected) return; if (x.ok && x.data) { st.books = x.data; draw(); } else $('#ai3T').innerHTML = `<tr><td colspan="4">${esc(x.message || 'Không tải được danh sách sổ')}</td></tr>`; });
        const fd = withPick => {
          const f = new FormData(); f.append('month', st.month); st.files.forEach(x => f.append('files', x, x.name));
          if (withPick) Object.entries(chosen()).forEach(([k, o]) => f.append('pick', k + ':' + o.index));
          return f;
        };
        const check = () => {
          st.result = null; st.err = '';
          if (!st.files.length) { st.check = null; st.pick = {}; draw(); return; }
          $('#ai3Fs').textContent = 'Đang kiểm tệp…'; $('#ai3Go').disabled = true;
          Store.act('Dashboard/CheckAmisFiles', { json: fd(false), quiet: true }).then(x => {
            if (!m.isConnected) return;
            if (!x.ok) { st.check = null; st.err = x.message || 'Không kiểm được tệp'; draw(); return; }
            st.check = x.data; const c = cand(); Object.keys(st.pick).forEach(k => { if (!c[k] || !c[k].some(o => o.index === st.pick[k])) delete st.pick[k]; }); draw();
          });
        };
        const add = list => {
          const xs = [...list].filter(f => /\.xlsx$/i.test(f.name));
          if (xs.length < list.length) UI.toast('Chỉ nhận tệp Excel .xlsx xuất từ AMIS', 'warn');
          xs.forEach(f => { if (!st.files.some(o => o.name === f.name && o.size === f.size)) st.files.push(f); });
          if (xs.length) check();
        };
        const setMonth = v => { st.month = v; $('#ai3M').value = v; st.books = null; st.result = null; $('#ai3T').innerHTML = '<tr><td colspan="4" class="muted small">Đang tải…</td></tr>'; loadBooks().then(check); };
        $('#ai3M').onchange = e => setMonth(e.target.value);
        $('#ai3Pick').onclick = () => $('#ai3F').click();
        $('#ai3F').onchange = e => { add(e.target.files); e.target.value = ''; };
        const drop = $('#ai3Drop');
        drop.ondragover = e => { e.preventDefault(); drop.classList.add('on'); };
        drop.ondragleave = () => drop.classList.remove('on');
        drop.ondrop = e => { e.preventDefault(); drop.classList.remove('on'); add(e.dataTransfer.files); };
        $('#ai3How').onclick = () => { const h = $('#ai3HowBox'); h.hidden = !h.hidden; $('#ai3How').textContent = 'Cách xuất từ AMIS ' + (h.hidden ? '▾' : '▴'); $('#ai3How').setAttribute('aria-expanded', String(!h.hidden)); };
        m.addEventListener('click', e => {
          const t = e.target.closest('[data-tpl],[data-rm],[data-mon],#ai3Cls'); if (!t) return;
          if (t.dataset.tpl) Store.download('Dashboard/GetAmisTemplate', { kind: t.dataset.tpl, month: st.month });
          else if (t.dataset.rm !== undefined) { st.files.splice(+t.dataset.rm, 1); st.pick = {}; check(); }
          else if (t.dataset.mon) setMonth(t.dataset.mon);
          else if (t.id === 'ai3Cls') rulesEdit(st.result.listUnclassified || []);
        });
        m.addEventListener('change', e => { const r = e.target.closest('[data-dup]'); if (r) { st.pick[r.dataset.dup] = +r.value; draw(); const f = m.querySelector(`[data-dup="${r.dataset.dup}"][value="${r.value}"]`); if (f) f.focus(); } });
        $('#ai3Go').onclick = () => {
          if (st.result) { close(); return; }
          st.busy = true; const go = $('#ai3Go'); go.disabled = true; go.textContent = 'Đang nhập…';
          Store.act('Dashboard/ImportAmis', { json: fd(true) }).then(x => {
            st.busy = false;
            if (!m.isConnected) return;
            if (!x.ok) { st.err = x.message || 'Không nhập được'; draw(); return; }
            st.result = x.data || {}; st.files = []; st.check = null; st.pick = {};
            UI.toast(esc((x.res && x.res.responseMessage) || 'Đã nhập'), 'ok');
            loadBooks(); done();
          });
        };
        loadBooks();
      } });
  }
  const foldVi = s => String(s || '').normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase().replace(/[^a-z0-9 ]+/g, ' ').replace(/ +/g, ' ').trim();
  function rulesEdit(unclassified) {
    const canEdit = Store.perm('dash-pl').edit === true;
    Store.query('Dashboard/GetPlRules').then(x => {
      if (!x.ok) return;
      const rows = (x.list || []).map(r => Object.assign({}, r)), un = Array.isArray(unclassified) ? unclassified : [];
      const tbl = () => `<div class="table-wrap" style="max-height:60vh"><table class="table dc-table"><thead><tr><th>TK</th><th>Từ khóa trong diễn giải (không dấu, cách nhau |)</th><th>hoặc TK đối ứng</th><th>Khoản mục</th>${canEdit ? '<th></th>' : ''}</tr></thead><tbody>${rows.map((r, i) => canEdit
        ? `<tr><td><select class="select" data-f="account" data-i="${i}">${Object.keys(ACC).map(a => `<option ${a === r.account ? 'selected' : ''}>${a}</option>`).join('')}</select></td><td><input class="input" data-f="keyword" data-i="${i}" value="${esc(r.keyword || '')}"></td><td><input class="input" style="width:90px" data-f="counter" data-i="${i}" value="${esc(r.counter || '')}"></td><td><input class="input" data-f="item" data-i="${i}" value="${esc(r.item || '')}"></td><td><button class="btn sm" data-del="${i}" aria-label="Xóa dòng">✕</button></td></tr>`
        : `<tr><td>${esc(r.account)}</td><td>${esc(r.keyword || '')}</td><td>${esc(r.counter || '')}</td><td>${esc(r.item)}</td></tr>`).join('')}</tbody></table></div>`;
      UI.modal({ title: 'Quy tắc phân loại khoản mục (sổ AMIS)', size: 'lg',
        body: `${un.length ? `<div class="ai3-un"><b>${un.length} nhóm dòng chưa phân loại</b> (vừa nhập) – bấm <b>+ Quy tắc</b> để thêm quy tắc gợi ý từ diễn giải, điền Khoản mục, lưu rồi nhập lại sổ.<div class="table-wrap" style="max-height:30vh"><table class="table dc-table"><thead><tr><th>TK</th><th>Diễn giải</th><th>TK đối ứng</th><th class="num">Dòng</th><th class="num">Số tiền</th>${canEdit ? '<th></th>' : ''}</tr></thead><tbody>${un.map((u, i) => `<tr><td>${esc(u.account)}</td><td>${esc(u.description || '')}</td><td>${esc(u.counterAccount || '')}</td><td class="num">${u.count}</td><td class="num">${U.num(Math.round(u.amount))}</td>${canEdit ? `<td><button class="btn sm" data-un="${i}" type="button">+ Quy tắc</button></td>` : ''}</tr>`).join('')}</tbody></table></div></div>` : ''}<p class="small muted">Mỗi dòng sổ lấy quy tắc <b>đầu tiên</b> khớp: cùng tài khoản và (TK đối ứng bắt đầu bằng … hoặc diễn giải chứa nguyên từ / cụm từ). Không khớp → "khác / chưa phân loại". Sửa xong nhập lại sổ để phân loại lại.</p><div id="rpRt">${tbl()}</div>`,
        foot: '<button class="btn" data-close>Đóng</button>' + (canEdit ? '<button class="btn" id="rpAdd">+ Thêm dòng</button><button class="btn primary" id="rpSave">Lưu quy tắc</button>' : ''),
        onMount: (m, close) => {
          const bind = () => {
            m.querySelectorAll('[data-f]').forEach(i => { i.oninput = i.onchange = () => { rows[+i.dataset.i][i.dataset.f] = i.value; }; });
            m.querySelectorAll('[data-del]').forEach(b => { b.onclick = () => { rows.splice(+b.dataset.del, 1); m.querySelector('#rpRt').innerHTML = tbl(); bind(); }; });
          };
          bind(); if (!canEdit) return;
          m.querySelector('#rpAdd').onclick = () => { rows.unshift({ account: '621', keyword: '', counter: '', item: '' }); m.querySelector('#rpRt').innerHTML = tbl(); bind(); };
          m.querySelectorAll('[data-un]').forEach(btn => { btn.onclick = () => { const u = un[+btn.dataset.un]; rows.unshift({ account: u.account, keyword: foldVi(u.description).split(' ').slice(0, 3).join(' '), counter: u.description ? '' : (u.counterAccount || ''), item: '' }); m.querySelector('#rpRt').innerHTML = tbl(); bind(); const f = m.querySelector('[data-f="item"][data-i="0"]'); if (f) f.focus(); btn.disabled = true; btn.textContent = 'Đã thêm'; }; });
          m.querySelector('#rpSave').onclick = () => Store.act('Dashboard/SavePlRules', { json: rows }).then(r => { if (r.ok) { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lưu'), 'ok'); close(); } });
        } });
    });
  }

  if (APP.dashTabs) APP.dashTabs.push(['pl', 'Kết quả kinh doanh', 'dash-pl', false, render]);
  APP.plView = render;
})();

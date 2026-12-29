/* MH-1.4 (D-217 d, e – mockup docs/frontend-handoff/assets/mua-hang-theo-chuoi bản 6): trang "Lập phiếu mua" = MỘT BẢNG.
 * Hàng = nguyên liệu (× NCC), cột = ngày giao; gõ số trong ô (Enter / mũi tên chuyển ô), số kiểu Việt Nam ("12,5", "1.234");
 * tính lại tại chỗ (không vẽ lại bảng khi gõ → không mất con trỏ); ô khác số đề xuất tô cam; chọn NCC ngay trên dòng (kèm căn cứ MH-1.3);
 * cột Tổng, Thành tiền; dòng cuối "+ Thêm nguyên liệu"; hai cách xem: Theo nguyên liệu · Theo NCC (đầu nhóm: số đơn, tiền từng ngày).
 * Bốn nguồn dùng chung: src=week (từ Đăng ký suất tuần) · day (Đơn hàng theo ngày, có cột Đang thiếu, thêm được ngày giao) · hand (lập tay, bắt buộc lý do) · req (đề nghị kho).
 * API: PurchasePlan/GetSlipDraft, GetSlipRows · PurchaseRequest/CreateSlip. Giữ cảnh báo giá / tiền bất thường, mức đặt tối thiểu (máy chủ điền sẵn),
 * đơn vị đếm là số nguyên, ngày đã quá giờ gửi NCC không nhập được.
 * MH-1.5 (D-217 g): NCC × ngày đã có đơn GỬI NCC → khối "NCC đã nhận đơn cho ngày này": người lập chọn Gộp vào đơn đã gửi / Tách đơn mới cho từng đơn
 * (không chọn sẵn; Gộp tất cả / Tách tất cả); chưa chọn đủ thì không gửi được – máy chủ cũng bắt buộc (listMerge). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, SCREEN = 'scm-purchase';
  const WD = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
  const ymd = v => String(v || '').slice(0, 10);
  const dl = v => `${WD[new Date(ymd(v) + 'T00:00').getDay()]} ${U.date(ymd(v)).slice(0, 5)}`;
  const money = v => U.num(Math.round(v || 0));
  const short = v => v >= 1e6 ? U.num(Math.round(v / 1e5) / 10) + ' tr' : v > 0 ? U.num(Math.round(v / 1e3)) + 'k' : '';
  const SRC = { week: ['Theo tuần', 'Đăng ký suất tuần'], day: ['Theo ngày', 'Đơn hàng theo ngày'], hand: ['Lập tay', 'Mua hàng'], req: ['Từ đề nghị kho', 'Mua hàng'] };
  /** "12,5" → 12.5 · "1.234" → 1234 · "1.234,5" → 1234.5 · "12.5" → 12.5; trống / sai → 0. */
  const parse = s => {
    let t = String(s == null ? '' : s).trim().replace(/\s/g, '');
    if (!t) return 0;
    if (t.includes(',')) t = t.replace(/\./g, '').replace(',', '.');
    else if (/^-?\d{1,3}(\.\d{3})+$/.test(t)) t = t.replace(/\./g, '');
    const n = Number(t);
    return isFinite(n) ? n : NaN;
  };
  const fmtIn = v => v ? String(Math.round(v * 100) / 100).replace('.', ',') : '';
  let E = null;

  function warnOf(r, d) {
    const q = Number(r.qty[d]) || 0, p = Number(r.price[d]) || 0, R = E.rule, ref = r.ref[d] || {};
    if (!R || q <= 0 || p <= 0) return '';
    const amt = Math.round(q * p), u = r.unitName ? '/' + r.unitName : '', out = [];
    if (ref.refUnitPrice > 0 && R.priceDeviationPct > 0) {
      const pct = Math.round((p - ref.refUnitPrice) / ref.refUnitPrice * 1000) / 10;
      if (Math.abs(pct) >= R.priceDeviationPct) out.push(`đơn giá ${money(p)} đ${u} ${pct > 0 ? 'cao hơn' : 'thấp hơn'} giá bình quân ${money(ref.refUnitPrice)} đ${u} ${U.num(Math.abs(pct))} %`);
    }
    if (ref.refAmount > 0 && R.amountMultiple > 0 && amt >= ref.refAmount * R.amountMultiple) out.push(`tiền ${dl(d)} gấp ${U.num(Math.round(amt / ref.refAmount * 10) / 10)} lần bình quân ${money(ref.refAmount)} đ`);
    else if (R.amountWarnMax > 0 && amt >= R.amountWarnMax) out.push(`tiền ${dl(d)} ≥ ngưỡng cảnh báo ${money(R.amountWarnMax)} đ`);
    return out.join('; ');
  }

  /** Dòng bảng từ các dòng gợi ý (cùng nguyên liệu × NCC). */
  function addLines(lines, suggested) {
    lines.forEach(l => {
      const k = l.ingredientId + '|' + (l.supplierId || '');
      let r = E.rows.find(x => x.k === k);
      if (!r) {
        r = { k, ing: l.ingredientId, name: l.ingredientName, unitId: l.unitId, unitName: l.unitName, sup: l.supplierId || '', autoSup: l.supplierId || '', basis: null,
          opts: {}, price: {}, qty: {}, sg: {}, need: {}, ref: {}, rq: {}, noPrice: null };
        E.rows.push(r);
      }
      const d = ymd(l.date);
      r.opts[d] = l.listSupplier || [];
      const o = r.opts[d].find(x => x.supplierId === r.sup);
      r.price[d] = o ? o.unitPrice : null;
      if (suggested) { const q = l.supplierId ? Number(l.quantity) || 0 : 0; r.qty[d] = (r.qty[d] || 0) + q; r.sg[d] = (r.sg[d] || 0) + q; r.need[d] = Math.max(0, (l.need || 0) - (l.covered || 0)); }
      r.ref[d] = { refUnitPrice: l.refUnitPrice, refAmount: l.refAmount, refCount: l.refCount, portion: l.portionWarning };
      if ((l.listRequest || []).length) r.rq[d] = l.listRequest;
      if (l.pickBasisText && !r.basis) r.basis = { text: l.pickBasisText, over: l.priceOverCheapestPct, warn: l.priceWarning };
      if (!r.opts[d].length && l.noPriceReason) r.noPrice = l.noPriceReason;
    });
  }
  const supsOf = r => { const m = new Map(); Object.values(r.opts).forEach(L => L.forEach(o => { if (!m.has(o.supplierId)) m.set(o.supplierId, o); })); return [...m.values()]; };
  const supName = r => (supsOf(r).find(o => o.supplierId === r.sup) || {}).supplierName || '';
  const total = r => E.cols.reduce((a, d) => a + (Number(r.qty[d]) || 0), 0);
  const amount = r => E.cols.reduce((a, d) => a + (Number(r.qty[d]) || 0) * (r.price[d] || 0), 0);
  const isCount = r => E.count.has(r.unitId);

  function open(el, f, hp) {
    style();
    const src = SRC[hp.src] ? hp.src : 'week';
    const cells = (hp.cells || '').split(',').filter(Boolean);
    E = { el, f, src, ref: hp.ref || '', why: '', note: '', vw: 'ing', q: '', rows: [], cols: [], all: [], seed: 0, rule: null, count: new Set(), ings: null, busy: false, sent: [], mg: {}, req: [] };
    el.innerHTML = `<div class="pm-head"><button class="btn sm" id="seBack">‹ Quay lại</button><h1>Lập phiếu mua</h1><span class="badge gray">${esc(SRC[src][0])}</span>${E.ref ? `<span class="small muted">${esc(E.ref)}</span>` : ''}</div>
      <div class="card panel dl-card" id="seBox"><div class="muted small pm-pad">Đang tải…</div></div>`;
    el.querySelector('#seBack').onclick = () => history.length > 1 ? history.back() : APP.go(SCREEN);
    // MH-1.8 (D-217 j): từ đề nghị kho – dòng đề nghị (rq) → ô nguyên liệu × ngày cần (đề nghị cũ chưa có ngày: ngày chọn d); số = max(thiếu theo suất, số đề nghị).
    const rq = (hp.rq || '').split(',').filter(Boolean);
    const reqLoad = src === 'req' && rq.length && APP.storeReq ? APP.storeReq.load({ listLineId: rq }).then(x => (x.ok && x.data && x.data.listRow) || []) : Promise.resolve([]);
    reqLoad.then(reqRows => {
    if (!E || E.el !== el) return;
    E.req = reqRows.filter(r => r.canReject).map(r => Object.assign({}, r, { day: r.requiredDate ? ymd(r.requiredDate) : (hp.d || '') })).filter(r => r.day);
    E.req.forEach(r => { const k = r.ingredientId + '|' + r.day; if (!cells.includes(k)) cells.push(k); });
    if (src === 'req' && rq.length && !E.req.length) UI.toast('Các dòng đề nghị đã được xử lý (đã lên phiếu hoặc đã từ chối)', 'warn');
    const scope = src === 'hand' || src === 'req' && !cells.length ? 'NONE' : cells.length ? 'CELLS' : (hp.scope || 'ALL').toUpperCase();
    // OW-PM-1: mở từ tuần / ngày (dải báo Nguyên liệu) → gửi kỳ đang xem; cột ngày = kỳ đó (máy chủ mở rộng nếu ô nằm ngoài).
    const win = /^\d{4}-\d{2}-\d{2}$/.test(hp.from || '') && /^\d{4}-\d{2}-\d{2}$/.test(hp.to || '')
      ? { fromDate: hp.from, days: Math.min(31, Math.max(1, Math.round((new Date(hp.to + 'T00:00:00') - new Date(hp.from + 'T00:00:00')) / 86400000) + 1)) } : {};
    Store.act('PurchasePlan/GetSlipDraft', { json: Object.assign({ scope, listCellKey: cells }, win), quiet: true }).then(x => {
      if (!el.isConnected || E.el !== el) return;
      const box = el.querySelector('#seBox');
      if (!x.ok) { box.innerHTML = `<div class="pm-pad muted">${esc(x.message || 'Không tải được phần thiếu')}</div>`; return; }
      const d = x.data;
      E.seed = d.pickSeed; E.rule = d.checkRule; E.count = new Set(d.listCountUnitId || []); E.sent = d.listSentOrder || [];
      E.all = (d.listDay || []).filter(z => !z.isLate).map(z => ymd(z.date));
      // OW-PM-1: mở từ ô thiếu mà máy chủ không còn dòng nào (đã lên phiếu chờ duyệt / quá giờ chốt / số liệu vừa đổi) → nói rõ, không mở bảng trống.
      if (scope === 'CELLS' && !E.req.length && !(d.listLine || []).some(l => Number(l.quantity) !== 0)) {
        box.innerHTML = `<div class="pm-pad"><div class="notice info"><div><b>Không còn phần thiếu để lập phiếu cho các ngày đã chọn</b><div class="small" style="margin-top:4px">Có thể đã lên phiếu mua chờ duyệt, đã quá giờ chốt đặt NCC hoặc số suất vừa thay đổi. Xem phiếu ở Mua hàng › Phiếu mua.</div></div></div>`
          + `<div class="row-flex mt" style="gap:8px"><button class="btn" id="seEmptyBack">‹ Quay lại</button><button class="btn primary" id="seEmptyList">Xem phiếu mua</button></div></div>`;
        box.querySelector('#seEmptyBack').onclick = () => history.length > 1 ? history.back() : APP.go(SCREEN);
        box.querySelector('#seEmptyList').onclick = () => APP.go(SCREEN);
        return;
      }
      addLines(d.listLine || [], true);
      const has = [...new Set((d.listLine || []).map(l => ymd(l.date)))].sort();
      // Tuần / lập tay: mọi ngày còn nhận phiếu; ngày / đề nghị kho: chỉ ngày có dòng (thêm ngày bằng ô "+ Ngày giao").
      E.cols = src === 'week' || src === 'hand' ? [...E.all] : has.length ? has : E.all.slice(0, 1);
      if (!E.req.length) return draw();
      // Dòng đề nghị chưa có trên bảng (ngày ngoài kế hoạch / đề nghị cũ) hoặc số thấp hơn đề nghị → lấy giá NCC rồi điền số đề nghị (cùng đơn vị).
      E.req.forEach(r => { if (!E.cols.includes(r.day)) E.cols.push(r.day); }); E.cols.sort();
      const miss = E.req.filter(r => !E.rows.some(z => z.ing === r.ingredientId));
      const fill = () => {
        E.req.forEach(r => { const row = E.rows.find(z => z.ing === r.ingredientId && z.unitId === r.unitId) || E.rows.find(z => z.ing === r.ingredientId); if (!row) return;
          if (row.unitId === r.unitId && (Number(row.qty[r.day]) || 0) < r.quantity) { row.qty[r.day] = r.quantity; row.sg[r.day] = r.quantity; } });
        draw();
      };
      if (!miss.length) return fill();
      fetchRows([...new Set(miss.map(r => r.ingredientId))], E.cols).then(L => { if (!E || E.el !== el) return; if (L) addLines(L, false); fill(); });
    });
    });
  }

  function draw() {
    const el = E.el, box = el.querySelector('#seBox'); if (!box) return;
    const one = E.cols.length === 1, showNeed = one && E.src !== 'hand';
    const toks = U.foldToks(E.q);
    const vis = E.rows.map((r, i) => ({ r, i })).filter(o => !toks.length || toks.every(t => U.fold(o.r.name + ' ' + supName(o.r)).includes(t)));
    const rest = E.all.filter(d => !E.cols.includes(d));
    const auto = E.rows.filter(r => r.basis && r.sup === r.autoSup && /tự đề xuất/.test(r.basis.text)).length;
    const head = `<tr><th class="se-nm">Nguyên liệu</th><th class="se-sp">Nhà cung cấp</th>${showNeed ? `<th class="r">${E.src === 'req' ? 'Kho đề nghị' : 'Đang thiếu'}</th>` : ''}${E.cols.map(d => `<th class="c">${dl(d)}</th>`).join('')}${one ? '' : '<th class="r">Tổng</th>'}<th class="r">Thành tiền (đ)</th><th></th></tr>`;
    const span = E.cols.length + (showNeed ? 1 : 0) + (one ? 0 : 1) + 4;
    const line = ({ r, i }) => `<tr data-row="${i}"><td class="se-nm"><b>${esc(r.name || '')}</b> <small>${esc(r.unitName || '')}</small>${Object.keys(r.rq).length ? ` <span class="pm-t rq" title="${esc(Object.values(r.rq).flat().map(q => (q.number || '') + ' · ' + (q.sourceName || '')).join('\n'))}">yêu cầu ${Object.values(r.rq).flat().length}</span>` : ''}<div class="se-warn" data-warn="${i}">${warnHtml(r)}</div></td>
      <td class="se-sp">${supCell(r, i)}</td>${showNeed ? `<td class="r num muted">${U.num(r.need[E.cols[0]] || 0)}</td>` : ''}
      ${E.cols.map(d => { const v = Number(r.qty[d]) || 0, g = r.sg[d] || 0, ch = v !== g, np = !(r.price[d] > 0);
        return `<td class="se-gc"><input class="se-gi ${v ? 'has' : ''} ${ch ? 'chg' : ''} ${np && v ? 'bad' : ''}" id="se_${i}_${d}" data-r="${i}" data-d="${d}" type="text" inputmode="decimal" autocomplete="off" value="${fmtIn(v)}" placeholder="–" ${ch ? `title="Đề xuất ${U.num(g)} ${esc(r.unitName || '')}"` : np ? 'title="NCC đang chọn chưa có giá ngày này"' : ''} aria-label="${esc(r.name || '')} giao ${dl(d)}"></td>`; }).join('')}
      ${one ? '' : `<td class="r num"><b data-tot="${i}">${U.num(total(r))}</b></td>`}<td class="r num" data-amt="${i}">${money(amount(r))}</td>
      <td class="se-x"><button class="se-dx" data-del="${i}" aria-label="Bỏ ${esc(r.name || '')}" title="Bỏ dòng">✕</button></td></tr>`;
    let body;
    if (E.vw === 'ncc') {
      const G = new Map(); vis.forEach(o => { const k = o.r.sup || ''; if (!G.has(k)) G.set(k, []); G.get(k).push(o); });
      body = [...G.entries()].sort((a, b) => (!a[0]) - (!b[0]) || supName(a[1][0].r).localeCompare(supName(b[1][0].r))).map(([k, L]) => {
        const orders = E.cols.filter(d => L.some(o => Number(o.r.qty[d]))).length;
        const day = d => L.reduce((a, o) => a + (Number(o.r.qty[d]) || 0) * (o.r.price[d] || 0), 0);
        return `<tr class="se-grp"><td colspan="${showNeed ? 3 : 2}"><span>${k ? esc(supName(L[0].r)) : 'Chưa có nhà cung cấp'}${k ? ` <i>${U.num(orders)} đơn mua</i>` : ''}</span></td>${E.cols.map(d => `<td class="c num" data-gday="${esc(k)}|${d}">${short(day(d))}</td>`).join('')}${one ? '' : '<td></td>'}<td class="r num" data-gtot="${esc(k)}">${money(L.reduce((a, o) => a + amount(o.r), 0))}</td><td></td></tr>` + L.map(line).join('');
      }).join('');
    } else body = vis.map(line).join('');
    box.innerHTML = `${E.src === 'hand' ? `<div class="se-why"><label for="seWhy">Lý do lập tay <span class="req">*</span> <span class="small muted">(CEO sẽ đọc khi duyệt)</span></label><input class="input" id="seWhy" value="${esc(E.why)}" placeholder="Vd: dự phòng Tết, bếp hấp hỏng phải đổi món" maxlength="300"></div>` : ''}
      <div class="toolbar dl-tool ow4-tool se-tool"><div class="dl-search">${I('search')}<input class="input" id="seQ" placeholder="Tìm nguyên liệu, nhà cung cấp…" value="${esc(E.q)}" aria-label="Tìm nguyên liệu, nhà cung cấp"></div>
        <div class="seg se-seg" role="group" aria-label="Cách xem"><button type="button" class="${E.vw !== 'ncc' ? 'on' : ''}" data-vw="ing">Theo nguyên liệu</button><button type="button" class="${E.vw === 'ncc' ? 'on' : ''}" data-vw="ncc">Theo NCC</button></div>
        ${E.src !== 'week' && rest.length ? `<select class="input se-add-day" id="seDay" aria-label="Thêm ngày giao"><option value="">+ Ngày giao</option>${rest.map(d => `<option value="${d}">${dl(d)}</option>`).join('')}</select>` : ''}
        <span class="grow"></span>${auto ? `<span class="small"><b class="se-aut">${U.num(auto)} mục</b> hệ thống tự đề xuất NCC</span>` : ''}</div>
      ${E.cols.length ? `<div class="table-wrap se-wrap"><table class="dt se-gt"><thead>${head}</thead><tbody>${body || `<tr><td colspan="${span}" class="empty">${E.rows.length ? 'Không tìm thấy.' : 'Chưa có nguyên liệu. Chọn ở dòng dưới để thêm.'}</td></tr>`}
        <tr class="se-addl"><td colspan="${span}"><select class="input" id="seIng" aria-label="Thêm nguyên liệu"><option value="">+ Thêm nguyên liệu…</option>${(E.ings || []).filter(o => !E.rows.some(r => r.ing === o.id)).map(o => `<option value="${esc(o.id)}">${esc(o.name || '')} (${esc(o.unitName || '')})</option>`).join('')}</select>${E.ings ? '' : ' <span class="small muted">Đang tải danh sách nguyên liệu…</span>'}</td></tr></tbody>
        ${E.rows.length ? `<tfoot><tr><td class="se-nm">Tiền theo ngày giao</td><td class="se-sp"></td>${showNeed ? '<td></td>' : ''}${E.cols.map(d => `<td class="c num" data-fday="${d}">${short(dayAmt(d))}</td>`).join('')}${one ? '' : '<td></td>'}<td class="r num" data-ftot>${money(grand())}</td><td></td></tr></tfoot>` : ''}</table></div>`
        : '<div class="empty pm-pad">Hết giờ nhận phiếu cho các ngày giao trong kỳ (đã quá giờ gửi NCC).</div>'}
      <div id="seMg"></div><div class="pm-bar" id="seBar"></div>`;
    bar();
    bind();
    if (!E.ings) loadIngs();
  }
  const dayAmt = d => E.rows.reduce((a, r) => a + (Number(r.qty[d]) || 0) * (r.price[d] || 0), 0);
  const grand = () => E.rows.reduce((a, r) => a + amount(r), 0);
  function warnHtml(r) {
    // MUA-01.1: món có định lượng / suất vượt ngưỡng đứng trước cảnh báo giá / tiền.
    const w = [...new Set(E.cols.filter(d => Number(r.qty[d]) > 0 && (r.ref[d] || {}).portion).map(d => r.ref[d].portion))].concat(E.cols.map(d => warnOf(r, d)).filter(Boolean));
    const np = E.cols.filter(d => Number(r.qty[d]) && !(r.price[d] > 0));
    return (w.length ? `<span class="pm-reason" title="${esc(w.join('\n'))}">⚠ ${esc(w[0])}${w.length > 1 ? ` (+${w.length - 1})` : ''}</span>` : '')
      + (np.length ? `<span class="pm-reason">Chưa có giá ${esc(supName(r) || 'NCC')} ngày ${np.map(dl).join(', ')}</span>` : '')
      + (r.noPrice && !supsOf(r).length ? `<span class="pm-reason">${esc(r.noPrice)}</span>` : '');
  }
  function supCell(r, i) {
    const S = supsOf(r);
    if (!S.length) return '<span class="small muted">Chưa có giá NCC</span>';
    const p = r.price[E.cols.find(d => r.price[d] > 0)] || (S.find(o => o.supplierId === r.sup) || {}).unitPrice;
    const low = Math.min(...S.map(o => o.unitPrice || Infinity));
    const b = r.basis && r.sup === r.autoSup ? r.basis : null;
    return `<select class="input se-sup ${b && /tự đề xuất/.test(b.text) ? 'au' : ''}" data-sup="${i}" aria-label="Nhà cung cấp ${esc(r.name || '')}">${r.sup ? '' : '<option value="">Chọn NCC…</option>'}${S.map(o => `<option value="${esc(o.supplierId)}" ${o.supplierId === r.sup ? 'selected' : ''}>${esc(o.supplierName || '')}${o.supplierId === r.sup ? '' : ` · ${money(o.unitPrice)} đ${o.unitPrice === low ? ' · rẻ nhất' : ''}`}</option>`).join('')}</select>
      <span class="se-sy">${p ? `${money(p)} đ/${esc(r.unitName || '')}` : ''}${b ? ` · <b class="${/tự đề xuất/.test(b.text) ? 'se-aut' : ''}">${esc(b.text)}</b>${b.over > 0 ? ` · đắt hơn NCC rẻ nhất ${U.num(b.over, 1)}%` : ''}` : r.sup && r.sup !== r.autoSup ? ' · người lập chọn' : ''}</span>${b && b.warn ? `<span class="pm-reason">⚠ ${esc(b.warn)}</span>` : ''}`;
  }
  /** NCC × ngày giao có số tăng và đã có đơn gửi NCC (còn gộp được) → cần chọn Gộp / Tách. */
  function mergeNeeds() {
    const out = new Map();
    E.rows.forEach(r => E.cols.forEach(d => {
      const q = Number(r.qty[d]) || 0; if (q <= 0 || !r.sup) return;
      const po = E.sent.find(o => o.supplierId === r.sup && ymd(o.date) === d); if (!po) return;
      const k = r.sup + '|' + d;
      if (!out.has(k)) out.set(k, { k, sup: r.sup, d, po, L: [] });
      const had = (po.listLine || []).filter(l => l.ingredientId === r.ing).reduce((a, l) => a + (l.quantity || 0), 0);
      out.get(k).L.push({ name: r.name || '', unit: r.unitName || '', had, q });
    }));
    return [...out.values()];
  }
  function mergeBox(N) {
    const box = E.el.querySelector('#seMg'); if (!box) return;
    if (!N.length) { box.innerHTML = ''; return; }
    const left = N.filter(x => !E.mg[x.k]).length;
    box.innerHTML = `<div class="se-mg"><div class="se-mgh"><b>${U.num(N.length)} NCC đã nhận đơn cho ngày giao này</b>${left ? `<span class="badge red">Còn ${U.num(left)} chưa chọn</span>` : '<span class="badge green">Đã chọn đủ</span>'}
      <span class="small muted se-mgn">Gộp: NCC giao chung, kho nhận 1 lần. Tách: giao chuyến khác, kho nhận riêng.</span>${N.length > 1 ? '<button type="button" class="btn sm" data-mga="MERGE">Gộp tất cả</button><button type="button" class="btn sm" data-mga="SPLIT">Tách tất cả</button>' : ''}</div>
      ${N.map(x => { const m = E.mg[x.k], nm = (E.rows.find(r => r.sup === x.sup) && supName(E.rows.find(r => r.sup === x.sup))) || x.po.supplierName || '';
        return `<div class="se-mgl"><span class="se-mg1"><b>${esc(nm)}</b> · ${dl(x.d)} · đơn ${esc(x.po.number || '')}<br><span class="small muted">${x.L.map(l => `${esc(l.name)} ${l.had ? `${U.num(l.had)} + ${U.num(l.q)} = ${U.num(l.had + l.q)}` : `+ ${U.num(l.q)}`} ${esc(l.unit)}`).join(', ')}</span></span>
        <span class="se-seg" role="radiogroup" aria-label="Gộp hay tách ${esc(nm)} ${dl(x.d)}"><button type="button" role="radio" aria-checked="${m === 'MERGE'}" class="${m === 'MERGE' ? 'on' : ''}" data-mg="${esc(x.k)}|MERGE">Gộp vào ${esc(x.po.number || 'đơn đã gửi')}</button><button type="button" role="radio" aria-checked="${m === 'SPLIT'}" class="${m === 'SPLIT' ? 'on' : ''}" data-mg="${esc(x.k)}|SPLIT">Tách đơn mới</button></span></div>`; }).join('')}</div>`;
    box.querySelectorAll('[data-mg]').forEach(b => b.onclick = () => { const v = b.dataset.mg, i = v.lastIndexOf('|'); E.mg[v.slice(0, i)] = v.slice(i + 1); bar(); });
    box.querySelectorAll('[data-mga]').forEach(b => b.onclick = () => { N.forEach(x => { E.mg[x.k] = b.dataset.mga; }); bar(); });
  }
  function bar() {
    const b = E.el.querySelector('#seBar'); if (!b) return;
    const N = mergeNeeds(), nc = N.filter(x => !E.mg[x.k]).length;
    mergeBox(N);
    const lines = [], sups = new Set(), orders = new Set();
    let noPrice = 0;
    E.rows.forEach(r => E.cols.forEach(d => { const q = Number(r.qty[d]) || 0; if (!q) return; if (!(r.price[d] > 0) || !r.sup) { noPrice++; return; } lines.push(1); sups.add(r.sup); orders.add(r.sup + '|' + d); }));
    const why = E.src !== 'hand' || (E.why || '').trim();
    b.innerHTML = `<span><b class="num se-big">${money(grand())} đ</b><br><span class="small muted">${U.num(E.rows.filter(r => total(r)).length)} nguyên liệu · ${U.num(sups.size)} NCC · ${U.num(orders.size)} đơn mua</span></span><span class="grow"></span>
      ${noPrice ? `<span class="pm-reason">${U.num(noPrice)} ô chưa có NCC / giá – đổi NCC hoặc bỏ số</span>` : !why ? '<span class="pm-reason">Nhập lý do lập tay</span>' : nc ? `<span class="pm-reason">Chọn gộp hay tách cho ${U.num(nc)} NCC</span>` : ''}
      <button class="btn" id="seCancel">Hủy</button><button class="btn primary" id="seOk" ${lines.length && !noPrice && why && !nc && !E.busy ? '' : 'disabled'}>Gửi CEO duyệt</button>`;
    b.querySelector('#seCancel').onclick = () => history.length > 1 ? history.back() : APP.go(SCREEN);
    b.querySelector('#seOk').onclick = save;
  }
  /** Cập nhật tại chỗ sau khi gõ một ô (không vẽ lại bảng). */
  function refresh(i, d) {
    const box = E.el.querySelector('#seBox'), r = E.rows[i];
    const set = (sel, h) => { const n = box.querySelector(sel); if (n) n.innerHTML = h; };
    set(`[data-tot="${i}"]`, U.num(total(r)));
    set(`[data-amt="${i}"]`, money(amount(r)));
    set(`[data-warn="${i}"]`, warnHtml(r));
    set(`[data-fday="${d}"]`, short(dayAmt(d)));
    set('[data-ftot]', money(grand()));
    if (E.vw === 'ncc') {
      const L = E.rows.filter(x => (x.sup || '') === (r.sup || ''));
      set(`[data-gday="${CSS.escape(r.sup || '')}|${d}"]`, short(L.reduce((a, x) => a + (Number(x.qty[d]) || 0) * (x.price[d] || 0), 0)));
      set(`[data-gtot="${CSS.escape(r.sup || '')}"]`, money(L.reduce((a, x) => a + amount(x), 0)));
    }
    bar();
  }
  function bind() {
    const box = E.el.querySelector('#seBox'), g = s => box.querySelector(s);
    let tq; g('#seQ').oninput = e => { clearTimeout(tq); tq = setTimeout(() => { E.q = e.target.value; draw(); const n = E.el.querySelector('#seQ'); if (n) { n.focus(); n.setSelectionRange(n.value.length, n.value.length); } }, 250); };
    box.querySelectorAll('[data-vw]').forEach(b => b.onclick = () => { E.vw = b.dataset.vw; draw(); });
    if (g('#seWhy')) g('#seWhy').oninput = e => { E.why = e.target.value; bar(); };
    if (g('#seDay')) g('#seDay').onchange = e => addDay(e.target.value);
    if (g('#seIng')) g('#seIng').onchange = e => addIng(e.target.value);
    box.querySelectorAll('[data-del]').forEach(b => b.onclick = () => { E.rows.splice(+b.dataset.del, 1); draw(); });
    box.querySelectorAll('[data-sup]').forEach(s => s.onchange = () => {
      const r = E.rows[+s.dataset.sup]; r.sup = s.value;
      Object.keys(r.opts).forEach(d => { const o = r.opts[d].find(x => x.supplierId === r.sup); r.price[d] = o ? o.unitPrice : null; });
      draw();
    });
    box.querySelectorAll('.se-gi').forEach(inp => {
      inp.oninput = () => {
        const i = +inp.dataset.r, d = inp.dataset.d, r = E.rows[i], v = parse(inp.value);
        inp.classList.toggle('err', isNaN(v));
        if (isNaN(v)) return;
        r.qty[d] = v;
        inp.classList.toggle('has', !!v); inp.classList.toggle('chg', v !== (r.sg[d] || 0)); inp.classList.toggle('bad', !!v && !(r.price[d] > 0));
        refresh(i, d);
      };
      inp.onblur = () => {
        const i = +inp.dataset.r, d = inp.dataset.d, r = E.rows[i]; let v = parse(inp.value);
        if (isNaN(v)) { v = Number(r.qty[d]) || 0; inp.classList.remove('err'); }
        if (isCount(r) && v) v = Math.sign(v) * Math.ceil(Math.abs(v));
        if (v !== r.qty[d]) { r.qty[d] = v; refresh(i, d); }
        inp.value = fmtIn(v);
      };
      inp.onkeydown = e => {
        const i = +inp.dataset.r, c = E.cols.indexOf(inp.dataset.d);
        const at = inp.selectionStart, end = inp.selectionEnd, len = inp.value.length;
        let ni = null, nc = c;
        if (e.key === 'Enter' || e.key === 'ArrowDown') ni = 'next';
        else if (e.key === 'ArrowUp') ni = 'prev';
        else if (e.key === 'ArrowRight' && at === len && end === len) nc = c + 1;
        else if (e.key === 'ArrowLeft' && at === 0 && end === 0) nc = c - 1;
        else return;
        const inputs = [...box.querySelectorAll('.se-gi')];
        let target;
        if (ni) { const col = inputs.filter(x => x.dataset.d === inp.dataset.d), k = col.indexOf(inp); target = col[ni === 'next' ? k + 1 : k - 1]; }
        else if (nc >= 0 && nc < E.cols.length) target = inputs.find(x => +x.dataset.r === i && x.dataset.d === E.cols[nc]);
        if (target) { e.preventDefault(); target.focus(); target.select(); }
      };
      inp.onfocus = () => inp.select();
    });
  }
  function loadIngs() {
    Store.act('PurchasePlan/GetSlipRows', { json: { listIngredientId: [] }, quiet: true, tables: [] }).then(x => {
      if (!E || !E.el.isConnected) return;
      E.ings = x.ok ? (x.data.listIngredient || []) : [];
      const s = E.el.querySelector('#seIng'); if (!s) return;
      const keep = document.activeElement && document.activeElement.classList.contains('se-gi') ? document.activeElement.id : null;
      draw();
      if (keep) { const n = E.el.querySelector('#' + keep); if (n) n.focus(); }
    });
  }
  function fetchRows(ids, days) {
    return Store.act('PurchasePlan/GetSlipRows', { json: { listIngredientId: ids, listDay: days, pickSeed: E.seed }, quiet: true, tables: [] })
      .then(x => { if (!x.ok) UI.toast(esc(x.message || 'Không tải được giá nhà cung cấp'), 'err'); return x.ok ? (x.data.listLine || []) : null; });
  }
  function addIng(id) {
    if (!id) return;
    fetchRows([id], E.cols).then(L => {
      if (!L || !E.el.isConnected) return;
      addLines(L, false);
      E.rows.filter(r => r.ing === id).forEach(r => E.cols.forEach(d => { r.qty[d] = r.qty[d] || 0; r.sg[d] = r.sg[d] || 0; }));
      draw();
      const first = E.rows.findIndex(r => r.ing === id), n = E.el.querySelector(`#se_${first}_${E.cols[0]}`); if (n) n.focus();
    });
  }
  function addDay(d) {
    if (!d) return;
    const ids = [...new Set(E.rows.map(r => r.ing))];
    const done = L => {
      E.cols = [...E.cols, d].sort();
      (L || []).forEach(l => { const r = E.rows.find(x => x.ing === l.ingredientId && (x.sup === (l.supplierId || '') || (l.listSupplier || []).some(o => o.supplierId === x.sup))) || E.rows.find(x => x.ing === l.ingredientId);
        if (!r) return; r.opts[d] = l.listSupplier || []; const o = r.opts[d].find(z => z.supplierId === r.sup); r.price[d] = o ? o.unitPrice : null;
        r.ref[d] = { refUnitPrice: l.refUnitPrice, refAmount: l.refAmount, refCount: l.refCount, portion: l.portionWarning }; });
      draw();
    };
    if (!ids.length) return done([]);
    fetchRows(ids, [d]).then(L => { if (L && E.el.isConnected) done(L); });
  }
  function save() {
    const listLine = [];
    E.rows.forEach(r => E.cols.forEach(d => { const q = Number(r.qty[d]) || 0; if (q && r.sup) listLine.push({ ingredientId: r.ing, requiredDate: d, quantity: q, unitId: r.unitId, supplierId: r.sup }); }));
    if (!listLine.length) return;
    const N = mergeNeeds(); if (N.some(x => !E.mg[x.k])) return;
    const listMerge = N.map(x => ({ supplierId: x.sup, day: x.d, choice: E.mg[x.k] }));
    E.busy = true; bar();
    Store.act('PurchaseRequest/CreateSlip', { json: { note: E.note, pickSeed: E.seed || null, source: E.src.toUpperCase(), reason: E.src === 'hand' ? E.why.trim() : null, listLine, listMerge, listRequestLineId: (E.req || []).map(r => r.lineId) } }).then(r => {
      E.busy = false;
      if (!r.ok) { bar(); return; }
      UI.toast(esc(r.res.responseMessage || 'Đã lập phiếu mua'), 'ok');
      APP.go(SCREEN + '?pm=' + r.data.slip.id);
    });
  }

  function style() {
    if (document.getElementById('seStyle')) return;
    const s = document.createElement('style'); s.id = 'seStyle';
    s.textContent = `
.se-why{padding:14px 16px 0;display:flex;flex-direction:column;gap:6px;max-width:640px}.se-why .req{color:#A93328}
.se-tool{flex-wrap:wrap;gap:8px}.se-seg{display:inline-flex;border:1px solid #DCE2D3;border-radius:10px;overflow:hidden}.se-seg button{border:0;background:#fff;padding:0 14px;min-height:36px;font:inherit;font-size:13px;cursor:pointer}.se-seg button.on{background:#EFF5E5;color:var(--net-green-t,#3A5115);font-weight:600}
.se-add-day{max-width:170px}
.se-wrap{overflow:auto}.se-gt{min-width:100%}.se-gt th.c,.se-gt td.c{text-align:center}
.se-gt .se-nm{position:sticky;left:0;z-index:1;background:#fff;min-width:200px;max-width:260px;white-space:normal;box-shadow:1px 0 0 #EEF1EA}.se-gt thead .se-nm{background:#FAFBF7;z-index:2}.se-gt .se-nm small{color:var(--net-muted,#7A846F)}
.se-gt .se-sp{min-width:220px}.se-sup{max-width:240px;height:34px;font-size:13px}.se-sup.au{border-color:#F0A35E}.se-sy{display:block;font-size:12px;color:#6B7563;margin-top:2px}.se-aut{color:#B4541A}
.se-gc{padding:4px !important;text-align:center}.se-gi{width:84px;height:36px;text-align:right;border:1px solid #DCE2D3;border-radius:8px;padding:0 8px;font:inherit;font-variant-numeric:tabular-nums;background:#fff}
.se-gi.has{font-weight:600}.se-gi.chg{background:var(--net-orange-bg,#FFF1E3);border-color:#F0A35E}.se-gi.bad,.se-gi.err{border-color:#C8372A;background:#FDECEA}.se-gi:focus{outline:2px solid #91AF42;outline-offset:0}
.se-warn .pm-reason{display:block}.se-dx{border:1px solid #E1E6DA;background:#fff;border-radius:8px;width:32px;height:32px;cursor:pointer;color:var(--net-muted,#7A846F)}
.se-gt tr.se-grp td{background:#F5F8EF;font-weight:600;color:var(--net-green-t,#3A5115)}.se-gt tr.se-grp td i{font-style:normal;font-weight:400;color:#6B7563;margin-left:6px;font-size:12px}
.se-gt tr.se-addl td{background:#FCFDFB}.se-gt tr.se-addl select{max-width:360px}
.se-gt tfoot td{background:#FAFBF7;font-weight:600}.se-big{font-size:16px}
.se-mg{margin:12px 16px 0;border:1px solid #F0C9A4;background:#FFF8F1;border-radius:12px;padding:10px 14px}.se-mgh{display:flex;flex-wrap:wrap;align-items:center;gap:8px;margin-bottom:6px}.se-mgn{flex:1 1 280px}
.se-mgl{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:8px;padding:8px 0;border-top:1px solid #F3DCC6}.se-mg1{flex:1 1 280px;min-width:0}
@media(max-width:767.98px){.se-gt.dt-card td.se-nm,.se-gt.dt-card td.se-sp{position:static;box-shadow:none;max-width:none;min-width:0;flex-wrap:wrap}
.se-gt.dt-card td.se-nm>b{flex:1 1 auto;min-width:0}.se-gt.dt-card td.se-nm>.se-warn,.se-gt.dt-card td.se-nm>.pm-t{flex:1 1 100%}.se-gt.dt-card td.se-nm::before,.se-gt.dt-card td.se-sp::before{flex:1 1 100%;max-width:none}
.se-gt.dt-card td.se-sp>.se-sup,.se-gt.dt-card td.se-sp>.se-sy,.se-gt.dt-card td.se-sp>.pm-reason{flex:1 1 100%;max-width:none;width:100%}}
@media(max-width:640px){.se-mg{margin:12px 8px 0}.se-mgl .se-seg{width:100%}.se-mgl .se-seg button{flex:1}.se-gt .se-nm{min-width:150px}.se-gt .se-sp{min-width:180px}.se-sup{max-width:none;width:100%}.se-gi{width:72px}.se-why{max-width:none}}`;
    document.head.appendChild(s);
  }

  APP.slipEditor = { open, parse };
})();

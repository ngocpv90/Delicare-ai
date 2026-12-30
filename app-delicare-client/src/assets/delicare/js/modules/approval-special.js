/* YCD-3 (D-230 n, o, q, v; mockup dinh-luong-mon – "Duyệt (Tổng giám đốc)"): thẻ yêu cầu đặc biệt (tăng định lượng / đổi menu) trong màn Phê duyệt.
 * Một thẻ = một khách × tuần (máy chủ gộp – MealSpecialRequest/GetList): điểm giao, từng dòng trước → sau, lý do, số tuần xin liên tiếp, chi phí thêm cả tuần,
 * FC trước → sau, hạn 20:00 hôm trước. Duyệt / Không duyệt (câu trả lời có sẵn hoặc tự ghi) · "Duyệt cả n" · "Đã quyết trong tuần" kèm Hoàn tác.
 * Chỉ hiện cho người có quyền duyệt kế hoạch cấp Tổng giám đốc (week-plan-l2) – máy chủ kiểm lại. */
(function () {
  const U = UTIL, esc = U.esc, I = U.icon;
  const ANSWERS = ['Thương lượng lại với khách', 'Phải tăng giá bán', 'Tuần này giữ định lượng chuẩn'];
  const DOW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  const P = { wait: null, done: null, at: 0, busy: null, rj: null };
  const dn = d => DOW[(new Date(U.day(d) + 'T00:00:00').getDay() + 6) % 7];
  const pct = v => v === null || v === undefined ? '–' : (Math.round(v * 10) / 10).toLocaleString('vi-VN') + ' %';
  const money = v => (v >= 0 ? '+' : '−') + U.num(Math.abs(Math.round(v || 0))) + ' ₫';
  // Quyền duyệt cấp Tổng giám đốc = mục menu Phê duyệt có MetaLink '#/wf-inbox?type=week-plan-l2' (CLAUDE.md 4.3) – tra đúng khóa đó (KHT-ALL U12).
  const pm = () => Store.perm('wf-inbox?type=week-plan-l2');
  const can = () => Store.isLive && pm().access === true && pm().edit === true;
  const TABLES = ['MealSpecialRequest', 'Order', 'OrderLine', 'ApprovalRequest'];

  function load(force) {
    if (!can()) return Promise.resolve();
    if (P.busy) return P.busy;
    if (!force && P.wait && Date.now() - P.at < 30000) return Promise.resolve();
    const q = s => Store.query('MealSpecialRequest/GetList', { Status: s }).then(x => (x.ok ? x.list || [] : []));
    return P.busy = Promise.all([q('PENDING'), q('APPROVED'), q('REJECTED')]).then(([a, b, c]) => {
      P.busy = null; P.at = Date.now(); P.wait = a; P.done = b.concat(c).sort((x, y) => String(y.sentAt || '').localeCompare(String(x.sentAt || '')));
      APP.aprSpecialCount = a.length;
    });
  }
  APP.aprSpecialLoad = load;

  // Đổi menu: từng ngày món chính trước → sau, kèm tên menu đích (dùng chung thẻ duyệt và tab Yêu cầu đặc biệt).
  const menuText = (l, day) => `${(l.listMenuDay || []).map(x => `${day(x.date)}: ${x.fromDish ? esc(x.fromDish) + ' → ' : ''}<b class="kh3-up">${esc(x.toDish || 'chưa có món')}</b>`).join('<br>')} <span class="small muted">(${esc(l.targetMenuName || 'menu khác')}${l.portions ? `, ${U.num(l.portions)} suất` : ''})</span>`;
  APP.aprMenuText = menuText;
  const lineText = l => {
    const days = (l.listDate || []).map(dn).join(', ');
    if (l.requestType === 'MENU') return menuText(l, dn);
    const u = l.unitName || 'g';
    return `${days}: <b>${esc(l.dishName || '')}</b> ${U.num(l.standardSize)} ${esc(u)} → <b class="kh3-up">${U.num(l.requestedSize)} ${esc(u)}</b>`;
  };
  const where = c => [...new Set((c.listLine || []).flatMap(l => (l.listLocation || []).map(x => x.name)))].join(', ');
  const tagOf = s => s === 'APPROVED' ? UI.tag('TGĐ đã duyệt', 'green') : s === 'REJECTED' ? UI.tag('TGĐ không duyệt', 'red') : UI.tag('Chờ TGĐ duyệt', 'orange');

  function card(c, i) {
    const types = [...new Set((c.listLine || []).map(l => l.requestTypeLabel))].join(', ');
    const meals = [...new Set((c.listLine || []).map(l => (l.mealName || '').toLowerCase()))].join(', ');
    const reasons = [...new Set((c.listLine || []).map(l => l.reason).filter(Boolean))];
    const rj = P.rj === i;
    return `<article class="apr-sp-cd" data-spi="${i}"><div class="apr-sp-l"><h4>${esc(c.customerName || '')} <small>· ${esc(where(c))} · tuần ${U.date(U.day(c.weekStart)).slice(0, 5)}</small></h4>
      <div class="small muted">${esc(types)}${meals ? ', bữa ' + esc(meals) : ''} · gửi ${esc(c.sentByName || '')}${c.sentAt ? ' ' + esc(U.dt(c.sentAt)) : ''} · hạn ${esc(U.dt(c.deadline))}</div>
      <div class="apr-sp-ln">${(c.listLine || []).map(l => `<div>${lineText(l)}${l.warning ? ` <span class="small red-text">${esc(l.warning)}</span>` : ''}</div>`).join('')}</div>
      ${reasons.length ? `<div class="small">Lý do: ${esc(reasons.join('; '))}</div>` : ''}
      ${c.weeksInRow > 1 ? `<div class="small apr-sp-hs">Tuần thứ ${c.weeksInRow} liên tiếp khách xin</div>` : ''}
      ${(c.listPurchasedDate || []).length ? `<div class="small red-text">Đã có phiếu mua cho ${c.listPurchasedDate.map(d => dn(d) + ' ' + U.date(U.day(d)).slice(0, 5)).join(', ')} – duyệt thì bếp phải mua bù.</div>` : ''}</div>
      <div class="apr-sp-n"><b>${c.costMissing ? 'Chưa tính được' : money(c.extraCost)}</b><span class="small muted">${c.costMissing ? esc(((c.listLine || []).find(l => l.costMissingText) || {}).costMissingText || '') : 'cả tuần'}</span>${c.fcBefore == null && c.fcAfter == null ? '<span class="small muted">chưa có FC (món chưa đủ giá thành)</span>' : `<span class="small">FC ${pct(c.fcBefore)} → <b class="${c.fcOver ? 'red-text' : ''}">${pct(c.fcAfter)}</b></span>`}</div>
      <div class="apr-sp-a">${rj ? `<div class="apr-sp-rj"><span class="small muted">Báo Kinh doanh:</span>${ANSWERS.map(t => `<button type="button" class="btn sm" data-spno="${i}" data-why="${esc(t)}">${esc(t)}</button>`).join('')}<input class="input sm" id="spWhy" placeholder="Hoặc ghi câu trả lời khác" aria-label="Câu trả lời cho Kinh doanh"><button type="button" class="btn sm red" data-spno="${i}">Không duyệt</button><button type="button" class="btn sm" data-sprj="-1">Quay lại</button></div>`
        : `<button type="button" class="btn" data-sprj="${i}">Không duyệt</button><button type="button" class="btn primary" data-spok="${i}">Duyệt</button>`}</div></article>`;
  }

  // box: phần tử để vẽ (đầu tab Chờ tôi duyệt). Trả về false khi không có gì để hiện.
  APP.aprSpecial = (box) => {
    if (!box || !can()) return false;
    if (P.wait === null) { load(true).then(() => { if (box.isConnected) APP.aprSpecial(box); }); return true; }
    const w = P.wait, done = (P.done || []).slice(0, 8);
    if (!w.length && !done.length) { box.innerHTML = ''; return false; }
    const tot = w.reduce((a, c) => a + (c.costMissing ? 0 : c.extraCost || 0), 0), unk = w.filter(c => c.costMissing).length;
    const totText = !unk ? money(tot) : unk === w.length ? 'chưa tính được chi phí' : `${money(tot)}, ${unk} yêu cầu chưa tính được`;
    box.innerHTML = `<section class="apr-sp"><div class="apr-sp-h"><h3>Yêu cầu đặc biệt</h3>${w.length ? UI.tag(w.length + ' chờ duyệt', 'orange') : UI.tag('Đã quyết hết', 'green')}<span class="grow"></span>${w.length > 1 ? `<button type="button" class="btn" data-spall>Duyệt cả ${w.length}, ${totText}</button>` : ''}</div>
      ${w.length ? w.map(card).join('') : '<div class="small muted">Không còn yêu cầu nào chờ duyệt – Kinh doanh đã nhận kết quả.</div>'}
      ${done.length ? `<h4 class="apr-sp-dh">Đã quyết gần đây</h4>${done.map((c, i) => `<div class="apr-sp-cd off"><div class="apr-sp-l"><b>${esc(c.customerName || '')}</b> <span class="small muted">· ${esc(where(c))} · ${esc([...new Set((c.listLine || []).map(l => l.requestTypeLabel))].join(', '))} · ${c.costMissing ? 'chưa tính được chi phí' : money(c.extraCost)}</span>${(c.listLine || []).some(l => l.decisionNote) ? `<div class="small">${esc((c.listLine.find(l => l.decisionNote) || {}).decisionNote)}</div>` : ''}</div><div class="apr-sp-a">${tagOf(c.status)}<button type="button" class="btn sm" data-spun="${i}">Hoàn tác</button></div></div>`).join('')}` : ''}</section>`;
    const act = (path, body, msg) => Store.act(path, { json: body, tables: TABLES, quiet: true }).then(r => {
      UI.toast(esc(r.ok ? ((r.data && (r.data.listSkipped || []).length) ? msg + ' – ' + r.data.listSkipped.slice(0, 3).join('; ') : msg) : r.message || 'Không thực hiện được'), r.ok ? 'ok' : 'err');
      P.rj = null; return load(true).then(() => { if (box.isConnected) APP.aprSpecial(box); });
    });
    box.querySelectorAll('[data-spok]').forEach(b => b.onclick = () => { b.disabled = true; act('MealSpecialRequest/Decide', { listId: w[+b.dataset.spok].listRequestId, approve: true }, 'Đã duyệt – Kinh doanh và bếp nhận kết quả'); });
    box.querySelectorAll('[data-sprj]').forEach(b => b.onclick = () => { P.rj = +b.dataset.sprj; if (P.rj < 0) P.rj = null; APP.aprSpecial(box); const i = box.querySelector('#spWhy'); if (i) i.focus(); });
    box.querySelectorAll('[data-spno]').forEach(b => b.onclick = () => {
      const note = b.dataset.why || (box.querySelector('#spWhy') || {}).value || '';
      if (!note.trim()) return UI.toast('Chọn hoặc ghi câu trả lời cho Kinh doanh', 'warn');
      b.disabled = true; act('MealSpecialRequest/Decide', { listId: w[+b.dataset.spno].listRequestId, approve: false, note: note.trim() }, 'Đã báo Kinh doanh: không duyệt');
    });
    const all = box.querySelector('[data-spall]');
    if (all) all.onclick = () => UI.confirm(`Duyệt cả ${w.length} yêu cầu đặc biệt, ${unk === w.length ? totText : 'chi phí thêm ' + totText}?`, () => act('MealSpecialRequest/Decide', { listId: w.flatMap(c => c.listRequestId), approve: true }, `Đã duyệt ${w.length} yêu cầu`), { title: 'Duyệt cả', ok: 'Duyệt cả' });
    box.querySelectorAll('[data-spun]').forEach(b => b.onclick = () => act('MealSpecialRequest/Undo', { listId: done[+b.dataset.spun].listRequestId }, 'Đã đưa về Chờ duyệt'));
    return true;
  };
})();

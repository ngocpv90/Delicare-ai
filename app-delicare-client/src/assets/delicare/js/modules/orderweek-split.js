/* KHT-FIX-3 (D-232 a – f; mockup docs/frontend-handoff/assets/buoc-2-chia-suat): bữa Sáng, Đêm ở bước 2 chia suất theo lựa chọn.
 * Khung chia mở ngay dưới dòng bữa (máy tính, máy tính bảng) hoặc theo từng ngày (điện thoại): hàng = lựa chọn, cột = ngày; ô nền xám tự nhận phần còn lại.
 * orderweek.js gọi use(ctx) mỗi lần vẽ. Số đọc từ Order/GetWeekOverview (listMealOption = lựa chọn + món của tuần, ô listOption = suất từng lựa chọn).
 * Lưu: Order/SaveWeek listSplit / listMealTotal – một lần gửi = một giao dịch, kèm số đang thấy (listSeen) để không đè số người khác vừa sửa. */
(function () {
  const U = UTIL, esc = U.esc, N = v => U.num(v);
  const DOW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'], DF = { SANG: 3, DEM: 2 }, OWN = 6; // từ 6: menu riêng của khách – chỉ xem ở khung này
  const has = v => v !== null && v !== undefined, sum = a => a.reduce((x, y) => x + (Number(y) || 0), 0);
  const S = { week: '', open: new Set(), ex: {}, md: {}, er: null, chain: Promise.resolve(), wait: 0, drawing: false };
  let X = null;
  const sv = d => `<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${d}"/></svg>`;
  const IC = { ch: sv('m9 6 6 6-6 6'), all: sv('M4 6h9M4 12h5M4 18h9M14 12h7m-3-3 3 3-3 3'), mn: sv('M4 8h14l-3.5-3.5M20 16H6l3.5 3.5') };
  const MT = r => String(r.mealType || '').toUpperCase();
  const opts = mt => (X.d.listMealOption || []).filter(o => o.mealType === mt && o.optionNo > 0 && o.optionNo < OWN);
  const on = r => !!X && !!X.d.lcWeek && opts(MT(r)).length > 0;
  const kOf = (p, r) => p.deliveryLocationId + '|' + r.contractMealId;
  const nm = k => k >= OWN ? 'Menu riêng ' + k : 'Lựa chọn ' + k;
  const dl = i => `${DOW[i]} ${X.dm(X.days[i])}`;
  const daysOf = p => X.days.map((_, i) => i).filter(i => p.listCell[i] && p.listCell[i].status !== 'NOCONTRACT');
  // Suất từng lựa chọn đang hiện; ngày chưa có đơn: số gợi ý nằm ở Lựa chọn 1.
  const qOf = (r, i) => { const m = r.listCell[i], o = {}; if (!m) return o; if (has(m.quantity)) (m.listOption || []).forEach(x => { if (Number(x.quantity) > 0) o[x.optionNo] = Number(x.quantity); }); else if (Number(m.forecast) > 0) o[1] = Number(m.forecast); return o; };
  const listOf = q => Object.keys(q).map(Number).filter(k => q[k] > 0).sort((a, b) => a - b).map(k => ({ optionNo: k, quantity: q[k] }));
  const own = q => sum(Object.keys(q).filter(k => Number(k) < OWN).map(k => q[k]));
  const dish = (mt, k, i) => { const o = opts(mt).find(x => x.optionNo === k); return (o && o.listDish && o.listDish[i]) || ''; };
  // Lựa chọn tự nhận phần còn lại: khách ăn trọn một lựa chọn thì theo lựa chọn đó, còn lại là Lựa chọn 1 (D-227 c, D-232 b).
  const auto = (r, i) => { const l = listOf(qOf(r, i)).filter(x => x.optionNo < OWN); if (l.length === 1) return l[0].optionNo; if (dish(MT(r), 1, i) || !opts(MT(r)).length) return 1; const f = opts(MT(r)).find(o => o.listDish[i]); return f ? f.optionNo : 1; };
  // Lựa chọn đang hiện: mở sẵn Sáng 3, Đêm 2 (không quá số bước 1 đang có); điểm có suất ở lựa chọn sau thì tự hiện; + thêm tới hết lựa chọn của bước 1.
  function shownNos(p, r) {
    const all = opts(MT(r)).map(o => o.optionNo), used = new Set(daysOf(p).flatMap(i => listOf(qOf(r, i)).map(x => x.optionNo)).filter(k => k < OWN));
    let n = Math.max(Math.min(DF[MT(r)] || 1, all.length), Math.min(S.ex[kOf(p, r)] || 0, all.length));
    all.forEach((k, j) => { if (used.has(k)) n = Math.max(n, j + 1); });
    return all.slice(0, n).concat([...used].filter(k => !all.includes(k)).sort());
  }
  const privNos = (p, r) => [...new Set(daysOf(p).flatMap(i => listOf(qOf(r, i)).map(x => x.optionNo)).filter(k => k >= OWN))].sort();
  const canAdd = (p, r) => X.canEdit && shownNos(p, r).length < opts(MT(r)).length;
  const editable = (r, i) => X.canEdit && r.listCell[i] && !r.listCell[i].locked;

  // ---------- vẽ ----------
  const idx = (p, r) => X.idxOf(p) + '|' + p.listMealRow.indexOf(r);
  const dishHtml = t => { const a = String(t).split(' + '); return `<span class="dsn">${esc(a[0])}${a.length > 1 ? ` <i>+ ${esc(a.slice(1).join(' + '))}</i>` : ''}</span>`; };
  const delBtn = (p, r, k) => { const l = shownNos(p, r); return X.canEdit && l.length > (DF[MT(r)] || 1) && k === l[l.length - 1] ? `<button type="button" class="ib rm" data-lcrm="${idx(p, r)}|${k}" data-tip="Bỏ ${nm(k)}" aria-label="Bỏ ${nm(k)}">−</button>` : ''; };
  const addBtn = (p, r) => canAdd(p, r) ? `<button type="button" class="btn sm lcadd" data-lcadd="${idx(p, r)}">+ Thêm lựa chọn</button>` : '';
  const erOf = (p, r) => S.er && S.er.key === kOf(p, r) ? S.er : null;
  function field(p, r, k, i, mob) {
    const t = dish(MT(r), k, i), q = qOf(r, i), v = q[k] || 0, e = erOf(p, r), bad = e && e.k === k && e.i === i;
    if (!t && !v) return mob ? '<span class="muted">Chưa có món</span>' : '<span class="dsn no lc-no">Chưa có món</span>';
    const ro = !editable(r, i) || !t, a = k === auto(r, i);
    const f = ro || a ? `<span class="lca" title="${ro ? esc((r.listCell[i] || {}).lockReason || 'Chỉ xem') : 'Tự tính = tổng suất trừ các lựa chọn khác'}">${N(v)}</span>`
      : `<input class="lcq${bad ? ' er' : ''}" inputmode="numeric" placeholder="0" value="${bad ? esc(e.v) : v || ''}" data-lcq="${idx(p, r)}|${k}|${i}" aria-label="${nm(k)}, ${dl(i)}, ${esc(p.locationName || '')}"${bad ? ' aria-invalid="true"' : ''}>`;
    return mob ? f : f + (t ? dishHtml(t) : '<span class="dsn no">Chưa có món</span>');
  }
  const total = (r, i) => sum(Object.values(qOf(r, i)));
  const btn = (p, r, mob) => { if (!on(r)) return ''; const o = S.open.has(kOf(p, r)); return `<button type="button" class="lcx${mob ? ' lcm' : ''}" data-lcx="${idx(p, r)}" aria-expanded="${o}">${IC.ch}${mob ? (o ? 'Đóng chia lựa chọn' : 'Chia theo lựa chọn') : (shownNos(p, r).length + privNos(p, r).length) + ' lựa chọn'}</button>`; };
  function frame(p, r, cols) {
    if (!on(r) || !S.open.has(kOf(p, r))) return '';
    const ds = daysOf(p), nos = shownNos(p, r), e = erOf(p, r), wk = k => sum(ds.map(i => qOf(r, i)[k] || 0));
    const pour = k => X.canEdit && ds.some(i => editable(r, i)) ? `<button type="button" class="ib" data-lcall="${idx(p, r)}|${k}" data-tip="Dồn cả tuần vào ${nm(k)}" aria-label="Dồn toàn bộ suất cả tuần vào ${nm(k)}">${IC.all}</button>` : '';
    return `<tr class="lcp"><td colspan="${cols}"><div class="lcb"><table><colgroup><col class="n">${ds.map(() => '<col>').join('')}<col class="t"></colgroup><thead><tr><th>${esc(X.mealLbl(r))}, ${esc(p.locationName || '')}</th>${ds.map(i => `<th>${dl(i)}<b>${N(total(r, i))} suất</b></th>`).join('')}<th>Cả tuần</th></tr></thead><tbody>${nos.map(k => `<tr><th scope="row"><div class="lcn"><span>${nm(k)}</span>${delBtn(p, r, k)}${pour(k)}</div></th>${ds.map(i => `<td>${field(p, r, k, i)}</td>`).join('')}<td class="t">${wk(k) ? N(wk(k)) : '<span class="muted">–</span>'}</td></tr>`).join('')}${privNos(p, r).map(k => `<tr><th scope="row"><div class="lcn"><span title="Menu riêng của khách – đổi ở nút Đổi menu">${nm(k)}</span></div></th>${ds.map(i => `<td>${qOf(r, i)[k] ? `<span class="lca" title="Menu riêng của khách – đổi ở nút Đổi menu">${N(qOf(r, i)[k])}</span>${privDish(r, i, k)}` : '<span class="muted">–</span>'}</td>`).join('')}<td class="t">${N(wk(k))}</td></tr>`).join('')}</tbody></table>${e ? `<div class="lce" role="alert">${esc(e.t)}</div>` : `<div class="lch">${addBtn(p, r)}<span>${X.canEdit ? 'Ô nền xám tự tính phần còn lại.' : 'Chỉ xem.'}</span></div>`}</div></td></tr>`;
  }
  const privDish = (r, i, k) => { const s = ((r.listCell[i] || {}).listSet || []).find(x => String(x.name || '').endsWith(' ' + k)); return s && s.dishText ? `<span class="dsn">${esc(s.dishText)}</span>` : ''; };
  function mobile(p, r) {
    if (!on(r)) return '';
    const key = kOf(p, r), ds = daysOf(p), i = ds.includes(S.md[key]) ? S.md[key] : ds[0], e = erOf(p, r);
    if (!ds.length) return '';
    let h = btn(p, r, true); if (!S.open.has(key)) return h;
    h += `<div class="md"><div class="mdd" role="tablist" aria-label="Ngày">${ds.map(x => `<button type="button" role="tab" aria-selected="${x === i}" class="${x === i ? 'on' : ''}" data-lcmd="${idx(p, r)}|${x}">${DOW[x]}</button>`).join('')}</div><div class="small mdt">${dl(i)} · tổng <b>${N(total(r, i))}</b> suất</div>`;
    h += shownNos(p, r).map(k => `<div class="mdr"><div><b>${nm(k)}</b>${delBtn(p, r, k)}<small>${esc(dish(MT(r), k, i)) || 'Chưa có món'}</small></div>${dish(MT(r), k, i) || qOf(r, i)[k] ? field(p, r, k, i, true) + (editable(r, i) && dish(MT(r), k, i) ? `<button type="button" class="ib" data-lcday="${idx(p, r)}|${k}|${i}" title="Dồn hết suất ngày này" aria-label="Dồn hết suất ${dl(i)} vào ${nm(k)}">${IC.all}</button>` : '') : ''}</div>`).join('');
    h += privNos(p, r).filter(k => qOf(r, i)[k]).map(k => `<div class="mdr"><div><b>${nm(k)}</b><small>Menu riêng của khách – đổi ở nút Đổi menu</small></div><span class="lca">${N(qOf(r, i)[k])}</span></div>`).join('');
    return h + `${e ? `<div class="mde" role="alert">${esc(e.t)}</div>` : ''}${addBtn(p, r)}</div>`;
  }
  // Chữ nhỏ dưới ô tổng: "Lựa chọn 3" (ăn trọn lựa chọn khác) / "Chia 3 loại"; Lựa chọn 1 không ghi gì. null = bữa này không chia lựa chọn.
  function tag(r, i) {
    if (!on(r)) return null;
    const l = listOf(qOf(r, i)), name = x => { const s = ((r.listCell[i] || {}).listSet || []).find(y => String(y.name || '').endsWith(' ' + x.optionNo)); return dish(MT(r), x.optionNo, i) || (s && s.dishText) || ''; };
    if (!l.length || l.length === 1 && l[0].optionNo === 1) return '';
    if (l.length === 1) return `<span class="ow-nx chia" title="${esc(name(l[0]))}">${nm(l[0].optionNo)}</span>`;
    return `<span class="ow-nx chia" title="${esc(l.map(x => `${nm(x.optionNo)}: ${N(x.quantity)} – ${name(x)}`).join('\n'))}">Chia ${l.length} loại</span>`;
  }
  // Cuối bảng khi lọc một bữa Sáng / Đêm: bếp nấu từng lựa chọn (cộng các điểm giao đang hiện) + đồ uống cả ngày.
  function kitchen(rows, meal, cols) {
    if (!X.d.lcWeek || !meal || !opts(meal).length) return '';
    const l = rows.flatMap(p => p.listMealRow.filter(r => MT(r) === meal).map(r => ({ p, r }))); if (!l.length) return '';
    const ds = X.days.map((_, i) => i).filter(i => l.some(x => daysOf(x.p).includes(i)));
    const at = (k, i) => sum(l.map(x => daysOf(x.p).includes(i) ? (k ? qOf(x.r, i)[k] : total(x.r, i)) : 0)), wk = k => sum(ds.map(i => at(k, i)));
    const nos = opts(meal).map(o => o.optionNo).filter((k, j) => j < (DF[meal] || 1) || wk(k) > 0), priv = [6, 7, 8, 9].filter(k => wk(k) > 0), drink = (X.d.listMealOption || []).find(o => o.mealType === meal && o.optionNo === 0);
    const cell = (v, t) => `<td>${v ? `<b>${N(v)}</b>${t ? `<span class="dsn" title="${esc(t)}">${esc(String(t).split(' + ')[0])}</span>` : ''}` : '<span class="muted">–</span>'}</td>`;
    const row = (n, f, w) => `<tr><th scope="row">${n}</th>${ds.map(f).join('')}<td class="t">${w ? N(w) : '–'}</td></tr>`;
    return `<tr class="lcp"><td colspan="${cols}"><div class="lcb bk"><table><colgroup><col class="n">${ds.map(() => '<col>').join('')}<col class="t"></colgroup><thead><tr><th>Bếp nấu bữa ${X.label(meal).toLowerCase()}</th>${ds.map(i => `<th>${dl(i)}</th>`).join('')}<th>Cả tuần</th></tr></thead><tbody>${nos.map(k => row(nm(k), i => cell(at(k, i), dish(meal, k, i)), wk(k))).join('')}${priv.map(k => row(nm(k), i => cell(at(k, i), 'menu của khách'), wk(k))).join('')}${drink && drink.listDish.some(Boolean) ? row('Đồ uống cả ngày', i => cell(drink.listDish[i] ? at(0, i) : 0, drink.listDish[i]), sum(ds.map(i => drink.listDish[i] ? at(0, i) : 0))) : ''}</tbody></table></div></td></tr>`;
  }

  // ---------- lưu: đổi ngay trên màn, gửi lần lượt; hết hàng chờ mới tải lại số ----------
  const find = (pid, cm) => { const p = X.points().find(x => x.deliveryLocationId === pid), r = p && p.listMealRow.find(x => x.contractMealId === cm); return r ? { p, r } : null; };
  function send(p, json, ok) {
    const wk = X.week; S.wait++;
    const run = () => Store.act('Order/SaveWeek', { json: Object.assign({ customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: wk }, json), tables: ['Order', 'OrderLine', 'ApprovalRequest'], quiet: true }).catch(() => ({ ok: false })).then(res => {
      S.wait--;
      const bad = res.ok && res.data ? (res.data.listDay || []).filter(x => ['ERROR', 'APPROVAL', 'SKIPPED'].includes(x.action) && x.message).map(x => X.dm(x.mealDate) + ': ' + esc(x.message)).concat((res.data.listWarning || []).map(esc)) : null;
      if (!bad) UI.toast(esc(res.message || 'Không lưu được'), 'err'); else if (bad.length) UI.toast(bad.join('<br>'), 'warn');
      if (bad) ok(bad.length > 0);
      if (!S.wait && X.week === wk) X.reload();
    });
    S.chain = S.chain.then(run, run);
  }
  // list = [{ i, q: { lựa chọn: suất } }]; đổi cả tổng (Hoàn tác) khi undo = true.
  function put(p, r, list, msg, undo) {
    const old = list.map(x => ({ i: x.i, q: qOf(r, x.i) })), seen = list.map(x => ((r.listCell[x.i] || {}).listOption || []).map(o => ({ optionNo: o.optionNo, quantity: Number(o.quantity) })));
    list.forEach(x => { const m = r.listCell[x.i]; m.quantity = sum(Object.values(x.q)); m.listOption = listOf(x.q); });
    S.er = null; X.redraw();
    const pid = p.deliveryLocationId, cm = r.contractMealId;
    send(p, { listSplit: list.map((x, j) => ({ mealDate: X.days[x.i], contractMealId: cm, total: sum(Object.values(x.q)), listOption: listOf(x.q), listSeen: seen[j], undo: !!undo })) }, () => {
      if (undo) return UI.toast(msg, 'ok');
      UI.undoToast(msg, () => { const n = find(pid, cm); if (n) put(n.p, n.r, old, 'Đã hoàn tác', true); }, 9);
    });
  }
  function setOne(p, r, k, i, raw) {
    const a = auto(r, i), q = qOf(r, i), T = own(q), v = Number(String(raw).replace(/\D/g, '')) || 0, rest = sum(Object.keys(q).map(Number).filter(x => x < OWN && x !== k && x !== a).map(x => q[x]));
    if (v === (q[k] || 0)) { if (S.er) { S.er = null; X.redraw(); } return true; }
    if (rest + v > T) {
      S.er = { key: kOf(p, r), k, i, v: raw, t: `${dl(i)}: ${nm(k)} nhập ${N(v)}, chỉ còn ${N(T - rest)} suất để chia (tổng ${N(T)}). Sửa số này hoặc tăng tổng suất.` };
      X.redraw(); return false;
    }
    put(p, r, [{ i, q: Object.assign({}, q, { [k]: v, [a]: T - rest - v }) }], `Đã lưu ${dl(i)}: ${nm(k)} ${N(v)} suất, ${nm(a)} còn ${N(T - rest - v)}`);
    return true;
  }
  function pour(p, r, k, ds) {
    const out = [], skip = [], lock = [];
    ds.forEach(i => {
      const q = qOf(r, i), T = own(q); if (!T) return;
      if (!editable(r, i)) return lock.push(DOW[i]);
      if (!dish(MT(r), k, i)) return skip.push(DOW[i]);
      if (q[k] === T) return;
      out.push({ i, q: Object.assign(Object.fromEntries(Object.entries(q).filter(([x]) => Number(x) >= OWN)), { [k]: T }) });
    });
    const tail = (skip.length ? ` Bỏ qua ${skip.join(', ')} vì chưa có món.` : '') + (lock.length ? ` Bỏ qua ${lock.join(', ')} vì đã khóa.` : '') + (privNos(p, r).length ? ' Giữ nguyên menu riêng của khách.' : '');
    if (!out.length) return UI.toast(skip.length || lock.length ? esc(`Không dồn được ngày nào.${tail}`) : `Không có suất nào cần dồn vào ${nm(k)}`, 'warn');
    put(p, r, out, esc(`${p.locationName || ''}: dồn ${out.length} ngày bữa ${X.mealLbl(r).toLowerCase()} vào ${nm(k)}. Tổng suất không đổi.${tail}`));
  }
  function remove(p, r, k) {
    const key = kOf(p, r), n = shownNos(p, r).length - 1, was = S.ex[key];
    const out = daysOf(p).filter(i => qOf(r, i)[k]).map(i => { const q = qOf(r, i), v = q[k], o = Object.assign({}, q); delete o[k]; o[1] = (o[1] || 0) + v; return { i, q: o, v }; });
    if (out.some(x => !editable(r, x.i))) return UI.toast(`${nm(k)} còn suất ở ngày đã khóa nên chưa bỏ được`, 'warn');
    if (out.some(x => !dish(MT(r), 1, x.i))) return UI.toast(`Lựa chọn 1 chưa có món ở ngày ${nm(k)} đang có suất. Chuyển suất sang lựa chọn khác trước.`, 'warn');
    S.ex[key] = n;
    if (!out.length) { S.er = null; return X.redraw(); }
    if (was) S.ex[key] = Math.min(was, n);
    put(p, r, out.map(x => ({ i: x.i, q: x.q })), `Đã bỏ ${nm(k)}, ${N(sum(out.map(x => x.v)))} suất chuyển về Lựa chọn 1`);
  }
  // Sửa tổng suất của một ô (mọi bữa): giảm dưới số đã chia thì các lựa chọn khác giảm theo tỉ lệ (máy chủ tính, D-232 e). Có Hoàn tác.
  function saveTotal(p, r, i, v) {
    const m = r.listCell[i], q = qOf(r, i), had = has(m.quantity) || has(m.forecast), old = has(m.quantity) ? Number(m.quantity) : Number(m.forecast) || 0;
    const parts = listOf(q), a = parts.length === 1 ? parts[0].optionNo : 1, extra = sum(parts.filter(x => x.optionNo !== a).map(x => x.quantity)), cut = v < extra;
    const pid = p.deliveryLocationId, cm = r.contractMealId, seen = X.d.lcWeek ? (m.listOption || []).map(o => ({ optionNo: o.optionNo, quantity: Number(o.quantity) })) : null;
    send(p, { listMealTotal: [{ mealDate: X.days[i], contractMealId: cm, quantity: v, listSeen: seen }] }, warned => {
      if (warned) return;
      const t = esc(`Đã lưu ${p.locationName || ''} · ${X.mealLbl(r)} ${DOW[i]}: ${N(v)} suất.${cut ? ' Các lựa chọn khác giảm theo tỉ lệ.' : ''}`);
      if (!had) return UI.toast(t, 'ok');
      UI.undoToast(t, () => { const n = find(pid, cm); if (!n) return; if (parts.length > 1 || on(n.r)) put(n.p, n.r, [{ i, q }], 'Đã hoàn tác', true); else send(n.p, { listMealTotal: [{ mealDate: X.days[i], contractMealId: cm, quantity: old }] }, () => UI.toast('Đã hoàn tác', 'ok')); }, 9);
    });
  }

  // ---------- gắn sự kiện ----------
  function bind(box) {
    const flat = X.points(), at = s => { const a = s.split('|').map(Number), p = flat[a[0]]; return { p, r: p.listMealRow[a[1]], a }; };
    const click = (sel, k, f) => box.querySelectorAll(sel).forEach(b => { b.onclick = e => { e.stopPropagation(); f(at(b.dataset[k])); }; });
    box.querySelectorAll('.lcp').forEach(x => { x.onclick = e => e.stopPropagation(); });
    click('[data-lcx]', 'lcx', ({ p, r }) => { const k = kOf(p, r); S.open.has(k) ? S.open.delete(k) : S.open.add(k); S.er = null; X.redraw(); });
    click('[data-lcadd]', 'lcadd', ({ p, r }) => { S.ex[kOf(p, r)] = shownNos(p, r).length + 1; S.er = null; X.redraw(); });
    click('[data-lcrm]', 'lcrm', ({ p, r, a }) => remove(p, r, a[2]));
    click('[data-lcall]', 'lcall', ({ p, r, a }) => pour(p, r, a[2], daysOf(p)));
    click('[data-lcday]', 'lcday', ({ p, r, a }) => pour(p, r, a[2], [a[3]]));
    click('[data-lcmd]', 'lcmd', ({ p, r, a }) => { S.md[kOf(p, r)] = a[2]; S.er = null; X.redraw(); });
    const see = s => [...document.querySelectorAll(s)].find(y => y.offsetParent);
    box.querySelectorAll('[data-lcq]').forEach(x => {
      const id = x.dataset.lcq, { p, r, a } = at(id);
      x.onclick = e => e.stopPropagation(); x.onfocus = () => x.select();
      x.oninput = () => { const v = x.value.replace(/\D/g, ''); if (v !== x.value) x.value = v; };
      x.onkeydown = e => {
        if (e.key === 'Enter') {
          e.preventDefault(); const l = shownNos(p, r), nxt = l.slice(l.indexOf(a[2]) + 1).map(k => `[data-lcq="${a[0]}|${a[1]}|${k}|${a[3]}"]`);
          x.blur(); const er = S.er, n = er ? `[data-lcq="${id}"]` : nxt.find(s => see(s)), t = n && see(n); if (t) t.focus({ preventScroll: true });
        } else if (e.key === 'Escape') { e.preventDefault(); x.value = qOf(r, a[3])[a[2]] || ''; S.er = null; x.blur(); X.redraw(); }
      };
      x.onblur = () => { if (S.drawing || !x.isConnected) return; const er = S.er; if (er && er.v === x.value && er.k === a[2] && er.i === a[3]) return; const n = find(p.deliveryLocationId, r.contractMealId); if (n) setOne(n.p, n.r, a[2], a[3], x.value); };
    });
  }
  // Vẽ lại (đổi ô, tải số mới) giữ ô đang gõ và vị trí cuộn ngang.
  const KEYS = ['owei', 'lcq', 'lcx', 'lcall', 'lcadd', 'lcmd', 'lcday'];
  function keep(box) {
    const e = document.activeElement, w = box.querySelector('.table-wrap'), o = { x: w ? w.scrollLeft : 0 };
    if (e && box.contains(e)) { const k = KEYS.find(n => e.dataset && e.dataset[n]); if (k) { o.s = `[data-${k}="${e.dataset[k]}"]`; if (k === 'lcq' || k === 'owei') o.v = e.value; if (k === 'owei') o.s = `[data-owe="${e.dataset.owei}"]`; o.k = k; } }
    S.drawing = true; return o;
  }
  function restore(box, o) {
    const w = box.querySelector('.table-wrap'); if (w && o.x) w.scrollLeft = o.x;
    let e = o.s && [...box.querySelectorAll(o.s)].find(y => y.offsetParent);
    if (e && o.k === 'owei') { e.click(); e = [...box.querySelectorAll('[data-owei]')].find(y => y.offsetParent); } // ô tổng đang gõ: mở lại đúng ô, giữ số vừa gõ
    if (e) { e.focus({ preventScroll: true }); if (has(o.v) && e.value !== o.v) { e.value = o.v; e.setSelectionRange(o.v.length, o.v.length); } }
    S.drawing = false;
  }
  APP.owSplit = {
    use: ctx => { X = ctx; if (S.week !== ctx.week) Object.assign(S, { week: ctx.week, open: new Set(), ex: {}, md: {}, er: null }); },
    on, btn, frame, mobile, tag, kitchen, bind, keep, restore, saveTotal, busy: () => S.wait > 0, drawing: () => S.drawing, icon: IC,
  };
})();

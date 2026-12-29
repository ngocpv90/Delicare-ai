/* KHT-FIX-3 (D-232 m, n, o; mockup docs/frontend-handoff/assets/dinh-luong-mon + ke-hoach-tuan): bước 4 của Kế hoạch tuần "Duyệt kế hoạch".
 * Mọi số đọc từ WeekPlan/GetDetail › board (một nguồn: đúng tập suất đang hiện ở bước 2). Tiền = null khi không có quyền hoặc thực đơn chưa công bố (máy chủ không trả).
 *   top(d)  = thay đổi so với bản trước · dải duyệt 3 chặng · 5 thẻ có so tuần trước.
 *   body()  = Tổng hợp (biểu đồ, Cần chú ý, bảng Kế hoạch cả tuần, Ngoài đăng ký, ô thử chi phí) · Theo khách hàng · Theo menu.
 * Hộp chi tiết: ô của điểm giao, giá thành từng món (WeekPlan/GetMenuCost), đơn ngoài đăng ký (chỉ xem). */
(function () {
  const U = UTIL, esc = U.esc, I = U.icon;
  const DOW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  const nf = (v, a, b) => Number(v).toLocaleString('vi-VN', { minimumFractionDigits: a, maximumFractionDigits: b });
  const no = v => v === null || v === undefined;
  const full = v => no(v) ? '' : nf(Math.round(v), 0, 0) + ' ₫';
  // Triệu đồng: 778,9 · số dưới 0,1 triệu giữ 2 số lẻ cho khỏi thành 0,0.
  const tr = v => { const a = Math.abs(v) / 1e6; return nf(v / 1e6, 1, a && a < 0.095 ? 3 : 1); };
  const TR = v => no(v) ? '<span class="muted">–</span>' : `<span title="${full(v)}">${tr(v)}</span>`;
  const N = v => Number(v) ? U.num(v) : '<span class="muted">–</span>';
  const P = v => nf(v, 0, 1) + '\u00a0%';
  const lim = b => Number(b.fcTargetPct) || 65;
  const fcCls = (b, v) => v > lim(b) ? 'red' : v > lim(b) - 5 ? 'orange' : 'green';
  const fcTag = (b, v) => no(v) ? '<span class="muted">–</span>' : UI.tag(P(v), fcCls(b, v));
  // Món chưa có giá: ô của một lựa chọn không hiện FC (D-232 l).
  const fcOf = (b, x) => no(x.fcPct) && x.missingCost && !no(x.cost) ? UI.tag(`thiếu giá ${U.num(x.missingCost)} món`, 'orange') : fcTag(b, x.fcPct);
  const days = b => DOW.map((n, i) => ({ n, d: U.addDays(U.day(b.weekStart), i) }));
  const dl = (b, i) => { const x = days(b)[i]; return `${x.n} ${U.date(x.d).slice(0, 5)}`; };
  const money = d => !!(d.canSeeMoney && d.board && d.board.published);
  const S = { open: new Set(), week: '', cost: 0 };
  const sync = d => { const w = U.day(d.board.weekStart); if (S.week !== w) { S.week = w; S.open = new Set(); S.cost = 0; } };

  // ---------------------------------------------------------------- phần đầu
  function stages(d) {
    const NAME = ['Kinh doanh trình', 'COO duyệt', 'Tổng giám đốc duyệt'];
    const at = v => v ? U.dt(v) : '';
    return `<div class="wb-ap" role="list" aria-label="Các chặng duyệt">${(d.listStage || []).map((s, i) => {
      const sub = [s.state === 'wait' && i > 0 ? '' : s.text, String(s.who || '').replace(/\s*\([^()]*\)$/, ''), s.at ? at(s.at) : s.dueAt && s.state === 'doing' ? 'hạn ' + at(s.dueAt) : ''].filter(Boolean).join(' · ');
      return `<span role="listitem" class="${s.state}"${s.note ? ` title="${esc(s.note)}"` : ''}><i>${s.state === 'done' ? '✓' : s.state === 'back' ? '!' : i + 1}</i><span><b>${NAME[i] || esc(s.name || '')}</b>${sub ? `<small>${esc(sub)}</small>` : ''}</span></span>`;
    }).join('<em></em>')}</div>`;
  }
  function delta(v, p, costly) {
    if (no(v) || no(p)) return '<span class="muted">chưa có số tuần trước</span>';
    if (!Number(p)) return '<span class="muted">chưa có số tuần trước</span>';
    const x = (v - p) / Math.abs(p) * 100, r = Math.round(x * 10) / 10;
    if (!r) return 'bằng tuần trước';
    return `<span class="${(r > 0) === !costly ? 'up' : 'dn'}">${r > 0 ? 'tăng' : 'giảm'} ${P(Math.abs(r))}</span> so tuần trước`;
  }
  const card = (l, v, s, tip) => `<article class="card kpi"${tip ? ` title="${esc(tip)}"` : ''}><div class="kpi-body"><div class="kpi-label">${l}</div><div class="kpi-value">${v}</div><div class="kpi-note">${s}</div></div></article>`;
  function cards(d) {
    const b = d.board, p = b.prev || {};
    if (!money(d)) return b.published ? UI.kpis([card('Tổng suất', U.num(b.portions), delta(b.portions, p.portions)), card('Khách đã chốt', P(b.confirmedPct), 'số suất đã xác nhận')], 'compact wb-k5') : '';
    const sp = Number(b.specialCost) || 0;
    return UI.kpis([
      card('Tổng suất', U.num(b.portions), delta(b.portions, p.portions)),
      card('Doanh thu dự kiến', tr(b.revenue) + ' tr', delta(b.revenue, p.revenue), full(b.revenue)),
      card('Nguyên liệu dự kiến', tr(b.cost) + ' tr', (sp ? `gồm ${sp > 0 ? '+' : '−'}${tr(Math.abs(sp))} tr yêu cầu đặc biệt<br>` : '') + delta(b.cost, p.cost, true), full(b.cost)),
      card('FC cả tuần', no(b.fcPct) ? '–' : `<span class="${b.fcPct > lim(b) ? 'dn' : ''}">${P(b.fcPct)}</span>`, `ngưỡng ${P(lim(b))} · ${no(p.fcPct) ? 'chưa có số tuần trước' : 'tuần trước ' + P(p.fcPct)}`),
      card('Lãi sau nguyên liệu', tr(b.profit) + ' tr', delta(b.profit, p.profit), full(b.profit)),
    ], 'compact wb-k5');
  }
  const diffRows = l => `<div class="table-wrap"><table class="table wb-df"><thead><tr><th>Loại</th><th>Ở đâu</th><th>Trước</th><th>Sau</th></tr></thead><tbody>${l.map(x => `<tr><td>${esc(x.kind)}</td><td>${esc(x.where || '')}</td><td class="muted">${esc(x.before || '')}</td><td><b>${esc(x.after || '')}</b></td></tr>`).join('')}</tbody></table></div>`;
  function diffLine(d) {
    const b = d.board, o = d.basis; if (!o) return '';
    const out = [];
    if (money(d) && !no(o.profit)) { const x = b.profit - o.profit; out.push(`Lãi sau nguyên liệu: ${TR(o.profit)} → <b>${TR(b.profit)} triệu</b>${Math.abs(x) >= 1 ? ` (<span class="${x < 0 ? 'dn' : 'up'}">${x < 0 ? 'giảm' : 'tăng'} ${tr(Math.abs(x))}</span>)` : ''}`, `FC ${no(o.fcPct) ? '–' : P(o.fcPct)} → <b>${no(b.fcPct) ? '–' : P(b.fcPct)}</b>`); }
    out.push(`Suất ${U.num(o.portions)} → <b>${U.num(b.portions)}</b>`);
    return `<p class="wb-dl">${out.join(' · ')}</p>`;
  }
  function diff(d) {
    const l = d.listDiff || []; if (!d.diffBase || !l.length) return '';
    const t = d.diffBase === 'SUBMITTED' ? 'Thay đổi từ lúc trình duyệt' : 'Thay đổi so với bản đã duyệt';
    return `<section class="card panel wb-diff"><h3>${t}: ${U.num(l.length)} chỗ</h3>${diffRows(l.slice(0, 12))}${l.length > 12 ? `<div class="small muted mt">và ${U.num(l.length - 12)} chỗ khác <button type="button" class="btn sm" data-wbdf>Xem đủ</button></div>` : ''}${diffLine(d)}</section>`;
  }
  function top(d) {
    const b = d.board, it = d.item; if (!b) return '';
    sync(d);
    let h = '';
    if (it.runUnapproved) h += `<div class="notice bad wp-lock">${I('alert')}<div><b>Đang chạy, chưa duyệt kế hoạch.</b> Bếp, kho và giao hàng vẫn làm theo số suất đang có.</div></div>`;
    if (!b.published) h += `<div class="notice warn wp-lock">${I('alert')}<div>Thực đơn ở bước 1 chưa được Tổng giám đốc duyệt công bố nên mới có số suất tạm tính. Doanh thu, nguyên liệu và lãi hiện sau khi thực đơn được công bố.</div></div>`;
    return h + `<div class="wb-top">${stages(d)}${diff(d)}${cards(d)}${money(d) && Number(b.noDish) ? `<div class="small muted wb-nd">Tiền chưa gồm ${U.num(b.noDish)} suất chưa có món.</div>` : ''}</div>`;
  }

  // ---------------------------------------------------------------- Tổng hợp
  function chart(d) {
    const b = d.board, l = b.listDay, m = v => Number(v) ? Math.round(v / 1e5) / 10 : null, G = '#8DB87A', C = '#E3A264';
    return `<div class="wb-ch"><h3>Doanh thu và nguyên liệu từng ngày (triệu đồng)</h3>${UI.chart({ type: 'bar', h: 190, title: 'Doanh thu và nguyên liệu từng ngày, triệu đồng', labels: DOW, fullLabels: DOW.map((_, i) => dl(b, i)), legend: false, bare: true, noTable: true, unit: 'triệu',
      barText: (v, narrow) => no(v) ? '' : nf(v, narrow ? 0 : 1, narrow ? 0 : 1), series: [{ name: 'Doanh thu', values: l.map(x => m(x.revenue)), color: G }, { name: 'Nguyên liệu', values: l.map(x => m(x.cost)), color: C }] })}
      <div class="wb-fc" aria-label="FC từng ngày">${l.map((x, i) => `<span title="FC ${dl(b, i)}">${fcTag(b, x.fcPct)}</span>`).join('')}</div>
      <div class="small muted wb-lg"><i style="background:${G}"></i>Doanh thu <i style="background:${C}"></i>Nguyên liệu · nhãn dưới là FC, ngưỡng ${P(lim(b))}</div></div>`;
  }
  const over = v => Math.abs(v) >= 1e5 ? tr(v) + ' tr' : full(v);
  function attention(d) {
    const b = d.board, l = b.listAttention || [], max = 4, rest = l.length - max;
    const row = (x, i) => `<div class="wb-at"><span>${esc(x.text || '')}</span>${x.kind === 'FC' ? `${fcTag(b, x.fcPct)}<b class="dn" title="${full(x.excess)}">vượt ${over(x.excess)}</b>` : x.kind === 'NO_DISH' ? UI.tag('Chờ bổ sung', 'red') : UI.tag('Thiếu giá', 'orange')}<button type="button" class="btn sm" data-wbat="${i}">Xem</button></div>`;
    // Suất chưa có món, món chưa có giá làm tiền thấp hơn thật: mục của loại đó không nằm trong 4 mục đầu thì vẫn nêu một dòng tổng.
    const seen = new Set(l.slice(0, max).map(x => x.kind));
    const more = (d.listWarn || []).filter(w => /chưa có món/.test(w) ? !seen.has('NO_DISH') : /chưa có giá/.test(w) ? !seen.has('MISSING_COST') : !/yêu cầu đặc biệt chưa quyết/.test(w));
    let h = `<div class="wb-att"><h3>Cần chú ý</h3>${l.slice(0, max).map(row).join('')}`;
    if (d.specialPendingGroups) h += `<div class="wb-at"><span>${U.num(d.specialPendingGroups)} yêu cầu đặc biệt chưa quyết, đang tính theo chuẩn</span><button type="button" class="btn sm" data-wbyc>Xem</button></div>`;
    more.forEach(w => { h += `<div class="wb-at"><span>${esc(w)}</span></div>`; });
    if (!l.length && !d.specialPendingGroups && !more.length) h += `<div class="small muted">${money(d) ? `Không có ngày nào vượt FC ${P(lim(b))}.` : 'Không có gì cần chú ý.'}</div>`;
    const hint = [l.some(x => x.kind === 'FC') ? `“Vượt” là số tiền nguyên liệu cao hơn mức ${P(lim(b))} giá bán.` : '', rest > 0 ? `Còn ${U.num(rest)} mục <button type="button" class="wb-lk" data-wball>xem tất cả</button> hoặc mở tab Theo khách hàng.` : ''].filter(Boolean).join(' ');
    return h + (hint ? `<div class="small muted wb-ht">${hint}</div>` : '') + '</div>';
  }
  function weekTable(d) {
    const b = d.board, can = money(d);
    const cell = c => {
      if (c.noServe && !Number(c.portions)) return UI.tag('Không phục vụ', 'gray');
      if (!Number(c.portions)) return '<span class="muted">–</span>';
      return `<b>${U.num(c.portions)}</b>${(c.listItem || []).map(x => `<${x.key ? 'button type="button" data-wbmn="' + esc(x.key) + '"' : 'div'} class="wb-mm${x.custom ? ' c' : ''}">${esc(x.text || '')} · ${U.num(x.quantity)}</${x.key ? 'button' : 'div'}>`).join('')}${Number(c.noDish) ? UI.tag('Chưa có món' + (Number(c.noDish) !== Number(c.portions) ? ' · ' + U.num(c.noDish) : ''), 'red') : ''}`;
    };
    const line = (t, f, cls) => `<tr class="${cls || ''}"><td>${t}</td>${b.listDay.map((x, i) => `<td class="num" data-label="${dl(b, i)}">${Number(x.portions) ? f(x) : '<span class="muted">–</span>'}</td>`).join('')}<td class="num" data-label="Cả tuần"><b>${f(b)}</b></td></tr>`;
    return `<div class="table-wrap wb-w"><table class="table wb-t"><thead><tr><th>${b.published ? 'Kế hoạch cả tuần' : 'Số suất tạm tính'}</th>${b.listDay.map((_, i) => `<th class="num">${dl(b, i)}</th>`).join('')}<th class="num">Cả tuần</th></tr></thead><tbody>
      ${(b.listMeal || []).map(m => `<tr class="wb-ml"><td><b>${esc(m.mealName || '')}</b><small>${b.published ? 'suất và menu' : 'suất'}</small></td>${m.listCell.map((c, i) => `<td data-label="${dl(b, i)}">${cell(c)}</td>`).join('')}<td class="num" data-label="Cả tuần"><b>${N(m.portions)}</b></td></tr>`).join('')}
      ${line('<b>Tổng suất</b>', x => U.num(x.portions), 'gr')}${can ? line('Doanh thu (tr)', x => TR(x.revenue)) + line('Nguyên liệu (tr)', x => TR(x.cost)) + line('FC', x => fcTag(b, x.fcPct)) + line('Lãi sau nguyên liệu (tr)', x => TR(x.profit)) + after(d) : ''}</tbody></table></div>`;
  }
  // D-232 (m.9): lãi sau chi phí thử = lãi − chi phí × ĐÚNG số suất trên thẻ.
  const left = x => no(x.profit) ? null : x.profit - S.cost * x.portions;
  function after(d) {
    if (!S.cost) return '';
    const b = d.board, f = x => { const v = left(x); return `<b class="${v < 0 ? 'dn' : 'up'}">${TR(v)}</b>`; };
    return `<tr data-wbaf><td>Lãi sau chi phí ước tính (tr)</td>${b.listDay.map((x, i) => `<td class="num" data-label="${dl(b, i)}">${Number(x.portions) ? f(x) : '<span class="muted">–</span>'}</td>`).join('')}<td class="num" data-label="Cả tuần">${f(b)}</td></tr>`;
  }
  const costNote = d => S.cost ? `₫ mỗi suất. Lãi sau chi phí: <b class="${left(d.board) < 0 ? 'dn' : 'up'}" title="${full(left(d.board))}">${tr(left(d.board))} tr</b>, không lưu.` : '₫ mỗi suất. Nhập thử để xem lãi sau chi phí, không lưu.';
  function offRow(d) {
    const o = d.board.off; if (!o || !Number(o.portions)) return '';
    const can = money(d);
    return `<div class="wb-off"><div><b>Ngoài đăng ký tuần</b> <span class="muted">không cộng vào các số trên</span><div class="small">${o.listReason.map(r => `${esc(r.name || '')}: ${U.num(r.listOrder.length)} đơn, ${U.num(r.portions)} suất`).join(' · ')}</div></div><span><b>${U.num(o.portions)}</b> suất</span>${can ? `<span>Doanh thu <b>${TR(o.revenue)}</b> tr</span><span>Nguyên liệu <b>${TR(o.cost)}</b> tr</span>` : ''}<button type="button" class="btn sm" data-wboff>Xem đơn</button></div>`;
  }
  function sumTab(d) {
    const can = money(d);
    return `${d.board.published ? `<div class="wb-two${can ? '' : ' one'}">${can ? chart(d) : ''}${attention(d)}</div>` : ''}${weekTable(d)}${offRow(d)}${can ? `<div class="wb-cp"><label for="wbCost">Nhân công và chi phí chung ước tính</label><input class="input" id="wbCost" inputmode="numeric" placeholder="chưa nhập" value="${S.cost ? U.num(S.cost) : ''}"><span class="small" id="wbCostN">${costNote(d)}</span></div>` : ''}`;
  }

  // ---------------------------------------------------------------- Theo khách hàng
  function custTab(d) {
    const b = d.board, can = money(d), qty = '<span class="muted">–</span>';
    const nums = x => `<td class="num" data-label="Suất">${N(x.portions)}</td>${can ? `<td class="num" data-label="Doanh thu (tr)">${TR(x.revenue)}</td><td class="num" data-label="Nguyên liệu (tr)">${TR(x.cost)}</td><td class="num" data-label="FC">${fcTag(b, x.fcPct)}</td><td class="num" data-label="Lãi (tr)"><b>${TR(x.profit)}</b></td>` : ''}`;
    let h = '';
    const some = b.listCustomer.filter(c => Number(c.portions)), none = b.listCustomer.length - some.length;
    some.forEach(c => {
      const on = S.open.has(c.customerId);
      h += `<tr class="cu"><td><button type="button" class="wb-op" data-wbop="${c.customerId}" aria-expanded="${on}">${on ? '▾' : '▸'} ${esc(c.name || '')}</button></td>${nums(c)}${c.listDay.map((x, i) => `<td class="num" data-label="${dl(b, i)}">${Number(x.portions) ? U.num(x.portions) + (can ? `<div>${fcTag(b, x.fcPct)}</div>` : '') : qty}</td>`).join('')}</tr>`;
      if (on) c.listPoint.forEach(p => p.listMeal.filter(m => Number(m.portions)).forEach((m, j) => {
        h += `<tr class="pt"><td>${j ? '' : `<b>${esc(p.name || '')}</b> ${UI.tag(p.confirmed ? 'Khách đã chốt' : 'Chưa chốt', p.confirmed ? 'green' : 'orange')}<br>`}<span class="small muted">${esc(m.mealName || '')}${no(m.price) ? '' : ' · ' + full(m.price)}</span></td>${nums(m)}${m.listCell.map((x, i) => {
          if (!Number(x.portions)) return `<td class="num" data-label="${dl(b, i)}">${qty}</td>`;
          const l = x.listPart, one = l.length === 1 ? l[0] : null;
          const t = one ? (one.key ? `<div class="${one.custom || one.sizeText ? 'nx' : 'muted'}">${esc(one.sizeText || one.mainText || one.name || '')}</div>` : UI.tag('Chưa có món', 'red')) : `<div class="nx">Chia ${l.length} loại</div>`;
          return `<td class="num" data-label="${dl(b, i)}"><button type="button" class="wb-ce" data-wbce="${p.deliveryLocationId}|${m.mealType}|${i}">${U.num(x.portions)}${t}${can && (!one || one.key) ? fcOf(b, one || x) : ''}</button></td>`;
        }).join('')}</tr>`;
      }));
    });
    return `<div class="table-wrap wb-w"><table class="table wb-t wb-c"><thead><tr><th>Khách hàng, điểm giao, bữa</th><th class="num">Suất</th>${can ? '<th class="num">Doanh thu (tr)</th><th class="num">Nguyên liệu (tr)</th><th class="num">FC</th><th class="num">Lãi (tr)</th>' : ''}${b.listDay.map((_, i) => `<th class="num">${dl(b, i)}</th>`).join('')}</tr></thead><tbody>${h}</tbody><tfoot><tr><td>Cả tuần</td>${nums(b)}${b.listDay.map((x, i) => `<td class="num" data-label="${dl(b, i)}">${N(x.portions)}</td>`).join('')}</tr></tfoot></table></div>
      <div class="wb-foot small muted"><span>Bấm tên khách để mở từng điểm giao và menu. Bấm một ô để xem ${can ? 'giá bán, giá thành từng món' : 'món'}.</span>${none ? `<span>${U.num(none)} khách chưa có suất tuần này không hiện ở đây.</span>` : ''}<span class="nx">Màu cam: menu khác mặc định</span></div>`;
  }

  // ---------------------------------------------------------------- Theo menu
  function menuTab(d) {
    const b = d.board, can = money(d);
    const l = b.listMenu.slice().sort((x, y) => can ? (no(y.fcPct) ? -1 : y.fcPct) - (no(x.fcPct) ? -1 : x.fcPct) || y.portions - x.portions : x.day - y.day);
    if (!l.length) return '<div class="empty">Tuần này chưa có menu nào có suất.</div>';
    return `<div class="table-wrap wb-w"><table class="table wb-m"><thead><tr><th>Menu</th><th>Món</th><th>Ngày</th><th class="num">Suất</th>${can ? '<th class="num">Giá thành một suất</th><th class="num">Giá bán bình quân</th><th class="num">FC</th><th class="num">Lãi (tr)</th>' : ''}</tr></thead><tbody>${l.map(m => `<tr><td><button type="button" class="wb-op" data-wbmn="${esc(m.key)}">${esc(m.mainText || m.name || '')}</button><div class="small ${m.custom ? 'nx' : 'muted'}">${esc(m.mealName || '')} · ${esc(m.name || '')}</div></td><td class="small muted" data-label="Món">${esc(m.dishText || '')}</td><td data-label="Ngày">${dl(b, m.day)}</td><td class="num" data-label="Suất">${N(m.portions)}</td>${can ? `<td class="num" data-label="Giá thành một suất">${full(m.unitCost)}</td><td class="num" data-label="Giá bán bình quân">${full(m.avgPrice)}</td><td class="num" data-label="FC">${fcOf(b, m)}</td><td class="num" data-label="Lãi (tr)"><b>${TR(m.profit)}</b></td>` : ''}</tr>`).join('')}</tbody></table></div>
      <div class="wb-foot small muted"><span>${can ? 'Xếp theo FC cao nhất. ' : ''}Bấm tên menu để xem định lượng${can ? ' và giá thành' : ''} từng món.</span></div>`;
  }

  // ---------------------------------------------------------------- hộp chi tiết
  const dishTable = (x, can) => `<table class="table wb-pv"><thead><tr><th>Món</th><th>Định lượng một suất</th>${can ? '<th class="num">Giá thành</th>' : ''}</tr></thead><tbody>${x.listDish.map(m => `<tr><td>${esc(m.name || '')}</td><td class="small">${esc(m.portionText || '') || '<span class="muted">chưa có công thức</span>'}</td>${can ? `<td class="num">${no(m.cost) ? UI.tag('chưa có giá', 'orange') : full(m.cost)}</td>` : ''}</tr>`).join('')}${can ? `<tr><td><b>Một suất</b></td><td></td><td class="num"><b>${full(x.unitCost)}</b></td></tr>` : ''}</tbody></table>`;
  function loadDishes(d, box, key) {
    Store.query('WeekPlan/GetMenuCost', { WeekStart: U.day(d.board.weekStart), Key: key }).then(x => { if (box.isConnected) box.innerHTML = x.ok && x.data ? dishTable(x.data, money(d)) : `<div class="small muted">${esc(x.message || 'Không tải được định lượng')}</div>`; });
  }
  const lazy = (d, m) => m.querySelectorAll('[data-wbdish]').forEach(e => loadDishes(d, e, e.dataset.wbdish));
  const g4 = l => `<div class="wb-g4">${l.map(([a, v]) => `<div><span>${a}</span><b>${v}</b></div>`).join('')}</div>`;
  function menuBox(d, key) {
    const b = d.board, m = b.listMenu.find(x => x.key === key), can = money(d); if (!m) return;
    UI.modal({ title: esc(m.mainText || m.name || ''), sub: `${esc(m.mealName || '')} ${dl(b, m.day)} · ${esc(m.name || '')}`, size: 'md',
      body: g4([['Số suất', U.num(m.portions)]].concat(can ? [['Giá thành một suất', full(m.unitCost)], ['Giá bán bình quân', full(m.avgPrice)], ['FC', fcOf(b, m)]] : [])) + `<div data-wbdish="${esc(key)}" class="small muted">Đang tải định lượng…</div>`,
      foot: '<button class="btn" data-close>Đóng</button>', onMount: x => lazy(d, x) });
  }
  function cellBox(d, loc, meal, i) {
    const b = d.board, can = money(d); let c, p;
    b.listCustomer.forEach(x => x.listPoint.forEach(y => { if (y.deliveryLocationId === loc) { c = x; p = y; } }));
    const m = p && p.listMeal.find(x => x.mealType === meal), x = m && m.listCell[i]; if (!x) return;
    UI.modal({ title: `${esc(c.name || '')} · ${esc(p.name || '')}`, sub: `${esc(m.mealName || '')} ${dl(b, i)} · ${p.confirmed ? 'khách đã chốt' : 'khách chưa chốt'}${x.suggested ? ' · số gợi ý, chưa có đơn' : ''}`, size: 'md',
      body: x.listPart.map(o => !o.key ? `<div class="notice warn">${I('alert')}<div>${U.num(o.portions)} suất chưa có món nên chưa tính được giá thành.</div></div>`
        : `<div class="wb-pt"><p><b>${esc(o.mainText || o.name || '')}</b> <span class="muted">${esc(o.name || '')}</span> ${o.custom ? UI.tag('Khác mặc định', 'orange') : ''}${o.sizeText ? ` ${UI.tag(o.sizeText, 'orange')}` : ''}</p>${g4([['Số suất', U.num(o.portions)]].concat(can ? [['Giá bán', full(o.price)], ['Giá thành', full(o.unitCost) + ' ' + fcOf(b, o)], ['Lãi mỗi suất', full(o.price - o.unitCost)]] : []))}${can ? `<p class="small">Lãi cả bữa <b title="${full(o.profit)}">${tr(o.profit)} triệu</b></p>` : ''}<div data-wbdish="${esc(o.key)}" class="small muted">Đang tải định lượng…</div></div>`).join(''),
      foot: '<button class="btn" data-close>Đóng</button>', onMount: q => lazy(d, q) });
  }
  function offBox(d) {
    const o = d.board.off, can = money(d);
    UI.modal({ title: 'Đơn ngoài đăng ký tuần', sub: `${U.num(o.portions)} suất${can ? ` · doanh thu ${tr(o.revenue)} tr · nguyên liệu ${tr(o.cost)} tr` : ''}. Chỉ để xem, không cộng vào kế hoạch.`, size: 'lg',
      body: o.listReason.map(r => `<h4 class="wb-h4">${esc(r.name || '')} <span class="muted">${U.num(r.listOrder.length)} đơn · ${U.num(r.portions)} suất</span></h4><div class="table-wrap"><table class="table wb-oft"><thead><tr><th>Đơn</th><th>Ngày ăn</th><th>Khách hàng, điểm giao</th><th>Trạng thái</th><th class="num">Suất</th>${can ? '<th class="num">Doanh thu</th><th class="num">Nguyên liệu</th>' : ''}</tr></thead><tbody>${r.listOrder.map(x => `<tr><td>${esc(x.orderNumber || '')}</td><td>${U.date(x.mealDate)}</td><td>${esc(x.customerName || '')}<div class="small muted">${esc(x.locationName || '')}</div></td><td>${esc(x.statusName || '')}</td><td class="num">${U.num(x.portions)}</td>${can ? `<td class="num">${full(x.revenue)}</td><td class="num">${full(x.cost)}</td>` : ''}</tr>`).join('')}</tbody></table></div>`).join(''),
      foot: '<button class="btn" data-close>Đóng</button>' });
  }

  // ---------------------------------------------------------------- gắn sự kiện. ctx = { go(tab), step(n), redraw() }
  function bind(el, d, ctx) {
    const b = d.board, on = (s, f) => el.querySelectorAll(s).forEach(e => { e.onclick = () => f(e); });
    const see = x => { if (x.kind === 'NO_DISH') return ctx.step(1); if (x.kind === 'MISSING_COST') return ctx.go('menu'); cellBox(d, x.deliveryLocationId, x.mealType, x.day); };
    on('[data-wbdf]', () => UI.modal({ title: `Thay đổi: ${U.num(d.listDiff.length)} chỗ`, size: 'lg', body: diffRows(d.listDiff), foot: '<button class="btn" data-close>Đóng</button>' }));
    on('[data-wbat]', e => see(b.listAttention[Number(e.dataset.wbat)]));
    on('[data-wbyc]', () => ctx.go('yc'));
    on('[data-wball]', () => UI.modal({ title: `Cần chú ý: ${U.num(b.listAttention.length)} mục`, size: 'lg', foot: '<button class="btn" data-close>Đóng</button>',
      body: b.listAttention.map((x, i) => `<div class="wb-at"><span>${esc(x.text || '')}</span>${x.kind === 'FC' ? `${fcTag(b, x.fcPct)}<b class="dn">vượt ${over(x.excess)}</b>` : ''}<button type="button" class="btn sm" data-at="${i}">Xem</button></div>`).join(''),
      onMount: (m, close) => m.querySelectorAll('[data-at]').forEach(e => { e.onclick = () => { const x = b.listAttention[Number(e.dataset.at)]; if (x.kind !== 'FC') close(); see(x); }; }) }));
    on('[data-wboff]', () => offBox(d));
    on('[data-wbmn]', e => menuBox(d, e.dataset.wbmn));
    on('[data-wbce]', e => { const [l, m, i] = e.dataset.wbce.split('|'); cellBox(d, l, m, Number(i)); });
    on('[data-wbop]', e => { const k = e.dataset.wbop; S.open.has(k) ? S.open.delete(k) : S.open.add(k); ctx.redraw(); const n = el.querySelector(`[data-wbop="${k}"]`); if (n) n.focus({ preventScroll: true }); });
    const c = el.querySelector('#wbCost');
    if (c) c.oninput = () => {
      S.cost = Math.max(0, Number(String(c.value).replace(/[^\d]/g, '')) || 0); c.value = S.cost ? U.num(S.cost) : '';
      const old = el.querySelector('[data-wbaf]'); if (old) old.remove();
      const tb = el.querySelector('.wb-t tbody'); if (tb && S.cost) tb.insertAdjacentHTML('beforeend', after(d));
      el.querySelector('#wbCostN').innerHTML = costNote(d);
    };
  }
  // Câu tóm tắt trong hộp Trình duyệt / Duyệt.
  function brief(d) {
    const b = d.board; if (!b) return '';
    return `<p><b>${U.num(b.portions)}</b> suất${money(d) ? ` · doanh thu <b>${tr(b.revenue)}</b> triệu · nguyên liệu <b>${tr(b.cost)}</b> triệu · FC <b>${no(b.fcPct) ? '–' : P(b.fcPct)}</b> · lãi sau nguyên liệu <b>${tr(b.profit)}</b> triệu` : ''}.</p>${d.specialPendingGroups ? `<p>Còn ${U.num(d.specialPendingGroups)} yêu cầu đặc biệt chưa quyết, đang tính theo chuẩn.</p>` : ''}`;
  }
  APP.wpSum = { top, body: (d, t) => { if (!d.board) return ''; sync(d); return t === 'kh' ? custTab(d) : t === 'menu' ? menuTab(d) : sumTab(d); }, bind, brief, diffRows, diffLine, confirmed: d => d.board && Number(d.board.portions) ? `Khách đã chốt ${P(d.board.confirmedPct)} số suất` : '', seen: d => `Tôi đã xem mục Cần chú ý và các ngày vượt FC ${P(d.board ? lim(d.board) : 65)}` };
})();

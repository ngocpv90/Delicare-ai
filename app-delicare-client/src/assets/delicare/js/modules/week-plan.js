/* KHT-3 (D-228 – anh chốt 2026-12-26; mockup docs/frontend-handoff/assets/ke-hoach-tuan): Kế hoạch tuần.
 * Danh sách: một dòng / một tuần (Tuần · Tình trạng · Việc tiếp theo · Suất · Doanh thu · FC · Lãi · nút theo vai trò), tab Tất cả / Đang lập / Chờ duyệt / Đã duyệt / Đang chạy / Đã qua.
 * Chi tiết: thanh 4 bước (xem được mọi bước; bước khóa xám + lý do). Ghép khung – KHÔNG viết lại màn cũ:
 *   Bước 1 = cả màn Thực đơn tuần (APP.SCREENS['menu-menu'] – tab Lịch tuần) · Bước 2 = cả màn Đăng ký suất tuần (APP.SCREENS['crm-order-week'])
 *   Bước 3 = tab Menu thêm theo khách của Thực đơn tuần + "Lấy menu riêng tuần trước cho tất cả khách"
 *   Bước 4 = Tổng hợp (khác biệt, cần chú ý, trình / duyệt hai cấp) · Theo khách hàng / Theo menu (tab Giá vốn & biên cũ) · Nguyên liệu (tab NL cũ) · Lịch sử duyệt.
 * URL giữ tuần / bước / tab / điểm giao (#/week-plan?week=…&step=…&t=…&loc=…). Link nội bộ của hai màn cũ (?week=, ?loc=, ?tab=) ở lại trong khung (móc APP.href khi đang ở màn này).
 * Máy chủ: WeekPlan/GetList · GetDetail · Submit · Recall · Decide · GetCopyAllSets · CopyAllSets. Doanh thu / lãi: máy chủ chỉ trả cho người có quyền (D-228 l). */
(function () {
  const U = UTIL, esc = U.esc, I = U.icon, SID = 'week-plan';
  const st = { tab: 'all', list: null, listBusy: false, week: null, step: null, t: 'tong', d: null, dKey: '', other: 0 };
  const LTABS = [['all', 'Tất cả'], ['lap', 'Đang lập'], ['cho', 'Chờ duyệt'], ['ok', 'Đã duyệt'], ['run', 'Đang chạy'], ['past', 'Đã qua']];
  const T4 = [['tong', 'Tổng hợp'], ['kh', 'Theo khách hàng'], ['menu', 'Theo menu'], ['nl', 'Nguyên liệu'], ['hist', 'Lịch sử duyệt']];
  const COLOR = { MENU_DRAFT: 'gray', MENU_BACK: 'red', MENU_WAIT: 'orange', PORTION: 'blue', PLAN_DRAFT: 'blue', PLAN_WAIT: 'orange', PLAN_BACK: 'red', PLAN_ADJ: 'purple', PLAN_OK: 'green', RUN: 'green', PAST: 'gray' };
  const dm = d => d ? U.date(U.day(d)).slice(0, 5) : '';
  const range = w => `${dm(w)} – ${dm(U.addDays(w, 6))}`;
  const dt = d => d ? U.dt(d) : '';
  const money = v => v === null || v === undefined ? '–' : U.num(Math.round(v));
  // Thẻ chỉ số trên điện thoại: số tiền rút gọn (43,1 tr) cho vừa thẻ; máy tính để đủ số.
  const kmoney = v => v === null || v === undefined ? '–' : window.innerWidth < 700 ? UI.chartShort(Math.round(v)) : money(v);
  const pct = v => v === null || v === undefined ? '–' : (Math.round(v * 10) / 10).toLocaleString('vi-VN') + ' %';
  const iso = d => String(d || '').slice(0, 10);
  const go = q => { location.hash = baseHref(SID + (q ? '?' + q : '')); };

  // ------------------------------------------------------------ giữ link của màn cũ trong khung
  const baseHref = APP.href;
  APP.href = id => {
    if (APP.current === SID && typeof id === 'string') {
      const m = /^(menu-menu|crm-order-week)(?:\?(.*))?$/.exec(id);
      if (m) {
        const q = new URLSearchParams(m[2] || ''), w = q.get('week');
        if (!w && !q.get('loc')) return baseHref(SID);
        let step = m[1] === 'menu-menu' ? 1 : 2;
        if (st.step === 3 && step === 1 && q.get('tab') === 'extra') step = 3;
        if (st.step === 4 && ((step === 1 && q.get('tab') === 'margin') || (step === 2 && q.get('tab') === 'NL'))) step = 4;
        q.delete('week');
        const rest = q.toString();
        return baseHref(`${SID}?week=${w || st.week}&step=${step}${step === 4 ? '&t=' + st.t : ''}${rest ? '&' + rest : ''}`);
      }
    }
    return baseHref(id);
  };

  // ------------------------------------------------------------ danh sách
  function loadList() {
    st.listBusy = true; st.pastFull = false;
    return Store.query('WeekPlan/GetList', {}).then(x => { st.listBusy = false; if (x.ok) st.list = x.data; return x; });
  }
  // Tab Đã qua: lần đầu mở mới tính đủ số suất các tuần cũ (danh sách chính chỉ tính từ 4 tuần trước – cho nhanh); giữ số đếm các tab khác.
  function loadPast() {
    if (st.pastFull || !st.list) return Promise.resolve();
    return Store.query('WeekPlan/GetList', { Tab: 'past' }).then(x => {
      if (!x.ok || !st.list) return;
      st.pastFull = true;
      st.list.listData = st.list.listData.filter(r => r.tab !== 'past').concat(x.data.listData || [])
        .sort((a, b) => String(b.weekStart).localeCompare(String(a.weekStart)));
    });
  }

  function actionBtn(r) {
    const lbl = r.action === 'APPROVE' ? 'Duyệt' : r.action === 'DO' ? 'Làm tiếp' : 'Xem';
    const cls = r.action === 'APPROVE' ? 'orange' : r.action === 'DO' ? 'primary' : '';
    return `<button class="btn sm ${cls}" data-wpopen="${iso(r.weekStart)}" data-wpstep="${r.actionStep}">${lbl}</button>`;
  }

  function nextCell(r) {
    if (!r.nextWhat) return '<span class="muted">–</span>';
    return `<div><b>${esc(r.nextWho || '')}</b>${r.nextWho ? ' · ' : ''}${esc(r.nextWhat)}</div>${r.nextDue ? `<div class="small ${r.overdue ? 'red-text wp-late' : 'muted'}">Hạn ${esc(dt(r.nextDue))}${r.overdue ? ' – quá hạn' : ''}</div>` : ''}`;
  }

  function listView(el, f) {
    const d = st.list, money2 = d && d.canSeeMoney;
    const newBtn = Store.perm('menu-menu').add !== false && APP.menuWeekCreate ? `<button class="btn primary" id="wpNew">${I('plus')} Lập kế hoạch tuần</button>` : '';
    let h = APP.header(f, newBtn, { noNote: true, noSub: true });
    if (d && !d.enabled) h += `<div class="notice warn">${I('alert')}<div>Kế hoạch tuần đang <b>tắt</b> – thực đơn và đăng ký suất chạy theo luật cũ (một cấp duyệt). Màn này chỉ để xem tình trạng.</div></div>`;
    const cnt = (d && d.tabCounts) || {};
    h += `<div class="card panel dl-card dl-wrap dl-in"><div class="tabs dl-tabs" role="tablist">${LTABS.map(([k, l]) => `<button type="button" class="tab ${st.tab === k ? 'active' : ''}" data-wptab="${k}">${l}${cnt[k] ? ` <span class="count">${cnt[k]}</span>` : ''}</button>`).join('')}</div><div id="wpBody"></div></div>`;
    el.innerHTML = h;
    const body = el.querySelector('#wpBody');
    if (!d) { body.innerHTML = '<div class="muted small">Đang tải…</div>'; if (!st.listBusy) loadList().then(() => st.tab === 'past' ? loadPast() : null).then(() => el.isConnected && APP.current === SID && !st.week && listView(el, f)); }
    else {
      const rows = (d.listData || []).filter(r => st.tab === 'all' || r.tab === st.tab);
      body.innerHTML = rows.length ? `<div class="table-wrap"><table class="table wp-list"><thead><tr><th>Tuần</th><th>Tình trạng</th><th>Việc tiếp theo</th><th class="num">Suất</th>${money2 ? '<th class="num">Doanh thu</th><th class="num">FC</th><th class="num">Lãi sau nguyên liệu</th>' : ''}<th></th></tr></thead><tbody>${rows.map(r => `<tr>
          <td><b>Tuần ${r.weekNo}</b> · ${range(iso(r.weekStart))}${r.weekTag ? ` ${UI.tag(r.weekTag, r.weekTag === 'Tuần này' ? 'green' : 'blue')}` : ''}</td>
          <td>${UI.tag(r.stateName || '', COLOR[r.state] || 'gray')}</td>
          <td>${nextCell(r)}</td>
          <td class="num">${r.portions ? U.num(r.portions) : '–'}${r.points ? `<div class="small muted">${r.confirmedPoints}/${r.points} điểm đã chốt</div>` : ''}</td>
          ${money2 ? `<td class="num">${money(r.revenue)}</td><td class="num">${pct(r.fcPct)}</td><td class="num">${money(r.profit)}</td>` : ''}
          <td class="num">${actionBtn(r)}</td></tr>`).join('')}</tbody></table></div>`
        : '<div class="empty">Không có tuần nào ở mục này.</div>';
    }
    el.querySelectorAll('[data-wptab]').forEach(b => b.onclick = () => { st.tab = b.dataset.wptab; history.replaceState(history.state, '', baseHref(SID + (st.tab !== 'all' ? '?tab=' + st.tab : ''))); listView(el, f); if (st.tab === 'past' && !st.pastFull) loadPast().then(() => { if (APP.current === SID && st.tab === 'past' && el.isConnected) listView(el, f); }); });
    el.querySelectorAll('[data-wpopen]').forEach(b => b.onclick = () => go(`week=${b.dataset.wpopen}&step=${b.dataset.wpstep}`));
    const nb = el.querySelector('#wpNew');
    if (nb) nb.onclick = () => APP.menuWeekCreate(el, APP.FN['menu-menu'], d && d.nextWeek ? iso(d.nextWeek) : null);
  }

  // ------------------------------------------------------------ chi tiết
  function loadDetail(force) {
    const key = st.week;
    if (!force && st.d && st.dKey === key) return Promise.resolve();
    return Store.query('WeekPlan/GetDetail', { WeekStart: key }).then(x => { if (st.week !== key) return; if (x.ok) { st.d = x.data; st.dKey = key; } else UI.toast(esc(x.message || 'Không tải được kế hoạch tuần'), 'err'); });
  }

  function stepBar() {
    const d = st.d, it = d && d.item;
    const steps = (d && d.listStep) || [1, 2, 3, 4].map(n => ({ no: n, name: ['Thực đơn tuần', 'Đăng ký suất', 'Menu riêng của khách', 'Duyệt kế hoạch'][n - 1], state: 'wait' }));
    const head = it ? `<div class="wp-head"><div><b>Tuần ${it.weekNo} · ${range(iso(it.weekStart))}</b>${it.weekTag ? ' ' + UI.tag(it.weekTag, 'blue') : ''} ${UI.tag(it.stateName || '', COLOR[it.state] || 'gray')}</div>
      <div class="small">${it.nextWhat ? `Việc tiếp theo: <b>${esc(it.nextWho || '')}</b> · ${esc(it.nextWhat)}${it.nextDue ? ` · hạn ${esc(dt(it.nextDue))}` : ''}` : ''}</div>
      <div class="wp-nav"><button class="btn sm" data-wpweek="-7" title="Tuần trước">‹</button><button class="btn sm" data-wplist>Danh sách tuần</button><button class="btn sm" data-wpweek="7" title="Tuần sau">›</button></div></div>` : '';
    return `<div class="card panel wp-steps" data-wpbar>${head}<div class="stepper wp-stepper">${steps.map(s => `<div class="step ${s.state === 'done' ? 'done' : ''} ${st.step === s.no ? 'current' : ''} ${s.state === 'lock' ? 'wp-lock' : ''}">
      <a href="${baseHref(`${SID}?week=${st.week}&step=${s.no}`)}" data-wpstepgo="${s.no}" title="${esc(s.lockReason || s.summary || '')}"><div class="dot">${s.state === 'done' ? '✓' : s.no}</div><div class="lbl">${esc(s.name)}</div>
      <small>${esc(s.lockReason ? '🔒 ' + s.lockReason : s.summary || '')}</small></a></div>`).join('')}</div></div>`;
  }

  // Màn cũ vẽ lại nội dung (tải xong, bấm tab…) → gắn lại thanh 4 bước sau tiêu đề trang (chỉ khi vẫn ở đúng tuần / bước).
  function mount(el, f) {
    const put = () => {
      if (el.querySelector('[data-wpbar]')) return;
      const tmp = document.createElement('div'); tmp.innerHTML = stepBar() + (st.step === 3 ? step3Bar() : '') + (st.step === 4 && st.t !== 'tong' && st.t !== 'hist' ? step4Tabs() : '');
      const hd = el.querySelector('.page-heading');
      const nodes = [...tmp.children];
      if (hd) nodes.reverse().forEach(n => hd.after(n)); else nodes.reverse().forEach(n => el.prepend(n));
      bindBar(el, f);
    };
    if (el._wpmo) el._wpmo.disconnect();
    const mo = new MutationObserver(() => { if (APP.current !== SID || !el.isConnected) { mo.disconnect(); return; } if (!el.querySelector('[data-wpbar]')) put(); });
    el._wpmo = mo;
    put();
    mo.observe(el, { childList: true, subtree: false });
  }

  function bindBar(el, f) {
    el.querySelectorAll('[data-wplist]').forEach(b => b.onclick = () => go(st.tab !== 'all' ? 'tab=' + st.tab : ''));
    el.querySelectorAll('[data-wpweek]').forEach(b => b.onclick = () => go(`week=${U.addDays(st.week, Number(b.dataset.wpweek))}&step=${st.step}`));
    el.querySelectorAll('[data-wpcopyall]').forEach(b => b.onclick = () => copyAll(el, f));
    el.querySelectorAll('[data-wpt4] [data-wpt]').forEach(b => b.onclick = () => go(t4Link(b.dataset.wpt)));
  }

  // Bước 3 (D-228 e): thanh hành động riêng – "Lấy menu riêng tuần trước cho tất cả khách" (xem trước → áp dụng từng điểm, lỗi một điểm không làm hỏng điểm khác).
  function step3Bar() {
    const d = st.d, lock = d && d.locks && d.locks.customerMenu, can = Store.perm('crm-order-week').edit !== false;
    return `<div class="card panel wp-s3" data-wps3><div class="row-between"><div class="small">Thêm menu (tối đa 3 mỗi bữa), đổi menu cả khách, hoàn tác – làm ở bảng dưới (tab Menu thêm theo khách).</div>
      ${can ? `<button class="btn" data-wpcopyall ${lock ? `disabled title="${esc(lock)}"` : ''}>${I('copy')} Lấy menu riêng tuần trước cho tất cả khách</button>` : ''}</div>${lock ? `<div class="small muted mt">🔒 ${esc(lock)}</div>` : ''}</div>`;
  }

  function copyAll(el, f) {
    Store.query('WeekPlan/GetCopyAllSets', { WeekStart: st.week }).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không xem trước được'), 'err');
      const d = x.data, ok = d.listPoint.filter(p => p.result === 'OK');
      const table = list => `<div class="table-wrap"><table class="table"><thead><tr><th>Khách – điểm giao</th><th>Kết quả</th><th class="num">Menu</th></tr></thead><tbody>${list.map(p => `<tr><td>${esc(p.customerName || '')} – ${esc(p.locationName || '')}</td><td>${p.result === 'OK' ? UI.tag('Lấy được', 'green') : p.result === 'SKIP' ? UI.tag('Bỏ qua', 'gray') : UI.tag('Lỗi', 'red')}${p.message ? `<div class="small muted">${esc(p.message)}</div>` : ''}</td><td class="num">${p.setCount || ''}</td></tr>`).join('')}</tbody></table></div>`;
      UI.modal({ title: 'Lấy menu riêng tuần trước cho tất cả khách', size: 'lg',
        body: `<p class="small">Xem trước: <b>${ok.length}</b> điểm giao lấy được, ${d.skipCount} bỏ qua, ${d.errorCount} lỗi. Chạy lại không cộng trùng (menu đã có tuần này được bỏ qua).</p>${table(d.listPoint)}`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="wpCaOk" ${ok.length ? '' : 'disabled'}>Áp dụng ${ok.length} điểm giao</button>`,
        onMount: (m, close) => {
          const b = m.querySelector('#wpCaOk');
          b.onclick = () => { b.disabled = true; Store.act('WeekPlan/CopyAllSets', { form: { WeekStart: st.week }, tables: ['Order', 'OrderLine'] }).then(r => {
            b.disabled = false; if (!r.ok || !r.data) return; close();
            UI.toast(esc(`Đã lấy menu riêng cho ${r.data.okCount} điểm giao` + (r.data.errorCount ? ` – ${r.data.errorCount} điểm lỗi` : '')), r.data.errorCount ? 'warn' : 'ok');
            st.d = null; APP.refresh();
          }); };
        } });
    });
  }

  // ------------------------------------------------------------ bước 4 – tổng hợp
  function step4(el, f) {
    const d = st.d, it = d.item, can = d.canSeeMoney;
    let h = APP.header(f, step4Buttons(d), { noNote: true, noSub: true });
    h += `<div class="card panel dl-card dl-wrap dl-in"><div class="tabs dl-tabs" role="tablist">${T4.map(([k, l]) => `<button type="button" class="tab ${st.t === k ? 'active' : ''}" data-wpt="${k}">${l}</button>`).join('')}</div><div id="wp4"></div></div>`;
    el.innerHTML = h;
    const box = el.querySelector('#wp4');
    if (st.t === 'hist') box.innerHTML = histTable(d);
    else box.innerHTML = summary(d, it, can);
    el.querySelectorAll('[data-wpt]').forEach(b => b.onclick = () => go(t4Link(b.dataset.wpt)));
    const other = el.querySelector('#wpOther');
    if (other) other.oninput = () => { st.other = Number(other.value) || 0; const p = el.querySelector('#wpAfter'); if (p) p.textContent = money((it.profit || 0) - st.other * (it.portions || 0)); };
    el.querySelectorAll('[data-wp4]').forEach(b => b.onclick = () => act4(el, f, b.dataset.wp4));
  }

  // Bước 4 khi tab là màn cũ (Theo khách hàng / Theo menu = Giá vốn & biên, Nguyên liệu): thanh tab của bước 4 gắn cùng thanh bước.
  function step4Tabs() {
    return `<div class="card panel wp-t4" data-wpt4><div class="tabs dl-tabs" role="tablist">${T4.map(([k, l]) => `<button type="button" class="tab ${st.t === k ? 'active' : ''}" data-wpt="${k}">${l}</button>`).join('')}</div>${st.t === 'nl' ? NL_NOTE : ''}</div>`;
  }
  // AC6 (KHT): giải thích vì sao tiền ở tab Nguyên liệu khác «Tiền nguyên liệu» của Tổng hợp.
  const NL_NOTE = '<div class="small muted wp-nl-note">Tab này là tiền nguyên liệu <b>còn phải mua</b>: nhu cầu từ ngày mai, đã trừ tồn kho dùng được, hàng đang về và tồn an toàn, tính theo đơn giá nhà cung cấp. «Tiền nguyên liệu» ở Tổng hợp là giá vốn món theo công thức × số suất cả tuần (gồm cả ngày đã qua). Hai số chênh nhau do tồn kho / hàng đang về, ngày đã qua, hao hụt trong định mức và đơn giá mua khác giá vốn món.</div>';
  const t4Link = k => `week=${st.week}&step=4&t=${k}${k === 'kh' || k === 'menu' ? '&tab=margin' : k === 'nl' ? '&tab=NL' : ''}`;

  function step4Buttons(d) {
    const b = [];
    if (d.canDecide) b.push(`<button class="btn orange" data-wp4="approve">${I('check')} Duyệt kế hoạch</button>`, `<button class="btn" data-wp4="reject">Trả lại</button>`);
    if (d.canSubmit) b.push(`<button class="btn primary" data-wp4="submit">${I('msg')} ${d.item.state === 'PLAN_ADJ' || d.item.state === 'PLAN_BACK' ? 'Trình duyệt lại kế hoạch' : 'Trình duyệt toàn bộ kế hoạch'}</button>`);
    else if (!d.canDecide && d.locks && d.locks.submitPlan && Store.perm('crm-order-week').edit !== false) b.push(`<button class="btn" disabled title="${esc(d.locks.submitPlan)}">Trình duyệt kế hoạch</button>`);
    if (d.canRecall) b.push(`<button class="btn" data-wp4="recall">Rút lại để sửa</button>`);
    return b.join('');
  }

  function summary(d, it, can) {
    const pub = it.menuState === 'PUBLISHED' || it.menuState === 'EXPIRED';
    let h = '';
    if (d.locks && d.locks.submitPlan && !d.canDecide) h += `<div class="small muted mb">🔒 ${esc(d.locks.submitPlan)}</div>`;
    h += UI.kpis([
      UI.kpi('Suất cả tuần', U.num(it.portions || 0), `${it.confirmedPoints}/${it.points} điểm đã chốt`, 'users', 'green'),
      can && pub ? UI.kpi('Doanh thu', kmoney(it.revenue), null, 'chart', 'blue') : null,
      can && pub ? UI.kpi('Tiền nguyên liệu' + (it.fcPct != null ? ' · FC ' + pct(it.fcPct) : ''), kmoney(it.cost), '', 'package', 'orange') : null,
      can && pub ? UI.kpi('Lãi sau nguyên liệu', kmoney(it.profit), null, 'chart', 'green') : null,
    ], 'compact');
    if (!pub) h += `<div class="notice warn mt">${I('alert')}<div>Thực đơn tuần chưa được Tổng giám đốc duyệt công bố – bước này chỉ hiện số suất, chưa tính tiền.</div></div>`;
    if (can && pub) h += `<div class="wp-whatif mt small"><label>Chi phí khác mỗi suất (thử tính, không lưu) <input class="input sm" type="number" min="0" step="500" id="wpOther" value="${st.other || ''}" style="width:120px"></label> → lãi còn lại <b id="wpAfter">${money((it.profit || 0) - (st.other || 0) * (it.portions || 0))}</b></div>`;
    if ((d.listWarn || []).length) h += `<h4 class="mt">Cần chú ý</h4><ul class="wp-warn">${d.listWarn.map(w => `<li>${esc(w)}</li>`).join('')}</ul>`;
    if (d.diffBase) {
      const title = d.diffBase === 'SUBMITTED' ? 'Thay đổi từ lúc trình duyệt' : 'Thay đổi so với bản đã duyệt';
      h += `<h4 class="mt">${title} (${(d.listDiff || []).length})</h4>` + diffTable(d.listDiff || []);
    }
    return h;
  }

  function diffTable(list) {
    return list.length ? `<div class="table-wrap"><table class="table"><thead><tr><th>Loại</th><th>Ở đâu</th><th>Trước</th><th>Sau</th></tr></thead><tbody>${list.map(x => `<tr><td>${esc(x.kind)}</td><td>${esc(x.where || '')}</td><td class="muted">${esc(x.before || '')}</td><td><b>${esc(x.after || '')}</b></td></tr>`).join('')}</tbody></table></div>`
      : '<div class="small muted">Không có thay đổi.</div>';
  }

  function histTable(d) {
    const list = d.listHistory || [];
    return list.length ? `<div class="table-wrap"><table class="table"><thead><tr><th>Thời điểm</th><th>Loại</th><th>Việc</th><th>Người</th><th>Ghi chú</th></tr></thead><tbody>${list.map(x => `<tr><td>${esc(dt(x.at))}</td><td>${esc(x.type || '')}</td><td>${esc(x.what || '')}</td><td>${esc(x.who || '')}</td><td class="small">${esc(x.note || '')}</td></tr>`).join('')}</tbody></table></div>`
      : '<div class="empty">Chưa có lần trình / duyệt nào.</div>';
  }

  function act4(el, f, a) {
    const d = st.d, done = msg => { UI.toast(esc(msg), 'ok'); st.d = null; st.list = null; loadDetail(true).then(() => APP.refresh()); };
    const warn = (d.listWarn || []).length;
    if (a === 'submit') {
      return UI.modal({ title: 'Trình duyệt kế hoạch tuần ' + range(st.week), size: 'md',
        body: `${warn ? `<ul class="wp-warn">${d.listWarn.map(w => `<li>${esc(w)}</li>`).join('')}</ul><label class="check"><input type="checkbox" id="wpSeen"> Tôi đã xem các cảnh báo</label>` : '<p class="small">Không có cảnh báo.</p>'}
          <div class="field mt"><label>Ghi chú cho COO (không bắt buộc)</label><input class="input" id="wpNote" maxlength="300"></div><p class="small muted">Duyệt hai cấp: COO → Tổng giám đốc. Trong lúc chờ duyệt, Kinh doanh không sửa kế hoạch; khách vẫn trả lời số bình thường.</p>`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="wpOk" ${warn ? 'disabled' : ''}>Trình duyệt</button>`,
        onMount: (m, close) => {
          const ok = m.querySelector('#wpOk'), ck = m.querySelector('#wpSeen'); if (ck) ck.onchange = () => { ok.disabled = !ck.checked; };
          ok.onclick = () => { ok.disabled = true; Store.act('WeekPlan/Submit', { form: { WeekStart: st.week, Note: m.querySelector('#wpNote').value || '', WarningsSeen: true } }).then(x => { ok.disabled = false; if (x.ok) { close(); done((x.res && x.res.responseMessage) || 'Đã trình duyệt'); } }); };
        } });
    }
    if (a === 'recall') return UI.confirm('Rút lại kế hoạch tuần ' + range(st.week) + ' để sửa? Yêu cầu duyệt đang chờ sẽ hủy.', () => Store.act('WeekPlan/Recall', { form: { WeekStart: st.week, Reason: 'Rút lại để sửa' } }).then(x => x.ok && done('Đã rút lại – sửa xong trình duyệt lại')));
    if (a === 'approve' || a === 'reject') {
      const appr = a === 'approve', changed = d.diffBase === 'SUBMITTED' && (d.listDiff || []).length;
      return UI.modal({ title: (appr ? 'Duyệt' : 'Trả lại') + ' kế hoạch tuần ' + range(st.week), size: appr && changed ? 'lg' : 'md',
        body: `${appr && changed ? `<div class="notice warn">${I('alert')}<div>Số liệu đã đổi ${changed} chỗ từ lúc trình – xem trước khi duyệt.</div></div>${diffTable(d.listDiff)}<label class="check mt"><input type="checkbox" id="wpChg"> Tôi đã xem các thay đổi</label>` : ''}
          ${appr && warn ? `<ul class="wp-warn mt">${d.listWarn.map(w => `<li>${esc(w)}</li>`).join('')}</ul><label class="check"><input type="checkbox" id="wpSeen"> Tôi đã xem các cảnh báo</label>` : ''}
          <div class="field mt"><label>${appr ? 'Ghi chú (không bắt buộc)' : 'Lý do trả lại (bắt buộc)'}</label><input class="input" id="wpNote" maxlength="300"></div>`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn ${appr ? 'orange' : 'red'}" id="wpOk">${appr ? 'Duyệt' : 'Trả lại'}</button>`,
        onMount: (m, close) => {
          const ok = m.querySelector('#wpOk'), c1 = m.querySelector('#wpChg'), c2 = m.querySelector('#wpSeen');
          const upd = () => { ok.disabled = !!((c1 && !c1.checked) || (c2 && !c2.checked)); }; [c1, c2].forEach(c => c && (c.onchange = upd)); upd();
          ok.onclick = () => {
            const note = (m.querySelector('#wpNote').value || '').trim();
            if (!appr && note.length < 3) return UI.toast('Nhập lý do trả lại', 'err');
            ok.disabled = true;
            Store.act('WeekPlan/Decide', { form: { WeekStart: st.week, Approve: appr, Note: note, ChangesSeen: !!(c1 && c1.checked), WarningsSeen: !!(c2 ? c2.checked : true) } })
              .then(x => { ok.disabled = false; if (x.ok) { close(); done(appr ? 'Đã duyệt kế hoạch tuần' : 'Đã trả lại kế hoạch'); } });
          };
        } });
    }
  }

  // ------------------------------------------------------------ nhúng màn cũ
  function embed(el, f, code, params) {
    const fn = APP.SCREENS[code], meta = APP.FN[code];
    if (!fn || !meta || Store.perm(code).access === false) {
      el.innerHTML = APP.header(f, '', { noNote: true, noSub: true });
      mount(el, f);
      el.insertAdjacentHTML('beforeend', `<div class="notice">${I('shield')}<div>Bạn chỉ xem được tình trạng bước này (chưa có quyền màn ${esc(meta ? meta.name : code)}).</div></div>`);
      return;
    }
    fn(el, Object.assign({}, meta, { name: f.name, grp: f.grp }), params);
    mount(el, f);
  }

  // Bước 1, 3, Theo khách / Theo menu của bước 4 dùng tab của Thực đơn tuần (đọc ?tab= trong đường dẫn) → đặt đúng tab trước khi vẽ.
  function ensureTab(tab) {
    const qs = new URLSearchParams((location.hash.split('?')[1]) || '');
    if (qs.get('tab') === tab) return;
    qs.set('tab', tab);
    try { history.replaceState(history.state, '', baseHref(SID + '?' + qs.toString())); } catch (_) { }
  }

  APP.register(SID, (el, f, params) => {
    params = params || {};
    if (!Store.isLive) { el.innerHTML = APP.header(f, '', { noNote: true }) + `<div class="notice gap">${I('alert')}<div>Kế hoạch tuần dùng dữ liệu API.</div></div>`; return; }
    if (!/^\d{4}-\d{2}-\d{2}$/.test(params.week || '')) {
      st.week = null; st.step = null;
      if (LTABS.some(t => t[0] === params.tab)) st.tab = params.tab;
      return listView(el, f);
    }
    const w = U.addDays(params.week, -((new Date(params.week + 'T00:00:00').getDay() + 6) % 7));
    if (w !== st.week) { st.week = w; st.d = null; st.other = 0; }
    if (!st.d) {
      el.innerHTML = APP.header(f, '', { noNote: true, noSub: true }) + '<div class="card panel muted small">Đang tải…</div>';
      return loadDetail().then(() => { if (APP.current === SID && st.week === w && el.isConnected) APP.SCREENS[SID](el, f, params); });
    }
    // Mỗi vai trò mở thẳng bước của mình (D-228 – Việc của tôi, Phê duyệt, thông báo cũng truyền ?step=).
    st.step = Number(params.step) || st.d.item.actionStep || st.d.item.step || 1;
    if (st.step === 4) st.t = T4.some(t => t[0] === params.t) ? params.t : 'tong';
    if (st.step === 1) { if (!params.tab || !['grid', 'chg', 'hist'].includes(params.tab)) ensureTab('grid'); return embed(el, f, 'menu-menu', {}); }
    if (st.step === 2) return embed(el, f, 'crm-order-week', { week: st.week, loc: params.loc, tab: params.tab || 'ALL' });
    if (st.step === 3) { ensureTab('extra'); return embed(el, f, 'menu-menu', {}); }
    if (st.t === 'kh' || st.t === 'menu') { ensureTab('margin'); return embed(el, f, 'menu-menu', {}); }
    if (st.t === 'nl') return embed(el, f, 'crm-order-week', { week: st.week, tab: 'NL' });
    step4(el, f);
    mount(el, f);
  });
})();

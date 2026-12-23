/* HOME-1.4 (D-200 – mockup docs/frontend-handoff/assets/trang-chu bản 4): Trang chủ (#/home) – trang đầu sau đăng nhập của MỌI tài khoản.
 * 4 khối tải riêng (lỗi một khối không làm hỏng trang – D-200 j):
 *  ① Cần xử lý hôm nay (HOME-2, D-210 d – thay Tổng quan hoạt động) – Agent/GetHomeFlow: khâu vàng / đỏ, số to + đơn vị; hộp Cả chuỗi 12 khâu
 *  ② Việc tôi cần làm – APP.myTasks(compact) (MyTask/GetMine – làm tại chỗ; Xem tất cả → #/home?tab=todo = danh sách đủ của màn hr-my cũ)
 *  ③ Công của tôi – AttendanceEvent/GetMyMonth + Vào ca / Ra ca (APP.selfCheck – hr.js); tài khoản không có hồ sơ nhân viên → ẩn khối
 *  ④ Việc được giao – WorkTask/GetBoard · Create · Accept · Done · Nudge (một bảng việc chung: việc Agent + việc lãnh đạo giao)
 * Màn "Giao việc" (#/wf-task): danh sách đủ WorkTask/GetList – tab Giao cho tôi · Tôi đã giao · Toàn công ty / Đơn vị · Đã xong; chi tiết ‹ n / N ›
 * (diễn biến + tệp đính kèm DocumentFile Resource = WorkTask). */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc;
  const FNX = (id, fn) => ({ extra: true, ph: 'P8', grp: 'Trang chủ', fn, id, name: fn, types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' });
  APP.FN.home = FNX('home', 'Trang chủ');
  APP.FN['wf-task'] = FNX('wf-task', 'Giao việc');
  const LOADING = '<div class="muted small">Đang tải…</div>';
  const fail = x => esc((x && x.message) || 'Không tải được dữ liệu');
  const pad = n => String(n).padStart(2, '0');
  const ymd = d => d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate());
  const DOW = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];
  const todayText = () => { const d = new Date(); return DOW[d.getDay()] + ' ' + pad(d.getDate()) + '/' + pad(d.getMonth() + 1) + '/' + d.getFullYear() + ' · ' + pad(d.getHours()) + ':' + pad(d.getMinutes()); };
  const userName = () => { const u = (window.DC_HOST && DC_HOST.user) || {}; return u.fullName || u.name || u.userName || ''; };
  /** Hạn: hôm nay → "HH:mm hôm nay"; cuối ngày (23:59 / 00:00) → chỉ ngày. */
  const dueTxt = v => {
    if (!v) return '–';
    const day = U.day(v), t = U.time(v), dayOnly = t === '23:59' || t === '00:00';
    if (day === ymd(new Date())) return dayOnly ? 'Hôm nay' : t + ' hôm nay';
    return U.date(day).slice(0, 5) + (dayOnly ? '' : ' ' + t);
  };
  const ST = { NEW: ['Mới', 'blue'], DOING: ['Đang làm', 'orange'], DONE: ['Xong', 'green'], AUTO_CLOSED: ['Tự đóng', 'gray'], CANCELLED: ['Đã hủy', 'gray'] };
  const SEV = { HOT: ['Gấp', 'red'], WARN: ['Cần chú ý', 'orange'], NORMAL: ['Bình thường', 'gray'] };
  const stTag = s => UI.tag((ST[s] || [s])[0], (ST[s] || [])[1]);
  const srcTag = t => (t.sourceType === 'MANUAL' ? UI.tag('Giao bởi ' + (t.assignedByName || ''), 'blue') : t.sourceType === 'QA_ASK' ? UI.tag('Câu hỏi Trợ lý', 'purple') : UI.tag('Agent', 'green'));
  const whoTxt = t => (t.assigneeUserName ? esc(t.assigneeUserName) : t.assigneeGroupName ? 'Vai: ' + esc(t.assigneeGroupName) : '–');
  const TABLES = ['WorkTask', 'DocumentFile'];

  // ------------------------------------------------------------------ Thao tác việc được giao (dùng chung Trang chủ + Giao việc)
  const act = (path, form, okText, after) => Store.act(path, { form, tables: TABLES }).then(r => { if (!r.ok) return; UI.toast(esc((r.res && r.res.responseMessage) || okText), 'ok'); after && after(); });
  function doneDialog(t, after) {
    const agent = t.sourceType === 'AGENT';
    UI.modal({ title: 'Báo xong việc', sub: esc((t.taskNo || '') + ' · ' + t.title), size: 'md',
      body: `<div class="field"><label>Kết quả / đã làm gì ${agent ? '' : '<span class="req">*</span>'}</label><textarea class="input" id="wtR" rows="3" maxlength="2000"></textarea></div>
        <div class="field"><label>Đính kèm (ảnh, tệp – không bắt buộc)</label><input type="file" class="input" id="wtF" accept=".pdf,.png,.jpg,.jpeg,.xlsx,.docx"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="wtOk">Báo xong</button>',
      onMount: (m, close) => { m.querySelector('#wtOk').onclick = () => {
        const note = m.querySelector('#wtR').value.trim(), file = m.querySelector('#wtF').files[0];
        if (!agent && !note) return UI.toast('Ghi kết quả / đã làm gì trước khi báo xong', 'err');
        const up = file ? upload(t.id, file) : Promise.resolve(true);
        up.then(ok => { if (ok === false) return; act('WorkTask/Done', { Id: t.id, Note: note }, 'Đã báo xong – người giao nhận tin báo', () => { close(); after && after(); }); });
      }; } });
  }
  const upload = (id, file) => { const fd = new FormData(); fd.append('File', file); fd.append('Category', 'other'); fd.append('Resource', 'WorkTask'); fd.append('RecordId', id); return Store.act('DocumentFile/Upload', { json: fd, tables: ['DocumentFile'] }).then(r => r.ok); };
  function cancelDialog(t, after) {
    UI.confirm(`Hủy việc <b>${esc(t.title)}</b>?<div class="small muted mt">Người nhận được báo việc đã hủy.</div>`, note => act('WorkTask/Cancel', { Id: t.id, Note: note }, 'Đã hủy việc', after), { input: 'Lý do hủy', required: true, danger: true, ok: 'Hủy việc' });
  }
  /** Nút của 1 việc theo quyền máy chủ tính (CanAccept / CanDone / CanNudge / CanCancel). */
  const actsHtml = (t, full) => [
    t.sourceRoute ? `<a class="btn xs" href="${esc(APP.base() + String(t.sourceRoute).replace(/^#\/?/, ''))}">Mở chứng từ ›</a>` : '',
    full && t.canCancel ? `<button class="btn xs" data-wt="cancel:${t.id}">Hủy việc</button>` : '',
    t.canNudge ? `<button class="btn xs" data-wt="nudge:${t.id}">Nhắc</button>` : '',
    t.canAccept ? `<button class="btn xs primary" data-wt="accept:${t.id}">Nhận làm</button>` : '',
    t.canDone ? `<button class="btn xs primary" data-wt="done:${t.id}">Báo xong</button>` : '',
    !t.canDone && !t.canAccept && t.isSent && t.status === 'DONE' ? UI.tag('Đã báo xong', 'green') : '',
  ].filter(Boolean).join('');
  function bindActs(root, find, after) {
    root.querySelectorAll('[data-wt]').forEach(b => b.onclick = e => {
      e.stopPropagation();
      const [a, id] = b.dataset.wt.split(':'), t = find(id); if (!t) return;
      if (a === 'accept') return act('WorkTask/Accept', { Id: id }, 'Đã nhận làm – người giao thấy "Đang làm"', after);
      if (a === 'done') return doneDialog(t, after);
      if (a === 'nudge') return act('WorkTask/Nudge', { Id: id }, 'Đã nhắc người nhận', after);
      if (a === 'cancel') return cancelDialog(t, after);
    });
  }
  /** "+ Giao việc": người (đích danh) hoặc vai (nhóm) trong phạm vi – WorkTask/GetAssignOptions.
   *  HHN-1 (D-203 i): pre = { title, description, severity, sourceKey, sourceRoute } – điền sẵn khi "Giao xử lý" một bất thường (máy chủ chống giao trùng theo sourceKey). */
  function assignDialog(after, pre) {
    pre = pre || {};
    Store.query('WorkTask/GetAssignOptions').then(x => {
      if (!x.ok || !x.data) return UI.toast(fail(x), 'err');
      const o = x.data;
      if (!o.canAssign) return UI.toast('Tài khoản chưa được giao việc (cần quyền Thêm ở Giao việc và là trưởng đơn vị)', 'warn');
      const now = new Date(); now.setHours(now.getHours() + 4, 0, 0, 0);
      const opts = `<option value="">— Chọn người hoặc vai —</option><optgroup label="Người">${(o.listUser || []).map(u => `<option value="u:${esc(u.id)}">${esc(u.name)}${u.sub ? ' · ' + esc(u.sub) : ''}</option>`).join('')}</optgroup><optgroup label="Vai (cả nhóm)">${(o.listGroup || []).map(g => `<option value="g:${esc(g.id)}">Vai: ${esc(g.name)}${g.sub ? ' · ' + esc(g.sub) : ''}</option>`).join('')}</optgroup>`;
      UI.modal({ title: 'Giao việc', sub: esc(o.company ? 'Giao trong toàn công ty' : 'Trong phạm vi ' + (o.scopeName || 'đơn vị của bạn')), size: 'md',
        body: `<div class="field"><label>Việc cần làm <span class="req">*</span></label><input class="input" id="gvT" maxlength="500" value="${esc(pre.title || '')}"></div>
          <div class="field"><label>Mô tả / yêu cầu kết quả</label><textarea class="input" id="gvD" rows="2" maxlength="2000">${esc(pre.description || '')}</textarea></div>
          <div class="field"><label>Người nhận <span class="req">*</span></label><select class="select" id="gvU">${opts}</select></div>
          <div class="grid g2"><div class="field"><label>Hạn <span class="req">*</span></label><input class="input" type="datetime-local" id="gvH" value="${U.iso(now)}"></div>
          <div class="field"><label>Mức</label><select class="select" id="gvS">${[['NORMAL', 'Bình thường'], ['WARN', 'Cần chú ý'], ['HOT', 'Gấp']].map(s => `<option value="${s[0]}" ${pre.severity === s[0] ? 'selected' : ''}>${s[1]}</option>`).join('')}</select></div></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="gvOk">Giao việc</button>',
        onMount: (m, close) => { m.querySelector('#gvOk').onclick = () => {
          const v = id => m.querySelector('#' + id).value, to = v('gvU'), title = v('gvT').trim();
          if (!title || !to) return UI.toast('Nhập việc cần làm và chọn người nhận', 'err');
          if (!v('gvH')) return UI.toast('Chọn hạn', 'err');
          const form = { Title: title, Description: v('gvD').trim(), DueAt: v('gvH'), Severity: v('gvS') };
          if (pre.sourceKey) { form.SourceKey = pre.sourceKey; form.SourceRoute = pre.sourceRoute || ''; }
          form[to.startsWith('u:') ? 'AssigneeUserId' : 'AssigneeGroupId'] = to.slice(2);
          act('WorkTask/Create', form, 'Đã giao – người nhận thấy ở Trang chủ + chuông + bot', () => { close(); after && after(); });
        }; } });
    });
  }
  APP.workTaskAssign = assignDialog;

  // ================================================================== HOME-2 (D-210 – mockup trang-chu-v9): giao diện theo khung + màu ứng dụng
  // Chỉ giao diện: 4 nguồn API như HOME-1 (GetHomeFlow · MyTask/GetMine · GetMyMonth · WorkTask/GetBoard), tải riêng – lỗi một nguồn chỉ hỏng khối đó.
  // Màu: lớp .kpi-icon.green/blue/purple/orange/red + biến --*-soft có sẵn; CSS riêng tiền tố hm- (D-189).
  const FL = { OK: ['Đạt', 'green'], RUN: ['Đang chạy', 'blue'], WARN: ['Cần chú ý', 'orange'], BAD: ['Có vấn đề', 'red'], WAIT: ['Chờ dữ liệu', 'gray'] };
  const hhmm = () => { const d = new Date(); return pad(d.getHours()) + ':' + pad(d.getMinutes()); };
  /** Khối Trang chủ: ô biểu tượng cùng màu với thẻ chỉ số của nó (D-210 i). */
  const blk = (color, icon, title, desc, acts, body) => `<section class="card hm-blk"><div class="hm-ph"><span class="kpi-icon ${color} hm-pic">${I(icon)}</span><div class="hm-pt"><h2>${title}</h2>${desc ? `<div class="hm-desc">${desc}</div>` : ''}</div>${acts ? `<div class="hm-pa">${acts}</div>` : ''}</div><div class="hm-pb">${body}</div></section>`;
  const empty = (title, sub) => `<div class="hm-empty"><span class="kpi-icon green">${I('ok')}</span><div><b>${title}</b>${sub ? `<div class="small muted">${sub}</div>` : ''}</div></div>`;
  const dot = (c, t) => `<span class="hm-dot ${c}"><i></i>${t}</span>`;

  // ------------------------------------------------------------------ 4 thẻ chỉ số (UI.kpi gọn + dòng phụ chấm màu)
  function flowInfo(st) {
    const d = st.flow; if (!d) return null;
    const scoped = !d.all && !st.all, steps = scoped ? (d.listStep || []).filter(s => (d.listScope || []).includes(s.no)) : (d.listStep || []);
    const probs = steps.filter(s => s.status === 'BAD' || s.status === 'WARN').sort((a, b) => (a.status === 'BAD' ? 0 : 1) - (b.status === 'BAD' ? 0 : 1) || a.no - b.no);
    const nb = probs.filter(s => s.status === 'BAD').length;
    return { scoped, steps, probs, nb, nw: probs.length - nb, den: steps.length };
  }
  const withFoot = (html, foot) => html.replace(/<\/div><\/article>$/, `<div class="hm-kf">${foot}</div></div></article>`);
  // Bấm thẻ → cuộn tới khối (data-hmgo riêng: data-go chung của app.js finish() sẽ chuyển màn).
  const KPI = (go, ...a) => UI.kpi(...a).replace('<article class="card kpi ', `<article data-hmgo="${go}" role="link" tabindex="0" class="card kpi link `);
  function drawKpis(el, st) {
    const box = el.querySelector('[data-hm-kpi]'); if (!box) return;
    const f = flowInfo(st), t = st.tc, b = st.board, m = st.month;
    const cards = [];
    cards.push(f ? withFoot(KPI('flow', 'Hoạt động hôm nay', U.num(f.nb + f.nw), `/ ${f.den} khâu`, f.nb || f.nw ? 'alert' : 'flow', f.nb ? 'red' : f.nw ? 'orange' : 'green', null),
      f.nb || f.nw ? (f.nb ? dot('red', f.nb + ' có vấn đề') : '') + (f.nw ? dot('orange', f.nw + ' cần chú ý') : '') : dot('green', 'Mọi khâu ổn'))
      : KPI('flow', 'Hoạt động hôm nay', st.flowErr ? '–' : '', '', 'flow', 'green', null));
    cards.push(t ? withFoot(KPI('todo', 'Việc tôi cần làm', U.num(t.total), 'việc', 'clipboard', 'blue', null),
      t.late || t.soon ? (t.late ? dot('red', t.late + ' quá hạn') : '') + (t.soon ? dot('orange', t.soon + ' trong 2 giờ') : '') : dot('green', 'Không có việc gấp'))
      : KPI('todo', 'Việc tôi cần làm', '', '', 'clipboard', 'blue', null));
    if (b) {
      const open = [...(b.listMine || []), ...(b.listSent || [])].filter(x => x.status === 'NEW' || x.status === 'DOING');
      const od = open.filter(x => x.isOverdue).length;
      cards.push(withFoot(KPI('asg', 'Việc được giao', U.num(open.length), 'đang mở', 'users', 'purple', null), od ? dot('red', od + ' quá hạn') : dot('green', 'Đúng hạn')));
    } else cards.push(KPI('asg', 'Việc được giao', '', '', 'users', 'purple', null));
    if (m && m.hasEmployee) {
      const mo = m.month ? new Date(String(m.month).slice(0, 10) + 'T00:00') : new Date();
      cards.push(withFoot(KPI('att', 'Công tháng ' + (mo.getMonth() + 1), `${U.num(m.workedDays)}`, `/ ${U.num(m.scheduledDays)} ngày`, 'calendar', 'green', null),
        (m.lateCount ? dot('orange', m.lateCount + ' lần muộn') : dot('green', 'Đủ công')) + dot('muted', U.num(m.workedHours, 1) + ' giờ')));
    } else if (!m) cards.push(KPI('att', 'Công tháng', '', '', 'calendar', 'green', null));
    box.innerHTML = UI.kpis(cards, 'compact hm-kpis');
    box.querySelectorAll('.kpi[data-hmgo]').forEach(k => k.onclick = k.onkeydown = e => {
      if (e.type === 'keydown' && e.key !== 'Enter' && e.key !== ' ') return;
      e.preventDefault();
      const to = el.querySelector('[data-hm-' + k.dataset.hmgo + ']'); if (to && !to.hidden && to.scrollIntoView) to.scrollIntoView({ behavior: 'smooth', block: 'start' });
    });
  }

  // ------------------------------------------------------------------ Cần xử lý hôm nay (thay Tổng quan hoạt động – sửa D-200 b)
  function drawFlow(el, st) {
    const box = el.querySelector('[data-hm-flow]'), d = st.flow, f = flowInfo(st);
    const color = f.nb ? 'red' : f.nw ? 'orange' : 'green';
    const tabs = d.all ? '' : `<div class="tabs hm-tabs" role="tablist">${[[false, 'Bộ phận tôi'], [true, 'Toàn chuỗi']].map(([v, l]) => `<button type="button" class="tab ${!!st.all === v ? 'active' : ''}" data-hsa="${v}">${l}</button>`).join('')}</div>`;
    const row = s => {
      const bad = s.status === 'BAD', tag = s.canOpen ? 'a' : 'div';
      return `<${tag} class="hm-ar ${bad ? 'bad' : 'warn'}"${s.canOpen ? ` href="${APP.href(s.screen)}"` : ''}><span class="hm-sv">${bad ? '✕' : '!'}</span>`
        + `<span class="hm-at"><b>${esc(s.note || FL[s.status][0])}</b><span>${esc(s.name)}${s.dept ? ' · ' + esc(s.dept) : ''}</span></span>`
        + `<span class="hm-an">${s.keyNumber != null ? `<b>${U.num(s.keyNumber)}</b><span>${esc(s.keyUnit || '')}</span>` : `<span>${esc(FL[s.status][0].toLowerCase())}</span>`}</span>`
        + `<span class="hm-chev">${s.canOpen ? '›' : ''}</span></${tag}>`;
    };
    box.innerHTML = blk(color, f.nb || f.nw ? 'alert' : 'flow', 'Cần xử lý hôm nay', (f.scoped ? 'Khâu của bộ phận bạn và khâu liền kề' : 'Cả chuỗi 12 khâu') + ' · cập nhật ' + hhmm(),
      '<button type="button" class="btn sm" data-hchain>Cả chuỗi 12 khâu ›</button>',
      tabs + (f.probs.length ? `<div class="hm-ars">${f.probs.map(row).join('')}</div>` : empty('Không có khâu cần xử lý', 'Các khâu đang chạy đúng kế hoạch.')));
    box.querySelectorAll('[data-hsa]').forEach(b => b.onclick = () => { st.all = b.dataset.hsa === 'true'; drawFlow(el, st); drawKpis(el, st); });
    box.querySelector('[data-hchain]').onclick = () => chainDialog(d);
  }
  function chainDialog(d) {
    const mine = new Set(d.listMine || []), flowOk = Store.perm('ai-flow').access !== false;
    UI.modal({ title: 'Chuỗi 12 khâu hôm nay', sub: 'Đơn hàng → báo cáo cuối ngày · cập nhật ' + hhmm(), size: 'md',
      body: `<div class="hm-chain">${(d.listStep || []).map(s => `<div class="hm-cr"><span class="muted small">${s.no}</span><span>${esc(s.name)}${mine.has(s.no) ? ' <span class="small muted">· khâu của tôi</span>' : ''}</span>${UI.tag((FL[s.status] || [s.status])[0], (FL[s.status] || [, 'gray'])[1])}</div>`).join('')}</div>`,
      foot: `<button class="btn" data-close>Đóng</button>${flowOk ? `<a class="btn primary" href="${APP.href('ai-flow')}" data-hflow>Mở Luồng liên phòng</a>` : ''}`,
      onMount: (m, close) => { const a = m.querySelector('[data-hflow]'); if (a) a.addEventListener('click', () => close()); } });
  }

  // ------------------------------------------------------------------ Công của tôi
  const CAL = d => (d.isFuture ? 'f' : d.onLeave ? 'p' : d.absent ? 'v' : d.late ? 'm' : d.present ? 'ok' : d.hasShift ? 'w' : 'n');
  function drawCong(el, st) {
    const box = el.querySelector('[data-hm-att]'), d = st.month;
    if (!d.hasEmployee) { box.hidden = true; return; } // D-200 d: không có hồ sơ nhân viên → ẩn khối
    const t = (d.listToday || [])[0];
    const today = `<div class="hm-today"><div class="hm-tdt"><div class="hm-tlb">Hôm nay${t ? ' · ' + esc(t.shiftName || t.shiftCode || '') + ' ' + esc(U.time(t.plannedStart)) + ' – ' + esc(U.time(t.plannedEnd)) : ''}</div>`
      + (!t ? '<b>Không có ca</b>' : t.checkInAt ? `<b>Vào ${esc(U.time(t.checkInAt))}</b> <span class="small">· ${t.checkOutAt ? 'ra ' + esc(U.time(t.checkOutAt)) : 'chưa ra ca'}</span>${t.lateMinutes ? ' ' + UI.tag('muộn ' + t.lateMinutes + ' phút', 'orange') : ''}` : '<b>Chưa vào ca</b>')
      + `</div>${!t ? '' : !t.checkInAt ? '<button class="btn primary sm" data-ck="in">Vào ca</button>' : !t.checkOutAt ? '<button class="btn primary sm" data-ck="out">Ra ca</button>' : UI.tag('Đủ ca', 'green')}</div>`;
    const m = d.month ? new Date(String(d.month).slice(0, 10) + 'T00:00') : new Date();
    const lead = (m.getDay() + 6) % 7;
    const ms = (c, v, l) => `<div class="hm-ms ${c}"><b>${v}</b><span>${l}</span></div>`;
    box.innerHTML = blk('green', 'calendar', 'Công của tôi', 'Tháng ' + pad(m.getMonth() + 1) + '/' + m.getFullYear(), '<button type="button" class="btn sm" data-ts>Bảng công ›</button>',
      today + `<div class="hm-mstats">${ms('g', `${U.num(d.workedDays)}/${U.num(d.scheduledDays)}`, 'ngày công')}${ms('b', U.num(d.workedHours, 1), 'giờ công')}${ms('o', U.num(d.lateCount), 'lần muộn')}${ms('p', U.num(d.leaveDaysUsedYear), 'ngày phép (năm)')}</div>`
      + `<div class="hm-cal">${['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'].map(x => `<span class="hd">${x}</span>`).join('')}${'<span class="x"></span>'.repeat(lead)}${(d.listDay || []).map(x => `<span class="${CAL(x)} ${U.day(x.date) === U.day(d.today) ? 'td' : ''}" title="${esc(U.date(x.date))}${x.shiftCodes ? ' · ca ' + esc(x.shiftCodes) : ''}">${+String(U.day(x.date)).slice(8, 10)}</span>`).join('')}</div>`
      + (APP.hrRequestDlg ? '<div class="hm-lv"><button type="button" class="btn sm" data-lv>Xin nghỉ / đổi ca</button></div>' : '') // MENU-7 (D-212 f): nộp đơn nghỉ / đổi ca của chính mình – để trong thân khối (đầu khối hẹp, 2 nút làm bóp tiêu đề)
      + '<div class="hm-leg"><span><i class="ok"></i>Đủ</span><span><i class="m"></i>Muộn</span><span><i class="v"></i>Vắng</span><span><i class="p"></i>Phép</span><span><i class="td"></i>Hôm nay</span></div>');
    box.querySelectorAll('[data-ck]').forEach(b => b.onclick = () => (APP.selfCheck ? APP.selfCheck(b.dataset.ck === 'in', b) : APP.go('home?tab=todo')));
    // MENU-7 (D-212 f): form Tạo đơn của Nghỉ & đổi ca (Xin nghỉ · Đổi ca · Nhường ca) – chỉ cho chính mình (API tự phục vụ; máy chủ chặn làm cho người khác).
    const lv = box.querySelector('[data-lv]'); if (lv) lv.onclick = () => APP.hrRequestDlg(() => UI.toast('Đơn đã gửi – xem trạng thái ở Việc tôi cần làm', 'ok'), { self: true });
    box.querySelector('[data-ts]').onclick = () => UI.modal({ title: 'Bảng công của tôi – tháng ' + pad(m.getMonth() + 1) + '/' + m.getFullYear(), size: 'md',
      body: `<div class="table-wrap" style="max-height:460px"><table class="table dc-table dt"><thead><tr><th>Ngày</th><th>Ca</th><th>Công</th><th class="num">Giờ công</th></tr></thead><tbody>${(d.listDay || []).filter(x => x.hasShift || x.onLeave).map(x => `<tr><td>${esc(U.date(x.date))}</td><td>${esc(x.shiftCodes || '')}</td><td>${x.isFuture ? '<span class="muted">chưa tới</span>' : x.onLeave ? UI.tag('Phép', 'blue') : x.absent ? UI.tag('Vắng', 'red') : x.late ? UI.tag('Muộn', 'orange') : x.present ? UI.tag(x.missingCheckOut ? 'Thiếu ra ca' : 'Đủ', x.missingCheckOut ? 'orange' : 'green') : '<span class="muted">chưa chấm</span>'}</td><td class="num">${x.workedMinutes ? U.num(x.workedMinutes / 60, 1) : ''}</td></tr>`).join('') || '<tr><td colspan="4" class="muted">Tháng này chưa có ca</td></tr>'}</tbody></table></div>` });
  }
  /** Nút đầu trang (D-210 b): Giao việc (người có quyền giao) + Vào ca / Ra ca (nút thường; đã ra ca → "Đã ra ca HH:mm"). */
  function drawHeadActs(el, st) {
    const h = el.querySelector('.page-heading .heading-actions'); if (!h) return;
    const t = st.month && st.month.hasEmployee ? (st.month.listToday || [])[0] : null;
    const ck = !t ? '' : !t.checkInAt ? `<button class="btn" data-hck="in">${I('clock')} Vào ca</button>` : !t.checkOutAt ? `<button class="btn" data-hck="out">${I('clock')} Ra ca</button>` : `<button class="btn" disabled>${I('clock')} Đã ra ca ${esc(U.time(t.checkOutAt))}</button>`;
    h.innerHTML = (st.board && st.board.canAssign ? `<button class="btn primary" data-hnew>${I('plus')} Giao việc</button>` : '') + ck;
    const nb = h.querySelector('[data-hnew]'); if (nb) nb.onclick = () => assignDialog(() => { st.wtab = 'sent'; assigned(el, st); });
    h.querySelectorAll('[data-hck]').forEach(b => b.onclick = () => (APP.selfCheck ? APP.selfCheck(b.dataset.hck === 'in', b) : null));
  }

  // ------------------------------------------------------------------ Việc được giao
  function assigned(el, st) {
    Store.query('WorkTask/GetBoard').then(x => {
      const box = el.querySelector('[data-hm-asg]'); if (!box || !box.isConnected) return;
      if (!x.ok || !x.data) { st.boardErr = true; box.innerHTML = blk('purple', 'users', 'Việc được giao', '', '', `<div class="muted small">${fail(x)}</div>`); drawKpis(el, st); return; }
      st.board = x.data; drawAssigned(el, st); drawKpis(el, st); drawHeadActs(el, st);
    });
  }
  const AVC = ['green', 'blue', 'purple', 'orange'];
  const initials = n => { const w = String(n || '').replace(/^\[[^\]]*\]\s*/, '').replace(/^Vai:\s*/, '').trim().split(/\s+/).filter(Boolean); return w.length ? (w.length > 1 ? w[w.length - 1][0] + w[0][0] : w[0].slice(0, 2)).toUpperCase() : '?'; };
  function drawAssigned(el, st) {
    const box = el.querySelector('[data-hm-asg]'), b = st.board, open = r => r.filter(t => t.status === 'NEW' || t.status === 'DOING');
    const tabs = [['mine', 'Cho tôi', b.listMine || []]];
    if (b.canAssign || (b.listSent || []).length) tabs.push(['sent', 'Tôi giao', b.listSent || []]);
    if (b.company || b.hasUnit) tabs.push(['all', b.company ? 'Công ty' : 'Đơn vị', b.listAll || []]);
    const first = tabs.find(t => open(t[2]).length) || tabs[0];
    const tab = tabs.some(t => t[0] === st.wtab) ? st.wtab : first[0];
    const rows = open((tabs.find(t => t[0] === tab) || tabs[0])[2]), list = rows.slice(0, 6);
    const who = t => (tab === 'mine' ? (t.sourceType === 'MANUAL' ? t.assignedByName || '' : t.sourceType === 'QA_ASK' ? 'Trợ lý' : 'Agent') : t.assigneeUserName || (t.assigneeGroupName ? 'Vai: ' + t.assigneeGroupName : ''));
    const whoTxt2 = t => (tab === 'mine' ? (t.sourceType === 'MANUAL' ? 'Từ ' + esc(t.assignedByName || '') : t.sourceType === 'QA_ASK' ? 'Câu hỏi Trợ lý' : 'Agent tự sinh') : '→ ' + whoTxt(t));
    const item = t => { const n = who(t); return `<div class="hm-asg" data-wtopen="${t.id}"><span class="hm-av ${t.sourceType === 'AGENT' && tab === 'mine' ? 'green' : AVC[n.length % 4]}">${esc(t.sourceType === 'AGENT' && tab === 'mine' ? 'AI' : initials(n))}</span>`
      + `<div class="hm-tt"><b>${esc(t.title)}</b><div class="hm-mt">${stTag(t.status)}${t.isOverdue ? UI.tag('Quá hạn', 'red') : ''}<span>${whoTxt2(t)}</span><span>· hạn ${esc(dueTxt(t.dueAt))}</span></div></div><div class="hm-acts">${actsHtml(t)}</div></div>`; };
    box.innerHTML = blk('purple', 'users', 'Việc được giao', 'Việc Agent tự sinh + việc lãnh đạo giao', `<a class="btn sm" href="${APP.href('wf-task' + (tab === 'mine' ? '' : '?tab=' + tab))}">Tất cả ›</a>`,
      `<div class="tabs hm-tabs" role="tablist">${tabs.map(([k, l, r]) => `<button type="button" class="tab ${k === tab ? 'active' : ''}" data-wtab="${k}">${l}${k === 'all' && !b.company && b.scopeName ? ' · ' + esc(b.scopeName) : ''} <span class="badge">${U.num(open(r).length)}</span></button>`).join('')}</div>`
      + (list.length ? `<div class="hm-asgs">${list.map(item).join('')}</div>${rows.length > list.length ? `<div class="small muted hm-more-n">Còn ${U.num(rows.length - list.length)} việc – bấm Tất cả.</div>` : ''}`
        : empty(tab === 'mine' ? 'Không có việc' : 'Không có việc đang mở', tab === 'mine' ? 'Chưa ai giao việc cho bạn.' : tab === 'sent' ? 'Bạn chưa giao việc nào đang mở.' : '')));
    box.querySelectorAll('[data-wtab]').forEach(x => x.onclick = () => { st.wtab = x.dataset.wtab; drawAssigned(el, st); });
    const all = [...(b.listMine || []), ...(b.listSent || []), ...(b.listAll || [])];
    bindActs(box, id => all.find(t => t.id === id), () => assigned(el, st));
    box.querySelectorAll('[data-wtopen]').forEach(x => x.onclick = e => { if (e.target.closest('button,a')) return; APP.go('wf-task?id=' + x.dataset.wtopen); });
  }

  // ------------------------------------------------------------------ Trang chủ
  APP.register('home', (el, f, p) => {
    if (APP.homeMobile && window.matchMedia && window.matchMedia('(max-width: 820px)').matches) return APP.homeMobile(el, f, p); // RELEASE 2026-12-23: điện thoại = HOME-M1 / PWA (home-mobile.js), máy tính = HOME-2
    if (!Store.isLive) { el.innerHTML = APP.header(f, '', { noNote: true }) + '<div class="card panel empty"><h2>Trang chủ cần dữ liệu API</h2></div>'; return; }
    // Danh sách đủ "Việc tôi cần làm" (4 tab + phần Kinh doanh – D-194 / D-165) = màn hr-my cũ, mở từ "Xem tất cả" / chuông / tin.
    if (p && p.tab && p.tab !== 'assigned' && APP.screen('hr-my')) {
      APP.screen('hr-my')(el, Object.assign({}, APP.FN['hr-my'], { grp: 'Trang chủ', name: 'Việc tôi cần làm' }), p);
      const h = el.querySelector('.page-heading .heading-actions'); if (h) h.insertAdjacentHTML('afterbegin', `<a class="btn" href="${APP.href('home')}">‹ Trang chủ</a>`);
      return;
    }
    const wait = (c, i, t) => blk(c, i, t, '', '', LOADING);
    el.innerHTML = APP.header(f, '', { noNote: true, title: 'Trang chủ', sub: `Chào ${esc(userName())} · ${esc(todayText())}` })
      + `<div data-hm-kpi></div><div class="hm-grid"><div class="hm-col" data-hm-main><div data-hm-todo>${wait('blue', 'clipboard', 'Việc tôi cần làm')}</div><div data-hm-flow>${wait('green', 'flow', 'Cần xử lý hôm nay')}</div></div>`
      + `<div class="hm-col hm-side"><div data-hm-att>${wait('green', 'calendar', 'Công của tôi')}</div><div data-hm-asg>${wait('purple', 'users', 'Việc được giao')}</div></div></div>`;
    const st = { all: false, wtab: '', flow: null, tc: null, board: null, month: null };
    drawKpis(el, st);
    Store.query('Agent/GetHomeFlow').then(x => {
      const box = el.querySelector('[data-hm-flow]'); if (!box || !box.isConnected) return;
      if (!x.ok || !x.data) { st.flowErr = true; box.innerHTML = blk('green', 'flow', 'Cần xử lý hôm nay', '', '', `<div class="muted small">${fail(x)}</div>`); drawKpis(el, st); return; }
      st.flow = x.data;
      // D-210 f: người xem cả chuỗi (CEO / COO / CEO-PMO) → Cần xử lý trước Việc tôi cần làm.
      if (x.data.all) { const main = el.querySelector('[data-hm-main]'); main.insertBefore(box, main.firstChild); }
      drawFlow(el, st); drawKpis(el, st);
    });
    const td = el.querySelector('[data-hm-todo]');
    td.innerHTML = blk('blue', 'clipboard', 'Việc tôi cần làm', 'Việc hệ thống giao theo vai của bạn – làm ngay tại đây', '', `<div data-hm-tl>${LOADING}</div>`);
    if (APP.myTasks) APP.myTasks(td.querySelector('[data-hm-tl]'), null, { compact: true, onCount: c => { st.tc = c; drawKpis(el, st); } });
    Store.query('AttendanceEvent/GetMyMonth').then(x => {
      const box = el.querySelector('[data-hm-att]'); if (!box || !box.isConnected) return;
      if (!x.ok || !x.data) { st.month = { hasEmployee: false }; box.innerHTML = blk('green', 'calendar', 'Công của tôi', '', '', `<div class="muted small">${fail(x)}</div>`); drawKpis(el, st); return; }
      st.month = x.data; drawCong(el, st); drawKpis(el, st); drawHeadActs(el, st);
    });
    assigned(el, st);
    // MENU-6 (D-201 j): #/ai-agents?tab=tasks (không có quyền Trung tâm Agent) → #/home?tab=assigned – cuộn tới khối Việc được giao.
    if (p && p.tab === 'assigned') setTimeout(() => { const b = el.querySelector('[data-hm-asg]'); if (b && b.isConnected) b.scrollIntoView({ block: 'start' }); }, 400);
  });

  // ------------------------------------------------------------------ Giao việc (danh sách đủ + chi tiết)
  APP.register('wf-task', (el, f, p) => {
    if (!Store.isLive) { el.innerHTML = APP.header(f, '', { noNote: true }) + '<div class="card panel empty"><h2>Giao việc cần dữ liệu API</h2></div>'; return; }
    if (p && p.id) return detail(el, f, p);
    const st = { tab: ['mine', 'sent', 'all', 'done'].includes(p.tab) ? p.tab : 'mine', q: p.q || '', due: p.due || '', sev: '', src: '', page: 1, size: 20, rows: [], total: 0 };
    el.innerHTML = APP.header(f, `<span data-wf-new></span>`, { noNote: true, sub: 'Một bảng việc chung: việc Agent tự sinh (cảnh báo, khâu kẹt) + việc lãnh đạo giao. Nhận làm → Báo xong (ghi kết quả); người giao nhắc được, nhận tin báo khi xong.' })
      + `<div class="card panel dl-card"><div class="tabs dl-tabs" role="tablist" data-wftabs></div><div class="hm-tool"><input class="input" id="wfQ" placeholder="Tìm số việc, tiêu đề, người nhận…" value="${esc(st.q)}" aria-label="Tìm việc">
        <select class="select" id="wfDue" aria-label="Hạn"><option value="">Mọi hạn</option><option value="overdue">Quá hạn</option><option value="today">Hôm nay</option><option value="week">7 ngày tới</option></select>
        <select class="select" id="wfSev" aria-label="Mức"><option value="">Mọi mức</option><option value="HOT">Gấp</option><option value="WARN">Cần chú ý</option><option value="NORMAL">Bình thường</option></select>
        <select class="select" id="wfSrc" aria-label="Nguồn"><option value="">Mọi nguồn</option><option value="MANUAL">Lãnh đạo giao</option><option value="AGENT">Agent</option><option value="QA_ASK">Câu hỏi Trợ lý</option></select></div><div data-wflist>${LOADING}</div></div>`;
    el.querySelector('#wfDue').value = st.due;
    const box = el.querySelector('[data-wflist]');
    let board = null;
    const tabsHtml = () => {
      const t = [['mine', 'Giao cho tôi', board && board.countMine], ['sent', 'Tôi đã giao', board && board.countSent], ['all', board && board.company ? 'Toàn công ty' : 'Đơn vị' + (board && board.scopeName ? ' · ' + board.scopeName : ''), board && board.countAll], ['done', 'Đã xong', null]]
        .filter(([k]) => k !== 'all' || (board && (board.company || board.hasUnit))).filter(([k]) => k !== 'sent' || (board && (board.canAssign || board.countSent)));
      el.querySelector('[data-wftabs]').innerHTML = t.map(([k, l, n]) => `<button type="button" class="tab ${k === st.tab ? 'active' : ''}" data-wft="${k}">${esc(l)}${n != null ? ` <span class="badge">${U.num(n)}</span>` : ''}</button>`).join('');
      el.querySelectorAll('[data-wft]').forEach(b => b.onclick = () => { st.tab = b.dataset.wft; st.page = 1; tabsHtml(); load(); });
      const nb = el.querySelector('[data-wf-new]'); nb.innerHTML = board && board.canAssign ? `<button class="btn primary" id="wfNew">${I('plus')} Giao việc</button>` : '';
      const n = el.querySelector('#wfNew'); if (n) n.onclick = () => assignDialog(() => { st.tab = 'sent'; refresh(); });
    };
    const load = () => Store.query('WorkTask/GetList', { Tab: st.tab, SearchText: st.q || null, Due: st.due || null, Severity: st.sev || null, SourceType: st.src || null, Page: st.page, PageSize: st.size }).then(x => {
      if (!box.isConnected) return;
      if (!x.ok) { box.innerHTML = `<div class="muted small">${fail(x)}</div>`; return; }
      st.rows = x.list || []; st.total = (x.res && x.res.totalRecords) || st.rows.length;
      APP._wfNav = st.rows.map(r => r.id);
      const pages = Math.max(1, Math.ceil(st.total / st.size));
      box.innerHTML = st.rows.length ? `<div class="table-wrap"><table class="table dc-table dt hm-wt"><thead><tr><th>Việc</th><th>Người nhận</th><th>Hạn</th><th>Trạng thái</th><th></th></tr></thead><tbody>${st.rows.map(t => `<tr data-wtopen="${t.id}" class="${t.isOverdue ? 'hm-hot' : ''}">
          <td data-lb="Việc"><b>${esc(t.title)}</b><span class="sub">${esc(t.taskNo || '')} · ${t.sourceType === 'MANUAL' ? 'giao bởi ' + esc(t.assignedByName || '') : t.sourceType === 'QA_ASK' ? 'câu hỏi Trợ lý' : 'Agent'}${t.deptName ? ' · ' + esc(t.deptName) : ''}${t.fileCount ? ' · ' + t.fileCount + ' tệp' : ''}</span></td>
          <td data-lb="Người nhận">${whoTxt(t)}</td><td data-lb="Hạn" class="${t.isOverdue ? 'hm-late' : ''}">${esc(dueTxt(t.dueAt))}</td>
          <td data-lb="Trạng thái">${stTag(t.status)}${t.isOverdue ? ' ' + UI.tag('Quá hạn', 'red') : ''}${t.severity !== 'NORMAL' ? ' ' + UI.tag(SEV[t.severity][0], SEV[t.severity][1]) : ''}</td>
          <td class="actions">${actsHtml(t, true)}</td></tr>`).join('')}</tbody></table></div>
          <div class="spread mt"><span class="small muted">${U.num(st.total)} việc</span>${pages > 1 ? `<span class="row-flex"><button class="btn xs" data-pg="-1" ${st.page <= 1 ? 'disabled' : ''}>‹</button><span class="small">Trang ${st.page} / ${pages}</span><button class="btn xs" data-pg="1" ${st.page >= pages ? 'disabled' : ''}>›</button></span>` : ''}</div>`
        : `<div class="mt-empty">${st.q || st.due || st.sev || st.src ? 'Không có việc khớp bộ lọc.' : st.tab === 'mine' ? 'Không có việc nào đang giao cho bạn.' : st.tab === 'sent' ? 'Bạn chưa giao việc nào.' : st.tab === 'done' ? 'Chưa có việc đã xong.' : 'Không có việc đang mở.'}</div>`;
      box.querySelectorAll('[data-pg]').forEach(b => b.onclick = () => { st.page += +b.dataset.pg; load(); });
      bindActs(box, id => st.rows.find(t => t.id === id), refresh);
      box.querySelectorAll('[data-wtopen]').forEach(r => r.onclick = e => { if (e.target.closest('button,a')) return; APP.go('wf-task?id=' + r.dataset.wtopen + '&tab=' + st.tab); });
    });
    const refresh = () => Store.query('WorkTask/GetBoard').then(x => { board = x.ok ? x.data : null; tabsHtml(); load(); });
    let tm = null;
    el.querySelector('#wfQ').oninput = e => { clearTimeout(tm); tm = setTimeout(() => { st.q = e.target.value.trim(); st.page = 1; load(); }, 300); };
    [['#wfDue', 'due'], ['#wfSev', 'sev'], ['#wfSrc', 'src']].forEach(([s, k]) => el.querySelector(s).onchange = e => { st[k] = e.target.value; st.page = 1; load(); });
    refresh();
  });

  /** Trang chi tiết việc: thông tin, việc nên làm, diễn biến (giao → nhận → nhắc → xong), tệp đính kèm, ‹ n / N › theo danh sách vừa xem. */
  function detail(el, f, p) {
    const id = p.id, nav = APP._wfNav || [], i = nav.indexOf(id);
    el.innerHTML = APP.header(Object.assign({}, f, { name: 'Chi tiết việc' }), `<a class="btn" href="${APP.href('wf-task' + (p.tab ? '?tab=' + p.tab : ''))}">‹ Danh sách</a>${i >= 0 && nav.length > 1 ? `<span class="row-flex"><button class="btn" data-nv="-1" ${i <= 0 ? 'disabled' : ''}>‹</button><span class="small">${i + 1} / ${nav.length}</span><button class="btn" data-nv="1" ${i >= nav.length - 1 ? 'disabled' : ''}>›</button></span>` : ''}`, { noNote: true, sub: '' }) + `<div data-wfd>${LOADING}</div>`;
    el.querySelectorAll('[data-nv]').forEach(b => b.onclick = () => APP.go('wf-task?id=' + nav[i + +b.dataset.nv] + (p.tab ? '&tab=' + p.tab : '')));
    const box = el.querySelector('[data-wfd]');
    const load = () => Promise.all([Store.query('WorkTask/GetById', { id }), Store.query('DocumentFile/GetList', { resource: 'WorkTask', recordId: id, page: 1, pageSize: 50 })]).then(([x, fx]) => {
      if (!box.isConnected) return;
      if (!x.ok || !x.data) { box.innerHTML = `<div class="card panel empty">${I('key')}<h2 class="mt">${fail(x)}</h2></div>`; return; }
      const t = x.data, files = fx.ok ? fx.list || [] : [];
      const ev = [[t.createdAt, t.sourceType === 'MANUAL' ? `${esc(t.assignedByName || '')} giao việc cho ${whoTxt(t)}` : t.sourceType === 'QA_ASK' ? `${esc(t.assignedByName || '')} giao xử lý câu hỏi Trợ lý cho ${whoTxt(t)}` : `Agent ${esc(t.sourceKey && t.sourceKey.startsWith('NOTE:') ? 'chuyển từ việc theo dõi thư mục 98' : 'sinh việc')} cho ${whoTxt(t)}`],
        [t.acceptedAt, `${whoTxt(t)} nhận làm`], [t.lastNudgedAt, 'Người giao nhắc việc'],
        [t.doneAt, t.status === 'DONE' ? `${esc(t.doneByName || '')} báo xong${t.resultNote ? ': ' + esc(t.resultNote) : ''}` : t.status === 'AUTO_CLOSED' ? 'Tự đóng – ' + esc(t.resultNote || 'nguồn đã hết điều kiện') : t.status === 'CANCELLED' ? 'Đã hủy' + (t.resultNote ? ': ' + esc(t.resultNote) : '') : '']]
        .filter(e => e[0] && e[1]).sort((a, b) => String(a[0]).localeCompare(String(b[0])));
      const kv = (l, v) => `<div><label>${l}</label><span>${v}</span></div>`;
      box.innerHTML = `<div class="card panel mb"><div class="hm-dh"><div><div class="hm-gh">${srcTag(t)} ${stTag(t.status)}${t.isOverdue ? ' ' + UI.tag('Quá hạn', 'red') : ''} ${UI.tag(SEV[t.severity] ? SEV[t.severity][0] : t.severity, SEV[t.severity] ? SEV[t.severity][1] : '')}</div><h2>${esc(t.title)}</h2><div class="small muted">${esc(t.taskNo || '')}</div></div><div class="row-flex">${actsHtml(t, true)}</div></div>
          <div class="kv">${kv('Người nhận', whoTxt(t))}${kv('Người giao', t.assignedByName ? esc(t.assignedByName) : 'Agent')}${kv('Hạn', `<b class="${t.isOverdue ? 'hm-late' : ''}">${esc(U.dt(t.dueAt) || '–')}</b>`)}${kv('Bộ phận', esc(t.deptName || '–'))}${t.closeCondition ? kv('Tự đóng khi', esc(t.closeCondition)) : ''}</div>
          ${t.description ? `<div class="mt"><div class="small muted">Mô tả / yêu cầu</div><div style="white-space:pre-wrap">${esc(t.description)}</div></div>` : ''}
          ${t.todoText ? `<div class="mt"><div class="small muted">Việc nên làm</div><ul>${t.todoText.split('\n').filter(Boolean).map(s => `<li>${esc(s)}</li>`).join('')}</ul></div>` : ''}</div>
        <div class="grid g2"><div class="card panel"><div class="panel-title mb">Diễn biến</div>${ev.length ? `<ul class="hm-ev">${ev.map(e => `<li><span class="small muted">${esc(U.dt(e[0]))}</span> ${e[1]}</li>`).join('')}</ul>` : '<div class="muted small">Chưa có diễn biến</div>'}</div>
        <div class="card panel"><div class="spread mb"><div class="panel-title">Tệp đính kèm</div>${t.isMine || t.isSent ? '<button class="btn sm" data-up>' + I('plus') + ' Đính kèm</button>' : ''}</div>${files.length ? `<ul class="hm-ev">${files.map(fl => `<li><button type="button" class="hm-link" data-dl="${fl.id}">${esc(fl.fileName || 'tệp')}</button></li>`).join('')}</ul>` : '<div class="muted small">Chưa có tệp</div>'}</div></div>`;
      bindActs(box, () => t, load);
      box.querySelectorAll('[data-dl]').forEach(b => b.onclick = () => Store.download('DocumentFile/Download', { id: b.dataset.dl }));
      const up = box.querySelector('[data-up]'); if (up) up.onclick = () => { const inp = document.createElement('input'); inp.type = 'file'; inp.accept = '.pdf,.png,.jpg,.jpeg,.xlsx,.docx'; inp.onchange = () => { const fl = inp.files && inp.files[0]; if (fl) upload(id, fl).then(ok => { if (ok) { UI.toast('Đã đính kèm ' + esc(fl.name), 'ok'); load(); } }); }; inp.click(); };
    });
    load();
  }
})();

/* RELEASE 2026-12-23: bản Trang chủ của nhánh product (HOME-M1 + PWA-1…16, PUSH, NOTIFY-WEB-1) giữ nguyên cho ĐIỆN THOẠI (≤ 820 px) – APP.homeMobile; máy tính dùng home.js (HOME-2, main).
 * Nạp TRƯỚC home.js: wf-task, APP.workTaskAssign của home.js (main) ghi đè bản ở đây; APP.attendancePage (PWA-15) chỉ có ở đây. */
/* HOME-1.4 (D-200 – mockup docs/frontend-handoff/assets/trang-chu bản 4): Trang chủ (#/home) – trang đầu sau đăng nhập của MỌI tài khoản.
 * 4 khối tải riêng (lỗi một khối không làm hỏng trang – D-200 j):
 *  ① Tổng quan hoạt động – Agent/GetHomeFlow (12 bước QT-SX-01, chỉ đọc; khâu của tôi viền nét đứt; khâu vàng / đỏ: một con số to + đơn vị)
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
  const card = (title, sub, acts, body, cls) => `<section class="card panel hm-card ${cls || ''}"><div class="panel-head"><div><div class="panel-title">${title}</div>${sub ? `<div class="panel-desc">${sub}</div>` : ''}</div>${acts ? `<div class="row-flex">${acts}</div>` : ''}</div>${body}</section>`;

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
          act('WorkTask/Create', form, 'Đã giao – người nhận thấy ở Trang chủ + chuông', () => { close(); after && after(); });
        }; } });
    });
  }
  APP.workTaskAssign = assignDialog;

  // ------------------------------------------------------------------ ① Tổng quan hoạt động
  // lớp trạng thái tiền tố s- (app.css có .warn / .bad chung tô màu chữ)
  const FL = { OK: ['Đạt', 's-ok', '✓'], RUN: ['Đang chạy', 's-run', '▸'], WARN: ['Cần chú ý', 's-warn', '!'], BAD: ['Có vấn đề', 's-bad', '✕'], WAIT: ['Chờ dữ liệu', 's-off', '…'] };
  function overview(box, st) {
    const d = st.flow, all = st.all || d.all, steps = all ? d.listStep : d.listStep.filter(s => (d.listScope || []).includes(s.no));
    const cnt = k => steps.filter(s => s.status === k).length;
    const probs = steps.filter(s => s.status === 'BAD' || s.status === 'WARN').sort((a, b) => (a.status === 'BAD' ? 0 : 1) - (b.status === 'BAD' ? 0 : 1) || a.no - b.no);
    const v = cnt('BAD') ? ['s-bad', 'Có vấn đề', `${cnt('BAD')} khâu có vấn đề${cnt('WARN') ? ' · ' + cnt('WARN') + ' khâu cần chú ý' : ''}`] : cnt('WARN') ? ['s-warn', 'Cần chú ý', `${cnt('WARN')} khâu cần chú ý`] : ['s-ok', 'Ổn', 'Mọi khâu đạt hoặc đang chạy đúng tiến độ'];
    const mine = new Set(d.listMine || []);
    const sub = (all ? 'Cả chuỗi 12 khâu, đơn hàng → báo cáo' : 'Các khâu liên quan tới bộ phận của bạn') + (d.all ? '' : ` · <button type="button" class="hm-link" data-all>${st.all ? 'Chỉ khâu của tôi' : 'Xem cả chuỗi'}</button>`);
    const open = s => (s.canOpen ? `<a class="btn sm" href="${APP.href(s.screen)}">Mở ›</a>` : '');
    const sel = st.step && !probs.some(s => s.no === st.step) ? steps.find(s => s.no === st.step) : null;
    box.innerHTML = card('Tổng quan hoạt động hôm nay', sub, '', `
      <div class="hm-verdict ${v[0]}"><span class="vi">${v[0] === 's-ok' ? '✓' : v[0] === 's-bad' ? '✕' : '!'}</span><div><b>${v[1]}</b><span>${v[2]}</span></div></div>
      <div class="hm-chain" role="list" aria-label="Trạng thái từng khâu">${steps.map(s => `<button type="button" role="listitem" class="hm-ch ${FL[s.status] ? FL[s.status][1] : 's-off'} ${mine.has(s.no) ? 's-me' : ''} ${st.step === s.no ? 'on' : ''}" data-step="${s.no}" title="${esc(s.name)}: ${esc((FL[s.status] || [s.status])[0])}"><span class="ci">${(FL[s.status] || [, , '…'])[2]}</span><span class="cn">${esc(s.name)}</span></button>`).join('')}</div>
      <div class="hm-lg">${Object.keys(FL).filter(k => cnt(k)).map(k => `<span><i class="dt ${FL[k][1]}"></i>${FL[k][0]} <b>${cnt(k)}</b></span>`).join('')}${mine.size ? '<span><i class="dt s-me"></i>Khâu của tôi</span>' : ''}</div>
      ${probs.length ? `<div class="hm-probs">${probs.map(s => `<article class="hm-pi ${FL[s.status][1]} ${st.step === s.no ? 'on' : ''}" id="hmSt${s.no}"><div class="pn">${s.keyNumber != null ? `<b>${U.num(s.keyNumber)}</b><span>${esc(s.keyUnit || '')}</span>` : `<b>${FL[s.status][2]}</b><span>${esc(FL[s.status][0].toLowerCase())}</span>`}</div><div class="pt"><div class="small muted">${esc(s.name)} · ${esc(s.dept || '')} ${UI.tag(FL[s.status][0], s.status === 'BAD' ? 'red' : 'orange')}</div><div>${esc(s.note || '')}</div><div class="small muted">Phụ trách: <b>${esc(s.agentName ? s.dept : s.dept)}</b></div></div>${open(s)}</article>`).join('')}</div>` : '<div class="mt-empty">Không có khâu nào cần chú ý.</div>'}
      ${sel ? `<div class="hm-det ${FL[sel.status] ? FL[sel.status][1] : ''}"><div><b>${esc(sel.name)}</b> ${UI.tag((FL[sel.status] || [sel.status])[0], sel.status === 'OK' ? 'green' : 'blue')}<div>${esc(sel.note || '')}</div><div class="small muted">Phụ trách: ${esc(sel.dept || '')}</div></div>${open(sel)}</div>` : ''}`, 'hm-ov');
    box.querySelectorAll('[data-step]').forEach(b => b.onclick = () => { st.step = +b.dataset.step; overview(box, st); const e = box.querySelector('#hmSt' + st.step); if (e && e.scrollIntoView) e.scrollIntoView({ block: 'nearest' }); });
    const a = box.querySelector('[data-all]'); if (a) a.onclick = () => { st.all = !st.all; overview(box, st); };
  }

  // ------------------------------------------------------------------ ③ Công của tôi
  const CAL = d => (d.isFuture ? ['f', ''] : d.onLeave ? ['p', 'P'] : d.absent ? ['v', 'V'] : d.late ? ['m', 'M'] : d.present ? ['ok', '✓'] : d.hasShift ? ['w', '·'] : ['n', '']);
  // PWA-15 (anh chốt 21/12/2026): page = true → trang Chấm công của điện thoại (nút Chấm công ở thanh dưới): vị trí lấy sẵn, một nút to Vào ca / Ra ca
  // ghi ngay (APP.ckInline – hr.js), rồi Xin nghỉ · Đơn của tôi · Bảng công, công tháng. Ở điện thoại Trang chủ không còn khối này (app.css).
  function cong(box, page, close) {
    Store.query('AttendanceEvent/GetMyMonth').then(x => {
      if (!box.isConnected) return;
      if (!x.ok || !x.data) { box.innerHTML = card('Công của tôi', '', '', `<div class="muted small">${fail(x)}</div>`); return; }
      const d = x.data;
      if (!d.hasEmployee) { if (page) box.innerHTML = '<div class="empty">Tài khoản chưa gắn với hồ sơ nhân viên nên không chấm công được. Liên hệ phòng Nhân sự.</div>'; else box.hidden = true; return; } // D-200 d: không có hồ sơ nhân viên → ẩn khối
      const t = (d.listToday || [])[0];
      const today = !t ? '<div><span class="small muted">Hôm nay</span><div>Không có ca</div></div>'
        : `<div><span class="small muted">Hôm nay · ${esc(t.shiftName || t.shiftCode || '')} ${esc(U.time(t.plannedStart))} – ${esc(U.time(t.plannedEnd))}</span><div>${t.checkInAt ? `Vào ca <b>${esc(U.time(t.checkInAt))}</b>${t.lateMinutes ? ' ' + UI.tag('muộn ' + t.lateMinutes + ' phút', 'orange') : ''}${t.checkOutAt ? ` · Ra ca <b>${esc(U.time(t.checkOutAt))}</b>` : ' · chưa ra ca'}` : UI.tag('Chưa vào ca', 'orange')}</div></div>`
          + (!t.checkInAt ? '<button class="btn primary" data-ck="in">Vào ca</button>' : !t.checkOutAt ? '<button class="btn" data-ck="out">Ra ca</button>' : UI.tag('Đã ra ca', 'green'));
      const m = d.month ? new Date(String(d.month).slice(0, 10) + 'T00:00') : new Date();
      const lead = (m.getDay() + 6) % 7;
      const k = (n, l, tone) => `<div class="hm-k ${n && tone ? tone : ''}"><b>${n}</b><span>${l}</span></div>`;
      const acts = '<button class="btn sm primary" data-lv>Xin nghỉ</button> <button class="btn sm" data-lvs>Đơn của tôi ›</button> <button class="btn sm" data-ts>Bảng công ›</button>';
      const act = !t ? '' : !t.checkInAt ? 'in' : !t.checkOutAt ? 'out' : '';
      const head = page ? `<div class="hm-today ckp-today">${today.replace(/<button[^>]*data-ck[^>]*>[^<]*<\/button>/, '')}</div>${act ? `<div data-hm-near><div class="ck-near ck-orange">${I('pin')}<div>Đang lấy vị trí…</div></div></div><button type="button" class="btn primary ckp-go" data-ckp disabled>${I('pin')} ${act === 'in' ? 'Chấm công vào ca' : 'Chấm công ra ca'}</button>` : ''}${!act ? `<div class="ck-near ck-green">${I('ok')}<div>${t ? 'Hôm nay bạn đã chấm đủ vào ca và ra ca.' : 'Hôm nay bạn không có ca được phân nên không cần chấm công.'}</div></div>` : ''}<div class="ckp-acts">${acts.replace(/btn sm/g, 'btn')}</div>`
        : `<div class="hm-today">${today}</div><div data-hm-near></div>`;
      box.innerHTML = (page ? (title, sub, a, body) => `<div class="ckp">${body}</div>` : card)('Công của tôi', '', acts, `${head}
        <div class="small mt mb"><b>Tháng ${pad(m.getMonth() + 1)}/${m.getFullYear()}</b> (đến ${esc(U.date(d.today).slice(0, 5))})</div>
        <div class="hm-kp k5">${k(`${d.workedDays}<small>/${d.scheduledDays}</small>`, 'ngày công')}${k(U.num(d.workedHours, 1), 'giờ công')}${k(d.lateCount, 'lần muộn', 'o')}${k(d.absentCount, 'vắng', 'r')}${k(d.leaveDaysUsedYear, 'ngày phép (năm)')}</div>
        <div class="hm-cal"><span class="hd">T2</span><span class="hd">T3</span><span class="hd">T4</span><span class="hd">T5</span><span class="hd">T6</span><span class="hd">T7</span><span class="hd">CN</span>${'<span class="hm-cd hm-c-x"></span>'.repeat(lead)}${(d.listDay || []).map(x => { const c = CAL(x); return `<span class="hm-cd hm-c-${c[0]} ${U.day(x.date) === U.day(d.today) ? 'td' : ''}" title="${esc(U.date(x.date))}${x.shiftCodes ? ' · ca ' + esc(x.shiftCodes) : ''}${c[1] ? ' · ' + ({ P: 'nghỉ phép', V: 'vắng', M: 'đi muộn', '✓': 'đủ công', '·': 'có ca, chưa chấm' }[c[1]] || '') : ''}">${new Date(x.date).getDate()}</span>`; }).join('')}</div>
        <div class="small muted hm-cl"><span><i class="hm-cd hm-c-ok"></i>đủ</span><span><i class="hm-cd hm-c-m"></i>muộn</span><span><i class="hm-cd hm-c-v"></i>vắng</span><span><i class="hm-cd hm-c-p"></i>phép</span><span><i class="hm-cd hm-c-w"></i>có ca, chưa chấm</span><span><i class="hm-cd hm-c-n"></i>không có ca</span></div>`);
      if (page && act && APP.ckInline) APP.ckInline(box.querySelector('[data-hm-near]'), act === 'in', box.querySelector('[data-ckp]'), () => { if (box.isConnected) cong(box, true, close); });
      else if (t && !t.checkOutAt && APP.nearHint) APP.nearHint(box.querySelector('[data-hm-near]')); // PWA-1: đã cấp quyền vị trí → báo sẵn đang ở điểm nào
      box.querySelectorAll('[data-ck]').forEach(b => b.onclick = () => (APP.selfCheck ? APP.selfCheck(b.dataset.ck === 'in', b) : APP.go('home?tab=todo')));
      // PWA-13 (anh chốt 21/12/2026): nhân viên xin nghỉ ngay trên Trang chủ – LeaveRequest/Create không gửi EmployeeId (máy chủ lấy nhân viên của tài khoản), không cần quyền màn Nghỉ & đổi ca.
      box.querySelector('[data-lv]').onclick = () => APP.leaveNew && APP.leaveNew();
      box.querySelector('[data-lvs]').onclick = () => { if (close) close(); APP.go('home?tab=todo&me=1'); }; // UAT-M1: #/hr-my chuyển hướng về Trang chủ làm rơi me=1 → đi thẳng tab việc + mở phần cá nhân
      box.querySelector('[data-ts]').onclick = () => UI.modal({ title: 'Bảng công của tôi – tháng ' + pad(m.getMonth() + 1) + '/' + m.getFullYear(), size: 'md',
        body: `<div class="table-wrap" style="max-height:460px"><table class="table dc-table dt"><thead><tr><th>Ngày</th><th>Ca</th><th>Công</th><th class="num">Giờ công</th></tr></thead><tbody>${(d.listDay || []).filter(x => x.hasShift || x.onLeave).map(x => `<tr><td>${esc(U.date(x.date))}</td><td>${esc(x.shiftCodes || '')}</td><td>${x.isFuture ? '<span class="muted">chưa tới</span>' : x.onLeave ? UI.tag('Phép', 'blue') : x.absent ? UI.tag('Vắng', 'red') : x.late ? UI.tag('Muộn', 'orange') : x.present ? UI.tag(x.missingCheckOut ? 'Thiếu ra ca' : 'Đủ', x.missingCheckOut ? 'orange' : 'green') : '<span class="muted">chưa chấm</span>'}</td><td class="num">${x.workedMinutes ? U.num(x.workedMinutes / 60, 1) : ''}</td></tr>`).join('') || '<tr><td colspan="4" class="muted">Tháng này chưa có ca</td></tr>'}</tbody></table></div>` });
    });
  }

  APP.attendancePage = () => UI.modal({ title: 'Chấm công', size: 'md', body: '<div data-ckp-root>' + LOADING + '</div>', foot: '<button class="btn" data-close>Đóng</button>',
    onMount: (md, close) => { const ov = md.closest('.modal'); if (ov) ov.classList.add('ckp-modal'); cong(md.querySelector('[data-ckp-root]'), true, close); } });

  // ------------------------------------------------------------------ ④ Việc được giao
  function assigned(box, st) {
    Store.query('WorkTask/GetBoard').then(x => {
      if (!box.isConnected) return;
      if (!x.ok || !x.data) { box.innerHTML = card('Việc được giao', '', '', `<div class="muted small">${fail(x)}</div>`); return; }
      st.board = x.data; drawAssigned(box, st);
    });
  }
  function drawAssigned(box, st) {
    const b = st.board, open = r => r.filter(t => t.status === 'NEW' || t.status === 'DOING');
    const tabs = [['mine', 'Giao cho tôi', b.listMine || []]];
    if (b.canAssign || (b.listSent || []).length) tabs.push(['sent', 'Tôi đã giao', b.listSent || []]);
    if (b.company || b.hasUnit) tabs.push(['all', b.company ? 'Toàn công ty' : 'Đơn vị', b.listAll || []]);
    const first = tabs.find(t => open(t[2]).length) || tabs[0];
    const tab = tabs.some(t => t[0] === st.wtab) ? st.wtab : first[0];
    const rows = (tabs.find(t => t[0] === tab) || tabs[0])[2];
    const depts = tab === 'all' ? (b.listDept || []) : [];
    const list = rows.slice(0, 8);
    const acts = (b.canAssign ? `<button class="btn sm primary" data-new>${I('plus')} Giao việc</button>` : '') + `<a class="btn sm" href="${APP.href('wf-task' + (tab === 'mine' ? '' : '?tab=' + tab))}">Xem tất cả ›</a>`;
    box.innerHTML = card('Việc được giao', 'Một bảng việc chung: việc <b>Trợ lý</b> tự sinh + việc <b>lãnh đạo giao</b>', acts,
      `<div class="tabs" role="tablist">${tabs.map(([k, l, r]) => `<button type="button" class="tab ${k === tab ? 'active' : ''}" data-wtab="${k}">${l}${k === 'all' && !b.company && b.scopeName ? ' · ' + esc(b.scopeName) : ''} <span class="badge">${U.num(open(r).length)}</span></button>`).join('')}</div>
      ${depts.length ? `<div class="hm-dp">${depts.map(d => `<span>${esc(d.dept)} <b>${U.num(d.count)}</b>${d.overdue ? ' ' + UI.tag(U.num(d.overdue) + ' quá hạn', 'red') : ''}</span>`).join('')}</div>` : ''}
      ${list.length ? `<div class="hm-gl">${list.map(t => itemHtml(t, tab)).join('')}</div>${rows.length > list.length ? `<div class="small muted mt">Còn ${U.num(rows.length - list.length)} việc – bấm Xem tất cả.</div>` : ''}`
        : `<div class="mt-empty">${tab === 'mine' ? 'Không có việc nào đang giao cho bạn.' : tab === 'sent' ? 'Bạn chưa giao việc nào đang mở.' : 'Không có việc đang mở.'}</div>`}`);
    box.querySelectorAll('[data-wtab]').forEach(x => x.onclick = () => { st.wtab = x.dataset.wtab; drawAssigned(box, st); });
    const nb = box.querySelector('[data-new]'); if (nb) nb.onclick = () => assignDialog(() => { st.wtab = 'sent'; assigned(box, st); });
    const all = [...(b.listMine || []), ...(b.listSent || []), ...(b.listAll || [])];
    bindActs(box, id => all.find(t => t.id === id), () => assigned(box, st));
    box.querySelectorAll('[data-wtopen]').forEach(x => x.onclick = e => { if (e.target.closest('button,a')) return; APP.go('wf-task?id=' + x.dataset.wtopen); });
  }
  const itemHtml = (t, tab) => `<article class="hm-gi ${t.severity === 'HOT' || t.isOverdue ? 's-hot' : t.severity === 'WARN' ? 's-warn' : 's-nm'}" data-wtopen="${t.id}"><div class="gt">
      <div class="hm-gh">${srcTag(t)} ${stTag(t.status)}${t.isOverdue ? ' ' + UI.tag('Quá hạn', 'red') : ''}${t.fileCount ? ' ' + UI.tag(t.fileCount + ' tệp', 'gray') : ''}</div>
      <div class="gtt">${esc(t.title)}</div>${t.todoText || t.description ? `<div class="small muted">${esc((t.todoText || t.description || '').split('\n')[0])}</div>` : ''}
      <div class="small muted">${tab === 'mine' ? '' : `Người nhận: <b>${whoTxt(t)}</b> · `}Hạn: <b class="${t.isOverdue ? 'hm-late' : ''}">${esc(dueTxt(t.dueAt))}</b> · ${esc(t.taskNo || '')}${t.deptName ? ' · ' + esc(t.deptName) : ''}</div></div>
      <div class="acts">${actsHtml(t)}</div></article>`;

  // ------------------------------------------------------------------ PWA-1: lối tắt theo vai trò + mời cài ứng dụng (chỉ hiện ở điện thoại / máy tính bảng dọc – app.css)
  // Thứ tự ưu tiên = việc làm hằng ngày tại hiện trường trước (tài xế, bếp, kho, QC), rồi duyệt / đơn hàng / nhân sự. Chỉ lấy màn tài khoản thấy ở thanh bên.
  // UAT-M1 (23/12/2026): danh sách theo đúng màn đang có trên thanh bên (bản cũ còn mã màn đã gộp nên kho mất "Việc kho hôm nay", QA mất "Ghi ATTP");
  //   màn tài khoản được LÀM (Thêm / Sửa) xếp trước màn chỉ được xem – kinh doanh thấy Đơn hàng trước, không phải "Bếp hôm nay".
  const QUICK = [['log-my-trip', 'truck'], ['log-route', 'route'], ['prod-kitchen-today', 'chef'], ['log-packing-order', 'package'], ['scm-today', 'warehouse'], ['qc-record', 'shield'], ['qc-review', 'shield'],
    ['crm-order', 'clipboard'], ['crm-order-week', 'calendar'], ['scm-purchase', 'file'], ['acc-voucher', 'file'], ['hr-shift-assign', 'users'], ['hr-leave', 'calendar'], ['wf-inbox', 'check'],
    ['log-execution', 'route'], ['prod-book', 'file'], ['scm-inv-balance', 'warehouse'], ['scm-docs', 'file'], ['crm-customer', 'users'], ['dash-exec', 'chart']];
  function quick(box) {
    const seen = id => APP.FN[id] && (APP._navIds ? APP._navIds.has(id) : true) && Store.perm(id).access !== false;
    const can = id => { const p = Store.perm(id); return p.edit === true || p.add === true; };
    const mine = QUICK.filter(q => seen(q[0]));
    const list = [...mine.filter(q => can(q[0])), ...mine.filter(q => !can(q[0]))].slice(0, 6);
    if (list.length < 2) return;
    box.hidden = false;
    box.innerHTML = `<nav class="hm-quick" aria-label="Lối tắt">${list.map(([id, ic]) => `<a class="hm-qt" href="${APP.href(id)}">${I(ic)}<span>${esc(APP.FN[id].name)}</span></a>`).join('')}</nav>`;
  }
  const INSTALL_KEY = 'dc.pwa.installHide';
  function install(box) {
    const standalone = (window.matchMedia && matchMedia('(display-mode: standalone)').matches) || navigator.standalone === true;
    let hidden = false; try { hidden = localStorage.getItem(INSTALL_KEY) === '1'; } catch (_) { /* chế độ riêng tư */ }
    if (standalone || hidden) return;
    const ios = /iphone|ipad|ipod/i.test(navigator.userAgent || '') && !window.MSStream;
    const draw = () => {
      if (!box.isConnected) return;
      const ev = window.DC_INSTALL;
      if (!ev && !ios) return;
      box.hidden = false;
      box.innerHTML = `<div class="hm-install"><div><b>Cài DELI-CARE lên màn hình chính</b><span>${ev ? 'Mở nhanh như một ứng dụng, chấm công một chạm.' : 'Bấm nút Chia sẻ của Safari, chọn “Thêm vào Màn hình chính”.'}</span></div><div class="row-flex">${ev ? '<button class="btn sm primary" data-ins>Cài ứng dụng</button>' : ''}<button class="btn sm" data-ins-x>Để sau</button></div></div>`;
      const b = box.querySelector('[data-ins]'); if (b) b.onclick = () => { ev.prompt(); (ev.userChoice || Promise.resolve()).then(() => { window.DC_INSTALL = null; box.hidden = true; }); };
      box.querySelector('[data-ins-x]').onclick = () => { try { localStorage.setItem(INSTALL_KEY, '1'); } catch (_) { /* bỏ qua */ } box.hidden = true; };
    };
    draw(); window.addEventListener('dc-install-ready', draw, { once: true });
  }

  // HOME-M1 (anh góp ý 21/12/2026 "nhìn sơ sài"): điện thoại – khung chào thay cho đường dẫn + tiêu đề trang (app.css ẩn hai phần đó ở ≤ 820px).
  const hello = () => { const h = new Date().getHours(); return h < 11 ? 'Chào buổi sáng' : h < 14 ? 'Chào buổi trưa' : h < 18 ? 'Chào buổi chiều' : 'Chào buổi tối'; };
  const hero = () => { const d = new Date(); return `<div class="hm-hero"><div class="hm-hero-t"><span>${hello()},</span><b>${esc(userName() || 'bạn')}</b><small>${DOW[d.getDay()]}, ${pad(d.getDate())}/${pad(d.getMonth() + 1)}/${d.getFullYear()}</small></div></div>`; };

  // ------------------------------------------------------------------ Trang chủ
  APP.homeMobile = ((el, f, p) => { // RELEASE 2026-12-23: Trang chủ ĐIỆN THOẠI (HOME-M1 / PWA) – home.js (HOME-2, máy tính) gọi khi màn ≤ 820 px
    if (!Store.isLive) { el.innerHTML = APP.header(f, '', { noNote: true }) + '<div class="card panel empty"><h2>Trang chủ cần dữ liệu API</h2></div>'; return; }
    // Danh sách đủ "Việc tôi cần làm" (4 tab + phần Kinh doanh – D-194 / D-165) = màn hr-my cũ, mở từ "Xem tất cả" / chuông / tin.
    if (p && p.tab && p.tab !== 'assigned' && APP.screen('hr-my')) {
      APP.screen('hr-my')(el, Object.assign({}, APP.FN['hr-my'], { grp: 'Trang chủ', name: 'Việc tôi cần làm' }), p);
      const h = el.querySelector('.page-heading .heading-actions'); if (h) h.insertAdjacentHTML('afterbegin', `<a class="btn" href="${APP.href('home')}">‹ Trang chủ</a>`);
      return;
    }
    el.innerHTML = APP.header(f, '', { noNote: true, title: 'Trang chủ', sub: `Chào ${esc(userName())} · ${esc(todayText())}` })
      + `<div class="hm-root">${hero()}<div data-hm-install hidden></div><div data-hm-quick hidden></div><div data-hm-ov>${card('Tổng quan hoạt động hôm nay', '', '', LOADING)}</div><div class="hm-g2"><div data-hm-todo></div><div data-hm-cong>${card('Công của tôi', '', '', LOADING)}</div></div><div data-hm-wt>${card('Việc được giao', '', '', LOADING)}</div></div>`;
    quick(el.querySelector('[data-hm-quick]')); install(el.querySelector('[data-hm-install]'));
    const st = { all: false, step: 0, wtab: '' };
    const ov = el.querySelector('[data-hm-ov]');
    Store.query('Agent/GetHomeFlow').then(x => { if (!ov.isConnected) return; if (!x.ok || !x.data) { ov.innerHTML = card('Tổng quan hoạt động hôm nay', '', '', `<div class="muted small">${fail(x)}</div>`); return; } st.flow = x.data; overview(ov, st); });
    const td = el.querySelector('[data-hm-todo]');
    td.innerHTML = card('Việc tôi cần làm', '', `<a class="btn sm" href="${APP.href('home?tab=todo')}">Xem tất cả ›</a>`, `<div data-hm-tl>${LOADING}</div>`);
    if (APP.myTasks) APP.myTasks(td.querySelector('[data-hm-tl]'), null, { compact: true });
    cong(el.querySelector('[data-hm-cong]'));
    assigned(el.querySelector('[data-hm-wt]'), st);
    // MENU-6 (D-201 j): #/ai-agents?tab=tasks (không có quyền Trung tâm Agent) → #/home?tab=assigned – cuộn tới khối ④ Việc được giao.
    if (p && p.tab === 'assigned') setTimeout(() => { const b = el.querySelector('[data-hm-wt]'); if (b && b.isConnected) b.scrollIntoView({ block: 'start' }); }, 400);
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

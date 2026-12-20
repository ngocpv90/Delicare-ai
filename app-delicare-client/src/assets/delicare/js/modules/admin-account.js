/* UI-6.42 (D-123): "Tài khoản" (adm-user).
 * - 4 chỉ số (User/GetList): Đang hoạt động (nhân viên · hệ thống) · Chờ IT xử lý (bấm → tab) · Nghỉ việc nhưng còn mở (Khóa ngay – LockMany) · Không đăng nhập N ngày (bấm lọc).
 * - Tab Tài khoản: chip loại + lọc trạng thái / nhóm / đơn vị + tìm; cột Tên đăng nhập · Người dùng · Nhóm quyền · Truy cập gần nhất · Bot · Trạng thái · "Thao tác ▾"
 *   (Xem quyền hiệu lực · Đổi nhóm quyền · Đặt lại mật khẩu · Khóa / Mở khóa); chọn nhiều → Thêm nhóm · Bỏ nhóm · Khóa (SetGroupsMany / LockMany). Không Sửa / Xóa.
 * - Tab Chờ IT xử lý (User/GetPendingRequests): thẻ yêu cầu cấp / đổi nhóm / mở lại – Đổi nhóm & duyệt · Từ chối · Duyệt (ApprovalRequest/Decide – cùng engine).
 * - Tạo tài khoản (UI-6.55, D-150): hộp dùng chung APP.accountCreate (modules/account-create.js) – Cho nhân viên (ô tìm, tên gợi ý "tenhodem", nhóm theo khối) ·
 *   Tài khoản hệ thống (quản trị, nhóm khối SYSTEM). Mọi hộp chọn nhóm dùng APP.groupPick (ẩn nhóm cũ LEGACY; nhóm SYSTEM chỉ quản trị).
 * Chế độ DEMO giữ màn cũ. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const st = { tab: 'list', sel: new Set() };
  const base = APP.SCREENS['adm-user'];
  const A = () => APP.adminAcc || {};
  // UI-6.43 (D-124): yêu cầu tài khoản lưu MÃ nhóm – hiện tên tiếng Việt.
  const gName = c => { const g = Store.rows('UserGroup').find(x => !x.IsDeleted && (x.Code === c || x.Name === c)); return g ? g.Name : c; };
  const ST = { ACTIVE: ['Hoạt động', 'green'], MUST_CHANGE: ['Phải đổi mật khẩu', 'orange'], LOCKED: ['Đã khóa', ''], RESIGNED_OPEN: ['Nghỉ việc – còn mở', 'red'] };

  APP.register('adm-user', (el, f, p) => {
    if (!Store.isLive) return base(el, f, p);
    st.tab = p && p.tab === 'pending' ? 'pending' : 'list';
    const re = () => APP.refresh();
    const canEdit = Store.perm('adm-user').edit !== false, canAdd = Store.perm('adm-user').add !== false, admin = A().isAdmin && A().isAdmin();
    Promise.all([Store.ensure('UserGroup'), Store.ensure('OrganizationUnit'), Store.ensure('Employee')]).then(() => {
      if (!el.isConnected) return;
      el.innerHTML = APP.header(f, canAdd ? `<button class="btn primary" id="acNew">${I('plus')} Tạo tài khoản</button>` : '', { noNote: true, noSub: true }) + '<div class="card panel small muted">Đang tải…</div>';
      // ROLE-MULTI-1.3 (D-163 l): tài khoản đang có cặp vai trò xung đột (User/GetRoleConflicts) → lọc Kiêm nhiệm + nhãn ở cột Nhóm quyền.
      Promise.all([Store.query('User/GetList', {}), Store.query('User/GetRoleConflicts', {})]).then(([x, cf]) => {
        const conf = new Map(((cf && cf.ok && cf.res && cf.res.listData) || []).map(c => [c.userId, c.listConflict || []]));
        if (!el.isConnected) return;
        const d = (x.ok && x.data) || {};
        const resigned = (d.listItem || []).filter(r => r.status === 'RESIGNED_OPEN').map(r => r.id);
        // DMTC-4.4 (D-174 h): 4 thẻ → tab; "Khóa ngay" tài khoản nghỉ việc còn mở (thẻ cũ) → nút đầu trang.
        el.innerHTML = APP.header(f, `${canEdit && resigned.length ? `<button class="btn danger" id="acLockRes">${I('lock')} Khóa ngay ${U.num(resigned.length)} tài khoản nghỉ việc</button>` : ''}${canAdd ? `<button class="btn primary" id="acNew">${I('plus')} Tạo tài khoản</button>` : ''}`, { noNote: true, noSub: true })
          + (st.tab === 'pending' ? `<div class="tabs c360-tabs mb"><button class="tab" data-at="list">Tài khoản</button><button class="tab active">Chờ IT xử lý${d.pendingIt ? ' · ' + U.num(d.pendingIt) : ''}</button></div><div id="acBody"></div>`
            : '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="acBody"></div></div>');
        const nb = el.querySelector('#acNew'); if (nb) nb.onclick = () => APP.accountCreate({ mode: 'create', onDone: re });
        const lr = el.querySelector('#acLockRes'); if (lr) lr.onclick = () => UI.confirm(`Khóa ngay <b>${U.num(resigned.length)}</b> tài khoản của nhân viên đã nghỉ việc?`, () => Store.act('User/LockMany', { json: { userIds: resigned }, tables: ['User'] }).then(r => { if (r.ok) { UI.toast(esc(r.res && r.res.responseMessage || 'Đã khóa'), 'ok'); re(); } }), { ok: 'Khóa ngay', danger: true });
        const bl = el.querySelector('[data-at="list"]'); if (bl) bl.onclick = () => APP.go('adm-user');
        if (st.tab === 'pending') return pending(el.querySelector('#acBody'), re);
        list(el, d, re, canEdit, admin, conf);
      });
    });
  });

  function list(el, d, re, canEdit, admin, conf = new Map()) {
    const body = el.querySelector('#acBody'), rows = (d.listItem || []).map(r => Object.assign({ Id: r.id }, r)), warnDays = d.inactiveWarnDays || 60;
    const empUnit = {}; Store.rows('Employee').forEach(e => { empUnit[e.Id] = e.OrganizationUnitId; });
    const unitBy = {}; Store.rows('OrganizationUnit').forEach(o => { unitBy[o.Id] = o; });
    // Đơn vị kèm mọi đơn vị cha → chọn đơn vị cha gồm cả đơn vị con (như ô chọn đơn vị cũ).
    const unitChain = r => { const out = [], seen = new Set(); for (let u = r.employeeId && empUnit[r.employeeId]; u && !seen.has(u); u = unitBy[u] && unitBy[u].ParentId) { seen.add(u); out.push(u); } return out; };
    const KIND = { EMPLOYEE: 'Nhân viên', OTHER: 'Không phải nhân viên', SYSTEM: 'Hệ thống', CUSTOMER: 'Khách hàng' };
    const longOff = r => r.isActive && (r.inactiveDays == null || r.inactiveDays >= warnDays);
    const bulk = (k, ids, clear) => {
      const done = r => { const sk = (r.data && r.data.listSkipped) || []; UI.toast(esc(r.res && r.res.responseMessage || 'Đã cập nhật') + (sk.length ? '<br><span class="small">' + sk.slice(0, 4).map(esc).join('<br>') + '</span>' : ''), sk.length ? 'warn' : 'ok'); clear(); re(); };
      if (k === 'lock') return UI.confirm(`Khóa <b>${U.num(ids.length)}</b> tài khoản? (bỏ qua tài khoản của bạn và quản trị cuối cùng)`, () => Store.act('User/LockMany', { json: { userIds: ids }, tables: ['User'] }).then(r => { if (r.ok) { done(r); } }), { ok: 'Khóa', danger: true });
      let gp = null;
      UI.modal({ title: k === 'add' ? 'Thêm nhóm quyền' : 'Bỏ nhóm quyền', sub: `${U.num(ids.length)} tài khoản`, size: 'md',
        body: `<div id="bgP"></div>${k === 'rm' ? '<div class="small muted mt">Tài khoản sẽ hết nhóm nếu bỏ thì được giữ nguyên và liệt kê.</div>' : ''}`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="bgGo">Lưu</button>',
        onMount: (m, close) => { gp = APP.groupPick.mount(m.querySelector('#bgP'), { value: 'id', open: true, withSystem: admin }); m.querySelector('#bgGo').onclick = () => { const g = gp.ids(); if (!g.length) return UI.toast('Chọn nhóm quyền', 'err');
          Store.act('User/SetGroupsMany', { json: k === 'add' ? { userIds: ids, addGroupIds: g } : { userIds: ids, removeGroupIds: g }, tables: ['UserClaim'] }).then(r => { if (r.ok) { close(); done(r); } }); }; } });
    };
    const filters = [{ k: 'kind', label: 'Loại', get: r => r.kind, order: ['EMPLOYEE', 'OTHER', 'SYSTEM', 'CUSTOMER'], fmt: v => KIND[v] || v },
      { k: 'st', label: 'Trạng thái', get: r => r.status, order: Object.keys(ST), fmt: v => (ST[v] || [v])[0] },
      { k: 'grp', label: 'Nhóm quyền', get: r => ((r.listGroup || []).length ? r.listGroup : ['__none']), fmt: v => (v === '__none' ? 'Chưa có nhóm' : v) },
      { k: 'unit', label: 'Đơn vị', get: unitChain, fmt: v => (unitBy[v] && (unitBy[v].Name || unitBy[v].Code)) || 'Đơn vị khác' }];
    if (conf.size) filters.push({ k: 'cf', label: 'Kiêm nhiệm', get: r => (conf.has(r.id) ? 'yes' : 'no'), order: ['yes', 'no'], fmt: v => (v === 'yes' ? 'Có cặp vai trò xung đột' : 'Không xung đột') });
    UI.table(body, {
      rows, navKey: 'adm-user', sort: 'kind', dir: 1,
      onRow: id => { const ev = window.event, url = APP.href('adm-user-detail?id=' + encodeURIComponent(id)); if (ev && (ev.ctrlKey || ev.metaKey)) return window.open(url, '_blank'); if (APP.D360.rememberList) APP.D360.rememberList(); location.hash = url; },
      list2: { item: 'tài khoản', unit: 'tài khoản', placeholder: 'Tìm tên đăng nhập, họ tên, mã nhân viên…', tabsEl: el.querySelector('[data-dltabs]'),
        tabs: [{ k: 'all', label: 'Tất cả', pred: () => true },
          { k: 'pend', label: 'Chờ IT xử lý', warn: true, count: d.pendingIt || 0, go: () => APP.go('adm-user?tab=pending') },
          { k: 'lock', label: 'Đang khóa', pred: r => r.status === 'LOCKED' },
          { k: 'temp', label: 'Đang dùng mật khẩu tạm', pred: r => r.status === 'MUST_CHANGE' },
          { k: 'res', label: 'Nghỉ việc còn mở', warn: true, pred: r => r.status === 'RESIGNED_OPEN' },
          { k: 'off', label: `Không đăng nhập ${U.num(warnDays)} ngày`, pred: longOff }],
        filters, searchText: r => [r.userName, r.fullName, r.employeeCode].join(' ') },
      select: canEdit ? { set: st.sel, wire: (bb, ids, clear) => bb.querySelectorAll('[data-bk]').forEach(b => b.onclick = () => bulk(b.dataset.bk, ids, clear)),
        bar: () => '<button class="btn sm" data-bk="add">Thêm nhóm quyền</button><button class="btn sm" data-bk="rm">Bỏ nhóm quyền</button><button class="btn sm danger" data-bk="lock">Khóa</button>' } : null,
      cols: [{ k: 'userName', label: 'Tên đăng nhập', render: r => `<span class="mono">${esc(r.userName || '')}</span>` },
        { k: 'kind', label: 'Người dùng', text: r => [r.fullName, r.employeeCode, r.positionName, r.unitName].join(' '), sortv: r => (r.kind === 'EMPLOYEE' ? '0' : r.kind === 'OTHER' ? '1' : '2') + (r.userName || ''),
          render: r => (r.kind === 'EMPLOYEE' ? `<span class="dl-nm">${esc(r.fullName || '')}</span><div class="small muted">${esc([r.employeeCode, r.positionName, r.unitName].filter(Boolean).join(' · '))}</div>${r.employeeStatus === 'Resigned' ? '<div class="small bad">đã nghỉ việc</div>' : r.employeeStatus === 'Inactive' ? '<div class="small warn">tạm nghỉ</div>' : ''}`
            : r.kind === 'OTHER' ? `<span class="dl-nm">${esc(r.fullName || '')}</span><div class="small muted">Không phải nhân viên</div>`
            : r.kind === 'CUSTOMER' ? '<span class="muted">Tài khoản khách hàng</span>' : `<span class="muted">Tài khoản hệ thống</span>${r.fullName ? `<div class="small">${esc(r.fullName)}</div>` : ''}${r.isAdmin ? ' ' + UI.tag('quản trị', 'purple') : ''}`) },
        { k: 'grp', label: 'Nhóm quyền', text: r => (r.listGroup || []).join(' '), sortv: r => (r.listGroup || [])[0] || 'zz',
          render: r => `<div class="dl-multi">${(r.listGroup || []).map(g => `<span class="tag">${esc(g)}</span>`).join('') || '<span class="bad small">chưa có nhóm</span>'}</div>${conf.has(r.id) ? `<div class="small warn" title="${esc(conf.get(r.id).join('; '))}">${I('alert')} Kiêm nhiệm xung đột</div>` : ''}` },
        { k: 'last', label: 'Truy cập gần nhất', text: r => (r.lastAccess ? U.dt(r.lastAccess) : 'chưa đăng nhập'), sortv: r => r.lastAccess || '',
          render: r => `${r.lastAccess ? U.dt(r.lastAccess) : '<span class="muted">chưa đăng nhập</span>'}${longOff(r) && r.inactiveDays != null ? `<div class="small warn">${U.num(r.inactiveDays)} ngày</div>` : ''}` },
        { k: 'bot', label: 'Bot', text: r => (r.botLinked ? 'Đã liên kết' : 'Chưa'), sortv: r => (r.botLinked ? 1 : 0), render: r => (r.botLinked ? UI.tag('Đã liên kết', 'green') : '<span class="muted small">Chưa</span>') },
        { k: 'status', label: 'Trạng thái', text: r => (ST[r.status] || ST.ACTIVE)[0], sortv: r => Object.keys(ST).indexOf(r.status), render: r => UI.tag((ST[r.status] || ST.ACTIVE)[0], (ST[r.status] || ST.ACTIVE)[1]) }],
      actions: r => rowActs(r, canEdit, admin),
      after: tb => tb.querySelectorAll('[data-ra]').forEach(b => b.onclick = e => { e.stopPropagation(); const [k, id] = b.dataset.ra.split('|'), r = rows.find(x => x.id === id); if (r) run(k, r, re); }),
    });
  }
  // Thao tác dòng (anh 20/12): việc hay dùng hiện icon ngoài dòng (thứ tự = ưu tiên), > 3 việc thì 3 việc đầu ra ngoài, còn lại vào ⋯ (menu nổi chung .acts-menu).
  // ACC-PW-1 (D-157 a): Đặt lại / Đổi mật khẩu hộ chỉ quản trị, không áp cho tài khoản đang đăng nhập; Đổi hộ chỉ khi đang dùng mật khẩu tạm còn hạn.
  function rowActs(r, canEdit, admin) {
    const me = Store.user && Store.user.id === r.id;
    const acts = [['grp', 'Đổi nhóm quyền', 'users', canEdit], ['reset', 'Đặt lại mật khẩu (mật khẩu tạm 24 giờ)', 'key', admin && !me], ['lock', r.isActive ? 'Khóa tài khoản' : 'Mở khóa tài khoản', 'lock', canEdit && !me],
      ['eff', 'Xem quyền hiệu lực', 'shield', true], ['onbehalf', 'Đổi mật khẩu hộ', 'edit', admin && !me && r.tempPasswordActive], ['log', 'Lịch sử truy cập', 'history', true]].filter(a => a[3]);
    const out = acts.length > 3 ? acts.slice(0, 3) : acts, more = acts.slice(out.length), who = esc(r.userName || '');
    const dz = k => (k === 'lock' && r.isActive ? ' danger' : '');
    return `<span class="ac-acts">${out.map(([k, l, ic]) => `<button type="button" class="btn sm icon${dz(k)}" data-ra="${k}|${esc(r.id)}" title="${l}" aria-label="${l} ${who}">${I(ic)}</button>`).join('')}`
      + (more.length ? `<span class="hdr-over ag-more"><button type="button" class="btn sm more acts-more" title="Thao tác khác" aria-label="Thao tác khác ${who}" aria-haspopup="menu">⋯</button><div class="acts-menu" role="menu">${more.map(([k, l, ic]) => `<button type="button" class="btn${dz(k)}" data-ra="${k}|${esc(r.id)}">${I(ic)} ${l}</button>`).join('')}</div></span>` : '') + '</span>';
  }
  // ---------------- ACC-PW-1 (D-157): Đặt lại mật khẩu → Đổi mật khẩu hộ ----------------
  // Mật khẩu tạm chỉ giữ trong biến của hộp thoại đang mở (không lưu localStorage / sessionStorage), đóng hộp là mất.
  const who = r => `<div class="pw-who"><span class="pw-av">${esc(((r.fullName || r.userName || '?').trim().split(/\s+/).slice(-2).map(w => w[0]).join('') || '?').toUpperCase())}</span><div style="min-width:0"><b class="ell">${esc(r.fullName || r.userName || '')}</b><div class="small muted ell">${esc([r.userName, r.positionName].filter(Boolean).join(' · '))} · ${r.botLinked ? 'bot đã liên kết' : 'chưa liên kết bot'}</div></div></div>`;
  const hm = d => { const x = d instanceof Date ? d : new Date(d); return isNaN(x) ? '' : String(x.getHours()).padStart(2, '0') + ':' + String(x.getMinutes()).padStart(2, '0'); };
  const dmhm = d => { const x = new Date(d); return isNaN(x) ? '' : String(x.getDate()).padStart(2, '0') + '/' + String(x.getMonth() + 1).padStart(2, '0') + ' ' + hm(x); };
  const randomPw = () => { const a = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789', c = crypto.getRandomValues(new Uint32Array(12)); return [...c].map((v, i) => (i === 4 || i === 8 ? '-' : '') + a[v % a.length]).join(''); };
  function pwReset(r, re) {
    UI.confirm(`Đặt lại mật khẩu của <b>${esc(r.userName || '')}</b>? Mật khẩu hiện tại sẽ không dùng được nữa.`, () => A().getAct('User/ResetPassword', { id: r.id }).then(x => {
      if (!x.ok) return;
      const temp = typeof x.data === 'string' ? x.data : '', at = new Date(), exp = new Date(at.getTime() + 24 * 3600e3);
      re && re();
      if (!temp) { UI.toast('Đã đặt lại mật khẩu', 'ok'); return; }
      UI.modal({ title: 'Đã đặt lại mật khẩu', size: 'sm', foot: false, body: `${who(r)}
        <div class="pw-temp"><div class="small muted">Mật khẩu tạm – chỉ hiện một lần</div><div class="row-flex" style="gap:8px;align-items:center"><code class="pw-code" id="pwTemp">${esc(temp)}</code><button type="button" class="btn sm" id="pwCopy">Sao chép</button></div>
        <div class="small muted mt">Hết hạn sau 24 giờ (${esc(dmhm(exp))}). Mật khẩu cũ không còn dùng được.</div></div>
        <div class="pw-choice"><button type="button" class="pw-opt primary" id="pwNow"><b>Đổi mật khẩu hộ ngay</b><small>Người dùng đang ở đây, không tự đổi được</small></button>
        <button type="button" class="pw-opt" id="pwBot" ${r.botLinked ? '' : 'disabled'}><b>Gửi qua bot</b><small>${r.botLinked ? 'Người dùng tự đăng nhập và đổi' : 'Chưa liên kết bot – đưa trực tiếp cho người dùng'}</small></button></div>`,
        onMount: (m, close) => {
          m.closest('.modal').classList.add('pw-modal');
          m.querySelector('#pwCopy').onclick = () => (navigator.clipboard ? navigator.clipboard.writeText(temp) : Promise.reject()).then(() => UI.toast('Đã sao chép mật khẩu tạm', 'ok'), () => UI.toast('Trình duyệt không cho sao chép – chọn và chép tay', 'warn'));
          m.querySelector('#pwNow').onclick = () => { close(); pwOnBehalf(r, re, temp, at); };
          m.querySelector('#pwBot').onclick = () => Store.act('User/SendTempPassword', { json: { id: r.id, tempPassword: temp } }).then(s => { if (s.ok) { UI.toast(esc((s.res && s.res.responseMessage) || 'Đã gửi qua bot'), 'ok'); close(); } });
        },
      });
    }), { danger: true, ok: 'Đặt lại mật khẩu' });
  }
  /** temp có sẵn (vừa đặt lại) → tự điền; mở từ menu → admin phải nhập mật khẩu tạm. */
  function pwOnBehalf(r, re, temp, at) {
    UI.modal({ title: 'Đổi mật khẩu hộ', size: 'sm', foot: `<button class="btn" data-close>Quay lại</button><button class="btn primary" id="pwSave" disabled>Lưu mật khẩu mới</button>`, body: `${who(r)}
      ${temp ? `<div class="notice ok small">Dùng mật khẩu tạm vừa đặt lại lúc ${esc(hm(at))} – đã tự điền.</div>` : `<div class="field"><label>Mật khẩu tạm <span class="req">*</span></label><input class="input" id="pwTmp" type="text" autocomplete="off" spellcheck="false" placeholder="Mật khẩu tạm đã cấp cho người dùng"><span class="small muted">Nhập sai 5 lần trong 15 phút → tạm khóa thao tác đổi hộ 15 phút.</span></div>`}
      <div class="field"><label>Mật khẩu mới <span class="req">*</span></label><div class="row-flex" style="gap:6px;flex-wrap:nowrap"><input class="input" id="pwNew" type="password" autocomplete="new-password" style="flex:1;min-width:0"><button type="button" class="btn sm" id="pwShow">Hiện</button><button type="button" class="btn sm" id="pwGen">Tạo ngẫu nhiên</button></div>
        <div class="pw-rules"><span data-rule="len">Từ 8 ký tự</span><span data-rule="user">Khác tên đăng nhập</span><span data-rule="temp">Khác mật khẩu tạm</span></div></div>
      <div class="field"><label>Nhập lại mật khẩu mới <span class="req">*</span></label><input class="input" id="pwNew2" type="password" autocomplete="new-password"><span class="err hide" id="pwMis">Hai ô mật khẩu chưa khớp</span></div>
      <label class="pw-force"><input type="checkbox" id="pwForce" checked><span><b>Bắt đổi lại khi đăng nhập lần đầu</b><small>Nên bật. Chỉ tắt khi người dùng không tự đổi được – quản trị sẽ biết mật khẩu này.</small></span></label>
      <div class="small muted mt">Thao tác được ghi nhật ký.${r.botLinked ? ' Người dùng nhận tin báo qua bot.' : ''}</div>`,
      onMount: (m, close) => {
        m.closest('.modal').classList.add('pw-modal');
        const $ = s => m.querySelector(s), tmp = () => temp || ($('#pwTmp') ? $('#pwTmp').value : '');
        const check = () => {
          const v = $('#pwNew').value, ok = { len: v.length >= 8, user: !!v && v.toLowerCase() !== String(r.userName || '').toLowerCase(), temp: !!v && v !== tmp() };
          Object.entries(ok).forEach(([k, g]) => $(`[data-rule="${k}"]`).classList.toggle('ok', g));
          const same = v === $('#pwNew2').value; $('#pwMis').classList.toggle('hide', same || !$('#pwNew2').value);
          $('#pwSave').disabled = !(ok.len && ok.user && ok.temp && same && tmp());
        };
        m.querySelectorAll('input').forEach(i => i.oninput = check);
        $('#pwShow').onclick = () => { const t = $('#pwNew').type === 'password' ? 'text' : 'password'; $('#pwNew').type = t; $('#pwNew2').type = t; $('#pwShow').textContent = t === 'text' ? 'Ẩn' : 'Hiện'; };
        $('#pwGen').onclick = () => { const p = randomPw(); $('#pwNew').value = p; $('#pwNew2').value = p; $('#pwNew').type = $('#pwNew2').type = 'text'; $('#pwShow').textContent = 'Ẩn'; check(); };
        $('#pwSave').onclick = () => {
          const force = $('#pwForce').checked; $('#pwSave').disabled = true;
          Store.act('User/ChangePasswordOnBehalf', { json: { id: r.id, tempPassword: tmp(), newPassword: $('#pwNew').value, requireChangeAtLogin: force } }).then(x => {
            if (!x.ok) { check(); return; }
            close(); temp = null; re && re();
            const d = x.data || {};
            UI.modal({ title: 'Đã đổi mật khẩu hộ', size: 'sm', foot: '<button class="btn primary" data-close>Xong</button>', body: `${who(r)}
              <p>${esc(r.fullName || r.userName || '')} đăng nhập bằng mật khẩu mới.${d.requireChangeAtLogin ? ` Lần đăng nhập đầu sẽ được yêu cầu đổi lại${d.expires ? ' (hạn ' + esc(dmhm(d.expires)) + ')' : ''}.` : ''}</p>
              <div class="small muted">Mật khẩu tạm đã hủy. Nhật ký: ${esc((Store.user && (Store.user.fullName || Store.user.userName)) || 'quản trị')} · ${esc(dmhm(new Date()))} · đổi hộ · bắt đổi lại: ${d.requireChangeAtLogin ? 'có' : 'không'}${d.notifiedByBot ? ' · đã báo người dùng qua bot' : ''}.</div>`,
              onMount: mm => mm.closest('.modal').classList.add('pw-modal') });
          });
        };
        check();
      },
    });
  }
  function run(k, r, re) {
    const name = esc(r.userName || ''), row = { Id: r.id, UserName: r.userName };
    if (k === 'eff' && A().openUserPermission) return A().openUserPermission(row);
    if (k === 'grp' && A().assignGroups) return Store.reload(['UserGroup']).then(() => A().assignGroups(row));
    if (k === 'log') return APP.go('adm-access-log?user=' + r.id);
    if (k === 'reset') return pwReset(r, re);
    if (k === 'onbehalf') return pwOnBehalf(r, re, null, null);
    if (k === 'lock') return UI.confirm(r.isActive ? `Khóa tài khoản <b>${name}</b>?` : `Mở khóa tài khoản <b>${name}</b>?`, () => A().getAct('User/SaveIsActive', { id: r.id }, { tables: ['User'] }).then(x => { if (x.ok) { UI.toast(r.isActive ? 'Đã khóa' : 'Đã mở khóa', 'ok'); re(); } }), { danger: r.isActive, ok: r.isActive ? 'Khóa' : 'Mở khóa' });
  }
  function detail(r, canEdit, admin, re) {
    UI.drawer({ title: esc(r.userName || ''), sub: esc(r.fullName || (r.kind === 'SYSTEM' ? 'Tài khoản hệ thống' : '')), width: 640, tabs: [
      { label: 'Thông tin', html: `<div class="kv"><div><label>Loại</label><span>${r.kind === 'EMPLOYEE' ? 'Nhân viên' : r.kind === 'OTHER' ? 'Không phải nhân viên' : r.kind === 'SYSTEM' ? 'Hệ thống' : 'Khách hàng'}${r.isAdmin ? ' · quản trị' : ''}</span></div><div><label>Trạng thái</label><span>${esc((ST[r.status] || ST.ACTIVE)[0])}</span></div><div><label>Nhân viên</label><span>${esc([r.employeeCode, r.fullName].filter(Boolean).join(' · ') || '–')}</span></div><div><label>Chức vụ · đơn vị</label><span>${esc([r.positionName, r.unitName].filter(Boolean).join(' · ') || '–')}</span></div><div><label>Truy cập gần nhất</label><span>${r.lastAccess ? U.dt(r.lastAccess) : 'chưa đăng nhập'}</span></div><div><label>Bot</label><span>${r.botLinked ? 'Đã liên kết' : 'Chưa liên kết'}</span></div></div><div class="row-flex mt" style="gap:6px"><a class="btn sm" href="${APP.href('adm-access-log?user=' + r.id)}">Lịch sử truy cập</a></div>` },
      { label: 'Nhóm & quyền', html: p => { setTimeout(() => { const b = p.querySelector('#dEff'); if (b) b.onclick = () => run('eff', r, re); }); return `<div>${(r.listGroup || []).map(g => UI.tag(g, 'blue')).join(' ') || 'Chưa có nhóm'}</div><button class="btn sm mt" id="dEff">Xem quyền hiệu lực</button>`; } },
      { label: 'Lịch sử', html: p => (UI.history ? UI.history('User', r.id, p) : '') },
    ] });
  }
  function pending(body, re) {
    Store.query('User/GetPendingRequests').then(x => {
      if (!body.isConnected) return;
      if (!x.ok) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được')}</div>`; return; }
      const rows = x.list || [];
      body.innerHTML = rows.length ? `<div style="display:grid;grid-template-columns:repeat(auto-fill,minmax(320px,1fr));gap:12px">${rows.map(r => `<div class="card panel" style="margin:0"><div class="spread"><b>${esc(r.employeeName || '')}</b>${UI.tag(r.typeName || '', r.businessType === 'USER_ACCOUNT_CREATE' ? 'blue' : r.businessType === 'USER_ACCOUNT_REOPEN' ? 'green' : 'orange')}</div>
        <div class="small muted">${esc([r.employeeCode, r.positionName, r.unitName].filter(Boolean).join(' · '))}</div>${r.userName ? `<div class="small mt">Tên đăng nhập: <b class="mono">${esc(r.userName)}</b></div>` : ''}<div class="small mt">Người gửi ${esc(r.requestedByName || '')} · ${U.dt(r.requestedAt)} · ${esc(r.requestNo || '')}</div>
        <div class="small mt">${r.businessType === 'USER_ACCOUNT_GROUP' ? `Nhóm mới: ${(r.listGroup || []).map(g => UI.tag(gName(g), 'blue')).join(' ')}<br>Nhóm cũ: ${(r.listPreviousGroup || []).map(g => UI.tag(gName(g), '')).join(' ') || '–'}` : `Nhóm gợi ý: ${(r.listGroup || []).map(g => UI.tag(gName(g), 'blue')).join(' ') || '<span class="muted">chưa cấu hình</span>'}`}</div>
        ${r.businessType === 'USER_ACCOUNT_CREATE' && !r.botLinked ? '<div class="small warn mt">Chưa liên kết bot – IT xem mật khẩu tạm 1 lần sau khi duyệt.</div>' : ''}
        ${r.canApprove ? `<div class="row-flex mt" style="gap:6px"><button class="btn sm" data-chg="${r.approvalId}">Đổi nhóm & duyệt</button><button class="btn sm danger" data-rj="${r.approvalId}">Từ chối</button><button class="btn sm primary" data-ok="${r.approvalId}">${r.businessType === 'USER_ACCOUNT_CREATE' ? 'Duyệt & tạo' : 'Duyệt'}</button></div>` : '<div class="small muted mt">Bạn chỉ xem – không có quyền duyệt tài khoản.</div>'}</div>`).join('')}</div>` : '<div class="card panel empty">Không có yêu cầu tài khoản nào đang chờ.</div>';
      const decide = (id, approve, note, proposal) => Store.act('ApprovalRequest/Decide', { form: Object.assign({ Id: id, Approve: approve, Note: note || '' }, proposal ? { Proposal: proposal } : {}), tables: ['User', 'ApprovalRequest'] }).then(r => {
        if (!r.ok) return; const d = r.data || {}; UI.toast(esc(r.res && r.res.responseMessage || 'Đã xử lý'), 'ok');
        const pw = d.temporaryPassword || (d.result && d.result.temporaryPassword); if (pw && A().showTempPassword) A().showTempPassword(esc(d.userName || ''), pw); re(); });
      body.querySelectorAll('[data-ok]').forEach(b => b.onclick = () => decide(b.dataset.ok, true));
      body.querySelectorAll('[data-rj]').forEach(b => b.onclick = () => UI.confirm('Từ chối yêu cầu tài khoản?', note => decide(b.dataset.rj, false, note), { ok: 'Từ chối', danger: true, input: 'Lý do', required: true }));
      // UI-6.55 (D-150 c, f): đổi tên đăng nhập (yêu cầu cấp tài khoản) + nhóm theo khối trước khi duyệt.
      body.querySelectorAll('[data-chg]').forEach(b => b.onclick = () => { const r = rows.find(z => z.approvalId === b.dataset.chg), create = r.businessType === 'USER_ACCOUNT_CREATE'; let gp = null;
        UI.modal({ title: 'Đổi nhóm & duyệt – ' + esc(r.employeeName || ''), size: 'md', body: `${create ? `<div class="field mb"><label for="cgU">Tên đăng nhập</label><input class="input mono" id="cgU" value="${esc(r.userName || '')}" style="max-width:240px"><span class="small" id="cgUm"></span></div>` : ''}<div class="field"><label>Nhóm quyền</label><div id="cgP"></div></div>`,
          foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="cgGo">Duyệt với thay đổi</button>',
          onMount: (m, close) => { gp = APP.groupPick.mount(m.querySelector('#cgP'), { selected: r.listGroup || [] });
            const u = m.querySelector('#cgU'), um = m.querySelector('#cgUm'); let t;
            if (u) u.oninput = () => { clearTimeout(t); t = setTimeout(() => Store.query('User/CheckUserName', { userName: u.value.trim().toLowerCase(), employeeId: r.employeeId }).then(x => { const c = x.data || {}; const same = u.value.trim().toLowerCase() === (r.userName || ''); um.className = 'small ' + (same || c.ok ? 'up' : 'bad'); um.textContent = same ? 'Giữ tên đề xuất' : c.message || ''; }), 300); };
            m.querySelector('#cgGo').onclick = () => { const g = gp.codes(); if (!g.length) return UI.toast('Chọn ít nhất 1 nhóm', 'err'); const un = u ? u.value.trim().toLowerCase() : null; close(); decide(r.approvalId, true, '', JSON.stringify(un ? { Groups: g, UserName: un } : { Groups: g })); }; } }); });
    });
  }
  // ---------- UI-6.49 (7): trang chi tiết tài khoản toàn màn (#/adm-user-detail?id=) – User/GetOverview, quyền theo adm-user ----------
  const D = APP.D360;
  if (D && D.page) {
    const kindVi = k => k === 'EMPLOYEE' ? 'Nhân viên' : k === 'OTHER' ? 'Không phải nhân viên' : k === 'SYSTEM' ? 'Hệ thống' : 'Khách hàng';
    const dt = v => (v ? U.dt(v) : '–');
    D.page({
      id: 'adm-user-detail', screen: 'adm-user', table: 'User', kind: 'profile', nav: true, // DMTC-4.4: ‹ n / N › theo danh sách tài khoản đang lọc
      api: 'User/GetOverview', resource: 'User', approval: false, related: false, docs: false,
      head: x => {
        const a = x.account || {}, st = ST[a.status] || ST.ACTIVE, canEdit = D.can('adm-user', 'edit'), admin = A().isAdmin && A().isAdmin();
        return {
          title: a.userName || 'Tài khoản', no: a.userName, avatarCls: 'person',
          tags: [UI.tag(st[0], st[1]), UI.tag(kindVi(a.kind), 'blue')].concat(a.isAdmin ? [UI.tag('quản trị', 'purple')] : []),
          meta: [a.fullName && esc(a.fullName), esc([a.employeeCode, a.positionName, a.unitName].filter(Boolean).join(' · ')), a.lastAccess ? 'Truy cập ' + esc(dt(a.lastAccess)) : 'Chưa đăng nhập'],
          buttons: [
            { act: 'grp', icon: 'users', label: 'Đổi nhóm quyền', ok: canEdit, primary: true },
            { act: 'lock', icon: 'lock', label: a.isActive ? 'Khóa' : 'Mở khóa', ok: canEdit },
            { act: 'reset', icon: 'key', label: 'Đặt lại mật khẩu', ok: !!admin && !(Store.user && Store.user.id === a.id) },
            { act: 'onbehalf', icon: 'key', label: 'Đổi mật khẩu hộ', ok: !!admin && !!a.tempPasswordActive && !(Store.user && Store.user.id === a.id) },
          ],
          more: [x.employeeId && D.can('adm-employee') ? '<button data-h="emp">Hồ sơ nhân viên</button>' : ''],
        };
      },
      kpis: x => {
        const a = x.account || {};
        return UI.kpi('Nhóm quyền', U.num((a.listGroup || []).length), (a.listGroup || []).slice(0, 2).join(', '), 'users', (a.listGroup || []).length ? 'blue' : 'red')
          + UI.kpi('Truy cập 30 ngày', U.num(x.accessCount30d || 0), a.lastAccess ? 'gần nhất ' + dt(a.lastAccess) : 'chưa đăng nhập', 'history', 'green')
          + UI.kpi('Bot Telegram', (x.listBot || []).some(b => b.status === 'Đang liên kết') ? 'Đã liên kết' : 'Chưa', '', 'bot', (x.listBot || []).length ? 'green' : 'orange')
          + UI.kpi('Trạng thái', (ST[a.status] || ST.ACTIVE)[0], a.inactiveDays != null && a.inactiveDays >= 60 ? U.num(a.inactiveDays) + ' ngày chưa đăng nhập' : '', 'shield', a.status === 'RESIGNED_OPEN' ? 'red' : a.isActive ? 'green' : '');
      },
      overview: (box, x) => {
        const a = x.account || {};
        box.innerHTML = D.split(
          D.block('Thông tin tài khoản', D.kv([['Tên đăng nhập', '<span class="mono">' + esc(a.userName || '') + '</span>'], ['Loại', kindVi(a.kind) + (a.isAdmin ? ' · quản trị' : '')],
            ['Trạng thái', esc((ST[a.status] || ST.ACTIVE)[0])], ['Người dùng', esc(a.fullName || '')], ['Mã nhân viên', esc(a.employeeCode || '')], ['Chức vụ', esc(a.positionName || '')],
            ['Đơn vị', esc(a.unitName || '')], ['Truy cập gần nhất', esc(dt(a.lastAccess))]])),
          D.block('Nhóm quyền', (a.listGroup || []).map(g => UI.tag(g, 'blue')).join(' ') || '<span class="bad">Chưa có nhóm</span>'));
      },
      tabs: [
        { label: 'Nhóm & quyền hiệu lực', render: (box, x) => {
          box.innerHTML = '<div class="card panel"><div class="small muted mb">Cộng dồn quyền của mọi nhóm tài khoản thuộc về' + ((x.account || {}).isAdmin ? ' – tài khoản quản trị có mọi quyền' : '') + '.</div><div data-perm>' + D.loading + '</div></div>';
          Store.query('UserRole/GetByUserId', { userId: (x.account || {}).id }).then(r => { const p = box.querySelector('[data-perm]'); if (!p) return; p.innerHTML = r.ok && A().permTable ? A().permTable((r.data || {}).listMenu) : D.failBox(r.message || 'Không tải được quyền'); });
        } },
        { label: 'Truy cập', render: (box, x) => {
          box.innerHTML = D.block('30 lần truy cập gần nhất', D.table(x.listAccess || [], [{ label: 'Thời điểm', html: r => esc(dt(r.at)) }, { label: 'Địa chỉ IP', html: r => '<span class="mono">' + esc(r.ip || '') + '</span>' }, { label: 'Thiết bị', html: r => esc(r.device || '') }]),
            D.can('adm-access-log') ? '<a href="' + APP.href('adm-access-log?user=' + encodeURIComponent((x.account || {}).id)) + '">Nhật ký truy cập đầy đủ</a>' : '');
        } },
        { label: 'Bot', render: (box, x) => {
          box.innerHTML = D.block('Liên kết bot Telegram', D.table(x.listBot || [], [{ label: 'Kênh', html: r => esc(r.channel || '') }, { label: 'Tài khoản Telegram', html: r => esc(r.username ? '@' + r.username : r.displayName || '') },
            { label: 'Trạng thái', html: r => UI.tag(r.status || '', r.status === 'Đang liên kết' ? 'green' : '') }, { label: 'Liên kết lúc', html: r => esc(dt(r.linkedAt)) }, { label: 'Dùng gần nhất', html: r => esc(dt(r.lastSeenAt)) }]));
        } },
      ],
      onAct: (act, x, id, reload) => {
        const a = x.account || {}, row = Object.assign({}, a, { id: a.id });
        if (act === 'emp' && x.employeeId) return APP.go('adm-employee-360?id=' + encodeURIComponent(x.employeeId));
        if (act === 'grp' || act === 'lock' || act === 'reset' || act === 'onbehalf') run(act, row, reload);
      },
    });
  }
})();

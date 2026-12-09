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
  const st = { tab: 'list', type: '', status: '', group: '', unit: '', q: '', flag: '', conflict: false, sel: new Set() };
  const base = APP.SCREENS['adm-user'];
  const A = () => APP.adminAcc || {};
  // UI-6.43 (D-124): yêu cầu tài khoản lưu MÃ nhóm – hiện tên tiếng Việt.
  const gName = c => { const g = Store.rows('UserGroup').find(x => !x.IsDeleted && (x.Code === c || x.Name === c)); return g ? g.Name : c; };
  const ST = { ACTIVE: ['Hoạt động', 'green'], MUST_CHANGE: ['Phải đổi mật khẩu', 'orange'], LOCKED: ['Đã khóa', ''], RESIGNED_OPEN: ['Nghỉ việc – còn mở', 'red'] };

  APP.register('adm-user', (el, f, p) => {
    if (!Store.isLive) return base(el, f, p);
    if (p && p.tab === 'pending') st.tab = 'pending';
    const re = () => APP.SCREENS['adm-user'](el, f, {});
    const canEdit = Store.perm('adm-user').edit !== false, canAdd = Store.perm('adm-user').add !== false, admin = A().isAdmin && A().isAdmin();
    Promise.all([Store.ensure('UserGroup'), Store.ensure('OrganizationUnit'), Store.ensure('Employee')]).then(() => {
      if (!el.isConnected) return;
      el.innerHTML = APP.header(f, canAdd ? `<button class="btn primary" id="acNew">${I('plus')} Tạo tài khoản</button>` : '', { noNote: true })
        + `<div id="acKpi" class="kpis"></div><div class="tabs c360-tabs mb"><button class="tab ${st.tab === 'list' ? 'active' : ''}" data-at="list">Tài khoản</button><button class="tab ${st.tab === 'pending' ? 'active' : ''}" data-at="pending">Chờ IT xử lý <span id="acPend"></span></button></div><div id="acBody"><div class="card panel small muted">Đang tải…</div></div>`;
      el.querySelectorAll('[data-at]').forEach(b => b.onclick = () => { st.tab = b.dataset.at; re(); });
      const nb = el.querySelector('#acNew'); if (nb) nb.onclick = () => APP.accountCreate({ mode: 'create', onDone: re });
      // ROLE-MULTI-1.3 (D-163 l): tài khoản đang có cặp vai trò xung đột (User/GetRoleConflicts) → chip lọc + nhãn ở cột Nhóm quyền.
      Promise.all([Store.query('User/GetList', { type: st.type || null, status: st.status || null, groupId: st.group || null, organizationUnitId: st.unit || null, keyword: st.q || null, flag: st.flag || null }), Store.query('User/GetRoleConflicts', {})]).then(([x, cf]) => {
        const conf = new Map(((cf && cf.ok && cf.res && cf.res.listData) || []).map(c => [c.userId, c.listConflict || []]));
        if (!el.isConnected) return;
        const d = (x.ok && x.data) || {};
        const kp = (l, v, s, i, c, k) => UI.kpi(l, v, s, i, c).replace('<article ', k ? `<article data-k="${k}" style="cursor:pointer" ` : '<article ');
        el.querySelector('#acKpi').innerHTML = kp('Đang hoạt động', U.num(d.active || 0), `${U.num(d.activeEmployee || 0)} nhân viên · ${U.num(d.activeSystem || 0)} hệ thống`, 'users', 'green')
          + kp('Chờ IT xử lý', U.num(d.pendingIt || 0), '', 'clock', d.pendingIt ? 'orange' : 'green', 'pending')
          + kp('Nghỉ việc nhưng còn mở', U.num(d.resignedOpen || 0), d.resignedOpen ? 'bấm để khóa ngay' : '', 'alert', d.resignedOpen ? 'red' : 'green', 'resigned')
          + kp(`Không đăng nhập ${U.num(d.inactiveWarnDays || 60)} ngày`, U.num(d.inactiveLong || 0), 'bấm để lọc', 'history', 'purple', 'inactive');
        el.querySelector('#acPend').textContent = d.pendingIt ? '· ' + U.num(d.pendingIt) : '';
        el.querySelector('[data-k="pending"]').onclick = () => { st.tab = 'pending'; re(); };
        el.querySelector('[data-k="inactive"]').onclick = () => { st.flag = st.flag === 'INACTIVE_LONG' ? '' : 'INACTIVE_LONG'; st.tab = 'list'; re(); };
        el.querySelector('[data-k="resigned"]').onclick = () => {
          const ids = (d.listItem || []).filter(r => r.status === 'RESIGNED_OPEN').map(r => r.id);
          if (!d.resignedOpen) return;
          if (!canEdit || !ids.length) { st.flag = 'RESIGNED_ACTIVE'; st.tab = 'list'; return re(); }
          UI.confirm(`Khóa ngay <b>${U.num(ids.length)}</b> tài khoản của nhân viên đã nghỉ việc?`, () => Store.act('User/LockMany', { json: { userIds: ids }, tables: ['User'] }).then(r => { if (r.ok) { UI.toast(esc(r.res && r.res.responseMessage || 'Đã khóa'), 'ok'); re(); } }), { ok: 'Khóa ngay', danger: true });
        };
        if (st.tab === 'pending') return pending(el.querySelector('#acBody'), re);
        list(el.querySelector('#acBody'), d, re, canEdit, admin, conf);
      });
    });
  });

  function list(body, d, re, canEdit, admin, conf = new Map()) {
    const rows = (d.listItem || []).filter(r => !st.conflict || conf.has(r.id)), groups = Store.rows('UserGroup').filter(g => !g.IsDeleted && g.GroupBlock !== 'LEGACY').sort((a, b) => String(a.Name).localeCompare(String(b.Name)));
    const chip = (k, l) => `<button class="chip ${st.type === k ? 'active' : ''}" data-ty="${k}">${l}</button>`;
    body.innerHTML = `<div class="card panel"><div class="row-flex mb" style="gap:8px;flex-wrap:wrap">${chip('', 'Tất cả')}${chip('EMPLOYEE', 'Nhân viên')}${chip('SYSTEM', 'Hệ thống')}${conf.size ? `<button class="chip ${st.conflict ? 'active' : ''}" id="acCf">Có cặp xung đột · ${U.num(conf.size)}</button>` : ''}
      <select class="select" id="acSt" style="width:auto"><option value="">Mọi trạng thái</option>${Object.entries(ST).map(([k, v]) => `<option value="${k}" ${st.status === k ? 'selected' : ''}>${v[0]}</option>`).join('')}</select>
      <select class="select" id="acGr" style="width:auto"><option value="">Mọi nhóm quyền</option>${groups.map(g => `<option value="${g.Id}" ${st.group === g.Id ? 'selected' : ''}>${esc(g.Name || '')}</option>`).join('')}</select>
      <span id="acUnit"></span><input class="input" id="acQ" placeholder="Tên đăng nhập, họ tên, mã NV" value="${esc(st.q)}" style="width:220px">${st.flag ? `<button class="chip active" id="acFx">${st.flag === 'INACTIVE_LONG' ? 'Lâu không đăng nhập' : 'Nghỉ việc còn mở'} ✕</button>` : ''}</div><div id="acBar"></div>
      <style>.ac-n{display:none}@media(max-width:767.98px){.ac-w{display:none}.ac-n{display:block}}</style><div class="ac-w table-wrap"><table class="table dc-table"><thead><tr><th style="width:28px"></th><th>Tên đăng nhập</th><th>Người dùng</th><th>Nhóm quyền</th><th>Truy cập gần nhất</th><th>Bot</th><th>Trạng thái</th><th></th></tr></thead><tbody>${rows.map(r => {
        const s = ST[r.status] || ST.ACTIVE, warn = r.isActive && (r.inactiveDays == null || r.inactiveDays >= (d.inactiveWarnDays || 60));
        const who = r.kind === 'EMPLOYEE' ? `<b>${esc(r.fullName || '')}</b><div class="small muted">${esc([r.employeeCode, r.positionName, r.unitName].filter(Boolean).join(' · '))}</div>${r.employeeStatus === 'Resigned' ? '<div class="small bad">đã nghỉ việc</div>' : r.employeeStatus === 'Inactive' ? '<div class="small warn">tạm nghỉ</div>' : ''}`
          : r.kind === 'CUSTOMER' ? '<span class="muted">Tài khoản khách hàng</span>' : `<span class="muted">Tài khoản hệ thống</span>${r.fullName ? `<div class="small">${esc(r.fullName)}</div>` : ''}${r.isAdmin ? ' ' + UI.tag('quản trị', 'purple') : ''}`;
        return `<tr data-row="${r.id}" style="cursor:pointer"><td><input type="checkbox" data-ck="${r.id}" ${st.sel.has(r.id) ? 'checked' : ''} aria-label="Chọn"></td><td class="mono">${esc(r.userName || '')}</td><td>${who}</td><td>${(r.listGroup || []).map(g => `<span class="tag" style="margin:1px">${esc(g)}</span>`).join('') || '<span class="bad small">chưa có nhóm</span>'}${conf.has(r.id) ? `<div class="small warn" title="${esc(conf.get(r.id).join('; '))}">${I('alert')} Kiêm nhiệm xung đột</div>` : ''}</td>
          <td>${r.lastAccess ? U.dt(r.lastAccess) : '<span class="muted">chưa đăng nhập</span>'}${warn && r.inactiveDays != null ? `<div class="small warn">${U.num(r.inactiveDays)} ngày</div>` : ''}</td><td>${r.botLinked ? UI.tag('Đã liên kết', 'green') : '<span class="muted small">Chưa</span>'}</td><td>${UI.tag(s[0], s[1])}</td><td><button class="btn xs" data-op="${r.id}">Thao tác ▾</button></td></tr>`;
      }).join('') || '<tr><td colspan="8" class="empty">Không có tài khoản khớp bộ lọc.</td></tr>'}</tbody></table></div>
      <div class="ac-n">${rows.map(r => `<div class="card" style="padding:10px;margin-bottom:8px" data-row="${r.id}"><div class="spread"><b>${esc(r.fullName || r.userName || '')}${conf.has(r.id) ? `<span class="small warn" style="display:block;font-weight:400">Kiêm nhiệm xung đột</span>` : ''}</b>${UI.tag((ST[r.status] || ST.ACTIVE)[0], (ST[r.status] || ST.ACTIVE)[1])}</div><div class="small muted">${esc(r.userName || '')} · ${r.lastAccess ? U.dt(r.lastAccess) : 'chưa đăng nhập'}</div><button class="btn xs mt" data-op="${r.id}">Thao tác ▾</button></div>`).join('')}</div></div>`;
    body.querySelectorAll('[data-ty]').forEach(b => b.onclick = () => { st.type = b.dataset.ty; APP.refresh(); });
    body.querySelector('#acSt').onchange = e => { st.status = e.target.value; APP.refresh(); };
    body.querySelector('#acGr').onchange = e => { st.group = e.target.value; APP.refresh(); };
    if (APP.unitPicker) APP.unitPicker(body.querySelector('#acUnit'), { value: st.unit, placeholder: 'Mọi đơn vị', onChange: v => { st.unit = v; APP.refresh(); } });
    let tq; body.querySelector('#acQ').oninput = e => { clearTimeout(tq); tq = setTimeout(() => { st.q = e.target.value; APP.refresh(); }, 350); };
    const cfb = body.querySelector('#acCf'); if (cfb) cfb.onclick = () => { st.conflict = !st.conflict; APP.refresh(); };
    const fx = body.querySelector('#acFx'); if (fx) fx.onclick = () => { st.flag = ''; APP.refresh(); };
    const bar = () => { const b = body.querySelector('#acBar'), n = st.sel.size; b.innerHTML = n && canEdit ? `<div class="notice info mb" style="display:flex;gap:8px;align-items:center;flex-wrap:wrap"><span>Đã chọn ${U.num(n)} tài khoản</span><button class="btn sm" data-bk="add">Thêm nhóm quyền</button><button class="btn sm" data-bk="rm">Bỏ nhóm quyền</button><button class="btn sm danger" data-bk="lock">Khóa</button><button class="btn sm" data-bk="clr">Bỏ chọn</button></div>` : '';
      b.querySelectorAll('[data-bk]').forEach(x => x.onclick = () => bulk(x.dataset.bk)); };
    const bulk = k => {
      const ids = [...st.sel];
      if (k === 'clr') { st.sel.clear(); body.querySelectorAll('[data-ck]').forEach(c => { c.checked = false; }); return bar(); }
      if (k === 'lock') return UI.confirm(`Khóa <b>${U.num(ids.length)}</b> tài khoản? (bỏ qua tài khoản của bạn và quản trị cuối cùng)`, () => Store.act('User/LockMany', { json: { userIds: ids }, tables: ['User'] }).then(r => { if (r.ok) { done(r); } }), { ok: 'Khóa', danger: true });
      let gp = null;
      UI.modal({ title: k === 'add' ? 'Thêm nhóm quyền' : 'Bỏ nhóm quyền', sub: `${U.num(ids.length)} tài khoản`, size: 'md',
        body: `<div id="bgP"></div>${k === 'rm' ? '<div class="small muted mt">Tài khoản sẽ hết nhóm nếu bỏ thì được giữ nguyên và liệt kê.</div>' : ''}`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="bgGo">Lưu</button>',
        onMount: (m, close) => { gp = APP.groupPick.mount(m.querySelector('#bgP'), { value: 'id', open: true, withSystem: admin }); m.querySelector('#bgGo').onclick = () => { const g = gp.ids(); if (!g.length) return UI.toast('Chọn nhóm quyền', 'err');
          Store.act('User/SetGroupsMany', { json: k === 'add' ? { userIds: ids, addGroupIds: g } : { userIds: ids, removeGroupIds: g }, tables: ['UserClaim'] }).then(r => { if (r.ok) { close(); done(r); } }); }; } });
    };
    const done = r => { const sk = (r.data && r.data.listSkipped) || []; UI.toast(esc(r.res && r.res.responseMessage || 'Đã cập nhật') + (sk.length ? '<br><span class="small">' + sk.slice(0, 4).map(esc).join('<br>') + '</span>' : ''), sk.length ? 'warn' : 'ok'); st.sel.clear(); re(); };
    body.querySelectorAll('[data-ck]').forEach(c => { c.onclick = e => e.stopPropagation(); c.onchange = () => { c.checked ? st.sel.add(c.dataset.ck) : st.sel.delete(c.dataset.ck); bar(); }; });
    body.querySelectorAll('[data-op]').forEach(b => b.onclick = e => { e.stopPropagation(); ops(rows.find(r => r.id === b.dataset.op), canEdit, admin, re); });
    // UI-6.49 (7) (QĐ-63, D-123 c): bấm dòng → trang chi tiết tài khoản toàn màn (Ctrl / chuột giữa → tab mới).
    body.querySelectorAll('[data-row]').forEach(tr => tr.onclick = e => {
      if (e.target.closest('input,button,a,select')) return;
      const url = APP.href('adm-user-detail?id=' + encodeURIComponent(tr.dataset.row));
      if (e.ctrlKey || e.metaKey) return window.open(url, '_blank');
      APP._back = { screen: 'adm-user', hash: location.hash, scroll: window.scrollY };
      location.hash = url;
    });
    bar();
  }
  function ops(r, canEdit, admin, re) {
    const me = Store.user && Store.user.id === r.id;
    // ACC-PW-1 (D-157 a): Đặt lại / Đổi mật khẩu hộ chỉ quản trị, không áp cho tài khoản đang đăng nhập; Đổi hộ chỉ khi đang dùng mật khẩu tạm còn hạn.
    const acts = [['eff', 'Xem quyền hiệu lực', true], ['grp', 'Đổi nhóm quyền', canEdit], ['reset', 'Đặt lại mật khẩu', admin && !me, 'Cấp mật khẩu tạm 24 giờ'], ['onbehalf', 'Đổi mật khẩu hộ', admin && !me && r.tempPasswordActive, 'Tài khoản đang dùng mật khẩu tạm'], ['log', 'Lịch sử truy cập', true], ['lock', r.isActive ? 'Khóa' : 'Mở khóa', canEdit && !me]].filter(a => a[2]);
    UI.modal({ title: esc(r.userName || ''), sub: esc(r.fullName || ''), size: 'sm', body: `<div class="grid">${acts.map(([k, l, , d]) => `<button class="btn ${k === 'lock' && r.isActive ? 'danger' : ''} ${d ? 'pw-act' : ''}" data-a="${k}">${l}${d ? `<small>${d}</small>` : ''}</button>`).join('')}</div>`,
      onMount: (m, close) => m.querySelectorAll('[data-a]').forEach(b => b.onclick = () => { close(); run(b.dataset.a, r, re); }) });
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
      { label: 'Thông tin', html: `<div class="kv"><div><label>Loại</label><span>${r.kind === 'EMPLOYEE' ? 'Nhân viên' : r.kind === 'SYSTEM' ? 'Hệ thống' : 'Khách hàng'}${r.isAdmin ? ' · quản trị' : ''}</span></div><div><label>Trạng thái</label><span>${esc((ST[r.status] || ST.ACTIVE)[0])}</span></div><div><label>Nhân viên</label><span>${esc([r.employeeCode, r.fullName].filter(Boolean).join(' · ') || '–')}</span></div><div><label>Chức vụ · đơn vị</label><span>${esc([r.positionName, r.unitName].filter(Boolean).join(' · ') || '–')}</span></div><div><label>Truy cập gần nhất</label><span>${r.lastAccess ? U.dt(r.lastAccess) : 'chưa đăng nhập'}</span></div><div><label>Bot</label><span>${r.botLinked ? 'Đã liên kết' : 'Chưa liên kết'}</span></div></div><div class="row-flex mt" style="gap:6px"><a class="btn sm" href="${APP.href('adm-access-log?user=' + r.id)}">Lịch sử truy cập</a></div>` },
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
    const kindVi = k => k === 'EMPLOYEE' ? 'Nhân viên' : k === 'SYSTEM' ? 'Hệ thống' : 'Khách hàng';
    const dt = v => (v ? U.dt(v) : '–');
    D.page({
      id: 'adm-user-detail', screen: 'adm-user', table: 'User', kind: 'profile', api: 'User/GetOverview', resource: 'User', approval: false, related: false, docs: false,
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

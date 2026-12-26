/* UI-6.55 (D-150): tạo tài khoản – dùng chung cho màn Nhân viên, Nhân viên 360, Tài khoản (mockup docs/frontend-handoff/assets/account-create/).
 * - APP.groupPick: bộ chọn nhóm quyền theo khối (User/GetGroupOptions – không có nhóm cũ LEGACY; nhóm hệ thống SYSTEM chỉ quản trị, chỉ ở tab Tài khoản hệ thống /
 *   Đổi nhóm quyền): chip đã chọn (nhãn "theo chức vụ"), "+ Thêm / đổi nhóm" mở các khối (đóng mặc định), cảnh báo cặp lập–duyệt và > 3 nhóm.
 * - APP.accountCreate: hộp "Tạo tài khoản" 3 phần Nhân viên (ô tìm nhân viên đang làm chưa có tài khoản, tối đa 6 gợi ý, ↑↓ Enter; chọn xong thành thẻ gọn + Đổi) ·
 *   Tên đăng nhập (gợi ý "tenhodem" – User/SuggestUserName, kiểm ngay – User/CheckUserName, "Dùng gợi ý") · Nhóm quyền; mật khẩu tạm xem một lần (D-208 h).
 *   mode 'create' (IT / quản trị – User/CreateForEmployee) hoặc 'request' (Nhân sự – Employee/RequestAccount, IT duyệt). Tab Tài khoản hệ thống: chỉ quản trị, nhóm SYSTEM.
 *   ACC-OTHER (anh 20/12/2026): tab "Không phải nhân viên" – người dùng không có hồ sơ nhân viên (cộng tác viên, tư vấn, đối tác…): họ tên + SĐT +
 *   tên đăng nhập + nhóm nghiệp vụ → User/CreateForPerson (tạo thẳng, không qua duyệt; mật khẩu tạm xem một lần).
 * - APP.accountCreateBulk: "Tạo tài khoản cho n người" – bảng điền sẵn tên gợi ý (không trùng giữa dòng) + nhóm theo chức vụ, sửa từng dòng; User/CreateForEmployees
 *   (lỗi từng dòng, không tạo dở dang); mật khẩu tạm hiện một lần sau khi tạo (tải CSV được, không lưu).
 * - APP.accountImportXlsx (ACC-XLSX-1): tạo tài khoản từ Excel – tải mẫu · kiểm tra tệp (lỗi từng dòng) · tạo (User/GetAccountTemplate · ImportAccounts). */
(function () {
  const U = UTIL, esc = U.esc;
  const FORMAT = /^[a-z0-9._-]{3,30}$/, RESERVED = ['admin', 'root', 'system', 'administrator', 'support'];
  // ROLE-2 (D-202 j): bản sao BusinessRules:Roles:ConflictPairs – bỏ cặp nhóm ngừng; thêm Nhân viên bếp + Nhân viên kho (thay kho bảo quản).
  const SOD = [['SAL-SALES', 'SAL-HEAD', 'vừa sửa đơn vừa duyệt sửa đơn'], ['OPS-KIT', 'OPS-WH', 'vừa dùng hàng vừa giữ kho']];
  const cache = {};
  const isAdmin = () => !!(APP.adminAcc && APP.adminAcc.isAdmin && APP.adminAcc.isAdmin());
  const localCheck = u => !u ? 'Nhập tên đăng nhập' : !FORMAT.test(u) ? 'Chỉ chữ thường không dấu, số, dấu . _ - ; 3–30 ký tự' : RESERVED.includes(u) ? 'Tên dành riêng cho hệ thống' : null;
  let posMap = null;
  const posGroups = posId => {
    const p = posId && Store.get('Position', posId); if (!p || !posMap) return [];
    return posMap[p.Code] || posMap[String(p.Code || '').toUpperCase()] || [];
  };
  const loadPos = () => posMap ? Promise.resolve() : Promise.all([Store.ensure('Position'), Store.query('Employee/GetPositionGroups').then(x => { posMap = (x.ok && x.data) || {}; })]);
  const initial = s => (String(s || '').trim().split(/\s+/).pop() || '?').charAt(0).toUpperCase();

  // ================= Bộ chọn nhóm theo khối =================
  const GP = APP.groupPick = {
    load: (system = false) => cache[system] ? Promise.resolve(cache[system]) : Store.query('User/GetGroupOptions', { system }).then(x => (cache[system] = x.ok ? (x.list || []) : [])),
    reset: () => { Object.keys(cache).forEach(k => delete cache[k]); },
    /** host: phần tử chứa; opts: { selected: [mã | id], suggested: [mã], value: 'code' | 'id', system: bool (chỉ nhóm SYSTEM), open: bool, onChange } → { get() } */
    mount(host, opts = {}) {
      const val = opts.value === 'id' ? 'id' : 'code';
      const st = { sel: new Set((opts.selected || []).map(String)), more: !!opts.open, open: {} };
      let list = [];
      const by = v => list.find(g => String(g[val]) === String(v) || String(g.code) === String(v) || String(g.id) === String(v));
      const draw = () => {
        if (!host.isConnected) return;
        const blocks = []; list.forEach(g => { const b = blocks.find(x => x.name === (g.blockName || 'Khác')); b ? b.items.push(g) : blocks.push({ name: g.blockName || 'Khác', items: [g] }); });
        const codes = [...st.sel].map(v => (by(v) || {}).code || v);
        const sod = SOD.filter(([a, b]) => codes.includes(a) && codes.includes(b));
        host.innerHTML = `<div class="gp-chips">${[...st.sel].map(v => { const g = by(v); return `<span class="gp-chip">${esc(g ? g.name : v)}${(opts.suggested || []).includes(g ? g.code : v) ? ' <span class="gp-pos">· theo chức vụ</span>' : ''}<button type="button" data-rm="${esc(v)}" aria-label="Bỏ nhóm ${esc(g ? g.name : v)}">×</button></span>`; }).join('') || '<span class="muted small">Chưa chọn nhóm</span>'}
            <button type="button" class="btn sm" data-more>${st.more ? 'Thu gọn' : '+ Thêm / đổi nhóm'}</button></div>
          ${sod.map(([a, b, w]) => `<div class="notice warn small mt">⚠ <div><div><b>${esc((by(a) || {}).name || a)}</b> + <b>${esc((by(b) || {}).name || b)}</b>: một người ${w} – nên tách cho hai người.</div></div></div>`).join('')}
          ${st.sel.size > 3 ? '<div class="notice warn small mt">⚠ <div>Hơn 3 nhóm quyền cho một người – kiểm lại có thật cần không.</div></div>' : ''}
          ${st.more ? `<div class="gp-blocks">${blocks.map(b => { const n = b.items.filter(g => st.sel.has(String(g[val]))).length, open = st.open[b.name] !== undefined ? st.open[b.name] : false;
            return `<div class="gp-blk"><button type="button" class="gp-bh" data-blk="${esc(b.name)}" aria-expanded="${open}"><span>${open ? '▾' : '▸'} ${esc(b.name)} <span class="muted">(${b.items.length})</span></span>${n ? `<span class="tag green">đã chọn ${n}</span>` : ''}</button>
              ${open ? `<div class="gp-list">${b.items.map(g => `<label class="gp-g ${st.sel.has(String(g[val])) ? 'on' : ''}"><input type="checkbox" data-g="${esc(String(g[val]))}" ${st.sel.has(String(g[val])) ? 'checked' : ''}><span><b>${esc(g.name || g.code || '')}</b><span class="small muted" style="display:block">${esc(g.description || g.code || '')}</span></span></label>`).join('')}</div>` : ''}</div>`; }).join('') || '<div class="muted small">Không có nhóm nào để chọn.</div>'}
            ${opts.system ? '' : '<div class="small muted">Nhóm hệ thống (quản trị, tài khoản máy) không hiện ở đây – quản trị gán ở tab Tài khoản hệ thống / Đổi nhóm quyền.</div>'}</div>` : ''}`;
      };
      host.onclick = e => {
        const rm = e.target.closest('[data-rm]'), more = e.target.closest('[data-more]'), blk = e.target.closest('[data-blk]');
        if (rm) { st.sel.delete(rm.dataset.rm); draw(); opts.onChange && opts.onChange(); }
        else if (more) { st.more = !st.more; draw(); }
        else if (blk) { st.open[blk.dataset.blk] = !(st.open[blk.dataset.blk]); draw(); }
      };
      host.onchange = e => { const c = e.target.closest('[data-g]'); if (!c) return; c.checked ? st.sel.add(c.dataset.g) : st.sel.delete(c.dataset.g); draw(); opts.onChange && opts.onChange(); };
      host.innerHTML = '<span class="small muted">Đang tải nhóm quyền…</span>';
      GP.load(!!opts.system || !!opts.withSystem).then(l => {
        list = opts.system ? l.filter(g => g.block === 'SYSTEM') : opts.withSystem ? l : l.filter(g => g.block !== 'SYSTEM');
        // Giá trị truyền vào có thể là tên nhóm cũ → đổi về mã / id của danh sách.
        st.sel = new Set([...st.sel].map(v => { const g = by(v); return g ? String(g[val]) : v; }));
        draw();
      });
      return { get: () => [...st.sel], codes: () => [...st.sel].map(v => (by(v) || {}).code || v), ids: () => [...st.sel].map(v => (by(v) || {}).id).filter(Boolean), items: () => [...st.sel].map(v => by(v)).filter(Boolean), set: vals => { st.sel = new Set(vals.map(String)); draw(); } };
    },
  };

  function style() {
    if (document.getElementById('acStyle')) return;
    const s = document.createElement('style'); s.id = 'acStyle';
    s.textContent = `.gp-chips{display:flex;gap:8px;flex-wrap:wrap;align-items:center;min-height:32px}
.gp-chip{display:inline-flex;align-items:center;gap:6px;border:1px solid #B9CB9A;background:#F4F8EC;color:var(--net-green-t,#2E4410);border-radius:999px;padding:3px 6px 3px 10px;font-size:12px;font-weight:600}
.gp-chip button{border:0;background:none;color:#5E6853;font-size:15px;line-height:1;padding:0 4px;cursor:pointer}.gp-pos{font-weight:400;color:#8A5A00}
.gp-blocks{display:flex;flex-direction:column;gap:8px;margin-top:10px}.gp-blk{border:1px solid #E4E9DC;border-radius:12px;overflow:hidden}
.gp-bh{display:flex;width:100%;justify-content:space-between;align-items:center;padding:8px 12px;background:#FAFBF7;border:0;font:inherit;font-weight:600;font-size:13px;cursor:pointer;text-align:left}
.gp-list{display:grid;grid-template-columns:repeat(auto-fill,minmax(230px,1fr));gap:8px;padding:10px}
.gp-g{display:flex;gap:10px;align-items:flex-start;border:1px solid #E4E9DC;border-radius:10px;padding:9px 10px;cursor:pointer;background:#fff;margin:0}.gp-g:hover{border-color:#B9CB9A}.gp-g.on{border-color:var(--net-fill,#4F6B1F);background:#F4F8EC}
.gp-g input{margin-top:3px;accent-color:var(--net-fill,#4F6B1F)}
.ac-sec h4{margin:0 0 8px;font-size:14px}.ac-pick{display:flex;gap:10px;align-items:center;border:1px solid #B9CB9A;background:#F7FAF1;border-radius:10px;padding:8px 12px}
.ac-av{width:34px;height:34px;border-radius:50%;background:#EEF4E4;color:var(--net-green-t,#3A5115);font-weight:700;display:flex;align-items:center;justify-content:center;flex:none}
.ac-cb{position:relative}.ac-dd{position:absolute;left:0;right:0;top:calc(100% + 4px);background:#fff;border:1px solid #DCE2D3;border-radius:10px;box-shadow:0 10px 30px rgba(28,36,20,.12);z-index:40;overflow:hidden}
.ac-dd div{padding:8px 12px;cursor:pointer}.ac-dd div.hi,.ac-dd div:hover{background:#F4F8EC}.ac-dd .ft{cursor:default;background:#FAFBF7;font-size:12px;color:#5E6853}
.ac-un{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.ac-un input{max-width:240px}.ac-ok{color:var(--net-green-t,#2E6B12)}.ac-bad{color:var(--net-red-t,#A12B1F)}
.ac-bulk td{vertical-align:top}.ac-bulk input.input{height:34px;max-width:170px}.ac-bulk select{max-width:240px}`;
    document.head.appendChild(s);
  }

  // ================= Hộp tạo 1 tài khoản =================
  /** opts: { employee: { id, fullName, code, positionId, positionName, unitName } (thẻ cố định), mode: 'create' | 'request', onDone, title } */
  APP.accountCreate = (opts = {}) => {
    style();
    const fixed = !!opts.employee, mode = opts.mode === 'request' ? 'request' : 'create';
    const s = { kind: 'EMP', oName: '', oPhone: '', emp: opts.employee || null, user: '', sug: '', edited: false, chk: null, q: '', list: [], hi: 0, total: 0, picker: null, sysPicker: null };
    let seq = 0, tq, tc;
    UI.modal({
      title: opts.title || (mode === 'request' ? 'Yêu cầu cấp tài khoản' : 'Tạo tài khoản'), size: 'md',
      sub: fixed ? (mode === 'request' ? 'Gửi IT duyệt (Nhân sự)' : 'Từ màn Nhân viên') : 'Từ màn Tài khoản',
      body: `${!fixed && mode === 'create' ? `<div class="seg mb" style="display:inline-flex" role="tablist"><button class="seg-b on" data-kd="EMP">Nhân viên</button><button class="seg-b" data-kd="OTH">Không phải nhân viên</button><button class="seg-b" data-kd="SYS" ${isAdmin() ? '' : 'disabled title="Chỉ quản trị tạo tài khoản hệ thống"'}>Tài khoản hệ thống</button></div>` : ''}<div id="acBody"></div>`,
      foot: `<span class="small muted" id="acFootNote" style="margin-right:auto"></span><button class="btn" data-close>Hủy</button><button class="btn primary" id="acGo" disabled>${mode === 'request' ? 'Gửi yêu cầu cho IT' : 'Tạo tài khoản'}</button>`,
      onMount: (m, close) => {
        const body = m.querySelector('#acBody'), go = m.querySelector('#acGo');
        const ready = () => {
          if (s.kind === 'SYS') { const u = (body.querySelector('#sysU') || {}).value || '', p = (body.querySelector('#sysP') || {}).value || ''; go.disabled = !(u.trim() && p.trim().length >= 3 && s.sysPicker && s.sysPicker.get().length); return; }
          if (s.kind === 'OTH') { go.disabled = !(s.oName.trim() && s.chk && s.chk.ok && s.picker && s.picker.get().length); return; }
          go.disabled = !(s.emp && s.chk && s.chk.ok && s.picker && s.picker.get().length);
        };
        const empCard = () => `<div class="ac-pick"><span class="ac-av">${esc(initial(s.emp.fullName))}</span><div style="flex:1;min-width:0"><b>${esc(s.emp.fullName || '')}</b> <span class="mono small muted">${esc(s.emp.code || '')}</span><div class="small muted">${esc([s.emp.positionName, s.emp.unitName].filter(Boolean).join(' · '))}</div></div>${fixed ? '' : '<button type="button" class="btn sm" data-chg>Đổi</button>'}</div>`;
        const combo = () => `<div class="ac-cb"><input class="input" id="acQ" autocomplete="off" role="combobox" aria-expanded="${!!s.list.length}" aria-label="Tìm nhân viên chưa có tài khoản" placeholder="Gõ tên hoặc mã nhân viên chưa có tài khoản…" value="${esc(s.q)}"><div id="acDd"></div></div>`;
        const ddHtml = () => s.open ? `<div class="ac-dd" role="listbox">${s.list.map((e, i) => `<div role="option" class="${i === s.hi ? 'hi' : ''}" data-pk="${i}"><b>${esc(e.fullName || '')}</b> <span class="mono small muted">${esc(e.code || '')}</span> <span class="small muted">· ${esc(e.positionName || '')}</span></div>`).join('') || '<div class="muted ft">Không có nhân viên phù hợp chưa có tài khoản</div>'}<div class="ft">${U.num(s.total)} nhân viên chưa có tài khoản · gõ để lọc, ↑↓ Enter để chọn</div></div>` : '';
        const search = () => { const my = ++seq; Store.query('Employee/GetList', { status: 'Active', account: 'NONE', keyword: s.q || null, pageSize: 50 }).then(x => {
          if (my !== seq || !m.isConnected) return; const d = (x.ok && x.data) || {};
          s.list = (d.listItem || []).filter(e => e.accountStatus === 'None').slice(0, 6); s.total = (d.listItem || []).filter(e => e.accountStatus === 'None').length; s.hi = 0;
          const dd = body.querySelector('#acDd'); if (dd) { dd.innerHTML = ddHtml(); } }); };
        const checkUser = () => {
          const u = s.user, local = localCheck(u);
          if (local) { s.chk = { ok: false, message: local }; return paintUser(); }
          s.chk = { ok: false, message: 'Đang kiểm…', wait: true }; paintUser();
          clearTimeout(tc); tc = setTimeout(() => Store.query('User/CheckUserName', { userName: u, employeeId: s.emp && s.emp.id }).then(x => {
            if (!m.isConnected || s.user !== u) return; s.chk = (x.ok && x.data) || { ok: false, message: x.message || 'Không kiểm được' }; paintUser(); }), 300);
        };
        const paintUser = () => {
          const box = body.querySelector('#acUnMsg'); if (!box) return;
          const c = s.chk || {}; const inp = body.querySelector('#acUn');
          if (inp) inp.style.borderColor = c.ok ? '#8FB04A' : c.wait ? '' : '#E3A59D';
          box.innerHTML = `<span class="small ${c.ok ? 'ac-ok' : c.wait ? 'muted' : 'ac-bad'}">${c.wait ? '' : c.ok ? '✓ ' : '✕ '}${esc(c.message || '')}</span>${s.edited || (c.suggestion && !c.ok) ? `<button type="button" class="btn sm" data-sug="${esc(c.suggestion || s.sug)}">Dùng gợi ý ${esc(c.suggestion || s.sug)}</button>` : ''}`;
          ready();
        };
        const fetchSug = e => Store.act('User/SuggestUserName', { json: { employeeId: e.id }, quiet: true }).then(x => { if (!m.isConnected || s.emp !== e) return; s.sug = s.user = (x.ok && x.data && x.data.userName) || ''; const inp = body.querySelector('#acUn'); if (inp) inp.value = s.user; checkUser(); });
        const choose = e => { s.emp = e; s.q = ''; s.open = false; s.user = ''; s.sug = ''; s.edited = false; s.chk = null; draw(); fetchSug(e); };
        const drawEmp = () => {
          body.innerHTML = `<div class="ac-sec mb"><h4>Nhân viên</h4>${s.emp ? empCard() : combo()}</div>
            ${s.emp ? `<div class="ac-sec mb"><h4>Tên đăng nhập</h4><div class="ac-un"><input class="input mono" id="acUn" value="${esc(s.user)}" aria-label="Tên đăng nhập" autocomplete="off"><span id="acUnMsg"></span></div><div class="small muted mt">Gợi ý: tên + chữ đầu họ, tên đệm (Phạm Văn Ngọc → ngocpv; trùng → ngocpv1…). Không dùng lại tên của tài khoản đã khóa.</div></div>
            <div class="ac-sec mb"><h4>Nhóm quyền</h4><div id="acGp"></div></div>
            <div class="small muted">🔑 Mật khẩu tạm hiện cho bạn xem một lần · đổi ở lần đăng nhập đầu${mode === 'request' ? ' – tạo sau khi IT duyệt' : ''}.</div>` : ''}`;
          const q = body.querySelector('#acQ');
          if (q) {
            q.oninput = () => { s.q = q.value; s.open = true; clearTimeout(tq); tq = setTimeout(search, 200); };
            q.onfocus = () => { s.open = true; search(); };
            q.onkeydown = e => { if (!s.open) return; if (e.key === 'ArrowDown') { s.hi = Math.min(s.list.length - 1, s.hi + 1); body.querySelector('#acDd').innerHTML = ddHtml(); e.preventDefault(); }
              if (e.key === 'ArrowUp') { s.hi = Math.max(0, s.hi - 1); body.querySelector('#acDd').innerHTML = ddHtml(); e.preventDefault(); }
              if (e.key === 'Enter' && s.list[s.hi]) { e.preventDefault(); choose(s.list[s.hi]); } if (e.key === 'Escape') { s.open = false; body.querySelector('#acDd').innerHTML = ''; } };
            setTimeout(() => q.focus(), 50);
          }
          const un = body.querySelector('#acUn');
          if (un) un.oninput = () => { s.user = un.value.trim().toLowerCase(); s.edited = s.user !== s.sug; checkUser(); };
          if (s.emp) { loadPos().then(() => { if (!m.isConnected) return; const sug = posGroups(s.emp.positionId); s.picker = GP.mount(body.querySelector('#acGp'), { selected: s.pickedBefore || sug, suggested: sug, onChange: ready }); ready(); }); if (s.user) checkUser(); }
          ready();
        };
        // ACC-OTHER: người không phải nhân viên – tên đăng nhập gợi ý theo họ tên (User/SuggestUserName { fullName }), nhóm nghiệp vụ như nhân viên.
        let tn;
        const sugByName = () => { const nm = s.oName.trim(); if (!nm || s.edited) return; const my = ++seq;
          Store.act('User/SuggestUserName', { json: { fullName: nm }, quiet: true }).then(x => { if (my !== seq || !m.isConnected || s.kind !== 'OTH' || s.edited) return;
            s.sug = s.user = (x.ok && x.data && x.data.userName) || ''; const inp = body.querySelector('#acUn'); if (inp) inp.value = s.user; if (s.user) checkUser(); else ready(); }); };
        const drawOth = () => {
          body.innerHTML = `<div class="notice info small mb"><div class="ag-in">Người dùng hệ thống nhưng <b>không có hồ sơ nhân viên</b> (cộng tác viên, tư vấn, người của đối tác…) – không chấm công, không vào danh sách nhân sự.</div></div>
            <div class="field"><label for="oName">Họ tên *</label><input class="input" id="oName" value="${esc(s.oName)}" autocomplete="off" placeholder="vd. Nguyễn Văn A"></div>
            <div class="field mt"><label for="oPhone">Số điện thoại</label><input class="input" id="oPhone" value="${esc(s.oPhone)}" inputmode="tel" autocomplete="off"></div>
            <div class="ac-sec mb mt"><h4>Tên đăng nhập</h4><div class="ac-un"><input class="input mono" id="acUn" value="${esc(s.user)}" aria-label="Tên đăng nhập" autocomplete="off"><span id="acUnMsg"></span></div><div class="small muted mt">Gợi ý theo họ tên (Nguyễn Văn An → annv). Không dùng lại tên của tài khoản đã khóa.</div></div>
            <div class="ac-sec mb"><h4>Nhóm quyền</h4><div id="acGp"></div></div>
            <div class="small muted">🔑 Mật khẩu tạm hiện cho bạn xem một lần · người dùng đổi ở lần đăng nhập đầu. Tạo ngay, không qua duyệt.</div>`;
          const nm = body.querySelector('#oName'), ph = body.querySelector('#oPhone'), un = body.querySelector('#acUn');
          nm.oninput = () => { s.oName = nm.value; clearTimeout(tn); tn = setTimeout(sugByName, 300); ready(); };
          ph.oninput = () => { s.oPhone = ph.value; };
          un.oninput = () => { s.user = un.value.trim().toLowerCase(); s.edited = s.user !== s.sug; checkUser(); };
          s.picker = GP.mount(body.querySelector('#acGp'), { selected: s.pickedBefore || [], open: true, onChange: ready });
          if (s.user) checkUser();
          setTimeout(() => nm.focus(), 50);
          ready();
        };
        const drawSys = () => {
          body.innerHTML = `<div class="notice info small mb"><div><div>Tài khoản cho máy / phần mềm (tích hợp, agent) – không gắn nhân viên. Tên nên bắt đầu <b>svc-</b>, <b>bot-</b> hoặc <b>api-</b>.</div></div></div>
            <div class="field"><label for="sysU">Tên đăng nhập *</label><input class="input mono" id="sysU" placeholder="vd. svc-chamcong" autocomplete="off"><span class="small" id="sysUm"></span></div>
            <div class="field mt"><label for="sysP">Mục đích *</label><input class="input" id="sysP" placeholder="vd. tích hợp máy chấm công"></div>
            <div class="ac-sec mt"><h4>Nhóm quyền hệ thống</h4><div id="sysGp"></div></div>`;
          s.sysPicker = GP.mount(body.querySelector('#sysGp'), { system: true, open: true, onChange: ready });
          const u = body.querySelector('#sysU'), um = body.querySelector('#sysUm');
          u.oninput = () => { const v = u.value.trim().toLowerCase(), e = localCheck(v); um.className = 'small ' + (e ? 'ac-bad' : /^(svc|bot|api)-/.test(v) ? 'ac-ok' : 'muted'); um.textContent = e || (/^(svc|bot|api)-/.test(v) ? '✓' : 'Nên bắt đầu svc- / bot- / api-'); ready(); };
          body.querySelector('#sysP').oninput = ready;
          ready();
        };
        const draw = () => { if (s.picker) s.pickedBefore = null; s.kind === 'SYS' ? drawSys() : s.kind === 'OTH' ? drawOth() : drawEmp(); };
        body.onclick = e => {
          const pk = e.target.closest('[data-pk]'); if (pk) return choose(s.list[+pk.dataset.pk]);
          if (e.target.closest('[data-chg]')) { s.emp = null; s.picker = null; s.chk = null; return draw(); }
          const sg = e.target.closest('[data-sug]'); if (sg) { s.user = sg.dataset.sug; s.edited = false; const inp = body.querySelector('#acUn'); if (inp) inp.value = s.user; return checkUser(); }
          if (!e.target.closest('.ac-cb') && s.open) { s.open = false; const dd = body.querySelector('#acDd'); if (dd) dd.innerHTML = ''; }
        };
        m.querySelectorAll('[data-kd]').forEach(b => b.onclick = () => { if (b.disabled || s.kind === b.dataset.kd) return; s.kind = b.dataset.kd; s.user = ''; s.sug = ''; s.edited = false; s.chk = null; s.picker = null; s.pickedBefore = null; m.querySelectorAll('[data-kd]').forEach(x => x.classList.toggle('on', x === b)); draw(); });
        const failInline = msg => { const box = body.querySelector('#acUnMsg') || body.querySelector('#sysUm'); UI.toast(esc(msg || 'Không lưu được'), 'err');
          const mm = /gợi ý ([a-z0-9._-]+)/.exec(msg || ''); if (mm && s.kind !== 'SYS') { s.chk = { ok: false, message: msg, suggestion: mm[1] }; paintUser(); } else if (box) box.textContent = msg || ''; };
        go.onclick = () => {
          if (go.disabled) return; go.disabled = true;
          if (s.kind === 'SYS') {
            const u = body.querySelector('#sysU').value.trim().toLowerCase(), pp = body.querySelector('#sysP').value.trim();
            return Store.act('Person/Insert', { form: { FullName: pp, UserName: u, ListUserGroupId: s.sysPicker.ids().join(','), IsActive: true }, tables: ['User', 'Person'], quiet: true }).then(r => {
              if (!r.ok) { ready(); return failInline(r.message); } close(); const pw = r.data && (r.data.tempPassword || r.data.temporaryPassword);
              if (pw && APP.adminAcc && APP.adminAcc.showTempPassword) APP.adminAcc.showTempPassword(esc(u), pw); else UI.toast('Đã tạo tài khoản ' + esc(u), 'ok'); opts.onDone && opts.onDone(); });
          }
          const groups = s.picker.codes().join(',');
          if (s.kind === 'OTH') return Store.act('User/CreateForPerson', { json: { fullName: s.oName.trim(), phoneNumber: s.oPhone.trim() || null, userName: s.user, groups }, tables: ['User', 'Person'], quiet: true }).then(r => {
            if (!r.ok) { ready(); return failInline(r.message); } close(); const d = r.data || {};
            if (d.temporaryPassword && APP.adminAcc && APP.adminAcc.showTempPassword) APP.adminAcc.showTempPassword(esc(d.userName || ''), d.temporaryPassword); else UI.toast('Đã tạo tài khoản ' + esc(d.userName || ''), 'ok');
            opts.onDone && opts.onDone(d); });
          if (mode === 'request') return Store.act('Employee/RequestAccount', { json: { employeeId: s.emp.id, groups, userName: s.user }, tables: ['ApprovalRequest', 'Employee'], quiet: true }).then(r => {
            if (!r.ok) { ready(); return failInline(r.message); } close(); UI.toast(esc((r.res && r.res.responseMessage) || 'Đã gửi yêu cầu cho IT duyệt'), 'ok'); opts.onDone && opts.onDone(); });
          Store.act('User/CreateForEmployee', { json: { employeeId: s.emp.id, groups, userName: s.user }, tables: ['User', 'Employee'], quiet: true }).then(r => {
            if (!r.ok) { ready(); return failInline(r.message); } close(); const d = r.data || {};
            if (d.temporaryPassword && APP.adminAcc && APP.adminAcc.showTempPassword) APP.adminAcc.showTempPassword(esc(d.userName || ''), d.temporaryPassword);
            else UI.toast(`Đã tạo tài khoản <b>${esc(d.userName || '')}</b> cho ${esc(s.emp.fullName || '')}`, 'ok');
            opts.onDone && opts.onDone(d);
          });
        };
        draw();
        if (s.emp) fetchSug(s.emp); // mở từ dòng nhân viên / Nhân viên 360: gợi ý tên ngay
      },
    });
  };

  // ================= Tạo hàng loạt =================
  /** emps: [{ id, fullName, code, positionId, positionName }] – chỉ nhân viên chưa có tài khoản. */
  APP.accountCreateBulk = (emps, onDone) => {
    style();
    const rows = emps.map(e => ({ e, user: '', groups: '', err: null, sugg: null }));
    Promise.all([loadPos(), GP.load(false)]).then(([, opts]) => {
      const groupOpts = opts.filter(g => g.block !== 'SYSTEM');
      // Tên gợi ý lần lượt, mỗi dòng trừ tên các dòng trước (không trùng giữa dòng).
      const fill = (i, taken) => i >= rows.length ? Promise.resolve() : Store.act('User/SuggestUserName', { json: { employeeId: rows[i].e.id, exclude: taken }, quiet: true }).then(x => {
        rows[i].user = (x.ok && x.data && x.data.userName) || ''; const sug = posGroups(rows[i].e.positionId); rows[i].groups = sug.join(',');
        return fill(i + 1, taken.concat(rows[i].user));
      });
      fill(0, []).then(() => UI.modal({
        title: `Tạo tài khoản cho ${U.num(rows.length)} nhân viên`, size: 'lg', sub: 'Hệ thống đã điền sẵn tên đăng nhập và nhóm theo chức vụ – chỉ sửa dòng cần đổi',
        body: '<div id="abT"></div><div class="small muted mt">Cần nhiều nhóm cho một người → tạo xong dùng "Đổi nhóm quyền" ở màn Tài khoản.</div>',
        foot: '<span class="small muted" id="abNote" style="margin-right:auto"></span><button class="btn" data-close>Hủy</button><button class="btn primary" id="abGo"></button>',
        onMount: (m, close) => {
          const T = m.querySelector('#abT'), go = m.querySelector('#abGo'), note = m.querySelector('#abNote');
          const status = () => { const seen = {}; return rows.map(r => { const l = localCheck(r.user); if (l) return l; if (seen[r.user]) return 'Trùng với dòng khác'; seen[r.user] = 1; return r.err; }); };
          const optHtml = cur => { const sel = String(cur || ''); const extra = sel && !groupOpts.some(g => g.code === sel) ? `<option value="${esc(sel)}" selected>Theo chức vụ (${esc(sel.split(',').join(', '))})</option>` : '';
            return extra + '<option value="">— Chọn nhóm —</option>' + groupOpts.map(g => `<option value="${esc(g.code)}" ${g.code === sel ? 'selected' : ''}>${esc(g.blockName || '')} › ${esc(g.name || '')}</option>`).join(''); };
          const draw = () => {
            const st = status(), ok = st.every(x => !x) && rows.every(r => r.groups);
            T.innerHTML = `<div class="table-wrap"><table class="table dc-table ac-bulk"><thead><tr><th>Nhân viên</th><th>Tên đăng nhập</th><th>Nhóm quyền</th><th>Mật khẩu tạm</th></tr></thead><tbody>${rows.map((r, i) => `<tr><td><b>${esc(r.e.fullName || '')}</b><div class="small muted">${esc([r.e.code, r.e.positionName].filter(Boolean).join(' · '))}</div></td>
              <td><input class="input mono" data-bu="${i}" value="${esc(r.user)}" aria-label="Tên đăng nhập ${esc(r.e.fullName || '')}" style="border-color:${st[i] ? '#E3A59D' : '#8FB04A'}">${st[i] ? `<div class="small ac-bad">${esc(st[i])}</div>` : ''}${r.sugg ? `<button type="button" class="btn xs mt" data-us="${i}">Dùng ${esc(r.sugg)}</button>` : ''}</td>
              <td><select class="select" data-bg="${i}" aria-label="Nhóm quyền ${esc(r.e.fullName || '')}">${optHtml(r.groups)}</select>${!r.groups ? '<div class="small ac-bad">Chọn nhóm quyền</div>' : r.gerr ? `<div class="small ac-bad">${esc(r.gerr)}</div>` : ''}</td>
              <td class="small muted">xem một lần</td></tr>`).join('')}</tbody></table></div>`;
            go.textContent = `Tạo ${U.num(rows.length)} tài khoản`; go.disabled = !ok; note.textContent = ok ? 'Sẵn sàng' : 'Sửa các dòng báo đỏ';
            T.querySelectorAll('[data-bu]').forEach(inp => { inp.onchange = () => { const r = rows[+inp.dataset.bu]; r.user = inp.value.trim().toLowerCase(); r.err = null; r.sugg = null; draw(); }; });
            T.querySelectorAll('[data-bg]').forEach(sl => { sl.onchange = () => { const r = rows[+sl.dataset.bg]; r.groups = sl.value; r.gerr = null; draw(); }; });
            T.querySelectorAll('[data-us]').forEach(b => { b.onclick = () => { const r = rows[+b.dataset.us]; r.user = r.sugg; r.err = null; r.sugg = null; draw(); }; });
          };
          go.onclick = () => {
            go.disabled = true;
            Store.act('User/CreateForEmployees', { json: { listItem: rows.map(r => ({ employeeId: r.e.id, userName: r.user, groups: r.groups })) }, tables: ['User', 'Employee'], quiet: true }).then(x => {
              const d = x.data || {};
              if (!x.ok) { (d.listError || []).forEach(er => { const r = rows.find(z => z.e.id === er.employeeId); if (!r) return; if (er.field === 'groups') r.gerr = er.message; else { r.err = er.message; r.sugg = er.suggestion || null; } }); UI.toast(esc(x.message || 'Chưa tạo được'), 'err'); return draw(); }
              close(); result(d.listCreated || []); onDone && onDone();
            });
          };
          draw();
        },
      }));
    });
  };

  // ACC-XLSX-1 (anh giao 25/12/2026): tạo tài khoản từ Excel – ① tải file mẫu (sheet Tài khoản · Danh sách quyền: Mã quyền / Tên quyền · Nhân viên chưa có tài khoản)
  // ② chọn tệp đã điền → Kiểm tra (User/ImportAccounts create=false: lỗi từng dòng, không ghi gì) ③ mọi dòng hợp lệ → Tạo (create=true) → mật khẩu tạm hiện một lần.
  APP.accountImportXlsx = ({ onDone } = {}) => {
    const icon = U.icon;
    let file = null, checked = null, busy = false;
    UI.modal({ title: 'Tạo tài khoản từ Excel', size: 'lg',
      body: `<ol class="axl-steps">
          <li><b>1. Tải file mẫu</b> – sheet <i>Danh sách quyền</i> có mã và tên quyền; sheet <i>Nhân viên chưa có tài khoản</i> có mã nhân viên và tên đăng nhập gợi ý.
            <div class="mt"><button class="btn" id="axTpl">${icon('download')} Tải file mẫu</button></div></li>
          <li><b>2. Điền sheet Tài khoản</b> từ dòng 4: Mã nhân viên, Tên đăng nhập (trống = hệ thống gợi ý), Mã quyền (nhiều mã cách nhau dấu phẩy; trống = theo chức vụ).</li>
          <li><b>3. Tải lên và kiểm tra</b> – có dòng lỗi thì chưa tạo tài khoản nào.
            <div class="row-flex mt" style="gap:8px;flex-wrap:wrap"><label class="btn" style="cursor:pointer">${icon('upload')} Chọn tệp Excel<input type="file" id="axFile" accept=".xlsx" aria-label="Tệp Excel đã điền" hidden></label><span class="small muted" id="axName" style="flex:1;min-width:140px;align-self:center;overflow-wrap:anywhere">Chưa chọn tệp</span>
            <button class="btn" id="axChk" disabled>${icon('check')} Kiểm tra tệp</button></div></li>
        </ol><div id="axRes"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="axGo" disabled>Tạo tài khoản</button>',
      onMount: (m, close) => {
        const res = m.querySelector('#axRes'), go = m.querySelector('#axGo'), chk = m.querySelector('#axChk');
        const send = create => { const fd = new FormData(); fd.append('file', file); fd.append('create', create ? 'true' : 'false'); return Store.act('User/ImportAccounts', { json: fd, tables: create ? ['User', 'Employee'] : undefined, quiet: true }); };
        const draw = (d, msg, ok) => {
          const rows = (d && d.listRow) || [];
          checked = ok && rows.length ? d : null;
          go.disabled = !checked; go.textContent = checked ? `Tạo ${U.num(d.validCount)} tài khoản` : 'Tạo tài khoản';
          if (!rows.length) { res.innerHTML = msg ? `<div class="axl-bad small mt">${esc(msg)}</div>` : ''; return; }
          res.innerHTML = `<div class="row-flex mt mb" style="gap:8px;flex-wrap:wrap">${UI.tag(U.num(d.rowCount) + ' dòng', 'blue')}${UI.tag(U.num(d.validCount) + ' hợp lệ', 'green')}${d.errorCount ? UI.tag(U.num(d.errorCount) + ' dòng lỗi', 'red') : ''}</div>
            <div class="small mb ${ok ? 'muted' : 'axl-bad'}">${esc(ok ? 'Mọi dòng hợp lệ – bấm Tạo tài khoản' : msg || 'Sửa các dòng báo đỏ trong tệp rồi tải lên lại')}</div>
            <div class="table-wrap" style="max-height:46vh"><table class="table dc-table"><thead><tr><th class="num">Dòng</th><th>Nhân viên</th><th>Tên đăng nhập</th><th>Mã quyền</th><th>Kết quả</th></tr></thead><tbody>${rows.map(r => `<tr>
              <td class="num">${r.rowNo}</td>
              <td><b class="mono">${esc(r.employeeCode || '–')}</b>${r.employeeName || r.fullName ? `<div class="small muted">${esc(r.employeeName || r.fullName)}</div>` : ''}</td>
              <td><span class="mono">${esc(r.userName || '–')}</span>${r.userNameSuggested && r.userName ? '<div class="small muted">hệ thống gợi ý</div>' : ''}</td>
              <td>${esc((r.groups || []).join(', ') || '–')}${r.groupsByPosition && (r.groups || []).length ? '<div class="small muted">theo chức vụ</div>' : ''}</td>
              <td>${r.valid ? UI.tag('Hợp lệ', 'green') : (r.listError || []).map(e => `<div class="small axl-bad">${esc(e)}</div>`).join('')}${r.suggestion ? `<div class="small muted">Gợi ý: <span class="mono">${esc(r.suggestion)}</span></div>` : ''}${(r.listWarning || []).map(w => `<div class="small" style="color:#8A5A00">${esc(w)}</div>`).join('')}</td></tr>`).join('')}</tbody></table></div>`;
        };
        m.querySelector('#axTpl').onclick = () => Store.download('User/GetAccountTemplate');
        m.querySelector('#axFile').onchange = e => { file = e.target.files[0] || null; chk.disabled = !file; m.querySelector('#axName').textContent = file ? file.name : 'Chưa chọn tệp'; draw(null); };
        chk.onclick = () => {
          if (!file || busy) return; busy = true; chk.disabled = true; res.innerHTML = '<div class="small muted mt">Đang kiểm tra…</div>';
          send(false).then(x => { busy = false; chk.disabled = false; draw(x.data || (x.res && x.res.data), x.ok ? null : x.message, x.ok); });
        };
        go.onclick = () => {
          if (!checked || busy) return; busy = true; go.disabled = true; go.textContent = 'Đang tạo…';
          send(true).then(x => {
            busy = false; const d = x.data || {};
            if (!x.ok || !d.created) { draw(d, x.message || 'Chưa tạo được tài khoản', false); UI.toast(esc(x.message || 'Chưa tạo tài khoản nào'), 'err'); return; }
            close(); result((d.listCreated || []).map(c => Object.assign({}, c, { fullName: c.fullName || ((d.listRow || []).find(r => r.employeeId === c.employeeId) || {}).employeeName }))); onDone && onDone();
          });
        };
      } });
  };

  // Mật khẩu tạm: hiện một lần (D-208 h) – tải CSV được, không lưu ở đâu.
  function result(list) {
    const shown = list.filter(c => c.temporaryPassword);
    UI.modal({ title: `Đã tạo ${U.num(list.length)} tài khoản`, size: 'md',
      body: `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Nhân viên</th><th>Tên đăng nhập</th><th>Mật khẩu tạm</th></tr></thead><tbody>${list.map(c => `<tr><td>${esc(c.fullName || '')}</td><td class="mono">${esc(c.userName || '')}</td><td>${c.temporaryPassword ? `<b class="mono">${esc(c.temporaryPassword)}</b>` : '<span class="muted small">–</span>'}</td></tr>`).join('')}</tbody></table></div>
        <div class="small muted mt">${shown.length ? 'Mật khẩu tạm chỉ hiện lần này – báo trực tiếp cho từng người (hạn 24 giờ, đổi ở lần đăng nhập đầu). Đóng hộp này là không xem lại được.' : ''}</div>`,
      foot: `${shown.length ? '<button class="btn" id="acCsv">Tải danh sách (CSV)</button>' : ''}<button class="btn primary" data-close>Đã ghi lại</button>`,
      onMount: m => { const b = m.querySelector('#acCsv'); if (b) b.onclick = () => U.csv(list, [{ k: 'fullName', label: 'Nhân viên', text: c => c.fullName || '' }, { k: 'userName', label: 'Tên đăng nhập', text: c => c.userName || '' }, { k: 'temporaryPassword', label: 'Mật khẩu tạm', text: c => c.temporaryPassword || '' }], `Tai_khoan_moi_${Store.ctx.date}.csv`); },
    });
  }
})();

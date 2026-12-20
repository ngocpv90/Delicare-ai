/* ADM-GRP-1 (D-206 – mockup docs/frontend-handoff/assets/nhom-quyen bản 2): "Nhóm quyền" (adm-usergroup) làm lại theo khuôn D-204 a.
 * - Danh sách (UserGroup/GetList): dải một hàng (20 vai · nhóm dùng · tài khoản có / chưa có nhóm · nhóm chưa có tài khoản · nhóm lệch chuẩn · nhóm ngừng),
 *   lọc một hàng (tìm · Khối · Kiểu · Trạng thái · Cần chú ý · Xóa lọc), bảng có cột Kiểu (Nhóm đủ / Cộng thêm / Vai soi agent / Admin cấp tay / Quản trị / Nhóm của agent),
 *   Màn làm / xem, Loại duyệt, Cần chú ý; thao tác dòng Sửa + ⋯ (Mở · Sửa · Sao chép · Thêm tài khoản · Đặt lại theo chuẩn · Xuất · Ngừng / Dùng lại · Xóa). ≤ 760 px thành thẻ.
 * - Trang nhóm: ‹ Danh sách · nhãn kiểu · ‹ n / N › (theo bộ lọc) · "Xem lại & lưu (n)" khi có thay đổi · dải thông báo theo kiểu · cột trái thông tin nhóm;
 *   tab Quyền màn hình (5 nút mức – ≤ 820 px ô chọn, "chuẩn: …" ở ô lệch ma trận, Đặt cả nhóm…, lọc Chỉ màn có quyền / Chỉ ô đã đổi / lệch chuẩn),
 *   Quyền duyệt (tách – công tắc Được duyệt, nhóm duyệt khác), Tài khoản / Agent dùng (Mở + ⋯: Chuyển nhóm · Khóa · Bỏ khỏi nhóm – dùng API Tài khoản),
 *   Xem trước menu (Đang dùng | Sau khi lưu; nhóm cộng thêm = hợp nhóm gốc), So sánh, Lịch sử; thanh chân dính khi có thay đổi.
 * Link cũ #/adm-permission?g= và ?rq= (Cấu hình menu › Mở ma trận quyền) vẫn mở đúng trang / lọc. Chế độ DEMO giữ màn cũ. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const base = APP.SCREENS['adm-usergroup'], baseMx = APP.SCREENS['adm-permission'];
  const st = { id: null, tab: 'scr', q: '', blk: 'all', kind: 'all', stt: 'use', attn: false, draft: new Map(), rq: '', onlyOn: false, onlyChg: false, cmp: '', rows: [], sum: {} };
  const LV = [['NONE', 'Không'], ['X', 'Xem'], ['IX', 'Xem, in & xuất'], ['S', 'Xem & sửa'], ['Q', 'Toàn quyền']];
  const LVN = { NONE: 'Không', X: 'Xem', IX: 'Xem, in & xuất', S: 'Xem & sửa', Q: 'Toàn quyền', D: 'Được duyệt', CUSTOM: 'Tùy chỉnh' };
  const LV_COLOR = { NONE: '', X: 'blue', IX: 'blue', S: 'green', Q: 'purple', D: 'green', CUSTOM: 'orange' };
  const KIND_COLOR = { FULL: 'green', HEAD: 'blue', MIRROR: 'purple', MANUAL: 'orange', ADMIN: '', AGENT: '' };
  const KIND_DEF = { FULL: 'Nhóm đủ', HEAD: 'Cộng thêm', MIRROR: 'Vai soi agent', MANUAL: 'Admin cấp tay', ADMIN: 'Quản trị', AGENT: 'Nhóm của agent' };
  const TAB_OLD = { role: 'scr', users: 'acc', preview: 'prev' };
  const BLOCKS = () => (Store.refList('UserGroupBlock') || []).map(x => ({ code: x.code || x.Code, name: x.name || x.label || x.Label }));
  const kindName = k => (st.sum.kinds && st.sum.kinds[k]) || KIND_DEF[k] || k;
  const kindTag = g => UI.tag(kindName(g.kind), KIND_COLOR[g.kind] || '');
  const isOld = g => g.isRetired || g.kind === 'AGENT';
  const attn = g => (g.diffCount > 0) || (!g.accounts && !isOld(g) && g.kind !== 'MIRROR');
  const when = d => d ? U.date(d) : '–';
  const msg = (r, dflt) => esc((r && r.res && r.res.responseMessage) || dflt);

  APP.register('adm-permission', (el, f, p) => {
    if (!Store.isLive) return baseMx(el, f, p);
    location.replace(APP.href('adm-usergroup' + (p && p.g ? '?id=' + encodeURIComponent(p.g) : '')));
  });

  APP.register('adm-usergroup', (el, f, p) => {
    if (!Store.isLive) return base(el, f, p);
    // Mở từ menu / link: theo ?id= (link cũ #/adm-permission?g= cũng về đây); vẽ lại trong trang (_re) giữ trạng thái.
    if (!p || !p._re) {
      const id = (p && p.id) || null;
      if (id !== st.id) { st.id = id; st.tab = TAB_OLD[p && p.tab] || (p && p.tab) || 'scr'; st.draft.clear(); }
      if (p && p.rq !== undefined) { st.rq = p.rq; st.tab = 'scr'; } // UI-6.53.2: Cấu hình menu › Mở ma trận quyền – lọc theo mục
    }
    const re = () => APP.SCREENS['adm-usergroup'](el, f, { _re: 1 });
    const perm = Store.perm('adm-usergroup');
    const can = { edit: perm.edit === true, add: perm.add === true, del: perm.del === true || perm.delete === true, exp: perm.exp !== false };
    Promise.all([Store.ensure('UserGroup'), Store.loadRefLists()]).then(() => st.id ? detail(el, f, re, can) : list(el, f, re, can));
  });

  // ───────────── Danh sách ─────────────
  const loadList = () => Store.query('UserGroup/GetList', {}).then(x => { const d = (x.ok && x.data) || {}; st.sum = d; st.rows = d.listItem || []; return st.rows; });
  const inStatus = g => st.stt === 'all' || (st.stt === 'use' ? !isOld(g) : isOld(g));
  const filtered = () => st.rows.filter(g => inStatus(g) && (st.blk === 'all' || g.groupBlock === st.blk) && (st.kind === 'all' || g.kind === st.kind) && (!st.attn || attn(g))
    && (!st.q || ((g.name || '') + ' ' + (g.code || '')).toLowerCase().includes(st.q.toLowerCase())));

  function list(el, f, re, can) {
    el.innerHTML = APP.header(f, (can.add ? `<button type="button" class="btn primary" id="ugNew">${I('plus')} Tạo nhóm</button>` : '')
      + (can.exp ? `<button type="button" class="btn" id="ugMx">${I('export')} Ma trận quyền mọi nhóm (Excel)</button>` : ''),
      { noNote: true, sub: 'Mỗi nhóm là một vai trò: quyền xem / sửa các màn hình và quyền duyệt. Tài khoản nhận quyền theo nhóm.' })
      + '<div id="ugBody"><div class="card panel small muted">Đang tải…</div></div>';
    const nb = el.querySelector('#ugNew'); if (nb) nb.onclick = () => groupForm('new', null, re);
    const mx = el.querySelector('#ugMx'); if (mx) mx.onclick = () => exportAll();
    loadList().then(() => { if (el.isConnected) drawList(el, re, can); });
  }

  function drawList(el, re, can) {
    const d = st.sum, L = filtered(), body = el.querySelector('#ugBody');
    const sel = (id, label, opts, v) => `<select class="select ag-sel" id="${id}" aria-label="${label}">${opts.map(([k, l]) => `<option value="${esc(k)}" ${v === k ? 'selected' : ''}>${esc(l)}</option>`).join('')}</select>`;
    const blocks = BLOCKS().filter(b => b.code !== 'LEGACY');
    const kinds = Object.keys(d.kinds || KIND_DEF);
    const dirty = st.blk !== 'all' || st.kind !== 'all' || st.stt !== 'use' || st.attn || st.q;
    const row = g => `<tr class="ag-row" data-g="${g.id}"><td><b>${esc(g.name || '')}</b>${g.description ? `<div class="small muted">${esc(g.description)}</div>` : ''}</td>
      <td class="mono small">${esc(g.code || '')}</td><td class="small">${esc(g.groupBlockName || '')}</td>
      <td>${kindTag(g)}${g.baseGroupCode ? `<div class="small muted">kèm ${esc(g.baseGroupCode)}</div>` : ''}</td>
      <td class="num">${g.kind === 'MIRROR' ? `<span class="muted">${U.num(g.accounts)}</span>` : g.accounts ? U.num(g.accounts) : UI.tag('0', 'orange')}</td>
      <td class="num">${U.num(g.screensDo)} / ${U.num(g.screensView)}</td><td class="num">${g.approvalTypes ? U.num(g.approvalTypes) : '–'}</td>
      <td>${g.diffCount ? UI.tag(`lệch chuẩn ${g.diffCount} ô`, 'orange') : ''}${!g.accounts && !isOld(g) && g.kind !== 'MIRROR' ? ' ' + UI.tag('chưa có tài khoản', 'orange') : ''}</td>
      <td class="small">${when(g.lastModified)}</td><td class="ag-ra">${can.edit ? `<button type="button" class="btn sm" data-ge="${g.id}">Sửa</button>` : ''}${rowMore(g, can)}</td></tr>`;
    const card = g => `<div class="ag-citem" data-g="${g.id}"><div class="ag-cr"><b>${esc(g.name || '')}</b><span class="ag-ra">${kindTag(g)} ${rowMore(g, can)}</span></div>
      <div class="ag-cr small muted"><span class="mono">${esc(g.code || '')}</span><span>${U.num(g.accounts)} tài khoản · ${U.num(g.screensDo)}/${U.num(g.screensView)} màn${g.diffCount ? ' · lệch ' + g.diffCount : ''}</span></div></div>`;
    body.innerHTML = `<div class="card panel ag-prog"><span><b>${U.num(d.role20 || 0)}</b> / 20 vai thực tế · <b>${U.num(d.inUse || 0)}</b> nhóm đang dùng</span>
        <span><b>${U.num(d.accountsWithGroup || 0)}</b> tài khoản có nhóm${d.accountsNoGroup ? ` · <a href="javascript:void 0" id="ugNoGrp">${U.num(d.accountsNoGroup)} tài khoản chưa có nhóm ›</a>` : ''}</span>
        <span>${d.emptyGroups ? UI.tag(`${d.emptyGroups} nhóm chưa có tài khoản`, 'orange') : ''} ${d.diffGroups ? UI.tag(`${d.diffGroups} nhóm lệch ma trận chuẩn`, 'orange') : ''}</span>
        <span class="muted ag-right">Ngừng / vai soi agent: ${U.num(d.retired || 0)} nhóm · ${U.num(d.retiredAccounts || 0)} người · Nhóm của agent: ${U.num(d.agentGroups || 0)}</span></div>
      <div class="card ag-card"><div class="ag-tools"><input class="input ag-search" id="ugQ" placeholder="Tìm tên hoặc mã nhóm…" value="${esc(st.q)}" aria-label="Tìm nhóm">
        ${sel('ugB', 'Khối', [['all', 'Khối: tất cả']].concat(blocks.map(b => [b.code, b.name])), st.blk)}
        ${sel('ugK', 'Kiểu', [['all', 'Kiểu: tất cả']].concat(kinds.map(k => [k, kindName(k)])), st.kind)}
        ${sel('ugS', 'Trạng thái', [['use', 'Đang dùng'], ['old', 'Ngừng / agent'], ['all', 'Trạng thái: tất cả']], st.stt)}
        <label class="small ag-chk"><input type="checkbox" id="ugA" ${st.attn ? 'checked' : ''}> Cần chú ý</label>${dirty ? '<button type="button" class="btn sm" id="ugClr">Xóa lọc</button>' : ''}
        <span class="grow"></span><span class="small muted">${U.num(L.length)} nhóm</span></div>
      ${L.length ? `<div class="table-wrap ag-desk"><table class="table dc-table"><thead><tr><th>Nhóm</th><th>Mã</th><th>Khối</th><th>Kiểu</th><th class="num">Tài khoản</th><th class="num">Màn làm / xem</th><th class="num">Loại duyệt</th><th>Cần chú ý</th><th>Sửa gần nhất</th><th></th></tr></thead><tbody>${L.map(row).join('')}</tbody></table></div>
        <div class="ag-cards">${L.map(card).join('')}</div>` : '<div class="notice info ag-note">Không có nhóm khớp bộ lọc.</div>'}
      ${st.stt !== 'use' && L.some(g => g.kind === 'MIRROR') ? '<div class="notice info ag-note">Vai soi agent: nhóm cũ đã ngừng (D-202), 0 người, ẩn khỏi ô chọn nhóm; giữ quyền để agent đọc dữ liệu theo quyền Xem. Không thêm tài khoản, không xóa khi agent còn dùng.</div>' : ''}</div>`;
    const q = body.querySelector('#ugQ'); let t;
    q.oninput = () => { clearTimeout(t); t = setTimeout(() => { st.q = q.value.trim(); drawList(el, re, can); const n = el.querySelector('#ugQ'); n.focus(); n.setSelectionRange(n.value.length, n.value.length); }, 250); };
    body.querySelector('#ugB').onchange = e => { st.blk = e.target.value; drawList(el, re, can); };
    body.querySelector('#ugK').onchange = e => { st.kind = e.target.value; if (['MIRROR', 'AGENT'].includes(st.kind)) st.stt = 'all'; drawList(el, re, can); };
    body.querySelector('#ugS').onchange = e => { st.stt = e.target.value; drawList(el, re, can); };
    body.querySelector('#ugA').onchange = e => { st.attn = e.target.checked; drawList(el, re, can); };
    const clr = body.querySelector('#ugClr'); if (clr) clr.onclick = () => { Object.assign(st, { blk: 'all', kind: 'all', stt: 'use', attn: false, q: '' }); drawList(el, re, can); };
    const ng = body.querySelector('#ugNoGrp'); if (ng) ng.onclick = () => APP.go('adm-user');
    body.querySelectorAll('[data-g]').forEach(r => r.onclick = e => { if (e.target.closest('button, a, .acts-menu')) return; open(r.dataset.g, 'scr', re); });
    body.querySelectorAll('[data-ge]').forEach(b => b.onclick = e => { e.stopPropagation(); rowAct('edit', b.dataset.ge, re, can); });
    bindMore(body, re, can);
  }

  const open = (id, tab, re) => { st.id = id; st.tab = tab; st.draft.clear(); st.cmp = ''; re(); };
  const byId = id => st.rows.find(g => g.id === id);

  // ⋯ thao tác dòng: hộp .hdr-over + nút .acts-more / .acts-menu (menu nổi chung của core/ui.js – luôn hiện, không gập theo cỡ màn).
  function rowMore(g, can) {
    const it = [['open', 'Mở trang nhóm']];
    if (can.edit) it.push(['edit', 'Sửa tên / khối / mô tả']);
    if (can.add && g.kind !== 'AGENT') it.push(['copy', 'Sao chép thành nhóm mới…']);
    if (can.edit && !isOld(g) && g.kind !== 'MIRROR') it.push(['acc', 'Thêm tài khoản…']);
    if (can.edit && g.hasStandard && g.diffCount) it.push(['reset', 'Đặt lại theo ma trận chuẩn…']);
    if (can.exp) it.push(['exp', 'Xuất quyền nhóm (Excel)']);
    if (can.del && !['ADMIN', 'AGENT'].includes(g.kind)) it.push(g.isRetired ? ['reactivate', 'Dùng lại nhóm…'] : ['retire', 'Ngừng dùng…']);
    if (can.del && !['ADMIN', 'AGENT', 'MIRROR'].includes(g.kind)) it.push(['del', 'Xóa nhóm…']);
    return `<span class="hdr-over ag-more"><button type="button" class="btn sm more acts-more" aria-label="Thao tác ${esc(g.name || '')}" aria-haspopup="menu">⋯</button><div class="acts-menu" role="menu">${it.map(([a, l]) => `<button type="button" class="btn${a === 'del' ? ' danger' : ''}" data-ga="${a}|${g.id}">${esc(l)}</button>`).join('')}</div></span>`;
  }
  function bindMore(host, re, can) {
    host.querySelectorAll('[data-ga]').forEach(b => b.onclick = e => { e.stopPropagation(); const [a, id] = b.dataset.ga.split('|'); rowAct(a, id, re, can); });
  }
  function rowAct(a, id, re, can, d) {
    const g = (d && d.group && d.group.id === id ? Object.assign({}, byId(id), d.group) : byId(id)) || (d && d.group);
    if (!g) return;
    if (a === 'open') return open(id, 'scr', re);
    if (a === 'acc') return open(id, 'acc', re);
    if (a === 'edit') return groupForm('edit', g, re, d);
    if (a === 'copy') return groupForm('copy', g, re);
    if (a === 'reset') return resetDlg(g, re);
    if (a === 'exp') return exportGroup(g);
    if (a === 'retire') return retireDlg(g, re);
    if (a === 'reactivate') return reactivateDlg(g, re);
    if (a === 'del') return deleteDlg(g, re);
  }

  // ───────────── Hộp thoại nhóm ─────────────
  function groupForm(mode, g, re, d) {
    const blocks = BLOCKS().filter(b => b.code !== 'LEGACY');
    const edit = mode === 'edit', locked = edit && (g.hasStandard || g.kind === 'AGENT' || (d && d.codeLocked));
    const src = st.rows.filter(x => !isOld(x)).sort((a, b) => String(a.name).localeCompare(String(b.name)));
    UI.modal({ title: edit ? 'Sửa nhóm – ' + esc(g.name || '') : mode === 'copy' ? 'Sao chép thành nhóm mới' : 'Tạo nhóm quyền', size: 'md',
      body: `<div class="form-grid"><div class="field"><label>Tên nhóm <span class="req">*</span></label><input class="input" id="gfN" value="${esc(edit ? g.name || '' : mode === 'copy' ? (g.name || '') + ' (bản sao)' : '')}" placeholder="Ví dụ: Nhân viên kho"></div>
        <div class="field"><label>Mã nhóm <span class="req">*</span></label><input class="input mono" id="gfC" value="${esc(edit ? g.code || '' : '')}" placeholder="Ví dụ: OPS-WH" ${locked ? 'disabled' : ''}>
          <span class="small muted">${locked ? 'Mã khóa: đang dùng ở ma trận chuẩn / luồng duyệt / cấu hình / agent.' : 'Chữ hoa không dấu, dùng cho luồng duyệt và bot.'}</span></div>
        <div class="field"><label>Khối${edit ? '' : ' <span class="req">*</span>'}</label><select class="select" id="gfB" ${edit && g.isRetired ? 'disabled' : ''}><option value="">– Chọn khối –</option>${blocks.map(b => `<option value="${esc(b.code)}" ${g && g.groupBlock === b.code ? 'selected' : ''}>${esc(b.name)}</option>`).join('')}</select>${edit && g.isRetired ? '<span class="small muted">Nhóm đã ngừng – đổi khối bằng "Dùng lại nhóm".</span>' : ''}</div>
        <div class="field"><label>Kiểu</label><input class="input" value="${esc(edit ? kindName(g.kind) + (g.baseGroupCode ? ' · kèm ' + g.baseGroupCode : '') : kindName('MANUAL'))}" disabled></div>
        ${edit ? '' : `<div class="field" style="grid-column:1/-1"><label>Bắt đầu từ quyền của</label><select class="select" id="gfF"><option value="">— Trống (không quyền nào) —</option>${src.map(x => `<option value="${x.id}" ${mode === 'copy' && x.id === g.id ? 'selected' : ''}>${esc(x.name || '')} (${esc(x.code || '')})</option>`).join('')}</select></div>`}
        <div class="field" style="grid-column:1/-1"><label>Mô tả vai trò</label><textarea class="input" id="gfD" rows="2">${esc(edit ? g.description || '' : '')}</textarea></div></div>
        ${edit ? '' : '<p class="small muted">Nhóm tạo tay là "Admin cấp tay" – ngoài ma trận chuẩn (như Hỗ trợ vận hành): bộ sinh mã không cấp / không thu quyền.</p>'}`,
      foot: '<button type="button" class="btn" data-close>Hủy</button><button type="button" class="btn primary" id="gfGo">Lưu</button>',
      onMount: (m, close) => m.querySelector('#gfGo').onclick = () => {
        const v = id => (m.querySelector(id) ? m.querySelector(id).value.trim() : '');
        if (!v('#gfN')) return UI.toast('Nhập tên nhóm', 'err');
        if (edit) {
          const form = { Id: g.id, Name: v('#gfN'), Code: locked ? '' : v('#gfC'), GroupBlock: g.isRetired ? '' : v('#gfB'), Description: v('#gfD') };
          return Store.act('UserGroup/Update', { method: 'PUT', form, tables: ['UserGroup'] }).then(r => { if (r.ok) { close(); UI.toast('Đã lưu nhóm', 'ok'); re(); } });
        }
        if (!v('#gfC')) return UI.toast('Nhập mã nhóm', 'err');
        if (!v('#gfB')) return UI.toast('Chọn khối', 'err');
        Store.act('UserGroup/Copy', { json: { fromId: v('#gfF') || null, name: v('#gfN'), code: v('#gfC'), groupBlock: v('#gfB'), description: v('#gfD') }, tables: ['UserGroup', 'UserRole'] })
          .then(r => { if (r.ok) { close(); UI.toast(msg(r, 'Đã tạo nhóm'), 'ok'); open(r.data || r.res && r.res.data, 'scr', re); } });
      } });
  }

  function resetDlg(g, re) {
    UI.confirm(`Đặt lại <b>${esc(g.name || '')}</b> theo ma trận chuẩn? Đưa <b>${U.num(g.diffCount || 0)}</b> ô lệch về đúng mức chuẩn; ô đúng chuẩn không đổi. Có hiệu lực ngay với ${U.num(g.accounts || 0)} tài khoản, ghi Lịch sử.`,
      () => Store.act('UserGroup/ResetToStandard', { json: { id: g.id }, tables: ['UserRole'] }).then(r => { if (r.ok) { st.draft.clear(); UI.toast(msg(r, 'Đã đặt lại'), 'ok'); re(); } }), { ok: 'Đặt lại theo chuẩn' });
  }

  function retireDlg(g, re) {
    const recv = st.rows.filter(x => !isOld(x) && x.id !== g.id && x.kind !== 'HEAD').sort((a, b) => String(a.name).localeCompare(String(b.name)));
    UI.modal({ title: 'Ngừng dùng – ' + esc(g.name || ''), size: 'md',
      body: (g.accounts ? `<div class="notice warn mb"><div class="ag-in">Còn <b>${U.num(g.accounts)}</b> tài khoản: chọn nhóm nhận trước khi ngừng (tài khoản không được hết nhóm).</div></div>
          <div class="field"><label>Chuyển tài khoản sang <span class="req">*</span></label><select class="select" id="rtR"><option value="">– Chọn nhóm –</option>${recv.map(x => `<option value="${x.id}">${esc(x.name || '')} (${esc(x.code || '')})</option>`).join('')}</select></div>` : '')
        + (g.approvalTypes ? `<p class="small">Đang duyệt ${U.num(g.approvalTypes)} loại yêu cầu – nếu là nhóm duyệt duy nhất của loại nào thì máy chủ chặn.</p>` : '')
        + `<p class="small muted">Nhóm chuyển sang khối "Nhóm cũ – không dùng", ẩn khỏi ô chọn nhóm, giữ quyền + lịch sử.${g.agents && g.agents.length ? ' Agent đang soi nhóm này vẫn đọc theo quyền Xem.' : ''}</p>`,
      foot: '<button type="button" class="btn" data-close>Đóng</button><button type="button" class="btn danger" id="rtGo">Ngừng dùng</button>',
      onMount: (m, close) => m.querySelector('#rtGo').onclick = () => {
        const r0 = m.querySelector('#rtR'); if (r0 && !r0.value) return UI.toast('Chọn nhóm nhận tài khoản', 'err');
        Store.act('UserGroup/Retire', { json: { id: g.id, receiverGroupId: r0 ? r0.value : null }, tables: ['UserGroup', 'UserClaim'] }).then(r => { if (r.ok) { close(); UI.toast(msg(r, 'Đã ngừng dùng nhóm'), 'ok'); re(); } });
      } });
  }

  function reactivateDlg(g, re) {
    const blocks = BLOCKS().filter(b => b.code !== 'LEGACY');
    UI.modal({ title: 'Dùng lại nhóm – ' + esc(g.name || ''), size: 'sm',
      body: `<p class="small">Nhóm hiện lại trong ô chọn nhóm ở Tài khoản. Chọn khối đang dùng.</p><div class="field"><label>Khối <span class="req">*</span></label><select class="select" id="raB"><option value="">– Chọn khối –</option>${blocks.map(b => `<option value="${esc(b.code)}">${esc(b.name)}</option>`).join('')}</select></div>`,
      foot: '<button type="button" class="btn" data-close>Đóng</button><button type="button" class="btn primary" id="raGo">Dùng lại</button>',
      onMount: (m, close) => m.querySelector('#raGo').onclick = () => {
        const b = m.querySelector('#raB').value; if (!b) return UI.toast('Chọn khối', 'err');
        Store.act('UserGroup/Reactivate', { json: { id: g.id, groupBlock: b }, tables: ['UserGroup'] }).then(r => { if (r.ok) { close(); UI.toast(msg(r, 'Đã dùng lại nhóm'), 'ok'); re(); } });
      } });
  }

  function deleteDlg(g, re) {
    Store.query('UserGroup/GetDeleteCheck', { id: g.id }).then(x => {
      const c = (x.ok && x.data) || { canDelete: false, listReason: ['không kiểm tra được'] };
      if (!c.canDelete) {
        const alt = g.hasStandard && !g.isRetired && !['ADMIN', 'AGENT'].includes(g.kind);
        return UI.modal({ title: 'Xóa nhóm – ' + esc(g.name || ''), size: 'md',
          body: `<div class="notice warn"><div class="ag-in">Chưa xóa được:<ul class="ag-ul">${(c.listReason || []).map(r => `<li>${esc(r)}</li>`).join('')}</ul></div></div><p class="small muted">Xóa hẳn chỉ dành cho nhóm tạo tay, 0 tài khoản, không ở luồng duyệt / agent. Nhóm khác: Ngừng dùng (giữ lịch sử).</p>`,
          foot: `<button type="button" class="btn" data-close>Đóng</button>${alt ? '<button type="button" class="btn primary" id="dlAlt">Ngừng dùng thay thế…</button>' : ''}`,
          onMount: (m, close) => { const a = m.querySelector('#dlAlt'); if (a) a.onclick = () => { close(); retireDlg(g, re); }; } });
      }
      UI.modal({ title: 'Xóa nhóm – ' + esc(g.name || ''), size: 'md',
        body: `<p class="small">Xóa hẳn nhóm và quyền của nhóm (${U.num(c.roleRows || 0)} dòng có quyền). Lịch sử giữ lại. Không hoàn tác.</p><div class="field"><label>Gõ mã nhóm <b class="mono">${esc(g.code || '')}</b> để xác nhận</label><input class="input mono" id="dlC" autocomplete="off"></div>`,
        foot: '<button type="button" class="btn" data-close>Đóng</button><button type="button" class="btn danger" id="dlGo">Xóa nhóm</button>',
        onMount: (m, close) => m.querySelector('#dlGo').onclick = () => Store.act('UserGroup/DeleteGroup', { json: { id: g.id, confirmCode: m.querySelector('#dlC').value.trim() }, tables: ['UserGroup', 'UserRole'] })
          .then(r => { if (r.ok) { close(); UI.toast(msg(r, 'Đã xóa nhóm'), 'ok'); st.id = null; st.draft.clear(); re(); } }) });
    });
  }

  // ───────────── Xuất (CSV mở bằng Excel) ─────────────
  const lvText = i => i.isApproval ? (i.levelClass === 'D' ? 'Được duyệt' : i.levelClass === 'X' ? 'Chỉ xem' : '') : (i.levelClass === 'NONE' ? '' : LVN[i.levelClass]);
  function exportGroup(g) {
    Store.query('UserRole/GetLevels', { userGroupId: g.id }).then(x => {
      const items = ((x.ok && x.data && x.data.listItem) || []).filter(i => i.levelShow === 2);
      U.csv(items, [{ label: 'Nhóm menu', text: i => i.parentName || '' }, { label: 'Màn hình / loại duyệt', text: i => i.name || '' }, { label: 'Mức', text: lvText },
        { label: 'Mức chuẩn', text: i => i.stdLevel == null ? '' : i.isApproval ? (i.stdLevel === 'D' ? 'Được duyệt' : '') : (i.stdLevel === 'NONE' ? 'Không' : LVN[i.stdLevel]) }],
      `Quyen-nhom-${U.fileName(g.code || g.name)}.csv`);
      UI.toast('Đã xuất quyền nhóm ' + esc(g.name || ''), 'ok');
    });
  }
  function exportAll() {
    const groups = st.rows.filter(g => !isOld(g));
    UI.toast('Đang lấy quyền ' + groups.length + ' nhóm…', 'info');
    Promise.all(groups.map(g => Store.query('UserRole/GetLevels', { userGroupId: g.id }).then(x => ({ g, items: (x.ok && x.data && x.data.listItem) || [] })))).then(all => {
      const menu = (all[0] ? all[0].items : []).filter(i => i.levelShow === 2);
      const cell = new Map(); all.forEach(({ g, items }) => items.forEach(i => cell.set(g.id + '|' + i.objectMenuId, lvText(i))));
      U.csv(menu, [{ label: 'Nhóm menu', text: i => i.parentName || '' }, { label: 'Màn hình / loại duyệt', text: i => i.name || '' }]
        .concat(all.map(({ g }) => ({ label: g.name + ' (' + g.code + ')', text: i => cell.get(g.id + '|' + i.objectMenuId) || '' }))), 'Ma-tran-quyen-nhom.csv');
      UI.toast('Đã xuất ma trận quyền ' + all.length + ' nhóm', 'ok');
    });
  }

  // ───────────── Trang nhóm ─────────────
  function detail(el, f, re, can) {
    el.innerHTML = '<div class="card panel small muted">Đang tải…</div>';
    const need = st.rows.length ? Promise.resolve() : loadList();
    need.then(() => Promise.all([Store.query('UserGroup/GetDetail', { id: st.id }), Store.query('UserRole/GetLevels', { userGroupId: st.id })])).then(([x, y]) => {
      if (!el.isConnected) return;
      if (!x.ok || !x.data) { st.id = null; return re(); }
      const d = x.data, lv = (y.ok && y.data) || { listItem: [] };
      const g = Object.assign({}, byId(st.id) || {}, d.group || {});
      d.group = g;
      const ro = !can.edit || g.kind === 'AGENT';
      const A = filtered().some(r => r.id === g.id) ? filtered() : st.rows, i = A.findIndex(r => r.id === g.id);
      const n = st.draft.size;
      const acts = `<button type="button" class="btn" id="ugBack">‹ Danh sách</button>`
        + (!ro && n ? `<button type="button" class="btn primary" id="ugSave">Xem lại & lưu (${n})</button>` : '')
        + (can.edit ? `<button type="button" class="btn" data-ga="edit|${g.id}">${I('edit')} Sửa tên / khối / mô tả</button>` : '')
        + (can.add && g.kind !== 'AGENT' ? `<button type="button" class="btn" data-ga="copy|${g.id}">Sao chép thành nhóm mới…</button>` : '')
        + (can.edit && g.hasStandard && g.diffCount ? `<button type="button" class="btn" data-ga="reset|${g.id}">Đặt lại theo ma trận chuẩn…</button>` : '')
        + (can.del && !['ADMIN', 'AGENT'].includes(g.kind) ? (g.isRetired ? `<button type="button" class="btn" data-ga="reactivate|${g.id}">Dùng lại nhóm…</button>` : `<button type="button" class="btn" data-ga="retire|${g.id}">Ngừng dùng…</button>`) : '')
        + (can.del && !['ADMIN', 'AGENT', 'MIRROR'].includes(g.kind) ? `<button type="button" class="btn danger" data-ga="del|${g.id}">Xóa nhóm…</button>` : '')
        + (can.exp ? `<button type="button" class="btn" data-ga="exp|${g.id}">${I('export')} Xuất quyền nhóm (Excel)</button>` : '');
      const info = g.kind === 'HEAD' ? `<div class="notice info ag-strip"><div class="ag-in"><b>Nhóm cộng thêm</b> – dùng <b>kèm</b> nhóm <b>${esc(g.baseGroupName || g.baseGroupCode || '')}</b>: chỉ chứa phần thêm của trưởng (D-202 d). Người là trưởng = ${esc(g.baseGroupCode || '')} + nhóm này; menu / quyền thật = hợp 2 nhóm (xem tab Xem trước menu).</div></div>`
        : g.kind === 'MIRROR' ? `<div class="notice info ag-strip"><div class="ag-in"><b>Vai soi agent</b> – nhóm cũ đã ngừng, 0 người, ẩn khỏi ô chọn nhóm. ${g.agents && g.agents.length ? 'Agent đọc dữ liệu theo quyền Xem của nhóm này; sửa quyền ở đây đổi phạm vi đọc của agent.' : 'Hiện không agent nào soi nhóm này.'}</div></div>`
        : g.kind === 'MANUAL' ? `<div class="notice warn ag-strip"><div class="ag-in"><b>Admin cấp tay</b> – ngoài ma trận chuẩn: bộ sinh mã không cấp / không thu, không có cột "chuẩn". Mọi lần đổi ghi Lịch sử.</div></div>`
        : g.kind === 'AGENT' ? `<div class="notice info ag-strip"><div class="ag-in"><b>Nhóm của agent</b> – tài khoản dịch vụ của agent (AI-2); quyền đọc theo nhóm được soi. Chỉ xem ở đây – quản lý agent ở Trung tâm agent.</div></div>` : '';
      const diffNote = g.diffCount && g.hasStandard ? `<div class="notice warn ag-strip"><div class="ag-in"><b>Lệch ma trận chuẩn ${U.num(g.diffCount)} ô</b> (đã chỉnh tay). Script đặt lại ma trận (D79) sẽ đưa về chuẩn – lọc "Chỉ ô đã đổi / lệch chuẩn" để xem.</div></div>` : '';
      const screens = lv.listItem.filter(it => it.levelShow === 2 && !it.isApproval), apr = lv.listItem.filter(it => it.levelShow === 2 && it.isApproval);
      const curOf = it => st.draft.has(it.objectMenuId) ? st.draft.get(it.objectMenuId) : it.levelClass;
      const aprOn = apr.filter(it => curOf(it) === 'D').length;
      const tabs = [['scr', 'Quyền màn hình', n ? n + ' đổi' : null, n], ['apr', 'Quyền duyệt', aprOn], ['acc', g.kind === 'MIRROR' ? 'Agent dùng' : 'Tài khoản', g.kind === 'MIRROR' ? (g.agents || []).length : g.accounts],
        ['prev', 'Xem trước menu'], ['cmp', 'So sánh'], ['hist', 'Lịch sử']];
      el.innerHTML = APP.header(f, acts, { noNote: true, noSub: true, title: g.name || '' })
        + `<div class="ag-dh">${kindTag(g)}${g.baseGroupCode ? `<span class="small muted">kèm ${esc(g.baseGroupCode)}</span>` : ''}${g.isRetired ? UI.tag('Ngừng dùng', '') : ''}<span class="grow"></span>
          <button type="button" class="btn sm" data-nav="-1" ${A.length < 2 ? 'disabled' : ''} aria-label="Nhóm trước">‹</button><span class="small">${U.num(i + 1)} / ${U.num(A.length)}</span><button type="button" class="btn sm" data-nav="1" ${A.length < 2 ? 'disabled' : ''} aria-label="Nhóm sau">›</button></div>`
        + info + diffNote
        + `<div class="ag-det"><div class="card panel"><div class="panel-title">Thông tin nhóm</div><div class="ag-kv">
            <div>Mã</div><div class="mono">${esc(g.code || '')}</div><div>Khối</div><div>${esc(g.groupBlockName || '')}</div>
            <div>Kiểu</div><div>${esc(kindName(g.kind))}${g.baseGroupCode ? ' · kèm ' + esc(g.baseGroupCode) : ''}</div>
            <div>Mô tả</div><div>${esc(g.description || '–')}</div><div>Tài khoản</div><div><b>${U.num(g.accounts)}</b></div>
            <div>Màn làm / xem</div><div>${U.num(g.screensDo)} / ${U.num(g.screensView)}</div><div>Loại duyệt</div><div>${U.num(g.approvalTypes)}</div>
            ${g.agents && g.agents.length ? `<div>Agent soi</div><div>${g.agents.map(esc).join('<br>')}</div>` : ''}
            <div>Sửa gần nhất</div><div>${when(g.lastModified)}</div></div>
            <div class="panel-title mt">Mức quyền</div><div class="small muted">Xem · Xem, in & xuất · Xem & sửa (thêm, sửa) · Toàn quyền (gồm xóa, nhập file). Quyền duyệt ở tab riêng.</div></div>
          <div class="card ag-card"><div class="tabs ag-tabs">${tabs.map(([k, l, c, warn]) => `<button type="button" class="tab ${st.tab === k ? 'active' : ''}" data-t="${k}">${l}${c != null && c !== '' ? ` <span class="ag-c${warn ? ' warn' : ''}">${esc(String(c))}</span>` : ''}</button>`).join('')}</div>
          <div id="ugTab"></div>${!ro && n && ['scr', 'apr', 'prev'].includes(st.tab) ? `<div class="ag-selbar"><span class="small"><b>${U.num(n)}</b> thay đổi chưa lưu · có hiệu lực ngay với ${U.num(g.accounts)} tài khoản${g.agents && g.agents.length ? ' và agent soi nhóm này' : ''}</span>
            <span class="ag-sb"><button type="button" class="btn" id="sbDrop">Bỏ thay đổi</button>${st.tab !== 'prev' ? '<button type="button" class="btn" id="sbPrev">Xem trước menu</button>' : ''}<button type="button" class="btn primary" id="sbSave">Xem lại & lưu</button></span></div>` : ''}</div></div>`;
      const ask = go => st.draft.size ? UI.confirm(`Bỏ <b>${st.draft.size}</b> thay đổi quyền chưa lưu?`, go, { ok: 'Bỏ thay đổi', danger: true }) : go();
      el.querySelector('#ugBack').onclick = () => ask(() => { st.id = null; st.draft.clear(); re(); });
      el.querySelectorAll('[data-nav]').forEach(b => b.onclick = () => ask(() => { const k = A[(i + Number(b.dataset.nav) + A.length) % A.length]; open(k.id, st.tab === 'cmp' || st.tab === 'hist' ? st.tab : 'scr', re); }));
      el.querySelectorAll('[data-t]').forEach(b => b.onclick = () => { st.tab = b.dataset.t; re(); });
      const save = () => saveDlg(g, lv, re);
      [el.querySelector('#ugSave'), el.querySelector('#sbSave')].forEach(b => b && (b.onclick = save));
      const dr = el.querySelector('#sbDrop'); if (dr) dr.onclick = () => { st.draft.clear(); re(); };
      const pv = el.querySelector('#sbPrev'); if (pv) pv.onclick = () => { st.tab = 'prev'; re(); };
      el.querySelectorAll('[data-ga]').forEach(b => b.onclick = e => { e.stopPropagation(); const [a, id] = b.dataset.ga.split('|'); rowAct(a, id, re, can, d); });
      const host = el.querySelector('#ugTab');
      ({ scr: scrTab, apr: aprTab, acc: accTab, prev: prevTab, cmp: cmpTab, hist: histTab }[st.tab] || scrTab)(host, { d, g, lv, screens, apr, curOf, ro, re, can });
    });
  }

  // Thay đổi nháp: chọn đúng mức chuẩn → gửi đúng 7 cờ chuẩn (giữ tổ hợp tùy chỉnh của ma trận); mức khác → gửi mã mức.
  const flagsOf = b => ({ allowAccess: b[0] === '1', allowAdd: b[1] === '1', allowEdit: b[2] === '1', allowDelete: b[3] === '1', allowPrint: b[4] === '1', allowExport: b[5] === '1', allowImport: b[6] === '1' });
  const draftItems = lv => [...st.draft.entries()].map(([objectMenuId, level]) => {
    const it = lv.listItem.find(z => z.objectMenuId === objectMenuId) || {};
    return it.stdBits && it.stdLevel === level ? Object.assign({ objectMenuId, level: 'CUSTOM' }, flagsOf(it.stdBits)) : { objectMenuId, level };
  });
  const setLv = (it, v) => { v === it.levelClass ? st.draft.delete(it.objectMenuId) : st.draft.set(it.objectMenuId, v); };

  function saveDlg(g, lv, re) {
    const rows = [...st.draft.entries()].map(([id, v]) => {
      const it = lv.listItem.find(z => z.objectMenuId === id) || {};
      const lab = x => it.isApproval ? (x === 'D' ? 'Được duyệt' : 'Không') : LVN[x] || x;
      return `<tr><td>${it.isApproval ? 'Duyệt › ' : esc(it.parentName || '') + ' › '}${esc(it.name || '')}</td><td>${UI.tag(lab(it.levelClass), LV_COLOR[it.levelClass])}</td><td><b>${UI.tag(lab(v), LV_COLOR[v])}</b>${it.stdLevel != null && it.stdLevel !== v ? ' <span class="small ag-std">lệch chuẩn</span>' : ''}</td></tr>`;
    }).join('');
    UI.modal({ title: `Lưu ${st.draft.size} thay đổi – ${esc(g.name || '')}`, size: 'md',
      sub: `Có hiệu lực ngay với ${U.num(g.accounts)} tài khoản${g.agents && g.agents.length ? ' và agent soi nhóm này' : ''}. Ghi Lịch sử.`,
      body: `<div class="table-wrap" style="max-height:360px;overflow:auto"><table class="table dc-table"><thead><tr><th>Mục</th><th>Trước</th><th>Sau</th></tr></thead><tbody>${rows}</tbody></table></div>`,
      foot: '<button type="button" class="btn" data-close>Quay lại</button><button type="button" class="btn primary" id="svGo">Lưu thay đổi</button>',
      onMount: (m, close) => m.querySelector('#svGo').onclick = () => Store.act('UserRole/SaveMany', { json: { userGroupId: g.id, items: draftItems(lv) }, tables: ['UserRole'] }).then(r => {
        if (!r.ok) return; close(); st.draft.clear(); UI.toast(msg(r, 'Đã lưu'), 'ok'); loadList().then(re);
      }) });
  }

  function lvCtl(it, cur, ro) {
    if (ro) return UI.tag(LVN[cur] || cur, LV_COLOR[cur]);
    return `<span class="ag-lv" role="group" aria-label="Mức quyền ${esc(it.name || '')}">${LV.map(([k, l]) => `<button type="button" class="${cur === k ? 'on ' + k : ''}" data-lv="${it.objectMenuId}|${k}" aria-pressed="${cur === k}">${l}</button>`).join('')}</span>`
      + `<select class="select ag-lvsel" data-lvs="${it.objectMenuId}" aria-label="Mức quyền ${esc(it.name || '')}">${LV.map(([k, l]) => `<option value="${k}" ${cur === k ? 'selected' : ''}>${l}</option>`).join('')}</select>`;
  }
  const customNote = it => {
    if (it.level !== 'CUSTOM' || st.draft.has(it.objectMenuId)) return '';
    const f = [['allowAdd', 'thêm'], ['allowEdit', 'sửa'], ['allowDelete', 'xóa'], ['allowPrint', 'in'], ['allowExport', 'xuất'], ['allowImport', 'nhập file']].filter(([k]) => it[k]).map(([, l]) => l).join(', ');
    return f ? `<div class="small muted">gồm: xem${f ? ', ' + f : ''}</div>` : '';
  };

  function scrTab(host, c) {
    const { lv, screens, curOf, ro, re } = c;
    const parents = lv.listItem.filter(it => it.levelShow === 1);
    const q = st.rq.toLowerCase();
    const off = it => it.stdLevel != null && curOf(it) !== it.stdLevel;
    const show = it => (!q || String(it.name || '').toLowerCase().includes(q) || String(it.parentName || '').toLowerCase().includes(q)) && (!st.onlyOn || curOf(it) !== 'NONE')
      && (!st.onlyChg || st.draft.has(it.objectMenuId) || off(it));
    // MENU-TAB: tab của 1 màn lồng ngay dưới màn cha – không tính là màn.
    const groups = parents.map(p => ({ p, all: screens.filter(s => s.parentId === p.objectMenuId) })).map(x => Object.assign(x, { kids: Store.nestTabs(x.all.filter(show), it => it.metaLink) })).filter(x => x.all.length);
    const orphan = screens.filter(s => !parents.some(p => p.objectMenuId === s.parentId));
    if (orphan.length) groups.push({ p: { name: 'Khác', objectMenuId: '' }, all: orphan, kids: orphan.filter(show) });
    const vis = groups.filter(x => x.kids.length);
    host.innerHTML = `<div class="ag-tools"><input class="input ag-search" id="rq" placeholder="Tìm màn hình…" value="${esc(st.rq)}" aria-label="Tìm màn">
        <label class="small ag-chk"><input type="checkbox" id="rOn" ${st.onlyOn ? 'checked' : ''}> Chỉ màn có quyền</label>
        <label class="small ag-chk"><input type="checkbox" id="rChg" ${st.onlyChg ? 'checked' : ''}> ${lv.hasStandard ? 'Chỉ ô đã đổi / lệch chuẩn' : 'Chỉ ô đã đổi'}</label></div>
      ${vis.map(({ p, all, kids }) => `<div class="ag-sect"><span>${esc(p.name || '')}</span><span class="ag-sr">${U.num(all.filter(k => curOf(k) !== 'NONE').length)}/${U.num(all.length)} có quyền${ro ? '' : ` · <select class="select ag-bulk" data-bulk="${p.objectMenuId || ''}" aria-label="Đặt cả nhóm ${esc(p.name || '')}"><option value="">Đặt cả nhóm…</option>${LV.map(([k, l]) => `<option value="${k}">${l}</option>`).join('')}</select>`}</span></div>
        <div class="table-wrap"><table class="table dc-table ag-lvt"><tbody>${kids.map(k => `<tr class="${st.draft.has(k.objectMenuId) ? 'ag-chg' : ''}"><td${k._tab ? ' class="ag-tabrow"' : ''}>${k._tab ? '<span class="tag">tab</span> ' : ''}${esc(k.name || '')}${customNote(k)}</td>
          <td class="ag-lvc">${lvCtl(k, curOf(k), ro)}${off(k) ? `<div class="ag-std">chuẩn: ${esc(LVN[k.stdLevel] || k.stdLevel)}</div>` : ''}</td></tr>`).join('')}</tbody></table></div>`).join('') || '<div class="notice info ag-note">Không có màn nào khớp.</div>'}`;
    const redraw = () => re();
    host.querySelectorAll('[data-lv]').forEach(b => b.onclick = () => { const [id, k] = b.dataset.lv.split('|'); setLv(screens.find(s => s.objectMenuId === id), k); redraw(); });
    host.querySelectorAll('[data-lvs]').forEach(s => s.onchange = () => { setLv(screens.find(x => x.objectMenuId === s.dataset.lvs), s.value); redraw(); });
    host.querySelectorAll('[data-bulk]').forEach(s => s.onchange = () => {
      if (!s.value) return; const grp = groups.find(x => (x.p.objectMenuId || '') === s.dataset.bulk); if (!grp) return;
      grp.all.filter(show).forEach(it => setLv(it, s.value)); redraw();
    });
    const rq = host.querySelector('#rq'); let t; rq.oninput = () => { clearTimeout(t); t = setTimeout(() => { st.rq = rq.value.trim(); scrTab(host, c); const n = host.querySelector('#rq'); n.focus(); n.setSelectionRange(n.value.length, n.value.length); }, 300); };
    host.querySelector('#rOn').onchange = e => { st.onlyOn = e.target.checked; scrTab(host, c); };
    host.querySelector('#rChg').onchange = e => { st.onlyChg = e.target.checked; scrTab(host, c); };
  }

  function aprTab(host, c) {
    const { apr, curOf, ro, re } = c;
    host.innerHTML = `<div class="notice info ag-note">Bật = nhóm này được duyệt loại yêu cầu đó (D-31: Truy cập + Sửa trên mục "Phê duyệt › loại"). Cột phải là các nhóm khác cũng duyệt.</div>`
      + (apr.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Loại yêu cầu</th><th>Được duyệt</th><th>Nhóm duyệt khác</th></tr></thead><tbody>${apr.map(it => {
        const on = curOf(it) === 'D', std = it.stdLevel != null && (it.stdLevel === 'D') !== on;
        return `<tr class="${st.draft.has(it.objectMenuId) ? 'ag-chg' : ''}"><td>${esc(it.name || '')}${std ? `<div class="ag-std">chuẩn: ${it.stdLevel === 'D' ? 'Được duyệt' : 'Không'}</div>` : ''}</td>
          <td>${ro ? (on ? UI.tag('Được duyệt', 'green') : '<span class="muted">Không</span>') : `<label class="ag-sw"><input type="checkbox" data-apr="${it.objectMenuId}" ${on ? 'checked' : ''} aria-label="Được duyệt ${esc(it.name || '')}"><span></span></label>`}</td>
          <td class="small muted">${(it.listApprover || []).map(esc).join(' · ') || '–'}</td></tr>`;
      }).join('')}</tbody></table></div>` : '<div class="notice info ag-note">Chưa có loại duyệt nào trong menu.</div>');
    host.querySelectorAll('[data-apr]').forEach(x => x.onchange = () => {
      const it = apr.find(a => a.objectMenuId === x.dataset.apr);
      x.checked ? setLv(it, 'D') : it.levelClass === 'D' ? st.draft.set(it.objectMenuId, 'NONE') : st.draft.delete(it.objectMenuId);
      re();
    });
  }

  function accTab(host, c) {
    const { d, g, ro, re, can } = c;
    if (g.kind === 'MIRROR') {
      host.innerHTML = (g.agents || []).length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Agent</th><th>Soi quyền</th></tr></thead><tbody>${g.agents.map(a => `<tr><td>${esc(a)}</td><td>Xem theo nhóm này</td></tr>`).join('')}</tbody></table></div>`
        : '<div class="notice info ag-note">Không agent nào soi nhóm này. Nhóm ngừng không nhận tài khoản.</div>';
      return;
    }
    const rows = d.listUser || [];
    const canAcc = !ro && !g.isRetired;
    host.innerHTML = `<div class="ag-tools">${canAcc ? `<button type="button" class="btn primary sm" id="uAdd">${I('plus')} Thêm tài khoản</button>` : ''}<span class="small muted">Bỏ khỏi nhóm: không để tài khoản hết nhóm.${g.kind === 'HEAD' ? ' Tài khoản phải đang ở nhóm ' + esc(g.baseGroupCode || '') + '.' : ''}${g.isRetired ? ' Nhóm đã ngừng – không nhận tài khoản.' : ''}</span></div>`
      + (rows.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Tên đăng nhập</th><th>Người dùng</th><th>Nhóm khác</th><th>Trạng thái</th><th></th></tr></thead><tbody>${rows.map(u => `<tr><td class="mono">${esc(u.userName || '')}</td><td>${esc(u.fullName || '')}</td>
        <td class="small">${(u.otherGroups || []).map(esc).join(', ') || '–'}</td><td>${u.isActive ? UI.tag('Đang hoạt động', 'green') : UI.tag('Đã khóa', '')}</td>
        <td class="ag-ra"><button type="button" class="btn sm" data-uo="${u.id}">Mở</button>${canAcc ? `<span class="hdr-over ag-more"><button type="button" class="btn sm more acts-more" aria-label="Thao tác ${esc(u.userName || '')}" aria-haspopup="menu">⋯</button><div class="acts-menu" role="menu">
          <button type="button" class="btn" data-ua="move|${u.id}">Chuyển sang nhóm khác…</button>${u.isActive ? `<button type="button" class="btn danger" data-ua="lock|${u.id}">Khóa tài khoản…</button>` : ''}<button type="button" class="btn danger" data-ua="rm|${u.id}">Bỏ khỏi nhóm này…</button></div></span>` : ''}</td></tr>`).join('')}</tbody></table></div>`
        : '<div class="notice info ag-note">Nhóm chưa có tài khoản.</div>');
    host.querySelectorAll('[data-uo]').forEach(b => b.onclick = () => APP.go('adm-user-detail?id=' + encodeURIComponent(b.dataset.uo)));
    host.querySelectorAll('[data-ua]').forEach(b => b.onclick = e => {
      e.stopPropagation(); const [a, id] = b.dataset.ua.split('|'), u = rows.find(r => r.id === id) || {};
      if (a === 'rm') {
        if ((u.groupCount || 1) <= 1) return UI.modal({ title: 'Bỏ ' + esc(u.userName || '') + ' khỏi ' + esc(g.name || ''), size: 'sm', body: '<div class="notice warn"><div class="ag-in">Đây là nhóm duy nhất của tài khoản – dùng <b>Chuyển sang nhóm khác</b> hoặc <b>Khóa tài khoản</b>.</div></div>', foot: '<button type="button" class="btn" data-close>Đóng</button>' });
        return UI.confirm(`Bỏ <b>${esc(u.userName || '')}</b> khỏi nhóm <b>${esc(g.name || '')}</b>?${g.kind === 'HEAD' ? ' Còn nhóm ' + esc(g.baseGroupCode || '') + ' – mất phần quyền trưởng.' : ''}`,
          () => Store.act('UserGroup/RemoveUsers', { json: { userGroupId: g.id, userIds: [id] }, tables: ['UserClaim'] }).then(r => { if (r.ok) { UI.toast(msg(r, 'Đã bỏ'), 'ok'); loadList().then(re); } }), { ok: 'Bỏ khỏi nhóm', danger: true });
      }
      if (a === 'lock') return UI.confirm(`Khóa tài khoản <b>${esc(u.userName || '')}</b>? Đăng xuất ngay, không đăng nhập được; giữ nhóm và lịch sử. Mở lại ở màn Tài khoản.`,
        () => Store.act('User/LockMany', { json: { userIds: [id] }, tables: ['User'] }).then(r => { if (r.ok) { UI.toast(msg(r, 'Đã khóa'), 'ok'); re(); } }), { ok: 'Khóa', danger: true });
      if (a === 'move') {
        const opts = st.rows.filter(x => !isOld(x) && x.id !== g.id && x.kind !== 'HEAD').sort((p, q) => String(p.name).localeCompare(String(q.name)));
        UI.modal({ title: 'Chuyển ' + esc(u.userName || '') + ' sang nhóm khác', size: 'sm',
          body: `<div class="field"><label>Nhóm mới <span class="req">*</span></label><select class="select" id="mvG"><option value="">– Chọn nhóm –</option>${opts.map(x => `<option value="${x.id}">${esc(x.name || '')} (${esc(x.code || '')})</option>`).join('')}</select></div><p class="small muted">Bỏ khỏi ${esc(g.name || '')}, thêm vào nhóm mới cùng lúc.</p>`,
          foot: '<button type="button" class="btn" data-close>Đóng</button><button type="button" class="btn primary" id="mvGo">Chuyển</button>',
          onMount: (m, close) => m.querySelector('#mvGo').onclick = () => {
            const ng = m.querySelector('#mvG').value; if (!ng) return UI.toast('Chọn nhóm mới', 'err');
            Store.act('User/SetGroupsMany', { json: { userIds: [id], addGroupIds: [ng], removeGroupIds: [g.id] }, tables: ['UserClaim'] }).then(r => { if (r.ok) { close(); UI.toast(msg(r, 'Đã chuyển nhóm'), 'ok'); loadList().then(re); } });
          } });
      }
    });
    const ab = host.querySelector('#uAdd'); if (!ab) return;
    ab.onclick = () => UI.modal({ title: 'Thêm tài khoản vào nhóm ' + esc(g.name || ''), size: 'md', body: '<input class="input mb" id="uQ" placeholder="Tìm tên đăng nhập, họ tên, mã nhân viên"><div id="uL" style="max-height:340px;overflow:auto" class="small muted">Gõ để tìm…</div>',
      foot: '<button type="button" class="btn" data-close>Hủy</button><button type="button" class="btn primary" id="uGo">Thêm</button>',
      onMount: (m, close) => {
        const pick = new Set(), have = new Set(rows.map(r => r.id)), q = m.querySelector('#uQ'), L = m.querySelector('#uL'); let t;
        const load = () => Store.query('User/GetList', { keyword: q.value.trim() || null }).then(x => {
          const list = ((x.ok && x.data && x.data.listItem) || []).filter(u => !have.has(u.id)).slice(0, 50);
          L.innerHTML = list.length ? list.map(u => `<label style="display:block;padding:3px 0"><input type="checkbox" data-u="${u.id}" ${pick.has(u.id) ? 'checked' : ''}> <span class="mono">${esc(u.userName || '')}</span> ${esc(u.fullName || '')}</label>`).join('') : 'Không tìm thấy tài khoản';
          L.querySelectorAll('[data-u]').forEach(cb => cb.onchange = () => cb.checked ? pick.add(cb.dataset.u) : pick.delete(cb.dataset.u));
        });
        q.oninput = () => { clearTimeout(t); t = setTimeout(load, 300); }; load();
        m.querySelector('#uGo').onclick = () => { if (!pick.size) return UI.toast('Chọn ít nhất 1 tài khoản', 'err'); Store.act('UserGroup/AddUsers', { json: { userGroupId: g.id, userIds: [...pick] }, tables: ['UserClaim'] }).then(r => { if (r.ok) { close(); UI.toast(msg(r, 'Đã thêm'), 'ok'); loadList().then(re); } }); };
      } });
  }

  function prevTab(host, c) {
    const { g, lv } = c;
    host.innerHTML = '<div class="ag-pad small muted">Đang dựng menu…</div>';
    const get = items => Store.act('UserRole/GetPreviewDraft', { json: { userGroupId: g.id, items }, quiet: true }).then(r => (r.ok && r.data) || {});
    Promise.all([get([]), get(draftItems(lv))]).then(([a, b]) => {
      if (!host.isConnected) return;
      const names = m => { const s = new Set(); (m.listMenu || []).forEach(p => (p.children || []).forEach(k => s.add(k.objectMenuId))); return s; };
      const sa = names(a), sb = names(b);
      const col = (m, other, mark) => (m.listMenu || []).map(p => { const kids = (p.children || []).filter(k => !Store.tabOf(k.metaLink)); return kids.length ? `<div class="ag-pg">${esc(p.objectMenuName || '')}</div>` + kids.map(k => `<div class="ag-pi"><span>${esc(k.objectMenuName || '')}</span>${mark && !other.has(k.objectMenuId) ? UI.tag('mới', 'green') : ''}</div>`).join('') : ''; }).join('') || '<div class="ag-pi muted">Không thấy màn nào.</div>';
      const gone = [...sa].filter(x => !sb.has(x)).length;
      host.innerHTML = `<div class="ag-prev"><div><div class="small"><b>Đang dùng</b>${g.kind === 'HEAD' ? ' (' + esc(g.baseGroupCode || '') + ' + nhóm này)' : ''} · ${U.num(a.screenCount || 0)} màn</div><div class="ag-pnav">${col(a, sb, false)}</div></div>
        <div><div class="small"><b>Sau khi lưu</b> (${U.num(st.draft.size)} thay đổi) · ${U.num(b.screenCount || 0)} màn${gone ? ' · ' + UI.tag(`mất ${gone} màn`, 'orange') : ''}</div><div class="ag-pnav">${col(b, sa, true)}</div></div></div>
        <div class="ag-pad small muted">Chưa tính quyền từ nhóm khác của từng người.</div>`;
    });
  }

  function cmpTab(host, c) {
    const { g } = c;
    const groups = st.rows.filter(x => x.id !== g.id && !isOld(x)).sort((a, b) => String(a.name).localeCompare(String(b.name)));
    host.innerHTML = `<div class="ag-tools"><span class="small">So với:</span><select class="select ag-sel" id="cG"><option value="">– Chọn nhóm –</option>${groups.map(x => `<option value="${x.id}" ${st.cmp === x.id ? 'selected' : ''}>${esc(x.name || '')} (${esc(x.code || '')})</option>`).join('')}</select><span class="small muted">Chỉ hiện màn khác nhau</span></div><div id="cR"></div>`;
    const s = host.querySelector('#cG'); s.onchange = () => { st.cmp = s.value; cmpTab(host, c); };
    if (!st.cmp) return;
    Store.query('UserRole/Compare', { groupA: g.id, groupB: st.cmp }).then(x => {
      const m = (x.ok && x.data) || {}, rows = m.listItem || [];
      host.querySelector('#cR').innerHTML = `<div class="ag-pad small muted">${U.num(m.same || 0)} màn giống nhau · ${U.num(rows.length)} màn khác nhau</div>${rows.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Màn hình</th><th>${esc(m.groupA || '')}</th><th>${esc(m.groupB || '')}</th></tr></thead><tbody>${rows.map(r => `<tr><td>${esc(r.parentName || '')} › ${esc(r.name || '')}</td><td>${UI.tag(LVN[r.levelA] || r.levelA, LV_COLOR[r.levelA])}</td><td>${UI.tag(LVN[r.levelB] || r.levelB, LV_COLOR[r.levelB])}</td></tr>`).join('')}</tbody></table></div>` : '<div class="notice info ag-note">Hai nhóm có quyền giống nhau.</div>'}`;
    });
  }

  function histTab(host, c) {
    const rows = c.d.listHistory || [];
    host.innerHTML = rows.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Lúc</th><th>Người</th><th>Việc</th><th>Chi tiết</th></tr></thead><tbody>${rows.map(h => `<tr><td class="small">${esc(U.dt(h.at))}</td><td>${esc(h.by || 'hệ thống')}</td><td>${esc(h.action || '')}</td><td class="small" style="white-space:pre-line">${esc(String(h.changes || '').replace(/^- /gm, '• '))}</td></tr>`).join('')}</tbody></table></div>` : '<div class="notice info ag-note">Chưa có lịch sử.</div>';
  }
})();

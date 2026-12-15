/* UI-6.41 (D-122) + ORG-LOC-1 (D-159): "Công ty & đơn vị" (adm-orgunit; adm-company ẩn – link cũ mở tab Thông tin công ty).
 * - Đầu màn: chữ viết tắt + tên công ty + MST + trạng thái (nhiều công ty → ô chọn); 3 tab:
 *   Thông tin công ty · Cơ cấu tổ chức (số đơn vị) · Địa điểm chấm công (số điểm). Tham số ?tab=info|org|loc, ?company=1 → Thông tin công ty.
 * - Thông tin công ty: Hồ sơ pháp nhân (cột sẵn có của Company, Sửa theo quyền adm-company) + Xem trước đầu phiếu in (đúng bố cục PrintRenderer)
 *   + Tóm tắt (đơn vị · nhân viên → tab Cơ cấu; điểm · chưa có vị trí → tab Địa điểm).
 * - Cơ cấu tổ chức: cây (GetOrgTree) + chi tiết đơn vị như UI-6.41, bỏ khung pháp nhân; gốc cây = công ty → tab Thông tin công ty;
 *   chi tiết đơn vị có dòng "Điểm chấm công".
 * - Địa điểm chấm công (KitchenWorkstation loại ATTENDANCE – GAP-HR-ATTLOC): bảng điểm (vị trí / Xem bản đồ, bán kính, lần in QR) + Đặt / Sửa vị trí
 *   (APP.geoPickDialog – modules/geo-pick.js) + In QR / In lại mã mới / Sao chép link (ATT-QR-1) + ＋ Thêm điểm + sơ đồ vòng bán kính (vẽ tương đối,
 *   không nhúng bản đồ ngoài). Quyền như màn trạm của ATT-QR-1 (prod-line: Xem = danh sách, Sửa = thêm / đặt vị trí / in).
 * Chế độ DEMO giữ màn cũ. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const st = { sel: null, q: '', noMgr: false, tab: 'emp', main: 'info', co: null, pt: null };
  const ref = n => (Store.refList ? Store.refList(n) : []) || [];
  const ICON = { COMPANY_ROOT: 'building', COMPANY: 'building', BRANCH: 'home', KITCHEN: 'home', BOARD: 'users', DIVISION: 'layers', DEPARTMENT: 'panel', TEAM: 'users', WAREHOUSE: 'box' };
  const base = APP.SCREENS['adm-orgunit'];
  const GEO = () => window.DCGEO || { mapsUrl: (a, b) => `https://www.google.com/maps?q=${a},${b}`, fmt: v => String(v) };
  const qrDate = v => { const d = v ? new Date(v) : null; return d && !isNaN(d) ? String(d.getDate()).padStart(2, '0') + '/' + String(d.getMonth() + 1).padStart(2, '0') + '/' + d.getFullYear() : ''; };
  const abbr = s => String(s || '').replace(/^(công ty|cty)\s+/i, '').replace(/^(cổ phần|tnhh( một thành viên| mtv)?|cp)\s+/i, '').split(/\s+/).filter(Boolean).slice(0, 2).map(w => w[0]).join('').toUpperCase() || 'DC';

  APP.register('adm-orgunit', (el, f, p) => {
    if (!Store.isLive) return base(el, f, p);
    if (p && p.company) st.main = 'info';
    if (p && ['info', 'org', 'loc'].includes(p.tab)) st.main = p.tab;
    const re = () => APP.SCREENS['adm-orgunit'](el, f, {});
    const canEdit = Store.perm('adm-orgunit').edit !== false, canAdd = Store.perm('adm-orgunit').add !== false;
    const qp = (() => { try { return Store.perm('prod-line') || {}; } catch (e) { return {}; } })();
    el.innerHTML = APP.header(f, '<span id="ogAct" class="row-flex" style="gap:8px;flex-wrap:wrap"></span>', { noNote: true })
      + `<div id="ogCo" class="card panel og-co"><div class="small muted">Đang tải…</div></div><div class="tabs c360-tabs og-tabs" id="ogTabs"></div><div id="ogBody"></div>`;
    let tree = [], flat = [], sum = {}, points = null, ptMsg = '';
    const loadPts = () => (qp.access ? Store.query('AttendanceQr/GetList') : Promise.resolve({ ok: false, message: 'Tài khoản chưa có quyền xem Điểm chấm công (quyền Xem màn Dây chuyền bếp – trạm).' }));
    const setPts = q => { points = q.ok ? ((q.list && q.list.length ? q.list : q.data) || []) : null; ptMsg = q.message || ''; };
    Promise.all([Store.query('OrganizationUnit/GetOrgTree'), Store.query('OrganizationUnit/GetSummary'), Store.ensure('Employee'), Store.ensure('Company'), loadPts()]).then(([t, s, , , q]) => {
      if (!el.isConnected || !el.querySelector('#ogBody')) return;
      tree = (t.ok && t.data) || []; flat = [];
      const walk = (n, parents) => { flat.push({ n, parents }); (n.children || []).forEach(c => walk(c, parents.concat([n]))); };
      tree.forEach(n => walk(n, []));
      sum = (s.ok && s.data) || {};
      setPts(q);
      const cos = tree.filter(n => n.isCompany);
      if (!st.co || !cos.some(c => c.id === st.co)) st.co = (cos[0] || {}).id || null;
      draw();
    });
    const reloadPts = () => loadPts().then(q => { if (!el.isConnected || !el.querySelector('#ogBody')) return; setPts(q); draw(); });
    const selected = () => flat.find(x => x.n.id === st.sel);
    const companies = () => tree.filter(n => n.isCompany);
    const coNode = () => tree.find(n => n.id === st.co) || {};
    const myPoints = () => (points || []).filter(x => companies().length < 2 || !x.companyId || x.companyId === st.co);
    const unitCount = () => flat.filter(x => !x.n.isCompany && (companies().length < 2 || (x.parents[0] && x.parents[0].id === st.co))).length;

    function draw() {
      drawCo(); drawTabs(); drawAct();
      if (st.main === 'org') drawOrg(); else if (st.main === 'loc' && points) drawLoc(); else drawInfo();
    }
    function drawCo() {
      const n = coNode(), c = Store.get('Company', st.co) || {}, cos = companies();
      el.querySelector('#ogCo').innerHTML = `<div class="og-logo" aria-hidden="true">${esc(abbr(c.Name || n.name))}</div><div style="flex:1;min-width:0"><h2 class="og-co-name">${esc(c.Name || n.name || 'Chưa có công ty')}</h2><div class="small muted">${[c.TaxCode && 'MST ' + esc(c.TaxCode), c.Status === 'Inactive' || n.status === 'Inactive' ? 'Ngừng hoạt động' : 'Hoạt động'].filter(Boolean).join(' · ')}</div></div>`
        + (cos.length > 1 ? `<select class="select og-co-pick" id="ogCoPick" aria-label="Chọn công ty">${cos.map(x => `<option value="${x.id}" ${x.id === st.co ? 'selected' : ''}>${esc(x.name || '')}</option>`).join('')}</select>` : '');
      const pk = el.querySelector('#ogCoPick'); if (pk) pk.onchange = () => { st.co = pk.value; st.sel = null; draw(); };
    }
    function drawTabs() {
      // GOLIVE-1.2 (G-QY-1): không có quyền xem điểm chấm công (Dây chuyền bếp) → ẩn tab, không hiện "không có quyền xem".
      const tabs = [['info', 'Thông tin công ty', null], ['org', 'Cơ cấu tổ chức', unitCount()], ...(points ? [['loc', 'Địa điểm chấm công', myPoints().length]] : [])];
      const box = el.querySelector('#ogTabs');
      box.innerHTML = tabs.map(([k, l, n]) => `<button class="tab ${st.main === k ? 'active' : ''}" data-main="${k}">${l}${n !== null ? ` <span class="og-cnt">${U.num(n)}</span>` : ''}</button>`).join('');
      box.querySelectorAll('[data-main]').forEach(b => b.onclick = () => { st.main = b.dataset.main; draw(); });
    }
    function drawAct() {
      const a = el.querySelector('#ogAct');
      if (st.main === 'org') {
        a.innerHTML = `<input class="input" id="ogQ" placeholder="Tìm đơn vị" value="${esc(st.q)}" style="width:220px">${canAdd ? `<button class="btn primary" id="ogNew">${I('plus')} Thêm đơn vị</button>` : ''}`;
        const q = a.querySelector('#ogQ'); let tq; q.oninput = () => { clearTimeout(tq); tq = setTimeout(() => { st.q = q.value; drawTree(); }, 250); };
        const nb = a.querySelector('#ogNew'); if (nb) nb.onclick = () => unitForm(null, selected() && !selected().n.isCompany ? selected().n.id : st.co ? 'c:' + st.co : null, re);
      } else if (st.main === 'loc' && points && qp.edit) {
        const ready = myPoints().filter(x => x.hasGps && x.status !== 'Inactive');
        a.innerHTML = `${ready.length ? `<button class="btn" id="ogPrintAll">${I('print')} In QR (${U.num(ready.length)} điểm)</button>` : ''}<button class="btn primary" id="ogAddPt">${I('plus')} Thêm điểm</button>`;
        const pa = a.querySelector('#ogPrintAll'); if (pa) pa.onclick = () => printQr(ready.map(x => x.id));
        a.querySelector('#ogAddPt').onclick = () => pointForm(null);
      } else a.innerHTML = '';
    }
    const goLoc = id => { st.main = 'loc'; if (id) st.pt = id; draw(); };

    // ---------- tab Thông tin công ty ----------
    function drawInfo() {
      const box = el.querySelector('#ogBody'), n = coNode(), c = Store.get('Company', st.co) || {}, canCo = Store.perm('adm-company').edit !== false && !!c.Id;
      const pts = myPoints(), noLoc = pts.filter(x => !x.hasGps).length;
      const kv = (l, v) => `<div><label>${l}</label><span>${v ? esc(v) : '<span class="muted">–</span>'}</span></div>`;
      const today = new Date(), d2 = x => String(x).padStart(2, '0');
      box.innerHTML = `<div class="og-g2"><div class="card panel"><div class="spread"><div><div class="panel-title">Hồ sơ pháp nhân</div><div class="small muted">In ở đầu mọi phiếu in, hóa đơn và tệp Excel</div></div>${canCo ? `<button class="btn" id="coEdit">${I('settings')} Sửa</button>` : ''}</div>
          <div class="kv og-kv mt">${kv('Tên đầy đủ', c.Name || n.name)}${kv('Mã công ty', c.Code || n.code)}${kv('Mã số thuế', c.TaxCode)}${kv('Địa chỉ đăng ký', c.Address)}${kv('Điện thoại', c.Phone)}${kv('Email', c.Email)}${kv('Ghi chú', c.Note)}</div></div>
        <div class="og-col"><div class="card panel"><div class="panel-title mb">Xem trước đầu phiếu in</div>
            <div class="og-slip"><div class="og-slip-h"><div><b class="og-slip-co">${esc(c.Name || n.name || '')}</b>${c.Address ? `<div>Địa chỉ: ${esc(c.Address)}</div>` : ''}${c.Phone ? `<div>Điện thoại: ${esc(c.Phone)}</div>` : ''}${c.TaxCode ? `<div>MST: ${esc(c.TaxCode)}</div>` : ''}</div><b class="og-slip-form">Mẫu số 02 - VT</b></div>
              <div class="og-slip-t">PHIẾU XUẤT KHO</div><div class="og-slip-d">Ngày ${d2(today.getDate())} tháng ${d2(today.getMonth() + 1)} năm ${today.getFullYear()} – Số: PX-…</div></div>
            <div class="small muted mt">Mẫu đầu phiếu lấy từ hồ sơ pháp nhân – sửa hồ sơ thì mọi phiếu in sau đó đổi theo.${!c.TaxCode || !c.Address ? ' <span class="bad">Còn thiếu ' + [!c.Address && 'địa chỉ', !c.TaxCode && 'mã số thuế'].filter(Boolean).join(', ') + '.</span>' : ''}</div></div>
          <div class="card panel"><div class="panel-title mb">Tóm tắt</div><div class="kv og-kv">
            <div><label>Cơ cấu tổ chức</label><span><a href="javascript:void 0" data-go="org">${U.num(unitCount())} đơn vị · ${U.num(sum.employees || 0)} nhân viên ›</a></span></div>
            ${points ? `<div><label>Địa điểm chấm công</label><span><a href="javascript:void 0" data-go="loc">${U.num(pts.length)} điểm${noLoc ? ` · <span class="bad">${U.num(noLoc)} chưa có vị trí</span>` : ''} ›</a></span></div>` : ''}</div></div></div></div>`;
      box.querySelectorAll('[data-go]').forEach(a => a.onclick = () => { st.main = a.dataset.go; draw(); });
      const ce = box.querySelector('#coEdit'); if (ce) ce.onclick = () => companyForm(c, re);
    }

    // ---------- tab Cơ cấu tổ chức ----------
    function drawOrg() {
      const box = el.querySelector('#ogBody'), d = sum;
      box.innerHTML = `<div id="ogKpi" class="kpis"></div><div class="og-wrap"><div class="card panel" id="ogTree"></div><div id="ogDetail"></div></div>`;
      el.querySelector('#ogKpi').innerHTML = UI.kpi('Đơn vị đang hoạt động', U.num(d.activeUnits || 0), `${U.num(d.companies || 0)} công ty · ${U.num(d.kitchens || 0)} bếp · ${U.num(d.teams || 0)} tổ / phòng`, 'flow', 'green')
        + UI.kpi('Nhân viên', U.num(d.employees || 0), 'đã gắn đơn vị', 'users', 'blue')
        + UI.kpi('Chưa có trưởng đơn vị', U.num(d.noManager || 0), d.noManager ? 'bấm để lọc' : '', 'alert', d.noManager ? 'red' : 'green').replace('<article ', '<article data-k="nomgr" style="cursor:pointer" ')
        + UI.kpi('Nhân viên chưa gắn đơn vị', U.num(d.employeesNoUnit || 0), d.employeesNoUnit ? 'bấm để xem' : '', 'user', d.employeesNoUnit ? 'orange' : 'green').replace('<article ', '<article data-k="nounit" style="cursor:pointer" ');
      el.querySelector('[data-k="nomgr"]').onclick = () => { st.noMgr = !st.noMgr; drawTree(); };
      el.querySelector('[data-k="nounit"]').onclick = () => APP.go('adm-employee');
      if (selected() && selected().n.isCompany) st.sel = null;
      drawTree(); drawDetail();
    }
    function drawTree() {
      const box = el.querySelector('#ogTree'); if (!box) return;
      const k = st.q.trim().toLowerCase();
      const match = n => (!k || String(n.name || '').toLowerCase().includes(k) || String(n.code || '').toLowerCase().includes(k)) && (!st.noMgr || n.noManager);
      const keep = n => match(n) || (n.children || []).some(keep);
      const node = (n, depth) => keep(n) || n.isCompany || depth === 0 ? `<div class="og-node ${n.id === st.sel ? 'on' : ''} ${n.isCompany || depth === 0 ? 'og-root' : ''}" data-n="${n.id}" style="padding-left:${8 + depth * 16}px" ${n.isCompany ? 'title="Mở tab Thông tin công ty"' : ''}>${I(ICON[n.unitType] || (n.isCompany ? 'building' : 'panel'))}<span style="flex:1">${esc(n.name || '')}${n.status === 'Inactive' ? ' <span class="small muted">(ngừng)</span>' : ''}</span>${n.noManager ? '<span class="tag red" style="font-size:10px">chưa có trưởng</span>' : ''}<span class="small muted">${U.num(n.totalEmployees || 0)}</span></div>${(n.children || []).map(c => node(c, depth + 1)).join('')}` : '';
      // Công ty chỉ có 1 đơn vị gốc cùng tên (đơn vị loại Công ty) → hiện 1 dòng (đơn vị thật, sửa được), tránh 2 dòng trùng tên.
      const same = (a, b) => String(a || '').trim().toLowerCase() === String(b || '').trim().toLowerCase();
      const roots = tree.filter(n => !n.isCompany || n.id === st.co || companies().length < 2).map(n => n.isCompany && (n.children || []).length === 1 && same(n.children[0].name, n.name) ? n.children[0] : n);
      box.innerHTML = `<div class="panel-title mb">Sơ đồ tổ chức</div>${st.noMgr ? '<div class="notice warn mb">Đang lọc đơn vị chưa có trưởng <button class="btn xs" id="ogNm">Bỏ lọc</button></div>' : ''}${roots.map(n => node(n, 0)).join('') || '<div class="empty">Chưa có đơn vị.</div>'}`;
      box.querySelectorAll('[data-n]').forEach(d => d.onclick = () => {
        const x = flat.find(y => y.n.id === d.dataset.n);
        if (x && x.n.isCompany) { st.co = x.n.id; st.main = 'info'; draw(); return; }
        st.sel = d.dataset.n; drawTree(); drawDetail(); if (window.innerWidth < 900) el.querySelector('#ogDetail').scrollIntoView({ behavior: 'instant', block: 'start' });
      });
      const nm = box.querySelector('#ogNm'); if (nm) nm.onclick = () => { st.noMgr = false; drawTree(); };
    }
    function drawDetail() {
      const box = el.querySelector('#ogDetail'), s = selected(); if (!box) return;
      if (!s || s.n.isCompany) { box.innerHTML = '<div class="card panel small muted">Chọn đơn vị bên trái để xem trưởng, nhân viên, kho, điểm chấm công. Thông tin pháp nhân ở tab <a href="javascript:void 0" data-go="info">Thông tin công ty</a>.</div>'; box.querySelector('[data-go]').onclick = () => { st.main = 'info'; draw(); }; return; }
      const n = s.n, kids = n.children || [];
      const kidTable = `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Đơn vị</th><th>Loại</th><th>Trưởng đơn vị</th><th class="num">Nhân viên</th></tr></thead><tbody>${kids.map(c => `<tr data-go="${c.id}" style="cursor:pointer"><td><b>${esc(c.name || '')}</b><div class="small muted">${esc(c.code || '')}</div></td><td>${esc(c.unitTypeName || '')}</td><td>${c.managerName ? esc(c.managerName) : '<span class="bad small">chưa có</span>'}</td><td class="num">${U.num(c.totalEmployees || 0)}</td></tr>`).join('') || '<tr><td colspan="4" class="muted">Chưa có đơn vị trực thuộc</td></tr>'}</tbody></table></div>`;
      const path = s.parents.map(x => esc(x.name || '')).join(' › ');
      const pts = (points || []).filter(x => x.organizationUnitId === n.id);
      const ptLine = points === null ? ''
        : pts.length ? pts.map(x => `<a href="javascript:void 0" data-pt="${x.id}">${esc(x.name || x.code || '')} · ${x.hasGps ? U.num(x.radiusMeters || 0) + ' m' : 'chưa có vị trí'} ›</a>`).join('<br>')
        : `<span class="muted">Chưa có</span>${qp.edit ? ' <a href="javascript:void 0" data-pt="">＋ Thêm</a>' : ''}`;
      box.innerHTML = `<div class="card panel"><div class="small muted">${path}</div><div class="spread"><h2 style="margin:2px 0">${esc(n.name || '')} ${UI.tag(n.unitTypeName || '', 'blue')} ${n.status === 'Inactive' ? UI.tag('Ngừng hoạt động', '') : UI.tag('Hoạt động', 'green')}</h2></div>
        <div class="kv mt"><div><label>Mã</label><span>${esc(n.code || '')}</span></div><div><label>Trưởng đơn vị</label><span>${n.managerName ? esc(n.managerName) : '<span class="bad">Chưa có</span>'}${canEdit ? ` <a href="javascript:void 0" id="ogMgr">${n.managerName ? 'đổi' : 'chọn ngay'}</a>` : ''}</span></div><div><label>Nhân viên (gồm đơn vị con)</label><span>${U.num(n.totalEmployees || 0)}</span></div><div><label>Kho</label><span>${U.num(n.warehouseCount || 0)}</span></div>${points === null ? '' : `<div><label>Điểm chấm công</label><span>${ptLine}</span></div>`}</div>
        ${canEdit || canAdd ? `<div class="row-flex mt" style="gap:6px;flex-wrap:wrap">${canAdd ? `<button class="btn sm" id="ogChild">${I('plus')} Đơn vị con</button>` : ''}${canEdit ? `<button class="btn sm" id="ogEdit">Sửa</button><button class="btn sm" id="ogMove">Chuyển sang đơn vị khác</button><button class="btn sm ${n.status === 'Inactive' ? '' : 'danger'}" id="ogSt">${n.status === 'Inactive' ? 'Hoạt động lại' : 'Ngừng hoạt động'}</button>` : ''}</div>` : ''}
        <div class="small muted mt">Tab này chỉ là bộ máy (đơn vị, trưởng, nhân viên). Thông tin pháp nhân ở tab Thông tin công ty.</div></div>
        <div class="tabs c360-tabs">${[['emp', 'Nhân viên'], ['kids', 'Đơn vị con'], ['wh', 'Kho'], ['his', 'Lịch sử']].map(([k, l]) => `<button class="tab ${st.tab === k ? 'active' : ''}" data-ot="${k}">${l}</button>`).join('')}</div><div class="card panel" id="ogPane"></div>`;
      const pane = box.querySelector('#ogPane');
      box.querySelectorAll('[data-ot]').forEach(b => b.onclick = () => { st.tab = b.dataset.ot; drawDetail(); });
      box.querySelectorAll('[data-pt]').forEach(a => a.onclick = () => { if (a.dataset.pt) goLoc(a.dataset.pt); else pointForm(null, n.id); });
      const ids = new Set(); const col = x => { ids.add(x.id); (x.children || []).forEach(col); }; col(n);
      if (st.tab === 'emp') {
        const emps = Store.rows('Employee').filter(e => !e.IsDeleted && ids.has(e.OrganizationUnitId) && e.Status !== 'Resigned');
        pane.innerHTML = emps.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Nhân viên</th><th>Đơn vị</th><th>Chức vụ</th></tr></thead><tbody>${emps.map(e => `<tr data-emp="${e.Id}" style="cursor:pointer"><td><b>${esc(e.FullName || '')}</b><div class="small muted">${esc(e.Code || '')}</div></td><td>${esc(Store.label('OrganizationUnit', e.OrganizationUnitId))}</td><td>${esc(Store.label('Position', e.PositionId))}</td></tr>`).join('')}</tbody></table></div>` : '<div class="empty">Chưa có nhân viên.</div>';
        pane.querySelectorAll('[data-emp]').forEach(r => r.onclick = () => APP.go('adm-employee-360?id=' + r.dataset.emp));
      } else if (st.tab === 'kids') { pane.innerHTML = kidTable; }
      else if (st.tab === 'wh') { Store.ensure('Warehouse').then(() => { const wh = Store.rows('Warehouse').filter(w => !w.IsDeleted && ids.has(w.OrganizationUnitId)); pane.innerHTML = wh.length ? wh.map(w => `<div>${esc(w.Name || '')} <span class="small muted">${esc(w.Code || '')}</span></div>`).join('') : '<div class="empty">Chưa có kho.</div>'; }); }
      else if (UI.history) UI.history('OrganizationUnit', n.id, pane);
      const b = id => box.querySelector('#' + id);
      if (b('ogChild')) b('ogChild').onclick = () => unitForm(null, n.id, re);
      if (b('ogEdit')) b('ogEdit').onclick = () => unitForm(n, null, re);
      if (b('ogMove')) b('ogMove').onclick = () => moveDlg(n, re);
      if (b('ogSt')) b('ogSt').onclick = () => UI.confirm(n.status === 'Inactive' ? `Cho <b>${esc(n.name || '')}</b> hoạt động lại?` : `Ngừng hoạt động <b>${esc(n.name || '')}</b>? Chỉ được khi không còn nhân viên đang làm và đơn vị con đang hoạt động.`,
        () => Store.act('OrganizationUnit/SetStatus', { json: { id: n.id, status: n.status === 'Inactive' ? 'Active' : 'Inactive' }, tables: ['OrganizationUnit'] }).then(r => { if (r.ok) { UI.toast(esc(r.res && r.res.responseMessage || 'Đã cập nhật'), 'ok'); re(); } }), { ok: n.status === 'Inactive' ? 'Hoạt động lại' : 'Ngừng hoạt động', danger: n.status !== 'Inactive' });
      if (b('ogMgr')) b('ogMgr').onclick = () => managerDlg(n, re);
      box.querySelectorAll('[data-go]').forEach(r => r.onclick = () => { st.sel = r.dataset.go; drawTree(); drawDetail(); });
    }

    // ---------- tab Địa điểm chấm công ----------
    function drawLoc() {
      const box = el.querySelector('#ogBody');
      if (!points) { box.innerHTML = `<div class="notice warn">${I('alert')}<div>${esc(ptMsg || 'Không tải được danh sách điểm chấm công')}</div></div>`; return; }
      const pts = myPoints(), ed = !!qp.edit;
      if (!st.pt || !pts.some(x => x.id === st.pt)) st.pt = (pts.find(x => x.hasGps) || pts[0] || {}).id || null;
      const rows = pts.map(x => `<tr data-pr="${x.id}" class="${x.id === st.pt ? 'og-pt-on' : ''}" style="cursor:pointer">
          <td><b>${esc(x.name || '')}</b><div class="small muted">${esc(x.code || '')}${x.status === 'Inactive' ? ' · ngừng' : ''}</div></td>
          <td>${esc(x.organizationUnitName || '–')}</td>
          <td>${x.hasGps ? `${UI.tag('Đã đặt', 'green')}<div class="small"><a href="${GEO().mapsUrl(x.latitude, x.longitude)}" target="_blank" rel="noopener">Xem bản đồ</a></div>` : UI.tag('Chưa có vị trí', 'orange')}</td>
          <td class="num">${x.hasGps ? U.num(x.radiusMeters || 0) + ' m' : '–'}</td>
          <td class="num">lần ${esc(String(x.version || 1))}${x.rotatedAt ? `<div class="small muted">đổi ${esc(qrDate(x.rotatedAt))}</div>` : ''}</td>
          ${ed ? `<td class="t-right nowrap"><button class="btn sm ${x.hasGps ? '' : 'primary'}" data-ploc="${x.id}">${x.hasGps ? 'Sửa vị trí' : 'Đặt vị trí'}</button> <button class="btn sm" data-pqr="${x.id}" ${x.hasGps && x.status !== 'Inactive' ? '' : 'disabled title="Đặt vị trí trước khi in mã QR"'}>In QR</button> <button class="btn sm" data-pedit="${x.id}">Sửa</button></td>` : ''}</tr>`).join('');
      box.innerHTML = `<div class="og-g2 og-loc"><div class="card panel"><div class="panel-title">Địa điểm chấm công</div><div class="small muted">Nhân viên quét QR / chấm GPS phải đứng trong bán kính của điểm. Bàn nấu (màn Dây chuyền bếp) không dùng để chấm công.</div>
          ${pts.length ? `<div class="table-wrap mt"><table class="table dc-table og-pt-t"><thead><tr><th>Điểm</th><th>Đơn vị</th><th>Vị trí</th><th class="num">Bán kính</th><th class="num">Lần in QR</th>${ed ? '<th></th>' : ''}</tr></thead><tbody>${rows}</tbody></table></div>`
            : `<div class="empty mt">Chưa có điểm chấm công.${ed ? ' Bấm <b>＋ Thêm điểm</b>, đặt vị trí rồi in mã QR dán tại cổng.' : ''}</div>`}
          <div class="small muted mt">"In lại mã mới" (trong Sửa) khi tờ QR mất / rách / bị chụp lại – tờ cũ hết hiệu lực ngay.</div></div>
        <div class="card panel og-map-c"><div class="spread"><div class="panel-title">Sơ đồ bán kính</div><span class="small muted">minh họa – không phải bản đồ</span></div><div class="og-map" id="ogMap"></div></div></div>`;
      drawMap();
      box.querySelectorAll('[data-pr]').forEach(r => r.onclick = e => { if (e.target.closest('button, a')) return; st.pt = r.dataset.pr; box.querySelectorAll('[data-pr]').forEach(x => x.classList.toggle('og-pt-on', x === r)); drawMap(); });
      const byId = id => pts.find(x => x.id === id);
      box.querySelectorAll('[data-ploc]').forEach(b => b.onclick = () => APP.geoPickDialog(byId(b.dataset.ploc), reloadPts));
      box.querySelectorAll('[data-pqr]').forEach(b => b.onclick = () => printQr([b.dataset.pqr]));
      box.querySelectorAll('[data-pedit]').forEach(b => b.onclick = () => pointForm(byId(b.dataset.pedit)));
    }
    // Sơ đồ tương đối: chiếu phẳng quanh điểm đang chọn, chỉ các điểm trong 3 km (khu khác: chọn dòng khác).
    function drawMap() {
      const box = el.querySelector('#ogMap'); if (!box) return;
      const all = myPoints().filter(x => x.hasGps);
      const anchor = all.find(x => x.id === st.pt) || all[0];
      if (!anchor) { box.innerHTML = '<div class="empty">Chưa có điểm nào có vị trí.</div>'; return; }
      const G = window.DCGEO, near = [anchor].concat(all.filter(x => x !== anchor && (!G || G.distance(anchor.latitude, anchor.longitude, x.latitude, x.longitude) <= 3000))).slice(0, 12);
      const k = Math.cos(anchor.latitude * Math.PI / 180) * 111320, xy = x => ({ x: (x.longitude - anchor.longitude) * k, y: -(x.latitude - anchor.latitude) * 110540, r: Number(x.radiusMeters) || 100, p: x });
      // Gom điểm trùng / sát nhau (< 15 m) thành 1 vòng – nhiều điểm DEMO chung tọa độ làm nhãn đè nhau.
      const grp = [];
      near.map(xy).forEach(q => { const g = grp.find(o => Math.hypot(o.x - q.x, o.y - q.y) < 15); if (g) { g.n++; g.r = Math.max(g.r, q.r); if (q.p.id === anchor.id) g.p = q.p; } else grp.push({ ...q, n: 1 }); });
      const ps = grp, minX = Math.min(...ps.map(q => q.x - q.r)), maxX = Math.max(...ps.map(q => q.x + q.r)), minY = Math.min(...ps.map(q => q.y - q.r)), maxY = Math.max(...ps.map(q => q.y + q.r));
      const W = 400, H = 300, pad = 30, sc = Math.min((W - 2 * pad) / Math.max(1, maxX - minX), (H - 2 * pad - 20) / Math.max(1, maxY - minY));
      const cx = q => pad + (q.x - minX) * sc + ((W - 2 * pad) - (maxX - minX) * sc) / 2, cy = q => pad + 14 + (q.y - minY) * sc + ((H - 2 * pad - 20) - (maxY - minY) * sc) / 2;
      const col = q => (q.p.id === anchor.id ? '#4F6B1F' : '#2F64A0');
      box.innerHTML = `<svg viewBox="0 0 ${W} ${H}" role="img" aria-label="Sơ đồ bán kính các điểm chấm công">${ps.map(q => `<circle cx="${cx(q).toFixed(1)}" cy="${cy(q).toFixed(1)}" r="${Math.max(6, q.r * sc).toFixed(1)}" fill="${q.p.id === anchor.id ? 'rgba(79,107,31,.12)' : 'rgba(47,100,160,.10)'}" stroke="${col(q)}" stroke-dasharray="5 4"/>`).join('')}${(() => { const boxes = []; return ps.slice().sort((a, b) => (b.p.id === anchor.id) - (a.p.id === anchor.id)).map(q => { const lx = Math.min(W - 90, Math.max(90, cx(q))), ly = Math.max(14, cy(q) - Math.max(6, q.r * sc) - 6), hit = boxes.some(o => Math.abs(o.x - lx) < 175 && Math.abs(o.y - ly) < 16); if (!hit) boxes.push({ x: lx, y: ly }); return `<circle cx="${cx(q).toFixed(1)}" cy="${cy(q).toFixed(1)}" r="6" fill="${col(q)}" stroke="#fff" stroke-width="3"><title>${esc(q.p.name || q.p.code || '')}${q.n > 1 ? ' + ' + (q.n - 1) + ' điểm cùng chỗ' : ''}</title></circle>${hit ? '' : `<text x="${lx.toFixed(1)}" y="${ly.toFixed(1)}" text-anchor="middle" font-size="12" font-weight="600" fill="${col(q)}">${esc((q.p.name || q.p.code || '').slice(0, 24))}${q.n > 1 ? ' (+' + (q.n - 1) + ')' : ''} · ${U.num(q.r)} m</text>`}`; }).join(''); })()}</svg>
        <div class="small muted">${near.length > 1 ? `${U.num(near.length)} điểm trong 3 km quanh ${esc(anchor.name || '')}${grp.length < near.length ? ` (${U.num(grp.filter(g => g.n > 1).reduce((s, g) => s + g.n, 0))} điểm trùng vị trí)` : ''}` : esc(anchor.name || '')} · chọn dòng khác để xem khu khác</div>`;
    }
    function printQr(ids) { Store.download('AttendanceQr/Print', null, { ids, baseUrl: location.origin }).then(() => reloadPts()); }
    function pointForm(pt, unitId) {
      const edit = !!pt, units = flat.filter(x => !x.n.isCompany && (companies().length < 2 || (x.parents[0] && x.parents[0].id === st.co)));
      const cur = edit ? pt.organizationUnitId : unitId;
      UI.modal({ title: edit ? 'Sửa điểm chấm công' : 'Thêm điểm chấm công', sub: edit ? esc(pt.code || '') : 'Cổng / cửa nơi nhân viên quét QR hoặc chấm GPS', size: 'md',
        body: `<div class="form-grid"><div class="field full"><label>Tên điểm <span class="req">*</span></label><input class="input" id="pfN" maxlength="255" value="${esc(edit ? pt.name || '' : '')}" placeholder="vd Cổng bếp trung tâm"></div>
          <div class="field"><label>Mã</label><input class="input" id="pfC" maxlength="50" value="${esc(edit ? pt.code || '' : '')}" ${edit ? 'readonly title="Mã in trên tờ QR – không đổi được"' : 'placeholder="để trống – tự sinh CC-001…"'}></div>
          <div class="field"><label>Đơn vị</label><select class="select" id="pfU"><option value="">— Chưa gắn —</option>${units.map(x => `<option value="${x.n.id}" ${x.n.id === cur ? 'selected' : ''}>${'— '.repeat(Math.max(0, x.parents.length - 1))}${esc(x.n.name || '')}</option>`).join('')}</select></div>
          ${edit ? `<div class="field"><label>Trạng thái</label><select class="select" id="pfS"><option value="Active">Đang dùng</option><option value="Inactive" ${pt.status === 'Inactive' ? 'selected' : ''}>Ngừng (không in, không chấm)</option></select></div>` : ''}
          <div class="field full"><label>Ghi chú</label><input class="input" id="pfNo" maxlength="1000" value="${esc(edit ? pt.note || '' : '')}"></div></div>
          ${edit ? `<div class="og-pf-qr mt"><div class="panel-title mb">Mã QR của điểm</div><div class="small muted mb">Lần in hiện tại: ${esc(String(pt.version || 1))}${pt.rotatedAt ? ' · đổi mã ' + esc(qrDate(pt.rotatedAt)) : ''}</div><div class="row-flex" style="gap:6px;flex-wrap:wrap">${pt.hasGps ? '<button type="button" class="btn sm" id="pfLink">Sao chép link tờ QR</button>' : ''}<button type="button" class="btn sm danger" id="pfRot">In lại mã mới</button></div></div>` : ''}`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="pfGo">${edit ? 'Lưu' : 'Thêm và đặt vị trí'}</button>`,
        onMount: (m, close) => {
          const root = m.closest('.modal') || m, v = id => (root.querySelector('#' + id) ? root.querySelector('#' + id).value.trim() : '');
          root.querySelector('#pfGo').onclick = () => {
            if (!v('pfN')) return UI.toast('Nhập tên điểm chấm công', 'err');
            const body = { id: edit ? pt.id : null, name: v('pfN'), code: edit ? null : v('pfC') || null, organizationUnitId: v('pfU') || null, note: v('pfNo') };
            if (edit) body.status = v('pfS') || null;
            Store.act('AttendanceQr/SavePoint', { json: body, tables: ['KitchenWorkstation'] }).then(r => {
              if (!r.ok) return;
              close(); UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lưu'), 'ok');
              const saved = r.res && r.res.data;
              reloadPts().then(() => { if (!edit && saved && saved.id) { st.pt = saved.id; APP.geoPickDialog(saved, reloadPts); } });
            });
          };
          const lk = root.querySelector('#pfLink'); if (lk) lk.onclick = () => Store.query('AttendanceQr/GetLink', { id: pt.id, baseUrl: location.origin }).then(x => {
            if (!x.ok) { UI.toast(esc(x.message || 'Không lấy được link'), 'err'); return; }
            const link = String(x.data || ''), done = () => UI.toast('Đã sao chép link tờ QR', 'ok');
            (navigator.clipboard && navigator.clipboard.writeText ? navigator.clipboard.writeText(link).then(done) : Promise.reject()).catch(() => UI.modal({ title: 'Link tờ QR', size: 'sm', body: `<input class="input mono" readonly value="${esc(link)}" onfocus="this.select()">`, foot: '<button class="btn" data-close>Đóng</button>' }));
          });
          const rt = root.querySelector('#pfRot'); if (rt) rt.onclick = () => UI.confirm(`In lại mã mới cho điểm <b>${esc(pt.code || '')}</b>? Tờ QR đang dán <b>hết hiệu lực ngay</b> – cần in và dán tờ mới.`, () =>
            Store.act('AttendanceQr/Rotate?id=' + encodeURIComponent(pt.id)).then(r => { if (!r.ok) return; close(); UI.toast('Đã đổi mã – in tờ mới để dán', 'ok'); reloadPts(); }), { ok: 'In lại mã mới', danger: true });
        } });
    }
    // ---------- hộp thoại ----------
    const parentOptions = (cur, exclude) => {
      const ex = new Set(); if (exclude) { const f2 = flat.find(x => x.n.id === exclude); const col = x => { ex.add(x.id); (x.children || []).forEach(col); }; if (f2) col(f2.n); }
      return flat.filter(x => !ex.has(x.n.id)).map(x => { const v = x.n.isCompany ? 'c:' + x.n.id : x.n.id; return `<option value="${v}" ${v === cur ? 'selected' : ''}>${'— '.repeat(x.parents.length)}${esc(x.n.name || '')}${x.n.isCompany ? ' (công ty)' : ''}</option>`; }).join('');
    };
    const empOptions = cur => Store.rows('Employee').filter(e => !e.IsDeleted && (e.Status || 'Active') === 'Active').sort((a, b) => String(a.FullName).localeCompare(String(b.FullName), 'vi')).map(e => `<option value="${e.Id}" ${e.Id === cur ? 'selected' : ''}>${esc((e.FullName || '') + ' · ' + (e.Code || ''))}</option>`).join('');
    function unitForm(n, parent, done) {
      const edit = !!n, rec = edit ? (Store.get('OrganizationUnit', n.id) || {}) : {};
      const curParent = edit ? (n.parentId || (n.companyId ? 'c:' + n.companyId : '')) : parent || '';
      const types = ref('OrganizationUnitType'), oldType = edit && n.unitType && !types.some(t => t.code === n.unitType);
      UI.modal({ title: edit ? 'Sửa đơn vị' : 'Thêm đơn vị', size: 'md',
        body: `<div class="form-grid"><div class="field full"><label>Thuộc *</label><select class="select" id="ufP">${parentOptions(curParent, edit ? n.id : null)}</select></div>
          <div class="field"><label>Tên *</label><input class="input" id="ufN" value="${esc(n ? n.name || '' : '')}"></div><div class="field"><label>Mã *</label><input class="input" id="ufC" value="${esc(n ? n.code || '' : '')}" placeholder="CHỮ HOA KHÔNG DẤU"></div>
          <div class="field"><label>Loại *</label><select class="select" id="ufT">${oldType ? `<option value="${esc(n.unitType)}" selected>${esc(n.unitType)} (giá trị cũ)</option>` : ''}${types.map(t => `<option value="${esc(t.code)}" ${n && t.code === n.unitType ? 'selected' : ''}>${esc(t.name)}</option>`).join('')}</select></div>
          <div class="field"><label>Trưởng đơn vị</label><select class="select" id="ufM"><option value="">— Chưa có —</option>${empOptions(n && n.managerId)}</select></div>
          <div class="field"><label>Điện thoại</label><input class="input" id="ufPh" value="${esc(rec.Phone || '')}"></div><div class="field"><label>Địa chỉ</label><input class="input" id="ufA" value="${esc(rec.Address || '')}"></div>
          <div class="field full"><label>Ghi chú</label><input class="input" id="ufNo" value="${esc(rec.Note || '')}"></div></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="ufGo">Lưu</button>',
        onMount: (m, close) => m.querySelector('#ufGo').onclick = () => {
          const v = id => m.querySelector('#' + id).value.trim(), par = v('ufP');
          if (!v('ufN')) return UI.toast('Nhập tên đơn vị', 'err'); if (!v('ufC')) return UI.toast('Nhập mã đơn vị', 'err');
          const form = { Name: v('ufN'), Code: v('ufC'), UnitType: v('ufT'), ManagerId: v('ufM'), Phone: v('ufPh'), Address: v('ufA'), Note: v('ufNo') };
          if (par.startsWith('c:')) form.CompanyId = par.slice(2); else form.ParentId = par;
          if (edit) form.Id = n.id;
          Store.act(edit ? 'OrganizationUnit/Update' : 'OrganizationUnit/Insert', { form, method: edit ? 'PUT' : 'POST', tables: ['OrganizationUnit'] }).then(r => { if (r.ok) { close(); UI.toast('Đã lưu đơn vị', 'ok'); done(); } });
        } });
    }
    function moveDlg(n, done) {
      UI.modal({ title: 'Chuyển ' + esc(n.name || ''), size: 'sm', body: `<div class="field"><label>Sang (đơn vị cha mới)</label><select class="select" id="mvP">${parentOptions(n.parentId || ('c:' + n.companyId), n.id)}</select></div><div class="small muted mt">Chuyển sang công ty khác thì cả nhánh đổi công ty.</div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="mvGo">Chuyển</button>',
        onMount: (m, close) => m.querySelector('#mvGo').onclick = () => { const v = m.querySelector('#mvP').value; const body = v.startsWith('c:') ? { id: n.id, newParentId: null, companyId: v.slice(2) } : { id: n.id, newParentId: v };
          Store.act('OrganizationUnit/Move', { json: body, tables: ['OrganizationUnit'] }).then(r => { if (r.ok) { close(); UI.toast('Đã chuyển đơn vị', 'ok'); done(); } }); } });
    }
    function managerDlg(n, done) {
      UI.modal({ title: 'Trưởng đơn vị – ' + esc(n.name || ''), size: 'sm', body: `<div class="field"><label>Nhân viên đang làm</label><input class="input mb" id="mgQ" placeholder="Gõ tên để lọc"><select class="select" id="mgE" size="8"><option value="">— Bỏ trưởng —</option>${empOptions(n.managerId)}</select></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="mgGo">Lưu</button>',
        onMount: (m, close) => {
          m.querySelector('#mgQ').oninput = e => { const k = e.target.value.toLowerCase(); m.querySelectorAll('#mgE option').forEach(o => { o.hidden = !!o.value && !o.textContent.toLowerCase().includes(k); }); };
          m.querySelector('#mgGo').onclick = () => Store.act('OrganizationUnit/SetManager', { json: { id: n.id, employeeId: m.querySelector('#mgE').value || null }, tables: ['OrganizationUnit'] }).then(r => { if (r.ok) { close(); UI.toast('Đã cập nhật trưởng đơn vị', 'ok'); done(); } });
        } });
    }
    function companyForm(c, done) {
      UI.modal({ title: 'Sửa công ty', size: 'md',
        body: `<div class="form-grid"><div class="field full"><label>Tên *</label><input class="input" id="cfN" value="${esc(c.Name || '')}"></div><div class="field"><label>Mã số thuế</label><input class="input" id="cfT" value="${esc(c.TaxCode || '')}" placeholder="10 hoặc 13 số"></div><div class="field"><label>Điện thoại</label><input class="input" id="cfP" value="${esc(c.Phone || '')}"></div><div class="field full"><label>Địa chỉ</label><input class="input" id="cfA" value="${esc(c.Address || '')}"></div><div class="field"><label>Email</label><input class="input" id="cfE" value="${esc(c.Email || '')}"></div><div class="field"><label>Ghi chú</label><input class="input" id="cfNo" value="${esc(c.Note || '')}"></div></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="cfGo">Lưu</button>',
        onMount: (m, close) => m.querySelector('#cfGo').onclick = () => { const v = id => m.querySelector('#' + id).value.trim(); if (!v('cfN')) return UI.toast('Nhập tên công ty', 'err'); const t = v('cfT').replace(/\D/g, ''); if (v('cfT') && t.length !== 10 && t.length !== 13) return UI.toast('Mã số thuế phải gồm 10 hoặc 13 chữ số', 'err');
          Store.act('Company/Update', { form: { Id: c.Id, Code: c.Code, Name: v('cfN'), TaxCode: v('cfT'), Phone: v('cfP'), Address: v('cfA'), Email: v('cfE'), Note: v('cfNo'), Status: c.Status || 'Active' }, method: 'PUT', tables: ['Company'] }).then(r => { if (r.ok) { close(); UI.toast('Đã lưu công ty', 'ok'); done(); } }); } });
    }
  });
})();

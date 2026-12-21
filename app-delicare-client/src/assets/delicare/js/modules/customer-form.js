/* CUST-1.A (D-205): form Tạo / Sửa khách hàng dùng chung – thay form tự sinh UI.form('Customer') ở chế độ API
 * (nút "Thêm khách hàng" của danh sách crm-customer, nút Sửa ở hồ sơ 360°). Theo mockup docs/frontend-handoff/assets/khach-hang-form-nhap (bản 2):
 * Doanh nghiệp | Cá nhân · Thông tin chính (4 trường bắt buộc) · bảng Người liên hệ (nhiều vai trò, 1 liên hệ chính – chỉ khách DN)
 * · bảng Điểm giao hàng (1 điểm mặc định, "Dùng địa chỉ trụ sở làm điểm giao đầu tiên") · Thông tin bổ sung (thu gọn) · Lưu & tạo tiếp.
 * Máy chủ (CustomerRules + CustomerService.Form.cs) kiểm lại mọi luật; Insert / Update nhận ListContact[] + ListLocation[] trong 1 transaction.
 * Người nhận điểm giao của khách DN = người liên hệ (LOC-1, Q1 anh duyệt 18/12): gợi ý từ bảng liên hệ, tên mới có nút "Thêm vào người liên hệ". */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const ROLES = [['LEGAL_REP', 'Đại diện pháp luật'], ['OWNER', 'Chủ doanh nghiệp'], ['CONTACT', 'Người liên hệ']];
  const ROLE_CODES = ROLES.map(r => r[0]);
  // Cùng quy tắc máy chủ (AppDelicare.Services/Implement/CustomerRules.cs).
  const RX = { bizTax: /^\d{10}(-\d{3})?$/, personTax: /^\d{10}$/, identity: /^\d{12}$/, phone: /^0\d{9,10}$/, email: /^[^@\s]+@[^@\s]+\.[^@\s]+$/ };
  const normPhone = v => { let s = String(v || '').replace(/[\s.\-()]/g, ''); if (s.startsWith('+84')) s = '0' + s.slice(3); else if (s.startsWith('84') && s.length === 11) s = '0' + s.slice(2); return s; };
  const phoneErr = v => (!v || RX.phone.test(normPhone(v)) ? '' : 'Số điện thoại không đúng (vd. 0912 345 678, 024 3765 1122)');
  const emailErr = v => (!v || RX.email.test(v) ? '' : 'Email không đúng định dạng');
  const trim = v => (v === null || v === undefined ? '' : String(v).trim());
  const pas = o => { const r = {}; Object.keys(o || {}).forEach(k => { r[k.charAt(0).toUpperCase() + k.slice(1)] = o[k]; }); return r; };
  const rolesOf = v => String(v || '').split(/[,;]/).map(s => s.trim().toUpperCase()).filter(s => ROLE_CODES.includes(s));
  const fold = s => String(s || '').normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
  const typeOf = v => (String(v || '').toUpperCase() === 'INDIVIDUAL' ? 'INDIVIDUAL' : 'BUSINESS');
  const hm = v => (v ? String(v).slice(0, 5) : '');
  const AUDIT = new Set(['CreatedDate', 'CreatedBy', 'ModifiedDate', 'ModifiedBy', 'DeletedDate', 'DeletedBy', 'DeleteddBy', 'IsDeleted', 'ListContact', 'ListLocation']);

  function customerForm(row, opt) {
    opt = opt || {};
    const editing = !!(row && row.Id);
    const perm = Store.perm('crm-customer');
    const readOnly = !!opt.readOnly || (editing ? perm.edit === false : perm.add === false);
    const load = editing ? Store.query('Customer/GetById', { id: row.Id }) : Promise.resolve(null);
    return Promise.all([load, UI.customerOptions(), Store.loadCodeRules()]).then(([got, fo]) => {
      if (editing && !(got && got.ok && got.data)) { UI.toast(esc((got && got.message) || 'Không tải được khách hàng'), 'err'); return; }
      const o = fo || {};
      const base = editing ? pas(got.data) : Object.assign({}, opt.defaults || {});
      open(base, editing ? (got.data.listContact || []).map(pas) : [], editing ? (got.data.listLocation || []).map(pas) : [], o, editing, readOnly, opt);
    });
  }

  function open(base, contactsIn, locationsIn, o, editing, readOnly, opt) {
    const isActive = x => !x.Status || x.Status === 'Active';
    let type = typeOf(base.CustomerType || (opt.defaults && opt.defaults.CustomerType));
    const st = {
      contacts: contactsIn.filter(isActive).sort((a, b) => (a.SortOrder || 999) - (b.SortOrder || 999)).map(c => ({ Id: c.Id, FullName: c.FullName || c.Name || '', Roles: rolesOf(c.Roles), Position: c.Position || '', Phone: c.Phone || '', Email: c.Email || '', IsPrimary: !!c.IsPrimary, UserId: c.UserId || null })),
      locations: locationsIn.filter(isActive).sort((a, b) => (a.SortOrder || 999) - (b.SortOrder || 999)).map(l => ({ Id: l.Id, Code: l.Code, Name: l.Name || '', Address: l.Address || '', ContactName: l.ContactName || '', ContactPhone: l.ContactPhone || '', DeliveryWindowFrom: l.DeliveryWindowFrom || null, DeliveryWindowTo: l.DeliveryWindowTo || null, IsDefault: !!l.IsDefault, IsUsed: !!l.IsUsed })),
      stoppedLocations: locationsIn.filter(l => !isActive(l)).length,
      stoppedContacts: contactsIn.filter(c => !isActive(c)).length,
      hq: !editing, more: false, dirty: false,
    };
    if (st.hq) st.locations.unshift({ _hq: true, Name: 'Trụ sở', Address: '', ContactName: '', ContactPhone: '', IsDefault: true });
    const branches = o.listBranch || [], assignees = o.listAssignee || [], cats = o.catalogs || {};
    // Dữ liệu ô chính (giữ khi đổi loại / vẽ lại).
    const idVal = type === 'INDIVIDUAL' ? (base.IdentityNumber || base.TaxCode || '') : (base.TaxCode || '');
    const legal = base.LegalName || base.Name || '';
    const main = {
      TaxCode: idVal, Name: type === 'INDIVIDUAL' ? (base.Name || [base.LastName, base.FirstName].filter(Boolean).join(' ') || legal) : legal,
      DisplayName: base.DisplayName && base.DisplayName !== legal ? base.DisplayName : '', PhoneNumber: base.PhoneNumber || '', Email: base.Email || '', Address: base.Address || '',
      UserAssignId: base.UserAssignId || (!editing && assignees.some(a => a.code === Store.user.id) ? Store.user.id : ''),
      BranchId: base.BranchId || (branches.length === 1 ? branches[0].code : ''),
      BusinessRegistrationNumber: base.BusinessRegistrationNumber && base.BusinessRegistrationNumber !== base.TaxCode ? base.BusinessRegistrationNumber : '',
      RegistrationDate: U.day(base.RegistrationDate) || '', RegistrationPlace: base.RegistrationPlace || '', Industry: base.Industry || '', CompanySize: base.CompanySize || '', Source: base.Source || '',
      Status: base.Status || 'Active', Note: base.Note || '', Gender: base.Gender || '', DateOfBirth: U.day(base.DateOfBirth) || '', IdentityDate: U.day(base.IdentityDate) || '', IdentityPlace: base.IdentityPlace || '', Occupation: base.Occupation || '',
    };
    const ext = (() => { try { return JSON.parse(base.ExternalData || '{}') || {}; } catch (e) { return {}; } })();
    main.Loss = ext.containerLossMaxPct ?? '';
    const keepAssign = { type: null, assign: null };
    const biz = () => type === 'BUSINESS';
    const dis = readOnly ? 'disabled' : '';
    const req = ' <span class="req">*</span>';

    // ---------- Vẽ ----------
    const field = (k, label, input, cls, hint) => `<div class="field cf-f ${cls || ''}"><label for="cf_${k}">${label}</label>${input}${hint ? `<span class="small muted">${hint}</span>` : ''}<span class="err hide"></span></div>`;
    const inp = (k, ph, extra) => `<input class="input" id="cf_${k}" data-m="${k}" value="${esc(main[k] ?? '')}" ${ph ? `placeholder="${esc(ph)}"` : ''} ${extra || ''} ${dis}>`;
    const sel = (k, items, ph, searchable) => {
      const v = main[k] || '';
      const html = `<select class="select" id="cf_${k}" data-m="${k}" ${dis}>${ph !== null ? `<option value="">${esc(ph)}</option>` : ''}${items.map(x => `<option value="${esc(x.code)}" ${x.code === v ? 'selected' : ''}>${esc(x.name)}${x.hint && x.hint !== x.name ? ' (' + esc(x.hint) + ')' : ''}</option>`).join('')}${v && !items.some(x => x.code === v) ? `<option value="${esc(v)}" selected>${esc(v)}</option>` : ''}</select>`;
      // UI-SELECT-1: ô tìm nằm trong danh sách thả xuống (data-search → UI.enhanceSelects), không còn ô tìm riêng phía trên.
      return searchable && items.length > 8 && !readOnly ? html.replace("<select ", "<select data-search ") : html;
    };
    const statusItems = (cats.Status && cats.Status.length ? cats.Status : [{ code: 'Active', name: 'Đang hoạt động' }, { code: 'Inactive', name: 'Ngừng hoạt động' }]);
    const mainHtml = () => `<section class="cf-sec"><div class="cf-sh"><h3>Thông tin chính</h3><span class="small muted">Chỉ cần các trường có dấu * là tạo được khách hàng</span></div>
      <div class="cf-grid">
        ${field('TaxCode', (biz() ? 'Mã số thuế' : 'Số CCCD / MST cá nhân') + req, `<div class="cf-tax">${inp('TaxCode', biz() ? '10 số hoặc 0123456789-001' : 'CCCD 12 số hoặc MST 10 số', 'inputmode="numeric" autocomplete="off"')}${biz() && o.taxCodeLookupEnabled && !readOnly ? '<button type="button" class="btn cf-outline" id="cfLookup">Tra cứu MST</button>' : ''}</div><div class="small cf-taxmsg" id="cfTaxMsg"></div>`)}
        ${field('Name', (biz() ? 'Tên doanh nghiệp' : 'Họ tên khách hàng') + req, inp('Name', biz() ? 'Tên theo đăng ký kinh doanh' : 'Họ và tên'), 'cf-span2', biz() ? 'Tên theo đăng ký. Tên giao dịch / tên viết tắt nhập ở ô bên dưới nếu khác.' : '')}
        ${biz() ? field('DisplayName', 'Tên giao dịch / viết tắt', inp('DisplayName', 'Để trống = tên doanh nghiệp')) : ''}
        ${field('PhoneNumber', 'Điện thoại' + req, inp('PhoneNumber', 'vd. 024 3765 1122', 'inputmode="tel"'))}
        ${field('Email', 'Email', inp('Email', biz() ? 'email@congty.vn' : 'email@vd.vn', 'inputmode="email"'))}
        ${field('Address', (biz() ? 'Địa chỉ trụ sở' : 'Địa chỉ thường trú') + req, inp('Address', 'Số nhà, đường, phường / xã, tỉnh / thành phố'), 'cf-span2')}
        ${field('UserAssignId', 'NV phụ trách', sel('UserAssignId', assignees, '— Người tạo (mặc định) —', true))}
        ${branches.length > 1 ? field('BranchId', 'Chi nhánh phục vụ' + (o.branchRequired ? req : ''), sel('BranchId', branches, '— Chọn chi nhánh —', true)) : ''}
      </div></section>`;
    const roleChips = (c, i) => `<div class="cf-roles" role="group" aria-label="Vai trò dòng ${i + 1}">${ROLES.map(([code, name]) => `<button type="button" class="cf-role r-${code.toLowerCase()} ${c.Roles.includes(code) ? 'on' : ''}" data-crole="${code}" data-ci="${i}" aria-pressed="${c.Roles.includes(code)}" ${dis}>${esc(name)}</button>`).join('')}</div>`;
    const cell = (kind, i, k, v, label, extra) => `<td><input class="cell-in" data-${kind}="${i}" data-k="${k}" value="${esc(v || '')}" aria-label="${esc(label)} dòng ${i + 1}" ${extra || ''} ${dis}><span class="cf-cerr hide"></span></td>`;
    const delBtn = (kind, i, title) => readOnly ? '' : `<button type="button" class="btn xs cf-del" data-del-${kind}="${i}" title="${esc(title)}" aria-label="${esc(title)}">${I('trash')}</button>`;
    const contactsHtml = () => !biz() ? '' : `<section class="cf-sec"><div class="cf-sh spread"><div><h3>Người liên hệ</h3><span class="small muted">Một người có thể giữ nhiều vai trò</span></div>${readOnly ? '' : `<button type="button" class="btn cf-add" id="cfAddContact">${I('plus')} Thêm người liên hệ</button>`}</div>
      <div class="cf-tw"><table class="cf-t"><thead><tr><th style="width:20%">Họ tên</th><th style="width:30%">Vai trò</th><th style="width:13%">Chức vụ</th><th style="width:14%">SĐT</th><th style="width:15%">Email</th><th class="c" style="width:8%">Liên hệ chính</th>${readOnly ? '' : '<th class="c" style="width:48px"><span class="visually-hidden">Xóa</span></th>'}</tr></thead><tbody>
      ${st.contacts.map((c, i) => `<tr data-crow="${i}">${cell('c', i, 'FullName', c.FullName, 'Họ tên')}<td>${roleChips(c, i)}<span class="cf-cerr hide"></span></td>${cell('c', i, 'Position', c.Position, 'Chức vụ')}${cell('c', i, 'Phone', c.Phone, 'SĐT', 'inputmode="tel"')}${cell('c', i, 'Email', c.Email, 'Email', 'inputmode="email"')}
        <td class="c"><input type="radio" name="cfPrimary" data-primary="${i}" ${c.IsPrimary ? 'checked' : ''} aria-label="Liên hệ chính dòng ${i + 1}" ${dis}></td>${readOnly ? '' : `<td class="c">${delBtn('c', i, c.UserId ? 'Bỏ khỏi bảng (người có tài khoản bot – chuyển Ngừng hoạt động)' : 'Xóa người liên hệ')}</td>`}</tr>`).join('') || `<tr><td colspan="7" class="muted small cf-empty">Chưa có người liên hệ${readOnly ? '' : ' – bấm "Thêm người liên hệ"'}</td></tr>`}
      </tbody></table></div><span class="small muted">Vai trò: Đại diện pháp luật · Chủ doanh nghiệp · Người liên hệ (chọn nhiều). Người liên hệ cần SĐT hoặc email.${st.stoppedContacts ? ` · ${st.stoppedContacts} người đã ngừng hoạt động (không hiện)` : ''}</span></section>`;
    const contactNames = () => st.contacts.map(c => trim(c.FullName)).filter(Boolean);
    const recipientHint = (l, i) => {
      const n = trim(l.ContactName);
      if (!biz() || !n || readOnly || contactNames().some(x => fold(x) === fold(n))) return '';
      return `<button type="button" class="lk small cf-addrcp" data-addrcp="${i}">+ Thêm vào người liên hệ</button>`;
    };
    const locationsHtml = () => `<section class="cf-sec"><div class="cf-sh spread"><div class="row-flex" style="flex-wrap:wrap;gap:6px 16px"><h3>Điểm giao hàng</h3>${!editing && !readOnly ? `<label class="cf-check"><input type="checkbox" id="cfHq" ${st.hq ? 'checked' : ''}> Dùng địa chỉ ${biz() ? 'trụ sở' : 'thường trú'} làm điểm giao đầu tiên</label>` : ''}</div>${readOnly ? '' : `<button type="button" class="btn cf-add" id="cfAddLoc">${I('plus')} Thêm điểm giao</button>`}</div>
      <div class="cf-tw"><table class="cf-t"><thead><tr><th style="width:14%">Tên điểm giao</th><th style="width:28%">Địa chỉ</th><th style="width:15%">Người nhận</th><th style="width:13%">SĐT nhận hàng</th><th style="width:16%">Giờ nhận suất</th><th class="c" style="width:8%">Mặc định</th>${readOnly ? '' : '<th class="c" style="width:48px"><span class="visually-hidden">Xóa</span></th>'}</tr></thead><tbody>
      ${st.locations.map((l, i) => `<tr data-lrow="${i}">${cell('l', i, 'Name', l.Name, 'Tên điểm giao')}${cell('l', i, 'Address', l.Address, 'Địa chỉ')}
        <td><input class="cell-in" data-l="${i}" data-k="ContactName" value="${esc(l.ContactName || '')}" ${biz() ? 'list="cfRcpList"' : ''} aria-label="Người nhận dòng ${i + 1}" ${dis}><span class="cf-cerr hide"></span><span data-rcphint="${i}">${recipientHint(l, i)}</span></td>
        ${cell('l', i, 'ContactPhone', l.ContactPhone, 'SĐT nhận hàng', 'inputmode="tel"')}
        <td><div class="cf-win"><input type="time" class="cell-in" data-l="${i}" data-k="DeliveryWindowFrom" value="${esc(String(l.DeliveryWindowFrom || '').slice(0, 5))}" aria-label="Nhận suất từ giờ dòng ${i + 1}" ${dis}><span class="muted">–</span><input type="time" class="cell-in" data-l="${i}" data-k="DeliveryWindowTo" value="${esc(String(l.DeliveryWindowTo || '').slice(0, 5))}" aria-label="Nhận suất đến giờ dòng ${i + 1}" ${dis}></div><span class="cf-cerr hide"></span></td>
        <td class="c"><input type="radio" name="cfDefault" data-default="${i}" ${l.IsDefault ? 'checked' : ''} aria-label="Điểm mặc định dòng ${i + 1}" ${dis}></td>${readOnly ? '' : `<td class="c">${delBtn('l', i, l.IsUsed ? 'Bỏ điểm giao (đã có đơn – chuyển Ngừng dùng)' : 'Xóa điểm giao')}</td>`}</tr>`).join('') || `<tr><td colspan="7" class="muted small cf-empty">Chưa có điểm giao${readOnly ? '' : ' – bấm "Thêm điểm giao"'}</td></tr>`}
      </tbody></table></div>${biz() ? `<datalist id="cfRcpList">${contactNames().map(n => `<option value="${esc(n)}"></option>`).join('')}</datalist>` : ''}
      <span class="small muted">${biz() ? 'Người nhận là người liên hệ của khách (gõ tên để chọn). ' : ''}Điểm giao đã có đơn khi bỏ khỏi bảng sẽ chuyển Ngừng dùng.${st.stoppedLocations ? ` · ${st.stoppedLocations} điểm đã ngừng dùng (không hiện)` : ''}</span></section>`;
    const moreHtml = () => {
      const dt = (k, label) => field(k, label, `<input type="date" class="input" id="cf_${k}" data-m="${k}" value="${esc(main[k] || '')}" max="${esc(Store.ctx.date)}" ${dis}>`);
      const catSel = (k, label) => field(k, label, sel(k, cats[k] || [], '— Chọn ' + label.toLowerCase() + ' —'));
      const items = biz()
        ? [field('BusinessRegistrationNumber', 'Số ĐKKD', inp('BusinessRegistrationNumber', 'Để trống = MST')), dt('RegistrationDate', 'Ngày cấp ĐKKD'), field('RegistrationPlace', 'Nơi cấp ĐKKD', inp('RegistrationPlace')),
          catSel('Industry', 'Ngành'), catSel('CompanySize', 'Quy mô')]
        : [catSel('Gender', 'Giới tính'), dt('DateOfBirth', 'Ngày sinh'), dt('IdentityDate', 'Ngày cấp CCCD'), field('IdentityPlace', 'Nơi cấp CCCD', inp('IdentityPlace')), field('Occupation', 'Nghề nghiệp', inp('Occupation'))];
      items.push(catSel('Source', 'Nguồn'), field('Status', 'Trạng thái', sel('Status', statusItems, null)),
        field('Loss', 'Ngưỡng thất thoát khay (%)', `<input type="number" class="input" id="cf_Loss" data-m="Loss" min="0" max="100" step="0.1" value="${esc(main.Loss)}" placeholder="Theo cấu hình chung" ${dis}>`),
        field('Note', 'Ghi chú', `<textarea class="input" rows="2" id="cf_Note" data-m="Note" ${dis}>${esc(main.Note)}</textarea>`, 'cf-span3'));
      return `<section class="cf-more ${st.more ? 'open' : ''}"><button type="button" class="cf-more-h" id="cfMore" aria-expanded="${st.more}"><span><b>Thông tin bổ sung</b><span class="small muted">${biz() ? 'ĐKKD, ngành, quy mô, nguồn, trạng thái' : 'Giới tính, ngày sinh, CCCD, nguồn, trạng thái'} – có thể bổ sung sau</span></span><span class="cf-more-l">${st.more ? 'Thu gọn ▲' : 'Mở rộng ▼'}</span></button>
        <div class="cf-grid cf-more-b ${st.more ? '' : 'hide'}">${items.join('')}</div></section>`;
    };
    const bodyHtml = () => `<div id="cfErr" class="notice warn hide"></div>${mainHtml()}${contactsHtml()}${locationsHtml()}${moreHtml()}`;
    const typeToggle = () => `<div class="cf-type" role="group" aria-label="Loại khách hàng">${[['BUSINESS', 'Doanh nghiệp'], ['INDIVIDUAL', 'Cá nhân']].map(([c, n]) => `<button type="button" class="cf-type-b ${type === c ? 'on' : ''}" data-type="${c}" aria-pressed="${type === c}" ${readOnly ? 'disabled' : ''}>${n}</button>`).join('')}</div>`;
    const summary = () => { const nc = biz() ? st.contacts.filter(c => !emptyContact(c)).length : 0, nl = st.locations.filter(l => !emptyLocation(l)).length; return (biz() ? nc + ' người liên hệ · ' : '') + nl + ' điểm giao hàng'; };
    const emptyContact = c => !trim(c.FullName) && !trim(c.Position) && !trim(c.Phone) && !trim(c.Email);
    const emptyLocation = l => (l._hq && !l._manual ? !trim(l.Address) : !trim(l.Name) && !trim(l.Address) && !trim(l.ContactName) && !trim(l.ContactPhone));

    const title = readOnly ? 'Khách hàng' : editing ? 'Sửa khách hàng' : 'Tạo mới khách hàng';
    UI.modal({
      title, size: 'lg',
      sub: `<div class="cf-head">${typeToggle()}<span class="small muted">${editing ? 'Mã khách hàng ' + esc(base.Code || '') : 'Mã KH tự sinh khi lưu'}</span></div>`,
      body: `<div class="cf" id="cfBody">${bodyHtml()}</div>`,
      foot: `<span class="small muted cf-sum" id="cfSum">${esc(summary())}</span>${readOnly ? '<button class="btn" data-close>Đóng</button>' : `<button class="btn" data-close>Hủy</button>${editing ? '' : '<button class="btn cf-outline" id="cfSaveNext">Lưu &amp; tạo tiếp</button>'}<button class="btn primary cf-primary" id="cfSave">${editing ? 'Lưu thay đổi' : 'Tạo khách hàng'}</button>`}`,
      onMount: (m, close) => {
        const ov = m.closest('.modal'), host = m.querySelector('#cfBody');
        // Đóng khi đã nhập dữ liệu → hỏi xác nhận (bấm nền / Hủy / X).
        ov.addEventListener('click', e => {
          if (!st.dirty || readOnly) return;
          if (e.target === ov || e.target.closest('[data-close]')) {
            e.stopImmediatePropagation(); e.preventDefault();
            UI.confirm('Đóng form? Dữ liệu vừa nhập chưa lưu sẽ mất.', () => { st.dirty = false; close(); }, { ok: 'Đóng, không lưu', danger: true });
          }
        }, true);
        const sumEl = m.querySelector('#cfSum');
        const showErr = msg => { const b = host.querySelector('#cfErr'); if (!b) return; b.innerHTML = msg ? I('alert') + '<div>' + esc(msg) + '</div>' : ''; b.classList.toggle('hide', !msg); if (msg) b.scrollIntoView({ block: 'nearest' }); };
        const setErr = (el, msg) => { if (!el) return; const f = el.closest('.field'); if (f) { const e = f.querySelector('.err'); f.classList.toggle('invalid', !!msg); if (e) { e.textContent = msg || ''; e.classList.toggle('hide', !msg); } return; } const td = el.closest('td'); if (!td) return; const e = td.querySelector('.cf-cerr'); el.classList.toggle('invalid', !!msg); if (e) { e.textContent = msg || ''; e.classList.toggle('hide', !msg); } };
        // Đọc DOM → trạng thái (trước khi vẽ lại).
        const collect = () => {
          host.querySelectorAll('[data-m]').forEach(el => { main[el.dataset.m] = el.value; });
          host.querySelectorAll('[data-c]').forEach(el => { const c = st.contacts[+el.dataset.c]; if (c) c[el.dataset.k] = el.value; });
          host.querySelectorAll('[data-l]').forEach(el => { const l = st.locations[+el.dataset.l]; if (l) l[el.dataset.k] = el.value; });
        };
        const redraw = () => { collect(); host.innerHTML = bodyHtml(); wire(); sumEl.textContent = summary(); };
        const redrawHead = () => { const h = ov.querySelector('.cf-type'); if (h) h.outerHTML = typeToggle(); wireType(); };
        const mainErr = k => {
          const v = trim(main[k]);
          if (k === 'TaxCode') return !v ? (biz() ? 'Nhập mã số thuế' : 'Nhập số CCCD hoặc MST cá nhân') : biz() ? (RX.bizTax.test(v) ? '' : 'MST gồm 10 số, hoặc dạng 0123456789-001') : (RX.identity.test(v) || RX.personTax.test(v) ? '' : 'CCCD 12 số hoặc MST cá nhân 10 số');
          if (k === 'Name') return v ? '' : (biz() ? 'Nhập tên doanh nghiệp' : 'Nhập họ tên khách hàng');
          if (k === 'PhoneNumber') return v ? phoneErr(v) : 'Nhập số điện thoại';
          if (k === 'Address') return v ? '' : 'Nhập địa chỉ';
          if (k === 'Email') return emailErr(v);
          if (k === 'BranchId') return o.branchRequired && branches.length > 1 && !v ? 'Chọn chi nhánh phục vụ' : '';
          if (['RegistrationDate', 'DateOfBirth', 'IdentityDate'].includes(k) && v && v > Store.ctx.date) return 'Không được sau hôm nay';
          if (k === 'IdentityDate' && v && main.DateOfBirth && v < main.DateOfBirth) return 'Ngày cấp CCCD phải từ ngày sinh trở đi';
          if (k === 'Loss' && v !== '' && !(+v >= 0 && +v <= 100)) return 'Từ 0 đến 100';
          return '';
        };
        const checkMain = k => { const el = host.querySelector('#cf_' + k); if (!el) return ''; main[k] = el.value; const msg = mainErr(k); setErr(el, msg); return msg; };
        const contactErrs = (c) => {
          const e = {};
          if (!trim(c.FullName)) e.FullName = 'Nhập họ tên';
          if (!c.Roles.length) e.Roles = 'Chọn ít nhất 1 vai trò';
          if (phoneErr(trim(c.Phone))) e.Phone = phoneErr(trim(c.Phone));
          if (emailErr(trim(c.Email))) e.Email = emailErr(trim(c.Email));
          if (c.Roles.includes('CONTACT') && !trim(c.Phone) && !trim(c.Email)) e.Phone = 'Cần SĐT hoặc email';
          return e;
        };
        const locationErrs = l => {
          const e = {};
          if (!trim(l.Name)) e.Name = 'Nhập tên điểm giao';
          if (!trim(l.Address)) e.Address = 'Nhập địa chỉ';
          if (phoneErr(trim(l.ContactPhone))) e.ContactPhone = phoneErr(trim(l.ContactPhone));
          if (l.DeliveryWindowFrom && l.DeliveryWindowTo && String(l.DeliveryWindowFrom).slice(0, 5) >= String(l.DeliveryWindowTo).slice(0, 5)) e.DeliveryWindowFrom = e.DeliveryWindowTo = 'Giờ bắt đầu phải trước giờ kết thúc';
          return e;
        };
        const markRow = (kind, i, errs) => {
          const tr = host.querySelector(`[data-${kind === 'c' ? 'crow' : 'lrow'}="${i}"]`); if (!tr) return;
          tr.querySelectorAll(`[data-${kind}]`).forEach(el => setErr(el, errs[el.dataset.k] || ''));
          if (kind === 'c') { const td = tr.querySelector('.cf-roles').closest('td'), er = td.querySelector('.cf-cerr'); er.textContent = errs.Roles || ''; er.classList.toggle('hide', !errs.Roles); }
        };
        const syncHq = () => { const hq = st.locations.find(l => l._hq); if (!hq || hq._manual) return; hq.Address = main.Address; const el = host.querySelector(`[data-l="${st.locations.indexOf(hq)}"][data-k="Address"]`); if (el) el.value = hq.Address; };
        const touch = () => { st.dirty = true; sumEl.textContent = summary(); };
        const addContact = (c) => { collect(); st.contacts.push(Object.assign({ FullName: '', Roles: ['CONTACT'], Position: '', Phone: '', Email: '', IsPrimary: !st.contacts.some(x => x.IsPrimary) }, c || {})); redraw(); touch(); };
        const addLocation = () => { collect(); st.locations.push({ Name: '', Address: '', ContactName: '', ContactPhone: '', IsDefault: !st.locations.some(x => x.IsDefault) }); redraw(); touch(); const n = host.querySelector(`[data-l="${st.locations.length - 1}"][data-k="Name"]`); n && n.focus(); };
        // Kiểm MST trùng khi rời ô (Customer/CheckTaxCode) – kèm link mở khách đã có.
        let lastTax = null;
        const checkTaxDup = () => {
          const v = trim(main.TaxCode), box = host.querySelector('#cfTaxMsg'); if (!box) return;
          if (!v || mainErr('TaxCode')) { box.innerHTML = ''; lastTax = null; return; }
          if (v === lastTax) return; lastTax = v;
          Store.query('Customer/CheckTaxCode', { taxCode: v, customerType: type, id: editing ? base.Id : undefined }).then(x => {
            if (!host.isConnected || trim(main.TaxCode) !== v) return;
            const d = x.ok && x.data;
            box.innerHTML = d && d.exists ? `<span class="cf-warn">${I('alert')} ${biz() ? 'Mã số thuế' : 'Số'} ${esc(v)} đã có ở khách hàng ${esc(d.code || '')} · ${esc(d.name || '')} – <a href="javascript:void 0" data-open-cus="${esc(d.customerId)}">mở khách hàng</a></span>` : '';
            const a = box.querySelector('[data-open-cus]'); if (a) a.onclick = () => { st.dirty = false; close(); APP.go('crm-customer-360?id=' + encodeURIComponent(a.dataset.openCus)); };
          });
        };
        // Tra cứu MST (Customer/LookupTaxCode – nhà cung cấp chưa chọn, D-205 i): điền ô còn trống / chưa sửa tay; ô đã sửa → hỏi trước khi ghi đè.
        const lookup = () => {
          collect(); const v = trim(main.TaxCode), msg = mainErr('TaxCode'); if (msg) { setErr(host.querySelector('#cf_TaxCode'), msg); return; }
          const b = host.querySelector('#cfLookup'); b.disabled = true; b.textContent = 'Đang tra cứu…';
          Store.query('Customer/LookupTaxCode', { taxCode: v }).then(x => {
            b.disabled = false; b.textContent = 'Tra cứu MST';
            if (!x.ok || !x.data) { UI.toast(esc(x.message || 'Không tra cứu được mã số thuế'), 'warn'); return; }
            const d = x.data, fill = { Name: d.name, Address: d.address, RegistrationDate: U.day(d.registrationDate) || '', RegistrationPlace: d.registrationPlace };
            const conflicts = Object.keys(fill).filter(k => fill[k] && trim(main[k]) && trim(main[k]) !== trim(fill[k]));
            const apply = over => {
              Object.keys(fill).forEach(k => { if (fill[k] && (over || !trim(main[k]))) main[k] = fill[k]; });
              if (d.legalRepresentative) {
                const rep = st.contacts.find(c => c.Roles.includes('LEGAL_REP'));
                if (rep && (!trim(rep.FullName) || over)) rep.FullName = d.legalRepresentative;
                else if (!rep) { const same = st.contacts.find(c => fold(c.FullName) === fold(d.legalRepresentative)); if (same) same.Roles = ROLE_CODES.filter(r => r === 'LEGAL_REP' || same.Roles.includes(r)); else st.contacts.unshift({ FullName: d.legalRepresentative, Roles: ['LEGAL_REP'], Position: '', Phone: '', Email: '', IsPrimary: false }); }
              }
              host.innerHTML = bodyHtml(); wire(); syncHq(); touch();
              const tm = host.querySelector('#cfTaxMsg'); if (tm) tm.innerHTML = `<span class="cf-ok">✓ Đã tự điền tên, địa chỉ, người đại diện</span>`;
            };
            if (conflicts.length) UI.confirm(`Kết quả tra cứu khác dữ liệu đang nhập ở: <b>${conflicts.map(k => ({ Name: 'Tên doanh nghiệp', Address: 'Địa chỉ trụ sở', RegistrationDate: 'Ngày cấp ĐKKD', RegistrationPlace: 'Nơi cấp ĐKKD' }[k])).join(', ')}</b>. Ghi đè bằng kết quả tra cứu?`, () => apply(true), { ok: 'Ghi đè' });
            else apply(false);
          });
        };
        const setType = t => {
          if (t === type) return;
          collect();
          const go = () => { type = t; if (t === 'INDIVIDUAL') st.contacts = []; const loc = st.locations.find(l => l._hq && !l._manual); if (loc) loc.Name = t === 'INDIVIDUAL' ? 'Nhà riêng' : 'Trụ sở'; host.innerHTML = bodyHtml(); wire(); redrawHead(); touch(); };
          const n = st.contacts.filter(c => !emptyContact(c)).length;
          if (t === 'INDIVIDUAL' && n) UI.confirm(`Khách cá nhân không có bảng người liên hệ. Bỏ <b>${n}</b> người liên hệ đang có${editing ? ' (lưu xong sẽ xóa khỏi khách hàng)' : ''}?`, go, { ok: 'Chuyển sang Cá nhân', danger: true });
          else go();
        };
        const wireType = () => ov.querySelectorAll('[data-type]').forEach(b => b.onclick = () => setType(b.dataset.type));
        const wire = () => {
          if (readOnly) { host.querySelector('#cfMore').onclick = () => { st.more = !st.more; redraw(); }; return; }
          host.querySelectorAll('[data-m]').forEach(el => {
            el.addEventListener('input', () => { main[el.dataset.m] = el.value; st.dirty = true; if (el.dataset.m === 'Address') syncHq(); if (el.dataset.m === 'TaxCode') { const tm = host.querySelector('#cfTaxMsg'); if (tm && lastTax !== null) { tm.innerHTML = ''; lastTax = null; } } });
            el.addEventListener('blur', () => { checkMain(el.dataset.m); if (el.dataset.m === 'TaxCode') checkTaxDup(); });
            if (el.tagName === 'SELECT') el.addEventListener('change', () => { main[el.dataset.m] = el.value; st.dirty = true; checkMain(el.dataset.m); });
          });
          host.querySelectorAll('[data-search-for]').forEach(inp => inp.addEventListener('input', () => {
            const s = host.querySelector('#' + inp.dataset.searchFor), q = fold(inp.value.trim());
            [...s.options].forEach((op, i) => { op.hidden = i > 0 && !!q && !fold(op.textContent).includes(q) && !op.selected; });
            const hits = [...s.options].filter((op, i) => i > 0 && !op.hidden); if (q && hits.length === 1) { s.value = hits[0].value; main[s.dataset.m] = s.value; }
          }));
          const lk = host.querySelector('#cfLookup'); if (lk) lk.onclick = lookup;
          host.querySelector('#cfMore').onclick = () => { st.more = !st.more; redraw(); };
          const ac = host.querySelector('#cfAddContact'); if (ac) ac.onclick = () => { addContact(); const n = host.querySelector(`[data-c="${st.contacts.length - 1}"][data-k="FullName"]`); n && n.focus(); };
          host.querySelector('#cfAddLoc').onclick = addLocation;
          const hq = host.querySelector('#cfHq');
          if (hq) hq.onchange = () => {
            collect(); st.hq = hq.checked;
            if (st.hq && !st.locations.some(l => l._hq)) { st.locations.forEach(l => { l.IsDefault = false; }); st.locations.unshift({ _hq: true, Name: biz() ? 'Trụ sở' : 'Nhà riêng', Address: main.Address, ContactName: '', ContactPhone: '', IsDefault: true }); }
            if (!st.hq) { const was = st.locations.find(l => l._hq); st.locations = st.locations.filter(l => !l._hq); if (was && was.IsDefault && st.locations[0]) st.locations[0].IsDefault = true; }
            redraw(); touch();
          };
          host.querySelectorAll('[data-c]').forEach(el => {
            el.addEventListener('input', () => { st.contacts[+el.dataset.c][el.dataset.k] = el.value; touch(); });
            el.addEventListener('blur', () => { const i = +el.dataset.c, c = st.contacts[i]; if (!c || emptyContact(c)) return markRow('c', i, {}); const e = contactErrs(c); setErr(el, e[el.dataset.k] || ''); if (el.dataset.k === 'FullName') { const dl = host.querySelector('#cfRcpList'); if (dl) dl.innerHTML = contactNames().map(n => `<option value="${esc(n)}"></option>`).join(''); st.locations.forEach((l, j) => { const s = host.querySelector(`[data-rcphint="${j}"]`); if (s) s.innerHTML = recipientHint(l, j); }); wireRcp(); } });
          });
          host.querySelectorAll('[data-l]').forEach(el => {
            el.addEventListener('input', () => {
              const i = +el.dataset.l, l = st.locations[i]; l[el.dataset.k] = el.value; touch();
              if (l._hq && (el.dataset.k === 'Address' || el.dataset.k === 'Name')) l._manual = true;   // sửa tay dòng trụ sở → ngừng đồng bộ
              if (el.dataset.k === 'ContactName') { const c = st.contacts.find(x => fold(x.FullName) === fold(el.value)); const ph = host.querySelector(`[data-l="${i}"][data-k="ContactPhone"]`); if (c && ph && !ph.value && c.Phone) { ph.value = c.Phone; l.ContactPhone = c.Phone; } const s = host.querySelector(`[data-rcphint="${i}"]`); if (s) { s.innerHTML = recipientHint(l, i); wireRcp(); } }
            });
            el.addEventListener('blur', () => { const i = +el.dataset.l, l = st.locations[i]; if (!l || emptyLocation(l)) return markRow('l', i, {}); const e = locationErrs(l); setErr(el, e[el.dataset.k] || ''); });
          });
          // Enter ở ô cuối dòng cuối → thêm dòng mới.
          host.querySelectorAll('[data-c][data-k="Email"], [data-l][data-k="ContactPhone"]').forEach(el => el.addEventListener('keydown', e => {
            if (e.key !== 'Enter') return; e.preventDefault();
            if (el.dataset.c !== undefined && +el.dataset.c === st.contacts.length - 1) { addContact(); const n = host.querySelector(`[data-c="${st.contacts.length - 1}"][data-k="FullName"]`); n && n.focus(); }
            if (el.dataset.l !== undefined && +el.dataset.l === st.locations.length - 1) addLocation();
          }));
          host.querySelectorAll('[data-crole]').forEach(b => b.onclick = () => { collect(); const c = st.contacts[+b.dataset.ci], r = b.dataset.crole; c.Roles = c.Roles.includes(r) ? c.Roles.filter(x => x !== r) : ROLE_CODES.filter(x => x === r || c.Roles.includes(x)); const on = c.Roles.includes(r); b.classList.toggle('on', on); b.setAttribute('aria-pressed', on); touch(); });
          host.querySelectorAll('[data-primary]').forEach(rd => rd.onchange = () => { st.contacts.forEach((c, i) => { c.IsPrimary = i === +rd.dataset.primary; }); touch(); });
          host.querySelectorAll('[data-default]').forEach(rd => rd.onchange = () => { st.locations.forEach((l, i) => { l.IsDefault = i === +rd.dataset.default; }); touch(); });
          host.querySelectorAll('[data-del-c]').forEach(b => b.onclick = () => { collect(); const i = +b.dataset.delC, was = st.contacts[i].IsPrimary; st.contacts.splice(i, 1); if (was) { const nx = st.contacts.find(c => c.Roles.includes('CONTACT')) || st.contacts[0]; if (nx) nx.IsPrimary = true; } redraw(); touch(); });
          host.querySelectorAll('[data-del-l]').forEach(b => b.onclick = () => { collect(); const i = +b.dataset.delL, l = st.locations[i]; st.locations.splice(i, 1); if (l._hq) { st.hq = false; } if (l.IsDefault && st.locations[0]) st.locations[0].IsDefault = true; redraw(); touch(); if (l.IsUsed) UI.toast(`Điểm giao ${esc(l.Name)} đã có đơn – lưu xong sẽ chuyển Ngừng dùng`, 'warn'); });
          wireRcp();
        };
        // Q1: người nhận gõ tên mới → 1 bấm thêm vào bảng người liên hệ (vai trò Người liên hệ, SĐT theo SĐT nhận hàng).
        const wireRcp = () => host.querySelectorAll('[data-addrcp]').forEach(b => b.onclick = () => { collect(); const l = st.locations[+b.dataset.addrcp]; addContact({ FullName: trim(l.ContactName), Phone: trim(l.ContactPhone), IsPrimary: !st.contacts.some(x => x.IsPrimary) }); });
        wireType(); wire();

        // ---------- Lưu ----------
        const validate = () => {
          collect();
          let ok = true;
          const keys = ['TaxCode', 'Name', 'PhoneNumber', 'Email', 'Address', 'BranchId'].concat(biz() ? ['RegistrationDate'] : ['DateOfBirth', 'IdentityDate']).concat(['Loss']);
          keys.forEach(k => { if (checkMain(k)) { ok = false; if (['RegistrationDate', 'DateOfBirth', 'IdentityDate', 'Loss'].includes(k) && !st.more) { st.more = true; } } });
          if (!ok && st.more && host.querySelector('.cf-more-b.hide')) { redraw(); keys.forEach(checkMain); }
          if (biz()) st.contacts.forEach((c, i) => { if (emptyContact(c)) return markRow('c', i, {}); const e = contactErrs(c); markRow('c', i, e); if (Object.keys(e).length) ok = false; });
          st.locations.forEach((l, i) => { if (emptyLocation(l)) return markRow('l', i, {}); const e = locationErrs(l); markRow('l', i, e); if (Object.keys(e).length) ok = false; });
          if (!ok) { showErr('Còn ô chưa đúng – xem các ô tô đỏ.'); const bad = host.querySelector('.field.invalid, .cell-in.invalid'); bad && bad.scrollIntoView({ block: 'nearest' }); }
          else showErr('');
          return ok;
        };
        const payload = () => {
          const p = {};
          if (editing) Object.keys(base).forEach(k => { if (!AUDIT.has(k) && (base[k] === null || typeof base[k] !== 'object')) p[k] = base[k]; });
          else Object.assign(p, opt.defaults || {});
          const v = k => trim(main[k]) || null;
          Object.assign(p, { CustomerType: type, Name: v('Name'), PhoneNumber: v('PhoneNumber'), Email: v('Email'), Address: v('Address'), UserAssignId: v('UserAssignId'), BranchId: v('BranchId'), Source: v('Source'), Status: v('Status') || 'Active', Note: v('Note') });
          const id = trim(main.TaxCode);
          if (biz()) Object.assign(p, { TaxCode: id, LegalName: v('Name'), DisplayName: v('DisplayName'), BusinessRegistrationNumber: v('BusinessRegistrationNumber'), RegistrationDate: v('RegistrationDate'), RegistrationPlace: v('RegistrationPlace'), Industry: v('Industry'), CompanySize: v('CompanySize') });
          else {
            const isId = RX.identity.test(id);
            Object.assign(p, { LegalName: v('Name'), DisplayName: v('Name'), LastName: null, FirstName: null, Gender: v('Gender'), DateOfBirth: v('DateOfBirth'), IdentityDate: v('IdentityDate'), IdentityPlace: v('IdentityPlace'), Occupation: v('Occupation'),
              IdentityNumber: isId ? id : (editing ? base.IdentityNumber || null : null), TaxCode: isId ? (editing && base.CustomerType === 'INDIVIDUAL' ? base.TaxCode || null : null) : id });
          }
          const loss = trim(main.Loss);
          if (loss !== '' || ext.containerLossMaxPct !== undefined) p.ExternalData = JSON.stringify(Object.assign({}, ext, { containerLossMaxPct: loss === '' ? null : Number(loss) }));
          if (biz()) {
            p.SaveContacts = true;
            st.contacts.filter(c => !emptyContact(c)).forEach((c, i) => {
              const k = `ListContact[${i}].`;
              if (c.Id) p[k + 'Id'] = c.Id;
              Object.assign(p, { [k + 'FullName']: trim(c.FullName), [k + 'Roles']: c.Roles.join(','), [k + 'Position']: trim(c.Position) || null, [k + 'Phone']: trim(c.Phone) || null, [k + 'Email']: trim(c.Email) || null, [k + 'IsPrimary']: !!c.IsPrimary });
            });
          }
          p.SaveLocations = true;
          st.locations.filter(l => !emptyLocation(l)).forEach((l, i) => {
            const k = `ListLocation[${i}].`;
            if (l.Id) p[k + 'Id'] = l.Id;
            Object.assign(p, { [k + 'Name']: trim(l.Name), [k + 'Address']: trim(l.Address), [k + 'ContactName']: trim(l.ContactName) || null, [k + 'ContactPhone']: trim(l.ContactPhone) || null, [k + 'DeliveryWindowFrom']: l.DeliveryWindowFrom || null, [k + 'DeliveryWindowTo']: l.DeliveryWindowTo || null, [k + 'IsDefault']: !!l.IsDefault, [k + 'Status']: 'Active' });
          });
          return p;
        };
        // Lỗi máy chủ "Người liên hệ dòng n: …" / "Điểm giao dòng n: …" → tô dòng; lỗi ô chính → tô ô theo nội dung.
        const markServer = msg => {
          const s = String(msg || ''), mc = s.match(/Người liên hệ dòng (\d+)/), ml = s.match(/Điểm giao dòng (\d+)/);
          const nth = (list, empty, n) => { let k = 0; for (let i = 0; i < list.length; i++) { if (empty(list[i])) continue; if (++k === n) return i; } return -1; };
          if (mc) { const i = nth(st.contacts, emptyContact, +mc[1]); const tr = host.querySelector(`[data-crow="${i}"]`); tr && tr.querySelectorAll('.cell-in').forEach(el => el.classList.add('invalid')); }
          if (ml) { const i = nth(st.locations, emptyLocation, +ml[1]); const tr = host.querySelector(`[data-lrow="${i}"]`); tr && tr.querySelectorAll('.cell-in').forEach(el => el.classList.add('invalid')); }
          if (!mc && !ml) {
            const rules = [[/mã số thuế|MST|CCCD/i, 'TaxCode'], [/điện thoại/i, 'PhoneNumber'], [/email/i, 'Email'], [/địa chỉ/i, 'Address'], [/chi nhánh/i, 'BranchId'], [/tên/i, 'Name']];
            const hit = rules.find(([rx]) => rx.test(s)); if (hit) setErr(host.querySelector('#cf_' + hit[1]), ' ');
          }
        };
        const save = next => {
          if (!validate()) return;
          const btns = [m.querySelector('#cfSave'), m.querySelector('#cfSaveNext')].filter(Boolean), main0 = btns[0].innerHTML;
          btns.forEach(b => { b.disabled = true; }); btns[0].innerHTML = 'Đang lưu…';
          Store.act(editing ? 'Customer/Update' : 'Customer/Insert', { method: editing ? 'PUT' : 'POST', form: payload(), quiet: true, tables: ['Customer', 'CustomerContact', 'CustomerDeliveryLocation'] }).then(r => {
            btns.forEach(b => { b.disabled = false; }); btns[0].innerHTML = main0;
            if (!r.ok) { showErr(r.message || 'Không lưu được'); markServer(r.message); return; }
            const msg = (r.res && (r.res.responseMessage || r.res.ResponseMessage)) || (editing ? 'Đã lưu khách hàng' : 'Đã tạo khách hàng');
            UI.toast(esc(msg), 'ok');
            st.dirty = false;
            const saved = r.data && typeof r.data === 'object' ? pas(r.data) : {};
            if (next) {
              // Lưu & tạo tiếp: form trống, giữ loại khách và NV phụ trách.
              keepAssign.type = type; keepAssign.assign = main.UserAssignId;
              close();
              customerForm(null, Object.assign({}, opt, { defaults: Object.assign({}, opt.defaults || {}, { CustomerType: keepAssign.type, UserAssignId: keepAssign.assign || null }) }));
            } else close();
            opt.onSave && opt.onSave(saved);
          });
        };
        const sb = m.querySelector('#cfSave'); if (sb) sb.onclick = () => save(false);
        const sn = m.querySelector('#cfSaveNext'); if (sn) sn.onclick = () => save(true);
        const first = host.querySelector('#cf_TaxCode'); if (first && !readOnly) first.focus();
      }
    });
  }

  APP.customerForm = customerForm;
  /** Chip vai trò người liên hệ (hồ sơ 360°): Roles 'LEGAL_REP,CONTACT' → nhãn tiếng Việt. */
  APP.contactRoleChips = v => rolesOf(v).map(r => ` <span class="c-role r-${r.toLowerCase()}">${esc(ROLES.find(x => x[0] === r)[1])}</span>`).join('');
  const baseForm = UI.form;
  UI.form = (t, row, opt) => (t === 'Customer' && Store.isLive && !(opt && opt.fields) ? customerForm(row, opt || {}) : baseForm(t, row, opt));
})();

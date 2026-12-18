/* DELICARE – CUST-1.B (D-205 k, l, m): Nhập khách hàng từ Excel (3 bước) + Lịch sử nhập.
   Bước 1 tải file mẫu (Customer/ImportTemplate) → bước 2 tải lên & kiểm tra (Customer/ImportValidate) → xem trước: số hợp lệ / lỗi / đã có,
   bảng lỗi theo sheet, 20 khách hợp lệ đầu, chọn Bỏ qua / Cập nhật khách đã có, "Chỉ nhập các khách hàng hợp lệ", tải file lỗi →
   bước 3 xác nhận (Customer/ImportCommit); lần nhập lớn chạy nền → theo dõi tiến độ (Customer/ImportStatus).
   Nút "Nhập từ Excel" chỉ hiện khi có quyền Thêm ở màn Khách hàng (crm-customer). */
(function () {
  const U = UTIL, esc = U.esc, I = U.icon;
  const SCREEN = 'crm-customer';
  const ST_VI = { Checked: 'Đã kiểm tra, chưa nhập', Queued: 'Đang chờ nhập', Running: 'Đang nhập', Done: 'Hoàn tất', Failed: 'Bị lỗi' };
  const MODE_VI = { SKIP: 'Bỏ qua khách đã có', UPDATE: 'Cập nhật khách đã có' };
  const TYPE_VI = { BUSINESS: 'Doanh nghiệp', INDIVIDUAL: 'Cá nhân' };
  const n = v => U.num(+v || 0);
  const dt = v => (v ? U.date(v) + ' ' + String(v).substr(11, 5) : '');

  APP.canImportCustomer = () => Store.isLive && Store.perm(SCREEN).add !== false;
  APP.customerImportBtn = () => (APP.canImportCustomer() ? `<button class="btn" data-cimp>${I('up')} Nhập từ Excel</button>` : '');

  // Lọc danh sách theo lần nhập (crm-customer?import=<id>) – nạp danh sách Id 1 lần rồi vẽ lại.
  const impCache = {};
  APP.customerImportFilter = importId => {
    if (!importId) return null;
    if (impCache[importId]) return impCache[importId];
    impCache[importId] = { loading: true, ids: new Set() };
    Store.query('Customer/ImportCustomerIds', { importId }).then(r => { impCache[importId] = { ids: new Set((r.list || []).map(String)) }; if (APP.current === SCREEN) APP.refresh(); });
    return impCache[importId];
  };

  // Nút ở đầu trang có thể bị gom vào menu ⋯ (respHead) → bắt sự kiện theo thuộc tính, không gắn trực tiếp.
  document.addEventListener('click', e => { const b = e.target.closest && e.target.closest('[data-cimp]'); if (!b) return; e.preventDefault(); APP.customerImport(); });

  APP.customerImport = () => {
    if (!APP.canImportCustomer()) { UI.toast('Bạn không có quyền thêm khách hàng.', 'err'); return; }
    let check = null, poll = null;
    const close = UI.modal({
      title: 'Nhập khách hàng từ Excel', size: 'lg',
      sub: 'Một file gồm 3 sheet: Khách hàng, Người liên hệ, Điểm giao hàng – nối với nhau bằng cột Mã tham chiếu.',
      body: `<div class="tabs ci-tabs"><button class="tab active" data-ct="imp">Nhập file</button><button class="tab" data-ct="his">Lịch sử nhập</button></div>
        <div data-cp="imp">
          <ol class="ci-steps"><li class="on" data-s="1">Tải file mẫu</li><li data-s="2">Tải lên &amp; kiểm tra</li><li data-s="3">Xác nhận nhập</li></ol>
          <div data-ci-body></div>
        </div>
        <div data-cp="his" class="hide"></div>`,
      foot: '<button class="btn" data-close>Đóng</button><span style="flex:1"></span><span data-ci-foot class="row-flex" style="gap:8px"></span>',
      onMount: (m) => {
        const body = m.querySelector('[data-ci-body]'), foot = m.querySelector('[data-ci-foot]');
        const step = s => m.querySelectorAll('.ci-steps li').forEach(li => { li.classList.toggle('on', +li.dataset.s === s); li.classList.toggle('done', +li.dataset.s < s); });
        m.querySelectorAll('[data-ct]').forEach(b => b.onclick = () => {
          m.querySelectorAll('[data-ct]').forEach(x => x.classList.toggle('active', x === b));
          m.querySelectorAll('[data-cp]').forEach(p => p.classList.toggle('hide', p.dataset.cp !== b.dataset.ct));
          foot.classList.toggle('hide', b.dataset.ct !== 'imp');
          if (b.dataset.ct === 'his') history(m.querySelector('[data-cp="his"]'));
        });

        // ---- Bước 1 + 2: tải mẫu, chọn file ----
        const start = () => {
          step(1); check = null;
          body.innerHTML = `<div class="ci-box"><div><b>1. Tải file mẫu</b><div class="small muted">Điền theo hướng dẫn ở sheet đầu; cột có dấu * là bắt buộc; ô có danh sách thì chọn trong danh sách. Xóa các dòng ví dụ trước khi tải lên.</div></div>
              <button class="btn" data-tpl>${I('down')} Tải file mẫu</button></div>
            <div class="ci-box"><div><b>2. Chọn file đã điền</b><div class="small muted">Chỉ nhận file .xlsx tạo từ file mẫu mới nhất. Hệ thống kiểm tra toàn bộ trước, chưa ghi gì cho tới khi anh/chị xác nhận.</div></div>
              <input type="file" data-file hidden accept=".xlsx"><button class="btn primary" data-pick>${I('up')} Chọn file và kiểm tra</button></div>
            <div data-msg></div>`;
          foot.innerHTML = '';
          body.querySelector('[data-tpl]').onclick = () => Store.download('Customer/ImportTemplate');
          const inp = body.querySelector('[data-file]');
          body.querySelector('[data-pick]').onclick = () => inp.click();
          inp.onchange = () => { const f = inp.files && inp.files[0]; if (f) upload(f); };
        };
        const upload = file => {
          step(2);
          const msg = body.querySelector('[data-msg]');
          if (!/\.xlsx$/i.test(file.name)) { msg.innerHTML = `<div class="ci-msg warn">Chỉ nhận file Excel .xlsx tạo từ file mẫu.</div>`; return; }
          msg.innerHTML = `<div class="muted small">Đang kiểm tra file ${esc(file.name)}…</div>`;
          const fd = new FormData(); fd.append('File', file, file.name);
          Store.act('Customer/ImportValidate', { json: fd, quiet: true }).then(r => {
            if (!r.ok) { msg.innerHTML = `<div class="ci-msg warn">${esc(r.message || 'Không kiểm tra được file.')}</div>`; return; }
            check = r.data; preview();
          });
        };

        // ---- Xem trước ----
        const preview = () => {
          const c = check, errs = c.listError || [], pv = c.listPreview || [];
          const sheets = [...new Set(errs.map(e => e.sheet))];
          body.innerHTML = `<div class="small muted mb">File <b>${esc(c.fileName || '')}</b> · ${n(c.total)} khách hàng · kết quả kiểm tra giữ đến ${dt(c.expiresAt)}</div>`
            + UI.kpis([UI.kpi('Hợp lệ', n(c.valid), 'khách hàng', 'check', 'green'), UI.kpi('Có lỗi', n(c.error), 'khách hàng', 'alert', c.error ? 'red' : 'green'), UI.kpi('Đã có trong hệ thống', n(c.existing), 'theo mã số thuế / CCCD', 'users', 'orange')], 'compact')
            + (errs.length ? `<div class="ci-sec"><div class="row-flex" style="gap:8px;flex-wrap:wrap;align-items:center"><b>Lỗi cần sửa (${n(errs.length)})</b>
                <select class="select ci-sel" data-sh aria-label="Lọc theo sheet"><option value="">Mọi sheet</option>${sheets.map(s => `<option>${esc(s)}</option>`).join('')}</select>
                <span style="flex:1"></span><button class="btn" data-errf>${I('down')} Tải file lỗi</button></div>
                <div class="small muted">File lỗi là file của anh/chị, tô đỏ ô lỗi và ghi lý do ở cột cuối – sửa xong tải lên lại.</div>
                <div class="table-responsive ci-tbl"><table class="table"><thead><tr><th>Sheet</th><th>Dòng</th><th>Cột</th><th>Mã tham chiếu</th><th>Lỗi</th></tr></thead><tbody data-errs></tbody></table></div></div>` : '<div class="ci-msg ok">Không có lỗi – mọi khách hàng trong file đều hợp lệ.</div>')
            + (pv.length ? `<div class="ci-sec"><b>Khách hàng hợp lệ${c.valid > pv.length ? ` (${n(pv.length)} khách đầu / ${n(c.valid)})` : ''}</b>
                <div class="table-responsive ci-tbl"><table class="table"><thead><tr><th>Dòng</th><th>Khách hàng</th><th>Loại</th><th>MST / CCCD</th><th class="num">Liên hệ</th><th class="num">Điểm giao</th><th>Ghi chú</th></tr></thead><tbody>
                ${pv.map(p => `<tr><td>${p.row}</td><td>${esc(p.name || '')}<div class="muted small">${esc(p.ref || '')}</div></td><td class="nw">${esc(TYPE_VI[String(p.customerType || '').toUpperCase()] || '')}</td><td>${esc(p.taxCode || '')}</td><td class="num">${n(p.contactCount)}</td><td class="num">${n(p.locationCount)}</td>
                  <td>${p.existing ? UI.tag('Đã có: ' + (p.existingCode || ''), 'orange') + (p.existingName ? `<div class="muted small">${esc(p.existingName)}</div>` : '') : UI.tag('Khách mới', 'green')}</td></tr>`).join('')}</tbody></table></div></div>` : '')
            + `<div class="ci-sec ci-opts">
                ${c.existing ? `<div><b>Khách đã có trong hệ thống</b><label class="ci-radio"><input type="radio" name="ciMode" value="SKIP" checked> Bỏ qua (giữ nguyên thông tin đang có)</label><label class="ci-radio"><input type="radio" name="ciMode" value="UPDATE"> Cập nhật (ghi đè các ô có giá trị trong file, thêm liên hệ / điểm giao mới)</label></div>` : ''}
                ${c.error ? `<label class="ci-radio"><input type="checkbox" data-only> Chỉ nhập các khách hàng hợp lệ (${n(c.valid)} khách), bỏ qua ${n(c.error)} khách có lỗi</label>` : ''}
                ${c.valid > c.backgroundThreshold ? `<div class="small muted">Trên ${n(c.backgroundThreshold)} khách: hệ thống nhập ở chế độ nền, anh/chị theo dõi tiến độ tại đây hoặc ở tab Lịch sử nhập.</div>` : ''}</div>`;
          const tb = body.querySelector('[data-errs]');
          const drawErr = sh => { if (tb) tb.innerHTML = errs.filter(e => !sh || e.sheet === sh).slice(0, 300).map(e => `<tr><td class="nw">${esc(e.sheet)}</td><td>${e.row || ''}</td><td>${esc(e.column || '')}</td><td>${esc(e.ref || '')}</td><td>${esc(e.message)}</td></tr>`).join(''); };
          drawErr('');
          const sel = body.querySelector('[data-sh]'); if (sel) sel.onchange = () => drawErr(sel.value);
          const ef = body.querySelector('[data-errf]'); if (ef) ef.onclick = () => Store.download('Customer/ImportErrorFile', { importId: c.importId });
          foot.innerHTML = `<button class="btn" data-again>Chọn file khác</button><button class="btn primary" data-go>${I('check')} Xác nhận nhập</button>`;
          foot.querySelector('[data-again]').onclick = start;
          const go = foot.querySelector('[data-go]'), only = body.querySelector('[data-only]');
          const sync = () => { go.disabled = !c.valid || (c.error > 0 && !(only && only.checked)); go.title = go.disabled ? (c.valid ? 'Sửa lỗi hoặc chọn "Chỉ nhập các khách hàng hợp lệ"' : 'Không có khách hàng hợp lệ để nhập') : ''; };
          if (only) only.onchange = sync; sync();
          go.onclick = () => {
            const mode = (body.querySelector('[name="ciMode"]:checked') || {}).value || 'SKIP';
            go.disabled = true;
            Store.act('Customer/ImportCommit', { form: { ImportId: c.importId, Mode: mode, OnlyValid: !!(only && only.checked) }, quiet: true }).then(r => {
              if (!r.ok) { go.disabled = false; UI.toast(esc(r.message || 'Không nhập được.'), 'err'); return; }
              result(r.data);
            });
          };
        };

        // ---- Bước 3: kết quả / tiến độ ----
        const result = s => {
          step(3);
          const running = s.status === 'Queued' || s.status === 'Running';
          const pct = s.toProcess ? Math.round(100 * (s.processed || 0) / s.toProcess) : 100;
          body.innerHTML = `<div class="ci-sec"><div class="row-flex" style="gap:8px;align-items:center"><b>${running ? 'Đang nhập…' : s.status === 'Failed' ? 'Nhập bị dừng do lỗi' : 'Đã nhập xong'}</b>${UI.tag(ST_VI[s.status] || '', running ? 'orange' : s.status === 'Failed' ? 'red' : 'green')}</div>
              ${running ? `<div class="ci-bar" role="progressbar" aria-valuenow="${pct}" aria-valuemin="0" aria-valuemax="100"><span style="width:${pct}%"></span></div><div class="small muted">${n(s.processed)} / ${n(s.toProcess)} khách · có thể đóng hộp thoại, việc nhập vẫn tiếp tục</div>` : ''}</div>`
            + UI.kpis([UI.kpi('Tạo mới', n(s.created), 'khách hàng', 'plus', 'green'), UI.kpi('Cập nhật', n(s.updated), 'khách hàng', 'edit', 'blue'), UI.kpi('Bỏ qua', n(s.skipped + (s.checkError || 0)), 'đã có / có lỗi', 'clipboard', 'orange'), UI.kpi('Không ghi được', n(s.failed), 'khách hàng', 'alert', s.failed ? 'red' : 'green')], 'compact')
            + ((s.listFailed || []).length ? `<div class="ci-sec"><b>Khách không ghi được</b><div class="table-responsive ci-tbl"><table class="table"><thead><tr><th>Dòng</th><th>Mã tham chiếu</th><th>Lý do</th></tr></thead><tbody>${s.listFailed.map(e => `<tr><td>${e.row || ''}</td><td>${esc(e.ref || '')}</td><td>${esc(e.message)}</td></tr>`).join('')}</tbody></table></div></div>` : '');
          foot.innerHTML = running ? '' : `<button class="btn" data-again>Nhập file khác</button>${s.created + s.updated ? `<button class="btn primary" data-view>${I('users')} Xem khách vừa nhập</button>` : ''}`;
          const ag = foot.querySelector('[data-again]'); if (ag) ag.onclick = start;
          const vw = foot.querySelector('[data-view]'); if (vw) vw.onclick = () => { close(); APP.go(SCREEN + '?import=' + encodeURIComponent(s.importId)); };
          clearTimeout(poll);
          if (running) poll = setTimeout(() => { if (!document.body.contains(body)) return; Store.query('Customer/ImportStatus', { importId: s.importId }).then(r => { if (r.ok && r.data) result(r.data); else poll = setTimeout(() => result(s), 3000); }); }, 1500);
          else Store.reload(['Customer', 'CustomerContact', 'CustomerDeliveryLocation']).then(() => { if (APP.current === SCREEN) APP.refresh(); });
        };

        // ---- Lịch sử nhập ----
        const history = box => {
          box.innerHTML = '<div class="muted small">Đang tải…</div>';
          Store.query('Customer/ImportHistory').then(r => {
            const list = r.list || [];
            if (!r.ok) { box.innerHTML = `<div class="ci-msg warn">${esc(r.message || 'Không tải được lịch sử nhập.')}</div>`; return; }
            box.innerHTML = list.length ? `<div class="table-responsive ci-tbl"><table class="table"><thead><tr><th>Thời điểm</th><th>Người nhập</th><th>Tên file</th><th>Cách xử lý khách đã có</th><th class="num">Tạo mới</th><th class="num">Cập nhật</th><th class="num">Bỏ qua</th><th class="num">Lỗi</th><th>Trạng thái</th><th></th></tr></thead><tbody>
              ${list.map(h => `<tr><td class="nw">${dt(h.createdAt)}</td><td>${esc(h.userName || '')}</td><td>${esc(h.fileName || '')}</td><td>${esc(MODE_VI[h.mode] || '')}</td><td class="num">${n(h.created)}</td><td class="num">${n(h.updated)}</td><td class="num">${n(h.skipped + (h.checkError || 0))}</td><td class="num">${n(h.failed)}</td>
                <td>${UI.tag(ST_VI[h.status] || '', h.status === 'Done' ? 'green' : h.status === 'Failed' ? 'red' : 'orange')}</td><td>${h.created + h.updated ? `<button class="btn xs" data-hv="${esc(h.importId)}">Xem khách</button>` : ''}</td></tr>`).join('')}</tbody></table></div>`
              : '<div class="muted">Chưa có lần nhập nào.</div>';
            box.querySelectorAll('[data-hv]').forEach(b => b.onclick = () => { close(); APP.go(SCREEN + '?import=' + encodeURIComponent(b.dataset.hv)); });
          });
        };
        start();
      }
    });
  };
})();

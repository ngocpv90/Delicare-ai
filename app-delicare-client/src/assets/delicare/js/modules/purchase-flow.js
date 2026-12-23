/* UI-6.18 (D-99): mua hàng liền mạch.
 * A. Form "Đề nghị mua" (thay UI.form('PurchaseRequest') chế độ API + nút "Sửa dòng" ở trang chi tiết bản Nháp): số / ngày lập / người đề nghị máy chủ tự điền (chỉ đọc),
 *    không có ô trạng thái; Ngày cần hàng*, Ghi chú, bảng nguyên liệu (gõ tên để thêm; số lượng; ĐVT quy đổi được; ngày cần từng dòng; tồn hiện tại; NCC gợi ý · giá – quy tắc C;
 *    cảnh báo dưới ngưỡng an toàn / chưa có NCC) + Tổng ước tính; Lưu nháp · Gửi duyệt luôn (API PurchaseRequest/Create, UpdateLines, GetSupplierSuggestion).
 * D. (bỏ – KHM-1.3, D-166 g) khối "Chọn nhà cung cấp" + "Chờ gửi NCC" của màn Đơn mua chuyển sang khối NCC ở Kế hoạch mua. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const nil = v => v === null || v === undefined || v === '';
  const day = v => (v ? String(v).slice(0, 10) : '');
  const ingBox = (inp, onPick) => {
    const dl = document.createElement('datalist'); dl.id = 'pr' + Math.random().toString(36).slice(2); inp.setAttribute('list', dl.id); inp.after(dl);
    let map = {}, t;
    inp.oninput = () => { clearTimeout(t); const q = inp.value.trim(); if (map[q]) { onPick(map[q]); return; } if (q.length < 2) return;
      t = setTimeout(() => Store.query('Ingredient/GetAll', { SearchText: q, Page: 1, PageSize: 20, ProcessState: 'RAW,PREPPED' /* SCB-1.4b (D-162 f): mã thô + mã sơ chế mua sẵn – không mã đã nấu */ }).then(x => { map = {}; (x.list || []).forEach(r => { map[(r.name || '') + ' · ' + (r.code || '')] = r; }); dl.innerHTML = Object.keys(map).map(k => `<option value="${esc(k)}">`).join(''); }), 250); };
  };
  // ---------- A. Form đề nghị mua ----------
  function prForm(row, opt = {}) {
    const isNew = !row || !row.Id;
    const st = { lines: [], sug: {} };
    const load = isNew ? Promise.resolve(null) : Store.query('PurchaseRequest/GetDetail', { id: row.Id });
    load.then(x => {
      const d = x && x.ok ? x.data : null, pr = d ? d.purchaseRequest : {};
      if (d) st.lines = (d.listLine || []).map(l => ({ key: l.id, ingredientId: l.ingredientId, name: l.ingredientName || '', quantity: l.quantity, unitId: l.unitId, requiredDate: day(l.requiredDate), note: l.note || '' }));
      UI.modal({ title: isNew ? 'Đề nghị mua hàng' : 'Sửa đề nghị mua ' + esc(pr.requestNumber || ''), sub: isNew ? 'Số, ngày lập, người đề nghị hệ thống tự điền khi lưu · trạng thái: Nháp' : 'Nháp – sửa dòng trước khi gửi duyệt', size: 'xl',
        body: `<div class="form-grid"><div class="field"><label>Ngày cần hàng <span class="req">*</span></label><input type="date" class="input" id="prNeed" value="${day(pr.requiredDate) || U.addDays(Store.ctx.date, 2)}"></div>
          <div class="field"><label>Ghi chú / lý do</label><input class="input" id="prNote" value="${esc(pr.note || '')}"></div>
          <div class="field"><label>Số đề nghị</label><input class="input" value="${esc(pr.requestNumber || 'Tự sinh khi lưu')}" disabled></div><div class="field"><label>Người đề nghị · ngày lập</label><input class="input" value="${esc(d ? (d.requesterName || '') + ' · ' + U.date(pr.requestDate) : 'Tài khoản đang đăng nhập · hôm nay')}" disabled></div></div>
          <div class="table-wrap mt"><table class="table dc-table pr-lines"><thead><tr><th>Nguyên liệu</th><th class="num">Số lượng</th><th>ĐVT</th><th>Ngày cần</th><th class="num">Tồn hiện tại</th><th>NCC gợi ý · giá</th><th class="num">Ước tính</th><th></th></tr></thead><tbody id="prBody"></tbody></table></div>
          <div class="row-flex mt"><input class="input" id="prAdd" placeholder="+ Gõ tên nguyên liệu để thêm dòng" style="max-width:360px"><span class="spacer"></span><b>Tổng giá trị ước tính: <span id="prTotal">0 ₫</span></b></div>`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn" id="prSave">Lưu nháp</button><button class="btn primary" id="prSub">Gửi duyệt luôn</button>`,
        onMount: (m, close) => {
          const g = s => m.querySelector(s);
          let tq;
          const refresh = () => { clearTimeout(tq); tq = setTimeout(() => {
            if (!st.lines.length) { draw(); return; }
            Store.act('PurchaseRequest/GetSupplierSuggestion', { json: { requiredDate: g('#prNeed').value, listLine: st.lines.map(l => ({ key: l.key, ingredientId: l.ingredientId, quantity: +l.quantity || 0, unitId: l.unitId || null, requiredDate: l.requiredDate || null })) }, quiet: true, tables: [] })
              .then(x => { st.sug = {}; ((x.res && x.res.listData) || []).forEach(s => { st.sug[s.key] = s; }); draw(); });
          }, 300); };
          const draw = () => {
            let total = 0;
            g('#prBody').innerHTML = st.lines.map((l, i) => {
              const s = st.sug[l.key] || {}, card = (s.listCard || []).find(c => c.suggested), amt = card && card.amount ? card.amount : 0; total += amt;
              return `<tr data-i="${i}"><td><b>${esc(l.name)}</b>${s.belowMinimum ? '<div class="small bad">Dưới ngưỡng an toàn</div>' : ''}</td><td class="num"><input type="number" min="0" step="any" class="input pr-q" data-q value="${l.quantity || ''}"></td>
                <td><select class="select pr-u" data-u></select></td><td><input type="date" class="input" data-d value="${l.requiredDate || ''}"></td><td class="num">${nil(s.stockQuantity) ? '–' : U.num(s.stockQuantity, 2)}</td>
                <td class="small">${s.supplierName ? `<b>${esc(s.supplierName)}</b> · ${U.money(s.unitPrice)}${card && card.note ? `<div class="muted">${esc(card.note)}</div>` : ''}` : `<span class="bad">Cần chọn NCC${s.reason ? ': ' + esc(s.reason) : ''}</span>`}${s.reason && s.supplierName ? `<div class="muted">${esc(s.reason)}</div>` : ''}</td>
                <td class="num">${amt ? U.money(amt) : '–'}</td><td><button class="btn xs danger" data-x>✕</button></td></tr>`;
            }).join('') || '<tr><td colspan="8" class="muted">Chưa có dòng – gõ tên nguyên liệu bên dưới để thêm</td></tr>';
            g('#prTotal').textContent = U.money(total);
            m.querySelectorAll('#prBody [data-i]').forEach(tr => {
              const l = st.lines[+tr.dataset.i];
              UI.unitSelect(tr.querySelector('[data-u]'), { ingredientId: l.ingredientId, value: l.unitId }).then(list => { if (!l.unitId && list.length) l.unitId = (list.find(u => u.isBase) || list[0]).id; });
              tr.querySelector('[data-q]').onchange = e => { l.quantity = +e.target.value; refresh(); };
              tr.querySelector('[data-u]').onchange = e => { l.unitId = e.target.value; refresh(); };
              tr.querySelector('[data-d]').onchange = e => { l.requiredDate = e.target.value; refresh(); };
              tr.querySelector('[data-x]').onclick = () => { st.lines.splice(+tr.dataset.i, 1); refresh(); };
            });
          };
          ingBox(g('#prAdd'), r => {
            g('#prAdd').value = '';
            const ex = st.lines.find(l => l.ingredientId === r.id);
            if (ex) { UI.toast('Nguyên liệu đã có trong đề nghị – sửa số lượng ở dòng đó', 'warn'); return; }
            st.lines.push({ key: U.uuid(), ingredientId: r.id, name: r.name || '', quantity: 1, unitId: null, requiredDate: '' }); refresh();
            setTimeout(() => { const q = [...m.querySelectorAll('[data-q]')].pop(); if (q) { q.focus(); q.select(); } }, 400);
          });
          g('#prNeed').onchange = refresh;
          draw(); refresh();
          const save = submit => {
            if (!g('#prNeed').value) return UI.toast('Chọn ngày cần hàng', 'err');
            if (!st.lines.length) return UI.toast('Đề nghị phải có ít nhất 1 dòng nguyên liệu', 'err');
            if (st.lines.some(l => !(+l.quantity > 0))) return UI.toast('Số lượng mỗi dòng phải lớn hơn 0', 'err');
            const listLine = st.lines.map(l => ({ ingredientId: l.ingredientId, quantity: +l.quantity, unitId: l.unitId || null, requiredDate: l.requiredDate || null, note: l.note || null }));
            const call = isNew ? Store.act('PurchaseRequest/Create', { json: { requiredDate: g('#prNeed').value, note: g('#prNote').value.trim() || null, submit, listLine }, tables: ['PurchaseRequest', 'PurchaseRequestLine'] })
              : Store.act('PurchaseRequest/UpdateLines', { json: { id: row.Id, requiredDate: g('#prNeed').value, note: g('#prNote').value, listLine }, tables: ['PurchaseRequest', 'PurchaseRequestLine'] })
                .then(x => (x.ok && submit ? Store.act('PurchaseRequest/Submit', { form: { Id: row.Id }, tables: ['PurchaseRequest'] }) : x));
            call.then(x => { if (!x.ok) return; close(); UI.toast(esc((x.res && x.res.responseMessage) || (submit ? 'Đã gửi duyệt' : 'Đã lưu nháp')), 'ok'); if (opt.onSave) opt.onSave(x); else APP.refresh(); });
          };
          g('#prSave').onclick = () => save(false); g('#prSub').onclick = () => save(true);
        } });
    });
  }
  APP.prForm = prForm;
  const baseForm = UI.form;
  UI.form = (t, row, opt) => (t === 'PurchaseRequest' && Store.isLive ? prForm(row, opt || {}) : baseForm(t, row, opt));

  // KHM-1.3 (D-166 g): bỏ khối "Chọn nhà cung cấp" + "Chờ gửi NCC" khỏi màn Đơn mua (D-99 D) – chọn NCC chỉ ở Kế hoạch mua (⋯ trên dòng / Lập đơn mua),
  // gửi NCC chỉ ở khối NCC (Xem tin & gửi NCC). Màn Đơn mua còn danh sách + trang chi tiết (tra cứu, nhận hàng, đóng đơn, in).
})();

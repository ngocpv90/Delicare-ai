/* UI-6.19 (D-100): bảng giá nhà cung cấp.
 * A. Form "Giá nguyên liệu của nhà cung cấp" (thay UI.form('SupplierMaterial') chế độ API – danh sách, trang NCC, trang nguyên liệu): NCC* / Nguyên liệu* (ô tìm theo
 *    từ khóa), Đơn giá* + Giá tính theo* (chỉ đơn vị quy đổi được về ĐVT kho – UI.unitSelect, + Tạo đơn vị đóng gói), "= X đ / ĐVT kho", so với giá trước ±%
 *    (≥ ngưỡng → đỏ "đơn mua sẽ phải duyệt"), Áp dụng từ* / Đến ngày (chỉ ngày), Đặt tối thiểu, Số ngày giao, Ngày giao trong tuần (T2…CN / Hằng ngày), Ưu tiên,
 *    Mã hàng NCC, Yêu cầu chất lượng. Cột phải: Lịch sử giá + So với NCC khác. Giá đã áp dụng → "Lưu giá mới từ ngày" (SaveNewPrice), không ghi đè.
 * C. PM-2 (D-183): màn "Bảng giá nhà cung cấp" (ma trận) đã bỏ – các chức năng (ma trận giá hôm nay, Đặt ưu tiên, Gia hạn, Chia tỷ lệ NCC, Nhập báo giá Excel,
 *    Xuất bảng giá, Báo giá tháng) là hàm dùng chung APP.price* / APP.quote* cho trang Nhà cung cấp + Nguyên liệu; #/scm-supplier-material chuyển về Nhà cung cấp. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const nil = v => v === null || v === undefined || v === '';
  const DAYS = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  const pct = () => (APP.rules && APP.rules.approvalFlagPricePct) || 10;
  const day = v => (v ? String(v).slice(0, 10) : '');
  const can = a => { const p = Store.perm('scm-supplier-material'); return p.access !== false && p[a] !== false; };
  // Ô tìm theo từ khóa (không giới hạn 400 dòng): input + datalist, tra API GetAll.
  const searchBox = (inp, api, label, onPick) => {
    const dl = document.createElement('datalist'); dl.id = 'dl' + Math.random().toString(36).slice(2); inp.setAttribute('list', dl.id); inp.after(dl);
    let map = {}, t;
    inp.oninput = () => {
      clearTimeout(t); const q = inp.value.trim();
      if (map[q]) return onPick(map[q]);
      if (q.length < 2) return;
      t = setTimeout(() => Store.query(api, Object.assign({ SearchText: q, Page: 1, PageSize: 20 }, api === 'Ingredient/GetAll' ? { ProcessState: 'RAW,PREPPED' } : {}) /* SCB-1.4b (D-162 f): giá NCC cho mã thô + mã sơ chế sẵn */).then(x => { map = {}; (x.list || []).forEach(r => { map[label(r)] = r; }); dl.innerHTML = Object.keys(map).map(k => `<option value="${esc(k)}">`).join(''); }), 250);
    };
  };
  function priceForm(row, opt = {}) {
    const r = row || Object.assign({}, opt.defaults || {}), isNew = !r.Id;
    const st = { supplierId: r.SupplierId || '', ingredientId: r.IngredientId || '', base: null, factor: 1, units: [] };
    const fixedSup = !!(opt.defaults && opt.defaults.SupplierId) || !isNew, fixedIng = !!(opt.defaults && opt.defaults.IngredientId) || !isNew;
    const freq = String(r.DeliveryFrequency || ''), daysOn = freq === 'HANG_NGAY' ? DAYS : freq.split(',').filter(d => DAYS.includes(d));
    const oldFreq = freq && freq !== 'HANG_NGAY' && !daysOn.length ? freq : '';
    const applied = !isNew && r.EffectiveFrom && day(r.EffectiveFrom) <= Store.ctx.date;
    UI.modal({ title: 'Giá nguyên liệu của nhà cung cấp', sub: isNew ? 'Giá mới – giá đang áp dụng của cùng NCC × nguyên liệu tự kết thúc hôm trước' : (applied ? 'Giá đã áp dụng – đổi đơn giá / đơn vị sẽ lưu thành giá mới' : 'Giá chưa áp dụng – sửa trực tiếp'), size: 'xl',
      body: `<div class="sp-two"><div>
        <h3>Nhà cung cấp &amp; nguyên liệu</h3><div class="form-grid">
          <div class="field"><label>Nhà cung cấp <span class="req">*</span></label><input class="input" id="spSup" value="${esc(fixedSup ? Store.label('Supplier', r.SupplierId) : '')}" ${fixedSup ? 'disabled' : 'placeholder="Gõ tên / mã NCC"'}></div>
          <div class="field"><label>Nguyên liệu <span class="req">*</span></label><input class="input" id="spIng" value="${esc(fixedIng ? Store.label('Ingredient', r.IngredientId) : '')}" ${fixedIng ? 'disabled' : 'placeholder="Gõ tên / mã nguyên liệu"'}></div></div>
        <h3 class="mt">Giá</h3><div class="form-grid">
          <div class="field"><label>Đơn giá (đ) <span class="req">*</span></label><input type="number" min="0" step="any" class="input" id="spPrice" value="${nil(r.UnitPrice) ? '' : r.UnitPrice}"><div class="small" id="spPer"></div></div>
          <div class="field"><label>Giá tính theo <span class="req">*</span></label><div class="row-flex"><select class="select" id="spUnit"><option value="">— Chọn nguyên liệu trước —</option></select><button class="btn sm" id="spPack" title="Tạo đơn vị đóng gói">${I('plus')}</button></div></div></div>
        <h3 class="mt">Thời gian áp dụng</h3><div class="form-grid">
          <div class="field"><label>Áp dụng từ ngày <span class="req">*</span></label><input type="date" class="input" id="spFrom" value="${day(r.EffectiveFrom) || Store.ctx.date}"></div>
          <div class="field"><label>Đến ngày</label><input type="date" class="input" id="spTo" value="${day(r.EffectiveTo)}"><div class="small muted">Trống = chưa hết hạn</div></div></div>
        <h3 class="mt">Điều kiện giao</h3><div class="form-grid">
          <div class="field"><label>Đặt tối thiểu <span class="small muted" id="spMoqU"></span></label><input type="number" min="0" step="any" class="input" id="spMoq" value="${nil(r.MinimumOrderQuantity) ? '' : r.MinimumOrderQuantity}"></div>
          <div class="field"><label>Số ngày giao (kể từ lúc đặt)</label><input type="number" min="0" class="input" id="spLead" value="${nil(r.LeadTimeDays) ? '' : r.LeadTimeDays}"></div>
          <div class="field" style="grid-column:1/-1"><label>Ngày giao trong tuần</label><div class="row-flex sp-days">${DAYS.map(d => `<label class="chip-radio"><input type="checkbox" data-day="${d}" ${daysOn.includes(d) ? 'checked' : ''}> ${d}</label>`).join('')}<label class="chip-radio"><input type="checkbox" id="spDaily" ${freq === 'HANG_NGAY' ? 'checked' : ''}> Hằng ngày</label>${oldFreq ? `<span class="small muted">${esc(oldFreq)} (giá trị cũ)</span>` : ''}</div></div></div>
        <h3 class="mt">Ưu tiên &amp; thông tin thêm</h3><div class="form-grid">
          <div class="field"><label class="row-flex"><input type="checkbox" id="spPref" ${r.IsPreferred ? 'checked' : ''}> Nhà cung cấp ưu tiên cho nguyên liệu này</label><div class="small muted">Mỗi nguyên liệu 1 NCC ưu tiên – bật sẽ bỏ ưu tiên NCC khác.</div></div>
          <div class="field"><label>Mã hàng của NCC</label><input class="input" id="spCode" value="${esc(r.SupplierMaterialCode || '')}"></div>
          <div class="field" style="grid-column:1/-1"><label>Yêu cầu chất lượng</label><input class="input" id="spQa" value="${esc(r.QualityRequirement || '')}"></div></div>
        </div><div class="sp-side"><h3>Lịch sử giá</h3><div id="spHist" class="small muted">Chọn NCC và nguyên liệu</div><h3 class="mt">So với NCC khác</h3><div id="spCmp" class="small muted">Chọn nguyên liệu</div></div></div>`,
      foot: `<button class="btn" data-close>Hủy</button>${!isNew && applied ? '<button class="btn" id="spSaveInfo" title="Chỉ lưu tối thiểu / ngày giao / mã hàng / yêu cầu chất lượng / ngày kết thúc">Lưu thông tin phụ</button>' : ''}<button class="btn primary" id="spOk">${isNew ? 'Lưu giá' : applied ? 'Lưu giá mới từ ngày' : 'Lưu'}</button>`,
      onMount: (m, close) => {
        const g = s => m.querySelector(s);
        let hist = [];
        const per = () => {
          const p = +g('#spPrice').value, u = st.units.find(x => x.id === g('#spUnit').value), base = st.units.find(x => x.isBase);
          g('#spMoqU').textContent = u ? '(' + (u.code || '') + ')' : '';
          if (!(p > 0) || !u) { g('#spPer').innerHTML = ''; return; }
          const pb = p / (u.factor || 1), prev = hist.find(h => h.id !== r.Id && day(h.effectiveFrom) <= g('#spFrom').value && h.pricePerBase);
          const ch = prev ? (pb - prev.pricePerBase) / prev.pricePerBase * 100 : null;
          g('#spPer').innerHTML = `= ${U.money(Math.round(pb))} / ${esc((base && base.code) || '')}${ch === null ? '' : ` · so với giá trước: <span class="${ch >= pct() ? 'bad' : ch < 0 ? 'up' : ''}">${ch > 0 ? '+' : ''}${U.num(ch, 1)}%</span>${ch >= pct() ? ' – <b class="bad">đơn mua sẽ phải duyệt</b>' : ''}`}`;
        };
        const loadSide = () => {
          if (st.supplierId && st.ingredientId) Store.query('SupplierMaterial/GetPriceHistory', { supplierId: st.supplierId, ingredientId: st.ingredientId }).then(x => {
            hist = x.list || [];
            g('#spHist').innerHTML = hist.length ? `<table class="table dc-table"><thead><tr><th>Áp dụng</th><th class="num">Giá / ĐVT kho</th><th class="num">%</th></tr></thead><tbody>${hist.map(h => `<tr class="${h.id === r.Id ? 'sp-cur' : ''}"><td>${U.date(h.effectiveFrom)} – ${h.effectiveTo ? U.date(h.effectiveTo) : '…'}</td><td class="num">${nil(h.pricePerBase) ? '–' : U.money(h.pricePerBase)}<div class="small muted">${U.money(h.unitPrice)} / ${esc(h.unitName || '')}</div></td><td class="num">${nil(h.changePct) ? '' : (h.changePct > 0 ? '+' : '') + U.num(h.changePct, 1) + '%'}</td></tr>`).join('')}</tbody></table>` : 'Chưa có giá trước đây';
            per();
          });
          if (st.ingredientId) Store.query('SupplierMaterial/GetCompare', { ingredientId: st.ingredientId, date: g('#spFrom').value }).then(x => {
            const l = x.list || [];
            g('#spCmp').innerHTML = l.length ? l.map(c => `<div class="spread sp-cmp"><span>${esc(c.supplierName || '')} ${c.isPreferred ? UI.tag('Ưu tiên', 'green') : ''}${c.isCheapest ? ' ' + UI.tag('Rẻ nhất', 'blue') : ''}</span><span class="num">${nil(c.pricePerBase) ? '–' : U.money(c.pricePerBase)}<span class="small muted"> · ${nil(c.onTimePct) ? 'chưa có lịch sử' : U.num(c.onTimePct, 0) + '% đúng hẹn'}</span></span></div>`).join('') : 'Chưa NCC nào có giá đang áp dụng';
          });
        };
        const loadUnits = () => {
          if (!st.ingredientId) return;
          UI.unitSelect(g('#spUnit'), { ingredientId: st.ingredientId, value: r.PurchaseUomId }).then(list => { st.units = list; per(); });
        };
        g('#spPack').onclick = () => { const base = st.units.find(x => x.isBase); APP.packUnitForm({ baseUnitId: base && base.id, onSave: u => { r.PurchaseUomId = u.id; loadUnits(); } }); };
        if (!fixedSup) searchBox(g('#spSup'), 'Supplier/GetAll', s => (s.name || '') + ' · ' + (s.code || ''), s => { st.supplierId = s.id; loadSide(); });
        if (!fixedIng) searchBox(g('#spIng'), 'Ingredient/GetAll', s => (s.name || '') + ' · ' + (s.code || ''), s => { st.ingredientId = s.id; r.PurchaseUomId = null; loadUnits(); loadSide(); });
        ['#spPrice', '#spUnit', '#spFrom'].forEach(s => { g(s).addEventListener('input', per); g(s).addEventListener('change', per); });
        g('#spDaily').onchange = () => m.querySelectorAll('[data-day]').forEach(c => { c.checked = g('#spDaily').checked; });
        // Tên NCC / nguyên liệu khi mở từ bảng (dữ liệu máy khách có thể chưa nạp) → đọc GetById.
        if (fixedSup && st.supplierId) Store.query('Supplier/GetById', { id: st.supplierId }).then(x => { if (x.ok && x.data) g('#spSup').value = (x.data.name || '') + ' · ' + (x.data.code || ''); });
        if (fixedIng && st.ingredientId) Store.query('Ingredient/GetById', { id: st.ingredientId }).then(x => { if (x.ok && x.data) g('#spIng').value = (x.data.name || '') + ' · ' + (x.data.code || ''); });
        loadUnits(); loadSide();
        const form = () => {
          const ds = [...m.querySelectorAll('[data-day]:checked')].map(c => c.dataset.day);
          return { SupplierId: st.supplierId, IngredientId: st.ingredientId, UnitPrice: +g('#spPrice').value || null, PurchaseUomId: g('#spUnit').value || null, EffectiveFrom: g('#spFrom').value, EffectiveTo: g('#spTo').value || null,
            MinimumOrderQuantity: g('#spMoq').value === '' ? null : +g('#spMoq').value, LeadTimeDays: g('#spLead').value === '' ? null : +g('#spLead').value,
            DeliveryFrequency: g('#spDaily').checked || ds.length === 7 ? 'HANG_NGAY' : ds.length ? ds.join(',') : (oldFreq || null), IsPreferred: g('#spPref').checked,
            SupplierMaterialCode: g('#spCode').value.trim() || null, QualityRequirement: g('#spQa').value.trim() || null, Status: 'Active' };
        };
        const done = x => { if (!x.ok) return; close(); const msg = (x.res && x.res.responseMessage) || 'Đã lưu giá'; UI.toast(esc(msg), /Bỏ ưu tiên|tự kết thúc/.test(msg) ? 'warn' : 'ok'); if (opt.onSave) opt.onSave(x); else APP.refresh(); };
        const check = f => { if (!f.SupplierId || !f.IngredientId) return 'Chọn nhà cung cấp và nguyên liệu'; if (!(f.UnitPrice > 0)) return 'Nhập đơn giá lớn hơn 0'; if (!f.PurchaseUomId) return 'Chọn "Giá tính theo"'; if (!f.EffectiveFrom) return 'Chọn ngày áp dụng'; return ''; };
        g('#spOk').onclick = () => {
          const f = form(), e = check(f); if (e) return UI.toast(e, 'err');
          if (isNew) return Store.act('SupplierMaterial/Insert', { form: f, tables: ['SupplierMaterial'] }).then(done);
          const priceChanged = +f.UnitPrice !== +r.UnitPrice || f.PurchaseUomId !== r.PurchaseUomId || f.EffectiveFrom !== day(r.EffectiveFrom);
          if (applied && priceChanged) return Store.act('SupplierMaterial/SaveNewPrice', { form: f.EffectiveFrom === day(r.EffectiveFrom) ? Object.assign(f, { EffectiveFrom: Store.ctx.date }) : f, tables: ['SupplierMaterial'] }).then(done);
          if (applied && !priceChanged) return Store.act('SupplierMaterial/Update', { method: 'PUT', form: Object.assign({ Id: r.Id }, f), tables: ['SupplierMaterial'] }).then(done);
          return Store.act('SupplierMaterial/Update', { method: 'PUT', form: Object.assign({ Id: r.Id }, f), tables: ['SupplierMaterial'] }).then(done);
        };
        const si = g('#spSaveInfo'); if (si) si.onclick = () => { const f = form(); Object.assign(f, { UnitPrice: r.UnitPrice, PurchaseUomId: r.PurchaseUomId, EffectiveFrom: day(r.EffectiveFrom) }); Store.act('SupplierMaterial/Update', { method: 'PUT', form: Object.assign({ Id: r.Id }, f), tables: ['SupplierMaterial'] }).then(done); };
      } });
  }
  APP.priceForm = priceForm;
  // ---------- SCB-3.3 (D-161 f): Báo giá tháng – so với tháng trước, chốt / mở khóa (chốt rồi thì giá trong tháng không sửa được). ----------
  const CHG = { UP: ['Tăng', 'red'], DOWN: ['Giảm', 'green'], SAME: ['Giữ giá', 'gray'], NEW: ['Mới', 'blue'], MISSING: ['Chưa báo giá', 'orange'] };
  function quoteMonth(month) {
    const ym = v => String(v || '').slice(0, 7), addM = (v, k) => { const [y, m] = ym(v).split('-').map(Number); const d = new Date(y, m - 1 + k, 1); return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-01'; };
    let cur = month || null, flt = '';
    UI.modal({
      title: 'Báo giá tháng', size: 'lg', body: '<div id="qmBody" class="muted">Đang tải…</div>', foot: '<button class="btn" data-close>Đóng</button><span id="qmAct"></span>',
      onMount: (m, close) => {
        const b = m.querySelector('#qmBody'), act = m.querySelector('#qmAct');
        const load = () => Store.query('SupplierMaterial/GetQuoteMonth', cur ? { Month: cur } : {}).then(x => {
          if (!m.isConnected) return;
          if (!x.ok) { b.innerHTML = `<div class="notice gap">${esc(x.message || 'Không tải được')}</div>`; return; }
          const d = x.data || {}; cur = String(d.month || '').slice(0, 10);
          const rows = (d.listRow || []).filter(r => !flt || r.change === flt);
          const chip = (k, n) => `<button class="chip ${flt === k ? 'active' : ''}" data-qf="${k}">${k ? esc(CHG[k][0]) : 'Tất cả'} · ${U.num(n || 0)}</button>`;
          b.innerHTML = `<div class="row-flex mb" style="flex-wrap:wrap"><button class="btn sm" data-qm="-1" aria-label="Tháng trước">◀</button><b>${esc(d.label || '')}</b><button class="btn sm" data-qm="1" aria-label="Tháng sau">▶</button>
              ${d.locked ? `<span class="badge green">Đã chốt${d.lockedAt ? ' ' + esc(U.date(String(d.lockedAt).slice(0, 10))) : ''}${d.lockedByName ? ' · ' + esc(d.lockedByName) : ''}</span>` : '<span class="badge orange">Chưa chốt</span>'}</div>
            <div class="small muted mb">So giá áp dụng ngày đầu tháng với tháng trước (giá quy về đơn vị kho). Nhắc nhà cung cấp gửi báo giá từ ngày ${U.num(d.reminderDay || 0)} tháng trước; chốt xong thì giá trong tháng không sửa được (cần mở khóa, có lý do).${d.lockNote ? '<br>Ghi chú: ' + esc(d.lockNote) : ''}</div>
            <div class="row-flex mb" style="flex-wrap:wrap">${chip('', d.total)}${chip('UP', d.up)}${chip('DOWN', d.down)}${chip('SAME', d.same)}${chip('NEW', d.new)}${chip('MISSING', d.missing)}</div>
            <div class="table-wrap" style="max-height:52vh"><table class="table" style="font-size:13px"><thead><tr><th>Nguyên liệu · nhà cung cấp</th><th class="num">Tháng trước</th><th class="num">Tháng này</th><th>Thay đổi</th></tr></thead><tbody>
            ${rows.map(r => `<tr><td style="white-space:normal;min-width:180px"><b>${esc(r.ingredientName || '')}</b> <span class="muted small">${esc(r.unitName || '')}</span><div class="small muted">${esc(r.supplierName || '')}</div></td><td class="num">${r.prevPrice != null ? U.num(Math.round(r.prevPrice)) : '–'}</td><td class="num">${r.price != null ? '<b>' + U.num(Math.round(r.price)) + '</b>' : '–'}</td><td>${CHG[r.change] ? `<span class="badge ${CHG[r.change][1]}">${CHG[r.change][0]}</span>` : ''}${r.changePct != null && r.changePct !== 0 ? ` <b>${r.changePct > 0 ? '+' : ''}${U.num(r.changePct, 1)} %</b>` : ''}</td></tr>`).join('') || '<tr><td colspan="4" class="empty">Không có dòng</td></tr>'}
            </tbody></table></div>`;
          act.innerHTML = !can('edit') ? '' : d.locked ? '<button class="btn" id="qmUn">Mở khóa</button>' : `<button class="btn primary" id="qmLock" ${d.total ? '' : 'disabled'}>Chốt báo giá ${esc(d.label || '')}</button>`;
          b.querySelectorAll('[data-qf]').forEach(c => c.onclick = () => { flt = c.dataset.qf; load(); });
          b.querySelectorAll('[data-qm]').forEach(c => c.onclick = () => { cur = addM(cur, +c.dataset.qm); flt = ''; load(); });
          const lk = act.querySelector('#qmLock'), un = act.querySelector('#qmUn');
          if (lk) lk.onclick = () => UI.confirm(`Chốt báo giá ${esc(d.label || '')}? ${d.missing ? `<b>${d.missing} dòng chưa báo giá</b> (dùng giá cũ). ` : ''}Sau khi chốt, giá trong tháng không sửa được.`,
            note => Store.act('SupplierMaterial/LockQuoteMonth', { form: { Month: cur, Note: note || '' }, tables: ['SupplierMaterial'] }).then(y => { if (y.ok) { UI.toast(esc((y.res && y.res.responseMessage) || 'Đã chốt'), 'ok'); load(); } }), { ok: 'Chốt', input: 'Ghi chú' });
          if (un) un.onclick = () => UI.confirm(`Mở khóa báo giá ${esc(d.label || '')} để sửa giá trong tháng?`,
            note => Store.act('SupplierMaterial/UnlockQuoteMonth', { form: { Month: cur, Note: note }, tables: ['SupplierMaterial'] }).then(y => { if (y.ok) { UI.toast(esc((y.res && y.res.responseMessage) || 'Đã mở khóa'), 'ok'); load(); } }), { ok: 'Mở khóa', input: 'Lý do', required: true, danger: true });
        });
        load();
      },
    });
  }
  APP.quoteMonth = quoteMonth;

  const baseForm = UI.form;
  UI.form = (t, row, opt) => (t === 'SupplierMaterial' && Store.isLive ? priceForm(row, opt || {}) : baseForm(t, row, opt));

  // ---------- C. PM-2 (D-183): BỎ màn "Bảng giá nhà cung cấp" (ma trận) – chức năng chuyển về trang Nhà cung cấp / Nguyên liệu; mã quyền
  // scm-supplier-material giữ (MenuTabs: tab của Nhà cung cấp, không lên menu). Các hàm dưới dùng chung cho danh sách + trang chi tiết NCC / Nguyên liệu. ----------
  const FLAGS = [['NO_PRICE', 'Chưa có giá'], ['NO_PREFERRED', 'Chưa có NCC ưu tiên'], ['EXPIRING', 'Giá sắp hết hạn'], ['PRICE_UP', 'Tăng giá ≥ 10%'], ['PREFERRED_NOT_CHEAPEST', 'NCC ưu tiên không còn rẻ nhất'], ['NO_CONVERSION', 'Chưa quy đổi đơn vị']];
  const FLAG_TONE = { NO_PRICE: 'red', NO_PREFERRED: 'orange', EXPIRING: 'orange', PRICE_UP: 'red', PREFERRED_NOT_CHEAPEST: 'orange', NO_CONVERSION: 'red' };
  APP.PRICE_FLAGS = FLAGS;
  APP.priceFlagTag = k => { const f = FLAGS.find(x => x[0] === k); return f ? UI.tag(f[1] === 'Tăng giá ≥ 10%' ? 'Tăng giá ≥ ' + pct() + '%' : f[1], FLAG_TONE[k] || 'orange') : ''; };
  APP.priceCan = can;
  // Ma trận giá hôm nay (SupplierMaterial/GetMatrix) – dùng lại 20 giây giữa các màn; lưu giá xong gọi APP.priceMatrix(true).
  const pmx = { at: 0, p: null, day: '' };
  APP.priceMatrix = force => {
    const d = Store.ctx.date;
    if (force || !pmx.p || pmx.day !== d || Date.now() - pmx.at > 20000) { pmx.at = Date.now(); pmx.day = d; pmx.p = Store.query('SupplierMaterial/GetMatrix', { Date: d }).then(x => (x.ok && x.data ? x.data : null)); }
    return pmx.p;
  };
  const changed = done => () => { APP.priceMatrix(true); if (done) done(); else APP.refresh(); };
  APP.priceChanged = changed;
  // Mở form giá theo Id dòng giá (form có sẵn UI-6.19).
  APP.priceOpen = (id, done) => Store.query('SupplierMaterial/GetById', { id }).then(x => { if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được dòng giá'), 'err'); const row = {}; Object.keys(x.data).forEach(k2 => { row[k2.charAt(0).toUpperCase() + k2.slice(1)] = x.data[k2]; }); priceForm(row, { onSave: changed(done) }); });
  APP.priceNew = (defaults, done) => priceForm(null, { defaults: defaults || {}, onSave: changed(done) });
  // Đặt NCC ưu tiên cho 1 dòng giá (bỏ ưu tiên NCC khác của cùng nguyên liệu – máy chủ).
  APP.pricePref = (id, done) => Store.query('SupplierMaterial/GetById', { id }).then(x => { const o = x.data || {}; UI.confirm('Đặt NCC này là <b>ưu tiên</b> cho nguyên liệu? NCC ưu tiên hiện tại (nếu có) sẽ bị bỏ ưu tiên.', () => Store.act('SupplierMaterial/Update', { method: 'PUT', form: { Id: o.id, SupplierId: o.supplierId, IngredientId: o.ingredientId, UnitPrice: o.unitPrice, PurchaseUomId: o.purchaseUomId, EffectiveFrom: day(o.effectiveFrom), EffectiveTo: day(o.effectiveTo) || null, MinimumOrderQuantity: o.minimumOrderQuantity, LeadTimeDays: o.leadTimeDays, DeliveryFrequency: o.deliveryFrequency, SupplierMaterialCode: o.supplierMaterialCode, QualityRequirement: o.qualityRequirement, IsPreferred: true, Status: o.status || 'Active' }, tables: ['SupplierMaterial'] }).then(y => { if (y.ok) { UI.toast(esc((y.res && y.res.responseMessage) || 'Đã đặt ưu tiên'), 'ok'); changed(done)(); } }), { ok: 'Đặt ưu tiên' }); });
  // Gia hạn hàng loạt các dòng giá (SupplierMaterial/ExtendMany).
  APP.priceExtend = (ids, done) => UI.modal({ title: 'Gia hạn giá', sub: U.num(ids.length) + ' dòng giá đã chọn', size: 'sm', body: `<div class="field"><label>Ngày kết thúc mới</label><input type="date" class="input" id="exTo"><div class="small muted">Để trống = bỏ ngày kết thúc (áp dụng đến khi có giá mới).</div></div>`,
    foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="exOk">Gia hạn</button>',
    onMount: (m, close) => m.querySelector('#exOk').onclick = () => Store.act('SupplierMaterial/ExtendMany', { json: { listId: ids, effectiveTo: m.querySelector('#exTo').value || null }, tables: ['SupplierMaterial'] }).then(x => { if (!x.ok) return; close(); UI.toast(esc((x.res && x.res.responseMessage) || 'Đã gia hạn'), 'ok'); changed(done)(); }) });
  // UI-6.51 (D-137 g): tỷ lệ chia đơn nhiều NCC của 1 nguyên liệu – row = dòng ma trận (listCell), sups = listSupplier. Tổng = 100; trống hết = chọn 1 NCC.
  APP.priceAlloc = (r, sups, done) => {
    const nm = id => (sups.find(s => s.supplierId === id) || {}).supplierName || '';
    const ot = id => { const s = sups.find(x => x.supplierId === id) || {}; return nil(s.onTimePct) ? 'chưa có lịch sử giao' : U.num(s.onTimePct, 0) + '% đúng hẹn 90 ngày'; };
    UI.modal({
      title: 'Chia tỷ lệ NCC – ' + esc(r.ingredientName || ''), size: 'sm',
      sub: 'Mỗi lần đặt chia số lượng theo tỷ lệ, bù lệch lũy kế tháng (tối đa ±15 điểm); phần dưới mức tối thiểu dồn NCC khác. Để trống tất cả = chọn 1 NCC theo quy tắc gợi ý.',
      body: r.listCell.map(c => `<div class="field"><label>${esc(nm(c.supplierId))} <span class="small muted">· ${c.noConversion ? 'chưa quy đổi' : U.money(c.pricePerBase)} · ${esc(ot(c.supplierId))}</span></label><input class="input" type="number" min="0" max="100" step="5" data-al="${esc(c.priceId)}" value="${nil(c.allocationPct) ? '' : U.num(c.allocationPct, 0)}" placeholder="không chia"></div>`).join('') + '<div class="small" id="alSum"></div>',
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="alSave">Lưu</button>',
      onMount: (m, cl) => {
        const sum = () => { let t = 0; m.querySelectorAll('[data-al]').forEach(i => { t += Number(i.value) || 0; }); const box = m.querySelector('#alSum'); box.innerHTML = t === 0 ? '<span class="muted">Không chia – chọn 1 NCC</span>' : t === 100 ? '<span class="up">Tổng 100% ✓</span>' : `<span class="bad">Tổng ${U.num(t, 2)}% – phải bằng 100%</span>`; return t; };
        m.querySelectorAll('[data-al]').forEach(i => i.oninput = sum); sum();
        m.querySelector('#alSave').onclick = () => {
          const t = sum(); if (t !== 0 && t !== 100) return UI.toast('Tổng tỷ lệ chia phải bằng 100%', 'warn');
          const pc = {}; m.querySelectorAll('[data-al]').forEach(i => { pc[i.dataset.al] = i.value === '' ? null : Number(i.value); });
          Store.act('SupplierMaterial/SaveAllocation', { json: { ingredientId: r.ingredientId, pct: pc }, tables: ['SupplierMaterial'] }).then(x => { if (x.ok) { cl(); UI.toast(esc((x.res && x.res.responseMessage) || 'Đã lưu'), 'ok'); changed(done)(); } });
        };
      },
    });
  };
  // Xuất bảng giá nguyên liệu × NCC (giá quy về ĐVT kho, hôm nay) – nút Xuất ở danh sách Nhà cung cấp.
  APP.priceExportCsv = () => APP.priceMatrix().then(d => {
    if (!d) return UI.toast('Không tải được bảng giá', 'err');
    const rows = d.listRow.map(r => { const o = { nl: r.ingredientName, nhom: r.categoryName || '', dv: r.baseUnitName || '' }; d.listSupplier.forEach(s => { const c = r.listCell.find(x => x.supplierId === s.supplierId); o[s.supplierId] = c && !nil(c.pricePerBase) ? c.pricePerBase : ''; }); return o; });
    U.csv(rows, [{ k: 'nl', label: 'Nguyên liệu' }, { k: 'nhom', label: 'Nhóm' }, { k: 'dv', label: 'ĐVT kho' }].concat(d.listSupplier.map(s => ({ k: s.supplierId, label: s.supplierName }))).map(c => Object.assign(c, { col: c.k, text: r => r[c.k] })), 'BangGiaNCC_' + Store.ctx.date.replace(/-/g, '') + '.csv');
  });
  // Nhập báo giá Excel theo NCC (xem trước → áp dụng). supplier = { id, name } → khóa sẵn NCC (trang NCC).
  APP.quoteImport = (supplier, done) => {
    UI.modal({ title: 'Nhập báo giá Excel' + (supplier ? ' – ' + esc(supplier.name || '') : ' theo nhà cung cấp'), size: 'lg', body: `${supplier ? '' : '<div class="field"><label>Nhà cung cấp <span class="req">*</span></label><input class="input" id="qiSup" placeholder="Gõ tên / mã NCC"></div>'}<div class="row-flex mt"><button class="btn sm" id="qiTpl" ${supplier ? '' : 'disabled'}>${I('down')} Tải mẫu báo giá của NCC</button><button class="btn sm" id="qiUp" ${supplier ? '' : 'disabled'}>${I('file')} Tải báo giá lên</button><input type="file" id="qiFile" accept=".xlsx" hidden></div><div id="qiOut" class="mt"></div>`,
      foot: '<button class="btn" data-close>Đóng</button><button class="btn primary hide" id="qiApply">Áp dụng</button>',
      onMount: (m, close) => {
        let sup = supplier ? supplier.id : null, file = null; const g2 = q => m.querySelector(q);
        if (!supplier) searchBox(g2('#qiSup'), 'Supplier/GetAll', s => (s.name || '') + ' · ' + (s.code || ''), s => { sup = s.id; g2('#qiTpl').disabled = false; g2('#qiUp').disabled = false; });
        g2('#qiTpl').onclick = () => Store.download('SupplierMaterial/GetQuoteTemplate', { supplierId: sup });
        g2('#qiUp').onclick = () => g2('#qiFile').click();
        const send = apply => { const fd = new FormData(); fd.append('supplierId', sup); fd.append('apply', apply ? 'true' : 'false'); fd.append('file', file); return Store.act('SupplierMaterial/ImportQuote', { json: fd, tables: apply ? ['SupplierMaterial'] : [], quiet: !apply }); };
        g2('#qiFile').onchange = () => { file = g2('#qiFile').files[0]; g2('#qiFile').value = ''; if (!file) return; send(false).then(x => {
          if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không đọc được tệp'), 'err');
          const d = x.data, T = { UP: ['Tăng', 'red'], DOWN: ['Giảm', 'green'], NEW: ['Mới', 'blue'], SAME: ['Không đổi', 'gray'], ERROR: ['Lỗi', 'red'] };
          g2('#qiOut').innerHTML = `<div class="mb">Tăng ${d.up} · Giảm ${d.down} · Mới ${d.new} · Lỗi ${d.error}</div><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Nguyên liệu</th><th class="num">Giá hiện hành</th><th class="num">Giá mới</th><th>Đơn vị</th><th>Từ ngày</th><th></th></tr></thead><tbody>${d.listLine.map(l => `<tr><td>${esc(l.ingredientName || l.ingredientCode || '')}</td><td class="num">${nil(l.currentPrice) ? '–' : U.money(l.currentPrice)}</td><td class="num">${nil(l.newPrice) ? esc(l.text || '') : U.money(l.newPrice)}</td><td>${esc(l.unitName || '')}</td><td>${l.effectiveFrom ? U.date(l.effectiveFrom) : ''}</td><td>${UI.tag(T[l.status][0], T[l.status][1])} <span class="small bad">${esc(l.message || '')}</span></td></tr>`).join('')}</tbody></table></div>`;
          g2('#qiApply').classList.toggle('hide', !(d.up + d.down + d.new));
        }); };
        g2('#qiApply').onclick = () => send(true).then(x => { if (!x.ok) return; close(); UI.toast(esc((x.res && x.res.responseMessage) || 'Đã áp dụng'), 'ok'); changed(done)(); });
      } });
  };
  APP.quoteTemplate = supId => Store.download('SupplierMaterial/GetQuoteTemplate', { supplierId: supId });
  // Trạng thái chốt báo giá tháng này (nhãn trên nút "Báo giá tháng" ở danh sách NCC).
  APP.quoteMonthState = () => Store.query('SupplierMaterial/GetQuoteMonth', {}).then(x => (x.ok && x.data ? x.data : null));

  // Đường dẫn cũ #/scm-supplier-material (job / tin nhắn / dấu trang) → danh sách Nhà cung cấp; ?tab=month mở hộp Báo giá tháng.
  const base0 = APP.SCREENS['scm-supplier-material'];
  APP.register('scm-supplier-material', (el, f, p) => {
    if (!Store.isLive) return base0 ? base0(el, f, p) : APP.genericList(el, f);
    location.replace(APP.href('scm-supplier') + (p && p.tab === 'month' ? '?tab=month' : '')); // thay lịch sử – nút Quay lại không bị kẹt
  });
})();

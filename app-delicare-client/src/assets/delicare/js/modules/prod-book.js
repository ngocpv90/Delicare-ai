/* SX-1.3 (D-191 – mockup docs/frontend-handoff/assets/san-xuat › Sổ sản xuất): Sản xuất › Sổ sản xuất (#/prod-book) – tra cứu, thay tab Sản lượng của Mẻ nấu + màn Hao hụt.
 * 4 tab: Mẻ (lõi đầu → cuối, suất ra, kết quả) · Sản lượng (món × ngày: kế hoạch / thực ra / chênh / dư giao kho bảo quản) · Hao hụt suất · Lệnh SX.
 * Thanh công cụ: tìm · kỳ (7 ngày / 30 ngày / Tháng này / Khoảng…) · Ca. Đầu trang: + Ghi hao hụt (tổ bếp – quyền Sửa Mẻ nấu) · Xuất Excel (4 sheet).
 * Bấm dòng → trang chi tiết mẻ / lệnh (‹ n / N ›, tab Nguyên liệu & xuất kho – giữ UI-6.56).
 * API: ProductionBatch/GetBook (From, To ≤ 62 ngày, ShiftId) · ExportBook · RecordWaste.
 * MENU-6 (D-201 h): + tab Chia suất (tra cứu lệnh chia suất theo mẻ – hỏng / thiếu + lý do; chuyển từ Sổ giao hàng) – PackingOrder/GetList (FromDate, ToDate).
 *   Tab hiện theo quyền Chia suất & đóng gói / Sổ giao hàng; vai không có quyền Sổ sản xuất mở bằng link (chip "n hỏng / thiếu ›") chỉ thấy tab này. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'prod-book';
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'SX', grp: 'Sản xuất', fn: 'Sổ sản xuất', id: ID, name: 'Sổ sản xuất', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  const st = { tab: 'batch', period: '7', from: null, to: null, shift: '', data: null, key: '', pack: null, kf: null };
  const TABS = [['batch', 'Mẻ'], ['out', 'Sản lượng'], ['waste', 'Hao hụt suất'], ['order', 'Lệnh SX'], ['chia-suat', 'Chia suất']];
  const full = () => { const p = Store.perm(ID); return p.access !== false && !p.tabsOnly; };
  const canPack = () => Store.perm('log-packing-order').access !== false || Store.perm('log-execution').access !== false;
  const visTabs = () => TABS.filter(([k]) => (k === 'chia-suat' ? canPack() : full()));
  const WASTE = [['SPOILAGE', 'Hư hỏng'], ['PREP_LOSS', 'Hao hụt sơ chế'], ['PACKING_DAMAGE', 'Hỏng khi đóng gói']];
  const today = () => U.iso(new Date()).slice(0, 10);
  const dd = v => { const s = U.day(v); return s ? s.slice(8, 10) + '/' + s.slice(5, 7) : ''; };
  const hm = v => (v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '');

  function range() {
    const t = today();
    if (st.period === 'custom' && st.from && st.to) return [st.from, st.to];
    if (st.period === '30') return [U.addDays(t, -29), t];
    if (st.period === 'month') return [t.slice(0, 8) + '01', t];
    return [U.addDays(t, -6), t];
  }

  function load(el, f) {
    const [from, to] = range(), key = from + '|' + to + '|' + st.shift;
    if (st.key === key && st.data) return draw(el, f);
    st.key = key; st.data = null; st.pack = null; const seq = st.seq = (st.seq || 0) + 1;   // lượt tải sau thay lượt trước (mở link lúc trang vừa tải – màn dựng 2 lần)
    const body = el.querySelector('#pbBody'); if (body) body.innerHTML = '<div class="muted small" style="padding:16px">Đang tải…</div>';
    const empty = { listBatch: [], listOutput: [], listWaste: [], listOrder: [], listShift: [] };
    Promise.all([
      full() ? Store.query('ProductionBatch/GetBook', { From: from, To: to, ShiftId: st.shift || null }) : Promise.resolve({ ok: true, data: empty }),
      canPack() ? Store.query('PackingOrder/GetList', { FromDate: from, ToDate: to }) : Promise.resolve({ ok: true, list: [] }),
    ]).then(([x, pk]) => {
      if (st.key !== key || st.seq !== seq || !el.isConnected) return;
      if (!x.ok || !x.data) { const b = el.querySelector('#pbBody'); if (b) b.innerHTML = `<div class="muted" style="padding:16px">${esc(x.message || 'Không tải được sổ sản xuất')}</div>`; return; }
      st.pack = pk.ok ? packRows(pk.list || (pk.data && pk.data.listData) || []) : [];
      st.packErr = pk.ok ? '' : (pk.message || 'Không tải được lệnh chia suất');
      st.data = x.data; draw(el, f);
    });
  }

  const coreTxt = b => b.firstCoreC == null ? '<span class="muted">–</span>' : b.firstCoreC === b.lastCoreC ? `${U.num(b.lastCoreC, 1)} °C` : `${U.num(b.firstCoreC, 1)} → ${U.num(b.lastCoreC, 1)} °C`;
  const BTAG = { Passed: 'green', Packed: 'green', QCPending: 'orange', Failed: 'red', Cooking: 'blue', Planned: 'gray' };
  const OTAG = { Completed: 'green', Closed: 'green', InProgress: 'blue', Released: 'blue', Planned: 'gray' };

  function draw(el, f) {
    const d = st.data, body = el.querySelector('#pbBody'); if (!body || !d) return;
    const tabsEl = el.querySelector('#pbTabs');
    const n = { batch: d.listBatch.length, out: d.listOutput.length, waste: d.listWaste.length, order: d.listOrder.length, 'chia-suat': (st.pack || []).length };
    const vis = visTabs(); if (!vis.some(t => t[0] === st.tab)) st.tab = (vis[0] || TABS[0])[0];
    tabsEl.innerHTML = vis.map(([k, l]) => `<button type="button" class="tab ${st.tab === k ? 'active' : ''}" data-dltab="${k}">${l}<span class="dl-c">${U.num(n[k])}</span></button>`).join('');
    tabsEl.querySelectorAll('[data-dltab]').forEach(b => b.onclick = () => { st.tab = b.dataset.dltab; draw(el, f); });
    const [from, to] = range();
    const pre = `<select class="input kt-sel" id="pbPeriod" aria-label="Kỳ" style="height:36px;width:auto">${[['7', '7 ngày'], ['30', '30 ngày'], ['month', 'Tháng này'], ['custom', 'Khoảng…']].map(([v, l]) => `<option value="${v}"${st.period === v ? ' selected' : ''}>${l}</option>`).join('')}</select>`
      + (st.period === 'custom' ? `<input type="date" class="input" id="pbFrom" value="${esc(from)}" style="width:150px" aria-label="Từ ngày"><input type="date" class="input" id="pbTo" value="${esc(to)}" style="width:150px" aria-label="Đến ngày">` : `<span class="small muted">${dd(from)} – ${dd(to)}</span>`)
      + `<select class="input" id="pbShift" aria-label="Ca" style="height:36px;width:auto"><option value="">Mọi ca</option>${(d.listShift || []).map(s => `<option value="${esc(s.shiftId)}"${s.shiftId === st.shift ? ' selected' : ''}>${esc(s.shiftName || '')}</option>`).join('')}</select>`;
    const after = root => {
      const pp = root.querySelector('#pbPeriod'); if (pp) pp.onchange = () => { st.period = pp.value; if (st.period === 'custom') { const r = range(); st.from = st.from || r[0]; st.to = st.to || r[1]; } load(el, f); };
      const fr = root.querySelector('#pbFrom'), tt = root.querySelector('#pbTo');
      if (fr) fr.onchange = () => { st.from = fr.value; load(el, f); };
      if (tt) tt.onchange = () => { st.to = tt.value; load(el, f); };
      const sh = root.querySelector('#pbShift'); if (sh) sh.onchange = () => { st.shift = sh.value; load(el, f); };
    };
    const cfg = { tab: st.tab, list2: { pre } };
    if (st.tab === 'chia-suat') {
      if (st.packErr) { body.innerHTML = `<div class="muted" style="padding:16px">${esc(st.packErr)}</div>`; }
      else {
        const rows = st.pack, shifts = [...new Set(rows.map(r => r.o.shiftName || 'Chưa có ca'))];
        const t = UI.table(body, { rows, navKey: ID + '-pack', after,
          cols: [
            { k: 'day', label: 'Ngày', render: r => dd(r.day), sortv: r => r.day },
            { k: 'ca', label: 'Ca', render: r => esc(r.o.shiftName || '–'), text: r => r.o.shiftName || '' },
            { k: 'kh', label: 'Điểm giao', render: r => `<b>${esc(r.o.customerName || '')}</b><div class="small muted">${esc(r.o.locationName || '')}${r.o.orderNumber ? ' · ' + esc(r.o.orderNumber) : ''}</div>`, text: r => [r.o.customerName, r.o.locationName, r.o.orderNumber].join(' ') },
            { k: 'dish', label: 'Món', render: r => esc(r.o.dishName || ''), text: r => r.o.dishName || '' },
            { k: 'qty', label: 'Phần', num: true, render: r => U.num(r.po.plannedQty || 0, 2), sortv: r => r.po.plannedQty || 0 },
            { k: 'dmg', label: 'Hỏng / thiếu', num: true, render: r => (r.dmg ? `<span class="bad">${U.num(r.dmg, 2)}</span>` : '–'), sortv: r => r.dmg },
            { k: 'why', label: 'Lý do', render: r => esc(r.why || ''), text: r => r.why || '' },
            { k: 'batch', label: 'Mẻ', render: r => esc(r.o.batchNumber || ''), text: r => r.o.batchNumber || '' },
            { k: 'st', label: 'Trạng thái', render: r => UI.tag(r.o.statusName || '', r.po.status === 'Packed' ? 'green' : r.po.status === 'Cancelled' ? '' : 'orange'), text: r => r.o.statusName || '' },
          ],
          list2: Object.assign({ item: 'lệnh chia suất', unit: 'lệnh', placeholder: 'Tìm khách, điểm giao, món, mẻ',
            filters: [{ k: 'ca', label: 'Ca', get: r => r.o.shiftName || 'Chưa có ca', order: shifts }, { k: 'dm', label: 'Hỏng / thiếu', get: r => (r.dmg ? 'Có hỏng / thiếu' : 'Không') }, { k: 'st', label: 'Trạng thái', get: r => r.o.statusName || '' }] }, cfg.list2) });
        if (st.kf === 'dmg' && t && t.setMulti) { st.kf = null; t.setMulti('dm', ['Có hỏng / thiếu']); }
      }
    } else if (st.tab === 'batch') {
      const rows = d.listBatch.map(b => Object.assign({ Id: b.id }, b));
      UI.table(body, { rows, navKey: 'prod-batch-detail', onRow: id => APP.go('prod-batch-detail?id=' + encodeURIComponent(id)), after,
        cols: [
          { k: 'productionDate', label: 'Ngày', render: b => dd(b.productionDate), sortv: b => U.day(b.productionDate) },
          { k: 'batchNumber', label: 'Mẻ', render: b => `<b>${esc(b.batchNumber || '')}</b>` },
          { k: 'dishName', label: 'Món', render: b => esc(b.dishName || '') },
          { k: 'shiftName', label: 'Ca', render: b => esc(b.shiftName || '') },
          { k: 'lastCoreC', label: 'Lõi', render: coreTxt, sortv: b => b.lastCoreC ?? -1 },
          { k: 'actualQuantity', label: 'Suất ra', num: true, render: b => b.actualQuantity == null ? '<span class="muted">–</span>' : U.num(b.actualQuantity) },
          { k: 'statusName', label: 'Trạng thái', render: b => UI.tag(b.statusName + (b.corrected ? ' (có khắc phục)' : ''), BTAG[b.status] || 'gray'), text: b => b.statusName },
        ],
        list2: Object.assign({ item: 'mẻ', unit: 'mẻ', placeholder: 'Tìm món, mẻ…', filters: [{ k: 'st', label: 'Trạng thái', get: b => b.statusName || '' }] }, cfg.list2) });
    } else if (st.tab === 'out') {
      const rows = d.listOutput.map((o, i) => Object.assign({ Id: 'o' + i }, o));
      UI.table(body, { rows, navKey: ID + '-out', after,
        cols: [
          { k: 'productionDate', label: 'Ngày', render: o => dd(o.productionDate), sortv: o => U.day(o.productionDate) },
          { k: 'dishName', label: 'Món', render: o => `<b>${esc(o.dishName || '')}</b><div class="small muted">${U.num(o.batchDone)}/${U.num(o.batchCount)} mẻ xong</div>`, text: o => o.dishName || '' },
          { k: 'plannedQuantity', label: 'Kế hoạch', num: true, render: o => U.num(o.plannedQuantity) },
          { k: 'actualQuantity', label: 'Thực ra', num: true, render: o => U.num(o.actualQuantity) },
          { k: 'diff', label: 'Chênh', num: true, render: o => { const v = o.actualQuantity - o.plannedQuantity; return o.batchDone ? `<span class="${v < 0 ? 'bad' : ''}">${v > 0 ? '+' : ''}${U.num(v)}</span>` : '<span class="muted">–</span>'; }, sortv: o => o.actualQuantity - o.plannedQuantity },
          { k: 'left', label: 'Dư giao kho bảo quản', render: o => [o.leftoverCookedKg ? U.num(o.leftoverCookedKg, 2) + ' kg thành phẩm' : '', o.leftoverReturnLines ? U.num(o.leftoverReturnLines) + ' nguyên liệu trả' : ''].filter(Boolean).join(' · ') || '<span class="muted">–</span>', sortv: o => o.leftoverCookedKg },
        ],
        list2: Object.assign({ item: 'dòng', unit: 'dòng', placeholder: 'Tìm món…' }, cfg.list2) });
    } else if (st.tab === 'waste') {
      const rows = d.listWaste.map(w => Object.assign({ Id: w.id }, w));
      UI.table(body, { rows, navKey: ID + '-waste', after, onRow: id => { const w = rows.find(z => z.Id === id); if (w && w.productionBatchId) APP.go('prod-batch-detail?id=' + encodeURIComponent(w.productionBatchId)); },
        cols: [
          { k: 'occurredAt', label: 'Lúc', render: w => `${hm(w.occurredAt)} ${dd(w.occurredAt)}`, sortv: w => w.occurredAt },
          { k: 'wasteTypeName', label: 'Loại', render: w => esc(w.wasteTypeName || '') },
          { k: 'dishName', label: 'Món', render: w => esc(w.dishName || '') },
          { k: 'batchNumber', label: 'Mẻ', render: w => esc(w.batchNumber || '') },
          { k: 'qty', label: 'Số suất / kg', num: true, render: w => [w.quantityMeals ? U.num(w.quantityMeals) + ' suất' : '', w.quantityKg ? U.num(w.quantityKg, 2) + ' kg' : ''].filter(Boolean).join(' · ') || '–', sortv: w => w.quantityMeals || 0 },
          { k: 'recordedByName', label: 'Người ghi', render: w => esc(w.recordedByName || '') + (w.reason ? `<div class="small muted">${esc(w.reason)}</div>` : '') },
        ],
        list2: Object.assign({ item: 'lần ghi', unit: 'lần ghi', placeholder: 'Tìm món, mẻ, lý do…', filters: [{ k: 'type', label: 'Loại', get: w => w.wasteTypeName || '' }], searchText: w => w.reason || '' }, cfg.list2) });
    } else {
      const rows = d.listOrder.map(o => Object.assign({ Id: o.id }, o));
      UI.table(body, { rows, navKey: 'prod-order-detail', onRow: id => APP.go('prod-order-detail?id=' + encodeURIComponent(id)), after,
        cols: [
          { k: 'productionDate', label: 'Ngày', render: o => dd(o.productionDate), sortv: o => U.day(o.productionDate) },
          { k: 'productionOrderNumber', label: 'Lệnh', render: o => `<b>${esc(o.productionOrderNumber || '')}</b>` },
          { k: 'dishName', label: 'Món', render: o => esc(o.dishName || '') },
          { k: 'shiftName', label: 'Ca', render: o => esc(o.shiftName || '') },
          { k: 'plannedQuantity', label: 'Suất', num: true, render: o => U.num(o.plannedQuantity) },
          { k: 'statusName', label: 'Trạng thái', render: o => UI.tag(o.statusName || '', OTAG[o.status] || 'gray'), text: o => o.statusName },
        ],
        list2: Object.assign({ item: 'lệnh', unit: 'lệnh', placeholder: 'Tìm lệnh, món…', filters: [{ k: 'st', label: 'Trạng thái', get: o => o.statusName || '' }] }, cfg.list2) });
    }
    const foot = el.querySelector('#pbFoot');
    if (foot) foot.textContent = st.tab === 'chia-suat' ? 'Mỗi dòng = lệnh đóng gói của một mẻ cho một điểm giao (tự sinh theo mẻ). Hỏng / thiếu ghi khi chia – điểm vẫn đủ thực đơn, số thiếu sang Đối soát suất ăn.' : st.tab === 'waste' ? 'Hao hụt suất ghi khi nấu (Xong mẻ), khi chia suất / đóng gói và khi QC loại. Bấm dòng → trang chi tiết mẻ.' : st.tab === 'out' ? 'Thực ra = suất ra của mẻ đã xong. Dư giao kho bảo quản = bếp đã khai ở Bếp hôm nay › Giao dư.' : 'Bấm dòng → trang chi tiết (‹ n / N ›, tab Nguyên liệu & xuất kho).';
  }

  // Lệnh chia suất (PackingOrder/GetList) → dòng bảng: hỏng / thiếu = tổng số loại ở kết quả đóng gói, lý do = ghi chú kết quả.
  function packRows(list) {
    return list.map(o => { const po = o.packingOrder || {}, rs = o.listResult || []; return { Id: po.id, day: U.day(po.packingDate), o, po, dmg: rs.reduce((a, z) => a + (z.rejectedQuantity || 0), 0), why: rs.map(z => z.note).filter(Boolean).join('; ') }; });
  }

  // + Ghi hao hụt: chọn mẻ trong kỳ (mới nhất trước) · loại · số suất · lý do → ProductionBatch/RecordWaste.
  function wasteBox(el, f) {
    const list = ((st.data && st.data.listBatch) || []).filter(b => b.status !== 'Planned');
    if (!list.length) return UI.toast('Kỳ đang xem chưa có mẻ đã nấu để ghi hao hụt', 'warn');
    UI.modal({ title: 'Ghi hao hụt suất', size: 'sm',
      body: `<div class="field"><label>Mẻ <span class="req">*</span></label><select class="input" id="pwB">${list.slice(0, 200).map(b => `<option value="${esc(b.id)}">${dd(b.productionDate)} · ${esc(b.batchNumber || '')} · ${esc(b.dishName || '')}</option>`).join('')}</select></div>
        <div class="field mt"><label>Loại</label><div class="row-flex" style="gap:6px;flex-wrap:wrap">${WASTE.map(([c, l], i) => `<label class="chip"><input type="radio" name="pwT" value="${c}" ${i === 0 ? 'checked' : ''}> ${l}</label>`).join('')}</div></div>
        <div class="field mt"><label>Số suất <span class="req">*</span></label><input class="input" id="pwQ" inputmode="numeric"></div><div class="field mt"><label>Lý do</label><input class="input" id="pwR" maxlength="300"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="pwOk">Lưu</button>',
      onMount: (m, close) => m.querySelector('#pwOk').onclick = () => {
        const q = Number(String(m.querySelector('#pwQ').value).replace(',', '.'));
        if (!(q > 0)) return UI.toast('Nhập số suất hao hụt lớn hơn 0', 'warn');
        Store.act('ProductionBatch/RecordWaste', { form: { Id: m.querySelector('#pwB').value, WasteType: m.querySelector('[name=pwT]:checked').value, QuantityMeals: q, Reason: m.querySelector('#pwR').value.trim() }, tables: ['MealWasteRecord', 'ProductionBatche'] })
          .then(r => { if (!r.ok) return; UI.toast('Đã ghi hao hụt', 'ok'); close(); st.tab = 'waste'; st.key = ''; load(el, f); });
      } });
  }

  APP.register(ID, (el, f, p) => {
    f = f || FN[ID];
    if (p && TABS.some(t => t[0] === p.tab)) st.tab = p.tab;
    // MENU-6 (D-201 h): chip "n hỏng / thiếu ›" ở Chia suất & đóng gói → ?tab=chia-suat&dmg=1&date=<ngày> (xem đúng ngày, lọc dòng hỏng / thiếu).
    if (p && /^\d{4}-\d{2}-\d{2}$/.test(p.date || '')) { st.period = 'custom'; st.from = st.to = p.date; }
    if (p && p.dmg) st.kf = 'dmg';
    const canWaste = full() && Store.perm('prod-batch').edit === true, canExp = full() && Store.perm(ID).exp !== false;
    el.innerHTML = APP.header(f, (canWaste ? `<button class="btn" id="pbWaste">${I('plus')} Ghi hao hụt</button>` : '') + (canExp ? `<button class="btn" id="pbExp">${I('export')} Xuất Excel</button>` : ''), { noNote: true, noSub: true })
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" id="pbTabs"></div><div id="pbBody"><div class="muted small" style="padding:16px">Đang tải…</div></div></div><div class="small muted mt" id="pbFoot"></div>';
    const w = el.querySelector('#pbWaste'); if (w) w.onclick = () => wasteBox(el, f);
    const x = el.querySelector('#pbExp'); if (x) x.onclick = () => { const [from, to] = range(); Store.download('ProductionBatch/ExportBook', { From: from, To: to, ShiftId: st.shift || '' }).then(r => { if (r && r.ok) UI.toast('Đã tải file Excel sổ sản xuất', 'ok'); }); };
    st.key = ''; load(el, f);
  });

  // SX-1.4 (D-191): link cũ #/prod-batch, #/prod-waste chuyển hướng ở core/app.js (KHO_OLD) – mã quyền giữ, quyền FE gộp ở core/store.js perm().
})();

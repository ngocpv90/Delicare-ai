/* KHO-3.3 (D-182, mockup nhap-hang-so-che-kho bản 4): khuôn danh sách – tab Chờ nhận dư · Cấp cho mẻ · Đang giữ · Sắp hết hạn giữ; bỏ Chờ in tem, dải nút đi tới; Kiểm kê cuối ngày ở đầu trang.
 * SCB-2.2 / 2.3 (D-161 d, e; D-164 d, e, f, j – mockup docs/frontend-handoff/assets/quan-ly-kho tab ②): Quản lý Kho › Kho bảo quản hôm nay (#/scm-kstore)
 * – trang đầu Nhân viên kho bảo quản. Chuỗi 4 chặng Nhận dư · Cấp cho mẻ · Hạn giữ · Cuối ngày (số xong / tổng), "Việc cần làm bây giờ" (cùng hàm với Việc của tôi –
 * KitchenStore/GetToday.listNow), bảng Đang giữ (hạn giữ: quá hạn đỏ, sắp hết cam, nguyên bao theo hạn lô). Thao tác: Nhận dư theo ca (KitchenStore/ReceiveLeftover;
 * mẻ không nhập số = không có dư → KitchenStore/MarkNoLeftover), Cấp cho mẻ (KitchenStore/Supply – số gợi ý điền sẵn, thành phẩm quy đổi theo hệ số chín),
 * Đề xuất hủy (APP.disposalPropose), xác nhận hủy (APP.disposalList), Kiểm kê cuối ngày (StockCount/Create rồi mở màn Kiểm kê). Dùng APP.taskCard của kho-today.js. */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'scm-kstore', TABLES = ['InventoryBalance', 'InventoryTransaction', 'MaterialLot', 'MaterialIssue', 'MaterialIssueLine', 'StockCount'];
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'KHO', grp: 'Kho', fn: 'Việc kho bảo quản trong ngày', id: ID, name: 'Kho bảo quản hôm nay', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  const st = { tab: null, wh: null };
  const hm = v => (v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '');
  const dhm = v => (v ? `${hm(v)} ${U.date(v).slice(0, 5)}` : '');
  const parse = v => { let t = String(v == null ? '' : v).trim().replace(/\s/g, ''); if (!t) return null; t = t.includes(',') ? t.replace(/\./g, '').replace(',', '.') : t; const n = Number(t); return isFinite(n) ? n : null; };
  const KIND = { COOKED: 'Thành phẩm đã nấu', LEFTOVER: 'Nguyên liệu dư' };
  const HOLD = { OVERDUE: 'red', SOON: 'orange', LOT: 'gray', OK: 'green' };
  // KHO-2.5 (D-164 f): hàng nguyên bao chưa mở – giữ tại bếp (hạn gốc lô) hoặc trả về Kho (phiếu chuyển, Kho bấm "Nhận lại").
  // KHO-3.3 (D-182, mockup bản 4 #9): "chưa động tới" gồm cả hàng sơ chế bếp chưa dùng (giữ lô gốc) – trả về Kho bằng phiếu chuyển 2 bước.
  const UO = [['', 'Đã mở / đã dùng'], ['keep', 'Chưa động tới – giữ tại bếp'], ['back', 'Chưa động tới – trả về Kho']];

  if (!document.getElementById('ksStyle')) {
    const s = document.createElement('style'); s.id = 'ksStyle';
    s.textContent = `.ks-chain{grid-template-columns:repeat(4,minmax(0,1fr))}.ks-b{border:1px solid var(--line,#E8ECE5);border-radius:12px;padding:10px 14px;margin-bottom:10px;background:#fff}
.ks-b h4{margin:0 0 6px;font-size:15px}.ks-ln{display:flex;align-items:center;gap:10px;padding:8px 0;border-top:1px solid var(--line,#E8ECE5)}.ks-ln .w{flex:1;min-width:0}.ks-ln .w b{display:block;font-size:14px}
.ks-ln .w span{font-size:13px;color:#6b7a70}.ks-ln input.input{width:110px;min-height:40px;text-align:right}.ks-ck{display:inline-flex;align-items:center;gap:6px;font-size:13px;min-height:44px;cursor:pointer}.ks-ck input{width:20px;height:20px}
@media(max-width:820px){.ks-chain{grid-template-columns:repeat(2,minmax(0,1fr))}.ks-ln{flex-wrap:wrap}.ks-ln input.input{width:100%}}`;
    document.head.appendChild(s);
  }

  // ---------------------------------------------------------------- Nhận dư: một mẻ (nút "Cân và nhận" trên dòng) hoặc cả ca (nút "Nhận cả ca" – KBEP-1, KSTORE-E17-1)
  function receive(m, task, rerender, onlyBatchId) {
    const batches = (task.listBatch || []).filter(b => !b.done && (!onlyBatchId || b.productionBatchId === onlyBatchId));
    if (!batches.length) return UI.toast(onlyBatchId ? 'Mẻ này đã nhận dư xong' : 'Ca này đã nhận dư xong', 'ok');
    const one = !!onlyBatchId;
    const lines = [];
    const body = batches.map(b => `<div class="ks-b"><h4>${esc(b.dishName || '')} <span class="small muted">· mẻ ${esc(b.batchNumber || '')}${b.endTime ? ' · xong ' + hm(b.endTime) : ''}${b.declaredAt ? ' · bếp đã giao dư ' + hm(b.declaredAt) : ''}</span></h4>`
      + ((b.listLine || []).map(l => {
        const i = lines.push({ b, l }) - 1, cooked = l.kind === 'COOKED';
        return `<div class="ks-ln"><div class="w"><b>${esc(l.ingredientName || '')}</b><span>${cooked ? 'Thành phẩm dư · giữ tối đa ' + U.num(l.holdHours) + ' giờ'
          : `Kho đã xuất ${U.num(l.issuedQuantity, 3)} ${esc(l.unitName || '')}${l.sourceLotNumber ? ' · lô ' + esc(l.sourceLotNumber) : ''}`}${l.declaredQuantity != null ? ' · <b>bếp khai ' + U.num(l.declaredQuantity, 3) + ' ' + esc(l.unitName || 'kg') + (l.declaredUnopened ? ' nguyên bao' : '') + '</b> – cân lại rồi sửa nếu khác' : ''}</span>`
          + (cooked || !l.sourceLotId ? '' : `<div class="chips ks-uo" data-uo="${i}" data-v="${l.declaredUnopened ? 'keep' : ''}">${UO.map(([k, t]) => `<button type="button" class="chip ${k === (l.declaredUnopened ? 'keep' : '') ? 'active' : ''}" data-k="${k}">${t}</button>`).join('')}</div>`)
          + `</div><input class="input" data-q="${i}" inputmode="decimal" placeholder="${esc(l.unitName || 'kg')}" value="${l.declaredQuantity != null ? String(l.declaredQuantity).replace('.', ',') : ''}"></div>`;
      }).join('') || '<div class="small muted">Mẻ chưa có phiếu xuất đã ghi sổ.</div>') + '</div>').join('');
    UI.modal({
      title: one ? `Cân và nhận dư – mẻ ${esc(batches[0].batchNumber || '')}` : `Nhận dư cả ca – ${esc(task.shiftName || '')}`, size: 'lg',
      sub: 'Cân hàng bếp nộp lại. Hàng đã mở / thành phẩm: lô mới, hạn giữ ngắn. Hàng nguyên bao: giữ tại bếp (hạn gốc) hoặc trả về Kho (Kho bấm Nhận lại). Cái / hộp / hũ nhập số nguyên.'
        + (one ? ' Không nhập số nào = mẻ không có dư.' : ` Nhận cả ca: mẻ không nhập số nào (${U.num(batches.length)} mẻ trong ca) được ghi không có dư.`),
      body: (m.leftoverEnabled ? '' : '<div class="notice info mb">Chưa bật nhận thành phẩm dư – chỉ nhận nguyên liệu dư.</div>') + body,
      foot: '<button class="btn" data-close>Để sau</button><button class="btn primary" id="ksRcv">Nhận dư</button>',
      onMount: (mm, close) => { mm.querySelectorAll('.ks-uo').forEach(g => g.querySelectorAll('[data-k]').forEach(c => c.onclick = () => {
        g.dataset.v = c.dataset.k; g.querySelectorAll('[data-k]').forEach(z => z.classList.toggle('active', z === c));
      })); mm.querySelector('#ksRcv').onclick = () => {
        const list = [];
        for (let i = 0; i < lines.length; i++) {
          const v = parse(mm.querySelector(`[data-q="${i}"]`).value);
          if (v == null || v === 0) continue;
          if (v < 0) return UI.toast('Số lượng phải lớn hơn 0', 'warn');
          const { b, l } = lines[i], uo = mm.querySelector(`[data-uo="${i}"]`), k = uo ? uo.dataset.v : '';
          list.push({ productionBatchId: b.productionBatchId, ingredientId: l.ingredientId, kind: l.kind, quantity: v, unopened: !!k, returnToMain: k === 'back', sourceLotId: l.sourceLotId || null, unitId: l.unitId || null });
        }
        const none = batches.filter(b => !list.some(x => x.productionBatchId === b.productionBatchId)).map(b => b.productionBatchId);
        const markNone = () => none.length ? Store.act('KitchenStore/MarkNoLeftover', { json: { listProductionBatchId: none }, tables: TABLES, quiet: !!list.length }) : Promise.resolve({ ok: true });
        const go = () => (list.length ? Store.act('KitchenStore/ReceiveLeftover', { json: { warehouseId: m.warehouseId, listLine: list }, tables: TABLES }) : Promise.resolve({ ok: true }))
          .then(r => { if (!r.ok) return; return markNone().then(z => { if (!z.ok) return; close(); UI.toast(esc((r.res && r.res.responseMessage) || `Đã ghi không có dư cho ${none.length} mẻ`), 'ok'); rerender(); }); });
        if (!list.length) return UI.confirm(one ? `Ghi mẻ <b>${esc(batches[0].batchNumber || '')}</b> <b>không có dư</b>?` : `Ghi <b>không có dư</b> cho ${none.length} mẻ của ${esc(task.shiftName || 'ca')}?`, go, { title: 'Không có dư', ok: 'Ghi không có dư' });
        if (none.length) return UI.confirm(`${none.length} mẻ không nhập số sẽ được ghi <b>không có dư</b>: ${esc(batches.filter(b => none.includes(b.productionBatchId)).map(b => b.batchNumber).join(', '))}.`, go, { title: 'Nhận dư cả ca', ok: 'Đồng ý' });
        go();
      }; },
    });
  }

  // ---------------------------------------------------------------- Cấp cho mẻ
  function supply(m, task, rerender) {
    const rows = [];
    const body = (task.listLine || []).map(l => `<div class="ks-b"><h4>${esc(l.ingredientName || '')} <span class="small muted">· mẻ cần ${U.num(l.needQuantity, 3)} ${esc(l.unitName || '')}${l.materialIssueNumber ? ' · phiếu xuất ' + esc(l.materialIssueNumber) : ''}</span></h4>`
      + (l.listLot || []).map(x => {
        const i = rows.push({ l, x }) - 1, conv = x.ratio !== 1;
        return `<div class="ks-ln"><div class="w"><b>${esc(x.ingredientName || '')} · lô ${esc(x.lotNumber || '')}</b><span>Còn ${U.num(x.available, 3)} ${esc(x.unitName || '')}${x.expiryDate ? ' · hạn giữ ' + dhm(x.expiryDate) : ''}`
          + (conv ? ` · hệ số chín ${U.num(x.ratio, 2)}: 1 ${esc(x.unitName || 'kg')} thay ${U.num(1 / x.ratio, 2)} ${esc(l.unitName || 'kg')} sơ chế` : '') + `</span></div>`
          + `<input class="input" data-s="${i}" inputmode="decimal" value="${U.num(x.suggest, 3)}"></div>`;
      }).join('') + '</div>').join('');
    UI.modal({
      title: `Cấp cho mẻ ${esc(task.batchNumber || '')}`, size: 'lg',
      sub: `${esc(task.dishName || '')}${task.at ? ' · nấu ' + dhm(task.at) : ''} – dùng hàng dư trước, số điền sẵn theo hạn giữ sớm nhất`,
      body: (APP.lotTaskScan ? '<div class="card panel mb" id="ksScan"></div>' : '') + body + (m.kitchenStoreEnabled ? '<div class="small muted mt">Số cấp được trừ khỏi phiếu xuất của Kho cho mẻ này.</div>' : '<div class="small muted mt">Kho vẫn xuất đủ theo phiếu – báo Kho giảm số nếu cần.</div>'),
      foot: '<button class="btn" data-close>Để sau</button><button class="btn primary" id="ksSup">Cấp cho mẻ</button>',
      onMount: (mm, close) => {
        // KHO-FIX-2.7 (D-164 e): quét tem lô dư lấy ra → tô dòng lô, con trỏ vào ô số cấp; tem không thuộc mẻ này → báo lô đang ở đâu. Mất tem: gõ số trên dòng lô.
        const sh = mm.querySelector('#ksScan');
        if (sh) APP.lotTaskScan(sh, { placeholder: 'Quét tem lô dư lấy cấp cho mẻ (hoặc gõ mã lô) rồi Enter', manual: 'Mất tem: gõ số cấp trực tiếp trên dòng lô (chọn tay).',
          match: d => { const i = rows.findIndex(r => r.x.materialLotId === d.id); return i < 0 ? null : i; },
          take: (i, d, box) => { const inp = mm.querySelector(`[data-s="${i}"]`), ln = inp.closest('.ks-ln'); ln.classList.add('ks-hit'); ln.style.background = '#F4F9EE'; inp.focus(); inp.select(); box.say(`Đúng lô <b>${esc(d.lotNumber || '')}</b> – kiểm số cấp rồi bấm Cấp cho mẻ`, 'ok'); } });
        mm.querySelector('#ksSup').onclick = () => {
        const list = [];
        for (let i = 0; i < rows.length; i++) {
          const v = parse(mm.querySelector(`[data-s="${i}"]`).value), { l, x } = rows[i];
          if (v == null || v === 0) continue;
          if (v < 0) return UI.toast('Số lượng phải lớn hơn 0', 'warn');
          if (v > x.available + 1e-9) return UI.toast(`Lô ${esc(x.lotNumber || '')} chỉ còn ${U.num(x.available, 3)}`, 'warn');
          list.push({ materialLotId: x.materialLotId, quantity: v, forIngredientId: l.ingredientId });
        }
        if (!list.length) return UI.toast('Nhập số cấp', 'warn');
        Store.act('KitchenStore/Supply', { json: { warehouseId: m.warehouseId, productionBatchId: task.productionBatchId, listLine: list }, tables: TABLES })
          .then(r => { if (!r.ok) return; close(); UI.toast(esc((r.res && r.res.responseMessage) || 'Đã cấp cho mẻ'), 'ok'); rerender(); });
      }; },
    });
  }

  // ---------------------------------------------------------------- Cuối ngày
  function endCount(m, rerender) {
    const ids = [...new Set((m.listHolding || []).map(h => h.ingredientId))];
    Store.act('StockCount/Create', { form: { WarehouseId: m.warehouseId, CountType: 'DAILY', Note: 'Kiểm kê cuối ngày kho bảo quản', ListIngredientId: ids }, tables: TABLES })
      .then(r => { if (!r.ok) return; UI.toast('Đã lập phiếu kiểm kê kho bảo quản – nhập số đếm ở màn Kiểm kê', 'ok'); APP.go('scm-stockcount'); });
  }

  function dispose(m, h, rerender) {
    if (!APP.disposalPropose) return UI.toast('Tính năng chưa được nâng cấp. Vui lòng liên hệ quản trị viên.', 'warn');
    APP.disposalPropose({ materialLotId: h ? h.materialLotId : null, warehouseId: m.warehouseId }, rerender);
  }

  // KHO-5.3 (D-188 i, h, j): dùng chung cho Việc kho hôm nay – Cấp cho mẻ (tab Xuất cho bếp), Kiểm kê cuối ngày kho bảo quản (tab Cuối ngày).
  APP.kstoreApi = { supply, endCount };
  // p.embed = true: vẽ trong tab "Nhận dư & hạn giữ" của Việc kho hôm nay (không đầu trang, không Cấp cho mẻ / Việc khác / Kiểm kê cuối ngày – có tab riêng; lọc bằng ô chọn).
  const view = (el, f, p) => {
    f = f || FN[ID];
    const embed = !!(p && p.embed), rerender = () => view(el, f, p || {});
    el.innerHTML = embed ? '<div class="row-flex mb" id="ksHead" style="gap:8px;flex-wrap:wrap"></div><div id="ksTabs" class="hide"></div><div id="ksBody"><div class="muted small">Đang tải…</div></div>'
      : APP.header(f, '<span id="ksHead"></span>', { noNote: true, noSub: true }) + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" id="ksTabs"></div><div id="ksBody"><div class="muted small">Đang tải…</div></div></div><div class="card panel mt hide" id="ksOther"><div class="panel-title mb">Việc khác</div><div id="ksOtherB"></div></div>';
    // KHO-4.2 (D-185 c): việc dở của chứng từ khác ở kho bảo quản (Nhận chuyển, Kiểm kê đang đếm, Chờ hủy, Trả NCC) – chỉ hiện khi có việc.
    if (!embed && APP.khoOtherWork) APP.khoOtherWork(el.querySelector('#ksOtherB'), { kitchen: true, done: rerender }).then(n => { const b = el.querySelector('#ksOther'); if (b) b.classList.toggle('hide', !n); });
    Store.query('KitchenStore/GetToday', st.wh ? { warehouseId: st.wh } : {}).then(x => {
      if (!el.isConnected) return;
      const body = el.querySelector('#ksBody'); if (!body) return;   // đã rời màn trước khi tải xong (el dùng chung #content) – DMTC-4.13
      if (!x.ok || !x.data) { body.innerHTML = `<div class="muted">${esc(x.message || 'Không tải được việc kho bảo quản hôm nay')}</div>`; return; }
      const m = x.data, hold = (m.listHolding || []).map((h, i) => Object.assign({ Id: 'h' + i }, h));
      if (!m.warehouseId) { body.innerHTML = '<div class="muted">Chưa có kho bảo quản nào trong phạm vi của anh/chị.</div>'; return; }
      // Đầu trang: chọn kho (nhiều kho) + Kiểm kê cuối ngày (giữ chức năng – D-174 h quy tắc 2).
      const bq = (m.listStage || []).find(s => s.code === 'bqend'), counted = bq && bq.done > 0;
      el.querySelector('#ksHead').innerHTML = ((m.listWarehouse || []).length > 1 ? `<select class="select" id="ksWh" style="max-width:220px" aria-label="Kho bảo quản">${m.listWarehouse.map(w => `<option value="${esc(w.id)}" ${w.id === m.warehouseId ? 'selected' : ''}>${esc(w.name || w.code || '')}</option>`).join('')}</select>` : '')
        + (m.canCount && !embed ? `<button class="btn" id="ksCount" ${counted ? 'disabled' : ''}>${counted ? 'Đã kiểm kê hôm nay' : 'Kiểm kê cuối ngày'}</button>` : '');
      const ws = el.querySelector('#ksWh'); if (ws) ws.onchange = () => { st.wh = ws.value; rerender(); };
      const cb = el.querySelector('#ksCount'); if (cb) cb.onclick = () => endCount(m, rerender);
      // Chờ nhận dư: mỗi mẻ một dòng; "Cân và nhận" chỉ mở mẻ đó; "Nhận cả ca …" (đầu bảng) mở cả ca – KBEP-1 (KSTORE-E17-1).
      const ret = [];
      (m.listReturn || []).forEach((g, gi) => (g.listBatch || []).forEach((b, bi) => ret.push({ Id: `r${gi}_${bi}`, g, b, done: b.done || g.done })));
      const sup = (m.listSupply || []).map((s2, i) => Object.assign({ Id: 's' + i }, s2));
      const soon = hold.filter(h => h.holdState === 'OVERDUE' || h.holdState === 'SOON');
      const TABS = [['ret', 'Chờ nhận dư', ret.filter(r => !r.done).length, true], ['sup', 'Cấp cho mẻ', sup.filter(s2 => !s2.done).length, true], ['hold', 'Đang giữ', hold.length, false], ['soon', 'Sắp hết hạn giữ', soon.length, true]]
        .filter(t => t[0] !== 'sup' || (sup.length && !embed));
      if (!st.tab || !TABS.some(t => t[0] === st.tab)) st.tab = (TABS.find(t => t[3] && t[2]) || TABS[0])[0];
      const tabsEl = el.querySelector('#ksTabs');
      if (embed && APP.khoTabCount) APP.khoTabCount('keep', ret.filter(r => !r.done).length + soon.length);
      if (embed) {
        // D-188 i: lọc Chờ nhận dư / Đang giữ – hạn giữ bằng ô chọn (dải tab là của Việc kho hôm nay).
        el.querySelector('#ksHead').insertAdjacentHTML('afterbegin', `<select class="select" id="ksPick" style="max-width:260px" aria-label="Việc">${TABS.map(([k, l, n]) => `<option value="${k}" ${st.tab === k ? 'selected' : ''}>${esc(l)} (${U.num(n)})</option>`).join('')}</select>`);
        el.querySelector('#ksPick').onchange = e => { st.tab = e.target.value; rerender(); };
      } else {
        tabsEl.innerHTML = TABS.map(([k, l, n, w]) => `<button type="button" class="tab ${st.tab === k ? 'active' : ''}" data-kst="${k}">${esc(l)}<span class="dl-c ${w && n ? 'w' : ''}">${U.num(n)}</span></button>`).join('');
        tabsEl.querySelectorAll('[data-kst]').forEach(b => b.onclick = () => { st.tab = b.dataset.kst; rerender(); });
      }
      const holdCols = [{ k: 'ingredientName', label: 'Mặt hàng', render: h => `<b>${esc(h.ingredientName || '')}</b><div class="small muted">Lô ${esc(h.lotNumber || '')}</div>` },
        { k: 'kind', label: 'Loại', render: h => esc(KIND[h.kind] || '') }, { k: 'quantity', label: 'Còn', num: true, render: h => `${U.num(h.quantity, 3)} ${esc(h.unitName || '')}` },
        { k: 'holdText', label: 'Hạn giữ', render: h => `<span class="badge ${HOLD[h.holdState] || 'gray'}">${esc(h.holdText || '')}</span>` }];
      const holdAct = h => (h.disposalPending ? '<span class="badge gray">Chờ duyệt hủy</span>' : m.canDispose && (h.holdState === 'OVERDUE' || h.holdState === 'SOON') ? `<button class="btn xs" data-dp="${esc(h.Id)}">Đề xuất hủy</button>` : '');
      const wireHold = root => root.querySelectorAll('[data-dp]').forEach(b => b.onclick = e => { e.stopPropagation(); dispose(m, hold.find(h => h.Id === b.dataset.dp), rerender); });
      if (st.tab === 'ret') UI.table(body, { rows: ret,
        cols: [{ k: 'mẻ', label: 'Mẻ', render: r => `<b>${esc(r.b.batchNumber || '')}</b>`, sortv: r => r.b.batchNumber || '' },
          { k: 'mon', label: 'Món · ca', render: r => `${esc(r.b.dishName || '')}${r.g.shiftName ? ' · ' + esc(r.g.shiftName) : ''}`, sortv: r => r.b.dishName || '' },
          { k: 'bep', label: 'Bếp giao lại', nosort: true, render: r => esc((r.b.listLine || []).filter(l => l.declaredQuantity != null).map(l => `${l.ingredientName || ''} ${U.num(l.declaredQuantity, 3)} ${l.unitName || ''}`).join(' · ') || '–') },
          { k: 'at', label: 'Giao lúc', render: r => hm(r.b.declaredAt || r.b.endTime || r.g.at), sortv: r => r.b.declaredAt || r.b.endTime || '' },
          { k: 'done', label: 'Trạng thái', render: r => (r.done ? UI.tag('Đã nhận', 'green') : UI.tag('Chờ nhận', 'orange')), sortv: r => (r.done ? 1 : 0) }],
        actions: r => (!r.done && m.canReceive ? `<button class="btn xs primary" data-rc="${esc(r.Id)}">Cân và nhận</button>` : ''),
        list2: { item: 'mẻ', unit: 'mẻ', placeholder: 'Tìm mẻ, món…', searchText: r => [r.b.batchNumber, r.b.dishName, r.g.shiftName].filter(Boolean).join(' '),
          pre: m.canReceive ? (m.listReturn || []).map((g, gi) => ({ g, gi, n: (g.listBatch || []).filter(b => !b.done).length })).filter(x => x.n > 1)
            .map(x => `<button type="button" class="btn sm" data-rca="${x.gi}">Nhận cả ca ${esc(x.g.shiftName || '')} (${U.num(x.n)} mẻ)</button>`).join('') : '' },
        after: root => {
          root.querySelectorAll('[data-rc]').forEach(b => b.onclick = e => { e.stopPropagation(); const r = ret.find(z => z.Id === b.dataset.rc); if (r) receive(m, r.g, rerender, r.b.productionBatchId); });
          root.querySelectorAll('[data-rca]').forEach(b => b.onclick = e => { e.stopPropagation(); const g = (m.listReturn || [])[+b.dataset.rca]; if (g) receive(m, g, rerender); });
        } });
      else if (st.tab === 'sup') UI.table(body, { rows: sup,
        cols: [{ k: 'batchNumber', label: 'Mẻ', render: s2 => `<b>${esc(s2.batchNumber || '')}</b>` }, { k: 'dishName', label: 'Món' },
          { k: 'need', label: 'Cần cấp', nosort: true, render: s2 => esc(s2.done ? (s2.doneText || '') : (s2.listLine || []).map(l => `${l.ingredientName} ${U.num(l.needQuantity, 3)} ${l.unitName || ''}`).join(' · ')) },
          { k: 'at', label: 'Giờ', render: s2 => (s2.at ? hm(s2.at) : '') }, { k: 'done', label: 'Trạng thái', render: s2 => (s2.done ? UI.tag('Đã cấp', 'green') : UI.tag('Chờ cấp', 'orange')) }],
        actions: s2 => (!s2.done && m.canSupply ? `<button class="btn xs primary" data-sp="${esc(s2.Id)}">Cấp cho mẻ</button>` : ''),
        list2: { item: 'mẻ', unit: 'mẻ', placeholder: 'Tìm mẻ, món…' },
        after: root => root.querySelectorAll('[data-sp]').forEach(b => b.onclick = e => { e.stopPropagation(); supply(m, sup.find(z => z.Id === b.dataset.sp), rerender); }) });
      else UI.table(body, { rows: st.tab === 'soon' ? soon : hold, cols: holdCols, actions: holdAct,
        list2: { item: 'lô', unit: 'lô', placeholder: 'Tìm mặt hàng, lô…', filters: [{ k: 'kind', label: 'Loại', get: h => h.kind, fmt: v => KIND[v] || v }] }, after: wireHold });
      body.insertAdjacentHTML('afterend', '<div class="small muted mt">Hàng chưa động tới (nguyên bao, hàng sơ chế bếp chưa dùng) trả về Kho bằng phiếu chuyển 2 bước – chọn khi Cân và nhận. Hủy hàng ở mục Hủy hàng.</div>');
    });
  };
  APP.register(ID, view);
  APP.khoViews = Object.assign(APP.khoViews || {}, { keep: view });
})();

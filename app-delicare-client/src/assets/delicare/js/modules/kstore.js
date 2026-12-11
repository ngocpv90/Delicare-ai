/* SCB-2.2 / 2.3 (D-161 d, e; D-164 d, e, f, j – mockup docs/frontend-handoff/assets/quan-ly-kho tab ②): Quản lý Kho › Kho bảo quản hôm nay (#/scm-kstore)
 * – trang đầu Nhân viên kho bảo quản. Chuỗi 4 chặng Nhận dư · Cấp cho mẻ · Hạn giữ · Cuối ngày (số xong / tổng), "Việc cần làm bây giờ" (cùng hàm với Việc của tôi –
 * KitchenStore/GetToday.listNow), bảng Đang giữ (hạn giữ: quá hạn đỏ, sắp hết cam, nguyên bao theo hạn lô). Thao tác: Nhận dư theo ca (KitchenStore/ReceiveLeftover;
 * mẻ không nhập số = không có dư → KitchenStore/MarkNoLeftover), Cấp cho mẻ (KitchenStore/Supply – số gợi ý điền sẵn, thành phẩm quy đổi theo hệ số chín),
 * Đề xuất hủy (APP.disposalPropose), xác nhận hủy (APP.disposalList), Kiểm kê cuối ngày (StockCount/Create rồi mở màn Kiểm kê). Dùng APP.taskCard của kho-today.js. */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'scm-kstore', TABLES = ['InventoryBalance', 'InventoryTransaction', 'MaterialLot', 'MaterialIssue', 'MaterialIssueLine', 'StockCount'];
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'KHO', grp: 'Quản lý Kho', fn: 'Việc kho bảo quản trong ngày', id: ID, name: 'Kho bảo quản hôm nay', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  const st = { stage: null, wh: null };
  const hm = v => (v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '');
  const dhm = v => (v ? `${hm(v)} ${U.date(v).slice(0, 5)}` : '');
  const parse = v => { let t = String(v == null ? '' : v).trim().replace(/\s/g, ''); if (!t) return null; t = t.includes(',') ? t.replace(/\./g, '').replace(',', '.') : t; const n = Number(t); return isFinite(n) ? n : null; };
  const KIND = { COOKED: 'Thành phẩm đã nấu', LEFTOVER: 'Nguyên liệu dư' };
  const HOLD = { OVERDUE: 'red', SOON: 'orange', LOT: 'gray', OK: 'green' };
  // KHO-2.5 (D-164 f): hàng nguyên bao chưa mở – giữ tại bếp (hạn gốc lô) hoặc trả về Kho (phiếu chuyển, Kho bấm "Nhận lại").
  const UO = [['', 'Đã mở'], ['keep', 'Nguyên bao – giữ tại bếp'], ['back', 'Nguyên bao – trả về Kho']];

  if (!document.getElementById('ksStyle')) {
    const s = document.createElement('style'); s.id = 'ksStyle';
    s.textContent = `.ks-chain{grid-template-columns:repeat(4,minmax(0,1fr))}.ks-b{border:1px solid var(--line,#E8ECE5);border-radius:12px;padding:10px 14px;margin-bottom:10px;background:#fff}
.ks-b h4{margin:0 0 6px;font-size:15px}.ks-ln{display:flex;align-items:center;gap:10px;padding:8px 0;border-top:1px solid var(--line,#E8ECE5)}.ks-ln .w{flex:1;min-width:0}.ks-ln .w b{display:block;font-size:14px}
.ks-ln .w span{font-size:13px;color:#6b7a70}.ks-ln input.input{width:110px;min-height:40px;text-align:right}.ks-ck{display:inline-flex;align-items:center;gap:6px;font-size:13px;min-height:44px;cursor:pointer}.ks-ck input{width:20px;height:20px}
@media(max-width:820px){.ks-chain{grid-template-columns:repeat(2,minmax(0,1fr))}.ks-ln{flex-wrap:wrap}.ks-ln input.input{width:100%}}`;
    document.head.appendChild(s);
  }

  // ---------------------------------------------------------------- Nhận dư theo ca
  function receive(m, task, rerender) {
    const batches = (task.listBatch || []).filter(b => !b.done);
    if (!batches.length) return UI.toast('Ca này đã nhận dư xong', 'ok');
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
      title: `Nhận dư – ${esc(task.shiftName || '')}`, size: 'lg',
      sub: 'Cân hàng bếp nộp lại cuối ca. Hàng đã mở / thành phẩm: lô mới, hạn giữ ngắn. Hàng nguyên bao: giữ tại bếp (hạn gốc) hoặc trả về Kho (Kho bấm Nhận lại). Mẻ không nhập số nào = không có dư.',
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
        if (!list.length) return UI.confirm(`Ghi <b>không có dư</b> cho ${none.length} mẻ của ${esc(task.shiftName || 'ca')}?`, go, { title: 'Không có dư', ok: 'Ghi không có dư' });
        if (none.length) return UI.confirm(`${none.length} mẻ không nhập số sẽ được ghi <b>không có dư</b>.`, go, { title: 'Nhận dư', ok: 'Đồng ý' });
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
      body: body + (m.kitchenStoreEnabled ? '<div class="small muted mt">Số cấp được trừ khỏi phiếu xuất của Kho cho mẻ này.</div>' : '<div class="small muted mt">Kho vẫn xuất đủ theo phiếu – báo Kho giảm số nếu cần.</div>'),
      foot: '<button class="btn" data-close>Để sau</button><button class="btn primary" id="ksSup">Cấp cho mẻ</button>',
      onMount: (mm, close) => mm.querySelector('#ksSup').onclick = () => {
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
      },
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

  APP.register(ID, (el, f) => {
    f = f || FN[ID];
    const rerender = () => APP.SCREENS[ID](el, f, {});
    el.innerHTML = APP.header(f, '', { noNote: true }) + '<div id="ksBody"><div class="muted small">Đang tải…</div></div>';
    Store.query('KitchenStore/GetToday', st.wh ? { warehouseId: st.wh } : {}).then(x => {
      if (!el.isConnected) return;
      const body = el.querySelector('#ksBody'); if (!body) return;   // đã rời màn trước khi tải xong (el dùng chung #content) – DMTC-4.13
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được việc kho bảo quản hôm nay')}</div>`; return; }
      const m = x.data, stages = m.listStage || [], hold = m.listHolding || [];
      if (!m.warehouseId) { body.innerHTML = '<div class="card panel muted">Chưa có kho bảo quản nào trong phạm vi của anh/chị.</div>'; return; }
      if (!st.stage || !stages.some(s => s.code === st.stage)) {
        const first = stages.find(s => s.total > s.done) || stages[0];
        st.stage = first ? first.code : null;
      }
      const acts = {};
      const card = (o, key) => { acts[key] = o.run; return APP.taskCard({ time: o.time, title: o.title, detail: o.detail, tag: o.tag, tagTone: o.tone, hot: o.hot, done: o.done, label: o.label, key }); };
      const whSel = (m.listWarehouse || []).length > 1 ? `<select class="input" id="ksWh" style="max-width:240px">${m.listWarehouse.map(w => `<option value="${esc(w.id)}" ${w.id === m.warehouseId ? 'selected' : ''}>${esc(w.name || w.code || '')}</option>`).join('')}</select>` : '';
      let html = `<div class="card panel mb spread" style="flex-wrap:wrap;gap:8px"><div><b style="font-size:16px">${esc(m.fullName || '')}</b><div class="small muted">${esc(m.plantName || '')}${m.plantName ? ' · ' : ''}${U.date(m.date)}</div></div>${whSel}</div>`;
      html += '<div class="kt-alerts">'
        + `<button class="kt-al ${m.overdueCount ? 'r' : ''}" data-st="han"><b>${U.num(m.overdueCount || 0)}</b> lô quá hạn giữ</button>`
        + `<button class="kt-al ${m.soonCount ? 'o' : ''}" data-st="han"><b>${U.num(m.soonCount || 0)}</b> lô sắp hết hạn (dưới ${U.num(m.soonHours)} giờ)</button>`
        + `<button class="kt-al ${m.labelPendingCount ? 'o' : ''}" data-go2="scm-label">Chờ in tem <b>${U.num(m.labelPendingCount || 0)}</b> lô</button></div>`;
      html += '<div class="kt-chain ks-chain">' + stages.map((s, i) => `<button class="kt-st ${s.code === st.stage ? 'on' : ''}" data-st="${esc(s.code)}"><div class="n">${i + 1} · ${esc(s.description || '')}</div><div class="t">${esc(s.name)}</div>`
        + `<div class="c"><b>${U.num(s.done)}/${U.num(s.total)}</b> xong</div><div class="bar"><i style="width:${s.total ? Math.round(s.done / s.total * 100) : 0}%"></i></div></button>`).join('') + '</div>';

      const runOf = t => {
        const p = t.actionParams || {};
        if (t.actionCode === 'KS_RECEIVE') { const g = (m.listReturn || []).find(r => r.key === p.key); return () => g ? receive(m, g, rerender) : rerender(); }
        if (t.actionCode === 'KS_SUPPLY') { const s = (m.listSupply || []).find(r => r.productionBatchId === p.batchId); return () => s ? supply(m, s, rerender) : rerender(); }
        if (t.actionCode === 'KS_DISPOSE') return () => dispose(m, hold.find(h => h.holdState === 'OVERDUE' && !h.disposalPending), rerender);
        if (t.actionCode === 'DISPOSE_CONFIRM' && APP.disposalList) return () => APP.disposalList(rerender);
        if (p.id && (t.link || '').startsWith('#/scm-transfer?') && APP.transferReceive) return () => APP.transferReceive(p.id, rerender); // KHO-2.5: nhận hàng chuyển tới
        return () => { st.stage = 'han'; rerender(); };
      };
      const now = (m.listNow || []).slice(0, 3);
      html += '<div class="kt-h2">Việc cần làm bây giờ</div>' + (now.length ? now.map((t, i) => card({ time: t.dueAt ? hm(t.dueAt) : '', title: t.title, detail: t.description, hot: t.urgency === 'HIGH', label: t.actionLabel, run: runOf(t) }, 'n' + i)).join('')
        : '<div class="card panel muted">Không còn việc gấp.</div>');

      const cur = stages.find(s => s.code === st.stage);
      if (cur) {
        html += `<div class="kt-h2">${esc(cur.name)} – cả ngày</div>`;
        let part = '';
        if (cur.code === 'du') {
          part = (m.listReturn || []).map((r, i) => card({
            time: r.at ? hm(r.at) : '', title: `Nhận dư ${r.shiftName || ''}`, done: r.done,
            detail: (r.listBatch || []).map(b => `${b.dishName || ''}${b.done ? ' ✓' : ''}`).join(' · '),
            label: m.canReceive ? 'Nhận dư' : '', run: () => receive(m, r, rerender),
          }, 'r' + i)).join('');
        } else if (cur.code === 'cap') {
          part = (m.listSupply || []).map((s, i) => card({
            time: s.at ? hm(s.at) : '', title: `${s.dishName || ''} · mẻ ${s.batchNumber || ''}`, done: s.done,
            detail: s.done ? s.doneText : (s.listLine || []).map(l => `${l.ingredientName} cần ${U.num(l.needQuantity, 3)} ${l.unitName || ''}`).join(' · '),
            label: m.canSupply ? 'Cấp cho mẻ' : '', run: () => supply(m, s, rerender),
          }, 'c' + i)).join('');
        } else if (cur.code === 'han') {
          part = hold.filter(h => h.holdState === 'OVERDUE' || h.holdState === 'SOON').map((h, i) => card({
            title: `${h.ingredientName || ''} · ${U.num(h.quantity, 3)} ${h.unitName || ''}`, detail: `Lô ${h.lotNumber || ''} · ${h.holdText || ''}`,
            tag: h.disposalPending ? 'Chờ duyệt hủy' : h.holdState === 'OVERDUE' ? 'Quá hạn giữ' : 'Sắp hết hạn', tone: h.disposalPending ? 'muted' : h.holdState === 'OVERDUE' ? 'danger' : 'warn',
            hot: h.holdState === 'OVERDUE' && !h.disposalPending, label: m.canDispose && !h.disposalPending ? 'Đề xuất hủy' : '', run: () => dispose(m, h, rerender),
          }, 'h' + i)).join('');
        } else if (cur.code === 'bqend') {
          const done = cur.done > 0;
          part = card({ title: `Kiểm kê kho bảo quản · ${U.num(new Set(hold.map(h => h.ingredientId)).size)} mặt hàng`, detail: done ? 'Đã gửi phiếu kiểm kê hôm nay' : 'Đếm toàn bộ hàng đang giữ trước khi hết ca',
            done, label: m.canCount && !done ? 'Bắt đầu kiểm' : '', run: () => endCount(m, rerender) }, 'e0');
        }
        html += part || '<div class="card panel muted">Hôm nay chưa có việc ở chặng này.</div>';
      }

      html += `<div class="kt-h2">Đang giữ · ${U.num(hold.length)} lô</div>`;
      html += hold.length ? `<div class="card panel"><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Mặt hàng</th><th>Loại</th><th class="num">Còn</th><th>Hạn giữ</th><th></th></tr></thead><tbody>`
        + hold.map((h, i) => `<tr><td><b>${esc(h.ingredientName || '')}</b><div class="small muted">Lô ${esc(h.lotNumber || '')}</div></td><td>${esc(KIND[h.kind] || '')}</td>`
          + `<td class="num">${U.num(h.quantity, 3)} ${esc(h.unitName || '')}</td><td><span class="badge ${HOLD[h.holdState] || 'gray'}">${esc(h.holdText || '')}</span></td>`
          + `<td>${h.disposalPending ? '<span class="badge gray">Chờ duyệt hủy</span>' : m.canDispose && (h.holdState === 'OVERDUE' || h.holdState === 'SOON') ? `<button class="btn" data-dp="${i}">Đề xuất hủy</button>` : ''}</td></tr>`).join('')
        + '</tbody></table></div></div>' : '<div class="card panel muted">Kho bảo quản đang trống.</div>';
      const more = [['scm-label', 'Chờ in tem'], ['scm-inv-balance', 'Tồn kho & lô'], ['scm-stockcount', 'Kiểm kê'], ['scm-transfer', 'Chuyển kho'], ['hr-my', 'Việc của tôi']].filter(([k]) => Store.perm(k).access !== false);
      html += '<div class="kt-more">' + more.map(([k, l]) => `<button class="btn" data-go2="${k}">${esc(l)}</button>`).join('') + '</div>';
      body.innerHTML = html;
      body.querySelectorAll('[data-st]').forEach(b => b.onclick = () => { st.stage = b.dataset.st; rerender(); });
      body.querySelectorAll('[data-go2]').forEach(b => b.onclick = () => APP.go(b.dataset.go2));
      body.querySelectorAll('[data-kt]').forEach(b => b.onclick = () => { const fn = acts[b.dataset.kt]; if (fn) fn(); });
      body.querySelectorAll('[data-dp]').forEach(b => b.onclick = () => dispose(m, hold[+b.dataset.dp], rerender));
      const sel = body.querySelector('#ksWh'); if (sel) sel.onchange = () => { st.wh = sel.value; rerender(); };
    });
  });
})();

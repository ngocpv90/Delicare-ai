/* KHO-2.3 (D-164 d – mockup docs/frontend-handoff/assets/quan-ly-kho tab ③): Quản lý Kho › Chờ in tem (#/scm-label).
 * Lô mới (nhận hàng, sau sơ chế, kho bảo quản) không bắt in ngay sau mỗi thao tác – vào hàng chờ; nhân viên kho in loạt khi rảnh.
 * Máy chủ: MaterialLot/GetLabelQueue (nhóm theo đợt, đếm theo nguồn) · MaterialLot/PrintLabels (tải PDF + ghi đã in – LabelPrintedAt / LabelPrintCount).
 * Tab "Đã in hôm nay" để in lại. Chọn cả nhóm / tất cả; số tem mỗi lô mặc định 1, sửa ngoại lệ. */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'scm-label';
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'KHO', grp: 'Kho', fn: 'In tem lô theo đợt', id: ID, name: 'Chờ in tem', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  const st = { tab: 'pending', source: 'all', q: '', sel: new Set(), copies: {} };
  const hm = v => (v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '');

  if (!document.getElementById('lqStyle')) {
    const s = document.createElement('style'); s.id = 'lqStyle';
    s.textContent = `.lq-tabs,.lq-chips{display:flex;gap:8px;flex-wrap:wrap;margin-bottom:10px}.lq-grp{margin-bottom:12px}.lq-gh{display:flex;align-items:center;gap:10px;padding:10px 14px;border-bottom:1px solid var(--line,#E8ECE5);min-height:44px}
.lq-gh b{flex:1;min-width:0}.lq-row{display:flex;align-items:center;gap:10px;padding:8px 14px;border-bottom:1px solid var(--line,#E8ECE5);min-height:44px}.lq-row .w{flex:1;min-width:0}.lq-row .w b{display:block;font-size:14px}
.lq-row .w span{font-size:13px;color:#6b7a70}.lq-row input[type=checkbox],.lq-gh input[type=checkbox]{width:20px;height:20px}.lq-ck{display:inline-flex;align-items:center;justify-content:center;min-width:44px;min-height:44px;margin:-8px 0 -8px -12px;cursor:pointer}.lq-row .cp{width:72px;text-align:right}
.lq-bar{position:sticky;bottom:8px;z-index:5;display:flex;align-items:center;gap:10px;justify-content:space-between;flex-wrap:wrap;background:#fff;border:1px solid var(--line,#E8ECE5);border-radius:12px;padding:10px 14px;margin-top:10px;box-shadow:0 -2px 8px rgba(0,0,0,.04)}
.lq-bar button{min-height:44px}.lq-pv{display:grid;grid-template-columns:repeat(auto-fill,minmax(190px,1fr));gap:10px}.lq-tag{border:2px solid var(--net-ink,#263238);border-radius:6px;padding:8px 10px;aspect-ratio:5/3;font-size:13px;overflow:hidden}@media(max-width:820px){.lq-row{flex-wrap:wrap}.lq-bar button{flex:1}}`;
    document.head.appendChild(s);
  }

  APP.register(ID, (el, f) => {
    f = f || FN[ID];
    const rerender = () => APP.SCREENS[ID](el, f, {});
    const canPrint = Store.perm(ID).print === true || Store.perm('scm-inv-balance').print === true;
    el.innerHTML = APP.header(f, '', { noNote: true }) + '<div id="lqBody"><div class="muted small">Đang tải…</div></div>';
    Store.query('MaterialLot/GetLabelQueue', { tab: st.tab, source: st.source === 'all' ? '' : st.source, keyword: st.q }).then(x => {
      if (!el.isConnected) return;
      const body = el.querySelector('#lqBody'); if (!body) return;   // đã rời màn trước khi tải xong (#content dùng chung) – DMTC-4.13
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được danh sách chờ in tem')}</div>`; return; }
      const m = x.data, groups = m.listGroup || [], max = m.maxLabels || 500;
      const items = {}; groups.forEach(g => (g.listItem || []).forEach(i => { items[i.materialLotId] = i; }));
      [...st.sel].forEach(id => { if (!items[id]) st.sel.delete(id); });
      const cp = id => { const v = st.copies[id]; return v == null ? (items[id] && items[id].suggestedCopies) || 1 : v; };
      const printed = st.tab === 'printed';

      let html = '<div class="lq-tabs">'
        + `<button class="btn ${!printed ? 'primary' : ''}" data-tab="pending">Chờ in · ${U.num(m.pendingCount || 0)}</button>`
        + `<button class="btn ${printed ? 'primary' : ''}" data-tab="printed">Đã in hôm nay · ${U.num(m.printedTodayCount || 0)}</button>`
        + `</div><div class="lq-chips"><input class="input" id="lqQ" placeholder="Tìm lô, nguyên liệu, nhà cung cấp" value="${esc(st.q)}" style="max-width:320px"></div>`;
      const srcs = m.listSource || [];
      if (srcs.length > 1) html += '<div class="lq-chips">' + [{ code: 'all', name: 'Tất cả', count: srcs.reduce((s, c) => s + c.count, 0) }, ...srcs]
        .map(c => `<button class="chip ${st.source === c.code ? 'active' : ''}" data-src="${esc(c.code)}">${esc(c.name)} · ${U.num(c.count)}</button>`).join('') + '</div>';
      if (!groups.length) html += `<div class="card panel muted">${printed ? 'Hôm nay chưa in tem lô nào.' : 'Không còn lô chờ in tem.'}</div>`;
      html += groups.map((g, gi) => {
        const ids = (g.listItem || []).map(i => i.materialLotId), all = ids.length && ids.every(id => st.sel.has(id));
        return `<div class="card lq-grp"><label class="lq-gh"><input type="checkbox" data-grp="${gi}" ${all ? 'checked' : ''}><b>${esc(g.name || '')}</b><span class="small muted">${U.num(ids.length)} lô</span></label>`
          + (g.listItem || []).map(i => `<div class="lq-row"><label class="lq-ck"><input type="checkbox" data-lot="${esc(i.materialLotId)}" ${st.sel.has(i.materialLotId) ? 'checked' : ''}></label>`
            + `<div class="w"><b>${esc(i.ingredientName || '')} · ${esc(i.lotNumber || '')}</b><span>${U.num(i.quantity, 3)} ${esc(i.unitName || '')}${i.warehouseName ? ' · ' + esc(i.warehouseName) : ''}${i.createdByName ? ' · ' + esc(i.createdByName) : ''} · ${hm(i.createdDate)}`
            + `${printed && i.labelPrintedAt ? ` · đã in ${U.num(i.labelPrintCount || 0)} tem lúc ${hm(i.labelPrintedAt)}` : ''}</span></div>`
            + `<input class="input cp" type="number" min="1" max="${max}" data-cp="${esc(i.materialLotId)}" value="${cp(i.materialLotId)}" title="Số tem (số kiện)"></div>`).join('') + '</div>';
      }).join('');
      if (groups.length) html += `<div class="lq-bar"><label style="display:inline-flex;align-items:center;gap:8px;min-height:44px;cursor:pointer"><input type="checkbox" id="lqAll" style="width:20px;height:20px" ${Object.keys(items).length && Object.keys(items).every(id => st.sel.has(id)) ? 'checked' : ''}> Chọn tất cả</label>`
        + `<span class="small muted" id="lqSum"></span><button class="btn" id="lqPv">Xem tem</button>${canPrint ? `<button class="btn" id="lqDl">Tải PDF</button><button class="btn primary" id="lqGo">${I('export')} <span id="lqGoT"></span></button>` : ''}</div>`;
      body.innerHTML = html;

      const sum = () => {
        const ids = [...st.sel], total = ids.reduce((s, id) => s + (Number(cp(id)) || 0), 0);
        const t = body.querySelector('#lqSum'); if (t) t.textContent = ids.length ? `${U.num(ids.length)} lô · ${U.num(total)} tem` : 'Chưa chọn lô';
        const g = body.querySelector('#lqGoT'); if (g) g.textContent = `${printed ? 'In lại' : 'In'} ${U.num(total)} tem`;
        const b = body.querySelector('#lqGo'); if (b) b.disabled = !ids.length;
      };
      body.querySelectorAll('[data-tab]').forEach(b => b.onclick = () => { st.tab = b.dataset.tab; st.sel.clear(); rerender(); });
      body.querySelectorAll('[data-src]').forEach(b => b.onclick = () => { st.source = b.dataset.src; rerender(); });
      const q = body.querySelector('#lqQ'); if (q) q.onkeydown = e => { if (e.key === 'Enter') { st.q = q.value.trim(); rerender(); } };
      body.querySelectorAll('[data-lot]').forEach(c => c.onchange = () => { c.checked ? st.sel.add(c.dataset.lot) : st.sel.delete(c.dataset.lot); rerender(); });
      body.querySelectorAll('[data-grp]').forEach(c => c.onchange = () => { (groups[c.dataset.grp].listItem || []).forEach(i => c.checked ? st.sel.add(i.materialLotId) : st.sel.delete(i.materialLotId)); rerender(); });
      const a = body.querySelector('#lqAll'); if (a) a.onchange = () => { Object.keys(items).forEach(id => a.checked ? st.sel.add(id) : st.sel.delete(id)); rerender(); };
      body.querySelectorAll('[data-cp]').forEach(i => i.oninput = () => { st.copies[i.dataset.cp] = Math.round(Number(i.value)); sum(); });
      const pv = body.querySelector('#lqPv');
      if (pv) pv.onclick = () => {
        const list = [...st.sel].map(id => ({ materialLotId: id, copies: Number(cp(id)) }));
        if (!list.length) return UI.toast('Chọn lô cần xem tem', 'warn');
        Store.act('MaterialLot/GetLabels', { json: { listItem: list, baseUrl: location.origin } }).then(r => {
          if (!r.ok) return;
          const labels = Array.isArray(r.data) ? r.data : [], shown = labels.slice(0, 24);
          UI.modal({
            title: 'Xem trước tem', size: 'lg',
            sub: `${U.num(labels.length)} tem · khổ 50 × 30 mm${labels.length > shown.length ? ` · hiện ${shown.length} tem đầu` : ''}`,
            body: '<div class="lq-pv">' + shown.map(t => `<div class="lq-tag"><b>${esc(t.lotNumber || '')}</b><div>${esc(t.ingredientName || '')}</div>`
              + `<div class="small">HSD ${t.expiryDate ? U.date(t.expiryDate) : '—'} · ${esc(t.storageName || '')}</div>`
              + `<div class="small muted">${esc(t.quantityText || '')}${t.copies > 1 ? ` · ${t.copyNo}/${t.copies}` : ''}</div>`
              + (t.useFirst ? '<div class="small" style="color:var(--net-red-t,#e0533d);font-weight:600">ƯU TIÊN DÙNG TRƯỚC</div>' : '') + '</div>').join('') + '</div>',
            foot: '<button class="btn" data-close>Đóng</button>',
          });
        });
      };
      const go = body.querySelector('#lqGo'), dl = body.querySelector('#lqDl');
      const send = print => {
        const list = [...st.sel].map(id => ({ materialLotId: id, copies: Number(cp(id)) }));
        if (!list.length) return UI.toast('Chọn lô cần in tem', 'warn');
        if (list.some(i => !(i.copies >= 1 && i.copies <= max))) return UI.toast(`Số tem mỗi lô từ 1 đến ${U.num(max)}`, 'err');
        const total = list.reduce((s, i) => s + i.copies, 0);
        if (total > max) return UI.toast(`Mỗi lần in tối đa ${U.num(max)} tem – chọn bớt lô`, 'err');
        // XNK-1.6 (D-218 n): chỉ ghi "Đã in" khi người dùng xác nhận tem đã ra đủ (APP.labelPrintAndConfirm – kho-today.js).
        if (APP.labelPrintAndConfirm) return APP.labelPrintAndConfirm(list, () => { st.sel.clear(); st.copies = {}; rerender(); }, print);
        Store.download('MaterialLot/PrintLabels', {}, { listItem: list, baseUrl: location.origin }, { print }).then(r => {
          if (!r.ok) return;
          UI.toast(r.printed ? `Đã gửi ${U.num(total)} tem ra hộp thoại in – chọn máy in tem` : `Đã tải ${U.num(total)} tem – mở PDF và in bằng máy in tem`, 'ok');
          st.sel.clear(); st.copies = {}; rerender();
        });
      };
      if (go) go.onclick = () => send(true);    // In: mở hộp thoại in để chọn máy in
      if (dl) dl.onclick = () => send(false);   // Tải PDF: lưu tệp như cũ
      sum();
    });
  });
})();

/* KHO-2.4b (D-164 g): Đề xuất hủy hàng chung (STOCK_DISPOSAL).
 * Nhân viên của kho chọn dòng tồn (kho · lô) → số lượng ≤ tồn, lý do bắt buộc, ảnh (tùy chọn) → gửi duyệt (chưa ghi sổ).
 * COO duyệt ở Phê duyệt › Đề xuất hủy hàng (#/wf-inbox?type=scm-disposal) → "Chờ hủy" (thẻ việc ở Kho hôm nay / Việc của tôi)
 * → nhân viên kho đổ bỏ thật rồi bấm "Xác nhận hủy" → máy chủ ghi bút toán hủy có giá vốn.
 * Máy chủ: StockDisposal/Propose (JSON) · StockDisposal/GetList · StockDisposal/Confirm (form Id, Note) · ApprovalRequest/Cancel (người gửi rút đề xuất).
 * KHO-3.3: màn Hủy hàng (#/scm-disposal) – tab Chờ duyệt · Chờ hủy · Đã hủy · Tất cả; nút cũ ở Tồn kho / Kho hôm nay / Kho bảo quản bỏ, link thẻ việc mở màn. */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc;
  const TABLES = ['InventoryBalance', 'InventoryTransaction', 'MaterialLot'];
  const parse = v => { const s = String(v == null ? '' : v).trim().replace(/\s/g, '').replace(',', '.'); if (!s) return null; const n = Number(s); return isFinite(n) ? n : NaN; };
  const TONE = { Pending: 'orange', Approved: 'blue', Done: 'green', Rejected: 'red', Cancelled: 'gray' };

  if (!document.getElementById('sdStyle')) {
    const s = document.createElement('style'); s.id = 'sdStyle';
    s.textContent = `.sd-pick{max-height:300px;overflow:auto;border:1px solid var(--line,#E8ECE5);border-radius:10px}.sd-opt{display:flex;align-items:center;gap:10px;padding:8px 12px;border-bottom:1px solid var(--line,#E8ECE5);min-height:44px;cursor:pointer}
.sd-opt:last-child{border-bottom:0}.sd-opt.on{background:#EFF5E5}.sd-opt .w{flex:1;min-width:0}.sd-opt .w span{display:block;font-size:13px;color:#6b7a70}.sd-f{display:grid;grid-template-columns:1fr 1fr;gap:10px;margin-top:10px}.sd-f .full{grid-column:1/-1}.sd-f label{display:flex;flex-direction:column;gap:4px;font-size:13px}.sd-f .input{width:100%}#sdQ{width:100%}.sd-img{display:flex;align-items:center;gap:8px;flex-wrap:wrap}.sd-img .btn{min-height:40px}
.sd-row{display:flex;align-items:center;gap:10px;padding:10px 0;border-bottom:1px solid var(--line,#E8ECE5);min-height:44px;flex-wrap:wrap}.sd-row .w{flex:1;min-width:200px}.sd-row .w span{display:block;font-size:13px;color:#6b7a70}.sd-row button{min-height:40px}
.sd-chips{display:flex;gap:8px;flex-wrap:wrap;margin-bottom:8px}@media(max-width:600px){.sd-f{grid-template-columns:1fr}}`;
    document.head.appendChild(s);
  }

  /** KHO-3.2 (D-182 g): quyền riêng "Hủy hàng" = Sửa ở mục scm-disposal (khớp [Permission] của StockDisposalController). */
  APP.canDispose = () => Store.perm('scm-disposal').edit === true;

  /** Mở form đề xuất hủy. pre = { ingredientId, materialLotId, warehouseId } để chọn sẵn dòng tồn. */
  APP.disposalPropose = (pre, after) => {
    pre = pre || {};
    const q = { IncludeZero: false };
    if (pre.materialLotId) q.MaterialLotId = pre.materialLotId; else if (pre.ingredientId) q.IngredientId = pre.ingredientId;
    Store.query('InventoryBalance/GetByLot', q).then(x => {
      if (!x.ok) return UI.toast(esc(x.message || 'Không tải được tồn kho'), 'err');
      const all = (x.list || (Array.isArray(x.data) ? x.data : []) || []).filter(r => r.onHandQuantity > 0);
      let sel = !pre.materialLotId && !pre.warehouseId ? -1 : all.findIndex(r =>(!pre.warehouseId || r.warehouseId === pre.warehouseId) && (!pre.materialLotId || r.materialLotId === pre.materialLotId));
      if (sel < 0 && all.length === 1) sel = 0;
      const opt = (r, i) => `<div class="sd-opt ${i === sel ? 'on' : ''}" data-sd="${i}"><input type="radio" name="sdPick" ${i === sel ? 'checked' : ''} style="width:20px;height:20px">`
        + `<div class="w"><b>${esc(r.ingredientName || '')}</b><span>${esc(r.warehouseName || '')}${r.storageLocationName ? ' · ' + esc(r.storageLocationName) : ''}${r.lotNumber ? ' · lô ' + esc(r.lotNumber) : ''}${r.expiryDate ? ' · hạn ' + U.date(r.expiryDate) : ''}${r.isExpired ? ' · <b class="bad">đã hết hạn</b>' : ''}</span></div>`
        + `<div class="num"><b>${U.num(r.onHandQuantity, 3)}</b> ${esc(r.unitName || '')}</div></div>`;
      const list = f => all.map((r, i) => ({ r, i })).filter(o => !f || `${o.r.ingredientName} ${o.r.ingredientCode} ${o.r.lotNumber} ${o.r.warehouseName}`.toLowerCase().includes(f));
      UI.modal({
        title: 'Đề xuất hủy hàng', size: 'lg',
        sub: 'Hàng hỏng, dập, hết hạn… – gửi duyệt trước, được duyệt mới đổ bỏ và xác nhận hủy',
        body: all.length ? `${pre.materialLotId || !APP.lotTaskScan ? '' : '<div class="card panel mb" id="sdScan"></div>'}${pre.materialLotId ? '' : '<input class="input mb" type="search" id="sdQ" placeholder="Tìm nguyên liệu, số lô, kho">'}<div class="sd-pick" id="sdList">${list().map(o => opt(o.r, o.i)).join('')}</div>
          <div class="sd-f"><label>Số lượng hủy<input class="input" id="sdQty" inputmode="decimal" placeholder="Nhập số"></label><div><div style="font-size:13px;margin-bottom:4px">Ảnh hàng hỏng (không bắt buộc)</div><div class="sd-img"><button type="button" class="btn" id="sdImgBtn">Chọn ảnh</button><span class="small muted" id="sdImgName">Chưa chọn ảnh</span><input type="file" id="sdImg" accept="image/*" hidden></div></div>
          <label class="full">Lý do hủy<input class="input" id="sdWhy" maxlength="1000" placeholder="Vd: dập nát, ôi, hết hạn, côn trùng…"></label><label class="full">Ghi chú<input class="input" id="sdNote" maxlength="1000"></label></div>
          <div class="small muted mt">Chưa trừ tồn khi gửi. Giá trị hủy tính theo giá vốn lô (hoặc giá bình quân).</div>`
          : '<div class="muted">Không có dòng tồn nào để hủy.</div>',
        foot: `<button class="btn" data-close>Đóng</button>${all.length ? '<button class="btn primary" id="sdGo">Gửi duyệt hủy</button>' : ''}`,
        onMount: (m, close) => {
          if (!all.length) return;
          const box = m.querySelector('#sdList'), img = m.querySelector('#sdImg');
          m.querySelector('#sdImgBtn').onclick = () => img.click();
          img.onchange = () => { const fl = img.files && img.files[0]; m.querySelector('#sdImgName').textContent = fl ? fl.name : 'Chưa chọn ảnh'; };
          const bind = () => box.querySelectorAll('[data-sd]').forEach(d => d.onclick = () => { sel = +d.dataset.sd; box.querySelectorAll('[data-sd]').forEach(z => { const on = +z.dataset.sd === sel; z.classList.toggle('on', on); z.querySelector('input').checked = on; }); });
          bind();
          // KHO-FIX-2.7: quét tem lô hỏng → chọn đúng dòng tồn; tem không có trong tồn đang xem → báo lô đang ở đâu. Mất tem: tìm và chọn dòng (chọn tay).
          const sh = m.querySelector('#sdScan');
          if (sh) APP.lotTaskScan(sh, { placeholder: 'Quét tem lô cần hủy (hoặc gõ mã lô) rồi Enter', manual: 'Mất tem: tìm và chọn dòng bên dưới (chọn tay).',
            match: d => { const i = all.findIndex(r => r.materialLotId === d.id); return i < 0 ? null : i; },
            take: (i, d, bx) => { const qi2 = m.querySelector('#sdQ'); if (qi2 && qi2.value) { qi2.value = ''; box.innerHTML = list().map(o => opt(o.r, o.i)).join(''); bind(); } const t = box.querySelector(`[data-sd="${i}"]`); if (t) { t.click(); t.scrollIntoView({ block: 'nearest' }); } m.querySelector('#sdQty').focus(); bx.say(`Đã chọn lô <b>${esc(d.lotNumber || '')}</b> – nhập số lượng và lý do hủy`, 'ok'); } });
          const qi = m.querySelector('#sdQ'); if (qi) qi.oninput = () => { box.innerHTML = list(qi.value.trim().toLowerCase()).map(o => opt(o.r, o.i)).join('') || '<div class="muted small" style="padding:10px">Không có dòng khớp</div>'; bind(); };
          m.querySelector('#sdGo').onclick = () => {
            const r = all[sel]; if (!r) return UI.toast('Chọn dòng tồn cần hủy', 'warn');
            const qty = parse(m.querySelector('#sdQty').value), why = m.querySelector('#sdWhy').value.trim();
            if (!(qty > 0)) return UI.toast('Nhập số lượng hủy', 'warn');
            if (qty > r.onHandQuantity) return UI.toast(`Số hủy vượt tồn (${U.num(r.onHandQuantity, 3)})`, 'warn');
            if (why.length < 3) return UI.toast('Nhập lý do hủy', 'warn');
            const file = (m.querySelector('#sdImg').files || [])[0];
            Store.act('StockDisposal/Propose', { json: { warehouseId: r.warehouseId, ingredientId: r.ingredientId, materialLotId: r.materialLotId, storageLocationId: r.storageLocationId, quantity: qty, reason: why, note: m.querySelector('#sdNote').value.trim() || null }, tables: ['ApprovalRequest'] })
              .then(res => {
                if (!res.ok) return;
                const d = res.data || {}; close();
                UI.toast(`Đã gửi đề xuất hủy${d.requestNo ? ' ' + esc(d.requestNo) : ''} – chờ duyệt`, 'ok');
                if (file && d.id) {
                  const fd = new FormData(); fd.append('File', file); fd.append('Category', 'other'); fd.append('Resource', 'ApprovalRequest'); fd.append('RecordId', d.id);
                  Store.act('DocumentFile/Upload', { json: fd, quiet: true }).then(u => { if (!u.ok) UI.toast('Chưa đính kèm được ảnh – đề xuất vẫn đã gửi', 'warn'); });
                }
                if (after) after();
              });
          };
        },
      });
    });
  };

  /** KHO-3.3 (D-182 g, mockup bản 4): Hủy hàng thành mục menu riêng (#/scm-disposal, quyền riêng "Hủy hàng") – link / nút cũ mở thẳng màn. */
  APP.disposalList = (after, tab) => APP.go('scm-disposal' + (tab ? '?tab=' + encodeURIComponent(tab) : ''));

  const FN = APP.FN || (APP.FN = {}), SID = 'scm-disposal';
  if (!FN[SID]) FN[SID] = { extra: true, ph: 'KHO', grp: 'Kho', fn: 'Hủy hàng', id: SID, name: 'Hủy hàng', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  const hmd = v => (v ? `${new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })} ${U.date(v).slice(0, 5)}` : '');
  APP.register(SID, (el, f, p) => {
    f = f || FN[SID];
    const re = () => APP.SCREENS[SID](el, f, {});
    el.innerHTML = APP.header(f, APP.canDispose() ? `<button class="btn primary" id="sdNew">${I('plus')} Đề xuất hủy</button>` : '', { noNote: true, noSub: true })
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="sdBody"><div class="muted small">Đang tải…</div></div></div>';
    const nb = el.querySelector('#sdNew'); if (nb) nb.onclick = () => APP.disposalPropose({}, re);
    Store.query('StockDisposal/GetList', {}).then(x => {
      const body = el.querySelector('#sdBody'); if (!body) return;
      if (!x.ok || !x.data) { body.innerHTML = `<div class="muted">${esc(x.message || 'Không tải được danh sách')}</div>`; return; }
      const items = (x.data.listItem || []).map(r => Object.assign({ Id: r.id }, r));
      const tbl = UI.table(body, {
        rows: items, sort: 'requestedAt', dir: -1,
        cols: [{ k: 'requestNo', label: 'Số phiếu', render: r => `<b>${esc(r.requestNo || '')}</b><div class="small muted">${hmd(r.requestedAt)}</div>`, sortv: r => r.requestedAt || '' },
          { k: 'warehouseName', label: 'Kho' },
          { k: 'ingredientName', label: 'Mặt hàng', render: r => `${esc(r.ingredientName || '')}${r.lotNumber ? `<div class="small muted">Lô ${esc(r.lotNumber)}</div>` : ''}` },
          { k: 'quantity', label: 'Số lượng', num: true, render: r => `${U.num(r.quantity, 3)} ${esc(r.unitName || '')}${r.amount != null ? `<div class="small muted">${U.num(r.amount)} ₫</div>` : ''}` },
          { k: 'reason', label: 'Lý do' },
          { k: 'requestedByName', label: 'Đề xuất' },
          { k: 'status', label: 'Trạng thái', render: r => `<span class="badge ${TONE[r.status] || 'gray'}">${esc(r.statusName || '')}</span>` }],
        actions: r => (r.canConfirm ? `<button class="btn xs primary" data-sdc="${esc(r.id)}">Xác nhận hủy</button>` : '') + (r.canCancel ? `<button class="btn xs" data-sdx="${esc(r.id)}">Rút đề xuất</button>` : ''),
        list2: { item: 'phiếu', unit: 'phiếu', placeholder: 'Tìm số phiếu, mặt hàng, lý do…', tabsEl: el.querySelector('[data-dltabs]'),
          tabs: [{ k: 'Pending', label: 'Chờ duyệt', warn: true, pred: r => r.status === 'Pending' }, { k: 'Approved', label: 'Chờ hủy', warn: true, pred: r => r.status === 'Approved' },
            { k: 'Done', label: 'Đã hủy', pred: r => r.status === 'Done' }, { k: 'all', label: 'Tất cả', pred: () => true }],
          filters: [{ k: 'wh', label: 'Kho', get: r => r.warehouseName || '' }, { k: 'why', label: 'Lý do', get: r => r.reason || '' }] },
        after: root => {
          root.querySelectorAll('[data-sdc]').forEach(b => b.onclick = e => {
            e.stopPropagation(); const r = items.find(z => z.id === b.dataset.sdc);
            // Hủy là việc vật lý đã làm (đổ bỏ) – chưa có API hoàn tác → giữ hộp xác nhận (PROGRESS KHO-3.3 "còn rủi ro").
            UI.confirm(`Đã đổ bỏ <b>${U.num(r.quantity, 3)} ${esc(r.unitName || '')} ${esc(r.ingredientName || '')}</b>${r.lotNumber ? ' (lô ' + esc(r.lotNumber) + ')' : ''}?<br><span class="small muted">Máy chủ ghi sổ hủy và trừ tồn ngay.</span>`,
              () => Store.act('StockDisposal/Confirm', { form: { Id: r.id }, tables: TABLES }).then(z => { if (!z.ok) return; UI.toast(esc((z.res && z.res.responseMessage) || 'Đã hủy và ghi sổ'), 'ok'); re(); }),
              { title: 'Xác nhận hủy hàng', ok: 'Đã hủy – ghi sổ' });
          });
          root.querySelectorAll('[data-sdx]').forEach(b => b.onclick = e => {
            e.stopPropagation(); const r = items.find(z => z.id === b.dataset.sdx);
            Store.act('ApprovalRequest/Cancel', { form: { Id: r.id, Reason: 'Người đề xuất rút lại' }, tables: ['ApprovalRequest'] }).then(z => { if (!z.ok) return; UI.toast('Đã rút đề xuất', 'ok'); re(); });
          });
        },
      });
      const want = p && p.tab ? p.tab : (items.some(r => r.status === 'Approved') && APP.canDispose() ? 'Approved' : items.some(r => r.status === 'Pending') ? 'Pending' : 'all');
      if (tbl.state.tab !== want && APP._restoreList !== SID) { tbl.state.tab = want; tbl.render(); }
    });
  });
})();

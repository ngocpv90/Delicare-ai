/* KHO-2.4b (D-164 g): Đề xuất hủy hàng chung (STOCK_DISPOSAL).
 * Nhân viên của kho chọn dòng tồn (kho · lô) → số lượng ≤ tồn, lý do bắt buộc, ảnh (tùy chọn) → gửi duyệt (chưa ghi sổ).
 * COO duyệt ở Phê duyệt › Đề xuất hủy hàng (#/wf-inbox?type=scm-disposal) → "Chờ hủy" (thẻ việc ở Kho hôm nay / Việc của tôi)
 * → nhân viên kho đổ bỏ thật rồi bấm "Xác nhận hủy" → máy chủ ghi bút toán hủy có giá vốn.
 * Máy chủ: StockDisposal/Propose (JSON) · StockDisposal/GetList · StockDisposal/Confirm (form Id, Note) · ApprovalRequest/Cancel (người gửi rút đề xuất).
 * Dùng chung: Tồn kho (nút đầu trang + nút dòng lô), Kho hôm nay (thẻ "Xác nhận hủy"). */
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

  /** Quyền đề xuất / xác nhận hủy = Sửa ở Kiểm kê hoặc Sổ kho (khớp [Permission] của StockDisposalController). */
  APP.canDispose = () => Store.perm('scm-stockcount').edit === true || Store.perm('scm-inv-txn').edit === true;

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
        body: all.length ? `${pre.materialLotId ? '' : '<input class="input mb" type="search" id="sdQ" placeholder="Tìm nguyên liệu, số lô, kho">'}<div class="sd-pick" id="sdList">${list().map(o => opt(o.r, o.i)).join('')}</div>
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

  /** Danh sách đề xuất hủy (mặc định "Chờ hủy") – Xác nhận hủy (đã đổ bỏ thật) / Rút đề xuất đang chờ duyệt. */
  APP.disposalList = (after, tab) => {
    let cur = tab || 'Approved';
    const draw = (m, close) => {
      Store.query('StockDisposal/GetList', cur === 'all' ? {} : { status: cur }).then(x => {
        const body = m.querySelector('#sdBody'); if (!body) return;
        if (!x.ok || !x.data) { body.innerHTML = `<div class="muted">${esc(x.message || 'Không tải được danh sách')}</div>`; return; }
        const d = x.data, items = d.listItem || [];
        m.querySelectorAll('[data-sdt]').forEach(b => {
          const k = b.dataset.sdt, n = k === 'Approved' ? d.approvedCount : k === 'Pending' ? d.pendingCount : null;
          b.classList.toggle('active', k === cur); b.textContent = b.dataset.lb + (n ? ` (${n})` : '');
        });
        body.innerHTML = items.length ? items.map((r, i) => `<div class="sd-row"><div class="w"><b>${esc(r.ingredientName || '')} – ${U.num(r.quantity, 3)} ${esc(r.unitName || '')}</b>`
          + `<span>${esc(r.warehouseName || '')}${r.lotNumber ? ' · lô ' + esc(r.lotNumber) : ''}${r.amount != null ? ' · ' + U.num(r.amount) + ' đ' : ''}</span>`
          + `<span>Lý do: ${esc(r.reason || '')}</span><span>${esc(r.requestNo || '')} · ${esc(r.requestedByName || '')} · ${U.date(r.requestedAt)}${r.transactionNumber ? ' · sổ ' + esc(r.transactionNumber) : ''}</span></div>`
          + `<span class="badge ${TONE[r.status] || 'gray'}">${esc(r.statusName || '')}</span>`
          + (r.canConfirm ? `<button class="btn primary" data-sdc="${i}">Xác nhận hủy</button>` : '') + (r.canCancel ? `<button class="btn" data-sdx="${i}">Rút đề xuất</button>` : '') + '</div>').join('')
          : `<div class="muted" style="padding:10px 0">${cur === 'Approved' ? 'Không có hàng nào chờ hủy.' : 'Không có đề xuất nào.'}</div>`;
        const reload = () => { draw(m, close); if (after) after(); };
        body.querySelectorAll('[data-sdc]').forEach(b => b.onclick = () => {
          const r = items[+b.dataset.sdc];
          UI.confirm(`Đã đổ bỏ <b>${U.num(r.quantity, 3)} ${esc(r.unitName || '')} ${esc(r.ingredientName || '')}</b>${r.lotNumber ? ' (lô ' + esc(r.lotNumber) + ')' : ''}?<br><span class="small muted">Máy chủ ghi sổ hủy và trừ tồn ngay.</span>`,
            () => Store.act('StockDisposal/Confirm', { form: { Id: r.id }, tables: TABLES }).then(z => { if (!z.ok) return; UI.toast(esc((z.res && z.res.responseMessage) || 'Đã hủy và ghi sổ'), 'ok'); reload(); }),
            { title: 'Xác nhận hủy hàng', ok: 'Đã hủy – ghi sổ' });
        });
        body.querySelectorAll('[data-sdx]').forEach(b => b.onclick = () => {
          const r = items[+b.dataset.sdx];
          UI.confirm(`Rút đề xuất hủy <b>${esc(r.ingredientName || '')}</b>?`, () => Store.act('ApprovalRequest/Cancel', { form: { Id: r.id, Reason: 'Người đề xuất rút lại' }, tables: ['ApprovalRequest'] }).then(z => { if (!z.ok) return; UI.toast('Đã rút đề xuất', 'ok'); reload(); }), { title: 'Rút đề xuất hủy', ok: 'Rút đề xuất' });
        });
      });
    };
    UI.modal({
      title: 'Hủy hàng', size: 'lg', sub: 'Đề xuất được duyệt → đổ bỏ thật → bấm Xác nhận hủy để trừ tồn',
      body: `<div class="sd-chips">${[['Approved', 'Chờ hủy'], ['Pending', 'Chờ duyệt'], ['all', 'Tất cả (90 ngày)']].map(([k, l]) => `<button class="chip" data-sdt="${k}" data-lb="${l}">${l}</button>`).join('')}</div><div id="sdBody"><div class="muted small">Đang tải…</div></div>`,
      foot: `<button class="btn" data-close>Đóng</button>${APP.canDispose() ? '<button class="btn" id="sdNew">Đề xuất hủy mới</button>' : ''}`,
      onMount: (m, close) => {
        m.querySelectorAll('[data-sdt]').forEach(b => b.onclick = () => { cur = b.dataset.sdt; draw(m, close); });
        const nb = m.querySelector('#sdNew'); if (nb) nb.onclick = () => { close(); APP.disposalPropose({}, after); };
        draw(m, close);
      },
    });
  };
})();

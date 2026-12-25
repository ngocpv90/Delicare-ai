/* MH-1.8 (D-217 i, j – mockup docs/frontend-handoff/assets/mua-hang-theo-chuoi bản 6): Đề nghị mua hàng của kho.
 * - Kho chủ động lập (APP.storeReq.form): mặt hàng · số lượng (không điền sẵn) · ngày cần (bắt buộc) · ghi chú; không NCC / giá → PurchaseRequest/Create (Nháp).
 * - Cảnh báo dưới ngưỡng an toàn chỉ là cảnh báo (không soạn sẵn đề nghị); đang về ghi bên cạnh.
 * - Việc kho hôm nay › Đề nghị mua (APP.storeReq.whTab): cảnh báo + đề nghị của kho với trạng thái theo chuỗi (Chờ kinh doanh → Chờ CEO duyệt → CEO đã duyệt → Đang về → Đã nhận / Từ chối).
 * - Mua hàng › Đề nghị từ kho (APP.storeReq.salesTab): kinh doanh tiếp nhận – Đưa vào phiếu mua (bảng Lập phiếu, src=req) hoặc Từ chối + lý do (báo lại người gửi).
 * API: PurchaseRequest/GetStoreRequests · RejectStoreRequest · Create. */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc;
  const TONE = { WAIT_SALES: 'orange', WAIT_CEO: 'blue', CEO_APPROVED: 'green', INCOMING: 'green', RECEIVED: 'gray', REJECTED: 'red', CEO_REJECTED: 'red' };
  const dm = v => (v ? U.date(v).slice(0, 5) : '');
  const today = () => U.day(Store.ctx.date || new Date());
  const parse = s => { let t = String(s == null ? '' : s).trim().replace(/\s/g, ''); if (!t) return null; if (t.includes(',')) t = t.replace(/\./g, '').replace(',', '.'); else if (/^\d{1,3}(\.\d{3})+$/.test(t)) t = t.replace(/\./g, ''); const n = Number(t); return isFinite(n) ? n : NaN; };

  if (!document.getElementById('srStyle')) {
    const s = document.createElement('style'); s.id = 'srStyle';
    s.textContent = `.sr-warn{border:1px solid #F3D3B0;background:#FFF8F0;border-radius:10px;padding:10px 14px;margin:0 0 12px}.sr-warn h3{font-size:14px;margin:0 0 6px;color:#B54708}
.sr-warn ul{margin:0;padding-left:18px;font-size:13px}.sr-warn li{margin:2px 0}.sr-sub{font-size:12px;color:#6b7a70}.sr-bar{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin:0 0 10px}
.sr-bar .grow{flex:1}.sr-ck{display:inline-flex;align-items:center;justify-content:center;width:44px;height:44px;margin:-10px 0 -10px -8px;cursor:pointer}
.sr-form td{vertical-align:middle}.sr-form input.input{min-height:36px}.sr-reason{font-size:12px;color:var(--net-red-t,#A12B1F)}`;
    document.head.appendChild(s);
  }

  const load = opt => Store.act('PurchaseRequest/GetStoreRequests', { json: opt || {}, quiet: true, tables: [] });

  /** Cảnh báo dưới ngưỡng an toàn (chỉ đọc). */
  function warnBox(list, max) {
    if (!list || !list.length) return '';
    const shown = list.slice(0, max || 6);
    return `<div class="sr-warn"><h3>${I('alert')} ${U.num(list.length)} mặt hàng dưới ngưỡng an toàn</h3><ul>${shown.map(r => `<li><b>${esc(r.ingredientName || '')}</b>: còn ${U.num(r.quantity, 2)} ${esc(r.unitName || '')} / ngưỡng ${U.num(r.minimumStock, 2)}${r.incomingQuantity ? ` · <span class="sr-sub">đang về ${U.num(r.incomingQuantity, 2)}${r.orderedDetail ? ' – ' + esc(r.orderedDetail) : ''}</span>` : ''}</li>`).join('')}</ul>${list.length > shown.length ? `<div class="sr-sub">… và ${U.num(list.length - shown.length)} mặt hàng khác</div>` : ''}<div class="sr-sub" style="margin-top:4px">Chỉ cảnh báo – còn hiện đến khi tồn thực đạt ngưỡng. Cần mua thì lập đề nghị.</div></div>`;
  }

  // ------------------------------------------------------------------ form đề nghị của kho
  /** opts.ings = [{ ingredientId, name, unitId, unitName }] thêm sẵn dòng (số để trống); opts.done = gọi lại sau khi lưu. */
  function form(opts) {
    opts = opts || {};
    const lines = (opts.ings || []).map(x => ({ ingredientId: x.ingredientId, name: x.name || '', unitId: x.unitId || null, unitName: x.unitName || '', q: '' }));
    Promise.all([Store.ensure('Ingredient'), Store.ensure('UnitMeasure')]).then(() => {
      const all = Store.rows('Ingredient').filter(r => (!r.Status || r.Status === 'Active') && String(r.ProcessState || 'RAW').toUpperCase() !== 'COOKED');
      const byLabel = {}; all.forEach(r => { byLabel[(r.Name || '') + ' · ' + (r.Code || '')] = r; });
      const unitName = id => (id ? Store.label('UnitMeasure', Store.rows('UnitMeasure').find(u => u.Id === id) || {}) : '');
      UI.modal({
        title: 'Đề nghị mua hàng', size: 'lg', sub: 'Kho chủ động lập khi cần – kinh doanh tiếp nhận, đưa vào phiếu mua hoặc từ chối kèm lý do',
        body: `<div class="table-wrap"><table class="table dc-table sr-form"><thead><tr><th>Mặt hàng</th><th class="num">Số lượng</th><th>Đơn vị</th><th></th></tr></thead><tbody id="srRows"></tbody></table></div>
          <div class="field mt"><label>Thêm mặt hàng</label><input class="input" id="srAdd" list="srIngs" placeholder="Gõ tên hoặc mã mặt hàng…" autocomplete="off"><datalist id="srIngs">${Object.keys(byLabel).map(k => `<option value="${esc(k)}">`).join('')}</datalist></div>
          <div class="row-flex mt" style="gap:12px;flex-wrap:wrap"><div class="field" style="max-width:220px"><label>Ngày cần hàng <span class="req">*</span></label><input type="date" class="input" id="srNeed" min="${today()}"></div>
          <div class="field" style="flex:1;min-width:220px"><label>Ghi chú</label><input class="input" id="srNote" placeholder="Vd: hàng tồn hỏng, bếp báo dùng nhiều hơn…"></div></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="srSave">Gửi đề nghị</button>',
        onMount: (m, close) => {
          const draw = () => {
            m.querySelector('#srRows').innerHTML = lines.map((l, i) => `<tr><td><b>${esc(l.name)}</b></td><td class="num"><input class="input" inputmode="decimal" data-sq="${i}" value="${esc(l.q)}" placeholder="Nhập số" style="width:120px;text-align:right" aria-label="Số lượng ${esc(l.name)}"></td><td>${esc(l.unitName || unitName(l.unitId))}</td><td><button type="button" class="btn sm" data-sx="${i}" aria-label="Bỏ dòng">✕</button></td></tr>`).join('')
              || '<tr><td colspan="4" class="muted">Chưa có mặt hàng – gõ tên ở ô bên dưới để thêm</td></tr>';
            m.querySelectorAll('[data-sq]').forEach(n => n.oninput = () => { lines[+n.dataset.sq].q = n.value; });
            m.querySelectorAll('[data-sx]').forEach(b => b.onclick = () => { lines.splice(+b.dataset.sx, 1); draw(); });
          };
          const add = m.querySelector('#srAdd');
          add.oninput = () => {
            const r = byLabel[add.value]; if (!r) return;
            add.value = '';
            if (lines.some(l => l.ingredientId === r.Id)) return UI.toast('Mặt hàng đã có trong đề nghị – sửa số ở dòng đó', 'warn');
            lines.push({ ingredientId: r.Id, name: r.Name || '', unitId: r.BaseUnitId || null, unitName: '', q: '' }); draw();
            setTimeout(() => { const q = [...m.querySelectorAll('[data-sq]')].pop(); if (q) q.focus(); }, 50);
          };
          draw();
          m.querySelector('#srSave').onclick = () => {
            if (!lines.length) return UI.toast('Thêm ít nhất một mặt hàng', 'warn');
            const bad = lines.find(l => !(parse(l.q) > 0)); if (bad) return UI.toast(`Nhập số lượng cho ${esc(bad.name)}`, 'warn');
            const need = m.querySelector('#srNeed').value; if (!need) return UI.toast('Chọn ngày cần hàng', 'warn');
            const note = m.querySelector('#srNote').value.trim();
            Store.act('PurchaseRequest/Create', { json: { note: note || 'Đề nghị của kho', submit: false, requiredDate: need, listLine: lines.map(l => ({ ingredientId: l.ingredientId, quantity: parse(l.q), unitId: l.unitId, requiredDate: need })) }, tables: ['PurchaseRequest', 'PurchaseRequestLine'] })
              .then(r => {
                if (!r.ok) return;
                close();
                const no = r.data && r.data.purchaseRequest && (r.data.purchaseRequest.requestNumber || r.data.purchaseRequest.requestNo);
                UI.toast(`Đã gửi đề nghị mua${no ? ' ' + esc(no) : ''} – chờ kinh doanh tiếp nhận`, 'ok');
                if (opts.done) opts.done();
              });
          };
        },
      });
    });
  }

  // ------------------------------------------------------------------ bảng đề nghị (dùng chung kho / kinh doanh)
  function table(rows, o) {
    if (!rows.length) return `<div class="muted pm-pad">${o.empty || 'Chưa có đề nghị mua nào'}</div>`;
    return `<div class="table-wrap"><table class="dt"><thead><tr>${o.pick ? '<th style="width:40px"></th>' : ''}<th>Số đề nghị</th><th>Mặt hàng</th><th class="r">Số lượng</th><th>Ngày cần</th><th>Người lập</th><th>Trạng thái</th>${o.act ? '<th></th>' : ''}</tr></thead><tbody>`
      + rows.map(r => `<tr>${o.pick ? `<td>${r.canReject ? `<label class="sr-ck"><input type="checkbox" data-sl="${r.lineId}" aria-label="Chọn ${esc(r.ingredientName || '')}"></label>` : ''}</td>` : ''}
        <td><b>${esc(r.requestNumber || '')}</b><div class="sr-sub">${esc(U.dt ? U.dt(r.createdDate) : dm(r.createdDate))}</div></td>
        <td><b>${esc(r.ingredientName || '')}</b>${r.note ? `<div class="sr-sub">${esc(r.note)}</div>` : ''}</td>
        <td class="r num">${U.num(r.quantity, 2)} ${esc(r.unitName || '')}</td>
        <td>${r.requiredDate ? esc(U.date(r.requiredDate)) : '<span class="tag orange">Chưa có ngày</span>'}</td>
        <td>${esc(r.requesterName || '')}</td>
        <td>${UI.tag(r.statusName, TONE[r.status] || 'gray')}${r.slipNumber ? `<div class="sr-sub">Phiếu ${esc(r.slipNumber)}</div>` : ''}${r.reason ? `<div class="sr-reason">Lý do: ${esc(r.reason)}</div>` : ''}</td>
        ${o.act ? `<td>${r.canReject ? `<button type="button" class="btn sm" data-srx="${r.requestId}" data-srl="${r.lineId}">Từ chối</button>` : ''}</td>` : ''}</tr>`).join('') + '</tbody></table></div>';
  }

  // ------------------------------------------------------------------ Việc kho hôm nay › Đề nghị mua
  function whTab(box, opt) {
    opt = opt || {};
    box.innerHTML = '<div class="muted small">Đang tải…</div>';
    const canAdd = Store.perm('scm-purchase').add === true || Store.perm('scm-stockcount').add === true;
    load({ status: 'ALL', includeBelow: true }).then(x => {
      if (!box.isConnected) return;
      if (!x.ok) { box.innerHTML = `<div class="muted">${esc(x.message || 'Không tải được đề nghị mua')}</div>`; return; }
      const d = x.data || {};
      box.innerHTML = warnBox(d.listBelow, 8)
        + `<div class="sr-bar"><span class="grow sr-sub">Đề nghị của kho 30 ngày gần nhất và mọi đề nghị còn chờ – trạng thái cập nhật theo phiếu mua / đơn mua.</span>${canAdd ? `<button class="btn primary" id="srNew">${I('plus')} Lập đề nghị mua</button>` : ''}</div>`
        + table(d.listRow || [], { empty: 'Kho chưa gửi đề nghị mua nào' });
      const nb = box.querySelector('#srNew'); if (nb) nb.onclick = () => form({ done: () => whTab(box, opt) });
      if (opt.count) opt.count((d.listBelow || []).length);
    });
  }

  // ------------------------------------------------------------------ Mua hàng › Đề nghị từ kho
  function salesTab(el, tool, body, onChange) {
    tool.innerHTML = '';
    body.innerHTML = '<div class="muted pm-pad">Đang tải…</div>';
    const p = Store.perm('scm-purchase');
    load({ status: 'ALL', includeBelow: true }).then(x => {
      if (!body.isConnected) return;
      if (!x.ok) { body.innerHTML = `<div class="pm-pad muted">${esc(x.message || 'Không tải được đề nghị từ kho')}</div>`; return; }
      const d = x.data || {}, rows = d.listRow || [], wait = rows.filter(r => r.canReject);
      body.innerHTML = `<div class="pm-pad">${warnBox(d.listBelow, 5)}`
        + `<div class="sr-bar"><span class="grow sr-sub">${U.num(wait.length)} dòng chờ kinh doanh tiếp nhận · không cộng trùng với phần thiếu theo suất (lấy số lớn hơn)</span>${p.add !== false && wait.length ? `<button class="btn primary" id="srToSlip" disabled>Đưa vào phiếu mua</button><button class="btn" id="srRej" disabled>Từ chối</button>` : ''}</div>`
        + table(rows, { pick: p.add !== false || p.edit !== false, act: p.edit !== false, empty: 'Kho chưa gửi đề nghị mua nào' }) + '</div>';
      const picked = () => [...body.querySelectorAll('[data-sl]:checked')].map(c => rows.find(r => r.lineId === c.dataset.sl)).filter(Boolean);
      const sync = () => { const n = picked().length; ['#srToSlip', '#srRej'].forEach(s => { const b = body.querySelector(s); if (b) { b.disabled = !n; b.textContent = (s === '#srToSlip' ? 'Đưa vào phiếu mua' : 'Từ chối') + (n ? ` (${n})` : ''); } }); };
      body.querySelectorAll('[data-sl]').forEach(c => c.onchange = sync);
      const reject = (sel) => {
        const byReq = {}; sel.forEach(r => (byReq[r.requestId] = byReq[r.requestId] || []).push(r.lineId));
        UI.confirm(`Từ chối ${U.num(sel.length)} dòng đề nghị của kho? Người gửi sẽ nhận lý do.`, reason => {
          if (!reason || reason.trim().length < 3) return UI.toast('Ghi lý do từ chối (ít nhất 3 ký tự)', 'warn');
          Object.keys(byReq).reduce((pr, id) => pr.then(ok => ok && Store.act('PurchaseRequest/RejectStoreRequest', { json: { id, listLineId: byReq[id], reason }, tables: ['PurchaseRequest', 'PurchaseRequestLine'] }).then(r => r.ok)), Promise.resolve(true))
            .then(ok => { if (ok) UI.toast('Đã từ chối – đã báo người gửi', 'ok'); salesTab(el, tool, body, onChange); if (onChange) onChange(); });
        }, { ok: 'Từ chối', danger: true, input: 'Lý do từ chối', required: true, placeholder: 'Vd: tồn đủ dùng đến thứ 5, đã có đơn đang về…' });
      };
      body.querySelectorAll('[data-srx]').forEach(b => b.onclick = () => reject(rows.filter(r => r.lineId === b.dataset.srl)));
      const rb = body.querySelector('#srRej'); if (rb) rb.onclick = () => { const s = picked(); if (s.length) reject(s); };
      const tb = body.querySelector('#srToSlip');
      if (tb) tb.onclick = () => {
        const s = picked(); if (!s.length) return;
        const go = day => APP.go('scm-purchase?view=new&src=req&rq=' + s.map(r => r.lineId).join(',') + (day ? '&d=' + day : ''));
        if (s.every(r => r.requiredDate)) return go(null);
        // Đề nghị Nháp cũ chưa có ngày cần: chọn ngày khi đưa vào phiếu – không tự sửa dữ liệu đề nghị.
        UI.modal({ title: 'Chọn ngày giao', size: 'sm', body: `<p style="margin-top:0">${U.num(s.filter(r => !r.requiredDate).length)} dòng đề nghị cũ chưa có ngày cần – chọn ngày giao cho các dòng này.</p><div class="field"><label>Ngày giao <span class="req">*</span></label><input type="date" class="input" id="srDay" min="${today()}"></div>`,
          foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="srDayOk">Tiếp tục</button>',
          onMount: (m, close) => m.querySelector('#srDayOk').onclick = () => { const v = m.querySelector('#srDay').value; if (!v) return UI.toast('Chọn ngày giao', 'warn'); close(); go(v); } });
      };
    });
  }

  APP.storeReq = { form, whTab, salesTab, load, warnBox };
})();

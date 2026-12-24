/* KHO-2.5 (D-164 f, l – GAP-SCB-08; mockup docs/frontend-handoff/assets/quan-ly-kho): Quản lý Kho › Chuyển kho (#/scm-transfer).
 * Phiếu 2 bước: kho đi soạn (quét tem / chọn hàng) → Xuất chuyển (trừ kho đi, hàng "Đang chuyển") → kho đến cân → Nhận chuyển (chênh = hao hụt vận chuyển).
 * Danh sách (lọc trạng thái, kho, tìm) + trang chi tiết toàn màn (D-80) khi mở ?id=. API: StockTransfer/GetList · GetDetail · GetWarehouses · Create ·
 * SaveLine · RemoveLine · Ship · Receive · Cancel. APP.transferReceive(id, done) mở thẳng hộp Nhận chuyển / Nhận lại (thẻ việc Kho hôm nay,
 * Kho bảo quản hôm nay). Kho bảo quản trả hàng nguyên bao về Kho từ Nhận dư (kstore.js – ReturnToMain). */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'scm-transfer', TABLES = ['InventoryBalance', 'InventoryTransaction', 'MaterialLot'];
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'KHO', grp: 'Kho', fn: 'Chuyển kho', id: ID, name: 'Chuyển kho', types: ['LS', 'CR'], table: null, rel: [], st: 'MAPPED', note: '' };
  const ST_ORDER = ['InTransit', 'Draft', 'Received', 'Cancelled'], stVi = v => UI.statusVi('StockTransfer', 'Status', v) || v;
  const st = { id: null, rows: [], tbl: null };
  const parse = v => { let t = String(v == null ? '' : v).trim().replace(/\s/g, ''); if (!t) return null; t = t.includes(',') ? t.replace(/\./g, '').replace(',', '.') : t; const n = Number(t); return isFinite(n) ? n : null; };
  const dhm = v => (v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) + ' ' + U.date(v).slice(0, 5) : '');
  const route = x => `${esc(x.fromWarehouseName || '')} <span class="muted">→</span> ${esc(x.toWarehouseName || '')}`;
  const kindTag = x => (x.kind === 'RETURN' ? ' <span class="badge orange">Trả về Kho</span>' : '');

  if (!document.getElementById('tfStyle')) {
    const s = document.createElement('style'); s.id = 'tfStyle';
    s.textContent = `.tf-scan{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.tf-scan .input{flex:1;min-width:200px}
.tf-head{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:10px}.tf-head label{display:block;font-size:12px;color:#6b7a70}.tf-head b{font-size:14px}
.tf-q{width:110px;min-height:40px;text-align:right}.tf-ok{background:#EFF5E5}
@media(max-width:820px){.tf-head{grid-template-columns:repeat(2,minmax(0,1fr))}.tf-q{width:90px}}`;
    document.head.appendChild(s);
  }

  // ---------------------------------------------------------------- Nhận chuyển / Nhận lại
  function receive(id, done) {
    Store.query('StockTransfer/GetDetail', { id }).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được phiếu chuyển'), 'err');
      const d = x.data, lines = d.listLine || [], back = d.kind === 'RETURN';
      if (d.status !== 'InTransit') { UI.toast(`Phiếu ${esc(d.transferNumber || '')} không còn chờ nhận`, 'warn'); return done && done(); }
      UI.modal({
        title: `${back ? 'Nhận lại' : 'Nhận chuyển'} ${esc(d.transferNumber || '')}`, size: 'lg',
        sub: `${route(d)} · ${esc(d.shippedByName || '')} xuất ${dhm(d.shippedAt)}`,
        body: `<div class="card panel mb" id="tfRcvScan"></div>`
          + `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Mặt hàng</th><th>Lô · hạn</th><th class="num">Số xuất</th><th class="num">Số nhận</th></tr></thead><tbody>`
          + lines.map((l, i) => `<tr data-row="${i}"><td><b>${esc(l.ingredientName || '')}</b></td><td>${esc(l.lotNumber || '')}${l.expiryDate ? ' · ' + U.date(l.expiryDate) : ''}</td>`
            + `<td class="num">${U.num(l.shippedQuantity, 3)} ${esc(l.unitName || '')}</td><td class="num"><input class="input tf-q" data-r="${i}" inputmode="decimal" value="${U.num(l.shippedQuantity, 3)}"></td></tr>`).join('')
          + '</tbody></table></div><div class="small muted mt">Số điền sẵn = số đã xuất. Cân thiếu thì sửa số nhận – phần chênh ghi hao hụt vận chuyển.</div>',
        foot: `<button class="btn" data-close>Để sau</button><button class="btn primary" id="tfRcv">${back ? 'Nhận lại vào Kho' : 'Nhận vào kho'}</button>`,
        onMount: (m, close) => {
          // KHO-FIX-2.6: ô quét dùng chung (camera / máy quét / gõ mã) – tem có trong phiếu → tô dòng, con trỏ vào ô số nhận.
          const box = APP.lotScanBox(m.querySelector('#tfRcvScan'), raw => {
            const code = String(raw || '').trim().toUpperCase();
            const i = lines.findIndex(l => code && l.lotNumber && code.includes(l.lotNumber.toUpperCase()));
            if (i < 0) return box.say('Tem này không có trong phiếu chuyển', 'warn');
            const tr = m.querySelector(`[data-row="${i}"]`); tr.classList.add('tf-ok'); tr.scrollIntoView({ block: 'nearest' });
            box.say(`Đã thấy <b>${esc(lines[i].ingredientName || '')}</b> · ${esc(lines[i].lotNumber || '')} – cân thiếu thì sửa số nhận`, 'ok');
          }, { placeholder: 'Quét tem lô để đánh dấu đã thấy hàng' });
          m.querySelector('#tfRcv').onclick = () => {
            const list = [];
            for (let i = 0; i < lines.length; i++) {
              const v = parse(m.querySelector(`[data-r="${i}"]`).value);
              if (v == null || v < 0) return UI.toast('Nhập số nhận (0 nếu không nhận được)', 'warn');
              if (v > lines[i].shippedQuantity) return UI.toast(`${esc(lines[i].ingredientName)}: số nhận lớn hơn số xuất`, 'warn');
              list.push({ lineId: lines[i].id, receivedQuantity: v });
            }
            const loss = list.filter((r, i) => r.receivedQuantity < lines[i].shippedQuantity).length;
            const go = () => Store.act('StockTransfer/Receive', { json: { id: d.id, listLine: list }, tables: TABLES }).then(r => {
              if (!r.ok) return; close(); UI.toast(esc((r.res && r.res.responseMessage) || 'Đã nhận'), 'ok'); if (done) done();
            });
            if (loss) return UI.confirm(`${loss} dòng nhận thiếu – phần chênh ghi <b>hao hụt vận chuyển</b>.`, go, { title: 'Nhận thiếu', ok: 'Đồng ý' });
            go();
          };
        },
      });
    });
  }
  APP.transferReceive = receive;

  // ---------------------------------------------------------------- Tạo phiếu
  function create(rerender) {
    Store.query('StockTransfer/GetWarehouses').then(x => {
      const whs = x.list || [], mine = whs.filter(w => w.inScope);
      if (!mine.length) return UI.toast('Chưa có kho nào trong phạm vi của anh/chị', 'warn');
      const opt = (list, sel) => list.map(w => `<option value="${esc(w.id)}" ${w.id === sel ? 'selected' : ''}>${esc(w.name || w.code || '')}</option>`).join('');
      const from0 = (st.wh && mine.some(w => w.id === st.wh) ? st.wh : mine[0].id);
      UI.modal({
        title: 'Tạo phiếu chuyển kho', size: 'sm',
        body: `<div class="field"><label>Từ kho <span class="req">*</span></label><select class="input" id="tfFrom">${opt(mine, from0)}</select></div>`
          + `<div class="field"><label>Đến kho <span class="req">*</span></label><select class="input" id="tfTo"></select></div>`
          + `<div class="field"><label>Ghi chú</label><input class="input" id="tfNote" maxlength="500"></div>`
          + '<div class="small muted">Tạo xong quét tem từng lô cần chuyển, rồi bấm Xuất chuyển.</div>',
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="tfNew">Tạo phiếu</button>',
        onMount: (m, close) => {
          const from = m.querySelector('#tfFrom'), to = m.querySelector('#tfTo');
          const fillTo = () => { to.innerHTML = opt(whs.filter(w => w.id !== from.value)); };
          from.onchange = fillTo; fillTo();
          m.querySelector('#tfNew').onclick = () => Store.act('StockTransfer/Create', { json: { fromWarehouseId: from.value, toWarehouseId: to.value, note: m.querySelector('#tfNote').value.trim() || null, listLine: [] } })
            .then(r => { if (!r.ok) return; close(); st.id = r.data; rerender(); });
        },
      });
    });
  }

  // ---------------------------------------------------------------- Chọn hàng (không có tem)
  function pick(d, rerender) {
    Store.query('InventoryBalance/GetByLot', { warehouseId: d.fromWarehouseId }).then(x => {
      const rows = (x.list || []).filter(r => r.availableQuantity > 0 && !r.blockReason);
      if (!rows.length) return UI.toast('Kho đi không còn hàng xuất được', 'warn');
      UI.modal({
        title: 'Chọn hàng chuyển', size: 'lg', sub: esc(d.fromWarehouseName || ''),
        body: `<input class="input mb" id="tfPq" placeholder="Tìm nguyên liệu / lô…"><div class="table-wrap" style="max-height:55vh;overflow:auto"><table class="table dc-table"><thead><tr><th>Mặt hàng</th><th>Lô · hạn</th><th class="num">Khả dụng</th><th class="num">Số chuyển</th></tr></thead><tbody>`
          + rows.map((r, i) => `<tr data-pr="${i}" data-s="${esc(((r.ingredientName || '') + ' ' + (r.lotNumber || '')).toLowerCase())}"><td><b>${esc(r.ingredientName || '')}</b></td><td>${esc(r.lotNumber || 'Không lô')}${r.expiryDate ? ' · ' + U.date(r.expiryDate) : ''}</td>`
            + `<td class="num">${U.num(r.availableQuantity, 3)} ${esc(r.unitName || '')}</td><td class="num"><input class="input tf-q" data-p="${i}" inputmode="decimal"></td></tr>`).join('')
          + '</tbody></table></div>',
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="tfPick">Thêm vào phiếu</button>',
        onMount: (m, close) => {
          m.querySelector('#tfPq').oninput = e => { const q = e.target.value.trim().toLowerCase(); m.querySelectorAll('[data-pr]').forEach(tr => tr.classList.toggle('hide', !!q && !tr.dataset.s.includes(q))); };
          m.querySelector('#tfPick').onclick = () => {
            const adds = [];
            for (let i = 0; i < rows.length; i++) {
              const v = parse(m.querySelector(`[data-p="${i}"]`).value);
              if (v == null || v === 0) continue;
              if (v < 0 || v > rows[i].availableQuantity) return UI.toast(`${esc(rows[i].ingredientName)}: số chuyển phải từ 0 tới ${U.num(rows[i].availableQuantity, 3)}`, 'warn');
              adds.push({ id: d.id, ingredientId: rows[i].ingredientId, lotId: rows[i].materialLotId || '', quantity: v });
            }
            if (!adds.length) return UI.toast('Nhập số chuyển cho ít nhất một dòng', 'warn');
            adds.reduce((p, a) => p.then(ok => ok && Store.act('StockTransfer/SaveLine', { form: a }).then(r => r.ok)), Promise.resolve(true))
              .then(() => { close(); rerender(); });
          };
        },
      });
    });
  }

  // ---------------------------------------------------------------- Trang chi tiết
  function detail(el, f, rerender) {
    // DMTC-4.9: Danh sách → về đúng tab / lọc / trang (UI.table khôi phục khi APP._restoreList = màn); ‹ n / N › theo danh sách đang lọc (UI._nav) + phím ← →.
    const back = () => { st.id = null; APP._restoreList = ID; APP._dpNav = null; rerender(); };
    const nv = APP.D360 && APP.D360.navOf ? APP.D360.navOf(ID, st.id) : null;
    const go = to => { if (to) { st.id = to; rerender(); } };
    const navHtml = nv ? `<div class="dp-nav"><button class="btn sm icon" data-tfgo="${esc(nv.prev || '')}" ${nv.prev ? '' : 'disabled'} title="Phiếu trước (←)" aria-label="Phiếu trước">‹</button>`
      + `<span class="small muted">${nv.i + 1} / ${nv.n}</span><button class="btn sm icon" data-tfgo="${esc(nv.next || '')}" ${nv.next ? '' : 'disabled'} title="Phiếu sau (→)" aria-label="Phiếu sau">›</button></div>` : '';
    el.innerHTML = APP.header(f, '<button class="btn" id="tfBack">← Danh sách phiếu</button>' + navHtml, { noNote: true }) + '<div id="tfBody"><div class="muted small">Đang tải…</div></div>';
    el.querySelector('#tfBack').onclick = back;
    el.querySelectorAll('[data-tfgo]').forEach(b => b.onclick = () => go(b.dataset.tfgo));
    APP._dpNav = nv ? { el, page: ID, prev: nv.prev, next: nv.next } : null;
    Store.query('StockTransfer/GetDetail', { id: st.id }).then(x => {
      if (!el.isConnected) return;
      const body = el.querySelector('#tfBody'); if (!body) return;   // đã rời màn trước khi tải xong (#content dùng chung) – DMTC-4.13
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được phiếu chuyển')}</div>`; return; }
      const d = x.data, lines = d.listLine || [], draft = d.status === 'Draft', transit = d.status === 'InTransit', done = d.status === 'Received';
      let html = `<div class="card panel mb"><div class="spread mb" style="flex-wrap:wrap;gap:8px"><div><b style="font-size:18px">${esc(d.transferNumber || '')}</b> ${UI.badge(d.status, 'StockTransfer', 'Status')}${kindTag(d)}`
        + `<div class="small muted">${route(d)}</div></div><div class="heading-actions" style="display:flex;gap:8px;flex-wrap:wrap">`
        + (draft && d.canEdit ? `<button class="btn primary" id="tfShip" ${lines.length ? '' : 'disabled'}>Xuất chuyển</button>` : '')
        + (transit && d.canReceive ? `<button class="btn primary" id="tfRcvBtn">${d.kind === 'RETURN' ? 'Nhận lại' : 'Nhận chuyển'}</button>` : '')
        + (d.canEdit ? `<button class="btn" id="tfCancel">Hủy phiếu</button>` : '') + '</div></div>'
        + `<div class="tf-head"><div><label>Người lập</label><b>${esc(d.createdByName || '–')}</b><div class="small muted">${dhm(d.createdDate)}</div></div>`
        + `<div><label>Xuất chuyển</label><b>${esc(d.shippedByName || '–')}</b><div class="small muted">${dhm(d.shippedAt)}</div></div>`
        + `<div><label>Nhận</label><b>${esc(d.receivedByName || '–')}</b><div class="small muted">${dhm(d.receivedAt)}</div></div>`
        + `<div><label>Hao hụt vận chuyển</label><b>${done ? (d.lossValue ? U.num(d.lossValue) + ' đ' : 'Không') : '–'}</b></div></div>`
        + (d.note ? `<div class="small mt">${esc(d.note)}</div>` : '') + '</div>';
      if (draft && d.canEdit) {
        html += `<div class="card panel mb"><div id="tfScan"></div><div class="mt"><button class="btn" id="tfPickBtn">Chọn hàng không có tem</button></div></div>`;
      }
      html += `<div class="card panel"><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Mặt hàng</th><th>Lô · hạn</th><th class="num">Số xuất</th>`
        + (draft ? '<th class="num">Còn ở kho đi</th>' : '<th class="num">Số nhận</th><th class="num">Hao hụt</th>') + (draft && d.canEdit ? '<th></th>' : '') + '</tr></thead><tbody>'
        + (lines.length ? lines.map((l, i) => `<tr><td><b>${esc(l.ingredientName || '')}</b></td><td>${esc(l.lotNumber || 'Chọn lô khi xuất (hạn gần trước)')}${l.expiryDate ? ' · ' + U.date(l.expiryDate) : ''}</td>`
          + `<td class="num">${draft && d.canEdit ? `<input class="input tf-q" data-q="${i}" inputmode="decimal" value="${U.num(l.shippedQuantity, 3)}">` : U.num(l.shippedQuantity, 3)} ${esc(l.unitName || '')}</td>`
          + (draft ? `<td class="num ${l.availableQuantity < l.shippedQuantity ? 'text-danger' : ''}">${U.num(l.availableQuantity || 0, 3)}</td>`
            : `<td class="num">${l.receivedQuantity == null ? '–' : U.num(l.receivedQuantity, 3)}</td><td class="num">${l.lossQuantity ? `<span class="badge red">${U.num(l.lossQuantity, 3)}</span>` : '–'}</td>`)
          + (draft && d.canEdit ? `<td><button class="btn xs danger" data-rm="${esc(l.id)}">Bỏ</button></td>` : '') + '</tr>').join('')
          : `<tr><td colspan="5" class="muted">Chưa có hàng – quét tem lô hoặc bấm "Chọn hàng không có tem".</td></tr>`)
        + '</tbody></table></div></div>';
      body.innerHTML = html;
      const reload = () => detail(el, f, rerender);
      const scan = body.querySelector('#tfScan');
      // KHO-FIX-2.6: ô quét dùng chung – quét tem lô (camera / máy quét / gõ mã) → lấy toàn bộ số còn của lô.
      if (scan) {
        const box = APP.lotScanBox(scan, code => Store.act('StockTransfer/SaveLine', { form: { id: d.id, code }, quiet: true }).then(r => {
          if (!r.ok) return box.say(esc(r.message || 'Không thêm được lô này'), 'err');
          UI.toast(esc((r.res && r.res.responseMessage) || 'Đã thêm lô vào phiếu'), 'ok'); reload();
        }), { placeholder: 'Quét tem lô (hoặc gõ mã lô) rồi Enter – lấy toàn bộ số còn của lô' });
      }
      const pb = body.querySelector('#tfPickBtn'); if (pb) pb.onclick = () => pick(d, reload);
      body.querySelectorAll('[data-q]').forEach(inp => inp.onchange = () => {
        const l = lines[+inp.dataset.q], v = parse(inp.value);
        if (v == null || v <= 0) { inp.value = U.num(l.shippedQuantity, 3); return UI.toast('Số chuyển phải lớn hơn 0', 'warn'); }
        Store.act('StockTransfer/SaveLine', { form: { id: d.id, lineId: l.id, quantity: v } }).then(r => reload());
      });
      body.querySelectorAll('[data-rm]').forEach(b => b.onclick = () => Store.act('StockTransfer/RemoveLine', { form: { lineId: b.dataset.rm } }).then(r => { if (r.ok) reload(); }));
      const ship = body.querySelector('#tfShip');
      if (ship) ship.onclick = () => UI.confirm(`Xuất chuyển <b>${lines.length}</b> dòng sang <b>${esc(d.toWarehouseName || '')}</b>? Hàng trừ khỏi ${esc(d.fromWarehouseName || '')} ngay, chờ bên nhận cân và bấm nhận.`,
        () => Store.act('StockTransfer/Ship', { form: { id: d.id }, tables: TABLES }).then(r => { if (!r.ok) return; UI.toast(esc((r.res && r.res.responseMessage) || 'Đã xuất chuyển'), 'ok'); reload(); }), { title: 'Xuất chuyển', ok: 'Xuất chuyển' });
      const rb = body.querySelector('#tfRcvBtn'); if (rb) rb.onclick = () => receive(d.id, reload);
      const cb = body.querySelector('#tfCancel');
      if (cb) cb.onclick = () => UI.confirm(transit ? `Hủy phiếu <b>${esc(d.transferNumber || '')}</b>? Hàng đang chuyển sẽ <b>về lại ${esc(d.fromWarehouseName || '')}</b>.` : `Hủy phiếu nháp <b>${esc(d.transferNumber || '')}</b>?`,
        reason => Store.act('StockTransfer/Cancel', { form: { id: d.id, reason: reason || '' }, tables: TABLES }).then(r => { if (!r.ok) return; UI.toast(esc((r.res && r.res.responseMessage) || 'Đã hủy'), 'ok'); reload(); }),
        { title: 'Hủy phiếu chuyển', ok: 'Hủy phiếu', danger: true, input: transit ? 'Lý do' : null, required: transit });
    });
  }

  // ---------------------------------------------------------------- Danh sách
  APP.register(ID, (el, f, params) => {
    if (params && params.id) st.id = params.id;
    const rerender = () => APP.SCREENS[ID](el, f, {});
    if (st.id) return detail(el, f, rerender);
    const p = Store.perm(ID);
    // DMTC-4.9 (D-174 h): khuôn danh sách gọn (list2) – tải 1 lần (máy chủ lọc phạm vi kho, tối đa 500 phiếu), lọc / tìm tại trình duyệt; tab Tất cả · Chờ nhận · Nháp.
    el.innerHTML = APP.header(f, p.add !== false ? '<button class="btn primary" id="tfAdd">+ Tạo phiếu chuyển</button>' : '', { noNote: true, sub: 'Chuyển hàng giữa các kho: kho đi xuất chuyển, kho đến cân rồi nhận.' })
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="tfList"><div class="muted small">Đang tải…</div></div></div>';
    const add = el.querySelector('#tfAdd'); if (add) add.onclick = () => create(rerender);
    st.tbl = null;
    const load = () => Store.query('StockTransfer/GetList', { page: 1, pageSize: 500 }).then(x => {
      if (!el.isConnected) return;
      const box = el.querySelector('#tfList'); if (!box) return;   // đã rời màn trước khi tải xong (#content dùng chung) – DMTC-4.13
      if (!x.ok) { box.innerHTML = `<div class="muted">${esc(x.message || 'Không tải được danh sách phiếu')}</div>`; return; }
      st.rows = (x.list || []).map(r => Object.assign({ Id: r.id }, r));
      if (st.tbl) { st.tbl.render(); return; }
      const kindVi = r => (r.kind === 'RETURN' ? 'Trả về Kho' : 'Chuyển kho');
      const filters = [{ k: 'st', label: 'Trạng thái', get: r => r.status, order: ST_ORDER, fmt: stVi },
        { k: 'from', label: 'Kho đi', get: r => r.fromWarehouseName || 'Khác' },
        { k: 'to', label: 'Kho đến', get: r => r.toWarehouseName || 'Khác' }];
      if (st.rows.some(r => r.kind === 'RETURN')) filters.push({ k: 'kind', label: 'Loại', get: kindVi });
      st.tbl = UI.table(box, {
        rows: () => st.rows, navKey: ID,
        list2: { item: 'phiếu chuyển', unit: 'phiếu', placeholder: 'Tìm số phiếu, mặt hàng, kho…', tabsEl: el.querySelector('[data-dltabs]'),
          tabs: [{ k: 'all', label: 'Tất cả', pred: () => true }, { k: 'wait', label: 'Chờ nhận', warn: true, pred: r => r.status === 'InTransit' }, { k: 'draft', label: stVi('Draft'), pred: r => r.status === 'Draft' }],
          filters, searchText: r => [r.transferNumber, r.itemSummary, r.fromWarehouseName, r.toWarehouseName, r.note].join(' ') },
        cols: [{ k: 'transferNumber', label: 'Số phiếu', render: r => `<span class="dl-code">${esc(r.transferNumber || '')}</span>${r.kind === 'RETURN' ? '<div><span class="badge orange">Trả về Kho</span></div>' : ''}` },
          { k: 'route', label: 'Từ → đến · hàng', text: r => [r.fromWarehouseName, r.toWarehouseName, r.itemSummary].join(' '), sortv: r => (r.fromWarehouseName || '') + (r.toWarehouseName || ''),
            render: r => `${route(r)}<div class="small muted dl-one" title="${esc(r.itemSummary || '')}">${esc(r.itemSummary || '–')} · ${U.num(r.lineCount)} dòng</div>` },
          { k: 'status', label: 'Trạng thái', text: r => stVi(r.status), sortv: r => ST_ORDER.indexOf(r.status), render: r => UI.badge(r.status, 'StockTransfer', 'Status') },
          { k: 'moved', label: 'Xuất · nhận', text: r => [r.shippedByName, r.receivedByName].join(' '), sortv: r => r.shippedAt || '',
            render: r => `${r.shippedAt ? `<div class="small">Xuất ${dhm(r.shippedAt)} · ${esc(r.shippedByName || '')}</div>` : '<span class="muted">Chưa xuất</span>'}${r.receivedAt ? `<div class="small muted">Nhận ${dhm(r.receivedAt)} · ${esc(r.receivedByName || '')}</div>` : ''}` },
          { k: 'loss', label: 'Hao hụt', num: true, text: () => '', sortv: r => +r.lossValue || 0, render: r => (r.lossValue ? U.num(r.lossValue) + ' đ' : '–') }],
        actions: r => (r.canReceive ? `<button class="btn xs primary" data-rcv="${esc(r.id)}">${r.kind === 'RETURN' ? 'Nhận lại' : 'Nhận'}</button>` : ''),
        onRow: id => { APP._restoreScroll = window.scrollY; st.id = id; rerender(); },
        after: tb => tb.querySelectorAll('[data-rcv]').forEach(b => b.onclick = () => receive(b.dataset.rcv, load)),
      });
    });
    load();
  });
})();

/* KHO-2.2 (D-164 c, h; D-165 b – mockup docs/frontend-handoff/assets/quan-ly-kho tab ①): Quản lý Kho › Kho hôm nay (#/scm-today) – trang đầu của Nhân viên kho.
 * Đầu màn (chỉ xem): dưới tồn tối thiểu · đã đặt chờ về · kho bảo quản đang giữ. Chuỗi 5 chặng (Hàng về · Sơ chế · Xuất kho · Trả NCC · Cuối ngày) có số xong / tổng,
 * "Việc cần làm bây giờ" = thẻ việc nguồn Kho của Việc của tôi (máy chủ cùng một hàm – WarehouseToday/GetToday.listNow), danh sách cả ngày của chặng đang chọn,
 * hàng Đang sơ chế (không xuất được, không kiểm kê; quá Prep:OverdueHours → đỏ). Thao tác gọi API sẵn có: Nhận hàng (APP.rcvOpen → GoodsReceipt/CreateMany),
 * Nhập Kho sau sơ chế (PrepOrder/Post), Xuất kho cả ca (MaterialIssue/PostShift), Trả NCC (chi tiết phiếu trả – APP.srDetail), Kiểm nhanh (StockCount/Create
 * ListIngredientId → RecordCounts → Post / Submit). Thẻ việc dùng chung APP.taskCard (KD-1.5 dùng lại). Máy tính bảng là chính; điện thoại xếp dọc. */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'scm-today', TABLES = ['GoodsReceipt', 'PrepOrder', 'MaterialIssue', 'SupplierIssue', 'StockCount', 'StockCountLine', 'InventoryBalance', 'InventoryTransaction', 'MaterialLot'];
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'KHO', grp: 'Quản lý Kho', fn: 'Việc kho trong ngày', id: ID, name: 'Kho hôm nay', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  const st = { stage: null, wh: null };
  const hm = v => (v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '');
  const parse = v => { let t = String(v == null ? '' : v).trim().replace(/\s/g, ''); if (!t) return null; t = t.includes(',') ? t.replace(/\./g, '').replace(',', '.') : t; const n = Number(t); return isFinite(n) ? n : null; };
  const TONE = { info: 'blue', warn: 'orange', danger: 'red', muted: 'gray', ok: 'green' };

  if (!document.getElementById('ktStyle')) {
    const s = document.createElement('style'); s.id = 'ktStyle';
    s.textContent = `.kt-alerts{display:flex;gap:8px;flex-wrap:wrap;margin-bottom:12px}.kt-al{border:1px solid var(--line,#E8ECE5);background:#fff;border-radius:10px;padding:10px 14px;min-height:44px;font-size:14px;text-align:left;cursor:pointer}
.kt-al.r{border-color:#f3c2c2;background:#fdf2f2}.kt-al.b{border-color:#c9dcf5;background:#f3f8fe}.kt-al.o{border-color:#f7d3b4;background:#fff6ee}
.kt-chain{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:8px;margin-bottom:14px}.kt-st{border:1px solid var(--line,#E8ECE5);background:#fff;border-radius:12px;padding:10px 12px;text-align:left;cursor:pointer;min-height:44px}
.kt-st.on{border-color:#91AF42;box-shadow:0 0 0 2px #EFF5E5}.kt-st .n{font-size:12px;color:#6b7a70}.kt-st .t{font-weight:600;font-size:15px;margin:2px 0}.kt-st .c{font-size:13px}.kt-st .bar{height:5px;background:#eef1ec;border-radius:4px;margin-top:6px;overflow:hidden}.kt-st .bar i{display:block;height:100%;background:#91AF42}
.kt-task{display:flex;align-items:center;gap:12px;border:1px solid var(--line,#E8ECE5);background:#fff;border-radius:12px;padding:10px 14px;margin-bottom:8px}.kt-task.hot{border-left:4px solid #e0533d}.kt-task.done{opacity:.6}
.kt-task .tm{min-width:48px;font-weight:600;font-size:13px;color:#6b7a70}.kt-task .w{flex:1;min-width:0}.kt-task .w b{display:block;font-size:14px}.kt-task .w span{font-size:13px;color:#6b7a70}.kt-task button{min-height:44px;white-space:nowrap}
.kt-acts{display:flex;gap:8px;flex-wrap:wrap;justify-content:flex-end}
.kt-h2{font-size:16px;font-weight:600;margin:14px 0 8px}.kt-more{display:flex;gap:8px;flex-wrap:wrap;margin-top:14px}.kt-ln{display:flex;align-items:center;gap:10px;padding:8px 0;border-bottom:1px solid var(--line,#E8ECE5)}.kt-ln .w{flex:1;min-width:0}.kt-ln input{width:120px;min-height:40px}
@media(max-width:820px){.kt-chain{grid-template-columns:repeat(2,minmax(0,1fr))}.kt-task{flex-wrap:wrap}.kt-task button{width:100%}.kt-acts{width:100%;flex-wrap:nowrap}.kt-acts button{flex:1;width:auto}}`;
    document.head.appendChild(s);
  }

  /** Thẻ việc dùng chung (Kho hôm nay, Việc của tôi – KD-1.5): {time, title, detail, tag, tagTone, hot, done, label, key} hoặc nhiều nút acts: [{label, key, primary}]. */
  APP.taskCard = x => `<div class="kt-task ${x.hot ? 'hot' : ''} ${x.done ? 'done' : ''}"><div class="tm">${esc(x.time || '')}</div><div class="w"><b>${esc(x.title || '')}</b>`
    + `<span>${esc(x.detail || '')}</span>${x.tag ? ` <span class="badge ${TONE[x.tagTone] || 'gray'}">${esc(x.tag)}</span>` : ''}</div>`
    + (x.done ? '<span class="badge green">Xong</span>'
      : x.acts && x.acts.length ? `<div class="kt-acts">${x.acts.map(a => `<button class="btn ${a.primary ? 'primary' : ''}" data-kt="${esc(a.key)}">${esc(a.label)}</button>`).join('')}</div>`
      : x.label ? `<button class="btn ${x.hot ? 'primary' : ''}" data-kt="${esc(x.key)}">${esc(x.label)}</button>` : '') + '</div>';

  function act(item, m, rerender) {
    const p = item.actionParams || {}, code = item.actionCode;
    if (code === 'RECEIVE') { if (APP.rcvOpen) APP.rcvOpen({ supplierId: p.supplierId, date: p.date }); else APP.go('scm-gr'); return; }
    if (code === 'PREP_POST') return prepPost(item, rerender);
    if (code === 'SHIFT_POST') return shiftPost(item, rerender);
    if (code === 'RETURN_OPEN') { if (APP.srDetail) APP.srDetail(p.id, Store.perm('scm-supplier-return'), rerender); else APP.go('scm-supplier-return'); return; }
    if (code === 'QUICK_COUNT') return quickCount(item, m, rerender);
    if (code === 'DISPOSE_CONFIRM' && APP.disposalList) return APP.disposalList(rerender); // KHO-2.4b (D-164 g)
    if (p.id && (item.link || '').startsWith('#/scm-transfer?') && APP.transferReceive) return APP.transferReceive(p.id, rerender); // KHO-2.5: Nhận lại / Nhận chuyển
    if (item.link) APP.go(item.link.replace(/^#\//, ''));
  }

  function prepPost(item, rerender) {
    const p = item.actionParams || {}, out = parse(p.outputQuantity);
    UI.modal({
      title: 'Nhận lại hàng đã sơ chế', sub: esc(item.title || ''), size: 'sm',
      body: `<div class="notice info mb">${esc(item.detail || '')}</div><div class="kt-ln"><div class="w"><b>Số cân lại (nếu khác)</b><div class="small muted">Để trống = đồng ý số bếp đã cân</div></div>`
        + `<input class="input" id="ktOut" inputmode="decimal" placeholder="${out == null ? '' : U.num(out, 3)}"></div><div class="small muted mt">Nhập Kho xong, lô đã sơ chế có trong tồn kho.</div>`,
      foot: `<button class="btn" data-close>Để sau</button><button class="btn primary" id="ktGo">Nhập Kho${out == null ? '' : ' ' + U.num(out, 3)}</button>`,
      onMount: (m, close) => m.querySelector('#ktGo').onclick = () => {
        const v = parse(m.querySelector('#ktOut').value), q = v == null ? out : v;
        if (q == null || q <= 0) return UI.toast('Nhập số cân sau sơ chế', 'warn');
        Store.act('PrepOrder/Post', { json: { id: p.id, isControl: false, outputQuantity: q, listLine: [] }, tables: TABLES }).then(r => { if (!r.ok) return; close(); UI.toast('Đã nhập Kho hàng sơ chế', 'ok'); rerender(); });
      },
    });
  }

  function shiftPost(item, rerender) {
    const tag = (item.actionParams || {}).tag;
    UI.confirm(`<b>${esc(item.title)}</b><br>${esc(item.detail || '')}<br><span class="small muted">Ghi sổ mọi phiếu xuất Nháp của ca (lô hết hạn sớm xuất trước, đã trừ phần đang sơ chế). Muốn sửa từng phiếu: mở màn Xuất kho.</span>`,
      () => Store.act('MaterialIssue/PostShift', { form: { Tag: tag }, tables: TABLES }).then(r => { if (!r.ok) return; UI.toast(esc((r.res && r.res.responseMessage) || 'Đã ghi sổ cả ca'), 'ok'); rerender(); }),
      { title: 'Giao cho bếp – ghi sổ cả ca', ok: 'Ghi sổ cả ca' });
  }

  function quickCount(item, m, rerender) {
    const p = item.actionParams || {};
    const start = p.countId ? Promise.resolve({ ok: true, id: p.countId })
      : Store.act('StockCount/Create', { form: { WarehouseId: p.warehouseId, CountType: 'DAILY', Note: 'Kiểm nhanh cuối ngày (Kho hôm nay)', ListIngredientId: (m.listQuickCount || []).map(x => x.ingredientId) }, tables: TABLES, quiet: true })
        .then(r => ({ ok: r.ok, id: r.ok && r.res && r.res.data && r.res.data.stockCount ? r.res.data.stockCount.id : null, message: r.message }));
    start.then(s => {
      if (!s.ok || !s.id) return UI.toast(esc(s.message || 'Không lập được phiếu kiểm'), 'err');
      Store.query('StockCount/GetDetail', { id: s.id }).then(x => {
        if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được phiếu kiểm'), 'err');
        const d = x.data, lines = d.listLine || [];
        UI.modal({
          title: 'Kiểm nhanh cuối ngày', sub: `${esc(d.stockCount.countNumber || '')} · ${esc(d.warehouseName || '')} – chỉ Kho, kho bảo quản do nhân viên kho bảo quản kiểm`,
          body: `<div class="small muted mb">Số trong ô = số trên sổ (đã trừ hàng đang sơ chế). Chỉ sửa ô lệch; lệch phải ghi lý do.</div>`
            + lines.map((l, i) => `<div class="kt-ln"><div class="w"><b>${esc(l.ingredientName || '')}</b><div class="small muted">${l.lotNumber ? 'Lô ' + esc(l.lotNumber) + ' · ' : ''}Sổ: ${U.num(l.systemQuantity, 3)} ${esc(l.unitName || '')}</div>`
              + `<input class="input hide" data-why="${i}" placeholder="Lý do lệch" style="width:100%;margin-top:6px"></div><input class="input" data-qty="${i}" inputmode="decimal" value="${U.num(l.physicalQuantity, 3)}"></div>`).join('')
            + (lines.length ? '' : '<div class="muted">Không có mặt hàng cần kiểm.</div>'),
          foot: `<button class="btn" data-close>Để sau</button><button class="btn primary" id="ktCnt">Xong kiểm</button>`,
          onMount: (mm, close) => {
            mm.querySelectorAll('[data-qty]').forEach(inp => inp.oninput = () => { const l = lines[+inp.dataset.qty], v = parse(inp.value); mm.querySelector(`[data-why="${inp.dataset.qty}"]`).classList.toggle('hide', v == null || Math.abs(v - l.systemQuantity) < 1e-9); });
            mm.querySelector('#ktCnt').onclick = () => {
              const list = [];
              for (let i = 0; i < lines.length; i++) {
                const v = parse(mm.querySelector(`[data-qty="${i}"]`).value), why = mm.querySelector(`[data-why="${i}"]`).value.trim();
                if (v == null || v < 0) return UI.toast('Nhập số đếm cho ' + esc(lines[i].ingredientName || ''), 'warn');
                if (Math.abs(v - lines[i].systemQuantity) > 1e-9 && why.length < 2) return UI.toast('Ghi lý do lệch cho ' + esc(lines[i].ingredientName || ''), 'warn');
                list.push({ id: lines[i].id, physicalQuantity: v, varianceReason: why || null });
              }
              Store.act('StockCount/RecordCounts', { json: { id: s.id, listLine: list }, tables: TABLES }).then(r => {
                if (!r.ok) return;
                const dd = r.res && r.res.data, acts = (dd && dd.allowedActions) || [];
                const next = acts.includes('submit') ? 'Submit' : 'Post';
                Store.act('StockCount/' + next, { form: { Id: s.id }, tables: TABLES }).then(z => {
                  if (!z.ok) return;
                  close(); UI.toast(next === 'Submit' ? 'Lệch vượt ngưỡng – đã gửi Trưởng mua hàng & kho duyệt' : 'Đã ghi sổ kiểm nhanh', 'ok'); rerender();
                });
              });
            };
          },
        });
      });
    });
  }

  /** KHO-2.4 (D-164 i): danh sách dưới tồn tối thiểu theo mã gốc (Kho + kho bảo quản chưa nấu) – InventoryBalance/GetBelowMin; "Đã đặt, chờ về" khi có PO;
   *  Tạo đề nghị mua (không bắt buộc) – số điền sẵn = tối đa − tồn, không có tối đa để trống; gọi PurchaseRequest/Create (Nháp). Dùng chung: Kho hôm nay, Việc của tôi. */
  APP.belowMinOpen = after => {
    Store.query('InventoryBalance/GetBelowMin').then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được danh sách dưới tồn tối thiểu'), 'err');
      const d = x.data, list = d.listItem || [], canPr = d.canCreatePurchaseRequest, canX = Store.perm('scm-inv-balance').exp === true;
      const row = (r, i) => `<tr><td>${canPr && !r.ordered ? `<label class="lq-ck" style="min-width:44px;min-height:44px;display:inline-flex;align-items:center;justify-content:center"><input type="checkbox" data-bm="${i}" ${r.suggestedQuantity ? 'checked' : ''} style="width:20px;height:20px"></label>` : ''}</td>`
        + `<td><b>${esc(r.ingredientName || '')}</b><div class="small muted">${esc(r.ingredientCode || '')}${r.preferredSupplierName ? ' · ' + esc(r.preferredSupplierName) : ''}</div></td>`
        + `<td class="num"><b>${U.num(r.quantity, 3)}</b> ${esc(r.unitName || '')}<div class="small muted">Kho ${U.num(r.mainQuantity, 3)}${r.kitchenQuantity ? ' · kho bảo quản ' + U.num(r.kitchenQuantity, 3) : ''}</div></td>`
        + `<td class="num">${U.num(r.minimumStock, 3)}${r.maximumStock != null ? `<div class="small muted">tối đa ${U.num(r.maximumStock, 3)}</div>` : ''}</td>`
        + `<td>${r.ordered ? `<span class="badge blue">Đã đặt, chờ về</span><div class="small muted">${esc(r.orderedDetail || '')}</div>` : '<span class="badge red">Dưới tối thiểu</span>'}</td>`
        + `<td>${canPr && !r.ordered ? `<input class="input" inputmode="decimal" data-bq="${i}" style="width:110px;text-align:right" value="${r.suggestedQuantity != null ? U.num(r.suggestedQuantity, 3) : ''}" placeholder="Nhập số">` : ''}</td></tr>`;
      UI.modal({
        title: 'Nguyên liệu dưới tồn tối thiểu', size: 'lg',
        sub: `${U.num(d.belowCount || 0)} cần đặt · ${U.num(d.orderedCount || 0)} đã đặt, chờ về – tồn tính cả kho bảo quản (chưa nấu), không tính món đã nấu`,
        body: list.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th></th><th>Nguyên liệu</th><th class="num">Tồn</th><th class="num">Tối thiểu</th><th>Trạng thái</th><th>${canPr ? 'Yêu cầu mua' : ''}</th></tr></thead><tbody>${list.map(row).join('')}</tbody></table></div>`
          + (canPr ? '<div class="small muted mt">Yêu cầu mua không bắt buộc – hiện ở ô thiếu của Mua hàng › Kế hoạch mua tuần để Mua hàng đưa vào phiếu mua. Số điền sẵn = tối đa − tồn; chưa có mức tối đa thì tự nhập.</div>' : '')
          : '<div class="muted">Không có nguyên liệu dưới tồn tối thiểu.</div>',
        foot: `<button class="btn" data-close>Đóng</button>${canX && list.length ? '<button class="btn" id="bmX">Tải Excel</button>' : ''}${canPr && list.some(r => !r.ordered) ? '<button class="btn primary" id="bmPr">Tạo yêu cầu mua</button>' : ''}`,
        onMount: (m, close) => {
          const xb = m.querySelector('#bmX'); if (xb) xb.onclick = () => Store.download('InventoryBalance/ExportBelowMin', {}).then(r => { if (r.ok) UI.toast('Đã tải file Excel dưới tồn tối thiểu', 'ok'); });
          const pb = m.querySelector('#bmPr');
          if (pb) pb.onclick = () => {
            const lines = [...m.querySelectorAll('[data-bm]')].filter(c => c.checked).map(c => {
              const r = list[c.dataset.bm], q = parse(m.querySelector(`[data-bq="${c.dataset.bm}"]`).value);
              return { r, q };
            });
            if (!lines.length) return UI.toast('Tích nguyên liệu cần yêu cầu mua', 'warn');
            const bad = lines.find(l => !(l.q > 0)); if (bad) return UI.toast(`Nhập số yêu cầu mua cho ${esc(bad.r.ingredientName || '')}`, 'warn');
            Store.act('PurchaseRequest/Create', { json: { note: 'Dưới tồn tối thiểu (Kho hôm nay)', submit: false, listLine: lines.map(l => ({ ingredientId: l.r.ingredientId, quantity: l.q, unitId: l.r.unitId, note: `Tồn ${U.num(l.r.quantity, 3)} / tối thiểu ${U.num(l.r.minimumStock, 3)}` })) }, tables: ['PurchaseRequest', 'PurchaseRequestLine'] })
              .then(r => { if (!r.ok) return; close(); const no = r.data && r.data.purchaseRequest && (r.data.purchaseRequest.requestNumber || r.data.purchaseRequest.prNo); UI.toast(`Đã tạo yêu cầu mua${no ? ' ' + esc(no) : ''} – Mua hàng đưa vào phiếu mua`, 'ok'); if (after) after(); });
          };
        },
      });
    });
  };

  APP.register(ID, (el, f) => {
    f = f || FN[ID];
    const rerender = () => APP.SCREENS[ID](el, f, {});
    el.innerHTML = APP.header(f, '', { noNote: true }) + '<div id="ktBody"><div class="muted small">Đang tải…</div></div>';
    Store.query('WarehouseToday/GetToday', st.wh ? { warehouseId: st.wh } : {}).then(x => {
      if (!el.isConnected) return;
      const body = el.querySelector('#ktBody'); if (!body) return;   // đã rời màn trước khi tải xong (#content dùng chung) – DMTC-4.13
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được việc kho hôm nay')}</div>`; return; }
      const m = x.data, stages = m.listStage || [];
      if (!st.stage || !stages.some(s => s.code === st.stage)) {
        const first = stages.find(s => s.listItem.some(i => !i.done && i.actionCode)) || stages[0];
        st.stage = first ? first.code : null;
      }
      const cur = stages.find(s => s.code === st.stage);
      const items = {};
      const toCard = (i, key) => { items[key] = i; return APP.taskCard({ time: i.at ? hm(i.at) : '', title: i.title, detail: i.detail, tag: i.tag, tagTone: i.tagTone, hot: i.hot, done: i.done, label: i.actionLabel, key }); };
      const whSel = (m.listWarehouse || []).length > 1 ? `<select class="input" id="ktWh" style="max-width:240px">${m.listWarehouse.map(w => `<option value="${esc(w.id)}" ${w.id === m.warehouseId ? 'selected' : ''}>${esc(w.name || w.code || '')}</option>`).join('')}</select>` : '';
      let html = `<div class="card panel mb spread" style="flex-wrap:wrap;gap:8px"><div><b style="font-size:16px">${esc(m.fullName || '')}</b><div class="small muted">${esc([m.positionName, m.plantName].filter(Boolean).join(' · '))} · ${U.date(m.date)}</div></div>${whSel}</div>`;
      html += '<div class="kt-alerts">'
        + `<button class="kt-al ${m.belowMinCount ? 'r' : ''}" id="ktLow"><b>${U.num(m.belowMinCount || 0)}</b> dưới tồn tối thiểu${m.belowMinOrderedCount ? ` · ${U.num(m.belowMinOrderedCount)} đã đặt, chờ về` : ''}</button>`
        + `<button class="kt-al b" data-go2="scm-po"><b>${U.num(m.orderedWaitingCount || 0)}</b> đơn mua đã đặt, chờ về${m.orderedWaitingDetail ? ' · ' + esc(m.orderedWaitingDetail) : ''}</button>`
        + `<button class="kt-al o" data-go2="scm-inv-balance">Kho bảo quản đang giữ <b>${U.num(m.kitchenStoreItemCount || 0)}</b> mặt hàng</button>`
        + (m.canPrintLabel || m.labelPendingCount ? `<button class="kt-al ${m.labelPendingCount ? 'o' : ''}" data-go2="scm-label">Chờ in tem <b>${U.num(m.labelPendingCount || 0)}</b> lô</button>` : '') + '</div>';
      html += '<div class="kt-chain">' + stages.map((s, i) => `<button class="kt-st ${s.code === st.stage ? 'on' : ''}" data-stage="${esc(s.code)}"><div class="n">${i + 1} · ${esc(s.description)}</div><div class="t">${esc(s.name)}</div>`
        + `<div class="c"><b>${U.num(s.done)}/${U.num(s.total)}</b> xong</div><div class="bar"><i style="width:${s.total ? Math.round(s.done / s.total * 100) : 0}%"></i></div></button>`).join('') + '</div>';
      const now = (m.listNow || []).slice(0, 3);
      html += '<div class="kt-h2">Việc cần làm bây giờ</div>' + (now.length ? now.map((t, i) => toCard({ at: t.dueAt, title: t.title, detail: t.description, hot: t.urgency === 'HIGH', actionCode: t.actionCode, actionLabel: t.actionLabel, actionParams: t.actionParams, link: t.link }, 'n' + i)).join('')
        : '<div class="card panel muted">Không còn việc gấp.</div>');
      if (cur) html += `<div class="kt-h2">${esc(cur.name)} – cả ngày</div>` + (cur.listItem.length ? cur.listItem.map((i, k) => toCard(i, 's' + k)).join('') : '<div class="card panel muted">Hôm nay chưa có việc ở chặng này.</div>');
      const prep = m.listInPrep || [];
      if (prep.length) {
        html += `<div class="kt-h2">Đang sơ chế (chưa tính vào hàng xuất được)</div><div class="card panel"><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Nguyên liệu</th><th class="num">Số giao</th><th>Giao lúc</th><th>Trạng thái</th></tr></thead><tbody>`
          + prep.map(p => `<tr><td>${esc(p.ingredientName || '')}<div class="small muted">${esc(p.prepOrderNumber || '')}</div></td><td class="num">${U.num(p.inputQuantity, 3)} ${esc(p.unitName || '')}</td><td>${hm(p.sentAt)}</td>`
            + `<td>${p.waitingPost ? '<span class="badge orange">Chờ nhận lại</span>' : p.overdue ? `<span class="badge red">Quá ${U.num(m.prepOverdueHours)} giờ</span>` : `<span class="badge blue">Đang sơ chế · ${U.num(p.hours, 1)} giờ</span>`}</td></tr>`).join('')
          + '</tbody></table></div></div>';
      }
      const more = [['scm-gr', 'Nhận hàng'], ['scm-label', 'Chờ in tem'], ['scm-prep', 'Sơ chế hôm nay'], ['scm-issue', 'Xuất kho'], ['scm-transfer', 'Chuyển kho'], ['scm-inv-balance', 'Tồn kho & lô'], ['scm-stockcount', 'Kiểm kê'], ['hr-my', 'Việc của tôi']]
        .filter(([k]) => Store.perm(k).access !== false);
      html += '<div class="kt-more">' + more.map(([k, l]) => `<button class="btn" data-go2="${k}">${esc(l)}</button>`).join('') + '</div>';
      body.innerHTML = html;
      body.querySelectorAll('[data-stage]').forEach(b => b.onclick = () => { st.stage = b.dataset.stage; rerender(); });
      body.querySelectorAll('[data-go2]').forEach(b => b.onclick = () => APP.go(b.dataset.go2));
      body.querySelectorAll('[data-kt]').forEach(b => b.onclick = () => act(items[b.dataset.kt], m, rerender));
      const low = body.querySelector('#ktLow'); if (low) low.onclick = () => APP.belowMinOpen(rerender);
      const sel = body.querySelector('#ktWh'); if (sel) sel.onchange = () => { st.wh = sel.value; rerender(); };
    });
  });
})();

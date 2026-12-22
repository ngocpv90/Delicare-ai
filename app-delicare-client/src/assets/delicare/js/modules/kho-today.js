/* KHO-3.3 (D-182, mockup docs/frontend-handoff/assets/nhap-hang-so-che-kho bản 4 – anh duyệt 11/12): Quản lý Kho › Kho hôm nay (#/scm-today) – trang đầu của Nhân viên kho.
 * Một bảng theo khuôn danh sách (D-168, D-173): mặt hàng NCC × tiến độ (WarehouseToday/GetIntake), nhóm theo NCC (dòng nhóm có "Nhận hàng" → APP.rcvOpen),
 * tab trong khung Chờ nhận · Chờ giao sơ chế · Đang sơ chế · Chờ nhập kho · Đã nhập kho · Tất cả; thanh công cụ: tìm không dấu → Ngày ‹ › → NCC → Tem → chỉ số bên phải.
 * Thao tác trên dòng / chọn nhiều: Giao sơ chế (PrepOrder/GiveLines), Nhập kho (PrepOrder/PostMany – tách nhiệm, chỉ hỏi cân kiểm khi hao hụt lệch), In tem (MaterialLot/PrintLabels).
 * Không hộp xác nhận: làm ngay + Hoàn tác 10 giây (UI.undoToast → UndoGive / UndoPost). Bấm dòng → trang chi tiết mặt hàng nhập (dòng thời gian, ‹ n / N ›).
 * Tự in tem khi lưu / nhập kho: bật–tắt nhớ theo người dùng (APP.autoLabelOn). Thẻ việc dùng chung APP.taskCard + APP.belowMinOpen giữ cho Việc của tôi / Kho bảo quản. */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'scm-today', TABLES = ['GoodsReceipt', 'PrepOrder', 'MaterialIssue', 'SupplierIssue', 'StockCount', 'StockCountLine', 'InventoryBalance', 'InventoryTransaction', 'MaterialLot'];
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'KHO', grp: 'Kho', fn: 'Việc kho trong ngày', id: ID, name: 'Kho hôm nay', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  const st = { day: null, sel: new Set(), tabSet: false, closed: new Set() };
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

  /** KHO-2.4 (D-164 i): danh sách dưới tồn tối thiểu theo mã gốc (Kho + kho bảo quản chưa nấu) – InventoryBalance/GetBelowMin; MH-1.1 (D-217 i): có đơn đang về vẫn cảnh báo, ghi "Đang về" bên cạnh;
   *  Tạo đề nghị mua (không bắt buộc) – số điền sẵn = tối đa − tồn, không có tối đa để trống; gọi PurchaseRequest/Create (Nháp). Dùng chung: Kho hôm nay, Việc của tôi. */
  APP.belowMinOpen = after => {
    Store.query('InventoryBalance/GetBelowMin').then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được danh sách dưới tồn tối thiểu'), 'err');
      const d = x.data, list = d.listItem || [], canPr = d.canCreatePurchaseRequest, canX = Store.perm('scm-inv-balance').exp === true;
      const row = (r, i) => `<tr><td>${canPr ? `<label class="lq-ck" style="min-width:44px;min-height:44px;display:inline-flex;align-items:center;justify-content:center"><input type="checkbox" data-bm="${i}" ${r.suggestedQuantity ? 'checked' : ''} style="width:20px;height:20px"></label>` : ''}</td>`
        + `<td><b>${esc(r.ingredientName || '')}</b><div class="small muted">${esc(r.ingredientCode || '')}${r.preferredSupplierName ? ' · ' + esc(r.preferredSupplierName) : ''}</div></td>`
        + `<td class="num"><b>${U.num(r.quantity, 3)}</b> ${esc(r.unitName || '')}<div class="small muted">Kho ${U.num(r.mainQuantity, 3)}${r.kitchenQuantity ? ' · kho bảo quản ' + U.num(r.kitchenQuantity, 3) : ''}</div></td>`
        + `<td class="num">${U.num(r.minimumStock, 3)}${r.maximumStock != null ? `<div class="small muted">tối đa ${U.num(r.maximumStock, 3)}</div>` : ''}</td>`
        + `<td><span class="badge red">Dưới tối thiểu</span>${r.orderedDetail ? `<div class="small muted">${esc(r.orderedDetail)}</div>` : ''}</td>`
        + `<td>${canPr ? `<input class="input" inputmode="decimal" data-bq="${i}" style="width:110px;text-align:right" value="${r.suggestedQuantity != null ? U.num(r.suggestedQuantity, 3) : ''}" placeholder="Nhập số">` : ''}</td></tr>`;
      UI.modal({
        title: 'Nguyên liệu dưới tồn tối thiểu', size: 'lg',
        sub: `${U.num(d.belowCount || 0)} dưới mức · ${U.num(d.orderedCount || 0)} có hàng đang về – tồn tính cả kho bảo quản (chưa nấu), không tính món đã nấu`,
        body: list.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th></th><th>Nguyên liệu</th><th class="num">Tồn</th><th class="num">Tối thiểu</th><th>Trạng thái</th><th>${canPr ? 'Yêu cầu mua' : ''}</th></tr></thead><tbody>${list.map(row).join('')}</tbody></table></div>`
          + (canPr ? `<div class="field mt" style="max-width:240px"><label>Ngày cần hàng <span class="req">*</span></label><input type="date" class="input" id="bmNeed" min="${Store.ctx.date || ''}"></div>` : '') + (canPr ? '<div class="small muted mt">Yêu cầu mua không bắt buộc – hiện ở ô thiếu của Mua hàng › Kế hoạch mua tuần để Mua hàng đưa vào phiếu mua. Số điền sẵn = tối đa − tồn; chưa có mức tối đa thì tự nhập.</div>' : '')
          : '<div class="muted">Không có nguyên liệu dưới tồn tối thiểu.</div>',
        foot: `<button class="btn" data-close>Đóng</button>${canX && list.length ? '<button class="btn" id="bmX">Tải Excel</button>' : ''}${canPr && list.length ? '<button class="btn primary" id="bmPr">Tạo yêu cầu mua</button>' : ''}`,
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
            const need = m.querySelector('#bmNeed').value; if (!need) return UI.toast('Chọn ngày cần hàng', 'warn');
            Store.act('PurchaseRequest/Create', { json: { note: 'Dưới tồn tối thiểu (Kho hôm nay)', submit: false, requiredDate: need, listLine: lines.map(l => ({ ingredientId: l.r.ingredientId, quantity: l.q, unitId: l.r.unitId, note: `Tồn ${U.num(l.r.quantity, 3)} / tối thiểu ${U.num(l.r.minimumStock, 3)}` })) }, tables: ['PurchaseRequest', 'PurchaseRequestLine'] })
              .then(r => { if (!r.ok) return; close(); const no = r.data && r.data.purchaseRequest && (r.data.purchaseRequest.requestNumber || r.data.purchaseRequest.prNo); UI.toast(`Đã tạo yêu cầu mua${no ? ' ' + esc(no) : ''} – Mua hàng đưa vào phiếu mua`, 'ok'); if (after) after(); });
          };
        },
      });
    });
  };

  // ================= KHO-3.3: Kho hôm nay – bảng mặt hàng nhập × tiến độ =================
  const STAGES = [['WAIT_RECEIVE', 'Chờ nhận', true], ['WAIT_GIVE', 'Chờ giao sơ chế', true], ['IN_PREP', 'Đang sơ chế', false], ['WAIT_POST', 'Chờ nhập kho', true], ['POSTED', 'Đã nhập kho', false]];
  const STAGE_TONE = { WAIT_RECEIVE: 'gray', WAIT_GIVE: 'orange', IN_PREP: 'blue', WAIT_POST: 'orange', POSTED: 'green' };
  st.day = st.day || null;
  st.sel = st.sel || new Set();
  const today = () => U.day(Store.ctx.date || new Date());
  const q3 = v => (v == null ? '–' : U.num(v, 2));
  // KHO-5.3 (D-188 e): hàng đã nhận còn chờ QA kết luận → nhãn "Chờ QA" (QA kết luận ở Phê duyệt), không phải "Chờ nhập kho".
  const stageTag = r => (r.qcPending && r.stage !== 'POSTED' ? UI.tag('Chờ QA', 'blue') : UI.tag(r.stageName || r.stage || '', STAGE_TONE[r.stage] || ''));
  const tem = r => (!r.labelLotId ? '<span class="muted">–</span>' : r.labelPrinted ? UI.tag('Đã in', 'green') : UI.tag('Chưa in', 'orange'));
  const waste = r => (r.wastePercent == null ? '<span class="muted">–</span>'
    : `<b class="${r.needsCheck ? 'bad' : ''}">${U.num(r.wastePercent, 1)} %</b>${r.averageWastePercent != null ? `<div class="small muted">TB ${U.num(r.averageWastePercent, 1)} %</div>` : ''}`);
  const attn = r => (r.listAttention || []).map(a => UI.tag(a, /lệch|quá|>/i.test(a) ? 'red' : 'orange')).join(' ');
  const canPrint = () => Store.perm(ID).print === true || Store.perm('scm-gr').print === true;

  /** Tự in tem sau khi lưu / nhập kho – bật–tắt nhớ theo người dùng (localStorage theo tên đăng nhập). */
  const autoKey = () => 'kho.autoLabel.' + (((window.DC_HOST || {}).user || {}).userName || '');
  APP.autoLabelOn = () => { try { return localStorage.getItem(autoKey()) !== '0'; } catch (e) { return true; } };
  APP.autoLabelSet = on => { try { localStorage.setItem(autoKey(), on ? '1' : '0'); } catch (e) { /* bỏ qua */ } };
  /** In tem các lô (1 tem / lô) – dùng khi bật tự in hoặc chọn dòng → In tem. */
  APP.printLotIds = (ids, after) => {
    const list = [...new Set((ids || []).filter(Boolean))];
    if (!list.length) return Promise.resolve(false);
    return Store.download('MaterialLot/PrintLabels', {}, { listItem: list.map(id => ({ materialLotId: id, copies: 1 })), baseUrl: location.origin }, { print: true })
      .then(x => { if (x.ok) { UI.toast(x.printed ? `Đã gửi ${U.num(list.length)} tem ra hộp thoại in – chọn máy in tem` : `Đã tải ${U.num(list.length)} tem – mở PDF và in bằng máy in tem`, 'ok'); if (after) after(); } return x.ok; });
  };

  function give(rows, m, rerender) {
    const ids = rows.filter(r => r.stage === 'WAIT_GIVE' && r.goodsReceiptLineId).map(r => r.goodsReceiptLineId);
    if (!ids.length) return UI.toast('Chọn mặt hàng đang Chờ giao sơ chế', 'warn');
    Store.act('PrepOrder/GiveLines', { json: { listGoodsReceiptLineId: ids }, tables: TABLES, quiet: true }).then(r => {
      if (!r.ok) return UI.toast(esc(r.message || 'Không giao sơ chế được'), 'err');
      rerender();
      UI.undoToast(`Đã giao sơ chế ${U.num(ids.length)} mặt hàng`, () => Store.act('PrepOrder/UndoGive', { json: { listId: ids }, tables: TABLES }).then(u => { if (u.ok) rerender(); }), m.undoSeconds);
    });
  }

  function postAll(rows, m, rerender) {
    const list = rows.filter(r => r.stage === 'WAIT_POST' && r.prepOrderId);
    if (!list.length) return UI.toast('Chọn mặt hàng đang Chờ nhập kho', 'warn');
    const check = list.filter(r => r.needsCheck), go = list.filter(r => !r.needsCheck);
    if (check.length && !go.length) return checkPost(check[0], m, rerender);
    Store.act('PrepOrder/PostMany', { json: { listId: go.map(r => r.prepOrderId) }, tables: TABLES, quiet: true }).then(r => {
      if (!r.ok) return UI.toast(esc(r.message || 'Không nhập kho được'), 'err');
      const d = r.data || {}, ok = d.listPostedId || [], w = d.listWarning || [];
      rerender();
      const lots = go.filter(x => ok.includes(x.prepOrderId));
      let undone = false; // PREP-2.2 (như WH-E11-4): tem tự in chờ hết thời gian hoàn tác, đã hoàn tác thì không in
      UI.undoToast(`Đã nhập kho ${U.num(ok.length)} mặt hàng${w.length ? '<br><span class="small">' + w.slice(0, 4).map(esc).join('<br>') + '</span>' : ''}${check.length ? `<br><span class="small">${U.num(check.length)} mặt hàng hao hụt lệch – cần cân kiểm trước khi nhập</span>` : ''}`,
        () => { undone = true; return Promise.all(ok.map(id => Store.act('PrepOrder/UndoPost', { form: { id }, tables: TABLES, quiet: true }))).then(rs => { const bad = rs.find(x => !x.ok); if (bad) { undone = false; UI.toast(esc(bad.message || 'Không hoàn tác được'), 'err'); } else UI.toast('Đã hoàn tác nhập kho – hàng về Chờ nhập kho, tem chưa in', 'ok'); rerender(); }); }, m.undoSeconds);
      if (ok.length && APP.autoLabelOn() && canPrint()) setTimeout(() => { if (!undone) reloadLots(lots, rerender); }, (m.undoSeconds || 10) * 1000 + 500);
    });
  }
  // Sau nhập kho máy chủ lập lô sơ chế → tải lại để lấy labelLotId rồi in.
  function reloadLots(lots, rerender) {
    Store.query('WarehouseToday/GetIntake', { date: st.day || today() }).then(x => {
      const keys = new Set(lots.map(l => l.key)), ids = ((x.ok && x.data && x.data.listRow) || []).filter(r => keys.has(r.key) && r.labelLotId && !r.labelPrinted).map(r => r.labelLotId);
      APP.printLotIds(ids, rerender);
    });
  }

  function checkPost(r, m, rerender) {
    UI.modal({
      title: 'Cân kiểm trước khi nhập kho', sub: esc(r.ingredientName || ''), size: 'sm',
      body: `<div class="notice warn mb">${I('alert')}<div>Hao hụt <b>${U.num(r.wastePercent, 1)} %</b>${(() => { const t = (r.listAttention || []).find(x => /^Hao hụt (lệch|vượt) /.test(x)); return t ? ' – ' + esc(t.replace(/^Hao hụt /, '').replace(/ – cân kiểm$/, '')) : r.averageWastePercent != null ? ` – trung bình ${U.num(r.averageWastePercent, 1)} %` : ''; })()}. Cân lại hàng sau sơ chế; số cân kiểm thay số tổ sơ chế đã cân và báo Trưởng kho.</div></div>`
        + `<label class="small">Số cân kiểm (${esc(r.unitName || 'kg')})<input class="input" id="ktChk" inputmode="decimal" placeholder="${q3(r.outputQuantity)}"></label>`,
      foot: '<button class="btn" data-close>Để sau</button><button class="btn primary" id="ktChkGo">Nhập kho</button>',
      onMount: (mm, close) => {
        const inp = mm.querySelector('#ktChk'); inp.focus();
        const go = () => {
          const v = parse(inp.value); if (v == null || v <= 0) return UI.toast('Nhập số cân kiểm', 'warn');
          Store.act('PrepOrder/Post', { json: { id: r.prepOrderId, isControl: false, checkOutputQuantity: v, listLine: [] }, tables: TABLES, quiet: true }).then(x => {
            if (!x.ok) return UI.toast(esc(x.message || 'Không nhập kho được'), 'err');
            close(); rerender();
            let undone = false;
            UI.undoToast(`Đã nhập kho ${esc(r.ingredientName || '')} theo số cân kiểm ${U.num(v, 2)}`, () => { undone = true; return Store.act('PrepOrder/UndoPost', { form: { id: r.prepOrderId }, tables: TABLES }).then(u => { if (u.ok) { UI.toast('Đã hoàn tác nhập kho – hàng về Chờ nhập kho, tem chưa in', 'ok'); rerender(); } else undone = false; }); }, m.undoSeconds);
            if (APP.autoLabelOn() && canPrint()) setTimeout(() => { if (!undone) reloadLots([r], rerender); }, (m.undoSeconds || 10) * 1000 + 500);
          });
        };
        mm.querySelector('#ktChkGo').onclick = go; inp.onkeydown = e => { if (e.key === 'Enter') go(); };
      },
    });
  }

  const printRows = (rows, rerender) => {
    const ids = rows.filter(r => r.labelLotId).map(r => r.labelLotId);
    if (!ids.length) return UI.toast('Chọn mặt hàng đã có lô (đã nhập kho / đã nhận) để in tem', 'warn');
    APP.printLotIds(ids, rerender);
  };

  const rowActs = (r, m) => {
    const b = [];
    if (r.stage === 'WAIT_GIVE' && m.canGive) b.push(`<button class="btn xs" data-ka="give" data-k="${esc(r.key)}">Giao sơ chế</button>`);
    if (r.stage === 'WAIT_POST' && r.prepOrderId && m.canPost) b.push(`<button class="btn xs primary" data-ka="post" data-k="${esc(r.key)}">${r.needsCheck ? 'Cân kiểm' : 'Nhập kho'}</button>`);
    if (r.labelLotId && !r.labelPrinted && canPrint() && r.stage === 'POSTED') b.push(`<button class="btn xs" data-ka="label" data-k="${esc(r.key)}">In tem</button>`);
    // XK-1 (D-195, mockup bảng B 4.8): dòng đã nhập kho → Xuất cho bếp… (hộp Lập phiếu xuất điền sẵn kho, mặt hàng, lô).
    if (r.stage === 'POSTED' && r.labelLotId && APP.issueForm && Store.perm('scm-issue').add === true) b.push(`<button class="btn xs" data-ka="iss" data-k="${esc(r.key)}">Xuất cho bếp…</button>`);
    return b.join('');
  };

  function detail(el, f, m, key, rerender) {
    const rows = m.listRow || [], r = rows.find(x => x.key === key);
    const nav = UI._nav[ID] || rows.map(x => x.key), i = nav.indexOf(key);
    const back = () => { APP._restoreList = ID; APP.go(ID); };
    if (!r) { el.innerHTML = APP.header(f, '', { noNote: true }) + '<div class="card panel muted">Không tìm thấy mặt hàng – có thể đã sang ngày khác.</div>'; return; }
    const t = (ok, title, sub) => `<div class="tl ${ok ? '' : 'orange'}"><b>${title}</b><small>${sub || ''}</small></div>`;
    const hmd = v => (v ? `${hm(v)} ${U.date(v).slice(0, 5)}` : '');
    const steps = [t(true, 'Đặt hàng', `${esc(r.purchaseOrderNumber || '')} · ${q3(r.orderedQuantity)} ${esc(r.unitName || '')}${r.expectedAt ? ' · hẹn ' + hmd(r.expectedAt) : ''}`),
      t(!!r.receivedAt, 'Kho nhận + cân', r.receivedAt ? `${hmd(r.receivedAt)} · ${q3(r.receivedQuantity)} ${esc(r.unitName || '')} · ${esc(r.goodsReceiptNumber || '')}${r.qcPending ? ' · <b>chờ QA</b>' : ''}` : 'Chưa nhận')];
    if (r.requiresPrep) {
      steps.push(t(!!r.givenAt, 'Giao sơ chế', r.givenAt ? `${hmd(r.givenAt)} · ${esc(r.prepOrderNumber || '')}` : r.held ? 'Kho để lại, giao sau' : 'Chưa giao'));
      steps.push(t(!!r.weighedAt, 'Tổ sơ chế cân lại', r.weighedAt ? `${hmd(r.weighedAt)} · ${q3(r.outputQuantity)} ${esc(r.unitName || '')}${r.weighedByName ? ' · ' + esc(r.weighedByName) : ''}${r.wastePercent != null ? ` · hao hụt ${U.num(r.wastePercent, 1)} %` : ''}` : 'Chưa cân'));
    }
    steps.push(t(r.stage === 'POSTED', 'Nhập kho', r.stage === 'POSTED' ? `Đã vào tồn${r.labelLotId ? ' · tem ' + (r.labelPrinted ? 'đã in' : 'chưa in') : ''}` : 'Chưa nhập kho – chưa tính vào tồn, chưa xuất được'));
    const pager = nav.length > 1 && i >= 0 ? `<span class="row-flex" style="gap:6px"><button class="btn sm" data-nv="${i - 1}" ${i <= 0 ? 'disabled' : ''} aria-label="Mặt hàng trước">‹</button><span class="small">${i + 1} / ${nav.length}</span><button class="btn sm" data-nv="${i + 1}" ${i >= nav.length - 1 ? 'disabled' : ''} aria-label="Mặt hàng sau">›</button></span>` : '';
    el.innerHTML = APP.header(Object.assign({}, f, { name: r.ingredientName || f.name }), `${rowActs(r, m).replace(/btn xs/g, 'btn')}<button class="btn" id="ktBack">Về danh sách</button>`, { noNote: true })
      + `<div class="card panel mb spread" style="flex-wrap:wrap;gap:8px"><div><b style="font-size:16px">${esc(r.ingredientName || '')}</b> ${stageTag(r)}<div class="small muted">${esc(r.supplierName || '')} · ${esc(r.purchaseOrderNumber || '')}${r.requiresPrep ? '' : ' · không cần sơ chế'}</div><div class="mt">${attn(r)}</div></div>${pager}</div>`
      + `<div class="card panel"><div class="panel-title mb">Dòng thời gian</div><div class="timeline">${steps.join('')}</div></div>`;
    el.querySelector('#ktBack').onclick = back;
    el.querySelectorAll('[data-nv]').forEach(b => b.onclick = () => { const k = nav[+b.dataset.nv]; if (k) APP.go(ID + '?key=' + encodeURIComponent(k)); });
    wireActs(el, m, rows, rerender);
  }

  // XK-1: lấy tồn của lô vừa nhập (kho, số khả dụng) rồi mở APP.issueForm loại Bổ sung cho bếp (chọn mẻ trong hộp).
  function issueRow(r, rerender) {
    Store.query('InventoryBalance/GetByLot', { MaterialLotId: r.labelLotId, IncludeZero: false }).then(x => {
      if (!x.ok) return UI.toast(x.message || 'Không tải được tồn của lô', 'error');
      const l = (x.list && x.list.length ? x.list : (x.data && x.data.listData) || x.listData || []).find(z => z.onHandQuantity > 0 && !z.isIntake);
      if (!l) return UI.toast('Lô này không còn tồn để xuất', 'warn');
      if (l.isBlocked) return UI.toast('Lô đang bị chặn xuất (tạm giữ / hết hạn / chưa đạt kiểm tra)', 'warn');
      const q = l.availableQuantity > 0 ? l.availableQuantity : l.onHandQuantity;
      APP.issueForm({ kind: 'EXTRA', warehouseId: l.warehouseId, done: rerender, lines: [{ ingredientId: l.ingredientId, qty: q, unitId: l.unitId, unitName: l.unitName, materialLotId: l.materialLotId, lot: { materialLotId: l.materialLotId, lotNumber: l.lotNumber, expiryDate: l.expiryDate, availableQuantity: q } }] });
    });
  }

  function wireActs(root, m, rows, rerender) {
    root.querySelectorAll('[data-ka]').forEach(b => b.onclick = e => {
      e.stopPropagation();
      const r = rows.find(x => x.key === b.dataset.k); if (!r) return;
      if (b.dataset.ka === 'give') give([r], m, rerender);
      else if (b.dataset.ka === 'post') (r.needsCheck ? checkPost(r, m, rerender) : postAll([r], m, rerender));
      else if (b.dataset.ka === 'label') printRows([r], rerender);
      else if (b.dataset.ka === 'iss') issueRow(r, rerender);
    });
  }

  // KHO-5.3 (D-188 e, g): p.embed = 'rcv' | 'post' – vẽ trong tab Nhận hàng / Nhập kho của Việc kho hôm nay (không đầu trang, không dải tab riêng);
  // p.headEl = khung nút đầu trang của Việc kho hôm nay (nút "Nhận theo số đơn / hóa đơn…"). Nhận hàng = Chờ nhận + Đã nhận – còn việc (Chờ QA, Để lại chưa giao sơ chế);
  // Nhập kho = đã cân chờ nhập (chỉ sơ chế Đầy đủ). Đang sơ chế ở tab Sơ chế; đã nhập kho ở tab Đã xong.
  // QA-1.3 (D-190): bỏ nhóm "Chờ QA" – hàng nhận đi tiếp ngay, QA hậu kiểm ở màn riêng.
  const EMBED = { rcv: r => r.stage === 'WAIT_RECEIVE' || r.stage === 'WAIT_GIVE', post: r => (r.stage === 'WAIT_POST' && !!r.prepOrderId && !r.qcPending) || (r.stage === 'POSTED' && !!r.prepOrderId) }; // XK-1: dòng đã nhập kho hôm nay ở lại tab Nhập kho (nút Xuất cho bếp…), số trên tab chỉ đếm dòng chờ // WAIT_POST không phiếu sơ chế = hàng không sơ chế chờ QA (thuộc Nhận hàng)
  const intakeView = (el, f, p) => {
    f = f || FN[ID];
    const embed = p && !p.key && EMBED[p.embed] ? p.embed : null;
    const rerender = () => intakeView(el, f, p && (p.key || embed) ? p : {});
    const auto = APP.autoLabelOn();
    const head = `<label class="btn" style="gap:6px"><input type="checkbox" id="ktAuto" ${auto ? 'checked' : ''}> Tự in tem khi lưu / nhập kho</label>`;
    if (!(p && p.key)) el.innerHTML = embed ? '<div id="ktBody"><div class="muted small">Đang tải…</div></div>'
      : APP.header(f, head, { noNote: true, noSub: true }) + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="ktBody"><div class="muted small">Đang tải…</div></div></div>';
    Store.query('WarehouseToday/GetIntake', { date: st.day || today() }).then(x => {
      if (!el.isConnected) return;
      if (!x.ok || !x.data) { (el.querySelector('#ktBody') || el).innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được hàng nhập hôm nay')}</div>`; return; }
      const m = x.data, rows = (m.listRow || []).map(r => Object.assign({ Id: r.key }, r)).filter(r => !embed || EMBED[embed](r));
      if (embed && APP.khoTabCount) APP.khoTabCount(embed, rows.filter(r => r.stage !== 'POSTED').length);
      if (p && p.key) return detail(el, f, m, p.key, rerender);
      const body = el.querySelector('#ktBody'); if (!body) return;
      const ab = el.querySelector('#ktAuto'); if (ab) ab.onchange = () => { APP.autoLabelSet(ab.checked); UI.toast(ab.checked ? 'Bật tự in tem khi lưu / nhập kho' : 'Tắt tự in tem – in sau: chọn dòng → In tem', 'ok'); };
      // KHO-3.6 (D-184 b): nhận hàng chỉ mở ở đây – tìm theo số đơn mua / số hóa đơn NCC / tên NCC (cả đơn đã quá ngày) → form nhận gộp các đơn còn mở của NCC đó.
      const hd = embed ? (embed === 'rcv' ? p.headEl : null) : el.querySelector('.heading-actions');
      if (hd && m.canReceive && APP.rcvOpen && !hd.querySelector('#ktFind')) {
        hd.insertAdjacentHTML('afterbegin', `<button class="btn" id="ktFind">${I('search')} Nhận theo số đơn / hóa đơn…</button>`);
        hd.querySelector('#ktFind').onclick = () => UI.modal({
          title: 'Nhận hàng theo số đơn mua / hóa đơn NCC', size: 'sm',
          body: '<input class="input" id="ktQ" placeholder="Số đơn mua, số hóa đơn NCC hoặc tên NCC" autocomplete="off"><div class="small muted mt">Hệ thống gom mọi đơn còn mở của cùng nhà cung cấp, kể cả đơn đã quá ngày hẹn.</div>',
          foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="ktGo">Mở form nhận</button>',
          onMount: (mm, cl) => {
            const q = mm.querySelector('#ktQ'), go = () => { const v = q.value.trim(); if (!v) return UI.toast('Gõ số đơn mua, số hóa đơn NCC hoặc tên NCC', 'warn'); cl(); APP.rcvOpen({ keyword: v, date: st.day || today() }); };
            setTimeout(() => q.focus(), 0); q.onkeydown = e => { if (e.key === 'Enter') go(); }; mm.querySelector('#ktGo').onclick = go;
          },
        });
      }
      const day = st.day || today(), sups = m.listSupplier || [];
      const supOf = id => sups.find(s => s.supplierId === id) || {};
      [...st.sel].forEach(k => { if (!rows.some(r => r.key === k)) st.sel.delete(k); });
      const pre = `<span class="row-flex" style="gap:4px"><button type="button" class="btn sm" data-dd2="-1" aria-label="Ngày trước">‹</button><input type="date" class="input" id="ktDay" value="${day}" style="width:150px" aria-label="Ngày"><button type="button" class="btn sm" data-dd2="1" aria-label="Ngày sau">›</button></span>`;
      const tbl = UI.table(body, {
        rows, navKey: ID,
        onRow: k => APP.go(ID + '?key=' + encodeURIComponent(k)),
        // KHO-5.3 (D-188 e): tab Nhận hàng – NCC chờ nhận trước, cuối cùng nhóm "Đã nhận – còn việc" (Chờ QA · Để lại – chưa giao sơ chế).
        // Anh báo 12/12: tab Nhận hàng – nhóm NCC mở / gập như bảng Kế hoạch sản xuất (▾ + dòng con thụt lề); nhớ nhóm đang gập qua lần vẽ lại.
        group: { fold: embed === 'rcv', closed: st.closed, key: r => (embed === 'rcv' && r.stage !== 'WAIT_RECEIVE' ? '~left' : r.supplierId),
          order: r => (embed === 'rcv' && r.stage !== 'WAIT_RECEIVE' ? '~' : (supOf(r.supplierId).earliestExpected || '9') + '|' + (r.supplierName || '')),
          head: (r, g) => { if (embed === 'rcv' && r.stage !== 'WAIT_RECEIVE') { const nh = g.filter(x => x.stage === 'WAIT_GIVE').length; return `<div class="kt-gh"><b>Đã nhận – còn việc</b><span class="small muted">${[nh ? U.num(nh) + ' để lại – chưa giao sơ chế' : ''].filter(Boolean).join(' · ')}</span></div>`; }
            const s = supOf(r.supplierId), wait = g.filter(x => x.stage === 'WAIT_RECEIVE').length;
            return `<div class="kt-gh"><b>${esc(r.supplierName || '')}</b><span class="small muted">${s.earliestExpected && hm(s.earliestExpected) !== '00:00' ? 'hẹn ' + hm(s.earliestExpected) + ' · ' : ''}${U.num(g.length)} mặt hàng</span>`
              + (s.overdueMinutes > 0 && wait ? UI.tag('Quá giờ hẹn', 'red') : wait ? `<span class="small">Còn ${U.num(wait)} mặt hàng chưa nhận</span>` : '')
              + `<span class="grow"></span>${wait && m.canReceive ? `<button class="btn xs primary" data-rcv="${esc(r.supplierId)}">Nhận hàng</button>` : ''}</div>`; } },
        cols: [
          { k: 'ingredientName', label: 'Mặt hàng', render: r => `<b>${esc(r.ingredientName || '')}</b>${r.requiresPrep ? '' : ' <span class="small muted">· không cần sơ chế</span>'}<div class="small muted">${esc(r.purchaseOrderNumber || '')}</div>` },
          { k: 'orderedQuantity', label: 'Số đặt', num: true, render: r => q3(r.orderedQuantity) },
          { k: 'receivedQuantity', label: 'Cân nhận', num: true, render: r => q3(r.receivedQuantity) },
          { k: 'outputQuantity', label: 'Sau sơ chế', num: true, render: r => (r.requiresPrep ? q3(r.outputQuantity) : '<span class="muted">–</span>') },
          { k: 'wastePercent', label: 'Hao hụt', num: true, render: waste },
          { k: 'labelPrinted', label: 'Tem', render: tem, sortv: r => (r.labelLotId ? (r.labelPrinted ? 2 : 1) : 0) },
          { k: 'stage', label: 'Tiến độ', render: stageTag, sortv: r => STAGES.findIndex(s => s[0] === r.stage) },
          { k: 'listAttention', label: 'Cần chú ý', nosort: true, render: attn, text: r => (r.listAttention || []).join(' ') },
        ],
        actions: r => rowActs(r, m),
        // Anh báo 12/12: tab Nhận hàng (Việc kho hôm nay) – ô chọn không có tác dụng (nhận hàng mở form theo NCC, Giao sơ chế có nút trên dòng) → bỏ; tab Nhập kho giữ chọn nhiều.
        select: embed === 'rcv' ? undefined : { set: st.sel,
          bar: ids => { const sel = rows.filter(r => ids.includes(r.key)), g = sel.filter(r => r.stage === 'WAIT_GIVE').length, po = sel.filter(r => r.stage === 'WAIT_POST' && r.prepOrderId).length, lb = sel.filter(r => r.labelLotId).length;
            return (g && m.canGive ? `<button class="btn sm" data-bk="give">Giao sơ chế ${U.num(g)}</button>` : '') + (po && m.canPost ? `<button class="btn sm primary" data-bk="post">Nhập kho ${U.num(po)}</button>` : '') + (lb && canPrint() ? `<button class="btn sm" data-bk="label">In tem ${U.num(lb)}</button>` : ''); },
          wire: (bar, ids, clear) => bar.querySelectorAll('[data-bk]').forEach(b => b.onclick = () => { const sel = rows.filter(r => ids.includes(r.key)); clear(); if (b.dataset.bk === 'give') give(sel, m, rerender); else if (b.dataset.bk === 'post') postAll(sel, m, rerender); else printRows(sel, rerender); }) },
        list2: { item: 'mặt hàng', unit: 'mặt hàng', placeholder: 'Tìm mặt hàng, NCC, số đơn mua, số phiếu…', tabsEl: embed ? null : el.querySelector('[data-dltabs]'), pre,
          searchText: r => [r.supplierName, r.purchaseOrderNumber, r.goodsReceiptNumber, r.prepOrderNumber].filter(Boolean).join(' '),
          res: (shown, all) => `<span class="kt-res">${U.num(all.filter(r => r.stage === 'POSTED').length)}/${U.num(all.length)} mặt hàng đã nhập kho</span>`,
          // KHO-4.2 (D-185 c): tab "Việc khác" – việc dở của chứng từ khác ở kho mình (Nhận chuyển, Kiểm kê đang đếm, Chờ hủy, Trả NCC) – modules/kho-docs.js.
          tabs: embed ? undefined : STAGES.map(([k, l, w]) => ({ k, label: l, warn: w, pred: r => r.stage === k })).concat([{ k: 'all', label: 'Tất cả', pred: () => true }],
            APP.khoOtherWork ? [{ k: 'other', label: 'Việc khác', warn: true, get count() { return st.otherN || 0; }, go: () => showOther(true) }] : []),
          filters: [{ k: 'sup', label: 'Nhà cung cấp', get: r => r.supplierName || '' },
            { k: 'tem', label: 'Tem', get: r => (r.labelLotId ? (r.labelPrinted ? 'Đã in tem' : 'Chưa in tem') : null), order: ['Chưa in tem', 'Đã in tem'] }] },
        after: root => {
          root.querySelectorAll('[data-rcv]').forEach(b => b.onclick = e => { e.stopPropagation(); if (APP.rcvOpen) APP.rcvOpen({ supplierId: b.dataset.rcv, date: day }); else APP.go('scm-gr'); });
          root.querySelectorAll('[data-dd2]').forEach(b => b.onclick = () => { st.day = U.addDays(day, +b.dataset.dd2); st.sel.clear(); rerender(); });
          const di = root.querySelector('#ktDay'); if (di) di.onchange = () => { st.day = di.value || null; st.sel.clear(); rerender(); };
          wireActs(root, m, rows, rerender);
        },
      });
      // Mở sẵn tab có việc đầu tiên (Chờ nhận → … ); không có việc → Tất cả.
      // PM-2 (D-183 d): mở từ Đơn mua "Nhận ở Kho hôm nay ›" – ?tab=WAIT_RECEIVE&sup=<tên NCC> → mở sẵn tab + lọc NCC (mỗi liên kết áp 1 lần).
      if (embed) { if (p.sup && st.pKey !== 'e|' + p.sup) { st.pKey = 'e|' + p.sup; tbl.state.mf.sup = [String(p.sup)]; tbl.render(); } return; }
      const pk = p && (p.tab || p.sup) ? (p.tab || '') + '|' + (p.sup || '') : '';
      if (pk && st.pKey !== pk) { st.pKey = pk; st.tabSet = true; if (STAGES.some(s => s[0] === p.tab) || p.tab === 'all') tbl.state.tab = p.tab; if (p.sup) tbl.state.mf.sup = [String(p.sup)]; tbl.render(); }
      else if (!pk) st.pKey = '';
      if (!st.tabSet) { st.tabSet = true; const first = STAGES.find(s => s[2] && rows.some(r => r.stage === s[0])); tbl.state.tab = first ? first[0] : 'all'; tbl.render(); }
      // KHO-4.2: Việc khác – khung riêng thay bảng khi chọn tab (tab liên kết của list2); tab thường → về bảng.
      const tabsEl = el.querySelector('[data-dltabs]'), other = document.createElement('div'); other.id = 'ktOther'; other.className = 'hide'; body.after(other);
      const showOther = on => {
        st.other = !!on; body.classList.toggle('hide', st.other); other.classList.toggle('hide', !st.other);
        tabsEl.querySelectorAll('[data-dltab]').forEach(b => b.classList.toggle('active', st.other ? b.dataset.dltab === 'other' : b.dataset.dltab === tbl.state.tab));
        if (st.other) APP.khoOtherWork(other, { done: rerender }).then(n => setOther(n));
      };
      const setOther = n => { st.otherN = n; const c = tabsEl.querySelector('[data-dltab="other"] .dl-c'); if (c) { c.textContent = U.num(n); c.classList.toggle('w', n > 0); } };
      tabsEl.addEventListener('click', e => { const b = e.target.closest('[data-dltab]'); if (b && b.dataset.dltab !== 'other' && st.other) showOther(false); }, true);
      if (APP.khoOtherWork) {
        if ((p && p.tab === 'other') || st.other) showOther(true);
        else APP.khoOtherWork(null, {}).then(n => { if (n !== st.otherN) setOther(n); });
      }
      body.insertAdjacentHTML('afterend', '<div class="small muted mt">Tiến độ: Nhận · Giao sơ chế · Sơ chế · Nhập kho (hàng không cần sơ chế: Nhận → Nhập kho). Lưu phiếu nhận = ghi số cân + in tem (nếu bật) + giao sơ chế (mặc định) – không có hộp xác nhận, có Hoàn tác. Hàng chưa “Đã nhập kho” chưa tính vào tồn, chưa xuất được.</div>');
    });
  };
  APP.register(ID, intakeView);
  APP.khoViews = Object.assign(APP.khoViews || {}, { intake: intakeView });

  // ================= KHO-3.3: Tình trạng kho (#/scm-wh-status) – Trưởng kho / COO, 5 câu hỏi (KHO-3.7 thêm câu 5) (WarehouseToday/GetStatus) =================
  const WS = 'scm-wh-status';
  if (!FN[WS]) FN[WS] = { extra: true, ph: 'KHO', grp: 'Kho', fn: 'Tình trạng kho', id: WS, name: 'Tình trạng kho', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  APP.register(WS, (el, f) => {
    f = f || FN[WS];
    el.innerHTML = APP.header(f, '', { noNote: true, noSub: true }) + '<div id="wsBody"><div class="card panel muted small">Đang tải…</div></div>';
    Store.query('WarehouseToday/GetStatus', {}).then(x => {
      const body = el.querySelector('#wsBody'); if (!body) return;
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được tình trạng kho')}</div>`; return; }
      const d = x.data, bad = l => (l || []).filter(i => i.tone === 'danger' || i.tone === 'warn').length;
      const item = (i, lb) => `<div class="kt-ln"${i.link ? ` data-ln="${esc(i.link)}" style="cursor:pointer"` : ''}><div class="w"><b>${esc(i.title || '')}</b><div class="small muted">${esc(i.detail || '')}</div></div>${i.tone && lb[i.tone] ? `<span class="badge ${TONE[i.tone] || 'gray'}">${esc(lb[i.tone])}</span>` : ''}</div>`;
      const q = (n, title, sum, list, empty, lb) => `<div class="card panel mb"><div class="spread" style="flex-wrap:wrap;gap:6px"><div class="panel-title">${n}. ${title}</div><span class="badge ${list && list.length && bad(list) ? 'orange' : 'green'}">${sum}</span></div>`
        + ((list || []).length ? list.slice(0, 8).map(i => item(i, lb || {})).join('') + (list.length > 8 ? `<details class="mt"><summary class="small" style="cursor:pointer;min-height:36px">Xem thêm ${U.num(list.length - 8)}</summary>${list.slice(8).map(i => item(i, lb || {})).join('')}</details>` : '') : `<div class="small muted mt">${empty}</div>`) + '</div>';
      const minBad = (d.listMinStock || []).filter(i => i.tone !== 'ok').length;
      body.innerHTML = q(1, 'Có hàng sắp hết hạn / quá hạn giữ không?', `${U.num((d.listExpiry || []).length)} lô`, d.listExpiry, `Không có lô hết hạn trong ${U.num(d.expiryHours || 24)} giờ tới.`, { danger: 'Quá hạn', warn: 'Sắp hết hạn' })
        + q(2, 'Hàng nhập có bị kẹt không?', `${U.num((d.listStuck || []).length)} việc`, d.listStuck, 'Hàng nhập đang chạy đúng giờ.', { danger: 'Quá giờ' })
        + q(3, 'Có đủ hàng cho ngày mai không?', `${U.num(minBad)} mặt hàng dưới tối thiểu (quy về hàng nhận)`, d.listMinStock, 'Không có mặt hàng dưới tồn tối thiểu.', { danger: 'Thiếu', warn: 'Đủ khi hàng về', ok: 'Đủ' })
        + q(4, 'Hao hụt và chất lượng NCC có bất thường?', `${U.num((d.listWaste || []).length)} phiếu sơ chế · ${U.num(d.supplierIssueCount7 || 0)} sự cố NCC (7 ngày)`, d.listWaste, 'Hao hụt trong ngưỡng.', { danger: 'Lệch cao' })
        // KHO-3.7 (D-186 d): cách ghi số cân 7 ngày theo người nhận – dòng Cân thật hay lệch mà dòng xác nhận luôn khớp → "Nghi không cân".
        + q(5, 'Người nhận hàng có cân thật không?', `${U.num((d.listWeighing || []).filter(i => i.tone === 'danger').length)} người nghi không cân (7 ngày)`, d.listWeighing, 'Chưa có lần nhận hàng cân nào trong 7 ngày.', { danger: 'Nghi không cân' });
      body.querySelectorAll('[data-ln]').forEach(r => r.onclick = () => APP.go(r.dataset.ln.replace(/^#\//, '')));
    });
  });
})();

/* DKT-2 (D-177) – Đăng ký suất tuần theo khuôn màn Nguyên liệu, mô phỏng docs/frontend-handoff/assets/dang-ky-suat-tuan-v4/index.html:
 * tiêu đề + "?" + nhãn đếm ngược chốt tuần · 1 nút chính đổi theo bước (+ ⋯ tự động: tải phiếu gửi khách / khách gửi lại, về tuần sau) ·
 * khung bảng: tab việc (Chưa có số · Chưa gửi · Khách sửa số · Chờ khách · Đã xác nhận · Tất cả) → thanh công cụ một hàng (tìm không dấu → Tuần ‹ › → Khách hàng → Buổi → tổng suất)
 * → ma trận tuần (D-169: mỗi ô 1 số – xám nghiêng gợi ý, cam khác gợi ý, xanh đã xác nhận, ? khách mới; bấm số sửa tại ô – Order/SaveWeekTotals),
 * tích điểm giao → thanh thao tác Gửi khách n điểm · Xác nhận thay khách · Bỏ chọn; chân khung: chú giải + Mở tất cả / Thu gọn; không phân trang.
 * Bấm tên điểm giao → trang chi tiết (?loc=): ‹ Danh sách (giữ tab / lọc / tuần) · ‹ n / N › · tab Số theo menu + Lịch sử.
 * MENU-SET-3 (D-207 e, f): danh sách có nhãn "+n menu" / "Vượt FC" + lọc Menu; chi tiết: dòng Mặc định / Menu thêm theo bữa, "+ Thêm menu" chuyển suất từ Mặc định (tổng bữa không đổi), FC theo giá khách (chỉ cảnh báo).
 * DKT-2.2: lọc Buổi – GetWeekOverview trả thêm ListMealType + ô ListMeal (số đơn / gợi ý theo buổi); đang lọc thì ô / tổng tính theo buổi, ẩn điểm không có buổi đó, tạm khóa sửa tại ô (số cả ngày).
 * API: Order/GetWeekOverview · SendWeek · SaveWeekTotals · ConfirmWeekPoints · ImportWeekSlips · ExportWeekSlip · GetWeek · SaveWeek · CopyPreviousWeek · Common/GetHistory. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const MEAL_LABEL = { SANG: 'Sáng', TRUA: 'Trưa', TOI: 'Tối', DEM: 'Đêm' };
  const DOW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  const mondayOf = ymd => { const d = new Date(ymd + 'T00:00'); return U.addDays(ymd, -((d.getDay() + 6) % 7)); };
  const mealName = r => MEAL_LABEL[String(r.mealType || '').toUpperCase()] || r.mealName || r.mealType || '';
  const has = v => v !== null && v !== undefined;
  const ST_VI = { NONE: 'Chưa đăng ký', DRAFT: 'Nháp', SUBMITTED: 'Khách gửi – chờ xác nhận', CONFIRMED: 'Đã xác nhận', LOCKED: 'Đã chốt', NOCONTRACT: 'Ngoài hợp đồng', MIXED: 'Nhiều trạng thái' };
  // DKT-1.4: trạng thái xác nhận của điểm giao (máy chủ trả ConfirmState) → chấm màu.
  const CF_DOT = { CONFIRMED: '#7FA43A', EDIT: '#E8833A', WAIT: '#C9CFC6', UNSENT: '#E24B4A', NEW: '#E24B4A', NONE: '#C9CFC6' };
  // DKT-2.1 (D-177 b): tab = việc cần xử lý (thay hàng chip + dòng tiến độ 4 bước); [mã, nhãn, điều kiện, tô cam khi > 0]. "Chưa có số" chỉ hiện khi có.
  const TABS = [['NEED', 'Chưa có số', s => s === 'NEW', 1], ['UNSENT', 'Chưa gửi', s => s === 'UNSENT', 1], ['EDIT', 'Khách sửa số', s => s === 'EDIT', 1],
    ['WAIT', 'Chờ khách', s => s === 'WAIT', 0], ['CONFIRMED', 'Đã xác nhận', s => s === 'CONFIRMED', 0], ['all', 'Tất cả', () => true, 0]];
  // Tham số mở tab từ thẻ việc / bot (?tab=): nhận cả mã cũ của chip (new / unsent / edit / wait / ok).
  const TAB_ALIAS = { NEW: 'NEED', NEED: 'NEED', UNSENT: 'UNSENT', EDIT: 'EDIT', WAIT: 'WAIT', OK: 'CONFIRMED', CONFIRMED: 'CONFIRMED', ALL: 'all' };
  const tabOf = k => TABS.find(t => t[0] === k) || TABS[TABS.length - 1];
  const CH_VI = { ZALO: 'Zalo', EXCEL: 'phiếu Excel', PHONE: 'điện thoại', EMAIL: 'email', SYSTEM: 'hệ thống' };
  // Trạng thái màn giữ khi vẽ lại (Store tải bảng xong gọi APP.refresh) và khi đi danh sách ⇄ chi tiết.
  const st = { week: '', tab: 'all', ov: null, ovKey: '', closed: new Set(), init: '', q: '', cus: new Set(), meal: new Set(), mf: new Set(), sel: new Set(), det: null, dtab: 'num', data: null, dataKey: '', qty: {}, dirty: false, collapsed: new Set(), hist: null, histKey: '' };
  const cellKey = (ri, di) => ri + '|' + di;
  // KD-1.4 (D-165 i, ①②): mốc chốt lịch tuần (chỉ nhãn – không khóa sửa) + yêu cầu sửa sau chốt đang chờ duyệt.
  const DOW_FULL = ['Chủ nhật', 'Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7'];
  const lockText = at => { const d = new Date(at); return U.time(at) + ' ' + DOW_FULL[d.getDay()] + ' ' + U.date(at).slice(0, 5); };
  const lockShort = at => { const d = new Date(at); return U.time(at) + ' ' + DOW[(d.getDay() + 6) % 7]; };
  const left = at => { const ms = new Date(at) - new Date(); if (!(ms > 0)) return ''; const h = Math.floor(ms / 36e5), dd = Math.floor(h / 24); return dd ? `${dd} ngày ${h % 24} giờ` : h ? `${h} giờ ${Math.floor(ms / 6e4) % 60} phút` : `${Math.max(1, Math.floor(ms / 6e4))} phút`; };
  const pendTip = x => has(x.pendingQuantity) ? `Đã chốt · chờ Trưởng phòng KD / COO duyệt ${U.num(x.quantity != null ? x.quantity : x.totalQuantity)} → ${U.num(x.pendingQuantity)}${x.pendingDueAt ? ', hạn ' + U.time(x.pendingDueAt) + ' ' + U.date(x.pendingDueAt).slice(0, 5) : ''}${x.pendingRequestNo ? ' (' + x.pendingRequestNo + ')' : ''}` : '';
  const nextMonday = () => U.addDays(mondayOf(Store.ctx.date), 7);
  // DKT-2.2: ô theo buổi đang lọc – số đơn = Σ dòng đơn các buổi chọn (có đơn mà không có buổi đó = 0), gợi ý = Σ dự báo các buổi chọn; gọi lại cho kết quả như cũ.
  const mealOn = () => !st.det && st.meal.size > 0;
  const proj = c => {
    if (!mealOn() || c.status === 'NOCONTRACT') return c;
    const ms = (c.listMeal || []).filter(m => st.meal.has(m.mealType)), fs = ms.filter(m => has(m.forecast));
    return Object.assign({}, c, { quantity: has(c.quantity) ? ms.reduce((a, m) => a + (Number(m.quantity) || 0), 0) : null, forecast: fs.length ? fs.reduce((a, m) => a + Number(m.forecast), 0) : null, pendingQuantity: null });
  };
  const points = () => st.ov ? st.ov.listCustomer.flatMap(c => c.listPoint.map(p => Object.assign({ customerId: c.customerId, customerName: c.customerName, customerCode: c.customerCode }, p, mealOn() ? { rawCell: p.listCell, listCell: p.listCell.map(proj) } : {}))) : [];
  const hasMeal = p => !mealOn() || p.listCell.some(c => { const x = proj(c); return Number(x.quantity) > 0 || Number(x.forecast) > 0; });
  const dm = v => v ? U.date(v).slice(0, 5) : '';
  // Số hiện trên ô: số đơn, chưa có đơn thì số gợi ý (ngoài hợp đồng = 0) – dùng cho cột Cả tuần / tổng (D-169: khách im lặng → số gợi ý thành số đơn).
  const shown = c => c.status === 'NOCONTRACT' ? 0 : has(c.quantity) ? Number(c.quantity) : has(c.forecast) ? Number(c.forecast) : 0;
  const ptTotal = p => p.listCell.reduce((a, c) => a + shown(c), 0);
  const rawTotal = p => (p.rawCell || p.listCell).reduce((a, c) => a + shown(c), 0);
  const stamp = v => v ? U.time(v) + ' ' + dm(v) : '';
  const weekText = () => `${dm(st.week)} – ${U.date(U.addDays(st.week, 6))}`;
  // Lọc chung (tìm không dấu + khách hàng); skipTab: dùng để đếm số trên tab.
  const passQ = p => { const t = U.foldToks(st.q); if (!t.length) return true; const s = U.fold([p.customerName, p.customerCode, p.locationName, p.locationCode].join(' ')); return t.every(x => s.includes(x)); };
  // MENU-SET-3: lọc Menu (OR): EXTRA = có menu thêm · FC = có ô vượt FC theo giá khách.
  const passMf = p => !st.mf.size || (st.mf.has('EXTRA') && p.extraSets > 0) || (st.mf.has('FC') && p.fcOverCells > 0);
  const pass = (p, skipTab) => (skipTab || tabOf(st.tab)[2](p.confirmState)) && (!st.cus.size || st.cus.has(p.customerId)) && hasMeal(p) && passMf(p) && passQ(p);
  const visible = () => points().filter(p => pass(p));
  const canEditOf = f => Store.perm(f.id).edit !== false;
  const openPoint = p => { location.hash = APP.href(`crm-order-week?week=${st.week}&loc=${p.deliveryLocationId}`); };
  const backToList = () => { location.hash = APP.href('crm-order-week?week=' + st.week); };

  APP.register('crm-order-week', (el, f, params) => {
    params = params || {};
    // Tham số (?week= ?tab= từ thẻ việc / Đơn hàng theo ngày) áp 1 lần cho mỗi link; ?loc= = trang chi tiết điểm giao (kể cả link cũ tới tab "Nhập số theo điểm giao").
    const pk = (params.week || '') + '|' + (params.tab || '');
    if (pk !== '|' && pk !== st.lastParam) {
      st.lastParam = pk;
      if (params.week && params.week !== st.week) { st.week = params.week; st.ov = null; st.data = null; st.dataKey = ''; st.sel = new Set(); }
      if (params.tab) st.tab = TAB_ALIAS[String(params.tab).toUpperCase()] || 'all';
    }
    if (!st.week) st.week = nextMonday();
    const det = params.loc || null;
    if (det !== st.det) { st.det = det; st.dtab = 'num'; st.dataKey = ''; st.hist = null; st.histKey = ''; st.dirty = false; window.scrollTo(0, 0); }
    if (!Store.isLive) { el.innerHTML = APP.header(f, '', { noNote: true }) + `<div class="notice gap">${I('alert')}<div>Màn đăng ký suất tuần dùng dữ liệu API – chuyển sang chế độ API để nhập.</div></div>`; return; }
    if (st.det) { detailPage(el, f); loadOv(el, f, false); return; }
    const perm = Store.perm(f.id), canEdit = perm.edit !== false;
    el.innerHTML = APP.header(f, `<button class="btn primary" id="owMain">…</button><button class="btn" id="owSend">${I('export')} Tải phiếu gửi khách</button><button class="btn" id="owUp">${I('upload')} Tải phiếu khách gửi lại</button><button class="btn hide" id="owNow">Về tuần sau</button>`, { noNote: true, noSub: true }) + `
      <input type="file" id="owFiles" accept=".xlsx,.xlsm" multiple hidden>
      <div class="card panel dl-card dl-in ow4-card"><div class="tabs dl-tabs" id="owTabs" role="tablist"></div><div id="owBody"></div></div>`;
    const h1 = el.querySelector('.page-heading h1'); if (h1) h1.insertAdjacentHTML('beforeend', '<span id="owCut" class="ow4-cut"></span>');
    const g = s => el.querySelector(s);
    g('#owNow').onclick = () => goWeek(el, f, nextMonday());
    g('#owMain').onclick = () => mainAct(el, f);
    // Tải phiếu gửi khách (khách không dùng Zalo): chọn từng điểm giao, mỗi tệp tên theo khách · điểm giao · tuần (máy chủ đặt).
    g('#owSend').onclick = () => {
      const all = st.sel.size ? points().filter(p => st.sel.has(p.deliveryLocationId)) : points();
      if (!all.length) return UI.toast('Tuần này chưa có điểm giao nào cần đăng ký', 'ok');
      const todo = p => st.sel.size || p.confirmState === 'UNSENT' || p.confirmState === 'NEW' || p.confirmState === 'WAIT';
      UI.modal({ title: 'Tải phiếu gửi khách', size: 'sm',
        body: `<div class="small muted mb">Chọn điểm giao cần tải phiếu (mỗi điểm một tệp Excel, tên tệp ghi rõ khách · điểm giao · tuần). ${st.sel.size ? 'Các điểm đang tích được chọn sẵn.' : 'Điểm chưa gửi / chờ khách được chọn sẵn.'}</div>
          <label class="row-flex mb" style="gap:8px;align-items:center;min-height:40px;border-bottom:1px solid var(--line, #E8ECE5)"><input type="checkbox" id="owSlAll"><b>Chọn tất cả</b><span class="small muted" id="owSlCnt"></span></label>
          <div style="max-height:52vh;overflow:auto">${all.map((p, i) => `<label class="row-flex" style="gap:8px;align-items:center;min-height:40px"><input type="checkbox" data-owsl="${i}" ${todo(p) ? 'checked' : ''}>
            <span style="flex:1">${esc(p.customerName)} · ${esc(p.locationName)}</span><span class="tag ${todo(p) ? 'warn' : ''}">${esc(p.confirmText || '')}</span></label>`).join('')}</div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="owSlGo">Tải phiếu</button>',
        onMount: (m, close) => {
          const boxes = [...m.querySelectorAll('[data-owsl]')], allBox = m.querySelector('#owSlAll'), btn = m.querySelector('#owSlGo');
          const sync = () => { const n = boxes.filter(b => b.checked).length; allBox.checked = n === boxes.length; allBox.indeterminate = n > 0 && n < boxes.length; m.querySelector('#owSlCnt').textContent = `· đã chọn ${n} / ${boxes.length}`; btn.textContent = n ? `Tải ${n} phiếu` : 'Tải phiếu'; btn.disabled = !n; };
          allBox.onchange = () => { boxes.forEach(b => b.checked = allBox.checked); sync(); };
          boxes.forEach(b => b.onchange = sync); sync();
          btn.onclick = async () => {
            const list = boxes.filter(b => b.checked).map(b => all[+b.dataset.owsl]);
            if (!list.length) return UI.toast('Chọn ít nhất một điểm giao', 'err');
            close();
            let ok = 0;
            for (const p of list) { const r = await Store.download('Order/ExportWeekSlip', { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week }); if (r && r.ok) ok++; }
            UI.toast(`Đã tải ${ok} / ${list.length} phiếu`, ok === list.length ? 'ok' : 'err');
          };
        } });
    };
    // Tải phiếu khách gửi lại: nhiều phiếu một lần – máy chủ tự nhận điểm qua mã ẩn, lưu Nháp.
    const files = g('#owFiles');
    g('#owUp').onclick = () => files.click();
    files.onchange = () => {
      const fl = [...files.files]; files.value = ''; if (!fl.length) return;
      if (fl.some(x => !/\.(xlsx|xlsm)$/i.test(x.name))) return UI.toast('Chỉ nhận tệp .xlsx / .xlsm', 'err');
      const fd = new FormData(); fd.append('weekStart', st.week); fl.forEach(x => fd.append('files', x));
      Store.act('Order/ImportWeekSlips', { json: fd, tables: ['Order'] }).then(r => {
        if (!r.ok || !r.data) return; const d = r.data;
        UI.modal({ title: 'Kết quả tải phiếu', size: 'lg', body: `<div class="mb"><b>${U.num(d.saved)}</b> / ${U.num(d.files)} phiếu đã lưu Nháp · lỗi ${U.num(d.failed)}</div><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Tệp</th><th>Khách · điểm giao</th><th class="num">Ô</th><th>Kết quả</th></tr></thead><tbody>${d.listFile.map(x => `<tr><td>${esc(x.fileName || '')}</td><td>${esc([x.customerName, x.locationName].filter(Boolean).join(' · ') || '–')}</td><td class="num">${U.num(x.cells)}</td><td>${x.ok && x.cells ? `<span class="badge green">Đã lưu Nháp</span>` : x.ok ? `<span class="badge gray">Phiếu trống</span>` : `<span class="badge red">Lỗi</span>`} <span class="small">${esc(x.message || '')}</span>${(x.listError || []).length ? `<div class="small bad">${x.listError.map(esc).join('<br>')}</div>` : ''}</td></tr>`).join('')}</tbody></table></div>`, foot: '<button class="btn primary" data-close>Đóng</button>' });
        loadOv(el, f, true); st.dataKey = '';
      });
    };
    if (!canEdit) { g('#owUp').disabled = true; g('#owUp').title = 'Tài khoản không có quyền Sửa'; }
    if (canEdit && perm.imp === false) { g('#owUp').disabled = true; g('#owUp').title = 'Tài khoản không có quyền Nhập'; }
    if (perm.exp === false) { g('#owSend').disabled = true; g('#owSend').title = 'Tài khoản không có quyền Xuất'; }
    draw(el, f);
    loadOv(el, f, false);
  });
  function goWeek(el, f, wk) { st.week = wk; st.ov = null; st.data = null; st.dataKey = ''; st.hist = null; st.histKey = ''; st.sel = new Set(); draw(el, f); loadOv(el, f, true); }

  // Nút chính đổi theo bước (D-169 h giữ): còn điểm chưa gửi → gửi; khách mới → tab Chưa có số; khách sửa số / chờ khách → mở tab đó; xong → Đã xác nhận đủ.
  const canSend = p => p.confirmState === 'UNSENT' && (p.hasSuggestion || rawTotal(p) > 0);
  // DKT-LATE (anh báo 18/12): khách báo muộn qua điện thoại / Zalo – KD xác nhận thay khách cả điểm Chưa gửi (máy chủ lấy gợi ý cho ngày trống); sau chốt tuần vẫn gửi / xác nhận theo giờ chốt từng ngày (D-169 b ④).
  // DKT-LATE-4: ngày đã qua 20:00 nhưng chưa tới 00:00, điểm chưa có đơn mà có gợi ý → xác nhận được (tạo đơn chờ lãnh đạo duyệt).
  const lateGap = p => (p.listCell || []).some(c => c.lateOpen && c.status === 'NONE' && Number(c.forecast) > 0);
  const canConfirm = p => p.confirmState === 'WAIT' || p.confirmState === 'EDIT' || canSend(p) || lateGap(p);
  function mainStep() {
    const d = st.ov; if (!d) return { t: '…', off: true };
    const unsentReady = points().filter(canSend).length;
    if (unsentReady) return { t: `Gửi khách ${unsentReady} điểm giao`, act: 'send' };
    if (d.newPoints) return { t: `Nhập số ${d.newPoints} điểm khách mới`, act: 'NEED' };
    if (d.editPoints) return { t: `Xem ${d.editPoints} điểm khách sửa số`, act: 'EDIT' };
    if (d.waitPoints) return { t: `Xem ${d.waitPoints} điểm chờ khách`, act: 'WAIT' };
    return { t: d.pointCount ? 'Đã xác nhận đủ cả tuần' : 'Không có điểm giao', off: true };
  }
  function mainAct(el, f) {
    const s = mainStep(); if (s.off) return;
    if (s.act === 'send') return sendDialog(el, f, points().filter(canSend));
    st.tab = s.act; st.sel = new Set(); draw(el, f);
  }
  // Gửi khách bảng tuần: mỗi khách 1 lệnh SendWeek (máy chủ tự chọn Zalo khi khách đã liên kết, không thì phiếu Excel).
  function sendDialog(el, f, list) {
    if (!list.length) return UI.toast('Không có điểm nào chờ gửi', 'ok');
    const byCus = {}; list.forEach(p => (byCus[p.customerId] = byCus[p.customerId] || { name: p.customerName, ids: [], names: [] }, byCus[p.customerId].ids.push(p.deliveryLocationId), byCus[p.customerId].names.push(p.locationName)));
    const cus = Object.entries(byCus);
    UI.confirm(`Gửi khách số suất tuần ${weekText()} cho <b>${list.length}</b> điểm giao (${cus.length} khách):<ul class="small" style="margin:6px 0 0;padding-left:18px">${cus.slice(0, 8).map(([, c]) => `<li>${esc(c.name)} · ${c.names.map(esc).join(', ')}</li>`).join('')}${cus.length > 8 ? `<li>… và ${cus.length - 8} khách khác</li>` : ''}</ul><div class="small muted mt">Số gửi = số đã nhập, ngày trống lấy số gợi ý (tuần gần nhất). Khách đã liên kết Zalo nhận tin ngay; khách khác: bấm "Tải phiếu gửi khách" để gửi phiếu Excel. Khách im lặng → ${st.ov && st.ov.weekLockAt ? esc(lockText(st.ov.weekLockAt)) : 'giờ chốt tuần'} hệ thống tự xác nhận.</div>`, async () => {
      let pts = 0, zalo = 0; const errs = [];
      for (const [id, c] of cus) {
        const r = await Store.act('Order/SendWeek', { json: { weekStart: st.week, customerId: id, listDeliveryLocationId: c.ids }, tables: ['Order', 'OrderLine'], quiet: true });
        if (r.ok && r.data) { pts += r.data.points; zalo += r.data.zaloMessages; errs.push(...(r.data.listError || [])); } else errs.push(c.name + ': ' + (r.message || 'không gửi được'));
      }
      UI.toast(`Đã gửi ${pts} điểm giao${zalo ? ` · ${zalo} tin Zalo` : ''}${errs.length ? ` · ${errs.length} lỗi` : ''}`, errs.length ? 'warn' : 'ok');
      if (errs.length) UI.modal({ title: 'Kết quả gửi khách', body: `<div class="bad small">${errs.map(esc).join('<br>')}</div>`, foot: '<button class="btn primary" data-close>Đóng</button>' });
      st.sel = new Set(); loadOv(el, f, true); st.dataKey = '';
    }, { ok: `Gửi ${list.length} điểm`, title: 'Gửi khách số suất tuần' });
  }
  // KD xác nhận thay khách (khách báo qua điện thoại / email / phiếu / Zalo) – 1 hoặc nhiều điểm (DKT-2.3) – ghi kênh vào nhật ký tuần.
  function confirmDialog(el, f, list, edit) {
    if (!list.length) return UI.toast('Không có điểm nào chờ xác nhận trong các điểm đã chọn', 'ok');
    const p = list[0], one = list.length === 1;
    const ch = p.confirmChannel && p.confirmChannel !== 'SYSTEM' ? p.confirmChannel : p.sentChannel || 'PHONE';
    const diff = edit && one ? p.listCell.filter(c => has(c.quantity) && has(c.forecast) && Number(c.quantity) !== Number(c.forecast)) : [];
    const tot = list.reduce((a, x) => a + ptTotal(x), 0);
    UI.modal({ title: edit && one ? 'Xem & xác nhận số khách sửa' : 'Xác nhận thay khách', size: 'sm',
      body: `${one ? `<div class="mb"><b>${esc(p.customerName)} · ${esc(p.locationName)}</b> – ${U.num(tot)} suất cả tuần.</div>` : `<div class="mb"><b>${list.length}</b> điểm giao – ${U.num(tot)} suất cả tuần:<ul class="small" style="margin:6px 0 0;padding-left:18px">${list.slice(0, 8).map(x => `<li>${esc(x.customerName)} · ${esc(x.locationName)} (${esc(x.confirmText || '')})</li>`).join('')}${list.length > 8 ? `<li>… và ${list.length - 8} điểm khác</li>` : ''}</ul></div>`}
        ${diff.length ? `<div class="small mb">Khách sửa: ${diff.map(c => `<span class="ow3-v chg" style="min-width:0">${DOW[(new Date(U.day(c.date) + 'T00:00').getDay() + 6) % 7]} ${U.num(c.forecast)} → ${U.num(c.quantity)}</span>`).join(' ')}</div>` : ''}
        <div class="field"><label>Khách báo qua *</label><select class="select" id="owCh">${['PHONE', 'ZALO', 'EMAIL', 'EXCEL'].map(k => `<option value="${k}" ${k === ch ? 'selected' : ''}>${CH_VI[k][0].toUpperCase() + CH_VI[k].slice(1)}</option>`).join('')}</select></div>
        <div class="small muted mt">Mỗi ngày có số → đơn Đã xác nhận${list.some(canSend) ? ' (ngày còn trống lấy số gợi ý)' : ''}; ngày đã qua 20:00 hôm trước mà chưa có đơn → tạo đơn theo số gợi ý, chờ lãnh đạo duyệt trước 00:00; ngày đã qua 00:00 – dùng «Thêm đơn phát sinh» ở Đơn hàng theo ngày.${one && !st.det ? ` Cần sửa từng buổi / lựa chọn: <a href="javascript:void 0" id="owToPt">mở chi tiết điểm giao</a>.` : ''}</div>`,
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="owCfGo">Xác nhận${one ? '' : ' ' + list.length + ' điểm'}</button>`,
      onMount: (m, close) => {
        if (m.querySelector('#owToPt')) m.querySelector('#owToPt').onclick = () => { close(); openPoint(p); };
        m.querySelector('#owCfGo').onclick = () => Store.act('Order/ConfirmWeekPoints', { json: { weekStart: st.week, listDeliveryLocationId: list.map(x => x.deliveryLocationId), channel: m.querySelector('#owCh').value, fillSuggestion: list.some(x => canSend(x) || lateGap(x)) }, tables: ['Order', 'OrderLine'] }).then(r => {
          if (!r.ok || !r.data) return; close(); const d = r.data;
          UI.toast(esc((r.res && r.res.responseMessage) || 'Đã xác nhận'), d.failed ? 'warn' : 'ok');
          if (d.listError.length || d.listWarning.length) UI.modal({ title: 'Kết quả xác nhận', body: `${d.listError.length ? `<div class="bad small mb">${d.listError.map(esc).join('<br>')}</div>` : ''}${d.listWarning.length ? `<div class="small muted">${d.listWarning.map(esc).join('<br>')}</div>` : ''}`, foot: '<button class="btn primary" data-close>Đóng</button>' });
          st.sel = new Set(); loadOv(el, f, true); st.dataKey = ''; st.hist = null; st.histKey = '';
        });
      } });
  }

  function head(el, f) {
    const d = st.ov, nm = nextMonday();
    const now = el.querySelector('#owNow'); if (now) now.classList.toggle('hide', st.week === nm);
    const cut = el.querySelector('#owCut');
    if (cut) cut.innerHTML = !d || !d.weekLockAt ? '' : d.weekLocked ? `<span class="ow3-tag g" title="Sau mốc vẫn sửa được theo giờ chốt từng ngày (20:00 hôm trước)">Đã chốt tuần · ${esc(lockText(d.weekLockAt))}</span>`
      : `<span class="ow3-tag" title="Chốt tuần ${esc(lockText(d.weekLockAt))} – dòng Chờ khách im lặng sẽ tự xác nhận theo số gợi ý">Chốt tuần ${left(d.weekLockAt) ? 'sau ' + left(d.weekLockAt) : esc(lockShort(d.weekLockAt))}</span>`;
    const btn = el.querySelector('#owMain'); if (!btn) return;
    const s = mainStep();
    btn.textContent = s.t; btn.disabled = !!s.off || (s.act === 'send' && !canEditOf(f)); btn.classList.toggle('primary', !s.off);
  }
  function draw(el, f) {
    head(el, f);
    if (st.det) return drawDetail(el, f);
    const box = el.querySelector('#owBody'); if (!box) return;
    if (!st.ov) { el.querySelector('#owTabs').innerHTML = ''; box.innerHTML = `${toolbar()}<div class="muted small ow4-pad">Đang tải…</div>`; bindTool(el, f, box); return; }
    drawOv(el, f, box);
  }
  function loadOv(el, f, force) {
    const key = st.week + '|' + (Store.ctx.branch || '');
    if (!force && st.ovKey === key && st.ov) return draw(el, f);
    st.ovKey = key;
    Store.query('Order/GetWeekOverview', { WeekStart: st.week, BranchId: Store.ctx.branch }).then(x => {
      if (st.ovKey !== key || !el.isConnected) return;
      if (!x.ok || !x.data) { const b = el.querySelector('#owBody'); if (b) b.innerHTML = `<div class="notice warn">${I('alert')}<div>${esc(x.message || 'Không tải được tuần')}</div></div>`; return; }
      st.ov = x.data; st.meal = new Set([...st.meal].filter(m => (x.data.listMealType || []).length > 1 && x.data.listMealType.includes(m)));
      if (st.init !== st.week) { st.init = st.week; st.closed = new Set(points().length > 80 ? st.ov.listCustomer.map(c => c.customerId) : []); } // DKT-2.5: không phân trang – mở sẵn khi ≤ 80 điểm giao
      const ids = new Set(points().map(p => p.deliveryLocationId)); st.sel = new Set([...st.sel].filter(id => ids.has(id)));
      draw(el, f);
    });
  }

  // ---------- Danh sách: tab + thanh công cụ + ma trận tuần ----------
  // Một số mỗi ô: xám nghiêng = gợi ý (chưa xác nhận, bằng số gợi ý) · cam = khác gợi ý (số gợi ý gạch ngang bên dưới) · xanh = đã xác nhận · ? = khách mới · — = ngoài hợp đồng.
  const editable = (p, c, canEdit) => canEdit && !mealOn() && !c.afterCutoff && c.status !== 'LOCKED' && c.status !== 'NOCONTRACT' && !has(c.pendingQuantity);
  function cell(p, c, di, pi, canEdit) {
    if (c.status === 'NOCONTRACT') return `<span class="ow3-v off" title="Ngoài hợp đồng">—</span>`;
    const ed = editable(p, c, canEdit), attr = ed ? ` data-owe="${pi}|${di}" tabindex="0" role="button" aria-label="Sửa số ${DOW[di]}"` : '';
    const pend = has(c.pendingQuantity) ? ` <span title="${esc(pendTip(c))}">⏳</span>` : '';
    if (!has(c.quantity) && !has(c.forecast)) return p.confirmState === 'NEW' ? `<span class="ow3-v new${ed ? ' ed' : ''}"${attr} title="Khách mới – chưa có số tuần trước">?</span>` : `<span class="ow3-v off${ed ? ' ed' : ''}"${attr} title="Chưa có số">—</span>`;
    const v = has(c.quantity) ? Number(c.quantity) : Number(c.forecast), ok = c.status === 'CONFIRMED' || c.status === 'LOCKED';
    const changed = has(c.quantity) && has(c.forecast) && Number(c.forecast) !== v;
    // Có đơn mà không có số gợi ý (KD / khách nhập số mới) cũng tô cam – khác gợi ý.
    const cls = ok ? 'ok' : changed || (has(c.quantity) && !has(c.forecast)) ? 'chg' : 'sug';
    const tip = changed ? `Gợi ý ${U.num(c.forecast)} → ${U.num(v)}` : has(c.quantity) && !has(c.forecast) && !ok ? 'Số mới (không có số gợi ý) – ' + (ST_VI[c.status] || '') : ok ? (ST_VI[c.status] || '') + (c.orderNumber ? ' · ' + c.orderNumber : '') : has(c.quantity) ? (ST_VI[c.status] || '') + ' · bằng số gợi ý' : 'Số gợi ý (tuần gần nhất) – chưa có đơn';
    return `<span class="ow3-v ${cls}${ed ? ' ed' : ''}"${attr} title="${esc(pendTip(c) || tip)}">${U.num(v)}</span>${pend}${changed ? `<span class="ow3-old">${U.num(c.forecast)}</span>` : ''}`;
  }
  // MENU-SET-3: nhãn menu thêm (rê chuột: T2 Trưa: tên menu số suất) + ô vượt FC theo giá khách.
  function setTags(p) {
    const a = [];
    if (p.extraSets > 0) a.push(`<span class="ow3-tag g ow4-mt" title="${esc((p.listExtraText || []).join('\n') || 'Có menu thêm')}">+${U.num(p.extraSets)} menu</span>`);
    if (p.fcOverCells > 0) a.push(`<span class="ow3-tag ow4-mt" title="${U.num(p.fcOverCells)} ô có giá nguyên liệu suất vượt FC mục tiêu theo giá khách – chỉ cảnh báo">Vượt FC</span>`);
    return a.join('');
  }
  function stateBox(p) {
    const meta = [];
    if (p.confirmState === 'WAIT') meta.push(`Gửi ${CH_VI[p.sentChannel] || ''} ${stamp(p.sentAt)}`.replace(/\s+/g, ' ').trim());
    else if (p.confirmState === 'NEW') meta.push('Khách mới – chưa có số tuần trước');
    else if (p.confirmState === 'UNSENT') meta.push(p.hasSuggestion ? `Có số gợi ý tuần ${dm(st.ov.suggestFrom)}` : rawTotal(p) > 0 ? 'Đã nhập số – chưa gửi khách' : 'Chưa có số gợi ý');
    else meta.push([p.confirmBy, p.confirmChannel && p.confirmChannel !== 'SYSTEM' ? 'qua ' + (CH_VI[p.confirmChannel] || '') : '', stamp(p.confirmAt)].filter(Boolean).join(' · '));
    const auto = p.confirmState === 'WAIT' && st.ov.weekLockAt && !st.ov.weekLocked ? `<div class="m">Im lặng → tự xác nhận ${esc(lockShort(st.ov.weekLockAt))}</div>` : '';
    return `<div class="ow3-st"><div class="w"><span class="ow3-dot" style="background:${CF_DOT[p.confirmState] || '#C9CFC6'}"></span>${esc(p.confirmText || '')}</div>${meta.filter(Boolean).map(m => `<div class="m">${esc(m)}</div>`).join('')}${auto}</div>`;
  }
  // Nút trên dòng theo tình huống; trên trang chi tiết bỏ nút chỉ để mở chính trang đó (Nhập số / Sửa).
  function rowBtn(p, pi, canEdit, inDetail) {
    if (!canEdit) return '';
    const b = (act, t, prim) => `<button class="btn sm${prim ? ' primary' : ''}" data-owa="${act}|${pi}">${t}</button>`;
    switch (p.confirmState) {
      case 'UNSENT': return canSend(p) ? (st.ov.weekLocked ? b('conf', 'Xác nhận thay khách', 1) : b('send', 'Gửi khách', 1)) : inDetail ? '' : b('pt', 'Nhập số', 1);
      case 'NEW': return inDetail ? '' : b('pt', 'Nhập số', 1);
      case 'WAIT': return b('conf', 'Xác nhận thay khách');
      case 'EDIT': return b('edit', 'Xem &amp; xác nhận', 1);
      case 'CONFIRMED': return lateGap(p) ? b('conf', 'Xác nhận thay khách', 1) : inDetail ? '' : b('pt', 'Sửa');
      default: return inDetail ? '' : b('pt', 'Nhập số');
    }
  }
  // DKT-2.2 (D-177 c, c2): ô tìm không dấu → Tuần ‹ › → Khách hàng (chọn nhiều) → bên phải tổng suất tuần (thành tiền + số điểm giao trong chú thích).
  // DKT-2.2: "Buổi" chỉ hiện khi tuần có từ 2 buổi trở lên.
  const mealTypes = () => (st.ov && st.ov.listMealType) || [];
  function toolbar() {
    const nm = nextMonday(), rel = st.week === nm ? 'tuần sau' : st.week === U.addDays(nm, -7) ? 'tuần này' : '';
    const vis = st.ov ? visible() : [], all = vis.reduce((a, p) => a + ptTotal(p), 0);
    const tip = st.ov ? `${U.num(all)} suất${mealOn() ? ' buổi ' + [...st.meal].map(m => MEAL_LABEL[m] || m).join(', ') : ''} (số đơn, ngày chưa có đơn lấy số gợi ý) · ${U.money(st.ov.totalAmount)} chưa VAT (ô đã có đơn, cả tuần) · ${U.num(vis.length)} điểm giao` : '';
    return `<div class="toolbar dl-tool ow4-tool"><div class="dl-search">${I('search')}<input class="input" id="owQ" placeholder="Tìm khách, điểm giao…" value="${esc(st.q)}" aria-label="Tìm khách hàng, điểm giao">${st.q ? '<button type="button" class="dl-qx" id="owQx" aria-label="Xóa tìm">✕</button>' : ''}</div>
      <span class="ow4-wk"><button class="btn sm icon" id="owPrev" title="Tuần trước" aria-label="Tuần trước">‹</button><span class="ow4-wl">Tuần ${weekText()}${rel ? ` <span class="small muted">${rel}</span>` : ''}</span><button class="btn sm icon" id="owNext" title="Tuần kế tiếp" aria-label="Tuần kế tiếp">›</button></span>
      <button type="button" class="dl-dd${st.cus.size ? ' on' : ''}" id="owCusDd" aria-haspopup="dialog">Khách hàng${st.cus.size ? ` <span class="n">${st.cus.size}</span>` : ''} <span class="dl-car">▾</span></button>
      ${mealTypes().length > 1 ? `<button type="button" class="dl-dd${st.meal.size ? ' on' : ''}" id="owMealDd" aria-haspopup="dialog">${st.meal.size === 1 ? 'Buổi: ' + esc(MEAL_LABEL[[...st.meal][0]] || [...st.meal][0]) : 'Buổi'}${st.meal.size > 1 ? ` <span class="n">${st.meal.size}</span>` : ''} <span class="dl-car">▾</span></button>` : ''}
      ${st.mf.size || points().some(p => p.extraSets > 0 || p.fcOverCells > 0) ? `<button type="button" class="dl-dd${st.mf.size ? ' on' : ''}" id="owMfDd" aria-haspopup="dialog">Menu${st.mf.size ? ` <span class="n">${st.mf.size}</span>` : ''} <span class="dl-car">▾</span></button>` : ''}
      <span class="grow"></span>${st.ov ? `<span class="dl-res ow4-res" title="${esc(tip)}"><b>${U.num(all)}</b> suất tuần</span>` : ''}
      <div class="dl-pop hide" id="owPop" role="dialog"></div></div>`;
  }
  function bindTool(el, f, box) {
    const q = box.querySelector('#owQ');
    if (q) q.oninput = () => { st.q = q.value; clearTimeout(st.t); st.t = setTimeout(() => { drawOv(el, f, box); const n = box.querySelector('#owQ'); if (n) { n.focus(); n.setSelectionRange(n.value.length, n.value.length); } }, 200); };
    const qx = box.querySelector('#owQx'); if (qx) qx.onclick = () => { st.q = ''; drawOv(el, f, box); };
    const pv = box.querySelector('#owPrev'), nx = box.querySelector('#owNext');
    if (pv) pv.onclick = () => goWeek(el, f, U.addDays(st.week, -7));
    if (nx) nx.onclick = () => goWeek(el, f, U.addDays(st.week, 7));
    const dd = box.querySelector('#owCusDd'), pop = box.querySelector('#owPop');
    if (!dd || !pop) return;
    pop.onclick = e => e.stopPropagation();
    const mf = box.querySelector('#owMfDd');
    if (mf) mf.onclick = e => {
      e.stopPropagation();
      if (!pop.classList.contains('hide') && pop.dataset.k === 'mf') { pop.classList.add('hide'); return; }
      pop.dataset.k = 'mf';
      const n = k => points().filter(p => pass(p, 1) && tabOf(st.tab)[2](p.confirmState) && (k === 'EXTRA' ? p.extraSets > 0 : p.fcOverCells > 0)).length;
      pop.innerHTML = `<div class="dl-pl">${[['EXTRA', 'Có menu thêm'], ['FC', 'Vượt FC theo giá khách']].map(([k, t]) => `<label><input type="checkbox" value="${k}" ${st.mf.has(k) ? 'checked' : ''}><span>${t}</span><span class="n">${U.num(n(k))}</span></label>`).join('')}</div><div class="dl-pf"><button type="button" class="lk" data-clr>Bỏ chọn</button><button type="button" class="btn sm primary" data-ok>Xong</button></div>`;
      const tb = box.querySelector('.ow4-tool').getBoundingClientRect(), b = mf.getBoundingClientRect();
      pop.style.left = Math.max(0, Math.min(b.left - tb.left, tb.width - 300)) + 'px'; pop.style.top = (b.bottom - tb.top + 6) + 'px';
      pop.classList.remove('hide');
      pop.querySelectorAll('.dl-pl input').forEach(c => c.onchange = () => { c.checked ? st.mf.add(c.value) : st.mf.delete(c.value); });
      const done = () => { pop.classList.add('hide'); st.sel = new Set(); drawOv(el, f, box); };
      pop.querySelector('[data-clr]').onclick = () => { st.mf = new Set(); done(); };
      pop.querySelector('[data-ok]').onclick = done;
      document.addEventListener('click', () => { if (pop.isConnected && !pop.classList.contains('hide')) done(); }, { once: true });
    };
    const md = box.querySelector('#owMealDd');
    if (md) md.onclick = e => {
      e.stopPropagation();
      if (!pop.classList.contains('hide') && pop.dataset.k === 'meal') { pop.classList.add('hide'); return; }
      pop.dataset.k = 'meal';
      pop.innerHTML = `<div class="dl-pl">${mealTypes().map(m => `<label><input type="checkbox" value="${m}" ${st.meal.has(m) ? 'checked' : ''}><span>${esc(MEAL_LABEL[m] || m)}</span></label>`).join('')}</div><div class="small muted dl-none">Đang lọc buổi: số trên ô là số của buổi đã chọn – sửa số cả ngày thì bỏ lọc.</div><div class="dl-pf"><button type="button" class="lk" data-clr>Bỏ chọn</button><button type="button" class="btn sm primary" data-ok>Xong</button></div>`;
      const tb = box.querySelector('.ow4-tool').getBoundingClientRect(), b = md.getBoundingClientRect();
      pop.style.left = Math.max(0, Math.min(b.left - tb.left, tb.width - 300)) + 'px'; pop.style.top = (b.bottom - tb.top + 6) + 'px';
      pop.classList.remove('hide');
      pop.querySelectorAll('.dl-pl input').forEach(c => c.onchange = () => { c.checked ? st.meal.add(c.value) : st.meal.delete(c.value); });
      const done = () => { pop.classList.add('hide'); st.sel = new Set(); drawOv(el, f, box); };
      pop.querySelector('[data-clr]').onclick = () => { st.meal = new Set(); done(); };
      pop.querySelector('[data-ok]').onclick = done;
      document.addEventListener('click', () => { if (pop.isConnected && !pop.classList.contains('hide')) done(); }, { once: true });
    };
    dd.onclick = e => {
      e.stopPropagation();
      if (!pop.classList.contains('hide') && pop.dataset.k === 'cus') { pop.classList.add('hide'); return; }
      pop.dataset.k = 'cus';
      const cus = st.ov ? st.ov.listCustomer : [];
      const cnt = c => c.listPoint.filter(p => tabOf(st.tab)[2](p.confirmState) && passQ(Object.assign({ customerName: c.customerName, customerCode: c.customerCode }, p))).length;
      const list = t => { const k = U.fold(t); return cus.filter(c => !k || U.fold(c.customerName + ' ' + (c.customerCode || '')).includes(k)).map(c => `<label class="${cnt(c) || st.cus.has(c.customerId) ? '' : 'dis'}"><input type="checkbox" value="${c.customerId}" ${st.cus.has(c.customerId) ? 'checked' : ''}><span>${esc(c.customerName || c.customerCode || '')}</span><span class="n">${U.num(cnt(c))}</span></label>`).join('') || '<div class="muted small dl-none">Không có lựa chọn</div>'; };
      pop.innerHTML = `${cus.length > 8 ? '<div class="dl-ps"><input class="input" placeholder="Tìm khách hàng…" aria-label="Tìm trong lựa chọn"></div>' : ''}<div class="dl-pl">${list('')}</div><div class="dl-pf"><button type="button" class="lk" data-clr>Bỏ chọn</button><button type="button" class="btn sm primary" data-ok>Xong</button></div>`;
      const tb = box.querySelector('.ow4-tool').getBoundingClientRect(), b = dd.getBoundingClientRect();
      pop.style.left = Math.max(0, Math.min(b.left - tb.left, tb.width - 300)) + 'px'; pop.style.top = (b.bottom - tb.top + 6) + 'px';
      pop.classList.remove('hide');
      const wire = () => pop.querySelectorAll('.dl-pl input').forEach(c => c.onchange = () => { c.checked ? st.cus.add(c.value) : st.cus.delete(c.value); });
      const pi = pop.querySelector('.dl-ps input'); if (pi) { pi.oninput = () => { pop.querySelector('.dl-pl').innerHTML = list(pi.value); wire(); }; pi.focus(); }
      wire();
      const done = () => { pop.classList.add('hide'); st.sel = new Set(); drawOv(el, f, box); };
      pop.querySelector('[data-clr]').onclick = () => { st.cus = new Set(); done(); };
      pop.querySelector('[data-ok]').onclick = done;
      document.addEventListener('click', () => { if (pop.isConnected && !pop.classList.contains('hide')) done(); }, { once: true });
    };
  }
  function drawOv(el, f, box) {
    const d = st.ov, days = d.listDate.map(U.day), canEdit = canEditOf(f), flat = points();
    // Tab: số theo tìm / khách đang lọc; "Chưa có số" ẩn khi 0 (đang đứng ở tab đó mà hết khách mới → sang Chưa gửi).
    const cntT = t => flat.filter(p => pass(p, 1) && t[2](p.confirmState)).length;
    if (st.tab === 'NEED' && !flat.some(p => p.confirmState === 'NEW')) st.tab = 'UNSENT';
    el.querySelector('#owTabs').innerHTML = TABS.map(t => { const n = cntT(t); if (t[0] === 'NEED' && !n && st.tab !== 'NEED') return ''; return `<button type="button" class="tab ${st.tab === t[0] ? 'active' : ''}" data-owt="${t[0]}" role="tab" aria-selected="${st.tab === t[0]}">${t[1]}<span class="dl-c ${t[3] && n ? 'w' : ''}">${U.num(n)}</span></button>`; }).join('');
    el.querySelectorAll('[data-owt]').forEach(b => b.onclick = () => { st.tab = b.dataset.owt; st.sel = new Set(); drawOv(el, f, box); });
    const rows = flat.filter(p => pass(p)), byCus = [];
    rows.forEach(p => { let c = byCus.find(x => x.id === p.customerId); if (!c) byCus.push(c = { id: p.customerId, name: p.customerName || p.customerCode || '', pts: [] }); c.pts.push(p); });
    const idxOf = p => flat.findIndex(x => x.deliveryLocationId === p.deliveryLocationId);
    const sum = a => a.reduce((s, v) => s + (Number(v) || 0), 0);
    const selN = st.sel.size, selPts = flat.filter(p => st.sel.has(p.deliveryLocationId));
    const nSend = selPts.filter(canSend).length, nConf = selPts.filter(canConfirm).length;
    const tool = selN && canEdit ? `<div class="dl-bulk ow4-bulk"><span class="dl-bn">Đã chọn <b>${U.num(selN)}</b> điểm giao</span><span class="dl-bb"><button class="btn sm primary" id="owBSend" ${nSend ? '' : 'disabled'} title="${nSend ? '' : 'Không có điểm Chưa gửi (đã có số) trong các điểm đã chọn'}">Gửi khách ${U.num(nSend)} điểm</button><button class="btn sm" id="owBConf" ${nConf ? '' : 'disabled'} title="${nConf ? '' : 'Không có điểm Chưa gửi (đã có số) / Chờ khách / Khách sửa số trong các điểm đã chọn'}">Xác nhận thay khách${nConf ? ' ' + U.num(nConf) + ' điểm' : ''}</button></span><button type="button" class="btn sm" id="owBClr">Bỏ chọn</button></div>` : toolbar();
    const foot = `<div class="ow4-foot"><span class="ow3-leg small muted"><span><span class="ow3-v sug">123</span> gợi ý (chưa xác nhận)</span><span><span class="ow3-v chg">123</span> khác gợi ý</span><span><span class="ow3-v ok">123</span> đã xác nhận</span><span><span class="ow3-v new">?</span> chưa có số</span><span>⏳ đã chốt, chờ duyệt sửa</span></span><span class="small muted ow4-hint">${mealOn() ? 'Đang lọc buổi – số theo buổi đã chọn; bỏ lọc Buổi để sửa số cả ngày, hoặc bấm tên điểm giao → chi tiết sửa từng buổi' : 'Bấm số để sửa (Enter lưu · Esc bỏ) – số cả ngày chia theo tỷ lệ buổi / lựa chọn · bấm tên điểm giao → chi tiết'}</span>${byCus.length > 1 ? `<span class="ow4-fb"><button class="btn sm" id="owOpenAll">Mở tất cả</button><button class="btn sm" id="owCloseAll">Thu gọn</button></span>` : ''}</div>`;
    if (!rows.length) { box.innerHTML = tool + `<div class="empty">${flat.length ? 'Không có điểm giao nào khớp tab / bộ lọc.' : 'Tuần này không có khách nào có hợp đồng hiệu lực.'}</div>`; bindOv(el, f, box, byCus, flat, rows); return; }
    const allSel = rows.every(p => st.sel.has(p.deliveryLocationId));
    const ck = p => canEdit ? `<label class="ow4-ck"><input type="checkbox" data-ows="${p.deliveryLocationId}" ${st.sel.has(p.deliveryLocationId) ? 'checked' : ''} aria-label="Chọn ${esc(p.locationName || '')}"></label>` : '';
    const th = days.map(k => `<th>${DOW[(new Date(k + 'T00:00').getDay() + 6) % 7]} ${dm(k)}</th>`).join('');
    const desk = `<div class="table-wrap"><table class="fw-table ow3-table ow4-table"><colgroup><col class="ck"><col class="name">${days.map(() => '<col>').join('')}<col class="tot"><col class="cf"><col class="act"></colgroup><thead><tr><th class="dl-ck">${canEdit ? `<label class="ow4-ck"><input type="checkbox" id="owSelAll" ${allSel ? 'checked' : ''} aria-label="Chọn cả bảng"></label>` : ''}</th><th class="l">Khách hàng / điểm giao</th>${th}<th>Cả tuần</th><th class="l">Xác nhận</th><th></th></tr></thead><tbody>${byCus.map((c, ci) => {
      const closed = st.closed.has(c.id), isNew = flat.filter(p => p.customerId === c.id).every(p => p.confirmState === 'NEW');
      const tot = days.map((_, di) => sum(c.pts.map(p => shown(p.listCell[di]))));
      return `<tr class="fw-cus${closed ? ' closed' : ''}" data-owc="${ci}"><td></td><td class="l fw-name"><span class="fw-chev">▾</span> ${esc(c.name)} <span class="small muted" style="font-weight:400">· ${c.pts.length} điểm</span>${isNew ? ' <span class="ow3-tag">khách mới</span>' : ''}</td>${tot.map(v => `<td>${v ? U.num(v) : '<span class="muted">–</span>'}</td>`).join('')}<td class="tot">${U.num(sum(tot))}</td><td></td><td></td></tr>`
        + (closed ? '' : c.pts.map(p => { const pi = idxOf(p); return `<tr class="fw-sub${st.sel.has(p.deliveryLocationId) ? ' dl-on' : ''}"><td class="dl-ck">${ck(p)}</td><td class="l"><a href="javascript:void 0" class="ow4-pt" data-owo="${pi}" title="Xem chi tiết điểm giao">${esc(p.locationName || '')}</a>${setTags(p)}</td>${p.listCell.map((x, di) => `<td>${cell(p, x, di, pi, canEdit)}</td>`).join('')}<td class="tot">${U.num(ptTotal(p))}</td><td class="l">${stateBox(p)}</td><td class="r">${rowBtn(p, pi, canEdit)}</td></tr>`; }).join(''));
    }).join('')}</tbody><tfoot><tr class="fw-foot"><td></td><td class="l">Tổng ${U.num(rows.length)} điểm giao</td>${days.map((_, di) => `<td>${U.num(sum(rows.map(p => shown(p.listCell[di]))))}</td>`).join('')}<td>${U.num(sum(rows.map(ptTotal)))}</td><td></td><td></td></tr></tfoot></table></div>`;
    const mob = `<div class="fw-mob">${byCus.map((c, ci) => `<div class="fw-card${st.closed.has(c.id) ? ' closed' : ''}"><div class="fw-card-h" data-owm="${ci}"><b><span class="fw-chev">▾</span> ${esc(c.name)}</b><span class="small muted">${U.num(sum(c.pts.map(ptTotal)))} suất</span></div>${st.closed.has(c.id) ? '' : c.pts.map(p => { const pi = idxOf(p); return `<div class="fw-card-r"><div class="spread"><span class="row-flex ow4-mn">${ck(p)}<a href="javascript:void 0" class="ow4-pt" data-owo="${pi}"><b>${esc(p.locationName || '')}</b></a>${setTags(p)}</span><span class="small muted">${U.num(ptTotal(p))} suất</span></div>${stateBox(p)}<div class="fw-days">${p.listCell.map((x, di) => `<label><span class="small muted">${DOW[di]} ${dm(days[di])}</span>${cell(p, x, di, pi, canEdit)}</label>`).join('')}</div><div class="ow3-mact">${rowBtn(p, pi, canEdit)}</div></div>`; }).join('')}</div>`).join('')}</div>`;
    box.innerHTML = tool + `<div class="fw-desk">${desk}</div>${mob}` + foot;
    bindOv(el, f, box, byCus, flat, rows);
  }
  function bindOv(el, f, box, byCus, flat, rows) {
    bindTool(el, f, box);
    const g = s => box.querySelector(s);
    if (g('#owBSend')) g('#owBSend').onclick = () => sendDialog(el, f, flat.filter(p => st.sel.has(p.deliveryLocationId) && canSend(p)));
    if (g('#owBConf')) g('#owBConf').onclick = () => confirmDialog(el, f, flat.filter(p => st.sel.has(p.deliveryLocationId) && canConfirm(p)), false);
    if (g('#owBClr')) g('#owBClr').onclick = () => { st.sel = new Set(); drawOv(el, f, box); };
    if (g('#owSelAll')) g('#owSelAll').onchange = e => { rows.forEach(p => e.target.checked ? st.sel.add(p.deliveryLocationId) : st.sel.delete(p.deliveryLocationId)); drawOv(el, f, box); };
    box.querySelectorAll('[data-ows]').forEach(c => { c.onclick = e => e.stopPropagation(); c.onchange = () => { c.checked ? st.sel.add(c.dataset.ows) : st.sel.delete(c.dataset.ows); drawOv(el, f, box); }; });
    if (g('#owOpenAll')) g('#owOpenAll').onclick = () => { byCus.forEach(x => st.closed.delete(x.id)); drawOv(el, f, box); };
    if (g('#owCloseAll')) g('#owCloseAll').onclick = () => { byCus.forEach(x => st.closed.add(x.id)); drawOv(el, f, box); };
    const toggle = i => { const id = byCus[i].id; st.closed.has(id) ? st.closed.delete(id) : st.closed.add(id); drawOv(el, f, box); };
    box.querySelectorAll('tr.fw-cus').forEach(tr => tr.onclick = () => toggle(+tr.dataset.owc));
    box.querySelectorAll('[data-owm]').forEach(h => h.onclick = () => toggle(+h.dataset.owm));
    box.querySelectorAll('[data-owo]').forEach(a => a.onclick = e => { e.stopPropagation(); const p = flat[+a.dataset.owo]; if (p) openPoint(p); });
    bindRowBtns(el, f, box, flat);
    // Sửa tại ô: số tổng của ngày → Order/SaveWeekTotals (máy chủ chia theo tỷ lệ buổi / lựa chọn, lưu Nháp / giữ trạng thái gửi khách).
    box.querySelectorAll('[data-owe]').forEach(sp => {
      const start = e => {
        if (e) e.stopPropagation(); if (sp.dataset.on) return; sp.dataset.on = '1';
        const [pi, di] = sp.dataset.owe.split('|').map(Number), p = flat[pi], c = p.listCell[di];
        const cur = has(c.quantity) ? Number(c.quantity) : has(c.forecast) ? Number(c.forecast) : '';
        const inp = document.createElement('input'); inp.className = 'input ow3-in'; inp.inputMode = 'numeric'; inp.value = cur; inp.setAttribute('aria-label', `Số suất ${DOW[di]}`);
        sp.replaceWith(inp); inp.focus(); inp.select();
        let done = false;
        const finish = keep => {
          if (done) return; done = true;
          const v = inp.value.replace(/\D/g, '');
          if (!keep || v === '' || Number(v) === cur && has(c.quantity)) { drawOv(el, f, box); return; }
          Store.act('Order/SaveWeekTotals', { json: { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week, listDay: [{ mealDate: U.day(c.date), quantity: Number(v) }] }, tables: ['Order', 'OrderLine', 'ApprovalRequest'], quiet: true }).then(r => {
            if (!r.ok || !r.data) { UI.toast(esc(r.message || 'Không lưu được'), 'err'); drawOv(el, f, box); return; }
            const bad = (r.data.listDay || []).filter(x => ['ERROR', 'APPROVAL', 'SKIPPED'].includes(x.action) && x.message).map(x => dm(x.mealDate) + ': ' + esc(x.message)).concat((r.data.listWarning || []).map(esc));
            UI.toast(bad.length ? bad.join('<br>') : `Đã lưu ${p.locationName} · ${DOW[di]}: ${U.num(Number(v))} suất`, bad.length ? 'warn' : 'ok');
            st.dataKey = ''; st.hist = null; st.histKey = ''; loadOv(el, f, true);
          });
        };
        inp.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); finish(true); } else if (e.key === 'Escape') { e.preventDefault(); finish(false); } });
        inp.addEventListener('blur', () => finish(true));
        inp.addEventListener('click', e => e.stopPropagation());
      };
      sp.onclick = start;
      sp.onkeydown = e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); start(e); } };
    });
  }
  function bindRowBtns(el, f, root, flat) {
    root.querySelectorAll('[data-owa]').forEach(b => b.onclick = e => {
      e.stopPropagation(); const [act, i] = b.dataset.owa.split('|'), p = flat[+i]; if (!p) return;
      if (act === 'send') sendDialog(el, f, [p]);
      else if (act === 'conf') confirmDialog(el, f, [p], false);
      else if (act === 'edit') confirmDialog(el, f, [p], true);
      else openPoint(p);
    });
  }

  // ---------- Trang chi tiết điểm giao (DKT-2.4, D-177 f) ----------
  function detailPage(el, f) {
    el.innerHTML = `<div class="breadcrumb"><a href="${APP.href(APP.home())}">Trang chủ</a><span>›</span><span>${esc(f.grp)}</span><span>›</span><a href="javascript:void 0" data-owback>${esc(f.name)}</a><span>›</span><strong id="owDNo">…</strong></div>
      <div class="ow4-dh"><button class="btn sm" data-owback title="Về danh sách (giữ tab, bộ lọc, tuần)">‹ Danh sách</button><div class="ow4-dt"><h1 id="owDT">…</h1><div class="small muted" id="owDM"></div></div><span class="grow"></span><div class="dp-nav" id="owDNav"></div><div class="row-flex ow4-dact" id="owDAct"></div></div>
      <div class="card panel dl-card dl-in ow4-card"><div class="tabs dl-tabs" role="tablist"><button type="button" class="tab" data-owdt="num">Số theo menu</button><button type="button" class="tab" data-owdt="hist">Lịch sử</button></div><div id="owBody" class="ow4-pad"></div></div>`;
    el.querySelectorAll('[data-owback]').forEach(b => b.onclick = () => { if (st.dirty && !window.confirm('Có số chưa lưu – bỏ qua và về danh sách?')) return; backToList(); });
    el.querySelectorAll('[data-owdt]').forEach(b => b.onclick = () => { st.dtab = b.dataset.owdt; drawDetail(el, f); });
    drawDetail(el, f);
  }
  function curPoint() { return points().find(x => x.deliveryLocationId === st.det) || null; }
  function drawDetail(el, f) {
    const box = el.querySelector('#owBody'); if (!box || !el.querySelector('#owDT')) return;
    el.querySelectorAll('[data-owdt]').forEach(t => t.classList.toggle('active', t.dataset.owdt === st.dtab));
    if (!st.ov) { box.innerHTML = '<div class="muted small">Đang tải…</div>'; return; }
    const p = curPoint();
    if (!p) { el.querySelector('#owDT').textContent = 'Không tìm thấy điểm giao'; el.querySelector('#owDNo').textContent = ''; box.innerHTML = `<div class="empty">Điểm giao không có trong tuần ${weekText()} (chưa có hợp đồng hiệu lực).</div>`; return; }
    const flat = points(), vis = visible(), list = vis.some(x => x.deliveryLocationId === p.deliveryLocationId) ? vis : flat, k = list.findIndex(x => x.deliveryLocationId === p.deliveryLocationId);
    el.querySelector('#owDNo').textContent = p.locationName || '';
    el.querySelector('#owDT').textContent = p.locationName || '';
    document.title = (p.locationName || '') + ' · ' + f.name + ' | DELI-CARE';
    el.querySelector('#owDM').innerHTML = `${esc(p.customerName || '')} · Tuần ${weekText()} · <span class="ow3-dot" style="background:${CF_DOT[p.confirmState] || '#C9CFC6'}"></span> ${esc(p.confirmText || '')} · <b>${U.num(ptTotal(p))}</b> suất`;
    const nav = el.querySelector('#owDNav'), go = j => { if (st.dirty && !window.confirm('Có số chưa lưu – bỏ qua và chuyển điểm?')) return; openPoint(list[j]); };
    nav.innerHTML = list.length > 1 ? `<button class="btn sm icon" data-owdn="-1" ${k <= 0 ? 'disabled' : ''} title="Điểm trước" aria-label="Điểm trước">‹</button><span class="small muted">${k + 1} / ${list.length}</span><button class="btn sm icon" data-owdn="1" ${k >= list.length - 1 ? 'disabled' : ''} title="Điểm sau" aria-label="Điểm sau">›</button>` : '';
    nav.querySelectorAll('[data-owdn]').forEach(b => b.onclick = () => go(k + Number(b.dataset.owdn)));
    const act = el.querySelector('#owDAct'); act.innerHTML = rowBtn(p, flat.findIndex(x => x.deliveryLocationId === p.deliveryLocationId), canEditOf(f), true);
    bindRowBtns(el, f, act, flat);
    if (st.dtab === 'hist') drawHist(el, f, box, p); else drawPoint(el, f, box, p);
  }

  // ---------- Trang chi tiết – tab Số theo menu (MENU-SET-3; nội dung tab "Nhập số theo điểm giao" cũ) ----------
  function loadPoint(el, f, p, force) {
    const key = [p.customerId, p.deliveryLocationId, st.week].join('|');
    if (!force && st.dataKey === key) return;
    st.dataKey = key; st.data = null;
    Store.query('Order/GetWeek', { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week }).then(x => {
      if (st.dataKey !== key || !el.isConnected) return;
      if (!x.ok || !x.data) { UI.toast(x.message || 'Không tải được lưới tuần', 'err'); return; }
      st.data = x.data; fill(); st.dirty = false; if (st.det && st.dtab === 'num') drawDetail(el, f);
    });
  }
  function fill() { st.qty = {}; (st.data.listRow || []).forEach((r, ri) => r.listCell.forEach((c, di) => { st.qty[cellKey(ri, di)] = Number(c.quantity) || 0; })); }
  function groups() {
    const out = []; (st.data.listRow || []).forEach((r, ri) => { const k = r.contractMealId + '|' + (r.shiftId || ''); let g = out.find(x => x.k === k); if (!g) { g = { k, r, rows: [] }; out.push(g); } g.rows.push({ r, ri }); });
    return out;
  }
  function totals() {
    const day = Array(7).fill(0), money = Array(7).fill(0);
    (st.data.listRow || []).forEach((r, ri) => r.listCell.forEach((c, di) => { const v = Number(st.qty[cellKey(ri, di)]) || 0; day[di] += v; money[di] += v * (Number(c.unitPrice) || 0); }));
    return { day, money };
  }
  const warn = (v, avg) => has(avg) && avg > 0 && v > 0 && Math.abs(v - avg) / avg > 0.3;
  function drawPoint(el, f, box, p) {
    const canEdit = canEditOf(f);
    loadPoint(el, f, p, false);
    const nav = `<div class="row-flex mb">${canEdit ? `<button class="btn sm" id="owCopy">${I('history')} Chép số tuần trước</button>` : ''}<button class="btn sm" id="owPrint">${I('down')} In phiếu</button>${canEdit ? `<button class="btn primary sm" id="owConfPt">${I('check')} Xác nhận điểm này</button>${st.dirty ? `<button class="btn orange sm" id="owSaveAll">${I('ok')} Lưu nháp các ô đã điền</button>` : ''}` : ''}</div>`;
    const d = st.data;
    if (!d) { box.innerHTML = nav + '<div class="muted small">Đang tải lưới tuần…</div>'; bindNav(el, f, box, p); return; }
    if (!d.listRow.length) { box.innerHTML = nav + `<div class="notice warn">${I('alert')}<div>${esc((d.listWarning || [])[0] || 'Khách chưa có hợp đồng hiệu lực trong tuần này.')}</div></div>`; bindNav(el, f, box, p); return; }
    const t = totals();
    let h = `<div class="table-wrap"><table class="table dc-table ow-grid"><colgroup><col class="ow-c0">${d.listDay.map(() => '<col>').join('')}</colgroup><thead><tr><th class="ow-first">Bữa / menu</th>${d.listDay.map((x, di) => `<th class="${x.locked ? 'ow-lock' : ''}" title="${esc(x.lockReason || '')}">${DOW[di]} ${U.date(x.mealDate).slice(0, 5)}${x.locked ? ' <span class="badge gray">Khóa</span>' : ''}${x.orderNumber ? `<span class="ow-ord"><a href="javascript:void 0" data-ow-order="${x.orderId}">${esc(x.orderNumber)}</a></span><span class="small muted">${esc(x.statusName || '')}</span>` : ''}${has(x.pendingQuantity) ? `<span class="small" title="${esc(pendTip(x))}">⏳ chờ duyệt → ${U.num(x.pendingQuantity)}</span>` : ''}</th>`).join('')}</tr></thead><tbody>`;
    groups().forEach(g => {
      const price = g.r.listCell.map(c => c.unitPrice).find(v => v != null), closed = st.collapsed.has(g.k);
      const gsum = di => g.rows.reduce((a, x) => a + (Number(st.qty[cellKey(x.ri, di)]) || 0), 0);
      h += `<tr class="ow-meal ow-meal-h${closed ? ' closed' : ''}" data-owg="${esc(g.k)}"><td class="ow-first"><span class="fw-chev">▾</span> ${esc(mealName(g.r))}${g.r.shiftName && g.r.shiftName.toLowerCase() !== mealName(g.r).toLowerCase() ? ` <span class="small muted">· ca ${esc(g.r.shiftName)}</span>` : ''}<div class="small muted" style="font-weight:400">${price != null ? U.money(price) + '/suất · ' + (d.fcTargetPct ? 'trần FC ' + U.money(Math.round(price * d.fcTargetPct / 100)) + ' · ' : '') : ''}${g.rows.length > 1 ? g.rows.length + ' menu' : '1 menu'}</div>${canEdit && g.rows.some(x => x.r.isDefault && x.r.menuOptionNo) && d.listDay.some((x, di) => !x.locked && g.rows.some(y => y.r.isDefault && y.r.listCell[di].available)) ? `<button type="button" class="btn sm ow-addset" data-owadd="${esc(g.k)}" title="Thêm menu khác cho bữa này – số suất chuyển từ menu mặc định, tổng bữa không đổi">+ Thêm menu</button>` : ''}</td>${d.listDay.map((_, di) => `<td class="num" data-ows="${esc(g.k)}|${di}"><b>${U.num(gsum(di))}</b></td>`).join('')}</tr>`;
      if (closed) return;
      g.rows.forEach(({ r, ri }) => {
        h += `<tr class="${r.isDefault ? '' : 'ow-extra'}"><td class="ow-first">${r.menuOptionNo ? (r.isDefault ? 'Mặc định<div class="small muted" style="font-weight:400">theo thực đơn tuần</div>' : (() => { const ns = [...new Set(r.listCell.filter(c => c.setName && Number(c.quantity) > 0).map(c => c.setName))]; return ns.length === 1 ? `${esc(ns[0])}<div class="small muted" style="font-weight:400">menu thêm</div>` : 'Menu thêm'; })()) : 'Chưa có thực đơn'}</td>${r.listCell.map((c, di) => {
          if (!c.available) return '<td class="ow-cell ow-na"><span class="muted">–</span></td>';
          const v = st.qty[cellKey(ri, di)] || 0, w = warn(v, c.average4Weeks);
          const tip = (c.setName ? c.setName + ': ' : '') + (c.dishText || '') + (has(c.fcPct) ? ` · FC ${U.num(c.fcPct, 1)}% giá khách${c.fcOver ? ' – vượt mục tiêu ' + U.num(st.data.fcTargetPct) + '%' : ''}` : '') + (has(c.average4Weeks) ? ' · TB 4 tuần ' + U.num(c.average4Weeks) : '') + (w ? ' · ⚠ lệch > 30%' : '');
          const fc = has(c.fcPct) ? `<span class="ow-fc${c.fcOver ? ' over' : ''}">FC ${U.num(c.fcPct, 0)}%</span>` : '';
          return `<td class="ow-cell ${c.locked ? 'ow-lock' : ''}" title="${esc(tip)}"><div class="row-flex" style="flex-wrap:nowrap;gap:3px;justify-content:center">${w ? '<span class="ow-warn" aria-label="Lệch hơn 30% so trung bình 4 tuần">⚠</span>' : ''}<input class="input ow-qty" inputmode="numeric" data-ow="${cellKey(ri, di)}" value="${v || ''}" ${c.locked || !canEdit ? 'disabled' : ''}></div>${fc}${c.setName ? `<div class="ow-set">${esc(c.setName)}</div>` : ''}<div class="ow-dish">${esc(c.dishText || (r.menuOptionNo ? '' : 'Chưa có thực đơn'))}</div></td>`;
        }).join('')}</tr>`;
      });
    });
    h += `<tr class="ow-tot"><td class="ow-first">Tổng suất</td>${t.day.map((v, di) => `<td class="num" data-owt="${di}">${U.num(v)}</td>`).join('')}</tr>`;
    h += `<tr class="ow-tot"><td class="ow-first">Thành tiền</td>${t.money.map((v, di) => `<td class="num" data-owmn="${di}">${U.num(v, 0)}</td>`).join('')}</tr></tbody></table></div>`;
    box.innerHTML = nav + h + `<div class="small muted mt">Mỗi ô = số suất của menu; chữ nhỏ = tên menu + món (rê chuột xem đủ + FC + TB 4 tuần). "+ Thêm menu" chuyển suất từ Mặc định sang menu khác (tối đa ${U.num(d.maxSetsPerMeal || 3)} menu / bữa); sửa số menu thêm thì Mặc định tự bù, về 0 = bỏ menu đó. FC so với giá khách – chỉ cảnh báo. ⚠ lệch &gt; 30% so TB 4 tuần cùng thứ – chỉ cảnh báo. Gõ số rồi rời ô = lưu Nháp. Ngày đã chốt khóa – sửa qua "Yêu cầu thay đổi sau giờ chốt".</div>`;
    bindNav(el, f, box, p);
    bindGrid(el, f, box, p);
  }
  function cellsOf(filterFn) {
    const out = [];
    st.data.listRow.forEach((r, ri) => r.listCell.forEach((c, di) => { if (c.locked || !c.available || (filterFn && !filterFn(ri, di))) return; out.push({ mealDate: String(c.mealDate).slice(0, 10), contractMealId: r.contractMealId, shiftId: r.shiftId || null, menuOptionNo: r.menuOptionNo || null, quantity: Number(st.qty[cellKey(ri, di)]) || 0 }); }));
    return out;
  }
  function save(el, f, p, cells, confirm, zeroReasonCode) {
    return Store.act('Order/SaveWeek', { json: { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week, confirm, zeroReasonCode: zeroReasonCode || null, listCell: cells }, tables: ['Order', 'OrderLine', 'ApprovalRequest'], quiet: !confirm }).then(r => {
      if (!r.ok || !r.data) { if (!confirm) UI.toast(esc(r.message || 'Không lưu được'), 'err'); return r; }
      const bad = (r.data.listDay || []).filter(x => ['ERROR', 'APPROVAL', 'SKIPPED'].includes(x.action) && x.message);
      if (r.data.week) { st.data = r.data.week; fill(); st.dirty = false; }
      if (bad.length) UI.toast(bad.map(x => U.date(x.mealDate).slice(0, 5) + ': ' + esc(x.message)).join('<br>'), 'warn');
      else UI.toast(confirm ? esc((r.res && r.res.responseMessage) || 'Đã xác nhận') : 'Đã lưu Nháp', 'ok');
      loadOv(el, f, true); st.hist = null; st.histKey = '';
      return r;
    });
  }
  function bindNav(el, f, box, p) {
    const b = s => box.querySelector(s);
    b('#owPrint').onclick = () => Store.download('Order/ExportWeekSlip', { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week });
    if (!st.data) return;
    const pull = (path, msg) => Store.query(path, { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week }).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không lấy được số'), 'err');
      let n = 0;
      (x.data.listRow || []).forEach(r => { const ri = st.data.listRow.findIndex(y => y.contractMealId === r.contractMealId && (y.shiftId || null) === (r.shiftId || null) && (y.menuOptionNo || null) === (r.menuOptionNo || null)); if (ri < 0) return;
        r.listCell.forEach((c, di) => { const own = st.data.listRow[ri].listCell[di]; if (own.locked || !own.available || !(Number(c.quantity) > 0) || (Number(st.qty[cellKey(ri, di)]) || 0) > 0) return; st.qty[cellKey(ri, di)] = Number(c.quantity); n++; }); });
      st.dirty = n > 0; UI.toast(n ? `${msg}: điền ${n} ô trống – bấm "Lưu nháp các ô đã điền"` : esc((x.data.listWarning || [])[0] || 'Không có số để điền vào ô trống'), n ? 'ok' : 'warn'); draw(el, f);
    });
    if (b('#owCopy')) b('#owCopy').onclick = () => pull('Order/CopyPreviousWeek', 'Chép tuần trước');
    if (b('#owSaveAll')) b('#owSaveAll').onclick = () => save(el, f, p, cellsOf(), false);
    if (b('#owConfPt')) b('#owConfPt').onclick = () => {
      const cells = cellsOf(), total = cells.reduce((a, c) => a + c.quantity, 0);
      // FIX-E2E-1.4 (#51): cả tuần 0 suất → cảnh báo + bắt chọn lý do (máy chủ kiểm lại, ghi nhật ký điểm giao).
      if (!total) return UI.modal({ title: 'Cả tuần 0 suất', size: 'sm',
        body: `<div class="notice warn"><div>Điểm <b>${esc(p.locationName)}</b> chưa có suất nào trong tuần – không đơn nào được tạo. Nếu khách thật sự không ăn, chọn lý do để ghi nhận; nếu chưa có số, bấm Hủy và nhập số.</div></div><div class="field mt"><label>Lý do *</label><select class="select" id="owZr"><option value="">— Chọn lý do —</option>${((Store.refList && Store.refList('OrderZeroWeekReason')) || []).map(z => `<option value="${esc(z.code)}">${esc(z.name || z.code)}</option>`).join('')}</select></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="owZrGo">Xác nhận 0 suất</button>',
        onMount: (m, close) => m.querySelector('#owZrGo').onclick = () => { const z = m.querySelector('#owZr').value; if (!z) return UI.toast('Chọn lý do tuần 0 suất', 'err'); save(el, f, p, cells, true, z).then(r => { if (r && r.ok) close(); }); } });
      UI.confirm(`Xác nhận <b>${esc(p.locationName)}</b>: ${U.num(total)} suất cả tuần. Mỗi ngày có số → 1 đơn <b>Đã xác nhận</b>; ngày đã chốt bỏ qua.`, () => save(el, f, p, cells, true), { ok: 'Xác nhận điểm này' });
    };
    box.querySelectorAll('[data-owadd]').forEach(b2 => b2.onclick = e => { e.stopPropagation(); addSetDialog(el, f, p, b2.dataset.owadd); });
    box.querySelectorAll('[data-owg]').forEach(tr => tr.onclick = () => { const k = tr.dataset.owg; st.collapsed.has(k) ? st.collapsed.delete(k) : st.collapsed.add(k); draw(el, f); });
    box.querySelectorAll('[data-ow-order]').forEach(a => a.onclick = () => APP.openDetail('Order', a.dataset.owOrder));
  }
  function bindGrid(el, f, box, p) {
    box.querySelectorAll('[data-ow]').forEach(inp => {
      const [ri, di] = inp.dataset.ow.split('|').map(Number);
      inp.addEventListener('input', () => {
        inp.value = inp.value.replace(/\D/g, ''); st.qty[inp.dataset.ow] = Number(inp.value) || 0;
        const t = totals();
        t.day.forEach((v, k) => { const a = box.querySelector(`[data-owt="${k}"]`); if (a) a.textContent = U.num(v); const m = box.querySelector(`[data-owmn="${k}"]`); if (m) m.textContent = U.num(t.money[k], 0); });
        groups().forEach(g => { const c = box.querySelector(`[data-ows="${g.k}|${di}"]`); if (c) c.innerHTML = `<b>${U.num(g.rows.reduce((a, x) => a + (Number(st.qty[cellKey(x.ri, di)]) || 0), 0))}</b>`; });
      });
      inp.onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); inp.blur(); } };
      // Lưu Nháp khi rời ô: gửi cả ngày đó (mọi lựa chọn) để đơn trong ngày đúng số.
      inp.onchange = () => {
        const row = st.data.listRow[ri], orig = Number(row.listCell[di].quantity) || 0, v = Number(st.qty[inp.dataset.ow]) || 0;
        if (v === orig) return;
        // MENU-SET-3: ô menu thêm → SaveWeekSet (Mặc định tự bù; 0 = bỏ menu). Còn ô khác chưa lưu thì lưu cả ngày như cũ.
        if (!row.isDefault && row.menuOptionNo && !dirtyOther(ri, di)) return saveSet(el, f, p, { mealDate: String(row.listCell[di].mealDate).slice(0, 10), contractMealId: row.contractMealId, shiftId: row.shiftId || null, menuOptionNo: row.menuOptionNo, quantity: v });
        save(el, f, p, cellsOf((r2, d2) => d2 === di), false);
      };
    });
  }

  // ---------- MENU-SET-3: thêm / sửa menu thêm ----------
  // Còn ô khác (ngoài ô đang sửa) đã gõ mà chưa lưu → không gọi SaveWeekSet (máy chủ tính Mặc định theo số đã lưu).
  function dirtyOther(ri0, di0) {
    return st.data.listRow.some((r, ri) => r.listCell.some((c, di) => !(ri === ri0 && di === di0) && c.available && !c.locked && (Number(st.qty[cellKey(ri, di)]) || 0) !== (Number(c.quantity) || 0)));
  }
  function saveSet(el, f, p, body) {
    return Store.act('Order/SaveWeekSet', { json: Object.assign({ customerId: p.customerId, deliveryLocationId: p.deliveryLocationId }, body), tables: ['Order', 'OrderLine', 'ApprovalRequest', 'Menu', 'MenuLine'], quiet: true }).then(r => {
      if (!r.ok || !r.data) { UI.toast(esc(r.message || 'Không lưu được'), 'err'); if (st.data) { fill(); draw(el, f); } return r; }
      const bad = (r.data.listDay || []).filter(x => ['ERROR', 'APPROVAL', 'SKIPPED'].includes(x.action) && x.message);
      if (r.data.week) { st.data = r.data.week; fill(); st.dirty = false; }
      UI.toast(bad.length ? bad.map(x => esc(x.message)).join('<br>') : esc((r.res && r.res.responseMessage) || 'Đã lưu'), bad.length ? 'warn' : 'ok');
      loadOv(el, f, true); st.hist = null; st.histKey = ''; draw(el, f);
      return r;
    });
  }
  function addSetDialog(el, f, p, gk) {
    if (dirtyOther(-1, -1)) return UI.toast('Còn ô đã gõ chưa lưu – bấm "Lưu nháp các ô đã điền" trước khi thêm menu', 'warn');
    const g = groups().find(x => x.k === gk); if (!g) return;
    const def = g.rows.find(x => x.r.isDefault && x.r.menuOptionNo); if (!def) return;
    const days = st.data.listDay.map((x, di) => ({ x, di })).filter(({ x, di }) => !x.locked && def.r.listCell[di].available);
    if (!days.length) return UI.toast('Không còn ngày nào chưa chốt để thêm menu', 'warn');
    const left = di => Number(def.r.listCell[di].quantity) || 0;
    const first = (days.find(({ di }) => left(di) > 0) || days[0]).di;
    UI.modal({ title: 'Thêm menu – ' + esc(mealName(g.r)), size: 'md',
      body: `<div class="small muted mb">Số suất chuyển từ menu mặc định sang menu chọn – tổng suất bữa không đổi. Tối đa ${U.num(st.data.maxSetsPerMeal || 3)} menu / bữa.</div>
        <div class="field"><label>Ngày *</label><select class="select" id="owSD">${days.map(({ x, di }) => `<option value="${di}" ${di === first ? 'selected' : ''}>${DOW[di]} ${U.date(x.mealDate).slice(0, 5)} – mặc định ${U.num(left(di))} suất</option>`).join('')}</select></div>
        <div class="field"><label>Menu *</label><div id="owSL" class="ow-setl"><div class="muted small">Đang tải danh sách menu…</div></div></div>
        <div class="field"><label>Số suất *</label><input class="input" id="owSQ" inputmode="numeric" placeholder="Số suất chuyển sang menu này"><div class="small muted" id="owSH"></div></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="owSGo">Thêm menu</button>',
      onMount: (m, close) => {
        let pick = null;
        const q = m.querySelector('#owSQ'), hint = () => { const di = Number(m.querySelector('#owSD').value); m.querySelector('#owSH').textContent = 'Mặc định còn ' + U.num(left(di) - (Number(q.value) || 0)) + ' suất'; };
        const load = () => {
          const di = Number(m.querySelector('#owSD').value), box = m.querySelector('#owSL'); pick = null; hint();
          box.innerHTML = '<div class="muted small">Đang tải danh sách menu…</div>';
          Store.query('Order/GetWeekSetOptions', { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, mealDate: String(def.r.listCell[di].mealDate).slice(0, 10), contractMealId: g.r.contractMealId, ...(g.r.shiftId ? { shiftId: g.r.shiftId } : {}) }).then(x => {
            const list = (x.ok && x.list) || [];
            if (!x.ok) { box.innerHTML = `<div class="notice warn"><div>${esc(x.message || 'Không lấy được danh sách menu')}</div></div>`; return; }
            if (!list.length) { box.innerHTML = '<div class="muted small">Chưa có menu Đang dùng nào cho bữa này (Danh sách menu).</div>'; return; }
            box.innerHTML = list.map((o, i) => { const dis = o.current; return `<label class="ow-seto${dis ? ' dis' : ''}"><input type="radio" name="owSet" value="${i}" ${dis ? 'disabled' : ''}><span class="t"><b>${esc(o.name || o.code || '')}</b>${o.current ? ' <span class="small muted">· đang là mặc định</span>' : o.usedSameDay ? ' <span class="small muted">· đã có – cộng thêm suất</span>' : ''}<span class="small muted d">${esc((o.listDish || []).join(', '))}</span></span><span class="ow-fc${o.over ? ' over' : ''}" title="Giá nguyên liệu suất so với giá khách">${has(o.fcPct) ? 'FC ' + U.num(o.fcPct, 0) + '%' : 'Chưa có FC'}</span></label>`; }).join('');
            box.querySelectorAll('input[name=owSet]').forEach(r => r.onchange = () => { pick = list[Number(r.value)]; });
          });
        };
        m.querySelector('#owSD').onchange = load; q.oninput = () => { q.value = q.value.replace(/\D/g, ''); hint(); };
        load();
        m.querySelector('#owSGo').onclick = () => {
          const di = Number(m.querySelector('#owSD').value), n = Number(q.value) || 0;
          if (!pick) return UI.toast('Chọn menu', 'err');
          if (n <= 0) return UI.toast('Nhập số suất', 'err');
          if (n > left(di)) return UI.toast(`Menu mặc định chỉ còn ${U.num(left(di))} suất`, 'err');
          saveSet(el, f, p, { mealDate: String(def.r.listCell[di].mealDate).slice(0, 10), contractMealId: g.r.contractMealId, shiftId: g.r.shiftId || null, setId: pick.setId, quantity: n }).then(r => { if (r && r.ok) close(); });
        };
      } });
  }
  // ---------- Trang chi tiết – tab Lịch sử (không phải chọn lại điểm) ----------
  // Tóm tắt thay đổi đơn: trạng thái (Nháp → Đã gửi → Đã xác nhận…), tổng suất, số suất từng dòng – số trước → sau.
  const ch = (x, f) => (x.listChange || []).find(c => c.field === f);
  const stv = v => (UI.statusVi && UI.statusVi('Order', 'Status', v)) || v || '–';
  const qv = v => has(v) && v !== '' ? U.num(Number(v)) : '–';
  function histTitle(x) {
    const s = ch(x, 'Status');
    if (x.entityName === 'OrderLine') return (x.action === 'Added' ? 'Thêm dòng' : x.action === 'Deleted' ? 'Bỏ dòng' : 'Sửa số dòng');
    if (s && s.to === 'Confirmed') return 'Xác nhận';
    if (s && s.to === 'Submitted') return 'Gửi';
    if (s && s.to === 'Locked') return 'Chốt';
    if (s && s.to === 'Cancelled') return 'Hủy';
    return x.action === 'Added' ? 'Tạo đơn' : (x.actionName || x.action || '');
  }
  function histDetail(x) {
    const parts = [], s = ch(x, 'Status'), t = ch(x, 'TotalQuantity'), q = ch(x, 'Quantity'), mt = ch(x, 'MealType'), op = ch(x, 'MenuOptionNo'), n = ch(x, 'Note');
    if (s) parts.push('Trạng thái: ' + (s.from ? stv(s.from) + ' → ' : '') + stv(s.to));
    if (t) parts.push('Tổng suất: ' + qv(t.from) + ' → ' + qv(t.to));
    if (q) parts.push((mt ? (MEAL_LABEL[String(mt.to || '').toUpperCase()] || mt.to) + (op && op.to ? ' LC' + op.to : '') + ': ' : 'Số suất: ') + qv(q.from) + ' → ' + qv(q.to));
    if (n && n.to) parts.push('Ghi chú: ' + String(n.to).slice(0, 140));
    return parts.length ? '<div class="small">' + parts.map(esc).join(' · ') + '</div>' : '';
  }
  function drawHist(el, f, box, p) {
    const ids = p.listCell.filter(c => c.orderId).map(c => ({ id: c.orderId, no: c.orderNumber, day: c.date }));
    box.innerHTML = `<div class="small muted mb">Ai nhập / sửa / xác nhận / tải phiếu / khách gửi qua bot, thời điểm, số trước → sau (lịch sử đơn của điểm giao trong tuần).</div><div id="owHist">${ids.length ? '<div class="muted small">Đang tải…</div>' : '<div class="empty">Điểm giao chưa có đơn nào trong tuần.</div>'}</div>`;
    if (!ids.length) return;
    const key = p.deliveryLocationId + '|' + st.week + '|' + ids.map(x => x.id).join(',');
    const render = list => { const h = box.querySelector('#owHist'); if (!h) return; h.innerHTML = list.length ? `<div class="timeline">${list.map(x => `<div class="tl ${/DELETE|REJECT|CANCEL/i.test(x.action || '') ? 'red' : /INSERT|CREATE/i.test(x.action || '') ? '' : 'orange'}"><b>${esc(x.no || '')} · ${U.date(U.day(x.day)).slice(0, 5)} – ${esc(histTitle(x))}</b>${histDetail(x)}<small>${esc(U.dt(String(x.at || '').replace(/\.\d+$/, '')))} · ${esc(x.byName || 'Hệ thống')}${x.comment ? ' · ' + esc(x.comment) : ''}</small></div>`).join('')}</div>` : '<div class="empty">Chưa có lịch sử.</div>'; };
    if (st.histKey === key && st.hist) return render(st.hist);
    st.histKey = key;
    Promise.all(ids.map(o => Store.query('Common/GetHistory', { resource: 'Order', id: o.id }).then(x => (x.ok ? x.list || [] : []).map(h => Object.assign({ no: o.no, day: o.day }, h))))).then(lists => {
      if (st.histKey !== key) return;
      st.hist = lists.flat().sort((a, b) => String(b.at || '').localeCompare(String(a.at || ''))); render(st.hist);
    });
  }
})();

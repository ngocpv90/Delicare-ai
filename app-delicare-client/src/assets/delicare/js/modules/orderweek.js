/* DKT-1.4 (D-169) – Đăng ký suất tuần v3, mô phỏng docs/frontend-handoff/assets/dang-ky-suat-tuan-v3/index.html:
 * phần đầu 2 dòng (tuần ‹ › · đếm ngược chốt tuần · 1 nút chính đổi theo bước · menu ⋯; tiến độ 4 bước + tổng suất / thành tiền) ·
 * tab Tổng quan tuần: chip lọc theo trạng thái xác nhận, mỗi ô 1 số (xám nghiêng = gợi ý, cam = khác gợi ý, xanh = đã xác nhận, ? = khách mới),
 * bấm số sửa tại ô (Order/SaveWeekTotals), cột Xác nhận (ai · kênh · giờ) + nút theo dòng (Gửi / Xác nhận thay khách / Xem & xác nhận / Sửa / Nhập số).
 * Tab Nhập số theo điểm giao (buổi → lựa chọn × ngày) và Lịch sử giữ như UI-6.6.
 * API: Order/GetWeekOverview · SendWeek · SaveWeekTotals · ConfirmWeekPoints · ImportWeekSlips · ExportWeekSlip · GetWeek · SaveWeek · CopyPreviousWeek · Common/GetHistory. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const MEAL_LABEL = { SANG: 'Sáng', TRUA: 'Trưa', TOI: 'Tối', DEM: 'Đêm' };
  const DOW = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  const mondayOf = ymd => { const d = new Date(ymd + 'T00:00'); return U.addDays(ymd, -((d.getDay() + 6) % 7)); };
  const mealName = r => MEAL_LABEL[String(r.mealType || '').toUpperCase()] || r.mealName || r.mealType || '';
  const has = v => v !== null && v !== undefined;
  const short = v => { v = Number(v) || 0; return v >= 1e9 ? U.num(Math.round(v / 1e7) / 100) + " tỷ" : v >= 1e6 ? U.num(Math.round(v / 1e5) / 10) + " tr" : U.num(v); };
  const ST_VI = { NONE: 'Chưa đăng ký', DRAFT: 'Nháp', SUBMITTED: 'Khách gửi – chờ xác nhận', CONFIRMED: 'Đã xác nhận', LOCKED: 'Đã chốt', NOCONTRACT: 'Ngoài hợp đồng', MIXED: 'Nhiều trạng thái' };
  const ST_CLS = { NONE: 'none', DRAFT: 'draft', SUBMITTED: 'bot', CONFIRMED: 'ok', LOCKED: 'lock', NOCONTRACT: 'nc', MIXED: 'draft' };
  // DKT-1.4: trạng thái xác nhận của điểm giao (máy chủ trả ConfirmState) → chấm màu, nhóm chip lọc.
  const CF_DOT = { CONFIRMED: '#7FA43A', EDIT: '#E8833A', WAIT: '#C9CFC6', UNSENT: '#E24B4A', NEW: '#E24B4A', NONE: '#C9CFC6' };
  const CF_GRP = { all: () => true, edit: s => s === 'EDIT', wait: s => s === 'WAIT', unsent: s => s === 'UNSENT' || s === 'NEW', ok: s => s === 'CONFIRMED' };
  const CH_VI = { ZALO: 'Zalo', EXCEL: 'phiếu Excel', PHONE: 'điện thoại', EMAIL: 'email', SYSTEM: 'hệ thống' };
  // Trạng thái màn giữ khi vẽ lại (Store tải bảng xong gọi APP.refresh).
  const st = { week: '', tab: 'ov', ov: null, ovKey: '', closed: new Set(), init: '', q: '', flt: 'all', cur: -1, data: null, dataKey: '', qty: {}, dirty: false, collapsed: new Set(), hist: null, histKey: '' };
  const cellKey = (ri, di) => ri + '|' + di;
  // KD-1.4 (D-165 i, ①②): mốc chốt lịch tuần (chỉ nhãn – không khóa sửa) + yêu cầu sửa sau chốt đang chờ duyệt.
  const DOW_FULL = ['Chủ nhật', 'Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7'];
  const lockText = at => { const d = new Date(at); return U.time(at) + ' ' + DOW_FULL[d.getDay()] + ' ' + U.date(at).slice(0, 5); };
  const lockShort = at => { const d = new Date(at); return U.time(at) + ' ' + DOW[(d.getDay() + 6) % 7]; };
  const left = at => { const ms = new Date(at) - new Date(); if (!(ms > 0)) return ''; const h = Math.floor(ms / 36e5), dd = Math.floor(h / 24); return dd ? `${dd} ngày ${h % 24} giờ` : h ? `${h} giờ ${Math.floor(ms / 6e4) % 60} phút` : `${Math.max(1, Math.floor(ms / 6e4))} phút`; };
  const pendTip = x => has(x.pendingQuantity) ? `Đã chốt · chờ Trưởng phòng KD / COO duyệt ${U.num(x.quantity != null ? x.quantity : x.totalQuantity)} → ${U.num(x.pendingQuantity)}${x.pendingDueAt ? ', hạn ' + U.time(x.pendingDueAt) + ' ' + U.date(x.pendingDueAt).slice(0, 5) : ''}${x.pendingRequestNo ? ' (' + x.pendingRequestNo + ')' : ''}` : '';
  const nextMonday = () => U.addDays(mondayOf(Store.ctx.date), 7);
  const points = () => st.ov ? st.ov.listCustomer.flatMap(c => c.listPoint.map(p => Object.assign({ customerId: c.customerId, customerName: c.customerName }, p))) : [];
  const dm = v => v ? U.date(v).slice(0, 5) : '';
  // Số hiện trên ô: số đơn, chưa có đơn thì số gợi ý (ngoài hợp đồng = 0) – dùng cho cột Cả tuần / tổng (D-169: khách im lặng → số gợi ý thành số đơn).
  const shown = c => c.status === 'NOCONTRACT' ? 0 : has(c.quantity) ? Number(c.quantity) : has(c.forecast) ? Number(c.forecast) : 0;
  const ptTotal = p => p.listCell.reduce((a, c) => a + shown(c), 0);
  const stamp = v => v ? U.time(v) + ' ' + dm(v) : '';

  APP.register('crm-order-week', (el, f, params) => {
    const perm = Store.perm(f.id), canEdit = perm.edit !== false;
    // UI-6.15: mở từ Đơn hàng theo ngày – đúng tuần (?week=) và đúng điểm giao (?loc=), áp 1 lần cho mỗi link.
    const pk = params && (params.week || params.loc) ? (params.week || '') + '|' + (params.loc || '') : '';
    if (pk && pk !== st.lastParam) { st.lastParam = pk; if (params.week) { st.week = params.week; st.ov = null; st.data = null; st.dataKey = ''; } if (params.loc) { st.tab = 'pt'; st.wantLoc = params.loc; } }
    if (!st.week) st.week = nextMonday();
    if (!Store.isLive) { el.innerHTML = APP.header(f, '', { noNote: true }) + `<div class="notice gap">${I('alert')}<div>Màn đăng ký suất tuần dùng dữ liệu API – chuyển sang chế độ API để nhập.</div></div>`; return; }
    el.innerHTML = APP.header(f, '', { noNote: true }) + `
      <div class="card panel mb" id="owHead">
        <div class="ow3-row">
          <span class="ow3-week"><button class="btn sm" id="owPrev" title="Tuần trước" aria-label="Tuần trước">‹</button><span id="owLbl"></span><button class="btn sm" id="owNext" title="Tuần kế tiếp" aria-label="Tuần kế tiếp">›</button></span>
          <span id="owCut"></span><span class="ow3-sp"></span>
          <button class="btn primary" id="owMain">…</button>
          <span class="c360-actions"><button class="btn more" id="owMore" aria-label="Thao tác khác" title="Thao tác khác">⋯</button>
            <span class="c360-more hide" id="owMenu"><button id="owSend">Tải phiếu gửi khách (Excel)</button><button id="owUp">Tải phiếu khách gửi lại (nhiều tệp)</button><button id="owNow">Về tuần sau</button></span></span>
          <input type="file" id="owFiles" accept=".xlsx,.xlsm" multiple hidden>
        </div>
        <div class="ow3-row r2"><ol class="ow3-prog" id="owProg"></ol><span class="ow3-sp"></span><span id="owStat"></span></div>
      </div>
      <div class="card panel"><div class="tabs"><button class="tab" data-owtab="ov">Tổng quan tuần</button><button class="tab" data-owtab="pt">Nhập số theo điểm giao</button><button class="tab" data-owtab="hist">Lịch sử</button></div><div id="owBody"></div></div>`;
    const g = s => el.querySelector(s);
    const go = wk => { st.week = wk; st.ov = null; st.data = null; st.dataKey = ''; st.hist = null; st.histKey = ''; draw(el, f); loadOv(el, f, true); };
    g('#owPrev').onclick = () => go(U.addDays(st.week, -7)); g('#owNext').onclick = () => go(U.addDays(st.week, 7)); g('#owNow').onclick = () => go(nextMonday());
    el.querySelectorAll('[data-owtab]').forEach(t => t.onclick = () => { st.tab = t.dataset.owtab; draw(el, f); });
    const menu = g('#owMenu');
    g('#owMore').onclick = e => { e.stopPropagation(); menu.classList.toggle('hide'); if (!menu.classList.contains('hide')) document.addEventListener('click', () => menu.classList.add('hide'), { once: true }); };
    g('#owMain').onclick = () => mainAct(el, f);
    // Tải phiếu gửi khách (khách không dùng Zalo): chọn từng điểm giao, mỗi tệp tên theo khách · điểm giao · tuần (máy chủ đặt).
    g('#owSend').onclick = () => {
      const all = points();
      if (!all.length) return UI.toast('Tuần này chưa có điểm giao nào cần đăng ký', 'ok');
      const todo = p => p.confirmState === 'UNSENT' || p.confirmState === 'NEW' || p.confirmState === 'WAIT';
      UI.modal({ title: 'Tải phiếu gửi khách', size: 'sm',
        body: `<div class="small muted mb">Chọn điểm giao cần tải phiếu (mỗi điểm một tệp Excel, tên tệp ghi rõ khách · điểm giao · tuần). Điểm chưa gửi / chờ khách được chọn sẵn.</div>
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

  // Nút chính đổi theo bước: còn điểm chưa gửi → gửi; còn khách sửa số → lọc xem; còn chờ khách → lọc xem; xong → Đã xác nhận đủ.
  const canSend = p => p.confirmState === 'UNSENT' && (p.hasSuggestion || ptTotal(p) > 0);
  function mainStep() {
    const d = st.ov; if (!d) return { t: '…', off: true };
    const unsentReady = points().filter(canSend).length;
    if (unsentReady && !d.weekLocked) return { t: `Gửi cho ${unsentReady} điểm chưa gửi`, act: 'send' };
    if (d.newPoints) return { t: `Nhập số cho ${d.newPoints} điểm khách mới`, act: 'new' };
    if (d.editPoints) return { t: `Xem ${d.editPoints} điểm khách sửa số`, act: 'edit' };
    if (d.waitPoints) return { t: `Xem ${d.waitPoints} điểm chờ khách`, act: 'wait' };
    return { t: d.pointCount ? 'Đã xác nhận đủ cả tuần' : 'Không có điểm giao', off: true };
  }
  function mainAct(el, f) {
    const s = mainStep(); if (s.off) return;
    if (s.act === 'send') return sendDialog(el, f, points().filter(canSend));
    st.flt = s.act === 'new' ? 'unsent' : s.act; st.tab = 'ov'; draw(el, f);
  }
  // Gửi khách bảng tuần: mỗi khách 1 lệnh SendWeek (máy chủ tự chọn Zalo khi khách đã liên kết, không thì phiếu Excel).
  function sendDialog(el, f, list) {
    if (!list.length) return UI.toast('Không có điểm nào chờ gửi', 'ok');
    const byCus = {}; list.forEach(p => (byCus[p.customerId] = byCus[p.customerId] || { name: p.customerName, ids: [], names: [] }, byCus[p.customerId].ids.push(p.deliveryLocationId), byCus[p.customerId].names.push(p.locationName)));
    const cus = Object.entries(byCus);
    UI.confirm(`Gửi khách số suất tuần ${dm(st.week)} – ${U.date(U.addDays(st.week, 6))} cho <b>${list.length}</b> điểm giao (${cus.length} khách):<ul class="small" style="margin:6px 0 0;padding-left:18px">${cus.slice(0, 8).map(([, c]) => `<li>${esc(c.name)} · ${c.names.map(esc).join(', ')}</li>`).join('')}${cus.length > 8 ? `<li>… và ${cus.length - 8} khách khác</li>` : ''}</ul><div class="small muted mt">Số gửi = số đã nhập, ngày trống lấy số gợi ý (tuần gần nhất). Khách đã liên kết Zalo nhận tin ngay; khách khác: tải phiếu Excel ở menu ⋯ để gửi. Khách im lặng → ${st.ov && st.ov.weekLockAt ? esc(lockText(st.ov.weekLockAt)) : 'giờ chốt tuần'} hệ thống tự xác nhận.</div>`, async () => {
      let pts = 0, zalo = 0; const errs = [];
      for (const [id, c] of cus) {
        const r = await Store.act('Order/SendWeek', { json: { weekStart: st.week, customerId: id, listDeliveryLocationId: c.ids }, tables: ['Order', 'OrderLine'], quiet: true });
        if (r.ok && r.data) { pts += r.data.points; zalo += r.data.zaloMessages; errs.push(...(r.data.listError || [])); } else errs.push(c.name + ': ' + (r.message || 'không gửi được'));
      }
      UI.toast(`Đã gửi ${pts} điểm giao${zalo ? ` · ${zalo} tin Zalo` : ''}${errs.length ? ` · ${errs.length} lỗi` : ''}`, errs.length ? 'warn' : 'ok');
      if (errs.length) UI.modal({ title: 'Kết quả gửi khách', body: `<div class="bad small">${errs.map(esc).join('<br>')}</div>`, foot: '<button class="btn primary" data-close>Đóng</button>' });
      loadOv(el, f, true); st.dataKey = '';
    }, { ok: `Gửi ${list.length} điểm`, title: 'Gửi khách số suất tuần' });
  }
  // KD xác nhận thay khách (khách báo qua điện thoại / email / phiếu / Zalo) – ghi kênh vào nhật ký tuần.
  function confirmDialog(el, f, p, edit) {
    const ch = p.confirmChannel && p.confirmChannel !== 'SYSTEM' ? p.confirmChannel : p.sentChannel || 'PHONE';
    const diff = edit ? p.listCell.filter(c => has(c.quantity) && has(c.forecast) && Number(c.quantity) !== Number(c.forecast)) : [];
    UI.modal({ title: edit ? 'Xem & xác nhận số khách sửa' : 'Xác nhận thay khách', size: 'sm',
      body: `<div class="mb"><b>${esc(p.customerName)} · ${esc(p.locationName)}</b> – ${U.num(ptTotal(p))} suất cả tuần.</div>
        ${diff.length ? `<div class="small mb">Khách sửa: ${diff.map(c => `<span class="ow3-v chg" style="min-width:0">${DOW[(new Date(U.day(c.date) + 'T00:00').getDay() + 6) % 7]} ${U.num(c.forecast)} → ${U.num(c.quantity)}</span>`).join(' ')}</div>` : ''}
        <div class="field"><label>Khách báo qua *</label><select class="select" id="owCh">${['PHONE', 'ZALO', 'EMAIL', 'EXCEL'].map(k => `<option value="${k}" ${k === ch ? 'selected' : ''}>${CH_VI[k][0].toUpperCase() + CH_VI[k].slice(1)}</option>`).join('')}</select></div>
        <div class="small muted mt">Mỗi ngày có số → đơn Đã xác nhận; ngày đã quá giờ chốt bỏ qua. Cần sửa từng buổi / lựa chọn: <a href="javascript:void 0" id="owToPt">mở Nhập số theo điểm giao</a>.</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="owCfGo">Xác nhận</button>',
      onMount: (m, close) => {
        m.querySelector('#owToPt').onclick = () => { close(); openPoint(el, f, p); };
        m.querySelector('#owCfGo').onclick = () => Store.act('Order/ConfirmWeekPoints', { json: { weekStart: st.week, listDeliveryLocationId: [p.deliveryLocationId], channel: m.querySelector('#owCh').value }, tables: ['Order'] }).then(r => {
          if (!r.ok || !r.data) return; close(); const d = r.data;
          UI.toast(esc((r.res && r.res.responseMessage) || 'Đã xác nhận'), d.failed ? 'warn' : 'ok');
          if (d.listError.length || d.listWarning.length) UI.modal({ title: 'Kết quả xác nhận', body: `${d.listError.length ? `<div class="bad small mb">${d.listError.map(esc).join('<br>')}</div>` : ''}${d.listWarning.length ? `<div class="small muted">${d.listWarning.map(esc).join('<br>')}</div>` : ''}`, foot: '<button class="btn primary" data-close>Đóng</button>' });
          loadOv(el, f, true); st.dataKey = '';
        });
      } });
  }
  function openPoint(el, f, p) { const i = points().findIndex(x => x.deliveryLocationId === p.deliveryLocationId); st.cur = i; st.dataKey = ''; st.tab = 'pt'; draw(el, f); }

  function head(el) {
    const d = st.ov, nm = nextMonday(), rel = st.week === nm ? 'tuần sau' : st.week === U.addDays(nm, -7) ? 'tuần này' : '';
    const lbl = el.querySelector('#owLbl'); if (!lbl) return;
    lbl.innerHTML = `${dm(st.week)} – ${U.date(U.addDays(st.week, 6))}${rel ? ` <span class="small muted" style="font-weight:400">${rel}</span>` : ''}`;
    el.querySelector('#owNow').classList.toggle('hide', st.week === nm);
    const cut = el.querySelector('#owCut');
    cut.innerHTML = !d || !d.weekLockAt ? '' : d.weekLocked ? `<span class="ow3-tag g" title="Sau mốc vẫn sửa được theo giờ chốt từng ngày (20:00 hôm trước)">Đã chốt tuần · ${esc(lockText(d.weekLockAt))}</span>`
      : `<span class="ow3-tag" title="Khách im lặng tới mốc này → hệ thống tự xác nhận số gợi ý">Chốt tuần ${esc(lockText(d.weekLockAt))}${left(d.weekLockAt) ? ' · còn ' + left(d.weekLockAt) : ''}</span>`;
    const s = mainStep(), btn = el.querySelector('#owMain'), canEdit = Store.perm(APP.current || 'crm-order-week').edit !== false;
    btn.textContent = s.t; btn.disabled = !!s.off || (s.act === 'send' && !canEdit); btn.classList.toggle('primary', !s.off);
    const prog = el.querySelector('#owProg'), stat = el.querySelector('#owStat');
    if (!d) { prog.innerHTML = ''; stat.innerHTML = ''; return; }
    const tot = d.pointCount, steps = [
      { done: !!d.suggestFrom, h: `Gợi ý <span class="small muted" style="font-weight:400">· số tuần ${dm(d.suggestFrom)}</span>` },
      { done: tot > 0 && !d.unsentPoints && !d.newPoints, h: `Gửi khách <b>${U.num(d.sentPoints)}/${U.num(tot)}</b>` },
      { done: tot > 0 && d.confirmedPoints >= tot, h: `Xác nhận <b>${U.num(d.confirmedPoints)}/${U.num(tot)}</b>${d.waitPoints || d.editPoints ? ` <span class="small muted" style="font-weight:400">· ${[d.waitPoints ? d.waitPoints + ' chờ khách' : '', d.editPoints ? d.editPoints + ' khách sửa' : ''].filter(Boolean).join(', ')}</span>` : ''}` },
      { done: !!d.weekLocked, h: `Chốt tuần${d.weekLockAt ? ' ' + esc(lockShort(d.weekLockAt)) : ''} <span class="small muted" style="font-weight:400">· ${d.weekLocked ? 'đã chốt' : 'dòng im lặng tự xác nhận'}</span>` }];
    const cur = steps.findIndex(x => !x.done);
    prog.innerHTML = steps.map((x, i) => `<li class="${x.done ? 'done' : i === cur ? 'cur' : ''}"><span class="k">${x.done ? '✓' : i + 1}</span>${x.h}</li>`).join('');
    const all = points().reduce((a, p) => a + ptTotal(p), 0), sugOnly = all - d.totalWeek;
    stat.innerHTML = `<span class="ow3-stat" title="${sugOnly > 0 ? esc(U.num(d.totalWeek) + ' suất đã có đơn + ' + U.num(sugOnly) + ' suất gợi ý chưa có đơn') : ''}"><b>${U.num(all)}</b> suất${sugOnly > 0 ? ' <span class="small">(gồm gợi ý)</span>' : ''}</span><span class="ow3-stat" title="${esc(U.money(d.totalAmount))} – thành tiền các ô đã có đơn"><b>${short(d.totalAmount)}</b> chưa VAT${sugOnly > 0 ? ' <span class="small">(ô đã có đơn)</span>' : ''}</span>`;
  }
  function draw(el, f) {
    el.querySelectorAll('[data-owtab]').forEach(t => t.classList.toggle('active', t.dataset.owtab === st.tab));
    head(el);
    const box = el.querySelector('#owBody'); if (!box) return;
    if (!st.ov) { box.innerHTML = '<div class="muted small">Đang tải…</div>'; return; }
    if (st.tab === 'ov') drawOv(el, f, box);
    else if (st.tab === 'pt') drawPoint(el, f, box);
    else drawHist(el, f, box);
  }
  function loadOv(el, f, force) {
    const key = st.week + '|' + (Store.ctx.branch || '');
    if (!force && st.ovKey === key && st.ov) return;
    st.ovKey = key;
    Store.query('Order/GetWeekOverview', { WeekStart: st.week, BranchId: Store.ctx.branch }).then(x => {
      if (st.ovKey !== key || !el.isConnected) return;
      if (!x.ok || !x.data) { const b = el.querySelector('#owBody'); if (b) b.innerHTML = `<div class="notice warn">${I('alert')}<div>${esc(x.message || 'Không tải được tuần')}</div></div>`; return; }
      st.ov = x.data;
      if (st.init !== st.week) { st.init = st.week; st.closed = new Set(st.ov.listCustomer.length > 30 ? st.ov.listCustomer.map(c => c.customerId) : []); }
      draw(el, f);
    });
  }

  // ---------- Tab Tổng quan tuần ----------
  // Một số mỗi ô: xám nghiêng = gợi ý (chưa xác nhận, bằng số gợi ý) · cam = khác gợi ý (số gợi ý gạch ngang bên dưới) · xanh = đã xác nhận · ? = khách mới · — = ngoài hợp đồng.
  const editable = (p, c, canEdit) => canEdit && !c.afterCutoff && c.status !== 'LOCKED' && c.status !== 'NOCONTRACT' && !has(c.pendingQuantity);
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
  function stateBox(p) {
    const meta = [];
    if (p.confirmState === 'WAIT') meta.push(`Gửi ${CH_VI[p.sentChannel] || ''} ${stamp(p.sentAt)}`.replace(/\s+/g, ' ').trim());
    else if (p.confirmState === 'NEW') meta.push('Khách mới – chưa có số tuần trước');
    else if (p.confirmState === 'UNSENT') meta.push(p.hasSuggestion ? `Có số gợi ý tuần ${dm(st.ov.suggestFrom)}` : ptTotal(p) > 0 ? 'Đã nhập số – chưa gửi khách' : 'Chưa có số gợi ý');
    else meta.push([p.confirmBy, p.confirmChannel && p.confirmChannel !== 'SYSTEM' ? 'qua ' + (CH_VI[p.confirmChannel] || '') : '', stamp(p.confirmAt)].filter(Boolean).join(' · '));
    const auto = p.confirmState === 'WAIT' && st.ov.weekLockAt && !st.ov.weekLocked ? `<div class="m">Im lặng → tự xác nhận ${esc(lockShort(st.ov.weekLockAt))}</div>` : '';
    return `<div class="ow3-st"><div class="w"><span class="ow3-dot" style="background:${CF_DOT[p.confirmState] || '#C9CFC6'}"></span>${esc(p.confirmText || '')}</div>${meta.filter(Boolean).map(m => `<div class="m">${esc(m)}</div>`).join('')}${auto}</div>`;
  }
  function rowBtn(p, pi, canEdit) {
    if (!canEdit) return '';
    const b = (act, t, prim) => `<button class="btn sm${prim ? ' primary' : ''}" data-owa="${act}|${pi}">${t}</button>`;
    switch (p.confirmState) {
      case 'UNSENT': return canSend(p) && !st.ov.weekLocked ? b('send', 'Gửi khách', 1) : b('pt', 'Nhập số', 1);
      case 'NEW': return b('pt', 'Nhập số', 1);
      case 'WAIT': return b('conf', 'Xác nhận thay khách');
      case 'EDIT': return b('edit', 'Xem &amp; xác nhận', 1);
      case 'CONFIRMED': return b('pt', 'Sửa');
      default: return b('pt', 'Nhập số');
    }
  }
  function drawOv(el, f, box) {
    const d = st.ov, days = d.listDate.map(U.day), qq = st.q.trim().toLowerCase(), canEdit = Store.perm(f.id).edit !== false;
    const all = d.listCustomer;
    if (!all.length) { box.innerHTML = '<div class="empty">Tuần này không có khách nào có hợp đồng hiệu lực.</div>'; return; }
    const flat = points(), pin = CF_GRP[st.flt] || CF_GRP.all;
    const cnt = k => flat.filter(p => CF_GRP[k](p.confirmState)).length;
    const cus = all.map(c => ({ c, pts: c.listPoint.filter(p => pin(p.confirmState)) })).filter(x => x.pts.length && (!qq || ((x.c.customerName || '') + ' ' + (x.c.customerCode || '') + ' ' + x.c.listPoint.map(p => p.locationName).join(' ')).toLowerCase().includes(qq)));
    const idxOf = p => flat.findIndex(x => x.deliveryLocationId === p.deliveryLocationId);
    const sum = a => a.reduce((s, v) => s + (Number(v) || 0), 0);
    const chips = [['all', 'Tất cả', 0], ['edit', 'Khách sửa số', 1], ['wait', 'Chờ khách', 1], ['unsent', 'Chưa gửi', 1], ['ok', 'Đã xác nhận', 0]];
    const tools = `<div class="ow3-row mb"><div class="ow3-chips" role="tablist">${chips.map(([k, t, w]) => `<button class="ow3-chip${w && cnt(k) ? ' warn' : ''}${st.flt === k ? ' on' : ''}" data-owf="${k}" role="tab" aria-selected="${st.flt === k}">${t}<span class="c">${U.num(cnt(k))}</span></button>`).join('')}</div><span class="ow3-sp"></span>
      <input class="input ow3-q" id="owQ" placeholder="Lọc khách hàng / điểm giao…" value="${esc(st.q)}">${all.length > 10 ? `<button class="btn sm" id="owOpenAll">Mở tất cả</button><button class="btn sm" id="owCloseAll">Thu gọn</button>` : ''}
      <span class="small muted ow3-leg"><span><span class="ow3-v sug">123</span> gợi ý</span><span><span class="ow3-v chg">123</span> khác gợi ý</span><span><span class="ow3-v ok">123</span> đã xác nhận</span></span></div>`;
    if (!cus.length) { box.innerHTML = tools + '<div class="empty">Không có điểm giao nào khớp bộ lọc.</div>'; bindOv(el, f, box, [], flat); return; }
    const th = days.map(k => `<th>${DOW[(new Date(k + 'T00:00').getDay() + 6) % 7]} ${dm(k)}</th>`).join('');
    const desk = `<div class="table-wrap"><table class="fw-table ow3-table"><colgroup><col class="name">${days.map(() => '<col>').join('')}<col class="tot"><col class="cf"><col class="act"></colgroup><thead><tr><th class="l">Khách hàng / điểm giao</th>${th}<th>Cả tuần</th><th class="l">Xác nhận</th><th></th></tr></thead><tbody>${cus.map(({ c, pts }, ci) => {
      const closed = st.closed.has(c.customerId), isNew = c.listPoint.every(p => p.confirmState === 'NEW');
      const tot = days.map((_, di) => sum(pts.map(p => shown(p.listCell[di]))));
      return `<tr class="fw-cus${closed ? ' closed' : ''}" data-owc="${ci}"><td class="l fw-name"><span class="fw-chev">▾</span> ${esc(c.customerName || c.customerCode || '')} <span class="small muted" style="font-weight:400">· ${c.listPoint.length} điểm</span>${isNew ? ' <span class="ow3-tag">khách mới</span>' : ''}</td>${tot.map(v => `<td>${v ? U.num(v) : '<span class="muted">–</span>'}</td>`).join('')}<td class="tot">${U.num(sum(tot))}</td><td></td><td></td></tr>`
        + (closed ? '' : pts.map(p => { const pi = idxOf(p); return `<tr class="fw-sub"><td class="l">${esc(p.locationName || '')}</td>${p.listCell.map((x, di) => `<td>${cell(p, x, di, pi, canEdit)}</td>`).join('')}<td class="tot">${U.num(ptTotal(p))}</td><td class="l">${stateBox(p)}</td><td class="r">${rowBtn(p, pi, canEdit)}</td></tr>`; }).join(''));
    }).join('')}</tbody><tfoot><tr class="fw-foot"><td class="l">Tổng</td>${days.map((_, di) => `<td>${U.num(sum(flat.map(p => shown(p.listCell[di]))))}</td>`).join('')}<td>${U.num(sum(flat.map(ptTotal)))}</td><td></td><td></td></tr></tfoot></table></div>`;
    const mob = `<div class="fw-mob">${cus.map(({ c, pts }, ci) => `<div class="fw-card${st.closed.has(c.customerId) ? ' closed' : ''}"><div class="fw-card-h" data-owm="${ci}"><b><span class="fw-chev">▾</span> ${esc(c.customerName || '')}</b><span class="small muted">${U.num(sum(pts.map(ptTotal)))} suất</span></div>${st.closed.has(c.customerId) ? '' : pts.map(p => { const pi = idxOf(p); return `<div class="fw-card-r"><div class="spread"><b class="small">${esc(p.locationName || '')}</b><span class="small muted">${U.num(ptTotal(p))} suất</span></div>${stateBox(p)}<div class="fw-days">${p.listCell.map((x, di) => `<label><span class="small muted">${DOW[di]} ${dm(days[di])}</span>${cell(p, x, di, pi, canEdit)}</label>`).join('')}</div><div class="ow3-mact">${rowBtn(p, pi, canEdit)}</div></div>`; }).join('')}</div>`).join('')}</div>`;
    box.innerHTML = tools + `<div class="fw-desk">${desk}</div>${mob}<div class="small muted mt">Bấm số để sửa (Enter lưu, Esc bỏ) – số của cả ngày, chia theo tỷ lệ các buổi / lựa chọn hiện có. Cần sửa từng buổi / lựa chọn: tab Nhập số theo điểm giao. ⏳ = đã chốt, có yêu cầu sửa chờ duyệt.</div>`;
    bindOv(el, f, box, cus, flat);
  }
  function bindOv(el, f, box, cus, flat) {
    box.querySelectorAll('[data-owf]').forEach(b => b.onclick = () => { st.flt = b.dataset.owf; drawOv(el, f, box); head(el); });
    const q = box.querySelector('#owQ'); q.oninput = () => { st.q = q.value; clearTimeout(st.t); st.t = setTimeout(() => { drawOv(el, f, box); const n = box.querySelector('#owQ'); n.focus(); n.setSelectionRange(n.value.length, n.value.length); }, 250); };
    if (box.querySelector('#owOpenAll')) box.querySelector('#owOpenAll').onclick = () => { cus.forEach(x => st.closed.delete(x.c.customerId)); drawOv(el, f, box); };
    if (box.querySelector('#owCloseAll')) box.querySelector('#owCloseAll').onclick = () => { cus.forEach(x => st.closed.add(x.c.customerId)); drawOv(el, f, box); };
    const toggle = i => { const id = cus[i].c.customerId; st.closed.has(id) ? st.closed.delete(id) : st.closed.add(id); drawOv(el, f, box); };
    box.querySelectorAll('tr.fw-cus').forEach(tr => tr.onclick = () => toggle(+tr.dataset.owc));
    box.querySelectorAll('[data-owm]').forEach(h => h.onclick = () => toggle(+h.dataset.owm));
    box.querySelectorAll('[data-owa]').forEach(b => b.onclick = e => {
      e.stopPropagation(); const [act, i] = b.dataset.owa.split('|'), p = flat[+i]; if (!p) return;
      if (act === 'send') sendDialog(el, f, [p]);
      else if (act === 'conf') confirmDialog(el, f, p, false);
      else if (act === 'edit') confirmDialog(el, f, p, true);
      else openPoint(el, f, p);
    });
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

  // ---------- Tab Nhập số theo điểm giao ----------
  function curPoint() { const fl = points(); if (!fl.length) return null; if (st.wantLoc) { const i = fl.findIndex(x => x.deliveryLocationId === st.wantLoc); if (i >= 0) { st.cur = i; st.wantLoc = ''; st.dataKey = ''; } }if (st.cur < 0 || st.cur >= fl.length) st.cur = 0; return fl[st.cur]; }
  function loadPoint(el, f, p, force) {
    const key = [p.customerId, p.deliveryLocationId, st.week].join('|');
    if (!force && st.dataKey === key) return;
    st.dataKey = key; st.data = null;
    Store.query('Order/GetWeek', { customerId: p.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: st.week }).then(x => {
      if (st.dataKey !== key || !el.isConnected) return;
      if (!x.ok || !x.data) { UI.toast(x.message || 'Không tải được lưới tuần', 'err'); return; }
      st.data = x.data; fill(); st.dirty = false; if (st.tab === 'pt') draw(el, f);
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
  function drawPoint(el, f, box) {
    const p = curPoint(), canEdit = Store.perm(f.id).edit !== false;
    if (!p) { box.innerHTML = '<div class="empty">Tuần này không có điểm giao nào có hợp đồng hiệu lực.</div>'; return; }
    const fl = points();
    loadPoint(el, f, p, false);
    const nav = `<div class="spread mb ow-pt-head"><div><div class="row-flex"><select class="select" id="owPick" style="max-width:420px">${fl.map((x, i) => `<option value="${i}" ${i === st.cur ? 'selected' : ''}>${esc(x.customerName + ' · ' + x.locationName)}</option>`).join('')}</select><span class="ow-chip ${ST_CLS[p.status] || ''}">${esc(ST_VI[p.status] || '')}</span></div></div>
      <div class="row-flex"><button class="btn sm" id="owPrevPt" ${st.cur <= 0 ? 'disabled' : ''}>◀ Điểm trước</button><button class="btn sm" id="owNextPt" ${st.cur >= fl.length - 1 ? 'disabled' : ''}>Điểm sau ▶</button></div></div>
      <div class="row-flex mb">${canEdit ? `<button class="btn sm" id="owCopy">${I('history')} Chép số tuần trước</button>` : ''}<button class="btn sm" id="owPrint">${I('down')} In phiếu</button>${canEdit ? `<button class="btn primary sm" id="owConfPt">${I('check')} Xác nhận điểm này</button>${st.dirty ? `<button class="btn orange sm" id="owSaveAll">${I('ok')} Lưu nháp các ô đã điền</button>` : ''}` : ''}</div>`;
    const d = st.data;
    if (!d) { box.innerHTML = nav + '<div class="muted small">Đang tải lưới tuần…</div>'; bindNav(el, f, box, p); return; }
    if (!d.listRow.length) { box.innerHTML = nav + `<div class="notice warn">${I('alert')}<div>${esc((d.listWarning || [])[0] || 'Khách chưa có hợp đồng hiệu lực trong tuần này.')}</div></div>`; bindNav(el, f, box, p); return; }
    const t = totals();
    let h = `<div class="table-wrap"><table class="table dc-table ow-grid"><colgroup><col class="ow-c0">${d.listDay.map(() => '<col>').join('')}</colgroup><thead><tr><th class="ow-first">Buổi / lựa chọn</th>${d.listDay.map((x, di) => `<th class="${x.locked ? 'ow-lock' : ''}" title="${esc(x.lockReason || '')}">${DOW[di]} ${U.date(x.mealDate).slice(0, 5)}${x.locked ? ' <span class="badge gray">Khóa</span>' : ''}${x.orderNumber ? `<span class="ow-ord"><a href="javascript:void 0" data-ow-order="${x.orderId}">${esc(x.orderNumber)}</a></span><span class="small muted">${esc(x.statusName || '')}</span>` : ''}${has(x.pendingQuantity) ? `<span class="small" title="${esc(pendTip(x))}">⏳ chờ duyệt → ${U.num(x.pendingQuantity)}</span>` : ''}</th>`).join('')}</tr></thead><tbody>`;
    groups().forEach(g => {
      const price = g.r.listCell.map(c => c.unitPrice).find(v => v != null), closed = st.collapsed.has(g.k);
      const gsum = di => g.rows.reduce((a, x) => a + (Number(st.qty[cellKey(x.ri, di)]) || 0), 0);
      h += `<tr class="ow-meal ow-meal-h${closed ? ' closed' : ''}" data-owg="${esc(g.k)}"><td class="ow-first"><span class="fw-chev">▾</span> ${esc(mealName(g.r))}${g.r.shiftName && g.r.shiftName.toLowerCase() !== mealName(g.r).toLowerCase() ? ` <span class="small muted">· ca ${esc(g.r.shiftName)}</span>` : ''}<div class="small muted" style="font-weight:400">${price != null ? U.money(price) + '/suất · ' : ''}${g.rows.length} lựa chọn</div></td>${d.listDay.map((_, di) => `<td class="num" data-ows="${esc(g.k)}|${di}"><b>${U.num(gsum(di))}</b></td>`).join('')}</tr>`;
      if (closed) return;
      g.rows.forEach(({ r, ri }) => {
        h += `<tr><td class="ow-first">${r.menuOptionNo ? (g.rows.length > 1 ? 'Lựa chọn ' + r.menuOptionNo : esc(mealName(r))) : 'Không theo lựa chọn'}</td>${r.listCell.map((c, di) => {
          if (!c.available) return '<td class="ow-cell ow-na"><span class="muted">–</span></td>';
          const v = st.qty[cellKey(ri, di)] || 0, w = warn(v, c.average4Weeks);
          const tip = (c.dishText || '') + (has(c.average4Weeks) ? ' · TB 4 tuần ' + U.num(c.average4Weeks) : '') + (w ? ' · ⚠ lệch > 30%' : '');
          return `<td class="ow-cell ${c.locked ? 'ow-lock' : ''}" title="${esc(tip)}"><div class="row-flex" style="flex-wrap:nowrap;gap:3px;justify-content:center">${w ? '<span class="ow-warn" aria-label="Lệch hơn 30% so trung bình 4 tuần">⚠</span>' : ''}<input class="input ow-qty" inputmode="numeric" data-ow="${cellKey(ri, di)}" value="${v || ''}" ${c.locked || !canEdit ? 'disabled' : ''}></div><div class="ow-dish">${esc(c.dishText || (r.menuOptionNo ? '' : 'Chưa có thực đơn'))}</div></td>`;
        }).join('')}</tr>`;
      });
    });
    h += `<tr class="ow-tot"><td class="ow-first">Tổng suất</td>${t.day.map((v, di) => `<td class="num" data-owt="${di}">${U.num(v)}</td>`).join('')}</tr>`;
    h += `<tr class="ow-tot"><td class="ow-first">Thành tiền</td>${t.money.map((v, di) => `<td class="num" data-owmn="${di}">${U.num(v, 0)}</td>`).join('')}</tr></tbody></table></div>`;
    box.innerHTML = nav + h + `<div class="small muted mt">Mỗi ô = số suất của lựa chọn; chữ nhỏ = món trong set (rê chuột xem đủ + TB 4 tuần). ⚠ lệch &gt; 30% so TB 4 tuần cùng thứ – chỉ cảnh báo. Gõ số rồi rời ô = lưu Nháp. Ngày đã chốt khóa – sửa qua "Yêu cầu thay đổi sau giờ chốt".</div>`;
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
    const fl = points(), b = s => box.querySelector(s);
    const to = i => { if (st.dirty && !window.confirm('Có số chưa lưu – bỏ qua và chuyển điểm?')) return; st.cur = i; st.dataKey = ''; st.dirty = false; draw(el, f); };
    b('#owPick').onchange = e => to(+e.target.value);
    b('#owPrevPt').onclick = () => to(Math.max(0, st.cur - 1));
    b('#owNextPt').onclick = () => to(Math.min(fl.length - 1, st.cur + 1));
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
        const orig = Number(st.data.listRow[ri].listCell[di].quantity) || 0;
        if ((Number(st.qty[inp.dataset.ow]) || 0) === orig) return;
        save(el, f, p, cellsOf((r2, d2) => d2 === di), false);
      };
    });
  }

  // ---------- Tab Lịch sử ----------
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
  function drawHist(el, f, box) {
    const p = curPoint();
    if (!p) { box.innerHTML = '<div class="empty">Chưa có điểm giao.</div>'; return; }
    const fl = points();
    const ids = p.listCell.filter(c => c.orderId).map(c => ({ id: c.orderId, no: c.orderNumber, day: c.date }));
    box.innerHTML = `<div class="row-flex mb"><select class="select" id="owHPick" style="max-width:420px">${fl.map((x, i) => `<option value="${i}" ${i === st.cur ? 'selected' : ''}>${esc(x.customerName + ' · ' + x.locationName)}</option>`).join('')}</select><span class="small muted">Ai nhập / sửa / xác nhận / tải phiếu / khách gửi qua bot, thời điểm, số trước → sau (lịch sử đơn của tuần).</span></div><div id="owHist">${ids.length ? '<div class="muted small">Đang tải…</div>' : '<div class="empty">Điểm giao chưa có đơn nào trong tuần.</div>'}</div>`;
    box.querySelector('#owHPick').onchange = e => { st.cur = +e.target.value; st.dataKey = ''; draw(el, f); };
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

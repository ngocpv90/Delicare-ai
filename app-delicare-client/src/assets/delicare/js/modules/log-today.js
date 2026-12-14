/* GH-1.2 (D-194 gói 3 – mockup docs/frontend-handoff/assets/giao-hang-theo-ca): giao hàng theo ca.
 * - Giao hàng hôm nay (#/log-route – gộp Điều phối giao hàng + phần điều phối của Theo dõi giao hàng): Ngày ‹ › · Ca · tìm; 4 tab
 *   Xếp xe (nhóm theo chuyến của ca: Xếp lên xe / xếp có điều kiện / Xuất bến…; điểm chưa gán chỉ gán vào chuyến cùng ca) · Đang giao (dải điểm, trễ theo giờ của ca)
 *   · Cần giao lại (giao lại bằng chuyến cùng ca) · Đã xong (khay thu theo chuyến). "+ Lập chuyến" có ô Ca, chỉ liệt kê điểm chưa gán của ca, ẩn xe Ngừng / [DEMO].
 * - Chuyến của tôi (#/log-my-trip – tài xế, điện thoại): chọn ca, thẻ từng điểm, nút cao ≥ 44 px: Đã đến · Bàn giao… · Giao thất bại · Chỉ đường; Đo nhiệt độ & xuất bến.
 * - Sổ giao hàng (#/log-execution – tra cứu): tab Chuyến (tuần ‹ ›, cột Ca) · Sổ giao nhận · Bản đồ.
 * API: DeliveryRoute/GetDispatchBoard · GetTrackBoard · GetMyTrack · GetReadyOrders · Create · Load · Dispatch · MovePoint; DeliveryStop/Arrive · Fail · Deliver (APP.logTrack.handover). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const TABLES = ['DeliveryRoute', 'DeliveryOrder', 'DeliveryStop', 'DeliveryLoading', 'DeliveryEvent', 'ProofOfDeliverie', 'ContainerReturn', 'PackagingLedger'];
  if (!FN['log-my-trip']) FN['log-my-trip'] = { extra: true, ph: 'LOG', grp: 'Đóng gói & Giao hàng', fn: 'Chuyến của tôi', id: 'log-my-trip', name: 'Chuyến của tôi', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  // GH-1.3: tên màn mới (catalog.js chỉ đổi fn theo MenuRenames; tiêu đề trang đọc name).
  if (FN['log-route']) FN['log-route'].name = 'Giao hàng hôm nay';
  if (FN['log-execution']) FN['log-execution'].name = 'Sổ giao hàng';
  const OPEN = ['Planned', 'Loading'];
  const NOSHIFT = '-';
  const st = { date: '', shift: '', tab: 'load', data: null, key: '', mine: { date: '', shift: '' }, book: { from: '', tab: 'route' } };
  const today = () => U.day(Store.ctx.date || new Date());
  const hm = v => (v ? String(v).slice(11, 16) : '');
  const sk = x => (x && x.shiftId) || NOSHIFT;

  function css() {
    if (document.getElementById('ltdCss')) return;
    const s = document.createElement('style'); s.id = 'ltdCss';
    s.textContent = `
.ks-chip.b{background:#E8F0FB;color:#2F5F8F;cursor:default}
.ltd-sel{height:36px;min-width:0;max-width:220px;width:auto}
.ltd-dots{display:inline-flex;flex-wrap:wrap;gap:3px}.ltd-dots span{display:inline-flex;align-items:center;justify-content:center;min-width:26px;height:26px;border-radius:13px;background:#f1f2ef;border:2px solid #bbb;font-size:11px}
.ltd-dots .dl{background:#eef6e8;border-color:#7DA33C}.ltd-dots .ar{background:#e8f0fb;border-color:#4C83B6}.ltd-dots .fl{background:#fdecec;border-color:#D95C4F}.ltd-dots .lt{border-color:#E8892B}
.ltd-gh{display:flex;flex-wrap:wrap;gap:6px 14px;align-items:center}.ltd-gh .grow{flex:1}
.ltd-stop{border:1px solid var(--line);border-left:4px solid #bbb;border-radius:12px;background:#fff;padding:12px;margin-top:10px}
.ltd-stop.cur{border-left-color:#4C83B6;box-shadow:0 1px 4px rgba(0,0,0,.06)}.ltd-stop.dl{border-left-color:#7DA33C}.ltd-stop.fl{border-left-color:#D95C4F}
.ltd-stop .bt{display:flex;flex-wrap:wrap;gap:8px;margin-top:10px}.ltd-stop .bt .btn,.ltd-big{min-height:44px;flex:1 1 auto}
.ltd-n{display:inline-flex;align-items:center;justify-content:center;width:26px;height:26px;border-radius:13px;background:#EFF5E5;font-weight:700;font-size:12px;margin-right:8px}
.ltd-cas{display:inline-flex;gap:6px;flex-wrap:wrap}.ltd-cas button{min-height:44px;padding:4px 14px;border:1px solid var(--line);border-radius:10px;background:#fff;font-weight:600}
.ltd-cas button.on{background:#EFF5E5;border-color:#91AF42;color:#4E6B1F}
.ltd-ck{display:flex;gap:8px;align-items:flex-start;padding:6px 0;border-bottom:1px solid var(--line)}.ltd-ck input{width:18px;height:18px;margin-top:2px;flex:none}`;
    document.head.appendChild(s);
  }
  const chipsInto = (el, html) => {
    const h1 = el.querySelector('.page-heading h1'); if (!h1) return;
    let c = h1.querySelector('#ltdChips'); if (!c) { h1.insertAdjacentHTML('beforeend', '<span class="ks-chips" id="ltdChips"></span>'); c = h1.querySelector('#ltdChips'); }
    c.innerHTML = html;
  };
  const dayPre = (date, attr) => `<span class="row-flex" style="gap:4px"><button type="button" class="btn sm" ${attr}="-1" aria-label="Ngày trước">‹</button><span class="small" style="min-width:92px;text-align:center"><b>${date === today() ? 'Hôm nay ' : ''}${esc(U.date(date).slice(0, 5))}</b></span><button type="button" class="btn sm" ${attr}="1" aria-label="Ngày sau">›</button></span>`;

  // ---------------------------------------------------------------- dữ liệu Giao hàng hôm nay
  function shiftsOf(d) {
    const list = (d.disp.listShift || []).map(s => ({ id: s.id, name: s.name || s.code || '', start: s.startTime || '' }));
    (d.track.listRoute || []).forEach(r => { if (r.shiftId && !list.some(s => s.id === r.shiftId)) list.push({ id: r.shiftId, name: r.shiftName || '', start: '' }); });
    const legacy = (d.disp.listRoute || []).some(r => !r.shiftId) || (d.disp.listUnassigned || []).some(p => !p.shiftId) || (d.track.listRoute || []).some(r => !r.shiftId);
    if (legacy) list.push({ id: NOSHIFT, name: 'Chuyến cũ (cả ngày)', start: '99' });
    return list;
  }
  function load(el, f, p) {
    const key = st.date;
    st.key = key; st.data = null;
    const body = el.querySelector('#ltdBody'); if (body) body.innerHTML = '<div class="muted small" style="padding:16px">Đang tải…</div>';
    Promise.all([Store.query('DeliveryRoute/GetDispatchBoard', { date: st.date }), Store.query('DeliveryRoute/GetTrackBoard', { date: st.date })]).then(([a, b]) => {
      if (st.key !== key || !el.isConnected) return;
      const bd = el.querySelector('#ltdBody'); if (!bd) return;
      if (!a.ok || !b.ok) { bd.innerHTML = `<div class="muted" style="padding:16px">${esc((!a.ok ? a.message : b.message) || 'Không tải được bảng giao hàng')}</div>`; return; }
      st.data = { disp: a.data || {}, track: b.data || {} };
      const shifts = shiftsOf(st.data);
      if (!shifts.some(s => s.id === st.shift)) {
        // Mặc định ca đang cần làm: ca đầu tiên còn chuyến chưa xong / điểm chưa gán; hết thì ca cuối.
        const busy = s => (st.data.disp.listRoute || []).some(r => sk(r) === s.id && r.status !== 'Completed') || (st.data.disp.listUnassigned || []).some(x => sk(x) === s.id);
        st.shift = ((shifts.find(busy) || shifts[shifts.length - 1]) || {}).id || '';
      }
      draw(el, f, p);
    }).catch(e => { const bd = el.querySelector('#ltdBody'); if (bd) bd.innerHTML = '<div class="muted" style="padding:16px">Không hiển thị được bảng giao hàng – thử tải lại trang.</div>'; console.error(e); });
  }
  function rowsOf(d, shift) {
    const disp = d.disp, track = d.track, R = { load: [], run: [], redo: [], done: [] };
    const trackOf = id => (track.listRoute || []).find(t => t.id === id);
    (disp.listRoute || []).filter(r => sk(r) === shift && OPEN.includes(r.status)).forEach(r => {
      const pts = r.listPoint || [];
      if (!pts.length) R.load.push({ Id: 'e:' + r.id, r, pt: null, g: r.id, go: '0' + (r.plannedStart || '') + r.routeNo });
      pts.forEach(pt => R.load.push({ Id: 'p:' + pt.deliveryOrderId, r, pt, g: r.id, go: '0' + (r.plannedStart || '') + r.routeNo }));
    });
    (disp.listUnassigned || []).filter(pt => sk(pt) === shift).forEach(pt => R.load.push({ Id: 'p:' + pt.deliveryOrderId, r: null, pt, g: '~', go: '9' }));
    const failInfo = id => { for (const t of track.listRoute || []) { const s = (t.listStop || []).find(z => z.deliveryOrderId === id && z.status === 'FAILED'); if (s) return { reason: s.failReason, from: t.routeNo }; } return {}; };
    (disp.listRedeliver || []).filter(pt => sk(pt) === shift).forEach(pt => R.redo.push(Object.assign({ Id: 'f:' + pt.deliveryOrderId, pt }, failInfo(pt.deliveryOrderId))));
    (track.listRoute || []).filter(t => sk(t) === shift).forEach(t => {
      if (t.status === 'InTransit') R.run.push({ Id: 'r:' + t.id, t });
      if (t.status === 'Completed') R.done.push({ Id: 'd:' + t.id, t });
    });
    R.open = (disp.listRoute || []).filter(r => sk(r) === shift && OPEN.includes(r.status));
    R.trackOf = trackOf;
    return R;
  }

  // ---------------------------------------------------------------- vẽ Giao hàng hôm nay
  function draw(el, f, p) {
    const d = st.data, body = el.querySelector('#ltdBody'); if (!body || !d) return;
    const canEdit = Store.perm('log-route').edit !== false, canAdd = Store.perm('log-route').add !== false;
    const shifts = shiftsOf(d), shiftName = id => (shifts.find(s => s.id === id) || {}).name || '';
    const R = rowsOf(d, st.shift);
    const caPts = R.load.filter(x => x.pt).concat((d.disp.listRoute || []).filter(r => sk(r) === st.shift && !OPEN.includes(r.status)).flatMap(r => (r.listPoint || []).map(pt => ({ pt }))));
    const okN = caPts.filter(x => x.pt.complete).length;
    const caRoutes = (d.disp.listRoute || []).filter(r => sk(r) === st.shift);
    const goneN = caRoutes.filter(r => ['InTransit', 'Completed'].includes(r.status)).length;
    const lateN = R.run.reduce((a, x) => a + (x.t.listStop || []).filter(s => s.late && s.status !== 'DELIVERED' && s.status !== 'FAILED').length, 0);
    chipsInto(el, (st.shift ? `<span class="ks-chip g">${esc(shiftName(st.shift))}: ${U.num(okN)} / ${U.num(caPts.length)} điểm đủ thực đơn</span><span class="ks-chip b">${U.num(goneN)} / ${U.num(caRoutes.length)} chuyến đã xuất bến</span>` : '')
      + (lateN ? `<button type="button" class="ks-chip o" data-lc="run">${U.num(lateN)} điểm trễ</button>` : ''));
    const hd = el.querySelector('.heading-actions');
    // LOG2-E19-1 (UAT-FULL-2): còn chuyến / điểm cũ gộp cả ngày (lập trước GH-1) → nút Tách chuyến cũ theo ca (DeliveryRoute/ConvertToShifts, chạy thử rồi mới làm).
    const hasLegacy = shifts.some(s => s.id === NOSHIFT);
    if (hd) { hd.innerHTML = (canAdd ? `<button class="btn primary" id="ltdNew">${I('plus')} Lập chuyến</button>` : '') + (hasLegacy && canEdit ? '<button class="btn" id="ltdConv">Tách chuyến cũ theo ca</button>' : ''); const nb = hd.querySelector('#ltdNew'); if (nb) nb.onclick = () => createDlg(el, f); const cb = hd.querySelector('#ltdConv'); if (cb) cb.onclick = () => convertDlg(el, f); }
    const reload = () => load(el, f);
    const moveOpts = cur => R.open.filter(r => r.id !== cur).map(r => `<option value="${esc(r.id)}">${esc(r.routeNo || '')}${r.vehicleName ? ' · ' + esc(String(r.vehicleName).split(' · ')[0]) : ''}</option>`).join('');
    const tabsEl = el.querySelector('[data-dltabs]');
    const pre = dayPre(st.date, 'data-ld2') + (shifts.length ? `<select class="input ltd-sel" id="ltdShift" aria-label="Ca giao">${shifts.map(s => `<option value="${esc(s.id)}"${s.id === st.shift ? ' selected' : ''}>${esc(s.name)}</option>`).join('')}</select>` : '');
    const TABS = [['load', 'Xếp xe', true], ['run', 'Đang giao', false], ['redo', 'Cần giao lại', true], ['done', 'Đã xong', false]];
    const tab = TABS.some(t => t[0] === st.tab) ? st.tab : 'load';
    const tabs = TABS.map(([k, label, warn]) => ({ k, label, warn, count: k === 'load' ? R.open.length + (R.load.some(x => !x.r) ? 1 : 0) : R[k].length, pred: () => true, go: () => { st.tab = k; draw(el, f); } }));
    const dots = t => `<span class="ltd-dots">${(t.listStop || []).map(s => `<span class="${{ DELIVERED: 'dl', ARRIVED: 'ar', FAILED: 'fl' }[s.status] || ''} ${s.late && s.status !== 'DELIVERED' ? 'lt' : ''}" title="#${s.sequenceNo} ${esc(s.customerName || '')}${s.late ? ' – trễ' : ''}">${s.sequenceNo}</span>`).join('')}</span>`;
    const ptCell = pt => `<b>${esc(pt.customerName || '')}</b><div class="small muted">${esc(pt.locationName || '')}${pt.deliveryNumber ? ' · ' + esc(pt.deliveryNumber) : ''}</div>`;
    const tempOf = t => t.dispatchTemperature != null ? U.num(t.dispatchTemperature, 1) + ' °C' : '–';
    const COLS = {
      load: [
        { k: 'pt', label: 'Chuyến · điểm giao', render: x => x.pt ? ptCell(x.pt) : '<span class="small muted">Chuyến chưa có điểm giao</span>', text: x => x.pt ? [x.pt.customerName, x.pt.locationName, x.pt.deliveryNumber, x.r && x.r.routeNo].join(' ') : (x.r && x.r.routeNo) || '' },
        { k: 'meals', label: 'Suất ca', num: true, render: x => x.pt ? U.num(x.pt.meals) : '', sortv: x => x.pt ? x.pt.meals : 0 },
        { k: 'time', label: 'Giờ giao', render: x => x.pt ? esc(hm(x.pt.plannedTime)) : '', sortv: x => x.pt ? x.pt.plannedTime : '' },
        { k: 'menu', label: 'Thực đơn của ca', nosort: true, render: x => !x.pt ? '' : x.pt.complete ? UI.tag('Đủ thực đơn', 'green') : UI.tag('Còn thiếu', 'orange') + `<div class="small muted">${(x.pt.listMissing || []).map(esc).join(', ')}</div>`, text: x => x.pt && x.pt.complete ? 'Đủ thực đơn' : 'Còn thiếu' },
      ],
      run: [
        { k: 'no', label: 'Chuyến', render: x => `<b>${esc(x.t.routeNo || '')}</b><div class="small muted">${esc(x.t.driverName || 'Chưa có tài xế')}</div>`, text: x => [x.t.routeNo, x.t.driverName].join(' ') },
        { k: 'veh', label: 'Xe', render: x => esc(x.t.vehicleName || '–') },
        { k: 'go', label: 'Xuất bến', render: x => esc(hm(x.t.actualStart) || hm(x.t.plannedStart) || '–') },
        { k: 'pts', label: 'Điểm theo thứ tự', nosort: true, render: x => `${dots(x.t)}<div class="small muted">${U.num((x.t.listStop || []).filter(s => s.status === 'DELIVERED').length)}/${U.num((x.t.listStop || []).length)} điểm đã giao</div>` },
        { k: 'temp', label: 'Nhiệt độ xuất bến', render: x => tempOf(x.t) },
        { k: 'warn', label: 'Cần chú ý', nosort: true, render: x => (x.t.listStop || []).filter(s => s.late && !['DELIVERED', 'FAILED'].includes(s.status)).map(s => UI.tag(`Điểm ${s.sequenceNo} trễ (hẹn ${hm(s.windowEnd)})`, 'orange')).join(' ') },
      ],
      redo: [
        { k: 'pt', label: 'Điểm giao', render: x => ptCell(x.pt), text: x => [x.pt.customerName, x.pt.locationName].join(' ') },
        { k: 'meals', label: 'Suất', num: true, render: x => U.num(x.pt.meals), sortv: x => x.pt.meals },
        { k: 'why', label: 'Lý do', render: x => `${esc(x.reason || '–')}${x.from ? `<div class="small muted">từ chuyến ${esc(x.from)}</div>` : ''}`, text: x => x.reason || '' },
      ],
      done: [
        { k: 'no', label: 'Chuyến', render: x => `<b>${esc(x.t.routeNo || '')}</b><div class="small muted">${esc(x.t.driverName || '')}</div>`, text: x => [x.t.routeNo, x.t.driverName].join(' ') },
        { k: 'veh', label: 'Xe', render: x => esc(x.t.vehicleName || '–') },
        { k: 'tm', label: 'Xuất bến → về', render: x => { const back = (x.t.listStop || []).map(s => s.actualArrival).filter(Boolean).sort().pop(); return `${esc(hm(x.t.actualStart) || '–')} → ${esc(hm(back) || '–')}`; } },
        { k: 'pts', label: 'Điểm đã giao', render: x => `${U.num((x.t.listStop || []).filter(s => s.status === 'DELIVERED').length)}/${U.num((x.t.listStop || []).length)}` },
        { k: 'temp', label: 'Nhiệt độ xuất bến', render: x => tempOf(x.t) },
        { k: 'tray', label: 'Khay hộp', render: x => `Khay thu ${U.num((x.t.listStop || []).reduce((a, s) => a + (s.traysReturned || 0), 0))}` },
      ],
    };
    const group = tab !== 'load' ? null : {
      key: x => x.g, order: x => x.go,
      head: x => {
        if (!x.r) return `<div class="ltd-gh"><b>Chưa gán chuyến</b><span class="small muted">đơn chốt muộn / bổ sung của ${esc(shiftName(st.shift).toLowerCase())}; chỉ gán được vào chuyến cùng ca</span>${UI.tag(U.num(R.load.filter(z => !z.r).length), 'orange')}</div>`;
        const r = x.r, pts = r.listPoint || [], sum = pts.reduce((a, z) => a + (z.meals || 0), 0);
        const btn = !canEdit ? '' : r.loaded ? `<button type="button" class="btn sm primary" data-ldp="${esc(r.id)}">Xuất bến…</button>` : `<button type="button" class="btn sm ${r.canLoad ? 'primary' : ''}" data-ldl="${esc(r.id)}"${r.canLoad ? '' : ' title="Còn điểm chưa đủ thực đơn"'}>Xếp lên xe</button>`;
        return `<div class="ltd-gh"><a href="#/log-route-detail?id=${esc(r.id)}"><b>${esc(r.routeNo || '')}</b></a><span class="small">${esc(r.vehicleName || 'Chưa có xe')} · ${r.driverName ? esc(r.driverName) : UI.tag('Chưa có tài xế', 'red')}${canEdit ? ` <button type="button" class="btn xs" data-ldr="${esc(r.id)}">Xe / tài xế…</button>` : ''}</span><span class="small">xuất bến <b>${esc(hm(r.plannedStart) || '–')}</b> · ${U.num(sum)} suất · ${U.num(r.pointsComplete)}/${U.num(pts.length)} điểm đủ</span>${r.loaded ? UI.tag('Đã xếp lên xe', 'blue') : r.canLoad ? UI.tag('Đủ hàng', 'green') : UI.tag('Chờ chia', 'orange')}<span class="grow"></span>${btn}</div>`;
      },
    };
    const acts = {
      load: x => canEdit && x.pt && moveOpts(x.r && x.r.id) ? `<select class="input ltd-sel" data-mv="${esc(x.pt.deliveryOrderId)}" aria-label="Chuyển chuyến"><option value="">${x.r ? 'Chuyển xe…' : 'Gán chuyến…'}</option>${moveOpts(x.r && x.r.id)}</select>` : '',
      redo: x => canEdit && moveOpts(null) ? `<select class="input ltd-sel" data-mv="${esc(x.pt.deliveryOrderId)}" aria-label="Giao lại bằng chuyến"><option value="">Giao lại bằng chuyến…</option>${moveOpts(null)}</select>` : (canAdd ? '<span class="small muted">Lập chuyến mới của ca để giao lại</span>' : ''),
      run: x => `<button type="button" class="btn xs" data-rt="${esc(x.t.id)}">Chi tiết</button>`,
      done: x => `<button type="button" class="btn xs" data-rt="${esc(x.t.id)}">Chi tiết</button>`,
    };
    const empty = { load: `${esc(shiftName(st.shift) || 'Ca này')} không còn chuyến chờ xếp – xem tab Đang giao / Đã xong.` };
    UI.table(body, {
      rows: R[tab], navKey: 'log-route', cols: COLS[tab], group, actions: acts[tab],
      list2: { item: tab === 'load' ? 'điểm giao' : tab === 'redo' ? 'điểm' : 'chuyến', unit: tab === 'load' || tab === 'redo' ? 'điểm' : 'chuyến', placeholder: 'Tìm khách, điểm giao, chuyến, xe', tabsEl, tabs, pre },
      after: root => {
        root.querySelectorAll('[data-ld2]').forEach(b => b.onclick = () => { st.date = U.addDays(st.date, +b.dataset.ld2); st.shift = ''; load(el, f); });
        const sh = root.querySelector('#ltdShift'); if (sh) sh.onchange = () => { st.shift = sh.value; draw(el, f); };
        root.querySelectorAll('[data-mv]').forEach(s => s.onchange = () => { if (!s.value) return; Store.act('DeliveryRoute/MovePoint', { form: { DeliveryOrderId: s.dataset.mv, DeliveryRouteId: s.value }, tables: TABLES }).then(r => { if (r.ok) UI.toast('Đã chuyển điểm giao', 'ok'); reload(); }); });
        root.querySelectorAll('[data-ldl]').forEach(b => b.onclick = e => { e.stopPropagation(); loadRoute((d.disp.listRoute || []).find(r => r.id === b.dataset.ldl), reload); });
        root.querySelectorAll('[data-ldp]').forEach(b => b.onclick = e => { e.stopPropagation(); dispatchDlg(b.dataset.ldp, (d.disp.listRoute || []).find(r => r.id === b.dataset.ldp), reload); });
        root.querySelectorAll('[data-rt]').forEach(b => b.onclick = () => routeDrawer(R.trackOf(b.dataset.rt)));
        root.querySelectorAll('[data-ldr]').forEach(b => b.onclick = e => { e.stopPropagation(); reassignDlg((d.disp.listRoute || []).find(r => r.id === b.dataset.ldr), reload); });
        if (!R[tab].length && empty[tab]) { const e2 = root.querySelector('td.empty'); if (e2) e2.textContent = empty[tab]; }
      },
    });
    tabsEl.querySelectorAll('[data-dltab]').forEach(b => b.classList.toggle('active', b.dataset.dltab === tab));
    el.querySelectorAll('[data-lc]').forEach(c => c.onclick = () => { st.tab = c.dataset.lc; draw(el, f); });
  }

  function loadRoute(r, reload) {
    if (!r) return;
    if (r.canLoad) return Store.act('DeliveryRoute/Load', { json: { id: r.id }, tables: TABLES }).then(x => { if (x.ok) { UI.toast('Đã xếp ' + esc(r.routeNo || '') + ' lên xe', 'ok'); reload(); } });
    // LOG2-E19-1: không có quyền duyệt "Xếp xe chưa đủ hàng" → nút gửi yêu cầu duyệt (máy chủ lập yêu cầu DELIVERY_LOAD_SHORT).
    const canOk = Store.perm('log-load-short').approve === true || Store.perm('wf-inbox?type=log-load-short').edit === true;
    const lacks = (r.listPoint || []).filter(pt => !pt.complete).map(pt => `${esc(pt.customerName || '')}: thiếu ${(pt.listMissing || []).map(esc).join(', ')}`);
    UI.modal({ title: 'Chuyến ' + esc(r.routeNo || '') + ' chưa đủ thực đơn của ca', size: 'md',
      body: `<div class="notice warn">${I('alert')}<div>${lacks.join('<br>')}</div></div><div class="field mt"><label>${canOk ? 'Xếp có điều kiện – lý do' : 'Lý do xếp có điều kiện – gửi Phê duyệt › Xếp xe chưa đủ hàng (COO duyệt xong bấm Xếp lên xe lại)'}</label><textarea class="input" rows="2" id="ltdWhy"></textarea></div>`,
      foot: `<button class="btn" data-close>Đóng</button><button class="btn danger" id="ltdForce">${canOk ? 'Xếp có điều kiện' : 'Gửi duyệt xếp có điều kiện'}</button>`,
      onMount: (m, close) => m.querySelector('#ltdForce').onclick = () => { const why = m.querySelector('#ltdWhy').value.trim(); if (why.length < 3) return UI.toast('Ghi lý do xếp có điều kiện', 'err'); Store.act('DeliveryRoute/Load', { json: { id: r.id, overrideReason: why }, tables: TABLES, quiet: true }).then(x => { if (x.ok) { UI.toast('Đã xếp ' + esc(r.routeNo || '') + ' có điều kiện', 'warn'); close(); reload(); return; } const sentReq = /gửi yêu cầu xếp có điều kiện|đang chờ duyệt xếp có điều kiện/.test(x.message || ''); UI.toast(esc(x.message || 'Không xếp được'), sentReq ? 'info' : 'err'); if (sentReq) { close(); reload(); } }); } });
  }
  // LOG2-E19-1: tách chuyến / đơn giao cũ gộp cả ngày theo ca – chạy thử (DryRun) để xem số thay đổi, xác nhận mới ghi.
  function convertDlg(el, f) {
    const run = dry => Store.act('DeliveryRoute/ConvertToShifts', { form: { DeliveryDate: st.date, DryRun: dry }, tables: TABLES, quiet: true });
    run(true).then(x => {
      if (!x.ok) return UI.toast(esc(x.message || 'Không chạy thử được'), 'err');
      const m = x.data || {}, msgs = (m.listMessage || []).slice(0, 8).map(esc);
      UI.modal({ title: 'Tách chuyến cũ theo ca – ' + esc(st.date.split('-').reverse().join('/')), size: 'md',
        body: `<p class="small muted">Chuyến lập trước khi giao theo ca gộp mọi ca trong ngày. Hệ thống ghi ca cho đơn giao, tách đơn nhiều ca; chuyến còn Kế hoạch giữ ca nhiều suất nhất – điểm của ca khác trả về "chưa gán chuyến" để Lập chuyến theo ca. Chuyến đã xếp / đã chạy giữ nguyên.</p>
          <ul class="small"><li>Đơn giao được ghi ca: <b>${U.num(m.deliveryOrderSet || 0)}</b></li><li>Đơn giao tách theo ca: <b>${U.num(m.deliveryOrderSplit || 0)}</b></li><li>Chuyến lẫn nhiều ca: <b>${U.num(m.routeMixed || 0)}</b> · điểm trả về chưa gán: <b>${U.num(m.pointDetached || 0)}</b></li><li>Giữ nguyên (đã xếp / đã chạy): <b>${U.num(m.skipped || 0)}</b></li></ul>${msgs.length ? '<div class="small muted">' + msgs.join('<br>') + '</div>' : ''}`,
        foot: '<button class="btn" data-close>Đóng</button><button class="btn primary" id="ltdConvGo">Tách theo ca</button>',
        onMount: (mm, close) => mm.querySelector('#ltdConvGo').onclick = () => run(false).then(y => { if (!y.ok) return UI.toast(esc(y.message || 'Không tách được'), 'err'); UI.toast('Đã tách chuyến cũ theo ca', 'ok'); close(); load(el, f); }) });
    });
  }
  // Đổi xe / gán tài xế cho chuyến chưa xuất bến (mockup: chuyến chưa có tài xế) – DeliveryRoute/Reassign.
  function reassignDlg(r, reload) {
    const pick = APP.logPick; if (!r || !pick) return;
    Promise.all(['Vehicle', 'Employee', 'Position'].map(t => Store.ensure(t))).then(() => {
      const vs = pick.vehicles().filter(v => v.Id === r.vehicleId || (!/\[DEMO\]/i.test([v.Code, v.LicensePlate, v.Note].join(' ')) && !/^(stopped|ngung)$/i.test(v.Status || '')));
      const opt = (v, l, sel) => `<option value="${esc(v)}"${sel ? ' selected' : ''}>${esc(l)}</option>`, drv = pick.drivers();
      UI.modal({ title: 'Xe / tài xế', sub: esc(r.routeNo || ''), size: 'sm',
        body: `<div class="field"><label>Xe *</label><select class="select" id="raV">${vs.map(v => opt(v.Id, pick.vehLabel(v), v.Id === r.vehicleId)).join('')}</select></div>
          <div class="field"><label>Tài xế</label><select class="select" id="raD">${opt('', '— Chưa chọn tài xế —')}${r.driverId && !drv.some(e => e.Id === r.driverId) ? opt(r.driverId, r.driverName || '', true) : ''}${drv.map(e => opt(e.Id, Store.label('Employee', e), e.Id === r.driverId)).join('')}</select></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="raGo">Lưu</button>',
        onMount: (m, close) => { m.querySelector('#raGo').onclick = () => Store.act('DeliveryRoute/Reassign', { form: { Id: r.id, VehicleId: m.querySelector('#raV').value, DriverId: m.querySelector('#raD').value || '' }, tables: TABLES })
          .then(x => { if (x.ok) { close(); UI.toast('Đã cập nhật xe / tài xế', 'ok'); reload(); } }); },
      });
    });
  }

  /** Xuất bến: nhiệt độ thùng; dưới ngưỡng → bắt ghi khắc phục (máy chủ chặn khi thiếu, kiểm lưu mẫu mẻ của ca). */
  function dispatchDlg(id, r, reload) {
    const min = 60;
    UI.modal({ title: 'Xuất bến ' + esc((r && r.routeNo) || ''), size: 'sm',
      body: `<div class="field"><label>Nhiệt độ thùng lúc xuất (°C) *</label><input class="input" type="number" step="0.1" inputmode="decimal" id="ltdT"></div><div class="field mt" id="ltdCW" hidden><label>Hành động khắc phục * <span class="small muted">(dưới ${min} °C – hâm lại, đo lại…)</span></label><input class="input" id="ltdC" maxlength="500"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="ltdGo">Xuất bến</button>',
      onMount: (m, close) => {
        const t = m.querySelector('#ltdT'), low = () => t.value !== '' && Number(t.value) < min;
        t.oninput = () => { m.querySelector('#ltdCW').hidden = !low(); };
        m.querySelector('#ltdGo').onclick = () => {
          if (t.value === '') return UI.toast('Nhập nhiệt độ thùng lúc xuất bến', 'err');
          if (low() && !m.querySelector('#ltdC').value.trim()) return UI.toast(`Dưới ${min} °C – ghi hành động khắc phục`, 'err');
          Store.act('DeliveryRoute/Dispatch', { form: { Id: id, TemperatureC: Number(t.value), CorrectiveAction: low() ? m.querySelector('#ltdC').value.trim() : '' }, tables: TABLES }).then(x => { if (x.ok) { UI.toast('Đã xuất bến', 'ok'); close(); reload(); } });
        };
      } });
  }
  function routeDrawer(r) {
    if (!r) return;
    const tag = s => UI.tag({ DELIVERED: 'Đã giao', FAILED: 'Thất bại', ARRIVED: 'Đã đến' }[s.status] || 'Chờ' + (s.late ? ' · trễ' : ''), { DELIVERED: 'green', FAILED: 'red', ARRIVED: 'blue' }[s.status] || (s.late ? 'orange' : ''));
    UI.drawer({ title: 'Chuyến ' + esc(r.routeNo || ''), sub: esc([r.shiftName, r.vehicleName, r.driverName].filter(Boolean).join(' · ')), width: 720,
      tabs: [{ label: 'Điểm giao', html: `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>#</th><th>Điểm giao</th><th>Hẹn</th><th>Đến</th><th class="num">Suất</th><th class="num">Nhận</th><th class="num">Khay thu</th><th>Trạng thái</th></tr></thead><tbody>${(r.listStop || []).map(s => `<tr><td>${s.sequenceNo}</td><td><b>${esc(s.customerName || '')}</b>${s.locationName ? '<br><span class="small muted">' + esc(s.locationName) + '</span>' : ''}</td><td>${hm(s.plannedArrival)}${s.windowEnd ? '–' + hm(s.windowEnd) : ''}</td><td>${hm(s.actualArrival) || '–'}</td><td class="num">${U.num(s.plannedMeals)}</td><td class="num">${s.accepted == null ? '–' : U.num(s.accepted)}</td><td class="num">${U.num(s.traysReturned || 0)}</td><td>${tag(s)}${s.failReason ? `<div class="small bad">${esc(s.failReason)}</div>` : ''}</td></tr>`).join('')}</tbody></table></div><div class="mt"><a class="btn sm" href="#/log-route-detail?id=${esc(r.id)}">Mở trang chuyến</a></div>` }] });
  }

  /** + Lập chuyến: ô Ca bắt buộc; chỉ điểm chưa gán của ca (mặc định chọn hết); xe bỏ xe Ngừng / [DEMO]. */
  function createDlg(el, f) {
    const pick = APP.logPick; if (!pick) return UI.toast('Đang tải danh mục xe – thử lại sau giây lát', 'warn');
    Promise.all(['Vehicle', 'Employee', 'Position', 'Shift'].map(t => Store.ensure(t))).then(() => {
      const vs = pick.vehicles().filter(v => !/\[DEMO\]/i.test([v.Code, v.LicensePlate, v.Note].join(' ')) && !/^(stopped|ngung)$/i.test(v.Status || ''));
      if (!vs.length) return UI.toast('Chưa có xe nào sẵn sàng', 'warn');
      const shifts = shiftsOf(st.data || { disp: {}, track: {} }).filter(s => s.id !== NOSHIFT);
      const all = shifts.length ? shifts : Store.rows('Shift').filter(s => !s.IsDeleted).map(s => ({ id: s.Id, name: s.Name || s.Code || '' }));
      const cur = all.some(s => s.id === st.shift) ? st.shift : (all[0] || {}).id || '';
      const opt = (v, l, sel) => `<option value="${esc(v)}"${sel ? ' selected' : ''}>${esc(l)}</option>`;
      UI.modal({ title: 'Lập chuyến', sub: 'Ngày giao ' + esc(U.date(st.date)) + ' · một chuyến chỉ chở một ca', size: 'md',
        body: `<div class="form-grid"><div class="field"><label>Ca *</label><select class="select" id="lcS">${all.map(s => opt(s.id, s.name, s.id === cur)).join('')}</select></div>
          <div class="field"><label>Xe *</label><select class="select" id="lcV">${vs.map(v => opt(v.Id, pick.vehLabel(v))).join('')}</select></div>
          <div class="field"><label>Tài xế</label><select class="select" id="lcD">${opt('', '— Chưa chọn tài xế —')}${pick.drivers().map(e => opt(e.Id, Store.label('Employee', e))).join('')}</select></div>
          <div class="field"><label>Giờ xuất bến dự kiến</label><input type="time" class="input" id="lcT"><div class="small muted">Để trống = giờ giao sớm nhất của ca − thời gian vận chuyển</div></div>
          <div class="field full"><label>Điểm giao chưa gán của ca</label><div id="lcP" class="small muted">Đang tải…</div></div></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="lcGo">Lập chuyến</button>',
        onMount: (m, close) => {
          const box = m.querySelector('#lcP');
          const fill = () => {
            const sid = m.querySelector('#lcS').value; box.innerHTML = 'Đang tải…';
            Store.query('DeliveryRoute/GetReadyOrders', { DeliveryDate: st.date, ShiftId: sid }).then(x => {
              if (!box.isConnected) return;
              const ords = x.ok ? (x.list || []).filter(o => !o.shiftId || o.shiftId === sid) : [];
              const dos = ((st.data && st.data.disp.listUnassigned) || []).filter(p => p.shiftId === sid || !p.shiftId);
              const ck = (attr, id, label) => `<label class="ltd-ck"><input type="checkbox" ${attr}="${esc(id)}" checked><span>${label}</span></label>`;
              box.classList.remove('muted');
              box.innerHTML = ords.map(o => ck('data-lo', o.orderId, `<b>${esc(o.customerName || '')}</b>${o.locationName ? ' – ' + esc(o.locationName) : ''} · ${U.num(o.mealQuantity)} suất${o.deliveryWindowFrom ? ' · nhận từ ' + esc(String(o.deliveryWindowFrom).slice(0, 5)) : ''}`)).join('')
                + dos.map(p => ck('data-lp', p.deliveryOrderId, `<b>${esc(p.customerName || '')}</b>${p.locationName ? ' – ' + esc(p.locationName) : ''} · ${U.num(p.meals)} suất · ${esc(p.deliveryNumber || '')}`)).join('')
                || '<span class="muted">Ca này không còn điểm chưa gán chuyến.</span>';
            });
          };
          m.querySelector('#lcS').onchange = fill; fill();
          m.querySelector('#lcGo').onclick = () => {
            const ids = a => [...m.querySelectorAll('[' + a + ']')].filter(c => c.checked).map(c => c.getAttribute(a));
            const lo = ids('data-lo'), lp = ids('data-lp'), t = m.querySelector('#lcT').value;
            if (!lo.length && !lp.length) return UI.toast('Chọn ít nhất một điểm giao', 'err');
            Store.act('DeliveryRoute/Create', { json: { deliveryDate: st.date + 'T00:00:00', shiftId: m.querySelector('#lcS').value || null, vehicleId: m.querySelector('#lcV').value, driverId: m.querySelector('#lcD').value || null,
              plannedStart: t ? st.date + 'T' + t + ':00' : null, plannedEnd: null, name: null, description: null, listOrderId: lo, listDeliveryOrderId: lp }, tables: TABLES })
              .then(x => { if (!x.ok) return; close(); const w = (x.data && x.data.listWarning) || []; UI.toast('Đã lập chuyến ' + esc((x.data && x.data.route && x.data.route.routeNo) || '') + (w.length ? ' – ' + esc(w.join('; ')) : ''), w.length ? 'warn' : 'ok'); st.shift = m.querySelector('#lcS').value; st.tab = 'load'; load(el, f); });
          };
        } });
    });
  }

  const prevRoute = APP.SCREENS['log-route'], prevExec = APP.SCREENS['log-execution'];
  APP.register('log-route', (el, f, p) => {
    if (!Store.isLive) return prevRoute && prevRoute(el, f, p);
    css();
    if (!st.date) st.date = today();
    if (p && /^\d{4}-\d{2}-\d{2}$/.test(p.date || '')) { if (p.date !== st.date) st.shift = ''; st.date = p.date; }
    if (p && p.tab) st.tab = p.tab;
    if (p && p.shift) st.shift = p.shift;
    el.innerHTML = APP.header(f, '', { noNote: true, noSub: true })
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="ltdBody"><div class="muted small" style="padding:16px">Đang tải…</div></div></div>'
      + '<div class="small muted mt">Chuyến chỉ chở một ca. "Đủ thực đơn" tính theo món của ca đó – ca sáng chia đủ là xếp xe đi được, không chờ ca khác. Thiếu → "Xếp có điều kiện" (ghi lý do, cần quyền duyệt điều phối). Xuất bến dưới 60 °C phải ghi khắc phục; mẻ của ca chưa lưu mẫu thì không xuất bến được.</div>';
    load(el, f, p);
  });

  // ================================================================ Chuyến của tôi (tài xế)
  APP.register('log-my-trip', (el, f, p) => {
    f = f || FN['log-my-trip']; css();
    const M = st.mine; if (!M.date) M.date = today();
    if (p && /^\d{4}-\d{2}-\d{2}$/.test(p.date || '')) M.date = p.date;
    el.innerHTML = APP.header(f, '', { noNote: true, noSub: true }) + '<div id="ltdMine" style="max-width:680px"><div class="card panel small muted">Đang tải…</div></div>';
    const re = () => APP.SCREENS['log-my-trip'](el, f, {});
    const box = el.querySelector('#ltdMine');
    Store.query('DeliveryRoute/GetMyTrack', { date: M.date }).then(x => {
      if (!box.isConnected) return;
      const nav = `<div class="row-flex mb" style="gap:8px;flex-wrap:wrap">${dayPre(M.date, 'data-md2')}</div>`;
      const wire = () => box.querySelectorAll('[data-md2]').forEach(b => b.onclick = () => { M.date = U.addDays(M.date, +b.dataset.md2); M.shift = ''; re(); });
      if (!x.ok) { box.innerHTML = nav + `<div class="card panel muted">${esc(x.message || 'Không tải được chuyến của bạn')}</div>`; wire(); return; }
      const routes = (x.data && x.data.listRoute) || [];
      if (!routes.length) { box.innerHTML = nav + '<div class="card panel empty">Ngày này bạn không có chuyến giao nào.</div>'; wire(); return; }
      const cas = []; routes.forEach(r => { const k = sk(r); if (!cas.some(c => c.k === k)) cas.push({ k, n: r.shiftName || 'Cả ngày' }); });
      if (!cas.some(c => c.k === M.shift)) M.shift = (cas.find(c => routes.some(r => sk(r) === c.k && r.status !== 'Completed')) || cas[cas.length - 1]).k;
      const mine = routes.filter(r => sk(r) === M.shift);
      const canGo = Store.perm('log-route').edit !== false;
      const stopCard = (r, s, cur) => {
        const cls = s.status === 'DELIVERED' ? 'dl' : s.status === 'FAILED' ? 'fl' : cur ? 'cur' : '';
        const tg = s.status === 'DELIVERED' ? UI.tag('Đã giao', 'green') : s.status === 'FAILED' ? UI.tag('Thất bại', 'red') : s.status === 'ARRIVED' ? UI.tag('Đã đến · hẹn ' + hm(s.plannedArrival), 'blue') : UI.tag('Hẹn ' + (hm(s.plannedArrival) || '–') + (s.late ? ' · trễ' : ''), s.late ? 'orange' : '');
        const bt = r.status === 'InTransit' && ['PLANNED', 'ARRIVED'].includes(s.status) ? `<div class="bt">${s.status === 'PLANNED' ? `<button class="btn" data-arr="${esc(s.stopId)}">${I('pin')} Đã đến</button>` : ''}<button class="btn primary" data-hand="${esc(s.stopId)}">${I('check')} Bàn giao…</button><button class="btn danger" data-fl="${esc(s.stopId)}">Giao thất bại</button>${s.address ? `<a class="btn" target="_blank" rel="noopener" href="https://www.google.com/maps/dir/?api=1&destination=${encodeURIComponent(s.address)}">Chỉ đường</a>` : ''}</div>` : '';
        return `<div class="ltd-stop ${cls}"><div class="spread"><span><span class="ltd-n">${s.sequenceNo}</span><b>${esc(s.customerName || '')}</b></span>${tg}</div>
          <div class="small muted" style="margin-left:34px">${esc(s.locationName || '')}${s.address ? ' · ' + esc(s.address) : ''}</div><div class="small" style="margin-left:34px">${U.num(s.plannedMeals)} suất${s.accepted != null ? ' · khách nhận ' + U.num(s.accepted) : ''}${s.traysReturned ? ' · thu ' + U.num(s.traysReturned) + ' khay' : ''}</div>
          ${s.failReason ? `<div class="small bad" style="margin-left:34px">${esc(s.failReason)}</div>` : ''}${bt}</div>`;
      };
      box.innerHTML = nav + `<div class="ltd-cas mb" role="group" aria-label="Ca giao">${cas.map(c => `<button type="button" class="${c.k === M.shift ? 'on' : ''}" data-mca="${esc(c.k)}">${esc(c.n)}</button>`).join('')}</div>`
        + mine.map(r => {
          const stops = r.listStop || [], curIdx = stops.findIndex(s => ['PLANNED', 'ARRIVED'].includes(s.status));
          const stTag = r.status === 'InTransit' ? UI.tag('Đang giao', 'blue') : r.status === 'Completed' ? UI.tag('Đã xong', 'green') : r.status === 'Loading' ? UI.tag('Đã xếp – chờ xuất bến', 'orange') : UI.tag('Chờ xếp xe', 'orange');
          return `<div class="card panel mb"><div class="spread"><b style="font-size:16px">${esc(r.routeNo || '')}</b>${stTag}</div>
            <div class="small muted">${esc(r.vehicleName || '')}${r.actualStart ? ' · xuất bến ' + hm(r.actualStart) : r.plannedStart ? ' · xuất bến dự kiến ' + hm(r.plannedStart) : ''} · ${U.num(stops.length)} điểm · ${U.num(stops.reduce((a, s) => a + (s.plannedMeals || 0), 0))} suất</div>
            ${OPEN.includes(r.status) ? `<div class="notice mt">${I('info')}<div>${r.status === 'Planned' ? 'Điều phối xếp xe khi đủ thực đơn của ca.' : 'Đã xếp xong.'} Xuất bến: đo nhiệt độ thùng (≥ 60 °C).</div></div>${r.status === 'Loading' && canGo ? `<button class="btn primary ltd-big mt" style="width:100%" data-mgo="${esc(r.id)}">Đo nhiệt độ & xuất bến</button>` : ''}` : ''}
            ${stops.map((s, i) => stopCard(r, s, i === curIdx && r.status === 'InTransit')).join('')}</div>`;
        }).join('');
      wire();
      box.querySelectorAll('[data-mca]').forEach(b => b.onclick = () => { M.shift = b.dataset.mca; re(); });
      box.querySelectorAll('[data-mgo]').forEach(b => b.onclick = () => dispatchDlg(b.dataset.mgo, routes.find(r => r.id === b.dataset.mgo), re));
      const geo = APP.logTrack ? APP.logTrack.geo : () => Promise.resolve({});
      box.querySelectorAll('[data-arr]').forEach(b => b.onclick = () => { b.disabled = true; geo().then(g => Store.act('DeliveryStop/Arrive', { form: Object.assign({ Id: b.dataset.arr }, g), tables: TABLES }).then(r => { if (r.ok) { UI.toast('Đã đến điểm giao' + (g.Latitude ? '' : ' (máy không gửi được vị trí)'), 'ok'); re(); } else b.disabled = false; })); });
      box.querySelectorAll('[data-hand]').forEach(b => b.onclick = () => APP.logTrack && APP.logTrack.handover(b.dataset.hand, re));
      box.querySelectorAll('[data-fl]').forEach(b => b.onclick = () => {
        const reasons = (Store.refList ? Store.refList('DeliveryFailReason') : []) || [];
        UI.modal({ title: 'Giao thất bại', size: 'sm',
          body: `<div class="field"><label>Lý do *</label><select class="select" id="mfR"><option value="">— Chọn lý do —</option>${reasons.map(z => `<option value="${esc(z.name || z.code)}">${esc(z.name || z.code)}</option>`).join('')}</select></div><div class="field mt"><label>Ghi chú</label><input class="input" id="mfN" maxlength="500"></div><div class="small muted mt">Điểm chuyển sang tab "Cần giao lại" của Giao hàng hôm nay; điều phối được báo ngay.</div>`,
          foot: '<button class="btn" data-close>Hủy</button><button class="btn danger" id="mfGo">Ghi giao thất bại</button>',
          onMount: (m, close) => m.querySelector('#mfGo').onclick = () => { const r = m.querySelector('#mfR').value, n = m.querySelector('#mfN').value.trim(); if (!r) return UI.toast('Chọn lý do giao thất bại', 'err');
            geo().then(g => Store.act('DeliveryStop/Fail', { form: Object.assign({ Id: b.dataset.fl, Reason: n ? r + ' – ' + n : r }, g), tables: TABLES }).then(x2 => { if (x2.ok) { UI.toast('Đã ghi giao thất bại – điều phối sẽ gán chuyến khác', 'warn'); close(); re(); } })); } });
      });
    });
  });

  // ================================================================ Sổ giao hàng (tra cứu)
  APP.register('log-execution', (el, f, p) => {
    if (!Store.isLive) return prevExec && prevExec(el, f, p);
    css();
    const B = st.book;
    // Mã cũ: chế độ tài xế → Chuyến của tôi; tab board (Chuyến hôm nay) → Giao hàng hôm nay tab Đang giao.
    if (p && p.mode === 'driver') return APP.go('log-my-trip');
    if (p && p.tab === 'board') return APP.go('log-route?tab=run');
    if (p && ['route', 'pod', 'map'].includes(p.tab)) B.tab = p.tab;
    if (!B.from) { const t = new Date(today() + 'T00:00:00'); B.from = U.addDays(today(), -((t.getDay() + 6) % 7)); }
    const to = U.addDays(B.from, 6);
    el.innerHTML = APP.header(f, '', { noNote: true, noSub: true })
      + `<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist">${[['route', 'Chuyến'], ['pod', 'Sổ giao nhận'], ['map', 'Bản đồ']].map(([k, l]) => `<button type="button" class="tab ${B.tab === k ? 'active' : ''}" data-bt="${k}">${l}</button>`).join('')}</div><div id="ltdBook"><div class="muted small" style="padding:16px">Đang tải…</div></div></div>`;
    const re = () => APP.SCREENS['log-execution'](el, f, {});
    el.querySelectorAll('[data-bt]').forEach(b => b.onclick = () => { B.tab = b.dataset.bt; re(); });
    const body = el.querySelector('#ltdBook');
    if (B.tab === 'pod') { body.style.padding = '12px'; return APP.logTrack ? APP.logTrack.podBook(body, today()) : null; }
    if (B.tab === 'map') { body.style.padding = '12px'; return APP.logTrack ? APP.logTrack.mapTab(body, today()) : null; }
    const days = Array.from({ length: 7 }, (_, i) => U.addDays(B.from, i));
    Promise.all(days.map(d => Store.query('DeliveryRoute/GetTrackBoard', { date: d }))).then(res => {
      if (!body.isConnected) return;
      const rows = [];
      res.forEach((x, i) => { if (x.ok) ((x.data && x.data.listRoute) || []).forEach(t => rows.push({ Id: t.id, day: days[i], t })); });
      const shifts = [...new Set(rows.map(r => r.t.shiftName || 'Cả ngày'))];
      UI.table(body, {
        rows, navKey: 'log-execution', onRow: id => APP.go('log-route-detail?id=' + encodeURIComponent(id)),
        cols: [
          { k: 'day', label: 'Ngày', render: r => esc(U.date(r.day).slice(0, 5)), sortv: r => r.day },
          { k: 'no', label: 'Chuyến', render: r => `<b>${esc(r.t.routeNo || '')}</b>`, text: r => r.t.routeNo || '' },
          { k: 'ca', label: 'Ca', render: r => esc(r.t.shiftName || 'Cả ngày'), text: r => r.t.shiftName || 'Cả ngày' },
          { k: 'veh', label: 'Xe', render: r => esc(r.t.vehicleName || '–'), text: r => r.t.vehicleName || '' },
          { k: 'drv', label: 'Tài xế', render: r => esc(r.t.driverName || '–'), text: r => r.t.driverName || '' },
          { k: 'pts', label: 'Điểm', render: r => `${U.num((r.t.listStop || []).filter(s => s.status === 'DELIVERED').length)}/${U.num((r.t.listStop || []).length)}` },
          { k: 'temp', label: 'Nhiệt độ xuất bến', render: r => r.t.dispatchTemperature != null ? U.num(r.t.dispatchTemperature, 1) + ' °C' : '–' },
          { k: 'st', label: 'Trạng thái', render: r => UI.tag(r.t.statusName || '', r.t.status === 'Completed' ? 'green' : r.t.status === 'InTransit' ? 'blue' : ''), text: r => r.t.statusName || '' },
        ],
        list2: { item: 'chuyến', unit: 'chuyến', placeholder: 'Tìm chuyến, khách, xe, tài xế', searchText: r => (r.t.listStop || []).map(s => s.customerName).join(' '),
          pre: `<span class="row-flex" style="gap:4px"><button type="button" class="btn sm" data-bw="-7" aria-label="Tuần trước">‹</button><span class="small" style="min-width:110px;text-align:center"><b>${esc(U.date(B.from).slice(0, 5))} – ${esc(U.date(to).slice(0, 5))}</b></span><button type="button" class="btn sm" data-bw="7" aria-label="Tuần sau">›</button></span>`,
          filters: [{ k: 'ca', label: 'Ca', get: r => r.t.shiftName || 'Cả ngày', order: shifts }, { k: 'st', label: 'Trạng thái', get: r => r.t.statusName || '' }] },
        after: root => root.querySelectorAll('[data-bw]').forEach(b => b.onclick = () => { B.from = U.addDays(B.from, +b.dataset.bw); re(); }),
      });
    });
  });
})();

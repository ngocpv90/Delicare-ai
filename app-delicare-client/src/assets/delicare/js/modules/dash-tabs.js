/* UI-6.52 (D-139): "Bảng điều hành" (#/dash-exec?tab=overview|kpi|cost&date=yyyy-MM-dd&shift=…) – 3 tab dùng chung một bộ lọc:
 * ô ngày mở lịch + ◀ ▶ + "Hôm nay" (mọi ngày đã qua, tối đa hôm nay + 7) · Ca · Chi nhánh (ngữ cảnh chung ở thanh trên).
 * Mở từ menu (không có ?date) = HÔM NAY; chuyển tab giữ ngày / ca (link tab mang date + shift). Tab theo quyền Xem mục: Tổng quan = dash-exec,
 * Chỉ số kinh doanh = kpi-daily, Giá vốn & lãi gộp = cost-meal (2 mục ẩn khỏi sidebar, giữ dòng quyền). Thân tab = đúng màn cũ (p._embed) – không viết logic thứ hai.
 * Route cũ #/kpi-daily (?view=month), #/kpi-monthly, #/cost-meal (?month=) chuyển sang tab. Ô Ca mờ ở tab Chỉ số / Giá vốn (không chia theo ca – D-139 g).
 * Chế độ DEMO (không có máy chủ) giữ các màn cũ. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const FN = APP.FN || {};
  const S = APP.SCREENS;
  const baseOverview = S['dash-exec'], baseKpi = APP.kpiView || S['kpi-daily'], baseCost = APP.costMealView || S['cost-meal'];
  /** [khóa tab, tên, mục quyền, có chia ca, màn vẽ thân] – RPT-1 thêm tab "Kết quả kinh doanh" qua APP.dashTabs.push. */
  const TABS = APP.dashTabs = [
    ['overview', 'Tổng quan', 'dash-exec', true, (el, p) => baseOverview(el, FN['dash-exec'], p)],
    ['kpi', 'Chỉ số kinh doanh', 'kpi-daily', false, (el, p) => baseKpi(el, FN['kpi-daily'] || FN['dash-exec'], p)],
    ['cost', 'Giá vốn & lãi gộp', 'cost-meal', false, (el, p) => baseCost(el, FN['cost-meal'] || FN['dash-exec'], p)],
  ];
  const DX = { shift: '' };
  const TODAY = () => U.day(U.iso(new Date()));
  const MAXD = () => U.addDays(TODAY(), 7);
  const isDate = d => /^\d{4}-\d{2}-\d{2}$/.test(d || '');
  const DOW = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
  const can = id => Store.perm(id).access !== false && !(id === 'dash-exec' && Store.perm(id).tabsOnly);
  APP.dashTabsFor = () => TABS.filter(t => can(t[2]));
  const href = (tab, date, shift) => `#/dash-exec?tab=${tab}&date=${date}${shift ? '&shift=' + encodeURIComponent(shift) : ''}`;
  // KH-TEST-1.4 (D-199 – T1): Tổng quan chọn kỳ Ngày · Khoảng ngày · Tháng · Quý · Năm. Ngày = màn cũ (ca, việc hôm nay); kỳ khác = bảng chỉ số
  // cộng dồn (Dashboard/GetPeriod – cùng nguồn Kết quả kinh doanh), Ca khóa. Kỳ ghi vào địa chỉ (?per=&date= | &from=&to=) để quay lại đúng kỳ.
  const PERS = [['day', 'Ngày'], ['range', 'Khoảng ngày'], ['month', 'Tháng'], ['quarter', 'Quý'], ['year', 'Năm']];
  const perHref = (per, date, from, to) => `#/dash-exec?tab=overview&per=${per}&date=${date}${per === 'range' ? `&from=${from}&to=${to}` : ''}`;
  const firstOf = d => d.slice(0, 8) + '01';
  const shiftPer = (per, date, n) => { const x = new Date(date.slice(0, 7) + '-01T00:00:00'); x.setMonth(x.getMonth() + n * (per === 'quarter' ? 3 : per === 'year' ? 12 : 1)); return U.day(U.iso(x)); };
  const perLabel = (per, date) => { const x = new Date(date + 'T00:00:00'); return per === 'month' ? `Tháng ${String(x.getMonth() + 1).padStart(2, '0')}/${x.getFullYear()}` : per === 'quarter' ? `Quý ${Math.floor(x.getMonth() / 3) + 1}/${x.getFullYear()}` : 'Năm ' + x.getFullYear(); };
  const perFmt = (u, v) => v === null || v === undefined ? '–' : u === 'PCT' ? U.num(v, 1) + ' %' : u === 'VND' ? U.money(v) : U.num(v);
  function periodBody(box, per, date, from, to) {
    box.innerHTML = '<div class="card panel muted small">Đang tải…</div>';
    const q = per === 'range' ? { period: per, from, to } : { period: per, date };
    if (Store.ctx.branch) q.branchId = Store.ctx.branch;
    Store.query('Dashboard/GetPeriod', q).then(x => {
      if (!box.isConnected) return;
      if (!x.ok || !x.data) { box.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được số liệu của kỳ')}</div>`; return; }
      const d = x.data, rows = d.listRow || [];
      const diff = r => { if (r.value == null || r.prev == null || Number(r.prev) === 0 && Number(r.value) === 0) return '<span class="muted">–</span>';
        const dv = Number(r.value) - Number(r.prev); if (!dv) return '<span class="muted">không đổi</span>';
        const good = r.lowerIsBetter ? dv < 0 : dv > 0; const txt = r.unit === 'PCT' ? U.num(Math.abs(dv), 1) + ' điểm' : r.prev ? U.num(Math.abs(dv) / Math.abs(Number(r.prev)) * 100, 1) + ' %' : perFmt(r.unit, Math.abs(dv));
        return `<span class="${good ? 'good' : 'warn'}">${dv > 0 ? '▲' : '▼'} ${txt}</span>`; };
      box.innerHTML = `<div class="card panel"><div class="spread mb"><div><b>${esc(d.label)}</b> <span class="tag blue">số cộng dồn của kỳ</span><div class="small muted">So với ${esc(d.prevLabel)}</div></div></div>
        <div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Chỉ số</th><th class="num">Kỳ đang xem</th><th class="num">Kỳ trước</th><th class="num">Thay đổi</th><th>Nguồn</th></tr></thead><tbody>${rows.map(r => `<tr><td><b>${esc(r.name)}</b></td><td class="num"><b>${perFmt(r.unit, r.value)}</b></td><td class="num">${perFmt(r.unit, r.prev)}</td><td class="num">${diff(r)}</td><td class="small muted" style="white-space:normal">${esc(r.source || '')}</td></tr>`).join('')}</tbody></table></div>
        <div class="small muted mt">Kỳ khác Ngày đọc số đã chốt, cộng dồn cả kỳ – tỷ lệ = tổng tử số ÷ tổng mẫu số (bình quân theo suất), suất / doanh thu / nguyên vật liệu khớp báo cáo Kết quả kinh doanh.${d.showMoney ? '' : ' Doanh thu và tiền nguyên vật liệu chỉ hiện với tài khoản được xem Kết quả kinh doanh.'} Phần "Việc cần xử lý hôm nay" và lọc theo ca chỉ có khi xem Ngày.</div></div>`;
    });
  }

  /** Bộ lọc ngày dùng lại được: ô ngày (lịch) + ◀ ▶ + Hôm nay; onPick(yyyy-MM-dd). */
  APP.dateBar = (date, opt = {}) => {
    const max = opt.max || MAXD(), dd = new Date(date + 'T00:00:00');
    return `<div class="dx-date" role="group" aria-label="Chọn ngày"><button class="btn sm" data-dxd="-1" aria-label="Ngày trước">◀</button>
      <label class="dx-cal" title="Chọn ngày (tối đa ${U.date(max)})"><span class="dx-dow">${DOW[dd.getDay()]}</span><input type="date" class="input" id="dxDate" value="${esc(date)}" max="${esc(max)}" aria-label="Ngày"><span class="dx-vn">${esc(U.date(date))}</span></label>
      <button class="btn sm" data-dxd="1" aria-label="Ngày sau" ${date >= max ? 'disabled' : ''}>▶</button>${date !== TODAY() ? '<button class="btn sm" data-dxd="0">Hôm nay</button>' : ''}</div>`;
  };
  APP.bindDateBar = (el, date, onPick) => {
    const pick = d => { if (!isDate(d)) return; if (d > MAXD()) { UI.toast('Chỉ chọn được tối đa đến ' + U.date(MAXD()), 'warn'); d = MAXD(); } onPick(d); };
    el.querySelectorAll('[data-dxd]').forEach(b => b.onclick = () => pick(b.dataset.dxd === '0' ? TODAY() : U.addDays(date, +b.dataset.dxd)));
    const inp = el.querySelector('#dxDate'); if (inp) inp.onchange = e => pick(e.target.value);
  };

  APP.register('dash-exec', (el, f, p) => {
    p = p || {};
    if (!Store.isLive) return baseOverview(el, f, p);
    const list = APP.dashTabsFor();
    if (!list.length) return baseOverview(el, f, p);
    let date = isDate(p.date) ? p.date : TODAY();
    if (date > MAXD()) date = MAXD();
    if (p.shift !== undefined) DX.shift = p.shift || '';
    const t = list.find(x => x[0] === p.tab) || list[0];
    const per = t[0] === 'overview' && PERS.some(x => x[0] === p.per) ? p.per : 'day';
    const pfrom = isDate(p.from) ? p.from : firstOf(date), pto = isDate(p.to) && p.to >= pfrom ? p.to : (date >= pfrom ? date : pfrom);
    const curPer = per === 'month' ? firstOf(TODAY()) : per === 'quarter' ? TODAY().slice(0, 5) + String(Math.floor((+TODAY().slice(5, 7) - 1) / 3) * 3 + 1).padStart(2, '0') + '-01' : TODAY().slice(0, 5) + '01-01';
    const perBar = t[0] !== 'overview' ? '' : `<span class="seg" role="group" aria-label="Kỳ">${PERS.map(([v, l]) => `<button class="seg-b ${v === per ? 'on' : ''}" data-per="${v}" aria-pressed="${v === per}">${l}</button>`).join('')}</span>`;
    const navBar = per === 'day' ? APP.dateBar(date) : per === 'range'
      ? `<div class="dx-date" role="group" aria-label="Khoảng ngày"><input type="date" class="input" id="dxFrom" value="${esc(pfrom)}" max="${esc(TODAY())}" aria-label="Từ ngày"> – <input type="date" class="input" id="dxTo" value="${esc(pto)}" max="${esc(TODAY())}" aria-label="Đến ngày"></div>`
      : `<div class="dx-date" role="group" aria-label="Kỳ"><button class="btn sm" data-dxp="-1" aria-label="Kỳ trước">◀</button><b>${esc(perLabel(per, date))}</b><button class="btn sm" data-dxp="1" aria-label="Kỳ sau" ${shiftPer(per, date, 0) >= curPer ? 'disabled' : ''}>▶</button></div>`;
    const shiftOn = t[3] && per === 'day';
    if (p.tab && p.tab !== t[0] && TABS.some(x => x[0] === p.tab)) UI.toast('Anh / chị chưa có quyền xem tab này', 'warn');
    const shifts = Store.rows('Shift');
    const branch = Store.ctx.branch ? Store.label('OrganizationUnit', Store.ctx.branch) : 'Toàn công ty';
    el.innerHTML = APP.header(Object.assign({}, f, { name: 'Bảng điều hành', grp: 'Điều hành' }), (Store.perm('hr-my').access !== false ? `<a class="btn primary" href="#/hr-my" id="dxMine" hidden></a>` : '') + `<a class="btn" href="#/flow-e2e">${I('flow')} 9 luồng nghiệp vụ</a>`, { noNote: true, title: 'Bảng điều hành', sub: 'Theo dõi toàn bộ hoạt động bếp trung tâm, kho, QC, giao nhận, chỉ số kinh doanh và giá vốn theo ngày / ca / đơn vị.' })
      + `<div class="card dx-bar" data-help="dash-filter">${perBar}${navBar}
          <label class="dx-f ${shiftOn ? '' : 'off'}"><span>Ca</span><select class="select" id="dxShift" ${shiftOn ? '' : 'disabled'} ${t[3] && !shiftOn ? 'title="Chỉ chọn ca khi xem một ngày"' : ''}><option value="">Tất cả ca</option>${shifts.map(s => `<option value="${s.Id}" ${s.Id === DX.shift ? 'selected' : ''}>${esc(s.Name)}</option>`).join('')}</select>${t[3] ? (shiftOn ? '' : '<span class="small muted">Chỉ chọn ca khi xem một ngày</span>') : '<span class="small muted">Không chia theo ca</span>'}</label>
          <span class="dx-f"><span>Chi nhánh</span><b class="small" title="Đổi ở ô Đơn vị làm việc trên thanh trên cùng">${esc(branch)}</b></span></div>
        <nav class="ac-tabs" aria-label="Bảng điều hành">${list.map(x => `<a class="ac-tab ${x === t ? 'on' : ''}" href="${href(x[0], date, DX.shift)}" ${x === t ? 'aria-current="page"' : ''}>${esc(x[1])}</a>`).join('')}</nav><div id="dxBody"></div>`;
    if (per === 'day') APP.bindDateBar(el, date, d => { location.hash = href(t[0], d, DX.shift); });
    el.querySelectorAll('[data-per]').forEach(b => b.onclick = () => { const v = b.dataset.per; location.hash = v === 'day' ? href('overview', date, DX.shift) : perHref(v, v === 'range' ? date : date, pfrom, pto); });
    el.querySelectorAll('[data-dxp]').forEach(b => b.onclick = () => { location.hash = perHref(per, shiftPer(per, date, +b.dataset.dxp), pfrom, pto); });
    const rng = () => { const a = el.querySelector('#dxFrom').value, z = el.querySelector('#dxTo').value; if (!isDate(a) || !isDate(z)) return; if (z < a) return UI.toast('Đến ngày phải sau hoặc bằng Từ ngày', 'warn'); location.hash = perHref('range', date, a, z); };
    ['#dxFrom', '#dxTo'].forEach(s => { const i = el.querySelector(s); if (i) i.onchange = rng; });
    // VCT-1: người điều hành vào Bảng điều hành nhưng vẫn thấy việc của mình (một chạm sang Việc của tôi).
    const mine = el.querySelector('#dxMine');
    // PERF-1: Việc của tôi (MyTask/GetMine, nặng) chỉ để ghi số lên nút → chạy khi số liệu chính của màn đã tải xong (Store.whenIdle), không tranh máy chủ với số liệu chính của bảng.
    if (mine) Store.whenIdle(() => mine.isConnected && Store.query('MyTask/GetMine').then(r => { const ts = (r.ok && r.data && r.data.listTask) || []; if (!mine.isConnected || !ts.length) return; const hot = ts.filter(x => x.urgency === 'HIGH').length; mine.textContent = `Việc của tôi: ${ts.length}${hot ? ` (${hot} gấp)` : ''}`; mine.hidden = false; }));
    el.querySelector('#dxShift').onchange = e => { DX.shift = e.target.value; location.hash = href(t[0], date, DX.shift); };
    if (per !== 'day') return periodBody(el.querySelector('#dxBody'), per, per === 'range' ? date : shiftPer(per, date, 0), pfrom, pto);
    t[4](el.querySelector('#dxBody'), Object.assign({}, p, { _embed: true, _date: date, _shift: t[3] ? DX.shift : '' }));
  });

  // Route cũ → tab (chỉ chế độ có máy chủ; DEMO giữ màn cũ).
  const redirect = (id, tab, base) => APP.register(id, (el, f, p) => {
    p = p || {};
    if (!Store.isLive) return base && base(el, f, p);
    let date = isDate(p.date) ? p.date : '';
    if (!date && /^\d{4}-\d{2}$/.test(p.month || '')) date = p.month + '-01';
    const extra = id === 'kpi-monthly' || p.view === 'month' ? 'month' : p.view === 'day' ? 'day' : '';
    if (extra) try { localStorage.setItem('dc.kpiView', extra); } catch (e) { /* máy chặn lưu */ }
    location.replace('#/dash-exec?tab=' + tab + (date ? '&date=' + date : ''));
  });
  redirect('kpi-daily', 'kpi', S['kpi-daily']);
  redirect('kpi-monthly', 'kpi', S['kpi-monthly']);
  redirect('cost-meal', 'cost', S['cost-meal']);
})();

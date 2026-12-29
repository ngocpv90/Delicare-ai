/* SX-1.3 (D-191, D-194 gói 2 – mockup docs/frontend-handoff/assets/san-xuat › Kế hoạch sản xuất; thay UI-6.23 / D-104): Sản xuất › Kế hoạch sản xuất (#/prod-plan).
 * Hệ thống tự lập và tự ra lệnh sau chốt đơn – luôn ra lệnh phần làm được; màn này cho thấy ngoại lệ cần người xử lý và tra cứu kế hoạch.
 * Khuôn danh sách gọn, 4 tab: Cần xử lý (listTodo của GetDays – món chờ công thức → Bếp trưởng Mở công thức · Nháp / sửa tay / chưa ra lệnh → Kế hoạch Phát hành ·
 * thiếu NL → Xem thiếu · đơn đã chốt chưa có kế hoạch → Lập lại) · 7 ngày tới (bảng ca × ngày: ô xanh = đã ra lệnh, xám = dự kiến; dòng Trạng thái + Tổng suất; bấm cột ngày → Bảng sản xuất ngày)
 * · Danh sách kế hoạch · Nhật ký tự động. Chỉ số cạnh tên: hôm nay n lệnh · x / y món · n việc cần xử lý · giờ chốt đơn. Bỏ dải 4 bước + 4 thẻ + "Suất chưa chốt".
 * API: ProductionPlan/GetDays (From, To ≤ 14 ngày) · Publish (Phát hành – duyệt + ra lệnh phần làm được) · Recalculate (Lập / Tính lại) · GetShortage (chỉ đọc). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const ID = 'prod-plan';
  const pd = { tab: 'todo', from: null, data: null, log: null };
  const DOW = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
  const dd = v => { const s = U.day(v); return s ? s.slice(8, 10) + '/' + s.slice(5, 7) : ''; };
  const dow = v => DOW[new Date(U.day(v) + 'T00:00').getDay()];
  const TAG = { released: 'green', partial: 'orange', approved: 'blue', draft: 'orange', held: 'red' };
  const KIND = { RECIPE_WAIT: ['Món chờ', 'red'], SHORTAGE: ['Thiếu NL', 'orange'], DRAFT_EDITED: ['Sửa tay', 'blue'], DRAFT: ['Chưa phát hành', 'blue'], NOT_RELEASED: ['Chưa ra lệnh', 'blue'], NO_PLAN: ['Chưa có kế hoạch', 'red'] };
  const canEdit = () => Store.perm(ID).edit !== false;
  const chef = () => Store.perm('menu-recipe').edit === true;
  const planHref = id => '#/prod-plan-detail?id=' + encodeURIComponent(id);
  const TABLES = ['ProductionPlan', 'ProductionPlanLine', 'ProductionOrder', 'ProductionBatche', 'MaterialReservation', 'ApprovalRequest'];

  function css() {
    if (document.getElementById('plCss')) return;
    const s = document.createElement('style'); s.id = 'plCss';
    s.textContent = `.pl-grid{width:100%;border-collapse:collapse;font-size:13px}.pl-grid th,.pl-grid td{padding:10px 8px;border-bottom:1px solid var(--line);text-align:right;white-space:nowrap}
.pl-grid th{font-size:12px;font-weight:600;color:var(--muted);vertical-align:bottom}.pl-grid th.l,.pl-grid td.l{text-align:left}.pl-grid th a{color:inherit;text-decoration:none}.pl-grid th a:hover b{text-decoration:underline}
.pl-grid th.today{color:var(--net-green-t,var(--primary-d,#6F9131))}.pl-grid tr.hd td{background:#FAFBF8}.pl-grid td.cel-r{background:#EFF5E5;color:var(--net-green-t,#4E6B1F);font-weight:600}.pl-grid td.cel-p{background:#FFF4E5;color:#9A4A0E;font-weight:600}
.pl-grid td.cel-g{color:var(--net-muted,#8A9386)}.pl-grid td .small{display:block;white-space:normal;font-weight:400;max-width:150px;margin-left:auto}
.pl-leg{display:flex;gap:16px;flex-wrap:wrap;align-items:center;font-size:12px;color:var(--muted);padding:10px 16px 14px}.pl-sw{display:inline-block;width:12px;height:12px;border-radius:3px;margin-right:5px;vertical-align:-1px}
.pl-sw.r{background:#DCEBC5}.pl-sw.p{background:#FFE3C2}.pl-sw.g{background:#EEF1EA}.pl-tool{padding:12px 16px}`;
    document.head.appendChild(s);
  }

  function load(el, f) {
    const q = pd.from ? { From: pd.from, To: U.addDays(pd.from, 6) } : {};
    return Store.query('ProductionPlan/GetDays', q).then(r => {
      if (!el.isConnected) return;
      if (!r.ok || !r.data) { const b = el.querySelector('#plBody'); if (b) b.innerHTML = `<div class="muted" style="padding:16px">${esc((r.res && r.res.responseMessage) || r.message || 'Không tải được kế hoạch sản xuất')}</div>`; return; }
      pd.data = r.data; pd.from = U.day(r.data.from); pd.log = null; draw(el, f);
    });
  }

  // ---------------------------------------------------------------- đầu trang: chỉ số cạnh tên + nút
  function head(el, d) {
    const today = U.day(d.today), x = (d.listDay || []).find(z => U.day(z.date) === today);
    const todo = (d.listTodo || []).length, lockFor = U.addDays(today, 1);
    const h1 = el.querySelector('.page-heading h1');
    if (h1) {
      let c = h1.querySelector('#plChips'); if (!c) { h1.insertAdjacentHTML('beforeend', '<span class="ks-chips" id="plChips"></span>'); c = h1.querySelector('#plChips'); }
      c.innerHTML = (x ? `<span class="ks-chip g">Hôm nay ${dd(today)}: ${U.num(x.productionOrderCount || 0)} lệnh${x.dishCount ? ` · ${U.num(x.dishReleased || 0)} / ${U.num(x.dishCount)} món` : ''}</span>` : '')
        + (todo ? `<button type="button" class="ks-chip o" data-pc="todo">${U.num(todo)} việc cần xử lý</button>` : '')
        + `<span class="ks-chip g">Chốt đơn ${dd(lockFor)} lúc ${esc(d.lockAt || '')}</span>`;
      c.querySelectorAll('[data-pc]').forEach(b => b.onclick = () => { pd.tab = 'todo'; draw(el, null); });
    }
    const hd = el.querySelector('.heading-actions');
    if (hd) hd.innerHTML = canEdit() ? '<button class="btn" id="plRecalc">Tính lại ngày…</button>' : '';
    const rb = el.querySelector('#plRecalc');
    if (rb) rb.onclick = () => {
      const days = (d.listDay || []).filter(z => z.lockedMeals > 0 || z.planId);
      if (!days.length) return UI.toast('Kỳ này chưa có ngày nào có đơn đã chốt', 'warn');
      UI.modal({ title: 'Tính lại kế hoạch theo đơn đã chốt', size: 'sm',
        body: `<div class="field"><label>Ngày sản xuất</label><select class="input" id="plDay">${days.map(z => `<option value="${z._i}">${dow(z.date)} ${U.date(z.date)} · ${esc(z.planNumber || 'chưa có kế hoạch')} · ${U.num(z.lockedMeals)} suất đã chốt</option>`).join('')}</select></div>
          <div class="small muted mt">Lập lại từ đơn đã chốt – đủ công thức thì hệ thống tự duyệt và ra lệnh phần làm được, món thiếu công thức chờ riêng.</div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="plGo">Tính lại</button>',
        onMount: (m, close) => { m.querySelector('#plGo').onclick = () => { const z = d.listDay[+m.querySelector('#plDay').value]; close(); recalc(el, z); }; } });
    };
  }

  // ---------------------------------------------------------------- tab Cần xử lý
  function todoTab(el, body, d) {
    const rows = (d.listTodo || []).map((t, i) => Object.assign({ Id: 't' + i }, t)).sort((a, b) => (U.day(a.date) + (a.urgent ? 0 : 1)).localeCompare(U.day(b.date) + (b.urgent ? 0 : 1)));
    const act = t => {
      if (t.action === 'openRecipe') return chef() && t.dishId ? `<a class="btn xs" href="#/menu-recipe?dishId=${esc(t.dishId)}">Mở công thức</a>` : '<span class="small muted">Bếp trưởng khóa công thức</span>';
      if (t.action === 'publish') return canEdit() && t.planId ? `<button class="btn xs primary" data-pub="${esc(t.Id)}">Phát hành</button>` : '<span class="small muted">Kế hoạch phát hành</span>';
      if (t.action === 'shortage') return t.planId ? `<button class="btn xs" data-short="${esc(t.Id)}">Xem thiếu</button>` : '';
      if (t.action === 'recalc') return canEdit() ? `<button class="btn xs orange" data-rc="${esc(t.Id)}">Lập lại</button>` : '';
      return '';
    };
    UI.table(body, {
      rows, navKey: ID + '-todo',
      cols: [
        { k: 'date', label: 'Ngày', render: t => `<b>${dow(t.date)} ${dd(t.date)}</b>`, sortv: t => U.day(t.date) },
        { k: 'text', label: 'Việc', render: t => { const k = KIND[t.kind] || [t.kindName || '', 'gray']; return `${UI.tag(t.kindName || k[0], k[1])} <b>${esc(t.text || '')}</b>${t.planNumber ? `<div class="small muted">${esc(t.planNumber)}</div>` : ''}`; }, text: t => [t.kindName, t.text, t.planNumber, t.dishName].join(' ') },
        { k: 'owner', label: 'Ai xử lý · hệ thống làm gì', render: t => `<b>${esc(t.owner || '')}</b><div class="small muted">${esc(t.systemNote || '')}</div>`, text: t => [t.owner, t.systemNote].join(' ') },
      ],
      actions: act,
      list2: { item: 'việc', unit: 'việc', placeholder: 'Tìm ngày, món, kế hoạch…', pre: weekNav(d),
        filters: [{ k: 'kind', label: 'Loại việc', get: t => t.kindName || '' }, { k: 'owner', label: 'Ai xử lý', get: t => t.owner || '' }] },
      empty: 'Không có việc cần xử lý – hệ thống đã ra lệnh mọi phần làm được.',
      after: root => {
        wireWeek(el, root);
        const byId = id => rows.find(r => r.Id === id);
        root.querySelectorAll('[data-pub]').forEach(b => b.onclick = e => { e.stopPropagation(); publish(el, byId(b.dataset.pub)); });
        root.querySelectorAll('[data-short]').forEach(b => b.onclick = e => { e.stopPropagation(); shortage(byId(b.dataset.short)); });
        root.querySelectorAll('[data-rc]').forEach(b => b.onclick = e => { e.stopPropagation(); const t = byId(b.dataset.rc); recalc(el, (d.listDay || []).find(z => U.day(z.date) === U.day(t.date)) || { date: t.date, planId: t.planId, planNumber: t.planNumber, lockedMeals: 0 }); });
      },
    });
    foot(el, '<b>Không ngày nào bị giữ cả ngày.</b> Hệ thống luôn ra lệnh phần làm được; chỉ món thiếu công thức khóa chờ riêng (khóa công thức → tự ra lệnh món đó); thiếu nguyên liệu vẫn ra lệnh + thẻ việc Mua hàng / Kho; giờ ca đã qua vẫn ra lệnh, mẻ đánh dấu trễ; kế hoạch sửa tay chờ Phát hành – quá giờ chốt đơn ngày trước thì tự phát hành bản đã sửa.');
  }

  const weekNav = d => `<span class="row-flex" style="gap:4px"><button type="button" class="btn sm" data-wk="-7" aria-label="7 ngày trước">‹</button><span class="small" style="min-width:110px;text-align:center"><b>${dd(d.from)} – ${dd(d.to)}</b></span><button type="button" class="btn sm" data-wk="7" aria-label="7 ngày sau">›</button>${U.day(d.from) !== U.day(d.today) ? '<button type="button" class="btn sm" data-wk="0">7 ngày tới</button>' : ''}</span>`;
  const wireWeek = (el, root) => root.querySelectorAll('[data-wk]').forEach(b => b.onclick = () => { pd.from = +b.dataset.wk ? U.addDays(pd.from, +b.dataset.wk) : U.day(pd.data.today); load(el); });
  const foot = (el, html) => { const x = el.querySelector('#plFoot'); if (x) x.innerHTML = html || ''; };

  // ---------------------------------------------------------------- tab 7 ngày tới (ca × ngày)
  function daysTab(el, body, d) {
    const days = d.listDay || [], today = U.day(d.today), shifts = d.listShift || [];
    const cell = (x, s) => { const c = (x.listShift || []).find(z => z.shiftId === s.shiftId); if (!c || !c.meals) return '<td class="cel-g">–</td>';
      const cls = c.status === 'released' ? 'cel-r' : c.status === 'partial' ? 'cel-p' : 'cel-g';
      return `<td class="${cls}" title="${esc(`${s.shiftName || s.shiftCode || ''} · ${dow(x.date)} ${dd(x.date)}: ${U.num(c.meals)} suất${c.productionOrderCount ? ' · ' + U.num(c.productionOrderCount) + ' lệnh SX' : ''}`)}">${U.num(c.meals)}</td>`; };
    const stTag = x => { if (x.dayStatus === 'released') return UI.tag('Đã ra lệnh', 'green'); if (x.dayStatus === 'partial') return UI.tag('Ra lệnh một phần', 'orange');
      if (x.dayStatus === 'draft' || x.dayStatus === 'approved') return UI.tag(x.dayStatusName || 'Chưa ra lệnh', TAG[x.dayStatus] || 'gray'); return x.lockedMeals ? UI.tag(x.dayStatusName || 'Chưa có kế hoạch', 'orange') : UI.tag('Chờ chốt', 'gray'); };
    const note = x => x.dayStatus === 'partial' || (x.dishCount && x.dayStatus === 'released') ? `${U.num(x.dishReleased || 0)} / ${U.num(x.dishCount)} món đã ra lệnh` : !x.lockedMeals && x.openMeals ? `Chốt đơn ${esc(d.lockAt)} ngày ${dd(U.addDays(U.day(x.date), -1))} → tự ra lệnh` : '';
    const total = x => U.sum(x.listShift || [], 'meals') || x.lockedMeals + x.openMeals;
    body.innerHTML = `<div class="toolbar dl-tool pl-tool">${weekNav(d)}<span class="grow"></span><span class="dl-res">${U.num(shifts.length)} ca × ${U.num(days.length)} ngày</span></div>
      <div class="table-wrap"><table class="pl-grid"><thead><tr><th class="l">Ca</th>${days.map(x => `<th class="${U.day(x.date) === today ? 'today' : ''}">${x.planId ? `<a href="${planHref(x.planId)}" title="Mở Bảng sản xuất ngày"><b>${dow(x.date)} ${dd(x.date)}</b></a>` : `<b>${dow(x.date)} ${dd(x.date)}</b>`}${U.day(x.date) === today ? '<div class="small">hôm nay</div>' : ''}</th>`).join('')}</tr></thead><tbody>
      <tr class="hd"><td class="l"><b>Trạng thái</b></td>${days.map(x => `<td>${stTag(x)}${note(x) ? `<span class="small muted">${note(x)}</span>` : ''}</td>`).join('')}</tr>
      ${shifts.map(s => `<tr><td class="l"><b>${esc(s.shiftName || s.shiftCode || '')}</b></td>${days.map(x => cell(x, s)).join('')}</tr>`).join('') || `<tr><td class="l muted">Chưa có ca</td>${days.map(() => '<td class="cel-g">–</td>').join('')}</tr>`}
      <tr class="hd"><td class="l"><b>Tổng suất</b></td>${days.map(x => `<td><b>${total(x) ? U.num(total(x)) : '<span class="muted">–</span>'}</b></td>`).join('')}</tr></tbody></table></div>
      <div class="pl-leg"><span><span class="pl-sw r"></span>Đã ra lệnh (số suất đã chốt)</span><span><span class="pl-sw p"></span>Ra lệnh một phần</span><span><span class="pl-sw g"></span>Số dự kiến – đơn chưa tới giờ chốt (bình thường, không phải việc cần làm)</span><span>Bấm ngày → Bảng sản xuất ngày</span></div>`;
    wireWeek(el, body);
    foot(el, '');
  }

  // ---------------------------------------------------------------- tab Danh sách kế hoạch
  function listTab(el, body) {
    body.innerHTML = '<div class="muted small" style="padding:16px">Đang tải…</div>';
    Promise.all(['ProductionPlan', 'ProductionPlanLine', 'ProductionOrder'].map(t => Store.ensure(t))).then(() => {
      if (!body.isConnected || pd.tab !== 'list') return;
      const lines = U.group(Store.rows('ProductionPlanLine').filter(l => Number(l.PlannedQuantity) > 0), 'ProductionPlanId');
      const orders = U.group(Store.rows('ProductionOrder').filter(o => o.Status !== 'Cancelled'), 'ProductionPlanId');
      const rows = Store.rows('ProductionPlan').map(r => {
        const ls = lines[r.Id] || [], os = orders[r.Id] || [], dishes = new Set(ls.map(l => l.DishId)), rel = new Set(os.map(o => o.DishId));
        return Object.assign({}, r, { _dish: dishes.size, _rel: [...dishes].filter(x => rel.has(x)).length, _meals: U.sum(ls, 'PlannedQuantity'), _orders: os.length });
      }).sort((a, b) => String(U.day(b.ProductionDate)).localeCompare(String(U.day(a.ProductionDate))));
      const st = r => r.Status === 'Released' ? ['Đã ra lệnh', 'green'] : r.Status === 'Completed' ? ['Hoàn thành', 'green'] : r.Status === 'Approved' && r._orders ? [`Ra lệnh một phần (${r._rel}/${r._dish} món)`, 'orange']
        : r.Status === 'Approved' ? ['Đã duyệt', 'blue'] : r.Status === 'Draft' ? ['Nháp', 'gray'] : [UI.statusVi('ProductionPlan', 'Status', r.Status) || r.Status || '', 'gray'];
      UI.table(body, {
        rows, navKey: ID,
        onRow: id => APP.go('prod-plan-detail?id=' + encodeURIComponent(id)),
        cols: [
          { k: 'PlanNumber', label: 'Kế hoạch', render: r => `<b>${esc(r.PlanNumber || '')}</b>` },
          { k: 'ProductionDate', label: 'Ngày SX', render: r => `${dow(r.ProductionDate)} ${esc(U.date(r.ProductionDate))}`, sortv: r => U.day(r.ProductionDate) },
          { k: '_dish', label: 'Món', num: true, render: r => U.num(r._dish) },
          { k: '_meals', label: 'Suất', num: true, render: r => U.num(r._meals) },
          { k: '_orders', label: 'Lệnh SX', num: true, render: r => U.num(r._orders) },
          { k: 'Status', label: 'Trạng thái', render: r => { const s = st(r); return UI.tag(s[0], s[1]); }, text: r => st(r)[0] },
        ],
        list2: { item: 'kế hoạch', unit: 'kế hoạch', placeholder: 'Tìm số kế hoạch, ngày…', filters: [{ k: 'st', label: 'Trạng thái', get: r => st(r)[0].replace(/ \(.*\)$/, '') }],
          searchText: r => U.date(r.ProductionDate) },
      });
      foot(el, 'Bấm dòng → Bảng sản xuất ngày (món × ca, mẻ, giữ chỗ, phiếu xuất).');
    });
  }

  // ---------------------------------------------------------------- tab Nhật ký tự động (autoRun của 14 ngày: 7 ngày trước + kỳ đang xem)
  function logTab(el, body) {
    const draw2 = rows => {
      UI.table(body, {
        rows, navKey: ID + '-log',
        onRow: id => { const r = rows.find(z => z.Id === id); if (r && r.planId) APP.go('prod-plan-detail?id=' + encodeURIComponent(r.planId)); },
        cols: [
          { k: 'date', label: 'Ngày SX', render: x => `${dow(x.date)} ${esc(U.date(x.date))}`, sortv: x => U.day(x.date) },
          { k: 'planNumber', label: 'Kế hoạch', render: x => `<b>${esc(x.planNumber || '')}</b>` },
          { k: 'autoRun', label: 'Hệ thống đã làm', render: x => `<span style="white-space:normal">${esc(x.autoRun || '')}</span>` },
        ],
        list2: { item: 'dòng', unit: 'dòng', placeholder: 'Tìm ngày, kế hoạch…', pre: weekNav(pd.data) },
        after: root => wireWeek(el, root),
      });
    };
    if (pd.log) { draw2(pd.log); foot(el, ''); return; }
    body.innerHTML = '<div class="muted small" style="padding:16px">Đang tải…</div>';
    const from = U.addDays(pd.from || U.day(pd.data.today), -7);
    Store.query('ProductionPlan/GetDays', { From: from, To: U.addDays(from, 13) }).then(r => {
      if (!body.isConnected || pd.tab !== 'log') return;
      pd.log = ((r.ok && r.data && r.data.listDay) || []).filter(x => x.autoRun).reverse().map((x, i) => Object.assign({ Id: 'l' + i }, x));
      draw2(pd.log); foot(el, '');
    });
  }

  // ---------------------------------------------------------------- thao tác
  function publish(el, t) {
    UI.confirm(`Phát hành kế hoạch <b>${esc(t.planNumber || '')}</b> ngày ${dd(t.date)}? Hệ thống duyệt và ra lệnh phần làm được – món thiếu công thức khóa chờ riêng, thiếu nguyên liệu vẫn ra lệnh kèm cảnh báo.`, () =>
      Store.act('ProductionPlan/Publish', { form: { Id: t.planId }, tables: TABLES }).then(r => {
        if (!r.ok) return;
        const m = r.data || {};
        UI.toast(esc((r.res && r.res.responseMessage) || 'Đã phát hành'), m.status === 'RELEASED' ? 'ok' : 'warn');
        load(el);
      }), { ok: 'Phát hành' });
  }
  function recalc(el, x) {
    UI.confirm(`${x.planId ? 'Tính lại kế hoạch <b>' + esc(x.planNumber || '') + '</b>' : 'Lập kế hoạch'} ngày ${dd(x.date)} theo đơn đã chốt?`, () =>
      Store.act('ProductionPlan/Recalculate', { form: { ProductionDate: U.day(x.date) }, tables: TABLES }).then(r => {
        if (!r.ok) return; const m = r.data || {};
        UI.toast(esc(m.message || (r.res && r.res.responseMessage) || 'Đã lập kế hoạch'), m.status === 'RELEASED' ? 'ok' : 'warn');
        load(el);
      }), { ok: x.planId ? 'Tính lại' : 'Lập' });
  }
  function shortage(t) {
    UI.modal({ title: `Nguyên liệu thiếu · ${esc(t.planNumber || '')} · ${dd(t.date)}`, size: 'lg', body: '<div class="muted small">Đang kiểm nguyên liệu…</div>', foot: '<button class="btn" data-close>Đóng</button><a class="btn" href="#/crm-order?date=' + esc(String(t.date || '').slice(0, 10)) + '&tab=nl">Mở nguyên liệu cần mua</a>', // MH-1.6: kế hoạch mua → tab Nguyên liệu
      onMount: m => Store.query('ProductionPlan/GetShortage', { id: t.planId }).then(r => {
        const box = m.querySelector('.modal-body'); if (!box) return;
        if (!r.ok) { box.innerHTML = `<div class="muted small">${esc((r.res && r.res.responseMessage) || 'Không kiểm được nguyên liệu')}</div>`; return; }
        const s = r.data || {}, lines = s.listLine || [], warn = s.listWarning || [];
        box.innerHTML = '<div class="small muted mb">Lệnh sản xuất vẫn chạy – Mua hàng / Kho đã có thẻ việc bổ sung.</div>' + (lines.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Nguyên liệu</th><th class="num">Cần</th><th class="num">Giữ được</th><th class="num">Thiếu</th><th>Đang về</th></tr></thead><tbody>${lines.map(l => `<tr><td>${esc(l.ingredientName || '')}</td><td class="num">${U.num(l.required, 3)} ${esc(l.unitName || '')}</td><td class="num">${U.num(l.reserved, 3)}</td><td class="num"><b class="bad">${U.num(l.short, 3)}</b></td><td>${(l.listIncoming || []).length ? l.listIncoming.map(p => `${esc(p.purchaseOrderNumber || '')} · ${U.num(p.quantity, 3)} ${esc(p.unitName || '')}${p.expectedDate ? ' · ' + esc(U.dt(p.expectedDate)) : ''}`).join('<br>') : '<span class="muted">Chưa có đơn mua</span>'}</td></tr>`).join('')}</tbody></table></div>`
          : '<div class="notice ok">Đã đủ nguyên liệu.</div>') + (warn.length ? `<div class="small muted mt">${warn.map(esc).join('<br>')}</div>` : '');
      }) });
  }

  // ---------------------------------------------------------------- khung
  function draw(el, f) {
    const d = pd.data; if (!d) return;
    (d.listDay || []).forEach((x, i) => { x._i = i; });
    head(el, d);
    const tabs = [['todo', 'Cần xử lý', (d.listTodo || []).length, true], ['days', '7 ngày tới', (d.listDay || []).length], ['list', 'Danh sách kế hoạch', null], ['log', 'Nhật ký tự động', pd.log ? pd.log.length : null]];
    const te = el.querySelector('#plTabs');
    te.innerHTML = tabs.map(([k, l, n, w]) => `<button type="button" class="tab ${pd.tab === k ? 'active' : ''}" data-dltab="${k}">${l}${n == null ? '' : `<span class="dl-c ${w && n ? 'w' : ''}">${U.num(n)}</span>`}</button>`).join('');
    te.querySelectorAll('[data-dltab]').forEach(b => b.onclick = () => { pd.tab = b.dataset.dltab; draw(el, f); });
    const body = el.querySelector('#plBody');
    if (pd.tab === 'days') daysTab(el, body, d);
    else if (pd.tab === 'list') listTab(el, body);
    else if (pd.tab === 'log') logTab(el, body);
    else todoTab(el, body, d);
  }

  APP.register(ID, (el, f, p) => {
    if (!Store.isLive) return APP.prodPlanList(el, f);
    css();
    if (p && p.tab && ['todo', 'days', 'list', 'log'].includes(p.tab)) pd.tab = p.tab;
    if (p && /^\d{4}-\d{2}-\d{2}$/.test(p.from || p.date || '')) { const from = p.from || p.date; if (from !== pd.from) { pd.from = from; pd.data = null; } }
    el.innerHTML = APP.header(f, '', { noNote: true, noSub: true })
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" id="plTabs"></div><div id="plBody"><div class="muted small" style="padding:16px">Đang tải kế hoạch…</div></div></div><div class="small muted mt" id="plFoot"></div>';
    if (pd.data && pd.from) draw(el, f);
    load(el, f);
  });
})();

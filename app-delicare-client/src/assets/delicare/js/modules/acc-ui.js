/* ACC-UI-1 (D-204 – mockup docs/frontend-handoff/assets/ke-toan-3-man bản 2): Kế toán 3 màn một khuôn –
 *   Chứng từ kế toán (#/acc-voucher) · Bảng kê thanh toán (#/crm-billing) · Chốt sổ tháng (#/acc-period, 4 tab – Đối chiếu AMIS là tab, D-201).
 * Khuôn chung: đầu màn 1 nút chính theo bước + ⋯ (respHead, D-172) · kỳ ‹ Tháng › dùng chung 3 màn (APP.accMonth) · dải tiến độ một hàng có hạn chốt sổ ·
 * tab theo bước việc trong khung (mỗi bản ghi đúng một tab) · trang chi tiết ‹ n / N › · việc của bộ phận khác có "Giao việc" (WorkTask – APP.workTaskAssign, HOME-1).
 * Vai chỉ xem (CEO / COO / Trợ lý / NV kinh doanh ở Bảng kê): không ô chọn, không nút làm. Khóa kỳ chỉ người có quyền Sửa Chốt sổ tháng (Kế toán trưởng – ma trận ROLE-2).
 * API: AccountingVoucher/GetMonth(page…) · GetBatches · ExportExcel · MarkCreated; BillingStatement/GetMonthOverview · MarkSent · ConfirmCustomers · DisputeCustomer ·
 * GetStatement · GetExportHistory · Export / Print(Batch); AccountingPeriod/GetOverview · Lock · RequestUnlock; AmisRecon/GetMonth · SaveFigures · Template · ImportExcel.
 * Tải SAU acc.js, sales.js, menu6.js, catalog-home.js (đăng ký lại 3 màn; chế độ DEMO giữ màn cũ). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || {};
  const OLD = { 'acc-voucher': APP.SCREENS['acc-voucher'], 'crm-billing': APP.SCREENS['crm-billing'], 'acc-period': APP.SCREENS['acc-period'] };
  const NOT_YET = 'Tính năng chưa được nâng cấp. Vui lòng liên hệ quản trị viên.';

  // ---------- kỳ dùng chung 3 màn ----------
  const ym = d => d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0');
  const shift = (m, n) => { const [y, mo] = m.split('-').map(Number); return ym(new Date(y, mo - 1 + n, 1)); };
  const label = m => `Tháng ${m.slice(5)}/${m.slice(0, 4)}`;
  // Mặc định: nửa đầu tháng đang làm sổ tháng trước (hạn chốt sổ ngày 10) → tháng trước; từ ngày 16 → tháng này.
  const defMonth = () => { const d = new Date((Store.ctx.date || U.day(new Date().toISOString())) + 'T00:00'); if (d.getDate() <= 15) d.setDate(0); return ym(d); };
  const month = p => {
    if (p && /^\d{4}-\d{2}/.test(p.month || '')) APP.accMonth = String(p.month).slice(0, 7);
    if (!APP.accMonth) APP.accMonth = defMonth();
    return APP.accMonth;
  };
  const perHtml = m => `<div class="acx-per" role="group" aria-label="Kỳ"><button type="button" class="acx-pb" data-per="-1" aria-label="Tháng trước">‹</button><span>${label(m)}</span><button type="button" class="acx-pb" data-per="1" aria-label="Tháng sau">›</button></div>`;
  const bindPer = (el, after) => el.querySelectorAll('[data-per]').forEach(b => b.onclick = () => { APP.accMonth = shift(APP.accMonth, +b.dataset.per); after(); });
  const dueTag = (due, locked) => {
    if (locked) return UI.tag('đã khóa', 'green');
    if (!due) return '';
    const left = Math.round((new Date(U.day(due) + 'T00:00') - new Date((Store.ctx.date || U.day(new Date().toISOString())) + 'T00:00')) / 864e5);
    return left < 0 ? UI.tag('quá hạn', 'red') : UI.tag(left === 0 ? 'hôm nay' : `còn ${left} ngày`, left <= 3 ? 'orange' : '');
  };
  const prog = (items, bars, right) => `<div class="card panel acx-prog"><div class="acx-steps">${items.join('')}${right ? `<span class="acx-right">${right}</span>` : ''}</div>`
    + `<div class="acx-bar" aria-hidden="true">${bars.filter(b => b[0] > 0).map(([w, c]) => `<i style="width:${Math.max(0.5, Math.min(100, w)).toFixed(2)}%;background:${c}"></i>`).join('')}</div></div>`;
  const step = (dot, text) => `<span class="acx-s">${dot ? `<i class="acx-dot" style="background:${dot}"></i>` : ''}<span>${text}</span></span>`;
  const short = v => { v = Number(v) || 0; const a = Math.abs(v); return a >= 1e9 ? U.num(Math.round(v / 1e7) / 100) + ' tỷ' : a >= 1e6 ? U.num(Math.round(v / 1e5) / 10) + ' tr' : U.num(v, 0); };
  const money = v => (v === null || v === undefined ? '–' : U.num(v, 0));
  const tabsHtml = (tabs, cur, attr) => `<div class="tabs dl-tabs" role="tablist">${tabs.map(([k, l, n, warn]) => `<button type="button" class="tab ${cur === k ? 'active' : ''}" data-${attr}="${k}" role="tab" aria-selected="${cur === k}">${esc(l)}<span class="dl-c ${warn && n ? 'w' : ''}">${n === null || n === undefined ? '' : U.num(n)}</span></button>`).join('')}</div>`;
  const pager = (page, size, total, unit) => {
    const pages = Math.max(1, Math.ceil(total / size)), from = total ? (page - 1) * size + 1 : 0, to = Math.min(page * size, total);
    const cnt = `<span class="dl-cnt"><b>${U.num(from)}–${U.num(to)}</b> / ${U.num(total)} ${esc(unit)}</span>`;
    if (total <= 10) return `<div class="pager dl-pager">${cnt}</div>`;
    const nums = Array.from({ length: pages }, (_, i) => i + 1).filter(p => p === 1 || p === pages || Math.abs(p - page) <= 1)
      .map((p, i, a) => (i && p - a[i - 1] > 1 ? '<span>…</span>' : '') + `<button type="button" data-pg="${p}" class="${p === page ? 'active' : ''}">${p}</button>`).join('');
    return `<div class="pager dl-pager"><span class="dl-left">${cnt}<span class="dl-sep">·</span><select class="select" data-size aria-label="Số dòng mỗi trang">${[20, 50, 100].map(s => `<option ${s === size ? 'selected' : ''}>${s}</option>`).join('')}</select> dòng/trang</span>`
      + `<span class="pages"><button type="button" data-pg="${page - 1}" ${page <= 1 ? 'disabled' : ''} aria-label="Trang trước">‹</button>${nums}<button type="button" data-pg="${page + 1}" ${page >= pages ? 'disabled' : ''} aria-label="Trang sau">›</button></span></div>`;
  };
  const canAssign = () => typeof APP.workTaskAssign === 'function' && Store.perm('wf-task').add === true;
  const assign = (pre, after) => APP.workTaskAssign(after || (() => {}), pre);
  const msg = (r, fb) => esc((r && r.res && r.res.responseMessage) || fb);
  const gone = (el, id) => !el.isConnected || APP.current !== id;
  const kv = rows => `<div class="acx-kv">${rows.filter(Boolean).map(([k, v]) => `<div>${esc(k)}</div><div>${v}</div>`).join('')}</div>`;

  /* ======================= CHỨNG TỪ KẾ TOÁN ======================= */
  const VTAB = [['need', 'Cần xử lý'], ['ready', 'Sẵn sàng gửi'], ['waiting', 'Chờ lập trên AMIS'], ['created', 'Đã lập'], ['all', 'Tất cả']];
  const VTYPE = [['SALE', 'Bán hàng (tháng)'], ['PURCHASE', 'Nhập mua'], ['PURCHASE_RETURN', 'Trả lại hàng mua'], ['ISSUE', 'Xuất NVL'], ['PACKAGING', 'Xuất bao bì'], ['FG_IN', 'Nhập kho thành phẩm'], ['FG_OUT', 'Xuất thành phẩm khác'], ['STOCK_OTHER', 'Kho khác']];
  const VCOLOR = { READY: 'green', PENDING_SOURCE: 'orange', WAITING_AMIS: 'blue', CREATED_ON_AMIS: '', ERROR: 'red', CHANGED: 'orange' };
  const OLD_TAB = { sale: 'all', purchase: 'all', stock: 'all', timesheet: 'all' };
  const vs = { tab: 'need', page: 1, size: 20, q: '', type: '', week: '', cause: '', sel: new Set(), data: null, detail: null, key: '' };
  const weeks = m => { const last = new Date(+m.slice(0, 4), +m.slice(5), 0).getDate(); return [[1, 7], [8, 14], [15, 21], [22, 28], [29, last]].filter(([a]) => a <= last).map(([a, b]) => [`${a}-${Math.min(b, last)}`, `${String(a).padStart(2, '0')}–${String(Math.min(b, last)).padStart(2, '0')}/${m.slice(5)}`]); };
  const vQuery = (m, extra) => {
    const q = { month: m, tab: vs.tab, page: vs.page, size: vs.size };
    if (vs.q) q.q = vs.q;
    if (vs.type) q.types = vs.type;
    if (vs.tab === 'need' && vs.cause) q.cause = vs.cause;
    if (vs.week) { const [a, b] = vs.week.split('-'); q.from = `${m}-${a.padStart(2, '0')}`; q.to = `${m}-${b.padStart(2, '0')}`; }
    return Object.assign(q, extra || {});
  };

  function vMarkDialog(m, d, after) {
    Store.query('AccountingVoucher/GetBatches', { month: m }).then(x => {
      const bs = ((x.ok && x.list) || []).filter(b => b.action === 'Exported' && b.waitingCount > 0);
      const opts = bs.map((b, i) => `<label class="acx-opt"><input type="radio" name="avMk" value="b${i}" ${i ? '' : 'checked'}> Lượt tải ${esc(U.dt(b.at))} – còn <b>${U.num(b.waitingCount)}</b> / ${U.num(b.count)} chứng từ chờ lập${b.byName ? ' · ' + esc(b.byName) : ''}</label>`).join('')
        + (vs.sel.size ? `<label class="acx-opt"><input type="radio" name="avMk" value="sel" ${bs.length ? '' : 'checked'}> Chỉ ${U.num(vs.sel.size)} chứng từ đang chọn</label>` : '');
      UI.modal({ title: 'Đánh dấu đã lập trên AMIS', size: 'sm',
        body: `<p class="small" style="margin-top:0">Chỉ đánh dấu khi đã nhập tệp vào AMIS thành công. Chọn lượt tải:</p>${opts || '<div class="muted small">Không còn lượt tải nào chờ lập.</div>'}`,
        foot: `<button class="btn" data-close>Hủy</button>${opts ? '<button class="btn primary" id="avMkOk">Đánh dấu</button>' : ''}`,
        onMount: (box, close) => { const ok = box.querySelector('#avMkOk'); if (ok) ok.onclick = () => {
          const v = (box.querySelector('[name=avMk]:checked') || {}).value; if (!v) return;
          const json = v === 'sel' ? { month: m, listKey: [...vs.sel] } : { month: m, batchAt: bs[+v.slice(1)].at };
          Store.act('AccountingVoucher/MarkCreated', { json }).then(r => { if (r.ok) { close(); UI.toast(msg(r, 'Đã đánh dấu'), 'ok'); vs.sel.clear(); after(); } });
        }; } });
    });
  }
  function vHistory(m) {
    Store.query('AccountingVoucher/GetBatches', { month: m }).then(x => {
      const bs = (x.ok && x.list) || [];
      UI.modal({ title: 'Lịch sử tải / gửi AMIS – ' + label(m).toLowerCase(),
        body: bs.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Lúc</th><th>Việc</th><th class="num">Chứng từ</th><th>Loại</th><th>Người</th></tr></thead><tbody>${bs.map(b => `<tr><td>${esc(U.dt(b.at))}</td><td>${esc(b.actionName)}</td><td class="num">${U.num(b.count)}</td><td class="small">${esc(b.typeSummary || '')}</td><td>${esc(b.byName || 'Hệ thống')}</td></tr>`).join('')}</tbody></table></div>` : '<div class="muted small">Chưa có lần tải / đánh dấu nào trong kỳ.</div>' });
    });
  }
  function vExport(m, keys, after) {
    if (!keys.length) return UI.toast('Chưa chọn chứng từ nào', 'warn');
    return Store.download('AccountingVoucher/ExportExcel', null, { month: m, listKey: keys }).then(r => { if (r.ok) { UI.toast(`Đã tải ${U.num(keys.length)} chứng từ – chuyển sang Chờ lập trên AMIS`, 'ok'); vs.sel.clear(); after(); } });
  }

  function vCauses(d, m, canDo, rerender) {
    const L = d.listCause || [];
    if (!L.length) return '<div class="empty acx-empty">Không còn chứng từ cần xử lý trong kỳ.</div>';
    const big = L.find(c => c.count >= 100 && c.count * 2 >= (d.stepCount || {}).need);
    let h = big ? `<div class="notice warn acx-note">${I('alert')}<div><b>Một nguyên nhân chặn ${U.num(big.count)} chứng từ.</b> Sửa một chỗ, cả nhóm tự hết lỗi.</div></div>` : '';
    h += '<div class="acx-chead"><div>Nguyên nhân</div><div class="num">Chứng từ</div><div class="num">Giá trị</div><div>Ai sửa</div><div></div></div>';
    let sec = null;
    L.forEach((c, i) => {
      const s = c.self ? 'Kế toán tự xử lý' : 'Chờ bộ phận khác';
      if (s !== sec) { sec = s; h += `<div class="acx-sect">${s}</div>`; }
      const acts = [];
      if (canDo) {
        if (c.code === 'AMIS_CODE_MISSING' && Store.perm('acc-amis-code').exp !== false) acts.push(`<button type="button" class="btn sm primary" data-cx="exp">Xuất danh sách mã cần tạo</button>`);
        if (c.link) acts.push(`<a class="btn sm ${acts.length ? '' : 'primary'}" href="${esc(c.link)}">${esc(c.linkLabel || 'Mở')} ›</a>`);
        if (!c.link) acts.push(`<button type="button" class="btn sm primary" data-cz="${i}">Xem ${U.num(c.count)} chứng từ</button>`);
        if (!c.self && canAssign()) acts.push(`<button type="button" class="btn sm" data-ca="${i}">Giao việc</button>`);
      }
      h += `<div class="acx-cause"><div><div class="acx-ct">${esc(c.name)}</div><div class="small muted">${esc(c.detail || '')}</div></div>`
        + `<div class="num"><button type="button" class="lk" data-cz="${i}" title="Xem các chứng từ của nguyên nhân này"><b>${U.num(c.count)}</b></button></div><div class="num">${c.amount ? short(c.amount) : '–'}</div>`
        + `<div class="small">${esc(c.owner || '')}</div><div class="acx-acts">${acts.join('') || '<span class="small muted">chỉ xem</span>'}</div></div>`;
    });
    return h;
  }

  function vTable(d, canDo) {
    const list = d.listVoucher || [], sel = canDo && ['ready', 'waiting'].includes(vs.tab);
    const cell = v => (v.amount !== null && v.amount !== undefined ? money(v.amount) : v.quantity ? U.num(v.quantity) + ' suất' : '–');
    return `<div class="table-wrap"><table class="table dc-table dt acx-vt"><thead><tr>${sel ? `<th class="dl-ck"><input type="checkbox" data-vall aria-label="Chọn cả trang" ${list.length && list.every(v => vs.sel.has(v.key)) ? 'checked' : ''}></th>` : ''}<th>Số chứng từ</th><th>Loại · nguồn</th><th>Ngày</th><th>Đối tượng</th><th class="num">Giá trị (chưa VAT)</th><th>Trạng thái</th><th>Ghi chú</th></tr></thead><tbody>`
      + (list.length ? list.map((v, i) => `<tr class="clickable ${vs.sel.has(v.key) ? 'dl-on' : ''}" data-vo="${i}">${sel ? `<td class="dl-ck"><input type="checkbox" data-vs="${i}" ${vs.sel.has(v.key) ? 'checked' : ''} aria-label="Chọn"></td>` : ''}`
        + `<td><b class="nw">${esc(v.number)}</b></td><td><div>${esc(v.typeName)}<div class="small muted">${esc(v.source || '')}</div></div></td><td class="nw">${esc(U.date(v.date))}</td>`
        + `<td>${esc([v.objectCode, v.objectName].filter(Boolean).join(' · '))}</td><td class="num">${cell(v)}</td><td>${UI.tag(v.statusName, VCOLOR[v.status] || '')}</td><td class="small">${esc(v.note || '')}</td></tr>`).join('')
        : `<tr><td colspan="${sel ? 8 : 7}" class="empty">${vs.q || vs.type || vs.week ? 'Không có chứng từ khớp tìm kiếm / bộ lọc. <button type="button" class="lk" data-vclr>Xóa tìm kiếm và bộ lọc</button>' : (d.stepCount || {}).need && vs.tab !== 'need' && vs.tab !== 'all' && !(d.stepCount || {})[vs.tab] ? 'Chưa có chứng từ ở bước này – xử lý tab Cần xử lý trước.' : 'Không có chứng từ.'}</td></tr>`)
      + '</tbody></table></div>';
  }

  function vDetail(el, f, m, d, idx, back) {
    const total = d.totalRows || 0, local = idx - (vs.page - 1) * vs.size, list = d.listVoucher || [];
    if (local < 0 || local >= list.length) {   // ‹ › qua trang khác của danh sách đang lọc
      vs.page = Math.floor(idx / vs.size) + 1;
      return Store.query('AccountingVoucher/GetMonth', vQuery(m)).then(x => { if (!gone(el, 'acc-voucher') && x.ok && x.data) { vs.data = x.data; vDetail(el, f, m, x.data, idx, back); } });
    }
    const v = list[local], perm = Store.perm('acc-voucher'), canDo = perm.edit !== false;
    vs.detail = idx;
    const missing = v.listMissingCode || [], miss = code => code && missing.some(x => x === code || String(x).endsWith(' ' + code));
    const lines = v.listLine || [];
    el.innerHTML = APP.header(f, `<button type="button" class="btn" data-vback>‹ Danh sách</button>${canDo && perm.exp !== false && ['READY', 'CHANGED', 'WAITING_AMIS'].includes(v.status) && v.source !== 'Nghiệp vụ gốc đã hủy sau khi gửi' ? `<button type="button" class="btn primary" data-vx>${I('export')} Tải Excel AMIS chứng từ này</button>` : ''}`, { noNote: true, noSub: true, title: `${v.typeName} ${v.number}` })
      + `<div class="acx-dh">${UI.tag(v.statusName, VCOLOR[v.status] || '')}<span class="grow"></span><button type="button" class="btn sm" data-vnav="-1" ${idx <= 0 ? 'disabled' : ''} aria-label="Chứng từ trước">‹</button><span class="small">${U.num(idx + 1)} / ${U.num(total)}</span><button type="button" class="btn sm" data-vnav="1" ${idx >= total - 1 ? 'disabled' : ''} aria-label="Chứng từ sau">›</button></div>`
      + (['ERROR', 'PENDING_SOURCE'].includes(v.status) ? `<div class="notice warn">${I('alert')}<div><b>${esc(v.note || v.causeName || '')}</b>${v.owner ? ` · Ai sửa: ${esc(v.owner)}` : ''}${canDo && v.fixLink ? ` – <a href="${esc(v.fixLink)}">${esc(v.fixLabel || 'Đi sửa')} ›</a>` : ''}</div></div>` : '')
      + (v.status === 'CHANGED' ? `<div class="notice warn">${I('alert')}<div><b>Nghiệp vụ gốc đổi sau khi gửi.</b> ${esc(v.note || '')} Kỳ chưa chốt: tải lại và sửa chứng từ trên AMIS; kỳ đã chốt: lập chứng từ điều chỉnh ở kỳ đang mở.</div></div>` : '')
      + `<div class="acx-det"><div class="card panel acx-pad"><div class="panel-title">Thông tin chung</div>${kv([['Ngày', esc(U.date(v.date))], ['Đối tượng', esc([v.objectCode, v.objectName].filter(Boolean).join(' · ') || '–')], ['Nguồn', esc(v.source || '–')], ['Giá trị', `<b>${v.amount !== null && v.amount !== undefined ? U.money(v.amount) : U.num(v.quantity || 0) + ' suất'}</b>`], ['Số dòng', U.num(lines.length)]])}`
      + `<div class="panel-title mt">Lịch sử với AMIS</div><ul class="acx-tl">${v.status === 'CREATED_ON_AMIS' ? '<li>Đã đánh dấu lập trên AMIS</li>' : ''}${v.sentAt ? `<li>${esc(U.dt(v.sentAt))} · Tải Excel (gửi sang AMIS)</li>` : ''}${!v.sentAt && v.status !== 'CREATED_ON_AMIS' ? '<li class="muted">Chưa gửi sang AMIS</li>' : ''}</ul></div>`
      + `<div class="card panel acx-pad"><div class="panel-title">Dòng hàng (đúng cột mẫu AMIS)</div>${lines.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Mã hàng</th><th>Tên</th><th>ĐVT</th><th class="num">Số lượng</th><th class="num">Đơn giá</th><th class="num">Thành tiền</th><th>Đối tượng THCP / lý do</th></tr></thead><tbody>`
        + lines.map(l => `<tr><td class="nw">${esc(l.code || '–')}${miss(l.code) ? ' ' + UI.tag('chưa có trên AMIS', 'red') : ''}</td><td>${esc(l.name || '')}</td><td>${esc(l.unit || '')}</td><td class="num">${U.num(l.quantity)}</td><td class="num">${money(l.unitPrice)}</td><td class="num">${money(l.amount)}</td><td class="small">${esc(l.target || l.note || '')}</td></tr>`).join('')
        + '</tbody></table></div>' : '<div class="muted small">Không có dòng hàng.</div>'}${missing.length ? `<div class="small mt">Chưa có trên AMIS: ${missing.map(x => UI.tag(x, 'red')).join(' ')}</div>` : ''}</div></div>`;
    el.querySelector('[data-vback]').onclick = () => { vs.detail = null; back(); };
    el.querySelectorAll('[data-vnav]').forEach(b => b.onclick = () => vDetail(el, f, m, vs.data, idx + +b.dataset.vnav, back));
    const x = el.querySelector('[data-vx]'); if (x) x.onclick = () => vExport(m, [v.key], () => { vs.detail = null; back(); });
  }

  function voucher(el, f, p) {
    if (!Store.isLive && OLD['acc-voucher']) return OLD['acc-voucher'](el, f, p);
    f = f || FN['acc-voucher'];
    p = p || {};
    const m = month(p);
    if (p.tab) { const t = OLD_TAB[p.tab] || p.tab; if (VTAB.some(([k]) => k === t)) { vs.tab = t; vs.page = 1; vs.cause = ''; } }
    if (p.cause) { vs.tab = 'need'; vs.cause = p.cause; }
    if (vs.key !== m) { vs.key = m; vs.sel.clear(); vs.page = 1; vs.detail = null; }
    const perm = Store.perm('acc-voucher'), canDo = perm.edit !== false || perm.exp !== false;
    const rerender = () => voucher(el, f, {});
    el.innerHTML = APP.header(f, perHtml(m), { noNote: true, noSub: true }) + '<div class="card panel acx-prog"><div class="muted small">Đang tải…</div></div>';
    bindPer(el, () => { vs.sel.clear(); vs.page = 1; vs.cause = ''; rerender(); });
    const t0 = performance.now();
    Store.query('AccountingVoucher/GetMonth', vQuery(m)).then(x => {
      if (gone(el, 'acc-voucher')) return;
      if (!x.ok || !x.data) { el.querySelector('.acx-prog').innerHTML = `<div class="muted small">${esc(x.message || 'Không tải được chứng từ')}</div>`; return; }
      const d = vs.data = x.data, sc = d.stepCount || {}, tot = sc.all || 0;
      APP._accLoadMs = Math.round(performance.now() - t0);
      if (vs.detail !== null && vs.detail !== undefined) return vDetail(el, f, m, d, vs.detail, rerender);
      const pri = perm.exp !== false && sc.ready ? `<button type="button" class="btn primary" data-vpri="exp">${I('export')} Tải Excel AMIS (${U.num(sc.ready)})</button>`
        : perm.edit !== false && sc.waiting ? `<button type="button" class="btn primary" data-vpri="mark">${I('check')} Đánh dấu đã lập (${U.num(sc.waiting)})</button>` : '';
      const more = [
        perm.edit !== false && sc.waiting && !pri.includes('mark') ? `<button type="button" class="btn" data-vm="mark">Đánh dấu đã lập trên AMIS…</button>` : '',
        '<button type="button" class="btn" data-vm="hist">Lịch sử tải / gửi AMIS</button>',
        Store.perm('acc-period').access !== false ? '<button type="button" class="btn" data-vm="period">Chốt sổ tháng ›</button>' : '',
        Store.perm('hr-attendance').access !== false ? '<button type="button" class="btn" data-vm="ts">Bảng công tháng (Chấm công) ›</button>' : '',
        '<button type="button" class="btn" data-vm="api">Gửi qua kết nối AMIS – chưa bật</button>',
      ].join('');
      const tabs = VTAB.map(([k, l]) => [k, l, sc[k] || 0, k === 'need']);
      let body = '';
      if (vs.tab === 'need' && !vs.cause) body = vCauses(d, m, perm.edit !== false || perm.exp !== false, rerender);
      else {
        const tc = d.typeCount || {};
        body = `<div class="toolbar dl-tool"><div class="dl-search">${I('search')}<input class="input" data-vq placeholder="Tìm số chứng từ, khách, NCC, mã…" value="${esc(vs.q)}" aria-label="Tìm kiếm"></div>`
          + `<select class="select" data-vt aria-label="Loại chứng từ"><option value="">Loại chứng từ: Tất cả</option>${VTYPE.filter(([k]) => tc[k] || vs.type === k).map(([k, l]) => `<option value="${k}" ${vs.type === k ? 'selected' : ''}>${esc(l)} (${U.num(tc[k] || 0)})</option>`).join('')}</select>`
          + `<select class="select" data-vw aria-label="Ngày"><option value="">Ngày: Cả tháng</option>${weeks(m).map(([k, l]) => `<option value="${k}" ${vs.week === k ? 'selected' : ''}>${esc(l)}</option>`).join('')}</select>`
          + `<span class="grow"></span><span class="dl-res">${U.num(d.totalRows || 0)} chứng từ</span></div>`
          + (vs.cause ? `<div class="dl-toks"><span class="dl-tok"><b>Nguyên nhân:</b> <span>${esc(((d.listCause || []).find(c => c.code === vs.cause) || {}).name || vs.cause)}</span><button type="button" data-vcz aria-label="Bỏ lọc">✕</button></span></div>` : '')
          + (vs.tab === 'waiting' ? '<div data-vbatch></div>' : '')
          + vTable(d, canDo) + pager(d.page || 1, d.size || vs.size, d.totalRows || 0, 'chứng từ')
          + (canDo && ['ready', 'waiting'].includes(vs.tab) ? '<div class="acx-selbar" data-vbar></div>' : '');
      }
      el.innerHTML = APP.header(f, perHtml(m) + pri + more, { noNote: true, noSub: true })
        + prog([step('', `<b>${U.num(sc.created || 0)}</b>/${U.num(tot)} đã lập trên AMIS`), step('#C54C40', `Cần xử lý <b>${U.num(sc.need || 0)}</b>`), step('#5F8A31', `Sẵn sàng <b>${U.num(sc.ready || 0)}</b>`), step('#4C7FAE', `Chờ lập <b>${U.num(sc.waiting || 0)}</b>`), step('', `<span class="muted">Bán ${short(d.saleAmount)} · Xuất NVL ${short(d.issueAmount)}</span>`)],
          tot ? [[(sc.created || 0) / tot * 100, '#9AA98A'], [(sc.waiting || 0) / tot * 100, '#4C7FAE'], [(sc.ready || 0) / tot * 100, '#5F8A31'], [(sc.need || 0) / tot * 100, '#C54C40']] : [],
          `Hạn chốt sổ <b>${esc(U.date(d.dueDate))}</b> ${dueTag(d.dueDate, d.periodLocked)}`)
        + `<div class="card panel dl-card dl-in acx-card">${tabsHtml(tabs, vs.tab, 'vtab')}${body}</div>`;
      bindPer(el, () => { vs.sel.clear(); vs.page = 1; vs.cause = ''; rerender(); });
      el.querySelectorAll('[data-vtab]').forEach(b => b.onclick = () => { vs.tab = b.dataset.vtab; vs.page = 1; vs.cause = ''; vs.sel.clear(); history.replaceState(null, '', APP.href('acc-voucher?tab=' + vs.tab)); rerender(); });
      const priB = el.querySelector('[data-vpri]');
      if (priB) priB.onclick = () => priB.dataset.vpri === 'mark' ? vMarkDialog(m, d, rerender)
        : Store.query('AccountingVoucher/GetMonth', { month: m, tab: 'ready', page: 1, size: 1 }).then(z => vExport(m, (z.ok && z.data && z.data.listReadyKey) || [], rerender));
      el.querySelectorAll('[data-vm]').forEach(b => b.onclick = () => {
        const a = b.dataset.vm;
        if (a === 'mark') vMarkDialog(m, d, rerender); else if (a === 'hist') vHistory(m);
        else if (a === 'period') APP.go('acc-period?month=' + m); else if (a === 'ts') APP.go('hr-attendance?tab=grid');
        else UI.toast(NOT_YET, 'warn');
      });
      // Cần xử lý: bấm số / "Xem n chứng từ" → danh sách chứng từ của nguyên nhân; Xuất mã cần tạo; Giao việc.
      el.querySelectorAll('[data-cz]').forEach(b => b.onclick = () => { vs.cause = d.listCause[+b.dataset.cz].code; vs.page = 1; rerender(); });
      el.querySelectorAll('[data-cx]').forEach(b => b.onclick = () => Store.download('AmisCatalog/ExportMissing'));
      el.querySelectorAll('[data-ca]').forEach(b => b.onclick = () => { const c = d.listCause[+b.dataset.ca];
        assign({ title: `${c.name} – ${label(m).toLowerCase()} (${U.num(c.count)} chứng từ)`, description: `${c.detail || ''}\nKế toán cần xử lý trước hạn chốt sổ ${U.date(d.dueDate)}. Mở: ${c.link || '#/acc-voucher'}`, severity: 'WARN', sourceKey: `ACC-CAUSE:${m}:${c.code}`, sourceRoute: c.link || '' }, rerender); });
      const czx = el.querySelector('[data-vcz]'); if (czx) czx.onclick = () => { vs.cause = ''; rerender(); };
      // tìm / lọc / trang
      const q = el.querySelector('[data-vq]');
      if (q) { let tm; q.oninput = () => { clearTimeout(tm); tm = setTimeout(() => { vs.q = q.value.trim(); vs.page = 1; voucher(el, f, {}); setTimeout(() => { const n = el.querySelector('[data-vq]'); if (n) { n.focus(); n.setSelectionRange(n.value.length, n.value.length); } }, 0); }, 350); }; }
      const vt = el.querySelector('[data-vt]'); if (vt) vt.onchange = () => { vs.type = vt.value; vs.page = 1; rerender(); };
      const vw = el.querySelector('[data-vw]'); if (vw) vw.onchange = () => { vs.week = vw.value; vs.page = 1; rerender(); };
      const clr = el.querySelector('[data-vclr]'); if (clr) clr.onclick = () => { vs.q = ''; vs.type = ''; vs.week = ''; vs.page = 1; rerender(); };
      el.querySelectorAll('[data-pg]').forEach(b => b.onclick = () => { vs.page = +b.dataset.pg; rerender(); });
      const sz = el.querySelector('[data-size]'); if (sz) sz.onchange = () => { vs.size = +sz.value; vs.page = 1; rerender(); };
      const list = d.listVoucher || [];
      el.querySelectorAll('[data-vo]').forEach(tr => tr.onclick = e => { if (e.target.closest('input, a, button, label')) return; vDetail(el, f, m, d, (vs.page - 1) * vs.size + +tr.dataset.vo, rerender); });
      // chọn nhiều + thanh chân dính
      const bar = el.querySelector('[data-vbar]');
      const paint = () => {
        if (!bar) return;
        const picked = list.filter(v => vs.sel.has(v.key)), sum = picked.reduce((s, v) => s + (v.amount || 0), 0), dis = vs.sel.size ? '' : 'disabled';
        const readyAll = (d.listReadyKey || []).length;
        bar.innerHTML = `<span class="small">Đã chọn <b>${U.num(vs.sel.size)}</b> chứng từ${picked.length ? ' · ' + U.money(sum) : ''}</span><span class="acx-sb">`
          + (vs.tab === 'ready' ? `${readyAll > list.length && vs.sel.size < readyAll ? `<button type="button" class="btn" data-vall2>Chọn cả ${U.num(readyAll)} sẵn sàng</button>` : ''}${perm.exp !== false ? `<button type="button" class="btn primary" data-vexp ${dis}>${I('export')} Tải Excel AMIS</button>` : ''}`
            : perm.edit !== false ? `<button type="button" class="btn primary" data-vmk ${dis}>${I('check')} Đánh dấu đã lập</button>` : '')
          + (vs.sel.size ? '<button type="button" class="btn" data-vclr2>Bỏ chọn</button>' : '') + '</span>';
        const a2 = bar.querySelector('[data-vall2]'); if (a2) a2.onclick = () => { (d.listReadyKey || []).forEach(k => vs.sel.add(k)); rerender(); };
        const ex = bar.querySelector('[data-vexp]'); if (ex) ex.onclick = () => vExport(m, [...vs.sel], rerender);
        const mk = bar.querySelector('[data-vmk]'); if (mk) mk.onclick = () => Store.act('AccountingVoucher/MarkCreated', { json: { month: m, listKey: [...vs.sel] } }).then(r => { if (r.ok) { UI.toast(msg(r, 'Đã đánh dấu'), 'ok'); vs.sel.clear(); rerender(); } });
        const c2 = bar.querySelector('[data-vclr2]'); if (c2) c2.onclick = () => { vs.sel.clear(); rerender(); };
      };
      paint();
      el.querySelectorAll('[data-vs]').forEach(cb => cb.onchange = () => { const k = list[+cb.dataset.vs].key; cb.checked ? vs.sel.add(k) : vs.sel.delete(k); cb.closest('tr').classList.toggle('dl-on', cb.checked); paint(); });
      const all = el.querySelector('[data-vall]'); if (all) all.onchange = () => { list.forEach(v => all.checked ? vs.sel.add(v.key) : vs.sel.delete(v.key)); rerender(); };
      // Chờ lập: gộp theo lượt tải – Đánh dấu cả lượt / Tải lại tệp
      const bb = el.querySelector('[data-vbatch]');
      if (bb) Store.query('AccountingVoucher/GetBatches', { month: m }).then(z => {
        if (!bb.isConnected) return;
        const bs = ((z.ok && z.list) || []).filter(b => b.action === 'Exported' && b.waitingCount > 0);
        bb.innerHTML = bs.map((b, i) => `<div class="acx-batch"><div><b>Lượt tải ${esc(U.dt(b.at))}</b> · ${U.num(b.count)} chứng từ${b.waitingCount < b.count ? ` (còn ${U.num(b.waitingCount)} chờ lập)` : ''}${b.byName ? ' · ' + esc(b.byName) : ''}<div class="small muted">${esc(b.typeSummary || '')} · nhập tệp vào AMIS (Thêm bằng Excel) xong thì đánh dấu cả lượt</div></div>`
          + `<div class="acx-acts">${perm.exp !== false ? `<button type="button" class="btn sm" data-brl="${i}">Tải lại tệp</button>` : ''}${perm.edit !== false ? `<button type="button" class="btn sm primary" data-bmk="${i}">Đánh dấu cả lượt đã lập</button>` : ''}</div></div>`).join('');
        bb.querySelectorAll('[data-brl]').forEach(b => b.onclick = () => Store.download('AccountingVoucher/ExportExcel', null, { month: m, batchAt: bs[+b.dataset.brl].at }));
        bb.querySelectorAll('[data-bmk]').forEach(b => b.onclick = () => { const bt = bs[+b.dataset.bmk];
          UI.confirm(`Đánh dấu <b>${U.num(bt.waitingCount)}</b> chứng từ của lượt tải ${esc(U.dt(bt.at))} đã lập trên AMIS?`, () =>
            Store.act('AccountingVoucher/MarkCreated', { json: { month: m, batchAt: bt.at } }).then(r => { if (r.ok) { UI.toast(msg(r, 'Đã đánh dấu'), 'ok'); rerender(); } })); });
      });
    });
  }
  APP.register('acc-voucher', voucher);

  /* ======================= BẢNG KÊ THANH TOÁN ======================= */
  const BTAB = [['pending', 'Chờ đối soát'], ['ready', 'Sẵn sàng gửi'], ['sent', 'Chờ khách xác nhận'], ['disputed', 'Khách phản hồi lệch'], ['confirmed', 'Đã xác nhận'], ['all', 'Tất cả']];
  const BCOLOR = { pending: 'orange', ready: 'green', sent: 'blue', disputed: 'red', confirmed: '', none: '' };
  const CHANNELS = [['EMAIL', 'Thư điện tử'], ['ZALO', 'Zalo'], ['PAPER', 'Văn bản ký'], ['PHONE', 'Điện thoại'], ['HAND', 'Gửi tay']];
  const bs = { tab: null, q: '', sales: '', warn: '', sel: new Set(), data: null, key: '', detail: null };
  const bMonthApi = m => m + '-01';
  const bTo = m => { const [y, mo] = m.split('-').map(Number), e = new Date(y, mo, 0); return ym(e) + '-' + String(e.getDate()).padStart(2, '0'); };

  function bExport(m, ids, fmt) {
    if (!ids.length) return UI.toast('Chưa chọn khách hàng nào', 'warn');
    const one = ids.length === 1;
    const p = one ? Store.download(fmt === 'pdf' ? 'BillingStatement/PrintStatement' : 'BillingStatement/ExportStatement', { CustomerId: ids[0], From: bMonthApi(m), To: bTo(m) })
      : Store.download(fmt === 'pdf' ? 'BillingStatement/PrintStatementBatch' : 'BillingStatement/ExportStatementBatch', null, { month: bMonthApi(m), listCustomerId: ids });
    return p.then(r => { if (r && r.ok) UI.toast('Đã tải ' + esc(r.fileName || ''), 'ok'); });
  }
  const chSel = id => `<select class="select" id="${id}">${CHANNELS.map(([k, l]) => `<option value="${k}">${esc(l)}</option>`).join('')}</select>`;
  /** Hộp thoại chọn khách (khi bấm từ ⋯ mà chưa chọn dòng) + trường riêng của thao tác. */
  function bPick(rows, preIds) {
    if (preIds && preIds.length) return `<div class="small mb">${U.num(preIds.length)} khách đã chọn.</div>`;
    return `<div class="acx-pick mb">${rows.map(r => `<label class="acx-opt"><input type="checkbox" data-pk="${esc(r.customerId)}"> ${esc(r.customerName || '')} <span class="muted small">· ${esc(r.stageName || '')} · ${U.num(r.grandTotal, 0)}</span></label>`).join('') || '<div class="muted small">Không có khách phù hợp.</div>'}</div>`;
  }
  const picked = (box, preIds) => (preIds && preIds.length ? preIds : [...box.querySelectorAll('[data-pk]:checked')].map(c => c.dataset.pk));
  function bSend(m, d, ids, after) {
    const rows = d.listCustomer.filter(r => r.stage === 'ready');
    UI.modal({ title: 'Gửi khách xác nhận bảng kê', size: 'sm',
      body: `<p class="small" style="margin-top:0">${d.canEmail ? 'Gửi thư điện tử bảng kê (PDF + Excel) tới kế toán khách, hoặc gửi tay rồi đánh dấu Đã gửi.' : 'Hộp thư gửi chưa cấu hình – tải tệp (Excel / PDF), gửi tay cho khách rồi đánh dấu <b>Đã gửi</b>.'} Sau <b>${U.num(d.remindAfterDays || 3)} ngày</b> khách chưa phản hồi, hệ thống tự nhắc.</p>`
        + bPick(rows, ids)
        + (d.canEmail ? '<label class="acx-opt"><input type="radio" name="bsWay" value="mail"> Gửi thư điện tử (hộp thư gửi đã cấu hình)</label>' : '')
        + `<label class="acx-opt"><input type="radio" name="bsWay" value="hand" checked> Tôi đã gửi tay – chỉ đánh dấu Đã gửi</label>`
        + `<div class="field"><label>Gửi qua</label>${chSel('bsCh')}</div><div class="field"><label>Ghi chú</label><input class="input" id="bsNote" maxlength="300" placeholder="vd. gửi thư cho kế toán khách ngày …"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="bsOk">Đánh dấu đã gửi</button>',
      onMount: (box, close) => {
        box.querySelector('#bsCh').value = 'EMAIL';
        box.querySelector('#bsOk').onclick = () => {
          const list = picked(box, ids); if (!list.length) return UI.toast('Chọn khách đã gửi', 'warn');
          if ((box.querySelector('[name=bsWay]:checked') || {}).value === 'mail') return Store.act('BillingStatement/SendToCustomers', { json: { month: bMonthApi(m), listCustomerId: list } });
          Store.act('BillingStatement/MarkSent', { json: { month: bMonthApi(m), listCustomerId: list, channel: box.querySelector('#bsCh').value, note: box.querySelector('#bsNote').value.trim() || null } })
            .then(r => { if (r.ok) { close(); UI.toast(msg(r, 'Đã đánh dấu đã gửi'), 'ok'); after(); } });
        };
      } });
  }
  function bConfirm(m, d, ids, after) {
    const rows = d.listCustomer.filter(r => ['ready', 'sent', 'disputed'].includes(r.stage));
    UI.modal({ title: 'Ghi nhận khách đã xác nhận', size: 'sm',
      body: '<p class="small" style="margin-top:0">Khách xác nhận → phiếu bán tháng thành <b>Sẵn sàng gửi</b> ở Chứng từ kế toán. Chỉ khách đã chốt hết đối soát.</p>' + bPick(rows, ids)
        + `<div class="field"><label>Kênh khách xác nhận</label>${chSel('bcCh')}</div><div class="field"><label>Ghi chú</label><input class="input" id="bcNote" maxlength="300" placeholder="vd. thư ngày 04/12"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="bcOk">Ghi nhận</button>',
      onMount: (box, close) => box.querySelector('#bcOk').onclick = () => {
        const list = picked(box, ids); if (!list.length) return UI.toast('Chọn khách đã xác nhận', 'warn');
        Store.act('BillingStatement/ConfirmCustomers', { json: { month: bMonthApi(m), listCustomerId: list, channel: box.querySelector('#bcCh').value, note: box.querySelector('#bcNote').value.trim() || null } })
          .then(r => { if (r.ok) { close(); UI.toast(msg(r, 'Đã ghi nhận'), 'ok'); after(); } });
      } });
  }
  function bDispute(m, d, ids, after) {
    const rows = d.listCustomer.filter(r => ['ready', 'sent', 'confirmed'].includes(r.stage));
    UI.modal({ title: 'Khách phản hồi lệch', size: 'sm',
      body: '<p class="small" style="margin-top:0">Ghi nội dung khách phản hồi (bắt buộc). Khách chuyển sang tab <b>Khách phản hồi lệch</b>; hệ thống báo NV kinh doanh phụ trách kiểm đối soát; cần mở lại đối soát thì COO duyệt.</p>' + bPick(rows, ids)
        + '<div class="field"><label>Kênh</label>' + chSel('bdCh') + '</div><div class="field"><label>Nội dung khách phản hồi <span class="req">*</span></label><textarea class="input" id="bdNote" rows="3" maxlength="500"></textarea></div>',
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="bdOk">Ghi nhận</button>',
      onMount: (box, close) => box.querySelector('#bdOk').onclick = () => {
        const list = picked(box, ids), note = box.querySelector('#bdNote').value.trim();
        if (!list.length) return UI.toast('Chọn khách phản hồi', 'warn');
        if (!note) return UI.toast('Nhập nội dung khách phản hồi', 'warn');
        Store.act('BillingStatement/DisputeCustomer', { json: { month: bMonthApi(m), listCustomerId: list, channel: box.querySelector('#bdCh').value, note } })
          .then(r => { if (r.ok) { close(); UI.toast(msg(r, 'Đã ghi nhận'), 'ok'); after(); } });
      } });
  }
  function bHistory(m, customerId, box) {
    return Store.query('BillingStatement/GetExportHistory', customerId ? { Month: bMonthApi(m), CustomerId: customerId } : { Month: bMonthApi(m) }).then(x => {
      const L = (x.ok && x.list) || [];
      const html = L.length ? (customerId ? `<ul class="acx-tl">${L.map(h => `<li>${esc(U.dt(h.at))} · ${esc(h.action || '')}${h.detail ? ' · <span class="muted">' + esc(h.detail) + '</span>' : ''} – ${esc(h.byName || 'Hệ thống')}</li>`).join('')}</ul>`
        : `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Lúc</th><th>Khách hàng</th><th>Việc</th><th>Chi tiết</th><th>Người</th></tr></thead><tbody>${L.map(h => `<tr><td>${esc(U.dt(h.at))}</td><td>${esc(h.customerName || '')}</td><td>${esc(h.action || '')}</td><td class="small muted">${esc(h.detail || '')}</td><td>${esc(h.byName || 'Hệ thống')}</td></tr>`).join('')}</tbody></table></div>`)
        : '<div class="muted small">Chưa có lần xuất / gửi nào trong kỳ.</div>';
      if (box) { if (box.isConnected) box.innerHTML = html; } else UI.modal({ title: 'Lịch sử xuất / gửi – ' + label(m).toLowerCase(), body: html });
    });
  }

  function bRows(d) {
    let rows = d.listCustomer.filter(r => bs.tab === 'all' ? true : r.stage === bs.tab);
    if (bs.sales) rows = rows.filter(r => (r.salesName || '') === (bs.sales === '-' ? '' : bs.sales));
    if (bs.warn) rows = rows.filter(r => r.warn);
    const toks = U.foldToks(bs.q);
    if (toks.length) rows = rows.filter(r => { const s = U.fold([r.customerName, r.customerCode, r.contractNumber, r.salesName].join(' ')); return toks.every(t => s.includes(t)); });
    return rows;
  }

  function bDetail(el, f, m, d, rows, k, back) {
    const r = rows[k]; if (!r) return back();
    const perm = Store.perm('crm-billing'), canDo = perm.edit !== false;
    bs.detail = r.customerId;
    el.innerHTML = APP.header(f, `<button type="button" class="btn" data-bback>‹ Danh sách</button>${perm.exp !== false ? '<button type="button" class="btn" data-bdx="xlsx">Excel</button>' : ''}${perm.print !== false ? '<button type="button" class="btn" data-bdx="pdf">PDF</button>' : ''}`
      + (canDo && r.stage === 'ready' ? '<button type="button" class="btn primary" data-bda="send">Gửi khách</button>' : canDo && ['sent', 'disputed'].includes(r.stage) ? '<button type="button" class="btn primary" data-bda="ok">Ghi nhận đã xác nhận</button><button type="button" class="btn" data-bda="dis">Khách phản hồi lệch</button>' : ''),
      { noNote: true, noSub: true, title: `${r.customerName || ''} · ${label(m)}` })
      + `<div class="acx-dh">${UI.tag(r.stageName || '', BCOLOR[r.stage] || '')}<span class="grow"></span><button type="button" class="btn sm" data-bnav="-1" ${k <= 0 ? 'disabled' : ''} aria-label="Khách trước">‹</button><span class="small">${k + 1} / ${rows.length}</span><button type="button" class="btn sm" data-bnav="1" ${k >= rows.length - 1 ? 'disabled' : ''} aria-label="Khách sau">›</button></div>`
      + (r.stage === 'pending' ? `<div class="notice warn">${I('alert')}<div><b>Số tạm tính</b> – còn ${U.num(r.pendingOrders)} đơn chờ đối soát. Người làm: NV kinh doanh phụ trách${r.salesName ? ' (' + esc(r.salesName) + ')' : ''}. <a href="#/crm-reconciliation">Đối soát suất ăn ›</a></div></div>` : '')
      + (r.stage === 'disputed' ? `<div class="notice warn">${I('alert')}<div><b>Khách phản hồi lệch</b>${r.confirmAt ? ' (' + esc(U.date(r.confirmAt)) + (r.channelName ? ', ' + esc(r.channelName.toLowerCase()) : '') + ')' : ''}: ${esc(r.confirmNote || '')}. Kiểm Đối soát – nếu đúng, mở lại đối soát (COO duyệt) rồi gửi lại bảng kê.</div></div>` : '')
      + `<div class="acx-det"><div class="card panel acx-pad"><div class="panel-title">Thông tin</div>${kv([['Mã khách', esc(r.customerCode || '–')], ['Hợp đồng', esc(r.contractNumber || '–')], ['KD phụ trách', esc(r.salesName || '–')], ['Thư kế toán khách', esc(r.accountingEmail || 'chưa có')], ['Tổng thanh toán', `<b>${U.money(r.grandTotal)}</b>`], r.sentAt ? ['Đã gửi', `${esc(U.dt(r.sentAt))}${r.channelName ? ' · ' + esc(r.channelName) : ''}${r.daysWaiting ? ` · đã chờ ${U.num(r.daysWaiting)} ngày` : ''}`] : null])}`
      + '<div class="panel-title mt">Lịch sử</div><div data-bhist><div class="muted small">Đang tải…</div></div></div>'
      + '<div class="card panel acx-pad"><div class="panel-title">Theo buổi</div><div data-bst><div class="muted small">Đang tải…</div></div><div class="small mt"><a href="#/crm-reconciliation">Theo ngày → Đối soát suất ăn ›</a></div></div></div>';
    el.querySelector('[data-bback]').onclick = () => { bs.detail = null; back(); };
    el.querySelectorAll('[data-bnav]').forEach(b => b.onclick = () => bDetail(el, f, m, d, rows, k + +b.dataset.bnav, back));
    el.querySelectorAll('[data-bdx]').forEach(b => b.onclick = () => bExport(m, [r.customerId], b.dataset.bdx));
    const after = () => { bs.key = ''; bs.detail = null; back(); };
    el.querySelectorAll('[data-bda]').forEach(b => b.onclick = () => { const a = b.dataset.bda; (a === 'send' ? bSend : a === 'ok' ? bConfirm : bDispute)(m, d, [r.customerId], after); });
    bHistory(m, r.customerId, el.querySelector('[data-bhist]'));
    Store.query('BillingStatement/GetStatement', { CustomerId: r.customerId, From: bMonthApi(m), To: bTo(m) }).then(x => {
      const box = el.querySelector('[data-bst]'); if (!box || !box.isConnected) return;
      if (!x.ok || !x.data) { box.innerHTML = `<div class="muted small">${esc(x.message || 'Không tải được bảng kê')}</div>`; return; }
      const s = x.data, by = {};
      (s.listRow || []).forEach(z => { const key = (z.mealName || z.mealType || '') + '|' + z.unitPrice; const g = by[key] || (by[key] = { meal: z.mealName || z.mealType || '', price: z.unitPrice, ordered: 0, billed: 0, fault: 0, amount: 0 }); g.ordered += z.orderedQuantity || 0; g.billed += z.billedQuantity || 0; g.fault += z.faultQuantity || 0; g.amount += z.amount || 0; });
      box.innerHTML = `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Buổi · loại suất</th><th class="num">Suất lỗi (đã trừ)</th><th class="num">Suất tính tiền</th><th class="num">Đơn giá</th><th class="num">Thành tiền</th></tr></thead><tbody>${Object.values(by).map(g => `<tr><td>${esc(g.meal)}</td><td class="num">${g.fault ? U.num(g.fault) : '–'}</td><td class="num">${U.num(g.billed)}</td><td class="num">${U.num(g.price, 0)}</td><td class="num">${U.num(g.amount, 0)}</td></tr>`).join('') || '<tr><td colspan="5" class="muted">Chưa có suất tính tiền</td></tr>'}`
        + `${(s.listContainerFee || []).map(c => `<tr><td>Phí thất thoát khay ${esc(c.packagingType || '')} (vượt ngưỡng)</td><td></td><td class="num">${U.num(c.overQuantity)} cái</td><td class="num">${U.num(c.feePerUnit, 0)}</td><td class="num">${U.num(c.amount, 0)}</td></tr>`).join('')}</tbody></table></div>`
        + `${s.compensationOrderCount ? `<div class="small muted mt">${U.num(s.compensationOrderCount)} đơn bù do lỗi Delicare (giá 0) không tính tiền.</div>` : ''}${(s.listPending || []).length ? `<div class="notice warn mt">${I('alert')}<div>Số tạm tính – còn ${s.listPending.length} đơn chờ đối soát: ${s.listPending.slice(0, 10).map(o => esc(o.orderNumber)).join(', ')}</div></div>` : ''}`;
    });
  }

  function billing(el, f, p) {
    if (!Store.isLive && OLD['crm-billing']) return OLD['crm-billing'](el, f, p);
    f = f || FN['crm-billing'];
    p = p || {};
    const m = month(p);
    if (p.tab && BTAB.some(([k]) => k === p.tab)) bs.tab = p.tab;
    const perm = Store.perm('crm-billing'), canDo = perm.edit !== false;
    const rerender = () => billing(el, f, {});
    const key = m + '|' + (Store.ctx.branch || '');
    const draw = d => {
      if (gone(el, 'crm-billing')) return;
      const sc = d.stageCount || {}, all = d.listCustomer.filter(r => r.stage !== 'none'), N = all.length || 1;
      if (!bs.tab) bs.tab = sc.ready ? 'ready' : sc.pending ? 'pending' : sc.sent ? 'sent' : 'all';
      const rows = bRows(d);
      if (bs.detail) { const k = rows.findIndex(r => r.customerId === bs.detail); if (k >= 0) return bDetail(el, f, m, d, rows, k, rerender); bs.detail = null; }
      const pri = canDo && sc.ready ? `<button type="button" class="btn primary" data-bm="send">${I('mail')} Gửi khách xác nhận (${U.num(sc.ready)})</button>` : '';
      const more = [
        canDo ? '<button type="button" class="btn" data-bm="ok">Ghi nhận khách đã xác nhận…</button>' : '',
        canDo ? '<button type="button" class="btn" data-bm="dis">Ghi nhận khách phản hồi lệch…</button>' : '',
        perm.exp !== false ? '<button type="button" class="btn" data-bm="xlsx">Tải Excel tất cả khách (mỗi khách 1 sheet)</button>' : '',
        perm.print !== false ? '<button type="button" class="btn" data-bm="pdf">In PDF tất cả khách</button>' : '',
        '<button type="button" class="btn" data-bm="hist">Lịch sử xuất / gửi</button>',
        Store.perm('acc-voucher').access !== false ? '<button type="button" class="btn" data-bm="acc">Chứng từ kế toán ›</button>' : '',
      ].join('');
      const sel = canDo && ['ready', 'sent', 'disputed'].includes(bs.tab);
      const salesList = [...new Set(all.map(r => r.salesName || '-'))].sort((a, b) => a.localeCompare(b, 'vi'));
      const sum = k2 => rows.reduce((s, r) => s + (Number(r[k2]) || 0), 0);
      const tabs = BTAB.map(([k, l]) => [k, l, k === 'all' ? all.length : sc[k] || 0, k === 'disputed' || k === 'pending']);
      el.innerHTML = APP.header(f, perHtml(m) + pri + more, { noNote: true, noSub: true })
        + prog([step('', `<b>${U.num(sc.confirmed || 0)}</b>/${U.num(all.length)} khách đã xác nhận`), step('#D2701F', `Chờ đối soát <b>${U.num(sc.pending || 0)}</b> (${U.num(d.pendingOrders || 0)} đơn)`), step('#5F8A31', `Sẵn sàng <b>${U.num(sc.ready || 0)}</b>`),
          step('#4C7FAE', `Chờ khách <b>${U.num(sc.sent || 0)}</b>${d.overdueCount ? ` (${U.num(d.overdueCount)} quá ${U.num(d.remindAfterDays)} ngày)` : ''}`), step('#C54C40', `Phản hồi lệch <b>${U.num(sc.disputed || 0)}</b>`), step('', `<span class="muted">Phải thu (có VAT) ${short(d.grandTotal)}</span>`)],
          [[(sc.confirmed || 0) / N * 100, '#9AA98A'], [(sc.sent || 0) / N * 100, '#4C7FAE'], [(sc.ready || 0) / N * 100, '#5F8A31'], [(sc.disputed || 0) / N * 100, '#C54C40'], [(sc.pending || 0) / N * 100, '#E0A04A']],
          d.remindAfterDays ? `Nhắc tự động sau <b>${U.num(d.remindAfterDays)} ngày</b>` : '')
        + `<div class="card panel dl-card dl-in acx-card">${tabsHtml(tabs, bs.tab, 'btab')}`
        + (bs.tab === 'pending' && sc.pending ? `<div class="notice info acx-note">${I('help')}<div style="flex:1"><b>Bảng kê chờ đối soát suất ăn</b>${U.num(d.pendingOrders || 0)} đơn của ${U.num(sc.pending)} khách chưa chốt – người làm: NV kinh doanh (Đối soát suất ăn); số tiền dưới đây là tạm tính.</div><div class="acx-acts">${Store.perm('crm-reconciliation').access !== false ? '<a class="btn sm primary" href="' + APP.href('crm-reconciliation') + '">Mở Đối soát suất ăn</a>' : ''}${canDo && canAssign() ? '<button type="button" class="btn sm" data-bas>Giao việc</button>' : ''}</div></div>` : '')
        + `<div class="toolbar dl-tool"><div class="dl-search">${I('search')}<input class="input" data-bq placeholder="Tìm khách, mã, hợp đồng…" value="${esc(bs.q)}" aria-label="Tìm kiếm"></div>`
        + `<select class="select" data-bsl aria-label="KD phụ trách"><option value="">KD phụ trách: Tất cả</option>${salesList.map(s => `<option value="${esc(s)}" ${bs.sales === s ? 'selected' : ''}>${esc(s === '-' ? 'Chưa gán' : s)}</option>`).join('')}</select>`
        + `<select class="select" data-bwn aria-label="Lệch tháng trước"><option value="">Lệch tháng trước: Tất cả</option><option value="1" ${bs.warn ? 'selected' : ''}>Lệch &gt; ${U.num(d.deviationPct || 15)}%</option></select>`
        + `<span class="grow"></span><span class="dl-res">${U.num(rows.length)} khách</span></div>`
        + `<div class="table-wrap"><table class="table dc-table dt acx-bt"><thead><tr>${sel ? `<th class="dl-ck"><input type="checkbox" data-ball aria-label="Chọn tất cả" ${rows.length && rows.every(r => bs.sel.has(r.customerId)) ? 'checked' : ''}></th>` : ''}<th>Khách hàng</th><th class="num">Suất tính tiền</th><th class="num">Tiền suất ăn</th><th class="num">Phí khay</th><th class="num">VAT</th><th class="num">Tổng thanh toán</th><th>Trạng thái</th>${bs.tab === 'sent' ? '<th class="num">Đã chờ</th>' : ''}</tr></thead><tbody>`
        + (rows.length ? rows.map((r, i) => `<tr class="clickable ${bs.sel.has(r.customerId) ? 'dl-on' : ''}" data-bo="${i}">${sel ? `<td class="dl-ck"><input type="checkbox" data-bs="${i}" ${bs.sel.has(r.customerId) ? 'checked' : ''} aria-label="Chọn"></td>` : ''}`
          + `<td><div><b>${esc(r.customerName || '')}</b><div class="small muted">${esc([r.customerCode, r.contractNumber].filter(Boolean).join(' · '))}${r.salesName ? ' · KD ' + esc(r.salesName) : ''}</div></div></td><td class="num">${U.num(r.billedQuantity)}</td>`
          + `<td class="num">${U.num(r.mealAmount, 0)}${r.warn ? ` <span class="tag orange" title="Lệch ${U.num(r.changePct)}% so tháng trước">⚠ ${r.changePct > 0 ? '+' : ''}${U.num(r.changePct, 0)}%</span>` : ''}</td><td class="num">${r.containerFee ? U.num(r.containerFee, 0) : '–'}</td><td class="num">${U.num(r.vatAmount, 0)}</td><td class="num"><b>${U.num(r.grandTotal, 0)}</b></td>`
          + `<td>${UI.tag((r.stageName || '') + (r.stage === 'pending' ? ' · ' + r.pendingOrders + ' đơn' : ''), BCOLOR[r.stage] || '')}${r.stage === 'disputed' && r.confirmNote ? `<div class="small bad">${esc(r.confirmNote)}</div>` : ''}${r.stage === 'confirmed' && r.channelName ? `<div class="small muted">qua ${esc(r.channelName.toLowerCase())}</div>` : ''}</td>`
          + (bs.tab === 'sent' ? `<td class="num">${U.num(r.daysWaiting || 0)} ngày${r.lastReminderAt ? ' ' + UI.tag('đã nhắc', 'orange') : ''}</td>` : '') + '</tr>').join('')
          : `<tr><td colspan="${8 + (sel ? 1 : 0)}" class="empty">${bs.q || bs.sales || bs.warn ? 'Không có khách khớp tìm kiếm / bộ lọc. <button type="button" class="lk" data-bclr>Xóa tìm kiếm và bộ lọc</button>' : 'Không có khách ở bước này.'}</td></tr>`)
        + (rows.length ? `</tbody><tfoot><tr class="fw-foot">${sel ? '<td></td>' : ''}<td><b>Tổng</b></td><td class="num">${U.num(sum('billedQuantity'))}</td><td class="num">${U.num(sum('mealAmount'), 0)}</td><td class="num">${U.num(sum('containerFee'), 0)}</td><td class="num">${U.num(sum('vatAmount'), 0)}</td><td class="num"><b>${U.num(sum('grandTotal'), 0)}</b></td><td${bs.tab === 'sent' ? ' colspan="2"' : ''}></td></tr></tfoot></table></div>` : '</tbody></table></div>')
        + (sel ? '<div class="acx-selbar" data-bbar></div>' : '') + '</div>';
      bindPer(el, () => { bs.sel.clear(); bs.key = ''; rerender(); });
      el.querySelectorAll('[data-btab]').forEach(b => b.onclick = () => { bs.tab = b.dataset.btab; bs.sel.clear(); history.replaceState(null, '', APP.href('crm-billing?tab=' + bs.tab)); draw(d); });
      el.querySelectorAll('[data-bm]').forEach(b => b.onclick = () => {
        const a = b.dataset.bm, ids = [...bs.sel], again = () => { bs.sel.clear(); bs.key = ''; rerender(); };
        if (a === 'send') bSend(m, d, ids.filter(id => (d.listCustomer.find(r => r.customerId === id) || {}).stage === 'ready'), again);
        else if (a === 'ok') bConfirm(m, d, ids, again); else if (a === 'dis') bDispute(m, d, ids, again);
        else if (a === 'xlsx' || a === 'pdf') bExport(m, all.map(r => r.customerId), a);
        else if (a === 'hist') bHistory(m); else if (a === 'acc') APP.go('acc-voucher?month=' + m);
      });
      const as = el.querySelector('[data-bas]');
      if (as) as.onclick = () => { const pend = d.listCustomer.filter(r => r.stage === 'pending');
        assign({ title: `Chốt đối soát suất ăn ${label(m).toLowerCase()} – ${U.num(d.pendingOrders || 0)} đơn của ${U.num(pend.length)} khách`, description: `Khách: ${pend.slice(0, 8).map(r => r.customerName).join(', ')}${pend.length > 8 ? '…' : ''}\nBảng kê chưa gửi khách được tới khi chốt hết đối soát. Mở: #/crm-reconciliation`, severity: 'WARN', sourceKey: `ACC-RECON:${m}`, sourceRoute: '#/crm-reconciliation' }, rerender); };
      const q = el.querySelector('[data-bq]');
      if (q) q.oninput = () => { bs.q = q.value; const pos = q.selectionStart; draw(d); const n = el.querySelector('[data-bq]'); if (n) { n.focus(); n.setSelectionRange(pos, pos); } };
      const sl = el.querySelector('[data-bsl]'); if (sl) sl.onchange = () => { bs.sales = sl.value; draw(d); };
      const wn = el.querySelector('[data-bwn]'); if (wn) wn.onchange = () => { bs.warn = wn.value; draw(d); };
      const clr = el.querySelector('[data-bclr]'); if (clr) clr.onclick = () => { bs.q = ''; bs.sales = ''; bs.warn = ''; draw(d); };
      el.querySelectorAll('[data-bo]').forEach(tr => tr.onclick = e => { if (e.target.closest('input, a, button, label')) return; bDetail(el, f, m, d, rows, +tr.dataset.bo, () => draw(bs.data)); });
      const bar = el.querySelector('[data-bbar]');
      const paint = () => {
        if (!bar) return;
        const P = rows.filter(r => bs.sel.has(r.customerId)), dis = P.length ? '' : 'disabled';
        bar.innerHTML = `<span class="small">Đã chọn <b>${U.num(P.length)}</b> khách${P.length ? ' · ' + U.money(P.reduce((s, r) => s + (Number(r.grandTotal) || 0), 0)) : ''}</span><span class="acx-sb">`
          + (perm.exp !== false ? `<button type="button" class="btn" data-bx="xlsx" ${dis}>Excel</button>` : '') + (perm.print !== false ? `<button type="button" class="btn" data-bx="pdf" ${dis}>PDF</button>` : '')
          + (bs.tab === 'ready' ? `<button type="button" class="btn primary" data-bx="send" ${dis}>Gửi khách xác nhận</button>` : `<button type="button" class="btn" data-bx="dis" ${dis}>Khách phản hồi lệch</button><button type="button" class="btn primary" data-bx="ok" ${dis}>Ghi nhận đã xác nhận</button>`) + '</span>';
        bar.querySelectorAll('[data-bx]').forEach(b => b.onclick = () => {
          const a = b.dataset.bx, ids = P.map(r => r.customerId), again = () => { bs.sel.clear(); bs.key = ''; rerender(); };
          if (a === 'xlsx' || a === 'pdf') bExport(m, ids, a); else if (a === 'send') bSend(m, d, ids, again); else if (a === 'ok') bConfirm(m, d, ids, again); else bDispute(m, d, ids, again);
        });
      };
      paint();
      el.querySelectorAll('[data-bs]').forEach(cb => cb.onchange = () => { const id = rows[+cb.dataset.bs].customerId; cb.checked ? bs.sel.add(id) : bs.sel.delete(id); cb.closest('tr').classList.toggle('dl-on', cb.checked); paint(); });
      const all2 = el.querySelector('[data-ball]'); if (all2) all2.onchange = () => { rows.forEach(r => all2.checked ? bs.sel.add(r.customerId) : bs.sel.delete(r.customerId)); draw(d); };
    };
    if (bs.key === key && bs.data) return draw(bs.data);
    el.innerHTML = APP.header(f, perHtml(m), { noNote: true, noSub: true }) + '<div class="card panel acx-prog"><div class="muted small">Đang tính bảng kê mọi khách…</div></div>';
    bindPer(el, () => { bs.sel.clear(); bs.key = ''; rerender(); });
    bs.key = key; bs.data = null;
    const t0 = performance.now();
    Store.query('BillingStatement/GetMonthOverview', { Month: bMonthApi(m), BranchId: Store.ctx.branch }).then(x => {
      if (bs.key !== key || gone(el, 'crm-billing')) return;
      APP._accLoadMs = Math.round(performance.now() - t0);
      if (!x.ok || !x.data) { el.querySelector('.acx-prog').innerHTML = `<div class="muted small">${esc(x.message || 'Không tải được bảng kê')}</div>`; bs.key = ''; return; }
      bs.data = x.data; draw(x.data);
    });
  }
  APP.register('crm-billing', billing);

  /* ======================= CHỐT SỔ THÁNG ======================= */
  const PTAB = [['cond', 'Điều kiện khóa'], ['recon', 'Đối chiếu AMIS'], ['periods', 'Các kỳ'], ['adj', 'Chứng từ điều chỉnh']];
  const RCOLOR = { MATCH: 'green', MISSING_VOUCHER: 'orange', PRICE_METHOD: 'blue', DIFF: 'red', NO_AMIS: '', WAIT_COUNT: '' };
  const ps = { tab: 'cond' };
  const rfmt = (r, v) => (v === null || v === undefined ? '–' : r.kind === 'amount' ? U.num(v, 0) : U.num(v) + ' ' + esc(r.unitLabel || ''));

  function askUnlock(m, done) {
    UI.modal({ title: 'Xin mở khóa kỳ ' + label(m).toLowerCase(), size: 'sm',
      body: '<div class="small muted mb">Gửi COO duyệt (Phê duyệt › Mở khóa kỳ). Sau khi mở, sửa nghiệp vụ rồi khóa lại; mọi lần khóa / mở được ghi lịch sử.</div><div class="field"><label>Lý do mở khóa <span class="req">*</span></label><textarea class="input" id="apRe" rows="3"></textarea></div>',
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="apReOk">Gửi duyệt</button>',
      onMount: (box, close) => box.querySelector('#apReOk').onclick = () => { const r = box.querySelector('#apRe').value.trim(); if (!r) return UI.toast('Nhập lý do mở khóa', 'warn');
        Store.act('AccountingPeriod/RequestUnlock', { json: { month: m, reason: r } }).then(x => { if (x.ok) { close(); UI.toast(msg(x, 'Đã gửi duyệt'), 'ok'); done(); } }); } });
  }
  function enterAmis(d, done) {
    UI.modal({ title: 'Nhập số AMIS ' + label(d.month).toLowerCase(), size: 'lg',
      body: '<div class="small muted mb">Lấy số từ sổ / báo cáo AMIS của kỳ. Ô trống = chưa có số. Hoặc tải Excel mẫu, điền cột "Số AMIS" rồi nhập tệp.</div>'
        + `<div class="row-flex mb" style="gap:8px;flex-wrap:wrap"><input type="file" class="input" id="arFile" accept=".xlsx" style="flex:1;min-width:180px" aria-label="Tệp Excel"><button type="button" class="btn" id="arUp">${I('up')} Nhập tệp</button></div>`
        + '<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Chỉ tiêu</th><th class="num">Delicare</th><th class="num">Số AMIS</th></tr></thead><tbody>'
        + (d.listRow || []).map(r => `<tr><td>${esc(r.title)}</td><td class="num">${rfmt(r, r.delicare)}</td><td class="num"><input class="input" style="width:150px;text-align:right" type="number" step="any" data-c="${esc(r.code)}" value="${r.amis === null || r.amis === undefined ? '' : r.amis}" aria-label="Số AMIS"></td></tr>`).join('')
        + '</tbody></table></div>',
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="arOk">Lưu số AMIS</button>',
      onMount: (box, close) => {
        box.querySelector('#arUp').onclick = () => {
          const file = box.querySelector('#arFile').files[0]; if (!file) return UI.toast('Chọn tệp Excel', 'warn');
          const fd = new FormData(); fd.append('file', file); fd.append('month', d.month);
          Store.act('AmisRecon/ImportExcel', { json: fd }).then(x => { if (x.ok) { close(); UI.toast(msg(x, 'Đã nhận số AMIS'), 'ok'); done(); } });
        };
        box.querySelector('#arOk').onclick = () => {
          const list = [...box.querySelectorAll('[data-c]')].map(i => ({ code: i.dataset.c, value: i.value === '' ? null : +i.value }));
          Store.act('AmisRecon/SaveFigures', { json: { month: d.month, listFigure: list } }).then(x => { if (x.ok) { close(); UI.toast(msg(x, 'Đã lưu'), 'ok'); done(); } });
        };
      } });
  }

  function period(el, f, p) {
    if (!Store.isLive && OLD['acc-period']) return OLD['acc-period'](el, f, p);
    f = f || FN['acc-period'];
    p = p || {};
    const m = month(p);
    if (p.tab) ps.tab = p.tab === 'lock' ? 'cond' : PTAB.some(([k]) => k === p.tab) ? p.tab : ps.tab;
    const perm = Store.perm('acc-period'), rperm = Store.perm('acc-amis-recon'), canLock = perm.edit === true;
    const canRecon = rperm.access !== false, isAcc = Store.perm('acc-voucher').edit !== false;
    if (ps.tab === 'recon' && !canRecon) ps.tab = 'cond';
    const rerender = () => period(el, f, {});
    el.innerHTML = APP.header(f, perHtml(m), { noNote: true, noSub: true }) + '<div class="card panel acx-prog"><div class="muted small">Đang tải…</div></div>';
    bindPer(el, rerender);
    const t0 = performance.now();
    Promise.all([Store.query('AccountingPeriod/GetOverview', { month: m, tab: ps.tab === 'adj' ? 'adj' : 'cond' }), canRecon ? Store.query('AmisRecon/GetMonth', { month: m }) : Promise.resolve(null)]).then(([x, rx]) => {
      if (gone(el, 'acc-period')) return;
      APP._accLoadMs = Math.round(performance.now() - t0);
      if (!x.ok || !x.data) { el.querySelector('.acx-prog').innerHTML = `<div class="muted small">${esc(x.message || 'Không tải được kỳ kế toán')}</div>`; return; }
      const d = x.data, conds = d.listCondition || [], rd = rx && rx.ok ? rx.data : null;
      const passed = conds.filter(c => c.ok).length, blockLeft = d.remaining || 0;
      const lockable = canLock && !d.locked;
      const pri = lockable ? `<button type="button" class="btn primary" data-pl ${d.canLock ? '' : 'disabled'} title="${esc(!d.ended ? 'Kỳ chưa kết thúc' : blockLeft ? `Còn ${blockLeft} điều kiện chặn` : '')}">${I('key')} Khóa kỳ ${m.slice(5)}/${m.slice(0, 4)}</button>` : '';
      const more = [canLock && d.locked && !d.unlockPending ? '<button type="button" class="btn" data-pm="unlock">Xin mở khóa kỳ này…</button>' : '', '<button type="button" class="btn" data-pm="hist">Lịch sử khóa / mở</button>'].join('');
      const reconDiff = rd ? (rd.listRow || []).filter(r => ['DIFF', 'MISSING_VOUCHER'].includes(r.result)).length + (rd.amisAt ? 0 : (rd.listRow || []).length) : null;
      const tabs = PTAB.filter(([k]) => k !== 'recon' || canRecon).map(([k, l]) => [k, l, k === 'cond' ? blockLeft : k === 'recon' ? reconDiff : k === 'periods' ? (d.listPeriod || []).length : ps.tab === 'adj' ? (d.listAdjustment || []).length : null, k === 'cond' || k === 'recon']);
      let body = '';
      if (ps.tab === 'cond') {
        body = (d.locked ? `<div class="notice ok acx-note">${I('key')}<div><b>${label(m)} đã khóa</b>${d.lockedBy ? ' – ' + esc(d.lockedBy) : ''}${d.lockedAt ? ' · ' + esc(U.dt(d.lockedAt)) : ''}.${d.unlockPending ? ' Đang có yêu cầu mở khóa chờ COO duyệt.' : ''}</div></div>` : '')
          + '<div class="acx-chead c4"><div>Điều kiện (theo thứ tự làm)</div><div>Hiện trạng</div><div>Ai làm</div><div></div></div>'
          + conds.map((c, i) => {
            const st = c.ok ? UI.tag('✓ Đạt', 'green') : c.severity === 'warn' ? UI.tag('⚠ Cảnh báo', 'orange') : UI.tag('⛔ Chặn', 'red');
            const acts = c.ok || d.locked ? '' : (c.code === 'AMIS_RECON' && canRecon ? '<button type="button" class="btn sm primary" data-ptab="recon">Đối chiếu AMIS ›</button>' : c.link ? `<a class="btn sm primary" href="${esc(c.link)}">${esc(c.actionLabel || 'Xem')} ›</a>` : '')
              + (c.assignRole && canAssign() && (isAcc || canLock) ? `<button type="button" class="btn sm" data-pas="${i}">Giao việc</button>` : '');
            return `<div class="acx-cause c4"><div>${st} <span class="acx-ct">${c.no || i + 1}. ${esc(c.title)}</span>${c.severity === 'warn' && !c.ok ? '<div class="small muted">Chưa khớp vẫn khóa được khi ghi lý do</div>' : ''}</div><div class="small">${esc(c.detail || '')}</div><div class="small">${esc(c.owner || '')}</div><div class="acx-acts">${acts || (c.ok ? '' : '<span class="small muted">chỉ xem</span>')}</div></div>`;
          }).join('');
      } else if (ps.tab === 'recon') {
        const canIn = rperm.edit !== false || rperm.imp !== false;
        body = !rd ? `<div class="muted small acx-pad">${esc((rx && rx.message) || 'Không tải được đối chiếu')}</div>`
          : `<div class="toolbar dl-tool"><span class="small">${rd.amisAt ? `Số AMIS: ${esc(rd.amisSource || '')} · ${esc(U.dt(rd.amisAt))}${rd.amisBy ? ' · ' + esc(rd.amisBy) : ''}` : 'Số AMIS: <b>chưa nhập</b>'}</span><span class="grow"></span>${canIn ? `<button type="button" class="btn" data-rt>${I('down')} Tải Excel mẫu</button><button type="button" class="btn primary" data-ri>${I('up')} Nhập sổ AMIS (Excel)</button>` : ''}</div>`
            + '<div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Chỉ tiêu</th><th class="num">Delicare</th><th class="num">AMIS</th><th class="num">Chênh</th><th>Kết quả</th><th>Việc cần làm</th></tr></thead><tbody>'
            + (rd.listRow || []).map(r => `<tr><td><b>${esc(r.title)}</b></td><td class="num">${rfmt(r, r.delicare)}</td><td class="num">${rfmt(r, r.amis)}</td><td class="num">${r.difference === null || r.difference === undefined ? '–' : (r.difference > 0 ? '+' : '') + rfmt(r, r.difference)}</td>`
              + `<td>${UI.tag(r.resultName || '', RCOLOR[r.result] || '')}</td><td class="small">${esc(r.reason || '')}${r.link ? ` <a class="lk" href="${esc(r.link)}">${esc(r.linkLabel || 'Xem')} ›</a>` : ''}</td></tr>`).join('')
            + '</tbody></table></div><div class="small muted acx-pad">Lệch do giá xuất (AMIS bình quân) chỉ để biết, không tính vào điều kiện khóa.</div>';
      } else if (ps.tab === 'periods') {
        const L = d.listPeriod || [];
        body = '<div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Kỳ</th><th>Trạng thái</th><th>Khóa bởi</th><th>Lúc</th><th></th></tr></thead><tbody>'
          + L.map(r => `<tr><td><button type="button" class="lk" data-pmo="${esc(r.month)}">${label(r.month).slice(6)}</button></td><td>${r.locked ? UI.tag('Đã khóa', 'green') : UI.tag('Đang mở', '')}${r.unlockPending ? ' ' + UI.tag('Chờ duyệt mở khóa', 'orange') : ''}</td><td>${esc(r.by || '–')}</td><td>${r.at ? esc(U.dt(r.at)) : '–'}</td><td>${r.locked && !r.unlockPending && canLock ? `<button type="button" class="btn sm" data-pun="${esc(r.month)}">Xin mở khóa</button>` : ''}</td></tr>`).join('')
          + '</tbody></table></div>';
      } else {
        const A = d.listAdjustment || [];
        body = (A.length ? '<div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Số điều chỉnh</th><th>Chứng từ gốc</th><th>Kỳ gốc</th><th>Lý do</th><th class="num">Giá trị</th><th>Ghi vào kỳ</th></tr></thead><tbody>'
          + A.map(a => `<tr><td><b>${esc(a.number)}</b></td><td>${esc((a.sourceNumber || '') + ' · ' + (a.sourceType || ''))}</td><td>${esc(a.sourceMonth)} (đã khóa)</td><td class="small">${esc(a.reason || '')}</td><td class="num">${a.difference !== null && a.difference !== undefined ? U.num(a.difference, 0) : '–'}</td><td>${esc(a.writeTo)}</td></tr>`).join('')
          + '</tbody></table></div>' : '<div class="empty acx-empty">Không có chứng từ điều chỉnh.</div>')
          + '<div class="small muted acx-pad">Tự lập khi nghiệp vụ của kỳ đã khóa bị sửa / hủy – nằm trong tab Sẵn sàng gửi của Chứng từ kế toán kỳ đang mở.</div>';
      }
      el.innerHTML = APP.header(f, perHtml(m) + pri + more, { noNote: true, noSub: true })
        + prog([step('', `<b>${U.num(passed)}</b>/${U.num(conds.length)} điều kiện đạt`), step('', `${label(m)}: <b>${d.ended ? 'đã kết thúc' : 'chưa kết thúc'}</b> · ${d.locked ? 'đã khóa' : 'đang mở'}`), step('', 'Người khóa: <b>Kế toán trưởng</b> · mở lại: COO duyệt')],
          [[conds.length ? passed / conds.length * 100 : 0, '#5F8A31']], `Hạn chốt sổ <b>${esc(U.date(d.dueDate))}</b> ${dueTag(d.dueDate, d.locked)}`)
        + (!canLock && isAcc && !d.locked ? `<div class="notice info">${I('help')}<div><b>Kế toán trưởng khóa kỳ</b>Bạn làm các điều kiện của Kế toán và nhập số AMIS.</div></div>` : '')
        + `<div class="card panel dl-card dl-in acx-card">${tabsHtml(tabs, ps.tab, 'ptab')}${body}</div>`;
      bindPer(el, rerender);
      const go = t => { ps.tab = t; history.replaceState(null, '', APP.href('acc-period?tab=' + t)); rerender(); };
      el.querySelectorAll('[data-ptab]').forEach(b => b.onclick = () => go(b.dataset.ptab));
      el.querySelectorAll('[data-pm]').forEach(b => b.onclick = () => b.dataset.pm === 'unlock' ? askUnlock(m, rerender) : go('periods'));
      el.querySelectorAll('[data-pun]').forEach(b => b.onclick = () => askUnlock(b.dataset.pun, rerender));
      el.querySelectorAll('[data-pmo]').forEach(b => b.onclick = () => { APP.accMonth = b.dataset.pmo; go('cond'); });
      el.querySelectorAll('[data-pas]').forEach(b => b.onclick = () => { const c = conds[+b.dataset.pas];
        assign({ title: `${c.title} – ${label(m).toLowerCase()}`, description: `${c.detail || ''}\nĐiều kiện chốt sổ tháng, hạn ${U.date(d.dueDate)}. Mở: ${c.link || '#/acc-period'}`, severity: 'WARN', sourceKey: `ACC-PERIOD:${m}:${c.code}`, sourceRoute: c.link || '' }, rerender); });
      const rt = el.querySelector('[data-rt]'); if (rt) rt.onclick = () => Store.download('AmisRecon/Template', { month: m });
      const ri = el.querySelector('[data-ri]'); if (ri) ri.onclick = () => enterAmis(rd, rerender);
      const lk = el.querySelector('[data-pl]');
      if (lk) lk.onclick = () => {
        const warn = conds.filter(c => !c.ok && c.severity === 'warn');
        UI.confirm(`Khóa kỳ kế toán <b>${label(m).toLowerCase()}</b>? Sau khi khóa, mọi hủy / đảo / sửa nghiệp vụ có ngày trong tháng bị chặn; mở lại phải COO duyệt.${warn.length ? `<br><br>Còn cảnh báo chưa đạt: <b>${warn.map(c => esc(c.title)).join('; ')}</b> – ghi lý do khóa.` : ''}`,
          note => Store.act('AccountingPeriod/Lock', { json: { month: m, reason: note || null } }).then(r => { if (r.ok) { UI.toast(msg(r, 'Đã khóa kỳ'), 'ok'); rerender(); } }),
          { input: warn.length ? 'Lý do khóa khi còn cảnh báo' : 'Ghi chú (tùy chọn)', required: warn.length > 0, ok: 'Khóa kỳ' });
      };
    });
  }
  APP.register('acc-period', period);

  // ---------- Danh mục › thẻ Mã AMIS: link #/sys-catalog?card=amis (link sửa của Chứng từ kế toán, D-201) → màn Khớp mã AMIS ----------
  const cat = APP.SCREENS['sys-catalog'];
  if (cat) APP.register('sys-catalog', (el, f, p) => {
    if (p && p.card === 'amis' && Store.perm('acc-amis-code').access !== false) { location.replace(APP.href('acc-amis-code')); return; }
    return cat(el, f, p);
  });
})();

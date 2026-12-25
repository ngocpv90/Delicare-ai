/* NAP-1.8 (D-222): màn "Nhập dữ liệu gốc" (sys-import) – bộ mẫu 23 bảng, 4 đợt. Mockup: docs/frontend-handoff/assets/nhap-du-lieu-goc/.
 * Hợp đồng API: docs/claude/NAP1_HOP_DONG.md (MasterImport/GetOverview · Check · GetBatch · GetRows · Confirm · Load · Submit · Approve · Return · Download · GetTemplate · GetReconcile · SaveBookValue · GetHistory).
 * Đường dẫn: #/sys-import[?tab=cross|his] · ?view=up · ?batch=<id> (kiểm tra / duyệt / kết quả theo trạng thái) · ?batch=<id>&view=rows (người duyệt xem toàn bộ dòng).
 * Quyền, nhãn môi trường, điều kiện gửi / nạp / duyệt đều do máy chủ trả – giao diện không tự suy.
 * Cuối tệp: hộp nhập Excel cũ còn dùng cho Nhân viên, máy chấm công (APP.importResult, APP.importMachine). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, SCREEN = 'sys-import';
  const LOADING = '<div class="imp-pad muted small">Đang tải…</div>';
  const n0 = v => U.num(v || 0);
  const when = v => (v ? U.date(String(v).slice(0, 10)).slice(0, 5) + ' ' + String(v).slice(11, 16) : '–');
  const params = () => Object.fromEntries(new URLSearchParams(location.hash.split('?')[1] || ''));
  const st = { ov: null, ctab: null, ctabOf: null, pg: {}, size: 50, result: null, busy: false };
  const HAS_APPROVAL = w => w >= 3;

  function style() {
    if (document.getElementById('impStyle')) return;
    const s = document.createElement('style'); s.id = 'impStyle';
    s.textContent = `
#content .imp-env{display:inline-flex;align-items:center;gap:6px;margin-left:10px;vertical-align:middle;font-size:13px;font-weight:600;padding:3px 10px;border-radius:999px;background:var(--net-orange-bg,#FFF1E3);color:var(--net-orange-t,#9A4205);border:1px solid #F0CFA8}
#content .imp-env.t{background:#F4F8FB;color:var(--net-blue-t,#2F5F8C);border-color:#D6E5F1}
#content .imp-next{display:flex;align-items:center;gap:14px;flex-wrap:wrap;padding:14px 16px;margin:0 0 12px;background:#fff;border:1px solid var(--net-line,#D5DCCB);border-radius:12px}
#content .imp-next .grow{flex:1 1 260px;min-width:0}#content .imp-next b.t{font-size:16px;color:var(--net-ink-strong,#1C2414);display:block}
#content .imp table.dt tbody tr.gh td{background:var(--net-head-bg,#F3F6EE);padding-top:9px;padding-bottom:9px}
#content .imp tr.gh .ghr{display:flex;align-items:center;gap:10px;flex-wrap:wrap}#content .imp tr.gh h3{margin:0;font-size:15px}
#content .imp-steps{display:flex;margin:0 0 14px;padding:0;list-style:none;border:1px solid var(--net-line,#D5DCCB);border-radius:12px;overflow:hidden;background:#fff}
#content .imp-steps li{flex:1 1 0;display:flex;align-items:center;gap:9px;padding:11px 14px;font-weight:600;color:var(--net-muted,#55625A);border-right:1px solid var(--net-line,#D5DCCB);min-width:0}
#content .imp-steps li:last-child{border-right:0}
#content .imp-steps i{flex:none;width:24px;height:24px;border-radius:50%;display:grid;place-items:center;font-style:normal;font-size:13px;background:#E9EEE1;color:var(--net-muted2,#45514A)}
#content .imp-steps li.on{background:var(--net-head-bg,#F3F6EE);color:var(--net-ink-strong,#1C2414)}#content .imp-steps li.on i{background:var(--net-fill,#4F6B1F);color:#fff}#content .imp-steps li.ok i{background:#DDE8CB;color:var(--net-green-t,#3F5A17)}
#content .imp-drop{display:flex;flex-direction:column;align-items:center;gap:8px;text-align:center;padding:38px 16px;border:2px dashed var(--net-input-line,#B9C2AE);border-radius:14px;background:#FAFBF7}
#content .imp-drop.over{border-color:var(--net-fill,#4F6B1F);background:var(--net-head-bg,#F3F6EE)}#content .imp-drop b{font-size:17px;color:var(--net-ink-strong,#1C2414)}
#content .imp-sum{display:grid;grid-template-columns:repeat(var(--n,5),minmax(0,1fr));border-bottom:1px solid var(--net-line,#D5DCCB)}
#content .imp-sum>div{padding:12px 16px;border-right:1px solid var(--net-line,#D5DCCB)}#content .imp-sum>div:last-child{border-right:0}
#content .imp-sum span{display:block;font-size:13px;color:var(--net-muted,#55625A)}#content .imp-sum b{font-size:22px;color:var(--net-ink-strong,#1C2414);font-weight:700}
#content .imp-sum .r b{color:var(--net-red-t,#A12B1F)}#content .imp-sum .o b{color:var(--net-orange-t,#A84A06)}
#content .imp-pad{padding:14px 16px}
#content .imp-foot{position:sticky;bottom:0;display:flex;gap:10px;align-items:center;flex-wrap:wrap;padding:12px 16px;background:#fff;border-top:1px solid var(--net-line,#D5DCCB);border-radius:0 0 14px 14px;z-index:3}
#content .imp-foot .grow{flex:1 1 200px}
#content .imp-why{display:flex;gap:6px;flex-wrap:wrap;align-items:center}#content .imp-why .input{min-width:210px;flex:1 1 210px}
#content .imp-old{text-decoration:line-through;color:var(--net-muted,#55625A)}
#content .imp-bar{height:10px;border-radius:99px;background:#E9EEE1;overflow:hidden}#content .imp-bar i{display:block;height:100%;width:35%;border-radius:99px;background:var(--net-fill,#4F6B1F);animation:impRun 1.4s ease-in-out infinite alternate}
@keyframes impRun{from{margin-left:0}to{margin-left:65%}}
@media(prefers-reduced-motion:reduce){#content .imp-bar i{animation:none;width:100%;opacity:.6}}
#content .imp-ok{background:var(--net-head-bg,#F3F6EE);border-color:#C9D8B0;margin-bottom:12px}
#content .imp .table.dt td{white-space:normal!important;max-width:none}
#content .imp .table.dt td.num{white-space:nowrap!important}
#content .imp button[disabled]{opacity:.55;cursor:not-allowed}
#content .imp .good{color:var(--net-green-t,#3F5A17)}#content .imp .bad{color:var(--net-red-t,#A12B1F)}#content .imp b.orange{color:var(--net-orange-t,#A84A06)}
#content .imp-empty{padding:34px 16px;text-align:center}
.imp-ck{display:flex;gap:10px;align-items:center;min-height:44px}
@media(max-width:820px){#content .imp-foot{position:static}#content .imp-steps li span{display:none}#content .imp-steps li.on span{display:inline}#content .imp-steps li{flex:0 1 auto}#content .imp-steps li.on{flex:1}}
@media(max-width:767.98px){#content .imp table.dt-card tr>td.dt-ti,#content .imp table.dt-card tr>td.wide{grid-column:1/-1}#content .imp table.dt-card tr.gh>td{grid-column:1/-1}#content .imp table.dt-card td[data-label=""]:empty{display:none}
#content .imp .table.dt.dt-card tr{grid-template-columns:minmax(0,1fr) auto}#content .imp .table.dt.dt-card tr>td{display:block}#content .imp .table.dt.dt-card tr>td:not(.num){grid-column:1/-1}
#content .imp .table.dt.dt-card tr>td[data-label]:not(.dt-ti)::before{display:inline;margin-right:7px;font-weight:400;max-width:none}#content .imp .table.dt.dt-card tr>td[data-label=""]::before{display:none}
#content .imp .table.dt.dt-card tr>td>div.small{display:inline;margin-left:6px}
#content .imp .table.dt.dt-card tr>td.num{grid-column:1}#content .imp .table.dt.dt-card tr>td.num+td.num{grid-column:2}
#content .imp .table.dt.dt-card tr.gh{background:var(--net-head-bg,#F3F6EE)}#content .imp .imp-why{margin-top:4px}#content .imp .imp-why .input{min-width:0;flex:1 1 150px}}
@media(max-width:600px){#content .imp-sum{grid-template-columns:repeat(2,minmax(0,1fr))}#content .imp-sum>div{border-bottom:1px solid var(--net-line,#D5DCCB)}#content .imp-env{margin:6px 0 0;display:flex;width:max-content}}`;
    document.head.appendChild(s);
  }

  // ------------------------------------------------------------------ khung dùng chung
  const tag = (c, t) => `<span class="tag ${c}">${t}</span>`;
  const td = (l, v, c) => `<td data-label="${l}" class="${c || ''}">${v}</td>`;
  // data-rc: thẻ điện thoại theo đúng mockup (tên trước, trạng thái có nhãn) – không để khung chung tự xếp lại vai trò cột.
  const tbl = (h, rows) => `<div class="table-wrap table-responsive"><table class="table dc-table dt dt-card" data-rc="1"><thead><tr>${h.map(x => `<th class="${x[1] || ''}">${x[0]}</th>`).join('')}</tr></thead><tbody>${rows}</tbody></table></div>`;
  const empty = (t, s) => `<div class="empty imp-empty"><b>${t}</b>${s ? `<div class="muted">${s}</div>` : ''}</div>`;
  const back = `<a class="btn" href="${APP.href(SCREEN)}">‹ Danh sách</a>`;
  function head(f, title, sub, act) {
    const box = document.createElement('div');
    box.innerHTML = APP.header(f, act || '', Object.assign({ noNote: true, title: title || f.name }, sub ? { sub } : { noSub: true }));
    const h1 = box.querySelector('h1'), o = st.ov;
    if (h1 && o && o.environmentLabel) h1.insertAdjacentHTML('beforeend', `<span class="imp-env ${o.isLive ? '' : 't'}">${esc(o.environmentLabel)}</span>`);
    const last = box.querySelector('.breadcrumb strong');
    if (title && last) last.outerHTML = `<a href="${APP.href(SCREEN)}">${esc(f.name)}</a><span>›</span><strong>${esc(title)}</strong>`;
    return box.innerHTML;
  }
  // Đợt 1, 2 không có bước Duyệt. n = bước đang ở; vượt quá số bước = xong hết.
  function steps(key, wave) {
    const L = [['up', 'Tải tệp lên'], ['chk', 'Kiểm tra']].concat(wave && !HAS_APPROVAL(wave) ? [] : [['apr', 'Duyệt']], [['run', 'Nạp']]);
    const at = key === 'done' ? L.length : L.findIndex(x => x[0] === key);
    return `<ol class="imp-steps">${L.map((x, i) => `<li class="${i < at ? 'ok' : i === at ? 'on' : ''}"${i === at ? ' aria-current="step"' : ''}><i>${i < at ? '✓' : i + 1}</i><span>${x[1]}</span></li>`).join('')}</ol>`;
  }
  const pager = (page, total) => {
    const pages = Math.max(1, Math.ceil(total / st.size)), from = total ? (page - 1) * st.size + 1 : 0, to = Math.min(page * st.size, total);
    const cnt = `<span class="dl-left"><span class="dl-cnt"><b>${n0(from)}–${n0(to)}</b> / ${n0(total)} dòng</span></span>`;
    if (pages < 2) return `<div class="pager dl-pager">${cnt}</div>`;
    const nums = Array.from({ length: pages }, (_, i) => i + 1).filter(p => p === 1 || p === pages || Math.abs(p - page) <= 1)
      .map((p, i, a) => (i && p - a[i - 1] > 1 ? '<span>…</span>' : '') + `<button data-pg="${p}" class="${p === page ? 'active' : ''}">${p}</button>`).join('');
    return `<div class="pager dl-pager">${cnt}<span class="pages"><button data-pg="${page - 1}" ${page <= 1 ? 'disabled' : ''} aria-label="Trang trước">‹</button>${nums}<button data-pg="${page + 1}" ${page >= pages ? 'disabled' : ''} aria-label="Trang sau">›</button></span></div>`;
  };
  const act = (path, form, opt) => Store.act('MasterImport/' + path, Object.assign({ form }, opt || {}));
  const msgOf = (r, d) => esc((r.res && r.res.responseMessage) || d);
  const alive = (el, id) => el.isConnected && APP.current === SCREEN && (params().batch || '') === (id || '');
  const failBox = m => `<div class="card panel empty">${esc(m || 'Không tải được dữ liệu')}<div class="mt"><button class="btn" data-retry>Tải lại</button></div></div>`;
  const bindRetry = el => { const b = el.querySelector('[data-retry]'); if (b) b.onclick = () => APP.refresh(); };

  APP.FN[SCREEN] = { extra: true, ph: 'P0', grp: 'Quản trị hệ thống', fn: 'Nhập dữ liệu gốc', id: SCREEN, name: 'Nhập dữ liệu gốc', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  APP.register(SCREEN, (el, f) => {
    f = Object.assign({}, f, { name: 'Nhập dữ liệu gốc' }); style();
    if (!Store.isLive) { el.innerHTML = APP.header(f, '', { noNote: true, noSub: true }) + '<div class="card panel empty">Màn này cần dữ liệu máy chủ.</div>'; return; }
    const p = params();
    if (!st.ov) el.innerHTML = APP.header(f, '', { noNote: true, noSub: true }) + `<div class="card panel">${LOADING}</div>`;
    Store.query('MasterImport/GetOverview').then(x => {
      if (!alive(el, p.batch)) return;
      if (!x.ok || !x.data) { el.innerHTML = APP.header(f, '', { noNote: true, noSub: true }) + failBox(x.message); return bindRetry(el); }
      st.ov = x.data;
      if (p.batch) return batchPage(el, f, p);
      if (p.view === 'up' && st.ov.canImport) return upPage(el, f);
      listPage(el, f, p);
    });
  });

  // ------------------------------------------------------------------ danh sách: Tiến độ nạp · Đối chiếu · Lịch sử nạp
  const waveName = w => `Đợt ${w.wave} · ${esc(w.name || '')}`;
  function nextBox() {
    const o = st.ov, w = (o.listWave || []).find(x => x.wave === o.currentWave), b = o.currentBatch;
    if (!o.initialLoadEnabled) return `<div class="imp-next"><div class="grow"><b class="t">Đã tắt nạp lần đầu</b><span class="muted">Không nạp được bảng giá, công thức, hợp đồng, giá suất và số đầu kỳ. Quản trị hệ thống bật lại khi cần.</span></div></div>`;
    if (!w) return '';
    if (b && b.status === 'PENDING') {
      const sent = `gửi ${when(b.submittedAt)}`;
      return b.canDecide
        ? `<div class="imp-next"><div class="grow"><b class="t">Đợt ${w.wave} đang chờ duyệt</b><span class="muted">${n0(b.totalRows)} dòng · ${n0(b.warnCount)} số cần xem kỹ · ${sent}</span></div><a class="btn primary" href="${APP.href(SCREEN + '?batch=' + b.batchId)}">Xem và duyệt</a></div>`
        : `<div class="imp-next"><div class="grow"><b class="t">Đợt ${w.wave} đang chờ người duyệt</b><span class="muted">Đã ${sent}. Chưa có dòng nào được ghi vào hệ thống.</span></div>${o.canImport ? `<a class="btn" href="${APP.href(SCREEN + '?batch=' + b.batchId)}">Xem lại tệp đã gửi</a>` : ''}</div>`;
    }
    if (!o.canImport && !(b && b.batchId)) return '';
    const left = b ? [b.errorCount ? n0(b.errorCount) + ' lỗi' : '', b.warnOpenCount ? n0(b.warnOpenCount) + ' số cần xác nhận' : ''].filter(Boolean).join(' và ') : '';
    const sub = b ? `Tệp tải lên ${when(b.uploadedAt)} ${b.status === 'RETURNED' ? 'bị trả lại' : b.status === 'RECHECK' ? 'phải kiểm tra lại' : left ? 'còn ' + left : HAS_APPROVAL(w.wave) ? 'đủ điều kiện gửi duyệt' : 'đủ điều kiện nạp'}`
      : w.wave === 4 ? 'Nhập sau khi kiểm kê kho buổi tối trước ngày chạy' : 'Chưa có tệp';
    return `<div class="imp-next"><div class="grow"><b class="t">Việc tiếp theo: Đợt ${w.wave} – ${esc(w.name || '')}</b><span class="muted">${sub}</span></div>${b ? `<a class="btn primary" href="${APP.href(SCREEN + '?batch=' + b.batchId)}">Mở kết quả kiểm tra</a>` : `<a class="btn primary" href="${APP.href(SCREEN + '?view=up')}">Tải tệp đợt ${w.wave}</a>`}</div>`;
  }
  const WAVE_TAG = { PENDING: ['orange', 'Chờ duyệt'], CHECKING: ['orange', 'Đang kiểm tra'], READY: ['', 'Chưa có tệp'], LOCKED: ['', 'Chờ đợt trước'], OFF: ['', 'Đã tắt nạp lần đầu'] };
  function progressHtml() {
    const dash = '<span class="muted">–</span>';
    return tbl([['Bảng dữ liệu'], ['Người nhập'], ['Trong tệp', 'num'], ['Đã nạp', 'num'], ['Trạng thái']], (st.ov.listWave || []).map(w => {
      const done = w.state === 'LOADED', t = WAVE_TAG[w.state] || ['', ''];
      return `<tr class="gh"><td colspan="5"><div class="ghr"><h3>${waveName(w)}</h3>${done ? tag('green', `Đã nạp ${n0(w.loadedRows)} dòng`) : t[1] ? tag(t[0], t[1]) : ''}<span class="small muted">${esc(w.need || '')}</span></div></td></tr>`
        + (w.listTable || []).map(r => {
          const state = done ? (r.fileRows === r.loadedRows ? '<span class="good">Khớp</span>' : tag('red', `Lệch ${n0(Math.abs(r.fileRows - r.loadedRows))}`))
            : r.errorCount || r.warnCount ? [r.errorCount ? tag('red', n0(r.errorCount) + ' lỗi') : '', r.warnCount ? tag('orange', n0(r.warnCount) + ' cần xác nhận') : ''].filter(Boolean).join(' ')
              : r.fileRows ? '<span class="good">Đạt kiểm tra</span>' : '<span class="muted">Chưa có tệp</span>';
          return `<tr>${td('Bảng', `<b>${esc(r.code)} · ${esc(r.name || '')}</b>`, 'dt-ti')}${td('Người nhập', esc(r.owner || '–'), 'small')}${td('Trong tệp', r.fileRows ? n0(r.fileRows) : dash, 'num')}${td('Đã nạp', r.loadedRows ? `<b>${n0(r.loadedRows)}</b>` : '<span class="muted">0</span>', 'num')}${td('Trạng thái', state)}</tr>`;
        }).join('');
    }).join(''));
  }
  const RES = { PASS: ['green', 'Đạt'], FAIL: ['red', 'Chưa đạt'], WAIT: ['', 'Chờ nạp'] };
  function crossHtml(d) {
    return `<div class="imp-pad"><div class="notice info"><div><b>Mọi dòng phải đạt trước khi mở cho người dùng</b><div class="small">Hệ thống tự đếm lại từ dữ liệu đã nạp, không lấy số trong tệp.</div></div></div></div>`
      + tbl([['Kiểm tra'], ['Yêu cầu'], ['Hiện tại', 'num'], ['Kết quả'], ['']], (d.listRow || []).map((r, i) => {
        const t = RES[r.result] || RES.WAIT, det = (r.listDetail || []).length;
        const btn = [r.code === 'OPENING_VALUE' ? `<button class="btn sm" data-book>${d.bookValue == null ? 'Nhập số kế toán' : 'Sửa số kế toán'}</button>` : '', det && r.result === 'FAIL' ? `<button class="btn sm" data-det="${i}">Xem ${n0(det)} dòng</button>` : ''].filter(Boolean).join(' ');
        return `<tr>${td('Kiểm tra', `<b>${esc(r.name || '')}</b>`, 'dt-ti')}${td('Yêu cầu', esc(r.requirement || ''), 'small')}${td('Hiện tại', esc(r.current || '–'), 'num')}${td('Kết quả', tag(t[0], t[1]))}${td('', btn)}</tr>`;
      }).join(''));
  }
  const HIS = { LOADED: ['green', 'Đã nạp'], PENDING: ['orange', 'Chờ duyệt'], CHECKED: ['orange', 'Đang kiểm tra'], RETURNED: ['orange', 'Bị trả lại'], RECHECK: ['orange', 'Phải kiểm tra lại'], REPLACED: ['', 'Đã thay tệp khác'] };
  function historyHtml(list) {
    if (!list.length) return empty('Chưa có lần nạp nào');
    return tbl([['Lúc'], ['Nội dung'], ['Số dòng', 'num'], ['Kết quả'], ['Người nạp'], ['Người duyệt'], ['']], list.map(h => {
      const t = HIS[h.status] || ['', '–'], bad = h.errorCount && h.status === 'REPLACED';   // còn đang mở = Đang kiểm tra; đã thay tệp khác mà còn lỗi = Không nạp
      return `<tr>${td('Lúc', `<b>${when(h.at)}</b>`, 'dt-ti')}${td('Nội dung', 'Đợt ' + esc(h.wave))}${td('Số dòng', n0(h.totalRows), 'num')}${td('Kết quả', bad ? tag('red', `Không nạp – ${n0(h.errorCount)} lỗi`) : tag(t[0], t[1]))}${td('Người nạp', esc(h.uploadedByName || '–'), 'small')}${td('Người duyệt', h.approvedByName ? esc(h.approvedByName) : h.needsApproval ? '–' : 'Không cần duyệt', 'small')}${td('', h.canDownload ? `<button class="btn sm" data-dl="${esc(h.batchId)}">Tải tệp</button>` : '')}</tr>`;
    }).join(''));
  }
  function listPage(el, f, p) {
    st.ctab = null;
    const o = st.ov, cross = o.canImport || o.canApprove, tab = p.tab === 'his' ? 'his' : p.tab === 'cross' && cross ? 'cross' : 'todo';
    const sub = `${n0(o.loadedTableCount)} / ${n0(o.totalTableCount)} bảng đã nạp${o.goLiveDate ? ` · phục vụ đầu tiên <b>${U.date(o.goLiveDate)}</b>` : ''}`;
    const tabs = [['todo', 'Tiến độ nạp']].concat(cross ? [['cross', 'Đối chiếu']] : [], [['his', 'Lịch sử nạp']]);
    el.innerHTML = `<div class="imp">${head(f, '', sub, (o.canImport ? `<a class="btn primary" href="${APP.href(SCREEN + '?view=up')}">Tải tệp lên</a>` : '') + '<button class="btn" id="impTpl">Tải bộ mẫu</button>')}${nextBox()}
      <div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist">${tabs.map(t => `<button type="button" role="tab" class="tab ${tab === t[0] ? 'active' : ''}" aria-selected="${tab === t[0]}" data-tab="${t[0]}">${t[1]}<span class="dl-c ${t[0] === 'cross' ? 'w' : ''} hide" data-c="${t[0]}"></span></button>`).join('')}</div><div id="impBody">${tab === 'todo' ? progressHtml() : LOADING}</div></div></div>`;
    const body = el.querySelector('#impBody'), here = () => el.isConnected && body.isConnected;
    const count = (k, v) => { const c = el.querySelector(`[data-c="${k}"]`); if (c && v) { c.textContent = n0(v); c.classList.remove('hide'); } };
    el.querySelectorAll('[data-tab]').forEach(b => b.onclick = () => { if (b.dataset.tab !== tab) APP.go(SCREEN + (b.dataset.tab === 'todo' ? '' : '?tab=' + b.dataset.tab)); });
    el.querySelector('#impTpl').onclick = () => Store.download('MasterImport/GetTemplate').then(r => { if (r.ok) UI.toast('Đã tải ' + esc(r.fileName || 'bộ mẫu'), 'ok'); });
    if (cross) Store.query('MasterImport/GetReconcile').then(x => {
      if (!here()) return;
      if (x.ok && x.data) count('cross', x.data.failedCount);
      if (tab !== 'cross') return;
      if (!x.ok || !x.data) { body.innerHTML = failBox(x.message); return bindRetry(body); }
      body.innerHTML = crossHtml(x.data);
      body.querySelectorAll('[data-det]').forEach(b => b.onclick = () => {
        const r = x.data.listRow[+b.dataset.det], L = r.listDetail || [];
        UI.modal({ title: esc(r.name || ''), size: 'md', body: `<ul class="m-0">${L.map(t => `<li>${esc(t)}</li>`).join('')}</ul>${L.length >= 200 ? '<p class="small muted mt">Hiện 200 dòng đầu.</p>' : ''}`, foot: '<button class="btn" data-close>Đóng</button>' });
      });
      const bk = body.querySelector('[data-book]'); if (bk) bk.onclick = () => bookDlg(x.data);
    });
    Store.query('MasterImport/GetHistory').then(x => {
      if (!here()) return;
      if (x.ok) count('his', x.list.length);
      if (tab !== 'his') return;
      if (!x.ok) { body.innerHTML = failBox(x.message); return bindRetry(body); }
      body.innerHTML = historyHtml(x.list);
      body.querySelectorAll('[data-dl]').forEach(b => b.onclick = () => Store.download('MasterImport/Download', { batchId: b.dataset.dl }));
    });
  }
  function bookDlg(d) {
    UI.modal({ title: 'Giá trị tồn kho trên sổ kế toán', size: 'sm',
      body: `<div class="field"><label for="bkV">Số tiền (đ) <span class="req">*</span></label><input class="input" id="bkV" inputmode="numeric" value="${d.bookValue == null ? '' : n0(d.bookValue)}"></div><div class="field"><label for="bkN">Ghi chú</label><input class="input" id="bkN" maxlength="300" value="${esc(d.bookValueNote || '')}" placeholder="vd: số dư tài khoản 152 ngày 27/12"></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="bkOk">Lưu</button>',
      onMount: (m, close) => {
        const v = m.querySelector('#bkV');
        v.oninput = () => { const s = v.value.replace(/\D/g, ''); v.value = s ? U.num(+s) : ''; };
        m.querySelector('#bkOk').onclick = () => {
          const s = v.value.replace(/\D/g, ''); if (!s) { v.focus(); return UI.toast('Nhập số tiền trên sổ kế toán', 'err'); }
          act('SaveBookValue', { Amount: s, Note: m.querySelector('#bkN').value.trim() }).then(r => { if (!r.ok) return; close(); UI.toast('Đã lưu số kế toán', 'ok'); APP.refresh(); });
        };
      } });
  }

  // ------------------------------------------------------------------ tải tệp lên
  function pickFile(file, onDone) {
    const mb = (st.ov && st.ov.maxFileMb) || 20;
    if (!file || st.busy) return;
    if (!/\.xlsx$/i.test(file.name)) return UI.toast('Chỉ nhận tệp .xlsx của bộ mẫu DELICARE', 'err');
    if (file.size > mb * 1048576) return UI.toast(`Tệp lớn hơn ${mb} MB`, 'err');
    const fd = new FormData(); fd.append('File', file);
    st.busy = true; onDone(true);
    Store.act('MasterImport/Check', { json: fd }).then(r => {
      st.busy = false; onDone(false, r.ok ? '' : r.message || 'Chưa kiểm tra được tệp');
      if (!r.ok || !r.data) return;
      st.ctab = null; st.pg = {};
      UI.toast(r.data.errorCount ? `Đã kiểm tra tệp: ${n0(r.data.errorCount)} lỗi` : 'Đã kiểm tra tệp: 0 lỗi', r.data.errorCount ? 'warn' : 'ok');
      if (params().batch === r.data.batchId) APP.refresh(); else APP.go(SCREEN + '?batch=' + r.data.batchId);
    });
  }
  function upPage(el, f) {
    el.innerHTML = `<div class="imp">${head(f, 'Tải tệp lên', '')}${steps('up', st.ov.currentWave)}<div class="card panel"><div class="imp-pad"><div class="imp-drop" id="impDrop"><b>Thả tệp Excel vào đây</b><span class="muted" id="impHint">Dùng bộ mẫu DELICARE, dạng .xlsx, tối đa ${n0(st.ov.maxFileMb || 20)} MB</span><button class="btn primary" id="impPick">Chọn tệp</button><input type="file" id="impFile" hidden accept=".xlsx"></div>
      <div class="notice info" style="margin-top:14px"><div><b>Bước này chỉ kiểm tra, chưa ghi gì vào hệ thống</b><div class="small">Hệ thống tự nhận bảng nào có dữ liệu và thuộc đợt nào. Bảng để trống được bỏ qua. Dòng ví dụ không được nạp.</div></div></div></div></div></div>`;
    const drop = el.querySelector('#impDrop'), inp = el.querySelector('#impFile'), btn = el.querySelector('#impPick'), hint = el.querySelector('#impHint'), txt = hint.textContent;
    const go = file => pickFile(file, (on, why) => { if (!drop.isConnected) return; btn.disabled = on; btn.textContent = on ? 'Đang kiểm tra…' : 'Chọn tệp'; hint.textContent = on ? file.name : why ? file.name + ': ' + why : txt; hint.style.color = why ? 'var(--red)' : ''; });
    btn.onclick = () => inp.click();
    inp.onchange = () => { const x = inp.files && inp.files[0]; inp.value = ''; go(x); };
    drop.ondragover = e => { e.preventDefault(); drop.classList.add('over'); };
    drop.ondragleave = () => drop.classList.remove('over');
    drop.ondrop = e => { e.preventDefault(); drop.classList.remove('over'); go(e.dataTransfer.files && e.dataTransfer.files[0]); };
  }

  // ------------------------------------------------------------------ một lần nạp: kiểm tra · duyệt · kết quả
  function batchPage(el, f, p) {
    if (!el.querySelector('.imp-steps')) el.innerHTML = `<div class="imp">${head(f, 'Kiểm tra tệp', '', back)}<div class="card panel">${LOADING}</div></div>`;
    Store.query('MasterImport/GetBatch', { batchId: p.batch }).then(x => {
      if (!alive(el, p.batch)) return;
      if (!x.ok || !x.data) { el.innerHTML = `<div class="imp">${head(f, 'Kiểm tra tệp', '', back)}${failBox(x.message)}</div>`; return bindRetry(el); }
      const b = x.data;
      if (b.status === 'LOADED') return donePage(el, f, b);
      if (b.status === 'PENDING' && b.canDecide && p.view !== 'rows') return decidePage(el, f, b);
      checkPage(el, f, b);
    });
  }
  const sumBox = L => `<div class="imp-sum" style="--n:${L.length}">${L.map(x => `<div class="${x[2] || ''}"><span>${x[0]}</span><b>${x[1]}</b></div>`).join('')}</div>`;
  const notes = b => (b.listNote || []).length ? `<div class="notice info" style="margin-bottom:12px"><div>${b.listNote.map(esc).join('<br>')}</div></div>` : '';
  const where = r => `<b>${esc(r.table)} ${esc(r.tableName || '')}</b><div class="small muted">Dòng ${n0(r.row)}${r.group === 'ERROR' && r.column ? ` · cột ${esc(r.column)}` : ''}</div>`;
  const GROUP = { err: 'ERROR', warn: 'WARN', add: 'ADD', edit: 'EDIT' };
  const ROWS = {
    err: L => tbl([['Bảng · dòng'], ['Dữ liệu'], ['Giá trị trong tệp'], ['Lỗi'], ['Cách sửa']], L.map(r => `<tr>${td('Bảng', where(r), 'dt-ti')}${td('Dữ liệu', esc(r.subject || '–'))}${td('Trong tệp', `<b class="bad">${esc(r.value == null || r.value === '' ? '(trống)' : r.value)}</b>`)}${td('Lỗi', esc(r.message || ''), 'wide')}${td('Cách sửa', esc(r.fix || ''), 'wide')}</tr>`).join('')),
    warn: (L, ro) => tbl([['Bảng · dòng'], ['Dữ liệu'], ['Giá trị trong tệp'], ['Vì sao cần xem'], ['Xác nhận']], L.map((r, i) => `<tr>${td('Bảng', where(r), 'dt-ti')}${td('Dữ liệu', esc(r.subject || '–'))}${td('Trong tệp', `<b class="orange">${esc(r.value || '–')}</b>`)}${td('Vì sao', esc(r.message || ''), 'wide')}${td('Xác nhận', r.reason
      ? `${tag('green', 'Giữ số này')}<div class="small muted">${esc(r.reason)}${r.reasonByName ? ' · ' + esc(r.reasonByName) : ''}</div>${ro ? '' : `<button class="btn xs" data-unk="${i}">Đổi lại</button>`}`
      : ro ? '<span class="muted">Chưa xác nhận</span>' : `<div class="imp-why"><input class="input" data-why="${i}" maxlength="500" aria-label="Lý do giữ số ở dòng ${esc(r.row)}" placeholder="Lý do số này đúng"><button class="btn sm" data-keep="${i}">Giữ số này</button></div>`, 'wide')}</tr>`).join('')),
    add: L => tbl([['Bảng'], ['Mã'], ['Nội dung sẽ ghi']], L.map(r => `<tr>${td('Bảng', `<b>${esc(r.table)} ${esc(r.tableName || '')}</b>`, 'dt-ti')}${td('Mã', esc(r.subject || '–'))}${td('Nội dung', esc(r.message || r.value || ''), 'wide')}</tr>`).join('')),
    edit: L => tbl([['Bảng · mã'], ['Cột'], ['Đang có trong hệ thống'], ['Trong tệp']], L.map(r => `<tr>${td('Bảng', `<b>${esc(r.table)} ${esc(r.tableName || '')}</b><div class="small muted">${esc(r.subject || '')}</div>`, 'dt-ti')}${td('Cột', esc((r.column || '').replace(/\s*\*$/, '')))}${td('Đang có', `<span class="imp-old">${esc(r.oldValue || '(trống)')}</span>`)}${td('Trong tệp', `<b>${esc(r.value || '(trống)')}</b>`)}</tr>`).join('')),
  };
  const NONE = { err: ['Không còn lỗi', 'Xem tiếp phần Cần xác nhận.'], warn: ['Không có số nào cần xác nhận', ''], add: ['Không có dòng thêm mới', ''], edit: ['Không có dòng sửa', ''] };
  function checkPage(el, f, b) {
    if (st.ctabOf !== b.batchId || !st.ctab) { st.ctabOf = b.batchId; st.ctab = b.errorCount ? 'err' : b.warnCount ? 'warn' : 'add'; st.pg = {}; }
    const ro = b.status === 'PENDING' || b.status === 'REPLACED' || !st.ov.canImport;
    const apr = HAS_APPROVAL(b.wave), T = [['err', 'Lỗi phải sửa', b.errorCount], ['warn', 'Cần xác nhận', b.warnCount], ['add', 'Sẽ thêm mới', b.addCount], ['edit', 'Sẽ sửa', b.editCount]];
    const msg = b.errorCount ? `Còn ${n0(b.errorCount)} lỗi. Sửa trong Excel rồi tải tệp lên lại, chưa dòng nào được ghi.` : b.warnOpenCount ? `Còn ${n0(b.warnOpenCount)} số cần xác nhận.` : apr ? (b.canSubmit ? 'Đủ điều kiện gửi duyệt.' : 'Tệp đạt kiểm tra nhưng chưa gửi duyệt được. Đợt trước phải nạp xong.') : (b.canLoad ? 'Đủ điều kiện nạp.' : 'Tệp đạt kiểm tra nhưng chưa nạp được. Đợt trước phải nạp xong.');
    el.innerHTML = `<div class="imp">${head(f, `Kiểm tra tệp đợt ${b.wave}`, `${esc(b.fileName || '')} · tải lên ${when(b.uploadedAt)}`, back)}${steps('chk', b.wave)}
      ${b.status === 'RETURNED' ? `<div class="notice danger" style="margin-bottom:12px"><div><b>Người duyệt trả lại${b.decidedByName ? ' – ' + esc(b.decidedByName) : ''}</b><div class="small">${esc(b.returnReason || '')}</div></div></div>` : ''}
      ${b.status === 'RECHECK' ? `<div class="notice danger" style="margin-bottom:12px"><div><b>Dữ liệu hệ thống đã đổi, chưa ghi dòng nào</b><div class="small">${esc(b.returnReason || 'Xem lại các dòng bên dưới.')}</div></div></div>` : ''}
      ${b.status === 'PENDING' ? `<div class="notice info" style="margin-bottom:12px"><div>Đã gửi duyệt ${when(b.submittedAt)}. Chưa dòng nào được ghi.</div></div>` : b.status === 'REPLACED' ? '<div class="notice info" style="margin-bottom:12px"><div>Tệp này đã được thay bằng tệp mới hơn.</div></div>' : ''}${notes(b)}
      <div class="card panel dl-card dl-in">${sumBox([['Dòng trong tệp', n0(b.totalRows)], ['Lỗi phải sửa', n0(b.errorCount), b.errorCount ? 'r' : ''], ['Cần xác nhận', n0(b.warnOpenCount), b.warnOpenCount ? 'o' : ''], ['Sẽ thêm mới', n0(b.addCount)], ['Sẽ sửa', n0(b.editCount)]])}
      <div class="tabs dl-tabs" role="tablist">${T.map(t => `<button type="button" role="tab" class="tab ${st.ctab === t[0] ? 'active' : ''}" aria-selected="${st.ctab === t[0]}" data-ctab="${t[0]}">${t[1]}<span class="dl-c ${t[0] === 'err' || t[0] === 'warn' ? 'w' : ''}">${n0(t[2])}</span></button>`).join('')}</div><div id="impRows">${LOADING}</div>
      ${ro ? '' : `<div class="imp-foot"><span class="grow" role="status">${msg}</span><button class="btn" id="impRe">Tải tệp đã sửa</button><input type="file" id="impFile" hidden accept=".xlsx"><button class="btn primary" id="impGo" ${(apr ? b.canSubmit : b.canLoad) ? '' : 'disabled'}>${apr ? 'Gửi duyệt' : `Nạp ${n0(b.totalRows)} dòng`}</button></div>`}</div></div>`;
    el.querySelectorAll('[data-ctab]').forEach(t => t.onclick = () => { st.ctab = t.dataset.ctab; checkPage(el, f, b); });
    const box = el.querySelector('#impRows'), tab = st.ctab, page = st.pg[tab] || 1;
    Store.query('MasterImport/GetRows', { batchId: b.batchId, group: GROUP[tab], page, pageSize: st.size }).then(x => {
      if (!box.isConnected) return;
      if (!x.ok) { box.innerHTML = failBox(x.message); return bindRetry(box); }
      const L = x.list || [], total = (x.res && x.res.totalRecords) || L.length;
      box.innerHTML = L.length ? ROWS[tab](L, ro) + (total > L.length || tab === 'add' ? pager(page, total) : '') : empty(...(tab === 'err' && !b.warnCount ? ['Không còn lỗi', ''] : NONE[tab]));
      box.querySelectorAll('[data-pg]').forEach(z => z.onclick = () => { st.pg[tab] = +z.dataset.pg; checkPage(el, f, b); });
      const save = (r, reason, btn) => { if (btn) btn.disabled = true; act('Confirm', { BatchId: b.batchId, Key: r.key, Reason: reason }).then(z => { if (z.ok && z.data) return el.isConnected && checkPage(el, f, z.data); if (btn) btn.disabled = false; }); };
      const keep = i => { const inp = box.querySelector(`[data-why="${i}"]`), v = inp.value.trim(); if (v.length < 5) { inp.focus(); return UI.toast('Ghi lý do (ít nhất 5 ký tự) trước khi giữ số này', 'err'); } save(L[i], v, box.querySelector(`[data-keep="${i}"]`)); };
      box.querySelectorAll('[data-keep]').forEach(z => z.onclick = () => keep(+z.dataset.keep));
      box.querySelectorAll('[data-why]').forEach(z => z.onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); keep(+z.dataset.why); } });
      box.querySelectorAll('[data-unk]').forEach(z => z.onclick = () => save(L[+z.dataset.unk], '', z));
    });
    const re = el.querySelector('#impRe'), inp = el.querySelector('#impFile'), go = el.querySelector('#impGo');
    if (re) { re.onclick = () => inp.click(); inp.onchange = () => { const x = inp.files && inp.files[0]; inp.value = ''; pickFile(x, on => { if (!re.isConnected) return; re.disabled = on; re.textContent = on ? 'Đang kiểm tra…' : 'Tải tệp đã sửa'; }); }; }
    if (go) go.onclick = () => {
      if (!apr) return loadDlg(el, f, b, 'Load');
      go.disabled = true;
      act('Submit', { BatchId: b.batchId }).then(r => { if (!r.ok) { go.disabled = false; return; } UI.toast(msgOf(r, 'Đã gửi duyệt'), 'ok'); APP.go(SCREEN); });
    };
  }
  const fileRows = (b, c) => ((b.listTable || []).find(t => t.code === c) || {}).fileRows || 0;
  function decidePage(el, f, b) {
    const S = b.wave === 3
      ? [['Tổng số dòng', n0(b.totalRows)], ['Món · dòng công thức', `${n0(fileRows(b, '15'))} · ${n0(fileRows(b, '16'))}`], ['Giá NCC', n0(fileRows(b, '13'))], ['Khách · hợp đồng', `${n0(fileRows(b, '17'))} · ${n0(fileRows(b, '20'))}`]]
      : [['Tổng số dòng', n0(b.totalRows)], ['Dòng tồn kho', n0(fileRows(b, '22'))], ['Dòng khay, hộp', n0(fileRows(b, '23'))]];
    el.innerHTML = `<div class="imp">${head(f, `Duyệt đợt ${b.wave}`, `${esc(b.uploadedByName || '')} gửi ${when(b.submittedAt)}`, back)}${steps('apr', b.wave)}${notes(b)}
      <div class="card panel dl-card">${sumBox(S.concat([['Số cần xem kỹ', n0(b.warnCount), b.warnCount ? 'o' : '']]))}
      ${b.warnCount ? `<div class="imp-pad"><h3 style="margin:0 0 4px">${n0(b.warnCount)} số khác thường</h3><p class="muted" style="margin:0">Bộ phận nhập đã xác nhận đúng và ghi lý do. Xem kỹ từng số trước khi duyệt.</p></div><div id="impRows">${LOADING}</div>` : empty('Không có số khác thường')}
      <div class="imp-foot"><span class="grow">Duyệt xong hệ thống mới ghi. Nếu một dòng lỗi thì cả đợt không ghi.</span><a class="btn" href="${APP.href(SCREEN + '?batch=' + b.batchId + '&view=rows')}">Xem toàn bộ dòng</a><button class="btn danger" id="impRet">Trả lại</button><button class="btn primary" id="impOk">Duyệt và nạp ${n0(b.totalRows)} dòng</button></div></div></div>`;
    const box = el.querySelector('#impRows'); let page = 1;
    const load = () => box && Store.query('MasterImport/GetRows', { batchId: b.batchId, group: 'WARN', page, pageSize: st.size }).then(x => {
      if (!box.isConnected) return;
      if (!x.ok) { box.innerHTML = failBox(x.message); return bindRetry(box); }
      const L = x.list || [], total = (x.res && x.res.totalRecords) || L.length;
      box.innerHTML = tbl([['Dữ liệu'], ['Giá trị'], ['Vì sao khác thường'], ['Lý do giữ']], L.map(r => `<tr>${td('Dữ liệu', `<b>${esc(r.subject || '–')}</b><div class="small muted">${esc(r.table)} ${esc(r.tableName || '')} · dòng ${n0(r.row)}</div>`, 'dt-ti')}${td('Giá trị', `<b class="orange">${esc(r.value || '–')}</b>`)}${td('Vì sao', esc(r.message || ''), 'wide')}${td('Lý do', esc(r.reason || '–'), 'wide')}</tr>`).join('')) + (total > L.length ? pager(page, total) : '');
      box.querySelectorAll('[data-pg]').forEach(z => z.onclick = () => { page = +z.dataset.pg; load(); });
    });
    load();
    el.querySelector('#impRet').onclick = () => UI.confirm(`Trả lại đợt ${b.wave} cho người nạp? Chưa dòng nào được ghi.`, v => act('Return', { BatchId: b.batchId, Reason: v }).then(r => { if (!r.ok) return; UI.toast(msgOf(r, 'Đã trả lại'), 'ok'); APP.go(SCREEN); }),
      { title: `Trả lại đợt ${b.wave}`, input: 'Lý do trả lại', required: true, danger: true, ok: 'Trả lại', placeholder: 'vd: sa tế 1 lọ mỗi suất là quá nhiều, kiểm lại' });
    el.querySelector('#impOk').onclick = () => loadDlg(el, f, b, 'Approve');
  }
  // Nạp (đợt 1, 2) / Duyệt và nạp (đợt 3, 4): bắt buộc đánh dấu đã sao lưu; máy chủ kiểm lại.
  function loadDlg(el, f, b, action) {
    const env = (st.ov.environmentLabel || 'hệ thống'), low = env.charAt(0).toLowerCase() + env.slice(1);
    UI.modal({ title: `Nạp ${n0(b.totalRows)} dòng vào ${esc(low)}?`, size: 'sm',
      body: `${b.wave === 3 ? '<p style="margin:0 0 12px">Công thức được khóa và hợp đồng có hiệu lực ngay sau khi nạp.</p>' : b.wave === 4 ? '<p style="margin:0 0 12px">Tồn đầu kỳ được ghi vào sổ kho. Đợt này chỉ nạp được một lần.</p>' : ''}<label class="imp-ck"><input type="checkbox" id="impBk"> Đã sao lưu cơ sở dữ liệu trước đợt này</label>`,
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="impRun">${action === 'Approve' ? 'Duyệt và nạp' : 'Nạp'}</button>`,
      onMount: (m, close) => m.querySelector('#impRun').onclick = () => {
        if (!m.querySelector('#impBk').checked) return UI.toast('Đánh dấu đã sao lưu trước khi nạp', 'err');
        close(); run(el, f, b, action);
      } });
  }
  function run(el, f, b, action) {
    if (st.busy) return; st.busy = true;
    el.innerHTML = `<div class="imp">${head(f, `Nạp đợt ${b.wave}`, '')}${steps('run', b.wave)}<div class="card panel"><div class="imp-pad"><h3 style="margin:0 0 8px" role="status">Đang nạp ${n0(b.totalRows)} dòng…</h3><div class="imp-bar" role="progressbar" aria-label="Đang nạp"><i></i></div><p class="muted" style="margin:10px 0 0">Có thể mất vài phút. Giữ màn này mở tới khi xong, không bấm nạp lại.</p></div></div></div>`;
    act(action, { BatchId: b.batchId, BackedUp: true }).then(r => {
      st.busy = false; const d = r.data;
      if (!r.ok || !d || !d.loaded) { if (r.ok) UI.toast(msgOf(r, 'Chưa nạp được, chưa dòng nào được ghi'), 'err'); st.ctab = null; return el.isConnected && APP.refresh(); }
      st.result = d;
      if (alive(el, b.batchId)) APP.refresh(); else UI.toast(`Đã nạp xong đợt ${b.wave}`, 'ok');
    });
  }
  function donePage(el, f, b) {
    const d = st.result && st.result.batchId === b.batchId ? st.result : null;
    const rows = d && (d.listTable || []).length ? d.listTable.map(t => ({ c: t.table, n: t.name, file: t.fileRows, db: t.dbRows })) : (b.listTable || []).map(t => ({ c: t.code, n: t.name, file: t.fileRows, db: t.loadedRows }));
    const by = d ? d.approvedByName : HAS_APPROVAL(b.wave) ? b.decidedByName : null, at = (d && d.loadedAt) || b.decidedAt;
    const cross = st.ov.canImport || st.ov.canApprove;
    el.innerHTML = `<div class="imp">${head(f, `Kết quả nạp đợt ${b.wave}`, '', back)}${steps('done', b.wave)}<div class="notice imp-ok"><div><b>Đã nạp đủ ${n0(b.totalRows)} dòng, 0 dòng lỗi</b><div class="small">${[at ? when(at) : '', 'nạp: ' + esc((d && d.loadedByName) || b.uploadedByName || '–'), by ? 'duyệt: ' + esc(by) : ''].filter(Boolean).join(' · ')}</div></div></div>${notes(d && (d.listNote || []).length ? d : b)}
      <div class="card panel dl-card">${tbl([['Bảng dữ liệu'], ['Trong tệp', 'num'], ['Đếm lại trong hệ thống', 'num'], ['Kết quả']], rows.map(r => `<tr>${td('Bảng', `<b>${esc(r.c)} · ${esc(r.n || '')}</b>`, 'dt-ti')}${td('Trong tệp', n0(r.file), 'num')}${td('Trong hệ thống', n0(r.db), 'num')}${td('Kết quả', r.file === r.db ? '<span class="good">Khớp</span>' : tag('red', `Lệch ${n0(Math.abs(r.file - r.db))}`))}</tr>`).join(''))}
      <div class="imp-foot"><span class="grow" id="impLeft"></span><a class="btn primary" href="${APP.href(SCREEN + (cross ? '?tab=cross' : ''))}">${cross ? 'Mở phần Đối chiếu' : 'Về danh sách'}</a></div></div></div>`;
    if (cross) Store.query('MasterImport/GetReconcile').then(x => { const s = el.querySelector('#impLeft'); if (s && x.ok && x.data) s.textContent = x.data.failedCount ? `Còn ${n0(x.data.failedCount)} mục đối chiếu chưa đạt.` : 'Mọi mục đối chiếu đã có số liệu đều đạt.'; });
  }

  // ------------------------------------------------------------------ hộp nhập Excel theo từng màn (giữ): Nhân viên, máy chấm công – ImportExcel/GetTemplate · Import
  APP.importResult = (title, d) => {
    const errs = (d && d.listError) || [], ns = (d && d.listNote) || [];
    UI.modal({ title: 'Kết quả nạp – ' + title, size: 'lg', body: `<div style="display:grid;grid-template-columns:repeat(auto-fit,minmax(120px,1fr));gap:12px">${[['Số dòng đọc', d.totalRows], ['Thêm mới', d.inserted], ['Cập nhật', d.updated], ['Bỏ qua (không đổi)', d.skipped], ['Dòng lỗi', errs.length]].map(([k, v]) => `<div><span class="muted small">${k}</span><div><b>${esc(v == null ? 0 : v)}</b></div></div>`).join('')}</div>`
      + (ns.length ? `<div class="mt"><b>Ghi chú</b><ul>${ns.map(n => `<li>${esc(n)}</li>`).join('')}</ul></div>` : '')
      + (errs.length ? `<div class="mt"><b>Dòng lỗi (bị bỏ qua – sửa trong file rồi nạp lại)</b><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Dòng</th><th>Lý do</th></tr></thead><tbody>${errs.map(e => `<tr><td>${esc(e.row)}</td><td>${esc(e.message)}</td></tr>`).join('')}</tbody></table></div></div>` : '') });
  };
  /** NAP-1.8: dữ liệu máy chấm công nhập tại màn Chấm công (chuyển từ sys-import). */
  APP.importMachine = onDone => UI.modal({ title: 'Nhập dữ liệu máy chấm công', size: 'md',
    body: '<p style="margin-top:0">Mỗi dòng là một lần chấm: Mã nhân viên*, Thời điểm*, Vào / Ra, Mã máy. Để trống Vào / Ra thì lần đầu của ca là Vào, sau đó là Ra. Dòng lỗi được bỏ qua và liệt kê sau khi nạp.</p><input type="file" id="mcF" hidden accept=".xlsx,.xlsm">',
    foot: '<button class="btn" id="mcT">Tải file mẫu</button><button class="btn primary" id="mcGo">Chọn file và nạp</button>',
    onMount: (m, close) => {
      const inp = m.querySelector('#mcF'), go = m.querySelector('#mcGo');
      m.querySelector('#mcT').onclick = () => Store.download('ImportExcel/GetTemplate', { tableName: 'AttendanceMachine' });
      go.onclick = () => inp.click();
      inp.onchange = () => {
        const file = inp.files && inp.files[0]; inp.value = ''; if (!file) return;
        if (!/\.(xlsx|xlsm)$/i.test(file.name)) return UI.toast('Chỉ nhận tệp .xlsx / .xlsm', 'err');
        const fd = new FormData(); fd.append('TableName', 'AttendanceMachine'); fd.append('File', file);
        go.disabled = true; go.textContent = 'Đang nạp…';
        Store.act('ImportExcel/Import', { json: fd }).then(r => { go.disabled = false; go.textContent = 'Chọn file và nạp'; if (!r.ok) return; close(); APP.importResult('Máy chấm công', r.data || {}); if (onDone) onDone(); });
      };
    } });
})();

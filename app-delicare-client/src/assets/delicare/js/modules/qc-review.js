/* QA-1.3 / 1.4 (D-190, mockup docs/frontend-handoff/assets/qa-hau-kiem): vận hành tự kiểm · QA hậu kiểm.
 * - Hậu kiểm QA (#/qc-review): 4 tab Cần hậu kiểm · Ngoài ngưỡng & khắc phục · Sự cố & phản ánh · Đã hậu kiểm (QcReview/GetBoard – 8 loại trong Qc:ReviewDays ngày).
 *   Chọn nhiều → "Đạt n" (QcReview/Pass) + Hoàn tác (QcReview/Undo, trong Qc:UndoSeconds giây); Không đạt… → hộp lý do + hành động (sự cố NCC + trả NCC · giao việc
 *   khắc phục cho nhóm của khu · tạm giữ khẩn cấp) → QcReview/Fail. Tab Sự cố: tạm giữ khẩn cấp – COO Thả / Đề xuất hủy (QcReview/DecideHold); sự cố NCC / phản ánh → mở màn sẵn có.
 *   Không chặn luồng: mọi dòng đã đi tiếp; người hậu kiểm ≠ người ghi (máy chủ bỏ qua dòng của chính mình).
 * - Ghi ATTP hôm nay (#/qc-record): tab Kiểm tra theo ca · Nhiệt độ · Vệ sinh khay – dùng lại màn ghi sẵn có (qc-shift / qc-temp / qc-clean, tab Hôm nay);
 *   chỉ tab có quyền Xem của màn gốc. Route cũ #/qc-checklist-result, #/qc-temperature, #/qc-cleaning → đúng tab.
 * - Sổ ATTP (#/qc-book): 6 tab Hàng nhập · Kiểm tra ca / mẻ · Nhiệt độ · Vệ sinh khay · Lưu mẫu · Hậu kiểm QA – dùng lại sổ sẵn có (GetBook + In / Xuất của từng màn);
 *   Lưu mẫu + Hậu kiểm QA đọc từ QcReview/GetBoard. Route cũ ?tab=book của 3 màn + #/qc-inspection → đúng tab.
 * Không bảng / cột mới. Tải SAU qc-shift.js, qc-temp.js, qc-clean.js, qc-issue.js (đăng ký cuối cùng thắng). */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const GRP = 'Chất lượng & ATTP';
  [['qc-record', 'Ghi ATTP hôm nay'], ['qc-review', 'Hậu kiểm QA'], ['qc-book', 'Sổ ATTP']].forEach(([id, name]) => {
    if (!FN[id]) FN[id] = { extra: true, ph: 'QC', grp: GRP, fn: name, id, name, types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  });
  const pad = n => String(n).padStart(2, '0');
  const today = () => U.day(Store.ctx.date || new Date());
  const hm = v => { if (!v) return ''; const d = new Date(v); return isNaN(d) ? '' : pad(d.getHours()) + ':' + pad(d.getMinutes()); };
  const dhm = v => { if (!v) return ''; const d = new Date(v); return isNaN(d) ? '' : `${pad(d.getHours())}:${pad(d.getMinutes())} ${pad(d.getDate())}/${pad(d.getMonth() + 1)}`; };
  const can = (screen, k) => Store.perm(screen)[k || 'access'] !== false;
  const PRI_RED = /Ngoài|Thiếu|Lệch|có điều kiện|Không đạt/;
  const priTag = p => (p ? UI.tag(p, PRI_RED.test(p) ? 'red' : 'orange') : '');
  const TONE = { b: 'blue', o: 'orange', r: 'red', g: 'green' };

  function css() {
    if (document.getElementById('qrCss')) return;
    const s = document.createElement('style'); s.id = 'qrCss';
    s.textContent = `
.qr-host>.breadcrumb{display:none}.qr-host>.page-heading{margin:0 0 6px;min-height:0}.qr-host>.page-heading>div:first-child{display:none}
.qr-host>.page-heading .heading-actions:empty{display:none}.qr-host>.page-heading:has(.heading-actions:empty){display:none}
.qr-host .tabs.mb:has(>[data-qst]),.qr-host .tabs.mb:has(>[data-qtt]),.qr-host .tabs.mb:has(>[data-qct]){display:none}
.qr-fix{font-size:12px;color:#B45309;margin-top:2px}.qr-sub{font-size:12px;color:var(--muted)}
.qr-acts{display:flex;gap:6px;justify-content:flex-end;flex-wrap:wrap}
.qr-ng .chk{display:flex;gap:8px;align-items:flex-start;padding:8px 0;border-bottom:1px solid var(--line)}.qr-ng .chk input{width:18px;height:18px;margin-top:2px;flex:none}
.qr-trace{background:#FFF4E5;border-radius:8px;padding:8px 10px;font-size:12.5px;margin-top:8px}
.qr-foot{margin-top:8px}`;
    document.head.appendChild(s);
  }
  const chipsInto = (el, html) => {
    const h1 = el.querySelector('.page-heading h1'); if (!h1) return;
    let c = h1.querySelector('#qrChips'); if (!c) { h1.insertAdjacentHTML('beforeend', '<span class="ks-chips" id="qrChips"></span>'); c = h1.querySelector('#qrChips'); }
    c.innerHTML = html;
  };
  const tabStrip = (host, tabs, cur, onPick) => {
    host.innerHTML = tabs.map(t => `<button type="button" class="tab ${cur === t.k ? 'active' : ''}" data-qrtab="${t.k}">${esc(t.label)}${t.n !== undefined ? `<span class="dl-c ${t.warn && t.n ? 'w' : ''}">${U.num(t.n)}</span>` : ''}</button>`).join('');
    host.querySelectorAll('[data-qrtab]').forEach(b => b.onclick = () => onPick(b.dataset.qrtab));
  };

  // ================================================================ Hậu kiểm QA
  const RV = { tab: 'need', day: null, sel: new Set(), board: null, seq: 0 };
  APP.register('qc-review', (el, f, p) => {
    f = f || FN['qc-review']; css();
    if (p && ['need', 'fix', 'issue', 'done'].includes(p.tab)) RV.tab = p.tab;
    el.innerHTML = APP.header(f, can('qc-book') ? `<button class="btn" data-go="qc-book">${I('clipboard')} Sổ ATTP</button>` : '', { noNote: true, noSub: true })
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" id="qrTabs"></div><div id="qrBody"><div class="muted small" style="padding:16px">Đang tải…</div></div></div><div class="small muted qr-foot" id="qrFoot"></div>';
    el.querySelectorAll('[data-go]').forEach(b => b.onclick = () => APP.go(b.dataset.go));
    loadReview(el, f);
  });
  function loadReview(el, f) {
    const seq = ++RV.seq;
    Store.query('QcReview/GetBoard', { Date: RV.day || today() }).then(x => {
      if (seq !== RV.seq || !el.isConnected) return;
      const body = el.querySelector('#qrBody'); if (!body) return;
      if (!x.ok || !x.data) { body.innerHTML = `<div class="muted" style="padding:16px">${esc(x.message || 'Không tải được hàng chờ hậu kiểm')}</div>`; return; }
      RV.board = x.data; drawReview(el, f);
    });
  }
  function drawReview(el, f) {
    const b = RV.board, body = el.querySelector('#qrBody'); if (!b || !body) return;
    const rows = (b.listRow || []).map(r => Object.assign({ Id: r.key }, r));
    const open = rows.filter(r => !r.result), fix = open.filter(r => r.isFix), done = rows.filter(r => r.result).sort((a, c) => String(c.reviewedAt || '').localeCompare(String(a.reviewedAt || '')));
    [...RV.sel].forEach(k => { if (!open.some(r => r.key === k)) RV.sel.delete(k); });
    chipsInto(el, `<span class="ks-chip o">${U.num(b.pending)} chờ hậu kiểm</span>${b.overdue ? `<span class="ks-chip r">${U.num(b.overdue)} quá hạn (qua ca)</span>` : ''}${b.rate7d != null ? `<span class="ks-chip g">Hậu kiểm 7 ngày: ${U.num(b.rate7d)} %</span>` : ''}`);
    const issues = b.listIssue || [];
    const tabs = [{ k: 'need', label: 'Cần hậu kiểm', n: open.length, warn: true }, { k: 'fix', label: 'Ngoài ngưỡng & khắc phục', n: fix.length, warn: true },
      { k: 'issue', label: 'Sự cố & phản ánh', n: issues.length, warn: issues.some(i => i.kind === 'HOLD' || i.isOverdue) }, { k: 'done', label: 'Đã hậu kiểm', n: done.length }];
    tabStrip(el.querySelector('#qrTabs'), tabs, RV.tab, k => { RV.tab = k; RV.sel.clear(); drawReview(el, f); });
    const re = () => loadReview(el, f);
    const day = RV.day || today();
    const pre = `<span class="row-flex" style="gap:4px"><button type="button" class="btn sm" data-qrd="-1" aria-label="Ngày trước">‹</button><span class="small" style="min-width:92px;text-align:center"><b>${day === today() ? 'Hôm nay ' : ''}${esc(U.date(day).slice(0, 5))}</b></span><button type="button" class="btn sm" data-qrd="1" aria-label="Ngày sau" ${day >= today() ? 'disabled' : ''}>›</button></span>`;
    const wireDay = root => root.querySelectorAll('[data-qrd]').forEach(x => x.onclick = () => { RV.day = U.addDays(day, +x.dataset.qrd); if (RV.day >= today()) RV.day = null; RV.sel.clear(); re(); });
    const foot = el.querySelector('#qrFoot');
    const goRow = r => { if (r && r.link) APP.go(String(r.link).replace(/^#\//, '')); };
    if (RV.tab === 'need' || RV.tab === 'fix') {
      const list = RV.tab === 'need' ? open : fix;
      const canSel = r => b.canReview && !r.isMine;
      UI.table(body, {
        rows: list, navKey: 'qc-review-' + RV.tab, onRow: k => goRow(list.find(r => r.key === k)),
        cols: [
          { k: 'kindName', label: 'Loại', render: r => UI.tag(r.kindName || r.kind, 'gray') },
          { k: 'item', label: 'Nội dung', render: r => `<b>${esc(r.item || '')}</b>${r.fix ? `<div class="qr-fix">Khắc phục: ${esc(r.fix)}</div>` : ''}`, text: r => [r.item, r.fix].join(' ') },
          { k: 'value', label: 'Vận hành ghi', render: r => esc(r.value || ''), minor: true },
          { k: 'by', label: 'Người ghi · lúc', render: r => `${esc(r.by || '')}<div class="qr-sub">${dhm(r.at)}</div>`, sortv: r => r.at || '' },
          { k: 'priority', label: 'Ưu tiên', render: r => priTag(r.priority), sortv: r => (r.priority ? (PRI_RED.test(r.priority) ? 0 : 1) : 2) },
          { k: 'flowStatus', label: 'Trạng thái luồng', render: r => `${r.flowStatus ? UI.tag(r.flowStatus, 'blue') : ''}${r.isOverdue ? ' ' + UI.tag('Quá hạn', 'red') : ''}`, sortv: r => (r.isOverdue ? 0 : 1) },
        ],
        actions: r => (b.canReview ? (r.isMine ? '<span class="small muted">Bạn ghi – người khác hậu kiểm</span>' : `<div class="qr-acts"><button class="btn xs primary" data-qok="${esc(r.key)}">Đạt</button><button class="btn xs" data-qng="${esc(r.key)}">Không đạt…</button></div>`) : '<span class="small muted">QA hậu kiểm</span>'),
        select: b.canReview ? { set: RV.sel, can: canSel, why: () => 'Dòng do bạn ghi – người khác hậu kiểm',
          bar: ids => `<button class="btn sm primary" data-qbulk>Đạt ${U.num(ids.length)}</button>`,
          wire: (bar, ids, clear) => { const x = bar.querySelector('[data-qbulk]'); if (x) x.onclick = () => { const sel = list.filter(r => ids.includes(r.key)); clear(); pass(sel, re); }; } } : undefined,
        list2: { item: 'dòng', unit: 'dòng', placeholder: 'Tìm mặt hàng, mẻ, khu, người ghi…', pre,
          filters: [{ k: 'kind', label: 'Loại', get: r => r.kindName || r.kind }, { k: 'pri', label: 'Ưu tiên', get: r => r.priority || 'Thường' }],
          searchText: r => [r.by, r.value, r.flowStatus].join(' ') },
        after: root => {
          wireDay(root);
          root.querySelectorAll('[data-qok]').forEach(x => x.onclick = e => { e.stopPropagation(); const r = list.find(z => z.key === x.dataset.qok); if (r) pass([r], re); });
          root.querySelectorAll('[data-qng]').forEach(x => x.onclick = e => { e.stopPropagation(); const r = list.find(z => z.key === x.dataset.qng); if (r) failBox(r, b, re); });
        },
      });
      if (foot) foot.textContent = RV.tab === 'need'
        ? `Sắp xếp: ưu tiên trước (nguyên liệu ưu tiên, nhận có điều kiện, ngoài ngưỡng, lệch hao hụt, thiếu mẫu) → cũ trước. Hạn hậu kiểm = hết ca + giờ cấu hình. Mọi dòng ở đây đã đi tiếp trong luồng – QA không chặn. Bấm dòng → chứng từ gốc.`
        : 'Dòng có khắc phục của vận hành hoặc số đo ngoài ngưỡng – xem kỹ trước khi Đạt.';
    } else if (RV.tab === 'issue') {
      const list = issues.map(i => Object.assign({ Id: i.kind + ':' + i.id }, i));
      UI.table(body, {
        rows: list, navKey: 'qc-review-issue', onRow: k => goRow(list.find(r => r.Id === k)),
        cols: [
          { k: 'item', label: 'Việc', render: r => `<b>${esc(r.item || '')}</b>${(r.listTrace || []).length ? `<div class="qr-sub">Truy xuất: ${esc(r.listTrace.slice(0, 4).join(' · '))}</div>` : ''}` },
          { k: 'who', label: 'Nguồn', render: r => esc(r.who || ''), minor: true },
          { k: 'at', label: 'Lúc', render: r => dhm(r.at), sortv: r => r.at || '' },
          { k: 'status', label: 'Trạng thái', render: r => UI.tag(r.status || '', TONE[r.tone] || 'gray') + (r.isOverdue && r.kind !== 'HOLD' && !/Quá hạn/.test(r.status || '') ? ' ' + UI.tag('Quá hạn', 'red') : '') },
        ],
        actions: r => (r.kind === 'EXP' ? (b.canReview ? `<div class="qr-acts"><button class="btn xs primary" data-qeu="${esc(r.id)}">Dùng được</button><button class="btn xs" data-qed="${esc(r.id)}">Không dùng</button></div>` : '<span class="small muted">QA kết luận</span>')
          : r.kind === 'HOLD' ? (b.canDecideHold ? `<div class="qr-acts"><button class="btn xs primary" data-qhr="${esc(r.id)}">Thả</button><button class="btn xs" data-qhd="${esc(r.id)}">Đề xuất hủy</button></div>` : '<span class="small muted">COO quyết</span>')
          : r.link ? `<button class="btn xs" data-qopen="${esc(r.Id)}">Mở</button>` : ''),
        list2: { item: 'việc', unit: 'việc', placeholder: 'Tìm lô, NCC, khách, nội dung…', filters: [{ k: 'kind', label: 'Loại', get: r => ({ HOLD: 'Tạm giữ khẩn cấp', EXP: 'Lô quá hạn khi đang sơ chế', NCC: 'Sự cố nhà cung cấp', KH: 'Phản ánh khách hàng' })[r.kind] || 'Khác' }] },
        after: root => {
          root.querySelectorAll('[data-qopen]').forEach(x => x.onclick = e => { e.stopPropagation(); goRow(list.find(r => r.Id === x.dataset.qopen)); });
          root.querySelectorAll('[data-qeu],[data-qed]').forEach(x => x.onclick = e => { e.stopPropagation(); decideExpiry(list.find(r => r.kind === 'EXP' && String(r.id) === (x.dataset.qeu || x.dataset.qed)), !!x.dataset.qeu, re); });
          root.querySelectorAll('[data-qhr],[data-qhd]').forEach(x => x.onclick = e => { e.stopPropagation(); decideHold(list.find(r => String(r.id) === (x.dataset.qhr || x.dataset.qhd)), x.dataset.qhr ? 'RELEASE' : 'DISPOSE', re); });
        },
      });
      if (foot) foot.textContent = `Tạm giữ khẩn cấp: COO quyết Thả / Đề xuất hủy trong ${U.num(b.holdDecideHours || 2)} giờ (quá hạn hệ thống nhắc lại). Sự cố NCC và phản ánh khách mở màn xử lý sẵn có.`;
    } else {
      UI.table(body, {
        rows: done, navKey: 'qc-review-done', onRow: k => goRow(done.find(r => r.key === k)),
        cols: [
          { k: 'reviewedAt', label: 'Lúc', render: r => dhm(r.reviewedAt), sortv: r => r.reviewedAt || '' },
          { k: 'kindName', label: 'Loại', render: r => UI.tag(r.kindName || r.kind, 'gray') },
          { k: 'item', label: 'Nội dung', render: r => `<b>${esc(r.item || '')}</b>${r.reviewNote ? `<div class="qr-sub">${esc(r.reviewNote)}</div>` : ''}`, text: r => [r.item, r.reviewNote].join(' ') },
          { k: 'result', label: 'Kết quả hậu kiểm', render: r => UI.tag(r.result === 'PASS' ? 'Đạt' : 'Không đạt', r.result === 'PASS' ? 'green' : 'red'), text: r => (r.result === 'PASS' ? 'Đạt' : 'Không đạt') },
          { k: 'reviewedBy', label: 'QA', render: r => esc(r.reviewedBy || ''), minor: true },
        ],
        actions: r => (r.canUndo ? `<button class="btn xs" data-qundo="${esc(r.key)}">Hoàn tác</button>` : ''),
        list2: { item: 'dòng', unit: 'dòng', placeholder: 'Tìm nội dung, ghi chú…', pre, filters: [{ k: 'res', label: 'Kết quả', get: r => (r.result === 'PASS' ? 'Đạt' : 'Không đạt') }, { k: 'kind', label: 'Loại', get: r => r.kindName || r.kind }] },
        after: root => { wireDay(root); root.querySelectorAll('[data-qundo]').forEach(x => x.onclick = e => { e.stopPropagation(); const r = done.find(z => z.key === x.dataset.qundo); if (r) undo([r], re); }); },
      });
      if (foot) foot.textContent = `Hoàn tác được trong ${U.num(b.undoSeconds || 10)} giây sau khi bấm Đạt (chỉ người đã hậu kiểm). Sổ đầy đủ ở Sổ ATTP › Hậu kiểm QA.`;
    }
  }
  const itemsOf = list => list.map(r => ({ kind: r.kind, listId: r.listId }));
  function pass(list, re) {
    if (!list.length) return;
    Store.act('QcReview/Pass', { json: { listItem: itemsOf(list) } }).then(r => {
      if (!r.ok) return;
      const d = r.data || {}, skip = (d.listSkip || []).length;
      UI.toast(`Đã hậu kiểm Đạt ${U.num(d.done || 0)} dòng${skip ? ` · bỏ qua ${U.num(skip)} (${esc(d.listSkip.slice(0, 2).join('; '))})` : ''} · <a href="javascript:void 0" data-qr-undo>Hoàn tác</a>`, 'ok');
      APP._qrUndo = { list, at: Date.now(), re };
      re();
    });
  }
  function undo(list, re) {
    Store.act('QcReview/Undo', { json: { listItem: itemsOf(list) } }).then(r => { if (r.ok) { UI.toast('Đã hoàn tác – dòng về Cần hậu kiểm', 'ok'); re(); } });
  }
  // Hoàn tác từ thông báo (bấm trong Qc:UndoSeconds giây – máy chủ kiểm lại hạn).
  if (!APP._qrUndoWired) {
    APP._qrUndoWired = true;
    document.addEventListener('click', e => { const a = e.target.closest('[data-qr-undo]'); if (!a || !APP._qrUndo) return; e.preventDefault(); const u = APP._qrUndo; APP._qrUndo = null; undo(u.list, u.re); });
  }
  function failBox(r, b, re) {
    const lot = r.kind === 'GR' || r.kind === 'PREP', holdable = lot || r.kind === 'BATCH';
    const area = r.area || '', groups = (b.listAssignee || []).filter(g => !area || g.area === area);
    UI.modal({
      title: 'Không đạt khi hậu kiểm', sub: esc((r.kindName || r.kind) + ' · ' + (r.item || '')), size: 'md',
      body: `<div class="qr-ng"><div class="field"><label>Lý do <span class="req">*</span></label><textarea class="input" rows="2" id="qnR" placeholder="Vd: cảm quan thịt có mùi lạ, nhớt bề mặt"></textarea></div>
        <div class="small muted mt">Hành động (chọn ít nhất 1)</div>
        ${lot ? '<label class="chk"><input type="checkbox" id="qnS"><span><b>Lập sự cố NCC</b><div class="qr-sub">Nối vào sự cố đang mở của NCC nếu có</div></span></label><label class="chk"><input type="checkbox" id="qnT"><span><b>Trả NCC phần còn lại</b><div class="qr-sub">Lập phiếu trả NCC Nháp cho tồn còn lại của lô</div></span></label>' : ''}
        <label class="chk"><input type="checkbox" id="qnA" ${groups.length ? 'checked' : 'disabled'}><span><b>Giao việc khắc phục</b>
          <div class="row-flex mt" style="gap:6px;flex-wrap:wrap"><select class="select" id="qnG" style="width:auto;min-width:180px">${groups.map(g => `<option value="${esc(g.userGroupId)}">${esc(g.name)}</option>`).join('') || '<option value="">Không có nhóm phụ trách khu</option>'}</select>
          <select class="select" id="qnH" style="width:auto"><option value="2">Hạn 2 giờ</option><option value="0">Hết ca</option><option value="24">24 giờ</option></select></div></span></label>
        ${holdable ? `<label class="chk"><input type="checkbox" id="qnE"><span><b>Tạm giữ khẩn cấp ${lot ? 'phần còn lại của lô' : 'mẻ (suất chưa giao)'}</b><div class="qr-sub">Báo ngay COO – COO quyết Thả / Hủy trong ${U.num(b.holdDecideHours || 2)} giờ. Truy xuất đơn / chuyến / khách gửi kèm.</div></span></label>` : ''}
        ${lot ? '<div class="qr-trace">Không đạt hàng nhập: phần còn lại của lô chuyển Tạm giữ (không xuất được), báo Kho và Mua hàng.</div>' : ''}</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn danger" id="qnOk">Ghi Không đạt</button>',
      onMount: (m, close) => {
        const v = id => m.querySelector(id), on = id => !!(v(id) && v(id).checked);
        setTimeout(() => v('#qnR').focus(), 0);
        v('#qnOk').onclick = () => {
          const reason = v('#qnR').value.trim();
          if (reason.length < 3) return UI.toast('Nhập lý do Không đạt', 'warn');
          const assign = on('#qnA') && v('#qnG').value;
          if (!on('#qnS') && !on('#qnT') && !assign && !on('#qnE')) return UI.toast('Chọn ít nhất một hành động', 'warn');
          const json = { item: { kind: r.kind, listId: r.listId }, reason, supplierIssue: on('#qnS'), supplierReturn: on('#qnT'), assigneeGroupId: assign || null, dueHours: +v('#qnH').value, emergencyHold: on('#qnE') };
          Store.act('QcReview/Fail', { json }).then(x => { if (!x.ok) return; close(); UI.toast(esc(x.message || 'Đã ghi Không đạt'), 'ok'); re(); });
        };
      },
    });
  }
  // KHO-FIX-1.2 (D-220): lô thô quá hạn khi đang sơ chế – Dùng được (hạn mới sau hôm nay + lý do) / Không dùng (bỏ khỏi phiếu sơ chế + hủy tồn 1 lần).
  function decideExpiry(h, use, re) {
    if (!h) return;
    if (!use) {
      return UI.confirm(`Không dùng <b>${esc(h.item || '')}</b>? Lô bị bỏ khỏi phiếu sơ chế và hủy tồn một lần (bút toán hủy hàng).`,
        note => Store.act('MaterialLot/DecideExpiry', { form: { Id: h.id, Decision: 'DISCARD', Note: note || '' } }).then(x => { if (x.ok) { UI.toast(esc(x.message || 'Đã hủy'), 'ok'); re(); } }),
        { title: 'Không dùng lô quá hạn', input: 'Lý do (vd cảm quan có mùi lạ)', required: true, ok: 'Không dùng – hủy', danger: true });
    }
    const t = new Date(Date.now() + 86400000), tomorrow = `${t.getFullYear()}-${String(t.getMonth() + 1).padStart(2, "0")}-${String(t.getDate()).padStart(2, "0")}`;
    UI.modal({
      title: 'Dùng được lô quá hạn', sub: esc(h.item || ''), size: 'sm',
      body: `<div class="field"><label>Hạn dùng mới <span class="req">*</span></label><input type="date" class="input" id="qeD" min="${tomorrow}" value="${tomorrow}"></div>
        <div class="field"><label>Căn cứ kết luận <span class="req">*</span></label><textarea class="input" rows="2" id="qeN" placeholder="Vd: cảm quan đạt, nhiệt độ bảo quản 2 °C suốt thời gian giữ"></textarea></div>
        <div class="small muted">Sau khi ghi, Kho nhập kho bình thường; hạn lô sau sơ chế không vượt hạn mới.</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="qeOk">Ghi hạn mới</button>',
      onMount: (m, close) => {
        const v = id => m.querySelector(id);
        v('#qeOk').onclick = () => {
          const date = v('#qeD').value, note = v('#qeN').value.trim();
          if (!date) return UI.toast('Chọn hạn dùng mới', 'warn');
          if (note.length < 3) return UI.toast('Nhập căn cứ kết luận', 'warn');
          Store.act('MaterialLot/DecideExpiry', { form: { Id: h.id, Decision: 'USE', NewExpiryDate: date, Note: note } }).then(x => { if (!x.ok) return; close(); UI.toast(esc(x.message || 'Đã ghi hạn mới'), 'ok'); re(); });
        };
      },
    });
  }
  function decideHold(h, decision, re) {
    if (!h) return;
    const rel = decision === 'RELEASE';
    UI.confirm(`${rel ? 'Thả' : 'Đề xuất hủy'} <b>${esc(h.item || '')}</b>?${(h.listTrace || []).length ? `<div class="qr-trace">Truy xuất: ${esc(h.listTrace.join(' · '))}</div>` : ''}`,
      note => Store.act('QcReview/DecideHold', { form: { Id: h.id, Decision: decision, Note: note || '' } }).then(x => { if (x.ok) { UI.toast(esc(x.message || (rel ? 'Đã thả' : 'Đã đề xuất hủy')), 'ok'); re(); } }),
      { title: rel ? 'Thả tạm giữ khẩn cấp' : 'Đề xuất hủy', input: rel ? 'Căn cứ thả (vd kết quả kiểm lại)' : 'Lý do hủy', required: !rel, ok: rel ? 'Thả' : 'Đề xuất hủy', danger: !rel });
  }

  // ================================================================ khung nhúng màn sẵn có (Ghi ATTP hôm nay / Sổ ATTP)
  // Màn gốc tự vẽ đầu trang + dải tab riêng vào khung → CSS .qr-host ẩn tiêu đề + dải tab, giữ nút thao tác của màn gốc.
  function embed(host, screen, params) {
    const fn = APP.SCREENS[screen], f = FN[screen];
    if (!fn || !f) { host.innerHTML = '<div class="muted" style="padding:16px">Chưa có màn hình.</div>'; return; }
    host.className = 'qr-host'; fn(host, f, params || {});
  }
  function tabbedShell(id, cfg) {
    const S = cfg.state;
    APP.register(id, (el, f, p) => {
      f = f || FN[id]; css();
      const tabs = cfg.tabs.filter(t => !t.screen || can(t.screen));
      if (p && tabs.some(t => t.k === p.tab)) S.tab = p.tab;
      if (!tabs.some(t => t.k === S.tab)) S.tab = tabs.length ? tabs[0].k : '';
      el.innerHTML = APP.header(f, cfg.head ? cfg.head() : '', { noNote: true, noSub: true })
        + `<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" id="qsTabs"></div><div id="qsBody"></div></div>${cfg.note ? `<div class="small muted qr-foot">${cfg.note}</div>` : ''}`;
      if (!tabs.length) { el.querySelector('#qsBody').innerHTML = '<div class="muted" style="padding:16px">Bạn chưa được giao khu nào để ghi.</div>'; return; }
      const draw = () => {
        tabStrip(el.querySelector('#qsTabs'), tabs.map(t => ({ k: t.k, label: t.label })), S.tab, k => { S.tab = k; draw(); });
        const t = tabs.find(x => x.k === S.tab), host = el.querySelector('#qsBody');
        host.innerHTML = '';
        if (t.draw) t.draw(host, p || {}); else embed(host, t.screen, Object.assign({}, t.params, p && p.tab === t.k ? p : {}, { tab: t.params.tab }));
      };
      draw();
      if (cfg.after) cfg.after(el);
    });
  }

  // ---------------------------------------------------------------- Ghi ATTP hôm nay
  // QA-1.3: chỉ số "n lượt ATTP đến hạn" ở Việc kho hôm nay / Bếp hôm nay – lượt kiểm tra ca (Đến hạn / Quá hạn) + khu đo nhiệt độ (chưa đo / đo lại / ngoài ngưỡng)
  // thuộc khu của vai (APP.qcAreaOk); khu đo thuộc kho bảo quản bếp hoặc giữ nóng / đóng gói = Bếp. Đệm 60 giây. Bấm → Ghi ATTP hôm nay.
  const DUE = { at: 0, p: null };
  APP.qcDueCount = () => {
    if (DUE.p && Date.now() - DUE.at < 60000) return DUE.p;
    DUE.at = Date.now();
    const d = today(), ok = (s, k) => s !== false && Store.perm(k).access !== false;
    DUE.p = Promise.all([
      ok(true, 'qc-checklist-result') ? Store.query('FoodSafetyChecklistResult/GetDayBoard', { date: d }) : Promise.resolve({}),
      ok(true, 'qc-temperature') ? Store.query('TemperatureLog/GetDayBoard', { date: d }) : Promise.resolve({}),
      Store.ensure('Warehouse').catch(() => null),
    ]).then(([c, t]) => {
      let n = 0;
      ((c && c.data && c.data.listChecklist) || []).filter(r => APP.qcAreaOk(r.areaCode)).forEach(r => (r.listCell || []).forEach(x => { if (x.status === 'DUE' || x.status === 'OVERDUE') n++; }));
      const kitchenWh = new Set(Store.rows('Warehouse').filter(w => String(w.WarehouseType || '').toUpperCase() === 'KITCHEN').map(w => w.Name));
      ((t && t.data && t.data.listZone) || []).filter(z => ['DUE', 'RECHECK', 'OUT'].includes(z.status))
        .filter(z => APP.qcAreaOk(z.measurementType !== 'STORAGE' || kitchenWh.has(z.warehouseName) ? 'KITCHEN' : 'WAREHOUSE')).forEach(() => n++);
      return n;
    }).catch(() => 0);
    return DUE.p;
  };
  APP.qcDueChip = (host, cls) => {
    if (!host || Store.perm('qc-record').access === false) return;
    APP.qcDueCount().then(n => { if (!n || !host.isConnected) return; host.innerHTML = `<button type="button" class="${cls || 'ks-chip'} o" data-qcdue>${U.num(n)} lượt ATTP đến hạn</button>`; host.querySelector('[data-qcdue]').onclick = () => APP.go('qc-record'); });
  };
  // Khu của vai (theo quyền Sửa màn làm việc của khu – không theo tên nhóm): Bếp hôm nay → KITCHEN + PACKAGING (tổ khay thuộc bếp), Việc kho hôm nay → WAREHOUSE,
  // Giao hàng hôm nay (log-route) → DELIVERY. Người hậu kiểm (Sửa qc-review) / quản trị: mọi khu. Bộ không gắn khu: ai cũng thấy.
  APP.qcAreaOk = area => {
    if (!area || Store.perm('qc-review').edit === true || (window.DC_HOST && (DC_HOST.user || {}).isAdmin)) return true;
    const mine = [];
    if (Store.perm('prod-kitchen-today').edit === true) mine.push('KITCHEN', 'PACKAGING');
    if (Store.perm('scm-today').edit === true) mine.push('WAREHOUSE');
    if (Store.perm('log-route').edit === true) mine.push('DELIVERY');
    return !mine.length || mine.includes(String(area).toUpperCase());
  };
  tabbedShell('qc-record', {
    state: { tab: 'check' },
    tabs: [
      { k: 'check', label: 'Kiểm tra theo ca', screen: 'qc-checklist-result', params: { tab: 'today' } },
      { k: 'temp', label: 'Nhiệt độ', screen: 'qc-temperature', params: { tab: 'today' } },
      { k: 'tray', label: 'Vệ sinh khay', screen: 'qc-cleaning', params: { tab: 'today' } },
    ],
    note: 'Vận hành tự kiểm: mặc định Đạt, "Đạt tất cả", Không đạt bắt buộc ghi khắc phục. Ngoài ngưỡng: ghi khắc phục + đo lại, việc vẫn đi tiếp; lỗi nghiêm trọng thì người phụ trách khu quyết dừng – không chờ QA. QA hậu kiểm sau.',
    head: () => (can('qc-book') ? `<button class="btn" data-go="qc-book">${I('clipboard')} Sổ ATTP</button>` : ''),
    after: el => el.querySelectorAll('.page-heading [data-go]').forEach(b => b.onclick = () => APP.go(b.dataset.go)),
  });

  // ---------------------------------------------------------------- Sổ ATTP
  const BK = { tab: 'gr', period: '7', board: null, seq: 0 };
  function boardBook(host, kind) {
    host.innerHTML = '<div class="muted small" style="padding:16px">Đang tải…</div>';
    const seq = ++BK.seq;
    Store.query('QcReview/GetBoard', { Date: today() }).then(x => {
      if (seq !== BK.seq || !host.isConnected) return;
      if (!x.ok || !x.data) { host.innerHTML = `<div class="muted" style="padding:16px">${esc(x.message || 'Không tải được sổ')}</div>`; return; }
      const b = x.data, rows = (b.listRow || []).filter(r => (kind ? r.kind === kind : !!r.result)).map(r => Object.assign({ Id: r.key }, r));
      const res = r => (r.result === 'PASS' ? 'Đạt' : r.result === 'FAIL' ? 'Không đạt' : 'Chờ hậu kiểm');
      UI.table(host, {
        rows, navKey: 'qc-book-' + (kind || 'qa'), onRow: k => { const r = rows.find(z => z.key === k); if (r && r.link) APP.go(String(r.link).replace(/^#\//, '')); },
        cols: kind ? [
          { k: 'at', label: 'Ngày giờ', render: r => dhm(r.at), sortv: r => r.at || '' },
          { k: 'item', label: 'Nội dung', render: r => `<b>${esc(r.item || '')}</b>` },
          { k: 'value', label: 'Kết quả ghi', render: r => esc(r.value || '') },
          { k: 'by', label: 'Người ghi', render: r => esc(r.by || ''), minor: true },
          { k: 'result', label: 'Hậu kiểm QA', render: r => UI.tag(res(r), r.result === 'PASS' ? 'green' : r.result === 'FAIL' ? 'red' : 'orange'), text: res },
        ] : [
          { k: 'reviewedAt', label: 'Lúc', render: r => dhm(r.reviewedAt), sortv: r => r.reviewedAt || '' },
          { k: 'kindName', label: 'Loại', render: r => esc(r.kindName || r.kind) },
          { k: 'item', label: 'Nội dung', render: r => `<b>${esc(r.item || '')}</b>` },
          { k: 'result', label: 'Kết quả', render: r => UI.tag(res(r), r.result === 'PASS' ? 'green' : 'red'), text: res },
          { k: 'reviewNote', label: 'Hành động', render: r => `<span class="small">${esc(r.reviewNote || '–')}</span>`, minor: true },
          { k: 'reviewedBy', label: 'QA', render: r => esc(r.reviewedBy || '') },
        ],
        list2: { item: 'dòng', unit: 'dòng', placeholder: 'Tìm nội dung…', pre: `<span class="small muted">${U.num(b.listRow ? (b.from ? Math.round((new Date(b.to) - new Date(b.from)) / 864e5) + 1 : 7) : 7)} ngày gần nhất</span>`,
          filters: [{ k: 'res', label: 'Kết quả', get: res }].concat(kind ? [] : [{ k: 'kind', label: 'Loại', get: r => r.kindName || r.kind }]) },
      });
    });
  }
  tabbedShell('qc-book', {
    state: BK,
    tabs: [
      { k: 'gr', label: 'Hàng nhập', screen: 'qc-inspection', params: {} },
      { k: 'check', label: 'Kiểm tra ca / mẻ', screen: 'qc-checklist-result', params: { tab: 'book' } },
      { k: 'temp', label: 'Nhiệt độ', screen: 'qc-temperature', params: { tab: 'book' } },
      { k: 'tray', label: 'Vệ sinh khay', screen: 'qc-cleaning', params: { tab: 'book' } },
      { k: 'sample', label: 'Lưu mẫu', screen: 'qc-review', draw: host => boardBook(host, 'SAMPLE') },
      { k: 'qa', label: 'Hậu kiểm QA', screen: 'qc-review', draw: host => boardBook(host, null) },
    ],
    note: 'Sổ chỉ xem – In sổ / Xuất Excel theo từng tab (quyền In / Xuất của sổ gốc). Ghi ở Ghi ATTP hôm nay; hậu kiểm ở Hậu kiểm QA.',
  });

  // Route cũ → màn mới (QA-1.4 / 1.5): ?tab=book → Sổ ATTP; còn lại → Ghi ATTP hôm nay; ?id giữ màn gốc (mở chi tiết).
  APP.qcOldRoute = (id, params) => {
    if (!Store.isLive || (params && params.id)) return null;
    const book = params && params.tab === 'book';
    const map = { 'qc-checklist-result': book ? 'qc-book?tab=check' : params && params.tab === 'sets' ? null : params && params.tab === 'rate' ? null : 'qc-record?tab=check',
      'qc-temperature': book ? 'qc-book?tab=temp' : params && (params.tab === 'chart' || params.zone) ? null : 'qc-record?tab=temp',
      'qc-cleaning': book ? 'qc-book?tab=tray' : 'qc-record?tab=tray', 'qc-cleaning-result': 'qc-book?tab=tray', 'qc-inspection': 'qc-book?tab=gr' };
    return map[id] || null;
  };
})();

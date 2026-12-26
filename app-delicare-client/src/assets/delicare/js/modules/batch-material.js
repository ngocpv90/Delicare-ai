/* UI-6.56 (D-154): tab "Nguyên liệu & xuất kho" của trang chi tiết mẻ (modules/detail-prod.js) – theo mockup docs/frontend-handoff/assets/batch-material.
 * Tóm tắt "Kho đã xuất đủ n / N" (XNK-1.3: bếp nhận cả ca ở Bếp hôm nay, không nhận theo mẻ) + thanh tiến độ + chip lọc; bảng Cần / Đã xuất / Chênh cùng ĐVT kho (dòng có vấn đề lên đầu, bấm dòng → lô đã xuất);
 * cột phải: phiếu xuất của mẻ + chi phí nguyên liệu (chỉ người xem được Giá vốn – cost-meal). Điện thoại (≤ 600px): thẻ dọc.
 * Xuất phần còn thiếu = ProductionBatch/IssueShortage (mỗi kho 1 phiếu nháp, FEFO tự phân bổ lô, không tự ghi sổ) – quyền Sửa mẻ hoặc Thêm phiếu xuất kho.
 * Bỏ khỏi tab các khối trùng tab khác (công đoạn, nhiệt độ lõi, lưu mẫu, hao hụt). */
(function () {
  const U = UTIL, esc = U.esc;
  const KN = { short: ['Thiếu', 'red'], none: ['Chưa xuất', 'red'], unit: ['Thiếu quy đổi', 'red'], draft: ['Phiếu nháp', 'blue'], dev: ['Lệch FEFO', 'orange'], over: ['Dư', 'orange'], ok: ['Đủ', 'green'] };
  const ST = { 'Mát': 'mat', 'Đông': 'dong', 'Khô': 'kho' };
  const f = v => U.qty(v);
  const d2 = v => v ? new Date(v).toLocaleDateString('vi-VN', { day: '2-digit', month: '2-digit', year: 'numeric' }) : '';
  const hm = v => v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '';
  const lotLink = l => l.lotNumber ? `<a class="lk" href="#/quan-tri/l/${encodeURIComponent(l.lotNumber)}">${esc(l.lotNumber)}</a>` : '<span class="muted">không lô</span>';
  const issueLink = (id, no) => `<a class="lk" href="javascript:void 0" data-iss="${esc(id)}">${esc(no || '')}</a>`;
  const canShort = () => { const b = Store.perm('prod-batch'), i = Store.perm('scm-issue'); return b.edit === true || i.add === true; };
  const canCost = () => Store.perm('cost-meal').access === true;

  function stat(o) {
    const [t, c] = KN[o.status] || [o.statusName || o.status, ''];
    return `<span class="tag ${c}">${esc(t)}${o.status === 'short' ? ' ' + f(o.shortage) + ' ' + esc(o.unitName || '') : ''}</span>`;
  }
  function diff(o) {
    if (!o.issued) return '<span class="muted">–</span>';
    if (Math.abs(o.difference) < 1e-9) return '<span class="bm-ok">0</span>';
    return `<span class="${o.difference < 0 ? 'bm-bad' : 'bm-wn'}">${o.difference > 0 ? '+' : ''}${f(o.difference)}</span>`;
  }
  function lotsCell(o) {
    const L = o.listLot || [];
    if (L.length) return L.slice(0, 2).map(l => `<span class="bm-lotc">${l.scan === 'dev' ? '⚠' : l.scan === 'ok' ? '✓' : '·'} HSD ${esc(d2(l.expiryDate).slice(0, 5))}</span>`).join('') + (L.length > 2 ? `<span class="muted small">+${L.length - 2}</span>` : '');
    return o.draftIssueNumber ? `<span class="muted small">trong ${esc(o.draftIssueNumber)}</span>` : '<span class="muted small">–</span>';
  }
  const scanHtml = (l, small) => l.scan === 'ok' ? `<span class="bm-ok${small ? ' small' : ''}">✓ Đúng lô</span>` : l.scan === 'dev' ? `<span class="bm-wn${small ? ' small' : ''}">⚠ Lệch FEFO</span>${l.scanReason ? `<div class="muted small">${esc(l.scanReason)}</div>` : ''}` : '<span class="muted small">Chưa quét</span>';
  function emptyLot(o) {
    if (o.status === 'unit') return esc(o.message || 'Thiếu quy đổi đơn vị');
    return o.draftIssueNumber ? `Đã có trong phiếu nháp <b>${issueLink(o.draftIssueId, o.draftIssueNumber)}</b> (chưa ghi sổ) – nhân viên kho quét tem khi lấy hàng.`
      : `Chưa xuất. Lô gợi ý FEFO: <b>${esc(o.suggestedLot || 'theo tồn kho')}</b>${o.warehouseName ? ' · ' + esc(o.warehouseName) : ''}.`;
  }
  function lotTable(o) {
    const L = o.listLot || [];
    if (!L.length) return `<div class="bm-lots small" style="padding:10px 12px">${emptyLot(o)}</div>`;
    return `<div class="bm-lots"><table><thead><tr><th>Lô</th><th>Nhà cung cấp</th><th>Nhận</th><th>HSD</th><th class="n">Số lượng</th><th>Phiếu</th><th>Quét tem</th></tr></thead><tbody>${L.map(l => `<tr><td>${lotLink(l)}</td><td>${esc(l.supplierName || '')}</td><td>${esc(d2(l.receivedDate))}</td><td>${esc(d2(l.expiryDate))}</td><td class="n">${f(l.quantity)} ${esc(o.unitName || '')}</td><td>${issueLink(l.issueId, l.issueNumber)}</td><td>${scanHtml(l)}</td></tr>`).join('')}</tbody></table></div>`;
  }
  function lotLines(o) {
    const L = o.listLot || [];
    if (!L.length) return `<div class="bm-ll"><div class="small">${emptyLot(o)}</div></div>`;
    return `<div class="bm-ll">${L.map(l => `<div>${lotLink(l)} · <b>${f(l.quantity)} ${esc(o.unitName || '')}</b><br><span class="muted small">${esc(l.supplierName || '')} · HSD ${esc(d2(l.expiryDate))} · ${esc(l.issueNumber || '')}</span><br>${scanHtml(l, true)}</div>`).join('')}</div>`;
  }

  function printSheet(b) {
    const w = window.open('', '_blank');
    if (!w) return UI.toast('Trình duyệt chặn cửa sổ in – cho phép cửa sổ bật lên', 'warn');
    const rows = b.listLine.map((o, i) => `<tr><td>${i + 1}</td><td>${esc(o.ingredientName || '')}</td><td>${esc(o.warehouseName || '')}</td><td class="n">${f(o.required)} ${esc(o.unitName || '')}</td><td class="n">${f(o.issued)}</td><td class="n">${f(o.shortage)}</td><td>${(o.listLot || []).map(l => esc(l.lotNumber || '')).join(', ') || esc(o.suggestedLot || '')}</td><td></td></tr>`).join('');
    w.document.write(`<!DOCTYPE html><html lang="vi"><head><meta charset="utf-8"><title>Phiếu lĩnh ${esc(b.batchNumber || '')}</title><style>body{font:13px system-ui,sans-serif;margin:24px}h1{font-size:18px;margin:0 0 4px}table{width:100%;border-collapse:collapse;margin-top:12px}th,td{border:1px solid #999;padding:6px 8px;text-align:left}.n{text-align:right}.sg{display:flex;justify-content:space-around;margin-top:40px}</style></head><body>
      <h1>PHIẾU LĨNH NGUYÊN LIỆU – MẺ ${esc(b.batchNumber || '')}</h1><div>${U.num(b.plannedPortions)} suất · công thức ${esc(b.recipeVersion || '')} · in lúc ${esc(new Date().toLocaleString('vi-VN'))}</div>
      <table><thead><tr><th>#</th><th>Nguyên liệu</th><th>Kho</th><th class="n">Cần</th><th class="n">Đã xuất</th><th class="n">Còn thiếu</th><th>Lô</th><th>Nhận (✓)</th></tr></thead><tbody>${rows}</tbody></table>
      <div class="sg"><div>Bếp nhận</div><div>Nhân viên kho</div></div><script>window.onload=()=>window.print()<\/script></body></html>`);
    w.document.close();
  }

  function shortageDialog(b, reload) {
    const need = b.listLine.filter(o => o.status === 'short' || o.status === 'none');
    const drafts = b.listLine.filter(o => o.status === 'draft' && o.draftIssueNumber);
    const whs = [...new Set(need.map(o => o.warehouseName || '–'))];
    UI.modal({
      title: 'Xuất phần còn thiếu – mẻ ' + esc(b.batchNumber || ''),
      sub: 'Hệ thống tạo phiếu xuất nháp theo kho, lô chọn theo hạn dùng sớm nhất (FEFO). Nhân viên kho quét tem khi lấy hàng rồi ghi sổ.',
      body: (drafts.length ? `<div class="notice info mb"><div><div>${drafts.map(o => esc(o.ingredientName)).join(', ')} đã có trong phiếu nháp <b>${esc(drafts[0].draftIssueNumber)}</b> – không tạo trùng.</div></div></div>` : '')
        + `<div class="table-wrap"><table class="bm-dlg"><thead><tr><th>Nguyên liệu</th><th class="n">Số xuất</th><th>Kho</th><th>Lô gợi ý (FEFO)</th></tr></thead><tbody>${need.map((o, i) => `<tr><td><b>${esc(o.ingredientName || '')}</b><div class="muted small">cần ${f(o.required)} · đã xuất ${f(o.issued)} ${esc(o.unitName || '')}</div></td>
          <td class="n"><input class="input" type="number" min="0" step="${o.isCountUnit ? 1 : 'any'}" value="${o.shortage}" data-q="${i}" aria-label="Số xuất ${esc(o.ingredientName || '')}"> ${esc(o.unitName || '')}</td><td>${esc(o.warehouseName || 'chưa xác định')}</td><td class="muted small">${esc(o.suggestedLot || 'Tự chọn theo hạn dùng')}</td></tr>`).join('')}</tbody></table></div>`,
      foot: `<span class="muted small" style="margin-right:auto">Sẽ tạo ${whs.length} phiếu nháp (${esc(whs.join(', '))}) · ${need.length} dòng</span><button class="btn" data-close>Hủy</button><button class="btn primary" id="bmOk">Tạo phiếu nháp</button>`,
      onMount: (m, close) => {
        const ok = m.querySelector('#bmOk');
        ok.onclick = () => {
          const lines = need.map((o, i) => ({ ingredientId: o.ingredientId, quantity: Number(m.querySelector(`[data-q="${i}"]`).value) || 0 })).filter(l => l.quantity > 0);
          if (!lines.length) return UI.toast('Nhập số xuất cho ít nhất 1 nguyên liệu', 'warn');
          ok.disabled = true;
          Store.act('ProductionBatch/IssueShortage', { json: { id: b.batchId, listLine: lines }, tables: ['MaterialIssue'] }).then(r => {
            ok.disabled = false;
            if (!r.ok) return;
            close();
            const sk = (r.data && r.data.listSkipped) || [];
            UI.toast(esc(r.message || 'Đã tạo phiếu xuất nháp') + (sk.length ? '<br>' + sk.map(esc).join('<br>') : ''), sk.length ? 'warn' : 'ok');
            reload();
          });
        };
      },
    });
  }

  function pane(box, id) {
    let F = 'all', B = null, C = null;
    const open = new Set();
    const load = () => {
      box.innerHTML = '<div class="muted small">Đang tải…</div>';
      Promise.all([Store.query('ProductionBatch/GetMaterialBoard', { id }), canCost() ? Store.query('ProductionBatch/GetMaterialCost', { id }) : Promise.resolve(null)]).then(([x, c]) => {
        if (!box.isConnected) return;
        if (!x.ok || !x.data) { box.innerHTML = `<div class="empty">Không tải được nguyên liệu của mẻ${x.message ? ': ' + esc(x.message) : ''}</div>`; return; }
        B = x.data; C = c && c.ok ? c.data : null; render();
      });
    };
    function top() {
      const N = B.countTotal, miss = B.countShort + B.countNone, act = B.canIssue && canShort();
      if (!N) return '<div class="bm-card bm-empty"><h2>Công thức của mẻ chưa có nguyên liệu</h2></div>';
      if (!B.listIssue.length) {
        return `<div class="bm-card bm-empty"><span class="tag red">Chưa xuất nguyên liệu</span><h2>Mẻ cần ${N} nguyên liệu${B.warehouseCount ? ' từ ' + B.warehouseCount + ' kho' : ''}</h2>
          <p>${B.plannedStart ? `Bếp bắt đầu nấu lúc <b>${esc(hm(B.plannedStart))}</b>. ` : ''}Tạo phiếu xuất nháp để nhân viên kho soạn hàng – lô chọn theo hạn dùng sớm nhất, nhân viên kho quét tem khi lấy.</p>
          <div class="bm-acts" style="justify-content:center">${act && miss ? `<button class="btn primary" data-go>Tạo phiếu xuất ${miss} nguyên liệu</button>` : ''}<button class="btn" data-print>In phiếu lĩnh</button></div>
          <p class="muted small" style="margin-top:12px">Hoặc kho xuất gộp cả ca ở <a class="lk" href="javascript:void 0" data-scm>Kho › Xuất kho</a>.</p></div>`;
      }
      const pc = k => k / N * 100;
      const okN = B.countReceived, ok2 = B.listLine.reduce((s, o) => s + (o.listLot || []).filter(l => l.scan === 'ok').length, 0);
      const chips = [['all', 'Tất cả', N], ['need', 'Cần xử lý', miss + B.countDraft + B.countUnitMissing], ['dev', 'Lệch FEFO', B.countDeviation], ['ok', 'Đủ', B.countOk]].filter(c => c[0] === 'all' || c[2]);
      return `<div class="bm-card bm-sum"><div><h2>${miss || B.countDraft ? `Kho đã xuất đủ ${okN} / ${N} nguyên liệu – ${[miss ? `còn ${miss} thiếu` : '', B.countDraft ? `${B.countDraft} chờ ghi sổ` : ''].filter(Boolean).join(', ')}` : `Kho đã xuất đủ ${okN} / ${N} nguyên liệu`}</h2>
        <div class="muted small">Theo công thức ${esc(B.recipeVersion || '')} (khóa khi ra lệnh) × ${U.num(B.plannedPortions)} suất, đã cộng hao hụt sơ chế · quét tem ${ok2} lô đúng${B.countDeviation ? `, <span class="bm-wn">${B.countDeviation} lệch FEFO có lý do</span>` : ''}</div>
        <div class="bm-bar"><i style="width:${pc(okN)}%;background:#6E9632"></i><i style="width:${pc(B.countDraft)}%;background:#7FA6D6"></i><i style="width:${pc(miss + B.countUnitMissing)}%;background:#E07A6E"></i></div></div>
        <div class="bm-acts">${act && miss ? `<button class="btn primary" data-go>Xuất phần còn thiếu (${miss})</button>` : ''}${B.countDraft ? '<button class="btn" data-post>Ghi sổ phiếu nháp</button>' : ''}<button class="btn" data-print>In phiếu lĩnh</button></div>
        <div class="bm-chips">${chips.map(c => `<button class="bm-chip ${F === c[0] ? 'on' : ''}" data-f="${c[0]}">${c[1]} <em>${c[2]}</em></button>`).join('')}</div></div>`;
    }
    function side() {
      const iss = B.listIssue.length ? B.listIssue.map(i => `<div class="bm-iss">${issueLink(i.id, i.issueNumber)}<span class="tag ${i.status === 'Issued' ? 'green' : i.status === 'Draft' ? 'blue' : ''}">${esc(i.statusName || i.status || '')}</span>
          <span class="muted small">${esc(i.warehouseName || '')} · ${i.lineCount} dòng · ${esc(i.issuedBy || (i.status === 'Draft' ? 'chờ nhân viên kho' : ''))}</span><span class="muted small">${esc(hm(i.at))}</span></div>`).join('')
        : '<div class="bm-iss"><span class="muted small">Chưa có phiếu xuất cho mẻ này.</span></div>';
      let cost = '';
      if (C) {
        const head = C.estimated ? 'Chi phí nguyên liệu dự kiến' : 'Chi phí nguyên liệu đã xuất';
        const dp = C.differencePercent;
        cost = `<div class="bm-card"><h3>Chi phí nguyên liệu</h3><div class="bm-cost"><div class="muted small">${head}</div><div class="bm-big">${C.issuedCost == null ? '–' : U.money(C.issuedCost)}</div><div class="bm-kv">
          <span>Theo suất</span><span>${C.perServing == null ? '–' : U.money(C.perServing)}</span>
          ${C.estimated ? `<span>Nguồn</span><span>Giá thành chuẩn${B.recipeVersion ? ' công thức ' + esc(B.recipeVersion) : ''}</span>` : `<span>Định mức</span><span>${C.standardPerServing == null ? 'chưa có giá thành chuẩn' : U.money(C.standardPerServing) + ' / suất'}</span>
          <span>Chênh</span><span class="${dp > 0 ? 'bm-wn' : ''}">${B.countShort + B.countNone ? 'chưa đủ – còn thiếu nguyên liệu' : dp == null ? '–' : (dp > 0 ? '+' : '') + U.num(dp, 1) + ' %'}${C.reason ? `<div class="muted small">${esc(C.reason)}</div>` : ''}</span>`}</div></div></div>`;
      }
      return `<div class="bm-side"><div class="bm-card"><h3>Phiếu xuất của mẻ <a class="lk small" href="javascript:void 0" data-scm>Mở Xuất kho ›</a></h3>${iss}</div>${cost}</div>`;
    }
    function render() {
      const L = B.listLine, V = F === 'all' ? L : L.filter(o => F === 'need' ? ['short', 'none', 'draft', 'unit'].includes(o.status) : o.status === F);
      const rows = V.map(o => { const i = L.indexOf(o), op = open.has(i);
        return `<tr class="bm-row k-${o.status} ${op ? 'open' : ''}" data-i="${i}"><td><div class="bm-nm"><span class="bm-car">▶</span>${esc(o.ingredientName || '')}${o.storageName ? ` <span class="bm-st ${ST[o.storageName] || ''}">${esc(o.storageName)}</span>` : ''}</div><div class="muted small">${f(o.quantityPerServing)} ${esc(o.recipeUnitName || '')} / suất${o.warehouseName ? ' · ' + esc(o.warehouseName) : ''}</div></td>
          <td class="n">${f(o.required)} ${esc(o.unitName || '')}</td><td class="n">${o.issued ? f(o.issued) + ' ' + esc(o.unitName || '') : '<span class="muted small">0</span>'}</td><td class="n">${diff(o)}</td><td>${lotsCell(o)}</td><td>${stat(o)}</td></tr>${op ? `<tr class="bm-sub"><td colspan="6">${lotTable(o)}</td></tr>` : ''}`; }).join('');
      const cards = V.map(o => { const i = L.indexOf(o), op = open.has(i);
        return `<div class="bm-mi k-${o.status}" data-i="${i}"><div class="bm-r1"><span class="bm-nm">${esc(o.ingredientName || '')}${o.storageName ? ` <span class="bm-st ${ST[o.storageName] || ''}">${esc(o.storageName)}</span>` : ''}</span>${stat(o)}</div>
          <div class="bm-r2"><span>Cần <b>${f(o.required)} ${esc(o.unitName || '')}</b></span><span>Đã xuất <b>${f(o.issued)}</b></span><span>${(o.listLot || []).length ? o.listLot.length + ' lô' : ''}</span></div>${op ? lotLines(o) : ''}</div>`; }).join('');
      box.innerHTML = `<div class="bm">${top()}<div class="bm-grid"><div class="bm-card" style="overflow:hidden">
        <div class="bm-table"><table><thead><tr><th>Nguyên liệu</th><th class="n">Cần</th><th class="n">Đã xuất</th><th class="n">Chênh</th><th>Lô (HSD)</th><th>Trạng thái</th></tr></thead><tbody>${rows || '<tr><td colspan="6" class="muted small">Không có nguyên liệu trong bộ lọc này.</td></tr>'}</tbody></table></div>
        <div class="bm-list">${cards || '<div class="muted small" style="padding:12px">Không có nguyên liệu trong bộ lọc này.</div>'}</div>
        <div class="bm-foot"><span>Bấm một dòng để xem lô đã xuất · số lượng theo đơn vị kho</span><span>Dung sai đủ: ± ${U.num(B.tolerancePercent, 1)} %</span></div></div>${side()}</div></div>`;
      box.querySelectorAll('[data-go]').forEach(b => b.onclick = () => shortageDialog(B, load));
      box.querySelectorAll('[data-print]').forEach(b => b.onclick = () => printSheet(B));
      box.querySelectorAll('[data-scm]').forEach(b => b.onclick = () => APP.go('scm-issue'));
      box.querySelectorAll('[data-post]').forEach(b => b.onclick = () => { const d = B.listIssue.find(i => i.status === 'Draft'); if (d) APP.openDetail('MaterialIssue', d.id); });
      box.querySelectorAll('[data-iss]').forEach(a => a.onclick = e => { e.stopPropagation(); APP.openDetail('MaterialIssue', a.dataset.iss); });
      box.querySelectorAll('[data-f]').forEach(b => b.onclick = () => { F = b.dataset.f; render(); });
      box.querySelectorAll('.bm-row,.bm-mi').forEach(r => r.onclick = e => { if (e.target.closest('a')) return; const i = +r.dataset.i; open.has(i) ? open.delete(i) : open.add(i); render(); });
    }
    load();
  }

  APP.batchMaterial = pane;
})();

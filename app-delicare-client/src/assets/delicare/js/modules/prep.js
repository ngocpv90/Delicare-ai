/* SCB-1.4 (D-161 c – mockup M2 prep-kitchen-store): Kho › Sơ chế hôm nay (#/scm-prep) – máy tính bảng tại khu sơ chế.
 * Kho giao hàng thô (nút Giao sơ chế trên phiếu nhận) → bếp sơ chế → cân 1 số sau sơ chế → máy chủ tính hao hụt, chia theo NCC theo tỷ lệ khối lượng (R4),
 * nhập kho dạng sơ chế (chế độ Đầy đủ: xuất lô thô + nhập lô sơ chế giữ tổng tiền) hoặc chỉ ghi số (chế độ Chỉ đo – tồn không đổi).
 * Chip Chờ cân sau / Đã nhập kho / Thiếu số cân (phiếu ngày trước chưa cân). Đo đối chứng: cân riêng từng NCC / lô.
 * SCB-1.4b (D-162 b, e): lịch đo đối chứng (cảnh báo đầu màn + trên phiếu, bỏ qua phải ghi lý do), ô quét tem lô thô để giao sơ chế.
 * API: PrepOrder/GetBoard · GetDetail · SetOutput · Post · Cancel · ScanLot. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'scm-prep', TABLES = ['PrepOrder', 'PrepOrderLine', 'MaterialLot', 'InventoryBalance', 'InventoryTransaction'];
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'SCB', grp: 'Quản lý Kho', fn: 'Phiếu sơ chế trong ngày', id: ID, name: 'Sơ chế hôm nay', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  const st = { tab: 'waiting', sel: null, control: false };
  const kg = (v, d) => (v === null || v === undefined || v === '' ? '–' : U.num(v, d === undefined ? 1 : d));
  // 64,5 (kiểu Việt – dấu chấm là phân nghìn) hoặc 64.5 (bàn phím số máy tính bảng).
  const parse = v => { let t = String(v || '').trim().replace(/\s/g, ''); if (!t) return null; t = t.includes(',') ? t.replace(/\./g, '').replace(',', '.') : t; const n = Number(t); return isFinite(n) ? n : null; };
  const pct = (inp, out) => (inp > 0 && out !== null ? (inp - out) / inp * 100 : null);
  const time = v => (v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '');

  /** Chia số sau theo tỷ lệ khối lượng (giống máy chủ – dòng cuối nhận phần còn lại). */
  function split(lines, out) {
    const inp = lines.reduce((s, l) => s + l.inputQuantity, 0);
    let given = 0;
    return lines.map((l, i) => { const share = i === lines.length - 1 ? out - given : Math.round(out * l.inputQuantity / inp * 10000) / 10000; given += share; return share; });
  }

  function card(o, board, perm, rerender) {
    const unit = esc(o.unitName || 'kg'), full = board.mode === 'FULL', canEdit = perm.edit !== false && o.canPost;
    const lines = o.listLine || [];
    const rows = lines.map(l => `<tr><td style="white-space:normal;word-break:break-word">${esc(l.supplierName || 'Không rõ NCC')} <span class="small muted">· lô ${esc(l.lotNumber || '–')}</span>${l.goodsReceiptNumber ? `<div class="small muted">${esc(l.goodsReceiptNumber)}</div>` : ''}</td><td class="num">${kg(l.inputQuantity)} ${unit}</td>`
      + `<td class="num" data-ctl style="display:${st.control ? '' : 'none'}"><input class="input" data-lo="${esc(l.id)}" inputmode="decimal" placeholder="sau" value="${st.control && l.outputQuantity != null ? U.num(l.outputQuantity, 3) : ''}" style="width:90px;text-align:right" ${canEdit ? '' : 'disabled'}></td></tr>`).join('');
    const avg = o.averageWastePercent30;
    return `<div class="card panel">
      <div class="spread mb" style="align-items:flex-start;gap:8px"><div><b style="font-size:18px">${esc(o.ingredientName || '')}</b>
        <div class="small muted">${esc(o.prepOrderNumber || '')} · kho giao ${time(o.createdDate)}${o.createdByName ? ' · ' + esc(o.createdByName) : ''} · ${esc(o.warehouseName || '')}</div></div>
        ${UI.tag(o.statusName || '', o.status === 'Posted' ? 'green' : o.prepDate && new Date(o.prepDate) < new Date(board.date) ? 'red' : 'orange')}</div>
      <div class="small muted" style="margin-bottom:6px">Trước sơ chế (kho đã cân)</div>
      <div class="table-wrap"><table class="table dc-table"><tbody>${rows}<tr><td><b>Tổng</b></td><td class="num"><b>${kg(o.inputQuantity)} ${unit}</b></td><td data-ctl style="display:${st.control ? '' : 'none'}"></td></tr></tbody></table></div>
      <div style="margin:16px 0 6px;font-weight:600">Sau sơ chế (bếp cân)</div>
      <div class="row-flex" style="gap:10px;align-items:center"><input class="input" id="ppOut" inputmode="decimal" aria-label="Khối lượng sau sơ chế" value="${o.outputQuantity != null ? U.num(o.outputQuantity, 3) : ''}" placeholder="0,0"
        style="font-size:28px;font-weight:700;height:60px;max-width:220px;text-align:right" ${canEdit && !st.control ? '' : 'disabled'}><span style="font-size:18px;font-weight:700">${unit}</span></div>
      <div id="ppCalc" class="mt" style="padding:12px;border-radius:10px;background:#FFF3E8"></div>
      ${o.controlRequired ? `<div class="notice warn mt" style="margin-bottom:0">${I('alert')}<div><b>Hôm nay đo đối chứng nguyên liệu này</b>Sơ chế riêng và cân riêng từng nhà cung cấp; bỏ qua phải ghi lý do.</div></div>` : ''}
      <label style="display:flex;gap:8px;align-items:center;margin-top:12px"><input type="checkbox" id="ppCtl" style="width:18px;height:18px" ${st.control ? 'checked' : ''} ${canEdit && lines.length > 1 ? '' : 'disabled'}> Đo đối chứng (sơ chế riêng từng NCC)</label>
      ${canEdit ? `<button class="btn primary" id="ppGo" style="width:100%;margin-top:14px;height:52px;font-size:16px">${I('check')} <span id="ppGoTxt"></span></button>
        <div class="row-flex mt" style="gap:8px;justify-content:space-between;flex-wrap:wrap"><span class="small muted">${full ? 'Nhập kho: xuất lô thô và nhập lô dạng sơ chế, giữ nguyên tổng tiền.' : 'Chế độ Chỉ đo: chỉ ghi số và hao hụt, tồn kho không đổi.'}</span><button class="btn sm" id="ppCancel">Hủy phiếu</button></div>` : ''}
      ${avg != null ? '' : '<div class="small muted mt">Chưa có số đo 30 ngày trước của nguyên liệu này để so.</div>'}
    </div>`;
  }

  function bind(el, o, board, perm, rerender) {
    const out = el.querySelector('#ppOut'), calc = el.querySelector('#ppCalc'), go = el.querySelector('#ppGo'), goTxt = el.querySelector('#ppGoTxt'), ctl = el.querySelector('#ppCtl');
    const lines = o.listLine || [], unit = o.unitName || 'kg', full = board.mode === 'FULL', name = (o.preppedIngredientName || o.ingredientName || '').replace(/\s*\(.*\)\s*$/, '');
    const lineOuts = () => lines.map(l => parse((el.querySelector(`[data-lo="${l.id}"]`) || {}).value));
    const current = () => {
      if (st.control) { const v = lineOuts(); return v.every(x => x !== null) ? { total: v.reduce((s, x) => s + x, 0), per: v } : { total: null, per: v }; }
      const t = parse(out && out.value); return { total: t, per: t === null ? [] : split(lines, t) };
    };
    const draw = () => {
      const c = current(), w = pct(o.inputQuantity, c.total), avg = o.averageWastePercent30;
      if (c.total === null || w === null) { calc.innerHTML = `<span class="muted">Nhập số cân sau để xem hao hụt${lines.length > 1 ? ' và phần chia cho từng NCC' : ''}.</span>`; }
      else if (c.total <= 0 || c.total > o.inputQuantity) { calc.innerHTML = `<b class="bad">Số sau sơ chế phải lớn hơn 0 và không vượt ${kg(o.inputQuantity)} ${esc(unit)}</b>`; }
      else {
        const diff = avg != null ? w - avg : null, warn = diff != null && Math.abs(diff) > (board.alertDeviationPoints || 5);
        const cmp = avg != null ? ` <span class="small">· TB 30 ngày ${kg(avg)} % → ${Math.abs(diff) < 0.05 ? 'bằng TB' : (diff > 0 ? 'cao hơn ' : 'thấp hơn ') + kg(Math.abs(diff)) + ' điểm'}</span>` : '';
        const share = lines.length > 1 ? `<div class="small" style="margin-top:6px">${st.control ? 'Hao hụt từng NCC: ' : 'Chia theo khối lượng: '}${lines.map((l, i) => `${esc(l.supplierName || 'NCC')} ${kg(l.inputQuantity - c.per[i])} ${esc(unit)}${st.control ? ` (${kg(pct(l.inputQuantity, c.per[i]))} %)` : ''}`).join(' · ')}</div>` : '';
        const money = o.inputAmount > 0 ? `<div class="small muted" style="margin-top:6px">Giá trị chuyển nguyên: ${U.money(o.inputAmount)} → ${kg(c.total)} ${esc(unit)} sơ chế = ${U.money(o.inputAmount / c.total)}/${esc(unit)}</div>` : '';
        calc.innerHTML = `<b class="${warn ? 'bad' : 'warn'}">Hao hụt ${kg(w)} %</b>${cmp}${share}${money}`;
      }
      if (goTxt) goTxt.textContent = c.total ? (full ? `Nhập kho ${kg(c.total)} ${unit} ${name} (sơ chế)` : `Ghi số ${kg(c.total)} ${unit} ${name}`) : (full ? 'Nhập kho' : 'Ghi số');
    };
    if (out) out.oninput = draw;
    el.querySelectorAll('[data-lo]').forEach(i => i.oninput = draw);
    if (ctl) ctl.onchange = () => {
      st.control = ctl.checked;
      el.querySelectorAll('[data-ctl]').forEach(c => c.style.display = st.control ? '' : 'none');
      if (out) out.disabled = st.control;
      draw();
    };
    draw();
    if (go) go.onclick = () => {
      const c = current();
      if (c.total === null) return UI.toast(st.control ? 'Nhập số cân sau cho từng NCC / lô' : 'Nhập số cân sau sơ chế', 'warn');
      const json = { id: o.id, isControl: st.control, outputQuantity: st.control ? null : c.total, listLine: st.control ? lines.map((l, i) => ({ id: l.id, outputQuantity: c.per[i] })) : [] };
      // D-162 b: ngày đo đối chứng mà không cân riêng từng NCC → hỏi lý do bỏ qua trước khi gửi.
      if (o.controlRequired && !st.control && !json.skipControlReason) {
        return UI.modal({
          title: 'Bỏ đo đối chứng hôm nay?', sub: esc(o.ingredientName || '') + ' – hôm nay theo lịch phải sơ chế riêng từng nhà cung cấp.',
          body: '<label class="small">Lý do bỏ qua</label><textarea class="input" id="ppSkip" rows="3" style="width:100%" placeholder="Hàng về trễ, thiếu người, đã trộn trước khi cân…"></textarea>',
          foot: `<button class="btn" data-close>Quay lại cân riêng</button><button class="btn primary" id="ppSkipGo">Ghi lý do và tiếp tục</button>`,
          onMount: (m, close) => {
            m.querySelector('#ppSkipGo').onclick = () => {
              const why = m.querySelector('#ppSkip').value.trim();
              if (why.length < 3) return UI.toast('Nhập lý do bỏ đo đối chứng', 'warn');
              close(); json.skipControlReason = why; send(json);
            };
          },
        });
      }
      send(json);
    };
    const send = json => {
      go.disabled = true;
      Store.act('PrepOrder/Post', { json, tables: TABLES }).then(r => {
        go.disabled = false;
        if (!r.ok) return;
        const d = r.res && r.res.data;
        UI.toast(esc((r.res && r.res.responseMessage) || 'Đã nhập kho'), 'ok');
        st.sel = null; st.control = false; rerender();
        if (d && d.outputLotId && APP.lotLabels && perm.print !== false) {
          UI.confirm ? UI.confirm(`In tem cho lô sơ chế ${esc(d.outputLotNumber || '')}?`, () => APP.lotLabels([{ id: d.outputLotId, lotNumber: d.outputLotNumber, ingredientName: d.preppedIngredientName }]))
            : APP.lotLabels([{ id: d.outputLotId, lotNumber: d.outputLotNumber, ingredientName: d.preppedIngredientName }]);
        }
      });
    };
    const cancel = el.querySelector('#ppCancel');
    if (cancel) cancel.onclick = () => UI.modal({
      title: 'Hủy phiếu sơ chế ' + (o.prepOrderNumber || ''), sub: 'Dòng phiếu nhận trở lại trạng thái chưa giao sơ chế – kho giao lại được.',
      body: '<label class="small">Lý do hủy</label><textarea class="input" id="ppWhy" rows="3" style="width:100%" placeholder="Giao nhầm nguyên liệu, giao trùng…"></textarea>',
      foot: `<button class="btn" data-close>Đóng</button><button class="btn primary" id="ppDoCancel">Hủy phiếu</button>`,
      onMount: (m, close) => {
        m.querySelector('#ppDoCancel').onclick = () => {
          const reason = m.querySelector('#ppWhy').value.trim();
          if (!reason) return UI.toast('Nhập lý do hủy phiếu sơ chế', 'warn');
          Store.act('PrepOrder/Cancel', { form: { id: o.id, reason }, tables: TABLES }).then(r => { if (!r.ok) return; UI.toast(esc(r.res.responseMessage || 'Đã hủy'), 'ok'); close(); st.sel = null; rerender(); });
        };
      },
    });
  }

  const sideRow = (o, active) => `<button class="spread" data-sel="${esc(o.id)}" style="width:100%;text-align:left;border:0;border-bottom:1px solid var(--line);background:${active ? '#EFF5E5' : 'transparent'};padding:10px 4px;gap:8px;min-height:48px">`
    + `<span><b>${esc(o.ingredientName || '')}</b><br><span class="small muted">${(o.listLine || []).map(l => `${esc(l.supplierName || 'NCC')} ${kg(l.inputQuantity)}`).join(' · ')}</span></span><span style="white-space:nowrap">${kg(o.inputQuantity)} ${esc(o.unitName || 'kg')}</span></button>`;

  const postedRow = o => {
    const bad = o.wasteAlert ? 'bad' : 'good';
    return `<div class="spread" style="border-bottom:1px solid var(--line);padding:8px 0;gap:8px"><span style="min-width:0;word-break:break-word"><b>${esc(o.ingredientName || '')}</b> <span class="small muted">${esc((o.listLine || []).map(l => l.supplierName || '').filter(Boolean).join(', '))}</span><br>`
      + `<span class="small muted">${kg(o.inputQuantity)} → ${kg(o.outputQuantity)} ${esc(o.unitName || 'kg')}${o.outputLotNumber ? ' · lô ' + esc(o.outputLotNumber) : ''}${o.isControl ? ' · đo đối chứng' : ''}</span></span><span style="white-space:nowrap;text-align:right"><span class="${bad}">${kg(o.wastePercent)} %</span>${o.outputLotId && APP.lotLabels && Store.perm(ID).print !== false ? ` <button class="btn sm" data-tag="${esc(o.id)}" title="In tem lô sơ chế">${I('lot')} Tem</button>` : ''}</span></div>`;
  };

  APP.register(ID, (el, f) => {
    f = f || FN[ID];
    const perm = Store.perm(ID), rerender = () => APP.SCREENS[ID](el, f, {});
    el.innerHTML = APP.header(f, '', { noNote: true })
      + '<div class="small muted mb">Kho giao hàng thô → bếp sơ chế → cân 1 số sau sơ chế → hệ thống tự tính hao hụt, chia theo nhà cung cấp, nhập kho dạng sơ chế.</div>'
      + '<div id="ppBody"><div class="muted small">Đang tải…</div></div>';
    Store.query('PrepOrder/GetBoard', {}).then(x => {
      if (!el.isConnected) return;
      const body = el.querySelector('#ppBody');
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được phiếu sơ chế')}</div>`; return; }
      const b = x.data;
      if (!b.enabled) { body.innerHTML = '<div class="card panel"><b>Chưa bật sơ chế trên bản cài này.</b><div class="small muted mt">Phiếu sơ chế dùng khi bếp cân hàng sau sơ chế để tính hao hụt theo nhà cung cấp. Liên hệ quản trị viên để bật.</div></div>'; return; }
      const chip = (k, l, n) => `<button class="chip ${st.tab === k ? 'active' : ''}" data-tab="${k}" style="font-size:13px;padding:8px 14px;min-height:40px">${l} <b>${U.num(n)}</b></button>`;
      // D-162 e: quét tem lô thô để giao sơ chế (kho / bếp có quyền Thêm).
      let html = perm.add !== false && APP.lotScanBox ? '<div class="card panel mb" id="ppScan"></div>' : '';
      // D-162 b: lịch đo đối chứng hôm nay.
      const ctl = b.listControl || [];
      if (ctl.length) html += `<div class="notice warn mb">${I('alert')}<div><b>Hôm nay đo đối chứng</b>${ctl.map(c => `${esc(c.ingredientName || '')} – sơ chế riêng ${esc((c.listSupplierName || []).join(' / '))}${c.done ? ' <span class="good">✓ đã đo</span>' : c.skipReason ? ` <span class="small muted">(bỏ qua: ${esc(c.skipReason)})</span>` : ''}`).join('<br>')}</div></div>`;
      html += `<div class="row-flex mb" style="gap:8px;flex-wrap:wrap">${chip('waiting', 'Chờ cân sau', b.countWaiting)}${chip('posted', b.mode === 'FULL' ? 'Đã nhập kho' : 'Đã ghi số', b.countPosted)}${chip('missing', 'Thiếu số cân', b.countMissing)}<span class="small muted" style="margin-left:auto">${U.date(b.date)} · chế độ ${esc(b.modeName || '')}</span></div>`;
      const pool = st.tab === 'missing' ? b.listMissing : b.listWaiting;
      const posted = `<div class="card panel"><b>${b.mode === 'FULL' ? 'Đã nhập kho hôm nay' : 'Đã ghi số hôm nay'}</b>${b.listPosted.length ? b.listPosted.map(postedRow).join('') : '<div class="small muted mt">Chưa có phiếu nào.</div>'}</div>`;
      if (st.tab === 'posted') {
        html += posted;
      } else if (!pool.length) {
        html += `<div class="grid g-main"><div class="card panel muted">${st.tab === 'missing' ? 'Không có phiếu ngày trước còn thiếu số cân.' : 'Chưa có hàng chờ cân sau. Kho bấm "Giao sơ chế" trên phiếu nhận hàng để chuyển hàng thô sang đây.'}</div>${posted}</div>`;
      } else {
        const sel = pool.find(o => o.id === st.sel) || pool[0];
        st.sel = sel.id;
        if (st.ctlFor !== sel.id) { st.ctlFor = sel.id; st.control = !!sel.controlRequired && (sel.listLine || []).length > 1 && perm.edit !== false; }
        const others = pool.filter(o => o.id !== sel.id);
        html += `<div class="grid g-main"><div id="ppCard" style="min-width:0">${card(sel, b, perm, rerender)}</div><div style="display:flex;flex-direction:column;gap:12px;min-width:0">`
          + `<div class="card panel"><b>${st.tab === 'missing' ? 'Phiếu ngày trước chưa cân' : 'Còn chờ'}</b>${others.length ? others.map(o => sideRow(o, false)).join('') : '<div class="small muted mt">Không còn phiếu khác.</div>'}</div>${posted}</div></div>`;
      }
      body.innerHTML = html;
      const scan = body.querySelector('#ppScan');
      if (scan) {
        const box = APP.lotScanBox(scan, code => Store.act('PrepOrder/ScanLot', { form: { Code: code }, tables: TABLES, quiet: true }).then(r => {
          if (!r.ok) return box.say(I('alert') + ' ' + esc(r.message || 'Không giao sơ chế được lô này'), 'err');
          UI.toast(esc(r.res.responseMessage || 'Đã giao sơ chế'), 'ok');
          st.tab = 'waiting'; st.sel = r.res.data && r.res.data.id; st.ctlFor = null; rerender();
        }), { focus: false, keepFocus: false, placeholder: 'Quét tem lô hàng thô để giao sơ chế (hoặc gõ mã lô) rồi Enter' });
      }
      body.querySelectorAll('[data-tab]').forEach(c => c.onclick = () => { st.tab = c.dataset.tab; st.sel = null; st.control = false; rerender(); });
      body.querySelectorAll('[data-tag]').forEach(c => c.onclick = () => { const o = b.listPosted.find(v => v.id === c.dataset.tag); if (o) APP.lotLabels([{ id: o.outputLotId, lotNumber: o.outputLotNumber, ingredientName: o.preppedIngredientName }]); });
      body.querySelectorAll('[data-sel]').forEach(c => c.onclick = () => { st.sel = c.dataset.sel; st.control = false; rerender(); });
      const cardEl = body.querySelector('#ppCard');
      if (cardEl) bind(cardEl, pool.find(o => o.id === st.sel), b, perm, rerender);
    });
  });
})();

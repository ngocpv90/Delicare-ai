/* SCB-1.4 (D-161 c) → KHO-3.3 (D-182, mockup nhap-hang-so-che-kho bản 4): Kho › Sơ chế hôm nay (#/scm-prep) – máy tính bảng tại khu sơ chế, khuôn danh sách.
 * Tab Chờ sơ chế · Đã cân – chờ Kho nhập · Đã nhập kho · Tất cả (Chỉ đo: Chờ sơ chế · Đã ghi số); Ngày ‹ ›; gõ số cân sau trên dòng → Enter (SetOutput – chế độ Đầy đủ,
 * Hoàn tác 10 giây = UndoWeigh; Chỉ đo: Post chỉ ghi số). Tổ sơ chế KHÔNG có nút Nhập kho – Nhân viên kho nhập kho ở Kho hôm nay (tách nhiệm).
 * "Tách lỗi…" (PrepOrder/SplitDefect → sự cố NCC + trả NCC, không tính hao hụt). Bấm dòng → phiếu chi tiết (đo đối chứng từng NCC, lý do bỏ đo, Hủy phiếu).
 * API: PrepOrder/GetBoard · SetOutput · Post · UndoWeigh · SplitDefect · Cancel · ScanLot (Chỉ đo). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'scm-prep', TABLES = ['PrepOrder', 'PrepOrderLine', 'MaterialLot', 'InventoryBalance', 'InventoryTransaction'];
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'SCB', grp: 'Kho', fn: 'Phiếu sơ chế trong ngày', id: ID, name: 'Sơ chế hôm nay', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  const st = { sel: null, control: false, day: null, close: null };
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
        <div class="row-flex mt" style="gap:8px;justify-content:space-between;flex-wrap:wrap"><span class="small muted">${full ? 'Ghi số cân sau sơ chế – Nhân viên kho nhận lại và nhập kho (tách nhiệm).' : 'Chế độ Chỉ đo: chỉ ghi số và hao hụt, tồn kho không đổi.'}</span><button class="btn sm" id="ppCancel">Hủy phiếu</button></div>` : ''}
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
      if (goTxt) goTxt.textContent = c.total ? `Ghi số ${kg(c.total)} ${unit} ${name}` : 'Ghi số';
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
      // KHO-3.3 (D-182 g): chế độ Đầy đủ – Tổ sơ chế chỉ ghi số cân (SetOutput), Kho nhập kho; Chỉ đo – Post (chỉ ghi số, tồn không đổi).
      Store.act(full ? 'PrepOrder/SetOutput' : 'PrepOrder/Post', { json, tables: TABLES, quiet: true }).then(r => {
        go.disabled = false;
        if (!r.ok) return UI.toast(esc(r.message || 'Không ghi được số cân'), 'err');
        st.sel = null; st.control = false; if (st.close) st.close(); rerender();
        if (full) UI.undoToast(esc((r.res && r.res.responseMessage) || 'Đã ghi số cân') + ' – chờ Kho nhập kho', () => Store.act('PrepOrder/UndoWeigh', { form: { id: o.id }, tables: TABLES }).then(u => { if (u.ok) rerender(); }), board.undoSeconds || 10);
        else UI.toast(esc((r.res && r.res.responseMessage) || 'Đã ghi số'), 'ok');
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
          Store.act('PrepOrder/Cancel', { form: { id: o.id, reason }, tables: TABLES }).then(r => { if (!r.ok) return; UI.toast(esc(r.res.responseMessage || 'Đã hủy'), 'ok'); close(); if (st.close) st.close(); st.sel = null; rerender(); });
        };
      },
    });
  }

  // KHO-3.3 (D-182, mockup bản 4): Tách hàng lỗi khi sơ chế → sự cố NCC (chất lượng) + trả NCC; phần lỗi không tính vào hao hụt.
  function splitDefect(o, rerender) {
    const lines = o.listLine || [];
    UI.modal({
      title: 'Tách hàng lỗi – ' + esc(o.ingredientName || ''), sub: 'Hàng lỗi của NCC (ôi, dập, sai quy cách…) – lập sự cố NCC + trả NCC, không tính vào hao hụt sơ chế.', size: 'sm',
      body: `<label class="small">Nhà cung cấp / lô<select class="select" id="sdLn">${lines.map(l => `<option value="${esc(l.id)}">${esc(l.supplierName || 'NCC')} · lô ${esc(l.lotNumber || '–')} · ${kg(l.inputQuantity)} ${esc(o.unitName || 'kg')}</option>`).join('')}</select></label>`
        + `<label class="small mt">Số lượng lỗi (${esc(o.unitName || 'kg')})<input class="input" id="sdQ" inputmode="decimal" placeholder="0,0"></label><label class="small mt">Lý do<input class="input" id="sdR" placeholder="Ôi, dập, sai quy cách…"></label>`,
      foot: '<button class="btn" data-close>Đóng</button><button class="btn primary" id="sdGo">Tách lỗi</button>',
      onMount: (m, close) => m.querySelector('#sdGo').onclick = () => {
        const q = parse(m.querySelector('#sdQ').value), why = m.querySelector('#sdR').value.trim();
        if (!(q > 0)) return UI.toast('Nhập số lượng lỗi', 'warn');
        if (why.length < 3) return UI.toast('Nhập lý do', 'warn');
        Store.act('PrepOrder/SplitDefect', { form: { Id: o.id, PrepOrderLineId: m.querySelector('#sdLn').value, DefectQuantity: q, Reason: why }, tables: TABLES.concat(['SupplierIssue']) }).then(r => { if (!r.ok) return; close(); UI.toast(esc((r.res && r.res.responseMessage) || 'Đã tách hàng lỗi'), 'ok'); rerender(); });
      },
    });
  }

  function openCard(o, b, perm, rerender) {
    UI.modal({ title: esc(o.prepOrderNumber || 'Phiếu sơ chế'), size: 'lg', body: `<div id="ppCard">${card(o, b, perm, rerender)}</div>`, foot: '<button class="btn" data-close>Đóng</button>',
      onMount: (m, close) => { st.close = close; bind(m.querySelector('#ppCard'), o, b, perm, rerender); } });
  }

  const today = () => U.day(Store.ctx.date || new Date());
  // KHO-5.3 (D-188 f): p.embed = true – vẽ trong tab "Sơ chế" của Việc kho hôm nay: không đầu trang / dải tab riêng, chỉ phiếu chờ cân sau
  // (đã cân → tab Nhập kho; đã nhập kho / đã ghi số → tab Đã xong).
  const view = (el, f, p) => {
    f = f || FN[ID];
    const embed = !!(p && p.embed), perm = Store.perm(ID), rerender = () => view(el, f, p || {});
    el.innerHTML = embed ? '<div id="ppTop"></div><div id="ppBody"><div class="muted small">Đang tải…</div></div><div class="small muted mt" id="ppFoot"></div>'
      : APP.header(f, '', { noNote: true, noSub: true }) + '<div id="ppTop"></div><div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="ppBody"><div class="muted small">Đang tải…</div></div></div><div class="small muted mt" id="ppFoot"></div>';
    const day = st.day || today();
    Store.query('PrepOrder/GetBoard', { date: day }).then(x => {
      if (!el.isConnected) return;
      const body = el.querySelector('#ppBody'); if (!body) return;   // đã rời màn trước khi tải xong (#content dùng chung) – DMTC-4.13
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được phiếu sơ chế')}</div>`; return; }
      const b = x.data, full = b.mode === 'FULL', canEdit = perm.edit !== false;
      if (!b.enabled) { body.innerHTML = '<div><b>Chưa bật sơ chế trên bản cài này.</b><div class="small muted mt">Phiếu sơ chế dùng khi bếp cân hàng sau sơ chế để tính hao hụt theo nhà cung cấp. Liên hệ quản trị viên để bật.</div></div>'; return; }
      const seen = new Set(), all = [];
      [].concat(b.listWaiting || [], b.listMissing || [], b.listPosted || []).forEach(o => { if (seen.has(o.id)) return; seen.add(o.id); all.push(Object.assign({ Id: o.id, stg: o.status === 'Posted' ? 'POSTED' : full && o.outputQuantity != null ? 'WEIGHED' : 'WAIT' }, o)); });
      const rows = embed ? all.filter(o => o.stg === 'WAIT') : all;
      if (embed && APP.khoTabCount) APP.khoTabCount('prep', rows.length);
      // D-162 b: lịch đo đối chứng hôm nay (giữ) · chế độ Chỉ đo giữ ô quét tem lô thô để giao sơ chế (chế độ Đầy đủ: Kho giao ở Kho hôm nay).
      const ctl = b.listControl || [];
      let top = !full && perm.add !== false && APP.lotScanBox ? '<div class="card panel mb" id="ppScan"></div>' : '';
      // KHO-FIX-2.8 (D-222 c): BusinessRules:Prep:ScanAfterPrep bật → thêm ô quét tem hàng thô của phiếu để tới đúng ô cân; tắt (mặc định) → không có giao diện quét, gõ số cân trên dòng.
      const scanOut = full && b.scanAfterPrep && canEdit && APP.lotTaskScan && rows.some(o => o.stg === 'WAIT');
      if (scanOut) top += '<div class="card panel mb" id="ppOutScan"></div>';
      if (ctl.length) top += `<div class="notice warn mb">${I('alert')}<div><b>Hôm nay đo đối chứng</b>${ctl.map(c => `${esc(c.ingredientName || '')} – sơ chế riêng ${esc((c.listSupplierName || []).join(' / '))}${c.done ? ' <span class="good">✓ đã đo</span>' : c.skipReason ? ` <span class="small muted">(bỏ qua: ${esc(c.skipReason)})</span>` : ''}`).join('<br>')}</div></div>`;
      el.querySelector('#ppTop').innerHTML = top;
      const overH = b.prepOverdueHours || 4, hrs = o => (Date.now() - new Date(o.createdDate).getTime()) / 36e5;
      const stTag = o => (o.stg === 'POSTED' ? UI.tag(full ? 'Đã nhập kho' : 'Đã ghi số', 'green') : o.stg === 'WEIGHED' ? UI.tag('Đã cân – chờ Kho nhập', 'blue')
        : hrs(o) > overH ? UI.tag(`Quá ${U.num(hrs(o), 1)} giờ`, 'red') : UI.tag('Chờ sơ chế', 'orange'));
      const editable = o => o.stg === 'WAIT' && canEdit && o.canPost && !(o.controlRequired && (o.listLine || []).length > 1);
      const pre = `<span class="row-flex" style="gap:4px"><button type="button" class="btn" data-pd="-1" aria-label="Ngày trước">‹</button><input type="date" class="input" id="ppDay" value="${day}" style="width:150px" aria-label="Ngày"><button type="button" class="btn" data-pd="1" aria-label="Ngày sau">›</button></span>`;
      const save = (o, v) => {
        if (v == null || v <= 0 || v > o.inputQuantity) return UI.toast(`Số sau sơ chế phải lớn hơn 0 và không vượt ${kg(o.inputQuantity)} ${esc(o.unitName || 'kg')}`, 'warn');
        Store.act(full ? 'PrepOrder/SetOutput' : 'PrepOrder/Post', { json: { id: o.id, isControl: false, outputQuantity: v, listLine: [] }, tables: TABLES, quiet: true }).then(r => {
          if (!r.ok) return UI.toast(esc(r.message || 'Không ghi được số cân'), 'err');
          rerender();
          if (full) UI.undoToast(esc((r.res && r.res.responseMessage) || `Đã ghi ${kg(v)} ${o.unitName || 'kg'} ${o.ingredientName || ''}`) + ' – chờ Kho nhập kho', () => Store.act('PrepOrder/UndoWeigh', { form: { id: o.id }, tables: TABLES }).then(u => { if (u.ok) rerender(); }), b.undoSeconds || 10);
          else UI.toast(esc((r.res && r.res.responseMessage) || 'Đã ghi số'), 'ok');
        });
      };
      const tabs = full
        ? [{ k: 'WAIT', label: 'Chờ sơ chế', warn: true, pred: o => o.stg === 'WAIT' }, { k: 'WEIGHED', label: 'Đã cân – chờ Kho nhập', pred: o => o.stg === 'WEIGHED' }, { k: 'POSTED', label: 'Đã nhập kho', pred: o => o.stg === 'POSTED' }]
        : [{ k: 'WAIT', label: 'Chờ sơ chế', warn: true, pred: o => o.stg === 'WAIT' }, { k: 'POSTED', label: 'Đã ghi số', pred: o => o.stg === 'POSTED' }];
      UI.table(body, {
        rows, navKey: ID, onRow: id => { const o = rows.find(z => z.Id === id); if (o) openCard(o, b, perm, rerender); },
        cols: [{ k: 'prepOrderNumber', label: 'Phiếu', render: o => `<b>${esc(o.prepOrderNumber || '')}</b>` },
          { k: 'ingredientName', label: 'Nguyên liệu → dạng sơ chế', render: o => `${esc(o.ingredientName || '')}${o.preppedIngredientName ? ` → ${esc(o.preppedIngredientName)}` : ''}${o.controlRequired ? '<div class="small warn">Đo đối chứng – bấm dòng để cân riêng từng NCC</div>' : ''}` },
          { k: 'sup', label: 'Nhà cung cấp', render: o => esc([...new Set((o.listLine || []).map(l => l.supplierName || '').filter(Boolean))].join(', ')), sortv: o => ((o.listLine || [])[0] || {}).supplierName || '' },
          { k: 'inputQuantity', label: 'Cân trước (Kho)', num: true, render: o => `${kg(o.inputQuantity)} ${esc(o.unitName || 'kg')}` },
          { k: 'outputQuantity', label: 'Cân sau', num: true, render: o => (editable(o) ? `<input class="input" data-pw="${esc(o.id)}" inputmode="decimal" placeholder="0,0" style="width:100px;text-align:right" aria-label="Cân sau sơ chế">` : o.outputQuantity != null ? `${kg(o.outputQuantity)} ${esc(o.unitName || 'kg')}` : '–') },
          { k: 'wastePercent', label: 'Hao hụt', num: true, render: o => (o.wastePercent != null ? `<span class="${o.wasteAlert ? 'bad' : ''}">${kg(o.wastePercent)} %</span>` : '–') },
          { k: 'createdDate', label: 'Giao lúc', render: o => `${time(o.createdDate)}${o.createdByName ? ' · ' + esc(o.createdByName) : ''}` },
          { k: 'stg', label: 'Trạng thái', render: stTag }],
        actions: o => (editable(o) ? `<button class="btn xs primary" data-pg="${esc(o.id)}">Ghi</button>` : '') + (o.stg !== 'POSTED' && canEdit ? `<button class="btn xs" data-px="${esc(o.id)}">Tách lỗi…</button>` : '')
          + (o.stg === 'POSTED' && o.outputLotId && APP.lotLabels && perm.print !== false ? `<button class="btn xs" data-tag="${esc(o.id)}">${I('lot')} Tem</button>` : ''),
        list2: Object.assign({ item: 'phiếu', unit: 'phiếu', placeholder: 'Tìm phiếu, nguyên liệu, NCC…', pre,
          searchText: o => [o.preppedIngredientName].concat((o.listLine || []).map(l => l.supplierName)).filter(Boolean).join(' '),
        }, embed ? {} : { tabsEl: el.querySelector('[data-dltabs]'), tabs: tabs.concat([{ k: 'all', label: 'Tất cả', pred: () => true }]) }, {
          filters: [{ k: 'ing', label: 'Nguyên liệu', get: o => o.ingredientName || '' }] }),
        after: root => {
          root.querySelectorAll('[data-pw]').forEach(i => i.onkeydown = e => { if (e.key !== 'Enter') return; e.preventDefault(); const o = rows.find(z => z.id === i.dataset.pw); save(o, parse(i.value)); });
          root.querySelectorAll('[data-pg]').forEach(bt => bt.onclick = e => { e.stopPropagation(); const o = rows.find(z => z.id === bt.dataset.pg), i = root.querySelector(`[data-pw="${bt.dataset.pg}"]`); if (o.controlRequired && (o.listLine || []).length > 1) return openCard(o, b, perm, rerender); save(o, parse(i && i.value)); });
          root.querySelectorAll('[data-px]').forEach(bt => bt.onclick = e => { e.stopPropagation(); splitDefect(rows.find(z => z.id === bt.dataset.px), rerender); });
          root.querySelectorAll('[data-tag]').forEach(bt => bt.onclick = e => { e.stopPropagation(); const o = rows.find(v => v.id === bt.dataset.tag); if (o) APP.lotLabels([{ id: o.outputLotId, lotNumber: o.outputLotNumber, ingredientName: o.preppedIngredientName }]); });
          root.querySelectorAll('[data-pd]').forEach(bt => bt.onclick = () => { st.day = U.addDays(day, +bt.dataset.pd); rerender(); });
          const di = root.querySelector('#ppDay'); if (di) di.onchange = () => { st.day = di.value || null; rerender(); };
        },
      });
      el.querySelector('#ppFoot').textContent = full ? 'Tổ sơ chế không có nút Nhập kho – Nhân viên kho nhận lại và nhập kho (tách nhiệm). Gõ số cân sau sơ chế ngay trên dòng → Enter; hàng lỗi: “Tách lỗi…” – không tính vào hao hụt.'
        : 'Chế độ Chỉ đo: gõ số cân sau sơ chế trên dòng → Enter – hệ thống ghi số và hao hụt, tồn kho không đổi.';
      const os = scanOut && el.querySelector('#ppOutScan');
      if (os) APP.lotTaskScan(os, { placeholder: 'Quét tem hàng thô của phiếu sơ chế (hoặc gõ mã lô) rồi Enter để ghi số cân', manual: 'Mất tem: gõ số cân ngay trên dòng của phiếu (chọn tay).',
        match: d => rows.find(o => o.stg === 'WAIT' && (o.listLine || []).some(l => l.lotId === d.id)) || null,
        take: (o, d, box) => {
          if (o.controlRequired && (o.listLine || []).length > 1) return openCard(o, b, perm, rerender);
          if (!editable(o)) return box.say(`${I('alert')} Phiếu ${esc(o.prepOrderNumber || '')} không ghi số cân được ở đây`, 'warn');
          const i = el.querySelector(`[data-pw="${o.id}"]`);
          if (!i) return box.say(`${I('alert')} Phiếu ${esc(o.prepOrderNumber || '')} đang bị ẩn bởi bộ lọc – xóa lọc để thấy dòng`, 'warn');
          box.say(`${esc(o.prepOrderNumber || '')} · ${esc(o.preppedIngredientName || o.ingredientName || '')} – gõ số cân sau rồi Enter`, 'ok');
          const tr = i.closest('tr'); if (tr) { tr.scrollIntoView({ block: 'center' }); tr.querySelectorAll('td').forEach(td => { td.style.background = '#FFFBE8'; }); }
          i.focus();
        } });
      const scan = el.querySelector('#ppScan');
      if (scan) {
        const box = APP.lotScanBox(scan, code => Store.act('PrepOrder/ScanLot', { form: { Code: code }, tables: TABLES, quiet: true }).then(r => {
          if (!r.ok) return box.say(I('alert') + ' ' + esc(r.message || 'Không giao sơ chế được lô này'), 'err');
          UI.toast(esc(r.res.responseMessage || 'Đã giao sơ chế'), 'ok'); rerender();
        }), { focus: false, keepFocus: false, placeholder: 'Quét tem lô hàng thô để giao sơ chế (hoặc gõ mã lô) rồi Enter' });
      }
    });
  };
  APP.register(ID, view);
  APP.khoViews = Object.assign(APP.khoViews || {}, { prep: view });
})();

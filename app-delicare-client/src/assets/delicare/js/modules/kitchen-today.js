/* SCB-2.3 / 2.4b (D-161 e, D-162 g, D-164 e – mockup docs/frontend-handoff/assets/bep-hom-nay): Sản xuất › Bếp hôm nay (#/prod-kitchen-today) – máy tính bảng tổ bếp.
 * Chọn ca → dải 4 bước (① Nhận hàng cho mẻ · ② Đang nấu · ③ Kết thúc mẻ · ④ Giao dư cho kho bảo quản) → mỗi mẻ một dòng, nút đổi theo bước:
 * ① Nhận hàng (chỉ khi bật cân nhận – điểm D): số nhận điền sẵn = số Kho xuất, chỉ sửa dòng lệch; hàng đông lạnh thêm ô "Sau rã đông"; lệch > ngưỡng tô cam (máy chủ báo Nhân viên kho).
 * ② Bắt đầu nấu (APP.batchStart – chưa xuất đủ thì hỏi lý do, D-163 c).
 * ③ Kết thúc mẻ: nhiệt độ lõi + suất ra + lưu mẫu (ProductionBatch/Complete) · cân tỷ lệ chín nguyên liệu chính (KitchenStore/RecordYield) · trả dư + thành phẩm dư
 *   (ProductionBatch/DeclareLeftover – trống = không có dư) → việc "Nhận dư" của Nhân viên kho bảo quản điền sẵn số bếp khai (hàng vào tồn khi kho bảo quản cân và nhận).
 * API: ProductionBatch/GetKitchenToday · GetKitchenReceive · KitchenReceive · DeclareLeftover · Start · Complete · KitchenStore/RecordYield. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'prod-kitchen-today';
  const TABLES = ['ProductionBatche', 'ProductionOrder', 'MaterialIssue', 'MaterialIssueLine', 'TemperatureLog', 'ProductionOutput', 'MealWasteRecord', 'InventoryTransaction'];
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'SCB', grp: 'Sản xuất', fn: 'Bếp hôm nay', id: ID, name: 'Bếp hôm nay', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  const st = { date: '', shift: '', data: null };
  const FINISHED = ['QCPending', 'Passed', 'Failed', 'Packed'];
  const parse = v => { let t = String(v == null ? '' : v).trim().replace(/\s/g, ''); if (!t) return null; t = t.includes(',') ? t.replace(/\./g, '').replace(',', '.') : t; const n = Number(t); return isFinite(n) ? n : null; };
  const kg = (v, d) => (v === null || v === undefined || v === '' ? '–' : U.num(v, d === undefined ? 2 : d));
  const inVal = v => (v === null || v === undefined ? '' : String(Math.round(v * 1000) / 1000).replace('.', ','));
  const hm = v => (v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '');
  const ms = v => (v ? new Date(v).getTime() : 0);

  function css() {
    if (document.getElementById('ktCss')) return;
    const s = document.createElement('style'); s.id = 'ktCss';
    s.textContent = `.kt-shift{display:flex;gap:8px;flex-wrap:wrap;margin-bottom:12px}.kt-shift .chip{min-height:40px;font-size:14px;padding:8px 14px}
.kt-chain{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));border:1px solid var(--line);border-radius:14px;background:#fff;margin-bottom:12px;overflow:hidden}
.kt-st{padding:12px 14px;min-width:0}.kt-st+.kt-st{border-left:1px solid var(--line)}.kt-st b{display:block;font-size:14px}.kt-st .n{font-size:13px;color:var(--muted)}
.kt-st .bar{height:6px;border-radius:4px;background:#EEF1EA;margin-top:8px;overflow:hidden}.kt-st .bar i{display:block;height:100%;background:var(--primary,#91AF42)}
.kt-list{background:#fff;border:1px solid var(--line);border-radius:14px}.kt-row{display:grid;grid-template-columns:72px minmax(0,1fr) auto;gap:14px;align-items:center;padding:12px 16px;border-bottom:1px solid var(--line);min-height:64px}
.kt-row:last-child{border-bottom:0}.kt-tm{font-size:18px;font-weight:700;line-height:1.1}.kt-tm span{display:block;font-size:11px;font-weight:400;color:var(--muted)}
.kt-row .d{font-size:15px;font-weight:600}.kt-row .act{display:flex;gap:8px;flex-wrap:wrap;justify-content:flex-end}.kt-row .act .btn{min-height:44px;font-size:14px}
.kt-ln{display:grid;grid-template-columns:minmax(0,1fr) 110px 120px 110px;gap:10px;align-items:center;padding:8px 0;border-bottom:1px solid var(--line)}
.kt-ln.h{font-size:12px;color:var(--muted);border-bottom:1px solid var(--line)}.kt-ln input.input{width:100%;min-width:0;box-sizing:border-box;height:48px;font-size:18px;font-weight:700;text-align:right}
.kt-ln input.input.warn{border-color:#F07825;background:#FFF3E8}.kt-ln .res{grid-column:1/-1;font-size:12px;color:#C05A12;margin-top:-4px}.kt-ln .res:empty{display:none}
.kt-ln input[type=checkbox]{width:18px;height:18px;min-width:18px;margin:0;flex:none}
.kt-big{display:flex;gap:12px;align-items:center;background:#EFF5E5;border-radius:12px;padding:12px 14px;flex-wrap:wrap}.kt-big input.input{width:150px;height:56px;font-size:24px;font-weight:700;text-align:right}
.kt-sec{margin-top:16px}.kt-sec h4{margin:0 0 6px;font-size:14px}
@media(max-width:860px){.kt-chain{grid-template-columns:repeat(2,minmax(0,1fr))}.kt-st+.kt-st{border-left:0}.kt-st{border-bottom:1px solid var(--line)}
.kt-row{grid-template-columns:60px minmax(0,1fr)}.kt-row .act{grid-column:1/-1;justify-content:stretch}.kt-row .act .btn{flex:1}
.kt-ln{grid-template-columns:minmax(0,1fr) 100px 110px}.kt-ln .x3{display:none}.kt-ln.fz .x3{display:block;grid-column:2/-1}
.modal-footer:has(#ktGo){flex-wrap:wrap}.modal-footer:has(#ktGo) .btn{flex:1 1 auto;min-height:44px}.modal-footer:has(#ktGo) #ktGo{flex-basis:100%;order:-1}}`;
    document.head.appendChild(s);
  }

  /** Bước của mẻ theo trạng thái + tiến độ máy chủ. */
  function stepOf(b, s, d) {
    if (b.status === 'Cancelled') return 'cancel';
    if (b.status === 'Cooking') return 'cook';
    if (FINISHED.includes(b.status)) return s.leftover === 'DONE' ? 'done' : s.leftover === 'DECLARED' ? 'left' : 'end';
    if (d.receiveWeigh && s.issueLines > 0 && s.linesReceived < s.issueLines) return 'recv';
    if (s.issueLines === 0 && s.linesTotal > 0 && s.linesIssued < s.linesTotal) return 'wait';
    return 'ready';
  }
  const TAG = { recv: ['orange', 'Đang nhận hàng'], wait: ['gray', 'Chờ Kho xuất'], ready: ['blue', 'Sẵn sàng nấu'], cook: ['blue', 'Đang nấu'], end: ['orange', 'Chưa giao dư'], left: ['blue', 'Chờ kho bảo quản cân'], done: ['green', 'Xong'], cancel: ['gray', 'Đã hủy'] };

  function row(b, s, d, canEdit, now) {
    const k = stepOf(b, s, d), [c, t] = TAG[k];
    const late = (k === 'recv' || k === 'wait' || k === 'ready') && ms(b.plannedStart) && ms(b.plannedStart) <= now;
    const prog = k === 'cancel' ? '' : FINISHED.includes(b.status) ? (s.leftoverText || (b.actualEnd ? 'Kết thúc ' + hm(b.actualEnd) : ''))
      : d.receiveWeigh && s.issueLines ? `Đã nhận ${U.num(s.linesReceived)}/${U.num(s.issueLines)} dòng phiếu xuất${s.linesDeviation ? ` · <span class="bad">${U.num(s.linesDeviation)} dòng lệch</span>` : ''}`
        : s.linesTotal ? `Kho đã xuất đủ ${U.num(s.linesIssued)}/${U.num(s.linesTotal)} nguyên liệu` : '';
    const started = b.actualStart ? ' · bắt đầu ' + hm(b.actualStart) : '';
    // KBEP-1 (KIT-E16-4): mẻ đã xong hiện suất thực / kế hoạch; (KIT-E16-1) mẻ bắt đầu khi chưa xuất đủ gắn nhãn riêng.
    const qty = FINISHED.includes(b.status) && b.actualQuantity != null ? `${U.num(b.actualQuantity)}/${U.num(b.plannedQuantity)} suất` : `${U.num(b.plannedQuantity)} suất`;
    const shortTag = s.startedShort && k !== 'cancel' ? ' ' + UI.tag('Nấu khi thiếu NL', 'orange') : '';
    const btn = (a, label, primary) => canEdit ? `<button class="btn ${primary ? 'primary' : ''}" data-a="${a}" data-id="${esc(b.id)}">${label}</button>` : '';
    const act = k === 'recv' ? btn('recv', 'Nhận hàng', true) + (late ? btn('start', 'Bắt đầu nấu') : '')
      : k === 'wait' ? `<button class="btn" disabled>Chờ Kho xuất</button>${late ? btn('start', 'Bắt đầu nấu') : ''}`
        : k === 'ready' ? btn('start', 'Bắt đầu nấu', true) + (d.receiveWeigh && s.issueLines ? btn('recv', 'Xem hàng đã nhận') : '')
          : k === 'cook' ? btn('end', 'Kết thúc mẻ', true)
            : k === 'end' ? btn('left', 'Giao dư', true) : '';
    return `<div class="kt-row"><div class="kt-tm">${esc(hm(b.plannedStart))}<span>giờ nấu</span></div>
      <div style="min-width:0"><div class="d">${esc(b.dishName || '')} ${UI.tag(t, c)}${shortTag}${late ? ' ' + UI.tag('Đến giờ nấu', 'red') : ''}</div>
      <div class="small muted">${esc(b.batchNumber || '')} · ${qty}${started}</div>${prog ? `<div class="small">${prog}</div>` : ''}</div>
      <div class="act">${act}</div></div>`;
  }

  // ---------------------------------------------------------------- ① Nhận hàng cho mẻ (điểm cân D)
  function receive(id, reload) {
    Store.query('ProductionBatch/GetKitchenReceive', { id }).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được phiếu xuất của mẻ'), 'err');
      const m = x.data, tol = Number(m.tolerancePercent || 0), lines = m.listLine || [];
      const normal = lines.filter(l => !l.frozen), frozen = lines.filter(l => l.frozen);
      const ln = l => `<div class="kt-ln${l.frozen ? ' fz' : ''}" data-l="${esc(l.materialIssueLineId)}"><div style="min-width:0"><b>${esc(l.ingredientName || '')}</b><div class="small muted">${esc([l.lotNumber && 'lô ' + l.lotNumber, l.warehouseName].filter(Boolean).join(' · '))}</div></div>
        <div class="num">${kg(l.issuedQuantity)} <span class="small muted">${esc(l.unitName || '')}</span></div>
        <input class="input" data-r inputmode="decimal" aria-label="Bếp cân ${esc(l.ingredientName || '')}" value="${inVal(l.receivedQuantity != null ? l.receivedQuantity : l.issuedQuantity)}">
        ${l.frozen ? `<input class="input x3" data-t inputmode="decimal" aria-label="Sau rã đông ${esc(l.ingredientName || '')}" placeholder="sau rã đông" value="${inVal(l.thawedQuantity)}">` : '<span class="x3"></span>'}
        <div class="res"></div></div>`;
      const head = c3 => `<div class="kt-ln h"><span>Nguyên liệu · lô</span><span class="num">Kho xuất</span><span>Bếp cân</span><span class="x3">${c3 || ''}</span></div>`;
      const body = `<div class="notice info mb">${I('help')}<div>${m.sharedNote ? '<b>' + esc(m.sharedNote) + '.</b> ' : ''}Số bếp cân đã điền sẵn bằng số Kho xuất – chỉ sửa dòng cân thấy lệch. Lệch quá ${U.num(tol, 1)}% sẽ tô cam và báo Nhân viên kho.</div></div>`
        + (lines.length ? '' : '<div class="empty">Mẻ chưa có phiếu xuất đã ghi sổ – chờ Kho xuất.</div>')
        + (normal.length ? `<div class="kt-sec"><h4>Hàng từ kho</h4>${head()}${normal.map(ln).join('')}</div>` : '')
        + (frozen.length ? `<div class="kt-sec"><h4>Hàng đông lạnh – cân thêm sau rã đông</h4>${head('Sau rã đông')}${frozen.map(ln).join('')}</div>` : '')
        + ((m.listSupply || []).length ? `<div class="kt-sec"><h4>Kho bảo quản đã cấp cho mẻ</h4>${m.listSupply.map(s => `<div class="small" style="padding:6px 0;border-bottom:1px solid var(--line)">✓ ${esc(s.ingredientName || '')} · ${kg(s.quantity)} ${esc(s.unitName || '')}${s.lotNumber ? ' · lô ' + esc(s.lotNumber) : ''}${s.expiryDate ? ' · hạn giữ ' + hm(s.expiryDate) + ' ' + U.date(s.expiryDate).slice(0, 5) : ''}</div>`).join('')}</div>` : '');
      UI.modal({
        title: 'Nhận hàng cho mẻ · ' + esc(m.dishName || ''), size: 'lg',
        sub: `${esc(m.batchNumber || '')} · ${U.num(m.plannedPortions)} suất${(m.listIssueNumber || []).length ? ' · phiếu ' + esc(m.listIssueNumber.join(', ')) : ''}`,
        body,
        foot: `<button class="btn" data-close>Để sau</button>${lines.length ? '<button class="btn primary" id="ktRcv">Xác nhận nhận cả mẻ</button>' : ''}`,
        onMount: (mm, close) => {
          const check = el => {
            const l = lines.find(z => z.materialIssueLineId === el.dataset.l), r = el.querySelector('[data-r]'), t = el.querySelector('[data-t]'), res = el.querySelector('.res');
            const v = parse(r.value), tv = t ? parse(t.value) : null, msgs = [];
            const dev = v != null && l.issuedQuantity > 0 ? (v - l.issuedQuantity) / l.issuedQuantity * 100 : 0;
            r.classList.toggle('warn', Math.abs(dev) > tol);
            if (Math.abs(dev) > tol) msgs.push(`lệch ${dev > 0 ? '+' : ''}${U.num(dev, 1)}% so với Kho xuất`);
            if (t && tv != null && v > 0) msgs.push(tv > v ? 'số sau rã đông lớn hơn số bếp cân' : `hao hụt rã đông ${U.num((v - tv) / v * 100, 1)}%`);
            res.textContent = msgs.join(' · ');
          };
          mm.querySelectorAll('.kt-ln[data-l]').forEach(el => { el.querySelectorAll('input').forEach(i => i.oninput = () => check(el)); check(el); });
          const go = mm.querySelector('#ktRcv');
          if (go) go.onclick = () => {
            const list = [];
            for (const el of mm.querySelectorAll('.kt-ln[data-l]')) {
              const r = parse(el.querySelector('[data-r]').value), t = el.querySelector('[data-t]'), tv = t ? parse(t.value) : null;
              if (r == null || r <= 0) return UI.toast('Nhập số bếp cân lớn hơn 0 cho mọi dòng', 'warn');
              if (tv != null && (tv <= 0 || tv > r)) return UI.toast('Số sau rã đông phải lớn hơn 0 và không lớn hơn số bếp cân', 'warn');
              list.push({ materialIssueLineId: el.dataset.l, receivedQuantity: r, thawedQuantity: tv });
            }
            Store.act('ProductionBatch/KitchenReceive', { json: { productionBatchId: id, listLine: list }, tables: TABLES }).then(r => {
              if (!r.ok) return;
              close();
              const w = (r.data && r.data.listWarning) || [];
              UI.toast(esc((r.res && r.res.responseMessage) || 'Đã nhận hàng') + (w.length ? '<br>' + w.map(esc).join('<br>') + '<br>Đã báo Nhân viên kho.' : ''), w.length ? 'warn' : 'ok');
              reload();
            });
          };
        },
      });
    });
  }

  // ---------------------------------------------------------------- ③ Kết thúc mẻ + giao dư
  function finish(b, reload, onlyLeftover) {
    Store.query('ProductionBatch/GetKitchenReceive', { id: b.id }).then(x => {
      const m = x.ok && x.data ? x.data : { listLine: [] };
      // Gộp dòng phiếu xuất theo nguyên liệu; nguyên liệu chính = số đã nhận lớn nhất (cân tỷ lệ chín + quy đổi thành phẩm dư).
      const byIng = [];
      (m.listLine || []).forEach(l => {
        let g = byIng.find(z => z.ingredientId === l.ingredientId);
        if (!g) byIng.push(g = { ingredientId: l.ingredientId, name: l.ingredientName, unit: l.unitName || 'kg', qty: 0 });
        // KBEP-1: phiếu xuất cả ca – "đã nhận" của mẻ = phần của mẻ (batchQuantity) theo tỷ lệ số bếp cân / Kho xuất.
        const got = Number(l.thawedQuantity != null ? l.thawedQuantity : l.receivedQuantity != null ? l.receivedQuantity : l.issuedQuantity) || 0;
        const part = l.batchQuantity != null && l.issuedQuantity > 0 ? got * l.batchQuantity / l.issuedQuantity : got;
        g.qty += l.isCountUnit ? Math.round(part) : part; g.count = g.count || !!l.isCountUnit;
      });
      const main = byIng.slice().sort((p, q) => q.qty - p.qty)[0];
      const minC = Number((st.data && st.data.board && st.data.board.coreTempMinC) || 70);
      const top = onlyLeftover ? '' : `<div class="kt-sec" style="margin-top:0"><h4>Suất ra thực tế</h4><div class="kt-big"><input class="input" id="ktQ" inputmode="numeric" value="${esc(b.plannedQuantity)}"><span class="small muted">Điền sẵn bằng kế hoạch – sửa nếu khác</span></div></div>
        <div class="kt-sec"><h4>Nhiệt độ lõi (°C) ${b.isPrep ? '<span class="small muted">– món chuẩn bị, không bắt buộc</span>' : '<span class="req">*</span>'}</h4><div class="kt-big"><input class="input" id="ktT" inputmode="decimal" placeholder="${minC}"><span id="ktTs" class="small muted">Ngưỡng đạt ≥ ${U.num(minC)} °C</span></div>
          <div class="field mt hide" id="ktCa"><label>Hành động khắc phục <span class="req">*</span></label><textarea class="input" id="ktCaT" rows="2" placeholder="vd Gia nhiệt lại 10 phút, đo lại"></textarea>
            <label class="mt" style="display:block">Đo lại sau khắc phục (°C)</label><div class="kt-big" style="margin-top:4px"><input class="input" id="ktT2" inputmode="decimal" placeholder="${minC}"><span id="ktT2s" class="small muted">Lưu cả 2 lần đo vào nhật ký nhiệt độ</span></div></div>
          ${b.isPrep || b.sampleRetained ? '' : '<label class="row-flex mt" style="gap:8px"><input type="checkbox" id="ktS" style="width:20px;height:20px"> Đã lưu mẫu món này trong ca</label>'}</div>
        ${main ? `<div class="kt-sec"><h4>Cân tỷ lệ chín (nguyên liệu chính)</h4><div class="kt-ln h"><span>Nguyên liệu</span><span class="num">Sống vào nồi</span><span>Chín cân được</span><span class="x3">Tỷ lệ</span></div>
          <div class="kt-ln"><div><b>${esc(main.name || '')}</b><div class="small muted">sống = đã nhận − trả dư</div></div><input class="input" id="ktYi" inputmode="decimal" value="${inVal(main.qty)}"><input class="input" id="ktYo" inputmode="decimal" placeholder="kg chín"><b class="x3" id="ktYr" style="display:block">–</b></div>
          <div class="small muted">Không bắt buộc – tỷ lệ chín dùng quy đổi thành phẩm dư và để kho bảo quản cấp đúng số cho mẻ sau.</div></div>` : ''}`;
      const left = byIng.length ? `<div class="kt-sec"><h4>Trả dư nguyên liệu</h4><div class="kt-ln h"><span>Nguyên liệu</span><span class="num">Đã nhận</span><span>Trả dư</span><span class="x3"></span></div>
        ${byIng.map((g, i) => `<div class="kt-ln"><div><b>${esc(g.name || '')}</b><label class="small muted row-flex" style="gap:6px;margin-top:4px"><input type="checkbox" data-u="${i}"> nguyên bao chưa mở</label></div><div class="num">${kg(g.qty)} <span class="small muted">${esc(g.unit)}</span></div><input class="input" data-ret="${i}" inputmode="decimal" placeholder="0"><span class="x3"></span></div>`).join('')}</div>
        ${main ? `<div class="kt-sec"><h4>Thành phẩm dư (món đã nấu)</h4><div class="kt-big"><input class="input" id="ktC" inputmode="decimal" placeholder="0"><span class="small muted">kg ${esc(b.dishName || '')} – đã nấu · <span id="ktCq"></span></span></div></div>` : ''}`
        : '<div class="small muted mt">Mẻ chưa có phiếu xuất đã ghi sổ – không có nguyên liệu để trả dư.</div>';
      UI.modal({
        title: (onlyLeftover ? 'Giao dư · ' : 'Kết thúc mẻ · ') + esc(b.dishName || ''), size: 'lg',
        sub: `${esc(b.batchNumber || '')}${b.actualStart ? ' · bắt đầu ' + hm(b.actualStart) : ''} · ${U.num(b.plannedQuantity)} suất kế hoạch`,
        body: top + left + '<div class="notice info mt">' + I('help') + '<div>Giao dư → tạo việc "Nhận dư" cho Nhân viên kho bảo quản. Hàng chỉ vào tồn kho bảo quản khi Nhân viên kho bảo quản cân và xác nhận.</div></div>',
        foot: `<button class="btn" data-close>Để sau</button><button class="btn" id="ktNone">${onlyLeftover ? 'Không có dư' : 'Kết thúc · không có dư'}</button><button class="btn primary" id="ktGo">${onlyLeftover ? 'Giao dư' : 'Kết thúc &amp; giao dư'}</button>`,
        onMount: (mm, close) => {
          const t = mm.querySelector('#ktT'), ts = mm.querySelector('#ktTs'), ca = mm.querySelector('#ktCa');
          if (t) t.oninput = () => { const v = parse(t.value), ok = v != null && v >= minC; ts.textContent = v == null ? `Ngưỡng đạt ≥ ${U.num(minC)} °C` : ok ? 'Đạt' : 'Dưới ngưỡng'; ts.className = v == null ? 'small muted' : ok ? 'good' : 'bad'; ca.classList.toggle('hide', v == null || ok); };
          const yi = mm.querySelector('#ktYi'), yo = mm.querySelector('#ktYo'), yr = mm.querySelector('#ktYr'), cq = mm.querySelector('#ktCq'), cc = mm.querySelector('#ktC');
          const ratio = () => { const a = parse(yi && yi.value), o = parse(yo && yo.value); return a > 0 && o > 0 ? o / a : null; };
          const sync = () => { const r = ratio(); if (yr) yr.textContent = r ? U.num(r, 2) : '–'; const c = parse(cc && cc.value); if (cq) cq.textContent = c > 0 && r ? `quy về nguyên liệu ≈ ${U.num(c, 2)} ÷ ${U.num(r, 2)} = ${U.num(c / r, 2)} kg ${main.name || ''}` : c > 0 ? 'cân tỷ lệ chín để quy đổi' : ''; };
          [yi, yo, cc].forEach(i => { if (i) i.oninput = sync; });
          const collect = () => {
            const list = [];
            for (let i = 0; i < byIng.length; i++) {
              const v = parse(mm.querySelector(`[data-ret="${i}"]`).value);
              if (v == null || v === 0) continue;
              if (v < 0) return null;
              list.push({ ingredientId: byIng[i].ingredientId, kind: 'RETURN', quantity: v, unopened: !!mm.querySelector(`[data-u="${i}"]`).checked });
            }
            const c = parse(cc && cc.value);
            if (c != null && c < 0) return null;
            if (c > 0) list.push({ ingredientId: main.ingredientId, kind: 'COOKED', quantity: c, unopened: false });
            return list;
          };
          const declare = lines => Store.act('ProductionBatch/DeclareLeftover', { json: { productionBatchId: b.id, listLine: lines }, tables: TABLES, quiet: true });
          const run = none => {
            const lines = none ? [] : collect();
            if (lines == null) return UI.toast('Số dư phải lớn hơn 0', 'warn');
            if (!none && !lines.length) return UI.toast('Chưa nhập số dư nào – bấm "' + (onlyLeftover ? 'Không có dư' : 'Kết thúc · không có dư') + '" nếu không có hàng dư', 'warn');
            const after = msg => declare(lines).then(z => {
              close();
              UI.toast(esc([msg, z.ok ? z.res && z.res.responseMessage : z.message].filter(Boolean).join(' · ')), z.ok ? 'ok' : 'warn');
              reload();
            });
            if (onlyLeftover) return after('');
            const v = parse(t && t.value);
            if (v == null && !b.isPrep) return UI.toast('Nhập nhiệt độ lõi', 'warn');
            const caT = (mm.querySelector('#ktCaT') || {}).value || '';
            if (v != null && v < minC && !caT.trim()) return UI.toast('Dưới ngưỡng – nhập hành động khắc phục', 'warn');
            const sEl = mm.querySelector('#ktS'), v2 = v != null && v < minC ? parse((mm.querySelector('#ktT2') || {}).value) : null;
            Store.act('ProductionBatch/Complete', { json: { id: b.id, coreTemperatureC: v, correctiveAction: caT.trim() || null, recheckTemperatureC: v2, retainSample: !!(sEl && sEl.checked), producedQuantity: parse(mm.querySelector('#ktQ').value) || null, listWaste: [] }, tables: TABLES }).then(r => {
              if (!r.ok) return;
              const bt = (r.data && r.data.batch) || {}, a = parse(yi && yi.value), o = parse(yo && yo.value);
              const qcMsg = [bt.status === 'Passed' || bt.status === 'Packed' ? 'Xong mẻ – hệ thống tự Đạt QC' : 'Xong mẻ – chờ QC'].concat(((r.data && r.data.listWarning) || []).filter(w => /2 lần đo/.test(w))).join(' · ');
              const yieldGo = main && a > 0 && o > 0 ? Store.act('KitchenStore/RecordYield', { json: { productionBatchId: b.id, listLine: [{ ingredientId: main.ingredientId, inputQuantity: a, outputQuantity: o }] }, tables: TABLES, quiet: true }) : Promise.resolve({ ok: true });
              yieldGo.then(() => after(qcMsg));
            });
          };
          mm.querySelector('#ktGo').onclick = () => run(false);
          mm.querySelector('#ktNone').onclick = () => run(true);
        },
      });
    });
  }

  function draw(el, f) {
    const d = st.data, body = el.querySelector('#ktBody'); if (!body) return;
    if (!d) { body.innerHTML = '<div class="muted small">Đang tải…</div>'; return; }
    const board = d.board || {}, shifts = (board.listShift || []).filter(s => s.batchTotal > 0);
    const canEdit = Store.perm(ID).edit !== false, now = Date.now();
    const batches = (board.listBatch || []).filter(b => b.status !== 'Cancelled').sort((p, q) => ms(p.plannedStart) - ms(q.plannedStart));
    const stepMap = {}; (d.listStep || []).forEach(s => { stepMap[s.productionBatchId] = s; });
    const sOf = b => stepMap[b.id] || { linesTotal: 0, linesIssued: 0, linesReceived: 0, linesDeviation: 0, issueLines: 0, leftover: 'NONE' };
    const ks = batches.map(b => stepOf(b, sOf(b), d)), n = a => ks.filter(k => a.includes(k)).length, tot = batches.length || 1;
    const lateRecv = batches.filter((b, i) => ['recv', 'wait'].includes(ks[i]) && ms(b.plannedStart) <= now).length;
    const dev = batches.reduce((a, b) => a + (sOf(b).linesDeviation || 0), 0), waitLeft = n(['left']), needLeft = n(['end']);
    const notes = [lateRecv && `${U.num(lateRecv)} mẻ đến giờ nấu nhưng chưa nhận đủ hàng`, dev && `${U.num(dev)} dòng bếp cân lệch so với Kho xuất quá ${U.num(d.receiveTolerancePercent, 1)}%`,
      needLeft && `${U.num(needLeft)} mẻ đã kết thúc chưa giao dư`, waitLeft && `${U.num(waitLeft)} mẻ đã giao dư – chờ kho bảo quản cân`].filter(Boolean);
    // KBEP-1 (KIT-E16-1): bước ① chỉ đếm mẻ đã có đủ hàng thật (đã nhận đủ / Kho xuất đủ) – mẻ "Nấu khi thiếu NL" không tính.
    const recvDone = batches.filter((b, i) => { const s = sOf(b); return ks[i] !== 'cancel' && !['recv', 'wait'].includes(ks[i]) && !s.startedShort && (!s.linesTotal || s.linesIssued >= s.linesTotal); }).length;
    const chain = [['①', d.receiveWeigh ? 'Nhận hàng cho mẻ' : 'Kho xuất cho mẻ', `${U.num(recvDone)}/${U.num(batches.length)} mẻ đã ${d.receiveWeigh ? 'nhận đủ' : 'có hàng'}`, recvDone / tot],
      ['②', 'Đang nấu', `${U.num(n(['cook']))} mẻ`, n(['end', 'left', 'done']) / tot],
      ['③', 'Kết thúc mẻ', `${U.num(n(['end', 'left', 'done']))}/${U.num(batches.length)} mẻ`, n(['end', 'left', 'done']) / tot],
      ['④', 'Giao dư cho kho bảo quản', `${U.num(waitLeft)} chờ cân · ${U.num(n(['done']))} đã nhận`, n(['done']) / tot]];
    body.innerHTML = `<div class="row-flex mb" style="gap:8px;flex-wrap:wrap;align-items:center"><button class="btn sm icon" id="ktPrev" title="Ngày trước" aria-label="Ngày trước">‹</button><b>${esc(U.date(st.date))}</b><button class="btn sm icon" id="ktNext" title="Ngày sau" aria-label="Ngày sau">›</button>${st.date !== U.iso(new Date()).slice(0, 10) ? '<button class="btn sm" id="ktToday">Hôm nay</button>' : ''}</div>`
      + (shifts.length ? `<div class="kt-shift" role="tablist">${shifts.map(s => `<button type="button" class="chip ${s.shiftId === st.shift ? 'active' : ''}" data-sh="${esc(s.shiftId)}">${esc(s.shiftName || s.shiftCode || '')} · ${U.num(s.batchTotal)} mẻ</button>`).join('')}</div>` : '')
      + (notes.length ? `<div class="notice warn mb">${I('alert')}<div>${notes.join('<br>')}</div></div>` : '')
      + (batches.length ? `<div class="kt-chain">${chain.map(c => `<div class="kt-st"><b>Bước ${c[0]} ${c[1]}</b><span class="n">${c[2]}</span><div class="bar"><i style="width:${Math.round(Math.min(1, c[3]) * 100)}%"></i></div></div>`).join('')}</div>`
        + `<div class="kt-list">${batches.map((b, i) => row(b, sOf(b), d, canEdit, now)).join('')}</div>`
        : `<div class="card panel empty">${shifts.length ? 'Ca này chưa có mẻ nấu.' : 'Ngày này chưa có kế hoạch sản xuất đã phát hành.'}</div>`);
    const reload = () => load(el, f, true);
    body.querySelector('#ktPrev').onclick = () => { st.date = U.addDays(st.date, -1); st.shift = ''; load(el, f, true); };
    body.querySelector('#ktNext').onclick = () => { st.date = U.addDays(st.date, 1); st.shift = ''; load(el, f, true); };
    const td = body.querySelector('#ktToday'); if (td) td.onclick = () => { st.date = U.iso(new Date()).slice(0, 10); st.shift = ''; load(el, f, true); };
    body.querySelectorAll('[data-sh]').forEach(c => c.onclick = () => { st.shift = c.dataset.sh; load(el, f, true); });
    body.querySelectorAll('[data-a]').forEach(btn => btn.onclick = () => {
      const b = batches.find(z => z.id === btn.dataset.id); if (!b) return;
      const a = btn.dataset.a;
      if (a === 'recv') return receive(b.id, reload);
      if (a === 'start') return APP.batchStart(b.id, TABLES, r => { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã bắt đầu nấu'), 'ok'); reload(); });
      if (a === 'end') return finish(b, reload, false);
      if (a === 'left') return finish(b, reload, true);
    });
  }

  function load(el, f, force) {
    const key = st.date + '|' + st.shift;
    if (!force && st.key === key && st.data) return draw(el, f);
    st.key = key; st.data = null; draw(el, f);
    Store.query('ProductionBatch/GetKitchenToday', { ProductionDate: st.date, ShiftId: st.shift || null }).then(x => {
      if (st.key !== key || !el.isConnected) return;
      const body = el.querySelector('#ktBody'); if (!body) return;
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được mẻ trong ngày')}</div>`; return; }
      const shifts = ((x.data.board || {}).listShift || []).filter(s => s.batchTotal > 0);
      if (!st.shift && shifts.length) {
        // Mặc định ca đang chạy: ca đầu tiên còn mẻ chưa xong; hết thì ca cuối.
        const pick = shifts.find(s => s.batchDone < s.batchTotal) || shifts[shifts.length - 1];
        st.shift = pick.shiftId; return load(el, f, true);
      }
      st.data = x.data; draw(el, f);
    });
  }

  APP.register(ID, (el, f) => {
    f = f || FN[ID]; css();
    if (!st.date) st.date = U.iso(new Date()).slice(0, 10);
    el.innerHTML = APP.header(f, '', { noNote: true })
      + '<div class="small muted mb">Tổ bếp: nhận hàng → nấu → kết thúc mẻ → giao dư cho kho bảo quản. Một mẻ một dòng, nút đổi theo bước.</div><div id="ktBody"></div>';
    st.key = ''; load(el, f, true);
  });
})();

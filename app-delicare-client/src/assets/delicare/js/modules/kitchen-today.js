/* SX-1.2 (D-191, D-194 gói 2 – mockup docs/frontend-handoff/assets/san-xuat › Bếp hôm nay): Sản xuất › Bếp hôm nay (#/prod-kitchen-today) – một màn cho mọi việc của bếp trong ca
 * (gộp Mẻ nấu – Điều độ, UI-6.25). Khuôn danh sách gọn: tab Theo giờ (Bếp trưởng / Kế hoạch / COO) · Nhận hàng cho mẻ (chỉ khi bật Prep:KitchenReceiveWeigh) · Nấu · Giao dư · Đã xong;
 * thanh công cụ: tìm · Ngày ‹ › · Ca · Dây chuyền (nhớ theo máy – máy tính bảng tại dây chuyền); chỉ số cạnh tên: x / y mẻ xong · n mẻ trễ · n món chờ công thức.
 * Nhận hàng: số nhận điền sẵn = số Kho xuất, chỉ sửa dòng lệch (SCB-2.3). Nấu: Bắt đầu nấu (APP.batchStart – chưa xuất đủ hỏi lý do, D-163 c) · Bắt đầu cả n mẻ chờ (Bếp trưởng – StartMany)
 * · Xong mẻ… một hộp: nhiệt độ lõi + suất ra + lưu mẫu + hao hụt trong mẻ → đủ điều kiện tự Đạt, chia suất ngay (D-190) · Món chờ công thức (chỉ món đó chờ – D-191 b; Bếp trưởng mở công thức).
 * Giao dư: cân tỷ lệ chín + trả dư + thành phẩm dư → việc "Nhận dư" của Nhân viên kho bảo quản (D-161 / D-188).
 * API: ProductionBatch/GetKitchenToday (+ listWaitRecipe) · GetKitchenReceive · KitchenReceive · Start · StartMany · Complete · DeclareLeftover · KitchenStore/RecordYield. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'prod-kitchen-today';
  const TABLES = ['ProductionBatche', 'ProductionOrder', 'MaterialIssue', 'MaterialIssueLine', 'TemperatureLog', 'ProductionOutput', 'MealWasteRecord', 'InventoryTransaction'];
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'SCB', grp: 'Sản xuất', fn: 'Bếp hôm nay', id: ID, name: 'Bếp hôm nay', types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' };
  const LS = { get: k => { try { return localStorage.getItem(k); } catch (e) { return null; } }, set: (k, v) => { try { localStorage.setItem(k, v); } catch (e) { /* máy chặn lưu */ } } };
  const st = { date: '', shift: '', line: LS.get('dc.ktLine') || '', data: null, time: null, tab: null };
  const FINISHED = ['QCPending', 'Passed', 'Failed', 'Packed'];
  const WASTE = [['SPOILAGE', 'Hư hỏng'], ['PREP_LOSS', 'Hao hụt sơ chế'], ['PACKING_DAMAGE', 'Hỏng khi đóng gói']];
  const parse = v => { let t = String(v == null ? '' : v).trim().replace(/\s/g, ''); if (!t) return null; t = t.includes(',') ? t.replace(/\./g, '').replace(',', '.') : t; const n = Number(t); return isFinite(n) ? n : null; };
  const kg = (v, d) => (v === null || v === undefined || v === '' ? '–' : U.num(v, d === undefined ? 2 : d));
  const inVal = v => (v === null || v === undefined ? '' : String(Math.round(v * 1000) / 1000).replace('.', ','));
  const hm = v => (v ? new Date(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '');
  const ms = v => (v ? new Date(v).getTime() : 0);
  const today = () => U.iso(new Date()).slice(0, 10);

  function css() {
    if (document.getElementById('ktCss2')) return;
    const s = document.createElement('style'); s.id = 'ktCss2';
    s.textContent = `
.kt-ln{display:grid;grid-template-columns:minmax(0,1fr) 110px 120px 110px;gap:10px;align-items:center;padding:8px 0;border-bottom:1px solid var(--line)}
.kt-ln.h{font-size:12px;color:var(--muted);border-bottom:1px solid var(--line)}.kt-ln input.input{width:100%;min-width:0;box-sizing:border-box;height:48px;font-size:18px;font-weight:700;text-align:right}
.kt-ln input.input.warn{border-color:#F07825;background:#FFF3E8}.kt-ln .res{grid-column:1/-1;font-size:12px;color:#C05A12;margin-top:-4px}.kt-ln .res:empty{display:none}
.kt-ln input[type=checkbox]{width:18px;height:18px;min-width:18px;margin:0;flex:none}
.kt-big{display:flex;gap:12px;align-items:center;background:#EFF5E5;border-radius:12px;padding:12px 14px;flex-wrap:wrap}.kt-big input.input{width:150px;height:56px;font-size:24px;font-weight:700;text-align:right}
.kt-g2{display:grid;grid-template-columns:1fr 1fr;gap:12px}.kt-g2 h4,.kt-sec h4{margin:0 0 6px;font-size:14px}.kt-sec{margin-top:16px}
.kt-time{padding:8px 16px 16px}.kt-sel{height:36px;min-width:0;max-width:220px;width:auto}
@media(max-width:860px){.kt-g2{grid-template-columns:1fr}.kt-ln{grid-template-columns:minmax(0,1fr) 100px 110px}.kt-ln .x3{display:none}.kt-ln.fz .x3{display:block;grid-column:2/-1}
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

  // ---------------------------------------------------------------- Xong mẻ… (một hộp: lõi + suất ra + lưu mẫu + hao hụt trong mẻ)
  function doneDlg(b, reload) {
    const minC = Number((st.data && st.data.board && st.data.board.coreTempMinC) || 70);
    UI.modal({
      title: 'Xong mẻ ' + esc(b.batchNumber || '') + ' · ' + esc(b.dishName || ''), size: 'md',
      sub: `${b.actualStart ? 'Bắt đầu ' + hm(b.actualStart) + ' · ' : ''}${U.num(b.plannedQuantity)} suất kế hoạch`,
      body: `<div class="kt-g2"><div><h4>Nhiệt độ lõi (°C) ${b.isPrep ? '<span class="small muted">– món chuẩn bị, không bắt buộc</span>' : '<span class="req">*</span>'}</h4><div class="kt-big"><input class="input" id="ktT" inputmode="decimal" autocomplete="off" placeholder="≥ ${U.num(minC)}"><span id="ktTs" class="small muted">Đạt khi ≥ ${U.num(minC)} °C</span></div></div>
        <div><h4>Suất ra</h4><div class="kt-big"><input class="input" id="ktQ" inputmode="numeric" value="${esc(b.plannedQuantity)}"><span class="small muted">Điền sẵn = kế hoạch</span></div></div></div>
        <div class="field mt hide" id="ktCa"><label>Hành động khắc phục <span class="req">*</span></label><textarea class="input" id="ktCaT" rows="2" placeholder="vd Gia nhiệt lại 10 phút, đo lại"></textarea>
          <label class="mt" style="display:block">Đo lại sau khắc phục (°C)</label><div class="kt-big" style="margin-top:4px"><input class="input" id="ktT2" inputmode="decimal" placeholder="${U.num(minC)}"><span class="small muted">Lưu cả 2 lần đo vào nhật ký nhiệt độ</span></div></div>
        ${b.isPrep ? '' : b.sampleRetained ? `<div class="small mt">${UI.tag('Đã lưu mẫu món này trong ca' + (b.sampleRetainedAt ? ' lúc ' + hm(b.sampleRetainedAt) : ''), 'green')}</div>` : '<label class="row-flex mt" style="gap:8px"><input type="checkbox" id="ktS" style="width:20px;height:20px"> Đã lưu mẫu món này cho ca (hồ sơ ATTP – chỉ tích khi đã lưu thật)</label>'}
        <div class="kt-sec"><h4>Hao hụt trong mẻ (nếu có)</h4><div class="row-flex" style="gap:6px;flex-wrap:wrap">${WASTE.map(([c, l]) => `<button type="button" class="chip" data-w="${c}">${l}</button>`).join('')}</div><input class="input mt hide" id="ktW" inputmode="numeric" placeholder="Số suất hao hụt" style="max-width:180px"></div>
        <div class="notice info mt">${I('help')}<div>Lõi dưới ${U.num(minC)} °C → bắt buộc ghi khắc phục (đun lại, đo lại) – mẻ vẫn của bếp. Đủ điều kiện thì hệ thống <b>tự Đạt</b>, chia suất ngay (không chờ QA). Dư nguyên liệu / thành phẩm giao ở tab <b>Giao dư</b>.</div></div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="ktGo">Xong mẻ</button>',
      onMount: (mm, close) => {
        const t = mm.querySelector('#ktT'), ts = mm.querySelector('#ktTs'), ca = mm.querySelector('#ktCa');
        t.oninput = () => { const v = parse(t.value), ok = v != null && v >= minC; ts.textContent = v == null ? `Đạt khi ≥ ${U.num(minC)} °C` : ok ? 'Đạt' : 'Dưới ngưỡng'; ts.className = v == null ? 'small muted' : ok ? 'good' : 'bad'; ca.classList.toggle('hide', v == null || ok); };
        setTimeout(() => t.focus(), 50);
        let waste = null;
        mm.querySelectorAll('[data-w]').forEach(k => k.onclick = () => { waste = waste === k.dataset.w ? null : k.dataset.w; mm.querySelectorAll('[data-w]').forEach(x => x.classList.toggle('active', x.dataset.w === waste)); mm.querySelector('#ktW').classList.toggle('hide', !waste); });
        mm.querySelector('#ktGo').onclick = () => {
          const v = parse(t.value);
          if (v == null && !b.isPrep) return UI.toast('Nhập nhiệt độ lõi', 'warn');
          const caT = (mm.querySelector('#ktCaT').value || '').trim();
          if (v != null && v < minC && !caT) return UI.toast('Dưới ngưỡng – nhập hành động khắc phục', 'warn');
          const q = parse(mm.querySelector('#ktQ').value), wq = parse(mm.querySelector('#ktW').value) || 0, sEl = mm.querySelector('#ktS');
          if (q != null && q < 0) return UI.toast('Suất ra không được âm', 'warn');
          Store.act('ProductionBatch/Complete', { json: { id: b.id, coreTemperatureC: v, correctiveAction: caT || null, recheckTemperatureC: v != null && v < minC ? parse(mm.querySelector('#ktT2').value) : null,
            retainSample: !!(sEl && sEl.checked), producedQuantity: q || null, listWaste: waste && wq > 0 ? [{ wasteType: waste, quantityMeals: wq }] : [] }, tables: TABLES }).then(r => {
            if (!r.ok) return;
            close();
            const bt = (r.data && r.data.batch) || {}, w = (r.data && r.data.listWarning) || [];
            const ok = bt.status === 'Passed' || bt.status === 'Packed';
            UI.toast(esc([ok ? `Xong mẻ ${bt.batchNumber || ''} – hệ thống tự Đạt, chia suất ngay` : 'Xong mẻ – chờ QC: ' + ((bt.listAutoPassMissing || []).join('; ') || 'chờ xem')].concat(w.filter(x => /2 lần đo/.test(x))).join(' · ')) + '<br>Giao dư ở tab Giao dư.', ok ? 'ok' : 'warn');
            reload();
          });
        };
      },
    });
  }

  // ---------------------------------------------------------------- Giao dư (cân tỷ lệ chín + trả dư nguyên liệu + thành phẩm dư)
  function leftDlg(b, reload) {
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
      const body = (main ? `<div class="kt-sec" style="margin-top:0"><h4>Cân tỷ lệ chín (nguyên liệu chính)</h4><div class="kt-ln h"><span>Nguyên liệu</span><span class="num">Sống vào nồi</span><span>Chín cân được</span><span class="x3">Tỷ lệ</span></div>
          <div class="kt-ln"><div><b>${esc(main.name || '')}</b><div class="small muted">sống = đã nhận − trả dư</div></div><input class="input" id="ktYi" inputmode="decimal" value="${inVal(main.qty)}"><input class="input" id="ktYo" inputmode="decimal" placeholder="kg chín"><b class="x3" id="ktYr" style="display:block">–</b></div>
          <div class="small muted">Không bắt buộc – tỷ lệ chín dùng quy đổi thành phẩm dư và để kho bảo quản cấp đúng số cho mẻ sau.</div></div>` : '')
        + (byIng.length ? `<div class="kt-sec"><h4>Trả dư nguyên liệu</h4><div class="kt-ln h"><span>Nguyên liệu</span><span class="num">Đã nhận</span><span>Trả dư</span><span class="x3"></span></div>
          ${byIng.map((g, i) => `<div class="kt-ln"><div><b>${esc(g.name || '')}</b><label class="small muted row-flex" style="gap:6px;margin-top:4px"><input type="checkbox" data-u="${i}"> nguyên bao chưa mở</label></div><div class="num">${kg(g.qty)} <span class="small muted">${esc(g.unit)}</span></div><input class="input" data-ret="${i}" inputmode="decimal" placeholder="0"><span class="x3"></span></div>`).join('')}</div>
          ${main && m.leftoverEnabled !== false ? `<div class="kt-sec"><h4>Thành phẩm dư (món đã nấu)</h4><div class="kt-big"><input class="input" id="ktC" inputmode="decimal" placeholder="0"><span class="small muted">kg ${esc(b.dishName || '')} – đã nấu · <span id="ktCq"></span></span></div></div>` : ''}`
          : '<div class="small muted">Mẻ chưa có phiếu xuất đã ghi sổ – không có nguyên liệu để trả dư.</div>')
        + '<div class="notice info mt">' + I('help') + '<div>Giao dư → tạo việc "Nhận dư" cho Nhân viên kho bảo quản. Hàng chỉ vào tồn kho bảo quản khi Nhân viên kho bảo quản cân và xác nhận.</div></div>';
      UI.modal({
        title: 'Giao dư · ' + esc(b.dishName || ''), size: 'lg',
        sub: `${esc(b.batchNumber || '')}${b.actualQuantity != null ? ' · suất ra ' + U.num(b.actualQuantity) + ' / ' + U.num(b.plannedQuantity) : ''}`,
        body,
        foot: '<button class="btn" data-close>Để sau</button><button class="btn" id="ktNone">Không có dư</button><button class="btn primary" id="ktGo">Giao kho bảo quản</button>',
        onMount: (mm, close) => {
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
          const run = none => {
            const lines = none ? [] : collect();
            if (lines == null) return UI.toast('Số dư phải lớn hơn 0', 'warn');
            if (!none && !lines.length) return UI.toast('Chưa nhập số dư nào – bấm "Không có dư" nếu không có hàng dư', 'warn');
            const a = parse(yi && yi.value), o = parse(yo && yo.value);
            const yieldGo = main && a > 0 && o > 0 ? Store.act('KitchenStore/RecordYield', { json: { productionBatchId: b.id, listLine: [{ ingredientId: main.ingredientId, inputQuantity: a, outputQuantity: o }] }, tables: TABLES, quiet: true }) : Promise.resolve({ ok: true });
            yieldGo.then(() => declare(b, lines).then(z => { if (z.ok) close(); reload(); }));
          };
          mm.querySelector('#ktGo').onclick = () => run(false);
          mm.querySelector('#ktNone').onclick = () => run(true);
        },
      });
    });
  }
  const declare = (b, lines) => Store.act('ProductionBatch/DeclareLeftover', { json: { productionBatchId: b.id, listLine: lines }, tables: TABLES, quiet: true }).then(z => {
    UI.toast(esc((z.ok ? z.res && z.res.responseMessage : z.message) || (lines.length ? 'Đã giao dư' : 'Đã ghi không có dư')), z.ok ? 'ok' : 'warn');
    return z;
  });

  // ---------------------------------------------------------------- Danh sách
  const TAG = { recv: ['Chờ nhận hàng', 'orange'], wait: ['Chờ nấu', 'gray'], ready: ['Chờ nấu', 'gray'], cook: ['Đang nấu', 'blue'], end: ['Chưa giao dư', 'orange'], left: ['Chờ kho bảo quản cân', 'blue'], recipe: ['Món chờ công thức', 'red'] };
  const RESULT = { Passed: ['Tự Đạt → chia suất', 'green'], Packed: ['Đã đóng gói', 'green'], QCPending: ['Chờ QC', 'orange'], Failed: ['Loại', 'red'] };
  const ORDER = ['recv', 'wait', 'ready', 'cook', 'recipe', 'end', 'left', 'done'];

  // XK-1 (D-195 c): bếp xin xuất thêm cho mẻ đang nấu – nguyên liệu của mẻ đưa lên đầu ô chọn (đọc được bảng nguyên liệu mẻ thì dùng, không thì chọn trong danh mục).
  function extraAsk(b, reload) {
    Store.query('ProductionBatch/GetMaterialBoard', { id: b.id }).then(x => {
      const lines = ((x.ok && x.data && x.data.listLine) || []).map(l => ({ ingredientId: l.ingredientId, name: l.ingredientName, unitName: l.unitName }));
      APP.issueExtraAsk({ id: b.id, batchNumber: b.batchNumber, dishName: b.dishName, lines }, reload);
    });
  }
  const XTAG = { Draft: 'orange', Issued: 'green', Cancelled: 'gray' };
  function drawMyExtra(el, list) {
    let box = el.querySelector('#ktExtra');
    if (!box) { const card = el.querySelector('.dl-card'); if (!card) return; card.insertAdjacentHTML('afterend', '<div id="ktExtra"></div>'); box = el.querySelector('#ktExtra'); }
    box.innerHTML = list && list.length ? `<div class="card panel mt"><div class="panel-title">Yêu cầu xin xuất thêm của tôi (24 giờ)</div><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Mẻ</th><th>Xin thêm</th><th>Lý do</th><th>Kho</th><th>Trạng thái</th></tr></thead><tbody>`
      + list.map(r => `<tr><td><b>${esc(r.batchNumber || '')}</b><div class="small muted">${esc(r.dishName || '')} · ${esc(hm(r.requestedAt))}</div></td><td>${esc(r.items || '')}</td><td>${esc(r.reason || '')}${r.rejectReason ? `<div class="small bad">Kho không xuất: ${esc(r.rejectReason)}</div>` : ''}</td><td>${esc(r.warehouseName || '')}</td><td>${UI.tag(esc(r.status === 'Issued' ? 'Kho đã xuất' : r.statusName || ''), XTAG[r.status] || 'gray')}${r.doneAt ? `<div class="small muted">${esc(hm(r.doneAt))}</div>` : ''}</td></tr>`).join('')
      + '</tbody></table></div></div>' : '';
  }

  function draw(el, f, p) {
    const d = st.data, body = el.querySelector('#ktBody'); if (!body || !d) return;
    const board = d.board || {}, now = ms(board.now) || Date.now();
    const canEdit = Store.perm(ID).edit !== false, chef = Store.perm('menu-recipe').edit === true;
    // Theo giờ cho Bếp trưởng (Sửa công thức) và người chỉ xem (Kế hoạch / COO); tổ bếp vào thẳng việc của mình.
    const showTime = chef || !canEdit;
    const shifts = (board.listShift || []).filter(s => s.batchTotal > 0), lines = board.listLine || [];
    if (st.line && !lines.some(l => (l.id || '') === st.line)) st.line = '';
    const stepMap = {}; (d.listStep || []).forEach(s => { stepMap[s.productionBatchId] = s; });
    const sOf = b => stepMap[b.id] || { linesTotal: 0, linesIssued: 0, linesReceived: 0, linesDeviation: 0, issueLines: 0, leftover: 'NONE' };
    const shiftName = id => { const s = (board.listShift || []).find(x => x.shiftId === id); return s ? s.shiftName || s.shiftCode || '' : ''; };
    const batches = (board.listBatch || []).filter(b => b.status !== 'Cancelled').sort((x, y) => ms(x.plannedStart) - ms(y.plannedStart));
    const inLine = b => !st.line || (b.productionLineId || '') === st.line;
    const waits = (d.listWaitRecipe || []).filter(w => !w.shiftId || !st.shift || w.shiftId === st.shift);
    const rows = batches.filter(inLine).map(b => { const s = sOf(b); return { Id: b.id, b, s, k: stepOf(b, s, d), late: (b.lateStart || b.lateFinish) && !FINISHED.includes(b.status) }; })
      .concat(st.line ? [] : waits.map(w => ({ Id: 'w:' + w.dishId, w, k: 'recipe' })));
    const doneN = batches.filter(b => FINISHED.includes(b.status)).length, lateN = rows.filter(r => r.late).length;
    const due = rows.filter(r => (r.k === 'ready' || r.k === 'wait' || r.k === 'recv') && ms(r.b.plannedStart) <= now);
    // Chỉ số cạnh tên (mockup): x / y mẻ xong · n mẻ trễ · n món chờ công thức.
    const h1 = el.querySelector('.page-heading h1');
    if (h1) {
      let c = h1.querySelector('#ktChips'); if (!c) { h1.insertAdjacentHTML('beforeend', '<span class="ks-chips" id="ktChips"></span>'); c = h1.querySelector('#ktChips'); }
      c.innerHTML = (batches.length ? `<span class="ks-chip g">${esc(shiftName(st.shift) || 'Ca')}: ${U.num(doneN)} / ${U.num(batches.length)} mẻ xong</span>` : '')
        + (lateN ? `<button type="button" class="ks-chip r" data-kc="late">${U.num(lateN)} mẻ trễ</button>` : '')
        + (waits.length ? `<button type="button" class="ks-chip o" data-kc="recipe">${U.num(waits.length)} món chờ công thức</button>` : '') + '<span id="ktQcDue"></span>';
      if (APP.qcDueChip) APP.qcDueChip(c.querySelector('#ktQcDue')); // QA-1.3: n lượt ATTP đến hạn → Ghi ATTP hôm nay
    }
    const hd = el.querySelector('.heading-actions');
    if (hd) hd.innerHTML = chef && canEdit && due.length > 1 ? `<button class="btn" id="ktStartAll">Bắt đầu cả ${U.num(due.length)} mẻ chờ</button>` : '';

    const reload = () => load(el, f, true);
    drawMyExtra(el, d.listMyExtra);
    const ingCell = r => {
      if (r.w) return '<span class="muted">–</span>';
      if (FINISHED.includes(r.b.status)) return r.b.lastCoreTemperatureC != null ? `Lõi ${U.num(r.b.lastCoreTemperatureC, 1)} °C` : '<span class="muted">–</span>';
      const s = r.s;
      if (s.startedShort) return UI.tag('Nấu khi thiếu NL', 'orange');
      if (d.receiveWeigh && s.issueLines) return s.linesReceived >= s.issueLines ? (s.linesDeviation ? UI.tag(`Lệch ${U.num(s.linesDeviation)} dòng`, 'orange') : UI.tag('Đủ', 'green')) : `<span class="small">Đã nhận ${U.num(s.linesReceived)}/${U.num(s.issueLines)} dòng</span>`;
      if (!s.linesTotal) return '<span class="muted">–</span>';
      return s.linesIssued >= s.linesTotal ? UI.tag('Đủ', 'green') : UI.tag(`Chờ Kho xuất ${U.num(s.linesIssued)}/${U.num(s.linesTotal)}`, 'gray');
    };
    const stTag = r => {
      if (r.w) return UI.tag(TAG.recipe[0], TAG.recipe[1]);
      if (r.k === 'done') { const x = RESULT[r.b.status] || ['Xong', 'green']; return UI.tag(x[0], x[1]); }
      const t = TAG[r.k] || ['', 'gray']; return UI.tag(t[0], t[1]) + (r.late ? ' ' + UI.tag('Trễ', 'red') : '');
    };
    const btn = (a, id, label, primary) => `<button class="btn xs ${primary ? 'primary' : ''}" data-a="${a}" data-id="${esc(id)}">${label}</button>`;
    const acts = r => {
      if (r.w) return chef ? `<a class="btn xs" href="#/menu-recipe?dishId=${esc(r.w.dishId)}">Mở công thức</a>` : '<span class="small muted">Bếp trưởng khóa công thức</span>';
      if (!canEdit) return '';
      const b = r.b, lateNow = ms(b.plannedStart) && ms(b.plannedStart) <= now;
      if (r.k === 'recv') return btn('recv', b.id, 'Nhận hàng', true) + (lateNow ? btn('start', b.id, 'Bắt đầu nấu') : '');
      if (r.k === 'wait' || r.k === 'ready') return btn('start', b.id, 'Bắt đầu nấu', true) + (d.receiveWeigh && r.s.issueLines ? btn('recv', b.id, 'Xem hàng đã nhận') : '') + (APP.issueExtraAsk ? btn('extra', b.id, 'Xin xuất thêm') : '');
      if (r.k === 'cook') return btn('end', b.id, 'Xong mẻ…', true) + (APP.issueExtraAsk ? btn('extra', b.id, 'Xin xuất thêm') : '');
      if (r.k === 'end') return btn('left', b.id, 'Giao dư', true) + btn('none', b.id, 'Không có dư');
      return '';
    };
    const tabs = (showTime ? [{ k: 'time', label: 'Theo giờ', count: batches.filter(inLine).length, pred: () => true, go: () => st.show(true) }] : [])
      .concat(d.receiveWeigh ? [{ k: 'recv', label: 'Nhận hàng cho mẻ', warn: true, pred: r => r.k === 'recv' }] : [])
      .concat([{ k: 'cook', label: 'Nấu', warn: true, pred: r => ['wait', 'ready', 'cook', 'recipe'].includes(r.k) || (!d.receiveWeigh && r.k === 'recv') },
        { k: 'left', label: 'Giao dư', warn: true, pred: r => r.k === 'end' || r.k === 'left' },
        { k: 'done', label: 'Đã xong', pred: r => !!r.b && FINISHED.includes(r.b.status) }]);
    const tabsEl = el.querySelector('[data-dltabs]');
    const pre = `<span class="row-flex" style="gap:4px"><button type="button" class="btn sm" data-dd2="-1" aria-label="Ngày trước">‹</button><span class="small" style="min-width:92px;text-align:center"><b>${st.date === today() ? 'Hôm nay ' : ''}${esc(U.date(st.date).slice(0, 5))}</b></span><button type="button" class="btn sm" data-dd2="1" aria-label="Ngày sau">›</button></span>`
      + (shifts.length ? `<select class="input kt-sel" id="ktShift" aria-label="Ca">${shifts.map(s => `<option value="${esc(s.shiftId)}"${s.shiftId === st.shift ? ' selected' : ''}>${esc(s.shiftName || s.shiftCode || '')} · ${U.num(s.batchTotal)} mẻ</option>`).join('')}</select>` : '')
      + (lines.length > 1 ? `<select class="input kt-sel" id="ktLine" aria-label="Dây chuyền"><option value="">Mọi dây chuyền</option>${lines.map(l => `<option value="${esc(l.id || '')}"${(l.id || '') === st.line ? ' selected' : ''}>${esc(l.name || 'Chưa gán dây chuyền')}</option>`).join('')}</select>` : '');
    const tbl = UI.table(body, {
      rows, navKey: ID,
      onRow: k => { if (!String(k).startsWith('w:')) APP.go('prod-batch-detail?id=' + encodeURIComponent(k)); },
      cols: [
        { k: 'dish', label: 'Mẻ · món', render: r => r.w ? `<b>${esc(r.w.dishName || '')}</b><div class="small muted">Chưa có công thức khóa – chỉ món này chờ${r.w.shiftId ? ' · ' + esc(shiftName(r.w.shiftId)) : ''}</div>`
          : `<b>${esc(r.b.batchNumber || '')} ${esc(r.b.dishName || '')}</b>${r.b.isExtra ? ' <span class="small muted">· nấu thêm</span>' : ''}${r.s.leftoverText ? `<div class="small muted">${esc(r.s.leftoverText)}</div>` : ''}`,
          text: r => r.w ? r.w.dishName || '' : [r.b.batchNumber, r.b.dishName].join(' ') },
        { k: 'line', label: 'Dây chuyền', render: r => r.b ? esc(r.b.productionLineName || 'Chưa gán') : '<span class="muted">–</span>', text: r => (r.b && r.b.productionLineName) || '' },
        { k: 'qty', label: 'Suất', num: true, render: r => r.w ? U.num(r.w.meals) : FINISHED.includes(r.b.status) && r.b.actualQuantity != null ? `${U.num(r.b.actualQuantity)}<span class="small muted"> / ${U.num(r.b.plannedQuantity)}</span>` : U.num(r.b.plannedQuantity), sortv: r => r.w ? r.w.meals : r.b.plannedQuantity },
        { k: 'time', label: 'Giờ kế hoạch', render: r => r.b ? `${esc(hm(r.b.plannedStart))}${r.b.plannedEnd ? ' – ' + esc(hm(r.b.plannedEnd)) : ''}${r.b.actualStart ? `<div class="small muted">bắt đầu ${esc(hm(r.b.actualStart))}</div>` : ''}` : '<span class="muted">–</span>', sortv: r => r.b ? ms(r.b.plannedStart) : 9e15 },
        { k: 'ing', label: 'Nguyên liệu · lõi', nosort: true, render: ingCell },
        { k: 'st', label: 'Trạng thái', render: stTag, text: r => r.w ? TAG.recipe[0] : r.k === 'done' ? (RESULT[r.b.status] || [''])[0] : (TAG[r.k] || [''])[0], sortv: r => ORDER.indexOf(r.k) },
      ],
      actions: acts,
      list2: { item: 'dòng', unit: 'dòng', placeholder: 'Tìm mẻ, món…', tabsEl, tabs, pre },
      after: root => {
        root.querySelectorAll('[data-dd2]').forEach(b => b.onclick = () => { st.date = U.addDays(st.date, +b.dataset.dd2); st.shift = ''; load(el, f, true); });
        const sh = root.querySelector('#ktShift'); if (sh) sh.onchange = () => { st.shift = sh.value; load(el, f, true); };
        const ln = root.querySelector('#ktLine'); if (ln) ln.onchange = () => { st.line = ln.value; LS.set('dc.ktLine', st.line); draw(el, f); };
        root.querySelectorAll('[data-a]').forEach(x => x.onclick = e => {
          e.stopPropagation();
          const b = batches.find(z => z.id === x.dataset.id); if (!b) return;
          const a = x.dataset.a;
          if (a === 'recv') return receive(b.id, reload);
          if (a === 'start') return APP.batchStart(b.id, TABLES, r => { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã bắt đầu nấu'), 'ok'); reload(); });
          if (a === 'end') return doneDlg(b, reload);
          if (a === 'left') return leftDlg(b, reload);
          if (a === 'none') return declare(b, []).then(reload);
          if (a === 'extra') return extraAsk(b, reload);
        });
        root.querySelectorAll('a.btn').forEach(x => x.addEventListener('click', e => e.stopPropagation()));
      },
    });
    // Theo giờ: khung riêng thay bảng (thanh mẻ theo dây chuyền, vạch Bây giờ / Hạn xong nấu – giữ UI-6.25 chế độ Bếp trưởng).
    let tv = el.querySelector('#ktTime'); if (!tv) { tv = document.createElement('div'); tv.id = 'ktTime'; tv.className = 'kt-time hide'; body.after(tv); }
    st.show = on => {
      st.time = !!on; if (on) st.tab = 'time';
      body.classList.toggle('hide', st.time); tv.classList.toggle('hide', !st.time);
      if (st.time) tv.innerHTML = APP.batchTimeline ? APP.batchTimeline(batches.filter(inLine), now, board, st.date, st.shift) : '<div class="muted small">Chưa nạp bảng theo giờ</div>';
      tabsEl.querySelectorAll('[data-dltab]').forEach(b => b.classList.toggle('active', st.time ? b.dataset.dltab === 'time' : b.dataset.dltab === tbl.state.tab));
    };
    if (!tabsEl._kt) { tabsEl._kt = true; tabsEl.addEventListener('click', e => { const b = e.target.closest('[data-dltab]'); if (b && b.dataset.dltab !== 'time') { st.tab = b.dataset.dltab; if (st.time) st.show(false); } }, true); }
    const deflt = d.receiveWeigh && rows.some(r => r.k === 'recv') ? 'recv' : 'cook';
    const want = (p && p.tab) || st.tab || (showTime ? 'time' : deflt);
    if (want === 'time' && showTime) { tbl.state.tab = deflt; tbl.render(); st.show(true); }
    else { tbl.state.tab = tabs.some(t => t.k === want && !t.go) ? want : deflt; st.tab = tbl.state.tab; tbl.render(); st.show(false); }
    el.querySelectorAll('[data-kc]').forEach(c => c.onclick = () => { st.tab = 'cook'; tbl.state.tab = 'cook'; tbl.render(); st.show(false); });
    const sa = el.querySelector('#ktStartAll');
    if (sa) sa.onclick = () => {
      const many = (list, note) => Store.act('ProductionBatch/StartMany', { json: { listId: list, note: note || null }, tables: TABLES }).then(r => {
        if (!r.ok) return;
        UI.toast(esc((r.res && r.res.responseMessage) || 'Đã bắt đầu'), 'ok'); reload();
        const short = ((r.data && r.data.listFailed) || []).filter(x => /chưa xuất đủ nguyên liệu/.test(x.message || ''));
        if (!note && short.length) UI.confirm(short.map(x => esc(x.message)).join('<br>'), why => many(short.map(x => x.id), why), { title: 'Bắt đầu nấu khi chưa xuất đủ', input: 'Lý do (vd. kho đang soạn, dùng hàng kho bảo quản)', required: true, ok: 'Vẫn bắt đầu nấu' });
      });
      many(due.map(r => r.b.id));
    };
  }

  function load(el, f, force, p) {
    const key = st.date + '|' + st.shift;
    if (!force && st.key === key && st.data) return draw(el, f, p);
    st.key = key; st.data = null;
    const body = el.querySelector('#ktBody'); if (body) { body.classList.remove('hide'); body.innerHTML = '<div class="muted small" style="padding:16px">Đang tải…</div>'; }
    const tv = el.querySelector('#ktTime'); if (tv) tv.classList.add('hide');
    Store.query('ProductionBatch/GetKitchenToday', { ProductionDate: st.date, ShiftId: st.shift || null }).then(x => {
      if (st.key !== key || !el.isConnected) return;
      const b = el.querySelector('#ktBody'); if (!b) return;
      if (!x.ok || !x.data) { b.innerHTML = `<div class="muted" style="padding:16px">${esc(x.message || 'Không tải được mẻ trong ngày')}</div>`; return; }
      const shifts = ((x.data.board || {}).listShift || []).filter(s => s.batchTotal > 0);
      if (!st.shift && shifts.length) {
        // Mặc định ca đang chạy: ca đầu tiên còn mẻ chưa xong; hết thì ca cuối.
        const pick = shifts.find(s => s.batchDone < s.batchTotal) || shifts[shifts.length - 1];
        st.shift = pick.shiftId; return load(el, f, true, p);
      }
      st.data = x.data;
      if (!shifts.length && !(x.data.listWaitRecipe || []).length) {
        b.innerHTML = `<div class="empty" style="padding:28px 16px">Ngày ${esc(U.date(st.date))} chưa có lệnh sản xuất đã phát hành.</div><div class="row-flex" style="gap:6px;padding:0 16px 16px;justify-content:center"><button type="button" class="btn sm" data-e2="-1">‹ Ngày trước</button><button type="button" class="btn sm" data-e2="1">Ngày sau ›</button></div>`;
        b.querySelectorAll('[data-e2]').forEach(z => z.onclick = () => { st.date = U.addDays(st.date, +z.dataset.e2); st.shift = ''; load(el, f, true); });
        const c = el.querySelector('#ktChips'); if (c) c.innerHTML = '';
        const t = el.querySelector('[data-dltabs]'); if (t) t.innerHTML = '';
        return;
      }
      draw(el, f, p);
    });
  }

  APP.register(ID, (el, f, p) => {
    f = f || FN[ID]; css();
    if (!st.date) st.date = today();
    if (p && /^\d{4}-\d{2}-\d{2}$/.test(p.date || '')) { if (p.date !== st.date) st.shift = ''; st.date = p.date; }
    if (p && p.tab) st.tab = p.tab;
    el.innerHTML = APP.header(f, '', { noNote: true, noSub: true })
      + '<div class="card panel dl-card dl-in"><div class="tabs dl-tabs" role="tablist" data-dltabs></div><div id="ktBody"><div class="muted small" style="padding:16px">Đang tải…</div></div></div>'
      + '<div class="small muted mt">Bắt đầu nấu khi chưa xuất đủ nguyên liệu → hỏi lý do, không chặn. Xong mẻ: nhiệt độ lõi + suất ra + lưu mẫu + hao hụt trên một hộp → đủ điều kiện hệ thống tự Đạt, chia suất ngay. Giao dư → Nhân viên kho bảo quản cân và nhận ở Việc kho hôm nay.</div>';
    st.key = ''; st.time = null; load(el, f, true, p);
  });
})();

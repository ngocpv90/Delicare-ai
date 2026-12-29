/* XK-1 (D-195, mockup docs/frontend-handoff/assets/nhap-xuat-kho – anh duyệt 14/12): mọi lần xuất kho có phiếu.
 * APP.issueForm(o)  – form "Lập phiếu xuất" dùng chung: loại Bổ sung cho bếp (EXTRA – bắt buộc mẻ) / Khác (OTHER – bắt buộc lý do);
 *   kho, mẻ, dòng nguyên liệu (ô chọn có tìm), lô gợi ý theo hạn dùng (MaterialIssue/SuggestLots – lô Tạm giữ / hết hạn không chọn được), lý do;
 *   Lưu nháp / Lưu & ghi sổ. o.req = yêu cầu "Xin xuất thêm" của bếp (phiếu Nháp EXTRA) → MaterialIssue/UpdateDraft (kho chọn lô / sửa số rồi ghi sổ).
 *   Mở từ: Việc kho hôm nay › Xuất cho bếp (nút đầu trang, yêu cầu của bếp), Chứng từ kho › Xuất kho, Tồn kho (chọn lô → Xuất kho n).
 * APP.issueReject(req, done) – kho "Không xuất" yêu cầu của bếp (MaterialIssue/Cancel, lý do bắt buộc – bếp thấy lý do ở Bếp hôm nay / Việc của tôi).
 * APP.issueExtraAsk(batch, done) – bếp "Xin xuất thêm" cho mẻ (ProductionBatch/RequestExtra – kho nhận thẻ ở Việc của tôi + Xuất cho bếp). */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc;
  const TABLES = ['MaterialIssue', 'MaterialIssueLine', 'InventoryBalance', 'InventoryTransaction', 'MaterialLot'];
  const has = v => v !== undefined && v !== null && v !== '';
  const fld = (label, html, req, wide) => `<div class="field"${wide ? ' style="grid-column:1/-1"' : ''}><label>${label}${req ? ' <span class="req">*</span>' : ''}</label>${html}</div>`;
  const opts = (t, sel) => Store.rows(t).map(r => `<option value="${r.Id}" ${r.Id === sel ? 'selected' : ''}>${esc(Store.label(t, r))}</option>`).join('');
  const unitOf = ingId => { const g = Store.rows('Ingredient').find(r => r.Id === ingId) || {}; const u = Store.rows('UnitMeasure').find(r => r.Id === g.BaseUnitId); return { unitId: g.BaseUnitId || null, unitName: u ? Store.label('UnitMeasure', u) : '' }; };
  const ingName = id => { const g = Store.rows('Ingredient').find(r => r.Id === id); return g ? Store.label('Ingredient', g) : ''; };

  if (!document.getElementById('ifStyle')) {
    const s = document.createElement('style'); s.id = 'ifStyle';
    s.textContent = `.if-kind{display:flex;gap:8px;flex-wrap:wrap}.if-kind label{border:1px solid var(--line,#E8ECE5);border-radius:8px;padding:8px 12px;cursor:pointer;display:flex;gap:6px;align-items:center;min-height:36px}
.if-kind label.on{border-color:#91AF42;background:#EFF5E5}.if-ln{display:grid;grid-template-columns:minmax(0,2fr) 120px minmax(0,2fr) 36px;gap:8px;align-items:start;padding:8px 0;border-bottom:1px solid var(--line,#E8ECE5)}
.if-ln .input,.if-ln .select,.if-ln .pick-search{min-width:0;width:100%;max-width:100%;box-sizing:border-box}.if-ln>div{min-width:0}
.if-ln .u{font-size:12px;color:#6b7a70;margin-top:2px}.if-ln .sg{font-size:12px;margin-top:4px}.if-hd{display:grid;grid-template-columns:minmax(0,2fr) 120px minmax(0,2fr) 36px;gap:8px;font-size:12px;color:#6b7a70}
.if-ln.xa,.if-hd.xa{grid-template-columns:minmax(0,1fr) 140px 36px}
@media (max-width:760px){.if-ln,.if-hd{grid-template-columns:minmax(0,1fr) 100px}.if-ln.xa,.if-hd.xa{grid-template-columns:minmax(0,1fr) 96px 36px}.if-hd.xa span:nth-child(2){display:inline}.if-hd span:nth-child(n+3){display:none}.if-ln>div:nth-child(3){grid-column:1/-1}}`;
    document.head.appendChild(s);
  }

  // Mẻ xuất được trong ngày (Đã lên kế hoạch / Đang nấu) – gộp mọi ca của Xuất cho bếp.
  function loadBatches(day) {
    return Store.query('WarehouseToday/GetKitchenOut', { date: day }).then(x => {
      const m = (x.ok && x.data) || {}, shifts = (m.listShift || []).map(s => s.shiftCode).filter(c => c && c !== m.shiftCode);
      return Promise.all(shifts.map(c => Store.query('WarehouseToday/GetKitchenOut', { date: day, shiftCode: c }).then(y => (y.ok && y.data && y.data.listBatch) || [], () => [])))
        .then(more => [].concat(m.listBatch || [], ...more));
    }, () => []);
  }

  /**
   * o: { kind: 'EXTRA' | 'OTHER', warehouseId, batchId, batches, lines: [{ ingredientId, qty, unitId, unitName, materialLotId }], reason, req (IssueExtraRequestModel), done,
   *      warn (html – KHO-FIX-2.2: ca còn phiếu chưa ghi sổ), shiftDraft ({ [ingredientId]: { qty, unitName, name, shiftName } } – cảnh báo xuất dư từng nguyên liệu) }
   */
  APP.issueForm = (o = {}) => {
    const req = o.req || null, day = U.day(Store.ctx.date || new Date());
    const ksUser = !req && !o.warehouseId && Store.perm('scm-today').edit !== true && Store.perm('scm-kstore').edit === true;
    Promise.all([Store.ensure('Warehouse'), Store.ensure('Ingredient'), Store.ensure('UnitMeasure'), o.batches || req ? Promise.resolve(o.batches || []) : loadBatches(day),
      ksUser ? Store.query('KitchenStore/GetToday', {}).then(x => (x.ok && x.data && x.data.warehouseId) || null, () => null) : Promise.resolve(null)]).then(([, , , bs, ksWh]) => {
      let kind = req ? 'EXTRA' : (o.kind || (o.batchId ? 'EXTRA' : 'OTHER'));
      const batches = (bs || []).filter((b, i, a) => a.findIndex(z => z.productionBatchId === b.productionBatchId) === i);
      const lines = (req ? (req.listLine || []).map(l => ({ ingredientId: l.ingredientId, qty: l.quantity, unitId: l.unitId, unitName: l.unitName })) : (o.lines || [])).map(l => Object.assign({}, l));
      if (!lines.length) lines.push({ ingredientId: '', qty: '' });
      // D-195 c: NV kho bảo quản (Sửa scm-kstore, không Sửa scm-today) mặc định Kho bảo quản; còn lại kho nguyên liệu.
      const perm = (sc, a) => Store.perm(sc)[a] === true;
      const whDef = (req && req.warehouseId) || o.warehouseId || ksWh || (APP.rawWarehouseId && APP.rawWarehouseId()) || '';
      const ingSel = v => `<select class="select" data-f="ing"><option value="">Chọn nguyên liệu</option>${opts('Ingredient', v)}</select>`;
      const lotSel = l => `<select class="select" data-f="lot" data-no-search><option value="">Tự chọn theo hạn dùng gần nhất</option>${(l.picks || (l.lot ? [l.lot] : [])).filter(p => p.materialLotId).map(p => `<option value="${p.materialLotId}" ${p.materialLotId === l.materialLotId ? 'selected' : ''}>${esc(p.lotNumber || '')}${p.expiryDate ? ' · HSD ' + U.date(p.expiryDate) : ''} · còn ${U.num(p.availableQuantity, 2)}</option>`).join('')}</select>`;
      // KHO-FIX-2.2 (nghi vấn xuất dư): nguyên liệu còn nằm trong phiếu ca chưa ghi sổ → nhắc ghi sổ phiếu ca trước.
      const draftWarn = l => { const d = o.shiftDraft && l.ingredientId && o.shiftDraft[l.ingredientId]; return d ? `<div class="small orange">${esc(d.name || '')} đang có ${U.num(d.qty, 2)} ${esc(d.unitName || '')} trong phiếu ${esc(d.shiftName || 'ca')} chưa ghi sổ. Nên ghi sổ phiếu ca trước để không xuất dư.</div>` : ''; };
      const rowHtml = (l, i) => `<div class="if-ln" data-i="${i}"><div>${ingSel(l.ingredientId)}</div><div><input class="input" type="number" min="0" step="0.001" data-f="q" value="${has(l.qty) ? l.qty : ''}" placeholder="Số lượng" aria-label="Số lượng xuất"><div class="u">${esc(l.unitName || '')}</div></div>`
        + `<div>${lotSel(l)}<div class="sg">${l.sg || '<span class="muted">Chọn nguyên liệu và số lượng để xem lô nên xuất</span>'}</div>${draftWarn(l)}</div><div>${lines.length > 1 ? `<button type="button" class="btn xs" data-del="${i}" aria-label="Bỏ dòng">${I('trash')}</button>` : ''}</div></div>`;
      const batchOpt = b => `<option value="${b.productionBatchId}" ${b.productionBatchId === o.batchId ? 'selected' : ''}>${esc(b.batchNumber || '')} · ${esc(b.dishName || '')}${b.shiftName ? ' · ' + esc(b.shiftName) : ''}</option>`;
      const title = req ? 'Lập phiếu xuất – bếp xin xuất thêm' : 'Lập phiếu xuất';
      const sub = req ? `Mẻ <b>${esc(req.batchNumber || '')}</b> ${esc(req.dishName || '')} · ${esc(req.requestedByName || '')} xin lúc ${new Date(req.requestedAt).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })} · Lý do: ${esc(req.reason || '')}`
        : 'Mọi lần xuất kho đều có phiếu: Bổ sung cho bếp (gắn mẻ) hoặc Khác (ghi lý do). Xuất theo ca dùng nút Ghi sổ xuất ca.';
      UI.modal({ title, sub, size: 'lg',
        body: (o.warn ? `<div class="notice warn mb">${I('alert')}<div><div>${o.warn}</div></div></div>` : '') + (req ? '' : `<div class="field mb"><label>Loại phiếu xuất <span class="req">*</span></label><div class="if-kind" id="ifKind"><label data-k="EXTRA"><input type="radio" name="ifk" value="EXTRA"> Bổ sung cho bếp</label><label data-k="OTHER"><input type="radio" name="ifk" value="OTHER"> Khác (mẫu thử, hàng hỏng, xuất trả…)</label></div></div>`)
          + `<div class="form-grid mb">${fld('Kho xuất', req ? `<div class="input" style="display:flex;align-items:center">${esc(req.warehouseName || '')}</div><select id="ifWh" hidden data-no-search><option value="${esc(whDef)}" selected></option></select>` : `<select class="select" id="ifWh">${opts('Warehouse', whDef)}</select>`, true)}`
          + (req ? '' : `<div class="field" id="ifBatchF"><label>Mẻ nhận hàng <span class="req">*</span></label><select class="select" id="ifBatch"><option value="">Chọn mẻ đang nấu / sắp nấu</option>${batches.map(batchOpt).join('')}</select></div>`)
          + fld('Lý do', `<input class="input" id="ifReason" maxlength="500" value="${esc(o.reason || '')}" placeholder="">`, false, true) + '</div>'
          + `<div class="if-hd"><span>Nguyên liệu</span><span>Số lượng</span><span>Lô xuất</span><span></span></div><div id="ifLines"></div>`
          + `<button type="button" class="btn sm mt" id="ifAdd">${I('plus')} Thêm dòng</button><div class="small muted mt" id="ifNote"></div>`,
        foot: `<button class="btn" data-close>Hủy</button><button class="btn" id="ifDraft">Lưu nháp</button><button class="btn primary" id="ifPost">Lưu &amp; ghi sổ</button>`,
        onMount: (m, close) => {
          const box = m.querySelector('#ifLines'), wh = () => m.querySelector('#ifWh').value;
          const sync = () => box.querySelectorAll('.if-ln').forEach(div => {
            const l = lines[+div.dataset.i], s = div.querySelector('[data-f="ing"]'), q = div.querySelector('[data-f="q"]'), lt = div.querySelector('[data-f="lot"]');
            if (s.value !== (l.ingredientId || '')) { l.ingredientId = s.value; Object.assign(l, unitOf(s.value)); l.picks = null; l.sg = ''; l.materialLotId = ''; l.lot = null; l.key = ''; }
            l.qty = q.value; l.materialLotId = lt.value;
          });
          const draw = () => { box.innerHTML = lines.map(rowHtml).join(''); UI.enhanceSelects && UI.enhanceSelects(box); wire(); };
          const suggest = l => {
            const bid = req ? req.batchId : kind === 'EXTRA' ? ((m.querySelector('#ifBatch') || {}).value || '') : '';
            const key = [wh(), l.ingredientId, l.qty, bid].join('|');
            if (!wh() || !l.ingredientId || !(Number(l.qty) > 0) || l.key === key) return Promise.resolve(false);
            l.key = key;
            return Store.query('MaterialIssue/SuggestLots', Object.assign({ warehouseId: wh(), ingredientId: l.ingredientId, quantity: Number(l.qty) }, bid ? { productionBatchId: bid } : {})).then(s => {
              const g = s.data || {}, picks = g.listPick || [], blocked = g.listBlocked || [];
              l.picks = picks.slice(); if (l.lot && l.lot.materialLotId === l.materialLotId && !picks.some(p => p.materialLotId === l.materialLotId)) l.picks.unshift(l.lot); // lô chọn từ Tồn kho giữ nguyên
              if (l.materialLotId && !l.picks.some(p => p.materialLotId === l.materialLotId)) l.materialLotId = '';
              l.sg = !s.ok ? `<span class="bad">${esc(s.message || 'Không gợi ý được lô')}</span>`
                : (picks.length ? 'Gợi ý: ' + picks.map(k => `${esc(k.lotNumber || 'Không theo lô')} <b>${U.num(k.quantity, 3)}</b>${k.labelPending ? ' <span class="badge orange">Chưa in tem</span>' : ''}${k.openPack ? ' <span class="badge orange">Lấy bao dở trước</span>' : ''}`).join(' · ') : '<span class="bad">Không có lô xuất được</span>')
                + (g.shortQuantity > 0 ? ` · <span class="bad">thiếu ${U.num(g.shortQuantity, 3)}</span>` : '')
                + (blocked.length ? ` · <span class="muted">${blocked.length} lô bị chặn (tạm giữ / hết hạn / chưa đạt kiểm tra)</span>` : '');
              return true;
            });
          };
          const refreshLots = () => { sync(); Promise.all(lines.map(suggest)).then(r => { if (r.some(Boolean)) { sync(); draw(); } }); };
          function wire() {
            box.querySelectorAll('[data-f="q"]').forEach(x => x.onchange = refreshLots);
            box.querySelectorAll('[data-f="ing"]').forEach(x => x.onchange = () => { if (o.shiftDraft) { sync(); draw(); } refreshLots(); });
            box.querySelectorAll('[data-f="lot"]').forEach(x => x.onchange = sync);
            box.querySelectorAll('[data-del]').forEach(b => b.onclick = () => { sync(); lines.splice(+b.dataset.del, 1); draw(); });
          }
          const setKind = k => {
            kind = k;
            m.querySelectorAll('#ifKind label').forEach(l => { l.classList.toggle('on', l.dataset.k === k); l.querySelector('input').checked = l.dataset.k === k; });
            const bf = m.querySelector('#ifBatchF'); if (bf) bf.style.display = k === 'EXTRA' ? '' : 'none';
            const r = m.querySelector('#ifReason');
            r.placeholder = k === 'OTHER' ? 'Bắt buộc – vd. mẫu thử QC, hàng hỏng, xuất trả nhà cung cấp…' : 'Bắt buộc khi xuất vượt định mức của mẻ';
            r.closest('.field').querySelector('label').innerHTML = 'Lý do' + (k === 'OTHER' ? ' <span class="req">*</span>' : '');
            m.querySelector('#ifNote').textContent = k === 'EXTRA' ? 'Phiếu bổ sung gắn mẻ: hệ thống so với định mức của mẻ – vượt thì phải ghi lý do, kế toán / trưởng kho hậu kiểm.' : 'Phiếu Khác không gắn mẻ – ghi rõ lý do để đối chiếu cuối tháng.';
          };
          m.querySelectorAll('#ifKind label').forEach(l => l.onclick = () => { setKind(l.dataset.k); refreshLots(); });
          const bsel = m.querySelector('#ifBatch'); if (bsel) bsel.onchange = refreshLots;
          setKind(kind);
          if (req) m.querySelector('#ifNote').textContent = 'Kho chọn lô (mặc định theo hạn dùng gần nhất), sửa số nếu cần rồi Lưu & ghi sổ – bếp thấy ngay ở Bếp hôm nay.';
          m.querySelector('#ifWh').onchange = () => { lines.forEach(l => { l.key = ''; }); refreshLots(); };
          m.querySelector('#ifAdd').onclick = () => { sync(); lines.push({ ingredientId: '', qty: '' }); draw(); };
          draw(); refreshLots();
          const save = post => {
            sync();
            const ls = lines.filter(l => l.ingredientId && Number(l.qty) > 0), reason = m.querySelector('#ifReason').value.trim();
            if (!wh() || !ls.length) return UI.toast('Chọn kho, nguyên liệu và nhập số lượng xuất', 'err');
            const bi = m.querySelector('#ifBatch'), batchId = req ? req.batchId : bi && bi.value;
            if (!req && kind === 'EXTRA' && !batchId) return UI.toast('Phiếu bổ sung cho bếp phải chọn mẻ nhận hàng', 'err');
            if (kind === 'OTHER' && reason.length < 3) return UI.toast('Phiếu xuất Khác phải ghi lý do', 'err');
            const listLine = ls.map(l => ({ ingredientId: l.ingredientId, quantity: Number(l.qty), unitId: l.unitId || null, materialLotId: l.materialLotId || null }));
            const btns = m.querySelectorAll('#ifDraft, #ifPost'); btns.forEach(b => { b.disabled = true; });
            const end = r => { btns.forEach(b => { b.disabled = false; }); return r; };
            // LOTX-1 (D-197 e): phiếu có hàng tươi / sơ chế chưa quét → không ghi sổ thẳng, mở hộp quét tem (quét xong ghi sổ ở đó).
            const needScan = d => (d && d.listLine || []).some(l => l.fresh && l.materialLotId && !l.lotConfirmed);
            const toScan = (no, id) => { close(); UI.toast(`Phiếu <b>${esc(no || '')}</b> có hàng tươi / sơ chế – quét tem lô thực lấy rồi ghi sổ`, 'warn'); if (APP.issueScan) APP.issueScan(id, o.done || APP.refresh); else if (o.done) o.done(); };
            const finish = (no, posted, id, data) => {
              close(); UI.toast(posted ? `Đã ghi sổ phiếu xuất <b>${esc(no || '')}</b>` : `Đã lưu phiếu xuất nháp <b>${esc(no || '')}</b>`, 'ok'); if (o.done) o.done(); else APP.refresh();
              // LOTX-1 (D-197 f): lô còn bao dở sau xuất → mời in tem bao dở trước.
              const seen = {}, open = posted ? ((data && data.listLine) || []).filter(l => l.openPackAfter && l.materialLotId && !seen[l.materialLotId] && (seen[l.materialLotId] = 1)) : [];
              if (open.length && APP.lotOpenPackLabels) return APP.lotOpenPackLabels(open.map(l => ({ id: l.materialLotId, lotNumber: l.lotNumber, ingredientName: l.ingredientName })));
              // D-195 c: In phiếu sau khi ghi sổ (quyền In scm-issue) – bỏ qua được.
              if (posted && id && perm('scm-issue', 'print')) UI.confirm(`Đã ghi sổ phiếu xuất <b>${esc(no || '')}</b>. In phiếu xuất kho để giao kèm hàng?`, () => Store.download('MaterialIssue/Print', { id }).then(x => { if (x.ok) UI.toast('Đã tải phiếu xuất kho', 'ok'); }), { title: 'In phiếu xuất', ok: 'In phiếu' });
            };
            if (req) return Store.act('MaterialIssue/UpdateDraft', { json: { id: req.id, reason: reason || null, post, listLine }, tables: TABLES }).then(r => {
              end(r); if (!r.ok) return;
              const st = ((r.data && r.data.materialIssue) || {}).status;
              if (post && st === 'Draft' && needScan(r.data)) return toScan(req.issueNumber, req.id);
              finish(req.issueNumber, post && st !== 'Draft', req.id, r.data);
            });
            Store.act('MaterialIssue/Create', { json: { warehouseId: wh(), issueKind: kind, productionBatchId: kind === 'EXTRA' ? batchId : null, reason: reason || null, listLine }, tables: TABLES }).then(r => {
              if (!r.ok) return end(r);
              const mi = (r.data && r.data.materialIssue) || {}, w = (r.data && r.data.listWarning) || [];
              if (w.length) UI.toast(w.map(s => esc(s)).join('<br>'), 'warn');
              if (!post || !mi.id) { end(r); return finish(mi.issueNumber, false); }
              if (needScan(r.data)) { end(r); return toScan(mi.issueNumber, mi.id); }
              Store.act('MaterialIssue/Post', { form: { Id: mi.id }, tables: TABLES }).then(p => { end(p); if (p.ok) finish(mi.issueNumber, true, mi.id, p.data); else { close(); UI.toast(`Phiếu <b>${esc(mi.issueNumber || '')}</b> đã lưu nháp – chưa ghi sổ được`, 'warn'); if (o.done) o.done(); } });
            });
          };
          m.querySelector('#ifDraft').onclick = () => save(false);
          m.querySelector('#ifPost').onclick = () => save(true);
        } });
    });
  };

  APP.issueReject = (req, done) => {
    UI.modal({ title: 'Không xuất yêu cầu của bếp', sub: `Mẻ ${esc(req.batchNumber || '')} · ${esc(req.items || '')}`,
      body: fld('Lý do không xuất', '<input class="input" id="irReason" maxlength="500" placeholder="vd. hết hàng, bếp dùng hàng dư kho bảo quản…">', true, true),
      foot: '<button class="btn" data-close>Hủy</button><button class="btn danger" id="irGo">Không xuất</button>',
      onMount: (m, close) => m.querySelector('#irGo').onclick = () => {
        const r = m.querySelector('#irReason').value.trim();
        if (r.length < 3) return UI.toast('Ghi lý do không xuất để bếp biết', 'err');
        Store.act('MaterialIssue/Cancel', { form: { Id: req.id, Reason: r }, tables: TABLES }).then(x => { if (!x.ok) return; close(); UI.toast('Đã báo bếp: kho không xuất', 'ok'); if (done) done(); else APP.refresh(); });
      } });
  };

  /** b: { id, batchNumber, dishName, lines: [{ ingredientId, name, unitName }] } – nguyên liệu của mẻ để chọn nhanh. */
  APP.issueExtraAsk = (b, done) => {
    Promise.all([Store.ensure('Ingredient'), Store.ensure('UnitMeasure')]).then(() => {
      const known = (b.lines || []).filter(l => l.ingredientId);
      const rows = [{ ingredientId: '', qty: '' }];
      const ingSel = v => `<select class="select" data-f="ing"><option value="">Chọn nguyên liệu</option>${known.length ? `<optgroup label="Nguyên liệu của mẻ">${known.map(l => `<option value="${l.ingredientId}" ${l.ingredientId === v ? 'selected' : ''}>${esc(l.name || ingName(l.ingredientId))}</option>`).join('')}</optgroup><optgroup label="Nguyên liệu khác">` : ''}${opts('Ingredient', known.some(l => l.ingredientId === v) ? '' : v)}${known.length ? '</optgroup>' : ''}</select>`;
      const rowHtml = (l, i) => `<div class="if-ln xa" data-i="${i}"><div>${ingSel(l.ingredientId)}</div><div><input class="input" type="number" min="0" step="0.001" data-f="q" value="${has(l.qty) ? l.qty : ''}" placeholder="Số lượng" aria-label="Số lượng xin thêm"><div class="u">${esc(l.unitName || '')}</div></div><div>${rows.length > 1 ? `<button type="button" class="btn xs" data-del="${i}" aria-label="Bỏ dòng">${I('trash')}</button>` : ''}</div></div>`;
      UI.modal({ title: 'Xin xuất thêm', sub: `Mẻ <b>${esc(b.batchNumber || '')}</b> ${esc(b.dishName || '')} – kho nhận yêu cầu ở Việc của tôi, lập phiếu xuất bổ sung rồi giao.`,
        body: '<div class="if-hd xa"><span>Nguyên liệu</span><span>Số lượng xin thêm</span><span></span></div><div id="xaLines"></div>' + `<button type="button" class="btn sm mt" id="xaAdd">${I('plus')} Thêm dòng</button>`
          + fld('Lý do', '<input class="input" id="xaReason" maxlength="500" placeholder="vd. hao hụt sơ chế cao, thêm suất, rơi vỡ…">', true, true),
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="xaGo">Gửi kho</button>',
        onMount: (m, close) => {
          const box = m.querySelector('#xaLines');
          const sync = () => box.querySelectorAll('.if-ln').forEach(div => { const l = rows[+div.dataset.i], s = div.querySelector('[data-f="ing"]'); if (s.value !== l.ingredientId) { l.ingredientId = s.value; const k = known.find(z => z.ingredientId === s.value); l.unitName = (k && k.unitName) || unitOf(s.value).unitName; } l.qty = div.querySelector('[data-f="q"]').value; });
          const draw = () => { box.innerHTML = rows.map(rowHtml).join(''); UI.enhanceSelects && UI.enhanceSelects(box); box.querySelectorAll('[data-f="ing"]').forEach(s => s.onchange = () => { sync(); draw(); }); box.querySelectorAll('[data-del]').forEach(x => x.onclick = () => { sync(); rows.splice(+x.dataset.del, 1); draw(); }); };
          draw();
          m.querySelector('#xaAdd').onclick = () => { sync(); rows.push({ ingredientId: '', qty: '' }); draw(); };
          m.querySelector('#xaGo').onclick = () => {
            sync();
            const ls = rows.filter(l => l.ingredientId && Number(l.qty) > 0), reason = m.querySelector('#xaReason').value.trim();
            if (!ls.length) return UI.toast('Chọn nguyên liệu và nhập số lượng xin thêm', 'err');
            if (reason.length < 3) return UI.toast('Ghi lý do xin xuất thêm', 'err');
            Store.act('ProductionBatch/RequestExtra', { json: { id: b.id, reason, listLine: ls.map(l => ({ ingredientId: l.ingredientId, quantity: Number(l.qty) })) }, tables: TABLES }).then(r => {
              if (!r.ok) return;
              close(); UI.toast(esc((r.res && r.res.responseMessage) || 'Đã gửi yêu cầu xin xuất thêm cho kho'), 'ok');
              if (done) done(); else APP.refresh();
            });
          };
        } });
    });
  };
})();

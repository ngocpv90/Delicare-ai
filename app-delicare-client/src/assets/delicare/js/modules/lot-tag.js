/* LOT-TAG-1 (D-152 c–g): tem lô QR + quét tem.
 * - APP.lotLabels(lots): hộp "In tem lô" – mỗi lô 1 dòng, số tem = số kiện (mặc định 1, sửa được), MaterialLot/PrintLabels → PDF 50 × 30 mm cho máy in nhiệt.
 *   QR chứa link <địa chỉ web>/l/<mã lô>; điện thoại quét → mở trang lô (index.html chuyển /l/<mã> → #/quan-tri/l/<mã>, core/app.js tra MaterialLot/GetByCode).
 * - APP.lotScanBox(host, onCode, opt): ô quét – máy quét cầm tay "gõ" mã / link rồi Enter; ô tự giữ con trỏ để quét liên tục.
 * - APP.issueScan(id): quét tem trên phiếu xuất Nháp (MaterialIssue/ScanLot) – đúng lô → xác nhận; lô khác khi còn lô hạn sớm hơn → hỏi lý do
 *   (lô gợi ý hỏng · không tìm thấy · khác); lô hết hạn / tạm giữ / nhầm nguyên liệu → chặn, báo ngay. Ghi sổ từ đây (cảnh báo dòng chưa quét).
 * - Phiếu xuất đang quét được nhớ 2 giờ (localStorage) → trang lô mở từ QR điện thoại có nút "Quét vào phiếu xuất …".
 */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const ACTIVE_KEY = 'dc.lotScanIssue', ACTIVE_MS = 2 * 3600 * 1000;
  const REASONS = [['BROKEN', 'Lô gợi ý hỏng / hư bao bì'], ['NOT_FOUND', 'Không tìm thấy lô gợi ý'], ['OTHER', 'Lý do khác']];
  const TABLES = ['MaterialIssue', 'MaterialIssueLine'];

  APP.lotActiveIssue = () => {
    try {
      const a = JSON.parse(localStorage.getItem(ACTIVE_KEY) || 'null');
      return a && a.id && Date.now() - a.at < ACTIVE_MS ? a : null;
    } catch (e) { return null; }
  };
  const setActive = (id, no) => { try { localStorage.setItem(ACTIVE_KEY, JSON.stringify({ id, no, at: Date.now() })); } catch (e) { /* bỏ qua */ } };
  const clearActive = id => { const a = APP.lotActiveIssue(); if (a && a.id === id) try { localStorage.removeItem(ACTIVE_KEY); } catch (e) { /* bỏ qua */ } };

  // ================= Ô quét =================
  APP.lotScanBox = (host, onCode, opt = {}) => {
    host.innerHTML = `<div class="lt-scan" style="display:flex;gap:8px;align-items:center;flex-wrap:wrap"><span style="flex:0 0 auto">${I('search')}</span><input class="input" data-scan placeholder="${esc(opt.placeholder || 'Quét tem lô (hoặc gõ mã lô) rồi Enter')}" autocomplete="off" style="flex:1 1 220px;min-width:0"><button class="btn sm" data-scan-go>Tìm</button></div><div class="small mt" data-scan-msg></div>`;
    const input = host.querySelector('[data-scan]'), msg = host.querySelector('[data-scan-msg]');
    let busy = false;
    const go = () => {
      const code = input.value.trim(); if (!code || busy) return;
      busy = true; input.value = '';
      Promise.resolve(onCode(code)).finally(() => { busy = false; if (opt.keepFocus !== false) input.focus(); });
    };
    input.onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); go(); } };
    host.querySelector('[data-scan-go]').onclick = go;
    if (opt.focus !== false) setTimeout(() => input.focus(), 60);
    return {
      input,
      say: (html, kind) => { msg.className = 'small mt ' + (kind === 'ok' ? 'good' : kind === 'err' ? 'bad' : kind === 'warn' ? 'warn' : 'muted'); msg.innerHTML = html || ''; },
    };
  };

  // ================= In tem =================
  /** Xem trước tem trên màn hình – không ghi "đã in". items: [{ materialLotId, copies }] */
  APP.lotLabelPreview = items => Store.act('MaterialLot/GetLabels', { json: { listItem: items, baseUrl: location.origin } }).then(r => {
    if (!r.ok) return;
    const labels = Array.isArray(r.data) ? r.data : [], shown = labels.slice(0, 24);
    UI.modal({
      title: 'Xem trước tem', size: 'lg',
      sub: `${U.num(labels.length)} tem · khổ 50 × 30 mm${labels.length > shown.length ? ` · hiện ${shown.length} tem đầu` : ''}`,
      body: '<div style="display:grid;grid-template-columns:repeat(auto-fill,minmax(190px,1fr));gap:10px">' + shown.map(t => `<div style="border:2px solid #263238;border-radius:6px;padding:8px 10px;aspect-ratio:5/3;font-size:13px;overflow:hidden"><b>${esc(t.lotNumber || '')}</b><div>${esc(t.ingredientName || '')}</div>`
        + `<div class="small">HSD ${t.expiryDate ? U.date(t.expiryDate) : '—'} · ${esc(t.storageName || '')}</div>`
        + `<div class="small muted">${esc(t.quantityText || '')}${t.copies > 1 ? ` · ${t.copyNo}/${t.copies}` : ''}</div>`
        + (t.useFirst ? '<div class="small" style="font-weight:600">ƯU TIÊN DÙNG TRƯỚC</div>' : '') + '</div>').join('') + '</div>',
      foot: '<button class="btn" data-close>Đóng</button>',
    });
  });
  /** lots: [{ id, lotNumber, ingredientName, expiryDate, copies }] */
  APP.lotLabels = lots => {
    const list = (lots || []).filter(l => l && l.id);
    if (!list.length) return UI.toast('Chưa có lô để in tem', 'warn');
    UI.modal({
      title: 'In tem lô', sub: 'Tem 50 × 30 mm cho máy in nhiệt – mỗi kiện dán 1 tem, mọi kiện của một lô dùng chung 1 mã. QR mở trang lô trên điện thoại.', size: 'lg',
      body: `<div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Lô</th><th>Nguyên liệu</th><th>HSD</th><th>Số tem (số kiện)</th></tr></thead><tbody>${list.map((l, i) => `<tr><td><b>${esc(l.lotNumber || '')}</b></td><td>${esc(l.ingredientName || '')}</td><td>${l.expiryDate ? U.date(l.expiryDate) : '–'}</td><td><input class="input" type="number" min="1" max="500" step="1" data-cp="${i}" value="${l.copies || 1}" style="width:90px"></td></tr>`).join('')}</tbody></table></div>
        <div class="small muted mt">Khung tem theo vùng bảo quản: <b style="color:#1E88E5">Mát</b> · <b style="color:#5E35B1">Đông</b> · <b style="color:#EF6C00">Khô</b>. Lô nhận có điều kiện in thêm "ƯU TIÊN DÙNG TRƯỚC".</div>`,
      foot: `<button class="btn" data-close>Đóng</button><button class="btn" id="ltPv">Xem tem</button><button class="btn" id="ltDl">Tải PDF</button><button class="btn primary" id="ltGo">${I('export')} In tem</button>`,
      onMount: m => {
        // Xem tem: chỉ xem (MaterialLot/GetLabels – không ghi "đã in"). In tem: mở hộp thoại in để chọn máy in. Tải PDF: lưu tệp như cũ.
        const read = () => {
          const items = list.map((l, i) => ({ materialLotId: l.id, copies: Math.round(Number(m.querySelector(`[data-cp="${i}"]`).value)) }));
          if (items.some(x => !(x.copies >= 1 && x.copies <= 500))) { UI.toast('Số tem mỗi lô từ 1 đến 500', 'err'); return null; }
          const total = items.reduce((s, x) => s + x.copies, 0);
          if (total > 500) { UI.toast('Mỗi lần in tối đa 500 tem', 'err'); return null; }
          return { items, total };
        };
        const send = print => {
          const r = read(); if (!r) return;
          Store.download('MaterialLot/PrintLabels', {}, { listItem: r.items, baseUrl: location.origin }, { print }).then(x => { if (x.ok) UI.toast(x.printed ? `Đã gửi ${U.num(r.total)} tem ra hộp thoại in – chọn máy in tem` : `Đã tải ${U.num(r.total)} tem – mở PDF và in bằng máy in tem`, 'ok'); });
        };
        m.querySelector('#ltGo').onclick = () => send(true);
        m.querySelector('#ltDl').onclick = () => send(false);
        m.querySelector('#ltPv').onclick = () => { const r = read(); if (r) APP.lotLabelPreview(r.items); };
      }
    });
  };

  // ================= Quét tem trên phiếu xuất Nháp =================
  APP.issueScan = (id, done) => { // KHO-5.3: done = vẽ lại tab Xuất cho bếp sau khi ghi sổ (mặc định APP.refresh)
    Store.query('MaterialIssue/GetDetail', { id }).then(x => {
      if (!x.ok || !x.data) return UI.toast(esc(x.message || 'Không tải được phiếu xuất'), 'err');
      let d = x.data;
      const mi = () => d.materialIssue || {};
      if (mi().status !== 'Draft') return UI.toast('Chỉ quét tem trên phiếu xuất Nháp', 'warn');
      setActive(id, mi().issueNumber);
      let pending = null; // { code } chờ chọn lý do lệch FEFO
      const rowsHtml = () => (d.listLine || []).map(l => `<tr><td><b>${esc(l.ingredientName || '')}</b><span class="sub">${esc(l.ingredientCode || '')}</span></td><td>${esc(l.lotNumber || 'Không theo lô')}${l.expiryDate ? `<span class="sub">HSD ${U.date(l.expiryDate)}</span>` : ''}${!l.materialLotId ? '' : '<div class="mt">' + (l.lotConfirmed ? (l.lotDeviation ? UI.tag('Lệch FEFO: ' + l.lotDeviation, 'orange') : UI.tag('Đã quét', 'green')) : UI.tag('Chưa quét', 'red')) + '</div>'}</td><td class="num">${U.num(l.quantity, 3)} ${esc(l.unitName || '')}</td></tr>`).join('');
      const progress = () => { const ls = (d.listLine || []).filter(l => l.materialLotId), ok = ls.filter(l => l.lotConfirmed).length; return { ok, all: ls.length }; };
      UI.modal({
        title: 'Quét tem lô – phiếu ' + esc(mi().issueNumber || ''), sub: esc(d.warehouseName || '') + ' · soạn hàng: quét tem từng kiện, hệ thống đối chiếu lô gợi ý theo hạn dùng.', size: 'lg',
        body: `<div class="card panel mb" id="isScanBox"></div><div id="isReason"></div><div class="small mb" id="isProg"></div><div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Nguyên liệu</th><th>Lô · xác nhận</th><th class="num">Số lượng</th></tr></thead><tbody id="isRows"></tbody></table></div>`,
        foot: `<button class="btn" data-close>Đóng</button>${Store.perm('scm-issue').edit ? '<button class="btn primary" id="isPost">Ghi sổ xuất kho</button>' : ''}`,
        onMount: (m, close) => {
          const draw = () => {
            m.querySelector('#isRows').innerHTML = rowsHtml();
            const p = progress();
            m.querySelector('#isProg').innerHTML = `Đã quét <b>${p.ok}</b> / ${p.all} dòng có lô${p.ok < p.all ? ` · <span class="warn">còn ${p.all - p.ok} dòng chưa quét</span>` : p.all ? ' · <span class="good">đủ</span>' : ''}`;
          };
          const box = APP.lotScanBox(m.querySelector('#isScanBox'), code => send(code));
          const reasonBox = m.querySelector('#isReason');
          const send = (code, reason, note) => Store.act('MaterialIssue/ScanLot', { form: { Id: id, Code: code, Reason: reason || '', ReasonNote: note || '' }, tables: TABLES, quiet: true }).then(r => {
            if (!r.ok) { box.say(`${I('alert')} ${esc(r.message || 'Không quét được')}`, 'err'); return; }
            const s = r.data || {};
            if (s.status === 'NEED_REASON') {
              pending = { code };
              box.say('', '');
              reasonBox.innerHTML = `<div class="notice warn mb">${I('alert')}<div><b>${esc(s.message || '')}</b><div class="row-flex mt">${REASONS.map(([k, lb]) => `<button class="btn sm ${k === 'OTHER' ? '' : 'orange'}" data-rs="${k}">${lb}</button>`).join('')}<button class="btn sm" data-rs="">Quét lại lô đúng</button></div><div class="mt" id="isOther" hidden><input class="input" id="isOtherNote" placeholder="Ghi rõ lý do (ít nhất 3 ký tự)"><button class="btn sm orange mt" id="isOtherGo">Dùng lô ${esc(s.lotNumber || '')}</button></div></div></div>`;
              reasonBox.querySelectorAll('[data-rs]').forEach(b => b.onclick = () => {
                const k = b.dataset.rs;
                if (!k) { pending = null; reasonBox.innerHTML = ''; box.input.focus(); return; }
                if (k === 'OTHER') { reasonBox.querySelector('#isOther').hidden = false; reasonBox.querySelector('#isOtherNote').focus(); return; }
                send(pending.code, k);
              });
              const og = reasonBox.querySelector('#isOtherGo');
              og.onclick = () => { const n = reasonBox.querySelector('#isOtherNote').value.trim(); if (n.length < 3) return UI.toast('Ghi rõ lý do (ít nhất 3 ký tự)', 'err'); send(pending.code, 'OTHER', n); };
              return;
            }
            pending = null; reasonBox.innerHTML = '';
            if (s.detail) d = s.detail;
            box.say(`${I('check')} ${esc(s.message || 'Đã xác nhận')}`, 'ok');
            draw(); box.input.focus();
          });
          draw();
          const bp = m.querySelector('#isPost');
          if (bp) bp.onclick = () => {
            const p = progress(), no = esc(mi().issueNumber || '');
            UI.confirm(`Ghi sổ phiếu xuất <b>${no}</b>?${p.ok < p.all ? `<div class="warn mt">Còn <b>${p.all - p.ok}</b> dòng chưa quét tem – ghi sổ theo lô gợi ý và được thống kê là "chưa xác nhận lô".</div>` : ''}<div class="mt">Tồn kho bị trừ theo từng lô, không sửa được sau khi ghi.</div>`,
              () => Store.act('MaterialIssue/Post', { form: { Id: id }, tables: ['MaterialLot', 'InventoryBalance', 'InventoryTransaction', 'MaterialIssue', 'MaterialIssueLine', 'MaterialReservation'] }).then(r => {
                if (!r.ok) return;
                clearActive(id); close();
                const w = (r.data && r.data.listWarning) || [];
                UI.toast('Đã ghi sổ xuất kho' + (w.length ? ' – ' + esc(w.join('; ')) : ''), w.length ? 'warn' : 'ok'); (done || APP.refresh)();
              }), { ok: 'Ghi sổ xuất kho' });
          };
        }
      });
    });
  };

  /** Sau khi nhận hàng tạo lô (ghi sổ / kết luận QC): hỏi in tem ngay. receipts: [GoodsReceiptDetailModel]. */
  APP.lotLabelsAfterReceive = receipts => {
    const seen = {}, lots = [];
    (receipts || []).forEach(d => ((d && d.listLine) || []).forEach(l => {
      if (!l.materialLotId || seen[l.materialLotId]) return; seen[l.materialLotId] = 1;
      lots.push({ id: l.materialLotId, lotNumber: l.lotNumber, ingredientName: l.ingredientName, expiryDate: l.expiryDate });
    }));
    if (!lots.length || !(Store.perm('scm-today').print || Store.perm('scm-gr').print || Store.perm('scm-lot').print || Store.perm('scm-inv-balance').print)) return;
    // KHO-3.3 (D-182, mockup bản 4): in tem là thao tác, không phải bước – bật "Tự in tem" (nhớ theo người dùng) → tải PDF ngay; tắt → in sau ở Kho hôm nay (lọc Tem: Chưa in tem).
    if (APP.autoLabelOn && APP.autoLabelOn() && APP.printLotIds) return setTimeout(() => APP.printLotIds(lots.map(l => l.id)), 300);
    setTimeout(() => UI.toast(`Đã tạo ${lots.length} lô – in tem sau ở <b>Kho hôm nay</b> (lọc Tem: Chưa in tem).`, 'ok'), 300);
  };

  /** Trang lô mở từ QR (điện thoại): quét lô vào phiếu xuất đang soạn. */
  APP.lotScanToActive = (code, after) => {
    const a = APP.lotActiveIssue(); if (!a) return UI.toast('Không có phiếu xuất đang quét – mở phiếu xuất Nháp, bấm "Quét lô" trước', 'warn');
    const send = (reason, note) => Store.act('MaterialIssue/ScanLot', { form: { Id: a.id, Code: code, Reason: reason || '', ReasonNote: note || '' }, tables: TABLES, quiet: true }).then(r => {
      if (!r.ok) return UI.toast(esc(r.message || 'Không quét được'), 'err');
      const s = r.data || {};
      if (s.status === 'NEED_REASON') {
        return UI.modal({
          title: 'Lô nên xuất trước', sub: esc(a.no || ''), body: `<div class="notice warn">${I('alert')}<div>${esc(s.message || '')}</div></div><div class="row-flex mt">${REASONS.filter(x => x[0] !== 'OTHER').map(([k, lb]) => `<button class="btn orange" data-rs="${k}">${lb}</button>`).join('')}</div>`,
          onMount: (m, close) => m.querySelectorAll('[data-rs]').forEach(b => b.onclick = () => { close(); send(b.dataset.rs); })
        });
      }
      UI.toast(esc(s.message || 'Đã xác nhận') + ' – phiếu ' + esc(a.no || ''), 'ok');
      if (after) after();
    });
    send();
  };
})();

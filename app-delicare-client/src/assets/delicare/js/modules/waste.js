/* SCB-1.5 (D-161 i – mockup M6 prep-kitchen-store): Điều hành › Hao hụt & nhà cung cấp (#/dash-waste) – chỉ đọc.
 * Thẻ chỉ số (hao hụt sơ chế TB so tháng trước, tiền hao hụt, giao thiếu so phiếu giao NCC, phiếu thiếu số cân), biểu đồ hao hụt sơ chế theo NCC × 6 tháng
 * (chọn nguyên liệu, đường TB chung nét đứt), bảng so NCC theo giá thực sau sơ chế (giá mua ÷ (1 − hao hụt)), cảnh báo lệch TB 30 ngày > ngưỡng, Xuất Excel.
 * API: WasteReport/GetDashboard · WasteReport/Export. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc, FN = APP.FN || (APP.FN = {});
  const ID = 'dash-waste';
  if (!FN[ID]) FN[ID] = { extra: true, ph: 'SCB', grp: 'Điều hành', fn: 'Hao hụt theo khâu và nhà cung cấp, quy ra tiền', id: ID, name: 'Hao hụt & nhà cung cấp', types: ['DB'], table: null, rel: [], st: 'MAPPED', note: '' };
  const st = { month: null, ing: null };
  const pct = v => (v === null || v === undefined ? '–' : U.num(v, 1) + ' %');
  const ym = d => { const x = new Date(d); return `${x.getFullYear()}-${String(x.getMonth() + 1).padStart(2, '0')}-01`; };

  APP.register(ID, (el, f) => {
    f = f || FN[ID];
    const perm = Store.perm(ID), rerender = () => APP.SCREENS[ID](el, f, {});
    el.innerHTML = APP.header(f, perm.exp !== false ? `<button class="btn" id="wsExp">${I('export')} Xuất Excel</button>` : '', { noNote: true })
      + '<div id="wsBody"><div class="muted small">Đang tải…</div></div>';
    const q = {};
    if (st.month) q.month = st.month;
    if (st.ing) q.ingredientId = st.ing;
    const exp = el.querySelector('#wsExp');
    if (exp) exp.onclick = () => Store.download('WasteReport/Export', q).then(x => { if (x.ok) UI.toast('Đã tải file Excel hao hụt', 'ok'); });
    Store.query('WasteReport/GetDashboard', q).then(x => {
      if (!el.isConnected) return;
      const body = el.querySelector('#wsBody');
      if (!x.ok || !x.data) { body.innerHTML = `<div class="card panel muted">${esc(x.message || 'Không tải được số liệu hao hụt')}</div>`; return; }
      const d = x.data, month = new Date(d.month);
      st.month = ym(d.month);
      const diff = d.prepWastePercent != null && d.prevPrepWastePercent != null ? d.prepWastePercent - d.prevPrepWastePercent : null;
      const prevSub = diff === null ? '' : `${diff > 0 ? '▲' : '▼'} ${U.num(Math.abs(diff), 1)} điểm`;
      const shift = n => { const m = new Date(month); m.setMonth(m.getMonth() + n); st.month = ym(m); rerender(); };
      const now = new Date(), isCur = month.getFullYear() === now.getFullYear() && month.getMonth() === now.getMonth();
      let html = `<div class="row-flex mb" style="gap:8px;flex-wrap:wrap;align-items:center"><button class="btn sm" id="wsPrev" aria-label="Tháng trước">◀</button><b style="font-size:16px">Tháng ${String(month.getMonth() + 1).padStart(2, '0')}/${month.getFullYear()}</b><span class="small muted">đến ${U.date(d.toDate)}</span><button class="btn sm" id="wsNext" aria-label="Tháng sau" ${isCur ? 'disabled' : ''}>▶</button>`
        + (d.prepMode === 'OFF' && !d.prepOrderCount ? '<span class="small muted" style="margin-left:auto">Bản cài chưa bật sơ chế – số hao hụt sơ chế có khi bếp cân sau sơ chế.</span>' : '') + '</div>';
      html += UI.kpis([
        UI.kpi('Hao hụt sơ chế TB', pct(d.prepWastePercent), prevSub, 'chart', diff > 0 ? 'orange' : 'green'),
        UI.kpi('Tiền hao hụt sơ chế', U.moneyShort(d.prepWasteAmount), `${U.num(d.prepOrderCount)} phiếu`, 'down', 'orange'),
        UI.kpi('Giao thiếu (NCC)', U.moneyShort(d.deliveryShortAmount), d.deliveryShortPercent != null ? pct(d.deliveryShortPercent) : '', 'package', d.deliveryShortAmount > 0 ? 'red' : 'green'),
        UI.kpi('Phiếu chưa cân', U.num(d.missingWeighCount), d.missingWeighCount ? 'cần cân' : 'đủ dữ liệu', 'alert', d.missingWeighCount ? 'red' : 'green', d.missingWeighCount ? 'scm-prep' : null),
      ]);
      // Biểu đồ NCC × tháng
      const opts = (d.listIngredient || []).map(i => `<option value="${esc(i.id)}" ${i.id === d.ingredientId ? 'selected' : ''}>${esc(i.name || '')}</option>`).join('');
      const series = (d.listSeries || []).map(s => ({ name: s.name || 'NCC', values: s.listValue }));
      if (d.overall) series.push({ name: 'TB chung', values: d.overall.listValue, dashed: true, color: '#9AA58C' });
      const chart = d.ingredientId ? UI.chart({ type: 'line', title: d.ingredientName || 'Hao hụt sơ chế', labels: d.listMonth, series, labelHead: 'Tháng', unit: '%' })
        : '<div class="muted small mt">Chưa có phiếu sơ chế đã nhập kho trong 6 tháng.</div>';
      const sup = d.listSupplier || [];
      const supRows = sup.map((r, i) => {
        const first = i === 0 || sup[i - 1].ingredientId !== r.ingredientId;
        const tags = (r.isPreppedPurchase ? ' <span class="tag blue" title="NCC giao sẵn mã đã sơ chế – không qua phiếu sơ chế">mua sơ chế sẵn</span>' : '') + (r.isBest ? ' <span class="tag green">rẻ nhất</span>' : '') + (r.fewSamples ? ' <span class="tag gray" title="Ít phiếu trong tháng – số chưa đủ tin cậy">ít mẫu</span>' : '');
        return `<tr><td>${first ? `<b>${esc(r.ingredientName || '')}</b>` : ''}</td><td>${esc(r.supplierName || '')}${tags}</td><td class="num">${U.num(r.purchasePrice, 0)}</td><td class="num">${pct(r.wastePercent)}</td><td class="num"><b class="${r.isBest ? 'good' : ''}">${U.num(r.realPrice, 0)}</b></td><td class="num">${U.num(r.sampleCount)}</td></tr>`;
      }).join('');
      // Bảng so NCC đặt trước, rộng hết trang (tên NCC dài, 6 cột); biểu đồ bên dưới.
      html += `<div class="card panel mt"><b>So NCC theo giá thực sau sơ chế</b><div class="small muted mb">giá mua ÷ (1 − hao hụt) = tiền mua ÷ kg sau sơ chế · đ / ${esc((sup[0] && sup[0].unitName) || 'kg')} · chỉ phiếu 1 NCC hoặc đo đối chứng${d.mixedOrderCount ? ` (${U.num(d.mixedOrderCount)} phiếu gộp nhiều NCC không dùng để so)` : ''}</div>`
        + (sup.length ? `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Nguyên liệu</th><th>Nhà cung cấp</th><th class="num">Giá mua</th><th class="num">Hao hụt</th><th class="num">Giá thực</th><th class="num">Số phiếu</th></tr></thead><tbody>${supRows}</tbody></table></div>`
          : '<div class="muted small">Chưa có phiếu sơ chế đã nhập kho trong tháng.</div>') + '</div>'
        + `<div class="card panel mt"><div class="spread mb" style="gap:8px;flex-wrap:wrap"><b>Hao hụt sơ chế theo nhà cung cấp – 6 tháng</b>${opts ? `<select class="input" id="wsIng" style="max-width:240px" aria-label="Chọn nguyên liệu">${opts}</select>` : ''}</div>${chart}</div>`;
      const al = d.listAlert || [];
      html += `<div class="card panel mt"><b>Cảnh báo bất thường</b> <span class="small muted">lệch TB 30 ngày > ${U.num(d.alertDeltaPct, 1)} điểm · giao thiếu so phiếu giao NCC > ${U.num(d.alertDeltaPct, 1)} %</span>`
        + (al.length ? `<div class="table-wrap mt"><table class="table dc-table"><thead><tr><th>Khâu</th><th>Ngày</th><th>Nguyên liệu · NCC</th><th>Chi tiết</th><th class="num">Hao hụt</th><th></th></tr></thead><tbody>${al.map((a, i) => `<tr><td>${UI.tag(a.stageName || '', a.stage === 'PREP' ? 'red' : 'orange')}</td><td>${U.date(a.date)}</td><td>${esc(a.ingredientName || '')}<div class="small muted">${esc(a.supplierName || '')}</div></td><td class="small">${esc(a.documentNumber || '')} · ${esc(a.detail || '')}</td><td class="num"><b class="bad">${pct(a.value)}</b>${a.average != null ? `<div class="small muted">TB ${pct(a.average)}</div>` : ''}</td><td class="num"><button class="btn sm" data-al="${i}">Xem phiếu</button></td></tr>`).join('')}</tbody></table></div>`
          : '<div class="small muted mt">Không có bất thường trong tháng.</div>') + '</div>';
      body.innerHTML = html;
      body.querySelector('#wsPrev').onclick = () => shift(-1);
      body.querySelector('#wsNext').onclick = () => shift(1);
      const sel = body.querySelector('#wsIng');
      if (sel) sel.onchange = () => { st.ing = sel.value; rerender(); };
      body.querySelectorAll('[data-al]').forEach(b => b.onclick = () => {
        const a = al[+b.dataset.al];
        location.hash = APP.href(a.stage === 'DELIVERY' ? 'scm-gr-detail?id=' + encodeURIComponent(a.documentId) : 'scm-prep');
      });
      body.querySelectorAll('[data-go]').forEach(c => c.onclick = () => { location.hash = APP.href(c.dataset.go); });
    });
  });
})();

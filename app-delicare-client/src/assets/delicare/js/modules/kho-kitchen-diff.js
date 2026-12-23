/* XNK-1.3 (làn B – D-218 h): khối "Bếp nhận lệch" ở Việc kho hôm nay › Xuất cho bếp – dòng bếp nhận lệch quá ngưỡng (Prep:KitchenReceiveTolerancePercent), kho chọn:
 *   Kho xuất sai → bút toán điều chỉnh (tồn + giá vốn mẻ đổi theo số bếp nhận) · Hao hụt → bắt buộc lý do, tồn không đổi.
 * Lệch trong ngưỡng chỉ ghi nhận (không hiện ở đây). Dòng của ca đang xem xếp trước; dòng ca khác / ngày trước (7 ngày) vẫn hiện để kho xử lý cho hết.
 * API: GET MaterialIssue/GetKitchenDiffs?fromDate=&onlyOpen=true · POST MaterialIssue/ResolveKitchenDiff (form: MaterialIssueLineId, Resolution WRONG_ISSUE|LOSS, Reason).
 * Hợp đồng (XNK-1.0): APP.khoKitchenDiff(host, { day, shift, reload }) – kho-work.js gọi trong tab Xuất cho bếp; không có dòng lệch → để trống host. */
(function () {
  'use strict';
  const U = UTIL, I = U.icon, esc = U.esc;
  const kg = v => (v === null || v === undefined ? '–' : U.num(v, 3));
  const who = a => a && (a.fullName || a.date) ? `${esc(a.fullName || '–')}${a.roleName ? ', ' + esc(a.roleName) : ''}${a.date ? ' lúc ' + esc(U.dt(a.date)) : ''}` : '–';

  APP.khoKitchenDiff = function (host, opt) {
    if (!host) return;
    opt = opt || {};
    const day = opt.day || U.day(new Date().toISOString());
    host.innerHTML = '';
    Store.query('MaterialIssue/GetKitchenDiffs', { fromDate: U.addDays(day, -7), onlyOpen: true }).then(x => {
      if (!host.isConnected || !x.ok) return;
      const rows = (x.list || []).slice().sort((a, b) => ((b.shiftCode === opt.shift) - (a.shiftCode === opt.shift)) || String(b.date || '').localeCompare(String(a.date || '')));
      if (!rows.length) { host.innerHTML = ''; return; }
      const canEdit = Store.perm('scm-issue').edit === true;
      host.innerHTML = `<div class="notice danger" style="margin-bottom:12px">${I('help')}<div class="grow"><b>Bếp nhận lệch số kho xuất – ${U.num(rows.length)} dòng cần kho xử lý</b>
        <div class="small">Kho xuất sai: sửa số xuất theo số bếp nhận (tồn kho và giá vốn mẻ đổi theo). Hao hụt: giữ số xuất, ghi lý do.</div></div></div>
        <div class="table-wrap" style="margin-bottom:16px"><table class="table dc-table"><thead><tr><th>Hàng</th><th class="num">Kho xuất</th><th class="num">Bếp nhận</th><th>Lệch</th><th>Người xuất</th><th>Người nhận</th>${canEdit ? '<th></th>' : ''}</tr></thead><tbody>
        ${rows.map((r, i) => `<tr><td><b>${esc(r.ingredientName || '')}</b><div class="small muted">${esc(r.shiftName || r.shiftCode || '')}${r.date ? ' · ' + esc(U.date(r.date)) : ''} · phiếu ${esc(r.issueNumber || '')}${r.warehouseName ? ' · ' + esc(r.warehouseName) : ''}</div></td>
          <td class="num">${kg(r.issuedQuantity)} <span class="small muted">${esc(r.unitName || '')}</span></td>
          <td class="num">${kg(r.receivedQuantity)} <span class="small muted">${esc(r.unitName || '')}</span></td>
          <td>${UI.tag(`${r.differenceQuantity > 0 ? '+' : '−'}${kg(Math.abs(r.differenceQuantity))} (${U.num(Math.abs(r.differencePercent), 1)} %)`, 'red')}</td>
          <td class="small">${who(r.issuedBy)}</td><td class="small">${who(r.kitchenReceivedBy)}</td>
          ${canEdit ? `<td style="white-space:nowrap"><button type="button" class="btn sm" data-kd="${i}" data-res="WRONG_ISSUE">Kho xuất sai</button> <button type="button" class="btn sm" data-kd="${i}" data-res="LOSS" ${r.differenceQuantity > 0 ? 'disabled title="Bếp nhận nhiều hơn số xuất – chọn Kho xuất sai"' : ''}>Hao hụt</button></td>` : ''}</tr>`).join('')}
        </tbody></table></div>`;
      const send = (r, res, why) => Store.act('MaterialIssue/ResolveKitchenDiff', { form: { MaterialIssueLineId: r.materialIssueLineId, Resolution: res, Reason: why || '' }, tables: ['MaterialIssueLine', 'InventoryTransaction'] })
        .then(z => { if (!z.ok) return; UI.toast(esc((z.res && z.res.responseMessage) || 'Đã xử lý'), 'ok'); if (opt.reload) opt.reload(); else APP.khoKitchenDiff(host, opt); });
      host.querySelectorAll('[data-kd]').forEach(b => b.onclick = () => {
        const r = rows[+b.dataset.kd], res = b.dataset.res, line = `${esc(r.ingredientName || '')}: kho xuất ${kg(r.issuedQuantity)}, bếp nhận ${kg(r.receivedQuantity)} ${esc(r.unitName || '')}`;
        if (res === 'WRONG_ISSUE') UI.confirm(`${line}.<br>Sửa số xuất thành ${kg(r.receivedQuantity)} ${esc(r.unitName || '')} – tồn kho và giá vốn mẻ đổi theo.`, why => send(r, res, why), { title: 'Kho xuất sai', input: 'Ghi chú (không bắt buộc)', ok: 'Sửa số xuất' });
        else UI.confirm(`${line}.<br>Giữ số xuất, ghi phần thiếu là hao hụt.`, why => send(r, res, why), { title: 'Hao hụt', input: 'Lý do hao hụt', required: true, ok: 'Ghi hao hụt' });
      });
    });
  };
})();

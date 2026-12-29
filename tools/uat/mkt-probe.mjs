// MKT-5: dò dữ liệu thử trên DB dev – tuần có thực đơn đã công bố + khách nhiều điểm giao (chỉ đọc).
import { token, client, addDays, monday, today } from './lib.mjs';
const c = client(await token('uat.sal-sales', process.env.UAT_PASSWORD));
const m0 = monday(today());
for (let w = 0; w < 8; w++) {
  const wk = addDays(m0, 7 * w);
  const ov = await c.get('/Order/GetWeekOverview', { WeekStart: wk });
  const cus = (ov.data?.listCustomer || []).map(x => ({ id: x.customerId, n: x.customerName, p: x.listPoint.length, t: x.listPoint.reduce((a, p) => a + (Number(p.totalWeek) || 0), 0) })).sort((a, b) => b.p - a.p);
  const top = cus[0];
  let meta = null;
  if (top) meta = await c.json('/Order/PreviewChangeMenu', { customerId: top.id, weekStart: wk, mealType: 'TRUA' });
  console.log(wk, 'khách', cus.length, 'điểm', cus.reduce((a, x) => a + x.p, 0), '| nhiều điểm nhất:', top?.n, top?.p, 'suất', top?.t, '| menu ngày:', (meta?.data?.listDay || []).map(d => (d.defaultSetName ? 'M' : '-') + (d.reason ? '!' : '')).join(''), '| menu chọn', (meta?.data?.listSet || []).length, meta?.responseMessage && meta.responseCode !== 200 ? meta.responseMessage : '');
}

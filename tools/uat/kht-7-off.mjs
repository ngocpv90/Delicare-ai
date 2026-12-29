// KHT-7 (D-228, AC1): công tắc BusinessRules:WeekPlan:Enabled TẮT (mặc định) → mọi thứ như trước.
//   Tuần thử (mặc định 2027-11-29, chưa có thực đơn): KD lập → gửi khách / tải phiếu KHÔNG bị chặn bởi Kế hoạch tuần → gửi duyệt
//   → COO duyệt MỘT cấp là công bố (như TDM-6) → Kế hoạch tuần trả "chưa bật" khi trình. Tuần đã chạy lúc bật (A) vẫn sửa suất được.
// Dùng: UAT_API=http://localhost:5135 node tools/uat/kht-7-off.mjs --yes [--w 2027-11-29] [--a 2027-12-20]
import { APPLY, guard, token, client, ok, need } from './lib.mjs';

const arg = (k, d) => { const i = process.argv.indexOf('--' + k); return i > 0 ? process.argv[i + 1] : d; };
const WEEK = arg('w', '2027-11-29'), WEEK_A = arg('a', '2027-12-20');
const CUSTOMER = arg('customer', 'c9d9a015-2548-42ac-b84c-08df5cd899cf');
const rows = [];
const check = (name, expect, actual, pass) => { rows.push([name, String(expect), String(actual), pass ? 'ĐẠT' : 'CHƯA ĐẠT']); console.log(`  ${pass ? '✓' : '✗'} ${name}: ${actual}${pass ? '' : ' (kỳ vọng ' + expect + ')'}`); };
const msg = r => (r && (r.responseMessage || '')).slice(0, 160);

await guard();
if (!APPLY) { console.log('Chỉ thử – thêm --yes để chạy thật trên DB dev.'); process.exit(0); }
const pass = need('UAT_PASSWORD');
const as = async u => client(await token(u, pass));
const KD = await as('uat.sal-sales'), COO = await as('uat.coo');
const week = async wk => (await KD.get('/Menu/GetWeek', { WeekStart: wk })).data;
const ov = (await KD.get('/Order/GetWeekOverview', { weekStart: WEEK })).data;
const LOC = (ov.listCustomer.find(c => c.customerId === CUSTOMER)).listPoint[0].deliveryLocationId;

const l = await KD.get('/WeekPlan/GetList', {});
check('Danh sách Kế hoạch tuần báo công tắc tắt', 'enabled=false', 'enabled=' + l.data?.enabled, l.data?.enabled === false);
let w = await week(WEEK);
if (!w?.menuId) { const r = await KD.form('/Menu/CreateWeek', { WeekStart: WEEK, Mode: 'SUGGEST' }); check('KD lập tuần', 200, r.responseCode + ' ' + msg(r), ok(r)); w = await week(WEEK); }
if (w.weekState !== 'PUBLISHED') {
  const slip = await KD.get('/Order/ExportWeekSlip', { weekStart: WEEK, customerId: CUSTOMER });
  check('Thực đơn chưa công bố – tải phiếu không bị chặn (như cũ)', 'không có thông báo Kế hoạch tuần', (slip.responseCode ?? 'tệp') + ' ' + msg(slip), !/Tổng giám đốc duyệt công bố/.test(msg(slip)));
  const send = await KD.json('/Order/SendWeek', { weekStart: WEEK, customerId: CUSTOMER, listDeliveryLocationId: [LOC] });
  check('Thực đơn chưa công bố – gửi khách như cũ', 'không có thông báo Kế hoạch tuần', send.responseCode + ' ' + msg(send), !/Tổng giám đốc duyệt công bố/.test(msg(send)));
}
if (w.weekState === 'DRAFT') {
  let s = await KD.form('/Menu/SubmitWeek', { Id: w.menuId });
  if (!ok(s)) s = await KD.form('/Menu/SubmitWeek', { Id: w.menuId, Seen: true, Note: '[UAT KHT-7] tắt công tắc' });
  check('KD gửi duyệt thực đơn', 200, s.responseCode + ' ' + msg(s), ok(s));
  w = await week(WEEK);
}
if (w.weekState === 'SUBMITTED') {
  check('Duyệt thực đơn 1 cấp (như cũ)', '≤ 1', w.approvalStepCount ?? 'không có yêu cầu 2 cấp', !(w.approvalStepCount > 1));
  const a = await COO.form('/Menu/ApprovePublish', { Id: w.menuId, Seen: true, Note: '[UAT KHT-7] tắt công tắc' });
  check('COO duyệt là công bố (như cũ)', 200, a.responseCode + ' ' + msg(a), ok(a));
  w = await week(WEEK);
}
check('Thực đơn', 'PUBLISHED', w.weekState, w.weekState === 'PUBLISHED');
const sub = await KD.form('/WeekPlan/Submit', { WeekStart: WEEK, WarningsSeen: true });
check('Trình Kế hoạch tuần khi tắt → báo chưa bật', 'chưa bật', sub.responseCode + ' ' + msg(sub), !ok(sub) && /chưa được bật/i.test(msg(sub)));
const o = (await KD.get('/Order/GetWeek', { customerId: CUSTOMER, deliveryLocationId: (await KD.get('/Order/GetWeekOverview', { weekStart: WEEK_A })).data.listCustomer.find(c => c.customerId === CUSTOMER).listPoint[0].deliveryLocationId, weekStart: WEEK_A })).data;
const tr = (o.listRow || []).find(r => r.mealType === 'TRUA');
const save = await KD.json('/Order/SaveWeek', { customerId: CUSTOMER, deliveryLocationId: o.deliveryLocationId || (await KD.get('/Order/GetWeekOverview', { weekStart: WEEK_A })).data.listCustomer.find(c => c.customerId === CUSTOMER).listPoint[0].deliveryLocationId, weekStart: WEEK_A, listCell: [{ mealDate: WEEK_A, contractMealId: tr.contractMealId, quantity: Number(tr.listCell[0].quantity || 0) }] });
check('Tuần đã lập lúc bật – KD sửa suất không bị khóa', 200, save.responseCode + ' ' + msg(save), ok(save));
const m = await KD.get('/Menu/GetWeekMargin', { WeekStart: WEEK_A });
check('Giá vốn & biên: KD thấy tiền như cũ (che tiền chỉ khi bật)', 'không ẩn', m.data?.moneyHidden ? 'ẩn' : 'không ẩn', ok(m) && !m.data?.moneyHidden);

const bad = rows.filter(r => r[3] !== 'ĐẠT').length;
console.log(`== KHT-7 tắt công tắc: ${rows.length - bad}/${rows.length} đạt`);
if (bad) process.exitCode = 1;

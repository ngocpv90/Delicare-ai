// KHT-FINAL mục 9: dựng đủ dữ liệu cho kho-day.mjs và kd-day.mjs trên DB THỬ, đúng vai, chỉ qua API (nền: week-full.seed.sql).
// Vì sao cần: hai kịch bản dùng đơn, đơn mua, phiếu ca của HÔM NAY và NGÀY MAI; DB dev thường không có nên trước đây bị dừng giữa chừng.
// Thứ tự (W = Thứ 2 tuần này; mỗi bước chạy lại API với BusinessRules__TestClockNow):
//   1. week-full.mjs --phase plan --week W     (đồng hồ: Thứ 3 tuần trước 09:00) → thực đơn, suất cả tuần của khách uat.sal-sales
//   2. day-prep.mjs --yes --step buy           (đồng hồ: hôm qua 08:00) → đơn mua giao hôm nay; --base = đặt cả thịt, gạo khi tuần chưa mua ngày đó
//   3. day-prep.mjs --yes --step lock          (đồng hồ: hôm qua 20:30) → khóa đơn hôm nay, có kế hoạch, mẻ, phiếu xuất ca
//   4. kho-day.mjs --yes                       (giờ thật, Prep FULL, KitchenStore + Leftover bật), rồi kd-day.mjs --yes (tự chạy API riêng)
// Chỉ dùng được khi hôm nay là Thứ 2 → Thứ 5 (tuần thử đăng ký suất Thứ 2 → Thứ 6).
import { APPLY, guard, token, client, ok, need, today, list } from './lib.mjs';

const arg = (k, d) => { const i = process.argv.indexOf('--' + k); return i > 0 ? process.argv[i + 1] : d; };
const T = today(), STEP = arg('step', 'buy');
const KG = 'f2921aa3-a1d8-4bf5-9c64-ed3bf1b4d696', id = (k, n) => `a0000099-0000-0000-0000-0000000000${k}${n}`;
await guard();
if (!APPLY) { console.log(`Chỉ thử – bước ${STEP}, ngày ${T}. Thêm --yes để chạy thật trên DB thử.`); process.exit(0); }
const PASS = need('UAT_PASSWORD');
const as = async u => { const t = await token(u, PASS); if (!t) throw new Error('Không đăng nhập được ' + u); return client(t); };
let bad = 0;
const must = (what, r) => { const p = ok(r); if (!p) bad++; console.log(`${p ? '✓' : '✗'} ${what}: ${r?.responseCode ?? r?.status} ${String(r?.responseMessage || r?.title || '').slice(0, 220)}`); return r; };
const SAL = await as('uat.sal-head'), CEO = await as('uat.ceo');

if (STEP === 'buy') {
  // Suất hôm nay 190: thịt 38 kg, gạo 15,2 kg (số tính tay như week-full); mua dư một ít cho phần dư của kho-day. Bầu ta 30 kg = hàng cần sơ chế, NCC khác.
  const prepIng = need('PREP_INGREDIENT'), prepSup = need('PREP_SUPPLIER');
  // Tuần đã mua bằng week-full --phase buy: NCC thịt / gạo đã có đơn giao hôm nay → chỉ thêm hàng cần sơ chế của NCC kia.
  // --base: vẫn đặt thịt / gạo (ngày mà tuần chưa mua).
  const due = !process.argv.includes('--base') && ((await SAL.get('/PurchaseOrder/GetDueBySupplier', { date: T })).data?.listSupplier || []).some(c => String(c.supplierId).toLowerCase() === id('a', 1) && !c.receivedFull);
  const line = (ingredientId, quantity, supplierId) => ({ ingredientId, requiredDate: T, quantity, unitId: KG, supplierId });
  const r = must('Lập phiếu mua giao hôm nay, 2 nhà cung cấp', await SAL.json('/PurchaseRequest/CreateSlip', { note: '[UAT] KHT-FINAL dữ liệu kho-day', source: 'WEEK', listMerge: [], listLine: [...(due ? [] : [line(id('c', 1), 40, id('a', 1)), line(id('c', 2), 20, id('a', 1))]), line(prepIng, 30, prepSup)] }));
  const sid = r.data?.slip?.id;
  if (!sid) process.exit(1); // không có phiếu thì dừng, tránh ghi gửi nhầm đơn mua khác
  must('Tổng giám đốc duyệt phiếu mua', await CEO.json('/PurchaseRequest/DecideSlip', { id: sid, approve: true, listGroupKey: [] }));
  const pos = list(await SAL.get('/PurchaseOrder/GetAll', { PurchaseRequestId: sid, Page: 1, PageSize: 10 }));
  console.log('  đơn mua:', pos.map(p => `${p.purchaseOrderNumber} (${p.supplierName || ''})`).join(', '));
  const want = due ? 1 : 2;
  if (pos.length !== want) { console.log(`✗ phải có ${want} đơn mua mới`); process.exit(1); }
  must('Gửi nhà cung cấp', await SAL.json('/PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: pos.map(p => p.id), channel: 'ZALO', note: '[UAT]' }));
}
if (STEP === 'lock') {
  must('Khóa đơn hôm nay', await SAL.form('/Order/LockByMealDate', { MealDate: T }));
  const KH = await as('uat.ops-kit-head');
  const b = list(await KH.get('/ProductionBatch/GetAll', { ProductionDate: T, Page: 1, PageSize: 50 }));
  if (!b.length) { bad++; console.log('✗ chưa có mẻ nào cho hôm nay'); } else console.log(`✓ ${b.length} mẻ hôm nay: ${b.map(x => `${x.dishName} ${x.plannedQuantity}`).join(', ')}`);
}
process.exitCode = bad ? 1 : 0;

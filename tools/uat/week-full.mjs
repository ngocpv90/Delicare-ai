// KHT-FINAL mục 10: TRỌN MỘT TUẦN, đúng vai, số tính tay – mọi thay đổi qua API (dữ liệu nền: tools/uat/week-full.seed.sql).
//   lập thực đơn → COO → Tổng giám đốc duyệt → đăng ký suất → đổi menu → tăng định lượng → duyệt kế hoạch → mua → nấu → chia suất → giao → đối soát.
// Bốn chặng, mỗi chặng API chạy với một đồng hồ (BusinessRules__TestClockNow), chỉ trên DB thử:
//   --phase plan  : Thứ 3 tuần trước, 09:00     --phase buy  : Thứ 2 của tuần, 08:00
//   --phase lock  : Thứ 3 của tuần, 20:30        --phase day  : Thứ 4 của tuần, 05:00 (nấu, chia, giao, đối soát)
// Dùng: UAT_API=… UAT_PASSWORD=… node tools/uat/week-full.mjs --yes --phase plan [--week 2027-08-23]
// Số tính tay (Trưa Thứ 4): Nhà ăn A 100 suất · Xưởng 2 50 suất (thịt 120 → 180 g) · Xưởng 3 40 suất (đổi sang Menu phụ 1 – gà).
import { APPLY, guard, token, client, ok, need, API } from './lib.mjs';

const arg = (k, d) => { const i = process.argv.indexOf('--' + k); return i > 0 ? process.argv[i + 1] : d; };
const W = arg('week', '2027-08-23'), PHASE = arg('phase', 'plan');
const add = (d, n) => new Date(Date.parse(d + 'T00:00:00Z') + n * 864e5).toISOString().slice(0, 10);
const D = add(W, 2);
const CUS = 'c9d9a015-2548-42ac-b84c-08df5cd899cf';
const A = '8c86a9fa-fb87-405a-eb97-08df5cd899e3', X2 = '6945cc9a-f29b-433c-f89b-08df63203840', X3 = '4b09eb8d-a4fb-452a-f89c-08df63203840';
const id = (k, n) => `a0000099-0000-0000-0000-0000000000${k}${n}`;
const THIT = id('d', 1), COM = id('d', 2), GA = id('d', 3), I_THIT = id('c', 1), I_GAO = id('c', 2), I_GA = id('c', 3);
const PRICE = { [I_THIT]: 150000, [I_GAO]: 20000, [I_GA]: 100000 };
const NAME = { [I_THIT]: 'thịt', [I_GAO]: 'gạo', [I_GA]: 'gà' };
const OPT2 = '00000002-0000-0000-0000-000000000000';
// ---- Số tính tay, viết thẳng từ quy tắc (không gọi mã ứng dụng)
const RAW = { thit: g => g / 0.75 / 0.8 / 1000, ga: g => g / 0.8 / 1000, gao: g => g / 2.5 / 1000 };
const HAND = {
  day: { [I_THIT]: 100 * RAW.thit(120) + 50 * RAW.thit(180), [I_GA]: 40 * RAW.ga(100), [I_GAO]: 190 * RAW.gao(200) }, // 35 · 5 · 15,2 kg
  other: { [I_THIT]: 190 * RAW.thit(120), [I_GAO]: 190 * RAW.gao(200) }, // 38 · 15,2 kg
};
const rows = [];
const r2 = v => Math.round(Number(v || 0) * 100) / 100;
const msg = r => String(r?.responseMessage || r?.message || r?.title || '').slice(0, 220);
const check = (role, what, expect, actual, pass) => { rows.push(pass); console.log(`${pass ? '✓' : '✗'} [${role}] ${what}: ${actual}${pass ? '' : '  (mong đợi: ' + expect + ')'}`); return pass; };
const must = (role, what, r) => check(role, what, 200, `${r?.responseCode ?? r?.status} ${msg(r)}`, ok(r));
const deny = (role, what, r) => check(role, what + ' → chặn', 'bị chặn (400 / 403)', `${r?.responseCode ?? r?.status} ${msg(r)}`, [400, 403].includes(Number(r?.responseCode ?? r?.status)));
const eq = (role, what, hand, got) => check(role, what, r2(hand), `${r2(got)} (tính tay ${r2(hand)})`, Math.abs(r2(hand) - r2(got)) < 0.011);

await guard();
if (!APPLY) { console.log('Chỉ thử – thêm --yes để chạy thật trên DB thử.'); process.exit(0); }
const PASS = need('UAT_PASSWORD'), C = {};
const as = async u => { if (C[u]) return C[u]; const t = await token(u, PASS); if (!t) throw new Error('Không đăng nhập được ' + u); return C[u] = Object.assign(client(t), { tok: t }); };
const KD = await as('uat.sal-sales'), COO = await as('uat.coo'), CEO = await as('uat.ceo'), KIT = await as('uat.ops-kit'), KH = await as('uat.ops-kit-head'), WH = await as('uat.ops-wh');
const week = async c => (await c.get('/Menu/GetWeek', { WeekStart: W })).data;
const plan = async c => (await c.get('/WeekPlan/GetDetail', { WeekStart: W })).data;
const point = async loc => (await KD.get('/Order/GetWeek', { CustomerId: CUS, DeliveryLocationId: loc, WeekStart: W })).data;
const trua = x => (x.listRow || []).filter(r => r.mealType === 'TRUA');
const total = async loc => trua(await point(loc)).reduce((s, r) => s + r.listCell.reduce((a, c) => a + Number(c.quantity || 0), 0), 0);

if (PHASE === 'plan') {
  // 0. Bếp tính giá thành chuẩn (thịt kho 30.000 đ · cơm 1.600 đ · gà 12.500 đ mỗi suất)
  must('Bếp', 'Tính giá thành chuẩn', await KH.form('/StandardCost/Recalculate', { ListDishId: [THIT, COM, GA].join(','), EffectiveFrom: W }));
  // 1. Lập thực đơn
  let w = await week(KD);
  if (!w?.menuId) { must('KD', 'Lập thực đơn tuần ' + W, await KD.form('/Menu/CreateWeek', { WeekStart: W, Mode: 'DISH' })); w = await week(KD); }
  for (let day = 1; day <= 5; day++) for (const [o, slot, dish] of [[1, 1, THIT], [1, 6, COM], [2, 1, GA]]) {
    const r = await KD.json('/Menu/SaveCell', { menuId: w.menuId, mealType: 'TRUA', optionNo: o, day, slot, dishId: dish });
    if (!ok(r)) check('KD', `Đặt món T${day + 1}`, 200, msg(r), false);
  }
  deny('Bếp', 'Bếp sửa thực đơn của Kinh doanh', await KIT.json('/Menu/SaveCell', { menuId: w.menuId, mealType: 'TRUA', optionNo: 1, day: 1, slot: 1, dishId: GA }));
  let s = await KD.form('/Menu/SubmitWeek', { Id: w.menuId });
  if (!ok(s)) s = await KD.form('/Menu/SubmitWeek', { Id: w.menuId, Seen: true, Note: '[UAT] trọn tuần' });
  must('KD', 'Gửi duyệt thực đơn', s);
  deny('KD', 'Gửi duyệt thực đơn lần hai', await KD.form('/Menu/SubmitWeek', { Id: w.menuId, Seen: true, Note: '[UAT] gửi trùng' }));
  const ap = (c, n) => c.form('/Menu/ApprovePublish', { Id: w.menuId, Seen: true, Note: n });
  deny('TGĐ', 'Duyệt thực đơn trước COO', await ap(CEO, '[UAT] sớm'));
  must('COO', 'Duyệt thực đơn', await ap(COO, '[UAT] COO'));
  must('TGĐ', 'Duyệt, công bố thực đơn', await ap(CEO, '[UAT] TGĐ'));
  w = await week(KD); check('KD', 'Trạng thái thực đơn', 'PUBLISHED', w.weekState, w.weekState === 'PUBLISHED');
  // 2. Đăng ký suất
  for (const [loc, q] of [[A, 100], [X2, 50], [X3, 40]]) {
    const row = trua(await point(loc)).find(r => r.isDefault);
    must('KD', `Đăng ký ${q} suất × 5 ngày`, await KD.json('/Order/SaveWeek', { customerId: CUS, deliveryLocationId: loc, weekStart: W, listCell: [0, 1, 2, 3, 4].map(i => ({ mealDate: add(W, i), contractMealId: row.contractMealId, menuOptionNo: row.menuOptionNo, quantity: q })) }));
  }
  must('KD', 'Xác nhận thay khách', await KD.json('/Order/ConfirmWeekPoints', { weekStart: W, listDeliveryLocationId: [A, X2, X3], channel: 'PHONE', fillSuggestion: false }));
  eq('KD', 'Tổng suất tuần (190 × 5)', 950, await total(A) + await total(X2) + await total(X3));
  // 3. Đổi menu Xưởng 3 Thứ 4 sang Menu phụ 1
  const ch = { customerId: CUS, weekStart: W, mealType: 'TRUA', mode: 'ALL', listDay: [{ mealDate: D, setId: OPT2 }], listLocationId: [X3], overwrite: false, reason: '[UAT] khách đề nghị món gà' };
  const pv = await KD.json('/Order/PreviewChangeMenu', ch); console.log('  xem trước đổi menu:', pv.data?.changeCount, 'ô ·', pv.data?.needApprovalCount, 'ô cần duyệt');
  const ac = await KD.json('/Order/ApplyChangeMenu', ch); must('KD', 'Đổi menu Xưởng 3 Thứ 4 → Menu phụ 1', ac);
  // 4. Tăng định lượng Xưởng 2 Thứ 4: thịt 120 → 180 g
  const pr = { customerId: CUS, requestType: 'PORTION', reason: '[UAT] khách yêu cầu thêm thịt', listItem: [{ deliveryLocationId: X2, mealDate: D, mealType: 'TRUA', dishId: THIT, requestedSize: 180 }] };
  must('KD', 'Xem trước tăng định lượng', await KD.json('/MealSpecialRequest/Preview', pr));
  must('KD', 'Gửi yêu cầu tăng định lượng 120 → 180 g', await KD.json('/MealSpecialRequest/Submit', pr));
  const wait = ((await CEO.get('/MealSpecialRequest/GetList', { WeekStart: W, CustomerId: CUS })).listData || []).filter(x => x.status === 'PENDING'), ids = wait.flatMap(x => x.listRequestId);
  const extraOf = t => wait.flatMap(x => x.listLine || []).filter(l => l.requestType === t).reduce((a, l) => a + Number(l.extraCost || 0), 0);
  eq('TGĐ', 'Thẻ duyệt, tăng định lượng (50 × 100 g sống × 150.000)', 750000, extraOf('PORTION'));
  eq('TGĐ', 'Thẻ duyệt, đổi menu (40 × (gà 12.500 − thịt 30.000))', 40 * (12500 - 30000), extraOf('MENU'));
  eq('TGĐ', 'Thẻ duyệt: tổng chi phí thêm', 750000 - 700000, wait.reduce((a, x) => a + x.extraCost, 0));
  if (wait.length) {
    deny('Bếp', 'Bếp duyệt yêu cầu đặc biệt', await KIT.json('/MealSpecialRequest/Decide', { listId: ids, approve: true }));
    must('TGĐ', `Duyệt ${ids.length} yêu cầu đặc biệt`, await CEO.json('/MealSpecialRequest/Decide', { listId: ids, approve: true, note: '[UAT] đồng ý' }));
  } else check('TGĐ', 'Có yêu cầu chờ duyệt', '≥ 1', 0, false);
  eq('KD', 'Tổng suất không đổi sau đổi menu, tăng định lượng', 950, await total(A) + await total(X2) + await total(X3));
  // 5. Duyệt kế hoạch tuần
  must('KD', 'Trình kế hoạch tuần', await KD.form('/WeekPlan/Submit', { WeekStart: W, WarningsSeen: true, Note: '[UAT] trình' }));
  const de = c => c.form('/WeekPlan/Decide', { WeekStart: W, Approve: true, ChangesSeen: true, WarningsSeen: true, Note: '[UAT] duyệt' });
  deny('TGĐ', 'Duyệt kế hoạch trước COO', await de(CEO));
  must('COO', 'Duyệt kế hoạch tuần', await de(COO)); must('TGĐ', 'Duyệt kế hoạch tuần', await de(CEO));
  const d = await plan(CEO); check('TGĐ', 'Trạng thái kế hoạch', 'PLAN_OK', d.item.state, d.item.state === 'PLAN_OK');
  eq('TGĐ', 'Kế hoạch tuần: tổng suất', 950, d.item.portions);
  const m = (await CEO.get('/Menu/GetWeekMargin', { WeekStart: W })).data;
  eq('TGĐ', 'Doanh thu tuần (950 × 35.000)', 950 * 35000, m.revenue);
  const cost = Object.entries(HAND.day).reduce((s, [k, v]) => s + v * PRICE[k], 0) + 4 * Object.entries(HAND.other).reduce((s, [k, v]) => s + v * PRICE[k], 0);
  eq('TGĐ', 'Tiền nguyên liệu cả tuần', cost, m.cost ?? m.totalCost ?? m.listByCustomer.reduce((s, x) => s + x.cost, 0));
}

// ---- Mua hàng
const THIT_NL = Object.keys(HAND.day).find(k => /thịt/i.test(NAME[k]));
const SAL = await as('uat.sal-head'), SCM = await as('uat.ops-scm-head'), QA = await as('uat.qa');
if (PHASE === 'buy') {
  // DHN-1 (D-233 d): gõ số ở Đơn hàng theo ngày – 100 → 80 → 100; mọi bước sau (mua, nấu, chia, giao, đối soát) chạy trên số do lệnh này ghi.
  const cell = async () => { const g = (await KD.get('/Order/GetDay', { MealDate: D })).data, r = g.listCustomer.flatMap(c => c.listRow).find(x => String(x.deliveryLocationId).toLowerCase() === A.toLowerCase()); return { g, m: r.listMeal.find(x => x.mealType === 'TRUA') }; };
  const meat = async () => { const g = (await SCM.get('/PurchasePlan/GetBoard', { From: W, Days: 5 })).data, c = (g.listRow || []).find(x => x.ingredientId === THIT_NL)?.listCell.find(c => String(c.date || c.day).slice(0, 10) === D); return c ? c.required : 0; };
  let c0 = await cell(); const type = (c, from, to) => c.json('/Order/SaveDayMeal', { deliveryLocationId: A, mealDate: D, contractMealId: c0.m.contractMealId, quantity: to, oldQuantity: from }), dayTotal = c0.g.totalQuantity;
  deny('Bếp', 'Bếp gõ số ở Đơn hàng theo ngày', await KIT.json('/Order/SaveDayMeal', { deliveryLocationId: A, mealDate: D, contractMealId: c0.m.contractMealId, quantity: 80, oldQuantity: 100 }));
  const t1 = await type(KD, 100, 80); must('KD', 'Gõ số Thứ 4 điểm A: 100 → 80', t1); c0 = await cell();
  eq('KD', 'Màn Ngày sau khi gõ 80', dayTotal - 20, c0.g.totalQuantity); eq('KD', 'Tổng tuần sau khi gõ 80', 930, await total(A) + await total(X2) + await total(X3));
  eq('Mua hàng', 'Thịt cần mua Thứ 4 giảm 20 suất × 0,2 kg', r2(HAND.day[THIT_NL] - 4), await meat());
  const t2 = await type(KD, 80, 100); must('KD', 'Gõ lại 80 → 100', t2); eq('KD', 'Màn Ngày về số cũ', dayTotal, (await cell()).g.totalQuantity);
  const b = (await SCM.get('/PurchasePlan/GetBoard', { From: W, Days: 5 })).data;
  const reqOf = (ing, day) => { const c = (b.listRow || []).find(x => x.ingredientId === ing)?.listCell.find(c => String(c.date || c.day).slice(0, 10) === day); return c ? c.required : 0; };
  for (const [ing, v] of Object.entries(HAND.day)) eq('Mua hàng', `Cần mua ${NAME[ing]} Thứ 4 (kg)`, v, reqOf(ing, D));
  for (const [ing, v] of Object.entries(HAND.other)) eq('Mua hàng', `Cần mua ${NAME[ing]} Thứ 3 (kg)`, v, reqOf(ing, add(W, 1)));
  const body = { note: '[UAT] trọn tuần', source: 'WEEK', listMerge: [], listLine: Object.keys(HAND.day).map(ing => ({ ingredientId: ing, requiredDate: D, quantity: r2(HAND.day[ing]), unitId: 'f2921aa3-a1d8-4bf5-9c64-ed3bf1b4d696', supplierId: id('a', 1) })) };
  deny('Bếp', 'Bếp lập phiếu mua', await KIT.json('/PurchaseRequest/CreateSlip', body));
  const sl = await SAL.json('/PurchaseRequest/CreateSlip', body); must('Trưởng KD', 'Lập phiếu mua Thứ 4', sl);
  const dec = { id: sl.data?.slip?.id, approve: true, listGroupKey: [] };
  deny('COO', 'COO duyệt phiếu mua', await COO.json('/PurchaseRequest/DecideSlip', dec));
  must('TGĐ', 'Duyệt phiếu mua', await CEO.json('/PurchaseRequest/DecideSlip', dec));
  const po = ((await SAL.get('/PurchaseOrder/GetAll', { PurchaseRequestId: dec.id, Page: 1, PageSize: 5 })).listData || [])[0];
  const pd = (await SAL.get('/PurchaseOrder/GetDetail', { id: po?.id })).data;
  eq('Trưởng KD', 'Tiền đơn mua (35 × 150.000 + 5 × 100.000 + 15,2 × 20.000)', Object.entries(HAND.day).reduce((a, [k, v]) => a + v * PRICE[k], 0), (pd?.listLine || []).reduce((a, l) => a + Number(l.quantity ?? l.orderedQuantity) * Number(l.unitPrice), 0));
  must('Trưởng KD', 'Gửi nhà cung cấp', await SAL.json('/PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: [po?.id], channel: 'ZALO', note: '[UAT]' }));
}

// ---- Quá hạn 20:00 hôm trước, khóa đơn
if (PHASE === 'lock') {
  const row = trua(await point(A)).find(r => r.isDefault);
  const lateQty = await KD.json('/Order/SaveWeek', { customerId: CUS, deliveryLocationId: A, weekStart: W, listCell: [{ mealDate: D, contractMealId: row.contractMealId, menuOptionNo: row.menuOptionNo, quantity: 120 }] });
  eq('KD', 'Sửa suất Thứ 4 sau 20:00 Thứ 3 → bỏ qua, số giữ nguyên', 500, await total(A)); console.log('  báo:', JSON.stringify((lateQty.data?.listDay || []).map(x => x.message)).slice(0, 200));
  const late = await KD.json('/MealSpecialRequest/Submit', { customerId: CUS, requestType: 'PORTION', reason: '[UAT] xin trễ', listItem: [{ deliveryLocationId: A, mealDate: D, mealType: 'TRUA', dishId: THIT, requestedSize: 150 }] });
  deny('KD', 'Xin tăng định lượng Thứ 4 sau 20:00 Thứ 3', late);
  deny('KD', 'Đổi menu Thứ 4 sau 20:00 Thứ 3', await KD.json('/Order/ApplyChangeMenu', { customerId: CUS, weekStart: W, mealType: 'TRUA', mode: 'ALL', listDay: [{ mealDate: D, setId: OPT2 }], listLocationId: [A], overwrite: false, reason: '[UAT] trễ' }));
  must('Trưởng KD', 'Khóa đơn Thứ 4', await SAL.form('/Order/LockByMealDate', { MealDate: D }));
  eq('KD', 'Tổng suất sau khi thử sửa trễ', 950, await total(A) + await total(X2) + await total(X3));
}

// ---- Nhận hàng → nấu → chia suất → giao → đối soát (Thứ 4)
if (PHASE === 'day') {
  const LOG = await as('uat.ops-log'), FIN = await as('uat.fin-acc');
  const list = r => r.listData || r.data?.listData || (Array.isArray(r.data) ? r.data : []);
  // Nhận hàng + QA
  const wh0 = (await WH.get('/WarehouseToday/GetToday')).data.warehouseId, sup = id('a', 1);
  const bd = (await WH.get('/PurchaseOrder/GetReceivingBundle', { supplierId: sup, date: D })).data;
  const open = (bd?.listLine || []).filter(l => Number(l.remaining) > 0);
  if (open.length) {
    const g = await WH.json('/GoodsReceipt/CreateMany', { warehouseId: wh0, receiptDate: D + 'T05:00:00', vehicleTemperatureC: 3, supplierId: sup, listLine: open.map(l => ({ ingredientId: l.ingredientId, listPurchaseOrderLineId: l.listPart.map(x => x.purchaseOrderLineId), receivedQuantity: l.remaining, supplierLotNumber: 'UAT-WF', temperatureC: l.tempAcceptMax != null ? l.tempAcceptMax - 1 : null, expiryDate: add(D, 30) })) });
    must('Kho', 'Nhận đủ hàng theo đơn mua', g);
    const gr = g.data?.listReceipt?.[0];
    must('QA', 'Kết luận lô hàng', await QA.json('/QcInspection/Conclude', { id: gr?.qcInspectionId, listLine: (gr?.listLine || []).map(l => ({ goodsReceiptLineId: l.id, result: 'PASS', temperature: l.temperatureC ?? null, appearance: 'Đạt', packaging: 'Đạt' })) }));
  }
  // Nấu
  const batches = list(await KH.get('/ProductionBatch/GetAll', { ProductionDate: D, Page: 1, PageSize: 50 })).filter(x => [THIT, COM, GA].includes(x.dishId) && String(x.batchNumber).startsWith('ME-' + D.slice(2).replace(/-/g, '')));
  const PORT = { [THIT]: 150, [GA]: 40, [COM]: 190 }, ING = { [THIT]: I_THIT, [GA]: I_GA, [COM]: I_GAO }, DN = { [THIT]: 'thịt kho', [GA]: 'gà rán', [COM]: 'cơm' };
  check('Bếp trưởng', 'Số mẻ của ngày', 3, batches.length, batches.length === 3);
  // Xuất kho theo ca: phiếu nháp máy lập → quét tem hàng tươi → ghi sổ cả ca
  must('Kho', 'Mở Xuất cho bếp (đồng bộ phiếu ca)', await WH.form('/MaterialIssue/SyncShiftIssues', { Date: D }));
  const ko = async () => (await WH.get('/WarehouseToday/GetKitchenOut', { date: D })).data;
  let out = await ko(); const mine = () => out.listBatch.filter(x => batches.some(b => b.id === x.productionBatchId)).flatMap(x => x.listLine);
  for (const [ing, v] of Object.entries(HAND.day)) eq('Kho', `Phiếu xuất ca: ${NAME[ing]} (kg)`, v, mine().filter(l => l.ingredientId === ing).reduce((a, l) => a + Number(l.issueQuantity || 0), 0));
  const docs = [...new Set(mine().map(l => l.materialIssueId).filter(Boolean))];
  for (const x of docs) { const dd = (await WH.get('/MaterialIssue/GetDetail', { id: x })).data; for (const l of dd.listLine.filter(l => l.fresh && !l.lotConfirmed)) {
    if (l === dd.listLine[0]) deny('Kho', 'Ghi sổ hàng tươi khi chưa quét tem lô', await WH.form('/MaterialIssue/Post', { Id: x }));
    must('Kho', `Quét tem lô ${l.lotNumber}`, await WH.form('/MaterialIssue/ScanLot', { Id: x, Code: l.lotNumber })); } }
  for (const x of docs) { const dd = (await WH.get('/MaterialIssue/GetDetail', { id: x })).data; if (dd.materialIssue.status === 'Draft') must('Kho', 'Ghi sổ phiếu ' + dd.materialIssue.issueNumber, await WH.form('/MaterialIssue/Post', { Id: x })); }
  for (const b of batches) {
    eq('Bếp trưởng', `Mẻ ${DN[b.dishId]}: số suất`, PORT[b.dishId], b.plannedQuantity);
    if (b.status !== 'Planned') continue;
    must('Bếp', 'Bắt đầu nấu ' + DN[b.dishId], await KIT.form('/ProductionBatch/Start', { Id: b.id }));
    deny('Bếp', 'Xong mẻ khi lõi 60 °C, không khắc phục', await KIT.json('/ProductionBatch/Complete', { id: b.id, coreTemperatureC: 60, producedQuantity: b.plannedQuantity, retainSample: true }));
    must('Bếp', 'Xong mẻ ' + DN[b.dishId] + ' (82 °C, lưu mẫu)', await KIT.json('/ProductionBatch/Complete', { id: b.id, coreTemperatureC: 82, producedQuantity: b.plannedQuantity, retainSample: true, note: '[UAT]' }));
  }
  // Chia suất
  let pb = (await KIT.get('/PackingOrder/GetBoard', { date: D })).data;
  const orders = { A: 'Nhà ăn A', X2: 'Xưởng 2', X3: 'Xưởng 3' }; for (const k of Object.keys(orders)) orders[k] = pb.listRow.find(r => /Luồng 4/.test(r.customerName) && r.locationName.includes(orders[k]))?.orderId;
  const cell = (k, dish) => pb.listRow.find(r => r.orderId === orders[k])?.listCell.find(c => c.dishId === dish);
  for (const [k, dish, q] of [['A', THIT, 100], ['A', COM, 100], ['X2', THIT, 50], ['X2', COM, 50], ['X3', GA, 40], ['X3', COM, 40]]) eq('Bếp', `Phiếu chia ${k} – ${DN[dish]} (suất)`, q, cell(k, dish)?.quantity);
  check('Bếp', 'Phiếu chia Xưởng 2 ghi rõ 180 g', '180', cell('X2', THIT)?.sizeText, /180/.test(cell('X2', THIT)?.sizeText || ''));
  check('Bếp', 'Xưởng 3 không còn thịt kho', 'không có / 0', cell('X3', THIT)?.quantity ?? 'không có', !Number(cell('X3', THIT)?.quantity || 0));
  const shiftId = pb.shiftId;
  must('Bếp', 'Ghi đã chia đủ cả ngày', await KIT.json('/PackingOrder/RecordResultMany', { date: D, shiftId, listCell: Object.keys(orders).flatMap(k => pb.listRow.find(r => r.orderId === orders[k]).listCell.filter(c => Number(c.quantity) > 0).map(c => ({ orderId: orders[k], dishId: c.dishId, damaged: 0 }))) }));
  pb = (await KIT.get('/PackingOrder/GetBoard', { date: D })).data;
  check('Bếp', 'Cả 3 điểm đã chia đủ', 3, pb.pointsComplete, Object.values(orders).every(o => pb.listRow.find(r => r.orderId === o)?.complete));
  // Giao
  const track = async () => ((await LOG.get('/DeliveryRoute/GetTrackBoard', { date: D })).data?.listRoute || []).find(r => r.listStop.some(x => /Luồng 4/.test(x.customerName)));
  let rt = await track(); // chuyến máy xếp sẵn khi khóa đơn
  if (!rt) { const veh = list(await LOG.get('/Vehicle/GetAllData')).find(v => v.status !== 'Inactive'); must('Điều phối', 'Lập chuyến 3 điểm', await LOG.json('/DeliveryRoute/Create', { deliveryDate: D, vehicleId: veh?.id, description: '[UAT] trọn tuần', listOrderId: Object.values(orders) })); rt = await track(); }
  const rid = rt.id;
  check('Điều phối', 'Chuyến có 3 điểm', 3, `${rt.routeNo}: ${rt.listStop.length} điểm`, rt.listStop.length === 3);
  deny('Điều phối', 'Xuất bến khi chưa xếp hàng', await LOG.form('/DeliveryRoute/Dispatch', { Id: rid, TemperatureC: 65 }));
  must('Điều phối', 'Xếp hàng lên xe', await LOG.json('/DeliveryRoute/Load', { id: rid, note: '[UAT]' }));
  must('Điều phối', 'Đếm, nhận 190 suất', await LOG.json('/DeliveryRoute/Pick', { id: rid, totalQuantity: 190 }));
  must('Điều phối', 'Xuất bến 65 °C', await LOG.form('/DeliveryRoute/Dispatch', { Id: rid, TemperatureC: 65, DeviceCode: '[DEMO]-NK' }));
  for (const st of rt.listStop) {
    const k = /Xưởng 2/.test(st.locationName) ? 'X2' : /Xưởng 3/.test(st.locationName) ? 'X3' : 'A', q = { A: 100, X2: 50, X3: 40 }[k], got = k === 'X2' ? 48 : q;
    eq('Điều phối', `Điểm ${k}: số suất trên chuyến`, q, st.plannedMeals);
    must('Điều phối', `Đến điểm ${k}`, await LOG.form('/DeliveryStop/Arrive', { Id: st.stopId }));
    const base = { Id: st.stopId, TemperatureC: 63, DeliveredQuantity: q, AcceptedQuantity: got, ReceiverName: '[UAT] Chị Lan', ...(got < q ? { RejectReasonCode: 'PACKAGING', Remark: '[UAT] 2 suất móp hộp' } : {}) };
    if (k === 'A') deny('Điều phối', 'Giao suất thiếu ảnh biên bản', await LOG.form('/DeliveryStop/Deliver', base));
    const fd = new FormData(); fd.append('Resource', 'DeliveryOrder'); fd.append('RecordId', st.deliveryOrderId); fd.append('File', new Blob([Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64')], { type: 'image/png' }), 'bb.png');
    const up = await (await fetch(API + '/DocumentFile/Upload', { method: 'POST', headers: { Authorization: 'Bearer ' + LOG.tok }, body: fd })).json();
    if (!ok(up)) check('Điều phối', 'Tải ảnh biên bản', 200, JSON.stringify(up).slice(0, 200), false);
    must('Điều phối', `Giao điểm ${k}: khách nhận ${got}/${q}`, await LOG.form('/DeliveryStop/Deliver', { ...base, PhotoUrl: up.data?.fileUrl || up.data?.url || up.data?.id }));
  }
  // Đối soát
  const rb = async () => (await KD.get('/OrderReconciliation/GetBoard', { From: D, To: D, CustomerId: CUS })).data;
  let b = await rb();
  for (const [k, q, g] of [['A', 100, 100], ['X2', 50, 48], ['X3', 40, 40]]) { const r = b.listRow.find(x => x.orderId === orders[k]); check('KD', `Đối soát ${k}: đặt / giao / nhận`, `${q}/${q}/${g}`, `${r?.ordered}/${r?.delivered}/${r?.accepted}`, r?.ordered === q && r?.delivered === q && r?.accepted === g); }
  for (const [k, g] of [['A', 100], ['X2', 48], ['X3', 40]]) {
    const rec = await KD.form('/OrderReconciliation/Reconcile', { OrderId: orders[k], ServedQuantity: g, ReturnedQuantity: 0, WastedQuantity: 0, Remark: '[UAT]' }); must('KD', `Đối soát ${k}: khách xác nhận ${g} suất`, rec);
  }
  b = await rb();
  for (const k of Object.keys(orders)) { const r = b.listRow.find(x => x.orderId === orders[k]); if (k === 'A') deny('Bếp', 'Bếp chốt đối soát', await KIT.form('/OrderReconciliation/Close', { Id: r.reconciliationId })); must('KD', 'Chốt đối soát ' + k, await KD.form('/OrderReconciliation/Close', { Id: r.reconciliationId, Remark: '[UAT] chốt' })); if (k === 'A') deny('KD', 'Chốt đối soát lần hai', await KD.form('/OrderReconciliation/Close', { Id: r.reconciliationId })); }
  b = (await FIN.get('/OrderReconciliation/GetBoard', { From: D, To: D, CustomerId: CUS })).data;
  eq('Kế toán', 'Tiền đối soát Thứ 4 (188 × 35.000)', 188 * 35000, b?.closedAmount);
}
const bad = rows.filter(x => !x).length;
console.log(`== ${PHASE}: ${rows.length - bad}/${rows.length} đạt`); process.exitCode = bad ? 1 : 0;

// NAP-1.9 (a): một ngày chạy thật trên DB vừa nạp đủ 4 đợt bằng tệp mẫu [DEMO] (MasterImportBook) – chỉ dùng dữ liệu đã nạp, không tạo thêm danh mục.
// Suất → nhu cầu mua → phiếu mua (giá đã nạp) → nhận hàng → sơ chế (cả tồn đầu kỳ dạng thô) → nhập kho → xuất → nấu → đóng gói → giao → đối soát.
// Chạy: UAT_API=http://localhost:5201 DC_PASS=… node tools/uat/nap-day.mjs --yes [--day=2026-12-28]. Dừng ở bước lỗi đầu tiên.
import { guard, admin, list, APPLY, token, client, need } from './lib.mjs';
await guard();
if (!APPLY) { console.log('Thêm --yes để chạy thật.'); process.exit(0); }
const c = await admin();
// --roles: mỗi bước chạy bằng tài khoản uat.<vai trò> (tạo trước bằng setup-roles.mjs, mật khẩu UAT_PASSWORD) thay cho admin.
// Riêng tính nhu cầu nguyên liệu vẫn bằng admin: ngoài đời là việc tự động, không vai nào có quyền gọi.
const ROLES = process.argv.includes('--roles');
async function role(name) { if (!ROLES) return c; const t = await token('uat.' + name, need('UAT_PASSWORD')); if (!t) { console.error('Không đăng nhập được uat.' + name); process.exit(1); } return client(t); }
const sales = await role('sal-head'), staff = await role('sal-sales'), ceo = await role('ceo'), coo = await role('coo'), store = await role('ops-wh'), cook = await role('ops-kit'), dispatch = await role('ops-log'), driver = await role('ops-drv');
const DAY = (process.argv.find(a => a.startsWith('--day=')) || '--day=2026-12-28').slice(6), Q = 500;
let n = 0;
function check(what, pass, actual) { n++; console.log(`${pass ? '  ✓' : '  ✗'} ${n}. ${what} → ${actual}`); if (!pass) process.exit(1); }
async function go(what, call, show = () => 'xong') { const r = await call; check(what, Number(r.responseCode) === 200, Number(r.responseCode) === 200 ? show(r.data, r) : `${r.responseCode ?? r.status ?? ''} ${r.responseMessage || JSON.stringify(r).slice(0, 200)}`); return r.data; }
const near = (a, b) => Math.abs(Number(a) - b) < 0.01;
const find = async (ctl, text) => { const x = list(await c.get(`/${ctl}/GetAll`, { SearchText: text, Page: 1, PageSize: 50 })).find(i => i.code === text); if (!x) check(`Tìm ${ctl} ${text}`, false, 'không có'); return x; };

const cus = await find('Customer', 'KH001'), dish = await find('Dish', 'MON001'), wh = await find('Warehouse', 'KHO01'), raw = await find('Ingredient', 'MLOP5.4B'), sauce = await find('Ingredient', 'GV-01'), veh = await find('Vehicle', 'XE01');
const ncc = await find('Supplier', 'NCC001');

// 1. Thực đơn + đơn suất theo hợp đồng đã nạp
const dow = new Date(DAY + 'T00:00:00Z').getUTCDay() || 7, code = 'NAP' + Date.now().toString().slice(-6);
await go('Lập thực đơn ngày ' + DAY, staff.form('/Menu/Insert', { Code: code, Name: '[DEMO] Thực đơn ' + code, MenuType: 'COMMON', EffectiveFrom: DAY, EffectiveTo: DAY }));
const menu = list(await c.get('/Menu/GetAll', { SearchText: code, Page: 1, PageSize: 5 }))[0]; // mã do máy cấp, tìm theo tên
await go('Thêm món MON001 bữa trưa', staff.form('/MenuLine/Insert', { MenuId: menu.id, DishId: dish.id, MealType: 'TRUA', DayOfWeek: dow, SequenceNo: 1, SortOrder: 1 }));
await go('Duyệt thực đơn', coo.form('/Menu/Approve', { Id: menu.id }));
await go('Công bố thực đơn', staff.form('/Menu/Publish', { Id: menu.id }));
const tpl = await go('Mở mẫu đơn: nhận đúng hợp đồng, giá suất, điểm giao đã nạp', sales.get('/Order/GetNewTemplate', { customerId: cus.id, mealDate: DAY }), d => `hợp đồng ${!!d.contractId}, ${d.listLocation.length} điểm giao`);
const loc = tpl.listLocation[0], line = loc.listLine.find(l => l.mealType === 'TRUA');
check('Giá suất trưa = 30.000 đ như trong tệp', Number(line.unitPrice) === 30000, line.unitPrice);
const order = (await go(`Tạo đơn ${Q} suất`, sales.json('/Order/Create', { customerId: cus.id, contractId: tpl.contractId, deliveryLocationId: loc.deliveryLocationId || loc.id, mealDate: DAY, note: '[DEMO]', listLine: [{ contractMealId: line.contractMealId, quantity: Q }] }), d => `${d.order.orderNumber}, ${d.order.totalAmount} đ`)).order;
for (const a of ['Submit', 'Confirm', 'Lock']) await go('Đơn: ' + a, sales.form('/Order/' + a, { Id: order.id }));

// 2. Tồn đầu kỳ dạng thô → giao sơ chế → cân → nhập kho (AC 9)
const lots = list(await c.get('/MaterialLot/GetAll', { IngredientId: raw.id, Page: 1, PageSize: 20 })).filter(l => /TDK/.test(l.lotNumber));
check('Tồn đầu kỳ khoai thô có lô', lots.length === 1, lots.map(l => l.lotNumber).join());
async function prep(input, output) {
  const p = list(await c.get('/PrepOrder/GetList', { IngredientId: raw.id, Page: 1, PageSize: 20 })).find(x => near(x.inputQuantity, input) && !['Posted', 'Cancelled'].includes(x.status));
  check(`Có phiếu sơ chế ${input} kg`, !!p, p?.prepOrderNumber);
  await go(`Tổ sơ chế cân ${output} kg`, cook.json('/PrepOrder/SetOutput', { id: p.id, outputQuantity: output, isControl: false, listLine: [] }));
  await go('Kho nhập kho hàng đã sơ chế', store.json('/PrepOrder/PostMany', { listId: [p.id] }));
}
await go('Giao sơ chế 50 kg tồn đầu kỳ', store.json('/PrepOrder/GiveLines', { listGoodsReceiptLineId: [], listMaterialLotId: [lots[0].id] }));
await prep(50, 42.5);

// 3. Nhu cầu → phiếu mua → nhận hàng → sơ chế
const mrp = await go('Tính nhu cầu nguyên liệu', c.form('/MaterialRequirement/Calculate', { ProductionDate: DAY, WarehouseId: wh.id, Note: '[DEMO]' }), d => d.listItem.map(i => `${i.ingredientName}: cần ${i.requiredQuantity}, mua ${i.purchaseQuantity}`).join('; '));
const potato = mrp.listItem.find(i => /Khoai tây/.test(i.ingredientName)), chai = mrp.listItem.find(i => i.ingredientId === sauce.id);
check('Nước mắm cần 10 chai, tồn 48 nên không mua', near(chai.requiredQuantity, 10) && near(chai.purchaseQuantity, 0), `${chai.requiredQuantity} / ${chai.purchaseQuantity}`);
const buy = Math.ceil(Number(potato.purchaseQuantity) * 100) / 100;
check('Khoai: đã có 42,5 kg sơ chế, cần 60 kg tinh → mua thêm ≈ 20,6 kg thô (chưa kể tồn an toàn)', buy >= 20.58 && buy < 27, buy);
const slip = await go('Lập phiếu mua khoai', staff.json('/PurchaseRequest/CreateSlip', { source: 'HAND', reason: '[DEMO] ngày đầu', note: '[DEMO]', listLine: [{ ingredientId: raw.id, requiredDate: DAY, quantity: buy, unitId: raw.baseUnitId, supplierId: ncc.id }] }), d => `${d.slip.number}, ${d.listGroup[0].amount} đ`);
check('Phiếu mua lấy giá 20.000 đ / kg đã nạp', near(slip.listGroup[0].amount, Math.round(buy * 20000)), slip.listGroup[0].amount);
await go('Duyệt phiếu mua', ceo.json('/PurchaseRequest/DecideSlip', { id: slip.slip.id, approve: true, listGroupKey: [] }));
const po = list(await c.get('/PurchaseOrder/GetAll', { PurchaseRequestId: slip.slip.id, Status: 'Approved', Page: 1, PageSize: 5 }))[0];
await go('Gửi NCC', staff.form('/PurchaseOrder/MarkSent', { Id: po.id, Channel: 'ZALO' }));
const pol = (await c.get('/PurchaseOrder/GetDetail', { id: po.id })).data.listLine[0];
await go('Nhận hàng', store.json('/GoodsReceipt/Create', { purchaseOrderId: po.id, warehouseId: wh.id, note: '[DEMO]', listLine: [{ purchaseOrderLineId: pol.id, receivedQuantity: pol.quantity, supplierLotNumber: '[DEMO]-L1', temperatureC: 4, manufactureDate: DAY, expiryDate: '2027-01-03' }] }), d => d.goodsReceipt.status);
await prep(Number(pol.quantity), Math.round(pol.quantity * 85) / 100);

// 4. Kế hoạch → phát hành → xuất → nấu → đóng gói
await go('Duyệt kế hoạch', coo.form('/ProductionPlan/Approve', { Id: mrp.productionPlanId, Note: '[DEMO]' }));
const rel = await go('Ra lệnh sản xuất', sales.form('/ProductionPlan/Release', { Id: mrp.productionPlanId, Note: '[DEMO]' }), d => d.listBatch.map(b => `${b.batchNumber} ${b.plannedQuantity ?? ''}`).join('; '));
check('Chia mẻ theo dây chuyền đã nạp (300 suất / mẻ) → 2 mẻ', rel.listBatch.length === 2 && rel.listBatch.every(b => b.productionLineId), rel.listBatch.length);
// Phiếu xuất ca do hệ thống tự lập lúc ra lệnh: quét tem hàng tươi rồi ghi sổ cả ca.
const shift = list(await store.get('/MaterialIssue/GetAll', { WarehouseId: wh.id, Status: 'Draft', Page: 1, PageSize: 20 })).filter(x => /^Phiếu xuất ca/.test(x.note || ''));
check('Có phiếu xuất ca trưa', shift.length === 1, shift.map(x => x.issueNumber).join());
const sheet = await go('Mở phiếu xuất ca', store.get('/MaterialIssue/GetDetail', { id: shift[0].id }), d => d.listLine.map(l => `${l.ingredientName} ${l.quantity}`).join(', '));
for (const lot of new Set(sheet.listLine.filter(l => /Khoai/.test(l.ingredientName)).map(l => l.lotNumber))) await go('Quét tem lô ' + lot, store.form('/MaterialIssue/ScanLot', { Id: shift[0].id, Code: lot }), d => d.status);
await go('Ghi sổ phiếu xuất ca', store.form('/MaterialIssue/Post', { Id: shift[0].id }), d => d.materialIssue.status);
for (const b of rel.listBatch) {
  const qty = Number(b.plannedQuantity ?? b.targetQuantity ?? b.quantity);
  await go('Bắt đầu nấu', cook.form('/ProductionBatch/Start', { Id: b.id }));
  await go(`Xong mẻ ${qty} suất, lõi 82 °C, đã lưu mẫu`, cook.json('/ProductionBatch/Complete', { id: b.id, coreTemperatureC: 82, producedQuantity: qty, retainSample: true, note: '[DEMO]' }), d => d.batch.status);
}
for (const b of rel.listBatch) for (const p of (await cook.get('/PackingOrder/GetByBatch', { id: b.id })).data.listPackingOrder.filter(x => x.packingOrder.status !== 'Completed')) {
  await go('Đóng gói ' + p.packingOrder.plannedQty, cook.form('/PackingOrder/Start', { Id: p.packingOrder.id }));
  await go('Xong đóng gói', cook.form('/PackingOrder/RecordResult', { Id: p.packingOrder.id, PackedQuantity: p.packingOrder.plannedQty }));
}

// 5. Giao → đối soát
const driverId = ROLES ? list(await c.get('/Employee/GetAll', { SearchText: 'Tô Văn Yên', Page: 1, PageSize: 5 }))[0]?.id : null; // tài xế [UAT]
if (ROLES) check('Có tài xế [UAT]', !!driverId, driverId ? 'có' : 'không');
const route = await go('Lập chuyến bằng xe XE01', dispatch.json('/DeliveryRoute/Create', { deliveryDate: DAY, vehicleId: veh.id, ...(driverId ? { driverId } : {}), description: '[DEMO]', listOrderId: [order.id] }), d => d.route.routeNo);
const stop = route.listStop[0], rid = route.route.id;
await go('Xếp xe', dispatch.json('/DeliveryRoute/Load', { id: rid, note: '[DEMO]' }));
await go('Tài xế nhận suất', driver.json('/DeliveryRoute/Pick', { id: rid, totalQuantity: Q }));
await go('Xuất phát 65 °C', driver.form('/DeliveryRoute/Dispatch', { Id: rid, TemperatureC: 65 }));
await go('Đến điểm', driver.form('/DeliveryStop/Arrive', { Id: stop.id }));
await go('Bàn giao đủ', driver.form('/DeliveryStop/Deliver', { Id: stop.id, TemperatureC: 63, DeliveredQuantity: Q, AcceptedQuantity: Q, ReceiverName: '[DEMO] Người Nhận', PhotoUrl: 'api/DocumentFile/Download?id=' + (await photo(stop.deliveryOrderId)) }), d => d.route.status);
const rec = await go('Đối soát', sales.form('/OrderReconciliation/Reconcile', { OrderId: order.id, ServedQuantity: Q, ReturnedQuantity: 0, WastedQuantity: 0, Remark: '[DEMO]' }), d => d.reconciliation.finalAmount + ' đ');
check('Tiền đối soát = 500 × 30.000 đ', near(rec.reconciliation.finalAmount, 15000000), rec.reconciliation.finalAmount);
await go('Chốt đối soát', sales.form('/OrderReconciliation/Close', { Id: rec.reconciliation.id, Remark: '[DEMO]' }));
console.log(`\nĐạt ${n}/${n} bước.`);

async function photo(id) {
  const { API, token } = await import('./lib.mjs');
  const f = new FormData(); f.append('Category', 'evidence'); f.append('Resource', 'DeliveryOrder'); f.append('RecordId', id);
  f.append('File', new Blob(['%PDF-1.4\n% [DEMO]'], { type: 'application/pdf' }), '[DEMO] bien ban.pdf');
  const r = await (await fetch(API + '/DocumentFile/Upload', { method: 'POST', headers: { Authorization: 'Bearer ' + await token(process.env.DC_USER || 'admin', process.env.DC_PASS) }, body: f })).json();
  return r.data.id;
}

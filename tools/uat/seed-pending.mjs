// UAT-ROLE-1.3 (D-146 g): chứng từ [UAT] ĐANG CHỜ đúng vai trò cho 5 luồng liên phòng + đơn nghỉ, tài khoản chờ IT, đơn khách lẻ – CHỈ qua API,
// người gửi = tài khoản UAT của vai trò gửi (≠ người duyệt, D-79 a5). Chạy lại: luồng nào đã có chứng từ [UAT-<mã>] đang chờ thì bỏ qua (không nhân đôi).
//   DC_PASS=… UAT_PASSWORD=… node tools/uat/seed-pending.mjs [--yes]
// Luồng:
//  L1 đơn sau giờ chốt (tạo đơn hôm nay kèm lý do) → chờ SAL-HEAD / COO (Phê duyệt › Đơn hàng)
//  L2 kế hoạch SX ngày D+3 bị giữ lại (thiếu NL / công thức) → chờ COO (Phê duyệt › Kế hoạch sản xuất)
//  L3 đề nghị mua → chờ OPS-SCM-HEAD (cấp 1) · PO < 50 tr → chờ COO · PO ≥ 50 tr → chờ CEO
//  L4 PO đã duyệt + đã gửi NCC → chờ nhân viên kho nhận · phiếu nhận → kiểm tra hàng nhập chờ QA
//  L5 kế hoạch D+1 duyệt + phát hành → chuyến giao Kế hoạch → chờ OPS-LOG xếp xe / xuất phát
//  + đơn nghỉ chờ FIN-HR · yêu cầu tài khoản chờ FIN-IT · đơn khách lẻ (web) chờ xác nhận
import { APPLY, admin, guard, token, client, ok, list, today, addDays, did, same, fail, summary, API } from './lib.mjs';
import { ROLES, RETAIL } from './roles.mjs';

await guard();
const PASS = process.env.UAT_PASSWORD || process.env.UAT_PASS;
if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const A = await admin();
const as = async u => { const t = await token(u, PASS); if (!t) throw new Error(`Không đăng nhập được ${u} – chạy setup-roles.mjs trước`); return client(t); };
const T = today();
const pending = async (type, businessId) => list(await A.get('/ApprovalRequest/GetAll', { BusinessType: type, BusinessId: businessId, PageSize: 50 })).find(a => ['Pending', 'InProgress'].includes(a.requestStatus));
const step = async (name, fn) => { console.log('-- ' + name); try { await fn(); } catch (e) { fail(name + ': ' + e.message); } };

// ---------- dữ liệu nền (REAL-1)
const tmplOrder = async day => {
  const ids = list(await A.get('/Order/GetAll', { FromMealDate: day, ToMealDate: day, Status: 'Confirmed', PageSize: 5 }));
  for (const o of ids) { const d = (await A.get('/Order/GetDetail', { id: o.id })).data; if (d?.listLine?.length) return d; }
  return null;
};
const prices = list(await A.get('/SupplierMaterial/GetAll', { PageSize: 200 })).filter(p => (p.unitPrice || p.price) > 0 && p.supplierId && p.ingredientId);
const price = prices[0];
const unitOf = async ingredientId => (await A.get('/Ingredient/GetById', { id: ingredientId })).data?.unitId;

// ---------- L1: đơn sau giờ chốt → SAL-HEAD
await step('L1 đơn sau giờ chốt → SAL-HEAD', async () => {
  // FIX-E2E-1.2 (D-163 b): đơn sau giờ chốt chỉ gửi duyệt được trước giờ bếp bắt đầu nấu (BusinessRules:ApprovalMilestone:CookStartTime, mặc định 05:00)
  // → từ 20:00 dùng ngày ăn ngày mai (đã qua giờ chốt 20:00 hôm nay), trước 05:00 dùng hôm nay, 05:00 – 20:00 không có ngày ăn nào "sau giờ chốt" còn gửi được.
  const hour = new Date(Date.now() + 7 * 3600e3).getUTCHours();
  const M = hour >= 20 ? addDays(T, 1) : hour < 5 ? T : null;
  if (!M) return same('L1 bỏ qua: 05:00 – 20:00 không có ngày ăn nào vừa qua giờ chốt vừa chưa tới giờ bắt đầu nấu – chạy lại sau 20:00');
  const mine = list(await A.get('/Order/GetAll', { FromMealDate: M, ToMealDate: M, PageSize: 50 })).find(o => /\[UAT-L1\]/.test(o.note || ''));
  if (mine) return same(`L1 đã có đơn ${mine.orderNo || mine.id}`);
  const tp = await tmplOrder(addDays(M, 1));
  if (!tp) throw new Error('không có đơn mẫu ngày sau để lấy khách / hợp đồng');
  did(`uat.sal-sales tạo đơn ${M} cho ${tp.customerName} (sau giờ chốt → chờ duyệt)`);
  if (!APPLY) return;
  const S = await as('uat.sal-sales');
  const r = await S.json('/Order/Create', { customerId: tp.order.customerId, contractId: tp.order.contractId, deliveryLocationId: tp.order.deliveryLocationId, mealDate: M,
    note: '[UAT-L1] Đơn bổ sung sau giờ chốt – thử luồng duyệt', afterCutoffReason: '[UAT] Khách báo thêm suất sau 20:00', listLine: tp.listLine.slice(0, 1).map(l => ({ contractMealId: l.contractMealId, quantity: 10 })) });
  if (!ok(r)) throw new Error(r.responseMessage);
});

// ---------- L2: kế hoạch bị giữ lại → COO
const planFor = async (day, key) => {
  const held = list(await A.get('/ApprovalRequest/GetMyPending', { type: 'prod-plan', explicitOnly: false }));
  const days = (await A.get('/ProductionPlan/GetDays', { from: day, to: day })).data;
  return { held, days };
};
async function lockAndPlan(day) {
  // chốt từng đơn (Order/Lock dùng được trước giờ chốt; LockByMealDate chỉ sau 20:00 hôm trước) – mọi đơn mở của ngày phải chốt thì kế hoạch mới tự lập
  for (const st of ['Draft', 'Submitted', 'Confirmed']) {
    for (const o of list(await A.get('/Order/GetAll', { FromMealDate: day, ToMealDate: day, Status: st, PageSize: 500 })).filter(o => String(o.mealDate).slice(0, 10) === day)) {
      if (st === 'Draft' || st === 'Submitted') { const c = await A.form('/Order/Confirm', { Id: o.id }); if (!ok(c)) throw new Error('xác nhận đơn ' + (o.orderNo || o.id) + ': ' + c.responseMessage); }
      const lk = await A.form('/Order/Lock', { Id: o.id });
      if (!ok(lk)) throw new Error('chốt đơn ' + (o.orderNo || o.id) + ': ' + lk.responseMessage);
    }
  }
  const rc = await A.form('/ProductionPlan/Recalculate', { ProductionDate: day });
  if (!ok(rc)) throw new Error('tính kế hoạch ' + day + ': ' + rc.responseMessage);
  return rc.data || {};
}
const D2 = addDays(T, 3), D5 = addDays(T, 1);
await step(`L2 kế hoạch SX ${D2} bị giữ lại → COO`, async () => {
  const pend = list(await A.get('/ApprovalRequest/GetMyPending', { type: 'prod-plan', explicitOnly: false }));
  if (pend.length) return same(`L2 đã có ${pend.length} kế hoạch chờ COO`);
  did(`chốt đơn ${D2} + tính kế hoạch (thiếu NL → giữ lại chờ COO)`);
  if (!APPLY) return;
  const rc = await lockAndPlan(D2);
  const after = list(await A.get('/ApprovalRequest/GetMyPending', { type: 'prod-plan', explicitOnly: false }));
  if (!after.length) throw new Error(`kế hoạch ${D2} không bị giữ lại (${rc.status || JSON.stringify(rc).slice(0, 120)}) – không có gì chờ COO`);
});

// ---------- L3: đề nghị mua + 2 PO chờ duyệt
async function poFlow(key, qty, untilSubmit = true) {
  const S = await as('uat.ops-scm');
  const draft = async () => list(await S.get('/PurchaseOrder/GetAll', { SupplierId: price.supplierId, Status: 'Draft', PageSize: 50 })).find(p => (p.note || '').includes(`[UAT-${key}]`));
  let po = await draft(); // PO Nháp còn lại từ lần chạy dở → làm tiếp
  if (!po) {
    const ins = await S.form('/PurchaseOrder/Insert', { SupplierId: price.supplierId, OrderDate: T, ExpectedDeliveryDate: addDays(T, 2), Note: `[UAT-${key}] thử luồng mua hàng` });
    if (!ok(ins)) throw new Error('lập PO: ' + ins.responseMessage);
    po = await draft();
  }
  if (!po) throw new Error('không thấy PO vừa lập');
  const ul = await S.json('/PurchaseOrder/UpdateLines', { id: po.id, listLine: [{ ingredientId: price.ingredientId, quantity: qty }] }, 'PUT');
  if (!ok(ul)) throw new Error('dòng PO: ' + ul.responseMessage);
  if (untilSubmit) { const sb = await S.form('/PurchaseOrder/Submit', { Id: po.id }); if (!ok(sb)) throw new Error('gửi duyệt PO: ' + sb.responseMessage); }
  return po;
}
const uatPo = async key => list(await A.get('/PurchaseOrder/GetAll', { SupplierId: price?.supplierId, PageSize: 200 })).find(p => (p.note || '').includes(`[UAT-${key}]`) && !/Cancel|Draft/i.test(p.status || ''));
await step('L3 đề nghị mua → OPS-SCM-HEAD · PO nhỏ → COO · PO lớn → CEO', async () => {
  if (!price) throw new Error('không có bảng giá NCC (SupplierMaterial) để lập PO');
  const unitPrice = price.unitPrice || price.price;
  const prs = list(await A.get('/PurchaseRequest/GetAll', { PageSize: 200 })).find(p => (p.note || '').includes('[UAT-L3PR]') && /Pending|InProgress|Submitted|Chờ/i.test(p.status || ''));
  if (prs) same('L3 đề nghị mua đã chờ'); else {
    did('uat.ops-scm gửi đề nghị mua → chờ Trưởng mua hàng & kho');
    if (APPLY) {
      const S = await as('uat.ops-scm');
      const r = await S.json('/PurchaseRequest/Create', { requiredDate: addDays(T, 3), note: '[UAT-L3PR] Đề nghị mua thử', submit: true, listLine: [{ ingredientId: price.ingredientId, quantity: 10, unitId: await unitOf(price.ingredientId) }] });
      if (!ok(r)) throw new Error('đề nghị mua: ' + r.responseMessage);
    }
  }
  const small = Math.max(1, Math.floor(20_000_000 / unitPrice)), big = Math.ceil(60_000_000 / unitPrice);
  for (const [key, qty, who] of [['L3PO', small, 'COO'], ['L3POGD', big, 'CEO']]) {
    if (await uatPo(key)) { same(`${key} đã có`); continue; }
    did(`uat.ops-scm lập + gửi duyệt PO ${key} (${qty} × ${unitPrice}) → chờ ${who}`);
    if (APPLY) await poFlow(key, qty);
  }
});

// ---------- L4: PO đã gửi NCC chờ nhân viên kho nhận · phiếu nhận chờ QA
await step('L4 PO chờ nhân viên kho nhận · kiểm tra hàng nhập chờ QA', async () => {
  if (!price) throw new Error('không có bảng giá NCC');
  const unitPrice = price.unitPrice || price.price, qty = Math.max(1, Math.floor(5_000_000 / unitPrice));
  const sendPo = async key => {
    const po = await poFlow(key, qty);
    const C = await as('uat.coo');
    const ap = await C.form('/PurchaseOrder/Approve', { Id: po.id }); if (!ok(ap)) throw new Error('COO duyệt PO: ' + ap.responseMessage);
    const S = await as('uat.ops-scm');
    const sd = await S.form('/PurchaseOrder/MarkSent', { Id: po.id, Channel: 'ZALO' }); if (!ok(sd)) throw new Error('ghi đã gửi NCC: ' + sd.responseMessage); // KD-1.6: gửi kiểu sao chép
    return po;
  };
  if (await uatPo('L4NHAN')) same('L4 PO chờ nhận đã có'); else { did('PO đã duyệt + gửi NCC → chờ nhân viên kho nhận'); if (APPLY) await sendPo('L4NHAN'); }
  const qcPo = await uatPo('L4QC');
  if (qcPo && list(await A.get('/GoodsReceipt/GetAll', { PurchaseOrderId: qcPo.id, PageSize: 10 })).length) return same('L4 phiếu nhận chờ QA đã có');
  did('nhân viên kho nhận PO → phiếu nhận + kiểm tra hàng nhập chờ QA');
  if (!APPLY) return;
  const po = qcPo || await sendPo('L4QC');
  const detail = (await A.get('/PurchaseOrder/GetDetail', { id: po.id })).data || {};
  const line = (detail.listLine || [])[0];
  const wh = list(await A.get('/Warehouse/GetAll', { PageSize: 50 }))[0];
  if (!line || !wh) throw new Error('thiếu dòng PO hoặc kho');
  const W = await as('uat.ops-wh');
  const gr = await W.json('/GoodsReceipt/Create', { purchaseOrderId: po.id, warehouseId: wh.id, listLine: [{ purchaseOrderLineId: line.id, receivedQuantity: line.quantity, supplierLotNumber: 'UAT-' + T.replace(/-/g, ''), manufactureDate: addDays(T, -1), expiryDate: addDays(T, 20), temperatureC: 4 }] });
  if (!ok(gr)) throw new Error('phiếu nhận: ' + gr.responseMessage);
});

// ---------- L5: chuyến giao chờ OPS-LOG
await step(`L5 kế hoạch ${D5} phát hành → chuyến giao chờ OPS-LOG`, async () => {
  const routes = list(await A.get('/DeliveryRoute/GetAll', { DeliveryDate: D5, PageSize: 50 })).filter(r => /Planned|Loading/i.test(r.status || ''));
  if (routes.length) return same(`L5 đã có ${routes.length} chuyến ${D5} chờ xếp / xuất phát`);
  did(`chốt đơn ${D5} → kế hoạch → COO duyệt → phát hành → lập chuyến`);
  if (!APPLY) return;
  const rc = await lockAndPlan(D5);
  let plan = list(await A.get('/ProductionPlan/GetAll', { ProductionDate: D5, PageSize: 5 }))[0];
  if (!plan) throw new Error('không có kế hoạch ' + D5 + ' (' + JSON.stringify(rc).slice(0, 150) + ')');
  if (/Draft/i.test(plan.status)) { const C = await as('uat.coo'); const ap = await C.form('/ProductionPlan/Approve', { Id: plan.id }); if (!ok(ap)) throw new Error('COO duyệt kế hoạch: ' + ap.responseMessage); }
  plan = list(await A.get('/ProductionPlan/GetAll', { ProductionDate: D5, PageSize: 5 }))[0];
  if (/Approved/i.test(plan.status)) { const P = await as('uat.ops-plan'); const rl = await P.form('/ProductionPlan/Release', { Id: plan.id }); if (!ok(rl)) throw new Error('phát hành kế hoạch: ' + rl.responseMessage); }
  const auto = list(await A.get('/DeliveryRoute/GetAll', { DeliveryDate: D5, PageSize: 50 })).filter(r => /Planned|Loading/i.test(r.status || ''));
  if (auto.length) return;
  const ready = list(await A.get('/DeliveryRoute/GetReadyOrders', { DeliveryDate: D5 }));
  const veh = list(await A.get('/Vehicle/GetAll', { PageSize: 20 }))[0];
  if (!ready.length || !veh) throw new Error(`không có đơn sẵn sàng (${ready.length}) / xe`);
  const L = await as('uat.ops-log');
  const cr = await L.json('/DeliveryRoute/Create', { deliveryDate: D5, vehicleId: veh.id, description: '[UAT-L5] Chuyến thử', listOrderId: ready.slice(0, 3).map(o => o.orderId || o.id) });
  if (!ok(cr)) throw new Error('lập chuyến: ' + cr.responseMessage);
});

// ---------- đơn nghỉ → FIN-HR
await step('Đơn nghỉ uat.ops-kit → FIN-HR', async () => {
  const kit = ROLES.find(r => r.group === 'OPS-KIT');
  const emp = ((await A.get('/Employee/GetList', { Keyword: kit.phone, Status: 'ALL' })).data?.listItem || [])[0];
  if (!emp) throw new Error('chưa có nhân viên UAT – chạy setup-roles.mjs');
  const open = list(await A.get('/LeaveRequest/GetAll', { EmployeeId: emp.id, PageSize: 20 })).find(l => /Pending|InProgress/i.test(l.requestStatus || l.status || ''));
  if (open) return same('đơn nghỉ đã chờ');
  const from = addDays(T, 5);
  did(`uat.ops-kit xin nghỉ ${from} → chờ Nhân sự`);
  if (!APPLY) return;
  const K = await as('uat.ops-kit');
  const r = await K.form('/LeaveRequest/Create', { EmployeeId: emp.id, FromDate: from, ToDate: from, LeaveTypeCode: 'PERSONAL', Reason: '[UAT] Việc gia đình – thử luồng nghỉ' });
  if (!ok(r)) throw new Error(r.responseMessage);
});

// ---------- yêu cầu tài khoản → FIN-IT
await step('Yêu cầu tài khoản → FIN-IT', async () => {
  const phone = '0899000021', name = '[UAT] Ứng viên chờ tài khoản';
  let emp = ((await A.get('/Employee/GetList', { Keyword: phone, Status: 'ALL' })).data?.listItem || [])[0];
  if (emp && emp.accountStatus !== 'None') return same(`yêu cầu tài khoản ${emp.code}: ${emp.accountStatusName}`);
  did('nhân viên ' + name + ' + yêu cầu tài khoản (nhóm SAL-SALES) → chờ IT');
  if (!APPLY) return;
  if (!emp) {
    const units = Object.fromEntries(list(await A.get('/OrganizationUnit/GetAll', { PageSize: 500 })).map(o => [o.code, o.id]));
    const x = await A.form('/Employee/Insert', { FullName: name, Phone: phone, Email: 'uat.ungvien@delicare.test', OrganizationUnitId: units['SAL-SALES'], HireDate: T });
    if (!ok(x)) throw new Error('nhân viên: ' + x.responseMessage);
    emp = ((await A.get('/Employee/GetList', { Keyword: phone, Status: 'ALL' })).data?.listItem || [])[0];
  }
  const H = await as('uat.fin-hr');
  const r = await H.json('/Employee/RequestAccount', { employeeId: emp.id, groups: 'SAL-SALES', reason: '[UAT] Nhân viên mới cần tài khoản' });
  if (!ok(r)) throw new Error(r.responseMessage);
});

// ---------- đơn khách lẻ (web) → chờ xác nhận
await step('Đơn khách lẻ uat.khachle → chờ xác nhận', async () => {
  const open = list(await A.get('/RetailOrder/GetList', { OrderStatus: 'New', SearchText: RETAIL.phone, PageSize: 10 }));
  if (open.length || ((await A.get('/RetailOrder/GetList', { OrderStatus: 'New', SearchText: RETAIL.phone })).data?.listItem || []).length) return same('đơn khách lẻ đã chờ');
  let prod = list(await A.get('/RetailProduct/GetAll', { PageSize: 50 })).find(p => /active/i.test(p.status || ''));
  did(`${prod ? '' : 'sản phẩm [UAT] + '}đơn khách lẻ giao ${addDays(T, 2)} → chờ xác nhận`);
  if (!APPLY) return;
  if (!prod) {
    const x = await A.form('/RetailProduct/Insert', { Code: 'UAT-COM-TRUA', Name: '[UAT] Suất cơm trưa thử', CategoryCode: 'com-van-phong', MealTypes: 'TRUA', Unit: 'Suất', Price: 35000, Status: 'Active', Description: 'Sản phẩm thử UAT-ROLE-1' });
    if (!ok(x)) throw new Error('sản phẩm: ' + x.responseMessage);
    prod = list(await A.get('/RetailProduct/GetAll', { PageSize: 50 })).find(p => /active/i.test(p.status || ''));
  }
  const r = await (await fetch(API + '/RetailPortal/SubmitOrder', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ customerName: RETAIL.name, phoneNumber: RETAIL.phone, address: RETAIL.address, deliveryDate: addDays(T, 2), mealType: 'TRUA', clientRequestId: 'UAT-ROLE-1-' + T, website: '', lines: [{ productId: prod.id, quantity: 2 }] }) })).json();
  if (!ok(r)) throw new Error(r.responseMessage);
});

summary('seed-pending');

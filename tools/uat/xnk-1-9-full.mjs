#!/usr/bin/env node
// XNK-1.9 (D-217, D-218): UAT TOÀN LUỒNG – một ngày ăn trọn vẹn theo đúng vai, tài khoản thật uat.* của từng vai, gọi đúng API giao diện gọi.
//   node tools/uat/xnk-1-9-full.mjs --day 2027-05-10 --key XF10 [--base http://localhost:5125] [--fe http://localhost:4200] [--out <thư mục>] [--yes]
// 18 bước (biên bản docs/uat-e2e/2026-12-23/XNK-1.md §3): Đăng ký suất tuần → Đơn ngày → thiếu nguyên liệu → Phiếu mua → CEO duyệt → gửi NCC →
// kế hoạch + ra lệnh → nhận hàng (hàng khô + hàng cần sơ chế) → sơ chế (cân sau) → nhập kho → xuất cho bếp theo ca (phiếu ca tự cập nhật)
// → bếp nhận cả ca → nấu → đóng gói → giao hàng → thu khay → chứng từ kế toán → chứng từ kho (người làm). Kiểm cuối ngày: nhập = tồn + xuất ± điều chỉnh có vết,
// giá vốn mẻ khớp, mọi phiếu mới có người giao / người nhận (tên, vai trò, giờ).
// Chuẩn bị (bước 0, admin – việc của người quản danh mục): dùng lại docs/api-tests/full-flow.http bản cắt tới hết 3.3 (danh mục [DEMO] XF, hợp đồng, dự báo,
// thực đơn của ngày) qua tools/seed-demo/http-runner.mjs – như tools/uat/xnk-1-seed.mjs, thêm rau cải cần sơ chế vào công thức Bò kho, hạn dùng dài cho ngày ở xa.
// Hàm nhận / quét tem / ghi sổ ca / bếp nhận chép từ tools/uat/xnk-1-e2e.mjs (kịch bản đó là tệp chạy thẳng, không xuất hàm).
// Cần API chạy với BusinessRules__Issue__ShiftTopUpDaysAhead đủ xa (ngày thử ở xa – xem biên bản §4 lỗi 2), vd 200.
// Mật khẩu: UAT_PASSWORD (trống → tools/uat/uat.local.env), admin DC_PASS (mặc định admin). Không in mật khẩu. Tự chặn Production.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import './local-env.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 && process.argv[i + 1] && !process.argv[i + 1].startsWith('--') ? process.argv[i + 1] : d; };
process.env.UAT_API = arg('--base', process.env.UAT_API || 'http://localhost:5125');
const L = await import('./lib.mjs');
const { guard, token, client, ok, list, today, addDays, monday } = L;
const { runHttpFile } = await import('../seed-demo/http-runner.mjs');
const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, '..', '..');
const APPLY = process.argv.includes('--yes');
const DAY = arg('--day'), KEY = arg('--key');
if (!DAY || !KEY) { console.error('Cần --day YYYY-MM-DD (ngày ăn chưa ai dùng) và --key <mã> (vd XF10)'); process.exit(2); }
const FE = arg('--fe', null);
const OUT = arg('--out', `docs/uat-e2e/2026-12-23/XNK-1/full-${DAY}`);
const TAG = '[DEMO] XF XNK-1.9';
await guard();
const PASS = process.env.UAT_PASSWORD;
const APASS = process.env.DC_PASS || 'admin';
if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }

// ------------------------------------------------------------------ vai
const U = { sal: 'uat.sal-sales', salh: 'uat.sal-head', ceo: 'uat.ceo', coo: 'uat.coo', wh: 'uat.ops-wh', scm: 'uat.ops-scm-head', kit: 'uat.ops-kit', kith: 'uat.ops-kit-head',
  qa: 'uat.qa', log: 'uat.ops-log', drv: 'uat.ops-drv', acc: 'uat.fin-acc', admin: 'admin' };
const ROLE = { sal: 'NV kinh doanh', salh: 'Trưởng KD', ceo: 'CEO', coo: 'COO', wh: 'NV kho', scm: 'Quản lý kho', kit: 'NV bếp', kith: 'Bếp trưởng', qa: 'QA', log: 'Quản lý giao vận',
  drv: 'Tài xế', acc: 'NV kế toán', admin: 'Quản trị (thay job / danh mục)' };
const C = {};
for (const [k, u] of Object.entries(U)) { const t = await token(u, k === 'admin' ? APASS : PASS); C[k] = t ? Object.assign(client(t), { user: u, tok: t }) : null; }
const FULL = {};
for (const [k, c] of Object.entries(C)) if (c) { const me = await c.get('/User/GetCurrent'); FULL[k] = me?.data?.person?.fullName || me?.data?.user?.fullName || me?.data?.fullName || u(k); }
function u(k) { return U[k]; }

// ------------------------------------------------------------------ ghi kết quả
const rows = [];
let cur = '0', curScreen = '';
const at = (no, screen) => { cur = String(no); curScreen = screen; console.log(`\n${no}. ${screen}`); };
function step(role, action, result, evidence, pass, res) {
  const r = { step: cur, screen: curScreen, role: ROLE[role] || role, user: U[role] || role, action, result: String(result ?? ''), evidence: String(evidence ?? ''), res: res || (pass ? 'ĐẠT' : 'LỖI') };
  rows.push(r);
  console.log(`  ${r.res === 'ĐẠT' ? '✓' : r.res === 'LỖI' ? '✗' : '–'} [${r.user}] ${action} → ${r.result.slice(0, 220)}${r.evidence ? ' · ' + r.evidence.slice(0, 160) : ''}`);
  return pass;
}
const skip = (role, action, why) => step(role, action, why, '', false, 'BỎ QUA');
const msg = r => (r && (r.responseMessage || r.message)) || JSON.stringify(r || {}).slice(0, 200);
const n3 = v => Math.round(Number(v || 0) * 1000) / 1000;
const n2 = v => Math.round(Number(v || 0) * 100) / 100;
const nowVn = () => new Date(Date.now() + 7 * 3600e3).toISOString().slice(0, 19);
const actorOf = (steps, code) => ((steps || []).find(s => s.step === code) || {}).actor || null;
const nameOf = a => (a ? `${a.fullName || '–'}${a.roleName ? ' (' + a.roleName + ')' : ''}${a.date ? ' ' + String(a.date).slice(0, 16).replace('T', ' ') : ''}` : '–');
const actorOk = a => !!(a && a.fullName && a.roleName && a.date);
const ctx = { gr: [], issue: [] };

function finish() {
  fs.mkdirSync(OUT, { recursive: true });
  const cnt = k => rows.filter(r => r.res === k).length;
  fs.writeFileSync(path.join(OUT, 'ket-qua.json'), JSON.stringify({ day: DAY, key: KEY, base: process.env.UAT_API, at: nowVn(), ctx: { ...ctx, vars: undefined }, rows }, null, 2));
  const md = ['| Bước | Màn | Vai | Tài khoản | Hành động | Kết quả | Bằng chứng | Đánh giá |', '|---|---|---|---|---|---|---|---|',
    ...rows.map(r => `| ${r.step} | ${r.screen.replace(/\|/g, '/')} | ${r.role} | \`${r.user}\` | ${r.action.replace(/\|/g, '/')} | ${r.result.replace(/\|/g, '/').replace(/\n/g, ' ').slice(0, 260)} | ${r.evidence.replace(/\|/g, '/').slice(0, 200)} | ${r.res} |`)];
  fs.writeFileSync(path.join(OUT, 'ket-qua.md'), md.join('\n') + '\n');
  console.log(`\nKẾT QUẢ ${DAY}: ${cnt('ĐẠT')} đạt · ${cnt('LỖI')} lỗi · ${cnt('BỎ QUA')} bỏ qua → ${OUT}`);
}

at(0, 'Chuẩn bị – đăng nhập 12 vai + danh mục ngày thử');
for (const k of Object.keys(U)) step(k, `Đăng nhập ${U[k]}`, C[k] ? 'OK · ' + FULL[k] : 'không đăng nhập được', '', !!C[k]);
if (Object.values(C).some(c => !c)) { finish(); process.exit(1); }
if (!APPLY) { console.log('\nChỉ kiểm đăng nhập – thêm --yes để chạy thật (ghi chứng từ [DEMO] XF trên DB dev).'); finish(); process.exit(0); }

// ------------------------------------------------------------------ 0. danh mục [DEMO] XF qua full-flow.http (bản cắt tới hết 3.3)
let V = {};
{
  let src = fs.readFileSync(path.join(repo, 'docs', 'api-tests', 'full-flow.http'), 'utf8').replace(/\r\n/g, '\n');
  const cut = (s, from, to) => { const a = s.indexOf(from), b = s.indexOf(to, a + 1); if (a < 0 || b < 0) throw new Error('Không thấy mốc: ' + (a < 0 ? from : to)); return [s.slice(0, a), s.slice(a, b), s.slice(b)]; };
  const rcBlock = cut(src, '### 8b.1 ', '### 8b.2 ')[1];
  src = src.slice(0, src.indexOf('### 3.4 '));
  // Hạn dùng dài: ngày thử ở xa (tháng 5/2027) – lô nhập hôm nay phải còn hạn tới ngày ăn.
  src = src.replace('Code={{code}}BO&Name=[DEMO] Thịt bò {{code}}BO&BaseUnitId={{kgId}}&StorageType=CHILLED&ShelfLifeDays=5&', 'Code={{code}}BO&Name=[DEMO] Thịt bò {{code}}BO&BaseUnitId={{kgId}}&StorageType=CHILLED&ShelfLifeDays=200&');
  const [x, y, z] = cut(src, '### 0.6 ', '### 0.7 ');
  const prep = rcBlock.replace('ShelfLifeDays=3&', 'ShelfLifeDays=200&') + '###\n@rcPrepId = {{rc.response.body.listData[processState=PREPPED].id}}\n\n';
  const line = '###\nPOST {{base}}/api/RecipeLine/Insert\nAuthorization: Bearer {{token}}\nContent-Type: application/x-www-form-urlencoded\n\n'
    + 'RecipeId={{recipeBeefId}}&IngredientId={{rcPrepId}}&Quantity=3&UnitId={{kgId}}&SequenceNo=2\n\n';
  const atSubmit = y.indexOf('###\nPOST {{base}}/api/Recipe/Submit');
  src = x + prep + y.slice(0, atSubmit) + line + y.slice(atSubmit) + z;
  const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'xnk19-'));
  const file = path.join(tmp, 'prep.http'); fs.writeFileSync(file, src);
  const dow = (() => { const w = new Date(DAY + 'T00:00:00Z').getUTCDay(); return w === 0 ? 7 : w; })();
  const res = await runHttpFile(file, { base: L.ROOT, user: 'admin', password: APASS, key: KEY, day: DAY, dow });
  fs.rmSync(tmp, { recursive: true, force: true });
  const bad = res.filter(r => !r.ok);
  V = res.vars;
  step('admin', `Dựng danh mục [DEMO] DEMO${KEY} (full-flow 0 → 3.3: đơn vị, kho, bò mát / gạo khô / rau cải cần sơ chế, NCC + giá, món + công thức, khách + điểm giao, xe, dây chuyền, hợp đồng, dự báo 1000 suất, thực đơn ngày ${DAY})`,
    `${res.length - bad.length}/${res.length} request đạt`, bad.map(b => b.title.slice(0, 60) + ': ' + b.why.join(';').slice(0, 100)).join(' | '), bad.length === 0);
  if (!V.contractId || !V.customerId || !V.locationId || !V.rcPrepId) { step('admin', 'Có Id hợp đồng / khách / điểm giao / rau cải sơ chế', JSON.stringify({ c: V.contractId, cu: V.customerId, l: V.locationId, rc: V.rcPrepId }), '', false); finish(); process.exit(1); }
}
const ING = { rice: V.riceId, beef: V.beefId, rc: V.rcId, rcp: V.rcPrepId };
const NAME = { [V.riceId]: 'Gạo (khô)', [V.beefId]: 'Thịt bò (mát)', [V.rcId]: 'Rau cải thô (cần sơ chế)', [V.rcPrepId]: 'Rau cải đã sơ chế' };
const WEEK = monday(DAY);

try {
  // ================================================================== 1. Đăng ký suất tuần
  at(1, 'Đăng ký suất tuần (crm-order-week)');
  const gw = await C.sal.get('/Order/GetWeek', { customerId: V.customerId, deliveryLocationId: V.locationId, weekStart: WEEK });
  step('sal', `Mở tuần ${WEEK} của khách DEMO${KEY}`, msg(gw), `${(gw.data?.listDay || gw.data?.listRow || []).length || ''}`, ok(gw));
  const sv = await C.sal.json('/Order/SaveWeek', { customerId: V.customerId, deliveryLocationId: V.locationId, weekStart: WEEK, confirm: false, note: TAG,
    listCell: [{ mealDate: DAY, contractMealId: V.contractMealId, menuOptionNo: 1, quantity: 1000 }] });
  step('sal', `Nhập 1000 suất trưa ngày ${DAY}, lưu nháp`, msg(sv), JSON.stringify(sv.data?.listOrderNumber || sv.data?.listSaved || '').slice(0, 120), ok(sv));
  const sw = await C.sal.json('/Order/SendWeek', { weekStart: WEEK, customerId: V.customerId, listDeliveryLocationId: [V.locationId], channel: 'ZALO' });
  step('sal', 'Gửi tuần cho khách (Zalo – máy dev không có messaging, tin nằm hàng đợi)', msg(sw), '', ok(sw));
  const cw = await C.sal.json('/Order/ConfirmWeekPoints', { channel: 'PHONE', weekStart: WEEK, listDeliveryLocationId: [V.locationId] });
  step('sal', 'Khách báo qua điện thoại → KD xác nhận thay khách cả tuần', msg(cw), JSON.stringify(cw.data || {}).slice(0, 160), ok(cw));

  // ================================================================== 2. Đơn ngày
  at(2, 'Đơn hàng theo ngày (crm-order)');
  const ol = list(await C.sal.get('/Order/GetAll', { FromMealDate: DAY, ToMealDate: DAY, CustomerId: V.customerId, Page: 1, PageSize: 20 })).filter(o => o.status !== 'Cancelled');
  const order = ol[0];
  step('sal', `Đơn ngày ${DAY} của khách`, order ? `${order.orderNumber} · ${order.statusName || order.status} · ${order.totalQuantity ?? ''}` : 'không có đơn', '', !!order && /Confirmed|Locked/.test(order.status));
  if (!order) throw new Error('Không có đơn ngày');
  ctx.orderId = order.id; ctx.orderNo = order.orderNumber;
  const od = (await C.sal.get('/Order/GetDetail', { id: order.id })).data || {};
  step('sal', 'Chi tiết đơn: 1000 suất trưa, giờ chốt 20:00 ngày trước', `${(od.listLine || []).map(l => `${l.mealName || l.contractMealName || ''} ${l.quantity}`).join(', ')} · tổng ${od.order?.totalAmount ?? ''}`, '', (od.listLine || []).reduce((s, l) => s + Number(l.quantity || 0), 0) === 1000);
  const lockKd = await C.sal.form('/Order/Lock', { Id: order.id });
  const lk = ok(lockKd) ? lockKd : await C.admin.form('/Order/Lock', { Id: order.id });
  step(ok(lockKd) ? 'sal' : 'admin', 'Chốt đơn (job 20:00 ngày D−1 – bấm tay thay job, D-45; ngày thử ở xa nên chưa tới giờ)', msg(lk), ok(lockKd) ? '' : `NV KD bấm: ${msg(lockKd)}`, ok(lk));

  // ================================================================== 3. Thiếu nguyên liệu
  at(3, 'Mua hàng › Nguyên liệu (scm-purchase) + tab Nguyên liệu ở màn số suất');
  const gap = await C.salh.get('/PurchasePlan/GetMaterialShortage', { FromDate: DAY, ToDate: DAY });
  const gapTxt = JSON.stringify(gap.data || {});
  step('salh', 'Tab Nguyên liệu (MH-1.2) ngày ăn', msg(gap), Object.values(ING).filter(id => gapTxt.includes(id)).map(id => NAME[id]).join(', '), ok(gap));
  const gapSal = await C.sal.get('/PurchasePlan/GetMaterialShortage', { FromDate: DAY, ToDate: DAY });
  step('sal', 'NV KD xem được tab Nguyên liệu theo quyền màn Đăng ký suất tuần', msg(gapSal), '', ok(gapSal));
  const draft = await C.salh.json('/PurchasePlan/GetSlipDraft', { fromDate: DAY, days: 1, listCellKey: Object.values(ING).map(id => `${id}|${DAY}`) });
  const dl = (draft.data?.listLine || []).filter(l => Object.values(ING).includes(l.ingredientId) && Number(l.quantity) > 0);
  step('salh', 'Thiếu = nhu cầu − tồn − đang về (MH-1.1) cho từng nguyên liệu', dl.map(l => `${NAME[l.ingredientId]}: cần ${n3(l.need)}, đã có ${n3(l.covered)}, mua ${n3(l.quantity)} · ${l.supplierName || '–'} ${l.unitPrice ?? ''} (${l.pickBasisText || ''})`).join(' | '),
    '', ok(draft) && dl.some(l => l.ingredientId === ING.beef) && dl.some(l => l.ingredientId === ING.rice) && dl.some(l => l.ingredientId === ING.rc || l.ingredientId === ING.rcp));
  const need = Object.fromEntries(dl.map(l => [l.ingredientId, l]));
  // Rau cải: công thức dùng mã ĐÃ sơ chế, mua mã THÔ – dòng gợi ý (nếu có) là mã thô; nếu phiếu gợi ý mã sơ chế thì kinh doanh đổi sang mã thô (như người dùng chọn lại).
  const rcNeed = need[ING.rc] ? Number(need[ING.rc].quantity) : n3(Number(need[ING.rcp]?.quantity || 30) / 0.85);

  // ================================================================== 4. Phiếu mua
  at(4, 'Mua hàng › Lập phiếu mua (scm-purchase)');
  const rcRow = need[ING.rc] || ((await C.salh.json('/PurchasePlan/GetSlipRows', { listIngredientId: [ING.rc], listDay: [DAY], pickSeed: 7 })).data?.listLine || [])[0];
  const rcBuy = Math.ceil(rcNeed) + 2;
  const lines = [need[ING.beef], need[ING.rice]].filter(Boolean).map(l => ({ ingredientId: l.ingredientId, requiredDate: DAY, quantity: Number(l.quantity), unitId: l.unitId, supplierId: l.supplierId }))
    .concat(rcRow ? [{ ingredientId: ING.rc, requiredDate: DAY, quantity: rcBuy, unitId: rcRow.unitId, supplierId: rcRow.supplierId || V.supplierId }] : []);
  const slip = await C.salh.json('/PurchaseRequest/CreateSlip', { note: TAG, source: 'DAY', reason: null, pickSeed: draft.data?.pickSeed || 7, listMerge: [], listLine: lines });
  ctx.slipId = slip.data?.slip?.id; ctx.slipNo = slip.data?.slip?.requestNumber;
  step('salh', `Lập phiếu mua từ phần thiếu (${lines.length} dòng: bò, gạo, rau cải thô ${rcBuy} kg = ${n3(rcNeed)} + dự phòng hao hụt)`, msg(slip), `${ctx.slipNo || ''} · ${slip.data?.slip?.statusName || ''}`, ok(slip) && !!ctx.slipId);
  if (!ctx.slipId) throw new Error('Không lập được phiếu mua');
  const self = await C.salh.json('/PurchaseRequest/DecideSlip', { id: ctx.slipId, approve: true, listGroupKey: [], reason: null });
  step('salh', 'Người lập không tự duyệt được', msg(self), '', !ok(self));

  // ================================================================== 5. CEO duyệt
  at(5, 'Phê duyệt › Phiếu mua (wf-inbox?type=scm-pm)');
  const cooD = await C.coo.json('/PurchaseRequest/DecideSlip', { id: ctx.slipId, approve: true, listGroupKey: [], reason: null });
  step('coo', 'COO không duyệt được phiếu mua (chỉ CEO – MH-1.9)', msg(cooD), '', !ok(cooD));
  const dec = await C.ceo.json('/PurchaseRequest/DecideSlip', { id: ctx.slipId, approve: true, listGroupKey: [], reason: null });
  const sd = (await C.salh.get('/PurchaseRequest/GetSlip', { id: ctx.slipId })).data || {};
  const grp = (sd.listGroup || [])[0] || {};
  ctx.poId = grp.purchaseOrderId; ctx.poNo = grp.purchaseOrderNumber; ctx.sup = grp.supplierId || lines[0].supplierId;
  step('ceo', 'CEO duyệt cả phiếu → đơn mua cho NCC × ngày', msg(dec), `${ctx.poNo || '–'} · ${grp.orderStatusName || grp.orderStatus || ''}`, ok(dec) && !!ctx.poId);
  if (!ctx.poId) throw new Error('Không có đơn mua');

  // ================================================================== 6. Gửi NCC
  at(6, 'Mua hàng › Cần gửi NCC');
  const sent = await C.salh.json('/PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: [ctx.poId], channel: 'ZALO', note: TAG });
  const pod = (await C.salh.get('/PurchaseOrder/GetDetail', { id: ctx.poId })).data || {};
  const po = pod.purchaseOrder || pod;
  step('salh', 'Gửi NCC qua Zalo', msg(sent), `${ctx.poNo} · ${po.statusName || po.status} · gửi lúc ${String(po.sentDate || po.sentAt || '').slice(0, 16)} · kênh ${po.sentChannel || po.channel || ''}`, ok(sent) && /Sent|Confirmed/.test(po.status || ''));

  // ================================================================== 7. Kế hoạch sản xuất + ra lệnh (lúc chưa có hàng)
  at(7, 'Kế hoạch sản xuất (prod-plan)');
  // Job 20:00 ngày D−1: chốt đơn → tự lập + tự duyệt + ra lệnh (AutoPlanAfterLock, D-191). Ngày thử ở xa chưa tới giờ chốt nên job / LockByMealDate không chạy được;
  // đơn đã chốt tay ở bước 2 → NV KD bấm "Lập / Tính lại" ở Kế hoạch sản xuất (ProductionPlan/Recalculate) = đúng hàm tự động của job.
  const rc7 = await C.sal.form('/ProductionPlan/Recalculate', { ProductionDate: DAY });
  ctx.planId = rc7.data?.planId; ctx.planNo = rc7.data?.planNumber;
  step('sal', 'Lập / Tính lại kế hoạch của ngày (đơn đã chốt → tự duyệt + ra lệnh phần làm được – cùng hàm job 20:00)', msg(rc7), `${ctx.planNo || '–'} · ${rc7.data?.status || ''} · ${rc7.data?.productionOrderCount ?? ''} lệnh · ${[...(rc7.data?.listReason || []), ...(rc7.data?.listWarning || [])].join('; ').slice(0, 160)}`, ok(rc7) && !!ctx.planId);
  if (!ctx.planId) throw new Error('Không có kế hoạch');
  const days7 = await C.sal.get('/ProductionPlan/GetDays', { From: DAY, To: DAY });
  const d7 = (days7.data?.listDay || []).find(x => String(x.date || x.productionDate).slice(0, 10) === DAY) || {};
  step('sal', 'Màn Kế hoạch sản xuất (7 ngày tới) – ngày thử có 1 kế hoạch đã phát hành', msg(days7), `${d7.planNumber || ''} · ${d7.planStatusName || d7.planStatus || d7.statusName || ''}`, ok(days7));
  const kob = (await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY })).data || {};
  ctx.batches = (kob.listBatch || []).map(b => ({ id: b.productionBatchId, no: b.batchNumber, dish: b.dishName, poId: b.productionOrderId }));
  step('sal', 'Ra lệnh lúc chưa có hàng → lệnh SX + mẻ theo ca', ctx.batches.map(b => `${b.no} ${b.dish}`).join(', '), '', ctx.batches.length >= 2);
  const ko0 = (await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY })).data || {};
  const it0 = (ko0.listItem || []).filter(i => [ING.rice, ING.beef, ING.rcp].includes(i.ingredientId));
  ctx.before = Object.fromEntries([ING.rice, ING.beef, ING.rcp].map(id => { const a = it0.filter(i => i.ingredientId === id); return [id, { need: n3(Math.max(0, ...a.map(i => +i.needQuantity || 0))), draft: n3(a.reduce((s, i) => s + (+i.draftQuantity || 0), 0)), short: n3(Math.max(0, ...a.map(i => +i.shortQuantity || 0))) }]; }));
  step('wh', 'Xuất cho bếp ngay sau ra lệnh: Cần · Đã có trên phiếu · Còn thiếu + đang ở đâu', it0.map(i => `${NAME[i.ingredientId]}: cần ${n3(i.needQuantity)} · phiếu ${n3(i.draftQuantity)} · thiếu ${n3(i.shortQuantity)} (${(i.listWhere || []).map(w => w.text).join('/') || '–'})`).join(' | '),
    `${(ko0.listStore || []).length} khối kho`, it0.length >= 3 && Object.values(ctx.before).every(x => x.short > 0));

  // ================================================================== 8. Nhận hàng
  at(8, 'Việc kho hôm nay › Nhận hàng (scm-today)');
  const bd = (await C.wh.get('/PurchaseOrder/GetReceivingBundle', { supplierId: ctx.sup, date: DAY })).data || {};
  const bl = (bd.listLine || []).filter(l => (l.listPart || []).some(p => p.purchaseOrderId === ctx.poId));
  step('wh', 'Form nhận hàng theo NCC × ngày: loại hàng ghi rõ từng dòng', bl.map(l => `${NAME[l.ingredientId] || l.ingredientName}: còn ${n3(l.remaining)} · ${l.prepKindName || '–'}`).join(' | '), '',
    bl.length === 3 && bl.find(l => l.ingredientId === ING.rc)?.prepKind === 'PREP' && bl.filter(l => l.ingredientId !== ING.rc).every(l => l.prepKind === 'DRY'));
  const mk = (l, extra = {}) => {
    const parts = l.listPart.filter(p => p.purchaseOrderId === ctx.poId);
    return { ingredientId: l.ingredientId, listPurchaseOrderLineId: parts.map(p => p.purchaseOrderLineId), receivedQuantity: n3(parts.reduce((s, p) => s + Number(p.remaining ?? p.quantity ?? 0), 0) || l.remaining),
      expiryDate: null, supplierLotNumber: l.lotControl ? 'XF-' + KEY : null, temperatureC: l.tempAcceptMax != null ? l.tempAcceptMax - 1 : null, result: null, remark: TAG, warehouseId: V.warehouseId, ...extra };
  };
  const recv = (listLine, o = {}) => C.wh.json('/GoodsReceipt/CreateMany', { warehouseId: V.warehouseId, receiptDate: nowVn(), vehicleTemperatureC: bd.needsVehicleTemperature ? 3 : null, supplierInvoiceNo: null, conclude: false, shortDecision: null, listLine, ...o });
  const beefL = bl.find(l => l.ingredientId === ING.beef);
  const exp = await recv([mk(beefL, { expiryDate: addDays(today(), -1) })]);
  step('wh', 'Thử nhận thịt bò khai hạn dùng hôm qua (quá hạn)', msg(exp), '', !ok(exp));
  // NCC giao thiếu thịt bò 10 kg → chọn TỪNG MÓN: bò "Chờ giao bù" (gạo, rau cải đủ).
  const rcv = await recv(bl.map(l => l.ingredientId === ING.beef ? mk(l, { receivedQuantity: n3(Number(l.remaining) - 10), shortDecision: 'TOP_UP' }) : mk(l)));
  const receipts = rcv.data?.listReceipt || [];
  ctx.gr = receipts.map(g => ({ id: g.goodsReceipt.id, no: g.goodsReceipt.receiptNumber, status: g.goodsReceipt.status }));
  step('wh', 'Nhận 3 dòng: gạo, rau cải đủ; bò thiếu 10 kg → Chờ giao bù (lưu phiếu nhận = ghi sổ)', msg(rcv), `${ctx.gr.map(g => g.no + ' ' + g.status).join(', ')} · phiếu ca tự thêm: ${(rcv.data?.listShiftIssueNumber || []).join(', ') || '–'}`, ok(rcv) && ctx.gr.length >= 1 && ctx.gr.every(g => g.status === 'Posted'));
  const grd = ctx.gr.length ? (await C.wh.get('/GoodsReceipt/GetDetail', { id: ctx.gr[0].id })).data || {} : {};
  const grLines = [...(grd.listLine || [])];
  const rcLine = grLines.find(l => l.ingredientId === ING.rc) || {};
  step('wh', 'Hàng khô / mát vào tồn ngay; rau cải tự giao tổ sơ chế, chưa vào tồn dùng được', grLines.map(l => `${NAME[l.ingredientId] || l.ingredientName} ${n3(l.receivedQuantity)} lô ${l.lotNumber || '–'}${l.prepOrderNumber ? ' → ' + l.prepOrderNumber : ''}`).join(' | '), '', !!rcLine.prepOrderNumber);
  const qa = grd.qcInspectionId ? await C.qa.json('/QcInspection/Conclude', { id: grd.qcInspectionId, note: TAG, listLine: grLines.map(l => ({ goodsReceiptLineId: l.id, result: 'DAT', appearance: 'Đạt', packaging: 'Nguyên' })) }) : { responseCode: 200, responseMessage: 'Không cần QC' };
  step('qa', 'QA hậu kiểm phiếu nhận (Đạt)', msg(qa), '', ok(qa));
  const ko1 = (await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY })).data || {};
  const sumDraft = (k, id) => n3((k.listItem || []).filter(i => i.ingredientId === id).reduce((s, i) => s + (+i.draftQuantity || 0), 0));
  const shortOf = (k, id) => n3(Math.max(0, ...(k.listItem || []).filter(i => i.ingredientId === id).map(i => +i.shortQuantity || 0)));
  step('wh', 'Phiếu ca tự cập nhật ngay khi hàng khô / mát vào tồn (không ai bấm thêm) – rau cải chưa sơ chế thì chưa thêm', [ING.rice, ING.beef, ING.rcp].map(id => `${NAME[id]}: phiếu ${ctx.before[id].draft} → ${sumDraft(ko1, id)} · thiếu ${shortOf(ko1, id)}`).join(' | '),
    (ko1.listAutoAdded || []).map(x => x.text).join('; ').slice(0, 160), shortOf(ko1, ING.rice) === 0 && shortOf(ko1, ING.beef) === 10 && sumDraft(ko1, ING.rcp) === ctx.before[ING.rcp].draft);
  const po8 = (await C.wh.get('/PurchaseOrder/GetDetail', { id: ctx.poId })).data || {};
  const bd2 = (await C.wh.get('/PurchaseOrder/GetReceivingBundle', { supplierId: ctx.sup, date: DAY })).data || {};
  const beef2 = (bd2.listLine || []).find(l => l.ingredientId === ING.beef && (l.listPart || []).some(p => p.purchaseOrderId === ctx.poId));
  step('wh', 'Đơn mua Nhận một phần, bò còn chờ giao bù 10 kg (hàng đang về)', `${(po8.purchaseOrder || po8).statusName || (po8.purchaseOrder || po8).status} · bò còn ${n3(beef2?.remaining)}`, '', !!beef2 && n3(beef2.remaining) === 10);
  if (beef2) {
    const r2 = await recv([mk(beef2)]);
    const g2 = (r2.data?.listReceipt || []).map(g => ({ id: g.goodsReceipt.id, no: g.goodsReceipt.receiptNumber, status: g.goodsReceipt.status }));
    ctx.gr.push(...g2);
    const ko1b = (await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY })).data || {};
    step('wh', 'NCC giao bù 10 kg bò → phiếu nhận thứ hai, phiếu ca tự thêm phần còn thiếu', `${msg(r2)} · ${g2.map(g => g.no).join(', ')} · tự thêm: ${(r2.data?.listShiftIssueNumber || []).join(', ') || '–'}`, `bò: phiếu ${sumDraft(ko1, ING.beef)} → ${sumDraft(ko1b, ING.beef)} · thiếu ${shortOf(ko1b, ING.beef)}`, ok(r2) && shortOf(ko1b, ING.beef) === 0);
    const d2 = g2[0] ? (await C.wh.get('/GoodsReceipt/GetDetail', { id: g2[0].id })).data || {} : {};
    grLines.push(...(d2.listLine || []));
    if (d2.qcInspectionId) { const q2 = await C.qa.json('/QcInspection/Conclude', { id: d2.qcInspectionId, note: TAG, listLine: (d2.listLine || []).map(l => ({ goodsReceiptLineId: l.id, result: 'DAT', appearance: 'Đạt', packaging: 'Nguyên' })) }); step('qa', 'QA hậu kiểm phiếu giao bù', msg(q2), '', ok(q2)); }
  }

  // ================================================================== 9. Sơ chế
  at(9, 'Sơ chế (scm-prep)');
  const board = (await C.kit.get('/PrepOrder/GetBoard', {})).data || {};
  const allPrep = [...(board.listWaiting || []), ...(board.listWeighed || []), ...(board.listInProgress || [])];
  const prepO = allPrep.find(o => o.prepOrderNumber === rcLine.prepOrderNumber);
  if (!prepO) step('kit', 'Bảng Sơ chế có phiếu của rau cải', `không thấy ${rcLine.prepOrderNumber}`, Object.keys(board).join(','), false);
  else {
    const needP = ctx.before[ING.rcp].short;
    const outQ = n3(Math.min(Number(prepO.inputQuantity), needP + 0.5));
    ctx.prep = { id: prepO.id, no: prepO.prepOrderNumber, in: n3(prepO.inputQuantity), out: outQ };
    const so = await C.kit.json('/PrepOrder/SetOutput', { id: prepO.id, outputQuantity: outQ, isControl: false, listLine: [] });
    step('kit', `NV bếp cân sau sơ chế ${prepO.prepOrderNumber}: ${n3(prepO.inputQuantity)} kg thô → ${outQ} kg`, msg(so), '', ok(so));
    const selfPost = await C.kit.json('/PrepOrder/PostMany', { listId: [prepO.id] });
    step('kit', 'Người cân không tự nhập kho (tách nhiệm)', msg(selfPost), '', !ok(selfPost));
  }

  // ================================================================== 10. Nhập kho
  at(10, 'Việc kho hôm nay › Nhập kho');
  if (ctx.prep) {
    const pp = await C.wh.json('/PrepOrder/PostMany', { listId: [ctx.prep.id] });
    step('wh', `NV kho nhập kho ${ctx.prep.no} (mã đã sơ chế vào tồn)`, msg(pp), '', ok(pp));
  }
  const ko2 = (await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY })).data || {};
  step('wh', 'Sau nhập kho: phiếu ca tự thêm rau cải đã sơ chế, hết thiếu', `phiếu ${ctx.before[ING.rcp].draft} → ${sumDraft(ko2, ING.rcp)} · thiếu ${shortOf(ko2, ING.rcp)}`, '', shortOf(ko2, ING.rcp) === 0 && sumDraft(ko2, ING.rcp) > ctx.before[ING.rcp].draft);
  const lq = (await C.wh.get('/MaterialLot/GetLabelQueue', { tab: 'pending', keyword: 'XF' })).data || {};
  const myLots = new Set(grLines.map(l => l.lotNumber).filter(Boolean));
  const lots = (lq.listGroup || []).flatMap(g => g.listItem || []).filter(i => myLots.has(i.lotNumber) || (i.ingredientId === ING.rcp && /SC-/.test(i.lotNumber || '')));
  step('wh', 'Chờ in tem: lô mới của ngày, số tem điền sẵn = số kiện, chưa ghi "Đã in"', lots.map(i => `${i.lotNumber} ${NAME[i.ingredientId]} · ${i.suggestedCopies} tem`).join(' | ') || 'không có', '', lots.length > 0 && lots.every(i => i.suggestedCopies >= 1 && !i.labelPrintedAt));
  if (lots.length) {
    const items = lots.map(i => ({ materialLotId: i.materialLotId, copies: i.suggestedCopies, openPack: false }));
    const pr = await fetch(L.API + '/MaterialLot/PrintLabels', { method: 'POST', headers: { Authorization: 'Bearer ' + C.wh.tok, 'Content-Type': 'application/json' }, body: JSON.stringify({ listItem: items, baseUrl: FE || 'http://localhost:4200', markPrinted: false }) });
    const still = ((await C.wh.get('/MaterialLot/GetLabelQueue', { tab: 'pending', keyword: 'XF' })).data?.listGroup || []).flatMap(g => g.listItem || []).filter(i => items.some(x => x.materialLotId === i.materialLotId));
    step('wh', 'In tem (tải PDF, chưa xác nhận) → vẫn ở Chờ in', `HTTP ${pr.status} ${pr.headers.get('content-type') || ''}`, `${still.length}/${items.length} lô còn chờ`, pr.status === 200 && still.length === items.length);
    const cf = await C.wh.json('/MaterialLot/ConfirmLabelsPrinted', { listItem: items });
    const left = ((await C.wh.get('/MaterialLot/GetLabelQueue', { tab: 'pending', keyword: 'XF' })).data?.listGroup || []).flatMap(g => g.listItem || []).filter(i => items.some(x => x.materialLotId === i.materialLotId));
    step('wh', 'Xác nhận "tem đã ra đủ" → ghi Đã in', msg(cf), `${left.length} lô còn chờ`, ok(cf) && left.length === 0);
  }

  // ================================================================== 11. Xuất cho bếp theo ca
  at(11, 'Việc kho hôm nay › Xuất cho bếp (scm-today?tab=out)');
  const ko3 = (await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY })).data || {};
  const its = (ko3.listItem || []).filter(i => [ING.rice, ING.beef, ING.rcp].includes(i.ingredientId));
  step('wh', 'Theo tổng cả ca: Cần = Đã có trên phiếu, Còn thiếu 0', its.map(i => `${NAME[i.ingredientId]} (${i.warehouseName}): cần ${n3(i.needQuantity)} · phiếu ${n3(i.draftQuantity)} · thiếu ${n3(i.shortQuantity)}`).join(' | '), `${(ko3.listStore || []).length} khối kho · ${(ko3.listStore || []).map(s => s.warehouseName + ' ' + s.draftCount + ' phiếu').join(', ')}`,
    its.length >= 3 && its.every(i => +i.shortQuantity === 0));
  const scm = await C.scm.get('/WarehouseToday/GetKitchenOut', { date: DAY });
  step('scm', 'Quản lý kho xem cùng màn', msg(scm), '', ok(scm));
  const drafts = [...new Set(its.flatMap(i => (i.listDraftIssue || []).map(x => x.id)))];
  const scans = [];
  for (const id of drafts) {
    const d = (await C.wh.get('/MaterialIssue/GetDetail', { id })).data || {};
    for (const l of (d.listLine || []).filter(x => x.fresh && !x.lotConfirmed && x.lotNumber)) {
      let r = await C.wh.form('/MaterialIssue/ScanLot', { Id: id, Code: l.lotNumber });
      if (r?.data?.status === 'NEED_REASON') r = await C.wh.form('/MaterialIssue/ScanLot', { Id: id, Code: l.lotNumber, Reason: 'OTHER', ReasonNote: TAG });
      scans.push({ lot: l.lotNumber, ok: ok(r) && (!r.data?.status || r.data.status === 'OK'), m: msg(r) });
    }
  }
  step('wh', `Quét tem hàng mát / sơ chế trên ${drafts.length} phiếu ca`, scans.map(s => `${s.lot}: ${s.m}`).join(' | ') || 'không có dòng cần quét', '', scans.length > 0 && scans.every(s => s.ok));
  const noKit = await C.kit.form('/MaterialIssue/PostShift', { Tag: (ko3.listPost || [])[0]?.tag || (ko3.listStore || [])[0]?.tag || '' });
  step('kit', 'NV bếp không ghi sổ xuất kho được', msg(noKit), '', !ok(noKit));
  for (const s of (ko3.listStore || []).filter(x => x.draftCount > 0)) {
    const r = await C.wh.form('/MaterialIssue/PostShiftByWarehouse', { Tag: s.tag, WarehouseId: s.warehouseId });
    step('wh', `Ghi sổ xuất cả ca – ${s.warehouseName}`, msg(r), '', ok(r));
  }
  const ko4 = (await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY })).data || {};
  const issued = [...new Set((ko4.listItem || []).flatMap(i => [...(i.listIssuedIssue || []), ...(i.listIssue || [])].map(x => x.id || x)))].filter(Boolean);
  ctx.issue = [];
  for (const id of (issued.length ? issued : drafts)) { const d = (await C.wh.get('/MaterialIssue/GetDetail', { id })).data || {}; if (d.materialIssue) ctx.issue.push({ id, no: d.materialIssue.issueNumber, status: d.materialIssue.status }); }
  step('wh', 'Phiếu ca Đã xuất', ctx.issue.map(i => `${i.no} ${i.status}`).join(', '), (ko4.listItem || []).filter(i => [ING.rice, ING.beef, ING.rcp].includes(i.ingredientId)).map(i => `${NAME[i.ingredientId]} xuất ${n3(i.issuedQuantity)}`).join(' | '),
    ctx.issue.length > 0 && ctx.issue.every(i => i.status === 'Issued'));

  // ================================================================== 12. Bếp nhận cả ca
  at(12, 'Bếp hôm nay › Nhận hàng cả ca (prod-kitchen-today)');
  const ks = await C.kit.get('/MaterialIssue/GetKitchenShifts', { date: DAY });
  const sh = list(ks).find(s => s.canReceive);
  if (!sh) step('kit', 'Có ca chờ nhận', `${list(ks).length} ca, không ca nào chờ nhận`, msg(ks), false);
  else {
    const noWh = await C.wh.json('/MaterialIssue/KitchenReceiveShift', { date: DAY, shiftCode: sh.shiftCode, listMaterialIssueId: [], listLine: [] });
    step('wh', 'NV kho không bấm Nhận hàng thay bếp', msg(noWh), '', !ok(noWh));
    const pl12 = sh.listPending.flatMap(i => i.listLine.map(l => ({ ...l, issue: i })));
    const riceL = pl12.find(l => l.ingredientId === ING.rice || /GAO/.test(l.ingredientName || ''));
    const beefL12 = pl12.find(l => l.ingredientId === ING.beef || /BO$|BO /.test(l.ingredientName || '') && !/BOKHO/.test(l.ingredientName || ''));
    const edits = [riceL && { materialIssueLineId: riceL.materialIssueLineId, receivedQuantity: n3(riceL.issuedQuantity * 0.95) }, beefL12 && { materialIssueLineId: beefL12.materialIssueLineId, receivedQuantity: n3(beefL12.issuedQuantity * 0.99) }].filter(Boolean);
    const rc = await C.kit.json('/MaterialIssue/KitchenReceiveShift', { date: DAY, shiftCode: sh.shiftCode, listMaterialIssueId: [], listLine: edits });
    ctx.riceGot = edits[0]?.receivedQuantity;
    step('kit', `Một nút "Nhận hàng cả ca" ${sh.shiftName} – ${sh.listPending.length} phiếu, số điền sẵn; sửa gạo −5 % (${edits[0]?.receivedQuantity}), bò −1 % (${edits[1]?.receivedQuantity})`, msg(rc), `${(rc.data?.listDiff || []).length} dòng lệch phải xử lý`, ok(rc));
    const diffs = list(await C.wh.get('/MaterialIssue/GetKitchenDiffs', { fromDate: today(), onlyOpen: true })).filter(x => edits.some(e => e.materialIssueLineId === x.materialIssueLineId));
    step('wh', 'Khối Bếp nhận lệch: chỉ dòng > 2 % bắt buộc xử lý (gạo), bò −1 % trong ngưỡng', diffs.map(x => `${x.ingredientName} ${x.differencePercent}% · ${x.mustResolve ? 'phải xử lý' : 'trong ngưỡng'}`).join(', '), '',
      diffs.some(x => x.materialIssueLineId === riceL?.materialIssueLineId && x.mustResolve) && !diffs.some(x => x.materialIssueLineId === beefL12?.materialIssueLineId && x.mustResolve));
    const rd = diffs.find(x => x.materialIssueLineId === riceL?.materialIssueLineId);
    if (rd) {
      const fx = await C.wh.form('/MaterialIssue/ResolveKitchenDiff', { MaterialIssueLineId: rd.materialIssueLineId, Resolution: 'WRONG_ISSUE', Reason: TAG + ' cân lại – kho xuất dư' });
      step('wh', 'NV kho xử lý "Kho xuất sai" gạo (sửa số xuất theo số bếp nhận, phần dư về tồn – bút toán điều chỉnh, giá vốn theo)', msg(fx), '', ok(fx));
      const open = list(await C.wh.get('/MaterialIssue/GetKitchenDiffs', { fromDate: today(), onlyOpen: true })).filter(x => x.materialIssueLineId === rd.materialIssueLineId);
      step('wh', 'Sau xử lý không còn dòng lệch mở', `${open.length} dòng mở`, '', open.length === 0);
    }
    const again = await C.kith.json('/MaterialIssue/KitchenReceiveShift', { date: DAY, shiftCode: sh.shiftCode, listMaterialIssueId: [], listLine: [] });
    step('kith', 'Bếp trưởng bấm sau → báo đã nhận (tên, giờ)', msg(again), '', !ok(again) && /đã được/.test(msg(again)) && msg(again).includes(FULL.kit));
  }

  // ================================================================== 13. Nấu
  at(13, 'Bếp hôm nay › mẻ (prod-batch)');
  const bdet = async id => (await C.kit.get('/ProductionBatch/GetDetail', { id })).data || {};
  for (const b of ctx.batches) {
    const d0 = await bdet(b.id);
    const stages = (d0.listStage || d0.listRequiredStage || []).map(s => s.stageCode || s.code);
    const withStages = /bò/i.test(b.dish || '') || !!(d0.listStage || []).length;
    if (withStages) {
      const s1 = await C.kit.form('/ProductionBatch/StartStage', { Id: b.id, StageCode: 'NAU' });
      const t = await C.kit.form('/ProductionBatch/RecordCoreTemperature', { Id: b.id, TemperatureC: 76.5, DeviceCode: TAG });
      const f1 = await C.kit.form('/ProductionBatch/FinishStage', { Id: b.id, StageCode: 'NAU' });
      const fin = await C.kit.form('/ProductionBatch/Finish', { Id: b.id, ActualQuantity: 1000 });
      const out = await C.kit.form('/ProductionBatch/RecordOutput', { Id: b.id, ProducedQuantity: 1000, RejectedQuantity: 0 });
      const cs = await C.kit.form('/ProductionBatch/StartStage', { Id: b.id, StageCode: 'CHIA_SUAT' });
      const cf = await C.kit.form('/ProductionBatch/FinishStage', { Id: b.id, StageCode: 'CHIA_SUAT' });
      step('kit', `Mẻ ${b.no}: Nấu → lõi 76,5 °C → xong nấu 1000 suất → Chia suất`, [s1, t, f1, fin, out, cs, cf].map(msg).join(' / ').slice(0, 260), stages.join(','), [s1, t, f1, fin, out, cs, cf].every(ok));
    } else {
      const cp = await C.kit.json('/ProductionBatch/Complete', { id: b.id, coreTemperatureC: 82, producedQuantity: 1000, retainSample: false, note: TAG });
      step('kit', `Mẻ ${b.no}: Xong mẻ một chạm (lõi 82 °C, 1000 suất)`, msg(cp), '', ok(cp));
    }
    const sm = await C.kit.form('/ProductionBatch/RecordSampleRetained', { Id: b.id, ActualValue: TAG + ' tủ mẫu 150 g' });
    const d1 = await bdet(b.id);
    step('kit', `Lưu mẫu mẻ ${b.no}`, msg(sm), `${d1.batch?.batchNumber} · ${d1.batch?.statusName || d1.batch?.status}`, ok(sm) && /Passed|Packed/.test(d1.batch?.status || ''));
  }

  // ================================================================== 14. Đóng gói
  at(14, 'Lệnh đóng gói (log-packing-order)');
  for (const b of ctx.batches) {
    const pk = (await C.kit.get('/PackingOrder/GetByBatch', { id: b.id })).data || {};
    const po1 = (pk.listPackingOrder || [])[0]?.packingOrder;
    if (!po1) { step('kit', `Lệnh đóng gói tự sinh cho mẻ ${b.no}`, 'không có', msg(pk), false); continue; }
    const st = await C.kit.form('/PackingOrder/Start', { Id: po1.id });
    const rr = await C.kit.form('/PackingOrder/RecordResult', { Id: po1.id, PackedQuantity: po1.plannedQty, PackagingType: 'HOP_GIU_NHIET' });
    step('kit', `Đóng gói ${po1.packingOrderNumber || po1.orderNumber || ''} mẻ ${b.no}: ${po1.plannedQty} suất hộp giữ nhiệt`, `${msg(st)} / ${msg(rr)}`, '', ok(st) && ok(rr));
  }
  const pl = (await C.sal.get('/ProductionPlan/GetDetail', { id: ctx.planId })).data || {};
  step('sal', 'Kế hoạch Hoàn thành sau khi đóng gói hết', pl.productionPlan?.statusName || pl.productionPlan?.status, '', /Completed/.test(pl.productionPlan?.status || ''));

  // ================================================================== 15. Giao hàng
  at(15, 'Xếp xe (log-route) · Chuyến của tôi (log-my-trip)');
  const ready = await C.log.get('/DeliveryRoute/GetReadyOrders', { DeliveryDate: DAY });
  step('log', 'Đơn chờ xếp chuyến có đơn ngày', msg(ready), '', ok(ready) && JSON.stringify(ready).includes(ctx.orderId));
  const route = await C.log.json('/DeliveryRoute/Create', { deliveryDate: DAY, vehicleId: V.vehicleId, description: TAG, listOrderId: [ctx.orderId] });
  ctx.routeId = route.data?.route?.id; ctx.routeNo = route.data?.route?.routeNo;
  const stop = (route.data?.listStop || [])[0] || {};
  step('log', 'Lập chuyến', msg(route), ctx.routeNo || '', ok(route) && !!ctx.routeId);
  if (ctx.routeId) {
    const drvName = (await import('./roles.mjs')).ROLES.find(r => r.group === 'OPS-DRV').name;
    const emp = list(await C.log.get('/Employee/GetAllData')).find(e => (e.fullName || '').includes(drvName)); // ô Tài xế của Xếp xe đọc Employee (APP.logPick)
    const ra = emp ? await C.log.form('/DeliveryRoute/Reassign', { Id: ctx.routeId, VehicleId: V.vehicleId, DriverId: emp.id }) : { responseMessage: 'không thấy nhân viên tài xế' };
    step('log', `Gán tài xế ${drvName}`, msg(ra), '', ok(ra));
    const ld = await C.log.json('/DeliveryRoute/Load', { id: ctx.routeId, note: TAG });
    step('log', 'Xếp hàng lên xe', msg(ld), '', ok(ld));
    const pk = await C.drv.json('/DeliveryRoute/Pick', { id: ctx.routeId, totalQuantity: 1000 });
    step('drv', 'Tài xế đếm và nhận đủ 1000 suất', msg(pk), '', ok(pk));
    const dp = await C.drv.form('/DeliveryRoute/Dispatch', { Id: ctx.routeId, TemperatureC: 66, DeviceCode: TAG, Note: TAG });
    step('drv', 'Xuất bến (66 °C)', msg(dp), '', ok(dp));
    const fd = new FormData();
    fd.append('Category', 'photo'); fd.append('Resource', 'DeliveryOrder'); fd.append('RecordId', stop.deliveryOrderId);
    fd.append('File', new Blob([`%PDF-1.4\n% ${TAG} ảnh biên bản giao\n`], { type: 'application/pdf' }), `${TAG} bien ban giao ${KEY}.pdf`);
    const up = await (await fetch(L.API + '/DocumentFile/Upload', { method: 'POST', headers: { Authorization: 'Bearer ' + C.drv.tok }, body: fd })).json().catch(e => ({ responseMessage: e.message }));
    step('drv', 'Chụp ảnh biên bản giao nhận', msg(up), up.data?.id || '', ok(up));
    const dv = await C.drv.form('/DeliveryStop/Deliver', { Id: stop.id, TemperatureC: 63, DeliveredQuantity: 1000, AcceptedQuantity: 1000, ReceiverName: TAG + ' Chị Lan', PhotoUrl: 'api/DocumentFile/Download?id=' + (up.data?.id || '') });
    step('drv', 'Bàn giao 1000 / khách nhận 1000 (63 °C) + ảnh', msg(dv), dv.data?.route?.statusName || dv.data?.route?.status || '', ok(dv));
  }

  // ================================================================== 16. Thu khay
  at(16, 'Thu hồi hộp / khay (log-container-return)');
  if (stop.deliveryOrderId) {
    const ho = (await C.drv.get('/DeliveryStop/GetHandover', { id: stop.id })).data || {};
    const trays = ho.listTray || [];
    step('drv', 'Khay đang ở điểm sau khi giao', trays.map(t => `${t.label || t.packagingType}: ${t.atCustomer}`).join(', ') || 'không có', '', trays.length > 0);
    const fd2 = new FormData();
    fd2.append('Category', 'photo'); fd2.append('Resource', 'DeliveryOrder'); fd2.append('RecordId', stop.deliveryOrderId);
    fd2.append('File', new Blob([`%PDF-1.4\n% ${TAG} ảnh biên bản thu khay\n`], { type: 'application/pdf' }), `${TAG} thu khay ${KEY}.pdf`);
    const up2 = await (await fetch(L.API + '/DocumentFile/Upload', { method: 'POST', headers: { Authorization: 'Bearer ' + C.drv.tok }, body: fd2 })).json().catch(e => ({ responseMessage: e.message }));
    const ct = await C.drv.json('/DeliveryStop/CollectTrays', { id: stop.id, listReturn: trays.map(t => ({ packagingType: t.packagingType, returnedQty: t.atCustomer, damagedQty: 0 })), leaveReason: null, collectorRouteId: null, photoUrl: 'api/DocumentFile/Download?id=' + (up2.data?.id || '') });
    step('drv', 'Tài xế thu đủ khay (ảnh biên bản thu khay)', msg(ct), `ảnh: ${msg(up2)}`, ok(up2) && ok(ct));
    const ho2 = (await C.drv.get('/DeliveryStop/GetHandover', { id: stop.id })).data || {};
    const bal = await C.log.get('/PackagingLedger/GetBalance', { CustomerId: V.customerId });
    const left = (ho2.listTray || []).reduce((s2, t) => s2 + Number(t.atCustomer || 0), 0);
    step('log', 'Số khay về khớp: khay còn ở khách = 0 (sổ bao bì)', `còn ở điểm ${left} · sổ bao bì: ${JSON.stringify(bal.data || {}).slice(0, 200)}`, '', ok(bal) && left === 0);
    const rec = await C.sal.form('/OrderReconciliation/Reconcile', { OrderId: ctx.orderId, ServedQuantity: 1000, ReturnedQuantity: 0, WastedQuantity: 0, Remark: TAG });
    const cl = rec.data?.reconciliation?.id ? await C.sal.form('/OrderReconciliation/Close', { Id: rec.data.reconciliation.id, Remark: TAG }) : rec;
    step('sal', 'Đối soát đơn (phục vụ 1000) → chốt', `${msg(rec)} / ${msg(cl)}`, `${rec.data?.reconciliation?.finalAmount ?? ''}`, ok(rec) && ok(cl));
  } else skip('drv', 'Thu khay', 'Không có đơn giao');

  // ================================================================== 17. Chứng từ kế toán
  at(17, 'Chứng từ kế toán (acc-voucher)');
  const month = today().slice(0, 7);
  const nums = [...ctx.gr.map(g => g.no), ...ctx.issue.map(i => i.no)];
  const vq = async (types, q) => (await C.acc.get('/AccountingVoucher/GetMonth', { Month: month, Tab: 'all', Page: 1, Size: 200, Types: types, Q: q })).data?.listVoucher || [];
  const vPur = []; for (const g of ctx.gr) vPur.push(...(await vq('PURCHASE', g.no)));
  const vIss = (await vq('ISSUE', 'DEMO' + KEY)).concat(...await Promise.all(ctx.issue.map(i => vq('ISSUE', i.no))));
  const vs = [...new Map([...vPur, ...vIss].map(v => [v.key, v])).values()];
  step('acc', `Tháng ${month}: chứng từ Nhập mua (phiếu nhận) + Xuất NVL (phiếu xuất ca) của ngày thử lên Chứng từ kế toán`, vs.map(v => `${v.typeName} ${v.number} · ${v.statusName}${v.cause ? ' (' + v.causeName + ')' : ''} · ${v.amount ?? ''} · ${(v.listLine || []).filter(l => /DEMO/.test(l.name || '')).map(l => l.name + ' ' + l.quantity).join(', ').slice(0, 120)}`).join(' | ') || 'không thấy',
    'người nhận / người xuất: chứng từ kế toán không có cột này (xem ở Chứng từ kho – bước 18)', vPur.length > 0 && vIss.length > 0);
  ctx.vouchers = vs.map(v => ({ type: v.type, number: v.number, status: v.status, amount: v.amount, note: v.note }));

  // ================================================================== 18. Chứng từ kho – người làm
  at(18, 'Chứng từ kho (scm-docs) – người làm (XNK-1.7)');
  for (const g of ctx.gr) {
    const d = (await C.wh.get('/GoodsReceipt/GetDetail', { id: g.id })).data || {};
    const steps = (d.listActorStep || []).filter(s => s.actor);
    const hasPrep = (d.listLine || []).some(l => l.ingredientId === ING.rc);
    const need = hasPrep ? ['RECEIVED', 'STOCKED', 'PREP_WEIGHED', 'PREP_STOCKED'] : ['RECEIVED', 'STOCKED'];
    step('wh', `Phiếu nhận ${g.no}: người nhận từ NCC, nhập kho, cân sau sơ chế, nhập kho sau sơ chế`, (d.listActorStep || []).map(s => `${s.stepName || s.step}: ${nameOf(s.actor)}`).join(' | '), '',
      need.every(c => actorOk(actorOf(d.listActorStep, c))) && actorOf(d.listActorStep, 'RECEIVED')?.fullName === FULL.wh && (!hasPrep || actorOf(d.listActorStep, 'PREP_WEIGHED')?.fullName === FULL.kit));
  }
  for (const i of ctx.issue) {
    const d = (await C.wh.get('/MaterialIssue/GetDetail', { id: i.id })).data || {};
    step('wh', `Phiếu xuất ${i.no}: người xuất + bếp nhận (tên · vai trò · giờ) + số bếp nhận từng dòng`, (d.listActorStep || []).map(s => `${s.stepName || s.step}: ${nameOf(s.actor)}`).join(' | '), (d.listLine || []).map(l => `${l.ingredientName}: ${l.quantity}→${l.kitchenReceivedQuantity}`).join(', '),
      actorOk(actorOf(d.listActorStep, 'ISSUED')) && actorOf(d.listActorStep, 'KITCHEN_RECEIVED')?.fullName === FULL.kit && actorOk(actorOf(d.listActorStep, 'KITCHEN_RECEIVED')) && (d.listLine || []).every(l => l.kitchenReceivedQuantity != null));
  }
  const al = await C.wh.get('/MaterialIssue/GetActorList', { fromDate: today() });
  const mine = list(al).filter(x => ctx.issue.some(i => i.id === (x.id || x.materialIssueId)));
  step('wh', 'Danh sách phiếu xuất có cột Người làm', msg(al), mine.map(x => (x.listStep || []).map(st => `${st.stepName}: ${nameOf(st.actor)}`).join(', ')).join(' | '), ok(al) && mine.length === ctx.issue.length);

  // ================================================================== Kiểm cuối ngày
  at(19, 'Kiểm cuối ngày – tồn, giá vốn, người làm');
  for (const id of [ING.rice, ING.beef, ING.rc, ING.rcp]) {
    const lg = list(await C.scm.get('/InventoryTransaction/GetLedger', { IngredientId: id, Page: 1, PageSize: 500 }));
    const inQ = n3(lg.reduce((s, t) => s + Number(t.quantityIn || 0), 0)), outQ = n3(lg.reduce((s, t) => s + Number(t.quantityOut || 0), 0));
    const adj = lg.filter(t => /ADJUST/.test(t.transactionType || ''));
    const bal = n3(list(await C.scm.get('/InventoryBalance/GetAll', { IngredientId: id, Page: 1, PageSize: 200 })).reduce((s, b) => s + Number(b.onHandQuantity || 0), 0));
    const noActor = lg.filter(t => !t.createdByName);
    const noReason = adj.filter(t => !t.reason);
    const byType = Object.entries(lg.reduce((m, t) => { m[t.transactionType] = n3((m[t.transactionType] || 0) + Number(t.quantityIn || 0) - Number(t.quantityOut || 0)); return m; }, {})).map(([k, v]) => `${k} ${v}`).join(', ');
    step('scm', `${NAME[id]}: nhập = tồn + xuất ± điều chỉnh, mọi bút toán có người làm`, `nhập ${inQ} · xuất ${outQ} · tồn ${bal} (${byType})`, `${lg.length} bút toán · thiếu người làm ${noActor.length} · điều chỉnh không lý do ${noReason.length}`,
      n3(inQ - outQ) === bal && noActor.length === 0 && noReason.length === 0);
  }
  const ac = await C.acc.get('/ActualCost/GetList', { From: DAY, To: DAY });
  const acBy = ok(ac) ? 'acc' : 'admin';
  const ac2 = ok(ac) ? ac : await C.admin.get('/ActualCost/GetList', { From: DAY, To: DAY });
  let expCost = 0;
  for (const id of [ING.rice, ING.beef, ING.rcp]) for (const t of list(await C.scm.get('/InventoryTransaction/GetLedger', { IngredientId: id, Page: 1, PageSize: 500 })).filter(t => t.transactionType === 'ISSUE' || /MaterialIssue/i.test(t.referenceType || ''))) expCost += (Number(t.quantityOut || 0) - Number(t.quantityIn || 0)) * Number(t.unitCost || 0);
  const mat = Number(ac2.data?.breakdown?.materialCost ?? 0);
  step(acBy, 'Giá vốn mẻ (giá thành thực tế NVL của ngày) = Σ bút toán xuất × giá lô (rau cải sơ chế = giá thô × số thô ÷ số sau cân)', `NVL ${n2(mat)} · Σ phiếu xuất ${n2(expCost)}`, ok(ac) ? '' : `NV kế toán: ${msg(ac)}`, ok(ac2) && Math.abs(mat - expCost) < 1 && mat > 0);
} catch (e) {
  step('?', 'Chạy hết kịch bản', e.stack || e.message, '', false);
}

// ------------------------------------------------------------------ ảnh màn chính theo vai (--fe)
if (FE) {
  const { launch, sleep } = await import('./browser.mjs');
  const b = await launch({ fe: FE });
  at(20, 'Ảnh 1366 + 390 màn chính theo vai');
  try {
    const SHOTS = [['sal', [`crm-order-week?week=${WEEK}`, `crm-order?date=${DAY}`]], ['salh', ['scm-purchase']], ['ceo', ['wf-inbox?type=scm-pm']], ['wh', ['scm-today', `scm-today?tab=out&date=${DAY}`, 'scm-docs?tab=gr', 'scm-docs?tab=issue']],
      ['kit', ['scm-prep', `prod-kitchen-today?date=${DAY}`]], ['log', [`log-route?date=${DAY}`]], ['drv', ['log-my-trip']], ['acc', ['acc-voucher']]];
    for (const [k, screens] of SHOTS) {
      await b.login(U[k], PASS);
      for (const s of screens) for (const [w, h] of [[1366, 900], [390, 844]]) {
        await b.size(w, h); await b.go(s); await sleep(1500);
        // Việc kho hôm nay: ngày đọc từ ô chọn ngày của màn (#kwDay), không từ đường dẫn.
        if (/^scm-today\?tab=out/.test(s)) { await b.js(`(()=>{const i=document.querySelector('#kwDay');if(!i)return false;i.value=${JSON.stringify(DAY)};i.dispatchEvent(new Event('change',{bubbles:true}));return true})()`); await sleep(1800); }
        await b.shot(path.join(OUT, `${U[k]}-${s.replace(/[?=&]/g, '-')}-${w}.png`));
        const e = b.drain(), tech = await b.techText();
        step(k, `Màn ${s} ${w}`, [...e.js, ...e.http, ...tech].join(' | ') || 'sạch', '', !e.js.length && !e.http.length && !tech.length);
      }
    }
    if (ctx.gr[0]) { await b.login(U.wh, PASS); await b.size(1366, 900); await b.go('scm-gr-detail?id=' + ctx.gr[0].id); await sleep(1500); await b.shot(path.join(OUT, 'phieu-nhan-nguoi-lam-1366.png')); }
    if (ctx.issue[0]) { // chi tiết phiếu xuất = hộp thoại trong Chứng từ kho › Xuất kho
      await b.go('scm-docs?tab=issue'); await sleep(1800);
      await b.js(`(()=>{const r=[...document.querySelectorAll('#content tr, #content .card')].find(x=>x.innerText.includes(${JSON.stringify(ctx.issue[0].no)}));if(r){(r.querySelector('a,[data-open],td')||r).click();return true}return false})()`);
      await sleep(1800); await b.shot(path.join(OUT, 'phieu-xuat-nguoi-lam-1366.png'));
    }
  } catch (e) { step('?', 'Chụp ảnh', e.message, '', false); } finally { b.close(); }
}

finish();
process.exit(rows.some(r => r.res === 'LỖI') ? 1 : 0);

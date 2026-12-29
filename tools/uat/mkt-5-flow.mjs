// MKT-5 (D-227): chạy trọn luồng "Đổi menu cả khách" + "Đơn hàng cả tuần" trên DB dev, đúng vai UAT – mọi thay đổi qua API (không chèn SQL).
//   Khách [UAT-E2E] Thử Luồng 4: điểm Nhà ăn A + 4 điểm "[UAT-E2E] MKT Xưởng 2..5" (tạo nếu chưa có).
//   Trưa 100 suất T2–T6 cho 4 điểm, điểm Xưởng 5 để trống · Xưởng 4 thứ 4 có menu riêng 30 suất · Xưởng 3 đã xác nhận
//   → Xem trước / Áp dụng menu B T2–T5 (số ô xem trước = số ô áp) → Hoàn tác (trả đúng) → áp lại → tăng 120 theo menu B → Hoàn tác bị từ chối
//   → Một phần 30 suất menu D thứ 6 → tăng 120 → 90 mặc định / 30 menu D
//   → Đơn hàng cả tuần (GetWeekMeals) = Đăng ký suất tuần · Theo món = tính tay · Số mua (Kế hoạch mua tuần) = tính tay.
// Dùng: UAT_API=http://localhost:5133 node tools/uat/mkt-5-flow.mjs --yes [--week 2027-02-08] [--out kq.json]
// Mật khẩu: UAT_PASSWORD (tools/uat/uat.local.env), không in ra. Chạy lại được: đầu mỗi lần đặt lại số Trưa của các điểm.
import { APPLY, guard, token, client, need } from './lib.mjs';

const arg = (k, d) => { const i = process.argv.indexOf('--' + k); return i > 0 ? process.argv[i + 1] : d; };
const WEEK = arg('week', '2027-02-08');
const CUSTOMER = arg('customer', 'c9d9a015-2548-42ac-b84c-08df5cd899cf'); // [UAT-E2E] Thử Luồng 4 (phạm vi uat.sal-sales)
const addDays = (d, n) => new Date(Date.parse(d + 'T00:00:00Z') + n * 864e5).toISOString().slice(0, 10);
const D = i => addDays(WEEK, i); // 0 = thứ Hai
const log = (...a) => console.log(...a);
const rows = [];
const check = (name, expect, actual, pass) => { rows.push([name, String(expect), String(actual), pass ? 'ĐẠT' : 'CHƯA ĐẠT']); log(`  ${pass ? '✓' : '✗'} ${name}: ${actual}${pass ? '' : ' (kỳ vọng ' + expect + ')'}`); };
const code = r => Number(r?.responseCode ?? 0);
const day10 = x => String(x).slice(0, 10);
const timeit = async f => { const t = Date.now(); const r = await f(); return [r, Date.now() - t]; };

await guard();
if (!APPLY) { log('Chỉ thử – thêm --yes để chạy thật trên DB dev.'); process.exit(0); }
const pass = need('UAT_PASSWORD');
const as = async u => { const t = await token(u, pass); if (!t) { console.error('Không đăng nhập được ' + u); process.exit(2); } return client(t); };
const KD = await as('uat.sal-sales'), KIT = await as('uat.ops-kit-head'), SCM = await as('uat.ops-scm-head');

// ---------- 1. Điểm giao
log(`\n== 1. Điểm giao khách ${CUSTOMER.slice(0, 8)} · tuần ${WEEK}`);
const locs = (await KD.get('/CustomerDeliveryLocation/GetAll', { CustomerId: CUSTOMER, PageSize: 100 })).listData || [];
for (const n of [2, 3, 4, 5]) {
  const name = `[UAT-E2E] MKT Xưởng ${n}`;
  if (locs.some(l => l.name === name)) continue;
  const base = locs.find(l => l.contactName) || {};
  const r = await KD.form('/CustomerDeliveryLocation/Insert', { CustomerId: CUSTOMER, Name: name, Address: '[UAT-E2E] KCN thử MKT', ContactName: base.contactName, ContactPhone: base.contactPhone, Status: 'Active' });
  log(`  + tạo ${name}: ${r.responseMessage}`);
}
const ov0 = async () => (await KD.get('/Order/GetWeekOverview', { WeekStart: WEEK })).data;
let ov = await ov0();
const cus = () => (ov.listCustomer || []).find(c => c.customerId === CUSTOMER);
const P = {};
for (const p of cus().listPoint) {
  const m = /Xưởng (\d)/.exec(p.locationName || '');
  P[m ? 'X' + m[1] : 'A'] = p.deliveryLocationId;
}
log('  điểm:', Object.keys(P).join(', '));
check('Khách có 5 điểm giao', 5, Object.keys(P).length, Object.keys(P).length === 5);

const getWeek = async loc => (await KD.get('/Order/GetWeek', { CustomerId: CUSTOMER, DeliveryLocationId: loc, WeekStart: WEEK })).data;
const trua = w => (w.listRow || []).filter(r => r.mealType === 'TRUA');
// Số theo menu: { 'DEF' | setId : [7 số] } (option mặc định = DEF)
const bySet = w => { const o = {}; for (const r of trua(w)) r.listCell.forEach((c, i) => { const q = Number(c.quantity || 0); if (!q) return; const k = r.isDefault ? 'DEF' : (c.setId || 'LC' + r.menuOptionNo); (o[k] ||= [0, 0, 0, 0, 0, 0, 0])[i] += q; }); return o; };
const total = (w, i) => trua(w).reduce((s, r) => s + Number(r.listCell[i].quantity || 0), 0);
const snap = async () => { const o = {}; for (const [k, loc] of Object.entries(P)) o[k] = bySet(await getWeek(loc)); return JSON.stringify(o); };

// ---------- 2. Đặt lại số Trưa
log('\n== 2. Đặt lại: Trưa 100 T2–T6 cho A, X2, X3, X4 · X5 trống');
const w0 = await getWeek(P.A);
const MEAL = trua(w0)[0]?.contractMealId;
for (const [k, loc] of Object.entries(P)) {
  const w = await getWeek(loc);
  const listCell = [];
  for (const r of trua(w)) for (let i = 0; i < 7; i++) listCell.push({ mealDate: D(i), contractMealId: r.contractMealId, menuOptionNo: r.menuOptionNo, quantity: r.isDefault && k !== 'X5' && i < 5 ? 100 : 0 });
  if (!trua(w).length) for (let i = 0; i < 7; i++) listCell.push({ mealDate: D(i), contractMealId: MEAL, menuOptionNo: 1, quantity: k !== 'X5' && i < 5 ? 100 : 0 });
  const r = await KD.json('/Order/SaveWeek', { customerId: CUSTOMER, deliveryLocationId: loc, weekStart: WEEK, listCell });
  if (code(r) !== 200) log(`  ! SaveWeek ${k}: ${r.responseMessage}`);
}
// Menu chọn được (không vượt FC, chưa dùng cùng ngày)
const meta = (await KD.json('/Order/PreviewChangeMenu', { customerId: CUSTOMER, weekStart: WEEK, mealType: 'TRUA' })).data;
const defaults = new Set(meta.listDay.map(d => d.defaultSetId));
const sets = meta.listSet.filter(s => !s.over && !s.usedSameDay && !defaults.has(s.setId));
const [B, C, Dm] = sets;
log(`  menu B = ${B?.name} · C = ${C?.name} · D = ${Dm?.name} (FC ${B?.fcPct}% / ${C?.fcPct}% / ${Dm?.fcPct}%)`);
// X4 thứ 4: menu riêng C 30 suất
let r = await KD.json('/Order/SaveWeekSet', { customerId: CUSTOMER, deliveryLocationId: P.X4, mealDate: D(2), contractMealId: MEAL, setId: C.setId, quantity: 30 });
check('X4 thứ 4 có menu riêng C 30 suất', 200, `${code(r)} ${r.responseMessage}`, code(r) === 200);
// X3 xác nhận (KD xác nhận thay khách)
r = await KD.json('/Order/ConfirmWeekPoints', { weekStart: WEEK, channel: 'PHONE', listDeliveryLocationId: [P.X3] });
log(`  xác nhận X3: ${r.responseMessage}`);
ov = await ov0();
const pt = k => cus().listPoint.find(p => p.deliveryLocationId === P[k]);
const totals0 = Object.fromEntries(Object.keys(P).map(k => [k, Number(pt(k).totalWeek || 0)]));
const status0 = Object.fromEntries(Object.keys(P).map(k => [k, pt(k).status || pt(k).weekStatus || '']));
log('  tổng tuần:', JSON.stringify(totals0), '· trạng thái:', JSON.stringify(status0));
const before = await snap();

// ---------- 3. Xem trước = Áp dụng (menu B T2–T5, mọi điểm)
log('\n== 3. Xem trước / Áp dụng menu B thứ 2–5, mọi điểm');
const reqB = { customerId: CUSTOMER, weekStart: WEEK, mealType: 'TRUA', mode: 'ALL', listDay: [0, 1, 2, 3].map(i => ({ mealDate: D(i), setId: B.setId })), listLocationId: [], overwrite: false };
const [pv, msPv] = await timeit(() => KD.json('/Order/PreviewChangeMenu', reqB));
const pvd = pv.data;
log(`  xem trước: ${pvd.changeCount} ô đổi · ${pvd.skipCount} ô bỏ qua · ${msPv} ms`);
const skips = pvd.listCell.filter(c => !c.ok).map(c => `${Object.keys(P).find(k => P[k] === c.deliveryLocationId)} ${day10(c.mealDate)}: ${c.reason}`);
log('  bỏ qua:', skips.join(' | '));
check('Xem trước: X5 (chưa có số) bỏ qua', 'X5 không có ô đổi', pvd.listCell.filter(c => c.deliveryLocationId === P.X5 && c.ok).length + ' ô', !pvd.listCell.some(c => c.deliveryLocationId === P.X5 && c.ok));
check('Xem trước: X4 thứ 4 (menu riêng) giữ nguyên', 'bỏ qua', (pvd.listCell.find(c => c.deliveryLocationId === P.X4 && day10(c.mealDate) === D(2)) || {}).reason || 'đổi', pvd.listCell.some(c => c.deliveryLocationId === P.X4 && day10(c.mealDate) === D(2) && !c.ok));
check('Xem trước: số ô đổi = 4 điểm × 4 ngày − 1', 15, pvd.changeCount, pvd.changeCount === 15);
const [ap, msAp] = await timeit(() => KD.json('/Order/ApplyChangeMenu', reqB));
const apd = ap.data || {};
log(`  áp dụng: ${ap.responseMessage} · ${msAp} ms`);
check('Áp dụng: số ô đã đổi = số ô xem trước', pvd.changeCount, apd.appliedCount, apd.appliedCount === pvd.changeCount && !apd.failedCount);
const keyOk = c => `${c.deliveryLocationId}|${day10(c.mealDate)}|${c.ok}`;
check('Áp dụng: từng ô trùng xem trước', 'trùng', (apd.listCell || []).map(keyOk).sort().join() === pvd.listCell.map(keyOk).sort().join() ? 'trùng' : 'lệch', (apd.listCell || []).map(keyOk).sort().join() === pvd.listCell.map(keyOk).sort().join());
const wA = bySet(await getWeek(P.A)), wX4 = bySet(await getWeek(P.X4));
check('A thứ 2: 100 suất theo menu B, mặc định 0', 'B 100 / mặc định 0', `B ${wA[B.setId]?.[0]} / mặc định ${wA.DEF?.[0]}`, wA[B.setId]?.[0] === 100 && !wA.DEF?.[0]);
check('X4 thứ 4: menu riêng C 30 giữ nguyên', 'C 30', `C ${wX4[C.setId]?.[2]}`, wX4[C.setId]?.[2] === 30);
ov = await ov0();
const totals1 = Object.fromEntries(Object.keys(P).map(k => [k, Number(pt(k).totalWeek || 0)]));
check('Tổng suất từng điểm không đổi', JSON.stringify(totals0), JSON.stringify(totals1), JSON.stringify(totals0) === JSON.stringify(totals1));
const status1 = Object.fromEntries(Object.keys(P).map(k => [k, pt(k).status || pt(k).weekStatus || '']));
check('Trạng thái điểm không đổi (X3 vẫn đã xác nhận)', JSON.stringify(status0), JSON.stringify(status1), JSON.stringify(status0) === JSON.stringify(status1));
const ap2 = await KD.json('/Order/ApplyChangeMenu', reqB);
check('Bấm Áp dụng lần 2: không đổi thêm', 0, ap2.data?.appliedCount ?? ap2.responseMessage, (ap2.data?.appliedCount ?? 0) === 0);
const tasks = (await KD.get('/MyTask/GetMine')).data?.listTask || [];
const notify = tasks.filter(t => t.kind === 'MENU_CHANGE_NOTIFY' && t.customerId === CUSTOMER);
check('Một việc nhắc Kinh doanh báo khách (có điểm đã xác nhận)', 1, `${notify.length} · ${notify[0]?.title || ''}`, notify.length === 1);

// ---------- 4. Hoàn tác trả đúng
log('\n== 4. Hoàn tác');
const last = ((await KD.get('/Order/GetChangeMenuLast', { CustomerId: CUSTOMER, WeekStart: WEEK })).listData || [])[0];
check('Dải Hoàn tác: lần đổi gần nhất', pvd.changeCount + ' ô', (last?.cellCount ?? '?') + ' ô', last?.cellCount === pvd.changeCount);
r = await KD.form('/Order/UndoChangeMenu', { batchId: last?.batchId || apd.batchId });
log(`  ${r.responseMessage}`);
const afterUndo = await snap();
check('Hoàn tác: menu trả đúng như trước khi đổi', 'trùng', afterUndo === before ? 'trùng' : 'lệch', afterUndo === before);

// ---------- 5. Áp lại, tăng 120 theo menu B, Hoàn tác bị từ chối
log('\n== 5. Áp lại → tăng X2 thứ 2 lên 120 → Hoàn tác');
const ap3 = await KD.json('/Order/ApplyChangeMenu', reqB);
check('Áp lại: cùng số ô', pvd.changeCount, ap3.data?.appliedCount, ap3.data?.appliedCount === pvd.changeCount);
r = await KD.json('/Order/SaveWeek', { customerId: CUSTOMER, deliveryLocationId: P.X2, weekStart: WEEK, listMealTotal: [{ mealDate: D(0), contractMealId: MEAL, quantity: 120 }] });
const wX2 = bySet(await getWeek(P.X2));
check('Đổi toàn bộ rồi tăng 100 → 120: theo menu B', 'B 120 / mặc định 0', `B ${wX2[B.setId]?.[0]} / mặc định ${wX2.DEF?.[0] || 0}`, wX2[B.setId]?.[0] === 120 && !wX2.DEF?.[0]);
r = await KD.form('/Order/UndoChangeMenu', { batchId: ap3.data?.batchId });
check('Hoàn tác sau khi có người sửa: bị từ chối', 'từ chối', `${code(r)} ${r.responseMessage}`, code(r) === 400);

// ---------- 6. Một phần 30 suất menu D thứ 6 ở X2, tăng 120
log('\n== 6. Một phần: X2 thứ 6, 30 suất menu D → tăng 120');
const reqD = { customerId: CUSTOMER, weekStart: WEEK, mealType: 'TRUA', mode: 'PART', listDay: [{ mealDate: D(4), setId: Dm.setId }], listLocationId: [P.X2], listPart: [{ deliveryLocationId: P.X2, quantity: 30 }], overwrite: false };
r = await KD.json('/Order/ApplyChangeMenu', reqD);
let wX2b = bySet(await getWeek(P.X2));
check('Một phần 30/100: mặc định 70 / D 30', '70 / 30', `${wX2b.DEF?.[4]} / ${wX2b[Dm.setId]?.[4]}`, wX2b.DEF?.[4] === 70 && wX2b[Dm.setId]?.[4] === 30);
r = await KD.json('/Order/SaveWeek', { customerId: CUSTOMER, deliveryLocationId: P.X2, weekStart: WEEK, listMealTotal: [{ mealDate: D(4), contractMealId: MEAL, quantity: 120 }] });
wX2b = bySet(await getWeek(P.X2));
check('Rồi tăng 120: mặc định 90 / D 30', '90 / 30', `${wX2b.DEF?.[4]} / ${wX2b[Dm.setId]?.[4]}`, wX2b.DEF?.[4] === 90 && wX2b[Dm.setId]?.[4] === 30);

// ---------- 7. Đơn hàng cả tuần = Đăng ký suất tuần = các ngày
log('\n== 7. Đơn hàng cả tuần (GetWeekMeals)');
ov = await ov0();
const ovTotal = (ov.listCustomer || []).reduce((a, x) => a + x.listPoint.reduce((b, p) => b + Number(p.totalWeek || 0), 0), 0);
const [wm, msWm] = await timeit(() => KIT.get('/Order/GetWeekMeals', { WeekStart: WEEK }));
const wmd = wm.data || {};
log(`  Bếp trưởng xem tuần: ${code(wm)} · ${msWm} ms · tổng ${wmd.totalPortions} · khách ${wmd.customerCount} · điểm ${wmd.pointCount}`);
check('Tổng tuần = Đăng ký suất tuần', ovTotal, wmd.totalPortions, Number(wmd.totalPortions) === ovTotal);
const cusTotal = cus().listPoint.reduce((b, p) => b + Number(p.totalWeek || 0), 0);
const wmc = (await KIT.get('/Order/GetWeekMeals', { WeekStart: WEEK, CustomerId: CUSTOMER })).data || {};
check('Lọc khách: tổng = tổng khách ở Đăng ký suất tuần', cusTotal, wmc.totalPortions, Number(wmc.totalPortions) === cusTotal);
let sumDays = 0;
for (let i = 0; i < 7; i++) for (const m of wmd.listMeal || []) sumDays += Number(m.listDay?.[i]?.total || 0);
check('Tổng tuần = cộng các ngày', wmd.totalPortions, sumDays, sumDays === Number(wmd.totalPortions));
// Theo món (khách này) = tính tay: món của menu ô × số suất
const hand = new Map();
const dishName = new Map();
for (const [k, loc] of Object.entries(P)) {
  const w = await getWeek(loc);
  for (const row of (w.listRow || [])) row.listCell.forEach((c, i) => {
    const q = Number(c.quantity || 0); if (!q) return;
    for (const n of String(c.dishText || '').split(' · ').map(s => s.trim()).filter(Boolean)) {
      const key = n + '|' + i; hand.set(key, (hand.get(key) || 0) + q);
    }
  });
}
let dSame = 0, dDiff = [];
const machine = new Map();
for (const g of wmc.listDishGroup || []) for (const d of g.listDish || []) d.listQuantity.forEach((q, i) => { if (Number(q)) machine.set((d.dishName || d.name) + '|' + i, Number(q)); });
for (const [key, q] of hand) { if (machine.get(key) === q) dSame++; else dDiff.push(`${key}: máy ${machine.get(key) || 0} / tay ${q}`); }
for (const [key, q] of machine) if (!hand.has(key)) dDiff.push(`${key}: máy ${q} / tay 0`);
check('Theo món = món × suất tính tay (khách thử)', `${hand.size} món-ngày khớp`, `${dSame} khớp, ${dDiff.length} lệch ${dDiff.slice(0, 3).join('; ')}`, dDiff.length === 0 && dSame === hand.size);
const kpiNoDish = Number(wmd.noDishMeals || 0);
log(`  bữa có suất chưa có món: ${kpiNoDish} (${wmd.noDishText || ''})`);
// Lọc chỉ suất bổ sung / chỉ khách đổi menu
const wmx = (await KIT.get('/Order/GetWeekMeals', { WeekStart: WEEK, OnlyExtra: true })).data || {};
log(`  lọc chỉ menu khác mặc định: tổng ${wmx.totalPortions}`);
// Quyền: COO / Mua hàng xem được; Xuất Excel
const xlsx = async u => { const t = await token(u, pass); const t0 = Date.now(); const res = await fetch((process.env.UAT_API || 'http://localhost:5125').replace(/\/+$/, '') + `/api/Order/ExportWeekMeals?WeekStart=${WEEK}`, { headers: { Authorization: 'Bearer ' + t } }); return { s: res.status, n: (await res.arrayBuffer()).byteLength, ct: res.headers.get('content-type') || '', ms: Date.now() - t0 }; };
for (const u of ['uat.sal-sales', 'uat.fin-acc', 'uat.ops-kit-head']) {
  const x = await xlsx(u); const want = u === 'uat.ops-kit-head' ? 403 : 200;
  check(`Xuất Excel 3 sheet – ${u} (${want === 200 ? 'có quyền Xuất' : 'chỉ Xem'})`, want, `${x.s} ${x.n} byte ${x.ms} ms`, x.s === want && (want !== 200 || /sheet/.test(x.ct)));
}
const SC = await SCM.get('/Order/GetWeekMeals', { WeekStart: WEEK });
check('Mua hàng xem được tuần', 200, code(SC), code(SC) === 200);
{ const t = await token('uat.ops-kit', pass); const res = await fetch((process.env.UAT_API || 'http://localhost:5125').replace(/\/+$/, '') + '/api/Order/GetWeekMeals?WeekStart=' + WEEK, { headers: { Authorization: 'Bearer ' + t } }); check('Nhân viên bếp (không có quyền crm-order) bị chặn', 403, res.status, res.status === 403); }

// ---------- 8. Số mua = tính tay (mọi khách có số tuần này)
log('\n== 8. Số mua (Kế hoạch mua tuần) so với tính tay');
const DISH_BY_NAME = new Map();
{ const rr = await KD.get('/Dish/GetAllData'); for (const d of (rr.listData || rr.data || [])) if (!DISH_BY_NAME.has(d.name || d.dishName)) DISH_BY_NAME.set(d.name || d.dishName, d.id); }
const portions = Array.from({ length: 7 }, () => new Map()); // ngày → dishId → suất
for (const c of ov.listCustomer || []) for (const p of c.listPoint) {
  if (!Number(p.totalWeek)) continue;
  const w = (await KD.get('/Order/GetWeek', { CustomerId: c.customerId, DeliveryLocationId: p.deliveryLocationId, WeekStart: WEEK })).data;
  for (const row of (w?.listRow || [])) row.listCell.forEach((cell, i) => {
    const q = Number(cell.quantity || 0); if (!q) return;
    for (const n of String(cell.dishText || '').split(' · ').map(s => s.trim()).filter(Boolean)) { const id = DISH_BY_NAME.get(n); if (id) portions[i].set(id, (portions[i].get(id) || 0) + q); }
  });
}
const ingCache = new Map(), recCache = new Map();
const ingOf = async id => { if (!ingCache.has(id)) ingCache.set(id, (await SCM.get('/Ingredient/GetById', { id })).data || null); return ingCache.get(id); };
const recOf = async id => { if (!recCache.has(id)) { const vs = (await KD.get('/Recipe/GetByDishId', { dishId: id })).listData || []; recCache.set(id, vs.find(x => x.recipe?.status === 'Locked' && x.recipe?.isActive !== false) || vs.find(x => x.recipe?.status === 'Locked') || null); } return recCache.get(id); };
const [hz, msHz] = await timeit(() => SCM.get('/PurchasePlan/GetWeekPlan', { FromDate: WEEK, Days: 7 }));
const table = [];
for (let i = 0; i < 5; i++) {
  const date = D(i), handI = new Map();
  for (const [dishId, q] of portions[i]) {
    const v = await recOf(dishId);
    for (const l of (v?.listLine || []).filter(l => !l.isDeleted)) {
      const pct = x => (x > 0 && x < 100 ? x : 0) / 100;
      const ing = await ingOf(l.ingredientId);
      const prep = l.wastePercent ?? ing?.standardWastePercent;
      const gross = q * Number(l.quantity || 0) / Number(v.recipe.yieldQuantity || 1) / (1 - pct(l.expectedWasteRate)) / (1 - pct(prep));
      const buyId = ing?.sourceIngredientId || l.ingredientId;
      handI.set(buyId, (handI.get(buyId) || 0) + gross);
    }
  }
  let same = 0; const diff = []; const seen = new Set();
  for (const it of hz.data?.listRow || []) {
    const c = (it.listCell || []).find(x => day10(x.date) === date); if (!c || !c.need) continue;
    seen.add(it.ingredientId);
    const h = handI.get(it.ingredientId) || 0;
    if (Math.abs(h - c.need) <= Math.max(0.01, c.need * 0.001)) same++; else diff.push(`${it.ingredientName}: máy ${c.need} / tay ${h.toFixed(3)}`);
  }
  for (const [id, h] of handI) if (!seen.has(id) && h > 0.0005) diff.push(`(thiếu dòng mua) ${id.slice(0, 8)}: tay ${h.toFixed(3)}`);
  table.push({ date, ingredients: handI.size, same, diff });
  log(`  ${date}: nguyên liệu khớp ${same}/${handI.size}${diff.length ? ' · lệch ' + diff.length + ': ' + diff.slice(0, 3).join('; ') : ''}`);
}
check('Số mua T2–T6 = tính tay', 'không lệch', table.map(t => `${t.date.slice(5)} ${t.same}/${t.ingredients}`).join(' · '), table.every(t => !t.diff.length));

// ---------- 9. Tốc độ (136 điểm × 7 ngày)
log('\n== 9. Tốc độ');
const pts = (ov.listCustomer || []).reduce((a, x) => a + x.listPoint.length, 0);
const tWm = [], tPv = [];
for (let k = 0; k < 3; k++) { tWm.push((await timeit(() => KD.get('/Order/GetWeekMeals', { WeekStart: WEEK })))[1]); tPv.push((await timeit(() => KD.json('/Order/PreviewChangeMenu', reqB)))[1]); }
check(`Bảng tuần ${pts} điểm × 7 ngày ≤ 2 s`, '≤ 2000 ms', tWm.join(' / ') + ' ms', Math.max(...tWm) <= 2000);
check('Xem trước đổi menu ≤ 2 s', '≤ 2000 ms', tPv.join(' / ') + ' ms', Math.max(...tPv) <= 2000);
log(`  Kế hoạch mua tuần: ${msHz} ms`);

const fs = await import('node:fs');
const out = arg('out');
if (out) fs.writeFileSync(out, JSON.stringify({ week: WEEK, sets: { B: B.name, C: C.name, D: Dm.name }, rows, table, timing: { preview: msPv, apply: msAp, weekMeals: tWm, previewRuns: tPv, purchase: msHz } }, null, 2));
const bad = rows.filter(x => x[3] !== 'ĐẠT');
log(`\n== MKT-5: ${rows.length - bad.length}/${rows.length} mục đạt`);
if (bad.length) process.exitCode = 1;

// TDM-6 (D-224): thử trọn một tuần trên DB dev cho CẢ HAI kiểu lập, đúng vai UAT – mọi thay đổi qua API (không chèn SQL).
//   Tuần A (Theo menu) và tuần B (Chọn từng món): KD lập → Không phục vụ Tối thứ 4 + để trống Tối thứ 6 → gửi duyệt (đã xem cảnh báo)
//   → COO duyệt & công bố → KD đăng ký suất cho khách [DEMO] → đổi món / đổi cả menu / bổ sung món (COO duyệt) → suất tăng sau khi đổi
//   → bảng số mua (MaterialRequirement/GetHorizon) · số nấu (món × suất sau đổi) · số giao (tin báo khách) so với số tính tay.
//   Chuỗi mua → nhận hàng → kho → nấu → giao → đối soát chạy bằng full-flow (tools/seed-demo) – cùng hàm tính nhu cầu.
// Dùng: UAT_API=http://localhost:5131 node tools/uat/tdm-6-week.mjs [--yes] [--a 2027-12-06] [--b 2027-12-13] [--customer <id>]
// Mật khẩu: UAT_PASSWORD (tools/uat/uat.local.env), không in ra.
import { API, APPLY, guard, token, client, ok, need } from './lib.mjs';

const arg = (k, d) => { const i = process.argv.indexOf('--' + k); return i > 0 ? process.argv[i + 1] : d; };
const WEEK_A = arg('a', '2027-12-06'), WEEK_B = arg('b', '2027-12-13');
const CUSTOMER = arg('customer', 'c9d9a015-2548-42ac-b84c-08df5cd899cf'); // [UAT-E2E] Thử Luồng 4 – Nhà ăn A (Trưa · Tối), trong phạm vi uat.sal-sales
const addDays = (d, n) => new Date(Date.parse(d + 'T00:00:00Z') + n * 864e5).toISOString().slice(0, 10);
const log = (...a) => console.log(...a);
const rows = [];   // bảng kiểm: [mục, kỳ vọng, thực tế, đạt]
const check = (name, expect, actual, pass) => { rows.push([name, String(expect), String(actual), pass ? 'ĐẠT' : 'CHƯA ĐẠT']); log(`  ${pass ? '✓' : '✗'} ${name}: ${actual}${pass ? '' : ' (kỳ vọng ' + expect + ')'}`); };
const code = r => Number(r?.responseCode ?? r?.status ?? 0);
const msg = r => (r && (r.responseMessage || '')) + (r && r.data && typeof r.data === 'object' && r.data.listError ? ' ' + JSON.stringify(r.data.listError) : '');

await guard();
if (!APPLY) { log('Chỉ thử – thêm --yes để chạy thật trên DB dev.'); process.exit(0); }
const pass = need('UAT_PASSWORD');
const as = async u => { const t = await token(u, pass); if (!t) { console.error('Không đăng nhập được ' + u); process.exit(2); } return client(t); };
const KD = await as('uat.sal-sales'), COO = await as('uat.coo'), KIT = await as('uat.ops-kit-head'), SCM = await as('uat.ops-scm-head'), WH = await as('uat.ops-wh');

// Điểm giao + suất hợp đồng của khách [DEMO].
const ov = (await KD.get('/Order/GetWeekOverview', { weekStart: WEEK_A })).data;
const cus = (ov?.listCustomer || []).find(c => c.customerId === CUSTOMER);
if (!cus) { console.error('Không thấy khách ' + CUSTOMER + ' ở Đăng ký suất tuần'); process.exit(2); }
const LOC = cus.listPoint[0].deliveryLocationId;
log(`Khách: ${cus.customerName} · điểm giao ${cus.listPoint[0].locationName}`);

const DISH_BY_NAME = new Map();
{ const r = await KD.get('/Dish/GetAllData'); for (const d of (r.listData || r.data || [])) if (!DISH_BY_NAME.has(d.name || d.dishName)) DISH_BY_NAME.set(d.name || d.dishName, d.id); }
const week = async (c, wk) => (await c.get('/Menu/GetWeek', { WeekStart: wk })).data;
const orderWeek = async wk => (await KD.get('/Order/GetWeek', { customerId: CUSTOMER, deliveryLocationId: LOC, weekStart: wk })).data;
const mealRow = (w, meal) => (w.listRow || []).find(r => r.mealType === meal && (r.menuOptionNo || 1) === 1);
/** Món của ô (cả 2 kiểu lập): danh sách { dishId, dishName } của bữa / ngày (lựa chọn 1). */
const dishesOf = (w, meal, day) => {
  if (w.buildMode === 'MON') {
    const out = [];
    for (const m of (w.listMeal || []).filter(x => x.mealType === meal)) for (const o of (m.listOption || []).filter(o => o.optionNo === 1)) for (const r of o.listRow || []) { const c = (r.listCell || [])[day - 1]; if (c && c.dishId) out.push({ dishId: c.dishId, dishName: c.dishName, categoryId: r.categoryId, categoryName: r.categoryName, slot: r.slot ?? 0 }); }
    return out;
  }
  const c = (w.listSetCell || []).find(x => x.mealType === meal && x.day === day);
  // Ô đã đổi món: API trả changedDishName (không có id) → tra id món mới theo tên trong danh mục món (DISH_BY_NAME nạp lúc đầu).
  return c ? c.listDish.map(x => ({ dishId: (x.changedDishName && DISH_BY_NAME.get(x.changedDishName)) || x.changedDishId || x.dishId, dishName: x.changedDishName || x.dishName, categoryId: x.categoryId, categoryName: x.categoryName })) : [];
};

async function buildWeek(wk, mode) {
  log(`\n== Tuần ${wk} – kiểu ${mode === 'MENU' ? 'Theo menu' : 'Chọn từng món'}`);
  let w = await week(KD, wk);
  if (!w?.menuId) {
    const r = await KD.form('/Menu/CreateWeek', { WeekStart: wk, Mode: mode === 'MENU' ? 'SUGGEST' : 'DISH' });
    check(`${wk}: KD tạo tuần`, 200, r.responseCode + ' ' + msg(r), ok(r));
    w = await week(KD, wk);
    if (mode === 'MON') {
      const g = await KD.form('/Menu/SuggestWeek', { Id: w.menuId });
      check(`${wk}: Hệ thống gợi ý cả tuần (từng món)`, 200, g.responseCode + ' ' + msg(g), ok(g));
      w = await week(KD, wk);
    }
  } else log('  (tuần đã có – dùng lại)');
  check(`${wk}: kiểu lập`, mode, w.buildMode, w.buildMode === mode);
  if (w.weekState === 'DRAFT') {
    // Bếp không lập được thực đơn (AC 12: chỉ KD, Bếp trưởng, COO, CEO) – uat.ops-wh là kho.
    const deny = await WH.form('/Menu/SetNoServe', { Id: w.menuId, Day: 3, MealType: 'TOI', NoServe: true });
    check(`${wk}: Kho đặt Không phục vụ → bị chặn`, '403', code(deny), code(deny) === 403);
    const ns = await KD.form('/Menu/SetNoServe', { Id: w.menuId, Day: 3, MealType: 'TOI', NoServe: true });
    check(`${wk}: Tối T4 Không phục vụ`, 200, ns.responseCode + ' ' + msg(ns), ok(ns));
    // Bữa chưa có món: Tối T6 để trống.
    if (mode === 'MENU') {
      const r = await KD.json('/Menu/SetCell', { menuId: w.menuId, mealType: 'TOI', day: 5, setId: null });
      check(`${wk}: Tối T6 bỏ menu (bữa chưa có món)`, 200, r.responseCode + ' ' + msg(r), ok(r));
    } else {
      w = await week(KD, wk);
      let n = 0;
      for (const m of (w.listMeal || []).filter(x => x.mealType === 'TOI')) for (const o of m.listOption || []) for (const r of o.listRow || []) {
        const c = (r.listCell || [])[4]; if (!c || !c.dishId) continue;
        const x = await KD.json('/Menu/SaveCell', { menuId: w.menuId, mealType: 'TOI', optionNo: o.optionNo, categoryId: r.categoryId, day: 5, slot: r.slot ?? 0, dishId: null }); if (ok(x)) n++; else log('   ! ' + msg(x));
      }
      check(`${wk}: Tối T6 xóa món (bữa chưa có món)`, '> 0 ô', n + ' ô', n > 0);
      // AC 6: Trưa T3 hai món chính (dòng món chính thứ 2).
      w = await week(KD, wk);
      const main = (w.listMeal.find(x => x.mealType === 'TRUA').listOption[0].listRow || []).filter(r => /chính/i.test(r.categoryName || ''));
      const used = new Set(dishesOf(w, 'TRUA', 2).map(d => d.dishId));
      // dòng món chính thứ 2: dòng trống có sẵn, hoặc slot mới (dòng thêm trống chỉ có ở giao diện).
      const empty = main.find(r => !(r.listCell[1] || {}).dishId) || (main.length && main.length < (main[0].max || 1) ? { categoryId: main[0].categoryId, slot: Math.max(...main.map(r => r.slot || 0)) + 1 } : null);
      if (empty) {
        const sug = await KD.get('/Menu/SuggestDish', { MenuId: w.menuId, WeekStart: wk, MealType: 'TRUA', OptionNo: 1, CategoryId: empty.categoryId, Day: 2, Limit: 20 });
        const pick = (sug.listData || []).find(s => s.hasRecipe && !used.has(s.dishId));
        const r = pick ? await KD.json('/Menu/SaveCell', { menuId: w.menuId, mealType: 'TRUA', optionNo: 1, categoryId: empty.categoryId, day: 2, slot: empty.slot ?? 0, dishId: pick.dishId }) : { responseCode: 0, responseMessage: 'không có món gợi ý' };
        check(`${wk}: Trưa T3 thêm món chính thứ 2`, 200, r.responseCode + ' ' + (pick?.dishName || '') + ' ' + msg(r), ok(r));
      } else log('  (Trưa T3 đã có 2 món chính)');
    }
    w = await week(KD, wk);
    const warn = (w.listWarn || []).map(x => x.kind).filter(Boolean);
    log('  cảnh báo tuần:', [...new Set(warn)].join(', ') || '–');
    const noSeen = await KD.form('/Menu/SubmitWeek', { Id: w.menuId });
    if ((w.listWarn || []).length) check(`${wk}: gửi duyệt khi chưa tích "đã xem" → chặn`, 400, noSeen.responseCode, Number(noSeen.responseCode) === 400);
    const sub = ok(noSeen) ? noSeen : await KD.form('/Menu/SubmitWeek', { Id: w.menuId, Seen: true, Note: '[UAT TDM-6] gửi duyệt' });
    check(`${wk}: KD gửi duyệt`, 200, sub.responseCode + ' ' + msg(sub), ok(sub));
    w = await week(KD, wk);
  }
  if (w.weekState === 'SUBMITTED') {
    const self = await KD.form('/Menu/ApprovePublish', { Id: w.menuId, Seen: true });
    check(`${wk}: KD tự duyệt → chặn`, '403 / 400', code(self) + ' ' + msg(self), !ok(self));
    const ap = await COO.form('/Menu/ApprovePublish', { Id: w.menuId, Seen: true, Note: '[UAT TDM-6] duyệt' });
    check(`${wk}: COO duyệt & công bố`, 200, ap.responseCode + ' ' + msg(ap), ok(ap));
    w = await week(KD, wk);
  }
  check(`${wk}: trạng thái`, 'PUBLISHED', w.weekState, w.weekState === 'PUBLISHED');
  return w;
}

async function register(wk) {
  const w = await orderWeek(wk);
  // Dọn: suất Tối T4 ghi trước khi đánh dấu Không phục vụ (lượt chạy hỏng trước đó) – chỉ được giảm về 0 (TDM-4).
  const t0 = mealRow(w, 'TOI');
  if (t0 && Number(t0.listCell[2].quantity || 0) > 0) log('  dọn Tối T4 về 0:', (await KD.json('/Order/SaveWeek', { customerId: CUSTOMER, deliveryLocationId: LOC, weekStart: wk, listCell: [{ mealDate: addDays(wk, 2), contractMealId: t0.contractMealId, quantity: 0 }] })).responseCode);
  const cells = [];
  for (const meal of ['TRUA', 'TOI', 'DEM']) {
    const r = mealRow(w, meal); if (!r) continue;
    for (let i = 0; i < 7; i++) cells.push({ mealDate: addDays(wk, i), contractMealId: r.contractMealId, quantity: meal === 'TRUA' ? 100 : meal === 'TOI' ? 50 : 20 });
  }
  const r = await KD.json('/Order/SaveWeek', { customerId: CUSTOMER, deliveryLocationId: LOC, weekStart: wk, listCell: cells });
  log('  đăng ký suất:', r.responseCode, msg(r));
  const w2 = await orderWeek(wk);
  const toi = mealRow(w2, 'TOI'), dem = mealRow(w2, 'DEM'), trua = mealRow(w2, 'TRUA');
  check(`${wk}: Tối T4 (Không phục vụ) không nhận suất`, 0, toi.listCell[2].quantity, Number(toi.listCell[2].quantity || 0) === 0 && toi.listCell[2].noServe);
  check(`${wk}: Tối T6 chưa có món – vẫn nhận suất + cảnh báo đỏ`, '50 + noDish', `${toi.listCell[4].quantity} · noDish=${toi.listCell[4].noDish}`, Number(toi.listCell[4].quantity) === 50 && toi.listCell[4].noDish);
  check(`${wk}: Trưa T3 nhận 100 suất`, 100, trua.listCell[1].quantity, Number(trua.listCell[1].quantity) === 100);
  return w2;
}

const wA = await buildWeek(WEEK_A, 'MENU');
const wB = await buildWeek(WEEK_B, 'MON');
log('\n== Đăng ký suất');
await register(WEEK_A);
await register(WEEK_B);

// ---------- Sau công bố
log('\n== Sau công bố: đổi món · đổi cả menu · bổ sung món');
const cellPreview = (c, w, wk, meal, day, extra) => c.get('/MenuChangeRequest/GetCellPreview', { MenuId: w.menuId, WeekStart: wk, MealType: meal, OptionNo: 1, Day: day, ...extra });
const createCell = (c, w, wk, meal, day, extra) => c.json('/MenuChangeRequest/CreateForCell', { menuId: w.menuId, weekStart: wk, mealType: meal, optionNo: 1, day, ...extra });

// Tuần A: Trưa T3 đổi một món (tự duyệt nếu đủ luật) rồi tăng 100 → 130.
let wa = await week(KD, WEEK_A);
const aTue = dishesOf(wa, 'TRUA', 2);
const aMain = aTue.find(d => /chính/i.test(d.categoryName || '')) || aTue[0];
let aNew = null;
{ // chạy lại: lấy món đã đổi ở lượt trước
  const old = ((await KD.get('/MenuChangeRequest/GetWeekChanges', { WeekStart: WEEK_A })).listData || []).find(x => (x.reason || '').includes('[UAT TDM-6] đổi món'));
  if (old) { aNew = { dishName: old.requestedDish }; if (aMain) aMain.dishName = old.originalDish; }
}
if (aMain && !(await KD.get('/MenuChangeRequest/GetWeekChanges', { WeekStart: WEEK_A })).listData?.some(x => (x.reason || '').includes('[UAT TDM-6]'))) {
  const sug = await KD.get('/Menu/SuggestDish', { MenuId: wa.menuId, WeekStart: WEEK_A, MealType: 'TRUA', OptionNo: 1, CategoryId: aMain.categoryId, Day: 2, Limit: 30 });
  const pick = (sug.listData || []).find(s => s.hasRecipe && s.dishId !== aMain.dishId && !aTue.some(d => d.dishId === s.dishId));
  if (pick) {
    const pre = await cellPreview(KD, wa, WEEK_A, 'TRUA', 2, { OriginalDishId: aMain.dishId, RequestedDishId: pick.dishId });
    log(`  xem trước đổi ${aMain.dishName} → ${pick.dishName}: ${pre.data?.quantity} suất · tự duyệt ${pre.data?.autoApprove} ${(pre.data?.listBlock || []).join('; ')}`);
    const r = await createCell(KD, wa, WEEK_A, 'TRUA', 2, { originalDishId: aMain.dishId, requestedDishId: pick.dishId, reasonCode: 'SHORTAGE', note: '[UAT TDM-6] đổi món' });
    check(`${WEEK_A}: KD đổi món Trưa T3 ${aMain.dishName} → ${pick.dishName}`, 200, r.responseCode + ' ' + msg(r), ok(r));
    const st = r.data?.request?.requestStatus;
    if (st === 'Pending') { const a = (await COO.get('/ApprovalRequest/GetMyPending')).listData?.find(x => x.businessId === r.data.request.id); if (a) log('  COO duyệt đổi món:', (await COO.form('/ApprovalRequest/Decide', { Id: a.id, Approve: true, Note: '[UAT TDM-6]' })).responseCode); }
    aNew = pick;
  }
}
const ow = await orderWeek(WEEK_A); const tr = mealRow(ow, 'TRUA');
const up = await KD.json('/Order/SaveWeek', { customerId: CUSTOMER, deliveryLocationId: LOC, weekStart: WEEK_A, listCell: [{ mealDate: addDays(WEEK_A, 1), contractMealId: tr.contractMealId, quantity: 130 }] });
check(`${WEEK_A}: tăng Trưa T3 100 → 130 sau khi đổi`, 200, up.responseCode + ' ' + msg(up), ok(up));

// Tuần A: đổi CẢ menu Trưa T5 (TDM-8).
wa = await week(KD, WEEK_A);
const thu = wa.listSetCell.find(c => c.mealType === 'TRUA' && c.day === 4);
if (thu && !thu.swapNote) {
  const sets = (await KD.get('/Menu/GetCellSets', { MenuId: wa.menuId, MealType: 'TRUA', Day: 4 })).listData || [];
  const to = sets.find(s => !s.current && s.setId !== thu.setId && !s.over && s.fcPct != null && s.fcPct <= 65);
  if (to) {
    const r = await createCell(KD, wa, WEEK_A, 'TRUA', 4, { requestedSetId: to.setId, reasonCode: 'PRICE', note: '[UAT TDM-6] đổi cả menu' });
    check(`${WEEK_A}: đổi cả menu Trưa T5 ${thu.setName} → ${to.name}`, 200, r.responseCode + ' ' + msg(r), ok(r));
  }
}
// Tuần B (kiểu món): đổi cả menu → báo chỉ dùng cho kiểu Theo menu.
let wb = await week(KD, WEEK_B);
const anySet = ((await KD.get('/Menu/GetCellSets', { MenuId: wa.menuId, MealType: 'TRUA', Day: 4 })).listData || [])[0];
if (anySet) { const p = await cellPreview(KD, wb, WEEK_B, 'TRUA', 4, { RequestedSetId: anySet.setId }); check(`${WEEK_B}: đổi cả menu ở tuần kiểu món → báo`, 'lỗi "Theo menu"', p.responseCode + ' ' + msg(p), !ok(p)); }

// Tuần B: bổ sung món Trưa T5 (trước 20:00 hôm trước) → COO duyệt → nhu cầu tăng.
const bThu = dishesOf(wb, 'TRUA', 4);
const reqs = (await KD.get('/MenuChangeRequest/GetWeekChanges', { WeekStart: WEEK_B })).listData || [];
let added = null;
if (!reqs.some(x => (x.reason || '').includes('Bổ sung'))) {
  const sug = await KD.get('/Menu/SuggestDish', { MenuId: wb.menuId, WeekStart: WEEK_B, MealType: 'TRUA', OptionNo: 1, Day: 4, Limit: 40 });
  const pick = (sug.listData || []).find(s => s.hasRecipe && !/DEMO/.test(s.dishName || '') && !bThu.some(d => d.dishId === s.dishId));
  if (pick) {
    const pre = await cellPreview(KD, wb, WEEK_B, 'TRUA', 4, { RequestedDishId: pick.dishId, AddDish: true });
    check(`${WEEK_B}: bổ sung món trước 20:00 – hộp không báo "không kịp mua"`, false, pre.data?.tooLateToBuy, pre.data && pre.data.tooLateToBuy === false);
    const r = await createCell(KD, wb, WEEK_B, 'TRUA', 4, { requestedDishId: pick.dishId, addDish: true, note: '[UAT TDM-6] bổ sung món' });
    check(`${WEEK_B}: KD gửi bổ sung ${pick.dishName}`, 'Pending', r.data?.request?.requestStatus + ' ' + msg(r), r.data?.request?.requestStatus === 'Pending');
    const selfOk = await KD.get('/ApprovalRequest/GetMyPending');
    check(`${WEEK_B}: KD không thấy phiếu bổ sung trong hộp duyệt`, 'không có', (selfOk.listData || []).some(x => x.businessId === r.data?.request?.id) ? 'có' : 'không có', !(selfOk.listData || []).some(x => x.businessId === r.data?.request?.id));
    const a = (await COO.get('/ApprovalRequest/GetMyPending')).listData?.find(x => x.businessId === r.data?.request?.id);
    const d = a ? await COO.form('/ApprovalRequest/Decide', { Id: a.id, Approve: true, Note: '[UAT TDM-6] duyệt bổ sung' }) : { responseCode: 0 };
    check(`${WEEK_B}: COO duyệt bổ sung`, 200, d.responseCode, ok(d));
    added = pick;
  }
}

// ---------- Bảng số liệu
log('\n== Bảng số mua · số nấu · số giao (so với tính tay)');
const table = [];
const ingCache = new Map();
const ingOf = async id => { if (!ingCache.has(id)) ingCache.set(id, (await SCM.get('/Ingredient/GetById', { id })).data || null); return ingCache.get(id); };
for (const [wk, label] of [[WEEK_A, 'Theo menu'], [WEEK_B, 'Chọn từng món']]) {
  const w = await week(KD, wk), o = await orderWeek(wk);
  // Số mua = màn Mua hàng › Kế hoạch mua tuần (uat.ops-scm-head) – cột Cần.
  const hz = (await SCM.get('/PurchasePlan/GetWeekPlan', { FromDate: wk, Days: 7 })).data;
  for (const day of [2, 4, 5]) {
    const date = addDays(wk, day - 1);
    const dishPortion = new Map();
    for (const meal of ['TRUA', 'TOI', 'DEM']) {
      const r = mealRow(o, meal); const q = r ? Number(r.listCell[day - 1].quantity || 0) : 0; if (!q) continue;
      for (const d of dishesOf(w, meal, day)) dishPortion.set(d.dishId, { name: d.dishName, q: (dishPortion.get(d.dishId)?.q || 0) + q });
    }
    // Tính tay nguyên liệu: Σ món (suất × định lượng dòng công thức khóa / sản lượng công thức) – so với Required của GetHorizon.
    const hand = new Map();
    for (const [dishId, { q }] of dishPortion) {
      const vs = (await KD.get('/Recipe/GetByDishId', { dishId })).listData || [];
      const v = vs.find(x => x.recipe?.status === 'Locked' && x.recipe?.isActive !== false) || vs.find(x => x.recipe?.status === 'Locked');
      for (const l of (v?.listLine || []).filter(l => !l.isDeleted)) {
        // Tính tay theo BIZ-1.1: tinh × suất ÷ sản lượng ÷ (1 − % chế biến) ÷ (1 − % sơ chế; trống → % hao hụt chuẩn của nguyên liệu).
        const pct = x => (x > 0 && x < 100 ? x : 0) / 100;
        const ing = await ingOf(l.ingredientId);
        const prep = l.wastePercent ?? ing?.standardWastePercent;
        const gross = q * Number(l.quantity || 0) / Number(v.recipe.yieldQuantity || 1) / (1 - pct(l.expectedWasteRate)) / (1 - pct(prep));
        // Mua theo mã thô: dạng sơ chế / đã nấu (ProcessState ≠ RAW) quy về SourceIngredientId (GAP-SCB-01).
        const buyId = ing?.sourceIngredientId || l.ingredientId;
        hand.set(buyId, (hand.get(buyId) || 0) + gross);
      }
    }
    const totalMeals = ['TRUA', 'TOI', 'DEM'].reduce((s, m) => { const r = mealRow(o, m); return s + (r ? Number(r.listCell[day - 1].quantity || 0) : 0); }, 0);
    let same = 0, diff = [];
    const seen = new Set();
    for (const it of hz?.listRow || []) {
      const c = (it.listCell || []).find(x => String(x.date).slice(0, 10) === date); if (!c || !c.need) continue;
      seen.add(it.ingredientId);
      const h = hand.get(it.ingredientId) || 0;
      if (Math.abs(h - c.need) <= Math.max(0.01, c.need * 0.001)) same++; else diff.push(`${it.ingredientName}: máy ${c.need} ${it.unitName || ''} / tay ${h.toFixed(3)}`);
    }
    for (const [id, h] of hand) if (!seen.has(id) && h > 0) diff.push(`(thiếu dòng mua) ${id.slice(0, 8)}: tay ${h.toFixed(3)}`);
    table.push({ wk, label, date, meals: totalMeals, ingCount: hand.size, dishes: [...dishPortion.values()].map(x => `${x.name} ${x.q}`).join(' · '), ingSame: same, ingDiff: diff });
  }
}
for (const t of table) {
  log(`  ${t.label} ${t.date}: suất đăng ký ${t.meals} · nguyên liệu khớp ${t.ingSame}/${t.ingCount}${t.ingDiff.length ? ' · lệch ' + t.ingDiff.length + ': ' + t.ingDiff.slice(0, 3).join('; ') : ''}`);
  log(`     số nấu (món × suất): ${t.dishes}`);
}
// Số giao: tin báo khách ngày T3 tuần A (sau đổi + tăng 130).
const notice = (await KD.get('/Order/GetNotice', { MealDate: addDays(WEEK_A, 1) })).data;
const nc = (notice?.listCustomer || []).find(x => x.customerId === CUSTOMER);
const text = nc?.text || '';
check(`${WEEK_A} T3: tin báo khách có món mới, không có món cũ`, `${aNew?.dishName || '(món mới)'} / không có ${aMain?.dishName}`, text.replace(/\s+/g, ' ').slice(0, 160), !!aNew && text.includes(aNew.dishName) && !text.includes(aMain.dishName));
const fs = await import('node:fs');
const out = arg('out');
if (out) fs.writeFileSync(out, JSON.stringify({ rows, table }, null, 2));
const bad = rows.filter(r => r[3] !== 'ĐẠT');
log(`\n== TDM-6: ${rows.length - bad.length}/${rows.length} mục đạt`);
if (bad.length) process.exitCode = 1;

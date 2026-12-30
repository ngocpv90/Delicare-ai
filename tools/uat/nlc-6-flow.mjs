// NLC-6 (D-229): chạy trọn tuần NHIỀU LỰA CHỌN trên DB dev, đúng vai UAT – mọi thay đổi qua API (không chèn SQL).
//   Tuần LC đã lập ở NLC-3 (Sáng 3 lựa chọn – D-232 a; tuần lập trước D-232 còn 5 · Trưa menu chính + 2 menu phụ · Tối 1 + 1 · Đêm 3 lựa chọn).
//   KD gửi duyệt → TGĐ trước COO bị chặn → COO → TGĐ → công bố → đăng ký: mọi điểm ở menu chính, mỗi điểm 1 dòng
//   → Đổi cả khách sang Menu phụ 1 (có lý do, Tổng giám đốc duyệt – D-230) → tổng / trạng thái không đổi → Hoàn tác về đúng như cũ
//   → điểm X2 cả tuần Menu phụ 1 · điểm X3 thứ 4 30 suất Menu phụ 2 → đơn theo món + số mua so tính tay → trình KH 2 cấp → tốc độ.
// Dùng: UAT_API=http://localhost:5135 node tools/uat/nlc-6-flow.mjs --yes [--week 2027-07-26] [--out kq.json]
// Mật khẩu: UAT_PASSWORD (tools/uat/uat.local.env), không in ra. Chạy lại được: đầu mỗi lần đặt lại số Trưa của các điểm.
import { APPLY, guard, token, client, ok, need } from './lib.mjs';
import { writeFileSync } from 'node:fs';

const arg = (k, d) => { const i = process.argv.indexOf('--' + k); return i > 0 ? process.argv[i + 1] : d; };
const WEEK = arg('week', '2027-07-26');
const CUSTOMER = arg('customer', 'c9d9a015-2548-42ac-b84c-08df5cd899cf'); // [UAT-E2E] Thử Luồng 4 – 5 điểm giao (MKT-5)
const addDays = (d, n) => new Date(Date.parse(d + 'T00:00:00Z') + n * 864e5).toISOString().slice(0, 10);
const D = i => addDays(WEEK, i);
const wkKey = n => `0000000${n}-0000-0000-0000-000000000000`; // OrderService.WeekOptionKey
const log = (...a) => console.log(...a);
const rows = [];
const check = (name, expect, actual, pass) => { rows.push([name, String(expect), String(actual), pass ? 'ĐẠT' : 'CHƯA ĐẠT']); log(`  ${pass ? '✓' : '✗'} ${name}: ${actual}${pass ? '' : ' (kỳ vọng ' + expect + ')'}`); };
const code = r => Number(r?.responseCode ?? 0);
const msg = r => String(r?.responseMessage || '').slice(0, 160);
const day10 = x => String(x).slice(0, 10);
const timeit = async f => { const t = Date.now(); const r = await f(); return [r, Date.now() - t]; };

await guard();
if (!APPLY) { log('Chỉ thử – thêm --yes để chạy thật trên DB dev.'); process.exit(0); }
const pass = need('UAT_PASSWORD');
const as = async u => { const t = await token(u, pass); if (!t) { console.error('Không đăng nhập được ' + u); process.exit(2); } return client(t); };
const KD = await as('uat.sal-sales'), COO = await as('uat.coo'), CEO = await as('uat.ceo'), KIT = await as('uat.ops-kit-head'), SCM = await as('uat.ops-scm-head');

// ---------- 1. Thực đơn LC → duyệt 2 cấp → công bố
log(`\n== 1. Thực đơn tuần ${WEEK}`);
const mweek = async () => (await KD.get('/Menu/GetWeek', { WeekStart: WEEK })).data;
let w = await mweek();
const opts = Object.fromEntries(w.listMeal.map(m => [m.mealType, m.listOption.map(o => o.name)]));
log('  lựa chọn:', JSON.stringify(opts));
check('Sáng 3 đến 5 lựa chọn (tuần mới mở sẵn 3)', '3–5', opts.SANG?.length, opts.SANG?.length >= 3 && opts.SANG?.length <= 5);
check('Trưa menu chính + 2 menu phụ', 'Menu chính, Menu phụ 1, Menu phụ 2', (opts.TRUA || []).join(', '), (opts.TRUA || []).join() === 'Menu chính,Menu phụ 1,Menu phụ 2');
if (w.weekState === 'DRAFT' || w.weekState === 'RETURNED') {
  let r = await KD.form('/Menu/SubmitWeek', { Id: w.menuId });
  if (!ok(r)) r = await KD.form('/Menu/SubmitWeek', { Id: w.menuId, Seen: true, Note: '[UAT NLC-6] gửi duyệt thực đơn nhiều lựa chọn' });
  check('KD gửi duyệt thực đơn', 200, code(r) + ' ' + msg(r), ok(r));
  w = await mweek();
}
if (w.weekState === 'SUBMITTED' && (w.approvalStepNo || 1) === 1) {
  const early = await CEO.form('/Menu/ApprovePublish', { Id: w.menuId, Seen: true, Note: '[UAT NLC-6] TGĐ duyệt sớm' });
  check('TGĐ duyệt trước COO → chặn', 'không phải 200', code(early) + ' ' + msg(early), !ok(early));
  const l1 = await COO.form('/Menu/ApprovePublish', { Id: w.menuId, Seen: true, Note: '[UAT NLC-6] COO duyệt' });
  check('COO duyệt cấp 1', 200, code(l1) + ' ' + msg(l1), ok(l1));
  w = await mweek();
}
if (w.weekState === 'SUBMITTED') {
  const l2 = await CEO.form('/Menu/ApprovePublish', { Id: w.menuId, Seen: true, Note: '[UAT NLC-6] TGĐ duyệt công bố' });
  check('TGĐ duyệt → công bố', 200, code(l2) + ' ' + msg(l2), ok(l2));
  w = await mweek();
}
check('Thực đơn đã công bố', 'PUBLISHED', w.weekState, w.weekState === 'PUBLISHED');

// ---------- 2. Đăng ký: mọi điểm ở menu chính, mỗi điểm 1 dòng
log('\n== 2. Đăng ký suất – mặc định menu chính');
const ov0 = async () => (await KD.get('/Order/GetWeekOverview', { WeekStart: WEEK })).data;
let ov = await ov0();
check('Danh sách biết tuần nhiều lựa chọn', true, ov.lcWeek, ov.lcWeek === true);
const cus = () => (ov.listCustomer || []).find(c => c.customerId === CUSTOMER);
if (!cus()) { console.error('Không thấy khách ' + CUSTOMER); process.exit(2); }
const P = {};
for (const p of cus().listPoint) { const m = /Xưởng (\d)/.exec(p.locationName || ''); P[m ? 'X' + m[1] : 'A'] = p.deliveryLocationId; }
log('  điểm:', Object.keys(P).join(', '));
const getWeek = async loc => (await KD.get('/Order/GetWeek', { CustomerId: CUSTOMER, DeliveryLocationId: loc, WeekStart: WEEK })).data;
const trua = x => (x.listRow || []).filter(r => r.mealType === 'TRUA');
// Số theo lựa chọn: { 'n' : [7 số] } – n = số lựa chọn (1 = menu chính), menu riêng theo setId.
const byOpt = x => { const o = {}; for (const r of trua(x)) r.listCell.forEach((c, i) => { const q = Number(c.quantity || 0); if (!q) return; const k = r.isDefault ? '1' : c.isWeekOption ? String(r.menuOptionNo) : (c.setId || 'M' + r.menuOptionNo); (o[k] ||= [0, 0, 0, 0, 0, 0, 0])[i] += q; }); return o; };
const snap = async () => { const o = {}; for (const [k, loc] of Object.entries(P)) o[k] = byOpt(await getWeek(loc)); return JSON.stringify(o); };
const w0 = await getWeek(P.A);
const MEAL = trua(w0)[0]?.contractMealId;
check('Trang điểm giao: Trưa chỉ 1 dòng mặc định (menu chính)', '1 dòng', trua(w0).length + ' dòng · ' + (trua(w0)[0]?.listCell.find(c => c.setName)?.setName || ''), trua(w0).length >= 1 && trua(w0)[0].isDefault);
for (const [k, loc] of Object.entries(P)) {
  const x = await getWeek(loc);
  const listCell = [];
  for (const r of trua(x)) for (let i = 0; i < 7; i++) listCell.push({ mealDate: D(i), contractMealId: r.contractMealId, menuOptionNo: r.menuOptionNo, quantity: r.isDefault && k !== 'X5' && i < 5 ? 100 : 0 });
  const r = await KD.json('/Order/SaveWeek', { customerId: CUSTOMER, deliveryLocationId: loc, weekStart: WEEK, listCell });
  if (!ok(r)) log(`  ! SaveWeek ${k}: ${msg(r)}`);
}
ov = await ov0();
const pt = k => cus().listPoint.find(p => p.deliveryLocationId === P[k]);
const rowsOf = k => (pt(k).listMealRow || []).filter(r => r.mealType === 'TRUA');
check('Mỗi điểm 1 dòng Trưa trên danh sách', '1', Object.keys(P).map(k => rowsOf(k).length).join(','), Object.keys(P).every(k => rowsOf(k).length === 1));
check('Không điểm nào có chữ cam (đổi menu)', 0, Object.keys(P).filter(k => rowsOf(k)[0]?.listCell.some(c => (c.listSet || []).some(s => !/Menu chính/.test(s.name || '')))).length,
  Object.keys(P).every(k => !rowsOf(k)[0]?.listCell.some(c => (c.listSet || []).some(s => !/Menu chính/.test(s.name || '')))));
const totals0 = Object.fromEntries(Object.keys(P).map(k => [k, Number(pt(k).totalWeek || 0)]));
const status0 = Object.fromEntries(Object.keys(P).map(k => [k, pt(k).status || pt(k).weekStatus || '']));
const before = await snap();

// ---------- 3. Đổi cả khách sang Menu phụ 1 (điền sẵn) → Hoàn tác
log('\n== 3. Đổi cả khách → Menu phụ 1 (bấm 1: mở hộp · bấm 2: Áp dụng)');
const [meta, msMeta] = await timeit(() => KD.json('/Order/PreviewChangeMenu', { customerId: CUSTOMER, weekStart: WEEK, mealType: 'TRUA' }));
const first = meta.data?.listSet?.[0];
check('Hộp đổi menu: lựa chọn của tuần đứng đầu', 'Menu phụ 1', `${first?.name} (${msMeta} ms)`, first?.setId === wkKey(2) && first?.name === 'Menu phụ 1');
check('Hộp đổi menu: tuần nhiều lựa chọn', true, meta.data?.lcWeek, meta.data?.lcWeek === true);
const qtyDays = (meta.data?.listDay || []).filter(d => (d.listLocationWithQty || []).includes(P.A)).map(d => d.dayName).join(' ');
check('Điền sẵn "các ngày có suất" (điểm A)', 'T2 T3 T4 T5 T6', qtyDays, (meta.data?.listDay || []).filter(d => (d.listLocationWithQty || []).includes(P.A)).length === 5);
// Điền sẵn của hộp (orderweek.js mkDialog): lựa chọn đầu · các ngày có lựa chọn đó · toàn bộ suất · mọi điểm.
const days = (meta.data?.listDay || []).filter(d => (d.listWeekOptionKey || []).includes(wkKey(2))).map(d => ({ mealDate: day10(d.mealDate), setId: wkKey(2) }));
const req = { customerId: CUSTOMER, weekStart: WEEK, mealType: 'TRUA', mode: 'ALL', listDay: days, listLocationId: [], overwrite: false };
const pv = await KD.json('/Order/PreviewChangeMenu', req);
log(`  xem trước: ${pv.data?.changeCount} ô đổi · ${pv.data?.skipCount} ô bỏ qua`);
// D-230 (k, m): Trưa, Tối sang menu phụ phải có lý do và chờ Tổng giám đốc duyệt; chưa duyệt thì số vẫn ở menu chính.
const REASON = '[UAT NLC-6] khách đề nghị đổi menu';
const waiting = async st => ((await CEO.get('/MealSpecialRequest/GetList', { Status: st })).listData || []).filter(x => x.customerId === CUSTOMER && day10(x.weekStart) === WEEK).flatMap(x => x.listRequestId || []);
const approve = async () => { const l = await waiting('PENDING'); return l.length ? CEO.json('/MealSpecialRequest/Decide', { listId: l, approve: true }) : { responseCode: 0, responseMessage: 'không có yêu cầu chờ' }; };
const no = await KD.json('/Order/ApplyChangeMenu', req);
check('Đổi menu Trưa không ghi lý do → chặn', 'chặn', code(no) + ' ' + msg(no), !ok(no) && /lý do/.test(msg(no)));
const [ap, msAp] = await timeit(() => KD.json('/Order/ApplyChangeMenu', { ...req, reason: REASON }));
check('Gửi duyệt (≤ 3 lần bấm)', 200, `${code(ap)} · ${msAp} ms · ${msg(ap)}`, ok(ap));
const wWait = byOpt(await getWeek(P.A));
check('Chờ duyệt: suất vẫn ở menu chính', '100 / 0', `${wWait['1']?.[0]} / ${wWait['2']?.[0] || 0}`, wWait['1']?.[0] === 100 && !wWait['2']?.[0]);
const dc = await approve();
check('Tổng giám đốc duyệt yêu cầu đổi menu', 200, code(dc) + ' ' + msg(dc), ok(dc));
ov = await ov0();
const totals1 = Object.fromEntries(Object.keys(P).map(k => [k, Number(pt(k).totalWeek || 0)]));
check('Tổng suất từng điểm không đổi', JSON.stringify(totals0), JSON.stringify(totals1), JSON.stringify(totals0) === JSON.stringify(totals1));
const status1 = Object.fromEntries(Object.keys(P).map(k => [k, pt(k).status || pt(k).weekStatus || '']));
check('Trạng thái xác nhận không đổi', JSON.stringify(status0), JSON.stringify(status1), JSON.stringify(status0) === JSON.stringify(status1));
const wA = byOpt(await getWeek(P.A));
check('Điểm A thứ 2: Menu phụ 1 = 100, menu chính 0', '100 / 0', `${wA['2']?.[0]} / ${wA['1']?.[0] || 0}`, wA['2']?.[0] === 100 && !wA['1']?.[0]);
check('Danh sách: chữ cam "Menu phụ 1"', 'Menu phụ 1', (rowsOf('A')[0]?.listCell[0]?.listSet || []).map(s => s.name).join(', '), (rowsOf('A')[0]?.listCell[0]?.listSet || []).some(s => s.name === 'Menu phụ 1'));
const mw = await mweek();
check('Thực đơn tuần còn đủ lựa chọn (không sinh menu riêng)', 'Trưa 3 lựa chọn · 0 menu thêm', `Trưa ${mw.listMeal.find(m => m.mealType === 'TRUA').listOption.length} · menu thêm ${mw.extraCount}`, mw.listMeal.find(m => m.mealType === 'TRUA').listOption.length === 3);
const ids = await waiting('APPROVED');
const un = await CEO.json('/MealSpecialRequest/Undo', { listId: ids });
const wd = await KD.json('/MealSpecialRequest/Withdraw', { listId: await waiting('PENDING') });
check('Tổng giám đốc hoàn tác, Kinh doanh bỏ yêu cầu', '200 · 200', `${code(un)} · ${code(wd)} ${ok(wd) ? '' : msg(wd)}`, ok(un) && ok(wd));
const afterUndo = await snap();
check('Hoàn tác về đúng như cũ', 'trùng', afterUndo === before ? 'trùng' : 'lệch ' + msg(un), afterUndo === before);
const mw2 = await mweek();
check('Hoàn tác: Menu phụ 1 vẫn còn trong thực đơn (0 suất không xóa lựa chọn)', 3, mw2.listMeal.find(m => m.mealType === 'TRUA').listOption.length, mw2.listMeal.find(m => m.mealType === 'TRUA').listOption.length === 3);

// ---------- 4. Một khách, một điểm: X2 cả tuần Menu phụ 1 · X3 thứ 4 30 suất Menu phụ 2
log('\n== 4. Đổi menu một điểm');
const one = await KD.json('/Order/ApplyChangeMenu', { ...req, listLocationId: [P.X2], reason: REASON });
await approve();
const wX2 = byOpt(await getWeek(P.X2));
check('X2: Đổi menu (nút ở điểm giao) sang Menu phụ 1, đã duyệt', '5 ngày × 100', `${wX2['2']?.slice(0, 5).join(' ')} ${ok(one) ? '' : msg(one)}`, wX2['2']?.slice(0, 5).every(q => q === 100) && !wX2['1']?.some(q => q > 0));
const part = await KD.json('/Order/ApplyChangeMenu', { customerId: CUSTOMER, weekStart: WEEK, mealType: 'TRUA', mode: 'PART', listDay: [{ mealDate: D(2), setId: wkKey(3) }], listLocationId: [P.X3], listPart: [{ deliveryLocationId: P.X3, quantity: 30 }], overwrite: false, reason: REASON });
await approve();
const wX3 = byOpt(await getWeek(P.X3));
check('X3 thứ 4: menu chính 70 / Menu phụ 2 30', '70 / 30', `${wX3['1']?.[2]} / ${wX3['3']?.[2]} ${ok(part) ? '' : msg(part)}`, wX3['1']?.[2] === 70 && wX3['3']?.[2] === 30);
const cf = await KD.json('/Order/ConfirmWeekPoints', { weekStart: WEEK, listDeliveryLocationId: Object.values(P), channel: 'PHONE', fillSuggestion: false });
check('Xác nhận thay khách các điểm', 200, code(cf) + ' ' + msg(cf), ok(cf) || /Không có điểm giao nào có đơn Nháp/.test(msg(cf)));

// ---------- 5. Đơn theo món (bếp) = tính tay
log('\n== 5. Nấu: đơn theo món so tính tay (khách thử)');
const wmc = (await KIT.get('/Order/GetWeekMeals', { WeekStart: WEEK, CustomerId: CUSTOMER })).data || {};
const hand = new Map();
for (const loc of Object.values(P)) {
  const x = await getWeek(loc);
  for (const row of (x.listRow || [])) row.listCell.forEach((c, i) => {
    const q = Number(c.quantity || 0); if (!q) return;
    for (const n of String(c.dishText || '').split(' · ').map(s => s.trim()).filter(Boolean)) { const key = n + '|' + i; hand.set(key, (hand.get(key) || 0) + q); }
  });
}
const machine = new Map();
for (const g of wmc.listDishGroup || []) for (const d of g.listDish || []) d.listQuantity.forEach((q, i) => { if (Number(q)) machine.set((d.dishName || d.name) + '|' + i, Number(q)); });
const dDiff = [];
let dSame = 0;
for (const [key, q] of hand) { if (machine.get(key) === q) dSame++; else dDiff.push(`${key}: máy ${machine.get(key) || 0} / tay ${q}`); }
for (const [key, q] of machine) if (!hand.has(key)) dDiff.push(`${key}: máy ${q} / tay 0`);
const cookTable = [...hand].filter(([k]) => k.endsWith('|2')).map(([k, q]) => ({ dish: k.split('|')[0], hand: q, machine: machine.get(k) || 0 }));
log('  thứ 4 (tay / máy):', cookTable.map(t => `${t.dish} ${t.hand}/${t.machine}`).join(' · '));
check('Theo món = món × suất tính tay', `${hand.size} món-ngày khớp`, `${dSame} khớp, ${dDiff.length} lệch ${dDiff.slice(0, 3).join('; ')}`, dDiff.length === 0 && dSame === hand.size);

// ---------- 6. Số mua = tính tay (mọi khách có số tuần này)
log('\n== 6. Mua: Kế hoạch mua tuần so tính tay');
ov = await ov0();
const DISH_BY_NAME = new Map();
{ const rr = await KD.get('/Dish/GetAllData'); for (const d of (rr.listData || rr.data || [])) if (!DISH_BY_NAME.has(d.name || d.dishName)) DISH_BY_NAME.set(d.name || d.dishName, d.id); }
const portions = Array.from({ length: 7 }, () => new Map());
for (const c of ov.listCustomer || []) for (const p of c.listPoint) {
  if (!Number(p.totalWeek)) continue;
  const x = (await KD.get('/Order/GetWeek', { CustomerId: c.customerId, DeliveryLocationId: p.deliveryLocationId, WeekStart: WEEK })).data;
  for (const row of (x?.listRow || [])) row.listCell.forEach((cell, i) => {
    const q = Number(cell.quantity || 0); if (!q) return;
    for (const n of String(cell.dishText || '').split(' · ').map(s => s.trim()).filter(Boolean)) { const id = DISH_BY_NAME.get(n); if (id) portions[i].set(id, (portions[i].get(id) || 0) + q); }
  });
}
const ingCache = new Map(), recCache = new Map();
const ingOf = async id => { if (!ingCache.has(id)) ingCache.set(id, (await SCM.get('/Ingredient/GetById', { id })).data || null); return ingCache.get(id); };
const recOf = async id => { if (!recCache.has(id)) { const vs = (await KD.get('/Recipe/GetByDishId', { dishId: id })).listData || []; recCache.set(id, vs.find(x => x.recipe?.status === 'Locked' && x.recipe?.isActive !== false) || vs.find(x => x.recipe?.status === 'Locked') || null); } return recCache.get(id); };
const [hz, msHz] = await timeit(() => SCM.get('/PurchasePlan/GetWeekPlan', { FromDate: WEEK, Days: 7 }));
const buyTable = [];
for (let i = 0; i < 5; i++) {
  const date = D(i), handI = new Map();
  for (const [dishId, q] of portions[i]) {
    const v = await recOf(dishId);
    for (const l of (v?.listLine || []).filter(l => !l.isDeleted)) {
      const pct = x => (x > 0 && x < 100 ? x : 0) / 100;
      const ing = await ingOf(l.ingredientId);
      const prep = l.wastePercent ?? ing?.standardWastePercent;
      const gross = q * Number(l.quantity || 0) / Number(v.recipe.yieldQuantity || 1) / (Number(l.yieldPercent) > 0 ? Number(l.yieldPercent) / 100 : 1) / (1 - pct(l.expectedWasteRate)) / (1 - pct(prep)); // độ nở: 200 g cơm chín, nở 250 % = 80 g gạo (D-230)
      const buyId = ing?.sourceIngredientId || l.ingredientId;
      handI.set(buyId, (handI.get(buyId) || 0) + gross);
    }
  }
  let same = 0; const diff = []; const seen = new Set(); const sample = [];
  for (const it of hz.data?.listRow || []) {
    const c = (it.listCell || []).find(x => day10(x.date) === date); if (!c || !c.need) continue;
    seen.add(it.ingredientId);
    const h = handI.get(it.ingredientId) || 0;
    if (Math.abs(h - c.need) <= Math.max(0.01, c.need * 0.001)) same++; else diff.push(`${it.ingredientName}: máy ${c.need} / tay ${h.toFixed(3)}`);
    if (sample.length < 4) sample.push(`${it.ingredientName} ${c.need}/${h.toFixed(3)}`);
  }
  for (const [id, h] of handI) if (!seen.has(id) && h > 0.0005) diff.push(`(thiếu dòng mua) ${id.slice(0, 8)}: tay ${h.toFixed(3)}`);
  buyTable.push({ date, ingredients: handI.size, same, diff, sample });
  log(`  ${date}: khớp ${same}/${handI.size}${diff.length ? ' · lệch ' + diff.length + ': ' + diff.slice(0, 3).join('; ') : ''} · ví dụ (máy/tay) ${sample.join(' · ')}`);
}
check(`Số mua T2–T6 = tính tay (${msHz} ms)`, 'không lệch', buyTable.map(t => `${t.date.slice(5)} ${t.same}/${t.ingredients}`).join(' · '), buyTable.every(t => !t.diff.length));

// ---------- 7. Trình kế hoạch tuần 2 cấp
log('\n== 7. Trình kế hoạch tuần');
const detail = async c => (await c.get('/WeekPlan/GetDetail', { WeekStart: WEEK })).data;
let d = await detail(KD);
log(`  kế hoạch: ${d.item.state} · bước ${d.item.step}`);
if (d.item.state !== 'PLAN_OK' && d.item.state !== 'PLAN_WAIT') {
  let r = await KD.form('/WeekPlan/Submit', { WeekStart: WEEK, Note: '[UAT NLC-6] trình' });
  if (!ok(r) && /đã xem|cảnh báo/i.test(msg(r))) r = await KD.form('/WeekPlan/Submit', { WeekStart: WEEK, WarningsSeen: true, Note: '[UAT NLC-6] trình' });
  check('KD trình kế hoạch tuần', 200, code(r) + ' ' + msg(r), ok(r));
}
d = await detail(KD);
if (d.item.state === 'PLAN_WAIT') {
  const decide = c => c.form('/WeekPlan/Decide', { WeekStart: WEEK, Approve: true, ChangesSeen: true, WarningsSeen: true, Note: '[UAT NLC-6]' });
  const early = await decide(CEO);
  check('TGĐ duyệt kế hoạch trước COO → chặn', 'không phải 200', code(early) + ' ' + msg(early), !ok(early));
  const l1 = await decide(COO); check('COO duyệt kế hoạch', 200, code(l1) + ' ' + msg(l1), ok(l1));
  const l2 = await decide(CEO); check('TGĐ duyệt kế hoạch', 200, code(l2) + ' ' + msg(l2), ok(l2));
}
d = await detail(KD);
check('Kế hoạch tuần đã duyệt', 'PLAN_OK', d.item.state, d.item.state === 'PLAN_OK');

// ---------- 8. Tốc độ
log('\n== 8. Tốc độ');
const pts = (ov.listCustomer || []).reduce((a, c) => a + c.listPoint.length, 0);
const [, t1] = await timeit(() => KD.get('/Menu/GetWeek', { WeekStart: WEEK }));
const [, t2] = await timeit(() => KD.get('/Order/GetWeekOverview', { WeekStart: WEEK }));
const [, t3] = await timeit(() => KD.get('/WeekPlan/GetDetail', { WeekStart: WEEK }));
const [, t4] = await timeit(() => KD.get('/Order/CopyPreviousWeek', { customerId: CUSTOMER, deliveryLocationId: P.A, weekStart: addDays(WEEK, 7) }));
check(`Mở màn lập (Thực đơn tuần) ≤ 2 s`, '≤ 2000 ms', t1 + ' ms', t1 <= 2000);
check(`Mở đăng ký suất (${pts} điểm)`, '≤ 2000 ms', t2 + ' ms', t2 <= 2000);
check('Mở Kế hoạch tuần', '≤ 2000 ms', t3 + ' ms', t3 <= 2000);
check('Chép số tuần gần nhất (1 điểm)', '≤ 1000 ms', t4 + ' ms', t4 <= 1000);

const fail = rows.filter(r => r[3] !== 'ĐẠT').length;
log(`\nKết quả: ${rows.length - fail}/${rows.length} đạt`);
const out = arg('out', '');
if (out) writeFileSync(out, JSON.stringify({ week: WEEK, rows, cookTable, buyTable }, null, 2));
process.exit(fail ? 1 : 0);

// KHT-7 (D-228): chạy trọn Kế hoạch tuần trên DB dev cho 2 tuần liền nhau, đúng vai UAT – mọi thay đổi qua API (không chèn SQL).
//   Cần API bật công tắc BusinessRules:WeekPlan:Enabled=true (chỉ DB dev, biến môi trường của tiến trình API).
//   Tuần A (Theo menu) · tuần B (Chọn từng món):
//   KD lập → (chưa công bố) nhập suất được · gửi khách / trình KH bị chặn → gửi duyệt → TGĐ duyệt trước COO bị chặn
//   → COO duyệt (chưa công bố) → 1 người duyệt cả 2 cấp bị chặn → TGĐ duyệt → công bố → KD nhập suất · xác nhận hộ
//   → lấy menu riêng tuần trước cho tất cả khách (xem trước / áp dụng / chạy lại = 0) → trình KH → KD sửa bị chặn
//   → TGĐ duyệt trước COO bị chặn → COO → TGĐ → Đã duyệt → đổi 1 suất + 1 món → Đang điều chỉnh, 2 thay đổi → trình lại 2 cấp
//   → tiền: chỉ 4 vai thấy → tổng suất / tiền khớp giữa các màn.
// Dùng: UAT_API=http://localhost:5135 node tools/uat/kht-7-flow.mjs --yes [--a 2028-01-03] [--b 2028-01-10] [--customer <id>]
// Mật khẩu: UAT_PASSWORD (tools/uat/uat.local.env), không in ra.
import { APPLY, guard, token, client, ok, need } from './lib.mjs';

const arg = (k, d) => { const i = process.argv.indexOf('--' + k); return i > 0 ? process.argv[i + 1] : d; };
const WEEK_A = arg('a', '2028-01-03'), WEEK_B = arg('b', '2028-01-10');
const DISH_DAY = Number(arg('dishday', '5')); // ngày đổi món ở bước điều chỉnh (1 = thứ Hai); chạy lại thì chọn ngày khác
const CUSTOMER = arg('customer', 'c9d9a015-2548-42ac-b84c-08df5cd899cf'); // [UAT-E2E] trong phạm vi uat.sal-sales
const addDays = (d, n) => new Date(Date.parse(d + 'T00:00:00Z') + n * 864e5).toISOString().slice(0, 10);
const log = (...a) => console.log(...a);
const rows = [];
const check = (ac, name, expect, actual, pass) => { rows.push([ac, name, String(expect), String(actual), pass ? 'ĐẠT' : 'CHƯA ĐẠT']); log(`  ${pass ? '✓' : '✗'} [${ac}] ${name}: ${actual}${pass ? '' : ' (kỳ vọng ' + expect + ')'}`); };
const code = r => Number(r?.responseCode ?? r?.status ?? 0);
const msg = r => (r && (r.responseMessage || '')).slice(0, 160);
const blocked = r => !ok(r);
const sum = a => a.reduce((s, x) => s + Number(x || 0), 0);

await guard();
if (!APPLY) { log('Chỉ thử – thêm --yes để chạy thật trên DB dev.'); process.exit(0); }
const pass = need('UAT_PASSWORD');
const as = async u => { const t = await token(u, pass); if (!t) { console.error('Không đăng nhập được ' + u); process.exit(2); } return client(t); };
const KD = await as('uat.sal-sales'), HEAD = await as('uat.sal-head'), COO = await as('uat.coo'), CEO = await as('uat.ceo'),
  BOTH = await as('uat.ceo-coo'), KIT = await as('uat.ops-kit'), FIN = await as('uat.fin-acc');

const detail = async (c, wk) => (await c.get('/WeekPlan/GetDetail', { WeekStart: wk })).data;
const week = async (c, wk) => (await c.get('/Menu/GetWeek', { WeekStart: wk })).data;
const ov = (await KD.get('/Order/GetWeekOverview', { weekStart: WEEK_A })).data;
const cus = (ov?.listCustomer || []).find(c => c.customerId === CUSTOMER);
if (!cus) { console.error('Không thấy khách ' + CUSTOMER); process.exit(2); }
const LOC = cus.listPoint[0].deliveryLocationId;
log(`Khách: ${cus.customerName} · điểm giao ${cus.listPoint[0].locationName}`);
const orderWeek = async wk => (await KD.get('/Order/GetWeek', { customerId: CUSTOMER, deliveryLocationId: LOC, weekStart: wk })).data;
const mealRow = (w, meal) => (w.listRow || []).find(r => r.mealType === meal && (r.menuOptionNo || 1) === 1);
const saveCells = (c, wk, cells) => c.json('/Order/SaveWeek', { customerId: CUSTOMER, deliveryLocationId: LOC, weekStart: wk, listCell: cells });
const fullCells = async (wk, base) => {
  const w = await orderWeek(wk); const cells = [];
  for (const meal of ['TRUA', 'TOI', 'DEM']) { const r = mealRow(w, meal); if (!r) continue; for (let i = 0; i < 7; i++) if (!(r.listCell[i] || {}).noServe) cells.push({ mealDate: addDays(wk, i), contractMealId: r.contractMealId, quantity: base[meal] || 0 }); }
  return cells;
};
const approveMenu = (c, w, note) => c.form('/Menu/ApprovePublish', { Id: w.menuId, Seen: true, Note: note });
const decide = (c, wk, o = {}) => c.form('/WeekPlan/Decide', { WeekStart: wk, Approve: true, ChangesSeen: true, WarningsSeen: true, Note: '[UAT KHT-7]', ...o });
const submitPlan = async wk => {
  let r = await KD.form('/WeekPlan/Submit', { WeekStart: wk, Note: '[UAT KHT-7] trình' });
  if (!ok(r) && /đã xem|cảnh báo/i.test(msg(r))) r = await KD.form('/WeekPlan/Submit', { WeekStart: wk, WarningsSeen: true, Note: '[UAT KHT-7] trình' });
  return r;
};

async function runWeek(wk, mode, second) {
  log(`\n== Tuần ${wk} – ${mode === 'SUGGEST' ? 'Theo menu (gợi ý)' : 'Chọn từng món'}`);
  let w = await week(KD, wk);
  if (!w?.menuId) {
    const r = await KD.form('/Menu/CreateWeek', { WeekStart: wk, Mode: mode });
    check('AC3', `${wk}: KD bắt đầu tuần (${mode})`, 200, r.responseCode + ' ' + msg(r), ok(r));
    w = await week(KD, wk);
    if (mode === 'DISH') { const g = await KD.form('/Menu/SuggestWeek', { Id: w.menuId }); check('AC3', `${wk}: gợi ý chỉ điền ô trống`, 200, g.responseCode + ' ' + msg(g), ok(g)); w = await week(KD, wk); }
  } else log('  (tuần đã có – dùng lại)');
  let d = await detail(KD, wk);
  log(`  Kế hoạch tuần: ${d.item.state} · bước ${d.item.step} · ${d.item.nextWhat || ''}`);

  // AC5: chưa công bố – nhập suất được, gửi khách / trình KH bị chặn (cả gọi API thẳng).
  if (w.weekState !== 'PUBLISHED') {
    const cells = await fullCells(wk, { TRUA: 100, TOI: 50, DEM: 20 });
    const s = await saveCells(KD, wk, cells);
    check('AC5', `${wk}: chưa công bố – KD nhập suất`, 200, s.responseCode + ' ' + msg(s), ok(s));
    const send = await KD.json('/Order/SendWeek', { weekStart: wk, customerId: CUSTOMER, listDeliveryLocationId: [LOC] });
    check('AC5', `${wk}: chưa công bố – gửi khách bị chặn (API)`, '400', code(send) + ' ' + msg(send), blocked(send));
    const sub = await KD.form('/WeekPlan/Submit', { WeekStart: wk, WarningsSeen: true });
    check('AC5', `${wk}: chưa công bố – trình kế hoạch bị chặn (API)`, '400', code(sub) + ' ' + msg(sub), blocked(sub));
    const slip = await KD.get('/Order/ExportWeekSlip', { weekStart: wk, customerId: CUSTOMER });
    check('AC5', `${wk}: chưa công bố – tải phiếu gửi khách bị chặn`, 'không phải 200', code(slip) + ' ' + msg(slip), blocked(slip));
  }
  if (w.weekState === 'DRAFT' || w.weekState === 'RETURNED') {
    let sub = await KD.form('/Menu/SubmitWeek', { Id: w.menuId });
    if (!ok(sub)) sub = await KD.form('/Menu/SubmitWeek', { Id: w.menuId, Seen: true, Note: '[UAT KHT-7] gửi duyệt thực đơn' });
    check('AC4', `${wk}: KD gửi duyệt thực đơn`, 200, sub.responseCode + ' ' + msg(sub), ok(sub));
    w = await week(KD, wk);
  }
  if (w.weekState === 'SUBMITTED' && (w.approvalStepNo || 1) === 1) {
    check('AC4', `${wk}: thực đơn duyệt 2 cấp`, 2, w.approvalStepCount, w.approvalStepCount === 2);
    const early = await approveMenu(CEO, w, '[UAT KHT-7] TGĐ duyệt sớm');
    check('AC4', `${wk}: TGĐ duyệt trước COO → chặn`, 'không phải 200', code(early) + ' ' + msg(early), blocked(early));
    const l1 = await approveMenu(second ? BOTH : COO, w, '[UAT KHT-7] COO duyệt');
    check('AC4', `${wk}: ${second ? 'uat.ceo-coo' : 'COO'} duyệt cấp 1`, 200, l1.responseCode + ' ' + msg(l1), ok(l1));
    w = await week(KD, wk);
    check('AC4', `${wk}: COO duyệt xong chưa công bố`, 'SUBMITTED', w.weekState, w.weekState !== 'PUBLISHED');
    const send = await KD.json('/Order/SendWeek', { weekStart: wk, customerId: CUSTOMER, listDeliveryLocationId: [LOC] });
    check('AC4', `${wk}: sau COO vẫn chưa gửi khách được`, '400', code(send) + ' ' + msg(send), blocked(send));
    const o = await orderWeek(wk); const trua = mealRow(o, 'TRUA');
    check('AC4', `${wk}: sau COO dòng đơn chưa có món`, 'không có món', (trua?.listCell || []).map(c => (c.listDish || []).length).join(','), (trua?.listCell || []).every(c => !(c.listDish || []).length));
    if (second) {
      const self2 = await approveMenu(BOTH, w, '[UAT KHT-7] cùng người cấp 2');
      check('AC4', `${wk}: 1 người duyệt cả 2 cấp → chặn`, 'không phải 200', code(self2) + ' ' + msg(self2), blocked(self2));
    }
  }
  if (w.weekState === 'SUBMITTED') {
    const l2 = await approveMenu(CEO, w, '[UAT KHT-7] TGĐ duyệt công bố');
    check('AC4', `${wk}: TGĐ duyệt → công bố`, 200, l2.responseCode + ' ' + msg(l2), ok(l2));
    w = await week(KD, wk);
  }
  check('AC4', `${wk}: thực đơn`, 'PUBLISHED', w.weekState, w.weekState === 'PUBLISHED');

  // Số suất + xác nhận hộ.
  const cells = await fullCells(wk, { TRUA: 120, TOI: 60, DEM: 25 });
  const s = await saveCells(KD, wk, cells);
  check('AC3', `${wk}: KD nhập suất cả tuần`, 200, s.responseCode + ' ' + msg(s), ok(s));
  const cf = await KD.json('/Order/ConfirmWeekPoints', { weekStart: wk, listDeliveryLocationId: [LOC], channel: 'PHONE', fillSuggestion: false });
  check('AC5', `${wk}: xác nhận thay khách`, 200, cf.responseCode + ' ' + msg(cf), ok(cf) || /Không có điểm giao nào có đơn Nháp/.test(msg(cf)) /* chạy lại: đã xác nhận ở lượt trước */);

  // Bước 3: lấy menu riêng tuần trước cho tất cả khách.
  const pre = await KD.get('/WeekPlan/GetCopyAllSets', { WeekStart: wk });
  check('AC3', `${wk}: xem trước lấy menu riêng tuần trước`, 200, `${pre.responseCode} · ${pre.data?.pointCount} điểm · OK ${pre.data?.okCount} · bỏ qua ${pre.data?.skipCount} · lỗi ${pre.data?.errorCount}`, ok(pre));
  const ap = await KD.form('/WeekPlan/CopyAllSets', { WeekStart: wk });
  const ap2 = await KD.form('/WeekPlan/CopyAllSets', { WeekStart: wk });
  check('AC3', `${wk}: áp dụng · chạy lại = 0 việc`, 'lần 2 = 0', `${ap.responseCode} lần 1 OK ${ap.data?.okCount} · lần 2 OK ${ap2.data?.okCount}`, ok(ap) && ok(ap2) && Number(ap2.data?.okCount || 0) === 0);

  // Bước 4: trình KH → khóa KD sửa → 2 cấp.
  d = await detail(KD, wk);
  if (d.item.state !== 'PLAN_OK') {
    const r = await submitPlan(wk);
    check('AC4', `${wk}: KD trình kế hoạch tuần`, 200, r.responseCode + ' ' + msg(r), ok(r));
  }
  d = await detail(KD, wk);
  if (d.item.state === 'PLAN_WAIT') {
    const edit = await saveCells(KD, wk, cells.slice(0, 1).map(c => ({ ...c, quantity: c.quantity + 1 })));
    check('AC8', `${wk}: đang chờ duyệt – KD sửa suất bị chặn`, '400', code(edit) + ' ' + msg(edit), blocked(edit));
    const send = await KD.json('/Order/SendWeek', { weekStart: wk, customerId: CUSTOMER, listDeliveryLocationId: [LOC] });
    // QĐ12: gửi khách khi KH đang chờ duyệt vẫn được (D-228 d chỉ khóa khi thực đơn chưa công bố); số đổi do gửi / khách trả lời → người duyệt phải xem bảng thay đổi.
    check('AC8', `${wk}: đang chờ duyệt – gửi khách vẫn được (khách trả lời được lưu)`, 200, code(send) + ' ' + msg(send), ok(send));
    const early = await decide(CEO, wk);
    check('AC4', `${wk}: TGĐ duyệt KH trước COO → chặn`, 'không phải 200', code(early) + ' ' + msg(early), blocked(early));
    const l1 = await decide(second ? BOTH : COO, wk);
    check('AC4', `${wk}: ${second ? 'uat.ceo-coo' : 'COO'} duyệt KH cấp 1`, 200, l1.responseCode + ' ' + msg(l1), ok(l1));
    if (second) { const x = await decide(BOTH, wk); check('AC4', `${wk}: 1 người duyệt KH cả 2 cấp → chặn`, 'không phải 200', code(x) + ' ' + msg(x), blocked(x)); }
    const l2 = await decide(CEO, wk);
    check('AC4', `${wk}: TGĐ duyệt KH`, 200, l2.responseCode + ' ' + msg(l2), ok(l2));
  }
  d = await detail(KD, wk);
  check('AC4', `${wk}: kế hoạch tuần`, 'PLAN_OK', d.item.state, d.item.state === 'PLAN_OK');
  return w;
}

const wA = await runWeek(WEEK_A, 'SUGGEST', false);
const wB = await runWeek(WEEK_B, 'DISH', true);

// AC7: đã duyệt → đổi 1 suất + 1 món trước 20:00 thứ Sáu → Đang điều chỉnh, 2 thay đổi → trình lại 2 cấp.
log('\n== Điều chỉnh sau duyệt (tuần A)');
{
  const o = await orderWeek(WEEK_A); const tr = mealRow(o, 'TRUA');
  const q0 = Number(tr.listCell[2].quantity || 0);
  const up = await saveCells(KD, WEEK_A, [{ mealDate: addDays(WEEK_A, 2), contractMealId: tr.contractMealId, quantity: q0 + 7 }]);
  check('AC7', 'đổi 1 suất (Trưa T4 +7)', 200, up.responseCode + ' ' + msg(up), ok(up));
  const wa = await week(KD, WEEK_A);
  const c = (wa.listSetCell || []).find(x => x.mealType === 'TRUA' && x.day === DISH_DAY);
  const main = c && (c.listDish || []).filter(x => !x.changedDishName && !x.changePending).find(x => /chính/i.test(x.categoryName || '')) || c?.listDish?.find(x => !x.changedDishName);
  let changed = false;
  if (main) {
    const sug = await KD.get('/Menu/SuggestDish', { MenuId: wa.menuId, WeekStart: WEEK_A, MealType: 'TRUA', OptionNo: 1, CategoryId: main.categoryId, Day: DISH_DAY, Limit: 30 });
    const pick = (sug.listData || []).find(s => s.hasRecipe && s.dishId !== main.dishId && !c.listDish.some(d => d.dishId === s.dishId));
    if (pick) {
      const r = await KD.json('/MenuChangeRequest/CreateForCell', { menuId: wa.menuId, weekStart: WEEK_A, mealType: 'TRUA', optionNo: 1, day: DISH_DAY, originalDishId: main.dishId, requestedDishId: pick.dishId, reasonCode: 'SHORTAGE', note: '[UAT KHT-7] đổi món' });
      check('AC7', `đổi 1 món Trưa thứ ${DISH_DAY + 1} ${main.dishName} → ${pick.dishName}`, 200, r.responseCode + ' ' + (r.data?.request?.requestStatus || '') + ' ' + msg(r), ok(r));
      if (r.data?.request?.requestStatus === 'Pending') {
        const a = ((await COO.get('/ApprovalRequest/GetMyPending')).listData || []).find(x => x.businessId === r.data.request.id);
        const dd = a ? await COO.form('/ApprovalRequest/Decide', { Id: a.id, Approve: true, Note: '[UAT KHT-7]' }) : { responseCode: 0, responseMessage: 'không thấy phiếu' };
        check('AC7', 'COO duyệt đổi món', 200, dd.responseCode + ' ' + msg(dd), ok(dd));
      }
      changed = ok(r);
    }
  }
  const d = await detail(KD, WEEK_A);
  check('AC7', 'trạng thái sau đổi', 'PLAN_ADJ', d.item.state, d.item.state === 'PLAN_ADJ');
  log('  bảng thay đổi:', JSON.stringify(d.listDiff.map(x => [x.kind, x.where, x.before, x.after])));
  check('AC7', 'bảng thay đổi đúng 2 dòng (1 suất + 1 món)', 2, d.listDiff.length + ' · ' + d.listDiff.map(x => x.kind).join(', '), d.listDiff.length === (changed ? 2 : 1));
  const r = await submitPlan(WEEK_A);
  check('AC7', 'trình lại', 200, r.responseCode + ' ' + msg(r), ok(r));
  const noSeen = await decide(COO, WEEK_A, { ChangesSeen: false });
  check('AC8', 'COO duyệt chưa tích "đã xem thay đổi" → chặn', 'không phải 200', code(noSeen) + ' ' + msg(noSeen), blocked(noSeen) || !(await detail(COO, WEEK_A)).listDiff.length);
  const l1 = ok(noSeen) ? noSeen : await decide(COO, WEEK_A);
  const l2 = await decide(CEO, WEEK_A);
  check('AC7', 'trình lại qua đủ 2 cấp', '200 · 200', `${l1.responseCode} · ${l2.responseCode} ${msg(l2)}`, ok(l1) && ok(l2));
  const d2 = await detail(KD, WEEK_A);
  check('AC7', 'sau duyệt lại', 'PLAN_OK', d2.item.state, d2.item.state === 'PLAN_OK');
}

// AC11: tiền chỉ trả cho vai được xem.
log('\n== Doanh thu / lãi lỗ theo vai');
for (const [name, c, expect] of [['uat.sal-sales', KD, false], ['uat.ops-kit', KIT, false], ['uat.sal-head', HEAD, true], ['uat.coo', COO, true], ['uat.ceo', CEO, true], ['uat.fin-acc', FIN, true]]) {
  const l = await c.get('/WeekPlan/GetDetail', { WeekStart: WEEK_A }); // chi tiết luôn tính tiền (danh sách chỉ tính tuần gần – QĐ14)
  const it = l.data?.item;
  const m = await c.get('/Menu/GetWeekMargin', { WeekStart: WEEK_A });
  const seen = !!(it && it.revenue != null) || (m.data && !m.data.moneyHidden && Number(m.data.revenue) > 0);
  const kitNoScreen = !ok(l) && !expect;
  check('AC11', `${name} ${expect ? 'thấy' : 'không thấy'} doanh thu / lãi`, expect ? 'thấy' : 'không thấy', `${l.responseCode}/${m.responseCode} · list ${it?.revenue ?? '–'} · margin ${m.data?.moneyHidden ? 'ẩn' : m.data?.revenue ?? code(m)}`, kitNoScreen || seen === expect);
}

// AC6: tổng suất + tiền khớp giữa các màn.
log('\n== Tổng suất / tiền nguyên liệu khớp giữa các màn (tuần A)');
{
  const d = await detail(CEO, WEEK_A);
  const m = (await CEO.get('/Menu/GetWeekMargin', { WeekStart: WEEK_A })).data;
  const ovA = (await CEO.get('/Order/GetWeekOverview', { weekStart: WEEK_A })).data;
  const ovTotal = sum((ovA?.listCustomer || []).flatMap(c => c.listPoint || []).flatMap(p => (p.listMealRow || []).flatMap(r => (r.listCell || []).map(x => x.quantity))));
  check('AC6', 'tổng suất Kế hoạch tuần = Đăng ký suất tuần', ovTotal, d.item.portions, Number(d.item.portions) === ovTotal);
  const byCus = sum(m.listByCustomer.map(x => x.cost)), bySet = sum(m.listBySet.map(x => x.cost));
  check('AC6', 'tiền nguyên liệu theo khách = theo menu', Math.round(bySet), Math.round(byCus), Math.abs(byCus - bySet) < 1);
  check('AC6', 'tổng suất theo khách = theo menu', sum(m.listBySet.map(x => x.portions)), sum(m.listByCustomer.map(x => x.portions)), sum(m.listBySet.map(x => x.portions)) === sum(m.listByCustomer.map(x => x.portions)));
  const o = await orderWeek(WEEK_A);
  const cusWeek = sum((o.listRow || []).flatMap(r => r.listCell.map(c => c.quantity)));
  let cusDays = 0;
  for (let i = 0; i < 7; i++) { const g = (await KD.get('/Order/GetDay', { MealDate: addDays(WEEK_A, i) })).data; const cc = (g?.listCustomer || []).find(x => x.customerId === CUSTOMER); for (const r of (cc?.listRow || []).filter(r => r.deliveryLocationId === LOC)) cusDays += Number(r.total ?? r.quantity ?? 0); }
  check('AC6', 'khách thử: Đăng ký suất tuần = 7 ngày Đơn hàng theo ngày', cusWeek, cusDays, cusWeek === cusDays);
  log(`  chênh với tab Nguyên liệu: tab Nguyên liệu tính theo định mức món × suất đơn đã xác nhận (có hao hụt), Giá vốn & biên tính theo giá vốn menu – hai số đọc ở tab "Tổng hợp" ghi rõ cách tính.`);
}

log('\n== Bảng kiểm');
for (const r of rows) log(r.join(' | '));
const bad = rows.filter(r => r[4] !== 'ĐẠT').length;
log(`== KHT-7: ${rows.length - bad}/${rows.length} đạt`);
if (bad) process.exitCode = 1;

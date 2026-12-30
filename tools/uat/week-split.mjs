// KHT-FIX-3 mục 6.6: TRỌN LUỒNG BỮA SÁNG CHIA 3 LỰA CHỌN, đúng vai, số tính tay theo TỪNG LỰA CHỌN.
//   Chặng plan làm hẳn trên giao diện (Chrome): Kinh doanh lập thực đơn → COO, Tổng giám đốc duyệt → chia suất ở bước 2 → tải phiếu, khách sửa, đọc phiếu
//   → xác nhận thay khách → trình → COO → Tổng giám đốc duyệt kế hoạch. Các chặng sau: thao tác qua API đúng vai (như week-full.mjs) + ảnh màn hình.
//   --phase plan : Thứ 4 tuần trước, 09:00 · buy : Thứ 2, 08:00 · lock : Thứ 3, 20:30 · day : Thứ 4, 05:00 (nấu, chia, giao, đối soát)
// Dữ liệu nền: week-full.seed.sql rồi week-split.seed.sql. Chỉ chạy trên DB thử.
// Dùng: UAT_API=… UAT_FE=… UAT_PASSWORD=… node tools/uat/week-split.mjs --yes --phase plan [--week 2027-08-30] [--out <thư mục ảnh>]
// Số tính tay (Sáng Thứ 4, Nhà ăn A): Kinh doanh chia 170 / 80 / 50 = 300; khách sửa phiếu Lựa chọn 2 = 100 → 170 / 100 / 50 = 320.
import fs from 'node:fs';
import path from 'node:path';
import { APPLY, guard, token, client, ok, need, API } from './lib.mjs';
import { launch, sleep } from './browser.mjs';
import { setCells, unzip } from './xlsx-edit.mjs';

const arg = (k, d) => { const i = process.argv.indexOf('--' + k); return i > 0 ? process.argv[i + 1] : d; };
const W = arg('week', '2027-08-30'), PHASE = arg('phase', 'plan'), OUT = arg('out', 'week-split-anh');
const add = (d, n) => new Date(Date.parse(d + 'T00:00:00Z') + n * 864e5).toISOString().slice(0, 10);
const D = add(W, 2), CUS = 'c9d9a015-2548-42ac-b84c-08df5cd899cf', A = '8c86a9fa-fb87-405a-eb97-08df5cd899e3';
const id = (k, n) => `a0000099-0000-0000-0000-0000000000${k}${n}`;
const XOI = id('d', 4), MIEN = id('d', 5), BANH = id('d', 6), I_THIT = id('c', 1), I_GAO = id('c', 2), I_GA = id('c', 3);
const DISH = [XOI, MIEN, BANH], DN = { [XOI]: 'xôi thịt', [MIEN]: 'miến gà', [BANH]: 'bánh gạo' }, ING = { [XOI]: I_THIT, [MIEN]: I_GA, [BANH]: I_GAO };
const NAME = { [I_THIT]: 'thịt', [I_GAO]: 'gạo', [I_GA]: 'gà' }, PRICE = { [I_THIT]: 150000, [I_GAO]: 20000, [I_GA]: 100000 };
const FIRST = [170, 80, 50], Q = [170, 100, 50], SUM = 320, KG = [0.2, 0.125, 0.08];
const HAND = { [I_THIT]: Q[0] * KG[0], [I_GA]: Q[1] * KG[1], [I_GAO]: Q[2] * KG[2] }; // 34 · 12,5 · 4 kg
const COST = Object.entries(HAND).reduce((s, [k, v]) => s + v * PRICE[k], 0), REV = SUM * 20000; // 6.430.000 · 6.400.000

const rows = [], r2 = v => Math.round(Number(v || 0) * 100) / 100;
const msg = r => String(r?.responseMessage || r?.message || r?.title || '').slice(0, 220);
const check = (role, what, expect, actual, pass) => { rows.push(pass); console.log(`${pass ? '✓' : '✗'} [${role}] ${what}: ${actual}${pass ? '' : '  (mong đợi: ' + expect + ')'}`); return pass; };
const must = (role, what, r) => check(role, what, 200, `${r?.responseCode ?? r?.status} ${msg(r)}`, ok(r));
const eq = (role, what, hand, got) => check(role, what, r2(hand), `${r2(got)} (tính tay ${r2(hand)})`, Math.abs(r2(hand) - r2(got)) < 0.011);
const same = (role, what, hand, got) => check(role, what, JSON.stringify(hand), JSON.stringify(got), JSON.stringify(hand) === JSON.stringify(got));

await guard();
if (!APPLY) { console.log('Chỉ thử – thêm --yes để chạy thật trên DB thử.'); process.exit(0); }
const PASS = need('UAT_PASSWORD'), C = {};
const as = async u => { if (C[u]) return C[u]; const t = await token(u, PASS); if (!t) throw new Error('Không đăng nhập được ' + u); return C[u] = Object.assign(client(t), { tok: t }); };
const KD = await as('uat.sal-sales');
const week = async () => (await KD.get('/Menu/GetWeek', { WeekStart: W })).data;
/** Số suất Sáng Thứ 4 của Nhà ăn A theo Lựa chọn 1, 2, 3 – đọc từ đơn. */
const split = async () => { const x = (await KD.get('/Order/GetWeek', { CustomerId: CUS, DeliveryLocationId: A, WeekStart: W })).data; const o = [0, 0, 0]; for (const r of (x.listRow || []).filter(r => r.mealType === 'SANG')) { const n = r.menuOptionNo || 1; if (n <= 3) o[n - 1] += Number(r.listCell[2]?.quantity || 0); } return o; };
const list = r => r.listData || r.data?.listData || (Array.isArray(r.data) ? r.data : []);
fs.mkdirSync(OUT, { recursive: true });
let b; const shot = n => b.shot(path.join(OUT, n + '.png'));
const ui = async (user, go) => {
  if (!b) {
    b = await launch({ width: 1366, height: 900 });
    // Đồng hồ trình duyệt trùng đồng hồ thử của máy chủ (BusinessRules__TestClockNow) – màn "hôm nay" mở đúng ngày.
    const now = { plan: add(W, -5) + 'T09:00:00', buy: W + 'T08:00:00', lock: add(W, 1) + 'T20:30:00', day: D + 'T05:00:00' }[PHASE];
    await b.send('Page.addScriptToEvaluateOnNewDocument', { source: `(()=>{const off=new Date("${now}")-Date.now();const D=Date;class FD extends D{constructor(...a){if(a.length===0)super(D.now()+off);else super(...a)}static now(){return D.now()+off}};window.Date=FD})()` });
  }
  await b.login(user, PASS); await b.go(go); await sleep(2500); await b.settle(1200); };
const press = async sel => { const good = await b.waitFor(`(()=>{const x=document.querySelector(${JSON.stringify(sel)});return !!x&&!x.disabled})()`, 20000); if (!good) return false; await b.js(`document.querySelector(${JSON.stringify(sel)}).click()`); await sleep(1200); return true; };
const tick = sel => b.js(`document.querySelectorAll(${JSON.stringify(sel)}).forEach(c=>{if(!c.checked){c.click()}})`);
const modal = () => b.js(`([...document.querySelectorAll('.modal.show .modal-content')].pop()||{}).innerText||''`);
const step = n => `week-plan?week=${W}&step=${n}`;

if (PHASE === 'plan') {
  await (await as('uat.ops-kit-head')).form('/StandardCost/Recalculate', { ListDishId: DISH.join(','), EffectiveFrom: W });
  // 1. Kinh doanh lập thực đơn: khung trống, tự chọn 3 món sáng Thứ 4
  await ui('uat.sal-sales', 'week-plan');
  if (!(await week())?.menuId) {
    await b.click('Lập kế hoạch tuần'); await sleep(1500);
    await b.type('.modal.show [data-mo]', String(Number(W.slice(5, 7)) - 1)); await sleep(700);
    await press(`.modal.show [data-w="${W}"]`); await press('[name=mwcWay][value=BLANK]'); await shot('01-lap-tuan'); await press('#mwcOk'); await sleep(4000); await b.settle(1500);
  }
  let w = await week();
  const opt = m => w.listMeal.find(x => x.mealType === m)?.listOption.length;
  same('KD', 'Tuần mới mở sẵn Sáng 3 · Đêm 2 lựa chọn (D-232 a)', [3, 2], [opt('SANG'), opt('DEM')]);
  await b.go(step(1)); await sleep(2500); await press('[data-lcm=SANG]');
  for (let o = 1; o <= 3; o++) {
    await press(`[data-lc="${o}|1|3"]`); await sleep(1500); await b.type('#lcQ', 'WF'); await sleep(1500);
    check('KD', `Bước 1: chọn món Lựa chọn ${o} Sáng T4 – ${DN[DISH[o - 1]]}`, 'chọn được', await press(`.modal.show [data-p="${DISH[o - 1]}"]`) ? 'đã chọn' : 'không thấy món', true); await sleep(2000);
  }
  w = await week(); same('KD', 'Ba lựa chọn đúng món', DISH, w.listMeal.find(x => x.mealType === 'SANG').listOption.map(o => o.listRow[0].listCell[2].dishId));
  await shot('02-buoc-1');
  const seen = async () => { await sleep(800); await tick('.modal.show input[type=checkbox]'); await sleep(300); };
  await press('[data-mw=submit]'); await seen(); await press('#mwdOk'); await sleep(3500);
  check('KD', 'Gửi duyệt thực đơn', 'SUBMITTED', (await week()).weekState, (await week()).weekState === 'SUBMITTED');
  for (const [u, r, n] of [['uat.coo', 'COO', '03-coo-duyet-thuc-don'], ['uat.ceo', 'TGĐ', '04-tgd-duyet-thuc-don']]) { await ui(u, step(1)); await press('[data-mw=approve]'); await seen(); await shot(n); await press('#mwdOk'); await sleep(3500); console.log(`  ${r}:`, await b.toast()); }
  check('TGĐ', 'Thực đơn công bố', 'PUBLISHED', (await week()).weekState, (await week()).weekState === 'PUBLISHED');

  // 2. Kinh doanh nhập 300 suất Sáng T4, mở khung chia 170 / 80 / 50
  await ui('uat.sal-sales', step(2));
  const open = async () => {
    await b.js(`(()=>{const q=document.querySelector('#owQ');q.value='Nhà ăn A';q.dispatchEvent(new Event('input',{bubbles:true}))})()`); await sleep(900);
    const cus = `[...document.querySelectorAll('.fw-desk tr.fw-cus')].find(t=>/Thử Luồng 4/.test(t.innerText))`;
    if (!await b.js(`!!${cus}.nextElementSibling?.matches('.ow5-pt,.ow5-ml')&&!!${cus}.nextElementSibling.offsetParent`)) { await b.js(`${cus}.click()`); await sleep(900); }
  };
  const V = `e=>e.offsetParent!==null`;
  await open();
  const rowS = `[...document.querySelectorAll('.fw-desk tr')].filter(${V}).find(t=>t.querySelector('[data-lcx]')&&/Sáng/.test(t.innerText))`;
  const type = async (sel, v) => { await b.js(`(()=>{const i=${sel};i.click();i.focus()})()`); await sleep(400); await b.js('document.activeElement.select&&document.activeElement.select()'); await b.send('Input.insertText', { text: String(v) }); await b.send('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13, text: '\r' }); await b.send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13 }); await sleep(2500); await b.settle(900); };
  const typeCell = v => type(`${rowS}.children[3].querySelector('.ow3-v,[data-owe],button,input')`, v);
  await typeCell(300); same('KD', 'Nhập tổng 300 → mặc định Lựa chọn 1', [300, 0, 0], await split());
  await open(); if (!await b.js(`[...document.querySelectorAll('.lcb')].some(${V})`)) { await b.js(`${rowS}.querySelector('[data-lcx]').click()`); await sleep(800); }
  const setOpt = (o, v) => type(`[...document.querySelectorAll('[data-lcq]')].filter(${V}).find(e=>/\\|${o}\\|2$/.test(e.dataset.lcq))`, v);
  await setOpt(2, FIRST[1]); await setOpt(3, FIRST[2]); await shot('05-chia-suat');
  same('KD', 'Chia suất ở bước 2', FIRST, await split());
  const barT = await b.js(`document.querySelector('[data-wpstepgo="2"] small').textContent`); check('KD', 'Thanh bước theo kịp số vừa nhập', '300 suất', barT, /· 300 suất/.test(barT));

  // 3. Phiếu Excel: tải → khách sửa Lựa chọn 2 từ 80 lên 100 → đọc lại
  await b.js(`document.querySelector('#owSend').click()`); await sleep(1200); await shot('06-tai-phieu'); await b.closeModals();
  const r = await fetch(`${API}/Order/ExportWeekSlip?CustomerId=${CUS}&DeliveryLocationId=${A}&WeekStart=${W}`, { headers: { Authorization: 'Bearer ' + KD.tok } });
  const f0 = path.join(OUT, 'phieu-gui.xlsx'), f1 = path.join(OUT, 'phieu-khach-gui-lai.xlsx'); fs.writeFileSync(f0, Buffer.from(await r.arrayBuffer()));
  const z = unzip(fs.readFileSync(f0)), xml = n => (z.find(([k]) => k === n)?.[1] || Buffer.alloc(0)).toString('utf8');
  const strip = s => s.replace(/<[^>]+>/g, ''), ss = [...xml('xl/sharedStrings.xml').matchAll(/<(?:x:)?si>([\s\S]*?)<\/(?:x:)?si>/g)].map(m => strip(m[1]));
  const cells = {}; for (const m of xml('xl/worksheets/sheet1.xml').matchAll(/<(?:x:)?c r="([A-Z]+\d+)"([^>]*?)(?:\/>|>([\s\S]*?)<\/(?:x:)?c>)/g)) cells[m[1]] = /t="s"/.test(m[2]) ? ss[Number(strip(m[3] || ''))] : strip(m[3] || '');
  const line = o => Number(Object.entries(cells).find(([k, v]) => /^B\d/.test(k) && v === 'Lựa chọn ' + o)?.[0].slice(1)) + 1, col = 'E'; // C = T2 … E = T4; hàng "Số suất" ngay dưới hàng tên lựa chọn
  const rowsX = [1, 2, 3].map(line); same('KD', 'Phiếu Excel có đủ 3 lựa chọn, đúng số', FIRST, rowsX.map(n => Number(cells[col + n])));
  setCells(f0, f1, { [col + rowsX[1]]: 100 });
  await b.upload('#owFiles', f1); await sleep(5000); const rep = (await modal()).replace(/\s+/g, ' '); await shot('07-doc-phieu'); await b.closeModals();
  check('KD', 'Đọc phiếu báo tổng cũ → mới', '300 → 320', rep.match(/tổng[^.]{0,40}/)?.[0] || rep.slice(0, 200), /300 → 320/.test(rep));
  same('KD', 'Số sau khi đọc phiếu, đúng từng lựa chọn', Q, await split());

  // 4. Xác nhận thay khách, trình, duyệt hai cấp
  must('KD', 'Xác nhận thay khách', await KD.json('/Order/ConfirmWeekPoints', { weekStart: W, listDeliveryLocationId: [A], channel: 'PHONE', fillSuggestion: false }));
  await ui('uat.sal-sales', step(4)); await press('[data-wp4=submit]'); await seen(); await press('.modal.show .modal-footer .btn.primary'); await sleep(3500);
  const st = async c => (await c.get('/WeekPlan/GetDetail', { WeekStart: W })).data;
  const COO = await as('uat.coo'), CEO = await as('uat.ceo');
  check('KD', 'Trình kế hoạch', 'PLAN_WAIT', (await st(CEO)).item.state, (await st(CEO)).item.state === 'PLAN_WAIT');
  for (const [u, n] of [['uat.coo', '08-coo-duyet'], ['uat.ceo', '09-tgd-duyet']]) { await ui(u, step(4)); await shot(n); await press('[data-wp4=approve]'); await seen(); await press('.modal.show .modal-footer .btn.orange, .modal.show .modal-footer .btn.primary'); await sleep(3500); }
  await b.go(step(4)); await sleep(3000); await shot('10-da-duyet');
  const d = await st(CEO), bd = d.board; check('TGĐ', 'Kế hoạch đã duyệt', 'PLAN_OK', d.item.state, d.item.state === 'PLAN_OK');
  eq('TGĐ', 'Bước 4: tổng suất', SUM, bd.portions); eq('TGĐ', 'Bước 4: doanh thu (320 × 20.000)', REV, bd.revenue); eq('TGĐ', 'Bước 4: nguyên liệu (34 × 150.000 + 12,5 × 100.000 + 4 × 20.000)', COST, bd.cost); eq('TGĐ', 'Bước 4: lãi', REV - COST, bd.profit);
  same('TGĐ', 'Bước 4: không báo thay đổi sau khi duyệt', 0, (d.listDiff || []).length);
  void COO;
}

const SAL = await as('uat.sal-head'), SCM = await as('uat.ops-scm-head'), CEO = await as('uat.ceo'), KIT = await as('uat.ops-kit'), KH = await as('uat.ops-kit-head'), WH = await as('uat.ops-wh'), QA = await as('uat.qa');
if (PHASE === 'buy') {
  const bo = (await SCM.get('/PurchasePlan/GetBoard', { From: W, Days: 5 })).data;
  const reqOf = ing => bo.listRow.find(x => x.ingredientId === ing)?.listCell.find(c => String(c.date || c.day).slice(0, 10) === D)?.required || 0;
  for (const [ing, v] of Object.entries(HAND)) eq('Mua hàng', `Cần mua ${NAME[ing]} Thứ 4 (kg)`, v, reqOf(ing));
  const sl = await SAL.json('/PurchaseRequest/CreateSlip', { note: '[UAT] bữa sáng 3 lựa chọn', source: 'WEEK', listMerge: [], listLine: Object.keys(HAND).map(ing => ({ ingredientId: ing, requiredDate: D, quantity: r2(HAND[ing]), unitId: 'f2921aa3-a1d8-4bf5-9c64-ed3bf1b4d696', supplierId: id('a', 1) })) });
  must('Trưởng KD', 'Lập phiếu mua Thứ 4', sl);
  must('TGĐ', 'Duyệt phiếu mua', await CEO.json('/PurchaseRequest/DecideSlip', { id: sl.data?.slip?.id, approve: true, listGroupKey: [] }));
  const po = list(await SAL.get('/PurchaseOrder/GetAll', { PurchaseRequestId: sl.data?.slip?.id, Page: 1, PageSize: 5 }))[0], pd = (await SAL.get('/PurchaseOrder/GetDetail', { id: po?.id })).data;
  eq('Trưởng KD', 'Tiền đơn mua', COST, (pd?.listLine || []).reduce((a, l) => a + Number(l.quantity ?? l.orderedQuantity) * Number(l.unitPrice), 0));
  must('Trưởng KD', 'Gửi nhà cung cấp', await SAL.json('/PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: [po?.id], channel: 'ZALO', note: '[UAT]' }));
}
if (PHASE === 'lock') {
  must('Trưởng KD', 'Khóa đơn Thứ 4', await SAL.form('/Order/LockByMealDate', { MealDate: D }));
  same('KD', 'Số từng lựa chọn sau khóa đơn', Q, await split());
}
if (PHASE === 'day') {
  const LOG = await as('uat.ops-log'), FIN = await as('uat.fin-acc');
  const wh0 = (await WH.get('/WarehouseToday/GetToday')).data.warehouseId, bd = (await WH.get('/PurchaseOrder/GetReceivingBundle', { supplierId: id('a', 1), date: D })).data;
  const open = (bd?.listLine || []).filter(l => Number(l.remaining) > 0);
  if (open.length) {
    const g = await WH.json('/GoodsReceipt/CreateMany', { warehouseId: wh0, receiptDate: D + 'T05:00:00', vehicleTemperatureC: 3, supplierId: id('a', 1), listLine: open.map(l => ({ ingredientId: l.ingredientId, listPurchaseOrderLineId: l.listPart.map(x => x.purchaseOrderLineId), receivedQuantity: l.remaining, supplierLotNumber: 'UAT-WS', productionDate: D, expiryDate: add(D, 4), temperatureC: 3 })) });
    must('Kho', 'Nhận đủ hàng theo đơn mua', g); const gr = g.data?.listReceipt?.[0];
    must('QA', 'Kết luận lô hàng', await QA.json('/QcInspection/Conclude', { id: gr?.qcInspectionId, listLine: (gr?.listLine || []).map(l => ({ goodsReceiptLineId: l.id, result: 'PASS', temperature: l.temperatureC ?? null, appearance: 'Đạt', packaging: 'Đạt' })) }));
  }
  const batches = list(await KH.get('/ProductionBatch/GetAll', { ProductionDate: D, Page: 1, PageSize: 50 })).filter(x => DISH.includes(x.dishId));
  same('Bếp trưởng', 'Mỗi lựa chọn một mẻ, đúng số suất', Q, DISH.map(x => batches.filter(y => y.dishId === x).reduce((a, y) => a + Number(y.plannedQuantity), 0)));
  must('Kho', 'Mở Xuất cho bếp', await WH.form('/MaterialIssue/SyncShiftIssues', { Date: D }));
  const mine = (await WH.get('/WarehouseToday/GetKitchenOut', { date: D })).data.listBatch.filter(x => batches.some(y => y.id === x.productionBatchId)).flatMap(x => x.listLine);
  for (const [ing, v] of Object.entries(HAND)) eq('Kho', `Phiếu xuất ca: ${NAME[ing]} (kg)`, v, mine.filter(l => l.ingredientId === ing).reduce((a, l) => a + Number(l.issueQuantity || 0), 0));
  for (const x of [...new Set(mine.map(l => l.materialIssueId).filter(Boolean))]) {
    let dd = (await WH.get('/MaterialIssue/GetDetail', { id: x })).data;
    for (const l of dd.listLine.filter(l => l.fresh && !l.lotConfirmed)) must('Kho', `Quét tem lô ${l.lotNumber}`, await WH.form('/MaterialIssue/ScanLot', { Id: x, Code: l.lotNumber }));
    if (dd.materialIssue.status === 'Draft') must('Kho', 'Ghi sổ phiếu ' + dd.materialIssue.issueNumber, await WH.form('/MaterialIssue/Post', { Id: x }));
  }
  await ui('uat.ops-kit-head', 'prod-kitchen-today'); await shot('11-bep-hom-nay');
  for (const y of batches.filter(y => y.status === 'Planned')) {
    must('Bếp', 'Bắt đầu nấu ' + DN[y.dishId], await KIT.form('/ProductionBatch/Start', { Id: y.id }));
    must('Bếp', 'Xong mẻ ' + DN[y.dishId], await KIT.json('/ProductionBatch/Complete', { id: y.id, coreTemperatureC: 82, producedQuantity: y.plannedQuantity, retainSample: true, note: '[UAT]' }));
  }
  const shifts = list(await KIT.get('/Shift/GetAllData')), morning = shifts.find(x => /sáng|sang/i.test((x.name || '') + (x.code || '')));
  let pb = (await KIT.get('/PackingOrder/GetBoard', { date: D })).data;
  const find = () => pb.listRow.find(r => /Luồng 4/.test(r.customerName) && /Nhà ăn A/.test(r.locationName) && r.listCell.some(c => DISH.includes(c.dishId)));
  if (!find() && morning) pb = (await KIT.get('/PackingOrder/GetBoard', { date: D, shiftId: morning.id })).data;
  let row = find(); same('Bếp', 'Phiếu chia Nhà ăn A: suất từng lựa chọn', Q, DISH.map(x => Number(row?.listCell.find(c => c.dishId === x)?.quantity || 0)));
  must('Bếp', 'Ghi đã chia đủ', await KIT.json('/PackingOrder/RecordResultMany', { date: D, shiftId: pb.shiftId, listCell: row.listCell.filter(c => Number(c.quantity) > 0).map(c => ({ orderId: row.orderId, dishId: c.dishId, damaged: 0 })) }));
  await ui('uat.ops-kit-head', 'log-packing-order'); await shot('12-chia-suat');
  const track = async () => ((await LOG.get('/DeliveryRoute/GetTrackBoard', { date: D })).data?.listRoute || []).find(r => r.listStop.some(x => /Luồng 4/.test(x.customerName)));
  let rt = await track(); if (!rt) { const veh = list(await LOG.get('/Vehicle/GetAllData')).find(v => v.status !== 'Inactive'); must('Điều phối', 'Lập chuyến', await LOG.json('/DeliveryRoute/Create', { deliveryDate: D, vehicleId: veh?.id, description: '[UAT] sáng', listOrderId: [row.orderId] })); rt = await track(); }
  must('Điều phối', 'Xếp hàng lên xe', await LOG.json('/DeliveryRoute/Load', { id: rt.id, note: '[UAT]' })); must('Điều phối', `Đếm, nhận ${SUM} suất`, await LOG.json('/DeliveryRoute/Pick', { id: rt.id, totalQuantity: SUM }));
  must('Điều phối', 'Xuất bến 65 °C', await LOG.form('/DeliveryRoute/Dispatch', { Id: rt.id, TemperatureC: 65, DeviceCode: '[DEMO]-NK' }));
  const s0 = rt.listStop[0]; eq('Điều phối', 'Số suất trên chuyến', SUM, s0.plannedMeals); must('Điều phối', 'Đến điểm', await LOG.form('/DeliveryStop/Arrive', { Id: s0.stopId }));
  const fd = new FormData(); fd.append('Resource', 'DeliveryOrder'); fd.append('RecordId', s0.deliveryOrderId); fd.append('File', new Blob([Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64')], { type: 'image/png' }), 'bb.png');
  const up = await (await fetch(API + '/DocumentFile/Upload', { method: 'POST', headers: { Authorization: 'Bearer ' + LOG.tok }, body: fd })).json();
  must('Điều phối', `Giao, khách nhận đủ ${SUM}`, await LOG.form('/DeliveryStop/Deliver', { Id: s0.stopId, TemperatureC: 63, DeliveredQuantity: SUM, AcceptedQuantity: SUM, ReceiverName: '[UAT] Chị Lan', PhotoUrl: up.data?.fileUrl || up.data?.url || up.data?.id }));
  const rb = async c => (await c.get('/OrderReconciliation/GetBoard', { From: D, To: D, CustomerId: CUS })).data;
  let bo = await rb(KD), rr = bo.listRow.find(x => x.orderId === row.orderId); same('KD', 'Đối soát: đặt / giao / nhận', [SUM, SUM, SUM], [rr?.ordered, rr?.delivered, rr?.accepted]);
  must('KD', 'Khách xác nhận', await KD.form('/OrderReconciliation/Reconcile', { OrderId: row.orderId, ServedQuantity: SUM, ReturnedQuantity: 0, WastedQuantity: 0, Remark: '[UAT]' }));
  rr = (await rb(KD)).listRow.find(x => x.orderId === row.orderId); must('KD', 'Chốt đối soát', await KD.form('/OrderReconciliation/Close', { Id: rr.reconciliationId }));
  eq('Kế toán', 'Tiền đối soát Thứ 4 (320 × 20.000)', REV, (await rb(FIN))?.closedAmount);
  await ui('uat.fin-acc', 'crm-reconciliation'); await shot('13-doi-soat');
}
if (b) { const e = b.drain(); check('Trình duyệt', 'Không lỗi JS / máy chủ', '0', `${e.js.length} JS · ${e.http.length} HTTP ${[...e.js, ...e.http].join(' ; ').slice(0, 300)}`, !e.js.length && !e.http.length); b.close(); }
const bad = rows.filter(x => !x).length;
console.log(`== ${PHASE}: ${rows.length - bad}/${rows.length} đạt`); process.exit(bad ? 1 : 0);

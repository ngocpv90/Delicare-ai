// MH-1.10 (D-217): đóng vai trọn chuỗi Mua hàng trên DB dev – mỗi bước bằng đúng tài khoản vai (uat.*), dữ liệu [DEMO].
//   UAT_PASSWORD=… node tools/uat/mh-1-10-e2e.mjs --out <thư mục ảnh + ket-qua.json>
// Vai: Kinh doanh (uat.sal-head) lập phiếu + gửi NCC · CEO (uat.ceo) duyệt · COO (uat.coo) KHÔNG duyệt được · Kho (uat.ops-wh) nhận hàng / lập đề nghị.
// ① phiếu tuần (nguồn WEEK) → CEO duyệt → gửi NCC → kho nhận đủ (đơn Đã nhận).
// ② có đơn đã gửi NCC + phần thiếu thêm (khách tăng suất) → chọn GỘP → CEO duyệt → báo bổ sung NCC → kho nhận 1 lần (1 phiếu nhận).
// ③ như ② nhưng TÁCH → đơn riêng → kho nhận 2 lần (mỗi đơn 1 phiếu).
// ④ kho lập đề nghị 2 mặt hàng → kinh doanh từ chối 1 (bắt buộc lý do), đưa 1 vào phiếu → kho thấy trạng thái.
// ⑤ phiếu lập tay: thiếu lý do bị chặn; có lý do → CEO thấy lý do trên phiếu.
// ⑥ NCC trễ hẹn: tab "NCC trễ hẹn" + hẹn lại bắt buộc lý do (số thiếu hiện lại khi quá hẹn – test Mh11CalcFixTests, không chờ được ngày qua trên trình duyệt).
// ⑦ CEO từ chối một phần: phiếu 2 nhóm ngày → duyệt 1 nhóm, từ chối 1 nhóm có lý do → phiếu Duyệt một phần, chỉ nhóm duyệt có đơn mua.
import fs from 'node:fs';
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const OUT = arg('--out', 'docs/uat-e2e/2026-12-23/MH-1/sau-1.10'); fs.mkdirSync(OUT, { recursive: true });
const PASS = process.env.UAT_PASSWORD; if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const b = await launch({});
const ok = [], bad = [], log = [];
const check = (name, cond, info = '') => { (cond ? ok : bad).push(name + (info ? ' – ' + info : '')); console.log(cond ? '  ĐẠT ' : '  LỖI ', name, info); };
const step = t => { log.push(t); console.log('\n' + t); };
const act = (path, json) => b.js(`Store.act(${JSON.stringify(path)}, { json: ${JSON.stringify(json)}, quiet: true, tables: [] }).then(x => ({ ok: x.ok, data: x.data, message: x.message }))`);
const actForm = (path, form) => b.js(`Store.act(${JSON.stringify(path)}, { form: ${JSON.stringify(form)}, quiet: true, tables: [] }).then(x => ({ ok: x.ok, data: x.data, message: x.message }))`);
const query = (path, params) => b.js(`Store.query(${JSON.stringify(path)}, ${JSON.stringify(params)}).then(x => ({ ok: x.ok, data: x.data, res: x.res, message: x.message }))`);
let who = '';
const as = async (user, screen) => { if (who !== user) { await b.login(user, PASS); who = user; } await b.go(screen + '?r=' + Date.now()); await sleep(1300); };
const shot = async name => { for (const w of [1366, 390]) { await b.size(w, w < 600 ? 844 : 900); await sleep(700); await b.shot(`${OUT}/${name}-${w}.png`); } await b.size(1366, 900); };

const used = new Set();
/** Nguyên liệu × ngày (từ ngày thứ 3) có NCC, có giá, chưa có đơn gửi NCC – mỗi kịch bản một ô khác nhau. */
async function findCell(skipDays = 2) {
  const draft = await act('PurchasePlan/GetSlipDraft', { scope: 'NONE' });
  const days = (draft.data.listDay || []).filter(z => !z.isLate).map(z => String(z.date).slice(0, 10));
  const ings = (await act('PurchasePlan/GetSlipRows', { listIngredientId: [] })).data.listIngredient;
  const sent = new Set((draft.data.listSentOrder || []).map(o => o.supplierId + '|' + String(o.date).slice(0, 10)));
  for (let k = 0; k < 80; k++) {
    const i0 = ings[(Date.now() + k * 17) % ings.length], d0 = days[(k % Math.max(1, days.length - skipDays)) + skipDays] || days[0];
    if (used.has(i0.id)) continue;
    const r0 = ((await act('PurchasePlan/GetSlipRows', { listIngredientId: [i0.id], listDay: [d0], pickSeed: 7 })).data.listLine || [])[0];
    if (r0 && r0.supplierId && r0.unitPrice > 0 && !sent.has(r0.supplierId + '|' + d0)) { used.add(i0.id); return { ing: i0, day: d0, row: r0, sup: r0.supplierId, days }; }
  }
  throw new Error('Không tìm được nguyên liệu × ngày chưa có đơn gửi NCC');
}
const line = (c, qty, day) => ({ ingredientId: c.ing.id, requiredDate: day || c.day, quantity: qty, unitId: c.row.unitId, supplierId: c.sup });
const slip = (c, lines, source, extra = {}) => act('PurchaseRequest/CreateSlip', { note: '[DEMO] MH-1.10 UAT', source, reason: source === 'HAND' ? '[DEMO] MH-1.10 lập tay – khách báo thêm' : null, pickSeed: 7, listLine: lines, listMerge: [], ...extra });
const decide = (id, approve, keys = [], reason = null) => act('PurchaseRequest/DecideSlip', { id, approve, listGroupKey: keys, reason });
const getSlip = async id => (await query('PurchaseRequest/GetSlip', { id })).data;
const bundle = async c => ((await query('PurchaseOrder/GetReceivingBundle', { supplierId: c.sup, date: c.day })).data || {});
const receive = async (c, ln, qty) => {
  // Chọn kho đúng như form nhận hàng (receive.js – defWh): kho lần trước của NCC nếu là kho nhận được, rồi kho nguyên liệu, rồi kho đầu tiên.
  const bd = await bundle(c);
  const wh = await b.js(`Store.ensure('Warehouse').then(() => { const whs = APP.receivingWarehouses(), raw = APP.rawWarehouseId && APP.rawWarehouseId();
    return [${JSON.stringify(bd.defaultWarehouseId || null)}, raw, (whs.find(w => w.WarehouseType === 'RAW') || {}).Id, (whs[0] || {}).Id].find(id => id && whs.some(w => w.Id === id)); })`);
  return act('GoodsReceipt/CreateMany', { warehouseId: wh, listLine: [{ ingredientId: c.ing.id, listPurchaseOrderLineId: ln.listPart.map(p => p.purchaseOrderLineId), receivedQuantity: qty, entryMethod: 'TYPED' }] });
};
const linesOf = async c => ((await bundle(c)).listLine || []).filter(l => l.ingredientId === c.ing.id);
const poStatus = async id => { const d = (await query('PurchaseOrder/GetDetail', { id })).data || {}; return d.status || (d.purchaseOrder || d.header || {}).status || JSON.stringify(d).match(/"status":"(\w+)"/)?.[1]; };

// Kho lọc: chỉ giữ ô mà form nhận hàng chưa có dòng của nguyên liệu (không lẫn đơn dở dang của lượt chạy trước).
let pool = [];
async function preparePool(n) {
  await as('uat.sal-head', 'scm-purchase');
  const cand = []; for (let i = 0; i < n; i++) cand.push(await findCell());
  await as('uat.ops-wh', 'scm-gr');
  for (const c of cand) if (!(await linesOf(c)).length) pool.push(c);
  console.log(`  (chọn ${pool.length}/${cand.length} ô nguyên liệu × ngày sạch)`);
}
const pickCell = async () => { if (!pool.length) throw new Error('Hết ô nguyên liệu × ngày sạch'); return pool.shift(); };

try {
  await preparePool(14);
  // ---------------------------------------------------------------- ①
  step('① Phiếu tuần → CEO duyệt → gửi NCC → kho nhận');
  await as('uat.sal-head', 'scm-purchase');
  const c1 = await pickCell();
  const s1 = await slip(c1, [line(c1, 20)], 'WEEK');
  check('① Kinh doanh lập phiếu nguồn Theo tuần', s1.ok && !!s1.data.slip, s1.message || (s1.data && s1.data.slip.requestNumber));
  const id1 = s1.data.slip.id;
  check('① Người lập không tự duyệt được', !(await decide(id1, true)).ok);
  await as('uat.coo', 'home');
  const coo = await decide(id1, true);
  check('① COO không duyệt được phiếu mua (chỉ CEO – MH-1.9)', !coo.ok, coo.message || '');
  await as('uat.ceo', 'wf-inbox?type=scm-pm'); await shot('1-ceo-hop-duyet');
  const d1 = await decide(id1, true);
  check('① CEO duyệt phiếu', d1.ok, d1.message || '');
  const g1 = (await getSlip(id1)).listGroup[0];
  check('① Duyệt xong có đơn mua cho NCC × ngày', !!g1.purchaseOrderId, g1.purchaseOrderNumber || '');
  await as('uat.sal-head', 'scm-purchase?tab=send'); await shot('1-kd-can-gui-ncc');
  check('① Kinh doanh ghi đã gửi NCC', (await act('PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: [g1.purchaseOrderId], channel: 'ZALO', note: '[DEMO] MH-1.10 ①' })).ok);
  await as('uat.ops-wh', 'scm-gr');
  let L1 = await linesOf(c1);
  check('① Kho thấy 1 dòng còn phải nhận 20', L1.length === 1 && L1[0].remaining === 20, JSON.stringify(L1.map(l => l.remaining)));
  await b.js(`APP.rcvOpen({ supplierId: ${JSON.stringify(c1.sup)}, date: ${JSON.stringify(c1.day)} })`); await b.waitFor(`!!document.querySelector('#rcvRoot .rcv-row')`, 20000); await sleep(800); await shot('1-kho-form-nhan');
  await b.js(`document.querySelectorAll('.modal [data-close]').forEach(x => x.click())`); await sleep(400);
  const r1 = await receive(c1, L1[0], 20);
  const st1 = r1.ok ? await poStatus(g1.purchaseOrderId) : '';
  check('① Kho nhận đủ 20 → 1 phiếu nhận, đơn Đã nhận', r1.ok && r1.data.listReceipt.length === 1 && /Received|Closed/.test(st1 || ''), (r1.message || '') + ' trạng thái đơn: ' + st1);

  // ---------------------------------------------------------------- ②
  step('② Khách tăng suất → thiếu → GỘP vào đơn đã gửi → kho nhận 1 lần');
  await as('uat.sal-head', 'scm-purchase');
  const c2 = await pickCell();
  const a2 = await slip(c2, [line(c2, 30)], 'DAY');
  await as('uat.ceo', 'home'); check('② Chuẩn bị: đơn gốc 30 duyệt', a2.ok && (await decide(a2.data.slip.id, true)).ok, a2.message || '');
  const po2 = (await getSlip(a2.data.slip.id)).listGroup[0].purchaseOrderId;
  await as('uat.sal-head', 'scm-purchase');
  check('② Chuẩn bị: đơn gốc gửi NCC', (await act('PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: [po2], channel: 'ZALO', note: '[DEMO] MH-1.10 ②' })).ok);
  const no2 = await slip(c2, [line(c2, 8)], 'DAY');
  check('② Phần thiếu thêm vào ngày đã gửi NCC: chưa chọn Gộp / Tách thì không lập được', !no2.ok, no2.message || '');
  const m2 = await slip(c2, [line(c2, 8)], 'DAY', { listMerge: [{ supplierId: c2.sup, day: c2.day, choice: 'MERGE' }] });
  check('② Chọn GỘP → lập phiếu', m2.ok, m2.message || '');
  await as('uat.ceo', 'home'); check('② CEO duyệt phần gộp', (await decide(m2.data.slip.id, true)).ok);
  await as('uat.sal-head', 'scm-purchase?tab=send'); await shot('2-kd-bao-bo-sung');
  const sendB = await b.js(`Store.query('PurchaseOrder/GetSendBoard').then(x => x.data).catch(e => null)`);
  const row2 = ((sendB && sendB.listToSend) || []).find(r => r.supplierId === c2.sup && String(r.date).slice(0, 10) === c2.day);
  const ln2 = row2 && (row2.listLine || []).find(l => l.ingredientId === c2.ing.id);
  check('② Tab gửi NCC: "Báo bổ sung" thêm 8, tổng 38, không tạo đơn thứ hai', !!row2 && row2.kind === 'ADD' && row2.listPurchaseOrderId.length === 1 && row2.listPurchaseOrderId[0] === po2 && !!ln2 && /^thêm 8 .*tổng 38 /.test(ln2.changeText || ''),
    row2 ? row2.kindName + ' · ' + (ln2 ? ln2.changeText : '') : 'không thấy dòng');
  check('② Kinh doanh báo bổ sung NCC', (await act('PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: [po2], channel: 'ZALO', note: '[DEMO] MH-1.10 ② bổ sung' })).ok);
  await as('uat.ops-wh', 'scm-gr');
  const L2 = await linesOf(c2);
  check('② Kho thấy 1 dòng gộp còn phải nhận 38', L2.length === 1 && L2[0].remaining === 38, JSON.stringify(L2.map(l => [l.remaining, l.waitText])));
  const r2 = await receive(c2, L2[0], 38);
  check('② Kho nhận 1 lần 38 → 1 phiếu nhận, không sự cố thiếu', r2.ok && r2.data.listReceipt.length === 1 && !(r2.data.listIssue || []).length, r2.message || '');

  // ---------------------------------------------------------------- ③
  step('③ Như ② nhưng TÁCH → kho nhận 2 lần');
  await as('uat.sal-head', 'scm-purchase');
  const c3 = await pickCell();
  const a3 = await slip(c3, [line(c3, 25)], 'DAY');
  await as('uat.ceo', 'home'); check('③ Chuẩn bị: đơn gốc 25 duyệt', a3.ok && (await decide(a3.data.slip.id, true)).ok, a3.message || '');
  const po3 = (await getSlip(a3.data.slip.id)).listGroup[0].purchaseOrderId;
  await as('uat.sal-head', 'scm-purchase');
  check('③ Chuẩn bị: đơn gốc gửi NCC', (await act('PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: [po3], channel: 'ZALO', note: '[DEMO] MH-1.10 ③' })).ok);
  const t3 = await slip(c3, [line(c3, 6)], 'DAY', { listMerge: [{ supplierId: c3.sup, day: c3.day, choice: 'SPLIT' }] });
  check('③ Chọn TÁCH → lập phiếu', t3.ok, t3.message || '');
  await as('uat.ceo', 'home'); check('③ CEO duyệt phần tách', (await decide(t3.data.slip.id, true)).ok);
  const po3b = (await getSlip(t3.data.slip.id)).listGroup[0].purchaseOrderId;
  check('③ Phần tách là đơn mua riêng', !!po3b && po3b !== po3);
  await as('uat.sal-head', 'scm-purchase');
  check('③ Kinh doanh gửi NCC đơn tách', (await act('PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: [po3b], channel: 'ZALO', note: '[DEMO] MH-1.10 ③ tách' })).ok);
  await as('uat.ops-wh', 'scm-gr');
  const L3 = await linesOf(c3);
  const l3m = L3.find(l => !l.splitOrderId), l3s = L3.find(l => l.splitOrderId);
  check('③ Kho thấy 2 dòng: đơn gốc 25 + đơn tách 6', !!l3m && !!l3s && l3m.remaining === 25 && l3s.remaining === 6, JSON.stringify(L3.map(l => [l.remaining, !!l.splitOrderId])));
  const r3a = await receive(c3, l3m, 25), r3b = await receive(c3, l3s, 6);
  check('③ Kho nhận 2 lần → mỗi đơn 1 phiếu', r3a.ok && r3b.ok && r3a.data.listReceipt.length === 1 && r3b.data.listReceipt.length === 1, (r3a.message || '') + (r3b.message || ''));

  // ---------------------------------------------------------------- ④
  step('④ Kho lập đề nghị → kinh doanh đưa vào phiếu / từ chối');
  await as('uat.sal-head', 'scm-purchase');
  const c4 = await pickCell(), c4b = await pickCell(); // chọn ô bằng tài khoản kinh doanh (kho không có quyền bảng Lập phiếu)
  await as('uat.ops-wh', 'scm-today');
  const need = c4.day;
  const req = await act('PurchaseRequest/Create', { note: '[DEMO] MH-1.10 đề nghị của kho', submit: false, requiredDate: need,
    listLine: [{ ingredientId: c4.ing.id, quantity: 12, unitId: c4.row.unitId, note: '[DEMO]' }, { ingredientId: c4b.ing.id, quantity: 7, unitId: c4b.row.unitId, note: '[DEMO]' }] });
  check('④ Kho lập đề nghị 2 mặt hàng', req.ok, req.message || '');
  await as('uat.sal-head', 'scm-purchase?tab=req');
  const sr = await act('PurchaseRequest/GetStoreRequests', { status: 'ALL' });
  // Đề nghị vừa lập: dòng của 2 mặt hàng, đang Chờ kinh doanh, cùng một đề nghị mới nhất.
  const cand = ((sr.data && sr.data.listRow) || []).filter(x => [c4.ing.id, c4b.ing.id].includes(x.ingredientId) && x.canReject).sort((a, z) => String(z.createdDate).localeCompare(String(a.createdDate)));
  const reqId = cand.length ? cand[0].requestId : null;
  const rows4 = cand.filter(x => x.requestId === reqId);
  check('④ Kinh doanh thấy 2 dòng đề nghị của kho', rows4.length >= 2, rows4.length + ' dòng');
  const rej = rows4.find(x => x.ingredientId === c4b.ing.id), take = rows4.find(x => x.ingredientId === c4.ing.id);
  const rid = rej && rej.requestId;
  check('④ Từ chối không lý do bị chặn', !(await act('PurchaseRequest/RejectStoreRequest', { id: rid, listLineId: [rej && rej.lineId], reason: '' })).ok);
  check('④ Từ chối 1 mặt hàng có lý do', (await act('PurchaseRequest/RejectStoreRequest', { id: rid, listLineId: [rej && rej.lineId], reason: '[DEMO] tuần này đủ hàng' })).ok);
  const s4 = await slip(c4, [line(c4, 12)], 'REQ', { listRequestLineId: [take && take.lineId] });
  check('④ Đưa mặt hàng còn lại vào phiếu mua', s4.ok, s4.message || '');
  await as('uat.ops-wh', 'scm-today?tab=req'); await shot('4-kho-trang-thai-de-nghi');
  const back = await act('PurchaseRequest/GetStoreRequests', { status: 'ALL' });
  const b4 = ((back.data && back.data.listRow) || []).filter(x => x.requestId === rid);
  const br = b4.find(x => x.ingredientId === c4b.ing.id), bt = b4.find(x => x.ingredientId === c4.ing.id);
  check('④ Kho thấy "Kinh doanh từ chối" + lý do', !!br && /từ chối/i.test(br.statusName) && /tuần này đủ hàng/.test(br.reason || br.note || ''), br ? br.statusName + ' · ' + (br.reason || '') : '');
  check('④ Kho thấy mặt hàng kia "Chờ CEO duyệt" + số phiếu', !!bt && /CEO/.test(bt.statusName) && !!bt.slipNumber, bt ? bt.statusName + ' · ' + bt.slipNumber : '');

  // ---------------------------------------------------------------- ⑤
  step('⑤ Phiếu lập tay');
  await as('uat.sal-head', 'scm-purchase');
  const c5 = await pickCell();
  const no5 = await act('PurchaseRequest/CreateSlip', { note: '[DEMO] MH-1.10 ⑤', source: 'HAND', reason: '', pickSeed: 7, listLine: [line(c5, 9)], listMerge: [] });
  check('⑤ Lập tay không có lý do bị chặn', !no5.ok, no5.message || '');
  const s5 = await slip(c5, [line(c5, 9)], 'HAND');
  check('⑤ Lập tay có lý do → Chờ CEO duyệt', s5.ok, s5.message || '');
  await as('uat.ceo', 'scm-purchase?slip=' + (s5.data && s5.data.slip.id));
  const v5 = await getSlip(s5.data.slip.id);
  check('⑤ CEO thấy lý do lập tay trên phiếu', /khách báo thêm/.test(JSON.stringify(v5)));
  await shot('5-ceo-phieu-lap-tay');
  check('⑤ CEO duyệt', (await decide(s5.data.slip.id, true)).ok);

  // ---------------------------------------------------------------- ⑥
  step('⑥ NCC trễ hẹn');
  await as('uat.sal-head', 'scm-purchase?tab=late'); await shot('6-kd-ncc-tre-hen');
  const lateTxt = await b.js(`document.querySelector('#content').innerText`);
  check('⑥ Có tab "NCC trễ hẹn" trên Mua hàng', /NCC trễ hẹn/.test(lateTxt));
  const rs = await actForm('PurchaseOrder/Reschedule', { Id: g1.purchaseOrderId, ExpectedDate: c1.day, Reason: '' });
  check('⑥ Hẹn lại không có lý do bị chặn', !rs.ok, rs.message || '');

  // ---------------------------------------------------------------- ⑦
  step('⑦ CEO từ chối một phần');
  await as('uat.sal-head', 'scm-purchase');
  const c7 = await pickCell();
  const day7b = c7.days.find(d => d > c7.day && !used.has(c7.ing.id + d)) || c7.days[c7.days.length - 1];
  const s7 = await slip(c7, [line(c7, 10), line(c7, 11, day7b)], 'DAY');
  check('⑦ Phiếu 2 ngày giao (2 nhóm)', s7.ok && (await getSlip(s7.data.slip.id)).listGroup.length === 2, s7.message || '');
  await as('uat.ceo', 'home');
  const gs = (await getSlip(s7.data.slip.id)).listGroup;
  const noReason = await decide(s7.data.slip.id, false, [gs[1].key], '');
  check('⑦ Từ chối không lý do bị chặn', !noReason.ok, noReason.message || '');
  check('⑦ CEO duyệt nhóm 1', (await decide(s7.data.slip.id, true, [gs[0].key])).ok);
  check('⑦ CEO từ chối nhóm 2 có lý do', (await decide(s7.data.slip.id, false, [gs[1].key], '[DEMO] ngày này khách nghỉ')).ok);
  const v7 = await getSlip(s7.data.slip.id);
  const g7 = v7.listGroup;
  check('⑦ Nhóm duyệt có đơn mua, nhóm từ chối không có + ghi lý do',
    g7.find(g => g.key === gs[0].key).decision === 'APPROVED' && g7.find(g => g.key === gs[1].key).decision === 'REJECTED' && /khách nghỉ/.test(JSON.stringify(g7)), JSON.stringify(g7.map(g => [g.decision, g.purchaseOrderNumber, g.orderStatus])));
  const st0 = await poStatus(g7.find(g => g.key === gs[0].key).purchaseOrderId), st7b = await poStatus(g7.find(g => g.key === gs[1].key).purchaseOrderId);
  check('⑦ Đơn mua nhóm duyệt còn hiệu lực, đơn nhóm từ chối đã hủy', st0 !== 'Cancelled' && st7b === 'Cancelled', st0 + ' / ' + st7b);
  check('⑦ Phiếu ở trạng thái duyệt một phần', /PARTIAL|một phần/i.test(String(v7.slip.status) + String(v7.slip.statusName)), v7.slip.status + ' · ' + v7.slip.statusName);
  await as('uat.sal-head', 'scm-purchase?slip=' + s7.data.slip.id); await shot('7-kd-phieu-duyet-mot-phan');
  check('Không lỗi JS / máy chủ', b.errors.length === 0 && b.http.length === 0, [...b.errors, ...b.http].slice(0, 3).join(' | '));
} catch (e) {
  check('Chạy hết kịch bản', false, e.message);
} finally {
  console.log(`\nKẾT QUẢ: ${ok.length} đạt / ${bad.length} lỗi`);
  fs.writeFileSync(`${OUT}/ket-qua.json`, JSON.stringify({ ok, bad, log }, null, 2));
  await b.close();
  process.exit(bad.length ? 1 : 0);
}

// MH-1.7 (D-217 h): Kho nhận hàng theo đơn gộp / tách – trình duyệt thật, DB dev.
// UAT_PASSWORD=… DC_PASS=… node tools/uat/mh-1-7-receive.mjs --out <thư mục ảnh>
// Chuẩn bị (admin, [DEMO]): phiếu 40 → duyệt → gửi NCC; phiếu 10 chọn GỘP (chờ duyệt → duyệt, chưa báo NCC); phiếu 5 chọn TÁCH (duyệt).
// Kho (uat.ops-wh): form nhận hàng NCC đó – 1 dòng gộp còn phải nhận 40 + "Đang chờ thêm: 10 … chưa báo NCC", 1 dòng "Đơn tách – giao riêng" 5;
// lưu dòng gộp 40 → 1 phiếu nhận đơn gốc, không sự cố giao thiếu; dòng tách nhận riêng → phiếu riêng của đơn tách.
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-23/MH-1/sau-1.7'; fs.mkdirSync(OUT, { recursive: true });
const b = await launch();
const ok = [], bad = [];
const check = (name, cond, info = '') => { (cond ? ok : bad).push(name + (info ? ' – ' + info : '')); console.log(cond ? '  ĐẠT ' : '  LỖI ', name, info); };
const shot = async (name, sel) => { for (const w of [1366, 390]) { await b.size(w, w < 600 ? 844 : 900); await sleep(700); if (sel) { await b.js(`(document.querySelector(${JSON.stringify(sel)}) || document.body).scrollIntoView({ block: 'center' })`); await sleep(300); } await b.shot(`${OUT}/${name}-${w}.png`); } await b.size(1366, 900); };
const act = (path, json) => b.js(`Store.act(${JSON.stringify(path)}, { json: ${JSON.stringify(json)}, quiet: true, tables: [] }).then(x => ({ ok: x.ok, data: x.data, message: x.message }))`);
const query = (path, params) => b.js(`Store.query(${JSON.stringify(path)}, ${JSON.stringify(params)}).then(x => ({ ok: x.ok, data: x.data, message: x.message }))`);
const modalText = () => b.js(`(() => { const m = [...document.querySelectorAll('.modal-wrap, .modal')].pop(); return m ? m.innerText : ''; })()`);
try {
  // 1) Chuẩn bị
  await b.login('admin', process.env.DC_PASS || 'admin');
  await b.go('scm-purchase'); await sleep(1500);
  const draft = await act('PurchasePlan/GetSlipDraft', { scope: 'NONE' });
  const days = (draft.data.listDay || []).filter(z => !z.isLate).map(z => String(z.date).slice(0, 10));
  const ings = (await act('PurchasePlan/GetSlipRows', { listIngredientId: [] })).data.listIngredient;
  const sentKeys = new Set((draft.data.listSentOrder || []).map(o => o.supplierId + '|' + String(o.date).slice(0, 10)));
  let ing, day, row;
  for (let k = 0; k < 40 && !row; k++) {
    const i0 = ings[(Date.now() + k * 13) % ings.length], d0 = days[(k % Math.max(1, days.length - 2)) + 2] || days[0];
    const r0 = ((await act('PurchasePlan/GetSlipRows', { listIngredientId: [i0.id], listDay: [d0], pickSeed: 7 })).data.listLine || [])[0];
    if (r0 && r0.supplierId && r0.unitPrice > 0 && !sentKeys.has(r0.supplierId + '|' + d0)) { ing = i0; day = d0; row = r0; }
  }
  if (!row) throw new Error('Không tìm được nguyên liệu × ngày chưa có đơn gửi NCC');
  const sup = row.supplierId;
  const slip = (qty, choice) => act('PurchaseRequest/CreateSlip', { note: '[DEMO] MH-1.7 UAT', source: 'HAND', reason: '[DEMO] UAT nhận hàng gộp / tách', pickSeed: 7,
    listLine: [{ ingredientId: ing.id, requiredDate: day, quantity: qty, unitId: row.unitId, supplierId: sup }], listMerge: [{ supplierId: sup, day, choice }] });
  const decide = id => act('PurchaseRequest/DecideSlip', { id, approve: true, listGroupKey: [] });
  const s1 = await slip(40, 'SPLIT');
  check('Chuẩn bị: phiếu 40 ' + (ing.unitName || '') + ' ' + (ing.name || ''), s1.ok, s1.message || '');
  check('Chuẩn bị: duyệt phiếu 40', (await decide(s1.data.slip.id)).ok);
  const poOrig = (await query('PurchaseRequest/GetSlip', { id: s1.data.slip.id })).data.listGroup[0].purchaseOrderId;
  check('Chuẩn bị: gửi NCC đơn 40', (await act('PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: [poOrig], channel: 'ZALO', note: '[DEMO] MH-1.7' })).ok);
  const s2 = await slip(10, 'MERGE');
  check('Chuẩn bị: phiếu 10 chọn Gộp (chờ duyệt)', s2.ok, s2.message || '');
  const lineOf = async () => ((await query('PurchaseOrder/GetReceivingBundle', { supplierId: sup, date: day })).data.listLine || []).filter(l => l.ingredientId === ing.id);
  let L = await lineOf();
  check('Chờ CEO duyệt: còn phải nhận 40, chờ duyệt 10', L.length === 1 && L[0].remaining === 40 && L[0].pendingApprove === 10, L.map(l => l.waitText).join(' | '));
  check('Chuẩn bị: duyệt phiếu gộp', (await decide(s2.data.slip.id)).ok);
  const s3 = await slip(5, 'SPLIT');
  check('Chuẩn bị: phiếu 5 chọn Tách + duyệt', s3.ok && (await decide(s3.data.slip.id)).ok, s3.message || '');

  // 2) Kho – form nhận hàng
  await b.login('uat.ops-wh', process.env.UAT_PASSWORD);
  await b.go('scm-gr'); await sleep(1500);
  await b.js(`APP.rcvOpen({ supplierId: ${JSON.stringify(sup)}, date: ${JSON.stringify(day)} })`);
  await b.waitFor(`!!document.querySelector('#rcvRoot .rcv-row')`, 20000); await sleep(800);
  const txt = await modalText();
  const rows = await b.js(`[...document.querySelectorAll('#rcvRoot tr.rcv-row')].map(r => ({ t: r.innerText.replace(/\\s+/g, ' '), q: (r.querySelector('[data-q]') || {}).value }))`);
  const mrows = rows.filter(r => r.t.includes(ing.name));
  check('Form có 2 dòng cho mặt hàng (gộp + tách)', mrows.length === 2, mrows.map(r => r.t.slice(0, 90)).join(' || '));
  const merged = mrows.find(r => !/Đơn tách/.test(r.t)), split = mrows.find(r => /Đơn tách – giao riêng/.test(r.t));
  check('Dòng gộp: còn phải nhận 40 + "Đang chờ thêm: 10 … chưa báo NCC"', !!merged && /Đang chờ thêm: 10 .*chưa báo NCC/.test(merged.t) && /\b40\b/.test(merged.t), merged ? merged.t.slice(0, 160) : '');
  check('Dòng tách: nhãn "Đơn tách – giao riêng", còn phải nhận 5', !!split && /\b5\b/.test(split.t), split ? split.t.slice(0, 120) : '');
  check('Danh sách đơn ghi "đơn tách … giao riêng"', /đơn tách khỏi .*giao riêng/.test(txt), '');
  check('Điền sẵn dòng gộp = 40 (không tính phần chưa báo NCC)', !!merged && (merged.q === '' || Number(String(merged.q).replace(',', '.')) === 40), 'giá trị ô: ' + (merged ? merged.q : ''));
  await shot('form-nhan-gop-tach', '#rcvRoot');
  await b.js(`document.querySelector('[data-close]') && document.querySelector('[data-close]').click()`); await sleep(500);

  // 3) Lưu (API, tài khoản kho) – dòng gộp 40 → 1 phiếu đơn gốc, không sự cố thiếu; dòng tách riêng.
  L = await lineOf();
  const lm = L.find(l => !l.splitOrderId), ls = L.find(l => l.splitOrderId);
  const wh = (await query('PurchaseOrder/GetReceivingBundle', { supplierId: sup, date: day })).data.defaultWarehouseId
    || await b.js(`(APP.receivingWarehouses()[0] || {}).Id`);
  const r1 = await act('GoodsReceipt/CreateMany', { warehouseId: wh, listLine: [{ ingredientId: ing.id, listPurchaseOrderLineId: lm.listPart.map(p => p.purchaseOrderLineId), receivedQuantity: 40, entryMethod: 'TYPED' }] });
  check('Kho lưu dòng gộp 40 → 1 phiếu nhận', r1.ok && r1.data.listReceipt.length === 1, r1.message || '');
  check('Không sự cố giao thiếu cho 10 chưa báo NCC', r1.ok && !(r1.data.listIssue || []).some(i => /SHORT/i.test(i.issueType || '')), JSON.stringify((r1.data && r1.data.listIssue) || []).slice(0, 160));
  const r2 = await act('GoodsReceipt/CreateMany', { warehouseId: wh, listLine: [{ ingredientId: ing.id, listPurchaseOrderLineId: ls.listPart.map(p => p.purchaseOrderLineId), receivedQuantity: 5, entryMethod: 'TYPED' }] });
  check('Đơn tách nhận riêng → 1 phiếu của đơn tách', r2.ok && r2.data.listReceipt.length === 1 && ls.listPart.every(p => p.purchaseOrderId === ls.splitOrderId), r2.message || '');
  L = await lineOf();
  check('Còn chờ: 10 chưa báo NCC trên đơn gốc', L.length === 1 && L[0].remaining === 10 && L[0].notNotified === 10, JSON.stringify(L.map(l => [l.remaining, l.notNotified])));
  check('Không lỗi JS', b.errors.length === 0, b.errors.slice(0, 3).join(' | '));
} catch (e) {
  check('Chạy hết kịch bản', false, e.message);
} finally {
  console.log(`\nKẾT QUẢ: ${ok.length} đạt / ${bad.length} lỗi`);
  fs.writeFileSync(`${OUT}/ket-qua.json`, JSON.stringify({ ok, bad }, null, 2));
  await b.close();
  process.exit(bad.length ? 1 : 0);
}

// MH-1.8 (D-217 i, j): Cảnh báo ngưỡng an toàn + Đề nghị mua hàng của kho – trình duyệt thật, DB dev.
// UAT_PASSWORD=… node tools/uat/mh-1-8-store-request.mjs --out <thư mục ảnh>
// Kho (uat.ops-wh): Việc kho hôm nay › Đề nghị mua – lập đề nghị (bắt buộc ngày cần, số không điền sẵn) → "Chờ kinh doanh".
// Kinh doanh (uat.sal-head): Mua hàng › Đề nghị từ kho – từ chối 1 đề nghị (bắt buộc lý do) → kho thấy "Kinh doanh từ chối" + lý do;
// đưa đề nghị còn lại vào phiếu mua (bảng Lập phiếu src=req có mặt hàng) → lập phiếu → kho thấy "Chờ CEO duyệt".
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-23/MH-1/sau-1.8'; fs.mkdirSync(OUT, { recursive: true });
const b = await launch();
const ok = [], bad = [];
const check = (name, cond, info = '') => { (cond ? ok : bad).push(name + (info ? ' – ' + info : '')); console.log(cond ? '  ĐẠT ' : '  LỖI ', name, info); };
const shot = async (name, sel) => { for (const w of [1366, 390]) { await b.size(w, w < 600 ? 844 : 900); await sleep(700); if (sel) { await b.js(`(document.querySelector(${JSON.stringify(sel)}) || document.body).scrollIntoView({ block: 'start' })`); await sleep(300); } await b.shot(`${OUT}/${name}-${w}.png`); } await b.size(1366, 900); };
const act = (path, json) => b.js(`Store.act(${JSON.stringify(path)}, { json: ${JSON.stringify(json)}, quiet: true, tables: [] }).then(x => ({ ok: x.ok, data: x.data, message: x.message }))`);
const rowsOf = async () => ((await act('PurchaseRequest/GetStoreRequests', { status: 'ALL' })).data || {}).listRow || [];
const text = sel => b.js(`(document.querySelector(${JSON.stringify(sel)}) || {}).innerText || ''`);
const tag = 'UAT-18-' + Date.now().toString(36).toUpperCase();
const day = (() => { const d = new Date(); d.setDate(d.getDate() + 3); return d.toISOString().slice(0, 10); })();
try {
  // 1) Kho lập đề nghị trên giao diện
  await b.login('uat.ops-wh', process.env.UAT_PASSWORD);
  await b.go('scm-today?tab=req');
  await b.waitFor(`!!document.querySelector('#srNew') || /Đề nghị mua/.test(document.body.innerText)`, 20000); await sleep(1200);
  const tabTxt = await text('#kwTabs');
  check('Việc kho hôm nay có tab "Đề nghị mua"', /Đề nghị mua/.test(tabTxt), tabTxt.replace(/\s+/g, ' ').slice(0, 160));
  const body0 = await text('#kwBody');
  check('Cảnh báo ghi "dưới ngưỡng an toàn" (không còn "tồn tối thiểu")', !/tồn tối thiểu/i.test(body0) && (/ngưỡng an toàn/.test(body0) || !/dưới/.test(body0)), body0.slice(0, 120).replace(/\s+/g, ' '));
  check('Nút "Lập đề nghị mua" cho kho', await b.js(`!!document.querySelector('#srNew')`));
  await b.js(`document.querySelector('#srNew').click()`);
  await b.waitFor(`!!document.querySelector('#srAdd') && document.querySelectorAll('#srIngs option').length > 0`, 20000); await sleep(400);
  const opts = await b.js(`[...document.querySelectorAll('#srIngs option')].slice(0, 40).map(o => o.value)`);
  check('Ô chọn mặt hàng có danh mục nguyên liệu', opts.length > 1, opts.length + ' mục');
  const [o1, o2] = [opts[(Date.now() % (opts.length - 1))], opts[(Date.now() % (opts.length - 1)) + 1]];
  for (const o of [o1, o2]) { await b.js(`(() => { const a = document.querySelector('#srAdd'); a.value = ${JSON.stringify(o)}; a.dispatchEvent(new Event('input')); })()`); await sleep(300); }
  const qEmpty = await b.js(`[...document.querySelectorAll('[data-sq]')].every(n => n.value === '')`);
  check('Số lượng không điền sẵn', qEmpty);
  await b.js(`[...document.querySelectorAll('[data-sq]')].forEach((n, i) => { n.value = String(7 + i); n.dispatchEvent(new Event('input')); })`);
  await b.js(`document.querySelector('#srNote').value = ${JSON.stringify('[DEMO] ' + tag)}`);
  await b.js(`document.querySelector('#srSave').click()`); await sleep(800);
  check('Chưa chọn ngày cần → không gửi', await b.js(`!!document.querySelector('#srSave')`));
  await b.js(`document.querySelector('#srNeed').value = ${JSON.stringify(day)}`);
  await shot('form-de-nghi', '.modal');
  await b.js(`document.querySelector('#srSave').click()`);
  await b.waitFor(`!document.querySelector('#srSave')`, 15000); await sleep(1500);
  let mine = (await rowsOf()).filter(r => (r.note || '').includes(tag));
  check('Đề nghị đã gửi: 2 dòng "Chờ kinh doanh", có ngày cần', mine.length === 2 && mine.every(r => r.status === 'WAIT_SALES' && String(r.requiredDate).slice(0, 10) === day), JSON.stringify(mine.map(r => [r.ingredientName, r.statusName])));
  const reqNo = mine[0] && mine[0].requestNumber;
  check('Bảng đề nghị ở tab hiện số đề nghị + "Chờ kinh doanh"', (await text('#kwBody')).includes(reqNo) && /Chờ kinh doanh/.test(await text('#kwBody')), reqNo);
  await shot('kho-de-nghi-cho-kinh-doanh', '#kwBody');

  // 2) Kinh doanh: Mua hàng › Đề nghị từ kho
  await b.login('uat.sal-head', process.env.UAT_PASSWORD);
  await b.go('scm-purchase?tab=req');
  await b.waitFor(`!!document.querySelector('[data-sl]')`, 20000); await sleep(1000);
  check('Mua hàng có tab "Đề nghị từ kho" kèm số đếm', /Đề nghị từ kho/.test(await b.js(`document.body.innerText`)));
  const lines = mine.map(r => r.lineId);
  check('Thấy 2 dòng đề nghị của kho, có ô chọn', await b.js(`${JSON.stringify(lines)}.every(id => !!document.querySelector('[data-sl="' + id + '"]'))`));
  await shot('kinh-doanh-de-nghi-tu-kho', '.sr-bar');
  // Từ chối dòng 1 – bắt buộc lý do
  await b.js(`document.querySelector('[data-srl="${lines[0]}"]').click()`);
  await b.waitFor(`!!document.querySelector('#cfmOk')`, 10000);
  await b.js(`document.querySelector('#cfmOk').click()`); await sleep(400);
  check('Từ chối không lý do → báo phải nhập', await b.js(`!!document.querySelector('#cfmOk') && !document.querySelector('#cfmErr').classList.contains('hide')`));
  await b.js(`document.querySelector('#cfmInput').value = '[DEMO] Tồn đủ dùng đến thứ 5'`);
  await b.js(`document.querySelector('#cfmOk').click()`); await sleep(2500);
  mine = (await rowsOf()).filter(r => (r.note || '').includes(tag) || lines.includes(r.lineId));
  const r1 = mine.find(r => r.lineId === lines[0]);
  check('Dòng 1 "Kinh doanh từ chối" + lý do', !!r1 && r1.status === 'REJECTED' && /Tồn đủ dùng đến thứ 5/.test(r1.reason || ''), r1 ? r1.statusName + ' / ' + r1.reason : '');
  // Đưa dòng 2 vào phiếu mua
  await b.waitFor(`!!document.querySelector('[data-sl="${lines[1]}"]')`, 15000);
  await b.js(`(() => { const c = document.querySelector('[data-sl="${lines[1]}"]'); c.checked = true; c.dispatchEvent(new Event('change')); })()`); await sleep(300);
  await b.js(`document.querySelector('#srToSlip').click()`); await sleep(500);
  await b.waitFor(`/src=req/.test(location.hash)`, 15000); await sleep(3500);
  const ing2 = mine.find(r => r.lineId === lines[1]);
  const page = await b.js(`document.body.innerText`);
  check('Bảng Lập phiếu (từ đề nghị kho) có mặt hàng đề nghị', !!ing2 && page.includes(ing2.ingredientName), ing2 ? ing2.ingredientName : '');
  await shot('lap-phieu-tu-de-nghi');
  // Lập phiếu (API cùng tài khoản – như nút Lưu ở bảng Lập phiếu), kèm dòng đề nghị
  const rows = ((await act('PurchasePlan/GetSlipRows', { listIngredientId: [ing2.ingredientId], listDay: [day], pickSeed: 7 })).data.listLine || [])[0];
  const slip = await act('PurchaseRequest/CreateSlip', { note: '[DEMO] MH-1.8 UAT', source: 'REQ', pickSeed: 7,
    listLine: [{ ingredientId: ing2.ingredientId, requiredDate: day, quantity: ing2.quantity, unitId: ing2.unitId, supplierId: rows && rows.supplierId }],
    listMerge: [], listRequestLineId: [lines[1]] });
  check('Lập phiếu mua từ đề nghị', slip.ok, slip.message || '');

  // 3) Kho thấy trạng thái theo chuỗi
  await b.login('uat.ops-wh', process.env.UAT_PASSWORD);
  await b.go('scm-today?tab=req');
  await b.waitFor(`/Chờ CEO duyệt|Kinh doanh từ chối/.test((document.querySelector('#kwBody') || {}).innerText || '')`, 20000); await sleep(800);
  mine = (await rowsOf()).filter(r => lines.includes(r.lineId));
  const s2 = mine.find(r => r.lineId === lines[1]);
  check('Kho thấy dòng 2 "Chờ CEO duyệt" + số phiếu', !!s2 && s2.status === 'WAIT_CEO' && !!s2.slipNumber, s2 ? s2.statusName + ' ' + s2.slipNumber : '');
  const kb = await text('#kwBody');
  check('Kho thấy lý do từ chối trên bảng', /Lý do: \[DEMO\] Tồn đủ dùng đến thứ 5/.test(kb));
  await shot('kho-trang-thai-theo-chuoi', '#kwBody');
  check('Không lỗi JS', b.errors.length === 0, b.errors.slice(0, 3).join(' | '));
} catch (e) {
  check('Chạy hết kịch bản', false, e.message);
} finally {
  console.log(`\nKẾT QUẢ: ${ok.length} đạt / ${bad.length} lỗi`);
  fs.writeFileSync(`${OUT}/ket-qua.json`, JSON.stringify({ ok, bad }, null, 2));
  await b.close();
  process.exit(bad.length ? 1 : 0);
}

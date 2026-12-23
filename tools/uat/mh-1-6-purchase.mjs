// MH-1.6 (D-217 c): màn Mua hàng (tab Tất cả · Chờ duyệt · Cần gửi NCC · NCC trễ hẹn) + chi tiết phiếu (gửi NCC, xác nhận, hẹn lại, báo giảm) – trình duyệt thật, DB dev.
// UAT_PASSWORD=… DC_PASS=… node tools/uat/mh-1-6-purchase.mjs --out <thư mục ảnh>
// Chuẩn bị (admin, [DEMO]): lập tay + duyệt 1 phiếu cho nguyên liệu × ngày chưa có đơn gửi NCC.
// Kinh doanh (uat.sal-head): tab Cần gửi NCC có phiếu → chi tiết → Gửi NCC (tin + Sao chép & ghi đã gửi) → Đã xác nhận → Hẹn lại (lý do bắt buộc) → Báo giảm (khách giảm suất).
// Link cũ: ?tab=plan / scm-requirement → tab Nguyên liệu; scm-po → Mua hàng. Kho (uat.ops-wh – chỉ Xem đơn mua): Mua hàng chế độ chỉ xem đơn mua, menu không còn "Đơn mua hàng".
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-23/MH-1/sau-1.6'; fs.mkdirSync(OUT, { recursive: true });
const b = await launch();
const ok = [], bad = [];
const check = (name, cond, info = '') => { (cond ? ok : bad).push(name + (info ? ' – ' + info : '')); console.log(cond ? '  ĐẠT ' : '  LỖI ', name, info); };
const shot = async (name, sel) => { for (const w of [1366, 390]) { await b.size(w, w < 600 ? 844 : 900); await sleep(700); if (sel) { await b.js(`(document.querySelector(${JSON.stringify(sel)}) || document.body).scrollIntoView({ block: 'center' })`); await sleep(300); } await b.shot(`${OUT}/${name}-${w}.png`); } await b.size(1366, 900); };
const act = (path, json) => b.js(`Store.act(${JSON.stringify(path)}, { json: ${JSON.stringify(json)}, quiet: true, tables: [] }).then(x => ({ ok: x.ok, data: x.data, message: x.message }))`);
const click = sel => b.js(`(() => { const e = document.querySelector(${JSON.stringify(sel)}); if (e) e.click(); return !!e; })()`);
const modalText = () => b.js(`(() => { const m = [...document.querySelectorAll('.modal-wrap, .modal')].pop(); return m ? m.innerText : ''; })()`);
const hashNow = () => b.js('location.hash');
try {
  // 1) Chuẩn bị: phiếu đã duyệt, đơn chưa gửi NCC
  await b.login('admin', process.env.DC_PASS || 'admin');
  await b.go('scm-purchase'); await sleep(1500);
  const draft = await act('PurchasePlan/GetSlipDraft', { scope: 'NONE' });
  const days = (draft.data.listDay || []).filter(z => !z.isLate).map(z => String(z.date).slice(0, 10));
  const ings = (await act('PurchasePlan/GetSlipRows', { listIngredientId: [] })).data.listIngredient;
  const sentKeys = new Set((draft.data.listSentOrder || []).map(o => o.supplierId + '|' + String(o.date).slice(0, 10)));
  let ing, day, row;
  for (let k = 0; k < 40 && !row; k++) {
    const i0 = ings[(Date.now() + k * 11) % ings.length], d0 = days[(k % Math.max(1, days.length - 2)) + 2] || days[0];
    const r0 = ((await act('PurchasePlan/GetSlipRows', { listIngredientId: [i0.id], listDay: [d0], pickSeed: 7 })).data.listLine || [])[0];
    if (r0 && r0.supplierId && r0.unitPrice > 0 && !sentKeys.has(r0.supplierId + '|' + d0)) { ing = i0; day = d0; row = r0; }
  }
  if (!row) throw new Error('Không tìm được nguyên liệu × ngày chưa có đơn gửi NCC');
  const s1 = await act('PurchaseRequest/CreateSlip', { note: '[DEMO] MH-1.6 UAT', source: 'HAND', reason: '[DEMO] UAT màn Mua hàng', pickSeed: 7,
    listLine: [{ ingredientId: ing.id, requiredDate: day, quantity: 40, unitId: row.unitId, supplierId: row.supplierId }], listMerge: [{ supplierId: row.supplierId, day, choice: 'SPLIT' }] });
  check('Chuẩn bị: lập phiếu tay 40 ' + (ing.unitName || ''), s1.ok, s1.message || '');
  const slipId = s1.data.slip.id, slipNo = s1.data.slip.number;
  const d1 = await act('PurchaseRequest/DecideSlip', { id: slipId, approve: true, listGroupKey: [] });
  check('Chuẩn bị: duyệt phiếu', d1.ok, d1.message || '');

  // 2) Kinh doanh – danh sách + tab
  await b.login('uat.sal-head', process.env.UAT_PASSWORD);
  await b.go('scm-purchase'); await b.waitFor(`document.querySelectorAll('#pmTabs [data-pt]').length === 4 && !!document.querySelector('#pmBody table, #pmBody .empty')`, 20000);
  const tabs = await b.js(`[...document.querySelectorAll('#pmTabs [data-pt]')].map(t => t.innerText.replace(/\\s+/g, ' ').trim())`);
  check('4 tab Tất cả · Chờ duyệt · Cần gửi NCC · NCC trễ hẹn', tabs.length === 4 && /Tất cả/.test(tabs[0]) && /Chờ duyệt/.test(tabs[1]) && /Cần gửi NCC/.test(tabs[2]) && /trễ hẹn/.test(tabs[3]), tabs.join(' | '));
  const heads = await b.js(`[...document.querySelectorAll('#pmBody thead th')].map(t => t.innerText.trim())`);
  check('Cột Lập từ + Tiến độ', heads.includes('Lập từ') && heads.includes('Tiến độ'), heads.join(', '));
  await shot('mua-hang-tat-ca');
  await click('#pmTabs [data-pt="send"]');
  await b.waitFor(`/tab=send/.test(location.hash) && !!document.querySelector('#pmBody table, #pmBody .empty')`, 15000); await sleep(800);
  const inSend = await b.js(`!![...document.querySelectorAll('#pmBody tr.pm-row')].find(r => r.innerText.includes(${JSON.stringify(slipNo)}))`);
  check('Tab Cần gửi NCC có phiếu vừa duyệt', inSend, slipNo);
  await shot('mua-hang-can-gui');

  // 3) Chi tiết phiếu – Gửi NCC
  await b.go('scm-purchase?pm=' + slipId); await b.waitFor(`!!document.querySelector('.pm-slip')`, 15000); await sleep(600);
  const det = await b.js(`({ head: [...document.querySelectorAll('.pm-slip thead th')].map(t => t.innerText.trim()), send: !!document.querySelector('[data-sendsup]'), st: (document.querySelector('.pm-slip tr.sub') || {}).innerText || '' })`);
  check('Chi tiết: bảng Đơn mua theo nhà cung cấp + nút Gửi NCC', det.head[0] === 'Đơn mua theo nhà cung cấp' && det.send, det.head.join(', '));
  check('Đơn hiện trạng thái Cần gửi', /gửi|Đơn mới/i.test(det.st), det.st.replace(/\s+/g, ' ').slice(0, 120));
  await shot('chi-tiet-can-gui', '.pm-slip');
  await click('[data-sendsup]');
  await b.waitFor(`!!document.querySelector('#pmMsg') && document.querySelector('#pmMsg').value.length > 20 && !/Đang soạn/.test(document.querySelector('#pmMsg').value)`, 15000);
  const msg = await b.js(`document.querySelector('#pmMsg').value`);
  check('Tin nhắn gửi NCC soạn sẵn', /\d/.test(msg) && msg.length > 30, msg.split('\n')[0]);
  await shot('gui-ncc-tin-nhan', '#pmMsg');
  await click('#pmSentOk');
  await b.waitFor(`!document.querySelector('#pmMsg') && !document.querySelector('[data-sendsup]') && !!document.querySelector('[data-cf]')`, 15000); await sleep(500);
  check('Ghi đã gửi → hiện nút Đã xác nhận', await b.js(`!!document.querySelector('[data-cf]')`));
  await click('[data-cf]'); await b.waitFor(`!!document.querySelector('#cfmOk')`, 5000); await click('#cfmOk');
  await b.waitFor(`!document.querySelector('[data-cf]') && /NCC đã xác nhận/.test(document.querySelector('.pm-slip').innerText)`, 15000);
  check('Đã xác nhận → "NCC đã xác nhận"', await b.js(`/NCC đã xác nhận/.test(document.querySelector('.pm-slip').innerText)`));

  // 4) Hẹn lại – lý do bắt buộc
  await click('[data-re]'); await b.waitFor(`!!document.querySelector('#pmRd')`, 5000);
  await click('#pmRok'); await sleep(600);
  check('Hẹn lại thiếu lý do → không lưu', await b.js(`!!document.querySelector('#pmRd')`));
  const nd = await b.js(`(() => { const d = new Date(${JSON.stringify(day)} + 'T00:00'); d.setDate(d.getDate() + 1); return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0'); })()`);
  await b.js(`(() => { const d = document.querySelector('#pmRd'); d.value = ${JSON.stringify(nd)}; const r = document.querySelector('#pmRr'); r.value = '[DEMO] UAT NCC hẹn giao ngày sau'; })()`);
  await shot('hen-lai', '#pmRd');
  await click('#pmRok');
  await b.waitFor(`!document.querySelector('#pmRd') && /hẹn lại từ/.test(document.querySelector('.pm-slip').innerText)`, 15000);
  check('Hẹn lại → đơn giao ngày mới, ghi "hẹn lại từ"', await b.js(`/hẹn lại từ/.test(document.querySelector('.pm-slip').innerText)`));
  await shot('sau-hen-lai', '.pm-slip');

  // 5) Báo giảm (khách giảm suất)
  await click('[data-less]'); await b.waitFor(`!!document.querySelector('#pmLq0')`, 15000);
  await b.js(`(() => { const q = document.querySelector('#pmLq0'); q.value = '35'; document.querySelector('#pmLw').value = 'CUSTOMER'; document.querySelector('#pmLn').value = '[DEMO] UAT'; })()`);
  await shot('bao-giam', '#pmLq0');
  await click('#pmLok');
  await b.waitFor(`!document.querySelector('#pmLq0')`, 15000); await sleep(1200);
  const po = (await act('PurchaseRequest/GetSlip', { id: slipId }).catch(() => null));
  const g0 = await b.js(`Store.query('PurchaseRequest/GetSlip', { id: ${JSON.stringify(slipId)} }).then(x => x.data.listGroup[0])`);
  const lines = await b.js(`Store.query('PurchaseOrder/GetDetail', { id: ${JSON.stringify(g0.purchaseOrderId)} }).then(x => x.data.listLine.map(l => l.quantity))`);
  check('Báo giảm 40 → 35 ghi vào đơn', lines.includes(35), JSON.stringify(lines));
  void po;

  // 6) Link cũ
  for (const [from, want] of [['scm-purchase?tab=plan', /crm-order(-week)?\?.*tab=nl/i], ['scm-requirement', /crm-order(-week)?\?.*tab=nl/i], ['scm-po', /scm-purchase$/], ['scm-pr', /scm-purchase$/]]) {
    await b.go(from); await sleep(1200);
    const h = await hashNow();
    check(`Link cũ #/${from} → chỗ mới`, want.test(h), h);
  }
  const nav = await b.js(`[...document.querySelectorAll('#navGroups a[data-nav]')].map(a => a.innerText.trim())`);
  check('Menu Kinh doanh không còn "Đơn mua hàng"', !nav.includes('Đơn mua hàng') && nav.some(t => /Mua hàng|phiếu mua/i.test(t)), nav.filter(t => /mua/i.test(t)).join(', '));

  // 7) Kho – chỉ Xem đơn mua
  await b.login('uat.ops-wh', process.env.UAT_PASSWORD);
  const navWh = await b.js(`[...document.querySelectorAll('#navGroups a[data-nav]')].map(a => a.innerText.trim() + '=' + a.getAttribute('href'))`);
  check('Kho: menu Mua hàng (không "Đơn mua hàng")', navWh.some(t => /^(Mua hàng|Kế hoạch & phiếu mua)=.*scm-purchase/.test(t)) && !navWh.some(t => /^Đơn mua hàng=/.test(t)), navWh.filter(t => /mua/i.test(t)).join(', '));
  await b.go('scm-purchase'); await sleep(1500);
  const wh = await b.js(`({ h1: (document.querySelector('.page-heading h1') || {}).innerText, tabs: document.querySelectorAll('#pmTabs').length, rows: document.querySelectorAll('#content table tbody tr').length, add: !!document.querySelector('#pmHand'), text: document.querySelector('#content').innerText.slice(0, 400) })`);
  check('Kho: Mua hàng chế độ chỉ xem đơn mua (danh sách đơn, không nút lập phiếu)', /Mua hàng|phiếu mua/i.test(wh.h1 || '') && wh.tabs === 0 && wh.rows > 0 && !wh.add && /Số PO|đơn/i.test(wh.text), JSON.stringify({ h1: wh.h1, rows: wh.rows }));
  await shot('kho-chi-xem-don');
  await b.go('scm-po'); await sleep(1200);
  check('Kho: link cũ #/scm-po → Mua hàng', /scm-purchase/.test(await hashNow()), await hashNow());
  check('Không lỗi JS', b.errors.length === 0, b.errors.slice(0, 3).join(' | '));
} catch (e) {
  check('Chạy hết kịch bản', false, e.message);
} finally {
  console.log(`\nKẾT QUẢ: ${ok.length} đạt / ${bad.length} lỗi`);
  fs.writeFileSync(`${OUT}/ket-qua.json`, JSON.stringify({ ok, bad }, null, 2));
  await b.close();
  process.exit(bad.length ? 1 : 0);
}

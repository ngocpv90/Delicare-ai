// MH-1.5 (D-217 g): kiểm khối "NCC đã nhận đơn cho ngày này" (Gộp / Tách) trên trang Lập phiếu mua – trình duyệt thật, DB dev.
// UAT_PASSWORD=… DC_PASS=… node tools/uat/mh-1-5-merge.mjs --out <thư mục ảnh>
// Chuẩn bị (admin, dữ liệu [DEMO]): lập + duyệt + đánh dấu đã gửi NCC 1 đơn tay → có đơn "Đã gửi NCC".
// Người lập (uat.sal-head): lập tay cùng nguyên liệu × ngày → NCC tự theo đơn đang giao, hiện khối Gộp / Tách, chưa chọn thì không gửi được;
// chọn Gộp → lập phiếu; admin duyệt → đơn đã gửi cộng số, tab gửi NCC hiện "Báo bổ sung" "thêm x, tổng y".
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-23/MH-1/sau-1.5'; fs.mkdirSync(OUT, { recursive: true });
const b = await launch();
const ok = [], bad = [];
const check = (name, cond, info = '') => { (cond ? ok : bad).push(name + (info ? ' – ' + info : '')); console.log(cond ? '  ĐẠT ' : '  LỖI ', name, info); };
const shot = async (name, sel) => { for (const w of [1366, 390]) { await b.size(w, w < 600 ? 844 : 900); await sleep(700); if (sel) { await b.js(`(document.querySelector(${JSON.stringify(sel)}) || document.body).scrollIntoView({ block: 'center' })`); await sleep(300); } await b.shot(`${OUT}/${name}-${w}.png`); } await b.size(1366, 900); };
const act = (path, json) => b.js(`Store.act(${JSON.stringify(path)}, { json: ${JSON.stringify(json)}, quiet: true, tables: [] }).then(x => ({ ok: x.ok, data: x.data, message: x.message }))`);
try {
  // 1) Chuẩn bị bằng admin: đơn đã gửi NCC
  await b.login('admin', process.env.DC_PASS || 'admin');
  await b.go('scm-purchase'); await sleep(1500);
  const draft = await act('PurchasePlan/GetSlipDraft', { scope: 'NONE' });
  const days = (draft.data.listDay || []).filter(z => !z.isLate).map(z => String(z.date).slice(0, 10));
  const ings = (await act('PurchasePlan/GetSlipRows', { listIngredientId: [] })).data.listIngredient;
  const sentKeys = new Set((draft.data.listSentOrder || []).map(o => o.supplierId + '|' + String(o.date).slice(0, 10)));
  // Mỗi lần chạy: nguyên liệu × ngày mà NCC được chọn chưa có đơn gửi NCC (chạy lại không cộng dồn vào đơn của lần trước).
  let ing, day, row;
  for (let k = 0; k < 40 && !row; k++) {
    const i0 = ings[(Date.now() + k * 7) % ings.length], d0 = days[(k % Math.max(1, days.length - 1)) + 1] || days[0];
    const r0 = ((await act('PurchasePlan/GetSlipRows', { listIngredientId: [i0.id], listDay: [d0], pickSeed: 7 })).data.listLine || [])[0];
    if (r0 && r0.supplierId && r0.unitPrice > 0 && !sentKeys.has(r0.supplierId + '|' + d0)) { ing = i0; day = d0; row = r0; }
  }
  if (!row) throw new Error('Không tìm được nguyên liệu × ngày chưa có đơn gửi NCC');
  const sup = row.supplierId;
  const unit = row.unitId;
  const s1 = await act('PurchaseRequest/CreateSlip', { note: '[DEMO] MH-1.5 UAT', source: 'HAND', reason: '[DEMO] UAT gộp / tách', pickSeed: 7,
    listLine: [{ ingredientId: ing.id, requiredDate: day, quantity: 40, unitId: unit, supplierId: sup }], listMerge: [{ supplierId: sup, day, choice: 'SPLIT' }] });
  check('Chuẩn bị: lập phiếu 40 ' + (ing.unitName || ''), s1.ok, s1.message || '');
  const d1 = await act('PurchaseRequest/DecideSlip', { id: s1.data.slip.id, approve: true, listGroupKey: [] });
  check('Chuẩn bị: duyệt phiếu', d1.ok, d1.message || '');
  const sb = await b.js(`Store.query('PurchaseOrder/GetSendBoard').then(x => x.data).catch(e => null)`);
  let poIds = [];
  if (sb && sb.listToSend) poIds = (sb.listToSend.find(g => g.supplierId === sup && String(g.date).slice(0, 10) === day) || {}).listPurchaseOrderId || [];
  check('Chuẩn bị: đơn chờ gửi NCC', poIds.length > 0, poIds.join(','));
  const ms = await act('PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: poIds, channel: 'ZALO', note: '[DEMO] UAT MH-1.5' });
  check('Chuẩn bị: đánh dấu đã gửi NCC', ms.ok, ms.message || '');
  const sentPo = ((await act('PurchasePlan/GetSlipDraft', { scope: 'NONE' })).data.listSentOrder || []).find(o => o.purchaseOrderId === poIds[0]);
  const had = sentPo ? sentPo.listLine.filter(l => l.ingredientId === ing.id).reduce((a, l) => a + l.quantity, 0) : 0;
  check('Trang lập phiếu nhận đơn đã gửi NCC (40)', !!sentPo && had === 40, 'đang có ' + had);

  // 2) Người lập
  await b.login('uat.sal-head', process.env.UAT_PASSWORD);
  await b.go('scm-purchase?view=new&src=hand'); await b.waitFor(`!!document.querySelector('#seWhy')`, 30000);
  await b.waitFor(`document.querySelectorAll('#seIng option').length > 1`, 30000);
  await b.js(`(() => { const w = document.querySelector('#seWhy'); w.value = '[DEMO] UAT gộp vào đơn đã gửi'; w.dispatchEvent(new Event('input', { bubbles: true })); const s = document.querySelector('#seIng'); s.value = ${JSON.stringify(ing.id)}; s.dispatchEvent(new Event('change', { bubbles: true })); })()`);
  await b.waitFor(`!!document.querySelector('#se_0_${day}')`, 20000);
  const supSel = await b.js(`(() => { const s = document.querySelector('[data-sup="0"]'); return { v: s && s.value, basis: (document.querySelector('.se-sy') || {}).innerText }; })()`);
  check('NCC tự theo đơn đang giao cùng ngày', supSel.v === sup, JSON.stringify(supSel));
  await b.js(`(() => { const a = document.querySelector('#se_0_${day}'); a.focus(); a.value = '10'; a.dispatchEvent(new Event('input', { bubbles: true })); a.dispatchEvent(new Event('blur')); })()`);
  await sleep(300);
  const mg = await b.js(`(() => { const m = document.querySelector('.se-mg'); return { has: !!m, text: m ? m.innerText : '', dis: document.querySelector('#seOk').disabled, sel: document.querySelectorAll('.se-mg [aria-checked=true]').length }; })()`);
  check('Hiện khối "NCC đã nhận đơn cho ngày này"', mg.has && /đã nhận đơn/.test(mg.text), mg.text.replace(/\s+/g, ' ').slice(0, 160));
  check(`Ghi "${had} + 10 = ${had + 10}"`, mg.text.includes(`${had} + 10 = ${had + 10}`));
  check('Không chọn sẵn, nút Gửi CEO duyệt khóa', mg.sel === 0 && mg.dis);
  await shot('bang-lap-tay');
  await shot('chon-gop-tach', '.se-mg');
  await b.js(`document.querySelector('.se-mg [data-mg$="|MERGE"]').click()`); await sleep(300);
  const after = await b.js(`({ dis: document.querySelector('#seOk').disabled, on: (document.querySelector('.se-mg [aria-checked=true]') || {}).innerText })`);
  check('Chọn Gộp → mở nút gửi', !after.dis && /Gộp vào/.test(after.on || ''), JSON.stringify(after));
  await shot('da-chon-gop', '.se-mg');
  await b.js(`document.querySelector('#seOk').click()`);
  const saved = await b.waitFor(`/[?&]pm=/.test(location.hash)`, 20000);
  check('Lập phiếu thành công', saved);
  const slipId = await b.js(`new URLSearchParams(location.hash.split('?')[1]).get('pm')`);

  // 3) Admin duyệt → đơn đã gửi cộng số, Báo bổ sung
  await b.login('admin', process.env.DC_PASS || 'admin');
  await b.go('scm-purchase'); await sleep(1500);
  const d2 = await act('PurchaseRequest/DecideSlip', { id: slipId, approve: true, listGroupKey: [] });
  check('Duyệt phiếu gộp', d2.ok, d2.message || '');
  const sb2 = await b.js(`Store.query('PurchaseOrder/GetSendBoard').then(x => x.data).catch(e => null)`);
  const g = sb2 && (sb2.listToSend || []).find(x => x.supplierId === sup && String(x.date).slice(0, 10) === day);
  check('Tab gửi NCC: Báo bổ sung', !!g && g.kind === 'ADD', g ? g.kindName : 'không thấy');
  const ln = g && g.listLine.find(l => l.ingredientId === ing.id);
  check('Dòng ghi "thêm 10 …, tổng 50 …"', !!ln && new RegExp(`^thêm 10 .*tổng ${had + 10} `).test(ln.changeText || ''), ln ? ln.changeText : '');
  check('Không tạo đơn thứ hai', !!g && g.listPurchaseOrderId.length === 1 && g.listPurchaseOrderId[0] === poIds[0]);
  await b.go('scm-purchase?pm=' + slipId); await sleep(2500);
  await shot('phieu-sau-duyet');
} catch (e) { check('Chạy kịch bản', false, String(e && e.message || e)); }
check('Không lỗi JS / HTTP 5xx', !b.errors.length && !b.http.length, [...b.errors, ...b.http].join(' | '));
b.close();
console.log(`\n${ok.length} đạt, ${bad.length} lỗi`);
process.exit(bad.length ? 1 : 0);

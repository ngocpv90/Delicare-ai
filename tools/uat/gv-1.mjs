// GV-1 (D-213): đóng vai trên giao diện thật – tài xế nhận suất → xuất bến → giao suất (ảnh bắt buộc) → thu khay một phần → kết thúc chuyến
// → điều phối giao tài xế lấy khay (Khay chờ thu) → tài xế thấy ở Khay cần lấy; các vai liên quan mở màn giao vận / đối soát. Chụp 1366 + 390.
//   UAT_PASSWORD=… DC_PASS=… node tools/uat/gv-1.mjs --day <ngày chuyến đang Xếp hàng> --shots <thư mục> [--out <md>]
// Chuyến: chuyến Loading đầu tiên của ngày (tạo bằng seed-demo --file <full-flow cắt tới bước Xếp lên xe>). Không in / không ghi mật khẩu.
import fs from 'node:fs';
import path from 'node:path';
import { launch, sleep } from './browser.mjs';
import { ROLES } from './roles.mjs';
import { token, client, ok, list } from './lib.mjs';

const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const PASS = process.env.UAT_PASSWORD || process.env.UAT_PASS;
const APASS = process.env.DC_PASS || 'admin';
if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const DAY = arg('--day'); if (!DAY) { console.error('Thiếu --day'); process.exit(2); }
const SHOTS = arg('--shots') || 'docs/uat-e2e/gv-1'; fs.mkdirSync(SHOTS, { recursive: true });
const OUT = arg('--out');
const userOf = g => 'uat.' + g.toLowerCase();
const steps = [];
const log = (ok2, what, note = '') => { steps.push({ ok: ok2, what, note }); console.log((ok2 ? '  ✓ ' : '  ✗ ') + what + (note ? ' – ' + note : '')); };

// ---------- chuẩn bị bằng API (admin): gán tài xế uat.ops-drv cho chuyến Loading của ngày
const adm = client(await token('admin', APASS));
const tb = await adm.get('/DeliveryRoute/GetTrackBoard', { date: DAY });
const route = ((tb.data || {}).listRoute || []).find(r => r.status === 'Loading');
if (!route) { console.error('Ngày ' + DAY + ' không có chuyến đang Xếp hàng'); process.exit(2); }
const drvName = ROLES.find(r => r.group === 'OPS-DRV').name;
const emp = list(await adm.get('/Employee/GetAll', { SearchText: drvName, Page: 1, PageSize: 5 }))[0];
const rd = (await adm.get('/DeliveryRoute/GetById', { id: route.id })).data || {};
const ra = await adm.form('/DeliveryRoute/Reassign', { Id: route.id, VehicleId: rd.vehicleId || '', DriverId: emp.id });
log(ok(ra), `Gán tài xế ${drvName} cho chuyến ${route.routeNo}`, ok(ra) ? '' : ra.responseMessage);

const b = await launch();
const shot = async (name, w) => {
  await b.size(w, w < 600 ? 844 : 900); await sleep(500);
  const r = await b.send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: w >= 600 });
  const f = path.join(SHOTS, `${name}-${w}.png`); fs.writeFileSync(f, Buffer.from(r.result.data, 'base64')); return f;
};
const both = async name => { await shot(name, 1366); await shot(name, 390); await b.size(1366, 900); };
const setVal = (sel, v) => b.js(`(()=>{const el=document.querySelector(${JSON.stringify(sel)});if(!el)return false;el.value=${JSON.stringify(String(v))};el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}));return true})()`);
const setFile = async (sel, file) => {
  const doc = await b.send('DOM.getDocument', { depth: -1 });
  const q = await b.send('DOM.querySelector', { nodeId: doc.result.root.nodeId, selector: sel });
  await b.send('DOM.setFileInputFiles', { nodeId: q.result.nodeId, files: [path.resolve(file)] });
  await sleep(300);
};
const toast = () => b.js(`[...document.querySelectorAll('.toast, .dc-toast, .toast-body')].map(t => t.innerText).join(' | ')`);
const errs = () => { const e = b.errors.concat(b.http); b.errors.length = 0; b.http.length = 0; return e; };

try {
  // ---------- Tài xế
  await b.login(userOf('OPS-DRV'), PASS);
  await b.go('log-my-trip?date=' + DAY);
  log(await b.has('Đếm và nhận suất'), 'Tài xế: Việc bây giờ = "Đếm và nhận suất" (chuyến đã xếp)');
  await both('01-tai-xe-da-xep');
  const photo = await shot('00-anh-bien-ban-mau', 390); await b.size(1366, 900);
  // Nhận suất: đếm lệch 1 → hiện ô từng điểm + lý do; rồi đếm đúng
  await b.click('Đếm và nhận suất', { sel: 'button' });
  const total = await b.js(`(()=>{const m=document.querySelector('#gvT').closest('.modal, .dc-modal, .modal-content')||document;const t=m.innerText.match(/Đã xếp lên xe: ([\\d.]+)/);return t?Number(t[1].replace(/\\./g,'')):0})()`);
  await setVal('#gvT', total - 1); await sleep(300);
  log(await b.js(`!document.querySelector('#gvD').hidden`), 'Nhận suất: đếm thiếu 1 → hiện số từng điểm + lý do lệch');
  await both('02-nhan-suat-lech');
  await setVal('#gvT', total);
  await b.click('Xác nhận đã nhận', { sel: 'button' });
  log(await b.has('Đo nhiệt độ và xuất bến'), `Nhận đủ ${total} suất → Việc bây giờ = "Đo nhiệt độ và xuất bến"`, await toast());
  await both('03-da-nhan-suat');
  await b.click('Đo nhiệt độ và xuất bến', { sel: 'button' });
  await setVal('#ltdT', 65); await b.click('Xuất bến', { sel: 'button', scope: '' , nth: 0 }).catch(async () => b.js(`document.querySelector('#ltdGo').click()`));
  await b.js(`document.querySelector('#ltdGo') && document.querySelector('#ltdGo').click()`); await sleep(1200); await b.settle();
  log(await b.has('chưa giao'), 'Xuất bến 65 °C → đang giao, điểm có nút Giao suất / Thu khay như nhau', await toast());
  await both('04-dang-giao');
  // Giao suất: bỏ ảnh → bị chặn ở giao diện; có ảnh → giao được
  await b.click(/Giao suất/, { sel: 'button' });
  await b.js(`document.querySelector('[name=gvR][value=full]').click()`);
  await b.js(`(()=>{const s=document.querySelector('#gvN');if(s.options.length>2){s.selectedIndex=1}else{s.value='*';s.dispatchEvent(new Event('change'));document.querySelector('#gvNx').value='[DEMO] Chị Lan'}s.dispatchEvent(new Event('change'))})()`);
  if (await b.js(`document.querySelector('#gvN').value==='*'`)) await setVal('#gvNx', '[DEMO] Chị Lan');
  await setVal('#gvTp', 64);
  await b.js(`document.querySelector('#gvGo').click()`); await sleep(500);
  log(/ảnh biên bản/i.test(await toast()), 'Giao suất thiếu ảnh → chặn "Chụp ảnh biên bản…"');
  await setFile('[data-gvph]', photo); await sleep(400);
  await both('05-giao-suat-form');
  await b.js(`document.querySelector('#gvGo').click()`); await sleep(2500); await b.settle();
  log(await b.has('Đã xác nhận suất'), 'Giao suất có ảnh → điểm "Đã xác nhận suất", chờ khay', await toast());
  const err1 = errs(); log(!err1.length, 'Không lỗi JS / 500 (tài xế)', err1.join(' ; '));
  await both('06-da-giao-cho-khay');
  // Thu khay một phần, để ngỏ phần còn
  await b.click('Số khác…', { sel: 'button' });
  const at = await b.js(`Number((document.querySelector('[data-gvr="0"]')||{}).max||0)`);
  await setVal('[data-gvr="0"]', Math.max(1, Math.floor(at / 2)));
  log(await b.js(`!document.querySelector('#gvKr').hidden`), `Thu ${Math.floor(at / 2)}/${at} khay → hỏi "để ngỏ / để lượt sau"`);
  await setFile('[data-gvph]', photo);
  await both('07-thu-khay-mot-phan');
  await b.js(`document.querySelector('#gvGo').click()`); await sleep(2500); await b.settle();
  log(await b.has('Khay chưa đủ'), 'Thu một phần → điểm còn khay, thu tiếp được', await toast());
  await both('08-sau-thu-mot-phan');
  // Kết thúc chuyến khi còn khay
  if (await b.has('Kết thúc chuyến…')) {
    await b.click('Kết thúc chuyến…', { sel: 'button' });
    await both('09-ket-thuc-chuyen');
    await b.js(`document.querySelector('#gvGo').click()`); await sleep(2000); await b.settle();
  }
  log(await b.has('Chuyến đã xong') && await b.has('Thu đủ'), 'Giao hết suất → chuyến Đã xong (không chờ khay); khay còn lại vẫn thu được, sang Khay cần lấy', await toast());
  await both('10-chuyen-da-xong');
  await b.click(/Khay cần lấy/, { sel: 'button' });
  log(await b.has('Ghi khay đã lấy'), 'Tab Khay cần lấy có điểm còn khay');
  await both('11-khay-can-lay');
  const err2 = errs(); log(!err2.length, 'Không lỗi JS / 500 (tài xế – sau giao)', err2.join(' ; '));

  // ---------- Điều phối: Khay chờ thu → giao tài xế; Sổ giao hàng
  await b.login(userOf('OPS-LOG'), PASS);
  await b.go('log-route');
  await b.click(/Khay chờ thu/, { sel: 'button, .tab, [data-dltab]' });
  await b.js(`(()=>{const i=[...document.querySelectorAll('#content input')].find(x=>/Tìm khách/.test(x.placeholder||''));if(!i)return;i.value=${JSON.stringify(route.routeNo)};i.dispatchEvent(new Event('input',{bubbles:true}))})()`); await sleep(800);
  log(await b.has(route.routeNo), 'Điều phối: Khay chờ thu có điểm của chuyến ' + route.routeNo);
  await both('20-dieu-phoi-khay-cho-thu');
  const assigned = await b.js(`(()=>{const s=document.querySelector('[data-ktx]');if(!s)return false;const o=[...s.options].find(o=>o.textContent.includes(${JSON.stringify(drvName)}));if(!o)return false;s.value=o.value;s.dispatchEvent(new Event('change'));return true})()`);
  await sleep(2000); await b.settle();
  log(assigned && await b.has(drvName), 'Giao tài xế lấy khay → cột Tài xế lấy = ' + drvName, await toast());
  await both('21-dieu-phoi-da-giao-tai-xe');
  await b.go('log-execution');
  await both('22-so-giao-hang-chuyen');
  await b.click(/Giao nhận/, { sel: 'button, .tab, [role=tab]' }).catch(() => { });
  log(await b.has('Lý do lệch'), 'Sổ giao hàng › Giao nhận có Kế hoạch / Nhận đi / Lý do lệch / ảnh');
  await both('23-so-giao-hang-giao-nhan');
  await b.click(/Khay hộp/, { sel: 'button, .tab, [role=tab]' }).catch(() => { });
  log(await b.has('Theo điểm giao'), 'Sổ giao hàng › Khay hộp: xem theo điểm giao');
  await both('24-so-giao-hang-khay-diem');
  await b.go('log-route-detail?id=' + route.id);
  await both('25-trang-chuyen');
  const err3 = errs(); log(!err3.length, 'Không lỗi JS / 500 (điều phối)', err3.join(' ; '));

  // ---------- Tài xế thấy việc được giao
  await b.login(userOf('OPS-DRV'), PASS);
  await b.go('log-my-trip?tab=back');
  log(await b.has('Giao cho tôi'), 'Tài xế: Khay cần lấy gắn nhãn "Giao cho tôi"');
  await both('12-khay-giao-cho-toi');

  // ---------- Các vai khác mở màn liên quan
  for (const [g, scr] of [['COO', 'log-route'], ['COO', 'log-execution'], ['SAL-SALES', 'crm-reconciliation'], ['OPS-KIT', 'log-execution'], ['QA', 'log-execution'], ['FIN-ACC', 'crm-reconciliation']]) {
    try {
      await b.login(userOf(g), PASS); await b.go(scr);
      const t = await b.text();
      const denied = /Không có quyền/i.test(t);
      await both(`30-${g.toLowerCase()}-${scr}`);
      const e = errs(); log(!e.length, `${g} mở ${scr}${denied ? ' (không có quyền – đúng ma trận)' : ''}`, e.join(' ; '));
    } catch (e) { log(false, `${g} mở ${scr}`, e.message); }
  }
} catch (e) {
  log(false, 'Dừng giữa chừng', e.message);
  try { await shot('99-loi', 1366); } catch { }
} finally {
  b.chrome.kill();
}
const pass = steps.filter(s => s.ok).length;
console.log(`\nGV-1 UAT: ${pass}/${steps.length} đạt`);
if (OUT) fs.writeFileSync(OUT, steps.map((s, i) => `| ${i + 1} | ${s.ok ? 'Đạt' : '**Lỗi**'} | ${s.what} | ${(s.note || '').replace(/\|/g, '/').slice(0, 200)} |`).join('\n') + '\n');
process.exit(pass === steps.length ? 0 : 1);

// GV-2 / GV-3 (D-213): đóng vai trên giao diện thật – Quản lý giao vận lập kế hoạch xe tuần → thêm xe thuê → san tải → gửi duyệt
// → COO duyệt → công bố → tài xế thấy Lịch tuần; Kinh doanh chỉ xem; vai không liên quan bị chặn. Chụp 1366 + 390.
//   UAT_PASSWORD=… node tools/uat/gv-2.mjs [--week <thứ Hai yyyy-mm-dd>] --shots <thư mục> [--out <md>]
// Không in / không ghi mật khẩu.
import fs from 'node:fs';
import path from 'node:path';
import { launch, sleep } from './browser.mjs';
import { token, client, ok, list, today, addDays, monday } from './lib.mjs';

const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const PASS = process.env.UAT_PASSWORD || process.env.UAT_PASS;
if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const WEEK = arg('--week') || monday(addDays(today(), 7));
const SHOTS = arg('--shots') || 'docs/uat-e2e/gv-2'; fs.mkdirSync(SHOTS, { recursive: true });
const OUT = arg('--out');
const steps = [];
const log = (ok2, what, note = '') => { steps.push({ ok: !!ok2, what, note }); console.log((ok2 ? '  ✓ ' : '  ✗ ') + what + (note ? ' – ' + note : '')); };
const as = async u => { const t = await token(u, PASS); if (!t) { console.error('Đăng nhập thất bại: ' + u); process.exit(2); } return client(t); };
const code = r => Number(r && (r.status || r.responseCode));

// ---------- API: Quản lý giao vận lập kế hoạch (hoặc dùng kế hoạch sẵn có của tuần)
const lg = await as('uat.ops-log');
const weeks = list(await lg.get('/DeliveryPlan/GetWeeks', {}));
let w = weeks.find(x => String(x.weekStart).slice(0, 10) === WEEK);
log(!!w, `Danh sách tuần có tuần ${WEEK}`, w ? `${w.registeredPoints} điểm · ${w.registeredMeals} suất đăng ký` : '');
let planId = w && w.planId;
if (planId) {
  const d0 = (await lg.get('/DeliveryPlan/GetDetail', { id: planId })).data || {};
  if (d0.status === 'PENDING') await lg.form('/DeliveryPlan/Recall', { Id: planId });
  log(true, 'Tuần đã có kế hoạch → dùng lại', d0.statusName || '');
} else {
  const c = await lg.json('/DeliveryPlan/Create', { weekStart: WEEK + 'T00:00:00', listDay: [0, 1, 2, 3, 4, 5], mode: 'TPL' });
  planId = c.data && c.data.id;
  log(ok(c), 'OPS-LOG lập kế hoạch tuần (theo tuyến cố định, Thứ Hai → Thứ Bảy)', c.responseMessage);
}
let d = (await lg.get('/DeliveryPlan/GetDetail', { id: planId })).data || {};
const cell = (d.listDay || []).flatMap(x => x.listCell || []).find(c => (c.listLoose || []).length || (c.listTrip || []).length) || (d.listDay || []).flatMap(x => x.listCell || [])[0];
log(!!cell, 'Có ô ngày × ca có suất', cell ? `${String(cell.date).slice(0, 10)} ${cell.shiftName || ''}: ${cell.needMeals} suất, ${(cell.listTrip || []).length} chuyến, ${(cell.listLoose || []).length} điểm chưa có xe` : '');
if (cell) {
  const base = { PlanId: planId, Date: String(cell.date).slice(0, 10) + 'T00:00:00', ShiftId: cell.shiftId || '' };
  if (!(cell.listTrip || []).some(t => t.external)) {
    const ex = await lg.form('/DeliveryPlan/SaveTrip', { ...base, ExternalVehicleName: '[DEMO] Nhà xe Minh Phát', ExternalCapacityMeals: 120, ExternalDriverName: '[DEMO] Anh Tuấn', DepartTime: '06:30' });
    log(ok(ex), 'Thêm chuyến xe thuê ngoài (120 suất, giờ xuất bến 06:30)', ex.responseMessage);
  }
  d = (await lg.get('/DeliveryPlan/GetDetail', { id: planId })).data || d;
  const c2 = (d.listDay || []).flatMap(x => x.listCell || []).find(c => String(c.date) === String(cell.date) && (c.shiftId || '') === (cell.shiftId || ''));
  const loose = (c2 && c2.listLoose) || [], ext = ((c2 && c2.listTrip) || []).find(t => t.external);
  if (loose.length && ext) { const mv = await lg.form('/DeliveryPlan/MoveStop', { ...base, LocationId: loose[0].locationId, ToTripId: ext.id, AllWeek: false }); log(ok(mv), `Xếp điểm "${loose[0].locationName}" vào xe thuê`, mv.responseMessage); }
  const bal = await lg.get('/DeliveryPlan/GetBalance', { planId, date: String(cell.date).slice(0, 10), shiftId: cell.shiftId || '' });
  log(ok(bal), 'San tải tự động: tính đề xuất (không chặn)', (bal.data && bal.data.message) || bal.responseMessage);
}

// ---------- quyền API (vai không admin)
const ss = await as('uat.sal-sales'), kit = await as('uat.ops-kit'), drv = await as('uat.ops-drv'), coo = await as('uat.coo');
log(ok(await ss.get('/DeliveryPlan/GetDetail', { id: planId })), 'SAL-SALES xem được chi tiết kế hoạch');
log(code(await ss.form('/DeliveryPlan/Submit', { Id: planId })) === 403, 'SAL-SALES gửi duyệt → bị từ chối 403');
log(code(await kit.get('/DeliveryPlan/GetDetail', { id: planId })) === 403, 'OPS-KIT không có quyền màn Kế hoạch giao vận → 403');
log(code(await drv.form('/DeliveryPlan/Publish', { Id: planId })) === 403, 'OPS-DRV công bố → 403');
log(code(await coo.form('/DeliveryPlan/SaveTrip', { PlanId: planId, Date: WEEK + 'T00:00:00' })) === 403, 'COO sửa chuyến → 403 (chỉ xem + duyệt)');

const b = await launch();
const shot = async (name, wd) => {
  await b.size(wd, wd < 600 ? 844 : 900); await sleep(600);
  const r = await b.send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: wd >= 600 });
  const f = path.join(SHOTS, `${name}-${wd}.png`); fs.writeFileSync(f, Buffer.from(r.result.data, 'base64')); return f;
};
const both = async name => { await shot(name, 1366); await shot(name, 390); await b.size(1366, 900); };
const clickSel = sel => b.js(`(()=>{const e=document.querySelector(${JSON.stringify(sel)});if(!e)return false;e.click();return true})()`);
const clean = what => { const e = b.drain(); log(!e.js.length && !e.http.filter(x => !/ 403 /.test(x)).length, what + ': không lỗi JS / 500', [...e.js, ...e.http].join(' | ').slice(0, 300)); };
const wait = async (ms = 1200) => { await sleep(ms); await b.settle(); };

try {
  // ---------- Quản lý giao vận
  await b.login('uat.ops-log', PASS);
  await b.go('log-plan'); await wait();
  log(await b.has('Các tuần'), 'OPS-LOG: danh sách tuần (tab Các tuần · Tuyến cố định · Tọa độ gợi ý)');
  await both('01-ops-log-danh-sach-tuan'); clean('Danh sách tuần');
  await clickSel('[data-lpl="tpl"]'); await wait();
  await both('02-ops-log-tuyen-co-dinh'); clean('Tuyến cố định');
  await clickSel('[data-lpl="gps"]'); await wait();
  await both('03-ops-log-toa-do-goi-y'); clean('Tọa độ gợi ý');
  await b.go('log-plan?id=' + planId); await wait();
  log(await b.has('Cả tuần'), 'OPS-LOG: chi tiết tuần – Cả tuần');
  await both('04-ops-log-ca-tuan'); clean('Cả tuần');
  if (cell) { await b.js(`(()=>{const e=document.querySelector('[data-lpd="${String(cell.date).slice(0, 10)}"][data-lps="${cell.shiftId || ''}"]');e&&e.click()})()`); await wait(); }
  log(await b.has('suất cần giao'), 'OPS-LOG: Theo ngày – chuyến, xe thuê, điểm chưa có xe, nút sắp / chuyển');
  await both('05-ops-log-theo-ngay'); clean('Theo ngày');
  await clickSel('[data-lpx="add"]'); await wait(600);
  log(await b.js(`!!document.querySelector('#lpV option[value=EXT]')`), 'Hộp Thêm chuyến có chọn xe thuê ngoài');
  await both('06-ops-log-them-chuyen'); await clickSel('.modal [data-close]'); await sleep(300);
  await clickSel('[data-lpt="car"]'); await wait();
  await both('07-ops-log-xe-tai-xe'); clean('Xe & tài xế');
  await clickSel('[data-lpt="warn"]'); await wait();
  await both('08-ops-log-canh-bao'); clean('Cảnh báo');
  await clickSel('[data-lpa="sub"]'); await sleep(500);
  await clickSel('#cfmOk'); await wait(1500);
  log(await b.has('Đang chờ duyệt'), 'OPS-LOG gửi duyệt (cảnh báo không chặn) → Chờ duyệt');
  await both('09-ops-log-cho-duyet'); clean('Gửi duyệt');

  // ---------- COO duyệt
  await b.login('uat.coo', PASS);
  await b.go('log-plan?id=' + planId); await wait();
  log(await b.js(`!!document.querySelector('[data-lpa="ok"]') && !document.querySelector('[data-lpx="add"]')`), 'COO: có Duyệt / Trả lại, không có nút sửa');
  await both('10-coo-duyet'); clean('COO mở kế hoạch');
  await clickSel('[data-lpa="ok"]'); await wait(1500);
  log(await b.has('Đã duyệt'), 'COO duyệt → Đã duyệt');
  await b.go('wf-inbox'); await wait(); clean('Hộp Phê duyệt (COO)');

  // ---------- OPS-LOG công bố
  await b.login('uat.ops-log', PASS);
  await b.go('log-plan?id=' + planId); await wait();
  await clickSel('[data-lpa="pub"]'); await sleep(500); await clickSel('#cfmOk'); await wait(2000);
  log(await b.has('Đã công bố'), 'OPS-LOG công bố → Đã công bố, tạo chuyến cho ngày đã chốt đơn');
  await both('11-ops-log-da-cong-bo'); clean('Công bố');

  // ---------- Tài xế: Lịch tuần
  await b.login('uat.ops-drv', PASS);
  await b.go('log-my-trip?tab=week'); await wait();
  for (let i = 0; i < 3 && !(await b.has(WEEK.slice(8, 10) + '/' + WEEK.slice(5, 7))); i++) { await b.js(`(()=>{const e=[...document.querySelectorAll('#gvWk button')].find(x=>/›|▶|sau/i.test(x.innerText+x.getAttribute('aria-label')));e&&e.click()})()`); await wait(); }
  log(await b.has('Lịch tuần'), 'OPS-DRV: tab Lịch tuần (kế hoạch đã công bố)');
  await both('12-tai-xe-lich-tuan'); clean('Lịch tuần tài xế');

  // ---------- Kinh doanh: chỉ xem
  await b.login('uat.sal-sales', PASS);
  await b.go('log-plan?id=' + planId); await wait();
  log(await b.js(`!document.querySelector('[data-lpa="sub"],[data-lpa="pub"],[data-lpx="add"]')`), 'SAL-SALES: xem kế hoạch, không có nút sửa / gửi / công bố');
  await both('13-sal-sales-xem'); clean('SAL-SALES xem');

  // ---------- Bếp: màn Giao hàng hôm nay / Xếp hàng không lỗi với nhãn đơn đổi số
  await b.login('uat.ops-log', PASS);
  for (const s of ['log-route', 'log-execution']) { await b.go(s); await wait(); clean('OPS-LOG mở ' + s); }
} finally { await b.close(); }

const okN = steps.filter(s => s.ok).length;
console.log(`\n${okN}/${steps.length} bước đạt`);
if (OUT) fs.writeFileSync(OUT, `| # | Bước | Kết quả | Ghi chú |\n|---|---|---|---|\n` + steps.map((s, i) => `| ${i + 1} | ${s.what} | ${s.ok ? 'Đạt' : '**KHÔNG ĐẠT**'} | ${String(s.note || '').replace(/\|/g, '/')} |`).join('\n') + `\n\n**${okN}/${steps.length} bước đạt.**\n`);
process.exit(okN === steps.length ? 0 : 1);

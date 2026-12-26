// KHT-7 (D-228, AC2): đi qua giao diện thật (Chrome headless, tài khoản uat.*) – 2 màn cũ và 4 bước Kế hoạch tuần – ghi chữ / nút / tab
// nhìn thấy ở từng chỗ, để đối chiếu từng dòng docs/claude/KHT_DOI_CHIEU.md. In JSON {ngữ cảnh: {text, js lỗi}} ra --out.
// Dùng: node tools/uat/kht-7-ui.mjs --fe http://localhost:4280 --out <tệp.json> [--a 2027-12-20] [--draft 2031-01-06] [--wait 2027-11-22]
import fs from 'node:fs';
import { launch, sleep } from './browser.mjs';
import { need } from './lib.mjs';

const arg = (k, d) => { const i = process.argv.indexOf('--' + k); return i > 0 ? process.argv[i + 1] : d; };
const FE = arg('fe', 'http://localhost:4280'), OUT = arg('out', 'kht-7-ui.json');
const A = arg('a', '2027-12-20'), DRAFT = arg('draft', '2031-01-06'), WAIT = arg('wait', '2027-11-22'), LOC = arg('loc', ''), DRAFT2 = arg('draft2', '2031-01-13'); // DRAFT2: tuần Nháp có món (kht-7-draft.mjs)
const pass = need('UAT_PASSWORD');
const out = {};
const b = await launch({ fe: FE, width: 1440, height: 900 });
// Chữ của màn (kể cả nút trong ⋯ và chữ gợi ý title) – không lấy hộp thoại.
const grab = () => b.js(`(()=>{const c=document.querySelector('#content');if(!c)return '';const t=[...c.querySelectorAll('[title],[aria-label],[placeholder]')].map(e=>[e.title,e.getAttribute('aria-label'),e.placeholder].filter(Boolean).join(' ')).join(' | ');return c.textContent.replace(/\\s+/g,' ')+' || '+t;})()`);
async function ctx(name, screen, tabs = []) {
  await b.go(screen);
  await b.waitFor(`!/Đang tải/.test((document.querySelector('#content')||{}).innerText||'Đang tải')`, 40000); await sleep(1200);
  let text = await grab();
  for (const t of tabs) { try { await b.click(t, { wait: 1500 }); await b.waitFor(`!/Đang tải/.test((document.querySelector('#content')||{}).innerText||'')`, 30000); await sleep(800); text += ' ##' + t + ': ' + await grab(); } catch (e) { text += ' ##' + t + ': (không bấm được)'; } }
  const d = b.drain();
  out[name] = { screen, text, js: d.js, http: d.http };
  console.log(`${name.padEnd(14)} ${screen} · ${text.length} ký tự · lỗi JS ${d.js.length} · 5xx ${d.http.length}`);
}
// Mở hộp thoại: chạy act() trên màn đang mở rồi lấy chữ hộp thoại (không ghi gì – chỉ mở rồi đóng).
const mgrab = () => b.js(`[...document.querySelectorAll('.modal.show .modal-content, .dc-modal')].map(m=>m.textContent.replace(/\\s+/g,' ')).join(' | ')`);
async function dlg(name, screen, act, note = '') {
  let text = '';
  try { if (screen) { await b.go(screen); await b.waitFor(`!/Đang tải/.test((document.querySelector('#content')||{}).innerText||'Đang tải')`, 40000); await sleep(1200); }
    await act(); await sleep(1500); text = (await mgrab()) || ('(trang) ' + await grab()); } catch (e) { text = '(không mở được: ' + e.message + ')'; }
  try { await b.closeModals(); } catch { }
  const d = b.drain(); out[name] = { screen: screen || '(tiếp)', text, js: d.js, http: d.http };
  console.log(`${name.padEnd(14)} ${note} · ${text.length} ký tự · lỗi JS ${d.js.length} · 5xx ${d.http.length}`);
}
const clickSel = sel => b.js(`(()=>{const e=document.querySelector(${JSON.stringify(sel)});if(!e)throw new Error('không thấy '+${JSON.stringify(sel)});e.scrollIntoView({block:'center'});e.click();return true})()`);
try {
  await b.login('uat.coo', pass);
  await ctx('old-menu', 'menu-menu');
  await ctx('s1-pub', `week-plan?week=${A}&step=1`, ['Menu thêm theo khách', 'Giá vốn & biên', 'Đổi món', 'Lịch sử', 'Lịch tuần']);
  await ctx('s1-wait', `week-plan?week=${WAIT}&step=1`);
  await ctx('s4-coo', `week-plan?week=${A}&step=4`, ['Theo khách hàng', 'Theo menu', 'Nguyên liệu', 'Lịch sử duyệt']);
  await ctx('list-coo', 'week-plan');
  await dlg('d-create', 'menu-menu', () => b.click('Lập thực đơn'), 'hộp Lập thực đơn');
  await dlg('d-search', 'menu-menu', async () => { await b.type('input[placeholder*="Tìm tuần"]', 'cơm'); await sleep(1500); }, 'tìm món ở danh sách');
  await dlg('d-cell-pub', `week-plan?week=${A}&step=1`, () => clickSel('.mws-cell[data-cell]'), 'bấm ô tuần đã công bố');
  await ctx('s1-draft2', `week-plan?week=${DRAFT2}&step=1`, ['Giá vốn & biên']);
  await dlg('d-cell-draft', `week-plan?week=${DRAFT2}&step=1`, () => clickSel('.mws-cell[data-cell]'), 'bấm ô tuần nháp');
  await dlg('d-suggest', `week-plan?week=${DRAFT2}&step=1`, () => b.click(/gợi ý menu/i), 'hộp gợi ý');
  await dlg('d-import', `week-plan?week=${DRAFT2}&step=1`, () => b.click(/Nhập từ Excel/), 'hộp nhập Excel');
  await b.login('uat.sal-sales', pass);
  await ctx('old-order', 'crm-order-week');
  await ctx('s1-draft', `week-plan?week=${DRAFT}&step=1`);
  await ctx('s2', `week-plan?week=${A}&step=2`, ['Chưa gửi', 'Khách sửa số', 'Chờ khách', 'Đã xác nhận', 'Nguyên liệu', 'Tất cả']);
  if (LOC) await ctx('s2-loc', `crm-order-week?week=${A}&loc=${LOC}`, ['Số theo menu', 'Lịch sử']);
  await dlg('d-point', `week-plan?week=${A}&step=2`, async () => { await b.click('Mở tất cả'); await sleep(800); await clickSel('[data-owo]'); await sleep(2500); }, 'mở tất cả + bấm điểm giao');
  if (LOC) await dlg('d-chgmenu', `crm-order-week?week=${A}&loc=${LOC}`, () => clickSel('#owMkPt'), 'hộp Đổi menu cả khách');
  await dlg('d-send', `week-plan?week=${A}&step=2`, async () => { await clickSel('input[type=checkbox][data-sel], .ow-sel input[type=checkbox], tbody input[type=checkbox]'); await sleep(600); await b.click(/Gửi khách/); }, 'chọn điểm + Gửi khách');
  await ctx('past-order', 'crm-order-week?week=2026-12-14');
  await ctx('jobs', 'adm-job');
  await ctx('s3', `week-plan?week=${A}&step=3`);
  await ctx('s4-sales', `week-plan?week=${A}&step=4`);
  await ctx('list-sales', 'week-plan');
  await b.size(390, 844);
  await ctx('s2-390', `week-plan?week=${A}&step=2`);
  await ctx('s1-390', `week-plan?week=${A}&step=1`);
} finally { b.close(); }
fs.writeFileSync(OUT, JSON.stringify(out, null, 1));
console.log('→ ' + OUT);

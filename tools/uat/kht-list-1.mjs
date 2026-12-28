// KHT-LIST-1 (anh 28/12/2026): màn Kế hoạch tuần – ô tìm, lọc Năm (mặc định năm nay) · Tháng · Tình trạng, tab có số, phân trang (khung list2 như Thực đơn tuần).
// Chạy: UAT_FE=http://localhost:4280 node tools/uat/kht-list-1.mjs [--users admin,uat.sal-head] [--shots <thư mục>]
// Mật khẩu: admin = DC_PASS, uat.* = UAT_PASSWORD (biến môi trường, không in ra).
import { launch, sleep } from './browser.mjs';

const argv = process.argv.slice(2);
const arg = (k, d) => { const i = argv.indexOf(k); return i >= 0 && argv[i + 1] ? argv[i + 1] : d; };
const USERS = arg('--users', 'admin,uat.sal-head').split(',');
const SHOTS = arg('--shots', '');
const YEAR = String(new Date().getFullYear());
let pass = 0, fail = 0;
const ok = (c, m) => { if (c) { pass++; console.log('  ✔', m); } else { fail++; console.log('  ✘', m); } };

const b = await launch();
// Dòng đang hiện: [Id, chữ ô tuần, chữ ô tình trạng]
const rows = () => b.js(`[...document.querySelectorAll('#wpBody tr[data-row]')].map(tr => [tr.dataset.row, tr.cells[0].innerText, tr.cells[1].innerText])`);
const toks = () => b.js(`[...document.querySelectorAll('#wpBody .dl-tok')].map(x => x.innerText.replace('✕','').replace(/\\s+/g,' ').trim())`);
const overlaps = (id, y, m) => { const a = new Date(id + 'T00:00:00'), e = new Date(a); e.setDate(e.getDate() + 6); return [a, e].some(d => (!y || d.getFullYear() === +y) && (!m || d.getMonth() + 1 === +m)); };
const pick = async (k, v, on = true) => {
  const shut = () => b.js(`(()=>{const p=document.querySelector('#wpBody [data-dlpop]'); return !p || p.classList.contains('hide')})()`);
  if (await shut()) { await b.js(`document.querySelector('#wpBody [data-dd="${k}"]').click()`); await sleep(300); }
  const r = await b.js(`(()=>{const c=document.querySelector('#wpBody [data-dlpop] input[data-ck][value="${v}"]'); if(!c) return false; if(c.checked!==${on}){c.checked=${on}; c.dispatchEvent(new Event('change',{bubbles:true}));} return true})()`);
  await b.js('document.body.click()'); await sleep(300); return r;
};

for (const user of USERS) {
  const pw = user === 'admin' ? process.env.DC_PASS : process.env.UAT_PASSWORD;
  if (!pw) { console.log('bỏ qua', user, '– thiếu mật khẩu trong biến môi trường'); continue; }
  console.log('==', user);
  await b.login(user, pw);
  await b.go('week-plan');
  await b.waitFor(`!!document.querySelector('#wpBody tr[data-row], #wpBody .empty')`, 30000);
  // 1. khung lọc như Thực đơn tuần
  const dd = await b.js(`[...document.querySelectorAll('#wpBody [data-dd]')].map(x => x.dataset.dd).join(',')`);
  ok(dd === 'yr,mo,ws', 'Có 3 nút lọc Năm · Tháng · Tình trạng (' + dd + ')');
  ok(await b.js(`!!document.querySelector('#wpBody .dl-search input[data-q]')`), 'Có ô tìm');
  ok((await toks()).some(t => t === 'Năm: ' + YEAR), 'Mặc định lọc Năm: ' + YEAR);
  let r = await rows();
  ok(r.length > 0 && r.every(x => overlaps(x[0], YEAR)), `Mọi dòng thuộc năm ${YEAR} (${r.length} dòng trang 1)`);
  if (SHOTS) await b.shot(`${SHOTS}/week-plan-${user}-1440.png`);
  // 2. Tháng (của năm đang lọc)
  ok(await pick('mo', '12'), 'Chọn Tháng 12');
  r = await rows();
  ok(r.every(x => overlaps(x[0], YEAR, 12)) && (await toks()).includes('Tháng: Tháng 12'), `Lọc Năm ${YEAR} + Tháng 12 → ${r.length} tuần, đều chạm tháng 12/${YEAR}`);
  await pick('mo', '12', false);
  // 3. Tìm
  const first = (await rows())[0];
  if (first) {
    const wk = first[1].match(/Tuần \d+/)[0];
    await b.type('#wpBody [data-q]', wk); await sleep(300);
    r = await rows();
    ok(r.length > 0 && r.every(x => x[1].includes(wk.split(' ')[1])), `Tìm "${wk}" → ${r.length} dòng khớp`);
    await b.js(`document.querySelector('#wpBody [data-qx]').click()`); await sleep(300);
  }
  // 4. Bỏ lọc năm → phân trang
  await b.js(`document.querySelector('#wpBody [data-rm="yr"]').click()`); await sleep(300);
  const total = await b.js(`(document.querySelector('#wpBody .dl-cnt')||{}).innerText||''`);
  const n = +(total.split('/')[1] || '0').replace(/\D/g, '');
  ok(n > 0, 'Bỏ lọc năm → ' + total.trim());
  if (n > 10) {
    ok(await b.js(`!!document.querySelector('#wpBody .pages [data-pg="2"]')`), 'Có nút trang 2');
    await b.js(`document.querySelector('#wpBody .pages [data-pg="2"]').click()`); await sleep(400);
    ok(/^\s*\d+–\d+/.test(await b.js(`document.querySelector('#wpBody .dl-cnt').innerText`)) && (await b.js(`document.querySelector('#wpBody .pages .active').innerText`)) === '2', 'Sang trang 2');
  }
  await pick('yr', YEAR);
  // 5. Tab có số theo lọc
  const tabs = await b.js(`[...document.querySelectorAll('[data-dltabs] [data-dltab]')].map(x => x.innerText.replace(/\\s+/g,' ').trim())`);
  ok(tabs.length === 6 && tabs[0].startsWith('Tất cả'), 'Tab: ' + tabs.join(' | '));
  await b.js(`document.querySelector('[data-dltabs] [data-dltab="past"]').click()`); await sleep(1500);
  await b.waitFor(`location.hash.includes('tab=past')`, 5000);
  r = await rows();
  ok((await b.js('location.hash')).includes('tab=past') && r.every(x => overlaps(x[0], YEAR)), 'Tab Đã qua → địa chỉ ?tab=past (' + r.length + ' dòng)');
  // 6. Mở tuần rồi quay lại → giữ lọc
  await b.js(`document.querySelector('[data-dltabs] [data-dltab="all"]').click()`); await sleep(400);
  for (let i = 0; i < 5 && !(await toks()).includes('Tháng: Tháng 12'); i++) { await pick('mo', '12'); await sleep(i * 600); } // tab Đã qua tải nốt tuần cũ rồi vẽ lại – chờ xong
  ok((await toks()).includes('Tháng: Tháng 12'), 'Bật lại lọc Tháng 12 trước khi mở tuần');
  const open = (await rows())[0];
  if (open) {
    await b.js(`document.querySelector('#wpBody tr[data-row] [data-wpopen]').click()`);
    await b.waitFor(`location.hash.includes('week=')`, 8000); await b.settle(1200);
    await b.js('history.back()'); await sleep(800);
    await b.waitFor(`!!document.querySelector('#wpBody tr[data-row], #wpBody .empty')`, 30000);
    ok(!(await b.js(`!!document.querySelector('[data-wpbar]')`)), 'Quay lại danh sách: không còn thanh chọn tuần / 4 bước của trang tuần');
    const t = await toks();
    ok(t.includes('Năm: ' + YEAR) && t.includes('Tháng: Tháng 12'), 'Quay lại từ tuần → giữ lọc (' + t.join(', ') + ')');
  }
  await b.size(390, 844);
  if (SHOTS) await b.shot(`${SHOTS}/week-plan-${user}-390.png`);
  ok(await b.js(`document.documentElement.scrollWidth <= innerWidth + 1`), 'Điện thoại 390: không tràn ngang');
  await b.size(1366, 900);
  const e = b.drain();
  ok(!e.js.length && !e.http.length, 'Không lỗi JS / 500' + (e.js.length || e.http.length ? ': ' + e.js.concat(e.http).join(' ; ') : ''));
}
b.chrome.kill();
console.log(`\nKHT-LIST-1: ${pass}/${pass + fail} đạt`);
process.exit(fail ? 1 : 0);

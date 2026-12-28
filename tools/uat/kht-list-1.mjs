// KHT-LIST-1 (anh 28/12/2026): màn Kế hoạch tuần – ô tìm, chọn Năm (một năm, mặc định năm nay) · lọc Tháng · Tình trạng, tab có số, phân trang (khung list2 như Thực đơn tuần).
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
  // 1. khung lọc như Thực đơn tuần; Năm = ô chọn MỘT năm, luôn có giá trị, mặc định năm nay
  const yv = () => b.js(`(document.querySelector('#wpBody [data-wpyear]')||{}).value||''`);
  const setYear = async y => { await b.type('#wpBody [data-wpyear]', y); await sleep(400); };
  const dd = await b.js(`[...document.querySelectorAll('#wpBody [data-dd]')].map(x => x.dataset.dd).join(',')`);
  ok(dd === 'mo,ws', 'Nút lọc Tháng · Tình trạng (' + dd + ')');
  ok(await b.js(`!!document.querySelector('#wpBody .dl-search input[data-q]')`), 'Có ô tìm');
  const opts = await b.js(`[...document.querySelectorAll('#wpBody [data-wpyear] option')].map(o => o.value)`);
  ok(await b.js(`!document.querySelector('#wpBody [data-wpyear]').multiple`) && opts.length && opts.every(v => /^\d{4}$/.test(v)), 'Năm là ô chọn một năm, không có lựa chọn trống (' + opts.join(', ') + ')');
  ok((await yv()) === YEAR && !(await toks()).length, 'Mặc định Năm ' + YEAR + ', chưa có lọc khác');
  let r = await rows();
  ok(r.length > 0 && r.every(x => overlaps(x[0], YEAR)), `Mọi dòng thuộc năm ${YEAR} (${r.length} dòng trang 1)`);
  if (SHOTS) await b.shot(`${SHOTS}/week-plan-${user}-1440.png`);
  // 2. Tháng (của năm đang chọn)
  ok(await pick('mo', '12'), 'Chọn Tháng 12');
  r = await rows();
  ok(r.every(x => overlaps(x[0], YEAR, 12)) && (await toks()).includes('Tháng: Tháng 12'), `Năm ${YEAR} + Tháng 12 → ${r.length} tuần, đều chạm tháng 12/${YEAR}`);
  // "Xóa tất cả" bỏ lọc tháng nhưng Năm vẫn giữ
  await b.js(`(document.querySelector('#wpBody [data-clrall]')||{click(){}}).click()`); await sleep(300);
  ok(!(await toks()).length && (await yv()) === YEAR, 'Xóa tất cả → bỏ lọc Tháng, Năm vẫn ' + YEAR);
  // 3. Tìm
  const first = (await rows())[0];
  if (first) {
    const wk = first[1].match(/Tuần \d+/)[0];
    await b.type('#wpBody [data-q]', wk); await sleep(300);
    r = await rows();
    ok(r.length > 0 && r.every(x => x[1].includes(wk.split(' ')[1])), `Tìm "${wk}" → ${r.length} dòng khớp`);
    await b.js(`document.querySelector('#wpBody [data-qx]').click()`); await sleep(300);
  }
  // 4. Đổi năm (năm nhiều tuần nhất) → phân trang
  let other = null, best = -1;
  for (const y of opts) { await setYear(y); const t = await b.js(`(document.querySelector('#wpBody .dl-cnt')||{}).innerText||''`); const n = +(t.split('/')[1] || '0').replace(/\D/g, ''); if (y !== YEAR && n > best) { best = n; other = y; } }
  if (other) {
    await setYear(other);
    r = await rows();
    ok(r.length > 0 && r.every(x => overlaps(x[0], other)), `Chọn Năm ${other} → ${best} tuần, đều thuộc năm ${other}`);
    if (best > 10) {
      ok(await b.js(`!!document.querySelector('#wpBody .pages [data-pg="2"]')`), 'Có nút trang 2');
      await b.js(`document.querySelector('#wpBody .pages [data-pg="2"]').click()`); await sleep(400);
      ok((await b.js(`document.querySelector('#wpBody .pages .active').innerText`)) === '2', 'Sang trang 2: ' + (await b.js(`document.querySelector('#wpBody .dl-cnt').innerText`)));
    }
  }
  await setYear(YEAR);
  // 5. Tab có số theo năm
  const tabs = await b.js(`[...document.querySelectorAll('[data-dltabs] [data-dltab]')].map(x => x.innerText.replace(/\\s+/g,' ').trim())`);
  ok(tabs.length === 6 && tabs[0].startsWith('Tất cả'), 'Tab: ' + tabs.join(' | '));
  await b.js(`document.querySelector('[data-dltabs] [data-dltab="past"]').click()`); await sleep(1500);
  await b.waitFor(`location.hash.includes('tab=past')`, 5000);
  r = await rows();
  ok((await b.js('location.hash')).includes('tab=past') && r.every(x => overlaps(x[0], YEAR)), 'Tab Đã qua → địa chỉ ?tab=past (' + r.length + ' dòng)');
  // 6. Mở tuần rồi quay lại → giữ năm + lọc
  await b.js(`document.querySelector('[data-dltabs] [data-dltab="all"]').click()`); await sleep(400);
  if (other) await setYear(other);
  for (let i = 0; i < 5 && !(await toks()).includes('Tháng: Tháng 12'); i++) { await pick('mo', '12'); await sleep(i * 600); } // tab Đã qua tải nốt tuần cũ rồi vẽ lại – chờ xong
  ok((await toks()).includes('Tháng: Tháng 12'), 'Bật lọc Tháng 12 trước khi mở tuần');
  const keepY = await yv();
  if ((await rows())[0]) {
    await b.js(`document.querySelector('#wpBody tr[data-row] [data-wpopen]').click()`);
    await b.waitFor(`location.hash.includes('week=')`, 8000); await b.settle(1200);
    await b.js('history.back()'); await sleep(800);
    await b.waitFor(`!!document.querySelector('#wpBody tr[data-row], #wpBody .empty')`, 30000);
    ok(!(await b.js(`!!document.querySelector('[data-wpbar]')`)), 'Quay lại danh sách: không còn thanh chọn tuần / 4 bước của trang tuần');
    const t = await toks();
    ok((await yv()) === keepY && t.includes('Tháng: Tháng 12'), `Quay lại từ tuần → giữ Năm ${keepY} + ${t.join(', ')}`);
  }
  // 7. Sang màn khác rồi vào lại từ menu → về mặc định năm nay
  await b.go('home'); await b.go('week-plan');
  await b.waitFor(`!!document.querySelector('#wpBody tr[data-row], #wpBody .empty')`, 30000);
  ok((await yv()) === YEAR && !(await toks()).length, 'Vào lại từ màn khác → Năm ' + YEAR + ', bỏ lọc cũ');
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

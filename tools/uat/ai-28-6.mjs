// AI-28.6: chụp màn Trợ lý (#/ai-bot-tro-ly) + khung nổi + chuyển hướng tab Chat cũ (1440 + 390). UAT_PASSWORD=… node tools/uat/ai-28-6.mjs [--out <thư mục>]
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-22/AI-28/28.6'; fs.mkdirSync(OUT, { recursive: true });
const b = await launch();
const shot = async name => { for (const wd of [1440, 390]) { await b.size(wd, wd < 600 ? 844 : 900); await sleep(800); await b.shot(`${OUT}/${name}-${wd}.png`); } await b.size(1440, 900); };
const errs = [], checks = [];
const ok = (name, v) => { checks.push(`${v ? '✔' : '✘'} ${name}`); };
for (const [user, pass] of [['uat.sal-head', process.env.UAT_PASSWORD], ['admin', process.env.DC_PASS || 'admin']]) {
  try { await b.login(user, pass); } catch (e) { console.log('bỏ qua', user, e.message); continue; }
  const u = user.replace(/\W+/g, '-');
  await b.go('ai-agents?tab=chat&q=' + encodeURIComponent('Ngày mai bao nhiêu suất?')); await sleep(1800);
  ok(`${u}: tab Chat cũ → màn Trợ lý`, (await b.js('location.hash')).includes('ai-bot-tro-ly'));
  ok(`${u}: câu q điền sẵn`, (await b.js(`(document.querySelector('#tlT')||{}).value||''`)).includes('suất'));
  ok(`${u}: không dải tiêu đề, không nút nổi`, await b.js(`!document.querySelector('.tl-full .tl-hd') && !document.querySelector('#asFab')`));
  await b.js(`document.querySelector('#tlT').value=''; document.querySelector('#tlN').click()`); await sleep(1200);
  ok(`${u}: cuộc trống hiện lưới câu hỏi nhanh`, await b.js(`document.querySelectorAll('.tl-em .tl-li').length > 0`));
  await shot(`${u}-tro-ly-trong`);
  await b.js(`document.querySelector('.tl-em [data-qk]').click()`); await sleep(2500);
  ok(`${u}: câu hỏi nhanh chạy (thẻ kết quả hoặc ô nhập)`, await b.js(`!!document.querySelector('.tl .ac-quick, #tlQin')`));
  await b.js(`document.querySelector('#tlM').click()`); await sleep(400);
  ok(`${u}: menu ⋯ mở`, await b.js(`!!document.querySelector('.tl-more.on')`));
  await shot(`${u}-tro-ly-menu`);
  await b.js(`document.body.click()`); await sleep(300);
  await b.js(`document.querySelector('#tlQ').click()`); await sleep(600);
  ok(`${u}: ⚡ câu hỏi nhanh có chip theo mảng hoặc danh sách`, await b.js(`!!document.querySelector('.tl-qk.on .tl-li')`));
  await shot(`${u}-tro-ly-cau-nhanh`);
  await b.go('home'); await sleep(1500);
  await b.js(`(document.querySelector('#asFab')||{click(){}}).click()`); await sleep(1500);
  ok(`${u}: khung nổi "Đang xem"`, (await b.js(`(document.querySelector('.tl-fl .tl-hd')||{}).innerText||''`)).includes('Đang xem'));
  ok(`${u}: khung nổi không còn ô chọn agent`, await b.js(`!document.querySelector('#asAg')`));
  await shot(`${u}-khung-noi`);
  await b.js(`document.querySelector('#tlFull').click()`); await sleep(1500);
  ok(`${u}: ⤢ sang màn Trợ lý giữ cuộc`, (await b.js('location.hash')).includes('ai-bot-tro-ly?conv='));
  const d = b.drain(); if (d.js.length || d.http.length) errs.push(user + ': ' + JSON.stringify(d));
}
console.log(checks.join('\n'));
console.log('Ảnh:', fs.readdirSync(OUT).length, '· lỗi JS/HTTP:', errs.length ? errs.join(' | ') : 0);
await b.close?.(); process.exit(checks.some(c => c.startsWith('✘')) || errs.length ? 1 : 0);

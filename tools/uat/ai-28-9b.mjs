// AI-28.9b (D-215 a, b, h): Trợ lý = mục đơn ngay trên Phê duyệt; Vận hành trợ lý ở Quản trị hệ thống (chỉ FIN-IT); CEO mở Báo cáo ngày từ ⋯ Trợ lý;
// COO không mở được tab quản lý; link cũ (#/ai-agents?tab=chat, #/ai-tasks, #/ai-cost…) không gãy. Ảnh 1440 + 390.
// UAT_PASSWORD=… node tools/uat/ai-28-9b.mjs [--out <thư mục>]
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-23/AI-28/28.9b'; fs.mkdirSync(OUT, { recursive: true });
const b = await launch();
const shot = async name => { for (const wd of [1440, 390]) { await b.size(wd, wd < 600 ? 844 : 900); await sleep(800); await b.shot(`${OUT}/${name}-${wd}.png`); } await b.size(1440, 900); };
const errs = [], checks = [];
const ok = (name, v) => { checks.push(`${v ? '✔' : '✘'} ${name}`); };
const nav = () => b.js(`[...document.querySelectorAll('#navGroups > li.dc-group')].map(li => li.classList.contains('dc-single') ? li.querySelector('.nav-text').innerText.trim() : li.dataset.g)`);
const navLinks = () => b.js(`[...document.querySelectorAll('#navGroups [data-nav]')].map(a => a.dataset.nav)`);
const drain = who => { const d = b.drain(); const http = d.http.filter(x => !/403/.test(JSON.stringify(x))); if (d.js.length || http.length) errs.push(who + ': ' + JSON.stringify(d)); };

// FIN-IT: Trợ lý trên Phê duyệt (nếu có Phê duyệt); Vận hành trợ lý trong Quản trị hệ thống; mở đủ 6 tab.
await b.login('uat.fin-it', process.env.UAT_PASSWORD);
await b.go('home'); await sleep(2500);
let g = await nav();
ok('FIN-IT: mục đầu thanh bên là Trợ lý: ' + g.slice(0, 3).join(' · '), g[0] === 'Trợ lý');
ok('FIN-IT: Trợ lý đứng trên Phê duyệt', !g.includes('Phê duyệt') || g.indexOf('Trợ lý') < g.indexOf('Phê duyệt'));
ok('FIN-IT: Vận hành trợ lý nằm trong Quản trị hệ thống', await b.js(`(li => !!li && [...li.querySelectorAll('a[data-nav]')].some(a => a.dataset.nav === 'ai-agents' && a.innerText.includes('Vận hành trợ lý')))(document.querySelector('#navGroups li[data-g="Quản trị hệ thống"]'))`));
ok('FIN-IT: Ban điều hành không còn Trung tâm Agent', !(await b.js(`document.querySelector('#navGroups').innerText`)).includes('Trung tâm Agent'));
await shot('fin-it-menu');
await b.go('ai-agents'); await sleep(3000);
ok('FIN-IT: 5 tab quản lý, chưa có Báo cáo ngày (D-215 h: mặc định chỉ CEO, FIN-IT cần được cấp)', (await b.js(`[...document.querySelectorAll('.ac-tab')].map(a => a.firstChild.textContent.trim()).join('|')`)) === 'Tổng quan|Luồng liên phòng|Lịch chạy|Nhật ký|Chi phí & hạn mức');
ok('FIN-IT: đường dẫn đầu trang "Quản trị hệ thống › Vận hành trợ lý"', (await b.js(`document.querySelector('.breadcrumb').innerText`)).includes('Quản trị hệ thống'));
await b.go('ai-cost'); await sleep(2000);
ok('Link cũ #/ai-cost → tab Chi phí & hạn mức', (await b.js('location.hash')).includes('tab=usage'));
await b.go('ai-agents?tab=chat'); await sleep(2000);
ok('Link cũ ?tab=chat → màn Trợ lý', (await b.js('location.hash')).includes('ai-bot-tro-ly'));
ok('Mục Trợ lý được tô khi đang mở', await b.js(`!!document.querySelector('#navGroups li.dc-single [data-nav="ai-bot-tro-ly"]')`));
drain('fin-it');

// CEO: không có Vận hành trợ lý trên menu; ⋯ Trợ lý có Báo cáo sử dụng ngày; Báo cáo ngày + Chi phí mở bằng link.
await b.login('uat.ceo', process.env.UAT_PASSWORD);
await b.go('home'); await sleep(2500);
g = await nav();
ok('CEO: Trợ lý trên Phê duyệt: ' + g.slice(0, 3).join(' · '), g.indexOf('Trợ lý') === 0 && (g.indexOf('Phê duyệt') < 0 || g.indexOf('Phê duyệt') === 1));
ok('CEO: không có Vận hành trợ lý trên menu', !(await navLinks()).includes('ai-agents'));
await shot('ceo-menu');
await b.go('ai-bot-tro-ly'); await sleep(2500);
await b.js(`document.querySelector('#tlM').click()`); await sleep(500);
ok('CEO: ⋯ có "Báo cáo sử dụng ngày"', await b.js(`!!document.querySelector('.tl-more.on [data-report]')`));
await b.go('ai-agents?tab=day'); await sleep(2500);
ok('CEO: mở Báo cáo ngày bằng link', await b.js(`!!document.querySelector('#udCard')`));
const ceoTabs = await b.js(`[...document.querySelectorAll('.ac-tab')].map(a => a.firstChild.textContent.trim())`);
ok('CEO: không có tab Tổng quan / Lịch chạy / Nhật ký: ' + ceoTabs.join(' · '), !ceoTabs.some(t => ['Tổng quan', 'Lịch chạy', 'Nhật ký'].includes(t)));
await b.go('ai-agents?tab=usage'); await sleep(2500);
ok('CEO: Chi phí & hạn mức mở bằng link', await b.js(`!!document.querySelector('.ac-budget')`));
drain('ceo');

// COO: không mở được tab quản lý (Tổng quan / Lịch chạy / Nhật ký / Chi phí); vẫn có Luồng liên phòng bằng link; Trợ lý trên Phê duyệt.
await b.login('uat.coo', process.env.UAT_PASSWORD);
await b.go('home'); await sleep(2500);
g = await nav();
ok('COO: Trợ lý trên Phê duyệt: ' + g.slice(0, 3).join(' · '), g.indexOf('Trợ lý') === 0 && (g.indexOf('Phê duyệt') < 0 || g.indexOf('Phê duyệt') === 1));
ok('COO: không có Vận hành trợ lý trên menu', !(await navLinks()).includes('ai-agents'));
for (const t of ['overview', 'log', 'schedule', 'usage']) {
  await b.go('ai-agents?tab=' + t); await sleep(2000);
  ok(`COO: không mở được tab ${t}`, await b.js(`!document.querySelector('.ac-tab.on') || document.querySelector('.ac-tab.on').getAttribute('href').endsWith('tab=flow')`) && !(await b.js(`!!document.querySelector('.ac-mon-t, #lgFl, .ac-budget')`)));
}
await b.go('ai-agents?tab=flow'); await sleep(2500);
ok('COO: Luồng liên phòng vẫn mở bằng link', await b.js(`!!document.querySelector('.ac-flow')`));
drain('coo');

// Nhân viên kinh doanh (không có Trợ lý theo mặc định? – kiểm theo quyền thật): không thấy Vận hành trợ lý.
await b.login('uat.sal-head', process.env.UAT_PASSWORD);
await b.go('home'); await sleep(2500);
g = await nav();
ok('TP kinh doanh: Trợ lý đầu thanh bên: ' + g.slice(0, 3).join(' · '), g[0] === 'Trợ lý');
ok('TP kinh doanh: không có Vận hành trợ lý', !(await navLinks()).includes('ai-agents'));
await shot('sal-head-menu');
drain('sal-head');

console.log(checks.join('\n'));
console.log('Ảnh:', fs.readdirSync(OUT).length, '· lỗi JS/HTTP:', errs.length ? errs.join(' | ') : 0);
await b.close?.(); process.exit(checks.some(c => c.startsWith('✘')) || errs.length ? 1 : 0);

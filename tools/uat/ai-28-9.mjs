// AI-28.9 (D-215 g): "Vận hành trợ lý" – 6 tab, chấm tình trạng, 7 chỉ số + bảng 13 mảng việc, bỏ Giao việc (→ #/wf-task), Nhật ký lọc Mảng / Phòng ban / Người (1440 + 390).
// UAT_PASSWORD=… node tools/uat/ai-28-9.mjs [--out <thư mục>]
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-23/AI-28/28.9'; fs.mkdirSync(OUT, { recursive: true });
const b = await launch();
const shot = async name => { for (const wd of [1440, 390]) { await b.size(wd, wd < 600 ? 844 : 900); await sleep(800); await b.shot(`${OUT}/${name}-${wd}.png`); } await b.size(1440, 900); };
const errs = [], checks = [];
const ok = (name, v) => { checks.push(`${v ? '✔' : '✘'} ${name}`); };
// AI-28.9b (D-215 h): chỉ FIN-IT vào Vận hành trợ lý; Báo cáo ngày mặc định chỉ CEO (FIN-IT cần được cấp) → 5 tab.
const TABS = ['Tổng quan', 'Luồng liên phòng', 'Lịch chạy', 'Nhật ký', 'Chi phí & hạn mức'];

await b.login('uat.fin-it', process.env.UAT_PASSWORD);
await b.go('ai-agents'); await sleep(3500);
ok('Tiêu đề "Vận hành trợ lý"', (await b.js(`document.querySelector('.page-heading h1').innerText`)).includes('Vận hành trợ lý'));
ok('Chấm tình trạng cạnh tiêu đề', await b.js(`(d=>!!d && !d.hidden)(document.querySelector('#acDot'))`));
const tabs = await b.js(`[...document.querySelectorAll('.ac-tab')].map(a=>a.firstChild.textContent.trim())`);
ok('Đủ 5 tab đúng tên, không còn Giao việc: ' + tabs.join(' · '), JSON.stringify(tabs) === JSON.stringify(TABS));
ok('Không còn dải sức khỏe / ô robot', await b.js(`!document.querySelector('.ac-health, .ac-tiles, .ac-groups')`));
ok('Hàng chỉ số 7 thẻ', (await b.js(`document.querySelectorAll('#acBody .kpis .kpi').length`)) === 7);
ok('Bảng Mảng việc 13 dòng', (await b.js(`document.querySelectorAll('.ac-mon-t tbody tr').length`)) === 13);
ok('Cột Mảng / Câu hỏi / Câu AI / Trả lời được / Chi phí / Tình trạng', (await b.js(`[...document.querySelectorAll('.ac-mon-t thead th')].map(t=>t.innerText).join('|')`)) === 'Mảng|Câu hỏi|Câu AI|Trả lời được|Chi phí|Tình trạng');
await shot('tong-quan');
await b.js(`document.querySelector('.ac-mon-t tbody tr').click()`); await sleep(2000);
ok('Nhấp dòng mảng → khung chi tiết', await b.js(`!!document.querySelector('.ac-dw .ac-dh')`));
await shot('khung-mang');
await b.js(`document.querySelector('.ac-dw').remove()`);
await b.go('ai-agents?tab=tasks'); await sleep(2000);
ok('Liên kết cũ ?tab=tasks → Giao việc (#/wf-task)', (await b.js('location.hash')).includes('wf-task'));
await b.go('ai-tasks'); await sleep(2000);
ok('Liên kết cũ #/ai-tasks → #/wf-task', (await b.js('location.hash')).includes('wf-task'));
await b.go('ai-agents?tab=log'); await sleep(3000);
ok('Nhật ký có lọc Mảng / Phòng ban / Người hỏi', await b.js(`!!(document.querySelector('#lgA') && document.querySelector('#lgD') && document.querySelector('#lgU'))`));
ok('Nhật ký: ô Phòng ban có danh sách', (await b.js(`document.querySelectorAll('#lgD option').length`)) > 1);
ok('Nhật ký: cột Chức năng', (await b.js(`[...document.querySelectorAll('#lgB thead th')].map(t=>t.innerText).join('|')`)).includes('Chức năng') || (await b.js(`document.querySelector('#lgB').innerText`)).includes('Chưa có'));
await b.js(`(()=>{document.querySelector('#lgA').value='WH';document.querySelector('#lgGo').click();})()`); await sleep(2500);
ok('Nhật ký: lọc mảng Kho chạy được', await b.js(`!document.querySelector('#lgB .notice.warn')`));
await shot('nhat-ky');
await b.go('ai-agents?tab=usage'); await sleep(3000);
ok('Chi phí & hạn mức mở được', await b.js(`!!document.querySelector('#usQuotaCard') || !!document.querySelector('.ac-budget')`));
let d = b.drain(); if (d.js.length || d.http.length) errs.push('ceo: ' + JSON.stringify(d));

await b.login('uat.sal-head', process.env.UAT_PASSWORD);
await b.go('ai-agents'); await sleep(2500);
ok('KD: không có Tổng quan Vận hành trợ lý', await b.js(`!document.querySelector('.ac-mon-t')`));
d = b.drain(); const http = d.http.filter(x => !/403/.test(JSON.stringify(x))); if (d.js.length || http.length) errs.push('sal-head: ' + JSON.stringify(d));
console.log(checks.join('\n'));
console.log('Ảnh:', fs.readdirSync(OUT).length, '· lỗi JS/HTTP:', errs.length ? errs.join(' | ') : 0);
await b.close?.(); process.exit(checks.some(c => c.startsWith('✘')) || errs.length ? 1 : 0);

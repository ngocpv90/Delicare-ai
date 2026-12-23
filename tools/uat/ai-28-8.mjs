// AI-28.8: Chi phí & hạn mức (bảng hạn mức phòng ban / người dùng, đặt hạn mức) + Báo cáo ngày + mục ⋯ của Trợ lý (1440 + 390).
// UAT_PASSWORD=… node tools/uat/ai-28-8.mjs [--out <thư mục>]
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-23/AI-28/28.8'; fs.mkdirSync(OUT, { recursive: true });
const b = await launch();
const shot = async name => { for (const wd of [1440, 390]) { await b.size(wd, wd < 600 ? 844 : 900); await sleep(800); await b.shot(`${OUT}/${name}-${wd}.png`); } await b.size(1440, 900); };
const errs = [], checks = [];
const ok = (name, v) => { checks.push(`${v ? '✔' : '✘'} ${name}`); };
const setQuota = async (amount, note) => {
  await b.js(`document.querySelector('#usQSet').click()`); await sleep(700);
  await b.js(`(()=>{const m=document.querySelector('.modal, .dc-modal');m.querySelector('#usQAmt').value='${amount}';m.querySelector('#usQNote').value='${note}';m.querySelector('#usQSave').click();})()`);
  await sleep(1800);
};
// CEO: có quyền Sửa ai-cost + Báo cáo sử dụng trợ lý.
await b.login('uat.ceo-coo', process.env.UAT_PASSWORD);
await b.go('ai-agents?tab=usage'); await sleep(2500);
ok('CEO: tab Sử dụng & chi phí có bảng hạn mức', await b.js(`!!document.querySelector('#usQuotaCard')`));
ok('CEO: có nút Đặt hạn mức', await b.js(`!!document.querySelector('#usQSet')`));
await setQuota(500000, 'UAT AI-28.8 thử đặt');
ok('CEO: đặt hạn mức "Chưa rõ phòng ban" 500.000 đ', (await b.js(`document.querySelector('#usQuotaCard').innerText`)).includes('500.000'));
await shot('ceo-han-muc-phong-ban');
await b.js(`document.querySelector('#usQBy').click()`); await sleep(1500);
ok('CEO: chuyển Theo người dùng', (await b.js(`document.querySelector('#usQuotaCard h3').innerText`)).includes('người dùng'));
await shot('ceo-han-muc-nguoi-dung');
await b.js(`document.querySelector('#usQBy').click()`); await sleep(1500);
await setQuota(0, 'UAT AI-28.8 trả lại như cũ');
ok('CEO: bỏ hạn mức (0) → "Không giới hạn"', (await b.js(`document.querySelector('#usQuotaCard').innerText`)).includes('Không giới hạn') || !(await b.js(`document.querySelector('#usQuotaCard').innerText`)).includes('500.000'));
await b.go('ai-agents?tab=day'); await sleep(2500);
ok('CEO: tab Báo cáo ngày', await b.js(`!!document.querySelector('#udCard')`));
ok('CEO: ghi "Máy phân loại, có thể nhầm"', (await b.js(`document.querySelector('#udCard').innerText`)).includes('Máy phân loại, có thể nhầm'));
await shot('ceo-bao-cao-ngay');
await b.js(`document.querySelector('#udPrev').click()`); await sleep(2000);
ok('CEO: ‹ sang ngày trước', (await b.js('location.hash')).includes('date='));
await b.go('ai-bot-tro-ly'); await sleep(2500);
await b.js(`document.querySelector('#tlM').click()`); await sleep(500);
ok('CEO: ⋯ có "Báo cáo sử dụng ngày"', await b.js(`!!document.querySelector('.tl-more.on [data-report]')`));
await shot('ceo-tro-ly-menu');
let d = b.drain(); if (d.js.length || d.http.length) errs.push('ceo: ' + JSON.stringify(d));
// Trưởng phòng KD: không có quyền chi phí / báo cáo ngày.
await b.login('uat.sal-head', process.env.UAT_PASSWORD);
await b.go('ai-bot-tro-ly'); await sleep(2500);
await b.js(`document.querySelector('#tlM').click()`); await sleep(500);
ok('KD: ⋯ không có "Báo cáo sử dụng ngày"', await b.js(`!document.querySelector('[data-report]')`));
await b.go('ai-agents?tab=day'); await sleep(2000);
ok('KD: không mở được Báo cáo ngày', await b.js(`!document.querySelector('#udCard')`));
d = b.drain(); const http = d.http.filter(x => !/403/.test(JSON.stringify(x))); if (d.js.length || http.length) errs.push('sal-head: ' + JSON.stringify(d));
console.log(checks.join('\n'));
console.log('Ảnh:', fs.readdirSync(OUT).length, '· lỗi JS/HTTP:', errs.length ? errs.join(' | ') : 0);
await b.close?.(); process.exit(checks.some(c => c.startsWith('✘')) || errs.length ? 1 : 0);

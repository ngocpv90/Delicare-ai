// AI-29 (D-216; mockup mot-tro-ly bản 5): Trợ lý phân tích tệp – đính tệp, 3 kịch bản, thẻ kết quả, bản đánh dấu, tạo việc, cột nhạy cảm, khung nổi, quyền (1440 + 390).
// Tệp thử SINH BẰNG CODE (số bịa): AI29_SAMPLE_DIR=<thư mục> dotnet test --filter Write_sample_files_for_uat_when_asked
// UAT_PASSWORD=… node tools/uat/ai-29.mjs --files <thư mục tệp mẫu> [--out <thư mục ảnh>]
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
import path from 'path';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-23/AI-29'; fs.mkdirSync(OUT, { recursive: true });
const FILES = arg('--files'); if (!FILES) { console.error('Thiếu --files <thư mục tệp mẫu>'); process.exit(2); }
const F = n => path.join(FILES, n);
const b = await launch();
const shot = async name => { for (const wd of [1440, 390]) { await b.size(wd, wd < 600 ? 844 : 900); await sleep(800); await b.shot(`${OUT}/${name}-${wd}.png`); } await b.size(1440, 900); };
const errs = [], checks = [];
const ok = (name, v) => { checks.push(`${v ? '✔' : '✘'} ${name}`); };
const attach = async file => { await b.upload('#afIn', F(file)); return b.waitFor(`(()=>{const c=document.querySelector('.af-chip:not(.af-busy)');return !!c && c.innerText.includes(${JSON.stringify(file.replace('.xlsx', ''))});})()`, 20000); };
const run = async sc => { const n = await b.js(`document.querySelectorAll('.af-ans, .aa-ans.err').length`); await b.js(`document.querySelector('[data-afsc="${sc}"]').click()`); return b.waitFor(`document.querySelectorAll('.af-ans, .aa-ans.err').length > ${n}`, 30000); };
const last = sel => `[...document.querySelectorAll('${sel}')].pop()`;

// ---------------- CEO (có quyền Trợ lý phân tích tệp – seed D-216 b)
await b.login('uat.ceo', process.env.UAT_PASSWORD);
await b.go('ai-bot-tro-ly'); await b.waitFor(`!!document.querySelector('#tlT')`);
ok('CEO: có nút đính tệp trong hộp hỏi', await b.js(`!!document.querySelector('#afPick') && document.querySelector('#afPick').offsetWidth > 0`));
await b.size(390, 844); await b.js(`document.querySelector('#tlM').click()`); await sleep(600);
ok('Điện thoại: nút ghim trong menu ⋯ (ô nhập đủ rộng ≥ 150 px)', await b.js(`(()=>{const m=document.querySelector('[data-afpick]');return !!m && m.offsetWidth>0 && document.querySelector('#afPick').offsetWidth===0 && document.querySelector('#tlT').offsetWidth>=150;})()`));
await b.shot(`${OUT}/menu-dinh-tep-390.png`); await b.js(`document.querySelector('#tlM').click()`); await b.size(1440, 900);
ok('Tệp Excel: thẻ tệp "N sheet, M dòng"', await attach('Doanh thu T11 [MAU].xlsx') && /\d+ sheet, \d+ dòng/.test(await b.js(`document.querySelector('.af-chip').innerText`)));
ok('3 nút kịch bản đúng tên', (await b.js(`[...document.querySelectorAll('[data-afsc]')].map(x=>x.innerText).join('|')`)) === 'Kiểm lỗi trong tệp|Đối soát doanh thu|Tìm nguyên nhân lãi giảm');
ok('Dòng báo: chỉ mình bạn xem, tự xóa sau 7 ngày', (await b.js(`document.querySelector('.af-warn').innerText`)).includes('tự xóa sau 7 ngày'));
await shot('the-tep');
ok('Kiểm lỗi → thẻ kết quả', await run('loi') && await b.js(`!!${last('.af-ans')}`));
const loi = await b.js(`${last('.af-ans')}.innerText`);
ok('Kiểm lỗi: có mức Chắc chắn / Nghi vấn / Cần hỏi thêm', ['Chắc chắn', 'Nghi vấn', 'Cần hỏi thêm'].every(t => loi.includes(t)));
ok('Kiểm lỗi: chỉ đúng ô (T11!F22 tổng bỏ sót)', loi.includes('T11!F22'));
ok('Kiểm lỗi: nút Tải Excel đã đánh dấu + Tạo N việc + Phân tích thêm', /Tải Excel đã đánh dấu/.test(loi) && /Tạo \d+ việc/.test(loi) && /Phân tích thêm/.test(loi));
ok('Tin người hỏi kèm tên tệp', (await b.js(`${last('.tl-q')}.innerText`)).includes('Doanh thu T11'));
await shot('kiem-loi');
await b.js(`${last('[data-aftask]')}.click()`);
ok('Tạo việc → form Giao việc điền sẵn (chưa lưu)', await b.waitFor(`!!document.querySelector('#gvT') && document.querySelector('#gvT').value.includes('Sửa tệp')`, 8000));
await shot('tao-viec');
await b.closeModals(); await b.js(`document.querySelectorAll('.modal [data-close]').forEach(x=>x.click())`); await sleep(500);

ok('Tệp lương → hộp hỏi cột nhạy cảm', await attach('Luong [MAU].xlsx') && await b.waitFor(`[...document.querySelectorAll('.modal')].some(m=>m.innerText.includes('Cột nhạy cảm'))`, 8000));
await shot('cot-luong');
await b.js(`[...document.querySelectorAll('.modal [data-close]')].forEach(x=>x.click())`); await sleep(500);
const warnL = await b.js(`document.querySelector('.af-warn').innerText`);
ok('Từ chối → dòng báo "chưa được dùng – cho phép dùng" + che cột điện thoại', warnL.includes('cho phép dùng') && warnL.includes('che'));

ok('Tệp đối soát → Đối soát doanh thu có kết quả', await attach('Doi soat T11 [MAU].xlsx') && await run('doi-soat'));
const ds = await b.js(`${last('.af-ans, .aa-ans.err')}.innerText`);
ok('Đối soát: thẻ có nguồn "Đối soát suất ăn" hoặc báo khách chưa ghép', /Đối soát suất ăn|tên khách|chưa ghép/.test(ds));
await shot('doi-soat');
ok('Tìm nguyên nhân lãi giảm → thẻ / thông báo', await run('lai'));
const lai = await b.js(`${last('.af-ans, .aa-ans.err')}.innerText`);
ok('Lãi: nói rõ "Lãi sau nguyên liệu" (chưa trừ nhân công) hoặc báo thiếu quyền', /nguyên liệu|nhân công|Giá vốn/.test(lai));
await shot('lai-giam');

await b.js(`document.querySelector('#afDel').click()`); await sleep(600);
ok('Bỏ tệp → hết thẻ tệp', await b.js(`!document.querySelector('.af-chip')`));
let d = b.drain(); if (d.js.length || d.http.length) errs.push('ceo: ' + JSON.stringify(d));

// Khung nổi trên màn khác: cùng nút đính tệp.
await b.go('home'); await sleep(2500);
await b.js(`document.querySelector('#asFab') && document.querySelector('#asFab').click()`); await sleep(1500);
ok('Khung nổi: có nút đính tệp', await b.js(`!!document.querySelector('.tl-fl #afPick')`));
await shot('khung-noi');
d = b.drain(); if (d.js.length || d.http.length) errs.push('ceo-panel: ' + JSON.stringify(d));

// ---------------- Trưởng KD (có Trợ lý, KHÔNG có Trợ lý phân tích tệp)
await b.login('uat.sal-head', process.env.UAT_PASSWORD);
await b.go('ai-bot-tro-ly'); await b.waitFor(`!!document.querySelector('#tlT') || !!document.querySelector('.notice.warn')`);
ok('KD: không thấy nút đính tệp', await b.js(`!document.querySelector('#afPick')`));
d = b.drain(); const http = d.http.filter(x => !/403/.test(JSON.stringify(x))); if (d.js.length || http.length) errs.push('sal-head: ' + JSON.stringify(d));

console.log(checks.join('\n'));
console.log('Ảnh:', fs.readdirSync(OUT).length, '· lỗi JS/HTTP:', errs.length ? errs.join(' | ') : 0);
await b.close?.(); process.exit(checks.some(c => c.startsWith('✘')) || errs.length ? 1 : 0);

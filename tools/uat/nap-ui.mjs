// NAP-1.9 (a), AC 12: bấm thật màn Nhập dữ liệu gốc trên DB TRỐNG vừa dựng – Quản trị hệ thống tải tệp, Giám đốc vận hành duyệt, đủ 4 đợt.
// Chuẩn bị: setup-roles.mjs --yes; tệp mẫu [DEMO] = ca test Write_demo_book_when_asked (NAP1_BOOK_OUT); tệp lỗi = tệp đó với một ô Đơn giá gõ chữ "125.000".
// Chạy: UAT_PASSWORD=… node tools/uat/nap-ui.mjs <tệp đúng> <tệp lỗi> <thư mục ảnh> [http://localhost:4201]
import fs from 'node:fs';
import { launch, sleep } from './browser.mjs';
const [good, bad, shots, fe = 'http://localhost:4201'] = process.argv.slice(2), pass = process.env.UAT_PASSWORD;
if (!good || !bad || !shots || !pass) { console.error('Thiếu tham số hoặc UAT_PASSWORD'); process.exit(2); }
fs.mkdirSync(shots, { recursive: true });
const b = await launch({ fe }); let n = 0, fail = 0;
const ok = (what, pass, actual = '') => { n++; if (!pass) fail++; console.log(`${pass ? '  ✓' : '  ✗'} ${n}. ${what}${actual !== '' ? ' → ' + actual : ''}`); if (!pass) throw new Error('dừng'); };
const shot = async name => { for (const [w, h] of [[390, 844], [820, 1180], [1366, 900]]) { await b.size(w, h); const wide = await b.js('document.documentElement.scrollWidth - innerWidth'); if (wide > 1) ok(`Không tràn ngang ${name} ${w}`, false, wide + 'px'); const r = await b.send('Page.captureScreenshot', { format: 'png' }); fs.writeFileSync(`${shots}/${name}-${w}.png`, Buffer.from(r.result.data, 'base64')); } };
const has = sel => b.js(`!!document.querySelector(${JSON.stringify(sel)})`);
const batch = () => b.js(`(location.hash.match(/batch=([0-9a-f-]{36})/)||[])[1]||''`);
async function file(path, sel = '#impFile') {
  const old = await batch(), { result } = await b.send('DOM.getDocument'), q = await b.send('DOM.querySelector', { nodeId: result.root.nodeId, selector: sel });
  await b.send('DOM.setFileInputFiles', { files: [path], nodeId: q.result.nodeId });
  ok('Tải tệp ' + path.split(/[\\/]/).pop(), await b.waitFor(`(location.hash.match(/batch=([0-9a-f-]{36})/)||[])[1] && !location.hash.includes('batch=${old || '-'}') && !!document.querySelector('#impGo')`, 60000));
  await b.settle();
}
async function reasons() { for (let i = 0; i < 30; i++) { const left = await b.js(`(()=>{const x=document.querySelector('[data-why]');if(!x)return false;x.value='[DEMO] đã kiểm số này';x.dispatchEvent(new Event('input',{bubbles:true}));x.closest('.imp-why').querySelector('button').click();return true})()`); if (!left) return i; await sleep(900); await b.settle(200); } }
async function run(sel) { // nút Nạp / Duyệt → hộp xác nhận → phải đánh dấu Đã sao lưu
  await b.js(`document.querySelector('${sel}').click()`); await b.waitFor(`!!document.querySelector('#impRun')`); await b.js(`document.querySelector('#impRun').click()`); await sleep(500);
  ok('Chưa đánh dấu sao lưu thì không chạy', await has('#impRun'));
  await b.js(`document.querySelector('#impBk').click()`); await b.js(`document.querySelector('#impRun').click()`);
  ok('Nạp xong, hiện kết quả', await b.waitFor(`!!document.querySelector('#impLeft')`, 120000), (await b.text()).match(/Đợt \d[^\n]*/)?.[0] || '');
}
try {
  await b.login('uat.fin-it', pass);
  for (const wave of [1, 2]) {
    await b.go('sys-import?view=up'); await file(good);
    await b.js(`document.querySelector('[data-tab=WARN]')?.click()`); await b.settle();
    const r = await reasons(); ok(`Đợt ${wave}: xác nhận số khác thường`, true, r);
    await run('#impGo'); await shot(`dot-${wave}-ket-qua`);
  }
  await b.go('sys-import?view=up'); await file(bad);
  ok('Đợt 3 có ô sai: nút Gửi duyệt khóa', await b.js(`document.querySelector('#impGo').disabled`)); await shot('dot-3-loi');
  await file(good, '#impFile'); await b.js(`document.querySelector('[data-tab=WARN]')?.click()`); await b.settle(); await shot('dot-3-so-can-xem');
  ok('Đợt 3: xác nhận số khác thường', true, await reasons());
  for (const wave of [3, 4]) {
    if (wave === 4) { await b.login('uat.fin-it', pass); await b.go('sys-import?view=up'); await file(good); await b.js(`document.querySelector('[data-tab=WARN]')?.click()`); await b.settle(); ok('Đợt 4: xác nhận số khác thường', true, await reasons()); }
    const id = await batch(); await b.js(`document.querySelector('#impGo').click()`); await sleep(800);
    if (await b.js(`!!document.querySelector('.modal.show, .dc-modal, .modal')`)) await b.js(`[...document.querySelectorAll('.modal button, .dc-modal button')].find(x=>/^Gửi/.test(x.innerText.trim()))?.click()`);
    ok(`Đợt ${wave}: gửi duyệt`, await b.waitFor(`/[Cc]hờ (người )?duyệt|Đã gửi/.test(document.querySelector('#content').innerText)`, 90000)); await b.settle();
    await b.go('sys-import?batch=' + id); ok('Người tải tệp không có nút duyệt', !await has('#impOk'));
    await b.login('uat.coo', pass); await b.go('wf-inbox'); ok('COO thấy ở hộp Phê duyệt', await b.has('Nhập dữ liệu gốc'));
    await b.go('sys-import?batch=' + id); ok('COO có nút duyệt', await has('#impOk')); await shot(`dot-${wave}-duyet`); await run('#impOk'); await shot(`dot-${wave}-ket-qua`);
  }
  await b.go('sys-import?tab=cross'); const t = await b.text(); console.log(t.slice(0, 1500)); await shot('doi-chieu');
  ok('Không lỗi JS', b.errors.length === 0, b.errors.join(' | ')); ok('Không lỗi máy chủ', b.http.length === 0, b.http.join(' | '));
  console.log(`\nĐạt ${n - fail}/${n} bước.`);
} catch (e) { console.log('Lỗi: ' + e.message); console.log((await b.text()).slice(0, 900)); console.log(b.errors, b.http); await shot('loi').catch(() => { }); process.exitCode = 1; }
(b.close ? await b.close() : b.chrome.kill());

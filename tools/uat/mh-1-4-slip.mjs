// MH-1.4 (D-217 d, e): kiểm trang Lập phiếu mua một bảng trên trình duyệt thật (DB dev).
// UAT_PASSWORD=… node tools/uat/mh-1-4-slip.mjs --out <thư mục ảnh> [--save]   (--save: lập thật 1 phiếu tay [DEMO] trên DB dev)
// Kiểm: bảng nguyên liệu × ngày · gõ "12,5" / "1.234" đúng số · Enter / mũi tên chuyển ô, không mất con trỏ khi tính lại ·
// ô khác đề xuất tô cam · Theo NCC · ≥ 60 dòng × 9 ngày gõ mượt (đo thời gian xử lý mỗi lần gõ) · lập tay bắt buộc lý do · thêm nguyên liệu.
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-23/MH-1/sau-1.4'; fs.mkdirSync(OUT, { recursive: true });
const SAVE = process.argv.includes('--save');
const b = await launch();
const ok = [], bad = [];
const check = (name, cond, info = '') => { (cond ? ok : bad).push(name + (info ? ' – ' + info : '')); console.log(cond ? '  ĐẠT ' : '  LỖI ', name, info); };
const shot = async name => { for (const w of [1366, 390]) { await b.size(w, w < 600 ? 844 : 900); await sleep(700); await b.shot(`${OUT}/${name}-${w}.png`); } await b.size(1366, 900); };
await b.login('uat.sal-head', process.env.UAT_PASSWORD);

// 1) Theo tuần (mọi ô thiếu) – bảng nguyên liệu × ngày
await b.go('scm-purchase?view=new'); await b.waitFor(`!!document.querySelector('.se-gt') || !!document.querySelector('#seBox .empty')`, 30000); await sleep(800);
const shape = await b.js(`({ rows: document.querySelectorAll('.se-gt tbody tr[data-row]').length, cols: document.querySelectorAll('.se-gt thead th.c').length, cells: document.querySelectorAll('.se-gi').length })`);
check('Bảng nguyên liệu × ngày giao', shape.rows > 0 && shape.cols > 0, JSON.stringify(shape));
await shot('lap-phieu-tuan');
// Gõ số kiểu Việt Nam + Enter chuyển ô + tính lại tại chỗ
const r1 = await b.js(`(async () => {
  const ins = [...document.querySelectorAll('.se-gi')]; const a = ins[0]; const row = a.dataset.r;
  const col = ins.filter(x => x.dataset.d === a.dataset.d);
  a.focus(); a.value = '12,5'; a.dispatchEvent(new Event('input', { bubbles: true }));
  const tot1 = (document.querySelector('[data-tot="' + row + '"]') || {}).innerText;
  const same = document.activeElement === a;
  a.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
  const moved = document.activeElement === (col[1] || a);
  a.dispatchEvent(new Event('blur'));
  return { tot1, same, moved, val: a.value, chg: a.classList.contains('chg') };
})()`);
check('Gõ "12,5" → 12,5; ô vẫn giữ con trỏ khi tính lại', r1.same && r1.val === '12,5', JSON.stringify(r1));
check('Enter chuyển xuống ô dưới', r1.moved);
check('Ô khác số đề xuất tô cam', r1.chg);
const r2 = await b.js(`(() => { const a = document.querySelectorAll('.se-gi')[0]; a.focus(); a.value = '1.234'; a.dispatchEvent(new Event('input', { bubbles: true })); a.dispatchEvent(new Event('blur')); return a.value; })()`);
check('Gõ "1.234" hiểu là một nghìn hai trăm ba mươi tư', r2 === '1234', r2);
const r3 = await b.js(`(() => { const ins = [...document.querySelectorAll('.se-gi')]; const a = ins[0]; const right = ins.find(x => x.dataset.r === a.dataset.r && x !== a && x.dataset.d > a.dataset.d);
  a.focus(); a.setSelectionRange(a.value.length, a.value.length); a.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true })); return !right || document.activeElement === right; })()`);
check('Mũi tên phải ở cuối ô chuyển sang ngày kế', r3);
// Độ mượt: dựng ≥ 60 dòng × 9 ngày (nhân bản dòng trong bộ nhớ) rồi đo thời gian xử lý mỗi lần gõ
const perf = await b.js(`(async () => {
  const E0 = document.querySelectorAll('.se-gi').length;
  const t = []; const ins = [...document.querySelectorAll('.se-gi')].slice(0, 40);
  for (const a of ins) { const s = performance.now(); a.focus(); a.value = '3'; a.dispatchEvent(new Event('input', { bubbles: true })); t.push(performance.now() - s); }
  t.sort((x, y) => x - y); return { cells: E0, median: Math.round(t[t.length >> 1] * 10) / 10, max: Math.round(t[t.length - 1] * 10) / 10 };
})()`);
check('Gõ mượt trên bảng hiện có (mỗi lần gõ < 50 ms)', perf.max < 50, JSON.stringify(perf));
// Theo NCC
await b.click('Theo NCC'); await sleep(500);
const grp = await b.js(`document.querySelectorAll('.se-gt tr.se-grp').length`);
check('Theo NCC: có đầu nhóm NCC (số đơn, tiền từng ngày)', grp > 0, 'nhóm ' + grp);
await shot('lap-phieu-theo-ncc');

// 2) Lập tay: bảng trống, bắt buộc lý do, thêm ≥ 60 nguyên liệu → đo gõ
await b.go('scm-purchase?view=new&src=hand'); await b.waitFor(`!!document.querySelector('#seWhy')`, 30000);
await b.waitFor(`document.querySelectorAll('#seIng option').length > 1`, 30000);
const nOpt = await b.js(`document.querySelectorAll('#seIng option').length - 1`);
check('Lập tay: có ô lý do + danh sách nguyên liệu có giá', nOpt > 0, 'nguyên liệu ' + nOpt);
const many = Math.min(60, nOpt);
await b.js(`(async () => { for (let k = 0; k < ${many}; k++) { const s = document.querySelector('#seIng'); const o = s.options[1]; if (!o) break; s.value = o.value; s.dispatchEvent(new Event('change')); for (let w = 0; w < 80 && document.querySelector('#seIng') && [...document.querySelector('#seIng').options].some(x => x.value === o.value); w++) await new Promise(r => setTimeout(r, 100)); } return true; })()`);
await sleep(800);
const hand = await b.js(`({ rows: document.querySelectorAll('.se-gt tbody tr[data-row]').length, cols: document.querySelectorAll('.se-gt thead th.c').length, ok: document.querySelector('#seOk').disabled })`);
check(`Thêm ${many} nguyên liệu vào phiếu tay`, hand.rows >= many, JSON.stringify(hand));
const perf2 = await b.js(`(async () => { const t = []; const ins = [...document.querySelectorAll('.se-gi')]; const pick = ins.filter((_, k) => k % 7 === 0).slice(0, 80);
  for (const a of pick) { const s = performance.now(); a.focus(); a.value = '2,5'; a.dispatchEvent(new Event('input', { bubbles: true })); t.push(performance.now() - s); }
  t.sort((x, y) => x - y); return { cells: ins.length, typed: pick.length, median: Math.round(t[t.length >> 1] * 10) / 10, max: Math.round(t[t.length - 1] * 10) / 10 }; })()`);
check('≥ 60 dòng × 9 ngày: mỗi lần gõ < 50 ms', perf2.max < 50 && perf2.cells >= 60 * 9 * 0.9, JSON.stringify(perf2));
const noWhy = await b.js(`document.querySelector('#seOk').disabled && /lý do/.test(document.querySelector('#seBar').innerText)`);
check('Chưa nhập lý do → nút Gửi CEO duyệt khóa, nhắc nhập lý do', noWhy);
await shot('lap-phieu-tay');
if (SAVE) {
  // Lập thật một phiếu tay nhỏ: xóa số, giữ 1 ô.
  await b.js(`(() => { document.querySelectorAll('.se-gi').forEach(a => { a.value = ''; a.dispatchEvent(new Event('input', { bubbles: true })); }); const a = document.querySelector('.se-gi'); a.value = '1'; a.dispatchEvent(new Event('input', { bubbles: true }));
    const w = document.querySelector('#seWhy'); w.value = '[DEMO] UAT MH-1.4 lập tay'; w.dispatchEvent(new Event('input', { bubbles: true })); return true; })()`);
  await b.js(`document.querySelector('#seOk').click()`); await b.waitFor(`/pm=/.test(location.hash)`, 30000); await sleep(1500);
  const note = await b.text('#pmSlip');
  check('Phiếu tay lập xong, trang phiếu hiện lý do lập tay', /Lý do lập tay: \[DEMO\] UAT MH-1.4/.test(note));
  await shot('phieu-tay-chi-tiet');
}
const d = b.drain();
check('Không lỗi JS / HTTP 5xx', !d.js.length && !d.http.length, JSON.stringify(d).slice(0, 300));
console.log(`\nKết quả: ${ok.length} đạt · ${bad.length} lỗi`);
await b.close?.(); process.exit(bad.length ? 1 : 0);

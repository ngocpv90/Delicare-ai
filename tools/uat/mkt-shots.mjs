// MKT-3 / MKT-4 (D-227): chụp giao diện thật (1366 / 820 / 390) đúng vai – Đổi menu cả khách (hộp 2 bước, dải Hoàn tác, tên menu trong ô, Áp cho điểm khác)
// và Đơn hàng theo ngày › Tuần (3 tab, chi tiết ô, Hiển thị). Không ghi dữ liệu (hộp đổi menu chỉ tới bước Xem trước rồi đóng).
//   UAT_PASSWORD=… node tools/uat/mkt-shots.mjs --fe http://localhost:4270 --out D:/Duan/Delicare/MKT-anh [--week 2027-02-08]
// Ghi kèm <out>/shots.json: lỗi JS, phản hồi máy chủ ≥ 500, tràn ngang.
import fs from 'node:fs';
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const FE = arg('--fe', 'http://localhost:4270'), OUT = arg('--out', 'D:/Duan/Delicare/MKT-anh'), WEEK = arg('--week', '2027-02-08');
const CUSTOMER = arg('--customer', 'c9d9a015-2548-42ac-b84c-08df5cd899cf');
const PASS = process.env.UAT_PASSWORD; if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }

const findCus = `(()=>{const b=document.querySelector('[data-owmk="${CUSTOMER}"]');if(!b)return false;const r=b.closest('tr,.fw-card');(r||b).scrollIntoView({block:'start'});window.scrollBy(0,-90);return true})()`;
const SCENES = [
  ['01-dang-ky-tuan-ten-menu', 'uat.sal-sales', `crm-order-week?week=${WEEK}`, async b => { await b.js(findCus); }],
  ['02-doi-menu-buoc-1', 'uat.sal-sales', `crm-order-week?week=${WEEK}`, async b => {
    await b.js(findCus); await b.js(`document.querySelector('[data-owmk="${CUSTOMER}"]').click()`); await b.waitFor(`!!document.querySelector('#mkQk')`, 10000); await sleep(600);
    await b.js(`(()=>{const s=document.querySelector('#mkQk');const o=[...s.options].find(o=>o.value&&/Cá sốt cay/.test(o.text))||[...s.options].find(o=>o.value);s.value=o.value;s.dispatchEvent(new Event('change',{bubbles:true}));document.querySelector('#mkFill')&&document.querySelector('#mkFill').click()})()`); await sleep(700);
  }],
  ['03-doi-menu-xem-truoc', 'uat.sal-sales', null, async b => { await b.js(`document.querySelector('#mkNext').click()`); await b.waitFor(`!!document.querySelector('#mkGo')`, 10000); await sleep(800); }, true],
  ['04-diem-giao-ap-cho-diem-khac', 'uat.sal-sales', `crm-order-week?week=${WEEK}&loc=${arg('--loc', '6945cc9a-f29b-433c-f89b-08df63203840')}`, async b => { await b.waitFor("!!document.querySelector('#owMkPt')", 10000); await sleep(600); }],
  ['04b-ap-cho-diem-khac-hop', 'uat.sal-sales', null, async b => { await b.js("document.querySelector('#owMkPt').click()"); await b.waitFor("!!document.querySelector('#mkQk')", 10000); await sleep(800); }, true],
  ['05-tuan-bua-va-mon', 'uat.ops-kit-head', `crm-order?mode=week&week=${WEEK}&tab=bua`],
  ['06-tuan-chi-tiet-o', 'uat.ops-kit-head', null, async b => { await b.js(`(()=>{const c=[...document.querySelectorAll('[data-otc]')].find(x=>x.getBoundingClientRect().width>0);c&&c.click()})()`); await sleep(1200); }, true],
  ['07-tuan-theo-mon', 'uat.ops-kit-head', `crm-order?mode=week&week=${WEEK}&tab=mon`, async b => { await b.closeModals(); }],
  ['08-tuan-theo-khach', 'uat.sal-sales', `crm-order?mode=week&week=${WEEK}&tab=kh`],
  ['09-tuan-hien-thi', 'uat.sal-sales', `crm-order?mode=week&week=${WEEK}&tab=bua`, async b => { await b.js(`document.querySelector('#otOp')&&document.querySelector('#otOp').click()`); await sleep(600); }],
];

const res = [];
const b = await launch({ fe: FE });
try {
  fs.mkdirSync(OUT, { recursive: true });
  for (const [w, h, tag] of [[1366, 900, '1366'], [820, 1180, '820'], [390, 844, '390']]) {
    await b.size(w, h);
    let who = null;
    for (const [code, user, screen, extra, keep] of SCENES) {
      if (who !== user) { await b.login(user, PASS); who = user; }
      if (!keep) { await b.closeModals(); }
      if (screen) await b.go(screen);
      if (extra) await extra(b);
      await sleep(700);
      await b.shot(`${OUT}/${code}-${tag}.png`);
      const d = b.drain();
      const over = await b.js(`document.documentElement.scrollWidth - document.documentElement.clientWidth`);
      res.push({ code, user, screen, size: tag, js: d.js, http: d.http, overflow: over });
      console.log(`${d.js.length || d.http.length || over > 1 ? 'LỖI' : 'ĐẠT'} ${tag} ${code.padEnd(32)} ${user.padEnd(16)} tràn ngang ${over}px${d.js.length ? ' · JS: ' + d.js.join(' | ') : ''}${d.http.length ? ' · HTTP: ' + d.http.join(' | ') : ''}`);
    }
    await b.closeModals();
  }
  // Quay lại trình duyệt: tuần → ngày → Back về tuần (AC 11).
  await b.size(1366, 900); await b.login('uat.sal-sales', PASS);
  await b.go(`crm-order?mode=week&week=${WEEK}&tab=mon`);
  await b.js(`(()=>{const a=document.querySelector('[data-otday]');a&&a.click()})()`); await sleep(2500);
  const h1 = await b.js('location.hash');
  await b.js('history.back()'); await sleep(2500);
  const h2 = await b.js('location.hash');
  const back = /date=/.test(h1) && /mode=week/.test(h2) && /tab=mon/.test(h2);
  res.push({ code: 'back', h1, h2, ok: back });
  console.log(`${back ? 'ĐẠT' : 'LỖI'} tên ngày → màn ngày (${h1}) · Quay lại → ${h2}`);
} catch (e) { console.error('Lỗi chạy: ' + e.stack); process.exitCode = 2; }
finally { b.close(); }
fs.writeFileSync(`${OUT}/shots.json`, JSON.stringify(res, null, 1));
const bad = res.filter(r => (r.js && r.js.length) || (r.http && r.http.length) || r.overflow > 1 || r.ok === false);
console.log(`== MKT ảnh: ${res.length} lượt · ${bad.length} lỗi`);
if (bad.length) process.exitCode = 1;

// MKT (D-227 AC 14): tràn ngang 320 → 1920 trên các màn đã sửa (Đăng ký suất tuần, trang điểm giao, Đơn hàng theo ngày › Tuần 3 tab). Không ghi dữ liệu.
//   UAT_PASSWORD=… node tools/uat/mkt-overflow.mjs --fe http://localhost:4270 [--week 2027-02-08] [--loc <id điểm giao>]
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';
const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const FE = arg('--fe', 'http://localhost:4270'), WEEK = arg('--week', '2027-02-08'), LOC = arg('--loc', '6945cc9a-f29b-433c-f89b-08df63203840');
const routes = [`crm-order-week?week=${WEEK}`, `crm-order-week?week=${WEEK}&loc=${LOC}`, `crm-order?mode=week&week=${WEEK}&tab=bua`, `crm-order?mode=week&week=${WEEK}&tab=mon`, `crm-order?mode=week&week=${WEEK}&tab=kh`];
const b = await launch({ fe: FE });
let bad = 0, n = 0;
try {
  await b.login('uat.sal-sales', process.env.UAT_PASSWORD);
  for (const w of [320, 360, 390, 768, 820, 1024, 1180, 1366, 1440, 1920]) {
    await b.size(w, 900);
    for (const r of routes) {
      await b.go(r); await sleep(500);
      const over = await b.js('document.documentElement.scrollWidth - document.documentElement.clientWidth');
      const d = b.drain(); n++;
      if (over > 1 || d.js.length || d.http.length) { bad++; console.log(`LỖI ${w} ${r}: tràn ${over}px ${d.js.join(' | ')} ${d.http.join(' | ')}`); }
    }
  }
} finally { b.close(); }
console.log(`== tràn ngang 320–1920: ${n} lượt · ${bad} lỗi`);
if (bad) process.exitCode = 1;

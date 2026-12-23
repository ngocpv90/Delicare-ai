// MH-1 (D-217): chụp các màn của chuỗi mua hàng (1366 + 390) – dùng cho ảnh TRƯỚC (chạy trên main) và SAU (nhánh MH-1).
// UAT_PASSWORD=… node tools/uat/mh-1-shots.mjs --out <thư mục> [--week yyyy-MM-dd] [--day yyyy-MM-dd]
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-23/MH-1/truoc'; fs.mkdirSync(OUT, { recursive: true });
const PASS = process.env.UAT_PASSWORD;
const iso = d => d.toISOString().slice(0, 10);
const now = new Date(); const tomorrow = new Date(now.getTime() + 864e5);
const mon = new Date(now); mon.setDate(now.getDate() + ((8 - now.getDay()) % 7 || 7));
const WEEK = arg('--week') || iso(mon), DAY = arg('--day') || iso(tomorrow);
const b = await launch();
const shot = async name => { for (const wd of [1366, 390]) { await b.size(wd, wd < 600 ? 844 : 900); await sleep(900); await b.shot(`${OUT}/${name}-${wd}.png`); } await b.size(1366, 900); };
const errs = [];
const SCREENS = {
  'uat.sal-head': [['crm-order-week?week=' + WEEK, 'dang-ky-suat-tuan'], ['crm-order-week?week=' + WEEK + '&tab=NL', 'dang-ky-suat-tuan-nguyen-lieu'], ['crm-order?date=' + DAY, 'don-hang-ngay'], ['crm-order?date=' + DAY + '&tab=nl', 'don-hang-ngay-nguyen-lieu'],
    ['scm-purchase', 'mua-hang'], ['scm-purchase?tab=plan', 'mua-hang-ke-hoach'], ['scm-purchase?tab=send', 'mua-hang-gui-ncc'], ['scm-po', 'don-mua']],
  'uat.ceo': [['wf-inbox?type=scm-pm', 'ceo-duyet-phieu']],
  'uat.ops-wh': [['scm-today', 'kho-hom-nay'], ['scm-gr', 'kho-nhan-hang']],
};
for (const [user, list] of Object.entries(SCREENS)) {
  try { await b.login(user, PASS); } catch (e) { console.log('bỏ qua', user, e.message); continue; }
  for (const [route, name] of list) { await b.go(route); await sleep(2500); await shot(`${user.replace(/\W+/g, '-')}-${name}`); }
  const d = b.drain(); if (d.js.length || d.http.length) errs.push(user + ': ' + JSON.stringify(d).slice(0, 600));
}
console.log('Ảnh:', fs.readdirSync(OUT).length, '· lỗi JS/HTTP:', errs.length ? errs.join(' | ') : 0);
await b.close?.(); process.exit(0);

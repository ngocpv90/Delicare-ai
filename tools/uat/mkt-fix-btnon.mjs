// MKT-FIX-1.2 (D-227 p, D-226 c): dò MỌI màn trong menu – nút .btn đang chọn (.on / .active / aria-pressed="true") có nhìn ra khác nút cùng nhóm không.
// Trước khi sửa: quy tắc chung của net.css (nền trắng cho .btn thường) ghi đè → nút đang chọn trông y như nút thường ("giống" = lỗi).
//   UAT_PASSWORD=… node tools/uat/mkt-fix-btnon.mjs --fe http://localhost:4270 --api http://localhost:5133 [--user admin --pass …] [--out file.json]
// Chỉ đọc – không bấm nút ghi dữ liệu.
import fs from 'node:fs';
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const FE = arg('--fe', 'http://localhost:4270'), API = arg('--api', 'http://localhost:5133').replace(/\/+$/, '');
const USER = arg('--user', 'admin'), PASS = arg('--pass', process.env.DC_PASS || 'admin'), OUT = arg('--out', '');
const lg = await (await fetch(API + '/api/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: USER, passWord: PASS }) })).json();
const menus = [];
const walk = l => (l || []).forEach(m => { const ml = m.metaLink || m.MetaLink; if (ml && ml.startsWith('#/')) menus.push(ml.slice(2)); walk(m.listChild || m.children || m.listObjectMenu); });
walk(lg.data?.listMenu);
const extra = ['crm-order', 'crm-order?mode=week', 'crm-order-week', 'menu-week'];
const SCR = arg('--screens', ''); // tệp danh sách màn (mỗi dòng 1 screen-id) – admin không có listMenu khi đăng nhập
if (SCR) fs.readFileSync(SCR, 'utf8').replace(/^\uFEFF/, '').split(/\r?\n/).map(x => x.trim()).filter(Boolean).forEach(x => menus.push(x));
const screens = [...new Set([...extra, ...menus])];
const PROBE = `(() => {
  const isSel = b => b.matches('.on, .active, [aria-pressed="true"]');
  const pick = [...document.querySelectorAll('#content .btn')].filter(b => isSel(b) && b.offsetParent && !b.matches('.primary, .orange, .ghost, .danger, [class*="btn-"]'));
  return pick.map(b => {
    const cs = getComputedStyle(b);
    const sib = [...(b.parentElement ? b.parentElement.children : [])].find(x => x !== b && x.matches('.btn') && !isSel(x));
    const c2 = sib && getComputedStyle(sib);
    return { t: (b.innerText || '').trim().replace(/\\s+/g, ' ').slice(0, 30), cls: String(b.className), bg: cs.backgroundColor, fg: cs.color, fw: cs.fontWeight,
      same: c2 ? (c2.backgroundColor === cs.backgroundColor && c2.color === cs.color && c2.fontWeight === cs.fontWeight) : null };
  });
})()`;
const b = await launch({ fe: FE });
const rows = [];
try {
  await b.login(USER, PASS);
  for (const s of screens) {
    await b.go(s); await sleep(1300);
    const r = await b.js(PROBE).catch(() => []);
    b.drain();
    for (const x of r || []) rows.push({ screen: s, ...x });
    if ((r || []).length) console.log(s.padEnd(34), r.map(x => `«${x.t}» ${x.same === true ? 'GIỐNG nút thường' : x.same === false ? 'khác' : 'không có nút cùng nhóm'} (${x.bg})`).join(' · '));
  }
} finally { b.close(); }
const same = rows.filter(r => r.same === true);
console.log(`== ${screens.length} màn · ${rows.length} nút đang chọn · ${same.length} nút trông như nút thường`);
if (OUT) fs.writeFileSync(OUT, JSON.stringify({ screens: screens.length, rows }, null, 1));

// BOT-OFF (D-208 p): chụp TRƯỚC / SAU (1366 + 390) các màn bị gỡ phần Telegram, đúng vai dùng màn – không ghi dữ liệu.
//   UAT_PASSWORD=… node tools/uat/botoff-shots.mjs --label truoc|sau --out docs/uat-e2e/<ngày>/BOT-OFF [--fe http://localhost:4200]
// Ghi kèm <out>/<label>.json: lỗi JS, phản hồi máy chủ ≥ 500, chữ "Telegram" / "bot" còn thấy trên màn.
import fs from 'node:fs';
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const LABEL = arg('--label', 'truoc'), OUT = arg('--out', 'docs/uat-e2e/BOT-OFF'), FE = arg('--fe', 'http://localhost:4200');
const API = (process.env.UAT_API || 'http://localhost:5125').replace(/\/+$/, '') + '/api';
const PASS = process.env.UAT_PASSWORD; if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const ADMIN_PASS = process.env.DC_PASS || 'admin';
// --only-cc: chỉ chụp trang /cc (vd chụp lại ảnh "trước" bằng bản giao diện cũ chạy cổng khác: --fe http://localhost:4300).
const ONLY_CC = process.argv.includes('--only-cc');

// [mã ảnh, tài khoản, màn (screen-id) | null, thao tác thêm]
const SCENES = [
  ['tai-khoan-cua-toi', 'uat.ops-kit', 'home', async b => { await b.js(`document.querySelector('[data-role-btn]').click()`); await sleep(1500); }],
  ['viec-cua-toi-ca-nhan', 'uat.ops-kit', 'hr-my'],
  ['danh-sach-nhan-vien', 'uat.fin-hr', 'adm-employee'],
  ['nhan-vien-360', 'uat.fin-hr', 'adm-employee', async b => { await openFirstRow(b); }],
  ['nhan-vien-360-tab-tai-khoan', 'uat.fin-hr', 'adm-employee', async b => { await openFirstRow(b); await b.click(/^Tài khoản/, { sel: '#content [role=tab], #content .tab, #content [data-tab], #content .tabs button, #content .tabs a' }); }],
  ['tai-khoan', 'uat.fin-it', 'adm-user'],
  ['tai-khoan-chi-tiet', 'uat.fin-it', 'adm-user', async b => { await openFirstRow(b); }],
  ['trung-tam-agent-bot', 'admin', 'ai-agents?tab=bot'],
  ['kenh-tin-nhan', 'admin', 'int-outbound'],
  ['viec-cua-toi-ca-nhan-admin', 'admin', 'hr-my'],
  ['job-tu-dong', 'admin', 'adm-job'],
];

async function openFirstRow(b) {
  await b.js(`(()=>{const tr=[...document.querySelectorAll('#content table tbody tr')].find(r=>r.querySelector('td')&&r.getBoundingClientRect().height>0);if(!tr)return false;const a=tr.querySelector('a[href],[data-open],.link')||tr.querySelector('td:nth-child(2)')||tr;a.click();return true})()`);
  await sleep(1500); await b.settle(800);
}

async function adminToken() {
  const j = await (await fetch(API + '/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: process.env.DC_USER || 'admin', passWord: ADMIN_PASS }) })).json();
  return j.data?.token;
}

const res = [];
const b = await launch({ fe: FE });
try {
  for (const [w, h, tag] of ONLY_CC ? [] : [[1366, 900, '1366'], [390, 844, '390']]) {
    await b.size(w, h);
    let who = null;
    for (const [code, user, screen, extra] of SCENES) {
      if (who !== user) { await b.login(user, user === 'admin' ? ADMIN_PASS : PASS); who = user; }
      await b.go(screen);
      if (extra) await extra(b);
      await sleep(600);
      const file = `${OUT}/${LABEL}/${code}-${tag}.png`;
      await b.shot(file);
      const d = b.drain();
      const tg = await b.js(`(()=>{const t=document.body.innerText;return (t.match(/[^\\n]*(Telegram|qua bot|liên kết bot|Liên kết bot|Bot Trợ lý)[^\\n]*/g)||[]).map(s=>s.trim().slice(0,120)).slice(0,6)})()`);
      res.push({ code, user, screen, size: tag, js: d.js, http: d.http, telegram: tg });
      console.log(`${d.js.length || d.http.length ? 'LỖI' : 'ĐẠT'} ${tag} ${code.padEnd(28)} ${user.padEnd(12)} chữ bot/Telegram: ${tg.length}${d.js.length ? ' · JS: ' + d.js.join(' | ') : ''}${d.http.length ? ' · HTTP: ' + d.http.join(' | ') : ''}`);
      await b.closeModals();
    }
  }
  // Trang chấm công QR công khai (/cc) – chưa đăng nhập.
  const tok = await adminToken();
  const H = { Authorization: 'Bearer ' + tok };
  const pts = await (await fetch(API + '/AttendanceQr/GetList', { headers: H })).json();
  // Lấy điểm đầu tiên CÓ link (điểm đang ngừng trả 400 – trước đây lấy [0] nên chụp nhầm Trang chủ).
  let url = null;
  for (const pt of (pts.listData || pts.data?.listData || pts.data || [])) {
    const link = await (await fetch(`${API}/AttendanceQr/GetLink?id=${pt.id}&baseUrl=${encodeURIComponent(FE)}`, { headers: H })).json();
    url = typeof link.data === 'string' ? link.data : (link.data?.url || null);   // data là chuỗi – không đọc .link (String.prototype.link)
    if (url) break;
  }
  if (url) {
    for (const [w, h, tag] of [[1366, 900, '1366'], [390, 844, '390']]) {
      await b.size(w, h);
      await b.navigate(FE + '/#/dang-nhap'); await b.js('localStorage.clear(); sessionStorage.clear()');
      await b.navigate(String(url).replace(/^https?:\/\/[^/]+/, FE).replace(/\/cc\//, '/?r=' + Date.now() + '#/cc/')); await sleep(3000);   // index.html bản thật tự đổi /cc/… → /#/cc/…; dev server không đổi
      await b.shot(`${OUT}/${LABEL}/cham-cong-qr-${tag}.png`);
      console.log('  /cc: ' + String(await b.js('location.hash.slice(0, 12) + " | " + document.body.innerText.replace(/\\s+/g, " ").slice(0, 80)')));
      const d = b.drain();
      const tg = await b.js(`(document.body.innerText.match(/[^\\n]*Telegram[^\\n]*/g)||[]).slice(0,4)`);
      res.push({ code: 'cham-cong-qr', user: '(chưa đăng nhập)', screen: '/cc', size: tag, js: d.js, http: d.http, telegram: tg });
      console.log(`${d.js.length || d.http.length ? 'LỖI' : 'ĐẠT'} ${tag} cham-cong-qr (chưa đăng nhập) chữ Telegram: ${tg.length}`);
    }
  } else console.log('Không có điểm chấm công QR – bỏ ảnh /cc');
} catch (e) { console.error('Lỗi chạy: ' + e.stack); process.exitCode = 2; }
finally { b.close(); }
fs.mkdirSync(OUT, { recursive: true });
fs.writeFileSync(`${OUT}/${LABEL}${ONLY_CC ? '-cc' : ''}.json`, JSON.stringify(res, null, 1));
console.log(`== ${LABEL}: ${res.length} ảnh · ${res.filter(r => r.js.length || r.http.length).length} lỗi · ${res.filter(r => r.telegram.length).length} màn còn chữ bot / Telegram`);

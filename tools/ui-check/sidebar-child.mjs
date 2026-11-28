// Kiểm sidebar (headless Chrome, không thư viện ngoài – Node ≥ 22 có WebSocket): đăng nhập từng tài khoản → sidebar KHÔNG có mục thuộc CHILD
// (tab / bảng con – đọc thẳng từ core/app.js nên luôn khớp code) và KHÔNG có nhãn dạng mã thô (a-z-, vd "ai-agent-log").
// Tùy chọn chụp nhóm menu (mặc định "Điều hành") ở 1440 + 390.
//
//   DC_USERS="admin,uat.ceo" DC_PASS_admin=*** DC_PASS_uat_ceo=*** node tools/ui-check/sidebar-child.mjs [--fe http://localhost:4200] [--shots <thư mục>] [--group "Điều hành"]
//   (mật khẩu đọc từ biến môi trường DC_PASS_<tài khoản, dấu . và - đổi thành _>, hoặc DC_PASS chung – không nằm trên dòng lệnh)
// Thoát mã 1 nếu có lỗi.
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const FE = arg('--fe', 'http://localhost:4200'), SHOTS = arg('--shots', ''), GROUP = arg('--group', 'Điều hành');
const CHROME = process.env.CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const users = (process.env.DC_USERS || 'admin').split(',').map(s => s.trim()).filter(Boolean);
const passOf = u => process.env['DC_PASS_' + u.replace(/[.-]/g, '_')] || process.env.DC_PASS;

// CHILD lấy từ code (core/app.js) – không chép tay danh sách.
const appJs = fs.readFileSync(new URL('../../app-delicare-client/src/assets/delicare/js/core/app.js', import.meta.url), 'utf8');
const m = appJs.match(/const CHILD = new Set\(\[([\s\S]*?)\]\)/);
if (!m) { console.error('Không đọc được CHILD trong core/app.js'); process.exit(2); }
const CHILD = [...m[1].matchAll(/'([a-z0-9-]+)'/g)].map(x => x[1]);

const port = 9300 + Math.floor(Math.random() * 400);
const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'dc-sidebar-'));
const chrome = spawn(CHROME, ['--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${prof}`, '--no-first-run', '--disable-gpu', 'about:blank'], { stdio: 'ignore' });
const sleep = ms => new Promise(r => setTimeout(r, ms));
let ws, seq = 0; const pending = new Map();
async function connect() { for (let i = 0; i < 80; i++) { try { const t = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json(); const p = t.find(x => x.type === 'page'); if (p) return p.webSocketDebuggerUrl; } catch { } await sleep(250); } throw new Error('Không mở được Chrome'); }
const send = (method, params = {}) => new Promise(res => { const id = ++seq; pending.set(id, res); ws.send(JSON.stringify({ id, method, params })); });
const evalJs = async e => (await send('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true })).result?.result?.value;

const errors = [];
try {
  ws = new WebSocket(await connect()); await new Promise(r => ws.onopen = r);
  ws.onmessage = e => { const x = JSON.parse(e.data); if (x.id && pending.has(x.id)) { pending.get(x.id)(x); pending.delete(x.id); } };
  await send('Page.enable');
  for (const u of users) {
    const pass = passOf(u);
    if (!pass) { errors.push(`${u}: thiếu mật khẩu (DC_PASS_${u.replace(/[.-]/g, '_')})`); continue; }
    await send('Emulation.setDeviceMetricsOverride', { width: 1440, height: 1000, deviceScaleFactor: 1, mobile: false });
    await send('Page.navigate', { url: FE + '/' }); await sleep(4000);
    const ok = await evalJs(`localStorage.clear();fetch('/api/Authentication/Login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({userName:${JSON.stringify(u)},passWord:${JSON.stringify(pass)}})}).then(r=>r.json()).then(x=>{if(!x.data||!x.data.token)return false;localStorage.setItem('authen',JSON.stringify({...x.data,expireTime:Date.now()+x.data.expireTime*1000}));return true})`);
    if (!ok) { errors.push(`${u}: đăng nhập không được`); continue; }
    await send('Page.navigate', { url: FE + '/?r=' + Date.now() + '#/quan-tri' });
    let nav = [];
    for (let i = 0; i < 30 && !nav.length; i++) { await sleep(500); nav = await evalJs(`[...document.querySelectorAll('#navGroups a[data-nav]')].map(a=>({id:a.dataset.nav.split('?')[0],t:(a.getAttribute('title')||a.textContent||'').trim(),g:(a.closest('li.dc-group')||{dataset:{}}).dataset.g||''}))`) || []; }
    if (!nav.length) { errors.push(`${u}: sidebar trống`); continue; }
    const child = nav.filter(x => CHILD.includes(x.id)), raw = nav.filter(x => /^[a-z0-9]+(-[a-z0-9]+)+$/.test(x.t));
    child.forEach(x => errors.push(`${u}: mục CHILD "${x.id}" trên sidebar (nhóm ${x.g}, nhãn "${x.t}")`));
    raw.filter(x => !child.includes(x)).forEach(x => errors.push(`${u}: nhãn dạng mã "${x.t}" (nhóm ${x.g})`));
    const grp = nav.filter(x => x.g === GROUP).map(x => x.t);
    console.log(`${u}: ${nav.length} mục sidebar · ${child.length} CHILD · ${raw.length} nhãn mã · ${GROUP}: ${grp.join(' | ') || '(không có)'}`);
    if (SHOTS) {
      fs.mkdirSync(SHOTS, { recursive: true });
      for (const w of [1440, 390]) {
        await send('Emulation.setDeviceMetricsOverride', { width: w, height: 1000, deviceScaleFactor: 1, mobile: w <= 768 }); await sleep(1200);
        // mở nhóm cần chụp (mobile: mở thanh menu trước)
        await evalJs(`(()=>{if(${w}<=768){const h=document.querySelector('.nav-control,.hamburger');const open=document.querySelector('#main-wrapper.menu-toggle');if(h&&!open)h.click();}const g=[...document.querySelectorAll('#navGroups li.dc-group')].find(l=>l.dataset.g===${JSON.stringify(GROUP)});if(g&&!g.classList.contains('mm-active')){const a=g.querySelector(':scope>a');a&&a.click();}return 1})()`); await sleep(1500);
        const r = await send('Page.captureScreenshot', { format: 'png' });
        const f = path.join(SHOTS, `sidebar-${u.replace(/[^a-z0-9]+/gi, '-')}-${w}.png`); fs.writeFileSync(f, Buffer.from(r.result.data, 'base64')); console.log('  ảnh', f);
      }
    }
  }
} catch (e) { errors.push('Lỗi chạy: ' + e.message); }
finally { try { ws && ws.close(); } catch { } chrome.kill(); }
if (errors.length) { console.error('LỖI:\n- ' + errors.join('\n- ')); process.exit(1); }
console.log(`ĐẠT – ${users.length} tài khoản, ${CHILD.length} mục CHILD không lên sidebar, không nhãn mã thô.`);

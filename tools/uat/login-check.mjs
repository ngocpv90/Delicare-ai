// UAT-RUN-1.2: đăng nhập THẬT qua giao diện (Chrome headless, không thư viện ngoài) từng tài khoản UAT như người dùng:
//   nhân viên: /#/dang-nhap (router dùng hash) → gõ tài khoản, mật khẩu, mã xác nhận nếu máy chủ bật (UAT-PREP-1: localhost dev có thể tắt) → bấm Đăng nhập → phải vào /quan-tri, sidebar có mục, KHÔNG lỗi JS;
//   khách lẻ:  /#/tai-khoan/dang-nhap → SĐT + mật khẩu → rời trang đăng nhập, có phiên khách lẻ, KHÔNG lỗi JS.
//   UAT_PASSWORD=… node tools/uat/login-check.mjs [--fe http://localhost:4200] [--json <tệp kết quả>]
// Lỗi JS = Runtime.exceptionThrown + console.error. Thoát 1 nếu có tài khoản không đạt. Không in / không ghi mật khẩu.
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import './local-env.mjs';
import { ROLES, RETAIL } from './roles.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const FE = arg('--fe', 'http://localhost:4200'), OUT = arg('--json', '');
const PASS = process.env.UAT_PASSWORD || process.env.UAT_PASS;
if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const CHROME = process.env.CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const port = 9700 + Math.floor(Math.random() * 200);
const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'dc-login-'));
const chrome = spawn(CHROME, ['--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${prof}`, '--no-first-run', '--disable-gpu', '--window-size=1440,1000', 'about:blank'], { stdio: 'ignore' });
const sleep = ms => new Promise(r => setTimeout(r, ms));
let ws, seq = 0; const pending = new Map(); let errs = [];
async function connect() { for (let i = 0; i < 80; i++) { try { const t = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json(); const p = t.find(x => x.type === 'page'); if (p) return p.webSocketDebuggerUrl; } catch { } await sleep(250); } throw new Error('Không mở được Chrome'); }
const send = (method, params = {}) => new Promise(res => { const id = ++seq; pending.set(id, res); ws.send(JSON.stringify({ id, method, params })); });
const js = async e => (await send('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true })).result?.result?.value;
const waitFor = async (expr, ms = 20000) => { for (let t = 0; t < ms; t += 300) { if (await js(expr)) return true; await sleep(300); } return false; };
const fill = (sel, val) => js(`(()=>{const el=document.querySelector(${JSON.stringify(sel)});if(!el)return false;const set=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set;set.call(el,${JSON.stringify(val)});el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('blur',{bubbles:true}));return true})()`);

const results = [];
try {
  ws = new WebSocket(await connect()); await new Promise(r => ws.onopen = r);
  ws.onmessage = e => {
    const m = JSON.parse(e.data);
    if (m.id && pending.has(m.id)) { pending.get(m.id)(m); pending.delete(m.id); return; }
    if (m.method === 'Runtime.exceptionThrown') errs.push((m.params.exceptionDetails.exception?.description || m.params.exceptionDetails.text || '').split('\n')[0].slice(0, 200));
    if (m.method === 'Runtime.consoleAPICalled' && m.params.type === 'error') errs.push('console.error: ' + (m.params.args || []).map(a => a.value ?? a.description ?? '').join(' ').slice(0, 200));
  };
  await send('Runtime.enable'); await send('Page.enable');
  const go = async url => { await send('Page.navigate', { url }); await sleep(1500); };

  for (const r of ROLES) {
    errs = [];
    await send('Network.clearBrowserCookies').catch(() => { });
    await go(FE + '/#/dang-nhap'); await js('localStorage.clear(); sessionStorage.clear()'); await go(FE + '/?r=' + Date.now() + '#/dang-nhap'); // đổi query → tải lại cả trang (đổi hash không tải lại)
    const t0 = Date.now();
    const form = await waitFor(`!!document.querySelector('input[formControlName=userName]') && !!document.querySelector('form[data-login-options]')`, 15000);
    let ok = false, note = '', captcha = '';
    if (!form) note = 'không thấy form đăng nhập';
    else {
      captcha = await js(`document.querySelector('form[data-login-options]').dataset.loginOptions`);
      await fill('input[formControlName=userName]', r.user); await fill('input[formControlName=passWord]', PASS);
      if (captcha === 'captcha') await fill('input[formControlName=captch]', await js(`document.querySelector('#code').value`));
      await js(`document.querySelector('button[type=submit]').click()`);
      const inApp = await waitFor(`location.hash.startsWith('#/quan-tri') && document.querySelectorAll('#navGroups a[data-nav]').length > 0`, 25000);
      if (!inApp) note = 'không vào được trang chủ (' + (await js('location.hash')) + ') ' + ((await js(`(document.querySelector('.toast-message,.alert-danger,.invalid-feedback:not(:empty)')||{}).textContent||''`)) || '').trim().slice(0, 120);
      else { await sleep(2500); ok = true; }
    }
    const nav = await js(`document.querySelectorAll('#navGroups a[data-nav]').length`);
    const title = await js(`(document.querySelector('#content h1, #content .page-title')||{}).textContent||''`);
    const jsErr = [...new Set(errs)];
    const pass = ok && jsErr.length === 0;
    results.push({ user: r.user, group: r.group, pass, ms: Date.now() - t0, nav, home: (title || '').replace(/\s*\?$/, '').trim(), jsErrors: jsErr, note, captcha });
    console.log(`${pass ? 'ĐẠT' : 'LỖI'}  ${r.user.padEnd(18)} ${String(nav).padStart(3)} mục menu · trang chủ "${(title || '').replace(/\s*\?$/, '').trim()}" · ${((Date.now() - t0) / 1000).toFixed(1)}s · ${captcha === 'no-captcha' ? 'không mã xác nhận' : 'có mã xác nhận'}${jsErr.length ? ' · lỗi JS: ' + jsErr.slice(0, 2).join(' | ') : ''}${note ? ' · ' + note : ''}`);
  }

  // khách lẻ
  errs = [];
  await go(FE + '/#/tai-khoan/dang-nhap'); await js('localStorage.clear(); sessionStorage.clear()'); await go(FE + '/?r=' + Date.now() + '#/tai-khoan/dang-nhap');
  const t0 = Date.now();
  let ok = false, note = '';
  if (!await waitFor(`!!document.querySelector('input[formControlName=phone]')`, 15000)) note = 'không thấy form khách lẻ';
  else {
    await fill('input[formControlName=phone]', RETAIL.phone); await fill('input[formControlName=password]', PASS);
    await js(`(document.querySelector('input[formControlName=password]').closest('form').querySelector('button[type=submit]')).click()`);
    ok = await waitFor(`!!localStorage.getItem('dc_retail_session') && !location.hash.includes('dang-nhap')`, 20000);
    if (!ok) note = 'không đăng nhập được (' + (await js('location.hash')) + ')'; else await sleep(2000);
  }
  const jsErr = [...new Set(errs)], pass = ok && jsErr.length === 0;
  results.push({ user: RETAIL.user, group: 'Khách lẻ', pass, ms: Date.now() - t0, nav: null, home: await js('location.hash'), jsErrors: jsErr, note });
  console.log(`${pass ? 'ĐẠT' : 'LỖI'}  ${RETAIL.user.padEnd(18)} cổng khách lẻ (SĐT ${RETAIL.phone}) → ${await js('location.hash')}${jsErr.length ? ' · lỗi JS: ' + jsErr.slice(0, 2).join(' | ') : ''}${note ? ' · ' + note : ''}`);
} catch (e) { console.error('Lỗi chạy: ' + e.message); process.exitCode = 2; }
finally { try { ws && ws.close(); } catch { } chrome.kill(); }
const okN = results.filter(r => r.pass).length;
console.log(`== login-check: ${okN}/${results.length} đạt`);
if (OUT) fs.writeFileSync(OUT, JSON.stringify(results, null, 1));
if (okN !== results.length) process.exitCode = 1;

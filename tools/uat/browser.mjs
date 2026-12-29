// UAT-BROWSER-1: trình điều khiển Chrome headless dùng chung (CDP, không thư viện ngoài) cho kịch bản "đóng vai người dùng".
// Đăng nhập thật qua form, bấm theo chữ hiển thị, bắt lỗi JS (exception + console.error), phản hồi máy chủ ≥ 500, chụp ảnh.
// Không in / không ghi mật khẩu.
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const sleep = ms => new Promise(r => setTimeout(r, ms));
export { sleep };

export async function launch({ fe = process.env.UAT_FE || 'http://localhost:4200', width = 1366, height = 900 } = {}) {
  const CHROME = process.env.CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
  const port = 9300 + Math.floor(Math.random() * 300);
  // Quét hồ sơ cũ (> 30 phút) còn sót do script bị dừng giữa chừng.
  try { for (const n of fs.readdirSync(os.tmpdir())) if (n.startsWith('dc-uatb-')) { const p = path.join(os.tmpdir(), n); try { if (Date.now() - fs.statSync(p).mtimeMs > 1800000) fs.rmSync(p, { recursive: true, force: true }); } catch { } } } catch { }
  const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'dc-uatb-'));
  const chrome = spawn(CHROME, ['--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${prof}`, '--no-first-run', '--disable-gpu', `--window-size=${width},${height}`, 'about:blank'], { stdio: 'ignore' });
  let wsUrl;
  for (let i = 0; i < 80 && !wsUrl; i++) { try { const t = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json(); wsUrl = t.find(x => x.type === 'page')?.webSocketDebuggerUrl; } catch { } if (!wsUrl) await sleep(250); }
  if (!wsUrl) { chrome.kill(); throw new Error('Không mở được Chrome'); }
  const ws = new WebSocket(wsUrl); await new Promise(r => ws.onopen = r);
  let seq = 0; const pending = new Map();
  const b = { fe, errors: [], http: [], ws, chrome };
  const reqUrl = new Map();
  ws.onmessage = e => {
    const m = JSON.parse(e.data);
    if (m.id && pending.has(m.id)) { pending.get(m.id)(m); pending.delete(m.id); return; }
    if (m.method === 'Runtime.exceptionThrown') b.errors.push((m.params.exceptionDetails.exception?.description || m.params.exceptionDetails.text || '').split('\n')[0].slice(0, 220));
    if (m.method === 'Runtime.consoleAPICalled' && m.params.type === 'error') b.errors.push('console.error: ' + (m.params.args || []).map(a => a.value ?? a.description ?? '').join(' ').slice(0, 220));
    if (m.method === 'Network.responseReceived') { const r = m.params.response; if (r.status >= 500 && /\/api\//.test(r.url)) b.http.push(r.status + ' ' + r.url.replace(/^https?:\/\/[^/]+/, '').slice(0, 160)); }
  };
  b.send = (method, params = {}) => new Promise(res => { const id = ++seq; pending.set(id, res); ws.send(JSON.stringify({ id, method, params })); });
  await b.send('Runtime.enable'); await b.send('Page.enable'); await b.send('Network.enable'); await b.send('DOM.enable');
  b.size = async (w, h) => { await b.send('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 1, mobile: w < 600 }); await sleep(600); };
  await b.size(width, height);
  b.js = async expr => { const r = await b.send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true }); if (r.result?.exceptionDetails) throw new Error('JS: ' + (r.result.exceptionDetails.exception?.description || r.result.exceptionDetails.text).split('\n')[0]); return r.result?.result?.value; };
  b.waitFor = async (expr, ms = 15000) => { for (let t = 0; t < ms; t += 250) { try { if (await b.js(expr)) return true; } catch { } await sleep(250); } return false; };
  b.navigate = async url => { await b.send('Page.navigate', { url }); await sleep(1200); };
  /** Chờ màn hết "Đang tải" và lặng mạng ~ 0,8 s. */
  b.settle = async (ms = 900) => {
    await b.waitFor(`!document.querySelector('#content .loading, #content .spinner-border, #content [data-loading]')`, 12000);
    await sleep(ms);
  };
  b.login = async (user, pass) => {
    await b.send('Network.clearBrowserCookies').catch(() => { });
    await b.navigate(fe + '/#/dang-nhap'); await b.js('localStorage.clear(); sessionStorage.clear()'); await b.navigate(fe + '/?r=' + Date.now() + '#/dang-nhap');
    if (!await b.waitFor(`!!document.querySelector('input[formControlName=userName]') && !!document.querySelector('form[data-login-options]')`, 20000)) throw new Error('Không thấy form đăng nhập');
    const fill = (sel, val) => b.js(`(()=>{const el=document.querySelector(${JSON.stringify(sel)});const set=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set;set.call(el,${JSON.stringify(val)});el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('blur',{bubbles:true}));return true})()`);
    await fill('input[formControlName=userName]', user); await fill('input[formControlName=passWord]', pass);
    if (await b.js(`document.querySelector('form[data-login-options]').dataset.loginOptions`) === 'captcha') await fill('input[formControlName=captch]', await b.js(`document.querySelector('#code').value`));
    await b.js(`document.querySelector('button[type=submit]').click()`);
    if (!await b.waitFor(`location.hash.startsWith('#/quan-tri') && document.querySelectorAll('#navGroups a[data-nav]').length > 0`, 25000)) throw new Error('Đăng nhập ' + user + ' không vào được trang chủ');
    await b.settle(1500);
    b.errors.length = 0; b.http.length = 0;
  };
  /** Đi tới màn (screen-id, có thể kèm ?query) trong engine. */
  b.go = async screen => {
    await b.js(`location.hash = '#/quan-tri/' + ${JSON.stringify(screen)}`);
    await sleep(500);
    await b.waitFor(`!!document.querySelector('#content') && document.querySelector('#content').innerText.trim().length > 20`, 15000);
    await b.settle();
  };
  /** Bấm phần tử nhìn thấy có chữ khớp (chuỗi = chứa, RegExp = khớp) trong phạm vi (mặc định trang, ưu tiên modal đang mở). */
  b.click = async (text, { scope = '', sel = 'button, a, [role=tab], [data-tab], .tab, label, .chip, [data-act], [data-nav]', wait = 700, nth = 0 } = {}) => {
    const re = text instanceof RegExp ? `new RegExp(${JSON.stringify(text.source)}, ${JSON.stringify(text.flags)})` : null;
    const ok = await b.js(`(()=>{
      const vis = el => { const r = el.getBoundingClientRect(); const s = getComputedStyle(el); return r.width > 0 && r.height > 0 && s.visibility !== 'hidden' && s.display !== 'none'; };
      const modals = [...document.querySelectorAll('.modal.show .modal-content, .drawer.show, .dc-modal')].filter(vis);
      const root = ${JSON.stringify(scope)} ? document.querySelector(${JSON.stringify(scope)}) : (modals.length ? modals[modals.length - 1] : document);
      if (!root) return false;
      const t = ${JSON.stringify(typeof text === 'string' ? text : '')}; const re = ${re || 'null'};
      const norm = s => (s || '').replace(/\\s+/g, ' ').trim();
      const els = [...root.querySelectorAll(${JSON.stringify(sel)})].filter(vis).filter(el => { const x = norm(el.innerText || el.value || el.title || el.getAttribute('aria-label')); return re ? re.test(x) : x === t || x.startsWith(t) || (t.length > 3 && x.includes(t)); });
      // ưu tiên khớp đúng
      els.sort((a, b) => (norm(a.innerText) === t ? 0 : 1) - (norm(b.innerText) === t ? 0 : 1));
      const el = els[${nth}]; if (!el) return false; el.scrollIntoView({ block: 'center' }); el.click(); return true; })()`);
    if (!ok) throw new Error('Không thấy nút / mục "' + text + '"');
    await sleep(wait); await b.settle(400);
  };
  b.has = async text => b.js(`document.body.innerText.includes(${JSON.stringify(text)})`);
  b.text = async (sel = '#content') => b.js(`(document.querySelector(${JSON.stringify(sel)})||{}).innerText||''`);
  b.modalOpen = async () => b.js(`!![...document.querySelectorAll('.modal.show .modal-content')].length`);
  b.closeModals = async () => { await b.js(`document.querySelectorAll('.modal.show [data-close]').forEach(x => x.click())`); await sleep(400); };
  /** Gõ vào ô (selector) – kích hoạt input / change như người gõ. */
  b.type = async (sel, val) => {
    const ok = await b.js(`(()=>{const m=[...document.querySelectorAll('.modal.show .modal-content')].pop();const el=(m&&m.querySelector(${JSON.stringify(sel)}))||document.querySelector(${JSON.stringify(sel)});if(!el)return false;
      const proto = el.tagName==='TEXTAREA'?HTMLTextAreaElement.prototype:el.tagName==='SELECT'?HTMLSelectElement.prototype:HTMLInputElement.prototype;
      Object.getOwnPropertyDescriptor(proto,'value').set.call(el,${JSON.stringify(String(val))});
      el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}));el.dispatchEvent(new Event('blur',{bubbles:true}));return true})()`);
    if (!ok) throw new Error('Không thấy ô ' + sel);
    await sleep(250);
  };
  b.toast = async () => b.js(`[...document.querySelectorAll('.toast, .toast-message, .dc-toast, #toasts > *')].map(x=>x.innerText.trim()).filter(Boolean).slice(-2).join(' | ')`);
  b.upload = async (sel, file) => {
    const { root } = (await b.send('DOM.getDocument', { depth: -1, pierce: true })).result;
    const { nodeId } = (await b.send('DOM.querySelector', { nodeId: root.nodeId, selector: sel })).result;
    if (!nodeId) throw new Error('Không thấy ô chọn tệp ' + sel);
    await b.send('DOM.setFileInputFiles', { nodeId, files: [path.resolve(file)] });
    await sleep(600);
  };
  b.shot = async (file, full = false) => {
    fs.mkdirSync(path.dirname(file), { recursive: true });
    const r = await b.send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: full });
    fs.writeFileSync(file, Buffer.from(r.result.data, 'base64'));
  };
  /** Lấy lỗi phát sinh từ lần gọi trước và xóa bộ đệm. */
  b.drain = () => { const e = [...new Set(b.errors)], h = [...new Set(b.http)]; b.errors.length = 0; b.http.length = 0; return { js: e, http: h }; };
  /** Chữ kỹ thuật / tiếng Anh lộ ra giao diện (rút gọn luật UI-6.10). */
  b.techText = async () => b.js(`(()=>{const t=(document.querySelector('#content')||document.body).innerText;
    const bad=t.match(/\\b(undefined|null|NaN|true|false|Invalid Date|\\[object Object\\]|Active|Inactive|Pending|Draft|Approved|Rejected|Cancelled|Submitted|Confirmed|Completed|In ?Progress|Error|Exception)\\b/g)||[];
    return [...new Set(bad)].slice(0,8)})()`);
  // Dọn hồ sơ Chrome tạm (dc-uatb-*) cả khi script lỗi giữa chừng – trước đây để lại hàng nghìn thư mục làm đầy ổ C.
  const rmProf = () => { try { fs.rmSync(prof, { recursive: true, force: true, maxRetries: 10, retryDelay: 200 }); } catch { } };
  chrome.once('exit', rmProf);
  const cleanup = () => { try { chrome.kill(); } catch { } };
  process.once('exit', cleanup);
  b.close = () => { try { ws.close(); } catch { } cleanup(); };
  return b;
}

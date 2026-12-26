// NET-1.0 (D-219): đo giao diện "nét" – tương phản chữ / nền, so cỡ khi bật / tắt lớp `net`, nút cùng hàng lệch chiều cao.
// Chrome headless qua CDP (không thư viện ngoài, như responsive-audit.mjs). Mật khẩu uat.* đọc từ UAT_PASSWORD hoặc
// tools/uat/uat.local.env; tài khoản quản trị (--admin) dùng DC_USER / DC_PASS. Không in mật khẩu.
//
//   node tools/ui-check/net-audit.mjs --admin                      # mọi màn trong menu quản trị, 3 cỡ 390 / 820 / 1366
//   node tools/ui-check/net-audit.mjs --user uat.sal-sales --screen crm-customer
//   tùy chọn: --fe http://localhost:4200 · --sizes 390,820,1366 · --out docs/claude/NET_AUDIT.md · --json <tệp>
//             --shots <thư mục> (lưu ảnh mọi lượt, tên <màn>-<cỡ>.png) · --routes "<màn>?<tham số>,…" (thêm trang con)
//             --detail (thêm biến thể: bấm dòng đầu tiên → trang / ngăn chi tiết + từng tab của trang chi tiết) · --tabs (từng tab trong màn)
//             --dialog (mở hộp thoại Thêm rồi đóng – KHÔNG lưu) · --catalog (màn lấy từ catalog.js menuGroups + mọi APP.register, mở thẳng
//             theo đường dẫn – kể cả màn chưa bật trong menu của tài khoản) · --login (đăng nhập, không có quyền, 404) · --max <số màn>
//             --net on|off (trạng thái lớp `net` khi đo tương phản và chụp ảnh; mặc định giữ như ứng dụng đang bật)
//
// Mỗi lượt (màn × cỡ):
//  ① Tương phản: mọi nút chữ đang hiện trong #content, thanh trên, menu trái, hộp thoại, ngăn kéo, thông báo, trang đăng nhập –
//    tỷ lệ chữ / nền thật (trộn nền nửa trong suốt và độ mờ của cha) < 4,5:1 → liệt kê màn, bộ chọn, mã màu. Chữ gợi ý trong ô nhập
//    (::placeholder) cũng đo. Chữ trong ô bảng / hồ sơ ghi «(dữ liệu)» – báo cáo không chép dữ liệu thật (D-219, NET-1 luật cứng).
//    Bỏ qua: nút / ô đang mờ (disabled), chữ trong canvas, chữ ẩn cho trình đọc màn hình, nền là ảnh.
//  ② So cỡ (D-219 c): chụp cỡ chữ của mọi phần tử có chữ + chiều cao, lề trong, bo góc của nút / ô nhập khi TẮT rồi BẬT lớp `net`
//    trên cùng trang → liệt kê mọi chỗ đổi. Kỳ vọng 0 (trừ nút lệch được trả về cỡ chuẩn – ghi trong báo cáo).
//  ③ Nút cùng hàng lệch: các nút / ô cùng một cha, cùng hàng (chồng nhau theo chiều dọc) mà chiều cao khác nhau > 2 px.
//  ④ Đếm chữ < 12 px (chỉ để theo dõi – D-219 c giữ cỡ cũ).
// Thoát mã 1 nếu còn chỗ tương phản < 4,5:1, đổi cỡ hoặc nút lệch.
import '../uat/local-env.mjs';
import { ROLES } from '../uat/roles.mjs';
import { spawn, execSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const REPO = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const argv = process.argv.slice(2);
const arg = (k, d) => { const i = argv.indexOf(k); return i >= 0 && argv[i + 1] && !argv[i + 1].startsWith('--') ? argv[i + 1] : d; };
const flag = k => argv.includes(k);
const FE = arg('--fe', 'http://localhost:4200').replace(/\/+$/, '');
const OUT = path.resolve(REPO, arg('--out', 'docs/claude/NET_AUDIT.md'));
const JSON_OUT = arg('--json', '');
const SHOTS = arg('--shots', '') ? path.resolve(REPO, arg('--shots')) : '';
const MAX = +arg('--max', '0') || Infinity;
const NET_MODE = arg('--net', '');
// --part i/n: chia danh sách màn cho n tiến trình chạy song song (màn thứ k thuộc phần k mod n); trang ngoài khung chỉ ở phần 0
const [PART, PARTS] = arg('--part', '0/1').split('/').map(Number); // '' = như ứng dụng, 'on' / 'off' = ép
const SIZES_ALL = { 320: { w: 320, h: 640, touch: true }, 390: { w: 390, h: 844, touch: true }, 768: { w: 768, h: 1024, touch: true }, 820: { w: 820, h: 1180, touch: true }, 1024: { w: 1024, h: 768, touch: true }, 1200: { w: 1200, h: 800, touch: false }, 1366: { w: 1366, h: 768, touch: false }, 1440: { w: 1440, h: 900, touch: false }, 1920: { w: 1920, h: 1080, touch: false }, 2560: { w: 2560, h: 1440, touch: false } };
// NET-FIX-2.0 (D-226 f): --dpr 1,1.5 → mỗi cỡ chạy ở từng tỷ lệ điểm ảnh (màn 2K / 4K có phóng to); nhãn cỡ "2560@1.5"
const DPRS = arg('--dpr', '1').split(',').map(Number).filter(x => x > 0);
const SIZES = arg('--sizes', '390,820,1366').split(',').map(s => SIZES_ALL[s.trim()]).filter(Boolean).flatMap(s => DPRS.map(d => ({ ...s, dpr: d, tag: s.w + (d !== 1 ? '@' + d : '') })));
const ONLY = arg('--screen', '') ? arg('--screen').split(',').map(s => s.trim()) : null;
const EXTRA = arg('--routes', '') ? arg('--routes').split(',').map(s => s.trim()).filter(Boolean) : [];
const AS_ADMIN = flag('--admin');
const PASS = AS_ADMIN ? process.env.DC_PASS : process.env.UAT_PASSWORD;
if (!PASS) { console.error(AS_ADMIN ? 'Thiếu DC_PASS (mật khẩu quản trị)' : 'Thiếu UAT_PASSWORD (hoặc tools/uat/uat.local.env)'); process.exit(2); }
const USERS = AS_ADMIN ? [{ user: process.env.DC_USER || 'admin' }]
  : (arg('--user', '') ? arg('--user').split(',').map(s => ({ user: s.trim() })) : ROLES.map(r => ({ user: r.user })));

// ---------------- Chrome + CDP ----------------
const CHROME = process.env.CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const port = 9300 + Math.floor(Math.random() * 600);
const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'dc-net-'));
const chrome = spawn(CHROME, ['--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${prof}`, '--no-first-run', '--disable-gpu', '--hide-scrollbars', 'about:blank'], { stdio: 'ignore' });
const sleep = ms => new Promise(r => setTimeout(r, ms));
let ws, seq = 0; const pending = new Map(); const jsErr = [];
const send = (method, params = {}) => new Promise(res => { const id = ++seq; pending.set(id, res); ws.send(JSON.stringify({ id, method, params })); });
const js = async (e, timeout = 20000) => {
  const r = await Promise.race([send('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true }), sleep(timeout).then(() => ({ timeout: true }))]);
  return r.timeout ? undefined : r.result?.result?.value;
};
async function connect() { for (let i = 0; i < 80; i++) { try { const t = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json(); const p = t.find(x => x.type === 'page'); if (p) return p.webSocketDebuggerUrl; } catch { } await sleep(250); } throw new Error('Không mở được Chrome'); }
async function openWs(url) {
  const w = new WebSocket(url); await new Promise(r => w.onopen = r);
  w.onmessage = e => { const x = JSON.parse(e.data); if (x.id && pending.has(x.id)) { pending.get(x.id)(x); pending.delete(x.id); } else if (x.method === 'Runtime.exceptionThrown') jsErr.push(((x.params.exceptionDetails.exception || {}).description || x.params.exceptionDetails.text || '').split('\n')[0].slice(0, 140)); };
  return w;
}
// Như RESP-1.6: Chrome giữ (pointer:coarse) cho tab đã từng bật cảm ứng → máy tính ở 1 tab, cảm ứng ở tab khác.
const PAGES = {}; let cur = null;
async function usePage(touch) {
  const k = touch ? 't' : 'd'; if (cur === k) return;
  if (!PAGES[k]) {
    const url = k === 'd' ? await connect() : (await (await fetch(`http://127.0.0.1:${port}/json/new?about:blank`, { method: 'PUT' })).json()).webSocketDebuggerUrl;
    ws = PAGES[k] = await openWs(url); await send('Page.enable'); await send('Runtime.enable');
  } else ws = PAGES[k];
  cur = k; await send('Page.bringToFront');
}
async function setSize(s) {
  await usePage(s.touch);
  await send('Emulation.setDeviceMetricsOverride', { width: s.w, height: s.h, deviceScaleFactor: s.dpr || 1, mobile: s.touch, screenWidth: s.w, screenHeight: s.h });
  await send('Emulation.setTouchEmulationEnabled', { enabled: s.touch, maxTouchPoints: s.touch ? 5 : 0 });
}
async function settle(max = 9000) {
  const t0 = Date.now(); let last = '';
  while (Date.now() - t0 < max) {
    await sleep(350);
    const sig = await js(`(()=>{const c=document.getElementById('content')||document.querySelector('.authincation');if(!c)return'';const t=c.innerText||'';if(/Đang tải|đang tải…/.test(t.slice(0,400))||document.querySelector('.spinner-border,.loading-row,.dc-loading'))return'';return c.children.length+':'+t.length})()`, 4000);
    if (sig && sig === last) return true; last = sig || '';
  }
  return false;
}
const loginJs = (u, p) => `(localStorage.clear(),sessionStorage.clear(),fetch('/api/Authentication/Login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({userName:${JSON.stringify(u)},passWord:${JSON.stringify(p)}})}).then(r=>r.json()).then(x=>{if(!x.data||!x.data.token)return false;localStorage.setItem('authen',JSON.stringify({...x.data,expireTime:Date.now()+x.data.expireTime*1000}));return true}).catch(()=>false))`;

// ---------------- Đo trong trang ----------------
// Hàm chung đặt lên window (1 lần mỗi trang): __netSnap() chụp cỡ, __netContrast() đo tương phản, __netRows() nút lệch.
const LIB = `(()=>{ if (window.__netLib) return true; window.__netLib = 1;
  const ROOTS = '#content, .header, .deznav, .dc-nav, .nav-header, .modal.overlay, .drawer-wrap, .toasts, #toasts, .authincation, .dc-bottom-nav, .mnav';
  const vis = e => { const r = e.getBoundingClientRect(); if (r.width < 1 || r.height < 1) return false; const s = getComputedStyle(e); return s.visibility !== 'hidden' && s.display !== 'none'; };
  const parse = c => { const m = (c || '').match(/rgba?\\(([^)]+)\\)/); if (!m) return null; const p = m[1].split(/[ ,\\/]+/).filter(Boolean).map(Number); return { r: p[0], g: p[1], b: p[2], a: p.length > 3 ? p[3] : 1 }; };
  const hex = c => '#' + [c.r, c.g, c.b].map(v => Math.round(v).toString(16).padStart(2, '0')).join('').toUpperCase();
  const over = (top, bot) => { const a = top.a + bot.a * (1 - top.a); if (!a) return { r: 255, g: 255, b: 255, a: 0 }; return { r: (top.r * top.a + bot.r * bot.a * (1 - top.a)) / a, g: (top.g * top.a + bot.g * bot.a * (1 - top.a)) / a, b: (top.b * top.a + bot.b * bot.a * (1 - top.a)) / a, a }; };
  const lum = c => { const f = v => { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); }; return 0.2126 * f(c.r) + 0.7152 * f(c.g) + 0.0722 * f(c.b); };
  const ratio = (a, b) => { const x = lum(a), y = lum(b); return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05); };
  // nền thật: trộn các lớp nền từ phần tử lên tới lớp đặc đầu tiên; gradient lấy màu đầu; ảnh → không đo
  const bgOf = el => { const layers = []; for (let p = el; p; p = p.parentElement) { const s = getComputedStyle(p); if (s.backgroundImage && s.backgroundImage !== 'none') { const g = s.backgroundImage.match(/rgba?\\([^)]+\\)/); if (!g) return null; const c = parse(g[0]); layers.push(c); if (c.a >= 1) break; } const c = parse(s.backgroundColor); if (c && c.a > 0) { layers.push(c); if (c.a >= 1) break; } }
    let bg = { r: 255, g: 255, b: 255, a: 1 }; for (let i = layers.length - 1; i >= 0; i--) bg = over(layers[i], bg); return bg; };
  const opa = el => { let o = 1; for (let p = el; p; p = p.parentElement) o *= +getComputedStyle(p).opacity; return o; };
  const sel = e => { const out = []; for (let p = e; p && p !== document.body && out.length < 4; p = p.parentElement) { let s = p.tagName.toLowerCase(); const c = typeof p.className === 'string' ? p.className.trim().split(/\\s+/).filter(x => x && !/^(ng-|active$|show$|open$)/.test(x)).slice(0, 2) : []; if (p.id) s += '#' + p.id; else if (c.length) s += '.' + c.join('.'); out.unshift(s); if (p.id) break; } return out.join(' > '); };
  const off = e => e.closest(':disabled, .disabled, [disabled], [aria-disabled="true"], .sr-only, .visually-hidden, canvas, svg, script, style, noscript, [aria-hidden="true"]');
  const roots = () => { const r = [...document.querySelectorAll(ROOTS)].filter(vis); return r.some(e => e.matches('#content, .authincation')) ? r : [document.body]; }; // trang ngoài khung (QR chấm công, không có quyền…) → cả trang
  const topLayer = () => [...document.querySelectorAll('.modal.overlay, .drawer-wrap')].filter(vis).pop();
  window.__netContrast = () => { const tl = topLayer(); const res = [], seen = new Set(); let small = 0, n = 0;
    const check = (el, fgCss, text, kind) => { const fg0 = parse(fgCss); if (!fg0 || fg0.a === 0) return; const bg = bgOf(el); if (!bg) return; const o = opa(el); const fg = over({ ...fg0, a: fg0.a * o }, bg); const r = ratio(fg, bg); n++;
      // D-226 g – ngoại lệ DUY NHẤT: chữ trắng trên nút chính đặc (nền chuyển) được từ 3,0:1
      const pb = el.closest('.btn.primary, .btn-primary'); const priOk = pb && /gradient/.test(getComputedStyle(pb).backgroundImage) && fg.r > 245 && fg.g > 245 && fg.b > 245 && r >= 3;
      if (r < 4.5 && !priOk) { const k = sel(el) + '|' + hex(fg) + '|' + hex(bg); if (seen.has(k)) return; seen.add(k); res.push({ sel: sel(el), text: el.closest('td, .ip-r, .ip-row, .dc-it, [data-raw]') ? '(dữ liệu)' : text.slice(0, 40), fg: hex(fg), bg: hex(bg), ratio: Math.round(r * 100) / 100, size: getComputedStyle(el).fontSize, kind }); } };
    for (const root of roots()) { if (tl && !tl.contains(root) && root !== tl && !root.matches('.toasts, #toasts')) continue;
      const tw = document.createTreeWalker(root, NodeFilter.SHOW_TEXT); const done = new Set();
      for (let t = tw.nextNode(); t; t = tw.nextNode()) { const txt = t.textContent.trim(); if (!txt) continue; const el = t.parentElement; if (!el || done.has(el)) continue; done.add(el); if (off(el) || !vis(el) || opa(el) < 0.05) continue;
        if (parseFloat(getComputedStyle(el).fontSize) < 12) small++; check(el, getComputedStyle(el).color, txt, 'chữ'); }
      for (const i of root.querySelectorAll('input[placeholder], textarea[placeholder]')) { if (i.value || i.disabled || !vis(i)) continue; check(i, getComputedStyle(i, '::placeholder').color, '(gợi ý) ' + i.placeholder, 'gợi ý'); } }
    return { low: res, small, checked: n }; };
  const CTL = 'button, .btn, a.btn, label.btn, input:not([type=hidden]):not([type=checkbox]):not([type=radio]), select, textarea, .input, .select, .tab, [role=tab]';
  // chụp cỡ theo vị trí trong cây (không đổi khi bật / tắt lớp)
  window.__netSnap = () => { const out = {}; const all = [...document.querySelectorAll('body *')];
    all.forEach((e, i) => { if (!vis(e)) return; const s = getComputedStyle(e); const hasText = [...e.childNodes].some(n => n.nodeType === 3 && n.textContent.trim()); const ctl = e.matches(CTL);
      if (!hasText && !ctl) return; const r = e.getBoundingClientRect();
      out[i] = { sel: sel(e), fs: s.fontSize, ...(ctl ? { h: Math.round(r.height), pad: s.paddingTop + ' ' + s.paddingRight + ' ' + s.paddingBottom + ' ' + s.paddingLeft, rad: s.borderTopLeftRadius } : {}) }; });
    return out; };
  // NET-FIX-2 AC2: nút xanh đặc (nền chuyển của nút chính) ở vùng đầu màn / chân hộp thoại, ngăn kéo – mỗi vùng tối đa 1
  window.__netSolid = () => { const solid = b => vis(b) && /gradient/.test(getComputedStyle(b).backgroundImage) && !off(b);
    const out = []; const zones = [...document.querySelectorAll('#content .page-heading, #content .dc-head, .modal.overlay .modal-footer, .drawer-wrap .drawer-foot')].filter(vis);
    for (const z of zones) { const n = [...z.querySelectorAll('.btn.primary, .btn-primary')].filter(solid); if (n.length > 1) out.push(sel(z) + ': ' + n.length + ' nút đặc (' + n.map(b => (b.innerText || '').trim().slice(0, 18)).join(' · ') + ')'); }
    // D-226 a/b: nút lặp trong thân trang (dòng danh sách, thẻ) phải nền nhạt – > 1 nút xanh đặc ngoài các vùng trên = lặp
    const body = [...document.querySelectorAll('#content .btn.primary, #content .btn-primary')].filter(b => solid(b) && !b.closest('.page-heading, .dc-head, .modal, .drawer-wrap'));
    if (body.length > 1) out.push('thân trang: ' + body.length + ' nút đặc (' + body.slice(0, 4).map(b => sel(b).split(' > ').slice(-2).join(' > ') + ' «' + (b.innerText || '').trim().slice(0, 14) + '»').join(' · ') + ')');
    return out; };
  window.__netRows = () => { const tl = topLayer(); const res = [], seen = new Set();
    const ctl = [...document.querySelectorAll('#content .btn, #content button, #content select, #content input.input, #content .input, .modal.overlay .btn, .modal.overlay button, .drawer-wrap .btn')].filter(e => vis(e) && (!tl || tl.contains(e)) && !e.closest('table, .tabs, [class*="-tabs"], .pages, .dp-nav'));
    const by = new Map(); for (const e of ctl.filter(x => !x.classList.contains('chip'))) { /* nhãn bấm .chip có cỡ riêng (D-219 c giữ) – không so với nút / ô nhập */ const p = e.parentElement; if (!by.has(p)) by.set(p, []); by.get(p).push(e); }
    for (const [p, list] of by) { if (list.length < 2) continue; const rs = list.map(e => e.getBoundingClientRect());
      for (let i = 0; i < list.length; i++) for (let j = i + 1; j < list.length; j++) { const a = rs[i], b = rs[j]; const ov = Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top);
        if (ov < Math.min(a.height, b.height) * 0.5) continue; const d = Math.abs(a.height - b.height); if (d <= 2) continue;
        const nm = e => ((e.innerText || e.value || e.getAttribute('aria-label') || e.placeholder || e.tagName) + '').replace(/\\s+/g, ' ').trim().slice(0, 24);
        const k = sel(p) + nm(list[i]) + nm(list[j]); if (seen.has(k)) continue; seen.add(k);
        res.push({ sel: sel(p), a: nm(list[i]) + ' ' + Math.round(a.height), b: nm(list[j]) + ' ' + Math.round(b.height) }); } }
    return res; };
  // tắt hiệu ứng chuyển màu khi đo (bật / tắt lớp giữa chừng → đo nhầm màu trung gian); chỉ trong trình duyệt đo
  if (!document.getElementById('net-audit-nt')) { const st = document.createElement('style'); st.id = 'net-audit-nt'; st.textContent = '*,*::before,*::after{transition:none!important;animation-duration:0s!important}'; document.head.appendChild(st); }
  window.__netSet = on => { document.documentElement.classList.toggle('net', !!on); document.body.offsetHeight; return document.documentElement.classList.contains('net'); };
  return true; })()`;

async function measure() {
  await js(LIB);
  const appNet = await js(`document.documentElement.classList.contains('net')`);
  // ② so cỡ: tắt → chụp; bật → chụp (ở trang đang mở, không tải lại)
  await js(`__netSet(false)`); await sleep(120); const a = await js(`__netSnap()`, 30000) || {};
  await js(`__netSet(true)`); await sleep(120); const b = await js(`__netSnap()`, 30000) || {};
  // tắt lần 2: phần tử đổi giữa 2 lần TẮT = trang còn đang tải / chạy hiệu ứng (nhiễu) → không tính; chỉ so đúng cùng phần tử (cùng bộ chọn)
  await js(`__netSet(false)`); await sleep(120); const a2 = await js(`__netSnap()`, 30000) || {};
  const same = (x, y) => y && x.sel === y.sel && x.fs === y.fs && x.h === y.h && x.pad === y.pad && x.rad === y.rad;
  const diff = [];
  for (const k of Object.keys(a)) { const x = a[k], y = b[k]; if (!y || y.sel !== x.sel || !same(x, a2[k])) continue; const ch = [];
    if (x.fs !== y.fs) ch.push(`cỡ chữ ${x.fs}→${y.fs}`); if (x.h != null && x.h !== y.h) ch.push(`cao ${x.h}→${y.h}`); if (x.pad != null && x.pad !== y.pad) ch.push(`lề ${x.pad}→${y.pad}`); if (x.rad != null && x.rad !== y.rad) ch.push(`bo ${x.rad}→${y.rad}`);
    if (ch.length) diff.push(x.sel + ': ' + ch.join(', ')); }
  // trạng thái đo tương phản / ảnh: như ứng dụng hoặc ép theo --net
  const want = NET_MODE === 'on' ? true : NET_MODE === 'off' ? false : appNet;
  await js(`__netSet(${want})`); await sleep(120);
  const c = await js(`__netContrast()`, 30000) || { low: [], small: 0, checked: 0 };
  const rows = await js(`__netRows()`, 20000) || [];
  const solid = await js(`__netSolid()`, 10000) || [];
  // NET-FIX-2 AC8: tràn ngang trang (320 → 2560)
  const ovf = await js(`Math.max(0, Math.round(document.scrollingElement.scrollWidth - innerWidth))`) || 0;
  // NET-2: số dòng dữ liệu thấy trọn khi chưa cuộn (dòng bảng, việc trên trang chủ, thẻ dòng điện thoại) – trừ thanh dưới điện thoại
  const vis = await js(VIS_JS) ?? 0;
  await js(`__netSet(${want})`);
  return { net: want, appNet, low: c.low, small: c.small, checked: c.checked, sizeDiff: [...new Set(diff)], rows, vis, solid, ovf };
}
const VIS_JS = `(()=>{window.scrollTo(0,0);document.querySelectorAll('#content *').forEach(e=>{if(e.scrollTop)e.scrollTop=0});
  const bar=document.querySelector('.dc-tabbar');const bh=bar&&getComputedStyle(bar).display!=='none'?bar.getBoundingClientRect().height:0;const H=innerHeight-bh;
  const els=new Set(document.querySelectorAll('#content tbody>tr, #content .hm-task, #content .hm-ar, #content .hm-asg, #content .fw-card-r, #content [data-vis-row]'));
  let n=0;for(const e of els){const r=e.getBoundingClientRect();if(r.height<8||r.width<8)continue;const cs=getComputedStyle(e);if(cs.visibility==='hidden'||cs.display==='none')continue;
    if(e.matches('tr')&&!e.textContent.trim())continue;if(r.top>=0&&r.bottom<=H+1)n++;}return n})()`;

// ---------------- Chạy ----------------
const ROUTE = id => FE + '/#/quan-tri/' + id;
// --catalog: danh sách màn = menu catalog.js (theo nhóm) + màn APP.register chưa có trong menu (bảng phủ màn NET-1.0)
const ENGINE = path.join(REPO, 'app-delicare-client/src/assets/delicare/js');
function catalogScreens() {
  const w = {}; new Function('window', fs.readFileSync(path.join(ENGINE, 'data/catalog.js'), 'utf8'))(w);
  const C = w.DC_CATALOG, name = Object.fromEntries(C.funcs.map(f => [f.id, f.name]));
  const out = [], seen = new Set();
  for (const g of C.menuGroups) for (const id of g.items) if (!seen.has(id)) { seen.add(id); out.push({ id, name: name[id] || id, group: g.name }); }
  for (const dir of ['modules', 'core']) for (const f of fs.readdirSync(path.join(ENGINE, dir)).filter(x => x.endsWith('.js'))) {
    for (const m of fs.readFileSync(path.join(ENGINE, dir, f), 'utf8').matchAll(/APP\.register\(\s*['"]([^'"]+)['"]/g)) if (!seen.has(m[1])) { seen.add(m[1]); out.push({ id: m[1], name: name[m[1]] || m[1], group: '(ngoài menu)' }); }
  }
  return out;
}
const TABS_JS = `(()=>{const out=[];const hrefs=[...new Set([...document.querySelectorAll('#content .tabs a[href], #content .ac-tabs a[href], #content [class*="-tabs"] a[href]')].map(a=>a.getAttribute('href')).filter(h=>/[?&]tab=/.test(h||'')))];
  hrefs.slice(0,8).forEach(h=>out.push({href:h.replace(/^.*#\\/(quan-tri\\/)?/,''),label:(h.match(/tab=([^&]+)/)||[])[1]}));
  if(!out.length){const bar=[...document.querySelectorAll('#content .tabs, #content [class*="-tabs"]')].find(b=>b.querySelectorAll(':scope > .tab, :scope > button').length>1);
    if(bar)[...bar.querySelectorAll(':scope > .tab, :scope > button')].slice(1,8).forEach((b,i)=>out.push({idx:i+1,label:(b.innerText||'').replace(/\\s*\\d[\\d.]*\\s*$/,'').trim().slice(0,24)}));}
  return out})()`;
const clickTab = (i, scope) => `(()=>{const bar=[...document.querySelectorAll('${scope} .tabs, ${scope} [class*="-tabs"]')].find(b=>b.querySelectorAll(':scope > .tab, :scope > button').length>1);if(!bar)return false;const b=bar.querySelectorAll(':scope > .tab, :scope > button')[${i}];if(!b)return false;b.click();return true})()`;
const ACT_ADD = `(()=>{const b=document.querySelector('#content [data-act="add"]')||[...document.querySelectorAll('#content .page-titles button, #content .dc-head button, #content button.primary, #content .btn.primary')].find(b=>/^\\s*(\\+\\s*)?(Thêm|Tạo)/.test(b.innerText||''));if(!b)return false;b.click();return true})()`;
const ACT_DETAIL = `(()=>{const tr=document.querySelector('#content tr.clickable[data-row], #content [data-open][data-id], #content .clickable[data-id]');if(!tr)return false;tr.click();return true})()`;
async function go(route) {
  await js(`(document.querySelectorAll('.modal.overlay, .drawer-wrap').forEach(x => x.remove()), true)`);
  const curUrl = await js('location.href');
  if (curUrl === route) await js('(location.reload(), true)'); else await js(`(location.href = ${JSON.stringify(route)}, true)`);
  await sleep(300); await settle();
}
const results = []; const done = new Set(); const t0 = Date.now();
async function shot(slug, s) {
  if (!SHOTS) return '';
  fs.mkdirSync(SHOTS, { recursive: true });
  const f = `${slug}-${s.tag || s.w}.png`; const p = await send('Page.captureScreenshot', { format: 'png' });
  if (p.result?.data) fs.writeFileSync(path.join(SHOTS, f), Buffer.from(p.result.data, 'base64'));
  return f;
}
async function runVariant(v, s, user) {
  await setSize(s); jsErr.length = 0;
  if (v.pub) { await js('(localStorage.clear(), sessionStorage.clear(), true)'); await js(`(location.href = ${JSON.stringify(FE + '/?r=' + Date.now() + '#/' + v.pub)}, true)`); await sleep(2500); await settle(5000); }
  else if (v.reload) { await send('Page.navigate', { url: FE + '/?r=' + Date.now() + '#/' + v.reload }); await sleep(2500); await settle(5000); } // trang ngoài khung engine: tải lại hẳn (khung đang mở bắt đổi hash)
  else { await go(v.route); for (const a of v.acts || []) { if (!(await js(a))) return null; await sleep(600); await settle(6000); } }
  await sleep(250);
  const r = await measure();
  const f = await shot(v.slug, s);
  const row = { user, id: v.id, name: v.name, group: v.group || '', variant: v.label, kind: v.kind || 'màn', size: s.tag || s.w, js: [...new Set(jsErr)], shot: f, url: await js('location.hash'), ...r };
  results.push(row);
  process.stdout.write(`  ${v.name} · ${v.label} · ${s.tag || s.w}: tương phản ${r.low.length} · đổi cỡ ${r.sizeDiff.length} · lệch ${r.rows.length} · nút đặc thừa ${r.solid.length} · tràn ${r.ovf} · dòng ${r.vis}\n`);
  return row;
}
// Trang ngoài khung (D-219, bảng phủ màn): đăng nhập, không có quyền, chấm công QR (mã thử không hợp lệ – chỉ xem màu trang báo lỗi)
const PUBLIC = [{ pub: 'dang-nhap', id: 'dang-nhap', name: 'Đăng nhập' }, { pub: 'cc/NET-THU.khong-hop-le', id: 'cc', name: 'Chấm công QR (mã không hợp lệ)' }];
try {
  await usePage(false);
  if (flag('--login') && PART === 0) {
    await setSize(SIZES_ALL[1366]); await send('Page.navigate', { url: FE + '/?r=' + Date.now() }); await sleep(2500);
    for (const p of PUBLIC) for (const s of SIZES) await runVariant({ ...p, label: 'màn', kind: 'ngoài khung', group: '(ngoài khung)', slug: p.id.replace(/[^a-z0-9-]+/gi, '-') }, s, '-');
  }
  let n = 0;
  for (const u of USERS) {
    await setSize(SIZES_ALL[1366]);
    await send('Page.navigate', { url: FE + '/?r=' + Date.now() }); await sleep(2500);
    const ok = await js(loginJs(u.user, u.user === (process.env.DC_USER || 'admin') && AS_ADMIN ? process.env.DC_PASS : PASS));
    if (PAGES.t && cur !== 't') { const keep = ws; ws = PAGES.t; await send('Page.navigate', { url: 'about:blank' }); await sleep(200); ws = keep; }
    if (!ok) { console.log(`${u.user}: đăng nhập không được – bỏ qua`); continue; }
    await send('Page.navigate', { url: FE + '/?r=' + Date.now() + '#/quan-tri' });
    let nav = [];
    for (let i = 0; i < 30 && !nav.length; i++) { await sleep(500); nav = await js(`[...document.querySelectorAll('#navGroups a[data-nav]')].map(a=>({id:a.dataset.nav,t:(a.getAttribute('title')||a.textContent||'').trim()}))`) || []; }
    console.log(`== ${u.user}: ${nav.length} mục menu đang bật`);
    const inMenu = new Set(nav.map(x => x.id));
    const items = flag('--catalog') ? catalogScreens().map(x => ({ ...x, route: ROUTE(x.id), live: inMenu.has(x.id) })) : nav.map(x => ({ id: x.id, name: x.t, route: ROUTE(x.id), live: true }));
    for (const x of EXTRA) items.push({ id: x, name: x, route: ROUTE(x), group: '(trang con)', live: true });
    // trang 404 trong khung: màn không tồn tại
    if (flag('--login')) items.push({ id: 'khong-co-quyen-truy-cap', name: 'Không có quyền truy cập', route: FE + '/#/khong-co-quyen-truy-cap', reload: 'khong-co-quyen-truy-cap', group: '(ngoài khung)', live: true, noVar: true });
    if (flag('--login')) items.push({ id: 'khong-ton-tai-404', name: 'Trang không tồn tại (404)', route: ROUTE('khong-ton-tai-404'), group: '(ngoài khung)', live: true, noVar: true });
    let k = -1;
    for (const it of items) {
      if (n >= MAX) break;
      if (++k % PARTS !== PART) continue;
      if (ONLY && !ONLY.includes(it.id.split('?')[0]) && !ONLY.includes(it.id)) continue;
      if (done.has(it.id)) continue; done.add(it.id); n++;
      const slug = it.id.replace(/[^a-z0-9-]+/gi, '-').toLowerCase().slice(0, 60);
      const base = { id: it.id, name: it.name, group: it.group, route: it.route };
      const vs = [{ ...base, reload: it.reload, label: it.live ? 'màn' : 'màn (chưa bật trong menu)', slug }];
      if (!it.noVar) {
        await setSize(SIZES_ALL[1366]); await go(it.route);
        const tabs = flag('--tabs') ? (await js(TABS_JS) || []) : [];
        const hasDetail = flag('--detail') && await js(`!!document.querySelector('#content tr.clickable[data-row], #content [data-open][data-id], #content .clickable[data-id]')`);
        const hasAdd = flag('--dialog') && await js(`!!(document.querySelector('#content [data-act="add"]')||[...document.querySelectorAll('#content .page-titles button, #content .dc-head button, #content button.primary, #content .btn.primary')].find(b=>/^\\s*(\\+\\s*)?(Thêm|Tạo)/.test(b.innerText||'')))`);
        for (const t of tabs) vs.push(t.href ? { ...base, label: 'tab ' + t.label, kind: 'tab', route: ROUTE(t.href), slug: slug + '-tab-' + String(t.label).replace(/[^a-z0-9-]+/gi, '-').toLowerCase().slice(0, 30) }
          : { ...base, label: 'tab ' + t.label, kind: 'tab', acts: [clickTab(t.idx, '#content')], slug: slug + '-tab' + t.idx });
        if (hasDetail) {
          vs.push({ ...base, label: 'chi tiết dòng đầu', kind: 'chi tiết', acts: [ACT_DETAIL], slug: slug + '-chi-tiet' });
          await js(ACT_DETAIL); await sleep(600); await settle(6000);
          const dt = await js(`(()=>{const bar=[...document.querySelectorAll('#content .c360-tabs, #content .tabs, .drawer .tabs')].find(b=>b.querySelectorAll(':scope > .tab, :scope > button').length>1);return bar?[...bar.querySelectorAll(':scope > .tab, :scope > button')].slice(1,8).map((b,i)=>({idx:i+1,label:(b.innerText||'').trim().slice(0,24),drawer:!!b.closest('.drawer')})):[]})()`) || [];
          for (const t of dt) vs.push({ ...base, label: 'chi tiết · tab ' + t.label, kind: 'chi tiết', acts: [ACT_DETAIL, clickTab(t.idx, t.drawer ? '.drawer' : '#content')], slug: slug + '-chi-tiet-tab' + t.idx });
        }
        if (hasAdd) vs.push({ ...base, label: 'hộp thoại Thêm', kind: 'hộp thoại', acts: [ACT_ADD], slug: slug + '-them' });
      }
      for (const v of vs) for (const s of SIZES) await runVariant(v, s, u.user);
    }
  }
} finally {
  for (const w of Object.values(PAGES)) { try { w.close(); } catch { } }
  chrome.kill();
  try { fs.rmSync(prof, { recursive: true, force: true }); } catch { }
}

// ---------------- Báo cáo ----------------
const commit = (() => { try { return execSync('git rev-parse --short HEAD', { cwd: REPO }).toString().trim(); } catch { return '?'; } })();
const now = new Date(Date.now() + 7 * 3600e3).toISOString().replace('T', ' ').slice(0, 16);
const esc = s => String(s).replace(/\|/g, '\\|').replace(/\n/g, ' ');
const tot = k => results.reduce((a, r) => a + r[k].length, 0);
let md = `# NET_AUDIT – tương phản, so cỡ bật / tắt lớp \`net\`, nút lệch (D-219, NET-1)\n\n> Sinh tự động bởi \`node tools/ui-check/net-audit.mjs\` – không sửa tay.\n\n`;
md += `- Lúc chạy: ${now} (giờ VN) · commit \`${commit}\` · FE ${FE} · ${Math.round((Date.now() - t0) / 60000)} phút\n`;
md += `- Tài khoản: ${USERS.map(u => u.user).join(', ')} · cỡ: ${SIZES.map(s => (s.tag || s.w) + (s.touch ? ' (cảm ứng)' : '')).join(', ')} · lớp \`net\` khi đo tương phản: ${NET_MODE || 'như ứng dụng'}\n`;
md += `- Số màn: ${new Set(results.map(r => r.id)).size} · lượt đo: ${results.length} · chữ đã đo: ${results.reduce((a, r) => a + r.checked, 0)}\n\n`;
md += `| Chỉ tiêu | Tổng | Lượt có lỗi |\n|---|---:|---:|\n`;
md += `| Chữ < 4,5:1 (chỗ khác nhau) | ${tot('low')} | ${results.filter(r => r.low.length).length} |\n`;
md += `| Phần tử đổi cỡ khi bật \`net\` | ${tot('sizeDiff')} | ${results.filter(r => r.sizeDiff.length).length} |\n`;
md += `| Cặp nút cùng hàng lệch chiều cao | ${tot('rows')} | ${results.filter(r => r.rows.length).length} |\n`;
md += `| Phần tử chữ < 12 px (theo dõi) | ${results.reduce((a, r) => a + r.small, 0)} | ${results.filter(r => r.small).length} |\n`;
md += `| Vùng đầu màn / chân hộp thoại có > 1 nút xanh đặc (D-226 a) | ${tot('solid')} | ${results.filter(r => r.solid.length).length} |\n`;
md += `| Tràn ngang trang (px > 0) | ${results.filter(r => r.ovf > 0).length} lượt | ${results.filter(r => r.ovf > 0).map(r => r.id + '@' + r.size + ' ' + r.ovf + 'px').slice(0, 8).join(', ')} |\n`;
md += `| Lỗi JS | ${tot('js')} | ${results.filter(r => r.js.length).length} |\n\n`;
// cặp màu hay gặp nhất (để sửa theo nhóm)
const pairs = {}; for (const r of results) for (const x of r.low) { const k = x.fg + ' trên ' + x.bg; (pairs[k] ||= { n: 0, ratio: x.ratio, ex: x.sel }).n++; }
md += `## Cặp màu dưới chuẩn hay gặp\n\n| Chữ trên nền | Tỷ lệ | Số chỗ | Ví dụ bộ chọn |\n|---|---:|---:|---|\n`;
for (const [k, v] of Object.entries(pairs).sort((a, b) => b[1].n - a[1].n).slice(0, 40)) md += `| ${k} | ${v.ratio} | ${v.n} | \`${esc(v.ex).slice(0, 90)}\` |\n`;
md += `\n## Theo màn\n\n| Màn | Biến thể | Cỡ | < 4,5:1 | Đổi cỡ | Lệch | < 12 px | Ví dụ |\n|---|---|---:|---:|---:|---:|---:|---|\n`;
for (const r of results) {
  const ex = [...r.low.slice(0, 2).map(x => `«${esc(x.text)}» ${x.fg}/${x.bg} ${x.ratio}`), ...r.sizeDiff.slice(0, 1).map(esc), ...r.rows.slice(0, 1).map(x => `lệch: ${esc(x.a)} ↔ ${esc(x.b)}`)].join('<br>');
  md += `| ${esc(r.name)} \`${esc(r.id)}\` | ${r.variant} | ${r.size} | ${r.low.length} | ${r.sizeDiff.length} | ${r.rows.length} | ${r.small} | ${ex.slice(0, 400)} |\n`;
}
fs.mkdirSync(path.dirname(OUT), { recursive: true }); fs.writeFileSync(OUT, md);
if (JSON_OUT) fs.writeFileSync(path.resolve(JSON_OUT), JSON.stringify(results, null, 1));
const bad = tot('low') + tot('sizeDiff') + tot('rows') + tot('solid') + results.filter(r => r.ovf > 0).length;
console.log(`\nXong: ${results.length} lượt · tương phản ${tot('low')} · đổi cỡ ${tot('sizeDiff')} · lệch ${tot('rows')} · nút đặc thừa ${tot('solid')} → ${path.relative(REPO, OUT)}`);
process.exit(bad ? 1 : 0);

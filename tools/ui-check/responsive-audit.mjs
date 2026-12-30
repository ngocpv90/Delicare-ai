// RESP-1.1 (D-156 j, k): quét giao diện trên điện thoại / máy tính bảng / máy tính theo từng tài khoản UAT.
// Chrome headless qua CDP (không thư viện ngoài – Node ≥ 22 có WebSocket). Mật khẩu uat.* đọc từ UAT_PASSWORD hoặc
// tools/uat/uat.local.env (không in ra, không nằm trên dòng lệnh).
//
//   node tools/ui-check/responsive-audit.mjs                       # 20 tài khoản, mọi màn trong menu, 4 cỡ
//   node tools/ui-check/responsive-audit.mjs --user uat.ops-kit    # một (vài) vai trò, cách nhau dấu phẩy
//   node tools/ui-check/responsive-audit.mjs --screen prod-batch   # một (vài) màn
//   tùy chọn: --sizes 390,820,1180,1440 · --fe http://localhost:4200 · --out docs/claude/RESP_AUDIT.md
//             --shots docs/frontend-handoff/assets/resp-1 · --json <tệp> · --all-users (mỗi màn quét với MỌI vai trò có màn đó;
//             mặc định chỉ vai trò đầu tiên) · --no-tabs · --no-detail · --no-dialog · --max <số màn>
//             --head-acts (UI-HEAD-1: báo hàng nút thao tác nằm trong thân trang thay vì đầu trang – cỡ ≥ 1200)
//             --routes "<màn>?<tham số>,…" (PM-1: quét thêm trang con của màn trong menu, vd scm-purchase?view=new, wf-inbox?type=scm-pm)
//
// Mỗi màn quét các biến thể: màn gốc · từng tab (≤ 8) · trang / ngăn chi tiết của dòng đầu tiên · hộp thoại Thêm chính
// (chỉ mở rồi đóng – KHÔNG lưu gì). Ở mỗi cỡ: lỗi JS, API 4xx / 5xx, tràn ngang cấp trang, phần tử ra ngoài màn,
// chữ bị cắt, nút chồng nhau, vùng chạm < 44 px (cảm ứng), ô nhập < 16 px (cảm ứng), chức năng chỉ hiện khi rê chuột,
// hộp thoại vượt màn, lớp nổi che nút Lưu / Duyệt, hàng tab xuống dòng; quét UI-6.10 (D-88): chữ tiếng Anh / mã kỹ thuật lộ ra màn,
// hàng thẻ chỉ số sai luật co giãn (≥ 1200). Ảnh chụp chỉ lưu cho (màn, cỡ) có lỗi (--shots-all: lưu mọi lượt).
// Thoát mã 1 nếu còn lỗi (dùng làm bước kiểm của task FE – D-156 l).
import '../uat/local-env.mjs';
import { ROLES, RETAIL, MULTI } from '../uat/roles.mjs';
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
const OUT = path.resolve(REPO, arg('--out', 'docs/claude/RESP_AUDIT.md'));
const SHOTS = path.resolve(REPO, arg('--shots', 'docs/frontend-handoff/assets/resp-1'));
const JSON_OUT = arg('--json', '');
const MAX = +arg('--max', '0') || Infinity;
const SIZES_ALL = { 390: { w: 390, h: 844, touch: true, label: 'điện thoại 390' }, 768: { w: 768, h: 1024, touch: true, label: 'máy tính bảng dọc 768' }, 900: { w: 900, h: 1200, touch: true, label: 'máy tính bảng 900' }, 1024: { w: 1024, h: 768, touch: true, label: 'máy tính bảng ngang 1024' }, 1366: { w: 1366, h: 768, touch: false, label: 'máy tính 1366' }, 820: { w: 820, h: 1180, touch: true, label: 'iPad dọc 820' }, 1180: { w: 1180, h: 820, touch: true, label: 'iPad ngang 1180' }, 1440: { w: 1440, h: 900, touch: false, label: 'máy tính 1440' } };
const SIZES = arg('--sizes', '390,820,1180,1440').split(',').map(s => SIZES_ALL[s.trim()]).filter(Boolean);
const ONLY_SCREENS = arg('--screen', '') ? arg('--screen').split(',').map(s => s.trim()) : null;
const EXTRA_ROUTES = arg('--routes', '') ? arg('--routes').split(',').map(s => s.trim()).filter(Boolean) : [];
// --admin (product REVIEW-1208): quét bằng tài khoản quản trị (DC_USER, mặc định admin; mật khẩu DC_PASS) – kiểm vỡ giao diện / lỗi API,
// KHÔNG thay kiểm theo vai trò (DoD §4.6 điểm 5).
const AS_ADMIN = flag('--admin');
const PASS = AS_ADMIN ? process.env.DC_PASS : process.env.UAT_PASSWORD;
if (!PASS) { console.error(AS_ADMIN ? 'Thiếu DC_PASS (mật khẩu quản trị)' : 'Thiếu UAT_PASSWORD (hoặc tools/uat/uat.local.env)'); process.exit(2); }
const ALL_USERS = [...ROLES.map(r => ({ user: r.user, group: r.group })), { user: RETAIL.user, group: 'RETAIL' }, ...MULTI.map(m => ({ user: m.user, group: m.groups.join('+'), multi: true }))]; // ROLE-MULTI-1.5: tài khoản kiêm nhiệm chỉ đo khi chỉ định --user
// --user admin: chỉ khi chỉ định rõ + DC_PASS (kiểm nút theo quyền đầy đủ, vd. đầu trang tối đa 3 nút); mật khẩu không in ra.
if (process.env.DC_PASS) ALL_USERS.push({ user: process.env.DC_USER || 'admin', group: 'ADMIN', multi: true, pass: process.env.DC_PASS });
const USERS = AS_ADMIN ? [{ user: process.env.DC_USER || 'admin', group: 'ADMIN', pass: process.env.DC_PASS }]
  : arg('--user', '') ? ALL_USERS.filter(u => arg('--user').split(',').map(s => s.trim()).includes(u.user)) : ALL_USERS.filter(u => !u.multi);

/** Nhóm ưu tiên D-156 (i): 1 = hiện trường, 2 = quản lý trên máy tính bảng, 3 = còn lại. */
const GROUP_OF = id => {
  if (/^(prod-|scm-(receipt|issue|lot|count|stock|inv-count|reserve)|l\/|qc-|log-(pack|deliver|trip|driver|track|pod|container|loading)|hr-(my|att|leave|swap|shift-swap|checkin)|wf-|apr-|approval)/.test(id)) return 1;
  if (/^(dash-|kpi-|scm-(purchase-plan|pp|mrp|requirement)|sal-order|crm-order|ord-|order-|menu-week|menu-plan|ai-agents)/.test(id)) return 2;
  return 3;
};
const GROUP_NAME = { 1: 'Nhóm 1 – hiện trường', 2: 'Nhóm 2 – quản lý trên máy tính bảng', 3: 'Nhóm 3 – còn lại' };

// ---------------- Chrome + CDP ----------------
const CHROME = process.env.CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const port = 9300 + Math.floor(Math.random() * 600);
const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'dc-resp-'));
const chrome = spawn(CHROME, ['--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${prof}`, '--no-first-run', '--disable-gpu', '--hide-scrollbars', 'about:blank'], { stdio: 'ignore' });
const sleep = ms => new Promise(r => setTimeout(r, ms));
let ws, seq = 0; const pending = new Map();
const events = { js: [], api: [] };
async function connect() { for (let i = 0; i < 80; i++) { try { const t = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json(); const p = t.find(x => x.type === 'page'); if (p) return p.webSocketDebuggerUrl; } catch { } await sleep(250); } throw new Error('Không mở được Chrome'); }
const send = (method, params = {}) => new Promise(res => { const id = ++seq; pending.set(id, res); ws.send(JSON.stringify({ id, method, params })); });
const js = async (e, timeout = 20000) => {
  const r = await Promise.race([send('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true }), sleep(timeout).then(() => ({ timeout: true }))]);
  return r.timeout ? undefined : r.result?.result?.value;
};
function onEvent(x) {
  if (x.method === 'Runtime.exceptionThrown') { const d = x.params.exceptionDetails; events.js.push(((d.exception && d.exception.description) || d.text || 'lỗi JS').split('\n')[0].slice(0, 160)); }
  else if (x.method === 'Runtime.consoleAPICalled' && x.params.type === 'error') events.js.push(('console.error: ' + (x.params.args || []).map(a => a.value ?? a.description ?? '').join(' ')).split('\n')[0].slice(0, 160));
  else if (x.method === 'Network.responseReceived') { const r = x.params.response; if (r.status >= 400 && /\/api\//.test(r.url) && !/GetById\?id=0{8}-0{4}-0{4}-0{4}-0{12}/.test(r.url)) events.api.push(`${r.status} ${r.url.replace(/^.*\/api\//, '').split('?')[0]}`); }
}

// RESP-1.6: Chrome giữ (pointer:coarse) / (hover:none) cho tab đã từng bật giả lập cảm ứng (tắt đi hay tải lại không hết) →
// đo cỡ máy tính (1440, không cảm ứng) ở 1 tab riêng chưa từng bật cảm ứng, các cỡ cảm ứng ở tab khác (đăng nhập dùng chung localStorage).
const PAGES = {}; let curMode = null;
async function openWs(url) {
  const w = new WebSocket(url); await new Promise(r => w.onopen = r);
  w.onmessage = e => { const x = JSON.parse(e.data); if (x.id && pending.has(x.id)) { pending.get(x.id)(x); pending.delete(x.id); } else if (x.method) onEvent(x); };
  return w;
}
async function usePage(touch) {
  const k = touch ? 't' : 'd'; if (curMode === k) return;
  if (!PAGES[k]) {
    const url = k === 'd' ? await connect() : (await (await fetch(`http://127.0.0.1:${port}/json/new?about:blank`, { method: 'PUT' })).json()).webSocketDebuggerUrl;
    ws = PAGES[k] = await openWs(url);
    await send('Page.enable'); await send('Runtime.enable'); await send('Network.enable');
  } else ws = PAGES[k];
  curMode = k; await send('Page.bringToFront');
}
async function setSize(s) {
  await usePage(s.touch);
  await send('Emulation.setDeviceMetricsOverride', { width: s.w, height: s.h, deviceScaleFactor: 1, mobile: s.touch, screenWidth: s.w, screenHeight: s.h });
  await send('Emulation.setTouchEmulationEnabled', { enabled: s.touch, maxTouchPoints: s.touch ? 5 : 0 });
}

/** Chờ màn vẽ xong: #content có nội dung, không còn chữ "Đang tải", 2 lần đo liên tiếp giống nhau. */
async function settle(max = 9000) {
  const t0 = Date.now(); let last = '';
  while (Date.now() - t0 < max) {
    await sleep(350);
    const sig = await js(`(()=>{const c=document.getElementById('content')||document.querySelector('.pt-root');if(!c)return'';const t=c.innerText||'';if(/Đang tải|đang tải…/.test(t.slice(0,400))||document.querySelector('.spinner-border,.loading-row,.dc-loading'))return'';return c.children.length+':'+t.length})()`, 4000);
    if (sig && sig === last) return true;
    last = sig || '';
  }
  return false;
}

// ---------------- Cổng khách lẻ (RESP-1.6) ----------------
const PORTAL = [['', 'Trang chủ'], ['thuc-don', 'Thực đơn tuần'], ['san-pham', 'Sản phẩm'], ['gio-hang', 'Giỏ hàng'], ['tai-khoan', 'Tài khoản'], ['don-cua-toi', 'Đơn của tôi'],
  ['tra-cuu-don', 'Tra cứu đơn'], ['chinh-sach', 'Chính sách'], ['gioi-thieu', 'Giới thiệu'], ['lien-he', 'Liên hệ']];
async function retailLogin() {
  await js('(localStorage.clear(), sessionStorage.clear(), true)');
  await send('Page.navigate', { url: FE + '/?r=' + Date.now() + '#/tai-khoan/dang-nhap' });
  for (let i = 0; i < 40; i++) { await sleep(400); if (await js(`!!document.querySelector('input[formControlName=phone]')`)) break; }
  const ok = await js(`(()=>{const set=(sel,v)=>{const e=document.querySelector(sel);if(!e)return false;Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(e,v);e.dispatchEvent(new Event('input',{bubbles:true}));return true};
    if(!set('input[formControlName=phone]',${JSON.stringify(RETAIL.phone)})||!set('input[formControlName=password]',${JSON.stringify(PASS)}))return false;
    document.querySelector('input[formControlName=password]').closest('form').querySelector('button[type=submit]').click();return true})()`);
  if (!ok) return false;
  for (let i = 0; i < 50; i++) { await sleep(400); if (await js(`!!localStorage.getItem('dc_retail_session') && !location.hash.includes('dang-nhap')`)) return true; }
  return false;
}

// ---------------- Kiểm trong trang ----------------
const HEAD_ACTS = flag('--head-acts');
const CHECK = touch => `(()=>{
  const W = document.documentElement.clientWidth, H = innerHeight, TOUCH = ${touch};
  const vis = e => { const r = e.getBoundingClientRect(); if (r.width < 1 || r.height < 1) return false; const s = getComputedStyle(e); return s.visibility !== 'hidden' && s.display !== 'none' && +s.opacity > 0.05; };
  const botBar = e => { for (let p = e; p && p !== document.body; p = p.parentElement) { const s = getComputedStyle(p); if ((s.position === 'sticky' || s.position === 'fixed') && s.bottom !== 'auto') return p; } return null; };
  const fixedAnc = e => { for (let p = e; p && p !== document.body; p = p.parentElement) { const s = getComputedStyle(p); if (s.position === 'fixed' || s.position === 'sticky') return p; } return null; };
  const inScroll = (e, axis) => { for (let p = e.parentElement; p && p !== document.body; p = p.parentElement) { const s = getComputedStyle(p); const o = axis === 'x' ? s.overflowX : s.overflowY; if (/(auto|scroll|hidden|clip)/.test(o)) return true; } return false; };
  const nm = e => { const t = (e.innerText || e.value || e.getAttribute('aria-label') || e.getAttribute('title') || e.getAttribute('placeholder') || '').replace(/\\s+/g, ' ').trim().slice(0, 28); const c = typeof e.className === 'string' ? e.className.trim().split(/\\s+/).filter(Boolean).slice(0, 2).join('.') : ''; return e.tagName.toLowerCase() + (e.id ? '#' + e.id : '') + (c ? '.' + c : '') + (t ? ' «' + t + '»' : ''); };
  const roots = [...document.querySelectorAll('#content, .header, .modal.overlay, .drawer-wrap, #dcAssist, .toasts, .pt-root')].filter(vis);
  const all = roots.flatMap(r => [r, ...r.querySelectorAll('*')]);
  const out = { vw: Math.round(innerWidth), pageW: Math.max(document.documentElement.scrollWidth, document.body.scrollWidth) };
  out.overflow = out.vw > W + 1 || out.pageW > W + 1 ? ['trang rộng ' + out.pageW + ' px > màn ' + W + ' px'] : [];
  // phần tử ra ngoài màn (không nằm trong khung cuộn / cắt)
  out.offscreen = all.filter(e => e.children.length === 0 || /^(BUTTON|A|INPUT|SELECT|TEXTAREA|IMG|SVG|CANVAS|TABLE)$/i.test(e.tagName)).filter(e => { if (!vis(e)) return false; const r = e.getBoundingClientRect(); return (r.right > W + 2 || r.left < -2) && !inScroll(e, 'x'); }).slice(0, 400).map(nm);
  // chữ bị cắt (không phải "…" chủ ý)
  out.clipped = all.filter(e => { if (!vis(e) || e.matches('.sr-only, .visually-hidden') || !e.childNodes.length || ![...e.childNodes].some(n => n.nodeType === 3 && n.textContent.trim())) return false; const s = getComputedStyle(e); if (s.textOverflow === 'ellipsis' || !/(hidden|clip)/.test(s.overflowX + s.overflowY)) return false; return e.scrollWidth > e.clientWidth + 2 || e.scrollHeight > e.clientHeight + 3; }).map(nm);
  // nút / ô chồng nhau
  // Có hộp thoại / ngăn chi tiết đang mở → chỉ xét phần tử của lớp trên cùng (phần dưới lớp phủ không bấm được, không tính chồng / nhỏ).
  const topLayer = [...document.querySelectorAll('.modal.overlay, .drawer-wrap')].filter(vis).pop();
  // KHO-4.6: thông báo nổi (toast – vd "Có đơn khách lẻ chờ xác nhận") nổi trên trang theo thiết kế, bấm Để sau là tắt → không tính chồng với nội dung màn.
  const ctl = all.filter(e => e.matches('button, a[href], [role=button], input:not([type=hidden]), select, textarea, .btn') && vis(e) && (!topLayer || topLayer.contains(e)) && !e.closest('#toasts, .dc-toast'));
  // vùng chạm thật của ô chọn = nhãn bọc ngoài / ô bảng dt-sel (bấm nhãn / ô cũng chọn – RESP-1.3)
  const hit = e => (e.matches('input[type=checkbox], input[type=radio]') && (e.closest('label') || e.closest('td.dt-sel, th.dt-sel'))) || e;
  // khung NHÌN THẤY: cắt theo cha có overflow ẩn / cuộn (liên kết trong dòng chữ bị "…" không tính phần đã bị cắt)
  const seen = e => { const r = e.getBoundingClientRect(); let l = r.left, t = r.top, rt = r.right, b = r.bottom; for (let p = e.parentElement; p && p !== document.body; p = p.parentElement) { const st = getComputedStyle(p); if (/(hidden|clip|auto|scroll)/.test(st.overflowX + st.overflowY)) { const q = p.getBoundingClientRect(); l = Math.max(l, q.left); t = Math.max(t, q.top); rt = Math.min(rt, q.right); b = Math.min(b, q.bottom); } } return { left: l, top: t, right: rt, bottom: b, width: Math.max(0, rt - l), height: Math.max(0, b - t) }; };
  const rects = ctl.map(e => seen(hit(e)));
  out.overlap = [];
  for (let i = 0; i < ctl.length && out.overlap.length < 30; i++) for (let j = i + 1; j < ctl.length; j++) {
    const a = rects[i], b = rects[j]; if (ctl[i].contains(ctl[j]) || ctl[j].contains(ctl[i]) || hit(ctl[i]).contains(ctl[j]) || hit(ctl[j]).contains(ctl[i])) continue;
    // KHO-FIX-2.9: thanh nút dính đáy (sticky / fixed có bottom – theo mockup, vd #koBar Xuất cho bếp) nổi trên nội dung đang cuộn, cuộn là thấy → không tính chồng
    // với phần tử nội dung bên dưới (như toast KHO-4.6). Nút chính bị che vẫn bắt ở out.covered; hai nút cùng trong thanh vẫn xét.
    const ba = botBar(ctl[i]), bb = botBar(ctl[j]); if (ba !== bb && (ba || bb)) continue;
    const w = Math.min(a.right, b.right) - Math.max(a.left, b.left), h = Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top);
    if (w > 4 && h > 4 && w * h > 0.3 * Math.min(a.width * a.height, b.width * b.height)) {
      // liên kết trong dòng chữ xuống dòng: khung bao 2 dòng trùm link bên cạnh dù chữ không đè – so từng dòng (getClientRects) (RESP-1.6)
      const la = [...hit(ctl[i]).getClientRects()], lb = [...hit(ctl[j]).getClientRects()];
      if ((la.length > 1 || lb.length > 1) && !la.some(p => lb.some(q => Math.min(p.right, q.right) - Math.max(p.left, q.left) > 4 && Math.min(p.bottom, q.bottom) - Math.max(p.top, q.top) > 4))) continue;
      out.overlap.push(nm(ctl[i]) + ' ↔ ' + nm(ctl[j])); break; }
  }
  // vùng chạm < 44 px + ô nhập < 16 px (chỉ cỡ cảm ứng)
  out.small = []; out.font = [];
  if (TOUCH) {
    out.small = ctl.filter(e => !e.matches('input:not([type=checkbox]):not([type=radio]), textarea') && !(e.tagName === 'A' && e.closest('p, li.small, .small, td') && !e.matches('.btn')) && !(e.tagName === 'A' && !e.matches('.btn') && e.parentElement && !e.parentElement.matches('nav, .pt-crumb, .breadcrumb') && [...e.parentElement.childNodes].some(n => n.nodeType === 3 && n.textContent.trim().length > 2))).filter(e => { const r = hit(e).getBoundingClientRect(); return (r.height < 43.5 || r.width < 43.5) && r.bottom > 0 && r.top < H * 3; }).map(e => { const r = hit(e).getBoundingClientRect(); return nm(e) + ' ' + Math.round(r.width) + '×' + Math.round(r.height); });
    out.font = all.filter(e => e.matches('input:not([type=checkbox]):not([type=radio]):not([type=hidden]):not([type=range]):not([type=color]):not([type=file]), select, textarea') && vis(e) && (!topLayer || topLayer.contains(e)) && parseFloat(getComputedStyle(e).fontSize) < 15.9).map(e => nm(e) + ' ' + getComputedStyle(e).fontSize);
  }
  // chức năng chỉ hiện khi rê chuột (luật CSS :hover đổi display / visibility / opacity của phần tử con đang có trên màn)
  out.hover = [];
  if (TOUCH) {
    const seen = new Set();
    for (const sh of document.styleSheets) { let rules; try { rules = sh.cssRules; } catch (e) { continue; } const walk = list => { for (const r of list) { if (r.cssRules && !r.selectorText) { if (r.media && !window.matchMedia(r.media.mediaText).matches) continue; walk(r.cssRules); continue; } if (!r.selectorText || !/:hover/.test(r.selectorText) || !/(display|visibility|opacity)\\s*:/.test(r.style.cssText)) continue; for (const sel of r.selectorText.split(',')) { if (!/:hover\\s*\\S/.test(sel)) continue; const base = sel.replace(/:hover/g, '').trim(); let els = []; try { els = [...document.querySelectorAll(base)]; } catch (e) { } els = els.filter(e => roots.some(x => x.contains(e))); if (!els.length) continue; const hid = els.filter(e => { const s = getComputedStyle(e); return s.display === 'none' || s.visibility === 'hidden' || +s.opacity < 0.2; }); if (hid.length && !seen.has(sel.trim())) { seen.add(sel.trim()); out.hover.push(sel.trim().slice(0, 80) + ' (' + hid.length + ')'); } } } }; walk(rules); }
  }
  // hộp thoại vượt màn
  out.dialog = [...document.querySelectorAll('.modal.overlay > *, .drawer-wrap > .drawer, .drawer-wrap > aside, .drawer-wrap > div')].filter(vis).filter(e => { const r = e.getBoundingClientRect(); return r.left < -1 || r.right > W + 1 || (r.bottom > H + 1 && getComputedStyle(e).overflowY === 'visible' && !inScroll(e, 'y')); }).map(e => { const r = e.getBoundingClientRect(); return nm(e) + ' ' + Math.round(r.width) + '×' + Math.round(r.height); });
  // lớp nổi che nút Lưu / Duyệt
  out.covered = ctl.filter(e => /^(Lưu|Duyệt|Gửi|Xác nhận|Đồng ý|Tạo)/.test((e.innerText || '').trim())).filter(e => { const r = e.getBoundingClientRect(); const x = r.left + r.width / 2, y = r.top + r.height / 2; if (x < 0 || y < 0 || x > W || y > H) return false; const t = document.elementFromPoint(x, y); if (!t || e.contains(t) || t.contains(e)) return false; const f = fixedAnc(t); if (!f || f.contains(e)) return false; /* UAT-MAIN-2: nút robot nổi che lúc mới mở nhưng cuộn được nút ra khỏi nút robot → không phải lỗi */ const fab = t.closest('.as-fab'); if (fab) { const se = document.scrollingElement || document.documentElement; const room = se.scrollHeight - se.scrollTop - innerHeight; if (room >= r.bottom - fab.getBoundingClientRect().top + 8) return false; } return true; }).map(e => { const r = e.getBoundingClientRect(); const t = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2); return nm(e) + ' bị che bởi ' + nm(t); });
  // hàng tab xuống dòng
  out.tabwrap = [...document.querySelectorAll('.tabs, .ac-tabs, [class*="-tabs"]')].filter(vis).filter(t => { const s = getComputedStyle(t); if (/(auto|scroll)/.test(s.overflowX)) return false; const kids = [...t.children].filter(vis); if (kids.length < 2) return false; const top = kids[0].getBoundingClientRect().top; return kids.some(k => Math.abs(k.getBoundingClientRect().top - top) > 6); }).map(nm);
  // UI-6.10 (D-88, RESP-1.6): giao diện 100 % tiếng Việt – chữ tiếng Anh của giao diện / mã kỹ thuật lộ ra màn (không xét ô nhập, mã trong code / .mono)
  out.lang = [];
  {
    const EN = /(?<![\\p{L}\\d_])(Save|Cancel|Delete|Edit|Add new|Search|Status|Total|Draft|Pending|Approved|Rejected|Cancelled|Active|Inactive|Loading|Submit|Close|Error|Success|Warning|Details|Filter|Reset|Previous|Export|Import|Print|Actions|Description|Undefined|undefined|null|NaN|Invalid Date|\\[object Object\\])(?![\\p{L}\\d_])/u;
    const TECH = /(?<![\\p{L}\\d_.\\/@])([a-z]+(?:[A-Z][a-z0-9]+)+|[A-Z][a-z]+(?:Id|Code|Status|Name|Date|No|Type|List|Row|Count|Amount|At|By|Request|Response))(?![\\p{L}\\d_.\\/@])/u;
    const OK = /^(iPhone|iPad|iOS|macOS|eInvoice|eKYC|vietQR|zaloPay)$/;
    const tw = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    const seenT = new Set();
    for (let n = tw.nextNode(); n && out.lang.length < 8; n = tw.nextNode()) {
      const t = n.textContent.trim(); if (t.length < 2) continue;
      const el = n.parentElement; if (!el || !roots.some(r => r.contains(el)) || el.closest('code, pre, kbd, .mono, script, style, [data-raw], .toasts, #dcAssist, .material-icons, .material-symbols-outlined, [class*="material-icons"]') || /Material/i.test(getComputedStyle(el).fontFamily) || !vis(el)) continue;
      if (topLayer && !topLayer.contains(el)) continue;
      const m = t.match(EN) || t.match(TECH); if (!m || OK.test(m[1] || m[0])) continue;
      const k = (m[1] || m[0]); if (seenT.has(k)) continue; seenT.add(k);
      out.lang.push('«' + k + '» trong «' + t.slice(0, 40) + '»');
    }
  }
  // FIX-E2E-1.6 (D-163 g): luật "chữ kỹ thuật" – GUID, Bảng.Cột, mức độ / trạng thái tiếng Anh, số kiểu Anh (1,234,567 · 0.8), tiêu đề cột Viết Hoa Từng Chữ.
  out.tech = [];
  {
    const GUID = /\\b[0-9a-f]{8}(?:-[0-9a-f]{4}-|…|\\.\\.\\.)/i;
    const DOT = /\\b[A-Z][a-z]+(?:[A-Z][a-z0-9]*)*\\.[A-Z][A-Za-z]+\\b/;
    const ENW = /(?<![\\p{L}\\d_])(Low|Medium|High|Critical|Planned|Completed|InProgress|Open|Closed|Yield|Location Name|Actor|Payload|Seed|seed|MealType|VersionNo)(?![\\p{L}\\d_])/u;
    // GOLIVE-1.3 (G8-1): "0,065" / "371,515" = số thập phân kiểu Việt Nam (PurchasingRules.Qty – tối đa 4 chữ số lẻ) → không coi là ngăn nghìn kiểu Anh;
    // kiểu Anh chỉ khi ≥ 2 nhóm ",ddd" (1,234,567) hoặc ",ddd" rồi ".d" (1,234.5).
    const ENNUM = /(?<![\\d.,])\\d{1,3}(?:,\\d{3}){2,}(?![\\d,])|(?<![\\d.,])\\d{1,3},\\d{3}\\.\\d+|(?<![\\d.,\\-\\p{L}])\\d+\\.\\d{1,2}(?![\\d.]|\\s\\p{Lu}|(?:kg|g|ml|l|L|lít)(?![\\p{L}]))/u; // bỏ số mục "1.2 Mua hàng", mã "APR-UI-2.0", quy cách trong tên hàng "can 4.8L" (KHO-3.7)
    // KHO-2.0 (D-164 a): từ ngữ cũ của kho – "Quản lý Kho" / "Xuất kho" / "kho bảo quản" / "Nhân viên kho" / "Kho" (bỏ qua tên dữ liệu demo "[DEMO] …").
    const OLDW = /(?<![\\p{L}])(thủ kho|kho bếp|xuất kho sản xuất|kho thô|kho trung tâm|kho hàng(?! hóa))(?![\\p{L}])/iu; // KHO-5 (D-188 a): "Kho hàng hóa" là tên loại kho chuẩn
    const tw = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    const seenK = new Set();
    for (let n = tw.nextNode(); n && out.tech.length < 8; n = tw.nextNode()) {
      const t = n.textContent.trim(); if (t.length < 2) continue;
      const el = n.parentElement; if (!el || !roots.some(r => r.contains(el)) || el.closest('code, pre, kbd, .mono, script, style, [data-raw], .toasts, #dcAssist, input, textarea, select, .material-icons, [class*="material-icons"]') || !vis(el)) continue;
      if (topLayer && !topLayer.contains(el)) continue;
      const m = t.match(GUID) || t.match(DOT) || t.match(ENW) || t.match(ENNUM) || (/\\[DEMO\\]/.test(t) ? null : t.match(OLDW)); if (!m) continue;
      const k = m[0]; if (seenK.has(k)) continue; seenK.add(k);
      out.tech.push('«' + k + '» trong «' + t.slice(0, 40) + '»');
    }
    for (const th of [...document.querySelectorAll('th')].filter(vis)) {
      if (out.tech.length >= 8 || (topLayer && !topLayer.contains(th)) || th.querySelector('[data-raw]')) continue; // GH-2: tiêu đề là dữ liệu (tên món làm cột) đánh dấu data-raw
      const w = (th.innerText || '').trim().split(/\\s+/).filter(x => /^\\p{L}/u.test(x));
      if (w.length >= 2 && w.every(x => /^\\p{Lu}\\p{Ll}/u.test(x)) && !seenK.has('th:' + w.join(' '))) { seenK.add('th:' + w.join(' ')); out.tech.push('Tiêu đề cột viết hoa từng chữ «' + w.join(' ') + '»'); }
    }
  }
  // D-189 c (PM-2.5): phần tử của engine không dùng lớp trùng lưới / khung của giao diện nền style.css (Bootstrap): row, col, col-*, container(-fluid).
  // Dòng / ô bảng mang lớp này → mỗi ô thành một dòng, chữ lệch mép (lỗi Phiếu mua 12/12). Chỉ xét trong #content và lớp nổi của engine.
  out.bsclass = [];
  {
    const BS = /^(row|col|col-[a-z0-9-]+|container|container-fluid)$/;
    const seenB = new Set();
    for (const e of all) {
      if (out.bsclass.length >= 8) break;
      const cls = typeof e.className === 'string' ? e.className.trim().split(/\s+/).filter(c => BS.test(c)) : [];
      if (!cls.length || !(e.matches('tr, td, th, thead, tbody') || e.closest('#content'))) continue;
      const k = e.tagName + '.' + cls.join('.'); if (seenB.has(k)) continue; seenB.add(k);
      out.bsclass.push(nm(e) + ' – lớp «' + cls.join(' ') + '» trùng giao diện nền');
    }
  }
  // UI-6.10: hàng thẻ chỉ số co giãn theo số thẻ ở máy tính (≥ 1200): 1 thẻ ẩn · 2 → 2 cột · 3 → 3 · 4 → 4 · ≥ 5 → 4 / hàng
  out.kpi = [];
  if (W >= 1200) for (const k of [...document.querySelectorAll('#content .kpis')].filter(vis)) {
    if (topLayer && !topLayer.contains(k)) continue;
    if (k.closest('.modal-dialog, .drawer')) continue;
    const n = [...k.children].filter(vis).length; if (!n) continue;
    const cols = getComputedStyle(k).display.includes('grid') ? getComputedStyle(k).gridTemplateColumns.split(' ').filter(Boolean).length : 0;
    // D-219 k (NET-FIX-1): 9 ô ở màn nhóm B · K · C → 3 cột, từ 1600 px 5 cột
    const nine = n === 9 && document.documentElement.classList.contains('net') && /^[BKC]$/.test((document.getElementById('content') || {dataset: {}}).dataset.net || '');
    // D-232 m (KHT-FIX-3): bước 4 Kế hoạch tuần – 5 thẻ một hàng theo mockup dinh-luong-mon
    const five = n === 5 && k.classList.contains('wb-k5');
    const want = n === 1 ? 0 : five ? 5 : nine ? (W >= 1600 ? 5 : 3) : Math.min(n, 4);
    if (n === 1 && vis(k)) { if (!k.closest('[data-kpi-single]')) out.kpi.push('1 thẻ vẫn hiện'); }
    else if (cols && cols !== want) out.kpi.push(n + ' thẻ → ' + cols + ' cột (cần ' + want + ')');
  }
  // UI-HEAD-1 (CLAUDE.md §4.5 điểm 13, anh 22/12): nút thao tác của TRANG phải ở đầu trang, bên phải ngang tiêu đề – không thành hàng nút riêng trong thân
  // (dưới tiêu đề / dưới tab). Chỉ khi --head-acts, cỡ ≥ 1200: hàng chỉ gồm ≥ 2 nút, ngoài đầu trang / bảng / bộ lọc / hộp thoại / chân form / thông báo.
  out.headacts = [];
  if (${HEAD_ACTS} && W >= 1200) {
    const SKIP = '.page-heading, .heading-actions, .c360-head, .c360-actions, .d360-top, .ow4-dh, .page-head, table, .toolbar, [class*="-tool"], .tabs, [class*="-tabs"], .modal, .modal-content, .drawer, .drawer-wrap, .acts-menu, .dp-nav, [class*="foot"], .notice, .empty, .table-pager, .pager, .kpis, .f-sheet, [class*="-pop"], .breadcrumb, .header, #dcAssist, .toasts, form, .dl-bulk, [class*="bulk"], .seg, [role=tablist], [role=group], .chips, .card-head, .panel-head';
    const seenH = new Set();
    for (const box of document.querySelectorAll('#content *')) {
      if (out.headacts.length >= 6) break;
      if (!vis(box) || box.closest(SKIP) || box.matches('button, a')) continue;
      const kids = [...box.children].filter(vis);
      const btns = kids.filter(k => k.matches('button.btn, a.btn'));
      if (btns.length < 2 || kids.some(k => !k.matches('button.btn, a.btn, .grow, .acts-more, .acts-menu'))) continue;
      if (btns.some(b => b.matches('.on, .active, [aria-pressed], [aria-selected]'))) continue; // nút bật / tắt (chọn chế độ) – không phải thao tác
      const ct = document.querySelector('#content .page-heading, #content .ow4-dh, #content .c360-head'); const y = Math.round(box.getBoundingClientRect().top - (ct ? ct.getBoundingClientRect().bottom : 0));
      const k = btns.map(b => (b.innerText || '').trim()).join(' | ').slice(0, 90); if (seenH.has(k)) continue; seenH.add(k);
      out.headacts.push(k + ' (cách đầu trang ' + y + ' px)');
    }
  }
  return out;
})()`;

const CHECKS = [
  ['js', 'Lỗi JS'], ['api', 'API 4xx/5xx'], ['overflow', 'Tràn ngang trang'], ['offscreen', 'Ra ngoài màn'], ['clipped', 'Chữ bị cắt'], ['overlap', 'Chồng nhau'],
  ['small', 'Vùng chạm < 44'], ['font', 'Ô nhập < 16 px'], ['hover', 'Chỉ khi rê chuột'], ['dialog', 'Hộp thoại vượt màn'], ['covered', 'Lớp nổi che nút'], ['tabwrap', 'Tab xuống dòng'],
  ['lang', 'Chữ tiếng Anh / mã (D-88)'], ['tech', 'Chữ kỹ thuật (D-163 g)'], ['kpi', 'Thẻ chỉ số (UI-6.10)'], ['bsclass', 'Lớp trùng giao diện nền (D-189)'], ['headacts', 'Hàng nút trong thân trang (UI-HEAD-1)'],
];

// ---------------- Biến thể của 1 màn ----------------
const ROUTE = id => FE + '/#/quan-tri/' + id;
async function open(route) {
  await js(`(document.querySelectorAll('.modal.overlay, .drawer-wrap').forEach(x => x.remove()), true)`);
  const cur = await js('location.href');
  if (cur === route) await js('(window.APP && APP.refresh ? APP.refresh() : location.reload(), true)');
  else await js(`(location.href = ${JSON.stringify(route)}, true)`);
  await settle();
}
const ACT_DETAIL = `(()=>{const tr=document.querySelector('#content tr.clickable[data-row], #content [data-open][data-id], #content .clickable[data-id]');if(!tr)return false;tr.click();return true})()`;
const ACT_ADD = `(()=>{const b=document.querySelector('#content [data-act="add"]')||[...document.querySelectorAll('#content .page-titles button, #content .dc-head button, #content button.primary, #content .btn.primary')].find(b=>/^\\s*(\\+\\s*)?(Thêm|Tạo)/.test(b.innerText||''));if(!b)return false;b.click();return true})()`;

async function discover(id) {
  // ở 1440: tab (liên kết có tab=), dòng chi tiết, nút Thêm
  await setSize(SIZES_ALL[1440]); await open(ROUTE(id));
  return js(`(()=>{const tabs=[...new Set([...document.querySelectorAll('#content .tabs a[href], #content .ac-tabs a[href], #content [class*="-tabs"] a[href]')].map(a=>a.getAttribute('href')).filter(h=>/[?&]tab=/.test(h||'')).map(h=>h.replace(/^.*#\\/(quan-tri\\/)?/,'')))].slice(0,8);
    const detail=!!document.querySelector('#content tr.clickable[data-row], #content [data-open][data-id], #content .clickable[data-id]');
    const add=!!(document.querySelector('#content [data-act="add"]')||[...document.querySelectorAll('#content .page-titles button, #content .dc-head button, #content button.primary, #content .btn.primary')].find(b=>/^\\s*(\\+\\s*)?(Thêm|Tạo)/.test(b.innerText||'')));
    return {tabs,detail,add}})()`);
}

async function auditVariant(v, s) {
  await setSize(s); events.js = []; events.api = [];
  await open(v.route);
  if (v.act) {
    const ok = await js(v.act); if (!ok) return null;
    await sleep(500); await settle(6000);
  }
  await sleep(250);
  const r = (await js(CHECK(s.touch), 30000)) || { overflow: ['không đo được (trang treo)'] };
  r.js = [...new Set(events.js)]; r.api = [...new Set(events.api)];
  const n = CHECKS.reduce((a, [k]) => a + ((r[k] || []).length ? 1 : 0), 0);
  let shot = '';
  if (n || flag('--shots-all')) {
    fs.mkdirSync(SHOTS, { recursive: true });
    const f = `${v.slug}-${s.w}.png`;
    const p = await send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: false });
    if (p.result?.data) { fs.writeFileSync(path.join(SHOTS, f), Buffer.from(p.result.data, 'base64')); shot = f; }
  }
  return { ...r, shot };
}

// ---------------- Chạy ----------------
const results = []; // { user, group, id, name, variant, size, ...checks }
const done = new Set();
const t0 = Date.now();
try {
  await usePage(false);
  let screens = 0;
  for (const u of USERS) {
    await setSize(SIZES_ALL[1440]);
    await send('Page.navigate', { url: FE + '/?r=' + Date.now() }); await sleep(3000);
    const retail = u.group === 'RETAIL';
    // RESP-1.6: khách lẻ (D-146 f) đăng nhập bằng SĐT ở cổng khách lẻ (#/tai-khoan/dang-nhap), không qua Authentication/Login nội bộ
    const ok = retail ? await retailLogin() : await js(`(localStorage.clear(),sessionStorage.clear(),fetch('/api/Authentication/Login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({userName:${JSON.stringify(u.user)},passWord:${JSON.stringify(u.pass || PASS)}})}).then(r=>r.json()).then(x=>{if(!x.data||!x.data.token)return false;localStorage.setItem('authen',JSON.stringify({...x.data,expireTime:Date.now()+x.data.expireTime*1000}));return true}))`);
    // tab cảm ứng còn giữ trạng thái (Store, khung trợ lý…) của tài khoản trước trong bộ nhớ → nạp trắng lại trước khi quét tài khoản mới
    if (PAGES.t && curMode !== 't') { const keep = ws; ws = PAGES.t; await send('Page.navigate', { url: 'about:blank' }); await sleep(300); ws = keep; }
    if (!ok) { console.log(`${u.user}: đăng nhập không được – bỏ qua`); results.push({ user: u.user, id: '(đăng nhập)', name: 'Đăng nhập', variant: '', size: '', js: ['đăng nhập không được'], group: 3 }); continue; }
    let nav = [];
    if (retail) nav = PORTAL.map(([p, t]) => ({ id: null, t: 'Cổng khách lẻ › ' + t, href: FE + '/#/' + p, slug: 'khach-le-' + (p || 'trang-chu') }));
    else {
      await send('Page.navigate', { url: FE + '/?r=' + Date.now() + '#/quan-tri' });
      for (let i = 0; i < 30 && !nav.length; i++) { await sleep(500); nav = await js(`[...document.querySelectorAll('#navGroups a[data-nav]')].map(a=>({id:a.dataset.nav,t:(a.getAttribute('title')||a.textContent||'').trim()}))`) || []; }
    }
    if (!nav.length) {
      // khách lẻ / tài khoản không có menu nội bộ: quét trang đang mở
      const href = await js('location.href');
      nav = [{ id: null, t: 'Trang sau đăng nhập', href }];
    }
    nav.push({ id: '__assist', t: 'Trợ lý nổi (mở khung)' });
    // AI-28.6 (D-215): màn Trợ lý toàn trang – quét khi tài khoản dùng được trợ lý (có nút nổi), kể cả trước khi màn lên menu (AI-28.9b).
    if (!nav.some(n => n.id === 'ai-bot-tro-ly') && await js(`!!(window.APP && APP.FN && APP.FN['ai-bot-tro-ly'] && window.Store && Store.perm('ai-bot-tro-ly').access !== false)`)) nav.push({ id: 'ai-bot-tro-ly', t: 'Trợ lý' });
    console.log(`== ${u.user}: ${nav.length} mục`);
    for (const it of nav) {
      if (screens >= MAX) break;
      const id = it.id;
      if (id === '__assist') {
        let fab = false; for (let i = 0; i < 12 && !fab; i++) { fab = await js(`!!document.querySelector('#asFab')`); if (!fab) await sleep(500); } // AI-28.6: nút nổi hiện sau khi tải quyền trợ lý
        if (!fab || done.has('__assist')) continue;
      }
      if (ONLY_SCREENS && !ONLY_SCREENS.includes(id)) continue;
      if (!flag('--all-users') && done.has(id || it.href)) continue;
      done.add(id || it.href); screens++;
      const base = id === '__assist' ? 'scm-inv-balance' : id;
      const slug0 = (id === '__assist' ? 'tro-ly-noi' : id || it.slug || 'khach-le').replace(/[^a-z0-9-]+/gi, '-').toLowerCase();
      const variants = [{ label: 'màn', route: id ? ROUTE(base) : it.href, slug: slug0, act: id === '__assist' ? `(()=>{const b=document.querySelector('#asFab');if(!b)return false;b.click();return true})()` : null }];
      if (id && id !== '__assist') {
        const d = await discover(id) || { tabs: [] };
        if (!flag('--no-tabs')) for (const t of d.tabs) if (t.split('?')[0] === id.split('?')[0] && t !== id) variants.push({ label: 'tab ' + (t.match(/tab=([^&]+)/) || [])[1], route: ROUTE(t), slug: (t).replace(/[^a-z0-9-]+/gi, '-').toLowerCase() });
        if (d.detail && !flag('--no-detail')) variants.push({ label: 'chi tiết dòng đầu', route: ROUTE(id), slug: slug0 + '-chi-tiet', act: ACT_DETAIL });
        if (d.add && !flag('--no-dialog')) variants.push({ label: 'hộp thoại Thêm', route: ROUTE(id), slug: slug0 + '-them', act: ACT_ADD });
        for (const x of EXTRA_ROUTES) if (x.split('?')[0] === id) variants.push({ label: x.slice(id.length + 1), route: ROUTE(x), slug: x.replace(/[^a-z0-9-]+/gi, '-').toLowerCase().slice(0, 60) });
      }
      for (const v of variants) for (const s of SIZES) {
        const r = await auditVariant(v, s);
        if (!r) continue;
        results.push({ user: u.user, id: id === '__assist' ? 'tro-ly-noi' : id || it.slug || 'khach-le', name: it.t, group: id === '__assist' ? 1 : GROUP_OF(id || ''), variant: v.label, size: s.w, ...r });
        const bad = CHECKS.filter(([k]) => (r[k] || []).length).map(([k]) => k);
        process.stdout.write(`  ${it.t} · ${v.label} · ${s.w}: ${bad.length ? bad.join(',') : 'đạt'}\n`);
      }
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
const cnt = (rows, k) => rows.filter(r => (r[k] || []).length).length;
const rel = p => path.relative(path.dirname(OUT), p).replace(/\\/g, '/');
let md = `# RESP_AUDIT – quét giao diện điện thoại / máy tính bảng (D-156, RESP-1)\n\n`;
md += `> Sinh tự động bởi \`node tools/ui-check/responsive-audit.mjs\` – **không sửa tay** (chạy lại để cập nhật).\n\n`;
md += `- Lúc chạy: ${now} (giờ VN) · commit \`${commit}\` · FE ${FE} · ${Math.round((Date.now() - t0) / 60000)} phút\n`;
md += `- Tài khoản: ${USERS.map(u => u.user).join(', ')}${flag('--all-users') ? ' (mỗi màn × mọi vai trò)' : ' (mỗi màn quét với vai trò đầu tiên có màn đó)'}\n`;
md += `- Cỡ: ${SIZES.map(s => `${s.label} (${s.w}×${s.h}${s.touch ? ', cảm ứng' : ''})`).join(' · ')}\n`;
md += `- Số màn: ${new Set(results.map(r => r.id)).size} · số lượt đo (màn × biến thể × cỡ): ${results.length} · lượt có lỗi: ${results.filter(r => CHECKS.some(([k]) => (r[k] || []).length)).length}\n\n`;
md += `## Tổng hợp theo loại lỗi × cỡ (số lượt đo có lỗi)\n\n| Loại lỗi | ${SIZES.map(s => s.w).join(' | ')} | Tổng |\n|---|${SIZES.map(() => '---:').join('|')}|---:|\n`;
for (const [k, n] of CHECKS) md += `| ${n} | ${SIZES.map(s => cnt(results.filter(r => r.size === s.w), k)).join(' | ')} | ${cnt(results, k)} |\n`;
const esc = s => String(s).replace(/\|/g, '\\|').replace(/\n/g, ' ');
for (const g of [1, 2, 3]) {
  const rows = results.filter(r => r.group === g);
  if (!rows.length) continue;
  md += `\n## ${GROUP_NAME[g]}\n\n| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |\n|---|---|---:|---|---|\n`;
  for (const r of rows) {
    const bad = CHECKS.filter(([k]) => (r[k] || []).length);
    md += `| ${esc(r.name)} \`${esc(r.id)}\` | ${esc(r.variant)} | ${r.size} | ${bad.length ? bad.map(([k, n]) => `**${n}** ${r[k].length}: ${esc(r[k].slice(0, 2).join(' · ').slice(0, 160))}`).join('<br>') : 'đạt'} | ${r.shot ? `[ảnh](${rel(path.join(SHOTS, r.shot))})` : ''} |\n`;
  }
}
fs.mkdirSync(path.dirname(OUT), { recursive: true });
fs.writeFileSync(OUT, md);
if (JSON_OUT) fs.writeFileSync(path.resolve(JSON_OUT), JSON.stringify(results, null, 1));
const badRuns = results.filter(r => CHECKS.some(([k]) => (r[k] || []).length)).length;
console.log(`\nXong: ${results.length} lượt đo · ${badRuns} lượt có lỗi → ${path.relative(REPO, OUT)}`);
process.exit(badRuns ? 1 : 0);

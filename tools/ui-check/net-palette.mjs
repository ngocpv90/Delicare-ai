// NET-FIX-2 (D-226): phối màu sáng – tìm và đổi màu xanh rêu đậm / mực gần đen cũ (D-219 b) ở mọi tệp giao diện.
//   ① app.css (KHÔNG sửa tệp này – D-219, NET-FIX-2.1): mọi khai báo có màu cũ → sinh quy tắc ghi đè vào net.css (giữa 2 dòng đánh dấu
//      NET-FIX-2). Chỉ đổi màu trong giá trị; độ dày viền, cỡ, khoảng cách giữ nguyên (D-219 c, D-226 h). Giữ @media bao ngoài.
//   ② CSS viết trong JS (chuỗi <style> và style="…" nội tuyến): màu cũ trong khai báo `thuộc-tính:…#màu` → var(--net-…,#màu)
//      tại chỗ. Biến --net-* chỉ khai dưới html.net (net.css) → bỏ lớp `net` là về đúng màu cũ (AC 9).
//   ③ Giữ (ghi lý do trong bảng): màu biểu đồ (chuỗi '#…' trong cấu hình Chart.js / canvas), thuộc tính SVG (fill="…", stroke="…") của
//      biểu tượng / bản đồ, cổng bán lẻ (portal – bảng màu riêng), bản in / email / Excel, giá trị dự phòng của var(--…,#màu),
//      thư viện của theme (style.css, scss), trang mẫu W3CRM (app/pages).
//
//   node tools/ui-check/net-palette.mjs --list [--out docs/claude/NET_PALETTE.md]   # bảng tệp · dòng · dùng cho gì · đổi / giữ
//   node tools/ui-check/net-palette.mjs --write                                     # sinh khối net.css + đổi tại chỗ trong JS
//   node tools/ui-check/net-palette.mjs --check                                     # còn chỗ phải đổi → mã thoát 1 (test)
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const REPO = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const SRC = path.join(REPO, 'app-delicare-client/src');
const CSS = path.join(SRC, 'assets/delicare/css');
const ENGINE = path.join(SRC, 'assets/delicare/js');
const NET_FILE = path.join(CSS, 'net.css');
const BEGIN = '/* ==== NET-FIX-2 – SINH BẰNG tools/ui-check/net-palette.mjs, KHÔNG SỬA TAY ==== */';
const END = '/* ==== HẾT NET-FIX-2 ==== */';
const argv = process.argv.slice(2);
const arg = (k, d) => { const i = argv.indexOf(k); return i >= 0 && argv[i + 1] && !argv[i + 1].startsWith('--') ? argv[i + 1] : d; };

// ---------------- màu ----------------
const hex6 = h => { h = h.replace('#', ''); if (h.length === 3) h = [...h].map(c => c + c).join(''); return h.toUpperCase(); };
const rgbOf = h => [0, 2, 4].map(i => parseInt(hex6(h).substr(i, 2), 16));
const hsl = ([r, g, b]) => { r /= 255; g /= 255; b /= 255; const mx = Math.max(r, g, b), mn = Math.min(r, g, b), L = (mx + mn) / 2, d = mx - mn; let H = 0;
  if (d) { H = mx === r ? ((g - b) / d) % 6 : mx === g ? (b - r) / d + 2 : (r - g) / d + 4; H = (H * 60 + 360) % 360; }
  return { H, S: d ? d / (1 - Math.abs(2 * L - 1)) : 0, L }; };
// Giá trị D-219 b (đã thay bằng D-226) → biến cùng vai trò. Biến khai ở khối 1 của net.css theo D-226.
export const OLD = {
  '55625A': 'muted', '45514A': 'muted2', '5F6B63': 'muted', 'A12B1F': 'red-t', 'A84A06': 'orange-t', '2F5F8C': 'blue-t', '5A3F92': 'purple-t',
  'FFF1E3': 'orange-bg', 'B84F06': 'orange', '9A4205': 'orange-h', '263238': 'ink', 'D5DCCB': 'line', 'B9C2AE': 'input-line', 'F3F6EE': 'head-bg',
};
// Họ màu cũ cần đổi: xanh rêu / xanh lá đậm (chữ hoặc nền đặc) và mực gần đen ánh xanh rêu.
// fam: 'green' (sắc 60–160°, đủ bão hòa, tối) · 'ink' (gần đen, ít bão hòa, ánh xanh) · null = không thuộc phạm vi.
export function family(h) {
  const k = hex6(h); if (OLD[k]) return 'old';
  const { H, S, L } = hsl(rgbOf(k));
  if (H >= 60 && H <= 160 && L < 0.36 && S > 0.3) return 'green';
  if (H >= 60 && H <= 160 && L < 0.36 && S > 0.12 && L >= 0.26) return 'green';
  if (H >= 60 && H <= 170 && L < 0.26 && S <= 0.3) return 'ink';
  return null;
}
// thuộc tính → biến mới
const TEXT_PROPS = /^(color|-webkit-text-fill-color|caret-color)$/;
export function target(prop, h, sel = '') {
  const fam = family(h); if (!fam) return null;
  const text = TEXT_PROPS.test(prop) || /^--[a-z-]*(ink|tx|text|fg)$/.test(prop);
  if (fam === 'old') { const v = OLD[hex6(h)]; return `--net-${text && /^orange/.test(v) ? 'orange-t' : v}`; }
  // nền mực gần đen: nút chuyển / thẻ lọc đang bật → nền xanh nhỏ (D-226 c); chỗ khác (thông báo nổi, bong bóng chú thích…) → mực trung tính
  if (fam === 'ink') return text ? (hsl(rgbOf(h)).L < 0.2 ? '--net-ink-strong' : '--net-ink') : (!sel || /\.on\b|\.active\b|\.sel\b|chip|seg|tog|\[aria-pressed/.test(sel) ? '--net-fill' : '--net-ink-strong');
  return text ? '--net-green-t' : '--net-fill';
}
// rgba(r,g,b,a) của màu xanh rêu (vòng sáng khi chọn, bóng) → cùng độ trong của màu nền nhỏ mới #468524
const FILL_RGB = '70,133,36';
const rgbaFix = v => v.replace(/rgba\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*,\s*([\d.]+)\s*\)/g, (m, r, g, b, a) => {
  const x = [+r, +g, +b].map(n => n.toString(16).padStart(2, '0')).join(''); return family('#' + x) === 'green' && hsl([+r, +g, +b]).L >= 0.2 ? `rgba(${FILL_RGB},${a})` : m; }); // bóng mực tối (L < 20 %) giữ
const HEX_RE = /#([0-9a-fA-F]{6}|[0-9a-fA-F]{3})\b/g;

// ---------------- ① app.css → net.css ----------------
function genAppCss() {
  const APP = fs.readFileSync(path.join(CSS, 'app.css'), 'utf8');
  const src = APP.replace(/\/\*(?!\s*-{3,})[\s\S]*?\*\//g, m => ' '.repeat(m.length));
  const out = []; let group = 'Chung';
  (function walk(text, media) {
    let i = 0;
    while (i < text.length) {
      const g = text.slice(i).match(/^\s*\/\*\s*-{3,}\s*([^*]*?)\s*-*\s*\*\//);
      if (g) { group = g[1].trim() || group; i += g[0].length; continue; }
      const open = text.indexOf('{', i); if (open < 0) break;
      const head = text.slice(i, open).trim();
      let depth = 1, j = open + 1; while (j < text.length && depth) { if (text[j] === '{') depth++; else if (text[j] === '}') depth--; j++; }
      const body = text.slice(open + 1, j - 1);
      if (/^@media/.test(head)) walk(body, head);
      else if (head && !/^@/.test(head)) {
        const decls = [];
        for (const d of body.split(';')) {
          const m = d.match(/^\s*([-a-z]+)\s*:\s*([\s\S]+?)\s*$/i); if (!m) continue;
          const prop = m[1].toLowerCase(); let val = m[2]; const imp = /!important\s*$/i.test(val); val = val.replace(/\s*!important\s*$/i, '');
          // var(--x,#màu): dự phòng – biến đã đổi ở net.css thì theo biến; bỏ phần dự phòng khỏi xét
          const bare = val.replace(/var\(--[a-z0-9-]+\s*,[^()]*\)/gi, '');
          let hit = false;
          let nv = val.replace(/var\(--[a-z0-9-]+\s*,[^()]*\)|#([0-9a-fA-F]{6}|[0-9a-fA-F]{3})\b/g, (x, hx) => { if (!hx) return x; const t = target(prop, x, head); if (!t) return x; hit = true; return `var(${t})`; });
          const nv2 = rgbaFix(nv); if (nv2 !== nv) { hit = true; nv = nv2; }
          if (hit && bare !== undefined) decls.push(`${prop}:${nv}${imp ? '!important' : ''}`);
        }
        if (decls.length && /^(:root|html|body)$/.test(head.trim())) { /* biến gốc – khối 1 net.css viết tay */ }
        else if (decls.length) {
          const isRoot = /^(:root|html|body)$/.test(head.trim());
          out.push({ group, media, sel: head.replace(/\s+/g, ' '), decls, isRoot });
        }
      }
      i = j;
    }
  })(src, null);
  const pre = s => s.split(',').map(x => x.trim()).filter(Boolean).map(x => /^(:root|html|body)$/.test(x) ? 'html.net body.dc-body' : /^(html|body)\b/.test(x) ? null : `html.net body.dc-body ${x}`).filter(Boolean).join(',');
  let css = `${BEGIN}\n/* ${out.length} quy tắc của app.css còn màu xanh rêu đậm / mực gần đen cũ (D-219 b) → màu D-226 qua biến (chữ xanh --net-green-t, nền xanh nhỏ --net-fill, mực --net-ink*).\n   Chỉ đổi màu trong giá trị (độ dày viền, cỡ giữ nguyên). !important chỉ ở chỗ quy tắc gốc đã có. */\n`;
  let lastG = null, lastM; const lines = [];
  const flush = () => { if (!lines.length) return; css += lastM ? `${lastM}{\n${lines.map(l => '  ' + l).join('\n')}\n}\n` : lines.join('\n') + '\n'; lines.length = 0; };
  for (const r of out) {
    const s = pre(r.sel); if (!s) continue;
    if (r.group !== lastG) { flush(); css += `/* ${r.group} */\n`; lastG = r.group; lastM = undefined; }
    if (r.media !== lastM) { flush(); lastM = r.media; }
    lines.push(`${s}{${r.decls.join(';')}}`);
  }
  flush(); css += END;
  const raw = fs.readFileSync(NET_FILE, 'utf8'); const crlf = raw.includes('\r\n'); const cur = raw.replace(/\r\n/g, '\n'); // không phụ thuộc kiểu xuống dòng
  const a = cur.indexOf(BEGIN), b = cur.indexOf(END);
  // chèn TRƯỚC khối viết tay NET-FIX-2 cuối tệp (khối viết tay – nút, nhãn, menu – phải thắng)
  const tailAt = cur.indexOf('/* ===== NET-FIX-2 (D-226');
  const next = a >= 0 && b >= 0 ? cur.slice(0, a) + css + cur.slice(b + END.length)
    : tailAt >= 0 ? cur.slice(0, tailAt) + css + '\n\n' + cur.slice(tailAt) : cur.replace(/\s*$/, '\n\n') + css + '\n';
  return { next, cur, n: out.length, crlf };
}

// ---------------- ② JS / TS: khai báo CSS trong chuỗi ----------------
const CSS_PROP = '(?:color|background(?:-color|-image)?|border(?:-(?:top|right|bottom|left))?(?:-color)?|outline(?:-color)?|box-shadow|accent-color|fill|stroke|text-decoration-color|caret-color|--[a-z0-9-]+)';
// prop:…#màu (không qua ngoặc nhọn, nháy, dấu chấm phẩy) – #màu chưa nằm trong var(--…,#màu)
const DECL_RE = new RegExp(`(^|[{;"'\`\\s(])(${CSS_PROP})\\s*:([^;{}"'\`]*?)(#(?:[0-9a-fA-F]{6}|[0-9a-fA-F]{3})\\b)`, 'gi');
const jsFiles = () => {
  const out = [];
  for (const d of ['core', 'modules', 'data']) { const p = path.join(ENGINE, d); if (fs.existsSync(p)) for (const f of fs.readdirSync(p)) if (f.endsWith('.js')) out.push(path.join(p, f)); }
  return out;
};
function fixJs(text) {
  let n = 0; let prev;
  do { prev = text; text = text.replace(DECL_RE, (m, lead, prop, mid, hx) => {
    if (/var\(--[a-z0-9-]+,\s*$/i.test(mid)) return m; // đã là dự phòng
    const t = target(prop.toLowerCase(), hx); if (!t) return m; n++; return `${lead}${prop}:${mid}var(${t},${hx})`; }); } while (text !== prev);
  return { text, n };
}

// ---------------- ③ bảng liệt kê (2.0) ----------------
const KEEP = [
  [/app\/portal\//, 'cổng bán lẻ – bảng màu riêng (D-226 h)'],
  [/app\/pages\/|assets\/scss\/|assets\/css\/style\.css/, 'trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng'],
  [/print|in-phieu|bao-cao-in|email|excel|xlsx/i, 'bản in / email / Excel (D-226 h)'],
];
function listAll() {
  const files = []; (function w(d) { for (const f of fs.readdirSync(d)) { const p = path.join(d, f); const s = fs.statSync(p);
    if (s.isDirectory()) { if (!/^(node_modules|fonts|icons|images|img|vendor)$/.test(f)) w(p); } else if (/\.(js|ts|css|html|scss)$/.test(f) && !/\.min\./.test(f)) files.push(p); } })(SRC);
  const rows = [];
  for (const f of files) {
    const rel = path.relative(REPO, f).replace(/\\/g, '/'); const lines = fs.readFileSync(f, 'utf8').split(/\r?\n/);
    lines.forEach((ln, i) => { for (const m of ln.matchAll(HEX_RE)) { if (!family(m[0])) continue;
      const before = ln.slice(0, m.index), ctx = ln.slice(Math.max(0, m.index - 60), m.index + 10);
      const pm = before.match(/([-a-z]+)\s*:\s*[^;{}"'`]*$/i); const prop = pm ? pm[1].toLowerCase() : '';
      let use = '', act = '', why = '';
      const keep = KEEP.find(([re]) => re.test(rel));
      if (keep) { act = 'Giữ'; why = keep[1]; use = prop || 'màu'; }
      else if (/var\(--[a-z0-9-]+,\s*$/i.test(before)) { act = 'Giữ'; why = 'giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net'; use = prop || 'dự phòng'; }
      else if (rel.endsWith('net.css')) { act = 'Đổi'; why = 'biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1)'; use = prop || 'biến'; }
      else if (rel.endsWith('app.css')) { act = 'Đổi'; why = 'ghi đè sinh trong net.css (app.css không sửa)'; use = prop; }
      else if (/clinic\.css|custom\.css/.test(rel)) { act = 'Đổi'; why = 'ghi đè viết tay trong net.css (màn Angular cũ)'; use = prop; }
      else if (/attendance-qr/.test(rel)) { act = 'Đổi'; why = 'biến --pri / --ink của trang chấm công QR (mã QR giữ đen trên trắng)'; use = prop || 'biến'; }
      else if (/index\.html$/.test(rel)) { act = 'Đổi'; why = 'theme-color thanh trình duyệt điện thoại'; use = 'theme-color'; }
      else if (prop && new RegExp(`^${CSS_PROP}$`, 'i').test(prop)) { act = 'Đổi'; why = 'khai báo CSS trong JS → var(--net-…,#cũ)'; use = prop; }
      else if (/(fill|stroke)=["']?$/.test(before.slice(-8)) || /<svg|<circle|<path|<rect|<line|<text/.test(ln.slice(Math.max(0, m.index - 200), m.index))) { act = 'Giữ'; why = 'thuộc tính SVG của biểu tượng / hình bản đồ'; use = 'svg'; }
      else if (/topText|, c: '#|c: p < 0|ink = cs\.color|const col = q =>/.test(ln)) { act = 'Giữ'; why = /const col/.test(ln) ? 'đường nối sơ đồ tổ chức (SVG)' : 'chữ / màu vẽ trên canvas biểu đồ (D-226 h)'; use = 'biểu đồ'; }
      else if (/fillStyle|ctx\.|color:\s*['"]?$|colors?\s*[:=]|COL\b|_C\s*=|DOT\s*=|values:|type:\s*'bar'|it\(/.test(ctx)) { act = 'Giữ'; why = 'màu biểu đồ / canvas (D-226 h)'; use = 'biểu đồ'; }
      else { act = 'Đổi'; why = 'màu trong biểu thức JS (dùng cho style nội tuyến) → sửa tay ở 2.2'; use = prop || 'style nội tuyến'; }
      rows.push({ file: rel, line: i + 1, color: m[0].toUpperCase(), use, act, why, ctx: ctx.replace(/\|/g, '\\|').replace(/`/g, "'").trim() });
    } });
  }
  return rows;
}

// ---------------- chạy ----------------
if (argv.includes('--list')) {
  const rows = listAll(); const out = path.resolve(REPO, arg('--out', 'docs/claude/NET_PALETTE.md'));
  const by = a => rows.filter(r => r.act === a).length;
  let md = `# NET_PALETTE – màu xanh rêu đậm / mực gần đen cũ trong mã giao diện (NET-FIX-2.0, D-226)\n\n> Sinh bởi \`node tools/ui-check/net-palette.mjs --list\` – không sửa tay. Phạm vi: mọi tệp .js .ts .css .html .scss trong \`app-delicare-client/src\` (trừ node_modules, phông, ảnh).\n\n`;
  md += `- Họ màu xét: giá trị bảng màu D-219 b (${Object.keys(OLD).map(k => '#' + k).join(', ')}) + mọi mã xanh lá / xanh rêu tối (sắc 60–160°, độ sáng < 36 %) + mực gần đen ánh xanh.\n`;
  md += `- Tổng ${rows.length} chỗ · Đổi ${by('Đổi')} · Giữ ${by('Giữ')} · Chưa xếp loại ${by('Xem')}\n\n`;
  const per = {}; for (const r of rows) { const k = r.file; (per[k] ||= { 'Đổi': 0, 'Giữ': 0, 'Xem': 0 })[r.act]++; }
  md += `## Theo tệp\n\n| Tệp | Đổi | Giữ | Chưa xếp |\n|---|---:|---:|---:|\n`;
  for (const [f, c] of Object.entries(per).sort((a, b) => (b[1]['Đổi'] + b[1]['Giữ']) - (a[1]['Đổi'] + a[1]['Giữ']))) md += `| \`${f.replace('app-delicare-client/src/', '')}\` | ${c['Đổi']} | ${c['Giữ']} | ${c['Xem']} |\n`;
  md += `\n## Từng chỗ\n\n| Tệp | Dòng | Màu | Dùng cho | Đổi / giữ | Lý do | Đoạn mã |\n|---|---:|---|---|---|---|---|\n`;
  for (const r of rows) md += `| \`${r.file.replace('app-delicare-client/src/', '')}\` | ${r.line} | ${r.color} | ${r.use} | ${r.act} | ${r.why} | \`${r.ctx.slice(0, 70)}\` |\n`;
  fs.writeFileSync(out, md); console.log(`${rows.length} chỗ (Đổi ${by('Đổi')} · Giữ ${by('Giữ')} · Xem ${by('Xem')}) → ${path.relative(REPO, out)}`);
}
// Quy tắc trạng thái của app.css (X.on / X.active / X:hover …) có màu chữ riêng nhưng bị net.css đè do
// «html.net body.dc-body X{color}» có độ ưu tiên cao hơn (vd nút đoạn đang chọn mất chữ trắng) → --check báo.
// Sửa: thêm quy tắc «html.net body.dc-body X.on{color:…}» (viết tay ở cuối net.css).
function shadowed() {
  const strip = c => c.replace(/\/\*[\s\S]*?\*\//g, '');
  const parse = c => { const o = []; const re = /([^{}]+)\{([^{}]*)\}/g; let m; while ((m = re.exec(strip(c)))) o.push({ sel: m[1].trim(), body: m[2] }); return o; };
  const colorOf = b => (b.match(/(?:^|;)\s*color\s*:([^;]+)/) || [])[1];
  const PFX = /^html\.net\s+body\.dc-body\s+/;
  const net = new Map(); for (const r of parse(fs.readFileSync(NET_FILE, 'utf8'))) { if (!colorOf(r.body)) continue; for (const s of r.sel.split(',').map(x => x.trim())) if (PFX.test(s)) net.set(s.replace(PFX, ''), 1); }
  const out = [];
  for (const r of parse(fs.readFileSync(path.join(CSS, 'app.css'), 'utf8'))) {
    if (!colorOf(r.body)) continue;
    for (const s of r.sel.split(',').map(x => x.trim())) {
      if (net.has(s)) continue;
      const base = s.replace(/(\.(on|active|sel|selected|cur|is-on|open|done|ok|err|warn|bad|good|act|today|now)|:(hover|focus|focus-visible|active|checked|disabled)|\[[^\]]+\])+$/, '');
      if (base !== s && net.has(base)) out.push(s);
    }
  }
  return out;
}
if (argv.includes('--write') || argv.includes('--check')) {
  const check = argv.includes('--check'); let bad = 0;
  const g = genAppCss();
  if (g.next !== g.cur) { if (check) { console.log('net.css: khối NET-FIX-2 cần sinh lại'); bad++; } else { fs.writeFileSync(NET_FILE, g.crlf ? g.next.replace(/\n/g, '\r\n') : g.next); console.log(`net.css: ${g.n} quy tắc ghi đè app.css`); } }
  for (const f of jsFiles()) { const t = fs.readFileSync(f, 'utf8'); const r = fixJs(t); if (!r.n) continue;
    if (check) { console.log(`${path.relative(REPO, f)}: ${r.n} chỗ còn màu cũ`); bad += r.n; } else { fs.writeFileSync(f, r.text); console.log(`${path.relative(REPO, f)}: đổi ${r.n} chỗ`); } }
  if (check) { const sh = shadowed(); for (const x of sh) console.log(`net.css đè màu chữ trạng thái của app.css: ${x}`); bad += sh.length;
    console.log(bad ? `Còn ${bad} chỗ` : 'Sạch: không còn màu cũ phải đổi, không đè màu trạng thái'); process.exit(bad ? 1 : 0); }
} else if (!argv.includes('--list')) { console.log('Dùng --list | --write | --check'); process.exit(2); }

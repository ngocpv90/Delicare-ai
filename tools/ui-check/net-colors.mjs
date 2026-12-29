// NET-1.2 (D-219 b, c): sinh phần ghi đè màu chữ nhạt của app.css vào net.css (giữa 2 dòng đánh dấu NET-1.2).
// Đọc assets/delicare/css/app.css, tìm mọi quy tắc có `color:` là mã màu nhạt (tỷ lệ < 4,5:1 trên nền nhạt #EFF5E5 – sẫm nhất trong các nền trắng / nhạt) hoặc màu chữ theo
// biến xanh / cam / xanh dương / đỏ của ứng dụng, rồi ghi `html.net body.dc-body <bộ chọn>{color:<màu đậm cùng sắc>}`.
// CHỈ đổi `color` – không đổi cỡ chữ, nền, viền, kích thước (D-219 c). Giữ nguyên @media bao ngoài, gom theo khối thành phần
// (theo chú thích /* ---------- … ---------- */ của app.css). Không sửa app.css. Quy tắc gốc có !important → bản ghi đè cũng có
// (ghi lý do ở chú thích khối). Bộ chọn có nền tối / chữ trên nền màu (nút, nhãn đặc) không xét ở đây – NET-1.1 viết tay.
//   node tools/ui-check/net-colors.mjs            # ghi vào net.css
//   node tools/ui-check/net-colors.mjs --check    # chỉ so: net.css còn khớp app.css không (thoát 1 nếu cần sinh lại)
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const REPO = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const CSS = path.join(REPO, 'app-delicare-client/src/assets/delicare/css');
const APP = fs.readFileSync(path.join(CSS, 'app.css'), 'utf8');
const NET_FILE = path.join(CSS, 'net.css');
const BEGIN = '/* ==== NET-1.2 – SINH BẰNG tools/ui-check/net-colors.mjs, KHÔNG SỬA TAY ==== */';
const END = '/* ==== HẾT NET-1.2 ==== */';

// ---- màu ----
const hex6 = h => { h = h.replace('#', ''); if (h.length === 3) h = h.split('').map(c => c + c).join(''); return h.toUpperCase(); };
const rgb = h => [0, 2, 4].map(i => parseInt(hex6(h).substr(i, 2), 16));
const lum = h => { const f = v => { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); }; const [r, g, b] = rgb(h); return 0.2126 * f(r) + 0.7152 * f(g) + 0.0722 * f(b); };
// So với nền nhạt sẫm nhất hay dùng (#EFF5E5 – xanh nhạt; nền trang #F6F8F4, đầu bảng #FBFCFA đều sáng hơn): đạt ở đây = đạt trên mọi nền nhạt.
const LIGHT_BG = '#EFF5E5';
const onWhite = h => (Math.max(lum(h), lum(LIGHT_BG)) + 0.05) / (Math.min(lum(h), lum(LIGHT_BG)) + 0.05);
// sắc của màu → màu đậm D-219 b (biến khai ở net.css, giá trị như D-219)
const hue = h => { const [r, g, b] = rgb(h).map(v => v / 255); const mx = Math.max(r, g, b), mn = Math.min(r, g, b), d = mx - mn; if (d < 0.09) return 'gray';
  let H = mx === r ? ((g - b) / d) % 6 : mx === g ? (b - r) / d + 2 : (r - g) / d + 4; H = (H * 60 + 360) % 360;
  if (H < 15 || H >= 330) return 'red'; if (H < 50) return 'orange'; if (H < 170) return 'green'; if (H < 260) return 'blue'; return 'gray'; };
const TO = { gray: 'var(--net-muted)', green: 'var(--net-green-t)', orange: 'var(--net-orange-t)', red: 'var(--net-red-t)', blue: 'var(--net-blue-t)' };
const VAR_TO = { '--green': 'green', '--green-dark': 'green', '--primary': 'green', '--primary-dark': 'green', '--orange': 'orange', '--secondary': 'orange', '--red': 'red', '--blue': 'blue' };

// ---- đọc app.css: quy tắc phẳng + @media (một cấp) ----
const src = APP.replace(/\/\*(?!\s*-{3,})[\s\S]*?\*\//g, m => ' '.repeat(m.length)); // bỏ chú thích thường, giữ chú thích khối "/* ---------- … */"
const out = []; // { group, media, sel, to, imp }
let group = 'Chung';
function walk(text, media) {
  let i = 0;
  while (i < text.length) {
    const g = text.slice(i).match(/^\s*\/\*\s*-{3,}\s*([^*]*?)\s*-*\s*\*\//);
    if (g) { group = g[1].trim() || group; i += g[0].length; continue; }
    const open = text.indexOf('{', i); if (open < 0) break;
    const head = text.slice(i, open).trim();
    // tìm ngoặc đóng tương ứng
    let depth = 1, j = open + 1; while (j < text.length && depth) { if (text[j] === '{') depth++; else if (text[j] === '}') depth--; j++; }
    const body = text.slice(open + 1, j - 1);
    if (/^@media/.test(head)) walk(body, head);
    else if (!/^@/.test(head) && head) {
      const m = body.match(/(?:^|;)\s*color\s*:\s*([^;!]+?)\s*(!important)?\s*(?:;|$)/);
      if (m) {
        const v = m[1].trim(); let to = null;
        const hx = v.match(/^#([0-9a-f]{3}|[0-9a-f]{6})$/i);
        if (hx && onWhite(v) < 4.5 && !/^#?F{3,6}$/i.test(hx[1])) to = TO[hue(v)];
        const vr = v.match(/^var\((--[a-z-]+)(?:,[^)]*)?\)$/i);
        if (vr && VAR_TO[vr[1]]) to = TO[VAR_TO[vr[1]]];
        // bỏ bộ chọn của chữ trên nền màu đặc (nút, nhãn đặc, nút trang đang chọn) – NET-1.1 viết tay
        const solidBg = /background(?:-color)?\s*:\s*(?:var\(--(?:green|primary|orange|secondary|red|blue)|#(?:91AF42|6F9131|F07825|D95C4F|4C83B6))/i.test(body);
        if (to && !solidBg) out.push({ group, media, sel: head.replace(/\s+/g, ' '), to, imp: !!m[2], from: v });
      }
    }
    i = j;
  }
}
walk(src, null);

// ---- ghi ----
const pre = s => s.split(',').map(x => x.trim()).filter(Boolean).map(x => /^(html|body|:root)\b/.test(x) ? null : `html.net body.dc-body ${x}`).filter(Boolean).join(',');
let css = `${BEGIN}\n/* ${out.length} quy tắc màu chữ của app.css có tỷ lệ < 4,5:1 (hoặc chữ dùng biến màu xanh / cam / đỏ / xanh dương) → màu đậm cùng sắc.\n   Chỉ đổi color. !important chỉ ở chỗ quy tắc gốc đã có !important (không thì bản ghi đè không thắng). */\n`;
let lastG = null, lastM = undefined; const lines = [];
const flush = () => { if (!lines.length) return; css += lastM ? `${lastM}{\n${lines.map(l => '  ' + l).join('\n')}\n}\n` : lines.join('\n') + '\n'; lines.length = 0; };
for (const r of out) {
  const s = pre(r.sel); if (!s) continue;
  if (r.group !== lastG) { flush(); css += `/* ${r.group} */\n`; lastG = r.group; lastM = undefined; }
  if (r.media !== lastM) { flush(); lastM = r.media; }
  lines.push(`${s}{color:${r.to}${r.imp ? '!important' : ''}}`);
}
flush();
css += END;

// so / ghi không phụ thuộc kiểu xuống dòng (máy Windows checkout CRLF) – ghi lại đúng kiểu của tệp
const raw = fs.existsSync(NET_FILE) ? fs.readFileSync(NET_FILE, 'utf8') : ''; const CRLF = raw.includes('\r\n');
const cur = raw.replace(/\r\n/g, '\n');
const a = cur.indexOf(BEGIN), b = cur.indexOf(END);
if (a < 0 || b < 0) { console.error('net.css chưa có 2 dòng đánh dấu NET-1.2'); process.exit(2); }
const next = cur.slice(0, a) + css + cur.slice(b + END.length);
if (process.argv.includes('--check')) { const ok = next === cur; console.log(ok ? 'net.css khớp app.css' : 'net.css cần sinh lại (node tools/ui-check/net-colors.mjs)'); process.exit(ok ? 0 : 1); }
fs.writeFileSync(NET_FILE, CRLF ? next.replace(/\n/g, '\r\n') : next);
console.log(`Ghi ${out.length} quy tắc vào ${path.relative(REPO, NET_FILE)}`);

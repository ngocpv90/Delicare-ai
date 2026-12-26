// NET-1.5 (D-219 f): màu ghi thẳng trong JS (style nội tuyến + CSS viết trong chuỗi JS) → biến NET.
//   Chỉ đổi chỗ DƯỚI CHUẨN: chữ < 4,5:1 trên nền cùng quy tắc (không khai nền = trắng), hoặc nền màu dưới chữ trắng < 4,5:1.
//   Viết thành var(--net-…,#cũ): biến --net-* chỉ khai dưới html.net (net.css) → tắt lớp `net` là về đúng mã màu cũ từng chỗ.
//   Không đụng: màu đã đạt, viền, màu trong cấu hình biểu đồ (Chart.js – chuỗi '#…' trong đối tượng JS, không phải `color:#…`).
//
//   node tools/ui-check/net-jscolors.mjs --lane A|B|C|core [--write]   # liệt kê (mặc định) / ghi
//   node tools/ui-check/net-jscolors.mjs --check                       # cả 4 làn: còn chỗ dưới chuẩn → mã thoát 1 (test)
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const REPO = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const JS = path.join(REPO, 'app-delicare-client/src/assets/delicare/js');
const argv = process.argv.slice(2);
const arg = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };

// Làn (ROADMAP NET-1.5): mỗi làn chỉ sửa tệp của mình; core/* do phiên điều phối.
export const LANES = {
  A: ['kho-issue-form', 'kho-today', 'kho-work', 'kitchen-today', 'plan-days', 'production', 'purchase-plan', 'purchase-slip', 'waste', 'kho-docs',
    'label-queue', 'lot-tag', 'purchase-slip-edit', 'purchase-weekly', 'prep', 'transfer', 'stock-disposal', 'batch-material', 'store-request', 'kstore',
    'kho', 'kho-stock', 'receive', 'master-import'],
  B: ['log-dispatch', 'log-plan', 'log-today', 'log-trip', 'acc-ui', 'acc', 'logistics'],
  C: ['sales', 'customer360', 'supplier360', 'detail360', 'my-tasks', 'explorer', 'hr-shift', 'hr-request', 'hr-attendance', 'qc-shift', 'qc-clean', 'qc-temp',
    'qc-review', 'qc', 'help', 'account-create', 'admin', 'ai', 'rpt', 'retail', 'employee360', 'menu', 'orderweek', 'home', 'home-mobile', 'approval', 'dashboard'],
  core: ['../core/app.js', '../core/ui.js'],
};
const fileOf = n => path.join(JS, 'modules', n.endsWith('.js') ? n : n + '.js');

// ---- màu ----
const hex = h => { h = h.replace('#', ''); if (h.length === 3 || h.length === 4) h = [...h.slice(0, 3)].map(c => c + c).join(''); return [0, 2, 4].map(i => parseInt(h.slice(i, i + 2), 16)); };
const lum = ([r, g, b]) => { const f = v => { v /= 255; return v <= .03928 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4; }; return .2126 * f(r) + .7152 * f(g) + .0722 * f(b); };
export const ratio = (a, b) => { const x = lum(hex(a)), y = lum(hex(b)); return (Math.max(x, y) + .05) / (Math.min(x, y) + .05); };
const hsl = ([r, g, b]) => { r /= 255; g /= 255; b /= 255; const mx = Math.max(r, g, b), mn = Math.min(r, g, b), l = (mx + mn) / 2, d = mx - mn;
  if (!d) return [0, 0, l]; const s = d / (1 - Math.abs(2 * l - 1)); let h = mx === r ? ((g - b) / d) % 6 : mx === g ? (b - r) / d + 2 : (r - g) / d + 4; h *= 60; if (h < 0) h += 360; return [h, s, l]; };
// vai trò màu → biến NET (giá trị ở net.css, khối 1)
// Giá trị theo D-226 (NET-FIX-2) – chỉ để test đối chiếu net.css; dự phòng trong JS vẫn là mã màu cũ từng chỗ
export const ROLE = { muted: ['--net-muted', '#616C78'], green: ['--net-green-t', '#3D7420'], orange: ['--net-orange-t', '#A9520A'], red: ['--net-red-t', '#C2382D'],
  blue: ['--net-blue-t', '#2F6DB0'], purple: ['--net-purple-t', '#6B4FB3'], ink: ['--net-ink-strong', '#1F2937'] };
const BG_ROLE = { muted: ['--net-muted', '#616C78'], green: ['--net-btn', '#468524'], orange: ['--net-orange', '#C2560C'], red: ['--net-red-t', '#C2382D'],
  blue: ['--net-blue-t', '#2F6DB0'], purple: ['--net-purple-t', '#6B4FB3'], ink: ['--net-ink-strong', '#1F2937'] };
const role = h => { const [hu, s] = hsl(hex(h)); if (s < .18) return 'muted'; if (hu < 18 || hu >= 335) return 'red'; if (hu < 52) return 'orange'; if (hu < 165) return 'green'; if (hu < 255) return 'blue'; return 'purple'; };
const WHITE = /^(#fff|#ffffff|#fffffe|white)$/i;

// nhóm khai báo chứa vị trí i: từ sau ký tự mở gần nhất ({ " ' `) tới ký tự đóng gần nhất (} " ' `)
function group(src, i) {
  let a = i; while (a > 0 && !'{"\'`};'.includes(src[a - 1]) && i - a < 600) a--;
  // lùi qua ';' để lấy cả khai báo trước trong cùng quy tắc
  let a2 = a; while (a2 > 0 && !'{"\'`}'.includes(src[a2 - 1]) && i - a2 < 800) a2--;
  let b = i; while (b < src.length && !'}"\'`'.includes(src[b]) && b - i < 800) b++;
  return src.slice(a2, b);
}
const RE = /(^|[^-\w])(color|background-color|background)\s*:\s*(#[0-9a-fA-F]{3,8})\b/g;

export function scan(src) {
  const edits = [];
  for (const m of src.matchAll(RE)) {
    const at = m.index + m[1].length, prop = m[2], val = m[3];
    if (/var\([^)]*$/.test(src.slice(Math.max(0, at - 40), at))) continue; // đã là var(…, #cũ)
    if (val.length === 9 || val.length === 5) continue; // có độ trong suốt – bỏ
    const g = group(src, at);
    const bgM = /(?:^|[^-\w])background(?:-color)?\s*:\s*(#[0-9a-fA-F]{3,6})\b/.exec(g);
    const fgM = /(?:^|[^-\w])color\s*:\s*(#[0-9a-fA-F]{3,6}|white)\b/i.exec(g);
    if (prop === 'color') {
      if (WHITE.test(val)) continue;
      const bg = bgM ? bgM[1] : '#FFFFFF';
      if (lum(hex(val)) > .45) continue; // chữ sáng – nằm trên nền tối (không đo được ở đây)
      const r0 = ratio(val, bg); if (r0 >= 4.5) continue;
      let [v, nv] = ROLE[role(val)]; if (ratio(nv, bg) < 4.5) [v, nv] = ROLE.ink;
      edits.push({ at, len: m[0].length - m[1].length, from: val, to: `${prop}:var(${v},${val})`, r0: +r0.toFixed(2), r1: +ratio(nv, bg).toFixed(2), why: `chữ trên ${bg}` });
    } else {
      if (!fgM || !WHITE.test(fgM[1]) && fgM[1].toLowerCase() !== 'white') continue; // nền chỉ đổi khi chữ trên nó là trắng
      const r0 = ratio('#FFFFFF', val); if (r0 >= 4.5) continue;
      const [v, nv] = BG_ROLE[role(val)];
      edits.push({ at, len: m[0].length - m[1].length, from: val, to: `${prop}:var(${v},${val})`, r0: +r0.toFixed(2), r1: +ratio('#FFFFFF', nv).toFixed(2), why: 'nền dưới chữ trắng' });
    }
  }
  // chữ dùng biến màu thương hiệu / trạng thái cũ (#91AF42, #F07825, #D64545… < 4,5:1 trên trắng) → biến NET, biến cũ làm dự phòng
  const VROLE = { red: 'red', green: 'green', 'green-dark': 'green', 'primary-d': 'green', 'primary-dark': 'green', primary: 'green', orange: 'orange', secondary: 'orange', blue: 'blue' };
  for (const m of src.matchAll(/(^|[^-\w])color\s*:\s*(var\(--([a-z-]+)(?:,\s*#[0-9a-fA-F]{3,6})?\))/g)) {
    const r = VROLE[m[3]]; if (!r) continue;
    const at = m.index + m[1].length, len = m[0].length - m[1].length;
    edits.push({ at, len, from: m[2], to: `color:var(${ROLE[r][0]},${m[2]})`, r0: '-', r1: +ratio(ROLE[r][1], '#FFFFFF').toFixed(2), why: 'chữ dùng biến màu cũ' });
  }
  return edits;
}
export function apply(src, edits) { let out = src; for (const e of [...edits].sort((a, b) => b.at - a.at)) out = out.slice(0, e.at) + e.to + out.slice(e.at + e.len); return out; }

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const check = argv.includes('--check'), write = argv.includes('--write');
  const lanes = check ? Object.keys(LANES) : [arg('--lane', 'A')];
  let total = 0;
  for (const ln of lanes) for (const n of LANES[ln]) {
    const f = fileOf(n); if (!fs.existsSync(f)) continue;
    const src = fs.readFileSync(f, 'utf8'); const ed = scan(src); if (!ed.length) continue;
    total += ed.length;
    console.log(`${ln} ${path.relative(JS, f)}: ${ed.length}`);
    if (!check) for (const e of ed) console.log(`   ${e.from} ${e.r0} → ${e.to} ${e.r1} (${e.why})`);
    if (write) fs.writeFileSync(f, apply(src, ed));
  }
  // tệp có màu nhưng không thuộc làn nào → báo để gán làn
  const all = new Set(Object.values(LANES).flat().map(n => path.resolve(fileOf(n))));
  for (const f of fs.readdirSync(path.join(JS, 'modules')).filter(x => x.endsWith('.js'))) {
    const p = path.resolve(path.join(JS, 'modules', f)); if (all.has(p)) continue;
    const ed = scan(fs.readFileSync(p, 'utf8')); if (ed.length) { total += ed.length; console.log(`(chưa gán làn) modules/${f}: ${ed.length}`); }
  }
  console.log(`Tổng: ${total} chỗ dưới chuẩn${write ? ' – đã ghi' : ''}`);
  if (check && total) process.exit(1);
}

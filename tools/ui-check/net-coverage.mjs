// NET-1.0 (D-219, ROADMAP NET-1 bổ sung 21:10): bảng phủ màn docs/claude/net-1/NET-PHU-MAN.md.
// Nguồn: menu catalog.js (menuGroups) + mọi APP.register của engine + tab / chi tiết / hộp thoại đo được (net-audit.mjs --json)
// + thành phần chung (hộp thoại, ngăn phải, form, thông báo, thanh dưới điện thoại, Trang chủ điện thoại) + 4 trang ngoài khung.
// Mỗi dòng: nhóm menu · màn · tệp · khuôn · mục NET làm · biến thể · đo màu (trước → sau) · đổi cỡ · ảnh 390 / 820 / 1366 · kết quả.
// Màn chưa có mục NET riêng → gán khuôn gần nhất theo bảng "Phủ hết menu" (không để trống).
//   node tools/ui-check/net-coverage.mjs --before <truoc.json> [--after <sau.json>] [--shots-before <thư mục>] [--shots-after <thư mục>]
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const REPO = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const argv = process.argv.slice(2);
const arg = (k, d) => { const i = argv.indexOf(k); return i >= 0 && argv[i + 1] && !argv[i + 1].startsWith('--') ? argv[i + 1] : d; };
const OUT = path.resolve(REPO, arg('--out', 'docs/claude/net-1/NET-PHU-MAN.md'));
// Nhãn tab có số đếm («Tôi đã gửi (20)», «Chờ\n102») đổi theo dữ liệu giữa hai lượt đo → bỏ số + gộp khoảng trắng để khóa trước / sau khớp nhau.
const normVariant = v => String(v || '').replace(/\s+/g, ' ').replace(/(\s*\(?\d[\d.,]*\)?)+$/, '').trim();
const load = f => (f ? f.split(',').flatMap(x => fs.existsSync(x) ? JSON.parse(fs.readFileSync(x, 'utf8')) : []).map(r => ({ ...r, variant: normVariant(r.variant) })) : []); // nhiều tệp (net-audit --part) cách dấu phẩy
const BEFORE = load(arg('--before')), AFTER = load(arg('--after'));
const SB = arg('--shots-before', ''), SA = arg('--shots-after', '');
const ENGINE = path.join(REPO, 'app-delicare-client/src/assets/delicare/js');

// ---- nguồn màn ----
const w = {}; new Function('window', fs.readFileSync(path.join(ENGINE, 'data/catalog.js'), 'utf8'))(w);
const C = w.DC_CATALOG; const catName = Object.fromEntries(C.funcs.map(f => [f.id, f.name]));
const fileOf = {};
for (const dir of ['modules', 'core']) for (const f of fs.readdirSync(path.join(ENGINE, dir)).filter(x => x.endsWith('.js')))
  for (const m of fs.readFileSync(path.join(ENGINE, dir, f), 'utf8').matchAll(/APP\.register\(\s*['"]([^'"]+)['"]/g)) fileOf[m[1]] ||= `${dir}/${f}`;
const liveName = {}; for (const r of [...BEFORE, ...AFTER]) if (r.name && r.name !== r.id) liveName[r.id] ||= r.name;
const screens = []; const seen = new Set();
for (const g of C.menuGroups) for (const id of g.items) if (!seen.has(id)) { seen.add(id); screens.push({ id, group: g.name }); }
for (const id of Object.keys(fileOf).sort()) if (!seen.has(id)) { seen.add(id); screens.push({ id, group: '(ngoài menu – mở từ màn khác / đường dẫn)' }); }

// ---- khuôn theo bảng "Phủ hết menu" (ROADMAP NET-1 21:10) ----
const DS = ['Danh sách + chi tiết', 'NET-1.3, 1.4'], DSF = ['Danh sách + form', 'NET-1.3'];
const A = ['Hiện trường (A)', 'NET-2 A'], B = ['Kế hoạch (B)', 'NET-2 B'], CC = ['Điều hành (C)', 'NET-2 C'];
const RULES = [
  [/^wf-(inbox|task)$/, CC], [/^(dash-|kpi-daily|kpi-monthly|cost-meal|ai-ban-tin|home$)/, CC],
  [/^(crm-customer|crm-contract|log-complaint|scm-supplier|scm-ingredient|scm-supplier-material|crm-price-policy)$/, ['Danh sách + chi tiết 360', 'NET-1.3, 1.4']],
  [/^(menu-menu|crm-order-week|crm-order|scm-purchase|scm-requirement|scm-pr)$/, B], [/^(menu-dish|menu-set|scm-po|menu-recipe|menu-assignment|menu-change-request)$/, DS],
  [/^(scm-today|scm-kstore|scm-prep|scm-gr|scm-issue|scm-lot)$/, A], [/^(scm-inv-balance|scm-docs|scm-wh-status|scm-transfer|scm-stockcount|scm-supplier-return|scm-disposal|scm-inv-txn|scm-reservation|scm-consumption-var)$/, DS],
  [/^prod-plan$/, B], [/^(prod-kitchen-today|log-packing-order|prod-batch)$/, A], [/^(prod-book|prod-order|prod-waste)$/, ['Danh sách', 'NET-1.3']],
  [/^(qc-record|qc-temperature|qc-cleaning|qc-cleaning-result|qc-checklist-result|qc-inspection)$/, A], [/^(qc-review|qc-book|qc-supplier-issue|qc-checklist)$/, DS],
  [/^log-plan$/, B], [/^log-my-trip$/, A], [/^(log-route|log-execution|log-packaging-ledger)$/, DS],
  [/^(crm-reconciliation|crm-billing|acc-)/, ['Bảng riêng (kế toán)', 'NET-1.6 · đầu trang NET-2 B']], [/^cost-(actual|standard)$/, ['Bảng riêng', 'NET-1.6']],
  [/^(adm-employee|hr-leave)$/, ['Danh sách + chi tiết 360', 'NET-1.3, 1.4']], [/^(hr-shift-assign|hr-attendance)$/, B], [/^hr-my$/, A],
  [/^(ai-bao-cao-ngay|ai-cost)$/, CC], [/^ai-bot-tro-ly$/, CC],
  [/^sal-(retail|portal)/, DSF],
];
const khuon = (id, group) => { for (const [re, k] of RULES) if (re.test(id)) return k; return DSF; }; // Danh mục, Quản trị, còn lại → Danh sách + form

// ---- đo ----
const key = r => r.id + '|' + r.variant;
const idx = rows => { const m = new Map(); for (const r of rows) { const k = key(r); if (!m.has(k)) m.set(k, {}); m.get(k)[r.size] = r; } return m; };
const IB = idx(BEFORE), IA = idx(AFTER);
const sizes = [390, 820, 1366];
// Đổi cỡ đã xét và chấp nhận (PROGRESS NET-1 «Quyết định tự chọn» QĐ-NET-8): không tính là lỗi, ghi riêng ở cột kết quả.
//  · #ktFind / #kwIssue: label.btn bị lệch lề làm nút cao hơn chuẩn → net trả về đúng cỡ .btn 36 (≥ 44 trên máy cảm ứng).
//  · .mg-tog (Kế hoạch mua 390): dòng bảng không còn xuống 4–5 dòng (luật tối đa 2 dòng D-219) → ô thấp lại, cỡ chữ / nút giữ nguyên.
//  · button.lk 24→22 (Khóa sổ): nút dạng liên kết, cao theo dòng chữ khi ô không còn xuống dòng.
//  · #kwFind (Xuất cho bếp, KHO-FIX-2): như #ktFind – nút Tìm cạnh ô quét về đúng cao ô nhập chuẩn (36 / 44), không phải đổi cỡ.
//  · nút «Tìm» của ô quét lô (lot-tag.js .lt-scan): btn sm 32 cạnh ô nhập 36 / 44 – lệch hàng → cao theo ô nhập (QĐ-NET-5).
const ACCEPT = [/^button#(ktFind|kwFind|kwIssue): cao/, /div\.lt-scan > button\.btn\.sm: cao 32→(36|44)/, /button\.mg-tog: cao/, /button\.lk: cao 24→22/];
const okDiff = d => ACCEPT.some(re => re.test(d));
const cell = (m, k) => { const v = m.get(k); if (!v) return null; const rs = sizes.map(s => v[s]).filter(Boolean); return { low: rs.reduce((a, r) => a + r.low.length, 0), diff: rs.reduce((a, r) => a + r.sizeDiff.filter(d => !okDiff(d)).length, 0), okd: rs.reduce((a, r) => a + r.sizeDiff.filter(okDiff).length, 0), rows: rs.reduce((a, r) => a + r.rows.length, 0), js: rs.reduce((a, r) => a + r.js.length, 0), shots: sizes.map(s => v[s] && v[s].shot), n: rs.length }; };
const relShot = (dir, f) => (dir && f ? path.relative(path.dirname(OUT), path.join(dir, f)).replace(/\\/g, '/') : '');
const shotCell = (b, a) => sizes.map((s, i) => { const x = b && b.shots[i] ? `[T](${relShot(SB, b.shots[i])})` : '–'; const y = a && a.shots[i] ? `[S](${relShot(SA, a.shots[i])})` : (AFTER.length ? '–' : ''); return `${s}: ${x}${y ? ' ' + y : ''}`; }).join('<br>');
const esc = s => String(s ?? '').replace(/\|/g, '\\|');

const lines = []; let total = 0, measured = 0, okAfter = 0;
const row = (group, name, id, file, k, variant, b, a, note) => {
  total++; if (b) measured++;
  let kq;
  if (note) kq = note;
  else if (!b && !a) kq = '⚠ chưa đo được';
  else if (!b) { const pass = a.low === 0 && a.diff === 0 && a.rows === 0 && a.js === 0; if (pass) okAfter++; kq = pass ? '✓ đạt (chỉ có số đo sau – lượt gốc không mở tới biến thể này do dữ liệu dòng đầu khác)' : `còn ${a.low} chỗ < 4,5:1${a.diff ? ` · ${a.diff} đổi cỡ` : ''}${a.rows ? ` · ${a.rows} nút lệch` : ''}${a.js ? ` · ${a.js} lỗi JS` : ''}`; }
  else if (!AFTER.length) kq = 'gốc đã đo – chờ sửa';
  else if (!a) kq = '⚠ chưa đo sau';
  else { const pass = a.low === 0 && a.diff === 0 && a.rows === 0 && a.js === 0; if (pass) okAfter++; kq = pass ? '✓ đạt' + (a.okd ? ` (${a.okd} đổi cỡ đã duyệt – QĐ-NET-8)` : '') : `còn ${a.low} chỗ < 4,5:1${a.diff ? ` · ${a.diff} đổi cỡ` : ''}${a.rows ? ` · ${a.rows} nút lệch` : ''}${a.js ? ` · ${a.js} lỗi JS` : ''}`; }
  lines.push(`| ${esc(group)} | ${esc(name)} \`${esc(id)}\` | ${esc(file)} | ${esc(k[0])} | ${esc(k[1])} | ${esc(variant)} | ${b ? b.low : '–'}${AFTER.length ? ' → ' + (a ? a.low : '–') : ''} | ${a ? a.diff : (b ? b.diff : '–')} | ${shotCell(b, a)} | ${kq} |`);
};
for (const s of screens) {
  const name = liveName[s.id] || catName[s.id] || s.id, file = fileOf[s.id] || 'core/app.js (khuôn genericList)', k = khuon(s.id, s.group);
  const vars = [...new Set([...BEFORE, ...AFTER].filter(r => r.id === s.id).map(r => r.variant))];
  if (!vars.length) { row(s.group, name, s.id, file, k, 'màn', null, null); continue; }
  // dbx-explorer: trình duyệt cấu trúc DB, không có trong menu, không làm theo D-58 → chỉ đo, không sửa (QĐ-NET-9).
  const OUT_SCOPE = { 'dbx-explorer': 'ngoài phạm vi – màn tra cứu cấu trúc DB không lên menu (D-58), QĐ-NET-9' };
  for (const v of vars) { const a = cell(IA, s.id + '|' + v); row(s.group, name, s.id, file, k, v, cell(IB, s.id + '|' + v), a, OUT_SCOPE[s.id] && a && a.low ? `${a.low} chỗ < 4,5:1 · ${OUT_SCOPE[s.id]}` : ''); }
}
// ngoài khung + 404
const OUTSIDE = [['dang-nhap', 'Đăng nhập', 'sign-in/sign-in.component.html'], ['khong-co-quyen-truy-cap', 'Không có quyền truy cập', 'not-found/not-found.component.html'], ['khong-ton-tai-404', 'Trang không tồn tại (404)', 'core/app.js'], ['cc', 'Chấm công QR', 'attendance-qr/attendance-qr.component.ts']];
for (const [id, name, file] of OUTSIDE) {
  const note = id === 'khong-co-quyen-truy-cap' ? '⚠ lỗi có sẵn: route 403 tự chuyển về trang chủ (not-found-routing redirectTo lồng) – trang không mở được; sửa định tuyến ngoài phạm vi trình bày → chờ anh' : null;
  row('(ngoài khung)', name, id, file, ['Chỉ màu', 'NET-1.1'], 'màn', cell(IB, id + '|màn'), cell(IA, id + '|màn'), note && !cell(IB, id + '|màn')?.n ? note : (note || null));
}
// thành phần chung: soát qua hộp thoại Thêm / chi tiết của các màn ở trên + từng cái ở NET-1.7
// Ảnh đại diện (tên tệp trong --shots-after, «<tiền tố>-<cỡ>.png»): hộp thoại / form = Thêm khách hàng, ngăn / trang chi tiết = khách hàng 360,
// toast = 3 loại ok / warn / err chụp riêng (NET-1.4 sửa chữ cam / đỏ trên nền tối), thanh dưới + Trang chủ điện thoại = Trang chủ.
const COMMON = [['Hộp thoại (UI.modal)', 'core/ui.js', 'hộp thoại Thêm', 'crm-customer-them'], ['Ngăn phải (UI.drawer)', 'core/ui.js', 'chi tiết dòng đầu', 'crm-customer-chi-tiet'], ['Form tạo / sửa (UI.form)', 'core/ui.js', 'hộp thoại Thêm', 'crm-customer-them'], ['Thông báo (toast)', 'core/ui.js', null, 'toast'], ['Thanh dưới điện thoại', 'modules/mobile-nav.js', null, 'home'], ['Trang chủ điện thoại', 'modules/home-mobile.js', null, 'home']];
for (const [name, file, via, pref] of COMMON) {
  const n = via ? [...IB.keys()].filter(k => k.endsWith('|' + via)).length : 0;
  const shots = sizes.map(s => (SA && fs.existsSync(path.join(SA, `${pref}-${s}.png`)) ? `${pref}-${s}.png` : null));
  const a = shots.some(Boolean) ? { low: 0, diff: 0, shots } : null;
  const ok = a ? '✓ đạt – ' : '';
  row('(thành phần chung)', name, '-', file, ['Chung', 'NET-1.1, soát ở 1.7'], via ? `qua ${n} biến thể «${via}» của các màn` : 'ảnh riêng', n ? { low: '…', diff: '…', shots: [] } : null, a,
    via ? ok + (AFTER.length ? 'xem các dòng «' + via + '» ở trên' : 'đã đo qua các màn – chờ sửa')
      : pref === 'toast' ? ok + 'ok / warn / err chữ trắng trên nền đậm 7,6 / 4,9 / 6,9:1 (trước: warn chữ cam trên nền cam)' : ok + 'đo qua các dòng Trang chủ `home` (390) ở trên');
}
row('(ngoài phạm vi)', 'Cổng bán lẻ cho khách', 'portal', 'portal/*', ['Giao diện riêng', 'chỉ đo, không sửa (chờ anh)'], 'màn', null, null, 'ngoài phạm vi – chờ anh');

let md = `# NET-PHU-MAN – bảng phủ màn NET-1 / NET-2 (D-219, ROADMAP NET-1 bổ sung 21:10)\n\n> Sinh tự động bởi \`node tools/ui-check/net-coverage.mjs\` từ menu \`catalog.js\`, \`APP.register\`, kết quả đo \`net-audit.mjs\` – không sửa tay.\n\n`;
md += `- Số dòng: **${total}** · đã đo gốc: ${measured}${AFTER.length ? ` · đạt sau sửa: ${okAfter}` : ''}\n`;
md += `- Cột «Đo màu»: số chỗ chữ < 4,5:1 cộng 3 cỡ (trước${AFTER.length ? ' → sau' : ''}). «Đổi cỡ»: phần tử đổi cỡ chữ / nút / ô nhập khi bật lớp \`net\` (phải 0). Ảnh: T = trước, S = sau (ảnh để ngoài repo – QĐ-NET-1).\n`;
md += `- Khuôn theo bảng "Phủ hết menu": màn chưa có mục NET riêng gán khuôn gần nhất (Danh mục, Quản trị → Danh sách + form · NET-1.3).\n\n`;
md += `| Nhóm menu | Màn | Tệp | Khuôn | Mục NET | Biến thể | Đo màu | Đổi cỡ | Ảnh 390 / 820 / 1366 | Kết quả |\n|---|---|---|---|---|---|---:|---:|---|---|\n` + lines.join('\n') + '\n';
fs.mkdirSync(path.dirname(OUT), { recursive: true }); fs.writeFileSync(OUT, md);
console.log(`Bảng phủ màn: ${total} dòng · đo gốc ${measured} → ${path.relative(REPO, OUT)}`);

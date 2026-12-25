// NET-1.5 (D-219 f): test bộ đổi màu JS → biến NET.
//   node --test tools/ui-check/net-jscolors.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { scan, apply, ratio, LANES, ROLE } from './net-jscolors.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const JS = path.join(here, '../../app-delicare-client/src/assets/delicare/js');
const NET = fs.readFileSync(path.join(here, '../../app-delicare-client/src/assets/delicare/css/net.css'), 'utf8');

test('chữ dưới chuẩn → biến NET, mã cũ làm dự phòng (tắt net = như cũ)', () => {
  const src = `.a{font-size:12px;color:#9AA391}<span style="color:#e0533d">x</span>`;
  const out = apply(src, scan(src));
  assert.equal(out, `.a{font-size:12px;color:var(--net-muted,#9AA391)}<span style="color:var(--net-red-t,#e0533d)">x</span>`);
});
test('màu đã đạt, viền, màu biểu đồ trong đối tượng JS: không đổi', () => {
  const src = `.b{color:#263238;border-color:#91AF42}{ borderColor: '#91AF42', color: '#F07825' }`;
  assert.equal(scan(src).length, 0);
});
test('nền dưới chữ trắng < 4,5:1 → nền nút NET; nền nhạt dưới chữ đậm giữ', () => {
  const src = `.c{background:#91AF42;color:#fff}.d{background:#EFF5E5;color:#3F5A17}`;
  assert.equal(apply(src, scan(src)), `.c{background:var(--net-btn,#91AF42);color:#fff}.d{background:#EFF5E5;color:#3F5A17}`);
});
test('chữ dùng biến màu cũ → biến NET, biến cũ làm dự phòng', () => {
  const src = `<b style="color:var(--red,#D64545)">!</b>`;
  assert.equal(apply(src, scan(src)), `<b style="color:var(--net-red-t,var(--red,#D64545))">!</b>`);
});
test('đã đổi rồi thì không đổi lần 2', () => {
  const src = `.a{color:var(--net-muted,#9AA391)}`;
  assert.equal(scan(src).length, 0);
});
test('mọi biến đích đạt ≥ 4,5:1 trên trắng và đều khai trong net.css', () => {
  for (const [v, c] of Object.values(ROLE)) { assert.ok(ratio(c, '#FFFFFF') >= 4.5, v); assert.ok(NET.includes(v + ':' + c), v + ' chưa khai trong net.css'); }
});
test('toàn bộ module: 0 chỗ màu dưới chuẩn còn lại (NET-1.5)', () => {
  let left = [];
  for (const f of fs.readdirSync(path.join(JS, 'modules')).filter(x => x.endsWith('.js')).map(x => path.join(JS, 'modules', x)).concat(LANES.core.map(x => path.join(JS, 'modules', x)))) {
    const n = scan(fs.readFileSync(f, 'utf8')).length; if (n) left.push(path.basename(f) + ':' + n);
  }
  assert.deepEqual(left, []);
});

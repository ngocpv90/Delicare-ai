// KHT-FIX-1.4 (d): kiểm cú pháp mọi tệp JS của engine giao diện (app-delicare-client/src/assets/delicare/js) bằng `node --check`.
// ng build không biên dịch các tệp này (nạp nguyên văn qua angular.json) → lỗi cú pháp chỉ lộ ra khi mở màn. Chạy: node tools/ui-check/js-syntax.mjs
import fs from 'fs';
import path from 'path';
import { spawnSync } from 'child_process';
import { fileURLToPath } from 'url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../app-delicare-client/src/assets/delicare/js');
const files = [];
const walk = d => fs.readdirSync(d, { withFileTypes: true }).forEach(e => {
  const p = path.join(d, e.name);
  if (e.isDirectory()) walk(p); else if (/\.(m?js|cjs)$/.test(e.name)) files.push(p);
});
walk(root);
let bad = 0;
for (const f of files) {
  const r = spawnSync(process.execPath, ['--check', f], { encoding: 'utf8' });
  if (r.status !== 0) { bad++; console.error('✗ ' + path.relative(root, f) + '\n' + (r.stderr || '').split('\n').slice(0, 6).join('\n')); }
}
console.log(`${files.length} tệp JS engine · ${bad} lỗi cú pháp`);
process.exit(bad ? 1 : 0);

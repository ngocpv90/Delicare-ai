#!/usr/bin/env node
// XNK-1.8 (D-218): dựng NGÀY THỬ cho tools/uat/xnk-1-e2e.mjs – chạy bản cắt của docs/api-tests/full-flow.http (tới hết 9.2 Phát hành) qua seed-demo,
// đổi 3 chỗ để ngày thử có đủ tình huống của 10 kịch bản (không sửa full-flow.http, không chèn SQL):
//   1. Rau cải (cần sơ chế, máy chủ tự tạo mã đã sơ chế) tạo TRƯỚC công thức; công thức Bò kho thêm 3 kg rau cải ĐÃ SƠ CHẾ / 100 suất
//      → kế hoạch có hàng sơ chế (kịch bản ②): cần 30, tồn sau 8b = 27 → thiếu 3 khi ra lệnh.
//   2. Bỏ 7.5 (nhận gạo định kỳ 50 kg) → gạo thiếu 50 khi ra lệnh = "ra lệnh lúc chưa có hàng" (kịch bản ①, ③, ④).
//      Hạn dùng rau cải 180 ngày (lô sơ chế lập hôm nay phải còn hạn tới ngày thử ở xa).
//   3. Dừng sau 9.2 (chưa nấu, chưa xuất).
//   node tools/uat/xnk-1-seed.mjs --day 2027-04-27 --key XD27 [--base http://localhost:5125] [--password <admin>]
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, '..', '..');
const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 && process.argv[i + 1] ? process.argv[i + 1] : d; };
const DAY = arg('--day'), KEY = arg('--key'), BASE = arg('--base', 'http://localhost:5125');
const PASS = arg('--password', process.env.DC_PASS || 'admin');
if (!DAY || !KEY) { console.error('Cần --day YYYY-MM-DD và --key <mã>'); process.exit(2); }

let src = fs.readFileSync(path.join(repo, 'docs', 'api-tests', 'full-flow.http'), 'utf8').replace(/\r\n/g, '\n');
const cut = (s, from, to) => { const a = s.indexOf(from), b = s.indexOf(to, a + 1); if (a < 0 || b < 0) throw new Error('Không thấy mốc: ' + (a < 0 ? from : to)); return [s.slice(0, a), s.slice(a, b), s.slice(b)]; };

// 3. Dừng sau 9.2 Phát hành (trước 9.3).
src = src.slice(0, src.indexOf('### 9.3 '));
// 2. Bỏ 7.5.
{ const [a, , c] = cut(src, '### 7.5 ', '### 7.6 '); src = a + c; }
// 1. Rau cải lên trước công thức Bò kho + dòng công thức mã đã sơ chế.
{
  const [a, rc, c] = cut(src, '### 8b.1 ', '### 8b.2 ');
  src = a + c;
  const [x, y, z] = cut(src, '### 0.6 ', '### 0.7 ');
  // Hạn dùng 180 ngày (bản gốc 3): ngày thử ở xa (2027-04) – lô sơ chế lập hôm nay hạn hôm nay + 3 sẽ hết hạn trước ngày ăn, không giữ chỗ được.
  const prep = rc.replace('ShelfLifeDays=3&', 'ShelfLifeDays=180&') + '###\n@rcPrepId = {{rc.response.body.listData[processState=PREPPED].id}}\n\n';
  const line = '###\nPOST {{base}}/api/RecipeLine/Insert\nAuthorization: Bearer {{token}}\nContent-Type: application/x-www-form-urlencoded\n\n'
    + 'RecipeId={{recipeBeefId}}&IngredientId={{rcPrepId}}&Quantity=3&UnitId={{kgId}}&SequenceNo=2\n\n';
  const at = y.indexOf('###\nPOST {{base}}/api/Recipe/Submit');
  if (at < 0) throw new Error('Không thấy Recipe/Submit của 0.6');
  src = x + prep + y.slice(0, at) + line + y.slice(at) + z;
}

const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'xnk1-seed-'));
const file = path.join(tmp, 'xnk-1-seed.http');
fs.writeFileSync(file, src);
const r = spawnSync(process.execPath, [path.join(repo, 'tools', 'seed-demo', 'seed-demo.mjs'), '--base', BASE, '--password', PASS, '--key', KEY, '--day', DAY, '--file', file, '--out', tmp], { stdio: 'inherit' });
fs.rmSync(file);
console.log(`Kết quả chi tiết: ${tmp}`);
process.exit(r.status ?? 1);

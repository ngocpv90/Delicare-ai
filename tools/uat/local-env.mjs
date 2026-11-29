// UAT-PREP-1.2 (D-147 b): nạp tools/uat/uat.local.env (KEY=VALUE, .gitignore – KHÔNG commit) vào process.env khi biến đó đang trống.
// Dùng cho UAT_PASSWORD của các tài khoản uat.* trên DB dev. Không in giá trị ra màn hình.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const file = path.join(path.dirname(fileURLToPath(import.meta.url)), 'uat.local.env');
if (fs.existsSync(file)) {
  for (const line of fs.readFileSync(file, 'utf8').split(/\r?\n/)) {
    const m = /^\s*([A-Z0-9_]+)\s*=\s*(.*?)\s*$/.exec(line);
    if (!m || line.trim().startsWith('#')) continue;
    const v = m[2].replace(/^(['"])(.*)\1$/, '$2');
    if (!process.env[m[1]]) process.env[m[1]] = v;
  }
}

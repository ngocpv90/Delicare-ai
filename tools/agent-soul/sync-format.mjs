// AI-26.2 (D-153 f): chép quy ước xưng hô + định dạng câu trả lời (app-delicare-agents/ANSWER_FORMAT.md) vào SOUL.md của mọi agent,
// giữa 2 dấu <!-- D-153:dinh-dang --> … <!-- /D-153:dinh-dang --> (đặt trước mục "Kho tài liệu", không có thì cuối tệp). Chạy lại không đổi gì.
//   node tools/agent-soul/sync-format.mjs
import fs from 'node:fs'; import path from 'node:path'; import { fileURLToPath } from 'node:url';
const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..', 'app-delicare-agents');
const block = fs.readFileSync(path.join(ROOT, 'ANSWER_FORMAT.md'), 'utf8').replace(/\r\n/g, '\n').trim();
const A = '<!-- D-153:dinh-dang -->', B = '<!-- /D-153:dinh-dang -->';
let changed = 0;
for (const d of fs.readdirSync(ROOT).filter(x => /^[A-Z]{2,10}$/.test(x))) {
  const p = path.join(ROOT, d, 'SOUL.md'); if (!fs.existsSync(p)) continue;
  const raw = fs.readFileSync(p, 'utf8'), crlf = raw.includes('\r\n');
  let s = raw.replace(/\r\n/g, '\n');
  const wrapped = `${A}\n${block}\n${B}\n`;
  if (s.includes(A)) s = s.replace(new RegExp(`${A}[\s\S]*?${B}\n?`), wrapped);
  else { const i = s.indexOf('\n## Kho tài liệu'); s = i >= 0 ? s.slice(0, i + 1) + wrapped + '\n' + s.slice(i + 1) : s.replace(/\n*$/, '\n\n') + wrapped; }
  if (crlf) s = s.replace(/\n/g, '\r\n');
  if (s !== raw) { fs.writeFileSync(p, s); changed++; }
}
console.log('SOUL.md cập nhật:', changed);

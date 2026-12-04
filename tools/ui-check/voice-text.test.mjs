// AI-27 (D-160 d, b): test bộ lọc chữ đọc to + chia câu + ghép chữ tạm / chốt của modules/voice.js (DCVOICE).
//   node --test tools/ui-check/voice-text.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
createRequire(import.meta.url)(path.join(here, '../../app-delicare-client/src/assets/delicare/js/modules/voice.js'));
const V = globalThis.DCVOICE;

test('đọc to: chỉ phần chữ chính', () => {
  const md = [
    '## ⚠ 2 mẻ còn thiếu nguyên liệu',
    '```kpi',
    'Mẻ thiếu | 2',
    '```',
    '- **ME-012-2** Thịt kho trứng: thiếu 2,8 kg thịt heo',
    '- ME-015-1 Canh chua: chưa xuất 1,2 kg me',
    '',
    '| Mẻ | Thiếu |',
    '|---|---|',
    '| ME-012-2 | 2,8 kg |',
    'Xem [màn Mẻ nấu](#/quan-tri/prod-batch) hoặc https://x.vn/a.',
    '```sources',
    'Mẻ nấu · cập nhật 21:56',
    '```',
    '```followups',
    'Mẻ nào đi muộn?',
    '```',
  ].join('\n');
  const s = V.speechText(md);
  assert.equal(s, '2 mẻ còn thiếu nguyên liệu. ME-012-2 Thịt kho trứng: thiếu 2,8 kg thịt heo. ME-015-1 Canh chua: chưa xuất 1,2 kg me. Xem màn Mẻ nấu hoặc.');
  assert.ok(!/[|*#`⚠📎]/u.test(s));
  assert.equal(V.speechText('```callout warn\nchi tiết kỹ thuật'), '', 'khối chưa đóng bỏ hết');
  assert.equal(V.speechText('Tồn *gạo* là __120 kg__ ✅'), 'Tồn gạo là 120 kg.');
  assert.equal(V.speechText(''), '');
});

test('chia câu ≤ max, gộp câu ngắn', () => {
  const p = V.sentences('Có. Hôm nay 3 mẻ đã xong, 2 mẻ đang nấu! ' + 'Rất dài, '.repeat(40) + 'hết.', 120);
  assert.ok(p.every(x => x.length <= 121), JSON.stringify(p));
  assert.equal(p[0], 'Có. Hôm nay 3 mẻ đã xong, 2 mẻ đang nấu!');
  assert.equal(p.join(' ').replace(/\s+/g, ' '), ('Có. Hôm nay 3 mẻ đã xong, 2 mẻ đang nấu! ' + 'Rất dài, '.repeat(40) + 'hết.').trim());
  assert.deepEqual(V.sentences(''), []);
});

test('ghép chữ đã gõ + chữ chốt + chữ tạm', () => {
  assert.equal(V.merge('', 'hôm nay mẻ nào', ' còn thiếu'), 'hôm nay mẻ nào còn thiếu');
  assert.equal(V.merge('Kho khô:', 'tồn gạo', ''), 'Kho khô: tồn gạo');
  assert.equal(V.merge('Kho khô: ', 'tồn gạo', ''), 'Kho khô: tồn gạo');
  assert.equal(V.merge('giữ nguyên', '', '  '), 'giữ nguyên');
});

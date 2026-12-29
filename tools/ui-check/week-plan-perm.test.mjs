// KHT-FIX-2: Kế hoạch tuần không gọi Order/GetWeeks (quyền xem crm-order) với vai chỉ có Kế hoạch tuần (QA, Bếp) → không 403.
//   node --test tools/ui-check/week-plan-perm.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const src = fs.readFileSync(path.join(here, '../../app-delicare-client/src/assets/delicare/js/modules/week-plan.js'), 'utf8');

test('Order/GetWeeks chỉ gọi qua loadOwnerWeeks, và loadOwnerWeeks chỉ chạy khi có quyền crm-order', () => {
  const calls = src.split("'Order/GetWeeks'").length - 1;
  assert.equal(calls, 1, 'chỉ một chỗ gọi Order/GetWeeks');
  const fn = src.indexOf('function loadOwnerWeeks()');
  const call = src.indexOf("'Order/GetWeeks'");
  assert.ok(fn > 0 && call > fn && call - fn < 300, 'Order/GetWeeks nằm trong loadOwnerWeeks');
  assert.match(src, /const canOrd = !!Store\.perm\('crm-order'\)\.access;/);
  const uses = [...src.matchAll(/loadOwnerWeeks\(\)/g)].map(m => m.index).filter(i => i !== fn + 'function '.length);
  assert.ok(uses.length >= 1, 'có chỗ gọi loadOwnerWeeks');
  for (const i of uses) assert.match(src.slice(src.lastIndexOf('\n', i), i), /if \(canOrd && /, 'gọi loadOwnerWeeks phải sau kiểm canOrd');
});

test('cột Đã phục vụ chỉ có khi có quyền crm-order', () => {
  assert.match(src, /concat\(canOrd \? \[\{ k: 'dv', label: 'Đã phục vụ'/);
});

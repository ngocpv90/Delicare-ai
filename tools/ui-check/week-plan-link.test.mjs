// KHT-GO-2 / KHT-ALL U28: địa chỉ cũ Thực đơn tuần / Đăng ký suất tuần → Kế hoạch tuần đúng tuần, đúng bước (core/app.js – APP.weekPlanLink).
//   node --test tools/ui-check/week-plan-link.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const src = fs.readFileSync(path.join(here, '../../app-delicare-client/src/assets/delicare/js/core/app.js'), 'utf8');
const start = src.indexOf('APP.weekPlanLink = (id, p) => {');
const end = src.indexOf('\n  };', start);
assert.ok(start > 0 && end > start, 'không tìm thấy APP.weekPlanLink trong app.js');
const addDays = (ymd, n) => { const d = new Date(ymd + 'T00:00:00Z'); d.setUTCDate(d.getUTCDate() + n); return d.toISOString().slice(0, 10); };
const make = today => new Function('U', 'Store', 'const APP = {};\n' + src.slice(start, end) + '\n  };\nreturn APP.weekPlanLink;')({ addDays }, { ctx: { date: today } });

test('Thực đơn tuần → bước 1 / bước 4 Theo menu', () => {
  const L = make('2027-10-02');
  assert.equal(L('menu-menu', {}), 'week-plan');
  assert.equal(L('menu-menu', { week: '2027-10-11' }), 'week-plan?week=2027-10-11&step=1');
  assert.equal(L('menu-menu', { week: '2027-10-11', tab: 'chg' }), 'week-plan?week=2027-10-11&step=1&tab=chg');
  assert.equal(L('menu-menu', { week: '2027-10-11', tab: 'margin' }), 'week-plan?week=2027-10-11&step=4&t=menu&tab=margin');
});

test('Đăng ký suất tuần → bước 2 / bước 4 Nguyên liệu, tab không phân biệt hoa thường', () => {
  const L = make('2027-10-02');
  assert.equal(L('crm-order-week', {}), 'week-plan');
  assert.equal(L('crm-order-week', { week: '2027-10-11' }), 'week-plan?week=2027-10-11&step=2');
  assert.equal(L('crm-order-week', { week: '2027-10-11', loc: 'X' }), 'week-plan?week=2027-10-11&step=2&loc=X');
  assert.equal(L('crm-order-week', { week: '2027-10-11', tab: 'NL' }), 'week-plan?week=2027-10-11&step=4&t=nl&tab=NL');
  // Nhu cầu nguyên liệu của phiếu mua (PurchaseSlipRules.NeedWeekLink) gửi tab=nl
  assert.equal(L('crm-order-week', { week: '2027-10-11', tab: 'nl' }), 'week-plan?week=2027-10-11&step=4&t=nl&tab=NL');
  assert.equal(L('crm-order-week', { week: '2027-10-11', tab: 'all' }), 'week-plan?week=2027-10-11&step=2');
});

test('thiếu tuần mà có tab → tuần sau như màn cũ (nextMonday)', () => {
  assert.equal(make('2027-10-02')('crm-order-week', { tab: 'nl' }), 'week-plan?week=2027-10-04&step=4&t=nl&tab=NL'); // thứ Bảy
  assert.equal(make('2027-10-04')('crm-order-week', { tab: 'nl' }), 'week-plan?week=2027-10-11&step=4&t=nl&tab=NL'); // thứ Hai
  assert.equal(make('2027-10-10')('crm-order-week', { tab: 'NEED' }), 'week-plan?week=2027-10-11&step=2&tab=NEED'); // Chủ nhật
});

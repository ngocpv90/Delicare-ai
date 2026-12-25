// DKT-4 (D-211 p): danh sách Đăng ký suất tuần – tuần cập nhật gần nhất trước, cùng giờ thì lập gần nhất trước; tuần sau chưa lưu số đứng đầu. Chỉ đọc.
//   UAT_PASSWORD=… UAT_API=http://localhost:5125 node tools/uat/order-week-sort.mjs [--fe http://localhost:4200] [--out <thư mục ảnh>]
import fs from 'node:fs';
import path from 'node:path';
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';
const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const FE = arg('--fe', 'http://localhost:4200'), OUT = arg('--out', null), PASS = process.env.UAT_PASSWORD;
if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const API = (process.env.UAT_API || 'http://localhost:5125').replace(/\/+$/, '') + '/api';
let fail = 0; const ok = (c, m) => { if (!c) fail++; console.log(`${c ? 'ĐẠT' : 'LỖI'}  ${m}`); };
const day = v => String(v).slice(0, 10);
const weeks = async (tok, q) => (await (await fetch(API + '/Order/GetWeeks?' + q, { headers: { Authorization: 'Bearer ' + tok } })).json()).data;
const b = await launch({ fe: FE });
try {
  for (const user of ['uat.sal-sales', 'uat.sal-head', 'uat.coo']) {
    const tok = (await (await fetch(API + '/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: user, passWord: PASS }) })).json()).data?.token;
    const full = await weeks(tok, 'PageSize=500&Mine=true'), rows = full.listData, first = await weeks(tok, 'PageSize=10&Mine=true');
    const bad = rows.findIndex((r, i) => { const p = rows[i - 1]; if (!p) return false; if (!p.updatedAt) return false; return !r.updatedAt || r.updatedAt > p.updatedAt || (r.updatedAt === p.updatedAt && r.createdAt > p.createdAt); });
    ok(rows.length > 1 && bad < 0, `${user}: API ${rows.length} tuần đúng thứ tự cập nhật → lập${bad >= 0 ? ' – sai ở dòng ' + (bad + 1) : ''}`);
    ok(first.listData.every((r, i) => r.weekStart === rows[i].weekStart), `${user}: 10 tuần tải trước = 10 tuần đầu danh sách đủ`);
    await b.login(user, PASS);
    for (const [w, h] of [[1440, 900], [390, 844]]) {
      await b.size(w, h); await b.go('crm-order-week'); await b.waitFor(`document.querySelectorAll('#owlBody tbody tr[data-row]').length > 0`, 20000); await sleep(800); await b.settle(1000);
      const ui = await b.js(`[...document.querySelectorAll('#owlBody tbody tr[data-row]')].map(r=>r.dataset.row)`);
      ok(ui.length > 0 && ui.every((x, i) => x === day(rows[i].weekStart)), `${user} ${w}: ${ui.length} dòng đầu giao diện khớp API (${ui.slice(0, 4).join(', ')}…)`);
      if (OUT) { fs.mkdirSync(OUT, { recursive: true }); await b.shot(path.join(OUT, `sap-xep-${user}-${w}.png`)); }
    }
  }
} finally { await b.close(); }
console.log(fail ? `${fail} LỖI` : 'ĐẠT HẾT'); process.exit(fail ? 1 : 0);

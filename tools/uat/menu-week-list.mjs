// MENU-SET-6 (D-209): Thực đơn tuần = danh sách các tuần → chi tiết; tra soát tuần đã qua (đọc cả Hết hiệu lực, chỉ xem) – không ghi dữ liệu.
//   UAT_PASSWORD=… node tools/uat/menu-week-list.mjs [--out <thư mục ảnh>] [--mockup <đường dẫn mockup index.html>] [--fe http://localhost:4200]
// 3 vai (NV kinh doanh · COO · Bếp trưởng): #/menu-menu ra danh sách 4 tab; tìm tên món → đúng tuần + cột Khớp tìm; tab Đã qua → mở tuần đã qua
// (đủ ô, dải "chỉ xem", không có nút sửa) → ‹ n / N › → ‹ Danh sách giữ tab + tìm; ?week= mở thẳng chi tiết. Chụp 1366 + 390 (danh sách + chi tiết tuần đã qua).
import fs from 'node:fs';
import path from 'node:path';
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const OUT = arg('--out', null), FE = arg('--fe', 'http://localhost:4200'), MOCK = arg('--mockup', null);
const PASS = process.env.UAT_PASSWORD; if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const API = (process.env.UAT_API || 'http://localhost:5125').replace(/\/+$/, '') + '/api';
const USERS = [['uat.sal-sales', 'NV kinh doanh'], ['uat.coo', 'COO'], ['uat.ops-kit-head', 'Bếp trưởng']];

let fail = 0; const ok = (c, m) => { if (!c) fail++; console.log(`${c ? 'ĐẠT' : 'LỖI'}  ${m}`); };
const shot = async (b, name) => { if (OUT) { fs.mkdirSync(OUT, { recursive: true }); await b.shot(path.join(OUT, name)); } };

// Dữ liệu chuẩn bị: một tuần đã qua có ô + tên món của ô đầu tiên (để tìm).
const tok = (await (await fetch(API + '/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: USERS[0][0], passWord: PASS }) })).json()).data?.token;
const weeks = (await (await fetch(API + '/Menu/GetWeeks?PageSize=500', { headers: { Authorization: 'Bearer ' + tok } })).json()).data;
const past = (weeks.listData || []).find(r => r.isPast && (r.listCell || []).length);
if (!past) { console.error('DB dev chưa có tuần đã qua có thực đơn'); process.exit(2); }
const pastId = past.weekStart.slice(0, 10), dish = past.listCell[0].listDish[0];
const fold = s => s.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
console.log(`Tuần đã qua dùng thử: ${pastId} (${past.weekStateName}) · tìm món "${dish}" (gõ không dấu "${fold(dish)}")`);

const b = await launch({ fe: FE });
try {
  for (const [user, role] of USERS) {
    await b.login(user, PASS);
    for (const [w, h, tag] of [[1366, 900, '1366'], [390, 844, '390']]) {
      if (user !== USERS[0][0] && tag === '390') continue; // 390 chụp / kiểm với vai lập; vai khác kiểm 1366
      await b.size(w, h);
      await b.go('menu-menu'); await sleep(1500); await b.settle(800);
      const L = await b.js(`(()=>({detail:!!document.querySelector('.mws-card'),tabs:[...document.querySelectorAll('[data-dltabs] [data-dltab]')].map(t=>t.innerText.replace(/\\s+/g,' ').trim()),rows:document.querySelectorAll('#mwlBody tbody tr[data-row]').length,newBtn:!!document.querySelector('#mwlNew'),hash:location.hash}))()`);
      ok(!L.detail && L.tabs.length === 4 && L.rows > 0 && /Tất cả/.test(L.tabs[0]) && /Đang lập/.test(L.tabs[1]) && /Đang áp dụng/.test(L.tabs[2]) && /Đã qua/.test(L.tabs[3]),
        `${tag} ${role}: #/menu-menu = danh sách tuần · tab ${L.tabs.join(' | ')} · ${L.rows} dòng · nút Lập tuần: ${L.newBtn}`);
      if (tag === '1366') await shot(b, `danh-sach-${user}-1366.png`);
      // Tìm món (không dấu) → tuần đã qua có món đó + cột Khớp tìm.
      await b.js(`(()=>{const q=document.querySelector('#mwlBody [data-q]');q.value=${JSON.stringify(fold(dish))};q.dispatchEvent(new Event('input',{bubbles:true}))})()`); await sleep(500);
      const S = await b.js(`(()=>{const th=[...document.querySelectorAll('#mwlBody thead th')].map(x=>x.innerText.trim());const rows=[...document.querySelectorAll('#mwlBody tbody tr[data-row]')];const i=th.findIndex(x=>/Khớp tìm/.test(x));
        const r=rows.find(x=>x.dataset.row===${JSON.stringify(pastId)});return {col:i>=0,n:rows.length,has:!!r,match:r&&i>=0?r.cells[i].innerText.trim():''}})()`);
      ok(S.col && S.has && S.match.endsWith(': ' + dish), `${tag} ${role}: tìm "${fold(dish)}" → ${S.n} tuần, có tuần ${pastId}, Khớp tìm "${S.match}"`);
      if (tag === '390') await shot(b, `danh-sach-tim-${user}-390.png`);
      // Tab Đã qua → mở tuần đã qua.
      await b.js(`document.querySelector('[data-dltabs] [data-dltab="past"]').click()`); await sleep(400);
      await b.js(`(()=>{const r=[...document.querySelectorAll('#mwlBody tbody tr[data-row]')].find(x=>x.dataset.row===${JSON.stringify(pastId)});r.querySelector('td:nth-child(2)').click()})()`);
      await sleep(1500); await b.settle(1000);
      const D = await b.js(`(()=>({hash:location.hash,cells:document.querySelectorAll('.mws-desk .mws-cell:not(.empty)').length,past:/Tuần đã qua – chỉ xem/.test(document.body.innerText),nn:(document.querySelector('.mws-nn')||{}).innerText||'',
        edit:[...document.querySelectorAll('#content button')].filter(x=>/Gửi duyệt|Gợi ý cả tuần|Xóa trắng|Nhập từ Excel/.test(x.innerText)).length}))()`);
      // Bấm một ô: chỉ xem món / công thức, không có nút Đổi món.
      await b.js(`document.querySelector('.mws-desk .mws-cell:not(.empty), .mws-cards .mws-cell:not(.empty)') && [...document.querySelectorAll('.mws-cell:not(.empty)')].find(x=>x.getBoundingClientRect().height>0).click()`); await sleep(700);
      D.click = await b.js(`(()=>{const m=document.querySelector('.modal.show');return m?m.querySelectorAll('[data-chg]').length:-1})()`); await b.closeModals();
      ok(D.hash.includes('week=' + pastId) && D.cells === past.filledCells && D.past && D.edit === 0 && D.click === 0 && /\d+ \/ \d+/.test(D.nn.replace(/\s+/g, ' ')),
        `${tag} ${role}: chi tiết tuần đã qua ${pastId} – ${D.cells} ô có menu (danh sách ${past.filledCells}), dải chỉ xem: ${D.past}, nút sửa: ${D.edit}, nút Đổi món trong ô: ${D.click}, ${D.nn.replace(/\s+/g, ' ').trim()}`);
      await shot(b, `chi-tiet-tuan-da-qua-${user}-${tag}.png`);
      // ‹ Danh sách → giữ tab Đã qua + tìm.
      await b.js(`document.querySelector('[data-mwback]').click()`); await sleep(1800); await b.settle(800);
      const B = await b.js(`(()=>({list:!!document.querySelector('#mwlBody'),tab:(document.querySelector('[data-dltabs] .tab.active')||{}).innerText||'',q:(document.querySelector('#mwlBody [data-q]')||{}).value||''}))()`);
      ok(B.list && /Đã qua/.test(B.tab) && B.q === fold(dish), `${tag} ${role}: ‹ Danh sách → về danh sách, tab "${B.tab.replace(/\s+/g, ' ').trim()}", ô tìm giữ "${B.q}"`);
      await b.js(`(()=>{const x=document.querySelector('#mwlBody [data-qx]');x&&x.click()})()`); await sleep(300);
    }
    // ?week= cũ mở thẳng chi tiết (Việc của tôi, chuông…).
    await b.size(1366, 900);
    await b.go('menu-menu?week=' + pastId); await sleep(1200);
    const W = await b.js(`({detail:!!document.querySelector('.mws-card'),list:!!document.querySelector('#mwlBody')})`);
    ok(W.detail && !W.list, `${role}: #/menu-menu?week=${pastId} mở thẳng chi tiết`);
    const d = b.drain(); ok(!d.js.length && !d.http.length, `${role}: không lỗi JS / máy chủ${d.js.length ? ' · JS: ' + d.js.join(' | ') : ''}${d.http.length ? ' · HTTP: ' + d.http.join(' | ') : ''}`);
  }
  // Ảnh mockup cạnh màn thật (danh sách + chi tiết tuần đã qua).
  if (MOCK && OUT) {
    const url = 'file:///' + path.resolve(MOCK).replace(/\\/g, '/');
    for (const [w, h, tag] of [[1366, 900, '1366'], [390, 844, '390']]) {
      await b.size(w, h); await b.navigate(url); await sleep(800);
      await shot(b, `mockup-danh-sach-${tag}.png`);
      await b.js(`(()=>{const t=document.querySelector('[data-tab="past"]');t&&t.click();const r=document.querySelector('tr[data-open]');r&&r.click()})()`); await sleep(500);
      await shot(b, `mockup-chi-tiet-tuan-da-qua-${tag}.png`);
    }
  }
} finally { b.close(); }
console.log(`== menu-week-list: ${fail ? 'LỖI ' + fail : 'ĐẠT'}`);
process.exit(fail ? 1 : 0);

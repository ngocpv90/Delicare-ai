// DKT-3 (D-211): Đăng ký suất tuần = danh sách các tuần → chi tiết tuần (ma trận theo BỮA, mỗi bữa giá riêng); tuần đã qua chỉ xem.
//   UAT_PASSWORD=… node tools/uat/order-week-list.mjs [--out <thư mục ảnh>] [--mockup <mockup bản 2 index.html>] [--fe http://localhost:4200]
// 3 vai (NV kinh doanh · Trưởng KD · COO): #/crm-order-week = danh sách 4 tab; tìm tên khách → tuần có khách + cột Khớp tìm; tab Đã qua → mở tuần đã qua
// (nhãn Đã qua, không ô sửa, cột Đã giao) → ‹ n / N › → ‹ Danh sách giữ tab + tìm; ?week= mở thẳng chi tiết; dải 4 ô.
// NV kinh doanh thêm: sửa 1 ô bữa × ngày (SaveWeek listMealTotal) rồi trả lại số cũ; ô đã qua giờ chốt ngày → Đơn hàng theo ngày đúng ngày + điểm giao;
// Đơn hàng theo ngày "Xem cả tuần" → chi tiết tuần lọc điểm giao; "Lập tuần" (DKT-5: hộp chọn tuần như Thực đơn tuần) mở tuần chưa có số mà không ghi gì.
import fs from 'node:fs';
import path from 'node:path';
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const OUT = arg('--out', null), FE = arg('--fe', 'http://localhost:4200'), MOCK = arg('--mockup', null);
const PASS = process.env.UAT_PASSWORD; if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const API = (process.env.UAT_API || 'http://localhost:5125').replace(/\/+$/, '') + '/api';
const USERS = [['uat.sal-sales', 'NV kinh doanh'], ['uat.sal-head', 'Trưởng KD'], ['uat.coo', 'COO']];

let fail = 0; const ok = (c, m) => { if (!c) fail++; console.log(`${c ? 'ĐẠT' : 'LỖI'}  ${m}`); };
const shot = async (b, name) => { if (OUT) { fs.mkdirSync(OUT, { recursive: true }); await b.shot(path.join(OUT, name)); } };
const login = async u => (await (await fetch(API + '/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: u, passWord: PASS }) })).json()).data?.token;
const get = async (tok, url) => (await (await fetch(API + url, { headers: { Authorization: 'Bearer ' + tok } })).json()).data;
const fold = s => s.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
const body = s => s.replace(/\s+/g, ' ').trim();

// Dữ liệu chuẩn bị (vai NV kinh doanh – mặc định "Khách tôi phụ trách"): tuần sau, tuần đã chốt, tuần đã qua có số + tên một khách của tuần đã qua.
const tokS = await login(USERS[0][0]);
const me = await get(tokS, '/Order/GetWeeks?PageSize=500');
const L0 = (await get(tokS, '/Order/GetWeeks?PageSize=500' + (me.meIsOwner ? '&OwnerId=' + me.meId : ''))).listData || [];
const day = v => String(v).slice(0, 10);
const nextId = day(me.nextWeek), past = L0.find(r => r.weekState === 'PAST' && r.totalWeek > 0), closed = L0.find(r => r.weekState === 'CLOSED');
if (!past) { console.error('DB dev chưa có tuần đã qua có số đăng ký (khách của uat.sal-sales)'); process.exit(2); }
const pastId = day(past.weekStart), closedId = closed ? day(closed.weekStart) : null, cus = (past.listPoint.find(p => p.total > 0) || past.listPoint[0]).customerName;
console.log(`Tuần sau ${nextId} · tuần đã chốt ${closedId || '–'} · tuần đã qua ${pastId} (${past.totalWeek} suất) · tìm khách "${cus}" (gõ không dấu)`);

const b = await launch({ fe: FE });
try {
  for (const [user, role] of USERS) {
    await b.login(user, PASS);
    for (const [w, h, tag] of [[1366, 900, '1366'], [390, 844, '390']]) {
      if (user !== USERS[0][0] && tag === '390') continue; // 390 kiểm với vai lập; vai khác kiểm 1366
      await b.size(w, h);
      await b.go('crm-order-week'); await b.waitFor(`document.querySelectorAll('#owlBody tbody tr[data-row]').length > 0 && !(document.querySelector('#owlMore')||{}).innerText`, 30000); await sleep(800); await b.settle(1000);
      const L = await b.js(`(()=>({detail:!!document.querySelector('#owTop'),tabs:[...document.querySelectorAll('[data-dltabs] [data-dltab]')].map(t=>t.innerText.replace(/\\s+/g,' ').trim()),rows:document.querySelectorAll('#owlBody tbody tr[data-row]').length,
        next:!!document.querySelector('#owlNew, #owlNext'),other:false,nextTxt:(document.querySelector('#owlNew, #owlNext')||{}).innerText||'',own:(document.querySelector('#owlOwner')||{}).value}))()`);
      ok(!L.detail && L.tabs.length === 4 && L.rows > 0 && /Tất cả/.test(L.tabs[0]) && /Đang lập/.test(L.tabs[1]) && /Đã chốt/.test(L.tabs[2]) && /Đã qua/.test(L.tabs[3]) && L.next,
        `${tag} ${role}: #/crm-order-week = danh sách tuần · tab ${L.tabs.join(' | ')} · ${L.rows} dòng · nút "${body(L.nextTxt)}" · phạm vi: ${L.own ? 'khách tôi phụ trách' : 'mọi khách'}`);
      await shot(b, `danh-sach-${user}-${tag}.png`);
      // Tìm khách (không dấu) → có tuần đã qua + cột Khớp tìm.
      await b.js(`(()=>{const q=document.querySelector('#owlBody [data-q]');q.value=${JSON.stringify(fold(cus))};q.dispatchEvent(new Event("input",{bubbles:true}))})()`); await sleep(1200);
      const S = await b.js(`(()=>{const th=[...document.querySelectorAll('#owlBody thead th')].map(x=>x.innerText.trim());const rows=[...document.querySelectorAll('#owlBody tbody tr[data-row]')];const i=th.findIndex(x=>/Khớp tìm/.test(x));
        const r=rows.find(x=>x.dataset.row===${JSON.stringify(pastId)});return {col:i>=0,n:rows.length,has:!!r,match:r&&i>=0?r.cells[i].innerText.trim():''}})()`);
      ok(S.col && S.has && /điểm giao/.test(S.match), `${tag} ${role}: tìm "${fold(cus)}" → ${S.n} tuần, có tuần ${pastId}, Khớp tìm "${body(S.match)}"`);
      // Tab Đã qua → mở tuần đã qua.
      await b.js(`document.querySelector('[data-dltabs] [data-dltab="past"]').click()`); await sleep(400);
      await b.js(`(()=>{const r=[...document.querySelectorAll('#owlBody tbody tr[data-row]')].find(x=>x.dataset.row===${JSON.stringify(pastId)});r.querySelector('td:nth-child(2)').click()})()`);
      await sleep(2500); await b.settle(1000);
      const D = await b.js(`(()=>({hash:location.hash,st:(document.querySelector('#owSt')||{}).innerText||'',ed:document.querySelectorAll('[data-owe]').length,deliv:[...document.querySelectorAll('.ow5-table thead th')].some(x=>/Đã giao/.test(x.innerText)),
        nn:(document.querySelector('#owTop')||{}).innerText||'',kpi:document.querySelectorAll('#owBand .kpi').length,btn:[...document.querySelectorAll('.page-heading button, .heading-actions button')].map(x=>x.innerText.trim()).filter(Boolean)}))()`);
      ok(D.hash.includes('week=' + pastId) && /Đã qua/.test(D.st) && D.ed === 0 && (tag === '390' || D.deliv) && D.kpi === 4 && /\d+ \/ \d+/.test(D.nn),
        `${tag} ${role}: chi tiết tuần đã qua ${pastId} – nhãn "${body(D.st)}", ô sửa: ${D.ed}, cột Đã giao: ${D.deliv}, dải ${D.kpi} ô, ${body(D.nn).replace('‹ Danh sách', '').trim()}, nút: ${D.btn.join(' · ')}`);
      if (user === USERS[0][0]) await shot(b, `chi-tiet-tuan-da-qua-${tag}.png`);
      // ‹ Danh sách → giữ tab Đã qua + tìm.
      await b.js(`document.querySelector('[data-owlb]').click()`); await sleep(2500); await b.settle(800);
      const B = await b.js(`(()=>({list:!!document.querySelector('#owlBody'),tab:(document.querySelector('[data-dltabs] .tab.active')||{}).innerText||'',q:(document.querySelector('#owlBody [data-q]')||{}).value||''}))()`);
      ok(B.list && /Đã qua/.test(B.tab) && B.q === fold(cus), `${tag} ${role}: ‹ Danh sách → về danh sách, tab "${body(B.tab)}", ô tìm giữ "${B.q}"`);
      await b.js(`(()=>{const x=document.querySelector('#owlBody [data-qx]');x&&x.click()})()`); await sleep(300);
      // ?week= tuần sau mở thẳng chi tiết (Việc của tôi, Đơn hàng theo ngày…).
      await b.go('crm-order-week?week=' + nextId); await sleep(2500); await b.settle(1000);
      const W = await b.js(`(()=>({detail:!!document.querySelector('#owTop'),list:!!document.querySelector('#owlBody'),st:(document.querySelector('#owSt')||{}).innerText||'',ed:document.querySelectorAll('[data-owe]').length,meal:document.querySelectorAll('.ow5-ml, .ow5-mc').length,
        amt:[...document.querySelectorAll('.ow5-table thead th')].some(x=>/Thành tiền/.test(x.innerText)),main:(()=>{const m=document.querySelector('#owMain');return m?getComputedStyle(m).display!=='none':false})()}))()`);
      ok(W.detail && !W.list && W.st && (tag === '390' || W.amt), `${tag} ${role}: #/crm-order-week?week=${nextId} mở thẳng chi tiết – nhãn "${body(W.st)}", ô sửa được: ${W.ed}, dòng bữa: ${W.meal}, cột Thành tiền: ${W.amt}, nút chính hiện: ${W.main}`);
      if (user === USERS[0][0]) await shot(b, `chi-tiet-tuan-sau-${tag}.png`);
      if (closedId && user === USERS[0][0]) {
        await b.go('crm-order-week?week=' + closedId); await sleep(2500); await b.settle(1000);
        const C = await b.js(`(()=>({st:(document.querySelector('#owSt')||{}).innerText||'',lk:document.querySelectorAll('[data-owday]').length}))()`);
        ok(/Đã chốt/.test(C.st), `${tag} ${role}: tuần đã chốt ${closedId} – nhãn "${body(C.st)}", ô khóa (bấm → Đơn hàng theo ngày): ${C.lk}`);
        await shot(b, `chi-tiet-tuan-da-chot-${tag}.png`);
      }
    }
    await b.size(1366, 900);
    if (user === USERS[0][0]) {
      // Sửa một ô bữa × ngày đã có số (tuần sau) rồi trả lại số cũ.
      await b.go('crm-order-week?week=' + nextId); await sleep(2500); await b.settle(1000);
      const cell = await b.js(`(()=>{const c=[...document.querySelectorAll('.ow5-table [data-owe]')].find(x=>!x.classList.contains('sug')&&/^\\d[\\d.]*$/.test(x.innerText.trim()));return c?{k:c.dataset.owe,v:Number(c.innerText.trim().replace(/\\./g,''))}:null})()`);
      if (!cell) ok(false, 'NV kinh doanh: tuần sau không có ô đã lưu số để thử sửa');
      else {
        const edit = async v => {
          await b.js(`document.querySelector('.ow5-table [data-owe="${cell.k}"]').click()`); await sleep(300);
          await b.js(`(()=>{const i=document.querySelector('.ow5-table input.ow3-in');i.value='${v}';i.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true}))})()`); await sleep(2500); await b.settle(800);
          return b.js(`(()=>{const c=document.querySelector('.ow5-table [data-owe="${cell.k}"]');return c?Number(c.innerText.trim().replace(/\\./g,'')):null})()`);
        };
        const v1 = await edit(cell.v + 1), v0 = await edit(cell.v);
        ok(v1 === cell.v + 1 && v0 === cell.v, `NV kinh doanh: sửa ô bữa × ngày ${cell.k} ${cell.v} → ${v1} (lưu Order/SaveWeek theo bữa) → trả lại ${v0}`);
      }
      // Ô đã qua giờ chốt ngày (tuần đã chốt) → Đơn hàng theo ngày đúng ngày + điểm giao.
      if (closedId) {
        await b.go('crm-order-week?week=' + closedId); await sleep(2500); await b.settle(1000);
        const has = await b.js(`!!document.querySelector('.ow5-table [data-owday]')`);
        if (has) {
          await b.js(`document.querySelector('.ow5-table [data-owday]').click()`); await sleep(2500); await b.settle(800);
          const H = await b.js(`location.hash`);
          ok(/crm-order\?date=\d{4}-\d\d-\d\d&loc=/.test(H), `NV kinh doanh: bấm ô khóa → ${decodeURIComponent(H).replace(/^#\/[^/]+\//, '')}`);
        } else console.log('BỎ QUA  tuần đã chốt không còn ô khóa có đơn (DB dev)');
      }
      // Đơn hàng theo ngày → "Xem cả tuần" (?week=&loc=).
      await b.go('crm-order?date=' + (closedId || pastId)); await sleep(2500); await b.settle(1000);
      const wk = await b.js(`(()=>{const a=document.querySelector('.od-wk');if(!a)return null;a.click();return true})()`); await sleep(2500); await b.settle(800);
      const HW = await b.js(`location.hash`);
      ok(wk && /crm-order-week\?week=\d{4}-\d\d-\d\d&loc=/.test(HW), `NV kinh doanh: Đơn hàng theo ngày → "Xem cả tuần" → ${decodeURIComponent(HW).replace(/^#\/[^/]+\//, '')}`);
      // "Lập tuần" (DKT-5): chọn tuần chưa có trong lưới năm / tháng → Mở tuần, không ghi gì.
      const before = (await get(tokS, '/Order/GetWeeks?PageSize=500')).totalRecords;
      await b.go('crm-order-week'); await b.waitFor(`document.querySelectorAll('#owlBody tbody tr[data-row]').length > 0 && !(document.querySelector('#owlMore')||{}).innerText`, 30000); await sleep(800); await b.settle(1000);
      await b.js(`document.querySelector('#owlNew').click()`); await sleep(1500);
      const M = await b.js(`(()=>{const m=document.querySelector('.modal-content');if(!m)return null;const y=m.querySelector('[data-yr="1"]');y&&y.click();const ws=[...m.querySelectorAll('.mwc-wks button')];const w=ws.find(x=>!x.disabled&&!x.classList.contains('has'));if(!w)return null;w.click();return {n:ws.length,v:w.dataset.w}})()`); await sleep(400);
      if (OUT) await shot(b, 'lap-tuan-1366.png');
      await b.js(`document.querySelector('#owlGo').click()`); await sleep(2500); await b.settle(1000);
      const HO = await b.js(`location.hash`), after = (await get(tokS, '/Order/GetWeeks?PageSize=500')).totalRecords;
      ok(M && M.n >= 4 && HO.includes('week=' + M.v) && after === before, `NV kinh doanh: Lập tuần – lưới ${M ? M.n : 0} ô tuần → mở ${M && M.v} · số tuần trên danh sách trước / sau: ${before} / ${after} (không ghi)`);
    }
    const d = b.drain(); ok(!d.js.length && !d.http.length, `${role}: không lỗi JS / máy chủ${d.js.length ? ' · JS: ' + d.js.join(' | ') : ''}${d.http.length ? ' · HTTP: ' + d.http.join(' | ') : ''}`);
  }
  // Ảnh mockup bản 2 cạnh màn thật (danh sách, tuần đang lập, đã chốt, đã qua).
  if (MOCK && OUT) {
    const url = 'file:///' + path.resolve(MOCK).replace(/\\/g, '/');
    for (const [w, h, tag] of [[1366, 900, '1366'], [390, 844, '390']]) {
      await b.size(w, h);
      for (const [v, name] of [['list', 'danh-sach'], ['53', 'tuan-sau'], ['52', 'tuan-da-chot'], ['50', 'tuan-da-qua']]) {
        await b.navigate(url); await sleep(600);
        await b.js(`(()=>{const s=document.querySelector('#jump');s.value=${JSON.stringify(v)};s.dispatchEvent(new Event('change',{bubbles:true}))})()`); await sleep(600);
        await shot(b, `mockup-${name}-${tag}.png`);
      }
    }
  }
} finally { b.close(); }
console.log(`== order-week-list: ${fail ? 'LỖI ' + fail : 'ĐẠT'}`);
process.exit(fail ? 1 : 0);

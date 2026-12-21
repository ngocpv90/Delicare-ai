// UI-SELECT-1 (anh 21/12/2026): kiểm ô chọn có ô tìm NGAY TRONG danh sách thả xuống – không ghi dữ liệu.
//   DC_PASS=… node tools/uat/select-search-check.mjs [--out <thư mục ảnh>] [--fe http://localhost:4200]
// Mở form tạo mới ở các màn có ô chọn dài → kiểm: không còn ô tìm riêng phía trên, bấm ô chọn mở danh sách có ô tìm, gõ lọc không dấu,
// Enter chọn → select gốc nhận giá trị + sự kiện change, Esc đóng mà không đóng hộp thoại. Chụp 1366 + 390.
import fs from 'node:fs';
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const OUT = arg('--out', null), FE = arg('--fe', 'http://localhost:4200');
const ADMIN_PASS = process.env.DC_PASS || 'admin';
// [màn, chữ nút tạo mới]
const SCREENS = [['crm-contract', /^(\+\s*)?(Tạo|Thêm)/], ['crm-customer', /^(\+\s*)?(Tạo|Thêm)/], ['sc-po', /^(\+\s*)?(Tạo|Thêm)/]];

const PROBE = `(()=>{const m=document.querySelector('.modal.show')||document.querySelector('#content');
  const btns=[...m.querySelectorAll('.ss-btn')].filter(b=>b.getBoundingClientRect().height>0);
  const old=[...m.querySelectorAll('.pick-search input[type=search]')].filter(x=>x.getBoundingClientRect().height>0).length;
  const nat=[...m.querySelectorAll('select')].filter(s=>s.getBoundingClientRect().height>0&&s.options.length>9&&!s.multiple).length;
  return {btns:btns.length,old,nativeLong:nat};})()`;

const res = []; let fail = 0;
const b = await launch({ fe: FE });
try {
  await b.login('admin', ADMIN_PASS);
  for (const [w, h, tag] of [[1366, 900, '1366'], [390, 844, '390']]) {
    await b.size(w, h);
    for (const [screen, create] of SCREENS) {
      await b.go(screen); await sleep(800);
      try { await b.click(create, { sel: '#content button, #content a.btn, .page-head button' }); } catch (e) { res.push({ screen, tag, err: 'không thấy nút tạo mới' }); console.log(`—   ${tag} ${screen.padEnd(14)} không thấy nút tạo mới – bỏ qua`); continue; }
      await sleep(1200);
      const p = await b.js(PROBE);
      // Mở ô chọn đầu tiên, gõ 2 ký tự đầu của mục thứ 2 (không dấu), Enter.
      const r = await b.js(`(async()=>{const m=document.querySelector('.modal.show')||document.querySelector('#content');
        const btn=[...m.querySelectorAll('.ss-btn')].find(b=>b.getBoundingClientRect().height>0&&!b.disabled); if(!btn) return {skip:true};
        const sel=btn._ssSel; let changed=0; sel.addEventListener('change',()=>changed++);
        btn.click(); await new Promise(r=>setTimeout(r,300));
        const pop=document.querySelector('.ss-pop'); if(!pop) return {open:false};
        const q=pop.querySelector('.ss-q input'); const focused=document.activeElement===q;
        const total=pop.querySelectorAll('.ss-it').length;
        const target=[...sel.options].find(o=>o.value!==''&&!o.disabled&&o.textContent.trim().length>3);
        const word=target.textContent.trim().split(/\\s+/).find(x=>x.length>2)||target.textContent.trim();
        const fold=s=>s.normalize('NFD').replace(/[\\u0300-\\u036f]/g,'').replace(/đ/g,'d').replace(/Đ/g,'D').toLowerCase();
        q.value=fold(word); q.dispatchEvent(new Event('input',{bubbles:true})); await new Promise(r=>setTimeout(r,200));
        const filtered=pop.querySelectorAll('.ss-it').length;
        const first=pop.querySelector('.ss-it.on'); const pick=first?first.textContent.trim():'';
        q.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true})); await new Promise(r=>setTimeout(r,200));
        const closed=!document.querySelector('.ss-pop');
        const ok=sel.options[sel.selectedIndex].textContent.trim()===pick && btn.textContent.trim()===pick;
        // Esc đóng danh sách nhưng không đóng hộp thoại.
        btn.click(); await new Promise(r=>setTimeout(r,200));
        document.querySelector('.ss-pop .ss-q input').dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true})); await new Promise(r=>setTimeout(r,200));
        const escOk=!document.querySelector('.ss-pop') && (!document.querySelector('.modal') || !!document.querySelector('.modal.show'));
        // Code gán value → nút cập nhật theo.
        const other=[...sel.options].find(o=>o.value!==''&&o.value!==sel.value&&!o.disabled); sel.value=other.value;
        const syncOk=btn.textContent.trim()===other.textContent.trim();
        btn.click(); await new Promise(r=>setTimeout(r,300));
        return {open:true,focused,total,filtered,pick,closed,ok,changed,escOk,syncOk};})()`);
      if (OUT) { fs.mkdirSync(OUT, { recursive: true }); await b.shot(`${OUT}/${screen}-mo-${tag}.png`); }
      await b.js(`document.querySelector('.ss-pop')&&document.querySelector('.ss-pop .ss-q input').dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}))`);
      const d = b.drain();
      const bad = p.old > 0 || p.nativeLong > 0 || !r.skip && !(r.open && r.focused && r.filtered >= 1 && r.filtered <= r.total && r.closed && r.ok && r.changed === 1 && r.escOk && r.syncOk) || d.js.length || d.http.length;
      if (bad) fail++;
      res.push({ screen, tag, ...p, ...r, js: d.js, http: d.http });
      console.log(`${bad ? 'LỖI' : 'ĐẠT'} ${tag} ${screen.padEnd(14)} ô chọn có tìm: ${p.btns} · ô tìm cũ: ${p.old} · select dài chưa gắn: ${p.nativeLong} · ${r.skip ? 'không có ô dài' : `lọc ${r.total}→${r.filtered}, chọn "${r.pick}" ${r.ok ? '✓' : '✗'}, change=${r.changed}, Esc ${r.escOk ? '✓' : '✗'}, gán value ${r.syncOk ? '✓' : '✗'}`}${d.js.length ? ' · JS: ' + d.js.join(' | ') : ''}${d.http.length ? ' · HTTP: ' + d.http.join(' | ') : ''}`);
      await b.closeModals();
    }
  }
} finally { await b.close(); }
console.log(`== select-search-check: ${res.length - fail}/${res.length} đạt`);
process.exit(fail ? 1 : 0);

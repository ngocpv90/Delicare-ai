// CT-FROM-360 (anh 21/12/2026): chi tiết khách hàng → "Tạo hợp đồng" mở popup tạo hợp đồng, khách điền sẵn – không chuyển sang danh sách hợp đồng.
//   UAT_PASSWORD=… node tools/uat/contract-from-customer.mjs [--user uat.sal-sales] [--save] [--out <thư mục ảnh>]
// --save: tạo thật 1 hợp đồng Nháp "[DEMO] Thử tạo HĐ từ chi tiết khách" cho 1 khách [DEMO] trên DB dev (không gửi duyệt).
import fs from 'node:fs';
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const USER = arg('--user', 'uat.sal-sales'), OUT = arg('--out', null), FE = arg('--fe', 'http://localhost:4200'), SAVE = process.argv.includes('--save');
const PASS = USER === 'admin' ? (process.env.DC_PASS || 'admin') : process.env.UAT_PASSWORD;
if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }

let fail = 0; const ok = (c, m) => { if (!c) fail++; console.log(`${c ? 'ĐẠT' : 'LỖI'}  ${m}`); };
const b = await launch({ fe: FE });
try {
  await b.login(USER, PASS);
  for (const [w, h, tag] of [[1366, 900, '1366'], [390, 844, '390']]) {
    await b.size(w, h);
    await b.go('crm-customer'); await sleep(1200);
    const cus = await b.js(`(()=>{const c=Store.rows('Customer').find(c=>c.Status!=='Inactive'&&/\\[DEMO\\]/.test(c.DisplayName||c.Name||''));return c?{id:c.Id,name:c.DisplayName||c.Name}:null})()`);
    if (!cus) { ok(false, 'không có khách [DEMO] đang hoạt động'); break; }
    await b.go('crm-customer-360?id=' + encodeURIComponent(cus.id)); await sleep(1800); await b.settle(800);
    const hash0 = await b.js('location.hash');
    for (const [how, expr] of [['menu ⋯ → Tạo hợp đồng', `(()=>{const m=document.querySelector('[data-h=more]');m&&m.click();const c=document.querySelector('[data-h=contract]');if(!c)return false;c.click();return true})()`],
      ['khung Hợp đồng hiện hành → Tạo hợp đồng / Gia hạn', `(()=>{const t=[...document.querySelectorAll('[data-tab],[role=tab],.tab')].find(x=>/Tổng quan/.test(x.textContent));t&&t.click();const c=document.querySelector('[data-renew]');if(!c)return null;c.click();return true})()`]]) {
      const clicked = await b.js(expr);
      if (clicked === null) { console.log(`—    ${tag} ${how}: khách đang có hợp đồng hiệu lực khác dạng / không có nút – bỏ qua`); continue; }
      await sleep(1200);
      const st = await b.js(`(()=>{const m=document.querySelector('.modal.show');const s=m&&m.querySelector('#ctCus');return {title:m?(m.querySelector('.modal-title,h2,h3')||{}).textContent:'',val:s?s.value:null,dis:s?s.disabled:null,txt:s&&s.selectedOptions[0]?s.selectedOptions[0].textContent.trim():'',hash:location.hash}})()`);
      ok(clicked && /Tạo hợp đồng/.test(st.title || '') && String(st.val).toLowerCase() === String(cus.id).toLowerCase() && st.dis && st.hash === hash0,
        `${tag} ${USER} ${how}: popup "${(st.title || '').trim()}", khách điền sẵn "${st.txt}" (khóa: ${st.dis}), vẫn ở chi tiết khách: ${st.hash === hash0}`);
      if (OUT) { fs.mkdirSync(OUT, { recursive: true }); await b.shot(`${OUT}/tao-hd-tu-chi-tiet-khach-${how.startsWith('menu') ? 'menu' : 'khung'}-${tag}.png`); }
      if (SAVE && tag === '1366' && how.startsWith('menu')) {
        const r = await b.js(`(async()=>{const m=document.querySelector('.modal.show');m.querySelector('#ctName').value='[DEMO] Thử tạo HĐ từ chi tiết khách';
          const mt=m.querySelector('select[data-mt]');mt.value=[...mt.options].find(o=>o.value).value;mt.dispatchEvent(new Event('change',{bubbles:true}));
          m.querySelector('[data-mp]').value='35000';m.querySelector('#ctSave').click();await new Promise(r=>setTimeout(r,2500));
          return {open:!!document.querySelector('.modal.show #ctSave'),hash:location.hash}})()`);
        const t = await b.toast();
        ok(!r.open && r.hash === hash0 && /Đã tạo hợp đồng/.test(t), `${tag} lưu: ${t} · đóng popup: ${!r.open} · ở lại chi tiết khách: ${r.hash === hash0}`);
        await sleep(1200);
        if (OUT) await b.shot(`${OUT}/tao-hd-tu-chi-tiet-khach-sau-luu-${tag}.png`);
      } else await b.closeModals();
    }
    const d = b.drain(); ok(!d.js.length && !d.http.length, `${tag} không lỗi JS / máy chủ${d.js.length ? ' · JS: ' + d.js.join(' | ') : ''}${d.http.length ? ' · HTTP: ' + d.http.join(' | ') : ''}`);
  }
} finally { await b.close(); }
console.log(`== contract-from-customer: ${fail ? 'LỖI ' + fail : 'ĐẠT'}`);
process.exit(fail ? 1 : 0);

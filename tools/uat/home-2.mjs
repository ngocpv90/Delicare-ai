// HOME-2 (D-210 – mockup trang-chu-v9): Trang chủ theo khung + màu ứng dụng – kiểm giao diện thật theo 6 vai × 2 tình huống, không ghi dữ liệu.
//   UAT_PASSWORD=… node tools/uat/home-2.mjs [--out <thư mục ảnh>] [--mockup <đường dẫn trang-chu-v9/index.html>] [--fe http://localhost:4200]
// Mỗi vai (COO · Bếp trưởng · NV bếp · NV kinh doanh · NV kho · Kế toán), 1366 + 390:
//   4 (hoặc 3 khi không có hồ sơ nhân viên) thẻ chỉ số UI.kpi gọn có dòng phụ chấm màu; KHÔNG còn chuỗi 12 ô trên trang; khối Cần xử lý hôm nay
//   (dòng khâu vàng / đỏ) + hộp "Cả chuỗi 12 khâu" (12 dòng); thứ tự khối theo vai (người xem cả chuỗi: Cần xử lý trước); ô biểu tượng màu đầu mỗi khối;
//   bấm thẻ chỉ số cuộn tới khối; không lỗi JS / máy chủ; không tràn ngang.
// Tình huống "Mọi thứ ổn": bọc DC_HOST.get trong trình duyệt – mọi khâu Đạt, không có việc cần làm (chỉ để xem giao diện, không đổi dữ liệu).
import fs from 'node:fs';
import path from 'node:path';
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const OUT = arg('--out', null), FE = arg('--fe', 'http://localhost:4200'), MOCK = arg('--mockup', null);
const PASS = process.env.UAT_PASSWORD; if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const USERS = [['uat.coo', 'COO', 'coo'], ['uat.ops-kit-head', 'Bếp trưởng', 'bep'], ['uat.ops-kit', 'NV bếp', 'nvb'], ['uat.sal-sales', 'NV kinh doanh', 'kd'], ['uat.ops-wh', 'NV kho', 'kho'], ['uat.fin-acc', 'Kế toán', 'kt']];

let fail = 0; const ok = (c, m) => { if (!c) fail++; console.log(`${c ? 'ĐẠT' : 'LỖI'}  ${m}`); };
const shot = async (b, name) => { if (OUT) { fs.mkdirSync(OUT, { recursive: true }); await b.shot(path.join(OUT, name)); } };

// Tình huống "Mọi thứ ổn": khâu WARN / BAD → OK, không có việc cần làm (chỉ trong trình duyệt).
const OK_PATCH = `(()=>{if(window.__hmOk)return;window.__hmOk=1;const g=DC_HOST.get.bind(DC_HOST);DC_HOST.get=p=>g(p).then(r=>{try{
  if(/^Agent\\/GetHomeFlow/.test(p)&&r&&r.data){r=JSON.parse(JSON.stringify(r));(r.data.listStep||[]).forEach(s=>{if(s.status==='WARN'||s.status==='BAD'){s.status='OK';s.keyNumber=null;}});}
  if(/^MyTask\\/GetMine/.test(p)&&r&&r.data){r=JSON.parse(JSON.stringify(r));r.data.listTask=[];}
  }catch(e){}return r;});})()`;

const b = await launch({ fe: FE });
try {
  for (const [user, role, key] of USERS) {
    await b.login(user, PASS);
    for (const sc of ['bad', 'ok']) {
      if (sc === 'ok') await b.js(OK_PATCH);
      for (const [w, h, tag] of [[1366, 900, '1366'], [390, 844, '390']]) {
        await b.size(w, h);
        await b.go('home?r=' + Date.now()); await b.waitFor(`!/Đang tải/.test(document.querySelector('#content').innerText)`, 15000); await sleep(1200);
        const R = await b.js(`(()=>{const c=document.querySelector('#content');const kp=[...c.querySelectorAll('.hm-kpis .kpi')];
          const blocks=[...c.querySelectorAll('.hm-blk')].filter(x=>x.offsetParent).map(x=>({t:x.querySelector('h2').innerText,ic:(x.querySelector('.hm-pic')||{}).className||''}));
          const main=[...c.querySelectorAll('[data-hm-main] .hm-blk h2')].map(x=>x.innerText);
          return {kpi:kp.length,kpiDots:kp.filter(k=>k.querySelector('.hm-kf .hm-dot')).length,kpiVals:kp.map(k=>k.querySelector('.kpi-label').innerText+' '+k.querySelector('.kpi-value').innerText+' '+((k.querySelector('.kpi-sub')||{}).innerText||'')),
            chain12:c.querySelectorAll('.hm-ch, .hm-chain').length,verdict:c.querySelectorAll('.hm-verdict').length,blocks,main,
            rows:c.querySelectorAll('.hm-ar').length,tasks:c.querySelectorAll('.hm-task').length,empty:[...c.querySelectorAll('.hm-empty b')].map(x=>x.innerText),
            head:[...c.querySelectorAll('.page-heading .heading-actions .btn')].map(x=>x.innerText.trim()).filter(Boolean),
            over:document.documentElement.scrollWidth>window.innerWidth+1,all:!!c.querySelector('[data-hsa]')}})()`);
        const lead = key === 'coo';
        const orderOk = lead ? R.main[0] === 'Cần xử lý hôm nay' : R.main[0] === 'Việc tôi cần làm';
        ok(R.kpi >= 3 && R.kpi <= 4 && R.kpiDots === R.kpi && !R.chain12 && !R.verdict && R.blocks.every(x => /kpi-icon (green|blue|purple|orange|red)/.test(x.ic)) && orderOk && !R.over,
          `${tag} ${role} · ${sc === 'ok' ? 'Mọi thứ ổn' : 'Có vấn đề'}: ${R.kpi} thẻ (${R.kpiVals.join(' | ')}) · chuỗi 12 ô trên trang: ${R.chain12} · khối ${R.blocks.map(x => x.t).join(' › ')} · cột chính ${R.main.join(' › ')} · dòng khâu ${R.rows} · việc ${R.tasks}${R.empty.length ? ' · rỗng: ' + R.empty.join(' / ') : ''} · nút đầu trang: ${R.head.join(', ') || '–'}${R.all ? ' · có tab Bộ phận tôi / Toàn chuỗi' : ''}${R.over ? ' · TRÀN NGANG' : ''}`);
        if (sc === 'ok') ok(R.rows === 0 && R.tasks === 0 && R.empty.some(x => /Không có khâu cần xử lý/.test(x)), `${tag} ${role}: Mọi thứ ổn → không dòng khâu, không việc, có trạng thái rỗng`);
        await shot(b, `home-${key}-${sc}-${tag}.png`);
        if (tag === '1366' && sc === 'bad') {
          // Hộp Cả chuỗi 12 khâu.
          await b.js(`document.querySelector('[data-hchain]').click()`); await sleep(600);
          const M = await b.js(`(()=>{const m=document.querySelector('.modal.show');return m?{n:m.querySelectorAll('.hm-cr').length,link:!!m.querySelector('a[href*="ai-flow"]')}:null})()`);
          ok(M && M.n === 12, `${role}: hộp "Cả chuỗi 12 khâu" – ${M ? M.n : 0} dòng · link Luồng liên phòng: ${M && M.link}`);
          if (key === 'coo' || key === 'bep') await shot(b, `home-${key}-chuoi-12-khau-1366.png`);
          await b.closeModals();
          // Bấm thẻ chỉ số → cuộn tới khối.
          await b.js(`window.scrollTo(0,0);(document.querySelector('#content .hm-kpis .kpi[data-hmgo="asg"]')||{click(){}}).click()`); await sleep(900);
          const y = await b.js(`(()=>{const x=document.querySelector('[data-hm-asg]');return x?{top:Math.round(x.getBoundingClientRect().top),h:window.innerHeight,sy:Math.round(window.scrollY),hash:location.hash}:{top:-1}})()`);
          ok(y.top >= -5 && y.top < y.h - 120 && /home/.test(y.hash), `${role}: bấm thẻ "Việc được giao" → cuộn tới khối (đỉnh khối ${y.top}px / màn ${y.h}px, cuộn ${y.sy}px, vẫn ở Trang chủ)`);
          // Tab Bộ phận tôi / Toàn chuỗi (vai có phạm vi).
          if (R.all) {
            await b.js(`document.querySelector('[data-hsa="true"]').click()`); await sleep(400);
            const T = await b.js(`({desc:document.querySelector('[data-hm-flow] .hm-desc').innerText,on:document.querySelector('[data-hsa].active').dataset.hsa})`);
            ok(T.on === 'true' && /Cả chuỗi 12 khâu/.test(T.desc), `${role}: tab Toàn chuỗi → "${T.desc}"`);
          }
          // Tab Việc tôi cần làm.
          const TT = await b.js(`[...document.querySelectorAll('[data-ctab]')].map(x=>x.innerText.replace(/\\s+/g,' ').trim())`);
          ok(TT.length === 3 && /Tất cả/.test(TT[0]) && /Quá hạn/.test(TT[1]) && /Trong 2 giờ/.test(TT[2]), `${role}: Việc tôi cần làm – tab ${TT.join(' | ')}`);
        }
      }
      const d = b.drain(); ok(!d.js.length && !d.http.length, `${role} · ${sc}: không lỗi JS / máy chủ${d.js.length ? ' · JS: ' + d.js.join(' | ') : ''}${d.http.length ? ' · HTTP: ' + d.http.join(' | ') : ''}`);
    }
  }
  // Ảnh mockup cạnh màn thật: 6 vai × 2 tình huống × 1366 + 390.
  if (MOCK && OUT) {
    const url = 'file:///' + path.resolve(MOCK).replace(/\\/g, '/');
    for (const [w, h, tag] of [[1366, 900, '1366'], [390, 844, '390']]) {
      await b.size(w, h); await b.navigate(url); await sleep(800);
      for (const [, , key] of USERS) for (const sc of ['bad', 'ok']) {
        await b.js(`(()=>{const r=document.querySelector('#role'),s=document.querySelector('#sc');r.value=${JSON.stringify(key)};r.dispatchEvent(new Event('change'));s.value=${JSON.stringify(sc)};s.dispatchEvent(new Event('change'));window.scrollTo(0,0)})()`); await sleep(300);
        await shot(b, `mockup-${key}-${sc}-${tag}.png`);
      }
    }
  }
} finally { b.close(); }
console.log(fail ? `== home-2: ${fail} LỖI` : '== home-2: ĐẠT');
process.exit(fail ? 1 : 0);

// UI-HEAD-1 (anh 22/12): chi tiết điểm giao (Đăng ký suất tuần) – nút thao tác ở đầu trang, bên phải, ngang tiêu đề; ‹ n / N › sát phải.
// node tools/uat/ui-head-1.mjs [--week 2029-01-08] [--out docs/uat-e2e/<ngày>/UI-HEAD-1] – chỉ xem, không ghi dữ liệu.
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';
import path from 'node:path';
const argv = process.argv.slice(2), arg = (k, d) => { const i = argv.indexOf(k); return i >= 0 ? argv[i + 1] : d; };
const WEEK = arg('--week', '2029-01-08'), OUT = arg('--out', ''), PASS = process.env.UAT_PASSWORD;
let pass = 0, fail = 0; const ck = (ok, m) => { ok ? pass++ : fail++; console.log((ok ? '  ĐẠT ' : '  LỖI ') + m); };
for (const user of ['uat.sal-sales', 'uat.coo']) {
  const b = await launch({ width: 1366, height: 900 });
  try {
    await b.login(user, PASS);
    await b.navigate(b.fe + '/#/quan-tri/crm-order-week?week=' + WEEK); await b.settle();
    await b.waitFor(`!!document.querySelector('#content [data-owo]')`, 15000);
    await b.js(`(()=>{const x=document.querySelector("#content [data-owo]");if(x)x.click();return !!x})()`);
    if (!(await b.waitFor(`!!document.querySelector('#owDT') && document.querySelector('#owDT').textContent.length>1 && !!document.querySelector('#owDAct #owPrint')`, 15000))) { ck(false, user + ': không mở được chi tiết điểm giao'); continue; }
    await sleep(800);
    for (const w of [1366, 390]) {
      await b.size(w, w < 600 ? 844 : 900); await sleep(900);
      const m = await b.js(`(()=>{const h=document.querySelector('#owDT').getBoundingClientRect(),a=document.querySelector('#owDAct'),ar=a.getBoundingClientRect(),n=document.querySelector('#owDNav').getBoundingClientRect(),dh=document.querySelector('.ow4-dh').getBoundingClientRect();
        const inBody=!!document.querySelector('#owBody #owPrint, #owBody #owConfPt, #owBody #owCopy');
        const vis=[...a.children].filter(e=>e.matches('.btn')&&getComputedStyle(e).display!=='none').map(e=>e.textContent.trim());
        return {inBody,vis,sameRow:Math.abs((ar.top+ar.height/2)-(h.top+h.height/2))<24,right:Math.round(dh.right-ar.right),navRight:Math.round(n.right),actLeft:Math.round(ar.left),titleBottom:Math.round(h.bottom),actTop:Math.round(ar.top)}})()`);
      ck(!m.inBody, `${user} ${w}: không còn nút thao tác trong thân tab`);
      if (w >= 1200) { ck(m.sameRow, `${user} ${w}: nút ngang tiêu đề`); ck(m.right <= 2, `${user} ${w}: nút sát phải (cách ${m.right} px)`); ck(m.navRight <= m.actLeft + 1, `${user} ${w}: ‹ n / N › nằm bên trái nút, sát phải`); }
      ck(m.vis.length >= 1 && m.vis.length <= 4, `${user} ${w}: nút hiện: ${m.vis.join(' · ')}`);
      if (OUT) await b.shot(path.join(OUT, `chi-tiet-diem-${user}-${w}.png`));
    }
    // tab Lịch sử: chỉ còn nút theo tình huống, không lỗi
    await b.size(1366, 900); await b.js(`document.querySelector('[data-owdt="hist"]').click()`); await sleep(1500);
    ck(!(await b.js(`!!document.querySelector('#owDAct #owPrint')`)), `${user}: tab Lịch sử không còn nút của tab Số theo menu`);
    await b.js(`document.querySelector('[data-owdt="num"]').click()`); await sleep(1500);
    ck(await b.js(`!!document.querySelector('#owDAct #owPrint')`), `${user}: về tab Số theo menu – nút trở lại đầu trang`);
    ck(!b.errors.length && !b.http.length, `${user}: 0 lỗi JS / 5xx ${b.errors.concat(b.http).slice(0, 2).join(' · ')}`);
  } finally { b.chrome.kill(); }
}
console.log(`\nUI-HEAD-1: ${pass} đạt · ${fail} lỗi`); process.exit(fail ? 1 : 0);

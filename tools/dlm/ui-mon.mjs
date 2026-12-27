// DLM-3: đóng vai bếp trưởng ca trên tab Công thức (định lượng 1 suất). DISH=<id> UAT_PASSWORD=… node tools/dlm/ui-mon.mjs [thư mục ảnh]
import '../uat/local-env.mjs';
import { launch, sleep } from '../uat/browser.mjs';
const FE = process.env.UAT_FE || 'http://localhost:4290', DISH = process.env.DISH, OUT = process.argv[2] || 'docs/frontend-handoff/assets/dinh-luong-mon/thuc-te';
const b = await launch({ fe: FE }); let bad = 0;
const ok = (c, t) => { if (!c) bad++; console.log((c ? '  ✓ ' : '  ✗ ') + t); };
const pz = () => b.js(`(document.querySelector('[data-pz]')||{}).innerText||''`), put = (k, v) => b.type(`[data-k="${k}"]`, v);
try {
  await b.login(process.env.UAT_USER || 'uat.ops-kit', process.env.UAT_PASSWORD);
  await b.go('menu-dish-detail?id=' + DISH); await b.waitFor(`!!document.querySelector('[data-pz]')`, 15000); await sleep(800);
  console.log((await pz()).replace(/\n+/g, ' | ').slice(0, 900));
  await b.shot(OUT + '/mon-1366-truoc.png');
  await b.js(`document.querySelector('[data-gs="1"]').click()`); await sleep(1200);
  console.log('SAU +10:', (await pz()).replace(/\n+/g, ' | ').slice(0, 900));
  await b.shot(OUT + '/mon-1366-doi.png');
  for (const [w, h] of [[820, 1180], [390, 844]]) { await b.size(w, h); await sleep(500); await b.shot(`${OUT}/mon-${w}-doi.png`, w === 390); ok(await b.js('document.documentElement.scrollWidth <= innerWidth + 1'), 'không tràn ngang ' + w); }
  await b.size(1366, 900);
  const e = b.drain(); ok(!e.js.length && !e.http.length, 'không lỗi: ' + JSON.stringify(e)); console.log('chữ kỹ thuật:', await b.techText());
} catch (x) { bad++; console.log('LỖI', x.message); await b.shot(OUT + '/loi.png'); } finally { b.chrome.kill(); }
process.exit(bad ? 1 : 0);

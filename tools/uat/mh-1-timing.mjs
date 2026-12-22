// MH-1.2 (D-217 AC "màn số suất không chậm thêm"): đo thời gian tới khi bảng số suất hiện,
// có / không có phần nguyên liệu (chặn GetMaterialShortage = giống bản trước MH-1.2).
// UAT_PASSWORD=… node tools/uat/mh-1-timing.mjs [--week yyyy-MM-dd] [--day yyyy-MM-dd] [--n 5]
import { launch, sleep } from './browser.mjs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const iso = d => d.toISOString().slice(0, 10), now = new Date();
const mon = new Date(now); mon.setDate(now.getDate() + ((8 - now.getDay()) % 7 || 7));
const WEEK = arg('--week') || iso(mon), DAY = arg('--day') || iso(new Date(now.getTime() + 864e5)), N = +(arg('--n') || 5);
const b = await launch();
await b.login('uat.sal-head', process.env.UAT_PASSWORD);
const SC = [['crm-order-week?week=' + WEEK, `document.querySelectorAll('#owTabs [data-owt]').length > 1 && !!document.querySelector('#owBody table')`],
  ['crm-order?date=' + DAY, `document.querySelectorAll('#odTabs [role=tab], #odTabs .tab, #odTabs button').length > 1 && !(document.querySelector('#odBody')||{}).innerText?.includes('Đang tải')`]];
const med = a => { const s = [...a].sort((x, y) => x - y); return s[Math.floor(s.length / 2)]; };
for (const [route, ready] of SC) {
  const res = {};
  for (const mode of ['khong-nguyen-lieu', 'co-nguyen-lieu']) {
    await b.send('Network.setBlockedURLs', { urls: mode === 'khong-nguyen-lieu' ? ['*GetMaterialShortage*'] : [] });
    const t = [];
    for (let i = 0; i < N; i++) {
      await b.js(`location.hash = '#/quan-tri/home'`); await sleep(800);
      const t0 = Date.now(); await b.js(`location.hash = '#/quan-tri/' + ${JSON.stringify(route)}`);
      const ok = await b.waitFor(ready, 20000); t.push(ok ? Date.now() - t0 : 99999); await sleep(1500);
    }
    res[mode] = { trungVi: med(t), lan: t };
  }
  console.log(route.split('?')[0], JSON.stringify(res));
}
const d = b.drain(); console.log('lỗi JS:', d.js.length, d.js.slice(0, 3));
await b.close?.(); process.exit(0);

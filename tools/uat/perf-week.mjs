// PERF-1: đo thời gian mở màn Thực đơn tuần / Đăng ký suất tuần (danh sách các tuần) bằng trình duyệt thật:
// từ lúc bấm menu → khung màn hiện (tiêu đề) → danh sách có dữ liệu; liệt kê từng API (thời gian, kích thước).
//   UAT_PASSWORD=… node tools/uat/perf-week.mjs [--user uat.sal-sales] [--screens menu-menu,crm-order-week] [--runs 2]
import { launch, sleep } from './browser.mjs';
const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const PASS = process.env.UAT_PASSWORD; if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const USER = arg('--user', 'uat.sal-sales'); const SCREENS = arg('--screens', 'menu-menu,crm-order-week').split(','); const RUNS = +arg('--runs', '2');
const b = await launch();
const reqs = new Map(); let rec = null;
b.ws.addEventListener('message', e => {
  const m = JSON.parse(e.data); if (!rec) return;
  if (m.method === 'Network.requestWillBeSent' && /\/api\//.test(m.params.request.url)) reqs.set(m.params.requestId, { url: m.params.request.url.replace(/^https?:\/\/[^/]+\/api\//, '').slice(0, 110), t0: m.params.timestamp });
  if (m.method === 'Network.loadingFinished' && reqs.has(m.params.requestId)) { const r = reqs.get(m.params.requestId); r.ms = Math.round((m.params.timestamp - r.t0) * 1000); r.kb = Math.round(m.params.encodedDataLength / 1024); r.start = Math.round((r.t0 - rec.ts) * 1000); rec.list.push(r); }
});
await b.login(USER, PASS);
for (let run = 1; run <= RUNS; run++) for (const s of SCREENS) {
  await b.go('home'); await sleep(800); reqs.clear();
  const ts = (await b.send('Runtime.evaluate', { expression: 'performance.now()', returnByValue: true })).result.result.value;
  rec = { list: [], ts: 0 };
  const t0 = Date.now();
  // mốc thời gian CDP (giây) để so với request
  rec.ts = (await b.send('Runtime.evaluate', { expression: 'Date.now()/1000', returnByValue: true })).result.result.value; rec.ts = null;
  const wall0 = Date.now() / 1000; rec.ts = 0;
  await b.js(`(window.__t0 = performance.now(), document.querySelector('#navGroups a[data-nav="${s}"]') ? document.querySelector('#navGroups a[data-nav="${s}"]').click() : (location.hash = '#/quan-tri/${s}'), true)`);
  let tHead = null, tData = null, tFirst = null, tLoad = null;
  for (let i = 0; i < 300 && tData == null; i++) {
    const st = await b.js(`(()=>{ const c = document.querySelector('#content'); if (!c) return {}; const h = c.querySelector('#mwlBody, #owlBody'); const busy = !!c.querySelector('.loading, .spinner-border, [data-loading], .skeleton, .sk'); const rows = c.querySelectorAll('#mwlBody tbody tr, #owlBody tbody tr').length; return { head: !!h && location.hash.includes(${JSON.stringify(s)}), load: !!c.querySelector('.dl-loading'), busy, rows, txt: /Đang tải|Đang cập nhật/.test(c.innerText), t: performance.now() - window.__t0 }; })()`);
    if (st.head && tHead == null) tHead = Math.round(st.t);
    if (st.load && tLoad == null) tLoad = Math.round(st.t);
    if (st.head && st.rows > 0 && tFirst == null) tFirst = Math.round(st.t);
    if (st.head && !st.busy && !st.txt && st.rows > 0) tData = Math.round(st.t);
    await sleep(50);
  }
  await sleep(300);
  const first = rec.list.length ? Math.min(...rec.list.map(r => r.t0)) : 0;
  console.log(`\n[${run}] ${s}: khung màn hiện sau ${tHead ?? '?'} ms · khung đang tải ${tLoad ?? '–'} ms · dòng đầu tiên sau ${tFirst ?? '?'} ms · đủ dữ liệu sau ${tData ?? '>15000'} ms · ${rec.list.length} API`);
  rec.list.sort((a, c) => a.t0 - c.t0).forEach(r => console.log(`   +${String(Math.round((r.t0 - first) * 1000)).padStart(5)} ms  ${String(r.ms).padStart(5)} ms  ${String(r.kb).padStart(4)} KB  ${r.url}`));
  rec = null;
}
b.chrome.kill();

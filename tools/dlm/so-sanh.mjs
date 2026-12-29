// DLM (D-230 h) AC 8, AC 9: gọi cùng các API đọc ở bản gốc và bản mới (cùng một DB), so từng số và đo thời gian. Chỉ đọc.
//   DC_PASS=… node tools/dlm/so-sanh.mjs --a http://localhost:5146 --b http://localhost:5147 --from 2026-12-10 --days 14 [--only MRP,KH] [--time 5]
// Trường mới của bản mới (null khi tắt) được bỏ qua: chỉ so các trường bản gốc có, và trường thêm phải là null.
const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const A = arg('--a', 'http://localhost:5146'), B = arg('--b', 'http://localhost:5147'), FROM = arg('--from', '2026-12-10'), DAYS = +arg('--days', '14'), TIME = +arg('--time', '0'), ONLY = arg('--only', '');
const login = async r => { const j = await (await fetch(r + '/api/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: process.env.DC_USER || 'admin', passWord: process.env.DC_PASS }) })).json(); if (!j.data?.token) throw new Error('Không đăng nhập được ' + r); return j.data.token; };
const [ta, tb] = await Promise.all([login(A), login(B)]);
const get = async (r, t, u) => { const s = performance.now(), x = await fetch(r + '/api/' + u, { headers: { Authorization: 'Bearer ' + t } }), txt = await x.text(); let j; try { j = JSON.parse(txt); } catch { j = { status: x.status, text: txt.slice(0, 200) }; } return { j, ms: performance.now() - s, status: x.status }; };
const add = (d, n) => new Date(Date.parse(d) + n * 864e5).toISOString().slice(0, 10), days = Array.from({ length: DAYS }, (_, i) => add(FROM, i));
const SKIP = /^(generatedAt|calculatedAt|now|serverTime|traceId|correlationId|id|tempId)$/i;
let nums = 0;
const diff = (a, b, p, out) => {
  if (out.length > 5) return;
  if (Array.isArray(a) && Array.isArray(b)) { if (a.length !== b.length) return out.push(`${p}: ${a.length} dòng → ${b.length}`); return a.forEach((x, i) => diff(x, b[i], p + '[' + i + ']', out)); }
  if (a && b && typeof a === 'object' && typeof b === 'object') { for (const k of Object.keys(a)) if (!SKIP.test(k)) diff(a[k], b[k], p + '.' + k, out); for (const k of Object.keys(b)) if (!(k in a) && b[k] !== null && b[k] !== false) out.push(`${p}.${k}: trường mới có giá trị ${JSON.stringify(b[k]).slice(0, 60)}`); return; }
  if (typeof a === 'number') nums++;
  if (a !== b) out.push(`${p}: ${JSON.stringify(a)?.slice(0, 80)} → ${JSON.stringify(b)?.slice(0, 80)}`);
};
const rows = j => j.listData || (Array.isArray(j.data) ? j.data : j.data?.listData || j.data?.listItem || []);
const plans = rows((await get(A, ta, `ProductionPlan/GetAll?Page=1&PageSize=500`)).j).filter(p => days.includes(String(p.productionDate || '').slice(0, 10)));
const orders = rows((await get(A, ta, `ProductionOrder/GetAll?Page=1&PageSize=1000`)).j).filter(o => plans.some(p => p.id === o.productionPlanId)).slice(0, 40);
const recipes = rows((await get(A, ta, `Recipe/GetAll?Page=1&PageSize=2000`)).j).filter(r => r.isActive && !/DEMO/.test(r.dishName || r.name || '')).slice(0, 200);
const G = {
  MRP: [`MaterialRequirement/GetHorizon?FromDate=${FROM}&Days=${DAYS}`, `MaterialRequirement/GetHorizon?Days=14`, ...days.map(d => `MaterialRequirement/GetByDate?ProductionDate=${d}`)],
  MUA: [`PurchasePlan/GetBoard?From=${FROM}&Days=14`, `PurchasePlan/GetWeekPlan?FromDate=${FROM}&Days=7&IncludeDishUse=true`, `PurchasePlan/GetWeeklyOrder?WeekStart=${FROM}`],
  KH: [`ProductionPlan/GetDays?From=${FROM}&To=${add(FROM, DAYS - 1)}`, ...plans.flatMap(p => [`ProductionPlan/GetDetail?id=${p.id}`, `ProductionPlan/GetShortage?id=${p.id}`, `ProductionPlan/GetDayBoard?id=${p.id}`, `MaterialRequirement/GetDetail?productionPlanId=${p.id}`])],
  NAU: [...orders.map(o => `ProductionOrder/GetDetail?id=${o.id}`), ...days.map(d => `ProductionBatch/GetKitchenToday?ProductionDate=${d}`), ...days.map(d => `ProductionBatch/GetBoard?ProductionDate=${d}`)],
  DONG: days.map(d => `PackingOrder/GetBoard?date=${d}`),
  GIA: [...days.map(d => `MealCost/GetList?From=${d}&To=${d}`), `MealCost/GetMargin?Month=${FROM.slice(0, 7)}`, `WasteReport/GetIssueVariance?fromDate=${FROM}&toDate=${add(FROM, DAYS - 1)}`, ...recipes.map(r => `Recipe/CalculateCost?id=${r.id}&mealCount=100&on=${FROM}`)],
};
let bad = 0, total = 0;
for (const [g, urls] of Object.entries(G)) {
  if (ONLY && !ONLY.split(',').includes(g)) continue;
  let n = 0, b0 = 0, err = 0; const before = nums, q = [...urls];
  await Promise.all(Array.from({ length: 4 }, async () => {
    while (q.length) { const u = q.shift(); const [x, y] = await Promise.all([get(A, ta, u), get(B, tb, u)]); const out = []; diff(x.j, y.j, '', out); n++; if (x.status >= 400 || (x.j.responseCode && x.j.responseCode !== 200)) err++; if (out.length) { b0++; if (b0 <= 4) console.log('  KHÁC', u, '\n    ' + out.slice(0, 5).join('\n    ')); } }
  }));
  console.log(`${g}: ${n} lượt gọi, ${nums - before} số, khác ${b0}${err ? ', bản gốc báo lỗi ' + err : ''}`); bad += b0; total += n;
}
if (TIME) {
  const med = a => a.sort((x, y) => x - y)[Math.floor(a.length / 2)];
  for (const u of [G.MRP[0], G.KH[0], G.DONG[Math.min(6, G.DONG.length - 1)], ...G.KH.slice(3, 4)]) { const a = [], b = []; await get(A, ta, u); await get(B, tb, u); for (let i = 0; i < TIME; i++) { a.push((await get(A, ta, u)).ms); b.push((await get(B, tb, u)).ms); } const x = med(a), y = med(b); console.log(`${u.split('?')[0]}: gốc ${x.toFixed(0)} ms, mới ${y.toFixed(0)} ms (${((y - x) / x * 100).toFixed(1)} %)`); }
}
console.log(`TỔNG: ${total} lượt gọi, ${nums} số, khác ${bad}`); process.exit(bad ? 1 : 0);

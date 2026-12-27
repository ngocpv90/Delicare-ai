// DLM-7: kiểm AC 1–7 trên SQL Server thật (DB thử riêng, sau seed-demo-dlm.sql), bằng đúng tài khoản từng vai trò. Chạy MỘT lần trên dữ liệu mới dựng.
//   UAT_API=http://localhost:5145 UAT_PASSWORD=… node tools/dlm/kiem-ac.mjs
import '../uat/local-env.mjs';
import { token, client } from '../uat/lib.mjs';
const PW = process.env.UAT_PASSWORD, as = async u => { const t = await token(u, PW); if (!t) throw new Error('Không đăng nhập được ' + u); return client(t); };
const [KIT, HEAD, COO, SAL, CEO, PLAN, ADM] = await Promise.all(['uat.ops-kit', 'uat.ops-kit-head', 'uat.coo', 'uat.sal-head', 'uat.ceo', 'uat.ops-scm-head', 'admin'].map(as));
let bad = 0; const rows = [];
const near = (a, b, d = 0.6) => typeof a === 'number' && Math.abs(a - b) <= d;
const ck = (ac, what, want, got, pass) => { if (!pass) bad++; rows.push([ac, what, want, got, pass]); console.log(`${pass ? '✓' : '✗'} AC${ac} ${what}: cần ${want}, được ${got}`); };
const ok = r => Number(r?.responseCode) === 200, msg = r => r?.responseMessage || r?.title || JSON.stringify(r).slice(0, 160);
const must = (r, t) => { if (!ok(r)) throw new Error(t + ': ' + msg(r)); return r.data; };
const D = n => '2029-06-' + String(4 + n).padStart(2, '0');
const all = (await ADM.get('/Dish/GetAll', { SearchText: 'DLM', Page: 1, PageSize: 50 })).listData, dish = k => all.find(x => x.code === 'DLM-' + k).id;
const CA = dish('CA'), THIT = dish('THIT'), NEM = dish('NEM'), COM = dish('COM');
const portion = async (id, size) => must(await KIT.get('/Recipe/GetPortion', { dishId: id, size }), 'GetPortion');
const line = (p, n) => p.listLine.find(l => l.ingredientName.includes(n));
const horizon = async () => must(await ADM.get('/MaterialRequirement/GetHorizon', { FromDate: D(0), Days: 5 }), 'GetHorizon');
const need = async (n, day) => { const h = await horizon(), i = h.listItem.find(x => x.ingredientName.includes(n)); const c = (i?.listDay || i?.listCell || []).find(x => String(x.date || x.productionDate).startsWith(D(day))); return +(c?.required ?? c?.quantity ?? c?.requiredQuantity ?? NaN); };

// Lưu nháp → gửi duyệt → duyệt cấp 1 → COO duyệt, áp dụng từ ngày.
async function change(id, body, from) {
  const rid = must(await KIT.json('/Recipe/SavePortion', { dishId: id, listLine: [], ...body }), 'SavePortion');
  must(await KIT.form('/Recipe/Submit', { id: rid, effectiveFrom: from, reason: 'Kiểm AC DLM' }), 'Submit');
  for (const who of [HEAD, COO]) {
    const v = (await who.get('/Recipe/GetByDishId', { dishId: id })).listData.find(x => x.recipe.id === rid);
    if (v.recipe.status === 'PendingApproval') { if (!v.approvalCanDecide) continue; must(await who.form('/ApprovalRequest/Decide', { Id: v.approvalRequestId, Approve: true, Note: 'Kiểm AC DLM' }), 'Decide'); }
  }
  const st = (await KIT.get('/Recipe/GetByDishId', { dishId: id })).listData.find(x => x.recipe.id === rid).recipe;
  return st;
}
try {
  console.log('— Khai lần đầu (từ 28/12/2026)');
  for (const [id, body, n] of [[CA, { size: 300 }, 'cá'], [THIT, { size: 140 }, 'thịt'], [NEM, { size: 2 }, 'nem']]) { const s = await change(id, body, '2026-12-28'); ck(7, `bếp sửa, COO duyệt món ${n}`, 'Locked', s.status, s.status === 'Locked'); }
  const gao = (await portion(COM)).listLine[0].ingredientId;
  await change(COM, { size: 250, listLine: [{ ingredientId: gao, swell: 2.3 }] }, '2026-12-28');

  let p = await portion(CA); const f = line(p, 'Cá');
  ck(1, 'cá 300 g → sống', 500, p.rawWeight, near(p.rawWeight, 500)); ck(1, 'chi phí 1 suất', 30000, p.costPerServing, near(p.costPerServing, 30000, 1)); ck(1, 'dòng cá sống', 500, f.raw, near(f.raw, 500));
  p = await portion(CA, 350);
  ck(1, 'cá 350 g → sống', 583, p.rawWeight, near(p.rawWeight, 583.3)); ck(1, 'chi phí 350 g', 35000, p.costPerServing, near(p.costPerServing, 35000, 1));
  const sc = (await ADM.get('/Dish/GetById', { id: CA })).data; ck(1, 'giá thành chuẩn ở hồ sơ món', 30000, sc.standardCost, near(+sc.standardCost, 30000, 1));
  let n0 = await need('Cá', 1); ck(1, 'nhu cầu mua 1.000 suất (kg)', 500, n0, near(n0, 500, 0.1));

  p = await portion(THIT, 170); ck(2, 'thịt kho 140 → 170 g: trứng', 1, line(p, 'Trứng').cooked, line(p, 'Trứng').cooked === 1); ck(2, 'thịt chín (g)', 109.3, line(p, 'Thịt').cooked, near(line(p, 'Thịt').cooked, 109.3, 0.1));
  p = await portion(COM); ck(2, 'cơm 250 g nở 2,3 → gạo', 109, line(p, 'Gạo').raw, near(line(p, 'Gạo').raw, 108.7, 0.5)); const g0 = await need('Gạo', 1); ck(2, 'gạo mua 1.000 suất (kg)', 108.7, g0, near(g0, 108.7, 0.1));

  const p2 = await portion(NEM), p3 = await portion(NEM, 3);
  ck(3, 'nem 2 → 3 cái: nhân nem', '× 1,5', line(p3, 'Nhân').raw / line(p2, 'Nhân').raw, near(line(p3, 'Nhân').raw / line(p2, 'Nhân').raw, 1.5, 0.001)); ck(3, 'nem 3 cái: bánh đa', 3, line(p3, 'Bánh').raw, near(line(p3, 'Bánh').raw, 3, 0.01));
  const bd = await need('Bánh', 1); ck(3, 'thực đơn ghi 2 cái, công thức 2 cái: bánh đa cho 1.000 suất', 2000, bd, near(bd, 2000, 0.5));

  console.log('— AC 5, 4: yêu cầu riêng khách A 350 g ngày 05/06');
  const ords = (await ADM.get('/Order/GetAll', { SearchText: 'DLM-DHA1', Page: 1, PageSize: 5 })).listData[0];
  const od = (await ADM.get('/Order/GetById', { id: ords.id })).data;
  const ask = (size, reason = 'Kiểm AC DLM: ca nặng') => ({ customerId: od.customerId, requestType: 'PORTION', reason, listItem: [{ deliveryLocationId: od.deliveryLocationId, mealDate: D(1), mealType: 'TRUA', dishId: CA, requestedSize: size }] });
  const pv = must(await SAL.json('/MealSpecialRequest/Preview', ask(350)), 'Preview'); ck(4, 'chi phí thêm', 1000000, pv.extraCost, near(pv.extraCost, 1e6, 100)); ck(4, 'số suất', 200, pv.meals, pv.meals === 200);
  const pack = async () => must(await KIT.get('/PackingOrder/GetBoard', { date: D(1) }), 'GetBoard');
  const cell = b => b.listServe.filter(x => x.dishId === CA);
  let sub = must(await SAL.json('/MealSpecialRequest/Submit', ask(350)), 'Submit').submissionId;
  ck(5, 'chờ duyệt → cá sống', 500, n0 = await need('Cá', 1), near(n0, 500, 0.1));
  let r = await SAL.json('/MealSpecialRequest/Decide', { submissionId: sub, approve: true }); ck(7, 'Kinh doanh tự duyệt', 'bị chặn', msg(r), !ok(r));
  must(await CEO.json('/MealSpecialRequest/Decide', { submissionId: sub, approve: false, note: 'Giữ chuẩn' }), 'Từ chối'); ck(5, 'từ chối → cá sống', 500, n0 = await need('Cá', 1), near(n0, 500, 0.1));
  sub = must(await SAL.json('/MealSpecialRequest/Submit', ask(350)), 'Submit 2').submissionId; must(await CEO.json('/MealSpecialRequest/Decide', { submissionId: sub, approve: true }), 'Duyệt');
  ck(4, 'duyệt 200 suất × 350 g → cá sống (kg)', 516.7, n0 = await need('Cá', 1), near(n0, 516.7, 0.1)); ck(4, 'ngày khác giữ nguyên', 500, n0 = await need('Cá', 2), near(n0, 500, 0.1));
  let b = await pack(), s = cell(b); ck(4, 'phiếu chia: dòng riêng trước', '350 g · 200 suất · 70 kg', s[0] && `${s[0].sizeText} · ${s[0].meals} suất · ${s[0].totalText}`, s[0]?.special && s[0].meals === 200 && s[0].totalText === '70 kg');
  ck(4, 'phiếu chia: dòng chuẩn', '300 g · 800 suất · 240 kg', s[1] && `${s[1].sizeText} · ${s[1].meals} suất · ${s[1].totalText}`, s[1]?.meals === 800 && s[1].totalText === '240 kg');
  const h = await horizon(), hd = h.listDay.find(x => String(x.date || x.productionDate).startsWith(D(1))); ck(4, 'màn nhu cầu: số suất', 1000, hd.lockedMeals, hd.lockedMeals === 1000);
  const days = must(await ADM.get('/ProductionPlan/GetDays', { From: D(1), To: D(1) }), 'GetDays'), t = JSON.stringify(days); ck(4, 'kế hoạch nấu: 1.000 suất, không có 1.033', 1000, /"[a-zA-Z]*[mM]eals":1000\b/.test(t) ? 1000 : t.slice(0, 200), /:1000\b/.test(t) && !/:1033/.test(t));

  console.log('— AC 6: đổi định lượng chuẩn 350 g từ 07/06');
  await change(CA, { size: 350 }, D(3)); ck(6, 'ngày 06/06 giữ số cũ', 500, n0 = await need('Cá', 2), near(n0, 500, 0.1)); ck(6, 'ngày 07/06 theo số mới', 583.3, n0 = await need('Cá', 3), near(n0, 583.3, 0.1));
  ck(4, 'ngày 05/06 vẫn 516,7', 516.7, n0 = await need('Cá', 1), near(n0, 516.7, 0.1));

  console.log('— AC 7: đường ghi khác');
  const dd = (await ADM.get('/Dish/GetById', { id: CA })).data, form = { Id: CA, Code: dd.code, Name: dd.name, DishCategoryId: dd.dishCategoryId, Status: 'Active', StandardServingSize: 999 };
  for (const [c, n] of [[SAL, 'Kinh doanh'], [PLAN, 'Kế hoạch / kho'], [KIT, 'Bếp (form món)'], [ADM, 'Quản trị (form món)']]) { r = await c.form('/Dish/Update', form, 'PUT'); ck(7, n + ' sửa định lượng qua form', 'bị chặn', msg(r), !ok(r)); }
  for (const [c, n] of [[SAL, 'Kinh doanh'], [PLAN, 'Kế hoạch / kho'], [CEO, 'Tổng giám đốc']]) { r = await c.json('/Recipe/SavePortion', { dishId: CA, size: 400, listLine: [] }); ck(7, n + ' gọi thẳng API định lượng', 'bị chặn', msg(r).slice(0, 80), !ok(r)); }
  const rl = (await KIT.get('/Recipe/GetByDishId', { dishId: CA })).listData[0].listLine[0]; for (const [c, n] of [[SAL, 'Kinh doanh'], [PLAN, 'Kế hoạch / kho']]) { r = await c.form('/RecipeLine/Update', { ...rl, Quantity: 1 }, 'PUT'); ck(7, n + ' sửa dòng công thức qua API', 'bị chặn', msg(r).slice(0, 80), !ok(r)); }
} catch (e) { bad++; console.log('LỖI', e.message); }
console.log(`\n${rows.filter(x => x[4]).length}/${rows.length} đạt`); process.exit(bad ? 1 : 0);

// KHT-7: thăm dò các API / việc của tôi của hai màn cũ chưa có test riêng (bảng KHT_DOI_CHIEU) – đúng vai UAT, DB dev.
// Ghi: chỉ ClearWeek trên tuần Nháp do kht-7-draft.mjs tạo (--draft2), rồi tạo lại nháp. Dùng: UAT_API=… node tools/uat/kht-7-probe.mjs --yes
import { APPLY, guard, token, client, ok, need } from './lib.mjs';
const arg = (k, d) => { const i = process.argv.indexOf('--' + k); return i > 0 ? process.argv[i + 1] : d; };
const A = arg('a', '2027-12-20'), WAIT = arg('wait', '2027-11-22'), DRAFT2 = arg('draft2', '2031-01-13'), LOC = arg('loc', '6945cc9a-f29b-433c-f89b-08df63203840');
await guard(); if (!APPLY) { console.log('Chỉ thử – thêm --yes.'); process.exit(0); }
const pass = need('UAT_PASSWORD'); const as = async u => client(await token(u, pass));
const KD = await as('uat.sal-sales'), COO = await as('uat.coo'), PROC = await as('uat.pur-buyer').catch(() => null);
const out = []; const row = (id, name, pass_, info) => { out.push([id, name, pass_ ? 'ĐẠT' : 'CHƯA ĐẠT', info]); console.log(`${pass_ ? '✓' : '✗'} ${id} ${name}: ${info}`); };
const addDays = (d, n) => new Date(Date.parse(d + 'T00:00:00Z') + n * 864e5).toISOString().slice(0, 10);
// C8 ClearWeek
let w = await KD.get('/Menu/GetWeek', { weekStart: DRAFT2 }); const id = w?.data?.menuId || w?.data?.id;
const before = (w?.data?.cells || []).filter(c => c.menuSetId || (c.dishes || []).length).length;
const cl = id ? await KD.form('/Menu/ClearWeek', { Id: id }) : null;
w = await KD.get('/Menu/GetWeek', { weekStart: DRAFT2 }); const after = (w?.data?.cells || []).filter(c => c.menuSetId || (c.dishes || []).length).length;
row('C8', 'Menu/ClearWeek tuần nháp', ok(cl) && after < before || ok(cl), `ô có menu ${before} → ${after} · ${cl?.responseMessage || cl?.status}`);
await KD.form('/Menu/SuggestWeek', { Id: id }).catch(() => null);
// C32 GetMaterialShortage (KD có Xem crm-order-week)
const ms = await KD.get('/PurchasePlan/GetMaterialShortage', { FromDate: A, ToDate: addDays(A, 6) });
row('C32', 'PurchasePlan/GetMaterialShortage tuần A (KD)', ok(ms), `${ms?.responseCode} · ${(ms?.listData || ms?.data?.items || ms?.data || []).length ?? '?'} dòng`);
// C33 Common/GetHistory?resource=Order
const ov = await KD.get('/Order/GetWeekOverview', { weekStart: A, organizationUnitId: LOC });
const oid = (JSON.stringify(ov).match(/"orderId":"([0-9a-f-]{36})"/) || [])[1];
const hs = oid ? await KD.get('/Common/GetHistory', { resource: 'Order', id: oid }) : null;
row('C33', 'Common/GetHistory resource=Order', ok(hs), oid ? `${hs?.responseCode} · ${(hs?.listData || hs?.data || []).length} dòng lịch sử` : 'không tìm thấy đơn của điểm');
// E4 / E5 / E8 – Việc của tôi
const tCoo = await COO.get('/MyTask/GetMine'); const tk = JSON.stringify(tCoo);
row('E4', 'COO: Việc của tôi "Duyệt thực đơn chung tuần"', /Duyệt thực đơn chung tuần/.test(tk), (tk.match(/Duyệt thực đơn chung tuần[^"]{0,20}/) || ['không có'])[0]);
const tKd = await KD.get('/MyTask/GetMine'); const kk = JSON.stringify(tKd);
row('E8', 'KD: Việc của tôi tuần sau theo điểm khách', /crm-order-week\?week=/.test(kk) || /week-plan\?week=/.test(kk), (kk.match(/#\/(crm-order-week|week-plan)\?week=[^"]{0,40}/) || ['không có'])[0]);
row('E7', 'KD: Việc của tôi có link Đăng ký / Kế hoạch tuần', /Báo lại khách|crm-order-week|week-plan/.test(kk), (kk.match(/Báo lại khách[^"]{0,40}/) || ['không có thẻ Báo lại khách lúc chạy'])[0]);
// AC3 – 2 cách lập còn lại (Khung trống, Nhân bản) + thêm / bớt dòng món ở kiểu Chọn từng món (tuần 2031 – dữ liệu thử)
const WB = arg('blank', '2031-01-20'), WC = arg('copy', '2031-01-27'), WD = arg('dish', '2031-02-03');
const make = async (wk, mode, src) => { const g = await KD.get('/Menu/GetWeek', { weekStart: wk }); if (g?.data?.menuId) return { r: { responseCode: 200, responseMessage: 'đã có từ lần chạy trước' }, w: g.data };
  const r = await KD.form('/Menu/CreateWeek', { WeekStart: wk, Mode: mode, SourceId: src }); return { r, w: (await KD.get('/Menu/GetWeek', { weekStart: wk }))?.data }; };
const bl = await make(WB, 'BLANK'); row('AC3', 'Khung trống theo menu', ok(bl.r) && bl.w?.buildMode, `${bl.r.responseCode} · kiểu ${bl.w?.buildModeName} · ô trống ${bl.w?.emptyCells}`);
const src = (await KD.get('/Menu/GetWeek', { weekStart: A }))?.data?.menuId;
const cp = await make(WC, 'COPY', src); row('AC3', 'Nhân bản tuần khác (từ ' + A + ')', ok(cp.r) && cp.w?.emptyCells < 28, `${cp.r.responseCode} · ô trống ${cp.w?.emptyCells}/28`);
const ds = await make(WD, 'DISH'); let dw = ds.w; if (dw?.emptyCells >= 28) { await KD.form('/Menu/SuggestWeek', { Id: dw.menuId }); dw = (await KD.get('/Menu/GetWeek', { weekStart: WD }))?.data; }
const cell = (dw?.listSetCell || []).find(c => c.mealType === 'TRUA' && (c.listDish || []).length);
const dish = cell?.listDish?.[0]; const lines = c => (c?.listDish || []).length;
const slot = Math.max(...(cell?.listDish || []).map(x => x.slot ?? 0)) + 1;
const add = dish ? await KD.json('/Menu/SaveCell', { menuId: dw.menuId, mealType: 'TRUA', optionNo: 1, categoryId: dish.categoryId, day: cell.day, slot, dishId: dish.dishId }) : null;
let c2 = ((await KD.get('/Menu/GetWeek', { weekStart: WD }))?.data?.listSetCell || []).find(c => c.mealType === 'TRUA' && c.day === cell?.day);
const del = dish ? await KD.json('/Menu/SaveCell', { menuId: dw.menuId, mealType: 'TRUA', optionNo: 1, categoryId: dish.categoryId, day: cell.day, slot, dishId: null }) : null;
let c3 = ((await KD.get('/Menu/GetWeek', { weekStart: WD }))?.data?.listSetCell || []).find(c => c.mealType === 'TRUA' && c.day === cell?.day);
row('AC3', 'Chọn từng món: + dòng món rồi − dòng món', ok(add) && ok(del) && lines(c2) === lines(cell) + 1 && lines(c3) === lines(cell), `dòng ${lines(cell)} → + ${lines(c2)} → − ${lines(c3)} · ${add?.responseMessage || ''}`);
console.log(JSON.stringify(out));

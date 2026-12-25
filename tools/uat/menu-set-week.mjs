// MENU-SET-5 (D-207): nghiệm thu luồng THỰC ĐƠN THEO MENU trên một tuần UAT (DB dev) qua API, bằng đúng tài khoản vai trò:
//   NV kinh doanh (uat.sal-sales) lập tuần → Gợi ý cả tuần → Gửi duyệt · COO (uat.coo) Trả lại → NV KD gửi lại → COO Duyệt & công bố ·
//   NV KD đăng ký suất điểm giao [DEMO] (mặc định) + Thêm menu → Xác nhận điểm · quản trị (admin) Chốt đơn → MRP / kế hoạch SX (món của menu thêm
//   đúng số suất, không chia đều) · Đơn chi tiết + đối soát hiện tên menu · Thực đơn tuần: Menu thêm theo khách + Giá vốn & biên.
// Các bước nấu / chia / giao / đối soát thực hiện không phụ thuộc menu – đã chạy mỗi lần ở full-flow (tools/seed-demo).
//
//   node tools/uat/menu-set-week.mjs --week 2027-02-08 [--base http://localhost:5125] [--extra 20] [--qty 80]
//   (mật khẩu: UAT_PASSWORD cho uat.*, DC_PASS cho admin (trống = mặc định DB dev như seed-demo) – từ tools/uat/uat.local.env, không đặt trên dòng lệnh)
// Thoát mã 1 nếu có bước sai.
import './local-env.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const BASE = arg('--base', 'http://localhost:5125').replace(/\/+$/, '') + '/api/';
const WEEK = arg('--week', '');
const QTY = +arg('--qty', '80'), EXTRA = +arg('--extra', '20');
if (!/^\d{4}-\d{2}-\d{2}$/.test(WEEK)) { console.error('Thiếu --week YYYY-MM-DD (thứ Hai, tuần chưa có thực đơn)'); process.exit(2); }

const tokens = {};
async function login(user) {
  const pass = user.startsWith('uat.') ? process.env.UAT_PASSWORD : (process.env.DC_PASS || 'admin');
  const r = await fetch(BASE + 'Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: user, passWord: pass }) });
  const j = await r.json().catch(() => ({}));
  if (!j.data?.token) throw new Error(`Đăng nhập ${user} không được (${r.status})`);
  return (tokens[user] = j.data.token);
}
const as = user => {
  const H = () => ({ Authorization: 'Bearer ' + tokens[user] });
  return {
    get: async (p, q = {}) => (await fetch(BASE + p + '?' + new URLSearchParams(q), { headers: H() })).json(),
    json: async (p, b) => (await fetch(BASE + p, { method: 'POST', headers: { ...H(), 'Content-Type': 'application/json' }, body: JSON.stringify(b) })).json(),
    form: async (p, b) => { const fd = new FormData(); Object.entries(b).forEach(([k, v]) => fd.append(k, String(v))); return (await fetch(BASE + p, { method: 'POST', headers: H(), body: fd })).json(); },
  };
};
const rows = [];
let bad = 0;
const step = (who, what, ok, detail) => { rows.push({ who, what, ok, detail }); if (!ok) bad++; console.log(`${ok ? '✓' : '✗'} [${who}] ${what}${detail ? ' – ' + detail : ''}`); };
const okRes = x => x && x.responseCode === 200;

const SALES = 'uat.sal-sales', COO = 'uat.coo', ADMIN = process.env.DC_USER || 'admin';
await login(SALES); await login(COO); await login(ADMIN);
const S = as(SALES), C = as(COO), A = as(ADMIN);

// 1. Thực đơn tuần: lập → gợi ý → gửi → trả lại → gửi lại → duyệt & công bố
let wk = await S.get('Menu/GetWeek', { WeekStart: WEEK });
if (!wk.data?.menuId) {
  const cr = await S.form('Menu/CreateWeek', { weekStart: WEEK });
  step('NV KD', 'Tạo thực đơn tuần (Gợi ý cả tuần)', okRes(cr), cr.responseMessage);
  wk = await S.get('Menu/GetWeek', { WeekStart: WEEK });
} else step('NV KD', 'Tuần đã có thực đơn', true, `${wk.data.menuCode} · ${wk.data.weekStateName}`);
const menuId = wk.data?.menuId;
if (!menuId) { console.error('Không có thực đơn tuần'); process.exit(1); }
const filled = (wk.data.listSetCell || []).filter(c => c.setId).length;
step('NV KD', 'Ô có menu sau gợi ý', filled > 0, `${filled} / ${(wk.data.listSetCell || []).length} ô · ${wk.data.weekStateName}`);
if (['DRAFT', 'RETURNED'].includes(wk.data.weekState)) {
  const sub = await S.form('Menu/SubmitWeek', { Id: menuId, Note: '[DEMO] MENU-SET-5 gửi lần 1', Seen: 'true' });
  step('NV KD', 'Gửi COO duyệt', okRes(sub), sub.responseMessage);
  const edit = await S.json('Menu/SetCell', { menuId, mealType: 'TRUA', day: 1, setId: null });
  step('NV KD', 'Sửa ô khi đã gửi → bị chặn', !okRes(edit), edit.responseMessage);
  const ret = await C.form('Menu/ReturnWeek', { Id: menuId, Note: '[DEMO] đổi món Trưa T3 cho đa dạng' });
  step('COO', 'Trả lại kèm lý do', okRes(ret), ret.responseMessage);
  const wr = await S.get('Menu/GetWeek', { WeekStart: WEEK });
  step('NV KD', 'Thấy trạng thái Bị trả lại + lý do', wr.data?.weekState === 'RETURNED' && !!wr.data?.returnReason, `${wr.data?.weekStateName} · “${wr.data?.returnReason || ''}”`);
  const sub2 = await S.form('Menu/SubmitWeek', { Id: menuId, Note: '[DEMO] đã sửa theo COO', Seen: 'true' });
  step('NV KD', 'Gửi duyệt lại', okRes(sub2), sub2.responseMessage);
}
wk = await S.get('Menu/GetWeek', { WeekStart: WEEK });
if (wk.data.weekState !== 'PUBLISHED') {
  const pub = await C.form('Menu/ApprovePublish', { Id: menuId, Seen: 'true' });
  step('COO', 'Duyệt & công bố', okRes(pub), pub.responseMessage);
}
wk = await S.get('Menu/GetWeek', { WeekStart: WEEK });
step('NV KD', 'Thực đơn tuần Đã công bố', wk.data.weekState === 'PUBLISHED', `${wk.data.menuCode} · ${wk.data.weekStateName}`);

// 2. Đăng ký suất: điểm giao [DEMO] đầu tiên có Trưa thứ Hai
const ov = await S.get('Order/GetWeekOverview', { WeekStart: WEEK });
let target = null;
for (const c of ov.data?.listCustomer || []) {
  for (const p of c.listPoint) {
    const w = await S.get('Order/GetWeek', { customerId: c.customerId, deliveryLocationId: p.deliveryLocationId, weekStart: WEEK });
    const def = w.data?.listRow.find(r => r.isDefault && r.menuOptionNo && r.mealType === 'TRUA' && r.listCell[0].available && !w.data.listDay[0].locked);
    if (def && /\[DEMO\]/.test(c.customerName || '')) { target = { c, p, def, w: w.data }; break; }
  }
  if (target) break;
}
if (!target) { step('NV KD', 'Tìm điểm giao [DEMO] có Trưa thứ Hai', false); process.exit(1); }
const { c, p, def } = target, day = WEEK, base = { customerId: c.customerId, deliveryLocationId: p.deliveryLocationId };
step('NV KD', 'Điểm giao thử', true, `${c.customerName} / ${p.locationName} · Trưa ${day} · mặc định “${def.listCell[0].setName}”`);
const sv = await S.json('Order/SaveWeek', { ...base, weekStart: WEEK, confirm: false, listCell: [{ mealDate: day, contractMealId: def.contractMealId, shiftId: def.shiftId || null, menuOptionNo: def.menuOptionNo, quantity: QTY }] });
step('NV KD', `Nhập ${QTY} suất mặc định (Nháp)`, okRes(sv), sv.responseMessage);
const opts = await S.get('Order/GetWeekSetOptions', { ...base, mealDate: day, contractMealId: def.contractMealId, ...(def.shiftId ? { shiftId: def.shiftId } : {}) });
const pick = (opts.listData || []).find(o => !o.current && !o.over) || (opts.listData || []).find(o => !o.current);
step('NV KD', 'Menu món ăn thêm được', !!pick, `${(opts.listData || []).length} menu · chọn “${pick?.name}” FC ${pick?.fcPct ?? '–'}%`);
const add = await S.json('Order/SaveWeekSet', { ...base, mealDate: day, contractMealId: def.contractMealId, shiftId: def.shiftId || null, setId: pick.setId, quantity: EXTRA });
step('NV KD', `+ Thêm menu ${EXTRA} suất`, okRes(add), add.responseMessage);
const wk2 = add.data?.week;
const extraRow = wk2?.listRow.find(r => !r.isDefault && r.listCell[0].setId === pick.setId);
const defRow = wk2?.listRow.find(r => r.isDefault && r.contractMealId === def.contractMealId && (r.shiftId || null) === (def.shiftId || null));
step('NV KD', 'Mặc định tự giảm, tổng bữa không đổi', extraRow?.listCell[0].quantity === EXTRA && defRow?.listCell[0].quantity === QTY - EXTRA, `mặc định ${defRow?.listCell[0].quantity} + menu thêm ${extraRow?.listCell[0].quantity} (LC${extraRow?.menuOptionNo})`);
const conf = await S.json('Order/SaveWeek', { ...base, weekStart: WEEK, confirm: true, listCell: wk2.listRow.filter(r => r.listCell[0].available).map(r => ({ mealDate: day, contractMealId: r.contractMealId, shiftId: r.shiftId || null, menuOptionNo: r.menuOptionNo || null, quantity: r.listCell[0].quantity })) });
step('NV KD', 'Xác nhận điểm này', okRes(conf), conf.responseMessage);
const orderId = (conf.data?.week?.listDay || [])[0]?.orderId;
const ow = await S.get('Order/GetWeekOverview', { WeekStart: WEEK });
const pt = ow.data.listCustomer.flatMap(x => x.listPoint).find(x => x.deliveryLocationId === p.deliveryLocationId);
step('NV KD', 'Danh sách tuần: nhãn menu thêm', pt?.extraSets >= 1, (pt?.listExtraText || []).join(' · '));
const dy = await S.get('Order/GetDay', { MealDate: day });
const dr = dy.data?.listCustomer.flatMap(x => x.listRow).find(x => x.deliveryLocationId === p.deliveryLocationId);
step('NV KD', 'Đơn hàng theo ngày: Menu trong ngày', !!dr?.hasExtra && (dr?.menuText || '').includes(pick.name), dr?.menuText);

// 3. Chốt đơn → MRP / kế hoạch SX: món của menu thêm đúng số suất (không chia đều)
const lock = await A.form('Order/Lock', { Id: orderId });
step('Quản trị', 'Chốt đơn (thay job 20:00 D-1)', okRes(lock), lock.responseMessage);
const det = await A.get('Order/GetDetail', { id: orderId });
const lines = det.data?.listLine || det.data?.listOrderLine || [];
const labelOk = lines.some(l => (l.optionDishText || '').startsWith(pick.name + ':'));
step('Quản trị', 'Chi tiết đơn: dòng hiện tên menu', labelOk, lines.map(l => `${l.quantity} × ${(l.optionDishText || '').slice(0, 40)}`).join(' | '));
const wh = await A.get('Warehouse/GetAllData');
const warehouseId = (wh.listData || []).find(w => /chính|tổng|NVL/i.test(w.name || '')) ?.id || (wh.listData || [])[0]?.id;
const mrp = await A.form('MaterialRequirement/Calculate', { ProductionDate: day, WarehouseId: warehouseId, Note: '[DEMO] MENU-SET-5' });
step('Quản trị', 'Tính nhu cầu NL + kế hoạch SX', okRes(mrp), `${mrp.responseMessage} · ${mrp.data?.productionPlanNumber || mrp.data?.productionPlanId || ''}`);
const dishes = mrp.data?.listDish || [];
const extraDishes = (pick.listDish || []), defaultName = def.listCell[0].setName;
const firstExtra = dishes.find(d => d.dishName === extraDishes[0]);
step('Quản trị', `Món đầu của menu thêm “${extraDishes[0]}” = ${EXTRA} phần (± món trùng menu mặc định)`, !!firstExtra && Number(firstExtra.portions) >= EXTRA && Number(firstExtra.bufferPortions || 0) === 0, firstExtra ? `${firstExtra.portions} phần, dự phòng ${firstExtra.bufferPortions || 0}` : 'không có');
const firstDef = dishes.find(d => d.dishName === defaultName);
step('Quản trị', `Món chính menu mặc định “${defaultName}” = ${QTY - EXTRA} phần (tính cả đơn khác cùng ngày nếu có)`, !!firstDef && Number(firstDef.portions) >= QTY - EXTRA, firstDef ? `${firstDef.portions} phần` : 'không có');
step('Quản trị', 'Không cảnh báo chia đều / lựa chọn mất', !(mrp.data?.listWarning || []).some(w => /chia đều|không còn trong thực đơn/i.test(w)), (mrp.data?.listWarning || []).slice(0, 3).join(' | '));

// 4. Thực đơn tuần: Menu thêm theo khách + Giá vốn & biên (COO)
const wk3 = await C.get('Menu/GetWeek', { WeekStart: WEEK });
step('COO', 'Tab Menu thêm theo khách có điểm thử', (wk3.data?.listExtra || []).some(x => x.setName === pick.name), `${(wk3.data?.listExtra || []).length} dòng`);
const mg = await C.get('Menu/GetWeekMargin', { WeekStart: WEEK });
step('COO', 'Giá vốn & biên theo menu / khách', okRes(mg) && (mg.data?.listBySet || []).some(x => x.name === pick.name), `${mg.data?.portions} suất · biên ${mg.data?.marginPct}% · FC ${mg.data?.fcPct}%`);

console.log(`\nKết quả: ${rows.length - bad}/${rows.length} bước đạt`);
console.log(JSON.stringify({ week: WEEK, menuId, orderId, setName: pick.name, planId: mrp.data?.productionPlanId }));
if (process.argv.includes('--md')) console.log('\n| Vai trò | Bước | Kết quả | Chi tiết |\n|---|---|---|---|\n' + rows.map(r => `| ${r.who} | ${r.what} | ${r.ok ? '✓' : '✗'} | ${(r.detail || '').replace(/\|/g, '/')} |`).join('\n'));
process.exit(bad ? 1 : 0);

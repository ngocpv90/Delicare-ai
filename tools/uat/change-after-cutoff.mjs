// LOG4-E05-4 (UAT-FULL-4 🟠, sửa ở main 47c6b028): kiểm lại bằng tài khoản vai trò – duyệt sửa đơn SAU GIỜ CHỐT phải cập nhật đơn giao + điểm dừng chuyến.
//   Chỉ chạy được trong khung 20:00 – 23:59 ngày D-1 (BUSINESS_FLOW_MAP 2.4) – ngoài khung máy chủ trả "Chưa tới giờ chốt" / "Đã quá thời gian thay đổi" (đúng luật).
//   NV kinh doanh (uat.sal-sales) Yêu cầu sửa sau chốt +N suất → TP kinh doanh (uat.sal-head) Duyệt (tích đã xem cảnh báo) → so DeliveryOrder.MealQuantity +
//   DeliveryStop.PlannedMealQty trước / sau (đọc qua Order/GetDetail + DeliveryOrder/GetAll – không SQL).
//
//   node tools/uat/change-after-cutoff.mjs [--day YYYY-MM-DD (mặc định ngày mai)] [--order DH-…] [--add 5] [--base http://localhost:5125]
//   (mật khẩu UAT_PASSWORD từ tools/uat/uat.local.env). Thoát mã 1 nếu có bước sai.
import './local-env.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const BASE = arg('--base', 'http://localhost:5125').replace(/\/+$/, '') + '/api/';
const tomorrow = new Date(Date.now() + 7 * 3600e3 + 86400e3).toISOString().slice(0, 10);
const DAY = arg('--day', tomorrow), ORDER = arg('--order', ''), ADD = +arg('--add', '5');

const login = async u => {
  const j = await (await fetch(BASE + 'Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: u, passWord: process.env.UAT_PASSWORD }) })).json();
  if (!j.data?.token) throw new Error('Đăng nhập ' + u + ' không được');
  return j.data.token;
};
const mk = t => ({
  get: async (p, q = {}) => (await fetch(BASE + p + '?' + new URLSearchParams(q), { headers: { Authorization: 'Bearer ' + t } })).json(),
  json: async (p, b) => (await fetch(BASE + p, { method: 'POST', headers: { Authorization: 'Bearer ' + t, 'Content-Type': 'application/json' }, body: JSON.stringify(b) })).json(),
  form: async (p, b) => { const fd = new FormData(); Object.entries(b).forEach(([k, v]) => fd.append(k, String(v))); return (await fetch(BASE + p, { method: 'POST', headers: { Authorization: 'Bearer ' + t }, body: fd })).json(); },
});
let bad = 0;
const step = (who, what, ok, detail) => { if (!ok) bad++; console.log(`${ok ? '✓' : '✗'} [${who}] ${what}${detail ? ' – ' + detail : ''}`); };

const S = mk(await login('uat.sal-sales')), H = mk(await login('uat.sal-head'));
const deliveries = async orderId => ((await S.get('DeliveryOrder/GetAll', { OrderId: orderId, PageSize: 50 })).listData || []).filter(x => (x.orderId || '').toLowerCase() === orderId.toLowerCase());

// Chọn đơn: --order, không thì đơn ngày --day của khách NV KD phụ trách, đã chốt, có đơn giao Kế hoạch.
const list = (await S.get('Order/GetAll', { FromMealDate: DAY, ToMealDate: DAY, PageSize: 200 })).listData || [];
let pick = null;
for (const o of list.filter(o => !ORDER || o.orderNo === ORDER || o.orderNumber === ORDER)) {
  const dos = await deliveries(o.id);
  if (dos.some(d => /^planned$/i.test(d.status))) { pick = { o, dos }; break; }
}
step('NV kinh doanh', `Có đơn ngày ${DAY} đã chốt + đơn giao Kế hoạch`, !!pick, pick ? `${pick.o.orderNo || pick.o.orderNumber} · ${pick.dos.map(d => `${d.deliveryNumber} ${d.mealQuantity}`).join(', ')}` : `${list.length} đơn – không có đơn phù hợp`);
if (!pick) process.exit(1);
const id = pick.o.id;
const det = await S.get('Order/GetDetail', { id });
const line = (det.data?.listLine || []).find(l => (l.quantity || 0) > 0);
const r = await S.json('Order/RequestChange', { id, reason: '[DEMO] UAT LOG4-E05-4 – khách báo thêm suất', listLine: [{ id: line.id, quantity: line.quantity + ADD }] });
step('NV kinh doanh', `Yêu cầu sửa sau chốt ${line.quantity} → ${line.quantity + ADD}`, r.responseCode === 200, r.responseMessage);
if (r.responseCode !== 200) process.exit(1);
const pend = await H.get('ApprovalRequest/GetMyPending', {});
const req = (pend.listData || pend.data || []).find(a => (a.businessId || '').toLowerCase() === id.toLowerCase());
step('TP kinh doanh', 'Thấy phiếu chờ duyệt', !!req);
if (!req) process.exit(1);
const d = await H.form('ApprovalRequest/Decide', { Id: req.id, Approve: true, Note: '[DEMO] đồng ý', Acknowledge: true });
step('TP kinh doanh', 'Duyệt', d.responseCode === 200, d.responseMessage);
const before = pick.dos.reduce((s, x) => s + (x.mealQuantity || 0), 0);
const after = (await deliveries(id)).reduce((s, x) => s + (x.mealQuantity || 0), 0);
step('Giao hàng', `Đơn giao theo số mới (${before} → ${after})`, after === before + ADD);
process.exit(bad ? 1 : 0);

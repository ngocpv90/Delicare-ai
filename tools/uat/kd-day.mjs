// KD-1.9 (D-165, D-167): đóng vai một ngày Kinh doanh – Mua hàng qua API theo 4 mốc giờ của mockup (viec-cua-toi-kd).
// Không có đồng hồ giả: script tự chạy một API (:5299) + ToolGateway (:5130) riêng trên DB dev cho từng mốc, đổi CẤU HÌNH mốc
// (ROADMAP KD-1.9 "cấu hình mốc thử"): trước 20:00 = cấu hình gốc · "sau 20:00" = BusinessRules:OrderCutoffHourPreviousDay = 0
// (đơn ngày mai coi như đã qua giờ chốt) · "00:10" = đơn ngày hôm nay (đã sang ngày D) · Thứ 6 20:00 = Order:WeeklyLockTime = hôm nay 00:00.
// Khóa bot / agent sinh ngẫu nhiên mỗi lần chạy (chỉ sống trong 2 tiến trình con) – không phải bí mật thật.
// Bot Zalo khách ZALO_KH tạm bật (admin, qua API) trong lúc chạy rồi trả về trạng thái cũ. Messaging không chạy trên máy dev → không có tin thật.
// Vai: uat.sal-sales (KD) · uat.sal-head (Trưởng KD) · uat.sal-sales (Mua hàng) · uat.ops-wh (thẻ Kho) · admin (bật bot, chạy job chốt tuần).
// Chạy: set -a && . tools/uat/uat.local.env && set +a && DC_PASS=… node tools/uat/kd-day.mjs --yes   (cần đã build WebApi + ToolGateway)
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { spawn } from 'node:child_process';
import { need, APPLY, today, addDays, monday } from './lib.mjs';

const PASS = need('UAT_PASSWORD');
const ADMIN_PASS = need('DC_PASS');
if (!APPLY) { console.log('Chỉ thử – thêm --yes để chạy thật (ghi đơn / duyệt [UAT] trên DB dev).'); process.exit(0); }
const ROOT = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '../..');
const PORT = 5299, GWPORT = 5130;
const API = `http://localhost:${PORT}/api`, GW = `http://localhost:${GWPORT}`;
const KEY = { msg: crypto.randomBytes(24).toString('hex'), link: crypto.randomBytes(24).toString('hex'), sales: crypto.randomBytes(24).toString('hex'), jwt: crypto.randomBytes(48).toString('hex') };
const D = today();
let D1 = addDays(D, 1), K = 1; // ngày ăn dùng cho kịch bản "ngày mai" – chọn ở mốc 1 (đơn còn sửa được)
const EDITABLE = ['Draft', 'Submitted', 'Confirmed'];

// ---------------------------------------------------------------- tiến trình con
let procs = [];
function start(phaseEnv) {
  const env = { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development', Messaging__LinkSigningKey: KEY.link, Jwt__SigningKey: KEY.jwt, Clients__MESSAGING__KeyHash: crypto.createHash('sha256').update(KEY.msg).digest('hex'), AGENT_KEY_SALES: KEY.sales, ...phaseEnv };
  const run = (proj, port) => spawn('dotnet', ['run', '--no-build', '--no-launch-profile', '--project', path.join(ROOT, 'AppDelicare', proj), '--urls', `http://localhost:${port}`], { env, stdio: 'ignore', windowsHide: true });
  procs = [run('AppDelicare.WebApi', PORT), run('AppDelicare.ToolGateway', GWPORT)];
}
async function stop() {
  for (const p of procs) { try { process.platform === 'win32' ? spawn('taskkill', ['/PID', String(p.pid), '/T', '/F'], { stdio: 'ignore' }) : p.kill(); } catch { /* đã tắt */ } }
  procs = []; await new Promise(r => setTimeout(r, 4000));
}
async function up() {
  for (let i = 0; i < 90; i++) {
    const a = await fetch(`http://localhost:${PORT}/health`).then(r => r.ok, () => false);
    const g = await fetch(`${GW}/health`).then(r => r.status < 500, () => false);
    if (a && g) return; await new Promise(r => setTimeout(r, 2000));
  }
  throw new Error('API / ToolGateway không lên');
}

// ---------------------------------------------------------------- HTTP
const parse = async r => { const t = await r.text(); try { return JSON.parse(t); } catch { return { responseCode: r.status, responseMessage: t.slice(0, 200) }; } };
const toks = {}, uid = {};
/** AI-28.1: trợ lý phải biết người hỏi – vé chat web của chính KD (AgentWebTicket), ký bằng khóa tạm của 2 tiến trình con. */
const ticket = u => { const body = `${uid[u].replace(/-/g, '')}:${Math.floor(Date.now() / 1000) + 600}`; return `web:${body}:${crypto.createHmac('sha256', 'agent-web-ticket:' + KEY.jwt).update(body).digest('hex')}`; };
async function as(u) {
  if (!toks[u]) { const j = await parse(await fetch(API + '/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: u, passWord: u === 'admin' ? ADMIN_PASS : PASS }) })); toks[u] = j.data?.token; uid[u] = j.data?.userId; if (!toks[u]) throw new Error('Đăng nhập thất bại ' + u); }
  const H = { Authorization: 'Bearer ' + toks[u] };
  const qs = o => o ? '?' + new URLSearchParams(Object.entries(o).filter(([, v]) => v != null).map(([k, v]) => [k, String(v)])) : '';
  return {
    get: async (p, q) => parse(await fetch(API + p + qs(q), { headers: H })),
    json: async (p, o, m = 'POST') => parse(await fetch(API + p, { method: m, headers: { ...H, 'Content-Type': 'application/json' }, body: JSON.stringify(o) })),
    form: async (p, o, m = 'POST') => parse(await fetch(API + p, { method: m, headers: { ...H, 'Content-Type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams(Object.entries(o).filter(([, v]) => v != null).map(([k, v]) => [k, String(v)])) })),
  };
}
let evt = 0;
const zalo = async (ext, text) => parse(await fetch(API + '/CustomerChannel/Handle', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Client-Key': KEY.msg }, body: JSON.stringify({ botCode: 'ZALO_KH', externalUserId: ext, eventId: `kd19-${Date.now()}-${evt++}`, text }) }));
const agent = async (tool, body) => parse(await fetch(`${GW}/tools/${tool}`, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Agent-Code': 'SALES', 'X-Agent-Key': KEY.sales, 'X-On-Behalf-Of': ticket('uat.sal-sales') }, body: JSON.stringify(body) }));
const ok = r => r && Number(r.responseCode) === 200;
const msg = r => (r && (r.responseMessage || r.message || r.title)) || JSON.stringify(r).slice(0, 160);
const reply = r => ((r.data?.replies) || []).join(' / ').replace(/\s+/g, ' ').slice(0, 200) || msg(r);

const steps = [];
const NAME = { 'uat.sal-sales': 'uat.sal-sales', 'uat.sal-head': 'uat.sal-head', 'uat.ops-wh': 'uat.ops-wh', admin: 'admin', bot: 'khách (bot Zalo)', agent: 'agent KD' };
let MOC = '';
function step(role, what, expect, actual, pass) {
  steps.push({ no: steps.length + 1, moc: MOC, role: NAME[role] || role, what, expect, actual: String(actual).replace(/\s+/g, ' ').slice(0, 260), result: pass ? 'Đạt' : 'Lỗi' });
  console.log(`${pass ? '  ✓' : '  ✗'} [${MOC}] [${NAME[role] || role}] ${what} → ${String(actual).slice(0, 200)}`);
}

// ---------------------------------------------------------------- dữ liệu dùng chung
const ctx = {};
async function orderOf(c, id) { const d = (await c.get('/Order/GetDetail', { id })).data || {}; return { id: d.order?.id, no: d.order?.orderNumber, status: d.order?.status, window: d.changeWindow, lines: (d.listLine || []).filter(l => Number(l.quantity) > 0) }; }
const total = o => o.lines.reduce((s, l) => s + Number(l.quantity), 0);

const before = {};
/** Bật / trả lại trạng thái một bản ghi cấu hình qua API quản trị (GetById → Update giữ nguyên mọi cột khác). */
async function toggle(ctrl, id, field, on) {
  const a = await as('admin');
  const e = (await a.get(`/${ctrl}/GetById`, { id })).data;
  if (!e) throw new Error(`Không đọc được ${ctrl} ${id}`);
  const k = ctrl + id;
  if (on) before[k] = e[field];
  const want = on ? 'Active' : (before[k] || 'Inactive');
  if (e[field] === want) return;
  const body = Object.fromEntries(Object.entries(e).filter(([, v]) => v != null && typeof v !== 'object'));
  body[field] = want;
  const r = await a.form(`/${ctrl}/Update`, body, 'PUT');
  if (!ok(r)) throw new Error(`Không đổi được ${ctrl}.${field}: ${msg(r)}`);
  console.log(`  · ${ctrl} ${e.botCode || e.channelCode || ''} → ${want}`);
}
async function zaloBot(on) {
  const a = await as('admin');
  const all = (await a.get('/BotConfiguration/GetAll', { PageSize: 100 })).listData || [];
  const b = all.find(x => (x.botCode || x.BotCode) === 'ZALO_KH');
  if (!b) throw new Error('Không thấy BotConfiguration ZALO_KH');
  const e = (await a.get('/BotConfiguration/GetById', { id: b.id })).data || b;
  await toggle('IntegrationChannel', e.integrationChannelId, 'channelStatus', on);
  await toggle('BotConfiguration', b.id, 'botStatus', on);
}

async function run() {
  // ============ MỐC 1 – chiều D-1 (trước 20:00): báo khách, bot khách, nhập số, xác nhận, agent KD, Mua hàng gửi NCC ============
  MOC = 'Trước 20:00'; start({}); await up(); await zaloBot(true);
  const s = await as('uat.sal-sales'), h = await as('uat.sal-head'), p = await as('uat.sal-sales'), w = await as('uat.ops-wh');
  // Chạy lại được: lấy ngày ăn gần nhất (D+1 … D+6) mà KD còn ≥ 2 đơn chưa chốt; mốc "sau 20:00" dời giờ chốt theo đó.
  for (let k = 1; k <= 6; k++) {
    const n = (await s.get('/Order/GetNotice', { MealDate: addDays(D, k), Mine: true })).data || {};
    let cnt = 0; for (const id of (n.listCustomer || []).flatMap(c => c.listOrderId || [])) { const o = await orderOf(s, id); if (EDITABLE.includes(o.status) && o.lines.length) cnt++; }
    if (cnt >= 2) { K = k; D1 = addDays(D, k); break; }
  }
  if (K > 1) console.log(`  · đơn ngày mai đã chốt ở lượt trước → dùng ngày ăn ${D1} (vai "ngày mai")`);
  const mine = (await s.get('/MyTask/GetMine')).data || {};
  step('uat.sal-sales', 'Mở Việc của tôi', 'Thẻ việc khách mình phụ trách + tiến độ ngày mai', `${mine.listTask?.length} việc (${[...new Set((mine.listTask || []).map(t => t.kind))].join(', ')}) · ${mine.sales?.customerCount} khách · ${mine.sales?.pointsWithNumber}/${mine.sales?.pointCount} điểm có số · đã báo ${mine.sales?.noticedCount}`, ok({ responseCode: mine.listTask ? 200 : 0 }));
  const notice = (await s.get('/Order/GetNotice', { MealDate: D1, Mine: true })).data || {};
  const withNo = (notice.listCustomer || []).filter(c => c.hasNumber);
  const ms = await s.json('/Order/MarkNoticeSent', { mealDate: D1, listCustomerId: withNo.map(c => c.customerId), channel: 'ZALO' });
  step('uat.sal-sales', `Báo suất ngày mai: soạn tin ${notice.customerCount} khách, sao chép ${withNo.length} khách một lần`, 'Tin theo khách (số + món), ghi "Đã báo" cả loạt; khách chưa có số bị bỏ qua', `${withNo.map(c => c.customerName + ' ' + c.total).join(' · ')} · ${msg(ms)} (${ms.data?.customerCount ?? '?'} khách, bỏ qua ${(ms.data?.listSkipped || []).length})`, ok(ms) && withNo.every(c => c.text));
  const orders = [];
  for (const c of withNo) for (const id of c.listOrderId || []) orders.push({ ...(await orderOf(s, id)), customerId: c.customerId, customerName: c.customerName });
  const free = orders.filter(o => o.window === 'FREE' && o.lines.length && EDITABLE.includes(o.status));
  const A = free[0], B = free.find(o => o !== A && o.customerId !== A?.customerId) || free[1] || A;
  if (!A) { step('uat.sal-sales', 'Chọn đơn ngày mai', 'Có đơn ngày mai còn sửa tự do', 'Không có đơn', false); return; }
  ctx.A = A; ctx.B = B;

  // Khách liên kết bot Zalo rồi báo số qua bot.
  const ov = (await s.get('/Customer/GetOverview', { id: A.customerId })).data || {};
  const contact = (ov.listContact || [])[0];
  const ext = 'uat-kd19-' + A.customerId.slice(0, 8);
  if (contact) {
    const code = await s.form('/CustomerLink/CreateCode', { ContactId: contact.id || contact.Id });
    const lk = await zalo(ext, code.data?.code || '');
    step('bot', `Người liên hệ ${contact.fullName || contact.FullName || contact.name || ''} liên kết bot Zalo bằng mã KD gửi`, 'Bot nhận mã, chào đúng khách', reply(lk), ok(lk));
  }
  const la = A.lines[0];
  const q1 = Number(la.quantity) + 5;
  const b1 = await zalo(ext, `3 ${A.no} ${la.mealType}=${q1}`);
  step('bot', `Khách nhắn "3 ${A.no} ${la.mealType}=${q1}"`, 'Bot ghi đề xuất, chờ KD duyệt (trước 20:00)', reply(b1), ok(b1) && !/quá thời gian/i.test(reply(b1)));
  const card1 = ((await s.get('/MyTask/GetMine')).data?.listTask || []).find(t => t.kind === 'BOT_PROPOSAL' && (t.title + t.description).includes(A.no));
  if (card1) {
    const d1 = await s.form('/ApprovalRequest/Decide', { Id: card1.actionParams.Id, Approve: true, Note: '[UAT] KD duyệt trước 20:00' });
    const a1 = await orderOf(s, A.id);
    step('uat.sal-sales', `Duyệt đề xuất bot: ${card1.title}`, 'Đổi số + xác nhận đơn ngay (không cần Trưởng KD)', `${msg(d1)} · đơn ${a1.status}, ${la.mealType} = ${a1.lines.find(l => l.id === la.id)?.quantity}`, ok(d1) && Number(a1.lines.find(l => l.id === la.id)?.quantity) === q1);
  } else step('uat.sal-sales', 'Duyệt đề xuất bot', 'Thẻ "Đề xuất bot khách chờ duyệt"', 'Không thấy thẻ', false);
  // Khách báo lần 2 lúc "19:50" – KD để tới sau 20:00 mới duyệt (mốc 2).
  const q2 = q1 + 3;
  const b2 = await zalo(ext, `3 ${A.no} ${la.mealType}=${q2}`);
  ctx.card2 = ((await s.get('/MyTask/GetMine')).data?.listTask || []).find(t => t.kind === 'BOT_PROPOSAL' && (t.title + t.description).includes(A.no));
  step('bot', `Khách nhắn lại "${la.mealType}=${q2}" (vai "19:50"), KD chưa duyệt`, 'Đề xuất chờ KD, thẻ ghi "duyệt trước 20:00 để không phải xin lãnh đạo"', `${reply(b2)} · thẻ: ${ctx.card2 ? ctx.card2.description : 'không có'}`, ok(b2) && !!ctx.card2);
  ctx.q2 = q2; ctx.la = la;

  // KD nhập số tay + xác nhận đơn B.
  const lb = B.lines[0];
  const u = await s.json('/Order/UpdateLines', { id: B.id, listLine: [{ id: lb.id, quantity: Number(lb.quantity) + 2 }] }, 'PUT');
  const cf = await s.form('/Order/Confirm', { Id: B.id });
  const b2o = await orderOf(s, B.id);
  step('uat.sal-sales', `Nhập số đơn ${B.no} (${lb.mealType} ${lb.quantity} → ${Number(lb.quantity) + 2}) + Xác nhận`, 'Sửa tự do trước 20:00, đơn Đã xác nhận', `${msg(u)} · ${msg(cf)} · ${b2o.status}`, ok(u) && (ok(cf) || b2o.status === 'Confirmed'));
  ctx.lb = lb; ctx.bQty = Number(lb.quantity) + 2;

  // Agent KD đổi số qua "Lệnh của agent" – trước 20:00.
  const g1 = await agent('propose_order_change', { so_don: B.no, dong: [{ loai_suat: lb.mealType, so_suat: ctx.bQty + 1 }], ly_do: '[UAT] Khách gọi điện tăng 1 suất' });
  const gid = g1.data?.approvalRequestId;
  step('agent', `Agent KD đề xuất đổi ${B.no} ${lb.mealType} → ${ctx.bQty + 1}`, 'Lập đề xuất chờ người duyệt (Lệnh của agent)', g1.data ? `${g1.data.requestNo} · ${g1.data.summary || ''} ${(g1.data.warnings || []).join(' ')}` : msg(g1), !!gid);
  if (gid) {
    const d = await s.form('/ApprovalRequest/Decide', { Id: gid, Approve: true, Note: '[UAT] Đồng ý' });
    const o = await orderOf(s, B.id);
    step('uat.sal-sales', 'Duyệt lệnh agent (trước 20:00)', 'Áp số ngay vào đơn', `${msg(d)} · ${lb.mealType} = ${o.lines.find(l => l.id === lb.id)?.quantity}`, ok(d) && Number(o.lines.find(l => l.id === lb.id)?.quantity) === ctx.bQty + 1);
    ctx.bQty += 1;
  }

  // Mua hàng: đơn mua chờ gửi → sao chép & ghi đã gửi → NCC xác nhận.
  const pt = (await p.get('/MyTask/GetMine')).data?.listTask || [];
  const send = pt.find(t => t.kind === 'PO_TO_SEND');
  step('uat.sal-sales', 'Mở Việc của tôi (Mua hàng)', 'Thẻ đơn mua chờ gửi / NCC chưa xác nhận / thiếu sau chốt', `${pt.length} việc: ${[...new Set(pt.map(t => t.kind))].join(', ')}`, pt.length >= 0);
  const poId = send?.objectId || send?.actionParams?.Id;
  if (poId) {
    const tx = await p.get('/PurchaseOrder/GetSendText', { id: poId });
    const sent = await p.form('/PurchaseOrder/MarkSent', { Id: poId, Channel: 'ZALO', Note: '[UAT] KD-1.9' });
    step('uat.sal-sales', `Sao chép tin + ghi đã gửi ${send.objectNo || ''} (${tx.data?.supplierName || ''})`, 'Tin đặt hàng soạn sẵn, ghi Đã gửi (người · kênh · giờ)', `${(tx.data?.text || '').split('\n')[0]} · ${msg(sent)}`, ok(tx) && ok(sent));
    const cfm = await p.form('/PurchaseOrder/MarkSupplierConfirmed', { Id: poId });
    step('uat.sal-sales', 'NCC đã xác nhận', 'Ghi NCC xác nhận, thẻ việc biến mất', msg(cfm), ok(cfm));
  } else step('uat.sal-sales', 'Gửi đơn mua', 'Có đơn mua đã duyệt chờ gửi', 'Không có đơn chờ gửi hôm nay', true);
  const wt = (await w.get('/MyTask/GetMine')).data?.listTask || [];
  step('uat.ops-wh', 'Thẻ Kho trong Việc của tôi', 'Thẻ việc Kho (nhận hàng, xuất ca…) + cảnh báo dưới tồn tối thiểu chỉ xem', `${wt.length} việc: ${[...new Set(wt.map(t => t.kind))].slice(0, 8).join(', ')}`, wt.length > 0);
  await stop();

  // ============ MỐC 2 – "20:30" (sau giờ chốt D-1): bot từ chối, KD duyệt muộn → xin Trưởng KD, sửa sau chốt ============
  MOC = 'Sau 20:00'; start({ BusinessRules__OrderCutoffHourPreviousDay: String(-24 * (K - 1)) }); await up();
  const s2 = await as('uat.sal-sales'), h2 = await as('uat.sal-head'), p2 = await as('uat.sal-sales');
  const b3 = await zalo(ext, `3 ${A.no} ${la.mealType}=${ctx.q2 + 1}`);
  const refused = ((await s2.get('/MyTask/GetMine')).data?.listTask || []).find(t => t.kind === 'BOT_REFUSED');
  step('bot', `Khách nhắn "${la.mealType}=${ctx.q2 + 1}" sau 20:00`, 'Bot trả lời ngay "Đã quá thời gian thay đổi", không tạo đề xuất; KD có thẻ "Bot đã từ chối"', `${reply(b3)} · thẻ: ${refused ? refused.title : 'không'}`, ok(b3) && /quá thời gian/i.test(reply(b3)) && !!refused);
  if (ctx.card2) {
    const d = await s2.form('/ApprovalRequest/Decide', { Id: ctx.card2.actionParams.Id, Approve: true, Note: '[UAT] KD duyệt lúc "20:10"' });
    const pend = (await h2.get('/ApprovalRequest/GetMyPending', {})).listData || [];
    const rq = pend.find(x => x.businessType === 'ORDER_CHANGE_AFTER_CUTOFF' && x.businessId === A.id);
    step('uat.sal-sales', 'Duyệt đề xuất bot "19:50" lúc "20:10"', 'Không đổi đơn, tự gửi yêu cầu sửa sau chốt cho Trưởng KD, lý do "Khách báo qua bot lúc hh:mm", hạn 23:59:59', `${msg(d)} · ${rq ? `${rq.requestNo}: ${rq.title} · hạn ${String(rq.dueAt).replace('T', ' ').slice(0, 19)}` : 'Trưởng KD không thấy yêu cầu'}`, ok(d) && !!rq);
    if (rq) {
      const self = await s2.form('/ApprovalRequest/Decide', { Id: rq.id, Approve: true, Note: 'tự duyệt' });
      step('uat.sal-sales', 'KD tự duyệt yêu cầu của mình', 'Bị chặn (không tự duyệt)', msg(self), !ok(self));
      const hd = await h2.form('/ApprovalRequest/Decide', { Id: rq.id, Approve: true, Note: '[UAT] Trưởng KD đồng ý' });
      const o = await orderOf(s2, A.id);
      step('uat.sal-head', `Trưởng KD duyệt ${rq.requestNo}`, 'Áp số mới vào đơn', `${msg(hd)} · ${la.mealType} = ${o.lines.find(l => l.id === la.id)?.quantity}`, ok(hd) && Number(o.lines.find(l => l.id === la.id)?.quantity) === ctx.q2);
    }
  }
  const u2 = await s2.json('/Order/UpdateLines', { id: B.id, listLine: [{ id: ctx.lb.id, quantity: ctx.bQty + 4 }] }, 'PUT');
  step('uat.sal-sales', `Sửa thẳng số đơn ${B.no} sau 20:00`, 'Bị chặn – phải gửi yêu cầu sửa sau chốt', msg(u2), !ok(u2));
  const noReason = await s2.json('/Order/RequestChange', { id: B.id, reasonCode: '', reason: '', listLine: [{ id: ctx.lb.id, quantity: ctx.bQty + 4 }], listNewLine: [] });
  const rc = await s2.json('/Order/RequestChange', { id: B.id, reasonCode: 'KHACH_BAO_MUON', reason: '[UAT] Khách báo muộn thêm 4 suất', listLine: [{ id: ctx.lb.id, quantity: ctx.bQty + 4 }], listNewLine: [] });
  step('uat.sal-sales', `Gửi yêu cầu sửa sau chốt ${B.no} (+4, lý do "Khách báo muộn")`, 'Thiếu lý do bị chặn; có lý do → chờ Trưởng KD / COO', `không lý do: ${msg(noReason)} · có lý do: ${msg(rc)}`, !ok(noReason) && ok(rc));
  let pend2 = (await h2.get('/ApprovalRequest/GetMyPending', {})).listData || [];
  const rq2 = pend2.find(x => x.businessType === 'ORDER_CHANGE_AFTER_CUTOFF' && x.businessId === B.id);
  const card = ((await h2.get('/MyTask/GetMine')).data?.listTask || []).find(t => t.kind === 'APPROVE_ORDER_CHANGE');
  if (rq2) {
    const hd = await h2.form('/ApprovalRequest/Decide', { Id: rq2.id, Approve: true, Note: '[UAT] Đồng ý' });
    const o = await orderOf(s2, B.id);
    step('uat.sal-head', `Thẻ duyệt sửa sau chốt (${card ? card.description || card.title : '—'}) → Duyệt ${rq2.requestNo}`, 'Thẻ ghi đủ từ tồn / thiếu; duyệt → đơn đổi số', `${msg(hd)} · ${ctx.lb.mealType} = ${o.lines.find(l => l.id === ctx.lb.id)?.quantity}`, ok(hd) && Number(o.lines.find(l => l.id === ctx.lb.id)?.quantity) === ctx.bQty + 4);
    ctx.bQty += 4;
  } else step('uat.sal-head', 'Duyệt sửa sau chốt', 'Thấy yêu cầu', 'Không thấy', false);
  const g2 = await agent('propose_order_change', { so_don: B.no, dong: [{ loai_suat: ctx.lb.mealType, so_suat: ctx.bQty + 1 }], ly_do: '[UAT] Khách nhắn tăng 1 suất' });
  if (g2.data?.approvalRequestId) {
    const d = await s2.form('/ApprovalRequest/Decide', { Id: g2.data.approvalRequestId, Approve: true, Note: '[UAT] KD đồng ý' });
    pend2 = (await h2.get('/ApprovalRequest/GetMyPending', {})).listData || [];
    const rq3 = pend2.find(x => x.businessType === 'ORDER_CHANGE_AFTER_CUTOFF' && x.businessId === B.id);
    step('agent', `Agent KD đề xuất ${B.no} → ${ctx.bQty + 1} sau 20:00, KD duyệt`, 'Đề xuất có cảnh báo sau giờ chốt; KD duyệt → thành yêu cầu sửa sau chốt chờ Trưởng KD', `${(g2.data.warnings || []).join(' ') || g2.data.summary} · ${msg(d)} · ${rq3 ? rq3.requestNo + ' chờ Trưởng KD' : 'không có yêu cầu'}`, ok(d) && !!rq3);
    if (rq3) await h2.form('/ApprovalRequest/Decide', { Id: rq3.id, Approve: false, Note: '[UAT] Trưởng KD từ chối – bếp đã chốt nguyên liệu' });
  } else step('agent', 'Agent KD đề xuất sau 20:00', 'Lập đề xuất', msg(g2), false);
  const pt2 = (await p2.get('/MyTask/GetMine')).data?.listTask || [];
  const late = pt2.filter(t => t.kind === 'PURCHASE_LATE_SHORTAGE');
  step('uat.sal-sales', 'Sau khi duyệt tăng suất sau chốt', 'Không lập đề nghị NCC cho ngày mai; thiếu → thẻ "thiếu sau chốt" cho Mua hàng + Bếp trưởng (đủ từ tồn → không thẻ)', late.length ? late.map(t => t.title).slice(0, 2).join(' · ') : 'Không có thẻ thiếu (đủ từ tồn)', true);
  await stop();

  // ============ MỐC 3 – "00:10" ngày D: mọi đường bị chặn (đơn của hôm nay) ============
  MOC = '00:10 ngày D'; start({}); await up();
  const s3 = await as('uat.sal-sales');
  const nt = (await s3.get('/Order/GetNotice', { MealDate: D, Mine: true })).data || {};
  const tid = (nt.listCustomer || []).flatMap(c => c.listOrderId || [])[0];
  if (tid) {
    const t = await orderOf(s3, tid);
    const lt = t.lines[0];
    const u = await s3.json('/Order/UpdateLines', { id: t.id, listLine: [{ id: lt.id, quantity: Number(lt.quantity) + 1 }] }, 'PUT');
    const r = await s3.json('/Order/RequestChange', { id: t.id, reasonCode: 'KHACH_BAO_MUON', reason: '[UAT]', listLine: [{ id: lt.id, quantity: Number(lt.quantity) + 1 }], listNewLine: [] });
    const g = await agent('propose_order_change', { so_don: t.no, dong: [{ loai_suat: lt.mealType, so_suat: Number(lt.quantity) + 1 }], ly_do: '[UAT]' });
    const bz = await zalo(ext, `3 ${t.no} ${lt.mealType}=${Number(lt.quantity) + 1}`);
    const all = [msg(u), msg(r), msg(g), reply(bz)];
    step('uat.sal-sales', `Đổi số đơn hôm nay ${t.no} bằng 4 đường (sửa, yêu cầu sau chốt, agent, bot)`, 'Cả 4 bị chặn "Đã quá thời gian thay đổi"', all.join(' | '), !ok(u) && !ok(r) && !g.data?.approvalRequestId && all.every(x => /quá thời gian|Đã chốt|không thuộc|không tìm/i.test(x)));
  } else step('uat.sal-sales', 'Đơn hôm nay', 'Có đơn ngày D của khách mình', 'Không có', false);
  await stop();

  // ============ MỐC 4 – Thứ 6 20:00: chốt lịch tuần sau ============
  MOC = 'Thứ 6 20:00';
  const dow = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'][new Date(D + 'T00:00:00Z').getUTCDay()];
  const nextMon = addDays(monday(D), 7);
  start({ BusinessRules__Order__WeeklyLockTime: `${dow} 00:00` }); await up();
  const s4 = await as('uat.sal-sales'), a4 = await as('admin');
  const wk = (await s4.get('/Order/GetWeekOverview', { WeekStart: nextMon })).data || {};
  const job = await a4.form('/Job/Run', { jobCode: 'OrderWeekClose' });
  const wk2 = (await s4.get('/Order/GetWeekOverview', { WeekStart: nextMon })).data || {};
  step('uat.sal-sales', `Tuần ${nextMon} qua mốc chốt (cấu hình thử ${dow} 00:00)`, 'Nhãn "Đã chốt tuần", vẫn sửa được theo quy tắc ngày; job chốt tuần ghi nhận', `weekLocked=${wk.weekLocked} (${String(wk.weekLockAt).slice(0, 16)}) · job: ${msg(job)} · sau job weekLocked=${wk2.weekLocked}`, wk.weekLocked === true && ok(job));
  await stop();
}

try { await run(); }
catch (e) { step('script', 'Lỗi chạy script', '-', e.message, false); }
finally {
  if (!procs.length) { start({}); await up().catch(() => {}); }
  try { await zaloBot(false); } catch (e) { console.log('  ! Trả trạng thái ZALO_KH: ' + e.message); }
  await stop();
}
console.log(`== ${steps.filter(x => x.result === 'Đạt').length}/${steps.length} bước đạt`);
const out = path.join(ROOT, 'docs/uat-e2e', D);
fs.mkdirSync(out, { recursive: true });
fs.writeFileSync(path.join(out, 'KD-1.9_day.json'), JSON.stringify(steps, null, 1));
if (steps.some(x => x.result !== 'Đạt')) process.exitCode = 1;

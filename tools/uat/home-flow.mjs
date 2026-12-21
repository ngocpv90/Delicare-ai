// HOME-1.5 (D-200, DoD §4.6 điểm 9): UAT-E2E luồng TRANG CHỦ & GIAO VIỆC (BUSINESS_FLOW_MAP mục 13) qua API, bằng đúng tài khoản vai trò uat.*:
//   13.1 mọi vai đăng nhập → trang đầu `home`, 4 khối tải được (Tổng quan khâu · Việc tôi cần làm · Công của tôi · Việc được giao);
//   13.3 trưởng bộ phận giao việc trong phạm vi (ngoài phạm vi / không làm trưởng → chặn) · COO giao theo vai;
//   13.4 Nhận làm · 13.5 Báo xong (MANUAL bắt buộc ghi kết quả) · 13.6 Nhắc (chỉ người giao, giãn 2 giờ) · Hủy (người giao) · người ngoài không thao tác được.
//
//   node tools/uat/home-flow.mjs [--base http://localhost:5125] [--md đường-dẫn-biên-bản.md]
//   (mật khẩu: UAT_PASSWORD từ tools/uat/uat.local.env – không đặt trên dòng lệnh). Việc tạo ra gắn [DEMO] trong tiêu đề. Thoát mã 1 nếu có bước sai.
import fs from 'node:fs';
import './local-env.mjs';
import { ROLES } from './roles.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const BASE = arg('--base', 'http://localhost:5125').replace(/\/+$/, '') + '/api/';
const MD = arg('--md', '');

const tokens = {}, logins = {};
async function login(user) {
  if (tokens[user]) return tokens[user];
  const r = await fetch(BASE + 'Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: user, passWord: process.env.UAT_PASSWORD }) });
  const j = await r.json().catch(() => ({}));
  if (!j.data?.token) throw new Error(`Đăng nhập ${user} không được (${r.status})`);
  logins[user] = j.data;
  return (tokens[user] = j.data.token);
}
const as = user => {
  const H = () => ({ Authorization: 'Bearer ' + tokens[user] });
  const parse = async r => { const t = await r.text(); try { return { http: r.status, ...JSON.parse(t) }; } catch { return { http: r.status, responseMessage: t.slice(0, 120) }; } };
  return {
    get: async (p, q = {}) => parse(await fetch(BASE + p + '?' + new URLSearchParams(q), { headers: H() })),
    form: async (p, b) => { const fd = new FormData(); Object.entries(b).forEach(([k, v]) => v != null && fd.append(k, String(v))); return parse(await fetch(BASE + p, { method: 'POST', headers: H(), body: fd })); },
  };
};
const rows = [];
let bad = 0;
const step = (who, what, ok, detail) => { rows.push({ who, what, ok, detail }); if (!ok) bad++; console.log(`${ok ? '✓' : '✗'} [${who}] ${what}${detail ? ' – ' + detail : ''}`); };
const okRes = x => x && x.responseCode === 200;
const denied = x => x && (x.http >= 400 || (x.responseCode && x.responseCode !== 200));
const stamp = new Date(Date.now() + 7 * 3600e3).toISOString().slice(0, 16).replace('T', ' '); // giờ Việt Nam
const due = new Date(Date.now() + 26 * 3600e3); const dueStr = due.toISOString().slice(0, 10) + 'T17:00:00';

// ---- 13.1 Mọi vai: trang đầu + 4 khối ----
for (const r of ROLES) {
  try { await login(r.user); } catch (e) { step(r.group, 'Đăng nhập', false, e.message); continue; }
  const X = as(r.user), d = logins[r.user];
  const [flow, my, month, board] = await Promise.all([
    X.get('Agent/GetHomeFlow'), X.get('MyTask/GetMine'), X.get('AttendanceEvent/GetMyMonth'), X.get('WorkTask/GetBoard')]);
  const home = d.homeScreen ?? d.HomeScreen;
  const steps = flow.data?.listStep || flow.data?.steps || [];
  const ok = home === 'home' && okRes(flow) && okRes(my) && okRes(month) && okRes(board);
  step(r.group, 'Trang đầu = Trang chủ, 4 khối tải được', ok,
    `trang đầu ${home} · khâu ${steps.length || '?'} · việc cần làm ${okRes(my) ? 'OK' : my.http} · công tháng ${month.data?.hasEmployee === false ? 'không hồ sơ' : okRes(month) ? 'OK' : month.http} · việc được giao ${okRes(board) ? `giao cho tôi ${board.data.countMine}` : board.http}`);
}

// ---- 13.3 → 13.6 Giao việc trong Bếp ----
const HEAD = 'uat.ops-kit-head', STAFF = 'uat.ops-kit', OTHER = 'uat.fin-acc', COO = 'uat.coo', SALES = 'uat.sal-sales', SALES_HEAD = 'uat.sal-head';
for (const u of [HEAD, STAFF, OTHER, COO, SALES, SALES_HEAD]) await login(u);
const H = as(HEAD), S = as(STAFF), O = as(OTHER), C = as(COO), SS = as(SALES);

const opt = await H.get('WorkTask/GetAssignOptions');
const staffName = ROLES.find(r => r.user === STAFF).fullName, otherName = ROLES.find(r => r.user === OTHER).fullName;
const staffOpt = (opt.data?.listUser || []).find(u => (u.name || '').includes(staffName.replace('[UAT] ', '')));
const otherOpt = (opt.data?.listUser || []).find(u => (u.name || '').includes(otherName.replace('[UAT] ', '')));
step('Bếp trưởng', 'Được giao việc trong phạm vi Bếp', opt.data?.canAssign === true && !!staffOpt,
  `phạm vi ${opt.data?.scopeName || '?'} · ${opt.data?.listUser?.length ?? 0} người · có NV bếp: ${!!staffOpt} · có NV kế toán (ngoài phạm vi): ${!!otherOpt}`);
step('Bếp trưởng', 'Người ngoài bộ phận không nằm trong danh sách giao', !otherOpt);

const sOpt = await S.get('WorkTask/GetAssignOptions');
step('NV bếp', 'Không làm trưởng → không có quyền giao', sOpt.data?.canAssign !== true);
const sCreate = await S.form('WorkTask/Create', { title: `[DEMO] HOME-1.5 NV tự giao ${stamp}`, assigneeUserId: staffOpt?.id, dueAt: dueStr, severity: 'NORMAL' });
step('NV bếp', 'Tạo việc → bị chặn', denied(sCreate), sCreate.responseMessage || sCreate.http);

const coOther = await C.get('WorkTask/GetAssignOptions');
const otherId = (coOther.data?.listUser || []).find(u => (u.name || '').includes(otherName.replace('[UAT] ', '')))?.id;
if (otherId) {
  const out = await H.form('WorkTask/Create', { title: `[DEMO] HOME-1.5 giao ngoài phạm vi ${stamp}`, assigneeUserId: otherId, dueAt: dueStr, severity: 'NORMAL' });
  step('Bếp trưởng', 'Giao cho NV kế toán (ngoài phạm vi) → bị chặn', denied(out), out.responseMessage);
}
const noTitle = await H.form('WorkTask/Create', { title: '', assigneeUserId: staffOpt?.id, dueAt: dueStr });
step('Bếp trưởng', 'Thiếu nội dung → bị chặn', denied(noTitle), noTitle.responseMessage);

const t1 = await H.form('WorkTask/Create', { title: `[DEMO] HOME-1.5 Vệ sinh tủ mát khu sơ chế ${stamp}`, description: 'Kiểm tra gioăng cửa, ghi nhiệt độ sau vệ sinh', assigneeUserId: staffOpt?.id, dueAt: dueStr, severity: 'WARN' });
const id1 = t1.data?.id || t1.data;
step('Bếp trưởng', 'Giao việc cho NV bếp', okRes(t1) && !!id1, t1.responseMessage || '');

let sb = await S.get('WorkTask/GetBoard');
const mine1 = (sb.data?.listMine || []).find(x => x.id === id1);
step('NV bếp', 'Thấy việc ở "Giao cho tôi" (Mới, nhận làm được)', !!mine1 && mine1.status === 'NEW' && mine1.canAccept, mine1 ? `${mine1.taskNo} · ${mine1.status}` : 'không thấy');

const oAcc = await O.form('WorkTask/Accept', { id: id1 });
step('NV kế toán', 'Người ngoài Nhận làm → bị chặn', denied(oAcc), oAcc.responseMessage || oAcc.http);
const nudge0 = await S.form('WorkTask/Nudge', { id: id1 });
step('NV bếp', 'Người nhận bấm Nhắc → bị chặn (chỉ người giao)', denied(nudge0), nudge0.responseMessage || nudge0.http);

const acc = await S.form('WorkTask/Accept', { id: id1 });
step('NV bếp', 'Nhận làm (Mới → Đang làm)', okRes(acc), acc.responseMessage);
const n1 = await H.form('WorkTask/Nudge', { id: id1 });
step('Bếp trưởng', 'Nhắc lần 1', okRes(n1), n1.responseMessage);
const n2 = await H.form('WorkTask/Nudge', { id: id1 });
step('Bếp trưởng', 'Nhắc lần 2 trong 2 giờ → bị chặn', denied(n2), n2.responseMessage);
const d0 = await S.form('WorkTask/Done', { id: id1, note: '' });
step('NV bếp', 'Báo xong không ghi kết quả → bị chặn', denied(d0), d0.responseMessage);
const d1 = await S.form('WorkTask/Done', { id: id1, note: '[DEMO] Đã vệ sinh, nhiệt độ sau 30 phút 3 °C' });
step('NV bếp', 'Báo xong có kết quả', okRes(d1), d1.responseMessage);
const hb = await H.get('WorkTask/GetBoard');
const sent1 = (hb.data?.listSent || []).find(x => x.id === id1) || (await H.get('WorkTask/GetById', { id: id1 })).data;
step('Bếp trưởng', 'Tab "Tôi đã giao": Đã xong, có kết quả, hết nút Nhắc / Hủy', sent1?.status === 'DONE' && !!sent1?.resultNote && !sent1?.canNudge && !sent1?.canCancel,
  sent1 ? `${sent1.status} · ${sent1.resultNote}` : 'không thấy');

const t2 = await H.form('WorkTask/Create', { title: `[DEMO] HOME-1.5 việc sẽ hủy ${stamp}`, assigneeUserId: staffOpt?.id, dueAt: dueStr, severity: 'NORMAL' });
const id2 = t2.data?.id || t2.data;
const sc = await S.form('WorkTask/Cancel', { id: id2, note: 'thử' });
step('NV bếp', 'Người nhận Hủy → bị chặn', denied(sc), sc.responseMessage || sc.http);
const hc = await H.form('WorkTask/Cancel', { id: id2, note: '[DEMO] giao nhầm' });
step('Bếp trưởng', 'Người giao Hủy', okRes(hc), hc.responseMessage);

// ---- COO giao theo vai (toàn công ty) ----
const copt = coOther;
const salesGroup = (copt.data?.listGroup || []).find(g => /kinh doanh/i.test(g.name) && !/trưởng|tp/i.test(g.name));
step('COO', 'Phạm vi toàn công ty, có danh sách vai', copt.data?.company === true && !!salesGroup, `${copt.data?.scopeName || ''} · ${copt.data?.listGroup?.length ?? 0} vai · ${salesGroup?.name || 'không thấy vai NV kinh doanh'}`);
const t3 = await C.form('WorkTask/Create', { title: `[DEMO] HOME-1.5 Gọi khách xác nhận suất Tết ${stamp}`, assigneeGroupId: salesGroup?.id, dueAt: dueStr, severity: 'HOT' });
const id3 = t3.data?.id || t3.data;
step('COO', 'Giao việc cho vai NV kinh doanh', okRes(t3), t3.responseMessage);
const ssb = await SS.get('WorkTask/GetBoard');
const m3 = (ssb.data?.listMine || []).find(x => x.id === id3);
step('NV kinh doanh', 'Thấy việc giao theo vai ở "Giao cho tôi"', !!m3, m3 ? `${m3.taskNo} · ${m3.assigneeGroupName}` : 'không thấy');
const a3 = await SS.form('WorkTask/Accept', { id: id3 });
step('NV kinh doanh', 'Nhận làm việc của vai', okRes(a3), a3.responseMessage);
const cb = await C.get('WorkTask/GetBoard');
step('COO', 'Tab Toàn công ty có số theo bộ phận', okRes(cb) && cb.data.countAll > 0, `toàn công ty ${cb.data?.countAll} việc · ${(cb.data?.listDept || []).length} bộ phận`);
const hc3 = await C.form('WorkTask/Cancel', { id: id3, note: '[DEMO] dọn dữ liệu UAT' });
step('COO', 'Hủy việc thử (dọn)', okRes(hc3), hc3.responseMessage);

console.log(`\n${rows.length - bad}/${rows.length} bước đạt`);
if (MD) {
  const md = [`# HOME-1.5 – UAT-E2E Trang chủ & giao việc (${stamp})`, '', `Chạy: \`node tools/uat/home-flow.mjs --md ...\` trên ${BASE.replace('/api/', '')} (DB dev). Kết quả **${rows.length - bad} / ${rows.length}** bước đạt.`, '',
    '| # | Vai | Bước | Kết quả | Chi tiết |', '|---|---|---|---|---|',
    ...rows.map((r, i) => `| ${i + 1} | ${r.who} | ${r.what} | ${r.ok ? '✓' : '✗'} | ${String(r.detail ?? '').replace(/\|/g, '/')} |`)].join('\n');
  fs.mkdirSync(MD.replace(/[\\/][^\\/]+$/, ''), { recursive: true }); fs.writeFileSync(MD, md + '\n');
}
process.exit(bad ? 1 : 0);

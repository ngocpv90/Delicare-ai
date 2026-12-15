// UAT-ROLE-1.4 (D-146 j): đăng nhập lần lượt 19 tài khoản uat.* + khách lẻ → kiểm: đăng nhập được, KHÔNG bị bắt đổi mật khẩu, đúng 1 nhóm, đã gắn
// nhân viên, menu nhận được (nhóm / màn – theo ma trận MENU-5 trên DB), việc chờ duyệt của chính mình (GetMyPending), không thấy yêu cầu do chính mình gửi (D-79 a5),
// việc chờ không qua hộp duyệt (nhân viên kho: PO chờ nhận · QA: kiểm tra hàng nhập · OPS-LOG: chuyến · bán hàng: đơn khách lẻ).
//   DC_PASS=… UAT_PASSWORD=… node tools/uat/check-roles.mjs [--doc]     # --doc: ghi docs/claude/UAT_ROLES.md (không có mật khẩu)
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { guard, admin, token, client, list, today, API } from './lib.mjs';
import { ROLES, RETAIL, MULTI } from './roles.mjs';

await guard();
const PASS = process.env.UAT_PASSWORD || process.env.UAT_PASS;
if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const A = await admin();
const T = today();

// Loại duyệt theo nhóm (Seeds.Menu5.cs Approvers5 – D-79 d) – để ghi tài liệu.
const APPROVE = {
  CEO: ['Hợp đồng', 'Chính sách giá', 'Phiếu mua', 'Duyệt SOP'],
  COO: ['Đơn sửa sau chốt', 'Công thức', 'Thực đơn', 'Đổi món', 'Kế hoạch SX', 'Điều chỉnh tồn', 'Phiếu mua', 'Kiểm kê cấp 1', 'Nghỉ / đổi ca', 'Mở lại đối soát', 'Mở khóa kỳ', 'Xếp xe thiếu thực đơn', 'Lệnh agent', 'Duyệt SOP'],
  'SAL-HEAD': ['Đơn sửa sau chốt', 'Lệnh agent', 'Duyệt SOP'], 'OPS-SCM-HEAD': ['Kiểm kê cấp 1', 'Xếp xe thiếu thực đơn', 'Lệnh agent', 'Duyệt SOP'],
  'FIN-ACC': ['Kiểm kê cấp 2', 'Duyệt SOP'], 'FIN-HR': ['Nghỉ / đổi ca', 'Lệnh agent', 'Duyệt SOP'], 'FIN-IT': ['Tài khoản (tạo / mở lại / đổi nhóm)'],
  QA: ['Kiểm tra hàng nhập', 'Mẻ nấu (QC)', 'Lô nguyên liệu', 'Lệnh agent', 'Duyệt SOP'], 'OPS-WH': ['Lệnh agent', 'Duyệt SOP'], 'OPS-KIT': ['Lệnh agent', 'Duyệt SOP'],
  'OPS-LOG': ['Lệnh agent', 'Duyệt SOP'], 'OPS-SCM': ['Lệnh agent'], 'OPS-PLAN': ['Lệnh agent'], 'OPS-POS': ['Lệnh agent'], 'SAL-SALES': ['Lệnh agent'], 'SAL-CON': ['Lệnh agent'], 'SAL-CS': ['Lệnh agent'],
};
// Luồng cần thử (UAT_CHECKLIST.md) + chứng từ [UAT] chờ sẵn (tools/uat/seed-pending.mjs).
const FLOW = {
  CEO: ['Duyệt / từ chối phiếu mua [UAT-L3PM] (Phê duyệt › Phiếu mua)', 'Bảng điều hành, Trung tâm Agent'],
  'CEO-PMO': ['Xem Bảng điều hành / báo cáo (chỉ xem)'],
  COO: ['Duyệt kế hoạch SX bị giữ lại (D+3)', 'Duyệt từng phần / từ chối phiếu mua [UAT-L3PM]', 'Duyệt đơn sửa sau chốt [UAT-L1] (cùng Trưởng KD)', 'Duyệt / từ chối đơn nghỉ (cùng Nhân sự)'],
  'OPS-PLAN': ['Kế hoạch sản xuất 7 ngày, phát hành kế hoạch đã duyệt'], 'OPS-SCM': ['Lập phiếu mua, gửi NCC gộp, Excel (người lập – không tự duyệt)'],
  'OPS-WH': ['Nhận hàng PO [UAT-L4NHAN] (đã gửi NCC)', 'XK-1 (D-195): Việc kho hôm nay › Xuất cho bếp – khối Bếp xin xuất thêm (Lập phiếu xuất / Không xuất), + Lập phiếu xuất (Bổ sung / Khác), Nhập kho › Xuất cho bếp…; Tình trạng kho › Xuất kho n', 'Xuất kho, tồn kho, lô', 'KHO-6 (Đầy đủ là chuẩn, D-192): Việc kho hôm nay – nhận (cả Hậu kiểm ưu tiên) → tự giao Tổ sơ chế khi Lưu, để lại rồi giao sau, nhập kho sau sơ chế (khác người cân – thử thêm uat.wh-scm), Hoàn tác 10 giây, Hủy hàng'], 'OPS-SCM-HEAD': ['Xem phiếu mua, nhận hàng / kiểm kê', 'KHO-3: Tình trạng kho (4 câu hỏi), cân kiểm hao hụt lệch'],
  'OPS-KIT': ['Mẻ nấu, công đoạn, nhiệt độ lõi, lưu mẫu', 'XK-1 (D-195): Bếp hôm nay › Xin xuất thêm (vượt định mức phải ghi lý do) → xem Chờ kho / Kho đã xuất / Kho không xuất', 'Đơn nghỉ của mình đang chờ Nhân sự', 'KHO-6 (Đầy đủ là chuẩn): Việc kho hôm nay › tab Sơ chế – gõ số cân sau, tách hàng lỗi (không có Nhập kho)'], 'OPS-LOG': ['Chuyến giao D+1 đang Kế hoạch – xếp xe, xuất phát'],
  'OPS-KSTORE': ['Kho bảo quản hôm nay – nhận dư, cấp cho mẻ, trả về Kho hàng sơ chế chưa động tới (KHO-3)', 'Hủy hàng (mục riêng)', 'XK-1 (D-195): Việc kho hôm nay › Lập phiếu xuất (kho bảo quản mặc định)'],
  'OPS-POS': ['Điểm phát: nhận hàng, đối soát suất, phản ánh'], 'OPS-DRV': ['GH-2 (D-198 f): Chuyến của tôi – điểm tiếp theo, bàn giao (ảnh tùy chọn), thu khay kỳ trước'], 'OPS-MNT': ['Thiết bị / bảo trì (chỉ màn được cấp)'],
  'SAL-SALES': ['Đơn hàng (người gửi đơn sau chốt [UAT-L1])', 'Đơn khách lẻ [UAT] chờ xác nhận'], 'SAL-CON': ['Hợp đồng, đơn hàng tuần'],
  'SAL-HEAD': ['Duyệt đơn sửa sau chốt [UAT-L1]'], 'SAL-CS': ['Phản ánh khách, đơn khách lẻ'],
  'FIN-ACC': ['Chứng từ kế toán, đối soát, khóa kỳ'], 'FIN-HR': ['Duyệt đơn nghỉ của uat.ops-kit', 'Nhân viên, phân ca, chấm công'],
  'FIN-IT': ['Duyệt yêu cầu tài khoản "[UAT] Ứng viên chờ tài khoản"', 'Tài khoản, nhóm quyền, cấu hình menu'], QA: ['Kiểm tra hàng nhập (phiếu nhận [UAT-L4QC])', 'QC mẻ, nhiệt độ, vệ sinh khay', 'KHO-3 (FULL): Đạt → hàng tự sang sơ chế (nếu Kho để tích), Hoàn tác kết luận'],
};
const CHECK_LINK = 'docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN';

const allGroups = new Set();
const rows = [];
let bad = 0;
const users = (await A.get('/User/GetList', { Keyword: 'uat.' })).data?.listItem || [];
for (const r of ROLES) {
  const row = { ...r, ok: false, notes: [] };
  const lg = await (await fetch(API + '/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: r.user, passWord: PASS }) })).json().catch(() => ({}));
  if (!lg.data?.token) { row.notes.push('KHÔNG đăng nhập được'); rows.push(row); bad++; continue; }
  if (lg.data.mustChangePassword) row.notes.push('bị bắt đổi mật khẩu');
  const C = client(lg.data.token);
  const menu = (await C.get('/User/GetCurrent')).data?.listMenu || lg.data.listMenu || [];
  row.groups = menu.filter(g => (g.children || []).some(c => c.allowAccess)).map(g => g.objectMenuName);
  row.screens = menu.reduce((n, g) => n + (g.children || []).filter(c => c.allowAccess && !/\?/.test(c.metaLink || '')).length, 0);
  row.groups.forEach(g => allGroups.add(g));
  const me = users.find(u => u.userName === r.user);
  row.employee = me?.employeeCode || null; row.groupName = (me?.listGroup || []).join(', ');
  if (!row.employee) row.notes.push('chưa gắn nhân viên');
  if ((me?.listGroup || []).length !== 1) row.notes.push(`thuộc ${(me?.listGroup || []).length} nhóm`);
  const pend = list(await C.get('/ApprovalRequest/GetMyPending', { explicitOnly: true }));
  row.pending = pend.filter(p => !/^ai-agent-cmd|^kb-sop/.test(p.screenId || '')).map(p => `${p.title || p.businessType}`);
  const sentByMe = list(await C.get('/ApprovalRequest/GetMySent')).filter(s => ['Pending', 'InProgress'].includes(s.requestStatus)).map(s => s.id);
  if (pend.some(p => sentByMe.includes(p.id))) row.notes.push('THẤY yêu cầu do chính mình gửi (vi phạm D-79 a5)');
  row.sent = sentByMe.length;
  // việc chờ không qua hộp duyệt
  if (r.group === 'OPS-WH') row.pending.push(...list(await C.get('/PurchaseOrder/GetDueForReceiving', { date: '2026-12-31' })).map(p => `PO chờ nhận ${p.purchaseOrderNumber || p.id}${p.overdue ? ' (quá hạn)' : ''}`)); // danh sách này không có ghi chú – hiện mọi PO chờ nhận
  if (r.group === 'QA') row.pending.push(...list(await C.get('/GoodsReceipt/GetAll', { Status: 'QCPending', PageSize: 50 })).map(g => `Phiếu nhận chờ kiểm tra ${g.receiptNumber || g.goodsReceiptNumber || g.id}`));
  if (r.group === 'OPS-LOG') row.pending.push(...list(await C.get('/DeliveryRoute/GetAll', { PageSize: 100 })).filter(x => /Planned|Loading/i.test(x.status || '') && String(x.deliveryDate).slice(0, 10) >= T).map(x => `Chuyến ${x.routeNumber || x.routeNo || x.id} (${String(x.deliveryDate).slice(0, 10)})`));
  if (/^SAL-(SALES|CS)$/.test(r.group)) row.pending.push(...((await C.get('/RetailOrder/GetList', { OrderStatus: 'New' })).data?.listItem || []).map(o => `Đơn khách lẻ ${o.orderNumber || o.code || o.id} chờ xác nhận`));
  row.ok = row.notes.length === 0;
  if (!row.ok) bad++;
  rows.push(row);
  console.log(`${row.ok ? 'ĐẠT ' : 'LỖI '} ${r.user.padEnd(18)} ${String(row.employee).padEnd(9)} ${String(row.screens).padStart(3)} màn · ${row.pending.length} việc chờ · ${row.notes.join('; ')}`);
}
// khách lẻ – cổng riêng (đăng nhập bằng SĐT)
const rl = await (await fetch(API + '/RetailPortal/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ phoneNumber: RETAIL.phone, password: PASS }) })).json().catch(() => ({}));
const retailOk = Number(rl.responseCode) === 200;
if (!retailOk) bad++;
console.log(`${retailOk ? 'ĐẠT ' : 'LỖI '} ${RETAIL.user.padEnd(18)} cổng khách lẻ (SĐT ${RETAIL.phone}) ${retailOk ? '' : '– ' + (rl.responseMessage || '')}`);
// ROLE-MULTI-1.5 (D-163 l): tài khoản kiêm nhiệm – đăng nhập, đúng 2 nhóm, vai trò chính, trang đầu, menu không trùng, không quản trị.
const multiRows = [];
for (const m of MULTI) {
  const row = { ...m, ok: false, notes: [] };
  const lg = await (await fetch(API + '/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: m.user, passWord: PASS }) })).json().catch(() => ({}));
  if (!lg.data?.token) { row.notes.push('KHÔNG đăng nhập được'); multiRows.push(row); bad++; continue; }
  const cur = (await client(lg.data.token).get('/User/GetCurrent')).data || {};
  const me = users.find(u => u.userName === m.user) || ((await A.get('/User/GetList', { Keyword: m.user })).data?.listItem || []).find(u => u.userName === m.user);
  row.groupName = (me?.listGroup || []).join(' + '); row.primary = cur.primaryGroupName; row.home = cur.homeScreen;
  const links = (cur.listMenu || []).flatMap(g => [g, ...(g.children || [])]).map(x => x.metaLink).filter(Boolean);
  if ((me?.listGroup || []).length !== m.groups.length) row.notes.push(`thuộc ${(me?.listGroup || []).length} nhóm`);
  if (!row.primary) row.notes.push('chưa có vai trò chính');
  if (new Set(links).size !== links.length) row.notes.push('menu trùng');
  if (cur.user?.isAdmin || me?.isAdmin) row.notes.push('LÀ quản trị');
  row.ok = row.notes.length === 0; if (!row.ok) bad++;
  multiRows.push(row);
  console.log(`${row.ok ? 'ĐẠT ' : 'LỖI '} ${m.user.padEnd(18)} ${row.groupName} · chính ${row.primary} · trang đầu ${row.home || '(mặc định)'} · ${row.notes.join('; ')}`);
}
const total = ROLES.length + 1 + MULTI.length;
console.log(`== check-roles: ${total - bad}/${total} đạt`);
if (bad) process.exitCode = 1;

if (process.argv.includes('--doc')) {
  const here = path.dirname(fileURLToPath(import.meta.url));
  const out = path.resolve(here, '..', '..', 'docs', 'claude', 'UAT_ROLES.md');
  const groupsAll = [...allGroups];
  const L = [];
  L.push('# UAT_ROLES – bộ tài khoản UAT theo vai trò (UAT-ROLE-1, D-146)', '');
  L.push(`> Sinh bởi \`node tools/uat/check-roles.mjs --doc\` ngày ${T} trên DB dev (dữ liệu thật của lần chạy – chạy lại để cập nhật). **Không có mật khẩu** – anh gửi riêng ngoài repo.`);
  L.push('> Tạo / sửa bộ tài khoản: `tools/uat/setup-roles.mjs`; chứng từ chờ sẵn: `tools/uat/seed-pending.mjs` (cả hai: thử mặc định, `--yes` chạy thật, chạy lại = 0 thay đổi, tự chặn Production).', '');
  L.push(`Kết quả kiểm tra: **${total - bad}/${total} tài khoản đạt** (đăng nhập được, không bắt đổi mật khẩu, đúng 1 nhóm, đã gắn nhân viên, không thấy yêu cầu do chính mình gửi).`, '');
  L.push('## Bảng tài khoản', '', '| Vai trò (nhóm) | Tài khoản | Nhân viên | Đơn vị | Số màn | Kiểm |', '|---|---|---|---|---|---|');
  for (const r of rows) L.push(`| ${r.group} – ${r.groupName || ''} | \`${r.user}\` | ${r.employee || '–'} ${r.fullName} | ${r.unit} | ${r.screens ?? '–'} | ${r.ok ? 'Đạt' : 'LỖI: ' + r.notes.join('; ')} |`);
  L.push(`| Khách lẻ | \`${RETAIL.user}\` (đăng nhập cổng khách lẻ bằng SĐT ${RETAIL.phone}) | – | – | – | ${retailOk ? 'Đạt' : 'LỖI'} |`, '');
  L.push('## Tài khoản kiêm nhiệm (ROLE-MULTI-1, D-163 l)', '', 'Chỉ tài khoản (không gắn nhân viên, không quản trị). Quyền = hợp 2 nhóm; trang đầu theo **Vai trò chính**.', '', '| Tài khoản | Nhóm | Vai trò chính | Trang đầu | Kiểm |', '|---|---|---|---|---|');
  for (const m of multiRows) L.push(`| \`${m.user}\` (${m.note}) | ${m.groupName || m.groups.join(' + ')} | ${m.primary || '–'} | ${m.home || 'mặc định'} | ${m.ok ? 'Đạt' : 'LỖI: ' + m.notes.join('; ')} |`);
  L.push('');
  L.push('Trưởng đơn vị gán khi đơn vị chưa có trưởng: DLC = uat.ceo · OPS = uat.coo · SAL = uat.sal-head · OPS-SCM = uat.ops-scm-head · FIN-ACC = uat.fin-acc · FIN-HR = uat.fin-hr · QA = uat.qa.');
  L.push('Ca: hôm nay → hết tuần sau – văn phòng ca HC (Hành chính 08:00–17:00, thứ 2–7), OPS-KIT / OPS-WH / OPS-LOG / QA ca bếp SANG_6H mọi ngày.', '');
  L.push('## Từng vai trò', '');
  for (const r of rows) {
    L.push(`### ${r.group} · \`${r.user}\``, '');
    L.push(`- **Nhân viên:** ${r.employee || '–'} ${r.fullName} · đơn vị ${r.unit} · ${r.groupName || ''}`);
    L.push(`- **Menu thấy (${(r.groups || []).length} nhóm, ${r.screens ?? 0} màn):** ${(r.groups || []).join(' · ') || '–'}`);
    L.push(`- **Không thấy nhóm:** ${groupsAll.filter(g => !(r.groups || []).includes(g)).join(' · ') || '–'}`);
    L.push(`- **Việc duyệt:** ${(APPROVE[r.group] || ['–']).join(' · ')}`);
    L.push(`- **Chứng từ đang chờ (lúc sinh tài liệu):** ${(r.pending || []).length ? r.pending.slice(0, 8).join(' · ') + ((r.pending.length > 8) ? ` … (+${r.pending.length - 8})` : '') : '–'}`);
    L.push(`- **Luồng cần thử:** ${(FLOW[r.group] || []).join(' · ')} – xem ${CHECK_LINK}`, '');
  }
  L.push('## Luồng liên phòng có sẵn chứng từ chờ', '');
  L.push('| Luồng | Người gửi | Đang chờ | Nhãn |', '|---|---|---|---|');
  L.push('| L1 đơn sau giờ chốt | uat.sal-sales | SAL-HEAD / COO (Phê duyệt › Đơn hàng) | [UAT-L1] |');
  L.push('| L2 kế hoạch SX bị giữ lại (D+3) | hệ thống (chốt đơn + tính kế hoạch) | COO (Phê duyệt › Kế hoạch sản xuất) | – |');
  L.push('| L3 phiếu mua (PM-1) | uat.ops-scm | COO · CEO (Phê duyệt › Phiếu mua) | [UAT-L3PM] |');
  L.push('| L4 PO đã gửi NCC · phiếu nhận | uat.ops-scm lập phiếu → uat.coo duyệt phiếu · uat.ops-wh nhận | nhân viên kho nhận · QA kiểm tra hàng nhập | [UAT-L4NHAN] · [UAT-L4QC] |');
  L.push('| L5 kế hoạch D+1 phát hành → chuyến | uat.coo duyệt · uat.ops-plan phát hành | OPS-LOG xếp xe / xuất phát | – |');
  L.push('| Đơn nghỉ | uat.ops-kit | FIN-HR / COO | [UAT] |');
  L.push('| Yêu cầu tài khoản | uat.fin-hr | FIN-IT | [UAT] Ứng viên chờ tài khoản |');
  L.push('| Đơn khách lẻ (web) | uat.khachle | bán hàng / CSKH xác nhận | [UAT] |', '');
  fs.writeFileSync(out, L.join('\n') + '\n');
  console.log('Đã ghi ' + out);
}

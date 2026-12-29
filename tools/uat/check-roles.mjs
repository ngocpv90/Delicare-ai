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
// ROLE-2 (D-202 h, j): việc duyệt theo 20 vai – trưởng kiểu cộng thêm nhận phần duyệt của nhóm trưởng; nhân viên không duyệt SOP / nghỉ / kiểm kê cấp 2 / công thức cấp 1.
const APPROVE = {
  CEO: ['Hợp đồng', 'Chính sách giá', 'Phiếu mua', 'Duyệt SOP'],
  COO: ['Đơn sửa sau chốt', 'Công thức', 'Thực đơn', 'Đổi món', 'Kế hoạch SX', 'Điều chỉnh tồn', 'Kiểm kê cấp 1', 'Nghỉ / đổi ca', 'Mở lại đối soát', 'Mở khóa kỳ', 'Xếp xe thiếu thực đơn', 'Lệnh agent', 'Duyệt SOP', 'KHO-FIX-2 (D-222): Xuất cho bếp chỉ xem (không quét, không ghi sổ – máy chủ chặn)'],
  'SAL-HEAD': ['Đơn sửa sau chốt', 'Lệnh agent', 'Duyệt SOP'], 'OPS-SCM-HEAD': ['Kiểm kê cấp 1', 'Xếp xe thiếu thực đơn', 'Lệnh agent', 'Duyệt SOP'],
  'FIN-ACC-HEAD': ['Kiểm kê cấp 2', 'Duyệt SOP'], 'FIN-HR-HEAD': ['Nghỉ / đổi ca', 'Lệnh agent (qua Nhân sự)', 'Duyệt SOP'], 'OPS-KIT-HEAD': ['Công thức cấp 1', 'Lệnh agent (qua Nhân viên bếp)', 'Duyệt SOP'],
  'FIN-ACC': ['–'], 'FIN-HR': ['Lệnh agent'], 'FIN-IT': ['Tài khoản (tạo / mở lại / đổi nhóm)'],
  QA: ['Kiểm tra hàng nhập', 'Mẻ nấu (QC)', 'Lô nguyên liệu', 'Lệnh agent', 'Duyệt SOP'], 'OPS-WH': ['Lệnh agent'], 'OPS-KIT': ['Lệnh agent'],
  'OPS-LOG': ['Xếp xe thiếu thực đơn', 'Lệnh agent', 'Duyệt SOP'], 'SAL-SALES': ['Lệnh agent'], 'OPS-DRV': ['–'], 'SEC-HEAD': ['–'], SEC: ['–'],
};
// Luồng cần thử (UAT_CHECKLIST.md) + chứng từ [UAT] chờ sẵn (tools/uat/seed-pending.mjs).
const FLOW = {
  CEO: ['Duyệt / từ chối phiếu mua [UAT-L3PM] (Phê duyệt › Phiếu mua)', 'Bảng điều hành, Trợ lý (mục trên Phê duyệt) › ⋯ Báo cáo sử dụng ngày'], // AI-28.9b (D-215 h)
  'CEO-PMO': ['Xem Bảng điều hành / báo cáo (chỉ xem)', 'Giao việc toàn công ty'],
  COO: ['Duyệt kế hoạch SX bị giữ lại (D+3)', 'Duyệt từng phần / từ chối phiếu mua [UAT-L3PM]', 'Duyệt đơn sửa sau chốt [UAT-L1] (cùng TP kinh doanh)', 'Duyệt / từ chối đơn nghỉ (cùng TP nhân sự)'],
  'OPS-WH': ['Nhận hàng PO [UAT-L4NHAN] (đã gửi NCC)', 'XK-1 (D-195): Việc kho hôm nay › Xuất cho bếp – khối Bếp xin xuất thêm (Lập phiếu xuất / Không xuất)', 'Xuất kho, tồn kho, lô', 'Kho bảo quản hôm nay – nhận dư, cấp cho mẻ (gộp từ Nhân viên kho bảo quản – ROLE-2)', 'XNK-1 (D-218): nhận 2 loại hàng (khô vào tồn ngay · tươi qua sơ chế rồi Nhập kho) · phiếu xuất ca tự thêm khi hàng vào tồn · xử lý lệch bếp nhận > 2 % (Kho xuất sai / Hao hụt) · hủy phiếu chưa bếp nhận · cột Người làm ở Chứng từ kho – kịch bản tools/uat/xnk-1-e2e.mjs', 'KHO-FIX-2 (D-222): Việc kho hôm nay › Xuất cho bếp – quét tem cả ca (camera điện thoại / máy quét), Ghi sổ xuất ca một lần, Hủy lần xuất này · Quét tìm lô · quét ở Kiểm kê, Chuyển kho, Giao sơ chế, Cấp cho mẻ, Đề xuất hủy (có Chọn tay)'],
  'OPS-SCM-HEAD': ['Việc kho hôm nay, Tình trạng kho, duyệt kiểm kê cấp 1, thiếu hàng lên xe', 'XNK-1 (D-218): sửa số nhận (lý do, lịch sử cũ → mới) · xử lý lệch bếp nhận · xem Người làm trên chi tiết / bản in phiếu nhận, phiếu xuất', 'Kế hoạch & phiếu mua, NCC chỉ xem (mua hàng sang Nhân viên kinh doanh – D-202 e)', 'KHO-FIX-2 (D-222): Xuất cho bếp như Nhân viên kho (quét, ghi sổ, hủy lần xuất) · Xuất bổ sung loại Khác cần lý do'],
  'OPS-KIT-HEAD': ['XNK-1 (D-218): nhận hàng cả ca cho bếp (như Nhân viên bếp)', 'Duyệt công thức cấp 1 (lập công thức chính mình → bỏ qua cấp 1, chuyển COO – D-202 j)', 'Món ăn, Định mức bao bì, Dây chuyền & trạm bếp, bảo trì thiết bị', 'Giao việc cho tổ bếp'],
  'OPS-KIT': ['Bếp hôm nay, mẻ nấu, công đoạn, nhiệt độ lõi, lưu mẫu', 'XK-1 (D-195): Bếp hôm nay › Xin xuất thêm', 'XNK-1 (D-218): Bếp hôm nay › nhận hàng một lần cho cả ca (chỉ sửa dòng lệch); không tự xử lý lệch', 'Đơn nghỉ của mình đang chờ TP nhân sự', 'KHO-FIX-2 (D-222): không có tab Xuất cho bếp; Sơ chế – gõ số cân trên dòng (bật Prep:ScanAfterPrep → quét tem tới ô cân)'],
  'OPS-LOG': ['Chuyến giao D+1 đang Kế hoạch – xếp xe, xuất phát', 'Điểm phát (gộp từ Điểm phát suất – ROLE-2), đối soát chỉ xem'],
  'OPS-DRV': ['GH-2 (D-198 f): Chuyến của tôi – điểm tiếp theo, bàn giao (ảnh tùy chọn), thu khay kỳ trước'],
  'SAL-SALES': ['Đơn hàng (người gửi đơn sau chốt [UAT-L1])', 'Hợp đồng, CSKH, đối soát suất ăn', 'Kế hoạch: thực đơn tuần, kế hoạch sản xuất', 'Mua hàng: lập phiếu mua, gửi NCC (không tự duyệt)'],
  'SAL-HEAD': ['Duyệt đơn sửa sau chốt [UAT-L1]', 'Mọi việc của Nhân viên kinh doanh'],
  'FIN-ACC-HEAD': ['Chốt sổ tháng › Khóa kỳ', 'Duyệt kiểm kê cấp 2'], 'FIN-ACC': ['Chứng từ kế toán, đối soát, Khóa kỳ chỉ xem'],
  'FIN-HR-HEAD': ['Duyệt đơn nghỉ của uat.ops-kit', 'Giao việc cho phòng'], 'FIN-HR': ['Nhân viên, phân ca, chấm công'],
  'SEC-HEAD': ['Trang chủ: công, nghỉ, việc được giao; Giao việc cho đội bảo vệ', 'Kho tri thức'], SEC: ['Trang chủ: công, nghỉ, việc được giao', 'Kho tri thức'],
  'FIN-IT': ['Duyệt yêu cầu tài khoản "[UAT] Ứng viên chờ tài khoản"', 'Tài khoản, nhóm quyền (khối Bảo vệ / Hệ thống; nhóm ngừng ẩn), cấu hình menu', 'Quản trị hệ thống › Vận hành trợ lý (AI-28.9b)'], QA: ['Kiểm tra hàng nhập (phiếu nhận [UAT-L4QC])', 'QC mẻ, nhiệt độ, vệ sinh khay'],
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
  if ((me?.listGroup || []).length !== (r.base ? 2 : 1)) row.notes.push(`thuộc ${(me?.listGroup || []).length} nhóm`); // ROLE-2: trưởng kiểu cộng thêm = nhóm nhân viên + nhóm trưởng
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
  L.push(`Kết quả kiểm tra: **${total - bad}/${total} tài khoản đạt** (đăng nhập được, không bắt đổi mật khẩu, đúng 1 nhóm – tài khoản trưởng đơn vị 2 nhóm: nhóm nhân viên + nhóm trưởng (ROLE-2, D-202), đã gắn nhân viên, không thấy yêu cầu do chính mình gửi).`, '');
  L.push('## Bảng tài khoản', '', '| Vai trò (nhóm) | Tài khoản | Nhân viên | Đơn vị | Số màn | Kiểm |', '|---|---|---|---|---|---|');
  for (const r of rows) L.push(`| ${r.group} – ${r.groupName || ''} | \`${r.user}\` | ${r.employee || '–'} ${r.fullName} | ${r.unit} | ${r.screens ?? '–'} | ${r.ok ? 'Đạt' : 'LỖI: ' + r.notes.join('; ')} |`);
  L.push(`| Khách lẻ | \`${RETAIL.user}\` (đăng nhập cổng khách lẻ bằng SĐT ${RETAIL.phone}) | – | – | – | ${retailOk ? 'Đạt' : 'LỖI'} |`, '');
  L.push('## Tài khoản kiêm nhiệm (ROLE-MULTI-1, D-163 l)', '', 'Chỉ tài khoản (không gắn nhân viên, không quản trị). Quyền = hợp 2 nhóm; trang đầu theo **Vai trò chính**.', '', '| Tài khoản | Nhóm | Vai trò chính | Trang đầu | Kiểm |', '|---|---|---|---|---|');
  for (const m of multiRows) L.push(`| \`${m.user}\` (${m.note}) | ${m.groupName || m.groups.join(' + ')} | ${m.primary || '–'} | ${m.home || 'mặc định'} | ${m.ok ? 'Đạt' : 'LỖI: ' + m.notes.join('; ')} |`);
  L.push('');
  L.push('Trưởng đơn vị gán khi đơn vị chưa có trưởng (cây ROLE-2): DLC / CEO = uat.ceo · SAL = uat.sal-head · OPS-SCM = uat.ops-scm-head · OPS-KIT = uat.ops-kit-head · FIN-ACC = uat.fin-acc-head · FIN-HR = uat.fin-hr-head · SEC = uat.sec-head · QA = uat.qa.');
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
  L.push('| L3 phiếu mua (PM-1) | uat.sal-sales (NV kinh doanh – mua hàng, ROLE-2) | CEO (Phê duyệt › Phiếu mua – MH-1.9, D-217 k) | [UAT-L3PM] |');
  L.push('| L4 PO đã gửi NCC · phiếu nhận | uat.sal-sales lập phiếu → uat.coo duyệt phiếu · uat.ops-wh nhận | nhân viên kho nhận · QA kiểm tra hàng nhập | [UAT-L4NHAN] · [UAT-L4QC] |');
  L.push('| L6 nhập – xuất kho theo ca (XNK-1, D-218) | uat.ops-wh nhận / nhập kho / xuất · uat.ops-scm-head xử lý lệch | uat.ops-kit / uat.ops-kit-head nhận cả ca | XD (ngày từ 2027-04-22) |');
  L.push('| L5 kế hoạch D+1 phát hành → chuyến | uat.coo duyệt · uat.sal-sales phát hành | OPS-LOG xếp xe / xuất phát | – |');
  L.push('| Đơn nghỉ | uat.ops-kit | FIN-HR-HEAD / COO | [UAT] |');
  L.push('| Yêu cầu tài khoản | uat.fin-hr | FIN-IT | [UAT] Ứng viên chờ tài khoản |');
  L.push('| Đơn khách lẻ (web) | uat.khachle | bán hàng / CSKH xác nhận | [UAT] |', '');
  fs.writeFileSync(out, L.join('\n') + '\n');
  console.log('Đã ghi ' + out);
}

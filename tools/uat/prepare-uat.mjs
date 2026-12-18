// FIX-E2E-1.1 (D-163 h, N7): chuẩn bị DB dev trước mỗi đợt UAT – CHỈ qua API bằng tài khoản uat.<vai trò> (không dùng admin), chạy lại = 0 thay đổi,
// mặc định CHỈ THỬ (in việc sẽ làm), tự chặn Production (đọc /health).
//   UAT_PASSWORD=… node tools/uat/prepare-uat.mjs          # thử
//   UAT_PASSWORD=… node tools/uat/prepare-uat.mjs --yes    # chạy thật (UAT_PASSWORD trống → đọc tools/uat/uat.local.env)
// Việc làm:
//   1. Ca làm việc: bộ nhân viên [UAT] (roles.mjs) hôm nay → hết tuần sau (HC thứ 2–7, ca bếp SANG_6H mọi ngày) – uat.fin-hr.
//   2. Tồn đầu kỳ [DEMO]: nguyên liệu kế hoạch hôm nay + ngày mai còn thiếu (cần > được dùng) → lô tay TDK + điều chỉnh tồn có lý do [DEMO]
//      (uat.ops-wh lập, uat.coo duyệt – loại duyệt Điều chỉnh tồn). Đủ rồi → bỏ qua.
//   3. Danh mục AMIS mẫu [DEMO]: loại nào CHƯA từng nhận danh mục AMIS → nhập tệp mẫu dựng từ chính mã Delicare (uat.fin-acc). Đã có (kể cả danh mục thật) → không đụng.
//   4. Chi nhánh: đếm đơn vị loại Chi nhánh – 0 / 1 → giao diện ẩn ô "Đơn vị làm việc" + ô "Chi nhánh phục vụ" (không tạo đơn vị).
//   5. Dọn dữ liệu thử: khách đang hoạt động có tên không dấu kiểu thử ("Cong ty ABC", "Nguyen Van B"…) → Ngừng hoạt động (uat.sal-head).
//   6. Kiểm NCC – nguyên liệu lệch ngành: NCC tên ngoài ngành thực phẩm (giáo dục, công nghệ, xây dựng…) đang bán nguyên liệu → chỉ liệt kê.
//   7. Thời gian giao NCC mẫu (KD-1.7, D-166): dòng bảng giá NCC đang hoạt động CHƯA có số ngày giao → LeadTimeDays = 1 (đặt T−2) – uat.sal-sales. Đã có số → giữ.
// Không in mật khẩu. Ghi chú / lý do mọi bản ghi tạo ra có [DEMO] (CLAUDE.md 3.1 mục 10).
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { APPLY, API, guard, token, client, ok, list, today, addDays, monday, did, same, fail, summary } from './lib.mjs';
import { ROLES } from './roles.mjs';
import { writeXlsx } from '../real1/xlsxw.mjs';

await guard();
const PASS = process.env.UAT_PASSWORD || process.env.UAT_PASS;
if (!PASS || PASS.length < 8) { console.error('Thiếu UAT_PASSWORD (≥ 8 ký tự)'); process.exit(2); }
const as = async user => {
  const t = await token(user, PASS);
  if (!t) { fail(`đăng nhập ${user} thất bại – chạy setup-roles.mjs trước`); return null; }
  return client(t);
};
const D0 = today();

// ---------------------------------------------------------------- 1. ca làm việc
console.log('== 1. Ca làm việc bộ UAT (hôm nay → hết tuần sau)');
{
  const HR = await as('uat.fin-hr');
  if (HR) {
    const shifts = Object.fromEntries(list(await HR.get('/Shift/GetAllData')).map(s => [s.code, s.id]));
    const from = D0, to = addDays(monday(D0), 13), cells = [];
    for (const r of ROLES) {
      const shiftId = r.shift === 'HC' ? shifts.HC : shifts.SANG_6H;
      if (!shiftId) { fail(`thiếu ca ${r.shift === 'HC' ? 'HC' : 'SANG_6H'} – chạy setup-roles.mjs`); break; }
      const emp = list(await HR.get('/Employee/GetList', { Keyword: r.phone, Status: 'ALL', PageSize: 5 })).find(e => e.phone === r.phone);
      if (!emp) { fail(`không thấy nhân viên [UAT] ${r.phone} (${r.group}) – chạy setup-roles.mjs`); continue; }
      const have = Object.fromEntries(list(await HR.get('/ShiftAssignment/GetAll', { EmployeeId: emp.id, FromDate: from, ToDate: to, PageSize: 100 })).map(a => [String(a.workDate).slice(0, 10), a.shiftId]));
      // Ngày nghỉ phép đã duyệt – máy chủ không cho phân ca → bỏ qua (chạy lại = 0 thay đổi).
      const leaves = list(await HR.get('/LeaveRequest/GetAll', { EmployeeId: emp.id, RequestStatus: 'Approved', PageSize: 200, PageIndex: 1 }))
        .filter(l => String(l.requestStatus || 'Approved').toLowerCase() === 'approved').map(l => [String(l.fromDate).slice(0, 10), String(l.toDate).slice(0, 10)]);
      const onLeave = d => leaves.some(([a, b]) => d >= a && d <= b);
      for (let d = from; d <= to; d = addDays(d, 1)) {
        if (r.shift === 'HC' && new Date(d + 'T00:00:00Z').getUTCDay() === 0) continue; // HC nghỉ Chủ nhật
        if (have[d] || onLeave(d)) continue; // ô đã có ca (kể cả ca khác do người thử đổi) / nghỉ phép – giữ nguyên
        cells.push({ employeeId: emp.id, workDate: d, shiftId });
      }
    }
    if (cells.length) {
      did(`xếp ${cells.length} ô ca (${from} → ${to})`);
      if (APPLY) {
        const x = await HR.json('/ShiftAssignment/AssignMany', { listCell: cells }, 'PUT');
        const bad = (x.data?.listCell || x.data?.listResult || []).filter(c => c.ok === false);
        if (!ok(x) || bad.length) fail(`xếp ca: ${bad.length} ô lỗi`, bad.length ? { responseMessage: bad.slice(0, 3).map(b => b.message).join(' | ') } : x);
      }
    } else same('ca đã đủ');
  }
}

// ---------------------------------------------------------------- 2. tồn đầu kỳ [DEMO]
console.log('== 2. Tồn đầu kỳ [DEMO] cho kế hoạch hôm nay + ngày mai');
{
  const SCM = await as('uat.sal-sales'), WH = await as('uat.ops-wh'), COO = await as('uat.coo');
  if (SCM && WH && COO) {
    const whs = list(await WH.get('/Warehouse/GetAllData'));
    const whOf = storage => {
      const s = String(storage || '').toUpperCase();
      const want = s === 'FROZEN' ? /đông/i : s === 'CHILLED' ? /mát/i : /khô/i;
      return (whs.find(w => want.test(w.name || '')) || whs.find(w => (w.warehouseType || '') === 'RAW') || whs[0])?.id;
    };
    const need = new Map(); // ingredientId → { name, unitId, qty, price }
    for (const d of [D0, addDays(D0, 1)]) {
      const r = await SCM.get('/MaterialRequirement/GetByDate', { ProductionDate: d });
      for (const l of r.data?.listItem || []) {
        const short = Number(l.requiredQuantity || 0) - Number(l.availableQuantity || 0);
        if (short <= 0) continue;
        const cur = need.get(l.ingredientId) || { name: l.ingredientName, unitId: l.unitId, qty: 0, price: l.supplier?.unitPrice || null };
        cur.qty = Math.max(cur.qty, short); // nhu cầu 2 ngày lấy ngày lớn hơn (tồn dùng chung) – đủ để thử, không cộng dồn
        need.set(l.ingredientId, cur);
      }
    }
    if (!need.size) same('tồn đủ cho kế hoạch hôm nay + ngày mai (hoặc chưa có kế hoạch)');
    for (const [ingredientId, n] of need) {
      const qty = Math.ceil(n.qty * 1.1 * 1000) / 1000; // +10 % dự phòng hao hụt
      // Lô [DEMO] hôm nay của nguyên liệu: đã có tồn → đã bù trong lần chạy trước (số "được dùng" của nhu cầu là số tính lúc lập kế hoạch,
      // không đổi khi thêm tồn – không dùng nó để biết đã bù chưa); có lô mà chưa có tồn → dùng lại lô, không tạo lô thứ hai.
      const demoLot = async () => list(await WH.get('/MaterialLot/GetList', { IngredientId: ingredientId, SearchText: 'TDK', PageSize: 100 }))
        .map(x => ({ ...(x.lot || x), onHand: Number(x.onHandQuantity ?? x.lot?.onHandQuantity ?? x.quantity ?? 0) }))
        .filter(x => (x.note || '').startsWith('[DEMO] Tồn đầu kỳ UAT') && String(x.receivedDate || '').slice(0, 10) === D0)
        .sort((a, b) => String(b.createdDate).localeCompare(String(a.createdDate)))[0];
      let lot = await demoLot();
      const onHand = lot ? lot.onHand : 0;
      if (onHand > 0) { same(`tồn đầu kỳ [DEMO] ${n.name} đã bù hôm nay (${onHand})`); continue; }
      did(`tồn đầu kỳ [DEMO] ${n.name}: +${qty}`);
      if (!APPLY) continue;
      const ing = (await WH.get('/Ingredient/GetById', { id: ingredientId })).data || {};
      const warehouseId = whOf(ing.storageType);
      const shelf = Number(ing.shelfLifeDays) > 0 ? Number(ing.shelfLifeDays) : 7;
      const note = '[DEMO] Tồn đầu kỳ UAT – prepare-uat ' + D0;
      if (!lot) {
        const ins = await WH.form('/MaterialLot/Insert', { IngredientId: ingredientId, ReceivedDate: D0, ExpiryDate: addDays(D0, shelf), QcStatus: 'DAT', Status: 'Available', UnitCost: n.price ?? undefined, Note: note });
        if (!ok(ins)) { fail(`lô [DEMO] ${n.name}`, ins); continue; }
        lot = await demoLot();
      }
      if (!lot) { fail(`không thấy lô [DEMO] vừa tạo của ${n.name}`); continue; }
      const adj = await WH.form('/InventoryTransaction/Adjust', { WarehouseId: warehouseId, IngredientId: ingredientId, MaterialLotId: lot.id, UnitId: n.unitId, Quantity: qty, UnitCost: n.price ?? undefined, Reason: note, Note: note });
      if (!ok(adj)) { fail(`điều chỉnh tồn ${n.name}`, adj); continue; }
      if (adj.data?.pendingApproval && adj.data.approvalRequestId) {
        const dec = await COO.form('/ApprovalRequest/Decide', { Id: adj.data.approvalRequestId, Approve: true, Note: '[DEMO] duyệt tồn đầu kỳ UAT' });
        if (!ok(dec)) fail(`COO duyệt điều chỉnh tồn ${n.name}`, dec);
      }
    }
  }
}

// ---------------------------------------------------------------- 3. danh mục AMIS mẫu [DEMO]
console.log('== 3. Danh mục AMIS mẫu [DEMO] (chỉ loại chưa từng nhận)');
{
  const ACC = await as('uat.fin-acc');
  if (ACC) {
    const head = await ACC.get('/AmisCatalog/GetMatch', { kind: 'material' });
    const kinds = (head.data?.listKind || []).filter(k => ['material', 'unit', 'customer', 'supplier'].includes(k.kind));
    if (!ok(head)) fail('đọc danh mục AMIS', head);
    for (const k of kinds) {
      if (k.receivedAt) { same(`AMIS ${k.kindName} đã có danh mục (${String(k.receivedAt).slice(0, 10)})`); continue; }
      const rows = (k.kind === 'material' ? head : await ACC.get('/AmisCatalog/GetMatch', { kind: k.kind })).data?.listRow || [];
      const items = rows.filter(r => r.code && r.name);
      if (!items.length) { same(`AMIS ${k.kindName}: Delicare chưa có mã`); continue; }
      did(`nhập danh mục AMIS mẫu [DEMO] ${k.kindName}: ${items.length} mã (trùng mã Delicare)`);
      if (!APPLY) continue;
      const file = path.join(os.tmpdir(), `DEMO_amis_${k.kind}.xlsx`);
      const rowsX = k.kind === 'material' ? [['Mã', 'Tên', 'Đơn vị tính'], ...items.map(r => [r.code, r.name, r.unit || ''])]
        : k.kind === 'unit' ? [['Đơn vị tính', 'Tên'], ...items.map(r => [r.code, r.name])]
          : [['Mã', 'Tên'], ...items.map(r => [r.code, r.name])];
      writeXlsx(file, k.kindName.slice(0, 31), rowsX);
      const fd = new FormData();
      fd.append('file', new Blob([fs.readFileSync(file)]), `DEMO_prepare-uat_${k.kind}.xlsx`);
      fd.append('kind', k.kind);
      const r = await (await fetch(API + '/AmisCatalog/ImportExcel', { method: 'POST', headers: { Authorization: 'Bearer ' + (await token('uat.fin-acc', PASS)) }, body: fd })).json().catch(e => ({ responseMessage: String(e) }));
      fs.rmSync(file, { force: true });
      if (!ok(r)) fail(`nhập AMIS ${k.kindName}`, r);
    }
  }
}

// ---------------------------------------------------------------- 4. chi nhánh
console.log('== 4. Chi nhánh');
const SH = await as('uat.sal-head');
if (SH) {
  const b = await SH.get('/OrganizationUnit/GetBranches');
  const n = list(b).length;
  console.log(`  · ${n} chi nhánh – ${n <= 1 ? 'giao diện ẩn ô "Đơn vị làm việc" + "Chi nhánh phục vụ"' + (n === 1 ? ' (khách mới tự gán chi nhánh này)' : '') : 'giao diện hiện ô chọn chi nhánh'}`);
}

// ---------------------------------------------------------------- 5. dọn dữ liệu thử
console.log('== 5. Dọn khách thử (tên không dấu kiểu thử → Ngừng hoạt động)');
if (SH) {
  const VN = /[àáạảãâầấậẩẫăằắặẳẵèéẹẻẽêềếệểễìíịỉĩòóọỏõôồốộổỗơờớợởỡùúụủũưừứựửữỳýỵỷỹđ]/i;
  const looksTest = n => !VN.test(n) && !/\[(UAT|DEMO|UAT-E2E)\]/i.test(n) && (/\b(abc|xyz|test|demo|thu)\b/i.test(n) || /\s[A-Z]$/.test(n.trim()) || /^(cong ty|nguyen van|khach)\b/i.test(n.trim()));
  const cus = list(await SH.get('/Customer/GetAll', { PageSize: 500, PageIndex: 1 })).filter(c => c.status === 'Active' && looksTest(c.name || c.displayName || ''));
  if (!cus.length) same('không còn khách thử đang hoạt động');
  for (const c of cus) {
    did(`ngừng hoạt động khách thử ${c.code} "${c.name}"`);
    if (!APPLY) continue;
    const full = (await SH.get('/Customer/GetById', { id: c.id })).data;
    if (!full) { fail(`đọc khách ${c.code}`); continue; }
    const form = Object.fromEntries(Object.entries(full).filter(([, v]) => v !== null && typeof v !== 'object').map(([k, v]) => [k[0].toUpperCase() + k.slice(1), v]));
    form.Status = 'Inactive';
    form.Note = ((full.note || '') + ' [DEMO] dữ liệu thử – ngừng trước UAT (prepare-uat ' + D0 + ')').trim().slice(0, 1000);
    const r = await SH.form('/Customer/Update', form, 'PUT');
    if (!ok(r)) fail(`ngừng khách ${c.code}`, r);
  }
}

// ---------------------------------------------------------------- 6. NCC – nguyên liệu lệch ngành
console.log('== 6. Kiểm NCC – nguyên liệu lệch ngành (chỉ liệt kê)');
{
  const SCM = await as('uat.sal-sales');
  if (SCM) {
    const OFF = /(giáo dục|công nghệ|phần mềm|xây dựng|bất động sản|du lịch|vận tải|logistics|tin học|viễn thông|điện tử|cơ khí|in ấn|quảng cáo|tư vấn)/i;
    const sm = list(await SCM.get('/SupplierMaterial/GetAll', { PageSize: 2000, PageIndex: 1 })).filter(x => x.status !== 'Inactive' && OFF.test(x.supplierName || ''));
    const bySup = new Map();
    for (const x of sm) { const a = bySup.get(x.supplierName) || []; a.push(x.ingredientName); bySup.set(x.supplierName, a); }
    if (!bySup.size) console.log('  · không có NCC lệch ngành');
    for (const [s, ings] of bySup) console.log(`  ! NCC "${s}" (tên ngoài ngành thực phẩm) đang bán: ${ings.slice(0, 8).join(', ')}${ings.length > 8 ? ` … (+${ings.length - 8})` : ''} – rà ở Mua hàng › Nhà cung cấp`);
  }
}

// ---------------------------------------------------------------- 7. thời gian giao NCC mẫu (KD-1.7)
console.log('== 7. Thời gian giao NCC mẫu (bảng giá chưa có số ngày giao → 1 ngày)');
{
  const SCM = await as('uat.sal-sales');
  if (SCM) {
    const rows = list(await SCM.get('/SupplierMaterial/GetAll', { PageSize: 5000, PageIndex: 1 })).filter(x => x.status !== 'Inactive' && (x.leadTimeDays === null || x.leadTimeDays === undefined));
    if (!rows.length) same('mọi dòng bảng giá đã có số ngày giao');
    else did(`đặt số ngày giao = 1 cho ${rows.length} dòng bảng giá NCC`);
    let bad = 0;
    for (const x of APPLY ? rows : []) {
      const full = (await SCM.get('/SupplierMaterial/GetById', { id: x.id })).data;
      if (!full) { bad++; continue; }
      const form = Object.fromEntries(Object.entries(full).filter(([, v]) => v !== null && typeof v !== 'object').map(([k, v]) => [k[0].toUpperCase() + k.slice(1), v]));
      form.LeadTimeDays = 1;
      const r = await SCM.form('/SupplierMaterial/Update', form, 'PUT');
      if (!ok(r)) { bad++; if (bad <= 3) fail(`số ngày giao ${x.supplierName} – ${x.ingredientName}`, r); }
    }
    if (bad > 3) fail(`số ngày giao: ${bad} dòng lỗi`);
  }
}

summary('prepare-uat');

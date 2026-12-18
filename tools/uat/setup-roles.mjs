// UAT-ROLE-1.2 (D-146 b, c, d, e, f, h, i): bộ tài khoản UAT theo 19 vai trò – CHỈ qua API, chạy lại = 0 thay đổi, mặc định CHỈ THỬ.
//   DC_PASS=<mk admin> UAT_PASSWORD=<mk chung uat.*> node tools/uat/setup-roles.mjs          # thử – in việc sẽ làm
//   DC_PASS=… UAT_PASSWORD=… node tools/uat/setup-roles.mjs --yes                             # chạy thật
// Việc làm (mỗi vai trò): nhân viên [UAT] (khóa = SĐT giả 08990000NN; mã NV do máy chủ cấp) đúng đơn vị / chức vụ → tài khoản uat.<mã nhóm>
// (dùng lại nếu có) chỉ thuộc nhóm đó, đang hoạt động → gắn Person (Employee/LinkPerson) → mật khẩu = UAT_PASSWORD, tắt "đổi mật khẩu lần đầu"
// → trưởng đơn vị khi đơn vị chưa có trưởng → ca hôm nay … hết tuần sau (HC thứ 2–7 · ca bếp SANG_6H mọi ngày). Khóa tài khoản uat.* lạ (không xóa).
// Khách lẻ uat.khachle (RETAIL-2): đăng nhập bằng SĐT 0899000020 ở cổng khách lẻ, email uat.khachle@delicare.test, 1 địa chỉ giả.
// Mật khẩu chỉ đọc từ biến môi trường, không ghi file, không in ra. Tự chặn môi trường Production.
import { APPLY, admin, guard, token, client, ok, list, today, addDays, monday, did, same, fail, summary, API } from './lib.mjs';
import { ROLES, RETAIL, MULTI } from './roles.mjs';

await guard();
const PASS = process.env.UAT_PASSWORD || process.env.UAT_PASS;
if (!PASS || PASS.length < 8) { console.error('Thiếu UAT_PASSWORD (≥ 8 ký tự)'); process.exit(2); }
const A = await admin();

// ---------- danh mục tra cứu
const units = Object.fromEntries(list(await A.get('/OrganizationUnit/GetAll', { PageSize: 500 })).map(o => [o.code, o]));
const positions = Object.fromEntries(list(await A.get('/Position/GetAll', { PageSize: 500, PageIndex: 1 })).map(p => [p.code, p.id]));
const groups = Object.fromEntries(((await A.get('/UserGroup/GetList')).data?.listItem || []).map(g => [g.code, g.id]));
for (const r of ROLES) {
  if (!groups[r.group]) fail(`thiếu nhóm ${r.group} – chạy seed / D-134 trước`);
  if (r.base && !groups[r.base]) fail(`thiếu nhóm ${r.base} (${r.group})`);
  if (!units[r.unit]) fail(`thiếu đơn vị ${r.unit} (${r.group})`);
  if (r.position && !positions[r.position]) { console.log(`  ! chức vụ ${r.position} không có – để trống (${r.group})`); r.position = null; }
}
if (process.exitCode) { summary('setup-roles'); process.exit(); }

// ---------- ca hành chính HC (chưa có trên danh mục ca → tạo 1 lần)
let shifts = Object.fromEntries(list(await A.get('/Shift/GetAllData')).map(s => [s.code, s.id]));
if (!shifts.HC) {
  did('tạo ca HC "Hành chính" 08:00–17:00');
  if (APPLY) {
    const r = await A.form('/Shift/Insert', { Code: 'HC', Name: 'Hành chính', StartTime: '08:00:00', EndTime: '17:00:00', Status: 'Active', CompanyId: units.DLC?.companyId, Note: 'Ca hành chính (văn phòng) – UAT-ROLE-1' });
    if (!ok(r)) fail('tạo ca HC', r);
    shifts = Object.fromEntries(list(await A.get('/Shift/GetAllData')).map(s => [s.code, s.id]));
  }
} else same('ca HC đã có');

async function findEmployee(phone) {
  const r = await A.get('/Employee/GetList', { Keyword: phone, Status: 'ALL', PageSize: 50 });
  return (r.data?.listItem || []).find(e => (e.phone || '').replace(/\D/g, '') === phone) || null;
}
async function findUser(name) {
  return list(await A.get('/User/GetAll', { UserName: name })).find(u => u.userName === name) || null;
}

/** Mật khẩu = UAT_PASSWORD, không còn "đổi mật khẩu lần đầu". temp = mật khẩu tạm vừa cấp (tài khoản mới) – trống thì thử đăng nhập trước. */
async function ensurePassword(user, temp) {
  if (!temp) {
    const j = await (await fetch(API + '/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: user.userName, passWord: PASS }) })).json().catch(() => ({}));
    if (j.data?.token && !j.data?.mustChangePassword) return same(`${user.userName}: mật khẩu UAT đúng`);
    did(`${user.userName}: đặt lại mật khẩu UAT`);
    if (!APPLY) return;
    const rp = await A.get('/User/ResetPassword', { id: user.id });
    temp = rp.data?.tempPassword || rp.data?.temporaryPassword || rp.data?.passWord || (typeof rp.data === 'string' ? rp.data : null);
    if (!temp) return fail(`${user.userName}: không lấy được mật khẩu tạm`, rp);
  }
  const t = await token(user.userName, temp);
  if (!t) return fail(`${user.userName}: đăng nhập mật khẩu tạm không được`);
  const r = await client(t).form('/User/ChangePassword', { Id: user.id, PassWordOld: temp, PassWordNew: PASS }, 'PUT');
  if (!ok(r)) fail(`${user.userName}: đổi mật khẩu`, r);
}

const result = [];
for (const r of ROLES) {
  console.log(`-- ${r.user} (${r.group})`);
  const unitId = units[r.unit].id, positionId = r.position ? positions[r.position] : null;
  // 1. nhân viên
  let emp = await findEmployee(r.phone);
  const empForm = e => ({ Id: e?.id, FullName: r.fullName, Phone: r.phone, Email: r.email, OrganizationUnitId: unitId, PositionId: positionId, Code: e?.code, Status: e?.status || 'Active', HireDate: e?.hireDate || '2026-11-01', Gender: e?.gender });
  if (!emp) {
    did(`tạo nhân viên ${r.fullName} (${r.unit})`);
    if (APPLY) { const x = await A.form('/Employee/Insert', empForm(null)); if (!ok(x)) { fail('tạo nhân viên', x); continue; } emp = await findEmployee(r.phone); }
  } else if (emp.fullName !== r.fullName || emp.organizationUnitId !== unitId || (emp.positionId || null) !== positionId || emp.status !== 'Active') {
    did(`sửa nhân viên ${emp.code}: tên / đơn vị / chức vụ / trạng thái`);
    if (APPLY) { const x = await A.form('/Employee/Update', empForm(emp), 'PUT'); if (!ok(x)) fail('sửa nhân viên', x); }
  } else same(`nhân viên ${emp.code}`);

  // 2. tài khoản (dùng lại nếu có) – đúng 1 nhóm (trưởng kiểu cộng thêm – ROLE-2: nhóm nhân viên + nhóm trưởng, Vai trò chính = nhóm trưởng), đang hoạt động
  const wantIds = [r.group, ...(r.base ? [r.base] : [])].map(g => groups[g]);
  let user = await findUser(r.user), temp = null;
  if (!user) {
    did(`tạo tài khoản ${r.user} (nhóm ${r.base ? r.base + ' + ' : ''}${r.group})`);
    if (APPLY) {
      const x = await A.form('/User/Insert', { UserName: r.user, IsActive: true, ListUserGroupId: wantIds.join(',') });
      if (!ok(x)) { fail('tạo tài khoản', x); continue; }
      temp = x.data?.tempPassword; user = await findUser(r.user);
    }
  }
  if (user) {
    const full = (await A.get('/User/GetById', { id: user.id })).data || {};
    const cur = String(full.listUserGroupId || '').split(',').map(s => s.trim().toLowerCase()).filter(Boolean);
    const want = groups[r.group].toLowerCase(), extra = cur.filter(g => g !== want);
    if (r.base) {
      const wantSet = wantIds.map(x => x.toLowerCase()).sort().join(',');
      if (cur.slice().sort().join(',') !== wantSet || String(full.primaryGroupId || '').toLowerCase() !== want) {
        did(`${r.user}: nhóm ${r.base} + ${r.group}, Vai trò chính ${r.group}`);
        if (APPLY) { const x = await A.form('/User/Update', { Id: user.id, UserName: r.user, IsActive: true, ListUserGroupId: wantIds.join(','), PrimaryGroupId: groups[r.group] }, 'PUT'); if (!ok(x)) fail('đặt nhóm trưởng', x); }
      } else same(`${r.user}: nhóm đúng`);
    } else if (!cur.includes(want) || extra.length) {
      did(`${r.user}: chỉ thuộc nhóm ${r.group} (bỏ ${extra.length} nhóm khác)`);
      if (APPLY) { const x = await A.json('/User/SetGroupsMany', { userIds: [user.id], addGroupIds: cur.includes(want) ? [] : [groups[r.group]], removeGroupIds: extra }); if (!ok(x)) fail('đặt nhóm', x); }
    } else same(`${r.user}: nhóm đúng`);
    if (!user.isActive) { did(`${r.user}: mở khóa`); if (APPLY) await A.get('/User/SaveIsActive', { id: user.id }); }
    // 3. gắn nhân viên ↔ tài khoản (Person)
    if (emp) {
      const linked = full.personId && (await A.get('/User/GetList', { Keyword: r.user })).data?.listItem?.find(u => u.userName === r.user)?.employeeId === emp.id;
      if (!linked) {
        did(`${r.user} ↔ nhân viên ${emp.code}`);
        if (APPLY) { const x = await A.json('/Employee/LinkPerson', { employeeId: emp.id, userId: user.id }); if (!ok(x)) fail('gắn nhân viên', x); }
      } else same(`${r.user} đã gắn ${emp.code}`);
    }
    // 4. mật khẩu UAT
    await ensurePassword(user, temp);
  }
  result.push({ ...r, emp, account: user });
}

// 4b. ROLE-MULTI-1.5 (D-163 l): tài khoản kiêm nhiệm – đúng 2 nhóm + Vai trò chính (User/Update), không gắn nhân viên, không quản trị.
for (const m of MULTI) {
  console.log(`-- ${m.user} (${m.groups.join(' + ')}, chính ${m.primary})`);
  const ids = m.groups.map(g => groups[g]);
  if (ids.some(x => !x)) { fail(`${m.user}: thiếu nhóm ${m.groups.filter(g => !groups[g]).join(', ')}`); continue; }
  let user = await findUser(m.user), temp = null;
  if (!user) {
    did(`tạo tài khoản kiêm nhiệm ${m.user}`);
    if (APPLY) { const x = await A.form('/User/Insert', { UserName: m.user, IsActive: true, ListUserGroupId: ids.join(',') }); if (!ok(x)) { fail('tạo tài khoản', x); continue; } temp = x.data?.tempPassword; user = await findUser(m.user); }
  }
  if (!user) continue;
  const full = (await A.get('/User/GetById', { id: user.id })).data || {};
  const cur = String(full.listUserGroupId || '').split(',').map(x => x.trim().toLowerCase()).filter(Boolean).sort().join(',');
  const want = ids.map(x => x.toLowerCase()).sort().join(','), wantPrimary = groups[m.primary].toLowerCase();
  if (cur !== want || String(full.primaryGroupId || '').toLowerCase() !== wantPrimary) {
    did(`${m.user}: nhóm ${m.groups.join(' + ')}, Vai trò chính ${m.primary}`);
    if (APPLY) { const x = await A.form('/User/Update', { Id: user.id, UserName: m.user, IsActive: true, ListUserGroupId: ids.join(','), PrimaryGroupId: groups[m.primary], ConflictReason: '[UAT] ' + m.note }, 'PUT'); if (!ok(x)) fail('đặt nhóm kiêm nhiệm', x); }
  } else same(`${m.user}: nhóm + vai trò chính đúng`);
  if (!user.isActive) { did(`${m.user}: mở khóa`); if (APPLY) await A.get('/User/SaveIsActive', { id: user.id }); }
  if (full.isAdmin) fail(`${m.user}: không được là quản trị`);
  await ensurePassword(user, temp);
}

// 5. khóa tài khoản uat.* lạ (không xóa)
const wanted = new Set([...ROLES.map(r => r.user), ...MULTI.map(m => m.user)]);
const strange = ((await A.get('/User/GetList', { Keyword: 'uat.' })).data?.listItem || []).filter(u => u.userName?.startsWith('uat.') && !wanted.has(u.userName) && u.isActive);
for (const u of strange) did(`khóa tài khoản lạ ${u.userName}`);
if (APPLY && strange.length) { const x = await A.json('/User/LockMany', { userIds: strange.map(u => u.id) }); if (!ok(x)) fail('khóa tài khoản lạ', x); }

// 6. trưởng đơn vị – chỉ khi đơn vị chưa có trưởng (không ghi đè trưởng thật); takeHead (ROLE-2): lấy lại từ nhân viên [UAT] khác (vd trưởng cũ uat.fin-acc → uat.fin-acc-head)
const uatEmpIds = new Set(result.filter(x => x.emp).map(x => x.emp.id));
const unitsNow = Object.fromEntries(list(await A.get('/OrganizationUnit/GetAll', { PageSize: 500 })).map(o => [o.code, o]));
for (const r of result.filter(x => x.head && x.emp)) {
  for (const code of r.head) {
    const u = unitsNow[code];
    if (!u) { fail(`không có đơn vị ${code}`); continue; }
    if (u.managerId === r.emp.id) { same(`trưởng ${code} = ${r.user}`); continue; }
    if (u.managerId && !(r.takeHead && uatEmpIds.has(u.managerId))) { console.log(`  · ${code} đã có trưởng khác – giữ nguyên (ghi UAT_ROLES)`); continue; }
    did(`trưởng đơn vị ${code} = ${r.user}`);
    if (APPLY) { const x = await A.json('/OrganizationUnit/SetManager', { id: u.id, employeeId: r.emp.id }); if (!ok(x)) fail('gán trưởng ' + code, x); }
  }
}

// 7. ca: hôm nay → hết tuần sau (ngày đã qua máy chủ từ chối). HC thứ 2–7, ca bếp mọi ngày.
const from = today(), to = addDays(monday(from), 13);
const cells = [];
for (const r of result.filter(x => x.emp)) {
  const shiftId = r.shift === 'HC' ? shifts.HC : shifts.SANG_6H;
  if (!shiftId) { if (APPLY) fail(`thiếu ca ${r.shift === 'HC' ? 'HC' : 'SANG_6H'}`); continue; }
  const have = Object.fromEntries(list(await A.get('/ShiftAssignment/GetAll', { EmployeeId: r.emp.id, FromDate: from, ToDate: to, PageSize: 100 })).map(a => [String(a.workDate).slice(0, 10), a.shiftId]));
  for (let d = from; d <= to; d = addDays(d, 1)) {
    if (r.shift === 'HC' && new Date(d + 'T00:00:00Z').getUTCDay() === 0) continue; // HC nghỉ Chủ nhật
    if (have[d] === shiftId) continue;
    cells.push({ employeeId: r.emp.id, workDate: d, shiftId, who: r.user });
  }
}
if (cells.length) {
  did(`xếp ${cells.length} ô ca (${from} → ${to})`);
  if (APPLY) {
    const x = await A.json('/ShiftAssignment/AssignMany', { listCell: cells.map(({ who, ...c }) => c) }, 'PUT');
    const bad = (x.data?.listCell || x.data?.listResult || []).filter(c => c.ok === false);
    if (!ok(x) || bad.length) fail(`xếp ca: ${bad.length} ô lỗi`, bad.length ? { responseMessage: bad.slice(0, 3).map(b => b.message).join(' | ') } : x);
  }
} else same('ca đã đủ');

// 8. khách lẻ uat.khachle (RETAIL-2) – đăng nhập bằng SĐT ở cổng khách lẻ
const retailLogin = await (await fetch(API + '/RetailPortal/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ phoneNumber: RETAIL.phone, password: PASS }) })).json().catch(() => ({}));
if (ok(retailLogin)) same('khách lẻ đã có');
else {
  did(`đăng ký khách lẻ ${RETAIL.user} (SĐT ${RETAIL.phone})`);
  if (APPLY) {
    const x = await (await fetch(API + '/RetailPortal/Register', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ accountType: 'INDIVIDUAL', fullName: RETAIL.name, phoneNumber: RETAIL.phone, password: PASS, email: 'uat.khachle@delicare.test', address: RETAIL.address, website: '' }) })).json().catch(e => ({ responseMessage: e.message }));
    if (!ok(x)) fail('đăng ký khách lẻ', x);
  }
}

console.log('\nVai trò · tài khoản · nhân viên · đơn vị');
for (const r of result) console.log(`  ${r.group.padEnd(13)} ${r.user.padEnd(18)} ${(r.emp?.code || '(chưa có)').padEnd(8)} ${r.unit}`);
summary('setup-roles');

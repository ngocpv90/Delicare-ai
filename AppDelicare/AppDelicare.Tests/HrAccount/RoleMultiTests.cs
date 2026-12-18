using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.HrAccount
{
    /// <summary>
    /// ROLE-MULTI-1 (D-163 k, l): kiêm nhiệm – cặp vai trò xung đột phải ghi lý do (AuditChange "RoleConflict"), gán hàng loạt bỏ qua tài khoản sinh cặp mới,
    /// bộ lọc "Có cặp xung đột"; vai trò chính + trang đầu theo riêng vai trò chính; người lập phiếu nhận không tự kết luận QC.
    /// </summary>
    public class RoleMultiTests(InMemoryApiFactory factory) : HrAccountTestBase(factory), IClassFixture<InMemoryApiFactory>
    {
        /// <summary>Nhóm có MÃ (cặp xung đột cấu hình theo UserGroup.Code – appsettings BusinessRules:Roles:ConflictPairs).</summary>
        private async Task<Guid> CodedGroupAsync(string code, string name, params string[] screens)
        {
            Guid id = Guid.NewGuid();
            await _factory.SeedAsync(async db =>
            {
                var g = await db.UserGroup.FirstOrDefaultAsync(x => x.Code == code);
                if (g != null)
                {
                    id = g.Id;
                    return;
                }
                db.UserGroup.Add(new UserGroup { Id = id, Code = code, Name = name });
                foreach (string s in screens)
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/" + s) ?? db.ObjectMenu.Local.FirstOrDefault(m => m.MetaLink == "#/" + s);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = s, MetaLink = "#/" + s, IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(menu);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = id, ObjectMenuId = menu.Id, AllowAccess = true, AllowEdit = true, AllowExport = s == "dash-exec" }); // VCT-1: trang đầu Bảng điều hành chỉ khi được Xem + Xuất (người điều hành)
                }
            });
            return id;
        }

        private static (string, object?)[] UpdateForm(Guid id, string userName, string groups, Guid? primary = null, string? reason = null)
            => [("Id", id), ("UserName", userName), ("IsActive", true), ("ListUserGroupId", groups), ("PrimaryGroupId", primary), ("ConflictReason", reason)];

        [Fact]
        public async Task Conflicting_pair_needs_reason_then_writes_audit_and_shows_in_conflict_filter()
        {
            Guid wh = await CodedGroupAsync("OPS-WH", "Thủ kho RM"), qa = await CodedGroupAsync("QA", "QA RM");
            Guid user = await UserAsync("rm.whqa");
            using var admin = _factory.CreateAuthorizedClient();

            var fail = await admin.PutFormAsync("/api/User/Update", UpdateForm(user, "rm.whqa", $"{wh},{qa}"));
            fail.Fail("Cặp vai trò xung đột");
            (await _factory.QueryAsync(db => db.UserClaim.CountAsync(c => c.UserId == user && c.UserGroupId == qa && !c.IsDeleted))).Should().Be(0, "chưa có lý do → không gán");

            (await admin.PutFormAsync("/api/User/Update", UpdateForm(user, "rm.whqa", $"{wh},{qa}", qa, "Kho nhỏ, 1 người kiêm"))).Ok();
            (await _factory.QueryAsync(db => db.UserClaim.CountAsync(c => c.UserId == user && !c.IsDeleted))).Should().Be(2);
            var audit = await _factory.QueryAsync(db => db.AuditChange.AsNoTracking().SingleAsync(a => a.IdChange == user && a.Action == "RoleConflict"));
            audit.Changes.Should().Contain("Kho nhỏ, 1 người kiêm").And.Contain("Thủ kho RM + QA RM");
            (await _factory.QueryAsync(db => db.User.AsNoTracking().Where(u => u.Id == user).Select(u => u.PrimaryGroupId).SingleAsync())).Should().Be(qa);

            // Lưu lại cùng tập nhóm (cặp đã có) → không hỏi lý do lần nữa.
            (await admin.PutFormAsync("/api/User/Update", UpdateForm(user, "rm.whqa", $"{wh},{qa}", wh))).Ok();

            var list = (await admin.GetResultAsync("/api/User/GetRoleConflicts")).ListData.GetRawText();
            list.Should().Contain(user.ToString()).And.Contain("Thủ kho RM + QA RM");
        }

        [Fact]
        public async Task Bulk_add_group_skips_account_that_would_get_a_new_conflict()
        {
            Guid sales = await CodedGroupAsync("SAL-SALES", "KD RM"), head = await CodedGroupAsync("SAL-HEAD", "TP KD RM");
            Guid a = await UserAsync("rmb.a"), b = await UserAsync("rmb.b");
            await _factory.SeedAsync(db => { db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = a, UserGroupId = sales }); return Task.CompletedTask; });
            using var admin = _factory.CreateAuthorizedClient();
            var r = await (await admin.PostAsJsonAsync("/api/User/SetGroupsMany", new { userIds = new[] { a, b }, addGroupIds = new[] { head } })).Content.ReadAsStringAsync();
            r.Should().Contain("\"done\":1").And.Contain("rmb.a");
            (await _factory.QueryAsync(db => db.UserClaim.CountAsync(c => c.UserId == a && c.UserGroupId == head && !c.IsDeleted))).Should().Be(0);
            (await _factory.QueryAsync(db => db.UserClaim.CountAsync(c => c.UserId == b && c.UserGroupId == head && !c.IsDeleted))).Should().Be(1);
        }

        [Fact]
        public async Task Primary_role_decides_home_screen_and_is_returned_by_get_current()
        {
            Guid kit = await CodedGroupAsync("OPS-WH-RM", "Kho RM", "scm-today"), plan = await CodedGroupAsync("OPS-PLAN-RM", "Kế hoạch RM", "dash-exec");
            Guid user = await UserAsync("rm.kitplan");
            using var admin = _factory.CreateAuthorizedClient();
            (await admin.PutFormAsync("/api/User/Update", UpdateForm(user, "rm.kitplan", $"{kit},{plan}", kit))).Ok();
            using var me = _factory.CreateAuthorizedClient(user);
            var cur = (await me.GetResultAsync("/api/User/GetCurrent")).Ok();
            cur.GetProperty("primaryGroupId").GetGuid().Should().Be(kit);
            cur.GetProperty("homeScreen").GetString().Should().Be("home", "HOME-1 (D-200 a): mọi tài khoản vào Trang chủ");

            (await admin.PutFormAsync("/api/User/Update", UpdateForm(user, "rm.kitplan", $"{kit},{plan}", plan))).Ok();
            (await me.GetResultAsync("/api/User/GetCurrent")).Ok().GetProperty("homeScreen").GetString().Should().Be("home", "HOME-1: đổi vai trò chính vẫn vào Trang chủ");

            // Vai trò chính không thuộc tập nhóm → giữ vai trò chính cũ.
            (await admin.PutFormAsync("/api/User/Update", UpdateForm(user, "rm.kitplan", $"{kit},{plan}", Guid.NewGuid()))).Ok();
            (await _factory.QueryAsync(db => db.User.AsNoTracking().Where(u => u.Id == user).Select(u => u.PrimaryGroupId).SingleAsync())).Should().Be(plan);
        }

        [Fact]
        public async Task Multi_role_user_gets_one_notification_and_one_menu_item_when_both_groups_see_the_screen()
        {
            Guid g1 = await CodedGroupAsync("RM-BELL-A", "Chuông A", "rm-bell"), g2 = await CodedGroupAsync("RM-BELL-B", "Chuông B", "rm-bell");
            Guid user = await UserAsync("rm.bell");
            await _factory.SeedAsync(db =>
            {
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = g1 });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = g2 });
                return Task.CompletedTask;
            });
            var ids = await _factory.QueryAsync(db => AppDelicare.Services.Implement.Messaging.RecipientResolver.UsersWithMenuAsync(db, "#/rm-bell"));
            ids.Count(i => i == user).Should().Be(1, "kiêm 2 nhóm cùng thấy màn → chuông / bot chỉ 1 lần");
            using var me = _factory.CreateAuthorizedClient(user);
            var menu = (await me.GetResultAsync("/api/User/GetCurrent")).Ok().GetProperty("listMenu").EnumerateArray()
                .Select(m => m.TryGetProperty("metaLink", out var l) ? l.GetString() : null).Where(l => l == "#/rm-bell").Count();
            menu.Should().Be(1, "menu hợp nhóm bỏ trùng");
        }

        [Fact]
        public async Task Receipt_creator_cannot_conclude_own_qc()
        {
            Guid qa = await UserAsync("rm.qa", ["qc-inspection"]);
            Guid other = await UserAsync("rm.qa2", ["qc-inspection"]);
            Guid receipt = Guid.NewGuid(), inspection = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.GoodsReceipt.Add(new GoodsReceipt { Id = receipt, SupplierId = Guid.NewGuid(), WarehouseId = Guid.NewGuid(), ReceiptDate = Today, Status = GoodsReceiptStatus.QcPending, CreatedBy = qa });
                db.QcInspection.Add(new QcInspection { Id = inspection, GoodsReceiptId = receipt, InspectionDate = Today });
                return Task.CompletedTask;
            });
            using var self = _factory.CreateAuthorizedClient(qa);
            (await LegacyResult.ReadAsync(await self.PostAsJsonAsync("/api/QcInspection/Conclude", new { id = inspection, listLine = Array.Empty<object>() })))
                .Fail(ConstantHelper.Message.QcSelfConcludeBlocked);
            using var peer = _factory.CreateAuthorizedClient(other);
            var r = await LegacyResult.ReadAsync(await peer.PostAsJsonAsync("/api/QcInspection/Conclude", new { id = inspection, listLine = Array.Empty<object>() }));
            (r.Message ?? string.Empty).Should().NotContain("tách nhiệm", "QA khác qua được chốt tách nhiệm");
        }
    }

    /// <summary>ROLE-MULTI-1.2: production (ApprovalAdminSelfApproveAllowed = false) – quản trị viên cũng không tự duyệt yêu cầu của mình.</summary>
    public class RoleMultiAdminSelfApproveTests
    {
        [Fact]
        public async Task Admin_cannot_self_approve_when_setting_is_off()
        {
            using var f = new InMemoryApiFactory();
            f.Settings["BusinessRules:ApprovalAdminSelfApproveAllowed"] = "false";
            f.Clock.FixedNow = new DateTime(2026, 12, 10, 9, 0, 0);
            Guid person = Guid.NewGuid(), emp = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Person.Add(new Person { Id = person, FullName = "Người RM-ADM" });
                db.Employee.Add(new Employee { Id = emp, Code = "RMADM-1", EmployeeCode = "RMADM-1", FullName = "NV RMADM", PersonId = person, Status = "Active" });
                return Task.CompletedTask;
            });
            using var admin = f.CreateAuthorizedClient();
            (await admin.PostFormAsync("/api/LeaveRequest/Create", ("EmployeeId", emp), ("FromDate", new DateTime(2026, 12, 16)), ("ToDate", new DateTime(2026, 12, 16)), ("LeaveTypeCode", "ANNUAL"), ("Reason", "Việc riêng"))).Ok();
            Guid rid = await f.QueryAsync(db => db.ApprovalRequest.Where(a => a.BusinessType == LeaveRequestStatus.BusinessType).Select(a => a.Id).SingleAsync());
            (await admin.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", rid), ("Approve", true))).Fail(ConstantHelper.Message.ApprovalSelfBlocked);
        }
    }
}

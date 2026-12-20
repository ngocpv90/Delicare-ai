using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.HrAccount
{
    /// <summary>
    /// ADM-GRP-1 (D-206): kiểu nhóm suy ra (Nhóm đủ / Cộng thêm / Vai soi agent / Admin cấp tay / Quản trị / Nhóm của agent), ô lệch ma trận chuẩn +
    /// Đặt lại theo chuẩn, nhóm cộng thêm chỉ nhận người ở nhóm gốc + xem trước menu hợp 2 nhóm, Sao chép, Xóa hẳn (4 điều kiện + gõ mã),
    /// Ngừng dùng (khối LEGACY, nhóm nhận tài khoản, chặn nhóm duyệt duy nhất), Dùng lại.
    /// </summary>
    public class UserGroupAdmGrp1Tests(InMemoryApiFactory factory) : HrAccountTestBase(factory), IClassFixture<InMemoryApiFactory>
    {
        private static async Task<string> PostJson(HttpClient c, string url, object body) => await (await c.PostAsJsonAsync(url, body)).Content.ReadAsStringAsync();

        private async Task<Guid> MenuAsync(string link, string name, string? parentLink = null)
        {
            Guid id = Guid.Empty;
            await _factory.SeedAsync(async db =>
            {
                var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == link && !x.IsDeleted);
                if (m == null)
                {
                    Guid? parent = parentLink == null ? null : (await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == parentLink))?.Id;
                    m = new ObjectMenu { Id = Guid.NewGuid(), Name = name, MetaLink = link, IsActive = true, LevelShow = parentLink == null ? 1 : 2, ParentId = parent };
                    db.ObjectMenu.Add(m);
                }
                m.IsActive = true;
                id = m.Id;
            });
            return id;
        }

        private async Task<Guid> GroupAsync(string code, string? block, params (Guid Menu, string Bits)[] roles)
        {
            Guid id = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.UserGroup.Add(new UserGroup { Id = id, Code = code, Name = "Nhóm " + code, GroupBlock = block });
                foreach (var (menu, b) in roles)
                {
                    db.UserRole.Add(new UserRole
                    {
                        Id = Guid.NewGuid(), UserGroupId = id, ObjectMenuId = menu, AllowAccess = b[0] == '1', AllowAdd = b[1] == '1', AllowEdit = b[2] == '1',
                        AllowDelete = b[3] == '1', AllowPrint = b[4] == '1', AllowExport = b[5] == '1', AllowImport = b[6] == '1',
                    });
                }
                return Task.CompletedTask;
            });
            return id;
        }

        private async Task<Guid> MemberAsync(string userName, params Guid[] groups)
        {
            Guid u = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.User.Add(new User { Id = u, UserName = userName, IsActive = true });
                foreach (var g in groups)
                {
                    db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = u, UserGroupId = g });
                }
                return Task.CompletedTask;
            });
            return u;
        }

        [Fact]
        public void Kind_and_level_class_are_derived_without_columns()
        {
            PermissionKinds.Of("FIN-IT").Should().Be(PermissionKinds.Admin);
            PermissionKinds.Of("AGENT_WH").Should().Be(PermissionKinds.Agent);
            PermissionKinds.Of("OPS-PLAN").Should().Be(PermissionKinds.Mirror);
            PermissionKinds.Of("FIN-ACC-HEAD").Should().Be(PermissionKinds.Head);
            PermissionKinds.BaseOf("FIN-ACC-HEAD").Should().Be("FIN-ACC");
            PermissionKinds.Of("SEC").Should().Be(PermissionKinds.Full);
            PermissionKinds.Of("OPS-SUPPORT").Should().Be(PermissionKinds.Manual);
            PermissionKinds.HasStandard("OPS-SUPPORT").Should().BeFalse();
            // Tổ hợp tùy chỉnh trong ma trận → mức gần nhất của 5 nút.
            PermissionKinds.ClassOf("1110000", false).Should().Be(UserRoleLevels.Edit);
            PermissionKinds.ClassOf("1111001", false).Should().Be(UserRoleLevels.Full);
            PermissionKinds.ClassOf("1000110", false).Should().Be(UserRoleLevels.ViewPrint);
            PermissionKinds.ClassOf("1000000", false).Should().Be(UserRoleLevels.View);
            PermissionKinds.ClassOf("0000000", false).Should().Be(UserRoleLevels.None);
            PermissionKinds.ClassOf("1010000", true).Should().Be(UserRoleLevels.Approve);
            PermissionKinds.StdBits("OPS-KIT-HEAD", "#/wf-inbox?type=kb-sop").Should().Be("1010000");
            PermissionKinds.StdBits("SEC", "#/menu-dish").Should().Be("0000000");
            PermissionKinds.StdBits("OPS-SUPPORT", "#/home").Should().BeNull();
        }

        [Fact]
        public async Task Diff_against_standard_is_listed_and_reset_to_standard_fixes_only_diff_cells()
        {
            await MenuAsync("#/g206-a", "Nhóm G206 A");
            Guid dish = await MenuAsync("#/menu-dish", "Món ăn", "#/g206-a");
            Guid k70 = await MenuAsync("#/knowledge?folder=70", "Tri thức 70", "#/g206-a");
            Guid sec = await GroupAsync("SEC", "SEC", (dish, "1110110"));
            using var admin = _factory.CreateAuthorizedClient();

            var row = (await admin.GetResultAsync("/api/UserGroup/GetList?keyword=SEC")).Ok().GetProperty("listItem").EnumerateArray().Single(x => x.GetProperty("code").GetString() == "SEC");
            row.GetProperty("kind").GetString().Should().Be("FULL");
            row.GetProperty("diffCount").GetInt32().Should().BeGreaterThanOrEqualTo(2, "Món ăn có quyền ngoài chuẩn, Tri thức 70 thiếu quyền Xem chuẩn");
            row.GetProperty("screensDo").GetInt32().Should().Be(1);

            var levels = (await admin.GetResultAsync("/api/UserRole/GetLevels?userGroupId=" + sec)).Ok();
            levels.GetProperty("kind").GetString().Should().Be("FULL");
            var items = levels.GetProperty("listItem").EnumerateArray().ToList();
            var d = items.Single(i => i.GetProperty("objectMenuId").GetGuid() == dish);
            d.GetProperty("levelClass").GetString().Should().Be("S");
            d.GetProperty("stdLevel").GetString().Should().Be("NONE");
            items.Single(i => i.GetProperty("objectMenuId").GetGuid() == k70).GetProperty("stdLevel").GetString().Should().Be("X");

            (await PostJson(admin, "/api/UserGroup/ResetToStandard", new { id = sec })).Should().Contain("\"responseCode\":200");
            var after = (await admin.GetResultAsync("/api/UserGroup/GetList?keyword=SEC")).Ok().GetProperty("listItem").EnumerateArray().Single(x => x.GetProperty("code").GetString() == "SEC");
            after.GetProperty("diffCount").GetInt32().Should().Be(0);
            (await _factory.QueryAsync(db => db.UserRole.AsNoTracking().SingleAsync(r => r.UserGroupId == sec && r.ObjectMenuId == k70))).AllowAccess.Should().BeTrue();
            (await _factory.QueryAsync(db => db.AuditChange.AnyAsync(a => a.IdChange == sec && a.Action == UserGroupService.ResetAction))).Should().BeTrue();
            // Nhóm tạo tay: không có chuẩn → không đặt lại được.
            Guid manual = await GroupAsync("T206-MAN", "OPS");
            (await PostJson(admin, "/api/UserGroup/ResetToStandard", new { id = manual })).Should().Contain("không có ma trận chuẩn");
        }

        [Fact]
        public async Task Head_group_only_takes_members_of_base_group_and_preview_is_union()
        {
            await MenuAsync("#/g206-b", "Nhóm G206 B");
            Guid voucher = await MenuAsync("#/g206-voucher", "Chứng từ G206", "#/g206-b");
            Guid baseG = await GroupAsync("FIN-ACC", "FIN", (voucher, "1000000"));
            Guid head = await GroupAsync("FIN-ACC-HEAD", "FIN");
            Guid other = await GroupAsync("T206-OTHER", "OPS");
            Guid inBase = await MemberAsync("u206.base", baseG), outside = await MemberAsync("u206.out", other);
            using var admin = _factory.CreateAuthorizedClient();

            var res = await PostJson(admin, "/api/UserGroup/AddUsers", new { userGroupId = head, userIds = new[] { inBase, outside } });
            res.Should().Contain("\"done\":1").And.Contain("u206.out").And.Contain("FIN-ACC");
            var prev = await PostJson(admin, "/api/UserRole/GetPreviewDraft", new { userGroupId = head, items = Array.Empty<object>() });
            prev.Should().Contain("Chứng từ G206", "menu nhóm cộng thêm = hợp với nhóm gốc");
            var lv = (await admin.GetResultAsync("/api/UserRole/GetLevels?userGroupId=" + head)).Ok();
            lv.GetProperty("kind").GetString().Should().Be("HEAD");
            lv.GetProperty("baseGroupId").GetGuid().Should().Be(baseG);
        }

        [Fact]
        public async Task Copy_delete_retire_with_receiver_and_reactivate()
        {
            await MenuAsync("#/g206-c", "Nhóm G206 C");
            Guid scr = await MenuAsync("#/g206-scr", "Màn G206", "#/g206-c");
            Guid apr = await MenuAsync("#/wf-inbox?type=g206", "Duyệt G206", "#/g206-c");
            Guid src = await GroupAsync("T206-SRC", "OPS", (scr, "1110110"));
            using var admin = _factory.CreateAuthorizedClient();

            // Sao chép → nhóm tạo tay, chép quyền.
            var copy = await PostJson(admin, "/api/UserGroup/Copy", new { fromId = src, name = "Nhóm sao chép G206", code = "t206-copy", groupBlock = "OPS" });
            copy.Should().Contain("\"responseCode\":200");
            var copied = await _factory.QueryAsync(db => db.UserGroup.AsNoTracking().SingleAsync(g => g.Code == "T206-COPY" && !g.IsDeleted));
            (await _factory.QueryAsync(db => db.UserRole.AsNoTracking().SingleAsync(r => r.UserGroupId == copied.Id && r.ObjectMenuId == scr))).AllowEdit.Should().BeTrue();
            (await PostJson(admin, "/api/UserGroup/Copy", new { name = "Nhóm G206 trùng", code = "T206-COPY", groupBlock = "OPS" })).Should().Contain("đã có");

            // Xóa: nhóm chuẩn → không; nhóm tạo tay → phải gõ đúng mã.
            Guid std = await GroupAsync("SEC-HEAD", "SEC");
            (await admin.GetResultAsync("/api/UserGroup/GetDeleteCheck?id=" + std)).Ok().GetProperty("canDelete").GetBoolean().Should().BeFalse();
            (await PostJson(admin, "/api/UserGroup/DeleteGroup", new { id = std, confirmCode = "SEC-HEAD" })).Should().Contain("ma trận quyền chuẩn");
            (await PostJson(admin, "/api/UserGroup/DeleteGroup", new { id = copied.Id, confirmCode = "SAI" })).Should().Contain("Gõ đúng mã");
            (await PostJson(admin, "/api/UserGroup/DeleteGroup", new { id = copied.Id, confirmCode = "t206-copy" })).Should().Contain("\"responseCode\":200");
            (await _factory.QueryAsync(db => db.UserGroup.AsNoTracking().Where(g => g.Id == copied.Id).Select(g => g.IsDeleted).SingleAsync())).Should().BeTrue();
            (await _factory.QueryAsync(db => db.UserRole.AnyAsync(r => r.UserGroupId == copied.Id && !r.IsDeleted))).Should().BeFalse();

            // Ngừng dùng: còn tài khoản → bắt chọn nhóm nhận; chuyển xong nhóm sang LEGACY, tài khoản ở nhóm nhận.
            Guid receiver = await GroupAsync("T206-RCV", "OPS");
            Guid u = await MemberAsync("u206.move", src);
            (await PostJson(admin, "/api/UserGroup/Retire", new { id = src })).Should().Contain("chọn nhóm nhận");
            (await PostJson(admin, "/api/UserGroup/Retire", new { id = src, receiverGroupId = receiver })).Should().Contain("\"responseCode\":200");
            (await _factory.QueryAsync(db => db.UserGroup.AsNoTracking().SingleAsync(g => g.Id == src))).GroupBlock.Should().Be("LEGACY");
            (await _factory.QueryAsync(db => db.UserClaim.AnyAsync(c => c.UserId == u && c.UserGroupId == receiver && !c.IsDeleted))).Should().BeTrue();
            (await _factory.QueryAsync(db => db.UserClaim.AnyAsync(c => c.UserId == u && c.UserGroupId == src && !c.IsDeleted))).Should().BeFalse();
            // Nhóm ngừng không nhận tài khoản; dùng lại phải chọn khối đang dùng.
            (await PostJson(admin, "/api/UserGroup/AddUsers", new { userGroupId = src, userIds = new[] { u } })).Should().Contain("không nhận tài khoản");
            (await PostJson(admin, "/api/UserGroup/Reactivate", new { id = src, groupBlock = "LEGACY" })).Should().Contain("Chọn khối");
            (await PostJson(admin, "/api/UserGroup/Reactivate", new { id = src, groupBlock = "OPS" })).Should().Contain("\"responseCode\":200");

            // Nhóm duyệt duy nhất của một loại yêu cầu → không ngừng được; Quản trị → không ngừng được.
            Guid soleApprover = await GroupAsync("T206-APR", "OPS", (apr, "1010000"));
            (await PostJson(admin, "/api/UserGroup/Retire", new { id = soleApprover })).Should().Contain("duyệt duy nhất").And.Contain("Duyệt G206");
            Guid it = await GroupAsync("FIN-IT", "FIN");
            (await PostJson(admin, "/api/UserGroup/Retire", new { id = it })).Should().Contain("Không ngừng dùng được");
        }
    }
}

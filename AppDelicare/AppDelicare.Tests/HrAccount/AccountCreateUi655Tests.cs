using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement.Identity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.HrAccount
{
    /// <summary>
    /// UI-6.55 (D-150): tên đăng nhập gợi ý "tenhodem" (bỏ dấu, đ→d, trùng → số nhỏ nhất còn trống, so cả tài khoản đã khóa / xóa mềm và yêu cầu chờ duyệt),
    /// tạo từ màn Nhân viên (từng người + hàng loạt, trùng giữa dòng báo lỗi, không tạo dở dang), Nhân sự gửi yêu cầu kèm tên – IT sửa tên khi duyệt,
    /// nhóm hệ thống / nhóm cũ không cấp cho nhân viên, bộ chọn nhóm theo khối (ẩn nhóm cũ, nhóm hệ thống chỉ quản trị).
    /// </summary>
    public class AccountCreateUi655Tests
    {
        [Theory]
        [InlineData("Phạm Văn Ngọc", "ngocpv")]
        [InlineData("Phạm Văn Ngoc", "ngocpv")]
        [InlineData("Nguyễn Thị Thu Hà", "hantt")]
        [InlineData("Đặng Văn Đông", "dongdv")]
        [InlineData("  trần   đức  anh ", "anhtd")]
        [InlineData("Lan", "lan")]
        [InlineData("[UAT-E2E] Nhân viên mới Kế toán", "toannvmk")]
        [InlineData("Phạm Văn Ngọc (Kế toán)", "ngocpv")]
        [InlineData("An", "annv")]
        public void Base_is_given_name_plus_initials_without_diacritics(string full, string expected) => UserNameRules.Base(full).Should().Be(expected);

        [Fact]
        public void Suggest_adds_smallest_free_number_and_rules_reject_bad_format_and_reserved()
        {
            var taken = new HashSet<string> { "ngocpv", "ngocpv1", "ngocpv3" };
            UserNameRules.Suggest("Phạm Văn Ngọc", taken.Contains).Should().Be("ngocpv2");
            UserNameRules.Suggest("Ad Min", _ => false).Should().Be("minA".ToLowerInvariant());
            UserNameRules.Suggest("Root", _ => false).Should().Be("root1", "tên dành riêng không dùng");
            UserNameRules.FormatError("Ngoc PV").Should().Contain("chữ thường");
            UserNameRules.FormatError("ab").Should().Contain("3–30");
            UserNameRules.FormatError("admin").Should().Contain("dành riêng");
            UserNameRules.FormatError("ngoc.pv_01-a").Should().BeNull();
            UserNameRules.Key("NgọcPV").Should().Be("ngocpv");
        }

        private sealed class World(InMemoryApiFactory f) : HrAccountTestBase(f)
        {
            public Task<Guid> User(string userName, string[]? screens = null, bool isAdmin = false) => UserAsync(userName, screens, isAdmin: isAdmin);

            public async Task<Guid> Emp(string code, string fullName, string? positionCode = null)
            {
                Guid id = await EmployeeAsync(code);
                await _factory.SeedAsync(async db =>
                {
                    var e = await db.Employee.SingleAsync(x => x.Id == id);
                    e.FullName = fullName;
                    if (positionCode != null)
                    {
                        var p = await db.Position.FirstOrDefaultAsync(x => x.Code == positionCode) ?? db.Position.Local.FirstOrDefault(x => x.Code == positionCode);
                        if (p == null)
                        {
                            p = new Position { Id = Guid.NewGuid(), Code = positionCode, Name = positionCode };
                            db.Position.Add(p);
                        }
                        e.PositionId = p.Id;
                    }
                });
                return id;
            }

            public Task Groups(params (string Code, string? Block)[] groups) => _factory.SeedAsync(db =>
            {
                foreach (var (code, block) in groups)
                {
                    db.UserGroup.Add(new UserGroup { Id = Guid.NewGuid(), Code = code, Name = code, GroupBlock = block });
                }
                return Task.CompletedTask;
            });

            public InMemoryApiFactory F => _factory;
        }

        private static async Task<World> SetupAsync()
        {
            var f = new InMemoryApiFactory();
            var w = new World(f);
            await w.Groups(("OPS-WH", "OPS"), ("FIN-ACC", "FIN"), ("AGENT_X", AppDelicare.Model.Helper.UserGroupBlocks.System), ("17", AppDelicare.Model.Helper.UserGroupBlocks.Legacy));
            return w;
        }

        private static async Task<LegacyResult> CreateAsync(HttpClient c, Guid emp, string? userName, string groups = "OPS-WH")
            => await LegacyResult.ReadAsync(await c.PostAsync("/api/User/CreateForEmployee", JsonContent.Create(new { employeeId = emp, groups, userName })));

        [Fact]
        public async Task Create_uses_suggested_name_numbers_duplicates_and_counts_locked_or_deleted_accounts()
        {
            var w = await SetupAsync();
            using var _ = w.F;
            using var it = w.F.CreateAuthorizedClient(await w.User("it.655", ["#/adm-user", "#/adm-employee"]));
            await w.F.SeedAsync(db =>
            {
                db.User.Add(new User { Id = Guid.NewGuid(), UserName = "hantt", IsActive = false }); // đã khóa
                db.User.Add(new User { Id = Guid.NewGuid(), UserName = "dongdv", IsActive = true, IsDeleted = true }); // đã xóa mềm
                return Task.CompletedTask;
            });
            Guid ngoc = await w.Emp("NV-231", "Phạm Văn Ngọc"), ngoc2 = await w.Emp("NV-245", "Phạm Văn Ngoc"), ha = await w.Emp("NV-198", "Nguyễn Thị Thu Hà"), dong = await w.Emp("NV-260", "Đặng Văn Đông");

            (await LegacyResult.ReadAsync(await it.PostAsync("/api/User/SuggestUserName", JsonContent.Create(new { employeeId = ngoc })))).Ok().GetProperty("userName").GetString().Should().Be("ngocpv");
            (await CreateAsync(it, ngoc, null)).Ok().GetProperty("userName").GetString().Should().Be("ngocpv", "trống = gợi ý tên + chữ đầu họ / đệm (không còn = mã NV)");
            (await LegacyResult.ReadAsync(await it.PostAsync("/api/User/SuggestUserName", JsonContent.Create(new { employeeId = ngoc2 })))).Ok().GetProperty("userName").GetString().Should().Be("ngocpv1");
            (await CreateAsync(it, ngoc2, "ngocpv")).Fail("gợi ý ngocpv1");
            (await CreateAsync(it, ngoc2, "NgocPV 1")).Fail("chữ thường");
            (await CreateAsync(it, ngoc2, "admin")).Fail("dành riêng");
            (await CreateAsync(it, ngoc2, null)).Ok().GetProperty("userName").GetString().Should().Be("ngocpv1");
            (await CreateAsync(it, ha, null)).Ok().GetProperty("userName").GetString().Should().Be("hantt1", "hantt đã có (tài khoản đã khóa) – không dùng lại");
            (await CreateAsync(it, dong, null)).Ok().GetProperty("userName").GetString().Should().Be("dongdv1", "dongdv của tài khoản đã xóa mềm – không dùng lại");

            var check = (await it.GetResultAsync($"/api/User/CheckUserName?userName=ngocpv&employeeId={ngoc}")).Ok();
            check.GetProperty("ok").GetBoolean().Should().BeFalse();
            check.GetProperty("suggestion").GetString().Should().Be("ngocpv2");
            (await it.GetResultAsync("/api/User/CheckUserName?userName=ngoc.kho")).Ok().GetProperty("ok").GetBoolean().Should().BeTrue();

            // Tài khoản đã có giữ nguyên tên; nhóm hệ thống / nhóm cũ không cấp cho nhân viên.
            Guid lan = await w.Emp("NV-172", "Vũ Thị Lan");
            (await CreateAsync(it, lan, null, "AGENT_X")).Fail("nhóm hệ thống");
            (await CreateAsync(it, lan, null, "17")).Fail("nhóm cũ");
            (await w.F.QueryAsync(db => db.User.CountAsync(u => u.UserName == "lanvt"))).Should().Be(0);
        }

        [Fact]
        public async Task Bulk_checks_all_rows_first_reports_duplicates_between_rows_then_creates_all_in_one_go()
        {
            var w = await SetupAsync();
            using var _ = w.F;
            using var it = w.F.CreateAuthorizedClient(await w.User("it.655b", ["#/adm-user", "#/adm-employee"]));
            Guid a = await w.Emp("NV-301", "Phạm Văn Ngọc"), b = await w.Emp("NV-302", "Phạm Văn Ngoc"), c = await w.Emp("NV-303", "Nguyễn Thị Thu Hà");

            var bad = await LegacyResult.ReadAsync(await it.PostAsync("/api/User/CreateForEmployees", JsonContent.Create(new
            {
                listItem = new[] { new { employeeId = a, userName = "ngocpv", groups = "OPS-WH" }, new { employeeId = b, userName = "ngocpv", groups = "OPS-WH" }, new { employeeId = c, userName = "hantt", groups = "AGENT_X" } },
            })));
            bad.Fail("2 dòng cần sửa");
            var errors = bad.Data.GetProperty("listError").EnumerateArray().ToList();
            errors.Single(e => e.GetProperty("employeeId").GetGuid() == b).GetProperty("message").GetString().Should().Contain("Trùng tên đăng nhập với dòng khác");
            errors.Single(e => e.GetProperty("employeeId").GetGuid() == b).GetProperty("suggestion").GetString().Should().Be("ngocpv1");
            errors.Single(e => e.GetProperty("employeeId").GetGuid() == c).GetProperty("field").GetString().Should().Be("groups");
            (await w.F.QueryAsync(db => db.User.CountAsync(u => u.UserName!.StartsWith("ngocpv") || u.UserName == "hantt"))).Should().Be(0, "có dòng lỗi → không tạo dòng nào");

            var ok = (await LegacyResult.ReadAsync(await it.PostAsync("/api/User/CreateForEmployees", JsonContent.Create(new
            {
                listItem = new[] { new { employeeId = a, userName = (string?)null, groups = "OPS-WH" }, new { employeeId = b, userName = (string?)null, groups = "OPS-WH" }, new { employeeId = c, userName = (string?)null, groups = "FIN-ACC" } },
            })))).Ok();
            ok.GetProperty("listCreated").EnumerateArray().Select(x => x.GetProperty("userName").GetString()).Should().Equal("ngocpv", "ngocpv1", "hantt");
            ok.GetProperty("listCreated").EnumerateArray().Should().OnlyContain(x => !string.IsNullOrEmpty(x.GetProperty("temporaryPassword").GetString()), "chưa liên kết bot → hiện mật khẩu tạm một lần");
            (await w.F.QueryAsync(db => db.Employee.CountAsync(e => (e.Id == a || e.Id == b || e.Id == c) && e.PersonId != null))).Should().Be(3);
        }

        [Fact]
        public async Task Admin_can_request_and_approve_own_account_even_when_admin_self_approval_is_off()
        {
            // ACC-SELF-1 (anh chốt 19/12): vẫn cần IT duyệt; quản trị viên tự tạo yêu cầu cấp tài khoản và tự duyệt được (cấu hình production: ApprovalAdminSelfApproveAllowed = false).
            var f = new InMemoryApiFactory();
            f.Settings["BusinessRules:ApprovalAdminSelfApproveAllowed"] = "false";
            var w = new World(f);
            using var _ = f;
            await w.Groups(("OPS-WH", "OPS"));
            using var admin = f.CreateAuthorizedClient();
            Guid a = await w.Emp("NV-501", "Lê Văn Tự");
            Guid ra = (await LegacyResult.ReadAsync(await admin.PostAsync("/api/Employee/RequestAccount", JsonContent.Create(new { employeeId = a, groups = "OPS-WH" })))).Ok().GetGuid();
            (await admin.GetResultAsync("/api/ApprovalRequest/GetMyPending")).ListData.EnumerateArray().Should().Contain(x => x.GetProperty("id").GetGuid() == ra, "admin thấy yêu cầu tài khoản của mình");
            (await admin.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", ra), ("Approve", true), ("Proposal", "{\"groups\":[\"OPS-WH\"],\"userName\":\"tulv\"}"))).Ok();
            (await f.QueryAsync(db => db.User.CountAsync(u => u.UserName == "tulv" && !u.IsDeleted))).Should().Be(1);
        }

        [Fact]
        public async Task Hr_request_carries_suggested_name_two_requests_get_different_names_and_it_can_rename_when_approving()
        {
            var w = await SetupAsync();
            using var _ = w.F;
            using var hr = w.F.CreateAuthorizedClient(await w.User("hr.655", ["#/adm-employee"]));
            using var it = w.F.CreateAuthorizedClient(await w.User("it.655c", ["adm-user", "#/adm-user"]));
            Guid a = await w.Emp("NV-401", "Phạm Văn Ngọc"), b = await w.Emp("NV-402", "Phạm Văn Ngọc");

            (await hr.PostAsync("/api/User/CreateForEmployees", JsonContent.Create(new { listItem = new[] { new { employeeId = a } } }))).StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden, "Nhân sự không tạo thẳng");
            Guid ra = (await LegacyResult.ReadAsync(await hr.PostAsync("/api/Employee/RequestAccount", JsonContent.Create(new { employeeId = a, groups = "OPS-WH" })))).Ok().GetGuid();
            Guid rb = (await LegacyResult.ReadAsync(await hr.PostAsync("/api/Employee/RequestAccount", JsonContent.Create(new { employeeId = b, groups = "OPS-WH" })))).Ok().GetGuid();
            (await LegacyResult.ReadAsync(await hr.PostAsync("/api/Employee/RequestAccount", JsonContent.Create(new { employeeId = a, groups = "AGENT_X" })))).Fail();

            var pend = (await it.GetResultAsync("/api/User/GetPendingRequests")).ListData.EnumerateArray().ToList();
            pend.Single(p => p.GetProperty("approvalId").GetGuid() == ra).GetProperty("userName").GetString().Should().Be("ngocpv");
            pend.Single(p => p.GetProperty("approvalId").GetGuid() == rb).GetProperty("userName").GetString().Should().Be("ngocpv1", "tên đang giữ ở yêu cầu chờ duyệt cũng tính là đã dùng");

            (await it.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", rb), ("Approve", true), ("Proposal", "{\"groups\":[\"OPS-WH\"],\"userName\":\"ngocpv\"}"))).Fail("đã có tài khoản dùng");
            (await it.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", rb), ("Approve", true), ("Proposal", "{\"groups\":[\"OPS-WH\"],\"userName\":\"ngoc.kho\"}"))).Ok();
            (await it.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", ra), ("Approve", true))).Ok();
            var users = await w.F.QueryAsync(db => db.User.Where(u => u.UserName == "ngoc.kho" || u.UserName == "ngocpv").Select(u => u.UserName).ToListAsync());
            users.Should().BeEquivalentTo(["ngoc.kho", "ngocpv"]);
        }

        [Fact]
        public async Task Group_options_hide_legacy_and_show_system_only_to_admin_and_employee_list_has_account_chips()
        {
            var w = await SetupAsync();
            using var _ = w.F;
            using var it = w.F.CreateAuthorizedClient(await w.User("it.655d", ["#/adm-user", "#/adm-employee"]));
            using var admin = w.F.CreateAuthorizedClient();
            var codes = (await it.GetResultAsync("/api/User/GetGroupOptions?system=true")).ListData.EnumerateArray().Select(x => x.GetProperty("code").GetString()).ToList();
            codes.Should().Contain(["OPS-WH", "FIN-ACC"]).And.NotContain("17").And.NotContain("AGENT_X", "không phải quản trị");
            var all = (await admin.GetResultAsync("/api/User/GetGroupOptions?system=true")).ListData.EnumerateArray().ToList();
            all.Select(x => x.GetProperty("code").GetString()).Should().Contain("AGENT_X").And.NotContain("17");
            all.Single(x => x.GetProperty("code").GetString() == "OPS-WH").GetProperty("blockName").GetString().Should().Be("Vận hành");
            (await admin.GetResultAsync("/api/User/GetGroupOptions")).ListData.EnumerateArray().Select(x => x.GetProperty("code").GetString()).Should().NotContain("AGENT_X");

            Guid a = await w.Emp("NV-501", "Lê Thị Hồng Nhung"), b = await w.Emp("NV-502", "Trần Đức Anh");
            (await CreateAsync(it, a, null)).Ok();
            var list = (await it.GetResultAsync("/api/Employee/GetList?account=NONE")).Ok();
            list.GetProperty("accountHasCount").GetInt32().Should().BeGreaterThanOrEqualTo(1);
            list.GetProperty("accountNoneCount").GetInt32().Should().Be(list.GetProperty("listItem").GetArrayLength());
            list.GetProperty("listItem").EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).Should().Contain(b).And.NotContain(a);
            (await it.GetResultAsync("/api/Employee/GetList?account=HAS")).Ok().GetProperty("listItem").EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).Should().Contain(a).And.NotContain(b);
        }
    }
}

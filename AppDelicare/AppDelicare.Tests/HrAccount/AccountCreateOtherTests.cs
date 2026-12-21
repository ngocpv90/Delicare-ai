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
    /// ACC-OTHER (anh 20/12/2026): tài khoản đăng nhập có thể là nhân viên hoặc KHÔNG phải nhân viên; người có quyền Thêm ở màn Tài khoản tạo thẳng, không qua duyệt.
    /// User/CreateForPerson → Person + User INTERNAL không gắn Employee, nhóm nghiệp vụ (không nhóm hệ thống / nhóm cũ), mật khẩu tạm trả về 1 lần;
    /// danh sách Tài khoản phân loại "OTHER" (khác tài khoản hệ thống); Nhân viên 360 không hiện "Đề nghị cấp" cho người tạo thẳng được.
    /// </summary>
    public class AccountCreateOtherTests
    {
        private sealed class World(InMemoryApiFactory f) : HrAccountTestBase(f)
        {
            public Task<Guid> User(string userName, string[]? screens = null) => UserAsync(userName, screens);
            public Task<Guid> Emp(string code) => EmployeeAsync(code);
            public InMemoryApiFactory F => _factory;
        }

        private static async Task<World> SetupAsync()
        {
            var f = new InMemoryApiFactory();
            var w = new World(f);
            await f.SeedAsync(db =>
            {
                db.UserGroup.Add(new UserGroup { Id = Guid.NewGuid(), Code = "OPS-WH", Name = "Nhân viên kho", GroupBlock = "OPS" });
                db.UserGroup.Add(new UserGroup { Id = Guid.NewGuid(), Code = "AGENT_X", Name = "AGENT_X", GroupBlock = UserGroupBlocks.System });
                db.UserGroup.Add(new UserGroup { Id = Guid.NewGuid(), Code = "17", Name = "17", GroupBlock = UserGroupBlocks.Legacy });
                return Task.CompletedTask;
            });
            return w;
        }

        private static async Task<LegacyResult> CreateAsync(HttpClient c, string? fullName, string? userName, string groups = "OPS-WH", string? phone = null)
            => await LegacyResult.ReadAsync(await c.PostAsync("/api/User/CreateForPerson", JsonContent.Create(new { fullName, phoneNumber = phone, userName, groups })));

        [Fact]
        public async Task It_creates_non_employee_account_directly_with_business_groups_and_one_time_password()
        {
            var w = await SetupAsync();
            using var _ = w.F;
            using var it = w.F.CreateAuthorizedClient(await w.User("it.other", ["#/adm-user", "#/adm-employee"]));

            (await CreateAsync(it, "  ", null)).Fail("họ tên");
            (await CreateAsync(it, "Nguyễn Văn An", null, "")).Fail("nhóm quyền");
            (await CreateAsync(it, "Nguyễn Văn An", null, "AGENT_X")).Fail("nhóm hệ thống");
            (await CreateAsync(it, "Nguyễn Văn An", null, "17")).Fail("nhóm cũ");
            (await CreateAsync(it, "Nguyễn Văn An", "An NV")).Fail("chữ thường");

            var ok = (await CreateAsync(it, "Nguyễn Văn An", null, phone: "0901234567")).Ok();
            ok.GetProperty("userName").GetString().Should().Be("annv", "trống = gợi ý theo họ tên");
            ok.GetProperty("temporaryPassword").GetString().Should().NotBeNullOrWhiteSpace("người ngoài chưa có bot → xem 1 lần");
            (await CreateAsync(it, "Nguyễn Văn An", "annv")).Fail("gợi ý annv1");

            var (user, person, groups, emp) = await w.F.QueryAsync(async db =>
            {
                var u = await db.User.SingleAsync(x => x.UserName == "annv");
                var p = await db.Person.SingleAsync(x => x.Id == u.PersonId);
                var g = await (from c in db.UserClaim join gr in db.UserGroup on c.UserGroupId equals gr.Id where c.UserId == u.Id && !c.IsDeleted select gr.Code).ToListAsync();
                var e = await db.Employee.AnyAsync(x => x.PersonId == p.Id);
                return (u, p, g, e);
            });
            user.IsActive.Should().BeTrue();
            user.IsAdmin.Should().BeFalse();
            user.AccountType.Should().Be(PersonLink.Internal);
            person.FullName.Should().Be("Nguyễn Văn An");
            person.PhoneNumber.Should().Be("0901234567");
            groups.Should().BeEquivalentTo(["OPS-WH"]);
            emp.Should().BeFalse("không tạo hồ sơ nhân viên");

            // Danh sách Tài khoản: "Không phải nhân viên" (OTHER) – khác tài khoản hệ thống (nhóm khối SYSTEM / chưa có nhóm).
            await w.F.SeedAsync(async db =>
            {
                var agent = new User { Id = Guid.NewGuid(), UserName = "agent.x", IsActive = true, AccountType = PersonLink.Internal };
                db.User.Add(agent);
                var g = await db.UserGroup.SingleAsync(x => x.Code == "AGENT_X");
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = agent.Id, UserGroupId = g.Id });
            });
            var list = (await it.GetResultAsync("/api/User/GetList")).Ok().GetProperty("listItem").EnumerateArray()
                .ToDictionary(x => x.GetProperty("userName").GetString()!, x => x.GetProperty("kind").GetString());
            list["annv"].Should().Be("OTHER");
            list["agent.x"].Should().Be("SYSTEM");
            (await it.GetResultAsync("/api/User/GetList?type=OTHER")).Ok().GetProperty("listItem").EnumerateArray()
                .Select(x => x.GetProperty("userName").GetString()).Should().Contain("annv").And.NotContain("agent.x");
        }

        [Fact]
        public async Task Without_add_right_on_accounts_cannot_create_and_hr_still_requests_while_it_creates_directly()
        {
            var w = await SetupAsync();
            using var _ = w.F;
            using var hr = w.F.CreateAuthorizedClient(await w.User("hr.other", ["#/adm-employee"]));
            using var it = w.F.CreateAuthorizedClient(await w.User("it.other2", ["#/adm-user", "#/adm-employee"]));

            (await hr.PostAsync("/api/User/CreateForPerson", JsonContent.Create(new { fullName = "Lê Thị Bình", groups = "OPS-WH" })))
                .StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden, "chỉ người có quyền Thêm ở màn Tài khoản");

            Guid emp = await w.Emp("NV-901");
            static List<string?> Acts(System.Text.Json.JsonElement d) => d.GetProperty("actions").EnumerateArray().Select(x => x.GetString()).ToList();
            Acts((await hr.GetResultAsync("/api/Employee/GetAccount?id=" + emp)).Ok()).Should().Contain("request").And.NotContain("create");
            Acts((await it.GetResultAsync("/api/Employee/GetAccount?id=" + emp)).Ok()).Should().Contain("create").And.NotContain("request", "tạo thẳng được thì không phải đề nghị chờ duyệt");
        }
    }
}

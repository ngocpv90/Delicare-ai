using System.Text.RegularExpressions;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// MENU-7 (D-212 – anh duyệt 2026-12-22 11:32): menu 12 nhóm theo mảng việc + 4 điểm quyền (g). Ma trận chuẩn sinh từ Seeds.Menu5.cs (CodeGen --layers security):
    /// <see cref="PermissionStandard"/> (dùng lúc chạy) và DB/seed/Z_Menu_sync.sql (menu hội tụ) – cùng nguồn với DB.
    /// </summary>
    public class Menu7Tests : IClassFixture<InMemoryApiFactory>
    {
        private static readonly DateTime Monday = new(2026, 12, 14);
        private readonly InMemoryApiFactory _factory;

        public Menu7Tests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = new DateTime(2026, 12, 10, 8, 0, 0);
        }

        private static string RepoPath(params string[] parts)
        {
            string? dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "CLAUDE.md")))
            {
                dir = Path.GetDirectoryName(dir);
            }
            return Path.Combine([dir!, .. parts]);
        }

        private static string Bits(string role, string link) =>
            PermissionStandard.Matrix.TryGetValue(role, out var m) && m.TryGetValue(link, out string? b) ? b : "0000000";

        [Fact]
        public void Menu_has_12_groups_in_fixed_order_and_home_is_not_a_sidebar_group()
        {
            string sql = File.ReadAllText(RepoPath("DB", "seed", "Z_Menu_sync.sql"));
            var rows = Regex.Matches(sql, @"\(N'(?<link>#/group/[^']+)', 1, NULL, (?<ord>\d+), N'(?<name>[^']+)', N'[^']*', (?<act>[01])\)")
                .Select(m => (Link: m.Groups["link"].Value, Order: int.Parse(m.Groups["ord"].Value), Name: m.Groups["name"].Value, Active: m.Groups["act"].Value == "1"))
                .ToList();
            rows.Should().NotBeEmpty();
            // Trang chủ (#/group/00) giữ dòng + quyền home / wf-task nhưng FE không đưa lên thanh bên (D-212 a, e).
            rows.Where(r => r.Active && r.Link != "#/group/00").OrderBy(r => r.Order).Select(r => r.Name).Should().Equal(
                "Phê duyệt", "Ban điều hành", "Khách hàng & NCC", "Kế hoạch kinh doanh", "Kho", "Sản xuất", "Chất lượng & ATTP",
                "Giao vận", "Kế toán", "Nhân sự", "Danh mục & tài liệu", "Quản trị hệ thống");
            rows.Where(r => !r.Active).Select(r => r.Link).Should().Contain(["#/group/04", "#/group/13"], "nhóm Mua hàng / Tài liệu & Tri thức bỏ – dòng giữ, tắt");
            // Đổi tên mục (D-212 c) + mã màn không đổi.
            sql.Should().Contain("(N'#/scm-supplier', 2, N'#/group/02',").And.Contain("N'Nhà cung cấp & báo giá'");
            sql.Should().Contain("(N'#/dash-waste', 2, N'#/group/01',").And.Contain("N'Hao hụt & NCC'");
            sql.Should().Contain("(N'#/crm-reconciliation', 2, N'#/group/02b',", "Đối soát suất ăn chuyển sang Kế toán");
            sql.Should().Contain("(N'#/knowledge', 2, N'#/group/12',");
        }

        [Fact]
        public void Rights_change_only_at_the_four_points_of_D212_g()
        {
            // ① Chuyến của tôi chỉ tài xế + quản lý giao vận (FIN-IT xem như mọi màn nghiệp vụ).
            foreach (string role in new[] { "CEO", "CEO-PMO", "COO" })
            {
                Bits(role, "#/log-my-trip").Should().Be("0000000", role);
            }
            Bits("OPS-DRV", "#/log-my-trip")[0].Should().Be('1');
            Bits("OPS-LOG", "#/log-my-trip")[0].Should().Be('1');
            // ② Kênh tin nhắn chỉ FIN-IT.
            Bits("CEO", "#/int-outbound").Should().Be("0000000");
            Bits("COO", "#/int-outbound").Should().Be("0000000");
            Bits("FIN-IT", "#/int-outbound")[0].Should().Be('1');
            // ③ KD thêm / sửa món – công thức vẫn chỉ Xem (Bếp trưởng lập, COO duyệt – D-181).
            foreach (string role in new[] { "SAL-SALES", "SAL-HEAD" })
            {
                Bits(role, "#/menu-dish")[..3].Should().Be("111", role);
                Bits(role, "#/menu-recipe")[2].Should().Be('0', role + " không sửa công thức");
            }
            Bits("OPS-KIT", "#/menu-recipe")[2].Should().Be('1');
            // ④ Xin nghỉ / đổi ca của chính mình là API tự phục vụ – ma trận hr-leave không mở cho mọi vai (không thấy đơn người khác).
            Bits("SEC", "#/hr-leave").Should().Be("0000000");
            Bits("OPS-WH", "#/hr-leave").Should().Be("0000000");
            // (h) Mã AMIS không còn là thẻ Danh mục – vẫn là tab của Chốt sổ tháng.
            AppDelicare.Model.Helper.MenuTabs.ParentOf["#/acc-amis-code"].Parent.Should().Be("#/acc-period");
            CatalogSummaryService.Items.Select(i => i.Screen).Should().NotContain("acc-amis-code");
        }

        [Fact]
        public async Task Any_employee_files_own_leave_from_home_but_not_for_someone_else()
        {
            Guid ou = Guid.NewGuid(), me = Guid.NewGuid(), other = Guid.NewGuid(), userId = Guid.NewGuid(), groupId = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.OrganizationUnit.Add(new OrganizationUnit { Id = ou, CompanyId = Guid.NewGuid(), Code = "M7-KHO", Name = "Kho M7", UnitType = "BRANCH" });
                db.Employee.Add(new Employee { Id = me, Code = "M7-WH", EmployeeCode = "M7-WH", FullName = "NV kho M7", OrganizationUnitId = ou, Status = "Active" });
                db.Employee.Add(new Employee { Id = other, Code = "M7-OTHER", EmployeeCode = "M7-OTHER", FullName = "NV khác M7", OrganizationUnitId = ou, Status = "Active" });
                // Tài khoản kho không có quyền màn Nghỉ & đổi ca (như OPS-WH / SEC trong ma trận chuẩn).
                db.User.Add(new User { Id = userId, UserName = "M7-WH", IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = groupId, Name = "M7-" + groupId.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = groupId });
                return Task.CompletedTask;
            });
            using var wh = _factory.CreateAuthorizedClient(userId);
            var created = (await wh.PostFormAsync("/api/LeaveRequest/Create", ("FromDate", Monday), ("ToDate", Monday), ("LeaveTypeCode", "ANNUAL"), ("Reason", "Việc gia đình"))).Ok();
            Guid id = created.GetProperty("request").GetProperty("id").GetGuid();
            (await _factory.QueryAsync(db => Task.FromResult(db.LeaveRequest.Single(l => l.Id == id).EmployeeId))).Should().Be(me, "đơn của chính nhân viên của tài khoản");
            (await wh.PostFormAsync("/api/LeaveRequest/Create", ("EmployeeId", other), ("FromDate", Monday), ("ToDate", Monday), ("LeaveTypeCode", "ANNUAL"), ("Reason", "Nộp hộ")))
                .Fail("lập đơn nghỉ");
            (await wh.GetResultAsync("/api/LeaveRequest/GetMine")).ListData.EnumerateArray().Should().ContainSingle(x => x.GetProperty("request").GetProperty("id").GetGuid() == id);
        }
    }
}

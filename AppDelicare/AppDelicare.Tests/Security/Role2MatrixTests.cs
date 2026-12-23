using System.Text.RegularExpressions;
using FluentAssertions;

namespace AppDelicare.Tests.Security
{
    /// <summary>
    /// ROLE-2 (D-202 – mockup vai-thuc-te bản 2, anh duyệt 18/12/2026): ma trận 20 vai thực tế đọc từ script sinh D79_permission_matrix.sql (nguồn Seeds.Menu5.cs) –
    /// các ô đại diện của bảng A / B mockup, Giao việc 10 nhóm (D-202 o), người duyệt (D-202 h), nhóm ngừng giữ ma trận nền (vai soi agent), Bảo vệ chỉ phần chung.
    /// Không cần DB.
    /// </summary>
    public class Role2MatrixTests
    {
        private static string RepoPath(params string[] parts)
        {
            string? dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "CLAUDE.md")))
            {
                dir = Path.GetDirectoryName(dir);
            }
            return Path.Combine([dir!, .. parts]);
        }

        private static readonly Lazy<Dictionary<(string Role, string Link), string>> Matrix = new(() =>
            Regex.Matches(File.ReadAllText(RepoPath("DB", "scripts", "D79_permission_matrix.sql")),
                    @"\(N'([A-Z-]+)', N'(#/[^']+)', ([01]), ([01]), ([01]), ([01]), ([01]), ([01]), ([01])\)")
                .ToDictionary(m => (m.Groups[1].Value, m.Groups[2].Value), m => string.Concat(Enumerable.Range(3, 7).Select(i => m.Groups[i].Value))));

        private static string Cell(string role, string screen) => Matrix.Value.TryGetValue((role, "#/" + screen), out var f) ? f : "0000000";

        private static IEnumerable<string> RolesWith(string screen, Func<string, bool> flags)
            => Matrix.Value.Where(kv => kv.Key.Link == "#/" + screen && flags(kv.Value)).Select(kv => kv.Key.Role).OrderBy(x => x);

        public static readonly string[] Role20 =
        [
            "CEO", "CEO-PMO", "COO", "FIN-HR-HEAD", "FIN-HR", "FIN-ACC-HEAD", "FIN-ACC", "SAL-HEAD", "SAL-SALES", "QA",
            "OPS-KIT-HEAD", "OPS-KIT", "OPS-SCM-HEAD", "OPS-WH", "OPS-LOG", "OPS-DRV", "SEC-HEAD", "SEC", "FIN-IT",
        ];

        [Fact]
        public void Matrix_has_the_19_generated_roles_plus_7_legacy_roles()
        {
            var roles = Matrix.Value.Keys.Select(k => k.Role).Distinct().ToList();
            roles.Should().Contain(Role20, "OPS-SUPPORT (khối SYSTEM) không nằm trong ma trận – quản trị cấp tay");
            roles.Should().Contain(["OPS-PLAN", "OPS-SCM", "OPS-KSTORE", "OPS-POS", "OPS-MNT", "SAL-CON", "SAL-CS"], "nhóm ngừng giữ ma trận nền – vai soi quyền đọc của agent");
            roles.Should().NotContain("OPS-SUPPORT");
            roles.Should().HaveCount(26);
        }

        [Fact]
        public void Sales_staff_takes_over_planning_purchasing_contracts_and_care_edit_dishes_but_packaging_norms_are_view_only()
        {
            foreach (string screen in new[] { "crm-order", "crm-contract", "log-complaint", "prod-plan", "menu-menu", "scm-purchase", "scm-supplier", "scm-po" })
            {
                Cell("SAL-SALES", screen)[0].Should().Be('1', $"NV kinh doanh xem {screen} (hợp SAL-CON / SAL-CS / OPS-PLAN / OPS-SCM)");
            }
            Cell("SAL-SALES", "crm-reconciliation")[2].Should().Be('1', "đối soát suất ăn sang NV kinh doanh (D-202 c)");
            Cell("SAL-SALES", "menu-dish").Should().Be("1110000", "MENU-7 (D-212 ③): KD thêm / sửa món, không sửa công thức (menu-recipe)");
            Cell("SAL-SALES", "log-packaging-norm").Should().StartWith("1000", "Định mức bao bì chỉ xem");
            Cell("SAL-SALES", "prod-line").Should().Be("0000000", "Dây chuyền & trạm bếp sang Bếp trưởng");
            Cell("SAL-SALES", "prod-kitchen-today")[0].Should().Be('1');
            foreach (var kv in Matrix.Value.Where(kv => kv.Key.Role == "SAL-SALES"))
            {
                var head = Cell("SAL-HEAD", kv.Key.Link[2..]);
                for (int i = 0; i < 7; i++)
                {
                    if (kv.Value[i] == '1')
                    {
                        head[i].Should().Be('1', $"TP kinh doanh có đủ quyền của NV kinh doanh ({kv.Key.Link})");
                    }
                }
            }
        }

        [Fact]
        public void Heads_are_additive_and_staff_lose_only_the_head_cells()
        {
            Cell("OPS-KIT-HEAD", "prod-line").Should().StartWith("111", "Bếp trưởng sửa Dây chuyền & trạm bếp");
            Cell("OPS-KIT-HEAD", "menu-dish").Should().StartWith("111");
            Cell("OPS-KIT-HEAD", "log-packaging-norm")[2].Should().Be('1');
            Cell("OPS-KIT", "prod-kitchen-today")[0].Should().Be('1');
            Cell("FIN-ACC-HEAD", "acc-period").Should().StartWith("111", "Kế toán trưởng khóa / mở kỳ");
            Cell("FIN-ACC", "acc-period").Should().Be("1000110", "NV kế toán chỉ xem Khóa kỳ (D-202 i)");
            Cell("OPS-SCM-HEAD", "scm-purchase").Should().StartWith("1000", "Quản lý kho: Kế hoạch & phiếu mua chỉ xem (D-202 e)");
            Cell("OPS-SCM-HEAD", "scm-supplier").Should().StartWith("1000");
            Cell("OPS-SCM-HEAD", "scm-stockcount")[0].Should().Be('1');
            Cell("OPS-WH", "scm-gr")[1].Should().Be('1');
            Cell("OPS-LOG", "crm-reconciliation").Should().StartWith("1000", "Quản lý giao vận: đối soát chỉ xem");
            Cell("OPS-LOG", "log-route")[2].Should().Be('1');
        }

        [Fact]
        public void Approvers_and_task_assigners_follow_D202_h_and_o()
        {
            static bool Approve(string f) => f[0] == '1' && f[2] == '1';
            RolesWith("wf-inbox?type=hr-leave", Approve).Should().Equal("COO", "FIN-HR-HEAD");
            RolesWith("wf-inbox?type=menu-recipe-l1", Approve).Should().Equal("OPS-KIT-HEAD");
            RolesWith("wf-inbox?type=scm-stockcount-l2", Approve).Should().Equal("FIN-ACC-HEAD");
            RolesWith("wf-inbox?type=log-load-short", Approve).Should().Equal("COO", "OPS-LOG", "OPS-SCM-HEAD");
            RolesWith("wf-inbox?type=kb-sop", Approve).Should().NotContain(["FIN-ACC", "FIN-HR", "OPS-KIT", "OPS-WH"]);
            RolesWith("wf-task", f => f[1] == '1').Should().BeEquivalentTo(
                ["CEO", "CEO-PMO", "COO", "FIN-HR-HEAD", "FIN-ACC-HEAD", "SAL-HEAD", "OPS-KIT-HEAD", "OPS-SCM-HEAD", "OPS-LOG", "SEC-HEAD"],
                "Giao việc: Ban GĐ + 7 trưởng (D-202 o)");
            foreach (string role in Role20)
            {
                Cell(role, "home")[0].Should().Be('1', $"{role} có Trang chủ");
            }
        }

        [Fact]
        public void Security_guards_and_drivers_get_only_the_common_screens()
        {
            string[] common = ["home", "hr-my", "wf-task", "knowledge", "user-guide"];
            foreach (string role in new[] { "SEC", "SEC-HEAD" })
            {
                Matrix.Value.Where(kv => kv.Key.Role == role).Select(kv => kv.Key.Link[2..])
                    .Where(l => !common.Contains(l) && !l.StartsWith("knowledge?folder=", StringComparison.Ordinal))
                    .Should().BeEmpty($"{role}: chỉ Trang chủ (công, nghỉ, việc được giao) + Kho tri thức");
            }
            Cell("OPS-DRV", "log-my-trip")[2].Should().Be('1');
            Cell("OPS-DRV", "crm-reconciliation").Should().Be("0000000");
        }

        [Fact]
        public void Legacy_roles_keep_their_base_matrix_for_agent_mirrors()
        {
            Cell("OPS-PLAN", "prod-line").Should().StartWith("111", "ma trận nền của Kế hoạch cũ giữ nguyên – AGENT_PLAN soi nhóm này");
            Cell("OPS-POS", "crm-reconciliation")[2].Should().Be('1');
            Cell("OPS-SCM", "scm-purchase")[2].Should().Be('1');
            string agents = File.ReadAllText(RepoPath("tools", "AppDelicare.CodeGen", "Seeds.Agents.cs"));
            agents.Should().Contain("MirrorMatrix", "quyền đọc của 13 agent tính theo ma trận nền (ROLE-2 ⑫ – không đổi)");
        }

        [Fact]
        public void Appsettings_and_position_defaults_use_group_codes_of_the_20_roles()
        {
            string json = File.ReadAllText(RepoPath("AppDelicare", "AppDelicare.WebApi", "appsettings.json"));
            foreach (string legacy in new[] { "\"OPS-PLAN", "\"OPS-SCM\"", "\"OPS-KSTORE", "\"OPS-POS", "\"OPS-MNT", "\"SAL-CON", "\"SAL-CS", "Trưởng mua hàng & kho", "Điều phối giao hàng\"" })
            {
                json.Should().NotContain(legacy, "ROLE-2: cấu hình người nhận / chức danh dùng mã nhóm 20 vai");
            }
            json.Should().Contain("\"CV-KE-TOAN-TRUONG\": \"FIN-ACC,FIN-ACC-HEAD\"");
        }
    }
}

using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// FIX-1.4 (D-92) + D-93: menu dự phòng của FE (<c>app-delicare-client/.../data/catalog.js</c> – <c>menuOrder</c>, <c>menuGroups</c>, <c>grp</c>)
    /// phải khớp bố cục menu của DB (<c>DB/scripts/D79_menu_regroup.sql</c>) – cả hai sinh từ cùng nguồn <c>Seeds.Menu5Groups</c> (CodeGen --layers security).
    /// Lệch (sửa tay một bên, quên chạy CodeGen) → test đỏ.
    /// </summary>
    public class CatalogMenuTests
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

        private sealed record Row(string Link, int Level, string Parent, int Order, string Name, string? Active);

        /// <summary>Bố cục sidebar suy từ script DB: nhóm cấp 1 theo thứ tự (bỏ nhóm Phê duyệt – D-93 c), mục cấp 2 đang bật (bỏ quyền vào bot, Hộp phê duyệt cũ), Phê duyệt dưới Bảng điều hành.</summary>
        private static List<(string Name, List<string> Items)> ExpectedFromScript()
        {
            string sql = File.ReadAllText(RepoPath("DB", "scripts", "D79_menu_regroup.sql"));
            var rx = new Regex(@"^\s*\(N'(?<link>[^']+)',\s*(?<lvl>\d),\s*(?:N'[^']*'|NULL),\s*-?\d+,\s*-?\d+,\s*N'(?:[^']|'')*',\s*(?:N'(?<parent>[^']*)'|NULL),\s*(?<ord>-?\d+),\s*N'(?<name>(?:[^']|'')*)',\s*N'[^']*',\s*(?<act>NULL|\d)\)", RegexOptions.Multiline);
            var rows = rx.Matches(sql).Select(m => new Row(m.Groups["link"].Value, int.Parse(m.Groups["lvl"].Value), m.Groups["parent"].Value,
                int.Parse(m.Groups["ord"].Value), m.Groups["name"].Value.Replace("''", "'"), m.Groups["act"].Value == "NULL" ? null : m.Groups["act"].Value)).ToList();
            rows.Should().NotBeEmpty("script D79_menu_regroup.sql phải có bảng @P");
            // MENU-7 (D-212 a, b): "Phê duyệt" = một mục đơn đầu thanh bên; nhóm Trang chủ (#/group/00) không lên thanh bên.
            var result = new List<(string, List<string>)> { ("Phê duyệt", ["wf-inbox"]) };
            foreach (var g in rows.Where(r => r.Level == 1 && r.Link != "#/group/approve" && r.Link != "#/group/00").OrderBy(r => r.Order))
            {
                var items = rows.Where(r => r.Level == 2 && r.Parent == g.Link && r.Active != "0").OrderBy(r => r.Order)
                    .Select(r => r.Link[2..]).Where(i => i != "wf-inbox" && !i.StartsWith("bot-", StringComparison.Ordinal) && !i.StartsWith("knowledge?", StringComparison.Ordinal)).ToList(); // AI-6: mục quyền thư mục kho không lên sidebar
                result.Add((g.Name, items));
            }
            return result;
        }

        private static JsonElement Catalog()
        {
            string js = File.ReadAllText(RepoPath("app-delicare-client", "src", "assets", "delicare", "js", "data", "catalog.js"));
            int s = js.IndexOf("window.DC_CATALOG=", StringComparison.Ordinal) + "window.DC_CATALOG=".Length;
            int e = js.LastIndexOf('}');
            return JsonDocument.Parse(js[s..(e + 1)]).RootElement.Clone();
        }

        [Fact]
        public void Fallback_menu_groups_match_db_menu_script()
        {
            var expected = ExpectedFromScript();
            var cat = Catalog();
            var order = cat.GetProperty("menuOrder").EnumerateArray().Select(x => x.GetString()!).ToList();
            order.Should().Equal(expected.Select(g => g.Name), "menuOrder của catalog.js = thứ tự nhóm MENU-5 (D-79 e, D-93)");
            var groups = cat.GetProperty("menuGroups").EnumerateArray().Select(g => (Name: g.GetProperty("name").GetString()!,
                Items: g.GetProperty("items").EnumerateArray().Select(i => i.GetString()!).ToList())).ToList();
            groups.Select(g => g.Name).Should().Equal(expected.Select(g => g.Name));
            foreach (var (name, items) in expected)
            {
                groups.Single(g => g.Name == name).Items.Should().Equal(items, $"mục của nhóm \"{name}\"");
            }
        }

        /// <summary>HDSD-1 (anh 2026-11-29) → MENU-7 (D-212 b, c): Kho tri thức ("Tài liệu & Tri thức") nằm trong nhóm "Danh mục & tài liệu" ngay sau Danh mục;
        /// "Hướng dẫn sử dụng" (user-guide) vẫn là màn riêng (nút ? mọi màn), mọi nhóm nội bộ được Xem.</summary>
        [Fact]
        public void Knowledge_group_is_renamed_and_user_guide_is_its_own_screen()
        {
            var cat = Catalog();
            var order = cat.GetProperty("menuOrder").EnumerateArray().Select(x => x.GetString()!).ToList();
            order.Should().Contain("Danh mục & tài liệu").And.NotContain("Tri thức").And.NotContain("Danh mục hệ thống");
            var items = cat.GetProperty("menuGroups").EnumerateArray().Single(g => g.GetProperty("name").GetString() == "Danh mục & tài liệu")
                .GetProperty("items").EnumerateArray().Select(i => i.GetString()!).ToList();
            items.Should().StartWith(["sys-catalog", "knowledge"], "D-212 b: Danh mục · Tài liệu & Tri thức");
            items.Should().Contain("user-guide");
            cat.GetProperty("menuGroups").EnumerateArray().Single(g => g.GetProperty("name").GetString() == "Tài liệu & Tri thức")
                .GetProperty("items").GetArrayLength().Should().Be(0, "nhóm cũ gộp vào Danh mục & tài liệu – dòng nhóm giữ, tắt");
            string seed = File.ReadAllText(RepoPath("DB", "seed", "UserRole_seed.sql"));
            foreach (string role in AppDelicareCodeGenRoles)
            {
                seed.Should().Contain($"(N'{role}', N'#/user-guide', 1,", $"nhóm {role} xem được Hướng dẫn sử dụng");
            }
        }

        private static readonly string[] AppDelicareCodeGenRoles = ["CEO", "CEO-PMO", "COO", "OPS-PLAN", "OPS-SCM", "OPS-WH", "OPS-SCM-HEAD", "OPS-KIT", "OPS-LOG", "OPS-POS", "OPS-MNT", "SAL-SALES", "SAL-CON", "SAL-HEAD", "SAL-CS", "FIN-ACC", "FIN-HR", "FIN-IT", "QA"];

        [Fact]
        public void Catalog_has_no_legacy_groups_and_approval_is_first_group()
        {
            var cat = Catalog();
            var order = cat.GetProperty("menuOrder").EnumerateArray().Select(x => x.GetString()!).ToList();
            order.Should().NotContain(["Mua hàng & Kho", "Sản xuất & Giá thành", "Tích hợp & Chỉ số", "Database Architecture"]);
            order.Should().NotContain(["Trang chủ", "Điều hành", "Kinh doanh", "Thực đơn & Món ăn", "Quản lý Kho", "Giao hàng"]); // MENU-7 (D-212 a, c)
            order.Should().StartWith(["Phê duyệt", "Ban điều hành", "Khách hàng & NCC"]); // MENU-7 (D-212 b): Phê duyệt mục 1
            order.Should().ContainInOrder("Khách hàng & NCC", "Kế hoạch kinh doanh", "Kho", "Sản xuất", "Chất lượng & ATTP", "Giao vận", "Kế toán", "Nhân sự", "Danh mục & tài liệu", "Quản trị hệ thống");
            var groupItems = (string name) => cat.GetProperty("menuGroups").EnumerateArray().Single(g => g.GetProperty("name").GetString() == name)
                .GetProperty("items").EnumerateArray().Select(i => i.GetString()!).ToList();
            groupItems("Kế hoạch kinh doanh").Should().StartWith(["menu-dish", "menu-set", "menu-menu", "crm-order-week", "crm-order", "scm-purchase"], "D-212 b: đúng trình tự làm của NV kinh doanh");
            // MH-1.9 (D-217 c): Đơn mua hàng là tab của Mua hàng (TabItems) – dòng menu GIỮ (IsActive = 1) để nhóm chỉ xem đơn mua (Kho, Kế toán) không mất quyền;
            // thanh bên ẩn mục này với người đã có Mua hàng (app.js lọc theo hasBuy).
            groupItems("Kế hoạch kinh doanh").Should().Contain("scm-po", "MH-1.9: giữ dòng quyền Đơn mua hàng (TabItems)");
            File.ReadAllText(RepoPath("app-delicare-client", "src", "assets", "delicare", "js", "core", "app.js")).Should().Contain("i.link === 'scm-po' && hasBuy", "MH-1.9: thanh bên ẩn Đơn mua hàng khi người dùng có Mua hàng");
            groupItems("Khách hàng & NCC").Should().StartWith(["crm-customer", "crm-contract", "log-complaint", "scm-supplier", "scm-ingredient"]);
            groupItems("Kế toán").Should().StartWith(["crm-reconciliation", "crm-billing", "acc-voucher", "acc-period"]);
            groupItems("Sản xuất").Should().StartWith(["prod-plan", "prod-kitchen-today", "log-packing-order", "prod-book"]);
            var exec = cat.GetProperty("menuGroups").EnumerateArray().Single(g => g.GetProperty("name").GetString() == "Ban điều hành")
                .GetProperty("items").EnumerateArray().Select(i => i.GetString()).ToList();
            exec.Should().Equal(["dash-exec", "dash-waste", "kpi-daily", "cost-meal", "dash-pl", "ai-ban-tin-sang", "ai-ban-tin-chieu", "ai-ban-tin-kho", "ai-ban-tin-bep", "ai-ban-tin-kd"],
                "AI-28.9b (D-215 a): Trung tâm Agent rời Ban điều hành (còn Bảng điều hành, hao hụt, tab chỉ số, mục nhận bản tin)");
            groupItems("Quản trị hệ thống").Should().ContainInOrder(["adm-objectmenu", "ai-agents", "sys-import"], "D-215 a: Vận hành trợ lý sau Cấu hình menu");
            groupItems("Quản trị hệ thống").Should().Contain(["ai-agent-log", "ai-flow", "ai-tasks", "ai-schedule", "ai-cost", "ai-bao-cao-ngay"]);

            // grp của từng màn trong catalog.funcs đúng nhóm mới (breadcrumb / tìm kiếm chức năng dùng grp).
            var groupOf = cat.GetProperty("menuGroups").EnumerateArray()
                .SelectMany(g => g.GetProperty("items").EnumerateArray().Select(i => (Id: i.GetString()!, Grp: g.GetProperty("name").GetString()!)))
                .ToDictionary(x => x.Id, x => x.Grp);
            foreach (var f in cat.GetProperty("funcs").EnumerateArray())
            {
                string id = f.GetProperty("id").GetString()!;
                if (groupOf.TryGetValue(id, out string? grp))
                {
                    f.GetProperty("grp").GetString().Should().Be(grp, $"màn {id}");
                }
            }
        }
    }
}

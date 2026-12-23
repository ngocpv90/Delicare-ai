using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Common
{
    /// <summary>
    /// MENU-TAB (anh 2026-11-28): ai-agent-log / ai-flow / ai-tasks / ai-schedule / ai-cost là TAB của Trung tâm Agent (và kpi-daily / cost-meal / dash-pl là tab của Bảng điều hành),
    /// không phải menu – vẫn giữ dòng quyền riêng, nhưng không tính vào số màn của nhóm; tìm kiếm toàn cục hiện "Trung tâm Agent › …".
    /// </summary>
    public class MenuTabsTests : IClassFixture<InMemoryApiFactory>
    {
        private readonly InMemoryApiFactory _factory;

        public MenuTabsTests(InMemoryApiFactory factory) => _factory = factory;

        [Fact]
        public void Supplier_price_menu_is_a_tab_of_supplier_screen()
        {
            // PM-2 (D-183 e): Bảng giá NCC không còn là màn – mục quyền giữ (IsActive = 1), là tab của Nhà cung cấp.
            AppDelicare.Model.Helper.MenuTabs.IsTab("#/scm-supplier-material").Should().BeTrue();
            AppDelicare.Model.Helper.MenuTabs.IsTab("#/scm-supplier-material?tab=month").Should().BeTrue();
            AppDelicare.Model.Helper.MenuTabs.ParentOf["#/scm-supplier-material"].Parent.Should().Be("#/scm-supplier");
            AppDelicare.Model.Helper.MenuTabs.IsTab("#/scm-supplier").Should().BeFalse();
        }

        [Fact]
        public void Purchase_order_menu_is_a_tab_of_mua_hang()
        {
            // MH-1.6 (D-217 c): bỏ mục Đơn mua hàng – đơn mua xem ở Mua hàng; dòng quyền scm-po giữ (vai chỉ có Xem đơn mua vào Mua hàng chế độ chỉ xem), không tính là màn.
            AppDelicare.Model.Helper.MenuTabs.IsTab("#/scm-po").Should().BeTrue();
            AppDelicare.Model.Helper.MenuTabs.ParentOf["#/scm-po"].Parent.Should().Be("#/scm-purchase");
            AppDelicare.Model.Helper.MenuTabs.IsTab("#/scm-po-detail").Should().BeFalse();
            AppDelicare.Model.Helper.MenuTabs.IsTab("#/scm-purchase").Should().BeFalse();
        }

        [Fact]
        public void Menu6_merged_codes_are_tabs_of_their_host_screen()
        {
            // MENU-6 (D-201 c, d, f): mã rời menu giữ dòng quyền (IsActive = 1) – là tab của màn chủ (đếm màn + tìm kiếm "Màn chủ › Tab").
            foreach (var (link, host) in new[] { ("#/acc-amis-recon", "#/acc-period"), ("#/adm-access-log", "#/adm-audit"), ("#/int-log", "#/adm-audit"), ("#/kpi-refresh", "#/adm-audit"),
                ("#/int-inbound", "#/int-outbound"), ("#/int-channel", "#/int-outbound"), ("#/int-bot", "#/int-outbound"), ("#/int-identity", "#/int-outbound") })
            {
                AppDelicare.Model.Helper.MenuTabs.IsTab(link).Should().BeTrue(link);
                AppDelicare.Model.Helper.MenuTabs.ParentOf[link].Parent.Should().Be(host, link);
            }
            foreach (string host in new[] { "#/acc-period", "#/adm-audit", "#/int-outbound", "#/sys-catalog" }) AppDelicare.Model.Helper.MenuTabs.IsTab(host).Should().BeFalse(host);
        }

        [Fact]
        public void Kho_work_screens_are_tabs_of_viec_kho_hom_nay()
        {
            // KHO-5.5 (D-188 b): Kho bảo quản hôm nay · Sơ chế hôm nay · Tổng quan kho = mục quyền (tab / nút) của Việc kho hôm nay – không lên menu, giữ quyền.
            foreach (string link in new[] { "#/scm-kstore", "#/scm-prep", "#/scm-wh-status" })
            {
                AppDelicare.Model.Helper.MenuTabs.IsTab(link).Should().BeTrue(link);
                AppDelicare.Model.Helper.MenuTabs.ParentOf[link].Parent.Should().Be("#/scm-today");
            }
            AppDelicare.Model.Helper.MenuTabs.IsTab("#/scm-today").Should().BeFalse();
            AppDelicare.Model.Helper.MenuTabs.IsTab("#/scm-inv-balance").Should().BeFalse();
        }

        [Fact]
        public async Task Agent_tabs_keep_their_permission_rows_but_are_not_counted_as_screens_and_search_shows_parent()
        {
            Guid group = Guid.NewGuid(), root = Guid.NewGuid();
            await _factory.SeedAsync(async db =>
            {
                db.UserGroup.Add(new UserGroup { Id = group, Name = "Tab test", Code = "TABTEST" });
                db.ObjectMenu.Add(new ObjectMenu { Id = root, Name = "Điều hành (tab test)", MetaLink = "#/group/tabtest", LevelShow = 1, OrderShow = 1, IsActive = true });
                foreach (var (link, name) in new[] { ("#/ai-agents", "Vận hành trợ lý"), ("#/ai-cost", "Chi phí & hạn mức"), ("#/ai-agent-log", "Nhật ký trợ lý"), ("#/kb-tabtest", "Màn thường") })
                {
                    var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == link);
                    if (m == null)
                    {
                        m = new ObjectMenu { Id = Guid.NewGuid(), Name = name, MetaLink = link, ParentId = root, LevelShow = 2, OrderShow = 1, IsActive = true };
                        db.ObjectMenu.Add(m);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = m.Id, AllowAccess = true });
                }
            });
            using var c = _factory.CreateAuthorizedClient();
            var pv = JsonDocument.Parse(await c.GetStringAsync($"/api/UserRole/GetPreview?userGroupId={group}")).RootElement.GetProperty("data");
            pv.GetProperty("screenCount").GetInt32().Should().Be(2, "Vận hành trợ lý + Màn thường; 2 tab không tính là màn");
            static IEnumerable<JsonElement> All(JsonElement n) => new[] { n }.Concat(n.TryGetProperty("children", out var ch) && ch.ValueKind == JsonValueKind.Array ? ch.EnumerateArray().SelectMany(All) : []);
            var links = pv.GetProperty("listMenu").EnumerateArray().SelectMany(All).Select(x => x.GetProperty("metaLink").GetString()).ToList();
            links.Should().Contain(["#/ai-cost", "#/ai-agent-log"], "dòng quyền của tab vẫn còn (tab chi phí chỉ CEO / COO / FIN-IT)");

            var s = JsonDocument.Parse(await c.GetStringAsync("/api/Common/GlobalSearch?q=" + Uri.EscapeDataString("Chi phí & hạn mức"))).RootElement.GetProperty("data");
            s.GetProperty("screens").EnumerateArray().Select(x => x.GetProperty("title").GetString()).Should().Contain("Vận hành trợ lý › Chi phí & hạn mức") /* AI-28.9b (D-215 a, g) */;
        }
    }
}

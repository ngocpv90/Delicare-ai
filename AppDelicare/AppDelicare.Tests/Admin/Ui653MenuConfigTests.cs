using System.Net;
using System.Text;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Admin
{
    /// <summary>
    /// UI-6.53 (D-144): màn Cấu hình menu dạng cây – ObjectMenu/SaveBatch (lưu một lần, một giao dịch, chặn sai cấp, quyền Sửa),
    /// GetTree trả nhóm quyền đang xem, GetHistory đọc AuditChange (trường cũ → mới).
    /// </summary>
    public class Ui653MenuConfigTests : IClassFixture<InMemoryApiFactory>
    {
        private readonly InMemoryApiFactory _factory;

        public Ui653MenuConfigTests(InMemoryApiFactory factory) => _factory = factory;

        private sealed record Seeded(Guid G1, Guid G2, Guid A, Guid B, Guid C, Guid Viewer);

        private async Task<Seeded> SeedAsync(string tag)
        {
            Guid g1 = Guid.NewGuid(), g2 = Guid.NewGuid(), a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid(), grp = Guid.NewGuid(), viewer = Guid.NewGuid();
            await _factory.SeedAsync(async db =>
            {
                db.ObjectMenu.AddRange(
                    new ObjectMenu { Id = g1, Name = "Nhóm 1 " + tag, MetaLink = $"#/group/{tag}1", LevelShow = 1, OrderShow = 1, IsActive = true },
                    new ObjectMenu { Id = g2, Name = "Nhóm 2 " + tag, MetaLink = $"#/group/{tag}2", LevelShow = 1, OrderShow = 2, IsActive = true },
                    new ObjectMenu { Id = a, Name = "Màn A " + tag, MetaLink = $"#/{tag}-a", ParentId = g1, LevelShow = 2, OrderShow = 1, IsActive = true },
                    new ObjectMenu { Id = b, Name = "Màn B " + tag, MetaLink = $"#/{tag}-b", ParentId = g1, LevelShow = 2, OrderShow = 2, IsActive = true },
                    new ObjectMenu { Id = c, Name = "Màn C " + tag, MetaLink = $"#/{tag}-c", ParentId = g2, LevelShow = 2, OrderShow = 1, IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = grp, Name = "Xem menu " + tag });
                db.User.Add(new User { Id = viewer, UserName = "ui653-" + tag, IsActive = true });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = viewer, UserGroupId = grp });
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = grp, ObjectMenuId = a, AllowAccess = true });
                // Quyền Xem màn Cấu hình menu (không Sửa).
                var cfg = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/adm-objectmenu") ?? db.ObjectMenu.Local.FirstOrDefault(m => m.MetaLink == "#/adm-objectmenu");
                if (cfg == null)
                {
                    cfg = new ObjectMenu { Id = Guid.NewGuid(), Name = "Cấu hình menu", MetaLink = "#/adm-objectmenu", LevelShow = 2, OrderShow = 99, IsActive = true };
                    db.ObjectMenu.Add(cfg);
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = grp, ObjectMenuId = cfg.Id, AllowAccess = true });
            });
            return new Seeded(g1, g2, a, b, c, viewer);
        }

        private static object Item(Guid id, Guid? parentId, int order, string name, bool active = true, string? icon = null, string? shortName = null)
            => new { id, parentId, orderShow = order, name, shortName, iconName = icon, isActive = active };

        private static StringContent Json(params object[] items) => new(JsonSerializer.Serialize(items), Encoding.UTF8, "application/json");

        private Task<ObjectMenu> MenuAsync(Guid id) => _factory.QueryAsync(db => db.ObjectMenu.AsNoTracking().SingleAsync(m => m.Id == id));

        [Fact]
        public async Task Save_batch_moves_reorders_renames_toggles_in_one_call_and_writes_audit()
        {
            var s = await SeedAsync("sb");
            using var c = _factory.CreateAuthorizedClient();
            var before = DateTime.Now.AddSeconds(-1);

            // Chuyển B sang nhóm 2 (đầu nhóm), đổi thứ tự C xuống 2, đổi tên + tắt A, biểu tượng nhóm 1. Gửi cả G2 không đổi → không tính.
            var r = await c.PutAsync("/api/ObjectMenu/SaveBatch", Json(
                Item(s.B, s.G2, 1, "Màn B sb"),
                Item(s.C, s.G2, 2, "Màn C sb"),
                Item(s.A, s.G1, 1, "  Màn A mới  ", active: false, shortName: "A"),
                Item(s.G1, null, 1, "Nhóm 1 sb", icon: "warehouse"),
                Item(s.G2, null, 2, "Nhóm 2 sb")));
            (await LegacyResult.ReadAsync(r)).Ok().GetInt32().Should().Be(4);

            var b = await MenuAsync(s.B);
            b.ParentId.Should().Be(s.G2);
            b.OrderShow.Should().Be(1);
            b.LevelShow.Should().Be(2);
            (await MenuAsync(s.C)).OrderShow.Should().Be(2);
            var a = await MenuAsync(s.A);
            a.Name.Should().Be("Màn A mới", "tên được cắt khoảng trắng");
            a.ShortName.Should().Be("A");
            a.IsActive.Should().BeFalse();
            (await MenuAsync(s.G1)).IconName.Should().Be("warehouse");

            var audits = await _factory.QueryAsync(db => db.AuditChange.AsNoTracking()
                .Where(x => x.EntityName == "ObjectMenu" && x.CreatedDate >= before && (x.IdChange == s.A || x.IdChange == s.B || x.IdChange == s.C || x.IdChange == s.G1 || x.IdChange == s.G2)).ToListAsync());
            audits.Select(x => x.IdChange).Should().BeEquivalentTo(new Guid?[] { s.A, s.B, s.C, s.G1 }, "mỗi mục đổi 1 dòng nhật ký, mục không đổi không ghi");

            // Lịch sử: tên A cũ → mới, B chuyển nhóm hiện tên nhóm (không phải mã).
            var hist = (await c.GetResultAsync($"/api/ObjectMenu/GetHistory?fromDate={DateTime.Now:yyyy-MM-dd}&toDate={DateTime.Now:yyyy-MM-dd}")).Ok();
            var rows = hist.EnumerateArray().ToList();
            var ha = rows.First(x => x.GetProperty("menuId").GetGuid() == s.A);
            var name = ha.GetProperty("changes").EnumerateArray().Single(x => x.GetProperty("field").GetString() == "Name");
            name.GetProperty("old").GetString().Should().Be("Màn A sb");
            name.GetProperty("new").GetString().Should().Be("Màn A mới");
            ha.GetProperty("changes").EnumerateArray().Should().NotContain(x => x.GetProperty("field").GetString() == "ModifiedDate", "bỏ trường kỹ thuật");
            var hb = rows.First(x => x.GetProperty("menuId").GetGuid() == s.B).GetProperty("changes").EnumerateArray().Single(x => x.GetProperty("field").GetString() == "ParentId");
            hb.GetProperty("old").GetString().Should().Be("Nhóm 1 sb");
            hb.GetProperty("new").GetString().Should().Be("Nhóm 2 sb");
        }

        [Fact]
        public async Task Save_batch_rejects_whole_call_when_one_item_is_invalid()
        {
            var s = await SeedAsync("bad");
            using var c = _factory.CreateAuthorizedClient();

            // Mục hợp lệ (đổi tên B) + nhóm 2 đặt vào nhóm 1 → từ chối cả lần, B giữ tên cũ.
            var r = await c.PutAsync("/api/ObjectMenu/SaveBatch", Json(Item(s.B, s.G1, 2, "Tên mới B"), Item(s.G2, s.G1, 3, "Nhóm 2 bad")));
            (await LegacyResult.ReadAsync(r)).Fail("nhóm menu cấp 1");
            (await MenuAsync(s.B)).Name.Should().Be("Màn B bad");
            (await MenuAsync(s.G2)).ParentId.Should().BeNull();

            (await LegacyResult.ReadAsync(await c.PutAsync("/api/ObjectMenu/SaveBatch", Json(Item(s.A, s.B, 1, "A"))))).Fail("2 cấp");
            (await LegacyResult.ReadAsync(await c.PutAsync("/api/ObjectMenu/SaveBatch", Json(Item(s.A, s.G1, 1, "  "))))).Fail("Tên hiển thị");
            (await LegacyResult.ReadAsync(await c.PutAsync("/api/ObjectMenu/SaveBatch", Json(Item(s.A, s.G1, 1, "A", icon: "fas fa-home"))))).Fail("Biểu tượng");
            (await LegacyResult.ReadAsync(await c.PutAsync("/api/ObjectMenu/SaveBatch", Json(Item(s.A, Guid.NewGuid(), 1, "A"))))).Fail("Menu không tồn tại");
            (await LegacyResult.ReadAsync(await c.PutAsync("/api/ObjectMenu/SaveBatch", Json(Item(s.A, s.G1, 1, "A"), Item(s.A, s.G1, 2, "A"))))).Fail("2 lần");
            (await LegacyResult.ReadAsync(await c.PutAsync("/api/ObjectMenu/SaveBatch", Json()))).Fail("Không có thay đổi");
            (await MenuAsync(s.A)).Name.Should().Be("Màn A bad");
        }

        [Fact]
        public async Task Viewer_without_edit_can_read_tree_and_history_but_cannot_save()
        {
            var s = await SeedAsync("ro");
            using var viewer = _factory.CreateAuthorizedClient(s.Viewer);

            var tree = (await viewer.GetResultAsync("/api/ObjectMenu/GetTree?includeInactive=true")).Ok();
            var g1 = tree.EnumerateArray().Single(n => n.GetProperty("id").GetGuid() == s.G1);
            var a = g1.GetProperty("children").EnumerateArray().Single(n => n.GetProperty("id").GetGuid() == s.A);
            a.GetProperty("viewGroups").EnumerateArray().Select(x => x.GetProperty("name").GetString()).Should().Contain("Xem menu ro");
            g1.GetProperty("viewGroups").EnumerateArray().Select(x => x.GetProperty("name").GetString()).Should().Contain("Xem menu ro", "nhóm menu = hợp nhóm quyền của các mục");
            g1.GetProperty("children").EnumerateArray().Single(n => n.GetProperty("id").GetGuid() == s.B).GetProperty("viewGroups").GetArrayLength().Should().Be(0);

            (await viewer.GetAsync("/api/ObjectMenu/GetHistory")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await viewer.PutAsync("/api/ObjectMenu/SaveBatch", Json(Item(s.A, s.G1, 1, "Không được")))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await MenuAsync(s.A)).Name.Should().Be("Màn A ro");
        }

        [Fact]
        public void History_parser_reads_app_and_script_formats_and_skips_technical_fields()
        {
            string app = "- Actor: user:x | CorrelationId: y <br />\r\n- Name: From 'Kho' to 'Kho hàng' <br />\r\n- ModifiedDate: From '' to '29/11/2026' <br />\r\n- IsActive: From 'True' to 'False' <br />\r\n";
            ObjectMenuService.Parse(app, "Modified").Select(x => (x.Field, x.Old, x.New)).Should().Equal(("Name", "Kho", "Kho hàng"), ("IsActive", "True", "False"));
            string script = "- OrderShow: '3' → '5' <br />\r\n- ParentId: '' → 'abc' <br />\r\n";
            ObjectMenuService.Parse(script, "Modified").Select(x => (x.Field, x.Old, x.New)).Should().Equal(("OrderShow", "3", "5"), ("ParentId", null, "abc"));
            ObjectMenuService.Parse("- Name: 'Mới' <br />\r\n- Id: 'x' <br />", "Added").Select(x => (x.Field, x.Old, x.New)).Should().Equal(("Name", null, "Mới"));
        }
    }
}

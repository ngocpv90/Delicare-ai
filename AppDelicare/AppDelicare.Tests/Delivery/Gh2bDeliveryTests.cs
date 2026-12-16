using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Delivery
{
    /// <summary>
    /// GH-2b (D-198, chốt theo ủy quyền 16/12/2026): số đếm tab Sổ giao hàng một lần gọi; khay / hộp mỗi suất theo loại;
    /// dòng Việc của tôi PKG_NORM khi loại suất có giao hôm nay / mai chưa có định mức bao bì đã duyệt (KIT3-E18-1).
    /// </summary>
    public class Gh2bDeliveryTests
    {
        private static readonly DateTime Today = new(2035, 2, 6);

        private static List<JsonElement> Tasks(JsonElement board) => board.GetProperty("listTask").EnumerateArray().ToList();

        [Fact]
        public async Task Book_counts_match_route_pod_and_packing_rows_of_the_week()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            Guid shift = Guid.NewGuid(), d1 = Guid.NewGuid(), d2 = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Shift.Add(new Shift { Id = shift, Code = "TRUA_GH2B", Name = "Trưa", Status = "Active" });
                foreach (var (no, day, st, dId) in new[] { ("CX-B-1", Today, DeliveryRouteStatus.Completed, d1), ("CX-B-2", Today.AddDays(-2), DeliveryRouteStatus.Planned, d2), ("CX-B-3", Today, "Cancelled", Guid.NewGuid()), ("CX-B-4", Today.AddDays(-9), DeliveryRouteStatus.Completed, Guid.NewGuid()) })
                {
                    Guid r = Guid.NewGuid();
                    db.DeliveryRoute.Add(new DeliveryRoute { Id = r, RouteNo = no, DeliveryDate = day, Status = st });
                    db.DeliveryOrder.Add(new DeliveryOrder { Id = dId, OrderId = Guid.NewGuid(), CustomerId = Guid.NewGuid(), DeliveryNumber = "GH-" + no, DeliveryDate = day, ShiftId = shift, DeliveryRouteId = r, Status = DeliveryOrderStatus.Planned });
                }
                db.ProofOfDelivery.Add(new ProofOfDelivery { Id = Guid.NewGuid(), DeliveryOrderId = d1, DeliveredQty = 10, AcceptedQty = 10, ConfirmedAt = Today.AddHours(8) });
                for (int i = 0; i < 3; i++)
                {
                    db.PackingOrder.Add(new PackingOrder { Id = Guid.NewGuid(), PackingOrderNumber = "DG-B" + i, ProductionBatchId = Guid.NewGuid(), PlannedQty = 5, PackingDate = Today.AddDays(-i).AddHours(7), Status = "Planned" });
                }
                db.PackingOrder.Add(new PackingOrder { Id = Guid.NewGuid(), PackingOrderNumber = "DG-OLD", ProductionBatchId = Guid.NewGuid(), PlannedQty = 5, PackingDate = Today.AddDays(-20), Status = "Packed" });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            var n = (await c.GetResultAsync($"/api/DeliveryRoute/GetBookCounts?from={Today.AddDays(-6):yyyy-MM-dd}&to={Today:yyyy-MM-dd}")).Ok();
            n.GetProperty("routes").GetInt32().Should().Be(2, "chuyến Hủy và ngoài tuần không tính");
            n.GetProperty("pods").GetInt32().Should().Be(1);
            n.GetProperty("packs").GetInt32().Should().Be(3);
            var book = (await c.GetResultAsync($"/api/DeliveryRoute/GetBook?from={Today.AddDays(-6):yyyy-MM-dd}&to={Today:yyyy-MM-dd}")).Ok();
            book.GetProperty("listRoute").GetArrayLength().Should().Be(n.GetProperty("routes").GetInt32(), "số trên tab = số dòng tab Chuyến");
        }

        [Fact]
        public void Units_per_meal_follow_packaging_type_then_fall_back()
        {
            var rules = new BusinessRulesOptions { PackagingUnitsPerMeal = 1m };
            rules.PackagingUnitsPerMealByType["THUNG_GIU_NHIET"] = 0.02m;
            PackagingRules.UnitsPerMeal(rules, "thung_giu_nhiet").Should().Be(0.02m, "mã không phân biệt hoa thường");
            PackagingRules.UnitsPerMeal(rules, "KHAY").Should().Be(1m, "loại không khai → mặc định");
            PackagingRules.UnitsPerMeal(rules, null).Should().Be(1m);
        }

        [Fact]
        public async Task Planner_sees_packaging_norm_row_until_norm_is_locked_or_pending()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            Guid trua = Guid.NewGuid(), toi = Guid.NewGuid(), user = Guid.NewGuid(), group = Guid.NewGuid(), bbTrua = Guid.NewGuid(), bbToi = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Shift.AddRange(new Shift { Id = trua, Code = "TRUA_GH2B", Name = "Trưa", Status = "Active" }, new Shift { Id = toi, Code = "TOI_GH2B", Name = "Tối", Status = "Active" });
                db.DeliveryOrder.Add(new DeliveryOrder { Id = Guid.NewGuid(), OrderId = Guid.NewGuid(), CustomerId = Guid.NewGuid(), DeliveryNumber = "GH-N1", DeliveryDate = Today, ShiftId = trua, Status = DeliveryOrderStatus.Planned });
                db.DeliveryOrder.Add(new DeliveryOrder { Id = Guid.NewGuid(), OrderId = Guid.NewGuid(), CustomerId = Guid.NewGuid(), DeliveryNumber = "GH-N2", DeliveryDate = Today.AddDays(1), ShiftId = toi, Status = DeliveryOrderStatus.Planned });
                db.Dish.AddRange(new Dish { Id = bbTrua, Code = PackagingNormService.DishPrefix + "TRUA", Name = "Bao bì trưa" }, new Dish { Id = bbToi, Code = PackagingNormService.DishPrefix + "TOI", Name = "Bao bì tối" });
                db.User.Add(new User { Id = user, UserName = "gh2b.plan", IsActive = true, AccountType = "INTERNAL", PrimaryGroupId = group });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "gh2b.plan", Code = "GH2B.PLAN" });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                foreach (var (screen, edit) in new[] { (PackagingNormService.ScreenId, true), ("hr-my", false) })
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/" + screen);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = screen, MetaLink = "#/" + screen, LevelShow = 2, OrderShow = 1, IsActive = true };
                        db.ObjectMenu.Add(menu);
                        await db.SaveChangesAsync();
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowEdit = edit });
                }
            });
            using var c = f.CreateAuthorizedClient(user);
            async Task<List<JsonElement>> Rows() => [.. Tasks((await c.GetResultAsync("/api/MyTask/GetMine")).Ok()).Where(x => x.GetProperty("source").GetString() == MyTaskService.SourcePackagingNorm)];

            var rows = await Rows();
            rows.Should().ContainSingle();
            rows[0].GetProperty("title").GetString().Should().Be("Chưa có định mức bao bì đã duyệt – suất trưa, suất tối");
            rows[0].GetProperty("link").GetString().Should().Be("#/log-packaging-norm");

            await f.SeedAsync(db =>
            {
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = bbTrua, VersionNo = 1, Status = RecipeStatus.Locked, IsActive = true });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = bbToi, VersionNo = 1, Status = RecipeStatus.Draft });
                return Task.CompletedTask;
            });
            (await Rows()).Single().GetProperty("title").GetString().Should().Be("Chưa có định mức bao bì đã duyệt – suất tối", "bản nháp chưa gửi duyệt vẫn nhắc");
            await f.SeedAsync(db =>
            {
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = bbToi, VersionNo = 2, Status = RecipeStatus.PendingApproval });
                return Task.CompletedTask;
            });
            (await Rows()).Should().BeEmpty("bản chờ duyệt – người duyệt thấy ở Phê duyệt");
        }
    }
}

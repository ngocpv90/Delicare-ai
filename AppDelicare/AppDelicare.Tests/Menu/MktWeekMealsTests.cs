using System.Net;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Menu.MktTestSeed;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// MKT-4 (D-227 j – m): Đơn hàng theo ngày › chế độ Tuần (<c>Order/GetWeekMeals</c>) – tổng tuần = Đăng ký suất tuần = cộng các ngày (AC 7),
    /// tab Theo món theo menu từng ô + đổi món đã duyệt (AC 7, 8), lọc (AC 9), bữa có suất chưa có món (AC 10), quyền xem qua crm-order + Xuất Excel (AC 13).
    /// </summary>
    public class MktWeekMealsTests
    {
        private static string Q(Seed s, string extra = "") => $"/api/Order/GetWeekMeals?weekStart={Monday:yyyy-MM-dd}" + extra;

        private static decimal Num(JsonElement e, string name) => e.GetProperty(name).GetDecimal();

        /// <summary>4 điểm × T2 – T6 × 100 suất Trưa (điểm 4 đã xác nhận); điểm 3 thứ 4 menu riêng C 30; điểm 1 thứ 2 đổi cả 100 sang menu B.</summary>
        private static async Task<HttpClient> FillAsync(Seed s)
        {
            var c = s.F.CreateAuthorizedClient();
            for (int p = 0; p < 4; p++)
            {
                var cells = Enumerable.Range(0, 5).Select(i => new { mealDate = Monday.AddDays(i), contractMealId = s.MealTrua, menuOptionNo = 1, quantity = 100m }).ToArray();
                (await PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = s.Loc[p], weekStart = Monday, confirm = p == 3, listCell = cells })).Ok();
            }
            (await AddSet(c, s, s.Loc[2], s.SetC, 30, Monday.AddDays(2))).Ok();
            (await PostJson(c, "/api/Order/ApplyChangeMenu", new
            {
                customerId = s.Customer, weekStart = Monday, mealType = "TRUA", mode = "ALL",
                listDay = new[] { new { mealDate = Monday, setId = (Guid?)s.SetB, toDefault = false } }, listLocationId = new[] { s.Loc[0] },
            })).Ok();
            return c;
        }

        private static decimal Dish(JsonElement m, Guid dish, int day)
            => m.GetProperty("listDishGroup").EnumerateArray().SelectMany(g => g.GetProperty("listDish").EnumerateArray())
                .Where(d => d.GetProperty("dishId").GetGuid() == dish).Select(d => d.GetProperty("listQuantity")[day].GetDecimal()).DefaultIfEmpty(0m).Sum();

        [Fact]
        public async Task Week_total_equals_overview_and_days_and_dish_tab_follows_cell_menus()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = await FillAsync(s);
                var m = (await c.GetResultAsync(Q(s, $"&customerId={s.Customer}"))).Ok();

                // AC 7: tổng tuần = Đăng ký suất tuần = cộng các ngày.
                var ov = (await c.GetResultAsync($"/api/Order/GetWeekOverview?weekStart={Monday:yyyy-MM-dd}")).Ok();
                decimal ovTotal = ov.GetProperty("listCustomer").EnumerateArray().Where(x => x.GetProperty("customerId").GetGuid() == s.Customer)
                    .SelectMany(x => x.GetProperty("listPoint").EnumerateArray()).Sum(p => p.GetProperty("totalWeek").GetDecimal());
                Num(m, "totalPortions").Should().Be(2000m).And.Be(ovTotal);
                m.GetProperty("listMeal").EnumerateArray().SelectMany(x => x.GetProperty("listDay").EnumerateArray()).Sum(d => Num(d, "total")).Should().Be(2000m);
                m.GetProperty("customerCount").GetInt32().Should().Be(1);
                m.GetProperty("pointCount").GetInt32().Should().Be(4);
                // Thẻ Tổng suất: tuần trước (cùng phạm vi) · dưới tên ngày: chưa qua giờ chốt = Còn sửa được.
                Num(m, "previousWeekTotal").Should().Be(0m);
                m.GetProperty("listDayLocked").EnumerateArray().Select(x => x.GetBoolean()).Should().Equal(false, false, false, false, false, false, false);
                s.F.Clock.FixedNow = Monday.AddHours(10);
                (await c.GetResultAsync(Q(s))).Ok().GetProperty("listDayLocked").EnumerateArray().Select(x => x.GetBoolean()).Should().Equal(true, false, false, false, false, false, false);
                s.F.Clock.FixedNow = Monday.AddDays(-7).AddHours(10);

                // Bữa và món: thứ 2 = menu A 300 (mặc định) + menu B 100; thứ 4 = A 370 + C 30.
                var trua = m.GetProperty("listMeal").EnumerateArray().Single(x => x.GetProperty("mealType").GetString() == "TRUA");
                var mon = trua.GetProperty("listDay")[0].GetProperty("listMenu").EnumerateArray().ToList();
                mon.Single(x => x.GetProperty("isDefault").GetBoolean()).GetProperty("quantity").GetDecimal().Should().Be(300m);
                mon.Single(x => x.GetProperty("setId").ValueKind != JsonValueKind.Null && x.GetProperty("setId").GetGuid() == s.SetB).GetProperty("quantity").GetDecimal().Should().Be(100m);
                trua.GetProperty("listDay")[2].GetProperty("listMenu").EnumerateArray()
                    .Single(x => x.GetProperty("setId").ValueKind != JsonValueKind.Null && x.GetProperty("setId").GetGuid() == s.SetC).GetProperty("quantity").GetDecimal().Should().Be(30m);

                // Theo món = món của menu từng ô × suất (cùng hàm tính với kế hoạch sản xuất).
                Dish(m, s.DishA, 0).Should().Be(300m);
                Dish(m, s.DishB, 0).Should().Be(100m);
                Dish(m, s.Rice, 0).Should().Be(400m);
                Dish(m, s.DishA, 2).Should().Be(370m);
                Dish(m, s.DishC, 2).Should().Be(30m);

                // Theo khách hàng: điểm 1 thứ 2 = 100, cộng điểm = 500.
                var cus = m.GetProperty("listCustomer").EnumerateArray().Single();
                Num(cus, "total").Should().Be(2000m);
                cus.GetProperty("listPoint").EnumerateArray().Single(p => p.GetProperty("deliveryLocationId").GetGuid() == s.Loc[0]).GetProperty("total").GetDecimal().Should().Be(500m);

                // AC 8: đổi món đã duyệt (thứ 2: A → D) hiện ở cả 3 tab (Theo món đổi món; tổng / khách không đổi).
                await s.F.SeedAsync(db =>
                {
                    db.MenuChangeRequest.Add(new MenuChangeRequest
                    {
                        Id = Guid.NewGuid(), RequestNo = "DM-MKT-1", MenuId = s.Week, OriginalDishId = s.DishA, RequestedDishId = s.DishD, MealDate = Monday,
                        Quantity = 1000m, Reason = "[MKT] đổi món thử", RequestStatus = "Approved", ApprovedAt = Monday.AddDays(-3),
                    });
                    return Task.CompletedTask;
                });
                var m2 = (await c.GetResultAsync(Q(s, $"&customerId={s.Customer}"))).Ok();
                Dish(m2, s.DishA, 0).Should().Be(0m);
                Dish(m2, s.DishD, 0).Should().Be(300m);
                Num(m2, "totalPortions").Should().Be(2000m);
                m2.GetProperty("listMeal")[0].GetProperty("listDay")[0].GetProperty("listMenu").EnumerateArray()
                    .Single(x => x.GetProperty("isDefault").GetBoolean()).GetProperty("listDish").EnumerateArray().Select(x => x.GetString()).Should().Contain(n => n!.StartsWith("Cá kho"));
            }
        }

        [Fact]
        public async Task Filters_only_extra_unconfirmed_meal_and_search_are_correct()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = await FillAsync(s);
                // Chỉ menu khác mặc định: B 100 (thứ 2) + C 30 (thứ 4).
                Num((await c.GetResultAsync(Q(s, "&onlyExtra=true"))).Ok(), "totalPortions").Should().Be(130m);
                // Chỉ suất đã xác nhận: điểm 4 = 500.
                var conf = (await c.GetResultAsync(Q(s, "&withUnconfirmed=false"))).Ok();
                Num(conf, "totalPortions").Should().Be(500m);
                // Chỉ số chưa xác nhận tính trên phạm vi (không đổi theo lọc trạng thái): 3 điểm × 500.
                Num(conf, "unconfirmedPortions").Should().Be(1500m);
                conf.GetProperty("unconfirmedPoints").GetInt32().Should().Be(3);
                // Lọc bữa: Tối không có suất.
                Num((await c.GetResultAsync(Q(s, "&mealType=TOI"))).Ok(), "totalPortions").Should().Be(0m);
                // Tìm theo tên điểm (không dấu).
                Num((await c.GetResultAsync(Q(s, "&search=xuong 1"))).Ok(), "totalPortions").Should().Be(500m);
                // Đơn đã hủy không tính.
                await s.F.SeedAsync(async db =>
                {
                    foreach (var o in await db.Order.Where(o => o.DeliveryLocationId == s.Loc[1] && o.MealDate == Monday).ToListAsync())
                    {
                        o.Status = "Cancelled";
                    }
                });
                Num((await c.GetResultAsync(Q(s, $"&customerId={s.Customer}"))).Ok(), "totalPortions").Should().Be(1900m);
            }
        }

        [Fact]
        public async Task Meal_with_portions_but_no_dish_is_flagged_and_counted_in_kpi()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = await FillAsync(s);
                // Thực đơn thứ 6 bị gỡ hết món (bữa có suất mà chưa có món).
                await s.F.SeedAsync(async db =>
                {
                    foreach (var l in await db.MenuLine.Where(l => l.MenuId == s.Week && l.DayOfWeek == 5).ToListAsync())
                    {
                        l.IsDeleted = true;
                    }
                });
                var m = (await c.GetResultAsync(Q(s))).Ok();
                var fri = m.GetProperty("listMeal").EnumerateArray().Single(x => x.GetProperty("mealType").GetString() == "TRUA").GetProperty("listDay")[4];
                fri.GetProperty("noDish").GetBoolean().Should().BeTrue();
                fri.GetProperty("noDishQuantity").GetDecimal().Should().Be(400m);
                m.GetProperty("noDishMeals").GetInt32().Should().Be(1);
                Num(m, "noDishPortions").Should().Be(400m);
                m.GetProperty("noDishText").GetString().Should().NotBeNullOrEmpty();
            }
        }

        [Fact]
        public async Task View_through_crm_order_export_needs_export_right_others_blocked()
        {
            var s = await SeedAsync(points: 1);
            using (s.F)
            {
                using var admin = s.F.CreateAuthorizedClient();
                (await SaveDefault(admin, s, s.LocA, 100)).Ok();
                var x = await admin.GetAsync($"/api/Order/ExportWeekMeals?weekStart={Monday:yyyy-MM-dd}");
                x.StatusCode.Should().Be(HttpStatusCode.OK);
                x.Content.Headers.ContentType!.MediaType.Should().Contain("spreadsheetml");
                using (var book = new ClosedXML.Excel.XLWorkbook(await x.Content.ReadAsStreamAsync()))
                {
                    book.Worksheets.Select(w => w.Name).Should().Equal("Bữa và món", "Theo món", "Theo khách hàng");
                    book.Worksheet(1).PageSetup.PaperSize.Should().Be(ClosedXML.Excel.XLPaperSize.A3Paper);
                    book.Worksheet(1).PageSetup.PageOrientation.Should().Be(ClosedXML.Excel.XLPageOrientation.Landscape);
                }

                using var view = s.F.CreateAuthorizedClient(await UserAsync(s.F, "#/crm-order", export: false));
                (await view.GetResultAsync(Q(s))).Ok().GetProperty("totalPortions").GetDecimal().Should().Be(100m);
                (await view.GetAsync($"/api/Order/ExportWeekMeals?weekStart={Monday:yyyy-MM-dd}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
                using var exp = s.F.CreateAuthorizedClient(await UserAsync(s.F, "#/crm-order", export: true));
                (await exp.GetAsync($"/api/Order/ExportWeekMeals?weekStart={Monday:yyyy-MM-dd}")).StatusCode.Should().Be(HttpStatusCode.OK);
                using var other = s.F.CreateAuthorizedClient(await UserAsync(s.F, "#/prod-plan", export: true));
                (await other.GetAsync(Q(s))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }
        }

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string link, bool export)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = "mkt4-" + user.ToString("N")[..8], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Code = "MK4" + group.ToString("N")[..6], Name = "Nhóm MKT-4 " + group.ToString("N")[..4] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == link);
                if (m == null)
                {
                    m = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                    db.ObjectMenu.Add(m);
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = m.Id, AllowAccess = true, AllowExport = export });
            });
            return user;
        }
    }
}

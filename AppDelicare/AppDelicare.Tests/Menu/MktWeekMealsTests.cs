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
                Num(m, "weekTotal").Should().Be(2000m);
                m.GetProperty("listDay").EnumerateArray().Select(x => Num(x, "quantity")).Should().Equal(400, 400, 400, 400, 400, 0, 0);
                Num(m, "previousWeekTotal").Should().Be(0m);
                m.GetProperty("now").GetDateTime().Should().Be(Monday.AddDays(-7).AddHours(10));
                m.GetProperty("listDay")[0].GetProperty("cutoffAt").GetDateTime().Should().Be(Monday.AddHours(-4));

                // Bữa và món: thứ 2 = menu A 300 (mặc định) + menu B 100; thứ 4 = A 370 + C 30.
                var trua = m.GetProperty("listMeal").EnumerateArray().Single(x => x.GetProperty("mealType").GetString() == "TRUA");
                var mon = trua.GetProperty("listDay")[0].GetProperty("listMenu").EnumerateArray().ToList();
                mon.Single(x => !x.GetProperty("otherMenu").GetBoolean()).GetProperty("quantity").GetDecimal().Should().Be(300m);
                mon.Single(x => x.GetProperty("mainName").GetString()!.StartsWith("Bò sốt vang")).GetProperty("quantity").GetDecimal().Should().Be(100m);
                trua.GetProperty("listDay")[2].GetProperty("listMenu").EnumerateArray()
                    .Single(x => x.GetProperty("mainName").GetString()!.StartsWith("Thịt luộc")).GetProperty("quantity").GetDecimal().Should().Be(30m);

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
                    .Single(x => !x.GetProperty("otherMenu").GetBoolean()).GetProperty("listDish").EnumerateArray().Select(x => x.GetString()).Should().Contain(n => n!.StartsWith("Cá kho"));
            }
        }

        [Fact]
        public async Task Filters_other_menu_unconfirmed_no_number_meal_and_search_are_correct()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = await FillAsync(s);
                // Khác thực đơn chính: chỉ còn suất khác – B 100 (thứ 2) + C 30 (thứ 4); đầu màn vẫn là cả tuần.
                var other = (await c.GetResultAsync(Q(s, "&filter=OTHER"))).Ok();
                Num(other, "totalPortions").Should().Be(130m);
                Num(other, "weekTotal").Should().Be(2000m);
                // Chưa xác nhận: 3 điểm × 500 (điểm 4 đã xác nhận).
                Num((await c.GetResultAsync(Q(s, "&filter=WAIT"))).Ok(), "totalPortions").Should().Be(1500m);
                Points(other, "WAIT").Should().Be(3);
                Points(other, "OTHER").Should().Be(2);
                // Chưa có số: điểm 5 cả tuần, 4 điểm còn lại thứ 7, Chủ nhật.
                Points(other, "NONE").Should().Be(5);
                var none = (await c.GetResultAsync(Q(s, "&filter=NONE"))).Ok();
                Num(none, "totalPortions").Should().Be(0m);
                none.GetProperty("listCustomer").EnumerateArray().Single().GetProperty("listPoint").GetArrayLength().Should().Be(5);
                // Lọc bữa: Tối không có suất.
                Num((await c.GetResultAsync(Q(s, "&mealType=TOI"))).Ok(), "totalPortions").Should().Be(0m);
                // Tìm theo tên điểm (không dấu).
                Num((await c.GetResultAsync(Q(s, "&search=xuong 1"))).Ok(), "totalPortions").Should().Be(500m);
                // Đơn đã hủy không tính, không nhắc lại "Chưa có số".
                await s.F.SeedAsync(async db =>
                {
                    foreach (var o in await db.Order.Where(o => o.DeliveryLocationId == s.Loc[1] && o.MealDate == Monday).ToListAsync())
                    {
                        o.Status = "Cancelled";
                    }
                });
                var left = (await c.GetResultAsync(Q(s, $"&customerId={s.Customer}"))).Ok();
                Num(left, "totalPortions").Should().Be(1900m);
                left.GetProperty("listCustomer")[0].GetProperty("listPoint").EnumerateArray().Single(p => p.GetProperty("deliveryLocationId").GetGuid() == s.Loc[1])
                    .GetProperty("listMeal")[0].GetProperty("listCell")[0].ValueKind.Should().Be(JsonValueKind.Null);
            }
        }

        [Fact]
        public async Task Meal_with_portions_but_no_dish_is_flagged_and_left_out_of_the_dish_tab()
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
                Num(m, "noDishPortions").Should().Be(400m);
                m.GetProperty("listNoDish").EnumerateArray().Select(x => x.GetString()).Should().Equal("Trưa T6");
                Num(m, "totalPortions").Should().Be(2000m, "suất chưa có món vẫn nằm trong tổng");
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
                    book.Worksheets.Select(w => w.Name).Should().Equal("Theo khách hàng", "Theo món");
                    var ws = book.Worksheet(1);
                    ws.Cell(4, 1).GetString().Should().Be("Tổng cả tuần");
                    ws.Cell(4, 3).GetValue<decimal>().Should().Be(100m, "số ghi kiểu số");
                    ws.Cell(5, 3).GetString().Should().StartWith("Gà nấu nấm", "dưới số là tên món chính");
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

        private static int Points(JsonElement m, string code) => m.GetProperty("listFilter").EnumerateArray().Single(x => x.GetProperty("code").GetString() == code).GetProperty("pointCount").GetInt32();

        /// <summary>DHN-1 mục 5 B: 2 điểm × 100 Trưa × T2 – T7 + phát sinh 30 thứ 3 → Tuần 1.230 (gồm 30 ngoài đăng ký), bước 2 = bước 4 = 1.200, màn Ngày thứ 3 = 230.</summary>
        [Fact]
        public async Task Sample_B_week_minus_off_equals_step_2_and_step_4_and_each_day_equals_the_day_screen()
        {
            var s = await SeedAsync(points: 2);
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                foreach (var loc in s.Loc)
                {
                    (await PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = loc, weekStart = Monday,
                        listCell = Enumerable.Range(0, 6).Select(i => new { mealDate = Monday.AddDays(i), contractMealId = s.MealTrua, menuOptionNo = 1, quantity = 100m }).ToArray() })).Ok();
                }
                (await PostJson(c, "/api/Order/CreateExtra", new { customerId = s.Customer, deliveryLocationId = s.LocA, mealDate = Monday.AddDays(1), reason = "EVENT",
                    listLine = new object[] { new { contractMealId = s.MealTrua, menuOptionNo = 1, quantity = 30 } } })).Ok();
                var m = (await c.GetResultAsync(Q(s))).Ok();
                Num(m, "weekTotal").Should().Be(1230m);
                Num(m, "offPortions").Should().Be(30m);
                Num(m, "suggestedPortions").Should().Be(0m);
                Num(m.GetProperty("listMeal")[0].GetProperty("listDay")[1], "extraOrder").Should().Be(30m);
                Points(m, "EXTRA").Should().Be(1);
                var step2 = (await c.GetResultAsync($"/api/Order/GetWeekOverview?weekStart={Monday:yyyy-MM-dd}")).Ok();
                Num(step2, "shownTotal").Should().Be(1200m);
                for (int i = 0; i < 7; i++)
                {
                    var day = (await c.GetResultAsync($"/api/Order/GetDay?MealDate={Monday.AddDays(i):yyyy-MM-dd}")).Ok();
                    decimal total = day.GetProperty("listCustomer").EnumerateArray().SelectMany(x => x.GetProperty("listRow").EnumerateArray())
                        .Where(r => r.GetProperty("status").GetString() != "Cancelled").Sum(r => Num(r, "total"));
                    total.Should().Be(i == 1 ? 230m : i == 6 ? 0m : 200m).And.Be(Num(m.GetProperty("listDay")[i], "quantity"));
                    day.GetProperty("listWeekDay").EnumerateArray().Select(x => Num(x, "quantity")).Should().Equal(200, 230, 200, 200, 200, 200, 0);
                }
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

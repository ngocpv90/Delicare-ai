using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// NLC-0 (D-229): test đỏ cho hai lỗi mất dữ liệu lựa chọn của thực đơn tuần nhiều lựa chọn và cho nút chép số khi bếp nghỉ.
    /// (f) lựa chọn tuần 1–5 không bao giờ tự xóa, kể cả 0 suất; menu riêng của khách 6–9 tự bỏ khi 0 suất. Đặt menu cho một lựa chọn không đụng lựa chọn khác.
    /// (k) chép số = tuần gần nhất CÓ SỐ theo điểm giao / bữa / thứ, lùi không giới hạn 4 tuần.
    /// </summary>
    public class NlcOptionsTests
    {
        /// <summary>Dấu kiểu lập "nhiều lựa chọn" (NLC-1) trong Menu.Note – cùng kiểu với "[Kiểu lập] MON".</summary>
        internal const string NlcMark = "[Kiểu lập] LC";

        private static List<MenuLine> Lines(InMemoryApiFactory f, Guid menuId, string meal, int day)
            => f.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == meal && l.DayOfWeek == day).ToListAsync()).GetAwaiter().GetResult();

        private static async Task<Guid> NlcWeekAsync(MenuWeekSetTests.Seed s, HttpClient c)
        {
            Guid menuId = (await c.PostFormAsync("/api/Menu/CreateWeek", ("weekStart", MenuWeekSetTests.Week.ToString("yyyy-MM-dd")), ("blank", true))).Ok().GetProperty("menuId").GetGuid();
            await s.F.SeedAsync(async db =>
            {
                var m = await db.Menu.FirstAsync(x => x.Id == menuId);
                m.Note = string.IsNullOrWhiteSpace(m.Note) ? NlcMark : m.Note + "\n" + NlcMark;
            });
            return menuId;
        }

        private static MenuLine Line(Guid menuId, Guid dishId, string meal, int day, int option, Guid? source)
            => new() { Id = Guid.NewGuid(), MenuId = menuId, DishId = dishId, MealType = meal, DayOfWeek = day, SequenceNo = option, SortOrder = option * 10, PortionQty = 1, SourceMenuId = source };

        [Fact]
        public async Task Cleanup_at_zero_portions_keeps_week_options_1_to_5_and_removes_customer_menus_6_to_9()
        {
            var s = await MenuWeekSetTests.SeedAsync();
            using var c = s.F.CreateAuthorizedClient();
            Guid menuId = await NlcWeekAsync(s, c);
            var dishes = await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == s.Sets[3] && !l.IsDeleted).Select(l => l.DishId).ToListAsync());
            await s.F.SeedAsync(db =>
            {
                // LC3 của tuần lấy từ menu soạn sẵn (có SourceMenuId), chưa ai đặt suất; LC6 = menu riêng của khách, 0 suất.
                db.MenuLine.AddRange(dishes.Select(d => Line(menuId, d, "TRUA", 2, 3, s.Sets[3])));
                db.MenuLine.AddRange(dishes.Select(d => Line(menuId, d, "TRUA", 2, 6, s.Sets[4])));
                return Task.CompletedTask;
            });

            using (var scope = s.F.Services.CreateScope())
            {
                var actor = scope.ServiceProvider.GetRequiredService<ICurrentActor>();
                using (actor.BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
                {
                    await scope.ServiceProvider.GetRequiredService<IMenuService>().CleanupSetOptionsAsync(menuId, MenuWeekSetTests.Week.AddDays(1));
                }
            }

            var left = Lines(s.F, menuId, "TRUA", 2);
            left.Where(l => l.SequenceNo == 3).Should().HaveCount(dishes.Count, "D-229 f: lựa chọn tuần (1–5) không bao giờ tự xóa, kể cả 0 suất");
            left.Should().NotContain(l => l.SequenceNo == 6, "menu riêng của khách (6–9) về 0 suất thì tự bỏ như cũ");
        }

        [Fact]
        public async Task Setting_a_menu_for_one_option_keeps_the_other_options_of_the_cell()
        {
            var s = await MenuWeekSetTests.SeedAsync();
            using var c = s.F.CreateAuthorizedClient();
            Guid menuId = await NlcWeekAsync(s, c);
            async Task<LegacyResult> SetCell(int option, Guid set)
                => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/SetCell", new { menuId, mealType = "TRUA", day = 3, optionNo = option, setId = set }));

            (await SetCell(1, s.Sets[0])).Ok();
            (await SetCell(2, s.Sets[1])).Ok();
            Guid handDish = await s.F.QueryAsync(db => db.Dish.AsNoTracking().Where(d => d.Id == s.UnlockedDish).Select(d => d.Id).FirstAsync());
            await s.F.SeedAsync(db =>
            {
                db.MenuLine.Add(Line(menuId, handDish, "TRUA", 3, 3, null));   // LC3 nhập tay từng món (không có SourceMenuId)
                return Task.CompletedTask;
            });

            (await SetCell(1, s.Sets[2])).Ok();

            // Chỉ so dòng tự khai – dòng chép "[Theo menu chính]" của menu phụ là bản sao menu chính (D-229 c), đổi theo LC1.
            var lines = Lines(s.F, menuId, "TRUA", 3).Where(l => l.Note != "[Theo menu chính]").ToList();
            lines.Where(l => l.SequenceNo == 1).Select(l => l.SourceMenuId).Distinct().Should().Equal([s.Sets[2]], "đổi menu LC1");
            lines.Where(l => l.SequenceNo == 2).Select(l => l.SourceMenuId).Distinct().Should().Equal([s.Sets[1]], "D-229 f: đặt menu cho LC1 không đụng LC2");
            lines.Where(l => l.SequenceNo == 3).Select(l => l.DishId).Should().Equal([handDish], "D-229 f: LC3 nhập tay không bị xóa");
        }

        // ------------------------------------------------------------------ (k) chép số tuần gần nhất

        internal sealed record CopySeed(InMemoryApiFactory F, Guid Customer, Guid Loc, Guid MealTrua, Guid Menu, DateTime Monday);

        internal static DateTime MondayOf(DateTime d) => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7));

        /// <summary>Khách 1 điểm giao, hợp đồng bữa Trưa; thực đơn chung công bố <paramref name="weeks"/> tuần từ <paramref name="monday"/>.</summary>
        internal static async Task<CopySeed> CopySeedAsync(DateTime monday, int weeks)
        {
            var f = new InMemoryApiFactory();
            string k = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
            Guid customer = Guid.NewGuid(), loc = Guid.NewGuid(), contract = Guid.NewGuid(), trua = Guid.NewGuid(), menu = Guid.NewGuid(), com = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                if (!await db.Shift.AnyAsync(x => x.Code == "TRUA"))
                {
                    db.Shift.Add(new Shift { Id = Guid.NewGuid(), Code = "TRUA", Name = "Ca trưa" });
                }
                db.Customer.Add(new Customer { Id = customer, Code = "NLC" + k, Name = "Khách NLC " + k, CIF = "NLC" + k, CustomerType = "BUSINESS", DisplayName = "NLC" + k, Status = "Active" });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = loc, CustomerId = customer, Code = "NLC" + k + "-A", Name = "Điểm A" });
                db.Contract.Add(new Contract { Id = contract, CustomerId = customer, ContractNumber = "HD-NLC" + k, Status = "Active", EffectiveFrom = monday.AddYears(-1) });
                db.ContractMeal.Add(new ContractMeal { Id = trua, ContractId = contract, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
                db.Dish.Add(new Dish { Id = com, Code = "NLCC" + k, Name = "Cơm " + k });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "NU-NLC" + k, Name = "Chung NLC " + k, VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = monday, EffectiveTo = monday.AddDays(7 * weeks - 1) });
                for (int day = 1; day <= 7; day++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = com, MealType = "TRUA", SequenceNo = 1, DayOfWeek = day, SortOrder = 0, PortionQty = 1 });
                }
            });
            return new CopySeed(f, customer, loc, trua, menu, monday);
        }

        /// <summary>Đơn Đã xác nhận của ngày <paramref name="date"/>: mỗi (lựa chọn, suất).</summary>
        internal static Task AddOrderAsync(CopySeed s, DateTime date, params (int Option, decimal Qty)[] lines)
            => s.F.SeedAsync(async db =>
            {
                Guid id = Guid.NewGuid(), shift = await db.Shift.Where(x => x.Code == "TRUA").Select(x => x.Id).FirstAsync();
                db.Order.Add(new Order { Id = id, CustomerId = s.Customer, DeliveryLocationId = s.Loc, MealDate = date, Status = "Confirmed", OrderNumber = "DH-" + id.ToString("N")[..8], TotalQuantity = lines.Sum(l => l.Qty), CreatedDate = date.AddDays(-3) });
                foreach (var (option, qty) in lines)
                {
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = id, ContractMealId = s.MealTrua, MealType = "TRUA", Quantity = qty, MenuId = s.Menu, MenuOptionNo = option, ShiftId = shift });
                }

            });

        internal static List<decimal> DefaultRow(JsonElement week)
            => [.. week.GetProperty("listRow").EnumerateArray().First(r => r.GetProperty("isDefault").GetBoolean()).GetProperty("listCell").EnumerateArray().Select(x => x.GetProperty("quantity").GetDecimal())];

        [Fact]
        public async Task Copy_after_kitchen_off_10_days_takes_each_weekday_from_the_latest_week_with_numbers()
        {
            DateTime a = MondayOf(new DateTime(2035, 3, 5));
            var s = await CopySeedAsync(a, 3);
            s.F.Clock.FixedNow = a.AddDays(8).AddHours(9);   // thứ Ba tuần A+1 → tuần A+2 còn sửa được
            for (int i = 0; i < 7; i++)
            {
                await AddOrderAsync(s, a.AddDays(i), (1, 100 + i));
            }
            await AddOrderAsync(s, a.AddDays(7), (1, 200));   // tuần A+1: chỉ thứ Hai, thứ Ba có số, bếp nghỉ từ thứ Tư (10 ngày)
            await AddOrderAsync(s, a.AddDays(8), (1, 201));
            using var c = s.F.CreateAuthorizedClient();

            var week = (await c.GetResultAsync($"/api/Order/CopyPreviousWeek?customerId={s.Customer}&deliveryLocationId={s.Loc}&weekStart={a.AddDays(14):yyyy-MM-dd}")).Ok();

            DefaultRow(week).Should().Equal([200m, 201m, 102m, 103m, 104m, 105m, 106m], "D-229 k: thứ trống ở tuần trước lùi tiếp tới tuần gần nhất có số");
            var src = week.GetProperty("listRow").EnumerateArray().First(r => r.GetProperty("isDefault").GetBoolean()).GetProperty("listCell").EnumerateArray()
                .Select(x => x.TryGetProperty("copySourceDate", out var v) && v.ValueKind == JsonValueKind.String ? (DateTime?)v.GetDateTime().Date : null).ToList();
            src.Should().Equal([null, null, a.AddDays(2), a.AddDays(3), a.AddDays(4), a.AddDays(5), a.AddDays(6)], "ô lấy từ tuần cũ hơn ghi ngày nguồn (chữ nhỏ \"tuần dd/MM\")");

            // Số gợi ý ban đêm dùng CÙNG hàm: tuần A+2 gợi ý đúng như nút chép.
            var fc = (await c.PostFormAsync("/api/Forecast/Suggest", ("CustomerId", s.Customer), ("Preview", true), ("From", a.AddDays(14)), ("To", a.AddDays(20)))).Ok();
            fc.GetProperty("listCell").EnumerateArray().Where(x => x.GetProperty("mealType").GetString() == "TRUA").OrderBy(x => x.GetProperty("date").GetDateTime())
                .Select(x => x.GetProperty("suggested").GetDecimal()).Should().Equal([200m, 201m, 102m, 103m, 104m, 105m, 106m], "D-229 k: số gợi ý và nút chép một hàm chung");
        }

        [Fact]
        public async Task Step_3_shows_dishes_and_cost_ratio_for_portions_that_are_only_suggested()
        {
            // KHT-FIX-3 (D-232 n): ngày chưa có đơn, chỉ có số gợi ý – bước 4 tính tiền số đó theo menu chính, bước 3 phải hiện cùng món, cùng FC (cơm 15.000 ₫ / giá 30.000 ₫ = 50 %).
            DateTime a = MondayOf(new DateTime(2035, 3, 5));
            var s = await CopySeedAsync(a.AddDays(14), 1);
            s.F.Clock.FixedNow = a.AddDays(8).AddHours(9);
            await s.F.SeedAsync(async db =>
            {
                foreach (var d in await db.Dish.ToListAsync()) { d.StandardCost = 15000; }
                foreach (var m in await db.ContractMeal.ToListAsync()) { m.UnitPrice = 30000; }
                foreach (var l in await db.CustomerDeliveryLocation.ToListAsync()) { l.Status = "Active"; }
            });
            await s.F.SeedAsync(db =>
            {
                for (int i = 0; i < 7; i++)
                {
                    db.Forecast.Add(new Forecast { Id = Guid.NewGuid(), CustomerId = s.Customer, DeliveryLocationId = s.Loc, ForecastDate = a.AddDays(14 + i), MealType = "TRUA", ForecastQuantity = 100 + i, Status = "Published" });
                }
                return Task.CompletedTask;
            });
            using var c = s.F.CreateAuthorizedClient();
            string week = $"{a.AddDays(14):yyyy-MM-dd}";
            var cells = (await c.GetResultAsync($"/api/Order/GetCustomerMenu?weekStart={week}&mealType=TRUA")).Ok().GetProperty("listCustomer").EnumerateArray().Single().GetProperty("listPoint").EnumerateArray().Single().GetProperty("listCell").EnumerateArray().ToList();
            cells.Select(x => (x.GetProperty("quantity").GetDecimal(), x.GetProperty("suggested").GetDecimal())).Should().Equal(Enumerable.Range(0, 7).Select(i => (0m, 100m + i)));
            cells.Should().OnlyContain(x => x.GetProperty("listPart").GetArrayLength() == 1 && x.GetProperty("listPart")[0].GetProperty("listDish").GetArrayLength() == 1);
            cells.Select(x => x.GetProperty("fcPct").GetDecimal()).Should().OnlyContain(x => x == 50m);
            var board = (await c.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={week}")).Ok().GetProperty("board");
            (board.GetProperty("portions").GetDecimal(), board.GetProperty("fcPct").GetDecimal()).Should().Be((721m, 50m), "bước 4 cùng số suất, cùng FC");
        }

        [Theory]
        [InlineData("Expired", true)]
        [InlineData("Draft", false)]
        public async Task Step_3_of_a_past_week_uses_the_expired_menu_like_step_4(string status, bool shown)
        {
            // KHT-FIX-3: tuần đã qua, thực đơn Hết hiệu lực – bước 3 và bước 4 cùng món, cùng FC; thực đơn chưa công bố thì cả hai không hiện FC.
            DateTime a = MondayOf(new DateTime(2035, 3, 5));
            var s = await CopySeedAsync(a, 1);
            s.F.Clock.FixedNow = a.AddDays(15).AddHours(9);
            await AddOrderAsync(s, a.AddDays(1), (1, 80));
            await s.F.SeedAsync(async db =>
            {
                foreach (var d in await db.Dish.ToListAsync()) { d.StandardCost = 15000; }
                foreach (var m in await db.ContractMeal.ToListAsync()) { m.UnitPrice = 30000; }
                foreach (var l in await db.CustomerDeliveryLocation.ToListAsync()) { l.Status = "Active"; }
                foreach (var l in await db.OrderLine.ToListAsync()) { l.UnitPrice = 30000; }
                (await db.Menu.FirstAsync(m => m.Id == s.Menu)).Status = status;
            });
            using var c = s.F.CreateAuthorizedClient();
            var cell = (await c.GetResultAsync($"/api/Order/GetCustomerMenu?weekStart={a:yyyy-MM-dd}&mealType=TRUA")).Ok().GetProperty("listCustomer")[0].GetProperty("listPoint")[0].GetProperty("listCell")[1];
            var board = (await c.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={a:yyyy-MM-dd}")).Ok().GetProperty("board");
            cell.GetProperty("quantity").GetDecimal().Should().Be(80m);
            decimal? Num(JsonElement e) => e.ValueKind == JsonValueKind.Number ? e.GetDecimal() : null;
            Num(cell.GetProperty("fcPct")).Should().Be(shown ? 50m : null);
            Num(board.GetProperty("fcPct")).Should().Be(shown ? 50m : null);
        }

        [Fact]
        public async Task Copy_after_kitchen_off_5_weeks_goes_back_to_the_last_week_with_numbers()
        {
            DateTime a = MondayOf(new DateTime(2035, 3, 5));
            var s = await CopySeedAsync(a, 7);
            s.F.Clock.FixedNow = a.AddDays(36).AddHours(9);   // thứ Ba tuần A+5
            for (int i = 0; i < 7; i++)
            {
                await AddOrderAsync(s, a.AddDays(i), (1, 100 + i));
            }
            using var c = s.F.CreateAuthorizedClient();

            var week = (await c.GetResultAsync($"/api/Order/CopyPreviousWeek?customerId={s.Customer}&deliveryLocationId={s.Loc}&weekStart={a.AddDays(42):yyyy-MM-dd}")).Ok();

            DefaultRow(week).Should().Equal([100m, 101m, 102m, 103m, 104m, 105m, 106m], "D-229 k: lùi không giới hạn số tuần (bếp nghỉ 5 tuần)");
        }

        [Fact]
        public async Task Weekday_empty_in_two_latest_weeks_with_numbers_stays_empty()
        {
            DateTime a = MondayOf(new DateTime(2035, 3, 5));
            var s = await CopySeedAsync(a, 4);
            s.F.Clock.FixedNow = a.AddDays(8).AddHours(9);
            var other = s with { Customer = Guid.NewGuid(), Loc = Guid.NewGuid() };   // khách khác vẫn ăn thứ Bảy → bếp không nghỉ
            for (int w = 0; w < 3; w++)
            {
                for (int i = 0; i < 5; i++)
                {
                    await AddOrderAsync(s, a.AddDays(7 * w + i), (1, 50));
                }
                if (w > 0)
                {
                    await AddOrderAsync(other, a.AddDays(7 * w + 5), (1, 20));
                }
            }
            await AddOrderAsync(s, a.AddDays(5), (1, 60));   // thứ Bảy tuần A khách có ăn
            using var c = s.F.CreateAuthorizedClient();

            var one = (await c.GetResultAsync($"/api/Order/CopyPreviousWeek?customerId={s.Customer}&deliveryLocationId={s.Loc}&weekStart={a.AddDays(14):yyyy-MM-dd}")).Ok();
            DefaultRow(one)[5].Should().Be(60, "thứ Bảy trống 1 tuần → lùi tiếp tuần A");
            var two = (await c.GetResultAsync($"/api/Order/CopyPreviousWeek?customerId={s.Customer}&deliveryLocationId={s.Loc}&weekStart={a.AddDays(21):yyyy-MM-dd}")).Ok();
            DefaultRow(two).Should().Equal([50m, 50m, 50m, 50m, 50m, 0m, 0m], "D-229 m: thứ Bảy trống ở 2 tuần gần nhất có số → khách không ăn thứ đó");
        }

        [Fact]
        public async Task Cancelled_and_extra_orders_are_not_copied()
        {
            DateTime a = MondayOf(new DateTime(2035, 3, 5));
            var s = await CopySeedAsync(a, 2);
            s.F.Clock.FixedNow = a.AddDays(1).AddHours(9);
            await AddOrderAsync(s, a, (1, 100));
            await s.F.SeedAsync(async db =>
            {
                Guid shift = await db.Shift.Where(x => x.Code == "TRUA").Select(x => x.Id).FirstAsync();
                foreach (var (date, status, extra, qty) in new[] { (a, "Confirmed", "KHACH_THEM", 30m), (a.AddDays(1), "Cancelled", (string?)null, 50m) })
                {
                    Guid id = Guid.NewGuid();
                    db.Order.Add(new Order { Id = id, CustomerId = s.Customer, DeliveryLocationId = s.Loc, MealDate = date, Status = status, ExtraReasonCode = extra, OrderNumber = "DH-" + id.ToString("N")[..8], TotalQuantity = qty });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = id, ContractMealId = s.MealTrua, MealType = "TRUA", Quantity = qty, MenuId = s.Menu, MenuOptionNo = 1, ShiftId = shift });
                }
            });
            using var c = s.F.CreateAuthorizedClient();

            var week = (await c.GetResultAsync($"/api/Order/CopyPreviousWeek?customerId={s.Customer}&deliveryLocationId={s.Loc}&weekStart={a.AddDays(7):yyyy-MM-dd}")).Ok();

            DefaultRow(week).Take(2).Should().Equal([100m, 0m], "D-229 k: không lấy đơn phát sinh (30), đơn đã hủy (50)");
        }

        [Fact]
        public async Task Copy_sums_every_option_into_the_main_menu()
        {
            DateTime a = MondayOf(new DateTime(2035, 3, 5));
            var s = await CopySeedAsync(a, 2);
            s.F.Clock.FixedNow = a.AddDays(1).AddHours(9);
            await AddOrderAsync(s, a, (1, 400), (2, 160));
            using var c = s.F.CreateAuthorizedClient();

            var week = (await c.GetResultAsync($"/api/Order/CopyPreviousWeek?customerId={s.Customer}&deliveryLocationId={s.Loc}&weekStart={a.AddDays(7):yyyy-MM-dd}")).Ok();

            DefaultRow(week)[0].Should().Be(560, "D-229 l: 400 menu chính + 160 menu phụ → 560 vào menu chính");
        }
    }
}

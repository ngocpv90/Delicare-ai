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
        }
    }
}

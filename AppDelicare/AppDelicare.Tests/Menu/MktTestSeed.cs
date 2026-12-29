using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// MKT (D-227): dữ liệu thử dùng chung – khách 5 điểm giao, hợp đồng Trưa (+ Tối khi <c>withToi</c>) 40.000; 4 menu (A mặc định, B, C, D) mỗi menu 1 món chính riêng + cơm chung;
    /// thực đơn chung Đã công bố 2 tuần (tuần <see cref="Monday"/> và tuần sau), Trưa + Tối mọi ngày = menu A (LC1). Đồng hồ = 10:00 thứ Hai tuần trước.
    /// </summary>
    internal static class MktTestSeed
    {
        public static readonly DateTime Monday = new(2035, 3, 5);

        public sealed record Seed(InMemoryApiFactory F, Guid Customer, Guid[] Loc, Guid MealTrua, Guid MealToi, Guid Week, Guid SetA, Guid SetB, Guid SetC, Guid SetD,
            Guid DishA, Guid DishB, Guid DishC, Guid DishD, Guid Rice)
        {
            public Guid LocA => Loc[0];
            public Guid LocB => Loc[1];
        }

        public static async Task<Seed> SeedAsync(Action<InMemoryApiFactory>? configure = null, int points = 5, bool withToi = false)
        {
            var f = new InMemoryApiFactory();
            // KHT-FINAL (D-231): mặc định của bộ test này là công tắc TẮT (quay lui khẩn cấp) – đặt rõ; test bật ghi đè trong configure.
            f.Settings["BusinessRules:WeekPlan:Enabled"] = "false";
            f.Settings["BusinessRules:DishPortion:Enabled"] = "false";
            configure?.Invoke(f);
            f.Clock.FixedNow = Monday.AddDays(-7).AddHours(10);
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            Guid customer = Guid.NewGuid(), contract = Guid.NewGuid(), trua = Guid.NewGuid(), toi = Guid.NewGuid(), week = Guid.NewGuid(), main = Guid.NewGuid(), rice = Guid.NewGuid();
            var loc = Enumerable.Range(0, points).Select(_ => Guid.NewGuid()).ToArray();
            var dish = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
            var sets = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
            decimal[] cost = [12000m, 27000m, 9000m, 10000m];
            await f.SeedAsync(async db =>
            {
                foreach (var code in new[] { "TRUA", "TOI" })
                {
                    if (!await db.Shift.AnyAsync(s => s.Code == code))
                    {
                        db.Shift.Add(new Shift { Id = Guid.NewGuid(), Code = code, Name = "Ca " + code });
                    }
                }
                db.DishCategory.Add(new DishCategory { Id = main, Code = "MKT" + k, Name = "Món chính" });
                db.Customer.Add(new Customer { Id = customer, Code = "MKT" + k, Name = "Khách MKT " + k, CIF = "MKT" + k, CustomerType = "BUSINESS", DisplayName = "MKT " + k, Status = "Active" });
                for (int i = 0; i < points; i++)
                {
                    db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = loc[i], CustomerId = customer, Code = $"MKT-{i}{k}", Name = $"Xưởng {i + 1}" });
                }
                db.Contract.Add(new Contract { Id = contract, CustomerId = customer, ContractNumber = "HD-MKT" + k, Status = "Active", EffectiveFrom = new DateTime(2035, 1, 1) });
                db.ContractMeal.Add(new ContractMeal { Id = trua, ContractId = contract, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
                if (withToi) db.ContractMeal.Add(new ContractMeal { Id = toi, ContractId = contract, MealType = "TOI", MealName = "Suất tối", UnitPrice = 40000 });
                db.Dish.Add(new Dish { Id = rice, Code = "COM" + k, Name = "Cơm " + k, DishCategoryId = main, StandardCost = 3000m, Status = "Active" });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = rice, VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                string[] names = ["Gà nấu nấm", "Bò sốt vang", "Thịt luộc", "Cá kho"];
                for (int i = 0; i < 4; i++)
                {
                    db.Dish.Add(new Dish { Id = dish[i], Code = $"MK{i}{k}", Name = $"{names[i]} {k}", DishCategoryId = main, StandardCost = cost[i], Status = "Active" });
                    db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish[i], VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                    db.Menu.Add(new Model.Entity.Menu { Id = sets[i], Code = $"MK-9{i}{k}", Name = $"Menu {names[i]} {k}", VersionNo = 1, Status = "Active", MenuType = "SET", MealTypes = "TRUA,TOI" });
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = sets[i], DishId = dish[i], MealType = "TRUA", SortOrder = 0, PortionQty = 1 });
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = sets[i], DishId = rice, MealType = "TRUA", SortOrder = 1, PortionQty = 1 });
                }
                db.Menu.Add(new Model.Entity.Menu
                {
                    Id = week, Code = "NU-MKT" + k, Name = "Thực đơn chung MKT", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = Monday, EffectiveTo = Monday.AddDays(13),
                });
                for (int day = 1; day <= 7; day++)
                {
                    foreach (var meal in withToi ? new[] { "TRUA", "TOI" } : new[] { "TRUA" })
                    {
                        db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = week, DishId = dish[0], MealType = meal, SequenceNo = 1, DayOfWeek = day, SortOrder = 0, PortionQty = 1, SourceMenuId = sets[0] });
                        db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = week, DishId = rice, MealType = meal, SequenceNo = 1, DayOfWeek = day, SortOrder = 1, PortionQty = 1, SourceMenuId = sets[0] });
                    }
                }
            });
            return new Seed(f, customer, loc, trua, toi, week, sets[0], sets[1], sets[2], sets[3], dish[0], dish[1], dish[2], dish[3], rice);
        }

        public static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        /// <summary>Lưu số menu mặc định (LC1) của 1 ô.</summary>
        public static Task<LegacyResult> SaveDefault(HttpClient c, Seed s, Guid loc, decimal qty, DateTime? day = null, Guid? meal = null)
        {
            DateTime d = day ?? Monday;
            return PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = loc, weekStart = MondayOf(d), listCell = new[] { new { mealDate = d, contractMealId = meal ?? s.MealTrua, menuOptionNo = 1, quantity = qty } } });
        }

        public static Task<LegacyResult> AddSet(HttpClient c, Seed s, Guid loc, Guid set, decimal qty, DateTime? day = null, Guid? meal = null)
            => PostJson(c, "/api/Order/SaveWeekSet", new { customerId = s.Customer, deliveryLocationId = loc, mealDate = day ?? Monday, contractMealId = meal ?? s.MealTrua, setId = set, quantity = qty });

        public static Task<LegacyResult> SetQty(HttpClient c, Seed s, Guid loc, int option, decimal qty, DateTime? day = null)
            => PostJson(c, "/api/Order/SaveWeekSet", new { customerId = s.Customer, deliveryLocationId = loc, mealDate = day ?? Monday, contractMealId = s.MealTrua, menuOptionNo = option, quantity = qty });

        public static Task<LegacyResult> SaveTotals(HttpClient c, Seed s, Guid loc, decimal qty, DateTime? day = null)
        {
            DateTime d = day ?? Monday;
            return PostJson(c, "/api/Order/SaveWeekTotals", new { customerId = s.Customer, deliveryLocationId = loc, weekStart = MondayOf(d), listDay = new[] { new { mealDate = d, quantity = qty } } });
        }

        public static Task<LegacyResult> SaveMealTotal(HttpClient c, Seed s, Guid loc, decimal qty, DateTime? day = null)
        {
            DateTime d = day ?? Monday;
            return PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = loc, weekStart = MondayOf(d), listMealTotal = new[] { new { mealDate = d, contractMealId = s.MealTrua, quantity = qty } } });
        }

        /// <summary>Dòng đơn (chưa xóa) của 1 điểm giao, 1 ngày – mọi bữa.</summary>
        public static Task<List<OrderLine>> LinesAsync(Seed s, Guid loc, DateTime? day = null, string meal = "TRUA")
        {
            DateTime d = day ?? Monday;
            return s.F.QueryAsync(db => (from o in db.Order.AsNoTracking()
                                         join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                                         where o.DeliveryLocationId == loc && o.MealDate == d && !l.IsDeleted && !o.IsDeleted && o.Status != "Cancelled" && l.MealType == meal
                                         select l).ToListAsync());
        }

        public static decimal Qty(this List<OrderLine> lines, int option) => lines.Where(l => (l.MenuOptionNo ?? 1) == option).Sum(l => l.Quantity);

        public static DateTime MondayOf(DateTime d) => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7));
    }
}

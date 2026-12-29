using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// MENU-SET-3 + 4 (D-207 e → j): đăng ký suất theo menu – điểm giao có hàng Mặc định (LC1) + menu thêm (chuyển suất từ Mặc định, tổng bữa không đổi,
    /// tối đa MaxSetsPerMeal, hai điểm thêm cùng menu dùng chung 1 lựa chọn, về 0 → lựa chọn tự bỏ); báo FC theo giá khách; chặn sau giờ chốt; phiếu Excel theo mã menu;
    /// nhu cầu món tính theo menu (dòng không chọn → LC1); danh sách tuần / Đơn theo ngày / biên theo menu; Đổi món tự duyệt thêm điều kiện trần.
    /// </summary>
    public class MenuSetOrderTests
    {
        private static readonly DateTime Monday = new(2035, 3, 5);

        private sealed record Seed(InMemoryApiFactory F, Guid Customer, Guid LocA, Guid LocB, Guid MealTrua, Guid Week, Guid SetA, Guid SetB, Guid SetC, Guid SetD,
            Guid DishA, Guid DishB, Guid DishC, Guid Rice);

        /// <summary>
        /// Khách 2 điểm giao, hợp đồng TRUA 40.000; 4 menu Trưa (A 15.000 – FC 37,5 % · B 30.000 – FC 75 % vượt · C 12.000 · D 13.000), mỗi menu món chính riêng + cơm chung;
        /// thực đơn tuần Đã công bố: Trưa cả tuần = menu A (LC1, SourceMenuId).
        /// </summary>
        private static async Task<Seed> SeedAsync(Action<InMemoryApiFactory>? configure = null)
        {
            var f = new InMemoryApiFactory();
            // KHT-FINAL (D-231): test viết theo luồng khi công tắc TẮT (quay lui khẩn cấp) – đặt rõ, không dựa mặc định (nay là bật).
            f.Settings["BusinessRules:WeekPlan:Enabled"] = "false";
            configure?.Invoke(f);
            f.Clock.FixedNow = Monday.AddDays(-7).AddHours(10);
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            Guid customer = Guid.NewGuid(), locA = Guid.NewGuid(), locB = Guid.NewGuid(), contract = Guid.NewGuid(), trua = Guid.NewGuid(), week = Guid.NewGuid(), main = Guid.NewGuid();
            Guid rice = Guid.NewGuid();
            var dish = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
            var sets = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
            decimal[] cost = [12000m, 27000m, 9000m, 10000m];
            await f.SeedAsync(async db =>
            {
                if (!await db.Shift.AnyAsync(s => s.Code == "TRUA"))
                {
                    db.Shift.Add(new Shift { Id = Guid.NewGuid(), Code = "TRUA", Name = "Ca TRUA" });
                }
                db.DishCategory.Add(new DishCategory { Id = main, Code = "MSO" + k, Name = "Món chính" });
                db.Customer.Add(new Customer { Id = customer, Code = "MSO" + k, Name = "Khách MSO " + k, CIF = "MSO" + k, CustomerType = "BUSINESS", DisplayName = "MSO " + k, Status = "Active" });
                db.CustomerDeliveryLocation.AddRange(
                    new CustomerDeliveryLocation { Id = locA, CustomerId = customer, Code = "MSO-A" + k, Name = "Nhà máy A" },
                    new CustomerDeliveryLocation { Id = locB, CustomerId = customer, Code = "MSO-B" + k, Name = "Nhà máy B" });
                db.Contract.Add(new Contract { Id = contract, CustomerId = customer, ContractNumber = "HD-MSO" + k, Status = "Active", EffectiveFrom = new DateTime(2035, 1, 1) });
                db.ContractMeal.Add(new ContractMeal { Id = trua, ContractId = contract, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
                db.Dish.Add(new Dish { Id = rice, Code = "COM" + k, Name = "Cơm " + k, DishCategoryId = main, StandardCost = 3000m, Status = "Active" });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = rice, VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                string[] names = ["Gà nấu nấm", "Bò sốt vang", "Thịt luộc", "Cá kho"];
                for (int i = 0; i < 4; i++)
                {
                    db.Dish.Add(new Dish { Id = dish[i], Code = $"MS{i}{k}", Name = $"{names[i]} {k}", DishCategoryId = main, StandardCost = cost[i], Status = "Active" });
                    db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish[i], VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                    db.Menu.Add(new Model.Entity.Menu { Id = sets[i], Code = $"MS-9{i}{k}", Name = $"Menu {names[i]} {k}", VersionNo = 1, Status = "Active", MenuType = "SET", MealTypes = "TRUA" });
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = sets[i], DishId = dish[i], MealType = "TRUA", SortOrder = 0, PortionQty = 1 });
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = sets[i], DishId = rice, MealType = "TRUA", SortOrder = 1, PortionQty = 1 });
                }
                db.Menu.Add(new Model.Entity.Menu
                {
                    Id = week, Code = "NU-MSO" + k, Name = "Thực đơn chung MSO", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = Monday, EffectiveTo = Monday.AddDays(6),
                });
                for (int day = 1; day <= 7; day++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = week, DishId = dish[0], MealType = "TRUA", SequenceNo = 1, DayOfWeek = day, SortOrder = 0, PortionQty = 1, SourceMenuId = sets[0] });
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = week, DishId = rice, MealType = "TRUA", SequenceNo = 1, DayOfWeek = day, SortOrder = 1, PortionQty = 1, SourceMenuId = sets[0] });
                }
            });
            return new Seed(f, customer, locA, locB, trua, week, sets[0], sets[1], sets[2], sets[3], dish[0], dish[1], dish[2], rice);
        }

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private static Task<LegacyResult> SaveDefault(HttpClient c, Seed s, Guid loc, decimal qty)
            => PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = loc, weekStart = Monday, listCell = new[] { new { mealDate = Monday, contractMealId = s.MealTrua, menuOptionNo = 1, quantity = qty } } });

        private static Task<LegacyResult> AddSet(HttpClient c, Seed s, Guid loc, Guid set, decimal qty, DateTime? day = null)
            => PostJson(c, "/api/Order/SaveWeekSet", new { customerId = s.Customer, deliveryLocationId = loc, mealDate = day ?? Monday, contractMealId = s.MealTrua, setId = set, quantity = qty });

        private static Task<LegacyResult> SetQty(HttpClient c, Seed s, Guid loc, int option, decimal qty)
            => PostJson(c, "/api/Order/SaveWeekSet", new { customerId = s.Customer, deliveryLocationId = loc, mealDate = Monday, contractMealId = s.MealTrua, menuOptionNo = option, quantity = qty });

        private static Task<List<OrderLine>> LinesAsync(Seed s, Guid loc)
            => s.F.QueryAsync(db => (from o in db.Order.AsNoTracking()
                                     join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                                     where o.DeliveryLocationId == loc && o.MealDate == Monday && !l.IsDeleted
                                     select l).ToListAsync());

        [Fact]
        public async Task Add_menu_moves_portions_from_default_shares_option_caps_per_meal_and_returns_to_default_at_zero()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                (await SaveDefault(c, s, s.LocA, 100)).Ok();
                (await SaveDefault(c, s, s.LocB, 50)).Ok();

                // Danh sách menu thêm được: menu mặc định đánh dấu, FC theo giá khách 40.000 (B 30.000 → 75 % vượt 55 %).
                var opts = (await s.F.CreateAuthorizedClient().GetResultAsync($"/api/Order/GetWeekSetOptions?customerId={s.Customer}&deliveryLocationId={s.LocA}&mealDate={Monday:yyyy-MM-dd}&contractMealId={s.MealTrua}"))
                    .ListData.EnumerateArray().ToList();
                opts.Single(o => o.GetProperty("setId").GetGuid() == s.SetA).GetProperty("current").GetBoolean().Should().BeTrue();
                var b = opts.Single(o => o.GetProperty("setId").GetGuid() == s.SetB);
                b.GetProperty("fcPct").GetDecimal().Should().Be(75m);
                b.GetProperty("over").GetBoolean().Should().BeTrue();

                (await AddSet(c, s, s.LocA, s.SetA, 10)).Fail("menu mặc định");
                (await AddSet(c, s, s.LocA, s.SetC, 200)).Fail("Suất mặc định chỉ còn 100");
                var added = await AddSet(c, s, s.LocA, s.SetB, 30);
                added.Ok();
                added.Message.Should().Contain("30 suất").And.Contain("mặc định còn 70");
                var linesA = await LinesAsync(s, s.LocA);
                linesA.Sum(l => l.Quantity).Should().Be(100, "tổng bữa không đổi");
                linesA.Single(l => l.MenuOptionNo == 1).Quantity.Should().Be(70);
                linesA.Single(l => l.MenuOptionNo == 2).Quantity.Should().Be(30);
                var opt2 = await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == s.Week && !l.IsDeleted && l.DayOfWeek == 1 && l.SequenceNo == 2).ToListAsync());
                opt2.Should().HaveCount(2).And.OnlyContain(l => l.SourceMenuId == s.SetB, "chép món của menu B thành LC2 của ngày");

                // Lưới tuần điểm A: hàng Mặc định + hàng menu thêm (tên menu, FC theo giá khách); điểm B chưa thêm → chỉ Mặc định.
                var weekA = (await c.GetResultAsync($"/api/Order/GetWeek?customerId={s.Customer}&deliveryLocationId={s.LocA}&weekStart={Monday:yyyy-MM-dd}")).Ok();
                var rows = weekA.GetProperty("listRow").EnumerateArray().ToList();
                rows.Should().HaveCount(2);
                var extraCell = rows.Single(r => !r.GetProperty("isDefault").GetBoolean()).GetProperty("listCell")[0];
                extraCell.GetProperty("setId").GetGuid().Should().Be(s.SetB);
                extraCell.GetProperty("fcOver").GetBoolean().Should().BeTrue();
                extraCell.GetProperty("quantity").GetDecimal().Should().Be(30);
                (await c.GetResultAsync($"/api/Order/GetWeek?customerId={s.Customer}&deliveryLocationId={s.LocB}&weekStart={Monday:yyyy-MM-dd}")).Ok()
                    .GetProperty("listRow").GetArrayLength().Should().Be(1);

                // Điểm B thêm cùng menu B → dùng chung LC2 (không tạo lựa chọn mới).
                (await AddSet(c, s, s.LocB, s.SetB, 10)).Ok();
                (await LinesAsync(s, s.LocB)).Single(l => l.MenuOptionNo == 2).Quantity.Should().Be(10);
                (await s.F.QueryAsync(db => db.MenuLine.CountAsync(l => l.MenuId == s.Week && !l.IsDeleted && l.DayOfWeek == 1 && l.SequenceNo == 3))).Should().Be(0);

                // Thêm menu cùng ngày lần 2 → cộng dồn; tối đa 3 menu / bữa (mặc định + 2 thêm).
                (await AddSet(c, s, s.LocA, s.SetB, 5)).Ok();
                (await LinesAsync(s, s.LocA)).Single(l => l.MenuOptionNo == 2).Quantity.Should().Be(35);
                (await AddSet(c, s, s.LocA, s.SetC, 10)).Ok();
                (await AddSet(c, s, s.LocA, s.SetD, 5)).Fail("tối đa 3");

                // Nhu cầu món (kế hoạch SX / MRP): theo menu khách đặt; dòng không chọn → LC1.
                var demand = await s.F.QueryAsync(db => ProductionRules.DishDemandsAsync(db, Monday, ["Draft"], new BusinessRulesOptions()));
                decimal P(Guid dish) => demand.Demands.Where(d => d.DishId == dish).Sum(d => d.Quantity);
                P(s.DishA).Should().Be(55 + 40, "A: 55 suất điểm A + 40 điểm B");
                P(s.DishB).Should().Be(35 + 10);
                P(s.DishC).Should().Be(10);
                P(s.Rice).Should().Be(150, "cơm có trong mọi menu = tổng suất");

                // Danh sách tuần: số ô có menu thêm, số ô vượt FC theo giá khách.
                var ov = (await c.GetResultAsync($"/api/Order/GetWeekOverview?WeekStart={Monday:yyyy-MM-dd}")).Ok();
                var pA = ov.GetProperty("listCustomer").EnumerateArray().Single(x => x.GetProperty("customerId").GetGuid() == s.Customer)
                    .GetProperty("listPoint").EnumerateArray().Single(p => p.GetProperty("deliveryLocationId").GetGuid() == s.LocA);
                pA.GetProperty("extraSets").GetInt32().Should().Be(2);
                pA.GetProperty("fcOverCells").GetInt32().Should().Be(1, "chỉ menu B vượt FC theo giá 40.000");
                pA.GetProperty("listExtraText").EnumerateArray().Select(x => x.GetString()).Should().Contain(t => t!.Contains("Bò sốt vang") && t.EndsWith(" 35"));

                // Đơn hàng theo ngày: cột Menu trong ngày + cờ có menu thêm.
                var day = (await c.GetResultAsync($"/api/Order/GetDay?MealDate={Monday:yyyy-MM-dd}")).Ok();
                var rowA = day.GetProperty("listCustomer").EnumerateArray().Single(x => x.GetProperty("customerId").GetGuid() == s.Customer)
                    .GetProperty("listRow").EnumerateArray().Single(r => r.GetProperty("deliveryLocationId").GetGuid() == s.LocA);
                rowA.GetProperty("hasExtra").GetBoolean().Should().BeTrue();
                rowA.GetProperty("menuText").GetString().Should().Contain("Trưa: Menu Gà nấu nấm").And.Contain("55").And.Contain("Bò sốt vang");

                // Giá vốn / biên theo menu + theo khách.
                var margin = (await c.GetResultAsync($"/api/Menu/GetWeekMargin?WeekStart={Monday:yyyy-MM-dd}")).Ok();
                var mB = margin.GetProperty("listBySet").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == s.SetB);
                mB.GetProperty("portions").GetDecimal().Should().Be(45);
                mB.GetProperty("fcPct").GetDecimal().Should().Be(75m);
                margin.GetProperty("listByCustomer").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == s.Customer).GetProperty("portions").GetDecimal().Should().Be(150);

                // Về 0: suất trở về Mặc định; lựa chọn còn điểm B dùng → giữ; điểm B về 0 → lựa chọn tự bỏ.
                (await SetQty(c, s, s.LocA, 2, 0)).Message.Should().Contain("35 suất trở về menu mặc định");
                linesA = await LinesAsync(s, s.LocA);
                linesA.Single(l => l.MenuOptionNo == 1).Quantity.Should().Be(90);
                linesA.Should().NotContain(l => l.MenuOptionNo == 2);
                (await s.F.QueryAsync(db => db.MenuLine.CountAsync(l => l.MenuId == s.Week && !l.IsDeleted && l.DayOfWeek == 1 && l.SequenceNo == 2))).Should().Be(2, "điểm B còn dùng");
                (await SetQty(c, s, s.LocB, 2, 0)).Ok();
                (await s.F.QueryAsync(db => db.MenuLine.CountAsync(l => l.MenuId == s.Week && !l.IsDeleted && l.DayOfWeek == 1 && l.SequenceNo == 2))).Should().Be(0, "không còn ai dùng → bỏ lựa chọn");

                // Sửa tổng tại ô danh sách → dồn vào Mặc định, giữ menu thêm (C 10).
                (await PostJson(c, "/api/Order/SaveWeekTotals", new { customerId = s.Customer, deliveryLocationId = s.LocA, weekStart = Monday, listDay = new[] { new { mealDate = Monday, quantity = 120 } } })).Ok();
                linesA = await LinesAsync(s, s.LocA);
                linesA.Single(l => l.MenuOptionNo == 1).Quantity.Should().Be(110);
                linesA.Single(l => l.MenuOptionNo == 3).Quantity.Should().Be(10);

                // Sau giờ chốt D-1 → chặn, chỉ Đổi món.
                s.F.Clock.FixedNow = Monday.AddDays(-1).AddHours(21);
                (await AddSet(c, s, s.LocB, s.SetC, 5)).Fail("Đổi món");
            }
        }

        [Fact]
        public async Task Week_slip_carries_menu_code_and_reads_back_extra_menu_row()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                (await SaveDefault(c, s, s.LocA, 100)).Ok();
                (await AddSet(c, s, s.LocA, s.SetB, 30)).Ok();
                string query = $"customerId={s.Customer}&deliveryLocationId={s.LocA}&weekStart={Monday:yyyy-MM-dd}";
                var file = await c.GetByteArrayAsync("/api/Order/ExportWeekSlip?" + query);
                using var wb = new XLWorkbook(new MemoryStream(file));
                var ws = wb.Worksheet(1);
                int extraRow = Enumerable.Range(3, ws.LastRowUsed()!.RowNumber()).First(r => ws.Cell(r, 10).GetString().Split('|') is { Length: 4 } p && p[2] == "2");
                string setCode = await s.F.QueryAsync(db => db.Menu.Where(m => m.Id == s.SetB).Select(m => m.Code!).SingleAsync());
                ws.Cell(extraRow, 10).GetString().Split('|')[3].Split(',')[0].Should().Be(setCode, "mã ẩn = mã menu từng ngày");
                ws.Cell(extraRow - 1, 2).GetString().Should().Be("Menu thêm");
                ws.Cell(extraRow - 1, 3).GetString().Should().StartWith("Menu Bò sốt vang");
                ws.Cell(extraRow, 3).Value = 25;
                using var output = new MemoryStream();
                wb.SaveAs(output);
                using var form = new MultipartFormDataContent
                {
                    { new StringContent(s.Customer.ToString()), "CustomerId" },
                    { new StringContent(s.LocA.ToString()), "DeliveryLocationId" },
                    { new StringContent(Monday.ToString("yyyy-MM-dd")), "WeekStart" },
                    { new ByteArrayContent(output.ToArray()), "File", "phieu.xlsx" },
                };
                var slip = (await LegacyResult.ReadAsync(await c.PostAsync("/api/Order/ImportWeekSlip", form))).Ok();
                slip.GetProperty("listError").GetArrayLength().Should().Be(0);
                slip.GetProperty("listCell").EnumerateArray().Should().Contain(x => x.GetProperty("mealDate").GetDateTime() == Monday
                    && x.GetProperty("menuOptionNo").GetInt32() == 2 && x.GetProperty("quantity").GetDecimal() == 25);
            }
        }

        [Fact]
        public async Task Change_dish_auto_approve_also_requires_meal_cap()
        {
            // Trần Trưa = 18.000 × 65 % = 11.700 (D-224 f): đổi gà (12.000) → thịt luộc (9.000) thì menu = 9.000 + cơm 3.000 = 12.000 > 11.700 → không tự duyệt vì vượt trần.
            var s = await SeedAsync(f => f.Settings["BusinessRules:Menu:StandardPriceTrua"] = "18000");
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                var p = (await c.GetResultAsync($"/api/MenuChangeRequest/GetCellPreview?MenuId={s.Week}&WeekStart={Monday:yyyy-MM-dd}&MealType=TRUA&OptionNo=1&Day=1&OriginalDishId={s.DishA}&RequestedDishId={s.DishC}")).Ok();
                p.GetProperty("autoApprove").GetBoolean().Should().BeFalse();
                p.GetProperty("listBlock").EnumerateArray().Select(x => x.GetString()).Should().Contain(x => x!.Contains("vượt trần bữa"));
            }
        }
    }
}

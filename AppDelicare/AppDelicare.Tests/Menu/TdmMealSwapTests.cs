using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// TDM-8 (D-224 o, TDM-QĐ19): đổi CẢ menu của một bữa sau công bố (tuần kiểu Theo menu) – một yêu cầu cho cả bữa qua chính GetCellPreview / CreateForCell:
    /// tự duyệt như đổi một món (FC, trần, giờ chốt), còn lại COO duyệt; báo số phiếu mua đã gom nguyên liệu món cũ; duyệt xong ô thay toàn bộ món
    /// (chỉ đúng ngày + bữa), suất tăng sau vẫn theo menu mới; menu thiếu công thức khóa bị chặn và nêu tên món; tuần kiểu Chọn từng món không dùng được.
    /// </summary>
    public class TdmMealSwapTests
    {
        private static readonly DateTime Monday = new(2035, 9, 3);

        private sealed record Seed(InMemoryApiFactory F, Guid Week, Guid Trua, Guid Toi, Guid A, Guid B, Guid Over, Guid NoRecipe, Guid DishA, Guid DishB, string K, Guid Customer, Guid Loc);

        /// <summary>Hợp đồng TRUA + TOI 40.000; menu A (Gà 12.000 + cơm), B (Cá 10.000 + cơm), Over (Bò 30.000 + cơm – FC vượt), NoRecipe (món chưa khóa công thức).
        /// Thực đơn tuần Đã công bố kiểu menu: Trưa và Tối cả tuần = A. Món Gà có nguyên liệu Gà ta, đã có phiếu mua ngày thứ 3.</summary>
        private static async Task<Seed> SeedAsync()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Monday.AddDays(-7).AddHours(10);
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            Guid customer = Guid.NewGuid(), loc = Guid.NewGuid(), contract = Guid.NewGuid(), trua = Guid.NewGuid(), toi = Guid.NewGuid(), cat = Guid.NewGuid(), rice = Guid.NewGuid(), week = Guid.NewGuid();
            Guid ing = Guid.NewGuid();
            var dish = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
            var sets = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
            decimal[] cost = [12000m, 10000m, 30000m, 9000m];
            string[] names = ["Gà nấu nấm", "Cá kho", "Bò sốt vang", "Đậu nhồi"];
            await f.SeedAsync(async db =>
            {
                foreach (var code in new[] { "TRUA", "TOI" })
                {
                    if (!await db.Shift.AnyAsync(s => s.Code == code))
                    {
                        db.Shift.Add(new Shift { Id = Guid.NewGuid(), Code = code, Name = "Ca " + code });
                    }
                }
                db.DishCategory.Add(new DishCategory { Id = cat, Code = "SWP" + k, Name = "Món chính" });
                db.Customer.Add(new Customer { Id = customer, Code = "SWP" + k, Name = "Khách SWP " + k, CIF = "SWP" + k, CustomerType = "BUSINESS", DisplayName = "SWP " + k, Status = "Active" });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = loc, CustomerId = customer, Code = "SWP-A" + k, Name = "Nhà máy A" });
                db.Contract.Add(new Contract { Id = contract, CustomerId = customer, ContractNumber = "HD-SWP" + k, Status = "Active", EffectiveFrom = new DateTime(2035, 1, 1) });
                db.ContractMeal.Add(new ContractMeal { Id = trua, ContractId = contract, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
                db.ContractMeal.Add(new ContractMeal { Id = toi, ContractId = contract, MealType = "TOI", MealName = "Suất tối", UnitPrice = 40000 });
                db.Dish.Add(new Dish { Id = rice, Code = "SWR" + k, Name = "Cơm " + k, DishCategoryId = cat, StandardCost = 3000m, Status = "Active" });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = rice, VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "NL-SWP" + k, Name = "Gà ta " + k });
                for (int i = 0; i < 4; i++)
                {
                    db.Dish.Add(new Dish { Id = dish[i], Code = $"SW{i}{k}", Name = $"{names[i]} {k}", DishCategoryId = cat, StandardCost = cost[i], Status = "Active" });
                    var recipe = new Recipe { Id = Guid.NewGuid(), DishId = dish[i], VersionNo = 1, Status = i == 3 ? "Draft" : "Locked", IsActive = true, YieldQuantity = 1 };
                    db.Recipe.Add(recipe);
                    if (i == 0)
                    {
                        db.RecipeLine.Add(new RecipeLine { Id = Guid.NewGuid(), RecipeId = recipe.Id, IngredientId = ing, Quantity = 0.15m, UomId = Guid.NewGuid(), UnitId = Guid.NewGuid() });
                    }
                    db.Menu.Add(new Model.Entity.Menu { Id = sets[i], Code = $"MS-7{i}{k}", Name = $"Menu {names[i]} {k}", VersionNo = 1, Status = "Active", MenuType = "SET", MealTypes = "TRUA,TOI" });
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = sets[i], DishId = dish[i], MealType = "TRUA", SortOrder = 0, PortionQty = 1 });
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = sets[i], DishId = rice, MealType = "TRUA", SortOrder = 1, PortionQty = 1 });
                }
                db.Menu.Add(new Model.Entity.Menu { Id = week, Code = "NU-SWP" + k, Name = "Thực đơn chung SWP", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = Monday, EffectiveTo = Monday.AddDays(6) });
                for (int day = 1; day <= 7; day++)
                {
                    foreach (var meal in new[] { "TRUA", "TOI" })
                    {
                        db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = week, DishId = dish[0], MealType = meal, SequenceNo = 1, DayOfWeek = day, SortOrder = 0, PortionQty = 1, SourceMenuId = sets[0] });
                        db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = week, DishId = rice, MealType = meal, SequenceNo = 1, DayOfWeek = day, SortOrder = 1, PortionQty = 1, SourceMenuId = sets[0] });
                    }
                }
                var pr = new PurchaseRequest { Id = Guid.NewGuid(), RequestNo = "PR-SWP" + k, RequestNumber = "PR-SWP" + k, RequestKind = "SLIP", Status = "Draft", RequiredDate = Monday.AddDays(1) };
                db.PurchaseRequest.Add(pr);
                db.PurchaseRequestLine.Add(new PurchaseRequestLine { Id = Guid.NewGuid(), PurchaseRequestId = pr.Id, IngredientId = ing, RequiredDate = Monday.AddDays(1), Quantity = 15, UomId = Guid.NewGuid(), UnitId = Guid.NewGuid() });
                await Task.CompletedTask;
            });
            var seed = new Seed(f, week, trua, toi, sets[0], sets[1], sets[2], sets[3], dish[0], dish[1], k, customer, loc);
            using var c = f.CreateAuthorizedClient();
            // 100 suất Trưa + 80 suất Tối thứ 3.
            var lines = new[] { new { mealDate = Monday.AddDays(1), contractMealId = trua, menuOptionNo = 1, quantity = 100m }, new { mealDate = Monday.AddDays(1), contractMealId = toi, menuOptionNo = 1, quantity = 80m } };
            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Order/SaveWeek", new { customerId = customer, deliveryLocationId = loc, weekStart = Monday, listCell = lines }))).Ok();
            return seed;
        }

        private static string Q(Seed s, string meal, int day, Guid set) => $"/api/MenuChangeRequest/GetCellPreview?MenuId={s.Week}&WeekStart={Monday:yyyy-MM-dd}&MealType={meal}&OptionNo=1&Day={day}&RequestedSetId={set}";

        private static async Task<LegacyResult> Swap(HttpClient c, Seed s, string meal, int day, Guid set)
            => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/MenuChangeRequest/CreateForCell", new { menuId = s.Week, weekStart = Monday, mealType = meal, optionNo = 1, day, requestedSetId = set, reasonCode = "SHORTAGE" }));

        private static Task<List<MenuLine>> CellAsync(Seed s, string meal, int day)
            => s.F.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.MenuId == s.Week && !l.IsDeleted && l.MealType == meal && l.DayOfWeek == day && (l.SequenceNo ?? 1) == 1).ToListAsync());

        [Fact]
        public async Task Swap_whole_meal_auto_approves_like_dish_change_only_that_meal_and_warns_purchase_slips()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                var pre = (await c.GetResultAsync(Q(s, "TRUA", 2, s.B))).Ok();
                pre.GetProperty("quantity").GetDecimal().Should().Be(100);
                pre.GetProperty("customers").GetInt32().Should().Be(1);
                pre.GetProperty("autoApprove").GetBoolean().Should().BeTrue("FC 32,5 %, trước giờ chốt");
                pre.GetProperty("fromSetName").GetString().Should().StartWith("Menu Gà nấu nấm");
                pre.GetProperty("toSetName").GetString().Should().StartWith("Menu Cá kho");
                pre.GetProperty("listSlip").EnumerateArray().Select(x => x.GetString()).Should().Equal("PR-SWP" + s.K);

                var sent = await Swap(c, s, "TRUA", 2, s.B);
                sent.Ok();
                sent.Message.Should().Contain("Đã đổi menu").And.Contain("tự duyệt").And.NotContain("cùng nhóm");
                var trua = await CellAsync(s, "TRUA", 2);
                trua.Should().HaveCount(2).And.OnlyContain(l => l.SourceMenuId == s.B);
                trua.Select(l => l.DishId).Should().Contain(s.DishB).And.NotContain(s.DishA);
                (await CellAsync(s, "TOI", 2)).Should().OnlyContain(l => l.SourceMenuId == s.A, "Tối cùng ngày không đổi (AC 1)");
                (await CellAsync(s, "TRUA", 3)).Should().OnlyContain(l => l.SourceMenuId == s.A, "chỉ ngày này");

                // Một yêu cầu cho cả bữa, không thành đổi món lẻ (không đè nhu cầu theo món).
                var req = await s.F.QueryAsync(db => db.MenuChangeRequest.AsNoTracking().SingleAsync(r => r.MenuId == s.Week));
                req.OriginalDishId.Should().BeNull();
                req.RequestedDishId.Should().BeNull();
                req.RequestStatus.Should().Be("Approved");

                // Suất tăng sau khi đổi (100 → 130) vẫn ăn menu mới (AC 2) – đơn ngày hiện món mới.
                var more = new[] { new { mealDate = Monday.AddDays(1), contractMealId = s.Trua, menuOptionNo = 1, quantity = 130m } };
                (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = s.Loc, weekStart = Monday, listCell = more }))).Ok();
                var day = (await c.GetResultAsync($"/api/Order/GetDay?MealDate={Monday.AddDays(1):yyyy-MM-dd}")).Ok();
                string menuText = day.GetProperty("listCustomer").EnumerateArray().SelectMany(x => x.GetProperty("listRow").EnumerateArray())
                    .Select(x => x.GetProperty("menuText").GetString() ?? string.Empty).First(t => t.Contains("Trưa"));
                string lunch = menuText.Split(" · ").First(t => t.StartsWith("Trưa"));
                lunch.Should().Contain("Cá kho").And.Contain("130").And.NotContain("Gà nấu nấm");
                menuText.Should().Contain("Tối: Menu Gà nấu nấm", "Tối giữ menu cũ");

                // Lưới tuần: ô ghi đã đổi menu; tab Đổi món có dòng menu cũ → mới; đổi lại sang chính menu đang có → báo.
                var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Monday:yyyy-MM-dd}")).Ok();
                var cell = w.GetProperty("listSetCell").EnumerateArray().Single(x => x.GetProperty("mealType").GetString() == "TRUA" && x.GetProperty("day").GetInt32() == 2);
                cell.GetProperty("swapNote").GetString().Should().Contain("Đã đổi menu").And.Contain("Cá kho");
                var changes = (await c.GetResultAsync($"/api/MenuChangeRequest/GetWeekChanges?WeekStart={Monday:yyyy-MM-dd}")).ListData.EnumerateArray().ToList();
                changes.Single().GetProperty("originalDish").GetString().Should().Contain("Gà nấu nấm");
                changes.Single().GetProperty("requestedDish").GetString().Should().Contain("Cá kho");
                (await c.GetResultAsync(Q(s, "TRUA", 2, s.B))).Fail("trùng menu đang có");
            }
        }

        [Fact]
        public async Task Swap_over_fc_goes_to_coo_missing_recipe_blocked_and_dish_mode_week_refused()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                (await c.GetResultAsync(Q(s, "TRUA", 2, s.NoRecipe))).Fail("chưa có công thức khóa");

                var pre = (await c.GetResultAsync(Q(s, "TOI", 2, s.Over))).Ok();
                pre.GetProperty("autoApprove").GetBoolean().Should().BeFalse();
                pre.GetProperty("listBlock").EnumerateArray().Select(x => x.GetString()).Should().Contain(x => x!.Contains("FC% suất"));
                var sent = await Swap(c, s, "TOI", 2, s.Over);
                sent.Ok();
                Guid reqId = sent.Data.GetProperty("request").GetProperty("id").GetGuid();
                (await CellAsync(s, "TOI", 2)).Should().OnlyContain(l => l.SourceMenuId == s.A, "chờ COO duyệt – chưa đổi");
                var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Monday:yyyy-MM-dd}")).Ok();
                w.GetProperty("listSetCell").EnumerateArray().Single(x => x.GetProperty("mealType").GetString() == "TOI" && x.GetProperty("day").GetInt32() == 2)
                    .GetProperty("swapPending").GetBoolean().Should().BeTrue();

                var approval = await s.F.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessType == "MENU_CHANGE" && a.BusinessId == reqId));
                (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", approval.Id), ("Approve", true), ("Note", "đồng ý"))).Ok();
                (await CellAsync(s, "TOI", 2)).Should().OnlyContain(l => l.SourceMenuId == s.Over);

                // Tuần kiểu Chọn từng món: không đổi cả menu.
                await s.F.SeedAsync(async db => { (await db.Menu.FirstAsync(m => m.Id == s.Week)).Note = "[Kiểu lập] MON"; });
                (await c.GetResultAsync(Q(s, "TRUA", 3, s.B))).Fail("Theo menu");
            }
        }
    }
}

using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// TDM-5 (D-224 e, TDM-QĐ17): đồ uống nhận theo NHÓM món "Đồ uống" (nhóm 1 cấp – D-102), không theo tên món.
    /// Món nhóm Đồ uống nằm chung dòng "Món ăn sáng" / "Món ăn đêm", được gợi ý ở dòng đó và không báo trùng;
    /// "Sữa chua" ở nhóm Món tráng miệng vẫn báo trùng; món tên "Sữa…" nhưng chưa chuyển nhóm cũng báo trùng như món thường.
    /// </summary>
    public class TdmDrinkGroupTests
    {
        private static readonly DateTime Week = new(2034, 10, 9);   // thứ Hai – trùng tuần của TdmWeekRulesTests.SeedAsync

        private static async Task<LegacyResult> SaveCell(HttpClient c, Guid menuId, string meal, Guid cat, int day, Guid dish, int slot = 0)
            => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Menu/SaveCell", new { menuId, mealType = meal, optionNo = 1, categoryId = cat, day, slot, dishId = dish }));

        private static List<JsonElement> Rows(JsonElement week, string meal)
            => week.GetProperty("listMeal").EnumerateArray().Single(m => m.GetProperty("mealType").GetString() == meal)
                .GetProperty("listOption")[0].GetProperty("listRow").EnumerateArray().ToList();

        private static string? Flag(JsonElement row, int day) => row.GetProperty("listCell")[day - 1].GetProperty("flag").GetString();

        [Fact]
        public async Task Drink_group_dishes_share_breakfast_row_are_suggested_and_never_flagged_duplicate()
        {
            var s = await TdmWeekRulesTests.SeedAsync();
            using (s.F)
            {
                Guid drinkCat = Guid.NewGuid(), milk = Guid.NewGuid(), yogurt = Guid.NewGuid(), milkByName = Guid.NewGuid();
                await s.F.SeedAsync(db =>
                {
                    db.DishCategory.Add(new DishCategory { Id = drinkCat, Code = "TDRK", Name = "Đồ uống" });
                    db.Dish.Add(new Dish { Id = milk, Code = "TDRK1", Name = "Sữa tươi TDM5", DishCategoryId = drinkCat, StandardCost = 3000m, Status = "Active" });
                    db.Dish.Add(new Dish { Id = yogurt, Code = "TDRK2", Name = "Sữa chua TDM5", DishCategoryId = s.Cat["Món tráng miệng"], StandardCost = 3000m, Status = "Active" });
                    db.Dish.Add(new Dish { Id = milkByName, Code = "TDRK3", Name = "Sữa hạt chưa chuyển nhóm", DishCategoryId = s.Cat["Món ăn sáng"], StandardCost = 3000m, Status = "Active" });
                    foreach (var d in new[] { milk, yogurt, milkByName })
                    {
                        db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = d, VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                    }
                    return Task.CompletedTask;
                });
                using var c = s.F.CreateAuthorizedClient();
                Guid menuId = (await c.PostFormAsync("/api/Menu/CreateWeek", ("WeekStart", Week.ToString("yyyy-MM-dd")), ("Mode", "DISH"))).Ok().GetProperty("menuId").GetGuid();
                Guid sang = s.Cat["Món ăn sáng"], dem = s.Cat["Món ăn đêm"], dessert = s.Cat["Món tráng miệng"];

                // Dòng Món ăn sáng gợi ý cả món nhóm Đồ uống.
                var sug = await c.GetResultAsync($"/api/Menu/SuggestDish?MenuId={menuId}&MealType=SANG&OptionNo=1&CategoryId={sang}&Day=1&Limit=50");
                sug.ListData.EnumerateArray().Select(x => x.GetProperty("dishId").GetGuid()).Should().Contain(milk);

                // Sữa tươi (nhóm Đồ uống) ở dòng Sáng thứ 2 – 3 và dòng Đêm thứ 2; Sữa chua tráng miệng Trưa thứ 2 – 3; Sữa hạt (nhóm Món ăn sáng) thứ 2 – 3.
                (await SaveCell(c, menuId, "SANG", sang, 1, milk)).Ok();
                (await SaveCell(c, menuId, "SANG", sang, 2, milk)).Ok();
                (await SaveCell(c, menuId, "DEM", dem, 1, milk)).Ok();
                (await SaveCell(c, menuId, "TRUA", dessert, 1, yogurt)).Ok();
                (await SaveCell(c, menuId, "TRUA", dessert, 2, yogurt)).Ok();
                (await SaveCell(c, menuId, "SANG", sang, 1, milkByName, slot: 1)).Ok();
                (await SaveCell(c, menuId, "SANG", sang, 2, milkByName, slot: 1)).Ok();

                var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                var sangRows = Rows(w, "SANG");
                sangRows.Should().HaveCount(3, "đồ uống nằm chung dòng Món ăn sáng – không thêm dòng nhóm Đồ uống");
                sangRows.Should().OnlyContain(r => r.GetProperty("categoryName").GetString() == "Món ăn sáng");
                Flag(sangRows[0], 1).Should().BeNull("sữa nhóm Đồ uống không báo trùng");
                Flag(sangRows[0], 2).Should().BeNull();
                Flag(sangRows[1], 1).Should().Be("DUPLICATE", "món tên Sữa… chưa chuyển nhóm – không còn nhận theo tên");
                Rows(w, "DEM").Should().HaveCount(2);
                Flag(Rows(w, "DEM")[0], 1).Should().BeNull();
                var dessertRow = Rows(w, "TRUA").Single(r => r.GetProperty("categoryName").GetString() == "Món tráng miệng");
                Flag(dessertRow, 1).Should().Be("DUPLICATE", "sữa chua là món ăn – vẫn báo trùng");

                // Ô Sáng thứ 2 dòng 1 đổi sang món khác: đúng dòng (không thêm dòng mới, không xóa nhầm sữa hạt).
                (await SaveCell(c, menuId, "SANG", sang, 1, s.Dishes["Món ăn sáng"][0])).Ok();
                w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                sangRows = Rows(w, "SANG");
                sangRows[0].GetProperty("listCell")[0].GetProperty("dishId").GetGuid().Should().Be(s.Dishes["Món ăn sáng"][0]);
                sangRows[1].GetProperty("listCell")[0].GetProperty("dishId").GetGuid().Should().Be(milkByName);
            }
        }

        [Fact]
        public async Task Suggest_week_fills_breakfast_with_drinks_and_milk_repeat_is_not_warned()
        {
            var s = await TdmWeekRulesTests.SeedAsync();
            using (s.F)
            {
                Guid drinkCat = Guid.NewGuid(), milk = Guid.NewGuid();
                await s.F.SeedAsync(db =>
                {
                    db.DishCategory.Add(new DishCategory { Id = drinkCat, Code = "TDRK", Name = "Đồ uống" });
                    db.Dish.Add(new Dish { Id = milk, Code = "TDRK1", Name = "A Sữa tươi TDM5", DishCategoryId = drinkCat, StandardCost = 3000m, Status = "Active" });
                    db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = milk, VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                    return Task.CompletedTask;
                });
                using var c = s.F.CreateAuthorizedClient();
                Guid menuId = (await c.PostFormAsync("/api/Menu/CreateWeek", ("WeekStart", Week.ToString("yyyy-MM-dd")), ("Mode", "DISH"))).Ok().GetProperty("menuId").GetGuid();
                (await c.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId))).Ok();
                var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                w.GetProperty("emptyCells").GetInt32().Should().Be(0);
                var sangCells = Rows(w, "SANG").SelectMany(r => r.GetProperty("listCell").EnumerateArray()).ToList();
                sangCells.Count(x => x.TryGetProperty("dishId", out var d) && d.ValueKind == JsonValueKind.String && d.GetGuid() == milk)
                    .Should().BeGreaterThan(1, "đồ uống được lặp trong tuần (miễn trùng)");
                sangCells.Should().OnlyContain(x => x.GetProperty("flag").ValueKind == JsonValueKind.Null || x.GetProperty("flag").GetString() != "DUPLICATE");
            }
        }
    }
}

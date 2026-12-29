using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

namespace AppDelicare.Tests.Production
{
    /// <summary>
    /// KHT-ALL U30 (D-230 h): tắt <c>BusinessRules:DishPortion:Enabled</c> thì tỷ lệ nở (<c>RecipeLine.YieldPercent</c>, D-230 d) KHÔNG áp –
    /// số mua, giá vốn, kế hoạch nấu y như trước khi có DLM, kể cả khi tỷ lệ nở đã khai lúc bật (bật → khai → tắt).
    /// Tính tay: cá 30 kg / 100 suất, hao nấu 25 %, hao sơ chế 20 %, 60.000 ₫/kg, 1.000 suất.
    ///   tắt: 30 ÷ 0,75 ÷ 0,8 = 50 kg / 100 suất → 500 kg; 0,5 kg × 60.000 = 30.000 ₫ / suất.
    ///   bật, nở 230: 30 ÷ 2,3 ÷ 0,8 = 16,3043 kg / 100 suất → 163,04 kg; 0,163043 × 60.000 = 9.782,6 ₫ / suất.
    /// </summary>
    public class DishPortionSwitchOffTests
    {
        private static readonly DateTime Day = new(2035, 6, 5);

        [Theory]
        [InlineData(false, false, 500, 30000)]
        [InlineData(false, true, 500, 30000)]
        [InlineData(true, false, 163.04, 9782.6)]
        [InlineData(true, true, 163.04, 9782.6)]
        public async Task Swell_ratio_applies_only_when_dish_portion_is_on(bool enabled, bool snapshot, decimal expectedKg, decimal expectedCost)
        {
            var w = await DishPortionDlmTests.SeedAsync(enabled);
            await w.F.SeedAsync(async db =>
            {
                var line = await db.RecipeLine.SingleAsync(l => l.RecipeId == w.Recipe);
                line.YieldPercent = 230;
                if (snapshot)
                {
                    // Bản khóa có SnapshotJson mang tỷ lệ nở – MRP và kế hoạch nấu đọc từ đây.
                    var recipe = await db.Recipe.SingleAsync(r => r.Id == w.Recipe);
                    recipe.SnapshotJson = JsonConvert.SerializeObject(new[] { new { line.IngredientId, line.Quantity, line.UnitId, line.WastePercent, line.ExpectedWasteRate, YieldPercent = 230m } });
                }
            });
            using var c = w.F.CreateAuthorizedClient();
            var data = (await c.GetResultAsync($"/api/MaterialRequirement/GetHorizon?FromDate={Day:yyyy-MM-dd}&Days=1")).Ok();
            var fish = data.GetProperty("listItem").EnumerateArray().Single(i => i.GetProperty("ingredientId").GetGuid() == w.Fish).GetProperty("totalRequired").GetDecimal();
            Math.Round(fish, 2).Should().Be(expectedKg, enabled ? "bật: 1.000 × 30 kg ÷ 2,3 ÷ 0,8 / 100" : "tắt: y như trước – 1.000 × 30 ÷ 0,75 ÷ 0,8 / 100");

            var (_, _, lines) = await w.F.QueryAsync(db => ProductionRules.SelectRecipeAsync(db, w.Dish, Day, enabled));
            lines.Single().YieldPercent.Should().Be(enabled ? 230m : null, "kế hoạch nấu / lệnh sản xuất dùng cùng dòng này");

            var cost = (await c.GetResultAsync($"/api/Recipe/CalculateCost?id={w.Recipe}&mealCount=1&on={Day:yyyy-MM-dd}")).Ok();
            Math.Round(cost.GetProperty("costPerMeal").GetDecimal(), 1).Should().Be(expectedCost);
        }
    }
}

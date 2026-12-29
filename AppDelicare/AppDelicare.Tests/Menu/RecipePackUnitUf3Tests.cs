using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// KIT3-E16-1 (UAT-FULL-3): "Sa tế 100 Lọ / 100 suất" (1 lọ / suất) lọt ngưỡng đơn vị đếm 0,1–10. Luật bao gói: công thức nhiều dòng, đơn vị Lọ / Chai / Gói…
    /// &gt; 0,2 / suất → cảnh báo; công thức 1 dòng (1 hộp sữa / suất) không cảnh báo. Bảng giá vốn trả cảnh báo theo dòng (công thức đã khóa vẫn thấy).
    /// </summary>
    public class RecipePackUnitUf3Tests(InMemoryApiFactory factory) : IClassFixture<InMemoryApiFactory>
    {
        private static readonly BusinessRulesOptions Rules = new();

        private static RecipePortionRules.Line L(string name, string code, decimal qty, int? precision = 0) => new(Guid.NewGuid(), name, code, code, precision, qty);

        [Fact]
        public void Pack_unit_in_multi_line_recipe_warns_above_threshold()
        {
            var sate = L("Sa tế", "LO", 100);
            var ok = L("Sa tế ít", "LO", 1);
            var fish = L("Cá basa", "kg", 8.5m, 3);
            var w = RecipePortionRules.Check([sate, ok, fish], 100, Rules);
            w.Should().ContainKey(sate.LineId).WhoseValue.Should().Be("Sa tế 1 LO / suất");
            w.Should().NotContainKey(ok.LineId).And.NotContainKey(fish.LineId);
        }

        [Fact]
        public void Single_line_recipe_sold_per_unit_is_not_a_pack_warning()
        {
            var milk = L("Sữa hộp 110ml", "HOP", 100);
            RecipePortionRules.Check([milk], 100, Rules).Should().BeEmpty();
        }

        [Fact]
        public void Count_unit_range_rule_still_applies()
        {
            var nem = L("Nem rán", "CAI", 5);
            var garlic = L("Tỏi gà", "GOI", 4400);
            var w = RecipePortionRules.Check([nem, garlic], 100, Rules);
            w.Should().ContainKey(nem.LineId).And.ContainKey(garlic.LineId);
        }

        [Fact]
        public async Task CalculateCost_returns_portion_warning_per_line()
        {
            Guid dish = Guid.NewGuid(), sate = Guid.NewGuid(), fish = Guid.NewGuid(), lo = Guid.NewGuid(), kg = Guid.NewGuid();
            await factory.SeedAsync(db =>
            {
                db.Dish.Add(new Dish { Id = dish, Code = "UF3-MON", Name = "Cá rim sa tế UF3", Status = "Active" });
                db.UnitMeasure.AddRange(new UnitMeasure { Id = lo, Code = "LO", Name = "Lọ", DecimalPrecision = 0 }, new UnitMeasure { Id = kg, Code = "kg-UF3", Name = "kg-UF3", DecimalPrecision = 3 });
                db.Ingredient.AddRange(new Ingredient { Id = sate, Code = "UF3-SATE", Name = "Sa tế UF3", BaseUnitId = lo },
                    new Ingredient { Id = fish, Code = "UF3-CA", Name = "Cá UF3", BaseUnitId = kg });
                return Task.CompletedTask;
            });
            using var c = factory.CreateAuthorizedClient();
            Guid recipe = (await c.PostFormAsync("/api/Recipe/CreateVersion", ("DishId", dish))).Ok().GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/RecipeLine/Insert", ("RecipeId", recipe), ("IngredientId", sate), ("Quantity", 100m), ("UnitId", lo))).Ok();
            (await c.PostFormAsync("/api/RecipeLine/Insert", ("RecipeId", recipe), ("IngredientId", fish), ("Quantity", 8.5m), ("UnitId", kg))).Ok();
            var cost = (await c.GetResultAsync($"/api/Recipe/CalculateCost?id={recipe}&mealCount=100")).Ok();
            var lines = cost.GetProperty("listLine").EnumerateArray().ToList();
            lines.Single(l => l.GetProperty("ingredientId").GetGuid() == sate).GetProperty("portionWarning").GetString().Should().Be("Sa tế UF3 1 Lọ / suất, thường ≤ 0,2");
            lines.Single(l => l.GetProperty("ingredientId").GetGuid() == fish).GetProperty("portionWarning").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
            (await c.PostFormAsync("/api/Recipe/Submit", ("id", recipe))).Fail("Sa tế UF3 1 Lọ / suất"); // MUA-01.2: bắt lý do
            var submit = await c.PostFormAsync("/api/Recipe/Submit", ("id", recipe), ("reason", "Lọ nhỏ"));
            submit.Code.Should().Be(200);
            submit.Message.Should().Contain("Sa tế UF3 1 Lọ / suất");
        }
    }
}

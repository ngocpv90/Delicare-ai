using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// KIT4-E08-1 (UAT-FULL-4): công thức đã khóa "Bún tươi 28.000 kg / 100 suất" (280 kg / suất – số gam bị coi là kg), "Xôi 5.500 Suất / 100 suất",
    /// "Tỏi gà 4.400 Gói / 100 suất" (công thức 1 dòng) lọt mọi luật cũ (chỉ cảnh báo đơn vị đếm). Luật mới: đơn vị đo lường có ngưỡng / suất;
    /// vượt ngưỡng × hệ số chặn → chặn gửi duyệt / duyệt (khóa) và cảnh báo ở MRP.
    /// </summary>
    public class RecipePortionBlockKit4Tests(InMemoryApiFactory factory) : IClassFixture<InMemoryApiFactory>
    {
        private static readonly BusinessRulesOptions Rules = new();

        private static RecipePortionRules.Line L(string name, string code, decimal qty, int? precision = 0) => new(Guid.NewGuid(), name, code, code, precision, qty);

        [Fact]
        public void Gram_entered_as_kg_is_blocked_normal_weight_is_not()
        {
            var bun = L("Bún tươi", "kg", 28000, 3);
            var pork = L("Thịt nạc vai", "kg", 2, 3);
            var f = RecipePortionRules.Evaluate([bun, pork], 100, Rules);
            f.Should().ContainSingle().Which.Should().Be(new RecipePortionRules.Finding(bun.LineId, "Bún tươi 280 kg / suất", true) { Over = true, Limit = "thường ≤ 1,5" });
            RecipePortionRules.Evaluate([L("Bún tươi", "KG", 28, 3)], 100, Rules).Should().BeEmpty();
        }

        [Fact]
        public void Weight_between_max_and_block_level_only_warns()
        {
            var rice = L("Gạo", "kg", 200, 3); // 2 kg / suất: > 1,5 (cảnh báo) nhưng ≤ 4,5 (không chặn)
            var f = RecipePortionRules.Evaluate([rice], 100, Rules);
            f.Should().ContainSingle().Which.Blocked.Should().BeFalse();
            RecipePortionRules.Blocking([rice], 100, Rules).Should().BeEmpty();
            RecipePortionRules.Evaluate([L("Nước dùng", "ml", 30000, 3)], 100, Rules).Should().BeEmpty("300 ml / suất là bình thường");
        }

        [Fact]
        public void Count_and_single_line_pack_units_far_above_max_are_blocked()
        {
            var xoi = L("Xôi", "SUAT", 5500);
            var pork = L("Thịt", "kg", 36, 3);
            RecipePortionRules.Blocking([xoi, pork], 100, Rules).Should().ContainSingle().Which.Message.Should().Be("Xôi 55 SUAT / suất");
            // Công thức 1 dòng: luật bao gói không áp, nhưng 44 Gói / suất vẫn vượt mức chặn đơn vị đếm (10 × 3).
            RecipePortionRules.Blocking([L("Tỏi gà", "GOI", 4400)], 100, Rules).Should().ContainSingle();
            // Món combo: 1 hộp sữa / suất trong công thức nhiều dòng → chỉ cảnh báo bao gói, không chặn.
            var milk = L("Sữa hộp", "HOP", 100);
            var combo = RecipePortionRules.Evaluate([milk, L("Bánh mì", "CAI", 100)], 100, Rules);
            combo.Should().ContainSingle(x => x.LineId == milk.LineId).Which.Blocked.Should().BeFalse();
        }

        [Fact]
        public void Block_factor_zero_disables_blocking()
        {
            var rules = new BusinessRulesOptions { RecipePortionBlockFactor = 0 };
            RecipePortionRules.Blocking([L("Bún tươi", "kg", 28000, 3)], 100, rules).Should().BeEmpty();
            RecipePortionRules.Check([L("Bún tươi", "kg", 28000, 3)], 100, rules).Should().HaveCount(1, "vẫn cảnh báo");
        }

        [Fact]
        public async Task Submit_and_approve_are_blocked_for_abnormal_portion()
        {
            Guid dish = Guid.NewGuid(), bun = Guid.NewGuid(), kg = Guid.NewGuid();
            await factory.SeedAsync(db =>
            {
                db.Dish.Add(new Dish { Id = dish, Code = "KIT4-MON", Name = "Bún chả KIT4", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG", Name = "kg", DecimalPrecision = 3 });
                db.Ingredient.Add(new Ingredient { Id = bun, Code = "KIT4-BUN", Name = "Bún tươi KIT4", BaseUnitId = kg });
                return Task.CompletedTask;
            });
            using var c = factory.CreateAuthorizedClient();
            Guid recipe = (await c.PostFormAsync("/api/Recipe/CreateVersion", ("DishId", dish))).Ok().GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/RecipeLine/Insert", ("RecipeId", recipe), ("IngredientId", bun), ("Quantity", 28000m), ("UnitId", kg))).Ok();
            var blocked = await c.PostFormAsync("/api/Recipe/Submit", ("id", recipe));
            blocked.Fail("Bún tươi KIT4 280 kg / suất");
            blocked.Message.Should().Contain("nhầm đơn vị");
            (await factory.QueryAsync(db => db.Recipe.AsNoTracking().SingleAsync(r => r.Id == recipe))).Status.Should().Be("Draft");

            var line = await factory.QueryAsync(db => db.RecipeLine.AsNoTracking().SingleAsync(l => l.RecipeId == recipe && !l.IsDeleted));
            (await c.PutFormAsync("/api/RecipeLine/Update", ("Id", line.Id), ("RecipeId", recipe), ("IngredientId", bun), ("Quantity", 28m), ("UnitId", kg))).Ok();
            (await c.PostFormAsync("/api/Recipe/Submit", ("id", recipe))).Ok();

            (await c.PostFormAsync("/api/Recipe/Approve", ("Id", recipe))).Ok();
            (await factory.QueryAsync(db => db.Recipe.AsNoTracking().SingleAsync(r => r.Id == recipe))).Status.Should().Be("Locked");
        }

        [Fact]
        public async Task Lock_of_old_approved_recipe_with_abnormal_portion_is_blocked()
        {
            Guid dish = Guid.NewGuid(), xoi = Guid.NewGuid(), suat = Guid.NewGuid(), recipe = Guid.NewGuid();
            await factory.SeedAsync(db =>
            {
                db.Dish.Add(new Dish { Id = dish, Code = "KIT4-XOI", Name = "Xôi thịt kho KIT4", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = suat, Code = "SUAT-KIT4", Name = "Suất", DecimalPrecision = 0 });
                db.Ingredient.Add(new Ingredient { Id = xoi, Code = "KIT4-XOI-NL", Name = "Xôi KIT4", BaseUnitId = suat });
                // Bản Đã duyệt (luồng cũ) có sẵn trước luật chặn.
                db.Recipe.Add(new Recipe { Id = recipe, DishId = dish, VersionNo = 1, VersionCode = "KIT4-XOI-V1", Status = "Approved", StandardOutputQty = 100 });
                db.RecipeLine.Add(new RecipeLine { Id = Guid.NewGuid(), RecipeId = recipe, IngredientId = xoi, Quantity = 5500m, UnitId = suat, UomId = suat });
                return Task.CompletedTask;
            });
            using var c = factory.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/Recipe/Lock", ("Id", recipe))).Fail("Xôi KIT4 55 Suất / suất");
            (await factory.QueryAsync(db => db.Recipe.AsNoTracking().SingleAsync(r => r.Id == recipe))).Status.Should().Be("Approved");
        }
    }
}

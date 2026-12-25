using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>MUA-01.2: công thức có dòng định lượng khác thường → gửi duyệt / áp dụng ngay / khóa bắt buộc lý do, người duyệt thấy; dòng bình thường không hỏi gì.</summary>
    public class Mua01RecipeReasonTests
    {
        private static async Task<(Guid Recipe, Guid Dish)> SeedAsync(InMemoryApiFactory f, string code, decimal sate, string status = "Draft", string? dishCode = null)
        {
            Guid dish = Guid.NewGuid(), recipe = Guid.NewGuid(), lo = Guid.NewGuid(), kg = Guid.NewGuid(), s = Guid.NewGuid(), fish = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.AddRange(new UnitMeasure { Id = lo, Code = "LO", Name = "lọ", DecimalPrecision = 0 }, new UnitMeasure { Id = kg, Code = "KG", Name = "kg", DecimalPrecision = 3 });
                db.Dish.Add(new Dish { Id = dish, Code = dishCode ?? "MON-" + code, Name = "Cá basa rim " + code, Status = "Active" });
                db.Ingredient.AddRange(new Ingredient { Id = s, Code = "SATE-" + code, Name = "Sa tế", BaseUnitId = lo }, new Ingredient { Id = fish, Code = "CA-" + code, Name = "Cá", BaseUnitId = kg });
                db.Recipe.Add(new Recipe { Id = recipe, DishId = dish, VersionNo = 1, VersionCode = code + "-V1", Status = status, StandardOutputQty = 100 });
                db.RecipeLine.AddRange(new RecipeLine { Id = Guid.NewGuid(), RecipeId = recipe, IngredientId = fish, Quantity = 12m, UnitId = kg, UomId = kg, SortOrder = 1 },
                    new RecipeLine { Id = Guid.NewGuid(), RecipeId = recipe, IngredientId = s, Quantity = sate, UnitId = lo, UomId = lo, SortOrder = 2 });
                return Task.CompletedTask;
            });
            return (recipe, dish);
        }

        private static Task<Recipe> RecipeOf(InMemoryApiFactory f, Guid id) => f.QueryAsync(db => db.Recipe.AsNoTracking().SingleAsync(r => r.Id == id));

        [Fact]
        public async Task Submit_needs_reason_and_approver_sees_it()
        {
            using var f = new InMemoryApiFactory();
            var (id, _) = await SeedAsync(f, "MUA1", 100m);
            using var c = f.CreateAuthorizedClient();
            (await c.GetResultAsync($"/api/Recipe/CheckApply?id={id}")).Ok().GetProperty("listPortionWarning")[0].GetString().Should().Be("Sa tế 1 lọ / suất, thường ≤ 0,2");
            (await c.PostFormAsync("/api/Recipe/Submit", ("id", id))).Fail("Sa tế 1 lọ / suất, thường ≤ 0,2");
            (await RecipeOf(f, id)).Status.Should().Be("Draft");
            (await c.PostFormAsync("/api/Recipe/Submit", ("id", id), ("reason", "Lọ mini 5 g, mỗi suất một lọ"))).Ok();
            (await RecipeOf(f, id)).Note.Should().Contain("Lý do định lượng khác thường: Lọ mini 5 g, mỗi suất một lọ");
            var request = await f.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessId == id));
            var summary = (await c.GetResultAsync($"/api/ApprovalRequest/GetDetail?id={request.Id}")).Ok().GetProperty("summary");
            summary.GetProperty("flags").EnumerateArray().Should().Contain(x => x.GetProperty("text").GetString()!.Contains("Sa tế 1 lọ / suất, thường ≤ 0,2"));
            summary.GetProperty("info").EnumerateArray().Should().Contain(x => x.GetProperty("value").GetString() == "Lọ mini 5 g, mỗi suất một lọ");
            (await c.PostFormAsync("/api/Recipe/Approve", ("Id", id))).Ok(); // người gửi đã ghi lý do → người duyệt không phải nhập lại
            (await RecipeOf(f, id)).Status.Should().Be("Locked");
        }

        [Fact]
        public async Task Apply_now_and_lock_need_reason()
        {
            using var f = new InMemoryApiFactory();
            var (a, _) = await SeedAsync(f, "MUA2", 100m);
            using var c = f.CreateAuthorizedClient();
            string from = f.Clock.Today.AddDays(1).ToString("yyyy-MM-dd");
            (await c.PostFormAsync("/api/Recipe/ApplyNow", ("Id", a), ("EffectiveFrom", from))).Fail("thường ≤ 0,2");
            (await c.PostFormAsync("/api/Recipe/ApplyNow", ("Id", a), ("EffectiveFrom", from), ("Reason", "Lọ mini"))).Ok();
            using var f2 = new InMemoryApiFactory();
            var (b, _) = await SeedAsync(f2, "MUA3", 100m, "Approved");
            using var c2 = f2.CreateAuthorizedClient();
            (await c2.PostFormAsync("/api/Recipe/Lock", ("Id", b))).Fail("thường ≤ 0,2");
            (await c2.PostFormAsync("/api/Recipe/Lock", ("Id", b), ("Reason", "Lọ mini"))).Ok();
        }

        [Fact]
        public async Task Normal_recipe_and_packaging_norm_are_not_asked()
        {
            using var f = new InMemoryApiFactory();
            var (a, _) = await SeedAsync(f, "MUA4", 1m); // 1 lọ / 100 suất, cá 12 kg / 100 suất
            using var c = f.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/Recipe/Submit", ("id", a))).Ok();
            using var f2 = new InMemoryApiFactory();
            var (b, _) = await SeedAsync(f2, "MUA5", 100m, dishCode: PackagingNormService.DishPrefix + "TRUA");
            using var c2 = f2.CreateAuthorizedClient();
            (await c2.PostFormAsync("/api/Recipe/Submit", ("id", b))).Ok(); // định mức bao bì: 1 hộp / suất là bình thường
        }

        [Fact]
        public void Limits_follow_the_rule_that_was_broken()
        {
            var rules = new BusinessRulesOptions();
            static RecipePortionRules.Line L(string code, decimal qty, int p = 0) => new(Guid.NewGuid(), "NL", code, code, p, qty);
            RecipePortionRules.Evaluate([L("HOP", 100)], 100, rules).Should().BeEmpty("món một dòng: 1 hộp sữa / suất");
            RecipePortionRules.Evaluate([L("CAI", 5), L("KG", 12, 3)], 100, rules).Single().Should().Match<RecipePortionRules.Finding>(x => !x.Over && x.Limit == "thường ≥ 0,1");
            RecipePortionRules.Evaluate([L("LO", 3100), L("KG", 12, 3)], 100, rules).Single().Should().Match<RecipePortionRules.Finding>(x => x.Over && x.Blocked && x.Limit == "thường ≤ 0,2");
        }
    }
}

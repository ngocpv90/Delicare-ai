using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// WH2-E15-3 (UAT-FULL-2): gửi duyệt công thức có nguyên liệu đơn vị đếm (Hũ / Cái – DecimalPrecision = 0) định lượng / suất ngoài [0,1; 10]
    /// → vẫn gửi được, thông báo cảnh báo nêu tên + số / suất; nguyên liệu kg không bị cảnh báo. KIT4-E08-1: > 10 × 3 / suất (vd 100 Hũ / suất) nay bị chặn
    /// (RecipePortionBlockKit4Tests) → ca cảnh báo dùng 15 Hũ / suất.
    /// </summary>
    public class RecipeCountUnitUf2Tests(InMemoryApiFactory factory) : IClassFixture<InMemoryApiFactory>
    {
        [Fact]
        public async Task Submit_warns_count_unit_quantity_per_portion_out_of_range()
        {
            Guid dish = Guid.NewGuid(), jelly = Guid.NewGuid(), nem = Guid.NewGuid(), rice = Guid.NewGuid(), hu = Guid.NewGuid(), cai = Guid.NewGuid(), kg = Guid.NewGuid();
            await factory.SeedAsync(db =>
            {
                db.Dish.Add(new Dish { Id = dish, Code = "UF2-MON", Name = "Món UF2", Status = "Active" });
                db.UnitMeasure.AddRange(new UnitMeasure { Id = hu, Name = "Hũ", DecimalPrecision = 0 }, new UnitMeasure { Id = cai, Name = "Cái", DecimalPrecision = 0 },
                    new UnitMeasure { Id = kg, Name = "kg-UF2", DecimalPrecision = 3 });
                db.Ingredient.AddRange(new Ingredient { Id = jelly, Code = "UF2-TH", Name = "Thạch cốc UF2", BaseUnitId = hu },
                    new Ingredient { Id = nem, Code = "UF2-NEM", Name = "Nem rán UF2", BaseUnitId = cai }, new Ingredient { Id = rice, Code = "UF2-GAO", Name = "Gạo UF2", BaseUnitId = kg });
                return Task.CompletedTask;
            });
            using var c = factory.CreateAuthorizedClient();
            Guid recipe = (await c.PostFormAsync("/api/Recipe/CreateVersion", ("DishId", dish))).Ok().GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/RecipeLine/Insert", ("RecipeId", recipe), ("IngredientId", jelly), ("Quantity", 1500m), ("UnitId", hu))).Ok();
            (await c.PostFormAsync("/api/RecipeLine/Insert", ("RecipeId", recipe), ("IngredientId", nem), ("Quantity", 5m), ("UnitId", cai))).Ok();
            (await c.PostFormAsync("/api/RecipeLine/Insert", ("RecipeId", recipe), ("IngredientId", rice), ("Quantity", 0.5m), ("UnitId", kg))).Ok();
            (await c.PostFormAsync("/api/Recipe/Submit", ("id", recipe))).Fail("Thạch cốc UF2 15 Hũ / suất"); // MUA-01.2: bắt lý do
            var r = await c.PostFormAsync("/api/Recipe/Submit", ("id", recipe), ("reason", "Đã kiểm với bếp"));
            r.Code.Should().Be(200);
            r.Message.Should().Contain("Thạch cốc UF2 15 Hũ / suất").And.Contain("Nem rán UF2 0,05 Cái / suất").And.NotContain("Gạo UF2");
        }
    }
}

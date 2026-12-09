using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Fix
{
    /// <summary>
    /// FIX-E2E-1.4 (D-163 c – cổng chặn): món "Chuẩn bị" (nhóm món gắn dây chuyền trong BusinessRules:PrepProductionLineCodes, kể cả qua nhóm cha)
    /// không bị chặn vì thiếu nhiệt độ lõi / lưu mẫu (#19); món nấu vẫn bị chặn như cũ.
    /// </summary>
    public class FixE2E14Tests
    {
        [Fact]
        public async Task Prep_dish_by_category_production_line_skips_core_temperature_and_sample_gates()
        {
            using var f = new InMemoryApiFactory();
            Guid prepLine = Guid.NewGuid(), cookLine = Guid.NewGuid(), catParent = Guid.NewGuid(), catChild = Guid.NewGuid(), catCook = Guid.NewGuid();
            Guid fruit = Guid.NewGuid(), meat = Guid.NewGuid(), order = Guid.NewGuid();
            var fruitBatch = new ProductionBatch { Id = Guid.NewGuid(), BatchNumber = "ME-PREP-1", ProductionOrderId = order, DishId = fruit, Status = "QcPending", StartDate = new DateTime(2033, 3, 1, 9, 0, 0) };
            var meatBatch = new ProductionBatch { Id = Guid.NewGuid(), BatchNumber = "ME-PREP-2", ProductionOrderId = order, DishId = meat, Status = "QcPending", StartDate = new DateTime(2033, 3, 1, 9, 0, 0) };
            await f.SeedAsync(db =>
            {
                db.ProductionLine.AddRange(new ProductionLine { Id = prepLine, Code = "DC-CHUAN-BI", Name = "Chuẩn bị", Status = "Active" },
                    new ProductionLine { Id = cookLine, Code = "DC-NAU", Name = "Nấu", Status = "Active" });
                db.DishCategory.AddRange(new DishCategory { Id = catParent, Code = "CB", Name = "Món chuẩn bị", ProductionLineId = prepLine },
                    new DishCategory { Id = catChild, Code = "CB-TC", Name = "Trái cây", ParentId = catParent },
                    new DishCategory { Id = catCook, Code = "MN", Name = "Món mặn", ProductionLineId = cookLine });
                db.Dish.AddRange(new Dish { Id = fruit, Code = "TC1", Name = "Chuối", Status = "Active", DishCategoryId = catChild },
                    new Dish { Id = meat, Code = "TM1", Name = "Thịt kho", Status = "Active", DishCategoryId = catCook });
                db.ProductionBatch.AddRange(fruitBatch, meatBatch);
                return Task.CompletedTask;
            });
            var rules = new BusinessRulesOptions { PrepProductionLineCodes = ["DC-CHUAN-BI"], ProductionRequireSampleBeforeRelease = true };

            (await f.QueryAsync(db => ProductionRules.PrepDishesAsync(db, rules, [fruit, meat]))).Should().BeEquivalentTo([fruit], "nhóm con lấy dây chuyền của nhóm cha");
            var fruitBlock = await f.QueryAsync(db => ProductionRules.SafetyBlockersAsync(db, fruitBatch, rules, needOutput: false));
            fruitBlock.Should().BeEmpty("món chuẩn bị không đo lõi, không lưu mẫu");
            var meatBlock = await f.QueryAsync(db => ProductionRules.SafetyBlockersAsync(db, meatBatch, rules, needOutput: false));
            meatBlock.Should().Contain(ConstantHelper.Message.CoreTempMissing).And.Contain(ConstantHelper.Message.SampleMissing);

            var off = new BusinessRulesOptions { PrepProductionLineCodes = [], ProductionRequireSampleBeforeRelease = true };
            (await f.QueryAsync(db => ProductionRules.SafetyBlockersAsync(db, fruitBatch, off, needOutput: false))).Should().Contain(ConstantHelper.Message.CoreTempMissing, "chưa cấu hình → như món nấu");
        }
    }
}

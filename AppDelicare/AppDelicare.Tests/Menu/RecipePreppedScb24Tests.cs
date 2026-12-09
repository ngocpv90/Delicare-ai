using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// SCB-2.4 (D-161 b, D-163 #17): dòng công thức trỏ dạng sơ chế. Bật sơ chế → không nhận mã thô cần sơ chế / mã đã nấu; giá vốn = giá mã gốc trên lượng thô
    /// tương đương (hao hụt sơ chế đo từ phiếu sơ chế, thiếu → % chuẩn mã gốc); nhu cầu: mua quy về mã gốc, xuất Prep FULL giữ mã sơ chế;
    /// giá thành mẻ cộng hàng kho bảo quản cấp, trừ hàng dư nhận lại.
    /// </summary>
    public class RecipePreppedScb24Tests
    {
        private static readonly DateTime Today = new(2034, 11, 20);

        private sealed record Ids(Guid Dish, Guid Kg, Guid Raw, Guid Prepped, Guid Cooked);

        private static async Task<Ids> SeedAsync(InMemoryApiFactory f, bool measured)
        {
            Guid dish = Guid.NewGuid(), kg = Guid.NewGuid(), raw = Guid.NewGuid(), prepped = Guid.NewGuid(), cooked = Guid.NewGuid(), sup = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Dish.Add(new Dish { Id = dish, Code = "MON-S24", Name = "Gà rang S24", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-S24", Name = "kg" });
                db.Ingredient.AddRange(
                    new Ingredient { Id = raw, Code = "GA-S24", Name = "Gà S24", BaseUnitId = kg, ProcessState = "RAW", RequiresPrep = true, StandardWastePercent = 10m, Status = "Active" },
                    new Ingredient { Id = prepped, Code = "GA-S24-SC", Name = "Gà S24 (sơ chế)", BaseUnitId = kg, ProcessState = "PREPPED", SourceIngredientId = raw, Status = "Active" },
                    new Ingredient { Id = cooked, Code = "GA-S24-DN", Name = "Gà S24 (đã nấu)", BaseUnitId = kg, ProcessState = "COOKED", SourceIngredientId = raw, Status = "Active" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "NCC-S24", Name = "NCC S24" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = sup, IngredientId = raw, UnitPrice = 100_000m, PurchaseUomId = kg, IsPreferred = true });
                if (measured)
                {
                    // 2 phiếu sơ chế đã ghi sổ: (60 → 50) + (40 → 30) = 100 → 80 → hao hụt đo 20 %.
                    db.PrepOrder.AddRange(
                        new PrepOrder { Id = Guid.NewGuid(), PrepOrderNumber = "SC-S24-1", PrepDate = Today.AddDays(-3), IngredientId = raw, PreppedIngredientId = prepped, Status = PrepOrderStatus.Posted, InputQuantity = 60m, OutputQuantity = 50m },
                        new PrepOrder { Id = Guid.NewGuid(), PrepOrderNumber = "SC-S24-2", PrepDate = Today.AddDays(-1), IngredientId = raw, PreppedIngredientId = prepped, Status = PrepOrderStatus.Posted, InputQuantity = 40m, OutputQuantity = 30m },
                        new PrepOrder { Id = Guid.NewGuid(), PrepOrderNumber = "SC-S24-3", PrepDate = Today.AddDays(-2), IngredientId = raw, PreppedIngredientId = prepped, Status = PrepOrderStatus.Draft, InputQuantity = 10m, OutputQuantity = 1m });
                }
                return Task.CompletedTask;
            });
            return new Ids(dish, kg, raw, prepped, cooked);
        }

        private static Task<LegacyResult> AddLine(HttpClient c, Guid recipe, Guid ingredient, decimal qty, Guid unit, int seq)
            => c.PostFormAsync("/api/RecipeLine/Insert", ("RecipeId", recipe), ("IngredientId", ingredient), ("Quantity", qty), ("UnitId", unit), ("SequenceNo", seq));

        [Fact]
        public async Task Prep_on_recipe_line_must_be_prepped_and_cost_uses_root_price_with_measured_loss()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            f.Settings["BusinessRules:Prep:Mode"] = "FULL";
            var x = await SeedAsync(f, measured: true);
            using var c = f.CreateAuthorizedClient();
            Guid r = (await c.PostFormAsync("/api/Recipe/CreateVersion", ("DishId", x.Dish))).Ok().GetProperty("id").GetGuid();

            (await AddLine(c, r, x.Raw, 8m, x.Kg, 1)).Fail("cần sơ chế");
            (await AddLine(c, r, x.Cooked, 8m, x.Kg, 1)).Fail("thành phẩm đã nấu");
            (await AddLine(c, r, x.Prepped, 8m, x.Kg, 1)).Ok();

            // 8 kg sơ chế / 100 suất ÷ (1 − 20 % đo) = 10 kg gà thô × 100 000 = 1 000 000 → 10 000 / suất.
            var cost = (await c.GetResultAsync($"/api/Recipe/CalculateCost?id={r}&mealCount=100")).Ok();
            var line = cost.GetProperty("listLine").EnumerateArray().Single();
            line.GetProperty("priceIngredientId").GetGuid().Should().Be(x.Raw, "giá theo mã gốc (thô)");
            line.GetProperty("prepWasteSource").GetString().Should().Be("MEASURED");
            line.GetProperty("prepWastePercent").GetDecimal().Should().Be(20m);
            line.GetProperty("grossQuantity").GetDecimal().Should().Be(10m);
            cost.GetProperty("costPerMeal").GetDecimal().Should().Be(10_000m);
            cost.GetProperty("complete").GetBoolean().Should().BeTrue("mã sơ chế không cần giá NCC riêng");

            // Quy đổi nhu cầu dùng chung: mua quy về mã gốc; xuất Prep FULL giữ mã sơ chế (không áp % sơ chế).
            var rules = f.Services.GetRequiredService<IOptions<BusinessRulesOptions>>().Value;
            var forms = await f.QueryAsync(db => PrepDemandRules.LoadAsync(db, [x.Prepped, x.Raw], rules, Today));
            forms.Keys.Should().BeEquivalentTo([x.Prepped]);
            forms[x.Prepped].MeasuredLossPct.Should().Be(20m, "phiếu Nháp không tính");
            PrepDemandRules.Need(x.Prepped, 8m, 5m, 20m, null, forms, rollToRoot: true).Should().Be((x.Raw, 12.5m), "8 ÷ 0,8 chế biến = 10 sơ chế ÷ 0,8 đo = 12,5 thô (bỏ 5 % của dòng)");
            PrepDemandRules.Need(x.Prepped, 8m, 5m, 20m, null, forms, rollToRoot: false).Should().Be((x.Prepped, 10m));
            PrepDemandRules.IssueRollsToRoot(rules).Should().BeFalse("FULL xuất lô sơ chế");
            PrepDemandRules.Need(x.Raw, 9m, 10m, null, null, forms, rollToRoot: true).Should().Be((x.Raw, 10m), "mã thường giữ cách tính cũ");
        }

        [Fact]
        public async Task Prep_off_prepped_line_falls_back_to_line_then_root_percent_and_raw_line_allowed()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var x = await SeedAsync(f, measured: true);
            using var c = f.CreateAuthorizedClient();
            Guid r = (await c.PostFormAsync("/api/Recipe/CreateVersion", ("DishId", x.Dish))).Ok().GetProperty("id").GetGuid();
            (await AddLine(c, r, x.Raw, 9m, x.Kg, 1)).Ok(); // tắt sơ chế → chạy như cũ
            (await AddLine(c, r, x.Cooked, 1m, x.Kg, 2)).Fail("thành phẩm đã nấu");
            (await AddLine(c, r, x.Prepped, 9m, x.Kg, 2)).Ok();

            // Tắt sơ chế: không dùng số đo → % chuẩn mã gốc 10 %: 9 ÷ 0,9 = 10 kg thô × 100 000 cho mỗi dòng.
            var cost = (await c.GetResultAsync($"/api/Recipe/CalculateCost?id={r}&mealCount=100")).Ok();
            var lines = cost.GetProperty("listLine").EnumerateArray().ToList();
            lines.Should().OnlyContain(l => l.GetProperty("grossQuantity").GetDecimal() == 10m);
            lines.Single(l => l.GetProperty("ingredientId").GetGuid() == x.Prepped).GetProperty("prepWasteSource").GetString().Should().Be("INGREDIENT");
            cost.GetProperty("costPerMeal").GetDecimal().Should().Be(20_000m);
            var rules = f.Services.GetRequiredService<IOptions<BusinessRulesOptions>>().Value;
            PrepDemandRules.IssueRollsToRoot(rules).Should().BeTrue("tắt / chỉ đo → Kho xuất hàng thô");
        }

        [Fact]
        public async Task Actual_cost_adds_kitchen_supply_and_subtracts_leftover_returned()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(15);
            Guid order = Guid.NewGuid(), batch = Guid.NewGuid(), ing = Guid.NewGuid(), wh = Guid.NewGuid(), kg = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.ProductionOrder.Add(new ProductionOrder { Id = order, ProductionOrderNumber = "LSX-S24", ProductionPlanId = Guid.NewGuid(), DishId = Guid.NewGuid(), RecipeId = Guid.NewGuid(), PlannedQty = 100, PlannedStartDate = Today, Status = "InProgress" });
                db.ProductionBatch.Add(new ProductionBatch { Id = batch, BatchNumber = "ME-S24", ProductionOrderId = order, DishId = Guid.NewGuid(), RecipeId = Guid.NewGuid(), Status = ProductionBatchStatus.Passed, StartDate = Today, PlannedQuantity = 100 });
                db.InventoryTransaction.AddRange(
                    new InventoryTransaction { Id = Guid.NewGuid(), TransactionNumber = "GD-S24-1", TransactionType = "ISSUE", WarehouseId = wh, IngredientId = ing, UnitId = kg, QuantityOut = 2m, UnitCost = 50_000m, ReferenceType = InventoryReferenceType.KitchenSupply, ReferenceId = batch, TransactionDate = Today },
                    new InventoryTransaction { Id = Guid.NewGuid(), TransactionNumber = "GD-S24-2", TransactionType = "RETURN", WarehouseId = wh, IngredientId = ing, UnitId = kg, QuantityIn = 1m, UnitCost = 40_000m, ReferenceType = InventoryReferenceType.KitchenReturn, ReferenceId = batch, TransactionDate = Today },
                    new InventoryTransaction { Id = Guid.NewGuid(), TransactionNumber = "GD-S24-3", TransactionType = "RECEIPT", WarehouseId = wh, IngredientId = ing, UnitId = kg, QuantityIn = 0.5m, UnitCost = 20_000m, ReferenceType = InventoryReferenceType.KitchenLeftover, ReferenceId = batch, TransactionDate = Today });
                return Task.CompletedTask;
            });
            var rules = f.Services.GetRequiredService<IOptions<BusinessRulesOptions>>().Value;
            var (batches, _) = await f.QueryAsync(async db => await CostingRules.ComputeAsync(db, await db.ProductionOrder.FindAsync(order) ?? throw new InvalidOperationException(), rules));
            // 2 × 50 000 − 1 × 40 000 − 0,5 × 20 000 = 50 000.
            batches.Single().Cost.MaterialCost.Should().Be(50_000m);
        }
    }
}

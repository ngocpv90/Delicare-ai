using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Production
{
    /// <summary>
    /// PERF-WASTE-1: <see cref="ProductionRules.MaterialsManyAsync"/> nạp chung cho nhiều mẻ (nhiều lệnh, nhiều ngày) phải cho đúng số như tính lẻ từng mẻ –
    /// phiếu xuất ca chia theo suất trong lệnh, phiếu riêng của mẻ (Ghi chú chứa số mẻ) chỉ tính cho mẻ đó, không lẫn phiếu giữa các lệnh.
    /// </summary>
    public class PerfWaste1MaterialsManyTests
    {
        private static readonly DateTime Day = new(2034, 11, 20);

        [Fact]
        public async Task Many_batches_in_one_call_match_single_batch_results()
        {
            using var f = new InMemoryApiFactory();
            Guid kg = Guid.NewGuid(), rice = Guid.NewGuid(), egg = Guid.NewGuid(), dishA = Guid.NewGuid(), dishB = Guid.NewGuid(), recA = Guid.NewGuid(), recB = Guid.NewGuid();
            Guid oA = Guid.NewGuid(), oB = Guid.NewGuid(), a1 = Guid.NewGuid(), a2 = Guid.NewGuid(), a3 = Guid.NewGuid(), b1 = Guid.NewGuid();
            Guid shiftIssue = Guid.NewGuid(), ownIssue = Guid.NewGuid(), issueB = Guid.NewGuid(), wh = Guid.NewGuid();
            string snapA = $"[{{\"IngredientId\":\"{rice}\",\"Quantity\":10,\"UnitId\":\"{kg}\",\"WastePercent\":0}}]";
            string snapB = $"[{{\"IngredientId\":\"{rice}\",\"Quantity\":5,\"UnitId\":\"{kg}\",\"WastePercent\":0}},{{\"IngredientId\":\"{egg}\",\"Quantity\":2,\"UnitId\":\"{kg}\",\"WastePercent\":10}}]";
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "KHO-PW", Name = "Kho PW", WarehouseType = "DRY", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-PW", Name = "kg", DecimalPrecision = 3 });
                db.Ingredient.Add(new Ingredient { Id = rice, Code = "GAO-PW", Name = "Gạo PW", BaseUnitId = kg, ProcessState = "RAW", Status = "Active", StandardWastePercent = 0 });
                db.Ingredient.Add(new Ingredient { Id = egg, Code = "TRUNG-PW", Name = "Trứng PW", BaseUnitId = kg, ProcessState = "RAW", Status = "Active", StandardWastePercent = 5 });
                db.Dish.Add(new Dish { Id = dishA, Code = "MON-PWA", Name = "Cơm PW" });
                db.Dish.Add(new Dish { Id = dishB, Code = "MON-PWB", Name = "Cơm trứng PW" });
                db.Recipe.Add(new Recipe { Id = recA, DishId = dishA, VersionNo = 1, Status = "Locked", StandardOutputQty = 100 });
                db.Recipe.Add(new Recipe { Id = recB, DishId = dishB, VersionNo = 1, Status = "Locked", StandardOutputQty = 50 });
                db.ProductionOrder.Add(new ProductionOrder { Id = oA, ProductionOrderNumber = "LS-PW-A", DishId = dishA, RecipeId = recA, PlannedQty = 250, PlannedStartDate = Day, Status = "InProgress", RecipeSnapshotJson = snapA });
                db.ProductionOrder.Add(new ProductionOrder { Id = oB, ProductionOrderNumber = "LS-PW-B", DishId = dishB, RecipeId = recB, PlannedQty = 80, PlannedStartDate = Day.AddDays(1), Status = "InProgress", RecipeSnapshotJson = snapB });
                db.ProductionBatch.Add(new ProductionBatch { Id = a1, BatchNumber = "ME-PW-01", ProductionOrderId = oA, DishId = dishA, RecipeId = recA, Status = ProductionBatchStatus.Planned, PlannedQuantity = 100 });
                db.ProductionBatch.Add(new ProductionBatch { Id = a2, BatchNumber = "ME-PW-02", ProductionOrderId = oA, DishId = dishA, RecipeId = recA, Status = ProductionBatchStatus.Cooking, PlannedQuantity = 100 });
                db.ProductionBatch.Add(new ProductionBatch { Id = a3, BatchNumber = "ME-PW-03", ProductionOrderId = oA, DishId = dishA, RecipeId = recA, Status = ProductionBatchStatus.Planned, PlannedQuantity = 50 });
                db.ProductionBatch.Add(new ProductionBatch { Id = b1, BatchNumber = "ME-PW-04", ProductionOrderId = oB, DishId = dishB, RecipeId = recB, Status = ProductionBatchStatus.Planned, PlannedQuantity = 80 });
                // Lệnh A: phiếu xuất ca 25 kg (chia 100/100/50) + phiếu riêng mẻ 02 thêm 3 kg; lệnh B: phiếu riêng 9 kg gạo + 4 kg trứng.
                db.MaterialIssue.Add(new MaterialIssue { Id = shiftIssue, IssueNumber = "PX-PW-1", ProductionOrderId = oA, WarehouseId = wh, IssueDate = Day, Status = MaterialIssueStatus.Issued, IssueKind = MaterialIssueKind.Shift, Note = "Phiếu xuất ca – lệnh LS-PW-A" });
                db.MaterialIssue.Add(new MaterialIssue { Id = ownIssue, IssueNumber = "PX-PW-2", ProductionOrderId = oA, WarehouseId = wh, IssueDate = Day, Status = MaterialIssueStatus.Issued, Note = "Xuất bổ sung mẻ me-pw-02" });
                db.MaterialIssue.Add(new MaterialIssue { Id = issueB, IssueNumber = "PX-PW-3", ProductionOrderId = oB, WarehouseId = wh, IssueDate = Day.AddDays(1), Status = MaterialIssueStatus.Issued, Note = "Xuất mẻ ME-PW-04" });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = shiftIssue, IngredientId = rice, Quantity = 25m, UnitId = kg, UomId = kg });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = ownIssue, IngredientId = rice, Quantity = 3m, UnitId = kg, UomId = kg });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issueB, IngredientId = rice, Quantity = 9m, UnitId = kg, UomId = kg });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issueB, IngredientId = egg, Quantity = 4m, UnitId = kg, UomId = kg });
                await Task.CompletedTask;
            });
            var rules = new BusinessRulesOptions();

            var many = await f.QueryAsync(async db =>
            {
                var orders = db.ProductionOrder.Where(o => o.Id == oA || o.Id == oB).ToDictionary(o => o.Id);
                var batches = db.ProductionBatch.Where(b => b.ProductionOrderId == oA || b.ProductionOrderId == oB).ToList();
                return await ProductionRules.MaterialsManyAsync(db, [.. batches.Select(b => (orders[b.ProductionOrderId], b))], rules);
            });
            many.Keys.Should().BeEquivalentTo([a1, a2, a3, b1]);

            foreach (var id in new[] { a1, a2, a3, b1 })
            {
                var single = await f.QueryAsync(async db =>
                {
                    var b = db.ProductionBatch.Single(x => x.Id == id);
                    var o = db.ProductionOrder.Single(x => x.Id == b.ProductionOrderId);
                    return await ProductionRules.MaterialsAsync(db, o, b, rules);
                });
                many[id].Should().BeEquivalentTo(single, o => o.WithStrictOrdering(), "mẻ {0} tính chung phải bằng tính lẻ", id);
            }

            decimal Issued(Guid b, Guid ing) => many[b].Single(m => m.IngredientId == ing).IssuedQuantity;
            Issued(a1, rice).Should().Be(10m, "phiếu ca 25 kg × 100/250");
            Issued(a2, rice).Should().Be(13m, "phần ca 10 kg + phiếu riêng mẻ 02 (Ghi chú chữ thường vẫn khớp) 3 kg");
            Issued(a3, rice).Should().Be(5m, "phiếu ca × 50/250");
            Issued(b1, rice).Should().Be(9m, "lệnh B không nhận phiếu của lệnh A");
            Issued(b1, egg).Should().Be(4m);
            many[b1].Single(m => m.IngredientId == rice).RequiredQuantity.Should().Be(8m, "5 kg / 50 suất × 80 suất");
            many[a1].Single().RequiredQuantity.Should().Be(10m, "10 kg / 100 suất × 100 suất");
        }

        [Fact]
        public async Task Empty_list_returns_empty()
            => (await new InMemoryApiFactory().QueryAsync(db => ProductionRules.MaterialsManyAsync(db, [], new BusinessRulesOptions()))).Should().BeEmpty();
    }
}

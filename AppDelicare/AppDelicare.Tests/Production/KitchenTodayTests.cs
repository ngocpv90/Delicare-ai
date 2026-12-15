using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Production
{
    /// <summary>
    /// SCB-2.3 / 2.4b (D-161 e, D-162 g, D-164 e): Bếp hôm nay – bếp cân nhận hàng cho mẻ (điểm D: thẻ [NHAN:]/[RD:] ở dòng phiếu xuất, lệch quá ngưỡng cảnh báo,
    /// hao hụt rã đông vào số liệu hao hụt khâu Rã đông), khai dư cuối mẻ (nhật ký → việc Nhận dư của kho bảo quản điền sẵn số khai), không có dư → đóng việc ngay,
    /// tiến độ 4 bước theo mẻ.
    /// </summary>
    public class KitchenTodayTests
    {
        private static readonly DateTime Today = new(2034, 12, 6);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private sealed record Ids(Guid Shift, Guid Kitchen, Guid Prepped, Guid Frozen, Guid Planned, Guid Finished, Guid Finished2, Guid LinePrepped, Guid LineFrozen);

        private static async Task<Ids> SeedAsync(InMemoryApiFactory f)
        {
            Guid kitchen = Guid.NewGuid(), main = Guid.NewGuid(), kg = Guid.NewGuid(), prepped = Guid.NewGuid(), frozen = Guid.NewGuid(), sup = Guid.NewGuid(), lotF = Guid.NewGuid();
            Guid dish = Guid.NewGuid(), shift = Guid.NewGuid(), plan = Guid.NewGuid(), o1 = Guid.NewGuid(), o2 = Guid.NewGuid();
            Guid planned = Guid.NewGuid(), finished = Guid.NewGuid(), finished2 = Guid.NewGuid(), i1 = Guid.NewGuid(), i2 = Guid.NewGuid();
            Guid lineP = Guid.NewGuid(), lineF = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = kitchen, Code = "BQ-KT", Name = "Kho bảo quản KT", WarehouseType = "KITCHEN", Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = main, Code = "KC-KT", Name = "Kho chính KT", WarehouseType = "DRY", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-KT", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "NCC-KT", Name = "NCC đông lạnh KT" });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "SUON-KT-SC", Name = "Sườn KT (sơ chế)", BaseUnitId = kg, ProcessState = "PREPPED", StorageType = "CHILLED", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = frozen, Code = "SUON-KT-DL", Name = "Sườn non đông lạnh KT", BaseUnitId = kg, ProcessState = "RAW", StorageType = "FROZEN", Status = "Active" });
                db.MaterialLot.Add(new MaterialLot { Id = lotF, IngredientId = frozen, SupplierId = sup, LotNumber = "LO-KT-DL", LotNo = "LO-KT-DL", ExpiryDate = Today.AddDays(90), ReceivedDate = Today.AddDays(-3), QcStatus = "DAT", QualityStatus = "DAT", Status = "Available" });
                db.Dish.Add(new Dish { Id = dish, Code = "MON-KT", Name = "Sườn ram KT" });
                db.Shift.Add(new Shift { Id = shift, Code = "TRUA", Name = "Ca trưa KT", Status = "Active" });
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, ProductionDate = Today, Status = "Released" });
                db.ProductionOrder.Add(new ProductionOrder { Id = o1, ProductionOrderNumber = "LSX-KT-1", ProductionPlanId = plan, DishId = dish, RecipeId = Guid.NewGuid(), ShiftId = shift, PlannedQty = 100, PlannedStartDate = Today, Status = "Released" });
                db.ProductionOrder.Add(new ProductionOrder { Id = o2, ProductionOrderNumber = "LSX-KT-2", ProductionPlanId = plan, DishId = dish, RecipeId = Guid.NewGuid(), ShiftId = shift, PlannedQty = 100, PlannedStartDate = Today, Status = "InProgress" });
                db.ProductionBatch.Add(new ProductionBatch { Id = planned, BatchNumber = "ME-KT-1", ProductionOrderId = o1, DishId = dish, RecipeId = Guid.NewGuid(), Status = ProductionBatchStatus.Planned, StartDate = Today.AddHours(9), PlannedQuantity = 100 });
                db.ProductionBatch.Add(new ProductionBatch { Id = finished, BatchNumber = "ME-KT-2", ProductionOrderId = o2, DishId = dish, RecipeId = Guid.NewGuid(), Status = ProductionBatchStatus.Passed, StartDate = Today.AddHours(7), EndTime = Today.AddHours(9), PlannedQuantity = 60 });
                db.ProductionBatch.Add(new ProductionBatch { Id = finished2, BatchNumber = "ME-KT-3", ProductionOrderId = o2, DishId = dish, RecipeId = Guid.NewGuid(), Status = ProductionBatchStatus.QcPending, StartDate = Today.AddHours(8), EndTime = Today.AddHours(10), PlannedQuantity = 40 });
                db.MaterialIssue.Add(new MaterialIssue { Id = i1, IssueNumber = "PX-KT-1", ProductionOrderId = o1, WarehouseId = main, IssueDate = Today, Status = MaterialIssueStatus.Issued, Note = "Xuất cho mẻ ME-KT-1" });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = lineP, MaterialIssueId = i1, IngredientId = prepped, Quantity = 42.5m, UnitId = kg, UomId = kg, Note = "[LO_OK]" });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = lineF, MaterialIssueId = i1, IngredientId = frozen, Quantity = 18m, UnitId = kg, UomId = kg, MaterialLotId = lotF, LotId = lotF });
                db.MaterialIssue.Add(new MaterialIssue { Id = i2, IssueNumber = "PX-KT-2", ProductionOrderId = o2, WarehouseId = main, IssueDate = Today, Status = MaterialIssueStatus.Issued, Note = "Xuất cho mẻ ME-KT-2" });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = i2, IngredientId = prepped, Quantity = 20m, UnitId = kg, UomId = kg });
                await Task.CompletedTask;
            });
            return new Ids(shift, kitchen, prepped, frozen, planned, finished, finished2, lineP, lineF);
        }

        [Fact]
        public async Task Receive_weigh_is_off_by_default()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(8);
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();
            (await PostJson(c, "/api/ProductionBatch/KitchenReceive", new { productionBatchId = x.Planned, listLine = new[] { new { materialIssueLineId = x.LinePrepped, receivedQuantity = 42.5m } } }))
                .Fail("Chưa bật bước bếp cân nhận hàng");
            var today = (await c.GetResultAsync($"/api/ProductionBatch/GetKitchenToday?ProductionDate={Today:yyyy-MM-dd}&ShiftId={x.Shift}")).Ok();
            today.GetProperty("receiveWeigh").GetBoolean().Should().BeFalse();
        }

        [Fact]
        public async Task Kitchen_weighs_received_goods_thaw_loss_and_deviation_warning()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(8);
            f.Settings["BusinessRules:Prep:KitchenReceiveWeigh"] = "true";
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();

            var recv = (await c.GetResultAsync($"/api/ProductionBatch/GetKitchenReceive?id={x.Planned}")).Ok();
            var lines = recv.GetProperty("listLine").EnumerateArray().ToList();
            lines.Should().HaveCount(2);
            lines.Single(l => l.GetProperty("ingredientId").GetGuid() == x.Frozen).GetProperty("frozen").GetBoolean().Should().BeTrue("hàng FROZEN có ô sau rã đông");
            lines.Should().OnlyContain(l => l.GetProperty("receivedQuantity").ValueKind == System.Text.Json.JsonValueKind.Null);
            recv.GetProperty("listIssueNumber").EnumerateArray().Select(v => v.GetString()).Should().Equal("PX-KT-1");

            // Dòng của mẻ khác / sau rã đông lớn hơn số nhận → từ chối.
            (await PostJson(c, "/api/ProductionBatch/KitchenReceive", new { productionBatchId = x.Finished, listLine = new[] { new { materialIssueLineId = x.LinePrepped, receivedQuantity = 42.5m } } }))
                .Fail("không thuộc mẻ");
            (await PostJson(c, "/api/ProductionBatch/KitchenReceive", new { productionBatchId = x.Planned, listLine = new object[] { new { materialIssueLineId = x.LineFrozen, receivedQuantity = 17.4m, thawedQuantity = 18m } } }))
                .Fail("sau rã đông");

            // Sườn sơ chế đúng số; sườn đông lạnh 18 → bếp cân 17,4 (−3,3 % > 2 %) → sau rã đông 16,5.
            var ok = (await PostJson(c, "/api/ProductionBatch/KitchenReceive", new
            {
                productionBatchId = x.Planned,
                listLine = new object[]
                {
                    new { materialIssueLineId = x.LinePrepped, receivedQuantity = 42.5m },
                    new { materialIssueLineId = x.LineFrozen, receivedQuantity = 17.4m, thawedQuantity = 16.5m },
                },
            })).Ok();
            ok.GetProperty("lines").GetInt32().Should().Be(2);
            ok.GetProperty("deviations").GetInt32().Should().Be(1);
            ok.GetProperty("listWarning")[0].GetString().Should().Contain("Sườn non đông lạnh KT").And.Contain("-3,3%");
            // GAP-COL-1: kg bếp cân / sau rã đông ở cột, không ghi thẻ vào ghi chú.
            var rows = await f.QueryAsync(db => db.MaterialIssueLine.AsNoTracking().Where(l => l.Id == x.LinePrepped || l.Id == x.LineFrozen).ToDictionaryAsync(l => l.Id));
            (rows[x.LinePrepped].ReceivedQuantity, rows[x.LinePrepped].ThawedQuantity, rows[x.LinePrepped].Note).Should().Be((42.5m, (decimal?)null, "[LO_OK]"), "ghi chú cũ giữ nguyên");
            (rows[x.LineFrozen].ReceivedQuantity, rows[x.LineFrozen].ThawedQuantity, rows[x.LineFrozen].Note).Should().Be((17.4m, 16.5m, (string?)null));
            (await f.QueryAsync(db => db.MaterialIssueLine.AsNoTracking().Where(l => l.Id == x.LineFrozen).Select(l => l.Quantity).SingleAsync())).Should().Be(18m, "số Kho xuất giữ nguyên");

            // Cân lại thay thẻ cũ.
            (await PostJson(c, "/api/ProductionBatch/KitchenReceive", new { productionBatchId = x.Planned, listLine = new object[] { new { materialIssueLineId = x.LineFrozen, receivedQuantity = 18m, thawedQuantity = 16.2m } } })).Ok()
                .GetProperty("deviations").GetInt32().Should().Be(0);
            recv = (await c.GetResultAsync($"/api/ProductionBatch/GetKitchenReceive?id={x.Planned}")).Ok();
            var fz = recv.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == x.Frozen);
            fz.GetProperty("receivedQuantity").GetDecimal().Should().Be(18m);
            fz.GetProperty("thawedQuantity").GetDecimal().Should().Be(16.2m);

            // Hao hụt rã đông: (18 − 16,2) ÷ 18 = 10 % – mẫu khâu Rã đông theo NCC của lô.
            var thaw = await f.QueryAsync(db => WasteStats.ThawRowsAsync(db, Today, Today.AddDays(1)));
            thaw.Should().ContainSingle();
            thaw[0].Value.Should().Be(10m);
            var samples = await f.QueryAsync(db => WasteStats.SamplesAsync(db, Today, Today.AddDays(1)));
            samples.Where(s => s.Stage == WasteStandardStatus.Thaw).Should().HaveCount(2, "1 mẫu theo NCC + 1 mẫu chung");

            // Tiến độ: 2/2 dòng đã cân, không lệch.
            var today = (await c.GetResultAsync($"/api/ProductionBatch/GetKitchenToday?ProductionDate={Today:yyyy-MM-dd}&ShiftId={x.Shift}")).Ok();
            today.GetProperty("receiveWeigh").GetBoolean().Should().BeTrue();
            var step = today.GetProperty("listStep").EnumerateArray().Single(s => s.GetProperty("productionBatchId").GetGuid() == x.Planned);
            step.GetProperty("issueLines").GetInt32().Should().Be(2);
            step.GetProperty("linesReceived").GetInt32().Should().Be(2);
            step.GetProperty("linesDeviation").GetInt32().Should().Be(0);
            today.GetProperty("board").GetProperty("listBatch").GetArrayLength().Should().Be(3);
        }

        /// <summary>KSTORE3-E17-1 (UAT-FULL-3): bếp khai thành phẩm dư cho nguyên liệu THÔ (6 kg cơm từ Gạo) → kho bảo quản có dòng thành phẩm điền sẵn số khai
        /// (trước đây chỉ dựng dòng cho hàng sơ chế → dòng khai bị bỏ, số dư mất); nguyên liệu thô không khai thì không có dòng thành phẩm.</summary>
        [Fact]
        public async Task Cooked_leftover_declared_for_raw_ingredient_reaches_kitchen_store()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(11);
            f.Settings["BusinessRules:KitchenStore:Enabled"] = "true";
            f.Settings["BusinessRules:Leftover:Enabled"] = "true";
            var x = await SeedAsync(f);
            Guid rice = Guid.NewGuid(), kg = await f.QueryAsync(db => db.UnitMeasure.AsNoTracking().Where(u => u.Code == "KG-KT").Select(u => u.Id).SingleAsync());
            Guid issue2 = await f.QueryAsync(db => db.MaterialIssue.AsNoTracking().Where(i => i.IssueNumber == "PX-KT-2").Select(i => i.Id).SingleAsync());
            await f.SeedAsync(db =>
            {
                db.Ingredient.Add(new Ingredient { Id = rice, Code = "GAO-KT", Name = "Gạo KT", BaseUnitId = kg, ProcessState = "RAW", StorageType = "DRY", Status = "Active" });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issue2, IngredientId = rice, Quantity = 30m, UnitId = kg, UomId = kg });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issue2, IngredientId = x.Frozen, Quantity = 5m, UnitId = kg, UomId = kg });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            (await PostJson(c, "/api/ProductionBatch/DeclareLeftover", new
            {
                productionBatchId = x.Finished,
                listLine = new object[] { new { ingredientId = rice, kind = "COOKED", quantity = 6m, unopened = false } },
            })).Ok();
            var ks = (await c.GetResultAsync("/api/KitchenStore/GetToday")).Ok();
            var lines = ks.GetProperty("listReturn").EnumerateArray().SelectMany(r => r.GetProperty("listBatch").EnumerateArray())
                .Single(b => b.GetProperty("productionBatchId").GetGuid() == x.Finished).GetProperty("listLine").EnumerateArray().ToList();
            var cooked = lines.Where(l => l.GetProperty("kind").GetString() == "COOKED").ToList();
            cooked.Single(l => l.GetProperty("ingredientId").GetGuid() == rice).GetProperty("declaredQuantity").GetDecimal().Should().Be(6m);
            cooked.Should().NotContain(l => l.GetProperty("ingredientId").GetGuid() == x.Frozen, "hàng thô không khai thành phẩm → không thêm dòng");
        }

        [Fact]
        public async Task Kitchen_declares_leftover_for_kitchen_store_and_no_leftover_closes_task()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(11);
            f.Settings["BusinessRules:KitchenStore:Enabled"] = "true";
            f.Settings["BusinessRules:Leftover:Enabled"] = "true";
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();

            (await PostJson(c, "/api/ProductionBatch/DeclareLeftover", new { productionBatchId = x.Planned, listLine = Array.Empty<object>() })).Fail("chưa kết thúc");
            (await PostJson(c, "/api/ProductionBatch/DeclareLeftover", new { productionBatchId = x.Finished, listLine = new[] { new { ingredientId = x.Prepped, kind = "RETURN", quantity = -1m, unopened = false } } }))
                .Fail();

            // Mẻ ME-KT-2: trả dư 2,5 kg sơ chế (nguyên bao) + 4,2 kg thành phẩm → kho bảo quản thấy số khai, chưa vào tồn.
            (await PostJson(c, "/api/ProductionBatch/DeclareLeftover", new
            {
                productionBatchId = x.Finished,
                listLine = new object[]
                {
                    new { ingredientId = x.Prepped, kind = "RETURN", quantity = 2.5m, unopened = true },
                    new { ingredientId = x.Prepped, kind = "COOKED", quantity = 4.2m, unopened = false },
                },
            })).Ok();
            (await f.QueryAsync(db => db.InventoryTransaction.AsNoTracking().CountAsync(t => t.WarehouseId == x.Kitchen))).Should().Be(0, "hàng chỉ vào tồn khi kho bảo quản cân và nhận");
            var ks = (await c.GetResultAsync("/api/KitchenStore/GetToday")).Ok();
            var batch = ks.GetProperty("listReturn").EnumerateArray().SelectMany(r => r.GetProperty("listBatch").EnumerateArray())
                .Single(b => b.GetProperty("productionBatchId").GetGuid() == x.Finished);
            batch.GetProperty("declaredAt").ValueKind.Should().NotBe(System.Text.Json.JsonValueKind.Null);
            batch.GetProperty("done").GetBoolean().Should().BeFalse();
            var ret = batch.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("kind").GetString() == "RETURN");
            ret.GetProperty("declaredQuantity").GetDecimal().Should().Be(2.5m);
            ret.GetProperty("declaredUnopened").GetBoolean().Should().BeTrue();
            batch.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("kind").GetString() == "COOKED").GetProperty("declaredQuantity").GetDecimal().Should().Be(4.2m);

            // Mẻ ME-KT-3: không có dư → đóng việc Nhận dư ngay; khai lại bị từ chối.
            (await PostJson(c, "/api/ProductionBatch/DeclareLeftover", new { productionBatchId = x.Finished2, listLine = Array.Empty<object>() })).Ok();
            (await PostJson(c, "/api/ProductionBatch/DeclareLeftover", new { productionBatchId = x.Finished2, listLine = Array.Empty<object>() })).Fail("đã được kho bảo quản");

            var today = (await c.GetResultAsync($"/api/ProductionBatch/GetKitchenToday?ProductionDate={Today:yyyy-MM-dd}&ShiftId={x.Shift}")).Ok();
            var steps = today.GetProperty("listStep").EnumerateArray().ToDictionary(s => s.GetProperty("productionBatchId").GetGuid(), s => s.GetProperty("leftover").GetString());
            steps[x.Finished].Should().Be("DECLARED");
            steps[x.Finished2].Should().Be("DONE");
            steps[x.Planned].Should().Be("NONE");
        }
    }
}

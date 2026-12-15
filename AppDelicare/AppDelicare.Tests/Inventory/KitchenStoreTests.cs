using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// SCB-2.2 / 2.3 (D-161 d, e; D-164 d, e, f): Kho bảo quản hôm nay – Nhận dư (RETURN đã mở → lô BQ hạn giữ ngắn; thành phẩm → mã Đã nấu, RECEIPT),
    /// tỷ lệ chín (KitchenYieldLog) → hệ số quy đổi khi Cấp cho mẻ, cấp trừ dòng phiếu xuất Nháp của Kho, quá hạn giữ → chặn cấp + thẻ đề xuất hủy;
    /// "không có dư" chạy lại = 0; tắt Leftover → không nhận thành phẩm; nguyên bao chưa mở giữ lô gốc.
    /// </summary>
    public class KitchenStoreTests
    {
        private static readonly DateTime Today = new(2034, 12, 4);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private sealed record Ids(Guid Kitchen, Guid Main, Guid Kg, Guid Raw, Guid Prepped, Guid Lot, Guid B1, Guid B2, Guid DraftLine);

        private static async Task<Ids> SeedAsync(InMemoryApiFactory f)
        {
            Guid kitchen = Guid.NewGuid(), main = Guid.NewGuid(), kg = Guid.NewGuid(), raw = Guid.NewGuid(), prepped = Guid.NewGuid(), lot = Guid.NewGuid();
            Guid dish = Guid.NewGuid(), shift = Guid.NewGuid(), o1 = Guid.NewGuid(), o2 = Guid.NewGuid(), b1 = Guid.NewGuid(), b2 = Guid.NewGuid();
            Guid i1 = Guid.NewGuid(), i2 = Guid.NewGuid(), draftLine = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = kitchen, Code = "BQ-T", Name = "Kho bảo quản thử", WarehouseType = "KITCHEN", Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = main, Code = "KC-T", Name = "Kho chính thử", WarehouseType = "DRY", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-KS", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = raw, Code = "THIT-KS", Name = "Thịt heo KS", BaseUnitId = kg, ProcessState = "RAW", RequiresPrep = true, Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "THIT-KS-SC", Name = "Thịt heo KS (sơ chế)", BaseUnitId = kg, ProcessState = "PREPPED", SourceIngredientId = raw, LotControl = true, Status = "Active" });
                db.MaterialLot.Add(new MaterialLot { Id = lot, IngredientId = prepped, LotNumber = "LO-KS-01", LotNo = "LO-KS-01", ExpiryDate = Today.AddDays(1), ReceivedDate = Today, QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 100_000m });
                db.Dish.Add(new Dish { Id = dish, Code = "MON-KS", Name = "Thịt kho KS" });
                db.Shift.Add(new Shift { Id = shift, Code = "CA1", Name = "Ca sáng", Status = "Active" });
                db.ProductionOrder.Add(new ProductionOrder { Id = o1, ProductionOrderNumber = "LSX-KS-1", ProductionPlanId = Guid.NewGuid(), DishId = dish, RecipeId = Guid.NewGuid(), ShiftId = shift, PlannedQty = 100, PlannedStartDate = Today, Status = "InProgress" });
                db.ProductionOrder.Add(new ProductionOrder { Id = o2, ProductionOrderNumber = "LSX-KS-2", ProductionPlanId = Guid.NewGuid(), DishId = dish, RecipeId = Guid.NewGuid(), ShiftId = shift, PlannedQty = 50, PlannedStartDate = Today.AddDays(1), Status = "Released" });
                db.ProductionBatch.Add(new ProductionBatch { Id = b1, BatchNumber = "ME-KS-1", ProductionOrderId = o1, DishId = dish, RecipeId = Guid.NewGuid(), Status = ProductionBatchStatus.Passed, StartDate = Today.AddHours(7), EndTime = Today.AddHours(10), PlannedQuantity = 100 });
                db.ProductionBatch.Add(new ProductionBatch { Id = b2, BatchNumber = "ME-KS-2", ProductionOrderId = o2, DishId = dish, RecipeId = Guid.NewGuid(), Status = ProductionBatchStatus.Planned, StartDate = Today.AddDays(1).AddHours(7), PlannedQuantity = 50 });
                db.MaterialIssue.Add(new MaterialIssue { Id = i1, IssueNumber = "PX-KS-1", ProductionOrderId = o1, WarehouseId = main, IssueDate = Today, Status = MaterialIssueStatus.Issued });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = i1, IngredientId = prepped, Quantity = 10m, UnitId = kg, UomId = kg, MaterialLotId = lot, LotId = lot });
                db.MaterialIssue.Add(new MaterialIssue { Id = i2, IssueNumber = "PX-KS-2", ProductionOrderId = o2, WarehouseId = main, IssueDate = Today.AddDays(1), Status = MaterialIssueStatus.Draft });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = draftLine, MaterialIssueId = i2, IngredientId = prepped, Quantity = 5m, UnitId = kg, UomId = kg });
                await Task.CompletedTask;
            });
            return new Ids(kitchen, main, kg, raw, prepped, lot, b1, b2, draftLine);
        }

        [Fact]
        public async Task Receive_leftover_record_yield_supply_cuts_issue_and_overdue_blocks()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(11);
            f.Settings["BusinessRules:KitchenStore:Enabled"] = "true";
            f.Settings["BusinessRules:Leftover:Enabled"] = "true";
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();

            // 1. Màn: ca sáng có mẻ ME-KS-1 chờ nhận dư – dòng nguyên liệu đã xuất + dòng thành phẩm.
            var today = (await c.GetResultAsync("/api/KitchenStore/GetToday")).Ok();
            today.GetProperty("warehouseId").GetGuid().Should().Be(x.Kitchen, "chỉ kho loại KITCHEN");
            var ret = today.GetProperty("listReturn").EnumerateArray().Single();
            var batch = ret.GetProperty("listBatch").EnumerateArray().Single();
            batch.GetProperty("done").GetBoolean().Should().BeFalse();
            var kinds = batch.GetProperty("listLine").EnumerateArray().Select(l => l.GetProperty("kind").GetString()).ToList();
            kinds.Should().BeEquivalentTo(["RETURN", "COOKED"]);
            today.GetProperty("listNow").EnumerateArray().Select(t => t.GetProperty("kind").GetString()).Should().Contain("KS_RECEIVE");

            // 2. Nhận dư: 2 kg sơ chế đã mở (lô BQ mới) + 3 kg thành phẩm (mã Đã nấu tự tạo).
            (await PostJson(c, "/api/KitchenStore/ReceiveLeftover", new { warehouseId = x.Main, listLine = new[] { new { productionBatchId = x.B1, ingredientId = x.Prepped, kind = "RETURN", quantity = 2m } } }))
                .Fail("không phải kho bảo quản");
            (await PostJson(c, "/api/KitchenStore/ReceiveLeftover", new
            {
                warehouseId = x.Kitchen,
                listLine = new object[]
                {
                    new { productionBatchId = x.B1, ingredientId = x.Prepped, kind = "RETURN", quantity = 2m, unopened = false, sourceLotId = x.Lot },
                    new { productionBatchId = x.B1, ingredientId = x.Prepped, kind = "COOKED", quantity = 3m },
                },
            })).Ok();
            var cooked = await f.QueryAsync(db => db.Ingredient.AsNoTracking().SingleAsync(i => i.SourceIngredientId == x.Raw && i.ProcessState == "COOKED"));
            var txs = await f.QueryAsync(db => db.InventoryTransaction.AsNoTracking().Where(t => t.WarehouseId == x.Kitchen).ToListAsync());
            txs.Should().HaveCount(2);
            var back = txs.Single(t => t.TransactionType == "RETURN");
            back.ReferenceType.Should().Be(InventoryReferenceType.KitchenReturn);
            back.ReferenceId.Should().Be(x.B1);
            back.MaterialLotId.Should().NotBe(x.Lot, "hàng đã mở → lô mới");
            back.UnitCost.Should().Be(100_000m);
            var leftover = txs.Single(t => t.TransactionType == "RECEIPT");
            leftover.ReferenceType.Should().Be(InventoryReferenceType.KitchenLeftover);
            leftover.IngredientId.Should().Be(cooked.Id);
            var bqLot = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(m => m.Id == back.MaterialLotId));
            bqLot.LotNumber.Should().Contain("-BQ-");
            bqLot.ExpiryDate.Should().Be(Today.AddDays(1), "hạn giữ 24 giờ nhưng không quá hạn lô gốc");
            (await f.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(m => m.Id == leftover.MaterialLotId))).ExpiryDate.Should().Be(Today.AddHours(11 + 24), "thành phẩm: hạn giữ mặc định 24 giờ");
            bqLot.LabelPrintedAt.Should().BeNull("lô mới vào hàng chờ in tem");

            // "Không có dư" cho mẻ đã nhận = 0 việc.
            (await PostJson(c, "/api/KitchenStore/MarkNoLeftover", new { listProductionBatchId = new[] { x.B1 } })).Ok().GetInt32().Should().Be(0);

            // 3. Tỷ lệ chín: 10 kg sơ chế → 8 kg chín (hệ số 0,8).
            (await PostJson(c, "/api/KitchenStore/RecordYield", new { productionBatchId = x.B1, listLine = new[] { new { ingredientId = x.Prepped, inputQuantity = 0m, outputQuantity = 1m } } })).Fail();
            (await PostJson(c, "/api/KitchenStore/RecordYield", new { productionBatchId = x.B1, listLine = new[] { new { ingredientId = x.Prepped, inputQuantity = 10m, outputQuantity = 8m } } })).Ok();

            // 4. Cấp cho mẻ ngày mai: cần 5 kg sơ chế → 2 kg sơ chế dư (hệ số 1) + 2,4 kg thành phẩm (thay 3 kg sơ chế, hệ số 0,8).
            today = (await c.GetResultAsync("/api/KitchenStore/GetToday")).Ok();
            today.GetProperty("listReturn")[0].GetProperty("done").GetBoolean().Should().BeTrue();
            var sup = today.GetProperty("listSupply").EnumerateArray().Single();
            sup.GetProperty("productionBatchId").GetGuid().Should().Be(x.B2);
            var lots = sup.GetProperty("listLine")[0].GetProperty("listLot").EnumerateArray().ToList();
            lots.Should().HaveCount(2);
            var same = lots.Single(l => l.GetProperty("ingredientId").GetGuid() == x.Prepped);
            same.GetProperty("suggest").GetDecimal().Should().Be(2m);
            var conv = lots.Single(l => l.GetProperty("ingredientId").GetGuid() == cooked.Id);
            conv.GetProperty("ratio").GetDecimal().Should().Be(0.8m);
            conv.GetProperty("suggest").GetDecimal().Should().Be(2.4m);
            conv.GetProperty("covers").GetDecimal().Should().Be(3m);

            (await PostJson(c, "/api/KitchenStore/Supply", new
            {
                warehouseId = x.Kitchen, productionBatchId = x.B2,
                listLine = new object[]
                {
                    new { materialLotId = same.GetProperty("materialLotId").GetGuid(), quantity = 2m, forIngredientId = x.Prepped },
                    new { materialLotId = conv.GetProperty("materialLotId").GetGuid(), quantity = 2.4m, forIngredientId = x.Prepped },
                },
            })).Ok();
            var issues = await f.QueryAsync(db => db.InventoryTransaction.AsNoTracking().Where(t => t.ReferenceType == InventoryReferenceType.KitchenSupply).ToListAsync());
            issues.Should().HaveCount(2).And.OnlyContain(t => t.TransactionType == "ISSUE" && t.ReferenceId == x.B2);
            var line = await f.QueryAsync(db => db.MaterialIssueLine.AsNoTracking().SingleAsync(l => l.Id == x.DraftLine));
            line.Quantity.Should().Be(0m, "5 − 2 − 2,4 ÷ 0,8 = 0");
            line.IsDeleted.Should().BeTrue();

            // 5. Quá hạn giữ: 30 giờ sau lô thành phẩm còn 0,6 kg quá hạn → không cấp được, có thẻ đề xuất hủy.
            f.Clock.FixedNow = Today.AddHours(11 + 30);
            today = (await c.GetResultAsync("/api/KitchenStore/GetToday")).Ok();
            today.GetProperty("overdueCount").GetInt32().Should().BeGreaterThan(0);
            today.GetProperty("listNow").EnumerateArray().Select(t => t.GetProperty("kind").GetString()).Should().Contain("KS_OVERDUE");
            (await PostJson(c, "/api/KitchenStore/Supply", new { warehouseId = x.Kitchen, productionBatchId = x.B2, listLine = new[] { new { materialLotId = conv.GetProperty("materialLotId").GetGuid(), quantity = 0.5m } } }))
                .Fail("quá hạn giữ");

            // Việc của tôi cùng nguồn.
            (await c.GetResultAsync("/api/MyTask/GetMine")).Ok().GetProperty("listTask").EnumerateArray().Select(t => t.GetProperty("kind").GetString()).Should().Contain("KS_OVERDUE");

            // Job "Xử lý lô hết hạn" không tự hủy lô ở kho bảo quản (đi qua Đề xuất hủy có duyệt).
            f.Clock.FixedNow = Today.AddDays(3).AddHours(1);
            (await c.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();
            (await f.QueryAsync(db => db.InventoryTransaction.CountAsync(t => t.WarehouseId == x.Kitchen && t.TransactionType == "WASTE"))).Should().Be(0);
            (await f.QueryAsync(db => db.InventoryBalance.Where(b => b.WarehouseId == x.Kitchen).SumAsync(b => b.OnHandQuantity))).Should().Be(0.6m);
        }

        [Fact]
        public async Task Leftover_off_rejects_cooked_and_unopened_keeps_source_lot()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(11);
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();

            (await c.GetResultAsync("/api/KitchenStore/GetToday")).Ok().GetProperty("listReturn")[0].GetProperty("listBatch")[0].GetProperty("listLine").EnumerateArray()
                .Select(l => l.GetProperty("kind").GetString()).Should().Equal("RETURN");
            (await PostJson(c, "/api/KitchenStore/ReceiveLeftover", new { warehouseId = x.Kitchen, listLine = new[] { new { productionBatchId = x.B1, ingredientId = x.Prepped, kind = "COOKED", quantity = 1m } } }))
                .Fail("thành phẩm dư");
            (await PostJson(c, "/api/KitchenStore/ReceiveLeftover", new { warehouseId = x.Kitchen, listLine = new[] { new { productionBatchId = x.B1, ingredientId = x.Prepped, kind = "RETURN", quantity = 1.5m, unopened = true, sourceLotId = x.Lot } } }))
                .Ok();
            var t = await f.QueryAsync(db => db.InventoryTransaction.AsNoTracking().SingleAsync(z => z.WarehouseId == x.Kitchen));
            t.MaterialLotId.Should().Be(x.Lot, "nguyên bao chưa mở giữ lô gốc (hạn gốc)");
            (await f.QueryAsync(db => db.Ingredient.CountAsync(i => i.ProcessState == "COOKED"))).Should().Be(0);

            // Không bật KitchenStore:Enabled → cấp vẫn ghi sổ nhưng không trừ phiếu xuất của Kho.
            (await PostJson(c, "/api/KitchenStore/Supply", new { warehouseId = x.Kitchen, productionBatchId = x.B2, listLine = new[] { new { materialLotId = x.Lot, quantity = 1m } } })).Ok();
            (await f.QueryAsync(db => db.MaterialIssueLine.AsNoTracking().SingleAsync(l => l.Id == x.DraftLine))).Quantity.Should().Be(5m);

            // Ghi không có dư cho mẻ chưa nhận: lần 1 = 1, lần 2 = 0 (mẻ B2 chưa nấu xong vẫn ghi được – kho chịu trách nhiệm chọn).
            (await PostJson(c, "/api/KitchenStore/MarkNoLeftover", new { listProductionBatchId = new[] { x.B2 } })).Ok().GetInt32().Should().Be(1);
            (await PostJson(c, "/api/KitchenStore/MarkNoLeftover", new { listProductionBatchId = new[] { x.B2 } })).Ok().GetInt32().Should().Be(0);
        }
    }
}

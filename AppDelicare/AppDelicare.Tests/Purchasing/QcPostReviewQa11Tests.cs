using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// QA-1.1 (D-190 b, j, k): <c>Qc:Mode = POST_REVIEW</c> (mặc định) – QA hậu kiểm, không chặn luồng:
    /// ① lưu phiếu nhận = ghi sổ + giao sơ chế ngay (kể cả nguyên liệu "Hậu kiểm ưu tiên"), phiếu QC để trống = chờ hậu kiểm;
    /// ② vùng nhiệt độ có điều kiện bắt buộc ghi khắc phục, vùng loại tự Không đạt (cả form lẻ);
    /// ④ mẻ tự Đạt khi đủ lõi + sản lượng (không xét lưu mẫu, kể cả <c>BatchAutoPass = false</c>);
    /// ⑤ trọng yếu Không đạt không giữ mẻ / không chặn xuất chuyến; chuyển đổi một lần các việc đang "Chờ QA" (chạy thử → thật → lần 2 = 0).
    /// Hành vi GATE (cũ) giữ ở Kho36ReceivingGuardTests, ReceivingScb13Tests, PurchasingTests, ProductionTests, FoodSafetyPackagingTests….
    /// </summary>
    public class QcPostReviewQa11Tests
    {
        private static readonly DateTime Today = new(2034, 11, 7);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private sealed record Ctx(InMemoryApiFactory F, Guid Wh, Guid Kg, Guid Sup, Guid Chicken, Guid Rice, Guid ChickenLine, Guid RiceLine, Guid Po);

        private static async Task<Ctx> ArrangeAsync(string prepMode = "FULL")
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(7);
            f.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            f.Settings["BusinessRules:Prep:Mode"] = prepMode;
            f.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "0";
            f.Settings["BusinessRules:BatchAutoPass"] = "false"; // POST_REVIEW vẫn tự Đạt mẻ
            f.Settings["BusinessRules:PackingAutoGenerateOnPass"] = "false";
            f.Settings["BusinessRules:ApprovalAdminSelfApproveAllowed"] = "true"; // test chạy bằng 1 tài khoản admin (lập phiếu + hậu kiểm)
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), sup = Guid.NewGuid(), chicken = Guid.NewGuid(), rice = Guid.NewGuid(), po = Guid.NewGuid(), l1 = Guid.NewGuid(), l2 = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "Q11", Name = "Kho hàng hóa Q11", WarehouseType = "DRY", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-Q11", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "SQ11", Name = "NCC Q11", Status = "Active" });
                // Cả 2 nguyên liệu "Hậu kiểm ưu tiên" (QcRequired) – trước D-190 phải chờ QA.
                db.Ingredient.Add(new Ingredient { Id = chicken, Code = "GAQ11", Name = "Gà Q11", BaseUnitId = kg, StorageType = "CHILLED", QcRequired = true, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                db.Ingredient.Add(new Ingredient { Id = Guid.NewGuid(), Code = "GAQ11-SC", Name = "Gà Q11 (sơ chế)", BaseUnitId = kg, ProcessState = "PREPPED", SourceIngredientId = chicken, Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = rice, Code = "GAOQ11", Name = "Gạo Q11", BaseUnitId = kg, StorageType = "DRY", QcRequired = true, Status = "Active", ProcessState = "RAW" });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-Q11", PONo = "PO-Q11", SupplierId = sup, OrderDate = Today.AddDays(-2), ExpectedDeliveryDate = Today.AddHours(6), Status = "Approved" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = l1, PurchaseOrderId = po, IngredientId = chicken, Quantity = 100m, UnitId = kg, UomId = kg, UnitPrice = 70_000m, LineAmount = 7_000_000m, Amount = 7_000_000m });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = l2, PurchaseOrderId = po, IngredientId = rice, Quantity = 50m, UnitId = kg, UomId = kg, UnitPrice = 20_000m, LineAmount = 1_000_000m, Amount = 1_000_000m });
                return Task.CompletedTask;
            });
            return new Ctx(f, wh, kg, sup, chicken, rice, l1, l2, po);
        }

        [Fact]
        public void Mode_defaults_to_post_review_and_gate_restores_old_switches()
        {
            var post = new BusinessRulesOptions { BatchAutoPass = false };
            post.Qc.IsPostReview.Should().BeTrue("mặc định D-190 k");
            post.BatchAutoPassNow.Should().BeTrue("④ mẻ không chờ QA");
            post.CriticalFailHoldsBatchNow.Should().BeFalse("⑤ trọng yếu không giữ mẻ");
            var gate = new BusinessRulesOptions { BatchAutoPass = false, Qc = { Mode = "gate" } };
            gate.Qc.IsPostReview.Should().BeFalse();
            gate.BatchAutoPassNow.Should().BeFalse();
            gate.CriticalFailHoldsBatchNow.Should().BeTrue();

            // ⑤ chặn xuất chuyến: POST_REVIEW không chặn mẻ có trọng yếu đã ghi khắc phục; GATE chặn như cũ. ⑦ thiếu lưu mẫu vẫn chặn ở cả 2 chế độ.
            var batches = new List<DeliveryBatchBriefModel>
            {
                new() { Id = Guid.NewGuid(), BatchNumber = "ME-1", Status = "Packed", StatusName = "Đã đóng gói", SampleRetained = true, OpenCriticalFailures = ["Trọng lượng suất"] },
                new() { Id = Guid.NewGuid(), BatchNumber = "ME-2", Status = "Packed", StatusName = "Đã đóng gói", SampleRetained = false },
            };
            var postBlock = DeliveryRules.ProductionBlockers(batches, new BusinessRulesOptions());
            postBlock.Should().NotContain(b => b.Contains("trọng yếu"));
            postBlock.Should().Contain(b => b.Contains("ME-2"), "⑦ thiếu lưu mẫu vẫn chặn xuất chuyến");
            DeliveryRules.ProductionBlockers(batches, new BusinessRulesOptions { Qc = { Mode = "GATE" } }).Should().Contain(b => b.Contains("trọng yếu"));
        }

        [Fact]
        public async Task Receiving_posts_and_gives_prep_at_once_and_conditional_zone_needs_corrective()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var bundle = (await c.GetResultAsync("/api/PurchaseOrder/GetReceivingBundle?keyword=PO-Q11")).Ok();
            bundle.GetProperty("qcPostReview").GetBoolean().Should().BeTrue();

            object Lines(string? remark) => new object[]
            {
                new { ingredientId = x.Chicken, listPurchaseOrderLineId = new[] { x.ChickenLine }, receivedQuantity = 100m, temperatureC = 7m, remark },
                new { ingredientId = x.Rice, listPurchaseOrderLineId = new[] { x.RiceLine }, receivedQuantity = 50m },
            };
            // ② 7 °C (đạt ≤ 5, có điều kiện ≤ 8) – chưa ghi khắc phục → chặn, không lập phiếu.
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new { warehouseId = x.Wh, listLine = Lines(null) })).Fail("ghi khắc phục");
            (await f.QueryAsync(db => db.GoodsReceipt.CountAsync())).Should().Be(0);

            var savedRes = await PostJson(c, "/api/GoodsReceipt/CreateMany", new { warehouseId = x.Wh, listLine = Lines("Chuyển tủ đông, dùng trước ca") });
            var saved = savedRes.Ok();
            savedRes.Message.Should().Be("Đã lập 1 phiếu nhập: 1 đã ghi sổ, 1 dòng đã giao Tổ sơ chế", "KHO-6: thông báo theo luồng thật, không còn 'chờ QA'");
            saved.GetProperty("qcPendingCount").GetInt32().Should().Be(0, "① không còn phiếu chờ QA");

            var receipt = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().SingleAsync());
            receipt.Status.Should().Be(GoodsReceiptStatus.Posted, "lưu = ghi sổ ngay");
            var inspection = await f.QueryAsync(db => db.QcInspection.AsNoTracking().SingleAsync(q => q.GoodsReceiptId == receipt.Id));
            inspection.Result.Should().BeNull("phiếu QC để trống = chờ QA hậu kiểm");
            var qcLines = await f.QueryAsync(db => db.QcInspectionLine.AsNoTracking().Where(q => q.QCInspectionId == inspection.Id).ToListAsync());
            qcLines.Should().OnlyContain(q => q.Result == IncomingQcResult.Dat);
            qcLines.Should().Contain(q => q.Remark!.Contains("khắc phục: Chuyển tủ đông"));
            qcLines.Should().Contain(q => q.Remark == "Vận hành tự đánh giá theo ngưỡng – chờ QA hậu kiểm");

            var lots = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().ToListAsync());
            lots.Should().HaveCount(2);
            lots.Single(l => l.IngredientId == x.Chicken).UseFirst.Should().BeTrue("nhận có điều kiện → lô dùng trước");
            (await f.QueryAsync(db => db.InventoryTransaction.CountAsync(t => t.TransactionType == "RECEIPT"))).Should().Be(2);
            (await f.QueryAsync(db => db.PrepOrderLine.CountAsync())).Should().Be(1, "FULL: hàng cần sơ chế giao sơ chế ngay, không chờ QA Đạt");

            // QA hậu kiểm sau ghi sổ (QcInspection/Conclude trên phiếu Đã ghi sổ): Không đạt cần nhận xét; lô phần còn lại tạm giữ + sự cố NCC, tồn không đảo.
            var grLines = await f.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().Where(l => l.GoodsReceiptId == receipt.Id).ToListAsync());
            Guid chickenGrl = grLines.Single(l => l.IngredientId == x.Chicken).Id, riceGrl = grLines.Single(l => l.IngredientId == x.Rice).Id;
            object Review(string? riceRemark) => new { id = inspection.Id, listLine = new object[]
            {
                new { goodsReceiptLineId = chickenGrl, result = IncomingQcResult.Dat },
                new { goodsReceiptLineId = riceGrl, result = IncomingQcResult.KhongDat, remark = riceRemark },
            } };
            (await PostJson(c, "/api/QcInspection/Conclude", Review(null))).Fail();
            (await PostJson(c, "/api/QcInspection/Conclude", Review("Gạo mốc, có mọt"))).Ok();
            (await f.QueryAsync(db => db.QcInspection.AsNoTracking().SingleAsync(q => q.Id == inspection.Id))).Result.Should().Be(IncomingQcResult.DatMotPhan);
            var riceLot = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(l => l.IngredientId == x.Rice));
            riceLot.Status.Should().Be(MaterialLotStatus.OnHold);
            riceLot.QcStatus.Should().Be(IncomingQcResult.KhongDat);
            (await f.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(l => l.IngredientId == x.Chicken))).Status.Should().Be(MaterialLotStatus.Available);
            (await f.QueryAsync(db => db.SupplierIssue.CountAsync(i => i.Description!.Contains("hậu kiểm")))).Should().Be(1);
            (await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().SingleAsync(r => r.Id == receipt.Id))).Status.Should().Be(GoodsReceiptStatus.Posted);
            (await f.QueryAsync(db => db.InventoryTransaction.CountAsync(t => t.TransactionType == "RECEIPT"))).Should().Be(2, "không đảo bút toán nhận");
        }

        [Fact]
        public async Task Single_receipt_form_rejects_reject_zone_line_with_remark_and_posts_the_rest()
        {
            var x = await ArrangeAsync("MEASURE");
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            object Body(string? remark) => new
            {
                purchaseOrderId = x.Po, warehouseId = x.Wh,
                listLine = new object[] { new { purchaseOrderLineId = x.ChickenLine, receivedQuantity = 100m, temperatureC = 10m, remark }, new { purchaseOrderLineId = x.RiceLine, receivedQuantity = 50m } },
            };
            (await PostJson(c, "/api/GoodsReceipt/Create", Body(null))).Fail("vùng loại");
            (await PostJson(c, "/api/GoodsReceipt/Create", Body("Thùng chảy nước, đã báo NCC"))).Ok();
            var receipt = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().SingleAsync());
            receipt.Status.Should().Be(GoodsReceiptStatus.Posted);
            var lines = await f.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().ToListAsync());
            lines.Single(l => l.IngredientId == x.Chicken).QualityStatus.Should().Be(IncomingQcResult.KhongDat);
            lines.Single(l => l.IngredientId == x.Rice).AcceptedQuantity.Should().Be(50m);
            (await f.QueryAsync(db => db.SupplierIssue.CountAsync())).Should().BeGreaterThan(0, "vùng loại → sự cố NCC");
        }

        [Fact]
        public async Task Release_pending_moves_stuck_receipts_and_batches_once_dry_run_first()
        {
            var x = await ArrangeAsync("MEASURE");
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            Guid receipt = Guid.NewGuid(), riceLine = Guid.NewGuid(), insp = Guid.NewGuid();
            Guid order = Guid.NewGuid(), dish = Guid.NewGuid(), ready = Guid.NewGuid(), cold = Guid.NewGuid(), held = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                // Phiếu kẹt "Chờ QA" từ trước D-190 (lập ở chế độ GATE).
                db.GoodsReceipt.Add(new GoodsReceipt { Id = receipt, ReceiptNumber = "GR-Q11-OLD", ReceiptNo = "GR-Q11-OLD", PurchaseOrderId = x.Po, SupplierId = x.Sup, WarehouseId = x.Wh, ReceiptDate = Today.AddHours(6), Status = GoodsReceiptStatus.QcPending });
                db.GoodsReceiptLine.Add(new GoodsReceiptLine { Id = riceLine, GoodsReceiptId = receipt, IngredientId = x.Rice, Quantity = 50m, ReceivedQuantity = 50m, AcceptedQuantity = 0m, UnitId = x.Kg, UomId = x.Kg, UnitCost = 20_000m });
                db.QcInspection.Add(new QcInspection { Id = insp, GoodsReceiptId = receipt, InspectionDate = Today.AddHours(6), InspectionNumber = "QC-Q11-OLD" });
                db.QcInspectionLine.Add(new QcInspectionLine { Id = Guid.NewGuid(), QCInspectionId = insp, IngredientId = x.Rice, GoodsReceiptLineId = riceLine });
                // Mẻ Chờ QC: đủ lõi + sản lượng (chưa lưu mẫu) → tự Đạt; lõi thấp → giữ Chờ QC; Tạm giữ → không đụng.
                db.ProductionOrder.Add(new ProductionOrder { Id = order, ProductionOrderNumber = "LSX-Q11", Status = "InProgress" });
                foreach (var (id, no, core, qc) in new[] { (ready, "ME-Q11-1", 78m, (string?)null), (cold, "ME-Q11-2", 60m, null), (held, "ME-Q11-3", 80m, BatchQcStatus.Hold) })
                {
                    db.ProductionBatch.Add(new ProductionBatch { Id = id, BatchNumber = no, BatchNo = no, ProductionOrderId = order, DishId = dish, Status = ProductionBatchStatus.QcPending, QcStatus = qc, StartDate = Today });
                    db.TemperatureLog.Add(new TemperatureLog { Id = Guid.NewGuid(), ProductionBatchId = id, MeasurementType = ProductionCode.CoreMeasurement, TemperatureC = core, MeasuredAt = Today.AddHours(9) });
                    db.ProductionOutput.Add(new ProductionOutput { Id = Guid.NewGuid(), ProductionBatchId = id, DishId = dish, ProducedQuantity = 100m, AcceptedQuantity = 100m });
                }
                return Task.CompletedTask;
            });

            var dry = (await c.PostFormAsync("/api/GoodsReceipt/ReleaseQcPending", ("dryRun", true))).Ok();
            dry.GetProperty("total").GetInt32().Should().Be(1);
            dry.GetProperty("released").GetInt32().Should().Be(1);
            (await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().SingleAsync(r => r.Id == receipt))).Status.Should().Be(GoodsReceiptStatus.QcPending, "chạy thử không ghi");
            var dryB = (await c.PostFormAsync("/api/ProductionBatch/ReleaseQcPending", ("dryRun", true))).Ok();
            dryB.GetProperty("total").GetInt32().Should().Be(2, "mẻ Tạm giữ không thuộc diện chuyển");
            dryB.GetProperty("released").GetInt32().Should().Be(1);
            (await f.QueryAsync(db => db.ProductionBatch.AsNoTracking().SingleAsync(b => b.Id == ready))).Status.Should().Be(ProductionBatchStatus.QcPending);

            var run = (await c.PostFormAsync("/api/GoodsReceipt/ReleaseQcPending", ("dryRun", false))).Ok();
            run.GetProperty("released").GetInt32().Should().Be(1);
            (await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().SingleAsync(r => r.Id == receipt))).Status.Should().Be(GoodsReceiptStatus.Posted);
            (await f.QueryAsync(db => db.QcInspection.AsNoTracking().SingleAsync(q => q.Id == insp))).Result.Should().BeNull("chờ QA hậu kiểm");
            (await f.QueryAsync(db => db.MaterialLot.CountAsync(l => l.GoodsReceiptLineId == riceLine))).Should().Be(1);
            var runB = (await c.PostFormAsync("/api/ProductionBatch/ReleaseQcPending", ("dryRun", false))).Ok();
            runB.GetProperty("released").GetInt32().Should().Be(1);
            runB.GetProperty("listError")[0].GetString().Should().Contain("ME-Q11-2");
            (await f.QueryAsync(db => db.ProductionBatch.AsNoTracking().SingleAsync(b => b.Id == ready))).Status.Should().Be(ProductionBatchStatus.Passed);
            (await f.QueryAsync(db => db.ProductionBatch.AsNoTracking().SingleAsync(b => b.Id == held))).Status.Should().Be(ProductionBatchStatus.QcPending);

            // Chạy lại = 0 việc (phiếu); mẻ còn lại là mẻ thiếu điều kiện thật (bếp đun lại).
            (await c.PostFormAsync("/api/GoodsReceipt/ReleaseQcPending", ("dryRun", false))).Ok().GetProperty("total").GetInt32().Should().Be(0);
            (await c.PostFormAsync("/api/ProductionBatch/ReleaseQcPending", ("dryRun", false))).Ok().GetProperty("released").GetInt32().Should().Be(0);
        }
    }
}

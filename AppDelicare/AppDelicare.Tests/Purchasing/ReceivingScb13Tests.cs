using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// SCB-1.3 (D-161 h, D-163 c #6 #24, D-163 d #7): nhận hàng tại quầy – nhiệt độ vùng loại tự Không đạt + nhận xét bắt buộc + sự cố NCC; QA kết luận Không đạt
    /// lập sự cố ngay, ghi sổ sau không lập trùng; giao thiếu → sự cố "Giao thiếu", chọn Đóng phần thiếu → đơn tự Đóng; số trên phiếu giao NCC chia theo tỷ lệ;
    /// kho mặc định theo kiểu bảo quản + kho theo dòng; Giao sơ chế từ phiếu đã nhập kho (gom phiếu Nháp trong ngày, không giao trùng, tắt sơ chế → báo lỗi).
    /// </summary>
    public class ReceivingScb13Tests
    {
        private static readonly DateTime Today = new(2034, 7, 10);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private sealed record Seed(Guid Raw, Guid Cold, Guid Frozen, Guid Kg, Guid Sup);

        private static InMemoryApiFactory NewFactory(string prepMode = "OFF")
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            f.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            f.Settings["BusinessRules:Qc:Mode"] = "GATE"; // QA-1.1 (D-190 k): kiểm hành vi cũ – QA chặn luồng (POST_REVIEW kiểm ở QcPostReviewQa11Tests)
            f.Settings["BusinessRules:Prep:Mode"] = prepMode;
            return f;
        }

        private static async Task<Seed> SeedBaseAsync(InMemoryApiFactory f)
        {
            var s = new Seed(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await f.SeedAsync(db =>
            {
                db.Warehouse.AddRange(
                    new Warehouse { Id = s.Raw, Code = "K13-KHO", Name = "Kho khô 13", WarehouseType = "RAW", Status = "Active" },
                    new Warehouse { Id = s.Cold, Code = "K13-MAT", Name = "Kho mát 13", WarehouseType = "COLD", Status = "Active" },
                    new Warehouse { Id = s.Frozen, Code = "K13-DONG", Name = "Kho đông 13", WarehouseType = "COLD", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = s.Kg, Code = "KG-13", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = s.Sup, Code = "S13", Name = "NCC 13", Status = "Active" });
                return Task.CompletedTask;
            });
            return s;
        }

        private static async Task<(Guid Po, Guid Line)> SeedPoAsync(InMemoryApiFactory f, Seed s, Guid ing, decimal qty, string no, DateTime? expected = null)
        {
            Guid po = Guid.NewGuid(), line = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = no, PONo = no, SupplierId = s.Sup, OrderDate = Today.AddDays(-2), ExpectedDeliveryDate = expected ?? Today.AddHours(7), Status = "Approved" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = line, PurchaseOrderId = po, IngredientId = ing, Quantity = qty, UnitId = s.Kg, UomId = s.Kg, UnitPrice = 10_000, LineAmount = qty * 10_000, Amount = qty * 10_000 });
                return Task.CompletedTask;
            });
            return (po, line);
        }

        private static async Task<Guid> SeedIngredientAsync(InMemoryApiFactory f, Seed s, string code, string storage, bool qc = false, bool requiresPrep = false)
        {
            Guid id = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Ingredient.Add(new Ingredient { Id = id, Code = code, Name = "NL " + code, BaseUnitId = s.Kg, StorageType = storage, QcRequired = qc, LotControl = true, Status = "Active", ProcessState = "RAW", RequiresPrep = requiresPrep });
                return Task.CompletedTask;
            });
            return id;
        }

        [Fact]
        public async Task Reject_zone_temperature_auto_fails_needs_remark_and_opens_one_issue()
        {
            using var f = NewFactory();
            var s = await SeedBaseAsync(f);
            var pork = await SeedIngredientAsync(f, s, "THIT13", "CHILLED");
            var (po, line) = await SeedPoAsync(f, s, pork, 5, "PO-13A");
            using var c = f.CreateAuthorizedClient();

            object Body(string? remark) => new { warehouseId = s.Cold, listLine = new object[] { new { ingredientId = pork, listPurchaseOrderLineId = new[] { line }, receivedQuantity = 5m, temperatureC = 12m, remark } } };
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", Body(null))).Fail("vùng loại");
            (await f.QueryAsync(db => db.GoodsReceipt.CountAsync(r => r.SupplierId == s.Sup))).Should().Be(0);

            var res = (await PostJson(c, "/api/GoodsReceipt/CreateMany", Body("Thịt ấm, đã báo NCC"))).Ok();
            var receipt = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().SingleAsync(r => r.SupplierId == s.Sup));
            receipt.Status.Should().Be("Rejected", "mọi dòng vùng loại → hệ thống tự Không đạt, không ghi sổ");
            var gl = await f.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().SingleAsync(l => l.GoodsReceiptId == receipt.Id));
            (gl.QualityStatus, gl.AcceptedQuantity, gl.RejectedQuantity, gl.LotId).Should().Be(("KHONG_DAT", 0m, 5m, (Guid?)null));
            var issues = await f.QueryAsync(db => db.SupplierIssue.AsNoTracking().Where(i => i.SupplierId == s.Sup).ToListAsync());
            issues.Should().ContainSingle().Which.IssueType.Should().Be("TEMPERATURE");
            issues.Single().Severity.Should().Be("High");
            res.GetProperty("listIssue").EnumerateArray().Select(i => i.GetProperty("issueTypeName").GetString()).Should().Equal("Nhiệt độ");
            (await f.QueryAsync(db => db.InventoryTransaction.CountAsync(t => t.ReferenceId == receipt.Id))).Should().Be(0);
        }

        [Fact]
        public async Task Qa_conclude_reject_opens_issue_and_post_does_not_duplicate()
        {
            using var f = NewFactory();
            var s = await SeedBaseAsync(f);
            var fish = await SeedIngredientAsync(f, s, "CA13", "DRY", qc: true);
            var (_, line) = await SeedPoAsync(f, s, fish, 4, "PO-13B");
            using var c = f.CreateAuthorizedClient();

            var res = (await PostJson(c, "/api/GoodsReceipt/CreateMany", new { warehouseId = s.Raw, listLine = new object[] { new { ingredientId = fish, listPurchaseOrderLineId = new[] { line }, receivedQuantity = 4m } } })).Ok();
            res.GetProperty("qcPendingCount").GetInt32().Should().Be(1);
            res.GetProperty("listIssue").GetArrayLength().Should().Be(0, "chưa kết luận – không báo sự cố");
            var receipt = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().SingleAsync(r => r.SupplierId == s.Sup));
            var insp = await f.QueryAsync(db => db.QcInspection.AsNoTracking().SingleAsync(q => q.GoodsReceiptId == receipt.Id));
            var gl = await f.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().SingleAsync(l => l.GoodsReceiptId == receipt.Id));

            var concluded = (await PostJson(c, "/api/QcInspection/Conclude", new { id = insp.Id, listLine = new[] { new { goodsReceiptLineId = gl.Id, result = "KHONG_DAT", remark = "Cá ươn" } } })).Ok();
            concluded.GetProperty("supplierIssueId").ValueKind.Should().Be(System.Text.Json.JsonValueKind.String);
            (await f.QueryAsync(db => db.SupplierIssue.CountAsync(i => i.GoodsReceiptId == receipt.Id))).Should().Be(1, "Không đạt cả phiếu → lập sự cố ngay khi kết luận");

            (await c.PostFormAsync("/api/GoodsReceipt/Post", ("Id", receipt.Id))).Ok();
            (await f.QueryAsync(db => db.SupplierIssue.CountAsync(i => i.GoodsReceiptId == receipt.Id))).Should().Be(1, "ghi sổ sau đó không lập trùng");
            var detail = (await c.GetResultAsync($"/api/GoodsReceipt/GetDetail?id={receipt.Id}")).Ok();
            detail.GetProperty("listIssue").GetArrayLength().Should().Be(1);
        }

        [Fact]
        public async Task Short_delivery_opens_shortage_issue_and_close_decision_closes_order()
        {
            using var f = NewFactory();
            var s = await SeedBaseAsync(f);
            var rice = await SeedIngredientAsync(f, s, "GAO13", "DRY");
            var salt = await SeedIngredientAsync(f, s, "MUOI13", "DRY");
            var (poClose, lClose) = await SeedPoAsync(f, s, rice, 10, "PO-13C");
            var (poTop, lTop) = await SeedPoAsync(f, s, salt, 8, "PO-13D");
            var (poLater, lLater) = await SeedPoAsync(f, s, salt, 3, "PO-13E", Today.AddDays(3));
            using var c = f.CreateAuthorizedClient();

            var bundle = (await c.GetResultAsync("/api/PurchaseOrder/GetReceivingBundle?keyword=PO-13D")).Ok();
            var saltLine = bundle.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == salt);
            (saltLine.GetProperty("remaining").GetDecimal(), saltLine.GetProperty("dueRemaining").GetDecimal()).Should().Be((11m, 8m), "đơn hẹn sau không tính giao thiếu");

            // Gạo nhận 6/10 → Đóng phần thiếu; muối nhận 8 (đủ đơn đến hẹn) → không thiếu.
            var res = (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = s.Raw, shortDecision = "CLOSE",
                listLine = new object[]
                {
                    new { ingredientId = rice, listPurchaseOrderLineId = new[] { lClose }, receivedQuantity = 6m },
                    new { ingredientId = salt, listPurchaseOrderLineId = new[] { lTop, lLater }, receivedQuantity = 8m },
                },
            })).Ok();
            res.GetProperty("postedCount").GetInt32().Should().Be(2);
            var shortage = await f.QueryAsync(db => db.SupplierIssue.AsNoTracking().Where(i => i.SupplierId == s.Sup && i.IssueType == "SHORTAGE").ToListAsync());
            shortage.Should().ContainSingle().Which.PurchaseOrderId.Should().Be(poClose);
            shortage.Single().Description.Should().Contain("thiếu 4").And.Contain("đóng phần thiếu");
            res.GetProperty("listIssue").EnumerateArray().Select(i => (i.GetProperty("issueType").GetString(), i.GetProperty("purchaseOrderNumber").GetString())).Should().Equal(("SHORTAGE", "PO-13C"));
            (await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.Id == poClose))).Status.Should().Be("Closed");
            (await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.Id == poTop))).Status.Should().Be("Received");

            // Chờ giao bù (mặc định): đơn còn mở Nhận một phần, sự cố ghi "chờ NCC giao bù".
            var pepper = await SeedIngredientAsync(f, s, "TIEU13", "DRY");
            var (poWait, lWait) = await SeedPoAsync(f, s, pepper, 5, "PO-13F");
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new { warehouseId = s.Raw, listLine = new object[] { new { ingredientId = pepper, listPurchaseOrderLineId = new[] { lWait }, receivedQuantity = 2m } } })).Ok();
            (await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.Id == poWait))).Status.Should().Be("PartiallyReceived");
            (await f.QueryAsync(db => db.SupplierIssue.AsNoTracking().SingleAsync(i => i.PurchaseOrderId == poWait && i.IssueType == "SHORTAGE"))).Description.Should().Contain("chờ NCC giao bù");
        }

        [Fact]
        public async Task Declared_quantity_split_default_warehouse_by_storage_and_line_warehouse()
        {
            using var f = NewFactory();
            var s = await SeedBaseAsync(f);
            var rice = await SeedIngredientAsync(f, s, "GAO13X", "DRY");
            var shrimp = await SeedIngredientAsync(f, s, "TOM13", "FROZEN");
            var (poA, aRice) = await SeedPoAsync(f, s, rice, 10, "PO-13G");
            Guid aShrimp = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = aShrimp, PurchaseOrderId = poA, IngredientId = shrimp, Quantity = 3, UnitId = s.Kg, UomId = s.Kg, UnitPrice = 10_000, LineAmount = 30_000, Amount = 30_000 });
                return Task.CompletedTask;
            });
            var (poB, bRice) = await SeedPoAsync(f, s, rice, 6, "PO-13H");
            using var c = f.CreateAuthorizedClient();

            var bundle = (await c.GetResultAsync("/api/PurchaseOrder/GetReceivingBundle?keyword=PO-13G")).Ok();
            var lines = bundle.GetProperty("listLine").EnumerateArray().ToDictionary(l => l.GetProperty("ingredientId").GetGuid());
            lines[shrimp].GetProperty("defaultWarehouseId").GetGuid().Should().Be(s.Frozen, "đông lạnh → kho đông");
            lines[rice].GetProperty("defaultWarehouseId").GetGuid().Should().Be(s.Raw, "hàng khô → kho nguyên liệu");

            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = s.Raw, vehicleTemperatureC = -20m,
                listLine = new object[]
                {
                    new { ingredientId = rice, listPurchaseOrderLineId = new[] { aRice, bRice }, receivedQuantity = 14m, supplierDeclaredQuantity = 15m },
                    new { ingredientId = shrimp, listPurchaseOrderLineId = new[] { aShrimp }, receivedQuantity = 3m, warehouseId = s.Frozen },
                },
            })).Ok();
            var receipts = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().Where(r => r.SupplierId == s.Sup).ToListAsync());
            receipts.Select(r => (r.PurchaseOrderId, r.WarehouseId)).Should().BeEquivalentTo(new[] { ((Guid?)poA, s.Raw), ((Guid?)poA, s.Frozen), ((Guid?)poB, s.Raw) }, "gom theo đơn + kho");
            var grLines = await f.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().Where(l => l.IngredientId == rice).ToListAsync());
            grLines.Select(l => (l.ReceivedQuantity, l.SupplierDeclaredQuantity)).Should().BeEquivalentTo(new[] { (10m, (decimal?)10.714m), (4m, (decimal?)4.286m) });
            var detail = (await c.GetResultAsync($"/api/GoodsReceipt/GetDetail?id={receipts.Single(r => r.PurchaseOrderId == poA && r.WarehouseId == s.Raw).Id}")).Ok();
            detail.GetProperty("listLine")[0].GetProperty("declaredDifference").GetDecimal().Should().Be(-0.714m);

            // Kho dòng không còn hoạt động → báo lỗi.
            var ghost = Guid.NewGuid();
            await f.SeedAsync(db => { db.Warehouse.Add(new Warehouse { Id = ghost, Code = "K13-X", Name = "Kho ngừng", WarehouseType = "RAW", Status = "Inactive" }); return Task.CompletedTask; });
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new { warehouseId = s.Raw, listLine = new object[] { new { ingredientId = rice, listPurchaseOrderLineId = new[] { bRice }, receivedQuantity = 2m, warehouseId = ghost } } }))
                .Fail("không còn hoạt động");
        }

        [Fact]
        public async Task Send_to_prep_groups_daily_draft_blocks_duplicate_and_needs_prep_mode()
        {
            using var off = NewFactory();
            var s0 = await SeedBaseAsync(off);
            using (var c0 = off.CreateAuthorizedClient())
            {
                (await PostJson(c0, "/api/GoodsReceipt/SendToPrep", new { id = Guid.NewGuid() })).Fail("chưa bật sơ chế");
            }

            using var f = NewFactory("MEASURE");
            var s = await SeedBaseAsync(f);
            var chicken = await SeedIngredientAsync(f, s, "GA13", "DRY", requiresPrep: true);
            var salt = await SeedIngredientAsync(f, s, "MUOI13P", "DRY");
            var onion = await SeedIngredientAsync(f, s, "HANH13P", "DRY", requiresPrep: true); // cần sơ chế nhưng chưa có mã sơ chế
            var prepped = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "GA13-SC", Name = "Gà 13 (sơ chế)", BaseUnitId = s.Kg, StorageType = "DRY", ProcessState = "PREPPED", SourceIngredientId = chicken, Status = "Active" });
                return Task.CompletedTask;
            });
            var (_, l1) = await SeedPoAsync(f, s, chicken, 10, "PO-13P");
            Guid l1Salt = Guid.NewGuid(), l1Onion = Guid.NewGuid();
            var po1 = await f.QueryAsync(db => db.PurchaseOrderLine.AsNoTracking().Where(l => l.Id == l1).Select(l => l.PurchaseOrderId).SingleAsync());
            await f.SeedAsync(db =>
            {
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = l1Salt, PurchaseOrderId = po1, IngredientId = salt, Quantity = 2, UnitId = s.Kg, UomId = s.Kg, UnitPrice = 10_000, LineAmount = 20_000, Amount = 20_000 });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = l1Onion, PurchaseOrderId = po1, IngredientId = onion, Quantity = 1, UnitId = s.Kg, UomId = s.Kg, UnitPrice = 10_000, LineAmount = 10_000, Amount = 10_000 });
                return Task.CompletedTask;
            });
            var (_, l2) = await SeedPoAsync(f, s, chicken, 5, "PO-13Q");
            using var c = f.CreateAuthorizedClient();

            var res = (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = s.Raw,
                listLine = new object[]
                {
                    new { ingredientId = chicken, listPurchaseOrderLineId = new[] { l1, l2 }, receivedQuantity = 15m },
                    new { ingredientId = salt, listPurchaseOrderLineId = new[] { l1Salt }, receivedQuantity = 2m },
                    new { ingredientId = onion, listPurchaseOrderLineId = new[] { l1Onion }, receivedQuantity = 1m },
                },
            })).Ok();
            res.GetProperty("prepSuggested").GetBoolean().Should().BeTrue();
            var receipts = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().Where(r => r.SupplierId == s.Sup).OrderBy(r => r.ReceiptNumber).ToListAsync());
            receipts.Should().HaveCount(2).And.OnlyContain(r => r.Status == "Posted");
            var d1 = (await c.GetResultAsync($"/api/GoodsReceipt/GetDetail?id={receipts[0].Id}")).Ok();
            d1.GetProperty("canSendToPrep").GetBoolean().Should().BeTrue();
            d1.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == onion).GetProperty("hasPreppedForm").GetBoolean().Should().BeFalse();
            var onionLine = await f.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().SingleAsync(l => l.IngredientId == onion));
            (await PostJson(c, "/api/GoodsReceipt/SendToPrep", new { id = receipts[0].Id, listGoodsReceiptLineId = new[] { onionLine.Id } })).Fail("chưa có mã dạng Đã sơ chế");

            var sent = (await PostJson(c, "/api/GoodsReceipt/SendToPrep", new { id = receipts[0].Id })).Ok();
            sent.GetProperty("lineCount").GetInt32().Should().Be(1, "chỉ dòng Cần sơ chế có mã sơ chế (gà); muối không cần, hành chưa có mã sơ chế → bỏ qua");
            sent.GetProperty("listPrepOrderNumber")[0].GetString().Should().StartWith("SC-340710-");
            (await PostJson(c, "/api/GoodsReceipt/SendToPrep", new { id = receipts[0].Id })).Fail("chưa có mã dạng Đã sơ chế"); // gà đã giao, chỉ còn hành chưa có mã sơ chế
            var chickenLine = await f.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().SingleAsync(l => l.GoodsReceiptId == receipts[0].Id && l.IngredientId == chicken));
            (await PostJson(c, "/api/GoodsReceipt/SendToPrep", new { id = receipts[0].Id, listGoodsReceiptLineId = new[] { chickenLine.Id } })).Fail("đã giao sơ chế");
            var saltLine = await f.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().SingleAsync(l => l.IngredientId == salt));
            (await PostJson(c, "/api/GoodsReceipt/SendToPrep", new { id = receipts[0].Id, listGoodsReceiptLineId = new[] { saltLine.Id } })).Fail("không thuộc diện sơ chế");

            (await PostJson(c, "/api/GoodsReceipt/SendToPrep", new { id = receipts[1].Id })).Ok();
            var orders = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().ToListAsync());
            orders.Should().ContainSingle("gom vào phiếu Nháp cùng ngày / nguyên liệu / kho");
            (orders[0].Status, orders[0].Mode, orders[0].InputQuantity, orders[0].PreppedIngredientId).Should().Be(("Draft", "MEASURE", (decimal?)15m, (Guid?)prepped));
            (await f.QueryAsync(db => db.PrepOrderLine.CountAsync(l => l.PrepOrderId == orders[0].Id && l.LotId != null && l.SupplierId == s.Sup))).Should().Be(2);
            var d1b = (await c.GetResultAsync($"/api/GoodsReceipt/GetDetail?id={receipts[0].Id}")).Ok();
            d1b.GetProperty("canSendToPrep").GetBoolean().Should().BeFalse();
            d1b.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == chicken).GetProperty("prepOrderNumber").GetString().Should().Be(orders[0].PrepOrderNumber);
        }
    }
}

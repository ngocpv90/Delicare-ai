using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Purchasing.Xnk1CKit;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// XNK-1.5 (làn C – D-218 b, c, l): loại hàng từng dòng; hàng tươi khai sai danh mục → giữ lô + việc cho người quản danh mục; hạn dùng đã qua → chặn, &lt; 30 ngày → cảnh báo;
    /// đơn vị mua ≠ đơn vị kho → quy đổi / bắt buộc số kho; giao thiếu chọn từng món; sau commit gọi hợp đồng "hàng vừa vào tồn" (nhận hàng khô + nhập kho sau sơ chế).
    /// </summary>
    public class Xnk1CReceiveTests
    {
        private static async Task<JsonElement> BundleLineAsync(Xnk1CKit k, HttpClient c, Guid ing)
            => (await c.GetResultAsync($"/api/PurchaseOrder/GetReceivingBundle?supplierId={k.Sup}")).Ok().GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == ing);

        [Fact]
        public async Task Bundle_states_kind_per_line_and_flags_misdeclared_fresh_goods()
        {
            using var k = new Xnk1CKit("FULL");
            Guid dry = await k.IngredientAsync("XC-KHO1"), meat = await k.IngredientAsync("XC-THIT1", requiresPrep: true, withPrepped: true), bad = await k.IngredientAsync("XC-SAI1", requiresPrep: true);
            await k.PoAsync("PO-XC1", (dry, 5, k.Kg, 10_000), (meat, 5, k.Kg, 10_000), (bad, 5, k.Kg, 10_000));
            using var c = k.Client();

            var l = await BundleLineAsync(k, c, dry);
            (l.GetProperty("prepKind").GetString(), l.GetProperty("prepKindName").GetString()).Should().Be(("DRY", "Không cần sơ chế"));
            l.GetProperty("catalogProblem").ValueKind.Should().Be(JsonValueKind.Null);
            l = await BundleLineAsync(k, c, meat);
            (l.GetProperty("prepKind").GetString(), l.GetProperty("prepKindName").GetString()).Should().Be(("PREP", "Cần sơ chế"));
            l = await BundleLineAsync(k, c, bad);
            l.GetProperty("prepKind").GetString().Should().Be("PREP", "khai sai → mặc định cho qua sơ chế");
            l.GetProperty("catalogProblem").GetString().Should().Contain("chưa có mã đã sơ chế");
        }

        [Fact]
        public async Task Misdeclared_fresh_goods_are_held_with_task_then_released_after_catalog_fix()
        {
            using var k = new Xnk1CKit("FULL");
            Guid bad = await k.IngredientAsync("XC-SAI2", requiresPrep: true);
            var (_, lines) = await k.PoAsync("PO-XC2", (bad, 5, k.Kg, 10_000));
            using var c = k.Client();

            var res = (await k.ReceiveAsync(c, bad, lines[0], 5m)).Ok();
            res.GetProperty("listCatalogProblem").EnumerateArray().Single().GetString().Should().Contain("đã giao việc cho người quản danh mục");
            var lot = await k.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(m => m.IngredientId == bad));
            lot.Status.Should().Be(MaterialLotStatus.OnHold, "không vào tồn dùng được khi danh mục khai sai");
            lot.Note.Should().Contain("[CHO_DANH_MUC]");
            k.Spy.Calls.SelectMany(x => x.IngredientIds).Should().NotContain(bad, "hàng giữ chưa vào tồn – không cập nhật phiếu xuất ca");
            string key = "CATALOG:PREP:" + bad.ToString("N");
            var task = await k.QueryAsync(db => db.WorkTask.AsNoTracking().SingleAsync(t => t.SourceKey == key));
            (task.SourceType, task.Status).Should().Be(("AGENT", "NEW"));
            task.SourceRoute.Should().Be("#/scm-ingredient");

            // Còn sai → không gỡ.
            (await PostJson(c, "/api/GoodsReceipt/ReleaseCatalogHold", new { })).Fail("vẫn khai thiếu");

            // Người quản danh mục khai lại: hàng không cần sơ chế → gỡ giữ, vào tồn, cập nhật phiếu xuất ca, việc tự đóng.
            await k.SeedAsync(async db => (await db.Ingredient.FirstAsync(i => i.Id == bad)).RequiresPrep = false);
            (await PostJson(c, "/api/GoodsReceipt/ReleaseCatalogHold", new { listMaterialLotId = new[] { lot.Id } })).Ok().GetInt32().Should().Be(1);
            (await k.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(m => m.Id == lot.Id))).Status.Should().Be(MaterialLotStatus.Available);
            k.Spy.Calls.Should().Contain(x => x.IngredientIds.Contains(bad) && x.Source == StockArrivalSource.GoodsReceipt);
            (await k.QueryAsync(db => db.WorkTask.AsNoTracking().SingleAsync(t => t.SourceKey == key))).Status.Should().Be("AUTO_CLOSED");
            (await c.GetResultAsync("/api/GoodsReceipt/GetCatalogProblems")).Ok();
        }

        [Fact]
        public async Task Dry_receipt_calls_shift_sync_after_commit_and_sync_failure_only_warns()
        {
            using var k = new Xnk1CKit();
            Guid dry = await k.IngredientAsync("XC-KHO3");
            var (_, lines) = await k.PoAsync("PO-XC3", (dry, 20, k.Kg, 10_000));
            using var c = k.Client();

            var res = (await k.ReceiveAsync(c, dry, lines[0], 10m)).Ok();
            var receipt = await k.QueryAsync(db => db.GoodsReceipt.AsNoTracking().SingleAsync(r => r.SupplierId == k.Sup));
            receipt.Status.Should().Be("Posted");
            var call = k.Spy.Calls.Should().ContainSingle().Subject;
            (call.Source, call.SourceId, call.SourceNumber).Should().Be((StockArrivalSource.GoodsReceipt, (Guid?)receipt.Id, receipt.ReceiptNumber));
            call.IngredientIds.Should().Equal(dry);
            res.GetProperty("listShiftIssueNumber").EnumerateArray().Select(x => x.GetString()).Should().Equal("XC-XK-0001");

            k.Spy.Throw = true;
            res = (await k.ReceiveAsync(c, dry, lines[0], 5m)).Ok();
            res.GetRawText().Should().Contain("Chưa tự cập nhật được phiếu xuất ca", "lỗi đồng bộ chỉ là cảnh báo");
            (await k.QueryAsync(db => db.GoodsReceipt.CountAsync(r => r.SupplierId == k.Sup && r.Status == "Posted"))).Should().Be(2);
        }

        [Fact]
        public async Task Prep_goods_sync_only_after_prep_intake_with_prepped_code()
        {
            using var k = new Xnk1CKit("FULL");
            Guid meat = await k.IngredientAsync("XC-THIT4", requiresPrep: true, withPrepped: true);
            Guid prepped = await k.QueryAsync(db => db.Ingredient.Where(i => i.SourceIngredientId == meat).Select(i => i.Id).SingleAsync());
            var (_, lines) = await k.PoAsync("PO-XC4", (meat, 10, k.Kg, 100_000));
            using var c = k.Client();

            (await k.ReceiveAsync(c, meat, lines[0], 10m)).Ok();
            k.Spy.Calls.Should().BeEmpty("hàng cần sơ chế chưa vào tồn khi nhận");
            var order = await k.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync(p => p.IngredientId == meat));
            (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = order.Id, outputQuantity = 8m })).Ok();
            (await PostJson(c, "/api/PrepOrder/Post", new { id = order.Id })).Ok();
            var call = k.Spy.Calls.Should().ContainSingle().Subject;
            (call.Source, call.SourceId, call.SourceNumber).Should().Be((StockArrivalSource.PrepIntake, (Guid?)order.Id, order.PrepOrderNumber));
            call.IngredientIds.Should().Equal(prepped);
        }

        [Fact]
        public async Task Expired_goods_are_blocked_and_short_expiry_only_warns()
        {
            using var k = new Xnk1CKit();
            Guid milk = await k.IngredientAsync("XC-SUA5", expiry: true, shelfLife: 180);
            var (_, lines) = await k.PoAsync("PO-XC5", (milk, 10, k.Kg, 10_000));
            using var c = k.Client();

            (await k.ReceiveAsync(c, milk, lines[0], 10m, expiry: Today.AddDays(-1))).Fail("đã qua ngày nhận");
            (await k.QueryAsync(db => db.GoodsReceipt.CountAsync(r => r.SupplierId == k.Sup))).Should().Be(0);
            var res = (await k.ReceiveAsync(c, milk, lines[0], 10m, expiry: Today.AddDays(10))).Ok();
            res.GetRawText().Should().Contain("chỉ còn 10 ngày");
        }

        [Fact]
        public async Task Purchase_unit_differs_requires_stock_quantity_or_converts_and_posts_in_stock_unit()
        {
            using var k = new Xnk1CKit();
            Guid noConv = await k.IngredientAsync("XC-DAU6"), conv = await k.IngredientAsync("XC-DUONG6");
            var (_, l1) = await k.PoAsync("PO-XC6A", (noConv, 2, k.Box, 120_000));
            using var c = k.Client();

            var line = await BundleLineAsync(k, c, noConv);
            line.GetProperty("needsStockQuantity").GetBoolean().Should().BeTrue();
            line.GetProperty("stockUnitName").GetString().Should().Be("kg");
            (await k.ReceiveAsync(c, noConv, l1[0], 2m)).Fail("nhập số theo đơn vị kho");
            (await k.ReceiveAsync(c, noConv, l1[0], 2m, stockQuantity: 24m)).Ok();
            var tx = await k.QueryAsync(db => db.InventoryTransaction.AsNoTracking().SingleAsync(t => t.IngredientId == noConv && t.TransactionType == "RECEIPT"));
            (tx.UnitId, tx.QuantityIn, tx.UnitCost).Should().Be((k.Kg, 24m, (decimal?)10_000m), "sổ kho theo kg, giữ tổng tiền");
            (await k.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().SingleAsync(g => g.IngredientId == noConv))).UnitId.Should().Be(k.Box, "phiếu nhận giữ đơn vị mua");

            await k.SeedAsync(db =>
            {
                db.UomConversion.Add(new UomConversion { Id = Guid.NewGuid(), FromUnitId = k.Box, ToUnitId = k.Kg, FromUomId = k.Box, ToUomId = k.Kg, ConversionFactor = 12m, IsActive = true, Status = "Active" });
                return Task.CompletedTask;
            });
            var (_, l2) = await k.PoAsync("PO-XC6B", (conv, 1, k.Box, 120_000));
            line = await BundleLineAsync(k, c, conv);
            (line.GetProperty("needsStockQuantity").GetBoolean(), line.GetProperty("stockFactor").GetDecimal()).Should().Be((false, 12m));
            (await k.ReceiveAsync(c, conv, l2[0], 1m)).Ok();
            tx = await k.QueryAsync(db => db.InventoryTransaction.AsNoTracking().SingleAsync(t => t.IngredientId == conv && t.TransactionType == "RECEIPT"));
            (tx.UnitId, tx.QuantityIn, tx.UnitCost).Should().Be((k.Kg, 12m, (decimal?)10_000m));
        }

        [Fact]
        public async Task Short_delivery_is_decided_per_item_and_order_closes_only_when_nothing_is_left()
        {
            using var k = new Xnk1CKit();
            Guid a = await k.IngredientAsync("XC-A7"), b = await k.IngredientAsync("XC-B7");
            var (po, lines) = await k.PoAsync("PO-XC7", (a, 10, k.Kg, 10_000), (b, 10, k.Kg, 10_000));
            using var c = k.Client();

            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = k.Wh,
                listLine = new object[]
                {
                    new { ingredientId = a, listPurchaseOrderLineId = new[] { lines[0] }, receivedQuantity = 6m, entryMethod = "TYPED", shortDecision = "CLOSE" },
                    new { ingredientId = b, listPurchaseOrderLineId = new[] { lines[1] }, receivedQuantity = 6m, entryMethod = "TYPED", shortDecision = "TOP_UP" },
                },
            })).Ok();
            (await k.QueryAsync(db => db.PurchaseOrderLine.AsNoTracking().SingleAsync(l => l.Id == lines[0]))).Note.Should().Contain("[DONG_THIEU:4]");
            var order = await k.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.Id == po));
            (order.Status, order.ShortClosed).Should().Be(("PartiallyReceived", false), "món B còn chờ NCC giao bù – không đóng cả đơn");
            var bundle = (await c.GetResultAsync($"/api/PurchaseOrder/GetReceivingBundle?supplierId={k.Sup}")).Ok().GetProperty("listLine").EnumerateArray().ToList();
            bundle.Select(l => l.GetProperty("ingredientId").GetGuid()).Should().Equal(b);
            bundle[0].GetProperty("remaining").GetDecimal().Should().Be(4m);
            (await k.QueryAsync(db => db.SupplierIssue.AsNoTracking().SingleAsync(i => i.PurchaseOrderId == po && i.IssueType == "SHORTAGE"))).Description.Should().Contain("đóng phần thiếu").And.Contain("chờ NCC giao bù");

            (await k.ReceiveAsync(c, b, lines[1], 4m)).Ok();
            order = await k.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.Id == po));
            (order.Status, order.ShortClosed).Should().Be(("Closed", true), "B giao bù đủ, A đã đóng phần thiếu → đơn đóng");
        }
    }
}

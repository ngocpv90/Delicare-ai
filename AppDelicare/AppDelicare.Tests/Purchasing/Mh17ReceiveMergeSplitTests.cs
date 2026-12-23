using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Integration.PurchaseSlipTestHelpers;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// MH-1.7 (D-217 h): kho nhận hàng theo đơn gộp / tách. Đơn gộp (gà 40 + 10 = 50) → 1 phiếu nhận, 1 lô, 1 mã tem; phần đã gộp chưa báo NCC / phiếu chờ CEO duyệt
    /// hiện "Đang chờ thêm" và không tính giao thiếu; đơn tách là dòng riêng, phiếu nhận riêng.
    /// </summary>
    public class Mh17ReceiveMergeSplitTests
    {
        private static readonly DateTime Now = new(2027, 3, 1, 9, 0, 0);
        private static readonly DateTime D2 = Now.Date.AddDays(2);

        private static object Body(Guid ing, decimal qty, Guid unit, Guid sup, string choice) => new
        {
            note = "[DEMO] MH-1.7",
            listLine = new[] { new { ingredientId = ing, requiredDate = D2.ToString("yyyy-MM-dd"), quantity = qty, unitId = unit, supplierId = sup } },
            listMerge = new object[] { new { supplierId = sup, day = D2.ToString("yyyy-MM-dd"), choice } },
        };

        private static async Task<(InMemoryApiFactory F, HttpClient Admin, Guid Unit, Guid Ing, Guid Sup, Guid Wh, PurchaseOrder Sent)> SentOrderAsync()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            var s = await f.SeedPricedAsync("M17" + Guid.NewGuid().ToString("N")[..4], 1, 1);
            Guid wh = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K17" + wh.ToString("N")[..4], Name = "Kho 1.7", Status = "Active" });
                return Task.CompletedTask;
            });
            var admin = f.CreateAuthorizedClient();
            await admin.CreateApprovedSlipAsync(new SlipLine(s.Ingredients[0], D2, 40m, s.Unit, s.Suppliers[0]));
            var po = await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.SupplierId == s.Suppliers[0] && !p.IsDeleted));
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseOrder/MarkSentGroup", new { listPurchaseOrderId = new[] { po.Id }, channel = "ZALO", note = "[DEMO]" }))).Ok();
            return (f, admin, s.Unit, s.Ingredients[0], s.Suppliers[0], wh, await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.Id == po.Id)));
        }

        private static async Task<List<JsonElement>> LinesAsync(HttpClient c, Guid sup, Guid ing)
            => [.. (await c.GetResultAsync($"/api/PurchaseOrder/GetReceivingBundle?supplierId={sup}")).Ok().GetProperty("listLine").EnumerateArray().Where(l => l.GetProperty("ingredientId").GetGuid() == ing)];

        private static Guid[] PartLines(JsonElement line) => [.. line.GetProperty("listPart").EnumerateArray().Select(p => p.GetProperty("purchaseOrderLineId").GetGuid())];

        [Fact]
        public async Task Merged_order_40_plus_10_receives_as_one_receipt_one_lot_and_shows_unnotified_part()
        {
            var (f, admin, unit, ing, sup, wh, sent) = await SentOrderAsync();
            using var _ = f; using var __ = admin;
            var slip = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body(ing, 10m, unit, sup, "MERGE")))).Ok();

            // Phiếu gộp chưa duyệt: còn phải nhận 40, chờ CEO duyệt 10.
            var line = (await LinesAsync(admin, sup, ing)).Should().ContainSingle().Subject;
            line.GetProperty("remaining").GetDecimal().Should().Be(40m);
            line.GetProperty("pendingApprove").GetDecimal().Should().Be(10m);
            line.GetProperty("waitText").GetString().Should().Be("Đang chờ thêm: 10 kg chờ CEO duyệt");

            (await admin.DecideSlipAsync(slip.SlipId(), true)).Ok();
            // Đã duyệt, chưa báo NCC: một dòng 50, phần 10 chưa báo NCC.
            line = (await LinesAsync(admin, sup, ing)).Should().ContainSingle().Subject;
            line.GetProperty("remaining").GetDecimal().Should().Be(50m);
            (line.GetProperty("notNotified").GetDecimal(), line.GetProperty("pendingApprove").GetDecimal()).Should().Be((10m, 0m));
            line.GetProperty("waitText").GetString().Should().Be("Đang chờ thêm: 10 kg chưa báo NCC");
            line.GetProperty("splitOrderId").ValueKind.Should().Be(JsonValueKind.Null);

            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseOrder/MarkSentGroup", new { listPurchaseOrderId = new[] { sent.Id }, channel = "ZALO", note = "[DEMO]" }))).Ok();
            line = (await LinesAsync(admin, sup, ing)).Should().ContainSingle().Subject;
            (line.GetProperty("notNotified").GetDecimal(), line.GetProperty("waitText").ValueKind).Should().Be((0m, JsonValueKind.Null));

            f.Clock.FixedNow = D2.AddHours(8);
            var res = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = wh, conclude = true,
                listLine = new object[] { new { ingredientId = ing, listPurchaseOrderLineId = PartLines(line), receivedQuantity = 50m, entryMethod = "TYPED" } },
            }))).Ok();
            res.GetProperty("listReceipt").GetArrayLength().Should().Be(1, "đơn gộp → 1 phiếu nhận");
            var receipts = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().Where(r => r.SupplierId == sup && !r.IsDeleted).ToListAsync());
            receipts.Should().ContainSingle().Which.PurchaseOrderId.Should().Be(sent.Id);
            var grLines = await f.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().Where(l => l.GoodsReceiptId == receipts[0].Id && !l.IsDeleted).ToListAsync());
            grLines.Should().ContainSingle().Which.ReceivedQuantity.Should().Be(50m);
            var lots = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().Where(m => m.GoodsReceiptLineId == grLines[0].Id && !m.IsDeleted).ToListAsync());
            lots.Should().ContainSingle("1 lô, 1 mã tem cho mặt hàng");
        }

        [Fact]
        public async Task Receiving_only_what_supplier_was_told_is_not_a_shortage()
        {
            var (f, admin, unit, ing, sup, wh, _) = await SentOrderAsync();
            using var __ = f; using var ___ = admin;
            var slip = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body(ing, 10m, unit, sup, "MERGE")))).Ok();
            (await admin.DecideSlipAsync(slip.SlipId(), true)).Ok();
            var line = (await LinesAsync(admin, sup, ing)).Single();

            f.Clock.FixedNow = D2.AddHours(8);
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = wh,
                listLine = new object[] { new { ingredientId = ing, listPurchaseOrderLineId = PartLines(line), receivedQuantity = 40m, entryMethod = "TYPED" } },
            }))).Ok();
            (await f.QueryAsync(db => db.SupplierIssue.CountAsync(i => i.SupplierId == sup && i.IssueType == "SHORTAGE"))).Should().Be(0, "10 kg chưa báo NCC – NCC giao đủ phần đã biết");
            var after = (await LinesAsync(admin, sup, ing)).Single();
            after.GetProperty("remaining").GetDecimal().Should().Be(10m, "phần chưa báo vẫn còn chờ nhận");
        }

        [Fact]
        public async Task Split_order_is_its_own_line_and_receipt()
        {
            var (f, admin, unit, ing, sup, wh, sent) = await SentOrderAsync();
            using var _ = f; using var __ = admin;
            var slip = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body(ing, 10m, unit, sup, "SPLIT")))).Ok();
            (await admin.DecideSlipAsync(slip.SlipId(), true)).Ok();
            var split = await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.SupplierId == sup && p.SupplementOfId == sent.Id && !p.IsDeleted));

            var bundle = (await admin.GetResultAsync($"/api/PurchaseOrder/GetReceivingBundle?supplierId={sup}")).Ok();
            var o = bundle.GetProperty("listOrder").EnumerateArray().Single(x => x.GetProperty("purchaseOrderId").GetGuid() == split.Id);
            o.GetProperty("isSplit").GetBoolean().Should().BeTrue();
            o.GetProperty("splitOfNumber").GetString().Should().Be(sent.PurchaseOrderNumber);
            bundle.GetProperty("listOrder").EnumerateArray().Single(x => x.GetProperty("purchaseOrderId").GetGuid() == sent.Id).GetProperty("isSplit").GetBoolean().Should().BeFalse();

            var lines = await LinesAsync(admin, sup, ing);
            lines.Should().HaveCount(2, "đơn tách nhận riêng – không gộp dòng");
            var sl = lines.Single(l => l.GetProperty("splitOrderId").ValueKind != JsonValueKind.Null);
            sl.GetProperty("splitOrderId").GetGuid().Should().Be(split.Id);
            sl.GetProperty("remaining").GetDecimal().Should().Be(10m);
            sl.GetProperty("key").GetString().Should().EndWith("." + split.Id.ToString("N"));
            lines.Single(l => l.GetProperty("splitOrderId").ValueKind == JsonValueKind.Null).GetProperty("remaining").GetDecimal().Should().Be(40m);

            f.Clock.FixedNow = D2.AddHours(8);
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = wh,
                listLine = new object[] { new { ingredientId = ing, listPurchaseOrderLineId = PartLines(sl), receivedQuantity = 10m, entryMethod = "TYPED" } },
            }))).Ok().GetProperty("listReceipt").GetArrayLength().Should().Be(1);
            (await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().Where(r => r.SupplierId == sup && !r.IsDeleted).Select(r => r.PurchaseOrderId).ToListAsync()))
                .Should().Equal(split.Id);
            (await LinesAsync(admin, sup, ing)).Should().ContainSingle().Which.GetProperty("remaining").GetDecimal().Should().Be(40m, "đơn gốc chưa nhận, vẫn mở");
        }
    }
}

using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// PREP-2 (D-194 gói 4): gỡ dòng nhập trùng / số lẻ trong phiếu sơ chế (chạy thử → thật → chạy lại = 0); ngưỡng làm tròn đóng dòng đơn mua;
    /// ngưỡng sự cố giao thiếu; mốc so hao hụt khi chưa có lịch sử; thông báo lỗi lô thiếu tồn rõ cách gỡ.
    /// </summary>
    public class Prep2IntegrityTests
    {
        private static readonly DateTime Today = new(2034, 10, 4);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private sealed record Ctx(InMemoryApiFactory F, Guid Wh, Guid Chicken, Guid Po, Guid PoLine);

        private static async Task<Ctx> ArrangeAsync()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(7);
            f.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            f.Settings["BusinessRules:Prep:Mode"] = "FULL";
            f.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "0";
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), sup = Guid.NewGuid(), chicken = Guid.NewGuid(), prepped = Guid.NewGuid(), po = Guid.NewGuid(), line = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "P2", Name = "Kho mát P2", WarehouseType = "COLD", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-P2", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "SP2", Name = "NCC P2", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = chicken, Code = "GAP2", Name = "Gà P2", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, LotControl = true, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "GAP2-SC", Name = "Gà P2 (sơ chế)", BaseUnitId = kg, StorageType = "DRY", ProcessState = "PREPPED", SourceIngredientId = chicken, Status = "Active", ShelfLifeDays = 1 });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-P2", PONo = "PO-P2", SupplierId = sup, OrderDate = Today.AddDays(-2), ExpectedDeliveryDate = Today.AddHours(9), Status = "Approved" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = line, PurchaseOrderId = po, IngredientId = chicken, Quantity = 100m, UnitId = kg, UomId = kg, UnitPrice = 70_000m, LineAmount = 7_000_000m, Amount = 7_000_000m });
                return Task.CompletedTask;
            });
            return new Ctx(f, wh, chicken, po, line);
        }

        private static async Task ReceiveAsync(Ctx x, HttpClient c, decimal qty) =>
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh,
                listLine = new object[] { new { ingredientId = x.Chicken, listPurchaseOrderLineId = new[] { x.PoLine }, receivedQuantity = qty } },
            })).Ok();

        [Fact]
        public async Task RepairLines_dry_run_changes_nothing_real_run_removes_duplicate_and_dust_and_second_run_is_zero()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            await ReceiveAsync(x, c, 100m);
            var orig = await f.QueryAsync(db => db.PrepOrderLine.AsNoTracking().SingleAsync());

            // Dữ liệu hỏng như SC-261213-0009: dòng nhập trùng (lập sau 1 giây) + dòng số lẻ.
            await f.SeedAsync(db =>
            {
                db.PrepOrderLine.Add(new PrepOrderLine { Id = Guid.NewGuid(), PrepOrderId = orig.PrepOrderId, GoodsReceiptLineId = orig.GoodsReceiptLineId, LotId = orig.LotId, InputQuantity = orig.InputQuantity, UnitCost = orig.UnitCost, InputAmount = orig.InputAmount, CreatedDate = orig.CreatedDate.AddSeconds(1) });
                db.PrepOrderLine.Add(new PrepOrderLine { Id = Guid.NewGuid(), PrepOrderId = orig.PrepOrderId, GoodsReceiptLineId = Guid.NewGuid(), InputQuantity = 0.0002m, CreatedDate = orig.CreatedDate.AddSeconds(2) });
                return Task.CompletedTask;
            });
            async Task<int> LiveLines() => await f.QueryAsync(db => db.PrepOrderLine.CountAsync(l => !l.IsDeleted));

            var dry = (await c.PostFormAsync("/api/PrepOrder/RepairLines", ("DryRun", true))).Ok();
            dry.GetProperty("duplicateRemoved").GetInt32().Should().Be(1);
            dry.GetProperty("dustRemoved").GetInt32().Should().Be(1);
            (await LiveLines()).Should().Be(3, "chạy thử không ghi");

            var real = (await c.PostFormAsync("/api/PrepOrder/RepairLines", ("DryRun", false))).Ok();
            real.GetProperty("duplicateRemoved").GetInt32().Should().Be(1);
            real.GetProperty("dustRemoved").GetInt32().Should().Be(1);
            (await LiveLines()).Should().Be(1);
            var kept = await f.QueryAsync(db => db.PrepOrderLine.AsNoTracking().SingleAsync(l => !l.IsDeleted));
            kept.Id.Should().Be(orig.Id, "giữ dòng lập trước");
            var order = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync());
            order.InputQuantity.Should().Be(100m, "cân trước tính lại theo dòng còn lại");

            var again = (await c.PostFormAsync("/api/PrepOrder/RepairLines", ("DryRun", false))).Ok();
            (again.GetProperty("duplicateRemoved").GetInt32() + again.GetProperty("dustRemoved").GetInt32() + again.GetProperty("orderCancelled").GetInt32()).Should().Be(0, "chạy lại = 0 việc");
        }

        [Fact]
        public async Task Receiving_within_rounding_closes_po_line_and_settle_is_idempotent()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            await ReceiveAsync(x, c, 99.9995m);
            (await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().Where(p => p.Id == x.Po).Select(p => p.Status).SingleAsync()))
                .Should().Be("Received", "thiếu 0,0005 kg ≤ ngưỡng làm tròn");
            var intake = (await c.GetResultAsync("/api/WarehouseToday/GetIntake")).Ok();
            intake.GetProperty("countWaitReceive").GetInt32().Should().Be(0, "không còn dòng chờ nhận số lẻ");

            // Dữ liệu cũ kẹt "Nhận một phần" → chuyển đổi đóng; chạy lại = 0.
            await f.SeedAsync(async db => (await db.PurchaseOrder.SingleAsync(p => p.Id == x.Po)).Status = "PartiallyReceived");
            (await c.PostFormAsync("/api/PurchaseOrder/SettleRemainders", ("DryRun", true))).Ok().GetProperty("orderClosed").GetInt32().Should().Be(1);
            (await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().Where(p => p.Id == x.Po).Select(p => p.Status).SingleAsync())).Should().Be("PartiallyReceived");
            (await c.PostFormAsync("/api/PurchaseOrder/SettleRemainders", ("DryRun", false))).Ok().GetProperty("orderClosed").GetInt32().Should().Be(1);
            (await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().Where(p => p.Id == x.Po).Select(p => p.Status).SingleAsync())).Should().Be("Received");
            (await c.PostFormAsync("/api/PurchaseOrder/SettleRemainders", ("DryRun", false))).Ok().GetProperty("orderClosed").GetInt32().Should().Be(0);
        }

        [Fact]
        public void Rounding_and_short_incident_thresholds()
        {
            var r = new ReceivingRulesOptions();
            r.Tolerance(100m).Should().Be(0.1m, "0,1 % của 100");
            r.Tolerance(0.5m).Should().Be(0.001m, "tối thiểu RoundingQuantity");
            r.IsShortIncident(100m, 99.95m).Should().BeFalse("trong làm tròn");
            r.IsShortIncident(100m, 99.7m).Should().BeFalse("thiếu 0,3 % < 0,5 %");
            r.IsShortIncident(10m, 9.95m).Should().BeFalse("thiếu 0,05 kg < 0,1 kg");
            r.IsShortIncident(100m, 98m).Should().BeTrue();
        }

        [Fact]
        public void Waste_baseline_uses_average_then_standard_then_general_cap()
        {
            var rules = new BusinessRulesOptions();
            PrepOrderService.CheckBaseline(20m, 10m, 15m, rules).Should().NotBeNull("lệch TB 10 > 5 điểm");
            PrepOrderService.CheckBaseline(12m, 10m, 30m, rules).Should().BeNull("TB ưu tiên hơn định mức");
            PrepOrderService.CheckBaseline(18m, null, 15m, rules).Should().BeNull("lệch định mức 3 ≤ 5");
            PrepOrderService.CheckBaseline(22m, null, 15m, rules)!.Value.Basis.Should().Contain("định mức");
            PrepOrderService.CheckBaseline(20m, null, null, rules).Should().BeNull("≤ ngưỡng chung 25 %");
            PrepOrderService.CheckBaseline(30m, null, null, rules)!.Value.Basis.Should().Contain("ngưỡng chung");
        }
    }
}

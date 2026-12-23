using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// KHO-FIX-1 (lỗi KHO-01 trên product): job Lô hết hạn (00:15) hủy cả tồn của lô đang nằm trong phiếu sơ chế Nháp (FULL) → Kho bấm Nhập kho báo
    /// "Lô … chỉ còn 0 kg để sơ chế". Hàng đang sơ chế mà lô quá hạn → giữ tồn, chặn nhập kho, chờ QA kết luận (D-220).
    /// </summary>
    public class KhoFix1ExpiryPrepTests
    {
        private static readonly DateTime Today = new(2034, 11, 6);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        internal sealed record Ctx(InMemoryApiFactory F, Guid Wh, Guid Kg, Guid Chicken, Guid Prepped, Guid PoLine);

        internal static async Task<Ctx> ArrangeAsync(string prepMode = "FULL")
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(7);
            f.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            f.Settings["BusinessRules:Prep:Mode"] = prepMode;
            f.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "0";
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), sup = Guid.NewGuid(), chicken = Guid.NewGuid(), prepped = Guid.NewGuid(), po = Guid.NewGuid(), line = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = Guid.NewGuid(), ChannelCode = "WEB", ChannelName = "Thông báo web", ProviderCode = "WEB", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "KF1", Name = "Kho mát KF1", WarehouseType = "COLD", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-KF1", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "SKF1", Name = "NCC KF1", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = chicken, Code = "GAKF1", Name = "Gà KF1", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, LotControl = true, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "GAKF1-SC", Name = "Gà KF1 (sơ chế)", BaseUnitId = kg, StorageType = "DRY", ProcessState = "PREPPED", SourceIngredientId = chicken, Status = "Active", ShelfLifeDays = 1 });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-KF1", PONo = "PO-KF1", SupplierId = sup, OrderDate = Today.AddDays(-2), ExpectedDeliveryDate = Today.AddHours(9), Status = "Approved" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = line, PurchaseOrderId = po, IngredientId = chicken, Quantity = 300m, UnitId = kg, UomId = kg, UnitPrice = 70_000m, LineAmount = 21_000_000m, Amount = 21_000_000m });
                return Task.CompletedTask;
            });
            return new Ctx(f, wh, kg, chicken, prepped, line);
        }

        /// <summary>Nhận hàng (mặc định tự giao sơ chế); hạn lô thô = <paramref name="expiry"/>. Trả lô vừa nhận.</summary>
        internal static async Task<Guid> ReceiveAsync(Ctx x, HttpClient c, decimal qty, DateTime expiry, bool? sendToPrep = null)
        {
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh,
                listLine = new object[] { new { ingredientId = x.Chicken, listPurchaseOrderLineId = new[] { x.PoLine }, receivedQuantity = qty, sendToPrep } },
            })).Ok();
            Guid lotId = await x.F.QueryAsync(db => db.MaterialLot.AsNoTracking().Where(l => l.IngredientId == x.Chicken).OrderByDescending(l => l.CreatedDate).Select(l => l.Id).FirstAsync());
            await x.F.SeedAsync(async db => (await db.MaterialLot.SingleAsync(l => l.Id == lotId)).ExpiryDate = expiry);
            return lotId;
        }

        internal static Task<decimal> OnHandAsync(Ctx x, Guid lotId) =>
            x.F.QueryAsync(db => db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.MaterialLotId == lotId).SumAsync(b => b.OnHandQuantity));

        internal static Task<int> WasteCountAsync(Ctx x, Guid lotId) =>
            x.F.QueryAsync(db => db.InventoryTransaction.AsNoTracking().CountAsync(t => t.MaterialLotId == lotId && t.TransactionType == "WASTE"));

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Expiry_job_keeps_stock_and_status_of_lot_in_draft_prep_and_says_why(bool weighed)
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            Guid lot = await ReceiveAsync(x, c, 100m, Today.AddDays(1));
            var order = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync());
            if (weighed)
            {
                (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = order.Id, outputQuantity = 60m })).Ok();
            }
            string? statusBefore = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().Where(l => l.Id == lot).Select(l => l.Status).SingleAsync());

            f.Clock.FixedNow = Today.AddDays(3).AddMinutes(15);
            var preview = (await c.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", true))).Ok();
            var item = preview.GetProperty("listLot").EnumerateArray().Single(l => l.GetProperty("materialLotId").GetGuid() == lot);
            item.GetProperty("skippedReason").GetString().Should().Contain("sơ chế", "Xem trước cũng nêu lý do bỏ qua");

            for (int run = 0; run < 2; run++)
            {
                var res = (await c.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();
                res.GetProperty("listLot").EnumerateArray().Single(l => l.GetProperty("materialLotId").GetGuid() == lot)
                    .GetProperty("skippedReason").GetString().Should().Contain("sơ chế");
            }

            (await OnHandAsync(x, lot)).Should().Be(100m, "hàng đang sơ chế không bị job hủy tồn");
            (await WasteCountAsync(x, lot)).Should().Be(0);
            (await f.QueryAsync(db => db.MaterialLot.AsNoTracking().Where(l => l.Id == lot).Select(l => l.Status).SingleAsync())).Should().Be(statusBefore, "trạng thái lô không đổi");
        }

        [Fact]
        public async Task Expired_lot_not_in_prep_is_still_wasted_and_on_hold_lot_still_skipped()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            Guid free = await ReceiveAsync(x, c, 50m, Today.AddDays(1), sendToPrep: false);
            Guid held = await ReceiveAsync(x, c, 30m, Today.AddDays(1), sendToPrep: false);
            await f.SeedAsync(async db => (await db.MaterialLot.SingleAsync(l => l.Id == held)).Status = MaterialLotStatus.OnHold);

            f.Clock.FixedNow = Today.AddDays(3).AddMinutes(15);
            var res = (await c.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();

            (await OnHandAsync(x, free)).Should().Be(0m, "lô quá hạn không nằm trong sơ chế vẫn bị hủy như cũ");
            (await WasteCountAsync(x, free)).Should().Be(1);
            (await OnHandAsync(x, held)).Should().Be(30m, "lô tạm giữ vẫn bỏ qua");
            res.GetProperty("listLot").EnumerateArray().Single(l => l.GetProperty("materialLotId").GetGuid() == held)
                .GetProperty("skippedReason").GetString().Should().Be(ConstantHelper.Message.LotExpiryOnHoldSkipped);
        }

        internal static Task SeedPrepAsync(Ctx x, Guid lot, decimal qty, string number = "SC-KF1-P") => x.F.SeedAsync(db =>
        {
            Guid order = Guid.NewGuid();
            db.PrepOrder.Add(new PrepOrder { Id = order, PrepOrderNumber = number, IngredientId = x.Chicken, PreppedIngredientId = x.Prepped, WarehouseId = x.Wh, Status = PrepOrderStatus.Draft, Mode = "FULL", InputQuantity = qty, PrepDate = Today });
            db.PrepOrderLine.Add(new PrepOrderLine { Id = Guid.NewGuid(), PrepOrderId = order, LotId = lot, InputQuantity = qty });
            return Task.CompletedTask;
        });

        [Fact]
        public async Task Disposal_never_takes_the_in_prep_part_even_when_given_to_prep_after_approval()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            f.Settings["BusinessRules:ApprovalBlockSelfApproval"] = "false";
            using var c = f.CreateAuthorizedClient();
            Guid lot = await ReceiveAsync(x, c, 100m, Today.AddDays(5), sendToPrep: false);
            object Body(decimal q) => new { warehouseId = x.Wh, ingredientId = x.Chicken, materialLotId = lot, quantity = q, reason = "Hàng dập nát" };

            Guid id = (await PostJson(c, "/api/StockDisposal/Propose", Body(30m))).Ok().GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", id), ("Approve", true), ("Note", "Đồng ý"))).Ok();
            // Sau lúc duyệt, Kho giao 90 / 100 cho sơ chế → chỉ còn 10 ngoài sơ chế.
            await SeedPrepAsync(x, lot, 90m);
            (await c.PostFormAsync("/api/StockDisposal/Confirm", ("Id", id))).Fail("đang sơ chế");
            (await OnHandAsync(x, lot)).Should().Be(100m);

            (await PostJson(c, "/api/StockDisposal/Propose", Body(20m))).Fail("đang sơ chế");
            Guid id2 = (await PostJson(c, "/api/StockDisposal/Propose", Body(10m))).Ok().GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", id2), ("Approve", true), ("Note", "Đồng ý"))).Ok();
            (await c.PostFormAsync("/api/StockDisposal/Confirm", ("Id", id2))).Ok();
            (await OnHandAsync(x, lot)).Should().Be(90m, "chỉ hủy được phần ngoài sơ chế");
        }

        [Fact]
        public async Task Ledger_blocks_any_other_out_path_into_the_in_prep_part()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            Guid lot = await ReceiveAsync(x, c, 100m, Today.AddDays(5));
            Guid receiptTx = await f.QueryAsync(db => db.InventoryTransaction.AsNoTracking().Where(t => t.MaterialLotId == lot && t.QuantityIn > 0).Select(t => t.Id).FirstAsync());
            (await c.PostFormAsync("/api/InventoryTransaction/Reverse", ("Id", receiptTx), ("Reason", "Nhập nhầm"))).Fail("đang sơ chế");
            (await OnHandAsync(x, lot)).Should().Be(100m);
        }

        [Fact]
        public async Task Lot_partly_in_prep_keeps_the_prep_part_and_wastes_only_the_rest()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            Guid lot = await ReceiveAsync(x, c, 100m, Today.AddDays(1), sendToPrep: false);
            // Một phần (60 / 100) đang sơ chế ở phiếu Nháp FULL, phần còn lại (40) chưa giao.
            await SeedPrepAsync(x, lot, 60m);

            f.Clock.FixedNow = Today.AddDays(3).AddMinutes(15);
            for (int run = 0; run < 2; run++)
            {
                (await c.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();
            }

            (await OnHandAsync(x, lot)).Should().Be(60m, "phần đang sơ chế giữ lại, phần còn lại (40) hủy như lô quá hạn");
            (await WasteCountAsync(x, lot)).Should().Be(1, "chạy lại không hủy thêm");
        }
    }
}

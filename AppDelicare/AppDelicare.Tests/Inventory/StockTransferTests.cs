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
    /// KHO-2.5 (D-164 f, l – GAP-SCB-08): phiếu chuyển kho 2 bước. Quét tem → dòng theo lô (quét lại không cộng dồn); dòng không lô chọn FEFO lúc xuất
    /// (tách dòng theo lô); Xuất chuyển trừ kho đi (hàng Đang chuyển không thuộc kho nào); Nhận chuyển cộng kho đến cùng lô, thiếu → WASTE "Hao hụt vận chuyển";
    /// Hủy khi đang chuyển → hàng về lại kho đi; CRUD chung bị chặn; kho bảo quản trả nguyên bao → phiếu Đang chuyển + thẻ "Nhận lại" ở Kho hôm nay.
    /// </summary>
    public class StockTransferTests
    {
        private static readonly DateTime Today = new(2034, 12, 6);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private sealed record Ids(Guid Main, Guid Other, Guid Kitchen, Guid Kg, Guid Ing, Guid L1, Guid L2);

        private static async Task<Ids> SeedAsync(InMemoryApiFactory f)
        {
            Guid main = Guid.NewGuid(), other = Guid.NewGuid(), kitchen = Guid.NewGuid(), kg = Guid.NewGuid(), ing = Guid.NewGuid(), l1 = Guid.NewGuid(), l2 = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = main, Code = "KC-CK", Name = "Kho chính CK", WarehouseType = "DRY", Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = other, Code = "KC2-CK", Name = "Kho nhà máy 2", WarehouseType = "DRY", Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = kitchen, Code = "BQ-CK", Name = "Kho bảo quản CK", WarehouseType = "KITCHEN", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-CK", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "GAO-CK", Name = "Gạo CK", BaseUnitId = kg, ProcessState = "RAW", LotControl = true, Status = "Active" });
                db.MaterialLot.Add(new MaterialLot { Id = l1, IngredientId = ing, LotNumber = "LO-CK-1", LotNo = "LO-CK-1", ExpiryDate = Today.AddDays(10), ReceivedDate = Today.AddDays(-5), QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 20_000m });
                db.MaterialLot.Add(new MaterialLot { Id = l2, IngredientId = ing, LotNumber = "LO-CK-2", LotNo = "LO-CK-2", ExpiryDate = Today.AddDays(40), ReceivedDate = Today.AddDays(-1), QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 22_000m });
                await db.SaveChangesAsync();
                var ledger = new InventoryLedgerService(db);
                await ledger.PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-CK-1", WarehouseId = main, IngredientId = ing, MaterialLotId = l1, UnitId = kg, QuantityIn = 10m, UnitCost = 20_000m });
                await ledger.PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-CK-2", WarehouseId = main, IngredientId = ing, MaterialLotId = l2, UnitId = kg, QuantityIn = 10m, UnitCost = 22_000m });
            });
            return new Ids(main, other, kitchen, kg, ing, l1, l2);
        }

        private static Task<decimal> OnHand(InMemoryApiFactory f, Guid wh, Guid lot)
            => f.QueryAsync(db => db.InventoryBalance.AsNoTracking().Where(b => b.WarehouseId == wh && b.MaterialLotId == lot && !b.IsDeleted).SumAsync(b => b.OnHandQuantity));

        [Fact]
        public async Task Scan_fefo_ship_receive_with_transport_loss()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();

            // CRUD chung bị chặn – phiếu chỉ qua nút nghiệp vụ.
            (await c.PostFormAsync("/api/StockTransfer/Insert", ("FromWarehouseId", x.Main), ("ToWarehouseId", x.Other), ("Status", "Received"))).Fail("nút");
            (await c.PostFormAsync("/api/StockTransferLine/Insert", ("StockTransferId", Guid.NewGuid()), ("IngredientId", x.Ing), ("ShippedQuantity", 1))).Fail("nút");
            (await PostJson(c, "/api/StockTransfer/Create", new { fromWarehouseId = x.Main, toWarehouseId = x.Main })).Fail("khác nhau");

            Guid id = (await PostJson(c, "/api/StockTransfer/Create", new { fromWarehouseId = x.Main, toWarehouseId = x.Other, note = "[DEMO] chuyển thử" })).Ok().GetGuid();
            var head = await f.QueryAsync(db => db.StockTransfer.AsNoTracking().SingleAsync(t => t.Id == id));
            head.Status.Should().Be(StockTransferStatus.Draft);
            head.TransferNumber.Should().StartWith("CK-");

            // Quét tem lô 1 → lấy toàn bộ 10 kg; quét lại không cộng dồn; sửa 4 kg.
            Guid line1 = (await c.PostFormAsync("/api/StockTransfer/SaveLine", ("Id", id), ("Code", "LO-CK-1"))).Ok().GetGuid();
            (await c.PostFormAsync("/api/StockTransfer/SaveLine", ("Id", id), ("Code", "lo-ck-1"))).Ok().GetGuid().Should().Be(line1);
            (await f.QueryAsync(db => db.StockTransferLine.AsNoTracking().SingleAsync(l => l.Id == line1))).ShippedQuantity.Should().Be(10m);
            (await c.PostFormAsync("/api/StockTransfer/SaveLine", ("Id", id), ("LineId", line1), ("Quantity", 4))).Ok();
            (await c.PostFormAsync("/api/StockTransfer/SaveLine", ("Id", id), ("Code", "KHONG-CO"))).Fail("Không tìm thấy lô");
            // Dòng không lô 12 kg → lúc xuất FEFO: 6 kg lô 1 (hạn gần) + 6 kg lô 2.
            (await c.PostFormAsync("/api/StockTransfer/SaveLine", ("Id", id), ("IngredientId", x.Ing), ("Quantity", 25))).Fail();
            (await c.PostFormAsync("/api/StockTransfer/SaveLine", ("Id", id), ("IngredientId", x.Ing), ("Quantity", 12))).Ok();

            var detail = (await c.GetResultAsync($"/api/StockTransfer/GetDetail?id={id}")).Ok();
            detail.GetProperty("listLine").GetArrayLength().Should().Be(2);
            detail.GetProperty("canEdit").GetBoolean().Should().BeTrue();

            (await c.PostFormAsync("/api/StockTransfer/Ship", ("id", id))).Ok();
            (await c.PostFormAsync("/api/StockTransfer/Ship", ("id", id))).Fail("Nháp");
            (await OnHand(f, x.Main, x.L1)).Should().Be(0m);
            (await OnHand(f, x.Main, x.L2)).Should().Be(4m);
            (await OnHand(f, x.Other, x.L1)).Should().Be(0m, "đang chuyển – chưa thuộc kho đến");
            var lines = await f.QueryAsync(db => db.StockTransferLine.AsNoTracking().Where(l => l.StockTransferId == id && !l.IsDeleted).ToListAsync());
            lines.Should().HaveCount(3, "dòng không lô tách theo lô FEFO");
            lines.Should().OnlyContain(l => l.LotId != null);
            lines.Where(l => l.LotId == x.L1).Sum(l => l.ShippedQuantity).Should().Be(10m);
            lines.Where(l => l.LotId == x.L2).Sum(l => l.ShippedQuantity).Should().Be(6m);
            (await c.PostFormAsync("/api/StockTransfer/SaveLine", ("Id", id), ("Code", "LO-CK-2"))).Fail("Nháp");

            // Danh sách: phiếu Đang chuyển lên đầu, nhận được.
            var list = (await c.GetResultAsync("/api/StockTransfer/GetList?status=InTransit")).ListData;
            list.GetArrayLength().Should().Be(1);
            list[0].GetProperty("canReceive").GetBoolean().Should().BeTrue();

            // Nhận: dòng lô 2 cân được 5,5 / 6 kg → 0,5 kg hao hụt vận chuyển; nhận quá số xuất bị chặn.
            var l2 = lines.Single(l => l.LotId == x.L2);
            (await PostJson(c, "/api/StockTransfer/Receive", new { id, listLine = new[] { new { lineId = l2.Id, receivedQuantity = 7m } } })).Fail("lớn hơn số xuất");
            (await PostJson(c, "/api/StockTransfer/Receive", new { id, listLine = new[] { new { lineId = l2.Id, receivedQuantity = 5.5m } } })).Ok();
            (await PostJson(c, "/api/StockTransfer/Receive", new { id })).Fail("Đang chuyển");
            (await OnHand(f, x.Other, x.L1)).Should().Be(10m);
            (await OnHand(f, x.Other, x.L2)).Should().Be(5.5m);
            var waste = await f.QueryAsync(db => db.InventoryTransaction.AsNoTracking().SingleAsync(t => t.ReferenceId == id && t.TransactionType == "WASTE"));
            waste.QuantityOut.Should().Be(0.5m);
            waste.UnitCost.Should().Be(22_000m);
            waste.Reason.Should().Contain("Hao hụt vận chuyển");
            head = await f.QueryAsync(db => db.StockTransfer.AsNoTracking().SingleAsync(t => t.Id == id));
            head.Status.Should().Be(StockTransferStatus.Received);
            head.ReceivedAt.Should().Be(Today.AddHours(9));
            detail = (await c.GetResultAsync($"/api/StockTransfer/GetDetail?id={id}")).Ok();
            detail.GetProperty("lossValue").GetDecimal().Should().Be(11_000m);
            (await c.PostFormAsync("/api/StockTransfer/Cancel", ("Id", id), ("Reason", "thử hủy"))).Fail();
        }

        [Fact]
        public async Task Cancel_in_transit_returns_goods_and_draft_cancel()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();

            Guid id = (await PostJson(c, "/api/StockTransfer/Create", new
            {
                fromWarehouseId = x.Main, toWarehouseId = x.Other, ship = true,
                listLine = new[] { new { ingredientId = x.Ing, lotId = (Guid?)x.L2, quantity = 3m } },
            })).Ok().GetGuid();
            (await OnHand(f, x.Main, x.L2)).Should().Be(7m, "Ship = true → xuất luôn");
            (await c.PostFormAsync("/api/StockTransfer/Cancel", ("Id", id))).Fail("Lý do");
            (await c.PostFormAsync("/api/StockTransfer/Cancel", ("Id", id), ("Reason", "Xe hỏng, không đi"))).Ok();
            (await OnHand(f, x.Main, x.L2)).Should().Be(10m, "hủy khi đang chuyển → hàng về lại kho đi");
            (await f.QueryAsync(db => db.StockTransfer.AsNoTracking().SingleAsync(t => t.Id == id))).Status.Should().Be(StockTransferStatus.Cancelled);

            Guid draft = (await PostJson(c, "/api/StockTransfer/Create", new { fromWarehouseId = x.Main, toWarehouseId = x.Other })).Ok().GetGuid();
            (await c.PostFormAsync("/api/StockTransfer/Ship", ("id", draft))).Fail("chưa có dòng");
            (await c.PostFormAsync("/api/StockTransfer/Cancel", ("Id", draft))).Ok();
        }

        [Fact]
        public async Task Kitchen_unopened_return_to_main_creates_transfer_and_task()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(13);
            f.Settings["BusinessRules:KitchenStore:Enabled"] = "true";
            var x = await SeedAsync(f);
            Guid dish = Guid.NewGuid(), order = Guid.NewGuid(), batch = Guid.NewGuid(), issue = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Dish.Add(new Dish { Id = dish, Code = "MON-CK", Name = "Cơm CK" });
                db.ProductionOrder.Add(new ProductionOrder { Id = order, ProductionOrderNumber = "LSX-CK", ProductionPlanId = Guid.NewGuid(), DishId = dish, RecipeId = Guid.NewGuid(), PlannedQty = 100, PlannedStartDate = Today, Status = "InProgress" });
                db.ProductionBatch.Add(new ProductionBatch { Id = batch, BatchNumber = "ME-CK", ProductionOrderId = order, DishId = dish, RecipeId = Guid.NewGuid(), Status = ProductionBatchStatus.Passed, StartDate = Today.AddHours(7), EndTime = Today.AddHours(10), PlannedQuantity = 100 });
                db.MaterialIssue.Add(new MaterialIssue { Id = issue, IssueNumber = "PX-CK", ProductionOrderId = order, WarehouseId = x.Main, IssueDate = Today, Status = MaterialIssueStatus.Issued });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issue, IngredientId = x.Ing, Quantity = 5m, UnitId = x.Kg, UomId = x.Kg, MaterialLotId = x.L2, LotId = x.L2 });
                await Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();

            var r = (await PostJson(c, "/api/KitchenStore/ReceiveLeftover", new
            {
                warehouseId = x.Kitchen,
                listLine = new[] { new { productionBatchId = batch, ingredientId = x.Ing, kind = "RETURN", quantity = 2m, unopened = true, returnToMain = true, sourceLotId = x.L2, unitId = x.Kg } },
            }));
            r.Ok();
            r.Message.Should().Contain("trả về Kho: CK-");
            var t = await f.QueryAsync(db => db.StockTransfer.AsNoTracking().SingleAsync());
            t.FromWarehouseId.Should().Be(x.Kitchen);
            t.ToWarehouseId.Should().Be(x.Main, "Kho đã xuất lô cho lệnh");
            t.Status.Should().Be(StockTransferStatus.InTransit);
            (await OnHand(f, x.Kitchen, x.L2)).Should().Be(0m, "nhận dư rồi chuyển đi ngay – kho bảo quản không giữ");

            // Kho hôm nay: thẻ "Nhận lại" → nhận đủ → lô gốc về Kho.
            var today = (await c.GetResultAsync("/api/WarehouseToday/GetToday")).Ok();
            var task = today.GetProperty("listNow").EnumerateArray().Single(k => k.GetProperty("kind").GetString() == "WH_TRANSFER_BACK");
            task.GetProperty("title").GetString().Should().StartWith("Nhận lại 1 mặt hàng");
            task.GetProperty("actionParams").GetProperty("id").GetString().Should().Be(t.Id.ToString());
            (await PostJson(c, "/api/StockTransfer/Receive", new { id = t.Id })).Ok();
            (await OnHand(f, x.Main, x.L2)).Should().Be(12m, "10 nhập + 2 nhận lại (phiếu xuất trong dữ liệu mẫu không ghi sổ)");
            today = (await c.GetResultAsync("/api/WarehouseToday/GetToday")).Ok();
            today.GetProperty("listNow").EnumerateArray().Should().NotContain(k => k.GetProperty("kind").GetString() == "WH_TRANSFER_BACK");
        }

        /// <summary>KHO-2.6: lô được xuất từ một kho loại KITCHEN (dữ liệu demo) → "Trả về Kho" không chọn kho bảo quản khác làm đích, dùng Kho đầu tiên trong phạm vi.</summary>
        [Fact]
        public async Task Return_to_main_never_targets_another_kitchen_store()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(13);
            f.Settings["BusinessRules:KitchenStore:Enabled"] = "true";
            var x = await SeedAsync(f);
            Guid dish = Guid.NewGuid(), order = Guid.NewGuid(), batch = Guid.NewGuid(), issue = Guid.NewGuid(), k2 = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = k2, Code = "BQ2-CK", Name = "A Kho bảo quản 2", WarehouseType = "KITCHEN", Status = "Active" });
                db.Dish.Add(new Dish { Id = dish, Code = "MON-CK2", Name = "Cơm CK2" });
                db.ProductionOrder.Add(new ProductionOrder { Id = order, ProductionOrderNumber = "LSX-CK2", ProductionPlanId = Guid.NewGuid(), DishId = dish, RecipeId = Guid.NewGuid(), PlannedQty = 100, PlannedStartDate = Today, Status = "InProgress" });
                db.ProductionBatch.Add(new ProductionBatch { Id = batch, BatchNumber = "ME-CK2", ProductionOrderId = order, DishId = dish, RecipeId = Guid.NewGuid(), Status = ProductionBatchStatus.Passed, StartDate = Today.AddHours(7), EndTime = Today.AddHours(10), PlannedQuantity = 100 });
                db.MaterialIssue.Add(new MaterialIssue { Id = issue, IssueNumber = "PX-CK2", ProductionOrderId = order, WarehouseId = k2, IssueDate = Today, Status = MaterialIssueStatus.Issued });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issue, IngredientId = x.Ing, Quantity = 5m, UnitId = x.Kg, UomId = x.Kg, MaterialLotId = x.L2, LotId = x.L2 });
                await Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();

            (await PostJson(c, "/api/KitchenStore/ReceiveLeftover", new
            {
                warehouseId = x.Kitchen,
                listLine = new[] { new { productionBatchId = batch, ingredientId = x.Ing, kind = "RETURN", quantity = 1m, unopened = true, returnToMain = true, sourceLotId = x.L2, unitId = x.Kg } },
            })).Ok();
            var t = await f.QueryAsync(db => db.StockTransfer.AsNoTracking().SingleAsync());
            t.ToWarehouseId.Should().Be(x.Main, "kho xuất là loại KITCHEN → bỏ qua, lấy Kho đầu tiên theo tên trong phạm vi");
        }
    }
}

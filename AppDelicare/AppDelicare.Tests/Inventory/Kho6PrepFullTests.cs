using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// KHO-6 (D-192 a, e): appsettings gốc chạy <c>Prep:Mode = FULL</c>; lô mã thô cần sơ chế nhận TRƯỚC <c>Prep:FullSince</c> (chế độ OFF / MEASURE, đã vào kho thô)
    /// giữ là tồn thô xuất được – không chuyển ngược; lô nhận từ ngày đó là "Đang nhập – sơ chế" (khả dụng 0, chờ giao sơ chế / nhập kho sau sơ chế).
    /// </summary>
    public class Kho6PrepFullTests
    {
        private static readonly DateTime Since = new(2034, 12, 13);

        [Fact]
        public async Task Raw_lots_received_before_full_since_stay_usable_and_new_lots_are_intake()
        {
            using var f = new InMemoryApiFactory();
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), chicken = Guid.NewGuid(), oldLot = Guid.NewGuid(), newLot = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K6", Name = "Kho K6", WarehouseType = "DRY", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-K6", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = chicken, Code = "GAK6", Name = "Gà K6", BaseUnitId = kg, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                db.Ingredient.Add(new Ingredient { Id = Guid.NewGuid(), Code = "GAK6-SC", Name = "Gà K6 (sơ chế)", BaseUnitId = kg, ProcessState = "PREPPED", SourceIngredientId = chicken, Status = "Active" });
                foreach (var (lot, day, no) in new[] { (oldLot, Since.AddDays(-3), "NL-OLD"), (newLot, Since.AddHours(7), "NL-NEW") })
                {
                    db.MaterialLot.Add(new MaterialLot { Id = lot, LotNumber = no, LotNo = no, IngredientId = chicken, ReceivedDate = day, QcStatus = "DAT", Status = "Available", ExpiryDate = Since.AddDays(10) });
                    db.InventoryBalance.Add(new InventoryBalance { Id = Guid.NewGuid(), WarehouseId = wh, IngredientId = chicken, MaterialLotId = lot, LotId = lot, UnitId = kg,
                        OnHandQuantity = 20m, AvailableQuantity = 20m, OnHandQty = 20m, AvailableQty = 20m, UpdatedDate = day, LastCalculatedDate = day });
                }
                return Task.CompletedTask;
            });

            var rows = await f.QueryAsync(db => InventoryLotRules.LoadAsync(db, Since.AddDays(1), 3, wh, prepFull: true, fullSince: Since));
            var old = rows.Single(r => r.MaterialLotId == oldLot);
            old.IsIntake.Should().BeFalse("nhận lúc OFF – tồn thô cũ, không chuyển ngược");
            old.AvailableQuantity.Should().Be(20m);
            var fresh = rows.Single(r => r.MaterialLotId == newLot);
            fresh.IsIntake.Should().BeTrue();
            fresh.AvailableQuantity.Should().Be(0m);
            fresh.BlockReason.Should().Be(InventoryLotRules.IntakeBlockReason);

            // Không đặt FullSince → như KHO-3 (mọi lô thô cần sơ chế là Đang nhập – sơ chế).
            (await f.QueryAsync(db => InventoryLotRules.LoadAsync(db, Since.AddDays(1), 3, wh, prepFull: true))).Should().OnlyContain(r => r.IsIntake);
            var avail = await f.QueryAsync(db => InventoryLotRules.AvailabilityAsync(db, Since.AddDays(1), 3, true, wh, fullSince: Since));
            avail[(wh, chicken)].Available.Should().Be(20m);
            avail[(wh, chicken)].Intake.Should().Be(20m);
        }

        [Fact]
        public async Task Today_board_does_not_ask_to_give_raw_lines_received_before_full_since()
        {
            // KHO-6.3 (bấm tay thật): bật FULL → dòng phiếu nhận cũ (nhận lúc OFF, trong 7 ngày gần) hiện "Chờ giao sơ chế" → Kho giao nhầm tồn thô cũ.
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Since.AddHours(7);
            f.Settings["BusinessRules:Prep:Mode"] = "FULL";
            f.Settings["BusinessRules:Prep:FullSince"] = Since.ToString("yyyy-MM-dd");
            f.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "0";
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), sup = Guid.NewGuid(), chicken = Guid.NewGuid(), po = Guid.NewGuid(), line = Guid.NewGuid(), oldGr = Guid.NewGuid(), oldLine = Guid.NewGuid(), oldLot = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K6B", Name = "Kho K6B", WarehouseType = "DRY", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-K6B", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "SK6", Name = "NCC K6", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = chicken, Code = "GAK6B", Name = "Gà K6B", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, LotControl = true, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                db.Ingredient.Add(new Ingredient { Id = Guid.NewGuid(), Code = "GAK6B-SC", Name = "Gà K6B (sơ chế)", BaseUnitId = kg, StorageType = "DRY", ProcessState = "PREPPED", SourceIngredientId = chicken, Status = "Active", ShelfLifeDays = 1 });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-K6", PONo = "PO-K6", SupplierId = sup, OrderDate = Since.AddDays(-2), ExpectedDeliveryDate = Since.AddHours(9), Status = "Approved" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = line, PurchaseOrderId = po, IngredientId = chicken, Quantity = 30m, UnitId = kg, UomId = kg, UnitPrice = 70_000m, LineAmount = 2_100_000m, Amount = 2_100_000m });
                // Phiếu nhận 2 ngày trước khi bật FULL (đã ghi sổ, lô thô đã dùng được).
                db.GoodsReceipt.Add(new GoodsReceipt { Id = oldGr, ReceiptNumber = "PN-OLD", ReceiptNo = "PN-OLD", SupplierId = sup, WarehouseId = wh, ReceiptDate = Since.AddDays(-2), Status = "Posted", CreatedDate = Since.AddDays(-2) });
                db.GoodsReceiptLine.Add(new GoodsReceiptLine { Id = oldLine, GoodsReceiptId = oldGr, IngredientId = chicken, Quantity = 10m, ReceivedQuantity = 10m, AcceptedQuantity = 10m, UnitId = kg, UomId = kg, LotId = oldLot });
                db.MaterialLot.Add(new MaterialLot { Id = oldLot, LotNumber = "NL-OLD-B", LotNo = "NL-OLD-B", IngredientId = chicken, ReceivedDate = Since.AddDays(-2), QcStatus = "DAT", Status = "Available", ExpiryDate = Since.AddDays(10) });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = wh,
                listLine = new object[] { new { ingredientId = chicken, listPurchaseOrderLineId = new[] { line }, receivedQuantity = 30m } },
            }))).Ok();

            var board = (await c.GetResultAsync("/api/WarehouseToday/GetIntake")).Ok();
            var rows = board.GetProperty("listRow").EnumerateArray().ToList();
            // Dòng cũ = đã xong (không còn dở → không mang sang hôm nay); trước khi sửa: "Chờ giao sơ chế".
            rows.Where(r => r.GetProperty("key").GetString() == oldLine.ToString()).Should().NotContain(r => r.GetProperty("stage").GetString() == "WAIT_GIVE", "tồn thô cũ đã dùng được – không giao sơ chế lại");
            board.GetProperty("countWaitGive").GetInt32().Should().Be(0);
            board.GetProperty("countInPrep").GetInt32().Should().Be(1, "dòng nhận hôm nay tự giao Tổ sơ chế ngay khi lưu");
            (await f.QueryAsync(db => db.PrepOrderLine.AsNoTracking().CountAsync(l => l.GoodsReceiptLineId == oldLine))).Should().Be(0);
        }

        [Fact]
        public void Base_appsettings_run_full_with_a_start_date()
        {
            // Test mặc định OFF (InMemoryApiFactory); cấu hình gốc (appsettings.json) đọc thẳng file.
            var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appsettings.json")), new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
            var prep = json.RootElement.GetProperty("BusinessRules").GetProperty("Prep");
            prep.GetProperty("Mode").GetString().Should().Be(PrepRulesOptions.Full);
            prep.TryGetProperty("FullSince", out _).Should().BeTrue();
        }
    }
}

using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// KHO-2.4 (D-164 i): một hàm dưới ngưỡng an toàn theo mã gốc – gà (tối thiểu 10 kg, Ingredient.MinimumStock) = thô ở Kho + sơ chế ở Kho + sơ chế ở kho bảo quản,
    /// gà đã nấu không tính; gạo (chính sách kho: tối thiểu 100, tối đa 300) – xuất kho tụt dưới mức → gợi ý đề nghị mua 300 − tồn. Báo 1 lần (chống trùng);
    /// có PO chờ về → MH-1.1 (D-217 i): vẫn cảnh báo, đếm chuông, ghi đơn đang về bên cạnh. Tạo đề nghị mua từ danh sách (bắt buộc ngày cần).
    /// </summary>
    public class MinStockTests
    {
        private static readonly DateTime Today = new(2034, 11, 6);

        private sealed class CaptureNotifications : INotificationService
        {
            public readonly HashSet<string> Keys = [];
            public readonly List<NotificationRequest> Sent = [];

            public Task<List<Guid>> EnqueueAsync(NotificationRequest request, CancellationToken ct = default)
            {
                if (!Keys.Add(request.IdempotencyKey!)) return Task.FromResult(new List<Guid>()); // như OutboundMessage: cùng khóa không gửi lại
                Sent.Add(request);
                return Task.FromResult(request.UserIds.Select(_ => Guid.NewGuid()).ToList());
            }
        }

        [Fact]
        public async Task Below_min_by_root_counts_kitchen_uncooked_alerts_once_and_respects_open_po()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(8);
            f.Settings["BusinessRules:Alerts:CacheSeconds"] = "0";
            Guid wh = Guid.NewGuid(), ks = Guid.NewGuid(), kg = Guid.NewGuid(), sup = Guid.NewGuid();
            Guid ga = Guid.NewGuid(), gaSc = Guid.NewGuid(), gaChin = Guid.NewGuid(), gao = Guid.NewGuid(), grp = Guid.NewGuid(), user = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.AddRange(new Warehouse { Id = wh, Code = "K24", Name = "Kho 24", WarehouseType = "DRY", Status = "Active" },
                    new Warehouse { Id = ks, Code = "KS24", Name = "Kho bảo quản 24", WarehouseType = WarehouseTodayService.KitchenStoreType, Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-24", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "S24", Name = "NCC 24", Status = "Active" });
                db.Ingredient.AddRange(
                    new Ingredient { Id = ga, Code = "GA24", Name = "Gà 24", BaseUnitId = kg, MinimumStock = 10m, ProcessState = "RAW", Status = "Active" },
                    new Ingredient { Id = gaSc, Code = "GA24-SC", Name = "Gà 24 (sơ chế)", BaseUnitId = kg, ProcessState = "PREPPED", SourceIngredientId = ga, Status = "Active" },
                    new Ingredient { Id = gaChin, Code = "GA24-CHIN", Name = "Gà 24 (đã nấu)", BaseUnitId = kg, ProcessState = "COOKED", SourceIngredientId = ga, Status = "Active" },
                    new Ingredient { Id = gao, Code = "GAO24", Name = "Gạo 24", BaseUnitId = kg, ProcessState = "RAW", Status = "Active" });
                db.InventoryPolicy.Add(new InventoryPolicy { Id = Guid.NewGuid(), WarehouseId = wh, IngredientId = gao, MinimumStock = 100m, MaximumStock = 300m, Status = "Active" });
                db.UserGroup.Add(new UserGroup { Id = grp, Code = "OPS-WH-24", Name = "Kho 24" });
                db.User.Add(new User { Id = user, UserName = "kho24", IsActive = true });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = grp });
                var ledger = new InventoryLedgerService(db);
                foreach (var (w, ing, q) in new[] { (wh, ga, 4m), (wh, gaSc, 3m), (ks, gaSc, 2m), (ks, gaChin, 50m), (wh, gao, 120m) })
                    await ledger.PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK24-" + Guid.NewGuid().ToString("N")[..6], WarehouseId = w, IngredientId = ing, UnitId = kg, QuantityIn = q, UnitCost = 1000 });
            });
            using var c = f.CreateAuthorizedClient();

            // Gà: 4 + 3 (Kho) + 2 (kho bảo quản) = 9 < 10; 50 kg gà đã nấu không tính. Gạo 120 ≥ 100 → không vào.
            var board = (await c.GetResultAsync("/api/InventoryBalance/GetBelowMin")).Ok();
            var items = board.GetProperty("listItem").EnumerateArray().ToList();
            items.Should().ContainSingle();
            var chicken = items[0];
            chicken.GetProperty("ingredientId").GetGuid().Should().Be(ga);
            chicken.GetProperty("mainQuantity").GetDecimal().Should().Be(7m);
            chicken.GetProperty("kitchenQuantity").GetDecimal().Should().Be(2m);
            chicken.GetProperty("quantity").GetDecimal().Should().Be(9m);
            chicken.GetProperty("statusText").GetString().Should().Be(MinStockRules.StatusBelow);
            chicken.GetProperty("suggestedQuantity").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null, "không có mức tối đa → để trống");
            board.GetProperty("canCreatePurchaseRequest").GetBoolean().Should().BeTrue();

            // Xuất 30 kg gạo → 90 < 100 → gợi ý 300 − 90 = 210.
            await f.SeedAsync(db => new InventoryLedgerService(db).PostAsync(new InventoryPostRequest { TransactionType = "ISSUE", TransactionNumber = "PX24-1", WarehouseId = wh, IngredientId = gao, UnitId = kg, QuantityOut = 30m, UnitCost = 1000 }));
            var rice = (await c.GetResultAsync("/api/InventoryBalance/GetBelowMin")).Ok().GetProperty("listItem").EnumerateArray().Single(i => i.GetProperty("ingredientId").GetGuid() == gao);
            rice.GetProperty("quantity").GetDecimal().Should().Be(90m);
            rice.GetProperty("suggestedQuantity").GetDecimal().Should().Be(210m);

            // Chuông + Kho hôm nay cùng hàm: 2 nguyên liệu.
            var alerts = (await c.GetResultAsync("/api/Common/GetAlerts")).ListData.EnumerateArray().ToList();
            alerts.Single(a => a.GetProperty("code").GetString() == "STOCK_BELOW_MIN").GetProperty("count").GetInt32().Should().Be(2);
            (await c.GetResultAsync("/api/WarehouseToday/GetToday")).Ok().GetProperty("belowMinCount").GetInt32().Should().Be(2);

            // Báo 1 lần: lần 1 gửi 2 tin, chạy lại không gửi.
            var cap = new CaptureNotifications();
            (await f.QueryAsync(db => MinStockRules.NotifyNewAsync(db, cap, ["OPS-WH-24"]))).Should().Be(2);
            (await f.QueryAsync(db => MinStockRules.NotifyNewAsync(db, cap, ["OPS-WH-24"]))).Should().Be(0, "còn dưới mức – không báo lại");
            cap.Sent.Should().OnlyContain(r => r.UserIds.SequenceEqual(new[] { user }));

            // Có PO chờ về cho gà (đặt dạng sơ chế) → MH-1.1 (D-217 i, thay D-164 i): vẫn cảnh báo + đếm chuông, ghi đơn đang về bên cạnh.
            await f.SeedAsync(db =>
            {
                Guid po = Guid.NewGuid();
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-24", PONo = "PO-24", SupplierId = sup, OrderDate = Today, ExpectedDeliveryDate = Today.AddDays(1), Status = "Sent" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = Guid.NewGuid(), PurchaseOrderId = po, IngredientId = gaSc, Quantity = 20m, UnitId = kg, UomId = kg, UnitPrice = 90_000m, LineAmount = 1_800_000m, Amount = 1_800_000m });
                return Task.CompletedTask;
            });
            var after = (await c.GetResultAsync("/api/InventoryBalance/GetBelowMin")).Ok();
            after.GetProperty("belowCount").GetInt32().Should().Be(2, "có đơn mở không tắt cảnh báo");
            after.GetProperty("orderedCount").GetInt32().Should().Be(1);
            var ordered = after.GetProperty("listItem").EnumerateArray().Single(i => i.GetProperty("ingredientId").GetGuid() == ga);
            ordered.GetProperty("statusText").GetString().Should().Be(MinStockRules.StatusBelow);
            ordered.GetProperty("orderedDetail").GetString().Should().Contain("PO-24");
            (await c.GetResultAsync("/api/Common/GetAlerts")).ListData.EnumerateArray().Single(a => a.GetProperty("code").GetString() == "STOCK_BELOW_MIN").GetProperty("count").GetInt32().Should().Be(2);

            // Nhập thêm gạo rồi lại tụt dưới mức → lần chạm ngưỡng mới → báo lại 1 lần.
            f.Clock.FixedNow = Today.AddHours(10);
            await f.SeedAsync(db => new InventoryLedgerService(db).PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK24-2", WarehouseId = wh, IngredientId = gao, UnitId = kg, QuantityIn = 5m, UnitCost = 1000, TransactionDate = Today.AddHours(10) }));
            (await f.QueryAsync(db => MinStockRules.NotifyNewAsync(db, cap, ["OPS-WH-24"]))).Should().Be(1, "gạo có lần nhập mới, vẫn dưới mức; gà đã đặt");

            // Tạo đề nghị mua từ danh sách (API sẵn có, Nháp).
            var pr = (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchaseRequest/Create", new { note = "Dưới ngưỡng an toàn", submit = false, requiredDate = new DateTime(2099, 12, 31), listLine = new[] { new { ingredientId = gao, quantity = 205m, unitId = kg } } }))).Ok();
            pr.GetProperty("purchaseRequest").GetProperty("status").GetString().Should().Be("Draft");
        }
    }
}

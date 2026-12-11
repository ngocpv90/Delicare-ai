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
    /// SCB-1.4 (D-161 c, R3 / R4 / R13): phiếu sơ chế – chặn nhập kho khi thiếu số cân sau; chia số sau theo tỷ lệ khối lượng NCC; FULL = xuất lô thô + nhập 1 lô
    /// mã Đã sơ chế giữ tổng tiền; bấm nhập kho 2 lần không nhân đôi; MEASURE không đổi tồn; đo đối chứng cân riêng từng NCC; bật sơ chế → mẻ bỏ công đoạn Sơ chế.
    /// </summary>
    public class PrepOrderScb14Tests
    {
        private static readonly DateTime Today = new(2034, 8, 12);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private sealed record Ctx(InMemoryApiFactory F, Guid Wh, Guid Kg, Guid SupA, Guid SupB, Guid Chicken, Guid Prepped, Guid OrderId);

        /// <summary>Gà cần sơ chế: NCC A giao 50 kg × 70.000, NCC B giao 30 kg × 76.000 → giao sơ chế 2 phiếu nhập → 1 phiếu sơ chế Nháp 80 kg.</summary>
        private static async Task<Ctx> ArrangeAsync(string mode)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(6);
            f.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            f.Settings["BusinessRules:Prep:Mode"] = mode;
            // Mã nguyên liệu ngẫu nhiên → 1/6 khả năng hôm nay là ngày đo đối chứng (IsControlDay) làm test trượt ngẫu nhiên; lịch đối chứng có test riêng.
            f.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "0";
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), a = Guid.NewGuid(), b = Guid.NewGuid(), chicken = Guid.NewGuid(), prepped = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K14", Name = "Kho mát 14", WarehouseType = "COLD", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-14", Name = "kg" });
                db.Supplier.AddRange(new Supplier { Id = a, Code = "S14A", Name = "NCC A", Status = "Active" }, new Supplier { Id = b, Code = "S14B", Name = "NCC B", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = chicken, Code = "GA14", Name = "Gà ta 14", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, LotControl = true, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "GA14-SC", Name = "Gà ta 14 (sơ chế)", BaseUnitId = kg, StorageType = "DRY", ProcessState = "PREPPED", SourceIngredientId = chicken, Status = "Active", KitchenHoldHours = 12, ShelfLifeDays = 1 });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            foreach (var (sup, qty, price, no) in new[] { (a, 50m, 70_000m, "PO-14A"), (b, 30m, 76_000m, "PO-14B") })
            {
                Guid po = Guid.NewGuid(), line = Guid.NewGuid();
                await f.SeedAsync(db =>
                {
                    db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = no, PONo = no, SupplierId = sup, OrderDate = Today.AddDays(-2), ExpectedDeliveryDate = Today.AddHours(5), Status = "Approved" });
                    db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = line, PurchaseOrderId = po, IngredientId = chicken, Quantity = qty, UnitId = kg, UomId = kg, UnitPrice = price, LineAmount = qty * price, Amount = qty * price });
                    return Task.CompletedTask;
                });
                (await PostJson(c, "/api/GoodsReceipt/CreateMany", new { warehouseId = wh, listLine = new object[] { new { ingredientId = chicken, listPurchaseOrderLineId = new[] { line }, receivedQuantity = qty } } })).Ok();
                var receipt = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().Where(r => r.PurchaseOrderId == po).SingleAsync());
                if (mode != "FULL") (await PostJson(c, "/api/GoodsReceipt/SendToPrep", new { id = receipt.Id })).Ok(); // KHO-3: FULL tự giao khi nhập kho phiếu nhận
            }
            var order = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync());
            return new Ctx(f, wh, kg, a, b, chicken, prepped, order.Id);
        }

        private static Task<decimal> OnHandAsync(InMemoryApiFactory f, Guid ingredientId)
            => f.QueryAsync(db => db.InventoryBalance.AsNoTracking().Where(x => x.IngredientId == ingredientId && !x.IsDeleted).SumAsync(x => (decimal?)x.OnHandQuantity)).ContinueWith(t => t.Result ?? 0m);

        [Fact]
        public async Task Full_post_splits_by_supplier_keeps_money_blocks_missing_and_double_post()
        {
            var x = await ArrangeAsync("FULL");
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();

            var board = (await c.GetResultAsync("/api/PrepOrder/GetBoard")).Ok();
            board.GetProperty("countWaiting").GetInt32().Should().Be(1);
            var card = board.GetProperty("listWaiting")[0];
            card.GetProperty("inputQuantity").GetDecimal().Should().Be(80m);
            card.GetProperty("listLine").GetArrayLength().Should().Be(2);

            (await PostJson(c, "/api/PrepOrder/Post", new { id = x.OrderId })).Fail("Nhập số cân sau");
            (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = x.OrderId, outputQuantity = 81m })).Fail("không vượt");

            var set = (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = x.OrderId, outputQuantity = 64m })).Ok();
            set.GetProperty("wastePercent").GetDecimal().Should().Be(20m);
            var lines = set.GetProperty("listLine").EnumerateArray().ToDictionary(l => l.GetProperty("supplierName").GetString()!);
            lines["NCC A"].GetProperty("outputQuantity").GetDecimal().Should().Be(40m);
            lines["NCC A"].GetProperty("wasteQuantity").GetDecimal().Should().Be(10m, "R4: hao hụt chia theo tỷ lệ khối lượng");
            lines["NCC B"].GetProperty("wasteQuantity").GetDecimal().Should().Be(6m);
            lines["NCC B"].GetProperty("realUnitCost").GetDecimal().Should().Be(95_000m, "R13: 30 × 76.000 ÷ 24 kg");

            var posted = (await PostJson(c, "/api/PrepOrder/Post", new { id = x.OrderId })).Ok();
            posted.GetProperty("status").GetString().Should().Be("Posted");
            posted.GetProperty("outputLotNumber").GetString().Should().NotBeNullOrEmpty();

            (await OnHandAsync(f, x.Chicken)).Should().Be(0m, "xuất hết lô thô");
            (await OnHandAsync(f, x.Prepped)).Should().Be(64m);
            var lot = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(m => m.IngredientId == x.Prepped));
            decimal amount = 50m * 70_000m + 30m * 76_000m;
            lot.UnitCost.Should().Be(Math.Round(amount / 64m, 2));
            (lot.UnitCost!.Value * 64m).Should().BeApproximately(amount, 64m * 0.005m, "giữ tổng tiền (sai số làm tròn đơn giá 2 số lẻ)");
            lot.ExpiryDate.Should().Be(Today.AddHours(6 + 24), "KHO-3 (D-182 h): hạn = nhập kho + hạn dùng mã sơ chế (ShelfLifeDays), không dùng KitchenHoldHours");
            lot.SupplierId.Should().Be(x.SupA, "KHO-3 (D-182 h): lô gộp 2 NCC ghi NCC chính (giao nhiều nhất) – tem \"NCC chính +n NCC\"");
            var txCount = await f.QueryAsync(db => db.InventoryTransaction.AsNoTracking().CountAsync(t => t.ReferenceType == "PrepOrder"));
            txCount.Should().Be(3, "2 bút toán xuất lô thô + 1 nhập lô sơ chế");

            (await PostJson(c, "/api/PrepOrder/Post", new { id = x.OrderId, outputQuantity = 64m })).Fail("phiếu Nháp");
            (await f.QueryAsync(db => db.InventoryTransaction.AsNoTracking().CountAsync(t => t.ReferenceType == "PrepOrder"))).Should().Be(3, "bấm 2 lần không nhân đôi");
            (await OnHandAsync(f, x.Prepped)).Should().Be(64m);

            var after = (await c.GetResultAsync("/api/PrepOrder/GetBoard")).Ok();
            after.GetProperty("countWaiting").GetInt32().Should().Be(0);
            after.GetProperty("countPosted").GetInt32().Should().Be(1);
        }

        [Fact]
        public async Task Measure_mode_only_records_numbers_and_control_weighs_each_supplier()
        {
            var x = await ArrangeAsync("MEASURE");
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var detail = (await c.GetResultAsync($"/api/PrepOrder/GetDetail?id={x.OrderId}")).Ok();
            var ids = detail.GetProperty("listLine").EnumerateArray().ToDictionary(l => l.GetProperty("supplierName").GetString()!, l => l.GetProperty("id").GetGuid());

            (await PostJson(c, "/api/PrepOrder/Post", new { id = x.OrderId, isControl = true, listLine = new[] { new { id = ids["NCC A"], outputQuantity = (decimal?)45m } } }))
                .Fail("từng nhà cung cấp");
            var posted = (await PostJson(c, "/api/PrepOrder/Post", new
            {
                id = x.OrderId, isControl = true,
                listLine = new[] { new { id = ids["NCC A"], outputQuantity = 45m }, new { id = ids["NCC B"], outputQuantity = 21m } },
            })).Ok();
            posted.GetProperty("statusName").GetString().Should().Be("Đã ghi số");
            posted.GetProperty("outputQuantity").GetDecimal().Should().Be(66m);
            posted.GetProperty("isControl").GetBoolean().Should().BeTrue();
            var lines = posted.GetProperty("listLine").EnumerateArray().ToDictionary(l => l.GetProperty("supplierName").GetString()!);
            lines["NCC A"].GetProperty("wastePercent").GetDecimal().Should().Be(10m);
            lines["NCC B"].GetProperty("wastePercent").GetDecimal().Should().Be(30m);
            posted.TryGetProperty("outputLotId", out var lotId).Should().BeTrue();
            lotId.ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);

            (await OnHandAsync(f, x.Chicken)).Should().Be(80m, "MEASURE: tồn kho không đổi");
            (await OnHandAsync(f, x.Prepped)).Should().Be(0m);
        }

        [Fact]
        public async Task Cancel_needs_reason_and_frees_receipt_lines()
        {
            var x = await ArrangeAsync("FULL");
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            (await LegacyResult.ReadAsync(await c.PostAsync("/api/PrepOrder/Cancel", new FormUrlEncodedContent(new Dictionary<string, string> { ["Id"] = x.OrderId.ToString() })))).Fail("lý do");
            (await LegacyResult.ReadAsync(await c.PostAsync("/api/PrepOrder/Cancel", new FormUrlEncodedContent(new Dictionary<string, string> { ["Id"] = x.OrderId.ToString(), ["Reason"] = "Giao nhầm" })))).Ok();
            var order = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync());
            order.Status.Should().Be("Cancelled");
            (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = x.OrderId, outputQuantity = 10m })).Fail("phiếu Nháp");
            // Phiếu hủy → dòng phiếu nhập giao sơ chế lại được.
            var receipt = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().OrderBy(r => r.ReceiptNumber).FirstAsync());
            (await PostJson(c, "/api/GoodsReceipt/SendToPrep", new { id = receipt.Id })).Ok();
        }

        [Fact]
        public async Task Prep_enabled_drops_prep_stage_from_batch()
        {
            using var f = new InMemoryApiFactory();
            Guid cl = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.FoodSafetyChecklist.Add(new FoodSafetyChecklist { Id = cl, Code = "PRD_STAGE", Name = "Công đoạn", Status = "Active", VersionNo = 1 });
                db.FoodSafetyChecklistItem.AddRange(
                    new FoodSafetyChecklistItem { Id = Guid.NewGuid(), ChecklistId = cl, ItemCode = "SO_CHE", ItemName = "Sơ chế", SortOrder = 1 },
                    new FoodSafetyChecklistItem { Id = Guid.NewGuid(), ChecklistId = cl, ItemCode = "NAU", ItemName = "Nấu", SortOrder = 2 });
                return Task.CompletedTask;
            });
            var off = new BusinessRulesOptions();
            var on = new BusinessRulesOptions { Prep = new PrepRulesOptions { Mode = PrepRulesOptions.Measure } };
            (await f.QueryAsync(async db => (await ProductionStageRules.StageItemsAsync(db, off)).Items.Select(i => i.ItemCode).ToList())).Should().Equal("SO_CHE", "NAU");
            (await f.QueryAsync(async db => (await ProductionStageRules.StageItemsAsync(db, on)).Items.Select(i => i.ItemCode).ToList())).Should().Equal("NAU");
        }
    }
}

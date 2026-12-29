using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// MH-1.1 (D-217 l): test tái hiện 4 sai số tính mua hàng – viết trước khi sửa (đỏ trên main 671649ea).
    /// Hôm nay (đồng hồ test) = thứ Hai 01/03/2027; món 10 kg nguyên liệu / 100 suất, không hao hụt.
    /// </summary>
    public class Mh11CalcFixTests : IClassFixture<InMemoryApiFactory>
    {
        private static readonly DateTime Today = new(2027, 3, 1);
        private readonly InMemoryApiFactory _factory;

        public Mh11CalcFixTests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = Today.AddHours(10);
        }

        private static int DayOf(DateTime d) => d.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;

        private sealed record Setup(string Code, Guid Warehouse, Guid Kg, Guid Ingredient, Guid Supplier, Guid Customer, Guid Menu);

        /// <summary>Kho + 1 nguyên liệu + món 10 kg / 100 suất + đơn Đã chốt <paramref name="meals"/> suất ngày <paramref name="day"/>; tồn <paramref name="stock"/> kg.</summary>
        private async Task<Setup> SeedAsync(DateTime day, decimal meals, decimal stock)
        {
            string code = "MH" + Guid.NewGuid().ToString("N")[..5];
            var s = new Setup(code, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await _factory.SeedAsync(async db =>
            {
                Guid dish = Guid.NewGuid();
                db.Warehouse.Add(new Warehouse { Id = s.Warehouse, Code = code, Name = "Kho " + code, Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = s.Kg, Code = "KG-" + code, Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = s.Ingredient, Code = "NL-" + code, Name = "Thịt " + code, BaseUnitId = s.Kg });
                db.Dish.Add(new Dish { Id = dish, Code = "M-" + code, Name = "Món " + code });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish, VersionNo = 1, Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = new DateTime(2027, 1, 1),
                    LockedAt = new DateTime(2027, 1, 1), SnapshotJson = JsonSerializer.Serialize(new[] { new { IngredientId = s.Ingredient, Quantity = 10m, UnitId = s.Kg, SequenceNo = 1 } }) });
                db.Menu.Add(new Model.Entity.Menu { Id = s.Menu, Code = "TD-" + code, Name = "Thực đơn " + code, VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = new DateTime(2027, 1, 1) });
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = s.Menu, DishId = dish, MealType = "TRUA", DayOfWeek = DayOf(day), SequenceNo = 1 });
                db.Customer.Add(new Customer { Id = s.Customer, Code = code, Name = "Khách " + code, CIF = code, CustomerType = "FACTORY", DisplayName = code, Status = "Active" });
                db.MenuAssignment.Add(new MenuAssignment { Id = Guid.NewGuid(), CustomerId = s.Customer, MenuId = s.Menu, MealType = "TRUA", EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
                Guid order = Guid.NewGuid();
                db.Order.Add(new Order { Id = order, OrderNumber = "DH-" + code, OrderNo = "DH-" + code, CustomerId = s.Customer, OrderDate = Today, MealDate = day, DeliveryDate = day, Status = "Locked", TotalQuantity = meals });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = s.Menu, MealType = "TRUA", Quantity = meals });
                db.Supplier.Add(new Supplier { Id = s.Supplier, Code = "NCC-" + code, Name = "NCC " + code, Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = s.Supplier, IngredientId = s.Ingredient, IsPreferred = true, UnitPrice = 100, PurchaseUomId = s.Kg, LeadTimeDays = 1, EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
                if (stock > 0)
                {
                    Guid lot = Guid.NewGuid();
                    db.MaterialLot.Add(new MaterialLot { Id = lot, IngredientId = s.Ingredient, LotNumber = "L-" + code, LotNo = "L-" + code, ExpiryDate = Today.AddDays(30), ReceivedDate = Today.AddDays(-1), QcStatus = "DAT", QualityStatus = "DAT", Status = "Available" });
                    await new InventoryLedgerService(db).PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-" + code, WarehouseId = s.Warehouse, IngredientId = s.Ingredient, MaterialLotId = lot, UnitId = s.Kg, QuantityIn = stock });
                }
            });
            return s;
        }

        private async Task<decimal> ShortageAsync(Setup s, DateTime day)
        {
            using var c = _factory.CreateAuthorizedClient();
            var result = (await c.GetResultAsync($"/api/MaterialRequirement/GetHorizon?FromDate={day:yyyy-MM-dd}&Days=1&WarehouseId={s.Warehouse}")).Ok();
            var item = result.GetProperty("listItem").EnumerateArray().Single(i => i.GetProperty("ingredientId").GetGuid() == s.Ingredient);
            return item.GetProperty("listDay").EnumerateArray().Single().GetProperty("shortage").GetDecimal();
        }

        private Task SeedPoAsync(Setup s, string status, DateTime expected, decimal qty) => _factory.SeedAsync(db =>
        {
            Guid po = Guid.NewGuid();
            string no = $"PO-{s.Code}-{expected:ddMM}-{qty}";
            db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = no, PONo = no, SupplierId = s.Supplier, OrderDate = Today.AddDays(-3), ExpectedDeliveryDate = expected, Status = status, TotalAmount = qty * 100 });
            db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = Guid.NewGuid(), PurchaseOrderId = po, IngredientId = s.Ingredient, Quantity = qty, UnitId = s.Kg, UomId = s.Kg, UnitPrice = 100, LineAmount = qty * 100, Amount = qty * 100 });
            return Task.CompletedTask;
        });

        [Fact]
        public async Task Lot_held_for_catalog_fix_counts_as_incoming_so_plan_does_not_buy_again()
        {
            // KHT-ALL U22: cần 10 kg ngày 02/03; kho đã nhận 10 kg nhưng lô giữ chờ khai lại danh mục ([CHO_DANH_MUC], OnHold) → đang về 10, thiếu 0 (không mua trùng).
            // Lô tạm giữ vì lý do khác (không có thẻ) vẫn không tính → thiếu 10.
            DateTime d1 = Today.AddDays(1);
            var held = await SeedAsync(d1, 100, 10);
            var other = await SeedAsync(d1, 100, 10);
            await _factory.SeedAsync(async db =>
            {
                foreach (var (s, note) in new[] { (held, ReceivingCatalogRules.HoldTag + " chờ khai lại danh mục"), (other, "Tạm giữ chờ QA") })
                {
                    var lot = await db.MaterialLot.SingleAsync(l => l.IngredientId == s.Ingredient);
                    lot.Status = MaterialLotStatus.OnHold;
                    lot.Note = note;
                }
            });
            (await ShortageAsync(held, d1)).Should().Be(0, "hàng đã nhận chờ sơ chế / khai danh mục là đang về – không mua lại");
            using var c = _factory.CreateAuthorizedClient();
            var item = (await c.GetResultAsync($"/api/MaterialRequirement/GetHorizon?FromDate={d1:yyyy-MM-dd}&Days=1&WarehouseId={held.Warehouse}")).Ok()
                .GetProperty("listItem").EnumerateArray().Single(i => i.GetProperty("ingredientId").GetGuid() == held.Ingredient);
            item.GetProperty("listDay").EnumerateArray().Single().GetProperty("incoming").GetDecimal().Should().Be(10);
            (await ShortageAsync(other, d1)).Should().Be(10, "lô tạm giữ lý do khác vẫn không tính");
        }

        [Fact]
        public async Task Overdue_purchase_order_not_received_is_not_counted_as_incoming()
        {
            // ① Cần 10 kg ngày 02/03, không tồn. Đơn A hẹn 28/02 (đã qua) chưa giao 10 kg – không tính; đơn B hẹn 02/03 4 kg – tính → thiếu 6.
            DateTime d1 = Today.AddDays(1);
            var s = await SeedAsync(d1, 100, 0);
            await SeedPoAsync(s, PurchaseOrderStatus.Sent, Today.AddDays(-1), 10);
            await SeedPoAsync(s, PurchaseOrderStatus.Sent, d1, 4);
            (await ShortageAsync(s, d1)).Should().Be(6, "đơn quá ngày hẹn chưa giao không phải hàng đang về (D-217 l1)");
        }

        [Fact]
        public async Task Stock_reserved_for_the_same_day_is_not_deducted_twice_after_lock()
        {
            // ② Tồn 10 kg, cần 10 kg ngày 02/03. 19:00 (chưa có lệnh) → thiếu 0. 20:30 lệnh SX ngày 02/03 giữ 10 kg → vẫn thiếu 0.
            DateTime d1 = Today.AddDays(1);
            var s = await SeedAsync(d1, 100, 10);
            _factory.Clock.FixedNow = Today.AddHours(19);
            (await ShortageAsync(s, d1)).Should().Be(0, "19:00 đủ hàng");

            _factory.Clock.FixedNow = Today.AddHours(20).AddMinutes(30);
            await _factory.SeedAsync(async db =>
            {
                Guid plan = Guid.NewGuid(), order = Guid.NewGuid();
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, PlanNo = "KS-" + s.Code, PlanNumber = "KS-" + s.Code, ProductionDate = d1, PlanDate = d1, Status = "Released" });
                db.ProductionOrder.Add(new ProductionOrder { Id = order, ProductionPlanId = plan, ProductionOrderNo = "LS-" + s.Code, ProductionOrderNumber = "LS-" + s.Code, DishId = Guid.NewGuid(), RecipeId = Guid.NewGuid(), PlannedQty = 100, PlannedStartDate = d1, Status = ProductionOrderStatus.Released });
                db.MaterialReservation.Add(new MaterialReservation { Id = Guid.NewGuid(), ProductionOrderId = order, IngredientId = s.Ingredient, UnitId = s.Kg, RequiredQty = 10, ReservedQty = 10, ReservedQuantity = 10, Status = MaterialReservationStatus.Reserved });
                var balance = await db.InventoryBalance.SingleAsync(b => b.IngredientId == s.Ingredient && !b.IsDeleted);
                balance.ReservedQuantity = 10;
                balance.AvailableQuantity = balance.AvailableQty = balance.OnHandQuantity - 10;
            });
            try
            {
                (await ShortageAsync(s, d1)).Should().Be(0, "tồn đã giữ cho lệnh của chính ngày 02/03 không bị trừ hai lần (D-217 l2)");
            }
            finally
            {
                _factory.Clock.FixedNow = Today.AddHours(10);
            }
        }

        [Fact]
        public async Task Material_gap_tab_same_shortage_in_week_and_day_and_splits_uncertain_part()
        {
            // MH-1.2 (D-217 b): 03/03 đơn Đã chốt 100 suất (10 kg) + 04/03 đơn Nháp 200 suất (20 kg); tồn 15 kg.
            // Lũy kế: 03/03 đủ (15 ≥ 10), 04/03 thiếu 15 – toàn bộ là phần chưa chắc (bỏ đơn Nháp thì không thiếu). Màn ngày 04/03 = cột 04/03 của tuần.
            DateTime d2 = Today.AddDays(2), d3 = Today.AddDays(3);
            var s = await SeedAsync(d2, 100, 15);
            await _factory.SeedAsync(async db =>
            {
                var line = await db.MenuLine.SingleAsync(l => l.MenuId == s.Menu);
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = s.Menu, DishId = line.DishId, MealType = "TRUA", DayOfWeek = DayOf(d3), SequenceNo = 1 });
                Guid order = Guid.NewGuid();
                db.Order.Add(new Order { Id = order, OrderNumber = "DH2-" + s.Code, OrderNo = "DH2-" + s.Code, CustomerId = s.Customer, OrderDate = Today, MealDate = d3, DeliveryDate = d3, Status = "Draft", TotalQuantity = 200 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = s.Menu, MealType = "TRUA", Quantity = 200 });
            });
            using var c = _factory.CreateAuthorizedClient();
            async Task<System.Text.Json.JsonElement> Gap(DateTime f, DateTime t)
                => (await c.GetResultAsync($"/api/PurchasePlan/GetMaterialShortage?FromDate={f:yyyy-MM-dd}&ToDate={t:yyyy-MM-dd}")).Ok()
                    .GetProperty("listItem").EnumerateArray().Single(i => i.GetProperty("ingredientId").GetGuid() == s.Ingredient);
            var week = await Gap(Today.AddDays(-1), Today.AddDays(5));
            (week.GetProperty("need").GetDecimal(), week.GetProperty("short").GetDecimal(), week.GetProperty("uncertain").GetDecimal()).Should().Be((30m, 15m, 15m));
            var wd3 = week.GetProperty("listDay").EnumerateArray().Single(x => x.GetProperty("date").GetDateTime() == d3);
            var day = await Gap(d3, d3);
            day.GetProperty("short").GetDecimal().Should().Be(wd3.GetProperty("short").GetDecimal(), "cùng nguyên liệu × ngày, số thiếu ở tuần = ở ngày");
            day.GetProperty("short").GetDecimal().Should().Be(15);
            day.GetProperty("available").GetDecimal().Should().Be(5, "tồn 15 − 10 kg đã cần cho 03/03");
            var use = day.GetProperty("listDay").EnumerateArray().Single().GetProperty("listUse").EnumerateArray().Single();
            (use.GetProperty("portions").GetDecimal(), use.GetProperty("quantity").GetDecimal()).Should().Be((200m, 20m), "cách ra số: món × suất × định lượng");
            (await Gap(d2, d2)).GetProperty("short").GetDecimal().Should().Be(0);
        }

        [Fact]
        public async Task Open_purchase_order_does_not_turn_off_low_stock_warning()
        {
            // ④ Tối thiểu 20 kg, tồn 5 kg. Đơn Đã gửi hẹn 03/03 12 kg → vẫn cảnh báo, ghi "đang về 12"; đơn quá hẹn 28/02 7 kg không tính đang về.
            var s = await SeedAsync(Today.AddDays(5), 1, 5);
            await _factory.SeedAsync(async db => (await db.Ingredient.SingleAsync(i => i.Id == s.Ingredient)).MinimumStock = 20);
            await SeedPoAsync(s, PurchaseOrderStatus.Sent, Today.AddDays(2), 12);
            await SeedPoAsync(s, PurchaseOrderStatus.Sent, Today.AddDays(-1), 7);
            var list = await _factory.QueryAsync(db => MinStockRules.LoadAsync(db, [s.Warehouse], true, null, Today));
            var x = list.Single(i => i.IngredientId == s.Ingredient);
            x.BelowMin.Should().BeTrue();
            x.StatusText.Should().Be(MinStockRules.StatusBelow, "có đơn mở không tắt cảnh báo (D-217 l4, i)");
            x.IncomingQuantity.Should().Be(12, "đơn quá hẹn không tính đang về");
        }
    }
}

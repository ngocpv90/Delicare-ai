using System.Net;
using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// SCB-1.4b (D-162 b, c, e, f, j): lịch đo đối chứng (nguyên liệu ≥ 2 NCC, n ngày / tuần, bỏ qua phải ghi lý do); dashboard so NCC loại phiếu gộp, có dòng
    /// mua sơ chế sẵn; quét tem lô thô để giao sơ chế; so giá mua thô ÷ (1 − hao hụt) với giá sơ chế sẵn; Excel dưới ngưỡng an toàn.
    /// </summary>
    public class PrepOrderScb14bTests
    {
        private static readonly Guid Chicken = new("6b1f9a52-3c0d-4e2a-9f11-0a7d5c3e8b14");
        private static readonly DateTime WeekMonday = new(2034, 8, 7);

        /// <summary>Ngày đối chứng của Gà trong tuần 07–12/08/2034 (1 ngày / tuần).</summary>
        private static DateTime ControlDay => Enumerable.Range(0, 6).Select(i => WeekMonday.AddDays(i)).First(d => PrepOrderService.IsControlDay(Chicken, d, 1));

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private sealed record Ctx(InMemoryApiFactory F, Guid Wh, Guid Kg, Guid SupA, Guid SupB, Guid Prepped, Guid Single);

        /// <summary>Gà (Cần sơ chế): NCC A 50 kg × 70.000, NCC B 30 kg × 76.000 nhận + nhập kho; Bí (Cần sơ chế, chỉ NCC A). Gửi sơ chế tùy chọn.</summary>
        private static async Task<Ctx> ArrangeAsync(DateTime day, bool sendToPrep, string mode = "MEASURE")
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = day.AddHours(6);
            f.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            f.Settings["BusinessRules:Prep:Mode"] = mode;
            f.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "1";
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), a = Guid.NewGuid(), b = Guid.NewGuid(), prepped = Guid.NewGuid(), single = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K14B", Name = "Kho mát 14b", WarehouseType = "COLD", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-14B", Name = "kg" });
                db.Supplier.AddRange(new Supplier { Id = a, Code = "S14BA", Name = "NCC A", Status = "Active" }, new Supplier { Id = b, Code = "S14BB", Name = "NCC B", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = Chicken, Code = "GA14B", Name = "Gà ta 14b", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, LotControl = true, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "GA14B-SC", Name = "Gà ta 14b (sơ chế)", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, LotControl = true, ProcessState = "PREPPED", SourceIngredientId = Chicken, Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = single, Code = "BI14B", Name = "Bí 14b", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, LotControl = true, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            foreach (var (sup, ing, qty, price, no) in new[] { (a, Chicken, 50m, 70_000m, "PO-14BA"), (b, Chicken, 30m, 76_000m, "PO-14BB"), (a, single, 20m, 12_000m, "PO-14BC") })
            {
                Guid po = Guid.NewGuid(), line = Guid.NewGuid();
                await f.SeedAsync(db =>
                {
                    db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = no, PONo = no, SupplierId = sup, OrderDate = day.AddDays(-2), ExpectedDeliveryDate = day.AddHours(5), Status = "Approved" });
                    db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = line, PurchaseOrderId = po, IngredientId = ing, Quantity = qty, UnitId = kg, UomId = kg, UnitPrice = price, LineAmount = qty * price, Amount = qty * price });
                    return Task.CompletedTask;
                });
                (await PostJson(c, "/api/GoodsReceipt/CreateMany", new { warehouseId = wh, listLine = new object[] { new { ingredientId = ing, listPurchaseOrderLineId = new[] { line }, receivedQuantity = qty } } })).Ok();
                if (sendToPrep && ing == Chicken)
                {
                    var receipt = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().Where(r => r.PurchaseOrderId == po).SingleAsync());
                    (await PostJson(c, "/api/GoodsReceipt/SendToPrep", new { id = receipt.Id })).Ok();
                }
            }
            return new Ctx(f, wh, kg, a, b, prepped, single);
        }

        [Fact]
        public void Control_schedule_is_stable_and_respects_days_per_week()
        {
            for (int w = 0; w < 10; w++)
            {
                var monday = WeekMonday.AddDays(7 * w);
                var days = Enumerable.Range(0, 7).Select(i => monday.AddDays(i)).ToList();
                days.Count(d => PrepOrderService.IsControlDay(Chicken, d, 1)).Should().Be(1, "1 ngày / tuần");
                days.Count(d => PrepOrderService.IsControlDay(Chicken, d, 2)).Should().Be(2);
                PrepOrderService.IsControlDay(Chicken, days[6], 2).Should().BeFalse("Chủ nhật không xếp lịch");
                days.Count(d => PrepOrderService.IsControlDay(Chicken, d, 0)).Should().Be(0, "0 = tắt");
                days.Take(6).All(d => PrepOrderService.IsControlDay(Chicken, d, 6)).Should().BeTrue();
                days.Select(d => PrepOrderService.IsControlDay(Chicken, d, 1)).Should().Equal(days.Select(d => PrepOrderService.IsControlDay(Chicken, d, 1)), "cố định theo nguyên liệu × tuần");
            }
            var spread = Enumerable.Range(0, 40).Select(i => new Guid(i + 1, 7, 9, 1, 2, 3, 4, 5, 6, 7, 8))
                .Select(id => Enumerable.Range(0, 6).First(i => PrepOrderService.IsControlDay(id, WeekMonday.AddDays(i), 1))).Distinct().Count();
            spread.Should().BeGreaterThan(2, "các nguyên liệu rải khác ngày, không dồn 1 ngày");
        }

        [Fact]
        public async Task Control_day_lists_ingredient_with_two_suppliers_and_requires_reason_to_skip()
        {
            var x = await ArrangeAsync(ControlDay, sendToPrep: true);
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var board = (await c.GetResultAsync("/api/PrepOrder/GetBoard")).Ok();
            var ctl = board.GetProperty("listControl").EnumerateArray().ToList();
            ctl.Should().ContainSingle("chỉ Gà có ≥ 2 NCC (Bí chỉ NCC A)");
            ctl[0].GetProperty("ingredientId").GetGuid().Should().Be(Chicken);
            ctl[0].GetProperty("listSupplierName").EnumerateArray().Select(s => s.GetString()).Should().Equal("NCC A", "NCC B");
            ctl[0].GetProperty("done").GetBoolean().Should().BeFalse();
            var order = board.GetProperty("listWaiting")[0];
            order.GetProperty("controlRequired").GetBoolean().Should().BeTrue();
            var id = order.GetProperty("id").GetGuid();

            (await PostJson(c, "/api/PrepOrder/Post", new { id, outputQuantity = 64m })).Fail("đo đối chứng");
            var posted = (await PostJson(c, "/api/PrepOrder/Post", new { id, outputQuantity = 64m, skipControlReason = "Hàng về trễ, đã trộn" })).Ok();
            posted.GetProperty("controlNote").GetString().Should().Be("Bỏ đo đối chứng: Hàng về trễ, đã trộn");
            var after = (await c.GetResultAsync("/api/PrepOrder/GetBoard")).Ok().GetProperty("listControl")[0];
            after.GetProperty("skipReason").GetString().Should().Be("Hàng về trễ, đã trộn");
        }

        [Fact]
        public async Task Other_days_do_not_require_control_and_control_weigh_marks_done()
        {
            var other = Enumerable.Range(0, 6).Select(i => WeekMonday.AddDays(i)).First(d => !PrepOrderService.IsControlDay(Chicken, d, 1));
            var y = await ArrangeAsync(other, sendToPrep: true);
            using (var f = y.F)
            {
                using var c = f.CreateAuthorizedClient();
                var board = (await c.GetResultAsync("/api/PrepOrder/GetBoard")).Ok();
                board.GetProperty("listControl").GetArrayLength().Should().Be(0);
                var id = board.GetProperty("listWaiting")[0].GetProperty("id").GetGuid();
                (await PostJson(c, "/api/PrepOrder/Post", new { id, outputQuantity = 64m })).Ok();
            }

            var x = await ArrangeAsync(ControlDay, sendToPrep: true);
            using var f2 = x.F;
            using var c2 = f2.CreateAuthorizedClient();
            var detail = (await c2.GetResultAsync("/api/PrepOrder/GetBoard")).Ok().GetProperty("listWaiting")[0];
            var ids = detail.GetProperty("listLine").EnumerateArray().Select(l => l.GetProperty("id").GetGuid()).ToList();
            (await PostJson(c2, "/api/PrepOrder/Post", new { id = detail.GetProperty("id").GetGuid(), isControl = true, listLine = new[] { new { id = ids[0], outputQuantity = 45m }, new { id = ids[1], outputQuantity = 21m } } })).Ok();
            (await c2.GetResultAsync("/api/PrepOrder/GetBoard")).Ok().GetProperty("listControl")[0].GetProperty("done").GetBoolean().Should().BeTrue();
        }

        [Fact]
        public async Task Scan_lot_creates_prep_order_rejects_reuse_and_non_prep_lots()
        {
            var x = await ArrangeAsync(ControlDay, sendToPrep: false);
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var lots = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().Where(m => m.IngredientId == Chicken || m.IngredientId == x.Single).ToListAsync());
            var chickenLots = lots.Where(l => l.IngredientId == Chicken).Select(l => l.LotNumber!).ToList();
            chickenLots.Should().HaveCount(2);

            var first = (await c.PostAsync("/api/PrepOrder/ScanLot", new FormUrlEncodedContent(new Dictionary<string, string> { ["Code"] = "https://x/l/" + chickenLots[0] })).ContinueWith(t => LegacyResult.ReadAsync(t.Result)).Unwrap()).Ok();
            first.GetProperty("ingredientId").GetGuid().Should().Be(Chicken);
            first.GetProperty("listLine").GetArrayLength().Should().Be(1);
            var second = (await c.PostAsync("/api/PrepOrder/ScanLot", new FormUrlEncodedContent(new Dictionary<string, string> { ["Code"] = chickenLots[1] })).ContinueWith(t => LegacyResult.ReadAsync(t.Result)).Unwrap()).Ok();
            second.GetProperty("id").GetGuid().Should().Be(first.GetProperty("id").GetGuid(), "cùng nguyên liệu + kho + ngày → cùng phiếu Nháp");
            second.GetProperty("inputQuantity").GetDecimal().Should().Be(80m);
            second.GetProperty("controlRequired").GetBoolean().Should().BeTrue("2 NCC, ngày đối chứng");

            (await LegacyResult.ReadAsync(await c.PostAsync("/api/PrepOrder/ScanLot", new FormUrlEncodedContent(new Dictionary<string, string> { ["Code"] = chickenLots[0] })))).Fail("đã nằm trong phiếu sơ chế");
            (await LegacyResult.ReadAsync(await c.PostAsync("/api/PrepOrder/ScanLot", new FormUrlEncodedContent(new Dictionary<string, string> { ["Code"] = "LO-KHONG-CO" })))).Fail("Không tìm thấy lô");
            (await f.QueryAsync(db => db.PrepOrder.AsNoTracking().CountAsync())).Should().Be(1);
        }

        [Fact]
        public async Task Dashboard_compares_suppliers_only_on_unmixed_orders_and_shows_prepped_purchase()
        {
            var x = await ArrangeAsync(ControlDay, sendToPrep: true);
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var id = (await c.GetResultAsync("/api/PrepOrder/GetBoard")).Ok().GetProperty("listWaiting")[0].GetProperty("id").GetGuid();
            (await PostJson(c, "/api/PrepOrder/Post", new { id, outputQuantity = 64m, skipControlReason = "Thử phiếu gộp" })).Ok();
            // Mua thẳng mã sơ chế từ NCC B: 10 kg × 90.000.
            Guid po = Guid.NewGuid(), line = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-14BD", PONo = "PO-14BD", SupplierId = x.SupB, OrderDate = ControlDay.AddDays(-1), ExpectedDeliveryDate = ControlDay.AddHours(5), Status = "Approved" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = line, PurchaseOrderId = po, IngredientId = x.Prepped, Quantity = 10m, UnitId = x.Kg, UomId = x.Kg, UnitPrice = 90_000m, LineAmount = 900_000m, Amount = 900_000m });
                return Task.CompletedTask;
            });
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new { warehouseId = x.Wh, listLine = new object[] { new { ingredientId = x.Prepped, listPurchaseOrderLineId = new[] { line }, receivedQuantity = 10m } } })).Ok();

            var d = (await c.GetResultAsync("/api/WasteReport/GetDashboard")).Ok();
            d.GetProperty("prepOrderCount").GetInt32().Should().Be(1);
            d.GetProperty("prepWastePercent").GetDecimal().Should().Be(20m, "phiếu gộp vẫn vào hao hụt tổng");
            d.GetProperty("mixedOrderCount").GetInt32().Should().Be(1);
            d.GetProperty("listSeries").GetArrayLength().Should().Be(0, "phiếu gộp không vào biểu đồ theo NCC");
            var rows = d.GetProperty("listSupplier").EnumerateArray().ToList();
            rows.Should().ContainSingle("chỉ còn dòng mua sơ chế sẵn");
            rows[0].GetProperty("isPreppedPurchase").GetBoolean().Should().BeTrue();
            rows[0].GetProperty("ingredientId").GetGuid().Should().Be(Chicken, "so cùng nguyên liệu gốc");
            rows[0].GetProperty("realPrice").GetDecimal().Should().Be(90_000m);
            rows[0].GetProperty("wastePercent").GetDecimal().Should().Be(0m);
        }

        [Fact]
        public async Task Ingredient_forms_compare_raw_real_price_with_prepped_purchase_price()
        {
            var x = await ArrangeAsync(ControlDay, sendToPrep: true);
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var id = (await c.GetResultAsync("/api/PrepOrder/GetBoard")).Ok().GetProperty("listWaiting")[0].GetProperty("id").GetGuid();
            (await PostJson(c, "/api/PrepOrder/Post", new { id, outputQuantity = 64m, skipControlReason = "Thử" })).Ok();
            await f.SeedAsync(db =>
            {
                db.SupplierMaterial.AddRange(
                    new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = x.SupA, IngredientId = Chicken, UnitPrice = 70_000m, Status = "Active", EffectiveFrom = ControlDay.AddDays(-30) },
                    new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = x.SupB, IngredientId = x.Prepped, UnitPrice = 85_000m, Status = "Active", EffectiveFrom = ControlDay.AddDays(-30) });
                return Task.CompletedTask;
            });
            var forms = (await c.GetResultAsync($"/api/Ingredient/GetForms?id={Chicken}")).Ok();
            var p = forms.GetProperty("listForm").EnumerateArray().Single(i => i.GetProperty("processState").GetString() == "PREPPED");
            p.GetProperty("avgWastePercent30").GetDecimal().Should().Be(20m);
            p.GetProperty("rawRealPrice").GetDecimal().Should().Be(87_500m, "70.000 ÷ (1 − 20 %)");
            p.GetProperty("directPrice").GetDecimal().Should().Be(85_000m);
            p.GetProperty("directSupplierName").GetString().Should().Be("NCC B");
            p.GetProperty("cheaperWay").GetString().Should().Be("PREPPED");
        }

        [Fact]
        public async Task Below_min_excel_lists_ingredients_under_minimum()
        {
            var x = await ArrangeAsync(ControlDay, sendToPrep: false);
            using var f = x.F;
            await f.SeedAsync(db =>
            {
                db.InventoryPolicy.AddRange(
                    new InventoryPolicy { Id = Guid.NewGuid(), WarehouseId = x.Wh, IngredientId = Chicken, MinimumStock = 100m, SafetyStock = 120m, Status = "Active" },
                    new InventoryPolicy { Id = Guid.NewGuid(), WarehouseId = x.Wh, IngredientId = x.Single, MinimumStock = 5m, Status = "Active" });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            var res = await c.GetAsync("/api/InventoryBalance/ExportBelowMin");
            res.StatusCode.Should().Be(HttpStatusCode.OK);
            res.Content.Headers.ContentDisposition!.FileNameStar.Should().StartWith("Duoi_nguong_an_toan_");
            using var wb = new ClosedXML.Excel.XLWorkbook(await res.Content.ReadAsStreamAsync());
            var ws = wb.Worksheet(1);
            ws.Cell(4, 2).GetString().Should().Be("Gà ta 14b", "Bí 20 kg ≥ tối thiểu 5 → không vào");
            ws.Cell(5, 2).IsEmpty().Should().BeTrue();
            // KHO-2.4 (D-164 i): cột theo mã gốc – Tồn Kho / kho bảo quản / tổng / tối thiểu / thiếu / tối đa / gợi ý (tối đa − tồn) / NCC / trạng thái.
            ws.Cell(4, 6).GetValue<decimal>().Should().Be(80m, "tổng tồn");
            ws.Cell(4, 7).GetValue<decimal>().Should().Be(120m, "MH-1.8 (D-217 i): ngưỡng = tồn an toàn 120 (trước tối thiểu 100)");
            ws.Cell(4, 8).GetValue<decimal>().Should().Be(40m, "thiếu 120 − 80");
            ws.Cell(4, 10).IsEmpty().Should().BeTrue("không có mức tối đa → không gợi ý số");
            ws.Cell(4, 12).GetString().Should().Be("Dưới ngưỡng an toàn");
        }
    }
}

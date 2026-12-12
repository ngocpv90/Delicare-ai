using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// KHO-3.7 (D-186): nhận hàng "theo ngoại lệ" – phương án B. Máy chủ phân loại hàng cân / đóng gói, chọn ngẫu nhiên <c>Receiving:SpotCheckCount</c> dòng
    /// "Cân thật" (tính lại lúc lưu, không lưu bảng / cột), từ chối dòng Cân thật gửi "xác nhận theo đặt" (cả bot), ghi cách nhập vào AuditChange,
    /// Tình trạng kho cảnh báo "nghi không cân".
    /// </summary>
    public class Kho37ReceivingExceptionTests
    {
        private static readonly DateTime Today = new(2034, 11, 7);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private sealed record Ctx(InMemoryApiFactory F, Guid Wh, Guid Po, Dictionary<string, (Guid Ing, Guid Line)> Items);

        /// <summary>1 NCC, 1 đơn: 4 hàng cân (3 theo kg + 1 Cần sơ chế đếm theo con) + 3 hàng đóng gói (bao / chai).</summary>
        private static async Task<Ctx> ArrangeAsync(int spot = 2, Action<InMemoryApiFactory>? cfg = null)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(7);
            f.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            f.Settings["BusinessRules:Prep:Mode"] = "OFF";
            f.Settings["BusinessRules:Ui:UndoSeconds"] = "600";
            f.Settings["BusinessRules:Receiving:SpotCheckCount"] = spot.ToString();
            cfg?.Invoke(f);
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), con = Guid.NewGuid(), bao = Guid.NewGuid(), chai = Guid.NewGuid(), sup = Guid.NewGuid(), po = Guid.NewGuid();
            var items = new Dictionary<string, (Guid, Guid)>();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K37", Name = "Kho hàng hóa K37", WarehouseType = "DRY", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "kg", Name = "kg" });
                db.UnitMeasure.Add(new UnitMeasure { Id = con, Code = "CON", Name = "Con" });
                db.UnitMeasure.Add(new UnitMeasure { Id = bao, Code = "BAO", Name = "Bao" });
                db.UnitMeasure.Add(new UnitMeasure { Id = chai, Code = "CHAI", Name = "Chai" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "SK37", Name = "NCC K37", Status = "Active" });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-K37", PONo = "PO-K37", SupplierId = sup, OrderDate = Today.AddDays(-1), ExpectedDeliveryDate = Today.AddHours(6), Status = "Approved" });
                void Add(string name, Guid unit, decimal qty, bool prep = false)
                {
                    Guid ing = Guid.NewGuid(), line = Guid.NewGuid();
                    db.Ingredient.Add(new Ingredient { Id = ing, Code = "K37-" + items.Count, Name = name, BaseUnitId = unit, StorageType = "DRY", QcRequired = false, Status = "Active", ProcessState = "RAW", RequiresPrep = prep });
                    db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = line, PurchaseOrderId = po, IngredientId = ing, Quantity = qty, UnitId = unit, UomId = unit, UnitPrice = 1000m, LineAmount = qty * 1000m, Amount = qty * 1000m });
                    items[name] = (ing, line);
                }
                Add("Thịt heo K37", kg, 12m);
                Add("Cá K37", kg, 18m);
                Add("Rau K37", kg, 20m);
                Add("Gà nguyên con K37", con, 10m, prep: true);
                Add("Gạo K37", bao, 4m);
                Add("Dầu ăn K37", chai, 6m);
                Add("Nước mắm K37", chai, 8m);
                return Task.CompletedTask;
            });
            return new Ctx(f, wh, po, items);
        }

        private static List<JsonElement> Lines(JsonElement bundle) => [.. bundle.GetProperty("listLine").EnumerateArray()];

        private static object Line(Ctx x, string name, decimal qty, string? method) => new
        {
            ingredientId = x.Items[name].Ing, listPurchaseOrderLineId = new[] { x.Items[name].Line }, receivedQuantity = qty, entryMethod = method,
        };

        [Fact]
        public async Task Bundle_classifies_weigh_and_packaged_lines_and_picks_spot_lines_among_weigh_lines_only()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var b = (await c.GetResultAsync("/api/PurchaseOrder/GetReceivingBundle?keyword=PO-K37")).Ok();
            var lines = Lines(b);
            var weigh = lines.Where(l => l.GetProperty("weigh").GetBoolean()).Select(l => l.GetProperty("ingredientName").GetString()).ToList();
            weigh.Should().BeEquivalentTo(["Thịt heo K37", "Cá K37", "Rau K37", "Gà nguyên con K37"], "kg + Cần sơ chế = hàng cân; bao / chai = đóng gói");
            lines.Take(4).All(l => l.GetProperty("weigh").GetBoolean()).Should().BeTrue("hàng cân xếp trên");
            var spot = lines.Where(l => l.GetProperty("spotCheck").GetBoolean()).ToList();
            spot.Should().HaveCount(2);
            spot.All(l => l.GetProperty("weigh").GetBoolean()).Should().BeTrue("Cân thật chỉ chọn trong hàng cân");
            b.GetProperty("spotCheckCount").GetInt32().Should().Be(2);
            // Mở lại cùng ngày → cùng dòng Cân thật (tính lại được lúc lưu).
            var again = Lines((await c.GetResultAsync("/api/PurchaseOrder/GetReceivingBundle?keyword=PO-K37")).Ok()).Where(l => l.GetProperty("spotCheck").GetBoolean())
                .Select(l => l.GetProperty("ingredientId").GetGuid());
            again.Should().BeEquivalentTo(spot.Select(l => l.GetProperty("ingredientId").GetGuid()));
        }

        [Fact]
        public async Task Spot_line_sent_as_confirmed_is_rejected_typed_is_saved_and_entry_methods_go_to_audit_log()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var lines = Lines((await c.GetResultAsync("/api/PurchaseOrder/GetReceivingBundle?keyword=PO-K37")).Ok());
            var spotNames = lines.Where(l => l.GetProperty("spotCheck").GetBoolean()).Select(l => l.GetProperty("ingredientName").GetString()!).ToList();
            var otherWeigh = lines.Where(l => l.GetProperty("weigh").GetBoolean() && !l.GetProperty("spotCheck").GetBoolean()).Select(l => l.GetProperty("ingredientName").GetString()!).ToList();
            decimal Rem(string n) => lines.Single(l => l.GetProperty("ingredientName").GetString() == n).GetProperty("remaining").GetDecimal();

            // Form gửi "xác nhận theo đặt" cho dòng Cân thật → từ chối, nêu tên mặt hàng, không lập phiếu.
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh, listLine = new[] { Line(x, spotNames[0], Rem(spotNames[0]), "CONFIRMED"), Line(x, otherWeigh[0], Rem(otherWeigh[0]), "CONFIRMED") },
            })).Fail(spotNames[0]);
            (await f.QueryAsync(db => db.GoodsReceipt.CountAsync())).Should().Be(0);

            // Gõ số dòng Cân thật (lệch 5 %) + xác nhận các dòng cân khác + đóng gói điền sẵn (1 dòng gõ thiếu) → lưu được.
            var body = spotNames.Select(n => Line(x, n, Rem(n) * 0.95m, "TYPED"))
                .Concat(otherWeigh.Select(n => Line(x, n, Rem(n), "CONFIRMED")))
                .Append(Line(x, "Gạo K37", 4m, "CONFIRMED")).Append(Line(x, "Dầu ăn K37", 5m, "TYPED")).Append(Line(x, "Nước mắm K37", 8m, null)).ToArray();
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new { warehouseId = x.Wh, shortDecision = "TOP_UP", listLine = body })).Ok();

            var logs = await f.QueryAsync(db => db.AuditChange.AsNoTracking().Where(a => a.Action == ReceivingEntry.Action && a.EntityName == ReceivingEntry.Entity).ToListAsync());
            logs.Should().HaveCount(7, "mỗi dòng nhận một bản ghi cách nhập");
            var entries = logs.Select(a => ReceivingEntry.Parse(a.IdChange!.Value, a.CreatedBy, a.Changes)!).ToList();
            entries.Count(e => e.Method == ReceivingEntry.Spot).Should().Be(2);
            entries.Count(e => e.Method == ReceivingEntry.Confirmed).Should().Be(otherWeigh.Count + 1);
            entries.Count(e => e.Method == ReceivingEntry.Typed).Should().Be(2, "đóng gói gõ số + trống cờ = gõ số");
            entries.Count(e => e.Weigh).Should().Be(4);
            entries.Where(e => e.Method == ReceivingEntry.Spot).Should().OnlyContain(e => e.Received == e.Expected * 0.95m);
            logs.Should().OnlyContain(a => a.Changes!.Contains("- Cách nhập: "), "nhật ký có tên tiếng Việt");
        }

        [Fact]
        public async Task Bot_style_save_typing_spot_lines_passes_and_spot_check_off_accepts_confirmed()
        {
            // Bot "Nhận đủ": hỏi số cân dòng Cân thật (TYPED), dòng khác CONFIRMED – máy chủ nhận.
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var lines = Lines((await c.GetResultAsync("/api/PurchaseOrder/GetReceivingBundle?keyword=PO-K37")).Ok());
            var body = lines.Select(l =>
            {
                string n = l.GetProperty("ingredientName").GetString()!;
                bool spot = l.GetProperty("spotCheck").GetBoolean();
                return Line(x, n, l.GetProperty("remaining").GetDecimal(), spot ? "TYPED" : "CONFIRMED");
            }).ToArray();
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new { warehouseId = x.Wh, listLine = body })).Ok();

            var y = await ArrangeAsync(spot: 0);
            using var f2 = y.F;
            using var c2 = f2.CreateAuthorizedClient();
            var b2 = Lines((await c2.GetResultAsync("/api/PurchaseOrder/GetReceivingBundle?keyword=PO-K37")).Ok());
            b2.Should().OnlyContain(l => !l.GetProperty("spotCheck").GetBoolean(), "SpotCheckCount = 0 → tắt Cân thật");
            (await PostJson(c2, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = y.Wh, listLine = b2.Select(l => Line(y, l.GetProperty("ingredientName").GetString()!, l.GetProperty("remaining").GetDecimal(), "CONFIRMED")).ToArray(),
            })).Ok();
        }

        [Fact]
        public async Task Warehouse_status_flags_receiver_whose_spot_lines_deviate_while_confirming_everything()
        {
            var x = await ArrangeAsync(cfg: f => { f.Settings["BusinessRules:Receiving:SuspectMinSpot"] = "2"; f.Settings["BusinessRules:Receiving:SuspectConfirmPct"] = "50"; });
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var lines = Lines((await c.GetResultAsync("/api/PurchaseOrder/GetReceivingBundle?keyword=PO-K37")).Ok());
            var body = lines.Where(l => l.GetProperty("weigh").GetBoolean()).Select(l =>
            {
                string n = l.GetProperty("ingredientName").GetString()!;
                decimal rem = l.GetProperty("remaining").GetDecimal();
                return l.GetProperty("spotCheck").GetBoolean() ? Line(x, n, rem * 0.9m, "TYPED") : Line(x, n, rem, "CONFIRMED");
            }).ToArray();
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new { warehouseId = x.Wh, shortDecision = "TOP_UP", listLine = body })).Ok();

            var st = (await c.GetResultAsync("/api/WarehouseToday/GetStatus")).Ok();
            var who = st.GetProperty("listWeighing").EnumerateArray().ToList();
            who.Should().HaveCount(1);
            who[0].GetProperty("tone").GetString().Should().Be("danger", "Cân thật lệch TB 10 % mà 50 % dòng cân xác nhận theo đặt");
            who[0].GetProperty("detail").GetString().Should().Contain("50 % xác nhận theo đặt").And.Contain("Cân thật lệch TB 10 %");

            // Hoàn tác phiếu → không còn tính vào chỉ số.
            var ids = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().Select(r => r.Id).ToListAsync());
            (await PostJson(c, "/api/GoodsReceipt/Undo", new { listId = ids })).Ok();
            (await c.GetResultAsync("/api/WarehouseToday/GetStatus")).Ok().GetProperty("listWeighing").GetArrayLength().Should().Be(0);
        }

        [Fact]
        public void Spot_pick_is_deterministic_per_supplier_day_and_bounded_by_count()
        {
            var key = ReceivingEntry.Key(null);
            var cands = Enumerable.Range(0, 10).Select(i => new ReceivingEntry.Candidate("k" + i, Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()])).ToList();
            Guid sup = Guid.NewGuid();
            var a = ReceivingEntry.Pick(cands, sup, Today, key, 2);
            a.Should().HaveCount(2).And.BeEquivalentTo(ReceivingEntry.Pick(cands, sup, Today, key, 2));
            ReceivingEntry.Pick(cands.Take(1), sup, Today, key, 2).Should().HaveCount(1, "ít dòng hơn số chọn → tất cả");
            ReceivingEntry.Pick(cands, sup, Today, key, 0).Should().BeEmpty();
            var days = Enumerable.Range(0, 20).Select(d => string.Join(",", ReceivingEntry.Pick(cands, sup, Today.AddDays(d), key, 2).OrderBy(k => k))).Distinct().Count();
            days.Should().BeGreaterThan(1, "mỗi ngày chọn khác – người nhận không đoán trước");
        }

        [Theory]
        [InlineData("kg", false, true)]
        [InlineData("KG", false, true)]
        [InlineData("Lạng", false, true)]
        [InlineData("BAO", false, false)]
        [InlineData("CON", true, true)]
        [InlineData(null, false, true)]
        public void Weigh_classification_follows_unit_and_prep_flag(string? unit, bool prep, bool weigh)
            => ReceivingEntry.IsWeigh(new Ingredient { RequiresPrep = prep }, unit, new ReceivingRulesOptions()).Should().Be(weigh);
    }
}

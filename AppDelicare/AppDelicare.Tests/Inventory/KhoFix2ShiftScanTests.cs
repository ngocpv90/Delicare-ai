using System.Net;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// KHO-FIX-2.0 / 2.1 (anh giao 24/12/2026): Xuất cho bếp theo ca – người dùng thấy MỘT lần xuất của ca (một lượt quét, một lần ghi sổ),
    /// bên dưới vẫn giữ phiếu theo lệnh (món) × kho vì giá vốn tính theo lệnh. Test tái hiện viết TRƯỚC khi sửa.
    /// Kịch bản: ca Trưa 2 món (Gà kho, Gà rang) cùng dùng gà (kho mát, 1 lô) + gạo (kho khô); 100 suất mỗi món.
    /// </summary>
    public class KhoFix2ShiftScanTests
    {
        private static readonly DateTime Day = new(2035, 4, 18);

        private sealed record Dish2(string Key, (string Item, decimal Per100)[] Lines);
        private sealed record Stock(string Item, string Wh, decimal Qty, int ExpiryDays = 30, string Lot = "");

        private sealed class Ctx
        {
            public Dictionary<string, Guid> Ing { get; } = [];
            public Dictionary<string, Guid> Wh { get; } = [];
            public Dictionary<string, Guid> Dish { get; } = [];
            public Dictionary<string, string> Lot { get; } = [];
            public Guid Kg { get; set; }
            public string Shift { get; set; } = string.Empty;
        }

        private static InMemoryApiFactory New(DateTime? now = null)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = now ?? Day.AddDays(-1).AddHours(20).AddMinutes(5);
            f.Settings["BusinessRules:ProductionRequireSampleBeforeRelease"] = "false";
            return f;
        }

        private static int MenuDay(DateTime d) => d.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;

        /// <summary>Thực đơn ca Trưa nhiều món (mỗi món một lệnh SX), đơn 100 suất; tồn theo <paramref name="stock"/> (gà = CHILLED, còn lại DRY).</summary>
        private static async Task<Ctx> SeedAsync(InMemoryApiFactory f, string code, Dish2[] dishes, Stock[] stock)
        {
            var x = new Ctx { Kg = Guid.NewGuid(), Shift = "TRUA" + code };
            Guid menu = Guid.NewGuid(), customer = Guid.NewGuid(), order = Guid.NewGuid(), shift = Guid.NewGuid();
            var items = dishes.SelectMany(d => d.Lines.Select(l => l.Item)).Concat(stock.Select(s => s.Item)).Distinct().ToList();
            foreach (var i in items)
            {
                x.Ing[i] = Guid.NewGuid();
            }
            x.Wh["A"] = Guid.NewGuid();
            x.Wh["B"] = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = x.Kg, Code = "KG-" + code, Name = "kg", DecimalPrecision = 3 });
                db.Warehouse.Add(new Warehouse { Id = x.Wh["A"], Code = "KHO-A-" + code, Name = "Kho khô " + code, WarehouseType = "DRY", Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = x.Wh["B"], Code = "KHO-B-" + code, Name = "Kho mát " + code, WarehouseType = "CHILLED", Status = "Active" });
                foreach (var i in items)
                {
                    db.Ingredient.Add(new Ingredient { Id = x.Ing[i], Code = i.ToUpperInvariant() + "-" + code, Name = i + " " + code, BaseUnitId = x.Kg, ProcessState = "RAW",
                        StorageType = i == "ga" ? "CHILLED" : "DRY", Status = "Active", StandardWastePercent = 0 });
                }
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "TD-" + code, Name = "TĐ " + code, VersionNo = 1, Status = "Published" });
                int seq = 0;
                foreach (var d in dishes)
                {
                    Guid dish = Guid.NewGuid();
                    x.Dish[d.Key] = dish;
                    db.Dish.Add(new Dish { Id = dish, Code = d.Key.ToUpperInvariant() + "-" + code, Name = d.Key + " " + code, Status = "Active" });
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = "TRUA", DayOfWeek = MenuDay(Day), SequenceNo = 1, SortOrder = ++seq }); // SequenceNo = số lựa chọn (LC1) – mọi món cùng một bữa
                    db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish, VersionNo = 1, Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = Day.AddDays(-30),
                        LockedAt = Day.AddDays(-30), SnapshotJson = JsonSerializer.Serialize(d.Lines.Select((l, n) => new { IngredientId = x.Ing[l.Item], Quantity = l.Per100, UnitId = x.Kg, WastePercent = 0m, SequenceNo = n + 1 })) });
                }
                db.Customer.Add(new Customer { Id = customer, Code = "K" + code, Name = "Khách " + code, DisplayName = "Khách " + code, CIF = "K" + code, CustomerType = "FACTORY", Status = "Active" });
                db.Order.Add(new Order { Id = order, OrderNumber = "DH-" + code, CustomerId = customer, OrderDate = Day.AddDays(-3), MealDate = Day, DeliveryDate = Day, Status = "Confirmed", TotalQuantity = 100 });
                db.Shift.Add(new Shift { Id = shift, Code = x.Shift, Name = "Ca Trưa " + code, StartTime = new TimeSpan(10, 0, 0), Status = "Active" });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = menu, MealType = "TRUA", ShiftId = shift, Quantity = 100, LineAmount = 0 });
                var ledger = new InventoryLedgerService(db);
                int n = 0;
                foreach (var s in stock)
                {
                    Guid lot = Guid.NewGuid();
                    string lotNo = s.Lot.Length > 0 ? s.Lot : $"L{++n}-{code}";
                    x.Lot[s.Item + "@" + s.Wh + (s.Lot.Length > 0 ? "#" + s.Lot : string.Empty)] = lotNo;
                    db.MaterialLot.Add(new MaterialLot { Id = lot, IngredientId = x.Ing[s.Item], LotNumber = lotNo, LotNo = lotNo, ExpiryDate = Day.AddDays(s.ExpiryDays), ReceivedDate = Day.AddDays(-2),
                        QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 1000 });
                    await ledger.PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-" + lotNo, WarehouseId = x.Wh[s.Wh], IngredientId = x.Ing[s.Item], MaterialLotId = lot,
                        UnitId = x.Kg, QuantityIn = s.Qty, UnitCost = 1000 });
                }
            });
            return x;
        }

        private static readonly Dish2[] TwoChickenDishes =
        [
            new("gakho", [("ga", 15m), ("gao", 10m)]),
            new("garang", [("ga", 12m), ("gao", 8m)]),
        ];

        private static async Task LockAsync(HttpClient c)
        {
            var auto = (await c.PostFormAsync("/api/Order/LockByMealDate", ("MealDate", Day))).Ok().GetProperty("autoPlan");
            auto.GetProperty("status").GetString().Should().Be("RELEASED", string.Join("; ", auto.GetProperty("listReason").EnumerateArray().Select(r => r.GetString())));
        }

        private sealed record Line(Guid IssueId, string Status, Guid WarehouseId, Guid OrderId, Guid IngredientId, decimal Quantity, Guid? LotId, bool Confirmed, string Kind);

        private static Task<List<Line>> LinesAsync(InMemoryApiFactory f)
            => f.QueryAsync(db => (from i in db.MaterialIssue.AsNoTracking()
                                   join l in db.MaterialIssueLine.AsNoTracking() on i.Id equals l.MaterialIssueId
                                   where !i.IsDeleted && !l.IsDeleted && i.Status != MaterialIssueStatus.Cancelled && l.Quantity > 0
                                   select new Line(i.Id, i.Status, i.WarehouseId, i.ProductionOrderId, l.IngredientId, l.Quantity, l.MaterialLotId, l.LotConfirmed, i.IssueKind ?? "")).ToListAsync());

        private static async Task<JsonElement> KitchenOutAsync(HttpClient c, Ctx x)
            => (await c.GetResultAsync($"/api/WarehouseToday/GetKitchenOut?date={Day:yyyy-MM-dd}&shiftCode={x.Shift}")).Ok();

        private static string TagOf(JsonElement kitchenOut) => kitchenOut.GetProperty("listStore").EnumerateArray().First().GetProperty("tag").GetString()!;

        private static Task<decimal> OnHandAsync(InMemoryApiFactory f, Guid ingredient)
            => f.QueryAsync(db => db.InventoryBalance.AsNoTracking().Where(b => b.IngredientId == ingredient && !b.IsDeleted).SumAsync(b => b.OnHandQuantity));

        // ------------------------------------------------------------------ 2.1 a: một lần quét cho mọi phiếu ca của cùng lô
        [Fact]
        public async Task One_scan_confirms_the_lot_on_every_shift_issue_that_needs_it()
        {
            using var f = New();
            var x = await SeedAsync(f, "KF1", TwoChickenDishes, [new("ga", "B", 40), new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(c);
            var before = (await LinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"]).ToList();
            before.Select(l => l.IssueId).Distinct().Should().HaveCount(2, "hai món = hai lệnh = hai phiếu gà ở kho mát");
            before.Should().OnlyContain(l => !l.Confirmed);

            f.Clock.FixedNow = Day.AddHours(7);
            var ko = await KitchenOutAsync(c, x);
            var r = (await c.PostFormAsync("/api/MaterialIssue/ScanShiftLot", ("Tag", TagOf(ko)), ("Code", x.Lot["ga@B"]))).Ok();
            r.GetProperty("status").GetString().Should().Be("OK");
            var after = (await LinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"]).ToList();
            after.Should().OnlyContain(l => l.Confirmed, "một lần quét xác nhận cả hai phiếu");
            after.Sum(l => l.Quantity).Should().Be(27m, "không đổi số");

            // Quét lại (kiện khác cùng lô / bấm hai lần) – không đổi gì.
            var again = (await c.PostFormAsync("/api/MaterialIssue/ScanShiftLot", ("Tag", TagOf(ko)), ("Code", x.Lot["ga@B"]))).Ok();
            again.GetProperty("status").GetString().Should().Be("OK");
            (await LinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"]).Sum(l => l.Quantity).Should().Be(27m);
        }

        /// <summary>"Số lấy từ lô này" chia lần lượt cho các phiếu: 20 kg lô 1 → phiếu đầu 15 (đủ), phiếu sau 5 (tách dòng, 7 chờ lô khác).</summary>
        [Fact]
        public async Task Scan_quantity_is_spread_over_the_shift_issues_in_order()
        {
            using var f = New();
            var x = await SeedAsync(f, "KF2", TwoChickenDishes, [new("ga", "B", 40, 5, "GA1-KF2"), new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(c);
            f.Clock.FixedNow = Day.AddHours(7);
            var ko = await KitchenOutAsync(c, x);
            // Bao lô GA1 chỉ có 20 kg trong tay (cần 15 + 12): phiếu đầu đủ 15, phiếu sau tách 5 đã quét + 7 chờ quét.
            (await c.PostFormAsync("/api/MaterialIssue/ScanShiftLot", ("Tag", TagOf(ko)), ("Code", "GA1-KF2"), ("Quantity", 20))).Ok().GetProperty("issueCount").GetInt32().Should().Be(2);
            var ga = (await LinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"]).ToList();
            ga.Where(l => l.Confirmed).Sum(l => l.Quantity).Should().Be(20m, "20 kg từ lô quét chia lần lượt cho các phiếu");
            ga.Where(l => !l.Confirmed).Sum(l => l.Quantity).Should().Be(7m, "phần còn lại chờ quét");
            ga.Sum(l => l.Quantity).Should().Be(27m, "không mất / thêm số");
            // Quét tiếp bao khác cùng lô (để trống số = đủ số cần) → xác nhận hết.
            (await c.PostFormAsync("/api/MaterialIssue/ScanShiftLot", ("Tag", TagOf(ko)), ("Code", "GA1-KF2"))).Ok();
            (await LinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"]).Should().OnlyContain(l => l.Confirmed);
        }

        /// <summary>Lô tạm giữ / mã lạ: báo lỗi, không đổi phiếu nào.</summary>
        [Fact]
        public async Task Blocked_or_unknown_lot_changes_nothing()
        {
            using var f = New();
            var x = await SeedAsync(f, "KF3", TwoChickenDishes, [new("ga", "B", 40), new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(c);
            f.Clock.FixedNow = Day.AddHours(7);
            var ko = await KitchenOutAsync(c, x);
            (await c.PostFormAsync("/api/MaterialIssue/ScanShiftLot", ("Tag", TagOf(ko)), ("Code", "KHONG-CO-LO"))).Fail("Không tìm thấy lô");
            await f.SeedAsync(async db => { var l = await db.MaterialLot.SingleAsync(m => m.LotNumber == x.Lot["ga@B"]); l.QcStatus = "HOLD"; l.QualityStatus = "HOLD"; l.Status = "OnHold"; });
            (await c.PostFormAsync("/api/MaterialIssue/ScanShiftLot", ("Tag", TagOf(ko)), ("Code", x.Lot["ga@B"]))).Fail();
            (await LinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"]).Should().OnlyContain(l => !l.Confirmed);
        }

        // ------------------------------------------------------------------ 2.1 c: số trên ca / tab = mặt hàng chờ xuất
        [Fact]
        public async Task Shift_count_is_items_waiting_not_issue_lines()
        {
            using var f = New();
            var x = await SeedAsync(f, "KF4", TwoChickenDishes, [new("ga", "B", 40), new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(c);
            f.Clock.FixedNow = Day.AddHours(7);
            var ko = await KitchenOutAsync(c, x);
            var sh = ko.GetProperty("listShift").EnumerateArray().Single(s => s.GetProperty("shiftCode").GetString() == x.Shift);
            sh.GetProperty("draftLineCount").GetInt32().Should().Be(4, "giữ số cũ: 2 phiếu × 2 dòng");
            sh.GetProperty("pendingItemCount").GetInt32().Should().Be(2, "gà + gạo = 2 mặt hàng chờ xuất");
        }

        // ------------------------------------------------------------------ 2.1 e: ghi sổ hai lần / cùng lúc không trừ kho hai lần
        [Fact]
        public async Task Posting_a_warehouse_twice_or_concurrently_deducts_stock_once()
        {
            using var f = New();
            var x = await SeedAsync(f, "KF5", TwoChickenDishes, [new("ga", "B", 40), new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(c);
            f.Clock.FixedNow = Day.AddHours(7);
            var ko = await KitchenOutAsync(c, x);
            string tag = TagOf(ko);
            // Bấm 2 lần liên tiếp (InMemory không có khóa thật; tranh chấp song song trên SQL Server do sp_getapplock theo phiếu / dòng tồn chặn – DbLocks).
            (await c.PostFormAsync("/api/MaterialIssue/PostShiftByWarehouse", ("Tag", tag), ("WarehouseId", x.Wh["A"]))).Ok();
            (await c.PostFormAsync("/api/MaterialIssue/PostShiftByWarehouse", ("Tag", tag), ("WarehouseId", x.Wh["A"]))).Code.Should().Be(400, "bấm lại: không còn phiếu Nháp");
            (await OnHandAsync(f, x.Ing["gao"])).Should().Be(12m, "30 − 18 = 12, chỉ trừ một lần");
        }

        // ------------------------------------------------------------------ 2.1 d: hủy cả lần xuất của ca – tất cả hoặc không gì
        [Fact]
        public async Task Cancel_shift_issue_restores_all_or_nothing()
        {
            using var f = New();
            var x = await SeedAsync(f, "KF6", TwoChickenDishes, [new("ga", "B", 40), new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(c);
            f.Clock.FixedNow = Day.AddHours(7);
            var ko = await KitchenOutAsync(c, x);
            string tag = TagOf(ko);
            (await c.PostFormAsync("/api/MaterialIssue/ScanShiftLot", ("Tag", tag), ("Code", x.Lot["ga@B"]))).Ok();
            (await c.PostFormAsync("/api/MaterialIssue/PostShiftByWarehouse", ("Tag", tag), ("WarehouseId", x.Wh["A"]))).Ok();
            (await c.PostFormAsync("/api/MaterialIssue/PostShiftByWarehouse", ("Tag", tag), ("WarehouseId", x.Wh["B"]))).Ok();
            (await OnHandAsync(f, x.Ing["gao"])).Should().Be(12m);
            (await OnHandAsync(f, x.Ing["ga"])).Should().Be(13m);

            // Một mẻ đã nấu → không hủy phiếu nào.
            Guid cookedOrder = await f.QueryAsync(db => db.ProductionOrder.AsNoTracking().Where(o => o.DishId == x.Dish["garang"]).Select(o => o.Id).SingleAsync());
            await f.SeedAsync(async db => { foreach (var bt in await db.ProductionBatch.Where(b => b.ProductionOrderId == cookedOrder).ToListAsync()) { bt.Status = ProductionBatchStatus.Cooking; } });
            var blocked = await c.PostFormAsync("/api/MaterialIssue/CancelShift", ("Tag", tag), ("Reason", "Xuất nhầm ca"));
            blocked.Fail();
            (await LinesAsync(f)).Where(l => l.Kind == MaterialIssueKind.Shift).Should().OnlyContain(l => l.Status == MaterialIssueStatus.Issued, "một phiếu không hủy được thì không hủy phiếu nào");
            (await OnHandAsync(f, x.Ing["gao"])).Should().Be(12m);

            // Mẻ chưa nấu → hủy hết, tồn về như trước.
            await f.SeedAsync(async db => { foreach (var bt in await db.ProductionBatch.Where(b => b.ProductionOrderId == cookedOrder).ToListAsync()) { bt.Status = ProductionBatchStatus.Planned; } });
            (await c.PostFormAsync("/api/MaterialIssue/CancelShift", ("Tag", tag), ("Reason", "Xuất nhầm ca"))).Ok();
            (await OnHandAsync(f, x.Ing["gao"])).Should().Be(30m);
            (await OnHandAsync(f, x.Ing["ga"])).Should().Be(40m);
            (await f.QueryAsync(db => db.MaterialIssue.AsNoTracking().Where(i => i.IssueKind == MaterialIssueKind.Shift && i.Status == MaterialIssueStatus.Issued).CountAsync())).Should().Be(0);
            // Chạy bù (màn tự gọi sau khi hủy) → ca có lại phiếu Nháp để quét / ghi sổ lại.
            (await c.PostFormAsync("/api/MaterialIssue/SyncShiftIssues", ("Date", Day))).Ok();
            var again = (await KitchenOutAsync(c, x)).GetProperty("listItem").EnumerateArray().ToList();
            again.Single(i => i.GetProperty("ingredientId").GetGuid() == x.Ing["gao"]).GetProperty("draftQuantity").GetDecimal().Should().Be(18m);
            again.Single(i => i.GetProperty("ingredientId").GetGuid() == x.Ing["ga"]).GetProperty("draftQuantity").GetDecimal().Should().Be(27m);
        }

        // ------------------------------------------------------------------ 2.0: nghi vấn xuất dư
        /// <summary>Xuất bổ sung khi phiếu ca còn Nháp: phiếu ca không tự giảm; phép kiểm định mức (đã + Nháp + mới) bắt lý do nên không vượt mà không báo;
        /// chạy bù sau đó tính cả phần bổ sung đã xuất nên không thêm trùng.</summary>
        [Fact]
        public async Task Extra_issue_while_shift_draft_open_is_flagged_and_not_topped_up_again()
        {
            using var f = New();
            var x = await SeedAsync(f, "KF7", TwoChickenDishes, [new("ga", "B", 60), new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(c);
            f.Clock.FixedNow = Day.AddHours(7);
            Guid order = await f.QueryAsync(db => db.ProductionOrder.AsNoTracking().Where(o => o.DishId == x.Dish["gakho"]).Select(o => o.Id).SingleAsync());
            Guid batch = await f.QueryAsync(db => db.ProductionBatch.AsNoTracking().Where(b => b.ProductionOrderId == order).Select(b => b.Id).FirstAsync());
            // Kho lập phiếu bổ sung 15 kg gà cho mẻ khi phiếu ca (15 kg) còn Nháp → vượt định mức → bắt lý do.
            var noReason = await c.PostJsonAsync("/api/MaterialIssue/Create", new
            {
                WarehouseId = x.Wh["B"], IssueKind = "EXTRA", ProductionBatchId = batch, Post = true,
                ListLine = new[] { new { IngredientId = x.Ing["ga"], Quantity = 15m } },
            });
            noReason.Code.Should().Be(400, "đã có 15 kg gà trong phiếu ca Nháp – bổ sung 15 kg nữa vượt định mức phải có lý do");
            noReason.Message.Should().Contain("định mức");
            var before = (await LinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"] && l.OrderId == order).Sum(l => l.Quantity);
            (await c.PostFormAsync("/api/MaterialIssue/SyncShiftIssues", ("Date", Day))).Ok();
            (await LinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"] && l.OrderId == order).Sum(l => l.Quantity).Should().Be(before, "chạy bù không thêm trùng");
        }

        // ------------------------------------------------------------------ 2.2: dữ liệu cho màn – hàng phải quét, món dùng, lần ghi sổ gần nhất
        [Fact]
        public async Task Kitchen_out_marks_fresh_items_dishes_and_last_post()
        {
            using var f = New();
            var x = await SeedAsync(f, "KFA", TwoChickenDishes, [new("ga", "B", 40), new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(c);
            f.Clock.FixedNow = Day.AddHours(7);
            var ko = await KitchenOutAsync(c, x);
            var items = ko.GetProperty("listItem").EnumerateArray().ToList();
            var ga = items.Single(i => i.GetProperty("ingredientId").GetGuid() == x.Ing["ga"]);
            ga.GetProperty("mustScan").GetBoolean().Should().BeTrue("gà mát = hàng phải quét tem (D-197 e)");
            ga.GetProperty("unscannedQuantity").GetDecimal().Should().Be(27m);
            ga.GetProperty("dishText").GetString().Should().Contain("gakho").And.Contain("garang");
            items.Single(i => i.GetProperty("ingredientId").GetGuid() == x.Ing["gao"]).GetProperty("mustScan").GetBoolean().Should().BeFalse();
            var store = ko.GetProperty("listStore").EnumerateArray().Single(s => s.GetProperty("warehouseId").GetGuid() == x.Wh["B"]);
            store.GetProperty("itemCount").GetInt32().Should().Be(1);
            store.GetProperty("unscannedItemCount").GetInt32().Should().Be(1);
            ko.GetProperty("lastPosted").ValueKind.Should().Be(JsonValueKind.Null);
            (await c.PostFormAsync("/api/MaterialIssue/PostShiftByWarehouse", ("Tag", TagOf(ko)), ("WarehouseId", x.Wh["A"]))).Ok();
            var lp = (await KitchenOutAsync(c, x)).GetProperty("lastPosted");
            lp.GetProperty("itemCount").GetInt32().Should().Be(1);
            lp.GetProperty("issueCount").GetInt32().Should().Be(2);
            lp.GetProperty("kitchenReceived").GetBoolean().Should().BeFalse();
            lp.GetProperty("cancelBlockedReason").ValueKind.Should().Be(JsonValueKind.Null);
        }

        [Fact]
        public async Task Shift_posted_days_ahead_still_shows_as_posted()
        {
            // Ghi sổ sớm hơn ngày nấu > 3 ngày: dải "đã xuất" + Hủy lần xuất này vẫn phải hiện (lọc phiếu cũ tính từ ngày sớm hơn giữa hôm nay và ngày xem).
            using var f = New();
            var x = await SeedAsync(f, "KFB", TwoChickenDishes, [new("ga", "B", 40), new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(c);
            // Kế hoạch phát hành sớm 5 ngày (vd. lập kế hoạch cả tuần): phiếu xuất ca mang ngày tạo sớm.
            await f.SeedAsync(async db => { foreach (var i in await db.MaterialIssue.ToListAsync()) i.IssueDate = Day.AddDays(-5).AddHours(9); await db.SaveChangesAsync(); });
            f.Clock.FixedNow = Day.AddDays(-5).AddHours(10);
            var ko = await KitchenOutAsync(c, x);
            (await c.PostFormAsync("/api/MaterialIssue/PostShiftByWarehouse", ("Tag", TagOf(ko)), ("WarehouseId", x.Wh["A"]))).Ok();
            var after = await KitchenOutAsync(c, x);
            after.GetProperty("lastPosted").ValueKind.Should().Be(JsonValueKind.Object);
            // Ghi sổ hết mọi kho (không còn phiếu Nháp) → khóa lần xuất vẫn đúng, Hủy lần xuất này hủy được.
            (await c.PostFormAsync("/api/MaterialIssue/ScanShiftLot", ("Tag", TagOf(ko)), ("Code", x.Lot["ga@B"]))).Ok();
            (await c.PostFormAsync("/api/MaterialIssue/PostShiftByWarehouse", ("Tag", TagOf(ko)), ("WarehouseId", x.Wh["B"]))).Ok();
            var lp = (await KitchenOutAsync(c, x)).GetProperty("lastPosted");
            lp.GetProperty("tag").GetString().Should().Be(TagOf(ko));
            (await c.PostFormAsync("/api/MaterialIssue/CancelShift", ("Tag", lp.GetProperty("tag").GetString()!), ("Reason", "thử hủy"))).Ok();
            after.GetProperty("listItem").EnumerateArray().Single(i => i.GetProperty("ingredientId").GetGuid() == x.Ing["gao"])
                .GetProperty("warehouseId").GetGuid().Should().Be(x.Wh["A"]);
        }

        // ------------------------------------------------------------------ 2.8 / AC 11: quét sau sơ chế sau khóa cấu hình, mặc định tắt
        [Theory]
        [InlineData(null, false)]
        [InlineData("false", false)]
        [InlineData("true", true)]
        public async Task Scan_after_prep_follows_config_key_default_off(string? value, bool expected)
        {
            using var f = New();
            f.Settings["BusinessRules:Prep:Mode"] = "FULL";
            if (value != null)
            {
                f.Settings["BusinessRules:Prep:ScanAfterPrep"] = value;
            }
            using var c = f.CreateAuthorizedClient();
            (await c.GetResultAsync($"/api/WarehouseToday/GetIntake?date={Day:yyyy-MM-dd}")).Ok().GetProperty("scanAfterPrep").GetBoolean().Should().Be(expected);
            (await c.GetResultAsync($"/api/PrepOrder/GetBoard?date={Day:yyyy-MM-dd}")).Ok().GetProperty("scanAfterPrep").GetBoolean().Should().Be(expected);
        }

        // ------------------------------------------------------------------ 2.1 / AC 9: quyền ở máy chủ
        // ------------------------------------------------------------------ 2.1 b: yêu cầu bếp xin thêm có ngày + ca của mẻ
        [Fact]
        public async Task Kitchen_extra_request_carries_batch_date_and_shift()
        {
            using var f = New();
            var x = await SeedAsync(f, "KF9", TwoChickenDishes, [new("ga", "B", 60), new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(c);
            f.Clock.FixedNow = Day.AddHours(7);
            Guid batch = await f.QueryAsync(db => db.ProductionBatch.AsNoTracking().Where(b => b.DishId == x.Dish["gakho"]).Select(b => b.Id).FirstAsync());
            (await c.PostJsonAsync("/api/ProductionBatch/RequestExtra", new { id = batch, reason = "rơi vỡ", listLine = new[] { new { ingredientId = x.Ing["ga"], quantity = 1m } } })).Ok();
            var req = (await KitchenOutAsync(c, x)).GetProperty("listExtraRequest").EnumerateArray().Single();
            req.GetProperty("batchDate").GetDateTime().Date.Should().Be(Day);
            req.GetProperty("shiftCode").GetString().Should().Be(x.Shift);
            req.GetProperty("shiftName").GetString().Should().NotBeNullOrEmpty();
        }

        [Fact]
        public async Task View_only_user_cannot_scan_or_cancel_a_shift_issue()
        {
            using var f = New();
            var x = await SeedAsync(f, "KF8", TwoChickenDishes, [new("ga", "B", 40), new("gao", "A", 30)]);
            using var admin = f.CreateAuthorizedClient();
            await LockAsync(admin);
            f.Clock.FixedNow = Day.AddHours(7);
            string tag = TagOf(await KitchenOutAsync(admin, x));
            Guid coo = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/scm-issue");
                if (menu == null)
                {
                    menu = new ObjectMenu { Id = Guid.NewGuid(), Name = "Xuất kho", MetaLink = "#/scm-issue", IsActive = true, LevelShow = 2 };
                    db.ObjectMenu.Add(menu);
                }
                db.User.Add(new User { Id = coo, UserName = "coo-kf8", IsActive = true, IsAdmin = false });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "COO KF8" });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = coo, UserGroupId = group });
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true });
            });
            using var c = f.CreateAuthorizedClient(coo);
            (await c.PostAsync("/api/MaterialIssue/ScanShiftLot", LegacyHttp.Form(("Tag", tag), ("Code", x.Lot["ga@B"])))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await c.PostAsync("/api/MaterialIssue/CancelShift", LegacyHttp.Form(("Tag", tag), ("Reason", "Thử quyền")))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }
}

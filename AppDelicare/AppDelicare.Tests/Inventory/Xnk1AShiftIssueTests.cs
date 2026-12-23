using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// XNK-1.1 (làn A – D-218 c, d, f, k): phiếu xuất theo ca tự cập nhật. Test tái hiện viết TRƯỚC khi sửa (kết quả trên code cũ ghi ở docs/claude/xnk-1/lane-a.md):
    /// ① ra lệnh 20:00 khi chưa có gà, sáng nhập kho gà → phiếu ca có gà · ② nguyên liệu nằm ở hai kho · ③ thiếu một món không làm mất cả phiếu ·
    /// ④ phiếu xuất thêm bị tách (hàng tươi chưa quét) giữ loại, số mẻ, lý do, người xin.
    /// Kịch bản: đơn 100 suất ca Trưa ngày D (StandardOutputQty 100 → định lượng = số cần cho 100 suất), chốt 20:05 hôm trước → kế hoạch tự phát hành.
    /// </summary>
    public class Xnk1AShiftIssueTests
    {
        private static readonly DateTime Day = new(2035, 3, 14);

        private sealed record Item(string Key, decimal Per100, string Storage = "DRY");
        private sealed record Stock(string Item, string Wh, decimal Qty, int ExpiryDays = 30);

        private sealed class Ctx
        {
            public Dictionary<string, Guid> Ing { get; } = [];
            public Dictionary<string, Guid> Wh { get; } = [];
            public Dictionary<string, Guid> Shift { get; } = [];
            public Guid Kg { get; set; }
            public Guid Order { get; set; }
            public Dictionary<string, Guid> OrderLine { get; } = [];
        }

        private static InMemoryApiFactory New(DateTime? now = null)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = now ?? Day.AddDays(-1).AddHours(20).AddMinutes(5);
            f.Settings["BusinessRules:ProductionRequireSampleBeforeRelease"] = "false";
            return f;
        }

        private static int MenuDay(DateTime d) => d.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;

        /// <summary>Món "Cơm gà" + đơn Đã xác nhận; mỗi ca một dòng đơn <paramref name="portions"/> suất; tồn theo <paramref name="stock"/>.</summary>
        private static async Task<Ctx> SeedAsync(InMemoryApiFactory f, string code, Item[] items, Stock[] stock, decimal portions = 100, params (string Code, int Hour)[] shifts)
        {
            var x = new Ctx { Kg = Guid.NewGuid(), Order = Guid.NewGuid() };
            if (shifts.Length == 0)
            {
                shifts = [("TRUA", 10)];
            }
            Guid dish = Guid.NewGuid(), menu = Guid.NewGuid(), customer = Guid.NewGuid();
            foreach (var i in items)
            {
                x.Ing[i.Key] = Guid.NewGuid();
            }
            foreach (var w in new[] { "A", "B" })
            {
                x.Wh[w] = Guid.NewGuid();
            }
            await f.SeedAsync(async db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = x.Kg, Code = "KG-" + code, Name = "kg", DecimalPrecision = 3 });
                db.Warehouse.Add(new Warehouse { Id = x.Wh["A"], Code = "KHO-A-" + code, Name = "Kho khô " + code, WarehouseType = "DRY", Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = x.Wh["B"], Code = "KHO-B-" + code, Name = "Kho mát " + code, WarehouseType = "CHILLED", Status = "Active" });
                foreach (var i in items)
                {
                    db.Ingredient.Add(new Ingredient { Id = x.Ing[i.Key], Code = i.Key.ToUpperInvariant() + "-" + code, Name = i.Key + " " + code, BaseUnitId = x.Kg, ProcessState = "RAW",
                        StorageType = i.Storage, Status = "Active", StandardWastePercent = 0 });
                }
                db.Dish.Add(new Dish { Id = dish, Code = "COMGA-" + code, Name = "Cơm gà " + code, Status = "Active" });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "TD-" + code, Name = "TĐ " + code, VersionNo = 1, Status = "Published" });
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = "TRUA", DayOfWeek = MenuDay(Day), SequenceNo = 1, SortOrder = 1 });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish, VersionNo = 1, Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = Day.AddDays(-30),
                    LockedAt = Day.AddDays(-30), SnapshotJson = JsonSerializer.Serialize(items.Select((i, n) => new { IngredientId = x.Ing[i.Key], Quantity = i.Per100, UnitId = x.Kg, WastePercent = 0m, SequenceNo = n + 1 })) });
                db.Customer.Add(new Customer { Id = customer, Code = "K" + code, Name = "Khách " + code, DisplayName = "Khách " + code, CIF = "K" + code, CustomerType = "FACTORY", Status = "Active" });
                db.Order.Add(new Order { Id = x.Order, OrderNumber = "DH-" + code, CustomerId = customer, OrderDate = Day.AddDays(-3), MealDate = Day, DeliveryDate = Day, Status = "Confirmed", TotalQuantity = portions * shifts.Length });
                foreach (var (sc, hour) in shifts)
                {
                    Guid sid = Guid.NewGuid(), lid = Guid.NewGuid();
                    x.Shift[sc] = sid;
                    x.OrderLine[sc] = lid;
                    db.Shift.Add(new Shift { Id = sid, Code = sc + code, Name = "Ca " + sc + " " + code, StartTime = new TimeSpan(hour, 0, 0), Status = "Active" });
                    db.OrderLine.Add(new OrderLine { Id = lid, OrderId = x.Order, MenuId = menu, MealType = "TRUA", ShiftId = sid, Quantity = portions, LineAmount = 0 });
                }
                var ledger = new InventoryLedgerService(db);
                int n = 0;
                foreach (var s in stock)
                {
                    Guid lot = Guid.NewGuid();
                    string lotNo = $"L{++n}-{code}";
                    db.MaterialLot.Add(new MaterialLot { Id = lot, IngredientId = x.Ing[s.Item], LotNumber = lotNo, LotNo = lotNo, ExpiryDate = Day.AddDays(s.ExpiryDays), ReceivedDate = Day.AddDays(-2),
                        QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 1000 });
                    await ledger.PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-" + lotNo, WarehouseId = x.Wh[s.Wh], IngredientId = x.Ing[s.Item], MaterialLotId = lot,
                        UnitId = x.Kg, QuantityIn = s.Qty, UnitCost = 1000 });
                }
            });
            return x;
        }

        /// <summary>Nhập kho thêm 1 lô (như làn C ghi sổ nhận hàng / nhập kho sau sơ chế).</summary>
        private static Task ReceiveAsync(InMemoryApiFactory f, Ctx x, string item, string wh, decimal qty, string lotNo)
            => f.SeedAsync(async db =>
            {
                Guid lot = Guid.NewGuid();
                db.MaterialLot.Add(new MaterialLot { Id = lot, IngredientId = x.Ing[item], LotNumber = lotNo, LotNo = lotNo, ExpiryDate = Day.AddDays(3), ReceivedDate = Day,
                    QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 2000 });
                await new InventoryLedgerService(db).PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-" + lotNo, WarehouseId = x.Wh[wh], IngredientId = x.Ing[item],
                    MaterialLotId = lot, UnitId = x.Kg, QuantityIn = qty, UnitCost = 2000 });
            });

        /// <summary>Làn C gọi sau khi giao dịch nhận / nhập kho đã commit.</summary>
        private static async Task<ShiftIssueSyncResult> ArriveAsync(InMemoryApiFactory f, Ctx x, params string[] items)
        {
            using var scope = f.Services.CreateScope();
            var sp = scope.ServiceProvider;
            using (sp.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
            {
                return await sp.GetRequiredService<IShiftIssueSyncService>().OnStockArrivedAsync([.. items.Select(i => x.Ing[i])], StockArrivalSource.GoodsReceipt, null, "NH-XA-01");
            }
        }

        private static async Task LockAsync(InMemoryApiFactory f, HttpClient c)
        {
            var auto = (await c.PostFormAsync("/api/Order/LockByMealDate", ("MealDate", Day))).Ok().GetProperty("autoPlan");
            auto.GetProperty("status").GetString().Should().Be("RELEASED", string.Join("; ", auto.GetProperty("listReason").EnumerateArray().Select(r => r.GetString())));
        }

        private sealed record Line(Guid IssueId, string? IssueNo, string Status, Guid WarehouseId, Guid IngredientId, decimal Quantity, string? Note, string? ShiftCode);

        private static Task<List<Line>> ShiftLinesAsync(InMemoryApiFactory f)
            => f.QueryAsync(db => (from i in db.MaterialIssue.AsNoTracking()
                                   join l in db.MaterialIssueLine.AsNoTracking() on i.Id equals l.MaterialIssueId
                                   where !i.IsDeleted && !l.IsDeleted && i.IssueKind == MaterialIssueKind.Shift && i.Status != MaterialIssueStatus.Cancelled
                                   select new Line(i.Id, i.IssueNumber, i.Status, i.WarehouseId, l.IngredientId, l.Quantity, l.Note, i.ShiftCode)).ToListAsync());

        private static Task<decimal> ReservedAsync(InMemoryApiFactory f, Guid ingredient)
            => f.QueryAsync(db => ReservationRules.Open(db).AsNoTracking().Where(r => r.IngredientId == ingredient).SumAsync(r => r.ReservedQuantity));

        // ------------------------------------------------------------------ ①
        [Fact]
        public async Task Chicken_received_in_the_morning_is_added_to_the_shift_issue_once()
        {
            using var f = New();
            var x = await SeedAsync(f, "XA1", [new("gao", 10), new("ga", 15, "CHILLED")], [new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(f, c);
            var before = await ShiftLinesAsync(f);
            before.Where(l => l.IngredientId == x.Ing["gao"]).Sum(l => l.Quantity).Should().Be(10m);
            before.Should().NotContain(l => l.IngredientId == x.Ing["ga"], "20:05 chưa có gà");

            f.Clock.FixedNow = Day.AddHours(6);
            await ReceiveAsync(f, x, "ga", "B", 20, "GA-XA1");
            var r = await ArriveAsync(f, x, "ga");
            r.AddedLineCount.Should().BeGreaterThan(0);
            var after = await ShiftLinesAsync(f);
            var ga = after.Where(l => l.IngredientId == x.Ing["ga"]).ToList();
            ga.Sum(l => l.Quantity).Should().Be(15m, "phần thiếu của ca tự thêm vào phiếu");
            ga.Should().OnlyContain(l => l.Status == MaterialIssueStatus.Draft && l.WarehouseId == x.Wh["B"]);
            ga.Should().OnlyContain(l => l.Note != null && l.Note.Contains("Phiếu tự thêm") && l.Note.Contains("NH-XA-01"));
            (await ReservedAsync(f, x.Ing["ga"])).Should().Be(15m);

            // Gọi lại (làn C gọi lại / màn chạy bù) – không cộng trùng.
            (await ArriveAsync(f, x, "ga")).AddedLineCount.Should().Be(0);
            (await ShiftLinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"]).Sum(l => l.Quantity).Should().Be(15m);
            (await ReservedAsync(f, x.Ing["ga"])).Should().Be(15m);
        }

        /// <summary>XNK-1.8: tầm ngày tự thêm vào phiếu ca đọc từ <c>BusinessRules:Issue:ShiftTopUpDaysAhead</c> (mặc định 1 = hôm nay + mai, như XNK-1.1).
        /// Gà về sớm 3 ngày: mặc định không thêm (cả hàng vào tồn lẫn chạy bù màn Xuất cho bếp); đặt 5 → thêm đúng phần thiếu, gọi lại không cộng trùng.</summary>
        [Theory]
        [InlineData(null, 0)]
        [InlineData("5", 15)]
        public async Task Top_up_window_days_ahead_comes_from_config(string? daysAhead, int expected)
        {
            using var f = New();
            if (daysAhead != null)
            {
                f.Settings["BusinessRules:Issue:ShiftTopUpDaysAhead"] = daysAhead;
            }
            var x = await SeedAsync(f, "XA8" + (daysAhead ?? "D"), [new("gao", 10), new("ga", 15, "CHILLED")], [new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(f, c);

            f.Clock.FixedNow = Day.AddDays(-3).AddHours(6);
            await ReceiveAsync(f, x, "ga", "B", 20, "GA-XA8" + (daysAhead ?? "D"));
            (await ArriveAsync(f, x, "ga")).AddedLineCount.Should().Be(expected == 0 ? 0 : 1);
            var sync = (await c.PostFormAsync("/api/MaterialIssue/SyncShiftIssues", ("Date", Day))).Ok();
            sync.GetProperty("addedLineCount").GetInt32().Should().Be(0, "hàng vào tồn đã thêm (hoặc ngoài tầm ngày) – chạy bù không cộng trùng");
            (await ShiftLinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"]).Sum(l => l.Quantity).Should().Be(expected);
        }

        // ------------------------------------------------------------------ ②
        [Fact]
        public async Task Ingredients_in_two_warehouses_get_one_shift_issue_per_warehouse()
        {
            using var f = New();
            var x = await SeedAsync(f, "XA2", [new("gao", 10), new("dau", 2), new("muoi", 3)],
                [new("gao", "A", 30), new("dau", "B", 5), new("muoi", "A", 2), new("muoi", "B", 2, 60)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(f, c);
            var lines = await ShiftLinesAsync(f);
            lines.Where(l => l.IngredientId == x.Ing["gao"] && l.WarehouseId == x.Wh["A"]).Sum(l => l.Quantity).Should().Be(10m);
            lines.Where(l => l.IngredientId == x.Ing["dau"] && l.WarehouseId == x.Wh["B"]).Sum(l => l.Quantity).Should().Be(2m);
            lines.Where(l => l.IngredientId == x.Ing["muoi"]).Sum(l => l.Quantity).Should().Be(3m, "muối 2 kg kho khô + 1 kg kho mát");
            lines.Select(l => l.WarehouseId).Distinct().Should().HaveCount(2);
            lines.GroupBy(l => l.WarehouseId).Should().OnlyContain(g => g.Select(l => l.IssueId).Distinct().Count() == 1, "mỗi kho một phiếu cho ca (một lệnh)");
        }

        // ------------------------------------------------------------------ ③
        [Fact]
        public async Task Missing_one_item_does_not_drop_the_whole_shift_issue()
        {
            using var f = New();
            var x = await SeedAsync(f, "XA3", [new("gao", 10), new("ga", 15, "CHILLED"), new("muoi", 3)], [new("gao", "A", 30), new("muoi", "B", 1)]);
            using var c = f.CreateAuthorizedClient();
            var auto = (await c.PostFormAsync("/api/Order/LockByMealDate", ("MealDate", Day))).Ok().GetProperty("autoPlan");
            var warnings = auto.GetProperty("listWarning").EnumerateArray().Select(w => w.GetString()!).ToList();
            warnings.Should().NotContain(w => w.Contains("Không lập được phiếu xuất"), "thiếu một món chỉ báo món đó");
            warnings.Should().Contain(w => w.Contains("ga XA3")).And.Contain(w => w.Contains("muoi XA3"));
            var lines = await ShiftLinesAsync(f);
            lines.Where(l => l.IngredientId == x.Ing["gao"]).Sum(l => l.Quantity).Should().Be(10m);
            lines.Where(l => l.IngredientId == x.Ing["muoi"]).Sum(l => l.Quantity).Should().Be(1m);
        }

        // ------------------------------------------------------------------ ④ (D-218 k)
        [Fact]
        public async Task Extra_issue_split_for_unscanned_fresh_keeps_kind_batch_reason_and_requester()
        {
            using var f = New(Day.AddHours(9));
            Guid kitchenUser = Guid.NewGuid(), order = Guid.NewGuid(), batch = Guid.NewGuid(), issue = Guid.NewGuid(), dish = Guid.NewGuid();
            var x = await SeedAsync(f, "XA4", [new("gao", 10), new("thit", 5, "CHILLED")], [new("gao", "A", 30), new("thit", "A", 30, 3)]);
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = kitchenUser, UserName = "bep.xa4", IsActive = true });
                db.Dish.Add(new Dish { Id = dish, Code = "M-XA4", Name = "Món XA4", Status = "Active" });
                db.ProductionOrder.Add(new ProductionOrder { Id = order, ProductionOrderNumber = "LSX-XA4", DishId = dish, RecipeId = Guid.NewGuid(), PlannedQty = 100, PlannedStartDate = Day, Status = "InProgress" });
                db.ProductionBatch.Add(new ProductionBatch { Id = batch, BatchNumber = "ME-XA4-1", ProductionOrderId = order, DishId = dish, Status = ProductionBatchStatus.Cooking, StartDate = Day.AddHours(8), PlannedQuantity = 100 });
                db.MaterialIssue.Add(new MaterialIssue { Id = issue, IssueNumber = "PX-XA4", IssueNo = "PX-XA4", WarehouseId = x.Wh["A"], ProductionOrderId = order, IssueDate = Day.AddHours(8.5),
                    Status = MaterialIssueStatus.Draft, IssueKind = MaterialIssueKind.Extra, Note = "Mẻ ME-XA4-1 – lệnh SX LSX-XA4 – Bếp xin xuất thêm – Lý do: Thịt rơi vãi", CreatedBy = kitchenUser });
                var lots = await db.MaterialLot.Where(l => l.IngredientId == x.Ing["gao"] || l.IngredientId == x.Ing["thit"]).ToListAsync();
                foreach (var l in lots)
                {
                    db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issue, IngredientId = l.IngredientId, MaterialLotId = l.Id, LotId = l.Id, Quantity = 2, UnitId = x.Kg, UomId = x.Kg });
                }
            });
            // SeedAsync ghi người tạo = SYSTEM → đặt lại người xin là NV bếp.
            await f.SeedAsync(async db => { (await db.MaterialIssue.SingleAsync(i => i.Id == issue)).CreatedBy = kitchenUser; });
            using var c = f.CreateAuthorizedClient();
            var posted = (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", issue))).Ok();
            posted.GetProperty("materialIssue").GetProperty("status").GetString().Should().Be(MaterialIssueStatus.Issued, "phần gạo (khô) ghi sổ");
            var split = await f.QueryAsync(db => db.MaterialIssue.AsNoTracking().SingleAsync(i => i.Id != issue && i.ProductionOrderId == order));
            split.Status.Should().Be(MaterialIssueStatus.Draft);
            split.IssueKind.Should().Be(MaterialIssueKind.Extra);
            MaterialIssueService.BatchOf(split).Should().Be("ME-XA4-1", "phần tách vẫn thuộc mẻ");
            split.Note.Should().Contain("Lý do: Thịt rơi vãi");
            split.CreatedBy.Should().Be(kitchenUser, "người xin giữ nguyên");
            MaterialIssueService.IsKitchenRequest(split).Should().BeTrue();
        }
        // ------------------------------------------------------------------ hai lượt cùng lúc (D-218 c)
        /// <summary>Hai ca cùng cần gà (ca Sáng 6h, ca Trưa 10h – 15 kg mỗi ca), sáng nhập 20 kg; hai lượt cùng lúc (làn C gọi + màn chạy bù) không giữ quá tồn,
        /// ca nấu sớm hơn được trước (Sáng 15, Trưa 5).</summary>
        [Fact]
        public async Task Two_concurrent_runs_never_reserve_more_than_stock_and_earlier_shift_first()
        {
            using var f = New();
            var x = await SeedAsync(f, "XA5", [new("gao", 10), new("ga", 15, "CHILLED")], [new("gao", "A", 30)], 100, ("SANG", 6), ("TRUA", 10));
            using var c = f.CreateAuthorizedClient();
            await LockAsync(f, c);
            f.Clock.FixedNow = Day.AddHours(5);
            await ReceiveAsync(f, x, "ga", "B", 20, "GA-XA5");
            async Task<ShiftIssueSyncResult> SyncAsync()
            {
                using var scope = f.Services.CreateScope();
                var sp = scope.ServiceProvider;
                using (sp.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
                {
                    return await sp.GetRequiredService<IShiftIssueSyncService>().SyncOpenShiftsAsync(Day);
                }
            }
            await Task.WhenAll(ArriveAsync(f, x, "ga"), SyncAsync(), ArriveAsync(f, x, "ga"));
            (await ReservedAsync(f, x.Ing["ga"])).Should().Be(20m, "không giữ quá tồn 20 kg");
            var ga = (await ShiftLinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"]).ToList();
            ga.Sum(l => l.Quantity).Should().Be(20m);
            ga.Where(l => l.ShiftCode == "SANGXA5").Sum(l => l.Quantity).Should().Be(15m, "ca nấu sớm hơn được trước");
            ga.Where(l => l.ShiftCode == "TRUAXA5").Sum(l => l.Quantity).Should().Be(5m);
        }

        // ------------------------------------------------------------------ phiếu Nháp đã sửa tay (D-218 c)
        [Fact]
        public async Task Hand_edited_draft_only_gets_the_new_shortfall()
        {
            using var f = New();
            var x = await SeedAsync(f, "XA6", [new("gao", 10), new("ga", 15, "CHILLED")], [new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(f, c);
            f.Clock.FixedNow = Day.AddHours(6);
            await ReceiveAsync(f, x, "ga", "B", 10, "GA-XA6-1");
            await ArriveAsync(f, x, "ga");
            (await ShiftLinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"]).Sum(l => l.Quantity).Should().Be(10m);
            // Kho sửa tay dòng gà 10 → 9 (như MaterialIssue/Update).
            await f.SeedAsync(async db =>
            {
                var line = await db.MaterialIssueLine.SingleAsync(l => l.IngredientId == x.Ing["ga"] && !l.IsDeleted);
                line.Quantity = 9;
            });
            await ReceiveAsync(f, x, "ga", "B", 10, "GA-XA6-2");
            var r = await ArriveAsync(f, x, "ga");
            r.AddedLineCount.Should().BeGreaterThan(0);
            (await ShiftLinesAsync(f)).Where(l => l.IngredientId == x.Ing["ga"]).Sum(l => l.Quantity).Should().Be(14m, "chỉ cộng phần thiếu mới (5 kg), không ghi đè số kho đã sửa");
        }

        // ------------------------------------------------------------------ phiếu ca đã ghi sổ → phiếu Nháp mới (D-218 c)
        [Fact]
        public async Task Posted_shift_issue_gets_a_new_draft_for_the_late_goods()
        {
            using var f = New();
            var x = await SeedAsync(f, "XA7", [new("gao", 10), new("dau", 4)], [new("gao", "A", 30), new("dau", "B", 1)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(f, c);
            var first = (await ShiftLinesAsync(f)).Where(l => l.WarehouseId == x.Wh["B"]).ToList();
            first.Sum(l => l.Quantity).Should().Be(1m);
            f.Clock.FixedNow = Day.AddHours(6);
            (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", first[0].IssueId))).Ok();
            await ReceiveAsync(f, x, "dau", "B", 5, "DAU-XA7");
            var r = await ArriveAsync(f, x, "dau");
            r.NewDraftCount.Should().Be(1);
            var dau = (await ShiftLinesAsync(f)).Where(l => l.IngredientId == x.Ing["dau"]).ToList();
            dau.Where(l => l.Status == MaterialIssueStatus.Issued).Sum(l => l.Quantity).Should().Be(1m);
            var late = dau.Where(l => l.Status == MaterialIssueStatus.Draft).ToList();
            late.Sum(l => l.Quantity).Should().Be(3m, "cần 4, đã xuất 1");
            late.Should().OnlyContain(l => l.IssueId != first[0].IssueId && l.ShiftCode == first[0].ShiftCode);
        }

        // ------------------------------------------------------------------ giảm suất sau chốt (D-218 f)
        [Fact]
        public async Task Portion_decrease_after_lock_offers_take_new_or_keep_old()
        {
            using var f = New();
            var x = await SeedAsync(f, "XA8", [new("gao", 10), new("dau", 2)], [new("gao", "A", 30), new("dau", "A", 5)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(f, c);
            f.Clock.FixedNow = Day.AddDays(-1).AddHours(21);
            async Task ChangeAsync(decimal quantity)
            {
                (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Order/RequestChange",
                    new { id = x.Order, reasonCode = "KHACH_BAO_MUON", listLine = new[] { new { id = x.OrderLine["TRUA"], quantity } } }))).Ok();
                Guid req = await f.QueryAsync(db => db.ApprovalRequest.AsNoTracking().Where(a => a.BusinessId == x.Order && a.RequestStatus == "Pending").Select(a => a.Id).SingleAsync());
                (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", req), ("Approve", true), ("Note", "đồng ý"))).Ok();
            }
            await ChangeAsync(60m);
            (await f.QueryAsync(db => db.AuditChange.AsNoTracking().CountAsync(a => a.Action == ShiftIssueSyncService.DecreaseAction))).Should().Be(1);
            Guid plan = await f.QueryAsync(db => db.ProductionPlan.AsNoTracking().Where(p => p.ProductionDate == Day).Select(p => p.Id).SingleAsync());
            var order = await f.QueryAsync(db => db.ProductionOrder.AsNoTracking().SingleAsync(o => o.ProductionPlanId == plan));
            using (var scope = f.Services.CreateScope())
            {
                var needs = await scope.ServiceProvider.GetRequiredService<IShiftIssueSyncService>().GetOrderNeedsAsync([order.Id]);
                needs.Single(n => n.IngredientId == x.Ing["gao"]).NeedQuantity.Should().Be(6m, "bếp cần 60 suất");
                needs.Single(n => n.IngredientId == x.Ing["gao"]).DraftQuantity.Should().Be(10m, "phiếu đang 10");
            }
            // Lấy số mới → phiếu Nháp + giữ chỗ về số bếp cần.
            (await c.PostFormAsync("/api/MaterialIssue/ResolveShiftDecrease", ("ProductionPlanId", plan), ("ShiftCode", "TRUAXA8"), ("Keep", false))).Ok();
            var lines = await ShiftLinesAsync(f);
            lines.Where(l => l.IngredientId == x.Ing["gao"]).Sum(l => l.Quantity).Should().Be(6m);
            lines.Where(l => l.IngredientId == x.Ing["dau"]).Sum(l => l.Quantity).Should().Be(1.2m);
            (await ReservedAsync(f, x.Ing["gao"])).Should().Be(6m);
            // Giảm tiếp → Giữ số cũ: phiếu không đổi, ghi chú có "Giữ số cũ khi giảm suất".
            await ChangeAsync(50m);
            (await c.PostFormAsync("/api/MaterialIssue/ResolveShiftDecrease", ("ProductionPlanId", plan), ("ShiftCode", "TRUAXA8"), ("Keep", true))).Ok();
            (await ShiftLinesAsync(f)).Where(l => l.IngredientId == x.Ing["gao"]).Sum(l => l.Quantity).Should().Be(6m);
            var note = await f.QueryAsync(db => db.MaterialIssue.AsNoTracking().Where(i => i.ProductionOrderId == order.Id && i.Status == MaterialIssueStatus.Draft).Select(i => i.Note).FirstAsync());
            ShiftIssueSyncService.KeptAt(note).Should().NotBeNull();
            // Hết phần dư → báo không có gì.
            (await c.PostFormAsync("/api/MaterialIssue/ResolveShiftDecrease", ("ProductionPlanId", plan), ("ShiftCode", "TRUAXA8"), ("Keep", false))).Ok();
            (await c.PostFormAsync("/api/MaterialIssue/ResolveShiftDecrease", ("ProductionPlanId", plan), ("ShiftCode", "TRUAXA8"), ("Keep", false))).Fail("không có phiếu xuất Nháp");
        }
        // ------------------------------------------------------------------ XNK-1.2: Xuất cho bếp theo nguyên liệu cả ca (D-218 d, e)
        [Fact]
        public async Task Kitchen_out_lists_whole_shift_by_ingredient_with_need_short_source_and_store_blocks()
        {
            using var f = New();
            var x = await SeedAsync(f, "XA9", [new("gao", 10), new("dau", 2), new("ga", 15, "CHILLED")], [new("gao", "A", 30), new("dau", "B", 5)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(f, c);
            f.Clock.FixedNow = Day.AddHours(6);
            async Task<JsonElement> OutAsync() => (await c.GetResultAsync($"/api/WarehouseToday/GetKitchenOut?date={Day:yyyy-MM-dd}")).Ok();
            JsonElement Item(JsonElement m, string key) => m.GetProperty("listItem").EnumerateArray().Single(i => i.GetProperty("ingredientId").GetGuid() == x.Ing[key]);

            var m1 = await OutAsync();
            Item(m1, "gao").GetProperty("needQuantity").GetDecimal().Should().Be(10m, "cần cả ca = công thức × suất");
            Item(m1, "gao").GetProperty("draftQuantity").GetDecimal().Should().Be(10m);
            Item(m1, "gao").GetProperty("warehouseId").GetGuid().Should().Be(x.Wh["A"]);
            Item(m1, "dau").GetProperty("warehouseId").GetGuid().Should().Be(x.Wh["B"]);
            var ga = Item(m1, "ga");
            ga.GetProperty("needQuantity").GetDecimal().Should().Be(15m, "gà chưa có phiếu vẫn hiện số cần");
            ga.GetProperty("shortQuantity").GetDecimal().Should().Be(15m);
            ga.GetProperty("warehouseId").ValueKind.Should().Be(JsonValueKind.Null);
            ga.GetProperty("listWhere").EnumerateArray().Select(w => w.GetProperty("text").GetString()).Should().Contain(t => t!.Contains("Chưa có nguồn"));
            m1.GetProperty("listStore").GetArrayLength().Should().Be(2, "mỗi kho một khối");

            // Hàng về → màn chạy bù khi mở → gà vào phiếu, có dòng "Phiếu tự thêm".
            await ReceiveAsync(f, x, "ga", "B", 20, "GA-XA9");
            var sync = (await c.PostFormAsync("/api/MaterialIssue/SyncShiftIssues", ("Date", Day))).Ok();
            sync.GetProperty("addedLineCount").GetInt32().Should().BeGreaterThan(0);
            var m2 = await OutAsync();
            Item(m2, "ga").GetProperty("draftQuantity").GetDecimal().Should().Be(15m);
            Item(m2, "ga").GetProperty("shortQuantity").GetDecimal().Should().Be(0m);
            m2.GetProperty("listAutoAdded").GetArrayLength().Should().BeGreaterThan(0);

            // Ghi sổ theo kho: chỉ kho khô.
            string tag = m2.GetProperty("listStore").EnumerateArray().Single(s => s.GetProperty("warehouseId").GetGuid() == x.Wh["A"]).GetProperty("tag").GetString()!;
            (await c.PostFormAsync("/api/MaterialIssue/PostShiftByWarehouse", ("Tag", tag), ("WarehouseId", x.Wh["A"]))).Ok();
            var lines = await ShiftLinesAsync(f);
            lines.Where(l => l.WarehouseId == x.Wh["A"]).Should().OnlyContain(l => l.Status == MaterialIssueStatus.Issued);
            lines.Where(l => l.WarehouseId == x.Wh["B"]).Should().OnlyContain(l => l.Status == MaterialIssueStatus.Draft);
            var m3 = await OutAsync();
            Item(m3, "gao").GetProperty("issuedQuantity").GetDecimal().Should().Be(10m);
            Item(m3, "gao").GetProperty("draftQuantity").GetDecimal().Should().Be(0m);
        }

        [Fact]
        public async Task Kitchen_out_shows_decrease_banner_until_resolved()
        {
            using var f = New();
            var x = await SeedAsync(f, "XB1", [new("gao", 10)], [new("gao", "A", 30)]);
            using var c = f.CreateAuthorizedClient();
            await LockAsync(f, c);
            f.Clock.FixedNow = Day.AddDays(-1).AddHours(21);
            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Order/RequestChange",
                new { id = x.Order, reasonCode = "KHACH_BAO_MUON", listLine = new[] { new { id = x.OrderLine["TRUA"], quantity = 80m } } }))).Ok();
            Guid req = await f.QueryAsync(db => db.ApprovalRequest.AsNoTracking().Where(a => a.BusinessId == x.Order && a.RequestStatus == "Pending").Select(a => a.Id).SingleAsync());
            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", req), ("Approve", true), ("Note", "đồng ý"))).Ok();
            var m = (await c.GetResultAsync($"/api/WarehouseToday/GetKitchenOut?date={Day:yyyy-MM-dd}")).Ok();
            var d = m.GetProperty("listDecrease").EnumerateArray().Single();
            d.GetProperty("needQuantity").GetDecimal().Should().Be(8m);
            d.GetProperty("onIssueQuantity").GetDecimal().Should().Be(10m);
            m.GetProperty("decreasedPortions").GetDecimal().Should().Be(20m);
            Guid plan = m.GetProperty("productionPlanId").GetGuid();
            string shift = m.GetProperty("shiftCode").GetString()!;
            (await c.PostFormAsync("/api/MaterialIssue/ResolveShiftDecrease", ("ProductionPlanId", plan), ("ShiftCode", shift), ("Keep", true))).Ok();
            (await c.GetResultAsync($"/api/WarehouseToday/GetKitchenOut?date={Day:yyyy-MM-dd}")).Ok().GetProperty("listDecrease").GetArrayLength().Should().Be(0, "đã chọn Giữ số cũ");
        }
    }
}

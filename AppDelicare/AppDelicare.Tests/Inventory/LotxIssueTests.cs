using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// LOTX-1 (D-197): xuất theo lô thực lấy – quét = ghi nhận lô thực tế; lệch FEFO chỉ hỏi lý do khi vượt ngưỡng (khô &gt; 30 ngày, tươi ≥ 1 ngày);
    /// lấy từ 2 lô → tách dòng theo số cân; hàng tươi chưa quét không ghi sổ; hàng khô không quét → trừ tự động FEFO; tem bao dở + gợi ý lấy bao dở trước;
    /// lô tạm giữ / hết hạn chặn cứng. Hôm nay (đồng hồ test) = 08/12/2026.
    /// </summary>
    public class LotxIssueTests : IClassFixture<InMemoryApiFactory>
    {
        private static readonly DateTime Today = new(2026, 12, 8);
        private readonly InMemoryApiFactory _factory;

        public LotxIssueTests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = Today.AddHours(9);
        }

        private sealed record Lot(string Name, int ExpiryInDays, decimal Quantity, string Status = "Available");

        private sealed record Scenario(Guid Warehouse, Guid Ingredient, Dictionary<string, Guid> Lots);

        private async Task<Scenario> SeedAsync(string code, string name, string storageType, string? processState, params Lot[] lots)
        {
            Guid warehouse = Guid.NewGuid(), unit = Guid.NewGuid(), ingredient = Guid.NewGuid(), location = Guid.NewGuid();
            var ids = lots.ToDictionary(l => l.Name, _ => Guid.NewGuid());
            await _factory.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = warehouse, Code = code, Name = "Kho " + code, Status = "Active" });
                db.StorageLocation.Add(new StorageLocation { Id = location, WarehouseId = warehouse, Code = "K-" + code, Name = "Kệ " + code, Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = unit, Code = "KG-" + code, Name = "kg" });
                db.Ingredient.Add(new Ingredient
                {
                    Id = ingredient, Code = "NL-" + code, Name = name, BaseUnitId = unit, IsExpiryManaged = true, StorageType = storageType, ProcessState = processState,
                });
                var ledger = new InventoryLedgerService(db);
                foreach (var l in lots)
                {
                    db.MaterialLot.Add(new MaterialLot
                    {
                        Id = ids[l.Name], IngredientId = ingredient, LotNumber = l.Name, LotNo = l.Name, ExpiryDate = Today.AddDays(l.ExpiryInDays),
                        ReceivedDate = Today.AddDays(-1), QcStatus = "DAT", QualityStatus = "DAT", Status = l.Status, UnitCost = 1000,
                    });
                    await ledger.PostAsync(new InventoryPostRequest
                    {
                        TransactionType = "RECEIPT", TransactionNumber = "NK-" + l.Name, WarehouseId = warehouse, StorageLocationId = location, IngredientId = ingredient,
                        MaterialLotId = ids[l.Name], UnitId = unit, QuantityIn = l.Quantity, UnitCost = 1000,
                    });
                }
            });
            return new Scenario(warehouse, ingredient, ids);
        }

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private static Task<LegacyResult> Scan(HttpClient c, Guid issueId, string code, decimal? quantity = null, string? reason = null)
            => c.PostFormAsync("/api/MaterialIssue/ScanLot", ("Id", issueId), ("Code", code), ("Quantity", quantity), ("Reason", reason));

        private static Guid IssueId(JsonElement detail) => detail.GetProperty("materialIssue").GetProperty("id").GetGuid();

        private static List<JsonElement> Lines(JsonElement detail) => [.. detail.GetProperty("listLine").EnumerateArray()];

        private static (string?, decimal, bool) Row(JsonElement l) => (l.GetProperty("lotNumber").GetString(), l.GetProperty("quantity").GetDecimal(), l.GetProperty("lotConfirmed").GetBoolean());

        private static async Task<Guid> CreateIssue(HttpClient c, Scenario s, decimal quantity)
            => IssueId((await PostJson(c, "/api/MaterialIssue/Create", new { warehouseId = s.Warehouse, listLine = new[] { new { ingredientId = s.Ingredient, quantity } } })).Ok());

        [Fact]
        public void Rules_threshold_fresh_and_pack_tag()
        {
            LotPackRules.IsFresh("DRY", "RAW").Should().BeFalse();
            LotPackRules.IsFresh("DRY", "PREPPED").Should().BeTrue("sơ chế = tươi");
            LotPackRules.IsFresh("chilled", null).Should().BeTrue();
            LotPackRules.IsFresh("FROZEN", "RAW").Should().BeTrue();
            LotPackRules.NeedReason(30, fresh: false, 30, 1).Should().BeFalse("khô: lệch ≤ 30 ngày không hỏi");
            LotPackRules.NeedReason(31, fresh: false, 30, 1).Should().BeTrue();
            LotPackRules.NeedReason(0, fresh: true, 30, 1).Should().BeFalse("cùng hạn");
            LotPackRules.NeedReason(1, fresh: true, 30, 1).Should().BeTrue("tươi: lệch ≥ 1 ngày hỏi lý do");
            LotPackRules.PackSize(LotPackRules.WithPackSize("Nhận đủ", 25m)).Should().Be(25m);
            LotPackRules.CleanNote(LotPackRules.WithPackSize("Nhận đủ", 25m)).Should().Be("Nhận đủ");
            LotPackRules.HasOpenPack(90m, 25m).Should().BeTrue();
            LotPackRules.HasOpenPack(75m, 25m).Should().BeFalse("3 bao nguyên");
            LotPackRules.LeavesOpenPack(100m, 25m, 25m).Should().BeFalse();
            LotPackRules.LeavesOpenPack(100m, 10m, 25m).Should().BeTrue();
        }

        [Fact]
        public async Task Dry_rice_takes_other_lot_without_reason_splits_by_weight_auto_deducts_unscanned_and_traces_lot()
        {
            var s = await SeedAsync("GAO", "Gạo GAO", "DRY", "RAW", new Lot("G-A", 40, 50), new Lot("G-B", 55, 100), new Lot("G-C", 100, 50));
            using var c = _factory.CreateAuthorizedClient();

            // 70 kg từ 2 lô: FEFO gợi ý A 50 + B 20; quét đủ 2 lô rồi ghi sổ.
            Guid x1 = await CreateIssue(c, s, 70);
            (await Scan(c, x1, "G-A")).Ok().GetProperty("status").GetString().Should().Be("OK");
            var both = (await Scan(c, x1, "G-B")).Ok();
            Lines(both.GetProperty("detail")).Select(Row).Should().BeEquivalentTo([("G-A", 50m, true), ("G-B", 20m, true)]);
            var posted1 = (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", x1))).Ok();
            posted1.GetProperty("listWarning").EnumerateArray().Should().BeEmpty();

            // Lô C hạn muộn hơn lô gợi ý B 45 ngày (> 30) → hỏi lý do (lô trong ngưỡng: xem test bao dở – không hỏi).
            Guid x2 = await CreateIssue(c, s, 30);
            Lines((await c.GetResultAsync($"/api/MaterialIssue/GetDetail?id={x2}")).Ok()).Select(Row).Should().BeEquivalentTo([("G-B", 30m, false)]);
            var far = (await Scan(c, x2, "G-C", 10)).Ok();
            far.GetProperty("status").GetString().Should().Be("NEED_REASON", "gạo lệch 45 ngày > ngưỡng 30");
            far.GetProperty("message").GetString().Should().Contain("45 ngày");
            // Có lý do → tách dòng theo số cân: C 10 (đã quét) + B 20 (chưa quét).
            var split = (await Scan(c, x2, "G-C", 10, "NOT_FOUND")).Ok();
            split.GetProperty("status").GetString().Should().Be("OK");
            split.GetProperty("message").GetString().Should().Contain("tách dòng");
            Lines(split.GetProperty("detail")).Select(Row).Should().BeEquivalentTo([("G-B", 20m, false), ("G-C", 10m, true)]);

            // Ghi sổ khi còn dòng khô chưa quét → không chặn, trừ tự động theo FEFO, sổ kho ghi rõ.
            var posted2 = (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", x2))).Ok();
            posted2.GetProperty("listWarning").EnumerateArray().Single().GetString().Should().Contain("1 dòng hàng khô không quét tem – trừ tự động");
            Lines(posted2).Single(l => l.GetProperty("lotNumber").GetString() == "G-B").GetProperty("lotAuto").GetBoolean().Should().BeTrue();
            Guid lotB = s.Lots["G-B"];
            (await _factory.QueryAsync(db => db.InventoryTransaction.AsNoTracking().Where(t => t.ReferenceId == x2 && t.MaterialLotId == lotB).Select(t => t.Note).SingleAsync()))
                .Should().Contain("trừ tự động");

            // Truy xuất: lô thực lấy (C) ra phiếu xuất x2.
            string x2No = posted2.GetProperty("materialIssue").GetProperty("issueNumber").GetString()!;
            var trace = (await c.GetResultAsync($"/api/MaterialLot/Trace?id={s.Lots["G-C"]}")).Ok();
            trace.GetProperty("listIssue").GetRawText().Should().Contain(x2No);
        }

        [Fact]
        public async Task Fresh_prepped_vegetable_asks_reason_from_one_day_must_scan_before_post_and_hold_lot_is_blocked()
        {
            var s = await SeedAsync("RAU", "Rau cải sơ chế", "CHILLED", "PREPPED", new Lot("R-A", 2, 10), new Lot("R-B", 3, 10), new Lot("R-H", 1, 10, "OnHold"));
            using var c = _factory.CreateAuthorizedClient();
            Guid id = await CreateIssue(c, s, 5);
            Lines((await c.GetResultAsync($"/api/MaterialIssue/GetDetail?id={id}")).Ok()).Select(Row).Should().BeEquivalentTo([("R-A", 5m, false)], "lô tạm giữ không được gợi ý");

            (await Scan(c, id, "R-H")).Fail("tạm giữ");
            (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", id))).Fail("chưa quét tem lô");

            var need = (await Scan(c, id, "R-B")).Ok();
            need.GetProperty("status").GetString().Should().Be("NEED_REASON", "rau sơ chế lệch 1 ngày ≥ ngưỡng 1");
            need.GetProperty("earlierLotNumber").GetString().Should().Be("R-A");
            need.GetProperty("message").GetString().Should().Contain("1 ngày");
            (await Scan(c, id, "R-B", reason: "BROKEN")).Ok().GetProperty("status").GetString().Should().Be("OK");
            var posted = (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", id))).Ok();
            posted.GetProperty("materialIssue").GetProperty("status").GetString().Should().Be("Issued");
            Lines(posted).Single().GetProperty("lotDeviation").GetString().Should().NotBeNullOrEmpty();
        }

        [Fact]
        public async Task Post_shift_posts_dry_and_mixed_issues_and_reports_unscanned_fresh_lines()
        {
            var dry = await SeedAsync("CA-K", "Gạo CA", "DRY", "RAW", new Lot("CA-K1", 60, 50));
            var fresh = await SeedAsync("CA-T", "Thịt heo CA", "CHILLED", "RAW", new Lot("CA-T1", 3, 50));
            Guid plan = Guid.NewGuid(), onlyFresh = Guid.NewGuid(), mixed = Guid.NewGuid(), riceLot = Guid.NewGuid();
            await _factory.SeedAsync(async db =>
            {
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, PlanNo = "KH-LOTX", PlanNumber = "KH-LOTX", ProductionDate = Today, PlanDate = Today, Status = "Released" });
                // Phiếu 1: chỉ thịt (tươi) chưa quét; phiếu 2: gạo + thịt chưa quét – cùng kho thịt (nhập thêm 1 lô gạo vào kho này).
                db.MaterialIssue.Add(new MaterialIssue { Id = onlyFresh, IssueNumber = "PX-LOTX-1", IssueNo = "PX-LOTX-1", WarehouseId = fresh.Warehouse, IssueDate = Today, Status = "Draft", IssueKind = "SHIFT", ShiftCode = "CA1", ProductionPlanId = plan });
                db.MaterialIssue.Add(new MaterialIssue { Id = mixed, IssueNumber = "PX-LOTX-2", IssueNo = "PX-LOTX-2", WarehouseId = fresh.Warehouse, IssueDate = Today, Status = "Draft", IssueKind = "SHIFT", ShiftCode = "CA1", ProductionPlanId = plan });
                Guid kgT = (await db.Ingredient.FindAsync(fresh.Ingredient))!.BaseUnitId!.Value, kgK = (await db.Ingredient.FindAsync(dry.Ingredient))!.BaseUnitId!.Value;
                db.MaterialLot.Add(new MaterialLot { Id = riceLot, IngredientId = dry.Ingredient, LotNumber = "CA-K2", LotNo = "CA-K2", ExpiryDate = Today.AddDays(60), ReceivedDate = Today.AddDays(-1), QcStatus = "DAT", QualityStatus = "DAT", Status = "Available" });
                await new InventoryLedgerService(db).PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-CA-K2", WarehouseId = fresh.Warehouse, IngredientId = dry.Ingredient, MaterialLotId = riceLot, UnitId = kgK, QuantityIn = 50 });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = onlyFresh, IngredientId = fresh.Ingredient, MaterialLotId = fresh.Lots["CA-T1"], LotId = fresh.Lots["CA-T1"], Quantity = 5, UnitId = kgT, UomId = kgT });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = mixed, IngredientId = dry.Ingredient, MaterialLotId = riceLot, LotId = riceLot, Quantity = 10, UnitId = kgK, UomId = kgK });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = mixed, IngredientId = fresh.Ingredient, MaterialLotId = fresh.Lots["CA-T1"], LotId = fresh.Lots["CA-T1"], Quantity = 3, UnitId = kgT, UomId = kgT });
            });
            using var c = _factory.CreateAuthorizedClient();
            var r = await c.PostFormAsync("/api/MaterialIssue/PostShift", ("Tag", ProductionPlanService.ShiftIssueTag("KH-LOTX", "CA1")));
            r.Ok().GetInt32().Should().Be(1, "chỉ phiếu lẫn được ghi sổ (phần gạo)");
            r.Message.Should().Contain("chờ quét tem").And.Contain("PX-LOTX-1").And.Contain("Thịt heo CA");
            var issues = await _factory.QueryAsync(db => db.MaterialIssue.AsNoTracking().Where(i => i.ProductionPlanId == plan).ToListAsync());
            issues.Single(i => i.Id == onlyFresh).Status.Should().Be("Draft");
            issues.Single(i => i.Id == mixed).Status.Should().Be("Issued");
            var split = issues.Single(i => i.Id != onlyFresh && i.Id != mixed);
            (split.Status, split.IssueKind, split.ShiftCode).Should().Be(("Draft", "SHIFT", "CA1"), "dòng thịt tách sang phiếu Nháp mới cùng ca – vẫn nằm trong nhóm Ghi sổ cả ca");
        }

        [Fact]
        public async Task Pack_size_is_recorded_on_print_open_pack_label_and_suggestion_takes_open_pack_first()
        {
            var s = await SeedAsync("BAO", "Gạo BAO", "DRY", "RAW", new Lot("P-A", 60, 100), new Lot("P-B", 50, 50));
            using var c = _factory.CreateAuthorizedClient();
            Guid lotA = s.Lots["P-A"];

            // In tem 4 kiện cho lô 100 kg → ghi cỡ kiện 25 kg; tem in "~25 kg / kiện (lúc nhập)".
            var pdf = await c.PostAsJsonAsync("/api/MaterialLot/PrintLabels", new { listItem = new object[] { new { materialLotId = lotA, copies = 4 } } });
            pdf.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
            (await _factory.QueryAsync(db => db.MaterialLot.AsNoTracking().Where(l => l.Id == lotA).Select(l => l.Note).SingleAsync())).Should().Contain("[KIEN:25]");
            var labels = (await PostJson(c, "/api/MaterialLot/GetLabels", new { listItem = new object[] { new { materialLotId = lotA, copies = 4 } } })).Ok().EnumerateArray().ToList();
            labels.Should().HaveCount(4);
            labels[0].GetProperty("quantityText").GetString().Should().Be("~25 kg / kiện (lúc nhập)");

            // Xuất 10 kg từ lô A (quét lô A trên dòng gợi ý B – gạo lệch 10 ngày, không hỏi) → sau ghi sổ lô A còn bao dở.
            Guid id = await CreateIssue(c, s, 10);
            var scanned = (await Scan(c, id, "P-A")).Ok();
            scanned.GetProperty("status").GetString().Should().Be("OK");
            Lines(scanned.GetProperty("detail")).Single().GetProperty("openPackAfter").GetBoolean().Should().BeTrue("100 − 10 = 90 kg không chia hết 25");
            var posted = (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", id))).Ok();
            Lines(posted).Single().GetProperty("openPackAfter").GetBoolean().Should().BeTrue();

            // Tem bao dở: 1 tem, không ghi kg, "BAO DỞ – mở ngày 08/12".
            var open = (await PostJson(c, "/api/MaterialLot/GetLabels", new { listItem = new object[] { new { materialLotId = lotA, copies = 3, openPack = true } } })).Ok().EnumerateArray().ToList();
            open.Should().ContainSingle();
            open[0].GetProperty("openPackText").GetString().Should().Be("BAO DỞ – mở ngày 08/12");
            open[0].GetProperty("quantityText").ValueKind.Should().Be(JsonValueKind.Null);
            open[0].GetProperty("lotNumber").GetString().Should().Be("P-A", "cùng mã lô / QR, không sinh lô mới");
            // LOTX-1b: Tải PDF tem bao dở (cùng PrintLabels) – PDF, không đổi cỡ kiện đã ghi.
            var openPdf = await c.PostAsJsonAsync("/api/MaterialLot/PrintLabels", new { listItem = new object[] { new { materialLotId = lotA, copies = 1, openPack = true } } });
            openPdf.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
            (await openPdf.Content.ReadAsByteArrayAsync()).Take(4).Should().Equal("%PDF"u8.ToArray());
            (await _factory.QueryAsync(db => db.MaterialLot.AsNoTracking().Where(l => l.Id == lotA).Select(l => l.Note).SingleAsync())).Should().Contain("[KIEN:25]");

            // Lần xuất sau: gợi ý lấy bao dở (lô A) trước dù lô B hạn sớm hơn.
            var suggest = (await c.GetResultAsync($"/api/MaterialIssue/SuggestLots?WarehouseId={s.Warehouse}&IngredientId={s.Ingredient}&Quantity=5")).Ok();
            var pick = suggest.GetProperty("listPick").EnumerateArray().First();
            (pick.GetProperty("lotNumber").GetString(), pick.GetProperty("openPack").GetBoolean()).Should().Be(("P-A", true));
        }

        [Fact]
        public async Task Open_pack_is_not_preferred_when_its_expiry_is_later_than_tolerance()
        {
            var s = await SeedAsync("BAOX", "Đường BAOX", "DRY", "RAW", new Lot("Q-A", 90, 100), new Lot("Q-B", 30, 50));
            using var c = _factory.CreateAuthorizedClient();
            (await c.PostAsJsonAsync("/api/MaterialLot/PrintLabels", new { listItem = new object[] { new { materialLotId = s.Lots["Q-A"], copies = 4 } } })).EnsureSuccessStatusCode();
            Guid id = await CreateIssue(c, s, 10);
            (await Scan(c, id, "Q-A")).Ok().GetProperty("status").GetString().Should().Be("NEED_REASON", "lệch 60 ngày > 30");
            (await Scan(c, id, "Q-A", reason: "NOT_FOUND")).Ok();
            (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", id))).Ok();
            var suggest = (await c.GetResultAsync($"/api/MaterialIssue/SuggestLots?WarehouseId={s.Warehouse}&IngredientId={s.Ingredient}&Quantity=5")).Ok();
            var pick = suggest.GetProperty("listPick").EnumerateArray().First();
            (pick.GetProperty("lotNumber").GetString(), pick.GetProperty("openPack").GetBoolean()).Should().Be(("Q-B", false), "bao dở Q-A hạn muộn hơn 60 ngày – vẫn theo hạn dùng");
        }

        [Fact]
        public async Task Open_pack_preference_reads_issue_tolerance_from_configuration()
        {
            // LOTX-1b: ngưỡng ưu tiên bao dở đọc BusinessRules:Issue (không cố định 30 / 1).
            var s = await SeedAsync("BAOC", "Đường BAOC", "DRY", "RAW", new Lot("R-A", 90, 90), new Lot("R-B", 30, 50));
            Guid lotA = s.Lots["R-A"];
            await _factory.SeedAsync(async db =>
            {
                var lot = await db.MaterialLot.SingleAsync(l => l.Id == lotA);
                lot.Note = "[KIEN:25]"; // 90 kg không chia hết 25 → có bao dở
            });
            InventoryLotBalanceModel First(List<InventoryLotBalanceModel> rows) => rows.Where(r => r.PickRank != null).OrderBy(r => r.PickRank).First();

            // Mặc định (khô 30 ngày): bao dở R-A muộn 60 ngày → không ưu tiên.
            var byDefault = await _factory.QueryAsync(db => InventoryLotRules.LoadAsync(db, Today, 7, s.Warehouse, s.Ingredient));
            (First(byDefault).LotNumber, byDefault.Single(r => r.MaterialLotId == lotA).OpenPack).Should().Be(("R-B", false));

            // Cấu hình khô 90 ngày: lệch 60 ngày trong ngưỡng → bao dở R-A lấy trước.
            var wide = await _factory.QueryAsync(db => InventoryLotRules.LoadAsync(db, Today, 7, s.Warehouse, s.Ingredient,
                issueRules: new AppDelicare.Model.Option.IssueRulesOptions { FefoToleranceDaysDry = 90 }));
            (First(wide).LotNumber, First(wide).OpenPack).Should().Be(("R-A", true));

            // Cấu hình khô 10 ngày: vẫn không ưu tiên (60 > 10).
            var narrow = await _factory.QueryAsync(db => InventoryLotRules.LoadAsync(db, Today, 7, s.Warehouse, s.Ingredient,
                issueRules: new AppDelicare.Model.Option.IssueRulesOptions { FefoToleranceDaysDry = 10 }));
            First(narrow).LotNumber.Should().Be("R-B");
        }
    }
}

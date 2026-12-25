using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace AppDelicare.Tests.MasterImport
{
    /// <summary>NAP-1.5: ghi tồn đầu kỳ (lô + sổ kho), khay hộp ở bếp và ở khách, chặn nạp lại, hàng thô cần sơ chế khi FULL có đường đi tới nhập kho.</summary>
    [Collection(ApiCollection.Name)]
    public class MasterImportOpeningTests(ApiFactory sql)
    {
        private static readonly DateTime Now = new(2026, 12, 27, 15, 0, 0);

        private static MasterImportRow R(int row, params (string, object?)[] v) => new() { Row = row, Values = v.ToDictionary(x => x.Item1, x => x.Item2, StringComparer.OrdinalIgnoreCase) };
        private static MasterImportRow Stock(int row, string wh, string ing, string form, decimal qty, decimal cost, string? sup = null, DateTime? received = null, DateTime? expiry = null)
            => R(row, ("Mã kho", wh), ("Mã nguyên liệu", ing), ("Dạng hàng", form), ("Số lượng", qty), ("Giá vốn / ĐVT kho (đ)", cost), ("Mã NCC", sup), ("Ngày nhập", received), ("Hạn dùng", expiry));
        private static MasterImportRow Tray(int row, string type, string? customer, decimal qty) => R(row, ("Loại khay / hộp", type), ("Mã khách đang giữ", customer), ("Số lượng", qty));

        private sealed record Ids(Guid Wh, Guid Kg, Guid Sup, Guid Raw, Guid Prepped, Guid Dry, Guid Cus);

        private static Ids Seed(DatabaseContext db, string p)
        {
            var x = new Ids(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            db.Warehouse.Add(new Warehouse { Id = x.Wh, Code = p + "K", Name = "Kho " + p, WarehouseType = "COLD", Status = "Active" });
            db.UnitMeasure.Add(new UnitMeasure { Id = x.Kg, Code = p + "KG", Name = "kg", UomType = "BASE", Status = "Active" });
            db.Supplier.Add(new Supplier { Id = x.Sup, Code = p + "NCC", Name = "NCC " + p, Status = "Active" });
            db.Ingredient.AddRange(
                new Ingredient { Id = x.Raw, Code = p + "GA", Name = "Gà " + p, BaseUnitId = x.Kg, StorageType = "CHILLED", Status = "Active", ProcessState = "RAW", RequiresPrep = true, StandardWastePercent = 20 },
                new Ingredient { Id = x.Prepped, Code = p + "GA-SC", Name = "Gà (sơ chế) " + p, BaseUnitId = x.Kg, StorageType = "CHILLED", Status = "Active", ProcessState = "PREPPED", SourceIngredientId = x.Raw, ShelfLifeDays = 2 },
                new Ingredient { Id = x.Dry, Code = p + "GAO", Name = "Gạo " + p, BaseUnitId = x.Kg, StorageType = "DRY", Status = "Active", ProcessState = "RAW" });
            db.Customer.Add(new Customer { Id = x.Cus, Code = p + "KH", CIF = p + "KH", Name = "Khách " + p, DisplayName = "Khách", CustomerType = "BUSINESS", Status = "Active" });
            return x;
        }

        private static async Task<string?> WriteAsync(IServiceProvider sp, Guid batch, DateTime now, MasterImportTableRows rows, Guid user)
        {
            var uow = sp.GetRequiredService<IUnitOfWork>();
            var writer = sp.GetServices<IMasterImportWriter>().Single(w => w.Table == rows.Table);
            return await writer.WriteAsync(new MasterImportContext { BatchId = batch, Wave = 4, Db = uow.DbContext, UnitOfWork = uow, GoLiveDate = now.Date.AddDays(1), Now = now, UploadedBy = user, ApprovedBy = user }, rows);
        }

        private static async Task<string?> WriteAsync(InMemoryApiFactory f, Guid batch, MasterImportTableRows rows)
        {
            using var scope = f.Services.CreateScope();
            using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(InMemoryApiFactory.UserId)))
                return await WriteAsync(scope.ServiceProvider, batch, Now, rows, InMemoryApiFactory.UserId);
        }

        private static InMemoryApiFactory Factory(string mode = "FULL", string? since = null)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            f.Settings["BusinessRules:Prep:Mode"] = mode;
            f.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "0";
            if (since != null) f.Settings["BusinessRules:Prep:FullSince"] = since;
            return f;
        }

        [Fact]
        public async Task Each_row_becomes_one_lot_and_one_ledger_line_and_reload_is_blocked()
        {
            using var f = Factory();
            using var c = f.CreateAuthorizedClient();
            Ids x = null!;
            await f.SeedAsync(db => { x = Seed(db, "A"); return Task.CompletedTask; });
            Guid batch = Guid.NewGuid();
            var rows = new MasterImportTableRows("22", "Tồn kho đầu kỳ", [
                Stock(6, "AK", "agao", "RAW", 100, 15000, "ANCC", Now.Date.AddDays(-10), Now.Date.AddDays(60)),
                Stock(7, "AK", "AGAO", "RAW", 50, 14000), Stock(8, "AK", "AGA", "PREPPED", 25, 90000, null, null, Now.Date.AddDays(2))]);
            (await WriteAsync(f, batch, rows)).Should().BeNull();

            var lots = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().OrderBy(l => l.UnitCost).ToListAsync());
            lots.Select(l => l.UnitCost).Should().Equal(14000, 15000, 90000);
            lots.Should().OnlyContain(l => System.Text.RegularExpressions.Regex.IsMatch(l.LotNumber!, @"^LO-\d{6}-TDK-\d{2,}$") && l.Status == "Available" && l.QcStatus == "DAT" && l.LotNo == l.LotNumber);
            lots.Select(l => l.LotNumber).Should().OnlyHaveUniqueItems();
            lots[1].SupplierId.Should().Be(x.Sup);
            lots[1].ExpiryDate.Should().Be(Now.Date.AddDays(60));
            lots[1].ReceivedDate.Should().Be(Now.Date.AddDays(-10));
            lots[2].IngredientId.Should().Be(x.Prepped, "hàng đã sơ chế ghi vào mã sơ chế");
            var led = await f.QueryAsync(db => db.InventoryTransaction.AsNoTracking().ToListAsync());
            led.Should().HaveCount(3).And.OnlyContain(t => t.TransactionType == "RECEIPT" && t.ReferenceType == "OpeningStock" && t.ReferenceId == batch && t.QuantityOut == 0);
            led.Select(t => t.TransactionNumber).Distinct().Should().ContainSingle();
            (await f.QueryAsync(db => db.InventoryBalance.SumAsync(b => b.OnHandQuantity))).Should().Be(175);
            // Gạo và hàng đã sơ chế xuất được ngay.
            (await f.QueryAsync(db => InventoryLotRules.LoadAsync(db, Now.Date, 7, x.Wh, prepFull: true))).Sum(r => r.AvailableQuantity).Should().Be(175);

            (await WriteAsync(f, Guid.NewGuid(), rows)).Should().Contain("đã nạp trước đó");
            (await f.QueryAsync(db => db.MaterialLot.CountAsync())).Should().Be(3, "nạp lại không cộng dồn");
        }

        [Fact]
        public async Task Bad_reference_returns_a_message_with_the_row_number()
        {
            using var f = Factory();
            using var c = f.CreateAuthorizedClient();
            await f.SeedAsync(db => { Seed(db, "B"); return Task.CompletedTask; });
            (await WriteAsync(f, Guid.NewGuid(), new("22", "", [Stock(9, "BK", "BGAO", "PREPPED", 1, 1)]))).Should().Contain("dòng 9").And.Contain("chưa có mã sơ chế");
            (await WriteAsync(f, Guid.NewGuid(), new("23", "", [Tray(12, "KHAY", "KHONGCO", 5)]))).Should().Contain("dòng 12").And.Contain("KHONGCO");
        }

        [Fact]
        public async Task Trays_at_kitchen_and_at_customer_keep_both_balances_right()
        {
            using var f = Factory();
            using var c = f.CreateAuthorizedClient();
            Ids x = null!;
            await f.SeedAsync(db => { x = Seed(db, "C"); return Task.CompletedTask; });
            Guid batch = Guid.NewGuid();
            var rows = new MasterImportTableRows("23", "Khay, hộp", [Tray(6, "KHAY", null, 5000), Tray(7, "KHAY", "CKH", 300), Tray(8, "HOP_GIU_NHIET", "CKH", 20)]);
            (await WriteAsync(f, batch, rows)).Should().BeNull();
            var ready = await f.QueryAsync(db => PackagingRules.KitchenBalanceByTypeAsync(db, "KHAY"));
            ready["KHAY"].Should().Be(5000);
            ready["HOP_GIU_NHIET"].Should().Be(0);
            (await f.QueryAsync(db => PackagingRules.OutstandingAsync(db, x.Cus, "KHAY"))).Should().Be(300);
            (await f.QueryAsync(db => PackagingRules.OutstandingAsync(db, x.Cus, "HOP_GIU_NHIET"))).Should().Be(20);
            using (var scope = f.Services.CreateScope())
            {
                var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var count = await scope.ServiceProvider.GetRequiredService<IMasterImportReconcileService>().CountAsync(new MasterImportContext
                { BatchId = batch, Wave = 4, Db = uow.DbContext, UnitOfWork = uow, GoLiveDate = Now, Now = Now, UploadedBy = InMemoryApiFactory.UserId }, [rows]);
                count.Single().DbRows.Should().Be(3, "dòng cân sổ bếp không tính là dòng của tệp");
            }
            (await WriteAsync(f, Guid.NewGuid(), rows)).Should().Contain("đã nạp trước đó");
        }

        [Fact]
        public async Task Raw_opening_stock_in_full_mode_can_be_given_to_prep_undone_weighed_and_posted()
        {
            using var f = Factory();
            using var c = f.CreateAuthorizedClient();
            Ids x = null!;
            await f.SeedAsync(db => { x = Seed(db, "D"); return Task.CompletedTask; });
            (await WriteAsync(f, Guid.NewGuid(), new("22", "", [Stock(6, "DK", "DGA", "RAW", 100, 70000, null, null, Now.Date.AddDays(3)), Stock(7, "DK", "DGA", "RAW", 40, 70000, null, null, Now.Date.AddDays(-1))]))).Should().BeNull();

            async Task<List<JsonElement>> Board() => [.. (await c.GetResultAsync("/api/WarehouseToday/GetIntake")).Ok().GetProperty("listRow").EnumerateArray()];
            static string Stage(JsonElement r) => r.GetProperty("stage").GetString()!;
            var board = await Board();
            board.Should().HaveCount(2).And.OnlyContain(r => r.GetProperty("stage").GetString() == "WAIT_GIVE" && r.GetProperty("isOpening").GetBoolean() && r.GetProperty("supplierName").GetString() == "Tồn đầu kỳ");
            var good = board.Single(r => r.GetProperty("blockReason").ValueKind == JsonValueKind.Null);
            var expired = board.Single(r => r.GetProperty("blockReason").ValueKind != JsonValueKind.Null);
            Guid lot = good.GetProperty("lotId").GetGuid();
            (await c.PostJsonAsync("/api/PrepOrder/GiveLines", new { listMaterialLotId = new[] { expired.GetProperty("lotId").GetGuid() } })).Fail("hết hạn");

            (await c.PostJsonAsync("/api/PrepOrder/GiveLines", new { listMaterialLotId = new[] { lot } })).Ok();
            (await c.PostJsonAsync("/api/PrepOrder/GiveLines", new { listMaterialLotId = new[] { lot } })).Code.Should().Be(400, "đã giao hết thì không giao trùng");
            (await Board()).Count(r => Stage(r) == "IN_PREP").Should().Be(1);
            (await c.PostJsonAsync("/api/PrepOrder/UndoGive", new { listId = new[] { lot } })).Ok();
            (await Board()).Should().OnlyContain(r => r.GetProperty("stage").GetString() == "WAIT_GIVE", "hoàn tác thì quay lại chờ giao");

            (await c.PostJsonAsync("/api/PrepOrder/GiveLines", new { listMaterialLotId = new[] { lot } })).Ok();
            Guid order = await f.QueryAsync(db => db.PrepOrder.Where(p => p.Status == "Draft").Select(p => p.Id).SingleAsync());
            (await c.PostJsonAsync("/api/PrepOrder/SetOutput", new { id = order, outputQuantity = 80m })).Ok();
            (await Board()).Count(r => Stage(r) == "WAIT_POST").Should().Be(1);
            (await c.PostJsonAsync("/api/PrepOrder/PostMany", new { listId = new[] { order } })).Ok().GetProperty("posted").GetInt32().Should().Be(1);
            var done = (await Board()).Single(r => Stage(r) == "POSTED");
            done.GetProperty("prepOrderId").GetGuid().Should().Be(order);
            var stock = await f.QueryAsync(db => InventoryLotRules.LoadAsync(db, Now.Date, 7, x.Wh, x.Prepped, prepFull: true));
            stock.Sum(r => r.AvailableQuantity).Should().Be(80, "sau sơ chế xuất được cho bếp");
            (await f.QueryAsync(db => db.MaterialLot.Where(m => m.IngredientId == x.Prepped).Select(m => m.UnitCost).SingleAsync())).Should().Be(87500, "giữ tổng tiền 7 triệu");
        }

        [Fact]
        public async Task Raw_opening_stock_is_issuable_directly_when_prep_is_off_or_received_before_full_since()
        {
            foreach (var (mode, since) in new[] { ("OFF", (string?)null), ("FULL", "2026-12-20") })
            {
                using var f = Factory(mode, since);
                using var c = f.CreateAuthorizedClient();
                Ids x = null!;
                await f.SeedAsync(db => { x = Seed(db, "E"); return Task.CompletedTask; });
                (await WriteAsync(f, Guid.NewGuid(), new("22", "", [Stock(6, "EK", "EGA", "RAW", 10, 1, null, new DateTime(2026, 12, 10), Now.Date.AddDays(9))]))).Should().BeNull();
                (await c.GetResultAsync("/api/WarehouseToday/GetIntake")).Ok().GetProperty("countWaitGive").GetInt32().Should().Be(0);
                (await f.QueryAsync(db => InventoryLotRules.LoadAsync(db, Now.Date, 7, x.Wh, x.Raw, prepFull: mode == "FULL", fullSince: since == null ? null : DateTime.Parse(since))))
                    .Sum(r => r.AvailableQuantity).Should().Be(10, mode);
            }
        }

        /// <summary>Chạy trên SQL Server thật (câu LINQ dịch được, cột đủ dài, NOT NULL) trong giao dịch ngoài rồi hoàn tác.</summary>
        [SkippableFact]
        public async Task Opening_write_count_reconcile_and_prep_run_on_sql_server()
        {
            Skip.If(sql.SkipReason != null, sql.SkipReason);
            using var scope = sql.Services.CreateScope();
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<DatabaseContext>();
            Skip.If(await db.InventoryTransaction.AnyAsync(t => t.ReferenceType == InventoryOpeningRules.ReferenceType), "DB đã nạp tồn đầu kỳ");
            var prepRules = sp.GetRequiredService<IOptions<BusinessRulesOptions>>().Value.Prep;
            var (mode, since) = (prepRules.Mode, prepRules.FullSince);
            Guid admin = await db.User.Where(u => u.UserName == "admin").Select(u => u.Id).SingleAsync();
            int before = await db.MaterialLot.CountAsync();
            DateTime now = sp.GetRequiredService<IClock>().Now;
            using (sp.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(admin)))
            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                try
                {
                    (prepRules.Mode, prepRules.FullSince) = ("FULL", null);
                    string p = "T15" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
                    var x = Seed(db, p);
                    await db.SaveChangesAsync(AppDelicare.Model.Helper.ConstantHelper.TypeSave.Insert);
                    Guid batch = Guid.NewGuid();
                    var stock = new MasterImportTableRows("22", "Tồn", [Stock(6, p + "K", p + "GA", "RAW", 100, 70000, p + "NCC", null, now.Date.AddDays(5)), Stock(7, p + "K", p + "GA", "PREPPED", 5, 90000)]);
                    var trays = new MasterImportTableRows("23", "Khay", [Tray(6, "KHAY", null, 50), Tray(7, "KHAY", p + "KH", 3)]);
                    (await WriteAsync(sp, batch, now, stock, admin)).Should().BeNull();
                    (await WriteAsync(sp, batch, now, trays, admin)).Should().BeNull();

                    var rec = sp.GetRequiredService<IMasterImportReconcileService>();
                    var all = Enumerable.Range(1, 21).Select(i => new MasterImportTableRows(i.ToString("00"), "", [])).Concat([stock, trays,
                        new("11", "", [R(6, ("Mã NCC", p.ToLowerInvariant() + "ncc"))]), new("12", "", [R(6, ("Mã nguyên liệu", p + "GA"))])]).ToList();
                    var uow = sp.GetRequiredService<IUnitOfWork>();
                    var counts = await rec.CountAsync(new MasterImportContext { BatchId = batch, Wave = 4, Db = db, UnitOfWork = uow, GoLiveDate = now.Date, Now = now, UploadedBy = admin }, all);
                    counts.Should().HaveCount(25).And.OnlyContain(m => m.Match);
                    counts.Sum(m => m.DbRows).Should().Be(6);

                    foreach (int wave in new[] { 1, 2, 3, 4 })
                        db.AuditChange.AddRange(MasterImportReconcileTests.Audit(batch, "Checked", new { wave, goLive = now.Date }, now, admin), MasterImportReconcileTests.Audit(batch, "Loaded", new { wave }, now.AddSeconds(1), admin));
                    await db.SaveChangesAsync();
                    (await rec.SaveBookValue(new MasterImportBookValueRequest { Amount = 7_450_000m })).ResponseCode.Should().Be(200);
                    var model = await rec.GetReconcile();
                    model.Data!.ListRow.Should().HaveCount(8);
                    model.Data.ListRow.Single(r => r.Code == "OPENING_VALUE").Result.Should().Be("PASS");
                    (await rec.GetHistory()).ListData.Should().Contain(h => h.BatchId == batch && h.Status == "LOADED");

                    var today = sp.GetRequiredService<IWarehouseTodayService>();
                    var row = (await today.GetIntake(null, x.Wh)).Data!.ListRow.Single(r => r.IsOpening);
                    row.Stage.Should().Be("WAIT_GIVE");
                    var prep = sp.GetRequiredService<IPrepOrderService>();
                    var give = await prep.GiveLines(new PrepGiveLinesRequest { ListMaterialLotId = [row.LotId!.Value] });
                    give.ResponseCode.Should().Be(200, give.ResponseMessage);
                    (await today.GetIntake(null, x.Wh)).Data!.ListRow.Single(r => r.IsOpening).Stage.Should().Be("IN_PREP");
                    (await prep.UndoGive(new UndoRequest { ListId = [row.LotId.Value] })).ResponseCode.Should().Be(200);
                }
                finally
                {
                    (prepRules.Mode, prepRules.FullSince) = (mode, since);
                    await tx.RollbackAsync();
                }
            }
            db.ChangeTracker.Clear();
            (await db.MaterialLot.CountAsync()).Should().Be(before, "hoàn tác không để lại dữ liệu");
        }
    }
}

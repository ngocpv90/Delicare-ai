using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// KHO-FIX-1 (lỗi KHO-01 trên product): job Lô hết hạn (00:15) hủy cả tồn của lô đang nằm trong phiếu sơ chế Nháp (FULL) → Kho bấm Nhập kho báo
    /// "Lô … chỉ còn 0 kg để sơ chế". Hàng đang sơ chế mà lô quá hạn → giữ tồn, chặn nhập kho, chờ QA kết luận (D-220).
    /// </summary>
    public class KhoFix1ExpiryPrepTests
    {
        private static readonly DateTime Today = new(2034, 11, 6);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        internal sealed record Ctx(InMemoryApiFactory F, Guid Wh, Guid Kg, Guid Chicken, Guid Prepped, Guid PoLine);

        internal static async Task<Ctx> ArrangeAsync(string prepMode = "FULL")
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(7);
            f.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            f.Settings["BusinessRules:Prep:Mode"] = prepMode;
            f.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "0";
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), sup = Guid.NewGuid(), chicken = Guid.NewGuid(), prepped = Guid.NewGuid(), po = Guid.NewGuid(), line = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = Guid.NewGuid(), ChannelCode = "WEB", ChannelName = "Thông báo web", ProviderCode = "WEB", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "KF1", Name = "Kho mát KF1", WarehouseType = "COLD", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-KF1", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "SKF1", Name = "NCC KF1", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = chicken, Code = "GAKF1", Name = "Gà KF1", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, LotControl = true, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "GAKF1-SC", Name = "Gà KF1 (sơ chế)", BaseUnitId = kg, StorageType = "DRY", ProcessState = "PREPPED", SourceIngredientId = chicken, Status = "Active", ShelfLifeDays = 1 });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-KF1", PONo = "PO-KF1", SupplierId = sup, OrderDate = Today.AddDays(-2), ExpectedDeliveryDate = Today.AddHours(9), Status = "Approved" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = line, PurchaseOrderId = po, IngredientId = chicken, Quantity = 300m, UnitId = kg, UomId = kg, UnitPrice = 70_000m, LineAmount = 21_000_000m, Amount = 21_000_000m });
                return Task.CompletedTask;
            });
            return new Ctx(f, wh, kg, chicken, prepped, line);
        }

        /// <summary>Nhận hàng (mặc định tự giao sơ chế); hạn lô thô = <paramref name="expiry"/>. Trả lô vừa nhận.</summary>
        internal static async Task<Guid> ReceiveAsync(Ctx x, HttpClient c, decimal qty, DateTime expiry, bool? sendToPrep = null)
        {
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh,
                listLine = new object[] { new { ingredientId = x.Chicken, listPurchaseOrderLineId = new[] { x.PoLine }, receivedQuantity = qty, sendToPrep } },
            })).Ok();
            Guid lotId = await x.F.QueryAsync(db => db.MaterialLot.AsNoTracking().Where(l => l.IngredientId == x.Chicken).OrderByDescending(l => l.CreatedDate).Select(l => l.Id).FirstAsync());
            await x.F.SeedAsync(async db => (await db.MaterialLot.SingleAsync(l => l.Id == lotId)).ExpiryDate = expiry);
            return lotId;
        }

        internal static Task<decimal> OnHandAsync(Ctx x, Guid lotId) =>
            x.F.QueryAsync(db => db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.MaterialLotId == lotId).SumAsync(b => b.OnHandQuantity));

        internal static Task<int> WasteCountAsync(Ctx x, Guid lotId) =>
            x.F.QueryAsync(db => db.InventoryTransaction.AsNoTracking().CountAsync(t => t.MaterialLotId == lotId && t.TransactionType == "WASTE"));

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Expiry_job_keeps_stock_and_status_of_lot_in_draft_prep_and_says_why(bool weighed)
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            Guid lot = await ReceiveAsync(x, c, 100m, Today.AddDays(1));
            var order = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync());
            if (weighed)
            {
                (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = order.Id, outputQuantity = 60m })).Ok();
            }
            string? statusBefore = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().Where(l => l.Id == lot).Select(l => l.Status).SingleAsync());

            f.Clock.FixedNow = Today.AddDays(3).AddMinutes(15);
            var preview = (await c.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", true))).Ok();
            var item = preview.GetProperty("listLot").EnumerateArray().Single(l => l.GetProperty("materialLotId").GetGuid() == lot);
            item.GetProperty("skippedReason").GetString().Should().Contain("sơ chế", "Xem trước cũng nêu lý do bỏ qua");

            for (int run = 0; run < 2; run++)
            {
                var res = (await c.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();
                res.GetProperty("listLot").EnumerateArray().Single(l => l.GetProperty("materialLotId").GetGuid() == lot)
                    .GetProperty("skippedReason").GetString().Should().Contain("sơ chế");
            }

            (await OnHandAsync(x, lot)).Should().Be(100m, "hàng đang sơ chế không bị job hủy tồn");
            (await WasteCountAsync(x, lot)).Should().Be(0);
            (await f.QueryAsync(db => db.MaterialLot.AsNoTracking().Where(l => l.Id == lot).Select(l => l.Status).SingleAsync())).Should().Be(statusBefore, "trạng thái lô không đổi");
        }

        [Fact]
        public async Task Expired_lot_not_in_prep_is_still_wasted_and_on_hold_lot_still_skipped()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            Guid free = await ReceiveAsync(x, c, 50m, Today.AddDays(1), sendToPrep: false);
            Guid held = await ReceiveAsync(x, c, 30m, Today.AddDays(1), sendToPrep: false);
            await f.SeedAsync(async db => (await db.MaterialLot.SingleAsync(l => l.Id == held)).Status = MaterialLotStatus.OnHold);

            f.Clock.FixedNow = Today.AddDays(3).AddMinutes(15);
            var res = (await c.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();

            (await OnHandAsync(x, free)).Should().Be(0m, "lô quá hạn không nằm trong sơ chế vẫn bị hủy như cũ");
            (await WasteCountAsync(x, free)).Should().Be(1);
            (await OnHandAsync(x, held)).Should().Be(30m, "lô tạm giữ vẫn bỏ qua");
            res.GetProperty("listLot").EnumerateArray().Single(l => l.GetProperty("materialLotId").GetGuid() == held)
                .GetProperty("skippedReason").GetString().Should().Be(ConstantHelper.Message.LotExpiryOnHoldSkipped);
        }

        internal static Task SeedPrepAsync(Ctx x, Guid lot, decimal qty, string number = "SC-KF1-P") => x.F.SeedAsync(db =>
        {
            Guid order = Guid.NewGuid();
            db.PrepOrder.Add(new PrepOrder { Id = order, PrepOrderNumber = number, IngredientId = x.Chicken, PreppedIngredientId = x.Prepped, WarehouseId = x.Wh, Status = PrepOrderStatus.Draft, Mode = "FULL", InputQuantity = qty, PrepDate = Today });
            db.PrepOrderLine.Add(new PrepOrderLine { Id = Guid.NewGuid(), PrepOrderId = order, LotId = lot, InputQuantity = qty });
            return Task.CompletedTask;
        });

        [Fact]
        public async Task Disposal_never_takes_the_in_prep_part_even_when_given_to_prep_after_approval()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            f.Settings["BusinessRules:ApprovalBlockSelfApproval"] = "false";
            using var c = f.CreateAuthorizedClient();
            Guid lot = await ReceiveAsync(x, c, 100m, Today.AddDays(5), sendToPrep: false);
            object Body(decimal q) => new { warehouseId = x.Wh, ingredientId = x.Chicken, materialLotId = lot, quantity = q, reason = "Hàng dập nát" };

            Guid id = (await PostJson(c, "/api/StockDisposal/Propose", Body(30m))).Ok().GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", id), ("Approve", true), ("Note", "Đồng ý"))).Ok();
            // Sau lúc duyệt, Kho giao 90 / 100 cho sơ chế → chỉ còn 10 ngoài sơ chế.
            await SeedPrepAsync(x, lot, 90m);
            (await c.PostFormAsync("/api/StockDisposal/Confirm", ("Id", id))).Fail("đang sơ chế");
            (await OnHandAsync(x, lot)).Should().Be(100m);

            (await PostJson(c, "/api/StockDisposal/Propose", Body(20m))).Fail("đang sơ chế");
            Guid id2 = (await PostJson(c, "/api/StockDisposal/Propose", Body(10m))).Ok().GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", id2), ("Approve", true), ("Note", "Đồng ý"))).Ok();
            (await c.PostFormAsync("/api/StockDisposal/Confirm", ("Id", id2))).Ok();
            (await OnHandAsync(x, lot)).Should().Be(90m, "chỉ hủy được phần ngoài sơ chế");
        }

        [Fact]
        public async Task Ledger_blocks_any_other_out_path_into_the_in_prep_part()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            Guid lot = await ReceiveAsync(x, c, 100m, Today.AddDays(5));
            Guid receiptTx = await f.QueryAsync(db => db.InventoryTransaction.AsNoTracking().Where(t => t.MaterialLotId == lot && t.QuantityIn > 0).Select(t => t.Id).FirstAsync());
            (await c.PostFormAsync("/api/InventoryTransaction/Reverse", ("Id", receiptTx), ("Reason", "Nhập nhầm"))).Fail("đang sơ chế");
            (await OnHandAsync(x, lot)).Should().Be(100m);
        }

        [Fact]
        public async Task Lot_partly_in_prep_keeps_the_prep_part_and_wastes_only_the_rest()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            Guid lot = await ReceiveAsync(x, c, 100m, Today.AddDays(1), sendToPrep: false);
            // Một phần (60 / 100) đang sơ chế ở phiếu Nháp FULL, phần còn lại (40) chưa giao.
            await SeedPrepAsync(x, lot, 60m);

            f.Clock.FixedNow = Today.AddDays(3).AddMinutes(15);
            for (int run = 0; run < 2; run++)
            {
                (await c.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();
            }

            (await OnHandAsync(x, lot)).Should().Be(60m, "phần đang sơ chế giữ lại, phần còn lại (40) hủy như lô quá hạn");
            (await WasteCountAsync(x, lot)).Should().Be(1, "chạy lại không hủy thêm");
        }

        // ------------------------------------------------------------------ KHO-FIX-1.2: chặn nhập kho, báo 1 lần, QA kết luận
        internal static async Task<Guid> UserAsync(InMemoryApiFactory f, string name, params string[] rights)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = name, IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "G-" + name, Code = "G-" + name });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                foreach (var screen in rights)
                {
                    string link = "#/" + screen;
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = screen, MetaLink = link, IsActive = true };
                        db.ObjectMenu.Add(menu);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = true, AllowEdit = true, AllowPrint = true });
                }
            });
            return user;
        }

        private static Task<List<string>> ExpiryAlertKeysAsync(InMemoryApiFactory f) =>
            f.QueryAsync(db => db.OutboundMessage.AsNoTracking().Where(m => m.IdempotencyKey != null && m.IdempotencyKey.StartsWith("LOT_EXP_PREP:")).Select(m => m.IdempotencyKey!).ToListAsync());

        /// <summary>Lô 100 kg giao sơ chế (FULL), Kho đã cân sau 80; sang ngày quá hạn (hạn 07/11, hôm nay 09/11).</summary>
        private static async Task<(Ctx X, HttpClient Admin, Guid Lot, Guid Order)> ExpiredInPrepAsync()
        {
            var x = await ArrangeAsync();
            var c = x.F.CreateAuthorizedClient();
            Guid lot = await ReceiveAsync(x, c, 100m, Today.AddDays(1));
            Guid order = await x.F.QueryAsync(db => db.PrepOrder.AsNoTracking().Select(o => o.Id).SingleAsync());
            (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = order, outputQuantity = 80m })).Ok();
            x.F.Clock.FixedNow = Today.AddDays(3).AddMinutes(15);
            return (x, c, lot, order);
        }

        [Fact]
        public async Task Expired_lot_in_prep_alerts_warehouse_and_qa_once_and_server_blocks_post()
        {
            var (x, admin, lot, order) = await ExpiredInPrepAsync();
            using var f = x.F;
            using var _ = admin;
            Guid qa = await UserAsync(f, "kf1.qa", "qc-review");
            Guid mgr = await UserAsync(f, "kf1.mgr", "scm-today", "scm-wh-status");
            for (int run = 0; run < 2; run++)
            {
                (await admin.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();
            }
            var keys = await ExpiryAlertKeysAsync(f);
            keys.Should().HaveCount(2, "Quản lý kho + QA mỗi người đúng 1 tin, chạy lại không báo lại");
            keys.Should().Contain(k => k.Contains(qa.ToString("N"))).And.Contain(k => k.Contains(mgr.ToString("N")));

            using var qaClient = f.CreateAuthorizedClient(qa);
            var issue = (await qaClient.GetResultAsync($"/api/QcReview/GetBoard?date={f.Clock.FixedNow:yyyy-MM-dd}")).Ok().GetProperty("listIssue").EnumerateArray()
                .Single(i => i.GetProperty("kind").GetString() == "EXP");
            issue.GetProperty("id").GetGuid().Should().Be(lot, "QA thấy lô chờ kết luận ở Hậu kiểm › Sự cố");
            issue.GetProperty("status").GetString().Should().Be("Chờ QA kết luận");

            using var kho = f.CreateAuthorizedClient(mgr);
            var res = await PostJson(kho, "/api/PrepOrder/Post", new { id = order });
            res.Fail("chờ QA kết luận");
            res.Message.Should().Contain("quá hạn 07/11");
            (await OnHandAsync(x, lot)).Should().Be(100m);
        }

        [Fact]
        public async Task Qa_usable_records_new_expiry_then_post_works_and_new_lot_is_available()
        {
            var (x, admin, lot, order) = await ExpiredInPrepAsync();
            using var f = x.F;
            using var _ = admin;
            (await admin.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();
            Guid qa = await UserAsync(f, "kf1.qa", "qc-review");
            Guid mgr = await UserAsync(f, "kf1.mgr", "scm-today", "scm-wh-status");
            using var qaClient = f.CreateAuthorizedClient(qa);
            using var kho = f.CreateAuthorizedClient(mgr);
            string later = Today.AddDays(4).ToString("yyyy-MM-dd");

            (await kho.PostAsync("/api/MaterialLot/DecideExpiry", LegacyHttp.Form(("Id", lot), ("Decision", "USE"), ("NewExpiryDate", later), ("Note", "Cảm quan đạt"))))
                .StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden, "chỉ QA kết luận");
            (await qaClient.PostFormAsync("/api/MaterialLot/DecideExpiry", ("Id", lot), ("Decision", "USE"), ("NewExpiryDate", Today.AddDays(2).ToString("yyyy-MM-dd")), ("Note", "Cảm quan đạt"))).Fail("sau hôm nay");
            (await qaClient.PostFormAsync("/api/MaterialLot/DecideExpiry", ("Id", lot), ("Decision", "USE"), ("NewExpiryDate", later))).Fail("lý do");
            (await qaClient.PostFormAsync("/api/MaterialLot/DecideExpiry", ("Id", lot), ("Decision", "USE"), ("NewExpiryDate", later), ("Note", "Cảm quan đạt"))).Ok();
            var raw = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(l => l.Id == lot));
            raw.ExpiryDate.Should().Be(Today.AddDays(4));
            raw.Note.Should().Contain("Cảm quan đạt").And.Contain("07/11");

            (await PostJson(kho, "/api/PrepOrder/Post", new { id = order })).Ok();
            var prepped = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(l => l.IngredientId == x.Prepped));
            prepped.Status.Should().Be(MaterialLotStatus.Available);
            prepped.ExpiryDate.Should().BeAfter(f.Clock.FixedNow!.Value, "lô sau sơ chế xuất được");
            (await f.QueryAsync(db => db.InventoryBalance.AsNoTracking().Where(b => b.MaterialLotId == prepped.Id).SumAsync(b => b.OnHandQuantity))).Should().Be(80m);
            (await admin.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();
            (await WasteCountAsync(x, lot)).Should().Be(0);
        }

        [Fact]
        public async Task Qa_not_usable_cancels_prep_and_wastes_exactly_once()
        {
            var (x, admin, lot, order) = await ExpiredInPrepAsync();
            using var f = x.F;
            using var _ = admin;
            (await admin.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();
            Guid qa = await UserAsync(f, "kf1.qa", "qc-review");
            using var qaClient = f.CreateAuthorizedClient(qa);

            (await qaClient.PostFormAsync("/api/MaterialLot/DecideExpiry", ("Id", lot), ("Decision", "DISCARD"), ("Note", "Có mùi lạ"))).Ok();
            (await qaClient.PostFormAsync("/api/MaterialLot/DecideExpiry", ("Id", lot), ("Decision", "DISCARD"), ("Note", "Bấm lại"))).Fail("không ở trạng thái chờ QA");
            (await admin.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();

            (await f.QueryAsync(db => db.PrepOrder.AsNoTracking().Where(o => o.Id == order).Select(o => o.Status).SingleAsync())).Should().Be(PrepOrderStatus.Cancelled);
            (await WasteCountAsync(x, lot)).Should().Be(1, "hủy đúng một lần");
            (await OnHandAsync(x, lot)).Should().Be(0m);
            (await f.QueryAsync(db => db.MaterialLot.AsNoTracking().Where(l => l.Id == lot).Select(l => l.Status).SingleAsync())).Should().Be(MaterialLotStatus.Expired);
        }

        // ------------------------------------------------------------------ KHO-FIX-1.3: báo sớm và đúng
        private static async Task<System.Text.Json.JsonElement> IntakeRowAsync(InMemoryApiFactory f, HttpClient c, Guid lot) =>
            (await c.GetResultAsync($"/api/WarehouseToday/GetIntake?date={f.Clock.FixedNow:yyyy-MM-dd}")).Ok().GetProperty("listRow").EnumerateArray()
                .Single(r => r.TryGetProperty("lotId", out var l) && l.ValueKind == System.Text.Json.JsonValueKind.String && l.GetGuid() == lot);

        [Fact]
        public async Task Lot_emptied_while_in_prep_is_flagged_named_by_ledger_and_cannot_be_given_again_after_cancel()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            Guid lot = await ReceiveAsync(x, c, 100m, Today.AddDays(5));
            Guid order = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().Select(o => o.Id).SingleAsync());
            // Như sự cố product (job cũ): bút toán hủy lô hết hạn đã trừ hết tồn của lô đang sơ chế.
            await f.SeedAsync(async db =>
            {
                var unit = await db.InventoryBalance.Where(b => b.MaterialLotId == lot).Select(b => b.UnitId).FirstAsync();
                await new AppDelicare.Services.Implement.InventoryLedgerService(db).PostAsync(new AppDelicare.Services.Interface.InventoryPostRequest
                {
                    TransactionType = "WASTE", TransactionNumber = "GD-KF1-0001", WarehouseId = x.Wh, IngredientId = x.Chicken, MaterialLotId = lot, UnitId = unit, QuantityOut = 100m,
                    ReferenceType = InventoryReferenceType.LotExpiry, ReferenceId = lot, TransactionDate = Today.AddHours(0.25), AllowInPrep = true,
                });
            });
            (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = order, outputQuantity = 80m })).Ok();
            var row = await IntakeRowAsync(f, c, lot);
            row.GetProperty("blockReason").GetString().Should().Be("Lô hết tồn", "báo ngay trên dòng Nhập kho");

            Guid mgr = await UserAsync(f, "kf1.mgr", "scm-today");
            using var kho = f.CreateAuthorizedClient(mgr);
            var res = await PostJson(kho, "/api/PrepOrder/Post", new { id = order });
            res.Fail("đã hết tồn");
            res.Message.Should().Contain("GD-KF1-0001").And.Contain("hủy lô hết hạn").And.Contain("00:15 06/11").And.NotContain("rồi Kho giao lại");
            var many = (await PostJson(kho, "/api/PrepOrder/PostMany", new { listId = new[] { order } }));
            many.Fail("GD-KF1-0001");

            (await c.PostFormAsync("/api/PrepOrder/Cancel", ("Id", order), ("Reason", "Lô hết tồn"))).Ok();
            Guid grLine = await f.QueryAsync(db => db.GoodsReceiptLine.AsNoTracking().Where(l => l.LotId == lot).Select(l => l.Id).SingleAsync());
            row = await IntakeRowAsync(f, c, lot);
            row.GetProperty("stage").GetString().Should().NotBe("WAIT_GIVE", "lô hết tồn không quay lại Chờ giao sơ chế");
            row.GetProperty("blockReason").GetString().Should().Be("Lô hết tồn");
            var give = await PostJson(c, "/api/PrepOrder/GiveLines", new { listGoodsReceiptLineId = new[] { grLine } });
            give.Fail("đã hết tồn");
            give.Message.Should().Contain("GD-KF1-0001");
            (await f.QueryAsync(db => db.PrepOrder.AsNoTracking().CountAsync(o => o.Status != PrepOrderStatus.Cancelled))).Should().Be(0);
        }

        [Fact]
        public async Task Intake_row_of_expired_lot_in_prep_says_waiting_for_qa()
        {
            var (x, admin, lot, _) = await ExpiredInPrepAsync();
            using var f = x.F;
            using var __ = admin;
            (await IntakeRowAsync(f, admin, lot)).GetProperty("blockReason").GetString().Should().Be("Quá hạn 07/11 – chờ QA");
        }

        // ------------------------------------------------------------------ KHO-FIX-1.4: gỡ phiếu kẹt do job cũ (dữ liệu như product)
        /// <summary>Lô quá hạn đang sơ chế đã bị job cũ hủy hết tồn (GD WASTE, lô Hết hạn) – đúng tình trạng SC-261218-0006 trên product.</summary>
        private static async Task<(Ctx X, HttpClient Admin, Guid Lot, Guid Order, Guid WasteTx)> StuckByOldJobAsync()
        {
            var (x, admin, lot, order) = await ExpiredInPrepAsync();
            await x.F.SeedAsync(async db =>
            {
                var unit = await db.InventoryBalance.Where(b => b.MaterialLotId == lot).Select(b => b.UnitId).FirstAsync();
                await new AppDelicare.Services.Implement.InventoryLedgerService(db).PostAsync(new AppDelicare.Services.Interface.InventoryPostRequest
                {
                    TransactionType = "WASTE", TransactionNumber = "GD-KF1-OLD", WarehouseId = x.Wh, IngredientId = x.Chicken, MaterialLotId = lot, UnitId = unit, QuantityOut = 100m,
                    UnitCost = 70_000m, ReferenceType = InventoryReferenceType.LotExpiry, ReferenceId = lot, TransactionDate = Today.AddDays(2).AddMinutes(15), AllowInPrep = true,
                });
                (await db.MaterialLot.SingleAsync(l => l.Id == lot)).Status = MaterialLotStatus.Expired;
            });
            Guid tx = await x.F.QueryAsync(db => db.InventoryTransaction.AsNoTracking().Where(t => t.TransactionNumber == "GD-KF1-OLD").Select(t => t.Id).SingleAsync());
            return (x, admin, lot, order, tx);
        }

        [Fact]
        public async Task Stuck_order_qa_not_usable_cancels_without_second_waste()
        {
            var (x, admin, lot, order, _) = await StuckByOldJobAsync();
            using var f = x.F;
            using var _a = admin;
            using var qa = f.CreateAuthorizedClient(await UserAsync(f, "kf1.qa", "qc-review"));
            var r = await qa.PostFormAsync("/api/MaterialLot/DecideExpiry", ("Id", lot), ("Decision", "DISCARD"), ("Note", "Quá hạn – không dùng"));
            r.Ok();
            r.Message.Should().Contain("không hủy thêm");
            (await WasteCountAsync(x, lot)).Should().Be(1, "không hủy lần 2");
            (await f.QueryAsync(db => db.PrepOrder.AsNoTracking().Where(o => o.Id == order).Select(o => o.Status).SingleAsync())).Should().Be(PrepOrderStatus.Cancelled);
        }

        [Fact]
        public async Task Stuck_order_qa_usable_after_reverse_posts_and_job_midway_does_not_waste_again()
        {
            var (x, admin, lot, order, wasteTx) = await StuckByOldJobAsync();
            using var f = x.F;
            using var _a = admin;
            (await admin.PostFormAsync("/api/InventoryTransaction/Reverse", ("Id", wasteTx), ("Reason", "Job hủy nhầm hàng đang sơ chế"))).Ok();
            (await OnHandAsync(x, lot)).Should().Be(100m);
            // Job 00:15 chạy giữa lúc chờ QA: phần đang sơ chế giữ nguyên.
            (await admin.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();
            (await OnHandAsync(x, lot)).Should().Be(100m);
            (await WasteCountAsync(x, lot)).Should().Be(1);

            using var qa = f.CreateAuthorizedClient(await UserAsync(f, "kf1.qa", "qc-review"));
            (await qa.PostFormAsync("/api/MaterialLot/DecideExpiry", ("Id", lot), ("Decision", "USE"), ("NewExpiryDate", Today.AddDays(4).ToString("yyyy-MM-dd")), ("Note", "Cảm quan đạt"))).Ok();
            (await f.QueryAsync(db => db.MaterialLot.AsNoTracking().Where(l => l.Id == lot).Select(l => l.Status).SingleAsync())).Should().Be(MaterialLotStatus.Available);
            using var kho = f.CreateAuthorizedClient(await UserAsync(f, "kf1.mgr", "scm-today"));
            (await PostJson(kho, "/api/PrepOrder/Post", new { id = order })).Ok();
            (await OnHandAsync(x, lot)).Should().Be(0m);
            var prepped = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(l => l.IngredientId == x.Prepped));
            prepped.UnitCost.Should().Be(Math.Round(100m * 70_000m / 80m, 2), "giá vốn lô sau sơ chế giữ tổng tiền mua");
        }

        [Fact]
        public async Task Measure_mode_is_unchanged_expired_lot_is_wasted_without_qa_alert()
        {
            var x = await ArrangeAsync("MEASURE");
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            Guid lot = await ReceiveAsync(x, c, 100m, Today.AddDays(1));
            await UserAsync(f, "kf1.qa", "qc-review");
            f.Clock.FixedNow = Today.AddDays(3).AddMinutes(15);
            (await c.PostFormAsync("/api/MaterialLot/ProcessExpired", ("Preview", false))).Ok();
            (await WasteCountAsync(x, lot)).Should().Be(1, "MEASURE: phiếu sơ chế không giữ tồn – lô quá hạn hủy như cũ");
            (await ExpiryAlertKeysAsync(f)).Should().BeEmpty();
        }
    }
}

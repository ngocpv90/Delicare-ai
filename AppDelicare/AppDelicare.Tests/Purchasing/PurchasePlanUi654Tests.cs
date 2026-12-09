using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.PurchasePlan;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// UI-6.54 (D-149 g, h) – đổi / chia NCC ngay trên màn Kế hoạch mua + dải lịch tự động / nguồn số liệu / hạn đặt (D-149 b, d).
    /// Hôm nay = thứ Hai 01/03/2027 10:00; thịt vai 100 suất ngày 03/03 (đơn đã chốt) → 10 kg tinh ÷ 0,92 – phải đặt hôm nay.
    /// NCC Hà Nội (ưu tiên, 128.000) có giá; HTX Đông Anh (126.000) có giá nhưng CHƯA có tỷ lệ chia (NCC mới với kế hoạch).
    /// </summary>
    public class PurchasePlanUi654Tests
    {
        private static readonly DateTime Today = new(2027, 3, 1);
        private static readonly DateTime Need = Today.AddDays(2);
        private static readonly decimal ToBuy = Math.Ceiling(10m / 0.92m * 10000m) / 10000m;

        private sealed class World
        {
            public Guid Kg = Guid.NewGuid(), Dish = Guid.NewGuid(), Menu = Guid.NewGuid(), Customer = Guid.NewGuid(), Vai = Guid.NewGuid(), SupHn = Guid.NewGuid(), SupDa = Guid.NewGuid(),
                SupNoPrice = Guid.NewGuid(), PriceHn = Guid.NewGuid(), PriceDa = Guid.NewGuid();
        }

        private static async Task<(InMemoryApiFactory F, World W)> SetupAsync(decimal? daMinimum = null)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(10);
            f.CreateAuthorizedClient().Dispose(); // tạo admin test
            var w = new World();
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = w.Kg, Code = "KG", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = w.Vai, Code = "NL-VAI", Name = "Thịt heo vai", BaseUnitId = w.Kg, PurchaseUomId = w.Kg });
                db.Dish.Add(new Dish { Id = w.Dish, Code = "M-KT", Name = "Thịt kho tàu" });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = w.Dish, VersionNo = 1, Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = new DateTime(2027, 1, 1),
                    LockedAt = new DateTime(2027, 1, 1), SnapshotJson = JsonSerializer.Serialize(new[] { new { IngredientId = w.Vai, Quantity = 10m, UnitId = w.Kg, WastePercent = 8m, SequenceNo = 1 } }) });
                db.Menu.Add(new Model.Entity.Menu { Id = w.Menu, Code = "TD-654", Name = "Thực đơn 654", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = new DateTime(2027, 1, 1) });
                for (int i = 1; i <= 7; i++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = w.Menu, DishId = w.Dish, MealType = "TRUA", DayOfWeek = i, SequenceNo = 1 });
                }
                db.Customer.Add(new Customer { Id = w.Customer, Code = "K654", Name = "Khách 654", CIF = "K654CIF0", DisplayName = "Khách", CustomerType = "FACTORY", Status = "Active" });
                Guid order = Guid.NewGuid();
                db.Order.Add(new Order { Id = order, OrderNumber = "DH-654", CustomerId = w.Customer, OrderDate = Today, MealDate = Need, DeliveryDate = Need, Status = "Locked", TotalQuantity = 100m });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = w.Menu, MealType = "TRUA", Quantity = 100m });
                db.Supplier.Add(new Supplier { Id = w.SupHn, Code = "NCC-HN", Name = "Thịt sạch Hà Nội", Status = "Active" });
                db.Supplier.Add(new Supplier { Id = w.SupDa, Code = "NCC-DA", Name = "HTX Đông Anh", Status = "Active" });
                db.Supplier.Add(new Supplier { Id = w.SupNoPrice, Code = "NCC-X", Name = "NCC chưa có giá", Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = w.PriceHn, SupplierId = w.SupHn, IngredientId = w.Vai, IsPreferred = true, UnitPrice = 128_000m, PurchaseUomId = w.Kg, LeadTimeDays = 1, EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = w.PriceDa, SupplierId = w.SupDa, IngredientId = w.Vai, UnitPrice = 126_000m, PurchaseUomId = w.Kg, LeadTimeDays = 1, EffectiveFrom = new DateTime(2027, 1, 1), Status = "Active",
                    MinimumOrderQuantity = daMinimum });
                return Task.CompletedTask;
            });
            return (f, w);
        }

        private static async Task<T> AsSystemAsync<T>(InMemoryApiFactory f, Func<IServiceProvider, Task<T>> run)
        {
            using var scope = f.Services.CreateScope();
            using var actor = scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId));
            return await run(scope.ServiceProvider);
        }

        private static Task RunJobAsync(InMemoryApiFactory f) => AsSystemAsync(f, sp => sp.GetRequiredService<IPurchasePlanService>().RunJobAsync(true));

        private static async Task<LegacyResult> SplitAsync(HttpClient c, World w, string scope, Dictionary<Guid, decimal>? pct, string? reason)
            => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchasePlan/OverrideSplit", new { needDate = Need, ingredientId = w.Vai, pct, reason, scope }));

        private static async Task<List<string>> StepsAsync(InMemoryApiFactory f, Guid prId)
        {
            var req = await f.QueryAsync(db => db.ApprovalRequest.SingleAsync(a => a.BusinessId == prId && a.BusinessType == PurchaseRequestStatus.BusinessType));
            int steps = await f.QueryAsync(db => db.ApprovalStep.CountAsync(s => s.ApprovalRequestId == req.Id));
            string payload = string.Join(" ", await f.QueryAsync(db => db.ApprovalItem.Where(i => i.ApprovalRequestId == req.Id).Select(i => i.PayloadJson).ToListAsync()));
            var screens = new[] { PurchaseRequestStatus.Level1ScreenId, PurchaseRequestStatus.Level2ScreenId }.Where(s => payload.Contains("\"" + s + "\"")).ToList();
            screens.Should().HaveCount(steps, payload);
            return screens;
        }

        private static async Task<JsonElement> CellAsync(HttpClient c, World w)
            => (await c.GetResultAsync($"/api/PurchasePlan/GetCell?IngredientId={w.Vai}&NeedDate={Need:yyyy-MM-dd}")).Ok();

        // ---------------------------------------------------------------- Chỉ lần này

        [Fact]
        public async Task Once_new_supplier_without_allocation_due_today_creates_request_for_head_buyer_and_po_goes_to_that_supplier()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;
            using var c = f.CreateAuthorizedClient();
            var before = await CellAsync(c, w);
            var options = before.GetProperty("listSplit")[0].GetProperty("listOption").EnumerateArray().ToList();
            options.Select(o => o.GetProperty("supplierId").GetGuid()).Should().BeEquivalentTo([w.SupHn, w.SupDa], "mọi NCC có giá hiệu lực, kể cả chưa chia; NCC không có giá không hiện");
            options.Single(o => o.GetProperty("supplierId").GetGuid() == w.SupDa).GetProperty("allocationPct").ValueKind.Should().Be(JsonValueKind.Null);
            options.Single(o => o.GetProperty("supplierId").GetGuid() == w.SupHn).GetProperty("pct").GetDecimal().Should().Be(100m);

            var r = await SplitAsync(c, w, PurchasePlanService.ScopeOnce, new() { [w.SupDa] = 100m }, "NCC Hà Nội báo thiếu hàng");
            r.Ok();
            r.Message.Should().Contain("chờ Trưởng mua hàng duyệt", "ô đã đến hạn đặt → lưu và gửi duyệt ngay");
            var pr = await f.QueryAsync(db => db.PurchaseRequest.SingleAsync());
            pr.Status.Should().Be(PurchaseRequestStatus.PendingApproval, "phần chia sửa tay không tự duyệt");
            pr.Note.Should().Contain("người mua sửa phần chia NCC");
            (await StepsAsync(f, pr.Id)).Should().Equal(PurchaseRequestStatus.Level1ScreenId);
            (await f.QueryAsync(db => db.PurchaseRequestLine.SingleAsync(l => !l.IsDeleted))).Quantity.Should().Be(ToBuy, "số phải mua không đổi khi đổi NCC");

            var after = await CellAsync(c, w);
            var split = after.GetProperty("listSplit")[0];
            split.GetProperty("manual").GetBoolean().Should().BeTrue();
            split.GetProperty("listPart").EnumerateArray().Select(p => (p.GetProperty("supplierId").GetGuid(), p.GetProperty("pct").GetDecimal())).Should().Equal((w.SupDa, 100m));

            // Trưởng mua hàng duyệt → đơn mua lập cho NCC mới theo phần chia sửa tay.
            await f.SeedAsync(async db => (await db.PurchaseRequest.SingleAsync()).Status = PurchaseRequestStatus.Approved);
            var conv = await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchaseRequestService>().ConvertToPurchaseOrder(new PurchaseRequestConvertRequest { Id = pr.Id }));
            conv.ResponseCode.Should().Be(200, conv.ResponseMessage);
            (await f.QueryAsync(db => db.PurchaseOrder.SingleAsync())).SupplierId.Should().Be(w.SupDa);
        }

        [Fact]
        public async Task Once_cancels_unsent_order_recreates_for_approval_and_keeps_split_under_minimum_with_note()
        {
            var (f, w) = await SetupAsync(daMinimum: 20m);
            using var _ = f;
            using var c = f.CreateAuthorizedClient();
            await RunJobAsync(f);
            var oldPo = await f.QueryAsync(db => db.PurchaseOrder.SingleAsync());
            oldPo.Status.Should().Be(PurchaseOrderStatus.Approved, "đúng định mức → tự duyệt, chờ gửi 15:00");
            decimal oldQty = (await f.QueryAsync(db => db.PurchaseRequestLine.SingleAsync(l => !l.IsDeleted))).Quantity;

            var r = await SplitAsync(c, w, PurchasePlanService.ScopeOnce, new() { [w.SupHn] = 60m, [w.SupDa] = 40m }, "Chia đôi rủi ro");
            r.Ok();
            r.Message.Should().Contain("đã hủy đơn chưa gửi").And.Contain(oldPo.PurchaseOrderNumber);
            (await f.QueryAsync(db => db.PurchaseOrder.SingleAsync(o => o.Id == oldPo.Id))).Status.Should().Be(PurchaseOrderStatus.Cancelled);
            var prs = await f.QueryAsync(db => db.PurchaseRequest.OrderBy(p => p.CreatedDate).ToListAsync());
            prs.Should().HaveCount(2);
            var fresh = prs.Single(p => p.Status == PurchaseRequestStatus.PendingApproval);
            (await StepsAsync(f, fresh.Id)).Should().Equal(PurchaseRequestStatus.Level1ScreenId);
            (await f.QueryAsync(db => db.PurchaseRequestLine.SingleAsync(l => !l.IsDeleted && l.PurchaseRequestId == fresh.Id))).Quantity.Should().Be(oldQty, "lập lại đúng số phải mua cũ");

            var split = (await CellAsync(c, w)).GetProperty("listSplit")[0];
            var parts = split.GetProperty("listPart").EnumerateArray().ToList();
            parts.Should().HaveCount(2, "người mua chọn tỷ lệ → giữ phần chia dù dưới mức tối thiểu");
            parts.Sum(p => p.GetProperty("quantity").GetDecimal()).Should().Be(ToBuy);
            split.GetProperty("note").GetString().Should().Contain("dưới mức tối thiểu");
        }

        [Fact]
        public async Task Once_is_blocked_when_order_already_sent_to_supplier()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;
            using var c = f.CreateAuthorizedClient();
            await RunJobAsync(f);
            var po = await f.QueryAsync(db => db.PurchaseOrder.SingleAsync());
            (await AsSystemAsync(f, sp => sp.GetRequiredService<IPurchaseOrderService>().Send(new PurchaseActionRequest { Id = po.Id }))).ResponseCode.Should().Be(200);

            (await CellAsync(c, w)).GetProperty("listSplit")[0].GetProperty("lockedMessage").GetString().Should().Contain("đã gửi NCC");
            (await SplitAsync(c, w, PurchasePlanService.ScopeOnce, new() { [w.SupDa] = 100m }, "Đổi NCC")).Fail("đã gửi NCC");
            (await f.QueryAsync(db => db.PurchaseOrder.SingleAsync())).Status.Should().Be(PurchaseOrderStatus.Sent);
            (await f.QueryAsync(db => db.AuditChange.CountAsync(a => a.EntityName == SupplierSplit.EntityName))).Should().Be(0, "bị chặn → không lưu phần chia");
        }

        // ---------------------------------------------------------------- Từ nay về sau

        [Fact]
        public async Task Always_saves_allocation_with_audit_keeps_existing_orders_and_needs_price_list_edit_right()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;
            using var c = f.CreateAuthorizedClient();
            await RunJobAsync(f);
            var po = await f.QueryAsync(db => db.PurchaseOrder.SingleAsync());

            (await SplitAsync(c, w, PurchasePlanService.ScopeAlways, new() { [w.SupHn] = 70m, [w.SupDa] = 30m }, "Hợp đồng khung 2027")).Ok();
            var prices = await f.QueryAsync(db => db.SupplierMaterial.Where(m => m.IngredientId == w.Vai).ToDictionaryAsync(m => m.Id, m => m.AllocationPct));
            prices[w.PriceHn].Should().Be(70m);
            prices[w.PriceDa].Should().Be(30m);
            (await f.QueryAsync(db => db.AuditChange.CountAsync(a => a.EntityName == "SupplierMaterialAllocation" && a.Action == "PurchasePlanAlways" && a.Changes!.Contains("Hợp đồng khung 2027")))).Should().Be(1);
            (await f.QueryAsync(db => db.AuditChange.CountAsync(a => a.EntityName == SupplierSplit.EntityName))).Should().Be(0, "không phải sửa tay của ngày");
            var still = await f.QueryAsync(db => db.PurchaseOrder.ToListAsync());
            still.Should().ContainSingle().Which.Status.Should().Be(PurchaseOrderStatus.Approved, "đơn đã lập không đổi");
            still[0].Id.Should().Be(po.Id);

            // Người mua chỉ có quyền Sửa Kế hoạch mua (không có quyền Sửa Bảng giá NCC): "Từ nay về sau" → 403; "Chỉ lần này" vẫn được.
            Guid buyer = await BuyerAsync(f);
            using var b = f.CreateAuthorizedClient(buyer);
            var deny = await b.PostAsJsonAsync("/api/PurchasePlan/OverrideSplit", new { needDate = Need, ingredientId = w.Vai, pct = new Dictionary<Guid, decimal> { [w.SupHn] = 100m }, reason = "x", scope = "always" });
            deny.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await deny.Content.ReadAsStringAsync()).Should().Contain("Bảng giá");
            (await f.QueryAsync(db => db.SupplierMaterial.SingleAsync(m => m.Id == w.PriceHn))).AllocationPct.Should().Be(70m);
        }

        private static async Task<Guid> BuyerAsync(InMemoryApiFactory f)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = "buyer-654", IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "OPS-SCM-654" });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                foreach (var (link, edit) in new[] { ("#/scm-requirement", true), ("#/scm-supplier-material", false) })
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link) ?? new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                    if (db.Entry(menu).State == EntityState.Detached)
                    {
                        db.ObjectMenu.Add(menu);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = edit, AllowEdit = edit });
                }
            });
            return user;
        }

        // ---------------------------------------------------------------- kiểm dữ liệu vào

        [Fact]
        public async Task Split_validates_total_reason_price_and_scope()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;
            using var c = f.CreateAuthorizedClient();
            (await SplitAsync(c, w, "once", new() { [w.SupHn] = 60m, [w.SupDa] = 30m }, "x")).Fail("100%");
            (await SplitAsync(c, w, "once", new() { [w.SupDa] = 100m }, " ")).Fail("lý do");
            (await SplitAsync(c, w, "always", new() { [w.SupDa] = 100m }, null)).Fail("lý do");
            (await SplitAsync(c, w, "once", new() { [w.SupNoPrice] = 100m }, "x")).Fail("chưa có giá còn hiệu lực");
            (await SplitAsync(c, w, "sometimes", new() { [w.SupDa] = 100m }, "x")).Fail("Phạm vi");
            (await SplitAsync(c, w, "always", null, "x")).Fail("ít nhất một NCC");
            (await f.QueryAsync(db => db.PurchaseRequest.CountAsync())).Should().Be(0);
        }

        // ---------------------------------------------------------------- dải lịch + ô (GetBoard)

        [Fact]
        public async Task Board_returns_run_strip_source_due_date_supplier_and_amount()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;
            await f.SeedAsync(db =>
            {
                db.AnalyticsRefreshLog.Add(new AnalyticsRefreshLog { Id = Guid.NewGuid(), JobCode = "PurchasePlan", RunId = Guid.NewGuid(), StartedAt = Today.AddHours(9), CompletedAt = Today.AddHours(9).AddMinutes(1), RunStatus = "Succeeded", ErrorMessage = "Lập 1 · cập nhật 0 đề nghị" });
                db.AnalyticsRefreshLog.Add(new AnalyticsRefreshLog { Id = Guid.NewGuid(), JobCode = "PurchasePlanSend", RunId = Guid.NewGuid(), StartedAt = Today.AddHours(9).AddMinutes(5), RunStatus = "Succeeded", ErrorMessage = "Đã gửi 3 đơn · chờ gửi tay 1 · nhắc xác nhận 0" });
                db.AnalyticsRefreshLog.Add(new AnalyticsRefreshLog { Id = Guid.NewGuid(), JobCode = "LockOrders", RunId = Guid.NewGuid(), StartedAt = Today.AddDays(-1).AddHours(20), RunStatus = "Succeeded", ErrorMessage = "hôm qua" });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            var board = (await c.GetResultAsync("/api/PurchasePlan/GetBoard")).Ok();
            var runs = board.GetProperty("listRun").EnumerateArray().Select(r => (r.GetProperty("jobCode").GetString(), r.GetProperty("time").GetString(), r.GetProperty("status").GetString())).ToList();
            // KD-1.7 / KHM-1.1: 6 mốc – thêm 19:30 tính lần cuối trước giờ NCC chốt.
            runs.Should().Equal(("PurchasePlan", "14:00", "done"), ("PurchasePlanSend", "15:00", "error"), ("PurchasePlanSupplement", "19:30", "next"), ("LockOrders", "20:00", "wait"),
                ("PurchasePlanEvening", "20:15", "wait"), ("Mrp", "20:30", "wait"));
            board.GetProperty("listRun")[2].GetProperty("summary").GetString().Should().Contain("Còn 9 giờ 30 phút");
            board.GetProperty("head").GetProperty("milestoneText").GetString().Should().Be("14:00 đã tính ✓ · 15:00 nhắc gửi · 19:30 tính lần cuối · 20:00 NCC chốt");

            var row = board.GetProperty("listRow").EnumerateArray().Single(r => r.GetProperty("ingredientId").GetGuid() == w.Vai);
            row.GetProperty("leadTimeDays").GetInt32().Should().BeGreaterThan(0);
            var cell = row.GetProperty("listCell").EnumerateArray().Single(x => x.GetProperty("date").GetDateTime() == Need);
            cell.GetProperty("status").GetString().Should().Be("DUE_TODAY");
            cell.GetProperty("source").GetString().Should().Be("CONFIRMED_ORDER", "đơn đã chốt");
            cell.GetProperty("dueDate").GetDateTime().Should().Be(Today);
            cell.GetProperty("supplierText").GetString().Should().Contain("Hà Nội");
            cell.GetProperty("amount").GetDecimal().Should().Be(Math.Round(Math.Round(ToBuy, 2) * 128_000m, 0));
            board.GetProperty("kpi").GetProperty("dueTodayAmount").GetDecimal().Should().Be(Math.Round(Math.Round(ToBuy, 2) * 128_000m, 0), "thẻ Phải đặt hôm nay giữ cách tính cũ");
        }

        // ---------------------------------------------------------------- KHM-1.1: khối NCC × ngày giao

        private static List<JsonElement> Blocks(JsonElement board) => [.. board.GetProperty("listSupplierBlock").EnumerateArray()];

        private static JsonElement Block(JsonElement board, Guid supplier) => Blocks(board).Single(b => b.GetProperty("supplierId").ValueKind != JsonValueKind.Null && b.GetProperty("supplierId").GetGuid() == supplier && b.GetProperty("date").GetDateTime() == Need);

        [Fact]
        public async Task Khm11_split_line_shows_in_each_supplier_block_by_share_and_due_block_offers_order()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;
            using var c = f.CreateAuthorizedClient();
            (await SplitAsync(c, w, PurchasePlanService.ScopeAlways, new() { [w.SupHn] = 60m, [w.SupDa] = 40m }, "Chia hợp đồng khung")).Ok();
            var board = (await c.GetResultAsync("/api/PurchasePlan/GetBoard")).Ok();
            var hn = Block(board, w.SupHn);
            var da = Block(board, w.SupDa);
            foreach (var b in new[] { hn, da })
            {
                b.GetProperty("status").GetString().Should().Be("PLANNED");
                b.GetProperty("statusName").GetString().Should().Be("Đến hạn đặt – cần lập đơn");
                b.GetProperty("isDue").GetBoolean().Should().BeTrue("hạn đặt hôm nay");
                b.GetProperty("primaryAction").GetString().Should().Be("order");
                b.GetProperty("itemCount").GetInt32().Should().Be(1);
                b.GetProperty("cutoffAt").GetDateTime().Should().Be(Need.AddDays(-1).AddHours(20));
            }
            hn.GetProperty("link").GetString().Should().Be($"#/scm-requirement?sup={w.SupHn:N}&day={Need:yyyy-MM-dd}");
            var lh = hn.GetProperty("listLine")[0];
            var ld = da.GetProperty("listLine")[0];
            lh.GetProperty("splitPct").GetDecimal().Should().Be(60m);
            ld.GetProperty("splitPct").GetDecimal().Should().Be(40m);
            (lh.GetProperty("quantity").GetDecimal() + ld.GetProperty("quantity").GetDecimal()).Should().BeApproximately(ToBuy, 0.05m, "2 phần cộng lại = số phải mua");
            lh.GetProperty("quantity").GetDecimal().Should().BeGreaterThan(ld.GetProperty("quantity").GetDecimal());
            lh.GetProperty("note").GetString().Should().Contain("chia 60%");
            hn.GetProperty("total").GetDecimal().Should().Be(lh.GetProperty("amount").GetDecimal());
            board.GetProperty("head").GetProperty("toSend").GetInt32().Should().Be(0);
            board.GetProperty("head").GetProperty("title").GetString().Should().Be("Đã gửi đủ cho các NCC");
        }

        [Fact]
        public async Task Khm13_approved_request_without_order_is_picked_on_supplier_block()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;
            Guid pr = Guid.NewGuid(), line = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.PurchaseRequest.Add(new PurchaseRequest { Id = pr, RequestNumber = "DN-KHM13", RequestDate = Today, RequiredDate = Need, Status = PurchaseRequestStatus.Approved, Note = "[DEMO] đề nghị lập tay" });
                db.PurchaseRequestLine.Add(new PurchaseRequestLine { Id = line, PurchaseRequestId = pr, IngredientId = w.Vai, Quantity = 5m, UnitId = w.Kg, RequiredDate = Need });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            var board = (await c.GetResultAsync("/api/PurchasePlan/GetBoard")).Ok();
            var b = Block(board, w.SupHn);
            b.GetProperty("needPick").GetBoolean().Should().BeTrue();
            b.GetProperty("primaryAction").GetString().Should().Be("pick");
            b.GetProperty("status").GetString().Should().Be("PENDING");
            var ids = b.GetProperty("listLine").EnumerateArray().SelectMany(l => l.GetProperty("listPurchaseRequestLineId").EnumerateArray().Select(x => x.GetGuid())).ToList();
            ids.Should().Equal(line);
            board.GetProperty("head").GetProperty("toSend").GetInt32().Should().Be(1, "lập đơn mua là việc của người mua");
            board.GetProperty("head").GetProperty("pending").GetInt32().Should().Be(0);

            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchaseOrder/CreateFromPick", new { listLine = new[] { new { purchaseRequestLineId = line, supplierId = w.SupHn } } }))).Ok();
            var po = await f.QueryAsync(db => db.PurchaseOrder.SingleAsync(o => o.PurchaseRequestId == pr));
            po.SupplierId.Should().Be(w.SupHn);
            b = Block((await c.GetResultAsync("/api/PurchasePlan/GetBoard")).Ok(), w.SupHn);
            b.GetProperty("listPurchaseOrderId").EnumerateArray().Select(x => x.GetGuid()).Should().Contain(po.Id);
            b.GetProperty("needPick").GetBoolean().Should().BeFalse();
        }

        [Fact]
        public async Task Khm11_block_status_follows_five_steps_and_overdue_after_supplier_cutoff()
        {
            var (f, w) = await SetupAsync();
            using var _ = f;
            using var c = f.CreateAuthorizedClient();
            await RunJobAsync(f);
            var po = await f.QueryAsync(db => db.PurchaseOrder.SingleAsync());
            po.Status.Should().Be(PurchaseOrderStatus.Approved, "đúng định mức → tự duyệt");

            async Task<JsonElement> BoardAsync() => (await c.GetResultAsync("/api/PurchasePlan/GetBoard")).Ok();
            var board = await BoardAsync();
            var b = Block(board, w.SupHn);
            b.GetProperty("status").GetString().Should().Be("TO_SEND");
            b.GetProperty("primaryAction").GetString().Should().Be("send");
            b.GetProperty("listSendId").EnumerateArray().Select(x => x.GetGuid()).Should().Equal(po.Id);
            b.GetProperty("listPurchaseOrderNumber").EnumerateArray().Should().ContainSingle();
            b.GetProperty("isOverdue").GetBoolean().Should().BeFalse();
            board.GetProperty("head").GetProperty("toSend").GetInt32().Should().Be(1);
            board.GetProperty("head").GetProperty("title").GetString().Should().Be("Còn 1 NCC cần gửi");
            Blocks(board).Where(x => x.GetProperty("date").GetDateTime() == Need).Should().ContainSingle("phần thiếu đã lên đơn → không còn khối dự kiến");

            // 20:10 ngày trước ngày giao – chưa gửi → quá giờ NCC chốt.
            f.Clock.FixedNow = Need.AddDays(-1).AddHours(20).AddMinutes(10);
            b = Block(await BoardAsync(), w.SupHn);
            b.GetProperty("isOverdue").GetBoolean().Should().BeTrue();
            b.GetProperty("note").GetString().Should().Contain("Quá giờ NCC chốt 20:00");
            f.Clock.FixedNow = Today.AddHours(10);

            // Chờ duyệt.
            await f.SeedAsync(async db => (await db.PurchaseOrder.SingleAsync()).Status = PurchaseOrderStatus.PendingApproval);
            board = await BoardAsync();
            Block(board, w.SupHn).GetProperty("status").GetString().Should().Be("PENDING");
            board.GetProperty("head").GetProperty("pending").GetInt32().Should().Be(1);
            // Đơn Nháp (chưa gửi duyệt) → nút Gửi duyệt, đếm vào "Cần gửi NCC" (việc của người mua) chứ không phải Chờ duyệt.
            await f.SeedAsync(async db => (await db.PurchaseOrder.SingleAsync()).Status = PurchaseOrderStatus.Draft);
            board = await BoardAsync();
            b = Block(board, w.SupHn);
            b.GetProperty("primaryAction").GetString().Should().Be("submit");
            b.GetProperty("statusName").GetString().Should().Be("Nháp – chờ gửi duyệt");
            board.GetProperty("head").GetProperty("pending").GetInt32().Should().Be(0);
            board.GetProperty("head").GetProperty("toSend").GetInt32().Should().Be(1);
            await f.SeedAsync(async db => (await db.PurchaseOrder.SingleAsync()).Status = PurchaseOrderStatus.Approved);

            // Đã gửi – chờ NCC xác nhận → NCC đã xác nhận (KD-1.6).
            (await c.PostFormAsync("/api/PurchaseOrder/MarkSent", ("Id", po.Id), ("Channel", "ZALO"))).Ok();
            board = await BoardAsync();
            b = Block(board, w.SupHn);
            b.GetProperty("status").GetString().Should().Be("SENT");
            b.GetProperty("primaryAction").GetString().Should().Be("confirm");
            board.GetProperty("head").GetProperty("unconfirmed").GetInt32().Should().Be(1);
            (await c.PostFormAsync("/api/PurchaseOrder/MarkSupplierConfirmed", ("Id", po.Id))).Ok();
            b = Block(await BoardAsync(), w.SupHn);
            b.GetProperty("status").GetString().Should().Be("CONFIRMED");
            b.GetProperty("primaryAction").ValueKind.Should().Be(JsonValueKind.Null);
        }
    }
}

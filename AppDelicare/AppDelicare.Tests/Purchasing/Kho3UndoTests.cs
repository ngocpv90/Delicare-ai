using System.Net;
using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// KHO-3.2 (D-182 b, d, e, i): Hoàn tác ngay sau thao tác (phiếu nhận, giao sơ chế, cân sau, nhập kho sau sơ chế) – chỉ người vừa làm, chưa có bước sau;
    /// Tình trạng kho (4 câu hỏi) theo quyền scm-wh-status; Điều chỉnh tồn / chuyển kho một bước chỉ quản trị.
    /// </summary>
    public class Kho3UndoTests
    {
        private static readonly DateTime Today = new(2034, 9, 21);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));
        private static async Task<LegacyResult> PostForm(HttpClient c, string url, params (string, string)[] kv)
            => await LegacyResult.ReadAsync(await c.PostAsync(url, new FormUrlEncodedContent(kv.ToDictionary(x => x.Item1, x => x.Item2))));

        private sealed record Ctx(InMemoryApiFactory F, Guid Wh, Guid Chicken, Guid Prepped, Guid PoLine);

        private static async Task<Ctx> ArrangeAsync()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(7);
            f.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            f.Settings["BusinessRules:Prep:Mode"] = "FULL";
            f.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "0";
            f.Settings["BusinessRules:Ui:UndoSeconds"] = "600"; // test chạy chậm – cửa sổ hoàn tác rộng
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), sup = Guid.NewGuid(), chicken = Guid.NewGuid(), prepped = Guid.NewGuid(), po = Guid.NewGuid(), line = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K3U", Name = "Kho K3U", WarehouseType = "COLD", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-K3U", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "SK3U", Name = "NCC K3U", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = chicken, Code = "GAK3U", Name = "Gà K3U", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, LotControl = true, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "GAK3U-SC", Name = "Gà K3U (sơ chế)", BaseUnitId = kg, StorageType = "DRY", ProcessState = "PREPPED", SourceIngredientId = chicken, Status = "Active", KitchenHoldHours = 12 });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-K3U", PONo = "PO-K3U", SupplierId = sup, OrderDate = Today.AddDays(-2), ExpectedDeliveryDate = Today.AddHours(9), Status = "Approved" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = line, PurchaseOrderId = po, IngredientId = chicken, Quantity = 100m, UnitId = kg, UomId = kg, UnitPrice = 70_000m, LineAmount = 7_000_000m, Amount = 7_000_000m });
                return Task.CompletedTask;
            });
            return new Ctx(f, wh, chicken, prepped, line);
        }

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string name, params string[] screens)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = name, IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "G-" + name, Code = "G-" + name });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                foreach (var screen in screens)
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/" + screen);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = screen, MetaLink = "#/" + screen, IsActive = true };
                        db.ObjectMenu.Add(menu);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = true, AllowEdit = true, AllowPrint = true });
                }
            });
            return user;
        }

        private static Task<decimal> OnHandAsync(InMemoryApiFactory f, Guid ingredientId)
            => f.QueryAsync(db => db.InventoryBalance.AsNoTracking().Where(x => x.IngredientId == ingredientId && !x.IsDeleted).SumAsync(x => (decimal?)x.OnHandQuantity)).ContinueWith(t => t.Result ?? 0m);

        private static async Task<Guid> ReceiveAsync(Ctx x, HttpClient c, decimal qty)
        {
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh, listLine = new object[] { new { ingredientId = x.Chicken, listPurchaseOrderLineId = new[] { x.PoLine }, receivedQuantity = qty } },
            })).Ok();
            return await x.F.QueryAsync(db => db.GoodsReceipt.AsNoTracking().Where(r => r.Status != "Cancelled").OrderByDescending(r => r.CreatedDate).Select(r => r.Id).FirstAsync());
        }

        [Fact]
        public async Task Receipt_undo_reverses_stock_cancels_auto_prep_and_only_the_receiver_can_undo()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var receipt = await ReceiveAsync(x, c, 100m);
            (await OnHandAsync(f, x.Chicken)).Should().Be(100m);
            (await f.QueryAsync(db => db.PrepOrder.CountAsync(p => p.Status == "Draft"))).Should().Be(1, "tự giao sơ chế");

            using var other = f.CreateAuthorizedClient(await UserAsync(f, "k3u.other", "scm-gr", "scm-today"));
            (await PostJson(other, "/api/GoodsReceipt/Undo", new { listId = new[] { receipt } })).Fail("Chỉ người vừa thao tác");

            (await PostJson(c, "/api/GoodsReceipt/Undo", new { listId = new[] { receipt } })).Ok();
            (await OnHandAsync(f, x.Chicken)).Should().Be(0m, "đảo bút toán nhận");
            (await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().SingleAsync(r => r.Id == receipt))).Status.Should().Be("Cancelled");
            (await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync())).Status.Should().Be("Cancelled", "phiếu sơ chế Nháp tự giao bị gỡ");
            (await f.QueryAsync(db => db.InventoryTransaction.CountAsync(t => t.ReferenceType == "REVERSAL"))).Should().BeGreaterThan(0, "sổ kho chỉ ghi thêm");
            var board = (await c.GetResultAsync("/api/WarehouseToday/GetIntake")).Ok();
            board.GetProperty("countWaitReceive").GetInt32().Should().Be(1, "đơn mua trở lại Chờ nhận");
            (await PostJson(c, "/api/GoodsReceipt/Undo", new { listId = new[] { receipt } })).Fail();
        }

        [Fact]
        public async Task Prep_give_weigh_and_post_can_each_be_undone_until_a_next_step_exists()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var receipt = await ReceiveAsync(x, c, 100m);
            var order = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync());
            var grLine = await f.QueryAsync(db => db.GoodsReceiptLine.Where(l => l.GoodsReceiptId == receipt).Select(l => l.Id).SingleAsync());

            // Cân sau → hoàn tác cân → phiếu về Đang sơ chế.
            (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = order.Id, outputQuantity = 80m })).Ok();
            var unweigh = (await PostForm(c, "/api/PrepOrder/UndoWeigh", ("id", order.Id.ToString()))).Ok();
            unweigh.GetProperty("outputQuantity").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);

            // Nhập kho → hoàn tác nhập kho → tồn sơ chế về 0, tồn nhận trở lại 100 (Đang nhập), phiếu về Nháp.
            (await PostJson(c, "/api/PrepOrder/Post", new { id = order.Id, outputQuantity = 80m })).Ok();
            (await OnHandAsync(f, x.Prepped)).Should().Be(80m);
            var unpost = (await PostForm(c, "/api/PrepOrder/UndoPost", ("id", order.Id.ToString()))).Ok();
            unpost.GetProperty("status").GetString().Should().Be("Draft");
            (await OnHandAsync(f, x.Prepped)).Should().Be(0m);
            (await OnHandAsync(f, x.Chicken)).Should().Be(100m);

            // Đã cân → không gỡ giao; xóa số cân rồi gỡ giao → dòng về Chờ giao sơ chế (để lại).
            (await PostJson(c, "/api/PrepOrder/UndoGive", new { listId = new[] { grLine } })).Fail("đã cân");
            (await PostForm(c, "/api/PrepOrder/UndoWeigh", ("id", order.Id.ToString()))).Ok();
            (await PostJson(c, "/api/PrepOrder/UndoGive", new { listId = new[] { grLine } })).Ok();
            (await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync())).Status.Should().Be("Cancelled");
            var board = (await c.GetResultAsync("/api/WarehouseToday/GetIntake")).Ok();
            var row = board.GetProperty("listRow").EnumerateArray().Single(r => r.GetProperty("stage").GetString() == "WAIT_GIVE");
            row.GetProperty("held").GetBoolean().Should().BeTrue();

            // Bước sau đã có (xuất lô sơ chế) → không hoàn tác nhập kho.
            (await PostJson(c, "/api/PrepOrder/GiveLines", new { listGoodsReceiptLineId = new[] { grLine } })).Ok();
            var order2 = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync(p => p.Status == "Draft"));
            (await PostJson(c, "/api/PrepOrder/Post", new { id = order2.Id, outputQuantity = 80m })).Ok();
            var lot = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(m => m.IngredientId == x.Prepped && !m.IsDeleted));
            await f.SeedAsync(async db =>
            {
                var unit = (await db.InventoryTransaction.FirstAsync(t => t.MaterialLotId == lot.Id)).UnitId;
                db.InventoryTransaction.Add(new InventoryTransaction
                {
                    Id = Guid.NewGuid(), TransactionNumber = "XK-K3U", TransactionType = "ISSUE", TransactionDate = Today.AddHours(8), WarehouseId = x.Wh, IngredientId = x.Prepped,
                    MaterialLotId = lot.Id, UnitId = unit, QuantityOut = 1m, ReferenceType = "MaterialIssue", ReferenceId = Guid.NewGuid(), CreatedDate = DateTime.Now.AddSeconds(1),
                });
            });
            (await PostForm(c, "/api/PrepOrder/UndoPost", ("id", order2.Id.ToString()))).Fail("bước sau");
        }

        [Fact]
        public async Task Warehouse_status_answers_four_questions_and_direct_ledger_edits_are_admin_only()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            await ReceiveAsync(x, c, 100m);
            var order = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync());
            (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = order.Id, outputQuantity = 80m })).Ok();

            var status = (await c.GetResultAsync("/api/WarehouseToday/GetStatus")).Ok();
            status.GetProperty("listStuck").EnumerateArray().Should().Contain(i => i.GetProperty("title").GetString()!.StartsWith("Bếp đã cân, chưa nhập kho"));
            status.TryGetProperty("listExpiry", out _).Should().BeTrue();
            status.TryGetProperty("listMinStock", out _).Should().BeTrue();
            status.TryGetProperty("listWaste", out _).Should().BeTrue();

            using var wh = f.CreateAuthorizedClient(await UserAsync(f, "k3u.wh", "scm-today", "scm-inv-balance", "scm-inv-txn"));
            (await wh.GetAsync("/api/WarehouseToday/GetStatus")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            var adjust = await wh.PostAsync("/api/InventoryTransaction/Adjust", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["WarehouseId"] = x.Wh.ToString(), ["IngredientId"] = x.Chicken.ToString(), ["Quantity"] = "1", ["Reason"] = "Thử",
            }));
            adjust.StatusCode.Should().Be(HttpStatusCode.Forbidden, "sửa tồn chỉ qua Kiểm kê đột xuất");
            using var head = f.CreateAuthorizedClient(await UserAsync(f, "k3u.head", "scm-wh-status"));
            (await head.GetResultAsync("/api/WarehouseToday/GetStatus")).Ok();
        }
    }
}

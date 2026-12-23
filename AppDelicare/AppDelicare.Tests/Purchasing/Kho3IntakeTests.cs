using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// KHO-3.1 (D-182 a, c, g, h): chế độ FULL – lưu phiếu nhận tự giao sơ chế (bỏ tích = để lại, giao sau); bảng Kho hôm nay theo chặng; tab "Đang nhập – sơ chế"
    /// ở Tồn kho; nhập kho do Kho làm + người nhập ≠ người cân sau; hao hụt lệch TB → cân kiểm; tách hàng lỗi → sự cố NCC; hạn lô sau sơ chế; nhập kho hàng loạt.
    /// </summary>
    public class Kho3IntakeTests
    {
        private static readonly DateTime Today = new(2034, 9, 14);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private sealed record Ctx(InMemoryApiFactory F, Guid Wh, Guid Kg, Guid Sup, Guid Chicken, Guid Prepped, Guid PoLine, Guid PoLine2);

        private static async Task<Ctx> ArrangeAsync()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(7);
            f.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            f.Settings["BusinessRules:Prep:Mode"] = "FULL";
            f.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "0";
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), sup = Guid.NewGuid(), chicken = Guid.NewGuid(), prepped = Guid.NewGuid(), po = Guid.NewGuid(), line = Guid.NewGuid(), line2 = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K3", Name = "Kho mát K3", WarehouseType = "COLD", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-K3", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "SK3", Name = "NCC K3", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = chicken, Code = "GAK3", Name = "Gà K3", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, LotControl = true, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "GAK3-SC", Name = "Gà K3 (sơ chế)", BaseUnitId = kg, StorageType = "DRY", ProcessState = "PREPPED", SourceIngredientId = chicken, Status = "Active", KitchenHoldHours = 12, ShelfLifeDays = 1 });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-K3", PONo = "PO-K3", SupplierId = sup, OrderDate = Today.AddDays(-2), ExpectedDeliveryDate = Today.AddHours(9), Status = "Approved" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = line, PurchaseOrderId = po, IngredientId = chicken, Quantity = 100m, UnitId = kg, UomId = kg, UnitPrice = 70_000m, LineAmount = 7_000_000m, Amount = 7_000_000m });
                return Task.CompletedTask;
            });
            return new Ctx(f, wh, kg, sup, chicken, prepped, line, line2);
        }

        /// <summary>Người dùng không phải admin, có các quyền "màn:Edit|Add|View" đã cho.</summary>
        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string name, params string[] rights)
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

        private static async Task<Guid> ReceiveAsync(Ctx x, HttpClient c, decimal qty, bool? sendToPrep = null)
        {
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh,
                listLine = new object[] { new { ingredientId = x.Chicken, listPurchaseOrderLineId = new[] { x.PoLine }, receivedQuantity = qty, sendToPrep } },
            })).Ok();
            return await x.F.QueryAsync(db => db.GoodsReceipt.AsNoTracking().OrderByDescending(r => r.CreatedDate).Select(r => r.Id).FirstAsync());
        }

        [Fact]
        public async Task Receipt_auto_gives_prep_held_lines_wait_and_today_board_tracks_stages()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();

            var board = (await c.GetResultAsync("/api/WarehouseToday/GetIntake")).Ok();
            board.GetProperty("prepFull").GetBoolean().Should().BeTrue();
            board.GetProperty("countWaitReceive").GetInt32().Should().Be(1);
            board.GetProperty("listRow")[0].GetProperty("requiresPrep").GetBoolean().Should().BeTrue();

            // Bỏ tích giao sơ chế → để lại: không có phiếu sơ chế, dòng ở Chờ giao sơ chế (đánh dấu để lại).
            await ReceiveAsync(x, c, 40m, sendToPrep: false);
            (await f.QueryAsync(db => db.PrepOrder.CountAsync())).Should().Be(0, "Kho để lại – chưa giao");
            board = (await c.GetResultAsync("/api/WarehouseToday/GetIntake")).Ok();
            var held = board.GetProperty("listRow").EnumerateArray().Single(r => r.GetProperty("stage").GetString() == "WAIT_GIVE");
            held.GetProperty("held").GetBoolean().Should().BeTrue();
            held.GetProperty("stageName").GetString().Should().Be("Chờ giao sơ chế");

            // Tồn kho: hàng đã nhận chưa nhập kho sau sơ chế = Đang nhập – sơ chế, không khả dụng.
            var lots = await f.QueryAsync(db => InventoryLotRules.LoadAsync(db, Today, 7, x.Wh, x.Chicken, prepFull: true));
            lots.Should().OnlyContain(r => r.IsIntake && r.AvailableQuantity == 0m && r.IntakeQuantity == 40m && r.BlockReason == InventoryLotRules.IntakeBlockReason);

            // Giao sau bằng GiveLines → phiếu sơ chế Nháp; lần nhận thứ 2 (mặc định tích) tự giao, ghép cùng phiếu (chưa cân, trong 2 giờ).
            (await PostJson(c, "/api/PrepOrder/GiveLines", new { listGoodsReceiptLineId = new[] { held.GetProperty("goodsReceiptLineId").GetGuid() } })).Ok();
            await ReceiveAsync(x, c, 60m);
            var order = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync());
            order.InputQuantity.Should().Be(100m, "2 lần giao ghép 1 phiếu");

            board = (await c.GetResultAsync("/api/WarehouseToday/GetIntake")).Ok();
            board.GetProperty("countInPrep").GetInt32().Should().Be(2);
            board.GetProperty("countWaitReceive").GetInt32().Should().Be(0, "đã nhận đủ 100");

            // Cân sau → Chờ nhập kho (ghi người cân); phiếu đã cân không nhận thêm hàng.
            (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = order.Id, outputQuantity = 80m })).Ok();
            board = (await c.GetResultAsync("/api/WarehouseToday/GetIntake")).Ok();
            board.GetProperty("countWaitPost").GetInt32().Should().Be(2);

            var posted = (await PostJson(c, "/api/PrepOrder/PostMany", new { listId = new[] { order.Id } })).Ok();
            posted.GetProperty("posted").GetInt32().Should().Be(1);
            board = (await c.GetResultAsync("/api/WarehouseToday/GetIntake")).Ok();
            board.GetProperty("countPosted").GetInt32().Should().Be(2);
            var row = board.GetProperty("listRow")[0];
            row.GetProperty("labelPrinted").GetBoolean().Should().BeFalse("lô sau sơ chế chưa in tem");

            // Lô sau sơ chế: hạn = sớm hơn (hạn lô nhận, nhập kho + hạn dùng mã sơ chế 1 ngày – KitchenHoldHours chỉ cho kho bảo quản); NCC chính.
            var lot = await f.QueryAsync(db => db.MaterialLot.AsNoTracking().SingleAsync(m => m.IngredientId == x.Prepped));
            lot.ExpiryDate.Should().Be(Today.AddHours(7 + 24));
            lot.SupplierId.Should().Be(x.Sup);
        }

        [Fact]
        public async Task Post_is_warehouse_only_and_weigher_cannot_post_own_weighing()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var admin = f.CreateAuthorizedClient();
            await ReceiveAsync(x, admin, 100m);
            var orderId = await f.QueryAsync(db => db.PrepOrder.Select(p => p.Id).SingleAsync());

            using var kitchen = f.CreateAuthorizedClient(await UserAsync(f, "k3.prep", "scm-prep"));
            using var wh1 = f.CreateAuthorizedClient(await UserAsync(f, "k3.wh1", "scm-today", "scm-prep"));
            using var wh2 = f.CreateAuthorizedClient(await UserAsync(f, "k3.wh2", "scm-today"));

            (await PostJson(kitchen, "/api/PrepOrder/SetOutput", new { id = orderId, outputQuantity = 80m })).Ok();
            (await PostJson(kitchen, "/api/PrepOrder/Post", new { id = orderId })).Fail("do Kho làm");

            (await PostJson(wh1, "/api/PrepOrder/SetOutput", new { id = orderId, outputQuantity = 81m })).Ok();
            (await PostJson(wh1, "/api/PrepOrder/Post", new { id = orderId })).Fail("không được tự nhập kho");
            (await PostJson(wh2, "/api/PrepOrder/Post", new { id = orderId })).Ok();
        }

        [Fact]
        public async Task Warehouse_can_post_again_after_undoing_a_post_with_check_weight()
        {
            // KHO-3.5: Kho cân kiểm + nhập kho → Hoàn tác → Kho nhập kho lại được (số cân kiểm không biến Kho thành "người cân"); người cân vẫn bị chặn.
            var x = await ArrangeAsync();
            using var f = x.F;
            using var admin = f.CreateAuthorizedClient();
            await ReceiveAsync(x, admin, 100m);
            var orderId = await f.QueryAsync(db => db.PrepOrder.Select(p => p.Id).SingleAsync());
            using var kitchen = f.CreateAuthorizedClient(await UserAsync(f, "k35.prep", "scm-prep"));
            using var weigherWh = f.CreateAuthorizedClient(await UserAsync(f, "k35.whw", "scm-today", "scm-prep"));
            using var wh = f.CreateAuthorizedClient(await UserAsync(f, "k35.wh", "scm-today"));

            (await PostJson(weigherWh, "/api/PrepOrder/SetOutput", new { id = orderId, outputQuantity = 80m })).Ok();
            (await PostJson(wh, "/api/PrepOrder/Post", new { id = orderId, checkOutputQuantity = 79m })).Ok();
            (await wh.PostFormAsync("/api/PrepOrder/UndoPost", ("id", orderId))).Ok();
            (await PostJson(weigherWh, "/api/PrepOrder/Post", new { id = orderId })).Fail("không được tự nhập kho");
            (await PostJson(wh, "/api/PrepOrder/Post", new { id = orderId, checkOutputQuantity = 79m })).Ok();
        }

        [Fact]
        public async Task Waste_far_from_average_needs_check_weight_and_defect_split_opens_supplier_issue()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            // Lịch sử: 3 phiếu đã nhập kho hao hụt 10 %.
            await f.SeedAsync(db =>
            {
                for (int i = 1; i <= 3; i++)
                {
                    db.PrepOrder.Add(new PrepOrder
                    {
                        Id = Guid.NewGuid(), PrepOrderNumber = $"SC-K3-{i}", PrepDate = Today.AddDays(-i), WarehouseId = x.Wh, IngredientId = x.Chicken, PreppedIngredientId = x.Prepped,
                        Status = "Posted", Mode = "FULL", InputQuantity = 100m, OutputQuantity = 90m, WastePercent = 10m,
                    });
                }
                return Task.CompletedTask;
            });
            var receipt = await ReceiveAsync(x, c, 100m);
            var order = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync(p => p.Status == "Draft"));
            var lineId = await f.QueryAsync(db => db.PrepOrderLine.Where(l => l.PrepOrderId == order.Id).Select(l => l.Id).SingleAsync());

            // Tách 5 kg hàng lỗi: số giao còn 95, ghi sự cố NCC chất lượng.
            (await PostJson(c, "/api/PrepOrder/SplitDefect", new { })).Fail();
            var split = await LegacyResult.ReadAsync(await c.PostAsync("/api/PrepOrder/SplitDefect", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Id"] = order.Id.ToString(), ["PrepOrderLineId"] = lineId.ToString(), ["DefectQuantity"] = "5", ["Reason"] = "Gà dập",
            })));
            split.Ok().GetProperty("inputQuantity").GetDecimal().Should().Be(95m);
            (await f.QueryAsync(db => db.SupplierIssue.CountAsync(i => i.SupplierId == x.Sup && i.GoodsReceiptId == receipt))).Should().Be(1);

            // Hao hụt 40 % (TB 10 %) → hỏi cân kiểm; số cân kiểm thay số cân sau.
            (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = order.Id, outputQuantity = 57m })).Ok();
            (await PostJson(c, "/api/PrepOrder/Post", new { id = order.Id })).Fail("cân kiểm");
            (await PostJson(c, "/api/PrepOrder/Post", new { id = order.Id, checkOutputQuantity = 96m })).Fail("không vượt");
            var posted = (await PostJson(c, "/api/PrepOrder/Post", new { id = order.Id, checkOutputQuantity = 85m })).Ok();
            posted.GetProperty("outputQuantity").GetDecimal().Should().Be(85m);
            posted.GetProperty("status").GetString().Should().Be("Posted");
        }
            /// <summary>
        /// KHO-3 (D-182 b, r): hàng Đang nhập – sơ chế không vào dòng kiểm kê (xem riêng ListIntake, quét lô báo rõ); dưới ngưỡng an toàn tính tồn sơ chế
        /// quy về kg nhận (÷ (1 − hao hụt chuẩn)), hàng Đang nhập = "đang về" (không báo dưới mức).
        /// </summary>
        [Fact]
        public async Task Stock_count_skips_intake_and_min_stock_converts_prepped_and_counts_intake_as_incoming()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            await f.SeedAsync(async db =>
            {
                var root = await db.Ingredient.SingleAsync(i => i.Id == x.Chicken);
                root.MinimumStock = 50m;
                root.StandardWastePercent = 20m;
                await new InventoryLedgerService(db).PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-K3SC", WarehouseId = x.Wh, IngredientId = x.Prepped, UnitId = x.Kg, QuantityIn = 8m, UnitCost = 1000 });
            });
            await ReceiveAsync(x, c, 40m, sendToPrep: false);

            // Dưới ngưỡng an toàn: 8 kg sơ chế ÷ (1 − 20 %) = 10 kg nhận < 50; 40 kg Đang nhập = đang về – MH-1.1 (D-217 i): vẫn "Dưới ngưỡng an toàn", ghi đang về.
            var item = (await c.GetResultAsync("/api/InventoryBalance/GetBelowMin")).Ok().GetProperty("listItem").EnumerateArray().Single(i => i.GetProperty("ingredientId").GetGuid() == x.Chicken);
            item.GetProperty("mainQuantity").GetDecimal().Should().Be(10m, "dạng sơ chế quy về kg nhận");
            item.GetProperty("statusText").GetString().Should().Be(MinStockRules.StatusBelow);
            item.GetProperty("ordered").GetBoolean().Should().BeTrue();
            item.GetProperty("orderedDetail").GetString().Should().Contain("Đang nhập – sơ chế 40");

            // Kiểm kê: chỉ có dòng hàng sơ chế (8 kg); hàng Đang nhập ở ListIntake.
            var count = (await c.PostFormAsync("/api/StockCount/Create", ("WarehouseId", x.Wh), ("CountType", "ADHOC"))).Ok();
            var lines = count.GetProperty("listLine").EnumerateArray().ToList();
            lines.Should().ContainSingle().Which.GetProperty("ingredientId").GetGuid().Should().Be(x.Prepped);
            var intake = count.GetProperty("listIntake").EnumerateArray().ToList();
            intake.Should().ContainSingle();
            intake[0].GetProperty("intakeQuantity").GetDecimal().Should().Be(40m);

            // Quét / thêm dòng hàng Đang nhập vào phiếu kiểm → báo rõ, không ghi chênh lệch.
            Guid countId = count.GetProperty("stockCount").GetProperty("id").GetGuid();
            (await LegacyResult.ReadAsync(await c.PutAsJsonAsync("/api/StockCount/RecordCounts", new { id = countId, listLine = new[] { new { ingredientId = x.Chicken, physicalQuantity = 40m } } }))).Fail("Đang nhập – sơ chế");
        }
    }
}

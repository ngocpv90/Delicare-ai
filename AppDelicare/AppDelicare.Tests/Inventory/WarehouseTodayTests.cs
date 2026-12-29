using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// KHO-2.2 (D-164 c, h; D-165 b): Kho hôm nay – hàng đang sơ chế (FULL) bị trừ khỏi khả dụng / chặn xuất, không vào kiểm kê; chặng Sơ chế
    /// Đang sơ chế → quá giờ → Chờ nhận lại (Nhập Kho) → xong; "Việc cần làm" của màn = thẻ việc Kho của MyTask/GetMine (cùng hàm); Hàng về theo NCC;
    /// kiểm nhanh tạo phiếu đúng danh sách nguyên liệu.
    /// </summary>
    public class WarehouseTodayTests
    {
        private static readonly DateTime Today = new(2034, 9, 14);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private static async Task<LegacyResult> PostForm(HttpClient c, string url, IEnumerable<KeyValuePair<string, string>> form)
            => await LegacyResult.ReadAsync(await c.PostAsync(url, new FormUrlEncodedContent(form)));

        [Fact]
        public async Task Prep_goods_are_blocked_and_flow_through_today_stages_and_my_tasks()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(6);
            f.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            f.Settings["BusinessRules:Prep:Mode"] = "FULL";
            f.Settings["BusinessRules:Prep:OverdueHours"] = "4";
            f.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "0";
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), sup = Guid.NewGuid(), sup2 = Guid.NewGuid(), chicken = Guid.NewGuid(), prepped = Guid.NewGuid(), rice = Guid.NewGuid();
            Guid po = Guid.NewGuid(), line = Guid.NewGuid(), po2 = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K22", Name = "Kho mát 22", WarehouseType = "COLD", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-22", Name = "kg" });
                db.Supplier.AddRange(new Supplier { Id = sup, Code = "S22", Name = "NCC Gà 22", Status = "Active" }, new Supplier { Id = sup2, Code = "S22B", Name = "NCC Gạo 22", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = chicken, Code = "GA22", Name = "Gà ta 22", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, LotControl = true, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "GA22-SC", Name = "Gà ta 22 (sơ chế)", BaseUnitId = kg, StorageType = "DRY", ProcessState = "PREPPED", SourceIngredientId = chicken, Status = "Active", KitchenHoldHours = 12 });
                db.Ingredient.Add(new Ingredient { Id = rice, Code = "GAO22", Name = "Gạo 22", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, LotControl = true, Status = "Active", ProcessState = "RAW" });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-22A", PONo = "PO-22A", SupplierId = sup, OrderDate = Today.AddDays(-2), ExpectedDeliveryDate = Today.AddHours(5), Status = "Approved" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = line, PurchaseOrderId = po, IngredientId = chicken, Quantity = 50m, UnitId = kg, UomId = kg, UnitPrice = 70_000m, LineAmount = 3_500_000m, Amount = 3_500_000m });
                // NCC gạo hẹn 07:30 hôm nay – chưa giao.
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po2, PurchaseOrderNumber = "PO-22B", PONo = "PO-22B", SupplierId = sup2, OrderDate = Today.AddDays(-2), ExpectedDeliveryDate = Today.AddHours(7.5), Status = "Approved" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = Guid.NewGuid(), PurchaseOrderId = po2, IngredientId = rice, Quantity = 100m, UnitId = kg, UomId = kg, UnitPrice = 20_000m, LineAmount = 2_000_000m, Amount = 2_000_000m });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new { warehouseId = wh, listLine = new object[] { new { ingredientId = chicken, listPurchaseOrderLineId = new[] { line }, receivedQuantity = 50m } } })).Ok();
            var receipt = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().Where(r => r.PurchaseOrderId == po).SingleAsync());

            var today = (await c.GetResultAsync("/api/WarehouseToday/GetToday")).Ok();
            var recv = Stage(today, "RECEIVE");
            recv.GetProperty("total").GetInt32().Should().Be(2);
            recv.GetProperty("done").GetInt32().Should().Be(1, "NCC gà đã nhận đủ");
            recv.GetProperty("listItem")[0].GetProperty("actionCode").GetString().Should().Be("RECEIVE");

            // KHO-3 (D-182 c): FULL – nhập kho phiếu nhận tự giao sơ chế (không cần bấm Giao sơ chế).
            var order = await f.QueryAsync(db => db.PrepOrder.AsNoTracking().SingleAsync());
            // CreatedDate do DbContext ghi theo giờ máy thật – đưa về giờ giả lập của test (giao sơ chế 06:00).
            await f.SeedAsync(async db => { var o = await db.PrepOrder.SingleAsync(); o.CreatedDate = Today.AddHours(6); });

            // Đang sơ chế: hết khả dụng, chặn xuất, không vào kiểm kê.
            var rows = await f.QueryAsync(db => InventoryLotRules.LoadAsync(db, Today, 7, wh, chicken));
            rows.Should().NotBeEmpty();
            rows.Should().OnlyContain(r => r.BlockReason == InventoryLotRules.PrepBlockReason && r.InPrepQuantity == 50m && r.AvailableQuantity == 0m);
            var count = (await PostForm(c, "/api/StockCount/Create", [new("WarehouseId", wh.ToString()), new("CountType", "DAILY"), new("ListIngredientId", chicken.ToString())])).Ok();
            count.GetProperty("listLine").GetArrayLength().Should().Be(0, "hàng đang sơ chế không kiểm kê");

            var prep = Stage((await c.GetResultAsync("/api/WarehouseToday/GetToday")).Ok(), "PREP");
            prep.GetProperty("listItem")[0].GetProperty("tag").GetString().Should().Be("Đang sơ chế");

            // Quá Prep:OverdueHours → cảnh báo + thẻ việc.
            f.Clock.FixedNow = Today.AddHours(11);
            var late = (await c.GetResultAsync("/api/WarehouseToday/GetToday")).Ok();
            Stage(late, "PREP").GetProperty("listItem")[0].GetProperty("tag").GetString().Should().Be("Quá 4 giờ");
            late.GetProperty("listInPrep")[0].GetProperty("overdue").GetBoolean().Should().BeTrue();

            // Bếp cân → Chờ nhận lại, thẻ việc Nhập Kho ở cả Kho hôm nay và Việc của tôi (cùng hàm).
            (await PostJson(c, "/api/PrepOrder/SetOutput", new { id = order.Id, outputQuantity = 44m })).Ok();
            var back = (await c.GetResultAsync("/api/WarehouseToday/GetToday")).Ok();
            var item = Stage(back, "PREP").GetProperty("listItem")[0];
            item.GetProperty("tag").GetString().Should().Be("Chờ nhận lại");
            item.GetProperty("actionCode").GetString().Should().Be("PREP_POST");
            var now = back.GetProperty("listNow").EnumerateArray().Select(t => t.GetProperty("kind").GetString()).ToList();
            now.Should().Contain("WH_PREP_POST").And.Contain("WH_RECEIVE");
            var mine = (await c.GetResultAsync("/api/MyTask/GetMine")).Ok().GetProperty("listTask").EnumerateArray()
                .Where(t => t.GetProperty("source").GetString() == "WAREHOUSE" && t.GetProperty("kind").GetString()!.StartsWith("WH_")).Select(t => t.GetProperty("kind").GetString()).ToList();
            mine.Should().BeEquivalentTo(now, "Việc cần làm của Kho hôm nay = thẻ việc Kho của Việc của tôi");

            // KHT-FINAL (D-182 g): người kho không có quyền Sửa màn Sơ chế vẫn phải thấy việc nhập kho và làm được; Tổ sơ chế chỉ cân, không thấy thẻ nhập kho.
            Guid khoUser = await UserAsync(f, "kho22", "home", "scm-inv-balance", "scm-today", "scm-gr"), prepUser = await UserAsync(f, "soche22", "home", "scm-inv-balance", "scm-prep");
            using var kho = f.CreateAuthorizedClient(khoUser);
            using var kit = f.CreateAuthorizedClient(prepUser);
            (await KindsAsync(kho)).Should().Contain("WH_PREP_POST");
            (await KindsAsync(kit)).Should().NotContain("WH_PREP_POST");

            (await PostJson(kho, "/api/PrepOrder/Post", new { id = order.Id })).Ok();
            var done = Stage((await c.GetResultAsync("/api/WarehouseToday/GetToday")).Ok(), "PREP");
            done.GetProperty("done").GetInt32().Should().Be(1);
            done.GetProperty("total").GetInt32().Should().Be(1);

            // Kiểm nhanh: hàng sơ chế đã nhập Kho nằm trong danh sách chọn sẵn; phiếu chỉ gồm nguyên liệu gửi lên.
            var end = (await c.GetResultAsync("/api/WarehouseToday/GetToday?warehouseId=" + wh)).Ok();
            var quick = end.GetProperty("listQuickCount").EnumerateArray().Select(q => q.GetProperty("ingredientId").GetGuid()).ToList();
            quick.Should().Contain(prepped);
            var qc = (await PostForm(c, "/api/StockCount/Create", [new("WarehouseId", wh.ToString()), new("CountType", "DAILY"), .. quick.Select(q => new KeyValuePair<string, string>("ListIngredientId", q.ToString()))])).Ok();
            qc.GetProperty("listLine").EnumerateArray().Select(l => l.GetProperty("ingredientId").GetGuid()).Distinct().Should().BeEquivalentTo(quick);
        }

        private static async Task<List<string?>> KindsAsync(HttpClient c)
            => (await c.GetResultAsync("/api/MyTask/GetMine")).Ok().GetProperty("listTask").EnumerateArray().Select(t => t.GetProperty("kind").GetString()).ToList();

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string name, params string[] screens)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = name, IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "G-" + name, Code = "G-" + name });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                foreach (string link in screens.Select(s => "#/" + s))
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link);
                    if (menu == null)
                    {
                        db.ObjectMenu.Add(menu = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true });
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = true, AllowEdit = true });
                }
            });
            return user;
        }

        private static System.Text.Json.JsonElement Stage(System.Text.Json.JsonElement today, string code)
            => today.GetProperty("listStage").EnumerateArray().Single(s => s.GetProperty("code").GetString() == code);
    }
}

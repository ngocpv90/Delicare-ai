using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// KHO-4.6 (D-187): màn Tồn kho mới – giá trị tồn chỉ cho vai xem giá (quyền Xem `scm-supplier-material`, máy chủ trả null), trang chi tiết mặt hàng tồn
    /// (<c>InventoryBalance/GetItemOverview</c>: lô FEFO, đơn mua đang về, mức riêng kho / mức chung), mức tối thiểu chung của nguyên liệu khi kho không đặt mức riêng,
    /// NV kho (quyền Thêm Kiểm kê) lập yêu cầu mua Nháp – không gửi duyệt được.
    /// </summary>
    public class Kho46StockTests
    {
        private static readonly DateTime Today = new(2034, 12, 12);

        private sealed record Ctx(InMemoryApiFactory F, Guid Wh, Guid Wh2, Guid Unit, Guid Ing, Guid Po, Guid Warehouse, Guid Buyer, Guid Kitchen);

        /// <summary>Kho có mức riêng (min 50) + kho 2 không có mức riêng (nguyên liệu mức chung min 100 / an toàn 120); 2 lô ở kho 1 (1 quá hạn), 1 lô ở kho 2;
        /// đơn mua Đã duyệt còn 40 chưa nhận; 3 user không phải admin: NV kho (Xem tồn + Thêm kiểm kê), Thu mua (Xem tồn + Xem giá + Thêm Mua hàng), Bếp (Xem tồn).</summary>
        private static async Task<Ctx> ArrangeAsync()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            Guid wh = Guid.NewGuid(), wh2 = Guid.NewGuid(), unit = Guid.NewGuid(), ing = Guid.NewGuid(), sup = Guid.NewGuid(), po = Guid.NewGuid();
            Guid uWh = Guid.NewGuid(), uBuy = Guid.NewGuid(), uKit = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.AddRange(new Warehouse { Id = wh, Code = "K46", Name = "Kho hàng hóa K46", WarehouseType = "DRY", Status = "Active" },
                    new Warehouse { Id = wh2, Code = "K46-2", Name = "Kho đông K46", WarehouseType = "FROZEN", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = unit, Code = "KG-K46", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "NL-K46", Name = "Thịt K46", BaseUnitId = unit, IsExpiryManaged = true, Status = "Active", MinimumStock = 100, SafetyStock = 120 });
                db.InventoryPolicy.Add(new InventoryPolicy { Id = Guid.NewGuid(), IngredientId = ing, WarehouseId = wh, MinimumStock = 50, MaximumStock = 300, Status = "Active" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "S-K46", Name = "NCC K46", Status = "Active" });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-K46", PONo = "PO-K46", SupplierId = sup, OrderDate = Today.AddDays(-1), ExpectedDeliveryDate = Today.AddDays(1), Status = PurchaseOrderStatus.Approved });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = Guid.NewGuid(), PurchaseOrderId = po, IngredientId = ing, Quantity = 40, UnitId = unit, UomId = unit, UnitPrice = 1000, LineAmount = 40000, Amount = 40000 });
                var ledger = new InventoryLedgerService(db);
                async Task Lot(string no, Guid w, int expDays, decimal qty)
                {
                    var id = Guid.NewGuid();
                    db.MaterialLot.Add(new MaterialLot { Id = id, IngredientId = ing, LotNumber = no, LotNo = no, ExpiryDate = Today.AddDays(expDays), ReceivedDate = Today.AddDays(-3), QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 2000, SupplierId = sup });
                    await ledger.PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK-" + no, WarehouseId = w, IngredientId = ing, MaterialLotId = id, UnitId = unit, QuantityIn = qty, UnitCost = 2000 });
                }
                await Lot("K46-A", wh, 5, 30);
                await Lot("K46-B", wh, -1, 10);
                await Lot("K46-C", wh2, 9, 80);

                Guid gWh = Guid.NewGuid(), gBuy = Guid.NewGuid(), gKit = Guid.NewGuid(), parent = Guid.NewGuid();
                var menus = new Dictionary<string, Guid>();
                db.ObjectMenu.Add(new ObjectMenu { Id = parent, Name = "Kho K46", MetaLink = "#/group/k46", LevelShow = 1, OrderShow = 1, IsActive = true });
                foreach (var m in new[] { "scm-inv-balance", "scm-stockcount", "scm-purchase", "scm-supplier-material" })
                {
                    menus[m] = Guid.NewGuid();
                    db.ObjectMenu.Add(new ObjectMenu { Id = menus[m], Name = m, MetaLink = "#/" + m, ParentId = parent, LevelShow = 2, OrderShow = menus.Count, IsActive = true });
                }
                void Group(Guid g, Guid user, string code, params (string Menu, bool Add)[] perms)
                {
                    db.UserGroup.Add(new UserGroup { Id = g, Code = code, Name = code });
                    db.User.Add(new User { Id = user, UserName = code.ToLowerInvariant(), IsActive = true });
                    db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = g });
                    foreach (var (menu, add) in perms)
                    {
                        db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = g, ObjectMenuId = menus[menu], AllowAccess = true, AllowAdd = add, AllowEdit = add });
                    }
                }
                Group(gWh, uWh, "K46-WH", ("scm-inv-balance", false), ("scm-stockcount", true));
                Group(gBuy, uBuy, "K46-SCM", ("scm-inv-balance", false), ("scm-purchase", true), ("scm-supplier-material", false));
                Group(gKit, uKit, "K46-KIT", ("scm-inv-balance", false));
            });
            return new Ctx(f, wh, wh2, unit, ing, po, uWh, uBuy, uKit);
        }

        private static List<JsonElement> List(LegacyResult r)
        {
            r.Code.Should().Be(200, r.Message);
            return [.. r.ListData.EnumerateArray()];
        }

        private static JsonElement Row(List<JsonElement> rows, Guid wh) => rows.Single(r => r.GetProperty("warehouseId").GetGuid() == wh);

        [Fact]
        public async Task Stock_value_only_for_price_role_and_general_minimum_applies_when_warehouse_has_no_policy()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var wh = f.CreateAuthorizedClient(x.Warehouse);
            using var buy = f.CreateAuthorizedClient(x.Buyer);

            var mine = List(await wh.GetResultAsync($"/api/InventoryBalance/GetSummary?ingredientId={x.Ing}"));
            mine.Should().HaveCount(2);
            mine.Should().OnlyContain(r => r.GetProperty("stockValue").ValueKind == JsonValueKind.Null, "NV kho không có quyền xem giá → máy chủ không trả giá trị");
            var own = Row(mine, x.Wh);
            own.GetProperty("minimumStock").GetDecimal().Should().Be(50);
            own.GetProperty("minimumIsGeneral").GetBoolean().Should().BeFalse();
            own.GetProperty("usableQuantity").GetDecimal().Should().Be(30, "lô quá hạn bị chặn");
            own.GetProperty("level").GetString().Should().Be("critical");
            own.GetProperty("incomingQuantity").GetDecimal().Should().Be(40);
            var general = Row(mine, x.Wh2);
            general.GetProperty("minimumStock").GetDecimal().Should().Be(100, "kho không đặt mức riêng → mức chung của nguyên liệu");
            general.GetProperty("minimumIsGeneral").GetBoolean().Should().BeTrue();
            general.GetProperty("level").GetString().Should().Be("critical", "80 < 100");

            var priced = List(await buy.GetResultAsync($"/api/InventoryBalance/GetSummary?ingredientId={x.Ing}"));
            Row(priced, x.Wh).GetProperty("stockValue").GetDecimal().Should().Be(40 * 2000m);
            Row(priced, x.Wh2).GetProperty("stockValue").GetDecimal().Should().Be(80 * 2000m);
        }

        [Fact]
        public async Task Item_overview_returns_fefo_lots_incoming_po_and_policy_with_value_hidden_for_warehouse_staff()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var wh = f.CreateAuthorizedClient(x.Warehouse);
            using var buy = f.CreateAuthorizedClient(x.Buyer);

            var o = (await wh.GetResultAsync($"/api/InventoryBalance/GetItemOverview?id={x.Wh}_{x.Ing}")).Ok();
            o.GetProperty("canSeeValue").GetBoolean().Should().BeFalse();
            o.GetProperty("item").GetProperty("ingredientName").GetString().Should().Be("Thịt K46");
            var lots = o.GetProperty("listLot").EnumerateArray().ToList();
            lots.Select(l => l.GetProperty("lotNumber").GetString()).Should().BeEquivalentTo(["K46-A", "K46-B"], "chỉ lô của kho đang xem");
            lots.Should().OnlyContain(l => l.GetProperty("unitCost").ValueKind == JsonValueKind.Null, "không lộ đơn giá lô cho NV kho");
            var inc = o.GetProperty("listIncoming").EnumerateArray().Single();
            inc.GetProperty("purchaseOrderNumber").GetString().Should().Be("PO-K46");
            inc.GetProperty("remaining").GetDecimal().Should().Be(40);
            o.GetProperty("policyMinimumStock").GetDecimal().Should().Be(50);
            o.GetProperty("policyMaximumStock").GetDecimal().Should().Be(300);
            o.GetProperty("generalMinimumStock").GetDecimal().Should().Be(100);
            o.GetProperty("generalSafetyStock").GetDecimal().Should().Be(120);

            var ob = (await buy.GetResultAsync($"/api/InventoryBalance/GetItemOverview?id={x.Wh2}|{x.Ing}")).Ok();
            ob.GetProperty("canSeeValue").GetBoolean().Should().BeTrue();
            ob.GetProperty("item").GetProperty("stockValue").GetDecimal().Should().Be(80 * 2000m);
            ob.GetProperty("policyId").ValueKind.Should().Be(JsonValueKind.Null, "kho 2 chưa đặt mức riêng");

            (await wh.GetResultAsync($"/api/InventoryBalance/GetItemOverview?id={Guid.NewGuid()}_{x.Ing}")).Code.Should().NotBe(200);
            (await wh.GetResultAsync("/api/InventoryBalance/GetItemOverview?id=abc")).Code.Should().NotBe(200);
        }

        [Fact]
        public async Task Warehouse_staff_create_draft_purchase_request_only_buyer_can_submit_kitchen_is_forbidden()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var wh = f.CreateAuthorizedClient(x.Warehouse);
            using var kit = f.CreateAuthorizedClient(x.Kitchen);
            object Body(bool submit) => new { note = "[DEMO] Từ Tồn kho", submit, requiredDate = new DateTime(2099, 12, 31), listLine = new[] { new { ingredientId = x.Ing, quantity = 90m, unitId = x.Unit } } };
            // MH-1.1 (D-217 l3): thiếu ngày cần → từ chối, không rơi vào hôm nay.
            (await LegacyResult.ReadAsync(await wh.PostAsJsonAsync("/api/PurchaseRequest/Create", new { note = "[DEMO] Từ Tồn kho", submit = false, listLine = new[] { new { ingredientId = x.Ing, quantity = 90m, unitId = x.Unit } } })))
                .Fail("Chọn ngày cần hàng");

            var r = await LegacyResult.ReadAsync(await wh.PostAsJsonAsync("/api/PurchaseRequest/Create", Body(true)));
            r.Code.Should().Be(200, r.Message);
            var status = await f.QueryAsync(db => db.PurchaseRequest.AsNoTracking().Select(p => p.Status).SingleAsync());
            status.Should().Be(PurchaseRequestStatus.Draft, "NV kho chỉ lập yêu cầu mua Nháp chờ Mua hàng (D-180 i) – máy chủ bỏ cờ gửi duyệt");

            var below = (await wh.GetResultAsync("/api/InventoryBalance/GetBelowMin")).Ok();
            below.GetProperty("canCreatePurchaseRequest").GetBoolean().Should().BeTrue("Kho hôm nay dùng cùng quyền");

            var denied = await kit.PostAsJsonAsync("/api/PurchaseRequest/Create", Body(false));
            denied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }
}

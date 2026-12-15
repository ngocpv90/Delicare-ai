using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// KHO-3.6 (D-184 c, d, e, g): form nhận hàng không bỏ qua cân (FULL – dòng cần sơ chế chỉ có số phiếu giao NCC → từ chối có tên mặt hàng),
    /// không nhận hàng NCC thẳng vào kho bảo quản, người lập phiếu nhận không tự kết luận QA, Hoàn tác phiếu nhận hủy sự cố NCC do chính lần lưu tự lập.
    /// Áp cho cả <c>GoodsReceipt/CreateMany</c> (form + bot) và <c>GoodsReceipt/Create</c>.
    /// </summary>
    public class Kho36ReceivingGuardTests
    {
        private static readonly DateTime Today = new(2034, 10, 5);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private sealed record Ctx(InMemoryApiFactory F, Guid Wh, Guid Kitchen, Guid Chicken, Guid Rice, Guid ChickenLine, Guid RiceLine, Guid Po);

        private static async Task<Ctx> ArrangeAsync(string prepMode = "FULL", bool riceQc = false, bool adminSelfApprove = true, bool withPrepped = true)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(7);
            f.Settings["BusinessRules:GoodsReceiptAutoPostAfterQc"] = "true";
            f.Settings["BusinessRules:Qc:Mode"] = "GATE"; // QA-1.1 (D-190 k): kiểm hành vi cũ – QA chặn luồng (POST_REVIEW kiểm ở QcPostReviewQa11Tests)
            f.Settings["BusinessRules:Prep:Mode"] = prepMode;
            f.Settings["BusinessRules:Waste:ControlDaysPerWeek"] = "0";
            f.Settings["BusinessRules:Ui:UndoSeconds"] = "600";
            f.Settings["BusinessRules:ApprovalAdminSelfApproveAllowed"] = adminSelfApprove ? "true" : "false";
            Guid wh = Guid.NewGuid(), kitchen = Guid.NewGuid(), kg = Guid.NewGuid(), sup = Guid.NewGuid(), chicken = Guid.NewGuid(), rice = Guid.NewGuid(), po = Guid.NewGuid(), l1 = Guid.NewGuid(), l2 = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K36", Name = "Kho hàng hóa K36", WarehouseType = "DRY", Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = kitchen, Code = "K36-BQ", Name = "Kho bảo quản K36", WarehouseType = "KITCHEN", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-K36", Name = "kg" });
                db.Supplier.Add(new Supplier { Id = sup, Code = "SK36", Name = "NCC K36", Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = chicken, Code = "GAK36", Name = "Gà K36", BaseUnitId = kg, StorageType = "DRY", QcRequired = false, Status = "Active", ProcessState = "RAW", RequiresPrep = true });
                if (withPrepped)
                {
                    // FULL: "cần sơ chế" = có mã sơ chế tương ứng (InventoryLotRules.IntakeIngredientIdsAsync).
                    db.Ingredient.Add(new Ingredient { Id = Guid.NewGuid(), Code = "GAK36-SC", Name = "Gà K36 (sơ chế)", BaseUnitId = kg, ProcessState = "PREPPED", SourceIngredientId = chicken, Status = "Active" });
                }
                db.Ingredient.Add(new Ingredient { Id = rice, Code = "GAOK36", Name = "Gạo K36", BaseUnitId = kg, StorageType = "DRY", QcRequired = riceQc, Status = "Active", ProcessState = "RAW" });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, PurchaseOrderNumber = "PO-K36", PONo = "PO-K36", SupplierId = sup, OrderDate = Today.AddDays(-2), ExpectedDeliveryDate = Today.AddHours(6), Status = "Approved" });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = l1, PurchaseOrderId = po, IngredientId = chicken, Quantity = 100m, UnitId = kg, UomId = kg, UnitPrice = 70_000m, LineAmount = 7_000_000m, Amount = 7_000_000m });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = l2, PurchaseOrderId = po, IngredientId = rice, Quantity = 50m, UnitId = kg, UomId = kg, UnitPrice = 20_000m, LineAmount = 1_000_000m, Amount = 1_000_000m });
                return Task.CompletedTask;
            });
            return new Ctx(f, wh, kitchen, chicken, rice, l1, l2, po);
        }

        private static Task<int> ReceiptCountAsync(InMemoryApiFactory f) => f.QueryAsync(db => db.GoodsReceipt.CountAsync(r => r.Status != "Cancelled"));

        [Fact]
        public async Task Full_mode_rejects_prep_line_with_only_supplier_declared_quantity_and_names_the_item()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh, listLine = new object[]
                {
                    new { ingredientId = x.Chicken, listPurchaseOrderLineId = new[] { x.ChickenLine }, receivedQuantity = 0m, supplierDeclaredQuantity = 100m },
                    new { ingredientId = x.Rice, listPurchaseOrderLineId = new[] { x.RiceLine }, receivedQuantity = 50m, supplierDeclaredQuantity = 50m },
                },
            })).Fail("Chưa cân Gà K36");
            (await PostJson(c, "/api/GoodsReceipt/Create", new
            {
                purchaseOrderId = x.Po, warehouseId = x.Wh,
                listLine = new object[] { new { purchaseOrderLineId = x.ChickenLine, receivedQuantity = 0m, supplierDeclaredQuantity = 100m }, new { purchaseOrderLineId = x.RiceLine, receivedQuantity = 50m } },
            })).Fail("Chưa cân Gà K36");
            (await ReceiptCountAsync(f)).Should().Be(0);

            // Hàng đóng gói (không sơ chế) chỉ có số phiếu giao vẫn bỏ qua như trước; dòng cần sơ chế đã cân → lưu được.
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh, shortDecision = "TOP_UP", listLine = new object[]
                {
                    new { ingredientId = x.Chicken, listPurchaseOrderLineId = new[] { x.ChickenLine }, receivedQuantity = 98.5m, supplierDeclaredQuantity = 100m },
                    new { ingredientId = x.Rice, listPurchaseOrderLineId = new[] { x.RiceLine }, receivedQuantity = 0m, supplierDeclaredQuantity = 50m },
                },
            })).Ok();
            (await ReceiptCountAsync(f)).Should().Be(1);
        }

        [Fact]
        public async Task Full_mode_flag_without_prepped_item_is_not_treated_as_prep()
        {
            // KHO-3.5: cờ "Cần sơ chế" bật nhưng chưa có mã sơ chế → luồng FULL coi là hàng vào tồn thẳng; form nhận + chặn "chưa cân" theo cùng quy tắc.
            var x = await ArrangeAsync(withPrepped: false);
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            var bundle = (await c.GetResultAsync("/api/PurchaseOrder/GetReceivingBundle?keyword=PO-K36")).Ok();
            bundle.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == x.Chicken).GetProperty("requiresPrep").GetBoolean().Should().BeFalse();
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh, listLine = new object[]
                {
                    new { ingredientId = x.Chicken, listPurchaseOrderLineId = new[] { x.ChickenLine }, receivedQuantity = 0m, supplierDeclaredQuantity = 100m },
                    new { ingredientId = x.Rice, listPurchaseOrderLineId = new[] { x.RiceLine }, receivedQuantity = 50m, supplierDeclaredQuantity = 50m },
                },
            })).Ok();
        }

        [Fact]
        public async Task Measure_mode_keeps_previous_behaviour_for_declared_only_prep_line()
        {
            var x = await ArrangeAsync("MEASURE");
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh, shortDecision = "TOP_UP", listLine = new object[]
                {
                    new { ingredientId = x.Chicken, listPurchaseOrderLineId = new[] { x.ChickenLine }, receivedQuantity = 0m, supplierDeclaredQuantity = 100m },
                    new { ingredientId = x.Rice, listPurchaseOrderLineId = new[] { x.RiceLine }, receivedQuantity = 50m },
                },
            })).Ok();
        }

        [Fact]
        public async Task Supplier_goods_cannot_be_received_straight_into_the_kitchen_store()
        {
            var x = await ArrangeAsync();
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Kitchen, listLine = new object[] { new { ingredientId = x.Rice, listPurchaseOrderLineId = new[] { x.RiceLine }, receivedQuantity = 50m } },
            })).Fail("kho bảo quản");
            // Kho chung hợp lệ nhưng dòng chọn kho bảo quản → vẫn chặn.
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh, listLine = new object[] { new { ingredientId = x.Rice, listPurchaseOrderLineId = new[] { x.RiceLine }, receivedQuantity = 50m, warehouseId = x.Kitchen } },
            })).Fail("kho bảo quản");
            (await PostJson(c, "/api/GoodsReceipt/Create", new
            {
                purchaseOrderId = x.Po, warehouseId = x.Kitchen, listLine = new object[] { new { purchaseOrderLineId = x.RiceLine, receivedQuantity = 50m } },
            })).Fail("kho bảo quản");
            (await ReceiptCountAsync(f)).Should().Be(0);
        }

        [Fact]
        public async Task Receiver_cannot_conclude_qa_on_own_receipt_even_when_asked()
        {
            var x = await ArrangeAsync(riceQc: true, adminSelfApprove: false);
            using var f = x.F;
            using var c = f.CreateAuthorizedClient(); // quản trị viên – ApprovalAdminSelfApproveAllowed = false
            var r = (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh, conclude = true, shortDecision = "TOP_UP",
                listLine = new object[] { new { ingredientId = x.Rice, listPurchaseOrderLineId = new[] { x.RiceLine }, receivedQuantity = 50m, result = "DAT" } },
            })).Ok();
            r.GetProperty("listWarning").EnumerateArray().Select(w => w.GetString()).Should().Contain(w => w!.Contains("không tự kết luận QA"));
            (await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().SingleAsync())).Status.Should().Be("QCPending", "phiếu cần QA chờ QA, không tự Đạt");
        }

        [Fact]
        public async Task Undo_receipt_also_cancels_the_supplier_issue_that_this_save_created()
        {
            var x = await ArrangeAsync("MEASURE");
            using var f = x.F;
            using var c = f.CreateAuthorizedClient();
            (await PostJson(c, "/api/GoodsReceipt/CreateMany", new
            {
                warehouseId = x.Wh, shortDecision = "TOP_UP",
                listLine = new object[] { new { ingredientId = x.Rice, listPurchaseOrderLineId = new[] { x.RiceLine }, receivedQuantity = 30m } },
            })).Ok();
            var receipt = await f.QueryAsync(db => db.GoodsReceipt.AsNoTracking().Select(r => r.Id).SingleAsync());
            (await f.QueryAsync(db => db.SupplierIssue.CountAsync(s => !s.IsDeleted && s.IssueType == "SHORTAGE"))).Should().Be(1, "giao thiếu tự lập sự cố");

            (await PostJson(c, "/api/GoodsReceipt/Undo", new { listId = new[] { receipt } })).Ok();
            (await f.QueryAsync(db => db.SupplierIssue.CountAsync(s => !s.IsDeleted))).Should().Be(0, "sự cố do chính lần lưu tự lập bị hủy cùng phiếu");
        }
    }
}

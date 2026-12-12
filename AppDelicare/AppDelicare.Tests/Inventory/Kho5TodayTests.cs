using System.Net;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// KHO-5.2 (D-188 c, h, k, l): API đọc của màn "Việc kho hôm nay" một màn tab – GetSetup (cờ + bếp nhận lệch), GetKitchenOut (Xuất cho bếp theo ca:
    /// mẻ × nguyên liệu, ① kho bảo quản đã cấp, ② dòng phiếu Kho, bếp nhận, khóa nhóm ca cho PostShift), GetDone (việc đã làm trong ngày);
    /// quyền đọc theo mã màn của tab (Tổ sơ chế không xem Xuất cho bếp; NV kho bảo quản xem được).
    /// </summary>
    public class Kho5TodayTests
    {
        private static readonly DateTime Today = new(2034, 12, 8);

        private sealed record Ctx(Guid Main, Guid Kitchen, Guid Prepped, Guid Rice, Guid B1, Guid B2, Guid DraftIssue, Guid UWh, Guid UPrep, Guid UKs);

        private static async Task<Ctx> SeedAsync(InMemoryApiFactory f)
        {
            Guid main = Guid.NewGuid(), kitchen = Guid.NewGuid(), kg = Guid.NewGuid(), raw = Guid.NewGuid(), prepped = Guid.NewGuid(), rice = Guid.NewGuid();
            Guid dish = Guid.NewGuid(), shift1 = Guid.NewGuid(), shift2 = Guid.NewGuid(), plan = Guid.NewGuid(), o1 = Guid.NewGuid(), o2 = Guid.NewGuid(), o3 = Guid.NewGuid();
            Guid b1 = Guid.NewGuid(), b2 = Guid.NewGuid(), b3 = Guid.NewGuid(), draft = Guid.NewGuid(), issued = Guid.NewGuid(), lotP = Guid.NewGuid(), lotR = Guid.NewGuid();
            Guid uWh = Guid.NewGuid(), uPrep = Guid.NewGuid(), uKs = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = main, Code = "K5-HH", Name = "Kho hàng hóa K5", WarehouseType = "DRY", Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = kitchen, Code = "K5-BQ", Name = "Kho bảo quản K5", WarehouseType = "KITCHEN", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-K5", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = raw, Code = "GA-K5", Name = "Gà K5", BaseUnitId = kg, ProcessState = "RAW", RequiresPrep = true, Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "GA-K5-SC", Name = "Gà K5 (sơ chế)", BaseUnitId = kg, ProcessState = "PREPPED", SourceIngredientId = raw, Status = "Active" });
                db.Ingredient.Add(new Ingredient { Id = rice, Code = "GAO-K5", Name = "Gạo K5", BaseUnitId = kg, ProcessState = "RAW", Status = "Active" });
                db.MaterialLot.Add(new MaterialLot { Id = lotP, IngredientId = prepped, LotNumber = "LO-K5-SC", LotNo = "LO-K5-SC", ExpiryDate = Today.AddDays(1), Status = "Available" });
                db.MaterialLot.Add(new MaterialLot { Id = lotR, IngredientId = rice, LotNumber = "LO-K5-GAO", LotNo = "LO-K5-GAO", ExpiryDate = Today.AddDays(90), Status = "Available" });
                db.Dish.Add(new Dish { Id = dish, Code = "MON-K5", Name = "Gà kho K5" });
                db.Shift.Add(new Shift { Id = shift1, Code = "CA1-K5", Name = "Ca 1", StartTime = new TimeSpan(6, 0, 0), Status = "Active" });
                db.Shift.Add(new Shift { Id = shift2, Code = "CA2-K5", Name = "Ca 2", StartTime = new TimeSpan(12, 0, 0), Status = "Active" });
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, PlanNumber = "KH-K5", PlanNo = "KH-K5", PlanDate = Today, Status = "Released" });
                db.ProductionOrder.Add(new ProductionOrder { Id = o1, ProductionOrderNumber = "LSX-K5-1", ProductionPlanId = plan, DishId = dish, RecipeId = Guid.NewGuid(), ShiftId = shift1, PlannedQty = 100, PlannedStartDate = Today, Status = "Released" });
                db.ProductionOrder.Add(new ProductionOrder { Id = o2, ProductionOrderNumber = "LSX-K5-2", ProductionPlanId = plan, DishId = dish, RecipeId = Guid.NewGuid(), ShiftId = shift1, PlannedQty = 100, PlannedStartDate = Today, Status = "InProgress" });
                db.ProductionOrder.Add(new ProductionOrder { Id = o3, ProductionOrderNumber = "LSX-K5-3", ProductionPlanId = plan, DishId = dish, RecipeId = Guid.NewGuid(), ShiftId = shift2, PlannedQty = 50, PlannedStartDate = Today, Status = "Released" });
                db.ProductionBatch.Add(new ProductionBatch { Id = b1, BatchNumber = "ME-K5-1", ProductionOrderId = o1, DishId = dish, RecipeId = Guid.NewGuid(), Status = ProductionBatchStatus.Planned, StartDate = Today.AddHours(8), PlannedQuantity = 100 });
                db.ProductionBatch.Add(new ProductionBatch { Id = b2, BatchNumber = "ME-K5-2", ProductionOrderId = o2, DishId = dish, RecipeId = Guid.NewGuid(), Status = ProductionBatchStatus.Cooking, StartDate = Today.AddHours(7), PlannedQuantity = 100 });
                db.ProductionBatch.Add(new ProductionBatch { Id = b3, BatchNumber = "ME-K5-3", ProductionOrderId = o3, DishId = dish, RecipeId = Guid.NewGuid(), Status = ProductionBatchStatus.Planned, StartDate = Today.AddHours(13), PlannedQuantity = 50 });
                // ② Phiếu xuất ca Nháp (lệnh 1) + phiếu đã ghi sổ, bếp cân nhận lệch 10 % (lệnh 2) + phiếu Nháp ca 2 (lệnh 3).
                db.MaterialIssue.Add(new MaterialIssue { Id = draft, IssueNumber = "PX-K5-1", ProductionOrderId = o1, WarehouseId = main, IssueDate = Today, Status = MaterialIssueStatus.Draft, IssueKind = MaterialIssueKind.Shift, ShiftCode = "CA1-K5", ProductionPlanId = plan });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = draft, IngredientId = prepped, Quantity = 5m, UnitId = kg, UomId = kg, MaterialLotId = lotP });
                db.MaterialIssue.Add(new MaterialIssue { Id = issued, IssueNumber = "PX-K5-2", ProductionOrderId = o2, WarehouseId = main, IssueDate = Today, Status = MaterialIssueStatus.Issued, IssueKind = MaterialIssueKind.Shift, ShiftCode = "CA1-K5", ProductionPlanId = plan });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = issued, IngredientId = rice, Quantity = 10m, UnitId = kg, UomId = kg, MaterialLotId = lotR, LotConfirmed = true, ReceivedQuantity = 9m });
                var i3 = Guid.NewGuid();
                db.MaterialIssue.Add(new MaterialIssue { Id = i3, IssueNumber = "PX-K5-3", ProductionOrderId = o3, WarehouseId = main, IssueDate = Today, Status = MaterialIssueStatus.Draft, IssueKind = MaterialIssueKind.Shift, ShiftCode = "CA2-K5", ProductionPlanId = plan });
                db.MaterialIssueLine.Add(new MaterialIssueLine { Id = Guid.NewGuid(), MaterialIssueId = i3, IngredientId = rice, Quantity = 4m, UnitId = kg, UomId = kg, MaterialLotId = lotR });
                // ① Kho bảo quản đã cấp 2 kg sơ chế cho mẻ 1 + bút toán ghi sổ phiếu đã xuất (Đã xong).
                db.InventoryTransaction.Add(new InventoryTransaction { Id = Guid.NewGuid(), TransactionNumber = "XBQ-K5", TransactionType = "ISSUE", WarehouseId = kitchen, IngredientId = prepped, MaterialLotId = lotP, UnitId = kg, UomId = kg, QuantityOut = 2m, Quantity = -2m, ReferenceType = InventoryReferenceType.KitchenSupply, ReferenceId = b1, TransactionDate = Today.AddHours(6), CreatedDate = Today.AddHours(6), CreatedBy = uKs });
                db.InventoryTransaction.Add(new InventoryTransaction { Id = Guid.NewGuid(), TransactionNumber = "XK-K5", TransactionType = "ISSUE", WarehouseId = main, IngredientId = rice, MaterialLotId = lotR, UnitId = kg, UomId = kg, QuantityOut = 10m, Quantity = -10m, ReferenceType = InventoryReferenceType.MaterialIssue, ReferenceId = issued, TransactionDate = Today.AddHours(6.5), CreatedDate = Today.AddHours(6.5), CreatedBy = uWh });

                Guid gWh = Guid.NewGuid(), gPrep = Guid.NewGuid(), gKs = Guid.NewGuid(), parent = Guid.NewGuid();
                var menus = new Dictionary<string, Guid>();
                db.ObjectMenu.Add(new ObjectMenu { Id = parent, Name = "Kho K5", MetaLink = "#/group/k5", LevelShow = 1, OrderShow = 1, IsActive = true });
                foreach (var m in new[] { "scm-today", "scm-prep", "scm-kstore", "scm-issue" })
                {
                    menus[m] = Guid.NewGuid();
                    db.ObjectMenu.Add(new ObjectMenu { Id = menus[m], Name = m, MetaLink = "#/" + m, ParentId = parent, LevelShow = 2, OrderShow = menus.Count, IsActive = true });
                }
                void Group(Guid g, Guid user, string code, params (string Menu, bool Edit)[] perms)
                {
                    db.UserGroup.Add(new UserGroup { Id = g, Code = code, Name = code });
                    db.User.Add(new User { Id = user, UserName = code.ToLowerInvariant(), IsActive = true });
                    db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = g });
                    foreach (var (menu, edit) in perms)
                    {
                        db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = g, ObjectMenuId = menus[menu], AllowAccess = true, AllowAdd = edit, AllowEdit = edit });
                    }
                }
                Group(gWh, uWh, "K5-WH", ("scm-today", true), ("scm-issue", true), ("scm-prep", false));
                Group(gPrep, uPrep, "K5-PREP", ("scm-prep", true));
                Group(gKs, uKs, "K5-KS", ("scm-kstore", true));
                await Task.CompletedTask;
            });
            return new Ctx(main, kitchen, prepped, rice, b1, b2, draft, uWh, uPrep, uKs);
        }

        private static List<System.Text.Json.JsonElement> List(LegacyResult r)
        {
            r.Code.Should().Be(200, r.Message);
            return [.. r.ListData.EnumerateArray()];
        }

        [Fact]
        public async Task Setup_flags_and_kitchen_deviation_count()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            f.Settings["BusinessRules:Prep:Mode"] = "MEASURE";
            f.Settings["BusinessRules:KitchenStore:Enabled"] = "true";
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(x.UPrep);
            var s = (await c.GetResultAsync("/api/WarehouseToday/GetSetup")).Ok();
            s.GetProperty("prepMode").GetString().Should().Be("MEASURE");
            s.GetProperty("hasKitchenStore").GetBoolean().Should().BeTrue();
            s.GetProperty("kitchenStoreEnabled").GetBoolean().Should().BeTrue();
            s.GetProperty("kitchenDeviationCount").GetInt32().Should().Be(1, "bếp nhận 9 / 10 kg – lệch 10 % > 2 %");
        }

        [Fact]
        public async Task Kitchen_out_by_shift_joins_supply_issue_and_received_and_post_tag()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var x = await SeedAsync(f);
            using var wh = f.CreateAuthorizedClient(x.UWh);
            var d = (await wh.GetResultAsync("/api/WarehouseToday/GetKitchenOut")).Ok();
            d.GetProperty("shiftCode").GetString().Should().Be("CA1-K5", "mặc định ca đầu còn dòng Nháp");
            d.GetProperty("listShift").EnumerateArray().Select(s => s.GetProperty("shiftName").GetString()).Should().Equal("Ca 1", "Ca 2");
            d.GetProperty("canPost").GetBoolean().Should().BeTrue();
            d.GetProperty("canSupply").GetBoolean().Should().BeFalse();
            var batches = d.GetProperty("listBatch").EnumerateArray().ToList();
            batches.Select(b => b.GetProperty("batchNumber").GetString()).Should().Equal("ME-K5-2", "ME-K5-1"); // theo giờ bắt đầu

            var l1 = batches[1].GetProperty("listLine").EnumerateArray().Single();
            l1.GetProperty("suppliedQuantity").GetDecimal().Should().Be(2m);
            l1.GetProperty("issueQuantity").GetDecimal().Should().Be(5m);
            l1.GetProperty("needQuantity").GetDecimal().Should().Be(7m);
            l1.GetProperty("issueStatus").GetString().Should().Be(MaterialIssueStatus.Draft);
            l1.GetProperty("lotNumber").GetString().Should().Be("LO-K5-SC");
            l1.GetProperty("lotConfirmed").GetBoolean().Should().BeFalse();

            var l2 = batches[0].GetProperty("listLine").EnumerateArray().Single();
            l2.GetProperty("issueStatus").GetString().Should().Be(MaterialIssueStatus.Issued);
            l2.GetProperty("receivedQuantity").GetDecimal().Should().Be(9m);
            l2.GetProperty("deviationPercent").GetDecimal().Should().Be(-10m);
            l2.GetProperty("deviation").GetBoolean().Should().BeTrue();

            var post = d.GetProperty("listPost").EnumerateArray().Single();
            post.GetProperty("tag").GetString().Should().Be("[XUAT_CA:KH-K5|CA1-K5]");
            post.GetProperty("draftCount").GetInt32().Should().Be(1);
            post.GetProperty("unconfirmedLineCount").GetInt32().Should().Be(1);

            var ca2 = (await wh.GetResultAsync("/api/WarehouseToday/GetKitchenOut?shiftCode=CA2-K5")).Ok();
            ca2.GetProperty("listBatch").EnumerateArray().Single().GetProperty("batchNumber").GetString().Should().Be("ME-K5-3");

            // Quyền: NV kho bảo quản (scm-kstore) xem được + được cấp; Tổ sơ chế (chỉ scm-prep) không xem Xuất cho bếp.
            using var ks = f.CreateAuthorizedClient(x.UKs);
            (await ks.GetResultAsync("/api/WarehouseToday/GetKitchenOut")).Ok().GetProperty("canSupply").GetBoolean().Should().BeTrue();
            using var prep = f.CreateAuthorizedClient(x.UPrep);
            (await prep.GetAsync("/api/WarehouseToday/GetKitchenOut")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Done_lists_today_work_with_who()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var x = await SeedAsync(f);
            using var ks = f.CreateAuthorizedClient(x.UKs);
            var rows = List(await ks.GetResultAsync("/api/WarehouseToday/GetDone"));
            rows.Select(r => r.GetProperty("kind").GetString()).Should().Equal("ISSUE", "SUPPLY"); // mới nhất trước
            rows[0].GetProperty("title").GetString().Should().Contain("PX-K5-2");
            rows[0].GetProperty("byName").GetString().Should().Contain("k5-wh");
            rows[1].GetProperty("title").GetString().Should().Contain("ME-K5-1");
            rows[1].GetProperty("kitchenStore").GetBoolean().Should().BeTrue();
            List(await ks.GetResultAsync("/api/WarehouseToday/GetDone?date=" + Today.AddDays(-1).ToString("yyyy-MM-dd"))).Should().BeEmpty();
        }
    }
}

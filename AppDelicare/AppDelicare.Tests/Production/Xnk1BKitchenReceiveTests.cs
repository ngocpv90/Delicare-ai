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

namespace AppDelicare.Tests.Production
{
    /// <summary>
    /// XNK-1.3 / 1.4 (làn B – D-218 g, h, i, j, k): bếp nhận một lần cho cả ca, kho xử lý lệch (Kho xuất sai / Hao hụt), hủy phiếu đã xuất, xuất thêm.
    /// Đồng hồ 20/12/2026 10:00, nấu 21/12 ca Trưa. Thịt kho 100 suất: thịt 10 kg (giữ chỗ khi phát hành). Lô thịt L1 8 kg (hạn gần) + L2 20 kg, muối S1 10 kg; đơn giá 1.000.
    /// Phiếu xuất của lệnh: thịt 10 kg (FEFO: L1 8 + L2 2) + muối 1 kg, ghi sổ bởi tài khoản quản trị. Hàng tươi không bắt quét (trừ test tách phiếu).
    /// </summary>
    public class Xnk1BKitchenReceiveTests
    {
        private static readonly DateTime Today = new(2026, 12, 20);
        private static readonly DateTime Day = Today.AddDays(1);

        private sealed record Ctx(InMemoryApiFactory F, Guid Warehouse, Guid Meat, Guid Salt, Guid Kg, Guid L1, Guid L2, Guid Order, Guid Batch, string BatchNumber, string Shift);

        private static InMemoryApiFactory New(bool scanFresh = false)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(10);
            f.Settings["BusinessRules:BatchAutoPass"] = "false";
            f.Settings["BusinessRules:PackingAutoGenerateOnPass"] = "false";
            f.Settings["BusinessRules:ProductionAutoDraftIssueOnRelease"] = "false";
            f.Settings["BusinessRules:Issue:RequireScanFresh"] = scanFresh ? "true" : "false";
            return f;
        }

        private static async Task<Ctx> SeedAsync(InMemoryApiFactory f, string code)
        {
            Guid shift = Guid.NewGuid(), line = Guid.NewGuid(), warehouse = Guid.NewGuid(), kg = Guid.NewGuid(), meat = Guid.NewGuid(), salt = Guid.NewGuid();
            Guid dish = Guid.NewGuid(), plan = Guid.NewGuid(), customer = Guid.NewGuid(), location = Guid.NewGuid(), menu = Guid.NewGuid(), order = Guid.NewGuid();
            Guid l1 = Guid.NewGuid(), l2 = Guid.NewGuid(), s1 = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Shift.Add(new Shift { Id = shift, Code = "TR" + code, Name = "Trưa " + code, StartTime = new TimeSpan(10, 30, 0), EndTime = new TimeSpan(13, 30, 0), Status = "Active" });
                db.ProductionLine.Add(new ProductionLine { Id = line, Code = "DC-" + code, Name = "Bếp nóng " + code, CapacityMealPerBatch = 100, MinutesPerBatch = 60, Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = warehouse, Code = code, Name = "Kho mát " + code, Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-" + code, Name = "kg", DecimalPrecision = 3 });
                db.Ingredient.AddRange(
                    new Ingredient { Id = meat, Code = "THIT-" + code, Name = "Thịt " + code, BaseUnitId = kg, StorageType = "CHILLED" },
                    new Ingredient { Id = salt, Code = "MUOI-" + code, Name = "Muối " + code, BaseUnitId = kg });
                db.Dish.Add(new Dish { Id = dish, Code = "TK-" + code, Name = "Thịt kho " + code, Status = "Active" });
                db.Recipe.Add(new Recipe
                {
                    Id = Guid.NewGuid(), DishId = dish, VersionNo = 1, VersionCode = "v1", Status = "Locked", LockedAt = Today.AddDays(-5), IsActive = true, StandardOutputQty = 100,
                    SnapshotJson = $"[{{\"IngredientId\":\"{meat}\",\"Quantity\":10,\"UnitId\":\"{kg}\",\"WastePercent\":0,\"SequenceNo\":1}},{{\"IngredientId\":\"{salt}\",\"Quantity\":1,\"UnitId\":\"{kg}\",\"WastePercent\":0,\"SequenceNo\":2}}]",
                });
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, PlanNumber = "KH-" + code, PlanNo = "KH-" + code, ProductionDate = Day, PlanDate = Today, Status = "Draft" });
                db.ProductionPlanLine.Add(new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = plan, DishId = dish, PlannedQuantity = 100, PlannedQty = 100, Status = "Draft" });
                db.Customer.Add(new Customer { Id = customer, Code = "KH-" + code, Name = "[DEMO] Khách " + code, CIF = "C" + code, CustomerType = "FACTORY", DisplayName = "Khách " + code, Status = "Active" });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = location, CustomerId = customer, Code = "DG-" + code, Name = "Điểm giao " + code, DeliveryWindowFrom = new TimeSpan(11, 30, 0) });
                db.Order.Add(new Order { Id = order, OrderNumber = "PH-" + code, OrderNo = "PH-" + code, CustomerId = customer, DeliveryLocationId = location, OrderDate = Today, MealDate = Day, DeliveryDate = Day, Status = "Locked" });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "TD-" + code, Name = "Thực đơn " + code, VersionNo = 1, Status = "Published", EffectiveFrom = Today.AddDays(-30) });
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = "TRUA", DayOfWeek = 1, SequenceNo = 1 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = menu, MealType = "TRUA", ShiftId = shift, Quantity = 100 });
                var ledger = new InventoryLedgerService(db);
                foreach (var (name, ingredient, qty, id) in new[] { ("L1", meat, 8m, l1), ("L2", meat, 20m, l2), ("S1", salt, 10m, s1) })
                {
                    db.MaterialLot.Add(new MaterialLot
                    {
                        Id = id, IngredientId = ingredient, LotNumber = name + "-" + code, LotNo = name + "-" + code, ExpiryDate = Day.AddDays(name == "L1" ? 1 : 9),
                        ReceivedDate = Today.AddDays(-3), QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 1000,
                    });
                    await ledger.PostAsync(new InventoryPostRequest
                    {
                        TransactionType = "RECEIPT", TransactionNumber = "NK-" + name + code, WarehouseId = warehouse, IngredientId = ingredient, MaterialLotId = id, UnitId = kg, QuantityIn = qty, UnitCost = 1000,
                    });
                }
            });
            using var c = f.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/ProductionPlan/Approve", ("Id", plan))).Ok();
            var detail = (await c.PostFormAsync("/api/ProductionPlan/Release", ("Id", plan), ("ShiftId", shift), ("ProductionLineId", line))).Ok();
            var batch = detail.GetProperty("listBatch").EnumerateArray().Single();
            Guid batchId = batch.GetProperty("id").GetGuid();
            Guid orderId = await f.QueryAsync(db => db.ProductionBatch.Where(b => b.Id == batchId).Select(b => b.ProductionOrderId).SingleAsync());
            return new Ctx(f, warehouse, meat, salt, kg, l1, l2, orderId, batchId, batch.GetProperty("batchNumber").GetString()!, "TR" + code);
        }

        /// <summary>Phiếu xuất của lệnh (ghi sổ ngay) – thịt + muối.</summary>
        private static async Task<Guid> PostIssueAsync(Ctx x, HttpClient c, decimal meat = 10m, decimal salt = 1m)
        {
            var lines = new List<object>();
            if (meat > 0) lines.Add(new { ingredientId = x.Meat, quantity = meat, unitId = x.Kg });
            if (salt > 0) lines.Add(new { ingredientId = x.Salt, quantity = salt, unitId = x.Kg });
            var created = (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/MaterialIssue/Create", new { warehouseId = x.Warehouse, productionOrderId = x.Order, listLine = lines }))).Ok();
            Guid id = created.GetProperty("materialIssue").GetProperty("id").GetGuid();
            // Như phiếu xuất ca hệ thống lập khi phát hành lệnh (IssueKind SHIFT + ca + kế hoạch) – tính cho mọi mẻ của lệnh.
            await x.F.SeedAsync(async db =>
            {
                var issue = await db.MaterialIssue.SingleAsync(i => i.Id == id);
                var order = await db.ProductionOrder.AsNoTracking().SingleAsync(o => o.Id == x.Order);
                (issue.IssueKind, issue.ShiftCode, issue.ProductionPlanId) = (MaterialIssueKind.Shift, x.Shift, order.ProductionPlanId);
            });
            (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", id))).Ok();
            return id;
        }

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string fullName, params (string Group, string[] View, string[] Edit)[] groups)
        {
            Guid userId = Guid.NewGuid(), person = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Person.Add(new Person { Id = person, FullName = fullName });
                db.User.Add(new User { Id = userId, UserName = "xb-" + userId.ToString("N")[..6], PersonId = person, IsActive = true });
                foreach (var (groupName, view, edit) in groups)
                {
                    Guid group = Guid.NewGuid();
                    db.UserGroup.Add(new UserGroup { Id = group, Name = groupName });
                    db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = group });
                    foreach (var (screen, canEdit) in view.Select(s => (s, false)).Concat(edit.Select(s => (s, true))))
                    {
                        string link = "#/" + screen;
                        var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(m => m.MetaLink == link);
                        if (menu == null)
                        {
                            menu = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                            db.ObjectMenu.Add(menu);
                        }
                        db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowEdit = canEdit });
                    }
                }
            });
            return userId;
        }

        private static Task<Guid> CookAsync(InMemoryApiFactory f, string name = "Lê Thị Hoa")
            => UserAsync(f, name, ("Nhân viên bếp", ["prod-kitchen-today", "prod-batch", "home"], ["prod-kitchen-today", "prod-batch"]));

        private static Task<Guid> StorekeeperAsync(InMemoryApiFactory f)
            => UserAsync(f, "Phạm Văn Hải", ("Nhân viên kho", ["scm-issue", "scm-today", "home"], ["scm-issue"]));

        private static Task<LegacyResult> Receive(HttpClient c, Ctx x, IEnumerable<Guid>? issues = null, params (Guid Line, decimal Qty)[] lines)
            => c.PostAsJsonAsync("/api/MaterialIssue/KitchenReceiveShift", new
            {
                date = Day, shiftCode = x.Shift, listMaterialIssueId = (issues ?? []).ToArray(),
                listLine = lines.Select(l => new { materialIssueLineId = l.Line, receivedQuantity = l.Qty }).ToArray(),
            }).ContinueWith(t => LegacyResult.ReadAsync(t.Result)).Unwrap();

        private static async Task<JsonElement> ShiftAsync(HttpClient c, Ctx x)
            => (await c.GetResultAsync($"/api/MaterialIssue/GetKitchenShifts?date={Day:yyyy-MM-dd}")).ListData.EnumerateArray().Single(s => s.GetProperty("shiftCode").GetString() == x.Shift);

        private static Task<List<MaterialIssueLine>> LinesAsync(Ctx x, Guid issue)
            => x.F.QueryAsync(db => db.MaterialIssueLine.AsNoTracking().Where(l => l.MaterialIssueId == issue && !l.IsDeleted).ToListAsync());

        private static Task<decimal> OnHandAsync(Ctx x, Guid lot)
            => x.F.QueryAsync(db => db.InventoryBalance.AsNoTracking().Where(b => b.MaterialLotId == lot && b.WarehouseId == x.Warehouse).SumAsync(b => b.OnHandQuantity));

        // ================================================================== XNK-1.3

        [Fact]
        public async Task Kitchen_receives_whole_shift_once_with_prefilled_numbers_actor_and_second_click_is_told_already_received()
        {
            using var f = New();
            var x = await SeedAsync(f, "B1");
            using var admin = f.CreateAuthorizedClient();
            Guid issue = await PostIssueAsync(x, admin);
            Guid cookId = await CookAsync(f);
            using var cook = f.CreateAuthorizedClient(cookId);

            var shift = await ShiftAsync(cook, x);
            shift.GetProperty("canReceive").GetBoolean().Should().BeTrue();
            shift.GetProperty("shiftName").GetString().Should().Be("Trưa B1");
            var pending = shift.GetProperty("listPending").EnumerateArray().Single();
            pending.GetProperty("materialIssueId").GetGuid().Should().Be(issue);
            pending.GetProperty("issuedBy").GetProperty("date").ValueKind.Should().Be(JsonValueKind.String, "người xuất + giờ ghi sổ (D-218 i)");
            pending.GetProperty("kitchenReceivedBy").ValueKind.Should().Be(JsonValueKind.Null);
            pending.GetProperty("listLine").EnumerateArray().Sum(l => l.GetProperty("issuedQuantity").GetDecimal()).Should().Be(11m);

            // Một nút cho cả ca, không sửa dòng nào → số nhận = số kho xuất.
            var ok = await Receive(cook, x, [issue]);
            ok.Ok().GetProperty("issueCount").GetInt32().Should().Be(1);
            ok.Message.Should().Contain("Đã nhận 1 phiếu");
            var lines = await LinesAsync(x, issue);
            lines.Should().OnlyContain(l => l.ReceivedQuantity == l.Quantity);
            var saved = await f.QueryAsync(db => db.MaterialIssue.AsNoTracking().SingleAsync(i => i.Id == issue));
            saved.KitchenReceivedBy.Should().Be(cookId, "người nhận lấy theo tài khoản, không gõ tay");
            saved.KitchenReceivedDate.Should().Be(Today.AddHours(10));

            // Người thứ hai bấm (màn đang mở cùng phiếu) → báo đã nhận, có tên người nhận.
            using var cook2 = f.CreateAuthorizedClient(await CookAsync(f, "Văn Đình Khoa"));
            (await Receive(cook2, x, [issue])).Fail("đã được Lê Thị Hoa");
            (await Receive(cook2, x)).Fail("đã được Lê Thị Hoa");

            shift = await ShiftAsync(cook, x);
            shift.GetProperty("allReceived").GetBoolean().Should().BeTrue();
            var received = shift.GetProperty("listReceived").EnumerateArray().Single().GetProperty("kitchenReceivedBy");
            received.GetProperty("fullName").GetString().Should().Contain("Lê Thị Hoa");
            received.GetProperty("roleName").GetString().Should().Be("Nhân viên bếp");

            // Kho xuất tiếp sau đó → phiếu mới, nhận riêng phần mới.
            Guid more = await PostIssueAsync(x, admin, meat: 0m, salt: 0.5m);
            shift = await ShiftAsync(cook, x);
            shift.GetProperty("listPending").EnumerateArray().Select(p => p.GetProperty("materialIssueId").GetGuid()).Should().Equal(more);
            (await Receive(cook2, x)).Ok().GetProperty("issueCount").GetInt32().Should().Be(1);
            (await f.QueryAsync(db => db.MaterialIssue.AsNoTracking().SingleAsync(i => i.Id == issue))).KitchenReceivedBy.Should().Be(cookId, "phiếu cũ giữ người nhận cũ");
        }

        /// <summary>XNK-1.8 (UAT 23/12): kế hoạch ra lệnh sớm (màn 7 ngày tới) → phiếu xuất ca lập từ ≥ 4 ngày trước ngày nấu. Bếp vẫn phải thấy + nhận được cả ca
        /// (trước đây lọc IssueDate ≥ ngày nấu − 3 → khối Nhận hàng cả ca trống, "Ca này chưa có phiếu xuất đã ghi sổ").</summary>
        [Fact]
        public async Task Shift_issue_created_days_before_cooking_day_is_still_received()
        {
            using var f = New();
            var x = await SeedAsync(f, "B9");
            using var admin = f.CreateAuthorizedClient();
            Guid issue = await PostIssueAsync(x, admin);
            await f.SeedAsync(async db => (await db.MaterialIssue.SingleAsync(i => i.Id == issue)).IssueDate = Day.AddDays(-6).AddHours(20));
            using var cook = f.CreateAuthorizedClient(await CookAsync(f));

            var shift = await ShiftAsync(cook, x);
            shift.GetProperty("canReceive").GetBoolean().Should().BeTrue();
            shift.GetProperty("listPending").EnumerateArray().Select(p => p.GetProperty("materialIssueId").GetGuid()).Should().Equal(issue);
            (await Receive(cook, x)).Ok().GetProperty("issueCount").GetInt32().Should().Be(1);
            (await f.QueryAsync(db => db.MaterialIssue.AsNoTracking().SingleAsync(i => i.Id == issue))).KitchenReceivedBy.Should().NotBeNull();
        }

        [Fact]
        public async Task Kitchen_head_with_additive_group_receives_and_view_only_or_storekeeper_cannot()
        {
            using var f = New();
            var x = await SeedAsync(f, "B2");
            using var admin = f.CreateAuthorizedClient();
            await PostIssueAsync(x, admin);
            object body = new { date = Day, shiftCode = x.Shift, listMaterialIssueId = Array.Empty<Guid>(), listLine = Array.Empty<object>() };

            using var viewer = f.CreateAuthorizedClient(await UserAsync(f, "Kế hoạch", ("Kế hoạch", ["prod-kitchen-today"], [])));
            (await viewer.PostAsJsonAsync("/api/MaterialIssue/KitchenReceiveShift", body)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            using var keeper = f.CreateAuthorizedClient(await StorekeeperAsync(f));
            (await keeper.GetResultAsync($"/api/MaterialIssue/GetKitchenShifts?date={Day:yyyy-MM-dd}")).Code.Should().Be(200, "kho xem được");
            (await keeper.PostAsJsonAsync("/api/MaterialIssue/KitchenReceiveShift", body)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            // Bếp trưởng: nhóm OPS-KIT-HEAD (cộng thêm) + OPS-KIT → nhận được.
            using var head = f.CreateAuthorizedClient(await UserAsync(f, "Văn Đình Khoa",
                ("Bếp trưởng", ["menu-recipe"], ["menu-recipe"]), ("Nhân viên bếp", ["prod-kitchen-today"], ["prod-kitchen-today"])));
            (await LegacyResult.ReadAsync(await head.PostAsJsonAsync("/api/MaterialIssue/KitchenReceiveShift", body))).Ok().GetProperty("issueCount").GetInt32().Should().Be(1);
        }

        [Fact]
        public async Task Over_tolerance_goes_to_warehouse_wrong_issue_fixes_stock_line_and_ledger_small_diff_is_only_recorded()
        {
            using var f = New();
            var x = await SeedAsync(f, "B3");
            using var admin = f.CreateAuthorizedClient();
            Guid issue = await PostIssueAsync(x, admin);
            var lines = await LinesAsync(x, issue);
            var l1 = lines.Single(l => l.MaterialLotId == x.L1);
            var saltLine = lines.Single(l => l.IngredientId == x.Salt);
            l1.Quantity.Should().Be(8m, "FEFO lấy hết lô hạn gần");
            (await OnHandAsync(x, x.L1)).Should().Be(0m);

            using var cook = f.CreateAuthorizedClient(await CookAsync(f));
            var r = await Receive(cook, x, [issue], (l1.Id, 7m), (saltLine.Id, 0.99m)); // −12,5 % và −1 %
            var data = r.Ok();
            r.Message.Should().Contain("1 dòng lệch quá 2%");
            data.GetProperty("listDiff").EnumerateArray().Single().GetProperty("materialIssueLineId").GetGuid().Should().Be(l1.Id);
            data.GetProperty("smallDiffCount").GetInt32().Should().Be(1);

            Guid keeperId = await StorekeeperAsync(f);
            using var keeper = f.CreateAuthorizedClient(keeperId);
            var open = (await keeper.GetResultAsync("/api/MaterialIssue/GetKitchenDiffs?onlyOpen=true")).ListData.EnumerateArray().ToList();
            open.Should().ContainSingle();
            open[0].GetProperty("mustResolve").GetBoolean().Should().BeTrue();
            open[0].GetProperty("differenceQuantity").GetDecimal().Should().Be(-1m);
            open[0].GetProperty("kitchenReceivedBy").GetProperty("fullName").GetString().Should().Contain("Lê Thị Hoa");
            (await keeper.GetResultAsync("/api/MaterialIssue/GetKitchenDiffs?onlyOpen=false")).ListData.EnumerateArray()
                .Should().Contain(d => d.GetProperty("materialIssueLineId").GetGuid() == saltLine.Id && !d.GetProperty("mustResolve").GetBoolean(), "≤ 2 % chỉ ghi nhận");

            (await keeper.PostFormAsync("/api/MaterialIssue/ResolveKitchenDiff", ("MaterialIssueLineId", l1.Id), ("Resolution", "X"))).Fail("Kho xuất sai hoặc Hao hụt");
            (await keeper.PostFormAsync("/api/MaterialIssue/ResolveKitchenDiff", ("MaterialIssueLineId", saltLine.Id), ("Resolution", "WRONG_ISSUE"))).Fail("trong ngưỡng");
            using (var cookNoRight = f.CreateAuthorizedClient(await CookAsync(f, "Bếp khác")))
            {
                (await cookNoRight.PostAsync("/api/MaterialIssue/ResolveKitchenDiff", LegacyHttp.Form(("MaterialIssueLineId", l1.Id), ("Resolution", "WRONG_ISSUE"))))
                    .StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            var fixedRes = await keeper.PostFormAsync("/api/MaterialIssue/ResolveKitchenDiff", ("MaterialIssueLineId", l1.Id), ("Resolution", "WRONG_ISSUE"));
            fixedRes.Ok();
            fixedRes.Message.Should().Contain("8 → 7");
            (await OnHandAsync(x, x.L1)).Should().Be(1m, "1 kg xuất thừa trên giấy về lại lô L1");
            (await LinesAsync(x, issue)).Single(l => l.Id == l1.Id).Quantity.Should().Be(7m, "số xuất sửa theo số bếp nhận – giá vốn mẻ tính theo số này");
            var adj = await f.QueryAsync(db => db.InventoryTransaction.AsNoTracking().SingleAsync(t => t.ReferenceId == issue && t.TransactionType == "ADJUSTMENT"));
            (adj.ReferenceType, adj.QuantityIn, adj.QuantityOut, adj.UnitCost, adj.MaterialLotId, adj.CreatedBy).Should().Be(("MaterialIssue", 1m, 0m, 1000m, x.L1, keeperId));
            adj.Reason.Should().NotBeNullOrWhiteSpace();
            var audit = await f.QueryAsync(db => db.AuditChange.AsNoTracking().SingleAsync(a => a.IdChange == l1.Id && a.Action == MaterialIssueService.DiffResolvedAction));
            audit.CreatedBy.Should().Be(keeperId);

            (await keeper.GetResultAsync("/api/MaterialIssue/GetKitchenDiffs?onlyOpen=true")).ListData.EnumerateArray().Should().BeEmpty();
            var hist = (await keeper.GetResultAsync("/api/MaterialIssue/GetKitchenDiffs?onlyOpen=false")).ListData.EnumerateArray().Single(d => d.GetProperty("materialIssueLineId").GetGuid() == l1.Id);
            (hist.GetProperty("resolution").GetString(), hist.GetProperty("resolutionName").GetString(), hist.GetProperty("issuedQuantity").GetDecimal(), hist.GetProperty("receivedQuantity").GetDecimal())
                .Should().Be(("WRONG_ISSUE", "Kho xuất sai", 8m, 7m));
            hist.GetProperty("resolvedBy").GetProperty("fullName").GetString().Should().Contain("Phạm Văn Hải");
            (await keeper.PostFormAsync("/api/MaterialIssue/ResolveKitchenDiff", ("MaterialIssueLineId", l1.Id), ("Resolution", "LOSS"), ("Reason", "rơi vãi"))).Fail("đã được xử lý");
        }

        [Fact]
        public async Task Loss_needs_reason_keeps_stock_and_kitchen_receiving_more_must_be_wrong_issue_which_issues_more()
        {
            using var f = New();
            var x = await SeedAsync(f, "B4");
            using var admin = f.CreateAuthorizedClient();
            Guid issue = await PostIssueAsync(x, admin);
            var lines = await LinesAsync(x, issue);
            var l1 = lines.Single(l => l.MaterialLotId == x.L1);
            var l2 = lines.Single(l => l.MaterialLotId == x.L2);
            using var cook = f.CreateAuthorizedClient(await CookAsync(f));
            (await Receive(cook, x, [issue], (l1.Id, 7.5m), (l2.Id, 2.5m))).Ok(); // −6,25 % · +25 %
            using var keeper = f.CreateAuthorizedClient(await StorekeeperAsync(f));

            (await keeper.PostFormAsync("/api/MaterialIssue/ResolveKitchenDiff", ("MaterialIssueLineId", l1.Id), ("Resolution", "LOSS"))).Fail("lý do");
            (await keeper.PostFormAsync("/api/MaterialIssue/ResolveKitchenDiff", ("MaterialIssueLineId", l1.Id), ("Resolution", "LOSS"), ("Reason", "rơi vãi khi chuyển"))).Ok();
            (await OnHandAsync(x, x.L1)).Should().Be(0m, "hao hụt không đổi tồn – hàng đã ra khỏi kho");
            (await LinesAsync(x, issue)).Single(l => l.Id == l1.Id).Quantity.Should().Be(8m);

            (await keeper.PostFormAsync("/api/MaterialIssue/ResolveKitchenDiff", ("MaterialIssueLineId", l2.Id), ("Resolution", "LOSS"), ("Reason", "cân sai"))).Fail("nhiều hơn số kho xuất");
            decimal before = await OnHandAsync(x, x.L2);
            (await keeper.PostFormAsync("/api/MaterialIssue/ResolveKitchenDiff", ("MaterialIssueLineId", l2.Id), ("Resolution", "WRONG_ISSUE"))).Ok();
            (await OnHandAsync(x, x.L2)).Should().Be(before - 0.5m, "bếp nhận nhiều hơn → trừ thêm 0,5 kg lô L2");
            (await LinesAsync(x, issue)).Single(l => l.Id == l2.Id).Quantity.Should().Be(2.5m);
            (await keeper.GetResultAsync("/api/MaterialIssue/GetKitchenDiffs?onlyOpen=true")).ListData.EnumerateArray().Should().BeEmpty();
        }

        [Fact]
        public async Task Cooking_without_receiving_is_allowed()
        {
            using var f = New();
            var x = await SeedAsync(f, "B5");
            using var admin = f.CreateAuthorizedClient();
            await PostIssueAsync(x, admin);
            using var cook = f.CreateAuthorizedClient(await CookAsync(f));
            (await cook.PostFormAsync("/api/ProductionBatch/Start", ("Id", x.Batch))).Ok();
            (await ShiftAsync(cook, x)).GetProperty("canReceive").GetBoolean().Should().BeTrue("chưa bấm nhận vẫn nấu được – màn nhắc nhận");
        }

        // ================================================================== XNK-1.4

        [Fact]
        public async Task Cancel_issued_before_kitchen_receives_returns_stock_and_re_reserves_for_the_shift()
        {
            using var f = New();
            var x = await SeedAsync(f, "B6");
            using var admin = f.CreateAuthorizedClient();
            var reserved = await f.QueryAsync(db => db.MaterialReservation.AsNoTracking().Where(r => r.ProductionOrderId == x.Order && r.IngredientId == x.Meat).SumAsync(r => r.ReservedQuantity));
            reserved.Should().Be(10m, "phát hành lệnh giữ chỗ 10 kg thịt");
            Guid issue = await PostIssueAsync(x, admin);
            (await f.QueryAsync(db => db.MaterialReservation.AsNoTracking().Where(r => r.ProductionOrderId == x.Order && r.IngredientId == x.Meat).SumAsync(r => r.ReservedQuantity))).Should().Be(0m);

            using var keeper = f.CreateAuthorizedClient(await StorekeeperAsync(f));
            (await keeper.PostFormAsync("/api/MaterialIssue/Cancel", ("Id", issue), ("Reason", ""))).Fail();
            var res = await keeper.PostFormAsync("/api/MaterialIssue/Cancel", ("Id", issue), ("Reason", "xuất nhầm kho"));
            res.Ok();
            res.Message.Should().Contain("giữ chỗ lại");
            (await OnHandAsync(x, x.L1)).Should().Be(8m);
            (await OnHandAsync(x, x.L2)).Should().Be(20m);
            var rows = await f.QueryAsync(db => db.MaterialReservation.AsNoTracking().Where(r => r.ProductionOrderId == x.Order && r.IngredientId == x.Meat).ToListAsync());
            rows.Sum(r => r.ReservedQuantity).Should().Be(10m, "giữ chỗ lại cho ca");
            rows.Should().OnlyContain(r => r.Status == MaterialReservationStatus.Reserved);
            (await f.QueryAsync(db => db.InventoryBalance.AsNoTracking().Where(b => b.IngredientId == x.Meat && b.WarehouseId == x.Warehouse).SumAsync(b => b.ReservedQuantity))).Should().Be(10m);
        }

        [Fact]
        public async Task Cancel_is_blocked_after_kitchen_received_or_batch_cooking()
        {
            using var f = New();
            var x = await SeedAsync(f, "B7");
            using var admin = f.CreateAuthorizedClient();
            Guid received = await PostIssueAsync(x, admin, meat: 4m, salt: 0m);
            using var cook = f.CreateAuthorizedClient(await CookAsync(f));
            (await Receive(cook, x)).Ok();
            using var keeper = f.CreateAuthorizedClient(await StorekeeperAsync(f));
            (await keeper.PostFormAsync("/api/MaterialIssue/Cancel", ("Id", received), ("Reason", "xuất nhầm"))).Fail("Bếp đã nhận");

            Guid notReceived = await PostIssueAsync(x, admin, meat: 0m, salt: 1m);
            (await cook.PostFormAsync("/api/ProductionBatch/Start", ("Id", x.Batch), ("Note", "kho đang soạn phần còn lại"))).Ok();
            (await keeper.PostFormAsync("/api/MaterialIssue/Cancel", ("Id", notReceived), ("Reason", "xuất nhầm"))).Fail("Mẻ đã nấu");
            (await f.QueryAsync(db => db.MaterialIssue.AsNoTracking().Where(i => i.Id == received || i.Id == notReceived).Select(i => i.Status).ToListAsync()))
                .Should().OnlyContain(s => s == MaterialIssueStatus.Issued);
        }

        [Fact]
        public async Task Extra_request_is_issued_by_warehouse_and_received_separately_or_rejected_with_reason()
        {
            using var f = New();
            var x = await SeedAsync(f, "B8");
            Guid cookId = await CookAsync(f);
            using var cook = f.CreateAuthorizedClient(cookId);
            using var keeper = f.CreateAuthorizedClient(await StorekeeperAsync(f));
            async Task<Guid> Ask(string reason) => (await LegacyResult.ReadAsync(await cook.PostAsJsonAsync("/api/ProductionBatch/RequestExtra",
                new { id = x.Batch, reason, listLine = new[] { new { ingredientId = x.Salt, quantity = 0.5m } } }))).Ok().GetProperty("listCreated").EnumerateArray().Single().GetProperty("id").GetGuid();

            Guid rejected = await Ask("đổ vỡ");
            (await keeper.PostFormAsync("/api/MaterialIssue/Cancel", ("Id", rejected), ("Reason", ""))).Fail("lý do");
            (await keeper.PostFormAsync("/api/MaterialIssue/Cancel", ("Id", rejected), ("Reason", "dùng muối kho bảo quản"))).Ok();
            var mine = (await cook.GetResultAsync($"/api/ProductionBatch/GetKitchenToday?ProductionDate={Day:yyyy-MM-dd}")).Ok()
                .GetProperty("listMyExtra").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == rejected);
            (mine.GetProperty("statusName").GetString(), mine.GetProperty("rejectReason").GetString()).Should().Be(("Kho không xuất", "dùng muối kho bảo quản"));

            Guid asked = await Ask("thêm suất");
            var posted = (await LegacyResult.ReadAsync(await keeper.PostAsJsonAsync("/api/MaterialIssue/UpdateDraft",
                new { id = asked, post = true, listLine = new[] { new { ingredientId = x.Salt, quantity = 0.5m } } }))).Ok();
            posted.GetProperty("materialIssue").GetProperty("status").GetString().Should().Be("Issued");
            var pending = (await ShiftAsync(cook, x)).GetProperty("listPending").EnumerateArray().Single(p => p.GetProperty("materialIssueId").GetGuid() == asked);
            (pending.GetProperty("issueKind").GetString(), pending.GetProperty("batchNumber").GetString()).Should().Be(("EXTRA", x.BatchNumber));
            (await Receive(cook, x, [asked])).Ok();
        }

        /// <summary>
        /// D-218 k – tái hiện: phiếu xuất thêm có hàng khô + hàng tươi chưa quét, kho lập phiếu + ghi sổ → phần hàng tươi tách sang phiếu Nháp mới
        /// phải giữ loại, số mẻ, lý do, người xin. Phần tách do làn A sửa (MaterialIssueService.SplitUnscannedFreshAsync) – xem lane-b.md "Yêu cầu chéo".
        /// </summary>
        [Fact]
        public async Task Extra_split_on_post_keeps_kind_batch_reason_and_requester()
        {
            using var f = New(scanFresh: true);
            var x = await SeedAsync(f, "B9");
            Guid cookId = await CookAsync(f);
            using var cook = f.CreateAuthorizedClient(cookId);
            using var keeper = f.CreateAuthorizedClient(await StorekeeperAsync(f));
            Guid asked = (await LegacyResult.ReadAsync(await cook.PostAsJsonAsync("/api/ProductionBatch/RequestExtra",
                new { id = x.Batch, reason = "thịt rơi", listLine = new object[] { new { ingredientId = x.Meat, quantity = 1m }, new { ingredientId = x.Salt, quantity = 0.2m } } })))
                .Ok().GetProperty("listCreated").EnumerateArray().Single().GetProperty("id").GetGuid();
            (await LegacyResult.ReadAsync(await keeper.PostAsJsonAsync("/api/MaterialIssue/UpdateDraft",
                new { id = asked, post = true, listLine = new object[] { new { ingredientId = x.Meat, quantity = 1m }, new { ingredientId = x.Salt, quantity = 0.2m } } }))).Ok();

            (await f.QueryAsync(db => db.MaterialIssue.AsNoTracking().SingleAsync(i => i.Id == asked))).Status.Should().Be("Issued", "muối (hàng khô) ghi sổ");
            var split = await f.QueryAsync(db => db.MaterialIssue.AsNoTracking().SingleAsync(i => i.Id != asked && i.ProductionOrderId == x.Order && i.Status == "Draft"));
            split.IssueKind.Should().Be(MaterialIssueKind.Extra);
            MaterialIssueService.BatchOf(split).Should().Be(x.BatchNumber, "phần tách vẫn thuộc mẻ");
            split.Note.Should().Contain("thịt rơi", "giữ lý do");
            split.CreatedBy.Should().Be(cookId, "giữ người xin");
        }
    }
}

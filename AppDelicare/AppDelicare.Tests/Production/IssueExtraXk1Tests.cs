using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Production
{
    /// <summary>
    /// XK-1 (D-195): mọi lần xuất kho có phiếu – Bổ sung cho bếp (EXTRA, gắn mẻ, so định mức) / Khác (OTHER, bắt buộc lý do); bếp "Xin xuất thêm" = phiếu EXTRA Nháp
    /// không lô → kho UpdateDraft (chọn lô FEFO) + ghi sổ, hoặc Không xuất (Cancel có lý do). Đồng hồ 20/12/2026 10:00, sản xuất 21/12.
    /// Thịt kho 100 phần (1 mẻ): định lượng 10 kg / 100 suất, hao hụt 0 → mẻ cần 10 kg. Lô L1 8 kg (HSD gần) + L2 20 kg; lô H1 5 kg đang tạm giữ.
    /// </summary>
    public class IssueExtraXk1Tests : IClassFixture<InMemoryApiFactory>
    {
        private static readonly DateTime Today = new(2026, 12, 20);
        private static readonly DateTime Day = Today.AddDays(1);
        private readonly InMemoryApiFactory _factory;

        public IssueExtraXk1Tests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = Today.AddHours(10);
            _factory.Settings["BusinessRules:BatchAutoPass"] = "false";
            _factory.Settings["BusinessRules:PackingAutoGenerateOnPass"] = "false";
            _factory.Settings["BusinessRules:ProductionAutoDraftIssueOnRelease"] = "false";
        }

        private sealed record Scenario(Guid Warehouse, Guid Meat, Guid Salt, Guid HoldLot, Guid Batch, string BatchNumber);

        private async Task<Scenario> SeedAsync(string code)
        {
            Guid shift = Guid.NewGuid(), line = Guid.NewGuid(), warehouse = Guid.NewGuid(), kg = Guid.NewGuid(), meat = Guid.NewGuid(), salt = Guid.NewGuid(), hold = Guid.NewGuid();
            Guid dish = Guid.NewGuid(), plan = Guid.NewGuid(), customer = Guid.NewGuid(), location = Guid.NewGuid(), menu = Guid.NewGuid(), order = Guid.NewGuid();
            await _factory.SeedAsync(async db =>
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
                    SnapshotJson = $"[{{\"IngredientId\":\"{meat}\",\"Quantity\":10,\"UnitId\":\"{kg}\",\"WastePercent\":0,\"SequenceNo\":1}}]",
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
                foreach (var (name, ingredient, qty, status, id) in new[] { ("L1", meat, 8m, "Available", Guid.NewGuid()), ("L2", meat, 20m, "Available", Guid.NewGuid()), ("H1", meat, 5m, "OnHold", hold), ("S1", salt, 10m, "Available", Guid.NewGuid()) })
                {
                    db.MaterialLot.Add(new MaterialLot
                    {
                        Id = id, IngredientId = ingredient, LotNumber = name + "-" + code, LotNo = name + "-" + code, ExpiryDate = Day.AddDays(name == "L1" ? 1 : 9),
                        ReceivedDate = Today.AddDays(-3), QcStatus = "DAT", QualityStatus = "DAT", Status = status, UnitCost = 1000,
                    });
                    await ledger.PostAsync(new InventoryPostRequest
                    {
                        TransactionType = "RECEIPT", TransactionNumber = "NK-" + name + code, WarehouseId = warehouse, IngredientId = ingredient, MaterialLotId = id, UnitId = kg, QuantityIn = qty, UnitCost = 1000,
                    });
                }
            });
            using var c = _factory.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/ProductionPlan/Approve", ("Id", plan))).Ok();
            var detail = (await c.PostFormAsync("/api/ProductionPlan/Release", ("Id", plan), ("ShiftId", shift), ("ProductionLineId", line))).Ok();
            var batch = detail.GetProperty("listBatch").EnumerateArray().Single();
            return new Scenario(warehouse, meat, salt, hold, batch.GetProperty("id").GetGuid(), batch.GetProperty("batchNumber").GetString()!);
        }

        private async Task<Guid> UserAsync(string[] view, string[]? add = null, string[]? edit = null)
        {
            Guid userId = Guid.NewGuid(), group = Guid.NewGuid();
            await _factory.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = userId, UserName = "xk1-" + userId.ToString("N")[..6], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "XK1-" + group.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = group });
                var grants = view.Select(s => (s, false, false)).Concat((add ?? []).Select(s => (s, true, false))).Concat((edit ?? []).Select(s => (s, false, true)));
                foreach (var (screen, canAdd, canEdit) in grants)
                {
                    string link = "#/" + screen;
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(m => m.MetaLink == link);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(menu);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = canAdd, AllowEdit = canEdit });
                }
            });
            return userId;
        }

        private static Task<LegacyResult> Json(HttpClient c, string url, object body) => c.PostAsJsonAsync(url, body).ContinueWith(t => LegacyResult.ReadAsync(t.Result)).Unwrap();

        private static object Extra(Scenario s, decimal qty, string? reason = null, Guid? lot = null) => new
        {
            warehouseId = s.Warehouse, issueKind = "EXTRA", productionBatchId = s.Batch, reason,
            listLine = new[] { new { ingredientId = s.Meat, quantity = qty, materialLotId = lot } },
        };

        [Fact]
        public async Task Kitchen_request_creates_draft_without_lot_kitchen_sees_it_warehouse_gets_task_then_updates_lots_and_posts()
        {
            var s = await SeedAsync("X1");
            using var c = _factory.CreateAuthorizedClient();
            var res = (await Json(c, "/api/ProductionBatch/RequestExtra", new { id = s.Batch, reason = "hao hụt sơ chế cao", listLine = new[] { new { ingredientId = s.Meat, quantity = 2m } } })).Ok();
            var created = res.GetProperty("listCreated").EnumerateArray().Single();
            Guid issueId = created.GetProperty("id").GetGuid();
            var issue = await _factory.QueryAsync(db => db.MaterialIssue.AsNoTracking().SingleAsync(i => i.Id == issueId));
            (issue.Status, issue.IssueKind).Should().Be(("Draft", "EXTRA"));
            issue.Note.Should().Contain(s.BatchNumber).And.Contain(MaterialIssueService.ExtraRequestText).And.Contain("hao hụt sơ chế cao");
            (await _factory.QueryAsync(db => db.MaterialIssueLine.AsNoTracking().Where(l => l.MaterialIssueId == issueId).ToListAsync()))
                .Should().ContainSingle().Which.MaterialLotId.Should().BeNull("bếp không chọn lô – kho chọn khi lập phiếu");

            var kitchen = (await c.GetResultAsync($"/api/ProductionBatch/GetKitchenToday?ProductionDate={Day:yyyy-MM-dd}")).Ok();
            var mine = kitchen.GetProperty("listMyExtra").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == issueId);
            mine.GetProperty("statusName").GetString().Should().Be("Chờ kho");

            var outBoard = (await c.GetResultAsync($"/api/WarehouseToday/GetKitchenOut?date={Day:yyyy-MM-dd}")).Ok();
            outBoard.GetProperty("listExtraRequest").EnumerateArray().Should().Contain(r => r.GetProperty("id").GetGuid() == issueId);

            // Ghi sổ thẳng phiếu bếp xin (chưa chọn lô) bị chặn – phải "Lập phiếu xuất" (UpdateDraft) để chọn lô.
            (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", issueId))).Fail("chưa chọn lô");

            using var storekeeper = _factory.CreateAuthorizedClient(await UserAsync(["scm-today", "hr-my"], edit: ["scm-issue"]));
            var tasks = (await storekeeper.GetResultAsync("/api/MyTask/GetMine")).Ok().GetProperty("listTask").EnumerateArray();
            tasks.Should().Contain(t => t.GetProperty("kind").GetString() == "ISSUE_EXTRA");

            var kept = (await Json(storekeeper, "/api/MaterialIssue/UpdateDraft", new { id = issueId, post = true, listLine = new[] { new { ingredientId = s.Meat, quantity = 2.5m } } })).Ok();
            // LOTX-1 (D-197 e): thịt (hàng tươi) chưa quét tem → giữ Nháp + cảnh báo, không lỗi; quét tem lô rồi ghi sổ.
            kept.GetProperty("materialIssue").GetProperty("status").GetString().Should().Be("Draft");
            kept.GetProperty("listWarning").EnumerateArray().Select(w => w.GetString()).Should().Contain(w => w!.Contains("chưa quét tem lô"));
            await storekeeper.ScanAllAndPostAsync(kept);
            issue = await _factory.QueryAsync(db => db.MaterialIssue.AsNoTracking().SingleAsync(i => i.Id == issueId));
            issue.Status.Should().Be("Issued");
            var lines = await _factory.QueryAsync(db => db.MaterialIssueLine.AsNoTracking().Where(l => l.MaterialIssueId == issueId && !l.IsDeleted).ToListAsync());
            lines.Sum(l => l.Quantity).Should().Be(2.5m);
            lines.Should().OnlyContain(l => l.MaterialLotId != null, "FEFO phân bổ lô khi kho lập phiếu");
            (await _factory.QueryAsync(db => db.InventoryTransaction.AsNoTracking().Where(t => t.WarehouseId == s.Warehouse && t.ReferenceId == issueId).SumAsync(t => t.QuantityOut))).Should().Be(2.5m);

            var board = (await c.GetResultAsync($"/api/ProductionBatch/GetMaterialBoard?id={s.Batch}")).Ok();
            board.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == s.Meat).GetProperty("issued").GetDecimal()
                .Should().Be(2.5m, "phiếu bổ sung tính vào số đã xuất của mẻ");
        }

        [Fact]
        public async Task Warehouse_declines_kitchen_request_with_reason_and_kitchen_sees_why()
        {
            var s = await SeedAsync("X2");
            using var c = _factory.CreateAuthorizedClient();
            var res = (await Json(c, "/api/ProductionBatch/RequestExtra", new { id = s.Batch, reason = "rơi vỡ", listLine = new[] { new { ingredientId = s.Meat, quantity = 1m } } })).Ok();
            Guid issueId = res.GetProperty("listCreated").EnumerateArray().Single().GetProperty("id").GetGuid();
            (await c.PostFormAsync("/api/MaterialIssue/Cancel", ("Id", issueId), ("Reason", "dùng hàng dư kho bảo quản"))).Ok();
            var mine = (await c.GetResultAsync($"/api/ProductionBatch/GetKitchenToday?ProductionDate={Day:yyyy-MM-dd}")).Ok()
                .GetProperty("listMyExtra").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == issueId);
            mine.GetProperty("statusName").GetString().Should().Be("Kho không xuất");
            mine.GetProperty("rejectReason").GetString().Should().Contain("dùng hàng dư kho bảo quản");
        }

        [Fact]
        public async Task Extra_over_norm_needs_reason_and_is_flagged_in_note()
        {
            var s = await SeedAsync("X3");
            using var c = _factory.CreateAuthorizedClient();
            (await Json(c, "/api/MaterialIssue/Create", Extra(s, 3m))).Ok(); // 3 ≤ 10 × 1,05 → không cần lý do
            (await Json(c, "/api/MaterialIssue/Create", Extra(s, 8m))).Fail("vượt định mức"); // 3 + 8 = 11 > 10,5
            var ok = (await Json(c, "/api/MaterialIssue/Create", Extra(s, 8m, "thêm 10 suất cho khách"))).Ok();
            Guid id = ok.GetProperty("materialIssue").GetProperty("id").GetGuid();
            var issue = await _factory.QueryAsync(db => db.MaterialIssue.AsNoTracking().SingleAsync(i => i.Id == id));
            issue.IssueKind.Should().Be("EXTRA");
            issue.ProductionOrderId.Should().NotBe(Guid.Empty, "phiếu bổ sung gắn lệnh của mẻ – tính vào giá thành mẻ");
            issue.Note.Should().Contain(s.BatchNumber).And.Contain("Vượt định mức").And.Contain("thêm 10 suất cho khách");

            // Phiếu bổ sung kho tự lập (Nháp) không lẫn vào khối "Bếp xin xuất thêm" – nằm ở phiếu bổ sung / khác trong ngày.
            var outBoard = (await c.GetResultAsync($"/api/WarehouseToday/GetKitchenOut?date={Today:yyyy-MM-dd}")).Ok();
            outBoard.GetProperty("listExtraRequest").EnumerateArray().Should().NotContain(r => r.GetProperty("id").GetGuid() == id);
            outBoard.GetProperty("listExtraToday").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == id).GetProperty("isOverNorm").GetBoolean().Should().BeTrue();
        }

        [Fact]
        public async Task Other_needs_reason_extra_needs_batch_and_on_hold_lot_is_blocked()
        {
            var s = await SeedAsync("X4");
            using var c = _factory.CreateAuthorizedClient();
            object other(string? reason) => new { warehouseId = s.Warehouse, issueKind = "OTHER", reason, listLine = new[] { new { ingredientId = s.Salt, quantity = 0.5m } } };
            (await Json(c, "/api/MaterialIssue/Create", other(null))).Fail("lý do");
            var ok = (await Json(c, "/api/MaterialIssue/Create", other("mẫu thử QC"))).Ok();
            Guid id = ok.GetProperty("materialIssue").GetProperty("id").GetGuid();
            var issue = await _factory.QueryAsync(db => db.MaterialIssue.AsNoTracking().SingleAsync(i => i.Id == id));
            (issue.IssueKind, issue.ProductionOrderId).Should().Be(("OTHER", Guid.Empty));
            issue.Note.Should().Contain("mẫu thử QC");

            (await Json(c, "/api/MaterialIssue/Create", new { warehouseId = s.Warehouse, issueKind = "EXTRA", listLine = new[] { new { ingredientId = s.Meat, quantity = 1m } } })).Fail("mẻ");
            (await Json(c, "/api/MaterialIssue/Create", new { warehouseId = s.Warehouse, issueKind = "BAD", listLine = new[] { new { ingredientId = s.Meat, quantity = 1m } } })).Fail();
            (await Json(c, "/api/MaterialIssue/Create", Extra(s, 1m, null, s.HoldLot))).Fail("tạm giữ");
        }

        [Fact]
        public async Task Permissions_request_extra_needs_kitchen_edit_and_update_draft_needs_issue_edit()
        {
            var s = await SeedAsync("X5");
            object req = new { id = s.Batch, reason = "thiếu hàng", listLine = new[] { new { ingredientId = s.Meat, quantity = 1m } } };
            using var viewer = _factory.CreateAuthorizedClient(await UserAsync(["prod-kitchen-today"]));
            (await viewer.PostAsJsonAsync("/api/ProductionBatch/RequestExtra", req)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            using var cook = _factory.CreateAuthorizedClient(await UserAsync(["prod-kitchen-today"], edit: ["prod-kitchen-today"]));
            var res = await LegacyResult.ReadAsync(await cook.PostAsJsonAsync("/api/ProductionBatch/RequestExtra", req));
            Guid issueId = res.Ok().GetProperty("listCreated").EnumerateArray().Single().GetProperty("id").GetGuid();
            object upd = new { id = issueId, post = false, listLine = new[] { new { ingredientId = s.Meat, quantity = 1m } } };
            (await cook.PostAsJsonAsync("/api/MaterialIssue/UpdateDraft", upd)).StatusCode.Should().Be(HttpStatusCode.Forbidden, "bếp không tự lập phiếu xuất");
            using var storekeeper = _factory.CreateAuthorizedClient(await UserAsync(["scm-issue"], edit: ["scm-issue"]));
            (await storekeeper.PostAsJsonAsync("/api/MaterialIssue/UpdateDraft", upd)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }
}

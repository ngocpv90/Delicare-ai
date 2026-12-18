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
    /// UI-6.56 (D-154): tab "Nguyên liệu &amp; xuất kho" của mẻ. Đồng hồ test 20/12/2026 10:00, sản xuất 21/12. Thịt kho 250 phần → mẻ 84 / 83 / 83; Canh 80 phần.
    /// <para>Định lượng / 100 suất: thịt 11,88 kg hao hụt 10% (mẻ 84 → 11,088 kg; mẻ 83 → 10,956 kg); trứng 50 quả (đơn vị đếm: mẻ 84 → 42 quả; mẻ 83 → 41,5 → 42 quả).
    /// Lô thịt L1 10 kg + L2 20 kg (1 000 đ/kg); trứng E1 200 quả (3 000 đ/quả). Món chuẩn 1 500 đ/suất.</para>
    /// <para>Mẻ -01 xuất tự động (ghi sổ) → thịt L1 10 + L2 1,088 = Đủ; trứng 42 = Đủ. Chi phí = 11 088 + 126 000 = 137 088 đ → 1 632 đ/suất (+8,8 % so chuẩn); trứng chiếm 92 %.</para>
    /// </summary>
    public class BatchMaterialUi656Tests : IClassFixture<InMemoryApiFactory>
    {
        private static readonly DateTime Today = new(2026, 12, 20);
        private static readonly DateTime Day = Today.AddDays(1);
        private readonly InMemoryApiFactory _factory;

        public BatchMaterialUi656Tests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = Today.AddHours(10);
            _factory.Settings["BusinessRules:BatchAutoPass"] = "false";
            _factory.Settings["BusinessRules:PackingAutoGenerateOnPass"] = "false";
            _factory.Settings["BusinessRules:ProductionAutoDraftIssueOnRelease"] = "false"; // KBEP-1: màn này kiểm xuất kho tay theo mẻ (phiếu ca chung test riêng ở Kbep1ShiftIssueTests)
        }

        private sealed record Scenario(Guid ShiftId, Guid Line, Guid Warehouse, Guid Meat, Guid Egg, Guid Plan);

        private async Task<Scenario> SeedAsync(string code)
        {
            Guid shift = Guid.NewGuid(), line = Guid.NewGuid(), warehouse = Guid.NewGuid(), kg = Guid.NewGuid(), qua = Guid.NewGuid(), meat = Guid.NewGuid(), egg = Guid.NewGuid(), veg = Guid.NewGuid();
            Guid dishMeat = Guid.NewGuid(), dishSoup = Guid.NewGuid(), plan = Guid.NewGuid(), customer = Guid.NewGuid(), location = Guid.NewGuid(), menu = Guid.NewGuid();
            await _factory.SeedAsync(async db =>
            {
                db.Shift.Add(new Shift { Id = shift, Code = "TR" + code, Name = "Trưa " + code, StartTime = new TimeSpan(10, 30, 0), EndTime = new TimeSpan(13, 30, 0), Status = "Active" });
                db.ProductionLine.Add(new ProductionLine { Id = line, Code = "DC-" + code, Name = "Bếp nóng " + code, CapacityMealPerBatch = 100, MinutesPerBatch = 60, Status = "Active" });
                db.Warehouse.Add(new Warehouse { Id = warehouse, Code = code, Name = "Kho mát " + code, Status = "Active" });
                db.UnitMeasure.AddRange(new UnitMeasure { Id = kg, Code = "KG-" + code, Name = "kg", DecimalPrecision = 3 }, new UnitMeasure { Id = qua, Code = "QUA-" + code, Name = "quả", DecimalPrecision = 0 });
                db.Ingredient.AddRange(
                    new Ingredient { Id = meat, Code = "THIT-" + code, Name = "Thịt " + code, BaseUnitId = kg, StorageType = "CHILLED" },
                    new Ingredient { Id = egg, Code = "TRUNG-" + code, Name = "Trứng " + code, BaseUnitId = qua, StorageType = "CHILLED" },
                    new Ingredient { Id = veg, Code = "RAU-" + code, Name = "Rau " + code, BaseUnitId = kg });
                db.Dish.AddRange(
                    new Dish { Id = dishMeat, Code = "TK-" + code, Name = "Thịt kho " + code, Status = "Active", StandardCost = 1500 },
                    new Dish { Id = dishSoup, Code = "CA-" + code, Name = "Canh rau " + code, Status = "Active" });
                db.Recipe.AddRange(
                    new Recipe { Id = Guid.NewGuid(), DishId = dishMeat, VersionNo = 1, VersionCode = "v1", Status = "Locked", LockedAt = Today.AddDays(-5), IsActive = true, StandardOutputQty = 100,
                        SnapshotJson = $"[{{\"IngredientId\":\"{meat}\",\"Quantity\":11.88,\"UnitId\":\"{kg}\",\"WastePercent\":10,\"SequenceNo\":1}},{{\"IngredientId\":\"{egg}\",\"Quantity\":50,\"UnitId\":\"{qua}\",\"WastePercent\":0,\"SequenceNo\":2}}]" },
                    new Recipe { Id = Guid.NewGuid(), DishId = dishSoup, VersionNo = 1, VersionCode = "v1", Status = "Locked", LockedAt = Today.AddDays(-5), IsActive = true, StandardOutputQty = 100,
                        SnapshotJson = $"[{{\"IngredientId\":\"{veg}\",\"Quantity\":5,\"UnitId\":\"{kg}\",\"WastePercent\":0,\"SequenceNo\":1}}]" });
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, PlanNumber = "KH-" + code, PlanNo = "KH-" + code, ProductionDate = Day, PlanDate = Today, Status = "Draft" });
                db.ProductionPlanLine.AddRange(
                    new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = plan, DishId = dishMeat, PlannedQuantity = 250, PlannedQty = 250, Status = "Draft" },
                    new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = plan, DishId = dishSoup, PlannedQuantity = 80, PlannedQty = 80, Status = "Draft" });
                db.Customer.Add(new Customer { Id = customer, Code = "KH-" + code, Name = "[DEMO] Khách " + code, CIF = "C" + code, CustomerType = "FACTORY", DisplayName = "Khách " + code, Status = "Active" });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = location, CustomerId = customer, Code = "DG-" + code, Name = "Điểm giao " + code, DeliveryWindowFrom = new TimeSpan(11, 30, 0) });
                Guid order = Guid.NewGuid();
                db.Order.Add(new Order { Id = order, OrderNumber = "PH-" + code, OrderNo = "PH-" + code, CustomerId = customer, DeliveryLocationId = location, OrderDate = Today, MealDate = Day, DeliveryDate = Day, Status = "Locked" });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "TD-" + code, Name = "Thực đơn " + code, VersionNo = 1, Status = "Published", EffectiveFrom = Today.AddDays(-30) });
                db.MenuLine.AddRange(
                    new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dishMeat, MealType = "TRUA", DayOfWeek = 1, SequenceNo = 1 },
                    new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dishSoup, MealType = "TRUA", DayOfWeek = 1, SequenceNo = 1 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = menu, MealType = "TRUA", ShiftId = shift, Quantity = 330 });
                var ledger = new InventoryLedgerService(db);
                foreach (var (name, ingredient, unit, cost, qty) in new[] { ("L1", meat, kg, 1000m, 10m), ("L2", meat, kg, 1000m, 20m), ("E1", egg, qua, 3000m, 200m), ("R1", veg, kg, 500m, 10m) })
                {
                    Guid lot = Guid.NewGuid();
                    db.MaterialLot.Add(new MaterialLot
                    {
                        Id = lot, IngredientId = ingredient, LotNumber = name + "-" + code, LotNo = name + "-" + code, ExpiryDate = Day.AddDays(name == "L1" ? 1 : 9),
                        ReceivedDate = Today.AddDays(-3), QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = cost,
                    });
                    await ledger.PostAsync(new InventoryPostRequest
                    {
                        TransactionType = "RECEIPT", TransactionNumber = "NK-" + name + code, WarehouseId = warehouse, IngredientId = ingredient, MaterialLotId = lot, UnitId = unit, QuantityIn = qty, UnitCost = cost,
                    });
                }
            });
            return new Scenario(shift, line, warehouse, meat, egg, plan);
        }

        private static async Task<List<JsonElement>> ReleaseAsync(HttpClient c, Scenario s)
        {
            (await c.PostFormAsync("/api/ProductionPlan/Approve", ("Id", s.Plan))).Ok();
            var detail = (await c.PostFormAsync("/api/ProductionPlan/Release", ("Id", s.Plan), ("ShiftId", s.ShiftId), ("ProductionLineId", s.Line))).Ok();
            return [.. detail.GetProperty("listBatch").EnumerateArray()];
        }

        private static Guid Id(JsonElement e) => e.GetProperty("id").GetGuid();

        private static JsonElement Line(JsonElement board, Guid ingredient) =>
            board.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == ingredient);

        /// <summary>User thường 1 nhóm: quyền Xem các màn <paramref name="view"/>, Thêm (không Sửa) <paramref name="add"/>, Sửa <paramref name="edit"/>.</summary>
        private async Task<Guid> UserAsync(string[] view, string[]? add = null, string[]? edit = null)
        {
            Guid userId = Guid.NewGuid(), group = Guid.NewGuid();
            await _factory.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = userId, UserName = "u656-" + userId.ToString("N")[..6], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "U656-" + group.ToString("N")[..6] });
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

        [Fact]
        public async Task Board_before_issue_shows_required_in_stock_unit_with_fefo_suggestion_and_count_unit_rounded_up()
        {
            var s = await SeedAsync("M1");
            using var c = _factory.CreateAuthorizedClient();
            var batches = await ReleaseAsync(c, s);
            var board = (await c.GetResultAsync($"/api/ProductionBatch/GetMaterialBoard?id={Id(batches[1])}")).Ok();
            board.GetProperty("canIssue").GetBoolean().Should().BeTrue();
            board.GetProperty("tolerancePercent").GetDecimal().Should().Be(2m);
            board.GetProperty("countTotal").GetInt32().Should().Be(2);
            board.GetProperty("countNone").GetInt32().Should().Be(2);
            board.GetProperty("warehouseCount").GetInt32().Should().Be(1);
            var meat = Line(board, s.Meat);
            meat.GetProperty("status").GetString().Should().Be("none");
            meat.GetProperty("required").GetDecimal().Should().Be(10.956m, "mẻ -02 83 phần × 0,1188 ÷ 0,9");
            meat.GetProperty("unitName").GetString().Should().Be("kg");
            meat.GetProperty("storageName").GetString().Should().Be("Mát");
            meat.GetProperty("warehouseId").GetGuid().Should().Be(s.Warehouse, "chưa xuất → kho có tồn nhiều nhất");
            meat.GetProperty("suggestedLot").ValueKind.Should().Be(JsonValueKind.String, meat.GetRawText());
            meat.GetProperty("suggestedLot").GetString().Should().StartWith("L1-M1 · HSD 22/12/2026");
            var egg = Line(board, s.Egg);
            egg.GetProperty("isCountUnit").GetBoolean().Should().BeTrue();
            egg.GetProperty("required").GetDecimal().Should().Be(42m, "41,5 quả → làm tròn lên số nguyên");
        }

        [Fact]
        public async Task Board_after_posted_issue_shows_lots_per_line_and_cost_per_serving()
        {
            var s = await SeedAsync("M2");
            using var c = _factory.CreateAuthorizedClient();
            var batches = await ReleaseAsync(c, s);
            Guid first = Id(batches[0]);
            await c.ScanAllAndPostAsync((await c.PostFormAsync("/api/ProductionBatch/CreateMaterialIssue", ("Id", first), ("WarehouseId", s.Warehouse), ("Post", true))).Ok()); // LOTX-1: hàng tươi quét tem rồi ghi sổ

            var board = (await c.GetResultAsync($"/api/ProductionBatch/GetMaterialBoard?id={first}")).Ok();
            board.GetProperty("countOk").GetInt32().Should().Be(2);
            board.GetProperty("countReceived").GetInt32().Should().Be(2);
            var meat = Line(board, s.Meat);
            (meat.GetProperty("status").GetString(), meat.GetProperty("required").GetDecimal(), meat.GetProperty("issued").GetDecimal(), meat.GetProperty("shortage").GetDecimal())
                .Should().Be(("ok", 11.088m, 11.088m, 0m));
            meat.GetProperty("listLot").EnumerateArray().Select(l => (l.GetProperty("lotNumber").GetString(), l.GetProperty("quantity").GetDecimal(), l.GetProperty("scan").GetString())) // LOTX-1: hàng tươi đã quét tem trước khi ghi sổ
                .Should().BeEquivalentTo([("L1-M2", 10m, "ok"), ("L2-M2", 1.088m, "ok")]);
            var issue = board.GetProperty("listIssue").EnumerateArray().Single();
            issue.GetProperty("status").GetString().Should().Be("Issued");
            issue.GetProperty("lineCount").GetInt32().Should().Be(3);
            issue.GetProperty("warehouseName").GetString().Should().Be("Kho mát M2");

            var cost = (await c.GetResultAsync($"/api/ProductionBatch/GetMaterialCost?id={first}")).Ok();
            cost.GetProperty("estimated").GetBoolean().Should().BeFalse();
            cost.GetProperty("issuedCost").GetDecimal().Should().Be(137088m);
            cost.GetProperty("perServing").GetDecimal().Should().Be(1632m);
            cost.GetProperty("standardPerServing").GetDecimal().Should().Be(1500m);
            cost.GetProperty("differencePercent").GetDecimal().Should().Be(8.8m);
            cost.GetProperty("reason").GetString().Should().Be("Trứng M2 chiếm 92 % chi phí");

            var estimated = (await c.GetResultAsync($"/api/ProductionBatch/GetMaterialCost?id={Id(batches[1])}")).Ok();
            estimated.GetProperty("estimated").GetBoolean().Should().BeTrue();
            estimated.GetProperty("issuedCost").GetDecimal().Should().Be(124500m, "chưa xuất → dự kiến = 1 500 × 83");
        }

        [Fact]
        public async Task Issue_shortage_creates_one_draft_per_warehouse_without_posting_and_skips_lines_already_in_draft()
        {
            var s = await SeedAsync("M3");
            using var c = _factory.CreateAuthorizedClient();
            var batches = await ReleaseAsync(c, s);
            Guid batch = Id(batches[1]);
            var res = await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/ProductionBatch/IssueShortage", new
            {
                id = batch, listLine = new[] { new { ingredientId = s.Meat, quantity = 10.956m }, new { ingredientId = s.Egg, quantity = 41.2m } },
            }));
            res.Ok().GetProperty("listSkipped").GetArrayLength().Should().Be(0, res.Ok().GetRawText());
            var created = res.Ok().GetProperty("listCreated").EnumerateArray().Single();
            created.GetProperty("status").GetString().Should().Be("Draft");
            var lines = await _factory.QueryAsync(db => db.MaterialIssueLine.AsNoTracking().Where(l => l.MaterialIssueId == created.GetProperty("id").GetGuid()).ToListAsync());
            lines.GroupBy(l => l.IngredientId).Select(g => (g.Key, g.Sum(l => l.Quantity))).Should().BeEquivalentTo([(s.Meat, 10.956m), (s.Egg, 42m)], "đơn vị đếm làm tròn lên");
            lines.Should().OnlyContain(l => l.MaterialLotId != null, "FEFO tự phân bổ lô khi lập phiếu nháp – nhân viên kho quét tem đối chiếu");
            (await _factory.QueryAsync(db => db.InventoryTransaction.AsNoTracking().CountAsync(t => t.QuantityOut > 0 && t.WarehouseId == s.Warehouse))).Should().Be(0, "không tự ghi sổ");

            var board = (await c.GetResultAsync($"/api/ProductionBatch/GetMaterialBoard?id={batch}")).Ok();
            board.GetProperty("countDraft").GetInt32().Should().Be(2);
            Line(board, s.Meat).GetProperty("draftIssueNumber").GetString().Should().Be(created.GetProperty("issueNumber").GetString());
            board.GetProperty("listIssue").EnumerateArray().Single().GetProperty("issuedBy").ValueKind.Should().Be(JsonValueKind.Null, "chờ nhân viên kho");

            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/ProductionBatch/IssueShortage", new { id = batch, listLine = new[] { new { ingredientId = s.Meat, quantity = 1m } } })))
                .Fail("đã có trong phiếu nháp");
        }

        [Fact]
        public async Task Permissions_cost_needs_cost_meal_and_shortage_needs_batch_edit_or_issue_add()
        {
            var s = await SeedAsync("M4");
            using var admin = _factory.CreateAuthorizedClient();
            var batches = await ReleaseAsync(admin, s);
            Guid batch = Id(batches[2]);
            object body = new { id = batch, listLine = new[] { new { ingredientId = Guid.NewGuid(), quantity = 1m } } };

            using var viewer = _factory.CreateAuthorizedClient(await UserAsync(["prod-batch"]));
            (await viewer.GetAsync($"/api/ProductionBatch/GetMaterialBoard?id={batch}")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await viewer.GetAsync($"/api/ProductionBatch/GetMaterialCost?id={batch}")).StatusCode.Should().Be(HttpStatusCode.Forbidden, "không có quyền Giá vốn");
            (await viewer.PostAsJsonAsync("/api/ProductionBatch/IssueShortage", body)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            using var costView = _factory.CreateAuthorizedClient(await UserAsync(["prod-batch", "cost-meal"]));
            (await costView.GetAsync($"/api/ProductionBatch/GetMaterialCost?id={batch}")).StatusCode.Should().Be(HttpStatusCode.OK);

            using var storekeeper = _factory.CreateAuthorizedClient(await UserAsync(["prod-batch"], add: ["scm-issue"]));
            (await storekeeper.PostAsJsonAsync("/api/ProductionBatch/IssueShortage", body)).StatusCode.Should().Be(HttpStatusCode.OK, "nhân viên kho: Thêm phiếu xuất (OrGrants)");
            using var cook = _factory.CreateAuthorizedClient(await UserAsync(["prod-batch"], edit: ["prod-batch"]));
            (await cook.PostAsJsonAsync("/api/ProductionBatch/IssueShortage", body)).StatusCode.Should().Be(HttpStatusCode.OK, "bếp trưởng: Sửa mẻ");
        }
    }
}

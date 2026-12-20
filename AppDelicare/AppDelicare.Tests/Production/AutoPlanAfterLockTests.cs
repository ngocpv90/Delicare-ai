using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Production
{
    /// <summary>
    /// BIZ-2.4 (D-77 – B5, C3): chốt đơn theo ngày → hệ thống tự lập kế hoạch SX, tự duyệt + phát hành. Món thiếu công thức khóa / kế hoạch đã sửa tay →
    /// giữ Nháp (HELD) kèm lý do. (Thiếu NL / không kịp giờ chỉ kiểm được trên SQL Server – phát hành thử trong transaction.)
    /// </summary>
    public class AutoPlanAfterLockTests : IClassFixture<InMemoryApiFactory>
    {
        private readonly InMemoryApiFactory _factory;

        public AutoPlanAfterLockTests(InMemoryApiFactory factory) => _factory = factory;

        private static int MenuDay(DateTime d) => d.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;

        /// <summary>Khách + đơn Đã xác nhận 100 suất TRUA ngày <paramref name="day"/> + món (có / không công thức khóa).</summary>
        private async Task<(Guid Order, Guid Dish)> SeedAsync(string code, DateTime day, bool lockedRecipe, decimal stockKg = 0)
        {
            Guid shift = Guid.NewGuid(), dish = Guid.NewGuid(), menu = Guid.NewGuid(), customer = Guid.NewGuid(), order = Guid.NewGuid(), kg = Guid.NewGuid(), ing = Guid.NewGuid();
            await _factory.SeedAsync(async db =>
            {
                db.Shift.Add(new Shift { Id = shift, Code = "T" + code, Name = "Trưa " + code, StartTime = new TimeSpan(10, 30, 0), Status = "Active" });
                db.Dish.Add(new Dish { Id = dish, Code = "M" + code, Name = "Món " + code, Status = "Active" });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "TD" + code, Name = "TĐ " + code, VersionNo = 1, Status = "Published" });
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = "TRUA", DayOfWeek = MenuDay(day), SequenceNo = 1, SortOrder = 1 });
                if (lockedRecipe)
                {
                    db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG" + code, Name = "kg" });
                    db.Ingredient.Add(new Ingredient { Id = ing, Code = "NL" + code, Name = "NL " + code, BaseUnitId = kg });
                    db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish, VersionNo = 1, Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = day.AddDays(-30),
                        LockedAt = day.AddDays(-30), SnapshotJson = JsonSerializer.Serialize(new[] { new { IngredientId = ing, Quantity = 10m, UnitId = kg, SequenceNo = 1 } }) });
                    if (stockKg > 0)
                    {
                        Guid warehouse = Guid.NewGuid(), lot = Guid.NewGuid();
                        db.Warehouse.Add(new Warehouse { Id = warehouse, Code = "W" + code, Name = "Kho " + code, Status = "Active" });
                        db.MaterialLot.Add(new MaterialLot { Id = lot, IngredientId = ing, LotNumber = "L" + code, LotNo = "L" + code, ExpiryDate = day.AddDays(30), ReceivedDate = day.AddDays(-2), QcStatus = "DAT", QualityStatus = "DAT", Status = "Available" });
                        await new InventoryLedgerService(db).PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK" + code, WarehouseId = warehouse, IngredientId = ing, MaterialLotId = lot, UnitId = kg, QuantityIn = stockKg });
                    }
                }
                db.Customer.Add(new Customer { Id = customer, Code = "K" + code, Name = "Khách " + code, DisplayName = "Khách " + code, CIF = "K" + code, CustomerType = "FACTORY", Status = "Active" });
                db.Order.Add(new Order { Id = order, OrderNumber = "DH-" + code, CustomerId = customer, OrderDate = day.AddDays(-3), MealDate = day, DeliveryDate = day, Status = "Confirmed", TotalQuantity = 100 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = menu, MealType = "TRUA", ShiftId = shift, Quantity = 100, LineAmount = 0 });
            });
            return (order, dish);
        }

        private Task<ProductionPlan> PlanAsync(DateTime day)
            => _factory.QueryAsync(db => db.ProductionPlan.AsNoTracking().SingleAsync(p => p.ProductionDate == day && !p.IsDeleted));

        [Fact]
        public async Task Lock_generates_approves_and_releases_the_plan()
        {
            var day = new DateTime(2027, 6, 14);
            _factory.Clock.FixedNow = day.AddDays(-1).AddHours(20).AddMinutes(5);
            var (order, _) = await SeedAsync("AP1", day, lockedRecipe: true, stockKg: 30);
            using var c = _factory.CreateAuthorizedClient();
            var summary = (await c.PostFormAsync("/api/Order/LockByMealDate", ("MealDate", day))).Ok();
            summary.GetProperty("lockedCount").GetInt32().Should().Be(1);
            var auto = summary.GetProperty("autoPlan");
            auto.GetProperty("status").GetString().Should().Be("RELEASED", string.Join("; ", auto.GetProperty("listReason").EnumerateArray().Select(x => x.GetString())));
            auto.GetProperty("productionOrderCount").GetInt32().Should().Be(1);
            var plan = await PlanAsync(day);
            plan.Status.Should().Be("Released");
            string.Join("\n", await _factory.QueryAsync(db => db.AuditChange.AsNoTracking().Where(a => a.IdChange == plan.Id && a.Action == "AutoRun").Select(a => a.Changes).ToListAsync())).Should().Contain("Hệ thống tự duyệt + phát hành", "GAP-COL-1 P2: nhật ký tự chạy");
            (await _factory.QueryAsync(db => db.Order.AsNoTracking().SingleAsync(o => o.Id == order))).Status.Should().Be("InProduction");

            // BIZ-2.5: phiếu xuất Nháp theo ca (số = giữ chỗ 10 kg) → Ghi sổ cả ca.
            var group = (await c.GetResultAsync("/api/MaterialIssue/GetShiftGroups?fromDate=2027-06-01")).ListData.EnumerateArray().Single(g => g.GetProperty("shiftCode").GetString() == "TAP1");
            group.GetProperty("draftCount").GetInt32().Should().Be(1);
            string tag = group.GetProperty("tag").GetString()!;
            var issueLine = await _factory.QueryAsync(db => db.MaterialIssueLine.AsNoTracking().SingleAsync(l => db.MaterialIssue.Any(i => i.Id == l.MaterialIssueId && i.IssueKind == "SHIFT" && i.ShiftCode == "TAP1" && i.ProductionPlanId == plan.Id)));
            issueLine.Quantity.Should().Be(10);
            issueLine.MaterialLotId.Should().NotBeNull("lô FEFO phân bổ sẵn");
            (await c.PostFormAsync("/api/MaterialIssue/PostShift", ("Tag", tag))).Ok().GetInt32().Should().Be(1);
            (await c.PostFormAsync("/api/MaterialIssue/PostShift", ("Tag", tag))).Fail("Không có phiếu xuất Nháp");

            // D-78 (1): đơn chốt muộn (sau khi kế hoạch đã phát hành) – cùng khách / thực đơn, 40 suất → lệnh + mẻ bổ sung, đơn → Đang sản xuất.
            var src = await _factory.QueryAsync(db => db.Order.AsNoTracking().SingleAsync(o => o.Id == order));
            var srcLine = await _factory.QueryAsync(db => db.OrderLine.AsNoTracking().SingleAsync(l => l.OrderId == order));
            Guid late = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.Order.Add(new Order { Id = late, OrderNumber = "DH-AP1-LATE", CustomerId = src.CustomerId, OrderDate = day.AddDays(-1), MealDate = day, DeliveryDate = day, Status = "Locked", TotalQuantity = 40 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = late, MenuId = srcLine.MenuId, MealType = "TRUA", ShiftId = srcLine.ShiftId, Quantity = 40, LineAmount = 0 });
                return Task.CompletedTask;
            });
            using (var scope = _factory.Services.CreateScope())
            {
                var sp = scope.ServiceProvider;
                using (sp.GetRequiredService<AppDelicare.Data.Share.ICurrentActor>().BeginScope(AppDelicare.Data.Share.ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
                {
                    var plans = sp.GetRequiredService<IProductionPlanService>();
                    var sup = await plans.SupplementForOrderAsync(late, "test");
                    (sup.Status, sup.ProductionOrderCount).Should().Be(("RELEASED", 1), string.Join("; ", sup.ListReason));
                    (await plans.SupplementForOrderAsync(late, "test")).ProductionOrderCount.Should().Be(0, "đơn đã Đang sản xuất – không sinh trùng");
                }
            }
            var po = await _factory.QueryAsync(db => db.ProductionOrder.AsNoTracking().SingleAsync(p => p.SourceOrderId == late)); // GAP-COL-1 P2: cột thay thẻ [BO_SUNG:]
            (po.PlannedQty, po.ProductionPlanId).Should().Be((40m, plan.Id));
            po.Note.Should().Contain("Bổ sung sau chốt");
            (await _factory.QueryAsync(db => db.ProductionBatch.CountAsync(b => b.ProductionOrderId == po.Id))).Should().BeGreaterThan(0);
            (await _factory.QueryAsync(db => db.Order.AsNoTracking().SingleAsync(o => o.Id == late))).Status.Should().Be("InProduction");
        }

        /// <summary>SALES3-E05-1 (UAT-FULL-3): chốt 20:00 → kế hoạch tự phát hành → đơn Đang sản xuất ngay. Vẫn xin sửa sau chốt được (trước 23:59):
        /// tăng 100 → 130 duyệt xong chỉ sinh lệnh bổ sung 30 phần (không nấu trùng 130), đơn giữ Đang sản xuất; giảm 130 → 90 ghi số mới, không sinh lệnh.</summary>
        [Fact]
        public async Task In_production_order_can_change_after_cutoff_and_only_delta_is_supplemented()
        {
            var day = new DateTime(2027, 9, 13);
            _factory.Clock.FixedNow = day.AddDays(-1).AddHours(20).AddMinutes(5);
            var (order, _) = await SeedAsync("AP9", day, lockedRecipe: true, stockKg: 50);
            using var c = _factory.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/Order/LockByMealDate", ("MealDate", day))).Ok().GetProperty("autoPlan").GetProperty("status").GetString().Should().Be("RELEASED");
            (await _factory.QueryAsync(db => db.Order.AsNoTracking().SingleAsync(o => o.Id == order))).Status.Should().Be("InProduction");
            Guid line = await _factory.QueryAsync(db => db.OrderLine.AsNoTracking().Where(l => l.OrderId == order).Select(l => l.Id).SingleAsync());
            Task<decimal> Planned() => _factory.QueryAsync(db => db.ProductionOrder.AsNoTracking().Where(p => !p.IsDeleted)
                .Where(p => db.ProductionPlan.Any(pl => pl.Id == p.ProductionPlanId && pl.ProductionDate == day) && p.Status != "Cancelled").SumAsync(p => p.PlannedQty));
            (await Planned()).Should().Be(100m);

            _factory.Clock.FixedNow = day.AddDays(-1).AddHours(21);
            var detail = (await c.GetResultAsync($"/api/Order/GetDetail?id={order}")).Ok();
            detail.GetProperty("allowedActions").EnumerateArray().Select(a => a.GetString()).Should().Contain("requestChange", "đơn Đang sản xuất vẫn xin sửa được tới 23:59");

            async Task ApproveAsync(decimal quantity)
            {
                var r = await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/Order/RequestChange", new { id = order, reasonCode = "KHACH_BAO_MUON", listLine = new[] { new { id = line, quantity } } }));
                r.Ok();
                Guid req = await _factory.QueryAsync(db => db.ApprovalRequest.AsNoTracking().Where(a => a.BusinessId == order && a.RequestStatus == "Pending").Select(a => a.Id).SingleAsync());
                (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", req), ("Approve", true), ("Note", "đồng ý"))).Ok();
            }

            await ApproveAsync(130m);
            (await _factory.QueryAsync(db => db.OrderLine.AsNoTracking().SingleAsync(l => l.Id == line))).Quantity.Should().Be(130m);
            (await _factory.QueryAsync(db => db.Order.AsNoTracking().SingleAsync(o => o.Id == order))).Status.Should().Be("InProduction");
            var sup = await _factory.QueryAsync(db => db.ProductionOrder.AsNoTracking().Where(p => p.SourceOrderId == order).ToListAsync());
            sup.Should().ContainSingle().Which.PlannedQty.Should().Be(30m, "chỉ phần tăng – không nấu trùng 130");
            sup[0].Note.Should().Contain("Tăng suất sau chốt");
            sup[0].Note.Should().Contain("ca Trưa AP9", "SALES3-EV-1: chữ người đọc in tên ca, không in mã ca TAP9");
            (await Planned()).Should().Be(130m);

            await ApproveAsync(90m);
            (await _factory.QueryAsync(db => db.OrderLine.AsNoTracking().SingleAsync(l => l.Id == line))).Quantity.Should().Be(90m);
            (await _factory.QueryAsync(db => db.ProductionOrder.AsNoTracking().CountAsync(p => p.SourceOrderId == order))).Should().Be(1, "giảm suất không sinh lệnh");
            (await _factory.QueryAsync(db => db.Order.AsNoTracking().SingleAsync(o => o.Id == order))).Status.Should().Be("InProduction");
        }

        /// <summary>PLAN3-E06-1 (UAT-FULL-3): kế hoạch tự phát hành lúc chốt (MRP bỏ qua, MaterialRequirement rỗng) → tin 21:00 cho kho phải báo theo giữ chỗ của lệnh đã ra
        /// (cần 10 kg, tồn 5 kg → chưa giữ đủ 1 nguyên liệu, thiếu 5), không còn "Cần 0 · ✅ Đủ".</summary>
        [Fact]
        public async Task Ingredients_tonight_reports_reservation_shortage_when_plan_released_at_cutoff()
        {
            var day = new DateTime(2027, 9, 20);
            _factory.Clock.FixedNow = day.AddDays(-1).AddHours(20).AddMinutes(5);
            await SeedAsync("AP8", day, lockedRecipe: true, stockKg: 5);
            using var c = _factory.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/Order/LockByMealDate", ("MealDate", day))).Ok().GetProperty("autoPlan").GetProperty("status").GetString().Should().Be("RELEASED");
            (await _factory.QueryAsync(db => db.MaterialRequirement.AsNoTracking().CountAsync(m => db.ProductionPlan.Any(p => p.Id == m.ProductionPlanId && p.ProductionDate == day)))).Should().Be(0, "tình huống UAT: MRP bỏ qua");
            using var scope = _factory.Services.CreateScope();
            var job = scope.ServiceProvider.GetServices<AppDelicare.Services.Jobs.IScheduledJob>().Single(j => j.Code == "IngredientsTonight");
            var outcome = await job.RunAsync(day.AddDays(-1).AddHours(21), CancellationToken.None);
            outcome.Message.Should().Contain("1 nguyên liệu").And.Contain("chưa giữ đủ / thiếu 1");
        }

        /// <summary>SX-1 (D-191 b ①): món thiếu công thức chỉ món đó chờ – món khác ra lệnh (PARTIAL, kế hoạch Đã duyệt); Cần xử lý có dòng "Món chờ công thức";
        /// Bếp trưởng khóa công thức (Recipe/Lock) → hệ thống tự ra lệnh món đó, kế hoạch Đã phát hành, hết dòng Cần xử lý.</summary>
        [Fact]
        public async Task Dish_without_locked_recipe_waits_alone_and_is_released_when_recipe_locked()
        {
            var day = new DateTime(2027, 6, 21);
            _factory.Clock.FixedNow = day.AddDays(-1).AddHours(20).AddMinutes(5);
            var (_, waitDish) = await SeedAsync("AP2", day, lockedRecipe: false);
            Guid menu = await _factory.QueryAsync(db => db.MenuLine.AsNoTracking().Where(l => l.DishId == waitDish).Select(l => l.MenuId).SingleAsync());
            Guid okDish = Guid.NewGuid(), kg = Guid.NewGuid(), ing = Guid.NewGuid(), waitRecipe = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.Dish.Add(new Dish { Id = okDish, Code = "MAP2B", Name = "Món AP2B", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KGAP2", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "NLAP2", Name = "NL AP2", BaseUnitId = kg });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = okDish, VersionNo = 1, Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = day.AddDays(-30),
                    LockedAt = day.AddDays(-30), SnapshotJson = JsonSerializer.Serialize(new[] { new { IngredientId = ing, Quantity = 10m, UnitId = kg, SequenceNo = 1 } }) });
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = okDish, MealType = "TRUA", DayOfWeek = MenuDay(day), SequenceNo = 1, SortOrder = 2 }); // MENU-SET-4: cùng menu mặc định (LC1) – dòng không chọn chỉ tính LC1
                return Task.CompletedTask;
            });
            using var c = _factory.CreateAuthorizedClient();
            var auto = (await c.PostFormAsync("/api/Order/LockByMealDate", ("MealDate", day))).Ok().GetProperty("autoPlan");
            auto.GetProperty("status").GetString().Should().Be("PARTIAL", string.Join("; ", auto.GetProperty("listReason").EnumerateArray().Select(x => x.GetString())));
            (auto.GetProperty("dishReleased").GetInt32(), auto.GetProperty("dishTotal").GetInt32()).Should().Be((1, 2));
            auto.GetProperty("listReason").EnumerateArray().Select(x => x.GetString()).Should().Contain(r => r!.Contains("Món chờ công thức: Món AP2"));
            var plan = await PlanAsync(day);
            plan.Status.Should().Be("Approved", "còn món chờ công thức – không giữ cả ngày, không quay về Nháp");
            (await _factory.QueryAsync(db => db.ProductionOrder.CountAsync(o => o.ProductionPlanId == plan.Id && o.DishId == okDish))).Should().Be(1, "món có công thức vẫn ra lệnh");
            (await _factory.QueryAsync(db => db.ProductionOrder.CountAsync(o => o.ProductionPlanId == plan.Id && o.DishId == waitDish))).Should().Be(0);
            string.Join("\n", await _factory.QueryAsync(db => db.AuditChange.AsNoTracking().Where(a => a.IdChange == plan.Id && a.Action == "AutoRun").Select(a => a.Changes).ToListAsync()))
                .Should().Contain("1 / 2 món đã ra lệnh").And.NotContain("KHÔNG tự phát hành");

            var days = (await c.GetResultAsync($"/api/ProductionPlan/GetDays?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}")).Data;
            var d = days.GetProperty("listDay").EnumerateArray().Single();
            (d.GetProperty("dayStatus").GetString(), d.GetProperty("dishReleased").GetInt32(), d.GetProperty("shiftReleased").GetInt32()).Should().Be(("partial", 1, 0), "ca thiếu món = Ra lệnh một phần, không tính là đã ra lệnh");
            var todo = days.GetProperty("listTodo").EnumerateArray().Single(t => t.GetProperty("kind").GetString() == "RECIPE_WAIT");
            (todo.GetProperty("dishName").GetString(), todo.GetProperty("owner").GetString(), todo.GetProperty("action").GetString()).Should().Be(("Món AP2", "Bếp trưởng", "openRecipe"));

            // Bếp trưởng khóa công thức món chờ → tự ra lệnh.
            await _factory.SeedAsync(db =>
            {
                db.Recipe.Add(new Recipe { Id = waitRecipe, DishId = waitDish, VersionNo = 1, VersionCode = "AP2-V1", Status = "Approved", IsActive = false, StandardOutputQty = 100 });
                db.RecipeLine.Add(new RecipeLine { Id = Guid.NewGuid(), RecipeId = waitRecipe, IngredientId = ing, Quantity = 5, UnitId = kg, UomId = kg, SortOrder = 1 });
                return Task.CompletedTask;
            });
            var locked = await c.PostFormAsync("/api/Recipe/Lock", ("Id", waitRecipe), ("EffectiveFrom", day));
            locked.Ok(); locked.Message.Should().Contain("tự ra 1 lệnh sản xuất");
            (await _factory.QueryAsync(db => db.ProductionOrder.CountAsync(o => o.ProductionPlanId == plan.Id && o.DishId == waitDish && o.Status != "Cancelled"))).Should().Be(1);
            (await PlanAsync(day)).Status.Should().Be("Released");
            var after = (await c.GetResultAsync($"/api/ProductionPlan/GetDays?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}")).Data;
            after.GetProperty("listTodo").EnumerateArray().Should().NotContain(t => t.GetProperty("kind").GetString() == "RECIPE_WAIT");
            after.GetProperty("listDay")[0].GetProperty("dayStatus").GetString().Should().Be("released");
        }

        /// <summary>SX-1 (D-191 b ⑤): kế hoạch sửa tay – còn trước ngày chốt → chờ Kế hoạch (PENDING, Cần xử lý "Kế hoạch sửa tay" + nút Phát hành);
        /// tới giờ chốt đơn ngày trước ngày SX → hệ thống phát hành bản đã sửa (không lập lại).</summary>
        [Fact]
        public async Task Hand_edited_plan_waits_for_publish_then_is_released_at_cutoff()
        {
            var day = new DateTime(2027, 6, 28);
            _factory.Clock.FixedNow = day.AddDays(-3).AddHours(9);
            var (orderAp3, dish) = await SeedAsync("AP3", day, lockedRecipe: true);
            Guid planId = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.ProductionPlan.Add(new ProductionPlan { Id = planId, PlanNumber = "KS-AP3", PlanNo = "KS-AP3", ProductionDate = day, PlanDate = day.AddDays(-1), Status = "Draft", Note = "Kế hoạch lập tay" });
                db.ProductionPlanLine.Add(new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = planId, DishId = dish, PlannedQuantity = 120, PlannedQty = 120, Status = "Draft" });
                return Task.CompletedTask;
            });
            using var c = _factory.CreateAuthorizedClient();
            async Task<ProductionAutoPlanModelDto> RunAsync()
            {
                using var scope = _factory.Services.CreateScope();
                var sp = scope.ServiceProvider;
                using (sp.GetRequiredService<AppDelicare.Data.Share.ICurrentActor>().BeginScope(AppDelicare.Data.Share.ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
                {
                    var r = await sp.GetRequiredService<IProductionPlanService>().AutoPlanAfterLockAsync(day);
                    return new(r.Status, r.ProductionOrderCount, string.Join("; ", r.ListWarning.Concat(r.ListReason)));
                }
            }
            var early = await RunAsync(); // Lập lại sớm (3 ngày trước) – chưa tới giờ tự phát hành bản sửa
            early.Status.Should().Be("PENDING");
            early.Text.Should().Contain("đã được sửa tay").And.Contain("Phát hành");
            var todo = (await c.GetResultAsync($"/api/ProductionPlan/GetDays?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}")).Data.GetProperty("listTodo").EnumerateArray()
                .Single(t => t.GetProperty("kind").GetString() == "DRAFT_EDITED");
            (todo.GetProperty("owner").GetString(), todo.GetProperty("action").GetString()).Should().Be(("Kế hoạch", "publish"));

            // Giờ chốt đơn ngày trước ngày SX → phát hành bản sửa tay (120 phần, không lập lại).
            _factory.Clock.FixedNow = day.AddDays(-1).AddHours(20).AddMinutes(5);
            await _factory.SeedAsync(db => { db.Order.Single(o => o.Id == orderAp3).Status = "Locked"; return Task.CompletedTask; }); // job chốt đơn 20:00
            var res = await RunAsync();
            res.Status.Should().Be("RELEASED", res.Text);
            res.Text.Should().Contain("phát hành bản đã sửa");
            (await _factory.QueryAsync(db => db.ProductionPlanLine.AsNoTracking().SingleAsync(l => l.ProductionPlanId == planId))).PlannedQuantity.Should().Be(120, "giữ bản sửa tay");
            (await _factory.QueryAsync(db => db.ProductionOrder.AsNoTracking().Where(o => o.ProductionPlanId == planId).SumAsync(o => o.PlannedQty))).Should().Be(120);
        }

        /// <summary>PLAN-MRP: kế hoạch 0 món do job Tính nhu cầu NL tạo (thực đơn chưa công bố lúc chạy) không phải "sửa tay" → Lập lại dựng lại món và phát hành.</summary>
        [Fact]
        public async Task Mrp_created_empty_plan_is_rebuilt_not_treated_as_hand_edited()
        {
            var day = new DateTime(2027, 7, 12);
            _factory.Clock.FixedNow = day.AddDays(-1).AddHours(23);
            var (order, _) = await SeedAsync("AP6", day, lockedRecipe: true, stockKg: 30);
            await _factory.SeedAsync(db => { db.Order.Single(o => o.Id == order).Status = "Locked"; return Task.CompletedTask; });
            Guid planId = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.ProductionPlan.Add(new ProductionPlan { Id = planId, PlanNumber = "KS-AP6", PlanNo = "KS-AP6", ProductionDate = day, PlanDate = day.AddDays(-1), Status = "Draft",
                    Note = JsonSerializer.Serialize(new { Source = "MRP", CalculatedAt = day.AddDays(-1).AddHours(20).AddMinutes(30), OrderCount = 1, TotalMeals = 100m }) });
                return Task.CompletedTask;
            });
            using var c = _factory.CreateAuthorizedClient();
            var res = (await c.PostFormAsync("/api/ProductionPlan/Recalculate", ("ProductionDate", day))).Ok();
            res.GetProperty("status").GetString().Should().Be("RELEASED", res.ToString());
            string.Join("; ", res.GetProperty("listWarning").EnumerateArray().Select(x => x.GetString())).Should().NotContain("sửa tay");
            (await _factory.QueryAsync(db => db.ProductionPlanLine.AsNoTracking().Where(l => l.ProductionPlanId == planId && !l.IsDeleted).SumAsync(l => l.PlannedQuantity))).Should().Be(100);
        }

        /// <summary>SX-1 (D-191 b ⑤): nút Phát hành (ProductionPlan/Publish) cho kế hoạch Nháp sửa tay.</summary>
        [Fact]
        public async Task Publish_button_releases_a_hand_edited_draft()
        {
            var day = new DateTime(2027, 7, 5);
            _factory.Clock.FixedNow = day.AddDays(-4).AddHours(9);
            var (order, dish) = await SeedAsync("AP4", day, lockedRecipe: true);
            await _factory.SeedAsync(db => { db.Order.Single(o => o.Id == order).Status = "Locked"; return Task.CompletedTask; });
            Guid planId = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.ProductionPlan.Add(new ProductionPlan { Id = planId, PlanNumber = "KS-AP4", PlanNo = "KS-AP4", ProductionDate = day, PlanDate = day.AddDays(-1), Status = "Draft", Note = "Kế hoạch lập tay" });
                db.ProductionPlanLine.Add(new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = planId, DishId = dish, PlannedQuantity = 90, PlannedQty = 90, Status = "Draft" });
                return Task.CompletedTask;
            });
            using var c = _factory.CreateAuthorizedClient();
            var published = await c.PostFormAsync("/api/ProductionPlan/Publish", ("Id", planId));
            published.Ok(); published.Message.Should().Contain("1 / 1 món đã ra lệnh");
            (await _factory.QueryAsync(db => db.ProductionPlan.AsNoTracking().SingleAsync(p => p.Id == planId))).Status.Should().Be("Released");
            (await c.PostFormAsync("/api/ProductionPlan/Publish", ("Id", planId))).Fail("phát hành kế hoạch");
        }

        /// <summary>SX-1: mọi món thiếu công thức → không ra lệnh được gì → kế hoạch về Nháp (còn sinh lại được); khóa công thức → hệ thống tự duyệt + ra lệnh.</summary>
        [Fact]
        public async Task All_dishes_waiting_keep_draft_and_recipe_lock_publishes_the_day()
        {
            var day = new DateTime(2027, 7, 12);
            _factory.Clock.FixedNow = day.AddDays(-1).AddHours(20).AddMinutes(5);
            var (_, dish) = await SeedAsync("AP5", day, lockedRecipe: false);
            using var c = _factory.CreateAuthorizedClient();
            var auto = (await c.PostFormAsync("/api/Order/LockByMealDate", ("MealDate", day))).Ok().GetProperty("autoPlan");
            auto.GetProperty("status").GetString().Should().Be("HELD");
            (await PlanAsync(day)).Status.Should().Be("Draft");
            Guid kg = Guid.NewGuid(), ing = Guid.NewGuid(), recipe = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KGAP5", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "NLAP5", Name = "NL AP5", BaseUnitId = kg });
                db.Recipe.Add(new Recipe { Id = recipe, DishId = dish, VersionNo = 1, VersionCode = "AP5-V1", Status = "Approved", IsActive = false, StandardOutputQty = 100 });
                db.RecipeLine.Add(new RecipeLine { Id = Guid.NewGuid(), RecipeId = recipe, IngredientId = ing, Quantity = 4, UnitId = kg, UomId = kg, SortOrder = 1 });
                return Task.CompletedTask;
            });
            (await c.PostFormAsync("/api/Recipe/Lock", ("Id", recipe), ("EffectiveFrom", day))).Ok();
            (await PlanAsync(day)).Status.Should().Be("Released");
            (await _factory.QueryAsync(db => db.ProductionOrder.CountAsync(o => o.DishId == dish && o.Status != "Cancelled"))).Should().Be(1);
        }

        private sealed record ProductionAutoPlanModelDto(string Status, int Orders, string Text);
    }
}

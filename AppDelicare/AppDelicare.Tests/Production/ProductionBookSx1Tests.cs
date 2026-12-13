using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Production
{
    /// <summary>
    /// SX-1.3 / 1.4 (D-191): Sổ sản xuất (ProductionBatch/GetBook, ExportBook) gom Mẻ · Sản lượng · Hao hụt suất · Lệnh SX theo kỳ;
    /// mục menu Mẻ nấu / Hao hụt ẩn (IsActive = 0) nhưng GIỮ quyền – bếp không phải admin vẫn Ghi hao hụt; mục ẩn khác không cấp quyền (MENU-4.3).
    /// </summary>
    public class ProductionBookSx1Tests
    {
        private static readonly DateTime Today = new(2034, 12, 13);

        private sealed record Ctx(Guid Batch, Guid Kitchen, Guid Stranger);

        private static async Task<Ctx> SeedAsync(InMemoryApiFactory f)
        {
            Guid shift = Guid.NewGuid(), plan = Guid.NewGuid(), order = Guid.NewGuid(), dish = Guid.NewGuid(), done = Guid.NewGuid(), waiting = Guid.NewGuid();
            Guid kitchen = Guid.NewGuid(), stranger = Guid.NewGuid(), gKit = Guid.NewGuid(), gStr = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Shift.Add(new Shift { Id = shift, Code = "TRUA-SB", Name = "Ca trưa SB", StartTime = new TimeSpan(10, 0, 0), Status = "Active" });
                db.Dish.Add(new Dish { Id = dish, Code = "MON-SB", Name = "Cơm gà SB" });
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, PlanNumber = "KH-SB", PlanNo = "KH-SB", PlanDate = Today, ProductionDate = Today, Status = "Released" });
                db.ProductionOrder.Add(new ProductionOrder { Id = order, ProductionOrderNumber = "LS-SB-1", ProductionPlanId = plan, DishId = dish, ShiftId = shift, PlannedQty = 300, PlannedStartDate = Today, Status = "InProgress" });
                db.ProductionBatch.Add(new ProductionBatch { Id = done, BatchNumber = "ME-SB-01", ProductionOrderId = order, DishId = dish, Status = ProductionBatchStatus.Packed, StartDate = Today.AddHours(8), StartTime = Today.AddHours(8), EndTime = Today.AddHours(9), PlannedQuantity = 200, ActualQuantity = 198 });
                db.ProductionBatch.Add(new ProductionBatch { Id = waiting, BatchNumber = "ME-SB-02", ProductionOrderId = order, DishId = dish, Status = ProductionBatchStatus.Planned, StartDate = Today.AddHours(9), PlannedQuantity = 100 });
                db.MealWasteRecord.Add(new MealWasteRecord { Id = Guid.NewGuid(), ProductionBatchId = done, DishId = dish, ShiftId = shift, WasteType = "QC_REJECT", QuantityMeals = 2, OccurredAt = Today.AddHours(9.5), Reason = "[DEMO] SX-1" });

                // Bếp: mục Mẻ nấu ẩn (IsActive = 0) còn dòng quyền Xem + Sửa; người lạ: chỉ có quyền trên mục ẩn KHÔNG giữ quyền (Phương tiện).
                async Task<Guid> Menu(string link, bool active)
                {
                    var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == link);
                    if (m == null)
                    {
                        m = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, LevelShow = 2 };
                        db.ObjectMenu.Add(m);
                    }
                    m.IsActive = active;
                    return m.Id;
                }
                db.User.Add(new User { Id = kitchen, UserName = "sb.kit", IsActive = true });
                db.User.Add(new User { Id = stranger, UserName = "sb.str", IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = gKit, Name = "G-SB-KIT", Code = "SB-KIT" });
                db.UserGroup.Add(new UserGroup { Id = gStr, Name = "G-SB-STR", Code = "SB-STR" });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = kitchen, UserGroupId = gKit });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = stranger, UserGroupId = gStr });
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = gKit, ObjectMenuId = await Menu("#/prod-batch", false), AllowAccess = true, AllowAdd = true, AllowEdit = true });
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = gStr, ObjectMenuId = await Menu("#/log-vehicle", false), AllowAccess = true, AllowAdd = true, AllowEdit = true });
            });
            return new Ctx(done, kitchen, stranger);
        }

        private static InMemoryApiFactory New()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(12);
            return f;
        }

        [Fact]
        public async Task Book_groups_batches_output_waste_and_orders_for_the_period()
        {
            using var f = New();
            var x = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient();

            var d = (await c.GetResultAsync("/api/ProductionBatch/GetBook?From=2034-12-13&To=2034-12-13")).Ok();
            var batches = d.GetProperty("listBatch").EnumerateArray().ToList();
            batches.Select(b => b.GetProperty("batchNumber").GetString()).Should().BeEquivalentTo(["ME-SB-01", "ME-SB-02"]);
            batches.Single(b => b.GetProperty("batchNumber").GetString() == "ME-SB-01").GetProperty("shiftName").GetString().Should().Be("Ca trưa SB");

            var output = d.GetProperty("listOutput").EnumerateArray().Single();
            output.GetProperty("batchCount").GetInt32().Should().Be(2);
            output.GetProperty("batchDone").GetInt32().Should().Be(1);
            output.GetProperty("actualQuantity").GetDecimal().Should().Be(198m);

            var waste = d.GetProperty("listWaste").EnumerateArray().Single();
            waste.GetProperty("batchNumber").GetString().Should().Be("ME-SB-01");
            waste.GetProperty("wasteTypeName").GetString().Should().NotBe("QC_REJECT", "nhãn tiếng Việt, không in mã");
            d.GetProperty("listOrder").EnumerateArray().Single().GetProperty("productionOrderNumber").GetString().Should().Be("LS-SB-1");

            (await c.GetResultAsync("/api/ProductionBatch/GetBook?From=2034-01-01&To=2034-12-13")).Code.Should().Be(400, "tối đa 62 ngày một lần");

            var file = await c.GetAsync("/api/ProductionBatch/ExportBook?From=2034-12-13&To=2034-12-13");
            file.IsSuccessStatusCode.Should().BeTrue();
            file.Content.Headers.ContentType!.MediaType.Should().Contain("spreadsheetml");
            (await file.Content.ReadAsByteArrayAsync()).Length.Should().BeGreaterThan(1000);
        }

        [Fact]
        public async Task Hidden_batch_menu_keeps_kitchen_rights_but_other_hidden_menus_grant_nothing()
        {
            using var f = New();
            var x = await SeedAsync(f);

            using var kit = f.CreateAuthorizedClient(x.Kitchen);
            (await kit.PostFormAsync("/api/ProductionBatch/RecordWaste", ("Id", x.Batch), ("WasteType", "DAMAGED"), ("QuantityMeals", 3), ("Reason", "[DEMO] rơi khay"))).Code
                .Should().Be(200, "Mẻ nấu ẩn menu (SX-1.4) nhưng giữ quyền Sửa – bếp ghi hao hụt từ Sổ sản xuất / Bếp hôm nay");

            using var str = f.CreateAuthorizedClient(x.Stranger);
            var r = await str.GetAsync("/api/Vehicle/GetAll?Page=1&PageSize=5");
            ((int)r.StatusCode).Should().Be(403, "mục ẩn khác (không nằm trong HiddenKeepRights) không tính quyền – MENU-4.3");
        }

        [Fact]
        public async Task Kitchen_today_lists_planned_dishes_waiting_for_a_recipe()
        {
            using var f = New();
            await SeedAsync(f);
            Guid plan = Guid.NewGuid(), noRecipe = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                var shift = await db.Shift.FirstAsync(x => x.Code == "TRUA-SB");
                var dish = await db.Dish.FirstAsync(x => x.Code == "MON-SB");
                db.Dish.Add(new Dish { Id = noRecipe, Code = "MON-SB2", Name = "Canh chua SB" });
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, PlanNumber = "KH-SB2", PlanNo = "KH-SB2", PlanDate = Today, ProductionDate = Today, Status = "Released" });
                db.ProductionPlanLine.Add(new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = plan, DishId = noRecipe, ShiftId = shift.Id, PlannedQuantity = 120 });
                db.ProductionPlanLine.Add(new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = plan, DishId = dish.Id, ShiftId = shift.Id, PlannedQuantity = 300 });
            });
            using var c = f.CreateAuthorizedClient();
            var d = (await c.GetResultAsync("/api/ProductionBatch/GetKitchenToday?ProductionDate=2034-12-13")).Ok();
            var wait = d.GetProperty("listWaitRecipe").EnumerateArray().ToList();
            wait.Select(w => w.GetProperty("dishName").GetString()).Should().Equal(["Canh chua SB"], "món đã có lệnh SX (Cơm gà SB) không nằm trong danh sách chờ công thức");
            wait[0].GetProperty("meals").GetDecimal().Should().Be(120m);
        }
    }
}

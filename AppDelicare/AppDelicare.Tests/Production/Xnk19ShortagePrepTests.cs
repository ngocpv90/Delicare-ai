using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Production
{
    /// <summary>
    /// XNK-1.9 (lỗi §4.3 biên bản XNK-1): ProductionPlan/GetShortage trả 500 khi công thức có mã ĐÃ SƠ CHẾ – lệnh SX giả (ca chưa ra lệnh) thiếu
    /// <c>PlannedStartDate</c> → <c>PrepDemandRules.LoadAsync(…, 0001-01-01)</c> → <c>AddDays(−N)</c> tràn (SQL Server: SqlDateTime overflow).
    /// Tái hiện bằng InMemory: hao hụt sơ chế đo theo N ngày trước ngày làm (<c>MeasuredLossAsync</c>) chạy cả khi không có SQL Server.
    /// </summary>
    public class Xnk19ShortagePrepTests
    {
        [Fact]
        public async Task Shortage_of_plan_whose_recipe_uses_prepped_ingredient_does_not_fail()
        {
            using var _factory = new InMemoryApiFactory();
            _factory.Settings["BusinessRules:Prep:Mode"] = "FULL"; // appsettings gốc (KHO-6) – hao hụt sơ chế đo theo ngày làm
            var day = new DateTime(2032, 6, 14);
            _factory.Clock.FixedNow = day.AddDays(-1).AddHours(9);
            Guid shift = Guid.NewGuid(), dish = Guid.NewGuid(), menu = Guid.NewGuid(), customer = Guid.NewGuid(), order = Guid.NewGuid(), kg = Guid.NewGuid(), raw = Guid.NewGuid(), prepped = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.Shift.Add(new Shift { Id = shift, Code = "TX19", Name = "Trưa X19", StartTime = new TimeSpan(10, 30, 0), Status = "Active" });
                db.Dish.Add(new Dish { Id = dish, Code = "MX19", Name = "Món X19", Status = "Active" });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "TDX19", Name = "TĐ X19", VersionNo = 1, Status = "Published" });
                int dow = day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = "TRUA", DayOfWeek = dow, SequenceNo = 1, SortOrder = 1 });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KGX19", Name = "kg" });
                // Rau cải thô (cần sơ chế) + mã đã sơ chế trỏ mã thô; công thức dùng mã đã sơ chế, không NCC nào bán mã sơ chế → quy về mã thô.
                db.Ingredient.Add(new Ingredient { Id = raw, Code = "RCX19", Name = "Rau cải X19", BaseUnitId = kg, RequiresPrep = true, StandardWastePercent = 10 });
                db.Ingredient.Add(new Ingredient { Id = prepped, Code = "RCX19-SC", Name = "Rau cải X19 (sơ chế)", BaseUnitId = kg, ProcessState = "PREPPED", SourceIngredientId = raw });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish, VersionNo = 1, Status = "Locked", IsActive = true, StandardOutputQty = 100, EffectiveFrom = day.AddDays(-30),
                    LockedAt = day.AddDays(-30), SnapshotJson = JsonSerializer.Serialize(new[] { new { IngredientId = prepped, Quantity = 3m, UnitId = kg, SequenceNo = 1 } }) });
                db.Customer.Add(new Customer { Id = customer, Code = "KX19", Name = "Khách X19", DisplayName = "Khách X19", CIF = "KX19", CustomerType = "FACTORY", Status = "Active" });
                db.Order.Add(new Order { Id = order, OrderNumber = "DH-X19", CustomerId = customer, OrderDate = day.AddDays(-3), MealDate = day, DeliveryDate = day, Status = "Locked", TotalQuantity = 1000 });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = menu, MealType = "TRUA", ShiftId = shift, Quantity = 1000, LineAmount = 0 });
                return Task.CompletedTask;
            });
            using var c = _factory.CreateAuthorizedClient();
            // Còn đơn mở khác trong ngày thì Recalculate chỉ lập Nháp – ở đây chỉ một đơn Đã chốt: có thể tự ra lệnh; dùng Generate để chắc chắn còn ca chưa ra lệnh (lệnh giả).
            var g = (await c.PostFormAsync("/api/ProductionPlan/Generate", ("ProductionDate", day))).Ok();
            Guid plan = g.GetProperty("productionPlan").GetProperty("id").GetGuid();

            var s = (await c.GetResultAsync($"/api/ProductionPlan/GetShortage?id={plan}")).Ok();

            s.GetProperty("listLine").EnumerateArray().Select(l => l.GetProperty("ingredientId").GetGuid()).Should().Contain(id => id == prepped || id == raw,
                "nguyên liệu sơ chế của ca chưa ra lệnh phải có trong danh sách thiếu (trước XNK-1.9: 500)");
        }
    }
}

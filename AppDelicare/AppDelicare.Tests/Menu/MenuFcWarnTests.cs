using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// MENU-FC (13/12/2026 – PROPOSED): cờ <c>BusinessRules:MenuFcBlocksSubmit</c>. true = suất FC vượt khóa Gửi duyệt (D-179 c như cũ);
    /// false = chỉ cảnh báo (FC vẫn đếm) – gửi duyệt được khi hết ô trống / thiếu công thức.
    /// </summary>
    public class MenuFcWarnTests
    {
        private static readonly DateTime Week = new(2034, 9, 11);   // thứ Hai

        private static async Task<(InMemoryApiFactory F, Guid MenuId)> SeedAsync(bool block)
        {
            var f = new InMemoryApiFactory();
            f.Settings["BusinessRules:MenuFcBlocksSubmit"] = block ? "true" : "false";
            f.Clock.FixedNow = Week.AddDays(-7).AddHours(6);
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            Guid cat = Guid.NewGuid(), dish = Guid.NewGuid(), cus = Guid.NewGuid(), menu = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.DishCategory.Add(new DishCategory { Id = cat, Code = "FC" + k, Name = "Món chính " + k });
                // Giá vốn 30.000 / giá bán 40.000 = 75 % > 55 %.
                db.Dish.Add(new Dish { Id = dish, Code = "DFC" + k, Name = "Bò nướng " + k, DishCategoryId = cat, StandardCost = 30000m, Status = "Active" });
                db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish, VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                db.Customer.Add(new Customer { Id = cus, Code = "FC" + k, Name = "Khách " + k, DisplayName = "Khách " + k, CIF = "FC" + k, CustomerType = "BUSINESS", Status = "Active" });
                var ct = new Contract { Id = Guid.NewGuid(), CustomerId = cus, ContractNumber = "HD-FC" + k, Status = "Active", EffectiveFrom = new DateTime(2034, 1, 1) };
                db.Contract.Add(ct);
                db.ContractMeal.Add(new ContractMeal { Id = Guid.NewGuid(), ContractId = ct.Id, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "NU-FC-" + k, Name = "Tuần FC", VersionNo = 1, Status = "Draft", MenuType = "COMMON", EffectiveFrom = Week, EffectiveTo = Week.AddDays(6) });
                for (int day = 1; day <= 7; day++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = "TRUA", SequenceNo = 1, DayOfWeek = day, SortOrder = 0, PortionQty = 1 });
                }
                return Task.CompletedTask;
            });
            return (f, menu);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Fc_over_target_blocks_submit_only_when_flag_on(bool block)
        {
            var (f, menuId) = await SeedAsync(block);
            using (f)
            {
                using var c = f.CreateAuthorizedClient();
                var w = (await c.GetResultAsync($"/api/Menu/GetWeek?WeekStart={Week:yyyy-MM-dd}")).Ok();
                w.GetProperty("emptyCells").GetInt32().Should().Be(0);
                w.GetProperty("missingRecipe").GetInt32().Should().Be(0);
                w.GetProperty("fcOver").GetInt32().Should().BeGreaterThan(0, "75 % > 55 % – vẫn đếm để cảnh báo");
                w.GetProperty("canSubmit").GetBoolean().Should().Be(!block);
                var submit = await c.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId));
                if (block)
                {
                    submit.Fail("Chưa gửi duyệt được");
                }
                else
                {
                    submit.Ok();
                }
            }
        }
    }
}

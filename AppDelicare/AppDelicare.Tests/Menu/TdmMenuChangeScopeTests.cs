using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// TDM-1 (D-224 l, m): đổi món trên ô thực đơn tuần áp đúng bữa + lựa chọn, cho mọi suất hiện có (kể cả suất tăng sau khi đổi);
    /// tin báo khách / kế hoạch sản xuất / nhu cầu mua dùng cùng một hàm "món sau đổi"; hộp đổi món báo phiếu mua đã gom nguyên liệu món cũ.
    /// TDM-0: viết đỏ trước (3 lỗi), TDM-1 sửa cho xanh.
    /// </summary>
    public class TdmMenuChangeScopeTests(InMemoryApiFactory factory) : IClassFixture<InMemoryApiFactory>
    {
        private sealed record Seed(string K, Guid Menu, Guid Old, Guid New, Guid Ing, Guid Order, Guid LunchLine, Guid DinnerLine, Guid S1, Guid S2, DateTime Day);

        /// <summary>Thực đơn chung tuần <paramref name="week"/>: món cũ ở Trưa và (nếu <paramref name="dinner"/>) Tối thứ Tư; 1 khách, 1 đơn Trưa 100 (ca S1) + Tối 30 (ca S2).</summary>
        private async Task<Seed> SeedAsync(DateTime week, bool dinner)
        {
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            factory.Clock.FixedNow = week.AddDays(-3).AddHours(9);
            Guid cat = Guid.NewGuid(), dOld = Guid.NewGuid(), dNew = Guid.NewGuid(), ing = Guid.NewGuid(), menu = Guid.NewGuid(), cus = Guid.NewGuid(), loc = Guid.NewGuid(), order = Guid.NewGuid();
            Guid lunch = Guid.NewGuid(), dinnerLine = Guid.NewGuid(), s1 = Guid.NewGuid(), s2 = Guid.NewGuid();
            DateTime day = week.AddDays(2);
            await factory.SeedAsync(db =>
            {
                db.Shift.AddRange(new Shift { Id = s1, Code = "T1" + k, Name = "Ca trưa " + k }, new Shift { Id = s2, Code = "T2" + k, Name = "Ca tối " + k });
                db.DishCategory.Add(new DishCategory { Id = cat, Code = "TD" + k, Name = "Món chính " + k });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "NL" + k, Name = "Thịt gà " + k });
                foreach (var (id, name) in new[] { (dOld, "Gà kho " + k), (dNew, "Cá kho " + k) })
                {
                    db.Dish.Add(new Dish { Id = id, Code = "D" + id.ToString("N")[..6], Name = name, DishCategoryId = cat, StandardCost = 12000, Status = "Active" });
                    var recipe = new Recipe { Id = Guid.NewGuid(), DishId = id, VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 };
                    db.Recipe.Add(recipe);
                    if (id == dOld)
                    {
                        db.RecipeLine.Add(new RecipeLine { Id = Guid.NewGuid(), RecipeId = recipe.Id, IngredientId = ing, Quantity = 0.1m, UomId = Guid.NewGuid(), UnitId = Guid.NewGuid() });
                    }
                }
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "NU-TD-" + k, Name = "Chung", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = week, EffectiveTo = week.AddDays(6) });
                db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dOld, MealType = "TRUA", SequenceNo = 1, DayOfWeek = 3, SortOrder = 0, PortionQty = 1 });
                if (dinner)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dOld, MealType = "TOI", SequenceNo = 1, DayOfWeek = 3, SortOrder = 0, PortionQty = 1 });
                }
                db.Customer.Add(new Customer { Id = cus, Code = "TD" + k, Name = "Khách TD" + k, DisplayName = "TD" + k, CIF = "TD" + k, CustomerType = "BUSINESS", Status = "Active" });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = loc, CustomerId = cus, Code = "TD" + k + "-A", Name = "Xưởng TD" + k });
                var ct = new Contract { Id = Guid.NewGuid(), CustomerId = cus, ContractNumber = "HD-TD" + k, Status = "Active", EffectiveFrom = new DateTime(2034, 1, 1) };
                db.Contract.Add(ct);
                Guid mLunch = Guid.NewGuid(), mDinner = Guid.NewGuid();
                db.ContractMeal.AddRange(new ContractMeal { Id = mLunch, ContractId = ct.Id, MealType = "TRUA", MealName = "Trưa", UnitPrice = 40000 },
                    new ContractMeal { Id = mDinner, ContractId = ct.Id, MealType = "TOI", MealName = "Tối", UnitPrice = 40000 });
                db.Order.Add(new Order { Id = order, CustomerId = cus, DeliveryLocationId = loc, OrderNumber = "DH-TD-" + k, OrderDate = week.AddDays(-3), MealDate = day, DeliveryDate = day, Status = "Confirmed", TotalQuantity = dinner ? 130 : 100 });
                db.OrderLine.Add(new OrderLine { Id = lunch, OrderId = order, MenuId = menu, ContractMealId = mLunch, MealType = "TRUA", MenuOptionNo = 1, ShiftId = s1, Quantity = 100 });
                if (dinner)
                {
                    db.OrderLine.Add(new OrderLine { Id = dinnerLine, OrderId = order, MenuId = menu, ContractMealId = mDinner, MealType = "TOI", MenuOptionNo = 1, ShiftId = s2, Quantity = 30 });
                }
                return Task.CompletedTask;
            });
            return new Seed(k, menu, dOld, dNew, ing, order, lunch, dinnerLine, s1, s2, day);
        }

        private Task<List<ProductionRules.DishDemand>> DemandsAsync(DateTime day)
            => factory.QueryAsync(async db => (await ProductionRules.DishDemandsAsync(db, day, ["Confirmed"], new BusinessRulesOptions())).Demands);

        private async Task<string> NoticeTextAsync(HttpClient c, Seed s)
        {
            var notice = (await c.GetResultAsync($"/api/Order/GetNotice?MealDate={s.Day:yyyy-MM-dd}")).Ok();
            return notice.GetProperty("listCustomer").EnumerateArray().Single(x => x.GetProperty("customerName").GetString()!.Contains("TD" + s.K)).GetProperty("text").GetString()!;
        }

        /// <summary>AC 1: món có ở cả Trưa và Tối – đổi ở Tối không đổi Trưa (sản xuất / mua theo ca, tin báo khách).</summary>
        [Fact]
        public async Task Change_at_dinner_does_not_touch_lunch()
        {
            var s = await SeedAsync(new DateTime(2034, 7, 3), dinner: true);
            using var c = factory.CreateAuthorizedClient();
            var r = await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/MenuChangeRequest/CreateForCell",
                new { menuId = s.Menu, mealType = "TOI", optionNo = 1, day = 3, originalDishId = s.Old, requestedDishId = s.New, reasonCode = "SHORTAGE" }));
            r.Ok().GetProperty("request").GetProperty("requestStatus").GetString().Should().Be("Approved");

            var demands = await DemandsAsync(s.Day);
            demands.Where(d => d.DishId == s.New).Should().OnlyContain(d => d.ShiftId == s.S2, "món mới chỉ ở bữa Tối (ca S2)");
            demands.Where(d => d.DishId == s.New).Sum(d => d.Quantity).Should().Be(30);
            demands.Where(d => d.DishId == s.Old).Should().OnlyContain(d => d.ShiftId == s.S1);
            demands.Where(d => d.DishId == s.Old).Sum(d => d.Quantity).Should().Be(100, "Trưa giữ món cũ");

            string text = await NoticeTextAsync(c, s);
            text.Should().Contain("Thực đơn trưa: Gà kho " + s.K).And.Contain("Thực đơn tối: Cá kho " + s.K);
            text.Should().NotContain("Thực đơn tối: Gà kho");
        }

        /// <summary>AC 2 + 3: đổi lúc 100 suất, sau tăng lên 130 – cả 130 suất dùng món mới; tin báo không còn tên món cũ.</summary>
        [Fact]
        public async Task Change_applies_to_portions_added_after_the_change()
        {
            var s = await SeedAsync(new DateTime(2034, 7, 17), dinner: false);
            using var c = factory.CreateAuthorizedClient();
            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/MenuChangeRequest/CreateForCell",
                new { menuId = s.Menu, mealType = "TRUA", optionNo = 1, day = 3, originalDishId = s.Old, requestedDishId = s.New, reasonCode = "SHORTAGE" }))).Ok();
            await factory.SeedAsync(async db =>
            {
                var line = await db.OrderLine.SingleAsync(l => l.Id == s.LunchLine);
                line.Quantity = 130;
            });

            var demands = await DemandsAsync(s.Day);
            demands.Where(d => d.DishId == s.New).Sum(d => d.Quantity).Should().Be(130, "đổi món áp cho mọi suất của bữa, không giữ số suất lúc gửi");
            demands.Should().NotContain(d => d.DishId == s.Old);

            string text = await NoticeTextAsync(c, s);
            text.Should().Contain("Cá kho " + s.K).And.NotContain("Gà kho " + s.K);
        }

        /// <summary>AC 3: đổi món khi phiếu mua đã gom nguyên liệu món cũ → hộp đổi món báo số phiếu.</summary>
        [Fact]
        public async Task Preview_warns_purchase_slips_already_holding_old_dish_ingredients()
        {
            var s = await SeedAsync(new DateTime(2034, 7, 31), dinner: false);
            string slipNo = "PM-TD-" + s.K;
            await factory.SeedAsync(db =>
            {
                var pr = new PurchaseRequest { Id = Guid.NewGuid(), RequestNo = slipNo, RequestNumber = slipNo, RequestDate = s.Day.AddDays(-3), RequiredDate = s.Day, Status = "PendingApproval", RequestKind = "SLIP" };
                db.PurchaseRequest.Add(pr);
                db.PurchaseRequestLine.Add(new PurchaseRequestLine { Id = Guid.NewGuid(), PurchaseRequestId = pr.Id, IngredientId = s.Ing, Quantity = 10, UomId = Guid.NewGuid(), UnitId = Guid.NewGuid(), RequiredDate = s.Day });
                return Task.CompletedTask;
            });
            using var c = factory.CreateAuthorizedClient();
            var pre = (await c.GetResultAsync($"/api/MenuChangeRequest/GetCellPreview?MenuId={s.Menu}&MealType=TRUA&OptionNo=1&Day=3&OriginalDishId={s.Old}&RequestedDishId={s.New}")).Ok();
            pre.GetProperty("listSlip").EnumerateArray().Select(x => x.GetString()).Should().Contain(slipNo);
        }
    }
}

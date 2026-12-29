using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// TDM-7 (D-224 o): Đăng ký suất tuần – "Lấy menu riêng của khách từ tuần trước". Xem trước danh sách (dòng không chép được ghi lý do),
    /// chỉ chép menu còn đủ công thức khóa + bữa có phục vụ; chép = chuyển suất từ Mặc định như thêm menu từng ô; ngày chưa nhập suất lấy luôn số tuần trước.
    /// </summary>
    public class TdmCopySetsTests
    {
        private static readonly DateTime Monday = new(2035, 6, 4);   // thứ Hai tuần chép tới; tuần trước = 28/05

        [Fact]
        public async Task Copy_previous_week_customer_menus_previews_reasons_and_moves_portions()
        {
            var f = new InMemoryApiFactory();
            // KHT-FINAL (D-231): test viết theo luồng khi công tắc TẮT (quay lui khẩn cấp) – đặt rõ, không dựa mặc định (nay là bật).
            f.Settings["BusinessRules:WeekPlan:Enabled"] = "false";
            using (f)
            {
                f.Clock.FixedNow = Monday.AddDays(-14).AddHours(10);
                string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
                Guid customer = Guid.NewGuid(), loc = Guid.NewGuid(), contract = Guid.NewGuid(), trua = Guid.NewGuid(), cat = Guid.NewGuid(), rice = Guid.NewGuid();
                var dish = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
                var sets = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
                Guid prevWeek = Guid.NewGuid(), thisWeek = Guid.NewGuid();
                await f.SeedAsync(async db =>
                {
                    if (!await db.Shift.AnyAsync(s => s.Code == "TRUA"))
                    {
                        db.Shift.Add(new Shift { Id = Guid.NewGuid(), Code = "TRUA", Name = "Ca TRUA" });
                    }
                    db.DishCategory.Add(new DishCategory { Id = cat, Code = "CPS" + k, Name = "Món chính" });
                    db.Customer.Add(new Customer { Id = customer, Code = "CPS" + k, Name = "Khách CPS " + k, CIF = "CPS" + k, CustomerType = "BUSINESS", DisplayName = "CPS " + k, Status = "Active" });
                    db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = loc, CustomerId = customer, Code = "CPS-A" + k, Name = "Nhà máy A" });
                    db.Contract.Add(new Contract { Id = contract, CustomerId = customer, ContractNumber = "HD-CPS" + k, Status = "Active", EffectiveFrom = new DateTime(2035, 1, 1) });
                    db.ContractMeal.Add(new ContractMeal { Id = trua, ContractId = contract, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
                    db.Dish.Add(new Dish { Id = rice, Code = "CPR" + k, Name = "Cơm " + k, DishCategoryId = cat, StandardCost = 3000m, Status = "Active" });
                    db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = rice, VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                    string[] names = ["Gà nấu nấm", "Bò sốt vang", "Thịt luộc", "Cá kho"];
                    for (int i = 0; i < 4; i++)
                    {
                        db.Dish.Add(new Dish { Id = dish[i], Code = $"CP{i}{k}", Name = $"{names[i]} {k}", DishCategoryId = cat, StandardCost = 10000m, Status = "Active" });
                        db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = dish[i], VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                        db.Menu.Add(new Model.Entity.Menu { Id = sets[i], Code = $"MS-8{i}{k}", Name = $"Menu {names[i]} {k}", VersionNo = 1, Status = "Active", MenuType = "SET", MealTypes = "TRUA" });
                        db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = sets[i], DishId = dish[i], MealType = "TRUA", SortOrder = 0, PortionQty = 1 });
                        db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = sets[i], DishId = rice, MealType = "TRUA", SortOrder = 1, PortionQty = 1 });
                    }
                    foreach (var (id, mon, note) in new[] { (prevWeek, Monday.AddDays(-7), (string?)null), (thisWeek, Monday, "[Không phục vụ] 3TRUA") })
                    {
                        db.Menu.Add(new Model.Entity.Menu { Id = id, Code = "NU-CPS" + id.ToString("N")[..4], Name = "Thực đơn chung CPS", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = mon, EffectiveTo = mon.AddDays(6), Note = note });
                        for (int day = 1; day <= 7; day++)
                        {
                            db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = id, DishId = dish[0], MealType = "TRUA", SequenceNo = 1, DayOfWeek = day, SortOrder = 0, PortionQty = 1, SourceMenuId = sets[0] });
                            db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = id, DishId = rice, MealType = "TRUA", SequenceNo = 1, DayOfWeek = day, SortOrder = 1, PortionQty = 1, SourceMenuId = sets[0] });
                        }
                    }
                });
                using var c = f.CreateAuthorizedClient();
                async Task<LegacyResult> Post(string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));
                Task<LegacyResult> Default(DateTime week, DateTime date, decimal qty)
                    => Post("/api/Order/SaveWeek", new { customerId = customer, deliveryLocationId = loc, weekStart = week, listCell = new[] { new { mealDate = date, contractMealId = trua, menuOptionNo = 1, quantity = qty } } });
                Task<LegacyResult> Add(DateTime date, Guid set, decimal qty)
                    => Post("/api/Order/SaveWeekSet", new { customerId = customer, deliveryLocationId = loc, mealDate = date, contractMealId = trua, setId = set, quantity = qty });

                // Tuần trước: T2 100 (B 30, C 10) · T3 80 (B 30, D 5) · T4 60 (B 20) · T5 50 (B 40).
                DateTime p = Monday.AddDays(-7);
                foreach (var (d, q) in new[] { (0, 100m), (1, 80m), (2, 60m), (3, 50m) })
                {
                    (await Default(p, p.AddDays(d), q)).Ok();
                }
                (await Add(p, sets[1], 30)).Ok();
                (await Add(p, sets[2], 10)).Ok();
                (await Add(p.AddDays(1), sets[1], 30)).Ok();
                (await Add(p.AddDays(1), sets[3], 5)).Ok();
                (await Add(p.AddDays(2), sets[1], 20)).Ok();
                (await Add(p.AddDays(3), sets[1], 40)).Ok();
                // Sau đó: món của menu C mở lại công thức (chưa khóa), menu D ngừng dùng. Tuần này đã nhập T2 100, T5 20; T3 chưa nhập; T4 Không phục vụ.
                await f.SeedAsync(async db =>
                {
                    (await db.Recipe.FirstAsync(r => r.DishId == dish[2])).Status = "Draft";
                    (await db.Menu.FirstAsync(m => m.Id == sets[3])).Status = "Inactive";
                });
                (await Default(Monday, Monday, 100)).Ok();
                (await Default(Monday, Monday.AddDays(3), 20)).Ok();

                string q0 = $"customerId={customer}&deliveryLocationId={loc}&weekStart={Monday:yyyy-MM-dd}";
                var preview = (await c.GetResultAsync("/api/Order/GetCopyPreviousSets?" + q0)).Ok();
                var items = preview.GetProperty("listItem").EnumerateArray().ToList();
                items.Should().HaveCount(6);
                JsonElement Item(int day, Guid set) => items.Single(x => x.GetProperty("mealDate").GetDateTime() == Monday.AddDays(day) && x.GetProperty("setId").GetGuid() == set);
                Item(0, sets[1]).GetProperty("canCopy").GetBoolean().Should().BeTrue();
                Item(0, sets[2]).GetProperty("reason").GetString().Should().Contain("Thịt luộc").And.Contain("chưa có công thức khóa");
                Item(1, sets[3]).GetProperty("reason").GetString().Should().Be("Menu đã ngừng dùng");
                Item(1, sets[1]).GetProperty("canCopy").GetBoolean().Should().BeTrue();
                Item(1, sets[1]).GetProperty("reason").GetString().Should().Contain("Lấy luôn số suất tuần trước (80)");
                Item(2, sets[1]).GetProperty("reason").GetString().Should().Be("Bữa Không phục vụ");
                Item(3, sets[1]).GetProperty("reason").GetString().Should().Contain("Mặc định chỉ còn 20 suất – cần 40");
                preview.GetProperty("canCopyCount").GetInt32().Should().Be(2);
                (await f.QueryAsync(db => db.OrderLine.AsNoTracking().CountAsync(l => l.MenuOptionNo > 1 && !l.IsDeleted && l.Quantity > 0 && db.Order.Any(o => o.Id == l.OrderId && o.MealDate >= Monday))))
                    .Should().Be(0, "xem trước không ghi");

                var done = await LegacyResult.ReadAsync(await c.PostAsync("/api/Order/CopyPreviousSets", new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["CustomerId"] = customer.ToString(), ["DeliveryLocationId"] = loc.ToString(), ["WeekStart"] = Monday.ToString("yyyy-MM-dd"),
                })));
                done.Ok();
                done.Message.Should().Contain("Đã chép 2 / 6");
                var lines = await f.QueryAsync(db => (from o in db.Order.AsNoTracking() join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                                                      where o.DeliveryLocationId == loc && o.MealDate >= Monday && !l.IsDeleted
                                                      select new { o.MealDate, l.MenuOptionNo, l.Quantity }).ToListAsync());
                lines.Where(l => l.MealDate == Monday).Sum(l => l.Quantity).Should().Be(100, "tổng bữa không đổi");
                lines.Where(l => l.MealDate == Monday && l.MenuOptionNo > 1).Sum(l => l.Quantity).Should().Be(30);
                lines.Where(l => l.MealDate == Monday.AddDays(1)).Sum(l => l.Quantity).Should().Be(80, "ngày chưa nhập lấy số tuần trước");
                lines.Where(l => l.MealDate == Monday.AddDays(1) && l.MenuOptionNo > 1).Sum(l => l.Quantity).Should().Be(30);
                lines.Where(l => l.MealDate == Monday.AddDays(2)).Sum(l => l.Quantity).Should().Be(0, "bữa Không phục vụ không nhận suất");
                lines.Where(l => l.MealDate == Monday.AddDays(3) && l.MenuOptionNo > 1).Sum(l => l.Quantity).Should().Be(0);

                // Bấm lần 2: menu đã có → không chép trùng.
                var again = (await c.GetResultAsync("/api/Order/GetCopyPreviousSets?" + q0)).Ok();
                again.GetProperty("canCopyCount").GetInt32().Should().Be(0);
                again.GetProperty("listItem").EnumerateArray().Count(x => x.GetProperty("reason").GetString() == "Tuần này đã có menu này").Should().Be(2);
            }
        }
    }
}

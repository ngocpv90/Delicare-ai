using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Jobs;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// TDM-4 (D-224 g, k, m, n): bữa Không phục vụ không nhận suất qua mọi đường (đăng ký tuần, sửa đơn); bữa có suất mà chưa có món → cảnh báo đỏ ở
    /// Đăng ký suất tuần, Đơn hàng theo ngày, tin báo khách; cột Menu hiện món chính; bổ sung món sau công bố → COO duyệt → thêm món cho mọi suất của bữa,
    /// sau 20:00 hôm trước báo "không kịp mua"; nhắc 18:00 bữa chưa có món, thứ Sáu 09:00 COO / 15:00 CEO – chạy lại không nhắc trùng.
    /// </summary>
    public class TdmOrderRulesTests
    {
        private static readonly DateTime Monday = new(2035, 4, 9);

        private sealed record Seed(InMemoryApiFactory F, Guid Customer, Guid Loc, Guid Trua, Guid Toi, Guid Week, Guid Main, Guid Rice, Guid Extra, Guid Extra2, string K);

        /// <summary>Hợp đồng TRUA + TOI; thực đơn chung Đã công bố: Trưa cả tuần = món chính + cơm, Tối chưa có món; Trưa thứ Tư = Không phục vụ.</summary>
        private static async Task<Seed> SeedAsync()
        {
            var f = new InMemoryApiFactory();
            // KHT-FINAL (D-231): test viết theo luồng khi công tắc TẮT (quay lui khẩn cấp) – đặt rõ, không dựa mặc định (nay là bật).
            f.Settings["BusinessRules:WeekPlan:Enabled"] = "false";
            f.Clock.FixedNow = Monday.AddDays(-7).AddHours(10);
            string k = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            Guid customer = Guid.NewGuid(), loc = Guid.NewGuid(), contract = Guid.NewGuid(), trua = Guid.NewGuid(), toi = Guid.NewGuid(), week = Guid.NewGuid();
            Guid catMain = Guid.NewGuid(), catRice = Guid.NewGuid(), main = Guid.NewGuid(), rice = Guid.NewGuid(), extra = Guid.NewGuid(), extra2 = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                foreach (var code in new[] { "TRUA", "TOI" })
                {
                    if (!await db.Shift.AnyAsync(s => s.Code == code))
                    {
                        db.Shift.Add(new Shift { Id = Guid.NewGuid(), Code = code, Name = "Ca " + code });
                    }
                }
                db.DishCategory.AddRange(new DishCategory { Id = catMain, Code = "TOM" + k, Name = "Món chính" }, new DishCategory { Id = catRice, Code = "TOC" + k, Name = "Món cơm" });
                db.Customer.Add(new Customer { Id = customer, Code = "TO" + k, Name = "Khách TDM " + k, CIF = "TO" + k, CustomerType = "BUSINESS", DisplayName = "TDM " + k, Status = "Active" });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = loc, CustomerId = customer, Code = "TO-A" + k, Name = "Nhà máy A" });
                db.Contract.Add(new Contract { Id = contract, CustomerId = customer, ContractNumber = "HD-TO" + k, Status = "Active", EffectiveFrom = new DateTime(2035, 1, 1) });
                db.ContractMeal.AddRange(new ContractMeal { Id = trua, ContractId = contract, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 },
                    new ContractMeal { Id = toi, ContractId = contract, MealType = "TOI", MealName = "Suất tối", UnitPrice = 40000 });
                foreach (var (id, name, cat) in new[] { (main, "Gà kho " + k, catMain), (rice, "Cơm trắng " + k, catRice), (extra, "Cá rán " + k, catMain), (extra2, "Đậu sốt " + k, catMain) })
                {
                    db.Dish.Add(new Dish { Id = id, Code = "D" + id.ToString("N")[..6], Name = name, DishCategoryId = cat, StandardCost = 5000m, Status = "Active" });
                    db.Recipe.Add(new Recipe { Id = Guid.NewGuid(), DishId = id, VersionNo = 1, Status = "Locked", IsActive = true, YieldQuantity = 1 });
                }
                db.Menu.Add(new Model.Entity.Menu
                {
                    Id = week, Code = "NU-TO" + k, Name = "Thực đơn chung TDM", VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = Monday, EffectiveTo = Monday.AddDays(6),
                    Note = "[Kiểu lập] MON\n[Không phục vụ] 3TRUA", // tuần kiểu Chọn từng món (TDM-QĐ20: cột Menu hiện món chính chỉ ở kiểu này)
                });
                for (int day = 1; day <= 7; day++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = week, DishId = main, MealType = "TRUA", SequenceNo = 1, DayOfWeek = day, SortOrder = 0, PortionQty = 1 });
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = week, DishId = rice, MealType = "TRUA", SequenceNo = 1, DayOfWeek = day, SortOrder = 1, PortionQty = 1 });
                }
            });
            return new Seed(f, customer, loc, trua, toi, week, main, rice, extra, extra2, k);
        }

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private static Task<LegacyResult> SaveWeek(HttpClient c, Seed s, DateTime day, Guid meal, decimal qty)
            => PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = s.Loc, weekStart = Monday, listCell = new[] { new { mealDate = day, contractMealId = meal, menuOptionNo = (int?)null, quantity = qty } } });

        private static Task<decimal> QtyAsync(Seed s, DateTime day, string meal)
            => s.F.QueryAsync(db => (from o in db.Order.AsNoTracking()
                                     join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                                     where o.DeliveryLocationId == s.Loc && o.MealDate == day && !l.IsDeleted && !o.IsDeleted && l.MealType == meal
                                     select l.Quantity).SumAsync());

        private static Task WebChannelAsync(InMemoryApiFactory f) => f.SeedAsync(async db =>
        {
            if (!await db.IntegrationChannel.AnyAsync(c => c.ChannelCode == MessagingCode.ChannelWeb))
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = Guid.NewGuid(), ChannelCode = MessagingCode.ChannelWeb, ProviderCode = MessagingCode.ProviderWeb, ChannelName = "Web", ChannelStatus = MessagingCode.StatusActive });
            }
        });

        private static async Task<JobOutcome> RunJobAsync(InMemoryApiFactory f, string code, DateTime now)
        {
            using var scope = f.Services.CreateScope();
            var job = scope.ServiceProvider.GetServices<IScheduledJob>().Single(j => j.Code == code);
            using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
            {
                return await job.RunAsync(now, CancellationToken.None);
            }
        }

        [Fact]
        public async Task No_serve_meal_takes_no_portions_by_any_path_and_week_grid_locks_it()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                DateTime wed = Monday.AddDays(2);
                var r = await SaveWeek(c, s, wed, s.Trua, 50);
                ((r.Message ?? "") + (r.Data.ValueKind == JsonValueKind.Undefined ? "" : r.Data.GetRawText())).Should().Contain("Không phục vụ");
                (await QtyAsync(s, wed, "TRUA")).Should().Be(0, "bữa Không phục vụ không nhận suất từ đăng ký tuần");
                (await SaveWeek(c, s, Monday, s.Trua, 50)).Ok();
                (await QtyAsync(s, Monday, "TRUA")).Should().Be(50);

                var w = (await c.GetResultAsync($"/api/Order/GetWeek?customerId={s.Customer}&deliveryLocationId={s.Loc}&weekStart={Monday:yyyy-MM-dd}")).Ok();
                var truaCell = w.GetProperty("listRow").EnumerateArray().First(x => x.GetProperty("mealType").GetString() == "TRUA").GetProperty("listCell")[2];
                truaCell.GetProperty("noServe").GetBoolean().Should().BeTrue();
                truaCell.GetProperty("locked").GetBoolean().Should().BeTrue();

                // Đơn đã có trước khi đánh dấu Không phục vụ: tăng số → chặn (sửa đơn ngày).
                Guid order = Guid.NewGuid(), line = Guid.NewGuid(), line2 = Guid.NewGuid();
                await s.F.SeedAsync(db =>
                {
                    db.Order.Add(new Order { Id = order, CustomerId = s.Customer, DeliveryLocationId = s.Loc, OrderNumber = "DH-TO-" + s.K, MealDate = wed, Status = "Draft", TotalQuantity = 30 });
                    db.OrderLine.Add(new OrderLine { Id = line, OrderId = order, ContractMealId = s.Trua, MenuId = s.Week, MealType = "TRUA", MenuOptionNo = 1, Quantity = 10, UnitPrice = 40000 });
                    db.OrderLine.Add(new OrderLine { Id = line2, OrderId = order, ContractMealId = s.Toi, MenuId = s.Week, MealType = "TOI", MenuOptionNo = 1, Quantity = 20, UnitPrice = 40000 });
                    return Task.CompletedTask;
                });
                var put = await c.PutAsJsonAsync("/api/Order/UpdateLines", new { id = order, listLine = new[] { new { id = line, quantity = 20m } } });
                (await LegacyResult.ReadAsync(put)).Fail("Không phục vụ");
                var put0 = await c.PutAsJsonAsync("/api/Order/UpdateLines", new { id = order, listLine = new[] { new { id = line, quantity = 0m } } });
                (await LegacyResult.ReadAsync(put0)).Ok();
            }
        }

        [Fact]
        public async Task Meal_with_portions_but_no_dish_warns_in_week_day_order_notice_and_18h_reminder_once()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                (await PostJson(c, "/api/Order/SaveWeek", new
                {
                    customerId = s.Customer, deliveryLocationId = s.Loc, weekStart = Monday,
                    listCell = new[] { new { mealDate = Monday, contractMealId = s.Trua, quantity = 100m }, new { mealDate = Monday, contractMealId = s.Toi, quantity = 30m } },
                })).Ok();
                var w = (await c.GetResultAsync($"/api/Order/GetWeek?customerId={s.Customer}&deliveryLocationId={s.Loc}&weekStart={Monday:yyyy-MM-dd}")).Ok();
                w.GetProperty("listNoDish").EnumerateArray().Select(x => x.GetString()).Should().Contain(x => x!.StartsWith("Tối"));
                w.GetProperty("listRow").EnumerateArray().First(x => x.GetProperty("mealType").GetString() == "TOI").GetProperty("listCell")[0].GetProperty("noDish").GetBoolean().Should().BeTrue();

                var day = (await c.GetResultAsync($"/api/Order/GetDay?MealDate={Monday:yyyy-MM-dd}")).Ok();
                var row = day.GetProperty("listCustomer").EnumerateArray().SelectMany(x => x.GetProperty("listRow").EnumerateArray()).Single(x => x.GetProperty("orderId").ValueKind == JsonValueKind.String);
                row.GetProperty("listAttention").EnumerateArray().Should().Contain(a => a.GetProperty("code").GetString() == "NO_DISH" && a.GetProperty("label").GetString()!.Contains("Tối") && a.GetProperty("tone").GetString() == "bad");
                string menuText = row.GetProperty("menuText").GetString()!;
                menuText.Should().Contain("Trưa: Gà kho " + s.K).And.NotContain("Cơm trắng", "cột Menu chỉ hiện món chính").And.Contain("Tối: chưa có món");
                var trua = row.GetProperty("listMeal").EnumerateArray().Single(m => m.GetProperty("mealType").GetString() == "TRUA").GetProperty("listOption")[0];
                trua.GetProperty("dishText").GetString().Should().Contain("Cơm trắng " + s.K, "bấm xem đủ món");

                // AC 11 (TDM-QĐ20): cùng dữ liệu nhưng tuần cũ chưa ghi kiểu (= Theo menu) → cột Menu như trước: đủ món + số suất.
                await s.F.SeedAsync(async db => { (await db.Menu.FirstAsync(m => m.Id == s.Week)).Note = "[Không phục vụ] 3TRUA"; });
                var legacy = (await c.GetResultAsync($"/api/Order/GetDay?MealDate={Monday:yyyy-MM-dd}")).Ok();
                legacy.GetProperty("listCustomer").EnumerateArray().SelectMany(x => x.GetProperty("listRow").EnumerateArray()).Single(x => x.GetProperty("orderId").ValueKind == JsonValueKind.String)
                    .GetProperty("menuText").GetString().Should().Contain("Trưa: Gà kho " + s.K + " · Cơm trắng " + s.K + " 100").And.Contain("Tối: chưa có món");
                await s.F.SeedAsync(async db => { (await db.Menu.FirstAsync(m => m.Id == s.Week)).Note = "[Kiểu lập] MON\n[Không phục vụ] 3TRUA"; });

                var notice = (await c.GetResultAsync($"/api/Order/GetNotice?MealDate={Monday:yyyy-MM-dd}")).Ok();
                notice.GetProperty("listCustomer").EnumerateArray().Single(x => x.GetProperty("customerId").GetGuid() == s.Customer)
                    .GetProperty("listNoDish").EnumerateArray().Select(x => x.GetString()).Should().Equal("Tối");

                await TdmWeekRulesTests.UserAsync(s.F, "COO", approve: true);
                await WebChannelAsync(s.F);
                var first = await RunJobAsync(s.F, "MenuNoDishReminder", Monday.AddDays(-1).AddHours(18));
                first.RowsProcessed.Should().BeGreaterThan(0);
                first.Message.Should().Contain("bữa chưa có món");
                (await RunJobAsync(s.F, "MenuNoDishReminder", Monday.AddDays(-1).AddHours(18))).RowsProcessed.Should().Be(0, "chạy lại cùng ngày không nhắc trùng");
            }
        }

        [Fact]
        public async Task Add_dish_after_publish_goes_to_coo_adds_dish_for_all_portions_and_after_cutoff_says_too_late()
        {
            var s = await SeedAsync();
            using (s.F)
            {
                using var c = s.F.CreateAuthorizedClient();
                DateTime fri = Monday.AddDays(4);
                (await SaveWeek(c, s, fri, s.Toi, 40)).Ok();
                string q = $"MenuId={s.Week}&WeekStart={Monday:yyyy-MM-dd}&MealType=TOI&OptionNo=1&Day=5&AddDish=true";
                var pre = (await c.GetResultAsync($"/api/MenuChangeRequest/GetCellPreview?{q}&RequestedDishId={s.Extra}")).Ok();
                pre.GetProperty("quantity").GetDecimal().Should().Be(40);
                pre.GetProperty("tooLateToBuy").GetBoolean().Should().BeFalse();
                pre.GetProperty("autoApprove").GetBoolean().Should().BeFalse("bổ sung món luôn qua COO");

                var sent = (await PostJson(c, "/api/MenuChangeRequest/CreateForCell", new { menuId = s.Week, weekStart = Monday, mealType = "TOI", optionNo = 1, day = 5, requestedDishId = s.Extra, addDish = true })).Ok();
                sent.GetProperty("request").GetProperty("requestStatus").GetString().Should().Be("Pending");
                Guid reqId = sent.GetProperty("request").GetProperty("id").GetGuid();
                var req = await s.F.QueryAsync(db => db.MenuChangeRequest.AsNoTracking().SingleAsync(r => r.Id == reqId));
                req.OriginalDishId.Should().BeNull();
                var approval = await s.F.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessType == "MENU_CHANGE" && a.BusinessId == reqId));
                (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", approval.Id), ("Approve", true), ("Note", "đồng ý"))).Ok();
                (await s.F.QueryAsync(db => db.MenuLine.AsNoTracking().CountAsync(l => l.MenuId == s.Week && l.MealType == "TOI" && l.DayOfWeek == 5 && l.DishId == s.Extra && !l.IsDeleted)))
                    .Should().Be(1);

                // Suất tăng sau khi duyệt vẫn ăn món bổ sung (món nằm trong thực đơn của bữa).
                (await SaveWeek(c, s, fri, s.Toi, 60)).Ok();
                var day = (await c.GetResultAsync($"/api/Order/GetDay?MealDate={fri:yyyy-MM-dd}")).Ok();
                var row = day.GetProperty("listCustomer").EnumerateArray().SelectMany(x => x.GetProperty("listRow").EnumerateArray()).Single(x => x.GetProperty("orderId").ValueKind == JsonValueKind.String);
                row.GetProperty("menuText").GetString().Should().Contain("Tối: Cá rán " + s.K);
                row.GetProperty("listAttention").EnumerateArray().Should().NotContain(a => a.GetProperty("code").GetString() == "NO_DISH");

                (await c.GetResultAsync($"/api/MenuChangeRequest/GetCellPreview?{q}&RequestedDishId={s.Extra}")).Fail("đã có trong bữa");
                // Sau 20:00 hôm trước → không kịp mua (vẫn gửi được, COO duyệt).
                s.F.Clock.FixedNow = fri.AddDays(-1).AddHours(21);
                var late = (await c.GetResultAsync($"/api/MenuChangeRequest/GetCellPreview?{q}&RequestedDishId={s.Extra2}")).Ok();
                late.GetProperty("tooLateToBuy").GetBoolean().Should().BeTrue();
                late.GetProperty("listBlock").EnumerateArray().Select(x => x.GetString()).Should().Contain(x => x!.Contains("không kịp mua"));
                // Ngày đã qua / hôm nay → không bổ sung.
                s.F.Clock.FixedNow = fri.AddHours(8);
                (await c.GetResultAsync($"/api/MenuChangeRequest/GetCellPreview?{q}&RequestedDishId={s.Extra2}")).Fail("hôm nay");
            }
        }

        [Fact]
        public async Task Friday_reminders_coo_at_9_then_ceo_at_15_without_duplicates()
        {
            var t = await TdmWeekRulesTests.SeedAsync();
            using (t.F)
            {
                DateTime week = new(2034, 10, 9);
                Guid kd = await TdmWeekRulesTests.UserAsync(t.F, "SAL-SALES", approve: false);
                await TdmWeekRulesTests.UserAsync(t.F, "COO", approve: true);
                await TdmWeekRulesTests.UserAsync(t.F, "CEO", approve: true);
                await WebChannelAsync(t.F);
                DateTime fri = week.AddDays(-3);
                (await RunJobAsync(t.F, "MenuApproverReminder", fri.AddDays(-1).AddHours(9))).Message.Should().Contain("Không phải ngày nhắc");
                var draft = await RunJobAsync(t.F, "MenuApproverReminder", fri.AddHours(9));
                draft.Message.Should().Contain("chưa lập");
                using var ck = t.F.CreateAuthorizedClient(kd);
                Guid menuId = (await ck.PostFormAsync("/api/Menu/CreateWeek", ("WeekStart", week.ToString("yyyy-MM-dd")), ("Mode", "DISH"))).Ok().GetProperty("menuId").GetGuid();
                (await ck.PostFormAsync("/api/Menu/SuggestWeek", ("Id", menuId))).Ok();
                (await ck.PostFormAsync("/api/Menu/SubmitWeek", ("Id", menuId), ("Seen", true))).Ok();
                var ceo = await RunJobAsync(t.F, "MenuBackupApprove", fri.AddHours(15));
                ceo.Message.Should().Contain("CEO được duyệt thay");
                ceo.RowsProcessed.Should().BeGreaterThan(0, "vẫn chờ duyệt lúc 15:00 → CEO");
                (await RunJobAsync(t.F, "MenuBackupApprove", fri.AddHours(15))).RowsProcessed.Should().Be(0, "không nhắc trùng");
            }
        }
    }
}

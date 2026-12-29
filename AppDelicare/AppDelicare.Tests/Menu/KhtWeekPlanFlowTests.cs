using System.Net.Http.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;
using AppDelicare.Services.Jobs;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// KHT (D-228) – luồng có khách thật (công tắc bật):
    /// AC8: khách trả lời (Zalo) lúc kế hoạch đang chờ duyệt → số vẫn lưu; người duyệt phải tích "đã xem thay đổi" mới duyệt được.
    /// AC9 / AC10: tới 20:00 thứ Sáu chưa duyệt → đơn vẫn tự xác nhận (đi mua / nấu / giao), MỘT cảnh báo đỏ; thực đơn chưa công bố → nhật ký ghi điểm còn Nháp, ai được nhắc, việc phải làm.
    /// </summary>
    public class KhtWeekPlanFlowTests
    {
        private static readonly DateTime Monday = new(2034, 12, 4);

        private sealed record Scenario(InMemoryApiFactory F, Guid Customer, Guid Loc, Guid Menu, Guid Coo, Guid Ceo);

        private static async Task<Scenario> SeedAsync(string code, bool published)
        {
            var f = new InMemoryApiFactory();
            f.Settings["BusinessRules:WeekPlan:Enabled"] = "true";
            f.Clock.FixedNow = Monday.AddDays(-14).AddHours(9);
            Guid customer = Guid.NewGuid(), loc = Guid.NewGuid(), contract = Guid.NewGuid(), menu = Guid.NewGuid(), com = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                if (!await db.Shift.AnyAsync(x => x.Code == "TRUA"))
                {
                    db.Shift.Add(new Shift { Id = Guid.NewGuid(), Code = "TRUA", Name = "Ca TRUA" });
                }
                db.Customer.Add(new Customer { Id = customer, Code = code, Name = "Khách " + code, CIF = code, CustomerType = "BUSINESS", DisplayName = code, Status = "Active" });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = loc, CustomerId = customer, Code = code + "-A", Name = "Nhà máy A" });
                db.Contract.Add(new Contract { Id = contract, CustomerId = customer, ContractNumber = "HD-" + code, Status = "Active", EffectiveFrom = new DateTime(2030, 1, 1) });
                db.ContractMeal.Add(new ContractMeal { Id = Guid.NewGuid(), ContractId = contract, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
                db.Dish.Add(new Dish { Id = com, Code = code + "-COM", Name = "Cơm " + code });
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "NU-" + code, Name = "Thực đơn chung " + code, VersionNo = 1, Status = published ? "Published" : "Draft", MenuType = "COMMON", EffectiveFrom = Monday, EffectiveTo = Monday.AddDays(6) });
                for (int day = 1; day <= 7; day++)
                {
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = com, MealType = "TRUA", SequenceNo = 1, DayOfWeek = day, SortOrder = 0, PortionQty = 1 });
                    db.Forecast.Add(new Forecast { Id = Guid.NewGuid(), CustomerId = customer, DeliveryLocationId = loc, ForecastDate = Monday.AddDays(day - 1), MealType = "TRUA", Quantity = 300, ForecastQuantity = 300, Status = "Published", VersionNo = 1 });
                }
            });
            Guid coo = await ApproverAsync(f, "KHT-COO", "week-plan-l1"), ceo = await ApproverAsync(f, "KHT-CEO", "week-plan-l2");
            return new Scenario(f, customer, loc, menu, coo, ceo);
        }

        private static async Task<Guid> ApproverAsync(InMemoryApiFactory f, string groupCode, string screen)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = groupCode.ToLowerInvariant() + "-" + user.ToString("N")[..6], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Code = groupCode, Name = "Nhóm " + groupCode + " " + group.ToString("N")[..4] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                foreach (var link in new[] { "#/week-plan", "#/crm-order-week", IPermissionService.ApproveMenuPrefix + screen })
                {
                    var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(x => x.MetaLink == link);
                    if (m == null)
                    {
                        m = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(m);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = m.Id, AllowAccess = true, AllowEdit = true });
                }
            });
            return user;
        }

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private static async Task<Guid> CustomerUserAsync(Scenario s)
        {
            Guid user = Guid.NewGuid();
            await s.F.SeedAsync(db =>
            {
                db.User.Add(new User { Id = user, UserName = "kh-" + user.ToString("N")[..8], IsActive = true, AccountType = "CUSTOMER" });
                db.CustomerContact.Add(new CustomerContact { Id = Guid.NewGuid(), CustomerId = s.Customer, FullName = "Chị Lan", UserId = user });
                return Task.CompletedTask;
            });
            return user;
        }

        private static Task<List<(DateTime Day, string? Status, decimal Qty)>> OrdersAsync(Scenario s) => s.F.QueryAsync(async db =>
            (await db.Order.AsNoTracking().Where(o => o.DeliveryLocationId == s.Loc && o.MealDate >= Monday && o.MealDate < Monday.AddDays(7) && o.Status != "Cancelled")
                .OrderBy(o => o.MealDate).Select(o => new { o.MealDate, o.Status, Q = o.TotalQuantity ?? 0m }).ToListAsync()).Select(o => (o.MealDate.Date, o.Status, o.Q)).ToList());

        private static async Task<JobOutcome> RunCloseJobAsync(Scenario s, DateTime now, INotificationService? capture = null)
        {
            s.F.Clock.FixedNow = now;
            using var scope = s.F.Services.CreateScope();
            var sp = scope.ServiceProvider;
            using var job = sp.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(Guid.NewGuid()), "OrderWeekClose");
            var close = capture == null ? sp.GetServices<IScheduledJob>().OfType<OrderWeekCloseJob>().Single()
                : new OrderWeekCloseJob(sp.GetRequiredService<AppDelicare.Data.Interface.IUnitOfWork>(), sp.GetRequiredService<IOrderService>(), sp.GetRequiredService<ICurrentActor>(), capture,
                    sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.BusinessRulesOptions>>());
            return await close.RunAsync(now, CancellationToken.None);
        }

        private sealed class CaptureNotifications : INotificationService
        {
            public readonly List<AppDelicare.Model.Model.NotificationRequest> Sent = [];

            public Task<List<Guid>> EnqueueAsync(AppDelicare.Model.Model.NotificationRequest request, CancellationToken ct = default)
            {
                Sent.Add(request);
                return Task.FromResult(new List<Guid> { Guid.NewGuid() });
            }
        }

        [Fact]
        public async Task Order_of_an_inactive_customer_is_listed_as_off_registration_and_never_mixed_into_the_plan_numbers()
        {
            // KHT-FIX-3 (D-232 n): khách đã ngừng vẫn còn đơn trong tuần → không cộng vào suất, tiền của kế hoạch; hiện ở dòng Ngoài đăng ký kèm lý do.
            var s = await SeedAsync("KHT19", published: true);
            var c = s.F.CreateAuthorizedClient();
            (await PostJson(c, "/api/Order/SendWeek", new { weekStart = Monday, customerId = s.Customer, listDeliveryLocationId = new[] { s.Loc } })).Ok();
            Guid old = Guid.NewGuid(), oldLoc = Guid.NewGuid(), order = Guid.NewGuid();
            await s.F.SeedAsync(async db =>
            {
                Guid shift = (await db.Shift.FirstAsync(x => x.Code == "TRUA")).Id;
                db.Customer.Add(new Customer { Id = old, Code = "KHT19-OLD", Name = "Khách cũ KHT19", CIF = "KHT19-OLD", CustomerType = "BUSINESS", DisplayName = "Khách cũ KHT19", Status = "Inactive" });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = oldLoc, CustomerId = old, Code = "KHT19-OLD-A", Name = "Xưởng cũ" });
                db.Order.Add(new Order { Id = order, OrderNumber = "DH-KHT19-OLD", OrderNo = "DH-KHT19-OLD", CustomerId = old, DeliveryLocationId = oldLoc, OrderDate = Monday.AddDays(-14), MealDate = Monday.AddDays(2), DeliveryDate = Monday.AddDays(2), Status = "Locked" });
                db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MenuId = s.Menu, MealType = "TRUA", ShiftId = shift, Quantity = 100, UnitPrice = 40000 });
            });
            var item = (await c.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={Monday:yyyy-MM-dd}")).Ok();
            item.GetProperty("item").GetProperty("portions").GetDecimal().Should().Be(2100);
            item.GetProperty("item").GetProperty("revenue").GetDecimal().Should().Be(2100 * 40000m, "tiền tính đúng số suất trên thẻ");
            var off = item.GetProperty("board").GetProperty("off");
            off.GetProperty("portions").GetDecimal().Should().Be(100);
            off.GetProperty("revenue").GetDecimal().Should().Be(100 * 40000m);
            var reason = off.GetProperty("listReason").EnumerateArray().Should().ContainSingle().Subject;
            reason.GetProperty("name").GetString().Should().Be("Khách đã ngừng");
            reason.GetProperty("listOrder").EnumerateArray().Should().ContainSingle().Which.GetProperty("orderNumber").GetString().Should().Be("DH-KHT19-OLD");
        }

        [Fact]
        public async Task Customer_reply_while_plan_pending_is_saved_and_approver_must_see_changes()
        {
            var s = await SeedAsync("KHT8", published: true);
            var c = s.F.CreateAuthorizedClient();
            (await PostJson(c, "/api/Order/SendWeek", new { weekStart = Monday, customerId = s.Customer, listDeliveryLocationId = new[] { s.Loc } })).Ok();
            (await c.PostFormAsync("/api/WeekPlan/Submit", ("WeekStart", Monday.ToString("yyyy-MM-dd")), ("WarningsSeen", "true"))).Ok();

            // KD sửa tay lúc chờ duyệt → khóa; khách trả lời Zalo → vẫn lưu (D-228 – bản đã trình chỉ để so).
            Guid user = await CustomerUserAsync(s);
            using (var scope = s.F.Services.CreateScope())
            {
                (await scope.ServiceProvider.GetRequiredService<IOrderService>().ReplyWeek(s.Customer, user, "Sửa T3 350")).Should().NotBeNull("khách trả lời lúc kế hoạch đang chờ duyệt vẫn được ghi");
            }
            (await OrdersAsync(s)).Single(o => o.Day == Monday.AddDays(1)).Qty.Should().Be(350);

            var coo = s.F.CreateAuthorizedClient(s.Coo);
            var detail = (await coo.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={Monday:yyyy-MM-dd}")).Ok();
            detail.GetProperty("listDiff").GetArrayLength().Should().Be(1, "người duyệt thấy đúng 1 thay đổi khách vừa sửa");
            (await coo.PostFormAsync("/api/WeekPlan/Decide", ("WeekStart", Monday.ToString("yyyy-MM-dd")), ("Approve", "true"), ("WarningsSeen", "true"))).Fail("khác");
            (await coo.PostFormAsync("/api/WeekPlan/Decide", ("WeekStart", Monday.ToString("yyyy-MM-dd")), ("Approve", "true"), ("ChangesSeen", "true"), ("WarningsSeen", "true"))).Ok();
            var ceo = s.F.CreateAuthorizedClient(s.Ceo);
            (await ceo.PostFormAsync("/api/WeekPlan/Decide", ("WeekStart", Monday.ToString("yyyy-MM-dd")), ("Approve", "true"), ("ChangesSeen", "true"), ("WarningsSeen", "true"))).Ok();
            var after = (await c.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={Monday:yyyy-MM-dd}")).Ok();
            after.GetProperty("item").GetProperty("state").GetString().Should().Be("PLAN_OK");
        }

        [Fact]
        public async Task Approved_plan_changed_before_cutoff_is_adjusting_after_cutoff_no_resubmit()
        {
            // AC7 (phần sau mốc): đã duyệt, số đổi trước 20:00 thứ Sáu → Đang điều chỉnh, trình lại được; qua mốc → không đòi trình lại.
            var s = await SeedAsync("KHT7C", published: true);
            var c = s.F.CreateAuthorizedClient();
            string wk = Monday.ToString("yyyy-MM-dd");
            (await PostJson(c, "/api/Order/SendWeek", new { weekStart = Monday, customerId = s.Customer, listDeliveryLocationId = new[] { s.Loc } })).Ok();
            (await c.PostFormAsync("/api/WeekPlan/Submit", ("WeekStart", wk), ("WarningsSeen", "true"))).Ok();
            (await s.F.CreateAuthorizedClient(s.Coo).PostFormAsync("/api/WeekPlan/Decide", ("WeekStart", wk), ("Approve", "true"), ("WarningsSeen", "true"))).Ok();
            (await s.F.CreateAuthorizedClient(s.Ceo).PostFormAsync("/api/WeekPlan/Decide", ("WeekStart", wk), ("Approve", "true"), ("WarningsSeen", "true"))).Ok();

            Guid user = await CustomerUserAsync(s);
            using (var scope = s.F.Services.CreateScope())
            {
                (await scope.ServiceProvider.GetRequiredService<IOrderService>().ReplyWeek(s.Customer, user, "Sửa T4 320")).Should().NotBeNull();
            }
            var before = (await c.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={wk}")).Ok();
            before.GetProperty("item").GetProperty("state").GetString().Should().Be("PLAN_ADJ", "đổi số sau khi duyệt, trước mốc → Đang điều chỉnh");
            before.GetProperty("canSubmit").GetBoolean().Should().BeTrue();

            s.F.Clock.FixedNow = Monday.AddDays(-3).AddHours(20).AddMinutes(5);
            var after = (await c.GetResultAsync($"/api/WeekPlan/GetDetail?WeekStart={wk}")).Ok();
            after.GetProperty("item").GetProperty("state").GetString().Should().Be("PLAN_OK", "qua 20:00 thứ Sáu không đòi trình lại");
            after.GetProperty("canSubmit").GetBoolean().Should().BeFalse();
        }

        [Fact]
        public async Task Cutoff_without_plan_approval_still_confirms_orders_and_sends_one_red_alert()
        {
            var s = await SeedAsync("KHT9", published: true);
            var c = s.F.CreateAuthorizedClient();
            (await PostJson(c, "/api/Order/SendWeek", new { weekStart = Monday, customerId = s.Customer, listDeliveryLocationId = new[] { s.Loc } })).Ok();

            Guid kd = Guid.NewGuid();
            await s.F.SeedAsync(async db => (await db.Customer.SingleAsync(x => x.Id == s.Customer)).UserAssignId = kd);
            var cap = new CaptureNotifications();
            var outcome = await RunCloseJobAsync(s, Monday.AddDays(-3).AddHours(20).AddMinutes(5), cap);
            outcome.Message.Should().Contain("KẾ HOẠCH TUẦN CHƯA DUYỆT").And.Contain("đã báo đỏ");
            (await OrdersAsync(s)).Should().HaveCount(7).And.OnlyContain(o => o.Status == "Confirmed", "chưa duyệt kế hoạch vẫn tự xác nhận – đi mua / nấu / giao như cũ");
            // U21: báo đỏ = MỘT tin mẫu riêng mức KHẨN; bấm tin mở Kế hoạch tuần › đúng tuần › bước 4 (hộp Thông báo đọc data.link).
            var red = cap.Sent.Where(r => r.IdempotencyKey == $"WEEK_PLAN_CUTOFF:{Monday:yyyyMMdd}").ToList();
            red.Should().ContainSingle().Which.Template.Should().Be("WEEK_PLAN_CUTOFF");
            string payload = Newtonsoft.Json.JsonConvert.SerializeObject(new { template = red[0].Template, data = red[0].Data, level = "URGENT" });
            AppDelicare.Services.Implement.Messaging.BotChannelService.DataLinkOf(payload).Should().Be($"#/week-plan?week={Monday:yyyy-MM-dd}&step=4");
            AppDelicare.Services.Implement.Messaging.NotificationCatalog.Find("WEEK_PLAN_CUTOFF")!.Level.Should().Be("URGENT");
            var auto = cap.Sent.Single(r => r.IdempotencyKey!.StartsWith("ORDER_WEEK_AUTO:"));
            AppDelicare.Services.Implement.Messaging.BotChannelService.DataLinkOf(Newtonsoft.Json.JsonConvert.SerializeObject(new { data = auto.Data }))
                .Should().Be($"#/week-plan?week={Monday:yyyy-MM-dd}&step=2", "bật Kế hoạch tuần – tin tự xác nhận mở bước 2, không mở màn cũ");
            var again = await RunCloseJobAsync(s, Monday.AddDays(-3).AddHours(21));
            again.Message.Should().Contain("đã ghi nhận chốt trước đó", "chạy lại không báo lần 2");
        }

        [Fact]
        public async Task Cutoff_with_unpublished_menu_logs_draft_points_who_was_reminded_and_what_to_do()
        {
            var s = await SeedAsync("KHT10", published: false);
            var c = s.F.CreateAuthorizedClient();
            var cells = Enumerable.Range(0, 7).Select(i => new { mealDate = Monday.AddDays(i), contractMealId = (Guid?)null, quantity = 200m }).ToList();
            Guid meal = await s.F.QueryAsync(db => (from m in db.ContractMeal join k in db.Contract on m.ContractId equals k.Id where k.CustomerId == s.Customer select m.Id).SingleAsync());
            (await PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = s.Loc, weekStart = Monday, listCell = cells.Select(x => new { x.mealDate, contractMealId = meal, x.quantity }) })).Ok();

            var outcome = await RunCloseJobAsync(s, Monday.AddDays(-3).AddHours(20).AddMinutes(5));
            outcome.Message.Should().Contain("THỰC ĐƠN CHƯA CÔNG BỐ").And.Contain("Nhà máy A").And.Contain("đã nhắc").And.Contain("việc cần làm");
            (await s.F.QueryAsync(db => db.Menu.Where(m => m.Id == s.Menu).Select(m => m.Status).SingleAsync())).Should().Be("Draft", "hệ thống không tự công bố");
        }
    }
}

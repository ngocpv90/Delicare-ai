using System.Net.Http.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Sales
{
    /// <summary>
    /// DKT-1.2 / 1.3 (D-169 d, e, f): gửi khách bảng tuần (số gợi ý → đơn Đã gửi, ghi đã gửi), khách ĐỒNG Ý / SỬA qua bot, sửa ngày đã quá giờ chốt bị từ chối,
    /// chốt tuần 20:00 Thứ 6 tự xác nhận điểm khách im lặng (không đụng điểm khách sửa chờ KD / chưa gửi). Đồng hồ test 08/12/2026 10:00, tuần thử 28/12.
    /// </summary>
    public class OrderWeekSendTests : IClassFixture<InMemoryApiFactory>
    {
        private readonly InMemoryApiFactory _factory;
        private static readonly DateTime Monday = new(2026, 12, 28);

        public OrderWeekSendTests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = new DateTime(2026, 12, 8, 10, 0, 0);
        }

        private sealed record Scenario(Guid Customer, Guid LocA, Guid LocB, Guid MealSang, Guid MealTrua);

        /// <summary>Khách + 2 điểm giao + hợp đồng (SANG, TRUA) + thực đơn chung tuần 28/12: SANG 3 lựa chọn, TRUA 1 lựa chọn.</summary>
        private async Task<Scenario> SeedAsync(string code)
        {
            Guid customer = Guid.NewGuid(), locA = Guid.NewGuid(), locB = Guid.NewGuid(), contract = Guid.NewGuid(), sang = Guid.NewGuid(), trua = Guid.NewGuid(), menu = Guid.NewGuid();
            Guid d1 = Guid.NewGuid(), d2 = Guid.NewGuid(), d3 = Guid.NewGuid(), com = Guid.NewGuid();
            await _factory.SeedAsync(async db =>
            {
                foreach (var shift in new[] { "TRUA", "SANG_6H" })
                {
                    if (!await db.Shift.AnyAsync(x => x.Code == shift))
                    {
                        db.Shift.Add(new Shift { Id = Guid.NewGuid(), Code = shift, Name = "Ca " + shift });
                    }
                }
                db.Customer.Add(new Customer { Id = customer, Code = code, Name = "Khách " + code, CIF = code, CustomerType = "BUSINESS", DisplayName = code, Status = "Active" });
                db.CustomerDeliveryLocation.AddRange(
                    new CustomerDeliveryLocation { Id = locA, CustomerId = customer, Code = code + "-A", Name = "Nhà máy A" },
                    new CustomerDeliveryLocation { Id = locB, CustomerId = customer, Code = code + "-B", Name = "Nhà máy B" });
                db.Contract.Add(new Contract { Id = contract, CustomerId = customer, ContractNumber = "HD-" + code, Status = "Active", EffectiveFrom = new DateTime(2026, 1, 1) });
                db.ContractMeal.AddRange(
                    new ContractMeal { Id = sang, ContractId = contract, MealType = "SANG", MealName = "Suất sáng", UnitPrice = 20000 },
                    new ContractMeal { Id = trua, ContractId = contract, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
                foreach (var (id, name) in new[] { (d1, "Bánh mì"), (d2, "Bánh bao"), (d3, "Xôi"), (com, "Cơm") })
                {
                    db.Dish.Add(new Dish { Id = id, Code = code + "-" + name.GetHashCode().ToString("X"), Name = name });
                }
                db.Menu.Add(new Model.Entity.Menu { Id = menu, Code = "NU-" + code, Name = "Thực đơn chung " + code, VersionNo = 1, Status = "Published", MenuType = "COMMON", EffectiveFrom = Monday, EffectiveTo = Monday.AddDays(6) });
                for (int day = 1; day <= 7; day++)
                {
                    foreach (var (option, dish) in new[] { (1, d1), (2, d2), (3, d3) })
                    {
                        db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = dish, MealType = "SANG", SequenceNo = option, DayOfWeek = day, SortOrder = 0, PortionQty = 1 });
                    }
                    db.MenuLine.Add(new MenuLine { Id = Guid.NewGuid(), MenuId = menu, DishId = com, MealType = "TRUA", SequenceNo = 1, DayOfWeek = day, SortOrder = 0, PortionQty = 1 });
                }
            });
            return new Scenario(customer, locA, locB, sang, trua);
        }

        private Task SeedForecastAsync(Scenario s, Guid location, DateTime day, string meal, decimal qty) => _factory.SeedAsync(db =>
        {
            db.Forecast.Add(new Forecast { Id = Guid.NewGuid(), CustomerId = s.Customer, DeliveryLocationId = location, ForecastDate = day, MealType = meal, Quantity = qty, ForecastQuantity = qty, Status = "Published", VersionNo = 1 });
            return Task.CompletedTask;
        });

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private async Task<Guid> CustomerUserAsync(Scenario s)
        {
            Guid user = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.User.Add(new User { Id = user, UserName = "kh-" + user.ToString("N")[..8], IsActive = true, AccountType = "CUSTOMER" });
                db.CustomerContact.Add(new CustomerContact { Id = Guid.NewGuid(), CustomerId = s.Customer, FullName = "Chị Lan", UserId = user });
                return Task.CompletedTask;
            });
            return user;
        }

        private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> run, Guid? system = null)
        {
            using var scope = _factory.Services.CreateScope();
            using var job = system is { } sys ? scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(sys), "OrderWeekClose") : null;
            return await run(scope.ServiceProvider);
        }

        private Task<List<(DateTime Day, string? Status, decimal Qty)>> OrdersAsync(Guid loc) => _factory.QueryAsync(async db =>
            (await db.Order.AsNoTracking().Where(o => o.DeliveryLocationId == loc && o.MealDate >= Monday && o.MealDate < Monday.AddDays(7) && o.Status != "Cancelled")
                .OrderBy(o => o.MealDate).Select(o => new { o.MealDate, o.Status, Q = o.TotalQuantity ?? 0m }).ToListAsync()).Select(o => (o.MealDate.Date, o.Status, o.Q)).ToList());

        private async Task<System.Text.Json.JsonElement> PointAsync(HttpClient c, Guid loc)
        {
            var ov = (await c.GetResultAsync($"/api/Order/GetWeekOverview?WeekStart={Monday:yyyy-MM-dd}")).Ok();
            return ov.GetProperty("listCustomer").EnumerateArray().SelectMany(x => x.GetProperty("listPoint").EnumerateArray()).Single(p => p.GetProperty("deliveryLocationId").GetGuid() == loc);
        }

        [Fact]
        public async Task Send_week_creates_submitted_orders_then_customer_edits_and_agrees()
        {
            var s = await SeedAsync("OWS1");
            await SeedForecastAsync(s, s.LocA, Monday, "TRUA", 400);
            await SeedForecastAsync(s, s.LocA, Monday.AddDays(1), "TRUA", 300);
            using var c = _factory.CreateAuthorizedClient();
            var sent = (await PostJson(c, "/api/Order/SendWeek", new { weekStart = Monday, customerId = s.Customer, listDeliveryLocationId = new[] { s.LocA } })).Ok();
            sent.GetProperty("channel").GetString().Should().Be("EXCEL", "khách chưa liên kết Zalo → KD tải phiếu điền sẵn");
            sent.GetProperty("points").GetInt32().Should().Be(1);
            (await OrdersAsync(s.LocA)).Should().Equal((Monday, "Submitted", 400m), (Monday.AddDays(1), "Submitted", 300m));
            var p = await PointAsync(c, s.LocA);
            (p.GetProperty("confirmState").GetString(), p.GetProperty("confirmText").GetString(), p.GetProperty("sentChannel").GetString()).Should().Be(("WAIT", "Chờ khách", "EXCEL"));
            (await PointAsync(c, s.LocB)).GetProperty("confirmState").GetString().Should().Be("NEW", "điểm B chưa có số gợi ý, chưa nhập");

            Guid user = await CustomerUserAsync(s);
            string? edit = await InScopeAsync(sp => sp.GetRequiredService<IOrderService>().ReplyWeek(s.Customer, user, "Sửa T3 350"));
            // DKT-3.1b (D-211 m): điểm giao có 2 bữa (sáng + trưa) → không tự chia số khách nhắn; ghi "Khách sửa số" để KD nhập theo bữa.
            edit.Should().Contain("T3 350").And.Contain("nhiều bữa");
            (await OrdersAsync(s.LocA)).Should().Equal((Monday, "Submitted", 400m), (Monday.AddDays(1), "Submitted", 300m));
            (await _factory.QueryAsync(async db => (await OrderWeekLog.StateAsync(db, [s.LocA], Monday, null, Monday))[s.LocA].Kind)).Should().Be(OrderWeekLog.Edit);

            string? agree = await InScopeAsync(sp => sp.GetRequiredService<IOrderService>().ReplyWeek(s.Customer, user, "đồng ý"));
            agree.Should().Contain("đã xác nhận");
            (await OrdersAsync(s.LocA)).Select(o => o.Status).Should().OnlyContain(x => x == "Confirmed");
            p = await PointAsync(c, s.LocA);
            (p.GetProperty("confirmState").GetString(), p.GetProperty("confirmText").GetString(), p.GetProperty("confirmBy").GetString()).Should().Be(("CONFIRMED", "Khách đồng ý", "Chị Lan"));
            (await InScopeAsync(sp => sp.GetRequiredService<IOrderService>().ReplyWeek(s.Customer, user, "Thực đơn tuần sau"))).Should().BeNull("không phải lệnh tuần → bot xử lý như cũ");
        }

        [Fact]
        public async Task Cell_total_edit_and_confirm_for_customer_record_who_and_channel()
        {
            var s = await SeedAsync("OWS4");
            await SeedForecastAsync(s, s.LocA, Monday, "TRUA", 150);
            using var c = _factory.CreateAuthorizedClient();
            (await PointAsync(c, s.LocA)).GetProperty("confirmState").GetString().Should().Be("UNSENT");
            // DKT-3.1b (D-211 l): sửa tại ô theo bữa (trưa T4 = 90); số tổng ngày cho điểm nhiều bữa không chia.
            (await PostJson(c, "/api/Order/SaveWeekTotals", new { customerId = s.Customer, deliveryLocationId = s.LocA, weekStart = Monday, listDay = new[] { new { mealDate = Monday.AddDays(2), quantity = 90m } } })).Fail("nhiều bữa");
            (await PostJson(c, "/api/Order/SaveWeek", new { customerId = s.Customer, deliveryLocationId = s.LocA, weekStart = Monday, listMealTotal = new[] { new { mealDate = Monday.AddDays(2), contractMealId = s.MealTrua, quantity = 90m } } })).Ok();
            (await OrdersAsync(s.LocA)).Should().ContainSingle(o => o.Day == Monday.AddDays(2) && o.Qty == 90m);
            (await PostJson(c, "/api/Order/SendWeek", new { weekStart = Monday, customerId = s.Customer, listDeliveryLocationId = new[] { s.LocA } })).Ok();
            (await OrdersAsync(s.LocA)).Select(o => (o.Day, o.Qty)).Should().Equal((Monday, 150m), (Monday.AddDays(2), 90m));
            (await PostJson(c, "/api/Order/ConfirmWeekPoints", new { weekStart = Monday, listDeliveryLocationId = new[] { s.LocA }, channel = "PHONE" })).Ok();
            var p = await PointAsync(c, s.LocA);
            (p.GetProperty("confirmState").GetString(), p.GetProperty("confirmText").GetString(), p.GetProperty("confirmChannel").GetString()).Should().Be(("CONFIRMED", "KD xác nhận", "PHONE"));
            p.GetProperty("confirmBy").GetString().Should().NotBeNullOrEmpty();
        }

        [Fact]
        public async Task Edit_after_cutoff_is_refused_for_that_day_only()
        {
            var s = await SeedAsync("OWS2");
            await SeedForecastAsync(s, s.LocA, Monday, "TRUA", 200);
            await SeedForecastAsync(s, s.LocA, Monday.AddDays(1), "TRUA", 210);
            using var c = _factory.CreateAuthorizedClient();
            (await PostJson(c, "/api/Order/SendWeek", new { weekStart = Monday, customerId = s.Customer, listDeliveryLocationId = new[] { s.LocA } })).Ok();
            Guid user = await CustomerUserAsync(s);
            var before = _factory.Clock.FixedNow;
            _factory.Clock.FixedNow = new DateTime(2026, 12, 27, 21, 0, 0);
            try
            {
                string? r = await InScopeAsync(sp => sp.GetRequiredService<IOrderService>().ReplyWeek(s.Customer, user, "SỬA T2 10, T3 220"));
                r.Should().Contain("T3 220").And.Contain("nhiều bữa").And.Contain("Đã quá thời gian thay đổi").And.Contain("T2");
            }
            finally
            {
                _factory.Clock.FixedNow = before;
            }
            (await OrdersAsync(s.LocA)).Select(o => o.Qty).Should().Equal(new[] { 200m, 210m }, "T2 quá giờ chốt; T3 điểm nhiều bữa – KD nhập theo bữa");
        }

        [Fact]
        public async Task Week_close_auto_confirms_silent_points_only()
        {
            var s = await SeedAsync("OWS3");
            foreach (var loc in new[] { s.LocA, s.LocB })
            {
                await SeedForecastAsync(s, loc, Monday, "TRUA", 100);
            }
            using var c = _factory.CreateAuthorizedClient();
            (await PostJson(c, "/api/Order/SendWeek", new { weekStart = Monday, customerId = s.Customer })).Ok().GetProperty("points").GetInt32().Should().Be(2);
            Guid user = await CustomerUserAsync(s);
            (await InScopeAsync(sp => sp.GetRequiredService<IOrderService>().ReplyWeek(s.Customer, user, "SỬA " + "OWS3-B T2 120"))).Should().Contain("T2 120").And.Contain("nhiều bữa");
            var auto = await InScopeAsync(sp => sp.GetRequiredService<IOrderService>().AutoConfirmWeek(Monday), Guid.NewGuid());
            auto.Points.Should().BeGreaterThanOrEqualTo(1);
            auto.ByOwner.Values.SelectMany(x => x).Should().Contain(x => x.Contains("Nhà máy A")).And.NotContain(x => x.Contains("OWS3") && x.Contains("Nhà máy B"), "điểm B khách sửa số chờ KD → không tự xác nhận");
            (await OrdersAsync(s.LocA)).Single().Status.Should().Be("Confirmed");
            (await OrdersAsync(s.LocB)).Single().Should().Be((Monday, "Submitted", 100m), "điểm nhiều bữa: chờ KD nhập theo bữa, không tự chia");
            (await _factory.QueryAsync(async db => (await OrderWeekLog.StateAsync(db, [s.LocA], Monday, null, Monday))[s.LocA].Kind)).Should().Be(OrderWeekLog.Auto);
        }

        [Fact]
        public async Task Late_confirm_after_week_lock_fills_suggestion_for_unsent_point()
        {
            // DKT-LATE (anh báo 18/12): sau chốt tuần (20:00 Thứ 6 25/12) khách gọi đặt muộn – KD xác nhận thay khách điểm Chưa gửi; ngày chưa qua giờ chốt ngày lấy số gợi ý → Đã xác nhận.
            var s = await SeedAsync("OWS5");
            await SeedForecastAsync(s, s.LocA, Monday, "TRUA", 150);
            await SeedForecastAsync(s, s.LocA, Monday.AddDays(1), "TRUA", 160);
            var before = _factory.Clock.FixedNow;
            _factory.Clock.FixedNow = new DateTime(2026, 12, 26, 10, 0, 0);
            try
            {
                using var c = _factory.CreateAuthorizedClient();
                (await PointAsync(c, s.LocA)).GetProperty("confirmState").GetString().Should().Be("UNSENT");
                (await PostJson(c, "/api/Order/ConfirmWeekPoints", new { weekStart = Monday, listDeliveryLocationId = new[] { s.LocA }, channel = "PHONE" })).Code.Should().Be(400, "không cờ fillSuggestion thì điểm chưa có đơn không có gì để xác nhận");
                (await PostJson(c, "/api/Order/ConfirmWeekPoints", new { weekStart = Monday, listDeliveryLocationId = new[] { s.LocA }, channel = "PHONE", fillSuggestion = true })).Ok();
                (await OrdersAsync(s.LocA)).Select(o => (o.Day, o.Status, o.Qty)).Should().Equal((Monday, "Confirmed", 150m), (Monday.AddDays(1), "Confirmed", 160m));
                (await PointAsync(c, s.LocA)).GetProperty("confirmState").GetString().Should().Be("CONFIRMED");
            }
            finally
            {
                _factory.Clock.FixedNow = before;
            }
        }
        [Fact]
        public async Task Late_confirm_after_daily_cutoff_creates_next_day_order_waiting_for_approval()
        {
            // DKT-LATE-4 (anh báo 18/12): KD xác nhận thay khách lúc 21:00 Thứ 2 → Thứ 3 (đã qua 20:00, chưa tới 00:00) tạo đơn theo gợi ý + chờ lãnh đạo duyệt; Thứ 4 Đã xác nhận.
            var s = await SeedAsync("OWS6");
            await SeedForecastAsync(s, s.LocA, Monday.AddDays(1), "TRUA", 160);
            await SeedForecastAsync(s, s.LocA, Monday.AddDays(2), "TRUA", 170);
            var before = _factory.Clock.FixedNow;
            _factory.Clock.FixedNow = Monday.AddHours(21);
            try
            {
                using var c = _factory.CreateAuthorizedClient();
                var point = await PointAsync(c, s.LocA);
                point.GetProperty("listCell")[1].GetProperty("lateOpen").GetBoolean().Should().BeTrue();
                point.GetProperty("listCell")[0].GetProperty("lateOpen").GetBoolean().Should().BeFalse("Thứ 2 đã qua 00:00");
                var r = (await PostJson(c, "/api/Order/ConfirmWeekPoints", new { weekStart = Monday, listDeliveryLocationId = new[] { s.LocA }, channel = "PHONE", fillSuggestion = true })).Ok();
                r.GetProperty("approvalRequested").GetInt32().Should().Be(1);
                (await OrdersAsync(s.LocA)).Select(o => (o.Day, o.Status, o.Qty)).Should().Equal((Monday.AddDays(1), "Draft", 160m), (Monday.AddDays(2), "Confirmed", 170m));
                var tue = await _factory.QueryAsync(db => db.Order.AsNoTracking().SingleAsync(o => o.DeliveryLocationId == s.LocA && o.MealDate == Monday.AddDays(1) && !o.IsDeleted));
                var req = await _factory.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessId == tue.Id && a.BusinessType == "ORDER_CHANGE_AFTER_CUTOFF"));
                (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", req.Id), ("Approve", true))).Ok();
                (await OrdersAsync(s.LocA)).First().Status.Should().Be("Locked", "lãnh đạo duyệt → đơn Đã chốt");
            }
            finally
            {
                _factory.Clock.FixedNow = before;
            }
        }
    }
}

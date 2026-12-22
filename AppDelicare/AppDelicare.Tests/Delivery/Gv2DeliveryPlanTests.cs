using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Delivery
{
    /// <summary>
    /// GV-2 / GV-3 (D-213 b, c, d, p3): kế hoạch giao vận tuần. Mọi phần mới là tùy chọn + cảnh báo – test tên P3_ kiểm "không chặn":
    /// thiếu xe / quá tải / điểm chưa có xe chỉ cảnh báo · công bố khi chưa duyệt · ngày không có kế hoạch vẫn tự lập theo khu vực.
    /// <para>Bộ số: tuần sau, ca trưa 11:00. Khách KH-P có 3 điểm: P1 30 suất, P2 30 suất (tuyến cố định "Tuyến Q1" – xe 51A 50 suất, tài xế Tài),
    /// P3 20 suất (ngoài tuyến, gần P2). Xe nhà thứ hai 51B 100 suất.</para>
    /// </summary>
    public class Gv2DeliveryPlanTests
    {
        private static readonly DateTime Today = new(2035, 3, 14);
        private static readonly DateTime Week = DeliveryPlanStatus.WeekOf(Today).AddDays(7);

        private sealed record Seed(Guid Shift, Guid P1, Guid P2, Guid P3, Guid V1, Guid V2, Guid Driver, Guid DriverUser, Guid Ops, Guid Sales);

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string name, Guid? personId, params string[] screens)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = name, IsActive = true, AccountType = "INTERNAL", PrimaryGroupId = group, PersonId = personId });
                db.UserGroup.Add(new UserGroup { Id = group, Name = name, Code = name.ToUpperInvariant() });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                foreach (var screen in screens)
                {
                    bool view = screen.EndsWith(":view", StringComparison.Ordinal);
                    string link = "#/" + screen.Replace(":view", string.Empty);
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, LevelShow = 2, OrderShow = 1, IsActive = true };
                        db.ObjectMenu.Add(menu);
                        await db.SaveChangesAsync();
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = !view, AllowEdit = !view });
                }
            });
            return user;
        }

        private static async Task<Seed> SeedAsync(InMemoryApiFactory f, string orderStatus = OrderStatus.Confirmed)
        {
            f.Clock.FixedNow = Today.AddHours(9);
            Guid shift = Guid.NewGuid(), cus = Guid.NewGuid(), p1 = Guid.NewGuid(), p2 = Guid.NewGuid(), p3 = Guid.NewGuid(), v1 = Guid.NewGuid(), v2 = Guid.NewGuid();
            Guid drv = Guid.NewGuid(), person = Guid.NewGuid(), tpl = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Shift.Add(new Shift { Id = shift, Code = "CA-P", Name = "Ca trưa", StartTime = new TimeSpan(11, 0, 0), EndTime = new TimeSpan(14, 0, 0), Status = "Active" });
                db.Customer.Add(new Customer { Id = cus, Code = "KH-P", Name = "[DEMO] Công ty P", DisplayName = "Công ty P", CIF = "KH-P", CustomerType = "B2B", Status = "Active" });
                db.CustomerDeliveryLocation.AddRange(
                    new CustomerDeliveryLocation { Id = p1, CustomerId = cus, Code = "P1", Name = "Điểm P1", Latitude = 10.7700m, Longitude = 106.7000m, Status = "Active" },
                    new CustomerDeliveryLocation { Id = p2, CustomerId = cus, Code = "P2", Name = "Điểm P2", Latitude = 10.7800m, Longitude = 106.7000m, Status = "Active" },
                    new CustomerDeliveryLocation { Id = p3, CustomerId = cus, Code = "P3", Name = "Điểm P3", Latitude = 10.7810m, Longitude = 106.7010m, Status = "Active" });
                db.Person.Add(new Person { Id = person, FullName = "Tài xế Tài" });
                db.Employee.Add(new Employee { Id = drv, Code = "NV-P1", EmployeeCode = "NV-P1", FullName = "Tài xế Tài", PersonId = person, Status = "Active" });
                db.Vehicle.AddRange(
                    new Vehicle { Id = v1, Code = "XE-P1", LicensePlate = "51A-00001", VehicleType = "TRUCK", Capacity = 50, Status = "Active", DefaultDriverEmployeeId = drv },
                    new Vehicle { Id = v2, Code = "XE-P2", LicensePlate = "51B-00002", VehicleType = "TRUCK", Capacity = 100, Status = "Active" });
                db.DeliveryTemplate.Add(new DeliveryTemplate { Id = tpl, Name = "Tuyến Q1", ShiftId = shift, DefaultVehicleId = v1, DefaultDriverEmployeeId = drv, Status = "Active" });
                db.DeliveryTemplateStop.AddRange(new DeliveryTemplateStop { Id = Guid.NewGuid(), DeliveryTemplateId = tpl, DeliveryLocationId = p1, SequenceNo = 1 },
                    new DeliveryTemplateStop { Id = Guid.NewGuid(), DeliveryTemplateId = tpl, DeliveryLocationId = p2, SequenceNo = 2 });
                foreach (var (loc, qty) in new[] { (p1, 30m), (p2, 30m), (p3, 20m) })
                {
                    Guid order = Guid.NewGuid();
                    string no = "DH-P-" + qty + loc.ToString("N")[..4];
                    db.Order.Add(new Order { Id = order, OrderNumber = no, OrderNo = no, CustomerId = cus, DeliveryLocationId = loc, OrderDate = Today, MealDate = Week, DeliveryDate = Week,
                        Status = orderStatus, TotalQuantity = qty, TotalAmount = qty * 30_000 });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MealType = "TRUA", ShiftId = shift, Quantity = qty, UnitPrice = 30_000, LineAmount = qty * 30_000 });
                }
                return Task.CompletedTask;
            });
            Guid drvUser = await UserAsync(f, "gv2.tai", person, "log-my-trip");
            Guid ops = await UserAsync(f, "gv2.ops", null, "log-plan", "log-route");
            Guid sales = await UserAsync(f, "gv2.sales", null, "log-plan:view");
            return new Seed(shift, p1, p2, p3, v1, v2, drv, drvUser, ops, sales);
        }

        private static Task<LegacyResult> Create(HttpClient c) => c.PostJsonAsync("/api/DeliveryPlan/Create", new { weekStart = Week, listDay = new[] { 0 }, mode = "TPL" });

        private static JsonElement Cell(JsonElement plan, DateTime date)
            => plan.GetProperty("listDay").EnumerateArray().Single(d => d.GetProperty("date").GetDateTime() == date).GetProperty("listCell").EnumerateArray().First();

        private static List<string?> Kinds(JsonElement plan) => [.. plan.GetProperty("listWarning").EnumerateArray().Select(w => w.GetProperty("kind").GetString())];

        [Fact]
        public async Task P3_create_from_fixed_route_leaves_off_route_point_loose_and_only_warns()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var ops = f.CreateAuthorizedClient(s.Ops);
            var plan = (await Create(ops)).Ok();
            plan.GetProperty("status").GetString().Should().Be(DeliveryPlanStatus.Draft);
            var cell = Cell(plan, Week);
            var trip = cell.GetProperty("listTrip").EnumerateArray().Single();
            trip.GetProperty("vehicleId").GetGuid().Should().Be(s.V1, "tuyến cố định là gốc");
            trip.GetProperty("driverEmployeeId").GetGuid().Should().Be(s.Driver);
            trip.GetProperty("departTime").GetString().Should().NotBeNull();
            trip.GetProperty("listStop").EnumerateArray().Select(x => x.GetProperty("locationId").GetGuid()).Should().Equal(s.P1, s.P2);
            var loose = cell.GetProperty("listLoose").EnumerateArray().Single();
            loose.GetProperty("locationId").GetGuid().Should().Be(s.P3);
            loose.GetProperty("suggestTripId").GetGuid().Should().Be(trip.GetProperty("id").GetGuid(), "GV-3.1: gợi ý xe gần nhất");
            Kinds(plan).Should().Contain(["loose", "over"], "60 / 50 suất và điểm chưa có xe – chỉ cảnh báo");
            // Kinh doanh xem được, không sửa được.
            using var sales = f.CreateAuthorizedClient(s.Sales);
            var seen = (await sales.GetResultAsync($"/api/DeliveryPlan/GetDetail?id={plan.GetProperty("id").GetGuid()}")).Ok();
            seen.GetProperty("canEdit").GetBoolean().Should().BeFalse();
            var forbidden = await sales.PostAsync("/api/DeliveryPlan/Submit", LegacyHttp.Form(("Id", plan.GetProperty("id").GetGuid())));
            ((int)forbidden.StatusCode).Should().Be(403);
        }

        [Fact]
        public async Task P3_overload_balance_needs_a_vehicle_then_moves_the_fewest_points()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var ops = f.CreateAuthorizedClient(s.Ops);
            Guid id = (await Create(ops)).Ok().GetProperty("id").GetGuid();
            var b = (await ops.GetResultAsync($"/api/DeliveryPlan/GetBalance?planId={id}&date={Week:yyyy-MM-dd}&shiftId={s.Shift}")).Ok();
            b.GetProperty("possible").GetBoolean().Should().BeFalse();
            b.GetProperty("message").GetString().Should().Contain("cần thêm xe ngoài");
            (await ops.PostFormAsync("/api/DeliveryPlan/SaveTrip", ("PlanId", id), ("Date", Week), ("ShiftId", s.Shift), ("VehicleId", s.V2))).Ok();
            b = (await ops.GetResultAsync($"/api/DeliveryPlan/GetBalance?planId={id}&date={Week:yyyy-MM-dd}&shiftId={s.Shift}")).Ok();
            b.GetProperty("possible").GetBoolean().Should().BeTrue();
            b.GetProperty("listMove").GetArrayLength().Should().Be(1, "chuyển 1 điểm 30 suất là hết quá tải");
            var plan = (await ops.PostFormAsync("/api/DeliveryPlan/ApplyBalance", ("PlanId", id), ("Date", Week), ("ShiftId", s.Shift))).Ok();
            Kinds(plan).Should().NotContain("over");
        }

        [Fact]
        public async Task External_vehicle_is_a_vehicle_row_with_meal_capacity_and_extra_loop_is_allowed()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var ops = f.CreateAuthorizedClient(s.Ops);
            Guid id = (await Create(ops)).Ok().GetProperty("id").GetGuid();
            (await ops.PostFormAsync("/api/DeliveryPlan/SaveTrip", ("PlanId", id), ("Date", Week), ("ShiftId", s.Shift), ("ExternalVehicleName", "Xe thuê Minh Phát"))).Fail("số suất");
            var plan = (await ops.PostFormAsync("/api/DeliveryPlan/SaveTrip", ("PlanId", id), ("Date", Week), ("ShiftId", s.Shift), ("ExternalVehicleName", "Xe thuê Minh Phát"),
                ("ExternalCapacityMeals", 25m), ("ExternalDriverName", "Anh Phát"), ("DepartTime", "09:15"))).Ok();
            var ext = Cell(plan, Week).GetProperty("listTrip").EnumerateArray().Single(t => t.GetProperty("external").GetBoolean());
            ext.GetProperty("capacity").GetDecimal().Should().Be(25m);
            ext.GetProperty("driverName").GetString().Should().Be("Anh Phát");
            var v = await f.QueryAsync(db => db.Vehicle.AsNoTracking().SingleAsync(x => x.LicensePlate == "Xe thuê Minh Phát"));
            v.VehicleType.Should().Be(DeliveryPlanStatus.ExternalVehicleType);
            // Xe nhà chạy thêm vòng – vòng 2 tự đánh số.
            plan = (await ops.PostFormAsync("/api/DeliveryPlan/SaveTrip", ("PlanId", id), ("Date", Week), ("ShiftId", s.Shift), ("VehicleId", s.V1))).Ok();
            Cell(plan, Week).GetProperty("listTrip").EnumerateArray().Where(t => t.GetProperty("vehicleId").GetGuid() == s.V1).Select(t => t.GetProperty("loopNo").GetInt32())
                .Should().BeEquivalentTo([1, 2]);
        }

        [Fact]
        public async Task Submit_locks_editing_until_recall_and_coo_approval_sets_approved()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var ops = f.CreateAuthorizedClient(s.Ops);
            Guid id = (await Create(ops)).Ok().GetProperty("id").GetGuid();
            (await ops.PostFormAsync("/api/DeliveryPlan/Submit", ("Id", id))).Ok().GetProperty("status").GetString().Should().Be(DeliveryPlanStatus.Pending);
            (await ops.PostFormAsync("/api/DeliveryPlan/SaveTrip", ("PlanId", id), ("Date", Week), ("ShiftId", s.Shift), ("VehicleId", s.V2))).Fail(ConstantHelper.Message.PlanPendingLocked);
            (await ops.PostFormAsync("/api/DeliveryPlan/Recall", ("Id", id))).Ok().GetProperty("status").GetString().Should().Be(DeliveryPlanStatus.Draft);
            var sent = (await ops.PostFormAsync("/api/DeliveryPlan/Submit", ("Id", id), ("Note", "Tuần có thêm P3"))).Ok();
            Guid approval = sent.GetProperty("approvalId").GetGuid();
            using var coo = f.CreateAuthorizedClient();
            (await coo.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", approval), ("Approve", true), ("Note", "Đồng ý"))).Ok();
            var plan = (await ops.GetResultAsync($"/api/DeliveryPlan/GetDetail?id={id}")).Ok();
            plan.GetProperty("status").GetString().Should().Be(DeliveryPlanStatus.Approved);
            plan.GetProperty("listLog").EnumerateArray().Select(l => l.GetProperty("text").GetString()).Should().Contain(t => t!.StartsWith("Duyệt"));
        }

        [Fact]
        public async Task P3_publish_without_approval_generates_routes_for_locked_days_and_driver_sees_the_week()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f, OrderStatus.Locked);
            using var ops = f.CreateAuthorizedClient(s.Ops);
            Guid id = (await Create(ops)).Ok().GetProperty("id").GetGuid();
            var r = await ops.PostFormAsync("/api/DeliveryPlan/Publish", ("Id", id));
            var plan = r.Ok();
            r.Message.Should().Contain(ConstantHelper.Message.PlanPublishedNotApproved.Trim(), "công bố bất cứ lúc nào (D-213 m)");
            plan.GetProperty("status").GetString().Should().Be(DeliveryPlanStatus.Published);
            var trip = Cell(plan, Week).GetProperty("listTrip").EnumerateArray().Single();
            trip.GetProperty("deliveryRouteId").ValueKind.Should().Be(JsonValueKind.String, "đơn ngày đó đã chốt → sinh chuyến ngay");
            var route = await f.QueryAsync(db => db.DeliveryRoute.AsNoTracking().SingleAsync(x => x.DeliveryDate == Week && !x.IsDeleted));
            route.VehicleId.Should().Be(s.V1);
            var stops = await f.QueryAsync(db => db.DeliveryStop.AsNoTracking().Where(x => x.DeliveryRouteId == route.Id).OrderBy(x => x.SequenceNo).Select(x => x.DeliveryLocationId).ToListAsync());
            stops.Should().Equal(s.P1, s.P2);
            // Tài xế: lịch tuần từ kế hoạch đã công bố.
            using var drv = f.CreateAuthorizedClient(s.DriverUser);
            var week = (await drv.GetResultAsync($"/api/DeliveryPlan/GetMyWeek?weekStart={Week:yyyy-MM-dd}")).Ok();
            week.GetProperty("published").GetBoolean().Should().BeTrue();
            week.GetProperty("listTrip").EnumerateArray().Single().GetProperty("points").GetInt32().Should().Be(2);
            // Sửa sau công bố → "chưa áp dụng"; Áp dụng luôn = Công bố lại.
            plan = (await ops.PostFormAsync("/api/DeliveryPlan/MoveStop", ("PlanId", id), ("Date", Week), ("ShiftId", s.Shift), ("LocationId", s.P3), ("ToTripId", trip.GetProperty("id").GetGuid()))).Ok();
            plan.GetProperty("hasUnapplied").GetBoolean().Should().BeTrue();
            (await ops.PostFormAsync("/api/DeliveryPlan/Publish", ("Id", id))).Ok().GetProperty("hasUnapplied").GetBoolean().Should().BeFalse();
        }

        [Fact]
        public async Task P3_day_without_published_plan_keeps_area_auto_planning()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f, OrderStatus.Locked);
            using var ops = f.CreateAuthorizedClient(s.Ops);
            (await Create(ops)).Ok(); // nháp, chưa công bố
            using var scope = f.Services.CreateScope();
            var routes = scope.ServiceProvider.GetRequiredService<IDeliveryRouteService>();
            (await routes.GenerateFromPlanAsync(Week)).Should().BeNull("không có kế hoạch công bố → người gọi tự lập theo khu vực như cũ");
            (await routes.GenerateFromPlanAsync(Week.AddDays(14))).Should().BeNull();
        }

        [Fact]
        public async Task Fixed_routes_can_be_saved_listed_and_removed()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var ops = f.CreateAuthorizedClient(s.Ops);
            (await ops.PostJsonAsync("/api/DeliveryPlan/SaveTemplate", new { name = "Tuyến Q1", listLocationId = new[] { s.P3 } })).Fail("Đã có tuyến");
            var t = (await ops.PostJsonAsync("/api/DeliveryPlan/SaveTemplate", new { name = "Tuyến Q3", shiftId = s.Shift, defaultVehicleId = s.V2, listLocationId = new[] { s.P3, s.P2 } })).Ok();
            t.GetProperty("listStop").EnumerateArray().Select(x => x.GetProperty("locationId").GetGuid()).Should().Equal(s.P3, s.P2);
            var list = await ops.GetAsync("/api/DeliveryPlan/GetTemplates");
            (await LegacyResult.ReadAsync(list)).ListData.GetArrayLength().Should().Be(2);
            (await ops.PostFormAsync("/api/DeliveryPlan/DeleteTemplate", ("id", t.GetProperty("id").GetGuid()))).Ok();
            (await f.QueryAsync(db => db.DeliveryTemplateStop.AsNoTracking().CountAsync(x => !x.IsDeleted && x.DeliveryTemplateId == t.GetProperty("id").GetGuid()))).Should().Be(0);
        }
    }
}

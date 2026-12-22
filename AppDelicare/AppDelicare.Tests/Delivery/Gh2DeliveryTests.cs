using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Delivery
{
    /// <summary>
    /// GH-2.1 (D-198): Đóng gói &amp; Giao hàng theo vai – số nguyên món đếm (①), trạng thái duyệt xếp trên bảng điều phối (⑥), Sổ giao hàng một lần đọc (⑦),
    /// khay tại bếp ghi tay không khách (⑪), dòng Việc của tôi DRIVER / RECON / DISPATCH theo ca (②③④⑫), tài xế chỉ thao tác chuyến của mình,
    /// người nhận tin điểm trễ theo quyền + KD phụ trách (⑬). Mỗi test một factory riêng (ngày / quyền độc lập).
    /// </summary>
    public class Gh2DeliveryTests
    {
        private static readonly DateTime Today = new(2035, 1, 9);

        private static List<JsonElement> Tasks(JsonElement board) => board.GetProperty("listTask").EnumerateArray().ToList();

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string name, Guid? personId, params (string Screen, bool Add, bool Edit)[] rights)
        {
            Guid user = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = user, UserName = name, IsActive = true, AccountType = "INTERNAL", PrimaryGroupId = group, PersonId = personId });
                db.UserGroup.Add(new UserGroup { Id = group, Name = name, Code = name.ToUpperInvariant() });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                foreach (var (screen, add, edit) in rights)
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/" + screen);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = screen, MetaLink = "#/" + screen, LevelShow = 2, OrderShow = 1, IsActive = true };
                        db.ObjectMenu.Add(menu);
                        await db.SaveChangesAsync();
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = add, AllowEdit = edit });
                }
            });
            return user;
        }

        [Fact]
        public async Task Countable_dish_cells_are_whole_numbers_largest_remainder_and_total_matches()
        {
            using var f = new InMemoryApiFactory();
            Guid cai = Guid.NewGuid(), kg = Guid.NewGuid(), banh = Guid.NewGuid(), canh = Guid.NewGuid(), xoi = Guid.NewGuid(), shift = Guid.NewGuid();
            Guid o1 = Guid.NewGuid(), o2 = Guid.NewGuid(), o3 = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.AddRange(new UnitMeasure { Id = cai, Code = "CAI-GH2", Name = "Cái", DecimalPrecision = 0 }, new UnitMeasure { Id = kg, Code = "KG-GH2", Name = "kg", DecimalPrecision = 3 });
                db.Dish.AddRange(new Dish { Id = banh, Code = "BANH-GH2", Name = "Bánh flan", DefaultUnitId = cai, Status = "Active" },
                    new Dish { Id = canh, Code = "CANH-GH2", Name = "Canh chua", DefaultUnitId = kg, Status = "Active" },
                    new Dish { Id = xoi, Code = "XOI-GH2", Name = "Xôi khúc", DefaultUnitId = null, Status = "Active" });
                return Task.CompletedTask;
            });
            // KIT2-E18-1: 3 điểm chia lẻ theo lựa chọn món – 10,4 + 20,3 + 5,5 = 36,2 → 37 phần nguyên, phần dư theo phần lẻ lớn nhất.
            var demands = new List<ProductionRules.DishDemand>
            {
                new(o1, Guid.NewGuid(), shift, banh, 10.4m), new(o2, Guid.NewGuid(), shift, banh, 20.3m), new(o3, Guid.NewGuid(), shift, banh, 5.5m),
                new(o1, Guid.NewGuid(), shift, canh, 3.25m),
                new(o1, Guid.NewGuid(), shift, xoi, 7.6m), new(o2, Guid.NewGuid(), shift, xoi, 2.2m),
            };
            var q = await f.QueryAsync(db => PackingReadiness.CellQuantitiesAsync(db, demands));
            decimal[] flan = [q[(o1, shift, banh)], q[(o2, shift, banh)], q[(o3, shift, banh)]];
            flan.Should().OnlyContain(x => x == Math.Floor(x), "món đơn vị đếm: mỗi điểm giao số nguyên");
            flan.Sum().Should().Be(37m, "tổng món × ca làm tròn lên rồi chia – khớp tổng");
            flan.Should().Equal(11m, 20m, 6m);
            q[(o1, shift, canh)].Should().Be(3.25m, "món đơn vị cân giữ số lẻ");
            // D-198 d: món không có đơn vị mặc định tính theo suất → cũng đếm nguyên (9,8 → 10 = 8 + 2).
            q[(o1, shift, xoi)].Should().Be(8m);
            q[(o2, shift, xoi)].Should().Be(2m);
        }

        [Fact]
        public async Task Kitchen_trays_declare_and_discard_without_customer_and_clean_stock_follows()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            Guid cus = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Customer.Add(new Customer { Id = cus, Code = "KH-GH2K", Name = "Công ty GH2K", DisplayName = "Công ty GH2K", CIF = "KH-GH2K", CustomerType = "B2B", Status = "Active" });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            async Task<decimal> Ready() => (await c.GetResultAsync($"/api/PackagingLedger/GetCleanStock?date={Today:yyyy-MM-dd}")).Ok()
                .GetProperty("listType").EnumerateArray().Where(t => t.GetProperty("packagingType").GetString() == "KHAY").Select(t => t.GetProperty("ready").GetDecimal()).FirstOrDefault();

            (await Ready()).Should().Be(0m);
            (await c.PostFormAsync("/api/PackagingLedger/Record", ("TransactionType", "AVAILABLE"), ("PackagingType", "KHAY"), ("Quantity", 120), ("Reason", "Khai tồn đầu kỳ"))).Ok();
            (await Ready()).Should().Be(120m, "khai tồn tại bếp → khay sạch sẵn sàng (CEO2-E24-2)");
            (await c.PostFormAsync("/api/PackagingLedger/Record", ("TransactionType", "LOSS"), ("PackagingType", "KHAY"), ("Quantity", 500), ("Reason", "Khay móp"))).Fail("chỉ còn 120");
            (await c.PostFormAsync("/api/PackagingLedger/Record", ("TransactionType", "LOSS"), ("PackagingType", "KHAY"), ("Quantity", 7), ("Reason", "Khay móp"))).Ok();
            (await Ready()).Should().Be(113m, "loại khay hỏng tại bếp trừ khay sẵn sàng");
            (await c.PostFormAsync("/api/PackagingLedger/Record", ("TransactionType", "OUT"), ("PackagingType", "KHAY"), ("Quantity", 3), ("Reason", "x"))).Fail();
            (await c.PostFormAsync("/api/PackagingLedger/Record", ("CustomerId", cus), ("TransactionType", "AVAILABLE"), ("PackagingType", "KHAY"), ("Quantity", 3), ("Reason", "x"))).Fail("bỏ chọn khách");
            var rows = await f.QueryAsync(db => db.PackagingLedger.AsNoTracking().Where(l => l.CustomerId == null && l.TransactionAt >= Today).ToListAsync());
            rows.Select(r => (r.TransactionType, r.Quantity)).Should().BeEquivalentTo(new[] { ("AVAILABLE", 120m), ("LOSS", 7m) });
            rows.Should().OnlyContain(r => r.Note!.StartsWith("Ghi tay tại bếp"));
        }

        [Fact]
        public async Task Kitchen_stocktake_sets_counted_number_even_when_history_has_more_out_than_in()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            Guid cus = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Customer.Add(new Customer { Id = cus, Code = "KH-GH2S", Name = "Công ty GH2S", DisplayName = "Công ty GH2S", CIF = "KH-GH2S", CustomerType = "B2B", Status = "Active" });
                // Lịch sử cũ: giao 5.000 khay nhưng chưa từng khai tồn → sổ bếp âm (hiện 0).
                db.PackagingLedger.Add(new PackagingLedger { Id = Guid.NewGuid(), CustomerId = cus, TransactionType = "OUT", PackagingType = "KHAY", Quantity = 5000, TransactionAt = Today.AddDays(-3) });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            async Task<decimal> Ready() => (await c.GetResultAsync($"/api/PackagingLedger/GetCleanStock?date={Today:yyyy-MM-dd}")).Ok()
                .GetProperty("listType").EnumerateArray().Where(t => t.GetProperty("packagingType").GetString() == "KHAY").Select(t => t.GetProperty("ready").GetDecimal()).FirstOrDefault();

            (await Ready()).Should().Be(0m);
            (await c.PostFormAsync("/api/PackagingLedger/Record", ("TransactionType", "AVAILABLE"), ("PackagingType", "KHAY"), ("Quantity", 3000), ("Stocktake", true), ("Reason", "Đếm đầu kỳ"))).Ok();
            (await Ready()).Should().Be(3000m, "khai tồn = số đếm thực tế, không bị lịch sử giao cũ nuốt mất");
            (await c.PostFormAsync("/api/PackagingLedger/Record", ("TransactionType", "AVAILABLE"), ("PackagingType", "KHAY"), ("Quantity", 2950), ("Stocktake", true), ("Reason", "Đếm lại"))).Ok();
            (await Ready()).Should().Be(2950m, "đếm ít hơn sổ → dòng LOSS điều chỉnh");
            (await c.PostFormAsync("/api/PackagingLedger/Record", ("TransactionType", "AVAILABLE"), ("PackagingType", "KHAY"), ("Quantity", 2950), ("Stocktake", true), ("Reason", "Đếm lại"))).Ok();
            var rows = await f.QueryAsync(db => db.PackagingLedger.AsNoTracking().Where(l => l.CustomerId == null).ToListAsync());
            rows.Select(r => (r.TransactionType, r.Quantity)).Should().BeEquivalentTo(new[] { ("AVAILABLE", 8000m), ("LOSS", 50m) }, "đếm khớp lần 3 không ghi thêm dòng");
            rows.Should().OnlyContain(r => r.Note!.StartsWith("Khai tồn tại bếp: đếm thực tế"));
            (await c.PostFormAsync("/api/PackagingLedger/Record", ("CustomerId", cus), ("TransactionType", "LOSS"), ("PackagingType", "KHAY"), ("Quantity", 1), ("Stocktake", true), ("Reason", "x"))).Fail("bỏ chọn khách");
        }

        private sealed record Trip(Guid Shift, Guid RouteMine, Guid RouteOther, Guid StopOther, Guid Customer, Guid Employee, Guid Person, Guid Sales);

        /// <summary>Hôm nay: chuyến của tài xế (đã xếp – Loading) + chuyến của tài xế khác (đang giao); ngày hôm qua 1 chuyến đã xong. Khách có KD phụ trách.</summary>
        private static async Task<Trip> SeedTripsAsync(InMemoryApiFactory f)
        {
            Guid shift = Guid.NewGuid(), cus = Guid.NewGuid(), person = Guid.NewGuid(), emp = Guid.NewGuid(), other = Guid.NewGuid(), sales = Guid.NewGuid();
            Guid rMine = Guid.NewGuid(), rOther = Guid.NewGuid(), rOld = Guid.NewGuid(), sOther = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Shift.Add(new Shift { Id = shift, Code = "CA-GH2", Name = "Ca trưa GH2", StartTime = new TimeSpan(11, 0, 0), EndTime = new TimeSpan(13, 0, 0), Status = "Active" });
                db.User.Add(new User { Id = sales, UserName = "gh2.sales", IsActive = true });
                db.Customer.Add(new Customer { Id = cus, Code = "KH-GH2", Name = "Công ty GH2", DisplayName = "Công ty GH2", CIF = "KH-GH2", CustomerType = "B2B", Status = "Active", UserAssignId = sales });
                db.Person.Add(new Person { Id = person, FullName = "Tài xế GH2" });
                db.Employee.AddRange(new Employee { Id = emp, Code = "NV-GH2", EmployeeCode = "NV-GH2", FullName = "Tài xế GH2", PersonId = person, Status = "Active" },
                    new Employee { Id = other, Code = "NV-GH2B", EmployeeCode = "NV-GH2B", FullName = "Tài xế khác", Status = "Active" });
                void Route(Guid id, string no, DateTime day, Guid driver, string status, Guid stop, string stopStatus)
                {
                    Guid d = Guid.NewGuid();
                    db.DeliveryRoute.Add(new DeliveryRoute { Id = id, RouteNo = no, DeliveryDate = day, DriverId = driver, Status = status, PlannedStart = day.AddHours(10) });
                    db.DeliveryOrder.Add(new DeliveryOrder { Id = d, OrderId = Guid.NewGuid(), CustomerId = cus, DeliveryNumber = "GH-" + no, DeliveryDate = day, PlannedDeliveryTime = day.AddHours(11),
                        Status = stopStatus == "Delivered" ? DeliveryOrderStatus.Delivered : DeliveryOrderStatus.Planned, ShiftId = shift, DeliveryRouteId = id, MealQuantity = 50 });
                    db.DeliveryStop.Add(new DeliveryStop { Id = stop, DeliveryRouteId = id, DeliveryOrderId = d, CustomerId = cus, SequenceNo = 1, StopStatus = stopStatus, PlannedMealQty = 50 });
                }
                Route(rMine, "CX-GH2-1", Today, emp, DeliveryRouteStatus.Loading, Guid.NewGuid(), DeliveryStopStatus.Planned);
                Route(rOther, "CX-GH2-2", Today, other, DeliveryRouteStatus.InTransit, sOther, DeliveryStopStatus.Planned);
                Route(rOld, "CX-GH2-0", Today.AddDays(-1), emp, DeliveryRouteStatus.Completed, Guid.NewGuid(), DeliveryStopStatus.Delivered);
                // 8 khay giao kỳ trước chưa thu → thẻ điểm "thu 8 khay".
                db.PackagingLedger.Add(new PackagingLedger { Id = Guid.NewGuid(), TransactionAt = Today.AddDays(-1).AddHours(11), TransactionType = "OUT", PackagingType = "KHAY", Quantity = 8, CustomerId = cus });
                return Task.CompletedTask;
            });
            return new Trip(shift, rMine, rOther, sOther, cus, emp, person, sales);
        }

        [Fact]
        public async Task Book_reads_a_date_range_once_and_filters_by_shift()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var t = await SeedTripsAsync(f);
            using var c = f.CreateAuthorizedClient();
            var book = (await c.GetResultAsync($"/api/DeliveryRoute/GetBook?from={Today.AddDays(-6):yyyy-MM-dd}&to={Today:yyyy-MM-dd}")).Ok();
            var routes = book.GetProperty("listRoute").EnumerateArray().ToList();
            routes.Select(r => r.GetProperty("routeNo").GetString()).Should().Equal("CX-GH2-0", "CX-GH2-1", "CX-GH2-2");
            routes[0].GetProperty("deliveryDate").GetDateTime().Should().Be(Today.AddDays(-1));
            routes[1].GetProperty("listStop")[0].GetProperty("traysDue").GetDecimal().Should().Be(8m, "khay còn ở khách trước ngày giao");
            var none = (await c.GetResultAsync($"/api/DeliveryRoute/GetBook?from={Today:yyyy-MM-dd}&to={Today:yyyy-MM-dd}&shiftId={Guid.NewGuid()}")).Ok();
            none.GetProperty("listRoute").GetArrayLength().Should().Be(0, "lọc ca khác");
        }

        [Fact]
        public async Task Driver_sees_own_trip_rows_and_can_only_act_on_own_routes()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var t = await SeedTripsAsync(f);
            Guid driver = await UserAsync(f, "gh2.drv", t.Person, ("log-my-trip", true, true), ("home", false, false));
            using var c = f.CreateAuthorizedClient(driver);
            var board = (await c.GetResultAsync("/api/MyTask/GetMine")).Ok();
            var rows = Tasks(board).Where(x => x.GetProperty("source").GetString() == MyTaskService.SourceDriver).ToList();
            rows.Should().ContainSingle();
            rows[0].GetProperty("kind").GetString().Should().Be("DRIVER_DEPART");
            rows[0].GetProperty("title").GetString().Should().Be("Chuyến CX-GH2-1 đã xếp – đếm và nhận suất", "GV-1.1: chưa nhận suất thì việc là đếm và nhận suất");
            rows[0].GetProperty("link").GetString().Should().Be("#/log-my-trip");
            // Chuyến của tài xế khác: quyền Chuyến của tôi không đủ – máy chủ chặn.
            (await c.PostFormAsync("/api/DeliveryStop/Arrive", ("Id", t.StopOther))).Fail("không phải chuyến của bạn");
            (await c.PostFormAsync("/api/DeliveryRoute/Dispatch", ("Id", t.RouteOther))).Fail("không phải chuyến của bạn");
            // Không có quyền điều phối.
            (await c.GetAsync($"/api/DeliveryRoute/GetDispatchBoard?date={Today:yyyy-MM-dd}")).StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Late_stop_recipients_are_dispatch_and_cs_by_permission_plus_the_sales_owner()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var t = await SeedTripsAsync(f);
            Guid dispatcher = await UserAsync(f, "gh2.log", null, ("log-route", true, true));
            Guid cs = await UserAsync(f, "gh2.cs", null, ("log-complaint", true, true));
            Guid viewer = await UserAsync(f, "gh2.view", null, ("log-route", false, false), ("log-execution", false, false));
            var (staff, owners) = await f.QueryAsync(db => DeliveryRouteService.LateStopRecipientsAsync(db, [t.StopOther]));
            staff.Should().Contain([dispatcher, cs]);
            staff.Should().NotContain(viewer, "chỉ xem 2 màn không nhận tin điểm trễ (D-198 k)");
            owners[t.StopOther].Should().Be(t.Sales, "KD phụ trách khách (Customer.UserAssignId)");
        }

        [Fact]
        public async Task Recon_and_load_approval_status_and_dispatch_rows_by_shift()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(9);
            var t = await SeedTripsAsync(f);
            Guid order = Guid.NewGuid(), dOrder = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Order.Add(new Order { Id = order, OrderNumber = "PH-GH2R", OrderNo = "PH-GH2R", CustomerId = t.Customer, MealDate = Today, OrderDate = Today.AddDays(-2), Status = OrderStatus.Delivered, TotalQuantity = 50 });
                db.DeliveryOrder.Add(new DeliveryOrder { Id = dOrder, OrderId = order, CustomerId = t.Customer, DeliveryNumber = "GH-GH2R", DeliveryDate = Today, PlannedDeliveryTime = Today.AddHours(11), Status = DeliveryOrderStatus.Delivered });
                db.ProofOfDelivery.Add(new ProofOfDelivery { Id = Guid.NewGuid(), DeliveryOrderId = dOrder, ConfirmedAt = Today.AddHours(11), ReceivedAt = Today.AddHours(11), DeliveredQuantity = 50, AcceptedQuantity = 50 });
                db.ApprovalRequest.Add(new ApprovalRequest { Id = Guid.NewGuid(), RequestNo = "YC-GH2", BusinessType = DeliveryRules.LoadShortBusinessType, BusinessId = t.RouteMine, RequestStatus = "Pending", RequestedAt = Today.AddHours(8) });
                return Task.CompletedTask;
            });
            Guid pos = await UserAsync(f, "gh2.pos", null, ("crm-reconciliation", true, true), ("home", false, false));
            using (var c = f.CreateAuthorizedClient(pos))
            {
                var recon = Tasks((await c.GetResultAsync("/api/MyTask/GetMine")).Ok()).Single(x => x.GetProperty("source").GetString() == MyTaskService.SourceRecon);
                recon.GetProperty("title").GetString().Should().Be("1 điểm đã nhận hàng – xác nhận suất phục vụ");
                recon.GetProperty("link").GetString().Should().Be("#/crm-reconciliation?tab=PENDING");
            }
            using var admin = f.CreateAuthorizedClient();
            var dispatch = (await admin.GetResultAsync($"/api/DeliveryRoute/GetDispatchBoard?date={Today:yyyy-MM-dd}")).Ok();
            var mine = dispatch.GetProperty("listRoute").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == t.RouteMine);
            mine.GetProperty("loadApproval").GetString().Should().Be("PENDING");
            mine.GetProperty("loadApprovalName").GetString().Should().Be("Chờ duyệt xếp");
            dispatch.GetProperty("listRoute").EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == t.RouteOther).GetProperty("loadApproval").ValueKind.Should().Be(JsonValueKind.Null);
        }
    }
}

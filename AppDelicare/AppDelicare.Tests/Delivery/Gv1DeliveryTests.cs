using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Delivery
{
    /// <summary>
    /// GV-1 (D-213): tài xế nhận suất · giao suất · thu khay linh hoạt + ảnh biên bản.
    /// <para>Mỗi dòng "không được chặn" ở D-213 (m) có một test (tên bắt đầu M_): giao khác thứ tự · thu khay trước khi giao · thu một phần / nhiều lần ·
    /// người khác thu · kết thúc chuyến khi còn điểm / khay. Dòng "thiếu xe, quá tải, công bố bất cứ lúc nào" thuộc kế hoạch xe tuần (GV-2, chưa làm):
    /// phần đã có trong lõi – xe quá tải chỉ cảnh báo – test M_overloaded_vehicle_only_warns.</para>
    /// <para>Luật vẫn chặn D-213 (n): thiếu ảnh · giao quá số đã nhận · thu quá số khay ở điểm · lệch kế hoạch không lý do (tên bắt đầu N_). Lưu mẫu + 60 °C giữ như cũ
    /// (DeliveryTests / ProductionShiftTests).</para>
    /// <para>Bộ số: khách GV có 2 điểm giao – Căng tin A (kỳ trước còn 10 khay) và Căng tin B (kỳ trước còn 6 khay). Chuyến CX-GV-1 đang giao (tài xế Tài),
    /// điểm #1 A 30 suất, điểm #2 B 20 suất, đã nhận lên xe 30 / 20.</para>
    /// </summary>
    public class Gv1DeliveryTests
    {
        private static readonly DateTime Today = new(2035, 3, 14);
        private const string Tray = "KHAY-GV";
        private const string Photo = LegacyHttp.TestPhoto;

        private sealed record Seed(Guid Customer, Guid LocA, Guid LocB, Guid Route, Guid StopA, Guid StopB, Guid OrderA, Guid OrderB, Guid DoA, Guid DoB,
            Guid Driver, Guid DriverUser, Guid Other, Guid OtherUser, Guid LoadingRoute, Guid LoadingStop);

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
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/" + screen);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = screen, MetaLink = "#/" + screen, LevelShow = 2, OrderShow = 1, IsActive = true };
                        db.ObjectMenu.Add(menu);
                        await db.SaveChangesAsync();
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = true, AllowEdit = true });
                }
            });
            return user;
        }

        private static async Task<Seed> SeedAsync(InMemoryApiFactory f)
        {
            f.Clock.FixedNow = Today.AddHours(10);
            Guid cus = Guid.NewGuid(), locA = Guid.NewGuid(), locB = Guid.NewGuid(), route = Guid.NewGuid(), stopA = Guid.NewGuid(), stopB = Guid.NewGuid();
            Guid orderA = Guid.NewGuid(), orderB = Guid.NewGuid(), doA = Guid.NewGuid(), doB = Guid.NewGuid(), pDrv = Guid.NewGuid(), pOther = Guid.NewGuid();
            Guid drv = Guid.NewGuid(), other = Guid.NewGuid(), lRoute = Guid.NewGuid(), lStop = Guid.NewGuid(), lOrder = Guid.NewGuid(), lDo = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Customer.Add(new Customer { Id = cus, Code = "KH-GV", Name = "[DEMO] Công ty GV", DisplayName = "Công ty GV", CIF = "KH-GV", CustomerType = "B2B", Status = "Active" });
                db.CustomerDeliveryLocation.AddRange(new CustomerDeliveryLocation { Id = locA, CustomerId = cus, Code = "GV-A", Name = "Căng tin A", ContactName = "Chị Lan" },
                    new CustomerDeliveryLocation { Id = locB, CustomerId = cus, Code = "GV-B", Name = "Căng tin B", ContactName = "Anh Minh" });
                db.Person.AddRange(new Person { Id = pDrv, FullName = "Tài xế Tài" }, new Person { Id = pOther, FullName = "Tài xế Khác" });
                db.Employee.AddRange(new Employee { Id = drv, Code = "NV-GV1", EmployeeCode = "NV-GV1", FullName = "Tài xế Tài", PersonId = pDrv, Status = "Active" },
                    new Employee { Id = other, Code = "NV-GV2", EmployeeCode = "NV-GV2", FullName = "Tài xế Khác", PersonId = pOther, Status = "Active" });
                // Kỳ trước: 10 khay ở A, 6 khay ở B (đơn giao hôm qua, phiếu Chờ thu hồi).
                foreach (var (loc, qty, no) in new[] { (locA, 10, "GV-OLD-A"), (locB, 6, "GV-OLD-B") })
                {
                    Guid old = Guid.NewGuid();
                    db.DeliveryOrder.Add(new DeliveryOrder { Id = old, OrderId = Guid.NewGuid(), CustomerId = cus, CustomerDeliveryLocationId = loc, DeliveryLocationId = loc,
                        DeliveryNumber = no, DeliveryNo = no, DeliveryDate = Today.AddDays(-1), Status = DeliveryOrderStatus.Delivered });
                    db.PackagingLedger.Add(new PackagingLedger { Id = Guid.NewGuid(), CustomerId = cus, DeliveryLocationId = loc, TransactionType = "OUT", PackagingType = Tray,
                        Quantity = qty, TransactionAt = Today.AddDays(-1).AddHours(11), ReferenceNo = no });
                    db.ContainerReturn.Add(new ContainerReturn { Id = Guid.NewGuid(), DeliveryOrderId = old, CustomerId = cus, ReturnDate = Today.AddDays(-1), ExpectedQuantity = qty,
                        Status = ContainerReturnStatus.Expected, PackagingType = Tray });
                }
                void Point(Guid routeId, Guid stop, Guid order, Guid dOrder, Guid loc, int seq, decimal meals, string orderNo, string stopStatus, string doStatus)
                {
                    db.Order.Add(new Order { Id = order, OrderNumber = orderNo, OrderNo = orderNo, CustomerId = cus, DeliveryLocationId = loc, OrderDate = Today.AddDays(-2), MealDate = Today,
                        DeliveryDate = Today, Status = "InProduction", TotalQuantity = meals, TotalAmount = meals * 30_000 });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = order, MealType = "TRUA", Quantity = meals, UnitPrice = 30_000, LineAmount = meals * 30_000 });
                    Guid packing = Guid.NewGuid();
                    db.PackingOrder.Add(new PackingOrder { Id = packing, ProductionBatchId = Guid.NewGuid(), OrderId = order, PlannedQty = meals, Status = "Packed", PackingOrderNumber = "PK-" + orderNo, PackingDate = Today });
                    db.PackingResult.Add(new PackingResult { Id = Guid.NewGuid(), PackingOrderId = packing, PlannedQty = meals, PackedQuantity = meals, AcceptedQty = meals, PackagingType = Tray });
                    db.DeliveryOrder.Add(new DeliveryOrder { Id = dOrder, OrderId = order, CustomerId = cus, CustomerDeliveryLocationId = loc, DeliveryLocationId = loc, DeliveryRouteId = routeId,
                        DeliveryNumber = "GH-" + orderNo, DeliveryNo = "GH-" + orderNo, DeliveryDate = Today, PlannedDeliveryTime = Today.AddHours(11), Status = doStatus, MealQuantity = meals });
                    db.DeliveryStop.Add(new DeliveryStop { Id = stop, DeliveryRouteId = routeId, DeliveryOrderId = dOrder, CustomerId = cus, DeliveryLocationId = loc, SequenceNo = seq,
                        PlannedArrival = Today.AddHours(10 + seq), PlannedMealQty = meals, StopStatus = stopStatus });
                    db.DeliveryLoading.Add(new DeliveryLoading { Id = Guid.NewGuid(), DeliveryRouteId = routeId, DeliveryOrderId = dOrder, LoadedQty = meals, LoadingTime = Today.AddHours(8),
                        Status = DeliveryLoadingStatus.Loaded });
                }
                db.DeliveryRoute.Add(new DeliveryRoute { Id = route, RouteNo = "CX-GV-1", Code = "CX-GV-1", DeliveryDate = Today, DriverId = drv, Status = DeliveryRouteStatus.InTransit,
                    PlannedStart = Today.AddHours(9), PlannedEnd = Today.AddHours(13), ActualStart = Today.AddHours(9) });
                Point(route, stopA, orderA, doA, locA, 1, 30, "DH-GV-A", DeliveryStopStatus.Planned, DeliveryOrderStatus.InTransit);
                Point(route, stopB, orderB, doB, locB, 2, 20, "DH-GV-B", DeliveryStopStatus.Planned, DeliveryOrderStatus.InTransit);
                db.DeliveryEvent.AddRange(
                    new DeliveryEvent { Id = Guid.NewGuid(), DeliveryRouteId = route, EventType = DeliveryCode.EventLoaded, EventAt = Today.AddHours(8), CreatedDate = Today.AddHours(8) },
                    new DeliveryEvent { Id = Guid.NewGuid(), DeliveryRouteId = route, EventType = DeliveryCode.EventPicked, EventAt = Today.AddHours(8.5), CreatedDate = Today.AddHours(8.5) });
                // Chuyến thứ hai đã xếp, chưa nhận suất (Đang xếp).
                db.DeliveryRoute.Add(new DeliveryRoute { Id = lRoute, RouteNo = "CX-GV-2", Code = "CX-GV-2", DeliveryDate = Today, DriverId = drv, Status = DeliveryRouteStatus.Loading,
                    PlannedStart = Today.AddHours(14), PlannedEnd = Today.AddHours(16) });
                Point(lRoute, lStop, lOrder, lDo, locA, 1, 40, "DH-GV-C", DeliveryStopStatus.Planned, DeliveryOrderStatus.Planned);
                db.DeliveryEvent.Add(new DeliveryEvent { Id = Guid.NewGuid(), DeliveryRouteId = lRoute, EventType = DeliveryCode.EventLoaded, EventAt = Today.AddHours(9), CreatedDate = Today.AddHours(9) });
                return Task.CompletedTask;
            });
            Guid drvUser = await UserAsync(f, "gv.tai", pDrv, "log-my-trip");
            Guid otherUser = await UserAsync(f, "gv.khac", pOther, "log-my-trip");
            return new Seed(cus, locA, locB, route, stopA, stopB, orderA, orderB, doA, doB, drv, drvUser, other, otherUser, lRoute, lStop);
        }

        private static Task<LegacyResult> Deliver(HttpClient c, Guid stop, decimal delivered, decimal accepted, string? reason = null, string? photo = Photo)
            => c.PostFormAsync("/api/DeliveryStop/Deliver", ("Id", stop), ("TemperatureC", 65m), ("DeliveredQuantity", delivered), ("AcceptedQuantity", accepted),
                ("ReceiverName", "Chị Lan"), ("PackagingQuantity", accepted), ("RejectReasonCode", reason), ("PhotoUrl", photo));

        private static Task<LegacyResult> Collect(HttpClient c, Guid stop, int qty, string? leave = null, string? photo = Photo, Guid? collector = null)
            => c.PostJsonAsync("/api/DeliveryStop/CollectTrays", new
            {
                id = stop, listReturn = qty > 0 ? new[] { new { packagingType = Tray, returnedQty = qty, damagedQty = 0 } } : [], photoUrl = photo, leaveReason = leave, collectorRouteId = collector,
            });

        private static Task<decimal> AtAsync(InMemoryApiFactory f, Guid customer, Guid loc)
            => f.QueryAsync(async db => (await PackagingRules.AtLocationAsync(db, customer, loc)).Values.Sum());

        private static JsonElement StopOf(JsonElement detail, Guid stop) => detail.GetProperty("listStop").EnumerateArray().Single(s => s.GetProperty("id").GetGuid() == stop);

        // ------------------------------------------------------------------ D-213 (m): không được chặn

        [Fact]
        public async Task M_delivering_out_of_planned_order_is_allowed()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            // Điểm #2 trước, rồi điểm #1 – không chặn theo thứ tự kế hoạch.
            (await Deliver(c, s.StopB, 20, 20)).Ok();
            var done = (await Deliver(c, s.StopA, 30, 30)).Ok();
            done.GetProperty("route").GetProperty("status").GetString().Should().Be(DeliveryRouteStatus.Completed, "giao đủ mọi điểm → phần suất xong");
        }

        [Fact]
        public async Task M_collecting_trays_before_delivering_meals_is_allowed()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            (await Collect(c, s.StopA, 4)).Ok();
            (await AtAsync(f, s.Customer, s.LocA)).Should().Be(6m, "10 khay kỳ trước − 4 thu trước khi giao");
            var stop = await f.QueryAsync(db => db.DeliveryStop.AsNoTracking().SingleAsync(x => x.Id == s.StopA));
            stop.StopStatus.Should().Be(DeliveryStopStatus.Planned, "thu khay không đổi trạng thái giao suất");
            (await Deliver(c, s.StopA, 30, 30)).Ok();
            (await AtAsync(f, s.Customer, s.LocA)).Should().Be(36m, "6 còn lại + 30 khay của bữa vừa giao");
        }

        [Fact]
        public async Task M_partial_and_repeated_collection_keeps_the_rest_tracked_with_the_original_date()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            (await Collect(c, s.StopA, 3)).Ok();
            (await Collect(c, s.StopA, 4)).Ok();
            (await AtAsync(f, s.Customer, s.LocA)).Should().Be(3m);
            var slips = await f.QueryAsync(db => (from cr in db.ContainerReturn.AsNoTracking()
                                                  join d in db.DeliveryOrder.AsNoTracking() on cr.DeliveryOrderId equals d.Id
                                                  where !cr.IsDeleted && d.CustomerDeliveryLocationId == s.LocA
                                                  select cr).ToListAsync());
            var open = slips.Where(x => x.Status == ContainerReturnStatus.Expected).ToList();
            open.Sum(x => x.ExpectedQuantity).Should().Be(3, "phần còn lại vẫn là phiếu Chờ thu hồi");
            open.Should().OnlyContain(x => x.ReturnDate == Today.AddDays(-1), "giữ ngày cũ để vẫn tính quá hạn");
            slips.Where(x => x.Status == ContainerReturnStatus.Returned).Sum(x => x.ReturnedQuantity).Should().Be(7);
            var ins = await f.QueryAsync(db => db.PackagingLedger.AsNoTracking().Where(l => l.TransactionType == "IN" && l.DeliveryLocationId == s.LocA).ToListAsync());
            ins.Should().HaveCount(2).And.OnlyContain(l => l.DeliveryRouteId == s.Route);
        }

        [Fact]
        public async Task M_another_driver_collects_trays_left_after_the_trip_ended()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var tai = f.CreateAuthorizedClient(s.DriverUser);
            using var khac = f.CreateAuthorizedClient(s.OtherUser);
            // Đang giao: tài xế khác không thu được khay của chuyến đang chạy.
            (await Collect(khac, s.StopB, 2)).Fail("chỉ tài xế của chuyến đó");
            (await Deliver(tai, s.StopA, 30, 30)).Ok();
            (await Deliver(tai, s.StopB, 20, 20)).Ok();
            (await tai.PostFormAsync("/api/DeliveryRoute/Finish", ("Id", s.Route))).Ok();
            using var admin = f.CreateAuthorizedClient();
            var pending = (await admin.GetResultAsync("/api/DeliveryRoute/GetTrayPending")).Ok().EnumerateArray().ToList();
            pending.Select(p => p.GetProperty("locationName").GetString()).Should().BeEquivalentTo(["Căng tin A", "Căng tin B"]);
            pending.Single(p => p.GetProperty("locationId").GetGuid() == s.LocB).GetProperty("trays").GetDecimal().Should().Be(26m, "6 kỳ trước + 20 bữa vừa giao");
            (await admin.PostFormAsync("/api/DeliveryRoute/AssignTrayPending", ("DeliveryLocationId", s.LocB), ("DriverId", s.Other))).Ok();
            var mine = (await khac.GetResultAsync("/api/DeliveryRoute/GetMyTrayPending")).Ok().EnumerateArray().ToList();
            mine.Should().Contain(p => p.GetProperty("locationId").GetGuid() == s.LocB && p.GetProperty("driverId").GetGuid() == s.Other);
            (await Collect(khac, s.StopB, 26)).Ok();
            (await AtAsync(f, s.Customer, s.LocB)).Should().Be(0m);
            pending = (await admin.GetResultAsync("/api/DeliveryRoute/GetTrayPending")).Ok().EnumerateArray().ToList();
            pending.Should().NotContain(p => p.GetProperty("locationId").GetGuid() == s.LocB);
            var task = await f.QueryAsync(db => db.WorkTask.AsNoTracking().SingleAsync(t => t.SourceKey == "TRAY:" + s.LocB.ToString("N")));
            task.Status.Should().Be(WorkTaskCode.AutoClosed, "lấy hết khay → việc lấy khay tự xong");
        }

        [Fact]
        public async Task M_finishing_a_trip_with_open_points_and_trays_is_allowed_with_a_reason()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            (await Deliver(c, s.StopA, 30, 30)).Ok();
            (await c.PostFormAsync("/api/DeliveryRoute/Finish", ("Id", s.Route))).Fail("Còn 1 điểm chưa giao");
            var fin = (await c.PostFormAsync("/api/DeliveryRoute/Finish", ("Id", s.Route), ("Reason", "Kẹt xe, khách hẹn chiều"))).Ok();
            fin.GetProperty("route").GetProperty("status").GetString().Should().Be(DeliveryRouteStatus.Completed);
            var b = await f.QueryAsync(db => db.DeliveryStop.AsNoTracking().SingleAsync(x => x.Id == s.StopB));
            b.StopStatus.Should().Be(DeliveryStopStatus.Failed, "điểm chưa giao sang Cần giao lại");
            (await f.QueryAsync(db => db.DeliveryOrder.AsNoTracking().SingleAsync(x => x.Id == s.DoB))).Status.Should().Be(DeliveryOrderStatus.Failed);
            var events = await f.QueryAsync(db => db.DeliveryEvent.AsNoTracking().Where(e => e.DeliveryRouteId == s.Route).Select(e => e.EventType).ToListAsync());
            events.Should().Contain([DeliveryCode.EventFinished, DeliveryCode.EventTrayLeft]);
            // Chuyến chỉ còn chờ khay không làm tài xế bận: chuyến khác cùng giờ gán được cho tài xế.
            using var admin = f.CreateAuthorizedClient();
            Guid planned = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.DeliveryRoute.Add(new DeliveryRoute { Id = planned, RouteNo = "CX-GV-3", Code = "CX-GV-3", DeliveryDate = Today, Status = DeliveryRouteStatus.Planned,
                    PlannedStart = Today.AddHours(10), PlannedEnd = Today.AddHours(12) });
                return Task.CompletedTask;
            });
            (await admin.PutFormAsync("/api/DeliveryRoute/Update", ("Id", planned), ("Name", "CX-GV-3"), ("DriverId", s.Driver), ("PlannedStart", Today.AddHours(10).ToString("yyyy-MM-ddTHH:mm:ss")),
                ("PlannedEnd", Today.AddHours(12).ToString("yyyy-MM-ddTHH:mm:ss")))).Ok();
        }

        [Fact]
        public async Task M_overloaded_vehicle_only_warns()
        {
            // D-213 (m) "thiếu xe, quá tải": lõi hiện tại chỉ cảnh báo quá tải (RouteOverCapacity là cảnh báo, không phải lỗi) – kế hoạch xe tuần ở GV-2.
            ConstantHelper.Message.RouteOverCapacity.Should().NotBeNullOrEmpty();
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            Guid truck = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Vehicle.Add(new Vehicle { Id = truck, Code = "XE-GV", LicensePlate = "51C-000.01", Capacity = 10, Status = "Active" });
                return Task.CompletedTask;
            });
            using var admin = f.CreateAuthorizedClient();
            (await admin.PostFormAsync("/api/DeliveryRoute/Reassign", ("Id", s.LoadingRoute), ("VehicleId", truck))).Ok();
        }

        // ------------------------------------------------------------------ D-213 (n): vẫn chặn

        [Fact]
        public async Task N_missing_photo_is_blocked_for_deliver_collect_and_correct()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            (await Deliver(c, s.StopA, 30, 30, photo: null)).Fail(ConstantHelper.Message.PhotoRequired);
            (await Collect(c, s.StopA, 2, photo: null)).Fail(ConstantHelper.Message.PhotoRequired);
            (await Deliver(c, s.StopA, 30, 30)).Ok();
            (await c.PostJsonAsync("/api/DeliveryStop/Correct", new { id = s.StopA, acceptedQuantity = 29, rejectReasonCode = "SHORTAGE", reason = "Đếm lại" })).Fail(ConstantHelper.Message.PhotoRequired);
        }

        [Fact]
        public async Task N_delivering_more_than_picked_and_mismatch_without_reason_are_blocked()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            (await Deliver(c, s.StopA, 31, 31, "OTHER")).Fail("Không giao quá 30 suất");
            (await Deliver(c, s.StopA, 28, 28)).Fail("khác kế hoạch 30 – chọn lý do");
            var ok = (await Deliver(c, s.StopA, 28, 28, "SHORTAGE")).Ok();
            StopOf(ok, s.StopA).GetProperty("stopStatus").GetString().Should().Be(DeliveryStopStatus.Delivered);
            var pod = await f.QueryAsync(db => db.ProofOfDelivery.AsNoTracking().SingleAsync(p => p.DeliveryOrderId == s.DoA));
            pod.PhotoUrl.Should().Be(Photo);
        }

        [Fact]
        public async Task N_trays_are_counted_per_delivery_point_and_cannot_exceed_the_point()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            // Khách có 16 khay (10 ở A + 6 ở B) nhưng điểm B chỉ có 6 – không lẫn khay giữa hai điểm.
            (await Collect(c, s.StopB, 7)).Fail("Điểm giao Căng tin B chỉ còn 6");
            (await Collect(c, s.StopB, 6)).Ok();
            (await AtAsync(f, s.Customer, s.LocA)).Should().Be(10m, "điểm A không bị trừ");
        }

        // ------------------------------------------------------------------ nhận suất · sửa số · xếp có điều kiện · đối soát

        [Fact]
        public async Task Pick_is_required_before_dispatch_and_differences_need_point_numbers_and_reason()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            using var admin = f.CreateAuthorizedClient();
            var detail = (await admin.GetResultAsync($"/api/DeliveryRoute/GetDetail?id={s.LoadingRoute}")).Ok();
            detail.GetProperty("listBlocker").EnumerateArray().Select(x => x.GetString()).Should().Contain(ConstantHelper.Message.RouteNotPicked);
            detail.GetProperty("allowedActions").EnumerateArray().Select(x => x.GetString()).Should().Contain("pick");
            (await c.PostJsonAsync("/api/DeliveryRoute/Pick", new { id = s.LoadingRoute, totalQuantity = 38 })).Fail("khác số đã xếp (40)");
            (await c.PostJsonAsync("/api/DeliveryRoute/Pick", new { id = s.LoadingRoute, totalQuantity = 38, listItem = new[] { new { deliveryOrderId = await DoOf(f, s.LoadingStop), loadedQty = 38 } } }))
                .Fail(ConstantHelper.Message.PickReasonRequired);
            (await c.PostJsonAsync("/api/DeliveryRoute/Pick", new
            {
                id = s.LoadingRoute, totalQuantity = 38, reason = "2 hộp móp để lại bếp",
                listItem = new[] { new { deliveryOrderId = await DoOf(f, s.LoadingStop), loadedQty = 38 } },
            })).Ok();
            detail = (await admin.GetResultAsync($"/api/DeliveryRoute/GetDetail?id={s.LoadingRoute}")).Ok();
            detail.GetProperty("listBlocker").EnumerateArray().Select(x => x.GetString()).Should().NotContain(ConstantHelper.Message.RouteNotPicked);
            StopOf(detail, s.LoadingStop).GetProperty("loadedQty").GetDecimal().Should().Be(38m);
            // Chuyến của tài xế khác: không nhận suất được.
            using var khac = f.CreateAuthorizedClient(s.OtherUser);
            (await khac.PickAsync(s.LoadingRoute, 38)).Fail("không phải chuyến của bạn");
        }

        private static Task<Guid> DoOf(InMemoryApiFactory f, Guid stop) => f.QueryAsync(db => db.DeliveryStop.AsNoTracking().Where(x => x.Id == stop).Select(x => x.DeliveryOrderId!.Value).SingleAsync());

        [Fact]
        public async Task Correct_updates_numbers_with_reason_and_photo_and_locks_after_sales_confirms()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            (await Deliver(c, s.StopA, 30, 28, "SHORTAGE")).Ok();
            (await Collect(c, s.StopA, 5)).Ok();
            (await c.PostJsonAsync("/api/DeliveryStop/Correct", new { id = s.StopA, acceptedQuantity = 29, rejectReasonCode = "SHORTAGE", reason = "x", photoUrl = Photo })).Fail();
            var fixedOk = (await c.PostJsonAsync("/api/DeliveryStop/Correct", new
            {
                id = s.StopA, acceptedQuantity = 29, rejectReasonCode = "SHORTAGE", reason = "Khách đếm lại còn thiếu 1", photoUrl = Photo,
                listTray = new[] { new { packagingType = Tray, returnedQty = 3, damagedQty = 0 } },
            })).Ok();
            (await f.QueryAsync(db => db.ProofOfDelivery.AsNoTracking().SingleAsync(p => p.DeliveryOrderId == s.DoA))).AcceptedQuantity.Should().Be(29m);
            var ledger = await f.QueryAsync(db => db.PackagingLedger.AsNoTracking().Where(l => l.TransactionType == "IN" && l.DeliveryLocationId == s.LocA && l.DeliveryRouteId == s.Route).ToListAsync());
            ledger.Sum(l => l.Quantity).Should().Be(3m, "thu 5 rồi sửa còn 3 = dòng đảo −2, sổ chỉ ghi thêm");
            ledger.Should().Contain(l => l.Quantity < 0);
            (await f.QueryAsync(db => db.DeliveryEvent.AsNoTracking().CountAsync(e => e.DeliveryStopId == s.StopA && e.EventType == DeliveryCode.EventCorrected))).Should().Be(1);
            // KD xác nhận đối soát → khóa sửa số suất.
            await f.SeedAsync(async db =>
            {
                var recon = await db.OrderReconciliation.FirstOrDefaultAsync(r => r.OrderId == s.OrderA);
                if (recon == null)
                {
                    db.OrderReconciliation.Add(recon = new OrderReconciliation { Id = Guid.NewGuid(), OrderId = s.OrderA, ReconciliationDate = Today });
                }
                recon.Status = ReconciliationStatus.Closed;
            });
            (await c.PostJsonAsync("/api/DeliveryStop/Correct", new { id = s.StopA, acceptedQuantity = 30, reason = "Đếm lại đủ", photoUrl = Photo })).Fail("Kinh doanh đã xác nhận đối soát");
        }

        [Fact]
        public async Task Reconciliation_is_created_at_delivery_without_waiting_for_trays()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            (await Deliver(c, s.StopB, 20, 20)).Ok();
            (await AtAsync(f, s.Customer, s.LocB)).Should().Be(26m, "khay chưa thu");
            (await f.QueryAsync(db => db.OrderReconciliation.AsNoTracking().AnyAsync(r => r.OrderId == s.OrderB && !r.IsDeleted))).Should().BeTrue("đối soát tự lập khi giao suất");
        }

        [Fact]
        public async Task Conditionally_loaded_route_checks_only_batches_of_dishes_on_the_truck()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            Guid plan = Guid.NewGuid(), poA = Guid.NewGuid(), poB = Guid.NewGuid(), bA = Guid.NewGuid(), bB = Guid.NewGuid(), dishA = Guid.NewGuid(), dishB = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Dish.AddRange(new Dish { Id = dishA, Code = "GV-COM", Name = "Cơm GV", Status = "Active" }, new Dish { Id = dishB, Code = "GV-CANH", Name = "Canh GV", Status = "Active" });
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, ProductionDate = Today, Status = "Released", PlanNo = "KH-GV" });
                db.ProductionOrder.AddRange(new ProductionOrder { Id = poA, ProductionPlanId = plan, DishId = dishA, RecipeId = Guid.NewGuid(), PlannedQty = 40, Status = "InProgress", ProductionOrderNumber = "SX-GV-A" },
                    new ProductionOrder { Id = poB, ProductionPlanId = plan, DishId = dishB, RecipeId = Guid.NewGuid(), PlannedQty = 40, Status = "InProgress", ProductionOrderNumber = "SX-GV-B" });
                db.ProductionBatch.AddRange(new ProductionBatch { Id = bA, ProductionOrderId = poA, DishId = dishA, BatchNumber = "ME-GV-A", BatchNo = "ME-GV-A", Status = "Packed" },
                    new ProductionBatch { Id = bB, ProductionOrderId = poB, DishId = dishB, BatchNumber = "ME-GV-B", BatchNo = "ME-GV-B", Status = "Cooking" });
                // Chỉ món A đã chia cho đơn của chuyến (lệnh chia suất Đã chia) – món B chưa lên xe.
                var order = await db.DeliveryOrder.Where(d => d.DeliveryRouteId == s.LoadingRoute).Select(d => d.OrderId).FirstAsync();
                foreach (var p in db.PackingOrder.Where(p => p.OrderId == order))
                {
                    p.ProductionBatchId = bA;
                }
            });
            var rules = new BusinessRulesOptions { DeliveryRequirePackedBatches = true, DeliveryRequireSampleRetained = false, DeliveryRequireLoading = true };
            async Task<List<string>> Blockers() => await f.QueryAsync(async db => await DeliveryRules.DispatchBlockersAsync(db, await db.DeliveryRoute.AsNoTracking().SingleAsync(r => r.Id == s.LoadingRoute), rules));
            (await Blockers()).Should().Contain(b => b.Contains("ME-GV-B"), "chuyến xếp đủ: xét mọi mẻ của ca như cũ");
            await f.SeedAsync(async db => (await db.DeliveryRoute.SingleAsync(r => r.Id == s.LoadingRoute)).Description = "Xếp có điều kiện 09:00: thiếu canh (DH-GV-C: thiếu Canh GV)");
            (await Blockers()).Should().NotContain(b => b.Contains("ME-GV-B"), "xếp có điều kiện: chỉ xét món có trên xe (D-213 o)");
        }

        // ------------------------------------------------------------------ GV-1.6 đếm lại · GV-1.7 đơn đổi · mất sóng · tọa độ (D-213 p2, p3 – tùy chọn, không chặn)

        private static Task<LegacyResult> DeliverEx(HttpClient c, Guid stop, decimal delivered, decimal? counted = null, string? countReason = null, string? clientId = null,
            string? reason = null)
            => c.PostFormAsync("/api/DeliveryStop/Deliver", ("Id", stop), ("TemperatureC", 65m), ("DeliveredQuantity", delivered), ("AcceptedQuantity", delivered),
                ("ReceiverName", "Chị Lan"), ("PackagingQuantity", delivered), ("RejectReasonCode", reason), ("PhotoUrl", Photo), ("CountedQuantity", counted),
                ("CountReason", countReason), ("ClientEventId", clientId), ("Latitude", 10.7760001m), ("Longitude", 106.7000002m));

        [Fact]
        public async Task P3_recount_on_the_truck_is_optional_and_a_different_count_only_needs_a_reason()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            (await DeliverEx(c, s.StopA, 30)).Ok(); // không đếm lại → giao như cũ
            (await DeliverEx(c, s.StopB, 22, counted: 22, reason: "OTHER")).Fail("Số đếm trên xe khác 20");
            var ok = (await DeliverEx(c, s.StopB, 22, counted: 22, countReason: "Bếp cho thêm 2 suất", reason: "OTHER")).Ok();
            StopOf(ok, s.StopB).GetProperty("stopStatus").GetString().Should().Be(DeliveryStopStatus.Delivered, "đếm được 22 → giao tới 22 không bị chặn");
            var recount = await f.QueryAsync(db => db.DeliveryEvent.AsNoTracking().SingleAsync(e => e.DeliveryRouteId == s.Route && e.EventType == DeliveryCode.EventRecount));
            recount.Quantity.Should().Be(2m, "lưu số chênh (GAP-GV-02 – DeliveryEvent.Quantity)");
            var delivered = await f.QueryAsync(db => db.DeliveryEvent.AsNoTracking().Where(e => e.DeliveryRouteId == s.Route && e.EventType == DeliveryCode.EventDelivered).ToListAsync());
            delivered.Should().OnlyContain(e => e.Latitude == 10.7760001m && e.Longitude == 106.7000002m, "GPS lúc giao lưu kèm sự kiện");
        }

        [Fact]
        public async Task P3_resending_an_offline_action_with_the_same_client_id_records_it_once()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            (await DeliverEx(c, s.StopA, 30, clientId: "q-a1")).Ok();
            var again = await DeliverEx(c, s.StopA, 30, clientId: "q-a1");
            again.Ok();
            again.Message.Should().Be(ConstantHelper.Message.OfflineReplayed);
            (await f.QueryAsync(db => db.DeliveryEvent.AsNoTracking().CountAsync(e => e.DeliveryStopId == s.StopA && e.EventType == DeliveryCode.EventDelivered))).Should().Be(1);
            var tray = new { id = s.StopB, listReturn = new[] { new { packagingType = Tray, returnedQty = 2, damagedQty = 0 } }, photoUrl = Photo, clientEventId = "q-b1" };
            (await c.PostJsonAsync("/api/DeliveryStop/CollectTrays", tray)).Ok();
            (await c.PostJsonAsync("/api/DeliveryStop/CollectTrays", tray)).Ok();
            (await AtAsync(f, s.Customer, s.LocB)).Should().Be(4m, "6 khay − 2, lần gửi lại không trừ thêm");
        }

        [Fact]
        public async Task P3_order_change_keep_plan_reverts_only_unpicked_routes_and_closes_the_label()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            Guid lDo = await f.QueryAsync(db => db.DeliveryStop.AsNoTracking().Where(x => x.Id == s.LoadingStop).Select(x => x.DeliveryOrderId!.Value).SingleAsync());
            await f.SeedAsync(async db =>
            {
                // Đơn đã tự cập nhật theo đơn mới (mặc định D-213 p3): chuyến chưa nhận 40 → 45; chuyến đã nhận (A 30 → 35) chỉ có nhãn.
                var d = await db.DeliveryOrder.SingleAsync(x => x.Id == lDo);
                d.MealQuantity = 45;
                (await db.DeliveryStop.SingleAsync(x => x.Id == s.LoadingStop)).PlannedMealQty = 45;
                db.DeliveryEvent.AddRange(
                    new DeliveryEvent { Id = Guid.NewGuid(), DeliveryRouteId = s.LoadingRoute, DeliveryOrderId = lDo, EventType = DeliveryCode.EventOrderChanged, EventAt = Today.AddHours(9.5),
                        CreatedDate = Today.AddHours(9.5), Quantity = 40, Description = "Đơn đổi 40 → 45" },
                    new DeliveryEvent { Id = Guid.NewGuid(), DeliveryRouteId = s.Route, DeliveryOrderId = s.DoA, EventType = DeliveryCode.EventOrderChanged, EventAt = Today.AddHours(9.5),
                        CreatedDate = Today.AddHours(9.5), Quantity = 30, Description = "Đơn đổi 30 → 35 – xe đã nhận suất, cần xử lý riêng" });
            });
            (await f.QueryAsync(db => DeliveryRules.OrderChangeLabelsAsync(db, [lDo, s.DoA]))).Should().HaveCount(2, "bếp và tài xế thấy nhãn ngay");
            using var admin = f.CreateAuthorizedClient();
            (await admin.PostJsonAsync("/api/DeliveryStop/ResolveOrderChange", new { listDeliveryOrderId = new[] { lDo, s.DoA }, mode = "KEEP" })).Ok();
            (await f.QueryAsync(db => db.DeliveryOrder.AsNoTracking().SingleAsync(x => x.Id == lDo))).MealQuantity.Should().Be(40m, "chuyến chưa nhận suất → về số kế hoạch");
            (await f.QueryAsync(db => db.DeliveryStop.AsNoTracking().SingleAsync(x => x.Id == s.LoadingStop))).PlannedMealQty.Should().Be(40m);
            (await f.QueryAsync(db => db.DeliveryOrder.AsNoTracking().SingleAsync(x => x.Id == s.DoA))).MealQuantity.Should().Be(30m, "xe đã nhận suất → không tự sửa");
            (await f.QueryAsync(db => DeliveryRules.OrderChangeLabelsAsync(db, [lDo, s.DoA]))).Should().BeEmpty("đã xử lý → hết nhãn");
            (await admin.PostJsonAsync("/api/DeliveryStop/ResolveOrderChange", new { listDeliveryOrderId = new[] { lDo }, mode = "ACK" })).Fail(ConstantHelper.Message.OrderChangeNone);
        }

        [Fact]
        public async Task P3_gps_of_past_deliveries_suggests_coordinates_and_only_applies_after_confirmation()
        {
            using var f = new InMemoryApiFactory();
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.DriverUser);
            (await DeliverEx(c, s.StopA, 30)).Ok();
            using var admin = f.CreateAuthorizedClient();
            var sug = (await admin.GetResultAsync($"/api/CustomerDeliveryLocation/GetGpsSuggest?id={s.LocA}")).Ok();
            sug.GetProperty("latitude").GetDecimal().Should().Be(10.7760001m);
            (await f.QueryAsync(db => db.CustomerDeliveryLocation.AsNoTracking().SingleAsync(x => x.Id == s.LocA))).Latitude.Should().BeNull("gợi ý chưa tự ghi");
            (await admin.PostJsonAsync("/api/CustomerDeliveryLocation/ApplyGpsSuggestions", new[] { s.LocA })).Ok();
            var loc = await f.QueryAsync(db => db.CustomerDeliveryLocation.AsNoTracking().SingleAsync(x => x.Id == s.LocA));
            (loc.Latitude, loc.Longitude).Should().Be((10.7760001m, 106.7000002m));
        }
    }
}

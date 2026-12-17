using AppDelicare.Data.Connection;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Delivery
{
    /// <summary>
    /// GH-2.5 (D-199 j – T10): "Lập chuyến giống lần trước" trên SQL Server dev (bỏ qua nếu không có DB), trong 1 transaction rồi ROLLBACK. Dữ liệu [DEMO], ngày 28/12/2099.
    /// Lần trước (21/12 cùng thứ, 25/12 gần nhất) ca sáng: chuyến A xe 1 + tài xế, xuất bến 03:30, điểm L2 → L1; chuyến B xe 2: L3 → L5; chuyến C xe 3 (nay Ngừng): L6.
    /// Ngày giao có đơn ở L1, L2, L3, L4 (mới), L6 → chép A (thứ tự L2, L1, giờ 03:30, tài xế) + B (L3); L5 bỏ; L4 + L6 Chưa gán chuyến; xe 3 báo; lần 2 → không còn gì để chép.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public class RouteCopyGh25Tests(ApiFactory factory)
    {
        [SkippableFact]
        public async Task Copy_previous_routes_same_shift_on_sql_server()
        {
            Skip.If(factory.SkipReason != null, factory.SkipReason);
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            var actor = scope.ServiceProvider.GetRequiredService<ICurrentActor>();
            Guid admin = await db.User.Where(u => u.UserName == "admin").Select(u => u.Id).SingleAsync();
            int routeBefore = await db.DeliveryRoute.CountAsync();
            string tag = "[DEMO]-GH25-" + Guid.NewGuid().ToString("N")[..6];
            string vc = "G5" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
            DateTime day = new(2099, 12, 28), weekAgo = day.AddDays(-7), latest = day.AddDays(-3);

            using (actor.BeginScope(ActorInfo.ForUser(admin)))
            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                Guid shift = Guid.NewGuid(), other = Guid.NewGuid(), customer = Guid.NewGuid(), driver = Guid.NewGuid();
                Guid v1 = Guid.NewGuid(), v2 = Guid.NewGuid(), v3 = Guid.NewGuid();
                var L = Enumerable.Range(1, 6).Select(_ => Guid.NewGuid()).ToArray(); // L[0] = L1 …
                db.Shift.Add(new Shift { Id = shift, Code = vc + "S", Name = "[DEMO] Ca sáng GH25", StartTime = new TimeSpan(6, 0, 0), EndTime = new TimeSpan(9, 0, 0), Status = "Active" });
                db.Shift.Add(new Shift { Id = other, Code = vc + "T", Name = "[DEMO] Ca tối GH25", StartTime = new TimeSpan(17, 0, 0), EndTime = new TimeSpan(19, 0, 0), Status = "Active" });
                db.Vehicle.Add(new Vehicle { Id = v1, Code = vc + "1", LicensePlate = "[DEMO] 1", Capacity = 500, Status = "Active", Note = "[DEMO]" });
                db.Vehicle.Add(new Vehicle { Id = v2, Code = vc + "2", LicensePlate = "[DEMO] 2", Capacity = 500, Status = "Active", Note = "[DEMO]" });
                db.Vehicle.Add(new Vehicle { Id = v3, Code = vc + "3", LicensePlate = "[DEMO] 3", Capacity = 500, Status = "INACTIVE", Note = "[DEMO]" });
                db.Employee.Add(new Employee { Id = driver, Code = vc, EmployeeCode = vc, FullName = "[DEMO] Tài xế GH25", Status = "Active" });
                db.Customer.Add(new Customer { Id = customer, Code = tag, Name = "[DEMO] Khách GH25", CIF = tag, CustomerType = "FACTORY", DisplayName = "[DEMO] Khách GH25", Status = "Active" });
                for (int i = 0; i < L.Length; i++)
                {
                    db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = L[i], CustomerId = customer, Code = tag + "-L" + (i + 1), Name = "[DEMO] Điểm L" + (i + 1),
                        DeliveryWindowFrom = new TimeSpan(6, 0, 0), DeliveryWindowTo = new TimeSpan(7, 0, 0) });
                }
                int n = 0;
                Guid Route(DateTime date, Guid vehicle, Guid? drv, params Guid[] stops)
                {
                    Guid id = Guid.NewGuid();
                    string no = $"CX-{date:yyMMdd}-{vc}-{++n:00}";
                    db.DeliveryRoute.Add(new DeliveryRoute { Id = id, RouteNo = no, Code = no, DeliveryDate = date, VehicleId = vehicle, DriverId = drv, Status = "Completed",
                        PlannedStart = date.AddHours(3.5), PlannedEnd = date.AddHours(6), Name = "[DEMO]", Description = "[DEMO]" });
                    for (int s = 0; s < stops.Length; s++)
                    {
                        Guid doId = Guid.NewGuid();
                        string dn = $"PH-{date:yyMMdd}-{n}{s}{vc}";
                        db.DeliveryOrder.Add(new DeliveryOrder { Id = doId, DeliveryNumber = dn, DeliveryNo = dn, OrderId = Guid.NewGuid(), CustomerId = customer, DeliveryLocationId = stops[s],
                            CustomerDeliveryLocationId = stops[s], DeliveryDate = date, DeliveryRouteId = id, PlannedDeliveryTime = date.AddHours(6), Status = "Delivered", MealQuantity = 10, ShiftId = shift, Note = "[DEMO]" });
                        db.DeliveryStop.Add(new DeliveryStop { Id = Guid.NewGuid(), DeliveryRouteId = id, DeliveryOrderId = doId, CustomerId = customer, DeliveryLocationId = stops[s], SequenceNo = s + 1, PlannedMealQty = 10, StopStatus = "Delivered" });
                    }
                    return id;
                }
                Route(weekAgo, v1, driver, L[1], L[0]);   // A: L2 → L1
                Route(weekAgo, v2, null, L[2], L[4]);     // B: L3 → L5
                Route(weekAgo, v3, null, L[5]);           // C: L6 (xe 3 nay Ngừng)
                Route(latest, v1, driver, L[0]);          // D (gần nhất): L1
                var qty = new Dictionary<int, decimal> { [0] = 10, [1] = 20, [2] = 30, [3] = 40, [5] = 15 };
                foreach (var (i, q) in qty)
                {
                    Guid o = Guid.NewGuid();
                    db.Order.Add(new Order { Id = o, OrderNumber = tag + i, OrderNo = tag + i, CustomerId = customer, DeliveryLocationId = L[i], OrderDate = day.AddDays(-2), MealDate = day, DeliveryDate = day,
                        Status = "InProduction", TotalQuantity = q, TotalAmount = q * 30_000, Note = "[DEMO]" });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = o, MealType = "SANG", ShiftId = shift, Quantity = q, UnitPrice = 30_000, Amount = q * 30_000, LineAmount = q * 30_000 });
                }
                await db.SaveChangesAsync("Insert");
                db.ChangeTracker.Clear();
                var routes = scope.ServiceProvider.GetRequiredService<IDeliveryRouteService>();

                // Bảng điều phối: ca chưa có đơn giao nào vẫn hiện, kèm số đơn chờ xếp (khách tắt tự lập chuyến sau chốt).
                var board = (await routes.GetDispatchBoard(day)).Data!;
                board.ListShift.Should().Contain(s => s.Id == shift && s.WaitingCount == 5 && s.RouteCount == 0);
                // Xem trước: nguồn mặc định = cùng thứ tuần trước; có thêm lần gần nhất.
                var pre = await routes.GetCopyPreview(new DeliveryRouteCopyRequest { DeliveryDate = day, ShiftId = shift });
                pre.ResponseCode.Should().Be(200, pre.ResponseMessage);
                var m = pre.Data!;
                m.SourceDate.Should().Be(weekAgo);
                m.ListSource.Select(s => s.Date).Should().Equal(weekAgo, latest);
                m.ListSource[0].Label.Should().Contain("cùng thứ tuần trước");
                m.ListRoute.Should().HaveCount(2);
                m.ListRoute[0].VehicleCode.Should().Be(vc + "1");
                m.ListRoute[0].ListStop.Should().Equal("[DEMO] Khách GH25 – [DEMO] Điểm L2", "[DEMO] Khách GH25 – [DEMO] Điểm L1");
                m.ListRoute[0].PlannedStart.Should().Be(day.AddHours(3.5));
                m.ListRoute[0].DriverName.Should().Be("[DEMO] Tài xế GH25");
                m.ListRoute[1].ListStop.Should().Equal("[DEMO] Khách GH25 – [DEMO] Điểm L3");
                m.ListUnassigned.Select(u => u.Name).Should().BeEquivalentTo("[DEMO] Khách GH25 – [DEMO] Điểm L4", "[DEMO] Khách GH25 – [DEMO] Điểm L6");
                m.SkippedStopCount.Should().Be(1, "L5 không có đơn ngày giao");
                m.RoutedStopCount.Should().Be(0);
                m.ListWarning.Should().Contain(w => w.Contains(vc + "3"));
                db.ChangeTracker.Clear();
                (await db.DeliveryRoute.CountAsync(r => r.DeliveryDate == day && r.VehicleId == v1)).Should().Be(0, "xem trước không ghi");

                // Chọn nguồn khác: lần gần nhất chỉ có L1.
                var pre2 = await routes.GetCopyPreview(new DeliveryRouteCopyRequest { DeliveryDate = day, ShiftId = shift, SourceDate = latest });
                pre2.Data!.ListRoute.Should().ContainSingle().Which.ListStop.Should().Equal("[DEMO] Khách GH25 – [DEMO] Điểm L1");
                // Ngày không có chuyến của ca / ca chưa từng giao → 400.
                (await routes.GetCopyPreview(new DeliveryRouteCopyRequest { DeliveryDate = day, ShiftId = shift, SourceDate = day.AddDays(-1) })).ResponseCode.Should().Be(400);
                (await routes.GetCopyPreview(new DeliveryRouteCopyRequest { DeliveryDate = day, ShiftId = other })).ResponseCode.Should().Be(400);

                // Lập thật.
                var made = await routes.CreateFromPrevious(new DeliveryRouteCopyRequest { DeliveryDate = day, ShiftId = shift });
                made.ResponseCode.Should().Be(200, made.ResponseMessage);
                made.Data!.ListCreatedRouteNo.Should().HaveCount(2);
                db.ChangeTracker.Clear();
                var r1 = await db.DeliveryRoute.AsNoTracking().SingleAsync(r => r.DeliveryDate == day && r.VehicleId == v1 && !r.IsDeleted);
                r1.DriverId.Should().Be(driver);
                r1.PlannedStart.Should().Be(day.AddHours(3.5), "giờ xuất bến chép nguyên");
                r1.PlannedEnd.Should().Be(day.AddHours(6));
                r1.Status.Should().Be("Planned");
                var stops1 = await db.DeliveryStop.AsNoTracking().Where(s => s.DeliveryRouteId == r1.Id && !s.IsDeleted).OrderBy(s => s.SequenceNo).ToListAsync();
                stops1.Select(s => s.DeliveryLocationId).Should().Equal(L[1], L[0]);
                stops1.Select(s => s.PlannedMealQty).Should().Equal(20m, 10m);
                (await db.DeliveryOrder.AsNoTracking().Where(d => d.DeliveryRouteId == r1.Id).Select(d => d.ShiftId).Distinct().ToListAsync()).Should().Equal(shift);
                var r2 = await db.DeliveryRoute.AsNoTracking().SingleAsync(r => r.DeliveryDate == day && r.VehicleId == v2 && !r.IsDeleted);
                r2.DriverId.Should().BeNull();
                (await db.DeliveryRoute.CountAsync(r => r.DeliveryDate == day && r.VehicleId == v3)).Should().Be(0, "xe Ngừng không lập");

                // Xem lại sau khi lập: L1, L2, L3 đã có chuyến (không tính là "không có đơn"), L5 vẫn bỏ.
                var after = (await routes.GetCopyPreview(new DeliveryRouteCopyRequest { DeliveryDate = day, ShiftId = shift })).Data!;
                after.ListRoute.Should().BeEmpty();
                after.RoutedStopCount.Should().Be(3);
                after.SkippedStopCount.Should().Be(1);
                // Lần 2: điểm còn lại (L4 mới, L6 xe Ngừng) không có chuyến để chép → 400, không lập thêm.
                var again = await routes.CreateFromPrevious(new DeliveryRouteCopyRequest { DeliveryDate = day, ShiftId = shift });
                again.ResponseCode.Should().Be(400);
                db.ChangeTracker.Clear();
                (await db.DeliveryRoute.CountAsync(r => r.DeliveryDate == day && (r.VehicleId == v1 || r.VehicleId == v2) && !r.IsDeleted)).Should().Be(2);

                // Thay chuyến Kế hoạch của ca (vd chuyến tự lập sau chốt): chuyến xe 2 đã xếp hàng → không thay; chuyến xe 1 thay được.
                db.DeliveryLoading.Add(new DeliveryLoading { Id = Guid.NewGuid(), DeliveryRouteId = r2.Id, DeliveryOrderId = (await db.DeliveryOrder.AsNoTracking().FirstAsync(d => d.DeliveryRouteId == r2.Id)).Id,
                    LoadedQty = 30, Status = "Loaded", LoadingDate = day, LoadingTime = day.AddHours(3) });
                await db.SaveChangesAsync("Insert");
                db.ChangeTracker.Clear();
                var rp = await routes.GetCopyPreview(new DeliveryRouteCopyRequest { DeliveryDate = day, ShiftId = shift, ReplacePlanned = true });
                rp.ResponseCode.Should().Be(200, rp.ResponseMessage);
                rp.Data!.ListReplaceableRouteNo.Should().Equal(r1.RouteNo);
                rp.Data.Replaced.Should().BeTrue();
                rp.Data.ListRoute.Should().ContainSingle().Which.VehicleCode.Should().Be(vc + "1");
                db.ChangeTracker.Clear();
                (await db.DeliveryRoute.AsNoTracking().SingleAsync(r => r.Id == r1.Id)).IsDeleted.Should().BeFalse("xem trước không ghi");
                var rc = await routes.CreateFromPrevious(new DeliveryRouteCopyRequest { DeliveryDate = day, ShiftId = shift, ReplacePlanned = true });
                rc.ResponseCode.Should().Be(200, rc.ResponseMessage);
                db.ChangeTracker.Clear();
                (await db.DeliveryRoute.AsNoTracking().SingleAsync(r => r.Id == r1.Id)).IsDeleted.Should().BeTrue("chuyến cũ đã thay");
                (await db.DeliveryRoute.AsNoTracking().SingleAsync(r => r.Id == r2.Id)).IsDeleted.Should().BeFalse("chuyến đã xếp hàng giữ nguyên");
                var r1b = await db.DeliveryRoute.AsNoTracking().SingleAsync(r => r.DeliveryDate == day && r.VehicleId == v1 && !r.IsDeleted);
                r1b.Id.Should().NotBe(r1.Id);
                (await db.DeliveryStop.AsNoTracking().Where(s => s.DeliveryRouteId == r1b.Id && !s.IsDeleted).OrderBy(s => s.SequenceNo).Select(s => s.DeliveryLocationId).ToListAsync())
                    .Should().Equal(L[1], L[0]);
                await tx.RollbackAsync();
            }

            db.ChangeTracker.Clear();
            (await db.DeliveryRoute.CountAsync()).Should().Be(routeBefore, "rollback không để lại dữ liệu");
        }
    }
}

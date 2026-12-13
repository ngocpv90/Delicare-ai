using AppDelicare.Data.Connection;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Delivery
{
    /// <summary>
    /// GH-1 (D-194 gói 3) – giao hàng theo ca, trên SQL Server dev (bỏ qua nếu không có DB), trong 1 transaction ngoài rồi ROLLBACK. Dữ liệu [DEMO], ngày 27/12/2099.
    /// Đơn 2 ca (sáng 30 suất, trưa 50 suất), 1 xe: ① suất theo ca · ② lập chuyến tay không chọn ca bị chặn khi hàng nhiều ca · Lập tự động tách 2 chuyến (1 xe dùng lại, không cảnh báo xe bận)
    /// · ④ giờ giao theo ca · ③ chuyển điểm khác ca bị chặn · bảng điều phối có ca · ⑨ chuyển đổi đơn giao cũ (chạy thử không ghi; chạy thật tách theo ca).
    /// </summary>
    [Collection(ApiCollection.Name)]
    public class DeliveryShiftGh1Tests(ApiFactory factory)
    {
        private static readonly BusinessRulesOptions Rules = new();

        [Fact]
        public void Shift_arrival_and_deadline_follow_shift_window()
        {
            DateTime day = new(2099, 12, 27);
            var morning = new Shift { StartTime = new TimeSpan(6, 0, 0), EndTime = new TimeSpan(9, 0, 0) };
            var lunch = new Shift { StartTime = new TimeSpan(10, 30, 0), EndTime = new TimeSpan(13, 30, 0) };
            // Khung nhận 11:00 nằm trong ca trưa → giữ; không nằm trong ca sáng → giờ bắt đầu ca − 30′.
            DeliveryRules.ShiftArrival(day, lunch, new TimeSpan(11, 0, 0), Rules).Should().Be(day.AddHours(11));
            DeliveryRules.ShiftArrival(day, morning, new TimeSpan(11, 0, 0), Rules).Should().Be(day.AddHours(5.5));
            DeliveryRules.ShiftArrival(day, null, new TimeSpan(11, 0, 0), Rules).Should().Be(day.AddHours(11), "không ca → cách cũ");
            // ⑧ hạn tính trễ: khung đến 12:00 trong ca trưa → 12:00; ca sáng → giờ bắt đầu ca 06:00.
            DeliveryRules.ShiftDeadline(day, lunch, new TimeSpan(12, 0, 0), Rules).Should().Be(day.AddHours(12));
            DeliveryRules.ShiftDeadline(day, morning, new TimeSpan(12, 0, 0), Rules).Should().Be(day.AddHours(6));
            DeliveryRules.ShiftDeadline(day, null, new TimeSpan(12, 0, 0), Rules).Should().Be(day.AddHours(12));
        }

        [SkippableFact]
        public async Task Plan_by_shift_blocks_cross_shift_and_converts_legacy_on_sql_server()
        {
            Skip.If(factory.SkipReason != null, factory.SkipReason);
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            var actor = scope.ServiceProvider.GetRequiredService<ICurrentActor>();
            Guid admin = await db.User.Where(u => u.UserName == "admin").Select(u => u.Id).SingleAsync();
            int routeBefore = await db.DeliveryRoute.CountAsync();
            string tag = "[DEMO]-GH1-" + Guid.NewGuid().ToString("N")[..6];
            string vehicleCode = "GH" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
            DateTime day = new(2099, 12, 27);

            using (actor.BeginScope(ActorInfo.ForUser(admin)))
            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                Guid morning = Guid.NewGuid(), lunch = Guid.NewGuid(), vehicle = Guid.NewGuid(), customer = Guid.NewGuid(), location = Guid.NewGuid(), order = Guid.NewGuid(), order2 = Guid.NewGuid(), vehicle2 = Guid.NewGuid();
                db.Shift.Add(new Shift { Id = morning, Code = vehicleCode + "S", Name = "[DEMO] Ca sáng GH1", StartTime = new TimeSpan(6, 0, 0), EndTime = new TimeSpan(9, 0, 0), Status = "Active" });
                db.Shift.Add(new Shift { Id = lunch, Code = vehicleCode + "T", Name = "[DEMO] Ca trưa GH1", StartTime = new TimeSpan(10, 30, 0), EndTime = new TimeSpan(13, 30, 0), Status = "Active" });
                db.Vehicle.Add(new Vehicle { Id = vehicle, Code = vehicleCode, LicensePlate = "[DEMO]", Capacity = 500, Status = "Active", Note = "[DEMO]" });
                db.Vehicle.Add(new Vehicle { Id = vehicle2, Code = vehicleCode + "B", LicensePlate = "[DEMO] B", Capacity = 500, Status = "Active", Note = "[DEMO]" });
                db.Customer.Add(new Customer { Id = customer, Code = tag, Name = "[DEMO] Khách GH1", CIF = tag, CustomerType = "FACTORY", DisplayName = "[DEMO] Khách GH1", Status = "Active" });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = location, CustomerId = customer, Code = tag, Name = "[DEMO] Căng tin GH1",
                    DeliveryWindowFrom = new TimeSpan(11, 0, 0), DeliveryWindowTo = new TimeSpan(12, 0, 0) });
                void AddOrder(Guid id, string no)
                {
                    db.Order.Add(new Order { Id = id, OrderNumber = no, OrderNo = no, CustomerId = customer, DeliveryLocationId = location, OrderDate = day.AddDays(-2), MealDate = day, DeliveryDate = day,
                        Status = "InProduction", TotalQuantity = 80, TotalAmount = 2_400_000, Note = "[DEMO]" });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = id, MealType = "SANG", ShiftId = morning, Quantity = 30, UnitPrice = 30_000, Amount = 900_000, LineAmount = 900_000 });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = id, MealType = "TRUA", ShiftId = lunch, Quantity = 50, UnitPrice = 30_000, Amount = 1_500_000, LineAmount = 1_500_000 });
                }
                AddOrder(order, tag);
                await db.SaveChangesAsync("Insert");
                var routes = scope.ServiceProvider.GetRequiredService<IDeliveryRouteService>();

                // ① suất theo (đơn × ca)
                var ready = await routes.GetReadyOrders(new DeliveryDateRequest { DeliveryDate = day });
                ready.ListData.Where(r => r.OrderId == order).Select(r => (r.ShiftId, r.MealQuantity)).Should().BeEquivalentTo(new[] { ((Guid?)morning, 30m), ((Guid?)lunch, 50m) });

                // ② lập tay không chọn ca, hàng 2 ca → chặn
                var multi = await routes.Create(new DeliveryRouteCreateRequest { DeliveryDate = day, VehicleId = vehicle, ListOrderId = [order], Description = "[DEMO]" });
                multi.ResponseCode.Should().Be(400);
                multi.ResponseMessage.Should().Contain("một ca");

                // Lập tự động (không chọn ca) → mỗi ca 1 chuyến, 1 xe dùng lại, không cảnh báo xe bận
                var plan = await routes.Plan(new DeliveryRoutePlanRequest { DeliveryDate = day, ListVehicle = [new DeliveryPlanVehicleRequest { VehicleId = vehicle }] });
                plan.ResponseCode.Should().Be(200, plan.ResponseMessage);
                plan.Data!.ListRoute.Should().HaveCount(2);
                plan.Data.ListWarning.Should().NotContain(w => w.Contains("đã có chuyến khác"));
                db.ChangeTracker.Clear();
                var dos = await db.DeliveryOrder.AsNoTracking().Where(d => d.OrderId == order && !d.IsDeleted).ToListAsync();
                dos.Select(d => (d.ShiftId, d.MealQuantity)).Should().BeEquivalentTo(new[] { ((Guid?)morning, (decimal?)30m), ((Guid?)lunch, (decimal?)50m) });
                // ④ giờ giao: ca sáng 05:30 (khung 11:00 ngoài ca), ca trưa 11:00
                dos.Single(d => d.ShiftId == morning).PlannedDeliveryTime.Should().Be(day.AddHours(5.5));
                dos.Single(d => d.ShiftId == lunch).PlannedDeliveryTime.Should().Be(day.AddHours(11));
                Guid lunchRoute = dos.Single(d => d.ShiftId == lunch).DeliveryRouteId!.Value;

                // ③ chuyển điểm ca sáng sang chuyến ca trưa → chặn
                var move = await routes.MovePoint(new DispatchMovePointRequest { DeliveryOrderId = dos.Single(d => d.ShiftId == morning).Id, DeliveryRouteId = lunchRoute });
                move.ResponseCode.Should().Be(400);
                move.ResponseMessage.Should().Contain("cùng ca");

                // ⑥ đổi xe: xe 2 nhận chuyến ca trưa rồi chuyến ca sáng – khác ca → không cảnh báo xe bận
                Guid morningRoute = dos.Single(d => d.ShiftId == morning).DeliveryRouteId!.Value;
                var ra1 = await routes.Reassign(new DeliveryRouteReassignRequest { Id = lunchRoute, VehicleId = vehicle2 });
                ra1.ResponseCode.Should().Be(200, ra1.ResponseMessage);
                var ra2 = await routes.Reassign(new DeliveryRouteReassignRequest { Id = morningRoute, VehicleId = vehicle2 });
                ra2.ResponseCode.Should().Be(200, ra2.ResponseMessage);
                ra2.Data!.ListWarning.Should().NotContain(w => w.Contains("đã có chuyến khác"));
                db.ChangeTracker.Clear();

                // Bảng điều phối: chuyến + điểm có ca, danh sách ca theo giờ
                var board = await routes.GetDispatchBoard(day);
                board.Data!.ListShift.Select(s => s.Id).Should().ContainInOrder(morning, lunch);
                board.Data.ListRoute.Where(r => r.ListPoint.Any(p => p.OrderId == order)).Select(r => r.ShiftId).Should().BeEquivalentTo(new Guid?[] { morning, lunch });

                // ⑨ đơn giao cũ không ca (order2: 80 suất trên 1 chuyến Kế hoạch) → chạy thử không ghi; chạy thật tách 30 sáng + 50 trưa, phần trưa chưa gán chuyến
                Guid legacyRoute = Guid.NewGuid(), legacyDo = Guid.NewGuid();
                AddOrder(order2, tag + "B");
                db.DeliveryRoute.Add(new DeliveryRoute { Id = legacyRoute, RouteNo = "CX-991227-" + vehicleCode + "-09", Code = "CX-991227-" + vehicleCode + "-09", DeliveryDate = day, VehicleId = vehicle,
                    Status = "Planned", Name = "Chuyến 27/12 – xe " + vehicleCode, Description = "[DEMO]" });
                db.DeliveryOrder.Add(new DeliveryOrder { Id = legacyDo, DeliveryNumber = "GH-991227-9901", DeliveryNo = "GH-991227-9901", OrderId = order2, CustomerId = customer, DeliveryDate = day,
                    DeliveryRouteId = legacyRoute, PlannedDeliveryTime = day.AddHours(11), Status = "Planned", MealQuantity = 80, Note = "[DEMO]" });
                db.DeliveryStop.Add(new DeliveryStop { Id = Guid.NewGuid(), DeliveryRouteId = legacyRoute, DeliveryOrderId = legacyDo, CustomerId = customer, SequenceNo = 1, PlannedMealQty = 80, StopStatus = "Planned" });
                await db.SaveChangesAsync("Insert");
                db.ChangeTracker.Clear();

                var dry = await routes.ConvertToShifts(new DeliveryShiftConvertRequest { DeliveryDate = day, DryRun = true });
                dry.ResponseCode.Should().Be(200, dry.ResponseMessage);
                dry.Data!.DeliveryOrderSplit.Should().Be(1);
                db.ChangeTracker.Clear();
                (await db.DeliveryOrder.AsNoTracking().SingleAsync(d => d.Id == legacyDo)).ShiftId.Should().BeNull("chạy thử không ghi");

                var real = await routes.ConvertToShifts(new DeliveryShiftConvertRequest { DeliveryDate = day, DryRun = false });
                real.ResponseCode.Should().Be(200, real.ResponseMessage);
                db.ChangeTracker.Clear();
                var after = await db.DeliveryOrder.AsNoTracking().Where(d => d.OrderId == order2 && !d.IsDeleted).ToListAsync();
                after.Single(d => d.Id == legacyDo).Should().Match<DeliveryOrder>(d => d.ShiftId == morning && d.MealQuantity == 30m && d.DeliveryRouteId == legacyRoute);
                after.Single(d => d.Id != legacyDo).Should().Match<DeliveryOrder>(d => d.ShiftId == lunch && d.MealQuantity == 50m && d.DeliveryRouteId == null);
                (await db.DeliveryStop.AsNoTracking().SingleAsync(s => s.DeliveryOrderId == legacyDo && !s.IsDeleted)).PlannedMealQty.Should().Be(30m);
                (await routes.ConvertToShifts(new DeliveryShiftConvertRequest { DeliveryDate = day, DryRun = false })).Data!
                    .Should().Match<DeliveryShiftConvertModel>(m => m.DeliveryOrderSet == 0 && m.DeliveryOrderSplit == 0 && m.PointDetached == 0, "chạy lần 2 = 0 việc");
                await tx.RollbackAsync();
            }

            db.ChangeTracker.Clear();
            (await db.DeliveryRoute.CountAsync()).Should().Be(routeBefore, "rollback không để lại dữ liệu");
        }
    }
}

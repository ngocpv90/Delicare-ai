using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Delivery
{
    /// <summary>
    /// DRV-TRACK-1: máy tài xế tự gửi vị trí khi chuyến Đang giao (DeliveryEvent/TrackPosition) – chỉ tài xế của chuyến, giãn cách tối thiểu,
    /// quãng đường cộng dồn theo các vị trí đã ghi; bảng theo dõi (GetVehiclePositions.listTravel) có số km từng chuyến.
    /// </summary>
    public class DrvTrack1Tests
    {
        private static readonly DateTime Day = new(2036, 2, 11);

        private static async Task<(Guid Mine, Guid Other, Guid Loading, Guid Driver)> SeedAsync(InMemoryApiFactory f)
        {
            Guid person = Guid.NewGuid(), emp = Guid.NewGuid(), other = Guid.NewGuid(), user = Guid.NewGuid(), group = Guid.NewGuid(), menu = Guid.NewGuid();
            Guid rMine = Guid.NewGuid(), rOther = Guid.NewGuid(), rLoading = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Person.Add(new Person { Id = person, FullName = "Tài xế DRV1" });
                db.Employee.AddRange(new Employee { Id = emp, Code = "NV-DRV1", EmployeeCode = "NV-DRV1", FullName = "Tài xế DRV1", PersonId = person, Status = "Active" },
                    new Employee { Id = other, Code = "NV-DRV1B", EmployeeCode = "NV-DRV1B", FullName = "Tài xế khác", Status = "Active" });
                db.DeliveryRoute.AddRange(
                    new DeliveryRoute { Id = rMine, RouteNo = "CX-DRV1-1", Code = "CX-DRV1-1", DeliveryDate = Day, DriverId = emp, Status = DeliveryRouteStatus.InTransit },
                    new DeliveryRoute { Id = rOther, RouteNo = "CX-DRV1-2", Code = "CX-DRV1-2", DeliveryDate = Day, DriverId = other, Status = DeliveryRouteStatus.InTransit },
                    new DeliveryRoute { Id = rLoading, RouteNo = "CX-DRV1-3", Code = "CX-DRV1-3", DeliveryDate = Day, DriverId = emp, Status = DeliveryRouteStatus.Loading });
                db.User.Add(new User { Id = user, UserName = "drv1.driver", IsActive = true, AccountType = "INTERNAL", PrimaryGroupId = group, PersonId = person });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "drv1", Code = "DRV1" });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == "#/log-my-trip");
                if (m == null)
                {
                    m = new ObjectMenu { Id = menu, Name = "Chuyến của tôi", MetaLink = "#/log-my-trip", LevelShow = 2, OrderShow = 1, IsActive = true };
                    db.ObjectMenu.Add(m);
                    await db.SaveChangesAsync();
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = m.Id, AllowAccess = true, AllowAdd = true, AllowEdit = true });
            });
            return (rMine, rOther, rLoading, user);
        }

        [Fact]
        public async Task Driver_auto_position_is_throttled_scoped_and_adds_up_distance()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Day.AddHours(9);
            var s = await SeedAsync(f);
            using var c = f.CreateAuthorizedClient(s.Driver);

            // Lần đầu: ghi; chưa có quãng đường.
            var first = (await c.PostFormAsync("/api/DeliveryEvent/TrackPosition", ("RouteId", s.Mine), ("Latitude", 10.80m), ("Longitude", 106.70m))).Ok();
            first.GetProperty("recorded").GetBoolean().Should().BeTrue();
            first.GetProperty("distanceKm").GetDecimal().Should().Be(0m);

            // Gửi lại sau 20 giây (< Delivery:TrackMinSeconds = 60) → không ghi thêm dòng sổ.
            f.Clock.FixedNow = Day.AddHours(9).AddSeconds(20);
            var soon = (await c.PostFormAsync("/api/DeliveryEvent/TrackPosition", ("RouteId", s.Mine), ("Latitude", 10.81m), ("Longitude", 106.70m))).Ok();
            soon.GetProperty("recorded").GetBoolean().Should().BeFalse();
            soon.GetProperty("positionCount").GetInt32().Should().Be(1);

            // 5 phút sau, cách ~1,1 km về phía bắc (0,01 độ vĩ) → ghi, quãng đường ≈ 1,1 km.
            f.Clock.FixedNow = Day.AddHours(9).AddMinutes(5);
            var moved = (await c.PostFormAsync("/api/DeliveryEvent/TrackPosition", ("RouteId", s.Mine), ("Latitude", 10.81m), ("Longitude", 106.70m))).Ok();
            moved.GetProperty("recorded").GetBoolean().Should().BeTrue();
            moved.GetProperty("distanceKm").GetDecimal().Should().BeInRange(1.0m, 1.2m);

            // Đứng yên (lệch vài mét) → ghi vị trí nhưng không cộng quãng đường.
            f.Clock.FixedNow = Day.AddHours(9).AddMinutes(7);
            var still = (await c.PostFormAsync("/api/DeliveryEvent/TrackPosition", ("RouteId", s.Mine), ("Latitude", 10.81001m), ("Longitude", 106.70m))).Ok();
            still.GetProperty("distanceKm").GetDecimal().Should().Be(moved.GetProperty("distanceKm").GetDecimal());

            // Điểm "nhảy" vô lý (100 km trong 2 phút) không được cộng.
            f.Clock.FixedNow = Day.AddHours(9).AddMinutes(9);
            var jump = (await c.PostFormAsync("/api/DeliveryEvent/TrackPosition", ("RouteId", s.Mine), ("Latitude", 11.71m), ("Longitude", 106.70m))).Ok();
            jump.GetProperty("distanceKm").GetDecimal().Should().Be(moved.GetProperty("distanceKm").GetDecimal());

            // Sổ chỉ thêm, nguồn = AUTO, người ghi = tài xế.
            var rows = await f.QueryAsync(db => db.DeliveryEvent.AsNoTracking().Where(e => e.DeliveryRouteId == s.Mine).ToListAsync());
            rows.Should().HaveCount(4).And.OnlyContain(e => e.EventType == DeliveryCode.EventPosition && e.SourceChannel == DeliveryCode.SourceAuto && e.RecordedBy == s.Driver);

            // Chuyến của tài xế khác / chuyến chưa xuất bến / tọa độ sai → từ chối.
            (await c.PostFormAsync("/api/DeliveryEvent/TrackPosition", ("RouteId", s.Other), ("Latitude", 10.8m), ("Longitude", 106.7m))).Fail("CX-DRV1-2");
            (await c.PostFormAsync("/api/DeliveryEvent/TrackPosition", ("RouteId", s.Loading), ("Latitude", 10.8m), ("Longitude", 106.7m))).Fail("đang giao");
            (await c.PostFormAsync("/api/DeliveryEvent/TrackPosition", ("RouteId", s.Mine), ("Latitude", 95m), ("Longitude", 106.7m))).Fail("Tọa độ");

            // Điều phối (admin) xem bảng theo dõi: có số km từng chuyến.
            using var admin = f.CreateAuthorizedClient();
            var pos = (await admin.GetResultAsync($"/api/DeliveryEvent/GetVehiclePositions?DeliveryDate=2036-02-11&RouteId={s.Mine}")).Ok();
            var travel = pos.GetProperty("listTravel").EnumerateArray().Single();
            travel.GetProperty("distanceKm").GetDecimal().Should().BeInRange(1.0m, 1.2m);
            travel.GetProperty("positionCount").GetInt32().Should().Be(4);
            travel.GetProperty("routeNumber").GetString().Should().Be("CX-DRV1-1");
        }
    }
}

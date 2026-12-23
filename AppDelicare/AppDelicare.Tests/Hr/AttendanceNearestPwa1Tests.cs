using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Hr
{
    /// <summary>
    /// PWA-1: AttendanceEvent/GetNearest – điểm chấm công gần vị trí hiện tại nhất, khoảng cách, trong / ngoài bán kính (cùng luật với CheckIn);
    /// tài khoản thường gọi được (tự phục vụ), không trả tọa độ điểm, thiếu vị trí → 400, chưa đăng nhập → 401.
    /// </summary>
    public class AttendanceNearestPwa1Tests
    {
        [Fact]
        public async Task Nearest_point_distance_and_inside_flag_follow_station_radius()
        {
            await using var f = new InMemoryApiFactory();
            Guid user = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.User.Add(new User { Id = user, UserName = "pwa1-nv", IsActive = true });
                db.KitchenWorkstation.Add(new KitchenWorkstation { Id = Guid.NewGuid(), Code = "P1-BEP", Name = "Bếp chính", AreaName = "Khu A", Latitude = 21.0285m, Longitude = 105.8542m, RadiusMeters = 100, Status = "Active", WorkstationKind = "ATTENDANCE" });
                db.KitchenWorkstation.Add(new KitchenWorkstation { Id = Guid.NewGuid(), Code = "P1-KHO", Name = "Kho xa", Latitude = 21.1285m, Longitude = 105.8542m, RadiusMeters = 100, Status = "Active", WorkstationKind = "ATTENDANCE" });
                db.KitchenWorkstation.Add(new KitchenWorkstation { Id = Guid.NewGuid(), Code = "P1-NGUNG", Name = "Điểm ngừng", Latitude = 21.0286m, Longitude = 105.8542m, RadiusMeters = 100, Status = "Inactive", WorkstationKind = "ATTENDANCE" });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient(user);

            var near = (await c.GetResultAsync("/api/AttendanceEvent/GetNearest?latitude=21.0286&longitude=105.8542")).Ok();
            near.GetProperty("hasPoint").GetBoolean().Should().BeTrue();
            near.GetProperty("stationCode").GetString().Should().Be("P1-BEP", "điểm ngừng hoạt động không tính");
            near.GetProperty("stationName").GetString().Should().Be("Bếp chính");
            near.GetProperty("inside").GetBoolean().Should().BeTrue();
            near.GetProperty("distanceMeters").GetDecimal().Should().BeInRange(5, 20);
            near.GetProperty("radiusMeters").GetDecimal().Should().Be(100);
            near.TryGetProperty("latitude", out _).Should().BeFalse("không trả tọa độ");
            near.TryGetProperty("stationLatitude", out _).Should().BeFalse("không trả tọa độ điểm");

            var far = (await c.GetResultAsync("/api/AttendanceEvent/GetNearest?latitude=21.0325&longitude=105.8542")).Ok();
            far.GetProperty("stationCode").GetString().Should().Be("P1-BEP");
            far.GetProperty("inside").GetBoolean().Should().BeFalse();
            far.GetProperty("distanceMeters").GetDecimal().Should().BeGreaterThan(400);

            (await c.GetResultAsync("/api/AttendanceEvent/GetNearest")).Fail("vị trí");
            using var anon = f.CreateClient();
            ((int)(await anon.GetAsync("/api/AttendanceEvent/GetNearest?latitude=21.0286&longitude=105.8542")).StatusCode).Should().Be(401);
        }

        [Fact]
        public async Task No_declared_point_reports_has_point_false()
        {
            await using var f = new InMemoryApiFactory();
            using var c = f.CreateAuthorizedClient();
            var res = (await c.GetResultAsync("/api/AttendanceEvent/GetNearest?latitude=21.0286&longitude=105.8542")).Ok();
            res.GetProperty("hasPoint").GetBoolean().Should().BeFalse();
            res.GetProperty("inside").GetBoolean().Should().BeFalse();
        }
    }
}

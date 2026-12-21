using System.Net.Http.Headers;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Hr
{
    /// <summary>
    /// ATT-PHOTO-1: Hr:RequireCheckPhoto = true → tự chấm công bằng vị trí phải kèm ảnh chụp tại chỗ; ảnh lưu kho tệp (DocumentFile) gắn lần chấm,
    /// chính nhân viên / người có quyền Xem màn Chấm công xem được; người khác không. Hr:RejectOutsideRadius = true → ngoài bán kính bị chặn.
    /// </summary>
    public class AttendancePhotoTests
    {
        private static readonly DateTime Day = new(2037, 3, 10);
        // PNG 1×1 hợp lệ.
        private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

        private static MultipartFormDataContent Form(decimal lat, decimal lon, byte[]? photo, string fileName = "cham-cong.png")
        {
            var f = new MultipartFormDataContent
            {
                { new StringContent(lat.ToString(System.Globalization.CultureInfo.InvariantCulture)), "Latitude" },
                { new StringContent(lon.ToString(System.Globalization.CultureInfo.InvariantCulture)), "Longitude" },
                { new StringContent("GPS"), "SourceChannel" },
            };
            if (photo != null)
            {
                var c = new ByteArrayContent(photo);
                c.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                f.Add(c, "Photo", fileName);
            }
            return f;
        }

        private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

        [Fact]
        public async Task Self_check_in_requires_photo_stores_it_and_blocks_outside_radius()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Day.AddHours(9).AddMinutes(55);
            f.Settings["BusinessRules:Hr:RequireCheckPhoto"] = "true";
            f.Settings["BusinessRules:Hr:RejectOutsideRadius"] = "true";
            f.Settings["DocumentStorage:RootPath"] = Path.Combine(Path.GetTempPath(), "dc-att-photo-" + Guid.NewGuid().ToString("N"));
            Guid person = Guid.NewGuid(), emp = Guid.NewGuid(), user = Guid.NewGuid(), other = Guid.NewGuid(), shift = Guid.NewGuid(), asg = Guid.NewGuid(), station = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Person.Add(new Person { Id = person, FullName = "NV ảnh" });
                db.Employee.Add(new Employee { Id = emp, Code = "NV-PH1", EmployeeCode = "NV-PH1", FullName = "NV ảnh", PersonId = person, Status = "Active" });
                db.User.AddRange(new User { Id = user, UserName = "ph1.nv", IsActive = true, PersonId = person }, new User { Id = other, UserName = "ph1.khac", IsActive = true });
                db.Shift.Add(new Shift { Id = shift, Code = "CA-PH1", Name = "Ca trưa", StartTime = new TimeSpan(10, 0, 0), EndTime = new TimeSpan(14, 0, 0), Status = "Active" });
                db.ShiftAssignment.Add(new ShiftAssignment { Id = asg, EmployeeId = emp, ShiftId = shift, WorkDate = Day, PlannedStart = Day.AddHours(10), PlannedEnd = Day.AddHours(14), AssignmentStatus = ShiftAssignmentStatus.Confirmed });
                db.KitchenWorkstation.Add(new KitchenWorkstation { Id = station, Code = "BEP-PH1", Name = "Bếp trung tâm", Latitude = 10.80m, Longitude = 106.70m, RadiusMeters = 150, Status = "Active", WorkstationKind = "ATTENDANCE" });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient(user);

            // Thiếu ảnh → từ chối, không ghi gì.
            var noPhoto = await Json(await c.PostAsync("/api/AttendanceEvent/CheckIn", Form(10.80m, 106.70m, null)));
            noPhoto.GetProperty("responseCode").GetInt32().Should().Be(400);
            noPhoto.GetProperty("responseMessage").GetString().Should().Contain("ảnh chụp khuôn mặt");
            // Tệp không phải ảnh thật → từ chối.
            var fake = await Json(await c.PostAsync("/api/AttendanceEvent/CheckIn", Form(10.80m, 106.70m, "khong phai anh"u8.ToArray())));
            fake.GetProperty("responseCode").GetInt32().Should().Be(400);
            // Ngoài bán kính (≈ 1,1 km) → chặn dù có ảnh.
            var far = await Json(await c.PostAsync("/api/AttendanceEvent/CheckIn", Form(10.81m, 106.70m, Png)));
            far.GetProperty("responseCode").GetInt32().Should().Be(400);
            (await f.QueryAsync(db => db.AttendanceEvent.CountAsync())).Should().Be(0);
            (await f.QueryAsync(db => db.DocumentFile.CountAsync())).Should().Be(0);

            // Đúng chỗ + có ảnh → ghi lần chấm và 1 tệp ảnh gắn lần chấm đó.
            var ok = await Json(await c.PostAsync("/api/AttendanceEvent/CheckIn", Form(10.80m, 106.70m, Png)));
            ok.GetProperty("responseCode").GetInt32().Should().Be(200, ok.GetProperty("responseMessage").GetString());
            Guid eventId = ok.GetProperty("data").GetProperty("eventId").GetGuid();
            var file = await f.QueryAsync(db => db.DocumentFile.AsNoTracking().SingleAsync());
            file.FileNameHas.Should().StartWith($"AttendanceEvent/{eventId:N}/photo/");

            // Chính nhân viên xem được (theo mã lần chấm và theo ca); admin xem được; tài khoản khác không quyền thì không.
            var mine = await c.GetAsync($"/api/AttendanceEvent/GetPhoto?id={eventId}");
            mine.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
            (await mine.Content.ReadAsByteArrayAsync()).Should().Equal(Png);
            (await c.GetAsync($"/api/AttendanceEvent/GetPhoto?assignmentId={asg}")).Content.Headers.ContentType!.MediaType.Should().Be("image/png");
            using var admin = f.CreateAuthorizedClient();
            (await admin.GetAsync($"/api/AttendanceEvent/GetPhoto?id={eventId}")).Content.Headers.ContentType!.MediaType.Should().Be("image/png");
            using var stranger = f.CreateAuthorizedClient(other);
            var denied = await Json(await stranger.GetAsync($"/api/AttendanceEvent/GetPhoto?id={eventId}"));
            denied.GetProperty("responseCode").GetInt32().Should().NotBe(200);

            // Điểm gần nhất báo cho giao diện biết phải chụp ảnh.
            var near = await Json(await c.GetAsync("/api/AttendanceEvent/GetNearest?latitude=10.80&longitude=106.70"));
            near.GetProperty("data").GetProperty("requirePhoto").GetBoolean().Should().BeTrue();
        }
    }
}

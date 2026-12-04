using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Hr
{
    /// <summary>
    /// ATT-QR-1 (D-158): mã QR chấm công có chữ ký theo trạm + lần in. Mã giả / mã cũ sau "In lại mã mới" / mã trạm trần → từ chối;
    /// trong bán kính → hợp lệ; thiếu vị trí → ghi IsValid = false "Thiếu vị trí" (chờ xác nhận); ResolveQr trả trạm + việc dự kiến;
    /// web + bot cùng sổ – vào ca rồi không vào lại; In PDF A5 (trạm thiếu tọa độ → không in); quyền In / Sửa trạm.
    /// </summary>
    public class AttendanceQrAtt1Tests
    {
        private static readonly DateTime Day = new(2026, 12, 11);

        /// <summary>Mã đầy đủ "MÃ.CHỮKÝ" theo lần in hiện tại – như in trên tờ (dùng chung cho HrTests).</summary>
        public static async Task<string> TokenAsync(InMemoryApiFactory factory, string code)
        {
            var station = await factory.QueryAsync(db => db.KitchenWorkstation.AsNoTracking().SingleAsync(w => w.Code == code));
            using var scope = factory.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IAttendanceQrService>().TokenAsync(station);
        }

        private static async Task<(InMemoryApiFactory F, Guid Station, Guid Emp, Guid User)> WorldAsync(string key)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Day.AddHours(10).AddMinutes(25);
            Guid shift = Guid.NewGuid(), emp = Guid.NewGuid(), station = Guid.NewGuid(), user = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Shift.Add(new Shift { Id = shift, Code = key + "-TRUA", Name = "Trưa", StartTime = new TimeSpan(10, 30, 0), EndTime = new TimeSpan(13, 30, 0), Status = "Active" });
                db.Employee.Add(new Employee { Id = emp, Code = key + "-NV", FullName = "NV " + key, Status = "Active" });
                db.User.Add(new User { Id = user, UserName = (key + "-NV").ToLowerInvariant(), IsActive = true });
                db.KitchenWorkstation.Add(new KitchenWorkstation { Id = station, Code = key + "-CONG", Name = "Cổng " + key, Latitude = 21.0285m, Longitude = 105.8542m, RadiusMeters = 100, Status = "Active", WorkstationKind = "ATTENDANCE" });
                db.KitchenWorkstation.Add(new KitchenWorkstation { Id = Guid.NewGuid(), Code = key + "-NOGPS", Name = "Kho " + key, Status = "Active", WorkstationKind = "ATTENDANCE" });
                return Task.CompletedTask;
            });
            using var admin = f.CreateAuthorizedClient();
            (await admin.PutFormAsync("/api/ShiftAssignment/Assign", ("EmployeeId", emp), ("WorkDate", Day), ("ShiftId", shift))).Ok();
            return (f, station, emp, user);
        }

        [Fact]
        public void Signature_is_deterministic_per_code_and_version_and_parse_is_strict()
        {
            byte[] key = "khoa-thu-nghiem-att-qr-1"u8.ToArray();
            string a = AttendanceQr.Sign(key, "cong-1", 1);
            a.Should().HaveLength(AttendanceQr.SignatureLength).And.Be(AttendanceQr.Sign(key, "CONG-1", 1), "mã trạm không phân biệt hoa thường");
            AttendanceQr.Sign(key, "CONG-1", 2).Should().NotBe(a, "in lại → chữ ký mới");
            AttendanceQr.Sign("khoa-khac"u8.ToArray(), "CONG-1", 1).Should().NotBe(a);
            AttendanceQr.TryParse("CONG-1." + a, out var code, out var sig).Should().BeTrue();
            code.Should().Be("CONG-1"); sig.Should().Be(a);
            AttendanceQr.TryParse("CONG-1", out _, out _).Should().BeFalse("mã trạm trần");
            AttendanceQr.TryParse("CONG-1.ngan", out _, out _).Should().BeFalse();
            AttendanceQr.TryParse("CONG 1." + a, out _, out _).Should().BeFalse();
        }

        [Fact]
        public async Task Signed_code_in_radius_is_valid_fake_or_bare_code_rejected_and_resolve_shows_next_action()
        {
            var (f, _, _, user) = await WorldAsync("Q1");
            await using var _f = f;
            using var c = f.CreateAuthorizedClient(user);
            string token = await TokenAsync(f, "Q1-CONG");

            var res = (await c.GetResultAsync("/api/AttendanceEvent/ResolveQr?code=" + Uri.EscapeDataString(token))).Ok();
            res.GetProperty("stationCode").GetString().Should().Be("Q1-CONG");
            res.GetProperty("employeeName").GetString().Should().Be("NV Q1");
            res.GetProperty("nextAction").GetString().Should().Be("checkIn");
            res.GetProperty("shiftCode").GetString().Should().Be("Q1-TRUA");
            (await c.GetResultAsync("/api/AttendanceEvent/ResolveQr?code=Q1-CONG.AAAAAAAAAAAAAAAA")).Fail("không hợp lệ");
            (await c.GetResultAsync("/api/AttendanceEvent/ResolveQr?code=Q1-CONG")).Fail("không hợp lệ");

            string fake = "Q1-CONG." + new string('x', AttendanceQr.SignatureLength);
            (await c.PostFormAsync("/api/AttendanceEvent/CheckIn", ("SourceChannel", "QR"), ("QrCode", fake), ("Latitude", 21.0286m), ("Longitude", 105.8542m))).Fail("không hợp lệ");
            (await c.PostFormAsync("/api/AttendanceEvent/CheckIn", ("SourceChannel", "QR"), ("WorkstationCode", "Q1-CONG"), ("Latitude", 21.0286m), ("Longitude", 105.8542m))).Fail("mã có chữ ký");
            (await f.QueryAsync(db => db.AttendanceEvent.CountAsync())).Should().Be(0);

            var ok = (await c.PostFormAsync("/api/AttendanceEvent/CheckIn", ("SourceChannel", "QR"), ("QrCode", token), ("Latitude", 21.0286m), ("Longitude", 105.8542m), ("ExternalEventId", "WEB:1"))).Ok();
            ok.GetProperty("isValid").GetBoolean().Should().BeTrue();
            ok.GetProperty("sourceChannel").GetString().Should().Be("QR");
            ok.GetProperty("workstationCode").GetString().Should().Be("Q1-CONG");
            // quét lại ngay (web) / qua bot (GPS): đã vào ca → không ghi trùng
            (await c.PostFormAsync("/api/AttendanceEvent/CheckIn", ("SourceChannel", "QR"), ("QrCode", token), ("Latitude", 21.0286m), ("Longitude", 105.8542m), ("ExternalEventId", "WEB:1"))).Ok()
                .GetProperty("isDuplicate").GetBoolean().Should().BeTrue();
            (await c.PostFormAsync("/api/AttendanceEvent/CheckIn", ("SourceChannel", "GPS"), ("Latitude", 21.0286m), ("Longitude", 105.8542m), ("ExternalEventId", "TG:x:9"))).Fail("đã vào ca");
            (await f.QueryAsync(db => db.AttendanceEvent.CountAsync())).Should().Be(1);
            (await c.GetResultAsync("/api/AttendanceEvent/ResolveQr?code=" + Uri.EscapeDataString(token))).Ok().GetProperty("nextAction").GetString().Should().Be("checkOut");
        }

        [Fact]
        public async Task Missing_location_is_recorded_as_pending_and_rotate_invalidates_old_sheet()
        {
            var (f, station, _, user) = await WorldAsync("Q2");
            await using var _f = f;
            using var c = f.CreateAuthorizedClient(user);
            using var admin = f.CreateAuthorizedClient();
            string v1 = await TokenAsync(f, "Q2-CONG");

            (await admin.PostAsync($"/api/AttendanceQr/Rotate?id={station}", null)).EnsureSuccessStatusCode();
            string v2 = await TokenAsync(f, "Q2-CONG");
            v2.Should().NotBe(v1);
            (await c.PostFormAsync("/api/AttendanceEvent/CheckIn", ("SourceChannel", "QR"), ("QrCode", v1))).Fail("đã được thay");

            var r = (await c.PostFormAsync("/api/AttendanceEvent/CheckIn", ("SourceChannel", "QR"), ("QrCode", v2))).Ok();
            r.GetProperty("isValid").GetBoolean().Should().BeFalse();
            r.GetProperty("note").GetString().Should().Contain("Thiếu vị trí");
            r.GetProperty("listWarning").EnumerateArray().Select(x => x.GetString()).Should().Contain(w => w!.Contains("chờ quản lý xác nhận"));
            var ev = await f.QueryAsync(db => db.AttendanceEvent.AsNoTracking().SingleAsync());
            ev.IsValid.Should().BeFalse();
            ev.Latitude.Should().BeNull();

            var list = (await admin.GetResultAsync("/api/AttendanceQr/GetList")).Ok().EnumerateArray().ToList();
            list.Single(x => x.GetProperty("code").GetString() == "Q2-CONG").GetProperty("version").GetInt32().Should().Be(2);
            list.Single(x => x.GetProperty("code").GetString() == "Q2-NOGPS").GetProperty("hasGps").GetBoolean().Should().BeFalse();
            (await f.QueryAsync(db => db.AuditChange.CountAsync(a => a.IdChange == station && a.Action == "AttendanceQrRotate"))).Should().Be(1);
        }

        [Fact]
        public async Task Public_endpoint_works_without_login_and_returns_no_personal_or_gps_data()
        {
            var (f, _, _, _) = await WorldAsync("Q4");
            await using var _f = f;
            using var anon = f.CreateClient();
            string token = await TokenAsync(f, "Q4-CONG");
            var p = (await anon.GetResultAsync("/api/AttendanceQr/Public?code=" + Uri.EscapeDataString(token))).Ok();
            p.GetProperty("stationName").GetString().Should().Be("Cổng Q4");
            p.GetProperty("botLink").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null, "chưa cấu hình bot Vận hành");
            p.TryGetProperty("stationLatitude", out _).Should().BeFalse();
            (await anon.GetResultAsync("/api/AttendanceQr/Public?code=Q4-CONG")).Fail("không hợp lệ");
            ((int)(await anon.GetAsync("/api/AttendanceEvent/ResolveQr?code=" + Uri.EscapeDataString(token))).StatusCode).Should().Be(401, "ResolveQr cần đăng nhập");
            AttendanceQr.BotPayload("Q4-CONG", token[(token.LastIndexOf('.') + 1)..]).Should().MatchRegex("^CC_[A-Za-z0-9_-]{16}Q4-CONG$").And.HaveLength(3 + 16 + 7);
        }

        [Fact]
        public async Task Print_returns_a5_pdf_and_refuses_station_without_gps_and_user_without_rights()
        {
            var (f, station, _, user) = await WorldAsync("Q3");
            await using var _f = f;
            using var admin = f.CreateAuthorizedClient();
            var pdf = await admin.PostAsJsonAsync("/api/AttendanceQr/Print", new { ids = new[] { station }, baseUrl = "https://delicare.test" });
            pdf.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
            (await pdf.Content.ReadAsByteArrayAsync()).Take(4).Should().Equal("%PDF"u8.ToArray());

            Guid noGps = await f.QueryAsync(db => db.KitchenWorkstation.Where(w => w.Code == "Q3-NOGPS").Select(w => w.Id).SingleAsync());
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/AttendanceQr/Print", new { ids = new[] { noGps }, baseUrl = "https://delicare.test" }))).Fail("chưa có vị trí");

            string link = (await admin.GetResultAsync($"/api/AttendanceQr/GetLink?id={station}&baseUrl=https://delicare.test/abc")).Ok().GetString()!;
            link.Should().Be("https://delicare.test/cc/" + await TokenAsync(f, "Q3-CONG"));
            (await admin.GetResultAsync($"/api/AttendanceQr/GetLink?id={noGps}&baseUrl=https://delicare.test")).Fail("chưa có vị trí");

            using var c = f.CreateAuthorizedClient(user);
            ((int)(await c.GetAsync($"/api/AttendanceQr/GetLink?id={station}&baseUrl=https://delicare.test")).StatusCode).Should().Be(403);
            ((int)(await c.PostAsJsonAsync("/api/AttendanceQr/Print", new { ids = new[] { station }, baseUrl = "https://delicare.test" })).StatusCode).Should().Be(403);
            ((int)(await c.PostAsync($"/api/AttendanceQr/Rotate?id={station}", null)).StatusCode).Should().Be(403);
        }
    }
}

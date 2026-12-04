using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Hr
{
    /// <summary>
    /// ORG-LOC-1 (D-159 d, e, f – GAP-HR-ATTLOC): phân loại trạm Bàn nấu (COOKING) / Điểm chấm công (ATTENDANCE);
    /// chấm công GPS chỉ so với Điểm chấm công (chưa có → dùng tạm mọi trạm có tọa độ + cảnh báo); danh sách / in QR chỉ Điểm chấm công;
    /// AttendanceQr/SavePoint: thêm điểm (mã tự sinh), đặt vị trí (dán / thiết bị ± m ≤ 50), bán kính 20 – 1.000 m, khóa đổi mã, ghi AuditChange;
    /// sửa Bàn nấu không gửi tọa độ / loại thì giữ giá trị cũ.
    /// </summary>
    public class OrgLoc1Tests
    {
        private static readonly DateTime Day = new(2026, 12, 11);

        private static async Task<(InMemoryApiFactory F, Guid Emp, Guid User, Guid Unit)> WorldAsync(string key, bool withPoint)
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Day.AddHours(10).AddMinutes(25);
            Guid shift = Guid.NewGuid(), emp = Guid.NewGuid(), user = Guid.NewGuid(), company = Guid.NewGuid(), unit = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Company.Add(new Company { Id = company, Code = key + "-CTY", Name = "Công ty " + key, Status = "Active" });
                db.OrganizationUnit.Add(new OrganizationUnit { Id = unit, CompanyId = company, Code = key + "-BEP", Name = "Bếp " + key, UnitType = "KITCHEN", Status = "Active" });
                db.Shift.Add(new Shift { Id = shift, Code = key + "-TRUA", Name = "Trưa", StartTime = new TimeSpan(10, 30, 0), EndTime = new TimeSpan(13, 30, 0), Status = "Active" });
                db.Employee.Add(new Employee { Id = emp, Code = key + "-NV", FullName = "NV " + key, Status = "Active" });
                db.User.Add(new User { Id = user, UserName = (key + "-NV").ToLowerInvariant(), IsActive = true });
                // Bàn nấu có tọa độ (dữ liệu cũ) đứng ngay chỗ nhân viên – không được dùng để chấm công khi đã có Điểm chấm công.
                db.KitchenWorkstation.Add(new KitchenWorkstation { Id = Guid.NewGuid(), Code = key + "-BAN", Name = "Bàn nấu " + key, Latitude = 21.0285m, Longitude = 105.8542m, RadiusMeters = 30, Status = "Active", WorkstationKind = WorkstationKinds.Cooking });
                if (withPoint)
                {
                    // Điểm chấm công cách ~ 110 m về phía bắc, bán kính 150 m.
                    db.KitchenWorkstation.Add(new KitchenWorkstation { Id = Guid.NewGuid(), Code = key + "-CONG", Name = "Cổng " + key, Latitude = 21.0295m, Longitude = 105.8542m, RadiusMeters = 150, Status = "Active", WorkstationKind = WorkstationKinds.Attendance });
                }
                return Task.CompletedTask;
            });
            using var admin = f.CreateAuthorizedClient();
            (await admin.PutFormAsync("/api/ShiftAssignment/Assign", ("EmployeeId", emp), ("WorkDate", Day), ("ShiftId", shift))).Ok();
            return (f, emp, user, unit);
        }

        private static async Task<LegacyResult> SaveAsync(HttpClient c, object body)
            => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/AttendanceQr/SavePoint", body));

        [Fact]
        public void Kind_normalize_and_attendance_points_fall_back_only_when_no_point_has_gps()
        {
            WorkstationKinds.Normalize(" attendance ").Should().Be("ATTENDANCE");
            WorkstationKinds.Normalize(null).Should().BeNull();
            WorkstationKinds.Normalize("BEP").Should().Be("", "mã lạ");
            var cook = new KitchenWorkstation { Code = "B", Latitude = 21m, Longitude = 105m, WorkstationKind = WorkstationKinds.Cooking };
            var point = new KitchenWorkstation { Code = "P", Latitude = 21.1m, Longitude = 105.1m, WorkstationKind = WorkstationKinds.Attendance };
            var noGps = new KitchenWorkstation { Code = "N", WorkstationKind = WorkstationKinds.Attendance };
            HrRules.AttendancePoints([cook, point, noGps], out bool fb).Select(x => x.Code).Should().Equal("P");
            fb.Should().BeFalse();
            HrRules.AttendancePoints([cook, noGps], out fb).Select(x => x.Code).Should().Equal("B");
            fb.Should().BeTrue("chưa có Điểm chấm công có tọa độ → tạm dùng trạm cũ");
            HrRules.AttendancePoints([noGps], out fb).Should().BeEmpty();
            fb.Should().BeFalse();
        }

        [Fact]
        public async Task Gps_check_in_matches_only_attendance_point_even_if_cooking_station_is_closer()
        {
            var (f, _, user, _) = await WorldAsync("L1", withPoint: true);
            await using var _f = f;
            using var c = f.CreateAuthorizedClient(user);
            var r = (await c.PostFormAsync("/api/AttendanceEvent/CheckIn", ("SourceChannel", "GPS"), ("Latitude", 21.0285m), ("Longitude", 105.8542m))).Ok();
            r.GetProperty("workstationCode").GetString().Should().Be("L1-CONG", "Bàn nấu không còn là điểm chấm công");
            r.GetProperty("isValid").GetBoolean().Should().BeTrue("cách ~ 111 m, bán kính 150 m");
            r.GetProperty("listWarning").EnumerateArray().Select(x => x.GetString()).Should().NotContain(w => w!.Contains("Chưa có Điểm chấm công"));
        }

        [Fact]
        public async Task Without_any_attendance_point_check_in_falls_back_to_old_station_with_warning()
        {
            var (f, _, user, _) = await WorldAsync("L2", withPoint: false);
            await using var _f = f;
            using var c = f.CreateAuthorizedClient(user);
            var r = (await c.PostFormAsync("/api/AttendanceEvent/CheckIn", ("SourceChannel", "GPS"), ("Latitude", 21.0285m), ("Longitude", 105.8542m))).Ok();
            r.GetProperty("workstationCode").GetString().Should().Be("L2-BAN");
            r.GetProperty("listWarning").EnumerateArray().Select(x => x.GetString()).Should().Contain(w => w!.Contains("Chưa có Điểm chấm công"));
        }

        [Fact]
        public async Task SavePoint_adds_point_with_auto_code_sets_location_and_validates_radius_accuracy_country()
        {
            var (f, _, user, unit) = await WorldAsync("L3", withPoint: false);
            await using var _f = f;
            using var admin = f.CreateAuthorizedClient();

            (await SaveAsync(admin, new { code = "", name = "" })).Fail("Nhập tên");
            var added = (await SaveAsync(admin, new { name = "Cổng bếp [UAT]", organizationUnitId = unit })).Ok();
            added.GetProperty("code").GetString().Should().Be("CC-001");
            added.GetProperty("hasGps").GetBoolean().Should().BeFalse();
            added.GetProperty("organizationUnitName").GetString().Should().Be("Bếp L3");
            Guid id = added.GetProperty("id").GetGuid();
            (await SaveAsync(admin, new { name = "Cửa kho" })).Ok().GetProperty("code").GetString().Should().Be("CC-002");

            (await SaveAsync(admin, new { id, latitude = 21.0285m, longitude = 105.8542m, radiusMeters = 10m, locationSource = "PASTE" })).Fail("20 đến 1.000");
            (await SaveAsync(admin, new { id, latitude = 21.0285m, longitude = 105.8542m, radiusMeters = 1500m, locationSource = "PASTE" })).Fail("20 đến 1.000");
            (await SaveAsync(admin, new { id, latitude = 21.0285m, radiusMeters = 100m })).Fail("vĩ độ và kinh độ");
            (await SaveAsync(admin, new { id, latitude = 105.8542m, longitude = 21.0285m, radiusMeters = 100m, locationSource = "PASTE" })).Fail("ngoài lãnh thổ");
            (await SaveAsync(admin, new { id, latitude = 20.97154m, longitude = 105.77702m, radiusMeters = 100m, locationSource = "DEVICE", accuracyMeters = 420m })).Fail("± 420 m");
            (await SaveAsync(admin, new { id, latitude = 20.97154m, longitude = 105.77702m, radiusMeters = 100m, locationSource = "DEVICE" })).Fail("sai số");
            (await f.QueryAsync(db => db.KitchenWorkstation.AsNoTracking().SingleAsync(w => w.Id == id))).Latitude.Should().BeNull("mọi lần lỗi không ghi");

            var dev = (await SaveAsync(admin, new { id, latitude = 20.97154m, longitude = 105.77702m, radiusMeters = 100m, locationSource = "DEVICE", accuracyMeters = 8m })).Ok();
            dev.GetProperty("hasGps").GetBoolean().Should().BeTrue();
            dev.GetProperty("radiusMeters").GetDecimal().Should().Be(100m);
            var w = await f.QueryAsync(db => db.KitchenWorkstation.AsNoTracking().SingleAsync(x => x.Id == id));
            w.WorkstationKind.Should().Be(WorkstationKinds.Attendance);
            (w.Latitude, w.Longitude).Should().Be((20.97154m, 105.77702m));
            (await SaveAsync(admin, new { id, latitude = 20.9716m, longitude = 105.7771m, locationSource = "PASTE" })).Ok();
            var audits = await f.QueryAsync(db => db.AuditChange.AsNoTracking().Where(a => a.IdChange == id && a.Action == "AttendancePointSave").Select(a => a.Changes!).ToListAsync());
            audits.Should().HaveCount(3);
            audits.Should().Contain(a => a.Contains("thiết bị ± 8 m")).And.Contain(a => a.Contains("dán tọa độ"));
            (await SaveAsync(admin, new { id, code = "KHAC" })).Fail("không đổi được");
            (await SaveAsync(admin, new { id, name = "Cổng bếp [UAT]" })).Ok();
            (await f.QueryAsync(db => db.AuditChange.CountAsync(a => a.IdChange == id && a.Action == "AttendancePointSave"))).Should().Be(3, "không đổi gì → không ghi lịch sử");

            // In QR được sau khi có vị trí; Bàn nấu không có trong danh sách QR và không in được.
            var list = (await admin.GetResultAsync("/api/AttendanceQr/GetList")).Ok().EnumerateArray().Select(x => x.GetProperty("code").GetString()).ToList();
            list.Should().Contain("CC-001").And.NotContain("L3-BAN");
            Guid ban = await f.QueryAsync(db => db.KitchenWorkstation.Where(x => x.Code == "L3-BAN").Select(x => x.Id).SingleAsync());
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/AttendanceQr/Print", new { ids = new[] { ban }, baseUrl = "https://delicare.test" }))).Fail("Điểm chấm công");
            var pdf = await admin.PostAsJsonAsync("/api/AttendanceQr/Print", new { ids = new[] { id }, baseUrl = "https://delicare.test" });
            pdf.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
            (await SaveAsync(admin, new { id = ban, name = "x" })).Fail("Không tìm thấy");

            using var c = f.CreateAuthorizedClient(user);
            ((int)(await c.PostAsJsonAsync("/api/AttendanceQr/SavePoint", new { name = "Cổng lạ" })).StatusCode).Should().Be(403);
        }

        [Fact]
        public async Task Workstation_insert_defaults_to_cooking_and_update_keeps_gps_and_kind_when_not_sent()
        {
            var (f, _, _, _) = await WorldAsync("L4", withPoint: true);
            await using var _f = f;
            using var admin = f.CreateAuthorizedClient();
            (await admin.PostFormAsync("/api/KitchenWorkstation/Insert", ("Code", "L4-BAN2"), ("Name", "Bàn 2"), ("Status", "Active"))).Ok();
            (await f.QueryAsync(db => db.KitchenWorkstation.AsNoTracking().SingleAsync(w => w.Code == "L4-BAN2"))).WorkstationKind.Should().Be(WorkstationKinds.Cooking);
            (await admin.PostFormAsync("/api/KitchenWorkstation/Insert", ("Code", "L4-X"), ("Name", "X"), ("WorkstationKind", "BEP"))).Fail("Loại trạm");

            var gate = await f.QueryAsync(db => db.KitchenWorkstation.AsNoTracking().SingleAsync(w => w.Code == "L4-CONG"));
            (await admin.PutFormAsync("/api/KitchenWorkstation/Update", ("Id", gate.Id), ("Code", "L4-CONG"), ("Name", "Cổng chính L4"), ("Status", "Active"))).Ok();
            var after = await f.QueryAsync(db => db.KitchenWorkstation.AsNoTracking().SingleAsync(w => w.Id == gate.Id));
            after.Name.Should().Be("Cổng chính L4");
            (after.Latitude, after.Longitude, after.RadiusMeters, after.WorkstationKind).Should().Be((gate.Latitude, gate.Longitude, gate.RadiusMeters, WorkstationKinds.Attendance),
                "form Bàn nấu không có ô tọa độ / loại – sửa không được xóa vị trí");
        }
    }
}

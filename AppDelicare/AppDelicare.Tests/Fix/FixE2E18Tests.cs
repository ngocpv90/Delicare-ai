using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Fix
{
    /// <summary>
    /// FIX-E2E-1.8 (UAT-E2E luồng 10): nhóm gợi ý theo chức vụ (<c>BusinessRules:PositionDefaultGroups</c>) ghi theo TÊN nhóm ("Kế toán")
    /// nhưng nhóm đã có mã (FIN-ACC) chỉ khớp theo mã → thêm nhân viên có tích "Cấp tài khoản web" không tạo được yêu cầu (lỗi chỉ ghi log).
    /// Sau sửa: tên nhóm đổi sang mã → yêu cầu được tạo, thẻ duyệt IT chọn sẵn đúng nhóm.
    /// </summary>
    public class FixE2E18Tests
    {
        [Fact]
        public async Task Insert_employee_with_account_maps_suggested_group_name_to_code()
        {
            using var factory = new InMemoryApiFactory();
            factory.Settings["BusinessRules:PositionDefaultGroups:CV-F18-KT"] = "Kế toán F18";
            Guid unit = Guid.NewGuid(), position = Guid.NewGuid();
            await factory.SeedAsync(db =>
            {
                db.OrganizationUnit.Add(new OrganizationUnit { Id = unit, Code = "U-F18", Name = "Phòng F18", UnitType = "BRANCH" });
                db.Position.Add(new Position { Id = position, Code = "CV-F18-KT", Name = "Kế toán F18" });
                db.UserGroup.Add(new UserGroup { Id = Guid.NewGuid(), Code = "F18-ACC", Name = "Kế toán F18" });
                return Task.CompletedTask;
            });
            using var c = factory.CreateAuthorizedClient();
            (await c.PostFormAsync("/api/Employee/Insert", ("FullName", "[DEMO] Kế toán F18"), ("Phone", "0912180018"), ("OrganizationUnitId", unit),
                ("PositionId", position), ("RequestWebAccount", true), ("AccountGroups", "Kế toán F18"))).Ok();
            var emp = await factory.QueryAsync(db => db.Employee.AsNoTracking().SingleAsync(e => e.FullName == "[DEMO] Kế toán F18"));
            var req = await factory.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleOrDefaultAsync(a => a.BusinessId == emp.Id));
            req.Should().NotBeNull("có tích Cấp tài khoản web → phải có yêu cầu cấp tài khoản");
            req!.PayloadJson.Should().Contain("F18-ACC");
        }
    }
}

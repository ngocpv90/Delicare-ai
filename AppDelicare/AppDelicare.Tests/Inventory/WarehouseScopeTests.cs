using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// KHO-2.1 (D-164 l): phạm vi nhà máy của kho – nhân viên dưới nhà máy A chỉ thấy kho của A + kho dùng chung (chưa gắn đơn vị);
    /// Ban điều hành, quản trị, tài khoản không có hồ sơ nhân viên thấy tất cả (null = không lọc).
    /// </summary>
    public class WarehouseScopeTests
    {
        [Fact]
        public async Task Plant_staff_see_own_plant_and_shared_warehouses_leaders_see_all()
        {
            using var f = new InMemoryApiFactory();
            Guid company = Guid.NewGuid(), board = Guid.NewGuid(), plantA = Guid.NewGuid(), kitchenA = Guid.NewGuid(), plantB = Guid.NewGuid();
            Guid whA = Guid.NewGuid(), whA2 = Guid.NewGuid(), whB = Guid.NewGuid(), whShared = Guid.NewGuid();
            Guid staffA = Guid.NewGuid(), director = Guid.NewGuid(), admin = Guid.NewGuid(), bot = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.OrganizationUnit.AddRange(
                    new OrganizationUnit { Id = company, CompanyId = company, Code = "SC-CTY", Name = "Công ty", UnitType = "COMPANY" },
                    new OrganizationUnit { Id = board, CompanyId = company, ParentId = company, Code = "SC-BOD", Name = "Ban điều hành", UnitType = "BOARD" },
                    new OrganizationUnit { Id = plantA, CompanyId = company, ParentId = company, Code = "SC-NMA", Name = "Nhà máy A", UnitType = "KITCHEN" },
                    new OrganizationUnit { Id = kitchenA, CompanyId = company, ParentId = plantA, Code = "SC-NMA-KHO", Name = "Tổ kho A", UnitType = "TEAM" },
                    new OrganizationUnit { Id = plantB, CompanyId = company, ParentId = company, Code = "SC-NMB", Name = "Nhà máy B", UnitType = "BRANCH" });
                db.Warehouse.AddRange(
                    new Warehouse { Id = whA, Code = "SC-WA", Name = "Kho A", OrganizationUnitId = plantA },
                    new Warehouse { Id = whA2, Code = "SC-WA2", Name = "Kho bảo quản A", OrganizationUnitId = kitchenA },
                    new Warehouse { Id = whB, Code = "SC-WB", Name = "Kho B", OrganizationUnitId = plantB },
                    new Warehouse { Id = whShared, Code = "SC-WS", Name = "Kho chung" });
                foreach (var (user, unit) in new[] { (staffA, (Guid?)kitchenA), (director, board), (admin, null) })
                {
                    Guid person = Guid.NewGuid();
                    db.Person.Add(new Person { Id = person, FullName = "SC " + user.ToString("N")[..4] });
                    db.User.Add(new User { Id = user, UserName = "sc-" + user.ToString("N")[..6], PassWord = "!NO-LOGIN!", IsActive = true, AccountType = "INTERNAL", PersonId = person, IsAdmin = user == admin });
                    db.Employee.Add(new Employee { Id = Guid.NewGuid(), PersonId = person, EmployeeCode = "SC-" + user.ToString("N")[..4], FullName = "SC", OrganizationUnitId = unit ?? plantB });
                }
                db.User.Add(new User { Id = bot, UserName = "sc-bot", PassWord = "!NO-LOGIN!", IsActive = true, AccountType = "INTERNAL" });
                return Task.CompletedTask;
            });

            var staff = await f.QueryAsync(db => WarehouseScope.AllowedWarehouseIdsAsync(db, staffA));
            staff.Should().NotBeNull();
            staff!.Should().Contain([whA, whA2, whShared]).And.NotContain(whB);

            (await f.QueryAsync(db => WarehouseScope.AllowedWarehouseIdsAsync(db, director))).Should().BeNull("Ban điều hành thấy mọi kho");
            (await f.QueryAsync(db => WarehouseScope.AllowedWarehouseIdsAsync(db, admin))).Should().BeNull("quản trị thấy mọi kho");
            (await f.QueryAsync(db => WarehouseScope.AllowedWarehouseIdsAsync(db, bot))).Should().BeNull("job / bot không hồ sơ nhân viên thấy mọi kho");

            var filtered = await f.QueryAsync(db => Task.FromResult(WarehouseScope.Apply(db.Warehouse.Where(w => w.Code!.StartsWith("SC-")), staff, w => w.Id).Select(w => w.Code).OrderBy(c => c).ToList()));
            filtered.Should().Equal("SC-WA", "SC-WA2", "SC-WS");
        }
    }
}

using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Import.MasterImportKit;

namespace AppDelicare.Tests.Import
{
    /// <summary>NAP-1.3: ghi đợt 1 – 2 bằng đúng hàm lưu của màn nhập tay.</summary>
    public class MasterImportLoadTests
    {
        internal static async Task<System.Text.Json.JsonElement> LoadAsync(MasterImportKit k, HttpClient c, MasterImportBook book, int wave)
        {
            k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(1);
            var b = await CheckAsync(c, book);
            Int(b, "wave").Should().Be(wave);
            Int(b, "errorCount").Should().Be(0, string.Join("\n", await RowsAsync(c, Id(b), "ERROR")));
            k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(1);
            var r = await c.PostFormAsync("/api/MasterImport/Load", ("BatchId", Id(b)), ("BackedUp", true));
            r.Ok().GetProperty("loaded").GetBoolean().Should().BeTrue(r.Message);
            return r.Data;
        }

        internal static Task SeedCompanyAsync(MasterImportKit k) => k.Factory.SeedAsync(db =>
        {
            db.Company.Add(new Company { Id = Guid.NewGuid(), Code = "DLC", Name = "[DEMO] Công ty" });
            return Task.CompletedTask;
        });

        [Theory, InlineData("OFF"), InlineData("FULL")]
        public async Task Waves_1_and_2_are_written_with_file_codes_and_reload_changes_nothing(string prep)
        {
            using var k = new MasterImportKit(true, ("BusinessRules:Prep:Mode", prep));
            using var c = k.Admin();
            await SeedCompanyAsync(k);
            var book = new MasterImportBook().Wave1().Wave2();
            // Con đứng trước cha trong tệp vẫn nạp được.
            book.Add("01", "TOCON", "[DEMO] Tổ con", "Tổ", "TOCHA").Add("01", "TOCHA", "[DEMO] Tổ cha", "Tổ", "BEP");
            var one = await LoadAsync(k, c, book, 1);
            Int(one, "inserted").Should().Be(14);
            var two = await LoadAsync(k, c, book, 2);
            Int(two, "inserted").Should().Be(11);

            await k.Factory.QueryAsync(async db =>
            {
                var root = await db.Ingredient.SingleAsync(x => x.Code == "MLOP5.4B");
                (root.RequiresPrep, root.StandardWastePercent, root.YieldPercent, root.StorageType, root.ShelfLifeDays).Should().Be((true, 15m, 85m, "CHILLED", 7));
                var child = await db.Ingredient.SingleAsync(x => x.SourceIngredientId == root.Id);
                child.ProcessState.Should().Be("PREPPED");
                child.Code.Should().StartWith("NL-", "mã sơ chế do máy cấp");
                (await db.Supplier.Select(s => s.Code).ToListAsync()).Should().BeEquivalentTo("NCC001", "NCC002");
                var pack = await db.UnitMeasure.SingleAsync(x => x.Code == "THUNG24");
                (await db.UomConversion.SingleAsync(x => x.FromUnitId == pack.Id)).ConversionFactor.Should().Be(24);
                (await db.UnitMeasure.SingleAsync(x => x.Code == "KG")).DecimalPrecision.Should().Be(3);
                (await db.UnitMeasure.SingleAsync(x => x.Code == "CHAI")).DecimalPrecision.Should().Be(0);
                var e = await db.Employee.SingleAsync(x => x.Code == "NV001");
                (e.EmployeeCode, e.Gender, e.Phone).Should().Be(("NV001", "MALE", "0910000001"));
                (await db.OrganizationUnit.SingleAsync(x => x.Code == "BEP")).ManagerId.Should().Be(e.Id);
                (await db.Vehicle.SingleAsync(x => x.Code == "XE01")).DefaultDriverEmployeeId.Should().Be((await db.Employee.SingleAsync(x => x.Code == "NV002")).Id);
                (await db.DishCategory.SingleAsync()).ProductionLineId.Should().Be((await db.ProductionLine.SingleAsync(x => x.Code == "DC01")).Id);
                (await db.StorageZone.SingleAsync()).WarehouseId.Should().Be((await db.Warehouse.SingleAsync(x => x.Code == "KHO01")).Id);
                var child2 = await db.OrganizationUnit.SingleAsync(x => x.Code == "TOCON");
                child2.ParentId.Should().Be((await db.OrganizationUnit.SingleAsync(x => x.Code == "TOCHA")).Id);
                return 0;
            });

            // AC 1: nạp lại cùng tệp → 0 thêm, 0 sửa.
            k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(1);
            foreach (var again in new[] { new MasterImportBook().Wave1(), new MasterImportBook().Wave2() })
            {
                var b = await CheckAsync(c, again);
                (Int(b, "errorCount"), Int(b, "warnCount"), Int(b, "addCount"), Int(b, "editCount")).Should().Be((0, 0, 0, 0), string.Join("\n", await RowsAsync(c, Id(b), "EDIT")));
                k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(1);
            }
            var o = (await c.GetResultAsync("/api/MasterImport/GetOverview")).Ok();
            Int(o, "currentWave").Should().Be(3);
        }

        [Fact]
        public async Task Reload_updates_only_filled_cells_and_shows_old_and_new()
        {
            using var k = new MasterImportKit();
            using var c = k.Admin();
            await SeedCompanyAsync(k);
            await LoadAsync(k, c, new MasterImportBook().Wave1().Set("11", 0, "Địa chỉ", "[DEMO] Kho cũ"), 1);
            k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(1);
            var file = new MasterImportBook().Wave1().Set("11", 0, "Tên NCC", "[DEMO] NCC Đổi tên");
            var b = await CheckAsync(c, file);
            var edit = (await RowsAsync(c, Id(b), "EDIT")).Should().ContainSingle().Subject;
            (edit.GetProperty("oldValue").GetString(), edit.GetProperty("value").GetString()).Should().Be(("[DEMO] NCC Một", "[DEMO] NCC Đổi tên"));
            (await c.PostFormAsync("/api/MasterImport/Load", ("BatchId", Id(b)))).Fail("sao lưu");
            (await c.PostFormAsync("/api/MasterImport/Load", ("BatchId", Id(b)), ("BackedUp", true))).Ok();
            (await c.PostFormAsync("/api/MasterImport/Load", ("BatchId", Id(b)), ("BackedUp", true))).Fail("đã nạp xong");
            var s = await k.Factory.QueryAsync(db => db.Supplier.SingleAsync(x => x.Code == "NCC001"));
            (s.Name, s.Address).Should().Be(("[DEMO] NCC Đổi tên", "[DEMO] Kho cũ"), "ô trống trong tệp giữ giá trị đang có");
        }
    }
}

using System.Diagnostics;
using System.Net;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;
using static AppDelicare.Tests.Import.MasterImportKit;

namespace AppDelicare.Tests.Import
{
    /// <summary>NAP-1.1: các API kiểm tra tệp – chưa ghi dữ liệu nghiệp vụ, quyền theo bảng, xem lại lần kiểm.</summary>
    public class MasterImportApiTests(ITestOutputHelper output)
    {
        [Fact]
        public async Task Check_saves_file_and_log_but_no_business_row()
        {
            using var k = new MasterImportKit();
            using var c = k.Admin();
            var file = new MasterImportBook().Wave1().Wave2();
            var b = await CheckAsync(c, file);
            Int(b, "wave").Should().Be(1);
            Int(b, "errorCount").Should().Be(0);
            b.GetProperty("canLoad").GetBoolean().Should().BeTrue();
            b.GetProperty("canSubmit").GetBoolean().Should().BeFalse("đợt 1 nạp thẳng");
            b.GetProperty("listNote").EnumerateArray().Select(n => n.GetString()).Should().Contain(n => n!.Contains("đợt 2") && n.Contains("chưa nạp"));

            (await k.Factory.QueryAsync(db => db.OrganizationUnit.CountAsync() )).Should().Be(0);
            (await k.Factory.QueryAsync(db => db.Supplier.CountAsync())).Should().Be(0);
            var log = await k.Factory.QueryAsync(db => db.AuditChange.AsNoTracking().Where(a => a.EntityName == MasterImportLog.Entity).ToListAsync());
            log.Should().ContainSingle().Which.CreatedBy.Should().Be(InMemoryApiFactory.UserId);
            log[0].Changes.Should().NotContain("0900000001", "nhật ký không ghi SĐT").And.NotContain("0100000001");
            Directory.GetFiles(k.Root, "*.xlsx", SearchOption.AllDirectories).Should().ContainSingle();

            (await c.GetAsync($"/api/MasterImport/Download?batchId={Id(b)}")).Content.Headers.ContentLength.Should().BeGreaterThan(0);
            (await RowsAsync(c, Id(b), "ADD", "11")).Select(r => r.GetProperty("subject").GetString()).Should().Contain("NCC001 · [DEMO] NCC Một");
            var o = (await c.GetResultAsync("/api/MasterImport/GetOverview")).Ok();
            Int(o, "currentWave").Should().Be(1);
            o.GetProperty("listWave").EnumerateArray().Select(w => w.GetProperty("state").GetString()).Should().Equal("CHECKING", "LOCKED", "LOCKED", "LOCKED");
            Int(o, "totalTableCount").Should().Be(23);
            o.GetProperty("currentBatch").GetProperty("batchId").GetGuid().Should().Be(Id(b));
        }

        [Fact]
        public async Task Newer_file_replaces_the_older_one()
        {
            using var k = new MasterImportKit();
            using var c = k.Admin();
            var first = await CheckAsync(c, new MasterImportBook().Wave1().Set("11", 0, "Tên NCC", null));
            Int(first, "errorCount").Should().Be(1);
            first.GetProperty("canLoad").GetBoolean().Should().BeFalse();
            (await RowsAsync(c, Id(first), "ERROR")).Single().GetProperty("fix").GetString().Should().NotBeNullOrEmpty();
            k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(5);
            await CheckAsync(c, new MasterImportBook().Wave1());
            (await c.GetResultAsync($"/api/MasterImport/GetBatch?batchId={Id(first)}")).Ok().GetProperty("status").GetString().Should().Be("REPLACED");
        }

        [Fact]
        public async Task Later_wave_waits_for_the_earlier_one()
        {
            using var k = new MasterImportKit();
            using var c = k.Admin();
            (await LegacyResult.ReadAsync(await UploadAsync(c, new MasterImportBook().Wave2().Bytes()))).Fail("Đợt 1 chưa nạp");
            (await LegacyResult.ReadAsync(await UploadAsync(c, [80, 75, 3, 4, 1, 2]))).Fail("tệp");
            (await LegacyResult.ReadAsync(await UploadAsync(c, new MasterImportBook().Wave1().Bytes(), "a.xls"))).Fail(".xlsx");
        }

        [Fact]
        public async Task Initial_load_off_blocks_opening_tables()
        {
            using var k = new MasterImportKit(initial: false);
            using var c = k.Admin();
            (await LegacyResult.ReadAsync(await UploadAsync(c, new MasterImportBook().Wave4().Bytes()))).Fail("Đã tắt nạp lần đầu");
            Int(await CheckAsync(c, new MasterImportBook().Wave1()), "wave").Should().Be(1, "danh mục vẫn nhập được");
        }

        [Fact]
        public async Task Permission_follows_the_tables_in_the_file()
        {
            using var k = new MasterImportKit();
            using var buyer = await k.UserAsync("mua", ["scm-supplier", "scm-ingredient"]);
            using var other = await k.UserAsync("kho", ["scm-warehouse"]);
            using var none = await k.UserAsync("bep", []);
            var own = new MasterImportBook().Wave1().Remove("01").Remove("02").Remove("05");
            var b = await CheckAsync(buyer, own);
            Int(b, "totalRows").Should().Be(4);
            Forbidden(await UploadAsync(buyer, new MasterImportBook().Wave1().Bytes()));
            Forbidden(await UploadAsync(none, own.Bytes()));
            Forbidden(await other.GetAsync($"/api/MasterImport/GetBatch?batchId={Id(b)}"));
            Forbidden(await other.GetAsync($"/api/MasterImport/Download?batchId={Id(b)}"));
            Forbidden(await other.GetAsync($"/api/MasterImport/GetRows?batchId={Id(b)}&group=ADD"));
            Forbidden(await none.GetAsync("/api/MasterImport/GetOverview"));
            Forbidden(await none.GetAsync("/api/MasterImport/GetTemplate"));
            using var coo = await k.UserAsync("coo", [], "sys-import");
            (await coo.GetResultAsync($"/api/MasterImport/GetBatch?batchId={Id(b)}")).Ok();
            var o = (await buyer.GetResultAsync("/api/MasterImport/GetOverview")).Ok();
            o.GetProperty("listWave").EnumerateArray().SelectMany(w => w.GetProperty("listTable").EnumerateArray()).Select(t => t.GetProperty("code").GetString()).Should().Equal("10", "11", "12");
            (await buyer.GetAsync("/api/MasterImport/GetTemplate")).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task Ac11_large_wave_3_is_checked_within_a_minute()
        {
            using var k = new MasterImportKit();
            using var c = k.Admin();
            await SeedLoadedAsync(k);
            // 4.000 dòng công thức + 1.500 dòng giá (đủ dòng của bộ mẫu).
            var book = new MasterImportBook().Wave3().Remove("13").Remove("15").Remove("16");
            for (int i = 0; i < 500; i++) book.Add("15", $"M{i:000}", $"[DEMO] Món {i}", "[DEMO] Món chính", 120);
            for (int i = 0; i < 4000; i++) book.Add("16", $"M{i / 8:000}", $"NL{i % 750:000}", 5, "KG", 10, 0);
            for (int i = 0; i < 1500; i++) book.Add("13", i < 750 ? "NCC001" : "NCC002", $"NL{i % 750:000}", 20000, "KG", MasterImportBook.GoLive.AddDays(-3), null, i < 750 ? "Có" : "Không");
            byte[] file = book.Bytes();
            var sw = Stopwatch.StartNew();
            var b = (await LegacyResult.ReadAsync(await UploadAsync(c, file))).Ok();
            output.WriteLine($"{Int(b, "totalRows")} dòng, {file.Length / 1024} KB: {sw.Elapsed.TotalSeconds:0.0} giây");
            Int(b, "totalRows").Should().BeGreaterThan(6000);
            Int(b, "errorCount").Should().Be(0, string.Join("\n", (await RowsAsync(c, Id(b), "ERROR")).Take(5)));
            sw.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(60));
        }

        /// <summary>Danh mục đợt 1 – 2 đã có trong hệ thống + nhật ký đã nạp hai đợt.</summary>
        private static Task SeedLoadedAsync(MasterImportKit k) => k.Factory.SeedAsync(db =>
        {
            var now = new DateTime(2026, 12, 26);
            var kg = new UnitMeasure { Id = Guid.NewGuid(), Code = "KG", Name = "kg", UomType = "BASE", DecimalPrecision = 3 };
            db.UnitMeasure.Add(kg);
            db.DishCategory.Add(new DishCategory { Id = Guid.NewGuid(), Name = "[DEMO] Món chính" });
            db.Employee.Add(new Employee { Id = Guid.NewGuid(), Code = "NV002", FullName = "[DEMO] Người Hai", Status = "Active" });
            db.Supplier.AddRange(new Supplier { Id = Guid.NewGuid(), Code = "NCC001", Name = "[DEMO] Một" }, new Supplier { Id = Guid.NewGuid(), Code = "NCC002", Name = "[DEMO] Hai" });
            for (int i = 0; i < 750; i++) db.Ingredient.Add(new Ingredient { Id = Guid.NewGuid(), Code = $"NL{i:000}", Name = $"[DEMO] Nguyên liệu {i}", BaseUnitId = kg.Id });
            foreach (int wave in new[] { 1, 2 })
            {
                var id = Guid.NewGuid();
                var tables = MasterImportSchema.Tables.Where(t => t.Wave == wave).Select(t => new { code = t.Code, rows = 1, db = 1 }).ToList();
                MasterImportLog.Add(db, id, MasterImportLog.Checked, 1, new { wave, initial = true, fileName = "a.xlsx", tables }, now, InMemoryApiFactory.UserId);
                MasterImportLog.Add(db, id, MasterImportLog.Loaded, 2, new { wave, tables }, now.AddMinutes(1), InMemoryApiFactory.UserId);
            }
            return Task.CompletedTask;
        });
    }
}

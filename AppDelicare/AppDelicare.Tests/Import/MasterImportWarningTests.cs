using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Import.MasterImportKit;

namespace AppDelicare.Tests.Import
{
    /// <summary>NAP-1.2: số khác thường phải có lý do (AC 4).</summary>
    public class MasterImportWarningTests
    {
        /// <summary>Danh mục đợt 1 – 2 của MasterImportBook đã có trong hệ thống + nhật ký đã nạp hai đợt.</summary>
        internal static Task SeedCatalogAsync(MasterImportKit k) => k.Factory.SeedAsync(db =>
        {
            UnitMeasure U(string code, int precision, string type = "BASE", string? unitType = null) { var u = new UnitMeasure { Id = Guid.NewGuid(), Code = code, Name = code.ToLowerInvariant(), UomType = type, UnitType = unitType, DecimalPrecision = precision }; db.UnitMeasure.Add(u); return u; }
            var kg = U("KG", 3); var chai = U("CHAI", 0); var lo = U("LO", 0); lo.Name = "Lọ"; var thung = U("THUNG24", 0, "PACK", "thùng");
            db.UomConversion.Add(new UomConversion { Id = Guid.NewGuid(), FromUnitId = thung.Id, ToUnitId = chai.Id, ConversionFactor = 24 });
            db.DishCategory.Add(new DishCategory { Id = Guid.NewGuid(), Name = "[DEMO] Món chính" });
            db.Employee.Add(new Employee { Id = Guid.NewGuid(), Code = "NV002", FullName = "[DEMO] Người Hai", Status = "Active" });
            db.Supplier.AddRange(new Supplier { Id = Guid.NewGuid(), Code = "NCC001", Name = "[DEMO] NCC Một" }, new Supplier { Id = Guid.NewGuid(), Code = "NCC002", Name = "[DEMO] NCC Hai" });
            db.Ingredient.AddRange(new Ingredient { Id = Guid.NewGuid(), Code = "MLOP5.4B", Name = "[DEMO] Khoai tây", BaseUnitId = kg.Id, RequiresPrep = true, StandardWastePercent = 15 },
                new Ingredient { Id = Guid.NewGuid(), Code = "GV-01", Name = "[DEMO] Nước mắm", BaseUnitId = chai.Id }, new Ingredient { Id = Guid.NewGuid(), Code = "GV-02", Name = "[DEMO] Sa tế", BaseUnitId = lo.Id });
            foreach (int wave in new[] { 1, 2 })
            {
                var id = Guid.NewGuid();
                var tables = MasterImportSchema.Tables.Where(t => t.Wave == wave).Select(t => new { code = t.Code, rows = 1, db = 1 }).ToList();
                MasterImportLog.Add(db, id, MasterImportLog.Checked, 1, new { wave, initial = true, fileName = "a.xlsx", tables }, new DateTime(2026, 12, 26), InMemoryApiFactory.UserId);
                MasterImportLog.Add(db, id, MasterImportLog.Loaded, 2, new { wave, tables }, new DateTime(2026, 12, 26, 0, 1, 0), InMemoryApiFactory.UserId);
            }
            return Task.CompletedTask;
        });

        private static async Task<List<(string Rule, string Key, string Message)>> WarnsAsync(HttpClient c, Guid id)
            => [.. (await RowsAsync(c, id, "WARN")).Select(r => (r.GetProperty("rule").GetString()!, r.GetProperty("key").GetString()!, r.GetProperty("message").GetString()!))];

        [Fact]
        public async Task Ac4_portion_needs_a_reason_and_keeps_it_only_while_the_value_is_unchanged()
        {
            using var k = new MasterImportKit();
            using var c = k.Admin();
            await SeedCatalogAsync(k);
            var clean = await CheckAsync(c, new MasterImportBook().Wave3());
            Int(clean, "errorCount").Should().Be(0, string.Join("\n", await RowsAsync(c, Id(clean), "ERROR")));
            Int(clean, "warnCount").Should().Be(0, string.Join("\n", await WarnsAsync(c, Id(clean))));
            clean.GetProperty("canSubmit").GetBoolean().Should().BeTrue();

            // Sa tế 100 LO / 100 suất trong món nhiều dòng; cột "Bếp trưởng xác nhận" = Có không thay lý do.
            MasterImportBook Bad(int qty) => new MasterImportBook().Wave3().Set("16", 3, "Lượng tinh / 100 suất", qty).Set("16", 3, "Bếp trưởng xác nhận đúng", "Có");
            k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(1);
            var b = await CheckAsync(c, Bad(100));
            b.GetProperty("canSubmit").GetBoolean().Should().BeFalse();
            var w = (await WarnsAsync(c, Id(b))).Should().ContainSingle().Subject;
            w.Rule.Should().Be(MasterImportRule.PortionHigh);
            w.Message.Should().Contain("1 Lọ mỗi suất").And.Contain("0,2").And.Contain("10.000 Lọ");
            (await c.PostFormAsync("/api/MasterImport/Confirm", ("BatchId", Id(b)), ("Key", w.Key), ("Reason", "ok"))).Fail("5");
            (await c.PostFormAsync("/api/MasterImport/Confirm", ("BatchId", Id(b)), ("Key", "bịa"), ("Reason", "đã hỏi bếp"))).Fail("không còn");
            (await c.PostFormAsync("/api/MasterImport/Confirm", ("BatchId", Id(b)), ("Key", w.Key), ("Reason", "Bếp trưởng nấu 1 lọ một suất"))).Ok().GetProperty("canSubmit").GetBoolean().Should().BeTrue();
            (await RowsAsync(c, Id(b), "WARN")).Single().GetProperty("reasonByName").GetString().Should().Contain("test-admin");
            (await c.PostFormAsync("/api/MasterImport/Confirm", ("BatchId", Id(b)), ("Key", w.Key))).Ok().GetProperty("canSubmit").GetBoolean().Should().BeFalse("bỏ lý do");
            (await c.PostFormAsync("/api/MasterImport/Confirm", ("BatchId", Id(b)), ("Key", w.Key), ("Reason", "Bếp trưởng nấu 1 lọ một suất"))).Ok();

            k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(1);
            Int(await CheckAsync(c, Bad(100)), "warnOpenCount").Should().Be(0, "giá trị không đổi → giữ lý do");
            k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(1);
            Int(await CheckAsync(c, Bad(200)), "warnOpenCount").Should().Be(1, "giá trị đổi → hỏi lại");
            k.Factory.Clock.FixedNow = k.Factory.Clock.Now.AddMinutes(1);
            var blocked = await CheckAsync(c, Bad(10000));
            (await RowsAsync(c, Id(blocked), "ERROR")).Single().GetProperty("rule").GetString().Should().Be(MasterImportRule.PortionBlock, "mức chặn cũ vẫn chặn");
        }

        [Fact]
        public async Task Ac4_unit_that_cannot_convert_is_an_error_and_no_unit_is_created()
        {
            using var k = new MasterImportKit();
            using var c = k.Admin();
            await SeedCatalogAsync(k);
            int before = await k.Factory.QueryAsync(db => db.UnitMeasure.CountAsync());
            var b = await CheckAsync(c, new MasterImportBook().Wave3().Set("16", 0, "ĐVT", "CHAI").Set("13", 0, "ĐVT mua", "BAO50"));
            (await RowsAsync(c, Id(b), "ERROR")).Select(r => (r.GetProperty("table").GetString(), r.GetProperty("rule").GetString())).Should().BeEquivalentTo(new[] { ("16", MasterImportRule.UnitConvert), ("13", MasterImportRule.RefMissing) }.Select(x => ((string?)x.Item1, (string?)x.Item2)));
            (await k.Factory.QueryAsync(db => db.UnitMeasure.CountAsync())).Should().Be(before);
        }

        [Fact]
        public async Task Every_other_unusual_number_is_listed()
        {
            using var k = new MasterImportKit();
            using var c = k.Admin();
            await SeedCatalogAsync(k);
            var d = MasterImportBook.GoLive;
            var book = new MasterImportBook().Wave3()
                .Add("13", "NCC002", "MLOP5.4B", 2000, "KG", d.AddDays(-3), null, "Không")          // rẻ hơn 90 %
                .Set("13", 1, "Áp dụng từ", d.AddDays(4)).Set("13", 2, "Áp dụng từ", d)               // muộn; đúng ngày → chỉ ghi chú
                .Set("16", 0, "Hao hụt sơ chế (%)", 0.15)
                .Set("15", 1, "Tên món", "[DEMO]  khoai tây XÀO")
                .Add("20", "02/2026/HĐ", "KH001", null, d.AddDays(-1)).Add("21", "02/2026/HĐ", "Trưa", 30000)
                .Add("20", "03/2027/HĐ", "KH002", null, d.AddDays(5)).Add("21", "03/2027/HĐ", "Trưa", 30000);
            var b = await CheckAsync(c, book);
            Int(b, "errorCount").Should().Be(0, string.Join("\n", await RowsAsync(c, Id(b), "ERROR")));
            var warns = await WarnsAsync(c, Id(b));
            warns.Select(w => w.Rule).Should().BeEquivalentTo(MasterImportRule.PriceDeviation, MasterImportRule.PriceLate, MasterImportRule.WasteSmall, MasterImportRule.NameDuplicate, MasterImportRule.ContractMulti, MasterImportRule.ContractLate);
            warns.Single(w => w.Rule == MasterImportRule.PriceDeviation).Key.Should().NotContain("2000", "khóa vào nhật ký, không mang giá mua");
            warns.Single(w => w.Rule == MasterImportRule.PriceDeviation).Message.Should().Contain("Thấp hơn 90 %");
            b.GetProperty("listNote").EnumerateArray().Select(n => n.GetString()).Should().Contain(n => n!.Contains("bắt đầu đúng 28/12/2026"));
        }
    }
}

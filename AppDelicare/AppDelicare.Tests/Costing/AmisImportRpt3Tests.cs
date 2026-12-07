using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Costing
{
    /// <summary>
    /// RPT-3 (D-155): hộp thoại "Nhập sổ AMIS" – kiểm tệp trước khi nhập (không lưu), bảng 9 sổ của tháng, tệp mẫu đọc lại được,
    /// nhập lại = cập nhật / thêm theo (tháng, loại sổ) – không trùng; dòng trùng cũ được dọn; job Tạm tính cùng luật.
    /// Khóa theo tháng (sp_getapplock) chỉ chạy trên SQL Server – InMemory bỏ qua (DbLocks), 2 lần nhập song song không kiểm được ở đây.
    /// </summary>
    public class AmisImportRpt3Tests : IClassFixture<InMemoryApiFactory>
    {
        private readonly InMemoryApiFactory _factory;

        public AmisImportRpt3Tests(InMemoryApiFactory factory) => _factory = factory;

        private sealed record Row(string Du, decimal No, decimal Co, string Dg);

        /// <summary>Sổ chi tiết AMIS gộp nhiều TK (mỗi TK một đoạn "Tài khoản: …").</summary>
        private static byte[] Ledger(int month, int year, params (string Acc, Row[] Rows)[] sections)
        {
            using var wb = new XLWorkbook();
            var ws = wb.AddWorksheet("SỔ CHI TIẾT CÁC TÀI KHOẢN");
            ws.Cell(1, 1).Value = "SỔ CHI TIẾT CÁC TÀI KHOẢN";
            ws.Cell(2, 1).Value = $"Tài khoản: {sections[0].Acc}, Tháng {month} năm {year}";
            string[] head = ["Ngày hạch toán", "Ngày chứng từ", "Số chứng từ", "Diễn giải", "TK đối ứng", "Phát sinh Nợ", "Phát sinh Có"];
            for (int i = 0; i < head.Length; i++) ws.Cell(4, i + 1).Value = head[i];
            int n = 5;
            foreach (var (acc, rows) in sections)
            {
                ws.Cell(n++, 1).Value = "Tài khoản: " + acc;
                foreach (var r in rows)
                {
                    var d = new DateTime(year, month, 10);
                    ws.Cell(n, 1).Value = d; ws.Cell(n, 3).Value = "CT" + n; ws.Cell(n, 4).Value = r.Dg; ws.Cell(n, 5).Value = r.Du; ws.Cell(n, 6).Value = r.No; ws.Cell(n, 7).Value = r.Co;
                    n++;
                }
            }
            return Save(wb);
        }

        private static byte[] SoCai()
        {
            using var wb = new XLWorkbook();
            var ws = wb.AddWorksheet("Sheet1");
            ws.Cell(1, 1).Value = "SỔ CÁI";
            ws.Cell(2, 1).Value = "Tài khoản: 627, Tháng 8 năm 2035";
            string[] head = ["Ngày hạch toán", "Số chứng từ", "Diễn giải", "Số tiền Nợ", "Số tiền Có"];
            for (int i = 0; i < head.Length; i++) ws.Cell(4, i + 1).Value = head[i];
            return Save(wb);
        }

        private static byte[] Balance(string sheet = "B01-DN", decimal assets = 10_000_000)
        {
            using var wb = new XLWorkbook();
            var ws = wb.AddWorksheet(sheet);
            ws.Cell(2, 1).Value = "Tại ngày 31 tháng 8 năm 2035";
            ws.Cell(8, 1).Value = "Chỉ tiêu"; ws.Cell(8, 2).Value = "Mã số"; ws.Cell(8, 4).Value = "Số cuối kỳ"; ws.Cell(8, 5).Value = "Số đầu kỳ";
            ws.Cell(9, 2).Value = "280"; ws.Cell(9, 4).Value = assets; ws.Cell(9, 5).Value = 8_000_000;
            ws.Cell(10, 2).Value = "400"; ws.Cell(10, 4).Value = 4_000_000; ws.Cell(10, 5).Value = 2_000_000;
            return Save(wb);
        }

        private static byte[] Save(XLWorkbook wb)
        {
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        private static MultipartFormDataContent Form(string? month, IEnumerable<string>? pick, params (string Name, byte[] Bytes)[] files)
        {
            var f = new MultipartFormDataContent();
            if (month != null) f.Add(new StringContent(month), "month");
            foreach (string p in pick ?? []) f.Add(new StringContent(p), "pick");
            foreach (var (name, bytes) in files)
            {
                var c = new ByteArrayContent(bytes);
                c.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
                f.Add(c, "files", name);
            }
            return f;
        }

        private async Task<Guid> UserAsync(string code, bool import)
        {
            Guid u = Guid.NewGuid(), g = Guid.NewGuid();
            await _factory.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = u, UserName = "uat." + code.ToLowerInvariant(), IsActive = true, AccountType = "INTERNAL" });
                db.UserGroup.Add(new UserGroup { Id = g, Name = code, Code = code });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = u, UserGroupId = g });
                var menu = db.ObjectMenu.Local.FirstOrDefault(x => x.MetaLink == "#/dash-pl") ?? await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == "#/dash-pl");
                if (menu == null)
                {
                    menu = new ObjectMenu { Id = Guid.NewGuid(), Name = "dash-pl", MetaLink = "#/dash-pl", LevelShow = 2, OrderShow = 1, IsActive = true };
                    db.ObjectMenu.Add(menu);
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = g, ObjectMenuId = menu.Id, AllowAccess = true, AllowEdit = import, AllowImport = import });
            });
            return u;
        }

        private static async Task<JsonElement> Json(HttpResponseMessage r, int code = 200)
        {
            r.StatusCode.Should().Be(HttpStatusCode.OK);
            var j = JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
            j.GetProperty("responseCode").GetInt32().Should().Be(code, j.ToString());
            return j;
        }

        private static readonly (string, byte[]) Gop = ("SoChiTiet_T8_gop.xlsx", Ledger(8, 2035,
            ("511", [new("131", 0, 1_000_000, "suất ăn trưa"), new("911", 1_000_000, 0, "Kết chuyển")]),
            ("621", [new("152", 300_000, 0, "Thịt lợn"), new("152", 50_000, 0, "Hàng lạ")]),
            ("622", [new("334", 100_000, 0, "Lương")]),
            ("627", [new("331", 40_000, 0, "Tiền điện")]),
            ("641", [new("334", 60_000, 0, "Lương NV bán hàng")]),
            ("642", [new("112", 40_000, 0, "Phí ngân hàng")]),
            ("154", [new("621", 350_000, 0, "Tập hợp chi phí")])));

        [Fact]
        public async Task Check_files_reports_books_errors_other_month_and_duplicates_without_saving()
        {
            _factory.Clock.FixedNow = new DateTime(2035, 9, 5, 9, 0, 0);
            Guid acc = await UserAsync("FINACC-R3A", true);
            using var c = _factory.CreateAuthorizedClient(acc);
            var le627 = ("SoChiTiet_627.xlsx", Ledger(8, 2035, ("627", [new Row("331", 45_000, 0, "Tiền điện")])));
            var oct811 = ("SoChiTiet_811_T10.xlsx", Ledger(10, 2035, ("811", [new Row("111", 5_000, 0, "Phạt")])));
            var zero711 = ("SoChiTiet_711.xlsx", Ledger(8, 2035, ("711", [])));
            var files = new[] { Gop, le627, oct811, ("SoCai_627.xlsx", SoCai()), ("BCTC_T8.xlsx", Balance()), ("BCDKT_sai_sheet.xlsx", Balance("Sheet1")), ("hong.xlsx", "khong phai excel"u8.ToArray()), zero711 };
            int before = await _factory.QueryAsync(db => db.KpiMonthlySnapshot.CountAsync(k => k.SnapshotMonth == new DateTime(2035, 8, 1)));

            var d = (await Json(await c.PostAsync("/api/Dashboard/CheckAmisFiles", Form("2035-08", null, files)))).GetProperty("data");
            d.GetProperty("month").GetString().Should().Be("2035-08");
            var list = d.GetProperty("listFile").EnumerateArray().ToList();
            list.Should().HaveCount(8);
            JsonElement F(int i) => list[i];
            string? Err(int i) => F(i).GetProperty("error").ValueKind == JsonValueKind.String ? F(i).GetProperty("error").GetString() : null;

            F(0).GetProperty("kind").GetString().Should().Be("LEDGER");
            var gopBooks = F(0).GetProperty("listBook").EnumerateArray().ToDictionary(b => b.GetProperty("book").GetString()!, b => b);
            gopBooks.Keys.Should().BeEquivalentTo(["511", "621", "622", "627", "641", "642"], "tệp gộp ghim vào nhiều sổ, TK 154 bỏ qua");
            gopBooks["621"].GetProperty("rows").GetInt32().Should().Be(2);
            gopBooks["627"].GetProperty("duplicate").GetBoolean().Should().BeTrue("627 có ở tệp gộp và tệp lẻ");
            gopBooks["511"].GetProperty("duplicate").GetBoolean().Should().BeFalse();
            F(0).GetProperty("warnings").EnumerateArray().Select(w => w.GetString()).Should().Contain(w => w!.Contains("TK 154"));
            d.GetProperty("listDuplicate").EnumerateArray().Select(x => x.GetString()).Should().BeEquivalentTo(["627"]);

            Err(2).Should().Contain("tháng 10/2035").And.Contain("đổi tháng");
            F(2).GetProperty("suggestMonth").GetString().Should().Be("2035-10");
            Err(3).Should().Contain("TK đối ứng").And.Contain("Sổ cái");
            F(4).GetProperty("kind").GetString().Should().Be("B01");
            Err(4).Should().BeNull();
            Err(5).Should().Contain("B01-DN");
            F(6).GetProperty("kind").GetString().Should().Be("UNKNOWN");
            Err(6).Should().Contain("Không đọc được tệp");
            var b711 = F(7).GetProperty("listBook").EnumerateArray().Single();
            b711.GetProperty("book").GetString().Should().Be("711");
            b711.GetProperty("rows").GetInt32().Should().Be(0);
            b711.GetProperty("ok").GetBoolean().Should().BeTrue("tháng không phát sinh 711 vẫn nhập được (= 0)");
            d.GetProperty("validBooks").GetInt32().Should().Be(8, "6 TK của tệp gộp + B01 + 711");

            (await _factory.QueryAsync(db => db.KpiMonthlySnapshot.CountAsync(k => k.SnapshotMonth == new DateTime(2035, 8, 1)))).Should().Be(before, "kiểm tệp không lưu");

            // Nhập: không chọn tệp cho sổ trùng → 627 bỏ qua; chọn tệp lẻ (index 1) → nhập 627 từ tệp lẻ.
            var noPick = (await Json(await c.PostAsync("/api/Dashboard/ImportAmis", Form("2035-08", null, files)))).GetProperty("data");
            noPick.GetProperty("listResult").EnumerateArray().Should().Contain(r => r.GetProperty("book").GetString() == "627" && r.GetProperty("status").GetString() == "SKIPPED");
            noPick.GetProperty("metrics").TryGetProperty("COGS", out _).Should().BeFalse("chưa có 627 → chưa tính giá vốn");
            string[] pick = ["511:0", "621:0", "622:0", "627:1", "641:0", "642:0", "B01:4", "711:7"];
            var dd = (await Json(await c.PostAsync("/api/Dashboard/ImportAmis", Form("2035-08", pick, files)))).GetProperty("data");
            var res = dd.GetProperty("listResult").EnumerateArray().ToList();
            res.Where(r => r.GetProperty("status").GetString() == "IMPORTED").Select(r => r.GetProperty("book").GetString()).Should().BeEquivalentTo(["511", "621", "622", "627", "641", "642", "B01", "711"]);
            res.Should().Contain(r => r.GetProperty("fileName").GetString() == "SoCai_627.xlsx" && r.GetProperty("status").GetString() == "SKIPPED");
            res.Should().Contain(r => r.GetProperty("book").GetString() == "627" && r.GetProperty("fileName").GetString() == "SoChiTiet_T8_gop.xlsx" && r.GetProperty("status").GetString() == "SKIPPED");
            var m = dd.GetProperty("metrics");
            m.GetProperty("COGS").GetDecimal().Should().Be(495_000m, "621 350k + 622 100k + 627 lấy tệp lẻ 45k (không cộng 2 lần)");
            m.GetProperty("OTHER_INCOME").GetDecimal().Should().Be(0m);
            m.GetProperty("PROFIT_BEFORE_TAX").GetDecimal().Should().Be(1_000_000m - 495_000m - 100_000m);

            // Bảng 9 sổ: 7 / 7 bắt buộc, số dòng + tệp theo sổ, 811 chưa có.
            var bk = (await Json(await c.GetAsync("/api/Dashboard/GetAmisBooks?month=2035-08"))).GetProperty("data");
            bk.GetProperty("requiredDone").GetInt32().Should().Be(7);
            bk.GetProperty("requiredTotal").GetInt32().Should().Be(7);
            var rows = bk.GetProperty("listBook").EnumerateArray().ToDictionary(b => b.GetProperty("book").GetString()!, b => b);
            rows.Keys.Should().Equal("511", "621", "622", "627", "641", "642", "B01", "711", "811");
            rows["627"].GetProperty("status").GetString().Should().Be("IMPORTED");
            rows["627"].GetProperty("rows").GetInt32().Should().Be(1);
            rows["627"].GetProperty("file").GetString().Should().Be("SoChiTiet_627.xlsx");
            rows["621"].GetProperty("importedBy").GetString().Should().Be("uat.finacc-r3a");
            rows["811"].GetProperty("status").GetString().Should().Be("OPTIONAL");
            bk.GetProperty("unclassifiedRows").GetInt32().Should().BeGreaterThan(0);
            bk.GetProperty("exportSteps").GetArrayLength().Should().BeGreaterThan(0);
        }

        [Fact]
        public async Task Reimport_is_upsert_same_file_twice_changes_nothing_and_one_book_only_changes_its_figures()
        {
            _factory.Clock.FixedNow = new DateTime(2036, 9, 5, 9, 0, 0);
            Guid acc = await UserAsync("FINACC-R3B", true);
            using var c = _factory.CreateAuthorizedClient(acc);
            var m0 = new DateTime(2036, 8, 1);
            var gop = ("gop.xlsx", Ledger(8, 2036,
                ("511", [new Row("131", 0, 2_000_000, "suất ăn trưa")]), ("621", [new Row("152", 500_000, 0, "Thịt lợn")]), ("622", [new Row("334", 200_000, 0, "Lương")]),
                ("627", [new Row("331", 100_000, 0, "Tiền điện"), new Row("2141", 50_000, 0, "Khấu hao")]), ("641", [new Row("334", 80_000, 0, "Lương")]), ("642", [new Row("112", 20_000, 0, "Phí ngân hàng")])));
            // Dòng trùng cũ (lỗi trước RPT-3): 2 dòng hiệu lực cùng mã PL_AMIS_ACC_511.
            await _factory.SeedAsync(db =>
            {
                for (int i = 0; i < 2; i++)
                {
                    db.KpiMonthlySnapshot.Add(new KpiMonthlySnapshot { Id = Guid.NewGuid(), SnapshotMonth = m0, MetricCode = "PL_AMIS_ACC_511", MetricVersion = 1, MetricValue = 1 + i, CalculationVersion = "RPT-1.2", CalculatedAt = m0, CreatedDate = m0.AddDays(i), IsDeleted = false });
                }
                return Task.CompletedTask;
            });
            async Task<Dictionary<string, decimal>> Live() => await _factory.QueryAsync(async db =>
            {
                var rows = await db.KpiMonthlySnapshot.Where(k => k.SnapshotMonth == m0 && !k.IsDeleted && k.MetricCode!.StartsWith("PL_AMIS_")).Select(k => new { k.MetricCode, k.MetricValue }).ToListAsync();
                rows.GroupBy(r => r.MetricCode).Should().OnlyContain(g => g.Count() == 1, "mỗi mã chỉ tiêu đúng 1 dòng hiệu lực");
                return rows.ToDictionary(r => r.MetricCode!, r => r.MetricValue ?? 0);
            });

            await Json(await c.PostAsync("/api/Dashboard/ImportAmis", Form("2036-08", null, gop)));
            var first = await Live();
            first["PL_AMIS_ACC_511"].Should().Be(2_000_000m, "dòng trùng cũ được dọn, giữ 1 dòng và ghi đè");
            int count1 = await _factory.QueryAsync(db => db.KpiMonthlySnapshot.CountAsync(k => k.SnapshotMonth == m0 && !k.IsDeleted));

            await Json(await c.PostAsync("/api/Dashboard/ImportAmis", Form("2036-08", null, gop)));
            (await Live()).Should().BeEquivalentTo(first, "nhập lại y hệt → số không đổi");
            (await _factory.QueryAsync(db => db.KpiMonthlySnapshot.CountAsync(k => k.SnapshotMonth == m0 && !k.IsDeleted))).Should().Be(count1, "số dòng không đổi");

            // Nhập lại riêng TK 627 với số mới → chỉ 627 + chỉ tiêu suy ra đổi.
            await Json(await c.PostAsync("/api/Dashboard/ImportAmis", Form("2036-08", null, ("627.xlsx", Ledger(8, 2036, ("627", [new Row("331", 300_000, 0, "Tiền điện")]))))));
            var after = await Live();
            var changed = after.Keys.Union(first.Keys).Where(k => after.GetValueOrDefault(k, -1) != first.GetValueOrDefault(k, -1)).OrderBy(k => k).ToList();
            string[] derived = ["PL_AMIS_COGS", "PL_AMIS_GROSS_PROFIT", "PL_AMIS_NET_OPERATING", "PL_AMIS_PROFIT_BEFORE_TAX"];
            changed.Should().OnlyContain(k => k == "PL_AMIS_ACC_627" || k.StartsWith("PL_AMIS_I627_") || derived.Contains(k), "chỉ 627 + chỉ tiêu suy ra đổi, TK khác giữ nguyên");
            changed.Should().Contain(["PL_AMIS_ACC_627", "PL_AMIS_COGS", "PL_AMIS_PROFIT_BEFORE_TAX"]);
            after["PL_AMIS_ACC_627"].Should().Be(300_000m);
            first.Keys.Where(k => k.StartsWith("PL_AMIS_I627_") && !after.ContainsKey(k)).Should().NotBeEmpty("khoản mục 627 không còn trong lần nhập mới (khấu hao) → xóa mềm");
            after["PL_AMIS_ACC_621"].Should().Be(first["PL_AMIS_ACC_621"]);

            // Bảng 9 sổ: 627 lần mới nhất 1 dòng từ 627.xlsx, 511 giữ lần trước.
            var bk = (await Json(await c.GetAsync("/api/Dashboard/GetAmisBooks?month=2036-08"))).GetProperty("data").GetProperty("listBook").EnumerateArray().ToDictionary(b => b.GetProperty("book").GetString()!, b => b);
            bk["627"].GetProperty("file").GetString().Should().Be("627.xlsx");
            bk["627"].GetProperty("rows").GetInt32().Should().Be(1);
            bk["511"].GetProperty("file").GetString().Should().Be("gop.xlsx");
            bk["B01"].GetProperty("status").GetString().Should().Be("MISSING");
        }

        [Fact]
        public async Task Estimate_snapshot_uses_same_upsert_rule_and_cleans_duplicates()
        {
            _factory.Clock.FixedNow = new DateTime(2037, 9, 5, 9, 0, 0);
            var m0 = new DateTime(2037, 8, 1);
            await _factory.SeedAsync(db =>
            {
                for (int i = 0; i < 3; i++)
                {
                    db.KpiMonthlySnapshot.Add(new KpiMonthlySnapshot { Id = Guid.NewGuid(), SnapshotMonth = m0, MetricCode = "PL_EST_REVENUE", MetricVersion = 1, MetricValue = 5, CalculationVersion = "RPT-1.2", CalculatedAt = m0, CreatedDate = m0.AddDays(i), IsDeleted = i == 2 });
                }
                return Task.CompletedTask;
            });
            await RunJobAsync(m0);
            await RunJobAsync(m0);
            async Task RunJobAsync(DateTime m)
            {
                using var scope = _factory.Services.CreateScope();
                using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
                {
                    await scope.ServiceProvider.GetRequiredService<IAmisPlService>().SnapshotEstimateAsync(m);
                }
            }
            var live = await _factory.QueryAsync(db => db.KpiMonthlySnapshot.Where(k => k.SnapshotMonth == m0 && !k.IsDeleted && k.MetricCode!.StartsWith("PL_EST_")).Select(k => k.MetricCode).ToListAsync());
            live.Should().OnlyHaveUniqueItems("job Tạm tính: mỗi mã 1 dòng hiệu lực, chạy lại không sinh thêm");
            live.Count(x => x == "PL_EST_REVENUE").Should().BeLessThanOrEqualTo(1);
        }

        [Fact]
        public async Task Templates_read_back_by_the_same_reader_and_permissions_hold()
        {
            _factory.Clock.FixedNow = new DateTime(2038, 9, 5, 9, 0, 0);
            Guid acc = await UserAsync("FINACC-R3D", true), viewer = await UserAsync("CEO-R3D", false);
            using var c = _factory.CreateAuthorizedClient(acc);
            var led = await c.GetAsync("/api/Dashboard/GetAmisTemplate?kind=LEDGER&month=2038-08");
            led.StatusCode.Should().Be(HttpStatusCode.OK);
            led.Content.Headers.ContentType!.MediaType.Should().Contain("spreadsheetml");
            byte[] lb = await led.Content.ReadAsByteArrayAsync();
            byte[] bb = await (await c.GetAsync("/api/Dashboard/GetAmisTemplate?kind=B01&month=2038-08")).Content.ReadAsByteArrayAsync();
            using (var wb = new XLWorkbook(new MemoryStream(lb)))
            {
                wb.Worksheets.First().CellsUsed().Where(x => x.GetString().Contains("Diễn giải") || x.GetString().StartsWith("[MẪU]")).Should().NotBeEmpty();
            }

            var d = (await Json(await c.PostAsync("/api/Dashboard/CheckAmisFiles", Form("2038-08", null, ("Mau_So_chi_tiet.xlsx", lb), ("Mau_B01-DN.xlsx", bb))))).GetProperty("data");
            var f = d.GetProperty("listFile").EnumerateArray().ToList();
            f[0].GetProperty("kind").GetString().Should().Be("LEDGER");
            f[0].GetProperty("listBook").EnumerateArray().Select(b => (b.GetProperty("book").GetString(), b.GetProperty("rows").GetInt32(), b.GetProperty("ok").GetBoolean()))
                .Should().BeEquivalentTo(new[] { ("627", 3, true), ("642", 2, true) });
            f[1].GetProperty("kind").GetString().Should().Be("B01");
            f[1].GetProperty("listBook").EnumerateArray().Single().GetProperty("ok").GetBoolean().Should().BeTrue();
            var imp = (await Json(await c.PostAsync("/api/Dashboard/ImportAmis", Form("2038-08", null, ("Mau_So_chi_tiet.xlsx", lb), ("Mau_B01-DN.xlsx", bb))))).GetProperty("data");
            imp.GetProperty("listResult").EnumerateArray().Where(r => r.GetProperty("status").GetString() == "IMPORTED").Select(r => r.GetProperty("book").GetString())
                .Should().BeEquivalentTo(["627", "642", "B01"]);
            imp.GetProperty("metrics").GetProperty("TOTAL_ASSETS_END").GetDecimal().Should().Be(2_000_000_000m);

            using var v = _factory.CreateAuthorizedClient(viewer);
            (await v.PostAsync("/api/Dashboard/CheckAmisFiles", Form("2038-08", null, ("a.xlsx", lb)))).StatusCode.Should().Be(HttpStatusCode.Forbidden, "kiểm tệp = quyền Nhập");
            (await v.GetAsync("/api/Dashboard/GetAmisBooks?month=2038-08")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await v.GetAsync("/api/Dashboard/GetAmisTemplate?kind=B01")).StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }
}

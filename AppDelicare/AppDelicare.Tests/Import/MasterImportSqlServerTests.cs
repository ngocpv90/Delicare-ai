using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using Autofac;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit.Abstractions;
using static AppDelicare.Tests.Import.MasterImportKit;

namespace AppDelicare.Tests.Import
{
    /// <summary>
    /// NAP-1: nạp trên SQL Server thật (AC 1, 2, 6, 8, 11) – giao dịch, hoàn tác, khóa hai người cùng duyệt là phần InMemory không chứng minh được.
    /// Test GHI dữ liệu nên chỉ chạy khi có biến môi trường <c>NAP1_SQL_DB</c> (chuỗi kết nối tới DB trống dựng bằng Deploy-Database.ps1); mỗi ca cần một DB trống mới.
    /// </summary>
    public sealed class MasterImportSqlServerTests(ITestOutputHelper output)
    {
        /// <summary>Giả lập lỗi giữa lúc ghi: bộ ghi của bảng <see cref="FailTable"/> ghi xong rồi mới hỏng.</summary>
        private static string? FailTable;

        private sealed class FailingWriter(IMasterImportWriter inner) : IMasterImportWriter
        {
            public string Table => inner.Table;
            public int Order => inner.Order;
            public async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
            {
                string? error = await inner.WriteAsync(context, rows);
                return Table == FailTable ? throw new InvalidOperationException("[TEST] lỗi giữa lúc ghi") : error;
            }
        }

        private sealed class SqlKit : ApiFactory
        {
            public static string? Db => Environment.GetEnvironmentVariable("NAP1_SQL_DB");
            public string Root { get; } = Path.Combine(Path.GetTempPath(), "dc-nap-" + Guid.NewGuid().ToString("N"));
            public TestClock Clock { get; } = new() { FixedNow = new DateTime(2026, 12, 27, 9, 0, 0) };

            protected override Dictionary<string, string?>? ExtraSettings => new()
            {
                ["ConnectionStrings:MainConnectionString"] = Db, ["DocumentStorage:RootPath"] = Root, ["MasterImport:InitialLoadEnabled"] = "true", ["BusinessRules:Prep:Mode"] = "FULL",
                ["Jwt:SigningKey"] = InMemoryApiFactory.SigningKey, ["JwtIssuerOptions:Issuer"] = InMemoryApiFactory.Issuer, ["JwtIssuerOptions:Audience"] = InMemoryApiFactory.Audience,
            };

            protected override void ConfigureWebHost(IWebHostBuilder builder)
            {
                builder.UseEnvironment("Development");
                base.ConfigureWebHost(builder);
                builder.ConfigureTestServices(s => { s.RemoveAll<IClock>(); s.AddSingleton<IClock>(Clock); });
            }

            protected override Microsoft.Extensions.Hosting.IHost CreateHost(Microsoft.Extensions.Hosting.IHostBuilder builder)
            {
                builder.ConfigureContainer<ContainerBuilder>((_, cb) => cb.RegisterDecorator<FailingWriter, IMasterImportWriter>());
                return base.CreateHost(builder);
            }

            public async Task<T> QueryAsync<T>(Func<DatabaseContext, Task<T>> query)
            {
                using var scope = Services.CreateScope();
                return await query(scope.ServiceProvider.GetRequiredService<DatabaseContext>());
            }

            /// <summary>Tài khoản thường, quyền lấy từ đúng ma trận quyền đã seed (nhóm nào có quyền ở <paramref name="link"/>).</summary>
            public async Task<HttpClient> UserAsync(string name, string link)
            {
                using var scope = Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
                var admin = await db.User.Where(u => u.UserName == "admin").Select(u => u.Id).SingleAsync();
                var group = await (from r in db.UserRole join m in db.ObjectMenu on r.ObjectMenuId equals m.Id where m.MetaLink == link && r.AllowAccess == true && (r.AllowImport == true || r.AllowEdit == true) select r.UserGroupId).FirstAsync();
                var id = Guid.NewGuid();
                using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(admin)))
                {
                    db.User.Add(new User { Id = id, UserName = name, IsActive = true, IsAdmin = false, CreatedBy = admin, CreatedDate = Clock.Now });
                    db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = id, UserGroupId = group, CreatedBy = admin, CreatedDate = Clock.Now });
                    await db.SaveChangesAsync();
                }
                var c = CreateClient();
                c.Timeout = TimeSpan.FromMinutes(10);
                c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", InMemoryApiFactory.CreateToken(id));
                return c;
            }

            /// <summary>Số dòng của MỌI bảng dbo.</summary>
            public Task<Dictionary<string, long>> CountsAsync() => QueryAsync(async db =>
            {
                var rows = await db.Database.SqlQueryRaw<TableCount>("SELECT t.name AS Name, SUM(p.row_count) AS Rows FROM sys.tables t JOIN sys.dm_db_partition_stats p ON p.object_id = t.object_id AND p.index_id IN (0, 1) GROUP BY t.name").ToListAsync();
                return rows.ToDictionary(r => r.Name, r => r.Rows);
            });

            public void Tick() => Clock.FixedNow = Clock.Now.AddMinutes(1);

            public override async ValueTask DisposeAsync()
            {
                await base.DisposeAsync();
                if (Directory.Exists(Root)) Directory.Delete(Root, true);
            }
        }

        private sealed class TableCount { public string Name { get; set; } = ""; public long Rows { get; set; } }

        /// <summary>Nhật ký, tệp, yêu cầu duyệt được phép tăng; mọi bảng nghiệp vụ phải y nguyên.</summary>
        private static readonly string[] Traces = ["AuditChange", "DocumentFile", "ApprovalRequest", "ApprovalDecision", "ApprovalStep", "ApprovalItem", "OutboundMessage"];

        private static string Diff(Dictionary<string, long> before, Dictionary<string, long> after)
            => string.Join(", ", after.Where(a => !Traces.Contains(a.Key) && a.Value != before.GetValueOrDefault(a.Key)).Select(a => $"{a.Key} {before.GetValueOrDefault(a.Key)}→{a.Value}"));

        private static async Task<SqlKit> StartAsync()
        {
            FailTable = null;
            Skip.If(string.IsNullOrWhiteSpace(SqlKit.Db), "Chưa đặt NAP1_SQL_DB (DB trống riêng cho test nạp).");
            var k = new SqlKit();
            Skip.If(await k.QueryAsync(db => db.Supplier.AnyAsync()), "DB của NAP1_SQL_DB không trống.");
            return k;
        }

        private static async Task<Guid> UploadCleanAsync(SqlKit k, HttpClient c, MasterImportBook book)
        {
            k.Tick();
            var b = await CheckAsync(c, book);
            Int(b, "errorCount").Should().Be(0, string.Join("\n", (await RowsAsync(c, Id(b), "ERROR")).Take(5)));
            foreach (var w in await RowsAsync(c, Id(b), "WARN"))
            {
                (await c.PostFormAsync("/api/MasterImport/Confirm", ("BatchId", Id(b)), ("Key", w.GetProperty("key").GetString()!), ("Reason", "[DEMO] đã hỏi bộ phận"))).Ok();
            }
            k.Tick();
            return Id(b);
        }

        private static Task<LegacyResult> Do(HttpClient c, string action, Guid id) => c.PostFormAsync("/api/MasterImport/" + action, ("BatchId", id), ("BackedUp", true));

        private static async Task LoadedAsync(Task<LegacyResult> call)
        {
            var r = await call;
            r.Ok().GetProperty("loaded").GetBoolean().Should().BeTrue(r.Message);
        }

        private static async Task<string> StatusAsync(HttpClient c, Guid id) => (await c.GetResultAsync($"/api/MasterImport/GetBatch?batchId={id}")).Ok().GetProperty("status").GetString()!;

        /// <summary>Xuất tệp mẫu [DEMO] đủ 23 bảng để bấm thử màn Nhập dữ liệu gốc: đặt <c>NAP1_BOOK_OUT</c> = đường dẫn .xlsx rồi chạy riêng ca này.</summary>
        [SkippableFact]
        public async Task Write_demo_book_when_asked()
        {
            string? path = Environment.GetEnvironmentVariable("NAP1_BOOK_OUT");
            Skip.If(string.IsNullOrWhiteSpace(path), "Chưa đặt NAP1_BOOK_OUT.");
            await File.WriteAllBytesAsync(path!, new MasterImportBook().All().Bytes());
        }

        [SkippableFact]
        public async Task Waves_roll_back_on_failure_load_once_and_reload_changes_nothing()
        {
            await using var k = await StartAsync();
            using var it = await k.UserAsync("nap.it", "#/sys-import");
            using var coo = await k.UserAsync("nap.coo", "#/wf-inbox?type=sys-import");
            using var coo2 = await k.UserAsync("nap.coo2", "#/wf-inbox?type=sys-import");

            Forbidden(await UploadAsync(coo, new MasterImportBook().Wave1().Bytes())); // người duyệt xem được màn nhưng không tải tệp lên
            // Đợt 1, 2: bảng cuối ghi xong thì hỏng → không còn dòng nào; bấm nạp lại → được.
            foreach (var (book, last) in new[] { (new MasterImportBook().Wave1(), "11"), (new MasterImportBook().Wave2(), "14") })
            {
                var id = await UploadCleanAsync(k, it, book);
                var before = await k.CountsAsync();
                FailTable = last;
                (await Do(it, "Load", id)).Ok().GetProperty("loaded").GetBoolean().Should().BeFalse();
                FailTable = null;
                Diff(before, await k.CountsAsync()).Should().BeEmpty("lỗi giữa lúc ghi phải hoàn tác hết");
                (await StatusAsync(it, id)).Should().Be("RECHECK");
                k.Tick();
                await LoadedAsync(Do(it, "Load", id));
            }

            // Đợt 3: gửi duyệt có ghi thử – không để lại gì. Quy tắc hỏng lúc ghi thử → chưa gửi.
            var wave3 = await UploadCleanAsync(k, it, new MasterImportBook().Wave3());
            var clean = await k.CountsAsync();
            FailTable = "20";
            (await Do(it, "Submit", wave3)).Fail("ghi thử");
            FailTable = null;
            Diff(clean, await k.CountsAsync()).Should().BeEmpty();
            k.Tick();
            (await Do(it, "Submit", wave3)).Ok();
            Diff(clean, await k.CountsAsync()).Should().BeEmpty("ghi thử phải hoàn tác hết");
            await k.QueryAsync(async db =>
            {
                (await db.ApprovalRequest.Where(a => a.RequestStatus == "Pending").Select(a => a.BusinessType).OrderBy(t => t).ToListAsync()).Should().Equal(["MASTER_IMPORT", "USER_ACCOUNT_CREATE", "USER_ACCOUNT_CREATE"], "ghi thử không để lại yêu cầu duyệt của hợp đồng");
                (await db.OutboundMessage.CountAsync()).Should().Be(2, "mỗi người duyệt đúng một tin");
                return 0;
            });

            // Duyệt mà hỏng ở bảng hợp đồng → 0 dòng, yêu cầu duyệt đóng, người nhập gửi lại được.
            k.Tick();
            FailTable = "20";
            (await Do(coo, "Approve", wave3)).Ok().GetProperty("loaded").GetBoolean().Should().BeFalse();
            FailTable = null;
            Diff(clean, await k.CountsAsync()).Should().BeEmpty("lỗi giữa lúc ghi phải hoàn tác hết");
            (await StatusAsync(it, wave3)).Should().Be("RECHECK");
            (await k.QueryAsync(db => db.ApprovalRequest.Where(a => a.BusinessId == wave3).Select(a => a.RequestStatus).ToListAsync())).Should().Equal("Rejected");
            k.Tick();
            (await Do(it, "Submit", wave3)).Ok();

            // Hai người cùng duyệt, một người bấm hai lần → ghi đúng một lần.
            k.Tick();
            var results = await Task.WhenAll(Do(coo, "Approve", wave3), Do(coo2, "Approve", wave3), Do(coo, "Approve", wave3));
            results.Count(r => r.Code == 200 && r.Data.GetProperty("loaded").GetBoolean()).Should().Be(1, string.Join(" | ", results.Select(r => r.Message)));
            results.Where(r => r.Code != 200).Should().HaveCount(2);
            (await StatusAsync(it, wave3)).Should().Be("LOADED");
            await k.QueryAsync(async db =>
            {
                (await db.Contract.Select(c => c.Status).ToListAsync()).Should().Equal("Active");
                (await db.ContractMeal.CountAsync()).Should().Be(2);
                (await db.Recipe.Select(r => r.Status + r.VersionNo).ToListAsync()).Should().Equal("Locked1", "Locked1");
                (await db.RecipeLine.CountAsync()).Should().Be(4);
                (await db.SupplierMaterial.CountAsync()).Should().Be(3);
                (await db.Customer.Select(c => c.Code).OrderBy(c => c).ToListAsync()).Should().Equal("KH001", "KH002");
                (await db.ApprovalRequest.CountAsync(a => a.BusinessId == wave3 && a.RequestStatus == "Approved")).Should().Be(1);
                return 0;
            });

            // AC 1: nạp lại cả ba tệp → 0 thêm, 0 sửa.
            foreach (var book in new[] { new MasterImportBook().Wave1(), new MasterImportBook().Wave2(), new MasterImportBook().Wave3() })
            {
                k.Tick();
                var b = await CheckAsync(it, book);
                (Int(b, "errorCount"), Int(b, "addCount"), Int(b, "editCount")).Should().Be((0, 0, 0), string.Join("\n", (await RowsAsync(it, Id(b), "EDIT")).Concat(await RowsAsync(it, Id(b), "ERROR")).Concat(await RowsAsync(it, Id(b), "ADD"))));
            }

            // Đợt 4 (AC 1, 9): lô hết hạn trước ngày chạy bị chặn; lỗi ở bảng khay hoàn tác cả tồn; nạp xong giá trị tồn = tổng tệp; nạp lần hai bị chặn.
            var stale = await CheckAsync(it, new MasterImportBook().Wave4().Set("22", 0, "Hạn dùng", MasterImportBook.GoLive.AddDays(-1)));
            Int(stale, "errorCount").Should().Be(1);
            var wave4 = await UploadCleanAsync(k, it, new MasterImportBook().Wave4());
            (await Do(it, "Submit", wave4)).Ok();
            var empty = await k.CountsAsync();
            k.Tick();
            FailTable = "23";
            (await Do(coo, "Approve", wave4)).Ok().GetProperty("loaded").GetBoolean().Should().BeFalse();
            FailTable = null;
            Diff(empty, await k.CountsAsync()).Should().BeEmpty();
            k.Tick();
            (await Do(it, "Submit", wave4)).Ok();
            k.Tick();
            var four = await Do(coo, "Approve", wave4);
            four.Ok().GetProperty("loaded").GetBoolean().Should().BeTrue(four.Message);
            four.Data.GetProperty("listTable").EnumerateArray().Select(t => t.GetProperty("fileRows").GetInt32() - t.GetProperty("dbRows").GetInt32()).Should().Equal(0, 0);
            (await k.QueryAsync(db => db.InventoryTransaction.SumAsync(t => t.QuantityIn * t.UnitCost))).Should().Be(50 * 20000m + 48 * 30000m);
            k.Tick();
            (await LegacyResult.ReadAsync(await UploadAsync(it, new MasterImportBook().Wave4().Bytes()))).Fail("cộng dồn nên bị chặn");
            foreach (var row in (await it.GetResultAsync("/api/MasterImport/GetReconcile")).Ok().EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Array).SelectMany(p => p.Value.EnumerateArray())) output.WriteLine(row.ToString());

            // AC 6: đơn mua cho ngày 28/12 lấy được giá đã nạp, số đặt theo chai và theo thùng.
            using var admin = k.CreateClient();
            var adminId = await k.QueryAsync(db => db.User.Where(u => u.UserName == "admin").Select(u => u.Id).SingleAsync());
            admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", InMemoryApiFactory.CreateToken(adminId));
            var (sauce, supplier, bottle) = await k.QueryAsync(async db => (await db.Ingredient.SingleAsync(x => x.Code == "GV-01"), await db.Supplier.SingleAsync(x => x.Code == "NCC002"), await db.UnitMeasure.SingleAsync(x => x.Code == "CHAI")));
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", new
            {
                source = "HAND", reason = "[DEMO] đơn mua ngày đầu", note = "[DEMO]",
                listLine = new[] { new { ingredientId = sauce.Id, requiredDate = MasterImportBook.GoLive.ToString("yyyy-MM-dd"), quantity = 48m, unitId = bottle.Id, supplierId = supplier.Id } },
            }))).Ok();
            await k.QueryAsync(async db =>
            {
                var line = await db.PurchaseOrderLine.SingleAsync(l => l.IngredientId == sauce.Id);
                var unit = await db.UnitMeasure.SingleAsync(u => u.Id == line.UnitId);
                output.WriteLine($"Đơn mua: {line.Quantity} {unit.Code} × {line.UnitPrice}");
                (line.Quantity * line.UnitPrice).Should().Be(48 * 30000m);
                return 0;
            });
        }

        /// <summary>AC 11: 4.000 dòng công thức + 1.500 dòng giá, kiểm + gửi + duyệt trên SQL Server.</summary>
        [SkippableFact]
        public async Task Large_wave_3_is_measured_on_sql_server()
        {
            await using var k = await StartAsync();
            using var it = await k.UserAsync("nap.it", "#/sys-import");
            using var coo = await k.UserAsync("nap.coo", "#/wf-inbox?type=sys-import");
            await LoadedAsync(Do(it, "Load", await UploadCleanAsync(k, it, new MasterImportBook().Wave1())));
            var two = new MasterImportBook().Wave2();
            for (int i = 0; i < 750; i++) two.Add("12", $"NL{i:000}", $"[DEMO] Nguyên liệu {i}", "[DEMO] Rau củ", "KG", "Mát", i % 3 == 0 ? "Có" : "Không", i % 3 == 0 ? 10 : null, "Có", 7);
            var sw = Stopwatch.StartNew();
            var id2 = await UploadCleanAsync(k, it, two);
            Lap("Đợt 2 kiểm tra");
            await LoadedAsync(Do(it, "Load", id2));
            Lap("Đợt 2 nạp (750 nguyên liệu)");

            var book = new MasterImportBook().Wave3().Remove("13").Remove("15").Remove("16");
            for (int i = 0; i < 500; i++) book.Add("15", $"M{i:000}", $"[DEMO] Món {i}", "[DEMO] Món chính", 120);
            for (int i = 0; i < 4000; i++) book.Add("16", $"M{i / 8:000}", $"NL{i % 750:000}", 5, "KG", i % 750 % 3 == 0 ? 10 : null, 0);
            for (int i = 0; i < 1500; i++) book.Add("13", i < 750 ? "NCC001" : "NCC002", $"NL{i % 750:000}", 20000, "KG", MasterImportBook.GoLive.AddDays(-3), null, i < 750 ? "Có" : "Không");
            sw.Restart();
            var id = await UploadCleanAsync(k, it, book);
            Lap("Đợt 3 kiểm tra").Should().BeLessThan(60);
            (await Do(it, "Submit", id)).Ok();
            Lap("Đợt 3 gửi duyệt (có ghi thử)");
            await LoadedAsync(Do(coo, "Approve", id));
            Lap("Đợt 3 duyệt + nạp");
            (await k.QueryAsync(db => db.RecipeLine.CountAsync())).Should().Be(4000);
            (await k.QueryAsync(db => db.SupplierMaterial.CountAsync())).Should().Be(1500);

            double Lap(string name)
            {
                double s = sw.Elapsed.TotalSeconds;
                output.WriteLine($"{name}: {s:0.0} giây");
                sw.Restart();
                return s;
            }
        }
    }
}

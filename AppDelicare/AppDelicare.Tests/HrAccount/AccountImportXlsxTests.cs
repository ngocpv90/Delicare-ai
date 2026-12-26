using System.Net;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.HrAccount
{
    /// <summary>
    /// ACC-XLSX-1 (anh giao 25/12/2026): tạo nhiều tài khoản từ Excel – tệp mẫu 3 sheet (Tài khoản · Danh sách quyền 2 cột Mã quyền / Tên quyền · Nhân viên chưa có tài khoản),
    /// tải lên kiểm từng dòng (mã nhân viên, trùng dòng, tên đăng nhập đã có, mã quyền không có / nhóm hệ thống), có dòng lỗi → không tạo tài khoản nào;
    /// đúng hết → tạo cả tệp, gán nhóm theo mã quyền của từng dòng. Chỉ người có quyền Thêm ở màn Tài khoản.
    /// </summary>
    public class AccountImportXlsxTests
    {
        private sealed class World(InMemoryApiFactory f) : HrAccountTestBase(f)
        {
            public Task<Guid> User(string userName, string[]? screens = null) => UserAsync(userName, screens);

            public async Task<Guid> Emp(string code, string fullName)
            {
                Guid id = await EmployeeAsync(code);
                await _factory.SeedAsync(async db => (await db.Employee.SingleAsync(x => x.Id == id)).FullName = fullName);
                return id;
            }

            public InMemoryApiFactory F => _factory;
        }

        private static async Task<World> SetupAsync()
        {
            var f = new InMemoryApiFactory();
            var w = new World(f);
            await f.SeedAsync(db =>
            {
                db.UserGroup.Add(new UserGroup { Id = Guid.NewGuid(), Code = "OPS-WH", Name = "Kho", GroupBlock = "OPS" });
                db.UserGroup.Add(new UserGroup { Id = Guid.NewGuid(), Code = "FIN-ACC", Name = "Kế toán", GroupBlock = "FIN" });
                db.UserGroup.Add(new UserGroup { Id = Guid.NewGuid(), Code = "AGENT_X", Name = "Hệ thống X", GroupBlock = UserGroupBlocks.System });
                db.UserGroup.Add(new UserGroup { Id = Guid.NewGuid(), Code = "17", Name = "Nhóm cũ", GroupBlock = UserGroupBlocks.Legacy });
                return Task.CompletedTask;
            });
            return w;
        }

        private static async Task<byte[]> TemplateAsync(HttpClient c)
        {
            var res = await c.GetAsync("/api/User/GetAccountTemplate");
            res.StatusCode.Should().Be(HttpStatusCode.OK);
            res.Content.Headers.ContentType!.MediaType.Should().Contain("spreadsheetml");
            return await res.Content.ReadAsByteArrayAsync();
        }

        /// <summary>Điền sheet "Tài khoản" từ dòng 4 (bỏ qua null = dòng trống).</summary>
        private static byte[] Fill(byte[] template, params (string? Code, string? Name, string? User, string? Groups)?[] rows)
        {
            using var wb = new XLWorkbook(new MemoryStream(template));
            var ws = wb.Worksheet("Tài khoản");
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] is not { } r)
                {
                    continue;
                }
                ws.Cell(4 + i, 1).SetValue(r.Code ?? string.Empty);
                ws.Cell(4 + i, 2).SetValue(r.Name ?? string.Empty);
                ws.Cell(4 + i, 3).SetValue(r.User ?? string.Empty);
                ws.Cell(4 + i, 4).SetValue(r.Groups ?? string.Empty);
            }
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        private static async Task<LegacyResult> UploadAsync(HttpClient c, byte[] file, bool create)
        {
            using var form = new MultipartFormDataContent { { new ByteArrayContent(file), "file", "tai-khoan.xlsx" }, { new StringContent(create ? "true" : "false"), "create" } };
            return await LegacyResult.ReadAsync(await c.PostAsync("/api/User/ImportAccounts", form));
        }

        [Fact]
        public async Task Template_has_account_sheet_group_list_with_code_and_name_and_employees_without_account()
        {
            var w = await SetupAsync();
            using var _ = w.F;
            using var it = w.F.CreateAuthorizedClient(await w.User("it.xlsx1", ["#/adm-user"]));
            Guid a = await w.Emp("NV-601", "Phạm Văn Ngọc");
            Guid b = await w.Emp("NV-602", "Lê Thị Hoa");
            (await LegacyResult.ReadAsync(await it.PostAsync("/api/User/CreateForEmployee", System.Net.Http.Json.JsonContent.Create(new { employeeId = b, groups = "OPS-WH" })))).Ok();

            using var wb = new XLWorkbook(new MemoryStream(await TemplateAsync(it)));
            wb.Worksheets.Select(s => s.Name).Should().Equal("Tài khoản", "Danh sách quyền", "Nhân viên chưa có tài khoản");
            var acc = wb.Worksheet("Tài khoản");
            Enumerable.Range(1, 4).Select(c => acc.Cell(3, c).GetString()).Should().Equal("Mã nhân viên", "Họ tên", "Tên đăng nhập", "Mã quyền");
            acc.DataValidations.Should().NotBeEmpty("Mã nhân viên / Mã quyền có danh sách chọn");

            var grp = wb.Worksheet("Danh sách quyền");
            grp.Cell(1, 1).GetString().Should().Be("Mã quyền");
            grp.Cell(1, 2).GetString().Should().Be("Tên quyền");
            grp.LastColumnUsed()!.ColumnNumber().Should().Be(2, "đúng 2 cột");
            var codes = grp.RowsUsed().Skip(1).Select(r => r.Cell(1).GetString()).ToList();
            codes.Should().Contain(["OPS-WH", "FIN-ACC"]);
            codes.Should().NotContain("AGENT_X", "nhóm hệ thống không cấp cho nhân viên").And.NotContain("17", "nhóm cũ ẩn");
            grp.RowsUsed().Skip(1).Single(r => r.Cell(1).GetString() == "FIN-ACC").Cell(2).GetString().Should().Be("Kế toán");

            var emp = wb.Worksheet("Nhân viên chưa có tài khoản").RowsUsed().Skip(1).ToList();
            emp.Should().Contain(r => r.Cell(1).GetString() == "NV-601" && r.Cell(4).GetString() == "ngocpv", "kèm tên đăng nhập gợi ý");
            emp.Should().NotContain(r => r.Cell(1).GetString() == "NV-602", "đã có tài khoản");
        }

        [Fact]
        public async Task Upload_checks_every_row_creates_nothing_while_any_row_is_wrong_then_creates_all_with_row_groups()
        {
            var w = await SetupAsync();
            using var _ = w.F;
            using var it = w.F.CreateAuthorizedClient(await w.User("it.xlsx2", ["#/adm-user"]));
            await w.Emp("NV-701", "Phạm Văn Ngọc");
            await w.Emp("NV-702", "Nguyễn Thị Thu Hà");
            await w.Emp("NV-703", "Trần Đức Anh");
            await w.F.SeedAsync(db =>
            {
                db.User.Add(new User { Id = Guid.NewGuid(), UserName = "hantt", IsActive = false }); // đã có (đã khóa) – vẫn tính trùng
                return Task.CompletedTask;
            });
            byte[] tpl = await TemplateAsync(it);

            var bad = await UploadAsync(it, Fill(tpl,
                ("NV-701", "Phạm Văn Ngọc", null, "OPS-WH"),
                ("NV-702", "Nguyễn Thị Thu Hà", "hantt", "FIN-ACC"),
                null,
                ("NV-999", null, null, "OPS-WH"),
                ("NV-703", "Trần Văn Khác", "anh.td", "OPS-WH, KHONG-CO"),
                ("NV-701", null, null, "OPS-WH"),
                ("NV-703", null, null, "AGENT_X")), create: true);
            bad.Fail("dòng cần sửa");
            var rows = bad.Data.GetProperty("listRow").EnumerateArray().ToDictionary(r => r.GetProperty("rowNo").GetInt32());
            rows.Keys.Should().Equal([4, 5, 7, 8, 9, 10], "dòng trống (6) bỏ qua; số dòng như Excel");
            rows[4].GetProperty("valid").GetBoolean().Should().BeTrue();
            rows[4].GetProperty("userName").GetString().Should().Be("ngocpv", "để trống → gợi ý");
            rows[4].GetProperty("userNameSuggested").GetBoolean().Should().BeTrue();
            Err(rows[5]).Should().Contain("hantt", "tên đăng nhập đã tồn tại");
            rows[5].GetProperty("suggestion").GetString().Should().Be("hantt1");
            Err(rows[7]).Should().Contain("Không tìm thấy nhân viên mã NV-999");
            Err(rows[8]).Should().Contain("KHONG-CO", "mã quyền không có trong danh sách");
            rows[8].GetProperty("listWarning").EnumerateArray().Single().GetString().Should().Contain("Họ tên trong tệp khác hồ sơ");
            Err(rows[9]).Should().Contain("trùng với dòng 4");
            Err(rows[10]).Should().Contain("trùng với dòng 8");
            bad.Data.GetProperty("errorCount").GetInt32().Should().Be(5);
            bad.Data.GetProperty("created").GetBoolean().Should().BeFalse();
            (await w.F.QueryAsync(db => db.User.CountAsync(u => u.UserName == "ngocpv" || u.UserName == "anh.td"))).Should().Be(0, "có dòng lỗi → không tạo tài khoản nào");

            byte[] good = Fill(tpl, ("NV-701", "Phạm Văn Ngọc", null, "OPS-WH"), ("nv-702", null, "ha.ke", "FIN-ACC; OPS-WH"), ("NV-703", null, "anh.td", "OPS-WH – Kho"));
            var check = (await UploadAsync(it, good, create: false)).Ok();
            check.GetProperty("validCount").GetInt32().Should().Be(3);
            check.GetProperty("created").GetBoolean().Should().BeFalse();
            (await w.F.QueryAsync(db => db.User.CountAsync(u => u.UserName == "ngocpv"))).Should().Be(0, "chỉ kiểm tra – không ghi");

            var done = (await UploadAsync(it, good, create: true)).Ok();
            done.GetProperty("created").GetBoolean().Should().BeTrue();
            done.GetProperty("listCreated").EnumerateArray().Select(x => x.GetProperty("userName").GetString()).Should().Equal("ngocpv", "ha.ke", "anh.td");
            done.GetProperty("listCreated").EnumerateArray().Should().OnlyContain(x => !string.IsNullOrEmpty(x.GetProperty("temporaryPassword").GetString()), "chưa liên kết bot → mật khẩu tạm hiện một lần");
            var groups = await w.F.QueryAsync(db => (from u in db.User
                                                     join c in db.UserClaim on u.Id equals c.UserId
                                                     join g in db.UserGroup on c.UserGroupId equals g.Id
                                                     where u.UserName == "ha.ke" && !c.IsDeleted
                                                     select g.Code).ToListAsync());
            groups.Should().BeEquivalentTo(["FIN-ACC", "OPS-WH"], "gán đúng mã quyền của dòng");

            var again = await UploadAsync(it, good, create: true);
            again.Fail("3 dòng cần sửa");
            again.Data.GetProperty("listRow").EnumerateArray().Should().OnlyContain(r => Err(r).Contains("đã có tài khoản"));
            (await w.F.QueryAsync(db => db.User.CountAsync(u => u.UserName!.StartsWith("ngocpv")))).Should().Be(1, "tải lại tệp cũ không tạo trùng");
        }

        [Fact]
        public async Task Suggestion_for_taken_name_never_repeats_a_name_used_by_another_row_of_the_file()
        {
            var w = await SetupAsync();
            using var _ = w.F;
            using var it = w.F.CreateAuthorizedClient(await w.User("it.xlsx4", ["#/adm-user"]));
            await w.Emp("NV-801", "Nguyễn Thị Thu Hà");
            await w.Emp("NV-802", "Lê Văn Bình");
            await w.F.SeedAsync(db =>
            {
                db.User.Add(new User { Id = Guid.NewGuid(), UserName = "hantt", IsActive = true });
                return Task.CompletedTask;
            });
            var r = await UploadAsync(it, Fill(await TemplateAsync(it), ("NV-801", null, "hantt", "OPS-WH"), ("NV-802", null, "hantt1", "OPS-WH")), create: false);
            r.Fail("1 dòng cần sửa");
            var row = r.Data.GetProperty("listRow").EnumerateArray().Single(x => x.GetProperty("rowNo").GetInt32() == 4);
            row.GetProperty("suggestion").GetString().Should().Be("hantt2", "hantt1 đã được dòng 5 dùng");
        }

        [Fact]
        public async Task Wrong_file_and_no_add_right_are_refused()
        {
            var w = await SetupAsync();
            using var _ = w.F;
            using var viewer = w.F.CreateAuthorizedClient(await w.User("view.xlsx", ["#/adm-employee"]));
            (await viewer.GetAsync("/api/User/GetAccountTemplate")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            using (var form = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "a.xlsx" } })
            {
                (await viewer.PostAsync("/api/User/ImportAccounts", form)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }

            using var it = w.F.CreateAuthorizedClient(await w.User("it.xlsx3", ["#/adm-user"]));
            using (var form = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "a.csv" } })
            {
                (await it.PostAsync("/api/User/ImportAccounts", form)).StatusCode.Should().Be(HttpStatusCode.BadRequest, "chỉ nhận .xlsx");
            }
            (await UploadAsync(it, [1, 2, 3], create: false)).Fail("Không đọc được tệp");
            using var empty = new XLWorkbook();
            empty.AddWorksheet("Sheet1").Cell(1, 1).Value = "abc";
            using var ms = new MemoryStream();
            empty.SaveAs(ms);
            (await UploadAsync(it, ms.ToArray(), create: false)).Fail("Không thấy cột");
            (await UploadAsync(it, await TemplateAsync(it), create: false)).Fail("chưa có dòng nào");
        }

        private static string Err(System.Text.Json.JsonElement row) => string.Join(" | ", row.GetProperty("listError").EnumerateArray().Select(e => e.GetString()));
    }
}

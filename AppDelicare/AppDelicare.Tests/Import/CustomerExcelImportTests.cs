using System.Net;
using System.Net.Http.Headers;
using AppDelicare.Tests.Integration;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Import
{
    /// <summary>
    /// CUST-1.B (D-205 j–m): nhập khách hàng từ Excel 3 sheet – mẫu sinh từ DB (phiên bản, Danh_muc ẩn, dropdown, cột chữ), đọc (dòng ví dụ, dòng trống,
    /// ngày số Excel + dd/mm/yyyy, giờ, số 0 đầu), lỗi theo sheet / dòng / cột + file lỗi, xác nhận (chỉ hợp lệ, chặn 2 lần), Bỏ qua / Cập nhật khách đã tồn tại,
    /// truy vết AuditChange CustomerImport, sai phiên bản bị từ chối. Fixture .xlsx dựng từ chính mẫu tải về (không file tĩnh – mẫu sinh động).
    /// </summary>
    public class CustomerExcelImportTests : IClassFixture<InMemoryApiFactory>
    {
        private readonly InMemoryApiFactory _factory;
        public CustomerExcelImportTests(InMemoryApiFactory factory) => _factory = factory;

        private static async Task<XLWorkbook> TemplateAsync(HttpClient c)
        {
            var response = await c.GetAsync("/api/Customer/ImportTemplate");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentDisposition!.FileNameStar.Should().StartWith("mau-nhap-khach-hang-v");
            return new XLWorkbook(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
        }

        private static int Col(IXLWorksheet ws, string header)
        {
            for (int c = 1; c <= 30; c++)
            {
                if (ws.Cell(1, c).GetString().Replace("*", string.Empty).Trim() == header) return c;
            }
            throw new InvalidOperationException("Không có cột " + header);
        }

        private static void Put(IXLWorksheet ws, int row, params (string Header, object? Value)[] cells)
        {
            foreach (var (h, v) in cells)
            {
                var cell = ws.Cell(row, Col(ws, h));
                switch (v)
                {
                    case null: break;
                    case DateTime d: cell.Value = d; break;
                    case double n: cell.Value = n; break;
                    default: cell.SetValue(Convert.ToString(v)!); break;
                }
            }
        }

        private static byte[] Save(XLWorkbook wb)
        {
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        private static async Task<LegacyResult> ValidateAsync(HttpClient c, byte[] file)
        {
            using var form = new MultipartFormDataContent();
            var content = new ByteArrayContent(file);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            form.Add(content, "File", "khach.xlsx");
            return await LegacyResult.ReadAsync(await c.PostAsync("/api/Customer/ImportValidate", form));
        }

        private static Task<LegacyResult> CommitAsync(HttpClient c, string importId, string mode, bool onlyValid)
            => c.PostFormAsync("/api/Customer/ImportCommit", ("ImportId", importId), ("Mode", mode), ("OnlyValid", onlyValid));

        [Fact]
        public async Task Template_has_version_hidden_catalog_dropdowns_and_text_columns()
        {
            using var c = _factory.CreateAuthorizedClient();
            using var wb = await TemplateAsync(c);
            wb.Worksheets.Select(x => x.Name).Should().Contain(["Huong_dan", "Khach_hang", "Nguoi_lien_he", "Diem_giao_hang", "Danh_muc"]);
            wb.CustomProperty("DelicareTemplate").GetValue<string>().Should().Be("khach-hang-v1");
            wb.Worksheet("Danh_muc").Visibility.Should().Be(XLWorksheetVisibility.Hidden);
            wb.Worksheet("Danh_muc").IsProtected.Should().BeTrue();
            var ws = wb.Worksheet("Khach_hang");
            ws.Cell(1, Col(ws, "Mã tham chiếu")).GetString().Should().EndWith("*", "cột bắt buộc có dấu *");
            ws.Column(Col(ws, "MST/CCCD")).Style.NumberFormat.Format.Should().Be("@", "MST dạng chữ – giữ số 0 đầu");
            ws.DataValidations.Should().NotBeEmpty("cột danh mục có dropdown");
            ws.SheetView.SplitRow.Should().Be(1, "cố định tiêu đề");
            ws.Cell(2, 1).GetString().Should().Contain("xóa dòng này");
        }

        [Fact]
        public async Task Fill_validate_errors_error_file_then_commit_only_valid_once_and_trace_import()
        {
            using var c = _factory.CreateAuthorizedClient();
            string k = Guid.NewGuid().ToString("N")[..5];
            string tax = "01" + new string([.. k.Select(ch => (char)('0' + ch % 10))]) + "567";   // 10 số, số 0 đầu
            string cccd = "0791" + new string([.. k.Select(ch => (char)('0' + ch % 10))]) + "345";
            using var wb = await TemplateAsync(c);
            var kh = wb.Worksheet("Khach_hang"); var lh = wb.Worksheet("Nguoi_lien_he"); var dg = wb.Worksheet("Diem_giao_hang");
            // Dòng 2 = ví dụ (giữ nguyên – phải tự bỏ qua); dòng 3 trống; dòng 4, 5 dữ liệu.
            Put(kh, 4, ("Mã tham chiếu", "A" + k), ("Loại KH", "Doanh nghiệp"), ("MST/CCCD", tax), ("Tên KH", "[TEST] Công ty Nhập " + k), ("Điện thoại", "024 3765 1122"),
                ("Địa chỉ", "1 Đường Nhập, Hà Nội"), ("Ngày cấp ĐKKD", new DateTime(2019, 3, 15)), ("Ngành", "Nhà máy"));
            Put(kh, 5, ("Mã tham chiếu", "B" + k), ("Loại KH", "Cá nhân"), ("MST/CCCD", cccd), ("Tên KH", "[TEST] Người Nhập " + k), ("Điện thoại", "+84 909 123 456"),
                ("Địa chỉ", "2 Đường Nhập"), ("Ngày cấp ĐKKD", "01/02/2020"), ("Dùng địa chỉ làm điểm giao", "Không"));
            Put(lh, 3, ("Mã tham chiếu", "A" + k), ("Họ tên", "Nguyễn Đại Diện"), ("Đại diện PL", "x"), ("Chức vụ", "Giám đốc"));
            Put(lh, 4, ("Mã tham chiếu", "A" + k), ("Họ tên", "Trần Liên Hệ"), ("Người liên hệ", "x"), ("SĐT", "0987 222 333"), ("Liên hệ chính", "x"));
            Put(lh, 5, ("Mã tham chiếu", "B" + k), ("Họ tên", "Không được"), ("Người liên hệ", "x"), ("SĐT", "0987 222 333"));   // khách Cá nhân → lỗi
            Put(lh, 6, ("Mã tham chiếu", "Z" + k), ("Họ tên", "Mồ côi"), ("Người liên hệ", "x"), ("SĐT", "0911 111 111"));     // mã tham chiếu không có
            Put(dg, 3, ("Mã tham chiếu", "A" + k), ("Tên điểm giao", "Kho Long Biên"), ("Địa chỉ", "Lô B3 KCN Sài Đồng"), ("Người nhận", "Trần Liên Hệ"),
                ("Giờ nhận từ", 0.4375), ("Giờ nhận đến", "11:15"), ("Mặc định", "x"));
            var check = (await ValidateAsync(c, Save(wb))).Ok();
            check.GetProperty("total").GetInt32().Should().Be(2, "bỏ dòng ví dụ + dòng trống");
            check.GetProperty("valid").GetInt32().Should().Be(1);
            check.GetProperty("error").GetInt32().Should().Be(1);
            var errors = check.GetProperty("listError").EnumerateArray().Select(e => (Sheet: e.GetProperty("sheet").GetString(), Row: e.GetProperty("row").GetInt32(), Msg: e.GetProperty("message").GetString())).ToList();
            errors.Should().Contain(e => e.Sheet == "Nguoi_lien_he" && e.Row == 5 && e.Msg!.Contains("Cá nhân", StringComparison.OrdinalIgnoreCase));
            errors.Should().Contain(e => e.Sheet == "Nguoi_lien_he" && e.Row == 6 && e.Msg!.Contains("không có ở sheet Khach_hang"));
            var preview = check.GetProperty("listPreview")[0];
            preview.GetProperty("taxCode").GetString().Should().Be(tax, "giữ số 0 đầu");
            preview.GetProperty("contactCount").GetInt32().Should().Be(2);
            preview.GetProperty("locationCount").GetInt32().Should().Be(2, "Kho Long Biên + Trụ sở (Dùng địa chỉ làm điểm giao mặc định Có)");
            string importId = check.GetProperty("importId").GetString()!;

            var errFile = await c.GetAsync("/api/Customer/ImportErrorFile?importId=" + importId);
            errFile.StatusCode.Should().Be(HttpStatusCode.OK);
            using (var ef = new XLWorkbook(new MemoryStream(await errFile.Content.ReadAsByteArrayAsync())))
            {
                var s = ef.Worksheet("Nguoi_lien_he");
                s.Cell(1, Col(s, "Lỗi")).GetString().Should().Be("Lỗi");
                s.Cell(6, Col(s, "Lỗi")).GetString().Should().Contain("không có ở sheet Khach_hang");
            }

            (await CommitAsync(c, importId, "SKIP", onlyValid: false)).Fail("Chỉ nhập các khách hàng hợp lệ");
            var done = (await CommitAsync(c, importId, "SKIP", onlyValid: true)).Ok();
            done.GetProperty("status").GetString().Should().Be("Done");
            done.GetProperty("created").GetInt32().Should().Be(1);
            (await CommitAsync(c, importId, "SKIP", onlyValid: true)).Fail("không nhập lại lần 2");

            var cus = await _factory.QueryAsync(db => db.Customer.AsNoTracking().SingleAsync(x => x.TaxCode == tax && !x.IsDeleted));
            cus.Code.Should().StartWith("KHB-");
            cus.Industry.Should().Be("FACTORY");
            cus.RegistrationDate!.Value.Date.Should().Be(new DateTime(2019, 3, 15));
            var contacts = await _factory.QueryAsync(db => db.CustomerContact.AsNoTracking().Where(x => x.CustomerId == cus.Id && !x.IsDeleted).OrderBy(x => x.SortOrder).ToListAsync());
            contacts.Select(x => x.Roles).Should().Equal("LEGAL_REP", "CONTACT");
            contacts.Single(x => x.IsPrimary == true).FullName.Should().Be("Trần Liên Hệ");
            var locs = await _factory.QueryAsync(db => db.CustomerDeliveryLocation.AsNoTracking().Where(x => x.CustomerId == cus.Id && !x.IsDeleted).OrderBy(x => x.SortOrder).ToListAsync());
            locs.Select(x => x.Name).Should().Equal("Trụ sở", "Kho Long Biên");
            locs.Single(x => x.IsDefault).Name.Should().Be("Kho Long Biên");
            locs[1].DeliveryWindowFrom.Should().Be(new TimeSpan(10, 30, 0), "giờ dạng số Excel");
            (await _factory.QueryAsync(db => db.AuditChange.CountAsync(x => x.EntityName == "CustomerImport" && x.IdChange == cus.Id && x.Changes!.Contains(importId)))).Should().Be(1);
            var ids = await (await c.GetAsync("/api/Customer/ImportCustomerIds?importId=" + importId)).Content.ReadAsStringAsync();
            ids.Should().Contain(cus.Id.ToString());
            var history = await (await c.GetAsync("/api/Customer/ImportHistory")).Content.ReadAsStringAsync();
            history.Should().Contain(importId);

            // Lần 2 cùng MST: Bỏ qua → không đổi; Cập nhật → ghi đè trường có giá trị + thêm liên hệ mới, giữ cái cũ.
            async Task<string> Again()
            {
                using var w2 = await TemplateAsync(c);
                Put(w2.Worksheet("Khach_hang"), 3, ("Mã tham chiếu", "A" + k), ("Loại KH", "Doanh nghiệp"), ("MST/CCCD", tax), ("Tên KH", "[TEST] Công ty Nhập " + k),
                    ("Điện thoại", "024 3765 9999"), ("Địa chỉ", "1 Đường Nhập, Hà Nội"));
                Put(w2.Worksheet("Nguoi_lien_he"), 3, ("Mã tham chiếu", "A" + k), ("Họ tên", "Lê Mới"), ("Chủ DN", "x"));
                var chk = (await ValidateAsync(c, Save(w2))).Ok();
                chk.GetProperty("existing").GetInt32().Should().Be(1, "trùng DB là Đã tồn tại, không là lỗi");
                chk.GetProperty("error").GetInt32().Should().Be(0);
                return chk.GetProperty("importId").GetString()!;
            }
            (await CommitAsync(c, await Again(), "SKIP", false)).Ok().GetProperty("skipped").GetInt32().Should().Be(1);
            (await _factory.QueryAsync(db => db.Customer.AsNoTracking().SingleAsync(x => x.Id == cus.Id))).PhoneNumber.Should().Be("02437651122");
            (await CommitAsync(c, await Again(), "UPDATE", false)).Ok().GetProperty("updated").GetInt32().Should().Be(1);
            (await _factory.QueryAsync(db => db.Customer.AsNoTracking().SingleAsync(x => x.Id == cus.Id))).PhoneNumber.Should().Be("02437659999");
            (await _factory.QueryAsync(db => db.CustomerContact.CountAsync(x => x.CustomerId == cus.Id && !x.IsDeleted))).Should().Be(3, "thêm Lê Mới, giữ 2 người cũ");
            (await _factory.QueryAsync(db => db.CustomerDeliveryLocation.CountAsync(x => x.CustomerId == cus.Id && !x.IsDeleted))).Should().Be(2, "điểm Trụ sở cùng địa chỉ không thêm trùng");
        }

        [Fact]
        public async Task Recipient_phone_must_match_contact_at_validate_like_save()
        {
            // UAT 21/12 (file 250 khách, lượt nhập nền): Kiểm tra chỉ khớp TÊN người nhận → báo hợp lệ, Xác nhận (CustomerService – khớp cả SĐT) lỗi 150 / 250.
            using var c = _factory.CreateAuthorizedClient();
            string k = Guid.NewGuid().ToString("N")[..5];
            string Tax(int n) => "02" + new string([.. k.Select(ch => (char)('0' + ch % 10))]) + n.ToString("000");
            using var wb = await TemplateAsync(c);
            var kh = wb.Worksheet("Khach_hang"); var lh = wb.Worksheet("Nguoi_lien_he"); var dg = wb.Worksheet("Diem_giao_hang");
            for (int i = 1; i <= 3; i++)
            {
                Put(kh, 2 + i, ("Mã tham chiếu", $"P{i}{k}"), ("Loại KH", "Doanh nghiệp"), ("MST/CCCD", Tax(i)), ("Tên KH", $"[TEST] SĐT nhận {i} {k}"), ("Điện thoại", "024 3765 1122"),
                    ("Địa chỉ", $"{i} Đường SĐT, Hà Nội"), ("Dùng địa chỉ làm điểm giao", "Không"));
                Put(lh, 2 + i, ("Mã tham chiếu", $"P{i}{k}"), ("Họ tên", "Phạm Nhận Hàng"), ("Người liên hệ", "x"), ("SĐT", "0987 333 444"), ("Liên hệ chính", "x"));
            }
            // 1: SĐT nhận khác SĐT người liên hệ → lỗi ở cột SĐT nhận · 2: để trống → lấy SĐT người liên hệ · 3: cùng số, khác cách viết → hợp lệ
            Put(dg, 3, ("Mã tham chiếu", "P1" + k), ("Tên điểm giao", "Kho 1"), ("Địa chỉ", "Lô 1"), ("Người nhận", "Phạm Nhận Hàng"), ("SĐT nhận", "0912 000 111"), ("Mặc định", "x"));
            Put(dg, 4, ("Mã tham chiếu", "P2" + k), ("Tên điểm giao", "Kho 2"), ("Địa chỉ", "Lô 2"), ("Người nhận", "phạm nhận hàng"), ("Mặc định", "x"));
            Put(dg, 5, ("Mã tham chiếu", "P3" + k), ("Tên điểm giao", "Kho 3"), ("Địa chỉ", "Lô 3"), ("Người nhận", "Phạm Nhận Hàng"), ("SĐT nhận", "0987.333.444"), ("Mặc định", "x"));
            var check = (await ValidateAsync(c, Save(wb))).Ok();
            check.GetProperty("valid").GetInt32().Should().Be(2);
            check.GetProperty("error").GetInt32().Should().Be(1);
            var err = check.GetProperty("listError").EnumerateArray().Single();
            err.GetProperty("sheet").GetString().Should().Be("Diem_giao_hang");
            err.GetProperty("row").GetInt32().Should().Be(3);
            err.GetProperty("column").GetString().Should().Be("SĐT nhận");
            err.GetProperty("message").GetString().Should().Contain("0987333444");

            var done = (await CommitAsync(c, check.GetProperty("importId").GetString()!, "SKIP", onlyValid: true)).Ok();
            done.GetProperty("created").GetInt32().Should().Be(2, "dòng Kiểm tra báo hợp lệ thì Xác nhận phải nhập được");
            done.GetProperty("failed").GetInt32().Should().Be(0);
            string t2 = Tax(2), t3 = Tax(3);
            var phones = await _factory.QueryAsync(db => (from l in db.CustomerDeliveryLocation.AsNoTracking()
                                                          join x in db.Customer.AsNoTracking() on l.CustomerId equals x.Id
                                                          where !l.IsDeleted && (x.TaxCode == t2 || x.TaxCode == t3)
                                                          select l.ContactPhone).ToListAsync());
            phones.Should().OnlyContain(p => p == "0987333444", "lấy / chuẩn hóa theo SĐT người liên hệ");
        }

        [Fact]
        public async Task Wrong_version_or_missing_columns_are_rejected()
        {
            using var c = _factory.CreateAuthorizedClient();
            using var wb = await TemplateAsync(c);
            wb.CustomProperty("DelicareTemplate").Value = "khach-hang-v0";
            (await ValidateAsync(c, Save(wb))).Fail("tải lại file mẫu mới");
            using var wb2 = await TemplateAsync(c);
            wb2.Worksheet("Khach_hang").Cell(1, 3).Value = "Cột lạ";
            (await ValidateAsync(c, Save(wb2))).Fail("thiếu cột MST/CCCD");
            using var wb3 = new XLWorkbook();
            wb3.Worksheets.Add("Sheet1");
            (await ValidateAsync(c, Save(wb3))).Fail("không có phiên bản mẫu");
        }
    }
}

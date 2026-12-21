using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request;
using AppDelicare.Model.Request.Custom;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// CUST-1.B (D-205 j–m): nhập khách hàng từ Excel – mở rộng bộ Nhập dữ liệu gốc (một chỗ nhập dữ liệu).
    /// Mẫu sinh động từ DB (Huong_dan · Khach_hang · Nguoi_lien_he · Diem_giao_hang · Danh_muc ẩn khóa, phiên bản trong thuộc tính tài liệu);
    /// kiểm tra bằng đúng validator Phần A (<see cref="CustomerRules"/>) → importId giữ trong bộ nhớ 1 giờ; xác nhận: mỗi khách 1 transaction qua
    /// <c>CustomerService.Save</c> (cùng luật / mã KHB- KHC- như form), &gt; BackgroundThreshold khách → hàng đợi nền (Q3).
    /// Truy vết: AuditChange EntityName = "CustomerImport" (Q4 – GAP-CUST-IMPORT chờ bảng CustomerImport, không thêm cột / bảng).
    /// </summary>
    public partial class MasterDataImportService
    {
        public const string CustomerTemplateVersion = "khach-hang-v1";
        public const string ImportEntity = "CustomerImport";
        public const string ImportActionCustomer = "Imported";
        public const string ImportActionUpdated = "ImportUpdated";
        public const string ImportActionSummary = "ImportSummary";
        private const string TemplateProperty = "DelicareTemplate";
        private const string SheetGuide = "Huong_dan", SheetCustomer = "Khach_hang", SheetContact = "Nguoi_lien_he", SheetLocation = "Diem_giao_hang", SheetCatalog = "Danh_muc";
        private const string ExampleMark = "xóa dòng này";

        private sealed record ICol(string Header, bool Required, string Note, string Sample);

        private static readonly ICol[] CustomerCols =
        [
            new("Mã tham chiếu", true, "Tự đặt (gợi ý dùng MST) – chỉ để nối 3 sheet, không lưu vào hệ thống", "VÍ DỤ – " + ExampleMark),
            new("Loại KH", true, "Chọn: Doanh nghiệp / Cá nhân", "Doanh nghiệp"),
            new("MST/CCCD", true, "Doanh nghiệp: MST 10 số hoặc 0123456789-001. Cá nhân: CCCD 12 số hoặc MST cá nhân 10 số. Ô dạng chữ – giữ số 0 đầu", "0109876543"),
            new("Tên KH", true, "Tên doanh nghiệp theo đăng ký / họ tên khách cá nhân", "Công ty TNHH Thực phẩm An Phát"),
            new("Tên giao dịch", false, "Tên viết tắt (chỉ doanh nghiệp) – trống = tên KH", "An Phát Food"),
            new("Điện thoại", true, "Số Việt Nam: 0912 345 678, 024 3765 1122, +84… (tự chuẩn hóa)", "024 3765 1122"),
            new("Email", false, "", "info@anphat.vn"),
            new("Địa chỉ", true, "Địa chỉ trụ sở / thường trú", "Số 12 ngõ 45 Trần Duy Hưng, Yên Hòa, Hà Nội"),
            new("NV phụ trách", false, "Tên đăng nhập (chọn trong danh sách) – trống = người nhập", ""),
            new("Số ĐKKD", false, "Trống = MST", ""),
            new("Ngày cấp ĐKKD", false, "dd/mm/yyyy – không sau hôm nay", "15/03/2019"),
            new("Nơi cấp", false, "", "Sở KH&ĐT Hà Nội"),
            new("Ngành", false, "Chọn trong danh sách", "Nhà máy"),
            new("Quy mô", false, "Chọn trong danh sách", "200 – 500 suất / ngày"),
            new("Nguồn", false, "Chọn trong danh sách", ""),
            new("Trạng thái", false, "Đang hoạt động / Ngừng hoạt động – trống = Đang hoạt động", "Đang hoạt động"),
            new("Dùng địa chỉ làm điểm giao", false, "Có / Không – trống = Có: tạo điểm giao \"Trụ sở\" theo địa chỉ (nếu sheet điểm giao chưa có địa chỉ này)", "Có"),
        ];

        private static readonly ICol[] ContactCols =
        [
            new("Mã tham chiếu", true, "Trùng Mã tham chiếu ở sheet Khach_hang. Khách Cá nhân không có người liên hệ", "VÍ DỤ – " + ExampleMark),
            new("Họ tên", true, "", "Nguyễn Văn Bình"),
            new("Đại diện PL", false, "x = có vai trò Đại diện pháp luật", "x"),
            new("Chủ DN", false, "x = có vai trò Chủ doanh nghiệp", ""),
            new("Người liên hệ", false, "x = có vai trò Người liên hệ (cần SĐT hoặc email). Ít nhất 1 vai trò", "x"),
            new("Chức vụ", false, "", "Giám đốc"),
            new("SĐT", false, "", "0912 345 678"),
            new("Email", false, "", ""),
            new("Liên hệ chính", false, "x – tối đa 1 người / khách; trống = tự chọn người liên hệ đầu tiên", "x"),
        ];

        private static readonly ICol[] LocationCols =
        [
            new("Mã tham chiếu", true, "Trùng Mã tham chiếu ở sheet Khach_hang", "VÍ DỤ – " + ExampleMark),
            new("Tên điểm giao", true, "Vd Trụ sở, Kho Long Biên", "Kho Long Biên"),
            new("Địa chỉ", true, "", "Lô B3 KCN Sài Đồng, Hà Nội"),
            new("Người nhận", false, "Khách doanh nghiệp: phải là người ở sheet Nguoi_lien_he", "Nguyễn Văn Bình"),
            new("SĐT nhận", false, "Khách doanh nghiệp: trống = lấy SĐT người liên hệ; có ghi thì phải trùng SĐT người đó", "0912 345 678"),
            new("Giờ nhận từ", false, "HH:mm", "10:30"),
            new("Giờ nhận đến", false, "HH:mm", "11:15"),
            new("Mặc định", false, "x – tối đa 1 điểm / khách; trống = điểm đầu tiên", ""),
        ];

        private static string HeaderText(ICol c) => c.Required ? c.Header + " *" : c.Header;
        private static string NormHeader(string? s) => Regex.Replace((s ?? string.Empty).Replace("*", string.Empty), @"\s+", " ").Trim().ToLowerInvariant();
        private static string Fold(string? s)
        {
            string d = (s ?? string.Empty).Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
            return new string([.. d.Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)]).Replace('đ', 'd');
        }

        private static readonly (string Code, string Name)[] TypeItems = [(CustomerTypes.Business, "Doanh nghiệp"), (CustomerTypes.Individual, "Cá nhân")];
        private static readonly (string Code, string Name)[] StatusItems = [("Active", "Đang hoạt động"), ("Inactive", "Ngừng hoạt động")];

        // ============================================================ Mẫu
        /// <summary>CUST-1.B: mẫu nhập khách hàng sinh từ DB lúc tải (danh mục + NV phụ trách hiện tại).</summary>
        public async Task<byte[]> BuildCustomerTemplate()
        {
            var options = await customerService.GetFormOptions();
            var assignees = options.Data?.ListAssignee.Select(x => x.Hint ?? x.Name).Where(x => !string.IsNullOrWhiteSpace(x)).ToList() ?? [];
            using var wb = new XLWorkbook();
            wb.CustomProperties.Add(TemplateProperty, CustomerTemplateVersion);

            var guide = wb.Worksheets.Add(SheetGuide);
            guide.Cell(1, 1).Value = "HƯỚNG DẪN NHẬP KHÁCH HÀNG";
            guide.Cell(1, 1).Style.Font.Bold = true; guide.Cell(1, 1).Style.Font.FontSize = 14;
            guide.Cell(2, 1).Value = $"Mẫu {CustomerTemplateVersion}. Mỗi khách 1 dòng ở sheet Khach_hang; người liên hệ và điểm giao ở 2 sheet sau, nối bằng cột Mã tham chiếu. Cột có dấu * là bắt buộc. Dòng ví dụ màu xám (Mã tham chiếu \"VÍ DỤ – {ExampleMark}\") tự bỏ qua. Tối đa {importOptions.Value.MaxCustomers} khách / {importOptions.Value.MaxFileMb} MB mỗi lần. Không đổi tên sheet / tiêu đề cột.";
            guide.Cell(2, 1).Style.Alignment.WrapText = true;
            guide.Range(2, 1, 2, 4).Merge(); guide.Row(2).Height = 75;
            int r = 4;
            foreach (var (sheet, cols) in new[] { (SheetCustomer, CustomerCols), (SheetContact, ContactCols), (SheetLocation, LocationCols) })
            {
                guide.Cell(r, 1).Value = "Sheet " + sheet; guide.Cell(r, 1).Style.Font.Bold = true; r++;
                guide.Cell(r, 1).Value = "Cột"; guide.Cell(r, 2).Value = "Bắt buộc"; guide.Cell(r, 3).Value = "Cách điền"; guide.Cell(r, 4).Value = "Ví dụ";
                guide.Range(r, 1, r, 4).Style.Font.Bold = true; guide.Range(r, 1, r, 4).Style.Fill.BackgroundColor = XLColor.FromHtml("#EFF5E5"); r++;
                foreach (var c in cols)
                {
                    guide.Cell(r, 1).Value = c.Header; guide.Cell(r, 2).Value = c.Required ? "Có" : ""; guide.Cell(r, 3).Value = c.Note;
                    guide.Cell(r, 4).SetValue(c.Sample.Contains(ExampleMark) ? "" : c.Sample); r++;
                }
                r++;
            }
            guide.Column(1).Width = 28; guide.Column(2).Width = 10; guide.Column(3).Width = 80; guide.Column(4).Width = 34;
            guide.Column(3).Style.Alignment.WrapText = true;

            var cat = wb.Worksheets.Add(SheetCatalog);
            var lists = new (string Title, List<string> Items)[]
            {
                ("Loại KH", [.. TypeItems.Select(x => x.Name)]),
                ("Ngành", [.. CustomerCatalogs.Industry.Select(x => x.Name)]),
                ("Quy mô", [.. CustomerCatalogs.CompanySize.Select(x => x.Name)]),
                ("Nguồn", [.. CustomerCatalogs.Source.Select(x => x.Name)]),
                ("Trạng thái", [.. StatusItems.Select(x => x.Name)]),
                ("NV phụ trách", assignees.Count > 0 ? assignees : [""]),
                ("Có / Không", ["Có", "Không"]),
                ("x", ["x"]),
            };
            var ranges = new Dictionary<string, IXLRange>();
            for (int i = 0; i < lists.Length; i++)
            {
                cat.Cell(1, i + 1).Value = lists[i].Title;
                for (int j = 0; j < lists[i].Items.Count; j++) cat.Cell(j + 2, i + 1).SetValue(lists[i].Items[j]);
                ranges[lists[i].Title] = cat.Range(2, i + 1, Math.Max(2, lists[i].Items.Count + 1), i + 1);
            }

            void Sheet(string name, ICol[] cols, Dictionary<string, string> validation, string[] textCols)
            {
                var ws = wb.Worksheets.Add(name);
                for (int i = 0; i < cols.Length; i++)
                {
                    var cell = ws.Cell(1, i + 1);
                    cell.Value = HeaderText(cols[i]);
                    cell.Style.Font.Bold = true;
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml(cols[i].Required ? "#DDEBC0" : "#F5F7F0");
                    if (!string.IsNullOrEmpty(cols[i].Note)) cell.CreateComment().AddText(cols[i].Note);
                    ws.Column(i + 1).Width = Math.Max(14, Math.Min(42, cols[i].Header.Length + 8));
                    if (textCols.Contains(cols[i].Header)) ws.Column(i + 1).Style.NumberFormat.Format = "@";
                    if (validation.TryGetValue(cols[i].Header, out var list))
                    {
                        var dv = ws.Range(2, i + 1, 3001, i + 1).CreateDataValidation();
                        dv.List(ranges[list], true);
                        dv.IgnoreBlanks = true;
                    }
                    ws.Cell(2, i + 1).SetValue(cols[i].Sample);
                }
                ws.Row(2).Style.Font.FontColor = XLColor.FromHtml("#8A8F85");
                ws.Row(2).Style.Font.Italic = true;
                ws.SheetView.FreezeRows(1);
            }
            Sheet(SheetCustomer, CustomerCols, new() { ["Loại KH"] = "Loại KH", ["NV phụ trách"] = "NV phụ trách", ["Ngành"] = "Ngành", ["Quy mô"] = "Quy mô", ["Nguồn"] = "Nguồn", ["Trạng thái"] = "Trạng thái", ["Dùng địa chỉ làm điểm giao"] = "Có / Không" },
                ["Mã tham chiếu", "MST/CCCD", "Điện thoại", "Số ĐKKD", "Ngày cấp ĐKKD"]);
            Sheet(SheetContact, ContactCols, new() { ["Đại diện PL"] = "x", ["Chủ DN"] = "x", ["Người liên hệ"] = "x", ["Liên hệ chính"] = "x" }, ["Mã tham chiếu", "SĐT"]);
            Sheet(SheetLocation, LocationCols, new() { ["Mặc định"] = "x" }, ["Mã tham chiếu", "SĐT nhận", "Giờ nhận từ", "Giờ nhận đến"]);
            cat.Visibility = XLWorksheetVisibility.Hidden;
            cat.Protect();
            wb.Worksheet(SheetCustomer).SetTabActive();
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        // ============================================================ Đọc file
        private sealed class Sheetx(IXLWorksheet ws, Dictionary<string, int> cols)
        {
            public IXLWorksheet Ws { get; } = ws;
            public Dictionary<string, int> Cols { get; } = cols;
            public int Col(string header) => Cols.TryGetValue(NormHeader(header), out int c) ? c : 0;
            public string? Text(int row, string header)
            {
                int c = Col(header);
                if (c == 0) return null;
                var cell = Ws.Cell(row, c);
                if (cell.IsEmpty()) return null;
                string s = cell.DataType == XLDataType.Number ? cell.GetDouble().ToString("0.##########", CultureInfo.InvariantCulture) : cell.GetFormattedString();
                return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
            }
            public bool Empty(int row) => Cols.Values.All(c => string.IsNullOrWhiteSpace(Ws.Cell(row, c).GetFormattedString()));
        }

        private static Sheetx? OpenSheet(XLWorkbook wb, string name, ICol[] cols, out string? missing)
        {
            missing = null;
            if (!wb.TryGetWorksheet(name, out var ws)) { missing = "thiếu sheet " + name; return null; }
            var map = new Dictionary<string, int>();
            var last = ws.Row(1).LastCellUsed();
            for (int c = 1; last != null && c <= last.Address.ColumnNumber; c++)
            {
                string h = NormHeader(ws.Cell(1, c).GetFormattedString());
                if (h.Length > 0 && !map.ContainsKey(h)) map[h] = c;
            }
            var lack = cols.Where(x => !map.ContainsKey(NormHeader(x.Header))).Select(x => x.Header).ToList();
            if (lack.Count > 0) { missing = $"sheet {name} thiếu cột {string.Join(", ", lack)}"; return null; }
            return new Sheetx(ws, map);
        }

        private static IEnumerable<int> DataRows(Sheetx s)
        {
            int last = s.Ws.LastRowUsed()?.RowNumber() ?? 1;
            for (int r = 2; r <= last; r++)
            {
                if (s.Empty(r)) continue;
                if (Fold(s.Text(r, "Mã tham chiếu")).Contains(Fold(ExampleMark))) continue;   // dòng ví dụ
                yield return r;
            }
        }

        private static bool Marked(string? v) => v != null && Fold(v) is "x" or "co" or "1" or "true" or "yes";

        private static DateTime? ParseDate(IXLCell cell, string? text, out bool bad)
        {
            bad = false;
            if (text == null) return null;
            if (cell.DataType == XLDataType.DateTime) return cell.GetDateTime().Date;
            if (cell.DataType == XLDataType.Number) { double d = cell.GetDouble(); if (d > 1 && d < 2958465) return DateTime.FromOADate(d).Date; }
            if (DateTime.TryParseExact(text, ["dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)) return dt.Date;
            bad = true;
            return null;
        }

        private static TimeSpan? ParseTime(IXLCell cell, string? text, out bool bad)
        {
            bad = false;
            if (text == null) return null;
            if (cell.DataType == XLDataType.DateTime) return cell.GetDateTime().TimeOfDay;
            if (cell.DataType == XLDataType.Number) { double d = cell.GetDouble(); if (d >= 0 && d < 1) return TimeSpan.FromMinutes(Math.Round(d * 1440)); }
            if (TimeSpan.TryParseExact(text, [@"h\:mm", @"hh\:mm", @"h\:mm\:ss", @"hh\:mm\:ss"], CultureInfo.InvariantCulture, out var ts)) return ts;
            bad = true;
            return null;
        }

        private static string? Pick(string? value, IEnumerable<(string Code, string Name)> items, out bool bad)
        {
            bad = false;
            if (value == null) return null;
            var hit = items.FirstOrDefault(x => Fold(x.Code) == Fold(value) || Fold(x.Name) == Fold(value));
            if (hit.Code == null) { bad = true; return null; }
            return hit.Code;
        }

        // ============================================================ Kiểm tra
        /// <summary>CUST-1.B (D-205 k): đọc + kiểm file, giữ kết quả theo importId (1 giờ). Lỗi định dạng / phiên bản → 400.</summary>
        public async Task<IResult<CustomerImportCheckModel>> ValidateCustomerImport(Stream file, string? fileName, long length)
        {
            try
            {
                var opt = importOptions.Value;
                if (length > opt.MaxFileMb * 1024L * 1024L) return Result<CustomerImportCheckModel>.Fail(string.Format(ConstantHelper.Message.CustomerImportTooBig, opt.MaxFileMb));
                using var buffer = new MemoryStream();
                await file.CopyToAsync(buffer);
                byte[] bytes = buffer.ToArray();
                XLWorkbook wb;
                try { wb = new XLWorkbook(new MemoryStream(bytes)); }
                catch (Exception) { return Result<CustomerImportCheckModel>.Fail(string.Format(ConstantHelper.Message.CustomerImportWrongTemplate, "không đọc được file .xlsx")); }
                using (wb)
                {
                    string? version = wb.CustomProperties.Any(p => p.Name == TemplateProperty) ? wb.CustomProperty(TemplateProperty).GetValue<string>() : null;
                    if (version != CustomerTemplateVersion)
                        return Result<CustomerImportCheckModel>.Fail(string.Format(ConstantHelper.Message.CustomerImportWrongTemplate, version == null ? "không có phiên bản mẫu" : "mẫu " + version + ", cần " + CustomerTemplateVersion));
                    var sc = OpenSheet(wb, SheetCustomer, CustomerCols, out string? m1);
                    var sk = OpenSheet(wb, SheetContact, ContactCols, out string? m2);
                    var sl = OpenSheet(wb, SheetLocation, LocationCols, out string? m3);
                    if (sc == null || sk == null || sl == null)
                        return Result<CustomerImportCheckModel>.Fail(string.Format(ConstantHelper.Message.CustomerImportWrongTemplate, m1 ?? m2 ?? m3));
                    var rows = DataRows(sc).ToList();
                    if (rows.Count == 0) return Result<CustomerImportCheckModel>.Fail(ConstantHelper.Message.CustomerImportEmpty);
                    if (rows.Count > opt.MaxCustomers) return Result<CustomerImportCheckModel>.Fail(string.Format(ConstantHelper.Message.CustomerImportTooMany, rows.Count, opt.MaxCustomers));
                    var actor = currentActor.RequireActor();
                    string? userName = await _unitOfWork.DbContext.User.AsNoTracking().Where(x => x.Id == actor.UserId).Select(x => x.UserName).FirstOrDefaultAsync();
                    var job = new CustomerImportJob { UserId = actor.UserId, UserName = userName, FileName = fileName, CreatedAt = clock.Now, File = bytes };
                    job.ExpiresAt = job.CreatedAt.AddMinutes(opt.ExpireMinutes);
                    await CheckCustomerRows(job, sc, sk, sl, rows);
                    job.Check.BackgroundThreshold = opt.BackgroundThreshold;
                    importStore.Add(job, clock.Now);
                    return Result<CustomerImportCheckModel>.Success(job.Check, ConstantHelper.Message.GetAllSuccessfully);
                }
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ValidateCustomerImport: ", ex.ToString()));
                throw;
            }
        }

        private async Task CheckCustomerRows(CustomerImportJob job, Sheetx sc, Sheetx sk, Sheetx sl, List<int> rows)
        {
            var check = job.Check;
            check.ImportId = job.ImportId; check.FileName = job.FileName; check.ExpiresAt = job.ExpiresAt; check.Total = rows.Count;
            var errorsByRef = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            void Err(Sheetx s, string sheet, int row, string? column, string message, string? reference)
            {
                check.ListError.Add(new CustomerImportErrorModel { Sheet = sheet, Row = row, Column = column, Message = message, Ref = reference });
                job.Cells.Add((sheet, row, column == null ? 0 : s.Col(column), message));
                if (reference != null) errorsByRef[reference] = errorsByRef.GetValueOrDefault(reference) + 1;
            }
            var options = await customerService.GetFormOptions();
            var assignees = options.Data?.ListAssignee ?? [];
            var industry = CustomerCatalogs.Industry.Select(x => (x.Code, x.Name)).ToList();
            var size = CustomerCatalogs.CompanySize.Select(x => (x.Code, x.Name)).ToList();
            var source = CustomerCatalogs.Source.Select(x => (x.Code, x.Name)).ToList();
            var refs = new Dictionary<string, CustomerImportItem>(StringComparer.OrdinalIgnoreCase);
            var refList = new List<CustomerImportItem>();
            var useHq = new Dictionary<CustomerImportItem, bool>();

            foreach (int r in rows)
            {
                string? reference = sc.Text(r, "Mã tham chiếu");
                if (reference == null) { Err(sc, SheetCustomer, r, "Mã tham chiếu", ConstantHelper.Message.CustomerImportRefRequired, null); continue; }
                if (refs.TryGetValue(reference, out var dup)) { Err(sc, SheetCustomer, r, "Mã tham chiếu", string.Format(ConstantHelper.Message.CustomerImportRefDuplicate, reference, dup.Row), null); continue; }
                var req = new CustomerRequest();
                var item = new CustomerImportItem { Ref = reference, Row = r, Request = req };
                refs[reference] = item; refList.Add(item);
                req.CustomerType = Pick(sc.Text(r, "Loại KH"), TypeItems, out bool badType) ?? (badType ? null : CustomerTypes.Business);
                if (badType) Err(sc, SheetCustomer, r, "Loại KH", string.Format(ConstantHelper.Message.CustomerImportNotInCatalog, sc.Text(r, "Loại KH")), reference);
                req.TaxCode = sc.Text(r, "MST/CCCD");
                req.Name = sc.Text(r, "Tên KH");
                req.DisplayName = sc.Text(r, "Tên giao dịch");
                req.PhoneNumber = CustomerRules.NormalizePhone(sc.Text(r, "Điện thoại"));
                req.Email = sc.Text(r, "Email");
                req.Address = sc.Text(r, "Địa chỉ");
                req.BusinessRegistrationNumber = sc.Text(r, "Số ĐKKD");
                req.RegistrationPlace = sc.Text(r, "Nơi cấp");
                req.RegistrationDate = ParseDate(sc.Ws.Cell(r, sc.Col("Ngày cấp ĐKKD")), sc.Text(r, "Ngày cấp ĐKKD"), out bool badDate);
                if (badDate) Err(sc, SheetCustomer, r, "Ngày cấp ĐKKD", ConstantHelper.Message.CustomerImportDateInvalid, reference);
                void Cat(string header, List<(string, string)> items, Action<string?> set)
                {
                    string? v = sc.Text(r, header);
                    set(Pick(v, items, out bool bad));
                    if (bad) Err(sc, SheetCustomer, r, header, string.Format(ConstantHelper.Message.CustomerImportNotInCatalog, v), reference);
                }
                Cat("Ngành", industry, v => req.Industry = v);
                Cat("Quy mô", size, v => req.CompanySize = v);
                Cat("Nguồn", source, v => req.Source = v);
                Cat("Trạng thái", [.. StatusItems], v => req.Status = v ?? "Active");
                string? owner = sc.Text(r, "NV phụ trách");
                if (owner != null)
                {
                    var a = assignees.FirstOrDefault(x => Fold(x.Hint) == Fold(owner) || Fold(x.Name) == Fold(owner));
                    if (a == null) Err(sc, SheetCustomer, r, "NV phụ trách", string.Format(ConstantHelper.Message.CustomerImportNotInCatalog, owner), reference);
                    else req.UserAssignId = Guid.Parse(a.Code);
                }
                string? hq = sc.Text(r, "Dùng địa chỉ làm điểm giao");
                useHq[item] = hq == null || !(Fold(hq) is "khong" or "0" or "no" or "false");
                req.ListContact = [];
                req.ListLocation = [];
            }

            var contactRows = new Dictionary<CustomerImportItem, List<int>>();
            foreach (int r in DataRows(sk))
            {
                string? reference = sk.Text(r, "Mã tham chiếu");
                if (reference == null || !refs.TryGetValue(reference, out var item))
                {
                    Err(sk, SheetContact, r, "Mã tham chiếu", reference == null ? ConstantHelper.Message.CustomerImportRefRequired : string.Format(ConstantHelper.Message.CustomerImportRefNotFound, reference), reference);
                    continue;
                }
                var roles = new List<string>();
                if (Marked(sk.Text(r, "Đại diện PL"))) roles.Add(CustomerRules.LegalRep);
                if (Marked(sk.Text(r, "Chủ DN"))) roles.Add(CustomerRules.Owner);
                if (Marked(sk.Text(r, "Người liên hệ"))) roles.Add(CustomerRules.Contact);
                item.Request.ListContact!.Add(new CustomerContactItemRequest
                {
                    FullName = sk.Text(r, "Họ tên"), Roles = roles.Count == 0 ? null : string.Join(",", roles), Position = sk.Text(r, "Chức vụ"),
                    Phone = sk.Text(r, "SĐT"), Email = sk.Text(r, "Email"), IsPrimary = Marked(sk.Text(r, "Liên hệ chính")) ? true : null,
                });
                (contactRows.TryGetValue(item, out var l) ? l : contactRows[item] = []).Add(r);
            }
            var locationRows = new Dictionary<CustomerImportItem, List<int>>();
            foreach (int r in DataRows(sl))
            {
                string? reference = sl.Text(r, "Mã tham chiếu");
                if (reference == null || !refs.TryGetValue(reference, out var item))
                {
                    Err(sl, SheetLocation, r, "Mã tham chiếu", reference == null ? ConstantHelper.Message.CustomerImportRefRequired : string.Format(ConstantHelper.Message.CustomerImportRefNotFound, reference), reference);
                    continue;
                }
                var from = ParseTime(sl.Ws.Cell(r, sl.Col("Giờ nhận từ")), sl.Text(r, "Giờ nhận từ"), out bool b1);
                var to = ParseTime(sl.Ws.Cell(r, sl.Col("Giờ nhận đến")), sl.Text(r, "Giờ nhận đến"), out bool b2);
                if (b1) Err(sl, SheetLocation, r, "Giờ nhận từ", ConstantHelper.Message.CustomerImportTimeInvalid, reference);
                if (b2) Err(sl, SheetLocation, r, "Giờ nhận đến", ConstantHelper.Message.CustomerImportTimeInvalid, reference);
                item.Request.ListLocation!.Add(new CustomerLocationItemRequest
                {
                    Name = sl.Text(r, "Tên điểm giao"), Address = sl.Text(r, "Địa chỉ"), ContactName = sl.Text(r, "Người nhận"), ContactPhone = sl.Text(r, "SĐT nhận"),
                    DeliveryWindowFrom = from, DeliveryWindowTo = to, IsDefault = Marked(sl.Text(r, "Mặc định")) ? true : null, Status = "Active",
                });
                (locationRows.TryGetValue(item, out var l) ? l : locationRows[item] = []).Add(r);
            }

            // Trùng với DB (không là lỗi – "Đã tồn tại").
            var taxes = refList.Select(x => CustomerRules.Clean(x.Request.TaxCode)).Where(x => x != null).Distinct().ToList();
            var inDb = await _unitOfWork.DbContext.Customer.AsNoTracking()
                .Where(x => !x.IsDeleted && (taxes.Contains(x.TaxCode) || taxes.Contains(x.IdentityNumber)))
                .Select(x => new { x.Id, x.Code, x.Name, x.TaxCode, x.IdentityNumber, x.CustomerType }).ToListAsync();
            // Người liên hệ đã có của khách đang tồn tại: (tên đã gấp, SĐT chuẩn hóa) – cùng luật CustomerService khi ghi (khớp tên, có SĐT thì SĐT phải khớp).
            var dbContacts = new Dictionary<Guid, List<(string Name, string? Phone)>>();
            var existIds = inDb.Select(x => x.Id).ToList();
            foreach (var c in await _unitOfWork.DbContext.CustomerContact.AsNoTracking().Where(x => existIds.Contains(x.CustomerId) && !x.IsDeleted).Select(x => new { x.CustomerId, x.FullName, x.Name, x.Phone }).ToListAsync())
            {
                (dbContacts.TryGetValue(c.CustomerId, out var set) ? set : dbContacts[c.CustomerId] = []).Add((Fold(c.FullName ?? c.Name), CustomerRules.NormalizePhone(c.Phone)));
            }
            var seenTax = new Dictionary<string, int>();
            string[] mainCols = ["MST/CCCD", "Tên KH", "Điện thoại", "Địa chỉ", "Email", "Ngày cấp ĐKKD"];
            string MainCol(string field) => field switch { "TaxCode" => mainCols[0], "Name" => mainCols[1], "PhoneNumber" => mainCols[2], "Address" => mainCols[3], "Email" => mainCols[4], "RegistrationDate" => mainCols[5], _ => mainCols[0] };
            string Strip(string m) => Regex.Replace(m, @"^(Người liên hệ|Điểm giao) dòng \d+: ", string.Empty);
            foreach (var item in refList)
            {
                var req = item.Request;
                if (req.CustomerType == null) continue;
                string type = req.CustomerType;
                var errors = CustomerRules.CheckMain(type, req.TaxCode, req.Name, req.PhoneNumber, req.Address, req.Email, req.RegistrationDate, clock.Today);
                foreach (var e in errors) Err(sc, SheetCustomer, item.Row, MainCol(e.Field), e.Message, item.Ref);
                var ce = new List<CustomerRuleError>();
                var cRows = contactRows.GetValueOrDefault(item) ?? [];
                req.ListContact = CustomerRules.CheckContacts(type, req.ListContact, ce);
                foreach (var e in ce)
                {
                    var mm = Regex.Match(e.Field, @"^ListContact\[(\d+)\]\.(\w+)$");
                    int row = mm.Success && int.Parse(mm.Groups[1].Value) < cRows.Count ? cRows[int.Parse(mm.Groups[1].Value)] : cRows.FirstOrDefault(item.Row);
                    string col = mm.Success ? mm.Groups[2].Value switch { "FullName" => "Họ tên", "Roles" => "Người liên hệ", "Phone" => "SĐT", "Email" => "Email", _ => "Họ tên" } : "Mã tham chiếu";
                    Err(sk, SheetContact, row, col, Strip(e.Message), item.Ref);
                }
                var le = new List<CustomerRuleError>();
                var lRows = locationRows.GetValueOrDefault(item) ?? [];
                req.ListLocation = CustomerRules.CheckLocations(req.ListLocation, le);
                foreach (var e in le)
                {
                    var mm = Regex.Match(e.Field, @"^ListLocation\[(\d+)\]\.(\w+)$");
                    int row = mm.Success && int.Parse(mm.Groups[1].Value) < lRows.Count ? lRows[int.Parse(mm.Groups[1].Value)] : lRows.FirstOrDefault(item.Row);
                    string col = mm.Success ? mm.Groups[2].Value switch { "Name" => "Tên điểm giao", "Address" => "Địa chỉ", "ContactPhone" => "SĐT nhận", "DeliveryWindowTo" or "DeliveryWindowFrom" => "Giờ nhận đến", _ => "Tên điểm giao" } : "Mặc định";
                    Err(sl, SheetLocation, row, col, Strip(e.Message), item.Ref);
                }
                string? tax = CustomerRules.Clean(req.TaxCode);
                if (tax != null)
                {
                    if (seenTax.TryGetValue(tax, out int firstRow)) Err(sc, SheetCustomer, item.Row, "MST/CCCD", string.Format(ConstantHelper.Message.CustomerImportTaxDuplicate, tax, firstRow), item.Ref);
                    else seenTax[tax] = item.Row;
                    bool ind = type == CustomerTypes.Individual;
                    var hit = ind
                        ? inDb.FirstOrDefault(x => x.CustomerType == CustomerTypes.Individual && (CustomerRules.IsIdentity(tax) ? x.IdentityNumber == tax : x.TaxCode == tax))
                        : inDb.FirstOrDefault(x => x.CustomerType != CustomerTypes.Individual && x.TaxCode == tax);
                    if (hit != null) { item.ExistingId = hit.Id; item.ExistingCode = hit.Code; }
                }
                // Q1 (LOC-1): người nhận điểm giao của khách DN phải là người liên hệ (trong file, hoặc đã có ở khách đang tồn tại);
                // có ghi SĐT nhận thì phải khớp SĐT người liên hệ cùng tên – như CustomerService khi ghi (trước đây chỉ khớp tên → Kiểm tra báo hợp lệ nhưng Xác nhận lỗi).
                if (type == CustomerTypes.Business)
                {
                    var people = req.ListContact.Select(x => (Name: Fold(x.FullName), Phone: CustomerRules.NormalizePhone(x.Phone))).ToList();
                    if (item.ExistingId is { } eid && dbContacts.TryGetValue(eid, out var dbn)) people.AddRange(dbn);
                    for (int i = 0; i < req.ListLocation.Count; i++)
                    {
                        string? rc = req.ListLocation[i].ContactName, rp = CustomerRules.NormalizePhone(req.ListLocation[i].ContactPhone);
                        int row = i < lRows.Count ? lRows[i] : item.Row;
                        if (rc == null) continue;
                        var byName = people.Where(p => p.Name == Fold(rc)).ToList();
                        if (byName.Count == 0)
                            Err(sl, SheetLocation, row, "Người nhận", string.Format(ConstantHelper.Message.CustomerImportRecipientNotContact, rc), item.Ref);
                        else if (rp != null && !byName.Any(p => p.Phone == null || p.Phone == rp))
                            Err(sl, SheetLocation, row, "SĐT nhận", string.Format(ConstantHelper.Message.CustomerImportRecipientPhoneMismatch, req.ListLocation[i].ContactPhone, rc, string.Join(", ", byName.Select(p => p.Phone))), item.Ref);
                    }
                }
                // "Dùng địa chỉ làm điểm giao" (mặc định Có): thêm điểm Trụ sở / Nhà riêng nếu file chưa có điểm cùng địa chỉ.
                if (useHq[item] && req.Address != null && !req.ListLocation.Any(x => Fold(x.Address) == Fold(req.Address)))
                {
                    bool hasDefault = req.ListLocation.Any(x => x.IsDefault == true);
                    if (!hasDefault) req.ListLocation.ForEach(x => x.IsDefault = false);
                    req.ListLocation.Insert(0, new CustomerLocationItemRequest { Name = type == CustomerTypes.Individual ? "Nhà riêng" : "Trụ sở", Address = req.Address.Trim(), IsDefault = !hasDefault, Status = "Active" });
                }
            }
            foreach (var item in refList)
            {
                item.Valid = item.Request.CustomerType != null && !errorsByRef.ContainsKey(item.Ref);
            }
            check.Error = rows.Count - refList.Count(x => x.Valid);
            check.Valid = refList.Count(x => x.Valid);
            check.Existing = refList.Count(x => x.Valid && x.ExistingId != null);
            var names2 = inDb.ToDictionary(x => x.Id, x => x.Name);
            check.ListPreview = [.. refList.Where(x => x.Valid).Take(20).Select(x => new CustomerImportPreviewModel
            {
                Ref = x.Ref, Row = x.Row, Name = x.Request.Name, TaxCode = x.Request.TaxCode, CustomerType = x.Request.CustomerType,
                ContactCount = x.Request.ListContact?.Count ?? 0, LocationCount = x.Request.ListLocation?.Count ?? 0,
                Existing = x.ExistingId != null, ExistingCode = x.ExistingCode, ExistingName = x.ExistingId is { } id ? names2.GetValueOrDefault(id) : null,
            })];
            check.ListError = [.. check.ListError.OrderBy(x => Array.IndexOf(new[] { SheetCustomer, SheetContact, SheetLocation }, x.Sheet)).ThenBy(x => x.Row)];
            job.Items.AddRange(refList);
        }

        // ============================================================ File lỗi
        /// <summary>File người dùng tải lên + cột "Lỗi" ở mỗi sheet, tô đỏ ô sai.</summary>
        public byte[]? BuildCustomerErrorFile(Guid importId)
        {
            var job = importStore.Get(importId);
            if (job == null) return null;
            using var wb = new XLWorkbook(new MemoryStream(job.File));
            foreach (var group in job.Cells.GroupBy(x => x.Sheet))
            {
                if (!wb.TryGetWorksheet(group.Key, out var ws)) continue;
                int errCol = (ws.Row(1).LastCellUsed()?.Address.ColumnNumber ?? 1) + 1;
                ws.Cell(1, errCol).Value = "Lỗi";
                ws.Cell(1, errCol).Style.Font.Bold = true;
                ws.Cell(1, errCol).Style.Fill.BackgroundColor = XLColor.FromHtml("#FDE2DF");
                ws.Column(errCol).Width = 60;
                foreach (var row in group.GroupBy(x => x.Row))
                {
                    ws.Cell(row.Key, errCol).Value = string.Join("; ", row.Select(x => x.Message).Distinct());
                    ws.Cell(row.Key, errCol).Style.Font.FontColor = XLColor.FromHtml("#B42318");
                    foreach (var c in row.Where(x => x.Col > 0)) ws.Cell(row.Key, c.Col).Style.Fill.BackgroundColor = XLColor.FromHtml("#F8B4AC");
                }
            }
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        // ============================================================ Xác nhận nhập
        /// <summary>
        /// CUST-1.B (D-205 k): mode SKIP (mặc định – khách đã tồn tại bỏ qua) / UPDATE (ghi đè trường có giá trị, thêm liên hệ / điểm giao, không xóa).
        /// Chặn xác nhận 2 lần. Số khách cần xử lý &gt; BackgroundThreshold → đưa vào hàng đợi nền, trả trạng thái Queued.
        /// </summary>
        public async Task<IResult<CustomerImportStatusModel>> CommitCustomerImport(Guid importId, string? mode, bool onlyValid)
        {
            var job = importStore.Get(importId);
            if (job == null || (job.Status == "Checked" && job.ExpiresAt < clock.Now)) return Result<CustomerImportStatusModel>.Fail(ConstantHelper.Message.CustomerImportExpired);
            if (job.Check.Error > 0 && !onlyValid) return Result<CustomerImportStatusModel>.Fail(string.Format(ConstantHelper.Message.CustomerImportHasErrors, job.Check.Error));
            if (job.Check.Valid == 0) return Result<CustomerImportStatusModel>.Fail(ConstantHelper.Message.CustomerImportNothing);
            if (!job.TryBeginCommit()) return Result<CustomerImportStatusModel>.Fail(ConstantHelper.Message.CustomerImportCommitted);
            job.Mode = string.Equals(mode, "UPDATE", StringComparison.OrdinalIgnoreCase) ? "UPDATE" : "SKIP";
            job.ToProcess = job.Check.Valid;
            if (job.ToProcess > importOptions.Value.BackgroundThreshold)
            {
                job.Status = "Queued";
                await importStore.Queue.Writer.WriteAsync(job.ImportId);
                return Result<CustomerImportStatusModel>.Success(job.ToStatus(), string.Format(ConstantHelper.Message.CustomerImportQueued, job.ToProcess));
            }
            await RunCustomerImport(job);
            var st = job.ToStatus();
            return Result<CustomerImportStatusModel>.Success(st, string.Format(ConstantHelper.Message.CustomerImportDone, st.Created, st.Updated, st.Skipped, st.Failed));
        }

        /// <summary>Chạy nhập (trong request hoặc từ CustomerImportWorker – cùng scope DI, người thao tác = người tải file).</summary>
        public async Task RunCustomerImport(CustomerImportJob job)
        {
            job.Status = "Running";
            var db = _unitOfWork.DbContext;
            try
            {
                foreach (var item in job.Items.Where(x => x.Valid))
                {
                    try
                    {
                        string? error;
                        Guid customerId;
                        string action;
                        if (item.ExistingId is { } eid)
                        {
                            if (job.Mode != "UPDATE") { Interlocked.Increment(ref job.Skipped); continue; }
                            var req = await BuildUpdateRequestAsync(eid, item.Request);
                            var res = await customerService.Save(req, ConstantHelper.TypeSave.Update);
                            error = res.ResponseCode == (int)HttpStatusCode.OK ? null : res.ResponseMessage;
                            customerId = eid; action = ImportActionUpdated;
                        }
                        else
                        {
                            item.Request.Id = Guid.NewGuid();
                            item.Request.SaveContacts = true;
                            item.Request.SaveLocations = true;
                            var res = await customerService.Save(item.Request, ConstantHelper.TypeSave.Insert);
                            error = res.ResponseCode == (int)HttpStatusCode.OK ? null : res.ResponseMessage;
                            customerId = item.Request.Id.Value; action = ImportActionCustomer;
                        }
                        db.ChangeTracker.Clear();   // khách lỗi đã lùi transaction – không để bản ghi dở bị ghi ở khách sau
                        if (error != null)
                        {
                            Interlocked.Increment(ref job.Failed);
                            job.ListFailed.Add(new CustomerImportErrorModel { Sheet = SheetCustomer, Row = item.Row, Ref = item.Ref, Message = error });
                            continue;
                        }
                        db.AuditChange.Add(new AuditChange
                        {
                            Id = Guid.NewGuid(), IdChange = customerId, EntityName = ImportEntity, Action = action, CreatedDate = clock.Now, CreatedBy = job.UserId, IsDeleted = false,
                            Changes = JsonSerializer.Serialize(new { importId = job.ImportId, reference = item.Ref, row = item.Row }),
                        });
                        await db.SaveChangesAsync();
                        db.ChangeTracker.Clear();
                        if (action == ImportActionCustomer) Interlocked.Increment(ref job.Created); else Interlocked.Increment(ref job.Updated);
                    }
                    catch (Exception ex)
                    {
                        db.ChangeTracker.Clear();
                        Log.Error(string.Concat("[", GetType().Name, "]", " RunCustomerImport ", item.Ref, ": ", ex.ToString()));
                        Interlocked.Increment(ref job.Failed);
                        job.ListFailed.Add(new CustomerImportErrorModel { Sheet = SheetCustomer, Row = item.Row, Ref = item.Ref, Message = ConstantHelper.Message.InternalServer });
                    }
                    finally
                    {
                        Interlocked.Increment(ref job.Processed);
                    }
                }
                job.Status = "Done";
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RunCustomerImport: ", ex.ToString()));
                job.Status = "Failed";
            }
            job.FinishedAt = clock.Now;
            try
            {
                db.ChangeTracker.Clear();
                var st = job.ToStatus();
                db.AuditChange.Add(new AuditChange
                {
                    Id = Guid.NewGuid(), IdChange = job.ImportId, EntityName = ImportEntity, Action = ImportActionSummary, CreatedDate = clock.Now, CreatedBy = job.UserId, IsDeleted = false,
                    Changes = JsonSerializer.Serialize(new
                    {
                        importId = job.ImportId, userName = job.UserName, at = job.CreatedAt, finishedAt = job.FinishedAt, fileName = job.FileName, status = job.Status, mode = job.Mode,
                        total = job.Check.Total, valid = job.Check.Valid, error = job.Check.Error, existing = job.Check.Existing,
                        created = st.Created, updated = st.Updated, skipped = st.Skipped, failed = st.Failed,
                    }),
                });
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RunCustomerImport summary: ", ex.ToString()));
            }
        }

        private static readonly PropertyInfo[] RequestProps = typeof(CustomerRequest).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        /// <summary>Khách đã tồn tại + Cập nhật: giữ dữ liệu đang có, ghi đè trường file có giá trị; liên hệ / điểm giao đang có giữ nguyên, thêm dòng mới (khác tên).</summary>
        private async Task<CustomerRequest> BuildUpdateRequestAsync(Guid id, CustomerRequest file)
        {
            var db = _unitOfWork.DbContext;
            var c = await db.Customer.AsNoTracking().FirstAsync(x => x.Id == id);
            var req = new CustomerRequest();
            foreach (var p in RequestProps)
            {
                var src = typeof(Customer).GetProperty(p.Name);
                if (src != null && p.CanWrite && p.PropertyType.IsAssignableFrom(src.PropertyType)) p.SetValue(req, src.GetValue(c));
            }
            foreach (var p in RequestProps.Where(x => x.CanWrite && x.Name is not ("Id" or "ListContact" or "ListLocation" or "SaveContacts" or "SaveLocations" or "CustomerType")))
            {
                object? v = p.GetValue(file);
                if (v is string s ? !string.IsNullOrWhiteSpace(s) : v != null) p.SetValue(req, v);
            }
            req.Id = id;
            req.CustomerType = c.CustomerType;
            if (CustomerTypes.Effective(c.CustomerType) == CustomerTypes.Individual)
            {
                // Q2: 1 ô CCCD / MST – giữ giấy tờ đang có ở ô còn lại.
                if (CustomerRules.IsIdentity(file.TaxCode)) { req.IdentityNumber = file.TaxCode; req.TaxCode = c.TaxCode; }
            }
            var contacts = await db.CustomerContact.AsNoTracking().Where(x => x.CustomerId == id && !x.IsDeleted && (x.Status == null || x.Status == Active)).OrderBy(x => x.SortOrder).ToListAsync();
            req.ListContact = [.. contacts.Select(x => new CustomerContactItemRequest { Id = x.Id, FullName = x.FullName ?? x.Name, Roles = x.Roles ?? CustomerRules.Contact, Position = x.Position, Phone = x.Phone, Email = x.Email, IsPrimary = x.IsPrimary })];
            bool hasPrimary = req.ListContact.Any(x => x.IsPrimary == true);
            foreach (var n in file.ListContact ?? [])
            {
                if (req.ListContact.Any(x => Fold(x.FullName) == Fold(n.FullName))) continue;
                if (hasPrimary) n.IsPrimary = false;
                req.ListContact.Add(n);
            }
            if (CustomerTypes.Effective(c.CustomerType) == CustomerTypes.Individual) req.ListContact = null;
            var locations = await db.CustomerDeliveryLocation.AsNoTracking().Where(x => x.CustomerId == id && !x.IsDeleted && (x.Status == null || x.Status == Active)).OrderBy(x => x.SortOrder).ToListAsync();
            req.ListLocation = [.. locations.Select(x => new CustomerLocationItemRequest { Id = x.Id, Name = x.Name, Address = x.Address, ContactName = x.ContactName, ContactPhone = x.ContactPhone, DeliveryWindowFrom = x.DeliveryWindowFrom, DeliveryWindowTo = x.DeliveryWindowTo, IsDefault = x.IsDefault, Status = Active })];
            bool hasDefault = req.ListLocation.Any(x => x.IsDefault == true);
            foreach (var n in file.ListLocation ?? [])
            {
                if (req.ListLocation.Any(x => Fold(x.Name) == Fold(n.Name) || Fold(x.Address) == Fold(n.Address))) continue;
                if (hasDefault) n.IsDefault = false;
                req.ListLocation.Add(n);
            }
            req.SaveContacts = req.ListContact != null;
            req.SaveLocations = true;
            return req;
        }

        // ============================================================ Tiến độ · lịch sử
        public IResult<CustomerImportStatusModel> GetCustomerImportStatus(Guid importId)
        {
            var job = importStore.Get(importId);
            return job == null ? Result<CustomerImportStatusModel>.Fail(ConstantHelper.Message.CustomerImportExpired) : Result<CustomerImportStatusModel>.Success(job.ToStatus(), ConstantHelper.Message.GetAllSuccessfully);
        }

        /// <summary>Lịch sử nhập: lần đang chạy (bộ nhớ) + 50 lần gần nhất đã ghi AuditChange (EntityName = CustomerImport, Action = ImportSummary).</summary>
        public async Task<IResults<CustomerImportStatusModel>> GetCustomerImportHistory()
        {
            var list = importStore.Active().Select(x => x.ToStatus()).ToList();
            var rows = await _unitOfWork.DbContext.AuditChange.AsNoTracking().Where(x => x.EntityName == ImportEntity && x.Action == ImportActionSummary && !x.IsDeleted)
                .OrderByDescending(x => x.CreatedDate).Take(50).Select(x => x.Changes).ToListAsync();
            foreach (var json in rows)
            {
                try
                {
                    using var doc = JsonDocument.Parse(json ?? "{}");
                    var e = doc.RootElement;
                    int I(string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
                    string? S(string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                    DateTime? D(string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String && v.TryGetDateTime(out var d) ? d : null;
                    list.Add(new CustomerImportStatusModel
                    {
                        ImportId = Guid.TryParse(S("importId"), out var g) ? g : Guid.Empty, FileName = S("fileName"), UserName = S("userName"), Status = S("status") ?? "Done", Mode = S("mode"),
                        CreatedAt = D("at"), FinishedAt = D("finishedAt"), Total = I("total"), ToProcess = I("valid"), Processed = I("valid"), Created = I("created"), Updated = I("updated"),
                        Skipped = I("skipped"), Failed = I("failed"), CheckError = I("error"),
                    });
                }
                catch (JsonException)
                {
                }
            }
            return new Results<CustomerImportStatusModel> { ResponseCode = (int)HttpStatusCode.OK, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count };
        }

        /// <summary>Khách tạo / cập nhật qua 1 lần nhập (lọc danh sách khách "Nhập lần …").</summary>
        public async Task<IResults<Guid>> GetCustomerImportIds(Guid importId)
        {
            string key = importId.ToString();
            var ids = await _unitOfWork.DbContext.AuditChange.AsNoTracking()
                .Where(x => x.EntityName == ImportEntity && (x.Action == ImportActionCustomer || x.Action == ImportActionUpdated) && !x.IsDeleted && x.Changes != null && x.Changes.Contains(key))
                .Select(x => x.IdChange).Distinct().ToListAsync();
            var list = ids.Where(x => x != null).Select(x => x!.Value).ToList();
            return new Results<Guid> { ResponseCode = (int)HttpStatusCode.OK, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = list.Count };
        }
    }
}

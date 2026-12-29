#nullable enable
using System.Globalization;
using System.IO.Compression;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using ClosedXML.Excel;

namespace AppDelicare.Services.Implement
{
    /// <summary>Tệp đã đọc: dòng theo bảng + lỗi ở từng ô (chưa so với dữ liệu hệ thống).</summary>
    public sealed class MasterImportFile
    {
        public Dictionary<string, List<MasterImportRow>> Rows { get; } = [];
        public List<MasterImportRowModel> Errors { get; } = [];
        public DateTime? GoLiveDate { get; set; }
        /// <summary>Lỗi cả tệp (thiếu cột, cột trùng tên, không có bảng nào) → từ chối tệp.</summary>
        public string? FileError { get; set; }
        /// <summary>Ô có lỗi kiểu dữ liệu – không báo thêm "thiếu" cho cùng ô.</summary>
        public HashSet<(string Table, int Row, string Column)> BadCells { get; } = [];
    }

    /// <summary>
    /// NAP-1.1: đọc bộ mẫu. Nhận bảng theo tên sheet, cột theo tiêu đề (đổi thứ tự cột vẫn đọc đúng). Bỏ dòng ví dụ ngay dưới tiêu đề và dòng trống.
    /// Chỉ kiểm kiểu ô; luật nghiệp vụ ở MasterImportChecker.
    /// </summary>
    public static class MasterImportReader
    {
        private const int MaxRowsPerTable = 20000;
        private const long MaxUnzipped = 400L * 1024 * 1024;
        private const string ExampleMark = "Dòng ví dụ";

        public static MasterImportFile Read(byte[] content)
        {
            var file = new MasterImportFile();
            try
            {
                using var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
                if (zip.Entries.Sum(e => e.Length) > MaxUnzipped)
                {
                    file.FileError = "Tệp quá lớn sau khi giải nén. Hãy dùng đúng bộ mẫu và dán giá trị, không dán cả định dạng.";
                    return file;
                }
                using var wb = new XLWorkbook(new MemoryStream(content));
                file.GoLiveDate = GoLive(wb);
                foreach (var table in MasterImportSchema.Tables)
                {
                    var sheets = wb.Worksheets.Where(s => IsSheet(s.Name, table)).ToList();
                    if (sheets.Count > 1)
                    {
                        file.FileError = $"Tệp có {sheets.Count} sheet cho bảng {table.Code} – {table.Name}: {string.Join(", ", sheets.Select(s => s.Name))}. Chỉ giữ một sheet.";
                        return file;
                    }
                    if (sheets.Count == 1 && ReadSheet(sheets[0], table, file) is { } error)
                    {
                        file.FileError = error;
                        return file;
                    }
                }
            }
            catch (Exception ex) when (ex is InvalidDataException or FormatException or ArgumentException or KeyNotFoundException or NullReferenceException or InvalidOperationException or System.Xml.XmlException)
            {
                Serilog.Log.Warning("MasterImport: không mở được tệp ({Type})", ex.GetType().Name);
                file.FileError = "Không mở được tệp. Hãy mở lại bằng Excel, lưu dạng .xlsx rồi tải lên.";
                return file;
            }
            if (file.Rows.Values.Sum(r => r.Count) == 0)
            {
                file.FileError = "Tệp chưa có dòng dữ liệu nào. Nhập từ dòng 6 của mỗi sheet (dòng 5 là ví dụ, không nạp).";
            }
            return file;
        }

        private static bool IsSheet(string name, MasterImportTable table)
        {
            string n = name.Trim();
            return n.Equals(table.Sheet, StringComparison.OrdinalIgnoreCase) || n.Equals(table.Code, StringComparison.Ordinal) || n.StartsWith(table.Code + "_", StringComparison.Ordinal);
        }

        private static DateTime? GoLive(XLWorkbook wb)
        {
            if (!wb.TryGetWorksheet("HUONG_DAN", out var ws)) return null;
            return ToDate(Value(ws.Cell("C5"))) is (true, { } d) ? d : null;
        }

        /// <summary>Tiêu đề: bỏ dấu *, khoảng trắng thừa, xuống dòng.</summary>
        private static string Header(XLCellValue v) => v.IsText ? string.Join(' ', v.GetText().Replace("*", " ").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) : string.Empty;

        /// <summary>Ô công thức lấy kết quả Excel đã tính và lưu, không tự tính lại.</summary>
        private static XLCellValue Value(IXLCell cell) => cell.HasFormula ? cell.CachedValue : cell.Value;

        private static string? ReadSheet(IXLWorksheet ws, MasterImportTable table, MasterImportFile file)
        {
            int headerRow = 0;
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int r = 1; r <= 10 && headerRow == 0; r++)
            {
                var names = ws.Row(r).CellsUsed(XLCellsUsedOptions.Contents).Select(c => (Name: Header(Value(c)), Col: c.Address.ColumnNumber)).Where(x => x.Name.Length > 0).ToList();
                if (names.Count(n => table.Columns.Any(c => c.Name.Equals(n.Name, StringComparison.OrdinalIgnoreCase))) < Math.Min(2, table.Columns.Length)) continue;
                headerRow = r;
                foreach (var g in names.GroupBy(n => n.Name, StringComparer.OrdinalIgnoreCase))
                {
                    if (g.Count() > 1 && table.Columns.Any(c => c.Name.Equals(g.Key, StringComparison.OrdinalIgnoreCase)))
                    {
                        return $"Sheet {ws.Name} có {g.Count()} cột cùng tên \"{g.Key}\". Xóa cột thừa rồi tải lại.";
                    }
                    map[g.Key] = g.First().Col;
                }
            }
            if (headerRow == 0)
            {
                return $"Sheet {ws.Name} không có dòng tiêu đề như bộ mẫu. Hãy dùng đúng bộ mẫu, không đổi tên cột.";
            }
            var missing = table.Columns.Where(c => c.Required && !map.ContainsKey(c.Name)).Select(c => c.Name).ToList();
            if (missing.Count > 0)
            {
                return $"Sheet {ws.Name} thiếu cột bắt buộc: {string.Join(", ", missing)}. Hãy dùng đúng bộ mẫu, không đổi tên cột.";
            }
            var rows = new List<MasterImportRow>();
            int last = ws.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber() ?? headerRow;
            int checkCol = map.GetValueOrDefault("Kiểm tra");
            for (int r = headerRow + 1; r <= last; r++)
            {
                var cells = table.Columns.Where(c => map.ContainsKey(c.Name)).Select(c => (Column: c, Cell: ws.Cell(r, map[c.Name]))).Select(x => (x.Column, x.Cell, Value: Value(x.Cell))).ToList();
                if (cells.All(x => x.Value.IsBlank && !x.Cell.HasFormula || x.Value.IsText && string.IsNullOrWhiteSpace(x.Value.GetText()))) continue;
                if (r == headerRow + 1)
                {
                    bool example = checkCol > 0 && Value(ws.Cell(r, checkCol)) is { IsText: true } t && t.GetText().StartsWith(ExampleMark, StringComparison.OrdinalIgnoreCase);
                    if (!example)
                    {
                        file.Errors.Add(new MasterImportRowModel
                        {
                            Group = MasterImportGroup.Error, Table = table.Code, TableName = table.Name, Row = r, Rule = MasterImportRule.Rule,
                            Message = $"Dòng {r} là dòng ví dụ của bộ mẫu nên không nạp, nhưng đang có dữ liệu.", Fix = $"Chuyển dữ liệu xuống từ dòng {headerRow + 2}, để dòng {r} trống.",
                        });
                    }
                    continue;
                }
                if (rows.Count >= MaxRowsPerTable)
                {
                    return $"Sheet {ws.Name} có hơn {MaxRowsPerTable:N0} dòng. Hãy kiểm tra lại, bộ mẫu không dùng cho số dòng này.";
                }
                var row = new MasterImportRow { Row = r };
                foreach (var (column, cell, value) in cells)
                {
                    var (parsed, rule, message, fix) = Parse(column, cell, value);
                    if (rule != null)
                    {
                        file.BadCells.Add((table.Code, r, column.Name));
                        file.Errors.Add(new MasterImportRowModel
                        {
                            Group = MasterImportGroup.Error, Table = table.Code, TableName = table.Name, Row = r, Column = column.Name, Rule = rule, Value = Shown(value), Message = message, Fix = fix,
                        });
                    }
                    row.Values[column.Name] = parsed;
                }
                rows.Add(row);
            }
            if (rows.Count > 0) file.Rows[table.Code] = rows;
            return null;
        }

        private static string Shown(XLCellValue v) => v.IsError ? v.ToString(CultureInfo.InvariantCulture)
            : v.IsNumber ? Num(ImportCell.Dec(v.GetNumber())) : v.IsDateTime ? v.GetDateTime().ToString("dd/MM/yyyy") : v.IsText ? Cut(v.GetText().Trim()) : v.ToString(CultureInfo.InvariantCulture);

        private static string Cut(string s) => s.Length <= 100 ? s : s[..100] + "…";

        /// <summary>Số hiển thị kiểu Việt: 125.000 · 12,5.</summary>
        public static string Num(decimal d) => d.ToString("#,##0.######", Vi);
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        /// <summary>Số trong ô chữ (mã, SĐT gõ dạng số) → chữ, không dấu phân cách.</summary>
        private static string AsText(XLCellValue v) => (v.IsNumber ? ImportCell.Dec(v.GetNumber()).ToString("0.##########", CultureInfo.InvariantCulture)
            : v.IsDateTime ? v.GetDateTime().ToString("dd/MM/yyyy") : v.IsBoolean ? (v.GetBoolean() ? "Có" : "Không") : v.IsText ? v.GetText() : v.ToString(CultureInfo.InvariantCulture)).Trim();

        private static (object? Value, string? Rule, string? Message, string? Fix) Parse(MasterImportColumn column, IXLCell cell, XLCellValue v)
        {
            if (v.IsError) return (null, MasterImportRule.CellError, "Ô công thức đang bị lỗi.", "Sửa công thức hoặc dán lại dạng giá trị.");
            if (v.IsBlank)
            {
                return cell.HasFormula ? (null, MasterImportRule.CellError, "Ô là công thức chưa có kết quả.", "Mở bằng Excel, lưu lại, hoặc dán dạng giá trị.") : (null, null, null, null);
            }
            string text = AsText(v);
            if (text.Length == 0) return (null, null, null, null);
            switch (column.Type)
            {
                case MasterImportColumnType.Number:
                case MasterImportColumnType.Int:
                case MasterImportColumnType.Percent:
                {
                    decimal? d;
                    if (v.IsNumber)
                    {
                        d = ImportCell.Dec(v.GetNumber());
                        if (column.Type == MasterImportColumnType.Percent && ImportCell.IsPercentFormat(cell)) d *= 100m;
                    }
                    else if (v.IsText)
                    {
                        if (ImportCell.IsAmbiguous(text)) return (null, MasterImportRule.NumberText, "Số đang là chữ có dấu phân cách, có thể hiểu hai cách.", $"Gõ lại dạng số, vd {Digits(text)}.");
                        if (!(column.Type == MasterImportColumnType.Percent ? ImportCell.TryPercent(text, out d) : ImportCell.TryDecimal(text, out d)))
                            return (null, MasterImportRule.NumberInvalid, "Không phải số.", "Chỉ gõ số, không gõ đơn vị hay chữ.");
                    }
                    else return (null, MasterImportRule.NumberInvalid, "Không phải số.", "Chỉ gõ số, không gõ đơn vị hay chữ.");
                    d = Math.Round(d!.Value, 6);
                    if (column.Type == MasterImportColumnType.Int && d != Math.Truncate(d.Value)) return (null, MasterImportRule.NumberInvalid, "Phải là số nguyên.", "Bỏ phần lẻ.");
                    if (d < column.Min || d > column.Max)
                    {
                        string range = column.Max == null ? $"từ {Num(column.Min!.Value)} trở lên" : $"từ {Num(column.Min!.Value)} đến {Num(column.Max.Value)}";
                        return (null, MasterImportRule.NumberRange, $"Ngoài khoảng cho phép ({range}).", "Sửa lại số.");
                    }
                    if (Math.Abs(d.Value) >= 100_000_000_000m) return (null, MasterImportRule.NumberRange, "Số quá lớn.", "Sửa lại số.");
                    return (d, null, null, null);
                }
                case MasterImportColumnType.Date:
                    return ToDate(v) is (true, { } date) && date.Year is >= 1900 and <= 2100 ? (date, null, null, null) : (null, MasterImportRule.DateInvalid, "Không phải ngày.", "Gõ ngày dạng ngày/tháng/năm, vd 28/12/2026.");
                case MasterImportColumnType.Time:
                    return ToTime(v) is { } time ? (time, null, null, null) : (null, MasterImportRule.TimeInvalid, "Không phải giờ.", "Gõ giờ:phút, vd 10:30.");
                case MasterImportColumnType.YesNo:
                    if (text.Equals("Có", StringComparison.OrdinalIgnoreCase)) return (true, null, null, null);
                    if (text.Equals("Không", StringComparison.OrdinalIgnoreCase)) return (false, null, null, null);
                    return (null, MasterImportRule.NotInList, "Chỉ nhận Có hoặc Không.", "Chọn lại trong danh sách.");
                case MasterImportColumnType.List:
                {
                    if (column.List!.TryGetValue(text, out string? code)) return (code, null, null, null);
                    if (column.List.Values.FirstOrDefault(x => x.Equals(text, StringComparison.OrdinalIgnoreCase)) is { } same) return (same, null, null, null);
                    return (null, MasterImportRule.NotInList, "Không có trong danh sách chọn.", "Chọn một trong: " + string.Join(", ", column.List.Keys.Take(12)) + (column.List.Count > 12 ? "…" : "."));
                }
                case MasterImportColumnType.Phone:
                    text = CustomerRules.NormalizePhone(text) ?? string.Empty;
                    break;
            }
            text = text.Normalize(System.Text.NormalizationForm.FormC);
            if (text.Length > column.MaxLength) return (null, MasterImportRule.Rule, $"Dài {text.Length} ký tự, tối đa {column.MaxLength}.", "Rút ngắn lại.");
            if (column.Type == MasterImportColumnType.Code && text.Any(char.IsWhiteSpace)) return (null, MasterImportRule.CodeFormat, "Mã không được có khoảng trắng.", "Sửa lại mã.");
            return (text, null, null, null);
        }

        private static string Digits(string text) => new([.. text.Where(char.IsDigit)]);

        private static (bool Ok, DateTime? Value) ToDate(XLCellValue v)
        {
            if (v.IsDateTime) return (true, v.GetDateTime().Date);
            if (v.IsNumber && v.GetNumber() is > 20000 and < 80000) return (true, DateTime.FromOADate(Math.Floor(v.GetNumber())));
            if (v.IsText && DateTime.TryParseExact(v.GetText().Trim(), ["d/M/yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "d-M-yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return (true, d);
            return (false, null);
        }

        private static TimeSpan? ToTime(XLCellValue v)
        {
            TimeSpan? t = v.IsTimeSpan ? v.GetTimeSpan() : v.IsDateTime ? v.GetDateTime().TimeOfDay : v.IsNumber && v.GetNumber() is >= 0 and < 1 ? TimeSpan.FromDays(v.GetNumber())
                : v.IsText && TimeSpan.TryParseExact(v.GetText().Trim().ToLowerInvariant().Replace('h', ':').TrimEnd(':'), [@"h\:m", @"hh\:mm", @"h\:mm\:ss", "%h"], CultureInfo.InvariantCulture, out var x) ? x : null;
            return t is { } s && s >= TimeSpan.Zero && s < TimeSpan.FromDays(1) ? TimeSpan.FromMinutes(Math.Round(s.TotalMinutes)) : null;
        }
    }
}

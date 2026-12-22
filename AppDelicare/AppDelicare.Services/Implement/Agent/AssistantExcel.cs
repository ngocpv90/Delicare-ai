using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AppDelicare.Model.Option;
using ClosedXML.Excel;

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>AI-29.2: 1 ô đã đọc – giá trị lưu sẵn (không tính lại công thức), công thức A1 / R1C1, lỗi, số lưu dạng chữ.</summary>
    public sealed class XlCell
    {
        public int R { get; init; }
        public int C { get; init; }
        public string Addr { get; init; } = string.Empty;
        /// <summary>decimal · DateTime · string · bool · null.</summary>
        public object? V { get; set; }
        /// <summary>Giá trị số dùng để cộng: ô số, hoặc ô chữ đọc được thành số (kiểu Việt Nam).</summary>
        public decimal? Num { get; set; }
        public DateTime? Date { get; set; }
        public string? Text { get; set; }
        public string? F { get; set; }
        public string? F1 { get; set; }
        public string? Err { get; set; }
        /// <summary>Ô Excel kiểu chữ nhưng nội dung là số (.csv thì không tính – mọi ô .csv là chữ).</summary>
        public bool NumText { get; set; }
        public bool HasFormula => F != null;
    }

    public sealed class XlColumn
    {
        public int C { get; init; }
        public string Letter { get; init; } = string.Empty;
        public string Header { get; set; } = string.Empty;
        /// <summary>so · ngay · chu · trong</summary>
        public string Kind { get; set; } = "trong";
        /// <summary>khach · ngay · ca · suat · don_gia · thanh_tien · sdt · cccd · email · tai_khoan · luong · ca_nhan · null</summary>
        public string? Role { get; set; }
        public bool Masked => Role is "sdt" or "cccd" or "email" or "tai_khoan";
        public bool Sensitive => Role is "luong" or "ca_nhan";
        public int Filled { get; set; }
        public int Formulas { get; set; }
    }

    public sealed class XlSheet
    {
        public string Name { get; init; } = string.Empty;
        public bool Hidden { get; init; }
        public int FirstRow { get; set; } = 1;
        public int LastRow { get; set; }
        public int LastCol { get; set; }
        /// <summary>Dòng tiêu đề (0 = không nhận ra).</summary>
        public int HeaderRow { get; set; }
        public List<XlColumn> Columns { get; } = [];
        public Dictionary<long, XlCell> Cells { get; } = [];
        public List<string> Merged { get; } = [];
        public HashSet<int> HiddenRows { get; } = [];
        public HashSet<int> HiddenCols { get; } = [];
        public XlCell? At(int r, int c) => Cells.TryGetValue(Key(r, c), out var x) ? x : null;
        public static long Key(int r, int c) => ((long)r << 20) | (uint)c;
        public XlColumn? Col(string role) => Columns.FirstOrDefault(c => c.Role == role);
        /// <summary>Dòng dữ liệu = sau tiêu đề tới dòng cuối có ô.</summary>
        public IEnumerable<int> DataRows => Enumerable.Range(HeaderRow + 1, Math.Max(0, LastRow - HeaderRow));
        public int DataRowCount => DataRows.Count(r => Columns.Any(c => At(r, c.C) is { } x && (x.V != null || x.HasFormula)));
    }

    public sealed class XlBook
    {
        public string Name { get; init; } = string.Empty;
        public List<XlSheet> Sheets { get; } = [];
        public int Formulas { get; set; }
        public int FormulasNoValue { get; set; }
        public List<string> Notes { get; } = [];
        public long Ms { get; set; }
        public int DataRows => Sheets.Sum(s => s.DataRowCount);
    }

    /// <summary>
    /// AI-29.2 (D-216 c): bộ đọc riêng (KHÔNG dùng KnowledgeExtract – mất công thức, lệch cột). Đọc giá trị Excel đã lưu (CachedValue), không tính lại công thức;
    /// công thức chưa có giá trị lưu → ghi rõ ở Notes. Số kiểu Việt Nam (1.234,5 · "12 triệu" · "(1.000)"), ngày dạng chữ (dd/MM/yyyy).
    /// </summary>
    public static class AssistantExcel
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static XlBook Read(byte[] data, string ext, string name, AgentFileOptions o)
        {
            var sw = Stopwatch.StartNew();
            var book = ext == ".csv" ? ReadCsv(AssistantFileSniff.DecodeCsv(data), name) : ReadXlsx(data, name, o);
            foreach (var s in book.Sheets) Shape(s);
            sw.Stop();
            book.Ms = sw.ElapsedMilliseconds;
            if (book.FormulasNoValue > 0)
            {
                book.Notes.Add($"{book.FormulasNoValue} công thức chưa có kết quả lưu sẵn trong tệp – trợ lý không tính lại các công thức này (mở bằng Excel, lưu lại rồi tải lên)");
            }
            return book;
        }

        private static XlBook ReadXlsx(byte[] data, string name, AgentFileOptions o)
        {
            var book = new XlBook { Name = name };
            using var wb = new XLWorkbook(new MemoryStream(data, false));
            int cells = 0;
            foreach (var ws in wb.Worksheets)
            {
                if (book.Sheets.Count >= o.MaxSheets)
                {
                    book.Notes.Add($"Tệp có hơn {o.MaxSheets} sheet – chỉ đọc {o.MaxSheets} sheet đầu");
                    break;
                }
                var sh = new XlSheet { Name = ws.Name, Hidden = ws.Visibility != XLWorksheetVisibility.Visible };
                foreach (var c in ws.CellsUsed(XLCellsUsedOptions.Contents))
                {
                    if (++cells > o.MaxCells)
                    {
                        book.Notes.Add($"Tệp có hơn {o.MaxCells:N0} ô dữ liệu – phần sau bị bỏ qua");
                        break;
                    }
                    int r = c.Address.RowNumber, col = c.Address.ColumnNumber;
                    var x = new XlCell { R = r, C = col, Addr = c.Address.ToString() ?? string.Empty };
                    XLCellValue v;
                    if (c.HasFormula)
                    {
                        x.F = "=" + c.FormulaA1;
                        try { x.F1 = c.FormulaR1C1; } catch (Exception) { x.F1 = null; }
                        book.Formulas++;
                        v = c.CachedValue;
                        if (v.IsBlank) book.FormulasNoValue++;
                    }
                    else
                    {
                        v = c.Value;
                    }
                    Fill(x, v);
                    sh.Cells[XlSheet.Key(r, col)] = x;
                    if (r > sh.LastRow) sh.LastRow = r;
                    if (col > sh.LastCol) sh.LastCol = col;
                }
                foreach (var m in ws.MergedRanges) sh.Merged.Add(m.RangeAddress.ToString() ?? string.Empty);
                foreach (var row in ws.RowsUsed(XLCellsUsedOptions.All)) if (row.IsHidden) sh.HiddenRows.Add(row.RowNumber());
                foreach (var col in ws.ColumnsUsed(XLCellsUsedOptions.All)) if (col.IsHidden) sh.HiddenCols.Add(col.ColumnNumber());
                book.Sheets.Add(sh);
                if (cells > o.MaxCells) break;
            }
            return book;
        }

        private static void Fill(XlCell x, XLCellValue v)
        {
            switch (v.Type)
            {
                case XLDataType.Number:
                    x.V = x.Num = (decimal)v.GetNumber();
                    break;
                case XLDataType.DateTime:
                    x.V = x.Date = v.GetDateTime();
                    break;
                case XLDataType.Boolean:
                    x.V = v.GetBoolean();
                    break;
                case XLDataType.Error:
                    x.Err = ErrText(v.GetError());
                    x.V = x.Err;
                    break;
                case XLDataType.Text:
                    string t = v.GetText();
                    x.V = x.Text = t;
                    if (ParseNumberVi(t) is { } n)
                    {
                        x.Num = n;
                        x.NumText = true;
                    }
                    else if (ParseDateVi(t) is { } d)
                    {
                        x.Date = d;
                    }
                    break;
                case XLDataType.TimeSpan:
                    x.V = v.GetTimeSpan().ToString();
                    break;
            }
        }

        public static string ErrText(XLError e) => e switch
        {
            XLError.CellReference => "#REF!",
            XLError.DivisionByZero => "#DIV/0!",
            XLError.IncompatibleValue => "#VALUE!",
            XLError.NameNotRecognized => "#NAME?",
            XLError.NoValueAvailable => "#N/A",
            XLError.NullValue => "#NULL!",
            XLError.NumberInvalid => "#NUM!",
            _ => "#LỖI",
        };

        // ---------------- CSV ----------------
        private static XlBook ReadCsv(string text, string name)
        {
            var book = new XlBook { Name = name };
            var sh = new XlSheet { Name = Path.GetFileNameWithoutExtension(name) is { Length: > 0 } n ? n[..Math.Min(31, n.Length)] : "CSV" };
            string first = text.Split('\n', 2)[0];
            char sep = new[] { ';', ',', '\t' }.OrderByDescending(ch => first.Count(c => c == ch)).First();
            int r = 0;
            foreach (var row in CsvRows(text, sep))
            {
                r++;
                for (int c = 1; c <= row.Count; c++)
                {
                    string t = row[c - 1].Trim();
                    if (t.Length == 0) continue;
                    var x = new XlCell { R = r, C = c, Addr = Letter(c) + r, V = t, Text = t };
                    if (ParseNumberVi(t) is { } num)
                    {
                        x.Num = num;
                        x.V = num;
                    }
                    else if (ParseDateVi(t) is { } d)
                    {
                        x.Date = d;
                        x.V = d;
                    }
                    sh.Cells[XlSheet.Key(r, c)] = x;
                    if (c > sh.LastCol) sh.LastCol = c;
                    sh.LastRow = r;
                }
            }
            book.Sheets.Add(sh);
            return book;
        }

        private static IEnumerable<List<string>> CsvRows(string text, char sep)
        {
            var row = new List<string>();
            var cur = new StringBuilder();
            bool q = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (q)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cur.Append('"'); i++; }
                        else q = false;
                    }
                    else cur.Append(ch);
                    continue;
                }
                if (ch == '"') q = true;
                else if (ch == sep) { row.Add(cur.ToString()); cur.Clear(); }
                else if (ch == '\n')
                {
                    row.Add(cur.ToString().TrimEnd('\r')); cur.Clear();
                    yield return row;
                    row = [];
                }
                else cur.Append(ch);
            }
            if (cur.Length > 0 || row.Count > 0)
            {
                row.Add(cur.ToString().TrimEnd('\r'));
                yield return row;
            }
        }

        // ---------------- Tiêu đề + kiểu cột + vai trò ----------------
        private static void Shape(XlSheet s)
        {
            if (s.LastRow == 0) return;
            int best = 0, bestText = 1;
            for (int r = 1; r <= Math.Min(15, s.LastRow); r++)
            {
                var row = Enumerable.Range(1, s.LastCol).Select(c => s.At(r, c)).Where(x => x != null).ToList();
                int text = row.Count(x => x!.Text != null && x.Num == null && x.Date == null && !x.HasFormula);
                if (row.Count >= 2 && text * 10 >= row.Count * 7 && text > bestText)
                {
                    // dòng dưới phải có số / ngày (dữ liệu) thì mới là tiêu đề
                    bool dataBelow = Enumerable.Range(r + 1, Math.Min(5, s.LastRow - r)).Any(rr => Enumerable.Range(1, s.LastCol).Any(c => s.At(rr, c) is { } y && (y.Num != null || y.Date != null || y.HasFormula)));
                    if (dataBelow) { best = r; bestText = text; }
                }
            }
            s.HeaderRow = best;
            for (int c = 1; c <= s.LastCol; c++)
            {
                var col = new XlColumn { C = c, Letter = Letter(c), Header = best > 0 ? (s.At(best, c)?.Text ?? s.At(best, c)?.V?.ToString() ?? string.Empty).Trim() : string.Empty };
                var vals = s.DataRows.Select(r => s.At(r, c)).Where(x => x != null).ToList();
                col.Filled = vals.Count;
                col.Formulas = vals.Count(x => x!.HasFormula);
                int num = vals.Count(x => x!.Num != null), date = vals.Count(x => x!.Date != null), text = vals.Count(x => x!.Num == null && x.Date == null && x.Text != null);
                col.Kind = vals.Count == 0 ? "trong" : date * 2 >= vals.Count ? "ngay" : num * 2 >= vals.Count ? "so" : "chu";
                col.Role = RoleOf(col.Header, col.Kind);
                s.Columns.Add(col);
            }
        }

        private static readonly (string Role, string[] Keys)[] Roles =
        [
            ("ca_nhan", ["ngay sinh", "dia chi", "que quan", "noi o", "ho so"]),
            ("cccd", ["cccd", "cmnd", "can cuoc", "cmt"]),
            ("sdt", ["dien thoai", "sdt", "so dt", "phone", "di dong"]),
            ("email", ["email", "e-mail", "thu dien tu"]),
            ("tai_khoan", ["tai khoan", "stk", "so tk", "ngan hang"]),
            ("luong", ["luong", "thu nhap", "phu cap", "bhxh", "thuong", "khau tru"]),
            ("thanh_tien", ["thanh tien", "doanh thu", "so tien", "tong tien", "tien"]),
            ("don_gia", ["don gia", "gia ban", "gia suat", "gia"]),
            ("suat", ["so suat", "suat", "so luong", "sl"]),
            ("khach", ["ma khach", "ten khach", "khach hang", "khach", "don vi", "cong ty"]),
            ("ca", ["ca an", "ca"]),
            ("ngay", ["ngay an", "ngay giao", "ngay"]),
        ];

        public static string? RoleOf(string header, string kind)
        {
            string h = " " + Norm(header) + " ";
            if (h.Trim().Length == 0) return null;
            foreach (var (role, keys) in Roles)
            {
                if (keys.Any(k => h.Contains(" " + k + " ", StringComparison.Ordinal)))
                {
                    if (role == "ngay" && kind is "so") continue;
                    return role;
                }
            }
            return null;
        }

        /// <summary>Bỏ dấu, chữ thường, chỉ giữ chữ / số / khoảng trắng (khớp tên tiêu đề, tên khách).</summary>
        public static string Norm(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return string.Empty;
            string d = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (char ch in d)
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                char c = ch is 'đ' or 'Đ' ? 'd' : char.ToLowerInvariant(ch);
                sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
            }
            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }

        public static string Letter(int c)
        {
            string s = string.Empty;
            while (c > 0) { int m = (c - 1) % 26; s = (char)('A' + m) + s; c = (c - 1) / 26; }
            return s;
        }

        // ---------------- Số / ngày kiểu Việt Nam ----------------
        private static readonly Regex Thou3Dot = new(@"^\d{1,3}(\.\d{3})+$", RegexOptions.Compiled);
        private static readonly Regex Thou3Comma = new(@"^\d{1,3}(,\d{3})+$", RegexOptions.Compiled);

        /// <summary>
        /// "1.234,5" → 1234,5 · "1.234.567" → 1234567 · "1,5" → 1,5 · "1,234,567" → 1234567 (kiểu Anh, nhóm 3 số) · "12 triệu" / "12tr" → 12.000.000 ·
        /// "5 nghìn" / "5k" → 5.000 · "(1.000)" / "-1.000" → âm · "28.000 đ" → 28.000 · "15%" → 15. Không đọc được → null.
        /// </summary>
        public static decimal? ParseNumberVi(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim().Replace(' ', ' ');
            if (s.Length > 40) return null;
            bool neg = false;
            if (s.StartsWith('(') && s.EndsWith(')')) { neg = true; s = s[1..^1].Trim(); }
            decimal mul = 1m;
            var units = new (string K, decimal M)[] { ("ty", 1_000_000_000m), ("trieu", 1_000_000m), ("tr", 1_000_000m), ("nghin", 1_000m), ("ngan", 1_000m), ("k", 1_000m) };
            // tách số + chữ đuôi
            var m = Regex.Match(s, @"^([+\-]?[\d.,\s]+)\s*([^\d.,\s].*)?$");
            if (!m.Success) return null;
            string num = m.Groups[1].Value.Replace(" ", string.Empty);
            string tail = Norm(m.Groups[2].Value);
            if (tail.Length > 0)
            {
                if (tail is "d" or "dong" or "vnd" or "vnd d" or "%") { }
                else if (m.Groups[2].Value.Trim() == "%") { }
                else if (units.FirstOrDefault(u => tail == u.K) is { K: not null } u) mul = u.M;
                else return null;
            }
            if (num.StartsWith('-')) { neg = !neg; num = num[1..]; }
            else if (num.StartsWith('+')) num = num[1..];
            if (num.Length == 0 || !char.IsDigit(num[0]) || !char.IsDigit(num[^1])) return null;
            int dots = num.Count(c => c == '.'), commas = num.Count(c => c == ',');
            string norm;
            if (dots > 0 && commas > 0)
            {
                bool commaDecimal = num.LastIndexOf(',') > num.LastIndexOf('.');
                norm = commaDecimal ? num.Replace(".", string.Empty).Replace(',', '.') : num.Replace(",", string.Empty);
                if ((commaDecimal ? num.Count(c => c == ',') : num.Count(c => c == '.')) > 1) return null;
            }
            else if (dots > 0)
            {
                norm = Thou3Dot.IsMatch(num) && (dots > 1 || mul == 1m) ? num.Replace(".", string.Empty) : dots == 1 ? num : null!;
                if (norm == null) return null;
            }
            else if (commas > 0)
            {
                norm = Thou3Comma.IsMatch(num) && commas > 1 ? num.Replace(",", string.Empty) : commas == 1 ? num.Replace(',', '.') : null!;
                if (norm == null) return null;
            }
            else norm = num;
            if (!decimal.TryParse(norm, NumberStyles.AllowDecimalPoint, Inv, out var d)) return null;
            d *= mul;
            return neg ? -d : d;
        }

        private static readonly string[] DateFormats = ["d/M/yyyy", "dd/MM/yyyy", "d-M-yyyy", "dd-MM-yyyy", "d.M.yyyy", "yyyy-MM-dd", "d/M/yy", "dd/MM/yy"];

        public static DateTime? ParseDateVi(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = Regex.Replace(raw.Trim(), @"^(ngay|ngày)\s+", string.Empty, RegexOptions.IgnoreCase);
            s = s.Split(' ')[0];
            return DateTime.TryParseExact(s, DateFormats, Inv, DateTimeStyles.None, out var d) && d.Year is > 1990 and < 2100 ? d.Date : null;
        }
    }
}

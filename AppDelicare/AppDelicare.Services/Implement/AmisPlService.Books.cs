using System.Globalization;
using System.Text.RegularExpressions;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using ClosedXML.Excel;
using Microsoft.Extensions.Configuration;

namespace AppDelicare.Services.Implement
{
    // ======================================================================= RPT-3 (D-155): mô hình hộp thoại "Nhập sổ AMIS"

    /// <summary>1 sổ nhận ra trong 1 tệp (TK hoặc B01).</summary>
    public sealed class AmisFileBookModel
    {
        public string Book { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>yyyy-MM của sổ (theo ngày chứng từ, không có thì theo dòng tiêu đề) – null: không xác định (B01 không ghi kỳ).</summary>
        public string? Month { get; set; }
        /// <summary>Số dòng sổ (B01: null).</summary>
        public int? Rows { get; set; }
        /// <summary>Dùng được cho tháng đang chọn.</summary>
        public bool Ok { get; set; }
        public string? Error { get; set; }
        /// <summary>D-155 g: cùng (tháng, sổ) có ở &gt; 1 tệp trong lần chọn → phải chọn 1 tệp.</summary>
        public bool Duplicate { get; set; }
    }

    public sealed class AmisFileCheckModel
    {
        /// <summary>Thứ tự tệp trong lần gửi (0, 1, …) – dùng cho "pick" khi chọn tệp cho sổ trùng.</summary>
        public int Index { get; set; }
        public string FileName { get; set; } = string.Empty;
        /// <summary>LEDGER (sổ chi tiết các tài khoản) · B01 (bảng cân đối) · UNKNOWN.</summary>
        public string Kind { get; set; } = "UNKNOWN";
        /// <summary>Lỗi cả tệp bằng lời (không dùng được) – null nếu tệp có ít nhất 1 sổ dùng được.</summary>
        public string? Error { get; set; }
        /// <summary>Tệp của tháng khác → gợi ý đổi ô tháng (yyyy-MM).</summary>
        public string? SuggestMonth { get; set; }
        public List<string> Warnings { get; set; } = [];
        public List<AmisFileBookModel> ListBook { get; set; } = [];
    }

    public sealed class AmisCheckModel
    {
        public string Month { get; set; } = string.Empty;
        public List<AmisFileCheckModel> ListFile { get; set; } = [];
        /// <summary>Sổ có ở &gt; 1 tệp (chưa chọn thì không nhập sổ đó).</summary>
        public List<string> ListDuplicate { get; set; } = [];
        /// <summary>Số sổ dùng được (không tính sổ trùng).</summary>
        public int ValidBooks { get; set; }
    }

    public sealed class AmisBookStatusModel
    {
        public string Book { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool Required { get; set; }
        /// <summary>IMPORTED · MISSING (bắt buộc chưa có) · OPTIONAL (không bắt buộc, chưa có).</summary>
        public string Status { get; set; } = "MISSING";
        public DateTime? ImportedAt { get; set; }
        public string? ImportedBy { get; set; }
        public int? Rows { get; set; }
        public string? File { get; set; }
    }

    public sealed class AmisBooksModel
    {
        public string Month { get; set; } = string.Empty;
        public bool PeriodLocked { get; set; }
        public int RequiredTotal { get; set; }
        public int RequiredDone { get; set; }
        /// <summary>Số dòng sổ chưa phân loại khoản mục (tổng Count các nhóm).</summary>
        public int UnclassifiedRows { get; set; }
        public List<AmisBookStatusModel> ListBook { get; set; } = [];
        /// <summary>D-155 d: các bước "Cách xuất từ AMIS" + dòng "Hệ thống cần" – cấu hình <c>AmisImport:*</c> (sửa không cần build).</summary>
        public List<string> ExportSteps { get; set; } = [];
        public string? Requirement { get; set; }
    }

    public sealed class AmisBookResultModel
    {
        public string Book { get; set; } = string.Empty;
        public string? FileName { get; set; }
        public int? Rows { get; set; }
        /// <summary>IMPORTED · SKIPPED.</summary>
        public string Status { get; set; } = "IMPORTED";
        public string? Message { get; set; }
    }

    public sealed partial class AmisPlService
    {
        /// <summary>D-155 b: 9 sổ – 7 bắt buộc (6 TK + B01) trên, 711 / 811 "nộp khi có phát sinh" dưới.</summary>
        public static readonly (string Book, string Name, bool Required)[] Books =
        [
            ("511", "Doanh thu bán hàng", true), ("621", "Chi phí nguyên vật liệu trực tiếp", true), ("622", "Chi phí nhân công trực tiếp", true),
            ("627", "Chi phí sản xuất chung", true), ("641", "Chi phí bán hàng", true), ("642", "Chi phí quản lý doanh nghiệp", true),
            ("B01", "Bảng cân đối kế toán (B01-DN)", true), ("711", "Thu nhập khác", false), ("811", "Chi phí khác", false),
        ];

        private static string BookName(string b) => Books.FirstOrDefault(x => x.Book == b).Name ?? ("TK " + b);

        private static string BookLabel(string b) => b == "B01" ? "B01-DN" : "TK " + b;

        public static readonly string[] DefaultExportSteps =
        [
            "AMIS › Báo cáo › Sổ chi tiết các tài khoản · kỳ = tháng cần nhập · chọn các TK trong bảng (chọn nhiều TK một lần được) · Xuất khẩu › Excel. Giữ nguyên mẫu, không xóa dòng tiêu đề.",
            "AMIS › Báo cáo tài chính › Bảng cân đối kế toán (B01-DN) cùng kỳ › Xuất Excel.",
        ];

        public const string DefaultRequirement = "Hệ thống cần: dòng \"Tài khoản: 627, Tháng 11 năm 2026\" · cột Ngày hạch toán, TK đối ứng, Phát sinh Nợ, Phát sinh Có · sheet \"B01-DN\" có Mã số, Số cuối kỳ, Số đầu kỳ. (Tên menu AMIS: Kế toán xác nhận.)";

        /// <summary>Khóa ứng dụng theo tháng (sp_getapplock) – nhập AMIS + chụp Tạm tính cùng tháng chạy lần lượt.</summary>
        private static string LockKey(DateTime m0) => "AmisPl:" + m0.ToString("yyyy-MM");

        /// <summary>D-155 f, i: mỗi mã chỉ tiêu 1 dòng hiệu lực – giữ dòng sửa / tạo mới nhất, xóa mềm dòng còn lại (danh sách truyền vào là dòng đang hiệu lực).</summary>
        private static int DedupeLive(List<KpiMonthlySnapshot> live, DateTime now, Guid? by)
        {
            int n = 0;
            foreach (var g in live.Where(k => !k.IsDeleted).GroupBy(k => (k.MetricCode, k.MetricVersion)).Where(g => g.Count() > 1))
            {
                foreach (var k in g.OrderByDescending(k => k.ModifiedDate ?? k.CreatedDate).ThenByDescending(k => k.CalculatedAt).Skip(1))
                {
                    k.IsDeleted = true; k.ModifiedDate = now; k.ModifiedBy = by;
                    n++;
                }
            }
            return n;
        }

        /// <summary>Nhật ký theo sổ của lần nhập trước; bản ghi cũ (chưa có Books) → suy từ Accounts + giờ / người của lần đó.</summary>
        private static Dictionary<string, AmisBookLog> BooksOf(ImportLog? log)
        {
            if (log == null) return [];
            if (log.Books != null) return new Dictionary<string, AmisBookLog>(log.Books);
            return log.Accounts.Distinct().ToDictionary(a => a, _ => new AmisBookLog { ImportedAt = log.ImportedAt, ImportedBy = log.ImportedBy, File = log.Source });
        }

        // ---------------------------------------------------------------- đọc thử tệp
        private sealed class ParsedFile
        {
            public int Index;
            public string FileName = string.Empty;
            public string Kind = "UNKNOWN";
            public string? Error;
            public string? HeaderMonth;
            public List<AmisLedgerLine> Lines = [];
            public HashSet<string> Seen = [];
            public AmisBalance? Balance;
            public List<string> Warnings = [];
        }

        private static readonly Regex MonthRx = new(@"th[áa]ng\s*(\d{1,2})\s*n[ăa]m\s*(\d{4})", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static string? FindMonth(IXLWorksheet ws, int rows = 12)
        {
            for (int r = 1; r <= rows; r++)
            {
                for (int c = 1; c <= 10; c++)
                {
                    if (MonthRx.Match(ws.Cell(r, c).GetString()) is { Success: true } m && int.TryParse(m.Groups[1].Value, out int mo) && mo is >= 1 and <= 12)
                    {
                        return $"{m.Groups[2].Value}-{mo:00}";
                    }
                }
            }
            return null;
        }

        private static bool LooksLikeBalance(IXLWorksheet ws)
        {
            for (int r = 1; r <= 20; r++)
            {
                for (int c = 1; c <= 10; c++)
                {
                    if (ws.Cell(r, c).GetString().Trim() == "Mã số") return true;
                }
            }
            return false;
        }

        /// <summary>Lý do tệp không phải sổ chi tiết đúng mẫu (bằng lời) – null = đúng mẫu.</summary>
        private static string? LedgerProblem(IXLWorksheet ws)
        {
            int head = 0;
            bool soCai = false;
            for (int r = 1; r <= 20 && head == 0; r++)
            {
                for (int c = 1; c <= 15; c++)
                {
                    string v = ws.Cell(r, c).GetString().Trim();
                    if (v.Equals("Ngày hạch toán", StringComparison.OrdinalIgnoreCase)) head = r;
                    if (Fold(v).Contains("so cai")) soCai = true;
                }
            }
            if (head == 0)
            {
                return soCai
                    ? "Đây là \"Sổ cái\" – cần xuất \"Sổ chi tiết các tài khoản\"."
                    : "Không thấy hàng tiêu đề cột \"Ngày hạch toán\" – tệp không phải sổ chi tiết các tài khoản AMIS (hoặc đã xóa dòng tiêu đề).";
            }
            var cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int c = 1; c <= 20; c++) cols.Add(ws.Cell(head, c).GetString().Trim());
            var miss = new[] { "TK đối ứng", "Phát sinh Nợ", "Phát sinh Có" }.Where(x => !cols.Contains(x)).ToList();
            if (miss.Count > 0)
            {
                return $"Không có cột {string.Join(", ", miss.Select(x => $"\"{x}\""))} – có thể đã xuất \"Sổ cái\" thay vì \"Sổ chi tiết các tài khoản\".";
            }
            return null;
        }

        private static ParsedFile Parse(int index, string name, Stream stream)
        {
            var f = new ParsedFile { Index = index, FileName = name };
            XLWorkbook wb;
            try
            {
                wb = new XLWorkbook(stream);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                f.Error = "Không đọc được tệp – cần tệp Excel (.xlsx) xuất từ AMIS; tệp hỏng, đang khóa mật khẩu hoặc là định dạng khác.";
                return f;
            }
            using (wb)
            {
                try
                {
                    var bs = wb.Worksheets.FirstOrDefault(w => w.Name.Trim().Equals("B01-DN", StringComparison.OrdinalIgnoreCase));
                    if (bs != null)
                    {
                        f.Kind = "B01";
                        f.HeaderMonth = FindMonth(bs);
                        var b = ReadBalance(bs);
                        if (b.TotalAssetsEnd == null && b.EquityEnd == null)
                        {
                            f.Error = "Sheet \"B01-DN\" không có dòng mã số 280 (tổng tài sản) / 400 (vốn chủ sở hữu) – cần cột \"Mã số\", \"Số cuối kỳ\", \"Số đầu kỳ\".";
                        }
                        else
                        {
                            f.Balance = b;
                        }
                        return f;
                    }
                    var ws = wb.Worksheets.First();
                    if (LedgerProblem(ws) is { } p)
                    {
                        var bal = wb.Worksheets.FirstOrDefault(LooksLikeBalance);
                        f.Error = bal != null
                            ? $"Có vẻ là bảng cân đối nhưng sheet tên \"{bal.Name}\", không phải \"B01-DN\" – xuất lại từ AMIS hoặc đổi tên sheet thành B01-DN."
                            : p;
                        return f;
                    }
                    f.Kind = "LEDGER";
                    var (acc, mon, rows) = ReadLedger(ws, f.Seen);
                    if (acc == null)
                    {
                        f.Error = "Không thấy dòng \"Tài khoản: …\" – giữ nguyên mẫu AMIS, không xóa dòng tiêu đề.";
                        return f;
                    }
                    f.HeaderMonth = mon;
                    f.Lines = rows;
                    foreach (string other in f.Seen.Where(a => !Accounts.Contains(a)).OrderBy(a => a))
                    {
                        f.Warnings.Add($"TK {other} không thuộc 9 sổ – bỏ qua.");
                    }
                    if (!f.Seen.Any(Accounts.Contains))
                    {
                        f.Error = $"Tệp không có tài khoản nào trong 9 sổ ({string.Join(", ", Accounts)}).";
                    }
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    f.Error = "Không đọc được nội dung tệp: " + ex.Message;
                }
            }
            return f;
        }

        private static string MonthOf(DateTime d) => d.ToString("yyyy-MM");

        private static string Mm(string yyyyMM) => DateTime.TryParseExact(yyyyMM, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("MM/yyyy") : yyyyMM;

        /// <summary>Kiểm toàn bộ tệp với tháng <paramref name="month"/> (null → tháng của sổ đầu tiên đọc được).</summary>
        private static AmisCheckModel Check(string? month, List<ParsedFile> files)
        {
            // Tháng của từng sổ: theo ngày chứng từ (≥ 1 tháng khác nhau → lỗi lẫn tháng), không có dòng thì theo dòng tiêu đề.
            var books = new List<(ParsedFile File, AmisFileBookModel Book, string? Mixed)>();
            foreach (var f in files.Where(f => f.Error == null))
            {
                if (f.Kind == "B01")
                {
                    books.Add((f, new AmisFileBookModel { Book = "B01", Name = BookName("B01"), Month = f.HeaderMonth }, null));
                    continue;
                }
                foreach (string acc in f.Seen.Where(Accounts.Contains).OrderBy(a => Array.IndexOf(Accounts, a)))
                {
                    var mine = f.Lines.Where(l => l.Account == acc).ToList();
                    var months = mine.Where(l => l.Date != null).Select(l => MonthOf(l.Date!.Value)).Distinct().OrderBy(x => x).ToList();
                    string? mon = months.Count == 1 ? months[0] : months.Count == 0 ? f.HeaderMonth : null;
                    books.Add((f, new AmisFileBookModel { Book = acc, Name = BookName(acc), Month = mon, Rows = mine.Count }, months.Count > 1 ? string.Join(", ", months.Select(Mm)) : null));
                }
            }
            string sel = month ?? books.Where(b => b.File.Kind == "LEDGER" && b.Book.Month != null).Select(b => b.Book.Month).FirstOrDefault()
                ?? books.Select(b => b.Book.Month).FirstOrDefault(m => m != null) ?? string.Empty;
            foreach (var (f, b, mixed) in books)
            {
                if (mixed != null)
                {
                    b.Error = $"Sổ {BookLabel(b.Book)} có chứng từ của nhiều tháng ({mixed}) – xuất lại đúng kỳ một tháng.";
                }
                else if (b.Month != null && sel.Length > 0 && b.Month != sel)
                {
                    b.Error = $"Sổ {BookLabel(b.Book)} nhưng của tháng {Mm(b.Month)} – đổi tháng ở trên nếu muốn nhập vào tháng {Mm(b.Month)}.";
                }
                else if (sel.Length == 0)
                {
                    b.Error = "Chưa xác định được tháng – chọn tháng ở trên.";
                }
                else
                {
                    b.Ok = true;
                }
            }
            var dup = books.Where(b => b.Book.Ok).GroupBy(b => b.Book.Book).Where(g => g.Select(x => x.File.Index).Distinct().Count() > 1).Select(g => g.Key).ToHashSet();
            foreach (var b in books.Where(b => b.Book.Ok && dup.Contains(b.Book.Book))) b.Book.Duplicate = true;
            var model = new AmisCheckModel { Month = sel, ListDuplicate = [.. dup.OrderBy(d => Array.IndexOf(Books.Select(x => x.Book).ToArray(), d))] };
            foreach (var f in files)
            {
                var fm = new AmisFileCheckModel { Index = f.Index, FileName = f.FileName, Kind = f.Kind, Error = f.Error, Warnings = f.Warnings, ListBook = [.. books.Where(b => b.File == f).Select(b => b.Book)] };
                if (fm.Error == null && fm.ListBook.Count > 0 && fm.ListBook.All(b => !b.Ok))
                {
                    // Cả tệp không dùng được (khác tháng / lẫn tháng) → lên khối đỏ, gợi ý tháng của tệp.
                    fm.Error = string.Join(" ", fm.ListBook.Select(b => b.Error).Distinct());
                    fm.SuggestMonth = fm.ListBook.Select(b => b.Month).FirstOrDefault(m => m != null && m != sel);
                }
                model.ListFile.Add(fm);
            }
            model.ValidBooks = books.Where(b => b.Book.Ok).Select(b => b.Book.Book).Distinct().Count();
            return model;
        }

        private static List<ParsedFile> ParseAll(IReadOnlyList<(string FileName, Stream Stream)> files)
            => [.. files.Select((x, i) => Parse(i, x.FileName, x.Stream))];

        private static string? NormMonth(string? month)
            => string.IsNullOrWhiteSpace(month) ? null : DateTime.TryParseExact(month.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("yyyy-MM") : month.Trim();

        public Task<IResult<AmisCheckModel>> CheckExcel(string? month, IReadOnlyList<(string FileName, Stream Stream)> files)
        {
            if (files.Count == 0)
            {
                return Task.FromResult<IResult<AmisCheckModel>>(Result<AmisCheckModel>.Fail("Chưa chọn tệp sổ AMIS"));
            }
            var m = Check(NormMonth(month), ParseAll(files));
            return Task.FromResult<IResult<AmisCheckModel>>(Result<AmisCheckModel>.Success(m, $"Đã kiểm {files.Count} tệp – {m.ValidBooks} sổ dùng được"));
        }

        public async Task<IResult<AmisPlMonthModel>> ImportExcel(string? month, IReadOnlyList<(string FileName, Stream Stream)> files, IReadOnlyList<string>? pick = null)
        {
            if (files.Count == 0)
            {
                return Result<AmisPlMonthModel>.Fail("Chưa chọn tệp sổ AMIS");
            }
            var parsed = ParseAll(files);
            var chk = Check(NormMonth(month), parsed);
            // pick: "627:2" = sổ 627 lấy từ tệp thứ 2. Có pick → chỉ nhập các sổ được chọn; không có → mọi sổ hợp lệ, sổ trùng bỏ qua.
            var picks = new Dictionary<string, int>();
            foreach (string p in pick ?? [])
            {
                var parts = (p ?? string.Empty).Split(':', 2);
                if (parts.Length == 2 && int.TryParse(parts[1], out int ix)) picks[parts[0].Trim()] = ix;
            }
            var results = new List<AmisBookResultModel>();
            var chosen = new Dictionary<string, ParsedFile>();
            foreach (var fm in chk.ListFile)
            {
                var pf = parsed[fm.Index];
                foreach (var b in fm.ListBook)
                {
                    if (!b.Ok)
                    {
                        results.Add(new AmisBookResultModel { Book = b.Book, FileName = fm.FileName, Rows = b.Rows, Status = "SKIPPED", Message = b.Error });
                    }
                    else if (picks.Count > 0)
                    {
                        if (picks.TryGetValue(b.Book, out int ix) && ix == fm.Index) chosen[b.Book] = pf;
                        else results.Add(new AmisBookResultModel { Book = b.Book, FileName = fm.FileName, Rows = b.Rows, Status = "SKIPPED", Message = b.Duplicate ? "Trùng sổ – đã chọn tệp khác" : "Không chọn nhập" });
                    }
                    else if (b.Duplicate)
                    {
                        results.Add(new AmisBookResultModel { Book = b.Book, FileName = fm.FileName, Rows = b.Rows, Status = "SKIPPED", Message = "Trùng sổ ở nhiều tệp – chọn 1 tệp" });
                    }
                    else
                    {
                        chosen[b.Book] = pf;
                    }
                }
                if (fm.ListBook.Count == 0 && fm.Error != null)
                {
                    results.Add(new AmisBookResultModel { Book = string.Empty, FileName = fm.FileName, Status = "SKIPPED", Message = fm.Error });
                }
            }
            if (chosen.Count == 0)
            {
                string why = results.Select(r => (r.FileName != null ? $"«{r.FileName}»: " : string.Empty) + r.Message).FirstOrDefault() ?? "Không có sổ hợp lệ";
                return Result<AmisPlMonthModel>.Fail("Không có sổ nào nhập được – " + why);
            }
            var req = new AmisPlImportRequest { Month = chk.Month, BookFiles = chosen.ToDictionary(k => k.Key, v => v.Value.FileName) };
            foreach (var (book, pf) in chosen.OrderBy(k => k.Key))
            {
                if (book == "B01")
                {
                    req.Balance = pf.Balance;
                }
                else
                {
                    req.Lines.AddRange(pf.Lines.Where(l => l.Account == book));
                    (req.Accounts ??= []).Add(book);
                }
            }
            req.Source = "Excel AMIS: " + string.Join(", ", chosen.Values.Select(v => v.FileName).Distinct());
            var r = await Import(req);
            if (r.Data is { } d)
            {
                d.ListResult = [.. chosen.Select(c => new AmisBookResultModel
                {
                    Book = c.Key, FileName = c.Value.FileName, Rows = c.Key == "B01" ? null : c.Value.Lines.Count(l => l.Account == c.Key), Status = "IMPORTED",
                }).OrderBy(x => Array.IndexOf(Books.Select(b => b.Book).ToArray(), x.Book)), .. results];
                int skipped = results.Count;
                if (skipped > 0)
                {
                    d.Messages.Add($"Bỏ qua {skipped} sổ / tệp không dùng được");
                }
            }
            return r;
        }

        // ---------------------------------------------------------------- bảng 9 sổ
        public async Task<IResult<AmisBooksModel>> GetBooks(string? month)
        {
            DateTime m0 = DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var mm) ? mm : new DateTime(clock.Today.Year, clock.Today.Month, 1);
            var log = await LastLogAsync(m0);
            var done = BooksOf(log);
            var model = new AmisBooksModel
            {
                Month = m0.ToString("yyyy-MM"), PeriodLocked = await AccountingPeriodRules.IsLockedAsync(unitOfWork.DbContext, m0),
                UnclassifiedRows = log?.Unclassified.Sum(u => u.Count) ?? 0, RequiredTotal = Books.Count(b => b.Required),
            };
            foreach (var (book, name, req) in Books)
            {
                var s = new AmisBookStatusModel { Book = book, Name = name, Required = req, Status = req ? "MISSING" : "OPTIONAL" };
                if (done.TryGetValue(book, out var l))
                {
                    s.Status = "IMPORTED"; s.ImportedAt = l.ImportedAt; s.ImportedBy = l.ImportedBy; s.Rows = l.Rows; s.File = l.File;
                }
                model.ListBook.Add(s);
            }
            model.RequiredDone = model.ListBook.Count(b => b.Required && b.Status == "IMPORTED");
            var steps = configuration.GetSection("AmisImport:ExportSteps").Get<string[]>();
            model.ExportSteps = steps is { Length: > 0 } ? [.. steps] : [.. DefaultExportSteps];
            model.Requirement = configuration["AmisImport:Requirement"] is { Length: > 0 } rq ? rq : DefaultRequirement;
            return Result<AmisBooksModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
        }

        // ---------------------------------------------------------------- tệp mẫu
        /// <summary>D-155 d: tệp mẫu đúng cấu trúc <see cref="ReadLedger"/> / <see cref="ReadBalance"/>; mọi số là số giả ghi [MẪU].</summary>
        public IResult<FileContentModel> Template(string? kind, string? month)
        {
            DateTime m0 = DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var mm) ? mm : new DateTime(clock.Today.Year, clock.Today.Month, 1);
            bool b01 = string.Equals(kind, "B01", StringComparison.OrdinalIgnoreCase);
            using var wb = new XLWorkbook();
            if (b01)
            {
                var ws = wb.AddWorksheet("B01-DN");
                ws.Cell(1, 1).Value = "[MẪU] BẢNG CÂN ĐỐI KẾ TOÁN (Mẫu số B01-DN) – số giả, chỉ để xem cấu trúc";
                ws.Cell(2, 1).Value = $"Tại ngày {DateTime.DaysInMonth(m0.Year, m0.Month)} tháng {m0.Month} năm {m0.Year}";
                ws.Cell(3, 1).Value = "Đơn vị tính: đồng";
                string[] head = ["Chỉ tiêu", "Mã số", "Thuyết minh", "Số cuối kỳ", "Số đầu kỳ"];
                for (int i = 0; i < head.Length; i++) ws.Cell(5, i + 1).Value = head[i];
                (string Name, string Code, decimal End, decimal Begin)[] rows =
                [
                    ("[MẪU] A - TÀI SẢN NGẮN HẠN", "100", 1_200_000_000, 1_000_000_000), ("[MẪU] B - TÀI SẢN DÀI HẠN", "200", 800_000_000, 820_000_000),
                    ("[MẪU] TỔNG CỘNG TÀI SẢN (270 = 100 + 200)", "280", 2_000_000_000, 1_820_000_000), ("[MẪU] D - VỐN CHỦ SỞ HỮU", "400", 900_000_000, 850_000_000),
                    ("[MẪU] TỔNG CỘNG NGUỒN VỐN (440 = 300 + 400)", "440", 2_000_000_000, 1_820_000_000),
                ];
                int r = 6;
                foreach (var x in rows)
                {
                    ws.Cell(r, 1).Value = x.Name; ws.Cell(r, 2).Value = x.Code; ws.Cell(r, 4).Value = x.End; ws.Cell(r, 5).Value = x.Begin;
                    r++;
                }
                ws.Column(1).Width = 48; ws.Columns(4, 5).Width = 18; ws.Range(6, 4, r, 5).Style.NumberFormat.Format = "#,##0";
            }
            else
            {
                var ws = wb.AddWorksheet("SỔ CHI TIẾT CÁC TÀI KHOẢN");
                ws.Cell(1, 1).Value = "[MẪU] SỔ CHI TIẾT CÁC TÀI KHOẢN – số giả, chỉ để xem cấu trúc (tệp gộp 2 TK)";
                ws.Cell(2, 1).Value = $"Tài khoản: 627, Tháng {m0.Month} năm {m0.Year}";
                string[] head = ["Ngày hạch toán", "Ngày chứng từ", "Số chứng từ", "Diễn giải", "TK đối ứng", "Phát sinh Nợ", "Phát sinh Có", "Dư Nợ", "Dư Có"];
                for (int i = 0; i < head.Length; i++) ws.Cell(4, i + 1).Value = head[i];
                int r = 5;
                void Section(string acc, params (int Day, string Doc, string Desc, string Du, decimal No, decimal Co)[] rows)
                {
                    ws.Cell(r, 1).Value = "Tài khoản: " + acc;
                    ws.Cell(r, 6).Value = rows.Sum(x => x.No); ws.Cell(r, 7).Value = rows.Sum(x => x.Co);
                    ws.Row(r).Style.Font.Bold = true;
                    r++;
                    foreach (var x in rows)
                    {
                        var d = new DateTime(m0.Year, m0.Month, Math.Min(x.Day, DateTime.DaysInMonth(m0.Year, m0.Month)));
                        ws.Cell(r, 1).Value = d; ws.Cell(r, 2).Value = d; ws.Cell(r, 3).Value = x.Doc; ws.Cell(r, 4).Value = x.Desc; ws.Cell(r, 5).Value = x.Du;
                        ws.Cell(r, 6).Value = x.No; ws.Cell(r, 7).Value = x.Co;
                        r++;
                    }
                    ws.Cell(r, 1).Value = "Cộng"; ws.Cell(r, 6).Value = rows.Sum(x => x.No); ws.Cell(r, 7).Value = rows.Sum(x => x.Co);
                    r++;
                }
                Section("627", (5, "PC0001", "[MẪU] Tiền điện bếp", "331", 1_000_000, 0), (10, "KH0001", "[MẪU] Khấu hao tủ đông", "2141", 500_000, 0),
                    (28, "KC0001", "[MẪU] Kết chuyển chi phí 627", "154", 0, 1_500_000));
                Section("642", (12, "PC0002", "[MẪU] Phí ngân hàng", "112", 100_000, 0), (28, "KC0002", "[MẪU] Kết chuyển chi phí 642", "911", 0, 100_000));
                ws.Range(5, 1, r, 2).Style.DateFormat.Format = "dd/MM/yyyy";
                ws.Range(5, 6, r, 7).Style.NumberFormat.Format = "#,##0";
                ws.Column(4).Width = 36; ws.Columns(1, 3).Width = 14; ws.Columns(6, 7).Width = 16;
            }
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return Result<FileContentModel>.Success(new FileContentModel
            {
                Content = ms.ToArray(), ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                FileName = b01 ? "Mau_B01-DN.xlsx" : "Mau_So_chi_tiet_cac_tai_khoan.xlsx",
            }, "Tệp mẫu");
        }
    }
}

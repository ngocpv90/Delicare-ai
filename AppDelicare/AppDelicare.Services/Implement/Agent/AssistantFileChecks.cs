using System.Globalization;
using System.Text.RegularExpressions;

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>AI-29.4 (D-216 g): mức chắc chắn – máy chủ gán; AI không tự nâng mức.</summary>
    public static class FileLevel
    {
        public const string Sure = "Chắc chắn";
        public const string Doubt = "Nghi vấn";
        public const string Ask = "Cần hỏi thêm";
        public static int Rank(string l) => l == Sure ? 0 : l == Doubt ? 1 : 2;
    }

    /// <summary>1 điểm cần xem trong tệp: sheet + ô, đang ghi, đề xuất, căn cứ, mức, ảnh hưởng (đề xuất − đang ghi, đồng).</summary>
    public sealed class FileFinding
    {
        public string Kind { get; set; } = string.Empty;
        public string Sheet { get; set; } = string.Empty;
        public string Cell { get; set; } = string.Empty;
        public string Issue { get; set; } = string.Empty;
        public string? Current { get; set; }
        public string? Proposed { get; set; }
        public string Basis { get; set; } = string.Empty;
        public string Level { get; set; } = FileLevel.Doubt;
        public decimal? Impact { get; set; }
        /// <summary>Các ô cần tô ở bản đánh dấu (Sheet!A1).</summary>
        public List<(int R, int C)> Cells { get; set; } = [];
    }

    /// <summary>Tra đơn giá trên đơn hàng của hệ thống cho 1 khách × ngày (theo quyền người hỏi) – null = không khớp được.</summary>
    public delegate (decimal Price, string Basis)? SystemPriceLookup(string customerText, DateTime date);

    /// <summary>
    /// AI-29.4 (D-216 d): kiểm lỗi trong tệp – máy tính, không dùng AI. Loại lỗi: công thức lỗi · tổng bỏ sót dòng · công thức khác cùng cột · số gõ đè công thức ·
    /// số lưu dạng chữ · dòng trùng · tổng không khớp chi tiết · thành tiền ≠ suất × đơn giá · ngày sai tháng · đơn giá khác giá trên đơn hàng (khi khớp được khách và có quyền).
    /// </summary>
    public static class AssistantFileChecks
    {
        private static readonly Regex SumRx = new(@"^=SUM\(\$?([A-Z]{1,3})\$?(\d+):\$?([A-Z]{1,3})\$?(\d+)\)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        public static string Money(decimal v) => Math.Round(v, 0).ToString("#,##0", Vi);
        public static string Num(decimal v) => v == Math.Round(v, 0) ? Money(v) : v.ToString("#,##0.##", Vi);

        /// <summary>Dòng tổng: ô chữ ở 3 cột đầu bắt đầu bằng "tổng" / "cộng" / "total", hoặc mọi ô số của dòng là công thức SUM.</summary>
        public static bool IsTotalRow(XlSheet s, int r)
        {
            for (int c = 1; c <= Math.Min(3, s.LastCol); c++)
            {
                if (s.At(r, c) is { Text: { } t } && t.Length <= 60)
                {
                    string n = AssistantExcel.Norm(t);
                    if (n.StartsWith("tong", StringComparison.Ordinal) || n.StartsWith("cong", StringComparison.Ordinal) || n.StartsWith("total", StringComparison.Ordinal)) return true;
                }
            }
            var nums = s.Columns.Select(c => s.At(r, c.C)).Where(x => x is { Num: not null } || x is { HasFormula: true }).ToList();
            // mọi ô số của dòng là SUM dọc (cộng các dòng phía trên cùng cột) – SUM ngang (cộng các cột của dòng) không tính
            return nums.Count > 0 && nums.All(x => x!.F != null && SumRx.Match(x.F) is { Success: true } m && string.Equals(m.Groups[1].Value, m.Groups[3].Value, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(m.Groups[4].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int b) && b < r);
        }

        public static List<FileFinding> Run(XlBook book, SystemPriceLookup? price = null)
        {
            var all = new List<FileFinding>();
            foreach (var s in book.Sheets)
            {
                if (s.LastRow == 0) continue;
                var totals = s.DataRows.Where(r => IsTotalRow(s, r)).ToHashSet();
                var details = s.DataRows.Where(r => !totals.Contains(r) && s.Columns.Any(c => s.At(r, c.C) != null)).ToList();
                var flagged = new HashSet<long>();
                var flaggedSure = new HashSet<long>();
                void Add(FileFinding f, params XlCell[] cells)
                {
                    f.Sheet = s.Name;
                    foreach (var x in cells) { f.Cells.Add((x.R, x.C)); flagged.Add(XlSheet.Key(x.R, x.C)); if (f.Level == FileLevel.Sure) flaggedSure.Add(XlSheet.Key(x.R, x.C)); }
                    all.Add(f);
                }

                // 1) Công thức lỗi
                foreach (var x in s.Cells.Values.Where(x => x.Err != null).OrderBy(x => x.R).ThenBy(x => x.C))
                {
                    Add(new FileFinding { Kind = "cong_thuc_loi", Cell = x.Addr, Issue = $"Công thức báo lỗi {x.Err}", Current = x.Err, Proposed = "Sửa công thức", Basis = x.F ?? "Excel báo lỗi", Level = FileLevel.Sure }, x);
                }

                // 2) Tổng SUM bỏ sót dòng (cùng cột, dọc)
                foreach (var x in s.Cells.Values.Where(x => x.F != null && x.Err == null).OrderBy(x => x.R))
                {
                    var m = SumRx.Match(x.F!);
                    if (!m.Success || !string.Equals(m.Groups[1].Value, m.Groups[3].Value, StringComparison.OrdinalIgnoreCase)) continue;
                    int col = ColNum(m.Groups[1].Value), a = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), b = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
                    if (col != x.C || b >= x.R) continue;
                    var region = details.Where(r => r > s.HeaderRow && r < x.R && s.At(r, col)?.Num != null).ToList();
                    // chỉ xét phần chi tiết liền trên ô tổng (sau dòng tổng trước đó)
                    int prevTotal = totals.Where(t => t < x.R).DefaultIfEmpty(s.HeaderRow).Max();
                    region = [.. region.Where(r => r > prevTotal)];
                    if (region.Count == 0) continue;
                    var missed = region.Where(r => r < a || r > b).ToList();
                    if (missed.Count == 0) continue;
                    decimal want = region.Sum(r => s.At(r, col)!.Num!.Value), cur = x.Num ?? region.Where(r => r >= a && r <= b).Sum(r => s.At(r, col)!.Num!.Value);
                    Add(new FileFinding
                    {
                        Kind = "tong_bo_sot", Cell = x.Addr, Issue = $"Tổng bỏ sót {missed.Count} dòng ({string.Join(", ", missed.Take(5).Select(r => r.ToString(CultureInfo.InvariantCulture)))}{(missed.Count > 5 ? "…" : string.Empty)})",
                        Current = Num(cur), Proposed = Num(want), Basis = $"{x.F} chỉ cộng dòng {a}–{b}, dữ liệu từ dòng {region.Min()} tới {region.Max()}", Level = FileLevel.Sure, Impact = want - cur,
                    }, x);
                }

                foreach (var col in s.Columns.Where(c => c.Kind == "so"))
                {
                    var cells = details.Select(r => s.At(r, col.C)).Where(x => x != null).Select(x => x!).ToList();
                    var withF = cells.Where(x => x.F1 != null).ToList();
                    // 3) Công thức khác các dòng cùng cột
                    if (withF.Count >= 3)
                    {
                        var major = withF.GroupBy(x => x.F1).OrderByDescending(g => g.Count()).First();
                        if (major.Count() * 10 >= withF.Count * 6)
                        {
                            var sample = major.First();
                            foreach (var x in withF.Where(x => x.F1 != major.Key && !flagged.Contains(XlSheet.Key(x.R, x.C))))
                            {
                                Add(new FileFinding { Kind = "cong_thuc_khac", Cell = x.Addr, Issue = "Công thức khác các dòng cùng cột", Current = x.F, Proposed = $"Giống dòng {sample.R}: {sample.F}", Basis = $"{major.Count()}/{withF.Count} dòng của cột {col.Letter} dùng cùng một công thức", Level = FileLevel.Doubt }, x);
                            }
                        }
                    }
                    // 4) Số gõ tay đè lên công thức
                    var nums = cells.Where(x => x.Num != null || x.HasFormula).ToList();
                    if (withF.Count >= 3 && withF.Count * 10 >= nums.Count * 7)
                    {
                        foreach (var x in nums.Where(x => !x.HasFormula && x.Num != null && !x.NumText))
                        {
                            Add(new FileFinding { Kind = "so_go_de", Cell = x.Addr, Issue = "Số gõ tay đè lên công thức", Current = Num(x.Num!.Value), Proposed = "Lấy lại công thức?", Basis = $"Các dòng khác của cột {col.Letter} là công thức", Level = FileLevel.Ask }, x);
                        }
                    }
                    // 5) Số lưu dạng chữ
                    if (!col.Masked && !col.Sensitive && col.Role != "khach")
                    {
                        foreach (var x in cells.Where(x => x.NumText && x.Text is { } t && !(t.StartsWith('0') && t.Length > 1 && char.IsDigit(t[1]))))
                        {
                            Add(new FileFinding { Kind = "so_dang_chu", Cell = x.Addr, Issue = "Số lưu dạng chữ – Excel không cộng ô này vào tổng", Current = $"\"{x.Text}\"", Proposed = Num(x.Num!.Value), Basis = $"Cột {col.Letter} là cột số", Level = FileLevel.Sure, Impact = col.Role == "thanh_tien" ? x.Num : null }, x);
                        }
                    }
                }

                // 6) Dòng trùng (mọi ô có dữ liệu giống nhau, có ít nhất 1 số)
                var seen = new Dictionary<string, int>();
                foreach (int r in details)
                {
                    var vals = s.Columns.Select(c => s.At(r, c.C)).Where(x => x?.V != null).ToList();
                    if (vals.Count < 2 || !vals.Any(x => x!.Num != null)) continue;
                    string key = string.Join("|", s.Columns.Select(c => s.At(r, c.C) is { } x ? (x.Num?.ToString(CultureInfo.InvariantCulture) ?? x.Date?.ToString("yyyyMMdd", CultureInfo.InvariantCulture) ?? AssistantExcel.Norm(x.Text)) : string.Empty));
                    if (seen.TryGetValue(key, out int first))
                    {
                        var c0 = s.At(r, s.Columns.First(c => s.At(r, c.C) != null).C)!;
                        Add(new FileFinding { Kind = "dong_trung", Cell = c0.Addr, Issue = $"Dòng {r} giống hệt dòng {first}", Current = "2 dòng", Proposed = "Bỏ 1 dòng?", Basis = "Mọi ô của 2 dòng giống nhau", Level = FileLevel.Doubt }, c0);
                    }
                    else seen[key] = r;
                }

                // 7) Dòng tổng không khớp chi tiết
                foreach (int tr in totals.OrderBy(r => r))
                {
                    int prev = totals.Where(t => t < tr).DefaultIfEmpty(s.HeaderRow).Max();
                    var block = details.Where(r => r > prev && r < tr).ToList();
                    if (block.Count == 0) block = [.. details.Where(r => r < tr)];
                    foreach (var col in s.Columns.Where(c => c.Kind == "so" && c.Role is not ("don_gia") && !c.Masked && !c.Sensitive && !AssistantExcel.Norm(c.Header).Contains("ty le", StringComparison.Ordinal)))
                    {
                        if (s.At(tr, col.C) is not { Num: { } cur } x || flagged.Contains(XlSheet.Key(tr, col.C))) continue;
                        decimal sum = block.Sum(r => s.At(r, col.C)?.Num ?? 0m);
                        if (Math.Abs(sum - cur) <= 0.5m) continue;
                        // tổng của cả các dòng tổng con phía trên (tổng chung) khớp thì không báo
                        var subs = totals.Where(t => t < tr).ToList();
                        if (subs.Count > 0 && Math.Abs(subs.Sum(t => s.At(t, col.C)?.Num ?? 0m) - cur) <= 0.5m) continue;
                        if (subs.Count > 0 && Math.Abs(details.Where(r => r < tr).Sum(r => s.At(r, col.C)?.Num ?? 0m) - cur) <= 0.5m) continue;
                        bool textIn = block.Any(r => s.At(r, col.C)?.NumText == true);
                        Add(new FileFinding
                        {
                            Kind = "tong_khong_khop", Cell = x.Addr, Issue = "Dòng tổng không khớp tổng các dòng chi tiết", Current = Num(cur), Proposed = Num(sum),
                            Basis = $"Cộng {block.Count} dòng chi tiết cột {col.Letter}{(textIn ? " (gồm ô số lưu dạng chữ)" : string.Empty)}", Level = FileLevel.Sure, Impact = sum - cur,
                        }, x);
                    }
                }

                // 8) Thành tiền ≠ số suất × đơn giá
                if (s.Col("suat") is { } q && s.Col("don_gia") is { } p && s.Col("thanh_tien") is { } amt)
                {
                    foreach (int r in details)
                    {
                        if (s.At(r, q.C)?.Num is not { } qv || s.At(r, p.C)?.Num is not { } pv || s.At(r, amt.C) is not { Num: { } av } ac || flaggedSure.Contains(XlSheet.Key(r, amt.C))) continue; // số gõ đè (Cần hỏi thêm) mà sai phép nhân vẫn báo Chắc chắn
                        decimal want = Math.Round(qv * pv, 0);
                        if (Math.Abs(want - av) <= 0.5m) continue;
                        Add(new FileFinding { Kind = "nhan_sai", Cell = ac.Addr, Issue = "Thành tiền khác số suất × đơn giá", Current = Num(av), Proposed = Num(want), Basis = $"{Num(qv)} suất × {Num(pv)} đ", Level = FileLevel.Sure, Impact = want - av }, ac);
                    }
                }

                // 9) Ngày khác tháng của tệp
                var dcol = s.Col("ngay") ?? s.Columns.FirstOrDefault(c => c.Kind == "ngay");
                if (dcol != null)
                {
                    var dates = details.Select(r => s.At(r, dcol.C)).Where(x => x?.Date != null).Select(x => x!).ToList();
                    if (dates.Count >= 5)
                    {
                        var main = dates.GroupBy(x => new DateTime(x.Date!.Value.Year, x.Date.Value.Month, 1)).OrderByDescending(g => g.Count()).First();
                        if (main.Count() * 10 >= dates.Count * 7)
                        {
                            foreach (var x in dates.Where(x => x.Date!.Value.Year != main.Key.Year || x.Date.Value.Month != main.Key.Month))
                            {
                                Add(new FileFinding { Kind = "ngay_sai_thang", Cell = x.Addr, Issue = $"Ngày khác tháng {main.Key:MM/yyyy} của tệp", Current = x.Date!.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), Proposed = "Kiểm lại ngày", Basis = $"{main.Count()}/{dates.Count} dòng thuộc tháng {main.Key:MM/yyyy}", Level = FileLevel.Doubt }, x);
                            }
                        }
                    }
                }

                // 10) Đơn giá khác giá trên đơn hàng (khi khớp được khách và có quyền Đối soát)
                if (price != null && s.Col("khach") is { } kc && s.Col("don_gia") is { } pc && dcol != null)
                {
                    foreach (var g in details.Select(r => (r, k: s.At(r, kc.C)?.Text, d: s.At(r, dcol.C)?.Date, p: s.At(r, pc.C))).Where(t => t.k != null && t.d != null && t.p?.Num != null).GroupBy(t => AssistantExcel.Norm(t.k)))
                    {
                        var bad = new List<(int r, decimal fp, decimal sp, string basis, XlCell cell)>();
                        foreach (var t in g)
                        {
                            if (price(t.k!, t.d!.Value) is { } sys && Math.Abs(sys.Price - t.p!.Num!.Value) > 0.5m) bad.Add((t.r, t.p.Num.Value, sys.Price, sys.Basis, t.p));
                        }
                        if (bad.Count == 0) continue;
                        var f = new FileFinding
                        {
                            Kind = "gia_khac_don", Cell = bad.Count == 1 ? bad[0].cell.Addr : $"{bad[0].cell.Addr}:{bad[^1].cell.Addr}",
                            Issue = $"Đơn giá khác giá trên đơn hàng – {g.First().k} ({bad.Count} dòng)", Current = Money(bad[0].fp) + " đ", Proposed = Money(bad[0].sp) + " đ",
                            Basis = bad[0].basis, Level = FileLevel.Sure,
                        };
                        if (s.Col("suat") is { } qc2) f.Impact = bad.Sum(b => (s.At(b.r, qc2.C)?.Num ?? 0m) * (b.sp - b.fp));
                        Add(f, [.. bad.Select(b => b.cell)]);
                    }
                }
            }
            return [.. all.OrderBy(f => FileLevel.Rank(f.Level)).ThenByDescending(f => Math.Abs(f.Impact ?? 0m)).ThenBy(f => f.Sheet, StringComparer.Ordinal)];
        }

        public static int ColNum(string letters)
        {
            int n = 0;
            foreach (char ch in letters.ToUpperInvariant()) n = n * 26 + (ch - 'A' + 1);
            return n;
        }
    }
}

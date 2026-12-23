using System.Globalization;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>1 nguyên nhân lệch / ảnh hưởng (đồng; dấu theo "tệp − hệ thống" ở kịch bản 2, "kỳ này − kỳ trước" ở kịch bản 3).</summary>
    public sealed class FileCause
    {
        public string Kind { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Basis { get; set; } = string.Empty;
        public string Level { get; set; } = FileLevel.Sure;
        public string? Cell { get; set; }
        public string? Sheet { get; set; }
        public List<(int R, int C)> Cells { get; set; } = [];
    }

    /// <summary>Số đối soát của hệ thống: 1 khách × 1 ngày ăn (gộp các đơn / ca).</summary>
    public sealed class SysRevenueDay
    {
        public Guid CustomerId { get; set; }
        public string? CustomerCode { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public decimal Meals { get; set; }
        public decimal Amount { get; set; }
        /// <summary>Mọi đơn của ngày đã chốt đối soát.</summary>
        public bool Closed { get; set; }
        /// <summary>Có đơn bù (thành tiền 0, có suất nhận).</summary>
        public bool HasComp { get; set; }
        public int Orders { get; set; }
    }

    public sealed class FileMatchAsk
    {
        public string FileName { get; set; } = string.Empty;
        public string? SuggestCode { get; set; }
        public string? SuggestName { get; set; }
        public decimal FileAmount { get; set; }
    }

    public sealed class FileReconResult
    {
        public string Period { get; set; } = string.Empty;
        public decimal FileTotal { get; set; }
        public decimal SysTotal { get; set; }
        public decimal Diff => FileTotal - SysTotal;
        public List<FileCause> Causes { get; set; } = [];
        public decimal Unexplained { get; set; }
        public List<FileMatchAsk> Asks { get; set; } = [];
        public List<string> Notes { get; set; } = [];
        public string Source { get; set; } = string.Empty;
        public string? Sheet { get; set; }
        /// <summary>Số khách của tệp ghép được với hệ thống (0 = chưa so được gì – chỉ hỏi ghép tên).</summary>
        public int Matched { get; set; }
        /// <summary>Bất biến (D-216 e): Σ nguyên nhân + chưa giải thích = số lệch.</summary>
        public bool InvariantOk => Math.Abs(Causes.Sum(c => c.Amount) + Unexplained - Diff) < 0.01m;
    }

    public sealed class FileMarginResult
    {
        public string Period { get; set; } = string.Empty;
        public string PrevPeriod { get; set; } = string.Empty;
        public string MarginLabel { get; set; } = "Lãi sau nguyên liệu";
        public decimal Margin { get; set; }
        public decimal PrevMargin { get; set; }
        public decimal Diff => Margin - PrevMargin;
        public List<FileCause> Causes { get; set; } = [];
        public decimal Unexplained { get; set; }
        public List<string> Notes { get; set; } = [];
        public bool InvariantOk => Math.Abs(Causes.Sum(c => c.Amount) + Unexplained - Diff) < 0.01m;
    }

    /// <summary>
    /// AI-29.5 / 29.6 (D-216 e, f): đối soát doanh thu tệp ↔ hệ thống và nguyên nhân lãi giảm – máy tính, không dùng AI. Phân rã theo thứ tự CỐ ĐỊNH (ghi ở HDSD 15)
    /// để hai lần chạy ra cùng số; phần còn lại → "Chưa giải thích được" (bất biến có test).
    /// </summary>
    public static class AssistantFileAnalysis
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ======================= Kịch bản 2 – đối soát doanh thu =======================
        private sealed class FileRow
        {
            public int R;
            public string Customer = string.Empty;
            public DateTime? Date;
            public decimal Qty;
            public decimal Stated;
            public decimal Calc;
            public XlCell? AmountCell;
        }

        /// <summary>Sheet có cột khách + (thành tiền hoặc suất × đơn giá) – sheet chi tiết doanh thu.</summary>
        public static XlSheet? RevenueSheet(XlBook book)
            => book.Sheets.Where(s => s.Col("khach") != null && (s.Col("thanh_tien") != null || (s.Col("suat") != null && s.Col("don_gia") != null)))
                .OrderByDescending(s => s.DataRowCount).FirstOrDefault();

        /// <summary>Tháng chủ đạo của cột ngày trong tệp (yyyy-MM) – null nếu không có ngày.</summary>
        public static string? FileMonth(XlBook book)
        {
            var s = RevenueSheet(book) ?? book.Sheets.FirstOrDefault();
            var dc = s == null ? null : s.Col("ngay") ?? s.Columns.FirstOrDefault(c => c.Kind == "ngay");
            if (s == null || dc == null) return null;
            var d = s.DataRows.Select(r => s.At(r, dc.C)?.Date).Where(x => x != null).Select(x => x!.Value).ToList();
            return d.Count == 0 ? null : d.GroupBy(x => x.ToString("yyyy-MM", Inv)).OrderByDescending(g => g.Count()).First().Key;
        }

        /// <param name="map">Người dùng xác nhận ghép tên khách trong tệp → mã khách (khi tên gần giống, D-216 e – không tự đoán).</param>
        public static FileReconResult Reconcile(XlBook book, IReadOnlyList<SysRevenueDay> sys, string period, IReadOnlyDictionary<string, string>? map, string source)
        {
            var res = new FileReconResult { Period = period, Source = source };
            var s = RevenueSheet(book);
            if (s == null)
            {
                res.Notes.Add("Không thấy sheet có cột Khách và Thành tiền (hoặc Số suất + Đơn giá) – đặt tên cột rõ ở dòng tiêu đề rồi thử lại");
                res.SysTotal = sys.Sum(x => x.Amount);
                res.Unexplained = res.Diff;
                return res;
            }
            res.Sheet = s.Name;
            var kc = s.Col("khach")!;
            var dc = s.Col("ngay") ?? s.Columns.FirstOrDefault(c => c.Kind == "ngay");
            var qc = s.Col("suat");
            var pc = s.Col("don_gia");
            var ac = s.Col("thanh_tien");
            if (s.Col("ca") != null) res.Notes.Add("Hệ thống chưa tách ca trong đối soát – so theo khách × ngày (gộp các ca của tệp)");
            if (dc == null) res.Notes.Add("Tệp không có cột ngày – so theo khách cho cả kỳ");

            var totals = s.DataRows.Where(r => AssistantFileChecks.IsTotalRow(s, r)).ToHashSet();
            var rows = new List<FileRow>();
            foreach (int r in s.DataRows.Where(r => !totals.Contains(r)))
            {
                string? k = s.At(r, kc.C)?.Text ?? s.At(r, kc.C)?.V?.ToString();
                if (string.IsNullOrWhiteSpace(k)) continue;
                decimal? q = qc == null ? null : s.At(r, qc.C)?.Num, p = pc == null ? null : s.At(r, pc.C)?.Num, a = ac == null ? null : s.At(r, ac.C)?.Num;
                if (a == null && (q == null || p == null)) continue;
                decimal calc = q != null && p != null ? Math.Round(q.Value * p.Value, 0) : a!.Value;
                rows.Add(new FileRow { R = r, Customer = k.Trim(), Date = dc == null ? null : s.At(r, dc.C)?.Date, Qty = q ?? 0m, Stated = a ?? calc, Calc = calc, AmountCell = ac == null ? null : s.At(r, ac.C) });
            }
            // giới hạn theo kỳ: dòng có ngày ngoài kỳ thì bỏ (đã báo ở kiểm lỗi)
            if (DateTime.TryParseExact(period + "-01", "yyyy-MM-dd", Inv, DateTimeStyles.None, out var p0))
            {
                int outside = rows.RemoveAll(x => x.Date != null && (x.Date.Value.Year != p0.Year || x.Date.Value.Month != p0.Month));
                if (outside > 0) res.Notes.Add($"{outside} dòng của tệp có ngày ngoài tháng {p0:MM/yyyy} – không đưa vào đối soát");
            }

            // ghép khách: mã / tên trùng hẳn; người dùng xác nhận; tên gần giống → hỏi (không tự ghép)
            var custs = sys.GroupBy(x => x.CustomerId).Select(g => g.First()).ToList();
            Guid? Match(string name)
            {
                if (map != null && map.FirstOrDefault(kv => AssistantExcel.Norm(kv.Key) == AssistantExcel.Norm(name)) is { Key: not null } mk)
                {
                    var c = custs.FirstOrDefault(c => string.Equals(c.CustomerCode, mk.Value, StringComparison.OrdinalIgnoreCase));
                    if (c != null) return c.CustomerId;
                }
                string n = AssistantExcel.Norm(name);
                return custs.FirstOrDefault(c => string.Equals(c.CustomerCode, name.Trim(), StringComparison.OrdinalIgnoreCase) || AssistantExcel.Norm(c.CustomerName) == n || AssistantExcel.Norm(Strip(c.CustomerName)) == n)?.CustomerId;
            }
            var matched = rows.GroupBy(x => x.Customer, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => Match(g.Key), StringComparer.OrdinalIgnoreCase);
            var matchedIds = matched.Values.Where(v => v != null).Select(v => v!.Value).ToHashSet();
            res.Matched = matchedIds.Count;
            var sysIn = sys.ToList();
            if (custs.Count > 0 && matchedIds.Count * 2 < custs.Count)
            {
                sysIn = [.. sys.Where(x => matchedIds.Contains(x.CustomerId))];
                res.Notes.Add($"Tệp có {matchedIds.Count}/{custs.Count} khách của hệ thống trong kỳ – chỉ so {matchedIds.Count} khách có trong tệp");
            }

            // tổng của tệp: ô tổng nếu có (ghi nhận lỗi cộng tổng), không thì cộng dòng
            decimal statedSum = rows.Sum(x => x.Stated);
            res.FileTotal = statedSum;
            if (ac != null && totals.Count > 0)
            {
                int tr = totals.Max();
                if (s.At(tr, ac.C) is { Num: { } tv } tcell)
                {
                    res.FileTotal = tv;
                    if (Math.Abs(tv - statedSum) > 0.5m)
                    {
                        res.Causes.Add(new FileCause { Kind = "loi_cong_tong", Label = $"Ô tổng {tcell.Addr} cộng sai", Amount = tv - statedSum, Basis = $"{s.Name}!{tcell.Addr} = {AssistantFileChecks.Money(tv)}; các dòng cộng lại {AssistantFileChecks.Money(statedSum)}", Level = FileLevel.Sure, Cell = tcell.Addr, Sheet = s.Name, Cells = [(tcell.R, tcell.C)] });
                    }
                }
            }
            res.SysTotal = sysIn.Sum(x => x.Amount);
            var arith = rows.Where(x => Math.Abs(x.Stated - x.Calc) > 0.5m).ToList();
            if (arith.Count > 0)
            {
                res.Causes.Add(new FileCause { Kind = "loi_nhan", Label = $"Thành tiền khác số suất × đơn giá ({arith.Count} dòng)", Amount = arith.Sum(x => x.Stated - x.Calc), Basis = string.Join(", ", arith.Take(4).Select(x => $"{s.Name}!{x.AmountCell?.Addr}")), Level = FileLevel.Sure, Sheet = s.Name, Cells = [.. arith.Where(x => x.AmountCell != null).Select(x => (x.AmountCell!.R, x.AmountCell.C))] });
            }

            // khách không ghép được → hỏi người dùng; tiền của họ vào "Chưa giải thích được" cho tới khi xác nhận
            foreach (var g in rows.Where(x => matched[x.Customer] == null).GroupBy(x => x.Customer, StringComparer.OrdinalIgnoreCase))
            {
                var near = custs.Select(c => (c, sc: Similar(g.Key, c.CustomerName))).Where(t => t.sc >= 0.5).OrderByDescending(t => t.sc).FirstOrDefault();
                res.Asks.Add(new FileMatchAsk { FileName = g.Key, SuggestCode = near.c?.CustomerCode, SuggestName = near.c?.CustomerName, FileAmount = g.Sum(x => x.Calc) });
            }

            // so khách × ngày (không có ngày: khách × kỳ)
            string Key(Guid id, DateTime? d) => id.ToString("N") + "|" + (dc == null || d == null ? "*" : d.Value.ToString("yyyyMMdd", Inv));
            var fileAgg = rows.Where(x => matched[x.Customer] != null).GroupBy(x => Key(matched[x.Customer]!.Value, x.Date)).ToDictionary(g => g.Key, g => (Qty: g.Sum(x => x.Qty), Amt: g.Sum(x => x.Calc), Name: g.First().Customer, Rows: g.ToList()));
            var sysAgg = sysIn.GroupBy(x => Key(x.CustomerId, x.Date)).ToDictionary(g => g.Key, g => (Qty: g.Sum(x => x.Meals), Amt: g.Sum(x => x.Amount), Closed: g.All(x => x.Closed), Comp: g.Any(x => x.HasComp), Name: g.First().CustomerName, Dates: g.Select(x => x.Date).Distinct().OrderBy(x => x).ToList()));

            var missing = new List<(string name, List<DateTime> dates, decimal amt)>();
            var extra = new List<(string name, DateTime? date, decimal amt, List<FileRow> rows)>();
            decimal qtyEff = 0, priceEff = 0, openEff = 0, compEff = 0;
            int qtyN = 0, priceN = 0, openN = 0, compN = 0;
            var qtyCells = new List<(int, int)>();
            var priceCells = new List<(int, int)>();
            foreach (var key in fileAgg.Keys.Union(sysAgg.Keys).OrderBy(k => k, StringComparer.Ordinal))
            {
                bool inF = fileAgg.TryGetValue(key, out var f), inS = sysAgg.TryGetValue(key, out var y);
                if (!inF)
                {
                    if (y.Amt == 0m) continue;
                    if (!y.Closed) { openEff -= y.Amt; openN++; continue; }
                    missing.Add((y.Name, y.Dates, y.Amt));
                    continue;
                }
                if (!inS)
                {
                    extra.Add((f.Name, f.Rows[0].Date, f.Amt, f.Rows));
                    continue;
                }
                decimal d = f.Amt - y.Amt;
                if (Math.Abs(d) <= 0.5m) continue;
                if (!y.Closed) { openEff += d; openN++; continue; }
                if (y.Qty == 0m || (y.Amt == 0m && y.Comp)) { compEff += d; compN++; continue; }
                decimal ps = y.Amt / y.Qty;
                decimal qe = Math.Round((f.Qty - y.Qty) * ps, 0);
                decimal pe = d - qe; // = Qf × (Pf − Ps) (làm tròn dồn vào giá)
                if (Math.Abs(qe) > 0.5m) { qtyEff += qe; qtyN++; qtyCells.AddRange(f.Rows.Where(x => x.AmountCell != null).Select(x => (x.AmountCell!.R, x.AmountCell.C))); }
                if (Math.Abs(pe) > 0.5m) { priceEff += pe; priceN++; priceCells.AddRange(f.Rows.Where(x => x.AmountCell != null).Select(x => (x.AmountCell!.R, x.AmountCell.C))); }
            }
            foreach (var g in missing.GroupBy(m => m.name))
            {
                var ds = g.SelectMany(m => m.dates).OrderBy(x => x).ToList();
                res.Causes.Add(new FileCause { Kind = "thieu_dong", Label = dc == null ? $"Khách {g.Key} có trong hệ thống, tệp không có" : $"{ds.Count} ngày của khách {g.Key} chưa có trong tệp", Amount = -g.Sum(m => m.amt), Basis = $"Đối soát đã chốt: {Days(ds)}", Level = FileLevel.Sure });
            }
            foreach (var g in extra.GroupBy(m => m.name))
            {
                res.Causes.Add(new FileCause { Kind = "thua_dong", Label = $"Khách {g.Key}: {g.Count()} dòng trong tệp, hệ thống không có", Amount = g.Sum(m => m.amt), Basis = dc == null ? "Không có đối soát trong kỳ" : $"Không có đối soát ngày {Days([.. g.Where(m => m.date != null).Select(m => m.date!.Value)])}", Level = FileLevel.Sure, Sheet = s.Name, Cells = [.. g.SelectMany(m => m.rows).Where(x => x.AmountCell != null).Select(x => (x.AmountCell!.R, x.AmountCell.C))] });
            }
            if (qtyN > 0) res.Causes.Add(new FileCause { Kind = "so_suat", Label = $"Số suất khác hệ thống ({qtyN} khách × ngày)", Amount = qtyEff, Basis = "Suất khách nhận trong đối soát đã chốt × đơn giá hệ thống", Level = FileLevel.Sure, Sheet = s.Name, Cells = qtyCells });
            if (priceN > 0) res.Causes.Add(new FileCause { Kind = "don_gia", Label = $"Đơn giá khác hệ thống ({priceN} khách × ngày)", Amount = priceEff, Basis = "Số suất của tệp × (đơn giá tệp − đơn giá trên đơn hàng)", Level = FileLevel.Sure, Sheet = s.Name, Cells = priceCells });
            if (openN > 0) res.Causes.Add(new FileCause { Kind = "chua_chot", Label = $"Đối soát chưa chốt ({openN} khách × ngày)", Amount = openEff, Basis = "Số hệ thống còn tạm tính, có thể đổi khi chốt", Level = FileLevel.Doubt });
            if (compN > 0) res.Causes.Add(new FileCause { Kind = "don_bu", Label = $"Đơn bù / giao bù không tính tiền ({compN} khách × ngày)", Amount = compEff, Basis = "Hệ thống ghi đơn bù giá 0, tệp tính tiền", Level = FileLevel.Doubt });
            res.Unexplained = res.Diff - res.Causes.Sum(c => c.Amount);
            if (res.Asks.Count > 0) res.Notes.Add($"{res.Asks.Count} tên khách trong tệp chưa ghép được với hệ thống – xác nhận để trợ lý so tiếp");
            return res;
        }

        private static string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"\[[^\]]*\]", " ");

        /// <summary>Độ giống tên (tập từ, bỏ dấu) 0..1 – chỉ để GỢI Ý, không tự ghép.</summary>
        public static double Similar(string a, string b)
        {
            var x = AssistantExcel.Norm(Strip(a)).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
            var y = AssistantExcel.Norm(Strip(b)).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
            if (x.Count == 0 || y.Count == 0) return 0;
            return (double)x.Intersect(y).Count() / x.Union(y).Count();
        }

        public static string Days(List<DateTime> ds)
        {
            if (ds.Count == 0) return string.Empty;
            ds = [.. ds.Distinct().OrderBy(d => d)];
            var parts = new List<string>();
            int i = 0;
            while (i < ds.Count)
            {
                int j = i;
                while (j + 1 < ds.Count && ds[j + 1] == ds[j].AddDays(1)) j++;
                parts.Add(j > i ? $"{ds[i]:dd}–{ds[j]:dd/MM}" : $"{ds[i]:dd/MM}");
                i = j + 1;
            }
            return string.Join(", ", parts.Take(6)) + (parts.Count > 6 ? "…" : string.Empty);
        }

        // ======================= Kịch bản 3 – nguyên nhân lãi giảm =======================
        /// <summary>
        /// Phân rã Δlãi (kỳ này − kỳ trước) theo thứ tự cố định: (1) số suất – (Msau − Mtrước) × lãi / suất kỳ trước, khách mới / thôi tính trọn;
        /// (2) giá bán – Msau × (giá / suất sau − trước); (3) đơn bù – −(chi phí lỗi sau − trước); (4) giá nguyên liệu &amp; định mức món – −Σ món: suất sau × (giá thành chuẩn sau − trước);
        /// (5) hao hụt / vượt định mức – −Σ món: suất sau × ((thực tế − chuẩn) sau − trước); phần còn lại (gồm đổi món / cơ cấu món) → "Chưa giải thích được".
        /// </summary>
        public static FileMarginResult MarginDrop(MealMarginModel cur, MealMarginModel prev, MealMarginModel curDish, MealMarginModel prevDish)
        {
            var res = new FileMarginResult
            {
                Period = cur.Month, PrevPeriod = prev.Month, Margin = cur.Summary.Margin, PrevMargin = prev.Summary.Margin,
                MarginLabel = cur.LaborIncluded ? "Lãi gộp" : "Lãi sau nguyên liệu",
            };
            if (!cur.LaborIncluded) res.Notes.Add("Chưa trừ nhân công và chi phí chung – hệ thống chưa có định mức hai khoản này (D-108); lãi lỗ cuối cùng xem Kết quả kinh doanh khi đã nhập đủ sổ AMIS");
            int prov = cur.Summary.ProvisionalOrders + prev.Summary.ProvisionalOrders;
            string costLevel = prov > 0 ? FileLevel.Doubt : FileLevel.Sure;
            if (prov > 0) res.Notes.Add($"{prov} đơn còn tạm tính giá vốn (lệnh sản xuất chưa đóng) – số giá vốn có thể đổi");
            if (cur.Summary.PendingReconOrders > 0) res.Notes.Add($"{cur.Summary.PendingReconOrders} đơn kỳ {cur.Month} còn chờ đối soát – doanh thu tạm tính");

            static string K(MealMarginRowModel r) => (r.CustomerId?.ToString("N") ?? r.Name ?? string.Empty) + "|" + (r.ContractId?.ToString("N") ?? string.Empty);
            var a = prev.ListRow.GroupBy(K).ToDictionary(g => g.Key, g => (M: g.Sum(x => x.Meals), R: g.Sum(x => x.Revenue), C: g.Sum(x => x.Cost), N: g.First().Name));
            var b = cur.ListRow.GroupBy(K).ToDictionary(g => g.Key, g => (M: g.Sum(x => x.Meals), R: g.Sum(x => x.Revenue), C: g.Sum(x => x.Cost), N: g.First().Name));
            decimal vol = 0, price = 0;
            var volWho = new List<(string n, decimal v)>();
            foreach (var k in a.Keys.Union(b.Keys))
            {
                bool ia = a.TryGetValue(k, out var x), ib = b.TryGetValue(k, out var y);
                if (!ia || x.M == 0m) { if (ib) { vol += y.R - y.C; volWho.Add((y.N ?? "?", y.R - y.C)); } continue; }
                if (!ib || y.M == 0m) { vol -= x.R - x.C; volWho.Add((x.N ?? "?", -(x.R - x.C))); continue; }
                decimal p1 = x.R / x.M, c1 = x.C / x.M, p2 = y.R / y.M;
                decimal v = (y.M - x.M) * (p1 - c1);
                vol += v;
                volWho.Add((y.N ?? "?", v));
                price += y.M * (p2 - p1);
            }
            // giá vốn / suất (−M × Δc) KHÔNG đưa thẳng vào nguyên nhân: tách thành đơn bù · giá NL & định mức · hao hụt; phần còn lại → chưa giải thích.

            decimal fault = -(cur.Summary.FaultCost - prev.Summary.FaultCost);
            var pd = prevDish.ListDish.GroupBy(d => d.DishId).ToDictionary(g => g.Key, g => g.First());
            decimal std = 0, waste = 0;
            var stdWho = new List<(string n, decimal v)>();
            var wasteWho = new List<(string n, decimal v)>();
            foreach (var d in curDish.ListDish)
            {
                if (!pd.TryGetValue(d.DishId, out var o) || d.Portions <= 0) continue;
                if (d.StandardPerPortion is { } s2 && o.StandardPerPortion is { } s1)
                {
                    decimal e = -d.Portions * (s2 - s1);
                    std += e;
                    stdWho.Add((d.DishName ?? "?", e));
                    if (d.ActualPerPortion is { } a2 && o.ActualPerPortion is { } a1)
                    {
                        decimal w = -d.Portions * ((a2 - s2) - (a1 - s1));
                        waste += w;
                        wasteWho.Add((d.DishName ?? "?", w));
                    }
                }
            }
            static string Top(List<(string n, decimal v)> l) => string.Join(", ", l.Where(t => Math.Abs(t.v) >= 1m).OrderBy(t => t.v).Take(3).Select(t => $"{t.n} {AssistantFileChecks.Money(t.v)}"));
            if (Math.Abs(vol) >= 1m) res.Causes.Add(new FileCause { Kind = "so_suat", Label = "Số suất thay đổi", Amount = Math.Round(vol, 0), Basis = Top(volWho) is { Length: > 0 } tv ? "Theo khách: " + tv : "Giá vốn & lãi gộp theo khách", Level = FileLevel.Sure });
            if (Math.Abs(price) >= 1m) res.Causes.Add(new FileCause { Kind = "gia_ban", Label = "Giá bán / suất thay đổi", Amount = Math.Round(price, 0), Basis = "Doanh thu / suất từng khách hai kỳ", Level = FileLevel.Sure });
            if (Math.Abs(fault) >= 1m) res.Causes.Add(new FileCause { Kind = "don_bu", Label = "Đơn bù do lỗi / phản ánh", Amount = Math.Round(fault, 0), Basis = $"Chi phí lỗi {AssistantFileChecks.Money(prev.Summary.FaultCost)} → {AssistantFileChecks.Money(cur.Summary.FaultCost)}", Level = costLevel });
            if (Math.Abs(std) >= 1m) res.Causes.Add(new FileCause { Kind = "gia_nl", Label = "Giá nguyên liệu & định mức món", Amount = Math.Round(std, 0), Basis = Top(stdWho) is { Length: > 0 } ts ? "Giá thành chuẩn / suất theo món: " + ts : "Giá thành chuẩn theo món", Level = costLevel });
            if (Math.Abs(waste) >= 1m) res.Causes.Add(new FileCause { Kind = "hao_hut", Label = "Hao hụt / vượt định mức", Amount = Math.Round(waste, 0), Basis = Top(wasteWho) is { Length: > 0 } tw ? "Thực tế − chuẩn theo món: " + tw : "Thực tế so giá thành chuẩn", Level = costLevel });
            res.Unexplained = res.Diff - res.Causes.Sum(c => c.Amount);
            if (Math.Abs(res.Unexplained) >= 1m) res.Notes.Add("Phần chưa giải thích gồm đổi món / cơ cấu món và chênh lệch giữa giá vốn theo khách với giá thành theo món");
            return res;
        }
    }
}

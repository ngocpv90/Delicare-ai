#nullable enable
using System.Security.Cryptography;
using System.Text;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement
{
    public sealed partial class MasterImportChecker
    {
        /// <summary>
        /// NAP-1.2: số khác thường – không chặn, phải có lý do mới gửi duyệt / nạp được. Chỉ xét dòng sẽ ghi (Thêm / Sửa) và không có lỗi.
        /// "Bếp trưởng xác nhận đúng = Có" trong tệp chỉ hiện cho biết, không thay lý do.
        /// </summary>
        private void Warnings(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            switch (t.Code)
            {
                case "02": SameName(t, rows, "Tên chức vụ", db.Positions.Select(x => (x.Value.Name, x.Key))); break;
                case "05": SameName(t, rows, "Tên ĐVT", db.Units.Where(x => x.Value.UomType != UnitMeasureService.KindPack).Select(x => (x.Value.Name, x.Key))); break;
                case "07": SameName(t, rows, "Tên kho", db.Warehouses.Select(x => (x.Value.Name, x.Key))); break;
                case "11":
                    SameName(t, rows, "Tên NCC", db.Suppliers.Select(x => (x.Value.Name, x.Key)));
                    SameName(t, rows, "Mã số thuế", db.Suppliers.Select(x => (x.Value.TaxCode, x.Key)));
                    break;
                case "12":
                    SameName(t, rows, "Tên nguyên liệu", db.Ingredients.Where(x => x.Value.SourceIngredientId == null).Select(x => (x.Value.Name, x.Key)));
                    foreach (var r in rows) SmallWaste(t, r, "Hao hụt sơ chế (%)");
                    break;
                case "13": PriceWarnings(t, rows); break;
                case "15": SameName(t, rows, "Tên món", db.Dishes.Select(x => (x.Value.Name, x.Key))); break;
                case "16":
                    PortionWarnings(t, rows);
                    foreach (var r in rows) { SmallWaste(t, r, "Hao hụt sơ chế (%)"); SmallWaste(t, r, "Hao hụt chế biến (%)"); }
                    break;
                case "17": SameName(t, rows, "Tên khách", db.Customers.Select(x => (x.Value.Name, x.Key))); break;
                case "20": ContractWarnings(t, rows); break;
                case "22":
                    foreach (var r in rows.Where(r => r.Number("Giá vốn / ĐVT kho (đ)") == 0)) Warn(t, r, "Giá vốn / ĐVT kho (đ)", MasterImportRule.OpeningCostZero, "0", "Giá vốn bằng 0: tồn này không có giá trị, giá thành món dùng tới sẽ thấp hơn thật.");
                    break;
            }
        }

        private void Warn(MasterImportTable t, MasterImportRow r, string column, string rule, string value, string message, string? shown = null)
        {
            if (r.Change == Same || _failed.Contains((t.Code, r.Row))) return;
            var item = Item(MasterImportGroup.Warn, t, r, column, rule, message);
            if (shown != null) item.Value = shown;
            // Khóa đi vào nhật ký nên không mang giá mua.
            if (rule is MasterImportRule.PriceDeviation) value = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..12];
            item.Key = $"{t.Code}|{Key(t, r)}|{rule}|{value}".ToUpperInvariant();
            _check.Items.Add(item);
        }

        private void SmallWaste(MasterImportTable t, MasterImportRow r, string column)
        {
            if (r.Number(column) is { } w && w > 0 && w < options.WasteSuspectBelowPct)
                Warn(t, r, column, MasterImportRule.WasteSmall, column + "=" + Plain(w), $"Hao hụt chỉ {MasterImportReader.Num(w)} %. Nếu ý là {MasterImportReader.Num(w * 100)} % thì sửa lại trong tệp.", MasterImportReader.Num(w) + " %");
        }

        private static string Name(string s) => string.Join(' ', s.Normalize(NormalizationForm.FormC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

        /// <summary>Trùng tên (hoặc MST nhà cung cấp) với dòng trước trong tệp hoặc với mã khác trong hệ thống.</summary>
        private void SameName(MasterImportTable t, IReadOnlyList<MasterImportRow> rows, string column, IEnumerable<(string? Value, string Code)> existing)
        {
            string key = t.Key[0];
            var inFile = rows.Select(r => r.Text(key)).Where(c => c != null).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var inDb = existing.Where(x => !string.IsNullOrWhiteSpace(x.Value) && !inFile.Contains(x.Code)).GroupBy(x => Name(x.Value!)).ToDictionary(g => g.Key, g => g.First().Code);
            var seen = new Dictionary<string, MasterImportRow>();
            string what = column == "Mã số thuế" ? "mã số thuế" : "tên";
            foreach (var r in rows)
            {
                if (r.Text(column) is not { } v) continue;
                string n = Name(v);
                if (seen.TryGetValue(n, out var first)) Warn(t, r, column, MasterImportRule.NameDuplicate, what + "=" + first.Text(key), $"Trùng {what} với dòng {first.Row}.", $"{first.Text(key)} và {r.Text(key)}");
                else
                {
                    seen[n] = r;
                    if (inDb.TryGetValue(n, out string? other)) Warn(t, r, column, MasterImportRule.NameDuplicate, what + "=" + other, $"Trùng {what} với mã {other} đang có trong hệ thống.", $"{other} và {r.Text(key)}");
                }
            }
        }

        // ------------------------------------------------------------ Giá

        private bool CoversGoLive(DateTime? from, DateTime? to) => (from == null || from.Value.Date <= GoLive) && (to == null || to.Value.Date >= GoLive);

        private void PriceWarnings(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            decimal ratio = 1m + options.PriceDeviationPct / 100m;
            int onDay = 0;
            foreach (var g in rows.Where(r => !_failed.Contains((t.Code, r.Row)) && r.Text("Mã nguyên liệu") != null).GroupBy(r => r.Text("Mã nguyên liệu")!, StringComparer.OrdinalIgnoreCase))
            {
                if (!db.Ingredients.TryGetValue(g.Key, out var ing) || BaseUnit(ing) is not { } unit) continue;
                // Giá / ĐVT kho của từng NCC: trong tệp + giá đang hiệu lực của NCC không có trong tệp.
                var prices = new List<(string Supplier, decimal Price, MasterImportRow? Row)>();
                foreach (var r in g)
                {
                    if (r.Text("ĐVT mua") is { } u && db.Units.TryGetValue(u, out var uom) && Factor(uom.Id, unit) is { } f and > 0) prices.Add((r.Text("Mã NCC")!, r.Number("Đơn giá chưa VAT (đ)")!.Value / f, r));
                }
                foreach (var p in PricesOf(ing.Id).Where(p => p.UnitPrice > 0 && !PurchasingRules.IsInactive(p.Status) && CoversGoLive(p.EffectiveFrom, p.EffectiveTo)))
                {
                    if (db.CodeOf(p.SupplierId) is { } s && !prices.Any(x => x.Supplier.Equals(s, StringComparison.OrdinalIgnoreCase)) && Factor(p.PurchaseUomId ?? unit, unit) is { } f and > 0) prices.Add((s, p.UnitPrice!.Value / f, null));
                }
                foreach (var (supplier, price, row) in prices.Where(p => p.Row != null))
                {
                    var others = prices.Where(p => p.Supplier != supplier).Select(p => p.Price).Order().ToList();
                    if (others.Count == 0 || options.PriceDeviationPct <= 0) continue;
                    decimal mid = others.Count % 2 == 1 ? others[others.Count / 2] : (others[others.Count / 2 - 1] + others[others.Count / 2]) / 2m;
                    bool low = price * ratio < mid, high = price > mid * ratio;
                    // Chỉ có hai NCC trong tệp: báo một dòng (dòng rẻ hơn), không bắt giải thích hai lần cho cùng một cặp.
                    if (high && others.Count == 1 && prices.All(p => p.Row != null)) continue;
                    if (!low && !high) continue;
                    decimal pct = Math.Round(Math.Abs(price - mid) / mid * 100m);
                    string code = db.CodeOf(unit) ?? "";
                    Warn(t, row!, "Đơn giá chưa VAT (đ)", MasterImportRule.PriceDeviation, Plain(row!.Number("Đơn giá chưa VAT (đ)")) + row.Text("ĐVT mua"),
                        $"{(low ? "Thấp" : "Cao")} hơn {MasterImportReader.Num(pct)} % so với NCC khác ({MasterImportReader.Num(Math.Round(mid, 2))} đ / {code}).", $"{MasterImportReader.Num(Math.Round(price, 2))} đ / {code}");
                }
                foreach (var r in g)
                {
                    if (r.Date("Áp dụng từ") is not { } from || from < GoLive || prices.Any(p => p.Row == null) || g.Any(x => x.Date("Áp dụng từ") < GoLive)
                        || PricesOf(ing.Id).Any(p => p.EffectiveFrom?.Date != from && CoversGoLive(p.EffectiveFrom, p.EffectiveTo))) continue;
                    if (from == GoLive) onDay++;
                    else Warn(t, r, "Áp dụng từ", MasterImportRule.PriceLate, Plain(from), $"Giá bắt đầu {Day(from)}, sau ngày chạy thật {Day(GoLive)}. Hàng cần trước ngày này sẽ không có giá.");
                }
            }
            if (onDay > 0) _check.Notes.Add($"{onDay:N0} dòng giá bắt đầu đúng {Day(GoLive)}. Đơn đặt từ {Day(GoLive.AddDays(-1))} trở về trước sẽ chưa có giá – nên ghi Áp dụng từ sớm hơn ngày đặt hàng.");
        }

        // ------------------------------------------------------------ Định lượng

        private void PortionWarnings(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            foreach (var (row, finding) in Portions(rows).Where(f => !f.Finding.Blocked))
            {
                string code = row.Text("ĐVT")!, unit = db.Units[code].Name ?? code;
                decimal per = row.Number("Lượng tinh / 100 suất")!.Value / FileServings;
                bool measure = rules.RecipeMeasureUnitPerPortionMax.TryGetValue(code, out decimal max);
                bool low = !measure && per < rules.RecipeCountUnitPerPortionMin;
                if (!measure) max = per > rules.RecipeCountUnitPerPortionMax ? rules.RecipeCountUnitPerPortionMax : rules.RecipePackUnitPerPortionMax;
                string per100 = $"{MasterImportReader.Num(row.Number("Lượng tinh / 100 suất")!.Value)} {unit} / 100 suất";
                string message = low ? $"{MasterImportReader.Num(per)} {unit} mỗi suất, mức thường tối thiểu {MasterImportReader.Num(rules.RecipeCountUnitPerPortionMin)}."
                    : $"{MasterImportReader.Num(per)} {unit} mỗi suất, mức thường tối đa {MasterImportReader.Num(max)}. Nấu 10.000 suất sẽ cần {MasterImportReader.Num(per * 10000m)} {unit}.";
                if (row.Yes("Bếp trưởng xác nhận đúng")) message += " Tệp có ghi bếp trưởng xác nhận, vẫn cần lý do ở đây.";
                Warn(t, row, "Lượng tinh / 100 suất", low ? MasterImportRule.PortionLow : MasterImportRule.PortionHigh, $"{Plain(row.Number("Lượng tinh / 100 suất"))} {code}", message, per100);
            }
        }

        // ------------------------------------------------------------ Hợp đồng

        private void ContractWarnings(MasterImportTable t, IReadOnlyList<MasterImportRow> rows)
        {
            foreach (var g in rows.Where(r => r.Text("Mã khách") != null && r.Date("Hiệu lực từ") != null).GroupBy(r => r.Text("Mã khách")!, StringComparer.OrdinalIgnoreCase))
            {
                var spans = g.Select(r => (No: r.Text("Số hợp đồng giấy"), From: r.Date("Hiệu lực từ")!.Value, To: r.Date("Hiệu lực đến"), Row: (MasterImportRow?)r)).ToList();
                foreach (var (no, c) in db.Contracts)
                {
                    if (string.Equals(db.CodeOf(c.CustomerId), g.Key, StringComparison.OrdinalIgnoreCase) && !spans.Any(s => string.Equals(s.No, no, StringComparison.OrdinalIgnoreCase))) spans.Insert(0, (no, c.EffectiveFrom, c.EffectiveTo, null));
                }
                for (int i = 0; i < spans.Count; i++)
                {
                    if (spans[i].Row is not { } r) continue;
                    if (spans.Take(i).FirstOrDefault(s => s.From <= (spans[i].To ?? DateTime.MaxValue) && spans[i].From <= (s.To ?? DateTime.MaxValue)) is { No: { } other })
                        Warn(t, r, "Mã khách", MasterImportRule.ContractMulti, other, $"Khách {g.Key} có hai hợp đồng cùng hiệu lực: {other} và {spans[i].No}.");
                    if (spans[i].From > GoLive && !spans.Any(s => CoversGoLive(s.From, s.To)))
                        Warn(t, r, "Hiệu lực từ", MasterImportRule.ContractLate, Plain(spans[i].From), $"Hợp đồng hiệu lực từ {Day(spans[i].From)}, sau ngày chạy thật {Day(GoLive)}. Đơn trước ngày này chưa có hợp đồng.");
                }
            }
        }
    }
}

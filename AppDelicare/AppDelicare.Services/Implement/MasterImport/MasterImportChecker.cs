#nullable enable
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement
{
    /// <summary>Kết quả kiểm của một đợt trong một tệp.</summary>
    public sealed class MasterImportCheck
    {
        public required int Wave { get; init; }
        public DateTime? GoLiveDate { get; init; }
        public List<MasterImportTableRows> Tables { get; } = [];
        public List<MasterImportRowModel> Items { get; } = [];
        public List<string> Notes { get; } = [];
        public int TotalRows => Tables.Sum(t => t.Rows.Count);
        public int Errors => Items.Count(i => i.Group == MasterImportGroup.Error);
        public int Warns => Items.Count(i => i.Group == MasterImportGroup.Warn);
        public int Count(string change) => Tables.Sum(t => t.Rows.Count(r => r.Change == change));
        public MasterImportTableRows? Table(string code) => Tables.FirstOrDefault(t => t.Table == code);
    }

    /// <summary>
    /// NAP-1.1 (D-223): kiểm một đợt với dữ liệu hệ thống – chưa ghi gì. Luật nghiệp vụ gọi lại hàm của form (CodeRules, CustomerRules, EmployeeRules, RecipePortionRules,
    /// ProductionRules, SupplierMaterialService…). Lúc gửi duyệt còn ghi thử rồi hoàn tác để chắc mọi luật của Service đều qua.
    /// </summary>
    public sealed partial class MasterImportChecker(MasterImportFile file, MasterImportLookup db, BusinessRulesOptions rules, MasterImportOptions options, DateTime today)
    {
        private readonly Dictionary<string, Dictionary<string, MasterImportRow>> _fileKeys = [];
        private readonly HashSet<(string Table, int Row)> _failed = [];
        private readonly Dictionary<(Guid, Guid), decimal?> _factors = [];
        private MasterImportCheck _check = null!;
        private DateTime GoLive => _check.GoLiveDate ?? today;

        public MasterImportCheck Run(int wave, IReadOnlyList<MasterImportTable> tables)
        {
            _check = new MasterImportCheck { Wave = wave, GoLiveDate = file.GoLiveDate };
            foreach (var table in tables.Where(t => file.Rows.ContainsKey(t.Code)))
            {
                _check.Tables.Add(new MasterImportTableRows(table.Code, table.Name, file.Rows[table.Code]));
            }
            var codes = tables.Select(t => t.Code).ToHashSet();
            foreach (var e in file.Errors.Where(e => codes.Contains(e.Table)))
            {
                _check.Items.Add(e);
                _failed.Add((e.Table, e.Row));
            }
            foreach (var t in Loaded()) Normalize(t.Table, t.Rows);
            foreach (var t in Loaded()) Keys(t.Table, t.Rows);
            foreach (var t in Loaded()) References(t.Table, t.Rows);
            foreach (var t in Loaded()) Rules(t.Table, t.Rows);
            if (file.GoLiveDate == null) _check.Notes.Add("Sheet HUONG_DAN chưa có ngày bắt đầu chạy thật (ô C5) – hệ thống lấy ngày hôm nay để kiểm hạn dùng, ngày áp dụng giá.");
            foreach (var t in Loaded()) Compare(t.Table, t.Rows);
            foreach (var t in Loaded()) PortionLocks(t.Table, t.Rows);
            foreach (var t in Loaded()) Warnings(t.Table, t.Rows);
            foreach (var t in Loaded())
            {
                foreach (var row in t.Rows.Where(r => r.Change == Add && !_failed.Contains((t.Table.Code, r.Row))))
                {
                    _check.Items.Add(Item(MasterImportGroup.Add, t.Table, row, null, null, Summary(t.Table, row)));
                }
            }
            return _check;
        }

        private const string Add = "ADD", Edit = "EDIT", Same = "SAME";

        private IEnumerable<(MasterImportTable Table, IReadOnlyList<MasterImportRow> Rows)> Loaded() => _check.Tables.Select(t => (MasterImportSchema.ByCode[t.Table], t.Rows)).ToList();

        // ------------------------------------------------------------ Ghi kết quả

        private MasterImportRowModel Item(string group, MasterImportTable table, MasterImportRow row, string? column, string? rule, string? message, string? fix = null) => new()
        {
            Group = group, Table = table.Code, TableName = table.Name, Row = row.Row, Column = column, Subject = Subject(table, row), Rule = rule, Message = message, Fix = fix,
            Value = column == null || group == MasterImportGroup.Add ? null : Show(table, column, row.Values.GetValueOrDefault(column)),
        };

        private void Error(MasterImportTable table, MasterImportRow row, string? column, string rule, string message, string? fix = null)
        {
            _failed.Add((table.Code, row.Row));
            _check.Items.Add(Item(MasterImportGroup.Error, table, row, column, rule, message, fix));
        }

        private bool Bad(MasterImportTable table, MasterImportRow row, string column) => file.BadCells.Contains((table.Code, row.Row, column));
        private static string? Key(MasterImportTable table, MasterImportRow row) => table.Key.All(k => row.Values.GetValueOrDefault(k) == null) ? null
            : string.Join("|", table.Key.Select(k => Plain(row.Values.GetValueOrDefault(k))));
        private static string Plain(object? v) => v switch { null => string.Empty, DateTime d => d.ToString("yyyyMMdd"), decimal d => d.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture), _ => v.ToString()!.Trim().ToUpperInvariant() };

        /// <summary>Giá trị hiển thị: mã danh sách → chữ, số kiểu Việt, ngày dd/MM/yyyy.</summary>
        private static string? Show(MasterImportTable table, string column, object? v) => v switch
        {
            null => null,
            bool b => b ? "Có" : "Không",
            decimal d => MasterImportReader.Num(d),
            DateTime d => d.ToString("dd/MM/yyyy"),
            TimeSpan t => t.ToString(@"hh\:mm"),
            string s when table.Columns.FirstOrDefault(c => c.Name == column)?.List is { } list => list.FirstOrDefault(x => x.Value == s).Key ?? s,
            _ => v.ToString(),
        };

        private string Subject(MasterImportTable table, MasterImportRow row)
        {
            string? T(string c) => row.Text(c);
            string? first = table.Code switch
            {
                "13" => $"{T("Mã NCC")} · {NameOfIngredient(T("Mã nguyên liệu"))}",
                "16" => $"{T("Mã món")} · {NameOfIngredient(T("Mã nguyên liệu"))}",
                "18" => $"{T("Mã khách")} · {T("Họ tên")}",
                "21" => $"{T("Số hợp đồng giấy")} · {Show(table, "Bữa", T("Bữa"))}",
                "20" => $"{T("Số hợp đồng giấy")} · {T("Mã khách")}",
                "22" => $"{T("Mã kho")} · {NameOfIngredient(T("Mã nguyên liệu"))}",
                "23" => $"{Show(table, "Loại khay / hộp", T("Loại khay / hộp"))} · {T("Mã khách đang giữ") ?? "tại bếp"}",
                "10" or "14" => T(table.Key[0]),
                _ => string.Join(" · ", new[] { T(table.Key[0]), T(table.Columns.First(c => c.Name.StartsWith("Tên", StringComparison.Ordinal) || c.Name is "Họ tên" or "Biển số" or "Loại bao gói").Name) }.Where(x => x != null)),
            };
            return first?.Trim(' ', '·') ?? string.Empty;
        }

        private string? NameOfIngredient(string? code) => code == null ? null : db.Ingredients.TryGetValue(code, out var i) ? $"{code} {i.Name}" : code;

        private static string Summary(MasterImportTable table, MasterImportRow row)
            => string.Join(" · ", table.Columns.Where(c => !table.Key.Contains(c.Name) && !(c.Type is MasterImportColumnType.Phone) && c.Name is not ("MST / CCCD" or "Mã số thuế" or "Email" or "Địa chỉ" or "Ngày sinh"))
                .Select(c => (c, V: Show(table, c.Name, row.Values.GetValueOrDefault(c.Name)))).Where(x => x.V != null)
                .Select(x => x.c.Type is MasterImportColumnType.Text or MasterImportColumnType.List or MasterImportColumnType.Code ? x.V! : $"{x.c.Name}: {x.V}").Take(5));

        // ------------------------------------------------------------ Mã, thiếu, trùng, tham chiếu

        private void Normalize(MasterImportTable table, IReadOnlyList<MasterImportRow> rows)
        {
            foreach (var column in table.Columns.Where(c => c.Type == MasterImportColumnType.Code))
            {
                bool own = table.Key.Contains(column.Name) && column.Ref == null, user = own ? table.UserCode : column.Ref != null && MasterImportSchema.ByCode[column.Ref].UserCode;
                if (!user) continue;
                foreach (var row in rows)
                {
                    if (row.Text(column.Name) is not { } raw) continue;
                    var (code, error) = CodeRules.NormalizeUserCode(raw);
                    if (error == null) row.Values[column.Name] = code;
                    else if (own) Error(table, row, column.Name, MasterImportRule.CodeFormat, error, "Dùng chữ không dấu, số, gạch ngang hoặc gạch dưới.");
                }
            }
            foreach (var column in table.Columns.Where(c => c.Required))
            {
                foreach (var row in rows.Where(r => r.Values.GetValueOrDefault(column.Name) == null && !Bad(table, r, column.Name)))
                {
                    Error(table, row, column.Name, MasterImportRule.Required, $"Thiếu {column.Name}.", "Điền ô này.");
                }
            }
        }

        private void Keys(MasterImportTable table, IReadOnlyList<MasterImportRow> rows)
        {
            var seen = new Dictionary<string, MasterImportRow>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                if (table.Key.Any(k => Bad(table, row, k)) || Key(table, row) is not { } key) continue;
                if (seen.TryGetValue(key, out var first)) Error(table, row, table.Key[0], MasterImportRule.Duplicate, $"Trùng {string.Join(" + ", table.Key)} với dòng {first.Row}.", "Giữ một dòng, xóa dòng còn lại.");
                else seen[key] = row;
            }
            _fileKeys[table.Code] = seen;
        }

        private bool InFile(string table, string code) => _fileKeys.TryGetValue(table, out var d) && d.ContainsKey(Plain(code));

        private void References(MasterImportTable table, IReadOnlyList<MasterImportRow> rows)
        {
            foreach (var column in table.Columns.Where(c => c.Ref != null))
            {
                var target = MasterImportSchema.ByCode[column.Ref!];
                foreach (var row in rows)
                {
                    if (row.Text(column.Name) is { } code && !InFile(column.Ref!, code) && !db.Exists(column.Ref!, code))
                    {
                        Error(table, row, column.Name, MasterImportRule.RefMissing, $"Chưa có \"{code}\" ở bảng {target.Code} – {target.Name}.", $"Thêm vào sheet {target.Sheet} hoặc sửa lại cho đúng.");
                    }
                }
            }
        }

        /// <summary>1 đơn vị <paramref name="from"/> = bao nhiêu <paramref name="to"/>; null = không quy đổi được.</summary>
        private decimal? Factor(Guid from, Guid to)
        {
            if (from == to) return 1m;
            if (_factors.TryGetValue((from, to), out var known)) return known;
            var best = new Dictionary<Guid, decimal> { [from] = 1m };
            var queue = new Queue<Guid>([from]);
            decimal? result = null;
            while (queue.Count > 0 && result == null)
            {
                Guid u = queue.Dequeue();
                foreach (var c in db.Conversions.Where(c => (c.EffectiveFrom == null || c.EffectiveFrom <= GoLive) && (c.EffectiveTo == null || c.EffectiveTo >= GoLive)))
                {
                    (Guid next, decimal f) = c.FromUnitId == u ? (c.ToUnitId, c.ConversionFactor) : c.ToUnitId == u ? (c.FromUnitId, 1m / c.ConversionFactor) : (Guid.Empty, 0m);
                    if (next == Guid.Empty || best.ContainsKey(next)) continue;
                    best[next] = best[u] * f;
                    if (next == to) result = best[next];
                    queue.Enqueue(next);
                }
            }
            return _factors[(from, to)] = result;
        }

        private static Guid? BaseUnit(Ingredient? i) => i?.BaseUnitId is { } b && b != Guid.Empty ? b : i?.BaseUomId is { } o && o != Guid.Empty ? o : null;
        private static string Day(DateTime d) => d.ToString("dd/MM/yyyy");
    }
}

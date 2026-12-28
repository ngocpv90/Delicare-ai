#:package ClosedXML@0.105.0
#:package Microsoft.Data.SqlClient@5.2.2
#:property PublishAot=false
// DLM-0 (D-230 h): xuất danh sách món đang bán để BẾP xác nhận công thức đang ghi cân chín hay cân sống. CHỈ ĐỌC (SELECT), không sửa dữ liệu.
// Chạy: dotnet run tools/dlm/xuat-dinh-luong.cs -- <DB> <tệp.xlsx>   (máy chủ (localdb)\MSSQLLocalDB, tài khoản Windows)
using ClosedXML.Excel;
using Microsoft.Data.SqlClient;

string dbName = args.Length > 0 ? args[0] : "AppDelicare_DLM", output = args.Length > 1 ? args[1] : "DLM0.xlsx";
using var cn = new SqlConnection(new SqlConnectionStringBuilder { DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = dbName, IntegratedSecurity = true, TrustServerCertificate = true, ApplicationIntent = ApplicationIntent.ReadOnly }.ConnectionString);
cn.Open();
const string Sql = """
SELECT d.Id, d.Code, d.Name, c.Name Cat, d.StandardServingSize, du.Code DUnit, du.DecimalPrecision DPrec, r.VersionCode, ISNULL(NULLIF(r.StandardOutputQty,0),100) Serv,
       l.Quantity, u.Code UCode, u.Name UName, u.DecimalPrecision UPrec, l.WastePercent, l.ExpectedWasteRate, i.Name Ing, i.StandardWastePercent, ic.Name ICat
FROM Dishe d JOIN Recipe r ON r.DishId=d.Id AND r.IsDeleted=0 AND r.IsActive=1 AND r.Status='Locked'
JOIN RecipeLine l ON l.RecipeId=r.Id AND l.IsDeleted=0 JOIN Ingredient i ON i.Id=l.IngredientId
LEFT JOIN UnitMeasure u ON u.Id=l.UnitId LEFT JOIN DishCategorie c ON c.Id=d.DishCategoryId LEFT JOIN IngredientCategorie ic ON ic.Id=i.IngredientCategoryId
LEFT JOIN UnitMeasure du ON du.Id=d.DefaultUnitId
WHERE d.IsDeleted=0 AND d.Status='Active' AND d.Code NOT LIKE 'BB-%' AND d.Name NOT LIKE N'%[[]DEMO]%' AND d.Code NOT LIKE '%DEMO%'
ORDER BY c.Name, d.Name, l.SortOrder, l.SequenceNo
""";
// Ngày phục vụ gần nhất: gom một lần (không truy vấn lồng theo từng dòng).
var lastServed = new Dictionary<Guid, DateTime>();
using (var cmd = new SqlCommand("""
WITH used AS (SELECT DISTINCT ol.MenuId, o.MealDate, ((DATEDIFF(day,'19000101',o.MealDate)%7)+1) Dow FROM OrderLine ol JOIN [Order] o ON o.Id=ol.OrderId AND o.IsDeleted=0 WHERE ol.IsDeleted=0 AND ol.MenuId IS NOT NULL)
SELECT ml.DishId, MAX(used.MealDate) FROM used JOIN MenuLine ml ON ml.MenuId=used.MenuId AND ml.DayOfWeek=used.Dow AND ml.IsDeleted=0 GROUP BY ml.DishId
""", cn) { CommandTimeout = 60 })
using (var rd = cmd.ExecuteReader()) while (rd.Read()) lastServed[rd.GetGuid(0)] = rd.GetDateTime(1);
var rows = new List<Row>();
using (var cmd = new SqlCommand(Sql, cn) { CommandTimeout = 60 })
using (var rd = cmd.ExecuteReader())
    while (rd.Read())
    {
        string S(string n) => rd[n] is DBNull ? "" : Convert.ToString(rd[n])!.Trim();
        decimal? D(string n) => rd[n] is DBNull ? null : Convert.ToDecimal(rd[n]);
        rows.Add(new((Guid)rd["Id"], S("Code"), S("Name"), S("Cat"), D("StandardServingSize"), S("DUnit"), D("DPrec") == 0, S("VersionCode"), D("Serv")!.Value, D("Quantity")!.Value, S("UCode"), S("UName"),
            D("UPrec") == 0, D("WastePercent") ?? D("StandardWastePercent"), D("ExpectedWasteRate"), S("Ing"), S("ICat"), lastServed.TryGetValue((Guid)rd["Id"], out var last) ? last : null));
    }
var noRecipe = new List<(string, string, string)>();
using (var cmd = new SqlCommand("SELECT d.Code,d.Name,ISNULL(c.Name,'') FROM Dishe d LEFT JOIN DishCategorie c ON c.Id=d.DishCategoryId WHERE d.IsDeleted=0 AND d.Status='Active' AND d.Code NOT LIKE 'BB-%' AND d.Name NOT LIKE N'%[[]DEMO]%' AND d.Code NOT LIKE '%DEMO%' AND NOT EXISTS(SELECT 1 FROM Recipe r JOIN RecipeLine l ON l.RecipeId=r.Id AND l.IsDeleted=0 WHERE r.DishId=d.Id AND r.IsDeleted=0 AND r.IsActive=1 AND r.Status='Locked') ORDER BY 3,2", cn))
using (var rd = cmd.ExecuteReader()) while (rd.Read()) noRecipe.Add((rd.GetString(0), rd.GetString(1), rd.GetString(2)));

// Gam của 1 dòng cho 1 suất (null = nguyên liệu đếm được / chưa đổi được ra gam).
static decimal? Grams(Row r) => r.UCode.ToLowerInvariant() switch { "kg" => 1000m, "g" or "gam" => 1m, "lit" or "l" => 1000m, "ml" => 1m, _ => r.UName.Contains("kg", StringComparison.OrdinalIgnoreCase) ? 1000m : (decimal?)null } is { } k ? r.Qty / r.Serv * k : null;
static bool Dry(Row r) => !r.Ing.Contains("tươi", StringComparison.OrdinalIgnoreCase) && (r.ICat is "Gạo" || r.ICat.StartsWith("Bún, phở") || r.Ing.Contains("khô", StringComparison.OrdinalIgnoreCase) || r.Ing.StartsWith("Gạo") || r.Ing.StartsWith("Miến") || r.Ing.StartsWith("Đỗ "));
static bool Spice(Row r) => r.ICat.StartsWith("Gia vị");
static bool Protein(Row r) => r.ICat.StartsWith("Thịt") || r.ICat.StartsWith("Thủy");
// Nguyên liệu này có món khác khai hao hụt nấu > 0 → khai 0 % ở món này là điểm đáng hỏi.
var hasLoss = rows.Where(r => r.Cook > 0).GroupBy(r => r.Ing).ToDictionary(g => g.Key, g => Math.Round(g.Average(x => x.Cook!.Value), 0));

using var wb = new XLWorkbook();
var ws = wb.AddWorksheet("Bếp xác nhận");
string[] heads = ["STT", "Mã món", "Tên món", "Nhóm món", "Ngày phục vụ gần nhất", "Nguyên liệu chính (1 suất)", "Định lượng 1 suất đang khai (g)", "Tổng nguyên liệu ÷ suất (g)", "Chênh (g)", "Hao hụt nấu", "Hao hụt sơ chế",
    "Lượng sống hệ thống đang mua / suất (g)", "Loại món", "Nghi ghi cân sống", "Vì sao nghi", "BẾP GHI: số trong công thức là cân chín hay cân sống?", "BẾP GHI: định lượng chín đúng của 1 suất", "BẾP GHI: ghi chú (đồ khô nở mấy lần, 1 suất mấy cái…)"];
ws.Cell(1, 1).Value = "DANH SÁCH MÓN ĐANG BÁN – BẾP XÁC NHẬN ĐỊNH LƯỢNG (cân chín hay cân sống)";
ws.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
ws.Cell(2, 1).Value = "Bếp chỉ cần điền 3 cột màu vàng. Dòng nền cam là món cần xem trước. Cách tính đang dùng: hệ thống coi số trong công thức là cân chín, rồi chia hao hụt nấu và hao hụt sơ chế để ra lượng sống phải mua.";
for (int i = 0; i < heads.Length; i++) ws.Cell(4, i + 1).Value = heads[i];
int row = 5, stt = 0, suspect = 0, nCount = 0, nDry = 0, nMissing = 0;
string Pct(IEnumerable<Row> ls, Func<Row, decimal?> f) => string.Join("; ", ls.Where(l => f(l) > 0).Select(l => $"{l.Ing} {f(l):0.##} %"));
foreach (var g in rows.GroupBy(r => r.Id).Select(g => g.ToList()).Select(ls =>
{
    var main = ls.Where(l => !Spice(l)).ToList();
    bool byPiece = ls[0].DCount || (main.Count > 0 && main.All(l => l.Count) );
    var why = new List<string>();
    if (!byPiece)
    {
        foreach (var l in main.Where(Protein))
        {
            if ((l.Cook ?? 0) <= 0) why.Add(hasLoss.TryGetValue(l.Ing, out var avg) ? $"{l.Ing}: hao hụt nấu để trống / 0 %, món khác khai khoảng {avg:0} %" : $"{l.Ing}: thịt, cá mà hao hụt nấu để trống / 0 %");
        }
        foreach (var l in main.Where(Dry)) why.Add(Grams(l) is { } x && x < 150 ? $"{l.Ing}: đồ khô {x:0.#} g / suất, nhiều khả năng là cân khô" : $"{l.Ing}: đồ khô, chưa khai tỷ lệ nở");
        decimal sum = ls.Sum(l => Grams(l) ?? 0);
        if (ls[0].Size is > 0 and var s && sum > s * 1.15m) why.Add($"tổng nguyên liệu {sum:0} g lớn hơn định lượng khai {s:0} g");
    }
    return (ls, main, byPiece, dry: main.Any(Dry), why);
}).OrderByDescending(x => x.why.Count > 0).ThenByDescending(x => x.ls[0].Last ?? DateTime.MinValue).ThenBy(x => x.ls[0].Name))
{
    var f = g.ls[0]; stt++;
    decimal sum = g.ls.Sum(l => Grams(l) ?? 0m), raw = g.ls.Sum(l => (Grams(l) ?? 0m) / (1 - Math.Clamp(l.Cook ?? 0, 0, 99) / 100m) / (1 - Math.Clamp(l.Prep ?? 0, 0, 99) / 100m));
    string kind = g.byPiece ? "Theo cái" : g.dry ? "Có đồ khô" : "Theo gam";
    if (g.why.Count > 0) suspect++; if (g.byPiece) nCount++; if (g.dry) nDry++; if (f.Size is null) nMissing++;
    ws.Cell(row, 1).Value = stt; ws.Cell(row, 2).Value = f.Code; ws.Cell(row, 3).Value = f.Name; ws.Cell(row, 4).Value = f.Cat;
    if (f.Last is { } ld) { ws.Cell(row, 5).Value = ld.Date; ws.Cell(row, 5).Style.DateFormat.Format = "dd/MM/yyyy"; }
    ws.Cell(row, 6).Value = string.Join("; ", (g.main.Count > 0 ? g.main : g.ls).Select(l => Grams(l) is { } x ? $"{l.Ing} {x:0.#} g" : $"{l.Ing} {l.Qty / l.Serv:0.###} {l.UName}"));
    if (f.Size is { } sz) { ws.Cell(row, 7).Value = sz; if (sum > 0) ws.Cell(row, 9).Value = Math.Round(sum - sz, 1); } else ws.Cell(row, 7).Value = "chưa khai";
    if (sum > 0) { ws.Cell(row, 8).Value = Math.Round(sum, 1); ws.Cell(row, 12).Value = Math.Round(raw, 1); }
    ws.Cell(row, 10).Value = Pct(g.ls, l => l.Cook); ws.Cell(row, 11).Value = Pct(g.ls, l => l.Prep);
    ws.Cell(row, 13).Value = kind; ws.Cell(row, 14).Value = g.why.Count > 0 ? "Nghi" : ""; ws.Cell(row, 15).Value = string.Join("; ", g.why);
    if (g.why.Count > 0) ws.Range(row, 1, row, 15).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF1E0");
    ws.Range(row, 16, row, 18).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF9C4");
    row++;
}
var head = ws.Range(4, 1, 4, heads.Length); head.Style.Font.SetBold().Alignment.SetWrapText().Fill.SetBackgroundColor(XLColor.FromHtml("#EFF5E5")).Alignment.SetVertical(XLAlignmentVerticalValues.Center);
if (row > 5) ws.Range(5, 16, row - 1, 16).CreateDataValidation().List("\"Cân chín,Cân sống,Không chắc\"", true);
double[] w = [5, 11, 30, 16, 12, 42, 13, 13, 9, 26, 26, 15, 11, 9, 46, 20, 18, 32];
for (int i = 0; i < w.Length; i++) ws.Column(i + 1).Width = w[i];
var all = ws.Range(4, 1, Math.Max(row - 1, 4), heads.Length); all.Style.Border.SetInsideBorder(XLBorderStyleValues.Hair).Border.SetOutsideBorder(XLBorderStyleValues.Thin).Alignment.SetWrapText().Alignment.SetVertical(XLAlignmentVerticalValues.Top);
all.SetAutoFilter(); ws.SheetView.Freeze(4, 3);
ws.PageSetup.PageOrientation = XLPageOrientation.Landscape; ws.PageSetup.PaperSize = XLPaperSize.A3Paper; ws.PageSetup.FitToPages(1, 0); ws.PageSetup.SetRowsToRepeatAtTop(4, 4);

var w2 = wb.AddWorksheet("Chi tiết nguyên liệu");
string[] h2 = ["Mã món", "Tên món", "Nguyên liệu", "Nhóm nguyên liệu", "Lượng 1 suất", "Đơn vị", "Quy ra gam", "Hao hụt nấu (%)", "Hao hụt sơ chế (%)", "Lượng sống / suất (g)", "Đếm được", "Đồ khô"];
for (int i = 0; i < h2.Length; i++) w2.Cell(1, i + 1).Value = h2[i];
int r2 = 2;
foreach (var l in rows)
{
    w2.Cell(r2, 1).Value = l.Code; w2.Cell(r2, 2).Value = l.Name; w2.Cell(r2, 3).Value = l.Ing; w2.Cell(r2, 4).Value = l.ICat; w2.Cell(r2, 5).Value = Math.Round(l.Qty / l.Serv, 5); w2.Cell(r2, 6).Value = l.UName;
    if (Grams(l) is { } x) { w2.Cell(r2, 7).Value = Math.Round(x, 2); w2.Cell(r2, 10).Value = Math.Round(x / (1 - Math.Clamp(l.Cook ?? 0, 0, 99) / 100m) / (1 - Math.Clamp(l.Prep ?? 0, 0, 99) / 100m), 2); }
    if (l.Cook is { } ck) w2.Cell(r2, 8).Value = ck; if (l.Prep is { } pp) w2.Cell(r2, 9).Value = pp;
    w2.Cell(r2, 11).Value = l.Count ? "Có" : ""; w2.Cell(r2, 12).Value = Dry(l) ? "Có" : ""; r2++;
}
w2.Range(1, 1, 1, h2.Length).Style.Font.SetBold(); w2.Range(1, 1, r2 - 1, h2.Length).SetAutoFilter(); w2.SheetView.FreezeRows(1); w2.Columns().AdjustToContents(1, 200, 8, 40);
var w3 = wb.AddWorksheet("Món chưa có công thức");
w3.Cell(1, 1).Value = "Mã món"; w3.Cell(1, 2).Value = "Tên món"; w3.Cell(1, 3).Value = "Nhóm món"; w3.Row(1).Style.Font.SetBold();
int r3 = 2; foreach (var (a, b, c) in noRecipe) { w3.Cell(r3, 1).Value = a; w3.Cell(r3, 2).Value = b; w3.Cell(r3++, 3).Value = c; }
w3.Columns().AdjustToContents();
wb.SaveAs(output);
Console.WriteLine($"mon={stt} nghi={suspect} theo_cai={nCount} do_kho={nDry} chua_khai_dinh_luong={nMissing} dong_nl={rows.Count} chua_co_cong_thuc={noRecipe.Count} -> {output}");

record Row(Guid Id, string Code, string Name, string Cat, decimal? Size, string DUnit, bool DCount, string Version, decimal Serv, decimal Qty, string UCode, string UName, bool Count, decimal? Prep, decimal? Cook, string Ing, string ICat, DateTime? Last);

using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-1.4b (D-162 j): báo cáo Dưới tồn tối thiểu – Excel từ cùng nguồn với màn Tồn kho (GetSummary, lọc dưới mức tối thiểu): khả dụng, tối thiểu, thiếu so tối thiểu,
    /// gợi ý mua tới mức an toàn (an toàn → điểm đặt hàng → tối thiểu), NCC ưu tiên. Bản tin kho sáng (khối wh-duoi-toi-thieu) và chuông đọc cùng quy tắc.
    /// </summary>
    public partial class InventoryBalanceService
    {
        public async Task<IResult<FileContentModel>> ExportBelowMin(InventorySummaryRequest request)
        {
            try
            {
                request.BelowMin = true;
                var summary = await GetSummary(request);
                var rows = (summary.ListData ?? []).ToList();
                var ingIds = rows.Select(r => r.IngredientId).Distinct().ToList();
                var preferred = (await (from sm in _unitOfWork.DbContext.SupplierMaterial.AsNoTracking()
                                        join s in _unitOfWork.DbContext.Supplier.AsNoTracking() on sm.SupplierId equals s.Id
                                        where !sm.IsDeleted && ingIds.Contains(sm.IngredientId) && (sm.Status == null || sm.Status == "Active")
                                        select new { sm.IngredientId, sm.IsPreferred, sm.UnitPrice, s.Name }).ToListAsync())
                    .GroupBy(x => x.IngredientId)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.IsPreferred).ThenBy(x => x.UnitPrice ?? decimal.MaxValue).First().Name);
                using var wb = new XLWorkbook();
                var ws = wb.AddWorksheet("Duoi ton toi thieu");
                ws.Cell(1, 1).Value = $"Nguyên liệu dưới tồn tối thiểu – {_clock.Now:dd/MM/yyyy HH:mm}";
                ws.Cell(1, 1).Style.Font.Bold = true;
                string[] head = ["Mã", "Nguyên liệu", "Kho", "ĐVT", "Xuất được", "Tối thiểu", "Thiếu so tối thiểu", "An toàn", "Điểm đặt hàng", "Gợi ý mua tới mức an toàn", "NCC ưu tiên", "Mức tồn"];
                for (int c = 0; c < head.Length; c++)
                {
                    ws.Cell(3, c + 1).Value = head[c];
                    ws.Cell(3, c + 1).Style.Font.Bold = true;
                    ws.Cell(3, c + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#EFF5E5");
                }
                int r = 4;
                foreach (var x in rows.OrderBy(x => x.IngredientName).ThenBy(x => x.WarehouseName))
                {
                    decimal min = x.MinimumStock ?? 0m;
                    decimal target = new[] { x.SafetyStock, x.ReorderPoint, x.MinimumStock }.Where(v => v is > 0m).Select(v => v!.Value).DefaultIfEmpty(min).Max();
                    object?[] v =
                    [
                        x.IngredientCode, x.IngredientName, x.WarehouseName, x.UnitName, x.UsableQuantity, x.MinimumStock, Math.Max(min - x.UsableQuantity, 0m),
                        x.SafetyStock, x.ReorderPoint, Math.Max(target - x.UsableQuantity, 0m), preferred.GetValueOrDefault(x.IngredientId),
                        x.Level == "critical" ? "Dưới tối thiểu" : "Cần đặt hàng",
                    ];
                    for (int c = 0; c < v.Length; c++)
                    {
                        ws.Cell(r, c + 1).Value = v[c] switch { null => Blank.Value, decimal d => d, _ => v[c]!.ToString() };
                    }
                    r++;
                }
                ws.Columns().AdjustToContents();
                using var ms = new MemoryStream();
                wb.SaveAs(ms);
                return Result<FileContentModel>.Success(new FileContentModel
                {
                    Content = ms.ToArray(), ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", FileName = $"Duoi_ton_toi_thieu_{_clock.Now:yyyy_MM_dd}.xlsx",
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportBelowMin: ", ex.ToString()));
                throw;
            }
        }
    }
}

using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using ClosedXML.Excel;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-1.4b (D-162 j) → KHO-2.4 (D-164 i): Dưới ngưỡng an toàn theo <b>một hàm</b> <see cref="MinStockRules"/> (mã gốc = Kho thô + sơ chế + kho bảo quản chưa nấu):
    /// màn / đầu Kho hôm nay (<c>GetBelowMin</c>), Excel (<c>ExportBelowMin</c>), chuông, Việc của tôi, bản tin kho sáng. Trong phạm vi kho của người xem (WarehouseScope).
    /// </summary>
    public partial class InventoryBalanceService
    {
        public async Task<IResult<MinStockBoardModel>> GetBelowMin()
        {
            try
            {
                var actor = _currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, actor.UserId);
                var list = await MinStockRules.LoadAsync(db, allowed, true, _rules, _clock.Today);
                var perms = await _permissionService.GetAsync(actor.UserId);
                return Result<MinStockBoardModel>.Success(new MinStockBoardModel
                {
                    BelowCount = list.Count(x => x.BelowMin), OrderedCount = list.Count(x => x.Ordered), ListItem = list,
                    CanCreatePurchaseRequest = _permissionService.IsAllowed(perms, "scm-purchase", PermissionAction.Add) || _permissionService.IsAllowed(perms, "scm-stockcount", PermissionAction.Add), // KHO-4.6: NV kho lập yêu cầu mua (Nháp)
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBelowMin: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<FileContentModel>> ExportBelowMin(InventorySummaryRequest request)
        {
            try
            {
                var board = (await GetBelowMin()).Data!;
                using var wb = new XLWorkbook();
                var ws = wb.AddWorksheet("Duoi ton toi thieu");
                ws.Cell(1, 1).Value = $"Nguyên liệu dưới ngưỡng an toàn – {_clock.Now:dd/MM/yyyy HH:mm} (tồn = Kho + kho bảo quản chưa nấu)";
                ws.Cell(1, 1).Style.Font.Bold = true;
                string[] head = ["Mã", "Nguyên liệu", "ĐVT", "Tồn Kho", "Tồn kho bảo quản", "Tổng tồn", "Ngưỡng an toàn", "Thiếu so ngưỡng", "Tối đa", "Gợi ý mua", "NCC ưu tiên", "Trạng thái", "Đơn mua chờ về"];
                for (int c = 0; c < head.Length; c++)
                {
                    ws.Cell(3, c + 1).Value = head[c];
                    ws.Cell(3, c + 1).Style.Font.Bold = true;
                    ws.Cell(3, c + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#EFF5E5");
                }
                int r = 4;
                foreach (var x in board.ListItem)
                {
                    object?[] v =
                    [
                        x.IngredientCode, x.IngredientName, x.UnitName, x.MainQuantity, x.KitchenQuantity, x.Quantity, x.MinimumStock, Math.Max(x.MinimumStock - x.Quantity, 0m),
                        x.MaximumStock, x.SuggestedQuantity, x.PreferredSupplierName, x.StatusText, x.OrderedDetail,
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
                    Content = ms.ToArray(), ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", FileName = $"Duoi_nguong_an_toan_{_clock.Now:yyyy_MM_dd}.xlsx",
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

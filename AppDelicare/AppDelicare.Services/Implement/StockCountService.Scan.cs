#nullable enable
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Interface;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    public partial class StockCountService
    {
        /// <summary>
        /// LOT-TAG-1 (D-152 g): quét tem khi kiểm kê – trả dòng kiểm của lô (giao diện nhảy tới ô "SL thực tế" của dòng đó, đánh dấu "đã thấy").
        /// Chỉ đọc; số đếm vẫn lưu qua RecordCounts. Lô không có trong phiếu → báo (hàng thừa ngoài sổ – ghi chú khi duyệt chênh lệch).
        /// </summary>
        public async Task<IResult<StockCountScanModel>> ScanLot(Guid id, string? code)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var count = await db.StockCount.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
                if (count == null)
                {
                    return Result<StockCountScanModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var lot = await LotCodeRules.FindAsync(db, code);
                if (lot == null)
                {
                    return Result<StockCountScanModel>.Fail($"Không tìm thấy lô \"{LotCodeRules.Parse(code) ?? code?.Trim()}\"");
                }
                string number = LotCodeRules.LotNumberOf(lot);
                var line = await db.StockCountLine.AsNoTracking()
                    .Where(l => l.StockCountId == id && !l.IsDeleted && (l.MaterialLotId == lot.Id || (l.MaterialLotId == null && l.LotId == lot.Id)))
                    .FirstOrDefaultAsync();
                var ing = await db.Ingredient.AsNoTracking().Where(i => i.Id == lot.IngredientId).Select(i => new { i.Code, i.Name }).FirstOrDefaultAsync();
                string? ingredient = ing?.Name;
                if (line == null && _rules.Prep.IsFull && (await InventoryLotRules.IntakeIngredientIdsAsync(db, [lot.IngredientId])).Count > 0)
                {
                    return Result<StockCountScanModel>.Fail(string.Format(ConstantHelper.Message.CountIntakeNotCounted, $"{ingredient} – lô {number}"));
                }
                if (line == null)
                {
                    return Result<StockCountScanModel>.Fail($"Lô {number} ({ingredient}) không có trong phiếu kiểm này (sổ không còn tồn tại kho / vị trí kiểm) – hàng thừa: ghi chú lại để xử lý chênh lệch");
                }
                return Result<StockCountScanModel>.Success(new StockCountScanModel
                {
                    LineId = line.Id, MaterialLotId = lot.Id, LotNumber = number, IngredientCode = ing?.Code, IngredientName = ingredient,
                    SystemQuantity = line.SystemQuantity,
                    UnitName = await db.UnitMeasure.AsNoTracking().Where(u => u.Id == line.UnitId).Select(u => u.Name).FirstOrDefaultAsync(),
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ScanLot: ", ex.ToString()));
                throw;
            }
        }
    }
}

using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>KHO-3.2 (D-182 b, e): QA hoàn tác kết luận vừa ghi – phiếu nhận về "Chờ QC" (đã tự ghi sổ → gỡ ghi sổ + gỡ giao sơ chế Nháp).</summary>
    public partial class QcInspectionService
    {
        public async Task<IResult<int>> UndoConclude(Guid id)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                var inspection = await db.QcInspection.FirstOrDefaultAsync(q => q.Id == id && !q.IsDeleted);
                var receipt = inspection == null ? null : await db.GoodsReceipt.FirstOrDefaultAsync(r => r.Id == inspection.GoodsReceiptId && !r.IsDeleted);
                string? error = inspection == null || receipt == null || inspection.Result == null
                        || !(receipt.Status == GoodsReceiptStatus.Posted || GoodsReceiptStatus.Concluded.Contains(receipt.Status))
                    ? ConstantHelper.Message.RecordNotFoundMessage
                    : UndoRules.Check(inspection.ModifiedDate, inspection.ModifiedBy, _currentActor.RequireActor().UserId, _rules.Ui);
                if (string.IsNullOrEmpty(error) && receipt!.Status == GoodsReceiptStatus.Posted)
                {
                    error = await _goodsReceiptService.UnpostAsync(receipt);
                }
                if (!string.IsNullOrEmpty(error))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<int>.Fail(error);
                }
                foreach (var l in await db.GoodsReceiptLine.Where(l => l.GoodsReceiptId == receipt!.Id && !l.IsDeleted).ToListAsync())
                {
                    l.QualityStatus = null;
                    l.AcceptedQuantity = 0m;
                    l.LotId = null;
                }
                foreach (var q in await db.QcInspectionLine.Where(q => q.QCInspectionId == inspection!.Id && !q.IsDeleted).ToListAsync())
                {
                    q.Result = null;
                }
                inspection!.Result = null;
                receipt!.Status = GoodsReceiptStatus.QcPending;
                receipt.Note = PurchasingRules.AppendNote(receipt.Note, "Hoàn tác kết luận QA");
                await db.SaveChangesAsync();
                _unitOfWork.CommitTransaction();
                return Result<int>.Success(1, string.Format(ConstantHelper.Message.UndoDone, "kết luận QA phiếu " + (receipt.ReceiptNumber ?? receipt.ReceiptNo)));
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<int>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoConclude: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }
    }
}

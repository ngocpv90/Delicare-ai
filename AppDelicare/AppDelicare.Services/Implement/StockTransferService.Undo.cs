using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>KHO-3.2 (D-182 b, e): hoàn tác nhận phiếu chuyển vừa ghi – đảo bút toán nhận (+ hao hụt vận chuyển), phiếu về Đang chuyển.</summary>
    public partial class StockTransferService
    {
        public async Task<IResult<bool>> UndoReceive(Guid id)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                var t = await db.StockTransfer.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
                string? error = t == null || t.Status != StockTransferStatus.Received ? ConstantHelper.Message.RecordNotFoundMessage
                    : UndoRules.Check(t.ModifiedDate, t.ReceivedBy, _currentActor.RequireActor().UserId, _rules.Ui);
                var rows = t == null ? [] : (await UndoRules.OpenRowsAsync(db, InventoryReferenceType.StockTransfer, t.Id))
                    .Where(r => r.TransactionType is "TRANSFER_IN" or "WASTE").ToList();
                if (string.IsNullOrEmpty(error) && await UndoRules.HasLaterMovementAsync(db, rows))
                {
                    error = string.Format(ConstantHelper.Message.UndoHasNextStep, "đã xuất / chuyển tiếp");
                }
                if (!string.IsNullOrEmpty(error))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(error);
                }
                await UndoRules.ReverseAllAsync(_ledger, rows);
                foreach (var l in await db.StockTransferLine.Where(l => l.StockTransferId == t!.Id && !l.IsDeleted).ToListAsync())
                {
                    l.ReceivedQuantity = null;
                }
                t!.Status = StockTransferStatus.InTransit;
                t.ReceivedAt = null;
                t.ReceivedBy = null;
                await db.SaveChangesAsync();
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, string.Format(ConstantHelper.Message.UndoDone, "nhận phiếu chuyển " + t.TransferNumber));
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<bool>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoReceive: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }
    }
}

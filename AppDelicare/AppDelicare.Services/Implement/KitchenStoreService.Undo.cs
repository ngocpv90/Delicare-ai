using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>KHO-3.2 (D-182 b, e): hoàn tác lần nhận dư / trả dư vừa ghi ở kho bảo quản (theo số chứng từ trả về khi nhận).</summary>
    public partial class KitchenStoreService
    {
        public async Task<IResult<int>> UndoReceive(string number)
        {
            if (string.IsNullOrWhiteSpace(number))
            {
                return Result<int>.Fail(ConstantHelper.Message.ModelStateMessage);
            }
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                var db = unitOfWork.DbContext;
                Guid me = currentActor.RequireActor().UserId;
                string no = number.Trim();
                var candidate = await db.InventoryTransaction.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.TransactionNumber == no
                        && (t.ReferenceType == InventoryReferenceType.KitchenLeftover || t.ReferenceType == InventoryReferenceType.KitchenReturn)).ToListAsync();
                var rows = new List<AppDelicare.Model.Entity.InventoryTransaction>();
                foreach (var g in candidate.GroupBy(t => (t.ReferenceType!, t.ReferenceId!.Value)))
                {
                    var open = await UndoRules.OpenRowsAsync(db, g.Key.Item1, g.Key.Item2);
                    rows.AddRange(open.Where(o => o.TransactionNumber == no));
                }
                string? error = rows.Count == 0 ? ConstantHelper.Message.RecordNotFoundMessage
                    : UndoRules.Check(rows.Max(r => r.CreatedDate), rows.Select(r => r.CreatedBy).Distinct().Count() == 1 ? rows[0].CreatedBy : null, me, _rules.Ui);
                if (string.IsNullOrEmpty(error) && await UndoRules.HasLaterMovementAsync(db, rows))
                {
                    error = string.Format(ConstantHelper.Message.UndoHasNextStep, "đã cấp / chuyển / hủy");
                }
                if (!string.IsNullOrEmpty(error))
                {
                    unitOfWork.RollbackTransaction();
                    return Result<int>.Fail(error);
                }
                await UndoRules.ReverseAllAsync(ledger, rows);
                // Lô mới lập cho lần nhận này (thành phẩm dư / hàng mở bao) – chỉ có bút toán của lần nhận → xóa mềm.
                var lotIds = rows.Where(r => r.MaterialLotId != null).Select(r => r.MaterialLotId!.Value).Distinct().ToList();
                foreach (var lot in await db.MaterialLot.Where(m => lotIds.Contains(m.Id) && !m.IsDeleted && m.CreatedDate >= rows.Min(r => r.CreatedDate).AddSeconds(-5)).ToListAsync())
                {
                    lot.IsDeleted = true;
                }
                await db.SaveChangesAsync();
                unitOfWork.CommitTransaction();
                return Result<int>.Success(rows.Count, string.Format(ConstantHelper.Message.UndoDone, "nhận " + no));
            }
            catch (BusinessRuleException ex)
            {
                unitOfWork.RollbackTransaction();
                return Result<int>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoReceive: ", ex.ToString()));
                unitOfWork.RollbackTransaction();
                throw;
            }
        }
    }
}

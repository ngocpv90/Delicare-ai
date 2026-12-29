using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>KHO-3.2 (D-182 b, e): Hoàn tác giao sơ chế / cân sau / nhập kho sau sơ chế – trong <c>Ui:UndoSeconds</c> (+20 giây), chỉ người vừa làm, chưa có bước sau.</summary>
    public partial class PrepOrderService
    {
        /// <summary>Gỡ các dòng vừa giao sơ chế (Id dòng phiếu nhập): phiếu sơ chế Nháp chưa cân; dòng nhận trở lại "Chờ giao sơ chế" (đánh dấu để lại – không tự giao lại).</summary>
        public async Task<IResult<int>> UndoGive(UndoRequest request)
        {
            var ids = (request.ListId ?? []).Distinct().ToList();
            if (ids.Count == 0)
            {
                return Result<int>.Fail(ConstantHelper.Message.ModelStateMessage);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                Guid me = _currentActor.RequireActor().UserId;
                var rows = await (from pl in db.PrepOrderLine
                                  join po in db.PrepOrder on pl.PrepOrderId equals po.Id
                                  where !pl.IsDeleted && !po.IsDeleted && po.Status != PrepOrderStatus.Cancelled
                                      && ((pl.GoodsReceiptLineId != null && ids.Contains(pl.GoodsReceiptLineId.Value))
                                          // NAP-1.5: giao từ tồn đầu kỳ – hoàn tác theo lô, chỉ phiếu còn Nháp (lô có thể đã sơ chế một phần ở phiếu trước).
                                          || (pl.GoodsReceiptLineId == null && pl.LotId != null && ids.Contains(pl.LotId.Value) && po.Status == PrepOrderStatus.Draft))
                                  select new { Line = pl, Order = po }).ToListAsync();
                string? error = rows.Count == 0 ? ConstantHelper.Message.RecordNotFoundMessage : null;
                foreach (var r in rows)
                {
                    if (!string.IsNullOrEmpty(error)) break;
                    error = r.Order.Status != PrepOrderStatus.Draft || r.Order.OutputQuantity != null || r.Line.OutputQuantity != null
                        ? string.Format(ConstantHelper.Message.UndoHasNextStep, "đã cân sau sơ chế")
                        : UndoRules.Check(r.Line.CreatedDate, r.Line.CreatedBy, me, _rules.Ui);
                }
                if (!string.IsNullOrEmpty(error))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<int>.Fail(error);
                }
                DateTime now = _clock.Now;
                foreach (var g in rows.GroupBy(r => r.Order.Id))
                {
                    var order = g.First().Order;
                    foreach (var r in g) r.Line.IsDeleted = true;
                    var left = (await db.PrepOrderLine.Where(l => l.PrepOrderId == order.Id && !l.IsDeleted).ToListAsync()).Where(l => !g.Any(r => r.Line.Id == l.Id)).ToList();
                    order.InputQuantity = left.Sum(l => l.InputQuantity);
                    order.InputAmount = left.Sum(l => l.InputAmount ?? 0m);
                    if (left.Count == 0)
                    {
                        order.Status = PrepOrderStatus.Cancelled;
                        order.Note = Trim(PurchasingRules.AppendNote(order.Note, "Hủy: hoàn tác giao sơ chế") ?? string.Empty, 1000);
                    }
                }
                await PrepHoldLog.AddAsync(db, rows.Where(r => r.Line.GoodsReceiptLineId != null).Select(r => r.Line.GoodsReceiptLineId!.Value), me, now);
                await db.SaveChangesAsync();
                _unitOfWork.CommitTransaction();
                return Result<int>.Success(rows.Count, string.Format(ConstantHelper.Message.UndoDone, $"giao sơ chế {rows.Count} dòng"));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoGive: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Xóa số cân sau vừa ghi (người cân, trong thời gian hoàn tác) – phiếu về Đang sơ chế.</summary>
        public Task<IResult<PrepOrderModel>> UndoWeigh(Guid id)
            => RunAsync(id, "UndoWeigh", async (order, lines) =>
            {
                await Task.CompletedTask;
                if (order.OutputQuantity == null)
                {
                    return (ConstantHelper.Message.RecordNotFoundMessage, ConstantHelper.Message.RecordNotFoundMessage);
                }
                string err = UndoRules.Check(order.ModifiedDate, order.ModifiedBy, _currentActor.RequireActor().UserId, _rules.Ui);
                if (!string.IsNullOrEmpty(err))
                {
                    return (err, err);
                }
                ResetOutput(order, lines);
                return (string.Empty, string.Format(ConstantHelper.Message.UndoDone, "số cân sau phiếu " + order.PrepOrderNumber));
            });

        /// <summary>Hoàn tác nhập kho sau sơ chế: đảo bút toán (nhập lô sơ chế + xuất lô nhận), xóa lô sơ chế, phiếu về Chờ nhập kho (giữ số cân). Lô sơ chế đã xuất → chặn.</summary>
        public async Task<IResult<PrepOrderModel>> UndoPost(Guid id)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                var order = await db.PrepOrder.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
                string? error = order == null || order.Status != PrepOrderStatus.Posted ? ConstantHelper.Message.RecordNotFoundMessage
                    : UndoRules.Check(order.ModifiedDate, order.PostedBy, _currentActor.RequireActor().UserId, _rules.Ui);
                var rows = order == null ? [] : await UndoRules.OpenRowsAsync(db, PrepOrderStatus.Reference, order.Id);
                if (string.IsNullOrEmpty(error) && await UndoRules.HasLaterMovementAsync(db, rows))
                {
                    error = string.Format(ConstantHelper.Message.UndoHasNextStep, "lô sơ chế đã xuất / chuyển");
                }
                if (!string.IsNullOrEmpty(error))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PrepOrderModel>.Fail(error);
                }
                await UndoRules.ReverseAllAsync(_ledger, rows);
                if (order!.OutputLotId is { } lotId && await db.MaterialLot.FirstOrDefaultAsync(m => m.Id == lotId) is { } lot)
                {
                    lot.IsDeleted = true;
                }
                order.Status = PrepOrderStatus.Draft;
                order.OutputLotId = null;
                order.PostedAt = null;
                order.PostedBy = null;
                _unitOfWork.PrepOrderRepository.Update(order);
                await _unitOfWork.PrepOrderRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                var model = (await BuildAsync([order], order.PrepDate.Date)).Single();
                return Result<PrepOrderModel>.Success(model, string.Format(ConstantHelper.Message.UndoDone, "nhập kho phiếu " + order.PrepOrderNumber));
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<PrepOrderModel>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoPost: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }
    }
}

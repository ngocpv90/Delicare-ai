using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Serilog;

namespace AppDelicare.Services.Implement
{
    public partial class PurchaseOrderService
    {
        /// <summary>
        /// MH-1.6 (D-217 c): <b>Hẹn lại ngày</b> giao của đơn mua (NCC hẹn giao ngày khác) – chỉ đổi ngày giao dự kiến (ExpectedDeliveryDate + ExpectedDate),
        /// bắt buộc lý do (ghi vào ghi chú đơn), không đổi số lượng / trạng thái. Đơn đã duyệt / đã gửi / đang nhận dở; ngày mới không trước hôm nay.
        /// AuditChange ghi tự động (DbContext) – ai đổi, ngày cũ → mới.
        /// </summary>
        public async Task<IResult<PurchaseOrderDetailModel>> Reschedule(PurchaseOrderRescheduleRequest request)
        {
            string? reason = request.Reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length < 3)
            {
                return Result<PurchaseOrderDetailModel>.Fail(ConstantHelper.Message.PurchaseOrderRescheduleReason);
            }
            DateTime day = request.ExpectedDate.Date;
            if (day < _clock.Today)
            {
                return Result<PurchaseOrderDetailModel>.Fail(ConstantHelper.Message.PurchaseOrderReschedulePast);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var po = _unitOfWork.PurchaseOrderRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
                if (po == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PurchaseOrderDetailModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                if (!PurchaseOrderStatus.Receivable.Contains(po.Status ?? string.Empty))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PurchaseOrderDetailModel>.Fail(InvalidStatus(po, "hẹn lại ngày giao", [.. PurchaseOrderStatus.Receivable]));
                }
                DateTime? old = (po.ExpectedDeliveryDate ?? po.ExpectedDate)?.Date;
                if (old == day)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PurchaseOrderDetailModel>.Fail(ConstantHelper.Message.PurchaseOrderRescheduleSame);
                }
                po.ExpectedDeliveryDate = day;
                po.ExpectedDate = day;
                po.Note = PurchasingRules.AppendNote(po.Note, $"Hẹn lại ngày giao {old:dd/MM} → {day:dd/MM}: {reason}");
                _unitOfWork.PurchaseOrderRepository.Update(po);
                await _unitOfWork.PurchaseOrderRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<PurchaseOrderDetailModel>.Success(await DetailAsync(po.Id), string.Format(ConstantHelper.Message.PurchaseOrderRescheduled, po.PurchaseOrderNumber ?? po.PONo, day.ToString("dd/MM/yyyy")));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Reschedule: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }
    }
}

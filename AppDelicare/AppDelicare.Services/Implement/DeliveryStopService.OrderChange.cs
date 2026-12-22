using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    public partial class DeliveryStopService
    {
        /// <summary>
        /// GV-1.7 (D-213 e, p3): Quản lý giao vận xử lý nhãn "Đơn đổi a → b" của nhiều điểm một lần (D-85 – làm hàng loạt).
        /// KEEP = giữ số kế hoạch: đơn giao + điểm dừng về số trước khi đổi (phần chênh của đơn hiện ở "Chưa gán chuyến" như đơn mới), ghi ORDER_KEEP.
        /// ACK = cập nhật theo đơn: giữ số mới (đã tự cập nhật), ghi ORDER_ACK – nhãn tắt.
        /// Điểm đã giao / chuyến đã nhận suất: không đổi số (kể cả KEEP) – chỉ tắt nhãn. Không chặn luồng – chỉ ghi sự kiện (sổ chỉ ghi thêm).
        /// </summary>
        public async Task<IResult<int>> ResolveOrderChange(DeliveryOrderChangeRequest request)
        {
            string mode = (request.Mode ?? string.Empty).Trim().ToUpperInvariant();
            if (mode is not ("KEEP" or "ACK"))
            {
                return Result<int>.Fail(ConstantHelper.Message.OrderChangeMode);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var actor = _currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                DateTime now = _clock.Now;
                var ids = request.ListDeliveryOrderId.Distinct().ToList();
                var open = await DeliveryRules.OrderChangeLabelsAsync(db, ids);
                if (open.Count == 0)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<int>.Fail(ConstantHelper.Message.OrderChangeNone);
                }
                var openIds = open.Keys.ToList();
                var last = (await db.DeliveryEvent.AsNoTracking().Where(e => !e.IsDeleted && e.DeliveryOrderId != null && openIds.Contains(e.DeliveryOrderId.Value) && e.EventType == DeliveryCode.EventOrderChanged)
                    .ToListAsync()).GroupBy(e => e.DeliveryOrderId!.Value).ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.EventAt).ThenByDescending(e => e.CreatedDate).First());
                int done = 0;
                foreach (Guid id in openIds)
                {
                    var ev = last[id];
                    var d = _unitOfWork.DeliveryOrderRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
                    if (d?.DeliveryRouteId == null)
                    {
                        continue;
                    }
                    var stop = _unitOfWork.DeliveryStopRepository.GetAll().FirstOrDefault(s => s.DeliveryOrderId == id && s.DeliveryRouteId == d.DeliveryRouteId && !s.IsDeleted);
                    bool canKeep = mode == "KEEP" && ev.Quantity is { } old && d.Status == DeliveryOrderStatus.Planned
                        && stop != null && stop.StopStatus is DeliveryStopStatus.Planned or DeliveryStopStatus.Arrived
                        && !await DeliveryRules.IsPickedAsync(db, d.DeliveryRouteId.Value);
                    if (canKeep)
                    {
                        d.MealQuantity = ev.Quantity;
                        _unitOfWork.DeliveryOrderRepository.Update(d);
                        stop!.PlannedMealQty = ev.Quantity;
                        _unitOfWork.DeliveryStopRepository.Update(stop);
                    }
                    DeliveryRules.AddEvent(_unitOfWork, actor, now, d.DeliveryRouteId.Value, stop?.Id, d.Id, mode == "KEEP" ? DeliveryCode.EventOrderKeep : DeliveryCode.EventOrderAck,
                        (mode == "KEEP" ? (canKeep ? $"Giữ số kế hoạch {DeliveryRules.Num(ev.Quantity ?? 0m)} suất" : "Giữ nguyên số trên xe") : "Cập nhật theo đơn") + " – " + ev.Description,
                        null, null, null, canKeep ? ev.Quantity : null);
                    done++;
                }
                await _unitOfWork.DeliveryEventRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<int>.Success(done, ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ResolveOrderChange: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }
        }
    }
}

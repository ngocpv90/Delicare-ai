using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    public partial class OrderService
    {
        /// <summary>
        /// LOG4-E05-4: sau khi duyệt sửa đơn sau giờ chốt, đơn giao + điểm dừng trên chuyến đã lập phải theo số suất mới (trước đây giữ số cũ → giao thiếu / thừa).
        /// Phần lệch theo ca (<see cref="DeliveryRules.RemainingByShiftAsync"/>) dồn vào đơn giao còn "Kế hoạch" cùng ca: tăng → cộng vào đơn giao nhiều suất nhất;
        /// giảm → trừ dần (không dưới 0). Đơn giao đã xuất / đã giao không sửa – trả câu nhắc để ghi nhật ký đơn. Chưa có đơn giao → phần còn lại hiện ở màn Lập đơn giao như cũ.
        /// PROPOSED – BA/PO CONFIRM.
        /// GV-1.7 (D-213 e, p3 – anh chốt "không chặn luồng"): vẫn cập nhật theo đơn như trên (mặc định), thêm sự kiện ORDER_CHANGED trên chuyến (Quantity = số cũ) để bếp /
        /// tài xế / điều phối thấy nhãn "Đơn đổi a → b"; Quản lý giao vận bấm "Giữ số kế hoạch" (về số cũ) hoặc "Cập nhật theo đơn" (tắt nhãn).
        /// Chuyến đã nhận suất (PICKED) → không tự sửa, chỉ gắn nhãn "xe đã nhận suất, cần xử lý riêng".
        /// </summary>
        private async Task<string?> SyncDeliveryAfterChangeAsync(Order order)
        {
            var db = _unitOfWork.DbContext;
            var deliveryOrders = _unitOfWork.DeliveryOrderRepository.GetAll()
                .Where(d => d.OrderId == order.Id && !d.IsDeleted && DeliveryOrderStatus.Active.Contains(d.Status!)).ToList();
            if (deliveryOrders.Count == 0)
            {
                return null;
            }
            var meals = await DeliveryRules.DeliveryOrderMealsAsync(db, deliveryOrders);
            var before = new Dictionary<Guid, decimal>(meals);
            var remaining = await DeliveryRules.RemainingByShiftAsync(db, [order], _rules);
            // GV-1.7: đơn giao trên chuyến tài xế đã nhận suất → không tự sửa.
            var picked = new HashSet<Guid>();
            foreach (Guid rid in deliveryOrders.Where(d => d.DeliveryRouteId != null).Select(d => d.DeliveryRouteId!.Value).Distinct())
            {
                if (await DeliveryRules.IsPickedAsync(db, rid))
                {
                    picked.Add(rid);
                }
            }
            var pending = new List<(DeliveryOrder Order, decimal Delta)>();
            var changed = new HashSet<Guid>();
            decimal notCovered = 0m;
            foreach (var (_, shiftId, quantity) in remaining.Where(r => r.Quantity != 0m))
            {
                var inShift = deliveryOrders.Where(d => d.Status == DeliveryOrderStatus.Planned && (shiftId == null || d.ShiftId == shiftId))
                    .OrderByDescending(d => meals[d.Id]).ToList();
                var planned = inShift.Where(d => d.DeliveryRouteId == null || !picked.Contains(d.DeliveryRouteId.Value)).ToList();
                var onPicked = inShift.Where(d => d.DeliveryRouteId != null && picked.Contains(d.DeliveryRouteId.Value)).ToList();
                decimal delta = quantity;
                if (delta > 0m)
                {
                    if (planned.Count == 0)
                    {
                        if (onPicked.Count != 0)
                        {
                            pending.Add((onPicked[0], delta));
                        }
                        continue; // chưa có đơn giao "Kế hoạch" của ca → phần tăng hiện ở màn Lập đơn giao
                    }
                    meals[planned[0].Id] += delta;
                    changed.Add(planned[0].Id);
                    continue;
                }
                foreach (var d in planned)
                {
                    decimal cut = Math.Min(meals[d.Id], -delta);
                    if (cut <= 0m)
                    {
                        continue;
                    }
                    meals[d.Id] -= cut;
                    delta += cut;
                    changed.Add(d.Id);
                    if (delta == 0m)
                    {
                        break;
                    }
                }
                if (delta < 0m && onPicked.Count != 0)
                {
                    pending.Add((onPicked[0], delta));
                    delta = 0m;
                }
                notCovered += -delta;
            }
            var actorId = (_services.GetService(typeof(AppDelicare.Data.Share.ICurrentActor)) as AppDelicare.Data.Share.ICurrentActor)?.Actor?.UserId;
            void ChangeEvent(DeliveryOrder d, decimal old, string text) => _unitOfWork.DeliveryEventRepository.Add(new DeliveryEvent
            {
                Id = Guid.NewGuid(), DeliveryRouteId = d.DeliveryRouteId!.Value, DeliveryStopId = _unitOfWork.DeliveryStopRepository.GetAll()
                    .Where(s => s.DeliveryOrderId == d.Id && !s.IsDeleted).Select(s => (Guid?)s.Id).FirstOrDefault(),
                DeliveryOrderId = d.Id, EventType = DeliveryCode.EventOrderChanged, EventAt = _clock.Now, Description = text, Quantity = old,
                RecordedBy = actorId, SourceChannel = DeliveryCode.SourceManual,
            });
            foreach (var d in deliveryOrders.Where(d => changed.Contains(d.Id) && d.DeliveryRouteId != null))
            {
                ChangeEvent(d, before[d.Id], $"Đơn đổi {before[d.Id]:0.##} → {meals[d.Id]:0.##}");
            }
            foreach (var (d, delta) in pending)
            {
                ChangeEvent(d, meals[d.Id], $"Đơn đổi {meals[d.Id]:0.##} → {meals[d.Id] + delta:0.##} – xe đã nhận suất, cần xử lý riêng");
            }
            if (pending.Count != 0 && changed.Count == 0)
            {
                await _unitOfWork.DeliveryEventRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            }
            if (changed.Count > 0)
            {
                var stops = _unitOfWork.DeliveryStopRepository.GetAll()
                    .Where(s => s.DeliveryOrderId != null && changed.Contains(s.DeliveryOrderId.Value) && !s.IsDeleted && s.StopStatus != DeliveryStopStatus.Failed).ToList();
                foreach (var d in deliveryOrders.Where(d => changed.Contains(d.Id)))
                {
                    d.MealQuantity = meals[d.Id];
                    _unitOfWork.DeliveryOrderRepository.Update(d);
                    foreach (var stop in stops.Where(s => s.DeliveryOrderId == d.Id))
                    {
                        stop.PlannedMealQty = meals[d.Id];
                        _unitOfWork.DeliveryStopRepository.Update(stop);
                    }
                }
                await _unitOfWork.DeliveryOrderRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            }
            var numbers = deliveryOrders.Where(d => changed.Contains(d.Id)).Select(d => $"{d.DeliveryNumber ?? d.DeliveryNo} → {meals[d.Id]:0.##} suất").ToList();
            string? text = numbers.Count == 0 ? null : "đơn giao cập nhật theo số mới: " + string.Join(", ", numbers);
            if (pending.Count != 0)
            {
                text = (text == null ? string.Empty : text + "; ") + $"{pending.Count} điểm trên xe đã nhận suất – báo Giao hàng xử lý riêng";
            }
            if (notCovered > 0m)
            {
                text = (text == null ? string.Empty : text + "; ") + $"đơn giao đã xuất – báo Giao hàng giảm {notCovered:0.##} suất";
            }
            return text;
        }
    }
}

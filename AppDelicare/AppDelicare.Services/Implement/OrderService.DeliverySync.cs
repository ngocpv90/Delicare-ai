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
            var remaining = await DeliveryRules.RemainingByShiftAsync(db, [order], _rules);
            var changed = new HashSet<Guid>();
            decimal notCovered = 0m;
            foreach (var (_, shiftId, quantity) in remaining.Where(r => r.Quantity != 0m))
            {
                var planned = deliveryOrders.Where(d => d.Status == DeliveryOrderStatus.Planned && (shiftId == null || d.ShiftId == shiftId))
                    .OrderByDescending(d => meals[d.Id]).ToList();
                decimal delta = quantity;
                if (delta > 0m)
                {
                    if (planned.Count == 0)
                    {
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
                notCovered += -delta;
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
            if (notCovered > 0m)
            {
                text = (text == null ? string.Empty : text + "; ") + $"đơn giao đã xuất – báo Giao hàng giảm {notCovered:0.##} suất";
            }
            return text;
        }
    }
}

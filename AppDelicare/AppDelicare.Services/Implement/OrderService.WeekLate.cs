using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace AppDelicare.Services.Implement
{
    public partial class OrderService
    {
        /// <summary>
        /// DKT-LATE-4 (anh 18/12: khách đặt muộn không được chặn luồng – duyệt hay không do lãnh đạo): KD xác nhận thay khách sau 20:00 hôm trước ngày ăn
        /// (còn tới 23:59) → điểm chưa có đơn ngày đó được tạo đơn theo số gợi ý + yêu cầu duyệt ORDER_CHANGE_AFTER_CUTOFF (luồng thêm đơn sau giờ chốt có sẵn).
        /// Ngày đã qua 00:00 không đụng. Trả số đơn đã gửi duyệt. PROPOSED – BA/PO CONFIRM.
        /// </summary>
        private async Task<int> RequestAfterCutoffDaysAsync(Guid customerId, Guid locationId, string? locationName, DateTime monday, List<string> warnings, List<string> errors)
        {
            int requested = 0;
            for (int i = 0; i < 7; i++)
            {
                DateTime day = monday.AddDays(i);
                if (ChangeWindowOf(day) != OrderChangeWindow.AfterCutoff)
                {
                    continue;
                }
                DateTime next = day.AddDays(1);
                bool hasOrder = await _unitOfWork.DbContext.Order.AsNoTracking()
                    .AnyAsync(o => !o.IsDeleted && o.DeliveryLocationId == locationId && o.MealDate >= day && o.MealDate < next && o.Status != OrderStatus.Cancelled);
                if (hasOrder)
                {
                    continue;
                }
                var filled = await FillWeekFromForecastCoreAsync(new OrderWeekRequest { CustomerId = customerId, DeliveryLocationId = locationId, WeekStart = monday }, day);
                if (filled.Data == null)
                {
                    continue;
                }
                var lines = filled.Data.ListRow.Where(r => r.ListCell[i].Quantity > 0)
                    .Select(r => new OrderCreateLineRequest { ContractMealId = r.ContractMealId, ShiftId = r.ShiftId, MenuOptionNo = r.MenuOptionNo, Quantity = r.ListCell[i].Quantity }).ToList();
                if (lines.Count == 0)
                {
                    continue;
                }
                var created = await Create(new OrderCreateRequest
                {
                    CustomerId = customerId, DeliveryLocationId = locationId, MealDate = day, ListLine = lines, AfterCutoffReason = ConstantHelper.Message.OrderWeekAfterCutoffReason,
                });
                if (created.ResponseCode == (int)HttpStatusCode.OK && created.Data?.ApprovalRequested == true)
                {
                    requested++;
                    warnings.Add($"{locationName} ({Day(day)}): {created.ResponseMessage}");
                }
                else
                {
                    errors.Add($"{locationName} ({Day(day)}): {created.ResponseMessage}");
                }
            }
            return requested;
        }
    }
}

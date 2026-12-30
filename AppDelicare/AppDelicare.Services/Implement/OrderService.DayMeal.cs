using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// DHN-1 (D-233 d, e): gõ số một bữa ngay trong bảng Đơn hàng theo ngày. Lệnh mỏng: kiểm mốc giờ, số cũ, yêu cầu chờ duyệt rồi gọi hàm lõi <see cref="SaveWeek"/> với ListMealTotal
    /// (cùng cách chia lựa chọn D-227 c). Không qua <see cref="SaveWeekManual"/> – kế hoạch tuần đang chờ duyệt không chặn sửa số ngày mai (D-228 i).
    /// </summary>
    public partial class OrderService
    {
        private sealed record DayMealUndo(Guid? UserId, Guid CustomerId, Guid LocationId, DateTime Day, Guid ContractMealId, Guid OrderId, bool Created,
            Dictionary<int, decimal> Before, Dictionary<int, decimal> After, decimal OrderTotal);

        /// <summary>Tuần chưa qua mốc chốt tuần (D-233 e) → số chỉ sửa ở Kế hoạch tuần. Không cấu hình mốc → sửa ở màn Ngày.</summary>
        private bool DayWeekOpen(DateTime day) => WeekLockOf(day) is { } at && _clock.Now < at;

        private static string DayMealUndoKey(Guid id) => "order-day-undo:" + id.ToString("N");

        private Guid? ActorId => (_services.GetService(typeof(ICurrentActor)) as ICurrentActor)?.Actor?.UserId;

        private Task<Order?> DayWeekOrderAsync(Guid customerId, Guid locationId, DateTime day)
            => _unitOfWork.DbContext.Order.AsNoTracking()
                .Where(o => !o.IsDeleted && o.CustomerId == customerId && o.DeliveryLocationId == locationId && o.MealDate == day && o.ExtraReasonCode == null && o.Status != OrderStatus.Cancelled)
                .OrderBy(o => o.CreatedDate).FirstOrDefaultAsync();

        private static IResult<OrderDayMealSaveModel> DayMealStop(string code, string message, decimal quantity = 0m)
            => Result<OrderDayMealSaveModel>.Fail(message, new OrderDayMealSaveModel { Code = code, Quantity = quantity });

        /// <summary>Mốc giờ của ngày: null = sửa được tại chỗ.</summary>
        private IResult<OrderDayMealSaveModel>? DayMealClosed(DateTime day)
            => DayWeekOpen(day) ? DayMealStop("WEEK_OPEN", string.Format(ConstantHelper.Message.OrderDayWeekOpen, MondayOf(day).ToString("dd/MM"), WeekLockOf(day)!.Value.ToString("HH:mm dd/MM")))
                : IsClosed(day) ? DayMealStop("CLOSED", ClosedMessage(day))
                : IsAfterCutoff(day) ? DayMealStop("AFTER_CUTOFF", string.Format(ConstantHelper.Message.OrderDayAfterCutoff, CutoffOf(day).ToString("HH:mm dd/MM")))
                : null;

        public async Task<IResult<OrderDayMealSaveModel>> SaveDayMeal(OrderDayMealSaveRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime day = request.MealDate.Date;
                if (DayMealClosed(day) is { } closed)
                {
                    return closed;
                }
                if (request.Quantity < 0 || request.Quantity != Math.Truncate(request.Quantity))
                {
                    return DayMealStop("INVALID", ConstantHelper.Message.OrderDayQuantityInvalid);
                }
                var customerId = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => l.Id == request.DeliveryLocationId && !l.IsDeleted).Select(l => (Guid?)l.CustomerId).FirstOrDefaultAsync();
                if (customerId is not { } customer)
                {
                    return DayMealStop("INVALID", string.Format(ConstantHelper.Message.NotExist, "Điểm giao").Trim());
                }
                var order = await DayWeekOrderAsync(customer, request.DeliveryLocationId, day);
                var lines = order == null ? [] : await db.OrderLine.AsNoTracking().Where(l => l.OrderId == order.Id && !l.IsDeleted && l.Quantity > 0).Select(l => new { l.ContractMealId, l.MenuOptionNo, l.Quantity }).ToListAsync();
                decimal old = lines.Where(l => l.ContractMealId == request.ContractMealId).Sum(l => l.Quantity);
                if (order != null && order.Status is not (OrderStatus.Draft or OrderStatus.Submitted or OrderStatus.Confirmed))
                {
                    return DayMealStop("CLOSED", InvalidStatus(order, "sửa số suất", OrderStatus.Draft, OrderStatus.Submitted, OrderStatus.Confirmed), old);
                }
                if (order != null && await PendingDeviationAsync(order.Id) is { } pending)
                {
                    return DayMealStop("PENDING", string.Format(ConstantHelper.Message.OrderApprovalPending, pending.RequestNo), old);
                }
                if (old != request.OldQuantity)
                {
                    return DayMealStop("CONFLICT", string.Format(ConstantHelper.Message.OrderDayConflict, ProductionRules.NumVi(old)), old);
                }
                if (request.Quantity == old)
                {
                    return Result<OrderDayMealSaveModel>.Success(new OrderDayMealSaveModel { OrderId = order?.Id, Quantity = old }, ConstantHelper.Message.OrderDayUnchanged);
                }
                if (request.Quantity == 0 && lines.All(l => l.ContractMealId == request.ContractMealId))
                {
                    return DayMealStop("INVALID", ConstantHelper.Message.OrderDayZero, old);
                }
                var saved = await SaveWeek(new OrderWeekSaveRequest
                {
                    CustomerId = customer, DeliveryLocationId = request.DeliveryLocationId, WeekStart = MondayOf(day),
                    ListMealTotal = [new OrderWeekMealTotalRequest { MealDate = day, ContractMealId = request.ContractMealId, Quantity = request.Quantity, ListSeen = request.ListSeen }],
                });
                if (saved.ResponseCode != (int)HttpStatusCode.OK || saved.Data?.Week == null)
                {
                    // Lỗi do người khác vừa ghi (lõi kiểm từng lựa chọn) → trả số mới nhất để màn tải lại.
                    var now = await DayWeekOrderAsync(customer, request.DeliveryLocationId, day);
                    decimal cur = now == null ? 0m : await db.OrderLine.AsNoTracking().Where(l => l.OrderId == now.Id && !l.IsDeleted && l.ContractMealId == request.ContractMealId).SumAsync(l => l.Quantity);
                    return cur != old ? DayMealStop("CONFLICT", string.Format(ConstantHelper.Message.OrderDayConflict, ProductionRules.NumVi(cur)), cur)
                        : DayMealStop("ERROR", saved.ResponseMessage ?? ConstantHelper.Message.InternalServer, old);
                }
                var week = saved.Data.Week;
                int index = (int)(day - week.WeekStart).TotalDays;
                var item = saved.Data.ListDay.FirstOrDefault(d => d.MealDate.Date == day);
                var after = OptionQuantities(week, index, request.ContractMealId);
                var model = new OrderDayMealSaveModel
                {
                    OrderId = week.ListDay[index].OrderId, Quantity = after.Values.Sum(), Created = order == null, ListWarning = saved.Data.ListWarning,
                    ApprovalRequested = item?.Action == WeekApproval || saved.Data.PendingCount > 0,
                };
                if (model.ApprovalRequested && item?.Message is { Length: > 0 } note)
                {
                    model.ListWarning.Insert(0, note);
                }
                model.SuggestedOther = order == null ? week.ListDay[index].TotalQuantity - model.Quantity : 0m;
                if (!model.ApprovalRequested && model.OrderId is { } orderId)
                {
                    var before = lines.Where(l => l.ContractMealId == request.ContractMealId).GroupBy(l => MenuOptionRules.OptionOf(OptionNoOf(week, request.ContractMealId, l.MenuOptionNo))).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
                    model.UndoId = Guid.NewGuid();
                    _services.GetRequiredService<IMemoryCache>().Set(DayMealUndoKey(model.UndoId.Value),
                        new DayMealUndo(ActorId, customer, request.DeliveryLocationId, day, request.ContractMealId, orderId, order == null, before, after, week.ListDay[index].TotalQuantity), TimeSpan.FromMinutes(10));
                }
                return Result<OrderDayMealSaveModel>.Success(model, model.ApprovalRequested ? ConstantHelper.Message.OrderDayApproval : ConstantHelper.Message.OrderDaySaved);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveDayMeal: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// Hoàn tác lần lưu tại ô: trả đúng số từng lựa chọn trước khi sửa (máy chủ giữ, không nhận số từ màn). Đơn do chính lần lưu đó tạo và chưa ai sửa thêm → hủy đơn (điểm về "chưa có đơn").
        /// Qua 20:00 hôm trước hoặc người khác đã sửa tiếp → từ chối, nói rõ.
        /// </summary>
        public async Task<IResult<OrderDayMealSaveModel>> UndoDayMeal(OrderDayMealUndoRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var cache = _services.GetRequiredService<IMemoryCache>();
                if (!cache.TryGetValue(DayMealUndoKey(request.UndoId), out DayMealUndo? undo) || undo == null || undo.UserId != ActorId)
                {
                    return DayMealStop("EXPIRED", ConstantHelper.Message.OrderDayUndoExpired);
                }
                if (DayMealClosed(undo.Day) is { } closed)
                {
                    return DayMealStop(closed.Data!.Code!, string.Format(ConstantHelper.Message.OrderDayUndoCutoff, CutoffOf(undo.Day).ToString("HH:mm dd/MM")));
                }
                decimal after = undo.After.Values.Sum(), before = undo.Before.Values.Sum();
                var order = await DayWeekOrderAsync(undo.CustomerId, undo.LocationId, undo.Day);
                var lines = order == null ? [] : await db.OrderLine.AsNoTracking().Where(l => l.OrderId == order.Id && !l.IsDeleted && l.Quantity > 0).Select(l => new { l.ContractMealId, l.Quantity }).ToListAsync();
                decimal current = lines.Where(l => l.ContractMealId == undo.ContractMealId).Sum(l => l.Quantity);
                if (order?.Id != undo.OrderId || current != after)
                {
                    return DayMealStop("CONFLICT", string.Format(ConstantHelper.Message.OrderDayUndoConflict, ProductionRules.NumVi(current)), current);
                }
                if (undo.Created && lines.Sum(l => l.Quantity) == undo.OrderTotal)
                {
                    var cancelled = await Cancel(new OrderCancelRequest { Id = undo.OrderId, Reason = ConstantHelper.Message.OrderDayUndoReason });
                    if (cancelled.ResponseCode != (int)HttpStatusCode.OK)
                    {
                        return DayMealStop("ERROR", cancelled.ResponseMessage ?? ConstantHelper.Message.InternalServer, current);
                    }
                }
                else
                {
                    using var bypass = AllowMenuWithoutApproval(); // trả đúng số trước khi sửa – không phải xin duyệt lại
                    var saved = await SaveWeek(new OrderWeekSaveRequest
                    {
                        CustomerId = undo.CustomerId, DeliveryLocationId = undo.LocationId, WeekStart = MondayOf(undo.Day),
                        ListSplit = [new OrderWeekMealSplitRequest
                        {
                            MealDate = undo.Day, ContractMealId = undo.ContractMealId, Total = before, Undo = true,
                            ListOption = [.. undo.Before.Select(x => new OrderWeekSplitOptionRequest { OptionNo = x.Key, Quantity = x.Value })],
                            ListSeen = [.. undo.After.Select(x => new OrderWeekSplitOptionRequest { OptionNo = x.Key, Quantity = x.Value })],
                        }],
                    });
                    if (saved.ResponseCode != (int)HttpStatusCode.OK)
                    {
                        return DayMealStop("ERROR", saved.ResponseMessage ?? ConstantHelper.Message.InternalServer, current);
                    }
                }
                cache.Remove(DayMealUndoKey(request.UndoId));
                return Result<OrderDayMealSaveModel>.Success(new OrderDayMealSaveModel { OrderId = undo.Created ? null : undo.OrderId, Quantity = before }, ConstantHelper.Message.OrderDayUndone);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoDayMeal: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>DHN-1 (D-233 b): 7 ngày của thanh ngày – tổng suất mọi đơn chưa hủy, ngày không phục vụ bữa nào (thực đơn tuần).</summary>
        private async Task FillWeekDaysAsync(OrderDayModel model, Menu? menu, Guid? branchId)
        {
            var db = _unitOfWork.DbContext;
            DateTime monday = model.WeekStart, end = monday.AddDays(7);
            var totals = (await db.Order.AsNoTracking()
                    .Where(o => !o.IsDeleted && o.MealDate >= monday && o.MealDate < end && o.Status != OrderStatus.Cancelled && (branchId == null || db.Customer.Any(c => c.Id == o.CustomerId && c.BranchId == branchId)))
                    .GroupBy(o => o.MealDate).Select(g => new { g.Key, Qty = g.Sum(o => o.TotalQuantity ?? 0m) }).ToListAsync())
                .GroupBy(x => x.Key.Date).ToDictionary(g => g.Key, g => g.Sum(x => x.Qty));
            var noServe = MenuService.NoServeOf(menu);
            model.ListWeekDay = [.. Enumerable.Range(0, 7).Select(i => new OrderDayWeekDayModel
            {
                Date = monday.AddDays(i), Quantity = totals.GetValueOrDefault(monday.AddDays(i)), NoServe = MenuSetRules.Meals.All(m => noServe.Contains($"{i + 1}|{m}")),
            })];
        }
    }
}

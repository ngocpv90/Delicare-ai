using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHT-FIX-3 (YCD dòng 16, D-229 k): chép số tuần gần nhất cho nhiều điểm giao một lần. Cùng quy tắc với nút ở từng điểm (LatestWeekRules qua CopyPreviousWeek):
    /// mỗi bữa, mỗi thứ lấy tuần gần nhất có số; không chép yêu cầu đặc biệt (D-230 l). Chỉ ghi ngày chưa có đơn – ngày đã có số giữ nguyên.
    /// </summary>
    public partial class OrderService
    {
        public async Task<IResult<OrderWeekCopyResultModel>> CopyLatestWeek(OrderWeekCopyRequest request)
        {
            try
            {
                DateTime monday = MondayOf(request.WeekStart);
                if (IsPastOrderWeek(monday))
                {
                    return Result<OrderWeekCopyResultModel>.Fail(ConstantHelper.Message.OrderWeekPast);
                }
                if (await WeekPlanRules.SalesEditBlockAsync(_unitOfWork.DbContext, _rules, monday) is { } planLock)
                {
                    return Result<OrderWeekCopyResultModel>.Fail(planLock);
                }
                var ids = (request.ListDeliveryLocationId ?? []).ToHashSet();
                var (points, _) = await WeekPointsAsync(monday, request.BranchId);
                var result = new OrderWeekCopyResultModel();
                foreach (var p in points.Where(p => ids.Contains(p.LocationId)))
                {
                    var copied = await CopyPreviousWeek(new OrderWeekRequest { CustomerId = p.CustomerId, DeliveryLocationId = p.LocationId, WeekStart = monday });
                    if (copied.Data == null)
                    {
                        result.ListError.Add($"{p.LocationName}: {copied.ResponseMessage}");
                        continue;
                    }
                    var week = copied.Data;
                    var empty = week.ListDay.Where(d => d.OrderId == null && !d.Locked).Select(d => d.MealDate.Date).ToHashSet();
                    var cells = week.ListRow.SelectMany(r => r.ListCell.Where(c => empty.Contains(c.MealDate.Date) && !c.Locked && c.Quantity > 0)
                        .Select(c => new OrderWeekCellRequest { MealDate = c.MealDate.Date, ContractMealId = r.ContractMealId, ShiftId = r.ShiftId, MenuOptionNo = r.MenuOptionNo, Quantity = c.Quantity })).ToList();
                    if (cells.Count == 0)
                    {
                        result.Skipped++;
                        continue;
                    }
                    var saved = await SaveWeek(new OrderWeekSaveRequest { CustomerId = p.CustomerId, DeliveryLocationId = p.LocationId, WeekStart = monday, ListCell = cells });
                    if (saved.ResponseCode != (int)HttpStatusCode.OK || saved.Data == null)
                    {
                        result.ListError.Add($"{p.LocationName}: {saved.ResponseMessage}");
                        continue;
                    }
                    var ok = saved.Data.ListDay.Where(d => d.Action == WeekCreated).Select(d => d.MealDate.Date).ToHashSet();
                    result.ListError.AddRange(saved.Data.ListDay.Where(d => d.Action != WeekCreated && !string.IsNullOrWhiteSpace(d.Message)).Select(d => $"{p.LocationName} {Day(d.MealDate)}: {d.Message}"));
                    if (ok.Count > 0)
                    {
                        result.Points++;
                        result.Days += ok.Count;
                        result.Portions += cells.Where(c => ok.Contains(c.MealDate)).Sum(c => c.Quantity);
                    }
                }
                return Result<OrderWeekCopyResultModel>.Success(result, string.Format(ConstantHelper.Message.OrderWeekCopiedPoints, result.Points, result.Days, ProductionRules.NumVi(result.Portions)));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopyLatestWeek: ", ex.ToString()));
                throw;
            }
        }
    }
}

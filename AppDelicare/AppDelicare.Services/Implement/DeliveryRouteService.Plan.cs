using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement.Messaging;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    public partial class DeliveryRouteService
    {
        /// <summary>
        /// GV-2.4 (D-213 d, p3): sinh chuyến của 1 ngày từ kế hoạch giao vận tuần ĐÃ CÔNG BỐ (kể cả đang sửa / chờ duyệt lại sau công bố). Mỗi chuyến kế hoạch chưa có
        /// chuyến thật → lập 1 chuyến (BuildRouteAsync như lập tay: số CX-, đơn giao, cảnh báo) với phần suất đã chốt của các điểm giao trong chuyến, đúng ca, thứ tự gợi ý,
        /// giờ xuất bến kế hoạch. Điểm có suất mà kế hoạch không xếp → để ở "Chưa gán chuyến" + 1 tin báo điều phối.
        /// Ngày không có kế hoạch công bố (hoặc kế hoạch không có chuyến ngày đó) → trả null để người gọi tự lập theo khu vực như cũ (không chặn luồng).
        /// </summary>
        public async Task<string?> GenerateFromPlanAsync(DateTime date)
        {
            var db = _unitOfWork.DbContext;
            DateTime day = date.Date, week = DeliveryPlanStatus.WeekOf(day);
            var plan = await db.DeliveryPlan.AsNoTracking().FirstOrDefaultAsync(p => !p.IsDeleted && p.WeekStart == week && (p.Status == DeliveryPlanStatus.Published || p.PublishedAt != null));
            if (plan == null)
            {
                return null;
            }
            var trips = await db.DeliveryPlanTrip.AsNoTracking().Where(t => !t.IsDeleted && t.DeliveryPlanId == plan.Id && t.DeliveryDate == day).ToListAsync();
            if (trips.Count == 0)
            {
                return null;
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                var tripIds = trips.Select(t => t.Id).ToList();
                var stops = await db.DeliveryPlanStop.AsNoTracking().Where(s => !s.IsDeleted && tripIds.Contains(s.DeliveryPlanTripId)).ToListAsync();
                var routeIds = trips.Where(t => t.DeliveryRouteId != null).Select(t => t.DeliveryRouteId!.Value).ToList();
                var alive = (await db.DeliveryRoute.AsNoTracking().Where(r => routeIds.Contains(r.Id) && !r.IsDeleted && r.Status != "Cancelled").Select(r => r.Id).ToListAsync()).ToHashSet();
                var shiftIds = trips.Where(t => t.ShiftId != null).Select(t => t.ShiftId!.Value).Distinct().ToList();
                var shifts = await db.Shift.AsNoTracking().Where(s => shiftIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id);
                var items = (await CandidatesAsync(day, null)).Select(c => new RouteItem(c.Order, null, c.Quantity, c.Order.DeliveryLocationId, c.ShiftId)).ToList();
                items.AddRange((await UnassignedAsync(day, null)).Select(u => new RouteItem(u.Order, u.DeliveryOrder, u.Quantity,
                    u.DeliveryOrder.CustomerDeliveryLocationId ?? u.DeliveryOrder.DeliveryLocationId, u.DeliveryOrder.ShiftId)));
                var used = new HashSet<RouteItem>();
                var warnings = new List<string>();
                int made = 0;
                foreach (var trip in trips.OrderBy(t => t.ShiftId is { } s && shifts.TryGetValue(s, out var sh) ? sh.StartTime : null).ThenBy(t => t.DepartTime).ThenBy(t => t.LoopNo))
                {
                    if (trip.DeliveryRouteId is { } rid && alive.Contains(rid))
                    {
                        continue;
                    }
                    var mine = stops.Where(s => s.DeliveryPlanTripId == trip.Id).OrderBy(s => s.SequenceNo).ToList();
                    var order = mine.Select((s, i) => (s.DeliveryLocationId, i)).GroupBy(x => x.DeliveryLocationId).ToDictionary(g => g.Key, g => g.First().i);
                    var pick = items.Where(i => !used.Contains(i) && i.LocationId is { } l && order.ContainsKey(l) && (trip.ShiftId == null || i.ShiftId == null || i.ShiftId == trip.ShiftId)).ToList();
                    if (pick.Count == 0 || trip.VehicleId is not { } vid)
                    {
                        continue;
                    }
                    var (vehicle, code, error) = await VehicleAsync(vid, trip.DriverEmployeeId);
                    if (vehicle == null)
                    {
                        warnings.Add(error!);
                        continue;
                    }
                    Shift? shift = trip.ShiftId is { } ts ? shifts.GetValueOrDefault(ts) : null;
                    string note = $"Theo kế hoạch giao vận tuần {plan.WeekStart:dd/MM}" + (trip.LoopNo > 1 ? $" – vòng {trip.LoopNo}" : string.Empty)
                        + (DeliveryRules.Clean(trip.ExternalDriverName) is { } ext ? " – tài xế xe ngoài: " + ext : string.Empty);
                    var route = await BuildRouteAsync(day, vehicle, code, trip.DriverEmployeeId, shift, pick, trip.DepartTime is { } dt ? day.Add(dt) : null, null, null, note, warnings,
                        i => i.LocationId is { } l && order.TryGetValue(l, out int k) ? k : int.MaxValue);
                    foreach (var i in pick)
                    {
                        used.Add(i);
                    }
                    var row = _unitOfWork.DeliveryPlanTripRepository.GetSingle(x => x.Id == trip.Id)!;
                    row.DeliveryRouteId = route.Id;
                    _unitOfWork.DeliveryPlanTripRepository.Update(row);
                    made++;
                }
                await _unitOfWork.DeliveryPlanTripRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                int left = items.Count(i => !used.Contains(i) && i.Existing == null) + items.Count(i => !used.Contains(i) && i.Existing != null);
                if (left > 0)
                {
                    await BusinessNotifier.ToMenusAsync(_notifications, db, NotificationCatalog.RouteReady, ["#/log-route"],
                        new { title = $"{left} điểm giao ngày {day:dd/MM} chưa có xe trong kế hoạch", detail = "Điểm nằm ở \"Chưa gán chuyến\" của Giao hàng hôm nay – xếp tay hoặc sửa Kế hoạch giao vận" },
                        $"{NotificationCatalog.RouteReady}:PLANLEFT:{day:yyyyMMdd}");
                }
                return made == 0 && left == 0 ? null : string.Format(ConstantHelper.Message.PlanRoutesMade, made, ProductionRules.Day(day))
                    + (left > 0 ? string.Format(ConstantHelper.Message.PlanRoutesLeft, left) : string.Empty);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[DeliveryRouteService] GenerateFromPlanAsync {Date}", date);
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return null;
            }
        }
    }
}

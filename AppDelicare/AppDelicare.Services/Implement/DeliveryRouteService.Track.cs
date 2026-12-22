using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Messaging;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// UI-6.35 (D-116): "Theo dõi giao hàng" – mỗi dòng một chuyến + dải điểm (chưa đến / đã đến / đã giao / thất bại / trễ khung nhận), vị trí gần nhất theo sự kiện;
    /// Sổ giao nhận (biên bản, chỉ xem); bot điểm sắp trễ / đã trễ. Không thêm bảng / cột.
    /// </summary>
    public partial class DeliveryRouteService
    {
        private static string StopCode(string? s) => s switch
        {
            DeliveryStopStatus.Arrived => "ARRIVED",
            DeliveryStopStatus.Delivered => "DELIVERED",
            DeliveryStopStatus.Failed => "FAILED",
            _ => "PLANNED",
        };

        public async Task<IResult<TrackBoardModel>> GetTrackBoard(DateTime? date, Guid? driverId = null)
        {
            try
            {
                DateTime day = (date ?? _clock.Today).Date;
                return Result<TrackBoardModel>.Success(await TrackAsync(day, day, driverId, null), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTrackBoard: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Sổ giao hàng tối đa 62 ngày một lần đọc.</summary>
        public const int BookMaxDays = 62;

        /// <summary>
        /// GH-2.1 ⑦ (D-198 g): Sổ giao hàng › tab Chuyến – đọc MỘT lần theo khoảng ngày (thay 7 lần gọi GetTrackBoard); lọc ca tùy chọn. Dùng lại truy vấn Track.
        /// </summary>
        public async Task<IResult<TrackBoardModel>> GetBook(DateTime? from, DateTime? to, Guid? shiftId)
        {
            try
            {
                DateTime dTo = (to ?? _clock.Today).Date, dFrom = (from ?? dTo.AddDays(-6)).Date;
                if (dFrom > dTo)
                {
                    (dFrom, dTo) = (dTo, dFrom);
                }
                if ((dTo - dFrom).TotalDays >= BookMaxDays)
                {
                    dFrom = dTo.AddDays(-(BookMaxDays - 1));
                }
                return Result<TrackBoardModel>.Success(await TrackAsync(dFrom, dTo, null, shiftId), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBook: ", ex.ToString()));
                throw;
            }
        }

        private async Task<TrackBoardModel> TrackAsync(DateTime from, DateTime to, Guid? driverId, Guid? shiftId)
        {
            {
                var db = _unitOfWork.DbContext;
                DateTime day = from.Date, next = to.Date.AddDays(1), now = _clock.Now;
                var routes = await db.DeliveryRoute.AsNoTracking().Where(r => !r.IsDeleted && r.DeliveryDate >= day && r.DeliveryDate < next && r.Status != "Cancelled"
                        && (driverId == null || r.DriverId == driverId)).OrderBy(r => r.DeliveryDate).ThenBy(r => r.PlannedStart).ThenBy(r => r.RouteNo).ToListAsync();
                var routeIds = routes.Select(r => r.Id).ToList();
                var stops = await db.DeliveryStop.AsNoTracking().Where(s => !s.IsDeleted && routeIds.Contains(s.DeliveryRouteId)).OrderBy(s => s.SequenceNo).ToListAsync();
                var doIds = stops.Where(s => s.DeliveryOrderId != null).Select(s => s.DeliveryOrderId!.Value).Distinct().ToList();
                var dos = await db.DeliveryOrder.AsNoTracking().Where(d => doIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id);
                var changes = await DeliveryRules.OrderChangeLabelsAsync(db, [.. dos.Keys]); // GV-1.7
                var pods = (await db.ProofOfDelivery.AsNoTracking().Where(p => !p.IsDeleted && doIds.Contains(p.DeliveryOrderId)).ToListAsync()).GroupBy(p => p.DeliveryOrderId).ToDictionary(g => g.Key, g => g.Last());
                var custIds = stops.Where(s => s.CustomerId != null).Select(s => s.CustomerId!.Value).Distinct().ToList();
                var custs = await db.Customer.AsNoTracking().Where(c => custIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.DisplayName ?? c.Name);
                var locIds = stops.Where(s => s.DeliveryLocationId != null).Select(s => s.DeliveryLocationId!.Value).Distinct().ToList();
                var locs = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id);
                var events = await db.DeliveryEvent.AsNoTracking().Where(e => !e.IsDeleted && routeIds.Contains(e.DeliveryRouteId)).OrderBy(e => e.EventAt).ToListAsync();
                var vehIds = routes.Where(r => r.VehicleId != null).Select(r => r.VehicleId!.Value).ToList();
                var vehs = await db.Vehicle.AsNoTracking().Where(v => vehIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, v => v.LicensePlate ?? v.Code);
                var drvIds = routes.Where(r => r.DriverId != null).Select(r => r.DriverId!.Value).ToList();
                var drvs = await db.Employee.AsNoTracking().Where(e => drvIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.FullName);
                var refs = dos.Values.Select(d => d.DeliveryNumber ?? d.DeliveryNo).Where(n => n != null).ToList();
                var trays = (await db.PackagingLedger.AsNoTracking().Where(l => !l.IsDeleted && l.TransactionType == PackagingTransactionType.In && l.TransactionAt >= day && l.TransactionAt < next)
                    .Select(l => new { l.Note, l.Quantity }).ToListAsync());
                var shiftIds = dos.Values.Where(d => d.ShiftId != null).Select(d => d.ShiftId!.Value).Distinct().ToList();
                var shifts = await db.Shift.AsNoTracking().Where(s => shiftIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id);
                // GH-2.1 (D-198 f): khay còn ở khách (kỳ trước, trước ngày giao) – thẻ điểm "thu n khay" cho tài xế.
                var trayRows = await db.PackagingLedger.AsNoTracking()
                    .Where(l => !l.IsDeleted && l.CustomerId != null && custIds.Contains(l.CustomerId.Value) && l.TransactionAt < next
                        && (l.TransactionType == PackagingTransactionType.Out || l.TransactionType == PackagingTransactionType.In || l.TransactionType == PackagingTransactionType.Loss))
                    .Select(l => new { CustomerId = l.CustomerId!.Value, l.TransactionAt, l.TransactionType, l.Quantity }).ToListAsync();
                decimal TraysDueCustomer(Guid customerId, DateTime before) => Math.Max(0m, trayRows.Where(x => x.CustomerId == customerId && x.TransactionAt < before).Sum(x => PackagingRules.Sign(x.TransactionType) * x.Quantity));
                // GV-1.3 (D-213 k): khay theo ĐIỂM GIAO (dòng cũ trống điểm suy từ số đơn giao; không suy được → tính theo khách như trước).
                var locRows = await PackagingRules.LocationRowsAsync(db, custIds, null, includePending: false);
                decimal AtPoint(Guid customerId, Guid? locationId, DateTime? before) => Math.Max(0m, locRows
                    .Where(x => x.CustomerId == customerId && x.LocationId == locationId && (before == null || x.TransactionAt < before)).Sum(x => PackagingRules.Sign(x.TransactionType) * x.Quantity));
                decimal TraysDue(Guid customerId, Guid? locationId, DateTime before) => locationId == null ? TraysDueCustomer(customerId, before) : AtPoint(customerId, locationId, before);
                // GV-1.1: số suất đã xếp / tài xế nhận lên xe theo đơn giao (lần xếp Loaded cuối).
                var loadedQty = (await db.DeliveryLoading.AsNoTracking().Where(l => !l.IsDeleted && routeIds.Contains(l.DeliveryRouteId) && l.Status == DeliveryLoadingStatus.Loaded)
                        .Select(l => new { l.DeliveryRouteId, l.DeliveryOrderId, l.LoadingTime, l.LoadedQty }).ToListAsync())
                    .GroupBy(l => (l.DeliveryRouteId, l.DeliveryOrderId)).ToDictionary(g => g.Key, g => g.OrderByDescending(l => l.LoadingTime).First().LoadedQty);
                // GV-1.4 (D-213 j): khóa sửa số suất khi KD đã xác nhận đối soát; khóa sửa khay khi bếp đã kiểm khay của điểm từ ngày giao.
                var saleOrderIds = dos.Values.Select(d => d.OrderId).Distinct().ToList();
                var reconLocked = (await db.OrderReconciliation.AsNoTracking().Where(r => !r.IsDeleted && saleOrderIds.Contains(r.OrderId))
                        .Select(r => new { r.OrderId, r.Status, r.Remark }).ToListAsync())
                    .Where(r => r.Status == ReconciliationStatus.Closed || r.Remark != ConstantHelper.Message.ReconcileAutoCreatedRemark).Select(r => r.OrderId).ToHashSet();
                var inspections = await (from c in db.ContainerReturn.AsNoTracking()
                                         join d in db.DeliveryOrder.AsNoTracking() on c.DeliveryOrderId equals d.Id
                                         where !c.IsDeleted && c.Status == ContainerReturnStatus.Inspected && c.CustomerId != null && custIds.Contains(c.CustomerId.Value) && c.ReturnDate >= day
                                         select new { Location = d.CustomerDeliveryLocationId ?? d.DeliveryLocationId, c.ReturnDate }).ToListAsync();
                var model = new TrackBoardModel { Date = day };
                foreach (var r in routes)
                {
                    var rStops = stops.Where(s => s.DeliveryRouteId == r.Id).ToList();
                    DateTime rDay = r.DeliveryDate.Date;
                    var last = events.LastOrDefault(e => e.DeliveryRouteId == r.Id);
                    // GH-1 (UAT E19): nhiệt độ xuất bến = lần đo cấp chuyến CUỐI trước giờ xuất bến (đo lại sau khắc phục), không phải lần đầu.
                    var dispatch = events.LastOrDefault(e => e.DeliveryRouteId == r.Id && e.TemperatureC != null && e.DeliveryOrderId == null && (r.ActualStart == null || e.EventAt <= r.ActualStart.Value.AddMinutes(1)))
                        ?? events.FirstOrDefault(e => e.DeliveryRouteId == r.Id && e.TemperatureC != null);
                    var tr = new TrackRouteModel
                    {
                        Id = r.Id, RouteNo = DeliveryRules.RouteNumber(r), VehicleName = r.VehicleId is { } v ? vehs.GetValueOrDefault(v) : null, DriverId = r.DriverId,
                        DriverName = r.DriverId is { } dr ? drvs.GetValueOrDefault(dr) : null, PlannedStart = r.PlannedStart, ActualStart = r.ActualStart, DispatchTemperature = dispatch?.TemperatureC,
                        Status = r.Status, StatusName = DeliveryRouteStatus.Label(r.Status), LastPosition = last?.Description, LastPositionAt = last?.EventAt, DeliveryDate = rDay,
                        ActualEnd = r.ActualEnd,
                    };
                    var rEvents = events.Where(e => e.DeliveryRouteId == r.Id).ToList();
                    tr.Picked = IsPicked(rEvents);
                    tr.PickedAt = tr.Picked ? rEvents.Where(e => e.EventType == DeliveryCode.EventPicked).Max(e => (DateTime?)e.EventAt) : null;
                    var rShift = rStops.Select(s => s.DeliveryOrderId is { } x ? dos.GetValueOrDefault(x)?.ShiftId : null).Where(x => x != null).Distinct().ToList();
                    if (rShift.Count == 1 && shifts.TryGetValue(rShift[0]!.Value, out var rs))
                    {
                        tr.ShiftId = rs.Id;
                        tr.ShiftName = rs.Name ?? rs.Code;
                    }
                    if (shiftId != null && tr.ShiftId != shiftId)
                    {
                        continue;
                    }
                    foreach (var s in rStops)
                    {
                        var d = s.DeliveryOrderId is { } did ? dos.GetValueOrDefault(did) : null;
                        var loc = s.DeliveryLocationId is { } lid ? locs.GetValueOrDefault(lid) : null;
                        // GH-1.1 ⑧: trễ so với giờ của ca (khung nhận của điểm nếu nằm trong ca, không thì giờ bắt đầu ca); đơn giao cũ không ca → khung nhận cả ngày.
                        var dShift = d?.ShiftId is { } dsid ? shifts.GetValueOrDefault(dsid) : null;
                        DateTime? windowEnd = DeliveryRules.ShiftDeadline(rDay, dShift, loc?.DeliveryWindowTo, _rules);
                        var pod = s.DeliveryOrderId is { } pid ? pods.GetValueOrDefault(pid) : null;
                        string code = StopCode(s.StopStatus);
                        bool late = windowEnd != null && ((code is "PLANNED" or "ARRIVED" && now > windowEnd) || (code == "DELIVERED" && (pod?.ReceivedAt ?? s.ActualArrival) > windowEnd));
                        string? number = d?.DeliveryNumber ?? d?.DeliveryNo;
                        Guid? locId = d?.CustomerDeliveryLocationId ?? d?.DeliveryLocationId ?? s.DeliveryLocationId;
                        var sEvents = rEvents.Where(e => e.DeliveryStopId == s.Id).ToList();
                        // Khay đã thu tại điểm bởi chuyến (số ròng, gồm sửa số); dòng cũ chưa gắn chuyến → đối chiếu ghi chú "bàn giao <số đơn giao>" như trước.
                        decimal collected = s.CustomerId is { } cc ? locRows.Where(x => x.CustomerId == cc && x.LocationId == locId && x.DeliveryRouteId == r.Id
                            && x.TransactionType == PackagingTransactionType.In).Sum(x => x.Quantity) : 0m;
                        decimal legacy = number == null ? 0 : trays.Where(t => t.Note != null && t.Note.Contains("bàn giao " + number)).Sum(t => t.Quantity);
                        decimal atPoint = s.CustomerId is { } ac ? AtPoint(ac, locId, null) : 0m;
                        var left = sEvents.LastOrDefault(e => e.EventType == DeliveryCode.EventTrayLeft);
                        var lastTrayAction = sEvents.LastOrDefault(e => e.EventType is DeliveryCode.EventTrayReturn or DeliveryCode.EventTrayLeft or DeliveryCode.EventCorrected);
                        var photos = sEvents.Where(e => e.PhotoUrl != null).Select(e => new TrackPhotoModel { Kind = DeliveryCode.EventLabel(e.EventType), Url = e.PhotoUrl, At = e.EventAt }).ToList();
                        if (pod?.PhotoUrl is { } pu && photos.All(p => p.Url != pu))
                        {
                            photos.Add(new TrackPhotoModel { Kind = "Giao suất", Url = pu, At = pod.ReceivedAt ?? s.ActualArrival ?? rDay });
                        }
                        var recounts = sEvents.Where(e => e.EventType == DeliveryCode.EventRecount).ToList();
                        tr.ListStop.Add(new TrackStopModel
                        {
                            OrderChange = s.DeliveryOrderId is { } oc ? changes.GetValueOrDefault(oc) : null,
                            RecountDiff = recounts.Count == 0 ? null : recounts.Sum(e => e.Quantity ?? 0m), RecountReason = recounts.LastOrDefault()?.Description,
                            LocationId = locId, Latitude = loc?.Latitude, Longitude = loc?.Longitude,
                            LoadedMeals = s.DeliveryOrderId is { } lo && loadedQty.TryGetValue((r.Id, lo), out var lq) ? lq : null,
                            TraysAtPoint = atPoint,
                            // Xong khay: không còn khay ở điểm, hoặc tài xế đã ghi "để lượt sau" sau lần thu cuối.
                            TrayDone = atPoint == 0 || (left != null && lastTrayAction == left),
                            TrayLeftReason = left?.Description,
                            ListPhoto = [.. photos.OrderByDescending(p => p.At)],
                            ListCorrection = [.. sEvents.Where(e => e.EventType == DeliveryCode.EventCorrected).Select(e => $"{e.EventAt:dd/MM HH:mm} {e.Description}")],
                            MealsLocked = d != null && reconLocked.Contains(d.OrderId),
                            TraysLocked = inspections.Any(x => x.Location == locId && x.ReturnDate >= rDay),
                            Remark = pod?.Remark, ReceiverName = pod?.ReceiverName,
                            StopId = s.Id, DeliveryOrderId = s.DeliveryOrderId, SequenceNo = s.SequenceNo, CustomerName = s.CustomerId is { } c ? custs.GetValueOrDefault(c) : null,
                            LocationName = loc?.Name, Address = loc?.Address, Status = code, Late = late, PlannedArrival = s.PlannedArrival, ActualArrival = s.ActualArrival, WindowEnd = windowEnd,
                            PlannedMeals = s.PlannedMealQty ?? 0m, Delivered = pod?.DeliveredQuantity ?? s.DeliveredMealQty, Accepted = pod?.AcceptedQuantity,
                            TraysReturned = collected != 0 ? collected : legacy,
                            FailReason = code == "FAILED" ? s.Note : null, PhotoUrl = pod?.PhotoUrl,
                            TraysDue = s.CustomerId is { } tc ? TraysDue(tc, locId, rDay) : 0m,
                        });
                    }
                    tr.LoadedMeals = tr.ListStop.Sum(x => x.LoadedMeals ?? 0m);
                    tr.PickedMeals = tr.Picked ? tr.LoadedMeals : null;
                    // D-213 l: "Đã giao hết – còn chờ khay" = điểm đã giao mà khay chưa xác nhận xong.
                    tr.TrayWaitPoints = tr.ListStop.Count(x => x.Status is "DELIVERED" or "FAILED" && !x.TrayDone);
                    model.ListRoute.Add(tr);
                }
                var all = model.ListRoute.SelectMany(r => r.ListStop).ToList();
                model.RoutesInTransit = model.ListRoute.Count(r => r.Status == DeliveryRouteStatus.InTransit);
                model.PointsTotal = all.Count;
                model.PointsDelivered = all.Count(s => s.Status == "DELIVERED");
                model.PointsLate = all.Count(s => s.Late);
                model.PointsFailed = all.Count(s => s.Status == "FAILED");
                return model;
            }
        }

        /// <summary>Chế độ tài xế: chỉ chuyến của tài xế (nhân viên gắn tài khoản) – như GetMine.</summary>
        public async Task<IResult<TrackBoardModel>> GetMyTrack(DateTime? date)
        {
            var actor = _currentActor.RequireActor();
            var me = await Identity.PersonLink.EmployeeOfUserAsync(_unitOfWork.DbContext, actor.UserId);
            return me == null ? Result<TrackBoardModel>.Success(new TrackBoardModel { Date = (date ?? _clock.Today).Date }, ConstantHelper.Message.GetAllSuccessfully)
                : await GetTrackBoard(date, me.Id);
        }

        /// <summary>
        /// GH-2b (D-198 g): số đếm cạnh tên tab Sổ giao hàng trong khoảng ngày (tối đa 62 ngày) – cùng điều kiện với GetBook (chuyến không Hủy),
        /// GetPodBook (biên bản giao nhận theo ngày giao) và PackingOrder/GetList (lệnh chia suất theo ngày đóng gói). Tab Khay hộp đếm ở giao diện từ GetBalance.
        /// </summary>
        public async Task<IResult<DeliveryBookCountModel>> GetBookCounts(DateTime? from, DateTime? to)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime dTo = (to ?? _clock.Today).Date, dFrom = (from ?? dTo.AddDays(-6)).Date;
                if (dFrom > dTo)
                {
                    (dFrom, dTo) = (dTo, dFrom);
                }
                if ((dTo - dFrom).TotalDays >= BookMaxDays)
                {
                    dFrom = dTo.AddDays(-(BookMaxDays - 1));
                }
                DateTime end = dTo.AddDays(1);
                var model = new DeliveryBookCountModel
                {
                    Routes = await db.DeliveryRoute.AsNoTracking().CountAsync(r => !r.IsDeleted && r.DeliveryDate >= dFrom && r.DeliveryDate < end && r.Status != "Cancelled"),
                    Pods = await (from p in db.ProofOfDelivery.AsNoTracking()
                                  join d in db.DeliveryOrder.AsNoTracking() on p.DeliveryOrderId equals d.Id
                                  where !p.IsDeleted && d.DeliveryDate >= dFrom && d.DeliveryDate < end
                                  select p.Id).CountAsync(),
                    Packs = await db.PackingOrder.AsNoTracking().CountAsync(p => !p.IsDeleted && p.PackingDate >= dFrom && p.PackingDate < end),
                };
                return Result<DeliveryBookCountModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBookCounts: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<List<PodBookRowModel>>> GetPodBook(PodBookRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime dTo = (request?.To ?? _clock.Today).Date, dFrom = (request?.From ?? dTo.AddDays(-6)).Date, end = dTo.AddDays(1);
                var rows = await (from p in db.ProofOfDelivery.AsNoTracking()
                                  join d in db.DeliveryOrder.AsNoTracking() on p.DeliveryOrderId equals d.Id
                                  where !p.IsDeleted && d.DeliveryDate >= dFrom && d.DeliveryDate < end
                                        && (request!.CustomerId == null || d.CustomerId == request.CustomerId) && (request.RouteId == null || d.DeliveryRouteId == request.RouteId)
                                  select new { p, d }).ToListAsync();
                var custIds = rows.Select(x => x.d.CustomerId).Distinct().ToList();
                var custs = await db.Customer.AsNoTracking().Where(c => custIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.DisplayName ?? c.Name);
                var locIds = rows.Select(x => x.d.CustomerDeliveryLocationId ?? x.d.DeliveryLocationId).Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
                var locs = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.Name);
                var routeIds = rows.Where(x => x.d.DeliveryRouteId != null).Select(x => x.d.DeliveryRouteId!.Value).Distinct().ToList();
                var routes = await db.DeliveryRoute.AsNoTracking().Where(r => routeIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id);
                var temps = (await db.DeliveryEvent.AsNoTracking().Where(e => !e.IsDeleted && e.DeliveryOrderId != null && e.TemperatureC != null && rows.Select(x => x.d.Id).Contains(e.DeliveryOrderId!.Value))
                    .Select(e => new { e.DeliveryOrderId, e.TemperatureC, e.EventAt }).ToListAsync()).GroupBy(e => e.DeliveryOrderId!.Value).ToDictionary(g => g.Key, g => g.OrderBy(e => e.EventAt).Last().TemperatureC);
                var doIds = rows.Select(x => x.d.Id).ToList();
                var plannedQty = await db.DeliveryStop.AsNoTracking().Where(s => !s.IsDeleted && s.DeliveryOrderId != null && doIds.Contains(s.DeliveryOrderId!.Value))
                    .Select(s => new { s.DeliveryOrderId, s.DeliveryRouteId, s.PlannedMealQty }).ToListAsync();
                var loadedQty = (await db.DeliveryLoading.AsNoTracking().Where(l => !l.IsDeleted && doIds.Contains(l.DeliveryOrderId) && l.Status == DeliveryLoadingStatus.Loaded)
                    .Select(l => new { l.DeliveryOrderId, l.DeliveryRouteId, l.LoadingTime, l.LoadedQty }).ToListAsync())
                    .GroupBy(l => (l.DeliveryOrderId, l.DeliveryRouteId)).ToDictionary(g => g.Key, g => g.OrderByDescending(l => l.LoadingTime).First().LoadedQty);
                var photos = (await db.DeliveryEvent.AsNoTracking().Where(e => !e.IsDeleted && e.DeliveryOrderId != null && e.PhotoUrl != null && doIds.Contains(e.DeliveryOrderId!.Value))
                    .Select(e => new { e.DeliveryOrderId, e.EventType, e.PhotoUrl, e.EventAt }).ToListAsync()).GroupBy(e => e.DeliveryOrderId!.Value)
                    .ToDictionary(g => g.Key, g => g.Select(e => new TrackPhotoModel { Kind = DeliveryCode.EventLabel(e.EventType), Url = e.PhotoUrl, At = e.EventAt }).ToList());
                // GV-1.6 (D-213 h): đếm lại trên xe – số chênh + lý do vào Sổ giao hàng.
                var recounts = (await db.DeliveryEvent.AsNoTracking().Where(e => !e.IsDeleted && e.DeliveryOrderId != null && e.EventType == DeliveryCode.EventRecount && doIds.Contains(e.DeliveryOrderId!.Value))
                    .Select(e => new { e.DeliveryOrderId, e.Quantity, e.Description, e.EventAt }).ToListAsync()).GroupBy(e => e.DeliveryOrderId!.Value)
                    .ToDictionary(g => g.Key, g => (Diff: g.Sum(e => e.Quantity ?? 0m), Reason: g.OrderBy(e => e.EventAt).Last().Description));
                List<TrackPhotoModel> PhotosOf(Guid doId, AppDelicare.Model.Entity.ProofOfDelivery p)
                {
                    var list = photos.GetValueOrDefault(doId) ?? [];
                    if (p.PhotoUrl != null && list.All(x => x.Url != p.PhotoUrl))
                    {
                        list.Add(new TrackPhotoModel { Kind = "Giao suất", Url = p.PhotoUrl, At = p.ReceivedAt ?? p.ConfirmedAt });
                    }
                    return [.. list.OrderByDescending(x => x.At)];
                }
                var list = rows.Select(x => new PodBookRowModel
                {
                    Planned = plannedQty.Where(s => s.DeliveryOrderId == x.d.Id && s.DeliveryRouteId == x.d.DeliveryRouteId).Select(s => s.PlannedMealQty).FirstOrDefault() ?? x.d.MealQuantity ?? 0m,
                    Loaded = x.d.DeliveryRouteId is { } lr && loadedQty.TryGetValue((x.d.Id, lr), out var lq) ? lq : null,
                    Remark = x.p.Remark, ListPhoto = PhotosOf(x.d.Id, x.p),
                    RecountDiff = recounts.TryGetValue(x.d.Id, out var rc) ? rc.Diff : null, RecountReason = recounts.TryGetValue(x.d.Id, out var rc2) ? rc2.Reason : null,
                    Id = x.p.Id, ReceivedAt = x.p.ReceivedAt ?? x.p.ConfirmedAt, RouteNo = x.d.DeliveryRouteId is { } rid && routes.TryGetValue(rid, out var r) ? DeliveryRules.RouteNumber(r) : null,
                    DeliveryNumber = x.d.DeliveryNumber ?? x.d.DeliveryNo, CustomerName = custs.GetValueOrDefault(x.d.CustomerId),
                    LocationName = (x.d.CustomerDeliveryLocationId ?? x.d.DeliveryLocationId) is { } l ? locs.GetValueOrDefault(l) : null,
                    Delivered = x.p.DeliveredQuantity ?? x.p.DeliveredQty ?? 0m, Accepted = x.p.AcceptedQuantity ?? x.p.AcceptedQty ?? 0m, Rejected = x.p.RejectedQuantity ?? x.p.RejectedQty ?? 0m, ReceiverName = x.p.ReceiverName,
                    Temperature = temps.GetValueOrDefault(x.d.Id), PhotoUrl = x.p.PhotoUrl, SignatureUrl = x.p.SignatureUrl, DeliveryOrderId = x.d.Id,
                }).OrderByDescending(x => x.ReceivedAt).ToList();
                list.ForEach(x => x.PhotoCount = x.ListPhoto.Count);
                return Result<List<PodBookRowModel>>.Success(list, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetPodBook: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// BotWatch: điểm sắp trễ (còn ≤ DeliveryLateWarnMinutes tới cuối khung nhận) / đã trễ mà chưa giao – một tin / điểm / mức.
        /// GH-2.1 ⑬ (D-198 k): mã STOP_LATE (trước dùng nhầm ROUTE_READY); người nhận = điều phối (Thêm <c>log-route</c>) + CSKH (Thêm <c>log-complaint</c> – theo quyền, không theo tên nhóm D-31)
        /// + tài xế của chuyến (nhân viên) + nhân viên kinh doanh phụ trách khách (<c>Customer.UserAssignId</c>). Không còn tin "điểm chưa đến" trùng của BotWatch.
        /// </summary>
        /// <summary>GH-2.1 ⑬: người nhận tin điểm trễ theo QUYỀN (Thêm Giao hàng hôm nay = điều phối, Thêm Phản ánh = CSKH) + KD phụ trách khách của từng điểm. Tài xế gửi theo nhân viên.</summary>
        public static async Task<(HashSet<Guid> Staff, Dictionary<Guid, Guid> OwnerByStop)> LateStopRecipientsAsync(AppDelicare.Data.Connection.DatabaseContext db, IReadOnlyCollection<Guid> stopIds)
        {
            var staff = new HashSet<Guid>();
            foreach (string menu in new[] { "#/log-route", "#/log-complaint" })
            {
                staff.UnionWith(await RecipientResolver.UsersWithMenuOnlyAsync(db, menu, true));
            }
            var owners = await (from s in db.DeliveryStop.AsNoTracking()
                                join c in db.Customer.AsNoTracking() on s.CustomerId equals c.Id
                                where stopIds.Contains(s.Id) && c.UserAssignId != null
                                select new { s.Id, c.UserAssignId }).ToDictionaryAsync(x => x.Id, x => x.UserAssignId!.Value);
            return (staff, owners);
        }

        public async Task<int> RemindLateStopsAsync(DateTime now)
        {
            var board = await TrackAsync(now.Date, now.Date, null, null);
            var (staff, owners) = await LateStopRecipientsAsync(_unitOfWork.DbContext, board.ListRoute.SelectMany(r => r.ListStop).Select(s => s.StopId).ToList());
            int sent = 0;
            // GV-1.4: chuyến đã kết thúc (Hoàn thành) không nhắc trễ nữa – điểm chưa giao đã sang Cần giao lại.
            foreach (var r in board.ListRoute.Where(r => r.Status != DeliveryRouteStatus.Completed))
            {
                foreach (var s in r.ListStop.Where(s => s.Status is "PLANNED" or "ARRIVED" && s.WindowEnd != null))
                {
                    bool late = now > s.WindowEnd, soon = !late && s.WindowEnd!.Value.AddMinutes(-_rules.DeliveryLateWarnMinutes) <= now;
                    if (!late && !soon)
                    {
                        continue;
                    }
                    var users = new HashSet<Guid>(staff);
                    if (owners.TryGetValue(s.StopId, out var owner))
                    {
                        users.Add(owner);
                    }
                    string key = $"{NotificationCatalog.StopLate}:{(late ? "LATE" : "SOON")}:{s.StopId:N}";
                    sent += await BusinessNotifier.SafeEnqueueAsync(_notifications, new NotificationRequest
                    {
                        Template = NotificationCatalog.StopLate, UserIds = [.. users], EmployeeIds = r.DriverId is { } drv ? [drv] : [],
                        Data = new { title = $"{(late ? "Đã trễ" : "Sắp trễ")} – {s.CustomerName} {s.LocationName}", detail = $"Chuyến {r.RouteNo}, điểm #{s.SequenceNo}: khung nhận đến {s.WindowEnd:HH:mm}, chưa giao" },
                        Buttons = new List<NotificationButton> { new("📍 Mở điểm giao", BusinessNotifier.Callback("dlv", "s", s.StopId)) },
                        IdempotencyKey = key, CorrelationId = key,
                    });
                }
            }
            return sent;
        }
    }
}

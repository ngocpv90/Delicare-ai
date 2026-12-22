using AppDelicare.Data.Repositories;
using AppDelicare.Services.Interface;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Messaging;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// GV-1 (D-213): tài xế nhận suất (Pick – trước xuất bến), kết thúc chuyến lúc nào cũng được (Finish), danh sách Khay chờ thu + giao tài xế lấy khay (WorkTask).
    /// Không thêm bảng / cột: nhận suất = <c>DeliveryLoading.LoadedQty</c> + sự kiện PICKED; kết thúc = điểm chưa giao → Thất bại (Cần giao lại) + sự kiện FINISHED.
    /// </summary>
    public partial class DeliveryRouteService
    {
        /// <summary>Đã nhận suất = có sự kiện PICKED từ lần xếp xe (LOADED) cuối trở đi.</summary>
        public static bool IsPicked(IEnumerable<DeliveryEvent> routeEvents)
        {
            var list = routeEvents.ToList();
            // So theo giờ sự kiện (đồng hồ nghiệp vụ IClock) – cùng nguồn giờ với Xếp lên xe / Nhận suất.
            var loaded = list.Where(e => e.EventType == DeliveryCode.EventLoaded).Select(e => (DateTime?)e.EventAt).Max();
            var picked = list.Where(e => e.EventType == DeliveryCode.EventPicked).Select(e => (DateTime?)e.EventAt).Max();
            return picked != null && (loaded == null || picked >= loaded);
        }

        /// <summary>
        /// GV-1.1 (D-213 f): tài xế đếm suất trên xe và ghi tổng (chuyến Đang xếp). Bằng số đã xếp → xong; khác → số từng điểm (tổng phải khớp) + lý do,
        /// ghi vào <c>DeliveryLoading.LoadedQty</c> của từng điểm. Đếm lại được tới lúc xuất bến. Điều phối (Sửa Giao hàng hôm nay) làm thay được.
        /// </summary>
        public async Task<IResult<DeliveryRouteDetailModel>> Pick(DeliveryRoutePickRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var actor = _currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                var route = _unitOfWork.DeliveryRouteRepository.GetSingle(r => r.Id == request.Id && !r.IsDeleted);
                if (route == null)
                {
                    return Fail(ConstantHelper.Message.RouteNotFound);
                }
                if (await DeliveryRules.DriverScopeErrorAsync(_permissions, db, actor.UserId, route) is { } scope)
                {
                    return Fail(scope);
                }
                if (route.Status != DeliveryRouteStatus.Loading)
                {
                    return Fail(route.Status == DeliveryRouteStatus.Planned ? string.Format(ConstantHelper.Message.PickNotLoaded, DeliveryRules.RouteNumber(route))
                        : InvalidStatus(route, "nhận suất", DeliveryRouteStatus.Loading));
                }
                var orderIds = await db.DeliveryOrder.AsNoTracking().Where(d => !d.IsDeleted && d.DeliveryRouteId == route.Id && d.Status == DeliveryOrderStatus.Planned)
                    .Select(d => d.Id).ToListAsync();
                var loadings = _unitOfWork.DeliveryLoadingRepository.GetAll()
                    .Where(l => !l.IsDeleted && l.DeliveryRouteId == route.Id && orderIds.Contains(l.DeliveryOrderId) && l.Status == DeliveryLoadingStatus.Loaded).ToList()
                    .GroupBy(l => l.DeliveryOrderId).Select(g => g.OrderByDescending(l => l.LoadingTime).First()).ToList();
                if (loadings.Count == 0)
                {
                    return Fail(string.Format(ConstantHelper.Message.PickNotLoaded, DeliveryRules.RouteNumber(route)));
                }
                decimal loaded = loadings.Sum(l => l.LoadedQty ?? 0m), total = request.TotalQuantity;
                if (total <= 0)
                {
                    return Fail(ConstantHelper.Message.PickQuantityInvalid);
                }
                string? reason = DeliveryRules.Clean(request.Reason);
                var items = request.ListItem.Where(i => i.LoadedQty != null).GroupBy(i => i.DeliveryOrderId).ToDictionary(g => g.Key, g => g.Last().LoadedQty!.Value);
                var changed = new List<string>();
                if (total != loaded || items.Count != 0)
                {
                    if (items.Count == 0 && total != loaded)
                    {
                        return Fail(string.Format(ConstantHelper.Message.PickDiffNeedsDetail, DeliveryRules.Num(total), DeliveryRules.Num(loaded)));
                    }
                    if (items.Keys.Any(k => loadings.All(l => l.DeliveryOrderId != k)))
                    {
                        return Fail(string.Format(ConstantHelper.Message.StopNotOnRoute, items.Keys.First(k => loadings.All(l => l.DeliveryOrderId != k))));
                    }
                    decimal sum = loadings.Sum(l => items.TryGetValue(l.DeliveryOrderId, out var q) ? q : l.LoadedQty ?? 0m);
                    if (sum != total)
                    {
                        return Fail(string.Format(ConstantHelper.Message.PickDetailSumMismatch, DeliveryRules.Num(sum), DeliveryRules.Num(total)));
                    }
                    if (items.Values.Any(q => q < 0))
                    {
                        return Fail(ConstantHelper.Message.PickQuantityInvalid);
                    }
                    bool differs = loadings.Any(l => items.TryGetValue(l.DeliveryOrderId, out var q) && q != (l.LoadedQty ?? 0m));
                    if (differs && reason == null)
                    {
                        return Fail(ConstantHelper.Message.PickReasonRequired);
                    }
                    var numbers = await db.DeliveryOrder.AsNoTracking().Where(d => orderIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.DeliveryNumber ?? d.DeliveryNo);
                    foreach (var l in loadings.Where(l => items.TryGetValue(l.DeliveryOrderId, out var q) && q != (l.LoadedQty ?? 0m)))
                    {
                        changed.Add($"{numbers.GetValueOrDefault(l.DeliveryOrderId)}: {DeliveryRules.Num(l.LoadedQty ?? 0m)} → {DeliveryRules.Num(items[l.DeliveryOrderId])}");
                        l.LoadedQty = items[l.DeliveryOrderId];
                        _unitOfWork.DeliveryLoadingRepository.Update(l);
                    }
                }
                DateTime now = _clock.Now;
                var me = await Identity.PersonLink.EmployeeOfUserAsync(db, actor.UserId);
                bool byDriver = me != null && route.DriverId == me.Id;
                DeliveryRules.AddEvent(_unitOfWork, actor, now, route.Id, null, null, DeliveryCode.EventPicked,
                    (byDriver ? "Tài xế" : "Điều phối (làm thay tài xế)") + $" nhận {DeliveryRules.Num(total)} suất"
                    + (changed.Count != 0 ? $" – khác số đã xếp ({string.Join("; ", changed)}): {reason}" : string.Empty));
                await _unitOfWork.DeliveryEventRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                _unitOfWork.CommitTransaction();
                var detail = (await DeliveryRules.RouteDetailAsync(db, route.Id, _rules))!;
                detail.ListWarning.Insert(0, string.Format(ConstantHelper.Message.PickDone, DeliveryRules.Num(total)));
                return Result<DeliveryRouteDetailModel>.Success(detail, string.Format(ConstantHelper.Message.PickDone, DeliveryRules.Num(total)));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Pick: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }

            IResult<DeliveryRouteDetailModel> Fail(string message)
            {
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return Result<DeliveryRouteDetailModel>.Fail(message);
            }
        }

        /// <summary>
        /// GV-1.4 (D-213 l, m): kết thúc chuyến lúc nào cũng được. Điểm chưa giao → Thất bại (lý do bắt buộc) → tab Cần giao lại như giao thất bại; điểm còn khay → Khay chờ thu
        /// (sự kiện TRAY_LEFT). Chuyến → Hoàn thành (không còn tính xe bận / tài xế trùng giờ). Chuyến đã giao hết suất (Hoàn thành) mà còn chờ khay: chỉ ghi khay để lượt sau.
        /// </summary>
        public async Task<IResult<DeliveryRouteDetailModel>> Finish(DeliveryRouteFinishRequest request)
        {
            var failed = new List<DeliveryStop>();
            DeliveryRoute? route;
            using (var tran = await _unitOfWork.OpenTransaction())
            {
                try
                {
                    var actor = _currentActor.RequireActor();
                    var db = _unitOfWork.DbContext;
                    route = _unitOfWork.DeliveryRouteRepository.GetSingle(r => r.Id == request.Id && !r.IsDeleted);
                    if (route == null)
                    {
                        return Fail(ConstantHelper.Message.RouteNotFound);
                    }
                    if (await DeliveryRules.DriverScopeErrorAsync(_permissions, db, actor.UserId, route) is { } scope)
                    {
                        return Fail(scope);
                    }
                    if (route.Status is not (DeliveryRouteStatus.InTransit or DeliveryRouteStatus.Completed))
                    {
                        return Fail(ConstantHelper.Message.FinishNotInTransit);
                    }
                    var stops = _unitOfWork.DeliveryStopRepository.GetAll().Where(s => s.DeliveryRouteId == route.Id && !s.IsDeleted).ToList();
                    var open = stops.Where(s => !DeliveryStopStatus.Closed.Contains(s.StopStatus)).ToList();
                    string? reason = DeliveryRules.Clean(request.Reason);
                    if (open.Count != 0 && (reason == null || reason.Length < 3))
                    {
                        return Fail(string.Format(ConstantHelper.Message.FinishReasonRequired, open.Count));
                    }
                    DateTime now = _clock.Now;
                    foreach (var stop in open)
                    {
                        stop.StopStatus = DeliveryStopStatus.Failed;
                        stop.Note = ("Kết thúc chuyến – chưa giao: " + reason)[..Math.Min(1000, ("Kết thúc chuyến – chưa giao: " + reason).Length)];
                        _unitOfWork.DeliveryStopRepository.Update(stop);
                        var d = stop.DeliveryOrderId is { } doid ? _unitOfWork.DeliveryOrderRepository.GetSingle(x => x.Id == doid && !x.IsDeleted) : null;
                        if (d != null && d.Status is DeliveryOrderStatus.Planned or DeliveryOrderStatus.InTransit)
                        {
                            d.Status = DeliveryOrderStatus.Failed;
                            d.Note = string.Join(" – ", new[] { d.Note, "Chưa giao (kết thúc chuyến): " + reason }.Where(x => !string.IsNullOrEmpty(x)));
                            _unitOfWork.DeliveryOrderRepository.Update(d);
                            DeliveryRules.SyncExecution(_unitOfWork, d, route.Id, DeliveryExecutionStatus.Failed, now, "Kết thúc chuyến – chưa giao: " + reason);
                        }
                        DeliveryRules.AddEvent(_unitOfWork, actor, now, route.Id, stop.Id, stop.DeliveryOrderId, DeliveryCode.EventFailed, "Kết thúc chuyến – chưa giao: " + reason);
                        failed.Add(stop);
                    }
                    // Điểm còn khay chưa xác nhận → Khay chờ thu (lấy sau, tài xế nào cũng được).
                    var events = await db.DeliveryEvent.AsNoTracking().Where(e => !e.IsDeleted && e.DeliveryRouteId == route.Id && e.EventType == DeliveryCode.EventTrayLeft)
                        .Select(e => e.DeliveryStopId).ToListAsync();
                    var dos = await db.DeliveryOrder.AsNoTracking().Where(d => stops.Select(s => s.DeliveryOrderId).Contains(d.Id)).ToDictionaryAsync(d => d.Id);
                    int trayPoints = 0;
                    foreach (var stop in stops.Where(s => s.DeliveryOrderId != null && !events.Contains(s.Id)))
                    {
                        var d = dos.GetValueOrDefault(stop.DeliveryOrderId!.Value);
                        if (d == null)
                        {
                            continue;
                        }
                        decimal left = (await PackagingRules.AtLocationAsync(db, d.CustomerId, d.CustomerDeliveryLocationId ?? d.DeliveryLocationId)).Values.Sum();
                        if (left > 0)
                        {
                            trayPoints++;
                            DeliveryRules.AddEvent(_unitOfWork, actor, now, route.Id, stop.Id, d.Id, DeliveryCode.EventTrayLeft, $"Còn {PackagingRules.Num(left)} khay để lượt sau: kết thúc chuyến" + (reason == null ? string.Empty : " – " + reason));
                        }
                    }
                    bool wasOpen = route.Status == DeliveryRouteStatus.InTransit;
                    if (wasOpen)
                    {
                        route.Status = DeliveryRouteStatus.Completed;
                        route.ActualEnd = now;
                        _unitOfWork.DeliveryRouteRepository.Update(route);
                    }
                    DeliveryRules.AddEvent(_unitOfWork, actor, now, route.Id, null, null, DeliveryCode.EventFinished,
                        $"Kết thúc chuyến {DeliveryRules.RouteNumber(route)}" + (open.Count != 0 ? $" – {open.Count} điểm chưa giao chuyển Cần giao lại" : string.Empty)
                        + (trayPoints != 0 ? $" – {trayPoints} điểm còn khay chuyển Khay chờ thu" : string.Empty) + (reason == null ? string.Empty : ": " + reason));
                    await _unitOfWork.DeliveryRouteRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                    _unitOfWork.CommitTransaction();
                }
                catch (Exception ex)
                {
                    Log.Error(string.Concat("[", GetType().Name, "]", " Finish: ", ex.ToString()));
                    _unitOfWork.RollbackTransaction();
                    _unitOfWork.DbContext.ChangeTracker.Clear();
                    throw;
                }
            }
            foreach (var stop in failed)
            {
                try
                {
                    await BusinessNotifier.ToMenusAsync(_notifications, _unitOfWork.DbContext, NotificationCatalog.RouteReady, ["#/log-route"],
                        new { title = $"Chưa giao – chuyến {DeliveryRules.RouteNumber(route)} điểm #{stop.SequenceNo}", detail = $"{stop.Note}. Điểm ở tab \"Cần giao lại\" của Giao hàng hôm nay" },
                        $"{NotificationCatalog.RouteReady}:FAIL:{stop.Id:N}");
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "[DeliveryRoute] gửi tin kết thúc chuyến lỗi – bỏ qua");
                }
            }
            var detail = (await DeliveryRules.RouteDetailAsync(_unitOfWork.DbContext, route.Id, _rules))!;
            return Result<DeliveryRouteDetailModel>.Success(detail, string.Format(ConstantHelper.Message.FinishDone, DeliveryRules.RouteNumber(route)));

            IResult<DeliveryRouteDetailModel> Fail(string message)
            {
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return Result<DeliveryRouteDetailModel>.Fail(message);
            }
        }

        /// <summary>Số ngày nhìn lại khi lập danh sách Khay chờ thu.</summary>
        private const int TrayPendingDays = 60;

        /// <summary>
        /// GV-1.8 (D-213 l): Khay chờ thu – điểm giao còn khay (theo <c>PackagingLedger.DeliveryLocationId</c>) mà chuyến ghé gần nhất đã kết thúc.
        /// Kèm người được giao lấy (WorkTask khóa TRAY:&lt;điểm&gt; đang mở). <paramref name="driverId"/> = chỉ dòng giao cho tài xế này hoặc chưa giao ai.
        /// </summary>
        public async Task<IResult<List<TrayPendingModel>>> GetTrayPending(Guid? driverId = null)
        {
            try
            {
                return Result<List<TrayPendingModel>>.Success(await TrayPendingAsync(driverId), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTrayPending: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Khay cần lấy của tài xế đang đăng nhập (giao cho mình hoặc chưa giao ai).</summary>
        public async Task<IResult<List<TrayPendingModel>>> GetMyTrayPending()
        {
            var actor = _currentActor.RequireActor();
            var me = await Identity.PersonLink.EmployeeOfUserAsync(_unitOfWork.DbContext, actor.UserId);
            return await GetTrayPending(me?.Id ?? Guid.Empty);
        }

        private async Task<List<TrayPendingModel>> TrayPendingAsync(Guid? driverId)
        {
            var db = _unitOfWork.DbContext;
            DateTime since = _clock.Today.AddDays(-TrayPendingDays);
            var visits = await (from s in db.DeliveryStop.AsNoTracking()
                                join r in db.DeliveryRoute.AsNoTracking() on s.DeliveryRouteId equals r.Id
                                join d in db.DeliveryOrder.AsNoTracking() on s.DeliveryOrderId equals d.Id
                                where !s.IsDeleted && !r.IsDeleted && r.DeliveryDate >= since && r.Status != "Cancelled"
                                select new { StopId = s.Id, s.SequenceNo, RouteId = r.Id, r.RouteNo, r.Code, r.Status, r.DeliveryDate, r.ActualEnd, r.ActualStart, d.CustomerId,
                                    Location = d.CustomerDeliveryLocationId ?? d.DeliveryLocationId }).ToListAsync();
            var last = visits.Where(v => v.Location != null).GroupBy(v => v.Location!.Value)
                .Select(g => g.OrderByDescending(v => v.DeliveryDate).ThenByDescending(v => v.ActualStart).First()).Where(v => v.Status == DeliveryRouteStatus.Completed).ToList();
            if (last.Count == 0)
            {
                return [];
            }
            var customerIds = last.Select(v => v.CustomerId).Distinct().ToList();
            var rows = await PackagingRules.LocationRowsAsync(db, customerIds, includePending: false);
            var left = rows.Where(r => r.LocationId != null).GroupBy(r => r.LocationId!.Value).ToDictionary(g => g.Key, g => g.Sum(r => PackagingRules.Sign(r.TransactionType) * r.Quantity));
            var pending = last.Where(v => left.GetValueOrDefault(v.Location!.Value) > 0).ToList();
            if (pending.Count == 0)
            {
                return [];
            }
            var locIds = pending.Select(v => v.Location!.Value).ToList();
            var locs = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id);
            var custs = await db.Customer.AsNoTracking().Where(c => customerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.DisplayName ?? c.Name);
            var stopIds = pending.Select(v => v.StopId).ToList();
            var reasons = (await db.DeliveryEvent.AsNoTracking().Where(e => !e.IsDeleted && e.EventType == DeliveryCode.EventTrayLeft && e.DeliveryStopId != null && stopIds.Contains(e.DeliveryStopId.Value))
                .Select(e => new { e.DeliveryStopId, e.Description, e.EventAt }).ToListAsync()).GroupBy(e => e.DeliveryStopId!.Value).ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.EventAt).First());
            var keys = locIds.Select(DeliveryStopService.TrayTaskKey).ToList();
            var tasks = await db.WorkTask.AsNoTracking().Where(t => !t.IsDeleted && t.SourceKey != null && keys.Contains(t.SourceKey) && (t.Status == WorkTaskCode.New || t.Status == WorkTaskCode.Doing))
                .Select(t => new { t.SourceKey, t.AssigneeUserId }).ToListAsync();
            var assignees = new Dictionary<string, Employee>();
            foreach (var t in tasks.Where(t => t.AssigneeUserId != null))
            {
                if (await db.User.AsNoTracking().FirstOrDefaultAsync(u => u.Id == t.AssigneeUserId) is { } u && await Identity.PersonLink.EmployeeOfUserAsync(db, u.Id) is { } e)
                {
                    assignees[t.SourceKey!] = e;
                }
            }
            int overdueDays = _rules.ContainerReturnDueDays;
            var list = pending.Select(v =>
            {
                var loc = locs.GetValueOrDefault(v.Location!.Value);
                var who = assignees.GetValueOrDefault(DeliveryStopService.TrayTaskKey(v.Location!.Value));
                string? why = reasons.TryGetValue(v.StopId, out var ev) ? ev.Description : null;
                return new TrayPendingModel
                {
                    LocationId = v.Location!.Value, CustomerId = v.CustomerId, CustomerName = custs.GetValueOrDefault(v.CustomerId), LocationName = loc?.Name, Address = loc?.Address,
                    Trays = left[v.Location!.Value], FromRouteId = v.RouteId, FromRouteNo = v.RouteNo ?? v.Code, StopId = v.StopId, Since = v.ActualEnd ?? v.DeliveryDate,
                    Reason = why, DriverId = who?.Id, DriverName = who?.FullName, Overdue = overdueDays > 0 && v.DeliveryDate.Date < _clock.Today.AddDays(-overdueDays),
                };
            });
            if (driverId != null)
            {
                list = list.Where(x => x.DriverId == null || x.DriverId == driverId);
            }
            return [.. list.OrderByDescending(x => x.Overdue).ThenBy(x => x.CustomerName, StringComparer.CurrentCulture).ThenBy(x => x.LocationName, StringComparer.CurrentCulture)];
        }

        /// <summary>GV-1.8: giao lấy khay ở một điểm cho tài xế – WorkTask (khóa TRAY:&lt;điểm&gt;), hủy việc giao trước; trống = bỏ giao.</summary>
        public async Task<IResult<bool>> AssignTrayPending(TrayPendingAssignRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var actor = _currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                var loc = await db.CustomerDeliveryLocation.AsNoTracking().FirstOrDefaultAsync(l => l.Id == request.DeliveryLocationId);
                if (loc == null)
                {
                    return Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                string key = DeliveryStopService.TrayTaskKey(loc.Id);
                DateTime now = _clock.Now;
                foreach (var t in await db.WorkTask.Where(t => !t.IsDeleted && t.SourceKey == key && (t.Status == WorkTaskCode.New || t.Status == WorkTaskCode.Doing)).ToListAsync())
                {
                    t.Status = WorkTaskCode.Cancelled;
                    t.DoneAt = now;
                    t.ResultNote = "Giao lại lấy khay";
                }
                string message = ConstantHelper.Message.TrayAssignCleared;
                if (request.DriverId is { } did && did != Guid.Empty)
                {
                    var driver = await db.Employee.AsNoTracking().FirstOrDefaultAsync(e => e.Id == did && !e.IsDeleted);
                    var user = driver == null ? null : await Identity.PersonLink.UserOfEmployeeAsync(db, driver);
                    if (driver == null || user == null)
                    {
                        return Fail(ConstantHelper.Message.DriverNotFound);
                    }
                    string customer = await db.Customer.AsNoTracking().Where(c => c.Id == loc.CustomerId).Select(c => c.DisplayName ?? c.Name).FirstOrDefaultAsync() ?? string.Empty;
                    db.WorkTask.Add(new WorkTask
                    {
                        Id = Guid.NewGuid(), TaskNo = await _documentNumberService.NextAsync(DocumentKind.WorkTask, now), SourceType = WorkTaskCode.Manual, SourceKey = key,
                        SourceRoute = "#/log-my-trip?tab=back", Title = $"Lấy khay – {customer} · {loc.Name}", Description = loc.Address, Severity = WorkTaskCode.Normal,
                        AssigneeUserId = user.Id, AssignedByUserId = actor.UserId, DueAt = now.Date.AddDays(1).AddHours(18), Status = WorkTaskCode.New, CorrelationId = _currentActor.CorrelationId,
                    });
                    message = string.Format(ConstantHelper.Message.TrayAssignDone, driver.FullName);
                }
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " AssignTrayPending: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }

            IResult<bool> Fail(string message)
            {
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return Result<bool>.Fail(message);
            }
        }
    }
}

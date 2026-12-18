using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// GH-2.5 (D-199 j – T10 phản hồi khách thử nghiệm): "Lập chuyến giống lần trước" theo ngày + ca cho khách có lịch xe cố định.
    /// <list type="bullet">
    /// <item>Nguồn: cùng thứ tuần trước nếu ngày đó có chuyến của ca, không có thì lần giao gần nhất cùng ca (≤ <see cref="CopyLookbackDays"/> ngày); người dùng chọn được ngày khác trong danh sách.</item>
    /// <item>Chép: xe, tài xế, nhóm điểm giao (theo điểm giao, không có điểm giao thì theo khách), thứ tự điểm, giờ xuất bến / về (cùng độ lệch so với ngày giao).</item>
    /// <item>Điểm lần trước không có đơn ngày giao → bỏ; điểm có đơn nhưng lần trước không có → Chưa gán chuyến; xe Bảo trì / Ngừng hoặc đã có chuyến cùng ca → báo, điểm để Chưa gán chuyến;
    /// tài xế không còn / trùng giờ → chuyến chưa có tài xế + báo. Một chuyến chỉ một ca (GH-1). Không bảng / cột mới.</item>
    /// </list>
    /// </summary>
    public partial class DeliveryRouteService
    {
        private const int CopyLookbackDays = 60;
        private static readonly string[] CopyDayNames = ["Chủ nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy"];

        private sealed class CopyRoute
        {
            public DeliveryRoute Source { get; init; } = null!;
            public Vehicle? Vehicle { get; set; }
            public string VehicleCode { get; set; } = string.Empty;
            public Guid? DriverId { get; set; }
            public string? DriverName { get; set; }
            public DateTime? PlannedStart { get; set; }
            public DateTime? PlannedEnd { get; set; }
            public List<(RouteItem Item, int Seq)> Items { get; } = [];
        }

        private sealed class CopyPlan
        {
            public DeliveryRouteCopyModel Model { get; init; } = null!;
            public Shift Shift { get; init; } = null!;
            public List<CopyRoute> Routes { get; } = [];
            public string? Error { get; set; }
        }

        public async Task<IResult<DeliveryRouteCopyModel>> GetCopyPreview(DeliveryRouteCopyRequest request)
        {
            var replaceable = await ReplaceableAsync(request.DeliveryDate.Date, request.ShiftId);
            if (!request.ReplacePlanned || replaceable.Count == 0)
            {
                try
                {
                    var plan = await CopyPlanAsync(request);
                    plan.Model.ListReplaceableRouteNo = [.. replaceable.Select(r => r.RouteNo ?? r.Code ?? string.Empty)];
                    return plan.Error != null ? Result<DeliveryRouteCopyModel>.Fail(plan.Error) : Result<DeliveryRouteCopyModel>.Success(plan.Model, ConstantHelper.Message.GetAllSuccessfully);
                }
                catch (Exception ex)
                {
                    Log.Error(string.Concat("[", GetType().Name, "]", " GetCopyPreview: ", ex.ToString()));
                    throw;
                }
            }
            // Xem trước khi thay: xóa thử chuyến thay được sau một SAVEPOINT → dựng kế hoạch → quay về savepoint (không ghi – kể cả khi đang chạy trong transaction bên ngoài).
            using var tran = await _unitOfWork.OpenTransaction();
            var dbTran = _unitOfWork.DbContext.Database.CurrentTransaction!;
            const string savepoint = "GH25_COPY_PREVIEW";
            try
            {
                _currentActor.RequireActor();
                await dbTran.CreateSavepointAsync(savepoint);
                string? error = await RemoveReplaceableAsync(replaceable);
                var plan = error == null ? await CopyPlanAsync(request) : null;
                await dbTran.RollbackToSavepointAsync(savepoint);
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                if (plan == null)
                {
                    return Result<DeliveryRouteCopyModel>.Fail(error!);
                }
                plan.Model.ListReplaceableRouteNo = [.. replaceable.Select(r => r.RouteNo ?? r.Code ?? string.Empty)];
                plan.Model.Replaced = true;
                return plan.Error != null ? Result<DeliveryRouteCopyModel>.Fail(plan.Error) : Result<DeliveryRouteCopyModel>.Success(plan.Model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCopyPreview: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }
        }

        /// <summary>
        /// Chuyến thay được của ngày + ca: Kế hoạch, mọi đơn giao thuộc ca, chưa có sự kiện giao, chưa xếp hàng (DeliveryLoading) – vd chuyến tự lập theo khu vực sau chốt đơn.
        /// PROPOSED – BA/PO CONFIRM: điều phối (quyền Thêm log-route) thay chuyến kế hoạch bằng lịch xe cố định mà không cần quyền Xóa.
        /// </summary>
        private async Task<List<DeliveryRoute>> ReplaceableAsync(DateTime date, Guid shiftId)
        {
            var db = _unitOfWork.DbContext;
            DateTime next = date.AddDays(1);
            var routes = await db.DeliveryRoute.AsNoTracking()
                .Where(r => !r.IsDeleted && r.Status == DeliveryRouteStatus.Planned && r.DeliveryDate >= date && r.DeliveryDate < next).ToListAsync();
            var ids = routes.Select(r => r.Id).ToList();
            var dos = await db.DeliveryOrder.AsNoTracking().Where(d => !d.IsDeleted && d.DeliveryRouteId != null && ids.Contains(d.DeliveryRouteId.Value))
                .Select(d => new { RouteId = d.DeliveryRouteId!.Value, d.ShiftId }).ToListAsync();
            var withEvents = await db.DeliveryEvent.AsNoTracking().Where(e => !e.IsDeleted && ids.Contains(e.DeliveryRouteId))
                .Select(e => e.DeliveryRouteId).Distinct().ToListAsync();
            var loaded = await db.DeliveryLoading.AsNoTracking().Where(l => !l.IsDeleted && ids.Contains(l.DeliveryRouteId)).Select(l => l.DeliveryRouteId).Distinct().ToListAsync();
            return [.. routes.Where(r => dos.Any(d => d.RouteId == r.Id) && dos.Where(d => d.RouteId == r.Id).All(d => d.ShiftId == shiftId)
                && !withEvents.Contains(r.Id) && !loaded.Contains(r.Id)).OrderBy(r => r.RouteNo)];
        }

        /// <summary>Xóa mềm các chuyến thay được (cùng cách Xóa chuyến: điểm dừng + đơn giao, đơn hàng trở lại chờ xếp) trong transaction đang mở. Lỗi → thông báo.</summary>
        private async Task<string?> RemoveReplaceableAsync(List<DeliveryRoute> routes)
        {
            foreach (var r in routes)
            {
                string error = await Delete(r.Id, ConstantHelper.TypeSave.Delete);
                if (error.Length != 0)
                {
                    return (r.RouteNo ?? r.Code) + ": " + error;
                }
            }
            return null;
        }

        public async Task<IResult<DeliveryRouteCopyModel>> CreateFromPrevious(DeliveryRouteCopyRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                var replaceable = request.ReplacePlanned ? await ReplaceableAsync(request.DeliveryDate.Date, request.ShiftId) : [];
                if (await RemoveReplaceableAsync(replaceable) is { } removeError)
                {
                    return Fail(removeError);
                }
                var plan = await CopyPlanAsync(request);
                if (plan.Error != null)
                {
                    return Fail(plan.Error);
                }
                var model = plan.Model;
                model.ListReplaceableRouteNo = [.. replaceable.Select(r => r.RouteNo ?? r.Code ?? string.Empty)];
                model.Replaced = replaceable.Count != 0;
                if (plan.Routes.Count == 0)
                {
                    return Fail(string.Format(ConstantHelper.Message.RouteCopyNothing, model.ShiftName, ProductionRules.Day(model.DeliveryDate)));
                }
                var warnings = new List<string>();
                foreach (var r in plan.Routes)
                {
                    var seq = r.Items.ToDictionary(x => x.Item, x => x.Seq);
                    var route = await BuildRouteAsync(model.DeliveryDate, r.Vehicle!, r.VehicleCode, r.DriverId, plan.Shift, [.. r.Items.Select(x => x.Item)],
                        r.PlannedStart, r.PlannedEnd, null, $"Chép từ chuyến {r.Source.RouteNo} ngày {ProductionRules.Day(r.Source.DeliveryDate)}", warnings,
                        i => seq.GetValueOrDefault(i, int.MaxValue));
                    model.ListCreatedRouteNo.Add(route.RouteNo ?? route.Code ?? string.Empty);
                }
                _unitOfWork.CommitTransaction();
                model.ListWarning = [.. model.ListWarning.Concat(warnings).Distinct()];
                return Result<DeliveryRouteCopyModel>.Success(model, ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateFromPrevious: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }

            IResult<DeliveryRouteCopyModel> Fail(string message)
            {
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return Result<DeliveryRouteCopyModel>.Fail(message);
            }
        }

        /// <summary>Dựng kế hoạch chép (chỉ đọc): nguồn, chuyến sẽ lập, điểm chưa gán, cảnh báo.</summary>
        private async Task<CopyPlan> CopyPlanAsync(DeliveryRouteCopyRequest request)
        {
            var db = _unitOfWork.DbContext;
            DateTime date = request.DeliveryDate.Date;
            var shift = await db.Shift.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.ShiftId && !s.IsDeleted);
            var model = new DeliveryRouteCopyModel { DeliveryDate = date, ShiftId = request.ShiftId, ShiftName = shift?.Name ?? shift?.Code };
            if (shift == null)
            {
                return new CopyPlan { Model = model, Error = ConstantHelper.Message.ShiftNotFound };
            }
            var plan = new CopyPlan { Model = model, Shift = shift };
            string shiftName = model.ShiftName ?? string.Empty;

            // Ngày có chuyến của ca trước ngày giao (ca của chuyến = ca của đơn giao trên chuyến).
            DateTime since = date.AddDays(-CopyLookbackDays);
            var history = await (from d in db.DeliveryOrder.AsNoTracking()
                                 join r in db.DeliveryRoute.AsNoTracking() on d.DeliveryRouteId equals r.Id
                                 where !d.IsDeleted && !r.IsDeleted && d.ShiftId == shift.Id && r.DeliveryDate >= since && r.DeliveryDate < date
                                 select new { r.Id, r.DeliveryDate }).Distinct().ToListAsync();
            var days = history.GroupBy(h => h.DeliveryDate.Date).ToDictionary(g => g.Key, g => g.Count());
            DateTime weekAgo = date.AddDays(-7);
            DateTime? latest = days.Count == 0 ? null : days.Keys.Max();
            if (days.ContainsKey(weekAgo))
            {
                model.ListSource.Add(new DeliveryRouteCopySourceModel { Date = weekAgo, RouteCount = days[weekAgo], Label = $"{DayLabel(weekAgo)} – {shiftName.ToLower(CultureInfo.CurrentCulture)} (cùng thứ tuần trước)" });
            }
            if (latest is { } last && last != weekAgo)
            {
                model.ListSource.Add(new DeliveryRouteCopySourceModel { Date = last, RouteCount = days[last], Label = $"{DayLabel(last)} – {shiftName.ToLower(CultureInfo.CurrentCulture)} (gần nhất)" });
            }
            DateTime? source = request.SourceDate?.Date ?? model.ListSource.FirstOrDefault()?.Date;
            if (source == null)
            {
                plan.Error = string.Format(ConstantHelper.Message.RouteCopyNoSource, ProductionRules.Day(date), shiftName.ToLower(CultureInfo.CurrentCulture));
                return plan;
            }
            if (!days.ContainsKey(source.Value))
            {
                plan.Error = string.Format(ConstantHelper.Message.RouteCopySourceInvalid, ProductionRules.Day(source.Value), shiftName.ToLower(CultureInfo.CurrentCulture));
                return plan;
            }
            if (!model.ListSource.Any(s => s.Date == source.Value))
            {
                model.ListSource.Add(new DeliveryRouteCopySourceModel { Date = source.Value, RouteCount = days[source.Value], Label = $"{DayLabel(source.Value)} – {shiftName.ToLower(CultureInfo.CurrentCulture)}" });
            }
            model.SourceDate = source;
            model.SourceLabel = model.ListSource.First(s => s.Date == source.Value).Label;

            // Chuyến + điểm dừng của lần trước (theo thứ tự).
            var routeIds = history.Where(h => h.DeliveryDate.Date == source.Value).Select(h => h.Id).Distinct().ToList();
            var sources = await db.DeliveryRoute.AsNoTracking().Where(r => routeIds.Contains(r.Id))
                .OrderBy(r => r.PlannedStart).ThenBy(r => r.RouteNo).ToListAsync();
            var stops = await db.DeliveryStop.AsNoTracking().Where(s => !s.IsDeleted && routeIds.Contains(s.DeliveryRouteId)).ToListAsync();
            var keyOf = new Dictionary<string, (Guid RouteId, int Seq)>();
            foreach (var s in stops.OrderBy(s => sources.FindIndex(r => r.Id == s.DeliveryRouteId)).ThenBy(s => s.SequenceNo))
            {
                string? key = StopKey(s.DeliveryLocationId, s.CustomerId);
                if (key != null)
                {
                    keyOf.TryAdd(key, (s.DeliveryRouteId, s.SequenceNo));
                }
            }

            // Hàng của ngày giao còn chưa gán chuyến (như Lập tự động).
            var items = (await CandidatesAsync(date, shift.Id)).Select(c => new RouteItem(c.Order, null, c.Quantity, c.Order.DeliveryLocationId, c.ShiftId ?? shift.Id)).ToList();
            items.AddRange((await UnassignedAsync(date, shift.Id)).Select(u => new RouteItem(u.Order, u.DeliveryOrder, u.Quantity,
                u.DeliveryOrder.CustomerDeliveryLocationId ?? u.DeliveryOrder.DeliveryLocationId, u.DeliveryOrder.ShiftId ?? shift.Id)));
            var locIds = items.Where(i => i.LocationId != null).Select(i => i.LocationId!.Value)
                .Concat(stops.Where(s => s.DeliveryLocationId != null).Select(s => s.DeliveryLocationId!.Value)).Distinct().ToList();
            var locations = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.Name);
            var custIds = items.Select(i => i.Order.CustomerId).Concat(stops.Where(s => s.CustomerId != null).Select(s => s.CustomerId!.Value)).Distinct().ToList();
            var customers = await db.Customer.AsNoTracking().Where(c => custIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.DisplayName ?? c.Name);
            string PointName(Guid? locationId, Guid? customerId)
            {
                string cust = customerId is { } c ? customers.GetValueOrDefault(c) ?? string.Empty : string.Empty;
                string loc = locationId is { } l ? locations.GetValueOrDefault(l) ?? string.Empty : string.Empty;
                // Tên điểm giao thường đã có tên khách ("SGC Cổ Loa - KM12") → không lặp tên khách.
                return loc.Length == 0 ? cust : cust.Length == 0 || loc.StartsWith(cust, StringComparison.CurrentCultureIgnoreCase) ? loc : cust + " – " + loc;
            }

            // Xe đã có chuyến cùng ca ở ngày giao → không lập thêm chuyến cho xe đó.
            DateTime next = date.AddDays(1);
            var taken = await (from r in db.DeliveryRoute.AsNoTracking()
                               join d in db.DeliveryOrder.AsNoTracking() on r.Id equals d.DeliveryRouteId
                               where !r.IsDeleted && !d.IsDeleted && r.DeliveryDate >= date && r.DeliveryDate < next && d.ShiftId == shift.Id
                               select new { r.VehicleId, r.RouteNo }).Distinct().ToListAsync();
            var driverIds = sources.Where(r => r.DriverId != null).Select(r => r.DriverId!.Value).Distinct().ToList();
            var drivers = await db.Employee.AsNoTracking().Where(e => driverIds.Contains(e.Id) && !e.IsDeleted).ToDictionaryAsync(e => e.Id, e => e.FullName);

            var byRoute = sources.ToDictionary(r => r.Id, r => new CopyRoute { Source = r });
            var matchedKeys = new HashSet<string>();
            foreach (var item in items)
            {
                string? key = StopKey(item.LocationId, item.Order.CustomerId);
                if (key != null && keyOf.TryGetValue(key, out var hit))
                {
                    byRoute[hit.RouteId].Items.Add((item, hit.Seq));
                    matchedKeys.Add(key);
                }
                else
                {
                    model.ListUnassigned.Add(new DeliveryRouteCopyPointModel { Name = PointName(item.LocationId, item.Order.CustomerId), MealQuantity = item.Quantity, Reason = "điểm mới – lần trước không có" });
                }
            }
            // Điểm đã có chuyến cùng ca ở ngày giao → không phải "không có đơn".
            var routedKeys = (await db.DeliveryOrder.AsNoTracking()
                    .Where(d => !d.IsDeleted && d.DeliveryRouteId != null && d.ShiftId == shift.Id && d.DeliveryDate >= date && d.DeliveryDate < date.AddDays(1))
                    .Select(d => new { Loc = d.CustomerDeliveryLocationId ?? d.DeliveryLocationId, d.CustomerId }).ToListAsync())
                .Select(d => StopKey(d.Loc, d.CustomerId)).Where(k => k != null).ToHashSet();
            model.RoutedStopCount = keyOf.Keys.Count(k => !matchedKeys.Contains(k) && routedKeys.Contains(k));
            model.SkippedStopCount = keyOf.Keys.Count(k => !matchedKeys.Contains(k) && !routedKeys.Contains(k));

            foreach (var r in byRoute.Values.Where(r => r.Items.Count != 0))
            {
                string srcNo = r.Source.RouteNo ?? r.Source.Code ?? string.Empty;
                var (vehicle, code, error) = await VehicleAsync(r.Source.VehicleId ?? Guid.Empty, null);
                var takenBy = taken.FirstOrDefault(t => t.VehicleId == r.Source.VehicleId);
                if (vehicle == null || takenBy != null)
                {
                    model.ListWarning.Add(vehicle == null
                        ? string.Format(ConstantHelper.Message.RouteCopyVehicleBlocked, code.Length == 0 ? "?" : code, srcNo, error, r.Items.Count)
                        : string.Format(ConstantHelper.Message.RouteCopyVehicleTaken, code, takenBy!.RouteNo, srcNo));
                    model.ListUnassigned.AddRange(r.Items.Select(x => new DeliveryRouteCopyPointModel
                    {
                        Name = PointName(x.Item.LocationId, x.Item.Order.CustomerId), MealQuantity = x.Item.Quantity, Reason = "xe " + code + " lần trước không chạy được",
                    }));
                    continue;
                }
                r.Vehicle = vehicle;
                r.VehicleCode = code;
                TimeSpan? Offset(DateTime? t) => t is { } v ? v - r.Source.DeliveryDate.Date : null;
                r.PlannedStart = Offset(r.Source.PlannedStart) is { } s ? date + s : null;
                r.PlannedEnd = Offset(r.Source.PlannedEnd) is { } e ? date + e : null;
                if (r.Source.DriverId is { } drv)
                {
                    bool gone = !drivers.ContainsKey(drv) || await DriverOverlapAsync(drv, date, r.PlannedStart, r.PlannedEnd, null) != null
                        || plan.Routes.Any(o => o.DriverId == drv && o.PlannedStart != null && o.PlannedEnd != null && r.PlannedStart != null && r.PlannedEnd != null
                            && o.PlannedStart < r.PlannedEnd && r.PlannedStart < o.PlannedEnd);
                    if (gone)
                    {
                        model.ListWarning.Add(string.Format(ConstantHelper.Message.RouteCopyDriverGone, srcNo));
                    }
                    else
                    {
                        r.DriverId = drv;
                        r.DriverName = drivers[drv];
                    }
                }
                var ordered = r.Items.OrderBy(x => x.Seq).ToList();
                r.Items.Clear();
                r.Items.AddRange(ordered);
                plan.Routes.Add(r);
                model.ListRoute.Add(new DeliveryRouteCopyRouteModel
                {
                    SourceRouteNo = srcNo, VehicleId = vehicle.Id, VehicleCode = code, DriverName = r.DriverName, PlannedStart = r.PlannedStart,
                    MealQuantity = ordered.Sum(x => x.Item.Quantity), ListStop = [.. ordered.Select(x => PointName(x.Item.LocationId, x.Item.Order.CustomerId))],
                });
            }
            return plan;
        }

        /// <summary>Khóa khớp điểm giữa 2 lần giao: điểm giao; không có điểm giao thì theo khách.</summary>
        private static string? StopKey(Guid? locationId, Guid? customerId)
            => locationId is { } l && l != Guid.Empty ? "L" + l.ToString("N") : customerId is { } c && c != Guid.Empty ? "C" + c.ToString("N") : null;

        private static string DayLabel(DateTime d) => $"{CopyDayNames[(int)d.DayOfWeek]} {d:dd/MM}";
    }
}

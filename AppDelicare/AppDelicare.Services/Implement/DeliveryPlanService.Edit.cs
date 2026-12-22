using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Globalization;

namespace AppDelicare.Services.Implement
{
    public partial class DeliveryPlanService
    {
        /// <summary>
        /// Khung chung cho mọi lệnh sửa kế hoạch: 1 transaction, kế hoạch đang chờ duyệt thì phải Rút lại trước (bản đã gửi duyệt không đổi);
        /// sửa sau công bố → "chưa áp dụng" (OPS-LOG chọn Áp dụng luôn = Công bố, hoặc Gửi duyệt lại – D-213 b); sửa bản đã duyệt / bị trả lại → về Nháp.
        /// </summary>
        private async Task<IResult<DeliveryPlanDetailModel>> EditAsync(Guid planId, string action, Func<PlanData, Task<string?>> body, Func<string> okMessage)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                var d = await LoadAsync(planId, tracking: true);
                if (d == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                if (d.Plan.Status == DeliveryPlanStatus.Pending)
                {
                    _unitOfWork.RollbackTransaction();
                    return Fail(ConstantHelper.Message.PlanPendingLocked);
                }
                string? error = await body(d);
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    _unitOfWork.DbContext.ChangeTracker.Clear();
                    return Fail(error);
                }
                Touch(d.Plan);
                await _unitOfWork.DeliveryPlanRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return await DetailAsync(planId, okMessage());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ", action, ": ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return Fail(ConstantHelper.Message.InternalServer);
            }
        }

        private void Touch(DeliveryPlan plan)
        {
            if (plan.PublishedAt != null)
            {
                plan.Status = DeliveryPlanStatus.Published;
                plan.HasUnapplied = true;
            }
            else if (plan.Status is DeliveryPlanStatus.Approved or DeliveryPlanStatus.Returned)
            {
                plan.Status = DeliveryPlanStatus.Draft;
            }
            _unitOfWork.DeliveryPlanRepository.Update(plan);
        }

        private static bool InWeek(PlanData d, DateTime date) => date.Date >= d.Plan.WeekStart && date.Date < d.Plan.WeekStart.AddDays(7);

        public Task<IResult<DeliveryPlanDetailModel>> SaveTrip(DeliveryPlanTripSaveRequest request)
        {
            string message = ConstantHelper.Message.PlanSaved;
            return EditAsync(request.PlanId, nameof(SaveTrip), async d =>
            {
                TimeSpan? depart = null;
                if (DeliveryRules.Clean(request.DepartTime) is { } dt)
                {
                    if (!TimeSpan.TryParseExact(dt, ["hh\\:mm", "h\\:mm"], CultureInfo.InvariantCulture, out var ts))
                    {
                        return ConstantHelper.Message.PlanDepartInvalid;
                    }
                    depart = ts;
                }
                Guid? vehicleId = request.VehicleId;
                if (vehicleId == null && DeliveryRules.Clean(request.ExternalVehicleName) is { } ext)
                {
                    if (request.ExternalCapacityMeals is not > 0)
                    {
                        return ConstantHelper.Message.PlanExternalCapacity;
                    }
                    var v = new Vehicle
                    {
                        Id = Guid.NewGuid(),
                        Code = await _documentNumberService.NextCodeAsync(DocumentKind.Vehicle),
                        LicensePlate = ext.Length > 50 ? ext[..50] : ext,
                        VehicleType = DeliveryPlanStatus.ExternalVehicleType,
                        // GAP-GV-03: Capacity = kg; nhập theo suất → quy kg khi có cấu hình kg / suất, chưa cấu hình thì lưu đúng số suất (MealCapacity trả lại số này).
                        Capacity = _rules.DeliveryKgPerMeal > 0 ? request.ExternalCapacityMeals * _rules.DeliveryKgPerMeal : request.ExternalCapacityMeals,
                        Status = "Active",
                        Note = $"Xe ngoài thuê cho kế hoạch giao vận tuần {d.Plan.WeekStart:dd/MM/yyyy}",
                    };
                    _unitOfWork.VehicleRepository.Add(v);
                    d.Vehicles[v.Id] = v;
                    vehicleId = v.Id;
                }
                if (vehicleId is { } vid && !d.Vehicles.ContainsKey(vid))
                {
                    var v = await _unitOfWork.DbContext.Vehicle.AsNoTracking().FirstOrDefaultAsync(x => x.Id == vid && !x.IsDeleted);
                    if (v == null)
                    {
                        return ConstantHelper.Message.RecordNotFoundMessage;
                    }
                    d.Vehicles[vid] = v;
                }
                string? extDriver = DeliveryRules.Clean(request.ExternalDriverName);
                if (request.TripId is { } tid)
                {
                    var t = d.Trips.FirstOrDefault(x => x.Id == tid);
                    if (t == null)
                    {
                        return ConstantHelper.Message.RecordNotFoundMessage;
                    }
                    t.VehicleId = vehicleId;
                    t.DriverEmployeeId = request.DriverEmployeeId;
                    t.ExternalDriverName = request.DriverEmployeeId == null ? extDriver : null;
                    t.DepartTime = depart ?? t.DepartTime;
                    t.LoopNo = request.LoopNo is > 0 ? request.LoopNo.Value : t.LoopNo;
                    _unitOfWork.DeliveryPlanTripRepository.Update(t);
                    if (t.DeliveryRouteId != null)
                    {
                        message = ConstantHelper.Message.PlanSavedRouteMade;
                    }
                    return null;
                }
                if (!InWeek(d, request.Date))
                {
                    return ConstantHelper.Message.PlanTripOutsideWeek;
                }
                var cell = new CellKey(request.Date.Date, request.ShiftId);
                Guid? driver = request.DriverEmployeeId ?? (extDriver == null && vehicleId is { } v2 ? d.Vehicles.GetValueOrDefault(v2)?.DefaultDriverEmployeeId : null);
                int loop = request.LoopNo is > 0 ? request.LoopNo.Value
                    : vehicleId == null ? 1 : d.Trips.Where(x => x.DeliveryDate == cell.Date && x.ShiftId == cell.ShiftId && x.VehicleId == vehicleId).Select(x => x.LoopNo).DefaultIfEmpty(0).Max() + 1;
                AddTrip(d, cell, vehicleId, driver, null, loop, depart, driver == null ? extDriver : null);
                return null;
            }, () => message);
        }

        public async Task<IResult<DeliveryPlanDetailModel>> DeleteTrip(Guid id)
        {
            var planId = await _unitOfWork.DbContext.DeliveryPlanTrip.AsNoTracking().Where(t => t.Id == id && !t.IsDeleted).Select(t => (Guid?)t.DeliveryPlanId).FirstOrDefaultAsync();
            if (planId == null)
            {
                return Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            return await EditAsync(planId.Value, nameof(DeleteTrip), d =>
            {
                RemoveTrip(d, d.Trips.First(t => t.Id == id));
                return Task.FromResult<string?>(null);
            }, () => ConstantHelper.Message.PlanTripDeleted);
        }

        public Task<IResult<DeliveryPlanDetailModel>> MoveStop(DeliveryPlanMoveRequest request)
        {
            int extra = 0;
            return EditAsync(request.PlanId, nameof(MoveStop), d =>
            {
                var cell = new CellKey(request.Date.Date, request.ShiftId);
                var cellTrips = d.Trips.Where(t => t.DeliveryDate == cell.Date && t.ShiftId == cell.ShiftId).ToList();
                var current = d.Stops.FirstOrDefault(s => s.DeliveryLocationId == request.LocationId && cellTrips.Any(t => t.Id == s.DeliveryPlanTripId));
                DeliveryPlanTrip? target = null;
                if (request.ToTripId is { } to)
                {
                    target = cellTrips.FirstOrDefault(t => t.Id == to);
                    if (target == null)
                    {
                        return Task.FromResult<string?>(ConstantHelper.Message.PlanTripOutsideCell);
                    }
                }
                if (current != null && current.DeliveryPlanTripId == target?.Id)
                {
                    return Task.FromResult<string?>(null);
                }
                decimal meals = Need(d, cell, request.LocationId) is > 0 and var n ? n : current?.PlannedMealQty ?? 0;
                if (current != null)
                {
                    RemoveStop(d, current);
                }
                if (target != null)
                {
                    AddStop(d, target, request.LocationId, meals);
                }
                if (request.AllWeek && target != null)
                {
                    for (int i = 0; i < 7; i++)
                    {
                        var other = new CellKey(d.Plan.WeekStart.AddDays(i), cell.ShiftId);
                        decimal need = Need(d, other, request.LocationId);
                        var trips = d.Trips.Where(t => t.DeliveryDate == other.Date && t.ShiftId == other.ShiftId).ToList();
                        if (other.Date == cell.Date || need <= 0 || d.Stops.Any(s => s.DeliveryLocationId == request.LocationId && trips.Any(t => t.Id == s.DeliveryPlanTripId)))
                        {
                            continue;
                        }
                        var same = trips.FirstOrDefault(t => t.VehicleId != null && t.VehicleId == target.VehicleId && t.LoopNo == target.LoopNo)
                            ?? (target.DeliveryTemplateId is { } tpl ? trips.FirstOrDefault(t => t.DeliveryTemplateId == tpl) : null)
                            ?? Nearest(d, trips, request.LocationId)?.Trip;
                        if (same != null)
                        {
                            AddStop(d, same, request.LocationId, need);
                            extra++;
                        }
                    }
                }
                return Task.FromResult<string?>(null);
            }, () => extra > 0 ? string.Format(ConstantHelper.Message.PlanMovedWeek, extra) : ConstantHelper.Message.PlanSaved);
        }

        public async Task<IResult<DeliveryPlanDetailModel>> OrderStops(DeliveryPlanOrderRequest request)
        {
            var planId = await _unitOfWork.DbContext.DeliveryPlanTrip.AsNoTracking().Where(t => t.Id == request.TripId && !t.IsDeleted).Select(t => (Guid?)t.DeliveryPlanId).FirstOrDefaultAsync();
            if (planId == null)
            {
                return Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            return await EditAsync(planId.Value, nameof(OrderStops), d =>
            {
                var stops = d.Stops.Where(s => s.DeliveryPlanTripId == request.TripId).OrderBy(s => s.SequenceNo).ToList();
                List<DeliveryPlanStop> ordered;
                if (request.Auto)
                {
                    ordered = RouteOrder(d, stops);
                }
                else
                {
                    var pos = request.ListLocationId.Select((l, i) => (l, i)).GroupBy(x => x.l).ToDictionary(g => g.Key, g => g.First().i);
                    ordered = [.. stops.OrderBy(s => pos.TryGetValue(s.DeliveryLocationId, out int i) ? i : int.MaxValue).ThenBy(s => s.SequenceNo)];
                }
                for (int i = 0; i < ordered.Count; i++)
                {
                    ordered[i].SequenceNo = i + 1;
                    _unitOfWork.DeliveryPlanStopRepository.Update(ordered[i]);
                }
                return Task.FromResult<string?>(null);
            }, () => ConstantHelper.Message.PlanSaved);
        }

        /// <summary>GV-3.1: sắp theo đường đi – láng giềng gần nhất từ bếp (đường chim bay); điểm thiếu tọa độ giữ thứ tự cũ, xếp cuối.</summary>
        private List<DeliveryPlanStop> RouteOrder(PlanData d, List<DeliveryPlanStop> stops)
        {
            var with = stops.Where(s => Point(d, s.DeliveryLocationId) != null).ToList();
            var result = new List<DeliveryPlanStop>();
            var cur = d.Kitchen ?? (with.Count > 0 ? Point(d, with[0].DeliveryLocationId)!.Value : default);
            while (with.Count > 0)
            {
                var next = with.OrderBy(s => { var p = Point(d, s.DeliveryLocationId)!.Value; return DeliveryRules.DistanceMeters(cur.Lat, cur.Lng, p.Lat, p.Lng); }).First();
                result.Add(next);
                with.Remove(next);
                cur = Point(d, next.DeliveryLocationId)!.Value;
            }
            result.AddRange(stops.Where(s => !result.Contains(s)));
            return result;
        }

        public Task<IResult<DeliveryPlanDetailModel>> CopyDay(DeliveryPlanCopyRequest request)
        {
            int days = 0;
            return EditAsync(request.PlanId, nameof(CopyDay), d =>
            {
                var from = new CellKey(request.FromDate.Date, request.ShiftId);
                var source = d.Trips.Where(t => t.DeliveryDate == from.Date && t.ShiftId == from.ShiftId).OrderBy(t => t.DepartTime).ThenBy(t => t.LoopNo).ToList();
                if (source.Count == 0)
                {
                    return Task.FromResult<string?>(ConstantHelper.Message.PlanCopyEmpty);
                }
                var srcStops = d.Stops.Where(s => source.Any(t => t.Id == s.DeliveryPlanTripId)).ToList();
                foreach (var date in request.ListToDate.Select(x => x.Date).Distinct().Where(x => x != from.Date && InWeek(d, x)))
                {
                    var to = new CellKey(date, from.ShiftId);
                    foreach (var t in d.Trips.Where(t => t.DeliveryDate == to.Date && t.ShiftId == to.ShiftId && t.DeliveryRouteId == null).ToList())
                    {
                        RemoveTrip(d, t);
                    }
                    var placed = d.Stops.Where(s => d.Trips.Any(t => t.Id == s.DeliveryPlanTripId && t.DeliveryDate == to.Date && t.ShiftId == to.ShiftId)).Select(s => s.DeliveryLocationId).ToHashSet();
                    foreach (var st in source)
                    {
                        var nt = AddTrip(d, to, st.VehicleId, st.DriverEmployeeId, st.DeliveryTemplateId, st.LoopNo, st.DepartTime, st.ExternalDriverName);
                        foreach (var s in srcStops.Where(s => s.DeliveryPlanTripId == st.Id).OrderBy(s => s.SequenceNo))
                        {
                            decimal need = Need(d, to, s.DeliveryLocationId);
                            if (need > 0 && placed.Add(s.DeliveryLocationId))
                            {
                                AddStop(d, nt, s.DeliveryLocationId, need);
                            }
                        }
                    }
                    days++;
                }
                return Task.FromResult<string?>(days == 0 ? ConstantHelper.Message.PlanCopyNoDay : null);
            }, () => string.Format(ConstantHelper.Message.PlanCopied, days));
        }

        /// <summary>Lập lại 1 ô theo tuyến cố định (Apply = xếp luôn điểm ngoài tuyến vào xe gần nhất – GV-3.1); chuyến đã sinh chuyến thật giữ nguyên.</summary>
        public Task<IResult<DeliveryPlanDetailModel>> RebuildCell(DeliveryPlanCellRequest request)
            => EditAsync(request.PlanId, nameof(RebuildCell), d =>
            {
                BuildCellCore(d, new CellKey(request.Date.Date, request.ShiftId), request.Apply);
                return Task.FromResult<string?>(null);
            }, () => ConstantHelper.Message.PlanSaved);

        public Task<IResult<DeliveryPlanDetailModel>> SyncOrders(DeliveryPlanActionRequest request)
        {
            int changed = 0;
            return EditAsync(request.Id, nameof(SyncOrders), d =>
            {
                foreach (var s in d.Stops.ToList())
                {
                    var t = d.Trips.First(x => x.Id == s.DeliveryPlanTripId);
                    decimal need = Need(d, new CellKey(t.DeliveryDate, t.ShiftId), s.DeliveryLocationId);
                    if (need == s.PlannedMealQty)
                    {
                        continue;
                    }
                    if (need <= 0)
                    {
                        RemoveStop(d, s);
                    }
                    else
                    {
                        s.PlannedMealQty = need;
                        _unitOfWork.DeliveryPlanStopRepository.Update(s);
                    }
                    changed++;
                }
                return Task.FromResult<string?>(changed == 0 ? ConstantHelper.Message.PlanSyncNothing : null);
            }, () => string.Format(ConstantHelper.Message.PlanSynced, changed));
        }

        // ───────────────────────────── GV-3.2 san tải ─────────────────────────────

        public async Task<IResult<DeliveryPlanBalanceModel>> GetBalance(Guid planId, DateTime date, Guid? shiftId)
        {
            var d = await LoadAsync(planId);
            if (d == null)
            {
                return Result<DeliveryPlanBalanceModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            return Result<DeliveryPlanBalanceModel>.Success(Balance(d, new CellKey(date.Date, shiftId)), ConstantHelper.Message.GetAllSuccessfully);
        }

        public Task<IResult<DeliveryPlanDetailModel>> ApplyBalance(DeliveryPlanCellRequest request)
        {
            int moved = 0;
            return EditAsync(request.PlanId, nameof(ApplyBalance), d =>
            {
                var b = Balance(d, new CellKey(request.Date.Date, request.ShiftId));
                if (!b.Possible)
                {
                    return Task.FromResult(b.Message);
                }
                foreach (var m in b.ListMove)
                {
                    var s = d.Stops.First(x => x.DeliveryPlanTripId == m.FromTripId && x.DeliveryLocationId == m.LocationId);
                    RemoveStop(d, s);
                    AddStop(d, d.Trips.First(t => t.Id == m.ToTripId), m.LocationId, s.PlannedMealQty);
                    moved++;
                }
                return Task.FromResult<string?>(null);
            }, () => moved == 0 ? ConstantHelper.Message.PlanBalanceOk : string.Format(ConstantHelper.Message.PlanBalanceApplied, moved));
        }

        /// <summary>
        /// GV-3.2: đề xuất chuyển ÍT điểm nhất (ưu tiên điểm gần xe nhận) để không chuyến nào của ô vượt sức chở. Tìm kiếm nhánh – cận: mỗi điểm giữ xe cũ (chi phí 0)
        /// hoặc sang xe khác (chi phí 1 + km/4); giới hạn 3 triệu bước. Chuyến không rõ sức chở coi như không giới hạn. Không có lời giải → báo cần thêm xe.
        /// </summary>
        private DeliveryPlanBalanceModel Balance(PlanData d, CellKey c)
        {
            var trips = d.Trips.Where(t => t.DeliveryDate == c.Date && t.ShiftId == c.ShiftId).OrderBy(t => t.DepartTime).ThenBy(t => t.LoopNo).ToList();
            var caps = trips.Select(t => Capacity(d, t) is { } x && x > 0 ? x : decimal.MaxValue).ToArray();
            var items = d.Stops.Where(s => trips.Any(t => t.Id == s.DeliveryPlanTripId)).OrderByDescending(s => s.PlannedMealQty)
                .Select(s => (Stop: s, Home: trips.FindIndex(t => t.Id == s.DeliveryPlanTripId))).ToList();
            var load = new decimal[trips.Count];
            foreach (var i in items)
            {
                load[i.Home] += i.Stop.PlannedMealQty;
            }
            if (!load.Where((l, k) => l > caps[k]).Any())
            {
                return new DeliveryPlanBalanceModel { Possible = true, Message = ConstantHelper.Message.PlanBalanceOk };
            }
            decimal total = load.Sum();
            if (caps.All(x => x != decimal.MaxValue) && total > caps.Sum())
            {
                return new DeliveryPlanBalanceModel { Possible = false, Message = string.Format(ConstantHelper.Message.PlanBalanceNeedVehicle, total, caps.Sum()) };
            }
            // chi phí chuyển điểm i sang chuyến k
            var cost = new double[items.Count, trips.Count];
            for (int i = 0; i < items.Count; i++)
            {
                for (int k = 0; k < trips.Count; k++)
                {
                    if (k == items[i].Home)
                    {
                        continue;
                    }
                    var others = d.Stops.Where(s => s.DeliveryPlanTripId == trips[k].Id).ToList();
                    double km = 2;
                    if (Point(d, items[i].Stop.DeliveryLocationId) is { } p)
                    {
                        var pts = others.Select(s => Point(d, s.DeliveryLocationId)).Where(x => x != null).Select(x => x!.Value).ToList();
                        if (pts.Count > 0)
                        {
                            km = pts.Min(x => DeliveryRules.DistanceMeters(p.Lat, p.Lng, x.Lat, x.Lng)) / 1000;
                        }
                    }
                    cost[i, k] = 1 + km / 4;
                }
            }
            var assign = items.Select(i => i.Home).ToArray();
            int[]? best = null;
            double bestCost = double.MaxValue;
            long steps = 0;
            var cur = new decimal[trips.Count];
            void Dfs(int i, double spent)
            {
                if (++steps > 3_000_000 || spent >= bestCost)
                {
                    return;
                }
                if (i == items.Count)
                {
                    bestCost = spent;
                    best = (int[])assign.Clone();
                    return;
                }
                // còn lại tối thiểu: tổng phần dư của các xe không thể nhận thêm → cận dưới đơn giản = 0
                var order = Enumerable.Range(0, trips.Count).OrderBy(k => k == items[i].Home ? -1 : cost[i, k]);
                foreach (int k in order)
                {
                    decimal q = items[i].Stop.PlannedMealQty;
                    if (cur[k] + q > caps[k])
                    {
                        continue;
                    }
                    cur[k] += q;
                    assign[i] = k;
                    Dfs(i + 1, spent + (k == items[i].Home ? 0 : cost[i, k]));
                    cur[k] -= q;
                }
                assign[i] = items[i].Home;
            }
            Dfs(0, 0);
            if (best == null)
            {
                return new DeliveryPlanBalanceModel { Possible = false, Message = ConstantHelper.Message.PlanBalanceNoSolution };
            }
            var model = new DeliveryPlanBalanceModel { Possible = true };
            for (int i = 0; i < items.Count; i++)
            {
                if (best[i] == items[i].Home)
                {
                    continue;
                }
                d.Locations.TryGetValue(items[i].Stop.DeliveryLocationId, out var l);
                var from = trips[items[i].Home];
                var to = trips[best[i]];
                model.ListMove.Add(new DeliveryPlanMoveModel
                {
                    LocationId = items[i].Stop.DeliveryLocationId,
                    LocationName = l?.Name ?? l?.Address,
                    Meals = items[i].Stop.PlannedMealQty,
                    FromTripId = from.Id,
                    FromVehicle = VehicleName(from.VehicleId is { } fv ? d.Vehicles.GetValueOrDefault(fv) : null),
                    ToTripId = to.Id,
                    ToVehicle = VehicleName(to.VehicleId is { } tv ? d.Vehicles.GetValueOrDefault(tv) : null),
                });
            }
            model.Message = string.Format(ConstantHelper.Message.PlanBalanceSuggest, model.ListMove.Count);
            return model;
        }
    }
}

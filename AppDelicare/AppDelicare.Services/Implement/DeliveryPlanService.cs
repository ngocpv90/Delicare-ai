using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// GV-2 (D-213 b, c, d, p3): kế hoạch giao vận tuần – 1 kế hoạch / tuần, chi tiết ngày × ca: chuyến (xe nhà / xe ngoài, tài xế, giờ xuất bến, vòng) → điểm giao
    /// (số suất theo đăng ký suất tuần = đơn của tuần, chưa cần chốt). Tuyến cố định là gốc; điểm ngoài tuyến được gợi ý xe gần nhất (GV-3.1).
    /// Cảnh báo (thiếu xe, quá tải, thiếu tài xế, xe bảo trì, tài xế nghỉ, trùng xe / tài xế, điểm chưa có xe) KHÔNG chặn (D-213 a, m, p3).
    /// Bảng: DeliveryPlan / DeliveryPlanTrip / DeliveryPlanStop / DeliveryTemplate / DeliveryTemplateStop (GAP-GV-01, anh duyệt 22/12).
    /// </summary>
    public partial class DeliveryPlanService(IUnitOfWork unitOfWork, IPermissionService permissions, IServiceProvider services, IClock clock,
        ICurrentActor currentActor, IOptions<BusinessRulesOptions> rules, IDocumentNumberService documentNumberService) : IDeliveryPlanService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IPermissionService _permissions = permissions;
        private readonly IServiceProvider _services = services;
        private readonly IClock _clock = clock;
        private readonly ICurrentActor _currentActor = currentActor;
        private readonly BusinessRulesOptions _rules = rules.Value;
        private readonly IDocumentNumberService _documentNumberService = documentNumberService;

        /// <summary>Khóa ô ngày × ca.</summary>
        private readonly record struct CellKey(DateTime Date, Guid? ShiftId);

        /// <summary>Dữ liệu đọc 1 lần cho 1 kế hoạch (tuần).</summary>
        private sealed class PlanData
        {
            public DeliveryPlan Plan = null!;
            public List<DeliveryPlanTrip> Trips = [];
            public List<DeliveryPlanStop> Stops = [];
            /// <summary>Suất đăng ký: (ngày, ca, điểm giao) → suất.</summary>
            public Dictionary<(DateTime Date, Guid? ShiftId, Guid LocationId), decimal> Registered = [];
            public Dictionary<Guid, CustomerDeliveryLocation> Locations = [];
            public Dictionary<Guid, string?> Customers = [];
            public Dictionary<Guid, Vehicle> Vehicles = [];
            public Dictionary<Guid, string?> Drivers = [];
            public List<Shift> Shifts = [];
            public List<DeliveryTemplate> Templates = [];
            public List<DeliveryTemplateStop> TemplateStops = [];
            public (decimal Lat, decimal Lng)? Kitchen;
            /// <summary>Đơn nghỉ đã duyệt của tài xế trong tuần: tài xế → các khoảng ngày.</summary>
            public Dictionary<Guid, List<(DateTime From, DateTime To)>> Leaves = [];
        }

        private static IResult<DeliveryPlanDetailModel> Fail(string message) => Result<DeliveryPlanDetailModel>.Fail(message);

        // ───────────────────────────── đọc ─────────────────────────────

        /// <summary>Danh sách tuần: 2 tuần trước → 5 tuần tới (mặc định quanh hôm nay), mỗi tuần 1 dòng (chưa lập = "Chưa lập").</summary>
        public async Task<IResults<DeliveryPlanWeekModel>> GetWeeks(DateTime? from)
        {
            var db = _unitOfWork.DbContext;
            DateTime thisWeek = DeliveryPlanStatus.WeekOf(_clock.Today);
            DateTime start = from is { } f ? DeliveryPlanStatus.WeekOf(f) : thisWeek.AddDays(-14);
            DateTime end = start.AddDays(7 * 8);
            var plans = await db.DeliveryPlan.AsNoTracking().Where(p => !p.IsDeleted && p.WeekStart >= start && p.WeekStart < end).ToListAsync();
            var planIds = plans.Select(p => p.Id).ToList();
            var trips = await db.DeliveryPlanTrip.AsNoTracking().Where(t => !t.IsDeleted && planIds.Contains(t.DeliveryPlanId)).ToListAsync();
            var tripIds = trips.Select(t => t.Id).ToList();
            var stops = await db.DeliveryPlanStop.AsNoTracking().Where(s => !s.IsDeleted && tripIds.Contains(s.DeliveryPlanTripId)).ToListAsync();
            var vehicleIds = trips.Where(t => t.VehicleId != null).Select(t => t.VehicleId!.Value).Distinct().ToList();
            var vehicles = await db.Vehicle.AsNoTracking().Where(v => vehicleIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id);
            var creators = plans.Where(p => p.CreatedBy != null).Select(p => p.CreatedBy!.Value).Distinct().ToList();
            var names = await UserNamesAsync(creators);
            var orders = await db.Order.AsNoTracking().Where(o => !o.IsDeleted && o.Status != OrderStatus.Cancelled && o.DeliveryLocationId != null && o.MealDate >= start && o.MealDate < end)
                .Select(o => new { o.Id, o.MealDate, o.CustomerId, o.DeliveryLocationId, o.TotalQuantity }).ToListAsync();
            var orderIds = orders.Where(o => o.TotalQuantity is not > 0).Select(o => o.Id).ToList();
            var lineSums = (await db.OrderLine.AsNoTracking().Where(l => !l.IsDeleted && orderIds.Contains(l.OrderId)).Select(l => new { l.OrderId, l.Quantity }).ToListAsync())
                .GroupBy(l => l.OrderId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
            var list = new List<DeliveryPlanWeekModel>();
            for (DateTime w = start; w < end; w = w.AddDays(7))
            {
                var p = plans.FirstOrDefault(x => x.WeekStart == w);
                var wo = orders.Where(o => o.MealDate >= w && o.MealDate < w.AddDays(7)).ToList();
                var row = new DeliveryPlanWeekModel
                {
                    WeekStart = w,
                    WeekEnd = w.AddDays(6),
                    IsPast = w < thisWeek,
                    RegisteredPoints = wo.Select(o => o.DeliveryLocationId).Distinct().Count(),
                    RegisteredCustomers = wo.Select(o => o.CustomerId).Distinct().Count(),
                    RegisteredMeals = wo.Sum(o => o.TotalQuantity is > 0 ? o.TotalQuantity.Value : lineSums.GetValueOrDefault(o.Id)),
                    StatusName = DeliveryPlanStatus.Label(null),
                };
                if (p != null)
                {
                    var pt = trips.Where(t => t.DeliveryPlanId == p.Id).ToList();
                    var ids = pt.Select(t => t.Id).ToHashSet();
                    row.PlanId = p.Id;
                    row.Status = p.Status;
                    row.StatusName = DeliveryPlanStatus.Label(p.Status);
                    row.HasUnapplied = p.HasUnapplied;
                    row.TripCount = pt.Count;
                    row.Meals = stops.Where(s => ids.Contains(s.DeliveryPlanTripId)).Sum(s => s.PlannedMealQty);
                    row.HomeVehicles = pt.Where(t => t.VehicleId is { } v && vehicles.TryGetValue(v, out var x) && !IsExternal(x)).Select(t => t.VehicleId).Distinct().Count();
                    row.ExternalTrips = pt.Count(t => t.VehicleId is { } v && vehicles.TryGetValue(v, out var x) && IsExternal(x));
                    row.CreatedByName = p.CreatedBy is { } cb ? names.GetValueOrDefault(cb) : null;
                    row.WarningCount = pt.Count(t => t.VehicleId == null || (t.DriverEmployeeId == null && DeliveryRules.Clean(t.ExternalDriverName) == null));
                }
                list.Add(row);
            }
            return new Results<DeliveryPlanWeekModel>(list, list.Count) { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully };
        }

        public async Task<IResult<DeliveryPlanDetailModel>> GetDetail(Guid id)
        {
            var data = await LoadAsync(id);
            return data == null ? Fail(ConstantHelper.Message.RecordNotFoundMessage) : Result<DeliveryPlanDetailModel>.Success(await BuildDetailAsync(data), ConstantHelper.Message.GetAllSuccessfully);
        }

        private static bool IsExternal(Vehicle v) => string.Equals(v.VehicleType, DeliveryPlanStatus.ExternalVehicleType, StringComparison.OrdinalIgnoreCase);

        private static string VehicleName(Vehicle? v) => v == null ? "Chưa chọn xe" : (v.LicensePlate ?? v.Code ?? "Xe") + (IsExternal(v) ? " (xe ngoài)" : string.Empty);

        private async Task<Dictionary<Guid, string?>> UserNamesAsync(IReadOnlyCollection<Guid> userIds)
        {
            var db = _unitOfWork.DbContext;
            var users = await db.User.AsNoTracking().Where(u => userIds.Contains(u.Id)).Select(u => new { u.Id, u.UserName, u.PersonId }).ToListAsync();
            var personIds = users.Where(u => u.PersonId != null).Select(u => u.PersonId!.Value).ToList();
            var emps = await db.Employee.AsNoTracking().Where(e => e.PersonId != null && personIds.Contains(e.PersonId.Value)).Select(e => new { e.PersonId, e.FullName }).ToListAsync();
            return users.ToDictionary(u => u.Id, u => emps.FirstOrDefault(e => e.PersonId == u.PersonId)?.FullName ?? u.UserName);
        }

        /// <summary>Suất đăng ký của tuần theo (ngày, ca, điểm giao): đơn chưa hủy có điểm giao, dòng đơn theo ca (thiếu ca → ca mặc định), lệch tổng dồn vào ca lớn nhất.</summary>
        private async Task<Dictionary<(DateTime Date, Guid? ShiftId, Guid LocationId), decimal>> RegisteredAsync(DateTime week)
        {
            var db = _unitOfWork.DbContext;
            DateTime end = week.AddDays(7);
            var orders = await db.Order.AsNoTracking().Where(o => !o.IsDeleted && o.Status != OrderStatus.Cancelled && o.DeliveryLocationId != null && o.MealDate >= week && o.MealDate < end).ToListAsync();
            var orderIds = orders.Select(o => o.Id).ToList();
            var lines = await db.OrderLine.AsNoTracking().Where(l => !l.IsDeleted && orderIds.Contains(l.OrderId)).ToListAsync();
            Guid? fallback = await DeliveryRules.DefaultShiftIdAsync(db, _rules);
            var result = new Dictionary<(DateTime, Guid?, Guid), decimal>();
            foreach (var o in orders)
            {
                decimal total = DeliveryRules.OrderQuantity(o, lines);
                var byShift = lines.Where(l => l.OrderId == o.Id).GroupBy(l => l.ShiftId ?? fallback)
                    .Select(g => (ShiftId: g.Key, Quantity: g.Sum(l => l.Quantity))).OrderByDescending(g => g.Quantity).ToList();
                if (byShift.Count == 0)
                {
                    byShift.Add((fallback, total));
                }
                else if (byShift.Sum(g => g.Quantity) != total)
                {
                    byShift[0] = (byShift[0].ShiftId, Math.Max(0m, byShift[0].Quantity + total - byShift.Sum(g => g.Quantity)));
                }
                foreach (var g in byShift.Where(g => g.Quantity > 0))
                {
                    var key = (o.MealDate.Date, g.ShiftId, o.DeliveryLocationId!.Value);
                    result[key] = result.GetValueOrDefault(key) + g.Quantity;
                }
            }
            return result;
        }

        private async Task<PlanData?> LoadAsync(Guid planId, bool tracking = false)
        {
            var db = _unitOfWork.DbContext;
            var plan = tracking ? _unitOfWork.DeliveryPlanRepository.GetSingle(p => p.Id == planId && !p.IsDeleted)
                : await db.DeliveryPlan.AsNoTracking().FirstOrDefaultAsync(p => p.Id == planId && !p.IsDeleted);
            if (plan == null)
            {
                return null;
            }
            var data = new PlanData { Plan = plan };
            data.Trips = tracking ? [.. _unitOfWork.DeliveryPlanTripRepository.GetAll().Where(t => !t.IsDeleted && t.DeliveryPlanId == planId)]
                : await db.DeliveryPlanTrip.AsNoTracking().Where(t => !t.IsDeleted && t.DeliveryPlanId == planId).ToListAsync();
            var tripIds = data.Trips.Select(t => t.Id).ToList();
            data.Stops = tracking ? [.. _unitOfWork.DeliveryPlanStopRepository.GetAll().Where(s => !s.IsDeleted && tripIds.Contains(s.DeliveryPlanTripId))]
                : await db.DeliveryPlanStop.AsNoTracking().Where(s => !s.IsDeleted && tripIds.Contains(s.DeliveryPlanTripId)).ToListAsync();
            data.Registered = await RegisteredAsync(plan.WeekStart);
            data.Templates = await db.DeliveryTemplate.AsNoTracking().Where(t => !t.IsDeleted).ToListAsync();
            var templateIds = data.Templates.Select(t => t.Id).ToList();
            data.TemplateStops = await db.DeliveryTemplateStop.AsNoTracking().Where(s => !s.IsDeleted && templateIds.Contains(s.DeliveryTemplateId)).ToListAsync();
            var locIds = data.Registered.Keys.Select(k => k.LocationId).Concat(data.Stops.Select(s => s.DeliveryLocationId))
                .Concat(data.TemplateStops.Select(s => s.DeliveryLocationId)).Distinct().ToList();
            data.Locations = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id);
            var customerIds = data.Locations.Values.Select(l => l.CustomerId).Distinct().ToList();
            data.Customers = await db.Customer.AsNoTracking().Where(c => customerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
            await LoadFleetAsync(data);
            var shiftIds = data.Registered.Keys.Select(k => k.ShiftId).Concat(data.Trips.Select(t => t.ShiftId)).Concat(data.Templates.Select(t => t.ShiftId))
                .Where(s => s != null).Select(s => s!.Value).Distinct().ToList();
            data.Shifts = await db.Shift.AsNoTracking().Where(s => shiftIds.Contains(s.Id) || (!s.IsDeleted && s.Status == "Active")).OrderBy(s => s.StartTime).ToListAsync();
            var kitchen = await db.KitchenWorkstation.AsNoTracking().Where(k => !k.IsDeleted && k.Latitude != null && k.Longitude != null)
                .OrderBy(k => k.Code).Select(k => new { k.Latitude, k.Longitude }).FirstOrDefaultAsync();
            data.Kitchen = kitchen == null ? null : (kitchen.Latitude!.Value, kitchen.Longitude!.Value);
            DateTime from = plan.WeekStart, to = plan.WeekStart.AddDays(6);
            var driverIds = data.Trips.Where(t => t.DriverEmployeeId != null).Select(t => t.DriverEmployeeId!.Value).Distinct().ToList();
            data.Leaves = (await db.LeaveRequest.AsNoTracking().Where(l => !l.IsDeleted && l.RequestStatus == LeaveRequestStatus.Approved && driverIds.Contains(l.EmployeeId)
                    && l.FromDate <= to && l.ToDate >= from).Select(l => new { l.EmployeeId, l.FromDate, l.ToDate }).ToListAsync())
                .GroupBy(l => l.EmployeeId).ToDictionary(g => g.Key, g => g.Select(x => (x.FromDate.Date, x.ToDate.Date)).ToList());
            return data;
        }

        /// <summary>Xe: mọi xe đang dùng (xe nhà) + xe đã có trong kế hoạch (kể cả xe ngoài / xe ngừng); tài xế: nhân viên của các chuyến + tài xế mặc định.</summary>
        private async Task LoadFleetAsync(PlanData data)
        {
            var db = _unitOfWork.DbContext;
            var used = data.Trips.Where(t => t.VehicleId != null).Select(t => t.VehicleId!.Value).Concat(data.Templates.Where(t => t.DefaultVehicleId != null).Select(t => t.DefaultVehicleId!.Value)).ToList();
            data.Vehicles = await db.Vehicle.AsNoTracking()
                .Where(v => used.Contains(v.Id) || (!v.IsDeleted && v.VehicleType != DeliveryPlanStatus.ExternalVehicleType)).ToDictionaryAsync(v => v.Id);
            var empIds = data.Trips.Where(t => t.DriverEmployeeId != null).Select(t => t.DriverEmployeeId!.Value)
                .Concat(data.Vehicles.Values.Where(v => v.DefaultDriverEmployeeId != null).Select(v => v.DefaultDriverEmployeeId!.Value))
                .Concat(data.Templates.Where(t => t.DefaultDriverEmployeeId != null).Select(t => t.DefaultDriverEmployeeId!.Value)).Distinct().ToList();
            data.Drivers = await db.Employee.AsNoTracking().Where(e => empIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.FullName);
        }

        private static decimal Need(PlanData d, CellKey c, Guid locationId) => d.Registered.GetValueOrDefault((c.Date, c.ShiftId, locationId));

        private static IEnumerable<KeyValuePair<(DateTime Date, Guid? ShiftId, Guid LocationId), decimal>> CellNeeds(PlanData d, CellKey c)
            => d.Registered.Where(r => r.Key.Date == c.Date && r.Key.ShiftId == c.ShiftId && r.Value > 0);

        private string? ShiftName(PlanData d, Guid? shiftId) => shiftId is { } s ? d.Shifts.FirstOrDefault(x => x.Id == s)?.Name : "Không chia ca";

        private decimal? Capacity(PlanData d, DeliveryPlanTrip t) => t.VehicleId is { } v && d.Vehicles.TryGetValue(v, out var x) ? DeliveryRules.MealCapacity(x.Capacity, _rules) : null;

        private (decimal Lat, decimal Lng)? Point(PlanData d, Guid locationId)
            => d.Locations.TryGetValue(locationId, out var l) && l.Latitude is { } la && l.Longitude is { } lo ? (la, lo) : null;

        /// <summary>Quãng đường gợi ý (km, đường chim bay) bếp → các điểm theo thứ tự; null khi thiếu tọa độ.</summary>
        private decimal? Km(PlanData d, IReadOnlyList<Guid> locationIds)
        {
            if (locationIds.Count == 0)
            {
                return null;
            }
            var pts = locationIds.Select(l => Point(d, l)).ToList();
            if (pts.Any(p => p == null))
            {
                return null;
            }
            double m = 0;
            var prev = d.Kitchen ?? pts[0]!.Value;
            foreach (var p in pts)
            {
                m += DeliveryRules.DistanceMeters(prev.Lat, prev.Lng, p!.Value.Lat, p.Value.Lng);
                prev = p.Value;
            }
            return Math.Round((decimal)(m / 1000), 1);
        }

        /// <summary>GV-3.1: chuyến gần nhất của ô cho 1 điểm (khoảng cách tới điểm gần nhất của chuyến, hoặc tới bếp khi chuyến chưa có điểm); null khi điểm thiếu tọa độ.</summary>
        private (DeliveryPlanTrip Trip, decimal Km)? Nearest(PlanData d, IEnumerable<DeliveryPlanTrip> trips, Guid locationId)
        {
            if (Point(d, locationId) is not { } p)
            {
                return null;
            }
            (DeliveryPlanTrip, decimal)? best = null;
            foreach (var t in trips)
            {
                var pts = d.Stops.Where(s => s.DeliveryPlanTripId == t.Id).Select(s => Point(d, s.DeliveryLocationId)).Where(x => x != null).Select(x => x!.Value).ToList();
                if (pts.Count == 0 && d.Kitchen is { } k)
                {
                    pts.Add(k);
                }
                if (pts.Count == 0)
                {
                    continue;
                }
                decimal km = (decimal)(pts.Min(x => DeliveryRules.DistanceMeters(p.Lat, p.Lng, x.Lat, x.Lng)) / 1000);
                if (best == null || km < best.Value.Item2)
                {
                    best = (t, Math.Round(km, 1));
                }
            }
            return best;
        }

        private async Task<DeliveryPlanDetailModel> BuildDetailAsync(PlanData d)
        {
            var db = _unitOfWork.DbContext;
            var p = d.Plan;
            var actor = _currentActor.Actor;
            var perms = actor == null ? null : await _permissions.GetAsync(actor.UserId);
            var approvals = _services.GetRequiredService<IApprovalRequestService>();
            var pending = await db.ApprovalRequest.AsNoTracking().Where(a => !a.IsDeleted && a.BusinessType == DeliveryPlanStatus.BusinessType && a.BusinessId == p.Id)
                .OrderByDescending(a => a.RequestedAt).ToListAsync();
            var model = new DeliveryPlanDetailModel
            {
                Id = p.Id,
                WeekStart = p.WeekStart,
                WeekEnd = p.WeekStart.AddDays(6),
                Status = p.Status,
                StatusName = DeliveryPlanStatus.Label(p.Status),
                HasUnapplied = p.HasUnapplied,
                WasPublished = p.PublishedAt != null,
                Note = p.Note,
                KgPerMeal = _rules.DeliveryKgPerMeal,
                CanEdit = perms != null && _permissions.IsAllowed(perms, DeliveryPlanStatus.Screen, PermissionAction.Edit) && p.Status != DeliveryPlanStatus.Pending,
                ApprovalId = pending.FirstOrDefault(a => a.RequestStatus is ApprovalRequestService.Pending or ApprovalRequestService.InProgress)?.Id,
            };
            if (model.ApprovalId != null)
            {
                model.CanApprove = (await approvals.CanDecideAsync(DeliveryPlanStatus.BusinessType, p.Id)).Can;
            }
            var reqIds = pending.Select(a => a.Id).ToList();
            var decisions = await db.ApprovalDecision.AsNoTracking().Where(x => reqIds.Contains(x.ApprovalRequestId)).OrderBy(x => x.DecidedAt).ToListAsync();
            if (p.Status == DeliveryPlanStatus.Returned)
            {
                model.ReturnReason = decisions.LastOrDefault(x => x.DecisionCode == "REJECT")?.Comment;
            }
            // ca: ca có đăng ký / chuyến / tuyến cố định; không có gì → ca đang dùng
            var shiftIds = d.Registered.Keys.Select(k => k.ShiftId).Concat(d.Trips.Select(t => t.ShiftId)).Distinct().ToList();
            var shifts = d.Shifts.Where(s => shiftIds.Contains(s.Id)).ToList();
            if (shifts.Count == 0)
            {
                shifts = [.. d.Shifts.Where(s => !s.IsDeleted && s.Status == "Active")];
            }
            model.ListShift = [.. shifts.Select(s => new DeliveryPlanShiftModel { Id = s.Id, Name = s.Name, StartTime = s.StartTime })];
            if (shiftIds.Contains(null))
            {
                model.ListShift.Add(new DeliveryPlanShiftModel { Id = null, Name = ShiftName(d, null) });
            }
            for (int i = 0; i < 7; i++)
            {
                DateTime date = p.WeekStart.AddDays(i);
                var day = new DeliveryPlanDayModel { Date = date };
                foreach (var sh in model.ListShift)
                {
                    day.ListCell.Add(BuildCell(d, new CellKey(date, sh.Id), sh.Name));
                }
                model.ListDay.Add(day);
            }
            model.ListWarning = [.. model.ListDay.SelectMany(x => x.ListCell).SelectMany(c => c.ListWarning)];
            model.ListWarning.AddRange(DriverDuplicates(d));
            model.ListDiff = [.. model.ListDay.SelectMany(x => x.ListCell).SelectMany(c => c.ListTrip.SelectMany(t => t.ListStop.Where(s => s.CurrentMeals != s.PlannedMeals)
                .Select(s => new DeliveryPlanDiffModel { Date = c.Date, ShiftId = c.ShiftId, ShiftName = c.ShiftName, StopId = s.Id, LocationId = s.LocationId, LocationName = s.LocationName, PlannedMeals = s.PlannedMeals, CurrentMeals = s.CurrentMeals })))];
            model.TripCount = d.Trips.Count;
            model.Meals = d.Stops.Sum(s => s.PlannedMealQty);
            model.ExternalTrips = d.Trips.Count(t => t.VehicleId is { } v && d.Vehicles.TryGetValue(v, out var x) && IsExternal(x));
            model.PointsNoCoordinate = d.Registered.Keys.Select(k => k.LocationId).Distinct().Count(l => Point(d, l) == null);
            model.ListVehicle = [.. d.Vehicles.Values.Where(v => !v.IsDeleted || d.Trips.Any(t => t.VehicleId == v.Id))
                .OrderBy(v => IsExternal(v)).ThenBy(v => v.LicensePlate ?? v.Code)
                .Select(v => new DeliveryPlanVehicleModel
                {
                    Id = v.Id,
                    Name = v.LicensePlate ?? v.Code,
                    External = IsExternal(v),
                    Capacity = DeliveryRules.MealCapacity(v.Capacity, _rules),
                    CapacityKg = _rules.DeliveryKgPerMeal > 0 ? v.Capacity : null,
                    Off = DeliveryRouteService.VehicleBlockedStatus.Contains(v.Status?.ToUpperInvariant()) || v.IsDeleted ? StatusLabels.Vi(v.Status) ?? "Ngừng hoạt động" : null,
                    DefaultDriverEmployeeId = v.DefaultDriverEmployeeId,
                    DefaultDriverName = v.DefaultDriverEmployeeId is { } e ? d.Drivers.GetValueOrDefault(e) : null,
                    UsedOn = IsExternal(v) ? string.Join(", ", d.Trips.Where(t => t.VehicleId == v.Id).Select(t => $"{t.DeliveryDate:dd/MM} {ShiftName(d, t.ShiftId)}").Distinct()) : null,
                })];
            model.ListLog = await LogAsync(d, decisions);
            return model;
        }

        private DeliveryPlanCellModel BuildCell(PlanData d, CellKey c, string? shiftName)
        {
            var cell = new DeliveryPlanCellModel { Date = c.Date, ShiftId = c.ShiftId, ShiftName = shiftName };
            var trips = d.Trips.Where(t => t.DeliveryDate == c.Date && t.ShiftId == c.ShiftId).OrderBy(t => t.DepartTime).ThenBy(t => t.LoopNo).ToList();
            var needs = CellNeeds(d, c).ToList();
            cell.NeedMeals = needs.Sum(n => n.Value);
            cell.Planned = trips.Count > 0;
            var routeIds = trips.Where(t => t.DeliveryRouteId != null).Select(t => t.DeliveryRouteId!.Value).ToList();
            var routeNos = routeIds.Count == 0 ? [] : _unitOfWork.DbContext.DeliveryRoute.AsNoTracking().Where(r => routeIds.Contains(r.Id)).Select(r => new { r.Id, r.RouteNo, r.Code }).ToList()
                .ToDictionary(r => r.Id, r => r.RouteNo ?? r.Code);
            var placed = new HashSet<Guid>();
            foreach (var t in trips)
            {
                d.Vehicles.TryGetValue(t.VehicleId ?? Guid.Empty, out var v);
                var stops = d.Stops.Where(s => s.DeliveryPlanTripId == t.Id).OrderBy(s => s.SequenceNo).ToList();
                var tm = new DeliveryPlanTripModel
                {
                    Id = t.Id,
                    VehicleId = t.VehicleId,
                    VehicleName = VehicleName(v),
                    External = v != null && IsExternal(v),
                    Capacity = Capacity(d, t),
                    DriverEmployeeId = t.DriverEmployeeId,
                    DriverName = t.DriverEmployeeId is { } e ? d.Drivers.GetValueOrDefault(e) : DeliveryRules.Clean(t.ExternalDriverName),
                    DepartTime = t.DepartTime,
                    LoopNo = t.LoopNo,
                    DeliveryTemplateId = t.DeliveryTemplateId,
                    TemplateName = t.DeliveryTemplateId is { } tid ? d.Templates.FirstOrDefault(x => x.Id == tid)?.Name : null,
                    DeliveryRouteId = t.DeliveryRouteId,
                    RouteNo = t.DeliveryRouteId is { } rid ? routeNos.GetValueOrDefault(rid) : null,
                    Meals = stops.Sum(s => s.PlannedMealQty),
                    Km = Km(d, [.. stops.Select(s => s.DeliveryLocationId)]),
                };
                foreach (var s in stops)
                {
                    placed.Add(s.DeliveryLocationId);
                    d.Locations.TryGetValue(s.DeliveryLocationId, out var l);
                    tm.ListStop.Add(new DeliveryPlanStopModel
                    {
                        Id = s.Id,
                        LocationId = s.DeliveryLocationId,
                        LocationName = l?.Name ?? l?.Address,
                        CustomerName = l != null ? d.Customers.GetValueOrDefault(l.CustomerId) : null,
                        PlannedMeals = s.PlannedMealQty,
                        CurrentMeals = Need(d, c, s.DeliveryLocationId),
                        SequenceNo = s.SequenceNo,
                        Latitude = l?.Latitude,
                        Longitude = l?.Longitude,
                    });
                }
                cell.ListTrip.Add(tm);
                Warn(cell, d, c, t, v, tm);
            }
            cell.Meals = cell.ListTrip.Sum(t => t.Meals);
            cell.Capacity = cell.ListTrip.Sum(t => t.Capacity ?? 0);
            foreach (var n in needs.Where(n => !placed.Contains(n.Key.LocationId)).OrderByDescending(n => n.Value))
            {
                d.Locations.TryGetValue(n.Key.LocationId, out var l);
                var near = Nearest(d, trips, n.Key.LocationId);
                cell.ListLoose.Add(new DeliveryPlanLooseModel
                {
                    LocationId = n.Key.LocationId,
                    LocationName = l?.Name ?? l?.Address,
                    CustomerName = l != null ? d.Customers.GetValueOrDefault(l.CustomerId) : null,
                    Meals = n.Value,
                    HasCoordinate = Point(d, n.Key.LocationId) != null,
                    SuggestTripId = near?.Trip.Id,
                    SuggestVehicle = near is { } x ? VehicleName(x.Trip.VehicleId is { } vid ? d.Vehicles.GetValueOrDefault(vid) : null) : null,
                    SuggestKm = near?.Km,
                });
            }
            if (cell.ListLoose.Count > 0)
            {
                cell.ListWarning.Add(W(c, cell.ShiftName, "loose", "r", cell.Planned
                    ? $"{cell.ListLoose.Count} điểm ({cell.ListLoose.Sum(x => x.Meals):0.#} suất) chưa có xe"
                    : $"Ca này chưa có kế hoạch xe – {cell.ListLoose.Count} điểm, {cell.ListLoose.Sum(x => x.Meals):0.#} suất"));
            }
            return cell;
        }

        private static DeliveryPlanWarningModel W(CellKey c, string? shift, string kind, string level, string text)
            => new() { Date = c.Date, ShiftId = c.ShiftId, ShiftName = shift, Kind = kind, Level = level, Text = text };

        private void Warn(DeliveryPlanCellModel cell, PlanData d, CellKey c, DeliveryPlanTrip t, Vehicle? v, DeliveryPlanTripModel tm)
        {
            string who = $"{tm.VehicleName}" + (t.LoopNo > 1 ? $" vòng {t.LoopNo}" : string.Empty);
            if (v == null)
            {
                cell.ListWarning.Add(W(c, cell.ShiftName, "veh", "r", $"Chuyến {(t.LoopNo > 1 ? $"vòng {t.LoopNo} " : string.Empty)}chưa chọn xe"));
            }
            else if (v.IsDeleted || DeliveryRouteService.VehicleBlockedStatus.Contains(v.Status?.ToUpperInvariant()))
            {
                cell.ListWarning.Add(W(c, cell.ShiftName, "off", "r", $"{who}: xe đang {(StatusLabels.Vi(v.Status) ?? "ngừng hoạt động").ToLowerInvariant()}"));
            }
            if (tm.Capacity is { } cap && cap > 0 && tm.Meals > cap)
            {
                cell.ListWarning.Add(W(c, cell.ShiftName, "over", "r", $"{who}: quá tải {tm.Meals:0.#} / {cap:0.#} suất"));
            }
            if (t.DriverEmployeeId == null && DeliveryRules.Clean(t.ExternalDriverName) == null)
            {
                cell.ListWarning.Add(W(c, cell.ShiftName, "drv", "o", $"{who}: chưa có tài xế"));
            }
            if (t.DriverEmployeeId is { } e && d.Leaves.TryGetValue(e, out var leaves) && leaves.Any(l => l.From <= c.Date && l.To >= c.Date))
            {
                cell.ListWarning.Add(W(c, cell.ShiftName, "leave", "r", $"{who}: tài xế {tm.DriverName} nghỉ phép ngày này"));
            }
            if (t.VehicleId != null && d.Trips.Any(x => x.Id != t.Id && x.DeliveryDate == t.DeliveryDate && x.ShiftId == t.ShiftId && x.VehicleId == t.VehicleId && x.LoopNo == t.LoopNo))
            {
                cell.ListWarning.Add(W(c, cell.ShiftName, "dup", "o", $"{who}: xe xếp 2 chuyến cùng vòng"));
            }
        }

        /// <summary>Tài xế có 2 chuyến cùng ngày × ca × vòng (khác xe) – lưu ý.</summary>
        private IEnumerable<DeliveryPlanWarningModel> DriverDuplicates(PlanData d)
            => d.Trips.Where(t => t.DriverEmployeeId != null).GroupBy(t => (t.DeliveryDate, t.ShiftId, t.LoopNo, t.DriverEmployeeId))
                .Where(g => g.Select(t => t.VehicleId).Distinct().Count() > 1)
                .Select(g => W(new CellKey(g.Key.DeliveryDate, g.Key.ShiftId), ShiftName(d, g.Key.ShiftId), "dup", "o",
                    $"Tài xế {d.Drivers.GetValueOrDefault(g.Key.DriverEmployeeId!.Value)} lái {g.Count()} xe cùng lúc"));

        private async Task<List<DeliveryPlanLogModel>> LogAsync(PlanData d, List<ApprovalDecision> decisions)
        {
            var p = d.Plan;
            var ids = new[] { p.CreatedBy, p.SubmittedBy, p.ApprovedBy, p.PublishedBy }.Where(x => x != null).Select(x => x!.Value)
                .Concat(decisions.Select(x => x.DecidedBy)).Distinct().ToList();
            var names = await UserNamesAsync(ids);
            var log = new List<DeliveryPlanLogModel>();
            void Add(DateTime? at, Guid? who, string text)
            {
                if (at != null)
                {
                    log.Add(new DeliveryPlanLogModel { At = at.Value, Who = who is { } w ? names.GetValueOrDefault(w) : null, Text = text });
                }
            }
            Add(p.CreatedDate, p.CreatedBy, "Lập kế hoạch");
            Add(p.SubmittedAt, p.SubmittedBy, "Gửi duyệt (lần gần nhất)");
            foreach (var x in decisions)
            {
                string verb = x.DecisionCode switch { "APPROVE" => "Duyệt", "REJECT" => "Trả lại", "CANCEL" => "Rút lại", _ => "Xử lý duyệt" };
                Add(x.DecidedAt, x.DecidedBy, string.IsNullOrWhiteSpace(x.Comment) ? verb : $"{verb}: {x.Comment}");
            }
            Add(p.PublishedAt, p.PublishedBy, "Công bố (lần gần nhất)");
            if (p.ModifiedDate != null && p.ModifiedDate != p.CreatedDate)
            {
                Add(p.ModifiedDate, p.ModifiedBy, p.HasUnapplied ? "Sửa sau công bố – chưa áp dụng" : "Cập nhật kế hoạch");
            }
            return [.. log.OrderByDescending(x => x.At)];
        }

        // ───────────────────────────── lập ─────────────────────────────

        public async Task<IResult<DeliveryPlanDetailModel>> Create(DeliveryPlanCreateRequest request)
        {
            var db = _unitOfWork.DbContext;
            DateTime week = DeliveryPlanStatus.WeekOf(request.WeekStart);
            var existing = await db.DeliveryPlan.AsNoTracking().FirstOrDefaultAsync(p => !p.IsDeleted && p.WeekStart == week);
            if (existing != null)
            {
                return Fail(string.Format(ConstantHelper.Message.PlanWeekExists, week, week.AddDays(6)));
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                var plan = new DeliveryPlan { Id = Guid.NewGuid(), WeekStart = week, Status = DeliveryPlanStatus.Draft, HasUnapplied = false };
                _unitOfWork.DeliveryPlanRepository.Add(plan);
                await _unitOfWork.DeliveryPlanRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                var data = (await LoadAsync(plan.Id, tracking: true))!;
                var days = request.ListDay.Count == 0 ? Enumerable.Range(0, 7) : request.ListDay.Where(x => x is >= 0 and <= 6).Distinct();
                bool near = string.Equals(request.Mode, "NEAR", StringComparison.OrdinalIgnoreCase);
                foreach (int i in days)
                {
                    DateTime date = week.AddDays(i);
                    foreach (var shift in data.Registered.Keys.Where(k => k.Date == date).Select(k => k.ShiftId).Distinct().ToList())
                    {
                        BuildCellCore(data, new CellKey(date, shift), near);
                    }
                }
                await _unitOfWork.DeliveryPlanTripRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                _unitOfWork.CommitTransaction();
                return await DetailAsync(plan.Id, string.Format(ConstantHelper.Message.PlanCreated, data.Trips.Count));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Create: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                return Fail(ConstantHelper.Message.InternalServer);
            }
        }

        private async Task<IResult<DeliveryPlanDetailModel>> DetailAsync(Guid id, string message)
        {
            _unitOfWork.DbContext.ChangeTracker.Clear();
            var data = await LoadAsync(id);
            return Result<DeliveryPlanDetailModel>.Success(await BuildDetailAsync(data!), message);
        }

        /// <summary>Giờ xuất bến mặc định = giờ bắt đầu ca − phút đến trước ca − phút vận chuyển (BusinessRules).</summary>
        private TimeSpan? DefaultDepart(PlanData d, Guid? shiftId)
        {
            var start = shiftId is { } s ? d.Shifts.FirstOrDefault(x => x.Id == s)?.StartTime : null;
            if (start == null)
            {
                return null;
            }
            var t = start.Value - TimeSpan.FromMinutes(_rules.Delivery.ArriveBeforeShiftMinutes + _rules.TransportMinutesBeforeCutoff);
            return t < TimeSpan.Zero ? TimeSpan.Zero : new TimeSpan(t.Hours, t.Minutes, 0);
        }

        private DeliveryPlanTrip AddTrip(PlanData d, CellKey c, Guid? vehicleId, Guid? driverId, Guid? templateId, int loop = 1, TimeSpan? depart = null, string? externalDriver = null)
        {
            var t = new DeliveryPlanTrip
            {
                Id = Guid.NewGuid(),
                DeliveryPlanId = d.Plan.Id,
                DeliveryDate = c.Date,
                ShiftId = c.ShiftId,
                VehicleId = vehicleId,
                DriverEmployeeId = driverId,
                ExternalDriverName = externalDriver,
                DepartTime = depart ?? DefaultDepart(d, c.ShiftId),
                LoopNo = loop,
                DeliveryTemplateId = templateId,
            };
            _unitOfWork.DeliveryPlanTripRepository.Add(t);
            d.Trips.Add(t);
            return t;
        }

        private DeliveryPlanStop AddStop(PlanData d, DeliveryPlanTrip t, Guid locationId, decimal meals)
        {
            int seq = d.Stops.Where(s => s.DeliveryPlanTripId == t.Id).Select(s => s.SequenceNo).DefaultIfEmpty(0).Max() + 1;
            var s = new DeliveryPlanStop { Id = Guid.NewGuid(), DeliveryPlanTripId = t.Id, DeliveryLocationId = locationId, PlannedMealQty = meals, SequenceNo = seq };
            _unitOfWork.DeliveryPlanStopRepository.Add(s);
            d.Stops.Add(s);
            return s;
        }

        private void RemoveStop(PlanData d, DeliveryPlanStop s)
        {
            if (!Discard(s))
            {
                s.IsDeleted = true;
                _unitOfWork.DeliveryPlanStopRepository.Update(s);
            }
            d.Stops.Remove(s);
        }

        /// <summary>Bản ghi vừa thêm trong cùng lệnh (chưa lưu) → bỏ khỏi bộ theo dõi thay vì xóa mềm (Repository.Update đổi Added → Modified sẽ lỗi).</summary>
        private bool Discard(object entity)
        {
            var entry = _unitOfWork.DbContext.Entry(entity);
            if (entry.State != EntityState.Added)
            {
                return false;
            }
            entry.State = EntityState.Detached;
            return true;
        }

        private void RemoveTrip(PlanData d, DeliveryPlanTrip t)
        {
            foreach (var s in d.Stops.Where(s => s.DeliveryPlanTripId == t.Id).ToList())
            {
                RemoveStop(d, s);
            }
            if (!Discard(t))
            {
                t.IsDeleted = true;
                _unitOfWork.DeliveryPlanTripRepository.Update(t);
            }
            d.Trips.Remove(t);
        }

        /// <summary>
        /// Lập 1 ô ngày × ca (bỏ chuyến kế hoạch chưa sinh chuyến thật): tuyến cố định của ca → 1 chuyến / tuyến (xe, tài xế mặc định; điểm của tuyến có suất);
        /// điểm còn lại: <paramref name="near"/> = xếp vào chuyến gần nhất (GV-3.1), không thì để "chưa có xe". Ô không có tuyến cố định nào → nhóm theo khu vực vào xe nhà
        /// đang dùng (như tự lập theo khu vực), lấp theo sức chở; hết xe → để chưa có xe (cảnh báo, không chặn).
        /// </summary>
        private void BuildCellCore(PlanData d, CellKey c, bool near)
        {
            foreach (var t in d.Trips.Where(t => t.DeliveryDate == c.Date && t.ShiftId == c.ShiftId && t.DeliveryRouteId == null).ToList())
            {
                RemoveTrip(d, t);
            }
            var needs = CellNeeds(d, c).ToDictionary(n => n.Key.LocationId, n => n.Value);
            foreach (var placed in d.Stops.Where(s => d.Trips.Any(t => t.Id == s.DeliveryPlanTripId && t.DeliveryDate == c.Date && t.ShiftId == c.ShiftId)).Select(s => s.DeliveryLocationId).ToList())
            {
                needs.Remove(placed);
            }
            if (needs.Count == 0)
            {
                return;
            }
            var templates = d.Templates.Where(t => t.Status != "Inactive" && (t.ShiftId == null || t.ShiftId == c.ShiftId)).OrderBy(t => t.ShiftId == null).ThenBy(t => t.Name).ToList();
            bool any = false;
            foreach (var tpl in templates)
            {
                var locs = d.TemplateStops.Where(s => s.DeliveryTemplateId == tpl.Id).OrderBy(s => s.SequenceNo).Select(s => s.DeliveryLocationId).Where(needs.ContainsKey).ToList();
                if (locs.Count == 0)
                {
                    continue;
                }
                Guid? driver = tpl.DefaultDriverEmployeeId ?? (tpl.DefaultVehicleId is { } dv ? d.Vehicles.GetValueOrDefault(dv)?.DefaultDriverEmployeeId : null);
                var trip = AddTrip(d, c, tpl.DefaultVehicleId, driver, tpl.Id);
                foreach (var l in locs)
                {
                    AddStop(d, trip, l, needs[l]);
                    needs.Remove(l);
                }
                any = true;
            }
            if (!any)
            {
                FillByArea(d, c, needs);
                return;
            }
            if (near)
            {
                var cellTrips = d.Trips.Where(t => t.DeliveryDate == c.Date && t.ShiftId == c.ShiftId).ToList();
                foreach (var l in needs.Keys.ToList())
                {
                    if (Nearest(d, cellTrips, l) is { } x)
                    {
                        AddStop(d, x.Trip, l, needs[l]);
                        needs.Remove(l);
                    }
                }
            }
        }

        /// <summary>Ô chưa có tuyến cố định: nhóm điểm theo khu vực, lấp lần lượt vào xe nhà đang dùng (theo sức chở quy suất; xe không rõ sức chở nhận cả khu vực).</summary>
        private void FillByArea(PlanData d, CellKey c, Dictionary<Guid, decimal> needs)
        {
            var db = _unitOfWork.DbContext;
            var customers = d.Locations.Values.Select(l => l.CustomerId).Distinct().ToList();
            var cust = db.Customer.AsNoTracking().Where(x => customers.Contains(x.Id)).ToDictionary(x => x.Id);
            var groups = needs.GroupBy(n => DeliveryRules.AreaOf(d.Locations.GetValueOrDefault(n.Key), d.Locations.TryGetValue(n.Key, out var l) ? cust.GetValueOrDefault(l.CustomerId) : null))
                .OrderByDescending(g => g.Sum(x => x.Value)).ToList();
            var fleet = d.Vehicles.Values.Where(v => !v.IsDeleted && !IsExternal(v) && !DeliveryRouteService.VehicleBlockedStatus.Contains(v.Status?.ToUpperInvariant()))
                .OrderByDescending(v => v.Capacity ?? 0).ThenBy(v => v.LicensePlate ?? v.Code).ToList();
            int k = 0;
            DeliveryPlanTrip? trip = null;
            decimal load = 0;
            foreach (var g in groups)
            {
                foreach (var n in g.OrderByDescending(x => x.Value))
                {
                    decimal? cap = trip == null ? null : Capacity(d, trip);
                    if (trip == null || (cap is > 0 && load + n.Value > cap))
                    {
                        if (k >= fleet.Count)
                        {
                            return; // hết xe → điểm còn lại "chưa có xe" (cảnh báo)
                        }
                        var v = fleet[k++];
                        trip = AddTrip(d, c, v.Id, v.DefaultDriverEmployeeId, null);
                        load = 0;
                    }
                    AddStop(d, trip, n.Key, n.Value);
                    load += n.Value;
                }
            }
        }
    }
}

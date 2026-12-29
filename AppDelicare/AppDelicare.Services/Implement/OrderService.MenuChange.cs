using System.Globalization;
using System.Net;
using System.Text.Json;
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
    /// MKT-2 (D-227 a – i): đổi menu cho cả khách một lần (một bữa × tuần × nhiều điểm giao). Xem trước (không ghi) và Áp dụng dùng CHUNG một bộ kiểm
    /// (<see cref="PlanMenuChange"/>) trên trạng thái đọc theo lô (<see cref="LoadMenuChangeStateAsync"/> – số câu truy vấn không tăng theo số điểm giao).
    /// Áp dụng kiểm lại từ đầu, mỗi điểm ghi bằng chính <see cref="SaveWeek"/> (đơn Nháp / Đã xác nhận giữ trạng thái vì tổng suất không đổi), lỗi một điểm
    /// không làm hỏng điểm khác. Lần đổi lưu ở <c>AuditChange</c> (sổ chỉ ghi thêm, EntityName <see cref="MenuChangeEntity"/>) để Hoàn tác và tạo việc
    /// nhắc Kinh doanh báo khách (một việc cho một khách – MyTaskService). Không thêm bảng / cột.
    /// </summary>
    public partial class OrderService
    {
        public const string MenuChangeEntity = "ORDER_MENU_CHANGE";
        public const string MenuChangeApply = "APPLY", MenuChangeUndo = "UNDO", MenuChangeModeAll = "ALL", MenuChangeModePart = "PART";
        // Một lần đổi menu tại một thời điểm (bấm hai lần / hai người cùng làm không tạo hai lựa chọn cùng menu, không cộng trùng). Một máy chủ api (D-60).
        private static readonly SemaphoreSlim MenuChangeLock = new(1, 1);

        // ------------------------------------------------------------------ trạng thái đọc theo lô
        private sealed record MkLine(Guid Id, Guid? ContractMealId, Guid? ShiftId, int? OptionNo, decimal Quantity);
        private sealed record MkOption(int OptionNo, Guid? SetId, string? SetName, string? DishText, decimal Cost, List<MenuOptionDishModel>? Dishes = null);
        private sealed record MkOrder(Guid Id, string? Status, string? No, bool Pending, List<MkLine> Lines);

        private sealed class MkDay
        {
            public DateTime Date { get; init; }
            public string? Reason { get; set; }
            public ContractMeal? Meal { get; set; }
            public Guid? MenuId { get; set; }
            public List<MkOption> Options { get; set; } = [];
            public int DefaultNo { get; set; } = 1;
            public decimal? Price { get; set; }
            public List<string> Slips { get; set; } = [];
            public MkOption? Default => Options.FirstOrDefault(o => o.OptionNo == DefaultNo);
        }

        private sealed class MkState
        {
            public Guid CustomerId { get; init; }
            public string? CustomerName { get; init; }
            public DateTime Monday { get; init; }
            public string Meal { get; init; } = string.Empty;
            public List<(Guid Id, string? Code, string? Name)> Points { get; init; } = [];
            public List<MkDay> Days { get; init; } = [];
            public Dictionary<(Guid Loc, DateTime Day), MkOrder> Orders { get; init; } = [];
            public Dictionary<(Guid Loc, DateTime Day), decimal> Forecast { get; init; } = [];
            public HashSet<Guid> PointsWithOrders { get; init; } = [];
            public Guid? DefaultShiftId { get; init; }
            /// <summary>NLC-4: thực đơn tuần nhiều lựa chọn (ít nhất một ngày) – lựa chọn của tuần có khóa <see cref="WeekOptionKey"/>.</summary>
            public bool Lc { get; set; }
        }

        /// <summary>Một ô (điểm × ngày): số hiện tại theo menu (null = mặc định) và đích sau khi đổi.</summary>
        private sealed record MkTarget(Guid Loc, DateTime Day, Dictionary<Guid, decimal> Before, Dictionary<Guid, decimal> After);

        /// <summary>Bộ nhớ đệm dùng chung khi đọc trạng thái của nhiều khách cùng tuần / bữa (bước 3 Kế hoạch tuần – YCD-2: 136 khách vẫn mượt).
        /// Chỉ giữ dữ liệu không phụ thuộc khách: ca mặc định, phiếu mua, ngày không phục vụ, lựa chọn của thực đơn theo ngày, bữa của hợp đồng.
        /// <c>GridOnly</c> = bỏ dự báo / duyệt đơn / phiếu mua (bảng chỉ đọc không dùng).</summary>
        private sealed class MkCache
        {
            public bool GridOnly { get; init; }
            public bool ShiftLoaded { get; set; }
            public Shift? Shift { get; set; }
            public Dictionary<DateTime, HashSet<string>> NoServe { get; } = [];
            public Dictionary<DateTime, Dictionary<(Guid MenuId, string MealType), List<MenuOptionModel>>> Options { get; } = [];
            public Dictionary<DateTime, HashSet<Guid>> OptionMenus { get; } = [];
            public Dictionary<Guid, List<ContractMeal>> ContractMeals { get; } = [];
            public Dictionary<DateTime, MenuResolveModel?> CommonMenu { get; } = [];
            /// <summary>Thực đơn chung (cả bản Hết hiệu lực) của tuần – chỉ dùng cho ngày đã qua ở bước 3.</summary>
            public List<(Guid Id, DateTime From, DateTime To)>? PastMenus { get; set; }
            /// <summary>Đọc trước cho cả danh sách khách (<see cref="PrefetchMenuChangeAsync"/>) – null = chưa đọc trước, đọc riêng từng khách.</summary>
            public Dictionary<Guid, string?>? Customers { get; set; }
            public Dictionary<Guid, List<(Guid Id, string? Code, string? Name)>> Points { get; } = [];
            public Dictionary<Guid, List<MkRawOrder>> Orders { get; } = [];
            public Dictionary<Guid, List<MkRawLine>> Lines { get; } = [];
            public Dictionary<Guid, List<Contract>> Contracts { get; } = [];
        }

        private sealed record MkRawOrder(Guid Id, Guid CustomerId, Guid Loc, DateTime MealDate, string? Status, string? No, DateTime CreatedDate);
        private sealed record MkRawLine(Guid Id, Guid OrderId, Guid? ContractMealId, Guid? ShiftId, int? MenuOptionNo, decimal Quantity, Guid? MenuId);

        private Task<List<MkRawOrder>> MkOrdersAsync(DateTime monday, System.Linq.Expressions.Expression<Func<Order, bool>> who)
        {
            DateTime next = monday.AddDays(7);
            return _unitOfWork.DbContext.Order.AsNoTracking().Where(who)
                .Where(o => !o.IsDeleted && o.MealDate >= monday && o.MealDate < next && o.Status != OrderStatus.Cancelled && o.ExtraReasonCode == null && o.DeliveryLocationId != null)
                .Select(o => new MkRawOrder(o.Id, o.CustomerId, o.DeliveryLocationId!.Value, o.MealDate, o.Status, o.OrderNumber ?? o.OrderNo, o.CreatedDate)).ToListAsync();
        }

        /// <summary>Đọc trước khách / điểm giao / đơn + dòng / hợp đồng của nhiều khách trong vài câu truy vấn (bảng bước 3 – YCD-2).</summary>
        private async Task PrefetchMenuChangeAsync(MkCache cache, List<Guid> customerIds, DateTime monday, string meal)
        {
            var db = _unitOfWork.DbContext;
            DateTime next = monday.AddDays(7);
            var ids = customerIds.Distinct().ToList();
            cache.Customers = await db.Customer.AsNoTracking().Where(c => ids.Contains(c.Id) && !c.IsDeleted).ToDictionaryAsync(c => c.Id, c => c.DisplayName ?? c.Name);
            foreach (var g in (await db.CustomerDeliveryLocation.AsNoTracking().Where(l => ids.Contains(l.CustomerId) && !l.IsDeleted)
                .Select(l => new { l.CustomerId, l.Id, l.Code, l.Name }).ToListAsync()).GroupBy(l => l.CustomerId))
            {
                cache.Points[g.Key] = [.. g.OrderBy(l => l.Name, StringComparer.CurrentCulture).Select(l => (l.Id, l.Code, l.Name))];
            }
            var orders = await MkOrdersAsync(monday, o => ids.Contains(o.CustomerId));
            foreach (var g in orders.GroupBy(o => o.CustomerId))
            {
                cache.Orders[g.Key] = [.. g];
            }
            var lines = await (from l in db.OrderLine.AsNoTracking()
                               join o in db.Order.AsNoTracking() on l.OrderId equals o.Id
                               where !l.IsDeleted && l.MealType == meal && !o.IsDeleted && o.MealDate >= monday && o.MealDate < next && ids.Contains(o.CustomerId)
                               select new MkRawLine(l.Id, l.OrderId, l.ContractMealId, l.ShiftId, l.MenuOptionNo, l.Quantity, l.MenuId)).ToListAsync();
            foreach (var g in lines.GroupBy(l => l.OrderId))
            {
                cache.Lines[g.Key] = [.. g];
            }
            foreach (var g in (await _unitOfWork.ContractRepository.GetAll().AsNoTracking()
                .Where(c => !c.IsDeleted && ids.Contains(c.CustomerId) && (c.Status == ActiveStatus || c.Status == ContractStatus.Terminated)
                    && c.EffectiveFrom < next && (c.EffectiveTo == null || c.EffectiveTo >= monday)).ToListAsync()).GroupBy(c => c.CustomerId))
            {
                cache.Contracts[g.Key] = [.. g];
            }
        }

        private async Task<Dictionary<(Guid MenuId, string MealType), List<MenuOptionModel>>> OptionsOfAsync(AppDelicare.Data.Connection.DatabaseContext db, List<Guid> menuIds, DateTime date, MkCache? cache)
        {
            if (cache == null)
            {
                return await MenuOptionRules.ForMenusAsync(db, menuIds, date);
            }
            if (!cache.Options.TryGetValue(date, out var map))
            {
                map = [];
                cache.Options[date] = map;
                cache.OptionMenus[date] = [];
            }
            var loaded = cache.OptionMenus[date];
            var miss = menuIds.Where(id => !loaded.Contains(id)).Distinct().ToList();
            if (miss.Count > 0)
            {
                // KHT-FIX-3: bước 3 của Kế hoạch tuần (GridOnly) hiện món đã được duyệt đổi sau công bố – món thật sẽ nấu, cùng món và giá thành với bước 4.
                foreach (var kv in (await MenuOptionRules.ForDaysAsync(db, miss, [date], cache.GridOnly))[date.Date])
                {
                    map[kv.Key] = kv.Value;
                }
                loaded.UnionWith(miss);
            }
            return map;
        }

        private async Task<List<(Guid Id, DateTime From, DateTime To)>> PastMenusAsync(AppDelicare.Data.Connection.DatabaseContext db, DateTime monday)
        {
            DateTime sunday = monday.AddDays(6);
            var week = await WeekPlanRules.CommonMenuAsync(db, monday, IsPastOrderWeek(monday));
            if (!WeekPlanRules.Published(week))
            {
                return []; // thực đơn tuần chưa công bố: bước 4 chưa hiện tiền → bước 3 cũng không hiện FC
            }
            var days = await db.Menu.AsNoTracking().Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.EffectiveFrom >= monday && m.EffectiveFrom <= sunday && m.EffectiveTo != null && m.EffectiveTo < sunday
                    && (m.Status == MenuStatus.Published || m.Status == MenuStatus.Expired))
                .OrderByDescending(m => m.CreatedDate).Select(m => new { m.Id, From = m.EffectiveFrom!.Value, To = m.EffectiveTo!.Value }).ToListAsync();
            var list = days.Select(m => (m.Id, m.From, m.To)).ToList();
            list.Insert(0, (week!.Id, monday, sunday));
            return list;
        }

        private async Task<(MkState? State, string? Error)> LoadMenuChangeStateAsync(Guid customerId, DateTime anyDay, string? mealType, MkCache? cache = null)
        {
            var db = _unitOfWork.DbContext;
            string meal = (mealType ?? string.Empty).Trim().ToUpperInvariant();
            if (meal.Length == 0)
            {
                return (null, ConstantHelper.Message.OrderMenuChangeNeedMeal);
            }
            DateTime monday = MondayOf(anyDay), next = monday.AddDays(7);
            bool pre = cache?.Customers != null;
            string? customerName;
            if (pre)
            {
                if (!cache!.Customers!.TryGetValue(customerId, out customerName))
                {
                    return (null, string.Format(ConstantHelper.Message.NotExist, "Khách hàng").Trim());
                }
            }
            else
            {
                var customer = await db.Customer.AsNoTracking().Where(c => c.Id == customerId && !c.IsDeleted).Select(c => new { c.Id, Name = c.DisplayName ?? c.Name }).FirstOrDefaultAsync();
                if (customer == null)
                {
                    return (null, string.Format(ConstantHelper.Message.NotExist, "Khách hàng").Trim());
                }
                customerName = customer.Name;
            }
            var points = pre ? cache!.Points.GetValueOrDefault(customerId) ?? []
                : (await db.CustomerDeliveryLocation.AsNoTracking().Where(l => l.CustomerId == customerId && !l.IsDeleted)
                    .Select(l => new { l.Id, l.Code, l.Name }).ToListAsync()).OrderBy(l => l.Name, StringComparer.CurrentCulture).Select(l => (l.Id, l.Code, l.Name)).ToList();
            var allOrders = pre ? cache!.Orders.GetValueOrDefault(customerId) ?? [] : await MkOrdersAsync(monday, o => o.CustomerId == customerId);
            var weekOrders = allOrders.GroupBy(o => (o.Loc, o.MealDate.Date)).Select(g => g.OrderBy(o => o.CreatedDate).First()).ToList();
            var orderIds = weekOrders.Select(o => o.Id).ToList();
            var lines = pre ? [.. orderIds.SelectMany(id => cache!.Lines.GetValueOrDefault(id) ?? [])]
                : await db.OrderLine.AsNoTracking().Where(l => orderIds.Contains(l.OrderId) && !l.IsDeleted && l.MealType == meal)
                    .Select(l => new MkRawLine(l.Id, l.OrderId, l.ContractMealId, l.ShiftId, l.MenuOptionNo, l.Quantity, l.MenuId)).ToListAsync();
            bool grid = cache?.GridOnly == true;
            var pending = grid ? [] : (await db.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && a.BusinessId != null && orderIds.Contains(a.BusinessId.Value) && OrderStatus.ApprovalBusinessTypes.Contains(a.BusinessType) && ApprovalRequestService.OpenStatuses.Contains(a.RequestStatus))
                .Select(a => a.BusinessId!.Value).ToListAsync()).ToHashSet();
            var forecasts = grid ? [] : await db.Forecast.AsNoTracking()
                .Where(f => !f.IsDeleted && f.Status == "Published" && f.CustomerId == customerId && f.ForecastDate >= monday && f.ForecastDate < next && f.MealType == meal && f.DeliveryLocationId != null)
                .GroupBy(f => new { f.DeliveryLocationId, Day = f.ForecastDate.Date }).Select(g => new { g.Key.DeliveryLocationId, g.Key.Day, Qty = g.Sum(x => x.ForecastQuantity) }).ToListAsync();
            Shift? shift;
            if (cache == null)
            {
                shift = await DefaultShiftAsync(meal);
            }
            else
            {
                if (!cache.ShiftLoaded)
                {
                    cache.Shift = await DefaultShiftAsync(meal);
                    cache.ShiftLoaded = true;
                }
                shift = cache.Shift;
            }
            var state = new MkState
            {
                CustomerId = customerId, CustomerName = customerName, Monday = monday, Meal = meal, Points = points, DefaultShiftId = shift?.Id,
                Orders = weekOrders.ToDictionary(o => (o.Loc, o.MealDate.Date), o => new MkOrder(o.Id, o.Status, o.No, pending.Contains(o.Id),
                    lines.Where(l => l.OrderId == o.Id).Select(l => new MkLine(l.Id, l.ContractMealId, l.ShiftId, l.MenuOptionNo, l.Quantity)).ToList())),
                Forecast = forecasts.Where(f => f.Qty > 0).ToDictionary(f => (f.DeliveryLocationId!.Value, f.Day), f => (decimal)f.Qty),
                PointsWithOrders = allOrders.Select(o => o.Loc).ToHashSet(),
            };
            // Phiếu mua (SLIP) có ngày cần trong tuần – chỉ báo ở Xem trước (D-227 h).
            string[] closed = [PurchaseRequestStatus.Cancelled, PurchaseRequestStatus.Rejected];
            var slips = grid ? [] : await (from p in db.PurchaseRequest.AsNoTracking()
                               join l in db.PurchaseRequestLine.AsNoTracking() on p.Id equals l.PurchaseRequestId
                               where !p.IsDeleted && !l.IsDeleted && p.RequestKind == PurchaseRequestKind.Slip && !closed.Contains(p.Status!)
                                     && (l.RequiredDate ?? p.RequiredDate) >= monday && (l.RequiredDate ?? p.RequiredDate) < next
                               select new { Day = (l.RequiredDate ?? p.RequiredDate)!.Value, No = p.RequestNumber ?? p.RequestNo }).Distinct().ToListAsync();
            var lineMenus = lines.Where(l => l.MenuId != null).Select(l => (OrderId: l.OrderId, MenuId: l.MenuId!.Value)).ToList();
            var contractMeals = cache?.ContractMeals ?? new Dictionary<Guid, List<ContractMeal>>();
            var weekPrices = new Dictionary<Guid, Dictionary<DateTime, decimal?>>();
            var weekContracts = cache == null ? null : pre ? cache.Contracts.GetValueOrDefault(customerId) ?? [] : await _unitOfWork.ContractRepository.GetAll().AsNoTracking()
                .Where(c => !c.IsDeleted && c.CustomerId == customerId && (c.Status == ActiveStatus || c.Status == ContractStatus.Terminated)
                    && c.EffectiveFrom < next && (c.EffectiveTo == null || c.EffectiveTo >= monday)).ToListAsync();
            for (int i = 0; i < 7; i++)
            {
                DateTime date = monday.AddDays(i);
                var day = new MkDay { Date = date, Slips = slips.Where(s => s.Day.Date == date && s.No != null).Select(s => s.No!).Distinct().OrderBy(s => s).ToList() };
                state.Days.Add(day);
                if (IsPastOrderWeek(date) || date < _clock.Today)
                {
                    day.Reason = ConstantHelper.Message.OrderMenuChangePast;
                }
                else if (IsAfterCutoff(date))
                {
                    day.Reason = string.Format(ConstantHelper.Message.OrderMenuChangeCutoff, CutoffOf(date).ToString("HH:mm dd/MM", CultureInfo.InvariantCulture));
                }
                // Có bộ đệm: hợp đồng của khách đọc một lần cho cả tuần, chọn theo ngày đúng quy tắc của ActiveContractAsync.
                var contract = weekContracts == null ? await ActiveContractAsync(customerId, date, null)
                    : weekContracts.Where(c => c.EffectiveFrom <= date && (c.EffectiveTo == null || c.EffectiveTo >= date)).OrderByDescending(c => c.EffectiveFrom).FirstOrDefault();
                if (contract == null)
                {
                    day.Reason ??= ConstantHelper.Message.OrderMenuChangeNoContract;
                    continue;
                }
                if (!contractMeals.TryGetValue(contract.Id, out var cms))
                {
                    cms = await db.ContractMeal.AsNoTracking().Where(m => m.ContractId == contract.Id && !m.IsDeleted && (m.Status == null || m.Status == ActiveStatus) && m.MealType != null).ToListAsync();
                    contractMeals[contract.Id] = cms;
                }
                day.Meal = cms.FirstOrDefault(m => string.Equals(m.MealType!.Trim(), meal, StringComparison.OrdinalIgnoreCase));
                if (day.Meal == null)
                {
                    day.Reason ??= string.Format(ConstantHelper.Message.OrderMenuChangeNoMeal, MenuService.MealName(meal));
                    continue;
                }
                HashSet<string>? noServe = null;
                if (cache != null && !cache.NoServe.TryGetValue(date, out noServe))
                {
                    noServe = await MenuSvc.NoServeMealsAsync(date);
                    cache.NoServe[date] = noServe;
                }
                noServe ??= await MenuSvc.NoServeMealsAsync(date);
                if (noServe.Contains(meal))
                {
                    day.Reason ??= ConstantHelper.Message.OrderMenuChangeNoServe;
                }
                MenuResolveModel? menu;
                if (cache == null)
                {
                    menu = await MenuAssignmentService.ResolveAsync(db, customerId, null, meal, date);
                }
                else if (!cache.CommonMenu.TryGetValue(date, out menu))
                {
                    menu = await MenuAssignmentService.ResolveAsync(db, customerId, null, meal, date); // thực đơn chung – không phụ thuộc khách
                    cache.CommonMenu[date] = menu;
                }
                day.MenuId = menu?.MenuId;
                var menuIds = lineMenus.Where(x => weekOrders.Any(o => o.Id == x.OrderId && o.MealDate.Date == date)).Select(x => x.MenuId).Append(menu?.MenuId ?? Guid.Empty).Where(x => x != Guid.Empty).Distinct().ToList();
                var map = await OptionsOfAsync(db, menuIds, date, cache);
                var opts = MenuOptionRules.Of(map, menu?.MenuId, meal);
                if (grid && opts.Count == 0 && date < _clock.Today)
                {
                    // KHT-FIX-3: ngày đã qua, thực đơn đã hết hiệu lực – lấy đúng thứ tự của bước 4 (thực đơn trên đơn → thực đơn tuần → thực đơn đúng ngày) để hai bước cùng món, cùng FC.
                    cache!.PastMenus ??= await PastMenusAsync(db, monday);
                    foreach (var id in cache.PastMenus.Count == 0 ? [] : menuIds.Concat(cache.PastMenus.Where(m => m.From <= date && m.To >= date).Select(m => m.Id)).Distinct().ToList())
                    {
                        opts = MenuOptionRules.Of(await OptionsOfAsync(db, [id], date, cache), id, meal);
                        if (opts.Count > 0)
                        {
                            break;
                        }
                    }
                }
                // NLC-4 (D-229 h): lựa chọn của tuần nhiều lựa chọn có khóa theo số lựa chọn (không phải menu soạn sẵn) – tên lựa chọn.
                day.Options = opts.Select(o => new MkOption(o.OptionNo, o.IsWeekOption ? WeekOptionKey(o.OptionNo) : o.SetId, o.SetName, o.DishText, o.Cost, o.ListDish)).ToList();
                state.Lc |= opts.Any(o => o.IsWeekOption);
                if (day.Options.Count == 0)
                {
                    day.Reason ??= ConstantHelper.Message.OrderMenuChangeNoDish;
                }
                else
                {
                    day.DefaultNo = day.Options.Min(o => o.OptionNo);
                }
                if (cache != null)
                {
                    if (!weekPrices.TryGetValue(contract.Id, out var byDay))
                    {
                        byDay = await _pricePolicyService.ResolveDays(customerId, contract.Id, meal, [.. Enumerable.Range(0, 7).Select(i => monday.AddDays(i))]);
                        weekPrices[contract.Id] = byDay;
                    }
                    day.Price = byDay.GetValueOrDefault(date) ?? day.Meal.UnitPrice;
                }
                else
                {
                    var price = await _pricePolicyService.Resolve(new PriceResolveRequest { CustomerId = customerId, ContractId = contract.Id, MealType = meal, Date = date });
                    day.Price = price.ResponseCode == (int)HttpStatusCode.OK ? price.Data?.UnitPrice : day.Meal.UnitPrice;
                }
            }
            return (state, null);
        }

        /// <summary>Số hiện tại của ô theo menu (khóa null = mặc định) – dòng lựa chọn không còn trong thực đơn giữ theo số lựa chọn (khóa Guid.Empty-số).</summary>
        private static Dictionary<Guid, decimal> CurrentOf(MkDay day, MkOrder? order)
        {
            var cur = new Dictionary<Guid, decimal>();
            foreach (var l in order?.Lines ?? [])
            {
                int no = l.OptionNo ?? day.DefaultNo;
                Guid key = no == day.DefaultNo ? Def : day.Options.FirstOrDefault(o => o.OptionNo == no)?.SetId ?? OrphanKey(no);
                cur[key] = cur.GetValueOrDefault(key) + l.Quantity;
            }
            return cur.Where(kv => kv.Value != 0 || kv.Key == Def).ToDictionary(kv => kv.Key, kv => kv.Value);
        }

        /// <summary>Lựa chọn không còn menu nguồn → khóa giả theo số lựa chọn (giữ nguyên khi đổi).</summary>
        /// <summary>Khóa của menu mặc định trong bảng số theo menu (Dictionary không nhận khóa null).</summary>
        private static readonly Guid Def = Guid.Empty;

        private static Guid OrphanKey(int optionNo) => new(optionNo, 0, 0, new byte[8]);

        /// <summary>NLC-4: khóa của lựa chọn tuần (1 – 5) trong hộp Đổi menu / Thêm menu – trùng khóa giả theo số lựa chọn (giữ nguyên khi đổi, ghi đúng số lựa chọn).</summary>
        internal static Guid WeekOptionKey(int optionNo) => OrphanKey(optionNo);

        /// <summary>Số lựa chọn tuần của khóa <see cref="WeekOptionKey"/>; null = menu soạn sẵn.</summary>
        internal static int? WeekOptionOfKey(Guid key)
        {
            for (int no = 1; no <= MenuService.WeekOptionMax; no++)
            {
                if (key == OrphanKey(no))
                {
                    return no;
                }
            }
            return null;
        }

        /// <summary>NLC-4 (D-229 h): các lựa chọn của tuần (ngoài menu chính) có ở ít nhất một ngày – giá NL trung bình các ngày.</summary>
        private static List<MenuWeekSetOptionModel> WeekOptionSets(string meal, IEnumerable<List<MkOption>> days)
        {
            var all = days.SelectMany(d => d).Where(o => o.OptionNo > 1 && o.SetId is { } k && WeekOptionOfKey(k) != null).ToList();
            return all.GroupBy(o => o.OptionNo).OrderBy(g => g.Key).Select(g => new MenuWeekSetOptionModel
            {
                SetId = WeekOptionKey(g.Key), OptionNo = g.Key, IsWeekOption = true, Name = MenuService.OptionName(meal, g.Key),
                Cost = g.Where(o => o.Cost > 0).Select(o => o.Cost).DefaultIfEmpty(0m).Average() is var c && c > 0 ? Math.Round(c, 0) : null,
                ListDish = [.. g.Select(o => o.DishText).Where(t => !string.IsNullOrWhiteSpace(t)).Distinct().Take(1).Select(t => t!)],
            }).ToList();
        }

        // ------------------------------------------------------------------ bộ kiểm dùng chung
        private (OrderMenuChangeModel Model, List<MkTarget> Targets) PlanMenuChange(MkState state, OrderMenuChangeRequest request, List<MenuWeekSetOptionModel> sets,
            Dictionary<Guid, (string? Name, List<string> Meals, string? Reason)> check)
        {
            string mode = string.Equals(request.Mode, MenuChangeModePart, StringComparison.OrdinalIgnoreCase) ? MenuChangeModePart : MenuChangeModeAll;
            int maxSets = Math.Max(1, _rules.Menu.MaxSetsPerMeal);
            if (state.Lc)
            {
                maxSets = Math.Max(maxSets, MenuService.WeekOptionMax); // NLC-4 (D-229 i): tối đa 5 menu / bữa / điểm giao
            }
            var model = new OrderMenuChangeModel
            {
                CustomerId = state.CustomerId, CustomerName = state.CustomerName, WeekStart = state.Monday, MealType = state.Meal, MealName = MenuService.MealName(state.Meal), Mode = mode, LcWeek = state.Lc,
            };
            var targets = new List<MkTarget>();
            var selected = request.ListLocationId.Count == 0 ? state.Points.Select(p => p.Id).ToHashSet() : request.ListLocationId.ToHashSet();
            var wanted = request.ListDay.Where(d => d.SetId != null || d.ToDefault).GroupBy(d => d.MealDate.Date).ToDictionary(g => g.Key, g => g.Last());
            var plannedNew = new Dictionary<DateTime, HashSet<Guid>>();
            foreach (var day in state.Days)
            {
                var want = wanted.GetValueOrDefault(day.Date);
                var dm = new OrderMenuChangeDayModel
                {
                    MealDate = day.Date, DayName = ShortDay(day.Date), DefaultSetId = day.Default?.SetId, DefaultSetName = day.Default?.SetName,
                    DefaultDishText = day.Default?.DishText, SetId = want?.ToDefault == true ? null : want?.SetId, ToDefault = want?.ToDefault == true, Reason = day.Reason,
                    ListWeekOptionKey = [.. day.Options.Where(o => o.OptionNo != day.DefaultNo && o.SetId is { } k && WeekOptionOfKey(k) != null).Select(o => o.SetId!.Value)],
                    ListLocationWithQty = [.. state.Points.Select(p => p.Id).Where(loc => CurrentOf(day, state.Orders.GetValueOrDefault((loc, day.Date))).Values.Sum() > 0)],
                };
                if (dm.SetId is { } sid)
                {
                    var (name, meals, setReason) = check.GetValueOrDefault(sid);
                    var opt = sets.FirstOrDefault(s => s.SetId == sid);
                    dm.SetName = name ?? opt?.Name;
                    bool weekOpt = opt?.IsWeekOption == true;
                    var dayOpt = day.Options.FirstOrDefault(o => o.SetId == sid);
                    decimal? cost = weekOpt ? dayOpt?.Cost : opt?.Cost ?? dayOpt?.Cost;
                    dm.FcPct = day.Price is > 0 && cost is > 0 ? Math.Round(cost.Value / day.Price.Value * 100m, 1) : null;
                    if (weekOpt && dayOpt != null)
                    {
                        dm.SetDishText = dayOpt.DishText;
                    }
                    dm.Reason ??= (weekOpt && dayOpt == null ? string.Format(ConstantHelper.Message.OrderMenuChangeNoWeekOption, dm.SetName) : null)
                        ?? setReason
                        ?? (meals is { Count: > 0 } && !meals.Contains(state.Meal) ? string.Format(ConstantHelper.Message.MenuWeekSetWrongMeal, dm.SetName, MenuService.MealName(state.Meal)) : null)
                        ?? (day.Default?.SetId == sid ? ConstantHelper.Message.OrderMenuChangeIsDefault : null);
                }
                model.ListDay.Add(dm);
            }
            foreach (var (loc, code, name) in state.Points)
            {
                var pm = new OrderMenuChangePointModel { DeliveryLocationId = loc, LocationCode = code, LocationName = name, Selected = selected.Contains(loc) };
                var cells = state.Days.Select(d => (Day: d, Order: state.Orders.GetValueOrDefault((loc, d.Date)))).ToList();
                pm.HasOwn = cells.Any(c => CurrentOf(c.Day, c.Order).Any(kv => kv.Key != Def && kv.Value > 0));
                pm.Confirmed = cells.Any(c => c.Order?.Status == OrderStatus.Confirmed);
                pm.TypicalQuantity = cells.Select(c => CurrentOf(c.Day, c.Order).Values.Sum() is var t && t > 0 ? t : state.Forecast.GetValueOrDefault((loc, c.Day.Date))).DefaultIfEmpty(0m).Max();
                if (cells.All(c => c.Day.Meal == null))
                {
                    pm.Reason = string.Format(ConstantHelper.Message.OrderMenuChangeNoMeal, MenuService.MealName(state.Meal));
                }
                else if (pm.TypicalQuantity == 0)
                {
                    pm.Reason = state.PointsWithOrders.Contains(loc) ? string.Format(ConstantHelper.Message.OrderMenuChangePointNoMeal, MenuService.MealName(state.Meal)) : ConstantHelper.Message.OrderMenuChangeNewPoint;
                }
                model.ListPoint.Add(pm);
                if (!pm.Selected)
                {
                    continue;
                }
                foreach (var (day, order) in cells)
                {
                    var dm = model.ListDay.First(d => d.MealDate == day.Date);
                    if (dm.SetId == null && !dm.ToDefault)
                    {
                        continue;
                    }
                    var cell = new OrderMenuChangeCellModel { DeliveryLocationId = loc, LocationName = name, MealDate = day.Date };
                    model.ListCell.Add(cell);
                    var cur = CurrentOf(day, order);
                    decimal total = cur.Values.Sum();
                    cell.Total = total;
                    string? reason = dm.Reason
                        ?? (order != null && order.Status is not (OrderStatus.Draft or OrderStatus.Submitted or OrderStatus.Confirmed) ? string.Format(ConstantHelper.Message.OrderMenuChangeOrderLocked, order.No, OrderStatus.Label(order.Status)) : null)
                        ?? (order?.Pending == true ? ConstantHelper.Message.OrderMenuChangePending : null);
                    if (reason == null && total == 0)
                    {
                        // D-227 e: điểm chưa có số – có số gợi ý → lấy số gợi ý (lưu nháp); khách mới chưa có số → bỏ qua.
                        decimal fc = state.Forecast.GetValueOrDefault((loc, day.Date));
                        if (fc > 0 && (order == null || order.Lines.Count == 0))
                        {
                            total = fc;
                            cur = new Dictionary<Guid, decimal> { [Def] = fc };
                            cell.Total = fc;
                            cell.FromSuggestion = true;
                        }
                        else
                        {
                            reason = state.PointsWithOrders.Contains(loc) || fc > 0 ? ConstantHelper.Message.OrderMenuChangeNoPortion : ConstantHelper.Message.OrderMenuChangeNewPoint;
                        }
                    }
                    Dictionary<Guid, decimal>? after = null;
                    if (reason == null)
                    {
                        decimal extra = cur.Where(kv => kv.Key != Def).Sum(kv => kv.Value);
                        if (dm.ToDefault)
                        {
                            reason = extra == 0 ? ConstantHelper.Message.OrderMenuChangeAlreadyDefault : null;
                            after = new Dictionary<Guid, decimal> { [Def] = total };
                            cell.Quantity = extra;
                        }
                        else
                        {
                            Guid s = dm.SetId!.Value;
                            bool own = cur.Any(kv => kv.Key != Def && kv.Key != s && kv.Value > 0);
                            decimal curS = cur.GetValueOrDefault(s);
                            if (own && !request.Overwrite)
                            {
                                reason = ConstantHelper.Message.OrderMenuChangeOwn;
                            }
                            else if (mode == MenuChangeModeAll)
                            {
                                reason = curS == total ? ConstantHelper.Message.OrderMenuChangeSame : null;
                                after = new Dictionary<Guid, decimal> { [s] = total };
                                cell.Quantity = total;
                            }
                            else
                            {
                                var part = request.ListPart.Where(p => p.DeliveryLocationId == loc && (p.MealDate == null || p.MealDate.Value.Date == day.Date))
                                    .OrderByDescending(p => p.MealDate != null).FirstOrDefault();
                                decimal q = Math.Floor(part?.Quantity ?? 0m);
                                reason = q <= 0 ? ConstantHelper.Message.OrderMenuChangeNeedQty
                                    : q > total ? string.Format(ConstantHelper.Message.OrderMenuChangeOverTotal, DeliveryRules.Num(total))
                                    : curS == q && (!own || !request.Overwrite) ? ConstantHelper.Message.OrderMenuChangeSame
                                    : null;
                                after = new Dictionary<Guid, decimal> { [s] = q, [Def] = total - q };
                                if (!request.Overwrite)
                                {
                                    foreach (var kv in cur.Where(kv => kv.Key != Def && kv.Key != s))
                                    {
                                        after[kv.Key] = kv.Value;
                                        after[Def] -= kv.Value;
                                    }
                                }
                                if (reason == null && after[Def] < 0)
                                {
                                    reason = string.Format(ConstantHelper.Message.OrderMenuChangeOverTotal, DeliveryRules.Num(total));
                                }
                                cell.Quantity = q;
                            }
                            if (reason == null && after!.Count(kv => kv.Value > 0) > maxSets)
                            {
                                reason = string.Format(ConstantHelper.Message.OrderSetMaxPerMeal, maxSets);
                            }
                            // Toàn công ty tối đa 9 lựa chọn một bữa một ngày (gồm mặc định) – menu chưa là lựa chọn của ngày thì cần thêm 1.
                            if (reason == null && !day.Options.Any(o => o.SetId == s && o.OptionNo != day.DefaultNo))
                            {
                                var news = plannedNew.TryGetValue(day.Date, out var hs) ? hs : plannedNew[day.Date] = [];
                                if (!news.Contains(s) && day.Options.Count + news.Count + 1 > 9)
                                {
                                    reason = ConstantHelper.Message.OrderSetTooManyOptions;
                                }
                                else
                                {
                                    news.Add(s);
                                }
                            }
                        }
                    }
                    cell.Ok = reason == null;
                    cell.Reason = reason;
                    if (cell.Ok)
                    {
                        targets.Add(new MkTarget(loc, day.Date, cur, after!.Where(kv => kv.Value > 0 || kv.Key == Def).ToDictionary(kv => kv.Key, kv => kv.Value)));
                    }
                }
            }
            var ok = model.ListCell.Where(c => c.Ok).ToList();
            model.ChangeCount = ok.Count;
            model.SkipCount = model.ListCell.Count - ok.Count;
            model.PointCount = ok.Select(c => c.DeliveryLocationId).Distinct().Count();
            model.DayCount = ok.Select(c => c.MealDate).Distinct().Count();
            model.Portions = ok.Sum(c => c.Quantity);
            // Cảnh báo (không chặn): FC vượt mục tiêu theo giá khách; ngày đã có phiếu mua; điểm đã xác nhận; lấy số gợi ý.
            decimal target = _rules.Menu.FcWarnPct;
            var fcOver = model.ListDay.Where(d => d.SetId != null && d.FcPct > target && ok.Any(c => c.MealDate == d.MealDate)).GroupBy(d => d.SetName)
                .Select(g => $"{g.Key} {g.Max(x => x.FcPct)!.Value.ToString("0.#", CultureInfo.GetCultureInfo("vi-VN"))} %").ToList();
            if (fcOver.Count > 0)
            {
                model.ListWarning.Add(string.Format(ConstantHelper.Message.OrderMenuChangeFcOver, DeliveryRules.Num(target), string.Join(", ", fcOver)));
            }
            foreach (var day in state.Days.Where(d => d.Slips.Count > 0 && ok.Any(c => c.MealDate == d.Date)))
            {
                model.ListWarning.Add(string.Format(ConstantHelper.Message.OrderMenuChangeSlip, $"{ShortDay(day.Date)} {day.Date:dd/MM}", string.Join(", ", day.Slips.Take(3))));
            }
            int confirmed = ok.Where(c => state.Orders.GetValueOrDefault((c.DeliveryLocationId, c.MealDate))?.Status == OrderStatus.Confirmed).Select(c => c.DeliveryLocationId).Distinct().Count();
            if (confirmed > 0)
            {
                model.ListWarning.Add(string.Format(ConstantHelper.Message.OrderMenuChangeConfirmed, confirmed));
            }
            int sug = ok.Where(c => c.FromSuggestion).Select(c => c.DeliveryLocationId).Distinct().Count();
            if (sug > 0)
            {
                model.ListWarning.Add(string.Format(ConstantHelper.Message.OrderMenuChangeSuggestion, sug));
            }
            return (model, targets);
        }

        private async Task<(MkState? State, OrderMenuChangeModel? Model, List<MkTarget> Targets, string? Error)> PlanAsync(OrderMenuChangeRequest request, bool withMeta)
        {
            var (state, error) = await LoadMenuChangeStateAsync(request.CustomerId, request.WeekStart, request.MealType);
            if (state == null)
            {
                return (null, null, [], error);
            }
            var sets = await MenuSvc.SetOptionsForMealAsync(state.Meal);
            if (state.Lc)
            {
                // NLC-4 (D-229 h): lựa chọn của tuần đứng đầu danh sách (Menu phụ 1 trước).
                sets = [.. WeekOptionSets(state.Meal, state.Days.Select(d => d.Options)), .. sets];
            }
            var setIds = request.ListDay.Where(d => d.SetId != null && WeekOptionOfKey(d.SetId.Value) == null).Select(d => d.SetId!.Value).ToList();
            var check = setIds.Count == 0 ? [] : await MenuSvc.SetCopyCheckAsync(setIds);
            var (model, targets) = PlanMenuChange(state, request, sets, check);
            if (withMeta)
            {
                decimal? price = state.Days.Select(d => d.Price).FirstOrDefault(p => p is > 0);
                foreach (var s in sets)
                {
                    s.FcPct = price is > 0 && s.Cost is > 0 ? Math.Round(s.Cost.Value / price.Value * 100m, 1) : null;
                    s.Over = s.FcPct > _rules.Menu.FcWarnPct;
                }
                model.ListSet = sets;
                model.ListPrevious = await PreviousWeekSetsAsync(state);
            }
            return (state, model, targets, null);
        }

        /// <summary>D-227 b "Lấy menu tuần trước": từng ngày, menu khác mặc định khách ăn nhiều suất nhất ở cùng thứ tuần trước (mọi điểm giao).</summary>
        private async Task<List<OrderMenuChangeDayRequest>> PreviousWeekSetsAsync(MkState state)
        {
            var db = _unitOfWork.DbContext;
            DateTime prevFrom = state.Monday.AddDays(-7), prevTo = state.Monday;
            var rows = await (from o in db.Order.AsNoTracking()
                              join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                              where !o.IsDeleted && !l.IsDeleted && o.CustomerId == state.CustomerId && o.MealDate >= prevFrom && o.MealDate < prevTo && o.Status != OrderStatus.Cancelled
                                    && l.MealType == state.Meal && l.Quantity > 0 && l.MenuOptionNo > 1 && l.MenuId != null
                              select new { o.MealDate, MenuId = l.MenuId!.Value, l.MenuOptionNo, l.Quantity }).ToListAsync();
            var result = new List<OrderMenuChangeDayRequest>();
            foreach (var g in rows.GroupBy(r => r.MealDate.Date))
            {
                var map = await MenuOptionRules.ForMenusAsync(db, g.Select(r => r.MenuId), g.Key);
                // NLC-4 / NLC-5 (ROADMAP): lựa chọn 1 – 5 của tuần cũ không phải menu riêng – không lấy sang tuần này.
                var best = g.Select(r => (Set: MenuOptionRules.Of(map, r.MenuId, state.Meal).FirstOrDefault(o => o.OptionNo == r.MenuOptionNo && !o.IsWeekOption)?.SetId, r.Quantity))
                    .Where(x => x.Set != null).GroupBy(x => x.Set).OrderByDescending(x => x.Sum(y => y.Quantity)).FirstOrDefault();
                if (best != null)
                {
                    result.Add(new OrderMenuChangeDayRequest { MealDate = g.Key.AddDays(7), SetId = best.Key });
                }
            }
            return result;
        }

        /// <summary>Xem trước đổi menu cả khách – không ghi. Gọi không có ngày: chỉ trả ngày (menu mặc định, lý do khóa), điểm giao, menu chọn được, menu tuần trước.</summary>
        public async Task<IResult<OrderMenuChangeModel>> PreviewChangeMenu(OrderMenuChangeRequest request)
        {
            try
            {
                // KHT-ALL U10: thực đơn tuần chưa công bố → báo đúng lý do ngay khi mở hộp (trước đây hộp mở với "Chưa có món" ở mọi ngày, chỉ Áp dụng mới báo).
                if (await WeekPlanRules.CustomerMenuBlockAsync(_unitOfWork.DbContext, _rules, MondayOf(request.WeekStart), "đổi menu của khách") is { } menuBlock)
                {
                    return Result<OrderMenuChangeModel>.Fail(menuBlock);
                }
                var (state, model, targets, error) = await PlanAsync(request, request.ListDay.Count == 0);
                if (model == null)
                {
                    return Result<OrderMenuChangeModel>.Fail(error!);
                }
                MarkApproval(state!, model, targets);
                return Result<OrderMenuChangeModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PreviewChangeMenu: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Áp dụng đổi menu cả khách: kiểm lại từ đầu (cùng bộ kiểm Xem trước), ghi từng điểm giao, lưu lần đổi để Hoàn tác + việc nhắc báo khách.</summary>
        public async Task<IResult<OrderMenuChangeModel>> ApplyChangeMenu(OrderMenuChangeRequest request)
        {
            // KHT-4 / KHT-5 (D-228 e): đổi menu cả khách chỉ khi thực đơn tuần đã công bố; kế hoạch chờ duyệt → khóa.
            if ((await WeekPlanRules.CustomerMenuBlockAsync(_unitOfWork.DbContext, _rules, MondayOf(request.WeekStart), "đổi menu của khách") ?? await WeekPlanRules.SalesEditBlockAsync(_unitOfWork.DbContext, _rules, MondayOf(request.WeekStart))) is { } planBlock)
            {
                return Result<OrderMenuChangeModel>.Fail(planBlock);
            }
            await MenuChangeLock.WaitAsync();
            try
            {
                // Việc 1 – gửi yêu cầu: kiểm lại từ đầu (cùng bộ kiểm Xem trước) → các ô đổi được.
                var (state, model, targets, error) = await SubmitChangeMenuAsync(request);
                if (model == null)
                {
                    return Result<OrderMenuChangeModel>.Fail(error!);
                }
                // YCD-1 (D-230 k → q, s): ô phải xin Tổng giám đốc duyệt → gửi yêu cầu (đơn chưa đổi); ô dùng ngay (Sáng / Đêm đổi lựa chọn, về menu chính) → áp luôn.
                var (now, pending, submission, splitError) = await SplitForApprovalAsync(state!, model, targets, request.Reason);
                if (splitError != null)
                {
                    return Result<OrderMenuChangeModel>.Fail(splitError);
                }
                model.PendingCount = pending;
                model.SubmissionId = submission;
                if (now.Count == 0)
                {
                    return Result<OrderMenuChangeModel>.Success(model, string.Format(ConstantHelper.Message.MenuChangeSent, pending));
                }
                // Việc 2 – áp dụng.
                var applied = await ApplyMenuChangePlanAsync(state!, model, now);
                if (pending > 0 && applied.ResponseCode == (int)HttpStatusCode.OK)
                {
                    applied.ResponseMessage = applied.ResponseMessage + " " + string.Format(ConstantHelper.Message.MenuChangeSent, pending);
                }
                return applied;
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ApplyChangeMenu: ", ex.ToString()));
                throw;
            }
            finally
            {
                MenuChangeLock.Release();
            }
        }

        /// <summary>NLC-4: việc 1 của đổi menu – kiểm yêu cầu (không ghi). Không có ô nào đổi được → lỗi.</summary>
        private async Task<(MkState? State, OrderMenuChangeModel? Model, List<MkTarget> Targets, string? Error)> SubmitChangeMenuAsync(OrderMenuChangeRequest request)
        {
            var (state, model, targets, error) = await PlanAsync(request, false);
            if (model == null)
            {
                return (null, null, [], error);
            }
            return targets.Count == 0 ? (null, null, [], ConstantHelper.Message.OrderMenuChangeNothing) : (state, model, targets, null);
        }

        /// <summary>NLC-4: việc 2 của đổi menu – ghi từng điểm giao, lưu lần đổi để Hoàn tác + việc nhắc báo khách. Gọi trong <see cref="MenuChangeLock"/>.</summary>
        private async Task<IResult<OrderMenuChangeModel>> ApplyMenuChangePlanAsync(MkState state, OrderMenuChangeModel model, List<MkTarget> targets)
        {
            var written = await WriteMenuTargetsAsync(state!, targets, ConstantHelper.Message.OrderMenuChangeNote);
            foreach (var cell in model.ListCell.Where(c => c.Ok))
            {
                var w = written.GetValueOrDefault((cell.DeliveryLocationId, cell.MealDate));
                cell.Applied = w.Ok;
                cell.Error = w.Error;
            }
            model.AppliedCount = model.ListCell.Count(c => c.Applied);
            model.FailedCount = model.ListCell.Count(c => c.Ok && !c.Applied);
            var done = targets.Where(t => written.GetValueOrDefault((t.Loc, t.Day)).Ok).ToList();
            if (done.Count > 0)
            {
                var confirmed = done.Where(t => state!.Orders.GetValueOrDefault((t.Loc, t.Day))?.Status == OrderStatus.Confirmed).Select(t => t.Loc).Distinct().ToList();
                model.BatchId = await RecordMenuChangeAsync(state!, MenuChangeApply, done, confirmed, null);
            }
            string message = model.FailedCount == 0
                ? string.Format(ConstantHelper.Message.OrderMenuChangeDone, model.AppliedCount, model.SkipCount)
                : string.Format(ConstantHelper.Message.OrderMenuChangePartly, model.AppliedCount, model.FailedCount, model.SkipCount);
            return model.AppliedCount == 0 ? Result<OrderMenuChangeModel>.Fail(message) : Result<OrderMenuChangeModel>.Success(model, message);
        }

        /// <summary>
        /// D-227 i: Hoàn tác lần đổi – so trạng thái hiện tại với lúc vừa đổi; khác (có người sửa tiếp) → từ chối, nói rõ ô nào; ngày đã chốt → hết hiệu lực.
        /// Trả đúng menu trước khi đổi, kể cả menu riêng bị ghi đè.
        /// </summary>
        public async Task<IResult<OrderMenuChangeModel>> UndoChangeMenu(Guid batchId)
        {
            await MenuChangeLock.WaitAsync();
            using var bypass = AllowMenuWithoutApproval(); // YCD-1: trả đúng menu trước khi đổi – không phải xin duyệt lại
            try
            {
                var db = _unitOfWork.DbContext;
                var row = await db.AuditChange.AsNoTracking().FirstOrDefaultAsync(a => a.Id == batchId && a.EntityName == MenuChangeEntity && a.Action == MenuChangeApply && !a.IsDeleted);
                var batch = row?.Changes == null ? null : JsonSerializer.Deserialize<MenuChangeBatch>(row.Changes);
                if (batch == null)
                {
                    return Result<OrderMenuChangeModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                if (await db.AuditChange.AsNoTracking().AnyAsync(a => a.EntityName == MenuChangeEntity && a.Action == MenuChangeUndo && a.IdChange == batch.CustomerId && a.Changes!.Contains(batchId.ToString())))
                {
                    return Result<OrderMenuChangeModel>.Fail(ConstantHelper.Message.OrderMenuChangeUndone);
                }
                var (state, error) = await LoadMenuChangeStateAsync(batch.CustomerId, batch.WeekStart, batch.MealType);
                if (state == null)
                {
                    return Result<OrderMenuChangeModel>.Fail(error!);
                }
                var names = state.Points.ToDictionary(p => p.Id, p => p.Name);
                var changed = new List<string>();
                var locked = new List<string>();
                var targets = new List<MkTarget>();
                foreach (var c in batch.Cells)
                {
                    var day = state.Days.First(d => d.Date == c.Day.Date);
                    var order = state.Orders.GetValueOrDefault((c.Loc, day.Date));
                    string where = $"{names.GetValueOrDefault(c.Loc)} {ShortDay(day.Date)} {day.Date:dd/MM}";
                    if (day.Reason != null || (order != null && order.Status is not (OrderStatus.Draft or OrderStatus.Submitted or OrderStatus.Confirmed)))
                    {
                        locked.Add(where);
                        continue;
                    }
                    var cur = CurrentOf(day, order);
                    var after = c.After.ToDictionary(x => x.SetId ?? Def, x => x.Quantity);
                    if (!SameMenus(cur, after))
                    {
                        changed.Add(where);
                        continue;
                    }
                    targets.Add(new MkTarget(c.Loc, day.Date, cur, c.Before.ToDictionary(x => x.SetId ?? Def, x => x.Quantity)));
                }
                if (changed.Count > 0)
                {
                    return Result<OrderMenuChangeModel>.Fail(string.Format(ConstantHelper.Message.OrderMenuChangeUndoEdited, string.Join(", ", changed.Take(5)) + (changed.Count > 5 ? $" … (+{changed.Count - 5})" : string.Empty)));
                }
                if (targets.Count == 0)
                {
                    return Result<OrderMenuChangeModel>.Fail(string.Format(ConstantHelper.Message.OrderMenuChangeUndoLocked, string.Join(", ", locked.Take(5))));
                }
                var written = await WriteMenuTargetsAsync(state, targets, ConstantHelper.Message.OrderMenuChangeUndoNote);
                var done = targets.Where(t => written.GetValueOrDefault((t.Loc, t.Day)).Ok).ToList();
                await RecordMenuChangeAsync(state, MenuChangeUndo, done, [], batchId);
                var model = new OrderMenuChangeModel
                {
                    CustomerId = state.CustomerId, CustomerName = state.CustomerName, WeekStart = state.Monday, MealType = state.Meal, MealName = MenuService.MealName(state.Meal),
                    AppliedCount = done.Count, FailedCount = targets.Count - done.Count, SkipCount = locked.Count,
                    ListCell = [.. targets.Select(t => new OrderMenuChangeCellModel { DeliveryLocationId = t.Loc, LocationName = names.GetValueOrDefault(t.Loc), MealDate = t.Day, Ok = true,
                        Applied = written.GetValueOrDefault((t.Loc, t.Day)).Ok, Error = written.GetValueOrDefault((t.Loc, t.Day)).Error })],
                };
                if (locked.Count > 0)
                {
                    model.ListWarning.Add(string.Format(ConstantHelper.Message.OrderMenuChangeUndoLocked, string.Join(", ", locked.Take(5))));
                }
                string message = string.Format(ConstantHelper.Message.OrderMenuChangeUndoDone, done.Count);
                return done.Count == 0 ? Result<OrderMenuChangeModel>.Fail(written.Values.Select(w => w.Error).FirstOrDefault(e => e != null) ?? ConstantHelper.Message.InternalServer)
                    : Result<OrderMenuChangeModel>.Success(model, message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoChangeMenu: ", ex.ToString()));
                throw;
            }
            finally
            {
                MenuChangeLock.Release();
            }
        }

        /// <summary>Lần đổi menu gần nhất (mọi bữa) của khách trong tuần còn hoàn tác được (chưa hoàn tác) – dải Hoàn tác ở Đăng ký suất tuần.</summary>
        public async Task<IResults<OrderMenuChangeLastModel>> GetChangeMenuLast(Guid? customerId, DateTime weekStart)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime monday = MondayOf(weekStart), since = _clock.Now.AddDays(-14);
                var rows = await db.AuditChange.AsNoTracking()
                    .Where(a => a.EntityName == MenuChangeEntity && !a.IsDeleted && a.CreatedDate >= since && (customerId == null || a.IdChange == customerId))
                    .Select(a => new { a.Id, a.Action, a.Changes, a.CreatedDate, a.CreatedBy, a.IdChange }).ToListAsync();
                var undone = rows.Where(r => r.Action == MenuChangeUndo && r.Changes != null).Select(r => JsonSerializer.Deserialize<MenuChangeBatch>(r.Changes!)?.UndoOf).Where(x => x != null).ToHashSet();
                var list = new List<OrderMenuChangeLastModel>();
                foreach (var r in rows.Where(r => r.Action == MenuChangeApply && !undone.Contains(r.Id) && r.Changes != null).OrderByDescending(r => r.CreatedDate))
                {
                    var b = JsonSerializer.Deserialize<MenuChangeBatch>(r.Changes!);
                    if (b == null || b.WeekStart.Date != monday || b.SpecialRequestId != null || list.Any(x => x.CustomerId == b.CustomerId))
                    {
                        continue;
                    }
                    list.Add(new OrderMenuChangeLastModel { BatchId = r.Id, CustomerId = b.CustomerId, CustomerName = b.CustomerName, WeekStart = monday, MealType = b.MealType, MealName = MenuService.MealName(b.MealType), CellCount = b.Cells.Count, At = r.CreatedDate, ByName = await UserNameAsync(r.CreatedBy ?? Guid.Empty) });
                }
                return Results<OrderMenuChangeLastModel>.Success(list, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetChangeMenuLast: ", ex.ToString()));
                throw;
            }
        }

        private async Task<string?> UserNameAsync(Guid userId)
            => await (from u in _unitOfWork.DbContext.User.AsNoTracking()
                      where u.Id == userId
                      select u.UserName).FirstOrDefaultAsync();

        private static string ShortDay(DateTime d) => DayCodes[((int)d.DayOfWeek + 6) % 7];

        private static bool SameMenus(Dictionary<Guid, decimal> a, Dictionary<Guid, decimal> b)
        {
            var x = a.Where(kv => kv.Value != 0).ToDictionary(kv => kv.Key, kv => kv.Value);
            var y = b.Where(kv => kv.Value != 0).ToDictionary(kv => kv.Key, kv => kv.Value);
            return x.Count == y.Count && x.All(kv => y.TryGetValue(kv.Key, out var v) && v == kv.Value);
        }

        /// <summary>
        /// Ghi đích từng ô: mỗi điểm giao một lần <see cref="SaveWeek"/> (đơn chưa có → Nháp; đơn có → sửa dòng, trạng thái giữ vì tổng bữa không đổi);
        /// menu chưa là lựa chọn của ngày → thêm lựa chọn (dùng chung giữa các khách). Lỗi một điểm chỉ đánh dấu ô của điểm đó. Ghi Lịch sử đơn từng điểm.
        /// </summary>
        private async Task<Dictionary<(Guid Loc, DateTime Day), (bool Ok, string? Error)>> WriteMenuTargetsAsync(MkState state, List<MkTarget> targets, string note)
        {
            var result = new Dictionary<(Guid, DateTime), (bool, string?)>();
            var touchedDays = new HashSet<(Guid MenuId, DateTime Day)>();
            var setNames = new Dictionary<Guid, string?>();
            foreach (var group in targets.GroupBy(t => t.Loc))
            {
                try
                {
                    var cells = new List<OrderWeekCellRequest>();
                    var texts = new List<(DateTime Day, string Text)>();
                    foreach (var t in group)
                    {
                        var day = state.Days.First(d => d.Date == t.Day);
                        var order = state.Orders.GetValueOrDefault((t.Loc, t.Day));
                        var lines = order?.Lines ?? [];
                        Guid cm = day.Meal!.Id;
                        var defLine = lines.FirstOrDefault(l => (l.OptionNo ?? day.DefaultNo) == day.DefaultNo);
                        Guid? shift = defLine?.ShiftId ?? lines.FirstOrDefault()?.ShiftId ?? state.DefaultShiftId;
                        cells.Add(new OrderWeekCellRequest { MealDate = t.Day, ContractMealId = defLine?.ContractMealId ?? cm, ShiftId = shift, MenuOptionNo = defLine != null ? defLine.OptionNo : day.DefaultNo, Quantity = t.After.GetValueOrDefault(Def) });
                        // Dòng menu thêm hiện có: số mới (không còn trong đích → 0 = bỏ dòng).
                        foreach (var l in lines.Where(l => (l.OptionNo ?? day.DefaultNo) != day.DefaultNo))
                        {
                            int no = l.OptionNo!.Value;
                            Guid key = day.Options.FirstOrDefault(o => o.OptionNo == no)?.SetId ?? OrphanKey(no);
                            cells.Add(new OrderWeekCellRequest { MealDate = t.Day, ContractMealId = l.ContractMealId ?? cm, ShiftId = l.ShiftId, MenuOptionNo = no, Quantity = t.After.GetValueOrDefault(key) });
                        }
                        // Menu đích chưa có dòng → lựa chọn của thực đơn tuần (có sẵn / thêm mới).
                        foreach (var (set, qty) in t.After.Where(kv => kv.Key != Def && kv.Value > 0))
                        {
                            Guid s = set;
                            if (lines.Any(l => l.OptionNo is int n && n != day.DefaultNo && OrphanKey(n) == s))
                            {
                                continue; // lựa chọn không còn menu nguồn: đã ghi ở vòng dòng hiện có
                            }
                            var have = day.Options.FirstOrDefault(o => o.SetId == s && o.OptionNo != day.DefaultNo);
                            if (have != null && lines.Any(l => l.OptionNo == have.OptionNo))
                            {
                                continue;
                            }
                            int optionNo;
                            if (have != null)
                            {
                                optionNo = have.OptionNo;
                            }
                            else
                            {
                                var (opt, _, optError) = await MenuSvc.EnsureSetOptionAsync(day.MenuId!.Value, state.Meal, t.Day, s);
                                if (optError != null)
                                {
                                    throw new MenuChangeCellException(t.Day, optError);
                                }
                                optionNo = opt!.Value;
                                day.Options.Add(new MkOption(optionNo, s, null, null, 0m));
                            }
                            cells.Add(new OrderWeekCellRequest { MealDate = t.Day, ContractMealId = cm, ShiftId = shift, MenuOptionNo = optionNo, Quantity = qty });
                        }
                        touchedDays.Add((day.MenuId ?? Guid.Empty, t.Day));
                        foreach (var s in t.After.Keys.Concat(t.Before.Keys).Where(k => k != Def).Where(k => !setNames.ContainsKey(k)))
                        {
                            setNames[s] = day.Options.FirstOrDefault(o => o.SetId == s)?.SetName
                                ?? await _unitOfWork.DbContext.Menu.AsNoTracking().Where(m => m.Id == s).Select(m => m.Name).FirstOrDefaultAsync();
                        }
                        string Desc(Dictionary<Guid, decimal> m) => string.Join(" · ", m.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key != Def)
                            .Select(kv => $"{(kv.Key == Def ? (state.Lc ? MenuService.OptionName(state.Meal, day.DefaultNo).ToLowerInvariant() : "mặc định") : setNames.GetValueOrDefault(kv.Key) ?? "menu")} {DeliveryRules.Num(kv.Value)}"));
                        texts.Add((t.Day, $"{note}: {MenuService.MealName(state.Meal)} {Desc(t.Before)} → {Desc(t.After)}"));
                    }
                    var saved = await SaveWeek(new OrderWeekSaveRequest { CustomerId = state.CustomerId, DeliveryLocationId = group.Key, WeekStart = state.Monday, ListCell = cells });
                    foreach (var t in group)
                    {
                        var d = saved.Data?.ListDay.FirstOrDefault(x => x.MealDate == t.Day);
                        bool ok = saved.ResponseCode == (int)HttpStatusCode.OK && d != null && d.Action is not (WeekError or WeekSkipped or WeekApproval);
                        result[(t.Loc, t.Day)] = (ok, ok ? null : d?.Message ?? saved.ResponseMessage);
                        if (ok && d!.OrderId is { } orderId)
                        {
                            AddOrderLog(orderId, MenuChangeEntity, texts.First(x => x.Day == t.Day).Text);
                        }
                    }
                    await _unitOfWork.DbContext.SaveChangesAsync();
                }
                catch (MenuChangeCellException ex)
                {
                    foreach (var t in group)
                    {
                        result[(t.Loc, t.Day)] = (false, t.Day == ex.Day ? ex.Message : ConstantHelper.Message.OrderMenuChangePointFailed);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(string.Concat("[", GetType().Name, "]", " WriteMenuTargets ", group.Key.ToString(), ": ", ex.ToString()));
                    _unitOfWork.DbContext.ChangeTracker.Clear();
                    foreach (var t in group)
                    {
                        result[(t.Loc, t.Day)] = (false, ConstantHelper.Message.OrderMenuChangePointFailed);
                    }
                }
            }
            // Lựa chọn thêm mà không còn dòng đơn nào dùng (điểm lỗi / menu bị thay) → bỏ.
            foreach (var (menuId, day) in touchedDays.Where(x => x.MenuId != Guid.Empty))
            {
                await MenuSvc.CleanupSetOptionsAsync(menuId, day);
            }
            return result;
        }

        private sealed class MenuChangeCellException(DateTime day, string message) : Exception(message)
        {
            public DateTime Day { get; } = day;
        }

        // ------------------------------------------------------------------ lần đổi (AuditChange – sổ chỉ ghi thêm)
        public sealed class MenuChangeBatch
        {
            public Guid CustomerId { get; set; }
            public string? CustomerName { get; set; }
            public DateTime WeekStart { get; set; }
            public string MealType { get; set; } = string.Empty;
            public List<Guid> Confirmed { get; set; } = [];
            public Guid? UndoOf { get; set; }
            /// <summary>YCD-1: lần đổi do áp yêu cầu đã được Tổng giám đốc duyệt – hoàn tác qua yêu cầu (Hoàn tác / Bỏ yêu cầu), không qua dải Hoàn tác.</summary>
            public Guid? SpecialRequestId { get; set; }
            public List<MenuChangeBatchCell> Cells { get; set; } = [];
        }

        public sealed class MenuChangeBatchCell
        {
            public Guid Loc { get; set; }
            public DateTime Day { get; set; }
            public List<MenuChangeBatchQty> Before { get; set; } = [];
            public List<MenuChangeBatchQty> After { get; set; } = [];
        }

        public sealed class MenuChangeBatchQty
        {
            public Guid? SetId { get; set; }
            public decimal Quantity { get; set; }
        }

        private async Task<Guid> RecordMenuChangeAsync(MkState state, string action, List<MkTarget> cells, List<Guid> confirmed, Guid? undoOf, Guid? specialRequestId = null)
        {
            var actor = _services.GetService(typeof(ICurrentActor)) as ICurrentActor;
            var batch = new MenuChangeBatch
            {
                CustomerId = state.CustomerId, CustomerName = state.CustomerName, WeekStart = state.Monday, MealType = state.Meal, Confirmed = confirmed, UndoOf = undoOf, SpecialRequestId = specialRequestId,
                Cells = [.. cells.Select(t => new MenuChangeBatchCell
                {
                    Loc = t.Loc, Day = t.Day,
                    Before = [.. t.Before.Select(kv => new MenuChangeBatchQty { SetId = kv.Key == Def ? null : kv.Key, Quantity = kv.Value })],
                    After = [.. t.After.Select(kv => new MenuChangeBatchQty { SetId = kv.Key == Def ? null : kv.Key, Quantity = kv.Value })],
                })],
            };
            var row = new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = state.CustomerId, EntityName = MenuChangeEntity, Action = action, Changes = JsonSerializer.Serialize(batch),
                CreatedDate = _clock.Now, CreatedBy = actor?.Actor?.UserId ?? Guid.Empty, IsDeleted = false,
            };
            _unitOfWork.DbContext.AuditChange.Add(row);
            await _unitOfWork.DbContext.SaveChangesAsync();
            return row.Id;
        }

        /// <summary>Lần đổi (chưa hoàn tác) của các khách từ <paramref name="since"/> – việc nhắc Kinh doanh báo khách (MyTaskService).</summary>
        public static async Task<List<(Guid Id, DateTime At, Guid By, MenuChangeBatch Batch)>> MenuChangeBatchesAsync(Data.Connection.DatabaseContext db, DateTime since)
        {
            var rows = await db.AuditChange.AsNoTracking().Where(a => a.EntityName == MenuChangeEntity && !a.IsDeleted && a.CreatedDate >= since)
                .Select(a => new { a.Id, a.Action, a.Changes, a.CreatedDate, a.CreatedBy }).ToListAsync();
            var parsed = rows.Where(r => r.Changes != null).Select(r => (r.Id, r.Action, r.CreatedDate, r.CreatedBy, Batch: JsonSerializer.Deserialize<MenuChangeBatch>(r.Changes!))).Where(r => r.Batch != null).ToList();
            var undone = parsed.Where(r => r.Action == MenuChangeUndo).Select(r => r.Batch!.UndoOf).ToHashSet();
            return [.. parsed.Where(r => r.Action == MenuChangeApply && !undone.Contains(r.Id)).Select(r => (r.Id, r.CreatedDate, r.CreatedBy ?? Guid.Empty, r.Batch!))];
        }
    }
}

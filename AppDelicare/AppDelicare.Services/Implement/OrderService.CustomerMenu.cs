using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// YCD-2 (D-230 u, v; mockup dinh-luong-mon bước 3): lưới "Khách hàng và món ăn" của Kế hoạch tuần – một bữa, khách → điểm giao → 7 ngày.
    /// Đọc lại đúng các nguồn mà hộp Đổi menu dùng (<see cref="LoadMenuChangeStateAsync"/>: lựa chọn từng ngày, giá, dòng đơn theo lựa chọn) để hai nơi không lệch nhau;
    /// định lượng chuẩn theo bản công thức hiệu lực (<see cref="DishPortionRules.SizesAsync"/>), định lượng đã duyệt / đang xin từ <c>MealSpecialRequest</c>.
    /// Không ghi gì.
    /// </summary>
    public partial class OrderService
    {
        private static readonly string[] CmMeals = ["SANG", "TRUA", "TOI", "DEM"];

        public async Task<IResult<OrderCustomerMenuModel>> GetCustomerMenu(DateTime weekStart, string? mealType, Guid? branchId)
        {
            var result = new Result<OrderCustomerMenuModel>();
            DateTime monday = MondayOf(weekStart);
            var ov = (await WeekOverviewCoreAsync(new OrderWeekOverviewRequest { WeekStart = monday, BranchId = branchId }, null, false, true)).Data;
            if (ov == null)
            {
                result.ResponseCode = (int)HttpStatusCode.BadRequest;
                result.ResponseMessage = ConstantHelper.Message.ModelStateMessage;
                return result;
            }
            var meals = ov.ListMealType.Where(m => CmMeals.Contains(m)).ToList();
            string meal = (mealType ?? string.Empty).Trim().ToUpperInvariant();
            if (!meals.Contains(meal))
            {
                meal = meals.Contains("TRUA") ? "TRUA" : meals.FirstOrDefault() ?? "TRUA";
            }
            var model = new OrderCustomerMenuModel
            {
                WeekStart = monday, MealType = meal, MealName = MenuService.MealName(meal), ListMealType = meals, Immediate = meal is "SANG" or "DEM",
                PortionOn = _rules.DishPortion.Enabled, FcWarnPct = _rules.Menu.FcWarnPct, ListDate = [.. Enumerable.Range(0, 7).Select(i => monday.AddDays(i))],
            };
            var db = _unitOfWork.DbContext;
            var reqs = await db.MealSpecialRequest.AsNoTracking()
                .Where(r => !r.IsDeleted && r.WeekStart == monday && r.MealType == meal
                    && (r.Status == MealSpecialRequestStatus.Pending || r.Status == MealSpecialRequestStatus.Approved || r.Status == MealSpecialRequestStatus.Rejected))
                .ToListAsync();
            // KHT-FIX-3 (D-232 n): FC của ô cộng nguyên liệu thêm của định lượng ĐÃ DUYỆT – cùng nguồn, cùng phép tính với bước 4; yêu cầu còn chờ tính riêng ("nếu duyệt").
            var specials = _services.GetService(typeof(IMealSpecialRequestService)) as IMealSpecialRequestService;
            var approvedPortions = specials == null || !reqs.Any(r => r.Status == MealSpecialRequestStatus.Approved) ? [] : (await specials.ApprovedPortionsAsync(monday)).Where(x => x.MealType == meal).ToList();
            var pendingPortions = specials == null || !reqs.Any(r => r.Status == MealSpecialRequestStatus.Pending) ? [] : (await specials.ApprovedPortionsAsync(monday, true)).Where(x => x.MealType == meal).ToList();
            var units = await DishPortionRules.LoadUnitsAsync(db);
            var unitNames = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => (u.Name ?? u.Code ?? string.Empty).ToLowerInvariant());
            var sizeCache = new Dictionary<DateTime, Dictionary<Guid, decimal>>();
            var dishInfo = new Dictionary<Guid, (Guid? Unit, decimal? Std)>();
            var menuNames = new Dictionary<Guid, string?>();
            // D-232 (n): cùng tập suất với bước 2 – ngày chưa có đơn lấy số gợi ý.
            var suggestions = ov.ListPart.Where(x => x.Suggested && x.MealType == meal).GroupBy(x => (x.DeliveryLocationId, x.Day)).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
            int fcOver = 0;
            var mkCache = new MkCache { GridOnly = true };
            await PrefetchMenuChangeAsync(mkCache, [.. ov.ListCustomer.Where(c => c.ListPoint.Any(p => p.ListMealRow.Any(r => string.Equals(r.MealType, meal, StringComparison.OrdinalIgnoreCase)))).Select(c => c.CustomerId)], monday, meal);
            foreach (var c in ov.ListCustomer)
            {
                var pts = c.ListPoint.Where(p => p.ListMealRow.Any(r => string.Equals(r.MealType, meal, StringComparison.OrdinalIgnoreCase))).ToList();
                if (pts.Count == 0)
                {
                    continue;
                }
                var (state, _) = await LoadMenuChangeStateAsync(c.CustomerId, monday, meal, mkCache);
                if (state == null)
                {
                    continue;
                }
                model.LcWeek |= state.Lc;
                var cm = new OrderCustomerMenuCustomerModel { CustomerId = c.CustomerId, CustomerName = c.CustomerName, ListTotal = [.. Enumerable.Repeat(0m, 7)] };
                // Món + định lượng chuẩn của mọi lựa chọn trong tuần (đọc một lần cho mỗi ngày).
                var ids = state.Days.SelectMany(d => d.Options).SelectMany(o => o.Dishes ?? []).Select(d => d.DishId).Distinct().Where(id => !dishInfo.ContainsKey(id)).ToList();
                if (ids.Count > 0)
                {
                    foreach (var d in await db.Dish.AsNoTracking().Where(d => ids.Contains(d.Id)).Select(d => new { d.Id, d.DefaultUnitId, d.StandardServingSize }).ToListAsync())
                    {
                        dishInfo[d.Id] = (d.DefaultUnitId, d.StandardServingSize);
                    }
                }
                foreach (var day in state.Days)
                {
                    if (!sizeCache.TryGetValue(day.Date, out var sizes))
                    {
                        var all = state.Days.Where(x => x.Date == day.Date).SelectMany(x => x.Options).SelectMany(o => o.Dishes ?? []).Select(d => d.DishId).Distinct().ToList();
                        sizes = await DishPortionRules.SizesAsync(db, all, day.Date);
                        sizeCache[day.Date] = sizes;
                    }
                    else
                    {
                        var miss = day.Options.SelectMany(o => o.Dishes ?? []).Select(d => d.DishId).Where(id => !sizes.ContainsKey(id)).Distinct().ToList();
                        if (miss.Count > 0)
                        {
                            foreach (var kv in await DishPortionRules.SizesAsync(db, miss, day.Date))
                            {
                                sizes[kv.Key] = kv.Value;
                            }
                        }
                    }
                    cm.ListDay.Add(new OrderCustomerMenuDayModel
                    {
                        Date = day.Date, Reason = day.Reason, UnitPrice = day.Price,
                        ListOption = [.. day.Options.Select(o => new OrderCustomerMenuOptionModel
                        {
                            SetId = o.OptionNo == day.DefaultNo ? null : o.SetId, OptionNo = o.OptionNo, Name = OptName(o, day, meal), IsDefault = o.OptionNo == day.DefaultNo,
                            IsWeekOption = o.SetId is { } k && WeekOptionOfKey(k) != null, FcPct = Fc(o.Cost, day.Price),
                            ListDish = [.. (o.Dishes ?? []).Select(d => DishOf(d, sizes, dishInfo, units, unitNames))],
                        })],
                    });
                }
                foreach (var p in pts)
                {
                    var row = p.ListMealRow.First(r => string.Equals(r.MealType, meal, StringComparison.OrdinalIgnoreCase));
                    var pr = reqs.Where(r => r.DeliveryLocationId == p.DeliveryLocationId).ToList();
                    var pm = new OrderCustomerMenuPointModel
                    {
                        DeliveryLocationId = p.DeliveryLocationId, LocationName = p.LocationName, UnitPrice = row.UnitPrice, Confirmed = p.ConfirmState == "CONFIRMED",
                    };
                    var last = pr.OrderByDescending(r => r.DecidedAt ?? r.CreatedDate).FirstOrDefault();
                    (pm.RequestState, pm.RequestStateName, pm.DecisionNote) = pr.Any(r => r.Status == MealSpecialRequestStatus.Pending) ? (MealSpecialRequestStatus.Pending, "Chờ TGĐ duyệt", null)
                        : last?.Status == MealSpecialRequestStatus.Rejected ? (MealSpecialRequestStatus.Rejected, "TGĐ không duyệt", last.DecisionNote)
                        : last?.Status == MealSpecialRequestStatus.Approved ? (MealSpecialRequestStatus.Approved, "TGĐ đã duyệt", null) : ((string?)null, (string?)null, (string?)null);
                    pm.ListPendingId = [.. pr.Where(r => r.Status == MealSpecialRequestStatus.Pending).Select(r => r.Id)];
                    for (int i = 0; i < 7; i++)
                    {
                        var day = state.Days[i];
                        var order = state.Orders.GetValueOrDefault((p.DeliveryLocationId, day.Date));
                        var cur = CurrentOf(day, order);
                        decimal total = cur.Values.Sum();
                        decimal suggested = order != null ? 0m : suggestions.GetValueOrDefault((p.DeliveryLocationId, i));
                        // Ô mới có số gợi ý (chưa có đơn): vẫn hiện món và FC của menu chính – bước 4 đang tính tiền đúng số suất này.
                        if (suggested > 0 && cur.Count == 0 && day.Default != null)
                        {
                            cur[Def] = 0m;
                        }
                        var cell = new OrderCustomerMenuCellModel { Date = day.Date, Quantity = total, Suggested = suggested, Reason = day.Reason };
                        var sizes = sizeCache.GetValueOrDefault(day.Date) ?? [];
                        var dayReqs = pr.Where(r => r.MealDate.Date == day.Date).ToList();
                        foreach (var (key, qty) in cur.OrderByDescending(kv => kv.Key == Def).ThenByDescending(kv => kv.Value))
                        {
                            if (qty <= 0 && key != Def)
                            {
                                continue;
                            }
                            var opt = key == Def ? day.Default : day.Options.FirstOrDefault(o => o.SetId == key);
                            if (opt == null && key != Def && WeekOptionOfKey(key) is null)
                            {
                                continue;
                            }
                            var part = new OrderCustomerMenuPartModel
                            {
                                SetId = key == Def ? null : key, OptionNo = opt?.OptionNo ?? day.DefaultNo, Name = opt == null ? MenuService.OptionName(meal, WeekOptionOfKey(key) ?? 1) : OptName(opt, day, meal),
                                IsDefault = key == Def, Quantity = qty, FcPct = Fc(opt?.Cost ?? 0m, day.Price),
                            };
                            foreach (var d in opt?.Dishes ?? [])
                            {
                                var dm = DishOf(d, sizes, dishInfo, units, unitNames);
                                var ok = dayReqs.FirstOrDefault(r => r.RequestType == MealSpecialRequestType.Portion && r.DishId == d.DishId && r.Status == MealSpecialRequestStatus.Approved);
                                var wait = dayReqs.FirstOrDefault(r => r.RequestType == MealSpecialRequestType.Portion && r.DishId == d.DishId && r.Status == MealSpecialRequestStatus.Pending);
                                string unit = dm.ByPiece ? UnitOf(d.DishId, dishInfo, unitNames) : "g";
                                part.ListDish.Add(new OrderCustomerMenuPartDishModel
                                {
                                    DishId = d.DishId, DishName = d.DishName, Changed = ok?.RequestedSize != null,
                                    SizeText = ok?.RequestedSize is { } z ? DishPortionRules.Text(z, unit) : dm.SizeText,
                                    PendingText = wait?.RequestedSize is { } w ? DishPortionRules.Text(w, unit) : null,
                                });
                            }
                            cell.ListPart.Add(part);
                        }
                        var waitMenu = dayReqs.FirstOrDefault(r => r.RequestType == MealSpecialRequestType.Menu && r.Status == MealSpecialRequestStatus.Pending);
                        if (waitMenu != null)
                        {
                            string name = waitMenu.TargetOptionNo is { } no && no < MenuService.CustomerOptionMin && waitMenu.TargetMenuId == null ? MenuService.OptionName(meal, no)
                                : waitMenu.TargetMenuId is { } mid ? await MenuNameAsync(mid, menuNames) ?? "menu khác" : "menu khác";
                            cell.PendingMenu = waitMenu.Portions is > 0 ? $"{name} · {ProductionRules.NumVi(waitMenu.Portions.Value)} suất" : name;
                        }
                        // FC của ô = nguyên liệu các menu đang ăn (theo số suất) + định lượng đã duyệt, chia doanh thu (menu chính khi chưa có số).
                        var parts = cell.ListPart.Where(x => x.FcPct != null).Select(x => (x.Quantity, Cost: CostOf(x.SetId))).ToList();
                        decimal w2 = parts.Sum(x => x.Quantity);
                        cell.FcPct = parts.Count == 0 ? null : w2 > 0 ? Fc((parts.Sum(x => x.Cost * x.Quantity) + ExtraOf(false)) / w2, day.Price) : cell.ListPart.First(x => x.FcPct != null).FcPct;
                        bool waitPortion = pendingPortions.Any(x => x.DeliveryLocationId == p.DeliveryLocationId && x.MealDate == day.Date);
                        var target = waitMenu == null ? null : day.Options.FirstOrDefault(o => waitMenu.TargetMenuId is { } mid ? o.SetId == mid : o.OptionNo == waitMenu.TargetOptionNo);
                        if (w2 > 0 && parts.Count > 0 && (waitPortion || target is { Cost: > 0 }))
                        {
                            // KHT-FIX-3: "một phần" = TỔNG suất ở menu đích, lấy thêm từ menu chính – cùng cách áp khi duyệt và cùng số với thẻ duyệt.
                            decimal std = parts.Sum(x => x.Cost * x.Quantity), menuCost = target is not { Cost: > 0 } ? std
                                : waitMenu!.Portions is not { } goal ? w2 * target.Cost
                                : std + Math.Clamp(goal - cell.ListPart.Where(x => x.OptionNo == target.OptionNo).Sum(x => x.Quantity), 0m, cell.ListPart.Where(x => x.OptionNo == day.DefaultNo).Sum(x => x.Quantity))
                                    * (target.Cost - CostOf(null));
                            cell.PendingFcPct = Fc((menuCost + ExtraOf(true)) / w2, day.Price);
                        }

                        decimal CostOf(Guid? setId) => (setId == null ? day.Default : day.Options.FirstOrDefault(o => o.SetId == setId))?.Cost ?? 0m;

                        // Nguyên liệu thêm của ô; tính cả yêu cầu chờ thì yêu cầu chờ thay cho định lượng đã duyệt của cùng món.
                        decimal ExtraOf(bool withPending)
                        {
                            var ok = approvedPortions.Where(x => x.DeliveryLocationId == p.DeliveryLocationId && x.MealDate == day.Date).ToList();
                            if (withPending)
                            {
                                var wait = pendingPortions.Where(x => x.DeliveryLocationId == p.DeliveryLocationId && x.MealDate == day.Date).ToList();
                                ok = [.. ok.Where(x => wait.All(y => y.DishId != x.DishId)), .. wait];
                            }
                            return ok.Sum(x => x.ExtraPerMeal * Math.Min(x.Portions ?? total, total));
                        }
                        if (cell.FcPct > _rules.Menu.FcWarnPct && total + suggested > 0)
                        {
                            fcOver++;
                        }
                        pm.ListCell.Add(cell);
                        pm.Total += total + suggested;
                        cm.ListTotal[i] += total + suggested;
                    }
                    pm.TypicalQuantity = pm.ListCell.Select(x => x.Quantity + x.Suggested).DefaultIfEmpty(0m).Max();
                    cm.Total += pm.Total;
                    cm.ListPoint.Add(pm);
                    if (pr.Count > 0)
                    {
                        model.RequestPoints++;
                    }
                    if (pm.RequestState == MealSpecialRequestStatus.Pending)
                    {
                        model.PendingPoints++;
                    }
                }
                if (cm.ListPoint.Count > 0)
                {
                    model.ListCustomer.Add(cm);
                }
            }
            model.PendingCount = reqs.Count(r => r.Status == MealSpecialRequestStatus.Pending);
            model.RequestCount = reqs.Select(r => r.SubmissionId).Distinct().Count();
            model.FcOverCells = fcOver;
            result.Data = model;
            result.ResponseCode = (int)HttpStatusCode.OK;
            result.ResponseMessage = ConstantHelper.Message.GetAllSuccessfully;
            return result;
        }

        private static decimal? Fc(decimal cost, decimal? price) => price is > 0 && cost > 0 ? Math.Round(cost / price.Value * 100m, 1) : null;

        private static string? OptName(MkOption o, MkDay day, string meal)
            => o.SetId is { } k && WeekOptionOfKey(k) is { } no ? MenuService.OptionName(meal, no) : o.OptionNo == day.DefaultNo ? (o.SetName ?? MenuService.OptionName(meal, 1)) : o.SetName ?? MenuService.OptionName(meal, o.OptionNo);

        private static string UnitOf(Guid dishId, Dictionary<Guid, (Guid? Unit, decimal? Std)> info, Dictionary<Guid, string> names)
            => info.TryGetValue(dishId, out var i) && i.Unit is { } u && names.TryGetValue(u, out var n) && n.Length > 0 ? n : "cái";

        private static OrderCustomerMenuDishModel DishOf(MenuOptionDishModel d, Dictionary<Guid, decimal> sizes, Dictionary<Guid, (Guid? Unit, decimal? Std)> info,
            DishPortionRules.Units units, Dictionary<Guid, string> names)
        {
            var i = info.GetValueOrDefault(d.DishId);
            bool piece = units.IsCount(i.Unit);
            decimal? size = sizes.TryGetValue(d.DishId, out decimal s) ? s : i.Std is > 0 ? i.Std : null;
            return new OrderCustomerMenuDishModel
            {
                DishId = d.DishId, DishName = d.DishName, IsMain = d.IsMain, Size = size, ByPiece = piece,
                SizeText = size is { } z ? DishPortionRules.Text(z, piece ? UnitOf(d.DishId, info, names) : "g") : null,
            };
        }

        private async Task<string?> MenuNameAsync(Guid id, Dictionary<Guid, string?> cache)
        {
            if (!cache.TryGetValue(id, out var n))
            {
                n = await _unitOfWork.DbContext.Menu.AsNoTracking().Where(m => m.Id == id).Select(m => m.Name ?? m.Code).FirstOrDefaultAsync();
                cache[id] = n;
            }
            return n;
        }
    }
}

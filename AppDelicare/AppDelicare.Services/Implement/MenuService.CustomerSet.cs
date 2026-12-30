using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// MENU-SET-3 (D-207 f, i): menu thêm theo khách = một lựa chọn (LC2..) của thực đơn tuần cho (ngày, bữa), chép món của menu + SourceMenuId.
    /// Hai khách thêm cùng menu cùng ngày → dùng chung một lựa chọn. Lựa chọn không còn dòng đơn nào → tự bỏ (xóa mềm MenuLine).
    /// </summary>
    public partial class MenuService
    {
        /// <summary>Menu Đang dùng gắn bữa <paramref name="mealType"/> (đủ công thức khóa) – để NV kinh doanh thêm cho điểm giao; FC tính ở nơi gọi theo giá khách.</summary>
        public async Task<List<MenuWeekSetOptionModel>> SetOptionsForMealAsync(string mealType)
        {
            string meal = (mealType ?? string.Empty).Trim().ToUpperInvariant();
            return (await SetCandidatesAsync()).Where(s => s.Usable && s.Meals.Contains(meal))
                .OrderBy(s => s.Name, StringComparer.CurrentCulture)
                .Select(s => new MenuWeekSetOptionModel { SetId = s.Id, Code = s.Code, Name = s.Name, ListDish = s.DishNames, Cost = s.Cost }).ToList();
        }

        /// <summary>TDM-7 (D-224 o): menu còn chép được không – menu ngừng / xóa, món ngừng dùng, món chưa có công thức khóa (nêu tên món).</summary>
        public async Task<Dictionary<Guid, (string? Name, List<string> Meals, string? Reason)>> SetCopyCheckAsync(IEnumerable<Guid> setIds)
        {
            var ids = setIds.Distinct().ToList();
            var db = _unitOfWork.DbContext;
            var sets = await db.Menu.AsNoTracking().Where(m => ids.Contains(m.Id) && m.MenuType == MenuSetRules.Type).Select(m => new { m.Id, m.Name, m.MealTypes, m.Status, m.IsDeleted }).ToListAsync();
            var lines = await db.MenuLine.AsNoTracking().Where(l => ids.Contains(l.MenuId) && !l.IsDeleted).Select(l => new { l.MenuId, l.DishId }).ToListAsync();
            var dishes = await SetDishesAsync(lines.Select(l => l.DishId));
            var result = new Dictionary<Guid, (string? Name, List<string> Meals, string? Reason)>();
            foreach (var id in ids)
            {
                var s = sets.FirstOrDefault(x => x.Id == id);
                if (s == null)
                {
                    result[id] = (null, [], ConstantHelper.Message.MenuSetStopped);
                    continue;
                }
                string? reason = s.IsDeleted || !(s.Status == MenuSetRules.Active || s.Status == MenuSetRules.OverCap) ? ConstantHelper.Message.MenuSetStopped : null;
                var ls = lines.Where(l => l.MenuId == id).ToList();
                if (reason == null && ls.Count == 0)
                {
                    reason = ConstantHelper.Message.MenuSetStopped;
                }
                foreach (var l in ls)
                {
                    if (reason != null)
                    {
                        break;
                    }
                    if (!dishes.TryGetValue(l.DishId, out var d) || !d.Active)
                    {
                        reason = string.Format(ConstantHelper.Message.MenuSetDishStopped, d?.Name ?? "đã xóa");
                    }
                    else if (!d.Locked)
                    {
                        reason = string.Format(ConstantHelper.Message.MenuSetNoRecipe, d.Name);
                    }
                }
                result[id] = (s.Name, MenuSetRules.ParseMeals(s.MealTypes), reason);
            }
            return result;
        }

        /// <summary>
        /// Lựa chọn của menu <paramref name="setId"/> trong thực đơn <paramref name="menuId"/> ngày <paramref name="mealDate"/> bữa <paramref name="mealType"/>:
        /// đã có (LC ≥ 2 cùng SourceMenuId) → trả số đó; chưa có → thêm lựa chọn kế tiếp, chép món (đã lưu). Menu là mặc định của ô → lỗi.
        /// </summary>
        public async Task<(int? OptionNo, bool Created, string? Error)> EnsureSetOptionAsync(Guid menuId, string mealType, DateTime mealDate, Guid setId)
        {
            string meal = (mealType ?? string.Empty).Trim().ToUpperInvariant();
            int day = MenuDayOf(mealDate.Date);
            var set = (await SetCandidatesAsync([setId])).FirstOrDefault();
            if (set == null)
            {
                return (null, false, ConstantHelper.Message.RecordNotFoundMessage);
            }
            if (!set.Usable)
            {
                return (null, false, string.Format(ConstantHelper.Message.MenuWeekSetUnusable, set.Name));
            }
            if (!set.Meals.Contains(meal))
            {
                return (null, false, string.Format(ConstantHelper.Message.MenuWeekSetWrongMeal, set.Name, MealName(meal)));
            }
            var lines = await _unitOfWork.DbContext.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == meal && l.DayOfWeek == day)
                .Select(l => new { l.SequenceNo, l.SourceMenuId }).ToListAsync();
            // NLC-1 (D-229 f): tuần nhiều lựa chọn – menu riêng của khách đánh số 6 – 9, không lẫn với lựa chọn của tuần (1 – 5).
            bool lc = IsLc(await _unitOfWork.DbContext.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == menuId));
            if (lines.Count == 0)
            {
                return (null, false, ConstantHelper.Message.OrderSetNoDefault);
            }
            int defaultNo = lines.Min(l => MenuOptionRules.OptionOf(l.SequenceNo));
            if (lines.Any(l => MenuOptionRules.OptionOf(l.SequenceNo) == defaultNo && l.SourceMenuId == setId))
            {
                return (null, false, string.Format(ConstantHelper.Message.OrderSetIsDefault, set.Name));
            }
            var found = lines.FirstOrDefault(l => MenuOptionRules.OptionOf(l.SequenceNo) != defaultNo && l.SourceMenuId == setId && (!lc || l.SequenceNo >= CustomerOptionMin));
            if (found != null)
            {
                return (MenuOptionRules.OptionOf(found.SequenceNo), false, null);
            }
            int next = lc
                ? Math.Max(CustomerOptionMin - 1, lines.Where(l => l.SequenceNo >= CustomerOptionMin).Select(l => MenuOptionRules.OptionOf(l.SequenceNo)).DefaultIfEmpty(0).Max()) + 1
                : lines.Max(l => MenuOptionRules.OptionOf(l.SequenceNo)) + 1;
            if (next > OptionMax)
            {
                return (null, false, ConstantHelper.Message.OrderSetTooManyOptions);
            }
            int i = 0;
            foreach (var (dishId, portion, std) in set.Lines)
            {
                _unitOfWork.MenuLineRepository.Add(new MenuLine
                {
                    Id = Guid.NewGuid(), MenuId = menuId, DishId = dishId, MealType = meal, SequenceNo = next, DayOfWeek = day, SortOrder = MealSort(meal) + i++,
                    PortionQty = portion is > 0 ? portion : 1m, StandardQuantity = std, IsRequired = true, SourceMenuId = set.Id,
                });
            }
            await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            return (next, true, null);
        }

        /// <summary>Bỏ lựa chọn thêm (LC ≥ 2 có SourceMenuId) của ngày không còn dòng đơn nào dùng (về 0 suất). Trả số lựa chọn đã bỏ.</summary>
        public async Task<int> CleanupSetOptionsAsync(Guid menuId, DateTime mealDate)
        {
            var db = _unitOfWork.DbContext;
            int day = MenuDayOf(mealDate.Date);
            DateTime d0 = mealDate.Date, d1 = d0.AddDays(1);
            // NLC-1 (D-229 f): tuần nhiều lựa chọn – chỉ bỏ menu riêng của khách (6 – 9); lựa chọn của tuần (1 – 5) không bao giờ tự xóa, kể cả 0 suất.
            int minNo = IsLc(await db.Menu.AsNoTracking().FirstOrDefaultAsync(m => m.Id == menuId)) ? CustomerOptionMin : 2;
            var lines = await db.MenuLine.Where(l => l.MenuId == menuId && !l.IsDeleted && l.DayOfWeek == day && l.SourceMenuId != null && l.SequenceNo >= minNo).ToListAsync();
            if (lines.Count == 0)
            {
                return 0;
            }
            var used = await (from o in db.Order.AsNoTracking()
                              join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                              where !o.IsDeleted && !l.IsDeleted && o.Status != OrderStatus.Cancelled && o.MealDate >= d0 && o.MealDate < d1 && l.MenuId == menuId && l.Quantity > 0 && l.MenuOptionNo > 1
                              select new { l.MealType, l.MenuOptionNo }).Distinct().ToListAsync();
            int removed = 0;
            foreach (var g in lines.GroupBy(l => (Meal: (l.MealType ?? string.Empty).ToUpperInvariant(), No: l.SequenceNo!.Value)))
            {
                if (used.Any(u => string.Equals(u.MealType, g.Key.Meal, StringComparison.OrdinalIgnoreCase) && u.MenuOptionNo == g.Key.No))
                {
                    continue;
                }
                foreach (var l in g)
                {
                    l.IsDeleted = true;
                    _unitOfWork.MenuLineRepository.Update(l);
                }
                removed++;
            }
            if (removed > 0)
            {
                await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            }
            return removed;
        }

        /// <summary>
        /// MENU-SET-4 (D-207 j): giá vốn chuẩn / biên của tuần – theo menu (lựa chọn của dòng đơn; không chọn → LC1) và theo khách.
        /// Giá vốn = suất × giá NL / suất của lựa chọn (Σ Dish.StandardCost × PortionQty); doanh thu = suất × đơn giá dòng đơn. Không đổi giá bán / hợp đồng.
        /// </summary>
        /// <summary>D-230 (t): chi phí nguyên liệu thêm của yêu cầu định lượng đã duyệt trong tuần, theo khách (MealSpecialRequest – cùng cách tính thẻ duyệt).</summary>
        private async Task<Dictionary<Guid, decimal>> ApprovedPortionExtraAsync(DateTime monday)
        {
            if (!_rules.DishPortion.Enabled || _services.GetService(typeof(IMealSpecialRequestService)) is not IMealSpecialRequestService special)
            {
                return [];
            }
            var list = await special.GetList(new MealSpecialRequestSearchRequest { WeekStart = monday, Status = MealSpecialRequestStatus.Approved });
            return (list.ListData ?? []).GroupBy(c => c.CustomerId).ToDictionary(g => g.Key, g => g.SelectMany(c => c.ListLine).Where(l => l.RequestType == MealSpecialRequestType.Portion).Sum(l => l.ExtraCost));
        }

        public async Task<IResult<MenuWeekMarginModel>> GetWeekMargin(MenuWeekRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime monday = OrderService.MondayOf(request.WeekStart ?? _clock.Today.AddDays(7)), end = monday.AddDays(7);
                var rows = await (from o in db.Order.AsNoTracking()
                                  join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                                  join c in db.Customer.AsNoTracking() on o.CustomerId equals c.Id
                                  where !o.IsDeleted && !l.IsDeleted && o.Status != OrderStatus.Cancelled && o.MealDate >= monday && o.MealDate < end
                                        && l.Quantity > 0 && l.MenuId != null && l.MealType != null
                                  select new { o.MealDate, o.CustomerId, CustomerCode = c.Code, CustomerName = c.DisplayName ?? c.Name, MenuId = l.MenuId!.Value, l.MealType, l.MenuOptionNo, l.Quantity, l.UnitPrice })
                    .ToListAsync();
                var items = new List<(Guid CustomerId, string? CustomerCode, string? CustomerName, Guid? SetId, string? SetCode, string? SetName, string Meal, bool Extra, decimal Qty, decimal Revenue, decimal Cost)>();
                foreach (var day in rows.GroupBy(r => r.MealDate.Date))
                {
                    var map = await MenuOptionRules.ForMenusAsync(db, day.Select(r => r.MenuId), day.Key);
                    foreach (var r in day)
                    {
                        var opts = MenuOptionRules.Of(map, r.MenuId, r.MealType);
                        if (opts.Count == 0)
                        {
                            continue;
                        }
                        int defNo = opts.Min(o => o.OptionNo);
                        var opt = opts.FirstOrDefault(o => o.OptionNo == (r.MenuOptionNo ?? defNo)) ?? opts.First(o => o.OptionNo == defNo);
                        items.Add((r.CustomerId, r.CustomerCode, r.CustomerName, opt.SetId, opt.SetCode, opt.SetName ?? opt.DishText, r.MealType!.ToUpperInvariant(), opt.OptionNo != defNo,
                            r.Quantity, r.Quantity * (r.UnitPrice ?? 0m), r.Quantity * opt.Cost));
                    }
                }
                decimal target = _rules.Menu.FcWarnPct;
                // D-230 (t) – KHT-ALL U12: định lượng riêng đã được Tổng giám đốc duyệt → phần nguyên liệu tăng tính vào đúng khách đó (cùng số với thẻ duyệt).
                var extra = await ApprovedPortionExtraAsync(monday);
                MenuWeekMarginRowModel Row(Guid? id, string? code, string? name, string? note, IEnumerable<(decimal Qty, decimal Revenue, decimal Cost)> xs, decimal add = 0m)
                {
                    var list = xs.ToList();
                    decimal rev = list.Sum(x => x.Revenue), cost = list.Sum(x => x.Cost) + add;
                    decimal? fc = rev > 0 ? Math.Round(cost / rev * 100m, 1) : null;
                    return new MenuWeekMarginRowModel
                    {
                        Id = id, Code = code, Name = name, Note = note, Portions = list.Sum(x => x.Qty), Revenue = rev, Cost = cost,
                        MarginPct = rev > 0 ? Math.Round((rev - cost) / rev * 100m, 1) : null, FcPct = fc, FcOver = fc > target,
                    };
                }
                var total = Row(null, null, null, null, items.Select(x => (x.Qty, x.Revenue, x.Cost)), extra.Values.Sum());
                var model = new MenuWeekMarginModel
                {
                    WeekStart = monday, Portions = total.Portions, Revenue = total.Revenue, Cost = total.Cost, MarginPct = total.MarginPct, FcPct = total.FcPct,
                    ListBySet = [.. items.GroupBy(x => (x.SetId, x.SetName)).Select(g => Row(g.Key.SetId, g.First().SetCode, g.Key.SetName,
                            string.Join(" · ", g.Select(x => x.Meal).Distinct().OrderBy(MealRank).Select(MealName)) + (g.Any(x => x.Extra) ? " · có khách thêm" : string.Empty),
                            g.Select(x => (x.Qty, x.Revenue, x.Cost))))
                        .OrderByDescending(r => r.Portions)],
                    ListByCustomer = [.. items.GroupBy(x => x.CustomerId).Select(g => Row(g.Key, g.First().CustomerCode, g.First().CustomerName,
                            string.Join(" · ", new[] { g.Any(x => x.Extra) ? $"{g.Where(x => x.Extra).Select(x => x.SetId).Distinct().Count()} menu thêm" : null,
                                extra.GetValueOrDefault(g.Key) is var e && e != 0m ? $"định lượng riêng {(e > 0 ? "+" : "−")}{ProductionRules.NumVi(Math.Abs(e))} ₫" : null }.Where(s => s != null)) is { Length: > 0 } n ? n : null,
                            g.Select(x => (x.Qty, x.Revenue, x.Cost)), extra.GetValueOrDefault(g.Key)))
                        .OrderBy(r => r.MarginPct ?? 100m)],
                };
                // KHT-6 (D-228 l): bật Kế hoạch tuần → doanh thu / lãi chỉ trả cho CEO, COO, TP Kinh doanh, Kế toán (quyền week-plan-money) – chặn ở dữ liệu trả về.
                if (WeekPlanRules.On(_rules) && !await WeekPlanRules.CanSeeMoneyAsync(_services))
                {
                    WeekPlanRules.StripMoney(model);
                }
                return Result<MenuWeekMarginModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Serilog.Log.Error(string.Concat("[", GetType().Name, "]", " GetWeekMargin: ", ex.ToString()));
                throw;
            }
        }
    }
}

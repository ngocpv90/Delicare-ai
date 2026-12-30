using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHT-FIX-3 (D-232 n): chi phí nguyên liệu thêm của yêu cầu ĐỔI MENU – cùng giá thành đúng ngày ăn với bước 3, bước 4 (<see cref="MenuOptionRules"/>).
    /// Chưa duyệt: số suất thật sự chuyển × (giá menu đích − giá menu đang ăn). Đã duyệt: theo số trước / sau ghi trong sổ đổi menu (AuditChange), nên bằng đúng phần
    /// nguyên liệu bước 4 đã tăng; đơn sửa số sau đó thì tính theo số suất đang ở menu đích.
    /// </summary>
    public partial class MealSpecialRequestService
    {
        /// <param name="Missing">Vì sao chưa tính được chi phí thêm (món chưa có giá thành, menu đích chưa có món); null = tính được. Món thiếu giá có ở cả hai menu thì triệt tiêu, vẫn tính được.</param>
        /// <param name="NoFc">Có món thiếu giá ở một trong hai menu → không hiện FC (như bước 3).</param>
        private sealed record MenuSwap(decimal Extra, string? FromDish, string? ToDish, string? MenuName, string? Missing, bool NoFc);

        private sealed record SwapMenu(decimal Cost, HashSet<string> NoCost, bool Empty, string? Dish);

        private static string? MainDishOf(IEnumerable<MenuOptionDishModel> dishes)
        {
            var food = dishes.Where(d => !d.IsDrink).ToList();
            return (food.FirstOrDefault(d => d.IsMain) ?? food.FirstOrDefault())?.DishName;
        }

        private static SwapMenu SwapMenuOf(MenuOptionModel? o) => o == null ? new(0m, [], true, null)
            : new(o.Cost, [.. o.ListDish.Where(d => d.Cost == null).Select(d => d.DishName ?? string.Empty)], o.ListDish.Count == 0, MainDishOf(o.ListDish));

        private async Task<Dictionary<MealSpecialRequest, MenuSwap>> MenuSwapsAsync(DatabaseContext db, List<MealSpecialRequest> rows, Dictionary<DateTime, DayData> days)
        {
            var result = new Dictionary<MealSpecialRequest, MenuSwap>();
            if (rows.Count == 0)
            {
                return result;
            }
            List<OrderLine> LinesOf(MealSpecialRequest r) => [.. days[r.MealDate.Date].Lines[(r.CustomerId, r.DeliveryLocationId, Meal(r.MealType))].Where(l => l.Quantity > 0)];
            var common = new Dictionary<DateTime, Guid?>();
            foreach (DateTime monday in rows.Select(r => r.WeekStart.Date).Distinct())
            {
                common[monday] = (await WeekPlanRules.CommonMenuAsync(db, monday, monday.AddDays(6) < _clock.Today))?.Id;
            }
            var menuIds = rows.SelectMany(r => LinesOf(r).Select(l => l.MenuId)).Concat(common.Values).Where(m => m != null).Select(m => m!.Value).Distinct().ToList();
            var maps = await MenuOptionRules.ForDaysAsync(db, menuIds, [.. rows.Select(r => r.MealDate.Date).Distinct()], true);

            // Menu soạn sẵn chưa là lựa chọn của tuần: tính từ món của chính menu đó.
            var setIds = rows.Where(r => r.TargetOptionNo == null && r.TargetMenuId != null).Select(r => r.TargetMenuId!.Value).Distinct().ToList();
            var setNames = setIds.Count == 0 ? [] : await db.Menu.AsNoTracking().Where(m => setIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Name);
            var setLines = setIds.Count == 0 ? [] : await (from l in db.MenuLine.AsNoTracking()
                                                           join d in db.Dish.AsNoTracking() on l.DishId equals d.Id
                                                           join c in db.DishCategory.AsNoTracking() on (d.DishCategoryId ?? d.CategoryId) equals (Guid?)c.Id into cj
                                                           from c in cj.DefaultIfEmpty()
                                                           where setIds.Contains(l.MenuId) && !l.IsDeleted
                                                           orderby l.SortOrder
                                                           select new { l.MenuId, l.DishId, d.Name, d.StandardCost, l.PortionQty, Cat = c == null ? null : c.Name }).ToListAsync();
            var setCosts = await DishCosts.LoadAsync(db, setLines.Select(l => l.DishId), rows.Min(r => r.MealDate), rows.Max(r => r.MealDate));
            SwapMenu SetOf(Guid id, DateTime day)
            {
                var ls = setLines.Where(l => l.MenuId == id).ToList();
                var costs = ls.Select(l => (l.Name, Cost: setCosts.On(l.DishId, day, l.StandardCost), Per: l.PortionQty is > 0 ? l.PortionQty.Value : 1m)).ToList();
                return new(costs.Sum(c => (c.Cost ?? 0m) * c.Per), [.. costs.Where(c => c.Cost == null).Select(c => c.Name ?? string.Empty)], ls.Count == 0,
                    MainDishOf(ls.Select(l => new MenuOptionDishModel { DishName = l.Name, IsMain = MenuOptionRules.IsMainDish(l.Cat), IsDrink = l.Cat?.Contains("uống", StringComparison.OrdinalIgnoreCase) == true })));
            }

            // Số trước / sau của yêu cầu đã áp (sổ đổi menu, không tính lần đã hoàn tác).
            var approved = rows.Where(r => r.Status == MealSpecialRequestStatus.Approved).ToList();
            var batches = approved.Count == 0 ? [] : (await OrderService.MenuChangeBatchesAsync(db, approved.Min(r => r.CreatedDate).Date))
                .Where(b => b.Batch.SpecialRequestId != null).OrderBy(b => b.At).GroupBy(b => b.Batch.SpecialRequestId!.Value).ToDictionary(g => g.Key, g => g.Last().Batch);

            foreach (var r in rows)
            {
                DateTime day = r.MealDate.Date;
                string meal = Meal(r.MealType);
                var lines = LinesOf(r);
                Guid? menuId = lines.Select(l => l.MenuId).FirstOrDefault(m => MenuOptionRules.Of(maps[day], m, meal).Count > 0) ?? common[r.WeekStart.Date];
                var options = MenuOptionRules.Of(maps[day], menuId, meal);
                int main = options.Count > 0 ? options.Min(o => o.OptionNo) : 1;
                MenuOptionModel? Option(int no) => options.FirstOrDefault(o => o.OptionNo == no);
                MenuOptionModel? OptionOfSet(Guid set) => options.FirstOrDefault(o => !o.IsWeekOption && o.SetId == set);

                // Đích: lựa chọn của tuần · menu soạn sẵn · về menu chính (không ghi đích).
                int? targetNo = r.TargetOptionNo ?? (r.TargetMenuId is { } set ? OptionOfSet(set)?.OptionNo : main);
                var target = targetNo is { } tn ? SwapMenuOf(Option(tn)) : SetOf(r.TargetMenuId!.Value, day);
                string? name = r.TargetOptionNo is { } no ? Option(no)?.SetName ?? MenuService.OptionName(meal, no) : r.TargetMenuId is { } sid ? setNames.GetValueOrDefault(sid) : MenuService.OptionName(meal, main);
                decimal atTarget = targetNo is { } cur ? lines.Where(l => (l.MenuOptionNo ?? main) == cur).Sum(l => l.Quantity) : 0m;

                // Số suất rời từng menu để sang menu đích.
                var from = new List<(SwapMenu Menu, decimal Quantity)>();
                decimal moved;
                var cell = r.Status == MealSpecialRequestStatus.Approved ? batches.GetValueOrDefault(r.Id)?.Cells.FirstOrDefault(c => c.Loc == r.DeliveryLocationId && c.Day.Date == day) : null;
                if (cell != null)
                {
                    int? NoOf(Guid? key) => key is not { } k || k == Guid.Empty ? main : OrderService.WeekOptionOfKey(k) ?? OptionOfSet(k)?.OptionNo;
                    decimal At(List<OrderService.MenuChangeBatchQty> list, Func<Guid?, bool> hit) => list.Where(q => hit(q.SetId)).Sum(q => q.Quantity);
                    bool IsTarget(Guid? key) => targetNo != null ? NoOf(key) == targetNo : key == r.TargetMenuId;
                    foreach (var key in cell.Before.Where(q => !IsTarget(q.SetId)).Select(q => q.SetId).Distinct())
                    {
                        decimal gone = At(cell.Before, k => k == key) - At(cell.After, k => k == key);
                        if (gone > 0)
                        {
                            from.Add((NoOf(key) is { } n ? SwapMenuOf(Option(n)) : SetOf(key!.Value, day), gone));
                        }
                    }
                    moved = Math.Max(0m, atTarget - At(cell.Before, IsTarget));
                }
                else if (r.Status == MealSpecialRequestStatus.Approved)
                {
                    // Dữ liệu cũ không có sổ: coi phần đang ở menu đích là chuyển từ menu chính.
                    moved = Math.Min(r.Portions ?? atTarget, atTarget);
                    from.Add((SwapMenuOf(Option(main)), moved));
                }
                else if (r.Portions is { } total)
                {
                    // "Một phần" = TỔNG suất ở menu đích, lấy thêm từ menu chính (đúng cách áp khi duyệt).
                    moved = Math.Clamp(total - atTarget, 0m, lines.Where(l => (l.MenuOptionNo ?? main) == main).Sum(l => l.Quantity));
                    from.Add((SwapMenuOf(Option(main)), moved));
                }
                else
                {
                    from.AddRange(lines.Where(l => (l.MenuOptionNo ?? main) != targetNo).GroupBy(l => l.MenuOptionNo ?? main).Select(g => (SwapMenuOf(Option(g.Key)), g.Sum(l => l.Quantity))));
                    moved = from.Sum(f => f.Quantity);
                }
                from.RemoveAll(f => f.Quantity <= 0);
                decimal left = from.Sum(f => f.Quantity);
                var noCost = from.SelectMany(f => f.Menu.NoCost.Where(n => !target.NoCost.Contains(n))).Concat(from.Count == 0 ? [] : target.NoCost.Where(n => from.Any(f => !f.Menu.NoCost.Contains(n)))).Distinct().ToList();
                string? missing = lines.Count == 0 ? null : target.Empty || from.Any(f => f.Menu.Empty) ? ConstantHelper.Message.SpecialRequestMenuEmpty
                    : noCost.Count > 0 ? string.Format(ConstantHelper.Message.SpecialRequestNoCost, string.Join(", ", noCost)) : null;
                decimal extra = missing != null || left <= 0 ? 0m : moved * (target.Cost - from.Sum(f => f.Menu.Cost * f.Quantity) / left);
                string? was = from.OrderByDescending(f => f.Quantity).Select(f => f.Menu.Dish).FirstOrDefault() ?? SwapMenuOf(Option(main)).Dish;
                result[r] = new(extra, was, target.Dish, name, missing, missing != null || target.NoCost.Count > 0 || from.Any(f => f.Menu.NoCost.Count > 0));
            }
            return result;
        }

        /// <summary>Chi phí thêm của các yêu cầu đổi menu ĐÃ DUYỆT trong tuần (thẻ Nguyên liệu bước 4: "gồm … yêu cầu đặc biệt").</summary>
        public async Task<decimal> ApprovedMenuExtraAsync(DateTime monday)
        {
            var db = _unitOfWork.DbContext;
            var rows = await db.MealSpecialRequest.AsNoTracking().Where(r => !r.IsDeleted && r.WeekStart == monday && r.Status == MealSpecialRequestStatus.Approved
                && r.RequestType == MealSpecialRequestType.Menu).ToListAsync();
            return rows.Count == 0 ? 0m : (await MenuSwapsAsync(db, rows, await LoadDaysAsync(db, rows.Select(r => r.MealDate)))).Values.Sum(s => s.Extra);
        }
    }
}

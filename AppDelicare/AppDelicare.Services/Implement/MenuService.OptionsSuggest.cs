using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NLC-2 (D-229 e): gợi ý cho bảng nhiều lựa chọn – Gợi ý cả tuần (bốn bữa) / Gợi ý bữa đang mở; Chỉ điền ô trống hoặc Gợi ý lại toàn bộ (ngày đã khóa, bữa Không phục vụ
    /// và menu riêng của khách 6 – 9 không đụng). Trong một ngày các lựa chọn của một bữa không trùng món chính; đồ uống không lặp ngày liền trước; cơm, đồ uống không tính trùng;
    /// trưa / tối món chính không lặp trong tuần (so cả cuối tuần trước); sáng / đêm được lặp giữa các ngày (chọn món ít dùng nhất trước).
    /// </summary>
    public partial class MenuService
    {
        /// <summary>Gợi ý cả tuần (<paramref name="onlyMeal"/> null) / bữa đang mở; <paramref name="onlyEmpty"/> = chỉ điền ô trống. Trả (số ô đã điền, số ô buộc lặp).</summary>
        private async Task<(int Filled, int Forced)> LcSuggestAsync(Menu menu, string? onlyMeal, bool onlyEmpty)
        {
            var db = _unitOfWork.DbContext;
            DateTime monday = OrderService.MondayOf(menu.EffectiveFrom ?? _clock.Today);
            int locked = LockedDaysOf(monday);
            var noServe = NoServeOf(menu);
            var meals = onlyMeal != null ? [onlyMeal] : WeekMealOrder.ToList();
            var cats = await db.DishCategory.AsNoTracking().Where(c => !c.IsDeleted).Select(c => new { c.Id, c.Name }).ToListAsync();
            var lockedDish = (await db.Recipe.AsNoTracking().Where(r => !r.IsDeleted && r.Status == RecipeStatus.Locked).Select(r => r.DishId).Distinct().ToListAsync()).ToHashSet();
            var pool = (await db.Dish.AsNoTracking().Where(d => !d.IsDeleted && (d.Status == null || d.Status == "Active") && (d.Code == null || !d.Code.StartsWith(PackagingNormService.DishPrefix)))
                    .Select(d => new { d.Id, d.Name, Cat = d.DishCategoryId ?? d.CategoryId, d.StandardCost }).ToListAsync())
                .Where(d => lockedDish.Contains(d.Id))
                .Select(d => new PoolDish(d.Id, d.Name, d.Cat, d.Cat is { } c ? cats.FirstOrDefault(x => x.Id == c)?.Name : null, d.StandardCost)).ToList();
            List<PoolDish> PoolOf(IEnumerable<string> catNames) => [.. pool.Where(p => catNames.Any(n => string.Equals(n, p.CategoryName?.Trim(), StringComparison.OrdinalIgnoreCase)))];

            var lines = await db.MenuLine.Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.DayOfWeek >= 1 && l.DayOfWeek <= 7).ToListAsync();
            bool Open(MenuLine l) => meals.Contains((l.MealType ?? string.Empty).ToUpperInvariant()) && l.DayOfWeek > locked && !noServe.Contains(NoServeKey(l.DayOfWeek ?? 0, l.MealType))
                && l.SequenceNo is >= 1 and <= WeekOptionMax;
            if (!onlyEmpty)
            {
                foreach (var l in lines.Where(Open))
                {
                    l.IsDeleted = true;
                    _unitOfWork.MenuLineRepository.Update(l);
                }
            }
            lines = [.. lines.Where(l => !l.IsDeleted && !IsCopy(l))];
            var map = OptionsOf(menu, lines);
            var useCount = new Dictionary<Guid, int>();
            foreach (var l in lines)
            {
                useCount[l.DishId] = useCount.GetValueOrDefault(l.DishId) + 1;
            }
            // Món chính cuối tuần trước (thứ Năm – CN) – tránh ở đầu tuần này (trưa / tối, như kiểu cũ).
            var prevMenu = await WeekMenuAsync(monday.AddDays(-7), IsPastWeek(monday.AddDays(-7)));
            var prevMains = prevMenu == null ? [] : (await db.MenuLine.AsNoTracking().Where(l => l.MenuId == prevMenu.Id && !l.IsDeleted && l.DayOfWeek >= 5).Select(l => l.DishId).ToListAsync()).ToHashSet();
            // Món kèm sáng / đêm: học từ thực đơn chung đã có – không đoán theo tên (NLC_DOI_CHIEU.md cách 1).
            var sidePool = await SidePoolAsync(pool);

            int filled = 0, forced = 0;
            var added = new List<MenuLine>();
            IEnumerable<MenuLine> Day(string meal, int day) => lines.Concat(added).Where(l => l.DayOfWeek == day && string.Equals(l.MealType, meal, StringComparison.OrdinalIgnoreCase));
            bool Has(string meal, int day, int option, int slot) => Day(meal, day).Any(l => l.SequenceNo == option && SlotOf(l) == slot);
            void Put(string meal, int day, int option, int slot, PoolDish d)
            {
                var l = new MenuLine
                {
                    Id = Guid.NewGuid(), MenuId = menu.Id, DishId = d.Id, MealType = meal, SequenceNo = option, DayOfWeek = day, SortOrder = MealSort(meal) + slot, PortionQty = 1,
                    IsRequired = slot != 2 || !IsChoiceMeal(meal),
                };
                added.Add(l);
                _unitOfWork.MenuLineRepository.Add(l);
                useCount[d.Id] = useCount.GetValueOrDefault(d.Id) + 1;
                filled++;
            }
            PoolDish? Pick(List<PoolDish> cands, Func<PoolDish, bool> fresh, Func<PoolDish, bool> allowed)
            {
                var pick = cands.Where(p => allowed(p) && fresh(p)).OrderBy(p => useCount.GetValueOrDefault(p.Id)).ThenBy(p => p.Name, StringComparer.Ordinal).FirstOrDefault();
                if (pick == null)
                {
                    pick = cands.Where(allowed).OrderBy(p => useCount.GetValueOrDefault(p.Id)).ThenBy(p => p.Name, StringComparer.Ordinal).FirstOrDefault();
                    if (pick != null)
                    {
                        forced++;
                    }
                }
                return pick;
            }

            foreach (string meal in meals)
            {
                var slots = LcSlots.GetValueOrDefault(meal) ?? [];
                for (int day = locked + 1; day <= 7; day++)
                {
                    if (noServe.Contains(NoServeKey(day, meal)))
                    {
                        continue;
                    }
                    if (IsChoiceMeal(meal))
                    {
                        if (!Has(meal, day, 1, DrinkSlot))
                        {
                            var yesterday = Day(meal, day - 1).Where(l => l.SequenceNo == 1 && SlotOf(l) == DrinkSlot).Select(l => l.DishId).ToHashSet();
                            if (Pick(PoolOf([DrinkGroup]), _ => true, p => !yesterday.Contains(p.Id)) is { } drink)
                            {
                                Put(meal, day, 1, DrinkSlot, drink);
                            }
                        }
                        var mainPool = PoolOf(slots[0].Categories);
                        foreach (int opt in map[meal])
                        {
                            if (!Has(meal, day, opt, 1))
                            {
                                var usedToday = Day(meal, day).Where(l => SlotOf(l) == 1).Select(l => l.DishId).ToHashSet();
                                if (Pick(mainPool, p => useCount.GetValueOrDefault(p.Id) == 0, p => !usedToday.Contains(p.Id)) is { } m)
                                {
                                    Put(meal, day, opt, 1, m);
                                }
                            }
                            // Món kèm: chỉ khi gợi ý lại toàn bộ (D-229 a – được để trống; "chỉ điền ô trống" giữ nguyên).
                            if (!onlyEmpty && !Has(meal, day, opt, 2) && sidePool.Count > 0)
                            {
                                var mainToday = Day(meal, day).Where(l => l.SequenceNo == opt).Select(l => l.DishId).ToHashSet();
                                var side = sidePool.Where(p => !mainToday.Contains(p.Id)).OrderBy(p => useCount.GetValueOrDefault(p.Id)).ThenBy(p => p.Name, StringComparer.Ordinal).FirstOrDefault();
                                if (side != null)
                                {
                                    Put(meal, day, opt, 2, side);
                                }
                            }
                        }
                        continue;
                    }
                    // Trưa / Tối – menu chính 7 dòng; menu phụ chưa khai món trong ngày → món chính 1 + món phụ khác menu chính.
                    foreach (var s in slots)
                    {
                        if (Has(meal, day, 1, s.No))
                        {
                            continue;
                        }
                        bool exempt = RepeatExempt(s.Categories[0], null);
                        var dayUsed = Day(meal, day).Select(l => l.DishId).ToHashSet();
                        bool main = s.No is 1 or 2;
                        if (Pick(PoolOf(s.Categories), p => exempt || (useCount.GetValueOrDefault(p.Id) == 0 && !(main && day <= 3 && prevMains.Contains(p.Id))), p => exempt || !dayUsed.Contains(p.Id)) is { } d)
                        {
                            Put(meal, day, 1, s.No, d);
                        }
                    }
                    foreach (int opt in map[meal].Where(o => o > 1))
                    {
                        if (Day(meal, day).Any(l => l.SequenceNo == opt))
                        {
                            continue;
                        }
                        foreach (int slot in new[] { 1, 3 })
                        {
                            var s = slots.First(x => x.No == slot);
                            var dayUsed = Day(meal, day).Where(l => slot == 1 ? SlotOf(l) is 1 or 2 : SlotOf(l) == slot).Select(l => l.DishId).ToHashSet();
                            if (Pick(PoolOf(s.Categories), p => useCount.GetValueOrDefault(p.Id) == 0, p => !dayUsed.Contains(p.Id)) is { } d)
                            {
                                Put(meal, day, opt, slot, d);
                            }
                        }
                    }
                }
            }
            var entity = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menu.Id && !m.IsDeleted)!;
            entity.Note = AppendNote(WithOptions(entity.Note, OptionsOf(entity, lines.Concat(added))), await MarkLineAsync(SuggestMark, string.Format(ConstantHelper.Message.MenuLcSuggested, filled, forced)));
            _unitOfWork.MenuRepository.Update(entity);
            await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            await LcSyncAllAsync(menu.Id, locked + 1);
            return (filled, forced);
        }

        /// <summary>Món kèm sáng / đêm học từ thực đơn chung đã có: dòng món kèm của tuần nhiều lựa chọn + món thứ hai (không phải đồ uống) của một phần ăn sáng / đêm cũ.</summary>
        private async Task<List<PoolDish>> SidePoolAsync(List<PoolDish> pool)
        {
            var db = _unitOfWork.DbContext;
            // (1) Dòng món kèm (dòng 2) của các tuần nhiều lựa chọn đã lập. (2) Menu soạn sẵn gắn bữa sáng / đêm: món thứ hai không phải đồ uống.
            // Không học từ tuần kiểu cũ: trước D-229 bữa sáng xếp 3 – 5 món ăn sáng chung một ô (thật ra là các lựa chọn) → lẫn món chính.
            const string lcMark = ModeMark + ModeLc;
            var lcSides = await (from l in db.MenuLine.AsNoTracking()
                                 join m in db.Menu.AsNoTracking() on l.MenuId equals m.Id
                                 where !l.IsDeleted && !m.IsDeleted && m.MenuType == MenuScope.Common && m.Note != null && m.Note.Contains(lcMark) && l.Note == null
                                       && ((l.MealType == "SANG" && l.SortOrder == 2) || (l.MealType == "DEM" && l.SortOrder == 302))
                                 select l.DishId).Distinct().Take(500).ToListAsync();
            var setLines = await (from l in db.MenuLine.AsNoTracking()
                                  join m in db.Menu.AsNoTracking() on l.MenuId equals m.Id
                                  where !l.IsDeleted && !m.IsDeleted && m.MenuType == MenuSetRules.Type && m.MealTypes != null && (m.MealTypes.Contains("SANG") || m.MealTypes.Contains("DEM"))
                                  select new { l.MenuId, l.SortOrder, l.DishId }).Take(5000).ToListAsync();
            var byId = pool.ToDictionary(p => p.Id);
            var side = lcSides.ToHashSet();
            foreach (var g in setLines.GroupBy(r => r.MenuId))
            {
                var food = g.Where(r => byId.TryGetValue(r.DishId, out var p) && !string.Equals(p.CategoryName?.Trim(), DrinkGroup, StringComparison.OrdinalIgnoreCase)).OrderBy(r => r.SortOrder).ToList();
                foreach (var r in food.Skip(1))
                {
                    side.Add(r.DishId);
                }
            }
            return [.. pool.Where(p => side.Contains(p.Id) && BreakfastSide.Any(c => string.Equals(c, p.CategoryName?.Trim(), StringComparison.OrdinalIgnoreCase)))];
        }
    }
}

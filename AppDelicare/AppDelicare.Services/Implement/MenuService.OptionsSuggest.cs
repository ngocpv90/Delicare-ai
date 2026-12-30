using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NLC-2 (D-229 e): gợi ý cho bảng nhiều lựa chọn – Gợi ý cả tuần (bốn bữa) / Gợi ý bữa đang mở; Chỉ điền ô trống hoặc Gợi ý lại toàn bộ (ngày đã khóa, bữa Không phục vụ
    /// và menu riêng của khách 6 – 9 không đụng). Trong một ngày các lựa chọn của một bữa không trùng món chính; đồ uống không lặp ngày liền trước; cơm, đồ uống không tính trùng;
    /// trưa / tối món chính không lặp trong tuần (so cả cuối tuần trước); sáng / đêm được lặp giữa các ngày: tránh món của đúng bữa, đúng thứ tuần trước, rồi món ít dùng nhất trong tuần, rồi món lâu chưa dùng nhất
    /// ở các tuần trước (GYSD-1, <see cref="ChoiceHistoryAsync"/>); món kèm không làm món chính (<see cref="SideDishIdsAsync"/>).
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
            // GYSD-1: sáng / đêm xoay món theo các tuần trước; giò lụa, chả mỡ… không làm món chính.
            bool choice = meals.Any(IsChoiceMeal);
            var history = choice ? await ChoiceHistoryAsync(menu.Id, monday) : ChoiceHistory.Empty;
            var sideOnly = choice ? await SideDishIdsAsync(pool.Select(p => (p.Id, p.Name))) : [];
            IOrderedEnumerable<PoolDish> Rotate(IEnumerable<PoolDish> cands, string meal, int day) => cands.OrderBy(p => history.LastWeek.Contains((meal, day, p.Id)))
                .ThenBy(p => useCount.GetValueOrDefault(p.Id)).ThenBy(p => history.LastUsed.GetValueOrDefault(p.Id)).ThenBy(p => p.Name, StringComparer.Ordinal);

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
                            if (Rotate(PoolOf([DrinkGroup]).Where(p => !yesterday.Contains(p.Id)), meal, day).FirstOrDefault() is { } drink)
                            {
                                Put(meal, day, 1, DrinkSlot, drink);
                            }
                        }
                        var mainPool = PoolOf(slots[0].Categories).Where(p => !sideOnly.Contains(p.Id)).ToList();
                        foreach (int opt in map[meal])
                        {
                            if (!Has(meal, day, opt, 1))
                            {
                                var usedToday = Day(meal, day).Where(l => SlotOf(l) == 1).Select(l => l.DishId).ToHashSet();
                                if (Rotate(mainPool.Where(p => !usedToday.Contains(p.Id)), meal, day).FirstOrDefault() is { } m)
                                {
                                    forced += useCount.GetValueOrDefault(m.Id) > 0 ? 1 : 0;
                                    Put(meal, day, opt, 1, m);
                                }
                            }
                            // Món kèm: chỉ khi gợi ý lại toàn bộ (D-229 a – được để trống; "chỉ điền ô trống" giữ nguyên).
                            if (!onlyEmpty && !Has(meal, day, opt, 2) && sidePool.Count > 0)
                            {
                                var mainToday = Day(meal, day).Where(l => l.SequenceNo == opt).Select(l => l.DishId).ToHashSet();
                                var side = Rotate(sidePool.Where(p => !mainToday.Contains(p.Id)), meal, day).FirstOrDefault();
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

        /// <summary>Số tuần trước được đọc để xoay món sáng / đêm; món không có trong khoảng này coi như chưa dùng.</summary>
        private const int ChoiceHistoryWeeks = 26;

        /// <summary>GYSD-1: ngày dùng gần nhất của từng món ở bữa Sáng / Đêm các tuần trước, và món của tuần liền trước theo bữa × thứ (tránh lặp đúng ô khi ít món).</summary>
        private sealed record ChoiceHistory(Dictionary<Guid, DateTime> LastUsed, HashSet<(string Meal, int Day, Guid DishId)> LastWeek)
        {
            public static readonly ChoiceHistory Empty = new([], []);
        }

        /// <summary>Mỗi tuần lấy đúng một thực đơn chung (cùng thứ tự chọn với <see cref="WeekMenuAsync"/>, tuần đã qua đọc cả Hết hiệu lực) – bản thay thế của cùng tuần không tính.</summary>
        private async Task<ChoiceHistory> ChoiceHistoryAsync(Guid menuId, DateTime monday)
        {
            var db = _unitOfWork.DbContext;
            DateTime since = monday.AddDays(-7 * ChoiceHistoryWeeks);
            var pre = new WeekPre
            {
                Menus = await db.Menu.AsNoTracking().Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.Id != menuId
                    && (m.EffectiveFrom == null || m.EffectiveFrom < monday) && (m.EffectiveTo == null || m.EffectiveTo >= since)).ToListAsync(),
            };
            var weeks = Enumerable.Range(1, ChoiceHistoryWeeks).Select(i => monday.AddDays(-7 * i))
                .Select(w => (Monday: w, MenuId: pre.WeekMenu(w, IsPastWeek(w))?.Id)).Where(w => w.MenuId != null).ToList();
            var ids = weeks.Select(w => w.MenuId!.Value).Distinct().ToList();
            var lines = (await db.MenuLine.AsNoTracking().Where(l => ids.Contains(l.MenuId) && !l.IsDeleted && l.DayOfWeek >= 1 && l.DayOfWeek <= 7 && (l.MealType == "SANG" || l.MealType == "DEM"))
                .Select(l => new { l.MenuId, Meal = l.MealType!, Day = l.DayOfWeek!.Value, l.DishId }).Distinct().ToListAsync()).ToLookup(l => l.MenuId);
            var last = new Dictionary<Guid, DateTime>();
            var lastWeek = new HashSet<(string, int, Guid)>();
            foreach (var (week, id) in weeks)
            {
                foreach (var l in lines[id!.Value])
                {
                    DateTime used = week.AddDays(l.Day - 1);
                    if (used > last.GetValueOrDefault(l.DishId))
                    {
                        last[l.DishId] = used;
                    }
                    if (week == monday.AddDays(-7))
                    {
                        lastWeek.Add((l.Meal.ToUpperInvariant(), l.Day, l.DishId));
                    }
                }
            }
            return new ChoiceHistory(last, lastWeek);
        }

        /// <summary>
        /// GYSD-1 (GAP-NLC-01): món kèm – không gợi ý làm món chính sáng / đêm. Hai dấu hiệu, không sửa danh mục: (1) tên bắt đầu bằng một tên trong
        /// <c>BusinessRules:Menu:SideDishNames</c> ("Giò lụa rim" có, "Bánh mì giò lụa" không); (2) là món kèm ở ít nhất 2 menu soạn sẵn và không là món chính ở menu soạn sẵn nào.
        /// Không học từ thực đơn tuần: nút gợi ý tự điền món kèm ở đó, lấy lại làm bằng chứng thì món chính bị loại dần.
        /// PROPOSED – BA/PO CONFIRM.
        /// </summary>
        private async Task<HashSet<Guid>> SideDishIdsAsync(IEnumerable<(Guid Id, string? Name)> dishes)
        {
            var result = dishes.Where(d => IsSideDishName(d.Name, _rules.Menu.SideDishNames)).Select(d => d.Id).ToHashSet();
            var roles = (await DishRolesAsync()).Where(r => r.FromSet).ToList();
            var mains = roles.Where(r => !r.Side).Select(r => r.DishId).ToHashSet();
            result.UnionWith(roles.Where(r => r.Side && !mains.Contains(r.DishId)).GroupBy(r => r.DishId).Where(g => g.Select(r => r.MenuId).Distinct().Count() >= 2).Select(g => g.Key));
            return result;
        }

        /// <summary>Tên món bắt đầu bằng (trọn từ) một tên món kèm; không phân biệt hoa thường, dấu tổ hợp / dựng sẵn.</summary>
        public static bool IsSideDishName(string? name, IEnumerable<string> sideNames)
        {
            static string Norm(string? s) => string.Join(' ', (s ?? string.Empty).Normalize(System.Text.NormalizationForm.FormC).ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            string n = Norm(name);
            return sideNames.Select(Norm).Any(s => s.Length > 0 && n.StartsWith(s, StringComparison.Ordinal) && (n.Length == s.Length || !char.IsLetterOrDigit(n[s.Length])));
        }

        /// <summary>Món kèm sáng / đêm học từ thực đơn chung đã có: dòng món kèm của tuần nhiều lựa chọn + món thứ hai (không phải đồ uống) của một phần ăn sáng / đêm cũ.</summary>
        private async Task<List<PoolDish>> SidePoolAsync(List<PoolDish> pool)
        {
            var side = (await DishRolesAsync()).Where(r => r.Side).Select(r => r.DishId).ToHashSet();
            return [.. pool.Where(p => side.Contains(p.Id) && BreakfastSide.Any(c => string.Equals(c, p.CategoryName?.Trim(), StringComparison.OrdinalIgnoreCase)))];
        }

        private sealed record DishRole(Guid MenuId, Guid DishId, bool Side, bool FromSet);

        /// <summary>Vai của món ở bữa sáng / đêm theo vị trí dòng: món chính hay món kèm (đồ uống bỏ qua).</summary>
        private async Task<List<DishRole>> DishRolesAsync()
        {
            var db = _unitOfWork.DbContext;
            // (1) Dòng món kèm (dòng 2) của các tuần nhiều lựa chọn đã lập. (2) Menu soạn sẵn gắn bữa sáng / đêm: món thứ hai không phải đồ uống.
            // Không học từ tuần kiểu cũ: trước D-229 bữa sáng xếp 3 – 5 món ăn sáng chung một ô (thật ra là các lựa chọn) → lẫn món chính.
            const string lcMark = ModeMark + ModeLc;
            var roles = await (from l in db.MenuLine.AsNoTracking()
                                 join m in db.Menu.AsNoTracking() on l.MenuId equals m.Id
                                 where !l.IsDeleted && !m.IsDeleted && m.MenuType == MenuScope.Common && m.Note != null && m.Note.Contains(lcMark) && l.Note == null
                                       && ((l.MealType == "SANG" && (l.SortOrder == 1 || l.SortOrder == 2)) || (l.MealType == "DEM" && (l.SortOrder == 301 || l.SortOrder == 302)))
                                 select new { l.MenuId, l.DishId, l.SortOrder }).Distinct().ToListAsync();
            var setLines = await (from l in db.MenuLine.AsNoTracking()
                                  join m in db.Menu.AsNoTracking() on l.MenuId equals m.Id
                                  where !l.IsDeleted && !m.IsDeleted && m.MenuType == MenuSetRules.Type && m.MealTypes != null && (m.MealTypes.Contains("SANG") || m.MealTypes.Contains("DEM"))
                                  join d in db.Dish.AsNoTracking() on l.DishId equals d.Id
                                  join c in db.DishCategory.AsNoTracking() on (d.DishCategoryId ?? d.CategoryId) equals (Guid?)c.Id
                                  where !d.IsDeleted && c.Name != null
                                  select new { l.MenuId, l.SortOrder, l.DishId, Category = c.Name! }).Take(5000).ToListAsync();
            var result = roles.Select(r => new DishRole(r.MenuId, r.DishId, r.SortOrder is 2 or 302, false)).ToList();
            foreach (var g in setLines.GroupBy(r => r.MenuId))
            {
                var food = g.Where(r => !string.Equals(r.Category.Trim(), DrinkGroup, StringComparison.OrdinalIgnoreCase)).OrderBy(r => r.SortOrder).ToList();
                result.AddRange(food.Select((r, i) => new DishRole(r.MenuId, r.DishId, i > 0, true)));
            }
            return result;
        }
    }
}

using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NLC-1 (D-229, anh chốt 2026-12-27) – thực đơn tuần NHIỀU LỰA CHỌN (tuần lập mới, trong công tắc Kế hoạch tuần). Không thêm bảng / cột:
    /// <list type="bullet">
    /// <item>Kiểu lập: dòng dấu <c>[Kiểu lập] LC</c> trong <c>Menu.Note</c>; lựa chọn đang có của từng bữa: dòng <see cref="OptionsMark"/> (lựa chọn 0 món vẫn còn – D-229 f).</item>
    /// <item>Số lựa chọn = <c>MenuLine.SequenceNo</c>: 1 – 5 lựa chọn của tuần (không tự xóa), 6 – 9 menu riêng của khách (<see cref="CustomerOptionMin"/>, tự bỏ khi 0 suất).</item>
    /// <item>Dòng món = <c>SortOrder − hạng bữa × 100</c> (<see cref="LcSlots"/>); sáng / đêm: món chính + món kèm (được trống) + đồ uống cả ngày; trưa / tối: 7 dòng.</item>
    /// <item>Menu phụ (trưa / tối, lựa chọn ≥ 2) chỉ khai món khác; dòng còn lại là bản chép <see cref="InheritNote"/> của menu chính (đổi theo menu chính).
    /// Đồ uống cả ngày: dòng của lựa chọn 1 + bản chép <see cref="DrinkNote"/> ở các lựa chọn khác. → mua / nấu / giao tính theo từng lựa chọn như cũ, không sửa.</item>
    /// </list>
    /// </summary>
    public partial class MenuService
    {
        public const string ModeLc = "LC";
        internal const string OptionsMark = "[Lựa chọn] ";
        internal const string InheritNote = "[Theo menu chính]", DrinkNote = "[Đồ uống cả ngày]";
        /// <summary>D-229 f: lựa chọn của tuần 1 – 5; menu riêng của khách 6 – 9.</summary>
        public const int WeekOptionMax = 5, CustomerOptionMin = 6, OptionMax = 9;
        internal const int DrinkSlot = 9, ExtraSlot = 10;

        /// <summary>Một dòng món của bảng: số dòng, nhãn, nhóm món chọn được (tên DishCategory), được để trống (món kèm).</summary>
        internal sealed record LcSlot(int No, string Label, string[] Categories, bool Optional = false);

        private static readonly string[] BreakfastSide = ["Món ăn sáng", "Món ăn đêm", "Món phụ"];

        /// <summary>D-229 a, b. Món kèm sáng / đêm chọn từ Món ăn sáng / Món ăn đêm / Món phụ (DB dev: món kèm nằm lẫn hai nhóm – NLC_DOI_CHIEU.md cách 1).</summary>
        internal static readonly IReadOnlyDictionary<string, LcSlot[]> LcSlots = new Dictionary<string, LcSlot[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["SANG"] = [new(1, "Món chính", ["Món ăn sáng"]), new(2, "Món kèm", BreakfastSide, true)],
            ["DEM"] = [new(1, "Món chính", ["Món ăn đêm", "Món ăn sáng"]), new(2, "Món kèm", BreakfastSide, true)],
            ["TRUA"] = [new(1, "Món chính 1", ["Món chính"]), new(2, "Món chính 2", ["Món chính"]), new(3, "Món phụ", ["Món phụ"]), new(4, "Món rau", ["Món rau"]),
                new(5, "Món canh", ["Món canh"]), new(6, "Cơm", ["Món cơm"]), new(7, "Tráng miệng", ["Món tráng miệng"])],
            ["TOI"] = [new(1, "Món chính 1", ["Món chính"]), new(2, "Món chính 2", ["Món chính"]), new(3, "Món phụ", ["Món phụ"]), new(4, "Món rau", ["Món rau"]),
                new(5, "Món canh", ["Món canh"]), new(6, "Cơm", ["Món cơm"]), new(7, "Tráng miệng", ["Món tráng miệng"])],
        };

        internal static readonly LcSlot DrinkRowSlot = new(DrinkSlot, "Đồ uống cả ngày", [DrinkGroup]);

        /// <summary>D-229 c: menu phụ mở sẵn dòng món chính 1, món phụ, rau, canh.</summary>
        private static readonly int[] SubOpenSlots = [1, 3, 4, 5];

        /// <summary>Số lựa chọn khi lập tuần mới (D-232 a): sáng 3, trưa 3 (chính + 2 phụ), tối 2, đêm 2; thêm tới tối đa 5 (sáng, đêm).</summary>
        private static readonly IReadOnlyDictionary<string, int> LcDefaultOptions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["SANG"] = 3, ["TRUA"] = 3, ["TOI"] = 2, ["DEM"] = 2,
        };

        public static bool IsLc(Menu? menu) => IsLcNote(menu?.Note);

        internal static bool IsLcNote(string? note) => string.Equals(StateLine(note, ModeMark), ModeLc, StringComparison.OrdinalIgnoreCase);

        /// <summary>Sáng / Đêm: các lựa chọn ngang nhau + đồ uống cả ngày. Trưa / Tối: menu chính + menu phụ.</summary>
        internal static bool IsChoiceMeal(string? meal) => (meal ?? string.Empty).ToUpperInvariant() is "SANG" or "DEM";

        /// <summary>Số lựa chọn tối đa của tuần: sáng / đêm 5; trưa / tối 3 (menu chính + 2 menu phụ – D-229 b).</summary>
        internal static int MaxOptionsOf(string? meal) => IsChoiceMeal(meal) ? WeekOptionMax : 3;

        /// <summary>Tên lựa chọn hiện ở mọi màn (D-229 n: so sánh duyệt nêu đúng lựa chọn).</summary>
        public static string OptionName(string? meal, int no)
            => no >= CustomerOptionMin ? $"Menu riêng {no}" : IsChoiceMeal(meal) ? $"Lựa chọn {no}" : no <= 1 ? "Menu chính" : $"Menu phụ {no - 1}";

        /// <summary>Lựa chọn tuần là menu riêng của khách? Tuần nhiều lựa chọn: 6 – 9; tuần cũ: mọi lựa chọn ≥ 2 (như trước).</summary>
        public static bool IsCustomerOption(bool lc, int? optionNo) => lc ? optionNo >= CustomerOptionMin : optionNo > 1;

        /// <summary>Lựa chọn của tuần đang có theo bữa: dòng dấu + mọi số 1 – 5 có món (luôn có lựa chọn 1).</summary>
        internal static Dictionary<string, SortedSet<int>> OptionsOf(Menu? menu, IEnumerable<MenuLine>? lines = null)
        {
            var map = MenuSetRules.Meals.ToDictionary(m => m, _ => new SortedSet<int> { 1 }, StringComparer.OrdinalIgnoreCase);
            foreach (string part in (StateLine(menu?.Note, OptionsMark) ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split(':');
                if (kv.Length == 2 && map.TryGetValue(kv[0], out var set))
                {
                    foreach (var n in kv[1].Split(',', StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (int.TryParse(n, NumberStyles.Integer, CultureInfo.InvariantCulture, out int no) && no >= 1 && no <= MaxOptionsOf(kv[0]))
                        {
                            set.Add(no);
                        }
                    }
                }
            }
            foreach (var l in lines ?? [])
            {
                if (l.SequenceNo is { } no && no >= 1 && no <= WeekOptionMax && map.TryGetValue(l.MealType ?? string.Empty, out var set))
                {
                    set.Add(no);
                }
            }
            return map;
        }

        internal static string? WithOptions(string? note, Dictionary<string, SortedSet<int>> map)
            => WithStateLine(note, OptionsMark, string.Join(' ', MenuSetRules.Meals.Where(map.ContainsKey).Select(m => m + ":" + string.Join(',', map[m]))));

        internal static Dictionary<string, SortedSet<int>> DefaultOptions()
            => MenuSetRules.Meals.ToDictionary(m => m, m => new SortedSet<int>(Enumerable.Range(1, LcDefaultOptions.GetValueOrDefault(m, 1))), StringComparer.OrdinalIgnoreCase);

        /// <summary>Dòng món của một dòng thực đơn (0 = chưa biết – dòng nhập Excel / dữ liệu khác: xếp theo nhóm món lúc dựng bảng).</summary>
        internal static int SlotOf(MenuLine l)
        {
            int s = l.SortOrder - MealSort(l.MealType);
            return s is >= 1 and < 100 ? s : 0;
        }

        private static bool IsCopy(MenuLine l) => l.Note == InheritNote || l.Note == DrinkNote;

        /// <summary>Dòng của nhóm món (theo tên DishCategory): dòng đầu còn trống nhận nhóm đó; đồ uống → <see cref="DrinkSlot"/>; không khớp → món thêm (≥ 10).</summary>
        internal static int SlotForCategory(string meal, string? category, ISet<int> taken)
        {
            if (IsChoiceMeal(meal) && string.Equals(category?.Trim(), DrinkGroup, StringComparison.OrdinalIgnoreCase))
            {
                return DrinkSlot;
            }
            foreach (var s in LcSlots.GetValueOrDefault(meal) ?? [])
            {
                if (!taken.Contains(s.No) && s.Categories.Any(c => string.Equals(c, category?.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    return s.No;
                }
            }
            int x = ExtraSlot;
            while (taken.Contains(x))
            {
                x++;
            }
            return x;
        }

        // ------------------------------------------------------------------ ghi

        /// <summary>Thêm số lựa chọn vào dòng dấu của thực đơn (chưa commit).</summary>
        private async Task EnsureOptionListedAsync(Guid menuId, string meal, int option)
        {
            var entity = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menuId && !m.IsDeleted)!;
            var lines = await _unitOfWork.DbContext.MenuLine.AsNoTracking().Where(l => l.MenuId == menuId && !l.IsDeleted && l.SequenceNo <= WeekOptionMax).ToListAsync();
            var map = OptionsOf(entity, lines);
            if (map[meal].Add(option) || StateLine(entity.Note, OptionsMark) == null)
            {
                entity.Note = WithOptions(entity.Note, map);
                _unitOfWork.MenuRepository.Update(entity);
            }
        }

        /// <summary>
        /// Đặt / xóa món một ô (bữa, lựa chọn, dòng, ngày) – chỉ đúng lựa chọn đó (D-229 f). Đồ uống sáng / đêm luôn ghi ở lựa chọn 1 rồi chép cho mọi lựa chọn.
        /// Menu phụ xóa món → ô lấy lại theo menu chính. Commit + đồng bộ bản chép trong cùng giao dịch của người gọi.
        /// </summary>
        private async Task LcSetDishAsync(Guid menuId, string meal, int option, int slot, int day, Guid? dishId)
        {
            var db = _unitOfWork.DbContext;
            if (slot == DrinkSlot)
            {
                option = 1;
            }
            var own = await db.MenuLine.Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == meal && l.SequenceNo == option && l.DayOfWeek == day && l.Note != InheritNote && l.Note != DrinkNote).ToListAsync();
            var line = own.Where(l => SlotOf(l) == slot).OrderBy(l => l.CreatedDate).FirstOrDefault();
            if (dishId == null)
            {
                if (line != null)
                {
                    line.IsDeleted = true;
                    _unitOfWork.MenuLineRepository.Update(line);
                }
            }
            else if (line != null)
            {
                line.DishId = dishId.Value;
                line.SourceMenuId = null;
                _unitOfWork.MenuLineRepository.Update(line);
            }
            else
            {
                _unitOfWork.MenuLineRepository.Add(new MenuLine
                {
                    Id = Guid.NewGuid(), MenuId = menuId, DishId = dishId.Value, MealType = meal, SequenceNo = option, DayOfWeek = day, SortOrder = MealSort(meal) + slot,
                    PortionQty = 1, IsRequired = !(LcSlots.GetValueOrDefault(meal)?.FirstOrDefault(s => s.No == slot)?.Optional ?? false),
                });
            }
            await EnsureOptionListedAsync(menuId, meal, option);
            await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            await LcSyncDayAsync(menuId, meal, day);
        }

        /// <summary>
        /// Điền một lựa chọn của một ô bằng menu soạn sẵn (D-229 d): món của menu xếp vào dòng theo nhóm món, SourceMenuId = menu. Chỉ chạm lựa chọn đó (D-229 f).
        /// Đồ uống của menu thành đồ uống cả ngày khi ngày chưa có. null = xóa món tự khai của lựa chọn.
        /// </summary>
        private async Task LcApplySetAsync(Guid menuId, string meal, int option, int day, SetCandidate? set)
        {
            await LcApplyLines(_unitOfWork, menuId, meal, option, day, set?.Id, set?.Lines, null);
            await EnsureOptionListedAsync(menuId, meal, option);
            await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            await LcSyncDayAsync(menuId, meal, day);
        }

        /// <summary>Thay món tự khai của (lựa chọn, ngày) bằng món của menu (xếp vào dòng theo nhóm món) – chưa lưu; dùng chung với duyệt đổi cả menu sau công bố.</summary>
        internal static async Task LcApplyLines(IUnitOfWork uow, Guid menuId, string meal, int option, int day, Guid? setId,
            IReadOnlyList<(Guid DishId, decimal? Portion, decimal? StandardQuantity)>? setLines, string? note)
        {
            var _unitOfWork = uow;
            var db = _unitOfWork.DbContext;
            var own = await db.MenuLine.Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == meal && l.SequenceNo == option && l.DayOfWeek == day && l.Note != InheritNote && l.Note != DrinkNote).ToListAsync();
            // Giữ đồ uống cả ngày (dòng của lựa chọn 1) – xóa / đổi menu của lựa chọn 1 không làm mất đồ uống của các lựa chọn khác.
            foreach (var l in own.Where(l => !(option == 1 && SlotOf(l) == DrinkSlot && IsChoiceMeal(meal))))
            {
                l.IsDeleted = true;
                _unitOfWork.MenuLineRepository.Update(l);
            }
            if (setLines != null)
            {
                var cats = await CategoryNamesOf(uow, setLines.Select(x => x.DishId));
                bool hasDrink = option == 1
                    ? own.Any(l => SlotOf(l) == DrinkSlot)
                    : await db.MenuLine.AsNoTracking().AnyAsync(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == meal && l.SequenceNo == 1 && l.DayOfWeek == day && l.SortOrder == MealSort(meal) + DrinkSlot && l.Note == null);
                var taken = new HashSet<int>();
                foreach (var (dishId, portion, std) in setLines)
                {
                    int slot = SlotForCategory(meal, cats.GetValueOrDefault(dishId), taken);
                    if (slot == DrinkSlot)
                    {
                        if (hasDrink)
                        {
                            continue;
                        }
                        hasDrink = true;
                    }
                    taken.Add(slot);
                    _unitOfWork.MenuLineRepository.Add(new MenuLine
                    {
                        Id = Guid.NewGuid(), MenuId = menuId, DishId = dishId, MealType = meal, SequenceNo = slot == DrinkSlot ? 1 : option, DayOfWeek = day, SortOrder = MealSort(meal) + slot,
                        PortionQty = portion is > 0 ? portion : 1m, StandardQuantity = std, IsRequired = true, SourceMenuId = setId, Note = note,
                    });
                }
            }
        }

        private Task<Dictionary<Guid, string?>> CategoryNamesAsync(IEnumerable<Guid> dishIds) => CategoryNamesOf(_unitOfWork, dishIds);

        private static async Task<Dictionary<Guid, string?>> CategoryNamesOf(IUnitOfWork _unitOfWork, IEnumerable<Guid> dishIds)
        {
            var ids = dishIds.Distinct().ToList();
            return await (from d in _unitOfWork.DbContext.Dish.AsNoTracking()
                          join c in _unitOfWork.DbContext.DishCategory.AsNoTracking() on (d.DishCategoryId ?? d.CategoryId) equals c.Id into cj
                          from c in cj.DefaultIfEmpty()
                          where ids.Contains(d.Id)
                          select new { d.Id, Name = c == null ? null : c.Name }).ToDictionaryAsync(x => x.Id, x => x.Name);
        }

        /// <summary>
        /// Đồng bộ bản chép của một (bữa, ngày) – chạy lại được, kết quả như nhau:
        /// trưa / tối – menu phụ đã khai ít nhất một món trong ngày nhận bản chép <see cref="InheritNote"/> của mọi dòng menu chính mà menu phụ không tự khai (D-229 c);
        /// sáng / đêm – lựa chọn ≥ 2 có món trong ngày nhận bản chép đồ uống của lựa chọn 1 (D-229 a). Menu riêng của khách (6 – 9) không đụng. Commit.
        /// </summary>
        private Task LcSyncDayAsync(Guid menuId, string meal, int day) => LcSyncDay(_unitOfWork, menuId, meal, day);

        /// <summary>Đồng bộ dòng chép của (bữa, ngày) – dùng chung với duyệt đổi món sau công bố (MenuChangeRequestService). Gọi sau khi đã lưu dòng tự khai.</summary>
        internal static async Task LcSyncDay(IUnitOfWork uow, Guid menuId, string meal, int day)
        {
            var _unitOfWork = uow;
            var lines = await _unitOfWork.DbContext.MenuLine.Where(l => l.MenuId == menuId && !l.IsDeleted && l.MealType == meal && l.DayOfWeek == day && l.SequenceNo >= 1 && l.SequenceNo <= WeekOptionMax).ToListAsync();
            var want = new List<MenuLine>();
            var main = lines.Where(l => l.SequenceNo == 1 && !IsCopy(l)).ToList();
            foreach (var g in lines.Where(l => l.SequenceNo > 1 && !IsCopy(l)).GroupBy(l => l.SequenceNo!.Value))
            {
                if (IsChoiceMeal(meal))
                {
                    if (g.Any(l => SlotOf(l) != DrinkSlot))
                    {
                        want.AddRange(main.Where(l => SlotOf(l) == DrinkSlot).Select(l => CopyOf(l, g.Key, DrinkNote)));
                    }
                    continue;
                }
                var ownSlots = g.Select(SlotOf).ToHashSet();
                // Dòng 1 – 7 và món thêm (≥ 10, vd bổ sung món sau công bố) của menu chính mà menu phụ không tự khai.
                want.AddRange(main.Where(l => SlotOf(l) >= 1 && SlotOf(l) != DrinkSlot && !ownSlots.Contains(SlotOf(l))).Select(l => CopyOf(l, g.Key, InheritNote)));
            }
            var have = lines.Where(IsCopy).ToList();
            static string Key(MenuLine l) => $"{l.SequenceNo}|{l.SortOrder}|{l.DishId}|{l.Note}|{l.PortionQty}";
            var haveLeft = have.ToList();
            foreach (var w in want)
            {
                var hit = haveLeft.FirstOrDefault(h => Key(h) == Key(w));
                if (hit != null)
                {
                    haveLeft.Remove(hit);
                    continue;
                }
                _unitOfWork.MenuLineRepository.Add(w);
            }
            foreach (var h in haveLeft)
            {
                h.IsDeleted = true;
                _unitOfWork.MenuLineRepository.Update(h);
            }
            if (haveLeft.Count > 0 || want.Count > have.Count - haveLeft.Count)
            {
                await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            }
        }

        private static MenuLine CopyOf(MenuLine l, int option, string note) => new()
        {
            Id = Guid.NewGuid(), MenuId = l.MenuId, DishId = l.DishId, MealType = l.MealType, SequenceNo = option, DayOfWeek = l.DayOfWeek, SortOrder = l.SortOrder,
            PortionQty = l.PortionQty, StandardQuantity = l.StandardQuantity, IsRequired = l.IsRequired, Note = note,
        };

        /// <summary>Đồng bộ lại mọi (bữa, ngày) mở của thực đơn – sau chép tuần / nhập Excel / gợi ý.</summary>
        private async Task LcSyncAllAsync(Guid menuId, int fromDay = 1)
        {
            foreach (string meal in MenuSetRules.Meals)
            {
                for (int day = Math.Max(1, fromDay); day <= 7; day++)
                {
                    await LcSyncDayAsync(menuId, meal, day);
                }
            }
        }

        private static string? LcCellError(string meal, int option, int slot)
        {
            if (option < 1 || option > MaxOptionsOf(meal))
            {
                return string.Format(ConstantHelper.Message.MenuOptionInvalid, MealName(meal), MaxOptionsOf(meal));
            }
            bool okSlot = slot == DrinkSlot ? IsChoiceMeal(meal) : slot >= ExtraSlot || (LcSlots.GetValueOrDefault(meal)?.Any(s => s.No == slot) ?? false);
            return okSlot ? null : string.Format(ConstantHelper.Message.MenuLcRowInvalid, MealName(meal));
        }

        /// <summary>SaveCell cho tuần nhiều lựa chọn: <c>Slot</c> = số dòng (<see cref="MenuWeekRowModel.RowNo"/>), <c>OptionNo</c> = lựa chọn.</summary>
        private async Task<IResult<MenuWeekModel>> LcSaveCellAsync(Menu menu, string meal, MenuCellRequest request)
        {
            if (LcCellError(meal, request.OptionNo, request.Slot) is { } bad)
            {
                return Result<MenuWeekModel>.Fail(bad);
            }
            if (request.DishId is { } did && !await _unitOfWork.DbContext.Dish.AsNoTracking().AnyAsync(d => d.Id == did && !d.IsDeleted && (d.Status == null || d.Status == "Active")))
            {
                return Result<MenuWeekModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            using (var tran = await _unitOfWork.OpenTransaction())
            {
                try
                {
                    await LcSetDishAsync(menu.Id, meal, request.OptionNo, request.Slot, request.Day, request.DishId);
                    _unitOfWork.CommitTransaction();
                }
                catch
                {
                    _unitOfWork.RollbackTransaction();
                    throw;
                }
            }
            return Result<MenuWeekModel>.Success(await BuildWeekAsync(OrderService.MondayOf(menu.EffectiveFrom ?? _clock.Today)), ConstantHelper.Message.SaveSuccess);
        }

        /// <summary>D-229 d: thêm lựa chọn (số trống nhỏ nhất 2 – tối đa của bữa).</summary>
        public async Task<IResult<MenuWeekModel>> AddOption(MenuOptionRequest request)
        {
            try
            {
                var (menu, error) = await EditableMenuAsync(request.Id);
                if (error != null)
                {
                    return Result<MenuWeekModel>.Fail(error);
                }
                string? meal = CellMeal(request.MealType);
                if (!IsLc(menu) || meal == null)
                {
                    return Result<MenuWeekModel>.Fail(meal == null ? ConstantHelper.Message.MenuCellInvalid : ConstantHelper.Message.MenuLcNotThisMode);
                }
                var lines = await _unitOfWork.DbContext.MenuLine.AsNoTracking().Where(l => l.MenuId == menu!.Id && !l.IsDeleted && l.SequenceNo <= WeekOptionMax).ToListAsync();
                var map = OptionsOf(menu, lines);
                int next = Enumerable.Range(2, MaxOptionsOf(meal) - 1).FirstOrDefault(n => !map[meal].Contains(n));
                if (next == 0)
                {
                    return Result<MenuWeekModel>.Fail(string.Format(ConstantHelper.Message.MenuOptionFull, MealName(meal), MaxOptionsOf(meal)));
                }
                map[meal].Add(next);
                var entity = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menu!.Id && !m.IsDeleted)!;
                entity.Note = WithOptions(entity.Note, map);
                _unitOfWork.MenuRepository.Update(entity);
                await _unitOfWork.MenuRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                return Result<MenuWeekModel>.Success(await BuildWeekAsync(OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today)),
                    string.Format(ConstantHelper.Message.MenuOptionAdded, OptionName(meal, next), MealName(meal)));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " AddOption: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// D-229 d, f: bỏ một lựa chọn (không bỏ lựa chọn 1). Đang có suất đăng ký → phải xác nhận; suất chuyển về lựa chọn 1 cùng đơn (cộng vào dòng lựa chọn 1 nếu có).
        /// Ngày đã khóa giữ món. Không đánh số lại lựa chọn sau (dòng đơn giữ đúng số – PROGRESS "Quyết định tự chọn" 2).
        /// </summary>
        public async Task<IResult<MenuWeekModel>> RemoveOption(MenuOptionRequest request)
        {
            try
            {
                var (menu, error) = await EditableMenuAsync(request.Id);
                if (error != null)
                {
                    return Result<MenuWeekModel>.Fail(error);
                }
                string? meal = CellMeal(request.MealType);
                if (!IsLc(menu) || meal == null)
                {
                    return Result<MenuWeekModel>.Fail(meal == null ? ConstantHelper.Message.MenuCellInvalid : ConstantHelper.Message.MenuLcNotThisMode);
                }
                int no = request.OptionNo;
                if (no <= 1)
                {
                    return Result<MenuWeekModel>.Fail(string.Format(ConstantHelper.Message.MenuOptionMainFixed, OptionName(meal, 1)));
                }
                if (no > MaxOptionsOf(meal))
                {
                    return Result<MenuWeekModel>.Fail(string.Format(ConstantHelper.Message.MenuOptionInvalid, MealName(meal), MaxOptionsOf(meal)));
                }
                var db = _unitOfWork.DbContext;
                DateTime monday = OrderService.MondayOf(menu!.EffectiveFrom ?? _clock.Today);
                int locked = LockedDaysOf(monday);
                DateTime dFrom = monday.AddDays(locked), dEnd = monday.AddDays(7);
                var moved = await (from o in db.Order
                                   join l in db.OrderLine on o.Id equals l.OrderId
                                   where !o.IsDeleted && !l.IsDeleted && o.Status != OrderStatus.Cancelled && o.MealDate >= dFrom && o.MealDate < dEnd
                                         && l.MenuOptionNo == no && l.MealType == meal && (l.MenuId == null || l.MenuId == menu.Id)
                                   select l).ToListAsync();
                decimal qty = moved.Sum(l => l.Quantity);
                if (qty > 0 && !request.Confirm)
                {
                    return Result<MenuWeekModel>.Fail(string.Format(ConstantHelper.Message.MenuOptionHasPortions, OptionName(meal, no), MealName(meal), DeliveryRules.Num(qty), OptionName(meal, 1)));
                }
                using (var tran = await _unitOfWork.OpenTransaction())
                {
                    try
                    {
                        var orderIds = moved.Select(l => l.OrderId).Distinct().ToList();
                        var mains = await db.OrderLine.Where(l => orderIds.Contains(l.OrderId) && !l.IsDeleted && l.MealType == meal && (l.MenuOptionNo ?? 1) == 1).ToListAsync();
                        foreach (var l in moved)
                        {
                            var target = mains.FirstOrDefault(m => m.OrderId == l.OrderId && m.ShiftId == l.ShiftId && m.ContractMealId == l.ContractMealId);
                            if (target != null)
                            {
                                OrderMoney.SetQuantity(target, target.Quantity + l.Quantity);
                                _unitOfWork.OrderLineRepository.Update(target);
                                l.IsDeleted = true;
                            }
                            else
                            {
                                l.MenuOptionNo = 1;
                                mains.Add(l);
                            }
                            _unitOfWork.OrderLineRepository.Update(l);
                        }
                        // KHT-FIX-3 (FIX3-1.4): tính lại tổng đơn sau khi gộp dòng – dòng đang theo dõi (đã sửa ở trên) + các dòng khác của đơn.
                        var allLines = await db.OrderLine.Where(l => orderIds.Contains(l.OrderId) && !l.IsDeleted).ToListAsync();
                        foreach (var o in await db.Order.Where(o => orderIds.Contains(o.Id)).ToListAsync())
                        {
                            OrderMoney.Retotal(o, allLines.Where(l => l.OrderId == o.Id));
                            _unitOfWork.OrderRepository.Update(o);
                        }
                        var lines = await db.MenuLine.Where(l => l.MenuId == menu.Id && !l.IsDeleted && l.MealType == meal && l.SequenceNo == no && l.DayOfWeek > locked).ToListAsync();
                        foreach (var l in lines)
                        {
                            l.IsDeleted = true;
                            _unitOfWork.MenuLineRepository.Update(l);
                        }
                        bool keptLocked = await db.MenuLine.AsNoTracking().AnyAsync(l => l.MenuId == menu.Id && !l.IsDeleted && l.MealType == meal && l.SequenceNo == no && l.DayOfWeek <= locked);
                        var entity = _unitOfWork.MenuRepository.GetSingle(m => m.Id == menu.Id && !m.IsDeleted)!;
                        var map = OptionsOf(entity);
                        if (!keptLocked)
                        {
                            map[meal].Remove(no);
                        }
                        entity.Note = WithOptions(entity.Note, map);
                        _unitOfWork.MenuRepository.Update(entity);
                        await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                        _unitOfWork.CommitTransaction();
                        string tail = (qty > 0 ? string.Format(ConstantHelper.Message.MenuOptionRemovedMoved, DeliveryRules.Num(qty), OptionName(meal, 1)) : string.Empty)
                            + (keptLocked ? ConstantHelper.Message.MenuOptionLockedKept : string.Empty);
                        return Result<MenuWeekModel>.Success(await BuildWeekAsync(monday), string.Format(ConstantHelper.Message.MenuOptionRemoved, OptionName(meal, no), MealName(meal), tail));
                    }
                    catch
                    {
                        _unitOfWork.RollbackTransaction();
                        throw;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RemoveOption: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Xóa trắng tuần nhiều lựa chọn: mọi món lựa chọn 1 – 5 ngày còn mở; giữ menu riêng của khách (6 – 9) như kiểu cũ giữ menu thêm.</summary>
        private async Task LcClearAsync(Guid menuId, int lockedDays)
        {
            var lines = await _unitOfWork.DbContext.MenuLine.Where(l => l.MenuId == menuId && !l.IsDeleted && l.DayOfWeek > lockedDays && l.SequenceNo <= WeekOptionMax).ToListAsync();
            foreach (var l in lines)
            {
                l.IsDeleted = true;
                _unitOfWork.MenuLineRepository.Update(l);
            }
            await _unitOfWork.MenuLineRepository.CommitAsync(ConstantHelper.TypeSave.Update);
        }

        // ------------------------------------------------------------------ dựng bảng (GetWeek)

        /// <summary>
        /// Bảng nhiều lựa chọn cho <see cref="MenuWeekModel"/>: mỗi bữa → các lựa chọn của tuần (1 – 5) → các dòng món × 7 ngày; giá thành / FC từng lựa chọn từng ngày
        /// (gồm món lấy theo menu chính và đồ uống). Menu riêng của khách (6 – 9) không lên bảng lập (bước 3). Trả số ô trống / trùng để thay số của kiểu cũ.
        /// </summary>
        private (int Empty, int Duplicate) LcBuildMeals(MenuWeekModel model, Menu? menu, List<MenuLine> lines, IReadOnlyDictionary<Guid, DishInfo> dishes,
            IReadOnlyList<(Guid Id, string? Name)> categories, IReadOnlyDictionary<string, decimal> prices, DateTime monday, HashSet<string> noServe, List<MenuLine> prevLines,
            ref decimal fcSum, ref int fcN, Dictionary<DateTime, Dictionary<(Guid MenuId, string MealType), List<MenuOptionModel>>>? costs = null)
        {
            string? CatName(Guid? id) => id is { } g ? categories.Where(c => c.Id == g).Select(c => c.Name).FirstOrDefault() : null;
            var map = OptionsOf(menu, lines);
            int locked = LockedDaysOf(monday), empty = 0, dup = 0;
            foreach (string meal in WeekMealOrder)
            {
                var mm = new MenuWeekMealModel
                {
                    MealType = meal, MealName = MealLabel(meal), Price = prices.TryGetValue(meal, out var p) ? p : null, MaxOptions = MaxOptionsOf(meal),
                };
                var ml = lines.Where(l => string.Equals(l.MealType, meal, StringComparison.OrdinalIgnoreCase) && l.SequenceNo is >= 1 and <= WeekOptionMax).ToList();
                // Dòng chưa biết vị trí (nhập Excel / dữ liệu khác): xếp theo nhóm món, theo thứ tự SortOrder.
                var slotOf = new Dictionary<Guid, int>();
                foreach (var g in ml.GroupBy(l => (l.SequenceNo, l.DayOfWeek, Copy: IsCopy(l))))
                {
                    var taken = new HashSet<int>();
                    foreach (var l in g.OrderBy(l => SlotOf(l) == 0).ThenBy(l => l.SortOrder).ThenBy(l => l.CreatedDate))
                    {
                        int s = SlotOf(l);
                        if (s == 0 || taken.Contains(s))
                        {
                            s = SlotForCategory(meal, CatName(dishes.GetValueOrDefault(l.DishId)?.CategoryId), taken);
                        }
                        taken.Add(s);
                        slotOf[l.Id] = s;
                    }
                }
                var slots = LcSlots.GetValueOrDefault(meal) ?? [];
                bool served(int day) => !noServe.Contains(NoServeKey(day, meal));
                if (IsChoiceMeal(meal))
                {
                    var drink = new MenuWeekRowModel { RowNo = DrinkSlot, CategoryName = DrinkRowSlot.Label, Optional = false };
                    for (int day = 1; day <= 7; day++)
                    {
                        var dl = ml.Where(l => l.SequenceNo == 1 && l.DayOfWeek == day && !IsCopy(l) && slotOf[l.Id] == DrinkSlot).OrderBy(l => l.CreatedDate).FirstOrDefault();
                        var cell = LcCell(dl, day, dishes);
                        if (dl == null && served(day) && day > locked && ml.Any(l => l.DayOfWeek == day))
                        {
                            cell.Flag = FlagEmpty;
                        }
                        // D-229 e: đồ uống không lặp ngày liền trước.
                        if (dl != null && ml.Any(l => l.SequenceNo == 1 && l.DayOfWeek == day - 1 && !IsCopy(l) && slotOf[l.Id] == DrinkSlot && l.DishId == dl.DishId) && cell.Flag == null)
                        {
                            cell.Flag = FlagDuplicate;
                        }
                        drink.ListCell.Add(cell);
                    }
                    mm.DrinkRow = drink;
                }
                foreach (int opt in map[meal])
                {
                    var ol = ml.Where(l => l.SequenceNo == opt).ToList();
                    bool sub = !IsChoiceMeal(meal) && opt > 1;
                    var option = new MenuWeekOptionModel { OptionNo = opt, Name = OptionName(meal, opt), IsMain = opt == 1 };
                    var rowNos = sub
                        ? SubOpenSlots.Concat(ol.Where(l => !IsCopy(l)).Select(l => slotOf[l.Id])).Where(s => s != DrinkSlot).Distinct().OrderBy(s => s).ToList()
                        : slots.Select(s => s.No).Concat(ol.Where(l => !IsCopy(l)).Select(l => slotOf[l.Id])).Where(s => s != DrinkSlot).Distinct().OrderBy(s => s).ToList();
                    foreach (int no in rowNos)
                    {
                        var def = slots.FirstOrDefault(s => s.No == no);
                        var row = new MenuWeekRowModel { RowNo = no, Slot = 0, CategoryName = def?.Label ?? "Món thêm", Inherit = sub, Optional = def?.Optional ?? true, Extra = def == null };
                        for (int day = 1; day <= 7; day++)
                        {
                            var ownLine = ol.Where(l => l.DayOfWeek == day && !IsCopy(l) && slotOf[l.Id] == no).OrderBy(l => l.CreatedDate).FirstOrDefault();
                            var line = ownLine ?? (sub ? ol.FirstOrDefault(l => l.DayOfWeek == day && l.Note == InheritNote && slotOf[l.Id] == no) : null);
                            MenuWeekCellModel cell;
                            if (line == null && sub)
                            {
                                // Menu phụ chưa khai món trong ngày → hiện món của menu chính (chữ mờ "Như menu chính").
                                var mainLine = ml.Where(l => l.SequenceNo == 1 && l.DayOfWeek == day && !IsCopy(l) && slotOf[l.Id] == no).OrderBy(l => l.CreatedDate).FirstOrDefault();
                                cell = LcCell(mainLine, day, dishes);
                                cell.LineId = null;
                                cell.Inherited = mainLine != null;
                            }
                            else
                            {
                                cell = LcCell(line, day, dishes);
                                cell.Inherited = line != null && line.Note == InheritNote;
                            }
                            // Ô trống cần báo: dòng bắt buộc của menu chính / lựa chọn 1, hoặc của lựa chọn khác đã có món trong ngày (lựa chọn chưa dùng ngày đó không báo).
                            bool needed = !sub && !row.Optional && served(day) && day > locked && (opt == 1 || ol.Any(l => l.DayOfWeek == day && !IsCopy(l)));
                            if (line == null && needed)
                            {
                                cell.Flag = FlagEmpty;
                                empty++;
                            }
                            else if (ownLine != null && cell.Flag == null && no == 1 && LcDuplicateMain(meal, opt, day, ownLine.DishId, ml, slotOf))
                            {
                                cell.Flag = FlagDuplicate;
                                dup++;
                            }
                            row.ListCell.Add(cell);
                        }
                        option.ListRow.Add(row);
                    }
                    for (int day = 1; day <= 7; day++)
                    {
                        var dayLines = ol.Where(l => l.DayOfWeek == day).ToList();
                        if (sub && !dayLines.Any(l => !IsCopy(l)))
                        {
                            // Menu phụ chưa khai trong ngày = chưa có (không đặt suất được) – không tính giá.
                            option.ListCost.Add(0m);
                            option.ListMissingCost.Add(0);
                            option.ListFcPct.Add(null);
                            continue;
                        }
                        if (IsChoiceMeal(meal) && opt == 1 && dayLines.Count == 0)
                        {
                            option.ListCost.Add(0m);
                            option.ListMissingCost.Add(0);
                            option.ListFcPct.Add(null);
                            continue;
                        }
                        decimal cost = dayLines.Sum(l => (dishes.GetValueOrDefault(l.DishId)?.Cost ?? 0m) * (l.PortionQty ?? 1m));
                        int missing = dayLines.Count(l => dishes.GetValueOrDefault(l.DishId)?.Cost is not > 0);
                        // KHT-FIX-3 (D-232 l): giá thành đúng ngày ăn, đã áp đổi món – cùng con số với bước 4.
                        if (menu != null && costs != null && costs.TryGetValue(monday.AddDays(day - 1), out var dayCosts) && MenuOptionRules.Of(dayCosts, menu.Id, meal).FirstOrDefault(o => o.OptionNo == opt) is { } co)
                        {
                            (cost, missing) = (co.Cost, co.MissingCost);
                        }
                        option.ListMissingCost.Add(missing);
                        option.ListCost.Add(Math.Round(cost, 0));
                        decimal? fc = missing == 0 && mm.Price is > 0 && cost > 0 ? Math.Round(cost / mm.Price.Value * 100m, 1) : null;
                        option.ListFcPct.Add(fc);
                        if (fc is { } f)
                        {
                            fcSum += f;
                            fcN++;
                            if (f > model.FcTargetPct)
                            {
                                model.FcOver++;
                                model.ListFcOver.Add(new MenuWeekFcOverModel
                                {
                                    Date = monday.AddDays(day - 1), MealType = meal, MealName = mm.MealName, OptionNo = opt,
                                    Cost = Math.Round(cost, 0), Price = mm.Price, FcPct = f, DiffPct = f - model.FcTargetPct,
                                });
                            }
                        }
                    }
                    mm.ListOption.Add(option);
                }
                mm.CanAddOption = map[meal].Count < mm.MaxOptions;
                model.ListMeal.Add(mm);
            }
            return (empty, dup);
        }

        private static MenuWeekCellModel LcCell(MenuLine? line, int day, IReadOnlyDictionary<Guid, DishInfo> dishes)
        {
            var cell = new MenuWeekCellModel { Day = day };
            if (line == null)
            {
                return cell;
            }
            var d = dishes.GetValueOrDefault(line.DishId);
            cell.LineId = line.Id;
            cell.DishId = line.DishId;
            cell.DishName = d?.Name;
            cell.Cost = d?.Cost is { } c ? Math.Round(c * (line.PortionQty ?? 1m), 0) : null;
            if (d is { HasRecipe: false })
            {
                cell.Flag = FlagNoRecipe;
            }
            return cell;
        }

        /// <summary>D-229 e: trong một ngày các lựa chọn của một bữa không trùng món chính; trưa / tối thêm: món chính không lặp trong tuần (như kiểu cũ). Sáng / đêm lặp giữa các ngày không cảnh báo.</summary>
        private static bool LcDuplicateMain(string meal, int opt, int day, Guid dishId, List<MenuLine> ml, Dictionary<Guid, int> slotOf)
        {
            bool sameDay = ml.Any(l => l.SequenceNo != opt && l.DayOfWeek == day && !IsCopy(l) && slotOf.GetValueOrDefault(l.Id) is 1 or 2 && l.DishId == dishId);
            if (sameDay || IsChoiceMeal(meal))
            {
                return sameDay;
            }
            return ml.Any(l => l.DayOfWeek != day && !IsCopy(l) && slotOf.GetValueOrDefault(l.Id) is 1 or 2 && l.DishId == dishId);
        }
    }
}

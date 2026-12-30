using AppDelicare.Data.Connection;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// ORD-OPT-1 (D-74 a): lựa chọn của thực đơn = set món – <c>MenuLine.SequenceNo</c> (trống / ≤ 0 = 1) của (thực đơn, loại suất, thứ của ngày ăn).
    /// Dùng chung cho mẫu tạo đơn, kiểm dòng đơn, chi tiết đơn, đăng ký suất tuần, phiếu đăng ký.
    /// </summary>
    public static class MenuOptionRules
    {
        /// <summary>TDM-4: món chính của bữa – nhóm "Món chính" (Trưa / Tối), "Món ăn sáng", "Món ăn đêm" (trừ nhóm đồ uống).</summary>
        public static bool IsMainDish(string? categoryName)
            => categoryName != null && !categoryName.Contains("uống", StringComparison.OrdinalIgnoreCase)
               && (categoryName.Contains("chính", StringComparison.OrdinalIgnoreCase) || categoryName.Contains("ăn sáng", StringComparison.OrdinalIgnoreCase) || categoryName.Contains("ăn đêm", StringComparison.OrdinalIgnoreCase));

        public static int OptionOf(int? sequenceNo) => sequenceNo is > 0 ? sequenceNo.Value : 1;

        /// <summary>Lựa chọn (kèm món, theo SortOrder) của nhiều thực đơn cho 1 ngày: khóa = (MenuId, MealType chữ hoa).</summary>
        public static async Task<Dictionary<(Guid MenuId, string MealType), List<MenuOptionModel>>> ForMenusAsync(DatabaseContext db, IEnumerable<Guid> menuIds, DateTime day)
            => (await ForDaysAsync(db, menuIds, [day.Date]))[day.Date];

        /// <summary>
        /// KHT-FIX-3: như <see cref="ForMenusAsync"/> nhưng nhiều ngày một lượt đọc (bước 4 cần cả tuần). <paramref name="applyChanges"/> = thay món đã duyệt đổi sau công bố
        /// (MenuChangeRequest chỉ phủ lên dòng thực đơn) để tiền nguyên liệu tính đúng món sẽ nấu.
        /// </summary>
        public static async Task<Dictionary<DateTime, Dictionary<(Guid MenuId, string MealType), List<MenuOptionModel>>>> ForDaysAsync(DatabaseContext db, IEnumerable<Guid> menuIds,
            IReadOnlyCollection<DateTime> days, bool applyChanges = false)
        {
            var ids = menuIds.Distinct().ToList();
            var all = days.Select(d => d.Date).Distinct().ToDictionary(d => d, _ => new Dictionary<(Guid MenuId, string MealType), List<MenuOptionModel>>());
            if (ids.Count == 0 || all.Count == 0)
            {
                return all;
            }
            var dows = all.Keys.Select(MenuService.MenuDayOf).Distinct().ToList();
            var rows = await (from l in db.MenuLine.AsNoTracking()
                              join d in db.Dish.AsNoTracking() on l.DishId equals d.Id
                              join c in db.DishCategory.AsNoTracking() on (d.DishCategoryId ?? d.CategoryId) equals (Guid?)c.Id into cj
                              from c in cj.DefaultIfEmpty()
                              where ids.Contains(l.MenuId) && !l.IsDeleted && l.DayOfWeek != null && dows.Contains(l.DayOfWeek.Value)
                              select new OptionRow { MenuId = l.MenuId, DayOfWeek = l.DayOfWeek!.Value, MealType = l.MealType, SequenceNo = l.SequenceNo, SortOrder = l.SortOrder, DishId = l.DishId, Code = d.Code, Name = d.Name,
                                  SourceMenuId = l.SourceMenuId, PortionQty = l.PortionQty, StandardCost = d.StandardCost, Cat = c == null ? null : c.Name }).ToListAsync();
            var swaps = applyChanges ? await SwapsAsync(db, ids, all.Keys.Min(), all.Keys.Max()) : [];
            // KHT-ALL U19 (D-230 – U17): giá vốn chuẩn đang hiệu lực ĐÚNG ngày ăn (StandardCost có hiệu lực từ / đến; bản cũ hết hạn vẫn dùng cho ngày trước ngày áp dụng bản mới),
            // không có dòng nào phủ ngày đó thì Dish.StandardCost như cũ.
            var costs = await DishCosts.LoadAsync(db, rows.Select(r => r.DishId).Concat(swaps.Select(s => s.To.DishId)), all.Keys.Min(), all.Keys.Max());
            // MENU-SET-3/4: lựa chọn lấy từ menu nào (Danh sách menu) – tên / mã để in / đối soát / đăng ký suất hiện tên menu.
            var setIds = rows.Where(r => r.SourceMenuId != null).Select(r => r.SourceMenuId!.Value).Distinct().ToList();
            var sets = setIds.Count == 0 ? [] : await db.Menu.AsNoTracking().Where(m => setIds.Contains(m.Id)).Select(m => new { m.Id, m.Code, m.Name }).ToDictionaryAsync(m => m.Id);
            // NLC-4 (D-229 f, h): tuần nhiều lựa chọn – lựa chọn 1 – 5 là của tuần, hiện / in bằng tên lựa chọn ("Menu phụ 1", "Lựa chọn 3").
            var lcMenus = (await db.Menu.AsNoTracking().Where(m => ids.Contains(m.Id) && m.Note != null).Select(m => new { m.Id, m.Note }).ToListAsync())
                .Where(m => MenuService.IsLcNote(m.Note)).Select(m => m.Id).ToHashSet();
            foreach (var (day, result) in all)
            foreach (var g in rows.Where(r => r.MealType != null && r.DayOfWeek == MenuService.MenuDayOf(day)).Select(r => Swapped(r, day, swaps)).GroupBy(r => (r.MenuId, MealType: r.MealType!.Trim().ToUpperInvariant())))
            {
                result[g.Key] = g.GroupBy(r => OptionOf(r.SequenceNo)).OrderBy(o => o.Key).Select(o =>
                {
                    var dishes = o.OrderBy(r => r.SortOrder).ThenBy(r => r.Name)
                        .Select(r => new MenuOptionDishModel { DishId = r.DishId, DishCode = r.Code, DishName = r.Name, IsMain = IsMainDish(r.Cat), IsDrink = r.Cat?.Contains("uống", StringComparison.OrdinalIgnoreCase) == true, PerMeal = r.PortionQty is > 0 ? r.PortionQty.Value : 1m, Cost = costs.On(r.DishId, day, r.StandardCost) is { } dc ? dc * (r.PortionQty is > 0 ? r.PortionQty.Value : 1m) : null }).ToList();
                    Guid? setId = o.Select(r => r.SourceMenuId).FirstOrDefault(x => x != null);
                    var set = setId is { } sid ? sets.GetValueOrDefault(sid) : null;
                    bool week = lcMenus.Contains(g.Key.MenuId) && o.Key < MenuService.CustomerOptionMin;
                    string? optionName = lcMenus.Contains(g.Key.MenuId) ? MenuService.OptionName(g.Key.MealType, o.Key) : null;
                    return new MenuOptionModel
                    {
                        OptionNo = o.Key, ListDish = dishes, DishText = string.Join(" · ", dishes.Select(d => d.DishName)), IsWeekOption = week, OptionName = optionName,
                        SetId = setId, SetCode = set?.Code, SetName = week ? optionName : set?.Name ?? optionName, Cost = dishes.Sum(d => d.Cost ?? 0m), MissingCost = dishes.Count(d => d.Cost == null),
                    };
                }).ToList();
            }
            return all;
        }

        private sealed class OptionRow
        {
            public Guid MenuId { get; init; }
            public int DayOfWeek { get; init; }
            public string? MealType { get; init; }
            public int? SequenceNo { get; init; }
            public int SortOrder { get; init; }
            public Guid DishId { get; init; }
            public string? Code { get; init; }
            public string? Name { get; init; }
            public Guid? SourceMenuId { get; init; }
            public decimal? PortionQty { get; init; }
            public decimal? StandardCost { get; init; }
            public string? Cat { get; init; }
        }

        private sealed record Swap(Guid MenuId, Guid From, DateTime Date, string? Reason, OptionRow To);

        /// <summary>Đổi món cả ô đã duyệt (không tính đổi riêng một đơn, đổi cả menu – hai loại đó đã ghi thẳng vào thực đơn / đơn).</summary>
        private static async Task<List<Swap>> SwapsAsync(DatabaseContext db, List<Guid> menuIds, DateTime from, DateTime to)
        {
            DateTime end = to.AddDays(1);
            var list = await db.MenuChangeRequest.AsNoTracking()
                .Where(r => !r.IsDeleted && r.MenuId != null && menuIds.Contains(r.MenuId.Value) && r.OrderId == null && r.MealDate >= from && r.MealDate < end
                    && r.RequestStatus == AppDelicare.Model.Helper.MenuChangeStatus.Approved && r.OriginalDishId != null && r.RequestedDishId != null)
                .OrderByDescending(r => r.CreatedDate).Select(r => new { MenuId = r.MenuId!.Value, From = r.OriginalDishId!.Value, To = r.RequestedDishId!.Value, r.MealDate, r.Reason }).ToListAsync();
            var ids = list.Select(r => r.To).Distinct().ToList();
            var dishes = ids.Count == 0 ? [] : await (from d in db.Dish.AsNoTracking()
                                                      join c in db.DishCategory.AsNoTracking() on (d.DishCategoryId ?? d.CategoryId) equals (Guid?)c.Id into cj
                                                      from c in cj.DefaultIfEmpty()
                                                      where ids.Contains(d.Id)
                                                      select new OptionRow { DishId = d.Id, Code = d.Code, Name = d.Name, StandardCost = d.StandardCost, Cat = c == null ? null : c.Name }).ToDictionaryAsync(d => d.DishId);
            return [.. list.Where(r => MenuChangeScope.ParseSwap(r.Reason) == null && MenuChangeScope.Parse(r.Reason) is var p && (p.MealType == null || p.AllPortions) && dishes.ContainsKey(r.To))
                .Select(r => new Swap(r.MenuId, r.From, r.MealDate.Date, r.Reason, dishes[r.To]))];
        }

        private static OptionRow Swapped(OptionRow r, DateTime day, List<Swap> swaps)
        {
            var s = swaps.FirstOrDefault(x => x.MenuId == r.MenuId && x.From == r.DishId && x.Date == day && MenuChangeScope.Matches(x.Reason, r.MealType, OptionOf(r.SequenceNo)));
            return s == null ? r : new OptionRow
            {
                MenuId = r.MenuId, DayOfWeek = r.DayOfWeek, MealType = r.MealType, SequenceNo = r.SequenceNo, SortOrder = r.SortOrder, DishId = s.To.DishId, Code = s.To.Code, Name = s.To.Name,
                SourceMenuId = r.SourceMenuId, PortionQty = r.PortionQty, StandardCost = s.To.StandardCost, Cat = s.To.Cat,
            };
        }

        /// <summary>Lựa chọn của 1 thực đơn / loại suất / ngày (rỗng khi chưa có thực đơn hoặc không có món). <paramref name="applyChanges"/>: xem <see cref="ForDaysAsync"/>.</summary>
        public static async Task<List<MenuOptionModel>> OptionsAsync(DatabaseContext db, Guid? menuId, string? mealType, DateTime day, bool applyChanges = false)
        {
            if (menuId == null || string.IsNullOrWhiteSpace(mealType))
            {
                return [];
            }
            var all = (await ForDaysAsync(db, [menuId.Value], [day], applyChanges))[day.Date];
            return all.GetValueOrDefault((menuId.Value, mealType.Trim().ToUpperInvariant())) ?? [];
        }

        public static List<MenuOptionModel> Of(Dictionary<(Guid MenuId, string MealType), List<MenuOptionModel>> map, Guid? menuId, string? mealType)
            => menuId == null || string.IsNullOrWhiteSpace(mealType) ? [] : map.GetValueOrDefault((menuId.Value, mealType.Trim().ToUpperInvariant())) ?? [];
    }
}

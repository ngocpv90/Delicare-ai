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
        {
            var ids = menuIds.Distinct().ToList();
            var result = new Dictionary<(Guid, string), List<MenuOptionModel>>();
            if (ids.Count == 0)
            {
                return result;
            }
            int dayOfWeek = MenuService.MenuDayOf(day.Date);
            var rows = await (from l in db.MenuLine.AsNoTracking()
                              join d in db.Dish.AsNoTracking() on l.DishId equals d.Id
                              join c in db.DishCategory.AsNoTracking() on (d.DishCategoryId ?? d.CategoryId) equals (Guid?)c.Id into cj
                              from c in cj.DefaultIfEmpty()
                              where ids.Contains(l.MenuId) && !l.IsDeleted && l.DayOfWeek == dayOfWeek
                              select new { l.MenuId, l.MealType, l.SequenceNo, l.SortOrder, l.DishId, d.Code, d.Name, l.SourceMenuId, l.PortionQty, d.StandardCost, Cat = c == null ? null : c.Name }).ToListAsync();
            // KHT-ALL U19 (D-230 – U17): giá vốn chuẩn đang hiệu lực ĐÚNG ngày ăn (StandardCost có hiệu lực từ / đến; bản cũ hết hạn vẫn dùng cho ngày trước ngày áp dụng bản mới),
            // không có dòng nào phủ ngày đó thì Dish.StandardCost như cũ.
            var dishIds = rows.Select(r => r.DishId).Distinct().ToList();
            DateTime d0 = day.Date;
            var dated = (await db.StandardCost.AsNoTracking().Where(s => !s.IsDeleted && dishIds.Contains(s.DishId) && (s.EffectiveFrom == null || s.EffectiveFrom <= d0) && (s.EffectiveTo == null || s.EffectiveTo >= d0))
                    .Select(s => new { s.DishId, s.EffectiveFrom, s.CreatedDate, s.CostPerServing, s.TotalCost }).ToListAsync())
                .GroupBy(s => s.DishId).ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.EffectiveFrom).ThenByDescending(s => s.CreatedDate).Select(s => s.CostPerServing != 0 ? s.CostPerServing : s.TotalCost ?? 0m).First());
            decimal CostOf(Guid dishId, decimal? standard) => dated.TryGetValue(dishId, out decimal c) ? c : standard ?? 0m;
            // MENU-SET-3/4: lựa chọn lấy từ menu nào (Danh sách menu) – tên / mã để in / đối soát / đăng ký suất hiện tên menu.
            var setIds = rows.Where(r => r.SourceMenuId != null).Select(r => r.SourceMenuId!.Value).Distinct().ToList();
            var sets = setIds.Count == 0 ? [] : await db.Menu.AsNoTracking().Where(m => setIds.Contains(m.Id)).Select(m => new { m.Id, m.Code, m.Name }).ToDictionaryAsync(m => m.Id);
            // NLC-4 (D-229 f, h): tuần nhiều lựa chọn – lựa chọn 1 – 5 là của tuần, hiện / in bằng tên lựa chọn ("Menu phụ 1", "Lựa chọn 3").
            var lcMenus = (await db.Menu.AsNoTracking().Where(m => ids.Contains(m.Id) && m.Note != null).Select(m => new { m.Id, m.Note }).ToListAsync())
                .Where(m => MenuService.IsLcNote(m.Note)).Select(m => m.Id).ToHashSet();
            foreach (var g in rows.Where(r => r.MealType != null).GroupBy(r => (r.MenuId, MealType: r.MealType!.Trim().ToUpperInvariant())))
            {
                result[g.Key] = g.GroupBy(r => OptionOf(r.SequenceNo)).OrderBy(o => o.Key).Select(o =>
                {
                    var dishes = o.OrderBy(r => r.SortOrder).ThenBy(r => r.Name)
                        .Select(r => new MenuOptionDishModel { DishId = r.DishId, DishCode = r.Code, DishName = r.Name, IsMain = IsMainDish(r.Cat) }).ToList();
                    Guid? setId = o.Select(r => r.SourceMenuId).FirstOrDefault(x => x != null);
                    var set = setId is { } sid ? sets.GetValueOrDefault(sid) : null;
                    bool week = lcMenus.Contains(g.Key.MenuId) && o.Key < MenuService.CustomerOptionMin;
                    string? optionName = lcMenus.Contains(g.Key.MenuId) ? MenuService.OptionName(g.Key.MealType, o.Key) : null;
                    return new MenuOptionModel
                    {
                        OptionNo = o.Key, ListDish = dishes, DishText = string.Join(" · ", dishes.Select(d => d.DishName)), IsWeekOption = week, OptionName = optionName,
                        SetId = setId, SetCode = set?.Code, SetName = week ? optionName : set?.Name ?? optionName, Cost = o.Sum(r => CostOf(r.DishId, r.StandardCost) * (r.PortionQty is > 0 ? r.PortionQty.Value : 1m)),
                    };
                }).ToList();
            }
            return result;
        }

        /// <summary>Lựa chọn của 1 thực đơn / loại suất / ngày (rỗng khi chưa có thực đơn hoặc không có món).</summary>
        public static async Task<List<MenuOptionModel>> OptionsAsync(DatabaseContext db, Guid? menuId, string? mealType, DateTime day)
        {
            if (menuId == null || string.IsNullOrWhiteSpace(mealType))
            {
                return [];
            }
            var all = await ForMenusAsync(db, [menuId.Value], day);
            return all.GetValueOrDefault((menuId.Value, mealType.Trim().ToUpperInvariant())) ?? [];
        }

        public static List<MenuOptionModel> Of(Dictionary<(Guid MenuId, string MealType), List<MenuOptionModel>> map, Guid? menuId, string? mealType)
            => menuId == null || string.IsNullOrWhiteSpace(mealType) ? [] : map.GetValueOrDefault((menuId.Value, mealType.Trim().ToUpperInvariant())) ?? [];
    }
}

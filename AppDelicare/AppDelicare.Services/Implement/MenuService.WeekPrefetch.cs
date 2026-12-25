using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// PERF-1 đợt 3: danh sách Thực đơn tuần dựng từng tuần bằng ĐÚNG hàm của chi tiết tuần (<see cref="BuildWeekAsync"/>) – giữ nguyên để số hai màn luôn khớp.
    /// Trước đây mỗi tuần tự đọc ~20 câu SQL (500 tuần ≈ 1 200 câu). Ở đây đọc MỘT lần cho mọi tuần của trang: các câu giữ nguyên điều kiện chữ (trạng thái, loại …)
    /// trong SQL, chỉ phần theo tuần (ngày, MenuId) lọc lại trong bộ nhớ – cùng phép so sánh ngày / Guid như câu gốc. Chỉ bật trong <see cref="WeekItemsAsync"/>;
    /// chi tiết tuần (GetWeek) và mọi lệnh ghi vẫn đọc thẳng DB như cũ.
    /// </summary>
    public partial class MenuService
    {
        private WeekPre? _weekPre;

        private sealed class WeekPre
        {
            public List<(Guid CustomerId, DateTime From, DateTime? To)> Contracts = [];
            public List<Menu> Menus = [];
            public List<(string? MealType, decimal? UnitPrice, DateTime From, DateTime? To)> Prices = [];
            public List<(Guid Id, string? Name)> Categories = [];
            public Dictionary<Guid, List<MenuLine>> Lines = [];
            public Dictionary<Guid, DishInfo> DishInfo = [];
            public Dictionary<Guid, SetDish> SetDishes = [];
            public List<MenuChangeRequest> Changes = [];
            public Dictionary<Guid, string?> DishNames = [];
            public Dictionary<Guid, string> UserNames = [];
            public Dictionary<Guid, (string? Code, string? Name)> Sets = [];
            public List<(Guid MenuId, Guid SetId, DateTime From, int Day)> Recent = [];
            public List<(Guid? MenuId, DateTime MealDate, string? MealType, int Option, string? Customer, string? Location, decimal Quantity)> Extras = [];

            /// <summary>Cùng điều kiện / thứ tự chọn với <see cref="WeekMenuAsync"/> (so chữ không phân biệt hoa thường như SQL).</summary>
            public Menu? WeekMenu(DateTime monday, bool includeExpired)
                => Menus.Where(m => (includeExpired || (m.Status != null && !Is(m.Status, MenuStatus.Expired)))
                        && (m.EffectiveFrom == null || m.EffectiveFrom <= monday.AddDays(6)) && (m.EffectiveTo == null || m.EffectiveTo >= monday))
                    .OrderByDescending(m => m.EffectiveFrom == monday).ThenByDescending(m => m.EffectiveFrom == null || m.EffectiveFrom <= monday)
                    .ThenBy(m => Is(m.Status, MenuStatus.Published) ? 0 : Is(m.Status, MenuStatus.Expired) ? 1 : 2).ThenByDescending(m => m.EffectiveFrom).ThenByDescending(m => m.CreatedDate)
                    .FirstOrDefault();

            public int CustomerCount(DateTime monday)
            {
                DateTime end = monday.AddDays(7);
                return Contracts.Where(c => c.From < end && (c.To == null || c.To >= monday)).Select(c => c.CustomerId).Distinct().Count();
            }

            public Dictionary<string, decimal> MealPrices(DateTime monday)
            {
                DateTime end = monday.AddDays(7);
                return Prices.Where(r => r.From < end && (r.To == null || r.To >= monday))
                    .GroupBy(r => r.MealType!.ToUpperInvariant()).ToDictionary(g => g.Key, g => Math.Round(g.Average(r => r.UnitPrice!.Value), 0));
            }

            public List<MenuLine> LinesOf(Guid menuId, int minDay) => Lines.TryGetValue(menuId, out var l) ? l.Where(x => x.DayOfWeek >= minDay).ToList() : [];

            public List<MenuChangeRequest> ChangesOf(Guid menuId, DateTime monday)
            {
                DateTime end = monday.AddDays(7);
                return Changes.Where(r => r.MenuId == menuId && r.OrderId == null && r.MealDate >= monday && r.MealDate < end).ToList();
            }

            private static bool Is(string? a, string b) => string.Equals(a?.TrimEnd(), b, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Đọc một lần mọi dữ liệu mà <see cref="BuildWeekAsync"/> + <see cref="FillWeekSetsAsync"/> cần cho các tuần <paramref name="mondays"/>.</summary>
        private async Task<WeekPre> PrefetchWeeksAsync(List<DateTime> mondays)
        {
            var db = _unitOfWork.DbContext;
            var pre = new WeekPre();
            DateTime dFrom = mondays.Min().AddDays(-7), dTo = mondays.Max().AddDays(7);

            pre.Contracts = (await db.Contract.AsNoTracking().Where(c => !c.IsDeleted && c.Status == ContractStatus.Active && c.EffectiveFrom < dTo && (c.EffectiveTo == null || c.EffectiveTo >= dFrom))
                .Select(c => new { c.CustomerId, c.EffectiveFrom, c.EffectiveTo }).ToListAsync()).Select(c => (c.CustomerId, c.EffectiveFrom, c.EffectiveTo)).ToList();
            pre.Menus = await db.Menu.AsNoTracking().Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common).ToListAsync();
            pre.Prices = (await (from cm in db.ContractMeal.AsNoTracking()
                                 join c in db.Contract.AsNoTracking() on cm.ContractId equals c.Id
                                 join cu in db.Customer.AsNoTracking() on c.CustomerId equals cu.Id
                                 where !cm.IsDeleted && !c.IsDeleted && !cu.IsDeleted && c.Status == ContractStatus.Active && c.EffectiveFrom < dTo && (c.EffectiveTo == null || c.EffectiveTo >= dFrom)
                                       && cm.MealType != null && cm.UnitPrice != null && cm.UnitPrice > 0
                                 select new { cm.MealType, cm.UnitPrice, c.EffectiveFrom, c.EffectiveTo }).ToListAsync())
                .Select(r => (r.MealType, r.UnitPrice, r.EffectiveFrom, r.EffectiveTo)).ToList();
            pre.Categories = (await db.DishCategory.AsNoTracking().Where(c => !c.IsDeleted).Select(c => new { c.Id, c.Name }).ToListAsync()).Select(c => (c.Id, c.Name)).ToList();

            // Thực đơn của từng tuần + tuần trước (món chính trùng qua cuối tuần) – chọn trong bộ nhớ theo đúng thứ tự của WeekMenuAsync.
            var menuIds = new HashSet<Guid>();
            foreach (var monday in mondays)
            {
                if (pre.WeekMenu(monday, IsPastWeek(monday)) is { } w)
                {
                    menuIds.Add(w.Id);
                }
                if (pre.WeekMenu(monday.AddDays(-7), IsPastWeek(monday.AddDays(-7))) is { } p)
                {
                    menuIds.Add(p.Id);
                }
            }
            var ids = menuIds.ToList();
            var lines = await db.MenuLine.AsNoTracking().Where(l => ids.Contains(l.MenuId) && !l.IsDeleted && l.DayOfWeek >= 1 && l.DayOfWeek <= 7).ToListAsync();
            pre.Lines = lines.GroupBy(l => l.MenuId).ToDictionary(g => g.Key, g => g.ToList());
            var dishIds = lines.Select(l => l.DishId).Distinct().ToList();
            pre.DishInfo = await DishInfoAsync(dishIds);
            pre.SetDishes = await SetDishesAsync(dishIds);
            pre.Changes = await db.MenuChangeRequest.AsNoTracking().Where(r => !r.IsDeleted && r.MenuId != null && ids.Contains(r.MenuId.Value)
                && (r.RequestStatus == MenuChangeStatus.Approved || r.RequestStatus == MenuChangeStatus.Pending)).ToListAsync();
            var newIds = pre.Changes.Where(c => c.RequestedDishId != null).Select(c => c.RequestedDishId!.Value).Distinct().ToList();
            pre.DishNames = await db.Dish.AsNoTracking().Where(d => newIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            pre.UserNames = await CommonAccess.UserNamesAsync(db, pre.Menus.Where(m => menuIds.Contains(m.Id)).Select(m => m.CreatedBy));
            var setIds = lines.Where(l => l.SourceMenuId != null).Select(l => l.SourceMenuId!.Value).Distinct().ToList();
            pre.Sets = (await db.Menu.AsNoTracking().Where(m => setIds.Contains(m.Id)).Select(m => new { m.Id, m.Code, m.Name }).ToListAsync()).ToDictionary(m => m.Id, m => (m.Code, m.Name));

            // RecentSetsAsync: cùng điều kiện chữ trong SQL, khoảng ngày bao mọi tuần (lọc lại theo tuần trong bộ nhớ).
            DateTime since = mondays.Min().AddDays(-7 * Math.Max(0, _rules.Menu.NoRepeatWeeks)).AddDays(-6), until = mondays.Max();
            pre.Recent = (await (from l in db.MenuLine.AsNoTracking()
                                 join m in db.Menu.AsNoTracking() on l.MenuId equals m.Id
                                 where l.SourceMenuId != null && !l.IsDeleted && !m.IsDeleted && m.MenuType == MenuScope.Common
                                       && m.Status != MenuStatus.Expired && m.EffectiveFrom != null && m.EffectiveFrom < until && m.EffectiveFrom >= since
                                 select new { m.Id, Set = l.SourceMenuId!.Value, From = m.EffectiveFrom!.Value, Day = l.DayOfWeek ?? 1 }).ToListAsync())
                .Select(r => (r.Id, r.Set, r.From, r.Day)).ToList();

            // WeekExtrasAsync: dòng đơn LC2.. của các thực đơn trong khoảng các tuần.
            DateTime eFrom = mondays.Min(), eTo = mondays.Max().AddDays(7);
            pre.Extras = (await (from l in db.OrderLine.AsNoTracking()
                                 join o in db.Order.AsNoTracking() on l.OrderId equals o.Id
                                 join c in db.Customer.AsNoTracking() on o.CustomerId equals c.Id
                                 join dl in db.CustomerDeliveryLocation.AsNoTracking() on o.DeliveryLocationId equals dl.Id into dlj
                                 from dl in dlj.DefaultIfEmpty()
                                 where !l.IsDeleted && !o.IsDeleted && l.MenuId != null && ids.Contains(l.MenuId.Value) && l.MenuOptionNo >= 2 && o.Status != OrderStatus.Cancelled
                                       && o.MealDate >= eFrom && o.MealDate < eTo && l.Quantity > 0
                                 select new { l.MenuId, o.MealDate, l.MealType, Option = l.MenuOptionNo!.Value, Customer = c.DisplayName ?? c.Name, Location = dl != null ? dl.Name : null, l.Quantity })
                                .ToListAsync())
                .Select(r => (r.MenuId, r.MealDate, r.MealType, r.Option, r.Customer, r.Location, r.Quantity)).ToList();
            return pre;
        }
    }
}

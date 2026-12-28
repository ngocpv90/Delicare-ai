using AppDelicare.Data.Connection;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// DLM-5 (D-230 k, l, o, r): yêu cầu định lượng riêng <b>đã duyệt</b> của một ngày, ghép vào nhu cầu món theo dòng đơn. Chỉ trả <b>hệ số nguyên liệu</b> và danh sách phần chia riêng;
    /// <see cref="ProductionRules.DishDemand.Quantity"/> (số suất) giữ nguyên ở mọi nơi. Đọc một lần cho cả ngày, không truy vấn theo điểm giao.
    /// Công tắc tắt → <see cref="Empty"/>, mọi số y như trước.
    /// </summary>
    public sealed class SpecialPortions
    {
        /// <summary>Phần suất cùng cỡ của một dòng đơn. <see cref="Quantity"/> = số phần món (như DishDemand); <see cref="Size"/> = định lượng yêu cầu của 1 suất ăn, null = theo chuẩn.</summary>
        public sealed record Part(Guid OrderId, Guid OrderLineId, Guid ShiftId, Guid DishId, string? MealType, decimal Quantity, decimal PerMeal, decimal? Size, decimal? StandardSize, Guid? RequestId,
            Guid CustomerId, Guid? DeliveryLocationId)
        {
            /// <summary>Số suất ăn của phần này.</summary>
            public decimal Meals => PerMeal > 0 ? Quantity / PerMeal : Quantity;
        }

        public static readonly SpecialPortions Empty = new([], new(), [], false);

        private readonly Dictionary<Guid, List<Part>> _byDish;
        private readonly DishPortionRules.Units _units;
        /// <summary>Không có phần nào khác chuẩn → mọi hệ số bằng 1.</summary>
        private bool _plain;

        public IReadOnlyList<Part> Parts { get; }
        /// <summary>Yêu cầu đã duyệt không áp được (món không còn trong bữa của khách) – báo, không tính.</summary>
        public IReadOnlyList<string> Warnings { get; }
        public bool Enabled { get; }
        public DishPortionRules.Units Units => _units;

        private SpecialPortions(List<Part> parts, DishPortionRules.Units units, List<string> warnings, bool enabled)
        {
            Parts = parts;
            _units = units;
            Warnings = warnings;
            Enabled = enabled;
            _byDish = parts.GroupBy(p => p.DishId).ToDictionary(g => g.Key, g => g.ToList());
        }

        /// <param name="demands">Nhu cầu món sau đổi món (mọi đơn của lần tính).</param>
        /// <param name="ownerOf">Đơn (kể cả đơn dựng từ dự báo) → khách, điểm giao.</param>
        /// <param name="allPortionsOnly">true = chỉ yêu cầu áp toàn bộ suất (bổ sung chênh lệch sau chốt – phần một phần đã nằm ở lệnh trước).</param>
        public static async Task<SpecialPortions> LoadAsync(DatabaseContext db, BusinessRulesOptions rules, DateTime date, IReadOnlyCollection<ProductionRules.DishDemand> demands,
            Func<Guid, (Guid CustomerId, Guid? LocationId)?> ownerOf, bool allPortionsOnly = false, bool withUnits = false)
        {
            if (!rules.DishPortion.Enabled || demands.Count == 0)
            {
                return Empty;
            }
            DateTime day = date.Date;
            var requests = await db.MealSpecialRequest.AsNoTracking()
                .Where(r => !r.IsDeleted && r.MealDate == day && r.Status == MealSpecialRequestStatus.Approved && r.RequestType == MealSpecialRequestType.Portion && r.DishId != null && r.RequestedSize > 0)
                .Where(r => !allPortionsOnly || r.Portions == null)
                .ToListAsync();
            // Ngày không có yêu cầu riêng, không món nào ăn hơn 1 phần / suất → mọi hệ số = 1: không đọc đơn vị (AC 9).
            bool plain = requests.Count == 0 && demands.All(d => d.PerMeal <= 1m);
            var units = plain && !withUnits ? new DishPortionRules.Units() : await DishPortionRules.LoadUnitsAsync(db);
            var byKey = requests.GroupBy(r => (r.CustomerId, r.DeliveryLocationId, Meal(r.MealType), r.DishId!.Value))
                .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.DecidedAt).ThenByDescending(r => r.CreatedDate).ToList());
            var left = requests.Where(r => r.Portions != null).ToDictionary(r => r.Id, r => r.Portions!.Value);
            var used = new HashSet<Guid>();
            var parts = new List<Part>(demands.Count);
            foreach (var d in demands)
            {
                var owner = ownerOf(d.OrderId);
                decimal rest = d.Quantity;
                if (owner is { } o && byKey.TryGetValue((o.CustomerId, o.LocationId, Meal(d.MealType), d.DishId), out var mine))
                {
                    foreach (var r in mine)
                    {
                        used.Add(r.Id);
                        decimal per = d.PerMeal > 0 ? d.PerMeal : 1m;
                        decimal take = r.Portions == null ? rest : Math.Min(rest, left[r.Id] * per);
                        if (take <= 0)
                        {
                            continue;
                        }
                        if (r.Portions != null)
                        {
                            left[r.Id] -= take / per;
                        }
                        rest -= take;
                        parts.Add(new Part(d.OrderId, d.OrderLineId, d.ShiftId, d.DishId, d.MealType, take, per, r.RequestedSize, r.StandardSize, r.Id, o.CustomerId, o.LocationId));
                    }
                }
                if (rest > 0)
                {
                    parts.Add(new Part(d.OrderId, d.OrderLineId, d.ShiftId, d.DishId, d.MealType, rest, d.PerMeal > 0 ? d.PerMeal : 1m, null, null, null, owner?.CustomerId ?? Guid.Empty, owner?.LocationId));
                }
            }
            var warnings = new List<string>();
            var unused = requests.Where(r => !used.Contains(r.Id)).ToList();
            if (unused.Count != 0)
            {
                var customerIds = unused.Select(r => r.CustomerId).Distinct().ToList();
                var dishIds = unused.Select(r => r.DishId!.Value).Distinct().ToList();
                var customers = await db.Customer.AsNoTracking().Where(c => customerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name ?? c.Code);
                var dishes = await db.Dish.AsNoTracking().Where(x => dishIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name ?? x.Code);
                warnings.AddRange(unused.Select(r => string.Format(ConstantHelper.Message.SpecialPortionDishGone, customers.GetValueOrDefault(r.CustomerId), dishes.GetValueOrDefault(r.DishId!.Value),
                    MenuService.MealName(r.MealType).ToLowerInvariant(), day.ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture))).Distinct());
            }
            return new SpecialPortions(parts, units, warnings, true) { _plain = plain };
        }

        private static string Meal(string? s) => (s ?? string.Empty).Trim().ToUpperInvariant();

        /// <summary>Các phần của món (lọc theo ca nếu có).</summary>
        public IEnumerable<Part> Of(Guid dishId, Guid? shiftId = null)
            => _byDish.TryGetValue(dishId, out var list) ? shiftId == null ? list : list.Where(p => p.ShiftId == shiftId) : [];

        /// <summary>
        /// Hệ số nhân từng dòng công thức của món cho <paramref name="quantity"/> phần (cả ngày hoặc một ca) = 1 + Σ phần × (hệ số cỡ − 1) ÷ tổng phần. null = không đổi gì (giữ nguyên số cũ, kể cả làm tròn).
        /// </summary>
        public decimal[]? Factors(Guid dishId, Guid? shiftId, decimal quantity, decimal servings, decimal? recipeSize, Guid? dishUnit, IReadOnlyList<DishPortionRules.Line> lines)
        {
            if (!Enabled || _plain || quantity <= 0 || lines.Count == 0)
            {
                return null;
            }
            bool byPiece = _units.IsCount(dishUnit);
            decimal total = 0m;
            decimal[]? add = null;
            foreach (var g in Of(dishId, shiftId).GroupBy(p => (p.PerMeal, p.Size, p.StandardSize)))
            {
                decimal q = g.Sum(p => p.Quantity);
                total += q;
                var f = PartFactors(g.Key.PerMeal, g.Key.Size, g.Key.StandardSize, servings, recipeSize, byPiece, dishUnit, lines);
                if (f == null)
                {
                    continue;
                }
                add ??= new decimal[lines.Count];
                for (int i = 0; i < f.Length; i++)
                {
                    add[i] += q * (f[i] - 1m);
                }
            }
            // Kế hoạch sửa tay lớn hơn đơn: phần tăng giữ nguyên lượng tuyệt đối; nhỏ hơn đơn: chia theo tỷ lệ còn lại.
            return add == null ? null : [.. add.Select(a => 1m + a / Math.Max(total, quantity))];
        }

        /// <summary>Hệ số nhân của một cỡ suất so với công thức chuẩn; null = đúng chuẩn.</summary>
        public decimal[]? PartFactors(decimal perMeal, decimal? size, decimal? standardSize, decimal servings, decimal? recipeSize, bool byPiece, Guid? dishUnit, IReadOnlyList<DishPortionRules.Line> lines)
            => SizeFactors(_units, perMeal, size, standardSize, servings, recipeSize, byPiece, dishUnit, lines);

        /// <summary>Như <see cref="PartFactors"/> khi chưa nạp yêu cầu của ngày (ước chi phí thêm của yêu cầu đang chờ duyệt).</summary>
        public static decimal[]? SizeFactors(DishPortionRules.Units units, decimal perMeal, decimal? size, decimal? standardSize, decimal servings, decimal? recipeSize, bool byPiece, Guid? dishUnit,
            IReadOnlyList<DishPortionRules.Line> lines)
        {
            decimal per = perMeal > 0 ? perMeal : 1m;
            decimal s = recipeSize is > 0 ? recipeSize.Value : byPiece ? 1m : size != null && standardSize is > 0 ? standardSize.Value / per : 0m;
            if (s <= 0)
            {
                return null;
            }
            decimal target = size is > 0 ? size.Value / per : byPiece && per > 1m ? 1m : s;
            return target == s ? null : DishPortionRules.Factors(lines, servings, s, target, dishUnit, units);
        }

        /// <summary>
        /// Ảnh chụp định lượng của lệnh nấu có tính phần định lượng riêng: nhân hệ số vào dòng, giữ số chuẩn ở <c>StandardQuantity</c>. Không có phần riêng → trả đúng chuỗi <paramref name="snapshotJson"/> cũ.
        /// </summary>
        public string Snapshot(Guid dishId, Guid? shiftId, decimal quantity, Recipe recipe, Guid? dishUnit, string snapshotJson, BusinessRulesOptions rules)
        {
            if (!Enabled || _plain)
            {
                return snapshotJson;
            }
            var lines = ProductionRules.ParseSnapshot(snapshotJson);
            decimal servings = recipe.StandardOutputQty is > 0 ? recipe.StandardOutputQty.Value : rules.RecipeStandardServings;
            var f = Factors(dishId, shiftId, quantity, servings, recipe.PortionSize, dishUnit, [.. lines.Select(l => new DishPortionRules.Line(l.Quantity, l.UnitId))]);
            if (f == null)
            {
                return snapshotJson;
            }
            for (int i = 0; i < lines.Count; i++)
            {
                if (f[i] != 1m)
                {
                    lines[i].StandardQuantity = lines[i].Quantity;
                    lines[i].Quantity = Math.Round(lines[i].Quantity * f[i], 8);
                }
            }
            return JsonConvert.SerializeObject(lines);
        }

        /// <summary>Phần định lượng riêng của ngày cho kế hoạch nấu: đơn Đã chốt / Đang sản xuất (cùng tập đơn chia ca). Tắt công tắc → không truy vấn.</summary>
        public static async Task<SpecialPortions> LoadForProductionAsync(DatabaseContext db, BusinessRulesOptions rules, DateTime date)
        {
            if (!rules.DishPortion.Enabled)
            {
                return Empty;
            }
            var (demands, orders, _, _) = await ProductionRules.DishDemandsAsync(db, date, [OrderStatus.Locked, OrderStatus.InProduction], rules);
            return await LoadAsync(db, rules, date, demands, OwnerOf(orders));
        }

        /// <summary>Đơn vị mặc định của món (trống = gam) – chỉ đọc khi công tắc bật.</summary>
        public async Task<Dictionary<Guid, Guid?>> DishUnitsAsync(DatabaseContext db, IReadOnlyCollection<Guid> dishIds)
            => !Enabled || _plain || dishIds.Count == 0 ? [] : await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.DefaultUnitId);

        public static Func<Guid, (Guid CustomerId, Guid? LocationId)?> OwnerOf(IEnumerable<Order> orders)
        {
            var map = orders.GroupBy(o => o.Id).ToDictionary(g => g.Key, g => (g.First().CustomerId, g.First().DeliveryLocationId));
            return id => map.TryGetValue(id, out var x) ? x : null;
        }
    }
}

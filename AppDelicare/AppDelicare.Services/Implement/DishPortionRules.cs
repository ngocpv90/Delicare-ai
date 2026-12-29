using AppDelicare.Data.Connection;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// DLM-2 (D-230 a–e): đổi định lượng thành phẩm 1 suất → hệ số nhân của từng dòng công thức. MỘT chỗ tính dùng chung cho màn công thức, giá thành chuẩn,
    /// nhu cầu mua, lệnh nấu, giá vốn. Chỉ đổi số gam / số cái; <b>không bao giờ</b> đổi số suất (D-230 r).
    /// <list type="bullet">
    /// <item>Món theo gam: mọi nguyên liệu cùng tỷ lệ; nguyên liệu đếm được (quả, cái…) giữ nguyên số. Biết khối lượng mỗi cái → phần tăng dồn vào các nguyên liệu còn lại;
    /// không biết → nhân định lượng mới ÷ định lượng cũ.</item>
    /// <item>Món theo cái (đơn vị mặc định của món là đơn vị đếm): mọi nguyên liệu theo số cái. <c>MenuLine.PortionQty</c> đã đếm số cái / suất → mỗi phần món = 1 cái, không nhân hai lần.</item>
    /// </list>
    /// </summary>
    public static class DishPortionRules
    {
        /// <summary>Đơn vị đếm được và khối lượng (gam) của một đơn vị – kg, g, và đơn vị đếm có khai quy đổi ra gam / kg ở bảng Quy đổi đơn vị.</summary>
        public sealed class Units
        {
            public HashSet<Guid> Count { get; init; } = [];
            public Dictionary<Guid, decimal> Grams { get; init; } = [];
            public bool IsCount(Guid? unit) => unit is { } u && Count.Contains(u);
        }

        /// <summary>Dòng công thức vào hàm tính (định lượng tinh cho số suất chuẩn).</summary>
        public readonly record struct Line(decimal Quantity, Guid UnitId);

        public static async Task<Units> LoadUnitsAsync(DatabaseContext db)
        {
            var units = await db.UnitMeasure.AsNoTracking().Where(u => !u.IsDeleted).Select(u => new { u.Id, u.Code, u.DecimalPrecision }).ToListAsync();
            var grams = new Dictionary<Guid, decimal>();
            foreach (var u in units)
            {
                switch ((u.Code ?? string.Empty).Trim().ToUpperInvariant())
                {
                    case "KG": grams[u.Id] = 1000m; break;
                    case "G" or "GAM" or "GRAM": grams[u.Id] = 1m; break;
                }
            }
            var count = units.Where(u => u.DecimalPrecision == 0).Select(u => u.Id).ToHashSet();
            var weightIds = grams.Keys.ToList();
            var countIds = count.ToList();
            var known = await db.UomConversion.AsNoTracking().Where(c => !c.IsDeleted && c.IsActive && c.ConversionFactor > 0 && countIds.Contains(c.FromUnitId) && weightIds.Contains(c.ToUnitId))
                .Select(c => new { c.FromUnitId, c.ToUnitId, c.ConversionFactor }).ToListAsync();
            foreach (var c in known)
            {
                grams.TryAdd(c.FromUnitId, c.ConversionFactor * grams[c.ToUnitId]);
            }
            return new Units { Count = count, Grams = grams };
        }

        /// <summary>
        /// Hệ số nhân của từng dòng khi 1 suất đổi từ <paramref name="size"/> sang <paramref name="newSize"/> (cùng đơn vị <paramref name="dishUnit"/>; trống = gam).
        /// <paramref name="servings"/> = số suất chuẩn của các dòng.
        /// </summary>
        public static decimal[] Factors(IReadOnlyList<Line> lines, decimal servings, decimal size, decimal newSize, Guid? dishUnit, Units units)
        {
            var result = new decimal[lines.Count];
            Array.Fill(result, 1m);
            if (size <= 0 || newSize <= 0 || size == newSize)
            {
                return result;
            }
            decimal ratio = newSize / size;
            if (units.IsCount(dishUnit))
            {
                Array.Fill(result, ratio);
                return result;
            }
            // Phần khối lượng của nguyên liệu đếm được trong 1 suất – chỉ khi biết khối lượng mỗi cái của MỌI dòng đếm được.
            decimal fixedGrams = 0m;
            bool known = servings > 0;
            foreach (var l in lines.Where(l => l.Quantity > 0 && units.IsCount(l.UnitId)))
            {
                known &= units.Grams.TryGetValue(l.UnitId, out decimal each);
                fixedGrams += known ? l.Quantity / servings * each : 0m;
            }
            decimal unitGrams = dishUnit is { } du && units.Grams.TryGetValue(du, out decimal g) ? g : 1m;
            decimal from = size * unitGrams, to = newSize * unitGrams;
            decimal scale = known && fixedGrams > 0 && from > fixedGrams && to > fixedGrams ? (to - fixedGrams) / (from - fixedGrams) : ratio;
            for (int i = 0; i < lines.Count; i++)
            {
                result[i] = units.IsCount(lines[i].UnitId) ? 1m : scale;
            }
            return result;
        }

        /// <summary>Định lượng chuẩn của <b>1 suất ăn</b> theo thực đơn: món theo cái có <paramref name="perMeal"/> phần / suất → chính số cái đó; món theo gam → định lượng × số phần.</summary>
        public static decimal MealSize(decimal size, bool byPiece, decimal perMeal) => byPiece && perMeal > 1m ? perMeal : size * (perMeal > 0 ? perMeal : 1m);

        /// <summary>Định lượng của bản công thức hiệu lực tại ngày theo món (chỉ món đã khai). Dùng cho cột trọng lượng thành phẩm, phiếu chia suất.</summary>
        public static async Task<Dictionary<Guid, decimal>> SizesAsync(DatabaseContext db, IReadOnlyCollection<Guid> dishIds, DateTime date)
        {
            var ids = dishIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return [];
            }
            DateTime d = date.Date;
            var rows = await db.Recipe.AsNoTracking().Where(r => ids.Contains(r.DishId) && !r.IsDeleted && r.PortionSize != null && r.PortionSize > 0
                    && (r.Status == RecipeStatus.Locked || r.Status == RecipeStatus.Obsolete) && r.LockedAt != null
                    && (r.EffectiveFrom == null || r.EffectiveFrom <= d) && (r.EffectiveTo == null || r.EffectiveTo >= d))
                .Select(r => new { r.DishId, r.PortionSize, r.Status, r.EffectiveFrom, r.VersionNo }).ToListAsync();
            return rows.GroupBy(r => r.DishId).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.Status == RecipeStatus.Locked)
                .ThenByDescending(r => r.EffectiveFrom).ThenByDescending(r => r.VersionNo).First().PortionSize!.Value);
        }

        public const string GapCook = "COOK", GapSwell = "SWELL";

        private static readonly string[] MeatWords = ["thịt", "cá", "tôm", "mực", "gà", "vịt", "bò", "lợn", "heo", "sườn", "nạc", "ba chỉ", "ba rọi"];
        private static readonly string[] DryWords = ["gạo", "miến", "đỗ xanh", "đỗ đen", "đỗ đỏ", "đậu xanh", "đậu đen", "đậu đỏ"];
        private static readonly string[] SpiceWords = ["hành", "tỏi", "ớt", "tiêu", "sả", "gừng", "gia vị"];

        /// <summary>
        /// KHT-FINAL: định lượng luôn là cân <b>chín</b> → thịt / cá chưa khai hao hụt nấu (<see cref="GapCook"/>) hoặc đồ khô chưa khai tỷ lệ nở (<see cref="GapSwell"/>) thì
        /// lượng sống đang tính bằng đúng lượng chín. CHỈ cảnh báo, không chặn, không tự điền số. Nhận theo nhóm nguyên liệu; chưa phân nhóm → theo tên. null = không thiếu.
        /// Đếm theo cái thì bỏ qua (không quy ra gam). Danh sách từ nhận diện: PROPOSED – BA/PO CONFIRM.
        /// </summary>
        public static string? CookGap(string? ingredient, string? category, bool isCount, decimal? cookPct, decimal? yieldPct)
        {
            if (isCount || yieldPct > 100m)
            {
                return null;
            }
            string n = (ingredient ?? string.Empty).Trim().ToLowerInvariant().Normalize(), c = (category ?? string.Empty).Trim().ToLowerInvariant().Normalize();
            bool Starts(string[] words) => words.Any(w => n == w || n.StartsWith(w + " ", StringComparison.Ordinal));
            bool spice = Starts(SpiceWords), fresh = n.Contains("tươi", StringComparison.Ordinal);
            bool dryName = (" " + n + " ").Contains(" khô ", StringComparison.Ordinal) || Starts(DryWords);
            if (!spice && !fresh && (dryName || c == "gạo" || c.StartsWith("bún", StringComparison.Ordinal)))
            {
                return GapSwell;
            }
            bool meat = c.Length > 0 ? c.StartsWith("thịt", StringComparison.Ordinal) || c.StartsWith("thủy", StringComparison.Ordinal) || c.StartsWith("thuỷ", StringComparison.Ordinal) : Starts(MeatWords);
            return meat && cookPct is not > 0m ? GapCook : null;
        }

        /// <summary>Hiện số + đơn vị: "350 g", "3 cái" (món chưa khai đơn vị = gam).</summary>
        public static string Text(decimal size, string? unitName) => ProductionRules.NumVi(size) + " " + (string.IsNullOrWhiteSpace(unitName) ? "g" : unitName.Trim().ToLowerInvariant());
    }
}

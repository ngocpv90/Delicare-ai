using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHO-3.7 (D-186 – anh chốt 11/12/2026 22:41): nhận hàng "theo ngoại lệ" – phương án B.
    /// <list type="bullet">
    /// <item>(a) Dòng nhận chia 2 loại: <b>hàng cân</b> (nguyên liệu Cần sơ chế, đơn vị theo khối lượng <c>Receiving:WeighUnitCodes</c>, hoặc thiếu đơn vị) và <b>hàng đóng gói</b> (còn lại).</item>
    /// <item>(c) Mỗi lần nhận hệ thống chọn ngẫu nhiên <c>Receiving:SpotCheckCount</c> dòng hàng cân "Cân thật" – băm HMAC (khóa bí mật suy từ <c>Jwt:SigningKey</c>) của
    /// NCC + ngày + nguyên liệu + đơn vị + các dòng đơn mua còn mở; mở form và lưu tính lại cùng một kết quả (không lưu bảng / cột). Người nhận không đoán trước được.</item>
    /// <item>(d) Cách nhập từng dòng (Gõ số / Xác nhận theo đặt / Cân thật) ghi vào <c>AuditChange</c> (EntityName GoodsReceiptLine, Action ReceiveEntry) – Tình trạng kho đọc lại.</item>
    /// </list>
    /// </summary>
    public static class ReceivingEntry
    {
        public const string Typed = "TYPED", Confirmed = "CONFIRMED", Spot = "SPOT";
        public const string Entity = "GoodsReceiptLine", Action = "ReceiveEntry";

        /// <summary>Tên tiếng Việt của cách nhập (nhật ký, Tình trạng kho).</summary>
        public static string Name(string method) => method switch { Confirmed => "Xác nhận theo đặt", Spot => "Cân thật", _ => "Gõ số" };

        /// <summary>Cờ gửi lên: chỉ <c>CONFIRMED</c> là xác nhận số điền sẵn; trống / khác = gõ số (bot, API cũ luôn gửi số đã nhập).</summary>
        public static string Normalize(string? method) => string.Equals(method?.Trim(), Confirmed, StringComparison.OrdinalIgnoreCase) ? Confirmed : Typed;

        /// <summary>D-186 a: hàng cân = Cần sơ chế, hoặc đơn vị khối lượng, hoặc không rõ đơn vị (thiếu dữ liệu → coi là hàng cân).</summary>
        public static bool IsWeigh(Ingredient? ing, string? unitCode, ReceivingRulesOptions opt)
        {
            if (ing?.RequiresPrep == true || string.IsNullOrWhiteSpace(unitCode))
            {
                return true;
            }
            string u = Fold(unitCode);
            return opt.WeighUnitCodes.Any(c => Fold(c) == u);
        }

        private static string Fold(string s)
        {
            string d = s.Trim().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (char c in d)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c == 'đ' || c == 'Đ' ? 'd' : char.ToLowerInvariant(c));
                }
            }
            return sb.ToString();
        }

        /// <summary>Khóa băm chọn dòng Cân thật – suy từ <c>Jwt:SigningKey</c> (bí mật ở user-secrets / biến môi trường), không có thì dùng hằng (môi trường thử).</summary>
        public static byte[] Key(IConfiguration? config)
            => SHA256.HashData(Encoding.UTF8.GetBytes("DELICARE-RECEIVING-SPOT|" + (config?["Jwt:SigningKey"] ?? string.Empty)));

        public sealed record Candidate(string Key, Guid IngredientId, Guid UnitId, IReadOnlyCollection<Guid> PurchaseOrderLineIds);

        /// <summary>Khóa dòng nhận gộp (giống <c>ReceivingLineModel.Key</c>).</summary>
        public static string LineKey(Guid ingredientId, Guid unitId) => $"{ingredientId:N}.{unitId:N}";

        /// <summary>
        /// Chọn dòng Cân thật trong các dòng hàng cân: điểm = HMAC(khóa, NCC | ngày | khóa dòng | dòng đơn mua sắp xếp) – lấy <paramref name="count"/> điểm nhỏ nhất.
        /// Ít dòng hơn <paramref name="count"/> → tất cả.
        /// </summary>
        public static HashSet<string> Pick(IEnumerable<Candidate> weighLines, Guid supplierId, DateTime day, byte[] key, int count)
        {
            var list = weighLines.ToList();
            if (count <= 0 || list.Count == 0)
            {
                return [];
            }
            using var h = new HMACSHA256(key);
            return [.. list.Select(c => (c.Key, Score: Convert.ToHexString(h.ComputeHash(Encoding.UTF8.GetBytes(
                    $"{supplierId:N}|{day:yyyyMMdd}|{c.Key}|{string.Join(",", c.PurchaseOrderLineIds.OrderBy(x => x).Select(x => x.ToString("N")))}")))))
                .OrderBy(x => x.Score, StringComparer.Ordinal).Take(count).Select(x => x.Key)];
        }

        /// <summary>
        /// Dòng Cân thật của NCC trong ngày – cùng tập ứng viên ở mở form (<c>GetReceivingBundle</c>) và lúc lưu (<c>CreateMany</c>): mọi dòng đơn mua còn phải nhận
        /// của các đơn mua đang nhận được của NCC, gộp theo nguyên liệu × đơn vị, chỉ hàng cân.
        /// </summary>
        public static async Task<HashSet<string>> SpotKeysAsync(DatabaseContext db, Guid supplierId, DateTime day, ReceivingRulesOptions opt, byte[] key)
        {
            if (opt.SpotCheckCount <= 0)
            {
                return [];
            }
            var receivable = PurchaseOrderStatus.Receivable.ToList();
            var poIds = await db.PurchaseOrder.AsNoTracking().Where(p => !p.IsDeleted && p.SupplierId == supplierId && p.Status != null && receivable.Contains(p.Status))
                .Select(p => p.Id).ToListAsync();
            var open = (await ReceivingService.OpenLinesAsync(db, poIds)).Where(l => l.Remaining > 0).ToList();
            return await PickOpenAsync(db, open, supplierId, day, opt, key);
        }

        public static async Task<HashSet<string>> PickOpenAsync(DatabaseContext db, IReadOnlyCollection<ReceivingService.OpenLine> open, Guid supplierId, DateTime day, ReceivingRulesOptions opt, byte[] key)
        {
            if (opt.SpotCheckCount <= 0 || open.Count == 0)
            {
                return [];
            }
            var weigh = await WeighKeysAsync(db, open.Select(l => (l.IngredientId, l.UnitId)), opt);
            var cands = open.GroupBy(l => (l.IngredientId, l.UnitId)).Where(g => weigh.Contains(LineKey(g.Key.IngredientId, g.Key.UnitId)))
                .Select(g => new Candidate(LineKey(g.Key.IngredientId, g.Key.UnitId), g.Key.IngredientId, g.Key.UnitId, [.. g.Select(l => l.LineId)]));
            return Pick(cands, supplierId, day, key, opt.SpotCheckCount);
        }

        /// <summary>Khóa (nguyên liệu × đơn vị) là hàng cân.</summary>
        public static async Task<HashSet<string>> WeighKeysAsync(DatabaseContext db, IEnumerable<(Guid IngredientId, Guid UnitId)> pairs, ReceivingRulesOptions opt)
        {
            var list = pairs.Distinct().ToList();
            var ingIds = list.Select(p => p.IngredientId).Distinct().ToList();
            var unitIds = list.Select(p => p.UnitId).Distinct().ToList();
            var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Code);
            return [.. list.Where(p => IsWeigh(ings.GetValueOrDefault(p.IngredientId), units.GetValueOrDefault(p.UnitId), opt)).Select(p => LineKey(p.IngredientId, p.UnitId))];
        }

        private static string Num(decimal v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>Ghi cách nhập 1 dòng nhận (gắn dòng phiếu nhập đầu tiên của dòng gộp). Append-only.</summary>
        public static void Log(DatabaseContext db, Guid goodsReceiptLineId, string method, bool weigh, decimal expected, decimal received, Guid? userId, DateTime now)
            => db.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = goodsReceiptLineId, EntityName = Entity, Action = Action, CreatedDate = now, CreatedBy = userId, IsDeleted = false,
                Changes = $"- Cách nhập: {Name(method)}\n- EntryMethod: {method}\n- Weigh: {(weigh ? 1 : 0)}\n- Expected: {Num(expected)}\n- Received: {Num(received)}",
            });

        public sealed record Entry(Guid LineId, Guid? UserId, string Method, bool Weigh, decimal Expected, decimal Received);

        /// <summary>Đọc lại nhật ký cách nhập (Tình trạng kho).</summary>
        public static Entry? Parse(Guid lineId, Guid? userId, string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }
            string? Tag(string k) => text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("- " + k + ":", StringComparison.Ordinal))?[(k.Length + 3)..].Trim();
            decimal D(string k) => decimal.TryParse(Tag(k), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : 0m;
            string? m = Tag("EntryMethod");
            return m == null ? null : new Entry(lineId, userId, m, Tag("Weigh") == "1", D("Expected"), D("Received"));
        }
    }
}

#nullable enable
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XNK-1.5 (làn C – D-218 b): hai loại hàng khi nhận + phát hiện hàng tươi khai sai danh mục sơ chế.
    /// <list type="bullet">
    /// <item><b>Cần sơ chế</b> (<see cref="Prep"/>): mã thô đánh dấu Cần sơ chế <b>và</b> có mã đã sơ chế – nhận → sơ chế → cân lại → kho bấm Nhập kho mới vào tồn.</item>
    /// <item><b>Không cần sơ chế</b> (<see cref="Dry"/>): lưu phiếu nhận là vào tồn.</item>
    /// <item><b>Khai sai</b> (mặc định coi là Cần sơ chế – không lặng lẽ vào kho): (1) đánh dấu Cần sơ chế mà chưa có mã đã sơ chế; (2) đã có mã đã sơ chế mà chưa đánh dấu;
    /// (3) nhóm nguyên liệu là nhóm hàng sơ chế (≥ nửa số mã thô của nhóm đánh dấu Cần sơ chế) mà mặt hàng chưa đánh dấu. Không dùng kiểu bảo quản (mát / đông) vì có
    /// nhiều hàng ăn sẵn để mát (bún tươi, bánh, sữa…) không cần sơ chế. PROPOSED – BA/PO CONFIRM (quy tắc nhóm).</item>
    /// </list>
    /// </summary>
    public static class ReceivingCatalogRules
    {
        public const string Prep = "PREP", Dry = "DRY";
        public const string MissingFlag = "MISSING_FLAG", MissingPrepped = "MISSING_PREPPED";
        /// <summary>Thẻ trong ghi chú lô bị giữ chờ khai lại danh mục (lô OnHold – chặn xuất; gỡ bằng GoodsReceipt/ReleaseCatalogHold).</summary>
        public const string HoldTag = "[CHO_DANH_MUC]";
        /// <summary>Khóa nguồn việc (WorkTask) giao người quản danh mục – một việc mỗi mặt hàng, tự đóng khi danh mục khai đúng.</summary>
        public const string TaskKeyPrefix = "CATALOG:PREP:";
        public const string IngredientScreen = "scm-ingredient";
        /// <summary>D-218 l: hạn dùng còn dưới số ngày này → cảnh báo (không chặn). Mặc định – giá trị dùng thật đọc từ <c>BusinessRules:Receiving:NearExpiryWarnDays</c> (XNK-1.8).</summary>
        public const int NearExpiryDays = 30;

        public sealed record Problem(Guid IngredientId, string Code, string Text, string? CategoryName);

        public static string KindName(string kind) => kind == Prep ? ConstantHelper.Message.XnkKindPrep : ConstantHelper.Message.XnkKindDry;

        /// <summary>Mặt hàng (mã thô) khai sai; <paramref name="ingredientIds"/> null = cả danh mục.</summary>
        public static async Task<Dictionary<Guid, Problem>> CheckAsync(DatabaseContext db, IReadOnlyCollection<Guid>? ingredientIds)
        {
            var result = new Dictionary<Guid, Problem>();
            if (ingredientIds is { Count: 0 })
            {
                return result;
            }
            var raw = await db.Ingredient.AsNoTracking().Where(i => !i.IsDeleted && (i.ProcessState == null || i.ProcessState == IngredientService.ProcessStates.Raw))
                .Select(i => new { i.Id, i.RequiresPrep, Cat = i.IngredientCategoryId ?? i.CategoryId }).ToListAsync();
            var prepped = (await db.Ingredient.AsNoTracking().Where(p => !p.IsDeleted && p.ProcessState == IngredientService.ProcessStates.Prepped && p.SourceIngredientId != null)
                .Select(p => p.SourceIngredientId!.Value).Distinct().ToListAsync()).ToHashSet();
            var prepCats = raw.Where(r => r.Cat != null).GroupBy(r => r.Cat!.Value)
                .Where(g => g.Count(x => x.RequiresPrep) > 0 && g.Count(x => x.RequiresPrep) * 2 >= g.Count()).Select(g => g.Key).ToHashSet();
            var filter = ingredientIds?.ToHashSet();
            var hits = new List<(Guid Id, string Code, Guid? Cat, bool ByGroup)>();
            foreach (var r in raw.Where(r => filter == null || filter.Contains(r.Id)))
            {
                bool has = prepped.Contains(r.Id);
                if (r.RequiresPrep && !has)
                {
                    hits.Add((r.Id, MissingPrepped, r.Cat, false));
                }
                else if (!r.RequiresPrep && has)
                {
                    hits.Add((r.Id, MissingFlag, r.Cat, false));
                }
                else if (!r.RequiresPrep && r.Cat is { } c && prepCats.Contains(c))
                {
                    hits.Add((r.Id, MissingFlag, r.Cat, true));
                }
            }
            if (hits.Count == 0)
            {
                return result;
            }
            var catIds = hits.Where(h => h.Cat != null).Select(h => h.Cat!.Value).Distinct().ToList();
            var catNames = await db.IngredientCategory.AsNoTracking().Where(c => catIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
            foreach (var h in hits)
            {
                string? cat = h.Cat is { } c ? catNames.GetValueOrDefault(c) : null;
                string text = h.Code == MissingPrepped ? ConstantHelper.Message.XnkCatalogMissingPrepped
                    : h.ByGroup ? string.Format(ConstantHelper.Message.XnkCatalogMissingFlagGroup, cat)
                    : ConstantHelper.Message.XnkCatalogMissingFlagPrepped;
                result[h.Id] = new Problem(h.Id, h.Code, text, cat);
            }
            return result;
        }

        /// <summary>Loại hàng ghi trên dòng nhận: khai đúng theo cờ + mã đã sơ chế; khai sai → Cần sơ chế (D-218 b: mặc định cho qua sơ chế).</summary>
        public static string KindOf(Ingredient? ing, bool hasPrepped, bool problem)
            => problem || (ing?.RequiresPrep == true && hasPrepped) ? Prep : Dry;

        public static bool IsHeld(MaterialLot lot) => lot.Note != null && lot.Note.Contains(HoldTag, StringComparison.Ordinal);
    }

    /// <summary>
    /// XNK-1.5 (làn C – D-218 l): đơn vị mua khác đơn vị kho. Phiếu nhận giữ <b>đơn vị mua</b> (khớp đơn mua, hóa đơn NCC); sổ kho + lô ghi theo <b>đơn vị kho</b>
    /// (<c>Ingredient.BaseUnitId</c>): có quy đổi (<c>UomConversion</c>) → tự tính; chưa khai quy đổi → form bắt buộc nhập số theo đơn vị kho, máy chủ ghi nhật ký
    /// <c>AuditChange</c> (EntityName GoodsReceiptLine, Action <see cref="LogAction"/>) để lúc nhập kho dùng đúng số đó (không thêm cột – GAP-XNK-C2 PROPOSED).
    /// </summary>
    public static class ReceivingUnits
    {
        public const string LogEntity = "GoodsReceiptLine", LogAction = "ReceiveStockQty";

        public static Guid StockUnitOf(Ingredient? ing, Guid purchaseUnit)
            => ing?.BaseUnitId is { } b && b != Guid.Empty ? b : purchaseUnit;

        /// <summary>1 đơn vị mua = ? đơn vị kho; cùng đơn vị → 1; chưa khai quy đổi → null.</summary>
        public static async Task<decimal?> FactorAsync(IUomConversionService uom, Guid from, Guid to, DateTime on)
            => from == to || from == Guid.Empty || to == Guid.Empty ? 1m : await uom.ConvertAsync(1m, from, to, on);

        private static string Num(decimal v) => v.ToString("0.######", CultureInfo.InvariantCulture);

        /// <summary>Ghi số theo đơn vị kho của một dòng phiếu nhận (append-only).</summary>
        public static void Log(DatabaseContext db, Guid goodsReceiptLineId, decimal stockQuantity, Guid stockUnitId, Guid? userId, DateTime now)
            => db.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = goodsReceiptLineId, EntityName = LogEntity, Action = LogAction, CreatedDate = now, CreatedBy = userId, IsDeleted = false,
                Changes = $"- Số theo đơn vị kho: {Num(stockQuantity)}\n- StockQuantity: {Num(stockQuantity)}\n- StockUnitId: {stockUnitId}",
            });

        /// <summary>Hệ số đơn vị mua → đơn vị kho của từng dòng phiếu nhận + đơn vị kho; dòng không xác định được (khác đơn vị, chưa quy đổi, không có số kho) → hệ số 1 theo đơn vị mua (như cũ).</summary>
        public static async Task<Dictionary<Guid, (decimal Factor, Guid StockUnitId, bool Unresolved)>> LineFactorsAsync(DatabaseContext db, IUomConversionService uom,
            IReadOnlyCollection<GoodsReceiptLine> lines, IReadOnlyDictionary<Guid, Ingredient> ingredients, DateTime on)
        {
            var result = new Dictionary<Guid, (decimal, Guid, bool)>();
            var diff = lines.Where(l => StockUnitOf(ingredients.GetValueOrDefault(l.IngredientId), UnitOf(l)) != UnitOf(l)).ToList();
            var ids = diff.Select(l => l.Id).ToList();
            var logs = ids.Count == 0 ? [] : (await db.AuditChange.AsNoTracking().Where(a => !a.IsDeleted && a.EntityName == LogEntity && a.Action == LogAction && a.IdChange != null && ids.Contains(a.IdChange.Value))
                    .OrderByDescending(a => a.CreatedDate).Select(a => new { Line = a.IdChange!.Value, a.Changes }).ToListAsync())
                .GroupBy(a => a.Line).ToDictionary(g => g.Key, g => g.First().Changes);
            foreach (var l in lines)
            {
                Guid unit = UnitOf(l);
                Guid stock = StockUnitOf(ingredients.GetValueOrDefault(l.IngredientId), unit);
                if (stock == unit)
                {
                    result[l.Id] = (1m, unit, false);
                    continue;
                }
                decimal? f = await FactorAsync(uom, unit, stock, on);
                if (f is not > 0 && logs.TryGetValue(l.Id, out var text) && Parse(text) is { } q && l.ReceivedQuantity > 0)
                {
                    f = q / l.ReceivedQuantity;
                }
                result[l.Id] = f is > 0 ? (f.Value, stock, false) : (1m, unit, true);
            }
            return result;
        }

        public static Guid UnitOf(GoodsReceiptLine l) => l.UnitId != Guid.Empty ? l.UnitId : l.UomId;

        private static decimal? Parse(string? text)
        {
            string? v = text?.Split('\n').Select(s => s.Trim()).FirstOrDefault(s => s.StartsWith("- StockQuantity:", StringComparison.Ordinal))?["- StockQuantity:".Length..].Trim();
            return decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;
        }
    }

    /// <summary>XNK-1.5 (D-218 l): giao thiếu – đóng phần thiếu <b>từng món</b> bằng thẻ trên ghi chú dòng đơn mua (không có cột đóng theo dòng – GAP-XNK-C1 PROPOSED).</summary>
    public static class PurchaseLineShortClose
    {
        private static readonly System.Text.RegularExpressions.Regex Rx = new(@"\[DONG_THIEU:(\d+(?:\.\d+)?)\]", System.Text.RegularExpressions.RegexOptions.Compiled);

        public static string Tag(decimal quantity) => $"[DONG_THIEU:{quantity.ToString("0.######", CultureInfo.InvariantCulture)}]";

        /// <summary>Tổng số đã đóng phần thiếu của dòng đơn mua (không còn chờ NCC giao).</summary>
        public static decimal ClosedQuantity(string? note)
            => note == null ? 0m : Rx.Matches(note).Sum(m => decimal.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));

        public static string Append(string? note, decimal quantity, string text)
            => PurchasingRules.AppendNote(note, Tag(quantity) + " " + text)!;

        /// <summary>Bỏ thẻ máy khi hiển thị / in.</summary>
        public static string? Strip(string? note) => note == null ? null : Rx.Replace(note, string.Empty).Trim() is { Length: > 0 } s ? s : null;
    }

    /// <summary>XNK-1.6 (D-218 m): phiếu nhận đã chuyển chứng từ kế toán (Kế toán › Chứng từ – tải Excel MISA / đánh dấu đã lập) = đối chiếu NCC đã khóa.</summary>
    public static class ReceiptAccountingLock
    {
        /// <summary>Thời điểm chứng từ nhập mua của phiếu đã tải / đã lập ở MISA (null = chưa).</summary>
        public static async Task<DateTime?> LockedAtAsync(DatabaseContext db, Guid goodsReceiptId)
        {
            // Cùng khóa với AccountingVoucherService (VoucherType.Purchase + "|" + Id:N, MD5 → Guid).
            Guid key = new(MD5.HashData(Encoding.UTF8.GetBytes($"PURCHASE|{goodsReceiptId:N}")));
            return await db.AuditChange.AsNoTracking()
                .Where(a => !a.IsDeleted && a.EntityName == AccountingVoucherService.LogEntity && a.IdChange == key
                    && (a.Action == AccountingVoucherService.ActionExported || a.Action == AccountingVoucherService.ActionCreated))
                .OrderBy(a => a.CreatedDate).Select(a => (DateTime?)a.CreatedDate).FirstOrDefaultAsync();
        }
    }
}

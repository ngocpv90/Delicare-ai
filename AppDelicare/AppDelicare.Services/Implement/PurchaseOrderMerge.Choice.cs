using System.Globalization;
using System.Text.RegularExpressions;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// MH-1.5 (D-217 g – thay D-152, D-180 e phần "Đơn bổ sung"): đơn cùng NCC × ngày giao <b>đã gửi NCC</b> (chưa nhận, chưa đóng) → người lập phải chọn từng đơn:
    /// <b>Gộp</b> (giữ một đơn, cộng vào dòng, trạng thái "Cần báo bổ sung", tin / Excel / PDF ghi "thêm x, tổng y") hoặc <b>Tách</b> (đơn mới, giao chuyến khác).
    /// Không thêm cột (luật DB): lựa chọn lưu bằng thẻ trong ghi chú đơn Nháp của phiếu <c>[GOP:&lt;Id đơn đã gửi&gt;]</c> / <c>[TACH:&lt;Id&gt;]</c>;
    /// phần đã cộng chờ báo NCC = thẻ <c>[BAO_THEM:&lt;Id nguyên liệu&gt;:&lt;số&gt;]</c> trên ghi chú đơn đã gửi + cờ có sẵn <c>DecreasePending</c> ("cần báo NCC thay đổi").
    /// </summary>
    public static partial class PurchaseOrderMerge
    {
        public const string MergeChoice = "MERGE";
        public const string SplitChoice = "SPLIT";

        [GeneratedRegex(@"\[(GOP|TACH):([0-9a-fA-F-]{36})\]")]
        private static partial Regex ChoiceRx();

        [GeneratedRegex(@"\[BAO_THEM:([0-9a-fA-F-]{36}):(-?[0-9]+(?:\.[0-9]+)?)\]")]
        private static partial Regex AddedRx();

        public static string ChoiceTag(bool merge, Guid sentId) => $"[{(merge ? "GOP" : "TACH")}:{sentId}]";

        /// <summary>Lựa chọn gộp / tách ghi trên đơn Nháp (null = phiếu lập trước MH-1.5 hoặc không có đơn đã gửi).</summary>
        public static (bool Merge, Guid SentId)? ChoiceOf(string? note)
            => note != null && ChoiceRx().Match(note) is { Success: true } m ? (m.Groups[1].Value == "GOP", Guid.Parse(m.Groups[2].Value)) : null;

        public static string AddedTag(Guid ingredientId, decimal quantity) => $"[BAO_THEM:{ingredientId}:{quantity.ToString("0.####", CultureInfo.InvariantCulture)}]";

        /// <summary>Tổng số đã cộng vào đơn đã gửi, chưa báo NCC, của một nguyên liệu.</summary>
        public static decimal AddedQuantity(string? poNote, Guid ingredientId)
            => poNote == null ? 0m : AddedRx().Matches(poNote).Where(m => Guid.Parse(m.Groups[1].Value) == ingredientId).Sum(m => decimal.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));

        /// <summary>Đơn đã gửi có phần cộng thêm chờ báo NCC ("Cần báo bổ sung").</summary>
        public static bool HasPendingAdd(string? poNote) => poNote != null && AddedRx().IsMatch(poNote);

        /// <summary>"thêm 10 kg, tổng 50 kg" cho dòng có phần cộng chờ báo NCC (null nếu không).</summary>
        public static string? AddedText(string? poNote, Guid ingredientId, decimal total, string? unit)
        {
            decimal q = AddedQuantity(poNote, ingredientId);
            string u = string.IsNullOrEmpty(unit) ? string.Empty : " " + unit;
            return q > 0 ? $"thêm {PurchasingRules.Qty(q)}{u}, tổng {PurchasingRules.Qty(total)}{u}" : null;
        }

        /// <summary>Đã báo NCC: gỡ thẻ chờ báo (giữ phần chữ để tra vết).</summary>
        public static string? ClearAdded(string? poNote) => poNote == null ? null : AddedRx().Replace(poNote, string.Empty);

        /// <summary>Bỏ mọi thẻ máy (gộp / tách / chờ báo) khỏi ghi chú khi hiển thị / in.</summary>
        public static string? StripChoiceTags(string? note)
        {
            if (string.IsNullOrEmpty(note))
            {
                return note;
            }
            string s = AddedRx().Replace(ChoiceRx().Replace(note, string.Empty), string.Empty).Trim();
            return s.Length == 0 ? null : s;
        }

        /// <summary>Đơn đã gửi NCC còn gộp được: Đã gửi, chưa có phiếu nhập (khác Hủy), chưa đóng thiếu – kho chưa nhận.</summary>
        public static async Task<bool> CanMergeIntoAsync(DatabaseContext db, PurchaseOrder po)
            => !po.IsDeleted && po.Status == PurchaseOrderStatus.Sent && !po.ShortClosed
               && !await db.GoodsReceipt.AsNoTracking().AnyAsync(g => g.PurchaseOrderId == po.Id && !g.IsDeleted && g.Status != GoodsReceiptStatus.Cancelled);

        /// <summary>Đơn đã gửi còn gộp được của NCC trong các ngày (để trang Lập phiếu hỏi Gộp / Tách) – đơn thường trước, cũ trước.</summary>
        public static async Task<List<PurchaseOrder>> SentMergeableAsync(DatabaseContext db, IReadOnlyCollection<Guid>? supplierIds, DateTime from, DateTime to)
        {
            var list = await db.PurchaseOrder.AsNoTracking().Where(o => !o.IsDeleted && o.Status == PurchaseOrderStatus.Sent && !o.ShortClosed
                && (supplierIds == null || supplierIds.Contains(o.SupplierId)) && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= from.Date && (o.ExpectedDeliveryDate ?? o.ExpectedDate) < to.Date.AddDays(1)).ToListAsync();
            var ids = list.Select(o => o.Id).ToList();
            var received = (await db.GoodsReceipt.AsNoTracking().Where(g => g.PurchaseOrderId != null && ids.Contains(g.PurchaseOrderId.Value) && !g.IsDeleted && g.Status != GoodsReceiptStatus.Cancelled)
                .Select(g => g.PurchaseOrderId!.Value).Distinct().ToListAsync()).ToHashSet();
            return [.. list.Where(o => !received.Contains(o.Id)).OrderBy(o => o.SupplementOfId == null ? 0 : 1).ThenBy(o => o.CreatedDate)];
        }
    }
}

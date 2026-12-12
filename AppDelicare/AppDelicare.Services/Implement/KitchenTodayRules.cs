using System.Globalization;
using System.Text.Json;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-2.4b (D-162 g) – điểm cân D: bếp cân hàng nhận từ phiếu xuất cho mẻ. GAP-COL-1 (D-182 q – anh duyệt 12/12/2026): cột
    /// <c>MaterialIssueLine.ReceivedQuantity</c> = kg bếp cân, <c>ThawedQuantity</c> = kg sau rã đông (hàng đông lạnh). Thẻ cũ <c>[NHAN:]</c> / <c>[RD:]</c>
    /// đã đổ sang cột bằng migration 20261212_01; ghi lại thì gỡ thẻ cũ khỏi ghi chú.
    /// </summary>
    public static class KitchenReceiveTags
    {
        public const string ReceivedPrefix = "[NHAN:", ThawedPrefix = "[RD:";

        public static decimal? Received(AppDelicare.Model.Entity.MaterialIssueLine l) => l.ReceivedQuantity;

        public static decimal? Thawed(AppDelicare.Model.Entity.MaterialIssueLine l) => l.ThawedQuantity;

        public static void Write(AppDelicare.Model.Entity.MaterialIssueLine l, decimal received, decimal? thawed)
        {
            l.ReceivedQuantity = received;
            l.ThawedQuantity = thawed;
            string rest = Strip(Strip(l.Note, ReceivedPrefix), ThawedPrefix).Trim();
            l.Note = rest.Length == 0 ? null : rest;
        }

        public static bool IsFrozen(string? storageType) => (storageType ?? string.Empty).ToUpperInvariant() is "FROZEN" or "DONG";

        private static string Strip(string? note, string prefix)
        {
            if (string.IsNullOrEmpty(note)) return string.Empty;
            int at = note.IndexOf(prefix, StringComparison.Ordinal);
            if (at < 0) return note;
            int end = note.IndexOf(']', at);
            return end < 0 ? note : note.Remove(at, end - at + 1);
        }
    }

    /// <summary>
    /// SCB-2.3 (D-164 e): bếp khai hàng dư cuối mẻ → việc "Nhận dư" của Nhân viên kho bảo quản điền sẵn số bếp khai; hàng chỉ vào tồn khi kho bảo quản cân và nhận.
    /// PROPOSED – BA/PO CONFIRM (GAP-SCB-11): không có bảng → nhật ký <c>AuditChange</c> (EntityName "ProductionBatche", Action <see cref="ActionDeclared"/>,
    /// Changes = JSON danh sách dòng), cùng cách GAP-SCB-10. Khai lại → bản mới nhất có hiệu lực.
    /// </summary>
    public static class KitchenLeftoverLog
    {
        public const string Entity = "ProductionBatche";
        public const string ActionDeclared = "KitchenLeftoverDeclared";
        public const string ActionNoLeftover = "KitchenNoLeftover";

        private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        public static string Serialize(List<KitchenLeftoverDeclareLine> lines) => JsonSerializer.Serialize(lines, Json);

        /// <summary>Bản khai mới nhất theo mẻ (mẻ chưa khai → không có khóa).</summary>
        public static async Task<Dictionary<Guid, (List<KitchenLeftoverDeclareLine> Lines, DateTime At)>> DeclaredAsync(DatabaseContext db, IReadOnlyCollection<Guid> batchIds)
        {
            if (batchIds.Count == 0) return [];
            var rows = await db.AuditChange.AsNoTracking()
                .Where(a => !a.IsDeleted && a.Action == ActionDeclared && a.IdChange != null && batchIds.Contains(a.IdChange.Value))
                .Select(a => new { Id = a.IdChange!.Value, a.Changes, a.CreatedDate }).ToListAsync();
            var result = new Dictionary<Guid, (List<KitchenLeftoverDeclareLine>, DateTime)>();
            foreach (var r in rows.GroupBy(r => r.Id).Select(g => g.OrderByDescending(x => x.CreatedDate).First()))
            {
                List<KitchenLeftoverDeclareLine> lines;
                try
                {
                    lines = JsonSerializer.Deserialize<List<KitchenLeftoverDeclareLine>>(r.Changes ?? "[]", Json) ?? [];
                }
                catch (JsonException)
                {
                    lines = [];
                }
                result[r.Id] = (lines, r.CreatedDate);
            }
            return result;
        }

        /// <summary>Mẻ đã xong việc Nhận dư: có bút toán KitchenReturn / KitchenLeftover hoặc nhật ký "không có dư".</summary>
        public static async Task<HashSet<Guid>> DoneAsync(DatabaseContext db, IReadOnlyCollection<Guid> batchIds)
        {
            if (batchIds.Count == 0) return [];
            var tx = await db.InventoryTransaction.AsNoTracking()
                .Where(t => !t.IsDeleted && t.ReferenceId != null && batchIds.Contains(t.ReferenceId.Value)
                            && (t.ReferenceType == InventoryReferenceType.KitchenReturn || t.ReferenceType == InventoryReferenceType.KitchenLeftover))
                .Select(t => t.ReferenceId!.Value).Distinct().ToListAsync();
            var none = await db.AuditChange.AsNoTracking().Where(a => !a.IsDeleted && a.Action == ActionNoLeftover && a.IdChange != null && batchIds.Contains(a.IdChange.Value))
                .Select(a => a.IdChange!.Value).Distinct().ToListAsync();
            return [.. tx.Union(none)];
        }
    }
}

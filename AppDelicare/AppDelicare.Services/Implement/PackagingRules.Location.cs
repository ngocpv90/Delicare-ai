using AppDelicare.Data.Interface;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// GV-1.3 (D-213 k): khay tính theo ĐIỂM GIAO – <c>PackagingLedger.DeliveryLocationId</c> (đã có cột, ghi từ GH-2). Dòng cũ trống điểm → suy từ số đơn giao
    /// (<c>ReferenceNo</c> = số đơn giao → điểm giao của đơn giao); không suy được → giữ "chưa rõ điểm giao" (LocationId null), không đoán.
    /// Phí thất thoát vẫn tính theo khách (<see cref="BalanceAsync"/>).
    /// </summary>
    public static partial class PackagingRules
    {
        /// <summary>Một dòng sổ bao bì đã gắn điểm giao (null = chưa rõ điểm giao).</summary>
        public sealed record LocationRow(Guid Id, Guid? CustomerId, Guid? LocationId, string PackagingType, string TransactionType, decimal Quantity,
            DateTime TransactionAt, Guid? DeliveryRouteId, string? ConditionCode, string? ReferenceNo);

        private static readonly string[] CustomerTypes = [PackagingTransactionType.Out, PackagingTransactionType.In, PackagingTransactionType.Loss];

        /// <summary>Dòng OUT / IN / LOSS của các khách (hoặc mọi khách khi <paramref name="customerIds"/> null), gắn điểm giao. Gồm dòng đang thêm (chưa lưu).</summary>
        public static async Task<List<LocationRow>> LocationRowsAsync(DatabaseContext db, IReadOnlyCollection<Guid>? customerIds, DateTime? before = null, bool includePending = true)
        {
            var q = db.PackagingLedger.AsNoTracking().Where(l => !l.IsDeleted && l.CustomerId != null && CustomerTypes.Contains(l.TransactionType!));
            if (customerIds != null)
            {
                q = q.Where(l => customerIds.Contains(l.CustomerId!.Value));
            }
            if (before is { } b)
            {
                q = q.Where(l => l.TransactionAt < b);
            }
            var rows = await q.Select(l => new LocationRow(l.Id, l.CustomerId, l.DeliveryLocationId, l.PackagingType ?? string.Empty, l.TransactionType!, l.Quantity,
                l.TransactionAt, l.DeliveryRouteId, l.ConditionCode, l.ReferenceNo)).ToListAsync();
            if (includePending)
            {
                var ids = rows.Select(r => r.Id).ToHashSet();
                rows.AddRange(db.ChangeTracker.Entries<PackagingLedger>().Where(e => e.State == EntityState.Added).Select(e => e.Entity)
                    .Where(l => !ids.Contains(l.Id) && l.CustomerId != null && CustomerTypes.Contains(l.TransactionType) && (customerIds == null || customerIds.Contains(l.CustomerId.Value))
                        && (before == null || l.TransactionAt < before))
                    .Select(l => new LocationRow(l.Id, l.CustomerId, l.DeliveryLocationId, l.PackagingType ?? string.Empty, l.TransactionType!, l.Quantity,
                        l.TransactionAt, l.DeliveryRouteId, l.ConditionCode, l.ReferenceNo)));
            }
            var refs = rows.Where(r => r.LocationId == null && r.ReferenceNo != null).Select(r => r.ReferenceNo!).Distinct().ToList();
            if (refs.Count != 0)
            {
                var map = (await db.DeliveryOrder.AsNoTracking().Where(d => refs.Contains(d.DeliveryNumber!) || refs.Contains(d.DeliveryNo!))
                    .Select(d => new { d.DeliveryNumber, d.DeliveryNo, Location = d.CustomerDeliveryLocationId ?? d.DeliveryLocationId }).ToListAsync())
                .SelectMany(d => new[] { (Key: d.DeliveryNumber, d.Location), (Key: d.DeliveryNo, d.Location) })
                .Where(x => x.Key != null && x.Location != null).GroupBy(x => x.Key!).ToDictionary(g => g.Key, g => g.First().Location);
                rows = [.. rows.Select(r => r.LocationId == null && r.ReferenceNo != null && map.TryGetValue(r.ReferenceNo, out var loc) ? r with { LocationId = loc } : r)];
            }
            // Khách chỉ có MỘT điểm giao → dòng cũ chưa rõ điểm chắc chắn thuộc điểm đó (không phải đoán).
            var unknown = rows.Where(r => r.LocationId == null && r.CustomerId != null).Select(r => r.CustomerId!.Value).Distinct().ToList();
            if (unknown.Count != 0)
            {
                var single = await SingleLocationsAsync(db, unknown);
                rows = [.. rows.Select(r => r.LocationId == null && r.CustomerId is { } cu && single.TryGetValue(cu, out var only) ? r with { LocationId = only } : r)];
            }
            return rows;
        }

        /// <summary>Khách → điểm giao duy nhất (chỉ khách có đúng một điểm giao còn dùng).</summary>
        public static async Task<Dictionary<Guid, Guid>> SingleLocationsAsync(DatabaseContext db, IReadOnlyCollection<Guid> customerIds)
            => (await db.CustomerDeliveryLocation.AsNoTracking().Where(l => !l.IsDeleted && customerIds.Contains(l.CustomerId)).Select(l => new { l.CustomerId, l.Id }).ToListAsync())
                .GroupBy(l => l.CustomerId).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First().Id);

        /// <summary>Khay còn ở MỘT điểm giao theo loại (OUT − IN − LOSS, dòng đang thêm tính luôn). Không âm.</summary>
        public static async Task<Dictionary<string, decimal>> AtLocationAsync(DatabaseContext db, Guid customerId, Guid? locationId, DateTime? before = null)
        {
            var rows = (await LocationRowsAsync(db, [customerId], before)).Where(r => r.LocationId == locationId);
            return rows.GroupBy(r => r.PackagingType, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => Math.Max(0m, g.Sum(r => Sign(r.TransactionType) * r.Quantity)), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Khay đã thu (IN, số ròng – gồm bút toán đảo) tại một điểm giao bởi một chuyến, theo loại.</summary>
        public static async Task<Dictionary<string, decimal>> CollectedAsync(DatabaseContext db, Guid customerId, Guid? locationId, Guid routeId)
            => (await LocationRowsAsync(db, [customerId])).Where(r => r.LocationId == locationId && r.DeliveryRouteId == routeId && r.TransactionType == PackagingTransactionType.In)
                .GroupBy(r => r.PackagingType, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Sum(r => r.Quantity), StringComparer.OrdinalIgnoreCase);
    }
}

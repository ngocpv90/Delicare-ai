using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement.CustomerChannel
{
    /// <summary>
    /// KD-1.0 / KD-1.2 (D-165 g, ③): bot khách nhắn đổi / xác nhận số suất sau giờ chốt → bot trả lời "Đã quá thời gian thay đổi" và ghi một dòng
    /// <c>IntegrationLog</c> (sổ ghi thêm sẵn có – không thêm bảng): OperationCode = <see cref="Operation"/>, IdempotencyKey = <c>BOT_REFUSED:{orderId:N}:{giờ}</c>.
    /// Nguồn việc (thẻ "Bot đã từ chối" của KD phụ trách) và cột Cần chú ý đọc lại bằng <see cref="OrdersAsync"/>.
    /// </summary>
    public static class BotRefusalLog
    {
        public const string Operation = "BOT_REFUSED_AFTER_CUTOFF";
        private const string Prefix = "BOT_REFUSED:";

        public static void Record(DatabaseContext db, Guid orderId, DateTime now, string? message)
            => db.IntegrationLog.Add(new IntegrationLog
            {
                Id = Guid.NewGuid(), DirectionCode = "IN", OperationCode = Operation, RequestAt = now, ResponseAt = now, LogStatus = "REFUSED",
                IdempotencyKey = $"{Prefix}{orderId:N}:{now:yyyyMMddHHmmss}", ErrorMessage = message,
            });

        /// <summary>Đơn (trong danh sách) có lần bot từ chối từ <paramref name="since"/>.</summary>
        public static async Task<HashSet<Guid>> OrdersAsync(DatabaseContext db, IReadOnlyCollection<Guid> orderIds, DateTime since)
        {
            if (orderIds.Count == 0)
            {
                return [];
            }
            var keys = await db.IntegrationLog.AsNoTracking().Where(l => l.OperationCode == Operation && l.RequestAt >= since && l.IdempotencyKey != null)
                .Select(l => l.IdempotencyKey!).ToListAsync();
            var set = new HashSet<Guid>();
            foreach (string k in keys)
            {
                if (k.Length >= Prefix.Length + 32 && Guid.TryParseExact(k.Substring(Prefix.Length, 32), "N", out Guid id) && orderIds.Contains(id))
                {
                    set.Add(id);
                }
            }
            return set;
        }
    }
}

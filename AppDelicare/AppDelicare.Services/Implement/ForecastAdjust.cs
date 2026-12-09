using System.Globalization;
using AppDelicare.Data.Connection;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-3.3b (D-162 i): điều chỉnh % dự kiến theo khách × tuần (± %, lý do bắt buộc) – áp lên số <b>dự báo</b> (điểm chưa có đơn / đăng ký) trước khi tính nhu cầu mua.
    /// PROPOSED – BA/PO CONFIRM (GAP-SCB-10): không có bảng / cột → lưu nhật ký <c>AuditChange</c> (EntityName <see cref="LogEntity"/>, Action "ADJ yyyy-MM-dd" Thứ 2,
    /// IdChange = khách; bản ghi sau cùng của (tuần, khách) có hiệu lực, 0 % = bỏ điều chỉnh) – vừa là cấu hình vừa là lịch sử.
    /// </summary>
    public static class ForecastAdjust
    {
        public const string LogEntity = "ForecastAdjust";
        public const decimal MaxPct = 100m;

        public sealed class Entry
        {
            public Guid CustomerId { get; set; }
            public decimal Pct { get; set; }
            public string? Reason { get; set; }
            public Guid? By { get; set; }
            public DateTime At { get; set; }
        }

        public static string Action(DateTime monday) => "ADJ " + MenuWeekLock.MondayOf(monday).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>Điều chỉnh đang hiệu lực của tuần theo khách (bỏ 0 %).</summary>
        public static async Task<Dictionary<Guid, Entry>> LoadAsync(DatabaseContext db, DateTime monday)
        {
            string action = Action(monday);
            var rows = await db.AuditChange.AsNoTracking().Where(a => a.EntityName == LogEntity && a.Action == action && !a.IsDeleted)
                .Select(a => new { a.IdChange, a.CreatedDate, a.Changes }).ToListAsync();
            var result = new Dictionary<Guid, Entry>();
            foreach (var g in rows.Where(r => r.IdChange != null).GroupBy(r => r.IdChange!.Value))
            {
                var last = g.OrderByDescending(r => r.CreatedDate).First();
                Entry? e = null;
                try
                {
                    e = string.IsNullOrEmpty(last.Changes) ? null : JsonConvert.DeserializeObject<Entry>(last.Changes);
                }
                catch (JsonException)
                {
                    e = null;
                }
                if (e != null && e.Pct != 0)
                {
                    e.CustomerId = g.Key;
                    result[g.Key] = e;
                }
            }
            return result;
        }

        public static decimal Apply(decimal quantity, decimal pct) => Math.Max(0m, Math.Round(quantity * (1m + pct / 100m), 0, MidpointRounding.AwayFromZero));

        public static string Text(decimal pct) => (pct > 0 ? "+" : "−") + Math.Abs(pct).ToString("0.#", CultureInfo.GetCultureInfo("vi-VN")) + " %";
    }
}

using System.Globalization;
using AppDelicare.Data.Connection;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-3.3 (D-161 g): kỳ báo giá tháng trên Bảng giá NCC – không thêm bảng: giá theo tháng = dòng giá có ngày hiệu lực (sẵn có), chốt / mở chốt kỳ ghi
    /// nhật ký <c>AuditChange</c> (EntityName <see cref="LogEntity"/>, Action "LOCK yyyy-MM" / "UNLOCK yyyy-MM"; lần ghi sau cùng quyết định).
    /// Tháng đã chốt: không thêm / đổi dòng giá có hiệu lực chạm tháng đó (đơn mua tuần dùng đúng giá đã chốt) – muốn đổi phải mở chốt (lý do bắt buộc).
    /// PROPOSED – BA/PO CONFIRM (GAP-SCB-10): lưu chốt tháng ở AuditChange thay vì bảng riêng.
    /// </summary>
    public static class SupplierPriceMonth
    {
        public const string LogEntity = "SupplierPriceMonth";
        public const string Lock = "LOCK", Unlock = "UNLOCK";

        public static DateTime MonthOf(DateTime d) => new(d.Year, d.Month, 1);

        public static string Key(DateTime month) => MonthOf(month).ToString("yyyy-MM", CultureInfo.InvariantCulture);

        public static string Label(DateTime month) => "tháng " + MonthOf(month).ToString("MM/yyyy", CultureInfo.InvariantCulture);

        /// <summary>Trạng thái chốt của các tháng (theo bản ghi sau cùng mỗi tháng).</summary>
        public static async Task<Dictionary<string, (bool Locked, DateTime At, Guid? By, string? Note)>> StatesAsync(DatabaseContext db, DateTime fromMonth, DateTime toMonth)
        {
            var keys = new List<string>();
            for (DateTime m = MonthOf(fromMonth); m <= MonthOf(toMonth); m = m.AddMonths(1))
            {
                keys.Add(Lock + " " + Key(m));
                keys.Add(Unlock + " " + Key(m));
            }
            var rows = await db.AuditChange.AsNoTracking().Where(a => a.EntityName == LogEntity && !a.IsDeleted && a.Action != null && keys.Contains(a.Action))
                .Select(a => new { a.Action, a.CreatedDate, a.CreatedBy, a.Changes }).ToListAsync();
            return rows.GroupBy(r => r.Action![(r.Action!.IndexOf(' ') + 1)..])
                .ToDictionary(g => g.Key, g =>
                {
                    var last = g.OrderByDescending(r => r.CreatedDate).First();
                    return (last.Action!.StartsWith(Lock + " ", StringComparison.Ordinal), last.CreatedDate, last.CreatedBy, last.Changes);
                });
        }

        public static async Task<bool> IsLockedAsync(DatabaseContext db, DateTime month)
            => (await StatesAsync(db, month, month)).TryGetValue(Key(month), out var s) && s.Locked;

        /// <summary>Tháng đã chốt đầu tiên mà khoảng hiệu lực [from, to] chạm vào (null = không chạm tháng chốt nào) – dùng chặn lưu giá.</summary>
        public static async Task<DateTime?> LockedInRangeAsync(DatabaseContext db, DateTime from, DateTime? to)
        {
            DateTime first = MonthOf(from);
            // Giá không hạn: xét tới 24 tháng sau (đủ cho kỳ chốt thực tế).
            DateTime last = MonthOf(to ?? from.AddMonths(24));
            var states = await StatesAsync(db, first, last);
            for (DateTime m = first; m <= last; m = m.AddMonths(1))
            {
                if (states.TryGetValue(Key(m), out var s) && s.Locked)
                {
                    return m;
                }
            }
            return null;
        }
    }
}

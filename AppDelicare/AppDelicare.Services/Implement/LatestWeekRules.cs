using AppDelicare.Data.Connection;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NLC-5 (D-229 k, l, m) – MỘT quy tắc chung cho số gợi ý ban đêm (<see cref="ForecastService"/>) và nút "Chép số tuần gần nhất" (<see cref="OrderService.CopyPreviousWeek"/>):
    /// <list type="bullet">
    /// <item>Theo từng (khách, điểm giao, bữa, thứ): lấy số của <b>tuần gần nhất có số</b> trước tuần đích – tuần điểm giao đó không có suất nào của bữa (bếp / khách nghỉ cả tuần)
    ///   không tính, lùi tiếp <b>không giới hạn số tuần</b> (đọc theo lô <see cref="BatchWeeks"/> tuần, không truy vấn từng tuần từng điểm).</item>
    /// <item>Ngày bếp nghỉ (cả công ty không có suất nào ngày đó) không tính cho thứ đó – lùi tiếp.</item>
    /// <item>(m) Thứ đó trống ở cả <b>2 tuần gần nhất có số</b> (khách vẫn ăn các ngày khác) → coi là khách không ăn thứ đó, để trống.</item>
    /// <item>(l) Tổng mọi lựa chọn / menu của bữa (một số) – nơi gọi ghi vào menu chính. Không lấy đơn đã hủy, đơn phát sinh.</item>
    /// </list>
    /// Áp cả khi tắt công tắc Kế hoạch tuần (D-229 o).
    /// </summary>
    public static class LatestWeekRules
    {
        public const int BatchWeeks = 8;

        /// <summary>Chặn an toàn: tối đa 50 lô (≈ 400 tuần CÓ đơn – lô rỗng được nhảy qua), bỏ ngày ăn trước năm 2000 (dữ liệu lỗi).</summary>
        private const int MaxBatches = 50;

        private static readonly DateTime MinDate = new(2000, 1, 1);

        public sealed record Key(Guid CustomerId, Guid? LocationId, string MealType, int Weekday);

        /// <summary>Số lấy được: tổng bữa, theo ca (khóa <see cref="Guid.Empty"/> = dòng không có ca), ngày nguồn.</summary>
        public sealed record Pick(decimal Total, IReadOnlyDictionary<Guid, decimal> ByShift, DateTime SourceDate);

        private sealed record Row(Guid CustomerId, Guid? LocationId, DateTime Date, string Meal, Guid Shift, decimal Qty);

        private static string Meal(string? s) => (s ?? string.Empty).Trim().ToUpperInvariant();

        private static DateTime MondayOf(DateTime d) => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7));

        /// <summary>Thứ trong tuần 0 = thứ Hai … 6 = Chủ nhật.</summary>
        public static int WeekdayOf(DateTime d) => ((int)d.DayOfWeek + 6) % 7;

        /// <summary>
        /// Số tuần gần nhất cho mọi (khách, điểm giao, bữa, thứ) có lịch sử trước tuần <paramref name="targetMonday"/>.
        /// <paramref name="locationIds"/> null = mọi điểm giao của các khách.
        /// </summary>
        public static async Task<Dictionary<Key, Pick>> LatestAsync(DatabaseContext db, DateTime targetMonday, IReadOnlyCollection<Guid> customerIds, IReadOnlyCollection<Guid>? locationIds = null)
        {
            var result = new Dictionary<Key, Pick>();
            if (customerIds.Count == 0)
            {
                return result;
            }
            DateTime target = MondayOf(targetMonday);
            var baseQuery = db.Order.AsNoTracking().Where(o => !o.IsDeleted && o.Status != null && o.Status != OrderStatus.Cancelled && o.ExtraReasonCode == null && customerIds.Contains(o.CustomerId));
            if (locationIds is { Count: > 0 })
            {
                baseQuery = baseQuery.Where(o => o.DeliveryLocationId != null && locationIds.Contains(o.DeliveryLocationId.Value));
            }
            // Nhảy thẳng tới tuần gần nhất CÓ đơn (khoảng trống dài – bếp nghỉ nhiều tuần, dữ liệu cũ – không tốn vòng lặp).
            DateTime? latestDate = await baseQuery.Where(o => o.MealDate < target).MaxAsync(o => (DateTime?)o.MealDate);
            if (latestDate == null)
            {
                return result;
            }
            // Theo (khách, điểm, bữa): các tuần có số đã đọc (mới → cũ) + số từng ngày.
            var weeks = new Dictionary<(Guid, Guid?, string), SortedDictionary<DateTime, List<Row>>>();
            var kitchenOff = new HashSet<DateTime>();
            DateTime to = MondayOf(latestDate.Value).AddDays(7);
            for (int batch = 0; batch < MaxBatches; batch++)
            {
                DateTime start = to.AddDays(-7 * BatchWeeks);
                var rows = await (from o in baseQuery
                                  join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                                  where o.MealDate >= start && o.MealDate < to && !l.IsDeleted && l.Quantity > 0 && l.MealType != null
                                  select new { o.CustomerId, o.DeliveryLocationId, o.MealDate, l.MealType, l.ShiftId, l.Quantity }).ToListAsync();
                // Bếp nghỉ: cả công ty không có suất nào ngày đó (mọi khách, không lấy đơn hủy / phát sinh).
                var busy = (await (from o in db.Order.AsNoTracking()
                                   join l in db.OrderLine.AsNoTracking() on o.Id equals l.OrderId
                                   where !o.IsDeleted && !l.IsDeleted && o.Status != OrderStatus.Cancelled && o.ExtraReasonCode == null && l.Quantity > 0 && o.MealDate >= start && o.MealDate < to
                                   select o.MealDate).Distinct().ToListAsync()).Select(d => d.Date).ToHashSet();
                for (DateTime d = start; d < to; d = d.AddDays(1))
                {
                    if (!busy.Contains(d))
                    {
                        kitchenOff.Add(d);
                    }
                }
                foreach (var r in rows)
                {
                    var k = (r.CustomerId, r.DeliveryLocationId, Meal(r.MealType));
                    if (!weeks.TryGetValue(k, out var byWeek))
                    {
                        weeks[k] = byWeek = new SortedDictionary<DateTime, List<Row>>(Comparer<DateTime>.Create((a, b) => b.CompareTo(a)));
                    }
                    DateTime mon = MondayOf(r.MealDate);
                    if (!byWeek.TryGetValue(mon, out var list))
                    {
                        byWeek[mon] = list = [];
                    }
                    list.Add(new Row(r.CustomerId, r.DeliveryLocationId, r.MealDate.Date, k.Item3, r.ShiftId ?? Guid.Empty, r.Quantity));
                }
                DateTime? older = await baseQuery.Where(o => o.MealDate < start).MaxAsync(o => (DateTime?)o.MealDate);
                if (older == null || older.Value < MinDate)
                {
                    break;
                }
                to = MondayOf(older.Value).AddDays(7);
                // Đủ khi mọi (khách, điểm, bữa) đã có ≥ 2 tuần có số tính được cho mọi thứ (hoặc thứ đó đã có số ở tuần đầu).
                if (weeks.Count > 0 && weeks.All(kv => Enumerable.Range(0, 7).All(wd => Resolve(kv.Value, wd, kitchenOff, out _, out bool done) || done)))
                {
                    break;
                }
            }
            foreach (var (k, byWeek) in weeks)
            {
                for (int wd = 0; wd < 7; wd++)
                {
                    if (Resolve(byWeek, wd, kitchenOff, out var pick, out _) && pick != null)
                    {
                        result[new Key(k.Item1, k.Item2, k.Item3, wd)] = pick;
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// Quyết định một thứ: duyệt tuần có số mới → cũ, bỏ tuần có ngày đó bếp nghỉ; tuần đầu có số ngày đó → lấy; trống ở cả 2 tuần tính được → để trống (done, không lấy).
        /// Trả true khi đã có số; <paramref name="done"/> = đã đủ dữ liệu để quyết định (có số hoặc 2 tuần trống).
        /// </summary>
        private static bool Resolve(SortedDictionary<DateTime, List<Row>> byWeek, int wd, HashSet<DateTime> kitchenOff, out Pick? pick, out bool done)
        {
            pick = null;
            done = false;
            int counted = 0;
            foreach (var (mon, rows) in byWeek)
            {
                DateTime day = mon.AddDays(wd);
                var own = rows.Where(r => r.Date == day).ToList();
                if (own.Count == 0 && kitchenOff.Contains(day))
                {
                    continue; // bếp nghỉ ngày đó – không tính tuần này cho thứ này
                }
                if (own.Count > 0)
                {
                    pick = new Pick(own.Sum(r => r.Qty), own.GroupBy(r => r.Shift).ToDictionary(g => g.Key, g => g.Sum(r => r.Qty)), day);
                    done = true;
                    return true;
                }
                if (++counted >= 2)
                {
                    done = true; // (m) trống 2 tuần gần nhất có số → khách không ăn thứ này
                    return false;
                }
            }
            return false;
        }
    }
}

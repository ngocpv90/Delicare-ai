using System.Globalization;
using System.Text.RegularExpressions;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Approval;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

namespace AppDelicare.Services.Implement.PurchasePlan
{
    /// <summary>
    /// SCB-3.2 (D-161 f, GAP-SCB-06): quy ước đơn mua tuần – không thêm bảng / cột ngoài PurchaseOrder.WeeklyOrderNo / OrderKind.
    /// <list type="bullet">
    /// <item>Chốt đơn tuần (job giờ <c>Purchase:WeeklyCutoff</c> – mặc định 17:00 Thứ 7, hoặc nút "Chốt đơn tuần"): đề nghị mua của kế hoạch mua cho các ngày của tuần giao
    ///   mang thẻ <c>[ĐƠN TUẦN DT-…]</c> trong ghi chú → PO lập ra (mới hoặc gộp) nhận OrderKind = WEEKLY + WeeklyOrderNo.</item>
    /// <item>Tuần đã chốt: PO mới lập cho ngày của tuần đó (job 14:00 / 19:30 / 20:15, đề nghị tay) = <b>đơn phát sinh</b> (ADHOC) cùng số tuần, ghi lý do
    ///   (khách / suất tăng giảm so với lúc chốt – ảnh chụp suất theo khách lưu ở AuditChange <c>PurchaseWeeklyOrder</c>).</item>
    /// <item>Công tắc <c>Purchase:WeeklyOrder</c> tắt → không gắn gì (DAILY – cuốn chiếu như D-137).</item>
    /// <item>PROPOSED – BA/PO CONFIRM (GAP-SCB-10, SCB-3-Q1): bản ghi chốt tuần ở AuditChange; một số DT cho cả tuần mọi NCC; giảm suất đi bằng Báo NCC giảm.</item>
    /// </list>
    /// </summary>
    public static partial class WeeklyPurchaseRules
    {
        /// <summary>AuditChange.EntityName của bản ghi chốt tuần (Action = "LOCK yyyy-MM-dd" Thứ 2 tuần giao; Changes = số tuần + suất theo khách lúc chốt).</summary>
        public const string LogEntity = "PurchaseWeeklyOrder";

        public static string Tag(string weeklyNo) => $"[ĐƠN TUẦN {weeklyNo}]";

        public static string? NoOf(string? note)
        {
            var m = TagRx().Match(note ?? string.Empty);
            return m.Success ? m.Groups[1].Value : null;
        }

        [GeneratedRegex(@"\[ĐƠN TUẦN (DT-[0-9]{6}-[0-9]+)\]")]
        private static partial Regex TagRx();

        public static DateTime MondayOf(DateTime d) => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7));

        public static string LockAction(DateTime monday) => "LOCK " + monday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>Giờ chốt đơn tuần của tuần bắt đầu <paramref name="monday"/> (lần gần nhất của "&lt;thứ&gt; HH:mm" trước Thứ 2 đó).</summary>
        public static DateTime? CutoffOf(BusinessRulesOptions rules, DateTime monday)
        {
            DateTime start = MondayOf(monday);
            DateTime? at = ApprovalMilestones.NextWeekly(rules.Purchase?.WeeklyCutoff, start.AddDays(-7));
            return at != null && at < start ? at : null;
        }

        public sealed class LockLog
        {
            public string? No { get; set; }
            public DateTime WeekStart { get; set; }
            public DateTime At { get; set; }
            /// <summary>Suất theo (ngày, khách) lúc chốt – so khi lập đơn phát sinh.</summary>
            public List<PortionRow> Portions { get; set; } = [];
        }

        public sealed class PortionRow
        {
            public DateTime Date { get; set; }
            public Guid CustomerId { get; set; }
            public string? Name { get; set; }
            public decimal Portions { get; set; }
            /// <summary>Phần lấy từ dự báo (đã điều chỉnh %).</summary>
            public decimal ForecastPortions { get; set; }
        }

        public static async Task<LockLog?> LockOfAsync(DatabaseContext db, DateTime monday)
        {
            string action = LockAction(MondayOf(monday));
            string? json = await db.AuditChange.AsNoTracking().Where(a => a.EntityName == LogEntity && a.Action == action && !a.IsDeleted)
                .OrderByDescending(a => a.CreatedDate).Select(a => a.Changes).FirstOrDefaultAsync();
            try
            {
                return string.IsNullOrEmpty(json) ? null : JsonConvert.DeserializeObject<LockLog>(json);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// Suất theo (ngày, khách) – cùng thứ tự nguồn của kế hoạch mua (DKT-1.5): theo (khách, điểm giao, loại suất) lấy đơn Đã chốt → Đã xác nhận → Nháp / Đã gửi;
        /// chưa có đơn → dự báo Đã công bố (phiên bản mới nhất).
        /// </summary>
        public static async Task<List<PortionRow>> PortionsAsync(DatabaseContext db, DateTime from, DateTime to)
        {
            DateTime end = to.Date.AddDays(1);
            var statuses = new[] { OrderStatus.Locked, OrderStatus.Confirmed, OrderStatus.Submitted, OrderStatus.Draft };
            var orders = await db.Order.AsNoTracking().Where(o => !o.IsDeleted && o.MealDate >= from.Date && o.MealDate < end && o.Status != null && statuses.Contains(o.Status))
                .Select(o => new { o.Id, o.CustomerId, o.DeliveryLocationId, o.MealDate, o.Status }).ToListAsync();
            var ids = orders.Select(o => o.Id).ToList();
            var lines = await db.OrderLine.AsNoTracking().Where(l => ids.Contains(l.OrderId) && !l.IsDeleted && l.Quantity > 0).Select(l => new { l.OrderId, l.MealType, l.Quantity }).ToListAsync();
            var byId = orders.ToDictionary(o => o.Id);
            static string Meal(string? s) => (s ?? string.Empty).Trim().ToUpperInvariant();
            var sum = new Dictionary<(DateTime, Guid), decimal>();
            var covered = new HashSet<(DateTime, Guid, Guid?, string)>();
            foreach (var g in lines.GroupBy(l => (Day: byId[l.OrderId].MealDate.Date, byId[l.OrderId].CustomerId, byId[l.OrderId].DeliveryLocationId, Meal: Meal(l.MealType))))
            {
                covered.Add(g.Key);
                var pick = g.Where(l => byId[l.OrderId].Status == OrderStatus.Locked).ToList();
                if (pick.Count == 0)
                {
                    pick = g.Where(l => byId[l.OrderId].Status == OrderStatus.Confirmed).ToList();
                }
                if (pick.Count == 0)
                {
                    pick = [.. g];
                }
                sum[(g.Key.Day, g.Key.CustomerId)] = sum.GetValueOrDefault((g.Key.Day, g.Key.CustomerId)) + pick.Sum(l => l.Quantity);
            }
            var forecasts = (await db.Forecast.AsNoTracking().Where(f => !f.IsDeleted && f.ForecastDate >= from.Date && f.ForecastDate < end && f.Status == ForecastStatus.Published).ToListAsync())
                .GroupBy(f => (Day: f.ForecastDate.Date, f.CustomerId, f.DeliveryLocationId, Meal: Meal(f.MealType))).Select(g => g.OrderByDescending(f => f.VersionNo).First())
                .Where(f => !covered.Contains((f.ForecastDate.Date, f.CustomerId, f.DeliveryLocationId, Meal(f.MealType))));
            var adjust = new Dictionary<DateTime, Dictionary<Guid, ForecastAdjust.Entry>>();
            var fc = new Dictionary<(DateTime, Guid), decimal>();
            foreach (var f in forecasts)
            {
                decimal q = f.ForecastQuantity > 0 ? f.ForecastQuantity : f.Quantity;
                // SCB-3.3b (D-162 i): cùng điều chỉnh % dự kiến như kế hoạch mua.
                DateTime mon = MondayOf(f.ForecastDate);
                if (!adjust.TryGetValue(mon, out var adj))
                {
                    adjust[mon] = adj = await ForecastAdjust.LoadAsync(db, mon);
                }
                if (q > 0 && adj.TryGetValue(f.CustomerId, out var a))
                {
                    q = ForecastAdjust.Apply(q, a.Pct);
                }
                if (q > 0)
                {
                    sum[(f.ForecastDate.Date, f.CustomerId)] = sum.GetValueOrDefault((f.ForecastDate.Date, f.CustomerId)) + q;
                    fc[(f.ForecastDate.Date, f.CustomerId)] = fc.GetValueOrDefault((f.ForecastDate.Date, f.CustomerId)) + q;
                }
            }
            var customerIds = sum.Keys.Select(k => k.Item2).Distinct().ToList();
            var names = await db.Customer.AsNoTracking().Where(c => customerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
            return [.. sum.Select(kv => new PortionRow { Date = kv.Key.Item1, CustomerId = kv.Key.Item2, Name = names.GetValueOrDefault(kv.Key.Item2), Portions = kv.Value, ForecastPortions = fc.GetValueOrDefault(kv.Key) })
                .OrderBy(r => r.Date).ThenBy(r => r.Name)];
        }

        /// <summary>Lý do đơn phát sinh ngày <paramref name="day"/>: suất theo khách tăng / giảm so với lúc chốt tuần (tối đa 3 khách, lớn nhất trước).</summary>
        public static async Task<string> ReasonAsync(DatabaseContext db, LockLog? log, DateTime day)
        {
            if (log == null)
            {
                return "nhu cầu tăng so với đơn tuần";
            }
            var before = log.Portions.Where(p => p.Date.Date == day.Date).ToDictionary(p => p.CustomerId);
            var now = (await PortionsAsync(db, day, day)).ToDictionary(p => p.CustomerId);
            var diffs = before.Keys.Union(now.Keys)
                .Select(id => (Name: now.GetValueOrDefault(id)?.Name ?? before.GetValueOrDefault(id)?.Name ?? "Khách", Delta: (now.GetValueOrDefault(id)?.Portions ?? 0m) - (before.GetValueOrDefault(id)?.Portions ?? 0m)))
                .Where(x => x.Delta != 0).OrderByDescending(x => Math.Abs(x.Delta)).ToList();
            if (diffs.Count == 0)
            {
                return "nhu cầu tăng so với đơn tuần (đổi món / định lượng / tồn)";
            }
            string Sign(decimal v) => (v > 0 ? "+" : "−") + Math.Abs(v).ToString("#,0.##", CultureInfo.GetCultureInfo("vi-VN"));
            return string.Join("; ", diffs.Take(3).Select(x => $"{x.Name} {Sign(x.Delta)} suất")) + (diffs.Count > 3 ? $"; +{diffs.Count - 3} khách khác" : string.Empty);
        }

        /// <summary>
        /// Gắn loại đơn khi lập / gộp PO từ đề nghị mua (PurchaseRequestService.ConvertToPurchaseOrder, chọn NCC tay):
        /// đề nghị mang thẻ đơn tuần → WEEKLY + số tuần; PO mới cho ngày của tuần đã chốt (công tắc bật) → ADHOC + số tuần + lý do.
        /// </summary>
        public static async Task ApplyAsync(DatabaseContext db, BusinessRulesOptions rules, PurchaseOrder po, string? requestNote, bool created)
        {
            if (NoOf(requestNote) is { } no)
            {
                if (po.OrderKind != PurchaseOrderKind.Adhoc || po.WeeklyOrderNo == null)
                {
                    po.OrderKind = PurchaseOrderKind.Weekly;
                    po.WeeklyOrderNo = no;
                }
                return;
            }
            if (!created || rules.Purchase?.WeeklyOrder != true || (po.ExpectedDeliveryDate ?? po.ExpectedDate) is not { } day)
            {
                return;
            }
            var log = await LockOfAsync(db, day);
            if (log?.No == null)
            {
                return;
            }
            po.OrderKind = PurchaseOrderKind.Adhoc;
            po.WeeklyOrderNo = log.No;
            po.Note = PurchasingRules.AppendNote(po.Note, $"Đơn phát sinh của đơn tuần {log.No} – {await ReasonAsync(db, log, day)}");
        }
    }
}

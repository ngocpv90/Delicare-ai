using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>KH-TEST-1.4 (D-199 – T1): một dòng chỉ số của Tổng quan theo kỳ.</summary>
    public sealed class DashboardPeriodRowModel
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>MEAL | DAY | PCT | VND | COUNT.</summary>
        public string Unit { get; set; } = "COUNT";
        public decimal? Value { get; set; }
        public decimal? Prev { get; set; }
        public bool LowerIsBetter { get; set; }
        /// <summary>Nguồn / cách tính – chữ tiếng Việt cho cột "Nguồn".</summary>
        public string? Source { get; set; }
    }

    public sealed class DashboardPeriodModel
    {
        /// <summary>range | month | quarter | year.</summary>
        public string Period { get; set; } = "month";
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public string Label { get; set; } = string.Empty;
        public DateTime PrevFrom { get; set; }
        public DateTime PrevTo { get; set; }
        public string PrevLabel { get; set; } = string.Empty;
        /// <summary>Có quyền xem Kết quả kinh doanh (dash-pl) → có dòng tiền (doanh thu, nguyên vật liệu).</summary>
        public bool ShowMoney { get; set; }
        public List<DashboardPeriodRowModel> ListRow { get; set; } = [];
    }

    public sealed partial class DashboardPlService
    {
        /// <summary>Khoảng ngày tối đa của kỳ "Khoảng ngày" (ngày) – dài hơn thì xem theo Năm.</summary>
        public const int MaxRangeDays = 366;

        /// <summary>Chỉ số ngày đã chốt đưa lên Tổng quan theo kỳ (cộng dồn Tử số / Mẫu số, như KpiMonthlySnapshot).</summary>
        private static readonly string[] PeriodKpis = ["PROD_ACHIEVEMENT", "DEL_ONTIME", "INV_ACCURACY"];

        /// <summary>
        /// Kỳ: <c>range</c> (from – to), <c>month</c> / <c>quarter</c> / <c>year</c> chứa <c>date</c> (trống = hôm nay). Kỳ trước: tháng / quý / năm liền trước; khoảng ngày → cùng số ngày liền trước.
        /// Suất / doanh thu / NVL / ngày có giao = MealMarginService (cùng nguồn Kết quả kinh doanh → tháng khớp báo cáo). Chỉ số ngày đã chốt (KpiDailySnapshot) cộng
        /// Tử số / Mẫu số cả kỳ (tỷ lệ bình quân theo khối lượng); dòng thiếu Tử / Mẫu → bình quân giá trị ngày. Phản ánh = số phản ánh nhận trong kỳ.
        /// </summary>
        public async Task<IResult<DashboardPeriodModel>> GetPeriod(string? period, DateTime? date, DateTime? from, DateTime? to, Guid? branchId)
        {
            string p = (period ?? "month").Trim().ToLowerInvariant();
            DateTime anchor = (date ?? clock.Today).Date;
            DateTime f, t, pf, pt;
            switch (p)
            {
                case "range":
                    if (from == null || to == null)
                    {
                        return Result<DashboardPeriodModel>.Fail("Chọn đủ Từ ngày và Đến ngày");
                    }
                    f = from.Value.Date; t = to.Value.Date;
                    if (t < f)
                    {
                        return Result<DashboardPeriodModel>.Fail("Đến ngày phải sau hoặc bằng Từ ngày");
                    }
                    if ((t - f).TotalDays + 1 > MaxRangeDays)
                    {
                        return Result<DashboardPeriodModel>.Fail($"Khoảng ngày tối đa {MaxRangeDays} ngày – xem theo Năm");
                    }
                    int days = (int)(t - f).TotalDays + 1;
                    pt = f.AddDays(-1); pf = pt.AddDays(1 - days);
                    break;
                case "quarter":
                    f = new DateTime(anchor.Year, (anchor.Month - 1) / 3 * 3 + 1, 1); t = f.AddMonths(3).AddDays(-1);
                    pf = f.AddMonths(-3); pt = f.AddDays(-1);
                    break;
                case "year":
                    f = new DateTime(anchor.Year, 1, 1); t = f.AddYears(1).AddDays(-1);
                    pf = f.AddYears(-1); pt = f.AddDays(-1);
                    break;
                default:
                    p = "month";
                    f = new DateTime(anchor.Year, anchor.Month, 1); t = f.AddMonths(1).AddDays(-1);
                    pf = f.AddMonths(-1); pt = f.AddDays(-1);
                    break;
            }
            if (branchId == Guid.Empty)
            {
                branchId = null;
            }
            List<Guid>? units = null;
            if (branchId is { } bid)
            {
                units = await common.GetUnitTree(bid);
                if (units == null)
                {
                    return Result<DashboardPeriodModel>.Fail(ConstantHelper.Message.AlertBranchNotFound);
                }
            }
            bool money = false;
            if (currentActor.Actor is { } actor)
            {
                var perms = await permissionService.GetAsync(actor.UserId);
                money = permissionService.IsAllowed(perms, "dash-pl", PermissionAction.View);
            }

            var cur = await margin.GetRangeSummaryAsync(f, t, units);
            var pre = await margin.GetRangeSummaryAsync(pf, pt, units);
            var model = new DashboardPeriodModel
            {
                Period = p, From = f, To = t, Label = PeriodLabel(p, f, t), PrevFrom = pf, PrevTo = pt, PrevLabel = PeriodLabel(p, pf, pt), ShowMoney = money,
            };
            const string marginSource = "đơn đã giao / đối soát – cùng nguồn Kết quả kinh doanh";
            model.ListRow.Add(new() { Code = "MEALS", Name = "Suất đã giao", Unit = "MEAL", Value = cur.Meals, Prev = pre.Meals, Source = marginSource });
            model.ListRow.Add(new() { Code = "DELIVERY_DAYS", Name = "Ngày có giao hàng", Unit = "DAY", Value = cur.DeliveryDays, Prev = pre.DeliveryDays, Source = "ngày có suất giao" });
            if (money)
            {
                model.ListRow.Add(new() { Code = "REVENUE", Name = "Doanh thu", Unit = "VND", Value = cur.Revenue, Prev = pre.Revenue, Source = marginSource });
                model.ListRow.Add(new() { Code = "FOOD_COST", Name = "Nguyên vật liệu", Unit = "VND", Value = cur.Cost, Prev = pre.Cost, LowerIsBetter = true, Source = "giá vốn suất – như tab Giá vốn & lãi gộp" });
            }
            model.ListRow.Add(new() { Code = "FOOD_PCT", Name = "% nguyên vật liệu / doanh thu", Unit = "PCT", Value = cur.RatioPct, Prev = pre.RatioPct, LowerIsBetter = true, Source = "tổng nguyên vật liệu ÷ tổng doanh thu của kỳ (bình quân theo suất)" });

            var db = unitOfWork.DbContext;
            DateTime end = t.AddDays(1), pend = pt.AddDays(1);
            var snaps = await db.KpiDailySnapshot.AsNoTracking()
                .Where(k => !k.IsDeleted && k.SnapshotDate >= pf && k.SnapshotDate < end && k.MetricCode != null && PeriodKpis.Contains(k.MetricCode)
                    && (branchId == null ? k.BranchId == null : k.BranchId == branchId))
                .Select(k => new { k.SnapshotDate, k.MetricCode, k.MetricVersion, k.CalculatedAt, k.MetricValue, k.Numerator, k.Denominator }).ToListAsync();
            var latest = snaps.GroupBy(k => (k.SnapshotDate.Date, k.MetricCode)).Select(g => g.OrderByDescending(k => k.MetricVersion).ThenByDescending(k => k.CalculatedAt).First()).ToList();
            var defs = (await db.KpiMetricDefinition.AsNoTracking().Where(d => !d.IsDeleted && d.MetricCode != null && PeriodKpis.Contains(d.MetricCode)).ToListAsync())
                .GroupBy(d => d.MetricCode!).ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.VersionNo).First());
            decimal? Agg(string code, DateTime a, DateTime b)
            {
                var rows = latest.Where(k => k.MetricCode == code && k.SnapshotDate >= a && k.SnapshotDate < b).ToList();
                if (rows.Count == 0)
                {
                    return null;
                }
                var full = rows.Where(k => k.Numerator != null && k.Denominator is > 0).ToList();
                if (full.Count == rows.Count)
                {
                    decimal den = full.Sum(k => k.Denominator!.Value);
                    return den == 0 ? null : Math.Round(full.Sum(k => k.Numerator!.Value) / den * 100m, 1);
                }
                var vals = rows.Where(k => k.MetricValue != null).Select(k => k.MetricValue!.Value).ToList();
                return vals.Count == 0 ? null : Math.Round(vals.Average(), 1);
            }
            foreach (string code in PeriodKpis)
            {
                var def = defs.GetValueOrDefault(code);
                model.ListRow.Add(new()
                {
                    Code = code, Name = def?.MetricName ?? code, Unit = "PCT", Value = Agg(code, f, end), Prev = Agg(code, pf, pend),
                    LowerIsBetter = DashboardService.LowerIsBetter(code, def?.FormulaDescription), Source = "chỉ số ngày đã chốt – cộng dồn cả kỳ",
                });
            }

            IQueryable<Guid>? branchCustomers = units == null ? null : db.Customer.AsNoTracking().Where(c => c.BranchId != null && units.Contains(c.BranchId.Value)).Select(c => c.Id);
            var cpl = await db.CustomerComplaint.AsNoTracking()
                .Where(c => !c.IsDeleted && c.ReceivedAt >= pf && c.ReceivedAt < end && (branchCustomers == null || branchCustomers.Contains(c.CustomerId)))
                .Select(c => c.ReceivedAt).ToListAsync();
            model.ListRow.Add(new()
            {
                Code = "COMPLAINTS", Name = "Phản ánh khách", Unit = "COUNT", Value = cpl.Count(d => d >= f), Prev = cpl.Count(d => d < pend), LowerIsBetter = true, Source = "phản ánh nhận trong kỳ",
            });
            return Result<DashboardPeriodModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
        }

        private static string PeriodLabel(string p, DateTime f, DateTime t) => p switch
        {
            "month" => "Tháng " + f.ToString("MM/yyyy", CultureInfo.InvariantCulture),
            "quarter" => $"Quý {(f.Month - 1) / 3 + 1}/{f.Year}",
            "year" => "Năm " + f.Year,
            _ => f.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + " – " + t.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
        };
    }
}

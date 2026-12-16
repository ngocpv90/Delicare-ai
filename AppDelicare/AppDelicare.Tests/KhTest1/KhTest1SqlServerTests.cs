using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.KhTest1
{
    /// <summary>
    /// KH-TEST-1.5 (D-199 – T1, T2) trên SQL Server dev (bỏ qua nếu không có DB), chỉ đọc: Tổng quan theo kỳ đối chiếu ngày ↔ tháng ↔ quý ↔ Kết quả kinh doanh;
    /// Tổng quan hao hụt đủ 4 khâu, khâu Nấu = số của tab "Định mức vs thực xuất" cùng tháng.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public class KhTest1SqlServerTests(ApiFactory factory)
    {
        private static decimal Row(DashboardPeriodModel m, string code) => m.ListRow.Single(r => r.Code == code).Value ?? 0m;

        [SkippableFact]
        public async Task Period_month_matches_business_result_report_and_sums_of_days_and_quarter()
        {
            Skip.If(factory.SkipReason != null, factory.SkipReason);
            using var scope = factory.Services.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<IDashboardPlService>();
            var anchor = new DateTime(2026, 12, 10);
            var month = (await svc.GetPeriod("month", anchor, null, null, null)).Data!;
            month.Label.Should().Be("Tháng 12/2026");
            month.PrevLabel.Should().Be("Tháng 11/2026");
            month.ShowMoney.Should().BeFalse("không có người đăng nhập → không trả dòng tiền");
            month.ListRow.Should().NotContain(r => r.Code == "REVENUE");

            var pl = (await svc.GetPl("2026-12", null)).Data!;
            decimal? Card(string code) => pl.ListCard.Single(c => c.Code == code).Value;
            Row(month, "MEALS").Should().Be(Card("PL_EST_MEALS") ?? 0m, "suất tháng = Kết quả kinh doanh");
            month.ListRow.Single(r => r.Code == "FOOD_PCT").Value.Should().Be(Card("PL_EST_FOOD_PCT"), "% NVL tháng = Kết quả kinh doanh");

            decimal days = 0;
            for (var d = new DateTime(2026, 12, 1); d.Month == 12; d = d.AddDays(1))
            {
                days += Row((await svc.GetPeriod("range", null, d, d, null)).Data!, "MEALS");
            }
            days.Should().Be(Row(month, "MEALS"), "cộng suất từng ngày = suất tháng");

            var quarter = (await svc.GetPeriod("quarter", anchor, null, null, null)).Data!;
            quarter.Label.Should().Be("Quý 4/2026");
            decimal sum = 0;
            foreach (int m in new[] { 10, 11, 12 })
            {
                sum += Row((await svc.GetPeriod("month", new DateTime(2026, m, 1), null, null, null)).Data!, "MEALS");
            }
            Row(quarter, "MEALS").Should().Be(sum, "quý = tổng 3 tháng");
            Row(quarter, "DELIVERY_DAYS").Should().BeLessThanOrEqualTo(92);

            var range = (await svc.GetPeriod("range", null, new DateTime(2026, 12, 1), new DateTime(2026, 12, 15), null)).Data!;
            range.PrevLabel.Should().Be("16/11/2026 – 30/11/2026", "kỳ trước cùng số ngày liền trước");
            (await svc.GetPeriod("range", null, new DateTime(2026, 12, 15), new DateTime(2026, 12, 1), null)).ResponseCode.Should().Be(400);
            (await svc.GetPeriod("range", null, new DateTime(2025, 1, 1), new DateTime(2026, 12, 1), null)).ResponseCode.Should().Be(400, "quá 366 ngày → xem theo Năm");
        }

        [SkippableFact]
        public async Task Waste_overview_has_four_stages_and_cook_matches_issue_variance()
        {
            Skip.If(factory.SkipReason != null, factory.SkipReason);
            using var scope = factory.Services.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<IWasteReportService>();
            var month = new DateTime(2026, 12, 1);
            var d = (await svc.GetDashboard(month, null)).Data!;
            d.ListStage.Select(s => s.Code).Should().Equal("RECEIVE", "PREP", "COOK", "SERVE");
            d.ListStage[0].Percent.Should().Be(d.DeliveryShortPercent is { } x ? Math.Round(x, 2) : null, "Nhận hàng = số đã có");
            d.ListStage[1].Percent.Should().Be(d.PrepWastePercent, "Sơ chế = số đã có");

            var iv = (await svc.GetIssueVariance(month, month.AddMonths(1).AddDays(-1))).Data!;
            var ok = iv.ListIngredient.Where(r => !r.UnitMismatch && r.RequiredQuantity > 0).ToList();
            decimal req = ok.Sum(r => r.RequiredQuantity), act = ok.Sum(r => r.ActualQuantity);
            d.ListStage[2].Percent.Should().Be(req > 0 ? Math.Round((act - req) / req * 100m, 2) : null, "Nấu = tab Định mức vs thực xuất cùng tháng");
            d.NoRecipeDishCount.Should().Be(iv.NoRecipeDishCount);
            d.ListStage[3].UnitName.Should().Be("suất");
        }
    }
}

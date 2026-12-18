using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Hhn1
{
    /// <summary>
    /// HHN-1 (D-203 j) trên SQL Server dev (bỏ qua nếu không có DB), chỉ đọc: 5 khâu của Tổng quan hao hụt khớp số nguồn từng màn
    /// (Nhận / Sơ chế = GetDashboard, Nấu = tab Định mức vs thực xuất cả tháng, Kho = tab Kiểm kê &amp; hủy), tổng = Σ khâu, xu hướng tháng cuối = Tổng quan,
    /// đánh giá NCC: tiền mất thêm = sơ chế vượt chuẩn + giao thiếu.
    /// </summary>
    [Collection(ApiCollection.Name)]
    public class WasteOverviewHhn1SqlServerTests(ApiFactory factory)
    {
        [SkippableFact]
        public async Task Five_stages_match_source_screens_and_trend_and_suppliers_are_consistent()
        {
            Skip.If(factory.SkipReason != null, factory.SkipReason);
            using var scope = factory.Services.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<IWasteReportService>();
            var month = new DateTime(2026, 12, 1);
            var ov = (await svc.GetOverview(month)).Data!;
            ov.ListStage.Select(s => s.Code).Should().Equal("RECEIVE", "PREP", "COOK", "SERVE", "STOCK");
            var d = (await svc.GetDashboard(month, null)).Data!;
            ov.ListStage[0].Amount.Should().Be(d.DeliveryShortAmount, "Nhận hàng = giao thiếu của màn cũ");
            ov.ListStage[1].Amount.Should().Be(d.PrepWasteAmount, "Sơ chế = tiền hao hụt sơ chế của màn cũ");
            var iv = (await svc.GetIssueVariance(null, null, month)).Data!;
            iv.FromDate.Should().Be(month);
            ov.ListStage[2].Amount.Should().Be(iv.OverValue, "Nấu = Σ tiền chênh dương của tab Định mức cùng tháng");
            iv.ListIngredient.Where(r => r.VarianceValue != null).Should().OnlyContain(r => r.VarianceQuantity != null);
            var loss = (await svc.GetStockLoss(month)).Data!;
            ov.ListStage[4].Amount.Should().Be(-loss.CountShortValue + loss.DisposalValue, "Kho = kiểm kê thiếu + hủy hàng");
            ov.TotalAmount.Should().Be(ov.ListStage.Sum(s => s.Amount ?? 0m));
            ov.ListStage.Should().OnlyContain(s => new[] { "OK", "WARN", "BAD", "NONE" }.Contains(s.Status));

            var tr = (await svc.GetTrend(month, 6)).Data!;
            tr.ListMonth.Should().HaveCount(6).And.EndWith("T12");
            tr.ListTotal[^1].Should().Be(ov.TotalAmount, "tháng cuối của xu hướng = Tổng quan");
            tr.ListTotal[^2].Should().Be(ov.PrevTotalAmount);

            var sup = (await svc.GetSuppliers(month, null)).Data!;
            sup.ListSupplier.Should().OnlyContain(s => s.LostAmount == s.PrepExcessAmount + s.ShortAmount);
            sup.ListSupplier.Should().OnlyContain(s => new[] { "OK", "WARN", "BAD" }.Contains(s.Rating));
            sup.ListSupplier.Where(s => s.PrepOrderCount == 0).Should().OnlyContain(s => s.PrepWastePercent == null && s.PrepExcessAmount == 0, "NCC không qua sơ chế");
            ov.SupplierReviewCount.Should().Be(sup.ListSupplier.Count(s => s.Rating != "OK"));
            if (sup.ListSupplier.Count > 0)
            {
                var one = (await svc.GetSuppliers(month, sup.ListSupplier[0].SupplierId)).Data!;
                one.ListSupplier.Should().ContainSingle().Which.LostAmount.Should().Be(sup.ListSupplier[0].LostAmount);
            }
        }
    }

    /// <summary>HHN-1: tháng chưa có dữ liệu / tháng tương lai – 5 khâu "chưa có số liệu", tổng 0, không lỗi.</summary>
    public class WasteOverviewHhn1EmptyTests
    {
        [Fact]
        public async Task Month_without_data_returns_five_empty_stages()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = new DateTime(2034, 3, 10, 9, 0, 0);
            using var scope = f.Services.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<IWasteReportService>();
            foreach (var m in new[] { new DateTime(2034, 3, 1), new DateTime(2034, 5, 1) })
            {
                var ov = (await svc.GetOverview(m)).Data!;
                ov.ListStage.Select(s => s.Code).Should().Equal(WasteReportService.Receive, WasteReportService.Prep, WasteReportService.Cook, WasteReportService.Serve, WasteReportService.Stock);
                ov.TotalAmount.Should().Be(0m);
                ov.ListStage.Where(s => s.Code != WasteReportService.Stock).Should().OnlyContain(s => s.Status == "NONE" || s.Status == "OK");
                ov.Status.Should().Be("OK");
                ov.ListAlert.Should().BeEmpty();
            }
            (await svc.GetOverview(new DateTime(2034, 3, 1))).Data!.IsCurrent.Should().BeTrue("tháng đang chạy");
            var tr = (await svc.GetTrend(new DateTime(2034, 3, 1), null)).Data!;
            tr.ListMonth.Should().Equal("T10", "T11", "T12", "T1", "T2", "T3");
            tr.LastIsCurrent.Should().BeTrue();
            (await svc.GetSuppliers(new DateTime(2034, 3, 1), null)).Data!.ListSupplier.Should().BeEmpty();
        }
    }
}

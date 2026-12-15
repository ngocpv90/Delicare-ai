using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Accounting
{
    /// <summary>
    /// KTS-1 (D-194 gói 7): Khóa kỳ và Bảng kê đếm cùng "đơn chờ đối soát" (ACC-3.17-1); 0 khách xác nhận khi có khách phát sinh = Chưa đạt;
    /// Giá vốn & lãi gộp lấy cả tháng + phạm vi đơn đã chốt / doanh thu chốt như Bảng kê (ACC-E23-2).
    /// </summary>
    public class KtsKhopSoTests
    {
        [Fact]
        public void Classify_matches_billing_rules()
        {
            var today = new DateTime(2033, 6, 15);
            var o = new Order { Id = Guid.NewGuid(), MealDate = new DateTime(2033, 6, 10), Status = "InProduction", TotalAmount = 1000 };
            ReconciliationPendingRules.Classify(o, null, today).Should().Be(ReconciliationPendingRules.Kind.Pending, "đơn đã qua ngày ăn chưa đối soát – chờ đối soát dù chưa Đã giao");
            ReconciliationPendingRules.Classify(new Order { MealDate = new DateTime(2033, 6, 20), Status = "Confirmed", TotalAmount = 1000 }, null, today)
                .Should().Be(ReconciliationPendingRules.Kind.Upcoming);
            ReconciliationPendingRules.Classify(o, new OrderReconciliation { Status = ReconciliationStatus.Variance }, today).Should().Be(ReconciliationPendingRules.Kind.Pending);
            ReconciliationPendingRules.Classify(o, new OrderReconciliation { Status = ReconciliationStatus.Closed }, today).Should().Be(ReconciliationPendingRules.Kind.Closed);
            ReconciliationPendingRules.Classify(new Order { MealDate = o.MealDate, CustomerComplaintId = Guid.NewGuid(), TotalAmount = 0 }, null, today)
                .Should().Be(ReconciliationPendingRules.Kind.Compensation);
        }

        [Fact]
        public async Task Period_billing_and_margin_count_the_same_orders()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = new DateTime(2033, 7, 6, 9, 0, 0);
            Guid cusA = Guid.NewGuid(), cusB = Guid.NewGuid(), pendingOrder = Guid.NewGuid(), closedOrder = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Customer.Add(new Customer { Id = cusA, Code = "KTSA", CIF = "KTSA", Name = "Khách KTS A", DisplayName = "Khách KTS A", CustomerType = "BUSINESS", Status = "Active" });
                db.Customer.Add(new Customer { Id = cusB, Code = "KTSB", CIF = "KTSB", Name = "Khách KTS B", DisplayName = "Khách KTS B", CustomerType = "BUSINESS", Status = "Active" });
                // Đơn đang sản xuất (chưa Đã giao, chưa đối soát) – trước KTS-1 Khóa kỳ không đếm.
                db.Order.Add(new Order { Id = pendingOrder, OrderNumber = "DH-KTS-1", CustomerId = cusA, OrderDate = new DateTime(2033, 6, 9), MealDate = new DateTime(2033, 6, 10), DeliveryDate = new DateTime(2033, 6, 10), Status = "InProduction", TotalAmount = 100000 });
                // Đơn đã chốt đối soát, chưa có giá vốn suất.
                db.Order.Add(new Order { Id = closedOrder, OrderNumber = "DH-KTS-2", CustomerId = cusB, OrderDate = new DateTime(2033, 6, 27), MealDate = new DateTime(2033, 6, 28), DeliveryDate = new DateTime(2033, 6, 28), Status = "Reconciled", TotalAmount = 200000 });
                db.OrderReconciliation.Add(new OrderReconciliation { Id = Guid.NewGuid(), OrderId = closedOrder, Status = ReconciliationStatus.Closed, ReconciliationDate = new DateTime(2033, 6, 29), OrderedQuantity = 10, DeliveredQuantity = 10, AcceptedQuantity = 10, FinalAmount = 200000 });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();

            var bill = (await c.GetResultAsync("/api/BillingStatement/GetMonthOverview?month=2033-06")).Ok();
            bill.GetProperty("pendingOrders").GetInt32().Should().Be(1);

            var o = (await c.GetResultAsync("/api/AccountingPeriod/GetOverview?month=2033-06")).Ok();
            var cond = o.GetProperty("listCondition").EnumerateArray().ToDictionary(x => x.GetProperty("code").GetString()!, x => x);
            cond["RECON"].GetProperty("ok").GetBoolean().Should().BeFalse();
            cond["RECON"].GetProperty("detail").GetString().Should().Contain("1 đơn", "cùng số đơn chờ với Bảng kê");
            cond["BILLING"].GetProperty("ok").GetBoolean().Should().BeFalse("có khách phát sinh mà chưa khách nào xác nhận bảng kê");
            cond["BILLING"].GetProperty("title").GetString().Should().Contain("2 khách");

            // Giá vốn & lãi gộp: kỳ cả tháng, phạm vi đơn đã chốt = nguồn Bảng kê.
            f.Clock.FixedNow = new DateTime(2033, 6, 15, 9, 0, 0);
            var m = (await c.GetResultAsync("/api/MealCost/GetMargin?Month=2033-06")).Ok();
            m.GetProperty("to").GetDateTime().Should().Be(new DateTime(2033, 6, 30), "kỳ = cả tháng như Bảng kê");
            var s = m.GetProperty("summary");
            s.GetProperty("closedOrders").GetInt32().Should().Be(1);
            s.GetProperty("closedRevenue").GetDecimal().Should().Be(200000);
            s.GetProperty("uncostedClosedOrders").GetInt32().Should().Be(1);
            (await f.QueryAsync(db => db.Order.AsNoTracking().CountAsync(x => x.Id == closedOrder))).Should().Be(1);
        }
    }
}

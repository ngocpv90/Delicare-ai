using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Fix
{
    /// <summary>
    /// FIX-E2E-1.3 (D-163 d N3 – một nghiệp vụ, một hàm, một nguồn số): Bảng kê tách "Chưa tới ngày ăn" khỏi "Chờ đối soát" (#32);
    /// tiến độ sản xuất = phần đạt ÷ tổng phần kế hoạch của ngày, kể cả món chưa tạo mẻ (#36).
    /// </summary>
    public class FixE2E13Tests
    {
        [Fact]
        public async Task Billing_month_separates_upcoming_meal_days_from_pending_reconciliation()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = new DateTime(2033, 8, 15, 9, 0, 0);
            Guid cus = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Customer.Add(new Customer { Id = cus, Code = "UPC", Name = "Khách UPC", DisplayName = "Khách UPC", CIF = "UPC", CustomerType = "BUSINESS", Status = "Active" });
                void Order(DateTime day, string status, bool reconciled)
                {
                    Guid id = Guid.NewGuid();
                    db.Order.Add(new Order { Id = id, OrderNumber = "DH-UPC-" + day.Day, CustomerId = cus, OrderDate = day.AddDays(-1), MealDate = day, DeliveryDate = day, Status = status, TotalQuantity = 10, TotalAmount = 400_000 });
                    db.OrderLine.Add(new OrderLine { Id = Guid.NewGuid(), OrderId = id, MealType = "TRUA", Quantity = 10, UnitPrice = 40000, LineAmount = 400_000 });
                    if (reconciled)
                    {
                        db.OrderReconciliation.Add(new OrderReconciliation { Id = Guid.NewGuid(), OrderId = id, Status = "Closed", ReconciliationDate = day, OrderedQuantity = 10, DeliveredQuantity = 10,
                            AcceptedQuantity = 10, VarianceQty = 0, FinalAmount = 400_000, Note = "{\"podAccepted\":10,\"billingBasis\":\"RECEIVED\",\"billingQuantity\":10}" });
                    }
                }
                Order(new DateTime(2033, 8, 10), "Reconciled", true);
                Order(new DateTime(2033, 8, 20), "Confirmed", false);   // chưa tới ngày ăn
                Order(new DateTime(2033, 8, 22), "Locked", false);      // chưa tới ngày ăn
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            var month = (await c.GetResultAsync("/api/BillingStatement/GetMonthOverview?Month=2033-08-01")).Ok();
            var row = month.GetProperty("listCustomer").EnumerateArray().Single(x => x.GetProperty("customerId").GetGuid() == cus);
            row.GetProperty("pendingOrders").GetInt32().Should().Be(0, "đơn ngày ăn chưa tới không phải chờ đối soát");
            row.GetProperty("upcomingOrders").GetInt32().Should().Be(2);
            row.GetProperty("status").GetString().Should().Be("READY");
            month.GetProperty("upcomingOrders").GetInt32().Should().Be(2);
            month.GetProperty("pendingOrders").GetInt32().Should().Be(0);
        }

        [Fact]
        public async Task Production_progress_counts_plan_portions_without_batches()
        {
            using var f = new InMemoryApiFactory();
            DateTime day = new(2033, 9, 6);
            f.Clock.FixedNow = day.AddHours(10);
            Guid plan = Guid.NewGuid(), po = Guid.NewGuid(), dishA = Guid.NewGuid(), dishB = Guid.NewGuid(), recipe = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.ProductionPlan.Add(new ProductionPlan { Id = plan, PlanNumber = "KH-PRG", PlanNo = "KH-PRG", ProductionDate = day, PlanDate = day.AddDays(-1), Status = "Released" });
                db.ProductionPlanLine.AddRange(
                    new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = plan, DishId = dishA, PlannedQuantity = 100, PlannedQty = 100 },
                    new ProductionPlanLine { Id = Guid.NewGuid(), ProductionPlanId = plan, DishId = dishB, PlannedQuantity = 200, PlannedQty = 200 });
                db.ProductionOrder.Add(new ProductionOrder { Id = po, ProductionPlanId = plan, DishId = dishA, RecipeId = recipe, PlannedQty = 100, Status = "InProgress", ProductionOrderNumber = "SX-PRG", PlannedStartDate = day.AddHours(6) });
                db.ProductionBatch.Add(new ProductionBatch { Id = Guid.NewGuid(), BatchNumber = "ME-PRG-1", ProductionOrderId = po, DishId = dishA, RecipeId = recipe, StartDate = day.AddHours(6),
                    Status = "Packed", PlannedQuantity = 100, PlannedQty = 100, ActualQuantity = 100, ActualQty = 100, AcceptedQty = 100, QcStatus = "PASS" });
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient();
            var progress = (await c.GetResultAsync("/api/Dashboard/GetExecutive?date=2033-09-06")).Ok().GetProperty("kpi").GetProperty("productionProgress");
            progress.GetProperty("plannedPortions").GetDecimal().Should().Be(300m, "tổng phần kế hoạch của ngày, kể cả món chưa tạo mẻ");
            progress.GetProperty("donePortions").GetDecimal().Should().Be(100m);
            progress.GetProperty("unbatchedPortions").GetDecimal().Should().Be(200m);
            progress.GetProperty("percent").GetDecimal().Should().Be(33.3m);
        }
    }
}

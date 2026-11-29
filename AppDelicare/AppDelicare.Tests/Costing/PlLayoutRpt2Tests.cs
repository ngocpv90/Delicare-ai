using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Costing
{
    /// <summary>
    /// RPT-2 (D-148): bố cục mới của tab Kết quả kinh doanh cần thêm 2 trường (không đổi bảng):
    /// GetPlReport.yearAgo (số cùng kỳ tháng − 12 cho ± cùng kỳ trên 6 thẻ) và GetPl.listRevenue[].prev (doanh thu tháng trước theo khách cho cột ± so tháng trước).
    /// Lấy thêm tháng cùng kỳ không được làm sai lũy kế năm / chuỗi 12 tháng.
    /// </summary>
    public class PlLayoutRpt2Tests(InMemoryApiFactory factory) : IClassFixture<InMemoryApiFactory>
    {
        private static object L(string acc, string du, decimal no, decimal co, string dg) => new { account = acc, counterAccount = du, debit = no, credit = co, description = dg };

        [Fact]
        public async Task Report_returns_year_ago_values_without_touching_ytd_and_12_month_series()
        {
            factory.Clock.FixedNow = new DateTime(2038, 9, 3, 9, 0, 0);
            using var c = factory.CreateAuthorizedClient();
            async Task Import(string month, decimal rev, decimal nvl)
            {
                var r = await c.PostAsJsonAsync("/api/Dashboard/ImportAmisLines", new { month, lines = new[] { L("511", "131", 0, rev, "suất ăn trưa"), L("621", "152", nvl, 0, "Thịt lợn"), L("622", "334", 100, 0, "Lương"), L("627", "2141", 50, 0, "Khấu hao"), L("641", "334", 1_000, 0, "Lương bán hàng"), L("642", "112", 10, 0, "Phí ngân hàng") }, source = "test rpt2" });
                JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("responseCode").GetInt32().Should().Be(200);
            }
            await Import("2037-08", 7_000, 3_000);
            await Import("2038-07", 10_000, 4_000);
            await Import("2038-08", 20_000, 9_000);

            var d = JsonDocument.Parse(await c.GetStringAsync("/api/Dashboard/GetPlReport?month=2038-08")).RootElement.GetProperty("data");
            var ya = d.GetProperty("yearAgo");
            ya.GetProperty("AMIS_REVENUE").GetDecimal().Should().Be(7_000, "cùng kỳ = tháng 08 năm trước");
            ya.GetProperty("AMIS_COGS").GetDecimal().Should().Be(3_150);
            ya.GetProperty("AMIS_PROFIT_BEFORE_TAX").GetDecimal().Should().Be(7_000 - 3_150 - 1_010);
            ya.EnumerateObject().Select(p => p.Name).Should().Contain(d.GetProperty("series").EnumerateObject().Select(p => p.Name), "mọi chuỗi đều có số cùng kỳ (null = chưa có)");
            var rev = d.GetProperty("series").GetProperty("AMIS_REVENUE").EnumerateArray().ToList();
            rev.Should().HaveCount(12, "chuỗi vẫn 12 tháng (09/2037 … 08/2038), không kèm tháng cùng kỳ");
            rev[0].ValueKind.Should().Be(JsonValueKind.Null);
            var st = d.GetProperty("statement").EnumerateArray().ToDictionary(l => l.GetProperty("code").GetString()!, l => l);
            st["REVENUE"].GetProperty("ytd").GetDecimal().Should().Be(30_000, "lũy kế năm 2038 không cộng số 2037");
            st["REVENUE"].GetProperty("prevMonth").GetDecimal().Should().Be(10_000);
        }

        [Fact]
        public async Task Revenue_by_customer_carries_previous_month_revenue()
        {
            var day = new DateTime(2039, 5, 12);
            factory.Clock.FixedNow = new DateTime(2039, 5, 20, 9, 0, 0);
            Guid a = Guid.NewGuid(), b = Guid.NewGuid(), dish = Guid.NewGuid();
            await factory.SeedAsync(db =>
            {
                db.Customer.AddRange(new Customer { Id = a, Code = "K-R2A", Name = "Khách R2 A", DisplayName = "Khách R2 A", CIF = "K-R2A", CustomerType = "FACTORY", Status = "Active" },
                    new Customer { Id = b, Code = "K-R2B", Name = "Khách R2 B", DisplayName = "Khách R2 B", CIF = "K-R2B", CustomerType = "FACTORY", Status = "Active" });
                void Meal(Guid cus, DateTime at, decimal revenue, string no)
                {
                    Guid o = Guid.NewGuid(), l = Guid.NewGuid();
                    db.Order.Add(new Order { Id = o, OrderNumber = no, CustomerId = cus, OrderDate = at.AddDays(-1), MealDate = at, DeliveryDate = at, Status = "Reconciled", TotalQuantity = 10, TotalAmount = revenue });
                    db.OrderLine.Add(new OrderLine { Id = l, OrderId = o, MealType = "TRUA", Quantity = 10, LineAmount = revenue });
                    db.MealCost.Add(new MealCost { Id = Guid.NewGuid(), OrderId = o, OrderLineId = l, DishId = dish, MealQty = 10, AcceptedMealQuantity = 10, TotalActualCost = revenue / 2, Revenue = revenue, CalculatedAt = at });
                }
                Meal(a, day, 3_000_000, "DH-R2-A5");
                Meal(a, day.AddMonths(-1), 2_000_000, "DH-R2-A4");
                Meal(b, day, 1_000_000, "DH-R2-B5");
                Meal(b, day.AddMonths(-2), 9_000_000, "DH-R2-B3");
                return Task.CompletedTask;
            });
            using var admin = factory.CreateAuthorizedClient();
            var pl = (await admin.GetResultAsync("/api/Dashboard/GetPl?month=2039-05")).Ok();
            var rows = pl.GetProperty("listRevenue").EnumerateArray().ToDictionary(r => r.GetProperty("customerName").GetString()!, r => r);
            rows.Should().HaveCount(2, "chỉ khách có doanh thu tháng đang xem");
            rows["Khách R2 A"].GetProperty("total").GetDecimal().Should().Be(3_000_000m, "doanh thu tháng không lẫn tháng trước");
            rows["Khách R2 A"].GetProperty("prev").GetDecimal().Should().Be(2_000_000m);
            rows["Khách R2 B"].GetProperty("prev").GetDecimal().Should().Be(0m, "tháng trước không có (tháng 03 không tính)");
            pl.GetProperty("revenueByMeal").GetProperty("TRUA").GetDecimal().Should().Be(4_000_000m);
        }
    }
}

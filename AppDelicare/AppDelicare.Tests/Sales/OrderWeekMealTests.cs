using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Sales
{
    /// <summary>
    /// DKT-3.1b (D-211 l, m, o): Đăng ký suất tuần theo BỮA – sửa đúng ô bữa × ngày (không chia tổng ngày cho các bữa), thành tiền theo giá từng bữa,
    /// khách nhắn Zalo cho điểm nhiều bữa → không tự chia (Khách sửa số), đơn phát sinh không đè số đăng ký và báo riêng.
    /// </summary>
    public class OrderWeekMealTests
    {
        private static readonly DateTime Monday = new(2027, 1, 4), Tue = new(2027, 1, 5), Wed = new(2027, 1, 6);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private static JsonElement Point(JsonElement ov) => ov.GetProperty("listCustomer")[0].GetProperty("listPoint")[0];

        private static decimal? MealQty(JsonElement point, string mealType, int day)
        {
            var row = point.GetProperty("listMealRow").EnumerateArray().Single(r => r.GetProperty("mealType").GetString() == mealType);
            var q = row.GetProperty("listCell")[day].GetProperty("quantity");
            return q.ValueKind == JsonValueKind.Null ? null : q.GetDecimal();
        }

        [Fact]
        public async Task Week_cells_are_per_meal_with_own_price_multi_meal_totals_are_not_split_and_extra_orders_stay_separate()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = new DateTime(2026, 12, 28, 9, 0, 0);
            Guid customer = Guid.NewGuid(), loc = Guid.NewGuid(), contract = Guid.NewGuid(), sang = Guid.NewGuid(), trua = Guid.NewGuid(), shS = Guid.NewGuid(), shT = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Shift.Add(new Shift { Id = shS, Code = "DKT3S", Name = "Ca sáng DKT3" });
                db.Shift.Add(new Shift { Id = shT, Code = "DKT3T", Name = "Ca trưa DKT3" });
                await Task.CompletedTask;
                db.Customer.Add(new Customer { Id = customer, Code = "DKT3M", Name = "Khách hai bữa", CIF = "DKT3M", CustomerType = "BUSINESS", DisplayName = "Khách hai bữa", Status = "Active" });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = loc, CustomerId = customer, Code = "DKT3M-1", Name = "Xưởng 1" });
                db.Contract.Add(new Contract { Id = contract, CustomerId = customer, ContractNumber = "HD-DKT3M", Status = "Active", EffectiveFrom = new DateTime(2026, 1, 1) });
                db.ContractMeal.Add(new ContractMeal { Id = sang, ContractId = contract, MealType = "SANG", MealName = "Suất sáng", UnitPrice = 30000 });
                db.ContractMeal.Add(new ContractMeal { Id = trua, ContractId = contract, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
            });
            using var c = f.CreateAuthorizedClient();
            string ovUrl = $"/api/Order/GetWeekOverview?WeekStart={Monday:yyyy-MM-dd}";

            // Nhập theo bữa: T3 sáng 50, trưa 100; T4 sáng 10, trưa 20.
            (await PostJson(c, "/api/Order/SaveWeek", new
            {
                customerId = customer, deliveryLocationId = loc, weekStart = Monday,
                listCell = new[]
                {
                    new { mealDate = Tue, contractMealId = sang, shiftId = shS, quantity = 50m }, new { mealDate = Tue, contractMealId = trua, shiftId = shT, quantity = 100m },
                    new { mealDate = Wed, contractMealId = sang, shiftId = shS, quantity = 10m }, new { mealDate = Wed, contractMealId = trua, shiftId = shT, quantity = 20m },
                },
            })).Ok();
            var p = Point((await c.GetResultAsync(ovUrl)).Ok());
            p.GetProperty("listMealRow").GetArrayLength().Should().Be(2, "mỗi bữa một hàng");
            p.GetProperty("listMealRow")[0].GetProperty("mealType").GetString().Should().Be("SANG");
            p.GetProperty("listMealRow")[0].GetProperty("unitPrice").GetDecimal().Should().Be(30000);
            MealQty(p, "SANG", 1).Should().Be(50);
            MealQty(p, "TRUA", 1).Should().Be(100);
            p.GetProperty("amount").GetDecimal().Should().Be(60m * 30000 + 120m * 40000, "thành tiền = Σ số × đơn giá bữa");

            // Sửa đúng ô trưa T3 = 120 → sáng T3 giữ 50 (không chia lại theo tỉ lệ).
            (await PostJson(c, "/api/Order/SaveWeek", new { customerId = customer, deliveryLocationId = loc, weekStart = Monday, listMealTotal = new[] { new { mealDate = Tue, contractMealId = trua, shiftId = shT, quantity = 120m } } })).Ok();
            p = Point((await c.GetResultAsync(ovUrl)).Ok());
            MealQty(p, "SANG", 1).Should().Be(50);
            MealQty(p, "TRUA", 1).Should().Be(120);
            p.GetProperty("listCell")[1].GetProperty("quantity").GetDecimal().Should().Be(170);

            // Số tổng ngày cho điểm nhiều bữa → không chia.
            (await PostJson(c, "/api/Order/SaveWeekTotals", new { customerId = customer, deliveryLocationId = loc, weekStart = Monday, listDay = new[] { new { mealDate = Tue, quantity = 300 } } })).Fail("nhiều bữa");
            MealQty(Point((await c.GetResultAsync(ovUrl)).Ok()), "TRUA", 1).Should().Be(120);

            // Khách nhắn Zalo "SỬA T3 3000" cho điểm nhiều bữa → không ghi số, chuyển "Khách sửa số" cho KD.
            await f.SeedAsync(db => { OrderWeekLog.Record(db, loc, Monday, OrderWeekLog.Sent, OrderWeekLog.ChannelZalo, f.Clock.FixedNow!.Value, InMemoryApiFactory.UserId); return Task.CompletedTask; });
            using (var scope = f.Services.CreateScope())
            {
                var reply = await scope.ServiceProvider.GetRequiredService<IOrderService>().ReplyWeek(customer, InMemoryApiFactory.UserId, "SUA T3 3000");
                reply.Should().Contain("nhiều bữa");
            }
            p = Point((await c.GetResultAsync(ovUrl)).Ok());
            MealQty(p, "SANG", 1).Should().Be(50);
            MealQty(p, "TRUA", 1).Should().Be(120);
            p.GetProperty("confirmState").GetString().Should().Be("EDIT", "KD nhập theo bữa – thẻ việc Khách sửa số");

            // Đơn phát sinh T4 (tạo sau đơn tuần) → ô tuần vẫn là số đăng ký, phát sinh báo riêng; sửa ô tuần không đụng đơn phát sinh.
            (await PostJson(c, "/api/Order/CreateExtra", new { customerId = customer, deliveryLocationId = loc, mealDate = Wed, reason = "EVENT", listLine = new[] { new { contractMealId = trua, shiftId = (Guid?)shT, menuOptionNo = (int?)1, quantity = 7m } } })).Ok();
            var ov = (await c.GetResultAsync(ovUrl)).Ok();
            p = Point(ov);
            p.GetProperty("listCell")[2].GetProperty("quantity").GetDecimal().Should().Be(30, "đơn phát sinh không đè số đăng ký");
            p.GetProperty("listCell")[2].GetProperty("extraQuantity").GetDecimal().Should().Be(7);
            p.GetProperty("extraTotal").GetDecimal().Should().Be(7);
            ov.GetProperty("extraTotal").GetDecimal().Should().Be(7);
            var week = (await c.GetResultAsync($"/api/Order/GetWeek?CustomerId={customer}&DeliveryLocationId={loc}&WeekStart={Monday:yyyy-MM-dd}")).Ok();
            week.GetProperty("listDay")[2].GetProperty("totalQuantity").GetDecimal().Should().Be(30);
            week.GetProperty("listDay")[2].GetProperty("extraQuantity").GetDecimal().Should().Be(7);
            (await PostJson(c, "/api/Order/SaveWeek", new { customerId = customer, deliveryLocationId = loc, weekStart = Monday, listMealTotal = new[] { new { mealDate = Wed, contractMealId = trua, shiftId = shT, quantity = 25m } } })).Ok();
            var wedOrders = await f.QueryAsync(db => db.Order.Where(o => o.CustomerId == customer && o.MealDate == Wed && !o.IsDeleted).Select(o => new { o.ExtraReasonCode, o.TotalQuantity }).ToListAsync());
            wedOrders.Should().HaveCount(2);
            wedOrders.Single(o => o.ExtraReasonCode != null).TotalQuantity.Should().Be(7, "đơn phát sinh giữ nguyên");
            wedOrders.Single(o => o.ExtraReasonCode == null).TotalQuantity.Should().Be(35);

            // Ô ngày quá giờ chốt (20:00 hôm trước) → khóa trên màn tuần, sửa ở Đơn hàng theo ngày.
            f.Clock.FixedNow = new DateTime(2027, 1, 4, 21, 0, 0);
            p = Point((await c.GetResultAsync(ovUrl)).Ok());
            var truaRow = p.GetProperty("listMealRow").EnumerateArray().Single(r => r.GetProperty("mealType").GetString() == "TRUA");
            truaRow.GetProperty("listCell")[1].GetProperty("locked").GetBoolean().Should().BeTrue();
            truaRow.GetProperty("listCell")[1].GetProperty("lockReason").GetString().Should().Contain("Đơn hàng theo ngày");
            truaRow.GetProperty("listCell")[2].GetProperty("locked").GetBoolean().Should().BeFalse();
            (await PostJson(c, "/api/Order/SaveWeek", new { customerId = customer, deliveryLocationId = loc, weekStart = Monday, listMealTotal = new[] { new { mealDate = Tue, contractMealId = trua, shiftId = shT, quantity = 90m } } })).Fail("Không sửa được");
        }
    }
}

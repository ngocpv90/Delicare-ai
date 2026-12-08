using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Jobs;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Sales
{
    /// <summary>
    /// KD-1.4 (D-165 i, ①②): mốc chốt lịch tuần Thứ 6 20:00 (BusinessRules:Order:WeeklyLockTime) – job ghi nhận một lần, nhãn "Đã chốt tuần",
    /// KHÔNG khóa sửa (sau mốc vẫn sửa theo giờ chốt từng ngày); ô đã chốt có yêu cầu sửa sau chốt đang chờ → số đề nghị + hạn duyệt.
    /// </summary>
    public class OrderWeekLockTests
    {
        private static readonly DateTime Monday = new(2026, 12, 14), Friday = new(2026, 12, 11);

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private static async Task<string?> RunJobAsync(InMemoryApiFactory f, DateTime now)
        {
            using var scope = f.Services.CreateScope();
            var job = scope.ServiceProvider.GetServices<IScheduledJob>().Single(j => j.Code == "OrderWeekClose");
            using (scope.ServiceProvider.GetRequiredService<AppDelicare.Data.Share.ICurrentActor>().BeginScope(AppDelicare.Data.Share.ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
            {
                return (await job.RunAsync(now, CancellationToken.None)).Message;
            }
        }

        [Fact]
        public async Task Week_lock_is_a_label_job_records_once_edit_still_follows_daily_cutoff_and_pending_change_is_shown()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Friday.AddHours(19);
            Guid customer = Guid.NewGuid(), loc = Guid.NewGuid(), contract = Guid.NewGuid(), trua = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                if (!await db.Shift.AnyAsync(x => x.Code == "TRUA"))
                {
                    db.Shift.Add(new Shift { Id = Guid.NewGuid(), Code = "TRUA", Name = "Ca TRUA" });
                }
                db.Customer.Add(new Customer { Id = customer, Code = "KD14", Name = "Khách KD14", CIF = "KD14", CustomerType = "BUSINESS", DisplayName = "KD14", Status = "Active" });
                db.CustomerDeliveryLocation.Add(new CustomerDeliveryLocation { Id = loc, CustomerId = customer, Code = "KD14-A", Name = "Nhà máy A" });
                db.Contract.Add(new Contract { Id = contract, CustomerId = customer, ContractNumber = "HD-KD14", Status = "Active", EffectiveFrom = new DateTime(2026, 1, 1) });
                db.ContractMeal.Add(new ContractMeal { Id = trua, ContractId = contract, MealType = "TRUA", MealName = "Suất trưa", UnitPrice = 40000 });
            });
            using var c = f.CreateAuthorizedClient();
            object Save(decimal qty) => new { customerId = customer, deliveryLocationId = loc, weekStart = Monday, confirm = true, listCell = new[] { new { mealDate = Monday, contractMealId = trua, quantity = qty } } };

            // Trước mốc: có mốc, chưa chốt tuần.
            (await PostJson(c, "/api/Order/SaveWeek", Save(100))).Ok();
            var ov = (await c.GetResultAsync($"/api/Order/GetWeekOverview?WeekStart={Monday:yyyy-MM-dd}")).Ok();
            ov.GetProperty("weekLockAt").GetDateTime().Should().Be(Friday.AddHours(20));
            ov.GetProperty("weekLocked").GetBoolean().Should().BeFalse();
            (await RunJobAsync(f, Friday.AddHours(19))).Should().Contain("Chưa tới mốc");
            (await RunJobAsync(f, Friday.AddDays(-1).AddHours(20))).Should().Contain("Không phải ngày chốt");

            // 20:00 Thứ 6: job ghi nhận một lần (chạy lại không ghi thêm).
            f.Clock.FixedNow = Friday.AddHours(20);
            (await RunJobAsync(f, Friday.AddHours(20))).Should().Contain("Chốt lịch tuần 14/12").And.Contain("1/1 điểm giao có số");
            (await RunJobAsync(f, Friday.AddHours(20).AddMinutes(5))).Should().Contain("đã ghi nhận");
            (await f.QueryAsync(db => db.IntegrationLog.CountAsync(l => l.OperationCode == OrderService.WeekClosedOperation))).Should().Be(1);

            // Thứ 7: nhãn Đã chốt tuần nhưng vẫn sửa được (giờ chốt ngày T2 = 20:00 CN).
            f.Clock.FixedNow = Friday.AddDays(1).AddHours(10);
            ov = (await c.GetResultAsync($"/api/Order/GetWeekOverview?WeekStart={Monday:yyyy-MM-dd}")).Ok();
            ov.GetProperty("weekLocked").GetBoolean().Should().BeTrue();
            (await PostJson(c, "/api/Order/SaveWeek", Save(120))).Ok();
            var week = (await c.GetResultAsync($"/api/Order/GetWeek?CustomerId={customer}&DeliveryLocationId={loc}&WeekStart={Monday:yyyy-MM-dd}")).Ok();
            week.GetProperty("weekLocked").GetBoolean().Should().BeTrue();
            week.GetProperty("listDay")[0].GetProperty("locked").GetBoolean().Should().BeFalse("chốt tuần không khóa sửa");
            week.GetProperty("listDay")[0].GetProperty("totalQuantity").GetDecimal().Should().Be(120);

            // Sau giờ chốt ngày T2 (CN 21:00): yêu cầu sửa sau chốt đang chờ → ô hiện số đề nghị + hạn 00:00 T2.
            f.Clock.FixedNow = Monday.AddHours(-3);
            Guid order = await f.QueryAsync(db => db.Order.Where(o => o.CustomerId == customer && o.MealDate == Monday).Select(o => o.Id).SingleAsync());
            Guid line = await f.QueryAsync(db => db.OrderLine.Where(l => l.OrderId == order && !l.IsDeleted).Select(l => l.Id).SingleAsync());
            (await PostJson(c, "/api/Order/RequestChange", new { id = order, reasonCode = "KHACH_BAO_MUON", listLine = new[] { new { id = line, quantity = 150m } } })).Ok();
            ov = (await c.GetResultAsync($"/api/Order/GetWeekOverview?WeekStart={Monday:yyyy-MM-dd}")).Ok();
            var cell = ov.GetProperty("listCustomer")[0].GetProperty("listPoint")[0].GetProperty("listCell")[0];
            cell.GetProperty("quantity").GetDecimal().Should().Be(120);
            cell.GetProperty("pendingQuantity").GetDecimal().Should().Be(150);
            cell.GetProperty("pendingDueAt").GetDateTime().Should().Be(Monday);
            cell.GetProperty("pendingRequestNo").GetString().Should().StartWith("XN-");
            ov.GetProperty("listCustomer")[0].GetProperty("listPoint")[0].GetProperty("listCell")[1].GetProperty("pendingQuantity").ValueKind.Should().Be(JsonValueKind.Null);
            week = (await c.GetResultAsync($"/api/Order/GetWeek?CustomerId={customer}&DeliveryLocationId={loc}&WeekStart={Monday:yyyy-MM-dd}")).Ok();
            week.GetProperty("listDay")[0].GetProperty("pendingQuantity").GetDecimal().Should().Be(150);
        }
    }
}

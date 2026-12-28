using AppDelicare.Model.Entity;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Menu
{
    /// <summary>
    /// YCD-2 (bước 3 Kế hoạch tuần, 136 khách): giá cả tuần đọc một lần (<c>ResolveDays</c>) phải trùng giá tra từng ngày (<c>Resolve</c>).
    /// Số tính tay (tuần 2035-01-01 → 07): hợp đồng 1 có giá chung 25.000 cả tuần + giá Trưa 30.000 từ thứ 4 → T2, T3 = 25.000, T4 → CN = 30.000;
    /// khách 2 không có giá theo hợp đồng, giá cũ theo khách 28.000 tới thứ 5 → T2 – T5 = 28.000, T6 – CN = giá bữa của hợp đồng 26.000;
    /// khách 3 không có giá nào → null (màn dùng giá bữa của hợp đồng).
    /// </summary>
    public class PriceResolveDaysTests
    {
        private static readonly DateTime Monday = new(2035, 1, 1);

        [Fact]
        public async Task Week_prices_read_once_match_day_by_day_resolve()
        {
            using var f = new InMemoryApiFactory();
            Guid c1 = Guid.NewGuid(), c2 = Guid.NewGuid(), c3 = Guid.NewGuid(), k1 = Guid.NewGuid(), k2 = Guid.NewGuid(), k3 = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                foreach (var (c, k) in new[] { (c1, k1), (c2, k2), (c3, k3) })
                {
                    db.Contract.Add(new Contract { Id = k, CustomerId = c, ContractNumber = "HD-PRD-" + k.ToString()[..4], Status = "Active", EffectiveFrom = new DateTime(2034, 1, 1) });
                }
                db.PricePolicy.Add(new PricePolicy { Id = Guid.NewGuid(), CustomerId = c1, ContractId = k1, MealType = null, UnitPrice = 25000, EffectiveFrom = new DateTime(2034, 1, 1), Status = "Active", Code = "GIA-1" });
                db.PricePolicy.Add(new PricePolicy { Id = Guid.NewGuid(), CustomerId = c1, ContractId = k1, MealType = "TRUA", UnitPrice = 30000, EffectiveFrom = Monday.AddDays(2), Status = "Active", Code = "GIA-2" });
                db.PricePolicy.Add(new PricePolicy { Id = Guid.NewGuid(), CustomerId = c1, ContractId = k1, MealType = "TRUA", UnitPrice = 99000, EffectiveFrom = new DateTime(2034, 1, 1), Status = "Inactive", Code = "GIA-NGUNG" });
                db.PricePolicy.Add(new PricePolicy { Id = Guid.NewGuid(), CustomerId = c2, ContractId = null, MealType = "TRUA", UnitPrice = 28000, EffectiveFrom = new DateTime(2034, 1, 1), EffectiveTo = Monday.AddDays(3), Status = "Active", Code = "GIA-3" });
                db.ContractMeal.Add(new ContractMeal { Id = Guid.NewGuid(), ContractId = k2, MealType = "TRUA", UnitPrice = 26000, Status = "Active" });
                return Task.CompletedTask;
            });
            using var scope = f.Services.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<IPricePolicyService>();
            var days = Enumerable.Range(0, 7).Select(i => Monday.AddDays(i)).ToList();
            var expected = new Dictionary<Guid, decimal?[]>
            {
                [c1] = [25000, 25000, 30000, 30000, 30000, 30000, 30000],
                [c2] = [28000, 28000, 28000, 28000, 26000, 26000, 26000],
                [c3] = [null, null, null, null, null, null, null],
            };
            foreach (var (c, k) in new[] { (c1, k1), (c2, k2), (c3, k3) })
            {
                var week = await svc.ResolveDays(c, k, "TRUA", days);
                for (int i = 0; i < 7; i++)
                {
                    var one = await svc.Resolve(new PriceResolveRequest { CustomerId = c, ContractId = k, MealType = "TRUA", Date = days[i] });
                    decimal? byDay = one.ResponseCode == 200 ? one.Data?.UnitPrice : null;
                    week[days[i]].Should().Be(byDay, $"khách {c} ngày {days[i]:dd/MM} – trùng Resolve");
                    week[days[i]].Should().Be(expected[c][i], $"số tính tay ngày {days[i]:dd/MM}");
                }
            }
        }
    }
}

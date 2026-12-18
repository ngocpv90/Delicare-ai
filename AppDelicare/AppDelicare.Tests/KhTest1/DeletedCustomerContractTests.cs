using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.KhTest1
{
    /// <summary>KH-TEST-1.2 (D-199 – T7): hợp đồng của khách đã xóa – máy chủ trả danh sách khách đã xóa còn hợp đồng (màn Hợp đồng ẩn mặc định, có ô hiện).</summary>
    public class DeletedCustomerContractTests : IClassFixture<InMemoryApiFactory>
    {
        private readonly InMemoryApiFactory _factory;

        public DeletedCustomerContractTests(InMemoryApiFactory factory) => _factory = factory;

        [Fact]
        public async Task Deleted_customers_with_live_contracts_are_listed()
        {
            Guid live = Guid.NewGuid(), gone = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.Customer.Add(new Customer { Id = live, Code = "[DEMO]-KHD-1", CIF = "[DEMO]-KHD-1", Name = "[DEMO] Khách còn", DisplayName = "[DEMO] Khách còn", CustomerType = "BUSINESS", Status = "Active" });
                db.Customer.Add(new Customer { Id = gone, Code = "[DEMO]-KHD-2", CIF = "[DEMO]-KHD-2", Name = "[DEMO] Khách đã xóa", DisplayName = "[DEMO] Khách đã xóa", CustomerType = "BUSINESS", Status = "Inactive", IsDeleted = true });
                foreach (var (cus, no, del) in new[] { (live, "[DEMO]-HDD-1", false), (gone, "[DEMO]-HDD-2", false), (gone, "[DEMO]-HDD-3", false), (gone, "[DEMO]-HDD-4", true) })
                {
                    db.Contract.Add(new Contract { Id = Guid.NewGuid(), CustomerId = cus, ContractNumber = no, ContractNo = no, Name = no, Status = "Active", EffectiveFrom = new DateTime(2026, 1, 1), IsDeleted = del });
                }
                return Task.CompletedTask;
            });
            using var c = _factory.CreateAuthorizedClient();
            var r = await c.GetResultAsync("/api/Contract/GetDeletedCustomers");
            var rows = r.ListData.EnumerateArray().ToList();
            rows.Should().ContainSingle(x => x.GetProperty("customerId").GetGuid() == gone);
            rows.Single(x => x.GetProperty("customerId").GetGuid() == gone).GetProperty("contractCount").GetInt32().Should().Be(2, "hợp đồng đã xóa không tính");
            rows.Should().NotContain(x => x.GetProperty("customerId").GetGuid() == live);
        }
    }
}

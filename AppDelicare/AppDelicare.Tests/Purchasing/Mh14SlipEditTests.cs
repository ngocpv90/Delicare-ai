using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// MH-1.4 (D-217 d, e): trang Lập phiếu mua một bảng – lập tay bắt buộc lý do (CEO đọc), dòng "+ Thêm nguyên liệu" (GetSlipRows),
    /// phiếu trống ban đầu cho lập tay (Scope NONE), nguồn lập ghi trong ghi chú phiếu.
    /// </summary>
    public class Mh14SlipEditTests : IClassFixture<InMemoryApiFactory>
    {
        private static readonly DateTime Today = new(2027, 3, 1);
        private static readonly DateTime Need = Today.AddDays(3);
        private readonly InMemoryApiFactory _factory;

        public Mh14SlipEditTests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = Today.AddHours(10);
        }

        private async Task<(Guid Ing, Guid Kg, Guid Sup, Guid NoPrice)> SeedAsync()
        {
            string code = "M14" + Guid.NewGuid().ToString("N")[..5];
            Guid ing = Guid.NewGuid(), kg = Guid.NewGuid(), sup = Guid.NewGuid(), noPrice = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-" + code, Name = "kg" });
                db.Ingredient.AddRange(new Ingredient { Id = ing, Code = "NL-" + code, Name = "Cải " + code, BaseUnitId = kg }, new Ingredient { Id = noPrice, Code = "NP-" + code, Name = "Nấm " + code, BaseUnitId = kg });
                db.Supplier.Add(new Supplier { Id = sup, Code = "N-" + code, Name = "NCC " + code, Status = "Active" });
                db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = sup, IngredientId = ing, IsPreferred = true, UnitPrice = 25000, PurchaseUomId = kg, EffectiveFrom = Today.AddDays(-30), Status = "Active" });
                return Task.CompletedTask;
            });
            return (ing, kg, sup, noPrice);
        }

        [Fact]
        public async Task Add_ingredient_rows_list_only_priced_ingredients_and_fill_supplier_per_day()
        {
            var s = await SeedAsync();
            using var c = _factory.CreateAuthorizedClient();
            var list = (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchasePlan/GetSlipRows", new { listIngredientId = Array.Empty<Guid>() }))).Ok();
            var ids = list.GetProperty("listIngredient").EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).ToList();
            ids.Should().Contain(s.Ing).And.NotContain(s.NoPrice, "chưa có giá NCC thì không thêm được vào phiếu");

            var rows = (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchasePlan/GetSlipRows", new { listIngredientId = new[] { s.Ing }, listDay = new[] { Need, Need.AddDays(1), Today }, pickSeed = 5 }))).Ok()
                .GetProperty("listLine").EnumerateArray().ToList();
            rows.Should().HaveCount(2, "hôm nay / ngày đã qua không lập phiếu");
            rows.Should().OnlyContain(r => r.GetProperty("supplierId").GetGuid() == s.Sup && r.GetProperty("unitPrice").GetDecimal() == 25000m && r.GetProperty("quantity").GetDecimal() == 0m);
            rows[0].GetProperty("pickBasisText").GetString().Should().Be("Chỉ có 1 NCC đủ điều kiện");
        }

        [Fact]
        public async Task Hand_slip_requires_reason_and_keeps_source_and_reason_for_ceo()
        {
            var s = await SeedAsync();
            using var c = _factory.CreateAuthorizedClient();
            var draft = (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchasePlan/GetSlipDraft", new { scope = "NONE" }))).Ok();
            draft.GetProperty("listLine").GetArrayLength().Should().Be(0, "lập tay bắt đầu bằng bảng trống");
            draft.GetProperty("pickSeed").GetInt32().Should().BePositive();
            draft.TryGetProperty("listCountUnitId", out _).Should().BeTrue();

            object Body(string? reason) => new
            {
                source = "HAND", reason, pickSeed = 9,
                listLine = new[] { new { ingredientId = s.Ing, requiredDate = Need.ToString("yyyy-MM-dd"), quantity = 12.5m, unitId = s.Kg, supplierId = s.Sup } },
            };
            (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body("  ")))).Fail("lý do lập phiếu tay");
            var slip = (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body("Dự phòng Tết [DEMO]")))).Ok();
            slip.GetProperty("note").GetString().Should().StartWith("Phiếu mua (Lập tay)").And.Contain("Lý do lập tay: Dự phòng Tết [DEMO]");
        }
    }
}

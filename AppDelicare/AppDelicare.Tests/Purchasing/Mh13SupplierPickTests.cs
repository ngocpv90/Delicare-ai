using System.Net.Http.Json;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// MH-1.3 (D-217 f): điền NCC theo 5 bước – ① chỉ 1 NCC · ② theo NCC đang giao ngày đó · ③ chia tỷ lệ · ④ NCC chính · ⑤ ngẫu nhiên ("Hệ thống tự đề xuất").
    /// Ngẫu nhiên: cùng hạt giống → cùng NCC (tải lại / sửa số không đổi); nhiều lần mở phiếu → NCC nào đạt chuẩn cũng có cơ hội.
    /// </summary>
    public class Mh13SupplierPickTests : IClassFixture<InMemoryApiFactory>
    {
        private static readonly DateTime Today = new(2027, 3, 1);
        private static readonly DateTime Need = Today.AddDays(3);
        private readonly InMemoryApiFactory _factory;

        public Mh13SupplierPickTests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = Today.AddHours(10);
        }

        private sealed record Sup(decimal Price, bool Preferred = false, int? Lead = null, decimal? Alloc = null);

        /// <summary>1 nguyên liệu (kg) + các NCC theo <paramref name="sups"/>; trả (nguyên liệu, kg, mã NCC theo thứ tự).</summary>
        private async Task<(Guid Ing, Guid Kg, Guid[] Sups)> SeedAsync(params Sup[] sups)
        {
            string code = "M13" + Guid.NewGuid().ToString("N")[..5];
            Guid ing = Guid.NewGuid(), kg = Guid.NewGuid();
            var ids = sups.Select(_ => Guid.NewGuid()).ToArray();
            await _factory.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-" + code, Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "NL-" + code, Name = "Rau " + code, BaseUnitId = kg });
                for (int i = 0; i < sups.Length; i++)
                {
                    db.Supplier.Add(new Supplier { Id = ids[i], Code = $"N{i}-{code}", Name = $"NCC {(char)('A' + i)} {code}", Status = "Active" });
                    db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = ids[i], IngredientId = ing, IsPreferred = sups[i].Preferred, UnitPrice = sups[i].Price,
                        PurchaseUomId = kg, LeadTimeDays = sups[i].Lead, AllocationPct = sups[i].Alloc, EffectiveFrom = Today.AddDays(-30), Status = "Active" });
                }
                return Task.CompletedTask;
            });
            return (ing, kg, ids);
        }

        private async Task<SupplierPickLineModel> PickAsync(Guid ing, Guid kg, int seed = 0)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            var uom = scope.ServiceProvider.GetRequiredService<IUomConversionService>();
            var key = Guid.NewGuid();
            var r = await SupplierPick.SuggestAsync(db, uom, new BusinessRulesOptions(), Today, [new SupplierPick.Need(key, ing, 10m, kg, Need)], 15m, seed);
            return r[key];
        }

        [Fact]
        public async Task Step1_only_one_supplier_that_can_deliver_is_filled()
        {
            var s = await SeedAsync(new Sup(100), new Sup(80, Lead: 10));
            var p = await PickAsync(s.Ing, s.Kg);
            p.SupplierId.Should().Be(s.Sups[0], "NCC rẻ hơn không giao kịp (cần 10 ngày)");
            p.PickBasis.Should().Be("ONLY");
            p.PickBasisText.Should().Be("Chỉ có 1 NCC đủ điều kiện");
        }

        [Fact]
        public async Task Step2_same_day_order_supplier_wins_over_preferred_and_split()
        {
            var s = await SeedAsync(new Sup(100, Preferred: true, Alloc: 50), new Sup(90, Alloc: 50), new Sup(130));
            string no = "DM-" + Guid.NewGuid().ToString("N")[..6];
            await _factory.SeedAsync(db =>
            {
                Guid po = Guid.NewGuid();
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, SupplierId = s.Sups[2], PurchaseOrderNumber = no, PONo = no, OrderDate = Today, ExpectedDeliveryDate = Need, Status = PurchaseOrderStatus.Sent });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = Guid.NewGuid(), PurchaseOrderId = po, IngredientId = s.Ing, Quantity = 5, UomId = s.Kg, UnitId = s.Kg, UnitPrice = 130 });
                return Task.CompletedTask;
            });
            var p = await PickAsync(s.Ing, s.Kg);
            p.SupplierId.Should().Be(s.Sups[2], "ngày giao đó đã có đơn cùng mặt hàng → theo NCC đang giao");
            p.PickBasis.Should().Be("SAME_DAY");
            p.PickBasisText.Should().Contain(Need.ToString("dd/MM")).And.Contain(no);
            p.ListSplit.Should().BeEmpty("② thắng ③ chia tỷ lệ");
            p.PriceOverCheapestPct.Should().Be(44.4m, "130 so NCC rẻ nhất 90");
        }

        [Fact]
        public async Task Step3_allocation_split_wins_over_preferred()
        {
            var s = await SeedAsync(new Sup(100, Preferred: true, Alloc: 60), new Sup(110, Alloc: 40), new Sup(90));
            var p = await PickAsync(s.Ing, s.Kg);
            p.PickBasis.Should().Be("SPLIT");
            p.PickBasisText.Should().Be("Chia theo tỷ lệ đã khai");
            p.ListSplit.Select(x => x.SupplierId).Should().BeEquivalentTo([s.Sups[0], s.Sups[1]]);
        }

        [Fact]
        public async Task Step4_preferred_supplier_is_filled_even_when_not_cheapest()
        {
            var s = await SeedAsync(new Sup(120, Preferred: true), new Sup(100), new Sup(105));
            var p = await PickAsync(s.Ing, s.Kg);
            p.SupplierId.Should().Be(s.Sups[0]);
            p.PickBasis.Should().Be("PREFERRED");
            p.PickBasisText.Should().Be("NCC chính");
            p.PriceOverCheapestPct.Should().Be(20m);
            p.PriceWarning.Should().BeNull("giá không tăng so lần trước");
        }

        [Fact]
        public async Task Step5_random_pick_is_fixed_per_seed_and_every_supplier_gets_a_chance()
        {
            var s = await SeedAsync(new Sup(100), new Sup(110), new Sup(120));
            var first = await PickAsync(s.Ing, s.Kg, 12345);
            first.PickBasis.Should().Be("AUTO");
            first.PickBasisText.Should().Be("Hệ thống tự đề xuất");
            for (int i = 0; i < 3; i++)
            {
                (await PickAsync(s.Ing, s.Kg, 12345)).SupplierId.Should().Be(first.SupplierId, "cùng một lần mở phiếu (cùng hạt giống) – tải lại / sửa số không đổi NCC");
            }
            if (first.SupplierId != s.Sups[0])
            {
                first.PriceOverCheapestPct.Should().BeGreaterThan(0, "có chênh giá so NCC rẻ nhất");
            }
            // Thống kê: 300 lần mở phiếu – NCC nào cũng được chọn khá đều (kỳ vọng 100 / NCC; chặn dưới 60).
            var count = new Dictionary<Guid, int>();
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            var uom = scope.ServiceProvider.GetRequiredService<IUomConversionService>();
            for (int seed = 1; seed <= 300; seed++)
            {
                var key = Guid.NewGuid();
                var r = (await SupplierPick.SuggestAsync(db, uom, new BusinessRulesOptions(), Today, [new SupplierPick.Need(key, s.Ing, 10m, s.Kg, Need)], 15m, seed))[key];
                count[r.SupplierId!.Value] = count.GetValueOrDefault(r.SupplierId.Value) + 1;
            }
            count.Keys.Should().BeEquivalentTo(s.Sups);
            count.Values.Should().OnlyContain(v => v >= 60, "mỗi NCC đạt chuẩn đều có cơ hội: " + string.Join(", ", count.Values));
        }

        [Fact]
        public async Task Slip_line_keeps_pick_basis_for_ceo_page_and_marks_buyer_choice()
        {
            var s = await SeedAsync(new Sup(100), new Sup(110), new Sup(120));
            var auto = await PickAsync(s.Ing, s.Kg, 777);
            Guid other = s.Sups.First(x => x != auto.SupplierId);
            using var c = _factory.CreateAuthorizedClient();
            async Task<string?> BasisAsync(Guid sup)
            {
                var r = await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", new
                {
                    note = "[DEMO] MH-1.3", pickSeed = 777,
                    listLine = new[] { new { ingredientId = s.Ing, requiredDate = Need.ToString("yyyy-MM-dd"), quantity = 10m, unitId = s.Kg, supplierId = sup } },
                }));
                var slip = r.Ok();
                return slip.Groups().Single(g => g.GetProperty("supplierId").GetGuid() == sup).GetProperty("listLine")[0].GetProperty("pickBasisText").GetString();
            }
            var mine = await BasisAsync(auto.SupplierId!.Value);
            mine.Should().StartWith("Hệ thống tự đề xuất", "NCC của dòng = NCC hệ thống điền sẵn (cùng hạt giống lần mở phiếu)");
            (await BasisAsync(other)).Should().StartWith("Người lập chọn");
        }
    }
}

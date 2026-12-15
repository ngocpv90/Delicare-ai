using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// PUR-MERGE-1 (D-152 a, b – GAP-PUR-11) theo luồng PM-1 (D-180): duyệt phiếu mua gộp vào đơn Đã duyệt chưa gửi cùng NCC + ngày giao; khác ngày giao → đơn khác;
    /// đơn đã gửi → "Đơn bổ sung" [BO_SUNG:…]; bỏ cấp Giám đốc (gộp ≥ 50 triệu vẫn Đã duyệt); dấu vết phiếu nguồn trên dòng đơn.
    /// </summary>
    public class PurchaseOrderMergeTests : IClassFixture<InMemoryApiFactory>
    {
        private static readonly DateTime Today = new(2027, 3, 1);
        private readonly InMemoryApiFactory _factory;

        public PurchaseOrderMergeTests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = Today.AddHours(9);
        }

        private sealed record Seed(Guid Kg, Guid Meat, Guid Veg, Guid Supplier);

        private async Task<Seed> SeedAsync(string code)
        {
            Guid kg = Guid.NewGuid(), meat = Guid.NewGuid(), veg = Guid.NewGuid(), s = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-" + code, Name = "kg" });
                db.Ingredient.AddRange(
                    new Ingredient { Id = meat, Code = "THIT-" + code, Name = "Thịt " + code, BaseUnitId = kg },
                    new Ingredient { Id = veg, Code = "RAU-" + code, Name = "Rau " + code, BaseUnitId = kg });
                db.Supplier.Add(new Supplier { Id = s, Code = "S-" + code, Name = "NCC " + code, Status = "Active" });
                db.SupplierMaterial.AddRange(
                    new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = s, IngredientId = meat, IsPreferred = true, UnitPrice = 100000, PurchaseUomId = kg, Status = "Active" },
                    new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = s, IngredientId = veg, IsPreferred = true, UnitPrice = 20000, PurchaseUomId = kg, Status = "Active" });
                return Task.CompletedTask;
            });
            return new Seed(kg, meat, veg, s);
        }

        /// <summary>PM-1 (D-180): lập phiếu mua 1 dòng / nguyên liệu rồi admin duyệt cả phiếu – trả Id phiếu (nguồn [PR:] trên dòng đơn).</summary>
        private async Task<Guid> SlipAsync(HttpClient c, Seed s, DateTime day, params (Guid Ingredient, decimal Qty)[] lines)
            => (await c.CreateApprovedSlipAsync(lines.Select(l => new PurchaseSlipTestHelpers.SlipLine(l.Ingredient, day, l.Qty, s.Kg, s.Supplier)).ToArray())).SlipId();

        private static System.Text.Json.JsonElement Ov(System.Text.Json.JsonElement x) => x.TryGetProperty("detail", out var d) ? d : x;

        private Task<List<PurchaseOrder>> PosAsync(Guid supplier)
            => _factory.QueryAsync(db => db.PurchaseOrder.AsNoTracking().Where(p => p.SupplierId == supplier && !p.IsDeleted).OrderBy(p => p.CreatedDate).ToListAsync());

        private Task<List<PurchaseOrderLine>> LinesAsync(Guid po)
            => _factory.QueryAsync(db => db.PurchaseOrderLine.AsNoTracking().Where(l => l.PurchaseOrderId == po && !l.IsDeleted).ToListAsync());

        [Fact]
        public async Task Gapcol1_slip_and_po_write_columns_not_note_tags()
        {
            // GAP-COL-1 (D-182 q): NCC / đơn giá / quyết định / loại dòng / loại đề nghị / nguồn dòng PO là cột thật – không ghi thẻ vào ghi chú.
            using var c = _factory.CreateAuthorizedClient();
            var s = await SeedAsync("PM9");
            DateTime day = Today.AddDays(2);
            var slip = await SlipAsync(c, s, day, (s.Meat, 10m));
            var pr = await _factory.QueryAsync(db => db.PurchaseRequest.AsNoTracking().SingleAsync(p => p.Id == slip));
            pr.RequestKind.Should().Be("SLIP");
            pr.Note.Should().NotContain("[PHIEU_MUA]");
            var line = await _factory.QueryAsync(db => db.PurchaseRequestLine.AsNoTracking().SingleAsync(l => l.PurchaseRequestId == slip));
            (line.SupplierId, line.UnitPrice, line.DecisionStatus, line.LineKind, line.Quantity).Should().Be((s.Supplier, 100_000m, "APPROVED", "INCREASE", 10m));
            line.DecidedDate.Should().NotBeNull();
            (line.Note ?? string.Empty).Should().NotContainAny("[NCC:", "[GIA:", "[DUYET]", "[TU_CHOI]");
            var po = (await PosAsync(s.Supplier)).Single();
            po.Note.Should().NotContainAny("[BO_SUNG:", "[BAO_GIAM]", "[TU_DUYET]");
            var poLine = (await LinesAsync(po.Id)).Single();
            poLine.PurchaseRequestId.Should().Be(slip);
            (poLine.Note ?? string.Empty).Should().NotContain("[PR:");
        }

        [Fact]
        public async Task Three_slips_same_supplier_same_day_make_one_po_with_traced_lines()
        {
            using var c = _factory.CreateAuthorizedClient();
            var s = await SeedAsync("PM1");
            DateTime day = Today.AddDays(2);
            var pr1 = await SlipAsync(c, s, day, (s.Meat, 10m));
            var pr2 = await SlipAsync(c, s, day, (s.Meat, 5m), (s.Veg, 10m));
            var pr3 = await SlipAsync(c, s, day, (s.Veg, 4m));

            var pos = await PosAsync(s.Supplier);
            pos.Should().ContainSingle("3 phiếu cùng NCC + ngày giao, đơn chưa gửi → 1 đơn");
            var po = pos[0];
            (po.Status, po.TotalAmount).Should().Be(("Approved", 1_780_000m), "15 kg thịt × 100k + 14 kg rau × 20k");
            po.Note.Should().Contain("Gộp thêm");
            var lines = await LinesAsync(po.Id);
            lines.Should().HaveCount(2, "1 đơn giữ 1 dòng / nguyên liệu (phiếu nhập đếm theo nguyên liệu)");
            var meat = lines.Single(l => l.IngredientId == s.Meat);
            meat.Quantity.Should().Be(15m);
            PurchaseOrderMerge.SourcesOf(meat, null).Should().BeEquivalentTo([pr1, pr2]);
            PurchaseOrderMerge.SourcesOf(lines.Single(l => l.IngredientId == s.Veg), null).Should().BeEquivalentTo([pr2, pr3]);

            // Chi tiết: đủ 3 phiếu nguồn, ghi chú dòng không lộ thẻ; chi tiết phiếu 3 thấy đơn gộp.
            var detail = Ov((await c.GetResultAsync($"/api/PurchaseOrder/GetOverview?id={po.Id}")).Ok());
            detail.GetProperty("listSourceRequestNumber").EnumerateArray().Select(x => x.GetString()).Should().HaveCount(3).And.OnlyContain(x => x!.StartsWith("PM-"));
            detail.GetProperty("listLine").EnumerateArray().Should().OnlyContain(l => l.GetProperty("note").ValueKind == System.Text.Json.JsonValueKind.Null || !l.GetProperty("note").GetString()!.Contains("[PR:"));
            var slip3 = (await c.GetResultAsync($"/api/PurchaseRequest/GetSlip?id={pr3}")).Ok();
            slip3.GetProperty("listGroup").EnumerateArray().Single().GetProperty("purchaseOrderNumber").GetString().Should().Be(po.PurchaseOrderNumber);
        }

        [Fact]
        public async Task Different_delivery_days_make_separate_pos()
        {
            using var c = _factory.CreateAuthorizedClient();
            var s = await SeedAsync("PM2");
            await SlipAsync(c, s, Today.AddDays(2), (s.Meat, 10m));
            await SlipAsync(c, s, Today.AddDays(3), (s.Meat, 10m));
            var pos = await PosAsync(s.Supplier);
            pos.Should().HaveCount(2);
            pos.Select(p => PurchaseOrderMerge.DeliveryDay(p)).Should().BeEquivalentTo(new DateTime?[] { Today.AddDays(2), Today.AddDays(3) });
            pos.Should().OnlyContain(p => p.Note != null && !p.Note.Contains("Gộp thêm"));
        }

        [Fact]
        public async Task Po_already_sent_makes_supplement_order()
        {
            using var c = _factory.CreateAuthorizedClient();
            var s = await SeedAsync("PM3");
            DateTime day = Today.AddDays(2);
            await SlipAsync(c, s, day, (s.Meat, 10m));
            var first = (await PosAsync(s.Supplier)).Single();
            (await c.PostFormAsync("/api/PurchaseOrder/MarkSent", ("Id", first.Id), ("Channel", "ZALO"))).Ok();

            // Phiếu bù sau khi đơn gốc đã gửi → đơn bổ sung gửi riêng.
            await SlipAsync(c, s, day, (s.Meat, 3m));
            var pos = await PosAsync(s.Supplier);
            pos.Should().HaveCount(2);
            var sup = pos.Single(p => p.Id != first.Id);
            sup.SupplementOfId.Should().Be(first.Id, "GAP-COL-1: đơn gốc ở cột SupplementOfId");
            sup.Note.Should().NotContain("[BO_SUNG:");
            sup.TotalAmount.Should().Be(300_000m);
            (await LinesAsync(first.Id)).Single().Quantity.Should().Be(10m, "đơn đã gửi không bị sửa");
            var detail = Ov((await c.GetResultAsync($"/api/PurchaseOrder/GetOverview?id={sup.Id}")).Ok());
            detail.GetProperty("supplementOf").GetString().Should().Be(first.PurchaseOrderNumber);

            // Đơn bổ sung chưa gửi → phiếu sau cùng ngày gộp vào đơn bổ sung, không lập đơn thứ 3.
            await SlipAsync(c, s, day, (s.Veg, 5m));
            (await PosAsync(s.Supplier)).Should().HaveCount(2);
            (await LinesAsync(sup.Id)).Should().HaveCount(2);
        }

        [Fact]
        public async Task Merge_above_old_director_threshold_stays_approved()
        {
            // PM-1 (D-180 f): bỏ cấp Giám đốc cho đơn ≥ 50 triệu – người duyệt phiếu đã xem tổng tiền phiếu; gộp không đưa đơn về Nháp.
            using var c = _factory.CreateAuthorizedClient();
            var s = await SeedAsync("PM4");
            DateTime day = Today.AddDays(2);
            await SlipAsync(c, s, day, (s.Meat, 300m));
            await SlipAsync(c, s, day, (s.Meat, 300m));
            var po = (await PosAsync(s.Supplier)).Should().ContainSingle().Subject;
            (po.Status, po.TotalAmount).Should().Be(("Approved", 60_000_000m));
        }

        [Fact]
        public void Note_tags_round_trip()
        {
            Guid a = Guid.NewGuid(), b = Guid.NewGuid();
            string n = PurchaseOrderMerge.WithSource(PurchaseOrderMerge.WithSource("Chia NCC 60%", a), b);
            PurchaseOrderMerge.Sources(n).Should().Equal(a, b);
            PurchaseOrderMerge.WithSource(n, a).Should().Be(n, "không ghi trùng thẻ");
            PurchaseOrderMerge.Clean(n).Should().Be("Chia NCC 60%");
            PurchaseOrderMerge.KeepSources(n, "ghi chú mới").Should().Be($"ghi chú mới [PR:{a}] [PR:{b}]");
            PurchaseOrderMerge.SourcesOf(null, null, a).Should().Equal(a);
            // GAP-COL-1: nguồn chính ở cột, nguồn thứ 2 trở đi là thẻ phụ.
            var line = new PurchaseOrderLine();
            PurchaseOrderMerge.AddSource(line, a);
            PurchaseOrderMerge.AddSource(line, a);
            PurchaseOrderMerge.AddSource(line, b);
            (line.PurchaseRequestId, line.Note).Should().Be((a, $"[PR:{b}]"));
            PurchaseOrderMerge.SourcesOf(line, Guid.NewGuid()).Should().Equal(a, b);
            PurchaseOrderMerge.IsSupplement(new PurchaseOrder { SupplementOfId = a }).Should().BeTrue();
            PurchaseOrderMerge.CleanHeaderNote("[BO_SUNG:PO-1] Đơn bổ sung cho PO-1").Should().Be("Đơn bổ sung cho PO-1");
        }
    }
}

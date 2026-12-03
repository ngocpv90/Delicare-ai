using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// PUR-MERGE-1 (D-152 a, b – GAP-PUR-11): lập PO gộp theo NCC + ngày giao vào PO đang mở chưa gửi NCC; khác ngày giao → PO khác;
    /// PO đã gửi → "Đơn bổ sung" [BO_SUNG:…]; gộp vượt ngưỡng Giám đốc → về Nháp duyệt lại theo tổng mới; dấu vết đề nghị nguồn trên dòng PO.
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

        private async Task<Guid> RequestAsync(Seed s, string no, DateTime required, params (Guid Ingredient, decimal Qty)[] lines)
        {
            Guid pr = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.PurchaseRequest.Add(new PurchaseRequest { Id = pr, RequestNumber = no, RequestNo = no, RequestDate = Today, RequiredDate = required, Status = "Draft" });
                db.PurchaseRequestLine.AddRange(lines.Select(l => new PurchaseRequestLine { Id = Guid.NewGuid(), PurchaseRequestId = pr, IngredientId = l.Ingredient, Quantity = l.Qty, UnitId = s.Kg, UomId = s.Kg }));
                return Task.CompletedTask;
            });
            return pr;
        }

        private static System.Text.Json.JsonElement Ov(System.Text.Json.JsonElement x) => x.TryGetProperty("detail", out var d) ? d : x;

        private Task<List<PurchaseOrder>> PosAsync(Guid supplier)
            => _factory.QueryAsync(db => db.PurchaseOrder.AsNoTracking().Where(p => p.SupplierId == supplier && !p.IsDeleted).OrderBy(p => p.CreatedDate).ToListAsync());

        private Task<List<PurchaseOrderLine>> LinesAsync(Guid po)
            => _factory.QueryAsync(db => db.PurchaseOrderLine.AsNoTracking().Where(l => l.PurchaseOrderId == po && !l.IsDeleted).ToListAsync());

        [Fact]
        public async Task Three_requests_same_supplier_same_day_make_one_po_with_traced_lines()
        {
            using var c = _factory.CreateAuthorizedClient();
            var s = await SeedAsync("PM1");
            DateTime day = Today.AddDays(2);
            var pr1 = await RequestAsync(s, "PH-PM1-1", day, (s.Meat, 10m));
            var pr2 = await RequestAsync(s, "PH-PM1-2", day, (s.Meat, 5m), (s.Veg, 10m));
            var pr3 = await RequestAsync(s, "PH-PM1-3", day, (s.Veg, 4m));
            await c.ApprovePurchaseRequestAsync(pr1); // duyệt cấp cuối → tự lập PO
            await c.ApprovePurchaseRequestAsync(pr2);
            await c.ApprovePurchaseRequestAsync(pr3);

            var pos = await PosAsync(s.Supplier);
            pos.Should().ContainSingle("3 đề nghị cùng NCC + ngày giao → 1 PO");
            var po = pos[0];
            (po.Status, po.TotalAmount).Should().Be(("Approved", 1_780_000m), "15 kg thịt × 100k + 14 kg rau × 20k, phần gộp đủ điều kiện tự duyệt → giữ Đã duyệt");
            po.Note.Should().Contain("Gộp thêm");
            var lines = await LinesAsync(po.Id);
            lines.Should().HaveCount(2, "1 PO giữ 1 dòng / nguyên liệu (phiếu nhập đếm theo nguyên liệu)");
            var meat = lines.Single(l => l.IngredientId == s.Meat);
            meat.Quantity.Should().Be(15m);
            PurchaseOrderMerge.Sources(meat.Note).Should().BeEquivalentTo([pr1, pr2]);
            PurchaseOrderMerge.Sources(lines.Single(l => l.IngredientId == s.Veg).Note).Should().BeEquivalentTo([pr2, pr3]);

            // Chi tiết: đủ 3 đề nghị nguồn, ghi chú dòng không lộ thẻ.
            var detail = Ov((await c.GetResultAsync($"/api/PurchaseOrder/GetOverview?id={po.Id}")).Ok());
            detail.GetProperty("listSourceRequestNumber").EnumerateArray().Select(x => x.GetString()).Should().BeEquivalentTo(["PH-PM1-1", "PH-PM1-2", "PH-PM1-3"]);
            detail.GetProperty("listLine").EnumerateArray().Should().OnlyContain(l => l.GetProperty("note").ValueKind == System.Text.Json.JsonValueKind.Null || !l.GetProperty("note").GetString()!.Contains("[PR:"));

            // Dấu vết: đề nghị 2, 3 đã "Đã lập đơn mua", không hiện lại ở "Chọn nhà cung cấp"; chi tiết đề nghị 3 thấy PO gộp.
            (await _factory.QueryAsync(db => db.PurchaseRequest.AsNoTracking().Where(p => p.Id == pr2 || p.Id == pr3).Select(p => p.Status).ToListAsync())).Should().OnlyContain(x => x == "Converted");
            var board = (await c.GetResultAsync("/api/PurchaseOrder/GetSupplierPickBoard")).Ok().GetProperty("listLine").EnumerateArray();
            board.Should().NotContain(l => l.GetProperty("purchaseRequestId").GetGuid() == pr3);
            var prDetail = Ov((await c.GetResultAsync($"/api/PurchaseRequest/GetOverview?id={pr3}")).Ok());
            prDetail.GetProperty("listPurchaseOrder").EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).Should().Contain(po.Id);

            // Sửa dòng PO (UpdateLines) giữ thẻ nguồn.
            (await LegacyResult.ReadAsync(await c.PutAsJsonAsync("/api/PurchaseOrder/UpdateLines", new
            {
                id = po.Id,
                listLine = new object[] { new { id = meat.Id, ingredientId = s.Meat, quantity = 16m, note = "giao sáng" }, new { id = lines.Single(l => l.IngredientId == s.Veg).Id, ingredientId = s.Veg, quantity = 14m } },
            }))).Ok();
            var after = (await LinesAsync(po.Id)).Single(l => l.IngredientId == s.Meat);
            PurchaseOrderMerge.Sources(after.Note).Should().BeEquivalentTo([pr1, pr2]);
            PurchaseOrderMerge.Clean(after.Note).Should().Be("giao sáng");
        }

        [Fact]
        public async Task Different_delivery_days_make_separate_pos()
        {
            using var c = _factory.CreateAuthorizedClient();
            var s = await SeedAsync("PM2");
            var pr1 = await RequestAsync(s, "PH-PM2-1", Today.AddDays(2), (s.Meat, 10m));
            var pr2 = await RequestAsync(s, "PH-PM2-2", Today.AddDays(3), (s.Meat, 10m));
            await c.ApprovePurchaseRequestAsync(pr1);
            await c.ApprovePurchaseRequestAsync(pr2);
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
            DateTime day = Today.AddDays(1);
            var pr1 = await RequestAsync(s, "PH-PM3-1", day, (s.Meat, 10m));
            await c.ApprovePurchaseRequestAsync(pr1);
            var first = (await PosAsync(s.Supplier)).Single();
            (await c.PostFormAsync("/api/PurchaseOrder/Send", ("Id", first.Id))).Ok();

            // Bù thiếu 20:30 (đề nghị mới cùng NCC + ngày giao) sau khi PO gốc đã gửi → đơn bổ sung gửi riêng.
            var pr2 = await RequestAsync(s, "PH-PM3-2", day, (s.Meat, 3m));
            await c.ApprovePurchaseRequestAsync(pr2);
            var pos = await PosAsync(s.Supplier);
            pos.Should().HaveCount(2);
            var sup = pos.Single(p => p.Id != first.Id);
            PurchaseOrderMerge.SupplementOf(sup.Note).Should().Be(first.PurchaseOrderNumber);
            sup.TotalAmount.Should().Be(300_000m);
            (await LinesAsync(first.Id)).Single().Quantity.Should().Be(10m, "PO đã gửi không bị sửa");
            var detail = Ov((await c.GetResultAsync($"/api/PurchaseOrder/GetOverview?id={sup.Id}")).Ok());
            detail.GetProperty("supplementOf").GetString().Should().Be(first.PurchaseOrderNumber);

            // Đơn bổ sung chưa gửi → lần bù sau cùng ngày gộp vào đơn bổ sung, không lập đơn thứ 3.
            var pr3 = await RequestAsync(s, "PH-PM3-3", day, (s.Veg, 5m));
            await c.ApprovePurchaseRequestAsync(pr3);
            (await PosAsync(s.Supplier)).Should().HaveCount(2);
            (await LinesAsync(sup.Id)).Should().HaveCount(2);
        }

        [Fact]
        public async Task Merge_reaching_director_threshold_goes_back_to_draft_for_director_approval()
        {
            using var c = _factory.CreateAuthorizedClient();
            var s = await SeedAsync("PM4");
            DateTime day = Today.AddDays(2);
            var pr1 = await RequestAsync(s, "PH-PM4-1", day, (s.Meat, 300m));
            await c.ApprovePurchaseRequestAsync(pr1);
            var po = (await PosAsync(s.Supplier)).Single();
            (po.Status, po.TotalAmount).Should().Be(("Approved", 30_000_000m));

            var pr2 = await RequestAsync(s, "PH-PM4-2", day, (s.Meat, 300m));
            await c.ApprovePurchaseRequestAsync(pr2);
            var pos = await PosAsync(s.Supplier);
            pos.Should().ContainSingle("không lách ngưỡng bằng tách đơn");
            (pos[0].Status, pos[0].TotalAmount).Should().Be(("Draft", 60_000_000m), "tổng sau gộp ≥ 50 triệu → duyệt lại theo tổng mới");
            pos[0].Note.Should().Contain("Về Nháp để duyệt lại");
            var detail = Ov((await c.GetResultAsync($"/api/PurchaseOrder/GetOverview?id={po.Id}")).Ok());
            detail.GetProperty("needsDirectorApproval").GetBoolean().Should().BeTrue();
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
            PurchaseOrderMerge.SourcesOf(null, a).Should().Equal(a);
            PurchaseOrderMerge.SupplementOf("[BO_SUNG:PO-2703-001] Đơn bổ sung").Should().Be("PO-2703-001");
            PurchaseOrderMerge.CleanHeaderNote("[BO_SUNG:PO-1] Đơn bổ sung cho PO-1").Should().Be("Đơn bổ sung cho PO-1");
        }
    }
}

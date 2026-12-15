using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Integration.PurchaseSlipTestHelpers;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// PM-1 (D-180 d, f) thay BIZ-2.2: đề nghị đã duyệt không còn tự lập / tự duyệt đơn mua. Đơn Nháp sinh lúc lập phiếu mua: NCC do Mua hàng chọn, đơn giá = bảng giá
    /// của chính NCC đó (không phải NCC ưu tiên); NCC chưa có giá → không lập được; phiếu lớn (≥ 50 triệu) vẫn 1 điểm duyệt "Phê duyệt › Phiếu mua" (bỏ cấp Giám đốc).
    /// </summary>
    public class PurchaseOrderAutoApproveTests
    {
        private static readonly DateTime Now = new(2027, 2, 1, 9, 0, 0);
        private static readonly DateTime Day = Now.Date.AddDays(2);

        [Fact]
        public async Task Count_unit_quantity_rounds_up_and_line_amount_rounds_to_whole_dong()
        {
            // UF2-Y (SCM2-E10-1): "Bánh mì 3.261,4 Cái × 3.522,5 = 11.486.650,8 đ" → đặt 3.262 Cái, thành tiền làm tròn đồng.
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            using var admin = f.CreateAuthorizedClient();
            var s = await f.SeedPricedAsync("CNT1", 1, 1, 3522.5m);
            await f.SeedAsync(async db => { (await db.UnitMeasure.SingleAsync(u => u.Id == s.Unit)).DecimalPrecision = 0; });
            var slip = await admin.CreateSlipAsync(new SlipLine(s.Ingredients[0], Day, 3261.4m, s.Unit, s.Suppliers[0]));
            var line = await f.QueryAsync(db => (from l in db.PurchaseOrderLine.AsNoTracking() join o in db.PurchaseOrder.AsNoTracking() on l.PurchaseOrderId equals o.Id where o.PurchaseRequestId == slip.SlipId() select l).SingleAsync());
            line.Quantity.Should().Be(3262m);
            line.LineAmount.Should().Be(Math.Round(3262m * 3522.5m, 0, MidpointRounding.AwayFromZero));
            (line.LineAmount % 1m).Should().Be(0m);
        }

        [Fact]
        public async Task Draft_order_uses_price_of_the_chosen_supplier_and_supplier_without_price_is_refused()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            using var admin = f.CreateAuthorizedClient();
            var s = await f.SeedPricedAsync("AUTO1", 1, 2, 20000m);
            Guid noPrice = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                (await db.SupplierMaterial.SingleAsync(m => m.SupplierId == s.Suppliers[1])).UnitPrice = 25000m;
                db.Supplier.Add(new Supplier { Id = noPrice, Code = "S-NOPRICE", Name = "NCC chưa có giá", Status = "Active" });
            });

            var slip = await admin.CreateSlipAsync(new SlipLine(s.Ingredients[0], Day, 4m, s.Unit, s.Suppliers[1]));
            slip.GetProperty("slip").GetProperty("totalAmount").GetDecimal().Should().Be(100000m, "4 × giá NCC đã chọn 25.000, không phải NCC ưu tiên 20.000");
            var po = await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.PurchaseRequestId == slip.SlipId()));
            (po.SupplierId, po.Status, po.TotalAmount).Should().Be((s.Suppliers[1], "Draft", 100000m));
            po.Note.Should().NotContain("[TU_DUYET]");

            var refused = await LegacyResult.ReadAsync(await admin.PostAsync("/api/PurchaseRequest/CreateSlip",
                System.Net.Http.Json.JsonContent.Create(new { listLine = new[] { new { ingredientId = s.Ingredients[0], requiredDate = Day.ToString("yyyy-MM-dd"), quantity = 1m, unitId = s.Unit, supplierId = noPrice } } })));
            refused.Fail("chưa có giá");
        }

        [Fact]
        public async Task Large_slip_still_has_one_approval_step_without_director()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            using var admin = f.CreateAuthorizedClient();
            var s = await f.SeedPricedAsync("AUTO2", 1, 1, 100000m);
            var slip = await admin.CreateSlipAsync(new SlipLine(s.Ingredients[0], Day, 600m, s.Unit, s.Suppliers[0]));
            slip.GetProperty("slip").GetProperty("totalAmount").GetDecimal().Should().Be(60_000_000m);
            var request = await f.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessId == slip.SlipId()));
            (await f.QueryAsync(db => db.ApprovalStep.CountAsync(x => x.ApprovalRequestId == request.Id))).Should().Be(1, "≥ 50 triệu không thêm cấp Giám đốc");
            (await admin.DecideSlipAsync(slip.SlipId(), true)).Ok();
            (await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.SupplierId == s.Suppliers[0] && !p.IsDeleted))).Status.Should().Be("Approved");
        }
    }
}

using System.Net.Http.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Integration.PurchaseSlipTestHelpers;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// SCM4-E08-1 (UAT-FULL-4): giá NCC theo đơn vị khác (kg) bị nhân số cái → dòng phiếu mua 672 tr không ai được cảnh báo; số Cái điền sẵn có phần lẻ.
    /// Kiểm: quy tắc cảnh báo (giá lệch bình quân, tiền dòng gấp N lần / vượt trần, tắt bằng 0); trang Lập phiếu điền số nguyên cho đơn vị đếm + mốc giá;
    /// lập phiếu báo dòng bất thường; chi tiết phiếu (hộp duyệt COO) và tóm tắt duyệt chung có cảnh báo.
    /// </summary>
    public class PurchaseLineCheckTests
    {
        private static readonly DateTime Now = new(2027, 3, 1, 9, 0, 0); // Thứ Hai
        private static readonly DateTime D2 = Now.Date.AddDays(2), D3 = Now.Date.AddDays(3);

        [Fact]
        public void Rules_flag_price_off_average_and_line_amount_far_above_history_or_cap()
        {
            var rules = new BusinessRulesOptions();
            var r = new PurchaseLineCheck.Ref(AvgPrice: 1_500m, LastPrice: 1_500m, AvgAmount: 2_000_000m, Count: 4);
            PurchaseLineCheck.Reasons(1_000m, 1_600m, "Cái", r, rules).Should().BeEmpty("giá lệch 6,7 %, tiền 1,6 tr – bình thường");
            PurchaseLineCheck.Reasons(29m, 74_074.74m, "Cái", r, rules).Should().ContainSingle().Which.Should().Contain("cao hơn giá bình quân").And.Contain("đơn vị tính");
            var big = PurchaseLineCheck.Reasons(9_074m, 74_074.74m, "Cái", r, rules);
            big.Should().HaveCount(2);
            big[1].Should().Contain("gấp").And.Contain("4 lần mua trước");
            PurchaseLineCheck.Reasons(9_074m, 74_074.74m, "Cái", null, rules).Should().ContainSingle().Which.Should().Contain("ngưỡng cảnh báo 100.000.000");
            PurchaseLineCheck.Reasons(-5m, 74_074.74m, "Cái", r, rules).Should().BeEmpty("dòng giảm không kiểm");
            var off = new BusinessRulesOptions { PurchaseLinePriceDeviationPct = 0, PurchaseLineAmountMultiple = 0, PurchaseLineAmountWarnMax = 0 };
            PurchaseLineCheck.Reasons(9_074m, 74_074.74m, "Cái", r, off).Should().BeEmpty("0 = tắt");
            PurchaseLineCheck.Warning("Nem rán", D2, 9_074m, 74_074.74m, "Cái", null, rules).Should().StartWith("Nem rán giao " + D2.ToString("dd/MM") + " (9.074 Cái): ");
        }

        [Fact]
        public async Task Price_in_another_unit_without_conversion_is_never_multiplied_by_line_quantity()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            using var admin = f.CreateAuthorizedClient();
            var s = await f.SeedPricedAsync("LC2", 1, 1, 74_074.74m);
            Guid ing = s.Ingredients[0], cai = Guid.NewGuid(), pr = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                // Nguyên liệu đếm theo Cái, giá NCC theo kg (đơn vị của SeedPriced) – không có quy đổi Cái ↔ kg (D-103 b).
                db.UnitMeasure.Add(new UnitMeasure { Id = cai, Code = "CAI-LC2", Name = "Cái", Symbol = "Cái", DecimalPrecision = 0 });
                (await db.Ingredient.SingleAsync(i => i.Id == ing)).BaseUnitId = cai;
                db.PurchaseRequest.Add(new PurchaseRequest { Id = pr, RequestNumber = "YC-LC2", RequestNo = "YC-LC2", RequestDate = Now.Date, RequiredDate = D3, Status = "Draft", Note = "[DEMO] yêu cầu mua" });
                db.PurchaseRequestLine.Add(new PurchaseRequestLine { Id = Guid.NewGuid(), PurchaseRequestId = pr, IngredientId = ing, Quantity = 9_073.47m, UnitId = cai, UomId = cai, RequiredDate = D3 });
            });
            var draft = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchasePlan/GetSlipDraft", new { scope = "ALL" }))).Ok();
            var line = draft.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == ing);
            line.GetProperty("quantity").GetDecimal().Should().Be(9_074m);
            line.GetProperty("listSupplier").GetArrayLength().Should().Be(0, "giá theo kg không quy đổi được sang Cái → không có giá để nhân");
            line.GetProperty("unitPrice").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
            line.GetProperty("supplierId").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null, "không điền sẵn NCC không có giá");
            line.GetProperty("noPriceReason").GetString().Should().Contain("không quy đổi được sang Cái");
            var raw = await admin.CreateSlipAsyncRaw(new SlipLine(ing, D3, 9_074m, cai, s.Suppliers[0]));
            raw.Code.Should().Be(400);
            raw.Message.Should().Contain("không quy đổi được sang Cái");
        }

        [Fact]
        public async Task Draft_rounds_count_units_up_and_unusual_lines_are_warned_when_creating_and_approving()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            using var admin = f.CreateAuthorizedClient();
            var s = await f.SeedPricedAsync("LC1", 1, 1);
            Guid ing = s.Ingredients[0], pr = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                var unit = await db.UnitMeasure.SingleAsync(u => u.Id == s.Unit);
                unit.DecimalPrecision = 0; // đơn vị đếm được (Cái)
                unit.Name = "Cái";
                unit.Symbol = "Cái";
                // Yêu cầu mua Nháp 10,4 Cái giao D3 → kế hoạch thiếu 10,4.
                db.PurchaseRequest.Add(new PurchaseRequest { Id = pr, RequestNumber = "YC-LC1", RequestNo = "YC-LC1", RequestDate = Now.Date, RequiredDate = D3, Status = "Draft", Note = "[DEMO] yêu cầu mua" });
                db.PurchaseRequestLine.Add(new PurchaseRequestLine { Id = Guid.NewGuid(), PurchaseRequestId = pr, IngredientId = ing, Quantity = 10.4m, UnitId = s.Unit, UomId = s.Unit, RequiredDate = D3 });
            });
            // Lịch sử: 1 phiếu đã duyệt 10 Cái × 10.000 = 100.000 đ.
            await admin.CreateApprovedSlipAsync(new SlipLine(ing, D2, 10m, s.Unit, s.Suppliers[0]));

            var draft = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchasePlan/GetSlipDraft", new { scope = "ALL" }))).Ok();
            var line = draft.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == ing && l.GetProperty("date").GetDateTime() == D3);
            line.GetProperty("quantity").GetDecimal().Should().Be(11m, "đơn vị đếm được → số nguyên làm tròn lên, không 10,4 Cái");
            line.GetProperty("refUnitPrice").GetDecimal().Should().Be(10_000m);
            line.GetProperty("refAmount").GetDecimal().Should().Be(100_000m);
            line.GetProperty("warning").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
            draft.GetProperty("checkRule").GetProperty("amountMultiple").GetDecimal().Should().Be(5m);

            // 500 Cái × 10.000 = 5 tr = 50 lần bình quân → lập được nhưng báo bất thường.
            var raw = await admin.CreateSlipAsyncRaw(new SlipLine(ing, D3, 500m, s.Unit, s.Suppliers[0]));
            raw.Message.Should().Contain("1 dòng giá / tiền bất thường").And.Contain("gấp 50 lần");
            Guid slipId = raw.Ok().SlipId();
            var detail = (await admin.GetResultAsync($"/api/PurchaseRequest/GetSlip?id={slipId}")).Ok();
            detail.GetProperty("listWarning").GetArrayLength().Should().Be(1);
            detail.GetProperty("listWarning")[0].GetString().Should().Contain("Nguyên liệu 0 LC1").And.Contain("500 Cái");
            var group = detail.Groups().Single();
            group.GetProperty("warningCount").GetInt32().Should().Be(1);
            group.GetProperty("listLine")[0].GetProperty("warning").GetString().Should().Contain("gấp 50 lần");

            // Hộp duyệt chung (tóm tắt) có cờ cảnh báo; phiếu đã duyệt không tự làm mốc cho chính nó.
            var request = await f.QueryAsync(db => db.ApprovalRequest.AsNoTracking().SingleAsync(a => a.BusinessId == slipId));
            var flags = (await admin.GetResultAsync($"/api/ApprovalRequest/GetDetail?id={request.Id}")).Ok().GetProperty("summary").GetProperty("flags");
            flags.EnumerateArray().Select(x => x.GetProperty("text").GetString()).Should().Contain(t => t!.Contains("gấp 50 lần"));
            (await admin.DecideSlipAsync(slipId, true)).Fail("gấp 50 lần"); // MUA-01.2: dòng bất thường → duyệt phải có lý do
            (await admin.DecideSlipAsync(slipId, true, null, "Mua dự trữ")).Ok().GetProperty("listWarning").GetArrayLength().Should().Be(1, "mốc không tính đơn của chính phiếu");
        }
    }
}

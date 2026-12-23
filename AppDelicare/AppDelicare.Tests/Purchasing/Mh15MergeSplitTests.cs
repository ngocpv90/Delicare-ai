using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Integration.PurchaseSlipTestHelpers;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// MH-1.5 (D-217 g): phiếu mua thêm cho NCC × ngày đã có đơn gửi NCC → người lập bắt buộc chọn Gộp vào đơn đã gửi / Tách đơn mới.
    /// Gộp: cộng vào đúng dòng, dấu vết từng phiếu, "Báo bổ sung" (tin / Excel / PDF ghi "thêm x, tổng y"); Tách: đơn riêng giao chuyến khác;
    /// từ chối phần gộp không đổi đơn gốc; đơn đã được kho nhận lúc duyệt → thành đơn mới (không gộp vào đơn đã nhận).
    /// </summary>
    public class Mh15MergeSplitTests
    {
        private static readonly DateTime Now = new(2027, 3, 1, 9, 0, 0);
        private static readonly DateTime D2 = Now.Date.AddDays(2);

        private static object Body(Guid ing, decimal qty, Guid unit, Guid sup, string? choice) => new
        {
            note = "[DEMO] MH-1.5",
            listLine = new[] { new { ingredientId = ing, requiredDate = D2.ToString("yyyy-MM-dd"), quantity = qty, unitId = unit, supplierId = sup } },
            listMerge = choice == null ? Array.Empty<object>() : new object[] { new { supplierId = sup, day = D2.ToString("yyyy-MM-dd"), choice } },
        };

        private static async Task<(InMemoryApiFactory F, HttpClient Admin, Guid Unit, Guid[] Ing, Guid Sup, PurchaseOrder Sent)> SentOrderAsync()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            var s = await f.SeedPricedAsync("M15" + Guid.NewGuid().ToString("N")[..4], 2, 1);
            var admin = f.CreateAuthorizedClient();
            await admin.CreateApprovedSlipAsync(new SlipLine(s.Ingredients[0], D2, 40m, s.Unit, s.Suppliers[0]));
            var po = await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.SupplierId == s.Suppliers[0] && !p.IsDeleted));
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseOrder/MarkSentGroup", new { listPurchaseOrderId = new[] { po.Id }, channel = "ZALO", note = "[DEMO]" }))).Ok();
            return (f, admin, s.Unit, s.Ingredients, s.Suppliers[0], await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.Id == po.Id)));
        }

        private static Task<List<PurchaseOrder>> PosAsync(InMemoryApiFactory f, Guid sup)
            => f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().Where(p => p.SupplierId == sup && !p.IsDeleted).OrderBy(p => p.CreatedDate).ToListAsync());

        private static Task<List<PurchaseOrderLine>> LinesAsync(InMemoryApiFactory f, Guid po)
            => f.QueryAsync(db => db.PurchaseOrderLine.AsNoTracking().Where(l => l.PurchaseOrderId == po && !l.IsDeleted).ToListAsync());

        [Fact]
        public async Task Missing_choice_is_rejected_and_lists_the_sent_order_and_draft_offers_it()
        {
            var (f, admin, unit, ing, sup, sent) = await SentOrderAsync();
            using var _ = f; using var __ = admin;
            sent.Status.Should().Be("Sent");

            var draft = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchasePlan/GetSlipDraft", new { scope = "NONE", fromDate = D2, days = 3 }))).Ok();
            var offered = draft.GetProperty("listSentOrder").EnumerateArray().ToList();
            offered.Should().ContainSingle(o => o.GetProperty("purchaseOrderId").GetGuid() == sent.Id);
            offered[0].GetProperty("listLine").EnumerateArray().Single().GetProperty("quantity").GetDecimal().Should().Be(40m);

            var res = await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body(ing[0], 10m, unit, sup, null)));
            res.Fail("Gộp vào đơn đã gửi hay Tách đơn mới");
            res.Message.Should().Contain(sent.PurchaseOrderNumber!);
            (await PosAsync(f, sup)).Should().HaveCount(1, "thiếu lựa chọn thì không lập phiếu");
        }

        [Fact]
        public async Task Merge_adds_to_same_line_marks_report_add_and_send_text_excel_then_clears_on_mark_sent()
        {
            var (f, admin, unit, ing, sup, sent) = await SentOrderAsync();
            using var _ = f; using var __ = admin;
            var slip = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body(ing[0], 10m, unit, sup, "MERGE")))).Ok();
            (await admin.DecideSlipAsync(slip.SlipId(), true)).Ok();

            var pos = await PosAsync(f, sup);
            pos.Should().HaveCount(1, "gộp: không sinh đơn mới");
            var line = (await LinesAsync(f, sent.Id)).Single(l => l.IngredientId == ing[0]);
            line.Quantity.Should().Be(50m);
            pos[0].Note.Should().Contain("40 + 10 = 50 kg theo phiếu mua " + slip.GetProperty("slip").GetProperty("number").GetString(), "giữ dấu vết phiếu góp bao nhiêu");
            pos[0].Status.Should().Be("Sent");

            var board = (await admin.GetResultAsync("/api/PurchaseOrder/GetSendBoard")).Ok();
            var g = board.GetProperty("listToSend").EnumerateArray().Single();
            g.GetProperty("kind").GetString().Should().Be("ADD");
            g.GetProperty("kindName").GetString().Should().Be("Báo bổ sung");
            g.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == ing[0]).GetProperty("changeText").GetString().Should().Be("thêm 10 kg, tổng 50 kg");

            var text = (await admin.GetResultAsync("/api/PurchaseOrder/GetGroupSendText?ids=" + sent.Id)).Ok().GetProperty("text").GetString();
            text.Should().Contain("BÁO BỔ SUNG").And.Contain("thêm 10");
            var xlsx = await admin.GetAsync("/api/PurchaseOrder/ExportGroup?ids=" + sent.Id);
            xlsx.IsSuccessStatusCode.Should().BeTrue();
            var pdf = (await admin.GetResultAsync($"/api/Common/GetPrintDocument?type=PURCHASE_ORDER&id={sent.Id}")).Ok();
            pdf.GetProperty("title").GetString().Should().Be("ĐƠN ĐẶT HÀNG – BÁO BỔ SUNG");
            pdf.GetRawText().Should().Contain("thêm 10");

            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseOrder/MarkSentGroup", new { listPurchaseOrderId = new[] { sent.Id }, channel = "ZALO", note = "[DEMO]" }))).Ok();
            (await admin.GetResultAsync("/api/PurchaseOrder/GetSendBoard")).Ok().GetProperty("listToSend").GetArrayLength().Should().Be(0, "đã báo NCC phần bổ sung");
            (await LinesAsync(f, sent.Id)).Single(l => l.IngredientId == ing[0]).Quantity.Should().Be(50m);
        }

        [Fact]
        public async Task Split_makes_separate_order_and_leaves_sent_order_unchanged()
        {
            var (f, admin, unit, ing, sup, sent) = await SentOrderAsync();
            using var _ = f; using var __ = admin;
            var slip = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body(ing[0], 10m, unit, sup, "SPLIT")))).Ok();
            (await admin.DecideSlipAsync(slip.SlipId(), true)).Ok();
            var pos = await PosAsync(f, sup);
            pos.Should().HaveCount(2);
            pos[1].SupplementOfId.Should().Be(sent.Id);
            pos[1].Note.Should().Contain("Đơn tách khỏi " + sent.PurchaseOrderNumber);
            (await LinesAsync(f, sent.Id)).Single().Quantity.Should().Be(40m);
            (await LinesAsync(f, pos[1].Id)).Single().Quantity.Should().Be(10m);
        }

        [Fact]
        public async Task Rejecting_merge_part_keeps_original_order()
        {
            var (f, admin, unit, ing, sup, sent) = await SentOrderAsync();
            using var _ = f; using var __ = admin;
            var slip = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body(ing[1], 7m, unit, sup, "MERGE")))).Ok();
            (await admin.DecideSlipAsync(slip.SlipId(), false, null, "[DEMO] không cần")).Ok();
            (await PosAsync(f, sup)).Where(p => p.Status != "Cancelled").Should().HaveCount(1, "phần bị từ chối: đơn nháp hủy");
            var lines = await LinesAsync(f, sent.Id);
            lines.Should().ContainSingle().Which.Quantity.Should().Be(40m);
            (await admin.GetResultAsync("/api/PurchaseOrder/GetSendBoard")).Ok().GetProperty("listToSend").GetArrayLength().Should().Be(0);
        }

        [Fact]
        public async Task Order_received_before_approval_turns_merge_into_new_order()
        {
            var (f, admin, unit, ing, sup, sent) = await SentOrderAsync();
            using var _ = f; using var __ = admin;
            var slip = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", Body(ing[0], 10m, unit, sup, "MERGE")))).Ok();
            await f.SeedAsync(db =>
            {
                db.GoodsReceipt.Add(new GoodsReceipt { Id = Guid.NewGuid(), PurchaseOrderId = sent.Id, SupplierId = sup, WarehouseId = Guid.NewGuid(), ReceiptDate = D2, Status = "Draft", ReceiptNumber = "GR-M15", Note = "[DEMO]" });
                return Task.CompletedTask;
            });
            (await admin.DecideSlipAsync(slip.SlipId(), true)).Ok();
            var pos = await PosAsync(f, sup);
            pos.Should().HaveCount(2, "đơn đã được kho nhận thì không gộp vào");
            pos[1].Note.Should().Contain("đã được kho nhận");
            (await LinesAsync(f, sent.Id)).Single().Quantity.Should().Be(40m);
        }
    }
}

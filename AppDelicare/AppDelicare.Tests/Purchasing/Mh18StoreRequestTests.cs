using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AppDelicare.Tests.Integration.PurchaseSlipTestHelpers;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// MH-1.8 (D-217 i, j): ngưỡng an toàn (tồn an toàn, chưa khai → tồn tối thiểu; định mức kho trước, mức chung sau) dùng chung mọi nơi;
    /// đề nghị mua của kho: ngày cần bắt buộc, kinh doanh tiếp nhận (đưa vào phiếu / từ chối + lý do, báo người gửi), trạng thái theo chuỗi; đề nghị cũ chưa có ngày.
    /// </summary>
    public class Mh18StoreRequestTests
    {
        private static readonly DateTime Now = new(2027, 3, 1, 9, 0, 0);
        private static readonly DateTime D2 = Now.Date.AddDays(2);

        [Fact]
        public void Threshold_is_safety_stock_then_minimum()
        {
            MinStockRules.Threshold(20m, 10m).Should().Be(20m);
            MinStockRules.Threshold(null, 10m).Should().Be(10m);
            MinStockRules.Threshold(0m, 10m).Should().Be(10m, "tồn an toàn 0 = chưa khai");
            MinStockRules.Threshold(null, null).Should().BeNull();
        }

        [Fact]
        public void Old_note_raw_number_shows_vietnamese_format_and_codes_stay()
        {
            PurchaseRequestService.LineNote("NCC gợi ý: A - giá 74074.74/Cái").Should().Be("NCC gợi ý: A - giá 74.074,74/Cái");
            PurchaseRequestService.LineNote("Kế hoạch KS-261208 · ngày 08/12/2026 · 1.250 kg").Should().Be("Kế hoạch KS-261208 · ngày 08/12/2026 · 1.250 kg");
        }

        [Fact]
        public async Task Below_safety_threshold_uses_warehouse_policy_first_then_ingredient_and_inventory_level_matches()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), a = Guid.NewGuid(), b = Guid.NewGuid(), c2 = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "K18", Name = "Kho 18", WarehouseType = "DRY", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-18", Name = "kg" });
                db.Ingredient.AddRange(
                    // A: tồn 15, tối thiểu 10, an toàn 20 → dưới ngưỡng (20).
                    new Ingredient { Id = a, Code = "A18", Name = "A 18", BaseUnitId = kg, MinimumStock = 10m, SafetyStock = 20m, ProcessState = "RAW", Status = "Active" },
                    // B: tồn 15, chỉ tối thiểu 10 → không dưới ngưỡng.
                    new Ingredient { Id = b, Code = "B18", Name = "B 18", BaseUnitId = kg, MinimumStock = 10m, ProcessState = "RAW", Status = "Active" },
                    // C: mức chung an toàn 5 nhưng định mức kho an toàn 30 → kho trước → dưới ngưỡng.
                    new Ingredient { Id = c2, Code = "C18", Name = "C 18", BaseUnitId = kg, SafetyStock = 5m, ProcessState = "RAW", Status = "Active" });
                db.InventoryPolicy.Add(new InventoryPolicy { Id = Guid.NewGuid(), WarehouseId = wh, IngredientId = c2, SafetyStock = 30m, Status = "Active" });
                var ledger = new InventoryLedgerService(db);
                foreach (var ing in new[] { a, b, c2 })
                {
                    await ledger.PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NK18-" + Guid.NewGuid().ToString("N")[..6], WarehouseId = wh, IngredientId = ing, UnitId = kg, QuantityIn = 15m, UnitCost = 1000 });
                }
            });
            using var c = f.CreateAuthorizedClient();
            var items = (await c.GetResultAsync("/api/InventoryBalance/GetBelowMin")).Ok().GetProperty("listItem").EnumerateArray().ToList();
            items.Select(i => i.GetProperty("ingredientId").GetGuid()).Should().BeEquivalentTo(new[] { a, c2 });
            items.Single(i => i.GetProperty("ingredientId").GetGuid() == a).GetProperty("minimumStock").GetDecimal().Should().Be(20m);
            items.Single(i => i.GetProperty("ingredientId").GetGuid() == c2).GetProperty("minimumStock").GetDecimal().Should().Be(30m);
            items.Should().OnlyContain(i => i.GetProperty("statusText").GetString() == "Dưới ngưỡng an toàn");
        }

        private static async Task<(InMemoryApiFactory F, HttpClient Admin, Guid Unit, Guid[] Ing, Guid Sup, Guid Requester)> SetupAsync()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            var s = await f.SeedPricedAsync("M18" + Guid.NewGuid().ToString("N")[..4], 2, 1);
            Guid requester = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.User.Add(new User { Id = requester, UserName = "kho18-" + requester.ToString("N")[..6], IsActive = true });
                db.IntegrationChannel.Add(new IntegrationChannel { Id = Guid.NewGuid(), ChannelCode = "WEB", ChannelName = "Thông báo web", ProviderCode = "WEB", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                return Task.CompletedTask;
            });
            return (f, f.CreateAuthorizedClient(), s.Unit, s.Ingredients, s.Suppliers[0], requester);
        }

        private static Task<(Guid Pr, Guid Line)> SeedRequestAsync(InMemoryApiFactory f, Guid requester, Guid ing, Guid unit, decimal qty, DateTime? need)
        {
            Guid pr = Guid.NewGuid(), line = Guid.NewGuid();
            return f.SeedAsync(db =>
            {
                db.PurchaseRequest.Add(new PurchaseRequest { Id = pr, RequestNumber = "DN18-" + pr.ToString("N")[..4], RequestNo = "DN18", RequestDate = Now, RequesterId = requester, CreatedBy = requester,
                    RequiredDate = need, Status = PurchaseRequestStatus.Draft, RequestKind = PurchaseRequestKind.Request, Note = "[DEMO] Đề nghị của kho" });
                db.PurchaseRequestLine.Add(new PurchaseRequestLine { Id = line, PurchaseRequestId = pr, IngredientId = ing, Quantity = qty, UnitId = unit, UomId = unit, RequiredDate = need });
                return Task.CompletedTask;
            }).ContinueWith(_ => (pr, line));
        }

        private static async Task<List<JsonElement>> RowsAsync(HttpClient c)
            => [.. (await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchaseRequest/GetStoreRequests", new { status = "ALL" }))).Ok().GetProperty("listRow").EnumerateArray()];

        [Fact]
        public async Task Store_request_needs_date_and_shows_waiting_for_sales_with_tab_count()
        {
            var (f, admin, unit, ing, _, _) = await SetupAsync();
            using var _f = f; using var _c = admin;
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/Create", new { note = "[DEMO]", submit = false, listLine = new[] { new { ingredientId = ing[0], quantity = 12m, unitId = unit } } })))
                .Fail("ngày cần");
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/Create", new { note = "[DEMO]", submit = false, requiredDate = D2, listLine = new[] { new { ingredientId = ing[0], quantity = 12m, unitId = unit } } }))).Ok();
            var row = (await RowsAsync(admin)).Should().ContainSingle().Subject;
            (row.GetProperty("status").GetString(), row.GetProperty("statusName").GetString()).Should().Be(("WAIT_SALES", "Chờ kinh doanh"));
            row.GetProperty("canReject").GetBoolean().Should().BeTrue();
            row.GetProperty("requiredDate").GetDateTime().Should().Be(D2);
            (await admin.GetResultAsync("/api/PurchaseRequest/GetSlipTabs")).Ok().GetProperty("store").GetInt32().Should().Be(1);
        }

        [Fact]
        public async Task Reject_requires_reason_notifies_sender_and_drops_from_purchase_plan()
        {
            var (f, admin, unit, ing, _, requester) = await SetupAsync();
            using var _f = f; using var _c = admin;
            var (pr, line) = await SeedRequestAsync(f, requester, ing[0], unit, 8m, D2);
            var cell = await WeekCellRequestsAsync(admin, ing[0]);
            cell.Should().Be(8m, "đề nghị chờ kinh doanh là nguồn của ô thiếu");

            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/RejectStoreRequest", new { id = pr, listLineId = Array.Empty<Guid>(), reason = "x" }))).Fail("lý do");
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/RejectStoreRequest", new { id = pr, listLineId = new[] { line }, reason = "[DEMO] Tồn đủ đến thứ 5" }))).Ok();

            var row = (await RowsAsync(admin)).Single();
            (row.GetProperty("status").GetString(), row.GetProperty("reason").GetString(), row.GetProperty("canReject").GetBoolean()).Should().Be(("REJECTED", "[DEMO] Tồn đủ đến thứ 5", false));
            (await f.QueryAsync(db => db.PurchaseRequest.AsNoTracking().SingleAsync(p => p.Id == pr))).Status.Should().Be(PurchaseRequestStatus.Rejected);
            var msg = await f.QueryAsync(db => db.OutboundMessage.AsNoTracking().Where(m => m.MessageType == NotificationCatalog.StoreRequestReply).ToListAsync());
            msg.Should().NotBeEmpty("báo lại người gửi");
            msg.Should().OnlyContain(m => System.Text.RegularExpressions.Regex.Unescape(m.PayloadJson!).Contains("Tồn đủ đến thứ 5"));
            (await WeekCellRequestsAsync(admin, ing[0])).Should().Be(0m, "đã từ chối – không còn là nhu cầu");
            (await admin.GetResultAsync("/api/PurchaseRequest/GetSlipTabs")).Ok().GetProperty("store").GetInt32().Should().Be(0);
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/RejectStoreRequest", new { id = pr, listLineId = Array.Empty<Guid>(), reason = "[DEMO] lần 2" }))).Fail("không còn dòng chờ");
        }

        private static async Task<decimal> WeekCellRequestsAsync(HttpClient c, Guid ing)
        {
            var plan = (await c.GetResultAsync($"/api/PurchasePlan/GetWeekPlan?fromDate={Now.Date.AddDays(1):yyyy-MM-dd}&days=7")).Ok();
            var row = plan.GetProperty("listRow").EnumerateArray().FirstOrDefault(r => r.GetProperty("ingredientId").GetGuid() == ing);
            if (row.ValueKind == JsonValueKind.Undefined)
            {
                return 0m;
            }
            return row.GetProperty("listCell").EnumerateArray().SelectMany(x => x.GetProperty("listRequest").EnumerateArray()).Sum(x => x.GetProperty("quantity").GetDecimal());
        }

        [Fact]
        public async Task Old_request_without_date_goes_into_slip_on_chosen_day_and_status_follows_chain()
        {
            var (f, admin, unit, ing, sup, requester) = await SetupAsync();
            using var _f = f; using var _c = admin;
            var (pr, line) = await SeedRequestAsync(f, requester, ing[1], unit, 6m, null);
            var row = (await RowsAsync(admin)).Single();
            row.GetProperty("requiredDate").ValueKind.Should().Be(JsonValueKind.Null, "đề nghị cũ – không tự sửa dữ liệu");

            var slip = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", new
            {
                note = "[DEMO] MH-1.8", source = "REQ",
                listLine = new[] { new { ingredientId = ing[1], requiredDate = D2.ToString("yyyy-MM-dd"), quantity = 6m, unitId = unit, supplierId = sup } },
                listRequestLineId = new[] { line },
            }))).Ok();
            (await f.QueryAsync(db => db.PurchaseRequestLine.AsNoTracking().SingleAsync(l => l.Id == line))).SlipRequestId.Should().Be(slip.SlipId());
            (await f.QueryAsync(db => db.PurchaseRequestLine.AsNoTracking().SingleAsync(l => l.Id == line))).RequiredDate.Should().BeNull("không sửa ngày của đề nghị cũ");
            (await f.QueryAsync(db => db.PurchaseRequest.AsNoTracking().SingleAsync(p => p.Id == pr))).Status.Should().Be(PurchaseRequestStatus.Converted);
            row = (await RowsAsync(admin)).Single();
            row.GetProperty("status").GetString().Should().Be("WAIT_CEO");
            row.GetProperty("slipId").GetGuid().Should().Be(slip.SlipId());
            row.GetProperty("slipNumber").GetString().Should().NotBeNullOrEmpty();
            (await f.QueryAsync(db => db.OutboundMessage.AsNoTracking().CountAsync(m => m.MessageType == NotificationCatalog.StoreRequestReply))).Should().BeGreaterThan(0, "báo người gửi: đã đưa vào phiếu");

            (await admin.DecideSlipAsync(slip.SlipId(), true)).Ok();
            (await RowsAsync(admin)).Single().GetProperty("status").GetString().Should().Be("CEO_APPROVED");
            var po = await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.SupplierId == sup && !p.IsDeleted));
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseOrder/MarkSentGroup", new { listPurchaseOrderId = new[] { po.Id }, channel = "ZALO", note = "[DEMO]" }))).Ok();
            (await RowsAsync(admin)).Single().GetProperty("statusName").GetString().Should().Be("Đang về");
        }
    }
}

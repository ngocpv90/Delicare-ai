using System.Net;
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
    /// PM-1 (D-180): phiếu mua lập tay → đơn Nháp theo NCC × ngày giao; một điểm duyệt theo quyền "Phê duyệt › Phiếu mua" (duyệt cả / từng phần, từ chối có lý do,
    /// người lập không tự duyệt); gửi NCC gộp NCC × ngày (2 phiếu chưa gửi → 1 lần gửi; đã gửi → Đơn bổ sung / Báo giảm); Excel nhóm; ngưỡng tự duyệt 0;
    /// yêu cầu mua không cộng hai lần trên kế hoạch; chặn mọi lối lập / sửa đơn mua tay.
    /// </summary>
    public class PurchaseSlipTests
    {
        private static readonly DateTime Now = new(2027, 3, 1, 9, 0, 0); // Thứ Hai
        private static readonly DateTime D2 = Now.Date.AddDays(2), D3 = Now.Date.AddDays(3);

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string name, params (string Link, bool Add, bool Edit)[] menus)
        {
            Guid userId = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = userId, UserName = name + "-" + userId.ToString("N")[..6], IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "PM-" + group.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = group });
                foreach (var (link, add, edit) in menus)
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(m => m.MetaLink == link);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(menu);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = add, AllowEdit = edit, AllowExport = true });
                }
            });
            return userId;
        }

        private static Task<List<PurchaseOrder>> PosAsync(InMemoryApiFactory f, Guid supplier)
            => f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().Where(p => p.SupplierId == supplier && !p.IsDeleted).OrderBy(p => p.CreatedDate).ToListAsync());

        private static async Task<JsonElement> BoardAsync(HttpClient c) => (await c.GetResultAsync("/api/PurchaseOrder/GetSendBoard")).Ok();

        [Fact]
        public async Task Slip_makes_draft_orders_per_supplier_and_day_then_partial_decision_by_approver_only()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            var s = await f.SeedPricedAsync("PM1", 2, 2);
            Guid buyerId = await UserAsync(f, "buyer", ("#/scm-purchase", true, true), ("#/wf-inbox?type=scm-pm", false, true));
            Guid approverId = await UserAsync(f, "coo", ("#/wf-inbox?type=scm-pm", false, true));
            Guid whId = await UserAsync(f, "kho", ("#/scm-gr", true, true));
            using var buyer = f.CreateAuthorizedClient(buyerId);
            using var approver = f.CreateAuthorizedClient(approverId);
            using var wh = f.CreateAuthorizedClient(whId);

            var slip = await buyer.CreateSlipAsync(
                new SlipLine(s.Ingredients[0], D2, 10m, s.Unit, s.Suppliers[0]),
                new SlipLine(s.Ingredients[1], D2, 4m, s.Unit, s.Suppliers[0]),
                new SlipLine(s.Ingredients[0], D3, 6m, s.Unit, s.Suppliers[0]),
                new SlipLine(s.Ingredients[1], D2, 5m, s.Unit, s.Suppliers[1]));
            slip.GetProperty("slip").GetProperty("number").GetString().Should().StartWith("PM-");
            slip.GetProperty("slip").GetProperty("status").GetString().Should().Be("PENDING");
            var groups = slip.Groups();
            groups.Should().HaveCount(3, "NCC 0 × 2 ngày + NCC 1 × 1 ngày");
            slip.GetProperty("canDecide").GetBoolean().Should().BeFalse("người lập không tự duyệt phiếu mình");
            (await f.QueryAsync(db => db.PurchaseOrder.CountAsync(p => p.PurchaseRequestId == slip.SlipId() && p.Status == "Draft"))).Should().Be(3);
            (await buyer.DecideSlipAsync(slip.SlipId(), true)).Fail("cần người khác duyệt");
            (await wh.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", new { listLine = Array.Empty<object>() })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            var view = (await approver.GetResultAsync($"/api/PurchaseRequest/GetSlip?id={slip.SlipId()}")).Ok();
            view.GetProperty("canDecide").GetBoolean().Should().BeTrue();
            string a0d2 = groups.Single(g => g.GetProperty("supplierId").GetGuid() == s.Suppliers[0] && g.GetProperty("date").GetDateTime() == D2).GetProperty("key").GetString()!;
            string a1d2 = groups.Single(g => g.GetProperty("supplierId").GetGuid() == s.Suppliers[1]).GetProperty("key").GetString()!;
            (await approver.DecideSlipAsync(slip.SlipId(), false, [a1d2])).Fail("lý do");
            (await approver.DecideSlipAsync(slip.SlipId(), false, [a1d2], "[DEMO] giá cao")).Ok();
            var after = (await approver.DecideSlipAsync(slip.SlipId(), true, [a0d2])).Ok();
            after.GetProperty("slip").GetProperty("status").GetString().Should().Be("PENDING", "còn 1 nhóm chờ");
            after = (await approver.DecideSlipAsync(slip.SlipId(), true)).Ok();
            after.GetProperty("slip").GetProperty("status").GetString().Should().Be("PARTIAL");
            after.Groups().Single(g => g.GetProperty("key").GetString() == a1d2).GetProperty("reason").GetString().Should().Be("[DEMO] giá cao");

            (await PosAsync(f, s.Suppliers[0])).Select(p => p.Status).Should().Equal("Approved", "Approved");
            (await PosAsync(f, s.Suppliers[1])).Single().Status.Should().Be("Cancelled", "nhóm bị từ chối → đơn Nháp hủy");
            (await f.QueryAsync(db => db.PurchaseRequest.AsNoTracking().SingleAsync(p => p.Id == slip.SlipId()))).Status.Should().Be("Approved");
        }

        [Fact]
        public async Task Two_unsent_slips_for_same_supplier_and_day_go_out_once_then_supplement_and_decrease_after_sending()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            using var admin = f.CreateAuthorizedClient();
            var s = await f.SeedPricedAsync("PM2", 2, 1);
            await admin.CreateApprovedSlipAsync(new SlipLine(s.Ingredients[0], D2, 10m, s.Unit, s.Suppliers[0]));
            await admin.CreateApprovedSlipAsync(new SlipLine(s.Ingredients[0], D2, 5m, s.Unit, s.Suppliers[0]), new SlipLine(s.Ingredients[1], D2, 3m, s.Unit, s.Suppliers[0]));

            var po = (await PosAsync(f, s.Suppliers[0])).Should().ContainSingle("2 phiếu cùng NCC × ngày chưa gửi → gộp 1 đơn").Subject;
            var lines = await f.QueryAsync(db => db.PurchaseOrderLine.AsNoTracking().Where(l => l.PurchaseOrderId == po.Id && !l.IsDeleted).ToListAsync());
            lines.Single(l => l.IngredientId == s.Ingredients[0]).Quantity.Should().Be(15m);
            lines.Single(l => l.IngredientId == s.Ingredients[1]).Quantity.Should().Be(3m);

            var board = await BoardAsync(admin);
            var group = board.GetProperty("listToSend").EnumerateArray().Should().ContainSingle().Subject;
            group.GetProperty("kind").GetString().Should().Be("NEW");
            group.GetProperty("listSlipNumber").GetArrayLength().Should().Be(2, "gộp từ 2 phiếu");
            var ids = group.GetProperty("listPurchaseOrderId").EnumerateArray().Select(x => x.GetGuid()).ToList();
            var text = (await admin.GetResultAsync("/api/PurchaseOrder/GetGroupSendText?" + string.Join('&', ids.Select(i => "ids=" + i)))).Ok();
            text.GetProperty("text").GetString().Should().Contain(po.PurchaseOrderNumber).And.Contain("15");
            var xlsx = await admin.GetAsync("/api/PurchaseOrder/ExportGroup?" + string.Join('&', ids.Select(i => "ids=" + i)));
            xlsx.StatusCode.Should().Be(HttpStatusCode.OK);
            xlsx.Content.Headers.ContentType!.MediaType.Should().Contain("spreadsheetml");
            xlsx.Content.Headers.ContentDisposition!.FileNameStar.Should().StartWith("Dat_hang_");
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseOrder/MarkSentGroup", new { listPurchaseOrderId = ids, channel = "EMAIL", note = "[DEMO]" }))).Ok();
            (await PosAsync(f, s.Suppliers[0])).Single().Status.Should().Be("Sent");
            board = await BoardAsync(admin);
            board.GetProperty("listToSend").GetArrayLength().Should().Be(0);
            board.GetProperty("listSent").EnumerateArray().Single().GetProperty("sentChannelName").GetString().Should().Be("Email");

            // Đã gửi → phiếu sau cùng NCC × ngày, người lập chọn Tách (MH-1.5) = đơn riêng; phiếu giảm → giảm đơn đã gửi + Báo giảm.
            await admin.CreateApprovedSlipAsync(new SlipLine(s.Ingredients[1], D2, 2m, s.Unit, s.Suppliers[0]));
            var pos = await PosAsync(f, s.Suppliers[0]);
            pos.Should().HaveCount(2);
            pos[1].Note.Should().Contain("Đơn tách khỏi " + po.PurchaseOrderNumber);
            await admin.CreateApprovedSlipAsync(new SlipLine(s.Ingredients[0], D2, -4m, s.Unit, s.Suppliers[0]));
            (await f.QueryAsync(db => db.PurchaseOrderLine.AsNoTracking().SingleAsync(l => l.PurchaseOrderId == po.Id && l.IngredientId == s.Ingredients[0] && !l.IsDeleted))).Quantity.Should().Be(11m);
            var kinds = (await BoardAsync(admin)).GetProperty("listToSend").EnumerateArray().Select(g => g.GetProperty("kind").GetString()).ToList();
            kinds.Should().BeEquivalentTo(["SUPPLEMENT", "DECREASE"]);
        }

        [Fact]
        public async Task Auto_approve_threshold_zero_keeps_every_slip_for_approval_and_positive_threshold_approves_small_slips()
        {
            using (var f = new InMemoryApiFactory())
            {
                f.Clock.FixedNow = Now;
                using var admin = f.CreateAuthorizedClient();
                var s = await f.SeedPricedAsync("PM3", 1, 1);
                var slip = await admin.CreateSlipAsync(new SlipLine(s.Ingredients[0], D2, 1m, s.Unit, s.Suppliers[0]));
                slip.GetProperty("slip").GetProperty("status").GetString().Should().Be("PENDING", "ngưỡng mặc định 0 = mọi phiếu qua người duyệt");
            }
            using (var f = new InMemoryApiFactory())
            {
                f.Settings["BusinessRules:PurchaseSlipAutoApproveMaxAmount"] = "100000";
                f.Clock.FixedNow = Now;
                using var admin = f.CreateAuthorizedClient();
                var s = await f.SeedPricedAsync("PM3B", 1, 1);
                (await admin.CreateSlipAsync(new SlipLine(s.Ingredients[0], D2, 5m, s.Unit, s.Suppliers[0]))).GetProperty("slip").GetProperty("status").GetString().Should().Be("APPROVED");
                (await admin.CreateSlipAsync(new SlipLine(s.Ingredients[0], D3, 50m, s.Unit, s.Suppliers[0]))).GetProperty("slip").GetProperty("status").GetString().Should().Be("PENDING", "500.000 đ > ngưỡng");
            }
        }

        [Fact]
        public async Task Request_from_warehouse_is_a_source_on_the_plan_and_is_not_counted_twice()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            using var admin = f.CreateAuthorizedClient();
            var s = await f.SeedPricedAsync("PM4", 1, 1);
            Guid pr = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.PurchaseRequest.Add(new PurchaseRequest { Id = pr, RequestNumber = "PH-PM4", RequestNo = "PH-PM4", RequestDate = Now.Date, RequiredDate = D2, Status = "Draft", Note = "[DEMO] Dưới ngưỡng an toàn (Kho hôm nay)" });
                db.PurchaseRequestLine.Add(new PurchaseRequestLine { Id = Guid.NewGuid(), PurchaseRequestId = pr, IngredientId = s.Ingredients[0], Quantity = 10m, UnitId = s.Unit, UomId = s.Unit, RequiredDate = D2 });
                return Task.CompletedTask;
            });
            (await admin.PostFormAsync("/api/PurchaseRequest/Submit", ("Id", pr))).Fail("phiếu mua");

            JsonElement Cell(JsonElement plan) => plan.GetProperty("listRow").EnumerateArray().Single(r => r.GetProperty("ingredientId").GetGuid() == s.Ingredients[0])
                .GetProperty("listCell").EnumerateArray().Single(c => c.GetProperty("date").GetDateTime() == D2);
            var cell = Cell((await admin.GetResultAsync("/api/PurchasePlan/GetWeekPlan")).Ok());
            (cell.GetProperty("short").GetDecimal(), cell.GetProperty("status").GetString(), cell.GetProperty("listRequest").GetArrayLength()).Should().Be((10m, "SHORT", 1));
            var draft = (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchasePlan/GetSlipDraft", new { scope = "ALL" }))).Ok();
            draft.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("ingredientId").GetGuid() == s.Ingredients[0]).GetProperty("quantity").GetDecimal().Should().Be(10m);

            var slip = await admin.CreateSlipAsync(new SlipLine(s.Ingredients[0], D2, 10m, s.Unit, s.Suppliers[0]));
            cell = Cell((await admin.GetResultAsync("/api/PurchasePlan/GetWeekPlan")).Ok());
            (cell.GetProperty("short").GetDecimal(), cell.GetProperty("pending").GetDecimal(), cell.GetProperty("status").GetString()).Should().Be((0m, 10m, "PENDING"));
            (await admin.DecideSlipAsync(slip.SlipId(), true)).Ok();
            cell = Cell((await admin.GetResultAsync("/api/PurchasePlan/GetWeekPlan")).Ok());
            (cell.GetProperty("short").GetDecimal(), cell.GetProperty("approved").GetDecimal(), cell.GetProperty("status").GetString()).Should().Be((0m, 10m, "OK"), "yêu cầu + đơn không cộng hai lần");
        }

        [Fact]
        public async Task Every_manual_way_to_create_or_edit_a_purchase_order_is_blocked()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            using var admin = f.CreateAuthorizedClient();
            var s = await f.SeedPricedAsync("PM5", 1, 1);
            Guid pr = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.PurchaseRequest.Add(new PurchaseRequest { Id = pr, RequestNumber = "PH-PM5", RequestNo = "PH-PM5", RequestDate = Now.Date, RequiredDate = D2, Status = "Approved" });
                db.PurchaseRequestLine.Add(new PurchaseRequestLine { Id = Guid.NewGuid(), PurchaseRequestId = pr, IngredientId = s.Ingredients[0], Quantity = 10m, UnitId = s.Unit, UomId = s.Unit });
                return Task.CompletedTask;
            });
            (await admin.PostFormAsync("/api/PurchaseRequest/ConvertToPurchaseOrder", ("Id", pr))).Fail("phiếu mua");
            (await admin.PostFormAsync("/api/PurchaseOrder/Insert", ("SupplierId", s.Suppliers[0]), ("ExpectedDeliveryDate", D2.ToString("yyyy-MM-dd")))).Fail("phiếu mua");
            var detail = await admin.CreateApprovedSlipAsync(new SlipLine(s.Ingredients[0], D2, 3m, s.Unit, s.Suppliers[0]));
            var po = (await PosAsync(f, s.Suppliers[0])).Single();
            (await admin.PostFormAsync("/api/PurchaseOrder/Submit", ("Id", po.Id))).Fail("phiếu mua");
            (await LegacyResult.ReadAsync(await admin.PutAsJsonAsync("/api/PurchaseOrder/UpdateLines", new { id = po.Id, listLine = new[] { new { ingredientId = s.Ingredients[0], quantity = 9m } } }))).Fail("phiếu mua");
            (await f.QueryAsync(db => db.PurchaseOrder.CountAsync(p => !p.IsDeleted))).Should().Be(1);
            detail.GetProperty("slip").GetProperty("status").GetString().Should().Be("APPROVED");
        }
    }
}

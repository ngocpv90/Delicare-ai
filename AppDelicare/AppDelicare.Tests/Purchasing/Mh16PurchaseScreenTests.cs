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
    /// MH-1.6 (D-217 c): màn Mua hàng – tab Tất cả · Chờ duyệt · Cần gửi NCC · NCC trễ hẹn (GetSlips Tab + GetSlipTabs); chi tiết phiếu mang trạng thái đơn mua
    /// (gửi / xác nhận / trễ / đã nhận) để thao tác tại chỗ; Hẹn lại ngày giao (chỉ đổi ngày dự kiến, lý do bắt buộc, AuditChange); quyền: vai chỉ Xem đơn mua không ghi được.
    /// </summary>
    public class Mh16PurchaseScreenTests
    {
        private static readonly DateTime Now = new(2027, 3, 1, 9, 0, 0);
        private static readonly DateTime D2 = Now.Date.AddDays(2);

        private static async Task<(InMemoryApiFactory F, HttpClient Admin, Guid SlipId, PurchaseOrder Po)> ApprovedAsync()
        {
            var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            var s = await f.SeedPricedAsync("M16" + Guid.NewGuid().ToString("N")[..4], 1, 1);
            var admin = f.CreateAuthorizedClient();
            var slip = await admin.CreateApprovedSlipAsync(new SlipLine(s.Ingredients[0], D2, 40m, s.Unit, s.Suppliers[0]));
            var po = await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.SupplierId == s.Suppliers[0] && !p.IsDeleted));
            return (f, admin, slip.SlipId(), po);
        }

        private static async Task<List<Guid>> SlipIdsAsync(HttpClient c, string tab)
        {
            var r = await c.GetResultAsync("/api/PurchaseRequest/GetSlips?Page=1&PageSize=50&Tab=" + tab);
            r.Code.Should().Be(200, r.Message);
            return [.. r.ListData.EnumerateArray().Select(x => x.GetProperty("id").GetGuid())];
        }

        private static async Task<JsonElement> GroupAsync(HttpClient c, Guid slipId)
            => (await c.GetResultAsync("/api/PurchaseRequest/GetSlip?id=" + slipId)).Ok().Groups().Single();

        [Fact]
        public async Task Tabs_follow_order_state_send_then_late_and_detail_carries_order_fields()
        {
            var (f, admin, slipId, po) = await ApprovedAsync();
            using var _ = f; using var __ = admin;

            (await SlipIdsAsync(admin, "SEND")).Should().Contain(slipId, "đơn đã duyệt chưa gửi NCC → Cần gửi NCC");
            (await SlipIdsAsync(admin, "PENDING")).Should().NotContain(slipId);
            var row = (await admin.GetResultAsync("/api/PurchaseRequest/GetSlips?Page=1&PageSize=50")).ListData.EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == slipId);
            row.GetProperty("toSendCount").GetInt32().Should().Be(1);
            row.TryGetProperty("sourceName", out var srcName).Should().BeTrue("cột Lập từ (phiếu lập không ghi nguồn → trống)");
            var tabs = (await admin.GetResultAsync("/api/PurchaseRequest/GetSlipTabs")).Ok();
            tabs.GetProperty("toSend").GetInt32().Should().BeGreaterThanOrEqualTo(1);

            var g = await GroupAsync(admin, slipId);
            g.GetProperty("purchaseOrderId").GetGuid().Should().Be(po.Id);
            g.GetProperty("sendKind").GetString().Should().Be("NEW");
            g.GetProperty("orderStatus").GetString().Should().Be("Approved");

            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseOrder/MarkSentGroup", new { listPurchaseOrderId = new[] { po.Id }, channel = "ZALO", note = "[DEMO]" }))).Ok();
            (await SlipIdsAsync(admin, "SEND")).Should().NotContain(slipId, "đã gửi NCC thì rời tab Cần gửi NCC");
            g = await GroupAsync(admin, slipId);
            g.GetProperty("orderStatus").GetString().Should().Be("Sent");
            g.GetProperty("sendKind").ValueKind.Should().Be(JsonValueKind.Null);
            g.GetProperty("sentAt").ValueKind.Should().NotBe(JsonValueKind.Null);
            g.GetProperty("isLate").GetBoolean().Should().BeFalse();

            (await admin.PostFormAsync("/api/PurchaseOrder/MarkSupplierConfirmed", ("Id", po.Id))).Ok();
            (await GroupAsync(admin, slipId)).GetProperty("orderStatusName").GetString().Should().Be("NCC đã xác nhận");

            // Quá ngày giao chưa nhận → NCC trễ hẹn.
            f.Clock.FixedNow = D2.AddDays(1).AddHours(8);
            (await SlipIdsAsync(admin, "LATE")).Should().Contain(slipId);
            (await GroupAsync(admin, slipId)).GetProperty("isLate").GetBoolean().Should().BeTrue();
            (await admin.GetResultAsync("/api/PurchaseRequest/GetSlipTabs")).Ok().GetProperty("late").GetInt32().Should().BeGreaterThanOrEqualTo(1);
        }

        [Fact]
        public async Task Reschedule_needs_reason_and_future_date_changes_only_delivery_day_and_is_audited()
        {
            var (f, admin, slipId, po) = await ApprovedAsync();
            using var _ = f; using var __ = admin;
            (await LegacyResult.ReadAsync(await admin.PostAsJsonAsync("/api/PurchaseOrder/MarkSentGroup", new { listPurchaseOrderId = new[] { po.Id }, channel = "ZALO", note = "[DEMO]" }))).Ok();
            DateTime newDay = D2.AddDays(2);

            (await admin.PostFormAsync("/api/PurchaseOrder/Reschedule", ("Id", po.Id), ("ExpectedDate", newDay), ("Reason", "  "))).Fail("lý do");
            (await admin.PostFormAsync("/api/PurchaseOrder/Reschedule", ("Id", po.Id), ("ExpectedDate", newDay), ("Reason", "ab"))).Fail("lý do");
            (await admin.PostFormAsync("/api/PurchaseOrder/Reschedule", ("Id", po.Id), ("ExpectedDate", Now.Date.AddDays(-1)), ("Reason", "NCC hẹn lại"))).Fail("trước hôm nay");
            (await admin.PostFormAsync("/api/PurchaseOrder/Reschedule", ("Id", po.Id), ("ExpectedDate", D2), ("Reason", "NCC hẹn lại"))).Fail("trùng");

            var before = await f.QueryAsync(db => db.PurchaseOrderLine.AsNoTracking().Where(l => l.PurchaseOrderId == po.Id && !l.IsDeleted).Select(l => l.Quantity).ToListAsync());
            var ok = await admin.PostFormAsync("/api/PurchaseOrder/Reschedule", ("Id", po.Id), ("ExpectedDate", newDay), ("Reason", "[DEMO] NCC xe hỏng"));
            ok.Ok();
            ok.Message.Should().Contain(newDay.ToString("dd/MM/yyyy"));
            var after = await f.QueryAsync(db => db.PurchaseOrder.AsNoTracking().SingleAsync(p => p.Id == po.Id));
            after.ExpectedDeliveryDate!.Value.Date.Should().Be(newDay);
            after.Status.Should().Be("Sent", "hẹn lại không đổi trạng thái");
            after.Note.Should().Contain("Hẹn lại ngày giao").And.Contain("NCC xe hỏng");
            (await f.QueryAsync(db => db.PurchaseOrderLine.AsNoTracking().Where(l => l.PurchaseOrderId == po.Id && !l.IsDeleted).Select(l => l.Quantity).ToListAsync()))
                .Should().BeEquivalentTo(before, "không đổi số lượng");
            (await f.QueryAsync(db => db.AuditChange.AsNoTracking().CountAsync(a => a.IdChange == po.Id && a.Changes != null && a.Changes.Contains("ExpectedDeliveryDate"))))
                .Should().BeGreaterThan(0, "AuditChange ghi ai đổi ngày giao");

            // Chi tiết phiếu vẫn nhận ra đơn đã hẹn lại sang ngày khác.
            var g = await GroupAsync(admin, slipId);
            g.GetProperty("purchaseOrderId").GetGuid().Should().Be(po.Id);
            DateTime.Parse(g.GetProperty("orderDate").GetString()!).Date.Should().Be(newDay);
        }

        [Fact]
        public async Task Reschedule_rejects_orders_not_yet_approved_or_cancelled()
        {
            var (f, admin, _, po) = await ApprovedAsync();
            using var __f = f; using var __ = admin;
            (await admin.PostFormAsync("/api/PurchaseOrder/Cancel", ("Id", po.Id), ("Reason", "[DEMO] NCC không giao"))).Ok();
            (await admin.PostFormAsync("/api/PurchaseOrder/Reschedule", ("Id", po.Id), ("ExpectedDate", D2.AddDays(1)), ("Reason", "NCC hẹn lại"))).Fail();
        }

        [Fact]
        public async Task Po_view_only_role_reads_orders_but_cannot_write_and_buyer_without_po_right_can_act()
        {
            var (f, admin, _, po) = await ApprovedAsync();
            using var _f = f; using var __ = admin;
            Guid poOnly = await UserAsync(f, "OPSWH-M16", ("scm-po", false));
            Guid buyer = await UserAsync(f, "OPSSCM-M16", ("scm-purchase", true));
            using (var c = f.CreateAuthorizedClient(poOnly))
            {
                (await c.GetAsync("/api/PurchaseOrder/GetDetail?id=" + po.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
                (await c.GetAsync("/api/PurchaseRequest/GetSlips?Page=1&PageSize=5")).StatusCode.Should().Be(HttpStatusCode.Forbidden, "không có quyền Mua hàng – chỉ xem đơn mua");
                (await c.PostAsync("/api/PurchaseOrder/Reschedule", LegacyHttp.Form(("Id", po.Id), ("ExpectedDate", D2.AddDays(1)), ("Reason", "NCC hẹn lại")))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
                (await c.PostAsync("/api/PurchaseOrder/Cancel", LegacyHttp.Form(("Id", po.Id), ("Reason", "x x x")))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            }
            using (var c = f.CreateAuthorizedClient(buyer))
            {
                (await c.GetAsync("/api/PurchaseOrder/GetDetail?id=" + po.Id)).StatusCode.Should().Be(HttpStatusCode.OK, "Báo giảm ở chi tiết phiếu đọc dòng đơn");
                (await c.GetAsync("/api/PurchaseRequest/GetSlipTabs")).StatusCode.Should().Be(HttpStatusCode.OK);
                (await c.PostFormAsync("/api/PurchaseOrder/Reschedule", ("Id", po.Id), ("ExpectedDate", D2.AddDays(1)), ("Reason", "[DEMO] NCC hẹn lại"))).Ok();
            }
        }

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string code, params (string Screen, bool Edit)[] rights)
        {
            Guid u = Guid.NewGuid(), g = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = u, UserName = "uat." + code.ToLowerInvariant(), IsActive = true, AccountType = "INTERNAL" });
                db.UserGroup.Add(new UserGroup { Id = g, Name = code, Code = code });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = u, UserGroupId = g });
                foreach (var (screen, edit) in rights)
                {
                    string link = "#/" + screen;
                    var m = db.ObjectMenu.Local.FirstOrDefault(x => x.MetaLink == link) ?? await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == link);
                    if (m == null)
                    {
                        m = new ObjectMenu { Id = Guid.NewGuid(), Name = screen, MetaLink = link, LevelShow = 2, OrderShow = 1, IsActive = true };
                        db.ObjectMenu.Add(m);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = g, ObjectMenuId = m.Id, AllowAccess = true, AllowAdd = edit, AllowEdit = edit });
                }
            });
            return u;
        }
    }
}

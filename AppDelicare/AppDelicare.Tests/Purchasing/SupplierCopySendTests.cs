using System.Net;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Common;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AppDelicare.Tests.Purchasing
{
    /// <summary>
    /// KD-1.6 (D-165 l, o): gửi NCC kiểu sao chép – tin soạn sẵn, "Sao chép &amp; ghi đã gửi" (kênh, người, giờ) → "NCC đã xác nhận";
    /// dấu lưu ở IntegrationLog (GAP-PUR-13), không còn nút chỉ đổi trạng thái; thẻ việc Mua hàng theo trạng thái gửi / xác nhận.
    /// </summary>
    public class SupplierCopySendTests
    {
        private static readonly DateTime Today = new(2026, 12, 9), Day = Today.AddDays(1);

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, bool edit, params string[] links)
        {
            Guid userId = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = userId, UserName = "kd16-" + userId.ToString("N")[..6], PassWord = "!NO-LOGIN!", IsActive = true, AccountType = "INTERNAL" });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "KD16-" + group.ToString("N")[..6] });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = group });
                foreach (string link in links)
                {
                    var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(m => m.MetaLink == link);
                    if (menu == null)
                    {
                        menu = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, IsActive = true, LevelShow = 2 };
                        db.ObjectMenu.Add(menu);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = edit, AllowEdit = edit });
                }
            });
            return userId;
        }

        private static async Task<Guid> PoAsync(InMemoryApiFactory f, string status, string no = "PO-KD16-1")
        {
            Guid supplier = Guid.NewGuid(), po = Guid.NewGuid(), ing = Guid.NewGuid(), unit = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Supplier.Add(new Supplier { Id = supplier, Code = "NCC-KD16-" + no[^1], Name = "NCC Rau KD16", ContactPhone = "0901234567", Email = "rau@example.invalid" });
                db.Ingredient.Add(new Ingredient { Id = ing, Code = "NL-KD16-" + no[^1], Name = "Cải ngọt KD16" });
                db.UnitMeasure.Add(new UnitMeasure { Id = unit, Name = "kg" });
                db.PurchaseOrder.Add(new PurchaseOrder { Id = po, SupplierId = supplier, PurchaseOrderNumber = no, OrderDate = Today, ExpectedDeliveryDate = Day, Status = status, TotalAmount = 300000m });
                db.PurchaseOrderLine.Add(new PurchaseOrderLine { Id = Guid.NewGuid(), PurchaseOrderId = po, IngredientId = ing, Quantity = 12.5m, UnitId = unit, UomId = unit, UnitPrice = 24000m, LineAmount = 300000m });
                return Task.CompletedTask;
            });
            return po;
        }

        private static List<JsonElement> Tasks(JsonElement board) => board.GetProperty("listTask").EnumerateArray().ToList();

        [Fact]
        public async Task Copy_send_marks_sent_with_channel_then_supplier_confirms()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(15);
            Guid buyer = await UserAsync(f, true, "#/scm-purchase", "#/scm-po", "#/hr-my"); // PM-1 (D-180): thẻ việc Mua hàng theo quyền Sửa màn Mua hàng
            Guid po = await PoAsync(f, PurchaseOrderStatus.Approved);
            using var c = f.CreateAuthorizedClient(buyer);

            var text = (await c.GetResultAsync($"/api/PurchaseOrder/GetSendText?id={po}")).Ok();
            text.GetProperty("supplierPhone").GetString().Should().Be("0901234567");
            string msg = text.GetProperty("text").GetString()!;
            msg.Should().Contain("NCC Rau KD16").And.Contain("PO-KD16-1").And.Contain("Cải ngọt KD16: 12,5 kg").And.Contain("10/12/2026").And.Contain("300.000");
            text.GetProperty("sentAt").ValueKind.Should().Be(JsonValueKind.Null);

            var detail = (await c.GetResultAsync($"/api/PurchaseOrder/GetDetail?id={po}")).Ok();
            var acts = detail.GetProperty("allowedActions").EnumerateArray().Select(a => a.GetString()).ToList();
            acts.Should().Contain("copySend").And.NotContain("send", "KD-1.6: bỏ nút Gửi chỉ đổi trạng thái");

            Tasks((await c.GetResultAsync("/api/MyTask/GetMine")).Ok()).Single(t => t.GetProperty("kind").GetString() == "PO_TO_SEND")
                .GetProperty("actionLabel").GetString().Should().Be("Mở Gửi NCC", "PM-1.6: 1 thẻ / NCC × ngày giao mở tab Gửi NCC");

            (await c.PostFormAsync("/api/PurchaseOrder/MarkSent", ("Id", po), ("Channel", "FAX"))).Fail("Kênh gửi");
            var sent = (await c.PostFormAsync("/api/PurchaseOrder/MarkSent", ("Id", po), ("Channel", "ZALO"))).Ok();
            sent.GetProperty("purchaseOrder").GetProperty("status").GetString().Should().Be(PurchaseOrderStatus.Sent);
            sent.GetProperty("sentChannelName").GetString().Should().Be("Zalo");
            sent.GetProperty("sentByName").GetString().Should().StartWith("kd16-");
            sent.GetProperty("allowedActions").EnumerateArray().Select(a => a.GetString()).Should().Contain(["confirmSupplier", "copySend"]);
            var log = await f.QueryAsync(db => db.IntegrationLog.SingleAsync(l => l.OperationCode == PurchaseOrderSendLog.SentOperation));
            (log.CreatedBy, log.CorrelationId).Should().Be((buyer, po.ToString("N")));

            // Gửi lại (đơn đã gửi) chỉ ghi thêm lần gửi, không đổi trạng thái.
            f.Clock.FixedNow = Today.AddHours(16);
            var again = (await c.PostFormAsync("/api/PurchaseOrder/MarkSent", ("Id", po), ("Channel", "PHONE"))).Ok();
            again.GetProperty("sentChannelName").GetString().Should().Be("Điện thoại");
            (await f.QueryAsync(db => db.IntegrationLog.CountAsync(l => l.OperationCode == PurchaseOrderSendLog.SentOperation))).Should().Be(2);

            var card = Tasks((await c.GetResultAsync("/api/MyTask/GetMine")).Ok()).Single(t => t.GetProperty("kind").GetString() == "PO_SUPPLIER_CONFIRM");
            card.GetProperty("link").GetString().Should().StartWith("#/scm-purchase?tab=send");

            var ok = (await c.PostFormAsync("/api/PurchaseOrder/MarkSupplierConfirmed", ("Id", po))).Ok();
            ok.GetProperty("supplierConfirmedAt").ValueKind.Should().Be(JsonValueKind.String);
            ok.GetProperty("allowedActions").EnumerateArray().Select(a => a.GetString()).Should().NotContain("confirmSupplier");
            (await c.PostFormAsync("/api/PurchaseOrder/MarkSupplierConfirmed", ("Id", po))).Ok();
            (await f.QueryAsync(db => db.IntegrationLog.CountAsync(l => l.OperationCode == PurchaseOrderSendLog.ConfirmedOperation))).Should().Be(1, "bấm lại không ghi thêm");
            Tasks((await c.GetResultAsync("/api/MyTask/GetMine")).Ok()).Should().NotContain(t => t.GetProperty("kind").GetString() == "PO_SUPPLIER_CONFIRM", "NCC đã xác nhận → hết việc gọi NCC");
        }

        [Fact]
        public async Task Confirm_needs_a_sent_order_and_viewer_cannot_mark()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Today.AddHours(15);
            Guid buyer = await UserAsync(f, true, "#/scm-po"), viewer = await UserAsync(f, false, "#/scm-po");
            Guid draft = await PoAsync(f, PurchaseOrderStatus.Draft, "PO-KD16-2");
            using var c = f.CreateAuthorizedClient(buyer);
            (await c.PostFormAsync("/api/PurchaseOrder/MarkSupplierConfirmed", ("Id", draft))).Fail("chưa gửi");
            (await c.PostFormAsync("/api/PurchaseOrder/MarkSent", ("Id", draft))).Fail("chỉ ghi gửi");

            using var v = f.CreateAuthorizedClient(viewer);
            (await v.GetResultAsync($"/api/PurchaseOrder/GetSendText?id={draft}")).Ok();
            (await v.PostAsync("/api/PurchaseOrder/MarkSent", LegacyHttp.Form(("Id", draft)))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await v.PostAsync("/api/PurchaseOrder/MarkSupplierConfirmed", LegacyHttp.Form(("Id", draft)))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }
}

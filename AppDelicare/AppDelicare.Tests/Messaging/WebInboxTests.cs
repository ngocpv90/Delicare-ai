using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Messaging
{
    /// <summary>
    /// NOTIFY-WEB-1 (D-208 f): hộp Thông báo của tôi – OutboundMessage/GetMine chỉ trả tin kênh WEB gửi cho chính người đăng nhập;
    /// MarkRead chỉ đổi tin của mình (1 tin hoặc tất cả), không đụng tin người khác / kênh khác.
    /// </summary>
    public class WebInboxTests
    {
        private static readonly DateTime Now = new(2037, 4, 6, 9, 0, 0);

        private static OutboundMessage Msg(Guid channel, Guid? user, string type, string text, DateTime at, string key, string status = "Queued") => new()
        {
            Id = Guid.NewGuid(),
            IntegrationChannelId = channel,
            RecipientExternalId = user?.ToString(),
            MessageType = type,
            PayloadJson = JsonSerializer.Serialize(new { template = type, data = new { text, title = text }, level = "NORMAL", scope = "PERSONAL" }),
            QueuedAt = at,
            MessageStatus = status,
            IdempotencyKey = key + ":W" + (user ?? Guid.Empty).ToString("N"),
            CorrelationId = key,
        };

        private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

        [Fact]
        public async Task Inbox_returns_only_my_web_messages_and_mark_read_touches_only_mine()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            Guid web = Guid.NewGuid(), zalo = Guid.NewGuid(), me = Guid.NewGuid(), other = Guid.NewGuid();
            var mine1 = Msg(web, me, "MANUAL_TEXT", "Tồn gạo dưới mức tối thiểu", Now.AddHours(-1), "MINSTOCK:1");
            var mine2 = Msg(web, me, "MANUAL_TEXT", "Thực đơn tuần gửi duyệt", Now.AddHours(-2), "MENU_SUBMIT:2");
            var old = Msg(web, me, "MANUAL_TEXT", "Tin cũ quá 30 ngày", Now.AddDays(-40), "OLD:3");
            var cancelled = Msg(web, me, "MANUAL_TEXT", "Tin đã hủy", Now.AddHours(-3), "CAN:4", MessagingCode.Outbound.Cancelled);
            var theirs = Msg(web, other, "MANUAL_TEXT", "Tin của người khác", Now.AddHours(-1), "MINSTOCK:1");
            var otherChannel = Msg(zalo, me, "MANUAL_TEXT", "Tin kênh khác", Now.AddHours(-1), "Z:5");
            await f.SeedAsync(db =>
            {
                db.User.AddRange(new User { Id = me, UserName = "nb.toi", IsActive = true }, new User { Id = other, UserName = "nb.khac", IsActive = true });
                db.IntegrationChannel.AddRange(
                    new IntegrationChannel { Id = web, ChannelCode = MessagingCode.ChannelWeb, ProviderCode = MessagingCode.ProviderWeb, ChannelName = "Web", ChannelStatus = MessagingCode.StatusActive },
                    new IntegrationChannel { Id = zalo, ChannelCode = "ZALO_OA", ProviderCode = "ZALO", ChannelName = "Zalo", ChannelStatus = MessagingCode.StatusActive });
                db.OutboundMessage.AddRange(mine1, mine2, old, cancelled, theirs, otherChannel);
                return Task.CompletedTask;
            });
            using var c = f.CreateAuthorizedClient(me);

            var box = (await Json(await c.GetAsync("/api/OutboundMessage/GetMine"))).GetProperty("data");
            box.GetProperty("unread").GetInt32().Should().Be(2);
            var items = box.GetProperty("listItem").EnumerateArray().ToList();
            items.Select(i => i.GetProperty("id").GetGuid()).Should().Equal(mine1.Id, mine2.Id);   // mới nhất trước; không có tin cũ / hủy / người khác / kênh khác
            items[0].GetProperty("eventKey").GetString().Should().Be("MINSTOCK:1");                 // khóa sự kiện không kèm người nhận
            items[0].GetProperty("isRead").GetBoolean().Should().BeFalse();
            (items[0].GetProperty("title").GetString() + string.Join(" ", items[0].GetProperty("lines").EnumerateArray().Select(l => l.GetString())))
                .Should().Contain("Tồn gạo");

            // Đánh dấu tin của người khác → không tìm thấy, không đổi gì.
            var bad = await Json(await c.PostAsync("/api/OutboundMessage/MarkRead", new FormUrlEncodedContent(new Dictionary<string, string> { ["id"] = theirs.Id.ToString() })));
            bad.GetProperty("responseCode").GetInt32().Should().Be(400);

            var one = await Json(await c.PostAsync("/api/OutboundMessage/MarkRead", new FormUrlEncodedContent(new Dictionary<string, string> { ["id"] = mine1.Id.ToString() })));
            one.GetProperty("responseCode").GetInt32().Should().Be(200);
            one.GetProperty("data").GetInt32().Should().Be(1);
            (await Json(await c.GetAsync("/api/OutboundMessage/GetMine"))).GetProperty("data").GetProperty("unread").GetInt32().Should().Be(1);

            var all = await Json(await c.PostAsync("/api/OutboundMessage/MarkRead", new FormUrlEncodedContent(new Dictionary<string, string>())));
            all.GetProperty("data").GetInt32().Should().Be(1);

            var rows = await f.QueryAsync(db => db.OutboundMessage.AsNoTracking().ToListAsync());
            rows.Single(r => r.Id == mine1.Id).MessageStatus.Should().Be(MessagingCode.Outbound.Read);
            rows.Single(r => r.Id == mine2.Id).MessageStatus.Should().Be(MessagingCode.Outbound.Read);
            rows.Single(r => r.Id == theirs.Id).MessageStatus.Should().Be(MessagingCode.Outbound.Queued);
            rows.Single(r => r.Id == otherChannel.Id).MessageStatus.Should().Be(MessagingCode.Outbound.Queued);
            rows.Single(r => r.Id == old.Id).MessageStatus.Should().Be(MessagingCode.Outbound.Queued);
            rows.Single(r => r.Id == cancelled.Id).MessageStatus.Should().Be(MessagingCode.Outbound.Cancelled);
        }
    }
}

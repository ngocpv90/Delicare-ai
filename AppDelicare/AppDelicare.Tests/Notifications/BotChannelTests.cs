using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Tests.Integration;
using AppDelicare.WebApi.Security;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Notifications
{
    /// <summary>
    /// BOT-1.1 (D-62): API nội bộ BotChannel (khóa client X-Client-Key, outbox claim / mark, thử lại có giãn cách, notBefore, người nhận chặn kênh)
    /// + API web Retry / GetConversation + che bí mật ConfigJson. DB InMemory (song song: SQL Server test).
    /// BOT-OFF-5 (D-208): bỏ bot Telegram – BotChannel chỉ còn ClaimOutbound / MarkOutbound cho bot Zalo khách; không còn nhận update, claim tin vào,
    /// gửi tay, tin cùng sự việc. Tin hộp thư được nạp thẳng vào OutboundMessage.
    /// </summary>
    public class BotChannelTests : IClassFixture<InMemoryApiFactory>
    {
        public const string ClientKey = "test-messaging-client-key-0123456789";
        private static readonly Guid ZaloChannel = Guid.Parse("b0710000-0000-4000-8000-000000000003");
        private static readonly Guid LinkedUser = Guid.Parse("b0710000-0000-4000-8000-0000000000a1");
        private static readonly Guid BlockedUser = Guid.Parse("b0710000-0000-4000-8000-0000000000a2");
        private readonly InMemoryApiFactory _factory;

        public BotChannelTests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = new DateTime(2031, 5, 10, 9, 0, 0);
            _factory.Settings["Clients:MESSAGING:KeyHash"] = ClientKeyFilter.HashKey(ClientKey);
        }

        private async Task SeedAsync()
        {
            await _factory.SeedAsync(async db =>
            {
                if (await db.IntegrationChannel.AnyAsync(c => c.Id == ZaloChannel))
                {
                    return;
                }
                db.IntegrationChannel.Add(new IntegrationChannel { Id = ZaloChannel, ChannelCode = "ZALO_KH", ChannelName = "Zalo khách", ProviderCode = "ZALO", EnvironmentCode = "Development",
                    ChannelStatus = "Active", ConfigJson = """{"oaId":"-100123","webhookSecret":"s3cr3t","nested":{"apiKey":"k-1","radius":150}}""" });
                db.BotConfiguration.Add(new BotConfiguration { Id = Guid.NewGuid(), IntegrationChannelId = ZaloChannel, BotCode = "ZALO_KH", BotName = "Zalo khách", BotStatus = "Active" });
                db.UserExternalIdentity.AddRange(
                    new UserExternalIdentity { Id = Guid.NewGuid(), UserId = LinkedUser, IntegrationChannelId = ZaloChannel, ExternalUserId = "7001", LinkedAt = new DateTime(2031, 5, 1), IdentityStatus = "Active" },
                    new UserExternalIdentity { Id = Guid.NewGuid(), UserId = BlockedUser, IntegrationChannelId = ZaloChannel, ExternalUserId = "7002", LinkedAt = new DateTime(2031, 5, 1), IdentityStatus = "Active" });
            });
        }

        private HttpClient Bot(string? key = ClientKey)
        {
            var client = _factory.CreateClient();
            if (key != null)
            {
                client.DefaultRequestHeaders.Add(ClientKeyFilter.HeaderName, key);
            }
            return client;
        }

        private static async Task<LegacyResult> Post(HttpClient client, string action, object body)
            => await LegacyResult.ReadAsync(await client.PostAsJsonAsync("/api/BotChannel/" + action, body));

        [Fact]
        public async Task Internal_api_requires_client_key_not_user_token()
        {
            await SeedAsync();
            object body = new { botCode = "ZALO_KH", max = 1 };
            using (var none = Bot(null))
            {
                (await none.PostAsJsonAsync("/api/BotChannel/ClaimOutbound", body)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            }
            using (var wrong = Bot("sai-khoa"))
            {
                (await wrong.PostAsJsonAsync("/api/BotChannel/ClaimOutbound", body)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            }
            using (var user = _factory.CreateAuthorizedClient())
            {
                (await user.PostAsJsonAsync("/api/BotChannel/ClaimOutbound", body)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "JWT admin web không thay được khóa client");
            }
            using var ok = Bot();
            (await ok.PostAsJsonAsync("/api/BotChannel/ClaimOutbound", body)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task Outbox_claim_retry_backoff_and_blocked()
        {
            await SeedAsync();
            using var web = _factory.CreateAuthorizedClient();
            using var bot = Bot();
            DateTime start = _factory.Clock.FixedNow!.Value;
            Guid msgId = Guid.NewGuid(), blockedId = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.OutboundMessage.AddRange(
                    new OutboundMessage { Id = msgId, IntegrationChannelId = ZaloChannel, RecipientExternalId = "7001", IdempotencyKey = "BC:" + msgId.ToString("N"),
                        PayloadJson = """{"template":"MANUAL_TEXT","data":{"text":"Đơn hàng đã giao"}}""", QueuedAt = start, MessageStatus = "Queued" },
                    new OutboundMessage { Id = blockedId, IntegrationChannelId = ZaloChannel, RecipientExternalId = "7002", IdempotencyKey = "BC:" + blockedId.ToString("N"),
                        PayloadJson = """{"template":"MANUAL_TEXT","data":{"text":"Nhắc xác nhận suất"}}""", QueuedAt = start, MessageStatus = "Queued" });
                return Task.CompletedTask;
            });

            JsonElement[] Claim() => Post(bot, "ClaimOutbound", new { botCode = "ZALO_KH", max = 20 }).GetAwaiter().GetResult().ListData.EnumerateArray().ToArray();
            var first = Claim();
            first.Single(x => x.GetProperty("id").GetGuid() == msgId).GetProperty("botCode").GetString().Should().Be("ZALO_KH");
            first.Should().Contain(x => x.GetProperty("id").GetGuid() == blockedId);
            Claim().Should().NotContain(x => x.GetProperty("id").GetGuid() == msgId, "đang Sending");

            // Lỗi lần 1 → chờ 1 phút mới thử lại.
            (await Post(bot, "MarkOutbound", new { id = msgId, status = "Done" })).Fail("không hợp lệ");
            (await Post(bot, "MarkOutbound", new { id = msgId, status = "Failed", error = "timeout", httpStatus = 502 })).Ok();
            (await Post(bot, "MarkOutbound", new { id = msgId, status = "Sent" })).Fail("đang gửi");
            Claim().Should().NotContain(x => x.GetProperty("id").GetGuid() == msgId, "chưa tới giờ thử lại");
            _factory.Clock.FixedNow = start.AddMinutes(2);
            var retried = Claim().Single(x => x.GetProperty("id").GetGuid() == msgId);
            retried.GetProperty("retryCount").GetInt32().Should().Be(1);
            (await Post(bot, "MarkOutbound", new { id = msgId, status = "Sent", providerMessageId = "555" })).Ok();
            var msg = await _factory.QueryAsync(db => db.OutboundMessage.AsNoTracking().SingleAsync(m => m.Id == msgId));
            msg.MessageStatus.Should().Be("Sent");
            msg.ProviderMessageId.Should().Be("555");
            msg.SentAt.Should().Be(_factory.Clock.FixedNow);

            // Người nhận chặn kênh → Blocked, định danh Blocked, không gửi lại.
            (await Post(bot, "MarkOutbound", new { id = blockedId, status = "Blocked", error = "user blocked OA", httpStatus = 403 })).Ok();
            (await _factory.QueryAsync(db => db.OutboundMessage.AsNoTracking().SingleAsync(m => m.Id == blockedId))).MessageStatus.Should().Be("Blocked");
            (await _factory.QueryAsync(db => db.UserExternalIdentity.AsNoTracking().SingleAsync(i => i.UserId == BlockedUser))).IdentityStatus.Should().Be("Blocked");
            (await _factory.QueryAsync(db => db.UserExternalIdentity.AsNoTracking().SingleAsync(i => i.UserId == LinkedUser))).IdentityStatus.Should().Be("Active", "chỉ người chặn bị đổi");
            (await web.PostFormAsync("/api/OutboundMessage/Retry", ("id", blockedId))).Fail("Lỗi / Hủy");
            Claim().Should().NotContain(x => x.GetProperty("id").GetGuid() == blockedId, "Blocked không thử lại");
            _factory.Clock.FixedNow = start;

            // Hội thoại của user: tin ra đã gửi.
            var conv = (await web.GetResultAsync($"/api/OutboundMessage/GetConversation?UserId={LinkedUser}&BotCode=ZALO_KH")).Ok();
            conv.GetProperty("items").EnumerateArray().Should().Contain(x => x.GetProperty("id").GetGuid() == msgId && x.GetProperty("direction").GetString() == "OUT");
            (await web.GetResultAsync("/api/OutboundMessage/GetConversation")).Fail("Chọn định danh");
        }

        [Fact]
        public async Task Retry_exhausted_stops_and_not_before_is_respected()
        {
            await SeedAsync();
            using var bot = Bot();
            DateTime now = _factory.Clock.FixedNow!.Value;
            Guid exhausted = Guid.NewGuid(), later = Guid.NewGuid(), manualRetry = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.OutboundMessage.AddRange(
                    new OutboundMessage { Id = exhausted, IntegrationChannelId = ZaloChannel, RecipientExternalId = "8001", PayloadJson = "{}", QueuedAt = now.AddHours(-10),
                        MessageStatus = "Failed", RetryCount = 6, ModifiedDate = now.AddHours(-9) },
                    new OutboundMessage { Id = later, IntegrationChannelId = ZaloChannel, RecipientExternalId = "8001", QueuedAt = now,
                        PayloadJson = $$"""{"template":"SYSTEM_TEST","notBefore":"{{now.AddMinutes(30):yyyy-MM-ddTHH:mm:ss}}"}""", MessageStatus = "Queued" },
                    new OutboundMessage { Id = manualRetry, IntegrationChannelId = ZaloChannel, RecipientExternalId = "8001", PayloadJson = "{}", QueuedAt = now.AddHours(-10),
                        MessageStatus = "Failed", RetryCount = 6, ModifiedDate = now.AddHours(-9) });
                return Task.CompletedTask;
            });
            var ids = (await Post(bot, "ClaimOutbound", new { botCode = "ZALO_KH" })).ListData.EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).ToList();
            ids.Should().NotContain([exhausted, later, manualRetry]);
            _factory.Clock.FixedNow = now.AddMinutes(31);
            using var web = _factory.CreateAuthorizedClient();
            (await web.PostFormAsync("/api/OutboundMessage/Retry", ("id", manualRetry))).Ok();
            ids = (await Post(bot, "ClaimOutbound", new { botCode = "ZALO_KH" })).ListData.EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).ToList();
            ids.Should().Contain([later, manualRetry]).And.NotContain(exhausted);
            _factory.Clock.FixedNow = now;
        }

        [Fact]
        public async Task Channel_config_secrets_are_masked_and_kept_on_update()
        {
            await SeedAsync();
            using var web = _factory.CreateAuthorizedClient();
            var one = (await web.GetResultAsync($"/api/IntegrationChannel/GetById?id={ZaloChannel}")).Ok();
            string masked = one.GetProperty("configJson").GetString()!;
            masked.Should().NotContain("s3cr3t").And.NotContain("k-1").And.Contain("-100123").And.Contain("150");
            var all = await web.GetResultAsync("/api/IntegrationChannel/GetAllData");
            all.Ok();
            all.ListData.GetRawText().Should().NotContain("s3cr3t").And.NotContain("k-1");
            (await _factory.QueryAsync(db => db.IntegrationChannel.AsNoTracking().SingleAsync(c => c.Id == ZaloChannel))).ConfigJson.Should().Contain("s3cr3t", "đọc không ghi ngược bản đã che");

            // Form gửi lại bản đã che + đổi bán kính → bí mật giữ nguyên.
            string edited = masked.Replace("150", "200");
            (await web.PutFormAsync("/api/IntegrationChannel/Update", ("Id", ZaloChannel), ("ChannelCode", "ZALO_KH"), ("ChannelName", "Zalo khách"), ("ProviderCode", "ZALO"),
                ("EnvironmentCode", "Development"), ("ChannelStatus", "Active"), ("ConfigJson", edited))).Ok();
            string saved = (await _factory.QueryAsync(db => db.IntegrationChannel.AsNoTracking().SingleAsync(c => c.Id == ZaloChannel))).ConfigJson!;
            saved.Should().Contain("s3cr3t").And.Contain("k-1").And.Contain("200").And.NotContain(MessagingRulesMasked);
        }

        private const string MessagingRulesMasked = "***";

        [Fact]
        public async Task Integration_log_is_read_only()
        {
            using var web = _factory.CreateAuthorizedClient();
            var response = await web.PostAsync("/api/IntegrationLog/Insert", LegacyHttp.Form(("DirectionCode", "IN"), ("OperationCode", "X")));
            response.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
        }

        [Fact]
        public void Mask_json_hides_secret_keys_at_any_level()
        {
            AppDelicare.Services.Implement.Messaging.MessagingRules.MaskJson("""{"token":"a","list":[{"secretValue":"b"}],"name":"x"}""")
                .Should().Be("""{"token":"***","list":[{"secretValue":"***"}],"name":"x"}""");
            AppDelicare.Services.Implement.Messaging.MessagingRules.MaskJson("không phải json").Should().Be("***");
            MessagingCode.Outbound.Blocked.Should().Be("Blocked");
        }
    }
}

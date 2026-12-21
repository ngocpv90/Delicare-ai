using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Messaging
{
    /// <summary>
    /// PUSH-1 (D-208 f): máy nhận thông báo lưu ở UserExternalIdentity kênh FCM_WEB; vòng đẩy gửi tin Queued kênh WEB thuộc nhóm đẩy qua FCM
    /// (mẫu khác chỉ vào hộp), tôn trọng giờ yên lặng, mã máy hỏng → Revoked. Không gọi mạng thật (FcmTransportService.TestHandler).
    /// </summary>
    [Collection("WebPush")]
    public class WebPushTests
    {
        private static readonly DateTime Now = new(2037, 5, 4, 9, 0, 0);

        private sealed class FakeGoogle : HttpMessageHandler
        {
            public List<string> Sent { get; } = [];
            public HashSet<string> Dead { get; } = [];
            public int TokenCalls { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                string body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
                if (request.RequestUri!.Host == "oauth2.googleapis.com")
                {
                    TokenCalls++;
                    return Json(HttpStatusCode.OK, "{\"access_token\":\"tk\",\"expires_in\":3600}");
                }
                request.Headers.Authorization!.Parameter.Should().Be("tk");
                using var doc = JsonDocument.Parse(body);
                var message = doc.RootElement.GetProperty("message");
                string token = message.GetProperty("token").GetString()!;
                if (Dead.Contains(token))
                {
                    return Json(HttpStatusCode.NotFound, "{\"error\":{\"status\":\"NOT_FOUND\",\"details\":[{\"errorCode\":\"UNREGISTERED\"}]}}");
                }
                Sent.Add(token + "|" + message.GetProperty("data").GetProperty("title").GetString());
                return Json(HttpStatusCode.OK, "{\"name\":\"projects/p/messages/" + Sent.Count + "\"}");
            }

            private static HttpResponseMessage Json(HttpStatusCode code, string json) => new(code) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }

        private static OutboundMessage Msg(Guid channel, Guid user, string type, string title, DateTime at, DateTime? notBefore = null) => new()
        {
            Id = Guid.NewGuid(), IntegrationChannelId = channel, RecipientExternalId = user.ToString(), MessageType = type,
            PayloadJson = JsonSerializer.Serialize(new { template = type, data = new { title, detail = "Chi tiết", text = title }, level = "NORMAL", notBefore }),
            QueuedAt = at, MessageStatus = MessagingCode.Outbound.Queued, IdempotencyKey = Guid.NewGuid().ToString("N") + ":W" + user.ToString("N"), CorrelationId = "c-" + title,
        };

        private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
        private static FormUrlEncodedContent Form(params (string k, string v)[] f) => new(f.ToDictionary(x => x.k, x => x.v));

        [Fact]
        public async Task Register_device_then_dispatch_pushes_only_push_templates_and_revokes_dead_tokens()
        {
            using var rsa = RSA.Create(2048);
            string account = JsonSerializer.Serialize(new { client_email = "t@example.iam", private_key = rsa.ExportPkcs8PrivateKeyPem(), token_uri = "https://oauth2.googleapis.com/token" });
            var google = new FakeGoogle();
            FcmTransportService.TestHandler = google;
            try
            {
                using var f = new InMemoryApiFactory();
                f.Clock.FixedNow = Now;
                f.Settings["Firebase:ApiKey"] = "k";
                f.Settings["Firebase:VapidKey"] = "v";
                f.Settings["Firebase:ProjectId"] = "p";
                f.Settings["Firebase:ServiceAccountJson"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(account));
                Guid web = Guid.NewGuid(), fcm = Guid.NewGuid(), me = Guid.NewGuid(), noDevice = Guid.NewGuid();
                var task = Msg(web, me, "WORK_TASK_ASSIGNED", "Việc mới", Now.AddMinutes(-5));
                var boxOnly = Msg(web, me, "MENU_PUBLISHED", "Thực đơn đã phát hành", Now.AddMinutes(-4));
                var quiet = Msg(web, me, "WORK_TASK_NUDGE", "Nhắc việc", Now.AddMinutes(-3), Now.AddHours(2));
                var old = Msg(web, me, "WORK_TASK_ASSIGNED", "Việc cũ", Now.AddDays(-2));
                var stranger = Msg(web, noDevice, "WORK_TASK_ASSIGNED", "Việc người chưa bật máy", Now.AddMinutes(-5));
                await f.SeedAsync(db =>
                {
                    db.User.AddRange(new User { Id = me, UserName = "push.toi", IsActive = true }, new User { Id = noDevice, UserName = "push.khac", IsActive = true });
                    db.IntegrationChannel.Add(new IntegrationChannel { Id = web, ChannelCode = MessagingCode.ChannelWeb, ProviderCode = MessagingCode.ProviderWeb, ChannelName = "Web", ChannelStatus = MessagingCode.StatusActive });
                    db.OutboundMessage.AddRange(task, boxOnly, quiet, old, stranger);
                    return Task.CompletedTask;
                });
                using var c = f.CreateAuthorizedClient(me);

                // Chưa có kênh FCM_WEB → chưa bật.
                (await Json(await c.GetAsync("/api/OutboundMessage/GetPushConfig"))).GetProperty("data").GetProperty("enabled").GetBoolean().Should().BeFalse();
                (await Json(await c.PostAsync("/api/OutboundMessage/RegisterPush", Form(("token", "may-1"))))).GetProperty("responseCode").GetInt32().Should().Be(400);

                await f.SeedAsync(db =>
                {
                    db.IntegrationChannel.Add(new IntegrationChannel { Id = fcm, ChannelCode = WebPushService.ChannelFcmWeb, ProviderCode = WebPushService.ProviderFcm, ChannelName = "FCM", ChannelStatus = MessagingCode.StatusActive });
                    return Task.CompletedTask;
                });
                var cfg = (await Json(await c.GetAsync("/api/OutboundMessage/GetPushConfig"))).GetProperty("data");
                cfg.GetProperty("enabled").GetBoolean().Should().BeTrue();
                cfg.GetProperty("vapidKey").GetString().Should().Be("v");
                cfg.ToString().Should().NotContain("private_key").And.NotContain("serviceAccount");   // không lộ bí mật

                foreach (string t in new[] { "may-1", "may-chet", "may-1" })   // gửi lại cùng mã máy không thêm dòng
                {
                    (await Json(await c.PostAsync("/api/OutboundMessage/RegisterPush", Form(("token", t), ("deviceName", "Điện thoại Android"))))).GetProperty("responseCode").GetInt32().Should().Be(200);
                }
                (await Json(await c.PostAsync("/api/OutboundMessage/RegisterPush", Form(("token", new string('x', 300)))))).GetProperty("responseCode").GetInt32().Should().Be(400);
                (await f.QueryAsync(db => db.UserExternalIdentity.CountAsync(i => i.IntegrationChannelId == fcm))).Should().Be(2);

                google.Dead.Add("may-chet");
                using (var scope = f.Services.CreateScope())
                using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
                {
                    var r = await scope.ServiceProvider.GetRequiredService<IWebPushService>().DispatchAsync();
                    r.Sent.Should().Be(1);
                    r.BoxOnly.Should().Be(1);
                    r.Waiting.Should().Be(1);
                    r.RevokedDevices.Should().Be(1);
                    r.Failed.Should().Be(0);
                }
                google.Sent.Should().ContainSingle().Which.Should().StartWith("may-1|");
                google.TokenCalls.Should().Be(1);

                var rows = await f.QueryAsync(db => db.OutboundMessage.AsNoTracking().ToListAsync());
                rows.Single(x => x.Id == task.Id).MessageStatus.Should().Be(MessagingCode.Outbound.Sent);
                rows.Single(x => x.Id == task.Id).ProviderMessageId.Should().NotBeNullOrEmpty();
                rows.Single(x => x.Id == boxOnly.Id).MessageStatus.Should().Be(MessagingCode.Outbound.Sent);
                rows.Single(x => x.Id == boxOnly.Id).ProviderMessageId.Should().BeNull();
                rows.Single(x => x.Id == quiet.Id).MessageStatus.Should().Be(MessagingCode.Outbound.Queued);      // giờ yên lặng
                rows.Single(x => x.Id == old.Id).MessageStatus.Should().Be(MessagingCode.Outbound.Queued);        // ngoài cửa sổ đẩy – chỉ trong hộp
                rows.Single(x => x.Id == stranger.Id).MessageStatus.Should().Be(MessagingCode.Outbound.Queued);   // người chưa bật máy nào
                var devices = await f.QueryAsync(db => db.UserExternalIdentity.AsNoTracking().Where(i => i.IntegrationChannelId == fcm).ToListAsync());
                devices.Single(d => d.ExternalUserId == "may-chet").IdentityStatus.Should().Be(MessagingCode.Identity.Revoked);
                devices.Single(d => d.ExternalUserId == "may-1").IdentityStatus.Should().Be(MessagingCode.Identity.Active);

                // PUSH-2: tin thử – xếp 1 tin cho chính mình, vòng đẩy gửi dù mẫu MANUAL_TEXT bình thường chỉ vào hộp.
                var test = await Json(await c.PostAsync("/api/OutboundMessage/TestPush", Form()));
                test.GetProperty("responseCode").GetInt32().Should().Be(200);
                test.GetProperty("data").GetInt32().Should().Be(1);
                using (var scope = f.Services.CreateScope())
                using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
                {
                    (await scope.ServiceProvider.GetRequiredService<IWebPushService>().DispatchAsync()).Sent.Should().Be(1);
                }
                google.Sent.Should().HaveCount(2);
                google.Sent[1].Should().Contain("Tin thử");

                // Tắt thông báo trên máy → thu hồi; vòng sau không gửi gì thêm.
                (await Json(await c.PostAsync("/api/OutboundMessage/UnregisterPush", Form(("token", "may-1"))))).GetProperty("data").GetBoolean().Should().BeTrue();
                using (var scope = f.Services.CreateScope())
                using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(InMemoryApiFactory.UserId)))
                {
                    (await scope.ServiceProvider.GetRequiredService<IWebPushService>().DispatchAsync()).Sent.Should().Be(0);
                }
                google.Sent.Should().HaveCount(2);
                (await Json(await c.PostAsync("/api/OutboundMessage/TestPush", Form()))).GetProperty("responseCode").GetInt32().Should().Be(400);   // không còn máy nào
            }
            finally
            {
                FcmTransportService.TestHandler = null;
            }
        }
    }
}

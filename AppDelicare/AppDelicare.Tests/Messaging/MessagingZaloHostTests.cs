using System.Net;
using System.Xml.Linq;
using AppDelicare.Messaging;
using AppDelicare.Messaging.Channels.Zalo;
using AppDelicare.Messaging.Core;
using AppDelicare.Messaging.Core.Contracts;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AppDelicare.Tests.Messaging
{
    /// <summary>
    /// BOT-OFF-5 (D-208): container messaging chỉ còn Zalo OA khách – không ProjectReference / chuỗi DB, DTO hộp thư gửi đi khớp api,
    /// /health không còn bot Telegram, webhook <c>/tg/</c> đã gỡ, ZaloOutboundPump ghi Sent / Failed / Blocked qua BotChannel/MarkOutbound.
    /// </summary>
    public class MessagingZaloHostTests
    {
        private static readonly string MessagingDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "AppDelicare.Messaging"));

        [Fact]
        public void Project_has_no_project_reference_package_db_connection_or_telegram_code()
        {
            var csproj = XDocument.Load(Path.Combine(MessagingDir, "AppDelicare.Messaging.csproj"));
            csproj.Descendants("ProjectReference").Should().BeEmpty("messaging không tham chiếu Services / Data / Model (D-62)");
            csproj.Descendants("PackageReference").Should().BeEmpty("không thêm gói NuGet");
            File.ReadAllText(Path.Combine(MessagingDir, "appsettings.json")).Should().NotContainEquivalentOf("ConnectionStrings").And.NotContain("Telegram");
            var sources = Directory.EnumerateFiles(MessagingDir, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                .Select(File.ReadAllText).ToList();
            sources.Should().NotContain(s => s.Contains("SqlConnection") || s.Contains("ConnectionStrings"));
            sources.Should().NotContain(s => s.Contains("api.telegram.org") || s.Contains("TelegramClient"), "D-208: bỏ bot Telegram");
            Directory.Exists(Path.Combine(MessagingDir, "Channels", "Telegram")).Should().BeFalse();
        }

        [Theory]
        [InlineData(typeof(BotClaimRequest), typeof(AppDelicare.Model.Model.BotClaimRequest))]
        [InlineData(typeof(BotOutboundItemModel), typeof(AppDelicare.Model.Model.BotOutboundItemModel))]
        [InlineData(typeof(BotMarkOutboundRequest), typeof(AppDelicare.Model.Model.BotMarkOutboundRequest))]
        public void Contract_fields_match_api_model(Type messaging, Type model)
        {
            var api = model.GetProperties().ToDictionary(p => p.Name, p => p.PropertyType);
            foreach (var p in messaging.GetProperties())
            {
                api.Should().ContainKey(p.Name, $"{messaging.Name}.{p.Name} phải có ở {model.Name}");
                (Nullable.GetUnderlyingType(api[p.Name]) ?? api[p.Name]).Should().Be(Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType, $"{messaging.Name}.{p.Name} cùng kiểu");
            }
        }

        [Fact]
        public async Task Health_reports_zalo_only_and_telegram_webhook_is_gone()
        {
            var app = MessagingProgram.Build([], b =>
            {
                b.WebHost.UseTestServer();
                b.Services.RemoveAll<IHostedService>();
            });
            await app.StartAsync();
            try
            {
                var client = app.GetTestClient();
                string health = await client.GetStringAsync("/health");
                health.Should().Contain("\"zalo\":false").And.NotContain("bots").And.NotContainEquivalentOf("telegram");
                (await client.PostAsync("/tg/VH", new StringContent("{}"))).StatusCode.Should().Be(HttpStatusCode.NotFound, "webhook Telegram đã gỡ");
                (await client.PostAsync("/zalo/ZALO_KH", new StringContent("{}"))).StatusCode.Should().Be(HttpStatusCode.NotFound, "Zalo tắt mặc định");
            }
            finally
            {
                await app.StopAsync();
                await app.DisposeAsync();
            }
        }

        [Fact]
        public async Task Zalo_outbound_pump_marks_sent_failed_and_blocked()
        {
            var bot = new FakeOutbox();
            bot.Items.Add(new BotOutboundItemModel { Id = Guid.NewGuid(), BotCode = "ZALO_KH", RecipientExternalId = "u1", PayloadJson = """{"template":"MANUAL_TEXT","data":{"text":"Đơn DH-1 đã xác nhận"}}""" });
            bot.Items.Add(new BotOutboundItemModel { Id = Guid.NewGuid(), BotCode = "ZALO_KH", RecipientExternalId = "u2", PayloadJson = """{"template":"MANUAL_TEXT","data":{"text":"x"}}""" });
            bot.Items.Add(new BotOutboundItemModel { Id = Guid.NewGuid(), BotCode = "ZALO_KH", RecipientExternalId = "u3", PayloadJson = """{"template":"MANUAL_TEXT","data":{"text":"y"}}""" });
            bot.Items.Add(new BotOutboundItemModel { Id = Guid.NewGuid(), BotCode = "ZALO_KH", PayloadJson = "{}" });
            var zalo = new FakeZalo();
            var pump = new ZaloOutboundPump(bot, new FakeCustomerApi(), zalo, new StaticOptions(new ZaloOptions { Enabled = true }), NullLogger<ZaloOutboundPump>.Instance);

            (await pump.RunOnceAsync(default)).Should().Be(4);
            bot.ClaimedFor.Should().Be("ZALO_KH");
            zalo.Sent.Should().ContainSingle(s => s.To == "u1" && s.Text.Contains("Đơn DH-1 đã xác nhận"));
            bot.Marks.Select(m => m.Status).Should().Equal("Sent", "Failed", "Blocked", "Failed");
            bot.Marks[0].ProviderMessageId.Should().Be("m-u1");
            bot.Marks[3].Error.Should().Be("Thiếu người nhận");
        }

        private sealed class FakeOutbox : IBotChannelApi
        {
            public List<BotOutboundItemModel> Items { get; } = [];
            public List<BotMarkOutboundRequest> Marks { get; } = [];
            public string? ClaimedFor { get; private set; }

            public Task<List<BotOutboundItemModel>> ClaimOutboundAsync(string? botCode, int max, CancellationToken ct = default)
            {
                ClaimedFor = botCode;
                var list = Items.Take(max).ToList();
                Items.Clear();
                return Task.FromResult(list);
            }

            public Task MarkOutboundAsync(BotMarkOutboundRequest request, CancellationToken ct = default)
            {
                Marks.Add(request);
                return Task.CompletedTask;
            }
        }

        private sealed class FakeCustomerApi : ICustomerChannelApi
        {
            public Task<ApiResult<CustomerReplyDto>> HandleAsync(object request, CancellationToken ct = default) => throw new NotSupportedException();
            public Task<string?> AccessTokenAsync(CancellationToken ct = default) => Task.FromResult<string?>("token");
        }

        private sealed class FakeZalo : IZaloClient
        {
            public List<(string To, string Text)> Sent { get; } = [];

            public Task<ZaloSendResult> SendTextAsync(string accessToken, string userId, string text, CancellationToken ct = default)
            {
                if (userId == "u2")
                {
                    return Task.FromResult(new ZaloSendResult(false, null, "Zalo -1: lỗi tạm", false));
                }
                if (userId == "u3")
                {
                    return Task.FromResult(new ZaloSendResult(false, null, "Zalo -213: bỏ quan tâm", true));
                }
                Sent.Add((userId, text));
                return Task.FromResult(new ZaloSendResult(true, "m-" + userId, null, false));
            }
        }

        private sealed class StaticOptions(ZaloOptions value) : IOptionsMonitor<ZaloOptions>
        {
            public ZaloOptions CurrentValue => value;
            public ZaloOptions Get(string? name) => value;
            public IDisposable? OnChange(Action<ZaloOptions, string?> listener) => null;
        }
    }
}

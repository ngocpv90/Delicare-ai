using AppDelicare.Messaging.Channels.Zalo;
using AppDelicare.Messaging.Core;
using AppDelicare.Messaging.Options;
using Microsoft.Extensions.Options;

namespace AppDelicare.Messaging
{
    /// <summary>
    /// BOT-1.3 (D-62): container <c>messaging</c> – kênh tin nhắn ra ngoài. BOT-OFF-5 (D-208): bỏ bot Telegram, chỉ còn <b>Zalo OA</b> cho khách (AI-19).
    /// Kestrel: <c>POST /zalo/{botCode}</c> (webhook Zalo), <c>GET /health</c>; <c>dotnet AppDelicare.Messaging.dll --healthcheck</c> = gọi /health của chính nó
    /// (HEALTHCHECK Docker). Không chạm DB – mọi thứ qua api.
    /// </summary>
    public static class MessagingProgram
    {
        public static async Task<int> Main(string[] args)
        {
            if (args.Contains("--healthcheck"))
            {
                return await HealthCheckAsync();
            }
            var app = Build(args);
            await app.RunAsync();
            return 0;
        }

        /// <summary>Dựng host (test truyền <paramref name="configure"/> để thay api / Zalo giả, dùng TestServer).</summary>
        public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Logging.ClearProviders();
            builder.Logging.AddSimpleConsole(o => { o.SingleLine = true; o.TimestampFormat = "yyyy-MM-dd HH:mm:ss "; });
            builder.Services.Configure<MessagingHostOptions>(builder.Configuration.GetSection(MessagingHostOptions.Section));
            // AI-19 (D-06): Zalo OA – bot khách (mặc định tắt).
            builder.Services.Configure<ZaloOptions>(builder.Configuration.GetSection(ZaloOptions.Section));
            builder.Services.AddHttpClient<IZaloClient, ZaloClient>(c => c.Timeout = TimeSpan.FromSeconds(20));
            builder.Services.AddSingleton<ICustomerChannelApi, CustomerChannelApi>();
            builder.Services.AddHostedService<ZaloOutboundPump>();
            builder.Services.AddSingleton(TimeProvider.System);
            builder.Services.AddHttpClient<IDelicareApiClient, DelicareApiClient>(c => c.Timeout = TimeSpan.FromSeconds(30));
            builder.Services.AddSingleton<IBotChannelApi, BotChannelApi>();
            configure?.Invoke(builder);

            var app = builder.Build();
            app.MapPost("/zalo/{botCode}", ZaloWebhookEndpoint.HandleAsync);
            app.MapGet("/health", (IOptionsMonitor<MessagingHostOptions> host, IOptionsMonitor<ZaloOptions> zalo) => Results.Ok(new
            {
                status = "Healthy",
                zalo = zalo.CurrentValue.Enabled,
                clientKeyConfigured = !string.IsNullOrWhiteSpace(host.CurrentValue.ClientKey),
            }));
            return app;
        }

        private static async Task<int> HealthCheckAsync()
        {
            string url = (Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS") is { Length: > 0 } port ? $"http://localhost:{port.Split(';')[0]}" : "http://localhost:8080") + "/health";
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                return (await http.GetAsync(url)).IsSuccessStatusCode ? 0 : 1;
            }
            catch (Exception)
            {
                return 1;
            }
        }
    }
}

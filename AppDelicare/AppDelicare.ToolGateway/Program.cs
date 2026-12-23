using System.Text.Json;
using System.Text.RegularExpressions;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Services.Ioc;
using Autofac;
using Autofac.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using Serilog;
using Serilog.Context;

// AI-1 (D-133): AppDelicare.ToolGateway – cửa vào thứ ba (cạnh WebApi, Job) cho agent Hermes.
//   MCP  POST /mcp            (Streamable HTTP, không phiên – SDK ModelContextProtocol.AspNetCore 2.4.0)
//   REST POST /tools/{name}   (cùng bộ công cụ – Trung tâm agent, test, tools/agent-eval)
//   GET  /health              (Docker HEALTHCHECK)
//   POST /v1/chat/completions, GET /v1/models – AI-28.2: lõi trợ lý gọi thẳng Claude (AssistantEndpoints), thay Hermes
// Header: X-Agent-Code, X-Agent-Key (AI-2), X-On-Behalf-Of (mã định danh ngoài của người hỏi), X-Correlation-Id.
// KHÔNG truy cập CSDL riêng (không ngữ cảnh EF, không kết nối SQL): mọi công cụ gọi method Service (IAgentGatewayService). Chỉ mở trong mạng nội bộ Docker.
namespace AppDelicare.ToolGateway
{
    public class Program
    {
        public static void Main(string[] args)
        {
            string environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory, EnvironmentName = environment });
            builder.Configuration.Sources.Clear();
            // Sources.Clear() bỏ luôn nguồn ASPNETCORE_* mặc định → ASPNETCORE_HTTP_PORTS=8080 (Dockerfile) bị bỏ qua, app nghe localhost:5000
            // (healthcheck mãi "starting", Hermes không nối được /mcp). Nạp lại để cổng / URL theo biến môi trường.
            builder.Configuration.AddEnvironmentVariables(prefix: "ASPNETCORE_");
            builder.Configuration.SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.shared.json", optional: false)
                .AddJsonFile($"appsettings.shared.{environment}.json", optional: true)
                .AddJsonFile("toolgateway.json", optional: false)
                .AddJsonFile($"toolgateway.{environment}.json", optional: true);
            if (builder.Environment.IsDevelopment())
            {
                builder.Configuration.AddUserSecrets(typeof(Program).Assembly, optional: true);
            }
            builder.Configuration.AddEnvironmentVariables();
            builder.Configuration.AddCommandLine(args);
            builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory())
                .ConfigureContainer<ContainerBuilder>(b =>
                {
                    b.RegisterModule<DelicareServicesModule>();
                    // AI-28.2: model thật – chỉ toolgateway; nơi khác dùng AssistantModelService (chưa cấu hình).
                    // AI-SUB-2: chọn theo Agent:ModelAccess – ApiKey → SDK Anthropic (khóa API); Subscription (chỉ Development + localhost) → cầu nối Agent SDK trên máy dev.
                    b.RegisterType<AnthropicAssistantModel>().AsSelf().SingleInstance();
                    b.RegisterType<SubscriptionAssistantModel>().AsSelf().SingleInstance();
                    b.RegisterType<AssistantModelSelector>().As<IAssistantModel>().SingleInstance();
                })
                .UseSerilog((context, logger) => SerilogSetup.Configure(logger, context.Configuration));
            builder.Services.AddDelicareCore(builder.Configuration, builder.Environment.ContentRootPath);
            // AI-28.1 (D-214 f1): vé người hỏi (web:) và vé việc nền (job:) ký bằng Jwt:SigningKey – thiếu khóa thì mọi lời gọi bị từ chối; /health báo rõ.
            var signingConfig = builder.Configuration;
            builder.Services.AddHealthChecks().AddCheck("jwt-signing-key", () => string.IsNullOrWhiteSpace(signingConfig["Jwt:SigningKey"])
                ? Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Unhealthy("Thiếu Jwt__SigningKey – không kiểm được vé người hỏi")
                : Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy());
            builder.Services.AddMcpServer(o => o.ServerInfo = new Implementation { Name = "delicare-toolgateway", Version = AgentToolRegistry.Version })
                .WithHttpTransport(o => o.Stateless = true)
                .WithListToolsHandler(async (ctx, ct) =>
                {
                    var gateway = ctx.Services!.GetRequiredService<IAgentGatewayService>();
                    var (error, tools) = await gateway.ListToolsAsync(GatewayHttp.Request(ctx.Services!, null, default));
                    if (error.Status != 200)
                    {
                        throw new ModelContextProtocol.McpException((error.Code is { } ec ? $"[{ec}] " : string.Empty) + (error.Message ?? "Từ chối")); // AI-23.4: mã từ chối người hỏi
                    }
                    return new ListToolsResult
                    {
                        Tools = [.. tools.Select(t => new Tool { Name = t.Name, Description = t.Description, InputSchema = JsonDocument.Parse(t.InputSchemaJson).RootElement.Clone() })],
                    };
                })
                .WithCallToolHandler(async (ctx, ct) =>
                {
                    var gateway = ctx.Services!.GetRequiredService<IAgentGatewayService>();
                    var p = ctx.Params!;
                    var args = p.Arguments == null ? default : JsonSerializer.SerializeToElement(p.Arguments);
                    var result = await gateway.CallAsync(GatewayHttp.Request(ctx.Services!, p.Name, args));
                    return new CallToolResult
                    {
                        IsError = result.Status != 200,
                        Content = [new TextContentBlock { Text = result.Status == 200 ? AgentToolRegistry.Serialize(result.Data) : $"[{result.Status}{(result.Code is { } rc ? " " + rc : string.Empty)}] {result.Message}" }],
                    };
                });

            var app = builder.Build();
            {
                // AI-SUB-2: ghi rõ cách gọi model khi khởi động (Subscription sai môi trường / địa chỉ đã bị chuẩn hóa về ApiKey + cảnh báo ở ServiceRegistration).
                var ao = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<AppDelicare.Model.Option.AgentOptions>>().CurrentValue;
                Log.Information("[Assistant] cách gọi model: {Access:l}{Bridge:l}", ao.ModelAccess,
                    AppDelicare.Model.Option.AgentModelAccess.IsSubscription(ao) ? " – cầu nối " + ao.LocalSdkUrl + " (máy dev, 0 đ)" : string.Empty);
            }
            if (string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString(ConstantHelper.MainConnectionString)))
            {
                throw new InvalidOperationException("Thiếu ConnectionStrings:MainConnectionString (biến môi trường ConnectionStrings__MainConnectionString).");
            }
            app.Use(async (http, next) =>
            {
                string id = http.Request.Headers.TryGetValue(GatewayHttp.CorrelationHeader, out var v) && GatewayHttp.SafeId.IsMatch(v.ToString()) ? v.ToString() : Guid.NewGuid().ToString("N");
                http.Items[GatewayHttp.CorrelationHeader] = id;
                http.Response.Headers[GatewayHttp.CorrelationHeader] = id;
                using (LogContext.PushProperty("CorrelationId", id))
                {
                    await next();
                }
            });
            app.MapHealthChecks("/health");
            app.MapMcp("/mcp");
            AssistantEndpoints.Map(app); // AI-28.2: /v1/chat/completions + /v1/models
            app.MapPost("/tools/{name}", async (string name, HttpContext http, IAgentGatewayService gateway) =>
            {
                JsonElement args = default;
                if (http.Request.ContentLength is > 0 || http.Request.Headers.ContentType.ToString().Contains("json", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        args = (await JsonDocument.ParseAsync(http.Request.Body)).RootElement.Clone();
                    }
                    catch (JsonException)
                    {
                        return Results.Json(new { status = 400, message = "Tham số không phải JSON" }, statusCode: 400);
                    }
                }
                var result = await gateway.CallAsync(GatewayHttp.Request(http.RequestServices, name, args));
                return Results.Json(new { status = result.Status, code = result.Code, message = result.Message, data = result.Data }, statusCode: result.Status);
            });
            app.MapGet("/tools", async (HttpContext http, IAgentGatewayService gateway) =>
            {
                var (error, tools) = await gateway.ListToolsAsync(GatewayHttp.Request(http.RequestServices, null, default));
                return error.Status != 200 ? Results.Json(new { status = error.Status, code = error.Code, message = error.Message }, statusCode: error.Status)
                    : Results.Json(tools.Select(t => new { t.Name, t.Description, t.ScreenId, inputSchema = JsonDocument.Parse(t.InputSchemaJson).RootElement }));
            });
            app.Run();
        }
    }

    /// <summary>Đọc header của lời gọi (MCP hoặc REST) thành <see cref="AgentCallRequest"/>.</summary>
    public static partial class GatewayHttp
    {
        public const string CorrelationHeader = "X-Correlation-Id";
        public static readonly Regex SafeId = MakeSafeId();

        public static AgentCallRequest Request(IServiceProvider services, string? tool, JsonElement args)
        {
            var http = services.GetService<IHttpContextAccessor>()?.HttpContext;
            string? H(string name) => http != null && http.Request.Headers.TryGetValue(name, out var v) && v.Count > 0 ? v.ToString().Trim() : null;
            return new AgentCallRequest
            {
                AgentCode = H("X-Agent-Code"), AgentKey = H("X-Agent-Key"), OnBehalfOf = H("X-On-Behalf-Of"), Tool = tool ?? string.Empty, Arguments = args,
                CorrelationId = http?.Items[CorrelationHeader] as string,
            };
        }

        [GeneratedRegex("^[A-Za-z0-9._:-]{1,100}$")] // AI-11: khóa sự kiện AI-4 (INC:… / ALERT:…) dùng làm mã tương quan của luồng
        private static partial Regex MakeSafeId();
    }
}

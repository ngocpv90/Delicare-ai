using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Agent;
using Microsoft.Extensions.Options;

namespace AppDelicare.ToolGateway
{
    /// <summary>
    /// AI-28.2 (D-214 b): lõi trợ lý – CÙNG hợp đồng <c>AgentChat</c> đang gửi Hermes (kiểu OpenAI), để api chỉ đổi địa chỉ:
    ///   POST /v1/chat/completions  body {model, messages[{role, content}], user, stream:false}; header X-On-Behalf-Of (vé web: / job:), X-Agent-Code (mảng việc), X-Delicare-Screen (màn đang mở),
    ///                              X-Correlation-Id, Authorization: Bearer &lt;khóa nội bộ&gt; (bắt buộc khi biến Agent:Assistant:ChatKeyEnv có giá trị).
    ///   GET  /v1/models            trạng thái: 200 khi có khóa Claude, 503 khi chưa cấu hình (màn "trợ lý chưa sẵn sàng").
    /// Lỗi trả {error:{message, code}} với mã HTTP tương ứng (403 quyền / vé, 429 bận / hết ngân sách, 503 chưa có model, 504 quá giờ).
    /// </summary>
    public static class AssistantEndpoints
    {
        public static void Map(WebApplication app)
        {
            app.MapPost("/v1/chat/completions", async (HttpContext http, IAssistantChatService chat, IOptionsMonitor<AgentOptions> options) =>
            {
                if (!BearerOk(http, options.CurrentValue))
                {
                    return Error(401, "Thiếu hoặc sai khóa nội bộ", "KHOA_NOI_BO");
                }
                JsonElement body;
                try
                {
                    body = (await JsonDocument.ParseAsync(http.Request.Body, cancellationToken: http.RequestAborted)).RootElement.Clone();
                }
                catch (JsonException)
                {
                    return Error(400, "Nội dung không phải JSON", null);
                }
                if (body.TryGetProperty("stream", out var st) && st.ValueKind == JsonValueKind.True)
                {
                    return Error(400, "Chưa hỗ trợ trả lời dạng luồng (stream)", null);
                }
                var turns = new List<AssistantChatTurn>();
                if (body.TryGetProperty("messages", out var ms) && ms.ValueKind == JsonValueKind.Array)
                {
                    foreach (var m in ms.EnumerateArray())
                    {
                        string role = m.TryGetProperty("role", out var r) ? r.GetString() ?? string.Empty : string.Empty;
                        string text = m.TryGetProperty("content", out var c) ? c.ValueKind switch
                        {
                            JsonValueKind.String => c.GetString() ?? string.Empty,
                            JsonValueKind.Array => string.Concat(c.EnumerateArray().Where(p => p.TryGetProperty("text", out _)).Select(p => p.GetProperty("text").GetString())),
                            _ => string.Empty,
                        } : string.Empty;
                        turns.Add(new AssistantChatTurn { Role = role, Content = text }); // vai "system" từ bên gọi bị bỏ (History chỉ nhận user / assistant)
                    }
                }
                string? H(string name) => http.Request.Headers.TryGetValue(name, out var v) && v.Count > 0 ? v.ToString().Trim() : null;
                string? agent = H("X-Agent-Code");
                if (agent == null && body.TryGetProperty("model", out var md) && md.GetString() is { } mn && mn.StartsWith("delicare-", StringComparison.OrdinalIgnoreCase))
                {
                    agent = mn["delicare-".Length..];
                }
                var result = await chat.ChatAsync(new AssistantChatRequest
                {
                    AgentCode = agent, OnBehalfOf = H("X-On-Behalf-Of"), Messages = turns, CorrelationId = http.Items[GatewayHttp.CorrelationHeader] as string,
                    Screen = H("X-Delicare-Screen") is { Length: <= 60 } scr ? scr : null, // AI-28.4: màn đang mở → nạp sẵn chỉ dẫn mảng việc
                    WithFile = H("X-Delicare-File") == "1", // AI-29.6: câu hỏi kèm tệp → nạp công cụ tep_*
                    Tier = H("X-Delicare-Tier") is AssistantTiers.Deep or AssistantTiers.Top or AssistantTiers.Fast ? H("X-Delicare-Tier") : null, // AI-28.8: fast – chỉ model mặc định // AI-28.5: top – lõi kiểm lại quyền
                }, http.RequestAborted);
                if (result.Status != 200)
                {
                    return Error(result.Status, result.Message ?? "Từ chối", result.Code);
                }
                return Results.Json(new
                {
                    id = "chatcmpl-" + Guid.NewGuid().ToString("N")[..20],
                    @object = "chat.completion",
                    created = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    model = result.Model,
                    choices = new[] { new { index = 0, message = new { role = "assistant", content = result.Reply }, finish_reason = result.StopReason == "max_tokens" ? "length" : "stop" } },
                    usage = new
                    {
                        prompt_tokens = result.Usage.Input + result.Usage.CacheWrite + result.Usage.CacheRead, completion_tokens = result.Usage.Output,
                        cache_creation_input_tokens = result.Usage.CacheWrite, cache_read_input_tokens = result.Usage.CacheRead,
                    },
                    delicare = new { rounds = result.Rounds, tools = result.ToolCalls.Select(t => new { t.Name, t.Status }) },
                });
            });
            app.MapGet("/v1/models", (HttpContext http, IAssistantModel model, IOptionsMonitor<AgentOptions> options) =>
            {
                if (!BearerOk(http, options.CurrentValue))
                {
                    return Error(401, "Thiếu hoặc sai khóa nội bộ", "KHOA_NOI_BO");
                }
                if (!model.Available)
                {
                    return Error(503, "Trợ lý AI chưa được cấu hình khóa model", AssistantCodes.NoModel);
                }
                return Results.Json(new { @object = "list", data = new[] { new { id = "delicare-tro-ly", @object = "model", owned_by = "delicare" } } });
            });
        }

        private static IResult Error(int status, string message, string? code) => Results.Json(new { error = new { message, code } }, statusCode: status);

        /// <summary>Khóa nội bộ api → toolgateway: chỉ bắt buộc khi biến môi trường (tên ở Agent:Assistant:ChatKeyEnv) có giá trị. So thời gian cố định.</summary>
        public static bool BearerOk(HttpContext http, AgentOptions o)
        {
            string? expected = Environment.GetEnvironmentVariable(o.Assistant.ChatKeyEnv);
            if (string.IsNullOrEmpty(expected))
            {
                return true;
            }
            string auth = http.Request.Headers.Authorization.ToString();
            string given = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? auth[7..].Trim() : string.Empty;
            return CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(expected)), SHA256.HashData(Encoding.UTF8.GetBytes(given)));
        }
    }
}

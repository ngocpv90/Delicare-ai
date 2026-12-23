using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Agent;
using Microsoft.Extensions.Options;

namespace AppDelicare.ToolGateway
{
    /// <summary>
    /// AI-SUB-2: bản cài <see cref="IAssistantModel"/> thứ hai – CHỈ máy dev: gọi 1 lượt model qua cầu nối Claude Agent SDK trên máy
    /// (<c>tools/agent-sdk-bridge</c>, <c>POST {Agent:LocalSdkUrl}/model-turn</c>) bằng đăng nhập subscription của người dùng máy.
    /// Lõi (<see cref="AssistantChatService"/>) vẫn giữ quyền, số vòng, cắt kết quả, chuyển model, ghi chi phí: cầu nối chỉ trả chữ hoặc yêu cầu gọi công cụ,
    /// KHÔNG tự gọi ToolGateway. Model trả về ghi <c>subscription:&lt;model&gt;</c> → AgentCostService ghi 0 đ, không tính ngân sách / hạn mức.
    /// Chỉ dùng được khi Agent:ModelAccess = Subscription đã qua chốt Development + localhost (<see cref="AgentModelAccess.Normalize"/>), kiểm lại ở đây.
    /// </summary>
    public sealed class SubscriptionAssistantModel(IOptionsMonitor<AgentOptions> options) : IAssistantModel
    {
        /// <summary>Tên biến môi trường giữ Bearer gửi cầu nối (tùy chọn – cầu nối cùng đọc biến này).</summary>
        public const string BearerEnv = "AGENT_SDK_BEARER";

        private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan }; // thời gian chờ do lõi (CancellationToken)

        public bool Available => AgentModelAccess.IsSubscription(options.CurrentValue) && AgentModelAccess.IsLoopback(options.CurrentValue.LocalSdkUrl);

        public async Task<AssistantModelTurn> CreateAsync(AssistantModelRequest request, CancellationToken cancellationToken)
        {
            var o = options.CurrentValue;
            if (!Available)
            {
                throw new InvalidOperationException("Cầu nối subscription chỉ dùng trên máy dev (Development + localhost)");
            }
            using var msg = new HttpRequestMessage(HttpMethod.Post, o.LocalSdkUrl.Trim().TrimEnd('/') + "/model-turn")
            {
                Content = new StringContent(Build(request).ToJsonString(), Encoding.UTF8, "application/json"),
            };
            if (Environment.GetEnvironmentVariable(BearerEnv) is { Length: > 0 } bearer)
            {
                msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            }
            using var res = await Http.SendAsync(msg, cancellationToken);
            string text = await res.Content.ReadAsStringAsync(cancellationToken);
            if (!res.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Cầu nối subscription trả {(int)res.StatusCode}: {AgentChatService.ErrorMessage(text) ?? "không rõ"}");
            }
            return Parse(text, request.Model);
        }

        /// <summary>Dựng thân gửi cầu nối (tách riêng để test): chỉ dẫn cố định / thay đổi, công cụ (JSON Schema), hội thoại dạng khối, cờ cho gọi công cụ.</summary>
        public static JsonObject Build(AssistantModelRequest request)
        {
            var tools = new JsonArray();
            foreach (var t in request.Tools)
            {
                tools.Add(new JsonObject
                {
                    ["name"] = t.Name, ["description"] = t.Description,
                    ["input_schema"] = JsonNode.Parse(string.IsNullOrWhiteSpace(t.InputSchemaJson) ? "{}" : t.InputSchemaJson),
                });
            }
            var messages = new JsonArray();
            foreach (var m in request.Messages)
            {
                var blocks = new JsonArray();
                foreach (var c in m.Content)
                {
                    switch (c.Kind)
                    {
                        case AssistantContent.TextKind when !string.IsNullOrEmpty(c.Text):
                            blocks.Add(new JsonObject { ["type"] = "text", ["text"] = c.Text });
                            break;
                        case AssistantContent.ToolUseKind:
                            blocks.Add(new JsonObject
                            {
                                ["type"] = "tool_use", ["id"] = c.ToolUseId, ["name"] = c.ToolName,
                                ["input"] = c.Input.ValueKind == JsonValueKind.Undefined ? new JsonObject() : JsonNode.Parse(c.Input.GetRawText()),
                            });
                            break;
                        case AssistantContent.ToolResultKind:
                            blocks.Add(new JsonObject { ["type"] = "tool_result", ["tool_use_id"] = c.ToolUseId, ["content"] = c.Result ?? string.Empty, ["is_error"] = c.IsError });
                            break;
                        // khối thô (thinking của SDK Anthropic) – không gửi cầu nối
                    }
                }
                if (blocks.Count > 0)
                {
                    messages.Add(new JsonObject { ["role"] = m.Role, ["content"] = blocks });
                }
            }
            return new JsonObject
            {
                ["model"] = request.Model, ["max_tokens"] = request.MaxTokens, ["effort"] = request.Effort,
                ["system_fixed"] = request.SystemFixed, ["system_dynamic"] = request.SystemDynamic,
                ["allow_tools"] = request.AllowTools, ["tools"] = tools, ["messages"] = messages,
            };
        }

        /// <summary>Đọc trả lời cầu nối → 1 lượt model. Tên model ghi <c>subscription:&lt;model&gt;</c> (0 đ).</summary>
        public static AssistantModelTurn Parse(string body, string requestedModel)
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var content = new List<AssistantContent>();
            if (root.TryGetProperty("content", out var cs) && cs.ValueKind == JsonValueKind.Array)
            {
                foreach (var b in cs.EnumerateArray())
                {
                    string type = b.TryGetProperty("type", out var ty) ? ty.GetString() ?? string.Empty : string.Empty;
                    if (type == "text" && b.TryGetProperty("text", out var tx) && tx.GetString() is { Length: > 0 } s)
                    {
                        content.Add(AssistantContent.OfText(s));
                    }
                    else if (type == "tool_use" && b.TryGetProperty("id", out var id) && b.TryGetProperty("name", out var nm))
                    {
                        var input = b.TryGetProperty("input", out var inp) && inp.ValueKind == JsonValueKind.Object ? inp.Clone() : JsonSerializer.SerializeToElement(new { });
                        content.Add(AssistantContent.OfToolUse(id.GetString() ?? string.Empty, nm.GetString() ?? string.Empty, input));
                    }
                }
            }
            long U(string name) => root.TryGetProperty("usage", out var u) && u.ValueKind == JsonValueKind.Object && u.TryGetProperty(name, out var v) && v.TryGetInt64(out long n) ? Math.Max(0, n) : 0;
            string stop = root.TryGetProperty("stop_reason", out var st) && st.GetString() is { Length: > 0 } sr ? sr : "end_turn";
            if (stop == "tool_use" && !content.Any(c => c.Kind == AssistantContent.ToolUseKind))
            {
                stop = "end_turn";
            }
            string model = root.TryGetProperty("model", out var md) && md.GetString() is { Length: > 0 } mm ? mm : requestedModel;
            return new AssistantModelTurn
            {
                StopReason = stop, Content = content, Model = AgentCostService.SubscriptionPrefix + model,
                Usage = new AssistantUsage(U("input_tokens"), U("cache_creation_input_tokens"), U("cache_read_input_tokens"), U("output_tokens")),
            };
        }
    }

    /// <summary>
    /// AI-SUB-2: chọn bản gọi model theo <c>Agent:ModelAccess</c> (đọc mỗi lượt): <c>ApiKey</c> (mặc định, mọi máy chủ) → <see cref="AnthropicAssistantModel"/>;
    /// <c>Subscription</c> (chỉ còn khi Development + LocalSdkUrl localhost – sai thì cấu hình đã tự về ApiKey + ghi cảnh báo) → <see cref="SubscriptionAssistantModel"/>.
    /// </summary>
    public sealed class AssistantModelSelector(AnthropicAssistantModel apiKey, SubscriptionAssistantModel subscription, IOptionsMonitor<AgentOptions> options) : IAssistantModel
    {
        public IAssistantModel Current => AgentModelAccess.IsSubscription(options.CurrentValue) && subscription.Available ? subscription : apiKey;

        public bool Available => Current.Available;

        public Task<AssistantModelTurn> CreateAsync(AssistantModelRequest request, CancellationToken cancellationToken) => Current.CreateAsync(request, cancellationToken);
    }
}

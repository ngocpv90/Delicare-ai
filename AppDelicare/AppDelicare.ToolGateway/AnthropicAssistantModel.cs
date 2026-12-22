using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Agent;
using Microsoft.Extensions.Options;

namespace AppDelicare.ToolGateway
{
    /// <summary>
    /// AI-28.2 (D-214 b, n): gọi Claude bằng SDK chính thức <c>Anthropic</c> (ghim bản trong csproj). Khóa đọc từ biến môi trường tên
    /// <c>Agent:Assistant:ApiKeyEnv</c> – CHỈ toolgateway có. Thứ tự gửi: công cụ → chỉ dẫn cố định (điểm đệm) → chỉ dẫn thay đổi → hội thoại (đệm tự động).
    /// </summary>
    public sealed class AnthropicAssistantModel(IOptionsMonitor<AgentOptions> options) : IAssistantModel
    {
        private readonly object _gate = new();
        private AnthropicClient? _client;
        private string? _clientKey;

        private string? Key => Environment.GetEnvironmentVariable(options.CurrentValue.Assistant.ApiKeyEnv) is { Length: > 0 } k ? k : null;

        public bool Available => Key != null;

        private AnthropicClient Client()
        {
            string key = Key ?? throw new InvalidOperationException("Chưa có khóa Claude");
            lock (_gate)
            {
                if (_client == null || _clientKey != key)
                {
                    _client = new AnthropicClient { ApiKey = key, MaxRetries = Math.Clamp(options.CurrentValue.Assistant.MaxRetries, 0, 5) };
                    _clientKey = key;
                }
                return _client;
            }
        }

        public async Task<AssistantModelTurn> CreateAsync(AssistantModelRequest request, CancellationToken cancellationToken)
        {
            var parameters = Build(request);
            var response = await Client().Messages.Create(parameters, cancellationToken);
            var content = new List<AssistantContent>();
            foreach (var block in response.Content)
            {
                if (block.TryPickText(out TextBlock? text))
                {
                    content.Add(AssistantContent.OfText(text.Text));
                }
                else if (block.TryPickToolUse(out ToolUseBlock? use))
                {
                    content.Add(AssistantContent.OfToolUse(use.ID, use.Name, JsonSerializer.SerializeToElement(use.Input), block.Json));
                }
                else
                {
                    content.Add(AssistantContent.OfRaw(block.Json)); // thinking / khối khác – gửi lại nguyên vẹn
                }
            }
            var u = response.Usage;
            return new AssistantModelTurn
            {
                StopReason = response.StopReason?.Raw() ?? "end_turn",
                Content = content,
                Usage = new AssistantUsage(u.InputTokens, u.CacheCreationInputTokens ?? 0, u.CacheReadInputTokens ?? 0, u.OutputTokens),
                Model = response.Model.Raw(),
            };
        }

        /// <summary>Dựng tham số gửi Claude – tách riêng để test kiểm thứ tự / điểm đệm không cần gọi mạng.</summary>
        public static MessageCreateParams Build(AssistantModelRequest request)
        {
            var tools = request.Tools.Select(t => (ToolUnion)new Tool { Name = t.Name, Description = t.Description, InputSchema = Schema(t.InputSchemaJson) }).ToList();
            var parameters = new MessageCreateParams
            {
                Model = request.Model,
                MaxTokens = request.MaxTokens,
                System = new List<TextBlockParam>
                {
                    new() { Text = request.SystemFixed, CacheControl = new CacheControlEphemeral() },
                    new() { Text = request.SystemDynamic },
                },
                Messages = request.Messages.Select(ToParam).ToList(),
                // Đệm tự động phần hội thoại – các vòng gọi công cụ sau đọc lại đệm của vòng trước.
                CacheControl = new CacheControlEphemeral(),
            };
            if (tools.Count > 0)
            {
                parameters = parameters with { Tools = tools };
                if (!request.AllowTools)
                {
                    parameters = parameters with { ToolChoice = new ToolChoiceNone() };
                }
            }
            // Haiku: tắt suy nghĩ (tra cứu – rẻ, nhanh). Model khác: để mặc định (thích ứng) – không gửi cấu hình bị 400.
            if (request.Model.StartsWith("claude-haiku", StringComparison.OrdinalIgnoreCase))
            {
                parameters = parameters with { Thinking = new ThinkingConfigDisabled() };
            }
            else if (request.Effort is { } effort)
            {
                // AI-28.5: model bậc trên – mức suy nghĩ theo cấu hình (Agent:Assistant:StrongEffort), giữ suy nghĩ thích ứng mặc định.
                Effort? e = effort switch { "low" => Effort.Low, "medium" => Effort.Medium, "high" => Effort.High, _ => null };
                if (e is { } ev)
                {
                    parameters = parameters with { OutputConfig = new OutputConfig { Effort = ev } };
                }
            }
            return parameters;
        }

        private static MessageParam ToParam(AssistantMessage m)
        {
            if (m.Role == "system")
            {
                // AI-28.4: tin hệ thống giữa cuộc (chỉ dẫn mảng việc) – kênh của hệ thống, khối system đầu giữ nguyên nên đệm không hỏng.
                return new SystemMessageParam { Content = string.Join("\n\n", m.Content.Where(c => c.Kind == AssistantContent.TextKind).Select(c => c.Text)) };
            }
            var blocks = new List<ContentBlockParam>();
            foreach (var c in m.Content)
            {
                switch (c.Kind)
                {
                    case AssistantContent.TextKind:
                        blocks.Add(new TextBlockParam { Text = c.Text ?? string.Empty });
                        break;
                    case AssistantContent.ToolUseKind when c.Raw is { } raw:
                        blocks.Add(new ContentBlockParam(raw));
                        break;
                    case AssistantContent.ToolUseKind:
                        blocks.Add(new ToolUseBlockParam { ID = c.ToolUseId!, Name = c.ToolName!, Input = Dict(c.Input) });
                        break;
                    case AssistantContent.ToolResultKind:
                        blocks.Add(new ToolResultBlockParam { ToolUseID = c.ToolUseId!, Content = c.Result ?? string.Empty, IsError = c.IsError });
                        break;
                    default:
                        if (c.Raw is { } r)
                        {
                            blocks.Add(new ContentBlockParam(r));
                        }
                        break;
                }
            }
            return m.Role == "assistant" ? new AssistantMessageParam { Content = blocks } : new UserMessageParam { Content = blocks };
        }

        private static Dictionary<string, JsonElement> Dict(JsonElement e)
            => e.ValueKind == JsonValueKind.Object ? e.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone()) : [];

        private static InputSchema Schema(string json)
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            var root = doc.RootElement;
            var props = root.TryGetProperty("properties", out var p) && p.ValueKind == JsonValueKind.Object
                ? p.EnumerateObject().ToDictionary(x => x.Name, x => x.Value.Clone()) : new Dictionary<string, JsonElement>();
            var required = root.TryGetProperty("required", out var r) && r.ValueKind == JsonValueKind.Array
                ? r.EnumerateArray().Select(x => x.GetString()!).Where(x => x != null).ToList() : [];
            return new InputSchema { Properties = props, Required = required };
        }
    }
}

using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AppDelicare.Data.Share;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Tests.Integration;
using AppDelicare.ToolGateway;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-SUB-2: thử trợ lý bằng subscription trên máy dev ĐI QUA LÕI. api không còn rẽ theo Agent:ModelAccess (luôn theo ChatBackend);
    /// toolgateway chọn IAssistantModel theo ModelAccess: ApiKey → SDK Anthropic · Subscription (chỉ Development + localhost) → cầu nối 1 lượt model
    /// (<c>POST {LocalSdkUrl}/model-turn</c>). Quyền, số vòng, chặn công cụ ngoài danh sách vẫn ở lõi với CẢ HAI cách gọi; lượt subscription ghi "subscription:&lt;model&gt;", 0 đ.
    /// </summary>
    [Collection(nameof(KhTest1.HermesStatusTests))] // Chat() ghi trạng thái tĩnh AgentHermesStatus
    public class AgentSubscriptionSub2Tests
    {
        private sealed class Monitor(AgentOptions value) : IOptionsMonitor<AgentOptions>
        {
            public AgentOptions CurrentValue => value;
            public AgentOptions Get(string? name) => value;
            public IDisposable? OnChange(Action<AgentOptions, string?> listener) => null;
        }

        /// <summary>Cầu nối giả: mỗi kết nối 1 yêu cầu (Connection: close), trả JSON theo kịch bản; ghi lại thân yêu cầu.</summary>
        internal sealed class FakeBridge : IDisposable
        {
            private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
            public List<JsonNode> Requests { get; } = [];
            public int Port { get; }

            public FakeBridge(Func<JsonNode, int, object> script)
            {
                _listener.Start();
                Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                _ = Task.Run(async () =>
                {
                    while (true)
                    {
                        TcpClient client;
                        try
                        {
                            client = await _listener.AcceptTcpClientAsync();
                        }
                        catch (Exception)
                        {
                            return;
                        }
                        using (client)
                        {
                            var stream = client.GetStream();
                            string raw = await ReadRequestAsync(stream);
                            int split = raw.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                            var body = JsonNode.Parse(raw[(split + 4)..])!;
                            object reply;
                            lock (Requests)
                            {
                                Requests.Add(body);
                                reply = script(body, Requests.Count);
                            }
                            byte[] payload = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(reply));
                            byte[] head = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n");
                            await stream.WriteAsync(head);
                            await stream.WriteAsync(payload);
                        }
                    }
                });
            }

            private static async Task<string> ReadRequestAsync(NetworkStream stream)
            {
                var buf = new byte[65536];
                var bytes = new List<byte>();
                int contentLength = -1, headerEnd = -1;
                while (true)
                {
                    int n = await stream.ReadAsync(buf);
                    if (n == 0)
                    {
                        break;
                    }
                    bytes.AddRange(buf.AsSpan(0, n).ToArray());
                    string s = Encoding.UTF8.GetString(bytes.ToArray());
                    if (headerEnd < 0 && (headerEnd = s.IndexOf("\r\n\r\n", StringComparison.Ordinal)) >= 0)
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(s[..headerEnd], @"Content-Length:\s*(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        contentLength = m.Success ? int.Parse(m.Groups[1].Value) : 0;
                    }
                    if (headerEnd >= 0 && bytes.Count - Encoding.UTF8.GetByteCount(s[..(headerEnd + 4)]) >= contentLength)
                    {
                        break;
                    }
                }
                return Encoding.UTF8.GetString(bytes.ToArray());
            }

            public string Url => $"http://127.0.0.1:{Port}/v1";

            public void Dispose() => _listener.Stop();

            public static object Use(string tool, object? args = null, string id = "tu1") => new
            {
                stop_reason = "tool_use", model = "claude-haiku-5-5",
                content = new object[] { new { type = "tool_use", id, name = tool, input = args ?? new { } } },
                usage = new { input_tokens = 100, output_tokens = 20, cache_creation_input_tokens = 0, cache_read_input_tokens = 0 },
            };

            public static object Text(string text) => new
            {
                stop_reason = "end_turn", model = "claude-haiku-5-5", content = new object[] { new { type = "text", text } },
                usage = new { input_tokens = 50, output_tokens = 10, cache_creation_input_tokens = 0, cache_read_input_tokens = 0 },
            };
        }

        [Theory]
        [InlineData("Production", "http://127.0.0.1:8650/v1")]
        [InlineData("Staging", "http://127.0.0.1:8650/v1")]
        [InlineData("Development", "http://10.0.0.9:8650/v1")]
        public void Toolgateway_falls_back_to_api_key_model_when_subscription_is_not_allowed(string env, string url)
        {
            var o = new AgentOptions { ModelAccess = AgentModelAccess.Subscription, LocalSdkUrl = url };
            AgentModelAccess.Normalize(o, env).Should().NotBeNull("có cảnh báo khi bỏ qua Subscription");
            var m = new Monitor(o);
            var selector = new AssistantModelSelector(new AnthropicAssistantModel(m), new SubscriptionAssistantModel(m), m);
            selector.Current.Should().BeOfType<AnthropicAssistantModel>($"{env} / {url}: luôn về khóa API");
        }

        [Fact]
        public void Toolgateway_uses_subscription_bridge_only_on_development_localhost()
        {
            var o = new AgentOptions { ModelAccess = AgentModelAccess.Subscription, LocalSdkUrl = "http://127.0.0.1:8650/v1" };
            AgentModelAccess.Normalize(o, "Development").Should().BeNull();
            var m = new Monitor(o);
            var selector = new AssistantModelSelector(new AnthropicAssistantModel(m), new SubscriptionAssistantModel(m), m);
            selector.Current.Should().BeOfType<SubscriptionAssistantModel>();
            selector.Available.Should().BeTrue("subscription không cần ANTHROPIC_API_KEY");
            o.LocalSdkUrl = "http://192.168.1.5:8650/v1"; // đổi nóng sang địa chỉ không phải máy này → không dùng cầu nối
            selector.Current.Should().BeOfType<AnthropicAssistantModel>();
            o.ModelAccess = AgentModelAccess.ApiKey;
            o.LocalSdkUrl = "http://127.0.0.1:8650/v1";
            selector.Current.Should().BeOfType<AnthropicAssistantModel>();
        }

        [Fact]
        public void Bridge_contract_build_and_parse()
        {
            var req = new AssistantModelRequest
            {
                Model = "claude-haiku-5-5", MaxTokens = 900, SystemFixed = "F", SystemDynamic = "D", AllowTools = false,
                Tools = [new AssistantToolSpec("get_ton_kho", "Tồn kho", "{\"type\":\"object\",\"properties\":{\"tu_khoa\":{\"type\":\"string\"}}}")],
                Messages =
                [
                    new AssistantMessage("user", [AssistantContent.OfText("Tồn cà chua?")]),
                    new AssistantMessage("assistant", [AssistantContent.OfToolUse("tu1", "get_ton_kho", JsonSerializer.SerializeToElement(new { tu_khoa = "cà chua" })), AssistantContent.OfRaw(JsonSerializer.SerializeToElement(new { type = "thinking" }))]),
                    new AssistantMessage("user", [AssistantContent.OfToolResult("tu1", "{\"ton\":3}", false)]),
                    new AssistantMessage("system", [AssistantContent.OfText("Chỉ dẫn mảng kho")]),
                ],
            };
            var b = SubscriptionAssistantModel.Build(req);
            b["allow_tools"]!.GetValue<bool>().Should().BeFalse();
            b["tools"]![0]!["input_schema"]!["properties"]!["tu_khoa"].Should().NotBeNull();
            b["messages"]!.AsArray().Should().HaveCount(4);
            b["messages"]![1]!["content"]!.AsArray().Should().ContainSingle("khối thô (thinking) không gửi cầu nối");
            b["messages"]![2]!["content"]![0]!["tool_use_id"]!.GetValue<string>().Should().Be("tu1");
            b["messages"]![3]!["role"]!.GetValue<string>().Should().Be("system");

            var t = SubscriptionAssistantModel.Parse(JsonSerializer.Serialize(FakeBridge.Use("get_ton_kho", new { tu_khoa = "x" }, "a1")), "claude-haiku-5-5");
            t.StopReason.Should().Be("tool_use");
            t.Model.Should().Be("subscription:claude-haiku-5-5");
            t.Content.Single().ToolName.Should().Be("get_ton_kho");
            t.Usage.Should().Be(new AssistantUsage(100, 0, 0, 20));
            SubscriptionAssistantModel.Parse("{\"stop_reason\":\"tool_use\",\"content\":[]}", "claude-sonnet-5-5").StopReason.Should().Be("end_turn", "không có khối tool_use → coi như trả lời xong");
        }

        [Fact]
        public async Task Dev_web_chat_with_subscription_goes_to_the_assistant_core_not_the_bridge()
        {
            var (port, body) = AgentCostChatAi13Tests.FakeHermes("Tồn kho hôm nay đủ dùng.");
            using var f = await AgentToolsAi3Tests.FactoryAsync(("Agent:ModelAccess", "Subscription"), ("Agent:LocalSdkUrl", "http://127.0.0.1:1/v1"),
                ("Agent:ChatBackend", "ToolGateway"), ("Agent:Assistant:Url", $"http://127.0.0.1:{port}"), ("Agent:HermesApiUrl", "http://127.0.0.1:1/v1"));
            f.CreateAuthorizedClient().Dispose();
            using (var scope = f.Services.CreateScope())
            using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(InMemoryApiFactory.UserId)))
            {
                scope.ServiceProvider.GetRequiredService<IOptions<AgentOptions>>().Value.ModelAccess.Should().Be("Subscription");
                var r = await scope.ServiceProvider.GetRequiredService<IAgentChatService>().Chat(new AgentChatRequest { Agent = "WH", Message = "Tồn kho hôm nay thế nào?", ForceAi = true });
                r.ResponseCode.Should().Be(200, r.ResponseMessage);
                r.Data!.Reply.Should().Contain("đủ dùng");
            }
            (await body).Should().StartWith("POST /v1/chat/completions ", "api hỏi lõi trợ lý (Agent:Assistant:Url), không gọi cầu nối LocalSdkUrl");
        }

        private static async Task<AssistantChatResult> AskAsync(InMemoryApiFactory f, IAssistantModel model, int maxRounds)
        {
            using var scope = f.Services.CreateScope();
            string ticket = AgentWebTicket.Issue(scope.ServiceProvider.GetRequiredService<IConfiguration>(), InMemoryApiFactory.UserId, DateTime.UtcNow);
            var svc = ActivatorUtilities.CreateInstance<AssistantChatService>(scope.ServiceProvider, model);
            return await svc.ChatAsync(new AssistantChatRequest
            {
                AgentCode = "WH", OnBehalfOf = ticket, Messages = [new AssistantChatTurn { Role = "user", Content = "Tồn kho hôm nay thế nào?" }], CorrelationId = "sub2-" + Guid.NewGuid().ToString("N")[..8],
            }, CancellationToken.None);
        }

        /// <summary>Cùng kịch bản cho 2 cách gọi: vòng 1 xin công cụ khách (ngoài quyền nội bộ), vòng 2 xin bao_chi_phi (công cụ hệ thống), vòng 3 xin công cụ thật, vòng cuối cấm gọi.</summary>
        private static object Script(bool allowTools, int n) => n switch
        {
            1 => FakeBridge.Use("khach_don_hang", null, "u1"),
            2 => FakeBridge.Use("bao_chi_phi", new { chi_phi = 999999 }, "u2"),
            3 => FakeBridge.Use("get_ton_kho", null, "u3"),
            _ => allowTools ? FakeBridge.Use("get_ton_kho", null, "u4") : FakeBridge.Text("Tồn kho đủ dùng."),
        };

        [Theory]
        [InlineData("ApiKey")]
        [InlineData("Subscription")]
        public async Task Out_of_permission_tools_are_blocked_by_the_core_for_both_model_access_modes(string access)
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync(("Agent:ModelAccess", access), ("Agent:Assistant:MaxRounds", "4"), ("Agent:Assistant:DefaultModel", "claude-haiku-5-5"),
                ("Agent:Assistant:StrongModel", "claude-haiku-5-5"), // không chuyển bậc – đếm vòng đúng kịch bản
                ("Agent:Pricing:claude-haiku-5-5:InputPerMTok", "0.10"), ("Agent:Pricing:claude-haiku-5-5:OutputPerMTok", "0.50"));
            f.CreateAuthorizedClient().Dispose();
            using var bridge = new FakeBridge((req, n) => Script(req["allow_tools"]!.GetValue<bool>(), n));
            IAssistantModel model;
            if (access == "Subscription")
            {
                using var s = f.Services.CreateScope();
                var o = s.ServiceProvider.GetRequiredService<IOptionsMonitor<AgentOptions>>().CurrentValue;
                o.ModelAccess.Should().Be("Subscription", "test chạy Development");
                o.LocalSdkUrl = bridge.Url;
                var m = new Monitor(o);
                model = new AssistantModelSelector(new AnthropicAssistantModel(m), new SubscriptionAssistantModel(m), m);
                ((AssistantModelSelector)model).Current.Should().BeOfType<SubscriptionAssistantModel>();
            }
            else
            {
                model = new AssistantCoreAi282Tests.FakeModel((req, n) =>
                {
                    var t = SubscriptionAssistantModel.Parse(JsonSerializer.Serialize(Script(req.AllowTools, n)), req.Model);
                    return Task.FromResult(new AssistantModelTurn { StopReason = t.StopReason, Content = t.Content, Usage = t.Usage, Model = req.Model });
                });
            }

            var r = await AskAsync(f, model, 4);
            r.Status.Should().Be(200, r.Message);
            r.Rounds.Should().Be(4, "số vòng do lõi quyết");
            r.Reply.Should().Be("Tồn kho đủ dùng.");
            r.ToolCalls.Where(t => t.Name is "khach_don_hang" or "bao_chi_phi").Should().HaveCount(2).And.OnlyContain(t => t.Status == 403, "lõi chặn công cụ ngoài danh sách");
            r.ToolCalls.Should().ContainSingle(t => t.Name == "get_ton_kho" && t.Status == 200);
            (await f.QueryAsync(db => db.IntegrationLog.CountAsync(l => l.OperationCode == "khach_don_hang" || l.OperationCode == "bao_chi_phi"))).Should().Be(0, "công cụ bị chặn không chạy");
            string cost = await f.QueryAsync(db => db.IntegrationLog.Where(l => l.OperationCode == AgentCostService.Operation).Select(l => l.ErrorMessage!).SingleAsync());
            cost.Should().NotContain("999999");

            if (access == "Subscription")
            {
                bridge.Requests.Should().HaveCount(4, "cầu nối chỉ chạy 1 lượt model mỗi lần lõi gọi");
                bridge.Requests.Select(q => q["allow_tools"]!.GetValue<bool>()).Should().Equal(true, true, true, false);
                var names = bridge.Requests[0]["tools"]!.AsArray().Select(t => t!["name"]!.GetValue<string>()).ToList();
                names.Should().Contain("get_ton_kho").And.NotContain(AssistantCodes.SystemTools).And.NotContain(n => n.StartsWith("khach_"), "danh sách công cụ do lõi lọc theo quyền");
                var results = bridge.Requests[3]["messages"]!.AsArray().SelectMany(m => m!["content"]!.AsArray()).Where(c => c!["type"]!.GetValue<string>() == "tool_result").ToList();
                results.Should().HaveCount(3, "kết quả công cụ (kể cả bị chặn) do lõi gửi lại cầu nối");
                results.Count(c => c!["is_error"]!.GetValue<bool>()).Should().Be(2);
                cost.Should().Contain("subscription:claude-haiku-5-5").And.Contain("\"Src\":\"SUB\"").And.Contain("\"Vnd\":0", "subscription ghi 0 đ – không tính ngân sách / hạn mức");
                (await f.QueryAsync(db => db.IntegrationLog.CountAsync(l => l.OperationCode == "get_ton_kho" && l.HttpStatus == 200))).Should().Be(1, "công cụ thật chạy ở lõi (ToolGateway service), không phải ở cầu nối");
            }
            else
            {
                cost.Should().Contain("\"Src\":\"PRICE\"").And.NotContain("subscription:");
            }
        }
    }
}

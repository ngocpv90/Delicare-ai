using AppDelicare.Data.Share;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-28.11 (D-214): công tắc <c>Agent:ChatBackend = ToolGateway | Hermes | Off</c> – chat web / bản tin / cảnh báo đi tới lõi trợ lý (toolgateway /v1),
    /// Hermes cũ hoặc tắt (chỉ câu nhanh); trạng thái "sẵn sàng" kiểm theo nơi đang chọn (lõi 503 = chưa sẵn sàng); Zalo luôn Hermes; AI-SUB-2: ModelAccess không đổi đường đi.
    /// </summary>
    [Collection(nameof(KhTest1.HermesStatusTests))] // dùng chung bộ nhớ trạng thái tĩnh AgentHermesStatus
    public class AgentChatBackendAi2811Tests : IDisposable
    {
        private readonly Func<string, Task<bool>> _core = AgentHermesStatus.CoreProber, _hermes = AgentHermesStatus.Prober;

        public AgentChatBackendAi2811Tests() => AgentHermesStatus.Reset();

        public void Dispose()
        {
            AgentHermesStatus.CoreProber = _core;
            AgentHermesStatus.Prober = _hermes;
            AgentHermesStatus.Reset();
        }

        private static AgentOptions O(string? backend, string url = "http://toolgateway:8080/")
        {
            var o = new AgentOptions { Enabled = true, HermesApiUrl = "http://hermes-vivi:8642/v1" };
            if (backend != null)
            {
                o.ChatBackend = backend;
            }
            o.Assistant.Url = url;
            o.HermesApiUrlByAgent["CSKH"] = "http://hermes-van-phong:8644/v1";
            return o;
        }

        [Fact]
        public void Chat_url_follows_the_backend_switch_and_zalo_stays_on_hermes()
        {
            AgentChatService.ChatUrl(O(null), "VIVI").Should().Be("http://toolgateway:8080/v1", "mặc định ToolGateway");
            AgentChatService.ChatUrl(O("toolgateway"), "KITCHEN").Should().Be("http://toolgateway:8080/v1", "một trợ lý – mọi mảng cùng 1 địa chỉ");
            AgentChatService.ChatUrl(O("ToolGateway", ""), "VIVI").Should().BeNull("chưa đặt Agent:Assistant:Url → tắt, chỉ câu nhanh");
            AgentChatService.ChatUrl(O("Hermes"), "VIVI").Should().Be("http://hermes-vivi:8642/v1");
            AgentChatService.ChatUrl(O("Off"), "VIVI").Should().BeNull();
            AgentChatService.ChatUrl(O("la-lung"), "VIVI").Should().Be("http://toolgateway:8080/v1", "giá trị lạ → ToolGateway");
            foreach (string b in new[] { "ToolGateway", "Hermes", "Off" })
            {
                AgentChatService.HermesUrl(O(b), "CSKH").Should().Be("http://hermes-van-phong:8644/v1", $"Zalo không theo công tắc ({b})");
            }
            var dev = O("ToolGateway");
            dev.ModelAccess = AgentModelAccess.Subscription;
            AgentChatService.ChatUrl(dev, "VIVI").Should().Be("http://toolgateway:8080/v1", "AI-SUB-2: máy dev dùng subscription vẫn hỏi lõi trợ lý (ModelAccess không đổi đường đi)");
            AgentChatService.IsCore(dev).Should().BeTrue();
            AgentChatService.IsCore(O("ToolGateway")).Should().BeTrue();
            AgentChatService.KeyEnv(O("ToolGateway")).Should().Be(O(null).Assistant.ChatKeyEnv);
            AgentChatService.KeyEnv(O("Hermes")).Should().Be(O(null).HermesApiKeyEnv);
        }

        [Fact]
        public async Task Readiness_is_checked_against_the_selected_backend()
        {
            var probed = new List<string>();
            AgentHermesStatus.Prober = u => { probed.Add("hermes:" + u); return Task.FromResult(true); };
            AgentHermesStatus.CoreProber = u => { probed.Add("core:" + u); return Task.FromResult(false); }; // lõi trả 503 (chưa có khóa model)
            var now = new DateTime(2026, 12, 23, 9, 0, 0);
            var core = await AgentHermesStatus.GetAsync(O("ToolGateway"), ["VIVI", "KITCHEN"], now);
            core.State.Should().Be("down");
            core.Message.Should().Be(AgentHermesStatus.DownMessage);
            probed.Should().Equal(["core:http://toolgateway:8080/v1"], "1 địa chỉ cho mọi mảng, thử bằng luật của lõi (chỉ 2xx là sẵn sàng)");
            AgentHermesStatus.Reset();
            probed.Clear();
            (await AgentHermesStatus.GetAsync(O("Hermes"), ["VIVI"], now)).State.Should().Be("on");
            probed.Should().Equal(["hermes:http://hermes-vivi:8642/v1"]);
            var off = await AgentHermesStatus.GetAsync(O("Off"), ["VIVI"], now);
            off.State.Should().Be("off");
            off.Message.Should().Be(AgentHermesStatus.OffMessage);
        }

        [Fact]
        public async Task Web_chat_goes_to_the_assistant_core_when_backend_is_toolgateway()
        {
            var (port, body) = AgentCostChatAi13Tests.FakeHermes("Tồn kho hôm nay 12 mặt hàng dưới ngưỡng an toàn.");
            using var f = await AgentToolsAi3Tests.FactoryAsync(("Agent:ChatBackend", "ToolGateway"), ("Agent:Assistant:Url", $"http://127.0.0.1:{port}"),
                ("Agent:HermesApiUrl", "http://127.0.0.1:1/v1"));
            f.CreateAuthorizedClient().Dispose();
            using (var scope = f.Services.CreateScope())
            using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(InMemoryApiFactory.UserId)))
            {
                var r = await scope.ServiceProvider.GetRequiredService<IAgentChatService>().Chat(new AgentChatRequest { Agent = "VIVI", Message = "Tồn kho hôm nay thế nào?", ForceAi = true });
                r.ResponseCode.Should().Be(200, r.ResponseMessage);
                r.Data!.Reply.Should().Contain("12 mặt hàng");
            }
            string raw = await body;
            raw.Should().StartWith("POST /v1/chat/completions ", "lõi trợ lý trong toolgateway – không qua Hermes");
            raw.Should().MatchRegex("(?i)X-On-Behalf-Of:\\s*web:", "vé người hỏi vẫn đi ở header");
        }

        [Fact]
        public async Task Off_backend_answers_with_quick_only_message_and_sends_nothing()
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync(("Agent:ChatBackend", "Off"), ("Agent:Assistant:Url", "http://127.0.0.1:1"));
            f.CreateAuthorizedClient().Dispose();
            using var scope = f.Services.CreateScope();
            using var _ = scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(InMemoryApiFactory.UserId));
            var r = await scope.ServiceProvider.GetRequiredService<IAgentChatService>().Chat(new AgentChatRequest { Agent = "VIVI", Message = "Phân tích lãi gộp tháng này giúp tôi", ForceAi = true });
            r.ResponseCode.Should().NotBe(200);
            r.ResponseMessage.Should().Be(AgentHermesStatus.OffMessage);
        }
    }
}

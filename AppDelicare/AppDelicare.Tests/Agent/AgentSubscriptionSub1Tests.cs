using System.Text.Json;
using System.Text.Json.Nodes;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AGENT-SUB-1: công tắc <c>Agent:ModelAccess</c> – ApiKey (mặc định, mọi máy chủ: Hermes + khóa API) / Subscription (CHỈ máy dev: Development + cầu nối
    /// Agent SDK ở localhost <c>Agent:LocalSdkUrl</c>). Sai môi trường / địa chỉ không phải localhost → tự về ApiKey. Lượt subscription ghi 0 đ, tách riêng ở GetCost.
    /// </summary>
    public class AgentSubscriptionSub1Tests
    {
        [Theory]
        [InlineData("Subscription", "Development", "http://127.0.0.1:8650/v1", "Subscription", false)]
        [InlineData("subscription", "development", "http://localhost:8650/v1", "Subscription", false)]
        [InlineData("Subscription", "Staging", "http://127.0.0.1:8650/v1", "ApiKey", true)]
        [InlineData("Subscription", "Production", "http://127.0.0.1:8650/v1", "ApiKey", true)]
        [InlineData("Subscription", "Development", "http://10.0.0.5:8650/v1", "ApiKey", true)]
        [InlineData("Subscription", "Development", "khong-phai-url", "ApiKey", true)]
        [InlineData("ApiKey", "Development", "http://127.0.0.1:8650/v1", "ApiKey", false)]
        [InlineData("la", "Production", "", "ApiKey", false)]
        public void Normalize_keeps_subscription_only_on_development_loopback(string access, string env, string url, string expected, bool warned)
        {
            var o = new AgentOptions { ModelAccess = access, LocalSdkUrl = url };
            string? why = AgentModelAccess.Normalize(o, env);
            o.ModelAccess.Should().Be(expected);
            (why != null).Should().Be(warned, why);
        }

        [Fact]
        public void ChatUrl_ignores_model_access_ai_sub2()
        {
            // AI-SUB-2: Subscription không còn đi thẳng cầu nối – hỏi AI luôn tới nơi theo ChatBackend (lõi trợ lý / Hermes); Zalo (CSKH) vẫn Hermes.
            var o = new AgentOptions { ChatBackend = AgentChatBackend.Hermes, HermesApiUrl = "http://hermes-van-hanh:8642/v1" };
            o.HermesApiUrlByAgent["VIVI"] = "http://hermes-vivi:8642/v1";
            o.Assistant.Url = "http://localhost:5130";
            foreach (string access in new[] { AgentModelAccess.ApiKey, AgentModelAccess.Subscription })
            {
                o.ModelAccess = access;
                o.ChatBackend = AgentChatBackend.Hermes;
                AgentChatService.ChatUrl(o, "VIVI").Should().Be("http://hermes-vivi:8642/v1", access);
                AgentChatService.HermesUrl(o, "CSKH").Should().Be("http://hermes-van-hanh:8642/v1", access + " – Zalo không qua cầu nối");
                o.ChatBackend = AgentChatBackend.ToolGateway;
                AgentChatService.ChatUrl(o, "WH").Should().Be("http://localhost:5130/v1", access + " – lõi trợ lý");
                AgentChatService.IsCore(o).Should().BeTrue(access);
            }
        }

        [Fact]
        public async Task Subscription_mode_from_config_on_development_and_turns_cost_zero()
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync(("Agent:ModelAccess", "Subscription"), ("Agent:UsdToVnd", "25000"),
                ("Agent:Pricing:claude-sonnet-5-5:InputPerMTok", "2"), ("Agent:Pricing:claude-sonnet-5-5:OutputPerMTok", "10"));
            using var scope = f.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<IOptions<AgentOptions>>().Value.ModelAccess.Should().Be("Subscription", "test chạy môi trường Development");

            var gw = scope.ServiceProvider.GetRequiredService<IAgentGatewayService>();
            Task<AgentCallResult> Cost(string model, string turn) => gw.CallAsync(new AgentCallRequest
            {
                AgentCode = "WH", AgentKey = AgentToolsAi3Tests.Key, Tool = "bao_chi_phi", OnBehalfOf = AgentTestTicket.Job(), CorrelationId = "sub1-" + turn,
                Arguments = JsonSerializer.SerializeToElement(new { mo_hinh = model, token_vao = 20_000, token_ra = 3_000, chi_phi = 0, luot = turn }),
            });
            var r = await Cost("subscription:claude-sonnet-5-5", "s1");
            r.Status.Should().Be(200, r.Message);
            ((JsonNode)r.Data!)["chiPhiVnd"]!.GetValue<decimal>().Should().Be(0m, "subscription không tính tiền API dù mô hình có đơn giá");
            ((JsonNode)r.Data!)["nguon"]!.GetValue<string>().Should().Be("subscription");
            (await Cost("claude-sonnet-5-5", "s2")).Status.Should().Be(200);

            var cost = (await scope.ServiceProvider.GetRequiredService<IAgentCostService>().GetCost(null)).Data!;
            cost.ModelAccess.Should().Be("Subscription");
            cost.SubscriptionTurns.Should().Be(1);
            cost.PricedTurns.Should().Be(1);
            cost.ReportedTurns.Should().Be(0);
            cost.TotalVnd.Should().Be(1_750m, "chỉ lượt khóa API (20k × 2 + 3k × 10 = 0,07 USD) tính tiền");
        }

        [Fact]
        public async Task Subscription_with_non_local_bridge_falls_back_to_api_key()
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync(("Agent:ModelAccess", "Subscription"), ("Agent:LocalSdkUrl", "http://192.168.1.20:8650/v1"));
            using var scope = f.Services.CreateScope();
            var o = scope.ServiceProvider.GetRequiredService<IOptions<AgentOptions>>().Value;
            o.ModelAccess.Should().Be("ApiKey");
            (await scope.ServiceProvider.GetRequiredService<IAgentCostService>().GetCost(null)).Data!.ModelAccess.Should().Be("ApiKey");
        }
    }
}

using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Agent;
using FluentAssertions;

namespace AppDelicare.Tests.KhTest1
{
    /// <summary>KH-TEST-1.1 (D-199 c – T3): trạng thái Trợ lý AI – tắt / không kết nối được / đang chạy, theo từng agent, nhớ lần kiểm 5 phút.</summary>
    [Collection(nameof(HermesStatusTests))]
    public class HermesStatusTests : IDisposable
    {
        private static readonly DateTime Now = new(2026, 12, 16, 9, 0, 0);
        private readonly Func<string, Task<bool>> _orig = AgentHermesStatus.Prober;

        public HermesStatusTests() => AgentHermesStatus.Reset();

        public void Dispose()
        {
            AgentHermesStatus.Prober = _orig;
            AgentHermesStatus.Reset();
        }

        [Fact]
        public async Task Disabled_is_off_with_message()
        {
            var s = await AgentHermesStatus.GetAsync(new AgentOptions { ChatBackend = AgentChatBackend.Hermes, Enabled = false, HermesApiUrl = "http://h:8642/v1" }, ["VIVI"], Now);
            s.State.Should().Be("off");
            s.Message.Should().Be(AgentHermesStatus.OffMessage);
            s.Agents["VIVI"].Should().Be("off");
        }

        [Fact]
        public async Task No_url_is_off_and_unreachable_is_down()
        {
            AgentHermesStatus.Prober = _ => Task.FromResult(false);
            (await AgentHermesStatus.GetAsync(new AgentOptions { ChatBackend = AgentChatBackend.Hermes, Enabled = true }, ["VIVI"], Now)).State.Should().Be("off");
            var down = await AgentHermesStatus.GetAsync(new AgentOptions { ChatBackend = AgentChatBackend.Hermes, Enabled = true, HermesApiUrl = "http://h:8642/v1" }, ["VIVI"], Now);
            down.State.Should().Be("down");
            down.Message.Should().Be(AgentHermesStatus.DownMessage);
        }

        [Fact]
        public async Task Per_agent_urls_and_five_minute_cache()
        {
            int calls = 0;
            AgentHermesStatus.Prober = u => { calls++; return Task.FromResult(u.Contains("sales")); };
            var o = new AgentOptions { ChatBackend = AgentChatBackend.Hermes, Enabled = true, HermesApiUrl = "http://vivi:8642/v1" };
            o.HermesApiUrlByAgent["SALES"] = "http://sales:8642/v1/";
            var s = await AgentHermesStatus.GetAsync(o, ["VIVI", "SALES"], Now);
            s.State.Should().Be("on", "còn agent hỏi được");
            s.Message.Should().BeNull();
            s.Agents["SALES"].Should().Be("on");
            s.Agents["VIVI"].Should().Be("down");
            calls.Should().Be(2);
            await AgentHermesStatus.GetAsync(o, ["VIVI", "SALES"], Now.AddMinutes(4));
            calls.Should().Be(2, "trong 5 phút dùng lần kiểm gần nhất");
            AgentHermesStatus.Record("http://vivi:8642/v1", true, Now.AddMinutes(4));
            (await AgentHermesStatus.GetAsync(o, ["VIVI"], Now.AddMinutes(5))).Agents["VIVI"].Should().Be("on", "lượt hỏi thật ghi lại kết quả");
            await AgentHermesStatus.GetAsync(o, ["SALES"], Now.AddMinutes(6));
            calls.Should().Be(3, "quá 5 phút → kiểm lại");
        }
    }
}

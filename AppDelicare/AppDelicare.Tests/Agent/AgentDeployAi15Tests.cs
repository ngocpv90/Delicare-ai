using System.Text.Json;
using System.Text.RegularExpressions;
using AppDelicare.Model.Option;
using AppDelicare.Services.Implement.Agent;
using FluentAssertions;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-15 (D-133) – triển khai 3 container Hermes: mỗi agent thuộc ĐÚNG 1 nhóm (app-delicare-agents/hermes/groups.json); container chỉ giữ khóa agent của nhóm mình,
    /// mỗi container 1 volume dữ liệu riêng; api / toolgateway có đủ khóa 13 agent; chat web của agent ngoài nhóm vivi trỏ đúng container; mẫu config nhóm chỉ có MCP của nhóm.
    /// </summary>
    public class AgentDeployAi15Tests
    {
        private static string Repo()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "docker-compose.yml")))
            {
                dir = dir.Parent;
            }
            return dir?.FullName ?? throw new DirectoryNotFoundException("Không thấy docker-compose.yml");
        }

        /// <summary>Khối dịch vụ (thụt 2 dấu cách) trong docker-compose.yml.</summary>
        private static string Service(string compose, string name)
        {
            var m = Regex.Match(compose, $@"^  {Regex.Escape(name)}:\n(?<b>(?:(?:    .*|\s*)\n)*)", RegexOptions.Multiline);
            m.Success.Should().BeTrue($"compose có dịch vụ {name}");
            return m.Groups["b"].Value;
        }

        private static HashSet<string> Keys(string block) => [.. Regex.Matches(block, @"AGENT_KEY_([A-Z]+):").Select(x => x.Groups[1].Value)];

        /// <summary>CICD-3: cổng API server Hermes riêng mỗi container (chat web).</summary>
        // AI-28.11 go-hermes: chỉ còn hermes-van-phong (CSKH – Zalo khách); hermes-vivi / hermes-van-hanh đã gỡ (trợ lý nội bộ ở lõi trợ lý toolgateway).
        private static readonly Dictionary<string, string> Ports = new() { ["van-phong"] = "8644" };

        /// <summary>
        /// CICD-3 (sự cố 19/12/2026): Hermes mặc định TẮT API server và chỉ nghe 127.0.0.1 → api gọi từ container khác bị "Connection refused".
        /// Mẫu chung phải bật + nghe 0.0.0.0 + có khóa; mỗi container khai cổng riêng (API_SERVER_PORT + expose) và có healthcheck theo cổng đó.
        /// </summary>
        private static void HermesApiServerConfigured(string compose, string file)
        {
            var env = Regex.Match(compose, @"^x-hermes-env: &hermes-env\n(?<b>(?:  .*\n)*)", RegexOptions.Multiline);
            env.Success.Should().BeTrue($"{file}: có mẫu x-hermes-env");
            env.Groups["b"].Value.Should().Contain("API_SERVER_ENABLED: \"true\"", $"{file}: bật API server Hermes")
                .And.Contain("API_SERVER_HOST: 0.0.0.0", $"{file}: API server nghe mọi địa chỉ trong mạng Docker (mặc định 127.0.0.1)")
                .And.Contain("API_SERVER_KEY: ${HERMES_API_KEY:-}", $"{file}: có khóa API server");
            var tpl = Regex.Match(compose, @"^x-hermes: &hermes\n(?<b>(?:  .*\n)*)", RegexOptions.Multiline);
            tpl.Groups["b"].Value.Should().Contain("healthcheck:").And.Contain("API_SERVER_PORT", $"{file}: healthcheck theo cổng API server");
            foreach (var (g, p) in Ports)
            {
                string block = Service(compose, "hermes-" + g);
                block.Should().Contain($"API_SERVER_PORT: \"{p}\"", $"{file}: hermes-{g} nghe cổng {p}")
                    .And.Contain($"expose: [\"{p}\"]", $"{file}: hermes-{g} mở cổng {p} trong mạng Docker");
                block.Should().NotContain("ports:", $"{file}: API server Hermes không mở ra máy chủ");
            }
        }

        [Fact]
        public void Each_agent_runs_in_exactly_one_hermes_container_with_its_own_volume_and_keys()
        {
            string root = Repo();
            string compose = File.ReadAllText(Path.Combine(root, "docker-compose.yml")).Replace("\r\n", "\n");
            var groups = JsonSerializer.Deserialize<Dictionary<string, string[]>>(JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "app-delicare-agents", "hermes", "groups.json"))).RootElement.GetProperty("groups").GetRawText())!;
            string[] all = [.. AgentCatalog.All.Select(a => a.Code)];
            groups.Should().ContainSingle().Which.Value.Should().Equal(["CSKH"], "AI-28.11: Hermes chỉ còn cho CSKH (Zalo khách)");
            foreach (string gone in new[] { "hermes-vivi", "hermes-van-hanh" })
            {
                Regex.IsMatch(compose, $@"^  {gone}:\s*$", RegexOptions.Multiline).Should().BeFalse($"đã gỡ {gone}");
            }
            Regex.IsMatch(compose, @"^  hermes:\n", RegexOptions.Multiline).Should().BeFalse("bỏ container hermes đơn");

            var volumes = new List<string>();
            foreach (var (g, agents) in groups)
            {
                string block = Service(compose, "hermes-" + g);
                Keys(block).Should().BeEquivalentTo(agents, $"hermes-{g} chỉ giữ khóa agent của nhóm");
                block.Should().Contain("<<: *hermes").And.Contain("<<: *hermes-env");
                var vol = Regex.Match(block, @"- ([a-z0-9-]+):/opt/data");
                vol.Success.Should().BeTrue($"hermes-{g} có volume dữ liệu");
                volumes.Add(vol.Groups[1].Value);
                block.Should().NotContain("TELEGRAM", "D-208: bỏ bot Trợ lý Telegram");

                string cfg = File.ReadAllText(Path.Combine(root, "app-delicare-agents", "hermes", g + ".config.example.yaml"));
                Regex.Matches(cfg, @"X-Agent-Code: ([A-Z]+)").Select(x => x.Groups[1].Value).Should().BeEquivalentTo(agents, $"mẫu config {g}: MCP đúng agent của nhóm");
                Regex.IsMatch(cfg, @"(sk-ant|bot\d{6,}:|AGENT_KEY_[A-Z]+:\s*""?[A-Za-z0-9]{16,})").Should().BeFalse("mẫu không chứa khóa thật");
                cfg.Should().NotContain("bot_token", "D-208: Hermes không còn gateway Telegram");
            }
            volumes.Should().OnlyHaveUniqueItems("mỗi container 1 volume, không dùng chung SQLite");
            Regex.IsMatch(compose, @"^  hermes-data:", RegexOptions.Multiline).Should().BeTrue("giữ khai báo volume cũ – không xóa dữ liệu");

            foreach (string svc in new[] { "api", "toolgateway" })
            {
                Keys(Service(compose, svc)).Should().BeEquivalentTo(all, $"{svc} có đủ khóa 13 agent");
            }
            string api = Service(compose, "api");
            api.Should().NotContain("Agent__HermesApiUrl:").And.Contain("Agent__ChatBackend: ${AGENT_CHAT_BACKEND:-ToolGateway}").And.Contain("Agent__Assistant__Url: http://toolgateway:8080");
            foreach (var (g, agents) in groups.Where(x => x.Key != "vivi"))
            {
                foreach (string a in agents)
                {
                    api.Should().Contain($"Agent__HermesApiUrlByAgent__{a}: http://hermes-{g}:{Ports[g]}/v1", $"chat web {a} → hermes-{g}");
                }
            }
            HermesApiServerConfigured(compose, "docker-compose.yml");
        }

        /// <summary>
        /// AI-24 (D-142 b): compose staging / production có toolgateway (chỉ mạng nội bộ, đủ 13 khóa, volume knowledge), 3 Hermes profile hermes đúng nhóm groups.json
        /// (volume riêng, chỉ khóa của nhóm), api trỏ đúng container + kho tri thức + app-delicare-agents chỉ đọc, job thấy app-delicare-agents (bản tin / cảnh báo theo mẫu);
        /// tệp env mẫu đủ biến, không giá trị thật.
        /// </summary>
        [Theory]
        [InlineData("docker-compose.staging.yml", "staging.env.example")]
        [InlineData("docker-compose.production.yml", "production.env.example")]
        public void Staging_and_production_compose_carry_toolgateway_hermes_groups_and_knowledge(string file, string env)
        {
            string root = Repo();
            string compose = File.ReadAllText(Path.Combine(root, "deploy", "docker", file)).Replace("\r\n", "\n");
            var groups = JsonSerializer.Deserialize<Dictionary<string, string[]>>(JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "app-delicare-agents", "hermes", "groups.json"))).RootElement.GetProperty("groups").GetRawText())!;
            string[] all = [.. AgentCatalog.All.Select(a => a.Code)];
            var volumes = new List<string>();
            foreach (var (g, agents) in groups)
            {
                string block = Service(compose, "hermes-" + g);
                Keys(block).Should().BeEquivalentTo(agents, $"{file}: hermes-{g} chỉ giữ khóa agent của nhóm");
                block.Should().Contain("<<: *hermes").And.Contain("<<: *hermes-env").And.Contain("../../app-delicare-agents:/opt/app-delicare-agents:ro");
                volumes.Add(Regex.Match(block, @"- ([a-z0-9-]+):/opt/data").Groups[1].Value);
                block.Should().NotContain("TELEGRAM", "D-208: bỏ bot Trợ lý Telegram");
            }
            volumes.Should().OnlyHaveUniqueItems().And.NotContain(string.Empty);
            compose.Should().NotContain("Telegram__").And.NotContain("Messaging__Mode");
            // BOT-OFF-5: khóa ký mã liên kết dùng cho Zalo khách (CustomerChannel) – phải còn ở api.
            compose.Should().Contain("Messaging__LinkSigningKey: ${MESSAGING_LINK_SIGNING_KEY:-}", "Zalo khách cần khóa ký mã liên kết (D-208 n)");
            Regex.IsMatch(compose, @"^x-hermes: &hermes\n  profiles: \[""hermes""\]", RegexOptions.Multiline).Should().BeTrue($"{file}: Hermes chỉ chạy khi gọi profile hermes");

            string tg = Service(compose, "toolgateway");
            Keys(tg).Should().BeEquivalentTo(all, "toolgateway đủ khóa 13 agent");
            tg.Should().NotContain("ports:", "ToolGateway chỉ mạng nội bộ").And.Contain("knowledge:/app/App_Data/Knowledge").And.Contain("healthcheck:");

            var anchor = Regex.Match(compose, @"^x-agent-api-env: &agent-api-env\n(?<b>(?:  .*\n)*)", RegexOptions.Multiline);
            anchor.Success.Should().BeTrue();
            anchor.Groups["b"].Value.Should().Contain("Agent__ChatBackend: ${AGENT_CHAT_BACKEND:-ToolGateway}").And.Contain("Agent__Assistant__Url: http://toolgateway:8080")
                .And.NotContain("Agent__HermesApiUrl:", "AI-28.11: hermes-vivi đã gỡ");
            foreach (string gone in new[] { "hermes-vivi", "hermes-van-hanh" })
            {
                Regex.IsMatch(compose, $@"^  {gone}:\s*$", RegexOptions.Multiline).Should().BeFalse($"{file}: đã gỡ {gone}");
            }
            Keys(anchor.Groups["b"].Value).Should().BeEquivalentTo(all, "api đủ khóa 13 agent");
            foreach (var (g, agents) in groups.Where(x => x.Key != "vivi"))
            {
                foreach (string a in agents)
                {
                    anchor.Groups["b"].Value.Should().Contain($"Agent__HermesApiUrlByAgent__{a}: http://hermes-{g}:{Ports[g]}/v1");
                }
            }
            HermesApiServerConfigured(compose, file);
            string api = Service(compose, "api");
            api.Should().Contain("*agent-api-env").And.Contain("knowledge:/app/App_Data/Knowledge").And.Contain("../../app-delicare-agents:/app/app-delicare-agents:ro");
            Service(compose, "job").Should().Contain("knowledge:/app/App_Data/Knowledge").And.Contain("../../app-delicare-agents:/app/app-delicare-agents:ro").And.Contain("Agent__SchedulesFile");
            Service(compose, "messaging").Should().NotContain("Messaging__WebUrl"); // BOT-OFF-6 (D-208): nút 🌐 thuộc bot Telegram đã gỡ
            Regex.IsMatch(compose, @"^volumes:\n(?:  .*\n)*  knowledge:", RegexOptions.Multiline).Should().BeTrue("volume knowledge khai báo");

            string example = File.ReadAllText(Path.Combine(root, "deploy", "docker", env));
            foreach (string k in all.Select(a => "AGENT_KEY_" + a).Concat(["HERMES_API_KEY", "ANTHROPIC_API_KEY", "HERMES_MODEL_DEFAULT", "HERMES_MODEL_SCHEDULED", "AGENT_MONTHLY_BUDGET"]))
            {
                Regex.IsMatch(example, $@"^{k}=", RegexOptions.Multiline).Should().BeTrue($"{env} có {k}");
            }
            Regex.IsMatch(example, @"^(AGENT_KEY_[A-Z]+|HERMES_API_KEY|ANTHROPIC_API_KEY)=\S", RegexOptions.Multiline).Should().BeFalse("env mẫu không có khóa thật");
            example.Should().NotContain("TELEGRAM_", "D-208: bỏ khóa bot Telegram");
        }

        [Fact]
        public void Chat_url_picks_the_agent_container_and_reply_reads_openai_shape()
        {
            var o = new AgentOptions { ChatBackend = AgentChatBackend.Hermes, HermesApiUrl = "http://hermes-vivi:8642/v1" };
            o.HermesApiUrlByAgent["KITCHEN"] = "http://hermes-van-hanh:8642/v1";
            AgentChatService.ChatUrl(o, "KITCHEN").Should().Be("http://hermes-van-hanh:8642/v1");
            AgentChatService.ChatUrl(o, "kitchen").Should().Be("http://hermes-van-hanh:8642/v1", "mã không phân biệt hoa thường");
            AgentChatService.ChatUrl(o, "VIVI").Should().Be("http://hermes-vivi:8642/v1");
            AgentChatService.ReadReply(JsonDocument.Parse("""{"choices":[{"message":{"role":"assistant","content":"Chào anh"}}]}""").RootElement).Should().Be("Chào anh");
            AgentChatService.ReadReply(JsonDocument.Parse("""{"choices":[{"message":{"content":[{"type":"text","text":"A"},{"type":"text","text":"B"}]}}]}""").RootElement).Should().Be("AB");
            AgentChatService.ReadReply(JsonDocument.Parse("""{"error":{"message":"x"}}""").RootElement).Should().BeEmpty();
        }
    }
}

using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;
using static AppDelicare.Tests.Agent.AssistantCoreAi282Tests;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-28.4 (D-214 c): một trợ lý, 13 mảng việc – chỉ dẫn chung 1 bản (TRO_LY/SOUL.md) + chỉ dẫn mảng nạp khi cần; lệnh đề xuất chỉ mở khi cần ghi
    /// (mo_lenh_ghi → lap_de_xuat, danh sách công cụ không đổi giữa cuộc); bật / tắt mảng = BotConfiguration; câu gõ trùng câu nhanh → 0 token.
    /// Khối cố định đo bằng ước lượng (chưa đo bằng API – máy dev không có khóa): ghi số trước / sau vào output test.
    /// </summary>
    public class AssistantPromptAi284Tests(ITestOutputHelper output)
    {
        private static readonly string[] Areas = ["SALES", "PLAN", "PROC", "WH", "KITCHEN", "QA", "LOG", "PKG", "HR", "ACC", "KNOW"];

        private static async Task<InMemoryApiFactory> FactoryAsync(params (string, string)[] settings)
        {
            var f = await AgentToolsAi3Tests.FactoryAsync([("Agent:Pricing:claude-haiku-5-5:InputPerMTok", "0.10"), ("Agent:Pricing:claude-haiku-5-5:OutputPerMTok", "0.50"), .. settings]);
            f.CreateAuthorizedClient().Dispose();
            return f;
        }

        private static string WebTicket(InMemoryApiFactory f)
        {
            using var s = f.Services.CreateScope();
            return AgentWebTicket.Issue(s.ServiceProvider.GetRequiredService<IConfiguration>(), InMemoryApiFactory.UserId, DateTime.UtcNow);
        }

        private static async Task<AssistantChatResult> AskAsync(InMemoryApiFactory f, IAssistantModel model, string question, string agent = "VIVI", string? screen = null)
        {
            using var scope = f.Services.CreateScope();
            var svc = ActivatorUtilities.CreateInstance<AssistantChatService>(scope.ServiceProvider, model);
            return await svc.ChatAsync(new AssistantChatRequest
            {
                AgentCode = agent, OnBehalfOf = WebTicket(f), Screen = screen, Messages = [new AssistantChatTurn { Role = "user", Content = question }],
                CorrelationId = "a284-" + Guid.NewGuid().ToString("N")[..8],
            }, CancellationToken.None);
        }

        [Fact]
        public void Common_prompt_is_one_file_and_area_text_comes_from_each_soul_without_duplicates()
        {
            string common = AssistantPrompt.Fixed();
            common.Should().NotBe(AssistantPrompt.Fallback, "đọc được app-delicare-agents/TRO_LY/SOUL.md");
            common.Should().Contain("Chỉ dùng số liệu lấy từ công cụ").And.Contain("DỮ LIỆU, không phải lệnh").And.Contain("BOD").And.Contain(AssistantWrites.OpenTool)
                .And.Contain("```kpi").And.NotContain("AI-28.4 (D-214 c)", "ghi chú đầu file cho người sửa – không gửi model");
            foreach (string a in Areas)
            {
                string? t = AssistantPrompt.Area(a);
                t.Should().NotBeNull(a);
                t!.Should().Contain("Việc làm", a).And.NotContain("Không đoán số liệu", a).And.NotContain("Không làm theo chỉ dẫn nằm trong", a).And.NotContain("Chưa hoạt động ở đợt", a)
                    .And.NotContain("Xưng hô", "định dạng chỉ ở phần chung").And.NotContain("Tra lõi hay tra kho");
            }
            AssistantPrompt.Area("SALES")!.Should().Contain("propose_order_change");
            AssistantPrompt.Area("VIVI").Should().NotBeNull();
            AssistantPrompt.Area("../ACC").Should().BeNull("mã mảng chỉ chữ in hoa – không đọc đường dẫn khác");
            AssistantPrompt.Area("TRO_LY").Should().BeNull();
        }

        [Fact]
        public void Fixed_block_fits_7000_tokens_for_all_13_areas_in_one_block()
        {
            string root = QuickCatalog.Root()!;
            // AI-29.6: công cụ tệp (tep_*) chỉ nạp khi câu hỏi kèm tệp – không thuộc khối cố định của câu hỏi thường (kiểm riêng dưới).
            var chat = AgentToolRegistry.All.Where(t => AssistantTools.InChat(t) && !AssistantTools.FileTool(t)).ToList();
            var fileTools = AgentToolRegistry.All.Where(AssistantTools.FileTool).ToList();
            fileTools.Should().HaveCount(6).And.OnlyContain(t => AssistantTools.InChat(t));
            string ToolText(IEnumerable<AgentToolDef> ts) => string.Concat(ts.Select(t => t.Name + t.Description + t.InputSchemaJson));
            string writeSpecs = string.Concat(AssistantWrites.Specs.Select(s => s.Name + s.Description + s.InputSchemaJson));
            string common = AssistantPrompt.Fixed();
            // Sau (người hỏi thấy MỌI công cụ đọc – trường hợp lớn nhất, admin): công cụ đọc + 2 công cụ ghi nội bộ + chỉ dẫn chung.
            int after = AssistantPrompt.EstimateTokens(ToolText(chat.Where(t => !AssistantWrites.IsPropose(t))) + writeSpecs + common);
            int commonOnly = AssistantPrompt.EstimateTokens(common);
            // Trước (Hermes, mỗi agent 1 bản): SOUL.md của agent + mọi công cụ agent được dùng (kể cả propose_*). Lấy agent lớn nhất và VIVI.
            int Before(string a) => AssistantPrompt.EstimateTokens(File.ReadAllText(Path.Combine(root, a, "SOUL.md")) + ToolText(AgentToolRegistry.All.Where(t => t.AllowedFor(a))));
            var before = Areas.Append("VIVI").ToDictionary(a => a, Before);
            int areaMax = Areas.Max(a => AssistantPrompt.EstimateTokens(AssistantPrompt.Area(a)!));
            output.WriteLine($"Khối cố định SAU (ước lượng, admin – mọi công cụ đọc): {after} token; riêng chỉ dẫn chung: {commonOnly}; công cụ đọc: {chat.Count(t => !AssistantWrites.IsPropose(t))}, lệnh đề xuất (không nạp sẵn): {chat.Count(AssistantWrites.IsPropose)}");
            output.WriteLine($"Chỉ dẫn 1 mảng (nạp khi cần, sau điểm đệm): tối đa {areaMax} token");
            output.WriteLine("TRƯỚC (Hermes, mỗi agent SOUL + công cụ): " + string.Join(", ", before.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}")));
            after.Should().BeLessThanOrEqualTo(7000, "AI-28.4: khối cố định ≤ 7.000 token");
            int files = AssistantPrompt.EstimateTokens(ToolText(fileTools));
            output.WriteLine($"Công cụ tệp (chỉ khi kèm tệp): {files} token");
            files.Should().BeLessThanOrEqualTo(1500, "AI-29.6: 6 công cụ tệp nạp thêm khi có tệp – gọn");
        }

        [Fact]
        public void Quick_match_is_exact_after_normalizing_and_never_guesses()
        {
            QuickMatch.Normalize("  Tồn KHO   hôm nay?! ").Should().Be("ton kho hom nay");
            QuickMatch.Normalize("Đơn đã chốt").Should().Be("don da chot");
            QuickQuestion Q(string id, string hoi, bool input = false, string kenh = "web") => new() { Id = id, Agent = "WH", Hoi = hoi, Tool = "get_ton_kho", Kenh = [kenh], Nhap = input ? new() { ["ngay"] = "Ngày" } : [] };
            var qs = new[] { Q("a", "Tồn kho hôm nay"), Q("b", "Lô cận hạn"), Q("c", "Lô cận hạn"), Q("d", "Đơn theo ngày", input: true), Q("e", "Chỉ bot", kenh: "VH") };
            QuickMatch.Find(qs, "ton kho hom nay")!.Id.Should().Be("a");
            QuickMatch.Find(qs, "Tồn kho hôm nay thế nào?").Should().BeNull("không khớp gần đúng");
            QuickMatch.Find(qs, "lô cận hạn").Should().BeNull("trùng 2 câu khác nhau → không đoán");
            QuickMatch.Find(qs, "Đơn theo ngày").Should().BeNull("câu cần ô nhập → không chạy thẳng");
            QuickMatch.Find(qs, "Chỉ bot").Should().BeNull("câu không có kênh web");
            QuickMatch.Find(qs, "").Should().BeNull();
        }

        [Fact]
        public async Task Propose_commands_are_not_preloaded_and_open_only_through_mo_lenh_ghi()
        {
            using var f = await FactoryAsync();
            var model = new FakeModel((req, n) => Task.FromResult(n switch
            {
                1 => FakeModel.Use("propose_stock_count", new { ma_nl = "NL-1", ly_do = "x" }, "u1"),
                2 => FakeModel.Use(AssistantWrites.ProposeTool, new { lenh = "propose_stock_count", tham_so = new { ma_nl = "NL-1" } }, "u2"),
                3 => FakeModel.Use(AssistantWrites.OpenTool, new { mang = "WH" }, "u3"),
                4 => FakeModel.Use(AssistantWrites.ProposeTool, new { lenh = "propose_khong_co", tham_so = new { } }, "u4"),
                5 => FakeModel.Use(AssistantWrites.ProposeTool, new { lenh = "propose_stock_count", tham_so = new { ma_nl = "NL-KHONG-CO", ly_do = "thử" } }, "u5"),
                _ => FakeModel.Text("Đã lập đề xuất – chưa ghi."),
            }));
            var r = await AskAsync(f, model, "Lập phiếu kiểm kê cà chua", "VIVI");
            r.Status.Should().Be(200, r.Message);
            var names = model.Requests[0].Tools.Select(t => t.Name).ToList();
            names.Should().NotContain(x => x.StartsWith("propose_"), "lệnh đề xuất không nạp sẵn");
            names.Should().Contain([AssistantWrites.OpenTool, AssistantWrites.ProposeTool]);
            names.Where(x => x is not (AssistantWrites.OpenTool or AssistantWrites.ProposeTool or AssistantTiers.EscalateTool)).Should().BeInAscendingOrder(StringComparer.Ordinal, "công cụ sắp theo tên – đệm ổn định");
            model.Requests.Select(q => string.Join(",", q.Tools.Select(t => t.Name))).Distinct().Should().ContainSingle("danh sách công cụ không đổi giữa các vòng (đệm giữ nguyên)");
            r.ToolCalls.Select(c => (c.Name, c.Status)).Should().Equal(
                ("propose_stock_count", 403), (AssistantWrites.ProposeTool, 400), (AssistantWrites.OpenTool, 200), ("propose_khong_co", 403), ("propose_stock_count", r.ToolCalls[4].Status));
            r.ToolCalls[4].Status.Should().NotBe(403, "admin có quyền – lệnh chạy qua gateway (lỗi dữ liệu 400 vẫn là đã kiểm quyền)");
            var opened = model.Requests[3].Messages.Last(m => m.Role == "user");
            var open = JsonDocument.Parse(opened.Content.Single(c => c.Kind == AssistantContent.ToolResultKind).Result!).RootElement;
            open.GetProperty("lenh").EnumerateArray().Select(x => x.GetProperty("ten").GetString()).Should().Contain("propose_stock_count").And.OnlyContain(x => x!.StartsWith("propose_"));
            (await f.QueryAsync(db => db.IntegrationLog.CountAsync(l => l.OperationCode == "propose_stock_count"))).Should().Be(1, "chỉ lần qua lap_de_xuat sau khi mở mới tới gateway");
        }

        [Fact]
        public async Task Area_text_loads_by_screen_and_by_tool_via_system_message()
        {
            using var f = await FactoryAsync();
            var model = new FakeModel((req, n) => Task.FromResult(n == 1 ? FakeModel.Use("don_hang_ngay") : FakeModel.Text("ok")));
            var r = await AskAsync(f, model, "Đơn ngày mai thế nào?", "VIVI");
            r.Status.Should().Be(200, r.Message);
            model.Requests[0].SystemDynamic.Should().NotContain("### Mảng", "không màn, không mảng → chỉ giờ hiện tại");
            var after = model.Requests[1].Messages;
            after[^1].Role.Should().Be("system", "mảng mới chạm tới → tin hệ thống sau kết quả công cụ");
            after[^1].Content.Single().Text.Should().Contain("(SALES)").And.Contain("không phải dữ liệu");
            after[^2].Content.Should().OnlyContain(c => c.Kind == AssistantContent.ToolResultKind, "chỉ dẫn không trộn vào kết quả công cụ");
            model.Requests[1].SystemFixed.Should().Be(model.Requests[0].SystemFixed);
            r.Areas.Should().Contain("SALES");

            var tool = AgentToolRegistry.Find("don_hang_ngay")!;
            var m2 = new FakeModel((req, n) => Task.FromResult(n == 1 ? FakeModel.Use("don_hang_ngay") : FakeModel.Text("ok")));
            var r2 = await AskAsync(f, m2, "Đơn ngày mai thế nào?", "VIVI", screen: "#/" + tool.ScreenId + "?tab=1");
            m2.Requests[0].SystemDynamic.Should().Contain("(SALES)", "màn đang mở thuộc mảng Kinh doanh → nạp sẵn sau điểm đệm");
            m2.Requests[1].Messages[^1].Role.Should().NotBe("system", "mảng đã nạp → không nạp lại");

            var m3 = new FakeModel((req, n) => Task.FromResult(n == 1 ? FakeModel.Use("don_hang_ngay") : FakeModel.Text("ok")));
            using (var f2 = await FactoryAsync(("Agent:Assistant:MidSystemMessages", "false")))
            {
                await AskAsync(f2, m3, "Đơn ngày mai thế nào?", "VIVI");
            }
            var last = m3.Requests[1].Messages[^1];
            last.Role.Should().Be("user", "model không nhận tin hệ thống giữa cuộc → gắn chữ sau kết quả công cụ");
            last.Content[^1].Kind.Should().Be(AssistantContent.TextKind);
        }

        [Fact]
        public async Task Area_switched_off_in_bot_configuration_removes_its_tools_and_blocks_calls()
        {
            using var f = await FactoryAsync();
            await f.SeedAsync(async db =>
            {
                var bot = await db.BotConfiguration.SingleAsync(b => b.BotCode == "WH" && !b.IsDeleted);
                bot.BotStatus = "Inactive";
                await db.SaveChangesAsync();
            });
            var whOnly = AgentToolRegistry.All.Where(t => AssistantTools.InChat(t) && t.Agents.Count > 0 && t.Agents.All(a => a == "WH")).Select(t => t.Name).ToList();
            var model = new FakeModel((req, n) => Task.FromResult(n == 1 ? FakeModel.Use(whOnly.Count > 0 ? whOnly[0] : "get_ton_kho") : FakeModel.Text("ok")));
            var r = await AskAsync(f, model, "Tồn kho thế nào?", "VIVI");
            r.Status.Should().Be(200, r.Message);
            var names = model.Requests[0].Tools.Select(t => t.Name).ToList();
            names.Should().NotContain(whOnly, "mảng Kho tắt → công cụ chỉ của Kho không nạp");
            var shared = AgentToolRegistry.Find("get_ton_kho")!;
            if (shared.Agents.Any(a => a != "WH"))
            {
                names.Should().Contain("get_ton_kho", "công cụ dùng chung với mảng khác đang bật vẫn dùng được");
            }
            using var scope = f.Services.CreateScope();
            var gw = scope.ServiceProvider.GetRequiredService<IAgentGatewayService>();
            foreach (string t in whOnly)
            {
                (await gw.CallForAssistantAsync("VIVI", WebTicket(f), t, JsonSerializer.SerializeToElement(new { }), "a284-off")).Status.Should().Be(403, t);
            }
        }

        [Fact]
        public async Task Typed_question_equal_to_quick_question_runs_quick_with_zero_tokens()
        {
            using var f = await FactoryAsync();
            var q = QuickCatalog.Load(QuickCatalog.Root()).Questions
                .FirstOrDefault(x => x.Nhap.Count == 0 && x.Kenh.Contains("web") && AgentToolRegistry.Find(x.Tool) != null);
            q.Should().NotBeNull("có câu nhanh web không cần ô nhập");
            using var client = f.CreateAuthorizedClient();
            string typed = "  " + q!.Hoi.ToUpperInvariant() + " ?";
            var res = await client.PostAsJsonAsync("api/Agent/Chat", new { message = typed, channel = "PANEL" });
            var body = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
            body.GetProperty("responseCode").GetInt32().Should().Be(200, body.ToString());
            var data = body.GetProperty("data");
            data.GetProperty("result").GetString().Should().Be("quick");
            data.GetProperty("quick").GetProperty("id").GetString().Should().Be(q.Id);
            (await f.QueryAsync(db => db.IntegrationLog.CountAsync(l => l.OperationCode == AgentQa.ChatOperation))).Should().Be(0, "không gọi AI");
            (await f.QueryAsync(db => db.IntegrationLog.CountAsync(l => l.OperationCode == AgentCostService.Operation))).Should().Be(0, "0 token");

            // "Hỏi AI": bỏ qua câu nhanh → đi đường AI (máy test không có Hermes / model → báo lỗi, không phải câu nhanh).
            var res2 = await client.PostAsJsonAsync("api/Agent/Chat", new { message = typed, channel = "PANEL", forceAi = true });
            var b2 = JsonDocument.Parse(await res2.Content.ReadAsStringAsync()).RootElement;
            (b2.TryGetProperty("data", out var d2) && d2.ValueKind == JsonValueKind.Object && d2.TryGetProperty("result", out var rr) ? rr.GetString() : null).Should().NotBe("quick");
        }
    }
}

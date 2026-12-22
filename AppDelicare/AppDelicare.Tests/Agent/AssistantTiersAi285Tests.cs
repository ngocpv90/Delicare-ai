using System.Text.Json;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static AppDelicare.Tests.Agent.AssistantCoreAi282Tests;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-28.5 (D-214 g, h): chọn model theo bậc bằng quy tắc máy chủ (model giả lập – chưa kiểm model thật). Haiku mặc định; Haiku tự xin / mở lệnh ghi /
    /// quá 3 vòng công cụ → Sonnet, giữ kết quả công cụ; câu phân tích, mảng chưa đạt, "Phân tích kỹ" → Sonnet ngay; Opus chỉ khi người có quyền Sửa mục Trợ lý.
    /// Chi phí: mỗi model một dòng, 4 loại token mỗi loại một đơn giá.
    /// </summary>
    public class AssistantTiersAi285Tests
    {
        private const string Haiku = "claude-haiku-5-5", Sonnet = "claude-sonnet-5-5", Opus = "claude-opus-5-5";

        private static async Task<InMemoryApiFactory> FactoryAsync(params (string, string)[] settings)
        {
            var f = await AgentToolsAi3Tests.FactoryAsync(
            [
                ("Agent:Pricing:claude-haiku-5-5:InputPerMTok", "0.10"), ("Agent:Pricing:claude-haiku-5-5:OutputPerMTok", "0.50"),
                ("Agent:Pricing:claude-haiku-5-5:CacheWritePerMTok", "0.125"), ("Agent:Pricing:claude-haiku-5-5:CacheReadPerMTok", "0.01"),
                ("Agent:Pricing:claude-sonnet-5-5:InputPerMTok", "2"), ("Agent:Pricing:claude-sonnet-5-5:OutputPerMTok", "10"),
                ("Agent:Pricing:claude-sonnet-5-5:CacheWritePerMTok", "2.5"), ("Agent:Pricing:claude-sonnet-5-5:CacheReadPerMTok", "0.1"),
                ("Agent:Pricing:claude-opus-5-5:InputPerMTok", "4"), ("Agent:Pricing:claude-opus-5-5:OutputPerMTok", "20"),
                ("Agent:UsdToVnd", "25000"),
                .. settings,
            ]);
            f.CreateAuthorizedClient().Dispose();
            return f;
        }

        private static string AdminTicket(InMemoryApiFactory f)
        {
            using var s = f.Services.CreateScope();
            return AgentWebTicket.Issue(s.ServiceProvider.GetRequiredService<IConfiguration>(), InMemoryApiFactory.UserId, DateTime.UtcNow);
        }

        private static async Task<AssistantChatResult> AskAsync(InMemoryApiFactory f, IAssistantModel model, string question, string? tier = null, string? screen = null, string? ticket = null)
        {
            using var scope = f.Services.CreateScope();
            var svc = ActivatorUtilities.CreateInstance<AssistantChatService>(scope.ServiceProvider, model);
            return await svc.ChatAsync(new AssistantChatRequest
            {
                AgentCode = "VIVI", OnBehalfOf = ticket ?? AdminTicket(f), Tier = tier, Screen = screen, Messages = [new AssistantChatTurn { Role = "user", Content = question }],
                CorrelationId = "a285-" + Guid.NewGuid().ToString("N")[..8],
            }, CancellationToken.None);
        }

        /// <summary>Lượt model giả lập trả đúng tên model được yêu cầu (như API thật).</summary>
        private static AssistantModelTurn As(AssistantModelTurn t, AssistantModelRequest req, AssistantUsage? u = null)
            => new() { StopReason = t.StopReason, Content = t.Content, Usage = u ?? t.Usage, Model = req.Model };

        [Fact]
        public async Task Lookup_stays_on_haiku_with_escalate_tool_and_no_effort()
        {
            using var f = await FactoryAsync();
            var model = new FakeModel((req, n) => Task.FromResult(As(n == 1 ? FakeModel.Use("get_ton_kho") : FakeModel.Text("Đủ hàng."), req)));
            var r = await AskAsync(f, model, "Tồn kho hôm nay?");
            r.Status.Should().Be(200, r.Message);
            model.Requests.Should().OnlyContain(q => q.Model == Haiku && q.Effort == null);
            model.Requests[0].Tools.Select(t => t.Name).Should().Contain(AssistantTiers.EscalateTool);
            r.Models.Should().Equal(Haiku);
            r.Escalation.Should().BeNull();
        }

        [Fact]
        public async Task Haiku_asking_to_escalate_switches_to_sonnet_keeping_tool_results_and_costs_each_model_with_4_prices()
        {
            using var f = await FactoryAsync();
            var model = new FakeModel((req, n) => Task.FromResult(n switch
            {
                1 => As(FakeModel.Use("get_ton_kho", id: "t1"), req, new AssistantUsage(1000, 2000, 0, 100)),
                2 => As(FakeModel.Use(AssistantTiers.EscalateTool, new { ly_do = "cần so sánh 3 kho" }, "t2"), req, new AssistantUsage(500, 0, 2000, 50)),
                _ => As(FakeModel.Text("Kho A thiếu, kho B đủ."), req, new AssistantUsage(3000, 0, 0, 400)),
            }));
            var r = await AskAsync(f, model, "Tồn kho các kho thế nào?");
            r.Status.Should().Be(200, r.Message);
            model.Requests.Select(q => q.Model).Should().Equal(Haiku, Haiku, Sonnet);
            model.Requests[2].Effort.Should().Be("medium");
            model.Requests[2].Messages.SelectMany(m => m.Content).Should().Contain(c => c.Kind == AssistantContent.ToolResultKind && c.ToolUseId == "t1", "kết quả công cụ đã có được dùng lại, không gọi lại");
            model.Requests[2].Tools.Select(t => t.Name).Should().Equal(model.Requests[0].Tools.Select(t => t.Name), "danh sách công cụ không đổi khi chuyển model");
            r.Models.Should().Equal(Haiku, Sonnet);
            r.Escalation.Should().Be("tro_ly_xin: cần so sánh 3 kho");
            r.ToolCalls.Count(c => c.Name == "get_ton_kho").Should().Be(1);

            var costs = await f.QueryAsync(db => db.IntegrationLog.AsNoTracking().Where(l => l.OperationCode == AgentCostService.Operation).Select(l => l.ErrorMessage!).ToListAsync());
            costs.Should().HaveCount(2, "mỗi model một dòng chi phí");
            var haiku = JsonDocument.Parse(costs.Single(c => c.Contains(Haiku))).RootElement;
            var sonnet = JsonDocument.Parse(costs.Single(c => c.Contains(Sonnet))).RootElement;
            // Haiku: vào 1.500 × 0,10 + ghi đệm 2.000 × 0,125 + đọc đệm 2.000 × 0,01 + ra 150 × 0,50 = 495 µUSD → × 25.000 = 12,375 ≈ 12 đ.
            haiku.GetProperty("Vnd").GetDecimal().Should().Be(12m);
            haiku.GetProperty("In").GetInt64().Should().Be(5500);
            haiku.GetProperty("Cw").GetInt64().Should().Be(2000);
            haiku.GetProperty("Cr").GetInt64().Should().Be(2000);
            // Sonnet: 3.000 × 2 + 400 × 10 = 10.000 µUSD → 250 đ.
            sonnet.GetProperty("Vnd").GetDecimal().Should().Be(250m);
        }

        [Fact]
        public async Task More_than_3_tool_rounds_or_opening_write_commands_escalate()
        {
            using var f = await FactoryAsync();
            var m1 = new FakeModel((req, n) => Task.FromResult(As(n <= 3 ? FakeModel.Use("get_ton_kho", id: "r" + n) : FakeModel.Text("xong"), req)));
            var r1 = await AskAsync(f, m1, "Tồn kho?");
            m1.Requests.Select(q => q.Model).Should().Equal(Haiku, Haiku, Haiku, Sonnet);
            r1.Escalation.Should().Be("qua_3_vong_cong_cu");

            var m2 = new FakeModel((req, n) => Task.FromResult(As(n == 1 ? FakeModel.Use(AssistantWrites.OpenTool, new { mang = "WH" }) : FakeModel.Text("Cần mã nguyên liệu."), req)));
            var r2 = await AskAsync(f, m2, "Lập phiếu kiểm kê");
            m2.Requests.Select(q => q.Model).Should().Equal(Haiku, Sonnet);
            r2.Escalation.Should().Be("lenh_ghi");
        }

        [Fact]
        public async Task Analysis_question_strong_area_and_deep_start_on_sonnet_without_extra_ai_call()
        {
            using var f = await FactoryAsync(("Agent:Assistant:StrongAreas:0", "SALES"));
            foreach (var (q, tier, screen, why) in new (string, string?, string?, string)[]
            {
                ("So sánh hao hụt tuần này với tuần trước", null, null, "cau_phan_tich: so sanh"),
                ("Vì sao đơn tăng?", null, null, "cau_phan_tich: vi sao"),
                ("Đơn ngày mai?", null, "crm-order", "mang_SALES"),
                ("Tồn kho?", AssistantTiers.Deep, null, "phan_tich_ky"),
            })
            {
                var model = new FakeModel((req, n) => Task.FromResult(As(FakeModel.Text("ok"), req)));
                var r = await AskAsync(f, model, q, tier, screen);
                model.Requests.Should().ContainSingle("không thêm lượt AI để phân loại");
                model.Requests[0].Model.Should().Be(Sonnet, q);
                model.Requests[0].Tools.Select(t => t.Name).Should().NotContain(AssistantTiers.EscalateTool, "đã ở bậc trên");
                r.Escalation.Should().Be(why);
            }
            var plain = new FakeModel((req, n) => Task.FromResult(As(FakeModel.Text("ok"), req)));
            await AskAsync(f, plain, "Phân bổ suất hôm nay?");
            plain.Requests[0].Model.Should().Be(Haiku, "\"phân bổ\" không phải cụm \"phân tích\" – khớp theo từ, không theo chuỗi con");
        }

        [Fact]
        public async Task Top_model_only_for_asker_with_edit_right_on_assistant_checked_by_core()
        {
            using var f = await FactoryAsync();
            var admin = new FakeModel((req, n) => Task.FromResult(As(FakeModel.Text("ok"), req)));
            var r = await AskAsync(f, admin, "Tồn kho?", AssistantTiers.Top);
            admin.Requests[0].Model.Should().Be(Opus);
            r.Escalation.Should().Be("nguoi_dung_chon_cao_nhat");

            Guid kit = await AssistantPermissionAi283Tests.RoleUserAsync(f, "OPS-KIT");
            var user = new FakeModel((req, n) => Task.FromResult(As(FakeModel.Text("ok"), req)));
            var r2 = await AskAsync(f, user, "Tồn kho?", AssistantTiers.Top, ticket: AssistantPermissionAi283Tests.Ticket(f, kit));
            r2.Status.Should().Be(200, r2.Message);
            user.Requests[0].Model.Should().Be(Sonnet, "không có quyền Sửa mục Trợ lý → không được model cao nhất (lõi kiểm, không tin tham số)");
        }

        [Fact]
        public void Sdk_params_carry_effort_for_strong_model_and_disable_thinking_for_haiku()
        {
            var baseReq = new AssistantModelRequest { Model = Sonnet, MaxTokens = 500, SystemFixed = "FIXED-PART", SystemDynamic = "DYN", Messages = [new AssistantMessage("user", [AssistantContent.OfText("q")])], Effort = "medium" };
            string sonnet = JsonSerializer.Serialize(AppDelicare.ToolGateway.AnthropicAssistantModel.Build(baseReq));
            sonnet.Should().Contain("\"effort\":\"medium\"").And.NotContain("\"disabled\"");
            string haiku = JsonSerializer.Serialize(AppDelicare.ToolGateway.AnthropicAssistantModel.Build(new AssistantModelRequest { Model = Haiku, MaxTokens = 500, SystemFixed = "F", SystemDynamic = "D", Messages = baseReq.Messages, Effort = "medium" }));
            haiku.Should().Contain("\"disabled\"").And.NotContain("effort");
        }
    }
}

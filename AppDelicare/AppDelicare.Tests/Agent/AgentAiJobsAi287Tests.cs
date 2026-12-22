using System.Text.Json;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Services.Jobs;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using static AppDelicare.Tests.Agent.AssistantCoreAi282Tests;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-28.7 (D-214 f1): 4 việc AI theo lịch (schedules.json mode ai) chạy ở AppDelicare.Job → lõi trợ lý bằng vé job:&lt;việc&gt;.
    /// Mảng việc + danh sách công cụ CỐ ĐỊNH lấy từ tệp lịch theo mã việc trong vé (bên gọi không tự khai / nới được); gateway kiểm lại mỗi lần gọi công cụ.
    /// Bản scan: lõi chưa gửi ảnh cho model → việc tóm tắt không có công cụ ghi bản chữ (giữ chờ đọc). Lỗi / chưa cấu hình → Skipped, không chặn job khác.
    /// </summary>
    public class AgentAiJobsAi287Tests
    {
        private static readonly string[] AiTasks = ["know-review", "know-doc-summary", "know-sop-review", "acc-month"];

        private static async Task<InMemoryApiFactory> FactoryAsync(params (string, string)[] settings)
        {
            var f = await AgentToolsAi3Tests.FactoryAsync(settings);
            f.CreateAuthorizedClient().Dispose();
            return f;
        }

        private static async Task<AssistantChatResult> JobAskAsync(InMemoryApiFactory f, IAssistantModel model, string ticket, string agent = "WH", IReadOnlyList<string>? only = null)
        {
            using var scope = f.Services.CreateScope();
            var svc = ActivatorUtilities.CreateInstance<AssistantChatService>(scope.ServiceProvider, model);
            return await svc.ChatAsync(new AssistantChatRequest
            {
                AgentCode = agent, OnBehalfOf = ticket, OnlyTools = only, CorrelationId = "a287-" + Guid.NewGuid().ToString("N")[..8],
                Messages = [new AssistantChatTurn { Role = "user", Content = "Việc nền theo lịch" }],
            }, CancellationToken.None);
        }

        [Theory]
        [InlineData("0 22 * * 1", "2026-12-21", true)]   // thứ Hai
        [InlineData("0 22 * * 1", "2026-12-22", false)]  // thứ Ba
        [InlineData("0 22 * * 3", "2026-12-23", true)]   // thứ Tư
        [InlineData("30 8 2 * *", "2027-01-02", true)]
        [InlineData("30 8 2 * *", "2027-01-03", false)]
        [InlineData("0 21 * * *", "2026-12-27", true)]   // mỗi ngày
        [InlineData("0 9 * * 7", "2026-12-27", true)]    // Chủ nhật = 7
        [InlineData("0 9 * * 0", "2026-12-27", true)]    // Chủ nhật = 0
        [InlineData("0 9 * * 1-5", "2026-12-26", false)] // thứ Bảy
        [InlineData("0 9 1,15 * *", "2026-12-15", true)]
        [InlineData("sai", "2026-12-15", false)]
        public void Cron_day_matches(string cron, string day, bool runs)
            => AgentAiJobs.RunsOn(cron, DateTime.Parse(day)).Should().Be(runs);

        [Fact]
        public void Run_time_comes_from_cron()
        {
            AgentAiJobs.AtOf("30 8 2 * *", "00:00").Should().Be("08:30");
            AgentAiJobs.AtOf("0 22 * * 1", "00:00").Should().Be("22:00");
            AgentAiJobs.AtOf("*/5 * * * *", "07:00").Should().Be("07:00", "cron lạ → giờ dự phòng");
            AgentAiJobs.TaskOf(AgentTestTicket.Job("acc-month")).Should().Be("acc-month");
            AgentAiJobs.TaskOf("web:abc:1:00").Should().BeNull();
        }

        [Fact]
        public async Task Four_ai_jobs_are_registered_in_Job_with_cron_times()
        {
            using var f = await FactoryAsync();
            using var scope = f.Services.CreateScope();
            var jobs = scope.ServiceProvider.GetServices<IScheduledJob>().OfType<AgentAiJob>().ToDictionary(j => j.Code);
            jobs.Keys.Should().BeEquivalentTo(["AgentAiKnowReview", "AgentAiKnowDocSummary", "AgentAiKnowSopReview", "AgentAiAccMonth"]);
            jobs["AgentAiKnowReview"].DefaultAt.Should().Be("22:00");
            jobs["AgentAiKnowDocSummary"].DefaultAt.Should().Be("21:00");
            jobs["AgentAiAccMonth"].DefaultAt.Should().Be("08:30");
            jobs.Values.Should().OnlyContain(j => j.Name.StartsWith("Trợ lý: "));
            // schedules.json: đúng 4 mục AI, đều có danh sách công cụ; việc tóm tắt không còn ghi bản chữ (bản scan giữ chờ đọc).
            var cfg = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
            foreach (var t in AiTasks)
            {
                AgentAiJobs.Find(cfg, AgentAiJobs.Root, t).Should().NotBeNull(t).And.Match<AgentScheduleModel>(s => s.ListTool.Count > 0);
            }
            AgentAiJobs.Find(cfg, AgentAiJobs.Root, "know-doc-summary")!.ListTool.Should().Contain("ghi_tom_tat").And.NotContain("ghi_ban_chu");
        }

        [Fact]
        public async Task Job_ticket_gets_only_the_fixed_tools_of_its_task_and_its_area()
        {
            using var f = await FactoryAsync();
            var model = new FakeModel((_, _) => Task.FromResult(FakeModel.Text("Không có việc.")));
            var r = await JobAskAsync(f, model, AgentTestTicket.Job("acc-month"), agent: "WH");
            r.Status.Should().Be(200, r.Message);
            var names = model.Requests[0].Tools.Select(t => t.Name).Where(n => !n.StartsWith("chuyen_", StringComparison.Ordinal)).ToList();
            names.Should().NotBeEmpty().And.OnlyContain(n => new[] { "doi_chieu_amis", "hop_khay", "gui_canh_bao" }.Contains(n), "chỉ công cụ của việc acc-month – header WH bị bỏ qua");
            names.Should().Contain("gui_canh_bao", "công cụ hệ thống của việc nền được dùng (khác trò chuyện)");

            // Bên gọi tự khai OnlyTools rộng hơn → chỉ lấy phần giao với danh sách của việc.
            var narrow = new FakeModel((_, _) => Task.FromResult(FakeModel.Text("x")));
            (await JobAskAsync(f, narrow, AgentTestTicket.Job("acc-month"), only: ["get_ton_kho", "hop_khay", "tra_luong"])).Status.Should().Be(200);
            narrow.Requests[0].Tools.Select(t => t.Name).Where(n => !n.StartsWith("chuyen_", StringComparison.Ordinal)).Should().BeEquivalentTo(["hop_khay"]);

            // Việc tóm tắt tài liệu: có ghi_tom_tat (chỉ của việc nền), KHÔNG có ghi_ban_chu.
            var know = new FakeModel((_, _) => Task.FromResult(FakeModel.Text("x")));
            (await JobAskAsync(f, know, AgentTestTicket.Job("know-doc-summary"))).Status.Should().Be(200);
            know.Requests[0].Tools.Select(t => t.Name).Should().Contain("ghi_tom_tat").And.NotContain("ghi_ban_chu");
        }

        [Fact]
        public async Task Unknown_or_template_task_is_refused_before_model_and_model_cannot_call_other_tools()
        {
            using var f = await FactoryAsync();
            var model = new FakeModel((_, _) => Task.FromResult(FakeModel.Text("x")));
            foreach (var task in new[] { "test", "wh-morning-stock", "cskh-remind" })
            {
                var r = await JobAskAsync(f, model, AgentTestTicket.Job(task));
                r.Status.Should().Be(403, task);
                r.Code.Should().Be(AgentCallResult.MissingAsker, task);
            }
            model.Requests.Should().BeEmpty("vé việc nền không khớp mục AI đang bật → 0 token");

            // Model của việc acc-month gọi công cụ ngoài danh sách → lõi từ chối; gateway in-process cũng từ chối.
            var rogue = new FakeModel((req, n) => Task.FromResult(n == 1 ? FakeModel.Use("chung_tu_ke_toan") : FakeModel.Text("xong")));
            var rr = await JobAskAsync(f, rogue, AgentTestTicket.Job("acc-month"));
            rr.Status.Should().Be(200, rr.Message);
            rr.ToolCalls.Should().ContainSingle(t => t.Name == "chung_tu_ke_toan" && t.Status != 200);
            using var scope = f.Services.CreateScope();
            var gw = scope.ServiceProvider.GetRequiredService<IAgentGatewayService>();
            var call = await gw.CallForAssistantAsync("ACC", AgentTestTicket.Job("acc-month"), "chung_tu_ke_toan", JsonSerializer.SerializeToElement(new { }), "a287-gw");
            call.Status.Should().Be(403);
            call.Message.Should().Contain("danh sách của việc nền");
            (await gw.CallForAssistantAsync("ACC", AgentTestTicket.Job("acc-month"), "hop_khay", JsonSerializer.SerializeToElement(new { }), "a287-gw2")).Status.Should().Be(200);
        }

        [Fact]
        public async Task Runner_skips_with_reason_instead_of_failing()
        {
            using var f = await FactoryAsync(("Agent:Assistant:Url", ""));
            using (var scope = f.Services.CreateScope())
            {
                var run = scope.ServiceProvider.GetRequiredService<IAgentAiJobService>();
                var monday = new DateTime(2026, 12, 21, 22, 0, 0);
                var noUrl = await run.RunAsync("know-review", monday, CancellationToken.None);
                noUrl.Status.Should().Be(JobRunStatus.Skipped);
                noUrl.Message.Should().Contain("Agent:Assistant:Url");
                (await run.RunAsync("know-review", monday.AddDays(1), CancellationToken.None)).Message.Should().Contain("không phải ngày chạy");
                (await run.RunAsync("wh-morning-stock", monday, CancellationToken.None)).Message.Should().Contain("không còn trong lịch AI");
            }
            using var f2 = await FactoryAsync(("Agent:Assistant:Url", "http://127.0.0.1:9"), ("Agent:Assistant:JobTimeoutSeconds", "30"));
            using var s2 = f2.Services.CreateScope();
            var down = await s2.ServiceProvider.GetRequiredService<IAgentAiJobService>().RunAsync("know-doc-summary", new DateTime(2026, 12, 22, 21, 0, 0), CancellationToken.None);
            down.Status.Should().Be(JobRunStatus.Skipped, "toolgateway không chạy → bỏ qua có nhật ký, không làm hỏng vòng job");
            down.Message.Should().Contain("toolgateway");
        }
    }
}

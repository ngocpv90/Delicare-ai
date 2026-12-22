using System.Text.Json;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-28.1 (D-214 f1): gateway không bao giờ trả dữ liệu khi không biết người hỏi. Chỉ 2 loại danh tính được nhận:
    /// vé người hỏi (web: / Telegram đã liên kết / zalo:) và vé việc nền job: do Job ký bằng Jwt:SigningKey; "sched:" tự khai trong CorrelationId không còn được tin.
    /// </summary>
    public class AgentAskerAi281Tests
    {
        private static async Task<AgentCallResult> Call(InMemoryApiFactory f, string? onBehalf, string correlation = "a281", string tool = "get_ton_kho")
        {
            using var scope = f.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IAgentGatewayService>().CallAsync(new AgentCallRequest
            {
                AgentCode = "WH", AgentKey = AgentGatewayAi2Tests.WhKey, OnBehalfOf = onBehalf, Tool = tool, Arguments = JsonSerializer.SerializeToElement(new { }), CorrelationId = correlation,
            });
        }

        [Fact]
        public async Task No_asker_forged_sched_and_bad_job_tickets_are_refused()
        {
            using var f = AgentGatewayAi2Tests.Factory();
            await AgentGatewayAi2Tests.SeedAsync(f);

            foreach (var (obo, corr, why) in new (string?, string, string)[]
            {
                (null, "a281", "không người hỏi"),
                ("", "a281", "người hỏi rỗng"),
                ("   ", "a281", "người hỏi toàn khoảng trắng"),
                (null, "sched:wh-morning-stock:202612030530", "sched: tự khai không còn được tin"),
                ("job:wh-morning-stock:9999999999:" + new string('0', 64), "a281", "vé job sai chữ ký"),
                (AgentTestTicket.Job("wh-x", minutes: -1), "a281", "vé job hết hạn"),
                (AgentTestTicket.Job("wh-x")[..^2] + "zz", "a281", "vé job chữ ký không phải hex"),
                ("job:WH X:1:ab", "a281", "mã việc lạ"),
                ("job:", "a281", "vé rỗng"),
            })
            {
                var r = await Call(f, obo, corr);
                r.Status.Should().Be(403, why);
                r.Code.Should().Be(AgentCallResult.MissingAsker, why);
                r.Data.Should().BeNull(why);
            }
            var ping = await Call(f, null, tool: "ping");
            ping.Status.Should().Be(403, "kể cả ping – không biết ai hỏi thì không trả gì");

            // Vé ký bằng khóa khác (máy khác / khóa cũ) → từ chối.
            var other = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SigningKey"] = "khoa-khac-0123456789-abcdefghijklmnopqrstuvwxyz" }).Build();
            (await Call(f, AgentJobTicket.Issue(other, "wh-x", DateTime.UtcNow))).Code.Should().Be(AgentCallResult.MissingAsker);

            // Vé hợp lệ → chạy (quyền agent), log ghi lý do từ chối cho các lượt trên.
            (await Call(f, AgentTestTicket.Job("wh-morning-stock"))).Status.Should().Be(200);
            var logs = await f.QueryAsync(db => db.IntegrationLog.AsNoTracking().Where(l => l.DirectionCode == "IN" && l.HttpStatus == 403).ToListAsync());
            logs.Should().NotBeEmpty();
        }

        [Fact]
        public void Job_ticket_rejects_bad_task_ids_and_round_trips()
        {
            var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SigningKey"] = InMemoryApiFactory.SigningKey }).Build();
            var now = DateTime.UtcNow;
            AgentJobTicket.Verify(cfg, AgentJobTicket.Issue(cfg, "know-review", now), now).Should().Be("know-review");
            AgentJobTicket.Verify(cfg, AgentJobTicket.Issue(cfg, "know-review", now, 1), now.AddMinutes(2)).Should().BeNull("hết hạn");
            FluentActions.Invoking(() => AgentJobTicket.Issue(cfg, "Know Review", now)).Should().Throw<ArgumentException>();
            FluentActions.Invoking(() => AgentJobTicket.Issue(cfg, "a:b", now)).Should().Throw<ArgumentException>("không chèn được dấu :");
            var empty = new ConfigurationBuilder().Build();
            AgentJobTicket.Verify(empty, AgentJobTicket.Issue(cfg, "x", now), now).Should().BeNull("thiếu khóa thì không vé nào hợp lệ");
            AgentWebTicket.Verify(cfg, AgentJobTicket.Issue(cfg, "x", now), now).Should().BeNull("vé job không dùng làm vé người hỏi");
        }
    }
}

using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-28.9 (D-215 g): màn "Vận hành trợ lý" – Tổng quan đếm câu hỏi nhanh / câu AI, "model cơ bản tự xong" (mọi dòng chi phí của lượt chỉ dùng model mặc định),
    /// chi phí theo mảng (chỉ người có quyền Chi phí &amp; hạn mức); Nhật ký lọc theo phòng ban / người hỏi, cột Chức năng = tên nghiệp vụ.
    /// </summary>
    public class AgentOpsAi289Tests
    {
        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string name, Guid? unit, params string[] menus)
        {
            Guid u = Guid.NewGuid(), g = Guid.NewGuid(), person = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Person.Add(new Person { Id = person, FullName = "Người " + name });
                db.User.Add(new User { Id = u, UserName = name, PersonId = person, PassWord = "!NO-LOGIN!", IsActive = true, AccountType = "INTERNAL" });
                if (unit != null)
                {
                    db.Employee.Add(new Employee { Id = Guid.NewGuid(), Code = name, EmployeeCode = name, FullName = name, PersonId = person, OrganizationUnitId = unit, Status = "Active" });
                }
                db.UserGroup.Add(new UserGroup { Id = g, Name = "G-" + name, Code = "G-" + name });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = u, UserGroupId = g });
                foreach (var link in menus)
                {
                    var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(x => x.MetaLink == link);
                    if (m == null)
                    {
                        m = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, LevelShow = 2, IsActive = true };
                        db.ObjectMenu.Add(m);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = g, ObjectMenuId = m.Id, AllowAccess = true });
                }
            });
            return u;
        }

        private static IntegrationLog Chat(Guid user, string agent, string corr, DateTime at) => new()
        {
            Id = Guid.NewGuid(), DirectionCode = "OUT", OperationCode = AgentQa.ChatOperation, CorrelationId = corr, RequestAt = at, ResponseAt = at.AddSeconds(3), LogStatus = "Succeeded",
            ErrorCode = "CHAT:" + agent, ErrorMessage = AgentQa.ChatJson(user, 10, null, "Câu " + corr, "Trả lời", null, 3000, "ok", [], null, "WEB"), CreatedDate = at, CreatedBy = user, IsDeleted = false,
        };

        private static IntegrationLog Cost(string agent, string corr, string model, decimal vnd, DateTime at) => new()
        {
            Id = Guid.NewGuid(), DirectionCode = "COST", OperationCode = AgentCostService.Operation, CorrelationId = corr, IdempotencyKey = "COST:" + agent + ":" + corr, RequestAt = at, ResponseAt = at,
            LogStatus = "Succeeded", ErrorCode = "COST:" + agent, ErrorMessage = JsonSerializer.Serialize(new { Agent = agent, Model = model, In = 1000, Out = 200, Vnd = vnd }), CreatedDate = at, IsDeleted = false,
        };

        private static IntegrationLog Quick(Guid user, string agent, DateTime at) => new()
        {
            Id = Guid.NewGuid(), DirectionCode = "IN", OperationCode = "get_ton_kho", CorrelationId = "quick:" + Guid.NewGuid().ToString("N")[..8], RequestAt = at, ResponseAt = at, HttpStatus = 200,
            LogStatus = "Succeeded", ErrorCode = AgentQuickService.LogPrefix + agent, ErrorMessage = "{\"rows\":1,\"tokens\":0}", CreatedDate = at, CreatedBy = user, IsDeleted = false,
        };

        private static async Task<T> AsAsync<T, TS>(InMemoryApiFactory f, Guid user, Func<TS, Task<T>> call) where TS : notnull
        {
            using var scope = f.Services.CreateScope();
            using var a = scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(user));
            return await call(scope.ServiceProvider.GetRequiredService<TS>());
        }

        [Fact]
        public async Task Overview_counts_quick_ai_fast_and_cost_by_permission()
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync();
            f.CreateAuthorizedClient().Dispose();
            Guid a = await UserAsync(f, "nv289a", null, "#/ai-agents");
            Guid b = await UserAsync(f, "nv289b", null, "#/ai-agents");
            Guid boss = await UserAsync(f, "nv289boss", null, "#/ai-agents", "#/ai-agent-log", "#/ai-cost");
            f.Clock.FixedNow = f.Clock.Today.AddHours(12);
            DateTime now = f.Clock.Now;
            await f.SeedAsync(db =>
            {
                db.IntegrationLog.Add(Chat(a, "WH", "chat:a289000000000001", now.AddMinutes(-30)));
                db.IntegrationLog.Add(Chat(b, "WH", "chat:b289000000000001", now.AddMinutes(-20)));
                db.IntegrationLog.Add(Cost("WH", "chat:a289000000000001", "claude-haiku-5-5", 300, now.AddMinutes(-30)));
                db.IntegrationLog.Add(Cost("WH", "chat:b289000000000001", "claude-haiku-5-5", 200, now.AddMinutes(-20)));
                db.IntegrationLog.Add(Cost("WH", "chat:b289000000000001#1", "claude-sonnet-5-5", 900, now.AddMinutes(-20))); // chuyển bậc → không tính "tự xong"
                db.IntegrationLog.Add(Quick(a, "WH", now.AddMinutes(-5)));
                db.IntegrationLog.Add(Quick(b, "KITCHEN", now.AddMinutes(-4)));
                db.IntegrationLog.Add(Quick(b, "WH", now.AddDays(-3))); // ngoài kỳ Hôm nay
                return Task.CompletedTask;
            });

            var m = (await AsAsync<AppDelicare.Data.Interface.IResult<AgentMonitorModel>, IAgentMonitorService>(f, boss, s => s.GetMonitor("today"))).Data!;
            m.Kpi.Questions.Should().Be(2);
            m.Kpi.QuickRuns.Should().Be(2);
            m.Kpi.CostTurns.Should().Be(2, "lượt #1 gộp về lượt gốc");
            m.Kpi.FastTurns.Should().Be(1);
            m.Kpi.FastPct.Should().Be(50m);
            m.Kpi.CostVnd.Should().Be(1400m);
            var wh = m.ListAgent.Single(x => x.Code == "WH");
            wh.QuickRuns.Should().Be(1);
            wh.CostVnd.Should().Be(1400m);
            m.ListAgent.Single(x => x.Code == "KITCHEN").QuickRuns.Should().Be(1);
            (await AsAsync<AppDelicare.Data.Interface.IResult<AgentMonitorModel>, IAgentMonitorService>(f, boss, s => s.GetMonitor("7d"))).Data!.Kpi.QuickRuns.Should().Be(3);

            var ma = (await AsAsync<AppDelicare.Data.Interface.IResult<AgentMonitorModel>, IAgentMonitorService>(f, a, s => s.GetMonitor("today"))).Data!;
            ma.Kpi.QuickRuns.Should().Be(1, "không có quyền Nhật ký – chỉ câu của chính mình");
            ma.Kpi.CostTurns.Should().Be(1);
            ma.Kpi.FastPct.Should().Be(100m);
            ma.Kpi.CostVnd.Should().BeNull("không có quyền Chi phí & hạn mức");
            ma.ListAgent.Should().OnlyContain(x => x.CostVnd == null);
        }

        [Fact]
        public async Task Activity_filters_by_department_and_asker_and_shows_business_tool_name()
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync();
            f.CreateAuthorizedClient().Dispose();
            Guid kitchen = Guid.NewGuid(), store = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.OrganizationUnit.Add(new OrganizationUnit { Id = kitchen, Code = "B289", Name = "Bếp 289" });
                db.OrganizationUnit.Add(new OrganizationUnit { Id = store, Code = "K289", Name = "Kho 289" });
                if (!await db.IntegrationChannel.AnyAsync(c => c.ChannelCode == AgentGatewayService.ChannelCode))
                {
                    db.IntegrationChannel.Add(new IntegrationChannel { Id = Guid.NewGuid(), ChannelCode = AgentGatewayService.ChannelCode, ChannelName = "Hermes", ProviderCode = "HERMES", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                }
            });
            Guid a = await UserAsync(f, "nv289k", kitchen);
            Guid b = await UserAsync(f, "nv289w", store);
            Guid boss = await UserAsync(f, "nv289log", null, "#/ai-agent-log");
            Guid ch = await f.QueryAsync(db => db.IntegrationChannel.Where(c => c.ChannelCode == AgentGatewayService.ChannelCode).Select(c => c.Id).FirstAsync());
            DateTime now = f.Clock.Now;
            IntegrationLog Call(Guid user, string tool) => new()
            {
                Id = Guid.NewGuid(), IntegrationChannelId = ch, DirectionCode = "IN", OperationCode = tool, CorrelationId = "chat:" + Guid.NewGuid().ToString("N")[..16], RequestAt = now.AddMinutes(-3), ResponseAt = now,
                HttpStatus = 200, LogStatus = "Succeeded", ErrorCode = "AGENT:WH", ErrorMessage = JsonSerializer.Serialize(new { user, onBehalfOf = "web:x", ms = 12, rows = 2 }), CreatedDate = now, IsDeleted = false,
            };
            await f.SeedAsync(db =>
            {
                db.IntegrationLog.Add(Call(a, "get_ton_kho"));
                db.IntegrationLog.Add(Call(a, "get_ton_kho"));
                db.IntegrationLog.Add(Call(b, "get_ton_kho"));
                return Task.CompletedTask;
            });
            async Task<AgentActivityPageModel> Q(AgentActivityRequest r) => (await AsAsync<AppDelicare.Data.Interface.IResult<AgentActivityPageModel>, IAgentAdminService>(f, boss, s => s.GetActivity(r))).Data!;

            (await Q(new AgentActivityRequest { Agent = "WH" })).Total.Should().Be(3);
            (await Q(new AgentActivityRequest { Dept = kitchen.ToString("N") })).Total.Should().Be(2);
            (await Q(new AgentActivityRequest { Dept = store.ToString("N") })).Total.Should().Be(1);
            (await Q(new AgentActivityRequest { User = b })).Total.Should().Be(1);
            (await Q(new AgentActivityRequest { User = b, Dept = kitchen.ToString("N") })).Total.Should().Be(0, "người không thuộc phòng ban đã lọc");
            var page = await Q(new AgentActivityRequest { User = a });
            page.ListRow.Should().OnlyContain(r => r.AskingUserId == a);
            page.ListRow[0].ToolName.Should().NotBeNullOrWhiteSpace().And.NotBe("get_ton_kho", "cột Chức năng hiện tên nghiệp vụ");
            page.ListDeptOption.Select(o => o.Name).Should().Contain(["Bếp 289", "Kho 289"]);
        }
    }
}

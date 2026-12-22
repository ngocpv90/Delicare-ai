using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-25.7 (D-151): kiểm soát chi phí API – (a) chạm Agent:BudgetHardStopPct % ngân sách → Agent/Chat + ToolGateway từ chối chat AI, việc theo lịch / báo chi phí / Hỏi nhanh vẫn chạy;
    /// đổi ngân sách (quyền Sửa ai-cost, AuditChange) mở lại; (b) chi phí = token × Agent:Pricing:&lt;mô hình&gt; (khớp tiền tố), theo người hỏi / kênh / mô hình; cảnh báo 80 % đúng 1 lần / tháng.
    /// </summary>
    public class AgentBudgetAi257Tests
    {
        private static async Task<AgentCallResult> CallAsync(InMemoryApiFactory f, string agent, string tool, object args, string? onBehalfOf = null, string correlation = "a257")
        {
            using var scope = f.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IAgentGatewayService>().CallAsync(new AgentCallRequest
            {
                AgentCode = agent, AgentKey = AgentToolsAi3Tests.Key, Tool = tool, Arguments = JsonSerializer.SerializeToElement(args), OnBehalfOf = onBehalfOf ?? (correlation.StartsWith("sched:", StringComparison.Ordinal) ? AgentTestTicket.Job("wh-morning-stock") : AgentWebTicket.Issue(scope.ServiceProvider.GetRequiredService<IConfiguration>(), InMemoryApiFactory.UserId, DateTime.UtcNow)), CorrelationId = correlation,
            });
        }

        private static async Task<AgentCostModel> CostAsync(InMemoryApiFactory f)
        {
            using var scope = f.Services.CreateScope();
            return (await scope.ServiceProvider.GetRequiredService<IAgentCostService>().GetCost(null)).Data!;
        }

        private static (string, string)[] Pricing(params (string, string)[] more) =>
        [
            ("Agent:UsdToVnd", "25000"),
            ("Agent:Pricing:claude-haiku-5-5:InputPerMTok", "0.10"), ("Agent:Pricing:claude-haiku-5-5:OutputPerMTok", "0.50"),
            ("Agent:Pricing:claude-sonnet-5-5:InputPerMTok", "2"), ("Agent:Pricing:claude-sonnet-5-5:OutputPerMTok", "10"),
            .. more,
        ];

        [Fact]
        public async Task Cost_uses_configured_model_price_and_breaks_down_by_asker_channel_and_model()
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync(Pricing());
            f.CreateAuthorizedClient().Dispose();
            // Người hỏi = admin của test (có quyền dùng Trợ lý); Telegram 8899 liên kết cùng tài khoản.
            Guid asker = InMemoryApiFactory.UserId, tg = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = tg, ChannelCode = "TELEGRAM_A257", ChannelName = "TG", ProviderCode = "TELEGRAM", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                db.UserExternalIdentity.Add(new UserExternalIdentity { Id = Guid.NewGuid(), UserId = asker, IntegrationChannelId = tg, ExternalUserId = "8899", LinkedAt = DateTime.Today, IdentityStatus = "Active" });
                return Task.CompletedTask;
            });
            string ticket;
            using (var s = f.Services.CreateScope())
            {
                ticket = AgentWebTicket.Issue(s.ServiceProvider.GetRequiredService<IConfiguration>(), asker, DateTime.UtcNow);
            }

            // Haiku: 1 triệu token vào × 0,10 + 200 nghìn token ra × 0,50 = 0,2 USD = 5.000 đ – tên có hậu tố ngày vẫn khớp tiền tố; chi_phi Hermes báo bị bỏ qua.
            var r1 = await CallAsync(f, "VIVI", "bao_chi_phi", new { mo_hinh = "claude-haiku-5-5-20261101", token_vao = 1_000_000, token_ra = 200_000, chi_phi = 99m, luot = "p1" }, ticket);
            r1.Status.Should().Be(200, r1.Message);
            ((JsonNode)r1.Data!)["chiPhiVnd"]!.GetValue<decimal>().Should().Be(5_000m);
            ((JsonNode)r1.Data!)["nguon"]!.GetValue<string>().Should().Be("don_gia_cau_hinh");
            // Sonnet: 10 nghìn vào × 2 + 2 nghìn ra × 10 = 0,04 USD = 1.000 đ – việc theo lịch.
            (await CallAsync(f, "WH", "bao_chi_phi", new { mo_hinh = "claude-sonnet-5-5", token_vao = 10_000, token_ra = 2_000, luot = "p2" }, null, "sched:wh-x:202612030530")).Status.Should().Be(200);
            // Mô hình chưa có đơn giá → dùng chi_phi Hermes báo; thiếu cả hai → 400.
            var r3 = await CallAsync(f, "QA", "bao_chi_phi", new { mo_hinh = "mo-hinh-la", token_vao = 10, token_ra = 10, chi_phi = 0.1m, luot = "p3" }, "8899");
            ((JsonNode)r3.Data!)["chiPhiVnd"]!.GetValue<decimal>().Should().Be(2_500m);
            var r4 = await CallAsync(f, "QA", "bao_chi_phi", new { mo_hinh = "mo-hinh-la", token_vao = 10, luot = "p4" });
            r4.Status.Should().Be(400);
            r4.Message.Should().Contain("Agent:Pricing");

            var cost = await CostAsync(f);
            cost.TotalVnd.Should().Be(8_500m);
            cost.PricedTurns.Should().Be(2);
            cost.ReportedTurns.Should().Be(1);
            cost.TokensIn.Should().Be(1_010_010);
            cost.ListChannel.Select(c => (c.Key, c.CostVnd)).Should().BeEquivalentTo([("WEB", 5_000m), ("TELEGRAM", 2_500m), ("LICH", 1_000m)]);
            cost.ListAsker.Should().Contain(a => a.Name == "test-admin" && a.CostVnd == 7_500m && a.Turns == 2);
            cost.ListModel.Select(m => m.Key).Should().Contain(["claude-haiku-5-5-20261101", "claude-sonnet-5-5", "mo-hinh-la"]);
            cost.ScheduleTurns.Should().Be(1);
            cost.ChatModel.Should().Be("claude-sonnet-5-5");
            cost.ScheduleModel.Should().Be("claude-haiku-5-5");
            // Tab chi phí khớp tổng token trong IntegrationLog (agent_cost).
            var logged = await f.QueryAsync(db => db.IntegrationLog.Where(l => l.OperationCode == AgentCostService.Operation && !l.IsDeleted).Select(l => l.ErrorMessage).ToListAsync());
            logged.Sum(x => JsonNode.Parse(x!)!["In"]!.GetValue<long>()).Should().Be(cost.TokensIn);
        }

        [Fact]
        public async Task Hard_stop_blocks_ai_chat_but_not_schedule_cost_or_quick_and_raising_budget_reopens()
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync(Pricing(("Agent:MonthlyBudget", "100000"), ("Agent:CostAlertPct", "80"), ("Agent:BudgetHardStopPct", "100")));
            using var admin = f.CreateAuthorizedClient();
            Guid ceo = Guid.NewGuid(), g = Guid.NewGuid(), dh = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = dh, ChannelCode = "WEB", ChannelName = "Thông báo web", ProviderCode = "WEB", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" }); // BOT-OFF-5 (D-208): tin ghi kênh WEB, người nhận = UserId
                db.User.Add(new User { Id = ceo, UserName = "ceo-a257", IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = g, Name = "CEO-A257", Code = "CEO-A257" });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = ceo, UserGroupId = g });
                var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/ai-cost"); // AI-28.9b: cảnh báo chi phí gửi người có quyền Chi phí & hạn mức
                if (menu == null)
                {
                    menu = new ObjectMenu { Id = Guid.NewGuid(), Name = "Chi phí & hạn mức", MetaLink = "#/ai-cost", LevelShow = 2, IsActive = true };
                    db.ObjectMenu.Add(menu);
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = g, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = true, AllowEdit = true });
            });
            await AssistantEvalAi2810Tests.GrantAssistantAsync(f, ceo); // AI-28.10: hỏi AI cần quyền mục Trợ lý
            int Alerts() => f.QueryAsync(db => db.OutboundMessage.CountAsync(m => m.MessageType == NotificationCatalog.AgentCostAlert)).GetAwaiter().GetResult();

            (await CallAsync(f, "WH", "get_ton_kho", new { })).Status.Should().Be(200, "chưa tới ngưỡng");
            await CallAsync(f, "VIVI", "bao_chi_phi", new { chi_phi = 85_000m, don_vi = "VND", luot = "b1" });
            await CallAsync(f, "VIVI", "bao_chi_phi", new { chi_phi = 5_000m, don_vi = "VND", luot = "b2" });
            Alerts().Should().Be(1, "80 % gửi đúng 1 lần / tháng");
            (await CallAsync(f, "WH", "get_ton_kho", new { })).Status.Should().Be(200, "90 % chưa chặn");

            await CallAsync(f, "VIVI", "bao_chi_phi", new { chi_phi = 15_000m, don_vi = "VND", luot = "b3" });
            Alerts().Should().Be(2, "chạm 100 % = ngưỡng chặn → 1 tin 'đã dừng chat AI'");
            var payloads = await f.QueryAsync(db => db.OutboundMessage.Where(m => m.MessageType == NotificationCatalog.AgentCostAlert).Select(m => m.PayloadJson).ToListAsync());
            payloads.Select(x => JsonNode.Parse(x!)!["data"]!["title"]!.GetValue<string>()).Should().ContainSingle(t => t.Contains("ĐÃ DỪNG chat AI"));

            var blocked = await CallAsync(f, "WH", "get_ton_kho", new { });
            blocked.Status.Should().Be(429);
            blocked.Code.Should().Be(AgentCostService.BlockedCode);
            blocked.Message.Should().Be("Đã dùng hết ngân sách AI tháng này – liên hệ quản trị");
            (await CallAsync(f, "WH", "get_ton_kho", new { }, null, "sched:wh-morning-stock:202612030530")).Status.Should().Be(200, "việc theo lịch vẫn chạy");
            (await CallAsync(f, "VIVI", "bao_chi_phi", new { chi_phi = 1_000m, don_vi = "VND", luot = "b4" })).Status.Should().Be(200, "báo chi phí vẫn ghi");
            using (var scope = f.Services.CreateScope())
            using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(ceo)))
            {
                var chat = await scope.ServiceProvider.GetRequiredService<IAgentChatService>().Chat(new AgentChatRequest { Agent = "VIVI", Message = "Hôm nay thế nào?" });
                chat.ResponseCode.Should().NotBe(200);
                chat.ResponseMessage.Should().Be(AgentCostService.BlockedMessage);
            }
            var quick = await admin.PostAsJsonAsync("/api/Agent/RunQuick", new { id = "wh-ton-kho" });
            JsonDocument.Parse(await quick.Content.ReadAsStringAsync()).RootElement.GetProperty("responseCode").GetInt32().Should().Be(200, "Hỏi nhanh (0 token) vẫn chạy");
            (await CostAsync(f)).Blocked.Should().BeTrue();

            // Đổi ngân sách qua API (admin) – thiếu lý do → lỗi; đủ → mở lại, AuditChange.
            var bad = JsonDocument.Parse(await (await admin.PostAsJsonAsync("/api/Agent/SetBudget", new { budget = 300000 })).Content.ReadAsStringAsync()).RootElement;
            bad.GetProperty("responseCode").GetInt32().Should().NotBe(200);
            var ok = JsonDocument.Parse(await (await admin.PostAsJsonAsync("/api/Agent/SetBudget", new { budget = 300000, note = "Tăng cho tháng cao điểm" })).Content.ReadAsStringAsync()).RootElement;
            ok.GetProperty("responseCode").GetInt32().Should().Be(200, ok.ToString());
            ok.GetProperty("data").GetProperty("blocked").GetBoolean().Should().BeFalse();
            ok.GetProperty("data").GetProperty("budgetSource").GetString().Should().Be("CHANGED");
            (await f.QueryAsync(db => db.AuditChange.CountAsync(a => a.EntityName == "AgentBudget"))).Should().Be(1);
            (await CallAsync(f, "WH", "get_ton_kho", new { })).Status.Should().Be(200, "đã mở lại");
            var cost = await CostAsync(f);
            cost.Budget.Should().Be(300_000m);
            cost.ConfigBudget.Should().Be(100_000m);
            cost.ListBudgetChange.Should().ContainSingle(c => c.From == 100_000m && c.To == 300_000m && c.Note == "Tăng cho tháng cao điểm");
            Alerts().Should().Be(2, "nâng ngân sách không gửi lại tin 80 %");
            // Hạ ngân sách xuống dưới số đã dùng → chặn lại + báo ngay (ngưỡng chặn theo mức ngân sách mới; 80 % không gửi lại).
            var low = JsonDocument.Parse(await (await admin.PostAsJsonAsync("/api/Agent/SetBudget", new { budget = 50000, note = "Siết lại" })).Content.ReadAsStringAsync()).RootElement;
            low.GetProperty("data").GetProperty("blocked").GetBoolean().Should().BeTrue();
            low.GetProperty("responseMessage").GetString().Should().Contain("50.000 đ").And.Contain("vẫn đang chặn");
            Alerts().Should().Be(3);
        }

        [Fact]
        public async Task Set_budget_needs_edit_on_ai_cost()
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync();
            using var admin = f.CreateAuthorizedClient();
            Guid plain = Guid.NewGuid();
            await f.SeedAsync(db => { db.User.Add(new User { Id = plain, UserName = "nv-a257", PassWord = "!NO-LOGIN!", IsActive = true, AccountType = "INTERNAL" }); return Task.CompletedTask; });
            using var c = f.CreateAuthorizedClient(plain);
            var r = await c.PostAsJsonAsync("/api/Agent/SetBudget", new { budget = 500000, note = "thử quyền" });
            ((int)r.StatusCode).Should().Be(403);
        }
    }
}

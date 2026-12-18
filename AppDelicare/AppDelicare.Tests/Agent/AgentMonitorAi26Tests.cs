using System.Text.Json;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// AI-26 (D-153): giám sát hỏi đáp Trung tâm Agent – không bảng mới. Lượt chat web lưu câu hỏi / trích trả lời / kết quả / hội thoại vào dòng IntegrationLog agent_chat;
    /// 👍 / 👎 = dòng agent_feedback (chỉ người hỏi); người không có quyền Nhật ký agent chỉ thấy câu của mình; "Giao xử lý" tạo việc 98 Công việc;
    /// agent lỗi ≥ 3 lượt / 60′ → bot Điều hành báo người có quyền Thêm Nhật ký tích hợp (FIN-IT) đúng 1 lần / sự cố.
    /// </summary>
    public class AgentMonitorAi26Tests
    {
        private static readonly Guid Dh = Guid.Parse("a26a26a2-0000-4000-8000-0000000000d1");

        [Theory]
        [InlineData(false, "", "Hôm nay nhập 12 lô.", "ok")]
        [InlineData(true, "", null, "err")]
        [InlineData(false, "get_ton_kho:Failed:500", "…", "err")]
        [InlineData(false, "get_ton_kho:Denied:429", "…", "err")]
        [InlineData(false, "get_ton_kho:Denied:403", "Anh / chị chưa được cấp quyền xem tồn kho.", "deny")]
        [InlineData(false, "", "Em chưa được cấp quyền xem mục này", "deny")]
        [InlineData(false, "get_ton_kho:Succeeded:200:0", "Không thấy lô nào.", "nodata")]
        [InlineData(false, "get_ton_kho:Succeeded:200:5", "## 📦 Tồn kho ❌ Chưa đủ dữ liệu để kết luận", "nodata")]
        [InlineData(false, "get_ton_kho:Succeeded:200:5,ping:Succeeded:200", "Kho còn 5 lô ✅", "ok")]
        public void Classify_follows_business_rules(bool failed, string tools, string? reply, string expected)
        {
            var list = tools.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(':'))
                .Select(p => (p[0], (string?)p[1], (int?)int.Parse(p[2]), p.Length > 3 ? (int?)int.Parse(p[3]) : null));
            AgentQa.Classify(failed, list, reply).Should().Be(expected);
        }

        [Fact]
        public void Stored_answer_hides_technical_details_and_fits_log_column()
        {
            string reply = "## 💰 Giá vốn ⚠ Cần chú ý\n```kpi\nGiá vốn | 31.200 đ\n```\nGiá chưa gồm nhân công (laborIncluded = false), lượt chat:0123456789abcdef, công cụ `get_gia_von` / mcp__delicare__get_gia_von.\n```sources\nGiá vốn · cập nhật 21:38\n```";
            string plain = AgentQa.Plain(reply);
            plain.Should().Contain("Giá vốn: 31.200 đ").And.Contain("📎 Giá vốn · cập nhật 21:38");
            plain.Should().NotContain("laborIncluded").And.NotContain("chat:0123").And.NotContain("get_gia_von").And.NotContain("mcp__").And.NotContain("```");
            plain.Should().StartWith("💰 Giá vốn").And.NotContain("##"); // tiêu đề Markdown thành chữ thường (Telegram / trích lưu)
            AgentQa.Plain("- **Kho khô**: đủ").Should().Be("• Kho khô: đủ");
            string json = AgentQa.ChatJson(Guid.NewGuid(), 50, null, new string('q', 900), string.Concat(Enumerable.Repeat("Trả lời dài. ", 400)), "c-1", 3200, "ok", ["get_ton_kho"], "scm-inv-balance", "PANEL");
            json.Length.Should().BeLessThanOrEqualTo(2000);
            var j = JsonDocument.Parse(json).RootElement;
            j.GetProperty("q").GetString()!.Length.Should().BeLessThanOrEqualTo(AgentQa.QuestionMax + 1);
            j.GetProperty("conv").GetString().Should().Be("c-1");
            j.GetProperty("ch").GetString().Should().Be("PANEL");
            j.TryGetProperty("in", out _).Should().BeFalse("gõ chữ giữ dạng nhật ký cũ");
            JsonDocument.Parse(AgentQa.ChatJson(Guid.NewGuid(), 5, "lỗi", "q", null, null, 1, "err", [], null, "WEB", AgentQa.VoiceInput)).RootElement.GetProperty("in").GetString().Should().Be("VOICE");
        }

        private static async Task<Guid> UserAsync(InMemoryApiFactory f, string name, params (string Link, bool Add)[] menus)
        {
            Guid u = Guid.NewGuid(), g = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.User.Add(new User { Id = u, UserName = name, PassWord = "!NO-LOGIN!", IsActive = true, AccountType = "INTERNAL" });
                db.UserGroup.Add(new UserGroup { Id = g, Name = "G-" + name, Code = "G-" + name });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = u, UserGroupId = g });
                foreach (var (link, add) in menus)
                {
                    var m = await db.ObjectMenu.FirstOrDefaultAsync(x => x.MetaLink == link) ?? db.ObjectMenu.Local.FirstOrDefault(x => x.MetaLink == link);
                    if (m == null)
                    {
                        m = new ObjectMenu { Id = Guid.NewGuid(), Name = link, MetaLink = link, LevelShow = 2, IsActive = true };
                        db.ObjectMenu.Add(m);
                    }
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = g, ObjectMenuId = m.Id, AllowAccess = true, AllowAdd = add, AllowEdit = add });
                }
            });
            return u;
        }

        private static Task SeedChatAsync(InMemoryApiFactory f, Guid user, string agent, string corr, DateTime at, string q, string res, double sec, string? conv = null)
            => f.SeedAsync(db =>
            {
                db.IntegrationLog.Add(new IntegrationLog
                {
                    Id = Guid.NewGuid(), DirectionCode = "OUT", OperationCode = AgentQa.ChatOperation, CorrelationId = corr, RequestAt = at, ResponseAt = at.AddSeconds(sec),
                    LogStatus = res == "err" ? "Failed" : "Succeeded", ErrorCode = "CHAT:" + agent,
                    ErrorMessage = AgentQa.ChatJson(user, q.Length, res == "err" ? "Hermes không phản hồi kịp" : null, q, res == "err" ? null : "Trả lời " + q, conv, (long)(sec * 1000), res, [], null, "WEB"),
                    CreatedDate = at, CreatedBy = user, IsDeleted = false,
                });
                return Task.CompletedTask;
            });

        private static async Task<T> AsAsync<T>(InMemoryApiFactory f, Guid user, Func<IAgentMonitorService, Task<T>> call)
        {
            using var scope = f.Services.CreateScope();
            using var a = scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(user));
            return await call(scope.ServiceProvider.GetRequiredService<IAgentMonitorService>());
        }

        [Fact]
        public async Task Web_chat_stores_question_result_and_conversation_without_technical_details()
        {
            var (port, body) = AgentCostChatAi13Tests.FakeHermes("## 📦 Tồn kho ❌ Chưa đủ dữ liệu để kết luận\nTrường laborIncluded chưa có số.");
            using var f = await AgentToolsAi3Tests.FactoryAsync(("Agent:HermesApiUrl", $"http://127.0.0.1:{port}"));
            f.CreateAuthorizedClient().Dispose();
            Guid u = await UserAsync(f, "nv-a26-chat", ("#/ai-agents", false));
            using (var scope = f.Services.CreateScope())
            using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(u)))
            {
                var r = await scope.ServiceProvider.GetRequiredService<IAgentChatService>().Chat(new AgentChatRequest
                {
                    Agent = "WH", Message = "Tồn kho gạo hôm nay?", Conv = "cv-a26", Channel = "PANEL", Route = "scm-inv-balance", RecordId = "LO-1", ScreenName = "Tồn kho", InputMode = "voice",
                });
                r.ResponseCode.Should().Be(200, r.ResponseMessage);
                r.Data!.Result.Should().Be("nodata");
                r.Data.Conv.Should().Be("cv-a26");
            }
            string raw = await body;
            System.Text.Json.Nodes.JsonNode.Parse(raw[(raw.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4)..])!["messages"]![0]!["content"]!.GetValue<string>()
                .Should().Be("[Người hỏi đang xem màn Tồn kho · bản ghi LO-1] Tồn kho gạo hôm nay?");
            var row = await f.QueryAsync(db => db.IntegrationLog.AsNoTracking().SingleAsync(l => l.OperationCode == AgentQa.ChatOperation));
            var j = JsonDocument.Parse(row.ErrorMessage!).RootElement;
            j.GetProperty("q").GetString().Should().Be("Tồn kho gạo hôm nay?", "lưu câu hỏi gốc, không kèm ngữ cảnh màn");
            j.GetProperty("res").GetString().Should().Be("nodata");
            j.GetProperty("ch").GetString().Should().Be("PANEL");
            j.GetProperty("route").GetString().Should().Be("scm-inv-balance");
            j.GetProperty("in").GetString().Should().Be(AgentQa.VoiceInput, "AI-27: câu hỏi nói bằng giọng – chỉ ghi cờ thống kê");
            j.GetProperty("a").GetString().Should().NotContain("laborIncluded");

            var h = await AsAsync(f, u, s => s.GetHistory(new AgentHistoryRequest { Agent = "WH" }));
            h.Data!.ListRow.Should().ContainSingle();
            h.Data.ListRow[0].Question.Should().Be("Tồn kho gạo hôm nay?");
            h.Data.ListRow[0].Conv.Should().Be("cv-a26");
            h.Data.ListRow[0].Channel.Should().Be("PANEL");
            h.Data.ListRow[0].ListToolCode.Should().BeNull("người không có quyền Sửa Trung tâm Agent không thấy tên kỹ thuật");
            h.Data.Counts["nodata"].Should().Be(1);
        }

        [Fact]
        public async Task Feedback_only_by_asker_latest_vote_wins_and_history_scoped_by_log_permission()
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync();
            f.CreateAuthorizedClient().Dispose();
            Guid a = await UserAsync(f, "nv-a26-a", ("#/ai-agents", false));
            Guid b = await UserAsync(f, "nv-a26-b", ("#/ai-agents", false));
            Guid boss = await UserAsync(f, "nv-a26-log", ("#/ai-agents", false), ("#/ai-agent-log", false));
            f.Clock.FixedNow = f.Clock.Today.AddHours(12); // giữa trưa – "Hôm nay" không bị lệch khi chạy sát nửa đêm
            DateTime now = f.Clock.Now;
            await SeedChatAsync(f, a, "WH", "chat:a000000000000001", now.AddMinutes(-30), "Tồn kho gạo?", "ok", 4);
            await SeedChatAsync(f, b, "WH", "chat:b000000000000001", now.AddMinutes(-20), "Lô cận hạn?", "nodata", 6);
            await SeedChatAsync(f, b, "QA", "chat:b000000000000002", now.AddMinutes(-10), "Tồn kho gạo ?", "ok", 2);

            (await AsAsync(f, b, s => s.Feedback(new AgentFeedbackRequest { CorrelationId = "chat:a000000000000001", Vote = "down" }))).ResponseCode.Should().Be(403, "chỉ người hỏi");
            (await AsAsync(f, a, s => s.Feedback(new AgentFeedbackRequest { CorrelationId = "chat:a000000000000001", Vote = "up" }))).ResponseCode.Should().Be(200);
            var down = await AsAsync(f, a, s => s.Feedback(new AgentFeedbackRequest { CorrelationId = "chat:a000000000000001", Vote = "down", Reason = "Số liệu chưa đúng kho" }));
            down.ResponseCode.Should().Be(200, down.ResponseMessage);
            (await f.QueryAsync(db => db.IntegrationLog.CountAsync(l => l.OperationCode == AgentQa.FeedbackOperation))).Should().Be(2, "sổ chỉ ghi thêm – đổi ý thêm dòng, dòng mới nhất có hiệu lực");
            (await AsAsync(f, a, s => s.Feedback(new AgentFeedbackRequest { CorrelationId = "chat:a000000000000001", Vote = "down", Reason = "gọi 0912345678" }))).ResponseCode.Should().NotBe(200, "quét SĐT");

            var mine = (await AsAsync(f, a, s => s.GetHistory(new AgentHistoryRequest()))).Data!;
            mine.AllAskers.Should().BeFalse();
            mine.ListRow.Select(r => r.CorrelationId).Should().Equal("chat:a000000000000001");
            mine.ListRow[0].Vote.Should().Be("down");
            mine.ListRow[0].Reason.Should().Be("Số liệu chưa đúng kho");
            var all = (await AsAsync(f, boss, s => s.GetHistory(new AgentHistoryRequest()))).Data!;
            all.AllAskers.Should().BeTrue();
            all.Total.Should().Be(3);
            all.Counts["down"].Should().Be(1);
            (await AsAsync(f, boss, s => s.GetHistory(new AgentHistoryRequest { Filter = "nodata" }))).Data!.ListRow.Select(r => r.CorrelationId).Should().Equal("chat:b000000000000001");
            (await AsAsync(f, boss, s => s.GetHistory(new AgentHistoryRequest { Q = "cận hạn" }))).Data!.Total.Should().Be(1);

            var m = (await AsAsync(f, boss, s => s.GetMonitor("today"))).Data!;
            m.Kpi.Questions.Should().Be(3);
            m.Kpi.Askers.Should().Be(2);
            m.Kpi.OkPct.Should().Be(67m);
            m.Kpi.Nodata.Should().Be(1);
            m.Kpi.UpPct.Should().Be(0m, "1 đánh giá – 👎");
            m.Kpi.AvgSeconds.Should().Be(4.0);
            m.ListImprove.Select(r => r.CorrelationId).Should().BeEquivalentTo(["chat:a000000000000001", "chat:b000000000000001"]);
            m.ListTop[0].Count.Should().Be(2, "\"Tồn kho gạo?\" và \"Tồn kho gạo ?\" là 1 câu sau chuẩn hóa");
            m.ListAgent.Single(x => x.Code == "WH").Questions.Should().Be(2);
            m.ListAgent.Single(x => x.Code == "WH").ListTrend.Should().HaveCount(7);
            var mA = (await AsAsync(f, a, s => s.GetMonitor("today"))).Data!;
            mA.ListImprove.Select(r => r.CorrelationId).Should().Equal("chat:a000000000000001");
            mA.ListTop.Should().ContainSingle("chỉ câu của chính mình");
        }

        [Fact]
        public async Task Assign_creates_task_note_in_98_and_alert_is_sent_once_per_incident()
        {
            string vault = Path.Combine(Path.GetTempPath(), "dc-a26-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(vault);
            using var f = await AgentToolsAi3Tests.FactoryAsync(("Knowledge:VaultPath", vault), ("Agent:AlertErrorCount", "3"), ("Agent:AlertErrorWindowMinutes", "60"));
            f.CreateAuthorizedClient().Dispose();
            Guid boss = await UserAsync(f, "nv-a26-it", ("#/ai-agents", true), ("#/ai-agent-log", false), ("#/ai-tasks", true), ("#/int-log", true));
            Guid other = await UserAsync(f, "nv-a26-other", ("#/int-log", false));
            await f.SeedAsync(db =>
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = Dh, ChannelCode = "TELEGRAM_DH", ChannelName = "DH", ProviderCode = "TELEGRAM", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                db.BotConfiguration.Add(new BotConfiguration { Id = Guid.NewGuid(), IntegrationChannelId = Dh, BotCode = "DH", BotName = "Điều hành", BotStatus = "Active" });
                db.UserExternalIdentity.Add(new UserExternalIdentity { Id = Guid.NewGuid(), UserId = boss, IntegrationChannelId = Dh, ExternalUserId = "2601", LinkedAt = DateTime.Today, IdentityStatus = "Active" });
                db.UserExternalIdentity.Add(new UserExternalIdentity { Id = Guid.NewGuid(), UserId = other, IntegrationChannelId = Dh, ExternalUserId = "2602", LinkedAt = DateTime.Today, IdentityStatus = "Active" });
                return Task.CompletedTask;
            });
            DateTime now = f.Clock.Now;
            await SeedChatAsync(f, boss, "WH", "chat:e000000000000001", now.AddMinutes(-40), "Lô nào cận hạn?", "err", 60);
            await SeedChatAsync(f, boss, "WH", "chat:e000000000000002", now.AddMinutes(-25), "Lô nào cận hạn?", "err", 60);

            int none = await AsAsync(f, boss, s => s.CheckAlertsAsync(now));
            none.Should().Be(0, "2 lỗi < ngưỡng 3");
            await SeedChatAsync(f, boss, "WH", "chat:e000000000000003", now.AddMinutes(-5), "Tồn kho?", "err", 60);
            int sent = await AsAsync(f, boss, s => s.CheckAlertsAsync(now));
            sent.Should().Be(1);
            (await AsAsync(f, boss, s => s.CheckAlertsAsync(now.AddMinutes(2)))).Should().Be(0, "cùng sự cố không báo lại");
            var msgs = await f.QueryAsync(db => db.OutboundMessage.AsNoTracking().Where(m => m.MessageType == NotificationCatalog.AgentMonitorAlert).ToListAsync());
            msgs.Should().ContainSingle();
            msgs[0].RecipientExternalId.Should().Be("2601", "chỉ người có quyền Thêm Nhật ký tích hợp (FIN-IT)");

            var detail = (await AsAsync(f, boss, s => s.GetAgentDetail("WH"))).Data!;
            detail.State.Should().Be("err");
            detail.ListError.Should().HaveCount(3);
            detail.Name.Should().NotBeNullOrEmpty();

            var r = await AsAsync(f, boss, s => s.Assign(new AgentAssignRequest { CorrelationId = "chat:e000000000000003", Note = "Kiểm cổng dữ liệu kho" }));
            r.ResponseCode.Should().Be(200, r.ResponseMessage);
            // HOME-1 (D-200 h): "Giao xử lý" tạo việc trong bảng việc chung WorkTask (thay ghi chú thư mục 98) – giao FIN-IT, mở ở #/wf-task.
            r.Data!.Path.Should().StartWith("#/wf-task?id=");
            var wt = await f.QueryAsync(db => db.WorkTask.AsNoTracking().Where(t => t.SourceType == WorkTaskCode.QaAsk).ToListAsync());
            wt.Should().ContainSingle();
            wt[0].Title.Should().Contain("Cải thiện câu trả lời");
            (wt[0].Description ?? "").Should().Contain("Tồn kho?").And.Contain("Kiểm cổng dữ liệu kho");
            (await AsAsync(f, boss, s => s.Assign(new AgentAssignRequest { CorrelationId = "chat:e000000000000003" }))).ResponseCode.Should().Be(400, "câu đã giao còn mở → không giao trùng");
            (await AsAsync(f, other, s => s.Assign(new AgentAssignRequest { CorrelationId = "chat:e000000000000003" }))).ResponseCode.Should().Be(404, "không thấy câu của người khác khi không có quyền Nhật ký agent");
        }

        [Fact]
        public async Task Assistant_panel_follows_ai_bot_tro_ly_permission_and_vivi_is_named_tro_ly_dieu_hanh()
        {
            using var f = await AgentToolsAi3Tests.FactoryAsync(("Agent:RouteAgents:scm-inv", "WH"), ("Agent:RouteAgents:qc-", "QA"));
            f.CreateAuthorizedClient().Dispose();
            Guid yes = await UserAsync(f, "nv-a26-tl", ("#/" + AgentCallResult.AssistantScreen, false));
            Guid no = await UserAsync(f, "nv-a26-kho", ("#/ai-agents", false));
            var p = (await AsAsync(f, yes, s => s.GetAssistantPanel())).Data!;
            p.CanUse.Should().BeTrue();
            p.RouteAgents.Should().Contain("scm-inv", "WH").And.Contain("qc-", "QA");
            p.ListAgent.Should().NotBeEmpty();
            var n = (await AsAsync(f, no, s => s.GetAssistantPanel())).Data!;
            n.CanUse.Should().BeFalse();
            n.ListAgent.Should().BeEmpty();
            AgentCenterService.ShortName["VIVI"].Should().Be("Trợ lý điều hành");
        }
    }
}

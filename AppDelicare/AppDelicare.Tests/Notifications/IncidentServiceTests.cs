using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Notifications
{
    /// <summary>
    /// BOT-2.2 → BOT-OFF-5 (D-208): leo thang sự việc trên kênh WEB, đồng hồ giả – chưa ai nhận → leo thang đúng mốc (10′ → COO), không trùng bậc;
    /// đã có người nhận (PayloadJson.incident.claimedBy – chỗ lưu của GAP-INT-04; nút "Nhận xử lý" trên web: GAP-BOTOFF-4) → dừng.
    /// </summary>
    public class IncidentServiceTests
    {
        private static readonly DateTime T0 = new(2026, 12, 15, 9, 0, 0);
        private static readonly Guid Web = Guid.Parse("88888888-0000-4000-8000-0000000000a1");
        private static readonly Guid SystemUser = Guid.Parse("88888888-0000-4000-8000-0000000000ff");

        private static async Task<(Guid QaA, Guid QaB, Guid Coo)> SeedAsync(InMemoryApiFactory f)
        {
            Guid qaA = Guid.NewGuid(), qaB = Guid.NewGuid(), coo = Guid.NewGuid(), qaGroup = Guid.NewGuid(), cooGroup = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = Web, ChannelCode = "WEB", ChannelName = "Thông báo web", ProviderCode = "WEB", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                db.User.Add(new User { Id = SystemUser, UserName = "system-inc", IsActive = true });
                var person = Guid.NewGuid();
                db.Person.Add(new Person { Id = person, FullName = "Chị Hoa QA" });
                db.User.AddRange(new User { Id = qaA, UserName = "qa-a", IsActive = true, PersonId = person }, new User { Id = qaB, UserName = "qa-b", IsActive = true },
                    new User { Id = coo, UserName = "coo-inc", IsActive = true });
                db.UserGroup.AddRange(new UserGroup { Id = qaGroup, Name = "QA-INC" }, new UserGroup { Id = cooGroup, Name = "COO" });
                db.UserClaim.AddRange(new UserClaim { Id = Guid.NewGuid(), UserId = qaA, UserGroupId = qaGroup }, new UserClaim { Id = Guid.NewGuid(), UserId = qaB, UserGroupId = qaGroup },
                    new UserClaim { Id = Guid.NewGuid(), UserId = coo, UserGroupId = cooGroup });
                var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/qc-checklist-result") ?? new ObjectMenu { Id = Guid.NewGuid(), Name = "QC", MetaLink = "#/qc-checklist-result", IsActive = true, LevelShow = 2 };
                if (db.Entry(menu).State == EntityState.Detached)
                {
                    db.ObjectMenu.Add(menu);
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = qaGroup, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = true });
            });
            return (qaA, qaB, coo);
        }

        /// <summary>Phát 1 sự việc FOODSAFETY_CRITICAL (như checklist ATTP) – kênh WEB, giờ báo T0.</summary>
        private static async Task RaiseAsync(InMemoryApiFactory f)
        {
            using (var scope = f.Services.CreateScope())
            using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(SystemUser)))
            {
                await BusinessNotifier.ToMenusAsync(scope.ServiceProvider.GetRequiredService<INotificationService>(), scope.ServiceProvider.GetRequiredService<AppDelicare.Data.Connection.DatabaseContext>(),
                    NotificationCatalog.FoodSafetyCritical, ["#/qc-checklist-result"], new { title = "Checklist bếp nóng", lines = new[] { "❗ Nhiệt độ tủ mát" } }, "FOODSAFETY_CRITICAL:TEST-1");
            }
            await f.SeedAsync(async db =>
            {
                foreach (var m in await db.OutboundMessage.Where(x => x.MessageType == NotificationCatalog.FoodSafetyCritical).ToListAsync())
                {
                    m.QueuedAt = T0;
                }
            });
        }

        [Fact]
        public async Task Unclaimed_incident_escalates_on_time_once_and_stops_after_claim()
        {
            using var f = new InMemoryApiFactory();
            f.Settings["SystemUsers:JobUserId"] = SystemUser.ToString();
            f.Clock.FixedNow = T0;
            var (qaA, qaB, coo) = await SeedAsync(f);
            await RaiseAsync(f);
            (await f.QueryAsync(db => db.OutboundMessage.Where(m => m.MessageType == NotificationCatalog.FoodSafetyCritical).Select(m => m.RecipientExternalId).ToListAsync()))
                .Should().BeEquivalentTo([qaA.ToString(), qaB.ToString()], "kênh WEB – mọi người có quyền màn, không cần liên kết bot");
            async Task<int> RunAsync()
            {
                using var scope = f.Services.CreateScope();
                return (await scope.ServiceProvider.GetRequiredService<IIncidentService>().RunEscalation()).Data;
            }
            Task<List<OutboundMessage>> EscalatedAsync() => f.QueryAsync(db => db.OutboundMessage.Where(m => m.MessageType == NotificationCatalog.IncidentUnclaimed).ToListAsync());

            f.Clock.FixedNow = T0.AddMinutes(9);
            (await RunAsync()).Should().Be(0, "chưa đủ 10′");
            f.Clock.FixedNow = T0.AddMinutes(11);
            (await RunAsync()).Should().Be(1);
            var esc = (await EscalatedAsync()).Should().ContainSingle().Subject;
            esc.RecipientExternalId.Should().Be(coo.ToString(), "bậc 2 = COO");
            esc.IntegrationChannelId.Should().Be(Web);
            esc.CorrelationId.Should().Be("FOODSAFETY_CRITICAL:TEST-1", "cùng sự việc – nhận / ghi chú đồng bộ");
            var m = MessageTemplates.Render(esc.PayloadJson);
            m.Title.Should().Be("🚨 Sự việc chưa ai nhận");
            m.Lines.Should().Contain("Checklist bếp nóng").And.Contain(l => l.Contains("Chưa ai nhận xử lý sau 10′"));
            (await RunAsync()).Should().Be(0, "không gửi trùng bậc");

            await f.SeedAsync(async db =>
            {
                var origin = await db.OutboundMessage.FirstAsync(x => x.MessageType == NotificationCatalog.FoodSafetyCritical);
                origin.PayloadJson = origin.PayloadJson!.TrimEnd('}') + ",\"incident\":{\"claimedBy\":\"Chị Hoa QA\"}}";
            });
            f.Clock.FixedNow = T0.AddMinutes(40);
            (await RunAsync()).Should().Be(0, "đã có người nhận → dừng leo thang");
            (await EscalatedAsync()).Should().HaveCount(1);
        }
    }
}

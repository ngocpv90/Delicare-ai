using AppDelicare.Data.Connection;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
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
    /// BOT-1.1 (D-62) trên SQL Server thật: ClaimOutbound READPAST song song không trùng dòng, outbox rollback cùng nghiệp vụ.
    /// BOT-OFF-5 (D-208): bỏ bot Telegram – lấy tin trên 1 kênh Zalo tạm (test tự tạo, xóa đúng các Id đã tạo); outbox ghi kênh WEB (DB dev có seed kênh WEB).
    /// </summary>
    [Collection(ApiCollection.Name)]
    public class BotChannelSqlServerTests(ApiFactory factory)
    {
        [SkippableFact]
        public async Task Two_concurrent_outbound_claims_never_return_the_same_row()
        {
            Skip.If(factory.SkipReason != null, factory.SkipReason);
            using var scopeA = factory.Services.CreateScope();
            using var scopeB = factory.Services.CreateScope();
            var dbA = scopeA.ServiceProvider.GetRequiredService<DatabaseContext>();
            Guid admin = await dbA.User.Where(u => u.UserName == "admin").Select(u => u.Id).SingleAsync();
            Skip.If(string.IsNullOrEmpty(factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["SystemUsers:JobUserId"]), "chưa cấu hình SystemUsers:JobUserId");
            string tag = "TEST-BOTOFF5-" + Guid.NewGuid().ToString("N")[..8];
            Guid channel = Guid.NewGuid(), bot = Guid.NewGuid();
            var ids = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToList();
            var actor = scopeA.ServiceProvider.GetRequiredService<ICurrentActor>();
            using (actor.BeginScope(ActorInfo.ForUser(admin)))
            {
                dbA.IntegrationChannel.Add(new IntegrationChannel { Id = channel, ChannelCode = tag, ChannelName = "[TEST] Zalo tạm", ProviderCode = MessagingCode.ProviderZalo, EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                dbA.BotConfiguration.Add(new BotConfiguration { Id = bot, IntegrationChannelId = channel, BotCode = tag, BotName = "[TEST] Zalo tạm", BotStatus = "Active" });
                dbA.OutboundMessage.AddRange(ids.Select((id, i) => new OutboundMessage
                {
                    Id = id, IntegrationChannelId = channel, RecipientExternalId = tag, MessageType = NotificationCatalog.ManualText, PayloadJson = "{}",
                    QueuedAt = DateTime.Now.AddSeconds(-60 + i), MessageStatus = "Queued", RetryCount = 0, IdempotencyKey = $"{tag}:{i}",
                }));
                await dbA.SaveChangesAsync();
            }
            try
            {
                // A lấy 3 dòng trong transaction CHƯA commit (giữ khóa) → B (READPAST) không chờ và không nhận dòng nào A đã lấy. Sau khi A commit, C lấy phần còn lại.
                var serviceA = scopeA.ServiceProvider.GetRequiredService<IBotChannelService>();
                var serviceB = scopeB.ServiceProvider.GetRequiredService<IBotChannelService>();
                List<Guid> fromA, fromB;
                await using (var tx = await dbA.Database.BeginTransactionAsync())
                {
                    fromA = (await serviceA.ClaimOutbound(new BotClaimRequest { BotCode = tag, Max = 3 })).ListData.Select(x => x.Id).Where(ids.Contains).ToList();
                    var claimB = Task.Run(async () => (await serviceB.ClaimOutbound(new BotClaimRequest { BotCode = tag, Max = 20 })).ListData.Select(x => x.Id).Where(ids.Contains).ToList());
                    (await Task.WhenAny(claimB, Task.Delay(TimeSpan.FromSeconds(10)))).Should().Be(claimB, "READPAST: B không chờ khóa của A");
                    fromB = await claimB;
                    await tx.CommitAsync();
                }
                var fromC = (await serviceB.ClaimOutbound(new BotClaimRequest { BotCode = tag, Max = 20 })).ListData.Select(x => x.Id).Where(ids.Contains).ToList();
                fromA.Should().HaveCount(3);
                fromB.Should().NotIntersectWith(fromA);
                fromC.Should().NotIntersectWith(fromA).And.NotIntersectWith(fromB);
                fromA.Concat(fromB).Concat(fromC).Should().OnlyHaveUniqueItems().And.BeEquivalentTo(ids, "mỗi dòng đúng 1 lần");
            }
            finally
            {
                await dbA.Database.ExecuteSqlRawAsync("DELETE FROM dbo.OutboundMessage WHERE IntegrationChannelId = {0}", channel);
                await dbA.Database.ExecuteSqlRawAsync("DELETE FROM dbo.BotConfiguration WHERE Id = {0}", bot);
                await dbA.Database.ExecuteSqlRawAsync("DELETE FROM dbo.IntegrationChannel WHERE Id = {0}", channel);
            }
        }

        [SkippableFact]
        public async Task Business_rollback_leaves_no_outbound_message()
        {
            Skip.If(factory.SkipReason != null, factory.SkipReason);
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
            Skip.If(await RecipientResolver.WebChannelAsync(db) == null, "DB dev chưa chạy seed kênh WEB (BOT-OFF-2)");
            Guid admin = await db.User.Where(u => u.UserName == "admin").Select(u => u.Id).SingleAsync();
            var actor = scope.ServiceProvider.GetRequiredService<ICurrentActor>();
            var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
            string key = "TEST-BOTOFF5-ROLLBACK-" + Guid.NewGuid().ToString("N")[..8];
            using (actor.BeginScope(ActorInfo.ForUser(admin)))
            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                var ids = await notifications.EnqueueAsync(new NotificationRequest
                {
                    Template = NotificationCatalog.ManualText, UserIds = [admin], Data = new { text = "[TEST] rollback" }, IdempotencyKey = key, Escalation = true,
                });
                ids.Should().HaveCount(1);
                (await db.OutboundMessage.CountAsync(m => m.IdempotencyKey != null && m.IdempotencyKey.StartsWith(key))).Should().Be(1, "trong transaction thấy tin");
                // Gọi lại cùng khóa sự kiện → không nhân bản.
                (await notifications.EnqueueAsync(new NotificationRequest { Template = NotificationCatalog.ManualText, UserIds = [admin], Data = new { text = "x" }, IdempotencyKey = key, Escalation = true }))
                    .Should().BeEmpty();
                await tx.RollbackAsync();
            }
            db.ChangeTracker.Clear();
            (await db.OutboundMessage.CountAsync(m => m.IdempotencyKey != null && m.IdempotencyKey.StartsWith(key))).Should().Be(0, "nghiệp vụ rollback → outbox rollback");
        }
    }
}

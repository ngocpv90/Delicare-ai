using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Notifications
{
    /// <summary>
    /// BOT-1.7d – phía api: DELIVERY_TEMP_LOW khi nhiệt độ giao dưới ngưỡng (kèm khắc phục) → điều phối, sự việc có nút Nhận xử lý; đạt ngưỡng → không báo.
    /// BOT-OFF-5 (D-208): bỏ nhóm chat Telegram (ConfigJson.groups) – tin ghi kênh WEB, người nhận = UserId.
    /// </summary>
    public class GroupAndTempTests
    {
        private static readonly Guid Web = Guid.Parse("66666666-0000-4000-8000-0000000000a1");

        private static async Task<(Guid Worker, Guid Dispatcher)> SeedAsync(InMemoryApiFactory f)
        {
            Guid worker = Guid.NewGuid(), dispatcher = Guid.NewGuid(), group = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = Web, ChannelCode = "WEB", ChannelName = "Thông báo web", ProviderCode = "WEB", EnvironmentCode = "Development", ChannelStatus = "Active", ConfigJson = "{}" });
                db.User.AddRange(new User { Id = worker, UserName = "g-worker", IsActive = true }, new User { Id = dispatcher, UserName = "g-dispatch", IsActive = true });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "G-17D" });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = dispatcher, UserGroupId = group });
                var menu = await db.ObjectMenu.FirstOrDefaultAsync(m => m.MetaLink == "#/log-route") ?? new ObjectMenu { Id = Guid.NewGuid(), Name = "Chuyến", MetaLink = "#/log-route", IsActive = true, LevelShow = 2 };
                if (db.Entry(menu).State == EntityState.Detached)
                {
                    db.ObjectMenu.Add(menu);
                }
                db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = true, AllowAdd = true, AllowEdit = true });
            });
            return (worker, dispatcher);
        }

        [Fact]
        public async Task Low_delivery_temperature_alerts_dispatchers_as_an_incident()
        {
            using var f = new InMemoryApiFactory();
            var (worker, dispatcher) = await SeedAsync(f);
            Guid route = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.DeliveryRoute.Add(new DeliveryRoute { Id = route, RouteNo = "CX-17D", DeliveryDate = DateTime.Today, PlannedStart = DateTime.Today.AddHours(9), Status = DeliveryRouteStatus.Planned });
                return Task.CompletedTask;
            });
            using (var scope = f.Services.CreateScope())
            using (scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(worker)))
            {
                var routes = scope.ServiceProvider.GetRequiredService<IDeliveryRouteService>();
                (await routes.RecordTemperature(new DeliveryTemperatureRequest { Id = route, TemperatureC = 65m })).ResponseCode.Should().Be(200);
                var low = await routes.RecordTemperature(new DeliveryTemperatureRequest { Id = route, TemperatureC = 55m, CorrectiveAction = "Hâm lại trước khi xuất" });
                low.ResponseCode.Should().Be(200, low.ResponseMessage);
            }
            var alerts = await f.QueryAsync(db => db.OutboundMessage.Where(m => m.MessageType == NotificationCatalog.DeliveryTempLow).ToListAsync());
            alerts.Should().ContainSingle("chỉ lần đo dưới ngưỡng");
            alerts[0].RecipientExternalId.Should().Be(dispatcher.ToString(), "điều phối (quyền Thêm chuyến xe), không phải người vừa đo");
            alerts[0].IntegrationChannelId.Should().Be(Web);
            var text = MessageTemplates.Render(alerts[0].PayloadJson);
            text.Lines.Should().Contain(l => l.Contains("55")).And.Contain(l => l.Contains("Hâm lại"));
            text.Buttons.Select(b => b.Callback).Should().Contain("inc:claim");
        }
    }
}

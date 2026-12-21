using System.Text.Json;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Notifications
{
    /// <summary>
    /// BOT-OFF-2 (D-208 e): kênh WEB – mọi người nhận (KHÔNG cần liên kết bot) có 1 dòng OutboundMessage Queued trên kênh WEB (RecipientExternalId = UserId;
    /// nhân viên chưa có tài khoản → EmployeeId trong PayloadJson), chống trùng theo khóa sự kiện + người; tin có mật khẩu / tin thử kênh không bao giờ vào WEB;
    /// giờ yên lặng xét theo người dùng / nhân viên; "báo 1 lần" dưới tồn chạy đúng với người chưa từng liên kết bot. Kênh WEB tắt / chưa có → không ghi.
    /// </summary>
    public class WebChannelTests
    {
        private static readonly DateTime Now = new(2034, 11, 6, 10, 0, 0);
        private static readonly Guid Web = Guid.Parse("77777777-0000-4000-8000-0000000000b1");

        private static Task SeedWebAsync(InMemoryApiFactory f, string status = "Active")
            => f.SeedAsync(db =>
            {
                db.IntegrationChannel.Add(new IntegrationChannel { Id = Web, ChannelCode = "WEB", ChannelName = "Thông báo web", ProviderCode = "WEB", EnvironmentCode = "Development", ChannelStatus = status, ConfigJson = "{}" });
                return Task.CompletedTask;
            });

        private static Task<List<OutboundMessage>> WebRowsAsync(InMemoryApiFactory f)
            => f.QueryAsync(db => db.OutboundMessage.AsNoTracking().Where(m => m.IntegrationChannelId == Web).ToListAsync());

        private static async Task<List<Guid>> EnqueueAsync(InMemoryApiFactory f, NotificationRequest request)
        {
            using var scope = f.Services.CreateScope();
            using var _ = scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(Guid.NewGuid()), "test-web");
            return await scope.ServiceProvider.GetRequiredService<INotificationService>().EnqueueAsync(request);
        }

        [Fact]
        public async Task One_web_row_per_person_without_bot_link_employee_without_account_goes_by_employee_id_and_dedupes()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            await SeedWebAsync(f);
            Guid user = Guid.NewGuid(), person = Guid.NewGuid(), emp = Guid.NewGuid(), lonely = Guid.NewGuid(), off = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.Person.Add(new Person { Id = person, FullName = "NV Web" });
                db.User.AddRange(new User { Id = user, UserName = "web1", IsActive = true, PersonId = person, AccountType = "INTERNAL" },
                    new User { Id = off, UserName = "web-off", IsActive = false });
                db.Employee.AddRange(new Employee { Id = emp, PersonId = person, Code = "E-WEB1", FullName = "NV Web", Status = "Active" },
                    new Employee { Id = lonely, Code = "E-WEB2", FullName = "NV bếp chưa có tài khoản", Status = "Active" });
                return Task.CompletedTask;
            });

            var request = new NotificationRequest
            {
                Template = NotificationCatalog.WorkTaskAssigned, UserIds = [user, off], EmployeeIds = [emp, lonely],
                Data = new { title = "CV-1 · Kiểm khay" }, IdempotencyKey = "WT-TEST:1", CorrelationId = "wt:1",
            };
            (await EnqueueAsync(f, request)).Should().HaveCount(2, "tài khoản + nhân viên của chính tài khoản đó = 1 người; tài khoản đã khóa không nhận");
            (await EnqueueAsync(f, request)).Should().BeEmpty("cùng khóa sự kiện → không ghi lại");

            var rows = await WebRowsAsync(f);
            rows.Should().HaveCount(2).And.OnlyContain(r => r.MessageStatus == "Queued" && r.MessageType == NotificationCatalog.WorkTaskAssigned && r.CorrelationId == "wt:1");
            var mine = rows.Single(r => r.RecipientExternalId == user.ToString());
            mine.IdempotencyKey.Should().Be("WT-TEST:1:W" + user.ToString("N"));
            using (var doc = JsonDocument.Parse(mine.PayloadJson!))
            {
                doc.RootElement.GetProperty("template").GetString().Should().Be(NotificationCatalog.WorkTaskAssigned);
                doc.RootElement.GetProperty("userId").GetGuid().Should().Be(user);
                doc.RootElement.GetProperty("employeeId").GetGuid().Should().Be(emp);
                doc.RootElement.GetProperty("data").GetProperty("title").GetString().Should().Be("CV-1 · Kiểm khay");
            }
            var noAccount = rows.Single(r => r.RecipientExternalId == null);
            using (var doc = JsonDocument.Parse(noAccount.PayloadJson!))
            {
                doc.RootElement.GetProperty("employeeId").GetGuid().Should().Be(lonely);
                doc.RootElement.GetProperty("userId").ValueKind.Should().Be(JsonValueKind.Null);
            }
            (await f.QueryAsync(db => db.OutboundMessage.CountAsync(m => m.IntegrationChannelId != Web))).Should().Be(0, "không ai liên kết bot → không có dòng Telegram");
        }

        [Fact]
        public async Task Password_and_channel_test_messages_never_go_to_web_and_inactive_web_writes_nothing()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            await SeedWebAsync(f);
            Guid user = Guid.NewGuid();
            await f.SeedAsync(db => { db.User.Add(new User { Id = user, UserName = "web-pw", IsActive = true }); return Task.CompletedTask; });

            (await EnqueueAsync(f, new NotificationRequest
            {
                Template = NotificationCatalog.ManualText, UserIds = [user], Data = new { text = "Mật khẩu tạm: Abc@123" }, IdempotencyKey = "PW:1", Secret = true,
            })).Should().BeEmpty();
            (await EnqueueAsync(f, new NotificationRequest { Template = NotificationCatalog.SystemTest, UserIds = [user], IdempotencyKey = "TEST:1" })).Should().BeEmpty();
            (await WebRowsAsync(f)).Should().BeEmpty();

            await f.SeedAsync(async db => (await db.IntegrationChannel.FirstAsync(c => c.Id == Web)).ChannelStatus = "Inactive");
            (await EnqueueAsync(f, new NotificationRequest { Template = NotificationCatalog.WorkTaskAssigned, UserIds = [user], IdempotencyKey = "WT:2" })).Should().BeEmpty();
            (await WebRowsAsync(f)).Should().BeEmpty("kênh WEB tắt → không ghi");
        }

        [Fact]
        public async Task Quiet_hours_apply_per_person_on_web_channel()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = new DateTime(2034, 11, 6, 22, 30, 0);
            f.Settings["Messaging:QuietHours:Enabled"] = "true";
            await SeedWebAsync(f);
            Guid office = Guid.NewGuid(), cook = Guid.NewGuid(), cookPerson = Guid.NewGuid(), cookEmp = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.User.Add(new User { Id = office, UserName = "web-office", IsActive = true });
                db.Person.Add(new Person { Id = cookPerson, FullName = "Bếp ca sáng" });
                db.User.Add(new User { Id = cook, UserName = "web-cook", IsActive = true, PersonId = cookPerson, AccountType = "INTERNAL" });
                db.Employee.Add(new Employee { Id = cookEmp, PersonId = cookPerson, Code = "E-QH", FullName = "Bếp ca sáng", Status = "Active" });
                db.ShiftAssignment.Add(new ShiftAssignment
                {
                    Id = Guid.NewGuid(), EmployeeId = cookEmp, WorkDate = new DateTime(2034, 11, 7), AssignmentStatus = "Confirmed",
                    PlannedStart = new DateTime(2034, 11, 7, 5, 0, 0), PlannedEnd = new DateTime(2034, 11, 7, 13, 0, 0),
                });
                return Task.CompletedTask;
            });
            (await EnqueueAsync(f, new NotificationRequest { Template = NotificationCatalog.WorkTaskAssigned, UserIds = [office, cook], IdempotencyKey = "QH:1" })).Should().HaveCount(2);
            var rows = await WebRowsAsync(f);
            string NotBefore(Guid u) => JsonDocument.Parse(rows.Single(r => r.RecipientExternalId == u.ToString()).PayloadJson!).RootElement.GetProperty("notBefore").GetString()!;
            NotBefore(office).Should().Be("2034-11-07T07:00:00", "không có phân ca → đầu khung giờ hành chính");
            NotBefore(cook).Should().Be("2034-11-07T04:00:00", "có ca 05:00 → trước ca 60 phút");
        }

        [Fact]
        public async Task Min_stock_alerts_once_on_web_for_user_never_linked_to_bot()
        {
            using var f = new InMemoryApiFactory();
            f.Clock.FixedNow = Now;
            await SeedWebAsync(f);
            Guid wh = Guid.NewGuid(), kg = Guid.NewGuid(), ga = Guid.NewGuid(), grp = Guid.NewGuid(), user = Guid.NewGuid();
            await f.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = wh, Code = "KW", Name = "Kho W", WarehouseType = "DRY", Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = kg, Code = "KG-W", Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = ga, Code = "GAW", Name = "Gà W", BaseUnitId = kg, MinimumStock = 10m, ProcessState = "RAW", Status = "Active" });
                db.UserGroup.Add(new UserGroup { Id = grp, Code = "OPS-WH-W", Name = "Kho W" });
                db.User.Add(new User { Id = user, UserName = "khow", IsActive = true });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = grp });
                await new InventoryLedgerService(db).PostAsync(new InventoryPostRequest { TransactionType = "RECEIPT", TransactionNumber = "NKW-1", WarehouseId = wh, IngredientId = ga, UnitId = kg, QuantityIn = 4m, UnitCost = 1000 });
            });

            async Task<int> NotifyAsync()
            {
                using var scope = f.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
                using var _ = scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForSystem(Guid.NewGuid()), "test-web");
                return await MinStockRules.NotifyNewAsync(db, scope.ServiceProvider.GetRequiredService<INotificationService>(), ["OPS-WH-W"]);
            }
            (await NotifyAsync()).Should().Be(1);
            (await NotifyAsync()).Should().Be(0, "còn dưới mức – không báo lại (chống trùng nằm ở dòng WEB, không cần liên kết bot)");
            var rows = await WebRowsAsync(f);
            rows.Should().ContainSingle().Which.RecipientExternalId.Should().Be(user.ToString());
            (await f.QueryAsync(db => db.UserExternalIdentity.CountAsync())).Should().Be(0);
        }
    }
}

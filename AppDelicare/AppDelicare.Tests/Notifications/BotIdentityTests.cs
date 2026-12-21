using System.Net;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement.Identity;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Notifications
{
    /// <summary>
    /// BOT-1.2 (D-62): mã liên kết (HMAC, hạn, 1 lần – vẫn dùng cho kênh Zalo khách), chuẩn hóa số điện thoại, admin gỡ liên kết.
    /// BOT-OFF-5 (D-208): bỏ bot Telegram – không còn liên kết bằng số / mã qua bot, token thay mặt, API nhân viên qua bot, admin liên kết tay;
    /// chỉ còn admin gỡ liên kết (UserExternalIdentity/Unlink → Revoked + IntegrationLog UNLINK), người không phải admin bị chặn.
    /// </summary>
    public class BotIdentityTests : IClassFixture<InMemoryApiFactory>
    {
        private const string SigningKey = "test-link-signing-key-0123456789-abcdefghij";
        private static readonly Guid Zalo = Guid.Parse("b0720000-0000-4000-8000-000000000003");
        private static readonly Guid Approver = Guid.Parse("b0720000-0000-4000-8000-0000000000a1");
        private static readonly Guid Staff = Guid.Parse("b0720000-0000-4000-8000-0000000000a2");
        private static readonly Guid Identity = Guid.Parse("b0720000-0000-4000-8000-0000000000c1");
        private readonly InMemoryApiFactory _factory;

        public BotIdentityTests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = new DateTime(2031, 6, 2, 9, 0, 0);
            _factory.Settings["Messaging:LinkSigningKey"] = SigningKey;
        }

        private async Task SeedAsync()
        {
            await _factory.SeedAsync(async db =>
            {
                if (await db.IntegrationChannel.AnyAsync(c => c.Id == Zalo))
                {
                    return;
                }
                db.IntegrationChannel.Add(new IntegrationChannel { Id = Zalo, ChannelCode = "ZALO_KH_12", ChannelName = "Zalo khách", ProviderCode = "ZALO", EnvironmentCode = "Development", ChannelStatus = "Active" });
                db.BotConfiguration.Add(new BotConfiguration { Id = Guid.NewGuid(), IntegrationChannelId = Zalo, BotCode = "ZALO_KH", BotName = "Zalo khách", BotStatus = "Active" });
                Guid pS = Guid.NewGuid();
                db.Person.Add(new Person { Id = pS, FullName = "Nhân viên Văn phòng", PhoneNumber = "0902000111" });
                db.User.Add(new User { Id = Staff, UserName = "bot12-nv", PersonId = pS, IsActive = true });
                db.UserExternalIdentity.Add(new UserExternalIdentity { Id = Identity, UserId = Staff, IntegrationChannelId = Zalo, ExternalUserId = "9401",
                    LinkedAt = new DateTime(2031, 6, 1), IdentityStatus = "Active" });
            });
        }

        [Fact]
        public void Link_code_round_trip_tamper_and_expiry()
        {
            var exp = new DateTime(2031, 6, 2, 3, 0, 0, DateTimeKind.Utc);
            string code = LinkCodeSigner.Create('U', Approver, exp, SigningKey);
            code.Length.Should().BeLessThanOrEqualTo(64);
            code.Should().MatchRegex("^[A-Za-z0-9_-]+$");
            LinkCodeSigner.Verify(code, SigningKey, exp.AddMinutes(-1), out char kind, out Guid id, out _).Should().BeNull();
            kind.Should().Be('U');
            id.Should().Be(Approver);
            LinkCodeSigner.Verify(code, SigningKey, exp.AddSeconds(1), out _, out _, out _).Should().Be(ConstantHelper.Message.BotLinkCodeExpired);
            string tampered = code[..10] + (code[10] == 'A' ? 'B' : 'A') + code[11..];
            LinkCodeSigner.Verify(tampered, SigningKey, exp.AddMinutes(-1), out _, out _, out _).Should().Be(ConstantHelper.Message.BotLinkCodeInvalid);
            LinkCodeSigner.Verify(code, "khoa-khac-0123456789-0123456789-xx", exp.AddMinutes(-1), out _, out _, out _).Should().Be(ConstantHelper.Message.BotLinkCodeInvalid);
            LinkCodeSigner.Verify("abc", SigningKey, exp, out _, out _, out _).Should().Be(ConstantHelper.Message.BotLinkCodeInvalid);
        }

        [Theory]
        [InlineData("0901 234 567", "84901234567")]
        [InlineData("+84 901-234-567", "84901234567")]
        [InlineData("84901234567", "84901234567")]
        [InlineData("0084901234567", "84901234567")]
        [InlineData("901234567", "84901234567")]
        [InlineData("+1 415 555 0100", "14155550100")]
        [InlineData("123", null)]
        public void Phone_is_normalized(string input, string? expected) => PhoneMatcher.Normalize(input).Should().Be(expected);

        [Fact]
        public async Task Admin_unlink_revokes_identity_and_logs_non_admin_forbidden()
        {
            await SeedAsync();
            using var webStaff = _factory.CreateAuthorizedClient(Staff);
            (await webStaff.PostAsync("/api/UserExternalIdentity/Unlink", LegacyHttp.Form(("id", Identity))))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden, "chỉ admin được gỡ liên kết");
            (await _factory.QueryAsync(db => db.UserExternalIdentity.AsNoTracking().SingleAsync(i => i.Id == Identity))).IdentityStatus.Should().Be("Active");

            using var admin = _factory.CreateAuthorizedClient();
            (await admin.PostFormAsync("/api/UserExternalIdentity/Unlink", ("id", Identity))).Ok();
            (await _factory.QueryAsync(db => db.UserExternalIdentity.AsNoTracking().SingleAsync(i => i.Id == Identity))).IdentityStatus.Should().Be("Revoked");
            string corr = Identity.ToString("N");
            (await _factory.QueryAsync(db => db.IntegrationLog.CountAsync(l => l.OperationCode == "UNLINK" && l.CorrelationId == corr && l.IntegrationChannelId == Zalo)))
                .Should().Be(1, "gỡ liên kết ghi 1 dòng IntegrationLog UNLINK");
            (await admin.PostFormAsync("/api/UserExternalIdentity/Unlink", ("id", Guid.NewGuid()))).Fail();
        }
    }
}

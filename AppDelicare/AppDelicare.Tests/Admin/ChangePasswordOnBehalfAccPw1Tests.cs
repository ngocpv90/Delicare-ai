using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace AppDelicare.Tests.Admin
{
    /// <summary>
    /// ACC-PW-1 (D-157 d, e): User/ChangePasswordOnBehalf + User/SendTempPassword – chỉ quản trị, không cho chính mình, chỉ khi
    /// mật khẩu tạm còn hạn và khớp, luật mật khẩu, bật / tắt bắt đổi lại, sai 5 lần / 15 phút → khóa, nhật ký không chứa mật khẩu,
    /// danh sách tài khoản có tempPasswordActive.
    /// </summary>
    [Collection(StaticLoggerCollection.Name)]
    public class ChangePasswordOnBehalfAccPw1Tests : IClassFixture<InMemoryApiFactory>
    {
        private readonly InMemoryApiFactory _factory;

        public ChangePasswordOnBehalfAccPw1Tests(InMemoryApiFactory factory) => _factory = factory;

        private async Task<Guid> SeedUserAsync(string userName, bool isAdmin = false)
        {
            var id = Guid.NewGuid();
            await _factory.SeedAsync(db =>
            {
                db.User.Add(new User { Id = id, UserName = userName, PassWord = EncriptFunctionsHelper.GeneratePassword("Cu-123456"), IsActive = true, IsAdmin = isAdmin });
                return Task.CompletedTask;
            });
            return id;
        }

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private async Task<(int Code, bool Must)> LoginAsync(string userName, string password)
        {
            using var client = _factory.CreateClient();
            using var doc = JsonDocument.Parse(await (await client.PostAsJsonAsync("/api/Authentication/Login", new { userName, passWord = password })).Content.ReadAsStringAsync());
            var root = doc.RootElement;
            bool must = root.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Object && d.GetProperty("mustChangePassword").GetBoolean();
            return (root.GetProperty("code").GetInt32(), must);
        }

        [Fact]
        public async Task Admin_changes_on_behalf_with_force_change_then_without_and_log_has_no_password()
        {
            Guid userId = await SeedUserAsync("accpw1-a");
            using var admin = _factory.CreateAuthorizedClient();
            var sink = new CollectingSink();
            var previous = Log.Logger;
            Log.Logger = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(sink).WriteTo.Logger(previous).CreateLogger();
            string temp, temp2;
            try
            {
                // chưa đặt lại → không đổi hộ được
                (await PostJson(admin, "/api/User/ChangePasswordOnBehalf", new { id = userId, tempPassword = "Cu-123456", newPassword = "Moi-Accpw1-x", requireChangeAtLogin = true })).Fail("Đặt lại mật khẩu");

                temp = (await admin.GetResultAsync($"/api/User/ResetPassword?id={userId}")).Ok().GetString()!;
                // danh sách tài khoản: đang dùng mật khẩu tạm còn hạn
                var item = (await admin.GetResultAsync("/api/User/GetList?keyword=accpw1-a")).Ok().GetProperty("listItem").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == userId);
                item.GetProperty("tempPasswordActive").GetBoolean().Should().BeTrue();

                // luật mật khẩu
                (await PostJson(admin, "/api/User/ChangePasswordOnBehalf", new { id = userId, tempPassword = temp, newPassword = "ngan", requireChangeAtLogin = true })).Fail("8 ký tự");
                (await PostJson(admin, "/api/User/ChangePasswordOnBehalf", new { id = userId, tempPassword = temp, newPassword = "accpw1-a", requireChangeAtLogin = true })).Fail("tên đăng nhập");
                (await PostJson(admin, "/api/User/ChangePasswordOnBehalf", new { id = userId, tempPassword = temp, newPassword = temp, requireChangeAtLogin = true })).Fail("mật khẩu tạm");

                // bật bắt đổi lại → mật khẩu tạm hạn 7 ngày, đăng nhập bị yêu cầu đổi
                var ok = (await PostJson(admin, "/api/User/ChangePasswordOnBehalf", new { id = userId, tempPassword = temp, newPassword = "Moi-Accpw1-1", requireChangeAtLogin = true })).Ok();
                ok.GetProperty("requireChangeAtLogin").GetBoolean().Should().BeTrue();
                string stored = (await _factory.QueryAsync(db => db.User.AsNoTracking().Where(u => u.Id == userId).Select(u => u.PassWord).SingleAsync()))!;
                stored.Should().StartWith("PBKDF2T$");
                EncriptFunctionsHelper.TryGetTemporaryExpiry(stored, out var exp).Should().BeTrue();
                (exp - DateTime.UtcNow).TotalDays.Should().BeInRange(6.9, 7.1);
                (await LoginAsync("accpw1-a", temp)).Code.Should().NotBe(200, "mật khẩu tạm đã hủy");
                var l1 = await LoginAsync("accpw1-a", "Moi-Accpw1-1");
                l1.Code.Should().Be(200); l1.Must.Should().BeTrue();

                // lần 2: tắt bắt đổi lại → mật khẩu thường, vào thẳng
                temp2 = (await admin.GetResultAsync($"/api/User/ResetPassword?id={userId}")).Ok().GetString()!;
                (await PostJson(admin, "/api/User/ChangePasswordOnBehalf", new { id = userId, tempPassword = temp2, newPassword = "Moi-Accpw1-2", requireChangeAtLogin = false })).Ok();
                (await _factory.QueryAsync(db => db.User.AsNoTracking().Where(u => u.Id == userId).Select(u => u.PassWord).SingleAsync())).Should().StartWith("PBKDF2$");
                var l2 = await LoginAsync("accpw1-a", "Moi-Accpw1-2");
                l2.Code.Should().Be(200); l2.Must.Should().BeFalse();
            }
            finally
            {
                Log.Logger = previous;
            }
            // nhật ký: AuditChange "đổi mật khẩu hộ" có người làm + có / không bắt đổi lại; không chứa mật khẩu / hash
            var audits = await _factory.QueryAsync(db => db.AuditChange.AsNoTracking().Where(a => a.IdChange == userId && a.Action == UserService.OnBehalfAuditAction).OrderBy(a => a.CreatedDate).ToListAsync());
            audits.Should().HaveCount(2);
            audits.Should().OnlyContain(a => a.CreatedBy == InMemoryApiFactory.UserId);
            audits[0].Changes.Should().Contain("bắt đổi lại");
            audits[1].Changes.Should().Contain("không bắt đổi lại");
            var all = await _factory.QueryAsync(db => db.AuditChange.AsNoTracking().Select(a => a.Changes).ToListAsync());
            foreach (string p in new[] { temp, temp2, "Moi-Accpw1-1", "Moi-Accpw1-2" })
            {
                all.Should().NotContain(c => c != null && c.Contains(p));
                sink.Messages.Should().NotContain(m => m.Contains(p));
            }
            sink.Messages.Should().Contain(m => m.Contains("Đổi mật khẩu hộ") && m.Contains(userId.ToString()));
        }

        [Fact]
        public async Task Non_admin_is_forbidden_and_self_is_rejected()
        {
            Guid userId = await SeedUserAsync("accpw1-b");
            Guid plain = await SeedUserAsync("accpw1-plain");
            using var admin = _factory.CreateAuthorizedClient();
            string temp = (await admin.GetResultAsync($"/api/User/ResetPassword?id={userId}")).Ok().GetString()!;

            using var user = _factory.CreateAuthorizedClient(plain);
            var r = await user.PostAsJsonAsync("/api/User/ChangePasswordOnBehalf", new { id = userId, tempPassword = temp, newPassword = "Moi-Accpw1-b", requireChangeAtLogin = true });
            ((int)r.StatusCode).Should().Be(403);
            ((int)(await user.PostAsJsonAsync("/api/User/SendTempPassword", new { id = userId, tempPassword = temp })).StatusCode).Should().Be(403);

            // quản trị đổi hộ cho chính mình → từ chối
            (await PostJson(admin, "/api/User/ChangePasswordOnBehalf", new { id = InMemoryApiFactory.UserId, tempPassword = "x", newPassword = "Moi-Accpw1-me", requireChangeAtLogin = false })).Fail("chính mình");
        }

        [Fact]
        public async Task Expired_or_wrong_temp_is_rejected_and_five_fails_lock_fifteen_minutes()
        {
            Guid userId = await SeedUserAsync("accpw1-c");
            using var admin = _factory.CreateAuthorizedClient();
            DateTime start = DateTime.UtcNow;
            _factory.Clock.FixedNow = start;
            try
            {
                string temp = (await admin.GetResultAsync($"/api/User/ResetPassword?id={userId}")).Ok().GetString()!;
                for (int i = 1; i <= 4; i++)
                {
                    (await PostJson(admin, "/api/User/ChangePasswordOnBehalf", new { id = userId, tempPassword = "sai-" + i, newPassword = "Moi-Accpw1-c", requireChangeAtLogin = true })).Fail("không đúng");
                }
                var locked = await PostJson(admin, "/api/User/ChangePasswordOnBehalf", new { id = userId, tempPassword = "sai-5", newPassword = "Moi-Accpw1-c", requireChangeAtLogin = true });
                locked.Code.Should().Be(400);
                locked.Message.Should().Contain("tạm khóa");
                // đang khóa: kể cả mật khẩu tạm đúng cũng bị chặn
                var still = await PostJson(admin, "/api/User/ChangePasswordOnBehalf", new { id = userId, tempPassword = temp, newPassword = "Moi-Accpw1-c", requireChangeAtLogin = true });
                still.Code.Should().Be(429);
                // sau 15 phút mở lại
                _factory.Clock.FixedNow = start.AddMinutes(16);
                (await PostJson(admin, "/api/User/ChangePasswordOnBehalf", new { id = userId, tempPassword = temp, newPassword = "Moi-Accpw1-c", requireChangeAtLogin = true })).Ok();

                // mật khẩu tạm hết hạn (đặt lại rồi để quá 24 giờ) → từ chối
                string t2 = (await admin.GetResultAsync($"/api/User/ResetPassword?id={userId}")).Ok().GetString()!;
                _factory.Clock.FixedNow = start.AddMinutes(16).AddHours(24).AddMinutes(1);
                (await PostJson(admin, "/api/User/ChangePasswordOnBehalf", new { id = userId, tempPassword = t2, newPassword = "Moi-Accpw1-d", requireChangeAtLogin = true })).Fail("Đặt lại mật khẩu");
            }
            finally
            {
                _factory.Clock.FixedNow = null;
            }
        }

        [Fact]
        public async Task Send_temp_password_requires_matching_temp_and_bot_link()
        {
            Guid userId = await SeedUserAsync("accpw1-d");
            using var admin = _factory.CreateAuthorizedClient();
            string temp = (await admin.GetResultAsync($"/api/User/ResetPassword?id={userId}")).Ok().GetString()!;
            (await PostJson(admin, "/api/User/SendTempPassword", new { id = userId, tempPassword = "sai" })).Fail("không đúng");
            (await PostJson(admin, "/api/User/SendTempPassword", new { id = userId, tempPassword = temp })).Fail("chưa liên kết bot");
        }

        private sealed class CollectingSink : ILogEventSink
        {
            private readonly ConcurrentQueue<string> _messages = new();
            public IReadOnlyCollection<string> Messages => [.. _messages];
            public void Emit(LogEvent logEvent) => _messages.Enqueue(logEvent.RenderMessage() + " " + logEvent.Exception);
        }
    }
}

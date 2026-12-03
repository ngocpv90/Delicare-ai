using System.Text.Json;
using AppDelicare.Messaging.Audiences.Internal.Chung;
using AppDelicare.Messaging.Core.Contracts;
using FluentAssertions;

namespace AppDelicare.Tests.Messaging
{
    /// <summary>
    /// ATT-QR-1 (D-158 e): tờ QR → deep link bot Vận hành <c>start=CC_&lt;chữ ký 16&gt;&lt;mã trạm&gt;</c> → bot kiểm mã (ResolveQr bằng JWT người quét), chào
    /// "Chấm Vào ca … tại &lt;trạm&gt;" và giữ mã 10 phút; lần gửi vị trí kế tiếp chấm hình thức QR kèm mã có chữ ký (dùng 1 lần), sau đó lại là GPS như cũ.
    /// Mã sai → báo ngay, không giữ. Người chỉ có EmployeeId: BotChannel/EmployeeCheckIn gửi QR + qrCode.
    /// </summary>
    public class MessagingAttendanceQrAtt1Tests
    {
        private const string Sig = "AbCdEfGh-_123456";
        private static long _u = 97000;

        private static string Text(string text, long from)
        {
            long id = Interlocked.Increment(ref _u);
            return "{\"update_id\":" + id + ",\"message\":{\"message_id\":" + id + ",\"date\":" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() + ",\"from\":{\"id\":" + from
                + ",\"first_name\":\"NV\"},\"chat\":{\"id\":" + from + ",\"type\":\"private\"},\"text\":" + JsonSerializer.Serialize(text) + "}}";
        }

        private static string Location(long from)
        {
            long id = Interlocked.Increment(ref _u);
            return "{\"update_id\":" + id + ",\"message\":{\"message_id\":" + id + ",\"date\":" + DateTimeOffset.UtcNow.ToUnixTimeSeconds() + ",\"from\":{\"id\":" + from
                + "},\"chat\":{\"id\":" + from + ",\"type\":\"private\"},\"location\":{\"latitude\":21.0286,\"longitude\":105.8542}}}";
        }

        private static MessagingTestHost Host(bool web)
        {
            var h = new MessagingTestHost();
            h.Api.Identity = new BotIdentityModel { Linked = true, CanUseBot = true, HasWebAccount = web, UserId = web ? Guid.NewGuid() : null, EmployeeId = Guid.NewGuid(), FullName = "NV thử", Status = "Active", Menus = ["#/hr-my"] };
            h.Api.Token = new ApiResult<UserTokenModel> { ResponseCode = 200, Data = new UserTokenModel { Token = "jwt-cc" } };
            h.Api.Today = new MyAttendanceModel { EmployeeName = "NV thử", AllowedActions = ["checkIn"] };
            h.Web.Routes["api/AttendanceEvent/GetMine"] = (_, _) => (200, null, "{\"allowedActions\":[\"checkIn\"],\"listAssignment\":[]}", null);
            h.Web.Routes["api/AttendanceEvent/CheckIn"] = (_, _) => (200, "Vào ca lúc 10:25", "{}", null);
            return h;
        }

        [Fact]
        public void Cc_parameter_is_parsed_and_turned_back_into_signed_token()
        {
            QrActions.Parse("CC_" + Sig + "Q1-CONG").Should().Be(("CC_", Sig + "Q1-CONG"));
            QrActions.Parse("CC_" + Sig).Should().BeNull("thiếu mã trạm");
            QrActions.Parse("CC_" + Sig + "Q1.CONG").Should().BeNull("Telegram không có dấu chấm");
            AttendanceQrPending.TokenOf(Sig + "Q1-CONG").Should().Be("Q1-CONG." + Sig);
        }

        [Fact]
        public async Task Web_user_scans_sheet_then_location_checks_in_by_qr_once()
        {
            await using var h = Host(web: true);
            h.Web.Routes["api/AttendanceEvent/ResolveQr"] = (_, _) => (200, null, "{\"stationName\":\"Cổng chính\",\"nextAction\":\"checkIn\",\"shiftName\":\"Ca trưa\",\"plannedStart\":\"2026-12-11T10:30:00\",\"plannedEnd\":\"2026-12-11T13:30:00\"}", null);
            await h.SendAsync(Text("/start CC_" + Sig + "Q1-CONG", 7801));
            h.Web.Calls.Should().Contain(c => c.Path == "api/AttendanceEvent/ResolveQr?code=" + Uri.EscapeDataString("Q1-CONG." + Sig) && c.Token == "jwt-cc");
            h.Api.Calls.OfType<BotLinkByCodeRequest>().Should().BeEmpty("CC_ không bị hiểu nhầm là mã liên kết");
            h.Sender.Sent.Last().Message.Text.Should().Contain("Chấm Vào ca Ca trưa (10:30–13:30) tại Cổng chính").And.Contain("10 phút");

            await h.SendAsync(Location(7801));
            var post = h.Web.Calls.Last();
            (post.Path, post.Form["SourceChannel"], post.Form["QrCode"]).Should().Be(("api/AttendanceEvent/CheckIn", "QR", "Q1-CONG." + Sig));
            h.Sender.Sent.Last().Message.Text.Should().Contain("Vào ca").And.Contain("Cổng chính");

            await h.SendAsync(Location(7801));
            h.Web.Calls.Last().Form["SourceChannel"].Should().Be("GPS", "mã QR dùng 1 lần");
        }

        [Fact]
        public async Task Invalid_sheet_is_reported_and_not_kept()
        {
            await using var h = Host(web: true);
            h.Web.Routes["api/AttendanceEvent/ResolveQr"] = (_, _) => (400, "Mã QR không hợp lệ hoặc đã được thay – báo quản lý", null, null);
            await h.SendAsync(Text("/start CC_" + Sig + "Q1-CONG", 7802));
            h.Sender.Sent.Last().Message.Text.Should().Contain("đã được thay");
            await h.SendAsync(Location(7802));
            h.Web.Calls.Last().Form["SourceChannel"].Should().Be("GPS");
        }

        [Fact]
        public async Task Employee_without_web_account_sends_qr_code_through_bot_channel()
        {
            await using var h = Host(web: false);
            await h.SendAsync(Text("/start CC_" + Sig + "Q1-CONG", 7803));
            h.Sender.Sent.Last().Message.Text.Should().Contain("tại Q1-CONG");
            await h.SendAsync(Location(7803));
            var call = h.Api.EmployeeCalls.Last();
            call.Item1.Should().Be("EmployeeCheckIn");
            using var body = JsonDocument.Parse(call.Item2);
            body.RootElement.GetProperty("sourceChannel").GetString().Should().Be("QR");
            body.RootElement.GetProperty("qrCode").GetString().Should().Be("Q1-CONG." + Sig);
        }
    }
}

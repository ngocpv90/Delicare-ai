using System.Net;
using System.Text.Json;
using AppDelicare.Tests.Integration;
using AppDelicare.WebApi.Controllers;
using FluentAssertions;

namespace AppDelicare.Tests.Admin
{
    /// <summary>
    /// UAT-PREP-1 (D-147 a): mã xác nhận chỉ tắt khi ĐỒNG THỜI môi trường Development + gọi từ localhost + Auth:CaptchaEnabled = false.
    /// Staging / Production / máy khác: luôn bật dù cấu hình ghi false. API công khai Authentication/GetLoginOptions.
    /// </summary>
    public class UatPrep1LoginOptionsTests(InMemoryApiFactory factory) : IClassFixture<InMemoryApiFactory>
    {
        [Theory]
        [InlineData(true, "127.0.0.1", false, false)]
        [InlineData(true, "::1", false, false)]
        [InlineData(true, "::ffff:127.0.0.1", false, false)]
        [InlineData(true, "127.0.0.1", true, true)]      // cấu hình bật
        [InlineData(false, "127.0.0.1", false, true)]    // Staging / Production
        [InlineData(true, "192.168.1.20", false, true)]  // máy khác trong mạng
        [InlineData(true, null, false, true)]             // không biết IP
        public void Captcha_is_off_only_for_development_localhost_with_config_false(bool isDev, string? ip, bool enabled, bool expected)
            => AuthenticationController.CaptchaRequired(isDev, ip == null ? null : IPAddress.Parse(ip), enabled).Should().Be(expected);

        [Fact]
        public async Task Login_options_is_public_and_defaults_to_captcha_required()
        {
            using var anon = factory.CreateClient();
            var res = await anon.GetAsync("/api/Authentication/GetLoginOptions");
            res.StatusCode.Should().Be(HttpStatusCode.OK, "trang đăng nhập gọi khi chưa có phiên");
            var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
            json.GetProperty("captchaRequired").GetBoolean().Should().BeTrue("môi trường test không phải Development + cấu hình mặc định bật");
        }
    }
}

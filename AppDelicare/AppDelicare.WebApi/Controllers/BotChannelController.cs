using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using AppDelicare.WebApi.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// BOT-1.1 (D-62): API NỘI BỘ cho container <c>messaging</c> – không JWT người dùng, chỉ khóa client (<c>X-Client-Key</c>, <see cref="ClientKeyAttribute"/>).
    /// nginx chặn <c>/api/BotChannel/</c> từ ngoài (404) – chỉ gọi trong mạng Docker (<c>http://api:8080</c>). Body JSON (như IoT – khách máy, không phải form web).
    /// BOT-OFF-5 (D-208): bỏ bot Telegram – chỉ còn hộp thư gửi đi cho Zalo khách (ClaimOutbound, MarkOutbound); định danh, token thay mặt, Employee*, thẻ ca, sự việc đã gỡ.
    /// </summary>
    [AllowAnonymous]
    [SkipPermission]
    [ClientKey(MessagingCode.ClientMessaging)]
    public class BotChannelController(IBotChannelService service) : BaseController
    {
        private readonly IBotChannelService _service = service;

        /// <summary>Lấy tối đa <c>max</c> tin cần gửi (Queued / Failed đến hạn thử lại → Sending), bỏ tin có <c>notBefore</c> chưa tới.</summary>
        [HttpPost("ClaimOutbound")]
        public Task<IActionResult> ClaimOutbound([FromBody] BotClaimRequest request) => Run(nameof(ClaimOutbound), () => _service.ClaimOutbound(request));

        /// <summary>Kết quả gửi: Sent (kèm providerMessageId) / Failed (thử lại theo Messaging:RetryDelaysMinutes) / Blocked (người nhận chặn kênh).</summary>
        [HttpPost("MarkOutbound")]
        public Task<IActionResult> MarkOutbound([FromBody] BotMarkOutboundRequest request) => Run(nameof(MarkOutbound), () => _service.MarkOutbound(request));

        // BOT-OFF-1 (D-208 c): RunEscalation / RunWatch chuyển thành job IncidentEscalation / OpsWatch của AppDelicare.Job (gọi service trực tiếp, không qua API).

        private async Task<IActionResult> Run<T>(string action, Func<Task<T>> call)
        {
            try
            {
                return Ok(await call());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ", action, ": ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

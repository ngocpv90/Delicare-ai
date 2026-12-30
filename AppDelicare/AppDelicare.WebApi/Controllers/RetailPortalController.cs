using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Retail;
using AppDelicare.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// RETAIL-1: API CÔNG KHAI của trang khách lẻ (docs/frontend-handoff/RETAIL-1.md mục 5.1) – <c>[AllowAnonymous]</c> cả controller
    /// (khách không có tài khoản; PermissionFilter bỏ qua). Chống lạm dụng: ô bẫy, giới hạn theo SĐT / IP (429), giá + giờ chốt máy chủ tính lại.
    /// Đơn ghi dưới tài khoản system (SystemUsers:JobUserId).
    /// </summary>
    [AllowAnonymous]
    public class RetailPortalController(IRetailPortalService service, IRetailAccountService account, AppDelicare.Services.Implement.IRetailProductImageService image,
        IPortalContentService content, IPortalArticleService article) : BaseController
    {
        private readonly AppDelicare.Services.Implement.IRetailProductImageService _image = image;

        /// <summary>RETAIL-1 §8: ảnh sản phẩm đang bán cho trang khách (công khai, chỉ ảnh đại diện của sản phẩm; cache 1 ngày – đổi ảnh đổi tham số v).</summary>
        [HttpGet("ProductImage")]
        public async Task<IActionResult> ProductImage(Guid id)
        {
            var f = await _image.GetPublicImage(id);
            if (f == null)
            {
                return NotFound();
            }
            Response.Headers.CacheControl = "public, max-age=86400";
            return File(f.Content, f.ContentType);
        }

        private readonly IRetailPortalService _service = service;
        private readonly IRetailAccountService _account = account;

        /// <summary>GOLIVE-1.1 (D-194 gói 8): trang khách lẻ hỏi Bán lẻ đang bật hay tạm ngừng (BusinessRules:Retail:Enabled).</summary>
        [HttpGet("GetStatus")]
        public Task<IActionResult> GetStatus() => Run(nameof(GetStatus), () => Task.FromResult(_service.GetStatus()));

        [HttpGet("GetCatalog")]
        public Task<IActionResult> GetCatalog() => Run(nameof(GetCatalog), () => _service.GetCatalog());

        /// <summary>PORTAL-CONTENT-1: nội dung trang khách đã soạn trên #/sal-portal-content (phần chưa soạn không có khóa → trang khách dùng file mặc định).</summary>
        [HttpGet("GetContent")]
        public Task<IActionResult> GetContent() => Run(nameof(GetContent), () => content.GetPublic());

        // ===== PORTAL-BV-1 (D-234): Tin tức và công bố – chỉ phiên bản đang hiện của bài không ẩn; vẫn mở khi Bán lẻ tạm ngừng. =====

        /// <summary>Danh sách bài (mới nhất trước) + chuyên mục đang có bài.</summary>
        [HttpGet("GetArticles")]
        public Task<IActionResult> GetArticles(string? category, int page = 1, int pageSize = 10) => Run(nameof(GetArticles), () => article.GetPublicList(category, page, pageSize));

        /// <summary>Một bài theo đường dẫn; nháp / ẩn / không có → HTTP 404.</summary>
        [HttpGet("GetArticle")]
        public async Task<IActionResult> GetArticle(string? slug)
        {
            Response.Headers.CacheControl = "no-store";
            return await Run(nameof(GetArticle), () => article.GetPublicArticle(slug));
        }

        /// <summary>Ảnh đại diện / ảnh trong bài. Trình duyệt giữ bản nháp nhưng phải hỏi lại mỗi lần (bài bị ẩn → 404 ngay).</summary>
        [HttpGet("ArticleImage")]
        public Task<IActionResult> ArticleImage(Guid id) => PublicImage(nameof(ArticleImage), () => article.GetPublicImage(id));

        /// <summary>Ảnh một trang của tệp đính kèm; tệp "Chỉ cho xem" có chữ mờ vẽ trong ảnh.</summary>
        [HttpGet("ArticleFilePage")]
        public Task<IActionResult> ArticleFilePage(Guid id, int page = 1) => PublicImage(nameof(ArticleFilePage), () => article.GetPublicFilePage(id, page));

        /// <summary>Tệp gốc – chỉ tệp "Cho xem và tải về"; "Chỉ cho xem" → 403. Không lưu bộ đệm: đổi quyền có hiệu lực ngay.</summary>
        [HttpGet("ArticleFile")]
        public async Task<IActionResult> ArticleFile(Guid id)
        {
            try
            {
                Response.Headers.CacheControl = "no-store";
                Response.Headers.XContentTypeOptions = "nosniff";
                var (status, f) = await article.GetPublicFile(id);
                return f != null ? File(f.Content, f.ContentType, f.FileName)
                    : StatusCode(status, new { responseCode = status, responseMessage = status == 403 ? "Tài liệu chỉ cho xem, không tải về." : "Không tìm thấy tệp" });
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ArticleFile: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        private async Task<IActionResult> PublicImage(string action, Func<Task<AppDelicare.Model.Model.FileContentModel?>> run)
        {
            try
            {
                Response.Headers.XContentTypeOptions = "nosniff";
                var f = await run();
                if (f == null)
                {
                    Response.Headers.CacheControl = "no-store";
                    return NotFound();
                }
                Response.Headers.CacheControl = "private, no-cache";
                string tag = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(f.Content))[..24];
                return File(f.Content, f.ContentType, null, new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{tag}\""));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ", action, ": ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpGet("GetWeeklyMenu")]
        public Task<IActionResult> GetWeeklyMenu() => Run(nameof(GetWeeklyMenu), () => _service.GetWeeklyMenu());

        /// <summary>[FromBody]: đơn có danh sách dòng món.</summary>
        [HttpPost("SubmitOrder")]
        public Task<IActionResult> SubmitOrder([FromBody] RetailSubmitOrderRequest request)
            => request == null ? Task.FromResult<IActionResult>(BadRequest(ConstantHelper.Message.ModelStateMessage))
                : Run(nameof(SubmitOrder), async () => await _service.SubmitOrder(request, ClientIp(), (await _account.Authenticate(Token()))?.Id));

        [HttpGet("TrackOrder")]
        public Task<IActionResult> TrackOrder(string? orderNumber, string? phoneNumber)
            => Run(nameof(TrackOrder), () => _service.TrackOrder(orderNumber, phoneNumber, ClientIp()));

        // ===== RETAIL-2 (D-136): tài khoản khách lẻ + Đơn của tôi. Phiên ở header X-Retail-Token (KHÔNG dùng JWT nhân viên). =====

        /// <summary>[FromBody]: trang khách gửi JSON (cùng kiểu SubmitOrder).</summary>
        [HttpPost("Register")]
        public Task<IActionResult> Register([FromBody] RetailRegisterRequest request)
            => request == null ? Task.FromResult<IActionResult>(BadRequest(ConstantHelper.Message.ModelStateMessage))
                : Run(nameof(Register), () => _account.Register(request, ClientIp()));

        [HttpPost("Login")]
        public Task<IActionResult> Login([FromBody] RetailLoginRequest request)
            => request == null ? Task.FromResult<IActionResult>(BadRequest(ConstantHelper.Message.ModelStateMessage))
                : Run(nameof(Login), () => _account.Login(request, ClientIp()));

        [HttpGet("GetProfile")]
        public Task<IActionResult> GetProfile() => Run(nameof(GetProfile), () => _account.GetProfile(Token()));

        [HttpPost("UpdateProfile")]
        public Task<IActionResult> UpdateProfile([FromBody] RetailProfileRequest request)
            => request == null ? Task.FromResult<IActionResult>(BadRequest(ConstantHelper.Message.ModelStateMessage))
                : Run(nameof(UpdateProfile), () => _account.UpdateProfile(Token(), request));

        [HttpPost("ChangePassword")]
        public Task<IActionResult> ChangePassword([FromBody] RetailChangePasswordRequest request)
            => request == null ? Task.FromResult<IActionResult>(BadRequest(ConstantHelper.Message.ModelStateMessage))
                : Run(nameof(ChangePassword), () => _account.ChangePassword(Token(), request));

        /// <summary>group: active (đang xử lý / đang giao) · done (đã giao) · cancelled · all.</summary>
        [HttpGet("GetMyOrders")]
        public Task<IActionResult> GetMyOrders(string? group) => Run(nameof(GetMyOrders), () => _account.GetMyOrders(Token(), group));

        [HttpGet("GetMyOrder")]
        public Task<IActionResult> GetMyOrder(string? orderNumber) => Run(nameof(GetMyOrder), () => _account.GetMyOrder(Token(), orderNumber));

        [HttpGet("GetOrderTrace")]
        public Task<IActionResult> GetOrderTrace(string? orderNumber) => Run(nameof(GetOrderTrace), () => _account.GetOrderTrace(Token(), orderNumber));

        [HttpPost("ClaimOrder")]
        public Task<IActionResult> ClaimOrder([FromBody] RetailClaimOrderRequest request)
            => request == null ? Task.FromResult<IActionResult>(BadRequest(ConstantHelper.Message.ModelStateMessage))
                : Run(nameof(ClaimOrder), () => _account.ClaimOrder(Token(), request));

        private string? Token() => Request.Headers.TryGetValue(RetailAccountRules.TokenHeader, out var v) ? v.ToString() : null;

        /// <summary>
        /// IP thật của khách: sau nginx (deploy/docker/nginx) kết nối đến từ mạng nội bộ Docker, IP khách nằm ở header X-Real-IP do nginx đặt.
        /// Chỉ tin header khi kết nối đến từ địa chỉ nội bộ / loopback (khách gọi thẳng API không giả được IP).
        /// </summary>
        private string? ClientIp()
        {
            var remote = HttpContext.Connection.RemoteIpAddress;
            if (remote == null)
            {
                return null;
            }
            if (remote.IsIPv4MappedToIPv6)
            {
                remote = remote.MapToIPv4();
            }
            if (IsInternal(remote) && Request.Headers.TryGetValue("X-Real-IP", out var real) && System.Net.IPAddress.TryParse(real.ToString().Trim(), out var ip))
            {
                return ip.ToString();
            }
            return remote.ToString();
        }

        private static bool IsInternal(System.Net.IPAddress a)
        {
            if (System.Net.IPAddress.IsLoopback(a))
            {
                return true;
            }
            byte[] b = a.GetAddressBytes();
            return b.Length == 4 && (b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168));
        }

        private async Task<IActionResult> Run<T>(string action, Func<Task<IResult<T>>> run)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                var result = await run();
                // Vượt giới hạn → HTTP 429 (trang khách hiện thông báo tiếng Việt trong responseMessage).
                // RETAIL-2: phiên khách hết hạn / sai → HTTP 401 (trang khách xóa phiên, mời đăng nhập lại).
                return result.ResponseCode is RetailPortalService.TooManyRequests or RetailAccountService.Unauthorized or 404 ? StatusCode(result.ResponseCode, result) : Ok(result);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ", action, ": ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

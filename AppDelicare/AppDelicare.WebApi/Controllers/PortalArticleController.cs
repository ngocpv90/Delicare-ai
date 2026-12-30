// PORTAL-BV-1 (D-234): bài viết trang khách (tab Bài viết của #/sal-portal-content, mã quyền sal-portal-article). Trang khách đọc qua RetailPortal/*.
#nullable enable
using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using AppDelicare.WebApi.Security;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// Get* = Xem, Insert = Thêm, Update / Submit / Recall = Sửa (PermissionConvention); xóa nháp = Sửa; Ẩn / Hiện = Duyệt (Trưởng phòng Kinh doanh, COO);
    /// chuyên mục = Xóa (Trưởng phòng Kinh doanh). Duyệt / Trả lại dùng ApprovalRequest/Decide chung.
    /// </summary>
    public class PortalArticleController(IPortalArticleService service) : BaseController
    {
        private readonly IPortalArticleService _service = service;

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll([FromQuery] PortalArticleSearchRequest request)
        {
            try
            {
                return Ok(await _service.GetAll(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAll: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpGet("GetDetail")]
        public Task<IActionResult> GetDetail(Guid id) => Run(nameof(GetDetail), () => _service.GetDetail(id));

        /// <summary>Bài mới (lưu nháp lần đầu) – phải có bài rồi mới tải tệp lên được.</summary>
        [HttpPost("Insert")]
        public Task<IActionResult> Insert([FromForm] PortalArticleSaveRequest request)
        {
            request.Id = null;
            return Run(nameof(Insert), () => _service.SaveDraft(request));
        }

        [HttpPut("Update")]
        public Task<IActionResult> Update([FromForm] PortalArticleSaveRequest request)
            => request.Id == null ? Task.FromResult<IActionResult>(BadRequest(ConstantHelper.Message.ModelStateMessage)) : Run(nameof(Update), () => _service.SaveDraft(request));

        [HttpPost("Submit")]
        public Task<IActionResult> Submit([FromForm] PortalArticleActionRequest request) => Run(nameof(Submit), () => _service.Submit(request));

        [HttpPost("Recall")]
        public Task<IActionResult> Recall([FromForm] PortalArticleActionRequest request) => Run(nameof(Recall), () => _service.Recall(request));

        [HttpPost("SetHidden")]
        [Permission(PortalArticleCodes.Screen, PermissionAction.Approve)] // D-234, BV1-1: Ẩn / Hiện = người có quyền Duyệt
        public Task<IActionResult> SetHidden([FromForm] PortalArticleActionRequest request) => Run(nameof(SetHidden), () => _service.SetHidden(request));

        [HttpDelete("DeleteDraft")]
        [Permission(PortalArticleCodes.Screen, PermissionAction.Edit)] // bỏ bản nháp của mình = sửa bài; cờ Xóa dành cho quản lý chuyên mục
        public Task<IActionResult> DeleteDraft(Guid id) => Run(nameof(DeleteDraft), () => _service.DeleteDraft(id));

        [HttpGet("GetFileInfo")]
        public Task<IActionResult> GetFileInfo(Guid id, Guid fileId, string? mode) => Run(nameof(GetFileInfo), () => _service.GetFileInfo(id, fileId, mode));

        [HttpGet("GetFilePage")]
        public Task<IActionResult> GetFilePage(Guid id, Guid fileId, string? mode, int page = 1) => Image(nameof(GetFilePage), () => _service.GetFilePage(id, fileId, mode, page));

        [HttpGet("GetImage")]
        public Task<IActionResult> GetImage(Guid id, Guid fileId) => Image(nameof(GetImage), () => _service.GetImage(id, fileId));

        [HttpGet("GetCategories")]
        public async Task<IActionResult> GetCategories()
        {
            try
            {
                return Ok(await _service.GetCategories());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCategories: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("SaveCategory")]
        [Permission(PortalArticleCodes.Screen, PermissionAction.Delete)] // BV1-1: quản lý chuyên mục chỉ Trưởng phòng Kinh doanh (cờ Xóa của mã quyền này)
        public Task<IActionResult> SaveCategory([FromForm] PortalArticleCategorySaveRequest request) => Run(nameof(SaveCategory), () => _service.SaveCategory(request));

        private async Task<IActionResult> Image(string action, Func<Task<FileContentModel?>> run)
        {
            try
            {
                var f = await run();
                if (f == null)
                {
                    return NotFound();
                }
                Response.Headers.CacheControl = "private, no-store";
                return File(f.Content, f.ContentType);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ", action, ": ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        private async Task<IActionResult> Run<T>(string action, Func<Task<IResult<T>>> run)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await run());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ", action, ": ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

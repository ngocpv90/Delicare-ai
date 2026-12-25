using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using AppDelicare.WebApi.Security;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// NAP-1 (D-223): màn Nhập dữ liệu gốc (<c>sys-import</c>) – bộ mẫu 23 bảng: kiểm tra → xác nhận → duyệt → nạp → đối chiếu.
    /// Quyền phụ thuộc bảng trong tệp và người nạp / người duyệt nên service tự kiểm (trả 403), action dùng SkipPermission.
    /// </summary>
    [SkipPermission]
    public class MasterImportController(IMasterImportService service, IMasterImportReconcileService reconcileService) : BaseController
    {
        private readonly IMasterImportService _service = service;
        private readonly IMasterImportReconcileService _reconcileService = reconcileService;

        [HttpGet("GetOverview")]
        public Task<IActionResult> GetOverview() => Run(nameof(GetOverview), async () => Reply(await _service.GetOverview()));

        /// <summary>Tải tệp lên và kiểm tra – chưa ghi dữ liệu nghiệp vụ.</summary>
        [HttpPost("Check"), RequestSizeLimit(26 * 1024 * 1024)]
        public Task<IActionResult> Check([FromForm] MasterImportCheckRequest request) => Run(nameof(Check), async () =>
        {
            if (request?.File == null || request.File.Length == 0)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            using var stream = request.File.OpenReadStream();
            return Reply(await _service.Check(stream, request.File.FileName, request.File.Length));
        });

        [HttpGet("GetBatch")]
        public Task<IActionResult> GetBatch(Guid batchId) => Run(nameof(GetBatch), async () => Reply(await _service.GetBatch(batchId)));

        [HttpGet("GetRows")]
        public Task<IActionResult> GetRows([FromQuery] MasterImportRowsRequest request) => Run(nameof(GetRows), async () =>
        {
            var result = await _service.GetRows(request);
            return result.ResponseCode == 403 ? StatusCode(403, result) : Ok(result);
        });

        [HttpPost("Confirm")]
        public Task<IActionResult> Confirm([FromForm] MasterImportConfirmRequest request) => Run(nameof(Confirm), async () => Reply(await _service.Confirm(request)));

        [HttpPost("Load")]
        public Task<IActionResult> Load([FromForm] MasterImportActionRequest request) => Run(nameof(Load), async () => Reply(await _service.Load(request)));

        [HttpPost("Submit")]
        public Task<IActionResult> Submit([FromForm] MasterImportActionRequest request) => Run(nameof(Submit), async () => Reply(await _service.Submit(request)));

        [HttpPost("Approve")]
        public Task<IActionResult> Approve([FromForm] MasterImportActionRequest request) => Run(nameof(Approve), async () => Reply(await _service.Approve(request)));

        [HttpPost("Return")]
        public Task<IActionResult> Return([FromForm] MasterImportReturnRequest request) => Run(nameof(Return), async () => Reply(await _service.Return(request)));

        [HttpGet("Download")]
        public Task<IActionResult> Download(Guid batchId) => Run(nameof(Download), async () => FileReply(await _service.Download(batchId)));

        [HttpGet("GetTemplate")]
        public Task<IActionResult> GetTemplate() => Run(nameof(GetTemplate), async () => FileReply(await _service.GetTemplate()));

        // ---- NAP-1.7 (làn 2) ----
        [HttpGet("GetReconcile")]
        public Task<IActionResult> GetReconcile() => Run(nameof(GetReconcile), async () => Reply(await _reconcileService.GetReconcile()));

        [HttpPost("SaveBookValue")]
        public Task<IActionResult> SaveBookValue([FromForm] MasterImportBookValueRequest request) => Run(nameof(SaveBookValue), async () => Reply(await _reconcileService.SaveBookValue(request)));

        [HttpGet("GetHistory")]
        public Task<IActionResult> GetHistory() => Run(nameof(GetHistory), async () =>
        {
            var result = await _reconcileService.GetHistory();
            return result.ResponseCode == 403 ? StatusCode(403, result) : Ok(result);
        });

        private IActionResult Reply<T>(Data.Interface.IResult<T> result) => result.ResponseCode == 403 ? StatusCode(403, result) : Ok(result);

        private IActionResult FileReply(Data.Interface.IResult<FileContentModel> result)
            => result.ResponseCode != 200 || result.Data == null ? Reply(result) : File(result.Data.Content, result.Data.ContentType, result.Data.FileName);

        private async Task<IActionResult> Run(string action, Func<Task<IActionResult>> body)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return await body();
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ", action, ": ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

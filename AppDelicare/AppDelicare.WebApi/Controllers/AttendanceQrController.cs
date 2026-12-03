using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// ATT-QR-1 (D-158 a, b): mã QR chấm công in giấy theo trạm (<c>KitchenWorkstation</c>, màn Trạm bếp <c>prod-workstation</c>).
    /// Danh sách = Xem trạm · In = In trạm · In lại mã mới (tờ cũ hết hiệu lực) = Sửa trạm. Controller riêng vì KitchenWorkstationController sinh tự động.
    /// </summary>
    public class AttendanceQrController(IAttendanceQrService service) : BaseController
    {
        private readonly IAttendanceQrService _service = service;

        private async Task<IActionResult> Run<T>(string action, Func<Task<T>> run)
        {
            try
            {
                return Ok(await run());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "] ", action, ": ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [Security.Permission("prod-workstation", PermissionAction.View)]
        [HttpGet("GetList")]
        public Task<IActionResult> GetList() => Run(nameof(GetList), () => _service.GetList());

        [Security.Permission("prod-workstation", PermissionAction.Edit)]
        [HttpPost("Rotate")]
        public Task<IActionResult> Rotate(Guid id) => Run(nameof(Rotate), () => _service.Rotate(id));

        /// <summary>PDF tờ A5 (mỗi trạm 1 trang). Lỗi → JSON { responseCode, responseMessage }.</summary>
        [Security.Permission("prod-workstation", PermissionAction.Print)]
        [HttpPost("Print")]
        public async Task<IActionResult> Print([FromBody] AttendanceQrPrintRequest request)
        {
            try
            {
                var result = await _service.Print(request ?? new());
                if (result.ResponseCode != 200 || result.Data == null)
                {
                    return Ok(result);
                }
                return File(result.Data.Content, result.Data.ContentType, result.Data.FileName);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "] Print: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

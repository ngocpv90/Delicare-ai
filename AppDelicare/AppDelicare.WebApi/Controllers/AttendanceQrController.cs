using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// ATT-QR-1 (D-158 a, b): mã QR chấm công in giấy theo trạm (<c>KitchenWorkstation</c>, tab Bàn nấu của màn <c>prod-line</c> – prod-workstation là màn ẩn, quyền theo màn cha).
    /// Danh sách = Xem · In tờ + In lại mã mới (tờ cũ hết hiệu lực) = Sửa. Controller riêng vì KitchenWorkstationController sinh tự động.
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

        /// <summary>D-158 c: trang /cc khi chưa đăng nhập – kiểm mã (chữ ký + lần in) → tên trạm + link bot. Không trả tọa độ / dữ liệu người.</summary>
        [AllowAnonymous]
        [HttpGet("Public")]
        public Task<IActionResult> Public(string? code) => Run(nameof(Public), () => _service.Public(code));

        [Security.Permission("prod-line", PermissionAction.View)]
        [HttpGet("GetList")]
        public Task<IActionResult> GetList() => Run(nameof(GetList), () => _service.GetList());

        [Security.Permission("prod-line", PermissionAction.Edit)]
        [HttpPost("Rotate")]
        public Task<IActionResult> Rotate(Guid id) => Run(nameof(Rotate), () => _service.Rotate(id));

        [Security.Permission("prod-line", PermissionAction.Edit)]
        [HttpGet("GetLink")]
        public Task<IActionResult> GetLink(Guid id, string? baseUrl) => Run(nameof(GetLink), () => _service.GetLink(id, baseUrl));

        /// <summary>ORG-LOC-1 (D-159 d, e): thêm / sửa Điểm chấm công + đặt vị trí – quyền như In tờ QR (Sửa màn trạm prod-line).</summary>
        [Security.Permission("prod-line", PermissionAction.Edit)]
        [HttpPost("SavePoint")]
        public Task<IActionResult> SavePoint([FromBody] AttendancePointSaveRequest request) => Run(nameof(SavePoint), () => _service.SavePoint(request));

        /// <summary>PDF tờ A5 (mỗi trạm 1 trang). Lỗi → JSON { responseCode, responseMessage }.</summary>
        [Security.Permission("prod-line", PermissionAction.Edit)] // quyền In của prod-line chưa cấp cho vai trò nào – in tờ QR là việc quản lý trạm (Sửa)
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

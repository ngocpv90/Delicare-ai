using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>HOME-1 (D-200 e – i): bảng việc chung WorkTask – Trang chủ khối ④ + màn Giao việc (wf-task). Không có Insert / Update / Delete chung: việc có luồng trạng thái (D-99 f).</summary>
    public class WorkTaskController(IWorkTaskService service) : BaseController
    {
        private readonly IWorkTaskService _service = service;

        /// <summary>Trang chủ khối ④ Việc được giao: Giao cho tôi · Tôi đã giao · Toàn công ty / Đơn vị của tôi.</summary>
        [Security.SkipPermission] // D-200 g: ai cũng thấy việc của mình trên Trang chủ – không cần quyền màn
        [HttpGet("GetBoard")]
        public async Task<IActionResult> GetBoard()
        {
            try
            {
                var result = await _service.GetBoard();
                return result.ResponseCode == 403 ? StatusCode(403, result) : Ok(result);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBoard: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Danh sách đủ Giao việc: tab mine · sent · all · done + tìm / lọc.</summary>
        [Security.Permission("wf-task", PermissionAction.View)]
        [HttpGet("GetList")]
        public async Task<IActionResult> GetList([FromQuery] WorkTaskListRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                var result = await _service.GetList(request);
                return result.ResponseCode == 403 ? StatusCode(403, result) : Ok(result);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Chi tiết 1 việc (người nhận, người giao hoặc trong phạm vi).</summary>
        [Security.SkipPermission] // service kiểm: người nhận / người giao / phạm vi
        [HttpGet("GetById")]
        public async Task<IActionResult> GetById(Guid id)
        {
            try
            {
                var result = await _service.GetById(id);
                return result.ResponseCode == 403 ? StatusCode(403, result) : Ok(result);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetById: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Người / vai được giao trong phạm vi của người giao.</summary>
        [Security.Permission("wf-task", PermissionAction.Add)]
        [HttpGet("GetAssignOptions")]
        public async Task<IActionResult> GetAssignOptions()
        {
            try
            {
                var result = await _service.GetAssignOptions();
                return result.ResponseCode == 403 ? StatusCode(403, result) : Ok(result);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAssignOptions: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>+ Giao việc (phạm vi theo trưởng đơn vị; toàn công ty = Thêm + Xem Luồng liên phòng).</summary>
        [Security.Permission("wf-task", PermissionAction.Add)]
        [HttpPost("Create")]
        public async Task<IActionResult> Create([FromForm] WorkTaskCreateRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                var result = await _service.Create(request);
                return result.ResponseCode == 403 ? StatusCode(403, result) : Ok(result);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Create: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Nhận làm (NEW → DOING).</summary>
        [Security.SkipPermission] // service kiểm: chỉ người nhận
        [HttpPost("Accept")]
        public async Task<IActionResult> Accept([FromForm] WorkTaskActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                var result = await _service.Accept(request);
                return result.ResponseCode == 403 ? StatusCode(403, result) : Ok(result);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Accept: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Báo xong – kết quả bắt buộc với việc lãnh đạo giao.</summary>
        [Security.SkipPermission] // service kiểm: chỉ người nhận
        [HttpPost("Done")]
        public async Task<IActionResult> Done([FromForm] WorkTaskActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                var result = await _service.Done(request);
                return result.ResponseCode == 403 ? StatusCode(403, result) : Ok(result);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Done: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Hủy việc (người giao / trưởng đơn vị) – lý do bắt buộc.</summary>
        [Security.Permission("wf-task", PermissionAction.Add)]
        [HttpPost("Cancel")]
        public async Task<IActionResult> Cancel([FromForm] WorkTaskActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                var result = await _service.Cancel(request);
                return result.ResponseCode == 403 ? StatusCode(403, result) : Ok(result);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Cancel: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Nhắc người nhận (≤ 1 lần / 2 giờ).</summary>
        [Security.Permission("wf-task", PermissionAction.Add)]
        [HttpPost("Nudge")]
        public async Task<IActionResult> Nudge([FromForm] WorkTaskActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                var result = await _service.Nudge(request);
                return result.ResponseCode == 403 ? StatusCode(403, result) : Ok(result);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Nudge: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

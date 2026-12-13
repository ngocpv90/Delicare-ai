using System.Net;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using AppDelicare.WebApi.Security;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// QA-1.2 (D-190): Hậu kiểm QA (màn <c>#/qc-review</c>, không gắn bảng – PermissionConvention.ControllerScreens). Đọc = Xem; Đạt / Hoàn tác / Không đạt = Sửa;
    /// quyết tạm giữ khẩn cấp = Duyệt mục ẩn <c>wf-inbox?type=qc-hold</c> (COO / CEO); ghi khắc phục = người trong nhóm được giao (service kiểm).
    /// Đạt / Hoàn tác / Không đạt nhận JSON vì có danh sách id lồng nhau (như AuthenticationController.Login).
    /// </summary>
    public class QcReviewController(IQcReviewService qcReviewService) : BaseController
    {
        private readonly IQcReviewService _service = qcReviewService;

        [HttpGet("GetBoard")]
        public async Task<IActionResult> GetBoard([FromQuery] QcReviewBoardRequest request)
        {
            try
            {
                return Ok(await _service.GetBoard(request ?? new QcReviewBoardRequest()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBoard: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("Pass")]
        public async Task<IActionResult> Pass([FromBody] QcReviewPassRequest request)
        {
            if (!ModelState.IsValid || request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.Pass(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Pass: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("Undo")]
        public async Task<IActionResult> Undo([FromBody] QcReviewPassRequest request)
        {
            if (!ModelState.IsValid || request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.Undo(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Undo: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("Fail")]
        public async Task<IActionResult> Fail([FromBody] QcReviewFailRequest request)
        {
            if (!ModelState.IsValid || request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.Fail(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Fail: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("DecideHold")]
        [Permission("qc-hold", PermissionAction.Approve)]
        public async Task<IActionResult> DecideHold([FromForm] QcHoldDecideRequest request)
        {
            if (!ModelState.IsValid || request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.DecideHold(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DecideHold: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Ghi khắc phục việc QA giao – mở cho người đã đăng nhập (service kiểm người thuộc nhóm được giao).</summary>
        [HttpPost("FixDone")]
        [SkipPermission]
        public async Task<IActionResult> FixDone([FromForm] QcFixDoneRequest request)
        {
            if (!ModelState.IsValid || request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.FixDone(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " FixDone: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

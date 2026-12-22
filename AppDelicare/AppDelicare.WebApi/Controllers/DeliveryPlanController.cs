#nullable enable
using Microsoft.AspNetCore.Mvc;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using AppDelicare.WebApi.Security;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// GV-2 / GV-3 (D-213 b, c, p3): Kế hoạch giao vận tuần (màn <c>log-plan</c>) + tuyến cố định + gợi ý khoảng cách / san tải + lịch tuần tài xế.
    /// Get* = Xem, Create = Thêm, còn lại = Sửa (PermissionConvention, ScreenMap DeliveryPlan → log-plan). Duyệt ở Phê duyệt › Kế hoạch giao vận (engine duyệt).
    /// </summary>
    public class DeliveryPlanController(IDeliveryPlanService service) : BaseController
    {
        private readonly IDeliveryPlanService _service = service;

        /// <summary>Danh sách tuần (2 tuần trước → 5 tuần tới).</summary>
        [HttpGet("GetWeeks")]
        public async Task<IActionResult> GetWeeks([FromQuery] DateTime? from)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetWeeks(from));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeeks: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Chi tiết kế hoạch: ngày × ca, chuyến, điểm, chưa có xe (gợi ý xe gần nhất), cảnh báo, đơn đổi, nhật ký.</summary>
        [HttpGet("GetDetail")]
        public async Task<IActionResult> GetDetail([FromQuery] Guid id)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetDetail(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDetail: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Lập kế hoạch tuần theo tuyến cố định (JSON – danh sách ngày).</summary>
        [HttpPost("Create")]
        public async Task<IActionResult> Create([FromBody] DeliveryPlanCreateRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Create(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Create: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Thêm / sửa chuyến: xe nhà / xe ngoài, tài xế, giờ xuất bến, vòng.</summary>
        [HttpPost("SaveTrip")]
        public async Task<IActionResult> SaveTrip([FromForm] DeliveryPlanTripSaveRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SaveTrip(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveTrip: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [Permission("log-plan", PermissionAction.Edit)] // bỏ chuyến kế hoạch = sửa kế hoạch
        [HttpPost("DeleteTrip")]
        public async Task<IActionResult> DeleteTrip([FromForm] Guid id)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.DeleteTrip(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DeleteTrip: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Chuyển điểm sang chuyến khác / bỏ khỏi xe; AllWeek = xếp cả tuần.</summary>
        [HttpPost("MoveStop")]
        public async Task<IActionResult> MoveStop([FromForm] DeliveryPlanMoveRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.MoveStop(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MoveStop: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Thứ tự điểm (JSON – danh sách); Auto = sắp theo đường đi.</summary>
        [HttpPost("OrderStops")]
        public async Task<IActionResult> OrderStops([FromBody] DeliveryPlanOrderRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.OrderStops(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " OrderStops: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Chép ô ngày × ca sang các ngày khác (JSON – danh sách ngày).</summary>
        [HttpPost("CopyDay")]
        public async Task<IActionResult> CopyDay([FromBody] DeliveryPlanCopyRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.CopyDay(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopyDay: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Lập lại ô ngày × ca theo tuyến cố định (Apply = xếp luôn điểm ngoài tuyến vào xe gần nhất).</summary>
        [HttpPost("RebuildCell")]
        public async Task<IActionResult> RebuildCell([FromForm] DeliveryPlanCellRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.RebuildCell(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RebuildCell: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GV-3.2: đề xuất san tải của ô ngày × ca.</summary>
        [HttpGet("GetBalance")]
        public async Task<IActionResult> GetBalance([FromQuery] Guid planId, [FromQuery] DateTime date, [FromQuery] Guid? shiftId)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetBalance(planId, date, shiftId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBalance: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GV-3.2: áp dụng đề xuất san tải.</summary>
        [HttpPost("ApplyBalance")]
        public async Task<IActionResult> ApplyBalance([FromForm] DeliveryPlanCellRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ApplyBalance(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ApplyBalance: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Cập nhật số suất kế hoạch theo đơn / đăng ký hiện tại.</summary>
        [HttpPost("SyncOrders")]
        public async Task<IActionResult> SyncOrders([FromForm] DeliveryPlanActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SyncOrders(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SyncOrders: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Gửi duyệt / gửi duyệt lại.</summary>
        [HttpPost("Submit")]
        public async Task<IActionResult> Submit([FromForm] DeliveryPlanActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Submit(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Submit: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Rút lại yêu cầu đang chờ duyệt.</summary>
        [HttpPost("Recall")]
        public async Task<IActionResult> Recall([FromForm] DeliveryPlanActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Recall(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Recall: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Công bố / Áp dụng luôn – sinh chuyến ngay cho ngày đã chốt đơn.</summary>
        [HttpPost("Publish")]
        public async Task<IActionResult> Publish([FromForm] DeliveryPlanActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Publish(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Publish: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [Permission("log-my-trip", PermissionAction.View, OrScreens = ["log-plan"])] // GV-2.5: tài xế xem lịch tuần của mình
        [HttpGet("GetMyWeek")]
        public async Task<IActionResult> GetMyWeek([FromQuery] DateTime? weekStart)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetMyWeek(weekStart));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMyWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GV-2.1: tuyến cố định.</summary>
        [HttpGet("GetTemplates")]
        public async Task<IActionResult> GetTemplates()
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetTemplates());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTemplates: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GV-2.1: lưu tuyến cố định (JSON – điểm theo thứ tự).</summary>
        [HttpPost("SaveTemplate")]
        public async Task<IActionResult> SaveTemplate([FromBody] DeliveryTemplateSaveRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SaveTemplate(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveTemplate: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [Permission("log-plan", PermissionAction.Edit)] // bỏ tuyến cố định = sửa cấu hình kế hoạch
        [HttpPost("DeleteTemplate")]
        public async Task<IActionResult> DeleteTemplate([FromForm] Guid id)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.DeleteTemplate(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DeleteTemplate: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

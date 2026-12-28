using System.Net;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using AppDelicare.WebApi.Security;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// DLM-6 (D-230 k → t): yêu cầu riêng theo tuần của khách. Không có thêm / sửa / xóa thẳng bản ghi. Gửi, bỏ = quyền Sửa Đăng ký suất tuần; quyết = mục duyệt của Tổng giám đốc
    /// (<c>week-plan-l2</c>). Nhận JSON vì có danh sách dòng lồng nhau.
    /// </summary>
    public class MealSpecialRequestController(IMealSpecialRequestService mealSpecialRequestService) : BaseController
    {
        private readonly IMealSpecialRequestService _service = mealSpecialRequestService;

        [HttpGet("GetList")]
        [Permission("crm-order-week", PermissionAction.View, OrScreens = ["week-plan", "week-plan-l2"])]
        public async Task<IActionResult> GetList([FromQuery] MealSpecialRequestSearchRequest request)
        {
            try
            {
                return Ok(await _service.GetList(request ?? new MealSpecialRequestSearchRequest()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Tính thử chi phí thêm, FC – không ghi.</summary>
        [HttpPost("Preview")]
        [Permission("crm-order-week", PermissionAction.View)]
        public async Task<IActionResult> Preview([FromBody] MealSpecialRequestCreateRequest request)
        {
            if (!ModelState.IsValid || request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.Preview(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Preview: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Gửi / sửa yêu cầu (gửi lại cùng chỗ = sửa).</summary>
        [HttpPost("Submit")]
        [Permission("crm-order-week", PermissionAction.Edit)]
        public async Task<IActionResult> Submit([FromBody] MealSpecialRequestCreateRequest request)
        {
            if (!ModelState.IsValid || request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.Submit(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Submit: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Bỏ yêu cầu – không cần duyệt (về chuẩn).</summary>
        [HttpPost("Withdraw")]
        [Permission("crm-order-week", PermissionAction.Edit)]
        public async Task<IActionResult> Withdraw([FromBody] MealSpecialRequestActionRequest request)
        {
            if (!ModelState.IsValid || request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.Withdraw(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Withdraw: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Tổng giám đốc duyệt / không duyệt (không duyệt bắt buộc có câu trả lời).</summary>
        [HttpPost("Decide")]
        [Permission("week-plan-l2", PermissionAction.Approve)]
        public async Task<IActionResult> Decide([FromBody] MealSpecialRequestActionRequest request)
        {
            if (!ModelState.IsValid || request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.Decide(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Decide: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Hoàn tác quyết định khi còn hạn và ngày chưa phát hành kế hoạch nấu.</summary>
        [HttpPost("Undo")]
        [Permission("week-plan-l2", PermissionAction.Approve)]
        public async Task<IActionResult> Undo([FromBody] MealSpecialRequestActionRequest request)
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
    }
}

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
    /// KHT (D-228 – anh chốt 2026-12-26): Kế hoạch tuần (không gắn bảng – màn <c>#/week-plan</c> theo PermissionFilter.ControllerScreens).
    /// Xem = quyền màn Kế hoạch tuần; trình / rút lại / lấy menu riêng = quyền Sửa Đăng ký suất tuần (giữ quyền màn cũ – D-228 l);
    /// duyệt = mục duyệt 2 cấp (engine kiểm đúng cấp đang chờ). Doanh thu / lãi lỗ: service chỉ trả cho quyền <c>week-plan-money</c>.
    /// </summary>
    public class WeekPlanController(IWeekPlanService weekPlanService) : BaseController
    {
        private readonly IWeekPlanService _service = weekPlanService;

        [HttpGet("GetList")]
        public async Task<IActionResult> GetList([FromQuery] WeekPlanListRequest request)
        {
            try
            {
                return Ok(await _service.GetList(request ?? new WeekPlanListRequest()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHT-GO-3 (D-228 v): xuất danh sách Kế hoạch tuần (.xlsx). Lỗi nghiệp vụ → JSON Result. Quyền Xuất trên week-plan (quy ước Export*).</summary>
        [HttpGet("ExportList")]
        public async Task<IActionResult> ExportList([FromQuery] WeekPlanListRequest request, Guid? ownerId)
        {
            try
            {
                var result = await _service.ExportList(request ?? new WeekPlanListRequest(), ownerId);
                if (result.ResponseCode != Convert.ToInt32(HttpStatusCode.OK) || result.Data == null)
                {
                    return Ok(result);
                }
                return File(result.Data, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Ke_hoach_tuan_{request?.Year?.ToString() ?? "tat_ca"}.xlsx");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportList: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpGet("GetDetail")]
        public async Task<IActionResult> GetDetail([FromQuery] WeekPlanWeekRequest request)
        {
            try
            {
                return Ok(await _service.GetDetail(request ?? new WeekPlanWeekRequest()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDetail: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpGet("GetMenuCost")]
        public async Task<IActionResult> GetMenuCost([FromQuery] WeekMenuCostRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetMenuCost(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMenuCost: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("Submit")]
        [Permission("crm-order-week", PermissionAction.Edit)]
        public async Task<IActionResult> Submit([FromForm] WeekPlanSubmitRequest request)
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

        [HttpPost("Recall")]
        [Permission("crm-order-week", PermissionAction.Edit)]
        public async Task<IActionResult> Recall([FromForm] WeekPlanRecallRequest request)
        {
            if (!ModelState.IsValid || request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.Recall(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Recall: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("Decide")]
        [Permission("week-plan-l1", PermissionAction.Approve, OrScreens = ["week-plan-l2"])]
        public async Task<IActionResult> Decide([FromForm] WeekPlanDecideRequest request)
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

        /// <summary>D-228 (e): xem trước "Lấy menu riêng tuần trước cho tất cả khách".</summary>
        [HttpGet("GetCopyAllSets")]
        [Permission("crm-order-week", PermissionAction.View)]
        public async Task<IActionResult> GetCopyAllSets([FromQuery] WeekPlanWeekRequest request)
        {
            try
            {
                return Ok(await _service.CopyAllSets(request ?? new WeekPlanWeekRequest(), false));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCopyAllSets: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("CopyAllSets")]
        [Permission("crm-order-week", PermissionAction.Edit)]
        public async Task<IActionResult> CopyAllSets([FromForm] WeekPlanWeekRequest request)
        {
            if (!ModelState.IsValid || request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.CopyAllSets(request, true));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopyAllSets: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

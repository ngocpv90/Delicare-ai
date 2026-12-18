using System.Net;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// KD-1.0 (D-165 b): nguồn việc "Việc của tôi" (không gắn bảng – màn <c>#/home</c> (HOME-1: trước là #/hr-my) theo PermissionConvention.ControllerScreens). Chỉ đọc;
    /// mỗi thẻ việc mang mã API hành động (khung cũ) + cờ <c>canAct</c>. Phạm vi theo người đăng nhập (KD chỉ thấy khách mình phụ trách).
    /// </summary>
    public class MyTaskController(IMyTaskService myTaskService) : BaseController
    {
        private readonly IMyTaskService _service = myTaskService;

        [HttpGet("GetMine")]
        public async Task<IActionResult> GetMine()
        {
            try
            {
                return Ok(await _service.GetMine());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMine: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>D-165 k: tiến độ đội kinh doanh theo NV phụ trách (Trưởng KD / COO – service kiểm quyền duyệt đơn).</summary>
        [HttpGet("GetTeamProgress")]
        public async Task<IActionResult> GetTeamProgress([FromQuery] DateTime? mealDate)
        {
            try
            {
                return Ok(await _service.GetTeamProgress(mealDate));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTeamProgress: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

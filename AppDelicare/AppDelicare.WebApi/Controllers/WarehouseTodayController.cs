using AppDelicare.WebApi.Security;
using System.Net;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// KHO-2.2 (D-164 c, h): "Kho hôm nay" của Nhân viên kho (không gắn bảng – màn <c>#/scm-today</c> theo PermissionConvention.ControllerScreens). Chỉ đọc;
    /// thao tác trên màn gọi API sẵn có (Nhận hàng, PrepOrder/Post, MaterialIssue/PostShift, SupplierReturn, StockCount).
    /// </summary>
    public class WarehouseTodayController(IWarehouseTodayService warehouseTodayService) : BaseController
    {
        private readonly IWarehouseTodayService _service = warehouseTodayService;

        [HttpGet("GetToday")]
        public async Task<IActionResult> GetToday([FromQuery] Guid? warehouseId)
        {
            try
            {
                return Ok(await _service.GetToday(warehouseId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetToday: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-3 (D-182 a): bảng mặt hàng NCC × tiến độ (Chờ nhận → … → Đã nhập kho) của ngày (trống = hôm nay) + phiếu ngày trước còn dở.</summary>
        [HttpGet("GetIntake")]
        public async Task<IActionResult> GetIntake([FromQuery] DateTime? date, [FromQuery] Guid? warehouseId)
        {
            try
            {
                return Ok(await _service.GetIntake(date, warehouseId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetIntake: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-3.2 (D-182 i): Tình trạng kho – 4 câu hỏi (sắp hết hạn · hàng nhập kẹt · dưới ngưỡng an toàn · hao hụt / sự cố NCC). Quyền Xem màn scm-wh-status.</summary>
        [HttpGet("GetStatus")]
        [Permission("scm-wh-status", PermissionAction.View)]
        public async Task<IActionResult> GetStatus()
        {
            try
            {
                return Ok(await _service.GetStatus());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetStatus: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
        /// <summary>KHO-5.2 (D-188 c, l): cờ màn Việc kho hôm nay (Prep:Mode, kho bảo quản, Hoàn tác) + số dòng bếp nhận lệch. Xem một trong các mã màn của tab.</summary>
        [HttpGet("GetSetup")]
        [Permission("scm-today", PermissionAction.View, OrScreens = ["scm-prep", "scm-kstore", "scm-issue"])]
        public async Task<IActionResult> GetSetup()
        {
            try
            {
                return Ok(await _service.GetSetup());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSetup: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-5.2 (D-188 h): tab Xuất cho bếp – mẻ của ngày (trống = hôm nay) theo ca (trống = ca đầu còn Nháp) × nguyên liệu. Xem Xuất kho hoặc Kho bảo quản.</summary>
        [HttpGet("GetKitchenOut")]
        [Permission("scm-issue", PermissionAction.View, OrScreens = ["scm-kstore"])]
        public async Task<IActionResult> GetKitchenOut([FromQuery] DateTime? date, [FromQuery] string? shiftCode)
        {
            try
            {
                return Ok(await _service.GetKitchenOut(date, shiftCode));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetKitchenOut: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-5.2 (D-188 k): tab Đã xong – việc kho đã làm trong ngày (trống = hôm nay), theo phạm vi kho.</summary>
        [HttpGet("GetDone")]
        [Permission("scm-today", PermissionAction.View, OrScreens = ["scm-prep", "scm-kstore", "scm-issue"])]
        public async Task<IActionResult> GetDone([FromQuery] DateTime? date)
        {
            try
            {
                return Ok(await _service.GetDone(date));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDone: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

using AppDelicare.Model.Request.Custom;
using AppDelicare.WebApi.Security;
using System.Net;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// SCB-2.2 / 2.3 (D-161 d, e; D-164 d, e, f): "Kho bảo quản hôm nay" (không gắn bảng – màn <c>#/scm-kstore</c> theo PermissionFilter.ControllerScreens).
    /// Lệnh ghi nhận JSON vì có danh sách dòng lồng nhau (như AuthenticationController.Login). Đề xuất hủy / kiểm kê dùng API sẵn có (StockDisposal, StockCount).
    /// </summary>
    public class KitchenStoreController(IKitchenStoreService kitchenStoreService) : BaseController
    {
        private readonly IKitchenStoreService _service = kitchenStoreService;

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

        /// <summary>Nhận dư cuối ca: nguyên liệu dư (RETURN) + thành phẩm dư (RECEIPT mã Đã nấu) – JSON vì có danh sách dòng.</summary>
        [HttpPost("ReceiveLeftover")]
        public async Task<IActionResult> ReceiveLeftover([FromBody] KitchenLeftoverRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.ReceiveLeftover(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ReceiveLeftover: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Ghi "không có dư" cho nhiều mẻ một lần – JSON danh sách id.</summary>
        [HttpPost("MarkNoLeftover")]
        public async Task<IActionResult> MarkNoLeftover([FromBody] KitchenNoLeftoverRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.MarkNoLeftover(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MarkNoLeftover: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Cấp hàng dư cho mẻ sắp nấu (ISSUE) – JSON vì có danh sách lô.</summary>
        [HttpPost("Supply")]
        public async Task<IActionResult> Supply([FromBody] KitchenSupplyRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.Supply(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Supply: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>SCB-2.3: kết thúc mẻ – cân tỷ lệ chín (kg sơ chế vào → kg sau nấu). Quyền Sửa Mẻ sản xuất (bếp ghi).</summary>
        [Security.Permission("prod-batch", PermissionAction.Edit)]
        [HttpPost("RecordYield")]
        public async Task<IActionResult> RecordYield([FromBody] BatchYieldRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.RecordYield(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RecordYield: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-3.2 (D-182 b): Hoàn tác ngay sau thao tác (trong Ui:UndoSeconds + 20 giây, chỉ người vừa làm, chưa có bước sau) – lần nhận dư / trả dư (số chứng từ).</summary>
        [HttpPost("UndoReceive")]
        public async Task<IActionResult> UndoReceive([FromForm] string number)
        {
            try
            {
                return Ok(await _service.UndoReceive(number));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoReceive: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

using System.Net;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// KHO-2.4b (D-164 g): đề xuất hủy hàng chung cho mọi kho (không gắn bảng – nội dung ở yêu cầu duyệt STOCK_DISPOSAL). Đề xuất / xác nhận hủy: nhân viên của kho
    /// (quyền Sửa Kiểm kê hoặc Sổ kho + kho trong phạm vi – service kiểm); xem danh sách: Xem Tồn kho / Kiểm kê. Duyệt ở hộp duyệt chung (wf-inbox?type=scm-disposal).
    /// </summary>
    public class StockDisposalController(IStockDisposalService stockDisposalService) : BaseController
    {
        private readonly IStockDisposalService _service = stockDisposalService;

        /// <summary>Gửi đề xuất hủy (JSON). Ảnh tùy chọn: sau khi gửi, DocumentFile/Upload với Resource = ApprovalRequest, RecordId = id đề xuất.</summary>
        [Security.Permission("scm-disposal", PermissionAction.Add, OrActions = [PermissionAction.Edit])] // KHO-3.2 (D-182 f): mục quyền riêng Hủy hàng
        [HttpPost("Propose")]
        public async Task<IActionResult> Propose([FromBody] StockDisposalProposeRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.Propose(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Propose: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [Security.Permission("scm-disposal", PermissionAction.View, OrScreens = ["scm-inv-balance", "scm-stockcount", "scm-today", "scm-kstore"])]
        [HttpGet("GetList")]
        public async Task<IActionResult> GetList([FromQuery] string? status)
        {
            try
            {
                return Ok(await _service.GetList(status));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Nhân viên của kho xác nhận đã hủy đề xuất đã duyệt → bút toán WASTE có giá vốn.</summary>
        [Security.Permission("scm-disposal", PermissionAction.Edit)] // KHO-3.2 (D-182 f)
        [HttpPost("Confirm")]
        public async Task<IActionResult> Confirm([FromForm] StockDisposalActionRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.Confirm(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Confirm: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

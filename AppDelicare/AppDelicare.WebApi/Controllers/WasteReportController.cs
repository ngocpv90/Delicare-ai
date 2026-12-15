using System.Net;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;
using AppDelicare.WebApi.Security;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>SCB-1.5 (D-161 i – mockup M6): màn <c>dash-waste</c> "Hao hụt &amp; nhà cung cấp" (nhóm Điều hành) – chỉ đọc; Excel = quyền Xuất.</summary>
    public class WasteReportController(IWasteReportService service) : BaseController
    {
        private const string Screen = "dash-waste";
        private readonly IWasteReportService _service = service;

        /// <summary>Thẻ chỉ số, biểu đồ hao hụt sơ chế theo NCC × 6 tháng (nguyên liệu chọn), so NCC theo giá thực sau sơ chế, cảnh báo bất thường.</summary>
        [HttpGet("GetDashboard")]
        [Permission(Screen, PermissionAction.View)]
        public async Task<IActionResult> GetDashboard([FromQuery] DateTime? month, [FromQuery] Guid? ingredientId)
        {
            try
            {
                return Ok(await _service.GetDashboard(month, ingredientId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDashboard: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>SCB-4.3: định mức (công thức × suất mẻ) so với thực xuất theo nguyên liệu / món – mặc định 7 ngày, tối đa 31 ngày.</summary>
        [HttpGet("GetIssueVariance")]
        [Permission(Screen, PermissionAction.View)]
        public async Task<IActionResult> GetIssueVariance([FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate)
        {
            try
            {
                return Ok(await _service.GetIssueVariance(fromDate, toDate));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetIssueVariance: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>SCB-4.3: chênh lệch kiểm kê đã ghi sổ + hủy hàng trong tháng.</summary>
        [HttpGet("GetStockLoss")]
        [Permission(Screen, PermissionAction.View)]
        public async Task<IActionResult> GetStockLoss([FromQuery] DateTime? month)
        {
            try
            {
                return Ok(await _service.GetStockLoss(month));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetStockLoss: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Excel: Tổng hợp · So NCC · Cảnh báo · Phiếu sơ chế · Định mức vs thực xuất · Kiểm kê &amp; hủy của tháng.</summary>
        [HttpGet("Export")]
        [Permission(Screen, PermissionAction.Export)]
        public async Task<IActionResult> Export([FromQuery] DateTime? month, [FromQuery] Guid? ingredientId)
        {
            try
            {
                var result = await _service.Export(month, ingredientId);
                if (result.ResponseCode != Convert.ToInt32(HttpStatusCode.OK) || result.Data == null)
                {
                    return Ok(result);
                }
                return File(result.Data.Content, result.Data.ContentType, result.Data.FileName);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Export: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

using Microsoft.AspNetCore.Mvc;
using AppDelicare.Model.Helper;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    // XNK-1.7 (D-218 i) – làn D.
    public partial class GoodsReceiptController
    {
        /// <summary>XNK-1.7: người làm ở danh sách phiếu nhận hàng: người nhận từ NCC + người nhập kho (+ sau sơ chế) (tên, vai trò, giờ; không có dữ liệu → actor null, giao diện hiện "–"). fromDate trống = 90 ngày. Quyền Xem #/scm-gr (PermissionConvention: Get*).</summary>
        [HttpGet("GetActorList")]
        public async Task<IActionResult> GetActorList(DateTime? fromDate = null)
        {
            try
            {
                return Ok(await _service.GetActorList(fromDate));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetActorList: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

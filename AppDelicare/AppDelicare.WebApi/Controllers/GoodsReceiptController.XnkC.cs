using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using AppDelicare.WebApi.Security;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>XNK-1.5 / XNK-1.6 (làn C – D-218 b, i, m): sửa số nhận, hàng khai sai danh mục, người làm từng bước.</summary>
    public partial class GoodsReceiptController
    {
        /// <summary>XNK-1.6: sửa số nhận một dòng đã ghi sổ (NV kho / quản lý kho – quyền Sửa scm-gr), bắt buộc lý do. Bút toán điều chỉnh, không xóa bút toán cũ.</summary>
        [Permission("scm-gr", PermissionAction.Edit, OrScreens = ["scm-today"])]
        [HttpPost("AdjustReceived")]
        public async Task<IActionResult> AdjustReceived([FromForm] GoodsReceiptAdjustRequest request)
        {
            if (!ModelState.IsValid || request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.AdjustReceived(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " AdjustReceived: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>XNK-1.5: mặt hàng tươi khai sai danh mục sơ chế (quyền Xem scm-gr hoặc danh mục nguyên liệu).</summary>
        [Permission("scm-gr", PermissionAction.View, OrScreens = ["scm-ingredient", "scm-today"])]
        [HttpGet("GetCatalogProblems")]
        public async Task<IActionResult> GetCatalogProblems()
        {
            try
            {
                return Ok(await _service.GetCatalogProblems());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCatalogProblems: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>XNK-1.5: gỡ giữ lô khai sai sau khi danh mục đã khai lại – JSON (danh sách lô; trống = mọi lô đang giữ).</summary>
        [Permission("scm-gr", PermissionAction.Edit, OrScreens = ["scm-today"])]
        [HttpPost("ReleaseCatalogHold")]
        public async Task<IActionResult> ReleaseCatalogHold([FromBody] GoodsReceiptCatalogReleaseRequest request)
        {
            try
            {
                return Ok(await _service.ReleaseCatalogHold(request ?? new()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ReleaseCatalogHold: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>XNK-1.5 (D-218 i): người nhận / sửa số / cân sau sơ chế / nhập kho từng dòng (làn D dùng ở chi tiết, bản in).</summary>
        [Permission("scm-gr", PermissionAction.View, OrScreens = ["scm-today"])]
        [HttpGet("GetLineActors")]
        public async Task<IActionResult> GetLineActors(Guid id)
        {
            try
            {
                return Ok(await _service.GetLineActors(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetLineActors: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

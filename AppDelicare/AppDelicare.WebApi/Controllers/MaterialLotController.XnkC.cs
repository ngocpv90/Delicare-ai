using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>XNK-1.6 (D-218 n): đánh dấu "Đã in" chỉ khi người dùng xác nhận tem đã ra đủ.</summary>
    public partial class MaterialLotController
    {
        /// <summary>Xác nhận tem đã in đủ – cùng quyền In tem với PrintLabels.</summary>
        [Security.Permission("scm-inv-balance", PermissionAction.Print, OrScreens = ["scm-gr", "scm-prep", "scm-label", "scm-today", "scm-kstore"])]
        [HttpPost("ConfirmLabelsPrinted")]
        public async Task<IActionResult> ConfirmLabelsPrinted([FromBody] LotLabelConfirmRequest request)
        {
            try
            {
                return Ok(await _service.ConfirmLabelsPrinted(request ?? new()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ConfirmLabelsPrinted: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

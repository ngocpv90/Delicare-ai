#nullable enable
using Microsoft.AspNetCore.Mvc;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Services.Interface;
using AppDelicare.WebApi.Security;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// SCB-4.1 / 4.2 (D-161 j): chuẩn hao hụt (màn Điều hành › Hao hụt &amp; nhà cung cấp, tab Chuẩn hao hụt). Không có Thêm / Sửa / Xóa tay:
    /// chuẩn chỉ ghi khi lãnh đạo duyệt đề xuất (Phê duyệt › Chuẩn hao hụt).
    /// </summary>
    public class WasteStandardController(IWasteStandardService service) : BaseController
    {
        private readonly IWasteStandardService _service = service;

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll([FromQuery] WasteStandardSearchRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetAll(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAll: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>SCB-4.2: số liệu đề xuất chuẩn (trung vị, MAD, số phiếu của Waste:StandardDays ngày) + chuẩn đang áp dụng + dải.</summary>
        [HttpGet("GetProposal")]
        public async Task<IActionResult> GetProposal(string? stage, Guid? ingredientId)
        {
            try
            {
                return Ok(await _service.GetProposal(stage, ingredientId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetProposal: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>SCB-4.2: gửi đề xuất chuẩn – [FromBody] vì có danh sách dòng lồng nhau. Quyền Thêm trên dash-waste (Mua hàng).</summary>
        [HttpPost("Propose")]
        [Permission("dash-waste", PermissionAction.Add)]
        public async Task<IActionResult> Propose([FromBody] WasteStandardProposeRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Propose(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Propose: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpGet("GetById")]
        public async Task<IActionResult> GetById(Guid id)
        {
            try
            {
                return Ok(await _service.GetById(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetById: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpGet("GetAllData")]
        public IActionResult GetAllData()
        {
            try
            {
                return Ok(_service.GetAllData());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAllData: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

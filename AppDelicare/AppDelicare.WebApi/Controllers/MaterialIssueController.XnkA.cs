using Microsoft.AspNetCore.Mvc;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>XNK-1.1 / 1.2 (làn A – Xuất kho): chạy bù phiếu xuất ca, ghi sổ theo kho, giảm suất sau chốt. Quyền Sửa trên scm-issue.</summary>
    public partial class MaterialIssueController
    {
        /// <summary>XNK-1.2 (D-218 c): chạy bù phiếu xuất ca của ngày (giữ chỗ + thêm phần thiếu đang có tồn) – màn Xuất cho bếp gọi khi mở.</summary>
        [HttpPost("SyncShiftIssues")]
        [AppDelicare.WebApi.Security.Permission("scm-issue", PermissionAction.Edit)]
        public async Task<IActionResult> SyncShiftIssues([FromForm] XnkShiftSyncRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SyncShiftIssues(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SyncShiftIssues: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>XNK-1.2 (D-218 d): ghi sổ phiếu xuất ca Nháp của một kho trong nhóm kế hoạch × ca.</summary>
        [HttpPost("PostShiftByWarehouse")]
        [AppDelicare.WebApi.Security.Permission("scm-issue", PermissionAction.Edit)]
        public async Task<IActionResult> PostShiftByWarehouse([FromForm] XnkShiftPostRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.PostShiftByWarehouse(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PostShiftByWarehouse: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-FIX-2.1 a (D-222 b): quét tem một lần cho cả ca – lô áp cho mọi phiếu xuất ca Nháp cùng nguyên liệu, một transaction.</summary>
        [HttpPost("ScanShiftLot")]
        [AppDelicare.WebApi.Security.Permission("scm-issue", PermissionAction.Edit)]
        public async Task<IActionResult> ScanShiftLot([FromForm] XnkShiftScanRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ScanShiftLot(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ScanShiftLot: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-FIX-2.1 d (D-222 b): hủy cả lần xuất của ca – kiểm hết trước, một phiếu không hủy được thì không hủy phiếu nào.</summary>
        [HttpPost("CancelShift")]
        [AppDelicare.WebApi.Security.Permission("scm-issue", PermissionAction.Edit)]
        public async Task<IActionResult> CancelShift([FromForm] XnkShiftCancelRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.CancelShift(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CancelShift: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>XNK-1.1 (D-218 f): ca đã giảm suất sau chốt – Lấy số mới (Keep = false) / Giữ số cũ (Keep = true).</summary>
        [HttpPost("ResolveShiftDecrease")]
        [AppDelicare.WebApi.Security.Permission("scm-issue", PermissionAction.Edit)]
        public async Task<IActionResult> ResolveShiftDecrease([FromForm] XnkShiftDecreaseRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ResolveShiftDecrease(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ResolveShiftDecrease: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

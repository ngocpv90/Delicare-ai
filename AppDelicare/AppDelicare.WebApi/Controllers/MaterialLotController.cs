using Microsoft.AspNetCore.Mvc;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Services.Interface;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    public partial class MaterialLotController(IMaterialLotService service) : BaseController
    {
        private readonly IMaterialLotService _service = service;

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll([FromQuery] MaterialLotSearchRequest request)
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

        [HttpPost("Insert")]
        public async Task<IActionResult> Insert([FromForm] MaterialLotRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Save(request, ConstantHelper.TypeSave.Insert));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Insert: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPut("Update")]
        public async Task<IActionResult> Update([FromForm] MaterialLotRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Save(request, ConstantHelper.TypeSave.Update));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Update: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpDelete("Delete")]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                MaterialLotRequest request = new()
                {
                    Id = id
                };
                return Ok(await _service.Save(request, ConstantHelper.TypeSave.Delete));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Delete: ", ex.ToString()));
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

        /// <summary>T16: tạm giữ lô (Available → OnHold), lý do bắt buộc – lô tạm giữ bị chặn xuất. MENU-5.2 (D-79): quyền Duyệt "Phê duyệt › Giữ / thả lô" (QA).</summary>
        [Security.Permission("scm-lot", PermissionAction.Approve)]
        [HttpPost("Hold")]
        public async Task<IActionResult> Hold([FromForm] MaterialLotHoldRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Hold(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Hold: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T16: mở lô tạm giữ (OnHold → Available). MENU-5.2 (D-79): quyền Duyệt scm-lot – kho không tự thả lô QA giữ.</summary>
        [Security.Permission("scm-lot", PermissionAction.Approve)]
        [HttpPost("Release")]
        public async Task<IActionResult> Release([FromForm] MaterialLotHoldRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Release(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Release: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>BE2.1 (spec 7.5 GET lots): lô + tồn, hạn dùng, bị chặn; lọc nguyên liệu / NCC / trạng thái / QC / sắp hết hạn.</summary>
        [HttpGet("GetList")]
        public async Task<IActionResult> GetList([FromQuery] MaterialLotListRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetList(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6 (D-80): trang chi tiết toàn màn – quyền Xem scm-lot (PermissionConvention: Get* = Xem).</summary>
        [HttpGet("GetOverview")]
        public async Task<IActionResult> GetOverview(Guid id)
        {
            try
            {
                return Ok(await _service.GetOverview(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetOverview: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>BE2.1 (spec 7.5 trace): truy xuất xuôi lô → phiếu xuất → lệnh SX → mẻ → đóng gói → đơn → đơn giao → khách (+ nguồn gốc lô).</summary>
        [HttpGet("Trace")]
        public async Task<IActionResult> Trace(Guid id)
        {
            try
            {
                return Ok(await _service.Trace(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Trace: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>BE2.4 (spec 7.5 LotExpiryJob – D-45 thao tác tay): lô hết hạn → Hết hạn + WASTE toàn bộ tồn; Preview = chỉ liệt kê.</summary>
        [HttpPost("ProcessExpired")]
        public async Task<IActionResult> ProcessExpired([FromForm] MaterialLotExpireRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ProcessExpired(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ProcessExpired: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-FIX-1.2 (D-220): QA kết luận lô quá hạn khi đang sơ chế (Dùng được → hạn mới; Không dùng → hủy 1 lần). Quyền Sửa Hậu kiểm QA.</summary>
        [Security.Permission("qc-review", PermissionAction.Edit)]
        [HttpPost("DecideExpiry")]
        public async Task<IActionResult> DecideExpiry([FromForm] MaterialLotExpiryDecideRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.DecideExpiry(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DecideExpiry: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
        /// <summary>LOT-TAG-1 (D-152 e): tra lô theo mã / link QR (route /l/&lt;mã lô&gt;, ô quét Xuất / Kiểm kê / Chuyển kho). Quyền Xem lô hoặc màn kho liên quan.</summary>
        [Security.Permission("scm-inv-balance", PermissionAction.View, OrScreens = ["scm-issue", "scm-stockcount", "scm-gr", "scm-transfer", "scm-today", "scm-kstore", "scm-disposal", "scm-supplier-return"])] // KHO-FIX-2.7: quét ở các việc kho + Quét tìm lô
        [HttpGet("GetByCode")]
        public async Task<IActionResult> GetByCode(string? code)
        {
            try
            {
                return Ok(await _service.GetByCode(code));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetByCode: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>LOT-TAG-1: xem trước nội dung tem (JSON { listItem:[{ materialLotId, copies }], baseUrl }). Quyền In lô / Nhận hàng / Tồn kho.</summary>
        /// <summary>KHO-2.3 (D-164 k): Chờ in tem (tab pending) / Đã in hôm nay (tab printed) – nhóm theo phiên, lọc nguồn / kho / từ khóa.</summary>
        [Security.Permission("scm-label", PermissionAction.View, OrScreens = ["scm-inv-balance", "scm-today", "scm-kstore"])]
        [HttpGet("GetLabelQueue")]
        public async Task<IActionResult> GetLabelQueue([FromQuery] string? tab, [FromQuery] string? source, [FromQuery] Guid? warehouseId, [FromQuery] string? keyword)
        {
            try
            {
                return Ok(await _service.GetLabelQueue(tab, source, warehouseId, keyword));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetLabelQueue: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
        [Security.Permission("scm-inv-balance", PermissionAction.Print, OrScreens = ["scm-gr", "scm-prep", "scm-label", "scm-today", "scm-kstore"])] // SCB-1.4 + KHO-3.2: in tem ở Kho hôm nay / Kho bảo quản
        [HttpPost("GetLabels")]
        public async Task<IActionResult> GetLabels([FromBody] AppDelicare.Model.Model.LotLabelRequest request)
        {
            try
            {
                return Ok(await _service.GetLabels(request ?? new()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetLabels: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>LOT-TAG-1 (D-152 c, d): PDF tem lô 50 × 30 mm (mỗi tem 1 trang, máy in nhiệt). Lỗi → JSON { responseCode, responseMessage }.</summary>
        [Security.Permission("scm-inv-balance", PermissionAction.Print, OrScreens = ["scm-gr", "scm-prep", "scm-label", "scm-today", "scm-kstore"])] // SCB-1.4 + KHO-3.2: in tem ở Kho hôm nay / Kho bảo quản
        [HttpPost("PrintLabels")]
        public async Task<IActionResult> PrintLabels([FromBody] AppDelicare.Model.Model.LotLabelRequest request)
        {
            try
            {
                var result = await _service.PrintLabels(request ?? new());
                if (result.ResponseCode != 200 || result.Data == null)
                {
                    return Ok(result);
                }
                return File(result.Data.Content, result.Data.ContentType, result.Data.FileName);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PrintLabels: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

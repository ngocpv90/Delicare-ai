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
    public class PurchaseRequestController(IPurchaseRequestService service) : BaseController
    {
        private const string PurchaseSlipScreen = "scm-purchase";
        private const string PurchaseSlipApproval = "wf-inbox?type=scm-pm";
        private readonly IPurchaseRequestService _service = service;

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll([FromQuery] PurchaseRequestSearchRequest request)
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

        /// <summary>UI-6.18 A (D-99): tạo đề nghị mua kèm dòng (số / ngày lập / người đề nghị máy chủ điền, Nháp; Submit = gửi duyệt luôn). JSON. Quyền Thêm.</summary>
        [HttpPost("Create")]
        // KHO-4.6 (D-187 i): NV kho (quyền Thêm Kiểm kê) lập yêu cầu mua Nháp từ Tồn kho / Kho hôm nay – service không cho gửi duyệt nếu thiếu quyền Thêm Mua hàng.
        [Security.Permission(PurchaseSlipScreen, PermissionAction.Add, OrScreens = ["scm-stockcount"])]
        public async Task<IActionResult> Create([FromBody] AppDelicare.Model.Request.Custom.PurchaseRequestCreateRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.CreateWithLines(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Create: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.18 A: sửa dòng đề nghị Nháp (thay toàn bộ dòng). JSON. Quyền Sửa.</summary>
        [HttpPost("UpdateLines")]
        public async Task<IActionResult> UpdateLines([FromBody] AppDelicare.Model.Request.Custom.PurchaseRequestUpdateLinesRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.UpdateLines(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UpdateLines: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.18 C: gợi ý NCC (≤ 3 thẻ, NCC gợi ý, lý do) + tồn hiện tại cho các dòng đang nhập. JSON (POST đọc). Quyền Xem.</summary>
        [HttpPost("GetSupplierSuggestion")]
        public async Task<IActionResult> GetSupplierSuggestion([FromBody] AppDelicare.Model.Request.Custom.SupplierSuggestRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.GetSupplierSuggestion(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSupplierSuggestion: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("Insert")]
        public async Task<IActionResult> Insert([FromForm] PurchaseRequestRequest request)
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
        public async Task<IActionResult> Update([FromForm] PurchaseRequestRequest request)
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
                PurchaseRequestRequest request = new()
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

        /// <summary>UI-6 (D-80): trang chi tiết toàn màn – quyền Xem scm-pr (PermissionConvention: Get* = Xem).</summary>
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

        /// <summary>T15: chi tiết đề nghị mua – dòng + NCC gợi ý + tiền ước tính + PO đã lập.</summary>
        [HttpGet("GetDetail")]
        public async Task<IActionResult> GetDetail(Guid id)
        {
            try
            {
                return Ok(await _service.GetDetail(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDetail: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T15 (spec 7.2 convert-to-po): lập PO Nháp theo NCC gợi ý (mỗi NCC 1 PO), đề nghị → Đã lập PO. Quyền Sửa scm-pr.</summary>
        [HttpPost("ConvertToPurchaseOrder")]
        public async Task<IActionResult> ConvertToPurchaseOrder([FromForm] PurchaseRequestConvertRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ConvertToPurchaseOrder(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ConvertToPurchaseOrder: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>PM-1.1 (D-180 c): lập phiếu mua (nhiều ngày giao, nhiều NCC) → Chờ duyệt một cấp (Phê duyệt › Phiếu mua). [FromBody] vì có danh sách dòng.</summary>
        [Security.Permission(PurchaseSlipScreen, PermissionAction.Add)]
        [HttpPost("CreateSlip")]
        public async Task<IActionResult> CreateSlip([FromBody] PurchaseSlipCreateRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.CreateSlip(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateSlip: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>PM-1.1: tab "Phiếu mua" – danh sách phiếu (Mua hàng xem / người duyệt xem).</summary>
        [Security.Permission(PurchaseSlipScreen, PermissionAction.View, OrScreens = [PurchaseSlipApproval])]
        [HttpGet("GetSlips")]
        public async Task<IActionResult> GetSlips([FromQuery] PurchaseSlipSearchRequest request)
        {
            try
            {
                return Ok(await _service.GetSlips(request ?? new PurchaseSlipSearchRequest()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSlips: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MH-1.8 (D-217 j): đề nghị mua hàng của kho – Mua hàng › Đề nghị từ kho (Xem Mua hàng) và Việc kho hôm nay (Xem Kho hôm nay / Thêm Kiểm kê).
        /// [FromBody] (danh sách dòng lọc).</summary>
        [Security.Permission(PurchaseSlipScreen, PermissionAction.View, OrScreens = ["scm-today", "scm-stockcount"])]
        [HttpPost("GetStoreRequests")]
        public async Task<IActionResult> GetStoreRequests([FromBody] AppDelicare.Model.Model.StoreRequestSearchRequest request)
        {
            try
            {
                return Ok(await _service.GetStoreRequests(request ?? new()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetStoreRequests: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MH-1.8: kinh doanh từ chối đề nghị của kho – Sửa Mua hàng. [FromBody] (danh sách dòng).</summary>
        [Security.Permission(PurchaseSlipScreen, PermissionAction.Edit)]
        [HttpPost("RejectStoreRequest")]
        public async Task<IActionResult> RejectStoreRequest([FromBody] AppDelicare.Model.Model.StoreRequestRejectRequest request)
        {
            if (request == null)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                return Ok(await _service.RejectStoreRequest(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RejectStoreRequest: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MH-1.6 (D-217 c): số trên tab màn Mua hàng.</summary>
        [Security.Permission(PurchaseSlipScreen, PermissionAction.View, OrScreens = [PurchaseSlipApproval])]
        [HttpGet("GetSlipTabs")]
        public async Task<IActionResult> GetSlipTabs()
        {
            try
            {
                return Ok(await _service.GetSlipTabs());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSlipTabs: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>PM-1.1: chi tiết phiếu – nhóm NCC × ngày giao, quyết định từng nhóm, đơn mua sinh ra.</summary>
        [Security.Permission(PurchaseSlipScreen, PermissionAction.View, OrScreens = [PurchaseSlipApproval])]
        [HttpGet("GetSlip")]
        public async Task<IActionResult> GetSlip(Guid id)
        {
            try
            {
                return Ok(await _service.GetSlip(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSlip: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>PM-1.2 (D-180 d): duyệt / từ chối cả phiếu hoặc từng nhóm NCC × ngày giao (từ chối bắt buộc lý do). [FromBody] vì có danh sách nhóm.</summary>
        [Security.SkipPermission] // PM-1.2: quyền duyệt = mục #/wf-inbox?type=scm-pm (AllowEdit), kiểm trong service (CanDecideAsync) + engine
        [HttpPost("DecideSlip")]
        public async Task<IActionResult> DecideSlip([FromBody] PurchaseSlipDecideRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.DecideSlip(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DecideSlip: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>BE2.3 (D-46): Nháp → Chờ duyệt (ApprovalRequest PURCHASE_REQUEST 2 cấp: scm-pr-l1 → scm-pr-l2). Quyền Sửa scm-pr.</summary>
        [HttpPost("Submit")]
        public async Task<IActionResult> Submit([FromForm] PurchaseActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Submit(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Submit: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>
        /// BE2.3 (D-46): duyệt **cấp đang chờ** qua engine – quyền Duyệt = mục #/wf-inbox?type=scm-pr-l1 (cấp 1) / scm-pr-l2 (cấp 2); mục phụ thuộc cấp nên
        /// engine (ApprovalRequestService.Decide) kiểm, không gắn cứng 1 màn hình ở filter (như PurchaseOrder/Approve).
        /// </summary>
        [Security.SkipPermission] // BE2.3: quyền duyệt kiểm trong engine theo cấp đang chờ (scm-pr-l1 / scm-pr-l2)
        [HttpPost("Approve")]
        public async Task<IActionResult> Approve([FromForm] PurchaseActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Decide(request, true));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Approve: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>BE2.3 (D-46): từ chối ở cấp đang chờ (lý do bắt buộc) – đề nghị về Nháp kèm lý do.</summary>
        [Security.SkipPermission] // BE2.3: quyền duyệt kiểm trong engine theo cấp đang chờ (scm-pr-l1 / scm-pr-l2)
        [HttpPost("Reject")]
        public async Task<IActionResult> Reject([FromForm] PurchaseActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Decide(request, false));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Reject: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T15: hủy đề nghị Nháp / Đã duyệt (lý do bắt buộc).</summary>
        [HttpPost("Cancel")]
        public async Task<IActionResult> Cancel([FromForm] PurchaseCancelRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Cancel(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Cancel: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

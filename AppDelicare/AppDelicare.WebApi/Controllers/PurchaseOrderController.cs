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
    public class PurchaseOrderController(IPurchaseOrderService service, IQcBookService book, AppDelicare.Services.Implement.IReceivingService receiving, IPrintService print) : BaseController
    {
        private readonly IQcBookService _book = book;
        private readonly AppDelicare.Services.Implement.IReceivingService _receiving = receiving;
        private readonly IPrintService _print = print;
        private readonly IPurchaseOrderService _service = service;

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll([FromQuery] PurchaseOrderSearchRequest request)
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

        /// <summary>UI-6.18 D (D-99): dòng đề nghị đã duyệt cần chọn NCC (≤ 3 thẻ NCC) + PO chưa gửi + 4 chỉ số. Quyền Xem.</summary>
        [HttpGet("GetSupplierPickBoard")]
        public async Task<IActionResult> GetSupplierPickBoard([FromQuery] AppDelicare.Model.Model.SupplierPickBoardRequest request)
        {
            try
            {
                return Ok(await _service.GetSupplierPickBoard(request ?? new()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSupplierPickBoard: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.18 D: lập PO từ các dòng đã chọn NCC (mỗi NCC 1 PO; đủ 3 điều kiện tự duyệt, không thì gửi duyệt). JSON. Quyền Thêm.</summary>
        [HttpPost("CreateFromPick")]
        public async Task<IActionResult> CreateFromPick([FromBody] AppDelicare.Model.Request.Custom.PurchasePickCreateRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.CreateFromPick(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateFromPick: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.18 D: gửi nhiều PO Đã duyệt cho NCC một lần. JSON. Quyền Sửa.</summary>
        [HttpPost("SendMany")]
        public async Task<IActionResult> SendMany([FromBody] AppDelicare.Model.Request.Custom.PurchaseOrderSendManyRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.SendMany(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SendMany: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpPost("Insert")]
        public async Task<IActionResult> Insert([FromForm] PurchaseOrderRequest request)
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
        public async Task<IActionResult> Update([FromForm] PurchaseOrderRequest request)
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
                PurchaseOrderRequest request = new()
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

        /// <summary>UI-6 (D-80): trang chi tiết toàn màn – quyền Xem scm-po (PermissionConvention: Get* = Xem).</summary>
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

        /// <summary>T15: chi tiết PO – dòng + đã nhận / đang chờ / còn lại, phiếu nhập, yêu cầu duyệt đang chờ, thao tác được phép.
        /// MH-1.6 (D-217 c): Mua hàng › chi tiết phiếu đọc dòng đơn để Báo thiếu / Báo giảm (quyền Xem scm-po hoặc scm-purchase).</summary>
        [Security.Permission("scm-po", PermissionAction.View, OrScreens = ["scm-purchase"])]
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

        /// <summary>T15: sửa toàn bộ dòng PO Nháp, tính lại tổng tiền. JSON body vì có danh sách dòng lồng nhau.</summary>
        [HttpPut("UpdateLines")]
        public async Task<IActionResult> UpdateLines([FromBody] PurchaseOrderUpdateLinesRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.UpdateLines(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UpdateLines: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T15: Nháp → Chờ duyệt (ApprovalRequest PURCHASE_ORDER, 1 cấp) hoặc tự duyệt dưới ngưỡng cấu hình.</summary>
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
        /// T15: duyệt PO qua engine T12 – quyền Duyệt = mục menu #/wf-inbox?type=scm-po (D-31). T15.1: PO ≥ ngưỡng GĐ → mục #/wf-inbox?type=scm-po-director;
        /// mục quyền phụ thuộc tổng tiền của PO nên engine (ApprovalRequestService.Decide) kiểm, không gắn cứng 1 màn hình ở filter (như ApprovalRequest/Decide).
        /// </summary>
        [Security.SkipPermission] // T15.1: quyền duyệt kiểm trong engine theo tổng tiền PO (scm-po / scm-po-director)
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

        /// <summary>T15: từ chối PO (lý do bắt buộc) qua engine T12 – PO về Nháp.</summary>
        [Security.SkipPermission] // T15.1: quyền duyệt kiểm trong engine theo tổng tiền PO (scm-po / scm-po-director)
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

        /// <summary>T15: Đã duyệt → Đã gửi NCC.</summary>
        [HttpPost("Send")]
        public async Task<IActionResult> Send([FromForm] PurchaseActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Send(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Send: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KD-1.6 (D-165 l): tin đặt hàng soạn sẵn để sao chép gửi NCC (Zalo / email) + liên hệ NCC + trạng thái gửi / xác nhận.</summary>
        [HttpGet("GetSendText")]
        public async Task<IActionResult> GetSendText(Guid id)
        {
            try
            {
                return Ok(await _service.GetSendText(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSendText: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KD-1.6: "Sao chép &amp; ghi đã gửi" – kênh (ZALO / PHONE / EMAIL / OTHER), người, giờ; Đã duyệt → Đã gửi NCC. Quyền Sửa.</summary>
        [Security.Permission("scm-purchase", PermissionAction.Edit, OrScreens = ["scm-po"])] // PM-1 (D-180 e): thao tác gửi / NCC xác nhận ở màn Mua hàng › Gửi NCC (Đơn mua chỉ còn tra cứu)
        [HttpPost("MarkSent")]
        public async Task<IActionResult> MarkSent([FromForm] AppDelicare.Model.Request.Custom.PurchaseOrderMarkSentRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.MarkSent(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MarkSent: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KD-1.7 s5: giảm số lượng dòng đơn mua đã gửi NCC (chưa nhận hàng), lý do bắt buộc, không duyệt. Quyền Sửa.</summary>
        [Security.Permission("scm-purchase", PermissionAction.Edit, OrScreens = ["scm-po"])] // PM-1 (D-180 e): thao tác gửi / NCC xác nhận ở màn Mua hàng › Gửi NCC (Đơn mua chỉ còn tra cứu)
        [HttpPost("DecreaseLine")]
        public async Task<IActionResult> DecreaseLine([FromForm] AppDelicare.Model.Request.Custom.PurchaseOrderLineDecreaseRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.DecreaseLine(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DecreaseLine: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KD-1.6: ghi "NCC đã xác nhận" đơn đã gửi. Quyền Sửa.</summary>
        [Security.Permission("scm-purchase", PermissionAction.Edit, OrScreens = ["scm-po"])] // PM-1 (D-180 e): thao tác gửi / NCC xác nhận ở màn Mua hàng › Gửi NCC (Đơn mua chỉ còn tra cứu)
        [HttpPost("MarkSupplierConfirmed")]
        public async Task<IActionResult> MarkSupplierConfirmed([FromForm] PurchaseActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.MarkSupplierConfirmed(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MarkSupplierConfirmed: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>PREP-2.1 (D-194 gói 4): chuyển đổi một lần – đơn mua "Nhận một phần" chỉ còn số lẻ → Đã nhận đủ (DryRun mặc định true).</summary>
        [HttpPost("SettleRemainders")]
        [Security.Permission("scm-po", PermissionAction.Edit)]
        public async Task<IActionResult> SettleRemainders([FromForm] PrepRepairRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SettleRemainders(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SettleRemainders: ", ex.ToString()));
                return StatusCode(500, ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T15: hủy PO chưa có phiếu nhập (lý do bắt buộc). MH-1.6 (D-217 c): "Đóng đơn" NCC không giao (chưa nhận gì) ở chi tiết phiếu mua.</summary>
        [Security.Permission("scm-purchase", PermissionAction.Edit, OrScreens = ["scm-po"])]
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

        /// <summary>T15: Nhận một phần / Đã nhận đủ → Đóng. MH-1.6 (D-217 c): đóng đơn ngay ở chi tiết phiếu mua (màn Mua hàng).</summary>
        [Security.Permission("scm-purchase", PermissionAction.Edit, OrScreens = ["scm-po"])]
        [HttpPost("Close")]
        public async Task<IActionResult> Close([FromForm] PurchaseActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Close(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Close: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MH-1.6 (D-217 c): Hẹn lại ngày giao – chỉ đổi ngày giao dự kiến, bắt buộc lý do (AuditChange tự ghi). Màn Mua hàng › chi tiết phiếu.</summary>
        [Security.Permission("scm-purchase", PermissionAction.Edit, OrScreens = ["scm-po"])]
        [HttpPost("Reschedule")]
        public async Task<IActionResult> Reschedule([FromForm] AppDelicare.Model.Request.Custom.PurchaseOrderRescheduleRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Reschedule(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Reschedule: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>PM-1.3 (D-180 e): tab "Gửi NCC" màn Mua hàng – nhóm NCC × ngày giao cần gửi (Đơn mới / Đơn bổ sung / Báo giảm) + đã gửi chờ NCC xác nhận.</summary>
        [Security.Permission("scm-purchase", PermissionAction.View)]
        [HttpGet("GetSendBoard")]
        public async Task<IActionResult> GetSendBoard()
        {
            try
            {
                return Ok(await _service.GetSendBoard());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSendBoard: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>PM-1.3: tin gộp gửi NCC cho cả nhóm (sao chép Zalo / email).</summary>
        [Security.Permission("scm-purchase", PermissionAction.View)]
        [HttpGet("GetGroupSendText")]
        public async Task<IActionResult> GetGroupSendText([FromQuery] List<Guid> ids)
        {
            try
            {
                return Ok(await _service.GetGroupSendText(ids));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetGroupSendText: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>PM-1.3: Excel mẫu gửi NCC cho cả nhóm NCC × ngày giao.</summary>
        [Security.Permission("scm-purchase", PermissionAction.Export)]
        [HttpGet("ExportGroup")]
        public async Task<IActionResult> ExportGroup([FromQuery] List<Guid> ids)
        {
            try
            {
                var result = await _service.ExportGroup(ids);
                if (result.ResponseCode != Convert.ToInt32(HttpStatusCode.OK))
                {
                    return Ok(result);
                }
                return File(result.Data.File, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Data.Name);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportGroup: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>PM-1.3: ghi đã gửi cả nhóm (kênh + ghi chú). [FromBody] vì có danh sách đơn.</summary>
        [Security.Permission("scm-purchase", PermissionAction.Edit)]
        [HttpPost("MarkSentGroup")]
        public async Task<IActionResult> MarkSentGroup([FromBody] PurchaseSendGroupRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.MarkSentGroup(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MarkSentGroup: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>PM-1.3: NCC báo thiếu một dòng đơn đã gửi – phần thiếu hiện lại trên kế hoạch mua.</summary>
        [Security.Permission("scm-purchase", PermissionAction.Edit)]
        [HttpPost("SupplierShort")]
        public async Task<IActionResult> SupplierShort([FromForm] PurchaseSupplierShortRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SupplierShort(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SupplierShort: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T15: in Đơn đặt hàng NCC (.xlsx) – quyền Xuất scm-po.</summary>
        [HttpGet("ExportOrder")]
        public async Task<IActionResult> ExportOrder(Guid id)
        {
            try
            {
                var result = await _service.ExportOrder(id);
                if (result.ResponseCode != Convert.ToInt32(HttpStatusCode.OK) || result.Data == null)
                {
                    return Ok(result);
                }
                return File(result.Data, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Don_dat_hang_{id:N}.xlsx");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportOrder: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.50 (D-132): thẻ NCC hẹn giao (≤ ngày xem, còn dòng chờ) + 4 chỉ số màn Nhận hàng. Quyền Xem scm-gr.</summary>
        [Security.Permission("scm-gr", PermissionAction.View)]
        [HttpGet("GetDueBySupplier")]
        public async Task<IActionResult> GetDueBySupplier(DateTime? date)
        {
            try
            {
                return Ok(await _receiving.GetDueBySupplier(date));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDueBySupplier: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
        /// <summary>UI-6.50 (D-132): gói nhận gộp – mọi đơn còn mở của NCC (supplierId | purchaseOrderId (QR DOC_PO_) | keyword: tên NCC / số đơn / số hóa đơn NCC), dòng theo nguyên liệu. Quyền Xem scm-gr.</summary>
        [Security.Permission("scm-gr", PermissionAction.View)]
        [HttpGet("GetReceivingBundle")]
        public async Task<IActionResult> GetReceivingBundle(Guid? supplierId, Guid? purchaseOrderId, string? keyword, DateTime? date)
        {
            try
            {
                return Ok(await _receiving.GetReceivingBundle(supplierId, purchaseOrderId, keyword, date));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetReceivingBundle: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
        /// <summary>UI-6.50 (D-132): Excel "Phiếu giao hàng" gửi NCC (1 đơn mua hoặc mọi đơn còn mở của NCC). Quyền Xem scm-gr.</summary>
        [Security.Permission("scm-gr", PermissionAction.View)]
        [HttpGet("DeliveryNoteTemplate")]
        public async Task<IActionResult> DeliveryNoteTemplate(Guid? supplierId, Guid? purchaseOrderId)
        {
            try
            {
                var result = await _receiving.DeliveryNoteTemplate(supplierId, purchaseOrderId);
                if (result.ResponseCode != Convert.ToInt32(HttpStatusCode.OK) || result.Data == null)
                {
                    return Ok(result);
                }
                return File(result.Data.Content, result.Data.ContentType, result.Data.FileName);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DeliveryNoteTemplate: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
        /// <summary>UI-6.50 (D-132): đọc Excel phiếu giao NCC (form: file, supplierId) → dòng điền form nhận hàng; không lưu tệp. Quyền Thêm scm-gr.</summary>
        [Security.Permission("scm-gr", PermissionAction.Add)]
        [HttpPost("ParseDeliveryNote")]
        public async Task<IActionResult> ParseDeliveryNote(IFormFile? file, [FromForm] Guid supplierId)
        {
            try
            {
                if (file == null || !Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(ConstantHelper.Message.FileCorrectFormat);
                }
                await using var stream = file.OpenReadStream();
                using var copy = new MemoryStream();
                await stream.CopyToAsync(copy);
                copy.Position = 0;
                return Ok(await _receiving.ParseDeliveryNote(supplierId, copy));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ParseDeliveryNote: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
        /// <summary>UI-6.50 (D-132 h): in đơn đặt hàng (bản gửi NCC – pdf mặc định / xlsx / docx) có QR mở bot nhận hàng (start=DOC_PO_&lt;Id&gt;). Quyền Xem scm-po (MH-1.6: hoặc Xem Mua hàng – nút PDF ở chi tiết phiếu mua).</summary>
        [Security.Permission("scm-po", PermissionAction.View, OrScreens = ["scm-purchase"])]
        [HttpGet("Print")]
        public async Task<IActionResult> Print(Guid id, string? format = null)
        {
            try
            {
                var result = await _print.Print("PURCHASE_ORDER", id, format);
                if (result.ResponseCode != Convert.ToInt32(HttpStatusCode.OK) || result.Data == null)
                {
                    return Ok(result);
                }
                return File(result.Data.Content, result.Data.ContentType, result.Data.FileName);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Print: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.29 (D-110): đơn mua đến hạn nhận cho màn "Nhận hàng" – quyền Xem scm-gr (kho không cần quyền Đơn mua).</summary>
        [Security.Permission("scm-gr", PermissionAction.View)]
        [HttpGet("GetDueForReceiving")]
        public async Task<IActionResult> GetDueForReceiving(DateTime? date)
        {
            try
            {
                return Ok(await _book.GetDueForReceiving(date));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDueForReceiving: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

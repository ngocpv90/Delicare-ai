using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using AppDelicare.WebApi.Security;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// SCB-1.4 (D-161 c): phiếu sơ chế – màn <c>scm-prep</c> "Sơ chế hôm nay" (máy tính bảng khu sơ chế). Lập phiếu từ phiếu nhập: GoodsReceipt/SendToPrep (SCB-1.3).
    /// Quyền theo PermissionConvention (Get* = Xem, còn lại = Sửa).
    /// </summary>
    public class PrepOrderController(IPrepOrderService service) : BaseController
    {
        private readonly IPrepOrderService _service = service;

        /// <summary>Màn Sơ chế hôm nay: chip Chờ cân sau / Đã nhập kho / Thiếu số cân + thẻ phiếu (ngày trống = hôm nay).</summary>
        [HttpGet("GetBoard")]
        public async Task<IActionResult> GetBoard([FromQuery] DateTime? date, [FromQuery] Guid? warehouseId)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetBoard(date, warehouseId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBoard: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Chi tiết phiếu sơ chế: dòng theo NCC / lô, hao hụt, chia NCC, TB 30 ngày.</summary>
        [HttpGet("GetDetail")]
        public async Task<IActionResult> GetDetail(Guid id)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetDetail(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDetail: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Danh sách phiếu sơ chế (lọc kho / nguyên liệu / trạng thái / ngày).</summary>
        [HttpGet("GetList")]
        public async Task<IActionResult> GetList([FromQuery] PrepOrderListRequest request)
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

        /// <summary>Ghi số cân sau (chưa nhập kho). JSON vì có danh sách dòng khi đo đối chứng.</summary>
        [HttpPost("SetOutput")]
        public async Task<IActionResult> SetOutput([FromBody] PrepOrderOutputRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SetOutput(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SetOutput: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Nhập kho phiếu sơ chế (FULL: xuất lô thô + nhập lô Đã sơ chế; MEASURE: chỉ ghi số). JSON vì có danh sách dòng khi đo đối chứng.</summary>
        [HttpPost("Post")]
        [Permission("scm-prep", PermissionAction.Edit, OrScreens = ["scm-today"])]
        public async Task<IActionResult> Post([FromBody] PrepOrderOutputRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Post(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Post: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Hủy phiếu sơ chế Nháp (lý do bắt buộc).</summary>
        [HttpPost("Cancel")]
        public async Task<IActionResult> Cancel([FromForm] PrepOrderCancelRequest request)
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

        /// <summary>SCB-1.4b (D-162 e): quét tem lô thô → thêm vào phiếu Nháp hôm nay (cùng nguyên liệu + kho) hoặc lập phiếu mới. Lập phiếu = quyền Thêm.</summary>
        [HttpPost("ScanLot")]
        [Permission("scm-prep", PermissionAction.Add)]
        public async Task<IActionResult> ScanLot([FromForm] PrepOrderScanLotRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ScanLot(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ScanLot: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Thêm lô thô vào phiếu Nháp.</summary>
        [HttpPost("AddLine")]
        public async Task<IActionResult> AddLine([FromForm] PrepOrderAddLineRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.AddLine(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " AddLine: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Bỏ 1 dòng khỏi phiếu Nháp.</summary>
        [HttpPost("RemoveLine")]
        public async Task<IActionResult> RemoveLine([FromForm] PrepOrderRemoveLineRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.RemoveLine(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RemoveLine: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-3 (D-182 g): Nhập kho nhiều phiếu sơ chế một lần (JSON vì danh sách) – phiếu tự cân / cần cân kiểm bị bỏ qua, báo lại.</summary>
        [HttpPost("PostMany")]
        [Permission("scm-prep", PermissionAction.Edit, OrScreens = ["scm-today"])]
        public async Task<IActionResult> PostMany([FromBody] PrepOrderPostManyRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.PostMany(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PostMany: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-3 (D-182 c): Kho giao sơ chế các dòng nhận / lô đã để lại (JSON vì danh sách).</summary>
        [HttpPost("GiveLines")]
        [Permission("scm-today", PermissionAction.Edit, OrScreens = ["scm-gr"])]
        public async Task<IActionResult> GiveLines([FromBody] PrepGiveLinesRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GiveLines(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GiveLines: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>PREP-2.1 (D-194 gói 4): chuyển đổi một lần – gỡ dòng nhập trùng / dòng số lẻ trong phiếu sơ chế Nháp (DryRun mặc định true).</summary>
        [HttpPost("RepairLines")]
        [Permission("scm-prep", PermissionAction.Edit)]
        public async Task<IActionResult> RepairLines([FromForm] PrepRepairRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.RepairLines(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RepairLines: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-3 (D-182 h): tách hàng lỗi khỏi dòng phiếu sơ chế + ghi sự cố NCC (quyền Sửa scm-prep).</summary>
        [HttpPost("SplitDefect")]
        public async Task<IActionResult> SplitDefect([FromForm] PrepOrderSplitDefectRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SplitDefect(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SplitDefect: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-3.2 (D-182 b): Hoàn tác ngay sau thao tác (trong Ui:UndoSeconds + 20 giây, chỉ người vừa làm, chưa có bước sau) – giao sơ chế (Id dòng phiếu nhận).</summary>
        [HttpPost("UndoGive")]
        [Permission("scm-today", PermissionAction.Edit, OrScreens = ["scm-gr"])]
        public async Task<IActionResult> UndoGive([FromBody] UndoRequest request)
        {
            try
            {
                return Ok(await _service.UndoGive(request ?? new UndoRequest()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoGive: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-3.2 (D-182 b): Hoàn tác ngay sau thao tác (trong Ui:UndoSeconds + 20 giây, chỉ người vừa làm, chưa có bước sau) – số cân sau.</summary>
        [HttpPost("UndoWeigh")]
        public async Task<IActionResult> UndoWeigh([FromForm] Guid id)
        {
            try
            {
                return Ok(await _service.UndoWeigh(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoWeigh: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-3.2 (D-182 b): Hoàn tác ngay sau thao tác (trong Ui:UndoSeconds + 20 giây, chỉ người vừa làm, chưa có bước sau) – nhập kho sau sơ chế.</summary>
        [HttpPost("UndoPost")]
        [Permission("scm-prep", PermissionAction.Edit, OrScreens = ["scm-today"])]
        public async Task<IActionResult> UndoPost([FromForm] Guid id)
        {
            try
            {
                return Ok(await _service.UndoPost(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoPost: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

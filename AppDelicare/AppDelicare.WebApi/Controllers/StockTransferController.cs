using AppDelicare.Model.Request.Custom;
using AppDelicare.WebApi.Security;
#nullable enable
using Microsoft.AspNetCore.Mvc;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Services.Interface;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>Sinh bằng CodeGen, bổ sung tay KHO-2.5 (D-164 f, l): phiếu chuyển kho 2 bước – màn <c>#/scm-transfer</c>. Insert / Update chung bị chặn ở service.</summary>
    public class StockTransferController(IStockTransferService service) : BaseController
    {
        private readonly IStockTransferService _service = service;

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll([FromQuery] StockTransferSearchRequest request)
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
        public async Task<IActionResult> Insert([FromForm] StockTransferRequest request)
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
        public async Task<IActionResult> Update([FromForm] StockTransferRequest request)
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
                StockTransferRequest request = new() { Id = id };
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

        /// <summary>KHO-2.5: danh sách phiếu (kho đi hoặc đến trong phạm vi nhà máy) – tên kho, tóm tắt hàng, người xuất / nhận, hao hụt vận chuyển.</summary>
        [HttpGet("GetList")]
        public async Task<IActionResult> GetList([FromQuery] StockTransferListRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.GetList(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetList: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-2.5: chi tiết phiếu + dòng (lô, hạn, SL xuất / nhận, hao hụt; phiếu Nháp kèm khả dụng ở kho đi).</summary>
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

        /// <summary>KHO-2.5: ô chọn kho – kho đi = kho trong phạm vi (InScope), kho đến = mọi kho đang dùng.</summary>
        [HttpGet("GetWarehouses")]
        public async Task<IActionResult> GetWarehouses()
        {
            try
            {
                return Ok(await _service.GetWarehouses());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWarehouses: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-2.5: tạo phiếu Nháp (JSON vì có danh sách dòng); Ship = true → xuất chuyển luôn.</summary>
        [HttpPost("Create")]
        public async Task<IActionResult> Create([FromBody] StockTransferCreateRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.Create(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Create: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-2.5: thêm dòng bằng quét tem / chọn nguyên liệu, hoặc sửa số lượng dòng (phiếu Nháp).</summary>
        [HttpPost("SaveLine")]
        public async Task<IActionResult> SaveLine([FromForm] StockTransferLineSaveRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.SaveLine(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveLine: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-2.5: bỏ 1 dòng khỏi phiếu Nháp (quyền Sửa – không phải xóa chứng từ).</summary>
        [HttpPost("RemoveLine")]
        public async Task<IActionResult> RemoveLine([FromForm] Guid lineId)
        {
            try
            {
                return Ok(await _service.DeleteLine(lineId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RemoveLine: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-2.5: Xuất chuyển – trừ kho đi theo lô (dòng không lô chọn FEFO), hàng thành Đang chuyển.</summary>
        [HttpPost("Ship")]
        public async Task<IActionResult> Ship([FromForm] Guid id)
        {
            try
            {
                return Ok(await _service.Ship(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Ship: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-2.5: Nhận chuyển / Nhận lại – cộng kho đến theo số cân; chênh = hao hụt vận chuyển (JSON vì có danh sách dòng).</summary>
        [HttpPost("Receive")]
        public async Task<IActionResult> Receive([FromBody] StockTransferReceiveRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.Receive(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Receive: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-2.5: hủy phiếu – Nháp hủy luôn; Đang chuyển cần lý do, hàng về lại kho đi.</summary>
        [HttpPost("Cancel")]
        public async Task<IActionResult> Cancel([FromForm] StockTransferCancelRequest request)
        {
            try
            {
                return null == request ? BadRequest(ConstantHelper.Message.ModelStateMessage) : Ok(await _service.Cancel(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Cancel: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHO-3.2 (D-182 b): Hoàn tác ngay sau thao tác (trong Ui:UndoSeconds + 20 giây, chỉ người vừa làm, chưa có bước sau) – nhận phiếu chuyển.</summary>
        [HttpPost("UndoReceive")]
        public async Task<IActionResult> UndoReceive([FromForm] Guid id)
        {
            try
            {
                return Ok(await _service.UndoReceive(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoReceive: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

using Microsoft.AspNetCore.Mvc;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Services.Interface;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    public class DeliveryRouteController(IDeliveryRouteService service) : BaseController
    {
        private readonly IDeliveryRouteService _service = service;

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll([FromQuery] DeliveryRouteSearchRequest request)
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
        public async Task<IActionResult> Insert([FromForm] DeliveryRouteRequest request)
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
        public async Task<IActionResult> Update([FromForm] DeliveryRouteRequest request)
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
                DeliveryRouteRequest request = new()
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

        /// <summary>BOT-1.5b: chuyến của chính tài xế (DriverId = nhân viên của tài khoản) trong ngày giao (mặc định hôm nay) – tự phục vụ, không cần quyền màn chuyến xe.</summary>
        [Security.SkipPermission]
        [HttpGet("GetMine")]
        public async Task<IActionResult> GetMine(DateTime? deliveryDate = null)
        {
            try
            {
                return Ok(await _service.GetMine(deliveryDate));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMine: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T19 (spec 10.2): chuyến của ngày giao – xe, tài xế, điểm dừng, tải, đếm theo trạng thái.</summary>
        [HttpGet("GetBoard")]
        public async Task<IActionResult> GetBoard([FromQuery] DeliveryDateRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetBoard(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBoard: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T19: đơn hàng Đang sản xuất của ngày giao (+ ca) chưa có chuyến.</summary>
        [HttpGet("GetReadyOrders")]
        public async Task<IActionResult> GetReadyOrders([FromQuery] DeliveryDateRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetReadyOrders(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetReadyOrders: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T19: chi tiết chuyến – điểm dừng + POD, sự kiện / nhiệt độ, mẻ của ngày / ca, điều kiện xuất phát còn thiếu.</summary>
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

        /// <summary>UI-6 (D-80): trang chi tiết toàn màn – quyền Xem log-route (PermissionConvention: Get* = Xem).</summary>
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

        /// <summary>T19: lập chuyến CX- (đơn giao PH- + điểm dừng) – JSON vì có danh sách đơn hàng lồng nhau (như AuthenticationController.Login). Quyền Thêm log-route.</summary>
        [HttpPost("Create")]
        public async Task<IActionResult> Create([FromBody] DeliveryRouteCreateRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Create(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Create: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T19: ghi nhiệt độ giao (xuất phát / bàn giao tại điểm) – TemperatureLog DELIVERY + DeliveryEvent TEMP_CHECK; &lt; 60 °C bắt buộc khắc phục.</summary>
        [HttpPost("RecordTemperature")]
        public async Task<IActionResult> RecordTemperature([FromForm] DeliveryTemperatureRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.RecordTemperature(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RecordTemperature: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T19: xuất phát – chặn khi nhiệt độ &lt; 60 °C / chưa đo, mẻ chưa đóng gói, mẻ chưa lưu mẫu.</summary>
        /// <summary>BOT-3.2 (D-72): đổi xe / tài xế của chuyến chưa xuất phát (quyền Sửa log-route).</summary>
        [HttpPost("Reassign")]
        public async Task<IActionResult> Reassign([FromForm] DeliveryRouteReassignRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Reassign(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Reassign: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [Security.Permission("log-route", PermissionAction.Edit, OrScreens = ["log-my-trip"])] // GH-2.1: tài xế xuất bến chuyến của mình (service chặn)
        [HttpPost("Dispatch")]
        public async Task<IActionResult> Dispatch([FromForm] DeliveryRouteDispatchRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Dispatch(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Dispatch: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T19: in Biên bản giao hàng / phiếu chuyến (.xlsx).</summary>
        [HttpGet("ExportDeliveryNote")]
        public async Task<IActionResult> ExportDeliveryNote(Guid id)
        {
            try
            {
                var result = await _service.ExportDeliveryNote(id);
                if (result.ResponseCode != Convert.ToInt32(HttpStatusCode.OK) || result.Data == null)
                {
                    return Ok(result);
                }
                return File(result.Data, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Bien_ban_giao_hang_{id:N}.xlsx");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportDeliveryNote: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>BE2.1 (spec 10.2 plan): lập chuyến nhiều xe theo khu vực – JSON vì có danh sách xe. Quyền Thêm log-route.</summary>
        /// <summary>GH-2.5 (D-199 j – T10): xem trước "Lập chuyến giống lần trước" của ngày + ca (nguồn, chuyến, điểm chưa gán, cảnh báo) – không ghi.</summary>
        [Security.Permission("log-route", PermissionAction.Add)]
        [HttpGet("GetCopyPreview")]
        public async Task<IActionResult> GetCopyPreview([FromQuery] DeliveryRouteCopyRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetCopyPreview(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCopyPreview: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GH-2.5 (D-199 j – T10): lập chuyến giống lần trước cùng ca (xe, tài xế, nhóm điểm, thứ tự, giờ xuất bến). Quyền Thêm log-route.</summary>
        [Security.Permission("log-route", PermissionAction.Add)]
        [HttpPost("CreateFromPrevious")]
        public async Task<IActionResult> CreateFromPrevious([FromForm] DeliveryRouteCopyRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.CreateFromPrevious(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateFromPrevious: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [Security.Permission("log-route", PermissionAction.Add)]
        [HttpPost("Plan")]
        public async Task<IActionResult> Plan([FromBody] DeliveryRoutePlanRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Plan(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Plan: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GH-1.1 ⑨: chuyển đổi một lần chuyến / đơn giao cũ (gộp cả ngày) sang giao theo ca – DryRun = chạy thử. Quyền Sửa log-route.</summary>
        [Security.Permission("log-route", PermissionAction.Edit)]
        [HttpPost("ConvertToShifts")]
        public async Task<IActionResult> ConvertToShifts([FromForm] DeliveryShiftConvertRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ConvertToShifts(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ConvertToShifts: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>BE2.1 (spec 10.2 PUT routes/{id}/stops): đổi thứ tự / giờ dự kiến điểm dừng khi chuyến Kế hoạch – JSON vì có danh sách điểm.</summary>
        [HttpPut("UpdateStops")]
        public async Task<IActionResult> UpdateStops([FromBody] DeliveryRouteStopsRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.UpdateStops(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UpdateStops: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>BE2.1 (spec 10.2 load): xếp hàng lên xe (DeliveryLoading + DeliveryExecution LOADED), chuyến → Đang xếp – JSON vì có danh sách đơn giao.</summary>
        [HttpPost("Load")]
        public async Task<IActionResult> Load([FromBody] DeliveryRouteLoadRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Load(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Load: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.34 (D-115): Điều phối giao hàng – chuyến × điểm giao, đủ thực đơn.</summary>
        [HttpGet("GetDispatchBoard")]
        public async Task<IActionResult> GetDispatchBoard(DateTime? date)
        {
            try
            {
                return Ok(await _service.GetDispatchBoard(date));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDispatchBoard: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.34: chuyển điểm giao sang chuyến khác.</summary>
        [Security.Permission("log-route", PermissionAction.Edit)]
        [HttpPost("MovePoint")]
        public async Task<IActionResult> MovePoint([FromForm] AppDelicare.Model.Model.DispatchMovePointRequest request)
        {
            try
            {
                return Ok(await _service.MovePoint(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MovePoint: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.35 (D-116): Theo dõi giao hàng – chuyến + dải điểm (quyền Xem log-execution).</summary>
        [Security.Permission("log-execution", PermissionAction.View, OrScreens = ["log-route"])]
        [HttpGet("GetTrackBoard")]
        public async Task<IActionResult> GetTrackBoard(DateTime? date)
        {
            try
            {
                return Ok(await _service.GetTrackBoard(date));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTrackBoard: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GH-2.1 ⑦ (D-198 g): Sổ giao hàng › Chuyến – một lần đọc theo khoảng ngày (tối đa 62 ngày), lọc ca tùy chọn.</summary>
        [Security.Permission("log-execution", PermissionAction.View, OrScreens = ["log-route"])]
        [HttpGet("GetBook")]
        public async Task<IActionResult> GetBook(DateTime? from, DateTime? to, Guid? shiftId)
        {
            try
            {
                return Ok(await _service.GetBook(from, to, shiftId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBook: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GH-2b (D-198 g): số đếm cạnh tên tab Sổ giao hàng (Chuyến · Giao nhận · Chia suất) – một lần gọi.</summary>
        [Security.Permission("log-execution", PermissionAction.View)]
        [HttpGet("GetBookCounts")]
        public async Task<IActionResult> GetBookCounts(DateTime? from, DateTime? to)
        {
            try
            {
                return Ok(await _service.GetBookCounts(from, to));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBookCounts: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.35: chế độ tài xế – chỉ chuyến của tài xế (như GetMine).</summary>
        [Security.SkipPermission]
        [HttpGet("GetMyTrack")]
        public async Task<IActionResult> GetMyTrack(DateTime? date)
        {
            try
            {
                return Ok(await _service.GetMyTrack(date));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMyTrack: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.35: Sổ giao nhận – chỉ xem.</summary>
        [Security.Permission("log-execution", PermissionAction.View, OrScreens = ["log-pod"])]
        [HttpGet("GetPodBook")]
        public async Task<IActionResult> GetPodBook([FromQuery] AppDelicare.Model.Model.PodBookRequest request)
        {
            try
            {
                return Ok(await _service.GetPodBook(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetPodBook: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GV-1.1: tài xế nhận suất lên xe – JSON vì có danh sách đơn giao.</summary>
        [Security.Permission("log-route", PermissionAction.Edit, OrScreens = ["log-my-trip"])] // GV-1: tài xế – service chặn chuyến không phải của mình
        [HttpPost("Pick")]
        public async Task<IActionResult> Pick([FromBody] DeliveryRoutePickRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Pick(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Pick: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GV-1.1: kết thúc chuyến.</summary>
        [Security.Permission("log-route", PermissionAction.Edit, OrScreens = ["log-my-trip"])] // GV-1: tài xế – service chặn chuyến không phải của mình
        [HttpPost("Finish")]
        public async Task<IActionResult> Finish([FromForm] DeliveryRouteFinishRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Finish(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Finish: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GV-1.3: khay chờ thu theo điểm giao.</summary>
        [Security.Permission("log-route", PermissionAction.View)]
        [HttpGet("GetTrayPending")]
        public async Task<IActionResult> GetTrayPending(Guid? driverId)
        {
            try
            {
                return Ok(await _service.GetTrayPending(driverId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTrayPending: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GV-1.3: khay cần lấy của tôi.</summary>
        [Security.SkipPermission] // GV-1.3: chỉ trả khay giao cho chính tài xế đăng nhập
        [HttpGet("GetMyTrayPending")]
        public async Task<IActionResult> GetMyTrayPending()
        {
            try
            {
                return Ok(await _service.GetMyTrayPending());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMyTrayPending: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GV-1.3: giao việc thu khay cho tài xế.</summary>
        [Security.Permission("log-route", PermissionAction.Edit)]
        [HttpPost("AssignTrayPending")]
        public async Task<IActionResult> AssignTrayPending([FromForm] TrayPendingAssignRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.AssignTrayPending(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " AssignTrayPending: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

using Microsoft.Extensions.DependencyInjection;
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
    public class OrderController(IOrderService service) : BaseController
    {
        private readonly IOrderService _service = service;

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll([FromQuery] OrderSearchRequest request)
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
        public async Task<IActionResult> Insert([FromForm] OrderRequest request)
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
        public async Task<IActionResult> Update([FromForm] OrderRequest request)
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
                OrderRequest request = new()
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

        /// <summary>UI-6 (6.2 nhóm A – D-80): trang chi tiết toàn màn – quyền Xem crm-order (PermissionConvention: Get* = Xem).</summary>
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

        // ============================================================ T13 – đơn hàng (spec 6.6)
        /// <summary>T13: khung tạo đơn – hợp đồng Active tại ngày ăn, suất hợp đồng × điểm giao, ca mặc định, đơn giá, thực đơn.</summary>
        [HttpGet("GetNewTemplate")]
        public async Task<IActionResult> GetNewTemplate(Guid customerId, DateTime mealDate)
        {
            try
            {
                return Ok(await _service.GetNewTemplate(customerId, mealDate));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetNewTemplate: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T13: chi tiết đơn + dòng + thao tác được phép + giờ chốt + yêu cầu duyệt lệch suất đang chờ.</summary>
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

        /// <summary>T13: tạo đơn kèm dòng trong 1 transaction. JSON body vì có danh sách dòng lồng nhau (CLAUDE.md 4.2, như Authentication/Login).</summary>
        [HttpPost("Create")]
        public async Task<IActionResult> Create([FromBody] OrderCreateRequest request)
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

        /// <summary>T13: sửa số suất (0 = bỏ dòng). Đơn đã xác nhận lệch &gt; 30% → gửi duyệt. JSON body vì có danh sách dòng lồng nhau.</summary>
        [HttpPut("UpdateLines")]
        public async Task<IActionResult> UpdateLines([FromBody] OrderUpdateLinesRequest request)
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

        /// <summary>T13: Nháp → Đã gửi (trước giờ chốt).</summary>
        [HttpPost("Submit")]
        public async Task<IActionResult> Submit([FromForm] OrderActionRequest request)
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

        /// <summary>T13: Đã gửi → Đã xác nhận (trước giờ chốt). Quyền Sửa trên crm-order (PROPOSED).</summary>
        [Security.Permission("crm-order", PermissionAction.Edit)]
        [HttpPost("Confirm")]
        public async Task<IActionResult> Confirm([FromForm] OrderActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Confirm(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Confirm: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T13: Đã xác nhận → Đã chốt (bấm tay). Quyền Sửa trên crm-order (thao tác vận hành, không phải duyệt – PROPOSED).</summary>
        [Security.Permission("crm-order", PermissionAction.Edit)]
        [HttpPost("Lock")]
        public async Task<IActionResult> Lock([FromForm] OrderActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Lock(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Lock: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T13: nút "Chốt đơn 20h" – khóa mọi đơn Đã xác nhận của ngày ăn (chỉ khi đã tới giờ chốt). Thay job OrderLock trong Pilot.</summary>
        [Security.Permission("crm-order", PermissionAction.Edit)]
        [HttpPost("LockByMealDate")]
        public async Task<IActionResult> LockByMealDate([FromForm] OrderLockByMealDateRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.LockByMealDate(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " LockByMealDate: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T13: hủy đơn (Nháp / Đã gửi / Đã xác nhận), lý do bắt buộc. Quyền Sửa trên crm-order (PROPOSED).</summary>
        [Security.Permission("crm-order", PermissionAction.Edit)]
        [HttpPost("Cancel")]
        public async Task<IActionResult> Cancel([FromForm] OrderCancelRequest request)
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

        /// <summary>BE2.1 (spec 6.6 GET orders view=board): bảng đơn theo 8 trạng thái + đếm theo trạng thái.</summary>
        [HttpGet("GetBoard")]
        public async Task<IActionResult> GetBoard([FromQuery] OrderBoardRequest request)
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

        /// <summary>BE2.2 (ORDER_CHANGE_AFTER_CUTOFF): xin sửa đơn sau giờ chốt – gửi duyệt kèm số suất mới / dòng mới, chỉ ghi khi được duyệt. JSON body vì có danh sách dòng lồng nhau. Quyền Sửa trên crm-order.</summary>
        [HttpPost("RequestChange")]
        public async Task<IActionResult> RequestChange([FromBody] OrderChangeAfterCutoffRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.RequestChange(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RequestChange: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>ORD-OPT-1.4 (D-74 g): lưới đăng ký suất tuần (buổi × lựa chọn × 7 ngày) của 1 điểm giao – số đã có, trạng thái / khóa từng ngày.</summary>
        [HttpGet("GetWeek")]
        public async Task<IActionResult> GetWeek([FromQuery] OrderWeekRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetWeek(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>ORD-OPT-1.4: lưu nháp / xác nhận cả tuần (mỗi ngày 1 đơn; ngày đã chốt bỏ qua và báo lại). JSON body. Quyền Sửa trên crm-order.</summary>
        [HttpPost("SaveWeek")]
        public async Task<IActionResult> SaveWeek([FromBody] OrderWeekSaveRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SaveWeekManual(request)); // KHT-5 (D-228): khóa khi kế hoạch tuần chờ duyệt
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHT-FIX-3: chép số tuần gần nhất cho nhiều điểm giao (lưu Nháp, chỉ ngày chưa có đơn). JSON vì có danh sách. Quyền Sửa trên crm-order.</summary>
        [HttpPost("CopyLatestWeek")]
        public async Task<IActionResult> CopyLatestWeek([FromBody] OrderWeekCopyRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.CopyLatestWeek(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopyLatestWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>ORD-OPT-1.4: số tuần trước làm gợi ý (chỉ trả về, không lưu).</summary>
        [HttpGet("CopyPreviousWeek")]
        public async Task<IActionResult> CopyPreviousWeek([FromQuery] OrderWeekRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.CopyPreviousWeek(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopyPreviousWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>ORD-OPT-1.5 (D-74 h): phiếu đăng ký suất (Excel, có ô Số suất + mã ẩn để tải lên đọc lại).</summary>
        [HttpGet("ExportWeekSlip")]
        public async Task<IActionResult> ExportWeekSlip([FromQuery] OrderWeekRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                var result = await _service.ExportWeekSlip(request);
                if (result.ResponseCode != Convert.ToInt32(HttpStatusCode.OK) || result.Data == null)
                {
                    return Ok(result);
                }
                return File(result.Data.Content, result.Data.ContentType, result.Data.FileName);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportWeekSlip: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>
        /// UI-6.13 (D-91 b): khách xin đổi món riêng – món của đơn; có OriginalDishId → phạm vi (đơn này + đơn của khách trong khoảng ngày) + 5 gợi ý món thay + tự duyệt từng ô.
        /// Quyền Xem Đơn đặt suất (KD làm trên trang đơn).
        /// </summary>
        [HttpGet("GetDishChange")]
        public async Task<IActionResult> GetDishChange([FromQuery] AppDelicare.Model.Model.OrderDishChangeRequest request)
        {
            try
            {
                var svc = HttpContext.RequestServices.GetRequiredService<IMenuChangeRequestService>();
                var r = await svc.GetOrderDishChange(request ?? new());
                if (r.ResponseCode == (int)HttpStatusCode.OK && r.Data?.Source is { } src)
                {
                    var sug = await HttpContext.RequestServices.GetRequiredService<IMenuService>().SuggestDish(new AppDelicare.Model.Model.MenuSuggestRequest
                    {
                        MenuId = src.MenuId, WeekStart = src.MealDate, MealType = src.MealType, OptionNo = src.OptionNo, CategoryId = src.CategoryId, Day = AppDelicare.Services.Implement.MenuService.MenuDayOf(src.MealDate),
                    });
                    r.Data.ListSuggestion = (sug.ListData ?? []).Where(x => x.DishId != src.DishId).ToList();
                }
                return Ok(r);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDishChange: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.13 (D-91 b): gửi đổi món cho đơn (và các đơn của khách trong khoảng ngày) – JSON; tự duyệt từng ô khi đủ điều kiện. Quyền Sửa Đơn đặt suất.</summary>
        [HttpPost("RequestDishChange")]
        public async Task<IActionResult> RequestDishChange([FromBody] AppDelicare.Model.Model.OrderDishChangeRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await HttpContext.RequestServices.GetRequiredService<IMenuChangeRequestService>().CreateForOrder(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RequestDishChange: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.15 (D-96): đơn hàng theo ngày – nhóm khách → điểm giao (cả điểm chưa có đơn + dự báo) → đơn: số theo buổi / lựa chọn, tiến độ, cần chú ý; 4 chỉ số, giờ chốt. Quyền Xem.</summary>
        [HttpGet("GetDay")]
        public async Task<IActionResult> GetDay([FromQuery] AppDelicare.Model.Model.OrderDayRequest request)
        {
            try
            {
                return Ok(await _service.GetDay(request ?? new()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDay: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>DHN-1 (D-233 d): lưu số một bữa ngay trong bảng ngày (trước 20:00 hôm trước, tuần đã chốt, đơn tuần không chờ duyệt). JSON vì có số từng lựa chọn đang thấy. Quyền Sửa.</summary>
        [HttpPost("SaveDayMeal")]
        public async Task<IActionResult> SaveDayMeal([FromBody] AppDelicare.Model.Model.OrderDayMealSaveRequest request)
        {
            try
            {
                if (null == request || !ModelState.IsValid || request.DeliveryLocationId == Guid.Empty || request.ContractMealId == Guid.Empty)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SaveDayMeal(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveDayMeal: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>DHN-1: Hoàn tác lần lưu tại ô (trả đúng số từng lựa chọn; quá 20:00 hôm trước thì từ chối). Quyền Sửa.</summary>
        [HttpPost("UndoDayMeal")]
        public async Task<IActionResult> UndoDayMeal([FromBody] AppDelicare.Model.Model.OrderDayMealUndoRequest request)
        {
            try
            {
                if (null == request || request.UndoId == Guid.Empty)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.UndoDayMeal(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoDayMeal: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.15: thêm đơn phát sinh (lý do EVENT / ADDON / COMPENSATION / OTHER; điểm đã có đơn tuần chỉ cảnh báo; trước giờ chốt tự xác nhận, sau giờ chốt gửi duyệt). JSON. Quyền Thêm.</summary>
        [HttpPost("CreateExtra")]
        public async Task<IActionResult> CreateExtra([FromBody] AppDelicare.Model.Model.OrderExtraRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.CreateExtra(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateExtra: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KD-1.3 (D-165 d): phiếu báo suất ngày mai – tin soạn sẵn theo khách (điểm giao × bữa × số suất, tổng, món từng bữa), đã báo (người, giờ, kênh). Mine = khách mình phụ trách. Quyền Xem.</summary>
        [HttpGet("GetNotice")]
        public async Task<IActionResult> GetNotice([FromQuery] AppDelicare.Model.Model.OrderNoticeRequest request)
        {
            try
            {
                return Ok(await _service.GetNotice(request ?? new()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetNotice: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KD-1.3: KD đã sao chép tin gửi khách → ghi đã báo cho nhiều khách một lần (khách chưa có số bị bỏ qua). JSON vì có danh sách khách. Quyền Sửa.</summary>
        [HttpPost("MarkNoticeSent")]
        public async Task<IActionResult> MarkNoticeSent([FromBody] AppDelicare.Model.Model.OrderNoticeSentRequest request)
        {
            try
            {
                if (null == request || !ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.MarkNoticeSent(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MarkNoticeSent: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.6 (D-85): tổng quan tuần – mọi khách có hợp đồng hiệu lực × điểm giao đang hoạt động × 7 ngày (tổng suất, trạng thái, dự báo đã công bố) + 4 chỉ số.</summary>
        [HttpGet("GetWeekOverview")]
        public async Task<IActionResult> GetWeekOverview([FromQuery] AppDelicare.Model.Model.OrderWeekOverviewRequest request)
        {
            try
            {
                return Ok(await _service.GetWeekOverview(request ?? new()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeekOverview: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>DKT-3.1 (D-211): danh sách tuần đăng ký suất – trạng thái tuần, tiến độ điểm giao, tổng suất, Lập / Cập nhật / Chốt (đếm bằng GetWeekOverview). Chỉ đọc.</summary>
        [HttpGet("GetWeeks")]
        public async Task<IActionResult> GetWeeks([FromQuery] AppDelicare.Model.Model.OrderWeekListRequest request)
        {
            try
            {
                return Ok(await _service.GetWeeks(request ?? new()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeeks: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>DKT-1.2 (D-169 d): gửi khách bảng tuần có sẵn số (Zalo nếu khách đã liên kết, không thì ghi gửi + tải phiếu). JSON body (danh sách điểm). Quyền Sửa.</summary>
        [HttpPost("SendWeek")]
        public async Task<IActionResult> SendWeek([FromBody] AppDelicare.Model.Model.OrderWeekSendRequest request)
        {
            try
            {
                if (null == request || request.CustomerId == Guid.Empty)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SendWeek(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SendWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>DKT-1.4 (D-169 g): sửa tại ô Tổng quan tuần – số tổng theo ngày của 1 điểm giao, máy chủ chia buổi / lựa chọn. JSON body (danh sách ngày). Quyền Sửa.</summary>
        [HttpPost("SaveWeekTotals")]
        public async Task<IActionResult> SaveWeekTotals([FromBody] AppDelicare.Model.Model.OrderWeekTotalsRequest request)
        {
            try
            {
                if (null == request || request.CustomerId == Guid.Empty || request.DeliveryLocationId == Guid.Empty)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SaveWeekTotals(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveWeekTotals: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MENU-SET-3 (D-207 f): menu thêm được cho (điểm giao, ngày, bữa) – menu Đang dùng gắn bữa, FC theo giá suất của khách. Quyền Xem.</summary>
        [HttpGet("GetWeekSetOptions")]
        public async Task<IActionResult> GetWeekSetOptions([FromQuery] AppDelicare.Model.Request.Custom.OrderWeekSetRequest request)
        {
            try
            {
                if (null == request || request.CustomerId == Guid.Empty || request.DeliveryLocationId == Guid.Empty || request.ContractMealId == Guid.Empty)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetWeekSetOptions(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeekSetOptions: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>
        /// MENU-SET-3 (D-207 f, g): thêm menu cho điểm giao (SetId + số suất chuyển từ Mặc định) hoặc sửa số menu thêm (MenuOptionNo + số mới; 0 = bỏ).
        /// Tổng bữa không đổi; sau giờ chốt D-1 → dùng Đổi món. JSON body. Quyền Sửa.
        /// </summary>
        [HttpPost("SaveWeekSet")]
        public async Task<IActionResult> SaveWeekSet([FromBody] AppDelicare.Model.Request.Custom.OrderWeekSetRequest request)
        {
            try
            {
                if (null == request || !ModelState.IsValid || request.CustomerId == Guid.Empty || request.DeliveryLocationId == Guid.Empty || request.ContractMealId == Guid.Empty)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SaveWeekSet(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveWeekSet: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MKT-2 (D-227): Xem trước đổi menu cả khách – KHÔNG ghi; trả từng ô (điểm × ngày) kèm lý do. JSON body vì có danh sách lồng (ngày, số từng điểm). Quyền như SaveWeekSet (Sửa).</summary>
        [HttpPost("PreviewChangeMenu")]
        public async Task<IActionResult> PreviewChangeMenu([FromBody] AppDelicare.Model.Model.OrderMenuChangeRequest request)
        {
            try
            {
                if (null == request || request.CustomerId == Guid.Empty)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.PreviewChangeMenu(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PreviewChangeMenu: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MKT-2 (D-227): Áp dụng đổi menu cả khách – kiểm lại từ đầu (cùng bộ kiểm Xem trước), mỗi điểm giao ghi riêng. JSON body (danh sách lồng). Quyền Sửa.</summary>
        [HttpPost("ApplyChangeMenu")]
        public async Task<IActionResult> ApplyChangeMenu([FromBody] AppDelicare.Model.Model.OrderMenuChangeRequest request)
        {
            try
            {
                if (null == request || request.CustomerId == Guid.Empty)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ApplyChangeMenu(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ApplyChangeMenu: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MKT-2 (D-227 i): Hoàn tác một lần đổi menu cả khách – từ chối khi có người sửa tiếp hoặc ngày đã chốt. Quyền Sửa.</summary>
        [HttpPost("UndoChangeMenu")]
        public async Task<IActionResult> UndoChangeMenu([FromForm] Guid batchId)
        {
            try
            {
                if (batchId == Guid.Empty)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.UndoChangeMenu(batchId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UndoChangeMenu: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MKT-3: lần đổi menu cả khách gần nhất còn hoàn tác được của tuần (theo khách) – dải Hoàn tác. Quyền Xem.</summary>
        /// <summary>MKT-4 (D-227 k, l): Đơn hàng theo ngày – chế độ Tuần: bữa và món, theo món, theo khách hàng (một lần gọi cả tuần, lọc ở máy chủ). Quyền Xem Đơn hàng theo ngày.</summary>
        [HttpGet("GetWeekMeals")]
        public async Task<IActionResult> GetWeekMeals([FromQuery] AppDelicare.Model.Model.OrderWeekMealsRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetWeekMeals(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeekMeals: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MKT-4: Excel bảng tuần đang xem – 3 trang, A3 ngang. Quyền Xuất Đơn hàng theo ngày.</summary>
        [HttpGet("ExportWeekMeals")]
        public async Task<IActionResult> ExportWeekMeals([FromQuery] AppDelicare.Model.Model.OrderWeekMealsRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                var result = await _service.ExportWeekMeals(request);
                if (result.ResponseCode != Convert.ToInt32(HttpStatusCode.OK) || result.Data == null)
                {
                    return Ok(result);
                }
                return File(result.Data.Content, result.Data.ContentType, result.Data.FileName);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportWeekMeals: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>YCD-2 (D-230 u, v): bước 3 Kế hoạch tuần "Khách hàng và món ăn" – một bữa, khách × điểm giao × 7 ngày. Quyền Xem.</summary>
        [HttpGet("GetCustomerMenu")]
        public async Task<IActionResult> GetCustomerMenu([FromQuery] DateTime weekStart, [FromQuery] string? mealType, [FromQuery] Guid? branchId)
        {
            try
            {
                if (weekStart == default)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetCustomerMenu(weekStart, mealType, branchId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCustomerMenu: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpGet("GetChangeMenuLast")]
        public async Task<IActionResult> GetChangeMenuLast([FromQuery] DateTime weekStart, [FromQuery] Guid? customerId)
        {
            try
            {
                if (weekStart == default)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetChangeMenuLast(customerId, weekStart));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetChangeMenuLast: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>TDM-7 (D-224 o): danh sách menu riêng của điểm giao ở tuần trước sẽ chép (dòng không chép được có lý do). Quyền Xem.</summary>
        [HttpGet("GetCopyPreviousSets")]
        public async Task<IActionResult> GetCopyPreviousSets([FromQuery] AppDelicare.Model.Request.Custom.OrderWeekRequest request)
        {
            try
            {
                if (null == request || request.CustomerId == Guid.Empty || request.DeliveryLocationId == Guid.Empty)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.CopyPreviousSets(request, false));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCopyPreviousSets: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>TDM-7 (D-224 o): chép menu riêng của điểm giao từ tuần trước (các dòng chép được – như thêm menu từng ô). Quyền Sửa.</summary>
        [HttpPost("CopyPreviousSets")]
        public async Task<IActionResult> CopyPreviousSets([FromForm] AppDelicare.Model.Request.Custom.OrderWeekRequest request)
        {
            try
            {
                if (null == request || !ModelState.IsValid || request.CustomerId == Guid.Empty || request.DeliveryLocationId == Guid.Empty)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.CopyPreviousSets(request, true));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopyPreviousSets: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.6: xác nhận nhiều điểm một lần (đơn Nháp / khách gửi của tuần, trước giờ chốt). JSON body. Quyền Sửa.</summary>
        [HttpPost("ConfirmWeekPoints")]
        public async Task<IActionResult> ConfirmWeekPoints([FromBody] AppDelicare.Model.Model.OrderWeekConfirmRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ConfirmWeekPoints(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ConfirmWeekPoints: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.6: "Lấy số dự báo" – điền buổi còn trống từ dự báo đã công bố (chia lựa chọn theo tỉ lệ 4 tuần); chỉ trả về, không lưu.</summary>
        [HttpGet("FillWeekFromForecast")]
        public async Task<IActionResult> FillWeekFromForecast([FromQuery] OrderWeekRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.FillWeekFromForecast(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " FillWeekFromForecast: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.6: tải nhiều phiếu đăng ký một lần – tự nhận khách / điểm giao / tuần qua mã ẩn, lưu Nháp; phiếu sai mẫu / sai tuần báo riêng. Quyền Nhập.</summary>
        [HttpPost("ImportWeekSlips")]
        [RequestSizeLimit(50 * 1024 * 1024)]
        public async Task<IActionResult> ImportWeekSlips([FromForm] DateTime? weekStart, [FromForm] List<IFormFile> files)
        {
            var streams = new List<(string Name, Stream File)>();
            try
            {
                if (files == null || files.Count == 0)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                if (files.Any(f => Path.GetExtension(f.FileName).ToLowerInvariant() is not (".xlsx" or ".xlsm")))
                {
                    return BadRequest(ConstantHelper.Message.FileCorrectFormat);
                }
                streams.AddRange(files.Select(f => (f.FileName, f.OpenReadStream())));
                return Ok(await _service.ImportWeekSlips(weekStart, streams));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ImportWeekSlips: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
            finally
            {
                streams.ForEach(s => s.File.Dispose());
            }
        }

        /// <summary>ORD-OPT-1.5: đọc phiếu đăng ký đã điền vào lưới tuần – chưa lưu; trả ô + dòng lỗi.</summary>
        [HttpPost("ImportWeekSlip")]
        public async Task<IActionResult> ImportWeekSlip([FromForm] OrderWeekSlipImportRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request || request.File == null)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                string extension = Path.GetExtension(request.File!.FileName).ToLowerInvariant();
                if (extension is not (".xlsx" or ".xlsm"))
                {
                    return BadRequest(ConstantHelper.Message.FileCorrectFormat);
                }
                await using var stream = request.File.OpenReadStream();
                return Ok(await _service.ImportWeekSlip(request.CustomerId, request.DeliveryLocationId, request.WeekStart, stream));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ImportWeekSlip: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

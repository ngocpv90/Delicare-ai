using AppDelicare.WebApi.Security;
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
    public class MenuController(IMenuService service) : BaseController
    {
        private readonly IMenuService _service = service;

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll([FromQuery] MenuSearchRequest request)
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
        public async Task<IActionResult> Insert([FromForm] MenuRequest request)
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
        public async Task<IActionResult> Update([FromForm] MenuRequest request)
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
                MenuRequest request = new()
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

        // ============================================================ T13 + T46B.1 – thực đơn tuần (spec 6.2)
        /// <summary>T13: lịch tuần (thứ × loại suất / lựa chọn / nhóm món) + giá vốn / suất + FC% (khi có giá bán: nhập tay hoặc tra theo khách).</summary>
        [HttpGet("GetCalendar")]
        public async Task<IActionResult> GetCalendar(Guid id, string? mealType = null, decimal? sellingPrice = null, Guid? customerId = null, Guid? contractId = null, DateTime? on = null)
        {
            try
            {
                return Ok(await _service.GetCalendar(id, mealType, sellingPrice, customerId, contractId, on));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCalendar: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T13: Nháp → Đã duyệt. Quyền duyệt = mục "Phê duyệt › Thực đơn &amp; phiên bản" (#/wf-inbox?type=menu-menu, D-31).</summary>
        [Security.Permission("menu-menu", PermissionAction.Approve, OrScreens = ["week-plan-menu-l1", "week-plan-menu-l2"])] // KHT-2 (D-228 c): hai cấp COO → Tổng giám đốc
        [HttpPost("Approve")]
        public async Task<IActionResult> Approve([FromForm] MenuActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Approve(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Approve: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T13: Đã duyệt → Đã công bố (đủ món mỗi thứ × loại suất đã gán). Quyền Sửa trên menu-menu (PROPOSED).</summary>
        [Security.Permission("menu-menu", PermissionAction.Edit)]
        [HttpPost("Publish")]
        public async Task<IActionResult> Publish([FromForm] MenuActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Publish(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Publish: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T13: Đã duyệt / Đã công bố → Hết hiệu lực. Quyền Sửa trên menu-menu (PROPOSED).</summary>
        [Security.Permission("menu-menu", PermissionAction.Edit)]
        [HttpPost("Expire")]
        public async Task<IActionResult> Expire([FromForm] MenuActionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Expire(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Expire: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T13: sao chép thực đơn thành bản nháp mới (mã mới, hiệu lực mới) kèm mọi món. Quyền Thêm trên menu-menu.</summary>
        [Security.Permission("menu-menu", PermissionAction.Add)]
        [HttpPost("Clone")]
        public async Task<IActionResult> Clone([FromForm] MenuCloneRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.Clone(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Clone: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T46B.1: tải "Thực đơn gửi khách" (.xlsx) theo mẫu thật. Lỗi nghiệp vụ → JSON Result (responseCode 400).
        /// KHT-ALL U5: quyền Xem menu-menu (ai xem được thực đơn đã công bố thì in gửi khách được – nút in ở Thực đơn tuần / Kế hoạch tuần bước 3); trước đây
        /// theo tên Export* cần cờ Xuất mà ma trận không vai nào có → mọi vai (trừ quản trị) bị 403. Máy chủ vẫn chặn khi thực đơn chưa công bố (D-228 d).</summary>
        [HttpGet("ExportForCustomer")]
        [Permission("menu-menu", PermissionAction.View)]
        public async Task<IActionResult> ExportForCustomer(Guid id, string? project = null, Guid? customerId = null)
        {
            try
            {
                var result = await _service.ExportForCustomer(id, project, customerId);
                if (result.ResponseCode != Convert.ToInt32(HttpStatusCode.OK) || result.Data == null)
                {
                    return Ok(result);
                }
                return File(result.Data, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Thuc_don_gui_khach_{id:N}.xlsx");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportForCustomer: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.11 (D-89): lưới thực đơn tuần (buổi → lựa chọn → nhóm món × 7 ngày) + đánh dấu + giá vốn / FC% + 4 chỉ số. Quyền Xem.</summary>
        [HttpGet("GetWeek")]
        public async Task<IActionResult> GetWeek([FromQuery] AppDelicare.Model.Model.MenuWeekRequest request)
        {
            try
            {
                if (null == request)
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

        /// <summary>MENU-SET-6 (D-209 a, d ①): danh sách các tuần (mọi trạng thái, kể cả Hết hiệu lực) – tab, Năm, Trạng thái, Tìm menu / món (ô khớp đầu tiên), phân trang. Quyền Xem.</summary>
        [HttpGet("GetWeeks")]
        public async Task<IActionResult> GetWeeks([FromQuery] AppDelicare.Model.Model.MenuWeekListRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetWeeks(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeeks: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MENU-SET-4 (D-207 j): giá vốn chuẩn / biên của tuần theo menu và theo khách (đơn chưa hủy). Quyền Xem.</summary>
        [HttpGet("GetWeekMargin")]
        public async Task<IActionResult> GetWeekMargin([FromQuery] AppDelicare.Model.Model.MenuWeekRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetWeekMargin(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetWeekMargin: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.11: lưu 1 ô (JSON) – tạo / đổi / xóa món; chỉ Nháp. Quyền Sửa.</summary>
        [HttpPost("SaveCell")]
        public async Task<IActionResult> SaveCell([FromBody] AppDelicare.Model.Model.MenuCellRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SaveCell(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveCell: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MENU-SET-2 (D-207 c): chọn menu cho ô ngày × bữa (chép món vào lựa chọn 1 + SourceMenuId; SetId trống = bỏ). JSON. Quyền Sửa.</summary>
        [HttpPost("SetCell")]
        public async Task<IActionResult> SetCell([FromBody] AppDelicare.Model.Model.MenuSetCellRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SetCell(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SetCell: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MENU-SET-2: menu chọn được cho một ô (gắn bữa, đang dùng; xếp lâu chưa dùng; đánh dấu đã dùng). Quyền Xem.</summary>
        [HttpGet("GetCellSets")]
        public async Task<IActionResult> GetCellSets([FromQuery] AppDelicare.Model.Model.MenuSetCellRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetCellSets(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCellSets: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>NLC-1 (D-229 d): thêm một lựa chọn cho bữa (thực đơn tuần nhiều lựa chọn, Nháp). Form. Quyền Sửa.</summary>
        [HttpPost("AddOption")]
        public async Task<IActionResult> AddOption([FromForm] MenuOptionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.AddOption(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " AddOption: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>NLC-1 (D-229 d, f): bỏ một lựa chọn (không bỏ lựa chọn 1); đang có suất → Confirm, suất chuyển về lựa chọn 1. Form. Quyền Sửa.</summary>
        [HttpPost("RemoveOption")]
        public async Task<IActionResult> RemoveOption([FromForm] MenuOptionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.RemoveOption(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RemoveOption: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MENU-SET-2: Gợi ý cả tuần – xếp lại 28 ô theo 5 quy tắc D-207 c (ô đã chọn tay bị thay). Form. Quyền Sửa.</summary>
        [HttpPost("SuggestWeek")]
        public async Task<IActionResult> SuggestWeek([FromForm] MenuActionRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SuggestWeek(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SuggestWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHT-FIX-3: Chép tuần trước – thay món các ngày chưa khóa bằng món tuần liền trước (đủ lựa chọn, đồ uống). Form. Quyền Sửa.</summary>
        [HttpPost("CopyPreviousWeek")]
        public async Task<IActionResult> CopyPreviousWeek([FromForm] MenuActionRequest request)
        {
            try
            {
                if (null == request)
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

        /// <summary>MENU-SET-2: Xóa trắng tuần – bỏ menu ở cả 28 ô (thực đơn Nháp). Form. Quyền Sửa.</summary>
        [HttpPost("ClearWeek")]
        public async Task<IActionResult> ClearWeek([FromForm] MenuActionRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ClearWeek(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ClearWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MENU-SET-2 (D-207 d): Rút lại thực đơn đã gửi duyệt về Nháp để sửa. Form. Quyền Sửa.</summary>
        [HttpPost("RecallWeek")]
        public async Task<IActionResult> RecallWeek([FromForm] MenuActionRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.RecallWeek(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RecallWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MENU-SET-2 (D-207 d): COO trả lại thực đơn đã gửi – Note = lý do (bắt buộc). Form. Quyền Duyệt thực đơn tuần.</summary>
        [Security.Permission("menu-menu", PermissionAction.Approve, OrScreens = ["week-plan-menu-l1", "week-plan-menu-l2"])] // KHT-2 (D-228 c): hai cấp COO → Tổng giám đốc
        [HttpPost("ReturnWeek")]
        public async Task<IActionResult> ReturnWeek([FromForm] MenuActionRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ReturnWeek(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ReturnWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MENU-SET-2 (D-207 d): COO Duyệt &amp; công bố một lần bấm (một transaction: Nháp đã gửi → Đã công bố, giữ mọi kiểm của Duyệt + Công bố). Form. Quyền Duyệt thực đơn tuần.</summary>
        [Security.Permission("menu-menu", PermissionAction.Approve, OrScreens = ["week-plan-menu-l1", "week-plan-menu-l2"])] // KHT-2 (D-228 c): hai cấp COO → Tổng giám đốc
        [HttpPost("ApprovePublish")]
        public async Task<IActionResult> ApprovePublish([FromForm] MenuActionRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ApprovePublish(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ApprovePublish: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.11: 5 gợi ý món cho ô (cùng nhóm → có công thức → chưa dùng 14 ngày → giữ FC) + FC% mới. Quyền Xem.</summary>
        [HttpGet("SuggestDish")]
        public async Task<IActionResult> SuggestDish([FromQuery] AppDelicare.Model.Model.MenuSuggestRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SuggestDish(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SuggestDish: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.11: gửi duyệt – khóa khi còn ô trống / món thiếu công thức / FC vượt; hợp lệ → báo COO. Quyền Sửa.</summary>
        [HttpPost("SubmitWeek")]
        public async Task<IActionResult> SubmitWeek([FromForm] MenuActionRequest request)
        {
            try
            {
                if (null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SubmitWeek(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SubmitWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.11: mẫu Excel thực đơn tuần (sheet "1. Menu": Buổi · Lựa chọn · Nhóm món · T2…CN, điền sẵn món) – khung để điền, quyền Xem.</summary>
        [HttpGet("GetWeekTemplate")]
        public async Task<IActionResult> GetWeekTemplate([FromQuery] AppDelicare.Model.Model.MenuWeekRequest request)
        {
            try
            {
                var r = await _service.ExportWeekTemplate(request ?? new());
                if (r.ResponseCode != 200 || r.Data == null)
                {
                    return Ok(r);
                }
                return File(r.Data, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"ThucDon_Tuan_{(request?.WeekStart ?? DateTime.Today):yyyyMMdd}.xlsx");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportWeekTemplate: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>UI-6.11: tải Excel thực đơn tuần – apply=false xem trước khớp món, apply=true ghi (picks = JSON {"hàng|thứ": dishId} chọn tay). Form. Quyền Nhập.</summary>
        [HttpPost("ImportWeek")]
        public async Task<IActionResult> ImportWeek([FromForm] Guid menuId, [FromForm] bool apply, [FromForm] string? picks, IFormFile? file)
        {
            try
            {
                if (file == null || !Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(ConstantHelper.Message.FileCorrectFormat);
                }
                var map = string.IsNullOrWhiteSpace(picks) ? null : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, Guid>>(picks);
                await using var stream = file.OpenReadStream();
                using var copy = new MemoryStream();
                await stream.CopyToAsync(copy);
                copy.Position = 0;
                return Ok(await _service.ImportWeek(menuId, copy, apply, map));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ImportWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>MENU-SET-2: tạo thực đơn tuần – mặc định khung + Gợi ý cả tuần theo menu; SourceId = nhân bản tuần chọn; Blank = khung trống. Form. Quyền Thêm.</summary>
        [HttpPost("CreateWeek")]
        public async Task<IActionResult> CreateWeek([FromForm] MenuWeekCreateRequest request)
        {
            try
            {
                // TDM-2 (D-224 a, b): Mode = SUGGEST · BLANK · COPY (SourceId) · DISH; form cũ (weekStart, sourceId, blank) vẫn dùng được.
                return Ok(await _service.CreateWeek(request ?? new()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>TDM-2 (D-224 b): đổi kiểu lập của tuần (chỉ Nháp; còn món → Confirm). Form. Quyền Sửa.</summary>
        [HttpPost("ChangeWeekMode")]
        public async Task<IActionResult> ChangeWeekMode([FromForm] MenuWeekModeRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ChangeWeekMode(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ChangeWeekMode: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>TDM-2 (D-224 g): đặt / bỏ Không phục vụ cho bữa của một ngày (Nháp, ngày chưa khóa). Form. Quyền Sửa.</summary>
        [HttpPost("SetNoServe")]
        public async Task<IActionResult> SetNoServe([FromForm] MenuNoServeRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SetNoServe(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SetNoServe: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>BE2.1 (spec 6.2 GET menus): thực đơn + số dòng / món, số khách được phân công, suất đã đặt.</summary>
        [HttpGet("GetList")]
        public async Task<IActionResult> GetList([FromQuery] MenuListRequest request)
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

        // ============================================================ MENU-SET-1 (D-207 a, b, k): Danh sách menu – quyền riêng "menu-set"
        /// <summary>Danh sách menu + dải đủ menu theo cặp bữa, trần theo bữa. Lọc: tìm, bữa, trạng thái, chỉ vượt trần.</summary>
        [Security.Permission("menu-set", PermissionAction.View)]
        [HttpGet("GetSetList")]
        public async Task<IActionResult> GetSetList([FromQuery] AppDelicare.Model.Model.MenuSetSearchRequest request)
        {
            try
            {
                return Ok(await _service.GetSetList(request ?? new()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSetList: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Chi tiết menu: món + công thức + lịch dùng.</summary>
        [Security.Permission("menu-set", PermissionAction.View)]
        [HttpGet("GetSetDetail")]
        public async Task<IActionResult> GetSetDetail(Guid id)
        {
            try
            {
                return Ok(await _service.GetSetDetail(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSetDetail: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Món chọn được cho menu (món đang dùng, cờ có công thức khóa, giá thành chuẩn).</summary>
        [Security.Permission("menu-set", PermissionAction.View)]
        [HttpGet("GetSetDishes")]
        public async Task<IActionResult> GetSetDishes()
        {
            try
            {
                return Ok(await _service.GetSetDishes());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSetDishes: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Tính thử giá NL / FC theo bữa khi đang nhập form (không ghi). JSON – có danh sách món lồng.</summary>
        [Security.Permission("menu-set", PermissionAction.View)]
        [HttpPost("PreviewSet")]
        public async Task<IActionResult> PreviewSet([FromBody] AppDelicare.Model.Model.MenuSetSaveRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.PreviewSet(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PreviewSet: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Tạo menu (mã MS- máy chủ cấp). JSON – có danh sách món lồng.</summary>
        [Security.Permission("menu-set", PermissionAction.Add)]
        [HttpPost("InsertSet")]
        public async Task<IActionResult> InsertSet([FromBody] AppDelicare.Model.Model.MenuSetSaveRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.InsertSet(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " InsertSet: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Sửa menu. JSON – có danh sách món lồng.</summary>
        [Security.Permission("menu-set", PermissionAction.Edit)]
        [HttpPut("UpdateSet")]
        public async Task<IActionResult> UpdateSet([FromBody] AppDelicare.Model.Model.MenuSetSaveRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request || request.Id == null)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.UpdateSet(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UpdateSet: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Sao chép thành menu mới (đang Ngừng).</summary>
        [Security.Permission("menu-set", PermissionAction.Add)]
        [HttpPost("CopySet")]
        public async Task<IActionResult> CopySet([FromForm] Guid id)
        {
            try
            {
                return Ok(await _service.CopySet(id));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CopySet: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Ngừng / dùng lại menu (dùng lại khi vượt trần hoặc có món chưa khóa công thức → chặn).</summary>
        [Security.Permission("menu-set", PermissionAction.Edit)]
        [HttpPost("SaveSetActive")]
        public async Task<IActionResult> SaveSetActive([FromForm] Guid id, [FromForm] bool active)
        {
            try
            {
                return Ok(await _service.SaveSetActive(id, active));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveSetActive: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

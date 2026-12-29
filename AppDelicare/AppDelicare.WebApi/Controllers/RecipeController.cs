using Microsoft.AspNetCore.Mvc;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Services.Interface;
using AppDelicare.Model.Request.Custom;
using Serilog;
using System.Net;

namespace AppDelicare.WebApi.Controllers
{
    public class RecipeController(IRecipeService service) : BaseController
    {
        private readonly IRecipeService _service = service;

        [HttpGet("GetAll")]
        public async Task<IActionResult> GetAll([FromQuery] RecipeSearchRequest request)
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
        public async Task<IActionResult> Insert([FromForm] RecipeRequest request)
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
        public async Task<IActionResult> Update([FromForm] RecipeRequest request)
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
                RecipeRequest request = new()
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

        /// <summary>T45R: các phiên bản công thức của món (mới nhất trước) kèm dòng định lượng và giá vốn NVL / suất.</summary>
        [HttpGet("GetByDishId")]
        public async Task<IActionResult> GetByDishId(Guid dishId)
        {
            try
            {
                return Ok(await _service.GetByDishId(dishId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetByDishId: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T45R: tạo phiên bản mới (Draft); có thể sao chép dòng từ phiên bản cũ (copyFromRecipeId). Món đang có bản Draft / chờ duyệt → lỗi.</summary>
        [HttpPost("CreateVersion")]
        public async Task<IActionResult> CreateVersion([FromForm] RecipeVersionRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.CreateVersion(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CreateVersion: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T45R: gửi duyệt (Draft → PendingApproval, cần ≥ 1 dòng định lượng) và tạo ApprovalRequest RECIPE_VERSION.</summary>
        [HttpPost("Submit")]
        public async Task<IActionResult> Submit([FromForm] Guid id, [FromForm] DateTime? effectiveFrom, [FromForm] string? reason = null)
        {
            try
            {
                return Ok(await _service.Submit(id, effectiveFrom, reason));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Submit: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>T45R: duyệt công thức (PendingApproval → Approved). Quyền: mục menu "Phê duyệt › Công thức" (D-31).</summary>
        [Security.Permission("menu-recipe", PermissionAction.Approve)]
        [HttpPost("Approve")]
        public async Task<IActionResult> Approve([FromForm] RecipeDecisionRequest request)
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

        /// <summary>T45R: từ chối (→ Draft), bắt buộc lý do (note). Quyền duyệt như Approve.</summary>
        [Security.Permission("menu-recipe", PermissionAction.Approve)]
        [HttpPost("Reject")]
        public async Task<IActionResult> Reject([FromForm] RecipeDecisionRequest request)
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

        /// <summary>T45R: khóa công thức đã duyệt, áp dụng từ ngày effectiveFrom: bản cũ → Obsolete, SnapshotJson, giá thành chuẩn mới, Dish.StandardCost.</summary>
        [Security.Permission("menu-recipe", PermissionAction.Approve)]
        [HttpPost("Lock")]
        public async Task<IActionResult> Lock([FromForm] RecipeLockRequest request)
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

        /// <summary>T45R: giá vốn NVL cho mealCount suất theo giá NCC ưu tiên đang hiệu lực (dòng thiếu giá / quy đổi có cảnh báo).</summary>
        [HttpGet("CalculateCost")]
        public async Task<IActionResult> CalculateCost(Guid id, decimal mealCount = 1, DateTime? on = null)
        {
            try
            {
                return Ok(await _service.CalculateCost(id, mealCount, on));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CalculateCost: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>
        /// CT-1 (D-181 e): kiểm ngày áp dụng phiên bản – chặn ngày đã có kế hoạch SX phát hành ("Sớm nhất dd/mm"), bảng nguyên liệu lệch trên các ngày
        /// đã có đơn mua đã duyệt / đã gửi NCC, cờ không đặt kịp, có cần lý do / COO hậu kiểm không. Chỉ đọc.
        /// </summary>
        [HttpGet("CheckApply")]
        public async Task<IActionResult> CheckApply(Guid id, DateTime? effectiveFrom = null)
        {
            try
            {
                return Ok(await _service.CheckApply(id, effectiveFrom));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CheckApply: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>
        /// CT-1 (D-181 d): áp dụng ngay bản Nháp / Đã duyệt từ ngày chọn. Quyền = duyệt công thức cấp cuối (COO) hoặc cấp 1 (Bếp trưởng);
        /// Bếp trưởng bắt buộc lý do, hệ thống tạo hậu kiểm cho COO (Đồng ý / Hoàn tác ở Phê duyệt › Công thức chế biến).
        /// </summary>
        [Security.Permission("menu-recipe", PermissionAction.Approve, OrScreens = ["menu-recipe-l1"])]
        [HttpPost("ApplyNow")]
        public async Task<IActionResult> ApplyNow([FromForm] RecipeApplyRequest request)
        {
            try
            {
                if (!ModelState.IsValid || null == request)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.ApplyNow(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ApplyNow: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>DLM-3: bỏ bản nháp đang mở của món, món trở lại công thức đang áp dụng.</summary>
        [Security.Permission("menu-recipe", PermissionAction.Edit)]
        [HttpPost("DiscardPortion")]
        public async Task<IActionResult> DiscardPortion(Guid dishId)
        {
            try
            {
                return Ok(await _service.DiscardPortion(dishId));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DiscardPortion: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>DLM-4 (D-230 h): giao diện hỏi công tắc định lượng 1 suất đang bật hay tắt (không có dữ liệu nghiệp vụ → không gắn quyền màn).</summary>
        [Security.SkipPermission]
        [HttpGet("GetPortionConfig")]
        public IActionResult GetPortionConfig()
        {
            try
            {
                return Ok(_service.GetPortionConfig());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetPortionConfig: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>KHT-FINAL: món còn thịt / cá chưa khai hao hụt nấu, đồ khô chưa khai tỷ lệ nở (bộ lọc danh sách Món ăn, chỉ cảnh báo).</summary>
        [HttpGet("GetCookGaps")]
        public async Task<IActionResult> GetCookGaps()
        {
            try
            {
                return Ok(await _service.GetCookGaps());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetCookGaps: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>DLM-2 (D-230 a–f): định lượng 1 suất của món – nguyên liệu chín / sống, giá vốn, chi phí nguyên liệu trên giá bán; số đang áp dụng cạnh số mới.</summary>
        [HttpGet("GetPortion")]
        public async Task<IActionResult> GetPortion(Guid dishId, decimal? size = null)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.GetPortion(dishId, size));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetPortion: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>DLM-2: tính thử thay đổi chưa lưu (không ghi). JSON vì có danh sách dòng.</summary>
        [Security.Permission("menu-recipe", PermissionAction.View)]
        [HttpPost("PreviewPortion")]
        public async Task<IActionResult> PreviewPortion([FromBody] DishPortionRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.PreviewPortion(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PreviewPortion: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>DLM-3 (D-230 f, g): ghi định lượng vào bản nháp, tự tạo bản mới. Quyền sửa công thức (bếp). JSON vì có danh sách dòng.</summary>
        [Security.Permission("menu-recipe", PermissionAction.Edit)]
        [HttpPost("SavePortion")]
        public async Task<IActionResult> SavePortion([FromBody] DishPortionRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ConstantHelper.Message.ModelStateMessage);
                }
                return Ok(await _service.SavePortion(request));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SavePortion: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

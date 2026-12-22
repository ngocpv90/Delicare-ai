using System.Net;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using AppDelicare.WebApi.Security;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// UI-6.51 (D-137): màn "Kế hoạch mua" (thay khối Kế hoạch mua 7 ngày, giữ route / quyền <c>scm-requirement</c> – UI-6.44).
    /// Xem = Xem màn; chạy ngay / đặt = Thêm; giữ chuẩn / đổi tỷ lệ / sửa chia NCC = Sửa.
    /// </summary>
    public class PurchasePlanController(IPurchasePlanService service) : BaseController
    {
        private const string Screen = "scm-purchase"; // PM-1 (D-180 f): Kế hoạch mua → màn Mua hàng
        private const string SlipScreen = "scm-purchase";
        private readonly IPurchasePlanService _service = service;

        private async Task<IActionResult> Call<T>(string name, Func<Task<T>> call)
        {
            try
            {
                return Ok(await call());
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "] ", name, ": ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Ma trận nguyên liệu × ngày cần (From mặc định hôm nay, Days mặc định 7) + 5 chỉ số.</summary>
        [HttpGet("GetBoard")]
        [Permission(Screen, PermissionAction.View)]
        public Task<IActionResult> GetBoard([FromQuery] PurchasePlanBoardRequest request) => Call(nameof(GetBoard), () => _service.GetBoard(request ?? new PurchasePlanBoardRequest()));

        /// <summary>Chi tiết 5 bước của một ô (IngredientId, NeedDate).</summary>
        [HttpGet("GetCell")]
        [Permission(Screen, PermissionAction.View)]
        public Task<IActionResult> GetCell([FromQuery] PurchasePlanCellRequest request) => Call(nameof(GetCell), () => _service.GetCell(request ?? new PurchasePlanCellRequest()));

        /// <summary>"Tính lại ngay": chạy đúng luồng job cho phần đến hạn đặt (OnlyDue) – hoặc "Đặt ngay" một ô (IngredientId + NeedDate).</summary>
        [HttpPost("Run")]
        [Permission(Screen, PermissionAction.Add)]
        public Task<IActionResult> Run([FromBody] PurchasePlanRunRequest request) => Call(nameof(Run), () => _service.Run(request ?? new PurchasePlanRunRequest()));

        /// <summary>"Đặt phần hôm nay (N)": phần đến hạn đặt tới hôm nay (như job).</summary>
        [HttpPost("OrderToday")]
        [Permission(Screen, PermissionAction.Add)]
        public Task<IActionResult> OrderToday([FromBody] PurchasePlanRunRequest? request)
            => Call(nameof(OrderToday), () => _service.Run(new PurchasePlanRunRequest { OnlyDue = true, OrganizationUnitId = request?.OrganizationUnitId, Note = request?.Note }));

        /// <summary>SCB-3.2 (D-161 f): tab Đơn tuần – WeekStart = ngày bất kỳ trong tuần giao (trống = tuần sau).</summary>
        [HttpGet("GetWeeklyOrder")]
        [Permission(Screen, PermissionAction.View)]
        public Task<IActionResult> GetWeeklyOrder([FromQuery] PurchaseWeeklyOrderRequest request) => Call(nameof(GetWeeklyOrder), () => _service.GetWeeklyOrder(request ?? new PurchaseWeeklyOrderRequest()));

        /// <summary>SCB-3.2: chốt đơn tuần ngay (trước giờ chốt Thứ 7) – lập đề nghị / đơn mua theo NCC × ngày giao gom số DT-.</summary>
        [HttpPost("LockWeek")]
        [Permission(Screen, PermissionAction.Add)]
        public Task<IActionResult> LockWeek([FromForm] PurchaseWeeklyOrderRequest request) => Call(nameof(LockWeek), () => _service.LockWeek(request ?? new PurchaseWeeklyOrderRequest()));

        /// <summary>SCB-3.2: ghi đã gửi NCC cho đơn tuần Đã duyệt (một NCC hoặc tất cả) sau khi gửi Excel / tin.</summary>
        [HttpPost("MarkWeekSent")]
        [Permission(Screen, PermissionAction.Edit)]
        public Task<IActionResult> MarkWeekSent([FromForm] PurchaseWeeklyMarkSentRequest request) => Call(nameof(MarkWeekSent), () => _service.MarkWeekSent(request));

        /// <summary>SCB-3.3b (D-162 i): điều chỉnh % dự kiến của khách cho tuần (áp lên dự báo trước khi tính nhu cầu) – lý do bắt buộc, lưu nhật ký.</summary>
        [HttpPost("SetForecastAdjust")]
        [Permission(Screen, PermissionAction.Edit)]
        public Task<IActionResult> SetForecastAdjust([FromForm] PurchaseWeeklyAdjustRequest request) => Call(nameof(SetForecastAdjust), () => _service.SetForecastAdjust(request));

        /// <summary>PM-1.1 (D-180 b): tab "Kế hoạch mua" màn Mua hàng – lưới nguyên liệu × ngày giao (thiếu / dư / chờ duyệt / đủ).</summary>
        [HttpGet("GetWeekPlan")]
        [Permission(SlipScreen, PermissionAction.View)]
        public Task<IActionResult> GetWeekPlan([FromQuery] AppDelicare.Model.Request.Custom.PurchaseWeekPlanRequest request) => Call(nameof(GetWeekPlan), () => _service.GetWeekPlan(request ?? new()));

        /// <summary>MH-1.2 (D-217 b): tab Nguyên liệu ở Đăng ký suất tuần / Đơn hàng theo ngày – xem theo quyền màn đang mở (hoặc Mua hàng).</summary>
        [HttpGet("GetMaterialShortage")]
        [Permission("crm-order-week", PermissionAction.View, OrScreens = ["crm-order", SlipScreen])]
        public Task<IActionResult> GetMaterialShortage([FromQuery] AppDelicare.Model.Request.Custom.MaterialGapRequest request) => Call(nameof(GetMaterialShortage), () => _service.GetMaterialShortage(request ?? new()));

        /// <summary>PM-1.1: gợi ý dòng trang Lập phiếu (ngày mai / mọi ô thiếu / ô chọn) + NCC gợi ý, giá. [FromBody] vì có danh sách ô.</summary>
        [HttpPost("GetSlipDraft")]
        [Permission(SlipScreen, PermissionAction.View)]
        public Task<IActionResult> GetSlipDraft([FromBody] AppDelicare.Model.Request.Custom.PurchaseSlipDraftRequest request) => Call(nameof(GetSlipDraft), () => _service.GetSlipDraft(request ?? new()));

        /// <summary>MH-1.4 (D-217 e): dòng "+ Thêm nguyên liệu" của trang Lập phiếu. [FromBody] vì có danh sách.</summary>
        [HttpPost("GetSlipRows")]
        [Permission(SlipScreen, PermissionAction.View)]
        public Task<IActionResult> GetSlipRows([FromBody] AppDelicare.Model.Request.Custom.PurchaseSlipRowsRequest request) => Call(nameof(GetSlipRows), () => _service.GetSlipRows(request ?? new()));

        /// <summary>SCB-3.2: Excel đơn tuần – mỗi NCC một trang.</summary>
        [HttpGet("ExportWeek")]
        [Permission(Screen, PermissionAction.Export)]
        public async Task<IActionResult> ExportWeek([FromQuery] PurchaseWeeklyOrderRequest request)
        {
            try
            {
                var r = await _service.ExportWeek(request ?? new PurchaseWeeklyOrderRequest());
                if (r.ResponseCode != 200 || r.Data == null)
                {
                    return Ok(r);
                }
                string week = request?.WeekStart?.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture) ?? "tuan-sau";
                return File(r.Data, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Don-mua-tuan-{week}.xlsx");
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "] ExportWeek: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>Giữ 100% nguyên liệu chuẩn (SharePct = 0) / đổi tỷ lệ thay thế cho một ngày cần – bắt buộc lý do, lưu lịch sử.</summary>
        [HttpPost("OverrideSubstitute")]
        [Permission(Screen, PermissionAction.Edit)]
        public Task<IActionResult> OverrideSubstitute([FromBody] PurchasePlanOverrideSubstituteRequest request) => Call(nameof(OverrideSubstitute), () => _service.OverrideSubstitute(request));

        /// <summary>
        /// UI-6.54 (D-149 g): đổi / chia NCC của (nguyên liệu, ngày cần) – tổng 100%, lý do bắt buộc, NCC có giá hiệu lực (kể cả chưa có tỷ lệ).
        /// Scope <c>once</c> (mặc định): chỉ ngày này – Trưởng mua hàng duyệt; đơn mua chưa gửi NCC → hủy + lập lại, đã gửi → chặn. Trống = về tỷ lệ tính.
        /// Scope <c>always</c>: lưu tỷ lệ cố định vào Bảng giá NCC – thêm quyền Sửa <c>scm-supplier-material</c> (không có → HTTP 403).
        /// </summary>
        [HttpPost("OverrideSplit")]
        [Permission(Screen, PermissionAction.Edit)]
        public async Task<IActionResult> OverrideSplit([FromBody] PurchasePlanOverrideSplitRequest request)
        {
            try
            {
                var result = await _service.OverrideSplit(request ?? new PurchasePlanOverrideSplitRequest());
                return result.ResponseCode == (int)HttpStatusCode.Forbidden ? StatusCode((int)HttpStatusCode.Forbidden, result) : Ok(result);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "] OverrideSplit: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }
    }
}

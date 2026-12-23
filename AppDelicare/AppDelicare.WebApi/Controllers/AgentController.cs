using System.Net;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Agent;
using AppDelicare.Services.Interface;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace AppDelicare.WebApi.Controllers
{
    /// <summary>
    /// AI-6 (D-133) – Trợ lý AI: Trung tâm agent (<c>ai-agents</c>), Nhật ký agent (<c>ai-agent-log</c>), Lịch chạy (<c>ai-schedule</c>).
    /// Bật / tắt agent = Sửa Trung tâm agent (CEO / COO / FIN-IT) – đổi BotConfiguration.BotStatus, ToolGateway kiểm mỗi lời gọi nên có hiệu lực ngay.
    /// </summary>
    public class AgentController(IAgentAdminService service, IAgentFlowService flows, AppDelicare.Services.Implement.Knowledge.IKnowledgeService knowledge, IAgentCostService cost, IAgentChatService chat, IAgentCenterService center, AppDelicare.Services.Implement.Agent.IAgentQuickService quick, IAgentMonitorService monitor, IAgentQuotaService quota, IAgentUsageReportService usage, IAssistantFileService files) : BaseController
    {
        private readonly IAssistantFileService _files = files;
        private readonly IAgentQuotaService _quota = quota;
        private readonly IAgentUsageReportService _usage = usage;
        private readonly IAgentMonitorService _monitor = monitor;
        private readonly IAgentCenterService _center = center;
        private readonly AppDelicare.Services.Implement.Agent.IAgentQuickService _quick = quick;
        private readonly IAgentChatService _chat = chat;
        private readonly IAgentCostService _cost = cost;
        private readonly AppDelicare.Services.Implement.Knowledge.IKnowledgeService _knowledge = knowledge;
        private readonly IAgentAdminService _service = service;
        private readonly IAgentFlowService _flows = flows;

        private async Task<IActionResult> Run<T>(string name, Func<Task<T>> call)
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

        [HttpGet("GetAll")]
        [Security.Permission("ai-agents", PermissionAction.View)]
        public Task<IActionResult> GetAll() => Run(nameof(GetAll), _service.GetAll);

        [HttpGet("GetById")]
        [Security.Permission("ai-agents", PermissionAction.View)]
        public Task<IActionResult> GetById([FromQuery] string? code) => Run(nameof(GetById), () => _service.GetById(code));

        [HttpPost("SaveIsActive")]
        [Security.Permission("ai-agents", PermissionAction.Edit)]
        public Task<IActionResult> SaveIsActive([FromForm] string? code, [FromForm] bool active) => Run(nameof(SaveIsActive), () => _service.SaveIsActive(code, active));

        [HttpGet("GetActivity")]
        [Security.Permission("ai-agent-log", PermissionAction.View, OrScreens = ["ai-agents"])]
        public Task<IActionResult> GetActivity([FromQuery] AgentActivityRequest request) => Run(nameof(GetActivity), () => _service.GetActivity(request ?? new AgentActivityRequest()));

        /// <summary>AI-11 (D-133): luồng liên phòng của 1 ngày – dựng từ CorrelationId (sự kiện → agent → đề xuất → duyệt → kết quả → tin).</summary>
        [HttpGet("GetFlows")]
        [Security.Permission("ai-flow", PermissionAction.View, OrScreens = ["ai-agents"])]
        public Task<IActionResult> GetFlows([FromQuery] DateTime? date) => Run(nameof(GetFlows), () => _flows.GetFlows(date));

        /// <summary>AI-11: bật / tắt 1 việc theo lịch (ghi app-delicare-agents/schedules.json – Hermes đọc lại).</summary>
        /// <summary>AI-12 (D-133): việc agent theo dõi (thư mục 98 kho tri thức) – theo quyền thư mục kho của người xem.</summary>
        /// <summary>AI-13 (D-133): chi phí Trợ lý AI theo agent / ngày của 1 tháng (yyyy-MM, trống = tháng này) + ngân sách.</summary>
        /// <summary>AI-14 (D-133): chat với agent trên web – mọi người đã đăng nhập; công cụ agent chạy với quyền giao nhau agent ∩ người hỏi (vé ký HMAC).</summary>
        [HttpPost("Chat")]
        [Security.SkipPermission]
        public Task<IActionResult> Chat([FromBody] AgentChatRequest request) => Run(nameof(Chat), () => _chat.Chat(request ?? new AgentChatRequest()));

        /// <summary>AI-21 (D-138 g): chi phí AI chỉ CEO / COO / FIN-IT (mục quyền ẩn ai-cost) – người khác 403.</summary>
        [HttpGet("GetCost")]
        [Security.Permission("ai-cost", PermissionAction.View)]
        public Task<IActionResult> GetCost([FromQuery] string? month) => Run(nameof(GetCost), () => _cost.GetCost(month));

        /// <summary>AI-25.7 (D-151 a): đổi ngân sách AI / tháng (mở lại chat AI khi đã chặn vì hết ngân sách) – quyền Sửa mục ai-cost (CEO, FIN-IT), ghi AuditChange.</summary>
        [HttpPost("SetBudget")]
        [Security.Permission("ai-cost", PermissionAction.Edit)]
        public Task<IActionResult> SetBudget([FromBody] AgentBudgetRequest request) => Run(nameof(SetBudget), () => _cost.SetBudget(request ?? new AgentBudgetRequest()));

        /// <summary>AI-28.8 (D-214 i): hạn mức trợ lý theo phòng ban / người dùng tháng – cùng quyền xem chi phí (ai-cost).</summary>
        [HttpGet("GetQuota")]
        [Security.Permission("ai-cost", PermissionAction.View)]
        public Task<IActionResult> GetQuota([FromQuery] string? month) => Run(nameof(GetQuota), () => _quota.GetQuota(month));

        /// <summary>AI-28.8: đặt / bỏ hạn mức (0 = bỏ) – quyền Sửa ai-cost (CEO, FIN-IT), ghi AuditChange.</summary>
        [HttpPost("SetQuota")]
        [Security.Permission("ai-cost", PermissionAction.Edit)]
        public Task<IActionResult> SetQuota([FromBody] AgentQuotaRequest request) => Run(nameof(SetQuota), () => _quota.SetQuota(request ?? new AgentQuotaRequest()));

        /// <summary>AI-28.8 (D-215 h): báo cáo sử dụng trợ lý 1 ngày (mặc định hôm qua) – mục quyền "Báo cáo sử dụng trợ lý" (mặc định chỉ CEO).</summary>
        [HttpGet("GetUsageReport")]
        [Security.Permission(AgentUsageReportService.ScreenId, PermissionAction.View)]
        public Task<IActionResult> GetUsageReport([FromQuery] DateTime? date) => Run(nameof(GetUsageReport), () => _usage.GetReport(date));

        // ================= AI-29 (D-216): trợ lý nhận tệp Excel / CSV – mục quyền "Trợ lý phân tích tệp" (ai-phan-tich-tep, seed CEO, COO) =================
        /// <summary>AI-29.1: tải 1 tệp .xlsx / .csv (≤ 20 MB) – kiểm theo nội dung, lưu tên ngẫu nhiên, chỉ người tải mở được, tự xóa sau 7 ngày.</summary>
        [HttpPost("UploadFile")]
        [Security.Permission(AssistantFileService.ScreenId, PermissionAction.View)]
        [RequestSizeLimit(26 * 1024 * 1024)]
        public async Task<IActionResult> UploadFile(IFormFile? file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(ConstantHelper.Message.ModelStateMessage);
            }
            try
            {
                using var ms = new MemoryStream();
                await file.CopyToAsync(ms);
                return Ok(await _files.Upload(file.FileName, ms.ToArray()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UploadFile: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpGet("GetFiles")]
        [Security.Permission(AssistantFileService.ScreenId, PermissionAction.View)]
        public Task<IActionResult> GetFiles() => Run(nameof(GetFiles), _files.GetFiles);

        [HttpDelete("DeleteFile")]
        [Security.Permission(AssistantFileService.ScreenId, PermissionAction.View)]
        public Task<IActionResult> DeleteFile([FromQuery] string? id) => Run(nameof(DeleteFile), () => _files.Delete(id));

        /// <summary>AI-29.3 (D-216 i): người tải đồng ý gửi cột lương / hồ sơ cho trợ lý (giao diện hỏi trước – không chặn cứng).</summary>
        [HttpPost("ConfirmFile")]
        [Security.Permission(AssistantFileService.ScreenId, PermissionAction.View)]
        public Task<IActionResult> ConfirmFile([FromForm] string? id) => Run(nameof(ConfirmFile), () => _files.ConfirmSensitive(id));

        /// <summary>AI-29.4 – 29.6: chạy 1 kịch bản – số do máy chủ tính (0 token). [FromBody] vì có Map (ghép tên khách) lồng nhau.</summary>
        [HttpPost("AnalyzeFile")]
        [Security.Permission(AssistantFileService.ScreenId, PermissionAction.View)]
        public Task<IActionResult> AnalyzeFile([FromBody] AppDelicare.Model.Model.AssistantFileAnalyzeRequest? request) => Run(nameof(AnalyzeFile), () => _files.Analyze(request ?? new AppDelicare.Model.Model.AssistantFileAnalyzeRequest()));

        /// <summary>AI-29.7: tải bản Excel đã đánh dấu (bản sao – tệp gốc không đổi).</summary>
        [HttpGet("DownloadMarkedFile")]
        [Security.Permission(AssistantFileService.ScreenId, PermissionAction.View)]
        public async Task<IActionResult> DownloadMarkedFile([FromQuery] string? id)
        {
            try
            {
                var (data, name, error) = await _files.GetMarked(id);
                if (data == null)
                {
                    return Ok(AppDelicare.Data.Repositories.Result<bool>.Fail(error ?? "Không tìm thấy tệp"));
                }
                return File(data, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DownloadMarkedFile: ", ex.ToString()));
                return StatusCode(Convert.ToInt32(HttpStatusCode.InternalServerError), ConstantHelper.Message.InternalServer);
            }
        }

        [HttpGet("GetTasks")]
        [Security.Permission("ai-tasks", PermissionAction.View)]
        public Task<IActionResult> GetTasks([FromQuery] bool includeDone = false) => Run(nameof(GetTasks), () => _center.GetTasks(includeDone));

        /// <summary>AI-21 (D-138 d): "Đã xử lý" 1 việc – ghi chú vào sổ việc / ghi chú việc thư mục 98.</summary>
        [HttpPost("CloseTask")]
        [Security.Permission("ai-tasks", PermissionAction.Edit)]
        public Task<IActionResult> CloseTask([FromBody] AgentCloseTaskRequest request) => Run(nameof(CloseTask), () => _center.CloseTask(request ?? new AgentCloseTaskRequest()));

        /// <summary>AI-21: Tổng quan Trung tâm Agent (13 agent, lượt hôm nay, lịch, kho tri thức, việc mở, bước luồng cần chú ý, hoạt động gần đây).</summary>
        [HttpGet("GetOverview")]
        [Security.Permission("ai-agents", PermissionAction.View)]
        public Task<IActionResult> GetOverview() => Run(nameof(GetOverview), _center.GetOverview);

        /// <summary>AI-21 (D-138 f): danh sách agent cho tab Chat – ai vào được Trung tâm Agent (bất kỳ tab nào) đều xem.</summary>
        /// <summary>AI-25.1 (D-143): câu hỏi nhanh người dùng được hỏi (quyền Xem màn của công cụ) – agent (trống = mọi agent), kênh web / VH / DH.</summary>
        [HttpGet("GetQuick")]
        [Security.SkipPermission]
        public Task<IActionResult> GetQuick([FromQuery] string? agent, [FromQuery] string? kenh) => Run(nameof(GetQuick), () => _quick.GetQuick(agent, kenh));

        /// <summary>AI-25.1: chạy 1 câu nhanh – KHÔNG qua AI (0 token), bằng quyền người hỏi; kết quả đã che / cắt dòng + tóm tắt theo mẫu.</summary>
        [HttpPost("RunQuick")]
        [Security.SkipPermission]
        public Task<IActionResult> RunQuick([FromBody] AppDelicare.Services.Implement.Agent.QuickRunRequest request, [FromQuery] string? kenh) => Run(nameof(RunQuick), () => _quick.RunQuick(request ?? new AppDelicare.Services.Implement.Agent.QuickRunRequest(), kenh ?? "web"));

        /// <summary>AI-26 (D-153 c): giám sát hỏi đáp – dải sức khỏe, 6 KPI (today / 7d / 30d), bảng agent, câu cần cải thiện, hỏi nhiều nhất.
        /// Không có quyền Nhật ký agent → chỉ câu của chính mình.</summary>
        [HttpGet("GetMonitor")]
        [Security.Permission("ai-agents", PermissionAction.View)]
        public Task<IActionResult> GetMonitor([FromQuery] string? period) => Run(nameof(GetMonitor), () => _monitor.GetMonitor(period));

        /// <summary>AI-26 (D-153 d): lịch sử hỏi đáp 30 ngày (lọc + tìm, 20 dòng / trang).</summary>
        [HttpGet("GetHistory")]
        [Security.Permission("ai-agents", PermissionAction.View)]
        public Task<IActionResult> GetHistory([FromQuery] AgentHistoryRequest request) => Run(nameof(GetHistory), () => _monitor.GetHistory(request ?? new AgentHistoryRequest()));

        /// <summary>AI-26 (D-153 d): khung chi tiết 1 agent – tình hình, chức năng gọi nhiều, lỗi, cấu hình (chỉ xem).</summary>
        [HttpGet("GetAgentDetail")]
        [Security.Permission("ai-agents", PermissionAction.View)]
        public Task<IActionResult> GetAgentDetail([FromQuery] string? agent) => Run(nameof(GetAgentDetail), () => _monitor.GetAgentDetail(agent));

        /// <summary>AI-26 (D-153 c): "Giao xử lý" câu hỏi cần cải thiện → việc ở Giao việc (98 Công việc).</summary>
        [HttpPost("AssignQa")]
        [Security.Permission("ai-tasks", PermissionAction.Edit)]
        public Task<IActionResult> AssignQa([FromBody] AgentAssignRequest request) => Run(nameof(AssignQa), () => _monitor.Assign(request ?? new AgentAssignRequest()));

        /// <summary>AI-26 (D-153 g): 👍 / 👎 câu trả lời – chỉ người hỏi (kiểm trong service).</summary>
        [HttpPost("Feedback")]
        [Security.SkipPermission]
        public Task<IActionResult> Feedback([FromBody] AgentFeedbackRequest request) => Run(nameof(Feedback), () => _monitor.Feedback(request ?? new AgentFeedbackRequest()));

        /// <summary>AI-26 (D-153 e): khung trợ lý nổi – có quyền ai-bot-tro-ly không, bảng màn → agent, số việc cần chú ý, agent chọn được.</summary>
        [HttpGet("GetAssistantPanel")]
        [Security.SkipPermission]
        public Task<IActionResult> GetAssistantPanel() => Run(nameof(GetAssistantPanel), _monitor.GetAssistantPanel);

        /// <summary>KH-TEST-1.1 (D-199 c – T3): Hermes chạy / không kết nối được / chưa bật (lần kiểm gần nhất ≤ 5 phút, không gọi mô hình) – mọi người dùng đăng nhập
        /// (khung trợ lý nổi, nút "?"); chỉ trả trạng thái, không trả địa chỉ máy chủ.</summary>
        [HttpGet("GetHermesStatus")]
        [Security.SkipPermission]
        public Task<IActionResult> GetHermesStatus() => Run(nameof(GetHermesStatus), _chat.GetHermesStatus);

        [HttpGet("GetChatAgents")]
        [Security.Permission("ai-agents", PermissionAction.View, OrScreens = ["ai-tasks", "ai-flow", "ai-agent-log", "ai-schedule", "ai-cost"])]
        public Task<IActionResult> GetChatAgents() => Run(nameof(GetChatAgents), _center.GetChatAgents);

        /// <summary>AI-21 (D-138 e): 12 bước QT-SX-01 của 1 ngày (tính từ bảng sẵn có) + chuỗi xử lý theo CorrelationId.</summary>
        [HttpGet("GetFlowDay")]
        [Security.Permission("ai-flow", PermissionAction.View)]
        public Task<IActionResult> GetFlowDay([FromQuery] DateTime? date) => Run(nameof(GetFlowDay), () => _center.GetFlowDay(date));

        /// <summary>HOME-1.3 (D-200 b): Tổng quan hoạt động 12 bước của Trang chủ – mọi người dùng đăng nhập (chỉ đọc, bước mở được theo quyền màn).</summary>
        [HttpGet("GetHomeFlow")]
        [Security.SkipPermission]
        public Task<IActionResult> GetHomeFlow([FromQuery] DateTime? date) => Run(nameof(GetHomeFlow), () => _center.GetHomeFlow(date));

        /// <summary>HOME-1.2 (D-200 f): chuyển sổ việc thư mục 98 sang WorkTask – chỉ quản trị (service kiểm IsAdmin); dryRun mặc định true.</summary>
        [HttpPost("ImportTaskLedger")]
        [Security.Permission("ai-agents", PermissionAction.Edit)]
        public Task<IActionResult> ImportTaskLedger([FromForm] WorkTaskImportRequest request) => Run(nameof(ImportTaskLedger), () => _center.ImportTaskLedger(request?.DryRun ?? true));

        /// <summary>AI-12: đánh dấu Xong / mở lại / giao lại 1 việc agent theo dõi.</summary>
        [HttpPost("SetTask")]
        [Security.Permission("ai-tasks", PermissionAction.Edit)]
        public Task<IActionResult> SetTask([FromBody] AppDelicare.Services.Implement.Knowledge.KnowledgeTaskSetRequest request) => Run(nameof(SetTask), () => _knowledge.SetTask(request ?? new AppDelicare.Services.Implement.Knowledge.KnowledgeTaskSetRequest()));

        [HttpPost("SaveSchedule")]
        [Security.Permission("ai-schedule", PermissionAction.Edit)]
        public Task<IActionResult> SaveSchedule([FromForm] string? id, [FromForm] bool enabled) => Run(nameof(SaveSchedule), () => _flows.SaveSchedule(id, enabled));

        [HttpGet("GetSchedules")]
        [Security.Permission("ai-schedule", PermissionAction.View, OrScreens = ["ai-agents"])]
        public Task<IActionResult> GetSchedules() => Run(nameof(GetSchedules), _service.GetSchedules);
    }
}

using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Knowledge;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AppDelicare.Services.Implement.Agent
{
    // ======================================================================= mô hình

    public sealed class AgentCenterAgentModel
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Short { get; set; } = string.Empty;
        public string Serves { get; set; } = string.Empty;
        public string Purpose { get; set; } = string.Empty;
        public int Wave { get; set; }
        public string Color { get; set; } = string.Empty;
        /// <summary>ok = đang chạy · key = bật nhưng máy chủ chưa có khóa agent · off = chưa bật / đang tắt.</summary>
        public string State { get; set; } = "off";
        public bool Active { get; set; }
        public bool Configured { get; set; }
        public int ToolCount { get; set; }
        public int ScheduleCount { get; set; }
        public int CallsToday { get; set; }
        public int DeniedToday { get; set; }
        public int FailedToday { get; set; }
        public DateTime? LastAt { get; set; }
        /// <summary>Lần gọi gần nhất: giờ · người hỏi · công cụ (nhật ký agent 7 ngày).</summary>
        public string? LastLine { get; set; }
        public int OpenTasks { get; set; }
        public List<string> ListAsk { get; set; } = [];
        public List<string> ListCan { get; set; } = [];
    }

    public sealed class AgentFeedModel
    {
        public DateTime At { get; set; }
        public string? Agent { get; set; }
        public string Text { get; set; } = string.Empty;
        public string? Who { get; set; }
        public string? Status { get; set; }
    }

    public sealed class AgentOverviewModel
    {
        public DateTime Date { get; set; }
        public DateTime GeneratedAt { get; set; }
        public int Running { get; set; }
        public int Total { get; set; }
        public int CallsToday { get; set; }
        public int Askers { get; set; }
        public int FailedToday { get; set; }
        public int DeniedToday { get; set; }
        public int SchedulesOn { get; set; }
        public int SchedulesTotal { get; set; }
        public int KnowledgeNotes { get; set; }
        public int TasksOpen { get; set; }
        public int TasksHot { get; set; }
        public int FlowAttention { get; set; }
        public int FlowSteps { get; set; }
        public DateTime FlowDate { get; set; }
        public List<AgentCenterAgentModel> ListAgent { get; set; } = [];
        public List<AgentFeedModel> ListFeed { get; set; } = [];
    }

    public sealed class AgentTaskModel
    {
        public string Key { get; set; } = string.Empty;
        /// <summary>ALERT (cảnh báo đang mở) · FLOW (bước luồng QT-SX-01 kẹt) · NOTE (việc agent ghi ở thư mục 98).</summary>
        public string Source { get; set; } = string.Empty;
        /// <summary>HOT = cần xử lý ngay · WARN = cần chú ý.</summary>
        public string Severity { get; set; } = "WARN";
        public string Title { get; set; } = string.Empty;
        public string? Detail { get; set; }
        public List<string> ListTodo { get; set; } = [];
        public string Agent { get; set; } = string.Empty;
        public string? Owner { get; set; }
        public string? Dept { get; set; }
        public string? Due { get; set; }
        public string? CloseWhen { get; set; }
        public string? Route { get; set; }
        public string? SourceName { get; set; }
        /// <summary>OPEN · AUTO (nguồn hết điều kiện – tự đóng) · DONE (người bấm Đã xử lý).</summary>
        public string Status { get; set; } = "OPEN";
        public DateTime? OpenedAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public string? ClosedBy { get; set; }
        public string? Note { get; set; }
        /// <summary>Người xem có quyền Thêm trên màn nguồn (người làm việc đó) – lọc "Chỉ việc tôi phụ trách".</summary>
        public bool Mine { get; set; }
        /// <summary>Việc thư mục 98 (Source NOTE): đường dẫn ghi chú.</summary>
        public string? Path { get; set; }
        /// <summary>HOME-1.2 (D-200 f): dòng WorkTask của việc (số CV-…, trạng thái NEW / DOING / DONE / AUTO_CLOSED / CANCELLED).</summary>
        public Guid? TaskId { get; set; }
        public string? TaskNo { get; set; }
        public string? WorkStatus { get; set; }
    }

    public sealed class AgentTaskDeptModel
    {
        public string Dept { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public sealed class AgentTaskBoardModel
    {
        public DateTime Date { get; set; }
        public int Open { get; set; }
        public int Hot { get; set; }
        public int Warn { get; set; }
        public int ClosedToday { get; set; }
        /// <summary>Yêu cầu chờ người xem duyệt – chỉ dẫn link sang Phê duyệt (D-138 d: duyệt không nằm ở Giao việc).</summary>
        public int ApprovalsPending { get; set; }
        public List<AgentTaskModel> ListTask { get; set; } = [];
        public List<AgentTaskDeptModel> ListDept { get; set; } = [];
    }

    public sealed class AgentCloseTaskRequest
    {
        public string? Key { get; set; }
        public string? Note { get; set; }
    }

    public sealed class AgentFlowChainModel
    {
        public DateTime? At { get; set; }
        public string Kind { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        /// <summary>OK / WAIT / FAIL / INFO.</summary>
        public string Status { get; set; } = "INFO";
    }

    public sealed class AgentFlowStepDayModel
    {
        public int No { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Dept { get; set; } = string.Empty;
        public string Agent { get; set; } = string.Empty;
        public string AgentName { get; set; } = string.Empty;
        public string Screen { get; set; } = string.Empty;
        public string ScreenName { get; set; } = string.Empty;
        /// <summary>OK (Đạt) · RUN (Đang chạy) · WARN (Cần chú ý) · BAD (Có vấn đề) · WAIT (Chờ dữ liệu).</summary>
        public string Status { get; set; } = "WAIT";
        public string Note { get; set; } = string.Empty;
        public bool CanOpen { get; set; }
        /// <summary>HOME-1.3 (D-200 b): con số to + đơn vị của bước Cần chú ý / Có vấn đề (vd 2 · "mẻ lỗi / tạm giữ").</summary>
        public decimal? KeyNumber { get; set; }
        public string? KeyUnit { get; set; }
        public List<AgentFlowChainModel> ListChain { get; set; } = [];

        public AgentFlowStepDayModel Copy() => new()
        {
            No = No, Name = Name, Dept = Dept, Agent = Agent, AgentName = AgentName, Screen = Screen, ScreenName = ScreenName, Status = Status, Note = Note, CanOpen = CanOpen,
            KeyNumber = KeyNumber, KeyUnit = KeyUnit, ListChain = [.. ListChain],
        };
    }

    /// <summary>HOME-1.3 (D-200 b): khối ① Tổng quan hoạt động của Trang chủ – 12 bước (chỉ đọc) + phạm vi của người xem.</summary>
    public sealed class AgentHomeFlowModel
    {
        public DateTime Date { get; set; }
        public DateTime GeneratedAt { get; set; }
        /// <summary>true = mặc định xem cả chuỗi (Ban điều hành, quyền Luồng liên phòng, vai không có khâu riêng).</summary>
        public bool All { get; set; }
        /// <summary>Khâu của bộ phận người xem (viền nét đứt).</summary>
        public List<int> ListMine { get; set; } = [];
        /// <summary>Khâu hiện mặc định = khâu của mình + khâu liền kề.</summary>
        public List<int> ListScope { get; set; } = [];
        public List<AgentFlowStepDayModel> ListStep { get; set; } = [];
    }

    public sealed class AgentFlowDayModel
    {
        public DateTime Date { get; set; }
        public DateTime GeneratedAt { get; set; }
        public int Ok { get; set; }
        public int Run { get; set; }
        public int Warn { get; set; }
        public int Bad { get; set; }
        public int Wait { get; set; }
        public List<AgentFlowStepDayModel> ListStep { get; set; } = [];
    }

    /// <summary>
    /// AI-21 (D-138) – Trung tâm Agent (<c>#/ai-agents?tab=…</c>): Tổng quan, Giao việc, Luồng liên phòng 12 bước QT-SX-01, danh sách agent cho tab Chat.
    /// Không bảng mới: trạng thái agent = BotConfiguration + IntegrationLog (AI-6); việc = cảnh báo đang mở (<c>CommonService.GetAlerts</c> – đã lọc theo quyền Xem màn nguồn
    /// của người xem) + bước luồng "Có vấn đề" / "Cần chú ý" + việc agent ghi ở thư mục 98; mở / tự đóng / đã xử lý ghi ở sổ việc theo ngày (thư mục 98).
    /// </summary>
    public interface IAgentCenterService
    {
        Task<IResult<AgentOverviewModel>> GetOverview();
        Task<IResult<AgentTaskBoardModel>> GetTasks(bool includeDone);
        Task<IResult<AgentTaskModel>> CloseTask(AgentCloseTaskRequest request);
        Task<IResult<AgentFlowDayModel>> GetFlowDay(DateTime? date);
        Task<IResults<AgentCenterAgentModel>> GetChatAgents();
        Task<IResult<AgentHomeFlowModel>> GetHomeFlow(DateTime? date);
        Task<IResult<WorkTaskImportModel>> ImportTaskLedger(bool dryRun);
    }

    public sealed class AgentCenterService(IUnitOfWork unitOfWork, IClock clock, ICurrentActor currentActor, IPermissionService permissions, ICommonService common,
        IKnowledgeService knowledge, IAgentAdminService admin, IAgentFlowService flows, IWorkTaskService workTasks, IMemoryCache cache) : IAgentCenterService
    {
        private static Result<T> Status<T>(int code, string message) => new() { ResponseCode = code, ResponseMessage = message };

        // ---------------------------------------------------------------- danh mục hiển thị (không phải cấu hình)
        public static readonly IReadOnlyDictionary<string, string> ShortName = new Dictionary<string, string>
        {
            ["VIVI"] = "Trợ lý điều hành", ["WH"] = "Kho", ["KITCHEN"] = "Bếp", ["QA"] = "ATTP & Truy xuất", ["KNOW"] = "Thủ thư tri thức", ["SALES"] = "Kinh doanh",
            ["PLAN"] = "Kế hoạch SX", ["PROC"] = "Mua hàng", ["HR"] = "Nhân sự", ["LOG"] = "Giao vận", ["PKG"] = "Hộp khay & VS", ["ACC"] = "Kế toán", ["CSKH"] = "CSKH – Zalo",
        };

        /// <summary>AI-25.2 (D-143): câu hỏi gợi ý của từng agent = câu nhanh kênh web trong <c>quick.yaml</c> (tab Chat / thẻ agent gọi Agent/GetQuick để lọc theo quyền).</summary>
        private static List<string> Asks(string code) => [.. QuickCatalog.Load(QuickCatalog.Root()).Questions.Where(q => q.Agent == code && q.Kenh.Contains("web")).Select(q => q.Hoi).Take(4)];

        private static string AgentName(string code) => ShortName.TryGetValue(code, out var n) ? n : code;

        // ---------------------------------------------------------------- việc từ cảnh báo
        private sealed record AlertMeta(string Agent, string Dept, string Owner, string[] Todo, string Due, string Close, string SourceName);

        /// <summary>Cảnh báo → việc nên làm, phụ trách theo vai trò, hạn, điều kiện tự đóng. APPROVAL_PENDING không thành việc (D-138 d – duyệt ở Phê duyệt).</summary>
        private static readonly IReadOnlyDictionary<string, AlertMeta> AlertTasks = new Dictionary<string, AlertMeta>
        {
            [CommonService.AlertCode.StockBelowMin] = new("WH", "Mua hàng", "Mua hàng, Nhân viên kho", ["Lên đề nghị mua bổ sung về mức tồn tối thiểu", "Kiểm tra đơn mua đang về"], "Trong ngày", "tồn ≥ định mức tối thiểu", "Tồn kho"),
            [CommonService.AlertCode.LotExpiring] = new("WH", "Kho", "Nhân viên kho, Trưởng bếp", ["Ưu tiên xuất lô cận hạn cho mẻ sớm nhất (FEFO)", "Cân nhắc điều chỉnh món để dùng hết nguyên liệu cận hạn"], "Ca kế tiếp", "lô cận hạn đã xuất hết", "Tồn kho › Theo lô"),
            [CommonService.AlertCode.LotOnHold] = new("QA", "Chất lượng", "QA", ["Kết luận lô tạm giữ: thả lô hoặc lập phiếu hủy", "Ghi lý do vào nhật ký lô"], "Trong ngày", "không còn lô tạm giữ còn tồn", "Tồn kho › Theo lô"),
            [CommonService.AlertCode.QcIncomingPending] = new("QA", "Chất lượng", "QA", ["Kết luận QC đầu vào cho phiếu nhập đang chờ"], "Trước khi xuất kho", "phiếu nhập hết trạng thái Chờ QC", "QC đầu vào"),
            [CommonService.AlertCode.TemperatureOutOfRange] = new("QA", "Chất lượng", "QA, Trưởng bếp", ["Kiểm tra thiết bị, đo lại nhiệt độ", "Cách ly hàng trong khu vực nếu vượt ngưỡng kéo dài"], "Ngay", "không còn lần đo ngoài ngưỡng trong cửa sổ theo dõi", "Nhật ký nhiệt độ"),
            [CommonService.AlertCode.ComplaintOverdue] = new("CSKH", "CSKH", "CSKH, Kinh doanh", ["Liên hệ khách, cập nhật hướng xử lý phản ánh quá hạn"], "Ngay", "phản ánh quá hạn đã xử lý / đóng", "Phản ánh khách hàng"),
            [CommonService.AlertCode.ComplaintOpen] = new("CSKH", "CSKH", "CSKH", ["Phân công và cập nhật tiến độ phản ánh đang mở"], "Trong hạn xử lý", "phản ánh đã xử lý / đóng", "Phản ánh khách hàng"),
            [CommonService.AlertCode.OutboundFailed] = new("VIVI", "IT", "IT", ["Kiểm tra kênh gửi (Telegram / Zalo / email) và gửi lại tin lỗi"], "Trong ngày", "không còn tin gửi lỗi", "Tin nhắn gửi đi"),
            [CommonService.AlertCode.AccountResignedOpen] = new("HR", "Nhân sự", "IT, Nhân sự", ["Khóa tài khoản của nhân viên đã nghỉ"], "Trong ngày", "tài khoản đã khóa", "Tài khoản"),
            [CommonService.AlertCode.ShiftShort] = new("HR", "Nhân sự", "Nhân sự, Trưởng bộ phận", ["Bổ sung người vào ca đang thiếu"], "Trước ngày làm", "ca đủ người", "Phân ca"),
            [CommonService.AlertCode.CleanTraysShort] = new("PKG", "Hộp khay", "Tổ vệ sinh, Giao vận", ["Ưu tiên vệ sinh khay cho chuyến sáng mai", "Báo Giao vận nếu phải dùng hộp thay thế"], "Trước ca giao", "đủ khay sạch cho ngày mai", "Vệ sinh khay hộp"),
            [CommonService.AlertCode.RouteNotReady] = new("LOG", "Giao vận", "Điều phối giao vận", ["Kiểm tra đóng gói / xếp xe chuyến sắp xuất bến"], "Trước giờ xuất bến", "chuyến đủ hàng hoặc đã xuất bến", "Điều phối giao hàng"),
        };

        // ---------------------------------------------------------------- 12 bước QT-SX-01
        private sealed record StepDef(int No, string Name, string Dept, string Agent, string Screen, string ScreenName, string[] Todo, string Owner, string Due, string Close, bool AlertBacked);

        /// <summary>QT-SX-01: đơn hàng → báo cáo. Bước có cảnh báo tương ứng (5, 8, 11) không sinh thêm việc (việc đã sinh từ cảnh báo).</summary>
        private static StepDef[] Defs =>
        [
            new(1, "Nhận & chốt đơn", "Kinh doanh", "SALES", "crm-order", "Đơn đặt suất", ["Liên hệ khách chốt số suất trước giờ khóa đơn"], "Kinh doanh", "Trước giờ khóa đơn", "đơn của ngày đã xác nhận / khóa", false),
            new(2, "Thực đơn", "Bếp / Kinh doanh", "PLAN", "menu-menu", "Thực đơn tuần", ["Lập / duyệt thực đơn cho ngày"], "Trưởng bếp, Kinh doanh", "Trước giờ khóa đơn", "thực đơn của ngày đã duyệt", false),
            new(3, "Đổi món chờ khách", "Kinh doanh", "SALES", "menu-menu", "Thực đơn tuần", ["Xử lý đề xuất đổi món đang chờ"], "Kinh doanh", "Trước giờ khóa đơn", "không còn đề xuất đổi món chờ", false),
            new(4, "Kế hoạch sản xuất", "Bếp", "PLAN", "prod-plan", "Kế hoạch sản xuất", ["Lập / duyệt kế hoạch sản xuất theo đơn đã khóa"], "Kế hoạch sản xuất", "Trước ca nấu", "kế hoạch của ngày đã duyệt", false),
            new(5, "Nguyên liệu & thiếu hụt", "Kho", "WH", "scm-inv-balance", "Tồn kho", [], "Nhân viên kho, Mua hàng", "Trong ngày", "đủ nguyên liệu, hết lô quá hạn", true),
            new(6, "Mua hàng (PO)", "Mua hàng", "PROC", "scm-purchase", "Mua hàng", ["Gửi đơn cho các NCC còn chờ gửi (khối NCC)", "Gọi NCC giao các đơn quá hẹn"], "Mua hàng", "Trong ngày", "không còn PO chờ duyệt / quá hẹn", false),
            new(7, "Sản xuất", "Bếp", "KITCHEN", "prod-batch", "Mẻ nấu", ["Kiểm tra mẻ lỗi / tạm giữ, nấu bù nếu thiếu"], "Trưởng ca bếp", "Trong ca", "mẻ của ngày đạt", false),
            new(8, "An toàn thực phẩm", "Chất lượng", "QA", "qc-temperature", "Nhật ký nhiệt độ", [], "QA", "Ngay", "nhiệt độ đạt, không mẻ tạm giữ", true),
            new(9, "Giao vận", "Giao vận", "LOG", "log-route", "Chuyến giao hàng", ["Lập chuyến / xếp xe cho đơn của ngày"], "Điều phối giao vận", "Trước giờ xuất bến", "chuyến của ngày đã lập", false),
            new(10, "Thu hồi hộp khay", "Hộp khay", "PKG", "log-packaging-ledger", "Sổ khay / hộp", ["Đối chiếu hộp thất thoát với khách"], "Giao vận, Kế toán", "Cuối ngày", "không còn hộp thất thoát chưa đối chiếu", false),
            new(11, "Phản ánh khách", "CSKH", "CSKH", "log-complaint", "Phản ánh khách hàng", [], "CSKH", "Trong hạn xử lý", "phản ánh đã đóng", true),
            new(12, "Báo cáo cuối ngày", "Ban giám đốc", "VIVI", "dash-exec", "Bảng điều hành", ["Kiểm tra job Báo cáo cuối ngày (Job tự động)"], "IT", "17:00", "báo cáo cuối ngày đã gửi", false),
        ];

        private static AgentFlowStepDayModel NewStep(StepDef d, string status, string note) => new()
        {
            No = d.No, Name = d.Name, Dept = d.Dept, Agent = d.Agent, AgentName = AgentName(d.Agent), Screen = d.Screen, ScreenName = d.ScreenName, Status = status, Note = note,
        };

        /// <summary>Trạng thái 12 bước của ngày <paramref name="day"/> – tính từ bảng sẵn có (không phụ thuộc người xem).</summary>
        public async Task<List<AgentFlowStepDayModel>> ComputeStepsAsync(DateTime day)
        {
            var db = unitOfWork.DbContext;
            DateTime d0 = day.Date, d1 = d0.AddDays(1), today = clock.Today, now = clock.Now;
            bool future = d0 > today, past = d0 < today;
            var D = Defs;
            var steps = new List<AgentFlowStepDayModel>();

            // 1. Đơn hàng
            var orders = await db.Order.AsNoTracking().Where(o => !o.IsDeleted && o.MealDate >= d0 && o.MealDate < d1 && o.Status != OrderStatus.Cancelled)
                .Select(o => new { o.Status, o.TotalQuantity }).ToListAsync();
            int nOrder = orders.Count, unconfirmed = orders.Count(o => o.Status is OrderStatus.Draft or OrderStatus.Submitted), confirmed = orders.Count(o => o.Status == OrderStatus.Confirmed);
            decimal meals = orders.Sum(o => o.TotalQuantity ?? 0);
            steps.Add(nOrder == 0
                ? NewStep(D[0], future ? "BAD" : "WAIT", future ? $"Chưa có đơn giao {d0:dd/MM} – cần chốt trước giờ khóa đơn" : $"Không có đơn giao {d0:dd/MM}")
                : unconfirmed > 0 ? NewStep(D[0], future ? "WARN" : "BAD", $"{unconfirmed} / {nOrder} đơn chưa xác nhận")
                : confirmed > 0 && future ? NewStep(D[0], "RUN", $"{nOrder} đơn đã xác nhận · {Vn(meals)} suất · chờ khóa đơn")
                : NewStep(D[0], "OK", $"{nOrder} đơn · {Vn(meals)} suất"));

            // 2. Thực đơn chung có hiệu lực ngày
            var menus = await db.Menu.AsNoTracking().Where(m => !m.IsDeleted && m.MenuType == MenuScope.Common && m.Status != MenuStatus.Expired
                    && m.EffectiveFrom != null && m.EffectiveFrom < d1 && (m.EffectiveTo == null || m.EffectiveTo >= d0))
                .Select(m => new { m.Code, m.Status }).ToListAsync();
            var menuOk = menus.FirstOrDefault(m => m.Status is MenuStatus.Approved or MenuStatus.Published);
            steps.Add(menuOk != null ? NewStep(D[1], "OK", $"Thực đơn {menuOk.Code} đã duyệt")
                : menus.Count > 0 ? NewStep(D[1], "WARN", $"Thực đơn {menus[0].Code} chưa duyệt")
                : NewStep(D[1], past ? "WAIT" : "BAD", $"Chưa lập thực đơn ngày {d0:dd/MM}"));

            // 3. Đề xuất đổi món chờ
            int changes = await db.MenuChangeRequest.AsNoTracking().CountAsync(r => !r.IsDeleted && r.MealDate >= d0 && r.MealDate < d1 && r.RequestStatus == MenuChangeStatus.Pending);
            steps.Add(changes > 0 ? NewStep(D[2], past ? "BAD" : "WARN", $"{changes} đề xuất đổi món đang chờ") : NewStep(D[2], "OK", "Không có đề xuất chờ"));

            // 4. Kế hoạch sản xuất
            var plans = await db.ProductionPlan.AsNoTracking().Where(p => !p.IsDeleted && p.ProductionDate >= d0 && p.ProductionDate < d1).Select(p => new { p.Id, p.Status }).ToListAsync();
            var planIds = plans.Select(p => p.Id).ToList();
            steps.Add(plans.Count == 0
                ? (nOrder == 0 ? NewStep(D[3], "WAIT", "Chưa có đơn – chưa lập kế hoạch")
                    : future && unconfirmed + confirmed > 0 ? NewStep(D[3], "RUN", "Tự lập sau khi khóa đơn")
                    : NewStep(D[3], "BAD", "Đơn đã khóa nhưng chưa có kế hoạch sản xuất"))
                : plans.Any(p => p.Status == ProductionPlanStatus.Draft) ? NewStep(D[3], "WARN", $"{plans.Count(p => p.Status == ProductionPlanStatus.Draft)} kế hoạch chưa duyệt")
                : NewStep(D[3], "OK", $"{plans.Count} kế hoạch đã duyệt"));

            // 5. Nguyên liệu: thiếu theo MRP của ngày, dưới định mức, lô quá hạn còn tồn
            int shortage = planIds.Count == 0 ? 0 : await db.MaterialRequirement.AsNoTracking().CountAsync(m => !m.IsDeleted && planIds.Contains(m.ProductionPlanId) && m.PurchaseQuantity > 0);
            var shared = await common.GetSharedCounts(null) ?? new SharedAlertCountsModel();
            int expired = await db.MaterialLot.AsNoTracking().CountAsync(l => !l.IsDeleted && l.Status == MaterialLotStatus.Available && l.ExpiryDate != null && l.ExpiryDate < today
                && db.InventoryBalance.Any(b => !b.IsDeleted && b.MaterialLotId == l.Id && b.OnHandQuantity > 0));
            var parts5 = new List<string>();
            if (shortage > 0) parts5.Add($"thiếu {shortage} nguyên liệu theo nhu cầu");
            if (shared.StockBelowMin > 0) parts5.Add($"{shared.StockBelowMin} nguyên liệu dưới định mức");
            if (expired > 0) parts5.Add($"{expired} lô quá hạn còn tồn");
            steps.Add(shortage > 0 && !past ? NewStep(D[4], "BAD", Cap(string.Join(" · ", parts5)))
                : parts5.Count > 0 ? NewStep(D[4], "WARN", Cap(string.Join(" · ", parts5)))
                : NewStep(D[4], "OK", "Đủ nguyên liệu, không lô quá hạn"));

            // 6. Đơn mua
            var pos = await db.PurchaseOrder.AsNoTracking().Where(p => !p.IsDeleted && p.Status != PurchaseOrderStatus.Cancelled && p.Status != PurchaseOrderStatus.Closed
                    && p.Status != PurchaseOrderStatus.Received && (p.ExpectedDeliveryDate ?? p.ExpectedDate) != null && (p.ExpectedDeliveryDate ?? p.ExpectedDate) < d1)
                .Select(p => new { p.Status, Due = p.ExpectedDeliveryDate ?? p.ExpectedDate }).ToListAsync();
            int poPending = pos.Count(p => p.Status is PurchaseOrderStatus.Draft or PurchaseOrderStatus.PendingApproval && p.Due >= d0);
            int poLate = pos.Count(p => p.Status is PurchaseOrderStatus.Approved or PurchaseOrderStatus.Sent or PurchaseOrderStatus.PartiallyReceived && p.Due < (today < d0 ? today : d0));
            int poOpen = pos.Count(p => p.Due >= d0);
            steps.Add(poLate > 0 ? NewStep(D[5], "WARN", $"{poLate} PO quá hẹn giao" + (poPending > 0 ? $" · {poPending} PO chờ duyệt" : string.Empty))
                : poPending > 0 ? NewStep(D[5], "WARN", $"{poPending} PO giao ngày này chưa duyệt / gửi")
                : NewStep(D[5], "OK", poOpen > 0 ? $"{poOpen} PO hẹn giao ngày này" : "Không có PO chờ"));

            // 7. Mẻ nấu
            var poIds = planIds.Count == 0 ? [] : await db.ProductionOrder.AsNoTracking().Where(o => !o.IsDeleted && planIds.Contains(o.ProductionPlanId)).Select(o => o.Id).ToListAsync();
            var batches = poIds.Count == 0 ? [] : await db.ProductionBatch.AsNoTracking().Where(b => !b.IsDeleted && poIds.Contains(b.ProductionOrderId) && b.Status != ProductionBatchStatus.Cancelled)
                .Select(b => new { b.Status, b.QcStatus }).ToListAsync();
            int bDone = batches.Count(b => b.Status is ProductionBatchStatus.Passed or ProductionBatchStatus.Packed);
            int bBad = batches.Count(b => b.Status == ProductionBatchStatus.Failed || b.QcStatus is BatchQcStatus.Hold or BatchQcStatus.Reject);
            steps.Add(batches.Count == 0
                ? NewStep(D[6], plans.Count > 0 && !future ? "BAD" : "WAIT", plans.Count > 0 && !future ? "Có kế hoạch nhưng chưa có mẻ nấu" : $"Chưa có mẻ nấu ngày {d0:dd/MM}")
                : bBad > 0 ? NewStep(D[6], "BAD", $"{bBad} mẻ lỗi / tạm giữ · {bDone} / {batches.Count} mẻ đạt")
                : bDone == batches.Count ? NewStep(D[6], "OK", $"{bDone} / {batches.Count} mẻ đạt")
                : NewStep(D[6], past ? "WARN" : "RUN", $"{bDone} / {batches.Count} mẻ đạt"));

            // 8. ATTP: nhiệt độ ngoài ngưỡng trong ngày, mẻ tạm giữ
            int tempBad = future ? 0 : await db.TemperatureLog.AsNoTracking().CountAsync(t => !t.IsDeleted && t.IsWithinRange == false && t.MeasuredAt >= d0 && t.MeasuredAt < d1);
            int tempAll = future ? 0 : await db.TemperatureLog.AsNoTracking().CountAsync(t => !t.IsDeleted && t.MeasuredAt >= d0 && t.MeasuredAt < d1);
            int hold = batches.Count(b => b.QcStatus == BatchQcStatus.Hold);
            steps.Add(tempBad > 0 ? NewStep(D[7], "BAD", $"{tempBad} lần đo ngoài ngưỡng")
                : hold > 0 ? NewStep(D[7], "WARN", $"{hold} mẻ tạm giữ chờ QA")
                : future || tempAll == 0 ? NewStep(D[7], "WAIT", "Chưa có lần đo nhiệt độ trong ngày")
                : NewStep(D[7], "OK", $"Nhiệt độ đạt ({tempAll} lần đo)"));

            // 9. Chuyến giao
            var routes = await db.DeliveryRoute.AsNoTracking().Where(r => !r.IsDeleted && r.DeliveryDate >= d0 && r.DeliveryDate < d1).Select(r => r.Status).ToListAsync();
            int rDone = routes.Count(s => s == DeliveryRouteStatus.Completed), rMoving = routes.Count(s => s is DeliveryRouteStatus.Loading or DeliveryRouteStatus.InTransit);
            steps.Add(routes.Count == 0
                ? (nOrder == 0 ? NewStep(D[8], "WAIT", "Không có đơn cần giao") : NewStep(D[8], past ? "BAD" : "WARN", $"Chưa lập chuyến cho {nOrder} đơn"))
                : rDone == routes.Count ? NewStep(D[8], "OK", $"{rDone} chuyến hoàn tất")
                : past ? NewStep(D[8], "WARN", $"{routes.Count - rDone} / {routes.Count} chuyến chưa hoàn tất")
                : NewStep(D[8], future && rMoving == 0 ? "OK" : "RUN", future && rMoving == 0 ? $"{routes.Count} chuyến đã lập" : $"{rDone} / {routes.Count} chuyến hoàn tất · {rMoving} đang chạy"));

            // 10. Hộp khay trong ngày
            var ledger = future ? [] : await db.PackagingLedger.AsNoTracking().Where(p => !p.IsDeleted && p.TransactionAt >= d0 && p.TransactionAt < d1)
                .Select(p => new { p.TransactionType, p.Quantity }).ToListAsync();
            decimal outQ = ledger.Where(x => x.TransactionType == PackagingTransactionType.Out).Sum(x => x.Quantity), inQ = ledger.Where(x => x.TransactionType == PackagingTransactionType.In).Sum(x => x.Quantity),
                lossQ = ledger.Where(x => x.TransactionType == PackagingTransactionType.Loss).Sum(x => x.Quantity);
            steps.Add(ledger.Count == 0 ? NewStep(D[9], "WAIT", "Chưa có số hộp xuất / thu hồi trong ngày")
                : lossQ > 0 ? NewStep(D[9], "WARN", $"Xuất {Vn(outQ)} · thu {Vn(inQ)} · thất thoát {Vn(lossQ)}")
                : NewStep(D[9], "OK", $"Xuất {Vn(outQ)} · thu {Vn(inQ)}"));

            // 11. Phản ánh: đang mở (quá hạn = có vấn đề), mới trong ngày
            var complaints = await db.CustomerComplaint.AsNoTracking().Where(c => !c.IsDeleted && (c.ComplaintStatus == ComplaintStatus.Open || c.ComplaintStatus == ComplaintStatus.InProgress) && c.ReceivedAt < d1)
                .Select(c => c.SlaDueAt).ToListAsync();
            int cOver = complaints.Count(s => s != null && s < now);
            steps.Add(cOver > 0 ? NewStep(D[10], "BAD", $"{cOver} phản ánh quá hạn xử lý")
                : complaints.Count > 0 ? NewStep(D[10], "WARN", $"{complaints.Count} phản ánh đang mở")
                : NewStep(D[10], "OK", "Không có phản ánh tồn"));

            // 12. Báo cáo cuối ngày – BOT-OFF-3 (D-208 g): bỏ job bot DailyReport → bản tin chiều Ban GĐ dựng bằng mẫu (job BriefingEveningBod, AI-25.4)
            var report = await db.AnalyticsRefreshLog.AsNoTracking().Where(r => r.JobCode == "BriefingEveningBod" && r.StartedAt >= d0 && r.StartedAt < d1)
                .OrderByDescending(r => r.StartedAt).Select(r => new { r.RunStatus, r.CompletedAt, r.StartedAt }).FirstOrDefaultAsync();
            steps.Add(report?.RunStatus == "Succeeded" ? NewStep(D[11], "OK", $"Đã gửi lúc {(report.CompletedAt ?? report.StartedAt):HH:mm}")
                : report?.RunStatus == "Failed" ? NewStep(D[11], "BAD", "Job Báo cáo cuối ngày lỗi")
                : past ? NewStep(D[11], "WARN", "Chưa gửi báo cáo cuối ngày")
                : NewStep(D[11], "WAIT", "Gửi lúc 17:00"));

            // HOME-1.3 (D-200 b): con số to + đơn vị cho bước Cần chú ý / Có vấn đề – lấy từ số đang ghép trong Note (bước 2, 12 không có số).
            void Key(int no, decimal n, string unit)
            {
                var s = steps[no - 1];
                if (s.Status is "WARN" or "BAD" && n > 0)
                {
                    s.KeyNumber = n; s.KeyUnit = unit;
                }
            }
            int draftPlans = plans.Count(p => p.Status == ProductionPlanStatus.Draft);
            Key(1, unconfirmed, "đơn chưa xác nhận");
            Key(3, changes, "đề xuất đổi món chờ khách");
            Key(4, draftPlans, "kế hoạch chưa duyệt");
            if (shortage > 0) Key(5, shortage, "nguyên liệu còn thiếu"); else if (shared.StockBelowMin > 0) Key(5, shared.StockBelowMin, "nguyên liệu dưới định mức"); else Key(5, expired, "lô quá hạn còn tồn");
            if (poLate > 0) Key(6, poLate, "PO quá hẹn giao"); else Key(6, poPending, "PO chờ duyệt / gửi");
            if (bBad > 0) Key(7, bBad, "mẻ lỗi / tạm giữ"); else Key(7, batches.Count - bDone, "mẻ chưa đạt");
            if (tempBad > 0) Key(8, tempBad, "lần đo ngoài ngưỡng"); else Key(8, hold, "mẻ tạm giữ chờ QA");
            if (routes.Count == 0) Key(9, nOrder, "đơn chưa lập chuyến"); else Key(9, routes.Count - rDone, "chuyến chưa hoàn tất");
            Key(10, lossQ, "hộp thất thoát");
            if (cOver > 0) Key(11, cOver, "phản ánh quá hạn"); else Key(11, complaints.Count, "phản ánh đang mở");
            return steps;
        }

        /// <summary>D-200 j: 12 bước đệm 60 giây dùng chung mọi người cùng ngày – chỉ Trang chủ (nhiều người mở cùng lúc); Luồng liên phòng / sinh việc Agent tính tươi. Trả bản sao.</summary>
        private async Task<List<AgentFlowStepDayModel>> StepsCachedAsync(DateTime day)
        {
            var list = await cache.GetOrCreateAsync($"agent:flow-steps:{day:yyyyMMdd}", async e =>
            {
                e.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60);
                return await ComputeStepsAsync(day);
            }) ?? [];
            return [.. list.Select(s => s.Copy())];
        }

        /// <summary>
        /// HOME-1.3 (D-200 b – bảng PROPOSED, anh duyệt cùng HOME-1.0 18/12; khâu theo mockup trang-chu bản 4): mã nhóm → (khâu của mình, khâu hiện mặc định = của mình + liền kề).
        /// Theo <b>mã</b> nhóm (UserGroup.Code). null = cả chuỗi. Nhóm không có trong bảng → cả chuỗi. Kiêm nhiệm → gộp.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, (int[] Mine, int[]? Scope)> GroupSteps = new Dictionary<string, (int[], int[]?)>(StringComparer.OrdinalIgnoreCase)
        {
            ["CEO"] = ([], null), ["COO"] = ([], null), ["CEO-PMO"] = ([], null),
            // ROLE-2 (D-202 c): NV kinh doanh / TP KD nhận Kế hoạch + Mua hàng + CSKH + đối soát = hợp khâu của SAL-SALES, SAL-CON, SAL-CS, OPS-SCM, OPS-PLAN; nhóm ngừng giữ dòng (0 người).
            ["SAL-SALES"] = ([1, 2, 3, 4, 5, 6, 11], [1, 2, 3, 4, 5, 6, 7, 9, 11]), ["SAL-CON"] = ([1, 3], [1, 2, 3, 9, 11]), ["SAL-HEAD"] = ([1, 2, 3, 4, 5, 6, 11], [1, 2, 3, 4, 5, 6, 7, 9, 11]), ["SAL-CS"] = ([11], [9, 11]),
            ["OPS-PLAN"] = ([2, 4], [1, 2, 4, 5]), ["OPS-KIT"] = ([7], [2, 4, 5, 7, 8, 9]), ["OPS-KIT-HEAD"] = ([7], [2, 4, 5, 7, 8, 9]),
            ["OPS-WH"] = ([5], [4, 5, 6, 7]), ["OPS-KSTORE"] = ([5], [4, 5, 6, 7]), ["OPS-SCM"] = ([5, 6], [4, 5, 6, 7]), ["OPS-SCM-HEAD"] = ([5, 6], [4, 5, 6, 7]),
            ["QA"] = ([8], [5, 7, 8]), ["OPS-LOG"] = ([9, 10, 11], [1, 7, 9, 10, 11]), ["OPS-DRV"] = ([9], [7, 9, 10, 11]), ["OPS-POS"] = ([9, 11], [1, 9, 11]),
            ["FIN-ACC"] = ([10], [6, 9, 10, 12]), ["FIN-ACC-HEAD"] = ([10], [6, 9, 10, 12]), ["FIN-IT"] = ([12], [12]), // ROLE-2: trưởng kiểu cộng thêm = khâu của nhóm nhân viên; QL giao vận ∪ điểm phát
        };

        /// <summary>HOME-1.3 (D-200 b): Tổng quan hoạt động của Trang chủ – chỉ đọc, không cần quyền Trung tâm Agent.</summary>
        public async Task<IResult<AgentHomeFlowModel>> GetHomeFlow(DateTime? date)
        {
            var (userId, perms) = await ViewerAsync();
            DateTime day = (date ?? clock.Today).Date;
            var steps = await StepsCachedAsync(day);
            foreach (var s in steps)
            {
                s.CanOpen = permissions.IsAllowed(perms, s.Screen, PermissionAction.View);
                s.ListChain = [];
            }
            var codes = await unitOfWork.DbContext.UserClaim.AsNoTracking().Where(c => c.UserId == userId && !c.IsDeleted)
                .Join(unitOfWork.DbContext.UserGroup.AsNoTracking().Where(g => !g.IsDeleted && g.Code != null), c => c.UserGroupId, g => g.Id, (c, g) => g.Code!).ToListAsync();
            var m = new AgentHomeFlowModel { Date = day, GeneratedAt = clock.Now, ListStep = steps };
            bool all = perms.IsAdmin || permissions.IsAllowed(perms, "ai-flow", PermissionAction.View);
            var mine = new SortedSet<int>();
            var scope = new SortedSet<int>();
            foreach (string code in codes)
            {
                if (!GroupSteps.TryGetValue(code, out var g))
                {
                    continue;
                }
                if (g.Scope == null)
                {
                    all = true;
                    continue;
                }
                mine.UnionWith(g.Mine);
                scope.UnionWith(g.Scope);
            }
            m.ListMine = [.. mine];
            m.All = all || scope.Count == 0;
            m.ListScope = m.All ? [.. steps.Select(s => s.No)] : [.. scope];
            return Result<AgentHomeFlowModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
        }

        private static readonly System.Globalization.CultureInfo Vi = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");

        private static string Vn(decimal v) => v.ToString("#,0.##", Vi);

        private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

        // ---------------------------------------------------------------- quyền
        private async Task<(Guid UserId, UserPermissions Perms)> ViewerAsync()
        {
            var actor = currentActor.RequireActor();
            return (actor.UserId, await permissions.GetAsync(actor.UserId));
        }

        // ---------------------------------------------------------------- Giao việc
        private sealed record Candidate(AgentTaskModel Task, string Screen);

        /// <summary>
        /// HOME-1.2 (D-200 f – map PROPOSED, anh duyệt cùng HOME-1.0 18/12): chữ "phụ trách" của cảnh báo / bước luồng → mã nhóm người dùng nhận việc (vai đầu tiên;
        /// vai còn lại ghi ở mô tả). Theo <b>mã</b> nhóm (UserGroup.Code – đổi tên nhóm không hỏng). Không khớp → việc không gắn vai (người có quyền màn nguồn xử lý ở Trung tâm Agent).
        /// </summary>
        public static readonly IReadOnlyList<(string Owner, string Group)> OwnerGroups =
        [
            // ROLE-2 (D-202 l): kế hoạch / mua hàng / CSKH → NV kinh doanh; bảo trì → Bếp trưởng (OPS-KIT-HEAD); "Trưởng bếp" giữ OPS-KIT (trưởng kiểu cộng thêm cũng ở nhóm này); không trỏ nhóm ngừng.
            ("Kinh doanh", "SAL-SALES"), ("Trưởng bếp", "OPS-KIT"), ("Bếp trưởng", "OPS-KIT"), ("Bảo trì", "OPS-KIT-HEAD"), ("Trưởng ca bếp", "OPS-KIT"), ("Bếp", "OPS-KIT"), ("Tổ vệ sinh", "OPS-KIT"), ("Kế hoạch sản xuất", "SAL-SALES"), ("Kế hoạch", "SAL-SALES"),
            ("Nhân viên kho", "OPS-WH"), ("Quản lý kho", "OPS-SCM-HEAD"), ("Mua hàng", "SAL-SALES"), ("QA", "QA"), ("Điều phối giao vận", "OPS-LOG"), ("Giao vận", "OPS-LOG"), ("Kế toán", "FIN-ACC"),
            ("CSKH", "SAL-SALES"), ("Điểm phát", "OPS-DRV"), ("Tài xế", "OPS-DRV"), ("Nhân sự", "FIN-HR"), ("IT", "FIN-IT"),
        ];

        /// <summary>Mã nhóm của vai phụ trách đầu tiên khớp bảng (chuỗi "Nhân viên kho, Mua hàng" → OPS-WH).</summary>
        public static string? OwnerGroup(string? owner)
        {
            foreach (string part in (owner ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                foreach (var (o, g) in OwnerGroups)
                {
                    if (string.Equals(part, o, StringComparison.OrdinalIgnoreCase) || part.StartsWith(o + " ", StringComparison.OrdinalIgnoreCase)) // "Nhân viên kho ca sáng" → Nhân viên kho
                    {
                        return g;
                    }
                }
            }
            return null;
        }

        private static string WorkStatus(string? s) => s switch { WorkTaskCode.Done or WorkTaskCode.Cancelled => "DONE", WorkTaskCode.AutoClosed => "AUTO", _ => "OPEN" };

        private static void Apply(AgentTaskModel t, Model.Entity.WorkTask w, IReadOnlyDictionary<Guid, string> names)
        {
            t.TaskId = w.Id; t.TaskNo = w.TaskNo; t.WorkStatus = w.Status; t.Status = WorkStatus(w.Status); t.OpenedAt = w.CreatedDate; t.ClosedAt = WorkTaskCode.IsOpen(w.Status) ? null : w.DoneAt;
            t.ClosedBy = w.DoneByUserId is { } u ? names.GetValueOrDefault(u) : null; t.Note = w.ResultNote;
        }

        /// <summary>
        /// Việc Agent (D-200 f): cảnh báo / bước luồng kẹt người xem thấy → đồng bộ WorkTask theo khóa nguồn (mở / tự đóng); + việc theo dõi (ghi chú 98 đã chuyển, Giao xử lý câu hỏi).
        /// </summary>
        private async Task<(List<AgentTaskModel> Tasks, int Approvals)> BuildTasksAsync(bool includeDone = true)
        {
            var (_, perms) = await ViewerAsync();
            DateTime today = clock.Today;
            bool Can(string screen, PermissionAction a) => permissions.IsAllowed(perms, screen, a);

            var alerts = (await common.GetAlerts(null)).ListData ?? [];
            int approvals = alerts.FirstOrDefault(a => a.Code == CommonService.AlertCode.ApprovalPending)?.Count ?? 0;
            var cands = new List<Candidate>();
            foreach (var a in alerts)
            {
                if (!AlertTasks.TryGetValue(a.Code, out var m))
                {
                    continue;
                }
                string screen = CommonService.AlertScreens[a.Code];
                cands.Add(new Candidate(new AgentTaskModel
                {
                    Key = $"ALERT:{a.Code}:{today:yyyyMMdd}", Source = "ALERT", Severity = a.Severity == CommonService.SeverityHigh ? "HOT" : "WARN", Title = a.Title, Detail = a.Detail,
                    ListTodo = [.. m.Todo], Agent = m.Agent, Owner = m.Owner, Dept = m.Dept, Due = m.Due, CloseWhen = m.Close, Route = a.Route, SourceName = m.SourceName,
                    Mine = Can(screen, PermissionAction.Add),
                }, screen));
            }

            // Bước luồng kẹt của hôm nay + ngày mai (bước có cảnh báo riêng không sinh thêm việc).
            var defs = Defs.ToDictionary(x => x.No);
            var flowSteps = new HashSet<int>();
            foreach (DateTime day in new[] { today, today.AddDays(1) })
            {
                foreach (var s in (await ComputeStepsAsync(day)).Where(s => s.Status is "BAD" or "WARN" && !defs[s.No].AlertBacked))
                {
                    if (!flowSteps.Add(s.No))
                    {
                        continue;
                    }
                    var d = defs[s.No];
                    if (!Can(d.Screen, PermissionAction.View))
                    {
                        continue;
                    }
                    cands.Add(new Candidate(new AgentTaskModel
                    {
                        Key = $"FLOW:{day:yyyyMMdd}:{s.No:00}", Source = "FLOW", Severity = s.Status == "BAD" ? "HOT" : "WARN",
                        Title = $"Bước {s.No} {s.Name} ({day:dd/MM}): {s.Note}", Detail = $"Luồng liên phòng QT-SX-01 ngày {day:dd/MM/yyyy} – bước {s.Name} {(s.Status == "BAD" ? "có vấn đề" : "cần chú ý")}.",
                        ListTodo = [.. d.Todo], Agent = d.Agent, Owner = d.Owner, Dept = s.Dept, Due = day == today ? "Hôm nay" : d.Due, CloseWhen = d.Close, Route = "#/" + d.Screen, SourceName = d.ScreenName,
                        Mine = Can(d.Screen, PermissionAction.Add),
                    }, d.Screen));
                }
            }

            // Người xem kiểm được nguồn của khóa nào (để tự đóng): cảnh báo → quyền Xem màn cảnh báo; bước luồng → quyền Xem màn của bước.
            bool CanJudge(string key)
            {
                string[] p = key.Split(':');
                if (p.Length < 3)
                {
                    return false;
                }
                if (p[0] == "ALERT")
                {
                    return p[2] == today.ToString("yyyyMMdd") && CommonService.AlertScreens.TryGetValue(p[1], out var sc) && AlertTasks.ContainsKey(p[1]) && Can(sc, PermissionAction.View);
                }
                return p[0] == "FLOW" && int.TryParse(p[2], out int no) && defs.TryGetValue(no, out var d) && Can(d.Screen, PermissionAction.View)
                    && (p[1] == today.ToString("yyyyMMdd") || p[1] == today.AddDays(1).ToString("yyyyMMdd"));
            }

            var seeds = cands.Select(c => new WorkTaskAgentSeed(c.Task.Key, c.Task.Title, c.Task.Detail, string.Join("\n", c.Task.ListTodo), c.Task.Severity, c.Task.Route, c.Task.CloseWhen,
                OwnerGroup(c.Task.Owner), (KeyDateOf(c.Task.Key) ?? today).AddDays(1).AddSeconds(-1), c.Task.Agent)).ToList();
            var rows = await workTasks.SyncAgentAsync(seeds, CanJudge);
            var byKey = rows.GroupBy(r => r.SourceKey!, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            await SyncNotesAsync();
            var follow = await workTasks.FollowTasksAsync(includeDone);
            var names = await CommonAccess.UserNamesAsync(unitOfWork.DbContext, rows.Select(r => r.DoneByUserId).Concat(follow.Select(f => f.Task.DoneByUserId)).Concat(follow.Select(f => f.Task.AssignedByUserId)));
            var list = new List<AgentTaskModel>();
            foreach (var c in cands)
            {
                if (byKey.TryGetValue(c.Task.Key, out var w))
                {
                    Apply(c.Task, w, names);
                }
                list.Add(c.Task);
            }
            // Việc đã đóng trong ngày (tự đóng / đã xử lý) mà người xem kiểm được nguồn – bộ lọc "Đã xử lý hôm nay".
            var present = list.Select(t => t.Key).ToHashSet(StringComparer.Ordinal);
            foreach (var w in rows.Where(r => !WorkTaskCode.IsOpen(r.Status) && r.DoneAt >= today && !present.Contains(r.SourceKey!) && CanJudge(r.SourceKey!)))
            {
                var t = new AgentTaskModel
                {
                    Key = w.SourceKey!, Source = w.SourceKey!.StartsWith("FLOW:", StringComparison.Ordinal) ? "FLOW" : "ALERT", Severity = w.Severity == WorkTaskCode.Hot ? "HOT" : "WARN", Title = w.Title ?? string.Empty,
                    Agent = w.CorrelationId ?? string.Empty, CloseWhen = w.Status == WorkTaskCode.AutoClosed ? "nguồn đã hết điều kiện" : null,
                };
                Apply(t, w, names);
                list.Add(t);
            }
            // Việc theo dõi: ghi chú thư mục 98 đã chuyển (NOTE:…) + "Giao xử lý" câu hỏi (QA_ASK).
            foreach (var (w, mine) in follow)
            {
                bool note = w.SourceKey?.StartsWith("NOTE:", StringComparison.Ordinal) == true;
                var t = new AgentTaskModel
                {
                    Key = w.SourceKey ?? "WT:" + w.Id, Source = note ? "NOTE" : "QA", Severity = w.Severity == WorkTaskCode.Hot || (w.DueAt < clock.Now && WorkTaskCode.IsOpen(w.Status)) ? "HOT" : "WARN",
                    Title = w.Title ?? string.Empty, Detail = Cut(w.Description, 400), Agent = note ? w.CorrelationId ?? "KNOW" : "VIVI",
                    Owner = w.AssignedByUserId is { } by ? "Giao bởi " + names.GetValueOrDefault(by) : null, Dept = note ? "Việc agent theo dõi" : "Câu hỏi cần cải thiện",
                    Due = w.DueAt?.ToString("dd/MM/yyyy"), CloseWhen = "người phụ trách đánh dấu Đã xử lý", Route = w.SourceRoute, SourceName = note ? "Việc theo dõi" : "Giám sát Trợ lý",
                    Mine = mine, Path = note ? w.SourceKey![5..] : null,
                };
                Apply(t, w, names);
                list.Add(t);
            }
            return (list, approvals);
        }

        private static DateTime? KeyDateOf(string key) => WorkTaskService.KeyDate(key);

        private static string? Cut(string? s, int n) => s == null ? null : s.Length <= n ? s : s[..n].TrimEnd() + "…";

        private static int Rank(AgentTaskModel t) => (t.Status == "OPEN" ? 0 : 10) + (t.Severity == "HOT" ? 0 : 1);

        public async Task<IResult<AgentTaskBoardModel>> GetTasks(bool includeDone)
        {
            var (list, approvals) = await BuildTasksAsync(includeDone);
            var open = list.Where(t => t.Status == "OPEN").ToList();
            var board = new AgentTaskBoardModel
            {
                Date = clock.Today, Open = open.Count, Hot = open.Count(t => t.Severity == "HOT"), Warn = open.Count(t => t.Severity != "HOT"),
                ClosedToday = list.Count(t => t.Status != "OPEN" && t.ClosedAt?.Date == clock.Today), ApprovalsPending = approvals,
                ListTask = [.. list.Where(t => includeDone || t.Status == "OPEN").OrderBy(Rank).ThenBy(t => t.OpenedAt ?? DateTime.MaxValue)],
                ListDept = [.. open.GroupBy(t => t.Dept ?? "Khác").Select(g => new AgentTaskDeptModel { Dept = g.Key, Count = g.Count() }).OrderByDescending(x => x.Count).ThenBy(x => x.Dept)],
            };
            return Result<AgentTaskBoardModel>.Success(board, ConstantHelper.Message.GetAllSuccessfully);
        }

        /// <summary>"Đã xử lý" (D-200 f): việc trong WorkTask → DONE (người + ghi chú). Chỉ việc người xem đang thấy.</summary>
        public async Task<IResult<AgentTaskModel>> CloseTask(AgentCloseTaskRequest request)
        {
            string key = (request.Key ?? string.Empty).Trim();
            string? note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            if (note != null && KnowledgeVault.ScanSensitive(note) is { } pii)
            {
                return Result<AgentTaskModel>.Fail($"Không lưu: {pii}");
            }
            var (list, _) = await BuildTasksAsync();
            var task = list.FirstOrDefault(t => t.Key == key);
            if (task == null)
            {
                return Status<AgentTaskModel>(404, "Không có việc này (đã tự đóng hoặc ngoài quyền của anh / chị)");
            }
            if (task.Status != "OPEN")
            {
                return Result<AgentTaskModel>.Success(task, task.Status == "AUTO" ? ConstantHelper.Message.WorkTaskAutoClosedAlready : ConstantHelper.Message.WorkTaskDoneAlready);
            }
            var r = await workTasks.DoneByKey(task.TaskId is { } id ? "WT:" + id : key, note ?? "đã xử lý (Trung tâm Agent)");
            if (r.ResponseCode != 200)
            {
                return Status<AgentTaskModel>(r.ResponseCode, r.ResponseMessage ?? "Không lưu được");
            }
            task.Status = "DONE"; task.WorkStatus = WorkTaskCode.Done; task.ClosedAt = r.Data?.DoneAt ?? clock.Now; task.ClosedBy = r.Data?.DoneByName; task.Note = note;
            return Result<AgentTaskModel>.Success(task, ConstantHelper.Message.WorkTaskDoneAgent);
        }

        // ---------------------------------------------------------------- Chuyển sổ việc thư mục 98 → WorkTask (HOME-1.2, D-200 f)
        /// <summary>
        /// Chuyển 1 lần (chạy lại = 0): sổ việc theo ngày (<c>98 Công việc/_so-viec</c>) + ghi chú việc theo dõi thư mục 98 → WorkTask (SourceType AGENT).
        /// Sổ việc: [xu-ly] → DONE (người + ghi chú), [tu-dong] → AUTO_CLOSED, [mo] ngày ≥ hôm nay → NEW, ngày cũ → AUTO_CLOSED ("việc ngày cũ").
        /// Ghi chú: khóa NOTE:&lt;đường dẫn&gt;, assignee_id → người được giao, "Người phụ trách" (tên vai) → nhóm, Hạn → DueAt, xong → DONE.
        /// Chỉ quản trị (IsAdmin). Không xóa / sửa tệp 98 (kho tri thức giữ làm lịch sử).
        /// </summary>
        public async Task<IResult<WorkTaskImportModel>> ImportTaskLedger(bool dryRun)
        {
            var (_, perms) = await ViewerAsync();
            if (!perms.IsAdmin)
            {
                return Status<WorkTaskImportModel>(403, ConstantHelper.Message.WorkTaskForbidden);
            }
            var m = new WorkTaskImportModel { DryRun = dryRun };
            var groups = await workTasks.GroupIdsByCodeAsync();
            Guid? Group(string? owner)
            {
                string? code = OwnerGroup(owner);
                if (code != null && groups.TryGetValue(code, out var g))
                {
                    return g;
                }
                m.NoGroup++;
                return null;
            }
            var users = await unitOfWork.DbContext.User.AsNoTracking().Where(u => !u.IsDeleted && u.UserName != null).Select(u => new { u.Id, u.UserName }).ToListAsync();
            var userByName = users.GroupBy(u => u.UserName!, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
            Guid? UserOf(string? by)
            {
                if (string.IsNullOrWhiteSpace(by))
                {
                    return null;
                }
                var mm = System.Text.RegularExpressions.Regex.Match(by, @"\(([^()]+)\)\s*$");
                string un = mm.Success ? mm.Groups[1].Value.Trim() : by.Trim();
                return userByName.TryGetValue(un, out var id) ? id : null;
            }
            DateTime today = clock.Today;
            var alertOwner = AlertTasks.ToDictionary(x => x.Key, x => x.Value.Owner);
            foreach (var (day, marks) in await knowledge.ReadTaskLedgersAsync())
            {
                m.LedgerDays++;
                foreach (var k in marks)
                {
                    m.LedgerKeys++;
                    string[] p = k.Key.Split(':');
                    string? owner = p[0] == "ALERT" && p.Length > 1 ? alertOwner.GetValueOrDefault(p[1])
                        : p[0] == "FLOW" && p.Length > 2 && int.TryParse(p[2], out int no) && no >= 1 && no <= Defs.Length ? Defs[no - 1].Owner : null;
                    DateTime keyDay = KeyDateOf(k.Key) ?? day;
                    string status = k.State == "xu-ly" ? WorkTaskCode.Done : k.State == "tu-dong" || keyDay < today ? WorkTaskCode.AutoClosed : WorkTaskCode.New;
                    string from = $"chuyển từ sổ việc 98 ngày {day:dd/MM/yyyy}" + (k.OpenedAt is { } o ? $", mở lúc {o:HH:mm}" : string.Empty);
                    var t = new Model.Entity.WorkTask
                    {
                        SourceType = WorkTaskCode.Agent, SourceKey = k.Key, SourceRoute = p[0] == "ALERT" && p.Length > 1 ? CommonService.AlertScreens.TryGetValue(p[1], out var sc) ? "#/" + sc : null
                            : p[0] == "FLOW" && p.Length > 2 && int.TryParse(p[2], out int n2) && n2 >= 1 && n2 <= Defs.Length ? "#/" + Defs[n2 - 1].Screen : null,
                        Title = Cut(string.IsNullOrWhiteSpace(k.Title) ? k.Key : k.Title, 500)!, Severity = WorkTaskCode.Warn, AssigneeGroupId = Group(owner),
                        DueAt = keyDay.AddDays(1).AddSeconds(-1), Status = status, CorrelationId = Cut(k.Agent, 100),
                        DoneAt = status == WorkTaskCode.New ? null : k.ClosedAt ?? keyDay.AddDays(1).AddSeconds(-1),
                        DoneByUserId = status == WorkTaskCode.Done ? UserOf(k.By) : null,
                        ResultNote = status == WorkTaskCode.Done ? $"{k.By}: {k.Note ?? "đã xử lý"} ({from})" : status == WorkTaskCode.AutoClosed ? (k.State == "tu-dong" ? $"Tự đóng – nguồn đã xử lý ({from})" : $"{from} – việc ngày cũ") : from,
                    };
                    Count(m, t, await workTasks.ImportAsync(t, dryRun), $"{k.Key} → {status}");
                }
            }
            var notes = (await knowledge.GetTasks(true)).ListData ?? [];
            m.NoteTasks = notes.Count;
            foreach (var n in notes)
            {
                var t = NoteTask(n, n.AssigneeId == null ? Group(n.Owner) : null);
                Count(m, t, await workTasks.ImportAsync(t, dryRun), $"{t.SourceKey} → {t.Status}");
            }
            return Result<WorkTaskImportModel>.Success(m, dryRun ? "Chạy thử – chưa ghi" : "Đã chuyển sổ việc thư mục 98 sang WorkTask");
        }

        private static void Count(WorkTaskImportModel m, Model.Entity.WorkTask t, bool added, string line)
        {
            if (!added)
            {
                m.Skipped++;
                return;
            }
            m.Created++;
            if (t.Status == WorkTaskCode.Done) m.CreatedDone++;
            else if (t.Status == WorkTaskCode.AutoClosed) m.CreatedAutoClosed++;
            else m.CreatedOpen++;
            if (m.ListLine.Count < 300) m.ListLine.Add(line);
        }

        /// <summary>Ghi chú việc theo dõi thư mục 98 → WorkTask (khóa NOTE:&lt;đường dẫn&gt;).</summary>
        private Model.Entity.WorkTask NoteTask(KnowledgeTaskModel n, Guid? group)
        {
            bool done = n.Status == "xong";
            return new Model.Entity.WorkTask
            {
                SourceType = WorkTaskCode.Agent, SourceKey = Cut("NOTE:" + n.Path, 300), SourceRoute = "#/knowledge?path=" + Uri.EscapeDataString(n.Path), Title = Cut(n.Title, 500)!,
                Description = n.Content, Severity = n.Overdue ? WorkTaskCode.Hot : WorkTaskCode.Normal, AssigneeUserId = n.AssigneeId, AssigneeGroupId = n.AssigneeId == null ? group : null,
                DueAt = n.Due?.Date.AddDays(1).AddSeconds(-1), Status = done ? WorkTaskCode.Done : n.AssigneeId != null ? WorkTaskCode.Doing : WorkTaskCode.New,
                CorrelationId = Cut(n.Agent, 100), DoneAt = done ? clock.Now : null, ResultNote = done ? "Đã xong (chuyển từ ghi chú thư mục 98)" : null,
            };
        }

        /// <summary>Ghi chú việc theo dõi mới tạo ở thư mục 98 (biên bản họp, công văn, agent ghi cong_viec) → WorkTask khi người xem mở Giao việc (D-200 f: một nguồn việc).</summary>
        private async Task SyncNotesAsync()
        {
            var notes = (await knowledge.GetTasks(true)).ListData ?? [];
            if (notes.Count == 0)
            {
                return;
            }
            var keys = notes.Select(n => Cut("NOTE:" + n.Path, 300)!).ToList();
            var have = await unitOfWork.DbContext.WorkTask.AsNoTracking().Where(t => !t.IsDeleted && t.SourceKey != null && keys.Contains(t.SourceKey)).Select(t => new { t.SourceKey, t.Status }).ToListAsync();
            var map = have.GroupBy(x => x.SourceKey!).ToDictionary(g => g.Key, g => g.First().Status);
            Dictionary<string, Guid>? groups = null;
            foreach (var n in notes)
            {
                string key = Cut("NOTE:" + n.Path, 300)!;
                if (!map.TryGetValue(key, out var st))
                {
                    if (n.Status == "xong")
                    {
                        continue;
                    }
                    groups ??= await workTasks.GroupIdsByCodeAsync();
                    string? code = OwnerGroup(n.Owner);
                    await workTasks.ImportAsync(NoteTask(n, code != null && groups.TryGetValue(code, out var g) ? g : null), false);
                }
                else if (n.Status == "xong" && WorkTaskCode.IsOpen(st))
                {
                    await workTasks.DoneByKey(key, "Đã xong ở ghi chú thư mục 98");
                }
            }
        }

        // ---------------------------------------------------------------- Luồng liên phòng (ngày)
        private static readonly Dictionary<string, string> KindVi = new() { ["EVENT"] = "Sự kiện", ["CALL"] = "Agent đọc", ["PROPOSAL"] = "Đề xuất", ["DECISION"] = "Người duyệt", ["RESULT"] = "Kết quả", ["MESSAGE"] = "Tin gửi" };

        public async Task<IResult<AgentFlowDayModel>> GetFlowDay(DateTime? date)
        {
            var (_, perms) = await ViewerAsync();
            DateTime day = (date ?? clock.Today).Date;
            var steps = await ComputeStepsAsync(day); // màn Luồng liên phòng: số tươi (đệm 60 giây chỉ cho Trang chủ)
            var board = (await flows.GetFlows(day)).Data ?? new AgentFlowBoardModel();
            // HOME-1.2: việc Agent của bước nằm ở WorkTask (thay sổ việc thư mục 98).
            var flowKeys = steps.Select(s => $"FLOW:{day:yyyyMMdd}:{s.No:00}").ToList();
            var marks = (await unitOfWork.DbContext.WorkTask.AsNoTracking().Where(t => !t.IsDeleted && t.SourceKey != null && flowKeys.Contains(t.SourceKey)).ToListAsync())
                .GroupBy(t => t.SourceKey!).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CreatedDate).First());
            var markNames = await CommonAccess.UserNamesAsync(unitOfWork.DbContext, marks.Values.Select(x => x.DoneByUserId));
            foreach (var s in steps)
            {
                s.CanOpen = permissions.IsAllowed(perms, s.Screen, PermissionAction.View);
                // Chuỗi xử lý theo CorrelationId (AI-11): luồng có agent của bước; việc đã sinh; kiểm tra lúc tính.
                foreach (var f in board.ListFlow.Where(f => f.Agents.Contains(s.Agent)).Take(3))
                {
                    s.ListChain.AddRange(f.Steps.Where(x => x.Agent == null || x.Agent == s.Agent).Take(6).Select(x => new AgentFlowChainModel { At = x.At, Kind = KindVi.GetValueOrDefault(x.Kind, x.Kind), Text = x.Title, Status = x.Status == "OK" ? "OK" : x.Status == "WAIT" ? "WAIT" : "FAIL" }));
                }
                if (marks.TryGetValue($"FLOW:{day:yyyyMMdd}:{s.No:00}", out var mk))
                {
                    s.ListChain.Add(new AgentFlowChainModel { At = mk.CreatedDate, Kind = "Giao việc", Text = $"{mk.TaskNo} \"{mk.Title}\" → {Defs[s.No - 1].Owner}", Status = "INFO" });
                    if (mk.Status is WorkTaskCode.Done or WorkTaskCode.AutoClosed)
                    {
                        string by = mk.DoneByUserId is Guid b ? markNames.GetValueOrDefault(b, string.Empty) : string.Empty;
                        s.ListChain.Add(new AgentFlowChainModel { At = mk.DoneAt, Kind = "Kết quả", Text = mk.Status == WorkTaskCode.Done ? $"{by} đánh dấu Đã xử lý{(string.IsNullOrWhiteSpace(mk.ResultNote) ? string.Empty : ": " + mk.ResultNote)}" : "Tự đóng – nguồn đã xử lý", Status = "OK" });
                    }
                }
                s.ListChain.Add(new AgentFlowChainModel { At = clock.Now, Kind = "Kiểm tra", Text = $"Trạng thái tính lúc {clock.Now:HH:mm}: {s.Note}", Status = s.Status is "OK" ? "OK" : s.Status is "BAD" ? "FAIL" : s.Status is "WARN" ? "WAIT" : "INFO" });
                s.ListChain = [.. s.ListChain.OrderBy(c => c.At ?? DateTime.MaxValue)];
            }
            var m = new AgentFlowDayModel
            {
                Date = day, GeneratedAt = clock.Now, ListStep = steps, Ok = steps.Count(s => s.Status == "OK"), Run = steps.Count(s => s.Status == "RUN"), Warn = steps.Count(s => s.Status == "WARN"),
                Bad = steps.Count(s => s.Status == "BAD"), Wait = steps.Count(s => s.Status == "WAIT"),
            };
            return Result<AgentFlowDayModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
        }

        // ---------------------------------------------------------------- Tổng quan + Chat
        private static AgentCenterAgentModel ToCenter(AgentSummaryModel a, int schedules) => new()
        {
            Code = a.Code, Name = a.Name, Short = AgentName(a.Code), Serves = a.Serves, Purpose = a.Purpose, Wave = a.Wave, Color = a.Color, Active = a.Active, Configured = a.Status != null,
            State = a.Active ? (a.HasKey ? "ok" : "key") : "off", ToolCount = a.ListTool.Count, ScheduleCount = schedules, CallsToday = a.CallsToday, DeniedToday = a.DeniedToday, FailedToday = a.FailedToday,
            LastAt = a.LastCallAt, ListAsk = Asks(a.Code),
            ListCan = [.. a.Purpose.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Cap)],
        };

        public async Task<IResults<AgentCenterAgentModel>> GetChatAgents()
        {
            var list = (await admin.GetAll()).ListData ?? [];
            var sched = (await admin.GetSchedules()).ListData ?? [];
            return Results<AgentCenterAgentModel>.Success([.. list.Select(a => ToCenter(a, sched.Count(s => s.Agent == a.Code && s.Enabled)))], ConstantHelper.Message.GetAllSuccessfully);
        }

        public async Task<IResult<AgentOverviewModel>> GetOverview()
        {
            var list = (await admin.GetAll()).ListData ?? [];
            var sched = (await admin.GetSchedules()).ListData ?? [];
            var activity = (await admin.GetActivity(new AgentActivityRequest { PageSize = 200 })).Data?.ListRow ?? [];
            var agents = list.Select(a => ToCenter(a, sched.Count(s => s.Agent == a.Code && s.Enabled))).ToList();
            foreach (var a in agents)
            {
                var last = activity.FirstOrDefault(r => r.Agent == a.Code);
                if (last != null)
                {
                    a.LastAt ??= last.At;
                    a.LastLine = $"{last.At:dd/MM HH:mm} · {last.AskingUserName ?? (last.OnBehalfOf != null ? "Bot " + last.OnBehalfOf : "theo lịch")} · {last.Tool}";
                }
            }
            var (tasks, _) = await BuildTasksAsync(false);
            var open = tasks.Where(t => t.Status == "OPEN").ToList();
            foreach (var a in agents)
            {
                a.OpenTasks = open.Count(t => t.Agent == a.Code);
            }
            var steps = await ComputeStepsAsync(clock.Today);
            int notes = ((await knowledge.GetTree()).ListData ?? []).Sum(f => f.NoteCount);
            var today = activity.Where(r => r.At >= clock.Today).ToList();
            var m = new AgentOverviewModel
            {
                Date = clock.Today, GeneratedAt = clock.Now, ListAgent = agents, Running = agents.Count(a => a.State == "ok"), Total = agents.Count, CallsToday = agents.Sum(a => a.CallsToday),
                Askers = today.Select(r => r.AskingUserId?.ToString() ?? r.OnBehalfOf).Where(x => x != null).Distinct().Count(), FailedToday = agents.Sum(a => a.FailedToday), DeniedToday = agents.Sum(a => a.DeniedToday),
                SchedulesOn = sched.Count(s => s.Enabled && s.AgentActive), SchedulesTotal = sched.Count, KnowledgeNotes = notes, TasksOpen = open.Count, TasksHot = open.Count(t => t.Severity == "HOT"),
                FlowDate = clock.Today, FlowSteps = steps.Count, FlowAttention = steps.Count(s => s.Status is "BAD" or "WARN"),
                ListFeed = [.. activity.Take(8).Select(r => new AgentFeedModel
                {
                    At = r.At, Agent = r.Agent, Text = (r.Status == "Succeeded" ? "gọi " : r.Status == "Denied" ? "bị từ chối: " : "lỗi: ") + r.Tool + (r.Error is { Length: > 0 } e && r.Status != "Succeeded" ? $" ({Cut(e, 80)})" : string.Empty),
                    Who = r.AskingUserName ?? (r.OnBehalfOf != null ? "Bot " + r.OnBehalfOf : r.CorrelationId is { } c && c.StartsWith("sched:", StringComparison.Ordinal) ? "Lịch " + c.Split(':')[1] : "theo lịch"),
                    Status = r.Status,
                })],
            };
            return Result<AgentOverviewModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
        }
    }
}

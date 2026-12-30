namespace AppDelicare.Model.Model
{
    /// <summary>KHT-1 (D-228 a): lọc danh sách Kế hoạch tuần – Tab: all / lap / cho / ok / run / past.</summary>
    public class WeekPlanListRequest
    {
        public string? Tab { get; set; }
        public int? Year { get; set; }
    }

    public class WeekPlanListModel
    {
        public List<WeekPlanItemModel> ListData { get; set; } = [];
        /// <summary>Số tuần theo từng tab (all, lap, cho, ok, run, past).</summary>
        public Dictionary<string, int> TabCounts { get; set; } = [];
        /// <summary>D-228 (l): người xem có quyền doanh thu / lãi lỗ (false → các cột tiền = null, máy chủ không trả).</summary>
        public bool CanSeeMoney { get; set; }
        public bool Enabled { get; set; }
        public DateTime NextWeek { get; set; }
    }

    /// <summary>KHT-1: một dòng / một tuần – dùng chung cho danh sách, chi tiết, Việc của tôi.</summary>
    public class WeekPlanItemModel
    {
        public DateTime WeekStart { get; set; }
        public int WeekNo { get; set; }
        /// <summary>"Tuần này" / "Tuần sau" / null.</summary>
        public string? WeekTag { get; set; }
        public bool IsPast { get; set; }
        public Guid? MenuId { get; set; }
        public string? MenuCode { get; set; }
        /// <summary>Tình trạng: MENU_DRAFT, MENU_WAIT, MENU_BACK, PORTION, PLAN_WAIT, PLAN_BACK, PLAN_OK, PLAN_ADJ, RUN, PAST.</summary>
        public string State { get; set; } = "MENU_DRAFT";
        public string? StateName { get; set; }
        /// <summary>Tab: lap / cho / ok / run / past.</summary>
        public string Tab { get; set; } = "lap";
        /// <summary>Bước đang làm (1..4).</summary>
        public int Step { get; set; } = 1;
        public string? NextWho { get; set; }
        public string? NextWhat { get; set; }
        public DateTime? NextDue { get; set; }
        /// <summary>KHT-FIX-1.3 (D-228 u): hạn tính cả ngày (hạn bước 1 = hết ngày Thứ Tư) – giao diện hiện "T4 dd/MM", không hiện giờ.</summary>
        public bool NextDueAllDay { get; set; }
        public bool Overdue { get; set; }
        /// <summary>Nút theo vai trò: DO (Làm tiếp) / APPROVE (Duyệt) / VIEW (Xem).</summary>
        public string Action { get; set; } = "VIEW";
        public int ActionStep { get; set; } = 1;
        public string MenuState { get; set; } = "NONE";
        public string? MenuStateName { get; set; }
        public int? MenuApprovalStep { get; set; }
        public int EmptyCells { get; set; }
        public int Points { get; set; }
        public int ConfirmedPoints { get; set; }
        public int UnsentPoints { get; set; }
        public decimal Portions { get; set; }
        public decimal? Revenue { get; set; }
        public decimal? Cost { get; set; }
        public decimal? FcPct { get; set; }
        public decimal? Profit { get; set; }
        /// <summary>KHT-FIX-3 (D-232 m, n): suất chưa có món (không tính tiền) và số món chưa có giá của tuần.</summary>
        public decimal NoDish { get; set; }
        public int MissingCost { get; set; }
        /// <summary>D-232 (o): tuần đang chạy mà kế hoạch chưa được duyệt – ghi đỏ, không có dấu ✓, không trình duyệt nữa.</summary>
        public bool RunUnapproved { get; set; }
        public Guid? PlanRequestId { get; set; }
        public string? PlanRequestNo { get; set; }
        public int? PlanApprovalStep { get; set; }
        public DateTime? WeekLockAt { get; set; }
        public bool AfterCutoff { get; set; }
    }

    public class WeekPlanStepModel
    {
        public int No { get; set; }
        public string? Name { get; set; }
        /// <summary>done / doing / wait / lock.</summary>
        public string State { get; set; } = "wait";
        public string? Summary { get; set; }
        /// <summary>Lý do khóa (nút xám + lý do – D-228 b).</summary>
        public string? LockReason { get; set; }
        /// <summary>KHT-FIX-1 (D-228 r): lý do khóa rút gọn trên thanh 4 bước ("Chờ bước 1", "Chưa bật"); câu đầy đủ ở <see cref="LockReason"/>.</summary>
        public string? LockShort { get; set; }
    }

    public class WeekPlanDiffModel
    {
        /// <summary>Thực đơn / Số suất / Menu của khách.</summary>
        public string Kind { get; set; } = "";
        public string? Where { get; set; }
        public string? Before { get; set; }
        public string? After { get; set; }
    }

    public class WeekPlanHistoryModel
    {
        public string? RequestNo { get; set; }
        public string? Type { get; set; }
        public DateTime At { get; set; }
        public string? Who { get; set; }
        public string? What { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>YCD-4 [w3], [w4a]: một dòng định lượng khác chuẩn ("Cá kho 350 g · 120 suất").</summary>
    public class WeekPlanPortionModel
    {
        public string? Status { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public Guid? DishId { get; set; }
        public string? DishName { get; set; }
        public string? StandardText { get; set; }
        public string? SizeText { get; set; }
        public decimal Portions { get; set; }
        public int Customers { get; set; }
    }

    public class WeekPlanDetailModel
    {
        public WeekPlanItemModel Item { get; set; } = new();
        public List<WeekPlanStepModel> ListStep { get; set; } = [];
        /// <summary>Khóa theo thao tác (key → lý do; không có key = làm được): sendCustomer, customerMenu, submitPlan, salesEdit, approvePlan.</summary>
        public Dictionary<string, string> Locks { get; set; } = [];
        /// <summary>D-228 (f): khác biệt so với bản đã trình / đã duyệt.</summary>
        public List<WeekPlanDiffModel> ListDiff { get; set; } = [];
        /// <summary>Bản so sánh: SUBMITTED (đang chờ, đổi sau khi trình) / APPROVED (đã duyệt, đổi sau duyệt) / null.</summary>
        public string? DiffBase { get; set; }
        /// <summary>KHT-FIX-3 (D-232 m): số của bản đã trình / đã duyệt để so "Lãi a → b". Tiền = null khi không có quyền.</summary>
        public WeekMoneyModel? Basis { get; set; }
        /// <summary>D-232 (m, n): số liệu bước 4.</summary>
        public WeekBoardModel? Board { get; set; }
        /// <summary>Số ghi vào nội dung trình (đủ tiền) – chỉ dùng trong máy chủ.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public WeekMoneyModel? PlanMoney { get; set; }
        /// <summary>D-232 (k): thực đơn tuần còn Nháp kiểu cũ và người xem có quyền sửa → giao diện chuyển sang nhiều lựa chọn trước khi vẽ các bước.</summary>
        public bool NeedConvert { get; set; }
        /// <summary>Ba chặng của lần trình gần nhất: Kinh doanh trình → COO → Tổng giám đốc.</summary>
        public List<WeekPlanStageModel> ListStage { get; set; } = [];
        public List<string> ListWarn { get; set; } = [];
        public List<WeekPlanHistoryModel> ListHistory { get; set; } = [];
        public bool CanSeeMoney { get; set; }
        public bool CanSubmit { get; set; }
        public bool CanRecall { get; set; }
        public bool CanDecide { get; set; }
        public bool Enabled { get; set; }
        /// <summary>YCD (D-230 o, q, u): yêu cầu riêng của tuần (thêm định lượng / đổi menu) – số lần gửi, số dòng / lần gửi chờ Tổng giám đốc, số lần gửi đã duyệt.</summary>
        public int SpecialCount { get; set; }
        public int SpecialPending { get; set; }
        public int SpecialPendingGroups { get; set; }
        public int SpecialApproved { get; set; }
        /// <summary>YCD-4 [w3]: định lượng khác chuẩn TGĐ đã duyệt, gộp theo bữa × món × định lượng.</summary>
        public List<WeekPlanPortionModel> ListPortion { get; set; } = [];
    }

    /// <summary>KHT-FIX-3 (D-232 m): một chặng của dải duyệt bước 4.</summary>
    public class WeekPlanStageModel
    {
        public string? Name { get; set; }
        /// <summary>done / doing / wait / back.</summary>
        public string State { get; set; } = "wait";
        public string? Who { get; set; }
        public DateTime? At { get; set; }
        public DateTime? DueAt { get; set; }
        public string? Text { get; set; }
        public string? Note { get; set; }
    }

    public class WeekPlanWeekRequest
    {
        public DateTime? WeekStart { get; set; }
    }

    public class WeekPlanSubmitRequest
    {
        public DateTime? WeekStart { get; set; }
        public string? Note { get; set; }
        /// <summary>Người trình đã đánh dấu đã xem các cảnh báo.</summary>
        public bool WarningsSeen { get; set; }
    }

    public class WeekPlanDecideRequest
    {
        public DateTime? WeekStart { get; set; }
        public bool Approve { get; set; }
        public string? Note { get; set; }
        /// <summary>Người duyệt đã xem bảng thay đổi từ lúc trình (bắt buộc khi số liệu đã khác – AC8).</summary>
        public bool ChangesSeen { get; set; }
        /// <summary>Người duyệt đã tích các cảnh báo (D-228 f).</summary>
        public bool WarningsSeen { get; set; }
    }

    public class WeekPlanRecallRequest
    {
        public DateTime? WeekStart { get; set; }
        public string? Reason { get; set; }
    }

    /// <summary>KHT-4 (D-228 e): "Lấy menu riêng tuần trước cho tất cả khách" – kết quả xem trước / áp dụng theo từng điểm giao.</summary>
    public class WeekPlanCopyAllModel
    {
        public bool Applied { get; set; }
        public int PointCount { get; set; }
        public int OkCount { get; set; }
        public int ErrorCount { get; set; }
        public int SkipCount { get; set; }
        public List<WeekPlanCopyPointModel> ListPoint { get; set; } = [];
    }

    public class WeekPlanCopyPointModel
    {
        public Guid DeliveryLocationId { get; set; }
        public string? CustomerName { get; set; }
        public string? LocationName { get; set; }
        /// <summary>OK / SKIP (không có gì để lấy) / ERROR.</summary>
        public string Result { get; set; } = "OK";
        public string? Message { get; set; }
        public int SetCount { get; set; }
    }
}

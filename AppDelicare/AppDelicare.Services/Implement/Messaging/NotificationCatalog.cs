using AppDelicare.Model.Helper;

namespace AppDelicare.Services.Implement.Messaging
{
    /// <summary>Một mẫu tin: phạm vi (chọn bot), mức (KHẨN / THƯỜNG / TỔNG HỢP), mô tả cho màn quản trị. Câu chữ nằm ở AppDelicare.Messaging/Presentation.</summary>
    public sealed record NotificationTemplate(string Code, string Scope, string Level, string Description);

    /// <summary>
    /// BOT-1.1 khung → BOT-1.7 đủ danh mục theo BOT_TELEGRAM §5.1 (mã mẫu, phạm vi → bot đích, mức). Service nghiệp vụ chỉ gọi
    /// <see cref="BusinessNotifier"/> / <see cref="NotificationService"/> với mã ở đây – không ghi câu chữ. Mẫu theo lịch (ProgressWatch, bản tin…) phát ở BOT-2.x.
    /// </summary>
    public static class NotificationCatalog
    {
        public const string ManualText = "MANUAL_TEXT";
        public const string SystemTest = "SYSTEM_TEST";
        // Cá nhân / duyệt
        public const string ShiftConfirmed = "SHIFT_CONFIRMED";
        /// <summary>UI-6.37 (D-118 e): ca đã chốt bị đổi / hủy – báo từng nhân viên khi bấm "Gửi N thay đổi".</summary>
        public const string ShiftChanged = "SHIFT_CHANGED";
        /// <summary>UI-6.39 (D-120): đề nghị đổi / nhường ca – người nhận đồng ý / từ chối.</summary>
        public const string SwapConsent = "SWAP_CONSENT";
        public const string ApprovalPending = "APPROVAL_PENDING";
        public const string ApprovalResult = "APPROVAL_RESULT";
        /// <summary>FIX-E2E-1.2 (D-163 b – N1): yêu cầu quá mốc nghiệp vụ → Hết hạn – báo người gửi.</summary>
        public const string ApprovalExpired = "APPROVAL_EXPIRED";
        // Bếp / ATTP
        public const string BatchLate = "BATCH_LATE";
        public const string ProductionVariance = "PRODUCTION_VARIANCE";
        public const string CoreTempLow = "CORE_TEMP_LOW";
        public const string FoodSafetyCritical = "FOODSAFETY_CRITICAL";
        public const string IotOutOfRange = "IOT_OUT_OF_RANGE";
        /// <summary>UI-6.31: khu đo tay đến giờ chưa đo / cảm biến mất tín hiệu.</summary>
        public const string TemperatureDue = "TEMPERATURE_DUE";
        /// <summary>UI-6.34: chuyến đủ hàng / sắp xuất bến mà chưa đủ / chưa tự lập được chuyến.</summary>
        public const string RouteReady = "ROUTE_READY";
        /// <summary>UI-6.33: sự cố NCC quá hạn xử lý.</summary>
        public const string SupplierIssueOverdue = "SUPPLIER_ISSUE_OVERDUE";
        public const string ChecklistDue = "CHECKLIST_DUE";
        // Kế hoạch / kho / mua hàng
        public const string PlanReady = "PLAN_READY";
        public const string ShortageMrp = "SHORTAGE_MRP";
        public const string StockLow = "STOCK_LOW";
        public const string LotExpiring = "LOT_EXPIRING";
        public const string PoLate = "PO_LATE";
        public const string QcIncomingFail = "QC_INCOMING_FAIL";
        // QA-1.2 (D-190): hậu kiểm QA
        public const string QcReviewFail = "QC_REVIEW_FAIL";
        public const string QcReviewOverdue = "QC_REVIEW_OVERDUE";
        public const string QcHoldDecide = "QC_HOLD_DECIDE";
        public const string QcFixTask = "QC_FIX_TASK";
        // Giao vận / điểm phát
        public const string TripNotDeparted = "TRIP_NOT_DEPARTED";
        public const string TripDeparted = "TRIP_DEPARTED";
        public const string StopLate = "STOP_LATE";
        public const string DeliveryTempLow = "DELIVERY_TEMP_LOW";
        public const string ShortageReported = "SHORTAGE_REPORTED";
        // Khách hàng / kinh doanh
        public const string ComplaintNew = "COMPLAINT_NEW";
        public const string ComplaintSla = "COMPLAINT_SLA";
        public const string ContainerLoss = "CONTAINER_LOSS";
        public const string OrdersUnconfirmed = "ORDERS_UNCONFIRMED";
        public const string MenuPublished = "MENU_PUBLISHED";
        // Nhân sự / điều hành / hệ thống
        public const string NotCheckedIn = "NOT_CHECKED_IN";
        public const string MorningBrief = "MORNING_BRIEF";
        public const string DailyReport = "DAILY_REPORT";
        public const string PeriodReport = "PERIOD_REPORT";
        public const string SystemJobFailed = "SYSTEM_JOB_FAILED";
        public const string OutboundFailing = "OUTBOUND_FAILING";
        public const string IncidentUnclaimed = "INCIDENT_UNCLAIMED";
        // BOT-2.1: thẻ ghim đầu chat (messaging ghim sau khi gửi, sửa khi nội dung đổi).
        public const string ShiftCard = "SHIFT_CARD";
        public const string DayCard = "DAY_CARD";
        // BOT-2.2: nhắc người duyệt trước ngày nghỉ.
        public const string LeaveHandover = "LEAVE_HANDOVER";
        // BOT-2.3: tin theo lịch.
        public const string ApprovalOverdue = "APPROVAL_OVERDUE";
        /// <summary>APR-1.7 (D-81): tổng hợp duyệt cuối ngày – người duyệt (còn chờ, quá hạn, có cảnh báo).</summary>
        public const string ApprovalDigest = "APPROVAL_DIGEST";
        public const string IngredientsTonight = "INGREDIENTS_TONIGHT";
        /// <summary>BIZ-3.4: thứ Tư chưa có thực đơn chung tuần sau.</summary>
        public const string MenuMissing = "MENU_MISSING";
        /// <summary>U21 (KHT-ALL, D-228 i): tới mốc chốt tuần mà kế hoạch tuần chưa duyệt / thực đơn chưa công bố – COO, Tổng giám đốc (báo đỏ).</summary>
        public const string WeekPlanCutoff = "WEEK_PLAN_CUTOFF";
        /// <summary>BIZ-3.4: thứ Sáu khách chưa đăng ký suất tuần sau.</summary>
        public const string OrderWeekMissing = "ORDER_WEEK_MISSING";
        /// <summary>BIZ-3.3: giá NCC đổi làm thực đơn vượt FC %.</summary>
        public const string FoodCostOver = "FOOD_COST_OVER";
        /// <summary>RETAIL-1: khách lẻ đặt đơn trên trang web – người xử lý đơn khách lẻ gọi xác nhận.</summary>
        public const string RetailOrderNew = "RETAIL_ORDER_NEW";
        /// <summary>UI-6.51 (D-137): kế hoạch mua – tới hạn đặt chưa có đơn mua / quá hạn; gửi NCC lỗi; NCC chưa xác nhận sát giờ giao; ngày dùng nguyên liệu thay thế.</summary>
        /// <summary>AI-11 (D-133): cảnh báo chủ động của agent (nhận xét + phương án) – người có quyền Thêm màn liên quan.</summary>
        public const string AgentAlert = "AGENT_ALERT";
        /// <summary>AI-13 (D-133): chi phí Trợ lý AI chạm ngưỡng % ngân sách tháng – CEO / COO / FIN-IT.</summary>
        public const string AgentCostAlert = "AGENT_COST_ALERT";
        /// <summary>AI-28.8 (D-214 i): người hỏi chạm mức báo / 100 % hạn mức Trợ lý AI tháng – chính người đó, 1 lần / mức / tháng.</summary>
        public const string AgentQuotaAlert = "AGENT_QUOTA_ALERT";
        /// <summary>AI-28.8 (D-215 h): báo cáo sử dụng trợ lý ngày trước (07:00) – người có quyền "Báo cáo sử dụng trợ lý".</summary>
        public const string AgentUsageDaily = "AGENT_USAGE_DAILY";
        /// <summary>AI-26 (D-153 h): agent lỗi / phản hồi chậm vượt ngưỡng – người có quyền Thêm Nhật ký tích hợp (FIN-IT); 1 lần / sự cố.</summary>
        public const string AgentMonitorAlert = "AGENT_MONITOR_ALERT";
        /// <summary>AI-25.4 (D-143): bản tin dựng bằng mẫu (ban-tin.yaml) – người có quyền mục ai-ban-tin-*.</summary>
        public const string AgentBriefing = "AGENT_BRIEFING";
        /// <summary>AI-12 (D-133): ghi chú kho tri thức quá hạn rà soát – chủ thư mục.</summary>
        public const string KnowledgeReviewDue = "KNOWLEDGE_REVIEW_DUE";
        /// <summary>AI-22.4: việc theo dõi (công văn, biên bản họp) sắp / quá hạn – người được giao.</summary>
        public const string KnowledgeTaskDue = "KNOWLEDGE_TASK_DUE";
        public const string PurchaseDueNoOrder = "PURCHASE_DUE_NO_ORDER";
        /// <summary>MH-1.8 (D-217 j): kinh doanh trả lời đề nghị mua của kho (đưa vào phiếu / từ chối + lý do) – người gửi đề nghị.</summary>
        public const string StoreRequestReply = "STORE_REQUEST_REPLY";
        /// <summary>HOME-1 (D-200 h): việc được giao (WorkTask MANUAL / QA_ASK) – người nhận (đích danh hoặc thành viên vai trong phạm vi).</summary>
        public const string WorkTaskAssigned = "WORK_TASK_ASSIGNED";
        /// <summary>HOME-1 (D-200 h): người giao bấm Nhắc (≤ 1 lần / 2 giờ) – người nhận.</summary>
        public const string WorkTaskNudge = "WORK_TASK_NUDGE";
        public const string PurchaseSendFailed = "PURCHASE_SEND_FAILED";
        public const string PurchaseSupplierUnconfirmed = "PURCHASE_SUPPLIER_UNCONFIRMED";
        public const string PurchaseSubstitution = "PURCHASE_SUBSTITUTION";

        private const string P = MessagingCode.Scope.Personal, D = MessagingCode.Scope.Department, X = MessagingCode.Scope.CrossDepartment,
            A = MessagingCode.Scope.Approval, C = MessagingCode.Scope.Critical;
        private const string Urgent = MessagingCode.Level.Urgent, Normal = MessagingCode.Level.Normal, Digest = MessagingCode.Level.Digest;

        private static readonly Dictionary<string, NotificationTemplate> Templates = new NotificationTemplate[]
        {
            new(ManualText, P, Normal, "Tin gửi tay từ màn Tin nhắn đi (#/int-outbound)"),
            new(SystemTest, P, Normal, "Tin thử kết nối bot"),
            new(ShiftConfirmed, P, Normal, "Phân ca đã xác nhận (ShiftAssignment/Confirm) – nhân viên được phân"),
            new(SwapConsent, P, Normal, "Đề nghị đổi / nhường ca – người nhận (✅ Đồng ý / ❌ Từ chối)"),
            new(ShiftChanged, P, Normal, "Ca đã chốt bị đổi / hủy (ShiftAssignment/Confirm – Gửi thay đổi) – nhân viên"),
            new(ApprovalPending, A, Normal, "Cấp duyệt mới (gửi duyệt / chuyển cấp) – người duyệt của cấp"),
            new(ApprovalResult, P, Normal, "Kết quả duyệt (đơn nghỉ / đổi ca / chứng từ) – người gửi"),
            new(ApprovalExpired, P, Normal, "Yêu cầu duyệt hết hạn (quá mốc nghiệp vụ, chưa ai quyết) – người gửi"),
            new(BatchLate, D, Urgent, "Mẻ trễ > 15′ – trưởng ca"),
            new(ProductionVariance, D, Normal, "Chênh lệch tiêu hao vượt ngưỡng của ngày (1 tin gộp lúc đóng lệnh cuối ngày) – Bếp trưởng + COO"),
            new(CoreTempLow, X, Urgent, "Nhiệt độ lõi < 70 °C – trưởng ca, QA, bếp trưởng"),
            new(FoodSafetyCritical, C, Urgent, "Lỗi trọng yếu checklist ATTP – QA, trưởng ca, bếp trưởng, COO"),
            new(IotOutOfRange, D, Urgent, "Nhiệt độ kho / khu ngoài ngưỡng (cảm biến hoặc đo tay) – QA, nhân viên kho"),
            new(SupplierIssueOverdue, D, Normal, "Sự cố nhà cung cấp quá hạn xử lý – QA, mua hàng"),
            new(RetailOrderNew, D, Normal, "Đơn khách lẻ mới đặt trên trang web – nhân viên bán lẻ (quyền Thêm màn Đơn khách lẻ)"),
            new(KnowledgeReviewDue, D, Digest, "Kho tri thức: ghi chú quá hạn rà soát (thứ Hai) – chủ thư mục"),
            new(WorkTaskAssigned, P, Normal, "Việc được giao (Trang chủ › Việc được giao) – người nhận / thành viên vai trong phạm vi; Nhận làm / Báo xong → Tin báo người giao"),
            new(WorkTaskNudge, P, Normal, "Người giao nhắc việc chưa xong (≤ 1 lần / 2 giờ) – người nhận"),
            new(KnowledgeTaskDue, P, Normal, "Việc được giao (sổ công văn, biên bản họp) sắp / quá hạn – người được giao, 07:00"),
            new(AgentBriefing, P, Normal, "Bản tin dựng bằng mẫu từ câu hỏi nhanh (không AI) – sáng / chiều Ban GĐ, kho, bếp, nhắc chốt suất; người có quyền mục ai-ban-tin-*"),
            new(AgentCostAlert, X, Urgent, "Chi phí Trợ lý AI chạm ngưỡng % ngân sách tháng (Agent:MonthlyBudget) – CEO, COO, FIN-IT"),
            new(AgentQuotaAlert, P, Normal, "Người hỏi đã dùng ≥ Agent:Quota:WarnPct % / 100 % hạn mức Trợ lý AI tháng (phòng ban hoặc cá nhân) – chính người đó, 1 lần / mức / tháng"),
            new(AgentUsageDaily, X, Digest, "Báo cáo sử dụng Trợ lý AI ngày trước (07:00): số lượt, chi phí, câu cần xem – người có quyền mục Báo cáo sử dụng trợ lý (mặc định CEO)"),
            new(AgentMonitorAlert, X, Urgent, "Agent lỗi ≥ Agent:AlertErrorCount lượt / Agent:AlertErrorWindowMinutes hoặc phản hồi chậm > Agent:AlertSlowSeconds – FIN-IT (quyền Thêm Nhật ký tích hợp), 1 lần / sự cố"),
            new(AgentAlert, D, Normal, "Trợ lý AI cảnh báo chủ động (nhận xét + phương án) – người phụ trách màn liên quan; mỗi sự kiện 1 tin"),
            new(StoreRequestReply, P, Normal, "Đề nghị mua của kho: kinh doanh đưa vào phiếu mua / từ chối kèm lý do – người gửi đề nghị"),
            new(PurchaseDueNoOrder, D, Normal, "Kế hoạch mua: nguyên liệu tới hạn / quá hạn đặt chưa có đơn mua sau lần chạy 14:00 – Mua hàng"),
            new(PurchaseSendFailed, D, Normal, "Nhắc gửi đơn mua đã duyệt cho NCC (sao chép tin + ghi đã gửi)"),
            new(PurchaseSupplierUnconfirmed, D, Normal, "Đơn đã gửi sắp tới giờ giao chưa nhận hàng – Mua hàng gọi NCC xác nhận"),
            new(PurchaseSubstitution, D, Normal, "Ngày cần hàng có dùng nguyên liệu thay thế (vd vai 60 kg + mông 60 kg) – Bếp trưởng"),
            new(RouteReady, D, Normal, "Chuyến đủ hàng / sắp xuất bến mà chưa đủ thực đơn – điều phối"),
            new(TemperatureDue, D, Normal, "Khu chưa đo nhiệt độ trong ca / cảm biến mất tín hiệu – trưởng ca, QA"),
            new(ChecklistDue, D, Normal, "Kiểm tra ATTP theo ca quá hạn – trưởng ca, QA"),
            new(PlanReady, X, Normal, "Khóa đơn → kế hoạch / lịch xe chờ duyệt"),
            new(ShortageMrp, X, Normal, "Thiếu nguyên liệu sau MRP – mua hàng, nhân viên kho"),
            new(StockLow, D, Normal, "Dưới ngưỡng an toàn – nhân viên kho"),
            new(LotExpiring, D, Normal, "Lô cận / hết hạn – nhân viên kho"),
            new(PoLate, X, Normal, "PO trễ hẹn giao – nhân viên kho, mua hàng"),
            new(QcIncomingFail, X, Urgent, "QC đầu vào không đạt – nhân viên kho, QA, mua hàng"),
            new(QcReviewFail, X, Urgent, "QA hậu kiểm không đạt (sơ chế, mẻ, kiểm tra ca, nhiệt độ, khay, giao) – người phụ trách khu, QA"),
            new(QcReviewOverdue, D, Normal, "Việc hậu kiểm ATTP quá hạn (hết ca + Qc:ReviewHours) – người có quyền Sửa Hậu kiểm QA (theo quyền, không theo tên nhóm – D-31), tối đa 1 tin / 4 giờ"),
            new(QcHoldDecide, X, Urgent, "Tạm giữ khẩn cấp lô / mẻ – COO quyết Thả / Đề xuất hủy trong Qc:HoldDecideHours; quá hạn nhắc COO + CEO"),
            new(QcFixTask, D, Normal, "QA giao việc khắc phục – nhóm phụ trách khu (Việc của tôi › Ghi khắc phục)"),
            new(TripNotDeparted, D, Urgent, "Xe chưa rời bếp quá giờ – điều phối"),
            new(TripDeparted, D, Normal, "Xe xuất phát – điểm phát suất"),
            new(StopLate, X, Urgent, "Điểm giao trễ – điều phối"),
            new(DeliveryTempLow, X, Urgent, "Nhiệt độ giao < 60 °C – điều phối"),
            new(ShortageReported, X, Urgent, "Báo thiếu suất – bếp trưởng, điều phối, TP KD"),
            new(ComplaintNew, D, Normal, "Phản ánh mới – CSKH (mức cao: liên phòng)"),
            new(ComplaintSla, X, Urgent, "Phản ánh sắp quá hạn – CSKH, TP KD"),
            new(ContainerLoss, X, Digest, "Thất thoát hộp khay vượt ngưỡng – kế toán"),
            new(OrdersUnconfirmed, D, Urgent, "18:00 thẻ việc Kinh doanh (Việc của tôi) – NV KD phụ trách; khách chưa có NV → người Thêm đơn hàng (KD-1.8)"),
            new(MenuMissing, X, Urgent, "Thứ Tư 09:00 chưa có thực đơn chung tuần sau – Kế hoạch, COO; đã công bố mà còn món chưa có công thức khóa / bữa FC vượt (D-224 n) – Kinh doanh, Bếp trưởng, COO"),
            new(WeekPlanCutoff, X, Urgent, "Thứ Sáu 20:00 chốt tuần mà kế hoạch tuần chưa duyệt / thực đơn chưa công bố – COO, Tổng giám đốc (+ người lập thực đơn)"),
            new(OrderWeekMissing, D, Normal, "Thứ Sáu 16:00 khách chưa đăng ký suất tuần sau – NV KD"),
            new(FoodCostOver, X, Urgent, "Giá NCC đổi → thực đơn vượt FC % – Kế hoạch, COO"),
            new(MenuPublished, D, Digest, "Thực đơn công bố – kế hoạch, KD, bếp"),
            new(NotCheckedIn, D, Normal, "Chưa vào ca > 10′ – trưởng ca, nhân sự"),
            new(MorningBrief, X, Digest, "Bản tin 07:00"),
            new(DailyReport, X, Digest, "Báo cáo 17:00"),
            new(PeriodReport, X, Digest, "Báo cáo tuần / tháng"),
            new(SystemJobFailed, D, Urgent, "Job tự động lỗi – IT"),
            new(OutboundFailing, D, Urgent, "Tin gửi lỗi nhiều lần – IT"),
            new(IncidentUnclaimed, X, Urgent, "Sự việc liên phòng quá hạn chưa ai nhận – COO, PMO"),
            new(ShiftCard, P, Normal, "Thẻ ca (15′ trước ca, ghim, cập nhật trong ca) – BOT-2.1"),
            new(DayCard, X, Digest, "Thẻ ngày 07:00 cho quản lý (bot DH, ghim) – BOT-2.1"),
            new(LeaveHandover, P, Normal, "Người duyệt sắp nghỉ: còn việc chờ duyệt – BOT-2.2"),
            new(ApprovalOverdue, A, Normal, "Duyệt quá hạn – người duyệt của cấp; quá thêm 1 ngày → COO (bot DH) – BOT-2.3"),
            new(ApprovalDigest, A, Digest, "Tổng hợp duyệt cuối ngày (Messaging:ApprovalDigestHour) – người duyệt còn việc chờ – APR-1.7"),
            new(IngredientsTonight, D, Normal, "21:00 nguyên liệu cho sản xuất ngày mai – nhân viên kho – BOT-2.3"),
        }.ToDictionary(t => t.Code, StringComparer.OrdinalIgnoreCase);

        public static NotificationTemplate? Find(string? code)
            => code != null && Templates.TryGetValue(code, out var t) ? t : null;

        public static IReadOnlyCollection<NotificationTemplate> All => Templates.Values;

        /// <summary>Mẫu được ghim đầu chat sau khi gửi (BOT-2.1).</summary>
        public static bool IsPinned(string? code) => code is ShiftCard or DayCard;

        /// <summary>BOT-2.2: mẫu là "sự việc" – tin có nút Nhận xử lý / Ghi chú / Đã xử lý, có leo thang.</summary>
        public static bool IsIncident(string? code) => code is FoodSafetyCritical or CoreTempLow or IotOutOfRange or QcIncomingFail or DeliveryTempLow or StopLate
            or TripNotDeparted or ShortageReported or IncidentUnclaimed;

        /// <summary>Bot đích theo phạm vi (BOT_TELEGRAM §0): cá nhân / trong phòng → VH; liên phòng / duyệt / nghiêm trọng → DH (người không có DH → bot họ có).</summary>
        public static string BotFor(string scope) => scope switch
        {
            MessagingCode.Scope.CrossDepartment or MessagingCode.Scope.Approval or MessagingCode.Scope.Critical => MessagingCode.BotDieuHanh,
            _ => MessagingCode.BotVanHanh,
        };
    }
}

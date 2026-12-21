namespace AppDelicare.Model.Model
{
    /// <summary>BOT-1.2: người dùng Telegram trên 1 bot (container messaging gửi kèm mọi lệnh định danh).</summary>
    public class BotIdentityRequest
    {
        public string? BotCode { get; set; }
        /// <summary>Telegram user id (from.id).</summary>
        public string? ExternalUserId { get; set; }
        public string? ExternalUsername { get; set; }
        public string? DisplayName { get; set; }
    }

    /// <summary>BOT-1.2: chấm công cho người chỉ có EmployeeId (qua bot, ghi dưới system).</summary>
    public class BotEmployeeCheckRequest : BotIdentityRequest
    {
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        /// <summary>GPS (mặc định) / QR.</summary>
        public string? SourceChannel { get; set; }
        public string? WorkstationCode { get; set; }
        /// <summary>ATT-QR-1 (D-158 e): mã QR đã quét "MÃ.CHỮKÝ" (SourceChannel = QR).</summary>
        public string? QrCode { get; set; }
        /// <summary>Khóa chống trùng (vd. TG:{bot}:{update_id}).</summary>
        public string? ExternalEventId { get; set; }
    }

    /// <summary>UI-6.39 (D-120): người nhận trả lời đề nghị đổi / nhường ca qua bot.</summary>
    public class BotSwapConsentRequest : BotIdentityRequest
    {
        public Guid SwapId { get; set; }
        public bool Accept { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>BOT-1.5a: xin nghỉ qua bot (người chỉ có EmployeeId).</summary>
    public class BotEmployeeLeaveRequest : BotIdentityRequest
    {
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string? LeaveTypeCode { get; set; }
        public string? Reason { get; set; }
    }

    public class BotEmployeeShiftModel
    {
        public Guid AssignmentId { get; set; }
        public DateTime WorkDate { get; set; }
        public string? ShiftCode { get; set; }
        public string? ShiftName { get; set; }
        public DateTime? PlannedStart { get; set; }
        public DateTime? PlannedEnd { get; set; }
        public string? AssignmentStatus { get; set; }
    }

    /// <summary>BOT-1.5c (DECISIONS p24): ca có thể đổi với ca của tôi – chỉ tên đồng nghiệp cùng đơn vị + ca (không lộ dữ liệu khác).</summary>
    public class BotSwapCandidatesModel
    {
        public BotEmployeeShiftModel Current { get; set; } = null!;
        /// <summary>Ca còn mở của đồng nghiệp (đổi chéo).</summary>
        public List<BotSwapCandidateModel> ListShift { get; set; } = [];
        /// <summary>Đồng nghiệp đang làm cùng đơn vị (nhường ca).</summary>
        public List<BotSwapCandidateModel> ListColleague { get; set; } = [];
    }

    public class BotSwapCandidateModel
    {
        public Guid EmployeeId { get; set; }
        public string? EmployeeName { get; set; }
        public Guid? AssignmentId { get; set; }
        public DateTime? WorkDate { get; set; }
        public string? ShiftName { get; set; }
        public DateTime? PlannedStart { get; set; }
        public DateTime? PlannedEnd { get; set; }
    }

    public class BotEmployeeRequestItemModel
    {
        public Guid Id { get; set; }
        /// <summary>LEAVE / SWAP.</summary>
        public string Kind { get; set; } = string.Empty;
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string? Status { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}

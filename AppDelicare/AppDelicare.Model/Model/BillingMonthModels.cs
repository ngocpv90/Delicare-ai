namespace AppDelicare.Model.Model
{
    /// <summary>UI-6.9 (D-87): bảng kê tháng – mọi khách một bảng.</summary>
    public class BillingMonthRequest
    {
        /// <summary>Ngày bất kỳ trong tháng (trống = tháng trước).</summary>
        public DateTime? Month { get; set; }
        public Guid? BranchId { get; set; }
        /// <summary>ACC-UI-1 (D-204 i): lịch sử một khách (GetExportHistory).</summary>
        public Guid? CustomerId { get; set; }
    }

    public class BillingMonthModel
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public List<BillingMonthCustomerModel> ListCustomer { get; set; } = [];
        public decimal GrandTotal { get; set; }
        public decimal MealAmount { get; set; }
        public decimal ContainerFee { get; set; }
        public decimal VatAmount { get; set; }
        public decimal BilledQuantity { get; set; }
        public int ReadyCount { get; set; }
        /// <summary>Khách có phát sinh (có dòng tính tiền hoặc đơn chờ đối soát).</summary>
        public int ActiveCount { get; set; }
        public int PendingOrders { get; set; }
        public int PendingCustomers { get; set; }
        /// <summary>FIX-E2E-1.3 (#32): đơn chưa tới ngày ăn (tách khỏi chờ đối soát).</summary>
        public int UpcomingOrders { get; set; }
        public decimal DeviationPct { get; set; }
        public List<BillingPendingOrderGroupModel> ListPendingGroup { get; set; } = [];

        // ---- ACC-UI-1 (D-204 g): một trục trạng thái + đếm 5 tab + dải tiến độ
        /// <summary>Đếm theo Stage: pending · ready · sent · disputed · confirmed · all (khách có phát sinh).</summary>
        public Dictionary<string, int> StageCount { get; set; } = [];
        /// <summary>Khách đã xác nhận (gồm đã lập phiếu bán) / khách có phát sinh.</summary>
        public int ConfirmedCount { get; set; }
        /// <summary>Khách đang chờ xác nhận quá N ngày (BusinessRules:BillingRemindAfterDays) – job nhắc.</summary>
        public int OverdueCount { get; set; }
        public int RemindAfterDays { get; set; }
        /// <summary>Có hộp thư gửi email (D-87 c) – chưa có: chỉ "Tôi đã gửi tay".</summary>
        public bool CanEmail { get; set; }
        /// <summary>Hạn chốt sổ của kỳ (Integration:Misa:CloseDueDay tháng sau).</summary>
        public DateTime DueDate { get; set; }
    }

    /// <summary>Trạng thái: READY (đã chốt hết đối soát) / PENDING (còn N đơn chờ – số tạm tính) / NONE (không phát sinh).</summary>
    public class BillingMonthCustomerModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerCode { get; set; }
        public string? CustomerName { get; set; }
        public string? ContractNumber { get; set; }
        public decimal BilledQuantity { get; set; }
        public decimal FaultQuantity { get; set; }
        public decimal MealAmount { get; set; }
        public decimal ContainerFee { get; set; }
        public decimal VatAmount { get; set; }
        public decimal GrandTotal { get; set; }
        public int PendingOrders { get; set; }
        public int CompensationOrders { get; set; }
        /// <summary>FIX-E2E-1.3 (#32): đơn chưa tới ngày ăn.</summary>
        public int UpcomingOrders { get; set; }
        public string Status { get; set; } = "NONE";
        public decimal? PreviousMealAmount { get; set; }
        public decimal? ChangePct { get; set; }
        public bool Warn { get; set; }
        /// <summary>ACC-3 (D-131 f): xác nhận của khách – NOT_SENT · SENT · CONFIRMED · DISPUTED · INVOICED.</summary>
        public string ConfirmState { get; set; } = "NOT_SENT";
        public string? ConfirmStateName { get; set; }
        public DateTime? ConfirmAt { get; set; }
        public string? ConfirmNote { get; set; }

        // ---- ACC-UI-1 (D-204 g, h, i)
        /// <summary>Một trục: pending (chờ đối soát) · ready (sẵn sàng gửi) · sent (chờ khách) · disputed (phản hồi lệch) · confirmed (đã xác nhận / đã lập phiếu bán) · none (không phát sinh).</summary>
        public string Stage { get; set; } = "none";
        public string? StageName { get; set; }
        /// <summary>Kênh gửi / xác nhận gần nhất (EMAIL · ZALO · PAPER · PHONE · HAND).</summary>
        public string? Channel { get; set; }
        public string? ChannelName { get; set; }
        public DateTime? SentAt { get; set; }
        /// <summary>Số ngày đã chờ khách kể từ lần gửi gần nhất (Stage sent).</summary>
        public int? DaysWaiting { get; set; }
        public DateTime? LastReminderAt { get; set; }
        /// <summary>KD phụ trách (Customer.UserAssignId).</summary>
        public Guid? SalesUserId { get; set; }
        public string? SalesName { get; set; }
        /// <summary>Email kế toán khách: người liên hệ có chức vụ "Kế toán" (tạm – GAP-BK-EMAIL), không có thì email chung của khách.</summary>
        public string? AccountingEmail { get; set; }
    }

    public class BillingPendingOrderGroupModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public List<BillingPendingOrderModel> ListOrder { get; set; } = [];
    }

    /// <summary>Xuất lô: Excel = 1 tệp nhiều sheet (+ Tổng hợp); PDF = 1 tệp nén, mỗi khách 1 PDF.</summary>
    /// <summary>ACC-3 (D-131 f): ghi nhận khách đã xác nhận / phản hồi lệch bảng kê tháng.</summary>
    public class BillingConfirmRequest
    {
        public DateTime? Month { get; set; }
        public List<Guid> ListCustomerId { get; set; } = [];
        public string? Note { get; set; }
        /// <summary>ACC-UI-1 (D-204 h): kênh EMAIL · ZALO · PAPER · PHONE · HAND (gửi tay).</summary>
        public string? Channel { get; set; }
    }

    public class BillingBatchRequest
    {
        public DateTime? Month { get; set; }
        public List<Guid> ListCustomerId { get; set; } = [];
        /// <summary>xlsx / pdf.</summary>
        public string? Format { get; set; }
    }

    public class BillingExportLogModel
    {
        public DateTime At { get; set; }
        public string? ByName { get; set; }
        public string? CustomerName { get; set; }
        public string? Action { get; set; }
        public string? Detail { get; set; }
    }
}

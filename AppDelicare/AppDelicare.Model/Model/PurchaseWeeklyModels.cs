namespace AppDelicare.Model.Model
{
    /// <summary>
    /// SCB-3.2 (D-161 f, M5): tab "Đơn tuần" của Kế hoạch mua – tuần giao (Thứ 2 → Chủ nhật), theo NCC × ngày giao.
    /// Chưa chốt = số xem trước (tính như job chốt); đã chốt = dòng các đơn mua ngày mang số đơn tuần (WEEKLY).
    /// </summary>
    public class PurchaseWeeklyOrderModel
    {
        public bool Enabled { get; set; }
        public DateTime WeekStart { get; set; }
        public DateTime WeekEnd { get; set; }
        public List<DateTime> ListDay { get; set; } = [];
        /// <summary>DT-YYMMDD-NNN – null khi chưa chốt.</summary>
        public string? WeeklyOrderNo { get; set; }
        public bool Locked { get; set; }
        public DateTime? LockedAt { get; set; }
        /// <summary>Giờ chốt đơn tuần (Purchase:WeeklyCutoff – mặc định 17:00 Thứ 7 trước tuần giao).</summary>
        public DateTime? CutoffAt { get; set; }
        /// <summary>SCB-3.3b: thực đơn tuần giao đã khóa chưa (Menu:WeeklyLockEnabled tắt → null = không áp dụng).</summary>
        public bool? MenuLocked { get; set; }
        public DateTime? MenuLockAt { get; set; }
        /// <summary>Suất / ngày bình quân của tuần (đơn chốt + đăng ký + dự báo – cùng nguồn kế hoạch mua).</summary>
        public decimal AvgPortionsPerDay { get; set; }
        public decimal TotalAmount { get; set; }
        /// <summary>Đơn mua WEEKLY Đã duyệt chưa gửi NCC.</summary>
        public int ToSendCount { get; set; }
        /// <summary>Đơn mua WEEKLY Nháp / chờ duyệt.</summary>
        public int PendingCount { get; set; }
        public int SentCount { get; set; }
        /// <summary>SCB-3.3: kỳ báo giá tháng của tuần đã chốt chưa (chốt khi mọi tháng chạm tuần đã chốt).</summary>
        public bool QuoteLocked { get; set; }
        public string? QuoteMonthLabel { get; set; }
        public List<PurchaseWeeklySupplierModel> ListSupplier { get; set; } = [];
        public List<PurchaseWeeklyAdhocModel> ListAdhoc { get; set; } = [];
        /// <summary>SCB-3.3b (D-162 i): khách có suất trong tuần + điều chỉnh % dự kiến đang áp (chỉ tác động phần dự báo).</summary>
        public List<PurchaseWeeklyAdjustModel> ListAdjust { get; set; } = [];
        public List<string> ListWarning { get; set; } = [];
    }

    public class PurchaseWeeklyAdjustModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerName { get; set; }
        /// <summary>Tổng suất tuần (đơn / đăng ký + dự báo đã điều chỉnh).</summary>
        public decimal Portions { get; set; }
        /// <summary>Phần suất tuần lấy từ dự báo (chịu điều chỉnh %).</summary>
        public decimal ForecastPortions { get; set; }
        public decimal Pct { get; set; }
        public string? Reason { get; set; }
        public string? ByName { get; set; }
        public DateTime? At { get; set; }
    }

    public class PurchaseWeeklySupplierModel
    {
        public Guid? SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public decimal TotalAmount { get; set; }
        public List<PurchaseWeeklyPoModel> ListPurchaseOrder { get; set; } = [];
        public List<PurchaseWeeklyLineModel> ListLine { get; set; } = [];
    }

    public class PurchaseWeeklyPoModel
    {
        public Guid Id { get; set; }
        public string? PurchaseOrderNumber { get; set; }
        public DateTime? DeliveryDate { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class PurchaseWeeklyLineModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        /// <summary>Tồn dùng được hôm nay (Kho + kho bảo quản, quy về đơn vị của dòng).</summary>
        public decimal? Stock { get; set; }
        public decimal? UnitPrice { get; set; }
        /// <summary>Số lượng theo ngày – cùng thứ tự <see cref="PurchaseWeeklyOrderModel.ListDay"/>.</summary>
        public List<decimal> ListQuantity { get; set; } = [];
        public decimal Total { get; set; }
        public decimal Amount { get; set; }
        /// <summary>"Cách ra số" – nhu cầu thô (đã gồm hao hụt đo), trừ tồn / hàng sắp về → số đặt.</summary>
        public string? Explain { get; set; }
    }

    /// <summary>Đơn phát sinh (ADHOC) trong tuần – lý do (khách / suất tăng giảm) ghi trên đơn.</summary>
    public class PurchaseWeeklyAdhocModel
    {
        public Guid PurchaseOrderId { get; set; }
        public string? PurchaseOrderNumber { get; set; }
        public string? SupplierName { get; set; }
        public DateTime? DeliveryDate { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public decimal TotalAmount { get; set; }
        public string? Reason { get; set; }
        public string? LineSummary { get; set; }
        /// <summary>true = đề xuất giảm dòng đơn tuần đã gửi (không phải đơn mới).</summary>
        public bool IsDecrease { get; set; }
    }

    public class PurchaseWeeklyLockResultModel
    {
        public string? WeeklyOrderNo { get; set; }
        public DateTime WeekStart { get; set; }
        public int PurchaseOrders { get; set; }
        public int Suppliers { get; set; }
        public decimal TotalAmount { get; set; }
        public PurchasePlanRunResultModel? Run { get; set; }
        public List<string> ListWarning { get; set; } = [];
    }
}

namespace AppDelicare.Model.Request.Custom
{
    public class PurchaseWeeklyOrderRequest
    {
        /// <summary>Ngày bất kỳ trong tuần giao (trống = tuần sau).</summary>
        public DateTime? WeekStart { get; set; }
        public Guid? OrganizationUnitId { get; set; }
    }

    /// <summary>SCB-3.3b (D-162 i): điều chỉnh % dự kiến của khách cho tuần (± %, 0 = bỏ), lý do bắt buộc.</summary>
    public class PurchaseWeeklyAdjustRequest
    {
        public DateTime WeekStart { get; set; }
        public Guid CustomerId { get; set; }
        public decimal Pct { get; set; }
        [System.ComponentModel.DataAnnotations.MaxLength(500)]
        public string? Reason { get; set; }
    }

    /// <summary>Ghi đã gửi NCC cho các đơn tuần Đã duyệt (Mua hàng gửi Excel / tin cho NCC rồi ghi một lần – D-85 làm hàng loạt).</summary>
    public class PurchaseWeeklyMarkSentRequest
    {
        public DateTime WeekStart { get; set; }
        /// <summary>Trống = mọi NCC của đơn tuần.</summary>
        public Guid? SupplierId { get; set; }
        public string? Channel { get; set; }
        public string? Note { get; set; }
    }
}

namespace AppDelicare.Model.Model
{
    /// <summary>SCB-3.3 (D-161 g): kỳ báo giá tháng trên Bảng giá NCC – giá hiệu lực ngày 1 của tháng so ngày 1 tháng trước, trạng thái chốt.</summary>
    public class SupplierQuoteMonthModel
    {
        public DateTime Month { get; set; }
        public string? Label { get; set; }
        public bool Locked { get; set; }
        public DateTime? LockedAt { get; set; }
        public string? LockedByName { get; set; }
        public string? LockNote { get; set; }
        /// <summary>Ngày nhắc NCC / Thu mua gửi báo giá tháng sau (Purchase:MonthlyQuoteReminderDay).</summary>
        public int ReminderDay { get; set; }
        public int Total { get; set; }
        public int Up { get; set; }
        public int Down { get; set; }
        public int Same { get; set; }
        /// <summary>Cặp NCC × nguyên liệu có giá tháng trước mà tháng này chưa có giá.</summary>
        public int Missing { get; set; }
        public int New { get; set; }
        public List<SupplierQuoteMonthRowModel> ListRow { get; set; } = [];
    }

    public class SupplierQuoteMonthRowModel
    {
        public Guid SupplierId { get; set; }
        public string? SupplierName { get; set; }
        public Guid IngredientId { get; set; }
        public string? IngredientName { get; set; }
        public string? UnitName { get; set; }
        public decimal? PrevPrice { get; set; }
        public decimal? Price { get; set; }
        public decimal? ChangePct { get; set; }
        /// <summary>UP / DOWN / SAME / NEW / MISSING.</summary>
        public string? Change { get; set; }
        public DateTime? EffectiveFrom { get; set; }
    }

    public class SupplierQuoteMonthRequest
    {
        /// <summary>Ngày bất kỳ trong tháng (trống = tháng sau).</summary>
        public DateTime? Month { get; set; }
        public Guid? SupplierId { get; set; }
        [System.ComponentModel.DataAnnotations.MaxLength(500)]
        public string? Note { get; set; }
    }
}

namespace AppDelicare.Model.Model
{
    /// <summary>
    /// ORD-OPT-1.4 (D-74 g): lưới đăng ký suất tuần của 1 điểm giao – hàng = (suất hợp đồng / loại suất, ca, lựa chọn), cột = 7 ngày ăn (T2 … CN).
    /// Mỗi ngày = 1 đơn (khách, điểm giao, ngày ăn).
    /// </summary>
    public class OrderWeekModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public Guid DeliveryLocationId { get; set; }
        public string? LocationCode { get; set; }
        public string? LocationName { get; set; }
        /// <summary>Thứ Hai của tuần.</summary>
        public DateTime WeekStart { get; set; }
        public DateTime WeekEnd { get; set; }
        public string? ContractNumber { get; set; }
        /// <summary>Hạn gửi phiếu = giờ chốt của ngày đầu tuần (20:00 Chủ nhật trước).</summary>
        public DateTime Deadline { get; set; }
        public List<OrderWeekDayModel> ListDay { get; set; } = [];
        /// <summary>KD-1.4 (D-165 i): mốc chốt lịch tuần + đã qua mốc (chỉ nhãn).</summary>
        public DateTime? WeekLockAt { get; set; }
        public bool WeekLocked { get; set; }
        public List<OrderWeekRowModel> ListRow { get; set; } = [];
        /// <summary>Giá theo loại suất (giá ngày đầu tiên có hợp đồng).</summary>
        public List<OrderWeekPriceModel> ListPrice { get; set; } = [];
        public List<string> ListWarning { get; set; } = [];
        /// <summary>TDM-4 (D-224 g): "Tối T5 25/12" – bữa chưa có món (cảnh báo đỏ, vẫn nhập được).</summary>
        public List<string> ListNoDish { get; set; } = [];
        /// <summary>MENU-SET-3 (D-207 f): tối đa số menu / bữa của 1 điểm giao (<c>BusinessRules:Menu:MaxSetsPerMeal</c>) và FC mục tiêu (%) để báo theo giá khách.</summary>
        public int MaxSetsPerMeal { get; set; }
        public decimal FcTargetPct { get; set; }
        /// <summary>NLC-4 (D-229 g, i): thực đơn tuần nhiều lựa chọn – hàng mặc định = Menu chính / Lựa chọn 1; tối đa 5 menu / bữa / điểm giao.</summary>
        public bool LcWeek { get; set; }
    }

    public class OrderWeekDayModel
    {
        public DateTime MealDate { get; set; }
        /// <summary>1 = Thứ 2 … 7 = Chủ nhật.</summary>
        public int DayOfWeek { get; set; }
        public Guid? OrderId { get; set; }
        public string? OrderNumber { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        /// <summary>Đã quá giờ chốt / đơn đã chốt trở đi / đang chờ duyệt / không có hợp đồng → không sửa ở màn tuần.</summary>
        public bool Locked { get; set; }
        public string? LockReason { get; set; }
        public DateTime CutoffAt { get; set; }
        public decimal TotalQuantity { get; set; }
        public decimal TotalAmount { get; set; }
        /// <summary>KD-1.4 (D-165 ②): yêu cầu sửa sau chốt đang chờ duyệt của ngày.</summary>
        public decimal? PendingQuantity { get; set; }
        public DateTime? PendingDueAt { get; set; }
        public string? PendingRequestNo { get; set; }
        /// <summary>DKT-3.1b (D-211 o): Σ suất đơn phát sinh của ngày – lưới tuần chỉ đọc / ghi đơn tuần.</summary>
        public decimal? ExtraQuantity { get; set; }
    }

    public class OrderWeekRowModel
    {
        public Guid ContractMealId { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public Guid? ShiftId { get; set; }
        public string? ShiftName { get; set; }
        /// <summary>Số lựa chọn; null = dòng không theo lựa chọn (thực đơn chưa có / dòng đơn cũ).</summary>
        public int? MenuOptionNo { get; set; }
        /// <summary>MENU-SET-3: hàng Mặc định (LC1 / không theo lựa chọn); còn lại = menu thêm theo khách (chỉ ngày điểm có suất).</summary>
        public bool IsDefault { get; set; }
        /// <summary>7 ô theo thứ tự ngày.</summary>
        public List<OrderWeekCellModel> ListCell { get; set; } = [];
    }

    public class OrderWeekCellModel
    {
        public DateTime MealDate { get; set; }
        /// <summary>Lựa chọn có trong thực đơn áp dụng ngày đó (hoặc đã có dòng đơn) → nhập được.</summary>
        public bool Available { get; set; }
        public bool Locked { get; set; }
        public string? DishText { get; set; }
        public string? MenuCode { get; set; }
        /// <summary>LOCATION / CUSTOMER / COMMON (thực đơn chung).</summary>
        public string? MenuLevel { get; set; }
        public decimal Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public Guid? OrderLineId { get; set; }
        /// <summary>UI-6.6: trung bình suất đặt cùng thứ 4 tuần gần nhất (tuần có đơn) cho cùng buổi + lựa chọn – để cảnh báo ⚠ lệch &gt; 30 %; null = chưa có lịch sử.</summary>
        public decimal? Average4Weeks { get; set; }
        /// <summary>MENU-SET-3: menu của ô (MenuLine.SourceMenuId), giá NL / suất, FC theo giá suất của khách (vượt mục tiêu → chỉ báo).</summary>
        public Guid? SetId { get; set; }
        public string? SetCode { get; set; }
        public string? SetName { get; set; }
        /// <summary>NLC-4: ô thuộc lựa chọn 1 – 5 của tuần nhiều lựa chọn (không phải menu riêng của khách – không chép ở "Lấy menu riêng tuần trước").</summary>
        public bool IsWeekOption { get; set; }
        /// <summary>NLC-5 (D-229 m): Chép số tuần gần nhất – ô lấy từ tuần cũ hơn các ô còn lại: ngày nguồn (hiện chữ nhỏ).</summary>
        public DateTime? CopySourceDate { get; set; }
        public decimal? SetCost { get; set; }
        public decimal? FcPct { get; set; }
        public bool FcOver { get; set; }
        /// <summary>TDM-4 (D-224 g): bữa Không phục vụ của thực đơn tuần → khóa nhập; bữa chưa có món → cảnh báo đỏ (vẫn nhập được).</summary>
        public bool NoServe { get; set; }
        public bool NoDish { get; set; }
    }

    public class OrderWeekPriceModel
    {
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public decimal? UnitPrice { get; set; }
    }

    /// <summary>ORD-OPT-1.4: kết quả lưu / xác nhận tuần – từng ngày.</summary>
    public class OrderWeekSaveModel
    {
        public int Created { get; set; }
        public int Updated { get; set; }
        public int Confirmed { get; set; }
        public int Skipped { get; set; }
        public List<OrderWeekSaveDayModel> ListDay { get; set; } = [];
        public List<string> ListWarning { get; set; } = [];
        public OrderWeekModel? Week { get; set; }
        /// <summary>YCD-1: số ô đã gửi chờ Tổng giám đốc duyệt (đơn chưa đổi) · mã lần gửi.</summary>
        public int PendingCount { get; set; }
        public Guid? SubmissionId { get; set; }
    }

    public class OrderWeekSaveDayModel
    {
        public DateTime MealDate { get; set; }
        public Guid? OrderId { get; set; }
        public string? OrderNumber { get; set; }
        /// <summary>CREATED / UPDATED / UNCHANGED / SKIPPED / ERROR / APPROVAL / EMPTY.</summary>
        public string? Action { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        public string? Message { get; set; }
    }

    /// <summary>ORD-OPT-1.5: phiếu đăng ký đọc từ Excel (chưa lưu) – ô đọc được + dòng lỗi.</summary>
    public class OrderWeekSlipModel
    {
        public Guid CustomerId { get; set; }
        public Guid DeliveryLocationId { get; set; }
        public DateTime WeekStart { get; set; }
        public List<OrderWeekSlipCellModel> ListCell { get; set; } = [];
        public List<string> ListError { get; set; } = [];
        /// <summary>D-232 (i): bữa có tổng khác số đang lưu – "T2 11/01 Sáng: tổng 300 → 350 suất".</summary>
        public List<string> ListChange { get; set; } = [];
    }

    public class OrderWeekSlipCellModel
    {
        public DateTime MealDate { get; set; }
        public Guid ContractMealId { get; set; }
        public Guid? ShiftId { get; set; }
        public int? MenuOptionNo { get; set; }
        public decimal Quantity { get; set; }
    }

    /// <summary>TDM-7 (D-224 o): một menu riêng (menu thêm) của điểm giao ở tuần trước – chép được hay không + lý do.</summary>
    public class OrderWeekCopySetItemModel
    {
        public DateTime MealDate { get; set; }
        public string? DayName { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public string? ShiftName { get; set; }
        public Guid SetId { get; set; }
        public string? SetName { get; set; }
        public decimal Quantity { get; set; }
        public bool CanCopy { get; set; }
        /// <summary>Chép được: ghi chú (vd lấy luôn số suất tuần trước); không chép được: lý do.</summary>
        public string? Reason { get; set; }
        public bool Copied { get; set; }
        public Guid ContractMealId { get; set; }
        public Guid? ShiftId { get; set; }
    }

    public class OrderWeekCopySetModel
    {
        public DateTime WeekStart { get; set; }
        public DateTime PreviousWeekStart { get; set; }
        public int CanCopyCount { get; set; }
        public int CopiedCount { get; set; }
        /// <summary>YCD-1 (D-230 l): số menu đã thành yêu cầu chờ Tổng giám đốc duyệt.</summary>
        public int PendingCount { get; set; }
        public List<OrderWeekCopySetItemModel> ListItem { get; set; } = [];
    }
}

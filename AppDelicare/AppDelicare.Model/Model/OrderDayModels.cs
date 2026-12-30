namespace AppDelicare.Model.Model
{
    /// <summary>UI-6.15 (D-96): màn "Đơn hàng theo ngày" – <c>Order/GetDay</c>.</summary>
    public class OrderDayRequest
    {
        /// <summary>Ngày ăn (mặc định ngày mai).</summary>
        public DateTime? MealDate { get; set; }
        public Guid? BranchId { get; set; }
    }

    public class OrderDayModel
    {
        public DateTime MealDate { get; set; }
        public DateTime WeekStart { get; set; }
        public DateTime CutoffAt { get; set; }
        /// <summary>OPEN (chưa chốt) · LOCKED (đã chốt) · DELIVERED (đã giao xong).</summary>
        /// <summary>OPEN · LOCKED (mọi đơn đã chốt) · OVERDUE (quá giờ chốt, còn đơn chưa chốt – FIX-E2E-1.1) · DELIVERED.</summary>
        public string DayState { get; set; } = "OPEN";
        /// <summary>FIX-E2E-1.1: số đơn còn hiệu lực chưa ở trạng thái Đã chốt trở đi.</summary>
        public int UnlockedCount { get; set; }
        public bool ReminderSent { get; set; }
        public int PointCount { get; set; }
        public int PointsWithOrder { get; set; }
        public int CustomerCount { get; set; }
        public decimal TotalQuantity { get; set; }
        public decimal? ForecastTotal { get; set; }
        public decimal? ForecastDeviationPct { get; set; }
        public int AttentionCount { get; set; }
        public int ExtraCount { get; set; }
        public int CancelledCount { get; set; }
        public decimal TotalAmount { get; set; }
        /// <summary>DNG-1.1 (D-170 a, c): đường đổi số của ngày theo hàm mốc KD-1.1 – FREE (trước giờ chốt, lưu ngay) · AFTER_CUTOFF (đến 23:59:59 D-1, lý do + duyệt) · CLOSED (từ 00:00 ngày ăn).</summary>
        public string ChangeWindow { get; set; } = "FREE";
        /// <summary>DNG-1.1: hết đường sửa (00:00 ngày ăn) – đếm ngược sau giờ chốt.</summary>
        public DateTime ClosedAt { get; set; }
        /// <summary>DNG-1.1 (D-170 e): tổng suất đơn tuần (không tính phát sinh) cùng thứ tuần trước của các điểm đang hiện + % lệch của đơn tuần ngày này so với nó.</summary>
        public decimal? LastWeekTotal { get; set; }
        public decimal? LastWeekDeviationPct { get; set; }
        /// <summary>DHN-1 (D-233 b): giờ máy chủ lúc trả lời – đồng hồ giờ chốt trên màn đếm theo giờ này, không theo giờ máy người dùng.</summary>
        public DateTime Now { get; set; }
        /// <summary>DHN-1 (D-233 e): tuần chứa ngày đã qua mốc chốt tuần → gõ số ở màn Ngày; chưa qua → chỉ xem, sửa ở Kế hoạch tuần.</summary>
        public bool WeekLocked { get; set; }
        public DateTime? WeekLockAt { get; set; }
        /// <summary>DHN-1 (D-233 b): 7 ngày của tuần – tổng suất (mọi đơn chưa hủy), ngày Không phục vụ.</summary>
        public List<OrderDayWeekDayModel> ListWeekDay { get; set; } = [];
        /// <summary>Buổi có trong hợp đồng hiệu lực của ngày (SANG / TRUA / TOI / DEM) – cột của bảng.</summary>
        public List<string> ListMealType { get; set; } = [];
        public Dictionary<string, decimal> MealTotal { get; set; } = [];
        public List<OrderDayCustomerModel> ListCustomer { get; set; } = [];
    }

    public class OrderDayWeekDayModel
    {
        public DateTime Date { get; set; }
        public decimal Quantity { get; set; }
        /// <summary>Bếp không phục vụ bữa nào trong ngày.</summary>
        public bool NoServe { get; set; }
    }

    public class OrderDayCustomerModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerCode { get; set; }
        public string? CustomerName { get; set; }
        /// <summary>KD-1.0 (D-165 b): NV kinh doanh phụ trách (Customer.UserAssignId = User.Id) – nguồn việc lọc "khách của tôi".</summary>
        public Guid? UserAssignId { get; set; }
        public int PointCount { get; set; }
        public int AttentionCount { get; set; }
        public decimal Total { get; set; }
        public Dictionary<string, decimal> MealTotal { get; set; } = [];
        public List<OrderDayRowModel> ListRow { get; set; } = [];
    }

    public class OrderDayRowModel
    {
        public Guid DeliveryLocationId { get; set; }
        public string? LocationCode { get; set; }
        public string? LocationName { get; set; }
        public Guid? OrderId { get; set; }
        public string? OrderNumber { get; set; }
        /// <summary>WEEK (từ đăng ký suất tuần) · EXTRA (đơn phát sinh) · null (điểm chưa có đơn).</summary>
        public string? Source { get; set; }
        public string? ExtraReason { get; set; }
        public string? Status { get; set; }
        public string? StatusName { get; set; }
        /// <summary>0 = chưa xác nhận (Nháp / Đã gửi) · 1 Đã xác nhận · 2 Đã chốt · 3 Đang nấu · 4 Đã giao · 5 Đã đối soát · -1 Đã hủy.</summary>
        public int Progress { get; set; }
        public decimal Total { get; set; }
        public decimal? Forecast { get; set; }
        /// <summary>DNG-1.1 (D-170 e, D-169): điểm chưa có đơn – số gợi ý tuần gần nhất (dự báo đã công bố của ngày) + trạng thái từ màn tuần: UNSENT (Chưa gửi khách) · WAIT (Chờ khách) · NEW (Chưa có số).</summary>
        public decimal? Suggestion { get; set; }
        public string? WeekState { get; set; }
        public string? WeekStateText { get; set; }
        /// <summary>DNG-1.1: số đơn tuần cùng thứ tuần trước của điểm (so sánh "so tuần trước").</summary>
        public decimal? LastWeek { get; set; }
        public decimal Amount { get; set; }
        public List<OrderDayMealModel> ListMeal { get; set; } = [];
        public List<OrderDayAttentionModel> ListAttention { get; set; } = [];
        /// <summary>MENU-SET-3 (D-207 g): "Trưa: Gà nấu nấm 440 · Thịt luộc mắm tép 10" – cột Menu trong ngày; có menu thêm (lọc).</summary>
        public string? MenuText { get; set; }
        public bool HasExtra { get; set; }
        /// <summary>DHN-1 (D-233 d, e): gõ số ngay trong bảng được (đơn tuần đầu tiên của điểm, trước 20:00 hôm trước, tuần đã qua mốc chốt, không chờ duyệt).</summary>
        public bool Editable { get; set; }
        /// <summary>DHN-1: bữa có trong hợp đồng mà đơn chưa có suất (điểm chưa có đơn = mọi bữa) – ô nhập trống.</summary>
        public List<OrderDayMealModel> ListEmptyMeal { get; set; } = [];
        /// <summary>DHN-1 (D-233 i): số đang chờ duyệt – bữa, số đang lưu, số đề nghị.</summary>
        public List<OrderDayPendingModel> ListPending { get; set; } = [];
    }

    public class OrderDayPendingModel
    {
        public string MealType { get; set; } = string.Empty;
        public decimal OldQuantity { get; set; }
        public decimal NewQuantity { get; set; }
    }

    public class OrderDayMealModel
    {
        public string MealType { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        /// <summary>DHN-1: suất hợp đồng để lưu tại ô; null = bữa có nhiều suất hợp đồng (giá khác nhau) → sửa bằng khung Đổi số.</summary>
        public Guid? ContractMealId { get; set; }
        /// <summary>DHN-1: số của bữa này cùng thứ tuần trước (đơn tuần).</summary>
        public decimal? LastWeek { get; set; }
        /// <summary>DHN-1: số gợi ý của bữa (Kế hoạch tuần đang tính) khi điểm chưa có đơn.</summary>
        public decimal? Suggestion { get; set; }
        /// <summary>Chia theo lựa chọn (rê chuột).</summary>
        public List<OrderDayOptionModel> ListOption { get; set; } = [];
    }

    public class OrderDayOptionModel
    {
        public int OptionNo { get; set; }
        public decimal Quantity { get; set; }
        /// <summary>MENU-SET-3 (D-207 g): tên / mã menu của lựa chọn, mặc định (LC1) hay menu thêm, FC theo giá khách.</summary>
        public string? SetName { get; set; }
        public string? SetCode { get; set; }
        public bool IsDefault { get; set; }
        public decimal? FcPct { get; set; }
        public bool FcOver { get; set; }
        /// <summary>TDM-4 (D-224 g): món chính (cột Menu) + đủ món (bấm xem); bữa có suất mà chưa có món → NoDish (cảnh báo đỏ).</summary>
        public string? MainText { get; set; }
        public string? DishText { get; set; }
        public bool NoDish { get; set; }
        /// <summary>DHN-1 (D-233 h): khác thực đơn chính – cùng điều kiện phải duyệt đổi menu; lựa chọn 1 – 5 Sáng, Đêm của tuần không tính.</summary>
        public bool OtherMenu { get; set; }
        /// <summary>DHN-1 (D-233 c): tên một món chính, cùng cách chọn với Kế hoạch tuần.</summary>
        public string? MainName { get; set; }
        /// <summary>"Menu chính", "Lựa chọn 2"… (rê chuột).</summary>
        public string? OptionName { get; set; }
    }

    public class OrderDayAttentionModel
    {
        /// <summary>NO_NUMBER · UNCONFIRMED · DEVIATION · PENDING_APPROVAL · EXTRA.</summary>
        public string Code { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        /// <summary>warn (cam – tính vào "cần xử lý") · info (xanh – không tính).</summary>
        public string Tone { get; set; } = "warn";
        /// <summary>INPUT (mở Đăng ký suất tuần) · CONFIRM · APPROVE · null.</summary>
        public string? Action { get; set; }
        public Guid? ApprovalRequestId { get; set; }
    }

    /// <summary>UI-6.15: "Thêm đơn phát sinh" – đơn ngoài đăng ký tuần (cho phép thêm vào điểm đã có đơn tuần).</summary>
    public class OrderExtraRequest
    {
        public Guid CustomerId { get; set; }
        public Guid DeliveryLocationId { get; set; }
        public DateTime MealDate { get; set; }
        /// <summary>EVENT (sự kiện / tiệc) · ADDON (khách đặt thêm) · COMPENSATION (đơn bù do phản ánh) · OTHER.</summary>
        public string? Reason { get; set; }
        public string? Note { get; set; }
        public List<AppDelicare.Model.Request.Custom.OrderCreateLineRequest> ListLine { get; set; } = [];
    }
}

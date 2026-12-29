namespace AppDelicare.Model.Model
{
    /// <summary>
    /// MKT-2 (D-227 a, b, d, e): đổi menu cho cả khách một lần – một bữa, một tuần; menu từng ngày; toàn bộ / một phần suất; chọn điểm giao; ghi đè điểm đã có menu riêng.
    /// Dùng chung cho Xem trước (không ghi) và Áp dụng.
    /// </summary>
    public class OrderMenuChangeRequest
    {
        public Guid CustomerId { get; set; }
        /// <summary>Ngày bất kỳ trong tuần (quy về thứ Hai).</summary>
        public DateTime WeekStart { get; set; }
        /// <summary>SANG / TRUA / TOI / DEM.</summary>
        public string? MealType { get; set; }
        /// <summary>Ngày đổi: <see cref="OrderMenuChangeDayRequest.SetId"/> = menu mới; <see cref="OrderMenuChangeDayRequest.ToDefault"/> = về menu mặc định. Ngày không có trong danh sách = giữ nguyên.</summary>
        public List<OrderMenuChangeDayRequest> ListDay { get; set; } = [];
        /// <summary>ALL = toàn bộ suất của bữa (mặc định) · PART = một phần, số từng điểm ở <see cref="ListPart"/>.</summary>
        public string? Mode { get; set; }
        public List<OrderMenuChangePartRequest> ListPart { get; set; } = [];
        /// <summary>Điểm giao áp dụng; rỗng = mọi điểm của khách.</summary>
        public List<Guid> ListLocationId { get; set; } = [];
        /// <summary>D-227 d: điểm đã có menu riêng giữ nguyên, trừ khi tích Ghi đè.</summary>
        public bool Overwrite { get; set; }
        /// <summary>YCD-1 (D-230 k): lý do bắt buộc khi có ô phải xin Tổng giám đốc duyệt (Trưa, Tối sang menu phụ; menu ngoài thực đơn).</summary>
        public string? Reason { get; set; }
    }

    public class OrderMenuChangeDayRequest
    {
        public DateTime MealDate { get; set; }
        public Guid? SetId { get; set; }
        public bool ToDefault { get; set; }
    }

    /// <summary>Số suất đổi (chế độ Một phần) của điểm giao: <see cref="MealDate"/> trống = mọi ngày.</summary>
    public class OrderMenuChangePartRequest
    {
        public Guid DeliveryLocationId { get; set; }
        public DateTime? MealDate { get; set; }
        public decimal Quantity { get; set; }
    }

    /// <summary>Kết quả Xem trước / Áp dụng: từng ô (điểm × ngày) kèm lý do bỏ qua; số ô đổi / bỏ qua; cảnh báo (FC, phiếu mua, khách đã xác nhận).</summary>
    public class OrderMenuChangeModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public DateTime WeekStart { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public string? Mode { get; set; }
        /// <summary>NLC-4 (D-229 h): thực đơn tuần nhiều lựa chọn – đầu danh sách menu là các lựa chọn của tuần (Menu phụ 1, 2 / Lựa chọn 2 – 5); "Về menu chính".</summary>
        public bool LcWeek { get; set; }
        public List<OrderMenuChangeDayModel> ListDay { get; set; } = [];
        public List<OrderMenuChangePointModel> ListPoint { get; set; } = [];
        public List<OrderMenuChangeCellModel> ListCell { get; set; } = [];
        public List<string> ListWarning { get; set; } = [];
        public int ChangeCount { get; set; }
        public int SkipCount { get; set; }
        public int PointCount { get; set; }
        public int DayCount { get; set; }
        public decimal Portions { get; set; }
        /// <summary>Áp dụng: mã lần đổi (để Hoàn tác), số ô đã đổi / lỗi.</summary>
        public Guid? BatchId { get; set; }
        public int AppliedCount { get; set; }
        public int FailedCount { get; set; }
        /// <summary>Hộp đổi menu (gọi không có ngày): menu chọn được (FC theo giá khách) + menu khách ăn tuần trước từng ngày (nút Lấy menu tuần trước).</summary>
        public List<MenuWeekSetOptionModel> ListSet { get; set; } = [];
        public List<OrderMenuChangeDayRequest> ListPrevious { get; set; } = [];
        /// <summary>YCD-1: số ô phải xin Tổng giám đốc duyệt (Xem trước) · số ô đã gửi chờ duyệt (Áp dụng) · mã lần gửi.</summary>
        public int NeedApprovalCount { get; set; }
        public int PendingCount { get; set; }
        public Guid? SubmissionId { get; set; }
    }

    public class OrderMenuChangeDayModel
    {
        public DateTime MealDate { get; set; }
        public string? DayName { get; set; }
        /// <summary>Menu mặc định của thực đơn tuần ngày đó.</summary>
        public Guid? DefaultSetId { get; set; }
        public string? DefaultSetName { get; set; }
        public string? DefaultDishText { get; set; }
        /// <summary>Menu đổi sang (null + <see cref="ToDefault"/> = về mặc định; null + !ToDefault = giữ nguyên).</summary>
        public Guid? SetId { get; set; }
        public string? SetName { get; set; }
        /// <summary>NLC-4: món của lựa chọn tuần đã chọn ở ngày đó.</summary>
        public string? SetDishText { get; set; }
        /// <summary>NLC-4: khóa các lựa chọn của tuần có ở ngày đó (ngoài menu chính) – ô chọn chỉ cho chọn các lựa chọn này.</summary>
        public List<Guid> ListWeekOptionKey { get; set; } = [];
        /// <summary>NLC-6 (D-229 h): điểm giao có suất bữa này ngày này – hộp đổi menu điền sẵn "các ngày có suất".</summary>
        public List<Guid> ListLocationWithQty { get; set; } = [];
        public bool ToDefault { get; set; }
        public decimal? FcPct { get; set; }
        /// <summary>Lý do cả ngày không đổi được (đã chốt, Không phục vụ, chưa có món…); null = đổi được.</summary>
        public string? Reason { get; set; }
    }

    public class OrderMenuChangePointModel
    {
        public Guid DeliveryLocationId { get; set; }
        public string? LocationCode { get; set; }
        public string? LocationName { get; set; }
        public bool Selected { get; set; }
        /// <summary>Có ô đã xác nhận (giữ trạng thái, tạo việc nhắc Kinh doanh).</summary>
        public bool Confirmed { get; set; }
        /// <summary>Đã có menu riêng ở bữa này trong tuần.</summary>
        public bool HasOwn { get; set; }
        /// <summary>Không đặt bữa này / khách mới chưa có số… (bỏ qua cả điểm).</summary>
        public string? Reason { get; set; }
        /// <summary>Số suất / ngày điển hình (ngày nhiều suất nhất) để hiện ở hộp đổi menu.</summary>
        public decimal TypicalQuantity { get; set; }
    }

    public class OrderMenuChangeCellModel
    {
        public Guid DeliveryLocationId { get; set; }
        public string? LocationName { get; set; }
        public DateTime MealDate { get; set; }
        public bool Ok { get; set; }
        public string? Reason { get; set; }
        /// <summary>Số suất đổi sang menu mới (về mặc định: số trả về mặc định).</summary>
        public decimal Quantity { get; set; }
        /// <summary>Tổng suất của bữa (không đổi).</summary>
        public decimal Total { get; set; }
        /// <summary>Lấy số gợi ý, lưu nháp (D-227 e).</summary>
        public bool FromSuggestion { get; set; }
        /// <summary>Áp dụng: đã ghi / lỗi khi ghi.</summary>
        public bool Applied { get; set; }
        public string? Error { get; set; }
        /// <summary>YCD-1: ô phải xin Tổng giám đốc duyệt (Xem trước) / đã gửi chờ duyệt (Áp dụng) – đơn chưa đổi.</summary>
        public bool NeedApproval { get; set; }
        public bool Pending { get; set; }
    }

    /// <summary>Lần đổi menu gần nhất còn hoàn tác được của (khách, tuần) – dải "Đã đổi menu n ô… Hoàn tác".</summary>
    public class OrderMenuChangeLastModel
    {
        public Guid BatchId { get; set; }
        public Guid CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public DateTime WeekStart { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public int CellCount { get; set; }
        public DateTime At { get; set; }
        public string? ByName { get; set; }
    }
}

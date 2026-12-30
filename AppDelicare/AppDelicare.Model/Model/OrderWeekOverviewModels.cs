namespace AppDelicare.Model.Model
{
    /// <summary>UI-6.6 (D-85): tổng quan đăng ký suất tuần – mọi khách có hợp đồng hiệu lực × điểm giao đang hoạt động × 7 ngày.</summary>
    public class OrderWeekOverviewRequest
    {
        /// <summary>Ngày bất kỳ trong tuần (trống = tuần sau). Máy chủ quy về thứ Hai.</summary>
        public DateTime? WeekStart { get; set; }
        public Guid? BranchId { get; set; }
    }

    public class OrderWeekOverviewModel
    {
        public DateTime WeekStart { get; set; }
        public List<DateTime> ListDate { get; set; } = [];
        /// <summary>Mã thực đơn chung đã công bố áp dụng trong tuần.</summary>
        public List<string> ListMenuCode { get; set; } = [];
        /// <summary>NLC-4 (D-229 h): thực đơn chung của tuần lập kiểu nhiều lựa chọn.</summary>
        public bool LcWeek { get; set; }
        public List<OrderWeekOverviewCustomerModel> ListCustomer { get; set; } = [];
        public List<decimal> ListTotal { get; set; } = [];
        public decimal TotalWeek { get; set; }
        public decimal TotalAmount { get; set; }
        public int PointCount { get; set; }
        /// <summary>Điểm có ít nhất 1 đơn (chưa hủy) trong tuần.</summary>
        public int RegisteredPoints { get; set; }
        /// <summary>Điểm chưa có đơn ngày nào (đích của bước "Gửi phiếu").</summary>
        public int UnregisteredPoints { get; set; }
        /// <summary>Điểm có đơn Nháp / Khách gửi chờ xác nhận còn sửa được (đích của bước "Xác nhận").</summary>
        public int PendingPoints { get; set; }
        /// <summary>(Σ suất đã đăng ký − Σ dự báo) / Σ dự báo × 100 trên các ô có cả hai; null = chưa đủ dữ liệu.</summary>
        public decimal? ForecastDeviationPct { get; set; }
        public DateTime NextCutoff { get; set; }
        /// <summary>KD-1.4 (D-165 i): mốc chốt lịch tuần (Thứ 6 20:00 tuần trước; null = không cấu hình) + đã qua mốc chưa. Chỉ nhãn – không khóa sửa.</summary>
        public DateTime? WeekLockAt { get; set; }
        public bool WeekLocked { get; set; }
        /// <summary>KHT-ALL U5 (D-228 d): công tắc Kế hoạch tuần bật và thực đơn tuần chưa được Tổng giám đốc duyệt công bố → lý do không gửi khách được (null = gửi được).</summary>
        public string? SendBlock { get; set; }
        /// <summary>DKT-1.4 (D-169 h): tiến độ 4 bước – tuần lấy số gợi ý (thứ Hai), điểm đã gửi / đã xác nhận / chờ khách / khách sửa / chưa gửi / chưa có số.</summary>
        public DateTime? SuggestFrom { get; set; }
        public int SentPoints { get; set; }
        public int ConfirmedPoints { get; set; }
        public int WaitPoints { get; set; }
        public int EditPoints { get; set; }
        public int UnsentPoints { get; set; }
        public int NewPoints { get; set; }
        /// <summary>DKT-2.2: các buổi có trong tuần (hợp đồng hiệu lực / dòng đơn) theo thứ tự SANG, TRUA, TOI, DEM – cho bộ lọc Buổi.</summary>
        public List<string> ListMealType { get; set; } = [];

        // DKT-3.1 (D-211): trạng thái tuần + Lập / Cập nhật / Chốt (dùng chung cho Order/GetWeeks).
        /// <summary>NEW = Chưa bắt đầu (chưa có đơn) · MAKING = Đang lập · CLOSED = Đã chốt (job chốt T6 20:00 đã chạy) · PAST = Đã qua (Chủ nhật của tuần đã qua).</summary>
        public string WeekState { get; set; } = "NEW";
        public string? WeekStateName { get; set; }
        public bool IsPast { get; set; }
        /// <summary>false = tuần đã qua – mọi lệnh ghi bị chặn.</summary>
        public bool Editable { get; set; } = true;
        public DateTime? CreatedAt { get; set; }
        public string? CreatedByName { get; set; }
        /// <summary>Đơn đầu tiên do hệ thống tạo (gợi ý / job).</summary>
        public bool CreatedBySystem { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedByName { get; set; }
        public int EditorCount { get; set; }
        public DateTime? ClosedAt { get; set; }
        /// <summary>Số điểm hệ thống tự xác nhận khi chốt (đọc từ nhật ký job ORDER_WEEK_CLOSED).</summary>
        public int? AutoConfirmed { get; set; }
        /// <summary>Tuần đã qua: Σ suất đã giao (biên bản giao nhận) – null nếu chưa có biên bản.</summary>
        public decimal? DeliveredTotal { get; set; }
        /// <summary>DKT-3.1b: thành tiền tuần (Σ số hiện × đơn giá bữa) + suất phát sinh.</summary>
        public decimal WeekAmount { get; set; }
        public decimal ExtraTotal { get; set; }
        /// <summary>KHT-FIX-3 (D-232 n): tổng suất đang hiện (số đơn; ô chưa có đơn lấy số gợi ý) = tổng của mọi bảng ở bước 2 và bước 4.</summary>
        public decimal ShownTotal { get; set; }
        /// <summary>Từng phần suất đang hiện – nguồn số bước 4 (chỉ dùng trong máy chủ).</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public List<OrderWeekPartModel> ListPart { get; set; } = [];
        /// <summary>D-232 (b, c): lựa chọn Sáng, Đêm của tuần với món từng ngày – khung chia suất và bảng Bếp nấu. Rỗng = tuần không phải kiểu nhiều lựa chọn.</summary>
        public List<OrderWeekMealOptionModel> ListMealOption { get; set; } = [];
    }

    public class OrderWeekOverviewCustomerModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerCode { get; set; }
        public string? CustomerName { get; set; }
        public List<decimal> ListTotal { get; set; } = [];
        public List<OrderWeekOverviewPointModel> ListPoint { get; set; } = [];
    }

    public class OrderWeekOverviewPointModel
    {
        public Guid DeliveryLocationId { get; set; }
        public string? LocationCode { get; set; }
        public string? LocationName { get; set; }
        public decimal TotalWeek { get; set; }
        /// <summary>NONE (chưa có đơn nào) / DRAFT / SUBMITTED / CONFIRMED / LOCKED / MIXED.</summary>
        public string Status { get; set; } = "NONE";
        public List<OrderWeekOverviewCellModel> ListCell { get; set; } = [];
        /// <summary>DKT-1.4 (D-169 g): CONFIRMED / EDIT / WAIT / UNSENT / NEW / NONE + chữ hiển thị, ai, kênh, giờ; lần gửi khách gần nhất.</summary>
        public string ConfirmState { get; set; } = "UNSENT";
        public string? ConfirmText { get; set; }
        public string? ConfirmBy { get; set; }
        public string? ConfirmChannel { get; set; }
        public DateTime? ConfirmAt { get; set; }
        public DateTime? SentAt { get; set; }
        public string? SentChannel { get; set; }
        public bool HasSuggestion { get; set; }
        /// <summary>MENU-SET-3 (D-207 e): số ô (ngày × bữa) có menu thêm, số ô vượt FC theo giá khách, tên menu thêm (rê chuột).</summary>
        public int ExtraSets { get; set; }
        public int FcOverCells { get; set; }
        public List<string> ListExtraText { get; set; } = [];
        /// <summary>DKT-3.1b (D-211 l): một hàng mỗi bữa trong hợp đồng (giá riêng) – sửa đúng ô bữa × ngày; tổng + thành tiền của điểm (Σ số hiện × đơn giá bữa).</summary>
        public List<OrderWeekMealRowModel> ListMealRow { get; set; } = [];
        public decimal Amount { get; set; }
        /// <summary>DKT-3.1b (D-211 o): Σ suất đơn phát sinh của tuần (không gộp vào số đăng ký).</summary>
        public decimal ExtraTotal { get; set; }
        /// <summary>DKT-3 (D-211 f): tuần đã qua – Σ suất đã giao của điểm (biên bản giao nhận); null = chưa có biên bản.</summary>
        public decimal? Delivered { get; set; }
    }

    public class OrderWeekMealRowModel
    {
        public Guid ContractMealId { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal Total { get; set; }
        public decimal Amount { get; set; }
        public List<OrderWeekMealCellModel> ListCell { get; set; } = [];
    }

    /// <summary>KHT-FIX-3: kết quả chép số tuần gần nhất – điểm giao đã ghi, số ngày, số suất, điểm không có ngày trống / không có tuần cũ.</summary>
    public class OrderWeekCopyResultModel
    {
        public int Points { get; set; }
        public int Days { get; set; }
        public decimal Portions { get; set; }
        public int Skipped { get; set; }
        public List<string> ListError { get; set; } = [];
    }

    public class OrderWeekOptionQtyModel
    {
        public int OptionNo { get; set; }
        public decimal Quantity { get; set; }
    }

    /// <summary>D-232 (b, c): một lựa chọn của bữa Sáng / Đêm trong tuần. OptionNo = 0: đồ uống cả ngày.</summary>
    public class OrderWeekMealOptionModel
    {
        public string MealType { get; set; } = "";
        public int OptionNo { get; set; }
        public string? Name { get; set; }
        /// <summary>7 ô: tên món (món chính · món kèm); null = lựa chọn chưa có món ngày đó.</summary>
        public List<string?> ListDish { get; set; } = [];
    }

    public class OrderWeekMealCellModel
    {
        public DateTime Date { get; set; }
        /// <summary>Số đơn của bữa (null = ngày chưa có đơn tuần).</summary>
        public decimal? Quantity { get; set; }
        public decimal? Forecast { get; set; }
        /// <summary>Khóa trên màn tuần: quá giờ chốt ngày, ngoài hợp đồng, đơn đã chốt / sản xuất, đang chờ duyệt sửa – sửa ở Đơn hàng theo ngày.</summary>
        public bool Locked { get; set; }
        public string? LockReason { get; set; }
        /// <summary>D-232 (b): số suất từng lựa chọn của ô (chỉ lựa chọn > 0).</summary>
        public List<OrderWeekOptionQtyModel> ListOption { get; set; } = [];
        /// <summary>MKT-3 (D-227): menu khác mặc định của bữa trong ô (tên + số suất) – hiện chữ cam dưới số suất.</summary>
        public List<OrderWeekCellSetModel> ListSet { get; set; } = [];
    }

    public class OrderWeekCellSetModel
    {
        public string? Name { get; set; }
        public string? DishText { get; set; }
        public decimal Quantity { get; set; }
    }

    /// <summary>Ô ngày: NONE / DRAFT / SUBMITTED (khách gửi – chờ xác nhận) / CONFIRMED / LOCKED (đã chốt trở đi) / NOCONTRACT.</summary>
    public class OrderWeekOverviewCellModel
    {
        public DateTime Date { get; set; }
        public string Status { get; set; } = "NONE";
        public decimal? Quantity { get; set; }
        public decimal? Amount { get; set; }
        public decimal? Forecast { get; set; }
        public Guid? OrderId { get; set; }
        public string? OrderNumber { get; set; }
        public bool AfterCutoff { get; set; }
        /// <summary>DKT-LATE-4: đã qua giờ chốt nhưng chưa tới 00:00 ngày ăn – còn thêm / sửa được nếu lãnh đạo duyệt.</summary>
        public bool LateOpen { get; set; }
        /// <summary>KD-1.4 (D-165 ②): yêu cầu sửa sau chốt đang chờ duyệt – số đề nghị, hạn duyệt, số yêu cầu.</summary>
        public decimal? PendingQuantity { get; set; }
        public DateTime? PendingDueAt { get; set; }
        public string? PendingRequestNo { get; set; }
        /// <summary>DKT-2.2: số đơn + số gợi ý theo buổi (dòng đơn / dự báo theo MealType) – để lọc Buổi.</summary>
        public List<OrderWeekMealQtyModel> ListMeal { get; set; } = [];
        /// <summary>DKT-3.1b (D-211 o): Σ suất đơn phát sinh của ngày (không sửa ở màn tuần).</summary>
        public decimal? ExtraQuantity { get; set; }
    }

    /// <summary>DKT-2.2: một buổi trong ô ngày – số đơn (null = chưa có đơn) và số gợi ý của buổi (null = không có).</summary>
    public class OrderWeekMealQtyModel
    {
        public string MealType { get; set; } = "";
        public decimal? Quantity { get; set; }
        public decimal? Forecast { get; set; }
    }

    /// <summary>UI-6.6: xác nhận nhiều điểm một lần – đơn Nháp / Đã gửi của tuần (chưa quá giờ chốt) → Đã xác nhận.</summary>
    /// <summary>DKT-1.2 (D-169 d): gửi khách bảng tuần (1 khách, một / nhiều điểm giao – trống = mọi điểm). Kênh: tự chọn ZALO khi khách đã liên kết, không thì EXCEL (phiếu) / PHONE / EMAIL.</summary>
    public class OrderWeekSendRequest
    {
        public DateTime? WeekStart { get; set; }
        public Guid CustomerId { get; set; }
        public List<Guid>? ListDeliveryLocationId { get; set; }
        public string? Channel { get; set; }
    }

    /// <summary>DKT-1.3: kết quả hệ thống tự xác nhận lúc chốt tuần – danh sách điểm theo KD phụ trách (Guid.Empty = khách chưa có NV phụ trách).</summary>
    public class OrderWeekAutoConfirmModel
    {
        public DateTime WeekStart { get; set; }
        public int Points { get; set; }
        public int Orders { get; set; }
        public Dictionary<Guid, List<string>> ByOwner { get; set; } = [];
    }

    public class OrderWeekSendResultModel
    {
        public DateTime WeekStart { get; set; }
        public string Channel { get; set; } = "EXCEL";
        public int Points { get; set; }
        public int Created { get; set; }
        public int Submitted { get; set; }
        public int ZaloMessages { get; set; }
        public List<string> ListPoint { get; set; } = [];
        public List<string> ListWarning { get; set; } = [];
        public List<string> ListError { get; set; } = [];
    }

    /// <summary>DKT-1.4: sửa tại ô – số tổng theo ngày của 1 điểm giao.</summary>
    public class OrderWeekTotalsRequest
    {
        public Guid CustomerId { get; set; }
        public Guid DeliveryLocationId { get; set; }
        public DateTime WeekStart { get; set; }
        public List<OrderWeekTotalDayRequest> ListDay { get; set; } = [];
    }

    public class OrderWeekTotalDayRequest
    {
        public DateTime MealDate { get; set; }
        public decimal Quantity { get; set; }
    }

    public class OrderWeekConfirmRequest
    {
        /// <summary>DKT-1.4: kênh khách báo khi KD xác nhận thay khách (PHONE / ZALO / EMAIL / EXCEL…) – ghi nhật ký tuần.</summary>
        public string? Channel { get; set; }
        public DateTime? WeekStart { get; set; }
        /// <summary>Trống = mọi điểm có đơn chờ xác nhận.</summary>
        public List<Guid> ListDeliveryLocationId { get; set; } = [];
        public Guid? BranchId { get; set; }
        /// <summary>DKT-LATE (anh báo 18/12 – khách đặt muộn sau chốt tuần): true = điểm Chưa gửi – ngày còn trống (chưa qua giờ chốt ngày) lấy số gợi ý rồi xác nhận luôn, không nhắn khách.</summary>
        public bool FillSuggestion { get; set; }
    }

    public class OrderWeekConfirmResultModel
    {
        public int Confirmed { get; set; }
        public int Points { get; set; }
        public int Failed { get; set; }
        /// <summary>DKT-LATE-4: số đơn ngày đã qua giờ chốt (trước 00:00) được tạo kèm yêu cầu lãnh đạo duyệt.</summary>
        public int ApprovalRequested { get; set; }
        public List<string> ListError { get; set; } = [];
        public List<string> ListWarning { get; set; } = [];
    }

    /// <summary>UI-6.6: kết quả một phiếu khi tải nhiều phiếu một lần.</summary>
    public class OrderWeekSlipFileResultModel
    {
        public string? FileName { get; set; }
        public bool Ok { get; set; }
        public Guid? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public Guid? DeliveryLocationId { get; set; }
        public string? LocationName { get; set; }
        public int Cells { get; set; }
        public int Created { get; set; }
        public int Updated { get; set; }
        public string? Message { get; set; }
        public List<string> ListError { get; set; } = [];
        public List<string> ListWarning { get; set; } = [];
    }

    public class OrderWeekSlipBatchResultModel
    {
        public int Files { get; set; }
        public int Saved { get; set; }
        public int Failed { get; set; }
        public List<OrderWeekSlipFileResultModel> ListFile { get; set; } = [];
    }
}

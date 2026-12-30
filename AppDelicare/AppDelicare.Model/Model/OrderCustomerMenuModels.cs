namespace AppDelicare.Model.Model
{
    /// <summary>
    /// YCD-2 (D-230 u, v; mockup dinh-luong-mon – "Khách hàng và món ăn"): bước 3 của Kế hoạch tuần – một bữa, khách × điểm giao × 7 ngày.
    /// Mỗi ô: số suất theo từng menu (mặc định / menu phụ / menu riêng), món + định lượng (chuẩn hoặc đã xin), FC. Nhãn chốt suất và nhãn yêu cầu riêng theo điểm.
    /// Chỉ đọc – đổi menu dùng Order/ApplyChangeMenu (Trưa, Tối thành yêu cầu chờ Tổng giám đốc), tăng định lượng dùng MealSpecialRequest/Submit.
    /// </summary>
    public class OrderCustomerMenuModel
    {
        public DateTime WeekStart { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        /// <summary>Các bữa của tuần (theo hợp đồng của mọi khách) – tab đầu bảng.</summary>
        public List<string> ListMealType { get; set; } = [];
        /// <summary>Sáng / Đêm: đổi lựa chọn 1 – 5 là dùng ngay (D-230 m). Trưa / Tối: đổi menu phải xin Tổng giám đốc.</summary>
        public bool Immediate { get; set; }
        public bool LcWeek { get; set; }
        public bool PortionOn { get; set; }
        public decimal FcWarnPct { get; set; }
        public List<DateTime> ListDate { get; set; } = [];
        public List<OrderCustomerMenuCustomerModel> ListCustomer { get; set; } = [];
        /// <summary>Số điểm có yêu cầu riêng (mọi tình trạng còn hiệu lực) / đang chờ Tổng giám đốc duyệt – chip lọc.</summary>
        public int RequestPoints { get; set; }
        public int PendingPoints { get; set; }
        public int PendingCount { get; set; }
        public int RequestCount { get; set; }
        public int FcOverCells { get; set; }
    }

    public class OrderCustomerMenuCustomerModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public List<decimal> ListTotal { get; set; } = [];
        public decimal Total { get; set; }
        /// <summary>Lựa chọn từng ngày của khách (menu chính, menu phụ của tuần, menu riêng) – ô chọn trong ô.</summary>
        public List<OrderCustomerMenuDayModel> ListDay { get; set; } = [];
        public List<OrderCustomerMenuPointModel> ListPoint { get; set; } = [];
    }

    public class OrderCustomerMenuDayModel
    {
        public DateTime Date { get; set; }
        /// <summary>Ngày không đổi được (đã qua, quá giờ chốt, ngoài hợp đồng, không phục vụ…).</summary>
        public string? Reason { get; set; }
        public decimal? UnitPrice { get; set; }
        public List<OrderCustomerMenuOptionModel> ListOption { get; set; } = [];
    }

    public class OrderCustomerMenuOptionModel
    {
        /// <summary>Khóa dùng cho Order/ApplyChangeMenu (ListDay.SetId); null = menu chính / mặc định.</summary>
        public Guid? SetId { get; set; }
        public int OptionNo { get; set; }
        public string? Name { get; set; }
        public bool IsDefault { get; set; }
        public bool IsWeekOption { get; set; }
        public decimal? FcPct { get; set; }
        public List<OrderCustomerMenuDishModel> ListDish { get; set; } = [];
    }

    public class OrderCustomerMenuDishModel
    {
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        public bool IsMain { get; set; }
        /// <summary>Định lượng chuẩn (bản công thức hiệu lực); null = món chưa khai.</summary>
        public decimal? Size { get; set; }
        public string? SizeText { get; set; }
        public bool ByPiece { get; set; }
    }

    public class OrderCustomerMenuPointModel
    {
        public Guid DeliveryLocationId { get; set; }
        public string? LocationName { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal TypicalQuantity { get; set; }
        public decimal Total { get; set; }
        /// <summary>D-230 v: "Khách đã chốt suất" / "Khách chưa chốt suất".</summary>
        public bool Confirmed { get; set; }
        /// <summary>Nhãn yêu cầu riêng của điểm (bữa đang xem): PENDING "Chờ TGĐ duyệt" · APPROVED "TGĐ đã duyệt" · REJECTED "TGĐ không duyệt"; null = không có.</summary>
        public string? RequestState { get; set; }
        public string? RequestStateName { get; set; }
        public string? DecisionNote { get; set; }
        /// <summary>Yêu cầu đang chờ duyệt của điểm (bữa đang xem) – nút Bỏ yêu cầu (MealSpecialRequest/Withdraw).</summary>
        public List<Guid> ListPendingId { get; set; } = [];
        public List<OrderCustomerMenuCellModel> ListCell { get; set; } = [];
    }

    public class OrderCustomerMenuCellModel
    {
        public DateTime Date { get; set; }
        public decimal Quantity { get; set; }
        public string? Reason { get; set; }
        /// <summary>Phần suất theo từng menu – phần đầu là menu đang ăn nhiều nhất.</summary>
        public List<OrderCustomerMenuPartModel> ListPart { get; set; } = [];
        /// <summary>Yêu cầu đổi menu đang chờ duyệt của ô (tên menu đích + số suất).</summary>
        public string? PendingMenu { get; set; }
        /// <summary>Số gợi ý đang hiện ở bước 2 khi ngày chưa có đơn (chưa lưu, chưa đổi menu được) – cộng vào tổng để ba bước cùng một số.</summary>
        public decimal Suggested { get; set; }
        /// <summary>FC đang tính của ô – gồm định lượng đã duyệt, cùng phép tính với bước 4 (D-232 n).</summary>
        public decimal? FcPct { get; set; }
        /// <summary>FC nếu yêu cầu đang chờ của ô được duyệt; null = không có yêu cầu chờ.</summary>
        public decimal? PendingFcPct { get; set; }
    }

    public class OrderCustomerMenuPartModel
    {
        public Guid? SetId { get; set; }
        public int OptionNo { get; set; }
        public string? Name { get; set; }
        public bool IsDefault { get; set; }
        public decimal Quantity { get; set; }
        public decimal? FcPct { get; set; }
        public List<OrderCustomerMenuPartDishModel> ListDish { get; set; } = [];
    }

    public class OrderCustomerMenuPartDishModel
    {
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        public string? SizeText { get; set; }
        /// <summary>Định lượng khác chuẩn đã được Tổng giám đốc duyệt.</summary>
        public bool Changed { get; set; }
        /// <summary>Định lượng đang xin, chờ duyệt.</summary>
        public string? PendingText { get; set; }
    }
}

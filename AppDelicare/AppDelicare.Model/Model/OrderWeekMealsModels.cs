namespace AppDelicare.Model.Model
{
    /// <summary>
    /// MKT-4 (D-227 k), DHN-1 (D-233 k, l, m): Đơn hàng theo ngày – bảng Tuần. Một lần gọi cho cả tuần. Lọc ở máy chủ: khách, bữa, tìm (khách / điểm giao), tình trạng. Chỉ xem, không có thành tiền.
    /// </summary>
    public class OrderWeekMealsRequest
    {
        public DateTime WeekStart { get; set; }
        public Guid? CustomerId { get; set; }
        public string? MealType { get; set; }
        public string? Search { get; set; }
        /// <summary>WAIT = Chưa xác nhận · NONE = Chưa có số · APPR = Chờ duyệt · OTHER = Khác thực đơn chính · EXTRA = Đơn phát sinh · trống = mọi suất.</summary>
        public string? Filter { get; set; }
        public Guid? BranchId { get; set; }
    }

    public class OrderWeekMealsModel
    {
        public DateTime WeekStart { get; set; }
        /// <summary>Giờ máy chủ – nhãn từng ngày (Đang mở, Chốt 20:00 tối nay, Đã khóa số, Đã giao).</summary>
        public DateTime Now { get; set; }
        public List<OrderWeekMealTypeModel> ListMealType { get; set; } = [];

        // Đầu màn – cả tuần, không theo bộ lọc
        /// <summary>D-233 (l): mọi đơn chưa hủy của tuần.</summary>
        public decimal WeekTotal { get; set; }
        /// <summary>Phần không nằm trong bảng bước 2 của Kế hoạch tuần – cùng hàm với bước 4 (D-232 n).</summary>
        public decimal OffPortions { get; set; }
        /// <summary>Số gợi ý của điểm chưa có đơn: đã nằm trong bước 2, bước 4 nhưng chưa có đơn. WeekTotal − OffPortions + SuggestedPortions = bước 2 = bước 4.</summary>
        public decimal SuggestedPortions { get; set; }
        public decimal PreviousWeekTotal { get; set; }
        public List<OrderWeekMealsDayModel> ListDay { get; set; } = [];
        /// <summary>Số điểm giao của từng mục lọc Tình trạng (cả tuần).</summary>
        public List<OrderWeekMealsFilterModel> ListFilter { get; set; } = [];

        // Bảng – theo bộ lọc
        public decimal TotalPortions { get; set; }
        /// <summary>Suất chưa có món: không vào tab Theo món.</summary>
        public decimal NoDishPortions { get; set; }
        public List<string> ListNoDish { get; set; } = [];
        /// <summary>Tổng từng bữa × 7 ngày, tách theo thực đơn / lựa chọn.</summary>
        public List<OrderWeekMealsMealModel> ListMeal { get; set; } = [];
        /// <summary>Tab Theo món: nhóm món × món × 7 ngày (cùng hàm món sau đổi của kế hoạch sản xuất).</summary>
        public List<OrderWeekMealsDishGroupModel> ListDishGroup { get; set; } = [];
        /// <summary>Tab Theo khách hàng: khách → điểm giao → bữa × 7 ngày.</summary>
        public List<OrderWeekMealsCustomerModel> ListCustomer { get; set; } = [];
    }

    public class OrderWeekMealTypeModel
    {
        public string Code { get; set; } = string.Empty;
        public string? Name { get; set; }
    }

    public class OrderWeekMealsFilterModel
    {
        public string Code { get; set; } = string.Empty;
        public string? Name { get; set; }
        public int PointCount { get; set; }
    }

    public class OrderWeekMealsDayModel
    {
        public DateTime Date { get; set; }
        public decimal Quantity { get; set; }
        public DateTime CutoffAt { get; set; }
        /// <summary>Bếp không phục vụ bữa nào trong ngày.</summary>
        public bool NoServe { get; set; }
        /// <summary>Mọi đơn của ngày đã giao.</summary>
        public bool Delivered { get; set; }
    }

    public class OrderWeekMealsMealModel
    {
        public string MealType { get; set; } = string.Empty;
        public string? MealName { get; set; }
        public decimal Total { get; set; }
        public List<OrderWeekMealsMealDayModel> ListDay { get; set; } = [];
    }

    public class OrderWeekMealsMealDayModel
    {
        public DateTime Date { get; set; }
        public decimal Total { get; set; }
        /// <summary>Suất của đơn phát sinh (đã gồm trong Total).</summary>
        public decimal ExtraOrder { get; set; }
        public bool NoServe { get; set; }
        /// <summary>Có suất nhưng thực đơn chưa có món (đỏ).</summary>
        public bool NoDish { get; set; }
        public decimal NoDishQuantity { get; set; }
        public List<OrderWeekMealsMenuModel> ListMenu { get; set; } = [];
    }

    public class OrderWeekMealsMenuModel
    {
        public int OptionNo { get; set; }
        /// <summary>"Menu chính", "Lựa chọn 2", tên menu riêng…</summary>
        public string? Name { get; set; }
        /// <summary>Tên một món chính, cùng cách chọn với Kế hoạch tuần.</summary>
        public string? MainName { get; set; }
        /// <summary>D-233 (h): khác thực đơn chính (Lựa chọn 1 – 5 Sáng, Đêm của tuần không tính).</summary>
        public bool OtherMenu { get; set; }
        public decimal Quantity { get; set; }
        /// <summary>Món sau đổi đã duyệt (thứ tự thực đơn).</summary>
        public List<string> ListDish { get; set; } = [];
    }

    public class OrderWeekMealsDishGroupModel
    {
        public string? Name { get; set; }
        public List<OrderWeekMealsDishModel> ListDish { get; set; } = [];
    }

    public class OrderWeekMealsDishModel
    {
        public Guid DishId { get; set; }
        public string? Name { get; set; }
        public List<decimal> ListQuantity { get; set; } = [];
        public decimal Total { get; set; }
    }

    public class OrderWeekMealsCustomerModel
    {
        public Guid CustomerId { get; set; }
        public string? Name { get; set; }
        public decimal Total { get; set; }
        public List<OrderWeekMealsSumCellModel> ListDay { get; set; } = [];
        public List<OrderWeekMealsPointModel> ListPoint { get; set; } = [];
    }

    /// <summary>Ô của dòng khách (kể cả khi đang gập): số + còn điểm chưa xác nhận / chưa có số / chờ duyệt.</summary>
    public class OrderWeekMealsSumCellModel
    {
        public decimal Quantity { get; set; }
        public bool Unconfirmed { get; set; }
        public bool NoNumber { get; set; }
        public bool Pending { get; set; }
    }

    public class OrderWeekMealsPointModel
    {
        public Guid DeliveryLocationId { get; set; }
        public string? Name { get; set; }
        public int UnconfirmedDays { get; set; }
        public decimal Total { get; set; }
        public List<OrderWeekMealsPointMealModel> ListMeal { get; set; } = [];
    }

    public class OrderWeekMealsPointMealModel
    {
        public string MealType { get; set; } = string.Empty;
        public string? MealName { get; set; }
        public decimal Total { get; set; }
        /// <summary>7 ô; null = không có suất.</summary>
        public List<OrderWeekMealsPointCellModel?> ListCell { get; set; } = [];
    }

    public class OrderWeekMealsPointCellModel
    {
        public decimal Quantity { get; set; }
        public decimal ExtraOrder { get; set; }
        public bool Unconfirmed { get; set; }
        /// <summary>Điểm chưa có đơn của ngày còn sửa được.</summary>
        public bool NoNumber { get; set; }
        /// <summary>Đang chờ duyệt; số đề nghị (null = yêu cầu không đổi số của bữa này).</summary>
        public bool Pending { get; set; }
        public decimal? PendingQuantity { get; set; }
        public bool NoDish { get; set; }
        /// <summary>Thứ tự trong ListMeal[bữa].ListDay[ngày].ListMenu + số suất.</summary>
        public List<OrderWeekMealsCellMenuModel> ListMenu { get; set; } = [];
    }

    public class OrderWeekMealsCellMenuModel
    {
        public int Index { get; set; }
        public decimal Quantity { get; set; }
    }
}

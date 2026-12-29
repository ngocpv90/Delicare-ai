namespace AppDelicare.Model.Model
{
    /// <summary>
    /// MKT-4 (D-227 k, l): Đơn hàng theo ngày – chế độ Tuần. Một lần gọi cho cả tuần (đọc theo ngày, không theo điểm giao).
    /// Lọc ở máy chủ: khách, bữa, tìm (khách / điểm giao), chỉ menu khác mặc định, gồm suất chưa xác nhận. Chỉ xem, không có thành tiền.
    /// </summary>
    public class OrderWeekMealsRequest
    {
        public DateTime WeekStart { get; set; }
        public Guid? CustomerId { get; set; }
        public string? MealType { get; set; }
        public string? Search { get; set; }
        /// <summary>Chỉ menu khác mặc định (lựa chọn khác lựa chọn nhỏ nhất của bữa).</summary>
        public bool OnlyExtra { get; set; }
        /// <summary>Gồm suất chưa xác nhận (Nháp, Khách đã gửi) – mặc định có; bỏ → từ Đã xác nhận trở đi.</summary>
        public bool WithUnconfirmed { get; set; } = true;
        public Guid? BranchId { get; set; }
    }

    public class OrderWeekMealsModel
    {
        public DateTime WeekStart { get; set; }
        public List<DateTime> ListDate { get; set; } = [];
        public List<OrderWeekMealTypeModel> ListMealType { get; set; } = [];
        public List<OrderWeekMealsCustomerOptionModel> ListCustomerOption { get; set; } = [];

        // 4 ô chỉ số
        public decimal TotalPortions { get; set; }
        /// <summary>Tổng suất tuần trước cùng phạm vi (null khi đang tìm / chỉ menu khác mặc định).</summary>
        public decimal? PreviousWeekTotal { get; set; }
        /// <summary>Từng ngày đã qua giờ chốt (dưới tên ngày: Đã chốt / Còn sửa được).</summary>
        public List<bool> ListDayLocked { get; set; } = [];
        public int CustomerCount { get; set; }
        public int PointCount { get; set; }
        public int NoDishMeals { get; set; }
        public decimal NoDishPortions { get; set; }
        public string? NoDishText { get; set; }
        public decimal UnconfirmedPortions { get; set; }
        public int UnconfirmedPoints { get; set; }
        public decimal ExtraOrderPortions { get; set; }

        /// <summary>Tab Bữa và món: bữa × 7 ngày.</summary>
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

    public class OrderWeekMealsCustomerOptionModel
    {
        public Guid CustomerId { get; set; }
        public string? Name { get; set; }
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
        public Guid? SetId { get; set; }
        /// <summary>Tên menu; tuần lập "Chọn từng món" không có tên menu → null (giao diện hiện danh sách món).</summary>
        public string? Name { get; set; }
        public bool IsDefault { get; set; }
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
        public List<decimal> ListQuantity { get; set; } = [];
        public decimal Total { get; set; }
        public List<OrderWeekMealsPointModel> ListPoint { get; set; } = [];
    }

    public class OrderWeekMealsPointModel
    {
        public Guid DeliveryLocationId { get; set; }
        public string? Name { get; set; }
        /// <summary>Còn suất chưa xác nhận (Nháp / Khách đã gửi) trong tuần.</summary>
        public bool Unconfirmed { get; set; }
        public decimal Total { get; set; }
        public List<OrderWeekMealsPointMealModel> ListMeal { get; set; } = [];
    }

    public class OrderWeekMealsPointMealModel
    {
        public string MealType { get; set; } = string.Empty;
        public string? MealName { get; set; }
        public decimal Total { get; set; }
        public List<OrderWeekMealsPointCellModel> ListCell { get; set; } = [];
    }

    public class OrderWeekMealsPointCellModel
    {
        public DateTime Date { get; set; }
        public decimal Quantity { get; set; }
        public decimal ExtraOrder { get; set; }
        public bool Unconfirmed { get; set; }
        public bool NoDish { get; set; }
        public List<OrderWeekMealsMenuModel> ListMenu { get; set; } = [];
    }
}

namespace AppDelicare.Model.Model
{
    /// <summary>KHT-FIX-3 (D-232 n): một phần suất đang hiện ở bước 2 (khách, điểm giao, ngày, bữa, lựa chọn) – nguồn số duy nhất của bước 4, danh sách tuần, xuất Excel, ảnh chụp khi trình.</summary>
    public class OrderWeekPartModel
    {
        public Guid CustomerId { get; set; }
        public Guid DeliveryLocationId { get; set; }
        /// <summary>0 = thứ Hai … 6 = Chủ nhật.</summary>
        public int Day { get; set; }
        public Guid ContractMealId { get; set; }
        public string MealType { get; set; } = "";
        public int? OptionNo { get; set; }
        public decimal Quantity { get; set; }
        public decimal Price { get; set; }
        public Guid? MenuId { get; set; }
        /// <summary>Số gợi ý (chưa có đơn) đang hiện ở bước 2.</summary>
        public bool Suggested { get; set; }
        public Guid? OrderId { get; set; }
    }

    /// <summary>Suất + tiền của một nhóm. Tiền = null khi người xem không có quyền hoặc thực đơn chưa công bố (D-228 l, D-232).</summary>
    public class WeekMoneyModel
    {
        public decimal Portions { get; set; }
        public decimal? Revenue { get; set; }
        public decimal? Cost { get; set; }
        public decimal? FcPct { get; set; }
        public decimal? Profit { get; set; }
        /// <summary>Suất chưa có món (không tính tiền).</summary>
        public decimal NoDish { get; set; }
        /// <summary>Số món chưa có giá trong nhóm (tiền nguyên liệu đang thấp hơn thật).</summary>
        public int MissingCost { get; set; }
    }

    public class WeekBoardDishModel
    {
        public Guid DishId { get; set; }
        public string? Name { get; set; }
        /// <summary>Giá thành 1 suất; null = chưa có giá (hoặc không có quyền xem tiền).</summary>
        public decimal? Cost { get; set; }
        public bool Missing { get; set; }
        /// <summary>"Cá trắm 120 g · Dầu ăn 5 g" – chỉ có ở WeekPlan/GetMenuCost.</summary>
        public string? PortionText { get; set; }
    }

    /// <summary>D-232 (m): hộp giá thành của một lựa chọn trong một ngày (Món · Định lượng một suất · Giá thành).</summary>
    public class WeekMenuCostModel
    {
        public string? Name { get; set; }
        public decimal? UnitCost { get; set; }
        public List<WeekBoardDishModel> ListDish { get; set; } = [];
    }

    public class WeekMenuCostRequest
    {
        /// <summary>Khóa của lựa chọn trong số liệu bước 4: "thực đơn|ngày (0–6)|bữa|số lựa chọn".</summary>
        [System.ComponentModel.DataAnnotations.Required]
        public string? Key { get; set; }
        public DateTime? WeekStart { get; set; }
    }

    /// <summary>Một lựa chọn / menu của một bữa trong một ngày (tab Theo menu, hộp chi tiết).</summary>
    public class WeekBoardMenuModel : WeekMoneyModel
    {
        public string Key { get; set; } = "";
        public int Day { get; set; }
        public string MealType { get; set; } = "";
        public string? MealName { get; set; }
        public int OptionNo { get; set; }
        public string? Name { get; set; }
        /// <summary>Món chính của lựa chọn (chữ ngắn hiện trong bảng).</summary>
        public string? MainText { get; set; }
        public string? DishText { get; set; }
        /// <summary>Khác mặc định của bữa (menu phụ, lựa chọn ≥ 2, menu riêng của khách).</summary>
        public bool Custom { get; set; }
        public decimal? UnitCost { get; set; }
        /// <summary>Giá bán bình quân 1 suất.</summary>
        public decimal? AvgPrice { get; set; }
        public List<WeekBoardDishModel> ListDish { get; set; } = [];
    }

    /// <summary>Một dòng nhỏ trong ô của bảng Kế hoạch cả tuần: "Gà kho gừng · 1.000".</summary>
    public class WeekBoardItemModel
    {
        public string? Text { get; set; }
        public decimal Quantity { get; set; }
        public bool Custom { get; set; }
        /// <summary>Định lượng khác chuẩn đã duyệt.</summary>
        public bool Size { get; set; }
        public string? Key { get; set; }
    }

    public class WeekBoardMealCellModel
    {
        public decimal Portions { get; set; }
        public decimal NoDish { get; set; }
        public bool NoServe { get; set; }
        public List<WeekBoardItemModel> ListItem { get; set; } = [];
    }

    public class WeekBoardMealModel
    {
        public string MealType { get; set; } = "";
        public string? MealName { get; set; }
        public decimal Portions { get; set; }
        public List<WeekBoardMealCellModel> ListCell { get; set; } = [];
    }

    public class WeekBoardPartModel : WeekMoneyModel
    {
        public string? Key { get; set; }
        public int OptionNo { get; set; }
        public string? Name { get; set; }
        public string? MainText { get; set; }
        public bool Custom { get; set; }
        public decimal? Price { get; set; }
        public decimal? UnitCost { get; set; }
        /// <summary>"Cá kho 150 g → 350 g" – định lượng riêng đã duyệt của điểm giao.</summary>
        public string? SizeText { get; set; }
    }

    public class WeekBoardPointCellModel : WeekMoneyModel
    {
        public bool Suggested { get; set; }
        public List<WeekBoardPartModel> ListPart { get; set; } = [];
    }

    public class WeekBoardPointMealModel : WeekMoneyModel
    {
        public string MealType { get; set; } = "";
        public string? MealName { get; set; }
        public decimal? Price { get; set; }
        public List<WeekBoardPointCellModel> ListCell { get; set; } = [];
    }

    public class WeekBoardPointModel : WeekMoneyModel
    {
        public Guid DeliveryLocationId { get; set; }
        public string? Name { get; set; }
        public bool Confirmed { get; set; }
        public List<WeekBoardPointMealModel> ListMeal { get; set; } = [];
    }

    public class WeekBoardCustomerModel : WeekMoneyModel
    {
        public Guid CustomerId { get; set; }
        public string? Name { get; set; }
        public List<WeekMoneyModel> ListDay { get; set; } = [];
        public List<WeekBoardPointModel> ListPoint { get; set; } = [];
    }

    public class WeekBoardAttentionModel
    {
        /// <summary>NO_DISH (suất chưa có món) · FC (vượt mức) · MISSING_COST (món chưa có giá).</summary>
        public string Kind { get; set; } = "FC";
        public string? Text { get; set; }
        public decimal? FcPct { get; set; }
        public decimal? Excess { get; set; }
        public Guid? DeliveryLocationId { get; set; }
        public int Day { get; set; }
        public string? MealType { get; set; }
    }

    public class WeekBoardOffOrderModel
    {
        public Guid OrderId { get; set; }
        public string? OrderNumber { get; set; }
        public DateTime MealDate { get; set; }
        public string? CustomerName { get; set; }
        public string? LocationName { get; set; }
        public string? StatusName { get; set; }
        public decimal Portions { get; set; }
        public decimal? Revenue { get; set; }
        public decimal? Cost { get; set; }
    }

    public class WeekBoardOffReasonModel : WeekMoneyModel
    {
        public string Code { get; set; } = "";
        public string? Name { get; set; }
        public List<WeekBoardOffOrderModel> ListOrder { get; set; } = [];
    }

    /// <summary>D-232 (n): suất ngoài đăng ký tuần – chỉ xem, không cộng vào thẻ.</summary>
    public class WeekBoardOffModel : WeekMoneyModel
    {
        public List<WeekBoardOffReasonModel> ListReason { get; set; } = [];
    }

    /// <summary>KHT-FIX-3 (D-232 m, n): số liệu bước 4 – mọi thẻ, biểu đồ, bảng, tab đều đọc từ đây.</summary>
    public class WeekBoardModel : WeekMoneyModel
    {
        public DateTime WeekStart { get; set; }
        public Guid? MenuId { get; set; }
        public bool Published { get; set; }
        public decimal FcTargetPct { get; set; }
        /// <summary>Nguyên liệu tăng / giảm do định lượng riêng đã duyệt (đã nằm trong Cost).</summary>
        public decimal? SpecialCost { get; set; }
        /// <summary>Doanh thu của suất chưa có món (không nằm trong Revenue).</summary>
        public decimal? NoDishRevenue { get; set; }
        public decimal ConfirmedPct { get; set; }
        /// <summary>Tuần trước, cùng cách tính; null = chưa có số tuần trước.</summary>
        public WeekMoneyModel? Prev { get; set; }
        public List<WeekMoneyModel> ListDay { get; set; } = [];
        public List<WeekBoardMealModel> ListMeal { get; set; } = [];
        public List<WeekBoardCustomerModel> ListCustomer { get; set; } = [];
        public List<WeekBoardMenuModel> ListMenu { get; set; } = [];
        public List<WeekBoardAttentionModel> ListAttention { get; set; } = [];
        public WeekBoardOffModel Off { get; set; } = new();
    }
}

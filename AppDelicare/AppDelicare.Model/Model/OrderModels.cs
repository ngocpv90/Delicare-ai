using AppDelicare.Model.Entity;

namespace AppDelicare.Model.Model
{
    /// <summary>T13 (spec 6.6 new-template): khung tạo đơn của khách cho 1 ngày ăn.</summary>
    public class OrderTemplateModel
    {
        public Guid CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public DateTime MealDate { get; set; }
        public Guid ContractId { get; set; }
        public string? ContractNumber { get; set; }
        public string? ContractName { get; set; }
        /// <summary>Hạn chốt đơn của ngày ăn (20h ngày D-1 theo BusinessRules).</summary>
        public DateTime CutoffAt { get; set; }
        public bool IsAfterCutoff { get; set; }
        /// <summary>Mỗi điểm giao = 1 đơn (OrderLine không có cột điểm giao – GAP-ORD-01).</summary>
        public List<OrderTemplateLocationModel> ListLocation { get; set; } = [];
    }

    public class OrderTemplateLocationModel
    {
        public Guid DeliveryLocationId { get; set; }
        public string? LocationCode { get; set; }
        public string? LocationName { get; set; }
        /// <summary>Đơn chưa hủy đã có cho (khách, điểm, ngày) – có thì sửa đơn đó thay vì tạo mới.</summary>
        public Guid? ExistingOrderId { get; set; }
        public string? ExistingOrderNumber { get; set; }
        public List<OrderTemplateLineModel> ListLine { get; set; } = [];
    }

    public class OrderTemplateLineModel
    {
        public Guid ContractMealId { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public string? ServiceType { get; set; }
        public Guid? ShiftId { get; set; }
        public string? ShiftCode { get; set; }
        public string? ShiftName { get; set; }
        public decimal? UnitPrice { get; set; }
        public string? PriceSource { get; set; }
        public Guid? MenuId { get; set; }
        public string? MenuCode { get; set; }
        /// <summary>BE2.2: số lượng gợi ý = dự báo Đã công bố mới nhất của (khách, điểm giao, ngày, loại suất); dự báo cấp khách chia đều cho các điểm chưa có dự báo riêng (PROPOSED).</summary>
        public decimal SuggestedQuantity { get; set; }
        /// <summary>ORD-OPT-1.3 (D-74 c): lựa chọn (set món) của thực đơn áp dụng cho loại suất / ngày ăn – mỗi lựa chọn nhập 1 số suất (rỗng = chưa có thực đơn).</summary>
        public List<MenuOptionModel> ListOption { get; set; } = [];
    }

    /// <summary>ORD-OPT-1 (D-74 a): 1 lựa chọn = 1 set món (MenuLine.SequenceNo).</summary>
    public class MenuOptionModel
    {
        public int OptionNo { get; set; }
        /// <summary>Tên món nối bằng " · ".</summary>
        public string? DishText { get; set; }
        public List<MenuOptionDishModel> ListDish { get; set; } = [];
        /// <summary>MENU-SET-3/4: menu nguồn của lựa chọn (MenuLine.SourceMenuId) + giá NL / suất (Σ Dish.StandardCost × PortionQty).</summary>
        public Guid? SetId { get; set; }
        public string? SetCode { get; set; }
        public string? SetName { get; set; }
        /// <summary>NLC-4 (D-229 f): thực đơn tuần nhiều lựa chọn – lựa chọn 1 – 5 của tuần (không phải menu riêng của khách); <c>SetName</c> = tên lựa chọn.</summary>
        public bool IsWeekOption { get; set; }
        /// <summary>Tên lựa chọn ("Menu chính", "Menu phụ 1", "Lựa chọn 3", "Menu riêng 6") – chỉ tuần nhiều lựa chọn.</summary>
        public string? OptionName { get; set; }
        public decimal Cost { get; set; }
        /// <summary>KHT-FIX-3 (D-232 l): số món của lựa chọn chưa có giá – có thì không tính FC.</summary>
        public int MissingCost { get; set; }
        /// <summary>"Tên menu: món · món" (in / đối soát / bù suất hiện tên menu); chưa gắn menu = DishText.</summary>
        public string? Label => SetName == null ? DishText : SetName + ": " + DishText;
    }

    public class MenuOptionDishModel
    {
        public Guid DishId { get; set; }
        public string? DishCode { get; set; }
        public string? DishName { get; set; }
        /// <summary>TDM-4 (D-224): món chính (nhóm có chữ "chính" / món ăn sáng / món ăn đêm) – cột Menu của đơn ngày hiện món chính.</summary>
        public bool IsMain { get; set; }
        /// <summary>Số phần của món trong 1 suất (thường 1). Không trả ra API đơn hàng.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public decimal PerMeal { get; set; } = 1m;
        /// <summary>Giá thành trong 1 suất tại ngày ăn; null = chưa có giá. Không trả ra API đơn hàng.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public decimal? Cost { get; set; }
        [System.Text.Json.Serialization.JsonIgnore]
        public bool IsDrink { get; set; }
    }

    /// <summary>T13: chi tiết đơn + dòng + thao tác được phép + yêu cầu duyệt lệch suất đang chờ.</summary>
    public class OrderDetailModel
    {
        public Order? Order { get; set; }
        public string? StatusName { get; set; }
        public string? CustomerName { get; set; }
        public string? LocationName { get; set; }
        public string? ContractNumber { get; set; }
        public List<OrderLineDetailModel> ListLine { get; set; } = [];
        public DateTime CutoffAt { get; set; }
        public bool IsAfterCutoff { get; set; }
        /// <summary>KD-1.1: FREE / AFTER_CUTOFF / CLOSED (OrderChangeWindow) – CLOSED = từ 00:00 ngày ăn, không còn đường sửa.</summary>
        public string? ChangeWindow { get; set; }
        /// <summary>Theo máy trạng thái + giờ chốt: updateLines, submit, confirm, lock, cancel.</summary>
        public List<string> AllowedActions { get; set; } = [];
        public Guid? PendingApprovalId { get; set; }
        public string? PendingApprovalNo { get; set; }
        /// <summary>FIX-E2E-1.5: người xem Duyệt / Từ chối được yêu cầu đang chờ.</summary>
        public bool CanDecide { get; set; }
        /// <summary>Kết quả UpdateLines: true = đã gửi duyệt lệch suất (chưa ghi số mới).</summary>
        public bool ApprovalRequested { get; set; }
        public decimal? MaxDeviationPercent { get; set; }
        /// <summary>Cảnh báo không chặn (vd. dòng chưa có thực đơn được gán).</summary>
        public List<string> ListWarning { get; set; } = [];
        /// <summary>BE2.2: loại yêu cầu duyệt đang chờ (ORDER_DEVIATION / ORDER_CHANGE_AFTER_CUTOFF).</summary>
        public string? PendingApprovalType { get; set; }
        /// <summary>BE2.2 (spec 6.6): tổng dự báo Đã công bố của (khách, điểm giao, ngày ăn) theo các loại suất của đơn; null = không có dự báo.</summary>
        public decimal? ForecastQuantity { get; set; }
        /// <summary>BE2.2 (spec 6.6 confirm): (đặt − dự báo) / dự báo × 100, làm tròn 2 số lẻ; null = không có dự báo.</summary>
        public decimal? ForecastVariancePercent { get; set; }
        /// <summary>|lệch dự báo| &gt; BusinessRules:ForecastVariancePctWarning.</summary>
        public bool ForecastVarianceExceeded { get; set; }
    }

    public class OrderLineDetailModel
    {
        public Guid Id { get; set; }
        public Guid? ContractMealId { get; set; }
        public string? MealType { get; set; }
        public string? MealName { get; set; }
        public Guid? ShiftId { get; set; }
        public string? ShiftName { get; set; }
        public Guid? MenuId { get; set; }
        public string? MenuCode { get; set; }
        public decimal Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal LineAmount { get; set; }
        public string? Note { get; set; }
        /// <summary>BE2.2 (spec 6.6 GET {id}): dự báo Đã công bố của loại suất tại điểm giao / ngày ăn (null = không có).
        /// ORD-OPT-1: bữa tách nhiều dòng lựa chọn → dự báo của (loại suất, ca) ghi ở dòng đầu, các dòng sau null.</summary>
        public decimal? ForecastQuantity { get; set; }
        /// <summary>ORD-OPT-1.3: số lựa chọn (null = dòng cũ không theo lựa chọn).</summary>
        public int? MenuOptionNo { get; set; }
        /// <summary>Món trong set của lựa chọn (theo thực đơn của dòng, thứ của ngày ăn).</summary>
        public string? OptionDishText { get; set; }
    }

    /// <summary>T13: kết quả nút chốt đơn theo ngày ăn.</summary>
    public class OrderLockSummaryModel
    {
        public DateTime MealDate { get; set; }
        public DateTime CutoffAt { get; set; }
        public int LockedCount { get; set; }
        public List<string> ListLockedNumber { get; set; } = [];
        /// <summary>Đơn chưa xác nhận (Draft / Submitted) của ngày đó – không khóa, cần xử lý tay.</summary>
        public List<string> ListNotConfirmedNumber { get; set; } = [];
        /// <summary>Đơn Confirmed còn yêu cầu duyệt lệch suất đang chờ – vẫn khóa, yêu cầu sẽ không duyệt được.</summary>
        public List<string> ListPendingApprovalNumber { get; set; } = [];
        /// <summary>BIZ-2.4: kế hoạch SX tự lập / tự phát hành sau chốt (null = tắt BusinessRules:ProductionAutoReleaseAfterLock / không chốt được đơn nào).</summary>
        public ProductionAutoPlanModel? AutoPlan { get; set; }
    }
}

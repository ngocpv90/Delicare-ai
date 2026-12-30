namespace AppDelicare.Model.Model
{
    /// <summary>UI-6.34 (D-115): bảng "Chia suất & đóng gói" – dòng = điểm giao (đơn), cột = món của ca (PackingOrder/GetBoard).</summary>
    public class PackingBoardModel
    {
        public DateTime Date { get; set; }
        public Guid? ShiftId { get; set; }
        public string? ShiftName { get; set; }
        public List<PackingBoardShiftModel> ListShift { get; set; } = [];
        public int DishesReady { get; set; }
        public int PointsComplete { get; set; }
        public int PointsTotal { get; set; }
        public decimal PortionsPacked { get; set; }
        public decimal PortionsTotal { get; set; }
        /// <summary>DLM-7 (D-230 x): phiếu chia suất theo định lượng – dòng điểm giao xin riêng đứng trên dòng chuẩn của món. null = công tắc tắt (màn như trước).</summary>
        public List<PackingServeRowModel>? ListServe { get; set; }
        public decimal DamagedTotal { get; set; }
        public List<PackingBoardDishModel> ListDish { get; set; } = [];
        public List<PackingBoardRowModel> ListRow { get; set; } = [];
    }

    public class PackingBoardShiftModel
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        /// <summary>GH-2.2 (D-198 c): giờ bắt đầu ca "HH:mm" (nút Ca trên thanh công cụ).</summary>
        public string? StartTime { get; set; }
        /// <summary>GH-2.2: số điểm giao của ca chưa đủ thực đơn (số trên nút Ca).</summary>
        public int PointsOpen { get; set; }
    }

    public class PackingBoardDishModel
    {
        public Guid DishId { get; set; }
        public string? DishName { get; set; }
        public int BatchesPassed { get; set; }
        public int BatchesTotal { get; set; }
        public bool Ready { get; set; }
        public bool AllPacked { get; set; }
        /// <summary>GYSD-1: món thuộc lựa chọn nào của bữa Sáng / Đêm ("Lựa chọn 1, Lựa chọn 2"); null = bữa khác hoặc thực đơn không chia lựa chọn.</summary>
        public string? OptionText { get; set; }
        /// <summary>GH-2.2 (D-198 d): món đếm được (đơn vị DecimalPrecision = 0) → số nguyên; UnitName = tên đơn vị.</summary>
        public bool Counted { get; set; }
        public string? UnitName { get; set; }
    }

    public class PackingBoardRowModel
    {
        public Guid OrderId { get; set; }
        public string? OrderNumber { get; set; }
        public string? CustomerName { get; set; }
        public string? LocationName { get; set; }
        public Guid? DeliveryRouteId { get; set; }
        public string? RouteName { get; set; }
        /// <summary>GH-1.2 (5.4): số chuyến + giờ xuất bến kế hoạch của chuyến cùng ca – nhóm điểm theo chuyến, chuyến đi sớm trước.</summary>
        public string? RouteNo { get; set; }
        public DateTime? RoutePlannedStart { get; set; }
        /// <summary>GH-2.2: biển số xe của chuyến (dòng nhóm "CX xuất bến hh:mm · xe").</summary>
        public string? RouteVehicle { get; set; }
        /// <summary>GH-2 (mockup cột "Suất ca"): số suất của đơn trong ca (đơn giao theo ca – DeliveryOrder.MealQuantity); null = chưa tách ca.</summary>
        public decimal? Meals { get; set; }
        /// <summary>GV-1.7 (D-213 e): nhãn "Đơn đổi a → b" còn mở của đơn giao trong ca.</summary>
        public string? OrderChange { get; set; }
        /// <summary>GYSD-1: số suất từng lựa chọn Sáng / Đêm của điểm ("Lựa chọn 1: 80 · Lựa chọn 2: 20") – lấy nguyên từ dòng đơn.</summary>
        public string? OptionText { get; set; }
        public int DishesDone { get; set; }
        public int DishesTotal { get; set; }
        public bool Complete { get; set; }
        public List<PackingBoardCellModel> ListCell { get; set; } = [];
    }

    public class PackingBoardCellModel
    {
        /// <summary>DLM-7: định lượng riêng đã duyệt của ô ("350 g", "3 cái") – null = theo chuẩn.</summary>
        public string? SizeText { get; set; }
        public Guid DishId { get; set; }
        /// <summary>NA | WAITING | READY | PACKED | DAMAGED.</summary>
        public string Status { get; set; } = "NA";
        public decimal Quantity { get; set; }
        public decimal Damaged { get; set; }
    }

    /// <summary>UI-6.34: ghi kết quả chia cho nhiều ô (điểm giao × món) – mỗi ô ghi mọi lệnh theo mẻ, mặc định đủ số.</summary>
    public class PackingResultManyRequest
    {
        public DateTime Date { get; set; }
        public Guid? ShiftId { get; set; }
        public List<PackingResultCellInput> ListCell { get; set; } = [];
    }

    public class PackingResultCellInput
    {
        public Guid OrderId { get; set; }
        public Guid DishId { get; set; }
        public decimal? Damaged { get; set; }
        public string? Reason { get; set; }
    }

    public class PackingResultManyModel
    {
        public int Cells { get; set; }
        public int Orders { get; set; }
        public List<string> ListWarning { get; set; } = [];
    }
}

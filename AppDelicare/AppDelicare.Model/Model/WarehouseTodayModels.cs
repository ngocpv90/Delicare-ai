namespace AppDelicare.Model.Model
{
    /// <summary>KHO-2.2 (D-164 c, h): màn "Kho hôm nay" của Nhân viên kho – chuỗi 5 chặng, việc cần làm, đầu màn, hàng đang sơ chế, kiểm nhanh cuối ngày.</summary>
    public sealed class WarehouseTodayModel
    {
        public DateTime Date { get; set; }
        public DateTime Now { get; set; }
        public string? FullName { get; set; }
        public string? PositionName { get; set; }
        /// <summary>Nhà máy (đơn vị Bếp / Chi nhánh của nhân viên) – trống = thấy mọi kho.</summary>
        public string? PlantName { get; set; }
        /// <summary>Kho đang xem (Kho chính trong phạm vi – không gồm kho bảo quản).</summary>
        public Guid? WarehouseId { get; set; }
        public List<WarehouseTodayOptionModel> ListWarehouse { get; set; } = [];

        // ---- đầu màn (chỉ xem)
        public int BelowMinCount { get; set; }
        public string? BelowMinDetail { get; set; }
        /// <summary>KHO-2.4: dưới ngưỡng an toàn nhưng đã có đơn mua chờ về ("Đã đặt, chờ về").</summary>
        public int BelowMinOrderedCount { get; set; }
        /// <summary>Đơn mua đã gửi NCC, hẹn giao sau hôm nay (đã đặt, chờ về).</summary>
        public int OrderedWaitingCount { get; set; }
        public string? OrderedWaitingDetail { get; set; }
        /// <summary>Số mặt hàng còn tồn ở kho bảo quản trong phạm vi.</summary>
        public int KitchenStoreItemCount { get; set; }

        public List<WarehouseTodayStageModel> ListStage { get; set; } = [];
        /// <summary>Việc cần làm bây giờ = thẻ việc nguồn Kho của "Việc của tôi" (cùng hàm – D-165 b), gấp lên đầu.</summary>
        public List<MyTaskModel> ListNow { get; set; } = [];
        /// <summary>Hàng đang sơ chế (không xuất được, không kiểm kê); quá <c>Prep:OverdueHours</c> → cảnh báo.</summary>
        public List<WarehouseTodayPrepModel> ListInPrep { get; set; } = [];
        public int PrepOverdueHours { get; set; }
        /// <summary>Kiểm nhanh cuối ngày: mặt hàng hệ thống chọn sẵn (tối đa 12).</summary>
        public List<WarehouseTodayCountItemModel> ListQuickCount { get; set; } = [];
        /// <summary>Phiếu kiểm nhanh hôm nay (nếu đã lập).</summary>
        public Guid? QuickCountId { get; set; }
        public string? QuickCountNumber { get; set; }
        public string? QuickCountStatus { get; set; }
        /// <summary>Quyền của người đăng nhập trên các màn liên quan (giao diện ẩn nút).</summary>
        public bool CanReceive { get; set; }
        public bool CanPrep { get; set; }
        public bool CanIssue { get; set; }
        public bool CanReturn { get; set; }
        public bool CanCount { get; set; }
        /// <summary>KHO-2.3: số lô chờ in tem trong phạm vi + quyền In màn Chờ in tem.</summary>
        public int LabelPendingCount { get; set; }
        public bool CanPrintLabel { get; set; }
    }

    public sealed class WarehouseTodayOptionModel
    {
        public Guid Id { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public string? WarehouseType { get; set; }
    }

    public sealed class WarehouseTodayStageModel
    {
        /// <summary>RECEIVE · PREP · ISSUE · RETURN · END.</summary>
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int Done { get; set; }
        public int Total { get; set; }
        public List<WarehouseTodayItemModel> ListItem { get; set; } = [];
    }

    public sealed class WarehouseTodayItemModel
    {
        public string Key { get; set; } = string.Empty;
        /// <summary>Giờ hiển thị (HH:mm) – trống nếu không có hẹn.</summary>
        public DateTime? At { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Detail { get; set; }
        /// <summary>Nhãn trạng thái (tiếng Việt) + sắc thái: info / warn / danger / muted / ok.</summary>
        public string? Tag { get; set; }
        public string? TagTone { get; set; }
        public bool Done { get; set; }
        /// <summary>Việc gấp (làm ngay).</summary>
        public bool Hot { get; set; }
        /// <summary>RECEIVE · PREP_POST · SHIFT_POST · RETURN_OPEN · RETURN_NEW · QUICK_COUNT · OPEN (trống = chỉ xem).</summary>
        public string? ActionCode { get; set; }
        public string? ActionLabel { get; set; }
        public Dictionary<string, string> ActionParams { get; set; } = [];
        public string? Link { get; set; }
    }

    public sealed class WarehouseTodayPrepModel
    {
        public Guid PrepOrderId { get; set; }
        public string? PrepOrderNumber { get; set; }
        public string? IngredientName { get; set; }
        public decimal InputQuantity { get; set; }
        public decimal? OutputQuantity { get; set; }
        public string? UnitName { get; set; }
        public DateTime SentAt { get; set; }
        public double Hours { get; set; }
        public bool Overdue { get; set; }
        /// <summary>Bếp đã cân sau sơ chế – chờ Nhân viên kho nhập kho.</summary>
        public bool WaitingPost { get; set; }
    }

    public sealed class WarehouseTodayCountItemModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public decimal SystemQuantity { get; set; }
        public string? UnitName { get; set; }
        /// <summary>Lý do chọn (vd "Xuất hôm nay", "Giá trị cao").</summary>
        public string? Reason { get; set; }
    }
}

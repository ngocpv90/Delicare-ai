namespace AppDelicare.Model.Model
{
    /// <summary>
    /// MH-1.2 (D-217 b): tab Nguyên liệu – cùng một nguồn số với bảng Mua hàng (PurchasePlanService.WeekAsync, luôn tính lũy kế từ ngày mai),
    /// nên số thiếu của một nguyên liệu × ngày ở màn tuần = ở màn ngày.
    /// </summary>
    public class MaterialGapModel
    {
        public DateTime Today { get; set; }
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        /// <summary>Ngày đã qua / hôm nay trong kỳ – chỉ xem, không tính thiếu.</summary>
        public List<DateTime> ListPastDay { get; set; } = [];
        /// <summary>OW-PM-1: số nguyên liệu còn thiếu ở ngày CÒN lập phiếu được (chưa quá giờ chốt, chưa có phiếu chờ duyệt phủ) – chỉ khi &gt; 0 mới hiện nút Lập phiếu mua.</summary>
        public int ShortCount { get; set; }
        /// <summary>OW-PM-1: số nguyên liệu chỉ thiếu ở ngày đã quá giờ chốt đặt NCC – không lập phiếu được nữa (mua gấp / báo NCC).</summary>
        public int LateShortCount { get; set; }
        /// <summary>OW-PM-1: số nguyên liệu có phần đã lên phiếu mua chờ duyệt trong kỳ + các phiếu đó (để dải báo nêu rõ và mở phiếu).</summary>
        public int PendingCount { get; set; }
        public List<MaterialGapSlipModel> ListPendingSlip { get; set; } = [];
        public int SurplusCount { get; set; }
        /// <summary>Tiền ước tính phần thiếu (giá NCC gợi ý) và riêng phần chưa chắc – người duyệt cũng thấy (D-217 b).</summary>
        public decimal ShortAmount { get; set; }
        public decimal UncertainAmount { get; set; }
        /// <summary>Người xem có quyền Thêm Mua hàng → hiện nút Lập phiếu mua.</summary>
        public bool CanCreateSlip { get; set; }
        public string CutoffTime { get; set; } = "20:00";
        public List<MaterialGapItemModel> ListItem { get; set; } = [];
        public List<string> ListWarning { get; set; } = [];
    }

    public class MaterialGapItemModel
    {
        public Guid IngredientId { get; set; }
        public string? IngredientCode { get; set; }
        public string? IngredientName { get; set; }
        public Guid UnitId { get; set; }
        public string? UnitName { get; set; }
        public string? SupplierName { get; set; }
        /// <summary>MUA-01.1: món có định lượng / suất vượt ngưỡng dùng nguyên liệu này trong kỳ (null = bình thường).</summary>
        public string? PortionWarning { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal Need { get; set; }
        /// <summary>Tồn dùng được đầu kỳ = tồn xuất được − tồn an toàn − phần đã cần cho các ngày trước trong kỳ tính (≥ 0).</summary>
        public decimal Available { get; set; }
        /// <summary>Đơn mua đang về (Đã duyệt / Đã gửi / Nhận một phần, đúng hẹn) có ngày giao trong kỳ xem.</summary>
        public decimal Incoming { get; set; }
        public decimal Pending { get; set; }
        public decimal Short { get; set; }
        public decimal Surplus { get; set; }
        /// <summary>Phần thiếu chỉ do đơn Nháp / Đã gửi khách / dự báo (khách chưa xác nhận).</summary>
        public decimal Uncertain { get; set; }
        public List<MaterialGapDayModel> ListDay { get; set; } = [];
    }

    /// <summary>OW-PM-1: phiếu mua chờ duyệt có dòng trong kỳ xem.</summary>
    public class MaterialGapSlipModel
    {
        public Guid Id { get; set; }
        public string? Number { get; set; }
    }

    public class MaterialGapDayModel
    {
        public DateTime Date { get; set; }
        /// <summary>OW-PM-1: đã quá giờ chốt đặt NCC của ngày này – không lập phiếu được.</summary>
        public bool IsLate { get; set; }
        public decimal Pending { get; set; }
        public decimal Need { get; set; }
        public decimal Incoming { get; set; }
        public decimal Short { get; set; }
        public decimal Surplus { get; set; }
        public List<MaterialGapUseModel> ListUse { get; set; } = [];
    }

    /// <summary>Cách ra số: món × suất × định lượng (gồm hao hụt) = lượng.</summary>
    public class MaterialGapUseModel
    {
        public string? DishName { get; set; }
        public decimal Portions { get; set; }
        public decimal PerPortion { get; set; }
        public decimal Quantity { get; set; }
    }
}

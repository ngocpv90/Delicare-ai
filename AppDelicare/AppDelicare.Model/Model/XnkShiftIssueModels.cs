namespace AppDelicare.Model.Model
{
    // XNK-1.0 (D-218 c, d, f) – hợp đồng làn A (Xuất kho) ↔ làn C (Nhập kho). Làn A sở hữu tệp này (được thêm trường, không đổi tên / bỏ trường).

    /// <summary>Nguồn làm hàng vào tồn – làn C truyền khi gọi <c>IShiftIssueSyncService.OnStockArrivedAsync</c>.</summary>
    public static class StockArrivalSource
    {
        /// <summary>Lưu phiếu nhận hàng khô (không cần sơ chế) – GoodsReceipt.</summary>
        public const string GoodsReceipt = "GOODS_RECEIPT";
        /// <summary>Kho bấm Nhập kho sau sơ chế – PrepOrder.</summary>
        public const string PrepIntake = "PREP_INTAKE";
        /// <summary>Hậu kiểm QA nhả lô / sửa số nhận tăng / chuyển kho đến / khác.</summary>
        public const string Other = "OTHER";
    }

    /// <summary>Kết quả cập nhật phiếu xuất ca sau khi hàng vào tồn / đổi suất (D-218 c). Rỗng = không có gì để thêm.</summary>
    public sealed class ShiftIssueSyncResult
    {
        /// <summary>Số dòng phiếu Nháp được thêm / tăng số.</summary>
        public int AddedLineCount { get; set; }
        /// <summary>Số phiếu Nháp mới (phiếu ca cũ đã ghi sổ / kho khác).</summary>
        public int NewDraftCount { get; set; }
        /// <summary>Số phiếu xuất ca bị đụng tới (để báo kho).</summary>
        public List<string> ListIssueNumber { get; set; } = [];
        /// <summary>Cảnh báo cho người dùng (không chặn việc nhận / nhập kho).</summary>
        public List<string> ListWarning { get; set; } = [];
    }
}

namespace AppDelicare.Model.Model
{
    // XNK-1.1 / 1.2 (làn A) – thêm cho màn Xuất cho bếp + giảm suất sau chốt.

    /// <summary>Số cần / đã xuất / đang Nháp / kho bảo quản đã cấp / đang giữ của một lệnh SX × nguyên liệu × đơn vị tồn (ShiftNeedRules – hàm mẻ đang dùng).</summary>
    public sealed class XnkOrderNeedModel
    {
        public Guid ProductionOrderId { get; set; }
        public Guid IngredientId { get; set; }
        public Guid UnitId { get; set; }
        /// <summary>Công thức × suất (mẻ chưa hủy − giảm suất sau chốt), đơn vị tồn – CHƯA trừ kho bảo quản cấp.</summary>
        public decimal NeedQuantity { get; set; }
        public decimal SuppliedQuantity { get; set; }
        public decimal IssuedQuantity { get; set; }
        public decimal DraftQuantity { get; set; }
        public decimal HeldQuantity { get; set; }
        public bool UnitMissing { get; set; }
        public decimal Portions { get; set; }
        public decimal DecreasedPortions { get; set; }
        public DateTime? DecreasedAt { get; set; }
    }

    /// <summary>XNK-1.1 (D-218 f): kho chọn Lấy số mới (<c>Keep = false</c>) / Giữ số cũ (<c>Keep = true</c>) cho ca đã giảm suất.</summary>
    public sealed class XnkShiftDecreaseRequest
    {
        public Guid? ProductionPlanId { get; set; }
        public string? ShiftCode { get; set; }
        public bool Keep { get; set; }
    }

    /// <summary>XNK-1.2 (D-218 d): Ghi sổ phiếu xuất ca Nháp của một kho (khóa nhóm kế hoạch × ca như PostShift).</summary>
    public sealed class XnkShiftPostRequest
    {
        public string Tag { get; set; } = string.Empty;
        public Guid WarehouseId { get; set; }
    }

    /// <summary>XNK-1.2: chạy bù phiếu xuất ca khi kho mở màn Xuất cho bếp.</summary>
    public sealed class XnkShiftSyncRequest
    {
        public DateTime? Date { get; set; }
    }
}

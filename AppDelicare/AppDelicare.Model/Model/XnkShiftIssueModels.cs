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

using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>
    /// XNK-1.0 (D-218 c, d, f) – hợp đồng "hàng vừa vào tồn → cập nhật phiếu xuất ca". Làn A viết thân hàm (ShiftIssueSyncService), làn C gọi.
    /// <list type="bullet">
    /// <item>Làn C gọi <see cref="OnStockArrivedAsync"/> <b>sau khi</b> giao dịch nhận hàng khô / nhập kho sau sơ chế đã commit (lỗi ở đây không làm hỏng việc nhận – chỉ ghi cảnh báo).</item>
    /// <item>Gọi lại nhiều lần không cộng trùng (chỉ thêm phần còn thiếu của ca); hai lượt cùng lúc không giữ chỗ quá tồn (làn A khóa theo nguyên liệu).</item>
    /// <item>Chạy bù: <see cref="SyncOpenShiftsAsync"/> – màn Xuất cho bếp gọi khi mở, Job có thể gọi định kỳ – bắt kịp lượt bị lỡ.</item>
    /// </list>
    /// </summary>
    public partial interface IShiftIssueSyncService
    {
        /// <param name="ingredientIds">Nguyên liệu vừa vào tồn (mã đã sơ chế với hàng qua sơ chế).</param>
        /// <param name="sourceType"><see cref="StockArrivalSource"/>.</param>
        /// <param name="sourceId">Id chứng từ nguồn (GoodsReceipt / PrepOrder).</param>
        /// <param name="sourceNumber">Số chứng từ nguồn – ghi vào dòng vết "Phiếu tự thêm … (vừa nhập kho)".</param>
        Task<ShiftIssueSyncResult> OnStockArrivedAsync(IReadOnlyCollection<Guid> ingredientIds, string sourceType, Guid? sourceId, string? sourceNumber);

        /// <summary>Chạy bù cho mọi ca chưa nấu xong của ngày (và ngày sau nếu đã chốt): giữ chỗ + thêm phần thiếu đang có tồn.</summary>
        Task<ShiftIssueSyncResult> SyncOpenShiftsAsync(DateTime date);
    }
}

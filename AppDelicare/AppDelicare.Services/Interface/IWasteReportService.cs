using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>SCB-1.5 (D-161 i): Điều hành › Hao hụt &amp; nhà cung cấp (chỉ đọc) + Excel.</summary>
    public interface IWasteReportService
    {
        Task<IResult<WasteDashboardModel>> GetDashboard(DateTime? month, Guid? ingredientId);
        /// <summary>HHN-1 (D-203 ⑤): Excel – thêm sheet Khâu + NCC; <paramref name="tab"/> = tab đang xem (sheet mở đầu).</summary>
        Task<IResult<FileContentModel>> Export(DateTime? month, Guid? ingredientId, string? tab = null);
        /// <summary>HHN-1 (D-203 ①): Tổng quan – 5 khâu quy ra tiền, kết luận, bất thường (kèm việc đã giao), NCC cần xem lại.</summary>
        Task<IResult<WasteOverviewModel>> GetOverview(DateTime? month);
        /// <summary>HHN-1 (D-203 ②): tiền hao hụt theo khâu N tháng tới tháng chọn (mặc định 6).</summary>
        Task<IResult<WasteTrendModel>> GetTrend(DateTime? month, int? months);
        /// <summary>HHN-1 (D-203 ③): đánh giá NCC trong tháng; <paramref name="supplierId"/> → 1 NCC (trang NCC › tab Hao hụt).</summary>
        Task<IResult<WasteSuppliersModel>> GetSuppliers(DateTime? month, Guid? supplierId);
        /// <summary>SCB-4.3: định mức vs thực xuất theo nguyên liệu / món (tối đa 31 ngày).</summary>
        Task<IResult<IssueVarianceModel>> GetIssueVariance(DateTime? fromDate, DateTime? toDate, DateTime? month = null);
        /// <summary>SCB-4.3: chênh lệch kiểm kê + hủy hàng trong tháng.</summary>
        Task<IResult<StockLossModel>> GetStockLoss(DateTime? month);
        /// <summary>SCB-4.2: cảnh báo ngoài dải của 1 ngày (job WasteAlertDaily).</summary>
        Task<List<WasteAlertModel>> AlertsOnAsync(DateTime day);
    }
}

using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>SCB-1.5 (D-161 i): Điều hành › Hao hụt &amp; nhà cung cấp (chỉ đọc) + Excel.</summary>
    public interface IWasteReportService
    {
        Task<IResult<WasteDashboardModel>> GetDashboard(DateTime? month, Guid? ingredientId);
        Task<IResult<FileContentModel>> Export(DateTime? month, Guid? ingredientId);
        /// <summary>SCB-4.3: định mức vs thực xuất theo nguyên liệu / món (tối đa 31 ngày).</summary>
        Task<IResult<IssueVarianceModel>> GetIssueVariance(DateTime? fromDate, DateTime? toDate);
        /// <summary>SCB-4.3: chênh lệch kiểm kê + hủy hàng trong tháng.</summary>
        Task<IResult<StockLossModel>> GetStockLoss(DateTime? month);
        /// <summary>SCB-4.2: cảnh báo ngoài dải của 1 ngày (job WasteAlertDaily).</summary>
        Task<List<WasteAlertModel>> AlertsOnAsync(DateTime day);
    }
}

using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>SCB-1.5 (D-161 i): Điều hành › Hao hụt &amp; nhà cung cấp (chỉ đọc) + Excel.</summary>
    public interface IWasteReportService
    {
        Task<IResult<WasteDashboardModel>> GetDashboard(DateTime? month, Guid? ingredientId);
        Task<IResult<FileContentModel>> Export(DateTime? month, Guid? ingredientId);
    }
}

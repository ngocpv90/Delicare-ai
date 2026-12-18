using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>ACC-2 (D-131 d, e): Kế toán › Chứng từ kế toán – chứng từ gửi MISA AMIS tính khi đọc từ nghiệp vụ đã xong.</summary>
    public interface IAccountingVoucherService
    {
        /// <summary>Chứng từ của kỳ tháng (yyyy-MM, trống = tháng này) theo tab: need (cần xử lý) · sale · purchase · stock · timesheet · all.</summary>
        Task<IResult<VoucherMonthModel>> GetMonth(string? month, string? tab);

        /// <summary>ACC-UI-1 (D-204 f): Page &gt; 0 = tab theo bước (need · ready · waiting · created · all) + lọc / tìm / phân trang + tóm tắt nguyên nhân; Page trống = như GetMonth(month, tab).</summary>
        Task<IResult<VoucherMonthModel>> GetMonth(VoucherMonthRequest request);

        /// <summary>ACC-UI-1 (D-204 d): lượt tải Excel / đánh dấu đã lập của kỳ (AuditChange cùng giờ + người).</summary>
        Task<IResults<VoucherBatchModel>> GetBatches(string? month);

        /// <summary>Tải Excel theo mẫu AMIS cho các chứng từ chọn (bỏ dòng lỗi / chờ nghiệp vụ gốc); ghi lịch sử gửi.</summary>
        Task<IResult<FileContentModel>> ExportExcel(VoucherActionRequest request);

        /// <summary>Đánh dấu đã lập trên AMIS (luồng Excel) cho chứng từ đang chờ lập.</summary>
        Task<IResult<int>> MarkCreated(VoucherActionRequest request);
    }
}

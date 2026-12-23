using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>XNK-1.1 / 1.2 (làn A): phát hành lập phiếu ca theo kho, số cần theo hàm mẻ cho màn Xuất cho bếp, giảm suất sau chốt.</summary>
    public partial interface IShiftIssueSyncService
    {
        /// <summary>Phát hành / lệnh bổ sung: giữ chỗ đang có → phiếu xuất ca Nháp, mỗi kho đang có hàng một phiếu (D-218 d).</summary>
        Task<ShiftIssueSyncResult> CreateShiftDraftsAsync(IReadOnlyCollection<Guid> productionOrderIds);

        /// <summary>Số cần (công thức × suất, đơn vị tồn) / đã xuất / Nháp / kho bảo quản cấp / giữ chỗ theo lệnh × nguyên liệu.</summary>
        Task<List<XnkOrderNeedModel>> GetOrderNeedsAsync(IReadOnlyCollection<Guid> productionOrderIds);

        /// <summary>D-218 f: Lấy số mới / Giữ số cũ sau khi giảm suất.</summary>
        Task<IResult<int>> ResolveDecreaseAsync(XnkShiftDecreaseRequest request);
    }
}

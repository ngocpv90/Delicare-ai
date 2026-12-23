using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XNK-1.1 (làn A – D-218 c, d, f): hàng vào tồn / tăng suất → phần thiếu của ca tự giữ chỗ + tự thêm vào phiếu xuất ca Nháp.
    /// XNK-1.0: bản rỗng (hợp đồng) để làn C gọi được ngay; làn A viết thân hàm.
    /// </summary>
    public class ShiftIssueSyncService : IShiftIssueSyncService
    {
        public Task<ShiftIssueSyncResult> OnStockArrivedAsync(IReadOnlyCollection<Guid> ingredientIds, string sourceType, Guid? sourceId, string? sourceNumber)
            => Task.FromResult(new ShiftIssueSyncResult());

        public Task<ShiftIssueSyncResult> SyncOpenShiftsAsync(DateTime date) => Task.FromResult(new ShiftIssueSyncResult());
    }
}

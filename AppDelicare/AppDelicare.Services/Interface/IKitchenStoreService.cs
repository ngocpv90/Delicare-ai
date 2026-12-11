using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>SCB-2.2 / 2.3 (D-161 d, e; D-164 d, e, f, j): "Kho bảo quản hôm nay" – Nhận dư · Cấp cho mẻ · Hạn giữ · Cuối ngày; tỷ lệ chín (KitchenYieldLog).</summary>
    public interface IKitchenStoreService
    {
        Task<IResult<KitchenStoreTodayModel>> GetToday(Guid? warehouseId);
        Task<IResult<string>> ReceiveLeftover(KitchenLeftoverRequest request);
        Task<IResult<int>> MarkNoLeftover(KitchenNoLeftoverRequest request);
        Task<IResult<string>> Supply(KitchenSupplyRequest request);
        Task<IResult<int>> RecordYield(BatchYieldRequest request);
        /// <summary>Nguồn "Kho bảo quản" của Việc của tôi – cùng dữ liệu với "Việc cần làm bây giờ" của màn.</summary>
        Task<List<MyTaskModel>> GetTasksAsync(Guid userId, UserPermissions perms);
        /// <summary>Job KitchenHoldAlert: lô kho bảo quản quá hạn giữ → tin bot Vận hành 1 lần / lô cho nhóm KitchenStore:AlertGroups. Trả số lô đã báo.</summary>
        Task<int> NotifyOverdueAsync(CancellationToken cancellationToken = default);
        Task<IResult<int>> UndoReceive(string number);
    }
}

using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>KHO-2.2 (D-164 c, h): màn "Kho hôm nay" + bộ cung cấp việc Kho của "Việc của tôi" (cùng một hàm tính).</summary>
    public interface IWarehouseTodayService
    {
        Task<IResult<WarehouseTodayModel>> GetToday(Guid? warehouseId);
        Task<IResult<WarehouseIntakeModel>> GetIntake(DateTime? date, Guid? warehouseId);
        Task<IResult<WarehouseStatusModel>> GetStatus();

        /// <summary>Thẻ việc Kho (nguồn WAREHOUSE) của người dùng – dùng cho MyTask/GetMine và "Việc cần làm bây giờ" của Kho hôm nay.</summary>
        Task<List<MyTaskModel>> GetTasksAsync(Guid userId, UserPermissions perms);
    }
}

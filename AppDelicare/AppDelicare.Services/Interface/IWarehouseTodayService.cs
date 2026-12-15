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

        /// <summary>KHO-5.2 (D-188): cờ màn Việc kho hôm nay + số dòng bếp nhận lệch.</summary>
        Task<IResult<WarehouseTodaySetupModel>> GetSetup();
        /// <summary>KHO-5.2 (D-188 h): tab Xuất cho bếp – mẻ của ngày theo ca × nguyên liệu.</summary>
        Task<IResult<WarehouseKitchenOutModel>> GetKitchenOut(DateTime? date, string? shiftCode);
        /// <summary>KHO-5.2 (D-188 k): tab Đã xong – việc kho đã làm trong ngày.</summary>
        Task<IResults<WarehouseDoneModel>> GetDone(DateTime? date);

        /// <summary>Thẻ việc Kho (nguồn WAREHOUSE) của người dùng – dùng cho MyTask/GetMine và "Việc cần làm bây giờ" của Kho hôm nay.</summary>
        Task<List<MyTaskModel>> GetTasksAsync(Guid userId, UserPermissions perms);
    }
}

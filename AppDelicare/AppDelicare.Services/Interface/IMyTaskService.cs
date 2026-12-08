using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>
    /// KD-1.0 (D-165 b): nguồn việc "Việc của tôi" – một hàm máy chủ tính từ dữ liệu sẵn có theo vai trò (quyền) + phạm vi của người đăng nhập.
    /// Web (hr-my), bot nhân viên và Kho hôm nay (KHO-2.2) dùng chung; không có bảng việc.
    /// </summary>
    public interface IMyTaskService
    {
        /// <summary>Việc của người đăng nhập (mọi bộ cung cấp việc mà quyền cho phép), xếp theo độ gấp rồi hạn.</summary>
        Task<IResult<MyTaskBoardModel>> GetMine();

        /// <summary>Việc của một người cụ thể (job / bot gọi trong phạm vi người đó – <c>ICurrentActor.BeginScope</c>).</summary>
        Task<MyTaskBoardModel> BuildFor(Guid userId);

        /// <summary>KD-1.8 (D-165 m): số việc Kinh doanh (bộ SALES) của một người – cho chuông 18:00 → giờ chốt; chỉ chạy bộ SALES (không gọi chuông, không vòng lặp).</summary>
        Task<int> CountSalesAsync(Guid userId);

        /// <summary>D-165 k: tiến độ đội kinh doanh theo NV phụ trách cho ngày ăn (mặc định ngày mai) – chỉ người duyệt đơn (Trưởng KD / COO).</summary>
        Task<IResult<MyTaskTeamModel>> GetTeamProgress(DateTime? mealDate);
    }
}

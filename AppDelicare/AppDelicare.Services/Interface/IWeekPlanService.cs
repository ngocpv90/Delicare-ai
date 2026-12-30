using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>
    /// KHT (D-228 – anh chốt 2026-12-26): Kế hoạch tuần – một hàm máy chủ tính tình trạng tuần, việc tiếp theo, hạn, lý do khóa
    /// (dùng chung danh sách, chi tiết, Việc của tôi), trình / duyệt / rút lại kế hoạch hai cấp (COO → Tổng giám đốc), lấy menu riêng tuần trước cho tất cả khách.
    /// Gọi lại hàm / API cũ của Thực đơn tuần và Đăng ký suất tuần – không viết lại hai màn cũ.
    /// </summary>
    public interface IWeekPlanService
    {
        public Task<IResult<WeekPlanListModel>> GetList(WeekPlanListRequest request);
        public Task<IResult<byte[]>> ExportList(WeekPlanListRequest request, Guid? ownerId);
        public Task<IResult<WeekPlanDetailModel>> GetDetail(WeekPlanWeekRequest request);
        /// <summary>D-232 (m): định lượng và giá thành từng món của một lựa chọn trong một ngày. Không có quyền tiền / thực đơn chưa công bố → không trả giá.</summary>
        public Task<IResult<WeekMenuCostModel>> GetMenuCost(WeekMenuCostRequest request);
        public Task<IResult<bool>> Submit(WeekPlanSubmitRequest request);
        public Task<IResult<bool>> Recall(WeekPlanRecallRequest request);
        public Task<IResult<bool>> Decide(WeekPlanDecideRequest request);
        public Task<IResult<WeekPlanCopyAllModel>> CopyAllSets(WeekPlanWeekRequest request, bool apply);
        /// <summary>Tình trạng một tuần (Việc của tôi, thông báo). Null = công tắc tắt / không có gì.</summary>
        public Task<WeekPlanItemModel?> GetItemAsync(DateTime monday);
        /// <summary>Nội dung được duyệt (JSON ổn định): món từng bữa + số suất, menu từng điểm × ngày × bữa. BusinessId = Menu.Id thực đơn chung tuần.</summary>
        public Task<string?> BuildPlanStateAsync(Guid menuId);
        public Task<string?> DescribePlanAsync(Guid menuId);
    }
}

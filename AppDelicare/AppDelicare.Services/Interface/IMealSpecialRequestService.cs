using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;

namespace AppDelicare.Services.Interface
{
    /// <summary>
    /// DLM-6 (D-230 k → t): yêu cầu riêng theo tuần của khách – tạo, sửa (gửi lại), bỏ, quyết, hoàn tác, hết hạn 20:00, chi phí thêm, FC trước / sau.
    /// Màn hình và nối vào màn Phê duyệt: phiên 1 (YCD-1, YCD-3) – hợp đồng dữ liệu ở docs/claude/BAN_GIAO_DLM.md.
    /// </summary>
    public interface IMealSpecialRequestService
    {
        public Task<IResults<MealSpecialRequestCardModel>> GetList(MealSpecialRequestSearchRequest request);
        /// <summary>KHT-FIX-3 (D-232 n): định lượng riêng đã duyệt của tuần theo từng điểm giao, ngày, bữa, món – cùng phép tính với thẻ duyệt.</summary>
        public Task<List<SpecialPortionPartModel>> ApprovedPortionsAsync(DateTime monday, bool pending = false);
        /// <summary>KHT-FIX-3 (D-232 n): chi phí nguyên liệu thêm của các yêu cầu đổi menu đã duyệt trong tuần.</summary>
        public Task<decimal> ApprovedMenuExtraAsync(DateTime monday);
        /// <summary>Tính thử, không ghi.</summary>
        public Task<IResult<MealSpecialRequestCardModel>> Preview(MealSpecialRequestCreateRequest request);
        public Task<IResult<MealSpecialRequestResultModel>> Submit(MealSpecialRequestCreateRequest request);
        public Task<IResult<MealSpecialRequestResultModel>> Withdraw(MealSpecialRequestActionRequest request);
        public Task<IResult<MealSpecialRequestResultModel>> Decide(MealSpecialRequestActionRequest request);
        /// <summary>Đưa yêu cầu vừa quyết về Chờ duyệt – khi còn hạn và ngày chưa phát hành kế hoạch nấu.</summary>
        public Task<IResult<MealSpecialRequestResultModel>> Undo(MealSpecialRequestActionRequest request);
        /// <summary>YCD-3 (D-230 n): báo người gửi các dòng vừa hết hạn (gọi từ tác vụ nền sau ExpireAsync). Lỗi gửi tin không làm hỏng việc.</summary>
        public Task NotifyExpiredAsync(List<MealSpecialRequest> rows);
        /// <summary>Tác vụ nền: yêu cầu chờ duyệt quá hạn → Hết hạn. Trả các dòng vừa hết hạn (để báo người gửi). Chạy lại = 0.</summary>
        public Task<List<MealSpecialRequest>> ExpireAsync();
    }

    /// <summary>
    /// D-230 (m, s): áp dụng đổi menu khi được duyệt. Phiên 1 viết ở YCD-1 (tên lớp kết thúc bằng <c>Service</c> để Autofac tự đăng ký). Chưa có → yêu cầu loại MENU bị từ chối nhận.
    /// Hàm chạy <b>trong giao dịch đang mở</b>: không tự mở / chốt giao dịch; kiểm hết điều kiện TRƯỚC khi ghi, trả câu lỗi (null = xong).
    /// </summary>
    public interface IMealMenuChangeExecutor
    {
        /// <summary>Kiểm lúc gửi: menu đích có thật, bữa còn suất, còn sửa được…</summary>
        public Task<string?> ValidateAsync(MealSpecialRequest request);
        public Task<string?> ApplyAsync(MealSpecialRequest request);
        /// <summary>Đưa đơn về menu trước khi áp (hoàn tác, bỏ yêu cầu đã duyệt).</summary>
        public Task<string?> RevertAsync(MealSpecialRequest request);
    }
}

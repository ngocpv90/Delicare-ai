// Sinh bởi tools/AppDelicare.CodeGen (T05), nay là file của dev (T12: duyệt 1 cấp) – CodeGen không ghi đè.
#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;

namespace AppDelicare.Services.Interface
{
    public interface IApprovalRequestService
    {
        public Task<IResults<ApprovalRequestViewModel>> GetAll(ApprovalRequestSearchRequest request);
        public Task<IResult<bool>> Save(ApprovalRequestRequest request, string typeSave);
        public IResults<ApprovalRequest> GetAllData();
        public Task<IResult<ApprovalRequest>> GetById(Guid id);
        /// <summary>T12: tạo yêu cầu duyệt (gọi trong transaction của nghiệp vụ gửi duyệt).</summary>
        /// <param name="proposalJson">T13 (tùy chọn): thay đổi đề xuất, thực thi khi được duyệt. Có giá trị → PayloadJson = {"state": "&lt;nội dung&gt;", "proposal": "&lt;đề xuất&gt;"}; null → giữ định dạng cũ.</param>
        public Task<(ApprovalRequest? Request, string? Error)> CreateAsync(string businessType, Guid businessId, string? proposalJson = null);

        /// <summary>HR-ACC-1.7 (D-82 h): yêu cầu đang mở mà người này có quyền duyệt cấp đang chờ (gọi TRƯỚC khi khóa tài khoản).</summary>
        public Task<List<Guid>> OpenRequestsHeldByAsync(Guid userId);

        /// <summary>HR-ACC-1.7: sau khi khóa – yêu cầu không còn ai duyệt được (hoặc người còn lại đều nghỉ) → báo bậc leo thang (D-81 i). Trả số tin đã xếp.</summary>
        public Task<int> EscalateAfterLockAsync(IReadOnlyCollection<Guid> requestIds, Guid lockedUserId);

        /// <summary>HR-ACC-1.7: yêu cầu người nghỉ việc đã gửi còn mở → báo người duyệt cấp đang chờ. Trả số tin đã xếp.</summary>
        public Task<int> NotifyRequesterLeftAsync(Guid userId, string? personName);
        /// <summary>T12: yêu cầu chờ người đang đăng nhập duyệt; type = screen-id.</summary>
        public Task<IResults<ApprovalPendingModel>> GetMyPending(string? type, bool explicitOnly = false);
        /// <summary>T12: duyệt / từ chối 1 cấp và thực thi nghiệp vụ.</summary>
        public Task<IResult<bool>> Decide(ApprovalDecideRequest request);

        // BE2.1 (spec 11.5) – chi tiết + hủy yêu cầu duyệt.
        public Task<IResult<AppDelicare.Model.Model.ApprovalDetailModel>> GetDetail(Guid id);
        public Task<IResult<bool>> Cancel(AppDelicare.Model.Request.Custom.ApprovalCancelRequest request);
        /// <summary>KHT-2 (D-228): rút lại yêu cầu theo nghiệp vụ (không chỉ người gửi – quyền Sửa do controller kiểm).</summary>
        public Task<IResult<bool>> CancelForBusinessAsync(Guid requestId, string reason);
        /// <summary>KHT-5 (D-228): ghi lại nội dung hiện tại vào yêu cầu đang mở sau khi người duyệt xác nhận thay đổi.</summary>
        public Task<string?> RefreshStateAsync(Guid requestId, string? proposalJson = null);

        /// <summary>BE2.3: yêu cầu đang mở (Pending / InProgress) của 1 chứng từ + cấp đang chờ; không có → null.</summary>
        public Task<ApprovalProgressModel?> OpenProgressAsync(string businessType, Guid businessId);

        /// <summary>PM-1 (D-180 d): người đăng nhập duyệt được cấp đang chờ của chứng từ không (quyền Duyệt trên mục của bước, không tự duyệt – D-163 K); lý do nếu không.</summary>
        public Task<(bool Can, string? Reason)> CanDecideAsync(string businessType, Guid businessId);
        /// <summary>FIX-E2E-1.5 (D-163 e N4): người đang đăng nhập Duyệt / Từ chối được yêu cầu này không (cùng luật GetDetail.canDecide: quyền Duyệt mục của cấp đang chờ, tách nhiệm).</summary>
        public Task<bool> CanDecideAsync(Guid? approvalId);

        /// <summary>BOT-2.3: duyệt quá hạn (DueAt của cấp đang chờ) → APPROVAL_OVERDUE tới người duyệt của cấp; quá thêm <paramref name="escalateHours"/> giờ → nhóm <paramref name="escalateGroups"/> (bot DH). Trả số tin đã xếp.</summary>
        public Task<int> NotifyOverdueAsync(int escalateHours, IReadOnlyCollection<string> escalateGroups, IReadOnlyCollection<string>? topGroups = null);

        // APR-UI-1 (D-81) – màn Phê duyệt tổng.
        /// <summary>APR-1.3: yêu cầu tôi gửi còn mở – cấp, người / nhóm đang giữ, đã chờ, nhắc được không.</summary>
        public Task<IResults<ApprovalSentModel>> GetMySent();

        /// <summary>VCT-1: mô tả chứng từ của yêu cầu (số + tên, theo handler của loại) – null khi không có handler.</summary>
        public Task<string?> DescribeAsync(string? businessType, Guid? businessId);
        /// <summary>APR-1.3: yêu cầu tôi đã duyệt / từ chối (mới nhất trước, phân trang).</summary>
        public Task<IResults<ApprovalDecidedModel>> GetMyDecided(int page, int pageSize);
        /// <summary>APR-UI-2.3 (D-145 d): duyệt / từ chối nhiều – mọi loại (trừ loại khai BulkBlockReason); từ chối bắt lý do chung; cảnh báo phải xác nhận đã xem; kết quả từng id.</summary>
        public Task<IResults<ApprovalBulkResultModel>> DecideBulk(ApprovalBulkRequest request);
        /// <summary>APR-1.3 (D-81 h): người gửi nhắc người duyệt cấp hiện tại qua bot – tối đa 1 lần / BusinessRules:ApprovalRemindHours.</summary>
        public Task<IResult<bool>> Remind(ApprovalRemindRequest request);
        /// <summary>APR-1.3 (D-81 k): thống kê theo loại trong khoảng ngày gửi (mặc định 30 ngày).</summary>
        public Task<IResults<ApprovalStatsModel>> GetStats(DateTime? fromDate, DateTime? toDate);
        /// <summary>APR-1.4 (D-81 i): người duyệt của cấp đang chờ đều có đơn nghỉ Đã duyệt hôm nay → báo ngay bậc leo thang kế (COO, rồi CEO), ghi dấu. Trả số tin.</summary>
        public Task<int> EscalateAbsentAsync(IReadOnlyCollection<string> escalateGroups, IReadOnlyCollection<string> topGroups);
        /// <summary>APR-1.7: tin tổng hợp cuối ngày cho từng người duyệt (còn chờ, quá hạn, có cảnh báo) – 1 lần / người / ngày.</summary>
        public Task<int> SendDigestAsync();
        /// <summary>FIX-E2E-1.2 (D-163 b – N1): yêu cầu còn mở của loại có mốc nghiệp vụ đã qua mốc → Hết hạn (chứng từ trả về như khi người gửi hủy, báo người gửi);
        /// còn trong hạn thì cập nhật hạn = mốc. Chạy dưới tài khoản job (AppDelicare.Job mỗi ApprovalMilestone:CheckMinutes phút). Chạy lại = 0 thay đổi.</summary>
        public Task<ApprovalExpireModel> ExpireByMilestoneAsync();
        /// <summary>UI-6 (D-80): Id yêu cầu duyệt mới nhất của 1 chứng từ (mọi trạng thái) – tab Duyệt của trang chi tiết; không có → null.</summary>
        public Task<Guid?> LatestRequestIdAsync(string businessType, Guid businessId);
    }
}

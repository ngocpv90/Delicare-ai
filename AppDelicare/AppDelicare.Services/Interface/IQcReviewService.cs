using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>QA-1.2 (D-190): Hậu kiểm QA hợp nhất 8 loại bản ghi vận hành – đọc, Đạt (1 / nhiều, Hoàn tác), Không đạt (sự cố NCC · giao việc khắc phục · tạm giữ khẩn cấp), COO quyết tạm giữ.</summary>
    public interface IQcReviewService
    {
        Task<IResult<QcReviewBoardModel>> GetBoard(QcReviewBoardRequest request);
        Task<IResult<QcReviewActResultModel>> Pass(QcReviewPassRequest request);
        Task<IResult<QcReviewActResultModel>> Undo(QcReviewPassRequest request);
        Task<IResult<QcReviewActResultModel>> Fail(QcReviewFailRequest request);
        Task<IResult<QcReviewActResultModel>> DecideHold(QcHoldDecideRequest request);
        Task<IResult<bool>> FixDone(QcFixDoneRequest request);

        /// <summary>Số dòng chờ hậu kiểm + quá hạn (chuông, Việc của tôi) – không kiểm quyền.</summary>
        Task<(int Pending, int Overdue, DateTime? OldestDue)> CountPendingAsync();
        /// <summary>Tạm giữ khẩn cấp chưa quyết (Việc của tôi COO).</summary>
        Task<List<QcReviewIssueModel>> OpenHoldsAsync();
        /// <summary>Việc khắc phục QA giao cho các nhóm của người dùng, chưa ghi xong (Việc của tôi).</summary>
        Task<List<QcFixTaskModel>> OpenFixTasksAsync(Guid userId);
        /// <summary>BotWatch: nhắc hậu kiểm quá hạn (QA / COO) + tạm giữ quá Qc:HoldDecideHours (COO + CEO). Trả số tin đã xếp.</summary>
        Task<int> RemindOverdueAsync(DateTime now);
    }
}

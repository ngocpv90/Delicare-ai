using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>
    /// BOT-2.3 → BOT-OFF-1 (D-208 c): kiểm tra định kỳ 17 việc (mẻ trễ, xe chưa rời, điểm trễ, chưa vào ca, phản ánh sắp quá hạn, PO trễ, ATTP, hậu kiểm,
    /// sự cố NCC, khay quá hạn, lịch ca tuần, hết hạn đổi ca, duyệt quá hạn / vắng / tổng hợp) → xếp tin vào outbox. Job <c>OpsWatch</c> (AppDelicare.Job) gọi theo chu kỳ.
    /// </summary>
    public interface IOpsWatchService
    {
        Task<IResult<OpsWatchResultModel>> Run();
    }
}

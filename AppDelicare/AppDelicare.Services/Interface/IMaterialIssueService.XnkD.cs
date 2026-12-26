using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    // XNK-1.7 (D-218 i) – làn D: người làm ở danh sách phiếu xuất kho.
    public partial interface IMaterialIssueService
    {
        /// <summary>Người xuất + người bếp nhận (tên, vai trò, giờ) của các phiếu xuất từ <paramref name="fromDate"/> (mặc định 90 ngày) – cột "Người làm" ở Chứng từ kho › Xuất kho.</summary>
        Task<IResults<XnkDocActorSummaryModel>> GetActorList(DateTime? fromDate);

        /// <summary>PERF-1 đợt 3: phiếu xuất + dòng + lệnh sản xuất tham chiếu từ <paramref name="fromDate"/> (mặc định 90 ngày) – danh sách Chứng từ kho › Xuất kho.</summary>
        Task<IResult<MaterialIssueDocListModel>> GetDocList(DateTime? fromDate);
    }
}

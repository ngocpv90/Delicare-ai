using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    // XNK-1.7 (D-218 i) – làn D: người làm ở danh sách phiếu nhận hàng.
    public partial interface IGoodsReceiptService
    {
        /// <summary>Người nhận hàng từ NCC + người nhập kho (tên, vai trò, giờ) của các phiếu nhận từ <paramref name="fromDate"/> (mặc định 90 ngày) – cột "Người làm" ở Chứng từ kho › Nhập kho.</summary>
        Task<IResults<XnkDocActorSummaryModel>> GetActorList(DateTime? fromDate);
    }
}

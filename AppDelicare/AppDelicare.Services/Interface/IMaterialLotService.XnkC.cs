using AppDelicare.Data.Interface;
using AppDelicare.Model.Request.Custom;
using System.Threading.Tasks;

namespace AppDelicare.Services.Interface
{
    /// <summary>XNK-1.6 (D-218 n): đánh dấu tem đã in sau khi người dùng xác nhận tem ra đủ.</summary>
    public partial interface IMaterialLotService
    {
        Task<IResult<int>> ConfirmLabelsPrinted(LotLabelConfirmRequest request);
    }
}

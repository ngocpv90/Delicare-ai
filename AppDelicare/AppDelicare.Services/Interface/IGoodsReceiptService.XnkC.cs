using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using System;
using System.Threading.Tasks;

namespace AppDelicare.Services.Interface
{
    /// <summary>XNK-1.5 / XNK-1.6 (làn C – D-218 b, i, l, m).</summary>
    public partial interface IGoodsReceiptService
    {
        /// <summary>Sửa số nhận dòng phiếu nhận đã ghi sổ – bút toán điều chỉnh, bắt buộc lý do.</summary>
        Task<IResult<GoodsReceiptAdjustResultModel>> AdjustReceived(GoodsReceiptAdjustRequest request);
        /// <summary>Mặt hàng tươi khai sai danh mục sơ chế + số lô đang giữ.</summary>
        Task<IResults<CatalogPrepProblemModel>> GetCatalogProblems();
        /// <summary>Gỡ giữ lô khai sai sau khi danh mục đã khai lại.</summary>
        Task<IResult<int>> ReleaseCatalogHold(GoodsReceiptCatalogReleaseRequest request);
        /// <summary>Người nhận / sửa số / cân sau sơ chế / nhập kho của từng dòng phiếu nhận.</summary>
        Task<IResults<GoodsReceiptLineActorsModel>> GetLineActors(Guid id);
    }
}

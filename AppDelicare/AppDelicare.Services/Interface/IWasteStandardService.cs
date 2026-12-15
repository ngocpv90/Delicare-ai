#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;

namespace AppDelicare.Services.Interface
{
    /// <summary>SCB-4.1 / 4.2: chuẩn hao hụt – chỉ đọc + đề xuất; ghi khi lãnh đạo duyệt (không Thêm / Sửa / Xóa tay).</summary>
    public interface IWasteStandardService
    {
        public Task<IResults<WasteStandardViewModel>> GetAll(WasteStandardSearchRequest request);
        public IResults<WasteStandard> GetAllData();
        public Task<IResult<WasteStandard>> GetById(Guid id);
        public Task<IResult<WasteStandardProposalModel>> GetProposal(string? stage, Guid? ingredientId);
        public Task<IResult<string>> Propose(WasteStandardProposeRequest request);
        public Task<string?> ApplyAsync(Guid businessId, Guid actorUserId, string? proposalJson);
        public Task<string?> DescribeAsync(Guid businessId);
    }
}

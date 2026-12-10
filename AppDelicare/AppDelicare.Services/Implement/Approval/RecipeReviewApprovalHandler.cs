using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;

namespace AppDelicare.Services.Implement.Approval
{
    /// <summary>
    /// CT-1 (D-181 d) – hậu kiểm công thức Bếp trưởng "Áp dụng ngay" (BusinessType RECIPE_REVIEW). Mục duyệt = Phê duyệt › Công thức chế biến
    /// (<c>wf-inbox?type=menu-recipe</c> – mặc định COO). Duyệt = <b>Đồng ý</b> (không đổi dữ liệu); Từ chối = <b>Hoàn tác về bản trước</b>
    /// (<see cref="IRecipeService.UndoApplyCoreAsync"/>). Nội dung (lý do, bản trước, ngày áp dụng) ở ApprovalRequest.ProposalJson – không thêm cột.
    /// </summary>
    public class RecipeReviewApprovalHandler(IUnitOfWork unitOfWork, IServiceProvider services) : IApprovalHandler
    {
        public string BusinessType => RecipeService.ReviewBusinessType;

        public string ScreenId => RecipeService.ScreenId;

        /// <summary>Hoàn tác cần lý do riêng – không duyệt / từ chối hàng loạt.</summary>
        public string? BulkBlockReason => "Hậu kiểm công thức xem từng món (Đồng ý / Hoàn tác).";

        public async Task<string?> BuildPayloadAsync(Guid businessId)
        {
            var recipe = await unitOfWork.RecipeRepository.GetAll().AsNoTracking().FirstOrDefaultAsync(r => r.Id == businessId && !r.IsDeleted);
            return recipe == null ? null : JsonConvert.SerializeObject(new { recipe.Id, recipe.DishId, recipe.VersionCode, recipe.SnapshotJson });
        }

        public async Task<string?> DescribeAsync(Guid businessId)
        {
            var row = await (from r in unitOfWork.RecipeRepository.GetAll()
                             join d in unitOfWork.DishRepository.GetAll() on r.DishId equals d.Id
                             where r.Id == businessId
                             select new { r.VersionCode, d.Name }).FirstOrDefaultAsync();
            return row == null ? null : $"Hậu kiểm công thức {row.VersionCode} – {row.Name} (Bếp trưởng áp dụng ngay)";
        }

        /// <summary>Đồng ý: giữ bản đang áp dụng. Bản đã bị thay / hoàn tác → báo lỗi (không đồng ý trên bản không còn hiệu lực).</summary>
        public Task<string?> ApproveAsync(Guid businessId, Guid actorUserId, string? note)
        {
            var recipe = unitOfWork.RecipeRepository.GetSingle(r => r.Id == businessId && !r.IsDeleted);
            return Task.FromResult(recipe == null || recipe.Status != RecipeStatus.Locked
                ? string.Format(ConstantHelper.Message.RecipeUndoNotActive, recipe?.VersionCode ?? string.Empty)
                : null);
        }

        public Task<string?> RejectAsync(Guid businessId, Guid actorUserId, string note)
            => services.GetRequiredService<IRecipeService>().UndoApplyCoreAsync(businessId, actorUserId, note);

        /// <summary>Người áp dụng hủy hậu kiểm: không đổi công thức (giữ bản đã áp dụng).</summary>
        public Task<string?> CancelAsync(Guid businessId, Guid actorUserId, string reason) => Task.FromResult<string?>(null);

        public Task<ApprovalSummaryModel?> GetSummaryAsync(Guid businessId, ApprovalSummaryContext ctx) => ApprovalSummaries.RecipeReviewAsync(businessId, ctx);
    }
}

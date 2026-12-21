using AppDelicare.Data.Interface;

namespace AppDelicare.Services.Interface
{
    /// <summary>BOT-1.2 (D-62) → BOT-OFF-5 (D-208): trước là ITelegramLinkService; chỉ còn admin gỡ liên kết định danh kênh (Catalog 220).</summary>
    public interface IIdentityLinkService
    {
        Task<IResult<bool>> AdminUnlink(Guid id);
    }
}

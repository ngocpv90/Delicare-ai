using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement.Identity
{
    /// <summary>
    /// BOT-1.2 (D-62) → BOT-OFF-5 (D-208): trước là <c>TelegramLinkService</c> (liên kết Telegram bằng số điện thoại / mã web, token thay mặt người dùng bot).
    /// Bỏ bot Telegram → chỉ còn: admin gỡ liên kết bất kỳ trên màn Định danh (Catalog 220 – cả định danh Zalo khách) và tra định danh theo (mã bot, id ngoài)
    /// cho <see cref="BotEmployeeService"/> (giữ theo D-208 j). Mọi lần gỡ ghi IntegrationLog LINK (CorrelationId = Id định danh).
    /// </summary>
    public class IdentityLinkService(IUnitOfWork unitOfWork, IClock clock) : IIdentityLinkService
    {
        private DatabaseContext Db => unitOfWork.DbContext;

        /// <summary>Catalog 220: admin gỡ liên kết bất kỳ (→ Revoked, kênh ngừng phục vụ).</summary>
        public async Task<IResult<bool>> AdminUnlink(Guid id)
        {
            var identity = await Db.UserExternalIdentity.FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted);
            if (identity == null)
            {
                return Result<bool>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            DateTime now = clock.Now;
            identity.IdentityStatus = MessagingCode.Identity.Revoked;
            unitOfWork.UserExternalIdentityRepository.Update(identity);
            unitOfWork.IntegrationLogRepository.Add(new IntegrationLog
            {
                Id = Guid.NewGuid(), IntegrationChannelId = identity.IntegrationChannelId, DirectionCode = MessagingCode.Log.Link, OperationCode = MessagingCode.Log.OpUnlink,
                CorrelationId = identity.Id.ToString("N"), RequestAt = now, ResponseAt = now, LogStatus = MessagingCode.Log.StatusSuccess,
            });
            await unitOfWork.UserExternalIdentityRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            return Result<bool>.Success(true, ConstantHelper.Message.BotUnlinked);
        }

        /// <summary>Định danh theo mã bot (BotConfiguration đang hoạt động, mọi nhà cung cấp) + id người dùng phía kênh.</summary>
        public static async Task<UserExternalIdentity?> FindIdentityAsync(DatabaseContext db, string botCode, string externalUserId, bool tracking = false)
        {
            string code = botCode.Trim();
            var channel = await (from b in db.BotConfiguration.AsNoTracking()
                                 join c in db.IntegrationChannel.AsNoTracking() on b.IntegrationChannelId equals c.Id
                                 where !b.IsDeleted && !c.IsDeleted && b.BotCode == code && b.BotStatus == MessagingCode.StatusActive && c.ChannelStatus == MessagingCode.StatusActive
                                 select (Guid?)c.Id).FirstOrDefaultAsync();
            if (channel == null)
            {
                return null;
            }
            var q = db.UserExternalIdentity.Where(i => !i.IsDeleted && i.IntegrationChannelId == channel && i.ExternalUserId == externalUserId.Trim());
            return await (tracking ? q : q.AsNoTracking()).FirstOrDefaultAsync();
        }
    }
}

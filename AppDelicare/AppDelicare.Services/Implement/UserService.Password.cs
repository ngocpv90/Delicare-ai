using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using AppDelicare.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>ACC-PW-1 (D-157 d): đổi mật khẩu hộ dựa trên mật khẩu tạm vừa đặt lại.</summary>
    public class ChangePasswordOnBehalfRequest
    {
        public Guid Id { get; set; }
        public string? TempPassword { get; set; }
        public string? NewPassword { get; set; }
        /// <summary>true (mặc định) → lưu dạng mật khẩu tạm hạn <c>Auth:OnBehalfPasswordDays</c> ngày – người dùng bị bắt đổi khi đăng nhập.</summary>
        public bool RequireChangeAtLogin { get; set; } = true;
    }

    /// <summary>ACC-PW-1 (D-157 b): gửi mật khẩu tạm vừa đặt lại qua bot riêng cho người đó (máy chủ kiểm mật khẩu tạm khớp, không lưu).</summary>
    public class SendTempPasswordRequest
    {
        public Guid Id { get; set; }
        public string? TempPassword { get; set; }
    }

    public class ChangePasswordOnBehalfResult
    {
        public bool RequireChangeAtLogin { get; set; }
        /// <summary>Hạn mật khẩu (giờ VN) khi bắt đổi lại.</summary>
        public DateTime? Expires { get; set; }
        public bool NotifiedByBot { get; set; }
    }

    public partial class UserService
    {
        public const int OnBehalfMaxFails = 5;
        public static readonly TimeSpan OnBehalfWindow = TimeSpan.FromMinutes(15);
        public const string OnBehalfAuditAction = "ChangePasswordOnBehalf";

        private sealed class FailCounter { public int Count; public DateTime Since; public DateTime? LockedUntil; }
        private static string FailKey(Guid id) => "ACC-PW-1:fail:" + id.ToString("N");

        private int OnBehalfDays()
        {
            int d = _services.GetService<IConfiguration>()?.GetValue<int?>("Auth:OnBehalfPasswordDays") ?? 7;
            return d is >= 1 and <= 90 ? d : 7;
        }

        /// <summary>Kiểm khóa 5 lần sai / 15 phút; trả thông báo khi đang khóa.</summary>
        private string? OnBehalfLocked(IMemoryCache cache, Guid id)
        {
            if (cache.TryGetValue(FailKey(id), out FailCounter? f) && f!.LockedUntil is { } until && until > _clock.UtcNow)
            {
                int min = Math.Max(1, (int)Math.Ceiling((until - _clock.UtcNow).TotalMinutes));
                return $"Nhập sai mật khẩu tạm quá {OnBehalfMaxFails} lần – tạm khóa thao tác đổi hộ cho tài khoản này {min} phút nữa.";
            }
            return null;
        }

        private void OnBehalfFail(IMemoryCache cache, Guid id)
        {
            DateTime now = _clock.UtcNow;
            var f = cache.TryGetValue(FailKey(id), out FailCounter? old) && old != null && now - old.Since < OnBehalfWindow ? old : new FailCounter { Since = now };
            f.Count++;
            if (f.Count >= OnBehalfMaxFails)
            {
                f.LockedUntil = now.Add(OnBehalfWindow);
            }
            cache.Set(FailKey(id), f, OnBehalfWindow + OnBehalfWindow);
        }

        /// <summary>Kiểm chung cho đổi hộ / gửi bot: quản trị, không phải chính mình, tài khoản đang dùng mật khẩu tạm còn hạn và khớp.</summary>
        private async Task<(User? user, string? error, int code)> CheckTempAsync(Guid id, string? tempPassword, IMemoryCache cache)
        {
            if (!await ActorIsAdminAsync())
            {
                return (null, ConstantHelper.Message.AccountCreateAdminOnly, 403);
            }
            Guid me = _currentActor.RequireActor().UserId;
            if (id == me)
            {
                return (null, "Không đổi hộ cho chính mình – dùng \"Đổi mật khẩu\" ở menu cá nhân.", 400);
            }
            var user = id == Guid.Empty ? null : await _unitOfWork.DbContext.User.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (user == null)
            {
                return (null, ConstantHelper.Message.RecordNotFoundMessage, 404);
            }
            if (OnBehalfLocked(cache, id) is { } locked)
            {
                return (null, locked, 429);
            }
            if (!EncriptFunctionsHelper.IsTemporary(user.PassWord) || EncriptFunctionsHelper.IsTemporaryExpired(user.PassWord, _clock.UtcNow))
            {
                return (null, "Tài khoản không còn dùng mật khẩu tạm còn hạn – bấm \"Đặt lại mật khẩu\" trước.", 400);
            }
            if (string.IsNullOrEmpty(tempPassword) || !EncriptFunctionsHelper.VerifyPassword(tempPassword, user.PassWord, user.UserName, out _))
            {
                OnBehalfFail(cache, id);
                return (null, OnBehalfLocked(cache, id) ?? "Mật khẩu tạm không đúng.", 400);
            }
            return (user, null, 200);
        }

        private static IResult<T> Fail<T>(string message, int code) => new Result<T> { ResponseCode = code, ResponseMessage = message };

        public async Task<IResult<ChangePasswordOnBehalfResult>> ChangePasswordOnBehalf(ChangePasswordOnBehalfRequest request)
        {
            var cache = _services.GetRequiredService<IMemoryCache>();
            var (user, error, code) = await CheckTempAsync(request.Id, request.TempPassword, cache);
            if (user == null)
            {
                return Fail<ChangePasswordOnBehalfResult>(error!, code);
            }
            string pw = request.NewPassword ?? string.Empty;
            var errs = new List<string>();
            if (pw.Length < 8)
            {
                errs.Add("Mật khẩu mới từ 8 ký tự trở lên");
            }
            if (string.Equals(pw, user.UserName, StringComparison.OrdinalIgnoreCase))
            {
                errs.Add("Mật khẩu mới phải khác tên đăng nhập");
            }
            if (pw == request.TempPassword)
            {
                errs.Add("Mật khẩu mới phải khác mật khẩu tạm");
            }
            if (errs.Count > 0)
            {
                return Fail<ChangePasswordOnBehalfResult>(string.Join(", ", errs), 400);
            }
            var actor = _currentActor.RequireActor();
            DateTime? expiresUtc = request.RequireChangeAtLogin ? _clock.UtcNow.AddDays(OnBehalfDays()) : null;
            user.PassWord = expiresUtc is { } e ? EncriptFunctionsHelper.GenerateTemporaryPasswordHash(pw, e) : EncriptFunctionsHelper.GeneratePassword(pw);
            var db = _unitOfWork.DbContext;
            db.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = user.Id, EntityName = nameof(User), Action = OnBehalfAuditAction,
                Changes = $"- Đổi mật khẩu hộ tài khoản {user.UserName}" + (request.RequireChangeAtLogin ? $" – bắt đổi lại khi đăng nhập (hạn {OnBehalfDays()} ngày)" : " – không bắt đổi lại"),
                CreatedDate = _clock.Now, CreatedBy = actor.UserId, IsDeleted = false,
            });
            await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
            cache.Remove(FailKey(user.Id));
            Log.Information("Đổi mật khẩu hộ user {UserId} bởi {Actor}, bắt đổi lại: {Require}", user.Id, actor.UserId, request.RequireChangeAtLogin); // không ghi mật khẩu

            string adminName = await db.User.AsNoTracking().Where(u => u.Id == actor.UserId)
                .Select(u => u.PersonId == null ? u.UserName : db.Person.Where(p => p.Id == u.PersonId).Select(p => p.FullName).FirstOrDefault() ?? u.UserName).FirstOrDefaultAsync() ?? "quản trị";
            int sent = await BusinessNotifier.SafeEnqueueAsync(_services.GetRequiredService<INotificationService>(), new NotificationRequest
            {
                Template = NotificationCatalog.ManualText, UserIds = [user.Id], BotCode = MessagingCode.BotVanHanh,
                Data = new { text = $"🔐 Mật khẩu web của bạn được {adminName} đổi hộ lúc {_clock.Now:HH:mm dd/MM}. Không phải bạn yêu cầu → báo IT ngay." },
                IdempotencyKey = $"ACC_PW_ONBEHALF:{user.Id:N}:{_clock.UtcNow.Ticks}",
            });
            return Result<ChangePasswordOnBehalfResult>.Success(new ChangePasswordOnBehalfResult
            {
                RequireChangeAtLogin = request.RequireChangeAtLogin, Expires = expiresUtc is { } x ? x + (_clock.Now - _clock.UtcNow) : null, NotifiedByBot = sent > 0,
            }, "Đã đổi mật khẩu hộ");
        }

        public async Task<IResult<bool>> SendTempPassword(SendTempPasswordRequest request)
        {
            var cache = _services.GetRequiredService<IMemoryCache>();
            var (user, error, code) = await CheckTempAsync(request.Id, request.TempPassword, cache);
            if (user == null)
            {
                return Fail<bool>(error!, code);
            }
            EncriptFunctionsHelper.TryGetTemporaryExpiry(user.PassWord, out var exp);
            int sent = await BusinessNotifier.SafeEnqueueAsync(_services.GetRequiredService<INotificationService>(), new NotificationRequest
            {
                Template = NotificationCatalog.ManualText, UserIds = [user.Id], BotCode = MessagingCode.BotVanHanh,
                Data = new { text = $"🔐 Mật khẩu web của bạn đã được đặt lại.\nTên đăng nhập: {user.UserName}\nMật khẩu tạm: {request.TempPassword}\nĐổi mật khẩu khi đăng nhập (hạn {exp + (_clock.Now - _clock.UtcNow):HH:mm dd/MM})." },
                IdempotencyKey = $"ACC_PW_TEMP:{user.Id:N}:{exp.Ticks}", Secret = true, // BOT-OFF-2: có mật khẩu → không ghi kênh WEB
            });
            Log.Information("Gửi mật khẩu tạm qua bot cho user {UserId}: {Sent}", user.Id, sent > 0); // không ghi mật khẩu
            return sent > 0
                ? Result<bool>.Success(true, "Đã gửi mật khẩu tạm qua bot")
                : Fail<bool>("Tài khoản chưa liên kết bot – đưa mật khẩu tạm trực tiếp cho người dùng.", 400);
        }
    }
}

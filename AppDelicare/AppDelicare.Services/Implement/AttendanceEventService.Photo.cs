#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// ATT-PHOTO-1 (anh chốt 21/12/2026): ảnh chụp tại chỗ lúc chấm công – chống giả vị trí / chấm hộ. Không thêm bảng, cột:
    /// ảnh lưu ở kho tệp (bảng DocumentFile, khóa <c>AttendanceEvent/&lt;id lần chấm&gt;/photo/&lt;sha&gt;.ext</c>) trong cùng giao dịch với lần chấm.
    /// Xem ảnh: chính nhân viên đó hoặc người có quyền Xem màn Chấm công.
    /// </summary>
    public partial class AttendanceEventService
    {
        private const string PhotoResource = nameof(AttendanceEvent);
        private static readonly string[] PhotoExtensions = [".jpg", ".jpeg", ".png", ".webp"];

        private DocumentStorageOptions PhotoStorage => _services.GetRequiredService<IOptions<DocumentStorageOptions>>().Value;
        private string PhotoRoot => Path.GetFullPath(string.IsNullOrWhiteSpace(PhotoStorage.RootPath) ? "App_Data/DocumentFiles" : PhotoStorage.RootPath);

        private async Task<((byte[] Content, string Extension)? Photo, string? Error)> ReadPhotoAsync(IFormFile? file, bool required)
        {
            if (file == null || file.Length <= 0)
            {
                return (null, required ? ConstantHelper.Message.HrCheckPhotoRequired : null);
            }
            int maxMb = Math.Max(1, PhotoStorage.MaxFileSizeMb);
            if (file.Length > maxMb * 1024L * 1024L)
            {
                return (null, string.Format(ConstantHelper.Message.FileTooLarge, maxMb));
            }
            string ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
            if (!PhotoExtensions.Contains(ext) || !DocumentStorageRules.ContentTypes.ContainsKey(ext))
            {
                return (null, ConstantHelper.Message.HrCheckPhotoInvalid);
            }
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            byte[] content = ms.ToArray();
            return DocumentStorageRules.ContentMatches(ext, content) ? ((content, ext), null) : (null, ConstantHelper.Message.HrCheckPhotoInvalid);
        }

        /// <summary>Ghi tệp + thêm dòng DocumentFile (chưa commit – commit cùng lần chấm). Trả đường dẫn tệp vừa ghi để xóa nếu giao dịch lỗi.</summary>
        private string? StorePhoto(Guid eventId, (byte[] Content, string Extension) photo)
        {
            string key = DocumentStorageRules.BuildKey(PhotoResource, eventId, "photo", DocumentStorageRules.Sha256Hex(photo.Content), photo.Extension);
            string path = DocumentStorageRules.FullPath(PhotoRoot, key);
            string? written = null;
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, photo.Content);
                written = path;
            }
            _unitOfWork.DocumentFileRepository.Add(new DocumentFile
            {
                Id = Guid.NewGuid(), FileName = "cham-cong", FileType = photo.Extension, FileSize = photo.Content.Length, FileNameHas = key,
            });
            return written;
        }

        /// <summary><paramref name="id"/> = mã lần chấm; hoặc <paramref name="assignmentId"/> + <paramref name="checkOut"/> = lần Vào / Ra ca có ảnh gần nhất của ca được phân (bảng công).</summary>
        public async Task<IResult<FileContentModel>> GetPhoto(Guid? id, Guid? assignmentId = null, bool checkOut = false)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                Guid actor = _currentActor.RequireActor().UserId;
                AttendanceEvent? ev = null;
                if (id is { } eventId && eventId != Guid.Empty)
                {
                    ev = await db.AttendanceEvent.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId && !e.IsDeleted);
                }
                else if (assignmentId is { } aid && aid != Guid.Empty)
                {
                    string type = checkOut ? AttendanceEventType.CheckOut : AttendanceEventType.CheckIn;
                    var events = await db.AttendanceEvent.AsNoTracking().Where(e => !e.IsDeleted && e.ShiftAssignmentId == aid && e.EventType == type)
                        .OrderByDescending(e => e.EventAt).ToListAsync();
                    foreach (var e in events) // một ca chỉ vài lần chấm – lấy lần gần nhất có ảnh
                    {
                        string p = DocumentStorageRules.OwnerPrefix(PhotoResource, e.Id);
                        if (await db.DocumentFile.AsNoTracking().AnyAsync(f => !f.IsDeleted && f.FileNameHas != null && f.FileNameHas.StartsWith(p)))
                        {
                            ev = e;
                            break;
                        }
                    }
                    ev ??= events.FirstOrDefault();
                }
                if (ev == null)
                {
                    return Result<FileContentModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var self = await HrRules.ResolveEmployeeAsync(db, actor);
                if (self?.Id != ev.EmployeeId)
                {
                    var perms = await _permissionService.GetAsync(actor);
                    if (!_permissionService.IsAllowed(perms, HrScreen.Attendance, PermissionAction.View))
                    {
                        return Result<FileContentModel>.Fail(string.Format(ConstantHelper.Message.HrNoRightOther, "xem ảnh chấm công", "Chấm công"));
                    }
                }
                string prefix = DocumentStorageRules.OwnerPrefix(PhotoResource, ev.Id);
                var file = await db.DocumentFile.AsNoTracking().Where(f => !f.IsDeleted && f.FileNameHas != null && f.FileNameHas.StartsWith(prefix))
                    .OrderByDescending(f => f.CreatedDate).FirstOrDefaultAsync();
                string? path = file == null ? null : DocumentStorageRules.FullPath(PhotoRoot, file.FileNameHas!);
                if (file == null || path == null || !File.Exists(path))
                {
                    return Result<FileContentModel>.Fail(ConstantHelper.Message.HrCheckPhotoNotFound);
                }
                string ext = file.FileType ?? ".jpg";
                return Result<FileContentModel>.Success(new FileContentModel
                {
                    Content = await File.ReadAllBytesAsync(path), FileName = "cham-cong" + ext,
                    ContentType = DocumentStorageRules.ContentTypes.GetValueOrDefault(ext, "application/octet-stream"),
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetPhoto: ", ex.Message));
                throw;
            }
        }
    }
}

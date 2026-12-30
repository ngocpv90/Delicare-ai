// PORTAL-BV-1 (D-234): bài viết trang khách – soạn, gửi duyệt, ẩn / hiện, chuyên mục; phần công khai trang khách đọc qua RetailPortal/*.
#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;

namespace AppDelicare.Services.Interface
{
    public interface IPortalArticleService
    {
        Task<IResults<PortalArticleRowModel>> GetAll(PortalArticleSearchRequest request);
        Task<IResult<PortalArticleDetailModel>> GetDetail(Guid id);
        /// <summary>Tạo bài (Id trống) hoặc lưu bản đang làm; bài đang hiện chưa có bản sửa → tạo phiên bản mới, khách vẫn thấy bản cũ.</summary>
        Task<IResult<PortalArticleDetailModel>> SaveDraft(PortalArticleSaveRequest request);
        Task<IResult<PortalArticleDetailModel>> Submit(PortalArticleActionRequest request);
        Task<IResult<PortalArticleDetailModel>> Recall(PortalArticleActionRequest request);
        Task<IResult<PortalArticleDetailModel>> SetHidden(PortalArticleActionRequest request);
        /// <summary>Bài chưa từng đăng → xóa bài; bài đã đăng → bỏ bản sửa đang làm (bản khách đang thấy giữ nguyên).</summary>
        Task<IResult<bool>> DeleteDraft(Guid id);
        /// <summary>Kiểm một tệp vừa tải lên (số trang, lỗi) theo quyền sẽ đặt.</summary>
        Task<IResult<PortalArticleFileModel>> GetFileInfo(Guid id, Guid fileId, string? mode);
        Task<FileContentModel?> GetFilePage(Guid id, Guid fileId, string? mode, int page);
        Task<FileContentModel?> GetImage(Guid id, Guid fileId);

        Task<IResults<PortalArticleCategoryModel>> GetCategories();
        Task<IResult<bool>> SaveCategory(PortalArticleCategorySaveRequest request);

        // ───── công khai
        Task<IResult<PublicArticleListModel>> GetPublicList(string? categorySlug, int page, int pageSize);
        Task<IResult<PublicArticleModel>> GetPublicArticle(string? slug);
        Task<FileContentModel?> GetPublicImage(Guid fileId);
        Task<FileContentModel?> GetPublicFilePage(Guid fileId, int page);
        /// <summary>200 = có tệp · 403 = tệp chỉ cho xem · 404 = không có / bài không hiện.</summary>
        Task<(int Status, FileContentModel? File)> GetPublicFile(Guid fileId);
    }
}

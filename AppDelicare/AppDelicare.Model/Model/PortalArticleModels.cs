// PORTAL-BV-1 (D-234): dữ liệu trả về của bài viết trang khách – phần quản trị và phần công khai tách riêng (công khai không có tên tệp gốc, trạng thái, người làm).
#nullable enable
namespace AppDelicare.Model.Model
{
    public class PortalArticleRowModel
    {
        public Guid Id { get; set; }
        public string? Title { get; set; }
        public Guid? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        /// <summary>PUBLISHED / HIDDEN – trống = chưa đăng lần nào.</summary>
        public string? LiveStatus { get; set; }
        /// <summary>DRAFT / PENDING / RETURNED – trống = không có bản đang làm.</summary>
        public string? WorkStatus { get; set; }
        public int FileCount { get; set; }
        /// <summary>Ngày hiển thị của bản đang hiện – trống = chưa đăng.</summary>
        public DateTime? PublishDate { get; set; }
        public string? Slug { get; set; }
        public string? ReturnNote { get; set; }
        public string? ModifiedByName { get; set; }
        public DateTime? ModifiedDate { get; set; }
    }

    public class PortalArticleFileModel
    {
        public Guid FileId { get; set; }
        public string? DisplayName { get; set; }
        public string Mode { get; set; } = "VIEW";
        /// <summary>PDF / Ảnh / Word / Excel.</summary>
        public string? Kind { get; set; }
        public string? Extension { get; set; }
        public long? FileSize { get; set; }
        /// <summary>Số trang xem được (PDF, ảnh); 0 = chỉ tải về.</summary>
        public int PageCount { get; set; }
        public string? Error { get; set; }
    }

    public class PortalArticleVersionModel
    {
        public Guid Id { get; set; }
        public int VersionNo { get; set; }
        public string? Status { get; set; }
        public Guid? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        public string? Title { get; set; }
        public string? Summary { get; set; }
        public string? BodyHtml { get; set; }
        public Guid? CoverFileId { get; set; }
        public DateTime? PublishDate { get; set; }
        public string? ReturnNote { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public string? SubmittedByName { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public string? ApprovedByName { get; set; }
        public List<PortalArticleFileModel> ListFile { get; set; } = [];
    }

    public class PortalArticleDetailModel
    {
        public Guid Id { get; set; }
        public string? Slug { get; set; }
        public bool IsHidden { get; set; }
        public string? LiveStatus { get; set; }
        /// <summary>Dấu nội dung – gửi lại khi lưu / gửi duyệt để phát hiện người khác vừa sửa.</summary>
        public string Stamp { get; set; } = string.Empty;
        /// <summary>Bản đang làm; không có thì là bản đang hiện.</summary>
        public PortalArticleVersionModel Current { get; set; } = new();
        /// <summary>Bản khách đang thấy khi bài có bản sửa.</summary>
        public PortalArticleVersionModel? Live { get; set; }
        /// <summary>Phần nào đổi so với bản đang hiện (tiêu đề, nội dung, tệp, quyền tệp…).</summary>
        public List<string> ListChange { get; set; } = [];
        public Guid? ApprovalRequestId { get; set; }
        public bool CanDecide { get; set; }
        public string? DecideBlockReason { get; set; }
        /// <summary>Có quyền Duyệt bài (được Ẩn / Hiện).</summary>
        public bool CanHide { get; set; }
        public bool CanEdit { get; set; }
    }

    public class PortalArticleCategoryModel
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        public string? Slug { get; set; }
        public int SortOrder { get; set; }
        public string? Status { get; set; }
        public int ArticleCount { get; set; }
    }

    // ───────────── công khai (trang khách, không đăng nhập)

    public class PublicArticleCategoryModel
    {
        public string? Name { get; set; }
        public string? Slug { get; set; }
    }

    public class PublicArticleRowModel
    {
        public string? Slug { get; set; }
        public string? Title { get; set; }
        public string? Summary { get; set; }
        public string? CategoryName { get; set; }
        public string? CategorySlug { get; set; }
        public DateTime? PublishDate { get; set; }
        public string? CoverUrl { get; set; }
        public int FileCount { get; set; }
    }

    public class PublicArticleListModel
    {
        public List<PublicArticleCategoryModel> ListCategory { get; set; } = [];
        public List<PublicArticleRowModel> ListArticle { get; set; } = [];
        public int TotalRecords { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public class PublicArticleFileModel
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        public string? Kind { get; set; }
        public long? FileSize { get; set; }
        public int PageCount { get; set; }
        public bool CanDownload { get; set; }
    }

    public class PublicArticleModel : PublicArticleRowModel
    {
        public string? BodyHtml { get; set; }
        public List<PublicArticleFileModel> ListFile { get; set; } = [];
    }
}

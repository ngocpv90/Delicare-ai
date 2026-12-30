// PORTAL-BV-1 (D-234): yêu cầu của màn Bài viết trang khách.
#nullable enable
namespace AppDelicare.Model.Request.Custom
{
    public class PortalArticleSearchRequest
    {
        public string? SearchText { get; set; }
        public Guid? CategoryId { get; set; }
        /// <summary>DRAFT / PENDING / RETURNED (bản đang làm) · PUBLISHED / HIDDEN (bài đã đăng).</summary>
        public string? Status { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    /// <summary>Lưu nháp. FilesJson = [{ fileId, displayName, mode }] theo thứ tự hiện trên trang.</summary>
    public class PortalArticleSaveRequest
    {
        public Guid? Id { get; set; }
        /// <summary>Dấu nội dung lúc mở bài – khác dấu hiện tại = người khác vừa sửa.</summary>
        public string? Stamp { get; set; }
        public Guid? CategoryId { get; set; }
        public string? Title { get; set; }
        public string? Summary { get; set; }
        public string? BodyHtml { get; set; }
        public Guid? CoverFileId { get; set; }
        public DateTime? PublishDate { get; set; }
        public string? FilesJson { get; set; }
    }

    public class PortalArticleActionRequest
    {
        public Guid Id { get; set; }
        public string? Stamp { get; set; }
        public string? Note { get; set; }
        public bool Hidden { get; set; }
    }

    public class PortalArticleCategorySaveRequest
    {
        public Guid? Id { get; set; }
        public string? Name { get; set; }
        public int SortOrder { get; set; }
        public string? Status { get; set; }
    }
}

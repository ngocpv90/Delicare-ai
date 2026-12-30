namespace AppDelicare.Model.Helper
{
    /// <summary>PORTAL-BV-1 (D-234): mã dùng chung của bài viết trang khách (/tin-tuc).</summary>
    public static class PortalArticleCodes
    {
        /// <summary>ApprovalRequest.BusinessType; BusinessId = PortalArticleVersion.Id. Quyền duyệt + Ẩn / Hiện = mục <c>#/wf-inbox?type=sal-portal-article</c> (SAL-HEAD, COO).</summary>
        public const string BusinessType = "PORTAL_ARTICLE";

        /// <summary>Mã quyền riêng của bài viết – tab "Bài viết" trong màn Nội dung trang khách (#/sal-portal-content).</summary>
        public const string Screen = "sal-portal-article";
        public const string HostScreen = "sal-portal-content";

        public const string Draft = "DRAFT";
        public const string Pending = "PENDING";
        public const string Returned = "RETURNED";
        public const string Published = "PUBLISHED";
        public const string Superseded = "SUPERSEDED";

        /// <summary>Bộ lọc danh sách: bài đang ẩn (không phải trạng thái phiên bản).</summary>
        public const string Hidden = "HIDDEN";

        /// <summary>Bản đang làm – mỗi bài tối đa một.</summary>
        public static readonly string[] Working = [Draft, Pending, Returned];

        public const string ModeView = "VIEW";
        public const string ModeDownload = "DOWNLOAD";

        public const string CategoryActive = "Active";
        public const string CategoryInactive = "Inactive";

        /// <summary>Nhóm tệp trong DocumentFile: ảnh của bài (đại diện, chèn giữa bài) và tệp đính kèm.</summary>
        public const string FileCategoryPhoto = "photo";
        public const string FileCategoryAttach = "other";

        /// <summary>Kết quả lưu khi bài đã bị người khác sửa (màn soạn giữ nguyên nội dung đang gõ).</summary>
        public const int Conflict = 409;

        /// <summary>Đường dẫn ảnh lưu trong BodyHtml (chuẩn hóa ở máy chủ).</summary>
        public const string ImagePath = "/api/RetailPortal/ArticleImage?id=";

        public static string StatusName(string? status) => status switch
        {
            Draft => "Nháp",
            Pending => "Chờ duyệt",
            Returned => "Trả lại",
            Published => "Đang hiện",
            Superseded => "Bản cũ",
            Hidden => "Đã ẩn",
            _ => string.Empty,
        };

        public static string ModeName(string? mode) => mode == ModeDownload ? "Cho xem và tải về" : "Chỉ cho xem";
    }
}

namespace AppDelicare.Model.Helper
{
    /// <summary>PORTAL-CONTENT-1 (2026-12-08): các phần nội dung của trang khách lẻ (PortalContent.SectionKey).</summary>
    public static class PortalSections
    {
        public const string Company = "COMPANY";
        public const string Hero = "HERO";
        public const string Highlights = "HIGHLIGHTS";
        public const string Steps = "STEPS";
        public const string About = "ABOUT";
        public const string MenuNote = "MENU_NOTE";
        public const string Policy = "POLICY";
        /// <summary>Chữ trên các trang (tiêu đề khối trang chủ, trang Sản phẩm, trang Liên hệ…) – PORTAL-CONTENT-2.</summary>
        public const string Texts = "TEXTS";

        /// <summary>Phần chỉ có 1 dòng (POLICY: nhiều dòng – 1 dòng / chính sách).</summary>
        public static readonly string[] Single = [Company, Hero, Highlights, Steps, About, MenuNote, Texts];
        public static readonly string[] All = [.. Single, Policy];

        public const string Active = "Active";
        public const string Inactive = "Inactive";
        public static readonly string[] Statuses = [Active, Inactive];
    }

    /// <summary>PORTAL-CONTENT-1: thông báo tiếng Việt của màn Nội dung trang khách.</summary>
    public static class PortalContentMessage
    {
        public const string SectionInvalid = "Phần nội dung chưa đúng.";
        public const string SectionExists = "Phần \"{0}\" đã có nội dung – hãy sửa phần đó thay vì thêm mới.";
        public const string SectionChanged = "Không đổi được loại phần nội dung của dòng đã lưu.";
        public const string ContentInvalid = "Nội dung chưa đúng định dạng – vui lòng tải lại trang và nhập lại.";
        public const string FieldRequired = "Vui lòng nhập \"{0}\".";
        public const string ListRequired = "\"{0}\" cần ít nhất {1} mục.";
        public const string ListTooLong = "\"{0}\" tối đa {1} mục.";
        public const string ItemRequired = "Mục {1} của \"{0}\" chưa có tiêu đề.";
        public const string ZaloInvalid = "Zalo: nhập số điện thoại Zalo (vd. 0934 660 640) hoặc đường dẫn https://zalo.me/….";
        public const string EmailInvalid = "Email chưa đúng.";
        public const string PhoneInvalid = "Số điện thoại chưa đúng.";
        public const string PolicyTitleRequired = "Vui lòng nhập tên chính sách.";
        public const string SlugInvalid = "Đường dẫn chỉ gồm chữ thường không dấu, số và dấu gạch ngang (vd. chinh-sach-giao-hang).";
        public const string SlugTaken = "Đường dẫn \"{0}\" đã dùng cho chính sách khác.";
        public const string StatusInvalid = "Trạng thái chưa đúng (Đang hiển thị hoặc Đang ẩn).";
    }
}

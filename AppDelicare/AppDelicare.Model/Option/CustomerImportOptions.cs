namespace AppDelicare.Model.Option
{
    /// <summary>
    /// CUST-1.B (D-205 k): nhập khách hàng từ Excel. Mục cấu hình <c>CustomerImport</c> (CONFIG_KEYS).
    /// </summary>
    public sealed class CustomerImportOptions
    {
        public const string Section = "CustomerImport";

        /// <summary>Dung lượng tối đa của file .xlsx (MB).</summary>
        public int MaxFileMb { get; set; } = 5;

        /// <summary>Số khách tối đa một lần nhập.</summary>
        public int MaxCustomers { get; set; } = 2000;

        /// <summary>Trên số khách này thì xác nhận nhập chạy nền (hàng đợi trong WebApi – Q3 anh duyệt 18/12), có tiến độ.</summary>
        public int BackgroundThreshold { get; set; } = 200;

        /// <summary>Kết quả kiểm tra giữ trong bộ nhớ máy chủ (phút) – quá hạn phải tải file lên lại.</summary>
        public int ExpireMinutes { get; set; } = 60;
    }
}

namespace AppDelicare.Model.Option
{
    /// <summary>
    /// CUST-1.A (D-205 i): tra cứu mã số thuế khi tạo khách doanh nghiệp. Mục cấu hình <c>TaxCodeLookup</c> (CONFIG_KEYS).
    /// Chưa chọn nhà cung cấp → chỉ có bản stub (không gọi API ngoài). Mặc định TẮT; bật để thử giao diện thì stub trả dữ liệu [DEMO].
    /// </summary>
    public sealed class TaxCodeLookupOptions
    {
        public const string Section = "TaxCodeLookup";

        /// <summary>Bật nút Tra cứu MST trên form khách hàng.</summary>
        public bool Enabled { get; set; }

        /// <summary>Nhà cung cấp – hiện chỉ có "Stub" (PROPOSED – anh chọn nhà cung cấp thật).</summary>
        public string Provider { get; set; } = "Stub";
    }
}

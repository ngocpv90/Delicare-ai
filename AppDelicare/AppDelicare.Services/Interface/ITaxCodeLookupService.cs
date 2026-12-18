using AppDelicare.Model.Model;

namespace AppDelicare.Services.Interface
{
    /// <summary>CUST-1.A (D-205 i): tra cứu thông tin doanh nghiệp theo MST. Chưa chọn nhà cung cấp – chỉ có <c>TaxCodeLookupService</c> (stub).</summary>
    public interface ITaxCodeLookupService
    {
        /// <summary>Cấu hình TaxCodeLookup:Enabled.</summary>
        bool Enabled { get; }
        /// <summary>null = không tìm thấy.</summary>
        Task<TaxCodeLookupModel?> LookupAsync(string taxCode);
    }
}

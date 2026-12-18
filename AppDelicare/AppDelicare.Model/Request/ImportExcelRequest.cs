using Microsoft.AspNetCore.Http;

namespace AppDelicare.Model.Request
{
    public class ImportExcelRequest
    {
        public string? TableName { get; set; }
        public IFormFile? File { get; set; }
        /// <summary>KH-TEST-1.3 (D-199 h – T8): nhập từ trang khách – chỉ nhận dòng của khách này (ImportExcel/ImportCustomer).</summary>
        public Guid? CustomerId { get; set; }
        /// <summary>KH-TEST-1.3 (T8): xem trước – kiểm như ghi thật rồi hoàn tác.</summary>
        public bool DryRun { get; set; }
    }
}

using Microsoft.AspNetCore.Http;

namespace AppDelicare.Model.Request.Custom
{
    /// <summary>CUST-1.B: bước Tải lên & kiểm tra (Customer/ImportValidate).</summary>
    public class CustomerImportRequest
    {
        public IFormFile? File { get; set; }
    }

    /// <summary>CUST-1.B: bước Xác nhận nhập (Customer/ImportCommit). Mode: SKIP (mặc định) / UPDATE khách đã tồn tại.</summary>
    public class CustomerImportCommitRequest
    {
        public Guid ImportId { get; set; }
        public string? Mode { get; set; }
        /// <summary>File còn lỗi → chỉ nhập các khách hợp lệ.</summary>
        public bool OnlyValid { get; set; }
    }
}

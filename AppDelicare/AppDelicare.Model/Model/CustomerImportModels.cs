namespace AppDelicare.Model.Model
{
    /// <summary>CUST-1.B (D-205 k): 1 lỗi của file nhập – sheet / dòng / cột / thông báo.</summary>
    public class CustomerImportErrorModel
    {
        public string Sheet { get; set; } = string.Empty;
        public int Row { get; set; }
        public string? Column { get; set; }
        public string Message { get; set; } = string.Empty;
        /// <summary>Mã tham chiếu của khách (nối 3 sheet).</summary>
        public string? Ref { get; set; }
    }

    /// <summary>Dòng xem trước (khách hợp lệ).</summary>
    public class CustomerImportPreviewModel
    {
        public string Ref { get; set; } = string.Empty;
        public int Row { get; set; }
        public string? Name { get; set; }
        public string? TaxCode { get; set; }
        public string? CustomerType { get; set; }
        public int ContactCount { get; set; }
        public int LocationCount { get; set; }
        /// <summary>MST / CCCD đã có trong hệ thống (không là lỗi – Bỏ qua / Cập nhật khi xác nhận).</summary>
        public bool Existing { get; set; }
        public string? ExistingCode { get; set; }
        public string? ExistingName { get; set; }
    }

    /// <summary>Kết quả bước Tải lên & kiểm tra (giữ theo ImportId trong bộ nhớ máy chủ, hết hạn sau ExpireMinutes).</summary>
    public class CustomerImportCheckModel
    {
        public Guid ImportId { get; set; }
        public string? FileName { get; set; }
        public int Total { get; set; }
        public int Valid { get; set; }
        public int Error { get; set; }
        public int Existing { get; set; }
        public DateTime ExpiresAt { get; set; }
        /// <summary>Số khách vượt ngưỡng này → xác nhận nhập chạy nền.</summary>
        public int BackgroundThreshold { get; set; }
        public List<CustomerImportErrorModel> ListError { get; set; } = [];
        /// <summary>20 khách hợp lệ đầu tiên.</summary>
        public List<CustomerImportPreviewModel> ListPreview { get; set; } = [];
    }

    /// <summary>Tiến độ / kết quả xác nhận nhập + 1 dòng Lịch sử nhập.</summary>
    public class CustomerImportStatusModel
    {
        public Guid ImportId { get; set; }
        public string? FileName { get; set; }
        public string? UserName { get; set; }
        /// <summary>Checked (đã kiểm, chưa nhập) · Queued · Running · Done · Failed.</summary>
        public string Status { get; set; } = "Checked";
        public string? Mode { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? FinishedAt { get; set; }
        public int Total { get; set; }
        public int ToProcess { get; set; }
        public int Processed { get; set; }
        public int Created { get; set; }
        public int Updated { get; set; }
        public int Skipped { get; set; }
        public int Failed { get; set; }
        public int CheckError { get; set; }
        public List<CustomerImportErrorModel> ListFailed { get; set; } = [];
    }
}

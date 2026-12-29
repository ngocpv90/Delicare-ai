namespace AppDelicare.Model.Option
{
    /// <summary>NAP-1 (D-223): nhập dữ liệu gốc bằng bộ mẫu 23 bảng – section <c>MasterImport</c>.</summary>
    public sealed class MasterImportOptions
    {
        public const string Section = "MasterImport";

        /// <summary>Đang trong lần nạp đầu. Tắt → màn Nhập dữ liệu gốc không nạp được hợp đồng, giá suất, công thức, giá NCC, tồn đầu kỳ, khay hộp (kiểm ở máy chủ).</summary>
        public bool InitialLoadEnabled { get; set; }

        /// <summary>Dung lượng tối đa của tệp .xlsx (MB) – nginx MAX_UPLOAD_MB phải lớn hơn.</summary>
        public int MaxFileMb { get; set; } = 20;

        /// <summary>Nhãn môi trường trên màn; trống = Production → "Hệ thống chạy thật", còn lại → "Bản thử".</summary>
        public string? EnvironmentLabel { get; set; }

        /// <summary>Giá NCC lệch hơn số % này so với giá thấp nhất / cao nhất của NCC khác (cùng nguyên liệu, quy về ĐVT kho) → cần xác nhận + lý do.</summary>
        public decimal PriceDeviationPct { get; set; } = 50m;

        /// <summary>Hao hụt lớn hơn 0 và nhỏ hơn số % này → cần xác nhận (nghi gõ 0,15 thay vì 15).</summary>
        public decimal WasteSuspectBelowPct { get; set; } = 1m;

        /// <summary>Kết quả kiểm tra giữ trong bộ nhớ để xem theo trang (phút); hết hạn tự kiểm lại từ tệp đã lưu.</summary>
        public int CheckCacheMinutes { get; set; } = 30;
    }
}

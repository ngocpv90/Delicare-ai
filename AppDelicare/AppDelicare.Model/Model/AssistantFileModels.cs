namespace AppDelicare.Model.Model
{
    /// <summary>AI-29.1 (D-216): thông tin tệp người dùng đính cho trợ lý (không nội dung tệp).</summary>
    public class AssistantFileInfoModel
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public long Size { get; set; }
        public DateTime UploadedAt { get; set; }
        /// <summary>Tự xóa lúc này (D-216 i: 7 ngày).</summary>
        public DateTime ExpiresAt { get; set; }
        public int Sheets { get; set; }
        public int Rows { get; set; }
        public int Formulas { get; set; }
        public List<string> MaskedColumns { get; set; } = [];
        public List<string> SensitiveColumns { get; set; } = [];
        public bool SensitiveOk { get; set; }
        public bool HasMarked { get; set; }
        public List<string> Notes { get; set; } = [];
        /// <summary>Thời gian đọc tệp (ms).</summary>
        public long ReadMs { get; set; }
    }

    /// <summary>AI-29.4 – 29.6: chạy 1 kịch bản trên tệp (máy chủ tính, không dùng AI). Scenario: loi · doi-soat · lai.</summary>
    public class AssistantFileAnalyzeRequest
    {
        public string? FileId { get; set; }
        public string? Scenario { get; set; }
        /// <summary>Tháng yyyy-MM (trống = tháng của tệp / tháng này).</summary>
        public string? Month { get; set; }
        /// <summary>Kịch bản 3: tháng so sánh (trống = tháng trước).</summary>
        public string? PrevMonth { get; set; }
        /// <summary>Kịch bản 2: người dùng xác nhận ghép tên khách trong tệp → mã khách hệ thống.</summary>
        public Dictionary<string, string>? Map { get; set; }
    }

    public class AssistantFileAnswerRow
    {
        public string Issue { get; set; } = string.Empty;
        /// <summary>Sheet!Ô (có thể là vùng).</summary>
        public string? Cell { get; set; }
        public string? Current { get; set; }
        public string? Proposed { get; set; }
        public string? Basis { get; set; }
        /// <summary>Chắc chắn · Nghi vấn · Cần hỏi thêm – máy chủ gán.</summary>
        public string? Level { get; set; }
        public decimal? Amount { get; set; }
    }

    public class AssistantFileTaskModel
    {
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    public class AssistantFileAskModel
    {
        public string FileName { get; set; } = string.Empty;
        public string? SuggestCode { get; set; }
        public string? SuggestName { get; set; }
        public decimal FileAmount { get; set; }
    }

    /// <summary>Câu trả lời dạng thẻ cho 1 kịch bản – số do máy chủ tính (D-216 c); AI chỉ thêm nhận định khi người dùng bấm "Phân tích thêm".</summary>
    public class AssistantFileAnswerModel
    {
        public string Scenario { get; set; } = string.Empty;
        public string? FileId { get; set; }
        public string? FileName { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Lead { get; set; }
        /// <summary>Lưu ý ngay dưới tiêu đề (ngày tạm tính, sổ thiếu, chi phí = 0…).</summary>
        public List<string> Notes { get; set; } = [];
        /// <summary>loi: Vấn đề · Đang ghi · Đề xuất · Mức; doi-soat / lai: Nguyên nhân · Lệch / Ảnh hưởng · Căn cứ · Mức.</summary>
        public string Layout { get; set; } = "loi";
        public List<AssistantFileAnswerRow> Rows { get; set; } = [];
        public AssistantFileAnswerRow? Total { get; set; }
        public string Source { get; set; } = string.Empty;
        public string? NextStep { get; set; }
        public string? OpenLink { get; set; }
        public string? OpenLabel { get; set; }
        public bool Marked { get; set; }
        public List<AssistantFileTaskModel> Tasks { get; set; } = [];
        public List<AssistantFileAskModel> Asks { get; set; } = [];
        public decimal? Diff { get; set; }
        public decimal? Unexplained { get; set; }
        /// <summary>Bất biến tổng nguyên nhân + chưa giải thích = số lệch (máy chủ kiểm trước khi trả).</summary>
        public bool? InvariantOk { get; set; }
        public long Ms { get; set; }
    }
}

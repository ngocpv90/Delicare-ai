namespace AppDelicare.Model.Model
{
    /// <summary>FE-E.2 (D-65): 1 mã QR do máy chủ vẽ (SVG) – Common/GetQrBatch.</summary>
    public class QrCodeModel
    {
        public string Text { get; set; } = string.Empty;
        public string? Svg { get; set; }
        /// <summary>Lỗi của riêng mục này (nội dung rỗng / quá dài) – các mục khác vẫn trả.</summary>
        public string? Error { get; set; }
    }

    public class QrBatchRequest
    {
        /// <summary>Nội dung cần vẽ (≤ 200 mục, mỗi mục ≤ 512 ký tự).</summary>
        public List<string> ListText { get; set; } = [];
    }
}

namespace AppDelicare.Services.Implement
{
    public static partial class PurchaseSlipRules
    {
        /// <summary>MH-1.4 (D-217 c): nguồn lập phiếu → nhãn trong ghi chú phiếu ("Phiếu mua (Theo tuần) – …"); màn Mua hàng đọc lại cột "Lập từ".</summary>
        public static readonly IReadOnlyDictionary<string, string> SourceNames = new Dictionary<string, string>
        {
            ["WEEK"] = "Theo tuần",
            ["DAY"] = "Theo ngày",
            ["HAND"] = "Lập tay",
            ["REQ"] = "Từ đề nghị kho",
        };

        public static string SourceTag(string? source) => source != null && SourceNames.TryGetValue(source, out var n) ? $" ({n})" : string.Empty;

        /// <summary>Đọc nguồn từ ghi chú phiếu (phiếu cũ → null).</summary>
        public static string? SourceOf(string? note) => note == null ? null : SourceNames.FirstOrDefault(x => note.StartsWith($"Phiếu mua ({x.Value})", StringComparison.Ordinal)).Key;
    }
}

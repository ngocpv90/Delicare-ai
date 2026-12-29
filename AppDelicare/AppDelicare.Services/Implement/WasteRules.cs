namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// BIZ-1.1 (D-77 a, anh chốt 2026-11-23 – thay chốt T14.1 "× (1 + hao hụt %)"): hao hụt 2 tầng, công thức CHIA như file vận hành thật (W3):
    /// <list type="bullet">
    /// <item>Định lượng tinh = <c>RecipeLine.Quantity</c> (sau chế biến).</item>
    /// <item>Sau sơ chế = tinh ÷ (1 − % hao hụt chế biến), % chế biến = <c>RecipeLine.ExpectedWasteRate</c> (theo dòng / phương pháp).</item>
    /// <item>Trước sơ chế (lượng mua) = sau sơ chế ÷ (1 − % hao hụt sơ chế), % sơ chế = <c>RecipeLine.WastePercent</c>, trống = <c>Ingredient.StandardWastePercent</c>.</item>
    /// </list>
    /// Kiểm chứng: Thịt hầm đậu đỏ 70 g, chế biến 35 %, sơ chế 5 % → sau sơ chế 107,7 g, lượng mua 113,4 g / suất.
    /// Một chỗ tính dùng chung: MRP, nguyên liệu của mẻ, giữ chỗ / phiếu xuất theo định mức, giá vốn công thức (giá thành chuẩn).
    /// % ngoài [0, 100) bị bỏ qua (coi 0) – nhập liệu đã chặn ở RecipeLine / Ingredient / nhập Excel.
    /// </summary>
    public static class WasteRules
    {
        private static decimal Pct(decimal? p) => p is { } v && v > 0m && v < 100m ? v : 0m;

        /// <summary>DLM-2 (D-230 d): tỷ lệ nở lớn nhất hiểu được (500 = nở 5 lần).</summary>
        public const decimal MaxSwellPercent = 500m;

        private const decimal SwellMark = 1000m;

        /// <summary>
        /// DLM-2 (D-230 d): đồ khô nở khi nấu (gạo, bún khô, miến) khai <c>RecipeLine.YieldPercent</c> thay cho hao hụt nấu – 230 = 1 kg khô ra 2,3 kg chín.
        /// Trả % nấu dùng chung cho mọi phép tính: có tỷ lệ nở (&gt; 100) → mã riêng −(1000 + tỷ lệ nở); không có → % hao hụt nấu như trước (số âm / ≥ 100 nhập sai vẫn bị bỏ qua).
        /// </summary>
        public static decimal? CookPct(decimal? cookPct, decimal? yieldPct) => yieldPct is { } y && y > 100m && y <= MaxSwellPercent ? -(SwellMark + y) : cookPct;

        private static decimal Cook(decimal? p) => p is { } v && v < -(SwellMark + 100m) && v >= -(SwellMark + MaxSwellPercent) ? 100m + SwellMark + v : Pct(p);

        /// <summary>Lượng sau sơ chế (trước chế biến) từ định lượng tinh. mã nở khi nấu (<see cref="CookPct"/>).</summary>
        public static decimal AfterPrep(decimal net, decimal? cookPct) => net / (1m - Cook(cookPct) / 100m);

        /// <summary>Lượng mua (trước sơ chế) từ định lượng tinh.</summary>
        public static decimal Gross(decimal net, decimal? prepPct, decimal? cookPct) => AfterPrep(net, cookPct) / (1m - Pct(prepPct) / 100m);
    }
}

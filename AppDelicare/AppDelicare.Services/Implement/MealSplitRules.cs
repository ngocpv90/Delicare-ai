namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// MKT-1 (D-227 c): MỘT quy tắc chia số suất cả bữa (của 1 điểm giao, 1 ngày, 1 suất hợp đồng) giữa menu mặc định và menu thêm – dùng cho mọi đường sửa số
    /// (ô bữa / ô tổng của Đăng ký suất tuần, việc của tôi, khách nhắn Zalo, bot / agent, chép tuần trước, sửa ô menu thêm khi đã đổi toàn bộ).
    /// Suy từ dữ liệu, không thêm cột: mặc định = 0 và bữa có menu thêm → khách đã đổi <b>toàn bộ</b>.
    /// <list type="bullet">
    /// <item>Đổi toàn bộ: số mới (tăng hay giảm) chia cho các menu thêm theo tỉ lệ; một menu → vào menu đó; phần dư vào menu nhiều suất nhất. Mặc định giữ 0.</item>
    /// <item>Đổi một phần (mặc định &gt; 0) – tăng: phần thêm vào mặc định, menu thêm giữ nguyên.</item>
    /// <item>Giảm: giữ cách đang chạy (DKT-3.1b) – trừ mặc định trước; tổng nhỏ hơn số menu thêm → menu thêm giảm theo tỉ lệ (làm tròn xuống), phần lẻ vào mặc định.</item>
    /// </list>
    /// </summary>
    public static class MealSplitRules
    {
        public sealed record Split(decimal Default, decimal[] Extras, bool FullSwitch);

        /// <param name="defaultQty">Số hiện tại của menu mặc định (0 khi không có hàng mặc định).</param>
        /// <param name="extras">Số hiện tại của từng menu thêm (giữ thứ tự – kết quả cùng thứ tự).</param>
        /// <param name="total">Số cả bữa mới (≥ 0).</param>
        /// <param name="hasDefault">Bữa có hàng mặc định không (false = mọi suất phải vào menu thêm).</param>
        public static Split Distribute(decimal defaultQty, IReadOnlyList<decimal> extras, decimal total, bool hasDefault = true)
        {
            total = Math.Max(0m, total);
            decimal extraSum = extras.Sum();
            bool full = extras.Count > 0 && extraSum > 0 && (!hasDefault || defaultQty <= 0);
            if (full)
            {
                return new Split(0m, Proportional(total, extras), true);
            }
            if (!hasDefault)
            {
                // Không có hàng mặc định, menu thêm đều 0 → dồn vào menu thêm đầu tiên.
                var only = new decimal[extras.Count];
                if (only.Length > 0)
                {
                    only[0] = total;
                }
                return new Split(0m, only, false);
            }
            if (total >= extraSum)
            {
                return new Split(total - extraSum, [.. extras], false);
            }
            var shares = extras.Select(e => extraSum > 0 ? Math.Floor(total * e / extraSum) : 0m).ToArray();
            return new Split(total - shares.Sum(), shares, false);
        }

        /// <summary>
        /// Số cả bữa → từng dòng đơn của bữa đó (bot / agent báo theo loại suất): dòng mặc định = lựa chọn trống / 1, còn lại là menu thêm. Trả (Id dòng, số mới) theo thứ tự vào.
        /// </summary>
        public static List<(Guid Id, decimal Quantity)> SplitLines(IReadOnlyList<(Guid Id, int? OptionNo, decimal Quantity)> lines, decimal total)
        {
            if (lines.Count == 0)
            {
                return [];
            }
            int defIndex = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].OptionNo is null or <= 1)
                {
                    defIndex = i;
                    break;
                }
            }
            var extraIdx = Enumerable.Range(0, lines.Count).Where(i => i != defIndex).ToList();
            var split = Distribute(defIndex >= 0 ? lines[defIndex].Quantity : 0m, extraIdx.Select(i => lines[i].Quantity).ToList(), total, defIndex >= 0);
            var result = lines.Select(l => (l.Id, l.Quantity)).ToList();
            if (defIndex >= 0)
            {
                result[defIndex] = (lines[defIndex].Id, split.Default);
            }
            for (int e = 0; e < extraIdx.Count; e++)
            {
                result[extraIdx[e]] = (lines[extraIdx[e]].Id, split.Extras[e]);
            }
            return result;
        }

        /// <summary>Chia <paramref name="total"/> theo tỉ lệ <paramref name="weights"/> (làm tròn xuống), phần dư vào phần tử nhiều nhất (đầu tiên nếu bằng nhau).</summary>
        public static decimal[] Proportional(decimal total, IReadOnlyList<decimal> weights)
        {
            var result = new decimal[weights.Count];
            if (result.Length == 0)
            {
                return result;
            }
            decimal sum = weights.Sum();
            int top = 0;
            for (int i = 0; i < weights.Count; i++)
            {
                result[i] = sum > 0 ? Math.Floor(total * weights[i] / sum) : 0m;
                if (weights[i] > weights[top])
                {
                    top = i;
                }
            }
            result[top] += total - result.Sum();
            return result;
        }
    }
}

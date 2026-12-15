using System.Text.Json;

namespace AppDelicare.Tests.Integration
{
    /// <summary>
    /// LOTX-1 (D-197 e): hàng tươi / sơ chế phải quét tem lô trước khi ghi sổ phiếu xuất. Test không nhằm vào việc quét dùng helper này:
    /// quét đúng lô gợi ý của mọi dòng chưa xác nhận rồi ghi sổ (phiếu còn Nháp).
    /// </summary>
    public static class IssueScanTestHelpers
    {
        /// <summary><paramref name="detail"/> = kết quả <c>MaterialIssueDetailModel</c> (có <c>materialIssue</c>, <c>listLine</c>). Trả chi tiết sau ghi sổ.</summary>
        public static async Task<JsonElement> ScanAllAndPostAsync(this HttpClient c, JsonElement detail)
        {
            var issue = detail.GetProperty("materialIssue");
            Guid id = issue.GetProperty("id").GetGuid();
            if (issue.GetProperty("status").GetString() != "Draft")
            {
                return detail; // đã ghi sổ (không có hàng tươi chưa quét)
            }
            foreach (var lot in detail.GetProperty("listLine").EnumerateArray()
                .Where(l => l.TryGetProperty("lotNumber", out var n) && n.ValueKind == JsonValueKind.String
                    && !(l.TryGetProperty("lotConfirmed", out var ok) && ok.ValueKind == JsonValueKind.True))
                .Select(l => l.GetProperty("lotNumber").GetString()!).Distinct().ToList())
            {
                (await c.PostFormAsync("/api/MaterialIssue/ScanLot", ("Id", id), ("Code", lot))).Ok();
            }
            return (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", id))).Ok();
        }
    }
}

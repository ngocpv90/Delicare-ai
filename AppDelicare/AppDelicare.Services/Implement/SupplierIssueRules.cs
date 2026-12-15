using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-1.3 / D-163 d (N3 – vấn đề UAT-E2E #7, #24): <b>một hàm dùng chung</b> lập sự cố nhà cung cấp từ nhận hàng – dùng cho GoodsReceipt/Post (dòng không đạt /
    /// nhận có điều kiện), QcInspection/Conclude (QA kết luận Không đạt cả phiếu – trước đây không ghi sổ nên không có sự cố), nhận hàng tự Không đạt theo nhiệt độ
    /// vùng loại và nhận thiếu so với đặt (SHORTAGE). Không trùng: phiếu nhập đã có sự cố cùng nhóm (chất lượng / nhiệt độ – hoặc giao thiếu) chưa đóng → trả lại sự cố đó.
    /// Gọi TRONG giao dịch của người gọi (chỉ Add vào UnitOfWork, người gọi commit). FE chỉ báo "đã lập sự cố" khi máy chủ trả mã sự cố.
    /// </summary>
    public static class SupplierIssueRules
    {
        public const string IssueTypeShortage = "SHORTAGE";
        private static readonly string[] QualityGroup = [ReceivingCode.IssueTypeQuality, ReceivingCode.IssueTypeTemperature];

        /// <summary>Nhóm loại sự cố để chống trùng: QUALITY + TEMPERATURE cùng một nhóm; loại khác là nhóm riêng.</summary>
        public static string[] GroupOf(string type) => QualityGroup.Contains(type) ? QualityGroup : [type];

        /// <summary>Tên tiếng Việt của loại sự cố lập từ nhận hàng (khớp ReferenceLists:SupplierIssueType trong appsettings).</summary>
        public static string? TypeName(string? type) => type switch
        {
            ReceivingCode.IssueTypeQuality => "Chất lượng",
            ReceivingCode.IssueTypeTemperature => "Nhiệt độ",
            IssueTypeShortage => "Giao thiếu",
            _ => type,
        };

        private static readonly string[] SeverityOrder = ["Low", ReceivingCode.SeverityMedium, ReceivingCode.SeverityHigh, "Critical"];

        /// <summary>QA2-E14-1: nối mô tả mới vào sự cố đang mở (không trùng câu đã có), nâng mức độ, Nhiệt độ → Chất lượng khi có lỗi chất lượng.</summary>
        public static void Append(SupplierIssue row, string type, string severity, string description, DateTime now)
        {
            string text = description.Trim();
            string old = row.Description ?? string.Empty;
            if (text.Length != 0 && !old.Contains(text, StringComparison.Ordinal))
            {
                string merged = string.IsNullOrWhiteSpace(old) ? text : $"{old}\n{now:dd/MM HH:mm} – {text}";
                row.Description = merged.Length > 2000 ? "…" + merged[^1999..] : merged;
            }
            if (Array.IndexOf(SeverityOrder, severity) > Array.IndexOf(SeverityOrder, row.Severity))
            {
                row.Severity = severity;
            }
            if (type == ReceivingCode.IssueTypeQuality && row.IssueType == ReceivingCode.IssueTypeTemperature)
            {
                row.IssueType = ReceivingCode.IssueTypeQuality;
            }
        }

        /// <param name="receiptId">Phiếu nhập (null = sự cố gắn đơn mua – vd giao thiếu mà lần này không nhận dòng nào của đơn đó).</param>
        /// <returns>(Id sự cố, true nếu vừa lập).</returns>
        public static async Task<(Guid Id, bool Created)> EnsureAsync(IUnitOfWork uow, Guid supplierId, Guid? purchaseOrderId, Guid? receiptId, string type, string severity,
            string description, DateTime now, int dueDays)
        {
            var db = uow.DbContext;
            var group = GroupOf(type);
            var open = await db.SupplierIssue.Where(s => !s.IsDeleted && s.SupplierId == supplierId && group.Contains(s.IssueType!)
                    && (receiptId != null ? s.GoodsReceiptId == receiptId : s.GoodsReceiptId == null && s.PurchaseOrderId == purchaseOrderId)
                    && s.IssueStatus != SupplierIssueStatus.Closed && s.IssueStatus != SupplierIssueStatus.Resolved)
                .Select(s => (Guid?)s.Id).FirstOrDefaultAsync();
            // Cùng giao dịch nhưng chưa commit (vd Post vừa Add) – tìm trong bộ nhớ.
            open ??= db.ChangeTracker.Entries<SupplierIssue>().Where(e => e.State == EntityState.Added).Select(e => e.Entity)
                .Where(s => s.SupplierId == supplierId && group.Contains(s.IssueType!) && (receiptId != null ? s.GoodsReceiptId == receiptId : s.GoodsReceiptId == null && s.PurchaseOrderId == purchaseOrderId))
                .Select(s => (Guid?)s.Id).FirstOrDefault();
            if (open is { } existing)
            {
                // QA2-E14-1 (UAT-FULL-2): gộp vào sự cố đang mở nhưng KHÔNG mất nội dung – nối thêm một dòng (giờ + mô tả), nâng mức độ,
                // sự cố Nhiệt độ có thêm lỗi chất lượng → loại Chất lượng (bằng chứng đòi NCC: số lỗi, nhận xét QA).
                var row = db.ChangeTracker.Entries<SupplierIssue>().Select(e => e.Entity).FirstOrDefault(x => x.Id == existing)
                    ?? await db.SupplierIssue.FirstAsync(x => x.Id == existing);
                Append(row, type, severity, description, now);
                return (existing, false);
            }
            var issue = new SupplierIssue
            {
                Id = Guid.NewGuid(), SupplierId = supplierId, PurchaseOrderId = purchaseOrderId, GoodsReceiptId = receiptId, IssueType = type, Severity = severity,
                Description = description.Length > 2000 ? description[..2000] : description, ReportedAt = now, DueAt = now.AddDays(dueDays), IssueStatus = ReceivingCode.IssueOpen,
            };
            uow.SupplierIssueRepository.Add(issue);
            return (issue.Id, true);
        }
    }
}

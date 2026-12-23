using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// BIZ-2.5 (D-77 – C4): phát hành lệnh → tự tạo phiếu xuất kho <b>Nháp</b> cho mọi lệnh của ca (số = giữ chỗ, lô FEFO phân bổ sẵn khi tạo phiếu).
    /// Phiếu xuất chỉ gắn 1 lệnh SX (giữ chỗ trừ theo lệnh) → "phiếu xuất ca" = nhóm phiếu Nháp cùng kế hoạch × ca
    /// (GAP-COL-1 P2: cột MaterialIssue.IssueKind = SHIFT, ProductionPlanId, ShiftCode – trước là thẻ [XUAT_CA:] trong Note); kho <b>Ghi sổ cả ca</b> một lần (<c>MaterialIssue/PostShift</c>), vẫn sửa số / lô từng phiếu được trước khi ghi.
    /// XNK-1.1 (D-218 d): mỗi kho đang có hàng một phiếu Nháp cho lệnh (ShiftIssueSyncService.CreateShiftDraftsAsync). Lỗi không làm hỏng việc phát hành – ghi cảnh báo.
    /// </summary>
    public partial class ProductionPlanService
    {
        /// <summary>Mã nhóm phiếu xuất ca trả cho giao diện / PostShift (không lưu DB).</summary>
        public static string ShiftIssueTag(string? planNumber, string? shiftCode) => $"[XUAT_CA:{planNumber}|{shiftCode}]";

        private async Task<List<string>> CreateShiftIssueDraftsAsync(string? planNumber, IReadOnlyCollection<(Guid OrderId, Guid ShiftId, string? ShiftCode, string? OrderNumber)> orders)
        {
            var warnings = new List<string>();
            if (!_rules.ProductionAutoDraftIssueOnRelease || orders.Count == 0)
            {
                return warnings;
            }
            var db = _unitOfWork.DbContext;
            // XNK-1.1 (D-218 d): mỗi lệnh × kho đang có hàng một phiếu Nháp (trước: một phiếu cho cả lệnh ở kho nhiều tồn nhất – thiếu một món ở kho đó làm mất cả phiếu);
            // món không đặt được chỉ báo món đó, phần còn lại vẫn lên phiếu.
            var shiftIds = orders.Select(o => o.ShiftId).Distinct().ToList();
            var shiftNames = await db.Shift.AsNoTracking().Where(s => shiftIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code);
            string ShiftText(Guid id, string? code) => shiftNames.GetValueOrDefault(id) ?? code ?? string.Empty;
            var created = new Dictionary<string, int>();
            var createdName = new Dictionary<string, string>();
            try
            {
                var sync = await _services.GetRequiredService<IShiftIssueSyncService>().CreateShiftDraftsAsync([.. orders.Select(o => o.OrderId)]);
                warnings.AddRange(sync.ListWarning);
                var orderIds = orders.Select(o => o.OrderId).ToList();
                var drafts = await db.MaterialIssue.AsNoTracking()
                    .Where(i => !i.IsDeleted && orderIds.Contains(i.ProductionOrderId) && i.Status == MaterialIssueStatus.Draft && i.IssueKind == MaterialIssueKind.Shift)
                    .Select(i => new { i.ProductionOrderId, i.ShiftCode }).ToListAsync();
                foreach (var order in orders)
                {
                    int count = drafts.Count(d => d.ProductionOrderId == order.OrderId);
                    if (count == 0)
                    {
                        continue;
                    }
                    string key = order.ShiftCode ?? string.Empty;
                    created[key] = created.GetValueOrDefault(key) + count;
                    createdName[key] = ShiftText(order.ShiftId, order.ShiftCode);
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[ProductionPlanService] phiếu xuất nháp theo ca – kế hoạch {Plan}", planNumber);
                warnings.Add(string.Format(ConstantHelper.Message.ShiftIssueDraftFailed, string.Join(", ", orders.Select(o => o.OrderNumber)), ex.Message));
            }
            foreach (var (shiftCode, count) in created)
            {
                await BusinessNotifier.ToMenusAsync(_notifications, db, NotificationCatalog.PlanReady, ["#/scm-issue"],
                    new { title = $"📦 Phiếu xuất ca {createdName.GetValueOrDefault(shiftCode, shiftCode)} – kế hoạch {planNumber} sẵn sàng: {count} phiếu Nháp, kiểm rồi Ghi sổ cả ca", lines = new List<string>() },
                    $"{NotificationCatalog.PlanReady}:ISSUE:{planNumber}:{shiftCode}", requireAdd: true);
            }
            return warnings;
        }
    }
}

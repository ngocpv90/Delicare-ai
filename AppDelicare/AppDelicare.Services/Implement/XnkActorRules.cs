#nullable enable
using System.Globalization;
using System.Text.RegularExpressions;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XNK-1.7 (D-218 i) – làn D: người làm từng bước của phiếu xuất kho / phiếu nhận hàng, chỉ đọc, lấy theo dữ liệu sẵn có:
    /// <list type="bullet">
    /// <item>Lập phiếu / Nhận hàng từ NCC = <c>CreatedBy / CreatedDate</c> của chứng từ.</item>
    /// <item>Người xuất = bút toán ISSUE đầu tiên của phiếu; Nhập kho = bút toán RECEIPT đầu tiên của phiếu nhận (<c>InventoryTransaction.CreatedBy</c>).</item>
    /// <item>Bếp nhận = <c>MaterialIssue.KitchenReceivedBy / KitchenReceivedDate</c> (GAP-XNK-01); số bếp nhận = <c>MaterialIssueLine.ReceivedQuantity</c>.</item>
    /// <item>Hủy phiếu / Sửa số nhận / Cân sau sơ chế = nhật ký <c>AuditChange</c> (dòng đổi trạng thái / đổi <c>ReceivedQuantity</c> / đổi <c>OutputQuantity</c>).</item>
    /// <item>Nhập kho sau sơ chế = <c>PrepOrder.PostedBy / PostedAt</c>.</item>
    /// </list>
    /// Không có dữ liệu → Actor = null, giao diện / bản in hiện "–" (phiếu cũ trước XNK-1 không có người bếp nhận) – không đoán (không lấy ModifiedBy thay).
    /// Tên = họ tên (Person) hoặc tên đăng nhập; vai trò = nhóm chính (<c>User.PrimaryGroupId</c>), không có thì các nhóm của người dùng (UserClaim).
    /// </summary>
    public static class XnkActorRules
    {
        public const string IssueTxnType = "ISSUE";
        public const string ReceiptTxnType = "RECEIPT";
        /// <summary>Ô trống (D-218 i: phiếu cũ không có dữ liệu).</summary>
        public const string Empty = "–";

        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
        private static readonly Regex CorrelationRx = new(@"CorrelationId:\s*([0-9A-Za-z:-]+)", RegexOptions.Compiled);
        private static readonly Regex ReceivedQtyRx = new(@"- ReceivedQuantity: From '([^']*)' to '([^']*)'", RegexOptions.Compiled);

        public sealed record UserInfo(string? FullName, string? RoleName);

        /// <summary>Tên + vai trò của nhiều người dùng (không đọc mật khẩu).</summary>
        public static async Task<Dictionary<Guid, UserInfo>> UsersAsync(DatabaseContext db, IEnumerable<Guid?> ids)
        {
            var list = ids.Where(x => x != null && x != Guid.Empty).Select(x => x!.Value).Distinct().ToList();
            var result = new Dictionary<Guid, UserInfo>();
            if (list.Count == 0)
            {
                return result;
            }
            var users = await db.User.AsNoTracking().Where(u => list.Contains(u.Id)).Select(u => new { u.Id, u.UserName, u.PersonId, u.PrimaryGroupId }).ToListAsync();
            var personIds = users.Where(u => u.PersonId != null).Select(u => u.PersonId!.Value).Distinct().ToList();
            var persons = await db.Person.AsNoTracking().Where(p => personIds.Contains(p.Id)).Select(p => new { p.Id, p.FullName }).ToDictionaryAsync(p => p.Id, p => p.FullName);
            var claims = await db.UserClaim.AsNoTracking().Where(c => !c.IsDeleted && c.UserId != null && c.UserGroupId != null && list.Contains(c.UserId.Value))
                .Select(c => new { UserId = c.UserId!.Value, GroupId = c.UserGroupId!.Value }).ToListAsync();
            var groupIds = claims.Select(c => c.GroupId).Concat(users.Where(u => u.PrimaryGroupId != null).Select(u => u.PrimaryGroupId!.Value)).Distinct().ToList();
            var groups = await db.UserGroup.AsNoTracking().Where(g => !g.IsDeleted && groupIds.Contains(g.Id)).Select(g => new { g.Id, g.Name }).ToDictionaryAsync(g => g.Id, g => g.Name);
            foreach (var u in users)
            {
                string? full = u.PersonId is { } pid ? persons.GetValueOrDefault(pid) : null;
                string? role = u.PrimaryGroupId is { } pg ? groups.GetValueOrDefault(pg) : null;
                if (string.IsNullOrWhiteSpace(role))
                {
                    var names = claims.Where(c => c.UserId == u.Id).Select(c => groups.GetValueOrDefault(c.GroupId)).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
                    role = names.Count == 0 ? null : string.Join(", ", names);
                }
                result[u.Id] = new UserInfo(string.IsNullOrWhiteSpace(full) ? u.UserName : full, role);
            }
            return result;
        }

        /// <summary>Người làm; userId trống → null ("–"). Tài khoản không còn → giữ giờ, tên trống.</summary>
        public static XnkActorModel? Actor(IReadOnlyDictionary<Guid, UserInfo> users, Guid? userId, DateTime? date)
        {
            if (userId is not { } id || id == Guid.Empty)
            {
                return null;
            }
            var u = users.GetValueOrDefault(id);
            return new XnkActorModel { UserId = id, FullName = u?.FullName, RoleName = u?.RoleName, Date = date };
        }

        /// <summary>Chữ cho bản in / Excel: "Tên – Vai trò – HH:mm dd/MM/yyyy"; không có → "–".</summary>
        public static string Text(XnkActorModel? actor)
        {
            if (actor == null)
            {
                return Empty;
            }
            var parts = new[] { actor.FullName, actor.RoleName, actor.Date?.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture) }.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            return parts.Count == 0 ? Empty : string.Join(" – ", parts);
        }

        private static XnkActorStepModel Step(string code, XnkActorModel? actor, string? note = null)
            => new() { Step = code, StepName = XnkActorStep.Label(code), Actor = actor, Note = note };

        private static string? Correlation(string? changes) => changes == null ? null : CorrelationRx.Match(changes) is { Success: true } m ? m.Groups[1].Value : null;

        // ================================================================ Phiếu xuất kho

        /// <summary>Lập phiếu · Người xuất · Bếp nhận (trừ phiếu bao bì) · Hủy phiếu (khi đã hủy, <paramref name="withCancel"/>).</summary>
        public static async Task<Dictionary<Guid, List<XnkActorStepModel>>> IssueStepsAsync(DatabaseContext db, IReadOnlyCollection<MaterialIssue> issues, bool withCreated, bool withCancel)
        {
            var ids = issues.Select(i => i.Id).ToList();
            var posted = ids.Count == 0 ? [] : (await db.InventoryTransaction.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.ReferenceType == InventoryReferenceType.MaterialIssue && t.ReferenceId != null && ids.Contains(t.ReferenceId.Value) && t.TransactionType == IssueTxnType)
                    .Select(t => new { Id = t.ReferenceId!.Value, t.CreatedBy, t.CreatedDate }).ToListAsync())
                .GroupBy(t => t.Id).ToDictionary(g => g.Key, g => g.OrderBy(t => t.CreatedDate).First());
            var cancelIds = withCancel ? issues.Where(i => i.Status == MaterialIssueStatus.Cancelled).Select(i => i.Id).ToList() : [];
            string cancelMark = $"to '{MaterialIssueStatus.Cancelled}'";
            var cancelled = cancelIds.Count == 0 ? [] : (await db.AuditChange.AsNoTracking()
                    .Where(a => a.IdChange != null && cancelIds.Contains(a.IdChange.Value) && a.EntityName == nameof(MaterialIssue) && a.Changes != null && a.Changes.Contains(cancelMark))
                    .Select(a => new { Id = a.IdChange!.Value, a.CreatedBy, a.CreatedDate }).ToListAsync())
                .GroupBy(a => a.Id).ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.CreatedDate).First());
            var users = await UsersAsync(db, issues.Select(i => i.CreatedBy).Concat(issues.Select(i => i.KitchenReceivedBy))
                .Concat(posted.Values.Select(p => p.CreatedBy)).Concat(cancelled.Values.Select(c => c.CreatedBy)));
            var result = new Dictionary<Guid, List<XnkActorStepModel>>();
            foreach (var i in issues)
            {
                var steps = new List<XnkActorStepModel>();
                if (withCreated)
                {
                    steps.Add(Step(XnkActorStep.Created, Actor(users, i.CreatedBy, i.CreatedDate)));
                }
                var p = posted.GetValueOrDefault(i.Id);
                steps.Add(Step(XnkActorStep.Issued, p == null ? null : Actor(users, p.CreatedBy, p.CreatedDate)));
                if (!string.Equals(i.IssueKind, "PACKAGING", StringComparison.OrdinalIgnoreCase))
                {
                    steps.Add(Step(XnkActorStep.KitchenReceived, Actor(users, i.KitchenReceivedBy, i.KitchenReceivedDate)));
                }
                if (withCancel && i.Status == MaterialIssueStatus.Cancelled)
                {
                    var c = cancelled.GetValueOrDefault(i.Id);
                    steps.Add(Step(XnkActorStep.Cancelled, c == null ? null : Actor(users, c.CreatedBy, c.CreatedDate)));
                }
                result[i.Id] = steps;
            }
            return result;
        }

        /// <summary>Chi tiết / bản in phiếu xuất: bước người làm + số bếp nhận từng dòng.</summary>
        public static async Task FillIssueAsync(DatabaseContext db, MaterialIssueDetailModel? detail)
        {
            if (detail?.MaterialIssue is not { } issue)
            {
                return;
            }
            detail.ListActorStep = (await IssueStepsAsync(db, [issue], withCreated: true, withCancel: true)).GetValueOrDefault(issue.Id) ?? [];
            var lineIds = detail.ListLine.Select(l => l.Id).ToList();
            var received = lineIds.Count == 0 ? [] : await db.MaterialIssueLine.AsNoTracking().Where(l => lineIds.Contains(l.Id))
                .Select(l => new { l.Id, l.ReceivedQuantity }).ToDictionaryAsync(l => l.Id, l => l.ReceivedQuantity);
            foreach (var l in detail.ListLine)
            {
                l.KitchenReceivedQuantity = received.GetValueOrDefault(l.Id);
            }
        }

        // ================================================================ Phiếu nhận hàng

        /// <summary>Danh sách phiếu nhận: Nhận hàng từ NCC · Nhập kho (bút toán RECEIPT) · Nhập kho sau sơ chế (nếu có phiếu sơ chế đã nhập kho).</summary>
        public static async Task<Dictionary<Guid, List<XnkActorStepModel>>> ReceiptListStepsAsync(DatabaseContext db, IReadOnlyCollection<GoodsReceipt> receipts)
        {
            var ids = receipts.Select(r => r.Id).ToList();
            var stocked = await ReceiptTxnAsync(db, ids);
            var prep = (await PrepOrdersAsync(db, ids)).Where(p => p.Status == PrepOrderStatus.Posted && p.PostedBy != null)
                .GroupBy(p => p.ReceiptId).ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.PostedAt).ToList());
            var users = await UsersAsync(db, receipts.Select(r => r.CreatedBy).Concat(stocked.Values.Select(s => s.By)).Concat(prep.Values.SelectMany(p => p).Select(p => p.PostedBy)));
            var result = new Dictionary<Guid, List<XnkActorStepModel>>();
            foreach (var r in receipts)
            {
                var steps = new List<XnkActorStepModel> { Step(XnkActorStep.Received, Actor(users, r.CreatedBy, r.CreatedDate)) };
                var s = stocked.GetValueOrDefault(r.Id);
                steps.Add(Step(XnkActorStep.Stocked, s == null ? null : Actor(users, s.By, s.At)));
                if (prep.GetValueOrDefault(r.Id) is { Count: > 0 } ps)
                {
                    steps.Add(Step(XnkActorStep.PrepStocked, Actor(users, ps[0].PostedBy, ps[0].PostedAt), ps.Select(p => p.OrderId).Distinct().Count() > 1 ? $"{ps.Select(p => p.OrderId).Distinct().Count()} phiếu sơ chế" : null));
                }
                result[r.Id] = steps;
            }
            return result;
        }

        /// <summary>Chi tiết / bản in phiếu nhận: bước người làm của phiếu + người sửa số nhận, người cân sau sơ chế, người nhập kho sau sơ chế từng dòng.</summary>
        public static async Task FillReceiptAsync(DatabaseContext db, GoodsReceiptDetailModel? detail)
        {
            if (detail?.GoodsReceipt is not { } receipt)
            {
                return;
            }
            var lineIds = detail.ListLine.Select(l => l.Id).ToList();
            var stocked = await ReceiptTxnAsync(db, [receipt.Id]);
            var prep = await PrepOrdersAsync(db, [receipt.Id]);
            var weighers = await WeighersAsync(db, prep.Where(p => p.HasOutput).Select(p => p.OrderId).Distinct().ToList());
            var edits = await QuantityEditsAsync(db, lineIds);
            var users = await UsersAsync(db, new[] { receipt.CreatedBy }.Concat(stocked.Values.Select(s => s.By)).Concat(prep.Select(p => p.PostedBy))
                .Concat(weighers.Values.Select(w => w.By)).Concat(edits.Values.Select(e => e.Last.By)));

            foreach (var l in detail.ListLine)
            {
                if (edits.TryGetValue(l.Id, out var e))
                {
                    l.QuantityEditedBy = Actor(users, e.Last.By, e.Last.At);
                    l.QuantityEditNote = $"{Qty(e.Last.From)} → {Qty(e.Last.To)}" + (e.Count > 1 ? $" ({e.Count} lần sửa)" : string.Empty);
                }
                var orders = prep.Where(p => p.LineId == l.Id).ToList();
                var w = orders.Select(p => weighers.GetValueOrDefault(p.OrderId)).Where(x => x != null).OrderByDescending(x => x!.At).FirstOrDefault();
                l.PrepWeighedBy = w == null ? null : Actor(users, w.By, w.At);
                var posted = orders.Where(p => p.Status == PrepOrderStatus.Posted && p.PostedBy != null).OrderByDescending(p => p.PostedAt).FirstOrDefault();
                l.PrepStockedBy = posted == null ? null : Actor(users, posted.PostedBy, posted.PostedAt);
            }

            var steps = new List<XnkActorStepModel> { Step(XnkActorStep.Received, Actor(users, receipt.CreatedBy, receipt.CreatedDate)) };
            if (edits.Count > 0)
            {
                var last = edits.Values.OrderByDescending(e => e.Last.At).First().Last;
                int count = edits.Values.Sum(e => e.Count);
                steps.Add(Step(XnkActorStep.QuantityEdited, Actor(users, last.By, last.At), $"{count} lần sửa"));
            }
            var s = stocked.GetValueOrDefault(receipt.Id);
            bool anyPrep = prep.Count > 0 || detail.ListLine.Any(l => l.RequiresPrep);
            steps.Add(Step(XnkActorStep.Stocked, s == null ? null : Actor(users, s.By, s.At), anyPrep ? "hàng không cần sơ chế vào tồn khi lưu phiếu; hàng cần sơ chế vào tồn khi nhập kho sau sơ chế" : null));
            if (anyPrep)
            {
                int orderCount = prep.Select(p => p.OrderId).Distinct().Count();
                string? note = orderCount > 1 ? $"{orderCount} phiếu sơ chế" : null;
                var lw = detail.ListLine.Select(l => l.PrepWeighedBy).Where(a => a != null).OrderByDescending(a => a!.Date).FirstOrDefault();
                steps.Add(Step(XnkActorStep.PrepWeighed, lw, note));
                var lp = detail.ListLine.Select(l => l.PrepStockedBy).Where(a => a != null).OrderByDescending(a => a!.Date).FirstOrDefault();
                steps.Add(Step(XnkActorStep.PrepStocked, lp, note));
            }
            detail.ListActorStep = steps;
        }

        private sealed record Stamp(Guid? By, DateTime? At);

        private static async Task<Dictionary<Guid, Stamp>> ReceiptTxnAsync(DatabaseContext db, List<Guid> receiptIds)
            => receiptIds.Count == 0 ? [] : (await db.InventoryTransaction.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.ReferenceType == ReceivingCode.GoodsReceiptReference && t.ReferenceId != null && receiptIds.Contains(t.ReferenceId.Value) && t.TransactionType == ReceiptTxnType)
                    .Select(t => new { Id = t.ReferenceId!.Value, t.CreatedBy, t.CreatedDate }).ToListAsync())
                .GroupBy(t => t.Id).ToDictionary(g => g.Key, g => { var f = g.OrderBy(t => t.CreatedDate).First(); return new Stamp(f.CreatedBy, f.CreatedDate); });

        private sealed record PrepRow(Guid ReceiptId, Guid LineId, Guid OrderId, string? Status, Guid? PostedBy, DateTime? PostedAt, bool HasOutput);

        private static async Task<List<PrepRow>> PrepOrdersAsync(DatabaseContext db, List<Guid> receiptIds)
        {
            if (receiptIds.Count == 0)
            {
                return [];
            }
            var rows = await (from gl in db.GoodsReceiptLine.AsNoTracking()
                              join pl in db.PrepOrderLine.AsNoTracking() on gl.Id equals pl.GoodsReceiptLineId
                              join p in db.PrepOrder.AsNoTracking() on pl.PrepOrderId equals p.Id
                              where receiptIds.Contains(gl.GoodsReceiptId) && !gl.IsDeleted && !pl.IsDeleted && !p.IsDeleted && p.Status != PrepOrderStatus.Cancelled
                              select new { gl.GoodsReceiptId, LineId = gl.Id, OrderId = p.Id, p.Status, p.PostedBy, p.PostedAt, p.OutputQuantity }).ToListAsync();
            return [.. rows.Select(r => new PrepRow(r.GoodsReceiptId, r.LineId, r.OrderId, r.Status, r.PostedBy, r.PostedAt, r.OutputQuantity != null))];
        }

        /// <summary>
        /// Người cân sau sơ chế của từng phiếu sơ chế = lần ghi OutputQuantity gần nhất trong AuditChange, bỏ lần ghi cùng lượt "Nhập kho" (số cân kiểm của kho,
        /// cùng CorrelationId với dòng Nháp → Đã nhập kho) – cùng cách đọc với <c>PrepOrderService.WeigherAsync</c> (KHO-3.5) nhưng không lấy ModifiedBy thay khi thiếu nhật ký.
        /// </summary>
        private static async Task<Dictionary<Guid, Stamp>> WeighersAsync(DatabaseContext db, List<Guid> orderIds)
        {
            var result = new Dictionary<Guid, Stamp>();
            if (orderIds.Count == 0)
            {
                return result;
            }
            var logs = await db.AuditChange.AsNoTracking()
                .Where(a => a.IdChange != null && orderIds.Contains(a.IdChange.Value) && a.EntityName == nameof(PrepOrder) && a.Changes != null)
                .Select(a => new { Id = a.IdChange!.Value, a.CreatedBy, a.CreatedDate, a.Changes }).ToListAsync();
            string postMark = $"Status: From '{PrepOrderStatus.Draft}' to '{PrepOrderStatus.Posted}'";
            foreach (var g in logs.GroupBy(a => a.Id))
            {
                var postRuns = g.Where(a => a.Changes!.Contains(postMark)).Select(a => Correlation(a.Changes)).Where(c => c != null).ToHashSet();
                var hit = g.OrderByDescending(a => a.CreatedDate)
                    .FirstOrDefault(a => a.Changes!.Contains("- OutputQuantity:") && !postRuns.Contains(Correlation(a.Changes)));
                if (hit != null)
                {
                    result[g.Key] = new Stamp(hit.CreatedBy, hit.CreatedDate);
                }
            }
            return result;
        }

        private sealed record Edit(Guid? By, DateTime At, string From, string To);

        /// <summary>
        /// Sửa số nhận (D-218 m): dòng AuditChange "Modified" đổi <c>ReceivedQuantity</c> của dòng phiếu nhận, bỏ lượt tạo dòng (cùng CorrelationId với dòng "Added").
        /// (cập nhật sau gộp: làn C sửa số nhận bằng bút toán điều chỉnh – nếu làn C không cập nhật GoodsReceiptLine.ReceivedQuantity qua CommitAsync thì đọc thêm bút toán của làn C.)
        /// </summary>
        private static async Task<Dictionary<Guid, (Edit Last, int Count)>> QuantityEditsAsync(DatabaseContext db, List<Guid> lineIds)
        {
            var result = new Dictionary<Guid, (Edit, int)>();
            if (lineIds.Count == 0)
            {
                return result;
            }
            var logs = await db.AuditChange.AsNoTracking()
                .Where(a => a.IdChange != null && lineIds.Contains(a.IdChange.Value) && a.EntityName == nameof(GoodsReceiptLine) && a.Changes != null
                    && (a.Action == "Added" || (a.Action == "Modified" && a.Changes.Contains("- ReceivedQuantity: From"))))
                .Select(a => new { Id = a.IdChange!.Value, a.Action, a.CreatedBy, a.CreatedDate, a.Changes }).ToListAsync();
            foreach (var g in logs.GroupBy(a => a.Id))
            {
                var created = g.Where(a => a.Action == "Added").Select(a => Correlation(a.Changes)).Where(c => c != null).ToHashSet();
                var list = g.Where(a => a.Action == "Modified" && !created.Contains(Correlation(a.Changes)))
                    .Select(a => (a, m: ReceivedQtyRx.Match(a.Changes!))).Where(x => x.m.Success && x.m.Groups[1].Value != x.m.Groups[2].Value)
                    .OrderBy(x => x.a.CreatedDate).ToList();
                if (list.Count > 0)
                {
                    var last = list[^1];
                    result[g.Key] = (new Edit(last.a.CreatedBy, last.a.CreatedDate, last.m.Groups[1].Value, last.m.Groups[2].Value), list.Count);
                }
            }
            return result;
        }

        /// <summary>Số trong nhật ký (ToString của máy chủ) → "11,5".</summary>
        private static string Qty(string raw)
        {
            // decimal.ToString() không có dấu nhóm: "," chỉ xuất hiện khi máy chủ chạy văn hóa vi-VN (dấu thập phân).
            string t = raw.Trim();
            var culture = t.Contains(',') ? Vi : CultureInfo.InvariantCulture;
            if (decimal.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, culture, out var v))
            {
                return v.ToString("#,##0.###", Vi);
            }
            return t.Length == 0 ? Empty : t;
        }
    }
}

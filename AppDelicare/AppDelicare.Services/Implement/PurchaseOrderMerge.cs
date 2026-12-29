#nullable enable
using System.Text.RegularExpressions;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// PUR-MERGE-1 (D-152 a, b – GAP-PUR-11 APPROVED): lập PO gộp theo <b>NCC + ngày giao</b>.
    /// <list type="bullet">
    /// <item>Có PO đang mở chưa gửi NCC (Nháp / Đã duyệt, chưa có phiếu nhập) cùng NCC + ngày giao → thêm dòng vào PO đó; cùng nguyên liệu → cộng vào dòng sẵn có
    /// (quy đổi về đơn vị của dòng – phiếu nhập đếm theo nguyên liệu nên 1 PO giữ 1 dòng / nguyên liệu); tính lại tổng. Người gọi quyết trạng thái theo tổng mới.</item>
    /// <item>Không có PO mở nhưng đã có PO đã gửi NCC cùng NCC + ngày giao → PO mới là <b>"Đơn bổ sung"</b>: cột <c>PurchaseOrder.SupplementOfId</c> = PO gốc (GAP-COL-1), gửi riêng.</item>
    /// <item>Dấu vết (D-152 b, GAP-COL-1): nguồn chính của dòng PO ở cột <c>PurchaseOrderLine.PurchaseRequestId</c>. Dòng cộng thêm từ đề nghị khác (nguồn thứ 2 trở đi)
    /// vẫn ghi thẻ <c>[PR:&lt;Id&gt;]</c> – chỉ qua lớp này (<see cref="AddSource"/> / <see cref="SourcesOf"/>); GAP-COL-1b PROPOSED: bảng nối dòng PO × đề nghị.
    /// PO cũ không có nguồn trên dòng → theo <c>PurchaseOrder.PurchaseRequestId</c>.</item>
    /// <item>Khóa <c>sp_getapplock</c> theo NCC + ngày giao trong giao dịch: 2 job / 2 người lập cùng lúc không tạo 2 PO.</item>
    /// </list>
    /// </summary>
    public static partial class PurchaseOrderMerge
    {
        public const string SourcePrefix = "[PR:";
        public const string SupplementPrefix = "[BO_SUNG:";

        [GeneratedRegex(@"\[PR:([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\]")]
        private static partial Regex SourceRx();

        [GeneratedRegex(@"\[BO_SUNG:([^\]]+)\]")]
        private static partial Regex SupplementRx();

        [GeneratedRegex(@"[ \t]*\[PR:[0-9a-fA-F-]{36}\]")]
        private static partial Regex SourceStripRx();

        public static string Tag(Guid purchaseRequestId) => $"{SourcePrefix}{purchaseRequestId}]";

        /// <summary>Id đề nghị nguồn ghi trong ghi chú dòng PO.</summary>
        public static List<Guid> Sources(string? lineNote)
            => string.IsNullOrEmpty(lineNote) ? [] : [.. SourceRx().Matches(lineNote).Select(m => Guid.Parse(m.Groups[1].Value)).Distinct()];

        /// <summary>Đề nghị nguồn của 1 dòng PO: cột nguồn chính + thẻ nguồn phụ trong ghi chú dòng; dòng cũ không có → đề nghị ở đầu PO.</summary>
        public static List<Guid> SourcesOf(Guid? lineSource, string? lineNote, Guid? headerPurchaseRequestId)
        {
            var list = lineSource is { } s ? new List<Guid> { s } : [];
            list.AddRange(Sources(lineNote).Where(t => !list.Contains(t)));
            return list.Count > 0 ? list : headerPurchaseRequestId is { } h ? [h] : [];
        }

        public static List<Guid> SourcesOf(PurchaseOrderLine line, Guid? headerPurchaseRequestId) => SourcesOf(line.PurchaseRequestId, line.Note, headerPurchaseRequestId);

        /// <summary>Gắn đề nghị nguồn vào dòng PO: chưa có → cột nguồn chính; đã có nguồn khác → thẻ nguồn phụ (GAP-COL-1b).</summary>
        public static void AddSource(PurchaseOrderLine line, Guid purchaseRequestId)
        {
            if (line.PurchaseRequestId == null)
            {
                line.PurchaseRequestId = purchaseRequestId;
            }
            else if (line.PurchaseRequestId != purchaseRequestId)
            {
                line.Note = WithSource(line.Note, purchaseRequestId);
            }
        }

        /// <summary>Thêm thẻ nguồn (nếu chưa có) vào cuối ghi chú dòng.</summary>
        public static string WithSource(string? note, Guid purchaseRequestId)
        {
            string tag = Tag(purchaseRequestId);
            return string.IsNullOrWhiteSpace(note) ? tag : note.Contains(tag, StringComparison.OrdinalIgnoreCase) ? note : $"{note.TrimEnd()} {tag}";
        }

        /// <summary>Ghi chú dòng để hiển thị / in (bỏ thẻ nguồn).</summary>
        public static string? Clean(string? note)
        {
            if (string.IsNullOrEmpty(note))
            {
                return note;
            }
            string s = SourceStripRx().Replace(note, string.Empty).Trim();
            return s.Length == 0 ? null : s;
        }

        /// <summary>Sửa dòng PO (UpdateLines): ghi chú mới người dùng gõ + giữ thẻ nguồn của dòng cũ (không mất dấu vết đề nghị).</summary>
        public static string? KeepSources(string? oldNote, string? newNote)
        {
            string? s = Clean(newNote);
            foreach (var id in Sources(oldNote))
            {
                s = WithSource(s, id);
            }
            return s;
        }

        /// <summary>PO là đơn bổ sung (cột SupplementOfId – GAP-COL-1).</summary>
        public static bool IsSupplement(PurchaseOrder po) => po.SupplementOfId != null;

        /// <summary>Số PO gốc khi PO là đơn bổ sung, null nếu không.</summary>
        public static async Task<string?> SupplementNumberAsync(DatabaseContext db, PurchaseOrder po)
            => po.SupplementOfId is not { } id ? null
                : await db.PurchaseOrder.AsNoTracking().Where(o => o.Id == id).Select(o => o.PurchaseOrderNumber ?? o.PONo).FirstOrDefaultAsync();

        /// <summary>Ghi chú đầu PO để in (bỏ thẻ [BO_SUNG:…] – nhãn in riêng).</summary>
        public static string? CleanHeaderNote(string? poNote)
        {
            if (string.IsNullOrEmpty(poNote))
            {
                return poNote;
            }
            string s = StripChoiceTags(SupplementRx().Replace(poNote, string.Empty))?.Trim() ?? string.Empty; // MH-1.5: bỏ cả thẻ gộp / tách / chờ báo
            return s.Length == 0 ? null : s;
        }

        public static DateTime? DeliveryDay(PurchaseOrder po) => (po.ExpectedDeliveryDate ?? po.ExpectedDate)?.Date;

        public static Task LockAsync(DatabaseContext db, Guid supplierId, DateTime day)
            => DbLocks.AcquireAsync(db, $"PoMerge:{supplierId:N}:{day:yyyyMMdd}");

        /// <summary>
        /// PO cùng NCC + ngày giao: <c>Open</c> = Nháp / Đã duyệt chưa có phiếu nhập (PO thường trước đơn bổ sung, cũ trước) – đã theo dõi để sửa;
        /// <c>Sent</c> = PO đã gửi NCC / đang nhận / đã nhận (hoặc Đã duyệt đã có phiếu nhập) – gốc của đơn bổ sung.
        /// </summary>
        public static async Task<(PurchaseOrder? Open, PurchaseOrder? Sent)> FindAsync(DatabaseContext db, Guid supplierId, DateTime day)
        {
            DateTime from = day.Date, to = day.Date.AddDays(1);
            var list = await db.PurchaseOrder
                .Where(o => !o.IsDeleted && o.SupplierId == supplierId && o.Status != PurchaseOrderStatus.Cancelled
                    && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= from && (o.ExpectedDeliveryDate ?? o.ExpectedDate) < to)
                .ToListAsync();
            if (list.Count == 0)
            {
                return (null, null);
            }
            var ids = list.Select(o => o.Id).ToList();
            var withReceipt = (await db.GoodsReceipt.AsNoTracking()
                .Where(g => g.PurchaseOrderId != null && ids.Contains(g.PurchaseOrderId.Value) && !g.IsDeleted && g.Status != GoodsReceiptStatus.Cancelled)
                .Select(g => g.PurchaseOrderId!.Value).ToListAsync()).ToHashSet();
            var open = list.Where(o => (o.Status == PurchaseOrderStatus.Draft || o.Status == PurchaseOrderStatus.Approved) && !withReceipt.Contains(o.Id))
                .OrderBy(o => o.SupplementOfId == null ? 0 : 1).ThenBy(o => o.CreatedDate).FirstOrDefault();
            var sent = list.Where(o => o.Status is PurchaseOrderStatus.Sent or PurchaseOrderStatus.PartiallyReceived or PurchaseOrderStatus.Received or PurchaseOrderStatus.Closed
                    || (o.Status == PurchaseOrderStatus.Approved && withReceipt.Contains(o.Id)))
                .OrderBy(o => o.SupplementOfId == null ? 0 : 1).ThenBy(o => o.CreatedDate).FirstOrDefault();
            return (open, sent);
        }

        public sealed record MergeLine(Guid PurchaseRequestId, Guid IngredientId, string? IngredientName, decimal Quantity, Guid UnitId, decimal UnitPrice, string? Note);

        public sealed class MergeResult
        {
            public PurchaseOrder Po { get; set; } = null!;
            /// <summary>true = PO mới; false = gộp vào PO đang mở.</summary>
            public bool Created { get; set; }
            /// <summary>Trạng thái PO đích trước khi gộp (chỉ khi gộp).</summary>
            public string? PreviousStatus { get; set; }
            public decimal PreviousTotal { get; set; }
            /// <summary>Cộng vào dòng sẵn có nhưng đơn giá khác → cần duyệt lại.</summary>
            public bool PriceChanged { get; set; }
            public string? SupplementOf { get; set; }
            public Guid? SupplementOfId { get; set; }
            public int LineCount { get; set; }
            public List<string> ListWarning { get; } = [];
        }

        /// <summary>
        /// Thêm <paramref name="lines"/> vào PO mở cùng NCC + ngày giao, hoặc PO mới do <paramref name="newPo"/> dựng (chưa Add – hàm này Add).
        /// <paramref name="day"/> null (đề nghị không có ngày cần) hoặc cờ <c>PurchaseOrderMergeBySupplierDay</c> tắt → luôn PO mới. Phải gọi trong giao dịch.
        /// </summary>
        public static async Task<MergeResult> AddAsync(DatabaseContext db, IUomConversionService uom, BusinessRulesOptions rules, Guid supplierId, DateTime? day,
            Func<Task<PurchaseOrder>> newPo, IReadOnlyList<MergeLine> lines, DateTime convertOn)
        {
            var res = new MergeResult();
            PurchaseOrder? target = null;
            if (day is { } d && rules.PurchaseOrderMergeBySupplierDay)
            {
                await LockAsync(db, supplierId, d);
                var (open, sent) = await FindAsync(db, supplierId, d);
                target = open;
                if (open == null && sent != null)
                {
                    res.SupplementOf = sent.PurchaseOrderNumber ?? sent.PONo;
                    res.SupplementOfId = sent.Id;
                }
            }
            List<PurchaseOrderLine> existing = [];
            if (target != null)
            {
                res.PreviousStatus = target.Status;
                res.PreviousTotal = target.TotalAmount ?? 0m;
                existing = await db.PurchaseOrderLine.Where(l => l.PurchaseOrderId == target.Id && !l.IsDeleted).OrderBy(l => l.CreatedDate).ToListAsync();
            }
            else
            {
                target = await newPo();
                res.Created = true;
                if (res.SupplementOf != null)
                {
                    target.SupplementOfId = res.SupplementOfId;
                    target.Note = PurchasingRules.AppendNote($"Đơn bổ sung cho {res.SupplementOf} (đơn gốc đã gửi NCC) – gửi riêng", target.Note);
                }
                db.PurchaseOrder.Add(target);
            }
            foreach (var l in lines)
            {
                var same = existing.FirstOrDefault(e => e.IngredientId == l.IngredientId);
                decimal? qty = same == null ? null
                    : same.UnitId == l.UnitId ? l.Quantity
                    : await uom.ConvertAsync(l.Quantity, l.UnitId, same.UnitId, convertOn);
                if (same != null && qty is > 0)
                {
                    decimal price = same.UnitId == l.UnitId ? l.UnitPrice : Math.Round(l.UnitPrice * l.Quantity / qty.Value, 2, MidpointRounding.AwayFromZero);
                    if (price != same.UnitPrice)
                    {
                        res.PriceChanged = true;
                        res.ListWarning.Add($"{l.IngredientName}: đơn giá đổi từ {PurchasingRules.Money(same.UnitPrice)} sang {PurchasingRules.Money(price)} khi gộp – đơn cần duyệt lại");
                        same.UnitPrice = price;
                    }
                    same.Quantity += qty.Value;
                    same.LineAmount = Math.Round(same.Quantity * same.UnitPrice, 2, MidpointRounding.AwayFromZero);
                    same.Amount = same.LineAmount;
                    string? extra = Clean(l.Note);
                    string? cur = same.Note;
                    if (!string.IsNullOrWhiteSpace(extra) && (cur == null || !cur.Contains(extra, StringComparison.Ordinal)))
                    {
                        cur = KeepSources(cur, PurchasingRules.AppendNote(Clean(cur), extra));
                    }
                    same.Note = cur;
                    AddSource(same, l.PurchaseRequestId);
                    continue;
                }
                if (same != null)
                {
                    res.ListWarning.Add($"{l.IngredientName}: khác đơn vị với dòng sẵn có và thiếu quy đổi – thêm dòng riêng trong cùng đơn, kiểm tra khi nhận hàng");
                }
                decimal amount = Math.Round(l.Quantity * l.UnitPrice, 2, MidpointRounding.AwayFromZero);
                var line = new PurchaseOrderLine
                {
                    Id = Guid.NewGuid(), PurchaseOrderId = target.Id, IngredientId = l.IngredientId, Quantity = l.Quantity, UnitId = l.UnitId, UomId = l.UnitId,
                    UnitPrice = l.UnitPrice, LineAmount = amount, Amount = amount, Note = Clean(l.Note), PurchaseRequestId = l.PurchaseRequestId,
                };
                db.PurchaseOrderLine.Add(line);
                existing.Add(line);
            }
            target.TotalAmount = existing.Sum(e => e.LineAmount);
            res.Po = target;
            res.LineCount = existing.Count;
            return res;
        }

        /// <summary>Ghi chú khi gộp thêm đề nghị vào PO có sẵn.</summary>
        public static string MergedNote(string source, decimal oldTotal, decimal newTotal)
            => $"Gộp thêm {source} (cùng NCC + ngày giao) – tổng {PurchasingRules.Money(oldTotal)} → {PurchasingRules.Money(newTotal)}";

        public sealed record PoLink(Guid PurchaseOrderId, Guid PurchaseRequestId, Guid IngredientId, string? Status);

        /// <summary>
        /// Dòng PO (chưa hủy) thuộc các đề nghị <paramref name="purchaseRequestIds"/>: theo thẻ nguồn của dòng, dòng không thẻ theo đầu PO.
        /// Chỉ quét PO tạo từ ngày đề nghị sớm nhất (PO không thể chứa đề nghị lập sau nó).
        /// </summary>
        public static async Task<List<PoLink>> LinksAsync(DatabaseContext db, IReadOnlyCollection<Guid> purchaseRequestIds, bool includeCancelled = false)
        {
            if (purchaseRequestIds.Count == 0)
            {
                return [];
            }
            var ids = purchaseRequestIds.Distinct().ToList();
            DateTime? first = await db.PurchaseRequest.AsNoTracking().Where(p => ids.Contains(p.Id)).MinAsync(p => (DateTime?)p.CreatedDate);
            DateTime since = first is { } f0 && f0 > DateTime.MinValue.AddDays(2) ? f0.AddDays(-1) : DateTime.MinValue;
            // PERF-1 đợt 3: trước đây 1 câu gộp 3 điều kiện bằng OR → SQL Server quét cả bảng dòng đơn mua (~1 s trên DB dev). Tách 3 câu (mỗi câu dùng được chỉ mục)
            // rồi gộp – kết quả như cũ (cuối hàm Distinct theo PoLink, dòng trùng giữa các câu không đổi kết quả).
            var baseRows = from o in db.PurchaseOrder.AsNoTracking()
                           join l in db.PurchaseOrderLine.AsNoTracking() on o.Id equals l.PurchaseOrderId
                           where !o.IsDeleted && !l.IsDeleted && (includeCancelled || o.Status != PurchaseOrderStatus.Cancelled)
                           select new { o, l };
            var rows = (await baseRows.Where(x => x.o.PurchaseRequestId != null && ids.Contains(x.o.PurchaseRequestId.Value))
                    .Select(x => new { x.o.Id, x.o.PurchaseRequestId, x.o.Status, x.l.IngredientId, LineSource = x.l.PurchaseRequestId, x.l.Note }).ToListAsync())
                .Concat(await baseRows.Where(x => x.l.PurchaseRequestId != null && ids.Contains(x.l.PurchaseRequestId.Value))
                    .Select(x => new { x.o.Id, x.o.PurchaseRequestId, x.o.Status, x.l.IngredientId, LineSource = x.l.PurchaseRequestId, x.l.Note }).ToListAsync())
                .Concat(await baseRows.Where(x => x.l.Note != null && x.l.Note.Contains(SourcePrefix) && x.o.CreatedDate >= since)
                    .Select(x => new { x.o.Id, x.o.PurchaseRequestId, x.o.Status, x.l.IngredientId, LineSource = x.l.PurchaseRequestId, x.l.Note }).ToListAsync())
                .ToList();
            var set = ids.ToHashSet();
            return [.. rows.SelectMany(r => SourcesOf(r.LineSource, r.Note, r.PurchaseRequestId).Where(set.Contains).Select(p => new PoLink(r.Id, p, r.IngredientId, r.Status))).Distinct()];
        }
    }
}

using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement.PurchasePlan
{
    /// <summary>
    /// KHM-1.1 (D-166 a, b, j): màn Kế hoạch mua sắp xếp theo nhà cung cấp – <b>một khối = một NCC × một ngày giao</b> (khóa gộp PUR-MERGE-1).
    /// Cùng nguồn với ma trận nguyên liệu × ngày (đơn mua / đề nghị / phần thiếu của kế hoạch + gợi ý NCC chung) – không thêm bảng / cột, lõi tính giữ nguyên.
    /// Trạng thái khối (5 bước): Chưa tới hạn → Chờ duyệt → Chờ gửi NCC → Đã gửi – chờ NCC xác nhận → NCC đã xác nhận
    /// (map từ trạng thái đề nghị / đơn mua + dấu gửi / xác nhận KD-1.6 ở IntegrationLog). Báo giảm = đề xuất của lần chạy 19:30 hôm nay (KD-1.7 s5).
    /// </summary>
    public sealed partial class PurchasePlanService
    {
        /// <summary>Phần đề nghị / phần thiếu của một ô (nguyên liệu × ngày) – gom vào khối NCC theo gợi ý NCC chung.</summary>
        private sealed record PlanNeed(Guid IngredientId, string? IngredientName, string? UnitName, Guid BaseUnit, DateTime Date, decimal PrQuantity, decimal Shortage,
            DateTime? OrderByDate, bool IsSubstitute, List<PrLine> Prs);

        public static readonly Dictionary<string, string> BlockStatusNames = new()
        {
            ["PLANNED"] = "Chưa tới hạn", ["PENDING"] = "Chờ duyệt", ["TO_SEND"] = "Chờ gửi NCC", ["SENT"] = "Đã gửi – chờ NCC xác nhận", ["CONFIRMED"] = "NCC đã xác nhận",
        };

        /// <summary>Deep link mở đúng khối NCC ở Kế hoạch mua (D-166 h).</summary>
        public static string BlockLink(Guid? supplierId, DateTime date) => $"#/scm-purchase?tab=send&sup={(supplierId is { } s ? s.ToString("N") : "none")}&day={date:yyyy-MM-dd}";

        private sealed class BlockAcc
        {
            public PurchasePlanSupplierBlockModel M = new();
            public HashSet<string> Parts = [];
        }

        private async Task SupplierBlocksAsync(PurchasePlanBoardModel board, List<PoLine> pos, List<PlanNeed> needs, Dictionary<Guid, string?> units,
            Dictionary<Guid, string?> ingNames, HashSet<Guid> substituteIds)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today, now = clock.Now;
            var blocks = new Dictionary<(Guid?, DateTime), BlockAcc>();
            BlockAcc Get(Guid? supplierId, DateTime date)
            {
                if (!blocks.TryGetValue((supplierId, date.Date), out var b))
                {
                    b = new BlockAcc { M = { SupplierId = supplierId, Date = date.Date, Key = $"{(supplierId is { } s ? s.ToString("N") : "none")}:{date:yyyy-MM-dd}", Link = BlockLink(supplierId, date.Date) } };
                    blocks[(supplierId, date.Date)] = b;
                }
                return b;
            }

            // Đề nghị bổ sung (phần tăng thêm / lần chạy 19:30) – ghi chú đề nghị của kế hoạch.
            var prIds = pos.Where(p => p.PrId != null).Select(p => p.PrId!.Value).Concat(needs.SelectMany(n => n.Prs.Select(p => p.PrId))).Distinct().ToList();
            var prNotes = prIds.Count == 0 ? [] : await db.PurchaseRequest.AsNoTracking().Where(p => prIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Note);
            string supplementTag = $"(Job {_plan.RunTime(2)})";
            bool IsSupplement(Guid? prId) => prId is { } id && prNotes.GetValueOrDefault(id) is { } n && (n.Contains("BỔ SUNG", StringComparison.Ordinal) || n.Contains(supplementTag, StringComparison.Ordinal));

            // 1. Đơn mua (mọi trạng thái trừ Hủy) – dòng thật của đơn.
            var poIds = pos.Select(p => p.PoId).Distinct().ToList();
            var sendState = await PurchaseOrderSendLog.StateAsync(db, poIds);
            var (_, decreases) = await PurchasePlanRunLog.TodayAsync(db, today);
            // PM-1 (D-180 c, d): đơn Nháp sinh từ phiếu mua = phần phiếu chờ duyệt (không gửi duyệt lẻ) → "Chờ duyệt".
            var poPrIds = pos.Where(p => p.PrId != null).Select(p => p.PrId!.Value).Distinct().ToList();
            var slipIds = (await db.PurchaseRequest.AsNoTracking().Where(r => poPrIds.Contains(r.Id) && r.Note != null && r.Note.StartsWith(PurchaseSlipRules.Marker)).Select(r => r.Id).ToListAsync()).ToHashSet();
            foreach (var p in pos.Where(p => ingNames.ContainsKey(p.IngredientId)))
            {
                var b = Get(p.SupplierId, p.Date);
                bool confirmed = sendState.TryGetValue(p.PoId, out var st) && st.ConfirmedAt != null;
                string part = p.Status switch
                {
                    PurchaseOrderStatus.Approved => "TO_SEND",
                    PurchaseOrderStatus.Draft => p.PrId is { } sp && slipIds.Contains(sp) ? "PENDING" : "DRAFT",
                    PurchaseOrderStatus.PendingApproval => "PENDING",
                    PurchaseOrderStatus.Sent or PurchaseOrderStatus.PartiallyReceived => confirmed ? "CONFIRMED" : "SENT",
                    _ => "CONFIRMED", // Đã nhận / Đóng
                };
                b.Parts.Add(part);
                if (!b.M.ListPurchaseOrderId.Contains(p.PoId))
                {
                    b.M.ListPurchaseOrderId.Add(p.PoId);
                    if (p.Number != null) b.M.ListPurchaseOrderNumber.Add(p.Number);
                    if (part == "TO_SEND") b.M.ListSendId.Add(p.PoId);
                    if (part == "SENT") b.M.ListConfirmId.Add(p.PoId);
                    if (part == "DRAFT") b.M.ListSubmitId.Add(p.PoId);
                }
                if (p.PrId is { } pr && !b.M.ListPurchaseRequestId.Contains(pr))
                {
                    b.M.ListPurchaseRequestId.Add(pr);
                }
                string ingName = ingNames.GetValueOrDefault(p.IngredientId) ?? string.Empty;
                var dec = p.Status == PurchaseOrderStatus.Sent ? decreases.FirstOrDefault(x => x.PurchaseOrderLineId == p.LineId) : null;
                var line = new PurchasePlanBlockLineModel
                {
                    IngredientId = p.IngredientId, IngredientName = ingName, Quantity = p.Quantity, UnitName = units.GetValueOrDefault(p.UnitId), Amount = Math.Round(p.Amount, 0),
                    UnitPrice = p.Quantity > 0 ? Math.Round(p.Amount / p.Quantity, 0) : null, PurchaseOrderId = p.PoId, PurchaseOrderLineId = p.LineId, PurchaseRequestId = p.PrId,
                    IsSubstitute = substituteIds.Contains(p.IngredientId), IsSupplement = IsSupplement(p.PrId),
                    IsDecreased = p.Note?.Contains($"Giảm {ingName} ", StringComparison.Ordinal) == true, DecreaseQuantity = dec?.DecreaseQuantity, Kind = "PO",
                };
                line.Note = LineNote(line, p.Number);
                b.M.ListLine.Add(line);
                if (dec != null)
                {
                    b.M.ListDecrease.Add(dec);
                }
            }

            // 2. Đề nghị chưa lên đơn + phần thiếu của kế hoạch → NCC theo gợi ý chung (chia % → mỗi NCC một phần, hiện ở khối của NCC đó).
            var pickNeeds = new List<(Guid Key, PlanNeed Need, string Kind, decimal Qty)>();
            foreach (var n in needs.Where(n => ingNames.ContainsKey(n.IngredientId)))
            {
                if (n.PrQuantity > 0) pickNeeds.Add((Guid.NewGuid(), n, "PR", n.PrQuantity));
                if (n.Shortage > 0) pickNeeds.Add((Guid.NewGuid(), n, "PLAN", n.Shortage));
            }
            var picks = pickNeeds.Count == 0 ? []
                : await SupplierPick.SuggestAsync(db, uomConversionService, _rules, today, [.. pickNeeds.Select(x => new SupplierPick.Need(x.Key, x.Need.IngredientId, x.Qty, x.Need.BaseUnit, x.Need.Date))], _plan.SplitMaxCorrectionPct);
            foreach (var (key, n, kind, qty) in pickNeeds)
            {
                var pick = picks.GetValueOrDefault(key);
                var parts = pick?.ListSplit.Count > 0
                    ? pick.ListSplit.Select(s => (Id: (Guid?)s.SupplierId, Qty: s.Quantity, Price: s.UnitPrice, Pct: (decimal?)s.Pct)).ToList()
                    : [(pick?.SupplierId, pick?.SupplierId != null ? pick.OrderQuantity ?? qty : qty, pick?.UnitPrice, null)];
                string part;
                // Đề nghị đã duyệt chưa lên đơn mua (đề nghị lập tay / chưa có NCC lúc duyệt) → người mua "Lập đơn mua" ngay trên khối (CreateFromPick, 1 NCC / dòng).
                var pickLines = kind == "PR" ? n.Prs.Where(x => x.Status == PurchaseRequestStatus.Approved).Select(x => x.LineId).ToList() : [];
                if (pickLines.Count > 0 && pick?.SupplierId != null)
                {
                    parts = [(pick.SupplierId, pick.OrderQuantity ?? qty, pick.UnitPrice, null)];
                }
                if (kind == "PR")
                {
                    part = pickLines.Count > 0 ? "PICK" : "PENDING";
                }
                else
                {
                    DateTime by = n.OrderByDate ?? n.Date;
                    part = by <= today ? "DUE" : "PLANNED";
                }
                foreach (var (sid, q, price, pct) in parts)
                {
                    var b = Get(sid, n.Date);
                    b.Parts.Add(part);
                    var pr = kind == "PR" ? n.Prs.FirstOrDefault() : null;
                    if (pr != null && !b.M.ListPurchaseRequestId.Contains(pr.PrId))
                    {
                        b.M.ListPurchaseRequestId.Add(pr.PrId);
                    }
                    var line = new PurchasePlanBlockLineModel
                    {
                        IngredientId = n.IngredientId, IngredientName = n.IngredientName, Quantity = Math.Round(q, 2), UnitName = pick?.UnitName ?? n.UnitName, UnitPrice = price,
                        Amount = Math.Round(q * (price ?? 0m), 0), PurchaseRequestId = pr?.PrId, SplitPct = pct, IsSubstitute = n.IsSubstitute, IsSupplement = IsSupplement(pr?.PrId), Kind = kind,
                        ListPurchaseRequestLineId = part == "PICK" ? pickLines : [],
                    };
                    string? status = kind == "PR" ? n.Prs.Select(x => x.Status).FirstOrDefault() : null;
                    line.Note = LineNote(line, kind == "PR" ? pr?.Number + (status == PurchaseRequestStatus.Draft ? " nháp" : status == PurchaseRequestStatus.Approved ? " đã duyệt – chờ lập đơn" : " chờ duyệt")
                        : part == "DUE" ? $"đến hạn đặt {Day(n.OrderByDate ?? n.Date)}" : $"đặt {Day(n.OrderByDate ?? n.Date)}");
                    b.M.ListLine.Add(line);
                }
            }

            // 3. Hoàn thiện khối: NCC, liên hệ, trạng thái, nút chính, hạn chốt, thứ tự.
            var supIds = blocks.Keys.Where(k => k.Item1 != null).Select(k => k.Item1!.Value).Distinct().ToList();
            var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).Select(s => new { s.Id, s.Name, s.Code, s.Phone, s.ContactPhone, s.Email, s.ContactName }).ToDictionaryAsync(s => s.Id);
            prIds = blocks.Values.SelectMany(b => b.M.ListPurchaseRequestId).Distinct().ToList();
            var prNumbers = prIds.Count == 0 ? [] : await db.PurchaseRequest.AsNoTracking().Where(p => prIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.RequestNumber ?? p.RequestNo);
            TimeSpan cutoff = SupplierCutoff;
            var result = new List<PurchasePlanSupplierBlockModel>();
            foreach (var acc in blocks.Values)
            {
                var m = acc.M;
                if (m.SupplierId is { } sid && sups.TryGetValue(sid, out var s))
                {
                    m.SupplierName = s.Name ?? s.Code;
                    m.Phone = !string.IsNullOrWhiteSpace(s.ContactPhone) ? s.ContactPhone : s.Phone;
                    m.Email = s.Email;
                    m.ContactName = s.ContactName;
                }
                else
                {
                    m.SupplierName = "Chưa có NCC";
                    m.Note = "Chưa có NCC có giá hiệu lực – bấm ⋯ trên dòng để chọn NCC";
                }
                m.ListPurchaseRequestNumber = [.. m.ListPurchaseRequestId.Select(id => prNumbers.GetValueOrDefault(id)).Where(x => x != null).Select(x => x!)];
                m.IsDue = acc.Parts.Contains("DUE");
                m.NeedPick = acc.Parts.Contains("PICK") && m.SupplierId != null;
                m.Status = acc.Parts.Contains("TO_SEND") ? "TO_SEND"
                    : acc.Parts.Contains("PENDING") || acc.Parts.Contains("PICK") || acc.Parts.Contains("DRAFT") ? "PENDING"
                    : acc.Parts.Contains("DUE") || acc.Parts.Contains("PLANNED") ? (acc.Parts.Contains("SENT") && !acc.Parts.Contains("DUE") ? "SENT" : "PLANNED")
                    : acc.Parts.Contains("SENT") ? "SENT" : "CONFIRMED";
                m.NeedSubmit = acc.Parts.Contains("DRAFT");
                m.StatusName = m.Status == "PENDING" && !acc.Parts.Contains("PENDING") ? (m.NeedPick ? "Đã duyệt – chờ lập đơn mua" : m.NeedSubmit ? "Nháp – chờ gửi duyệt" : BlockStatusNames[m.Status])
                    // Phần thiếu đã tới hạn đặt nhưng chưa lập đơn: không gọi "Chưa tới hạn" (kể cả khi khối đã có đơn gửi NCC – nút xác nhận vẫn ở khối).
                    : m.Status == "PLANNED" && m.IsDue ? (acc.Parts.Contains("SENT") ? "Đã gửi 1 phần – còn phần đến hạn đặt" : "Đến hạn đặt – cần lập đơn")
                    : BlockStatusNames[m.Status];
                m.ItemCount = m.ListLine.Select(l => l.IngredientId).Distinct().Count();
                m.Total = m.ListLine.Sum(l => l.Amount);
                m.IsSupplement = m.ListLine.Any(l => l.IsSupplement);
                m.CutoffAt = m.Date.AddDays(-1).Add(cutoff);
                m.IsOverdue = now >= m.CutoffAt && m.Status is "TO_SEND" or "PENDING" or "PLANNED" && m.Date >= today;
                if (m.IsOverdue)
                {
                    m.Note = $"Quá giờ NCC chốt {_plan.SupplierCutoffTime} – gọi NCC hoặc lấy từ tồn";
                }
                (m.PrimaryAction, m.PrimaryText) = m.ListDecrease.Count > 0 ? ("decrease", "Báo NCC giảm")
                    : m.Status == "TO_SEND" ? ("send", "Xem tin & gửi NCC")
                    : m.Status == "SENT" ? ("confirm", "NCC đã xác nhận")
                    : m.NeedPick ? ("pick", "Lập đơn mua")
                    : m.NeedSubmit ? ("submit", "Gửi duyệt")
                    : m.Status == "PENDING" ? ("approve", "Chờ Trưởng mua hàng duyệt")
                    : m.IsDue && m.SupplierId != null ? ("order", "Lập đơn ngay")
                    : (null, null);
                m.Order = m.ListDecrease.Count > 0 ? 0 : m.NeedPick || m.NeedSubmit ? 1 : m.Status switch { "TO_SEND" => 1, "PENDING" => 2, "PLANNED" when m.IsDue => 3, "SENT" => 4, "PLANNED" => 5, _ => 6 };
                m.ListLine = [.. m.ListLine.OrderBy(l => l.IngredientName)];
                result.Add(m);
            }
            board.ListSupplierBlock = [.. result.OrderBy(b => b.Order).ThenBy(b => b.Date).ThenByDescending(b => b.Total).ThenBy(b => b.SupplierName)];

            // Đầu màn (D-166 a): 3 số dẫn tới việc + tiêu đề nói việc + 1 dòng mốc giờ.
            var h = board.Head;
            h.WeeklyOrder = WeeklyOn;
            var live = board.ListSupplierBlock.Where(b => b.Date >= today).ToList();
            h.ToSend = live.Count(b => b.Status == "TO_SEND" || b.NeedPick || b.NeedSubmit);
            h.ToSendAmount = live.Where(b => b.Status == "TO_SEND" || b.NeedPick || b.NeedSubmit).Sum(b => b.Total);
            h.Decrease = live.Count(b => b.ListDecrease.Count > 0);
            h.Pending = live.Count(b => b.Status == "PENDING" && !b.NeedPick && !b.NeedSubmit);
            h.Unconfirmed = live.Count(b => b.Status == "SENT");
            h.Title = h.ToSend + h.Decrease == 0 ? (h.Pending > 0 ? $"Đã gửi đủ cho các NCC · {h.Pending} NCC chờ duyệt" : "Đã gửi đủ cho các NCC")
                : string.Join(" · ", new[] { h.ToSend > 0 ? $"Còn {h.ToSend} NCC cần gửi" : null, h.Decrease > 0 ? $"{h.Decrease} báo giảm" : null }.Where(x => x != null));
            string[] keyJobs = ["PurchasePlan", "PurchasePlanSend", "PurchasePlanSupplement", "LockOrders"];
            h.ListMilestone = [.. board.ListRun.Where(r => keyJobs.Contains(r.JobCode))];
            h.MilestoneText = string.Join(" · ", h.ListMilestone.Select(r => r.JobCode switch
            {
                "PurchasePlan" => $"{r.Time} {(r.Status == "done" ? "đã tính ✓" : r.Status == "error" ? "tính lỗi" : "tính kế hoạch")}",
                "PurchasePlanSend" => $"{r.Time} nhắc gửi" + (h.ToSend > 0 ? $": còn {h.ToSend} NCC" : r.Status == "done" ? " ✓" : string.Empty),
                "PurchasePlanSupplement" => $"{r.Time} {(r.Status == "done" ? "đã tính lần cuối ✓" : "tính lần cuối")}",
                _ => $"{r.Time} NCC chốt",
            }));
        }

        private static string? LineNote(PurchasePlanBlockLineModel l, string? source)
        {
            var parts = new List<string>();
            if (l.IsSubstitute) parts.Add("⇄ thay thế");
            if (l.SplitPct is { } pct) parts.Add($"chia {pct:0.#}%");
            if (l.IsSupplement) parts.Add("bổ sung");
            if (l.IsDecreased) parts.Add("đã giảm");
            if (l.DecreaseQuantity is { } dq) parts.Add($"đề xuất giảm {Qty(dq)}");
            if (!string.IsNullOrWhiteSpace(source)) parts.Add(source!);
            return parts.Count == 0 ? null : string.Join(" · ", parts);
        }
    }
}

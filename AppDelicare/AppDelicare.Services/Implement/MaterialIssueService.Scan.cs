#nullable enable
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Interface;
using System.Globalization;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// LOT-TAG-1 (D-152 e, f): đánh dấu xác nhận lô trên dòng phiếu xuất. GAP-COL-1 (D-182 q – anh duyệt 12/12/2026): cột <c>MaterialIssueLine.LotConfirmed</c>
    /// = đã quét đúng lô; <c>FefoDeviationReason</c> = mã lý do khi quét lô khác còn lô hạn sớm hơn (bắt buộc). Thẻ cũ <c>[LO_OK]</c> / <c>[LECH_FEFO:]</c> đã đổ sang cột (migration 20261212_01).
    /// </summary>
    public static class LotScanTags
    {
        public const string Confirmed = "[LO_OK]";
        public const string DeviationPrefix = "[LECH_FEFO:";

        public static readonly IReadOnlyDictionary<string, string> Reasons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["BROKEN"] = "Lô gợi ý hỏng / hư bao bì",
            ["NOT_FOUND"] = "Không tìm thấy lô gợi ý",
            ["OTHER"] = "Lý do khác",
        };

        public static bool IsConfirmed(MaterialIssueLine l) => l.LotConfirmed;

        /// <summary>Lý do lệch FEFO (chữ) hoặc null.</summary>
        public static string? Deviation(MaterialIssueLine l)
            => string.IsNullOrEmpty(l.FefoDeviationReason) ? null : Reasons.TryGetValue(l.FefoDeviationReason, out var label) ? label : l.FefoDeviationReason;

        /// <summary>Ghi chú bỏ thẻ (hiển thị / ghi sổ).</summary>
        public static string? Clean(string? note)
        {
            if (string.IsNullOrEmpty(note))
            {
                return note;
            }
            string t = note.Replace(Confirmed, string.Empty, StringComparison.Ordinal);
            int at;
            while ((at = t.IndexOf(DeviationPrefix, StringComparison.Ordinal)) >= 0)
            {
                int end = t.IndexOf(']', at);
                t = end < 0 ? t[..at] : t[..at] + t[(end + 1)..];
            }
            t = t.Trim();
            return t.Length == 0 ? null : t;
        }

        /// <summary>Đánh dấu đã xác nhận lô (+ mã lệch FEFO) trên dòng; lời giải thích lệch FEFO nối vào ghi chú (chữ người dùng).</summary>
        public static void Mark(MaterialIssueLine l, string? note, string? reasonCode, string? reasonNote)
        {
            l.LotConfirmed = true;
            if (reasonCode != null)
            {
                l.FefoDeviationReason = reasonCode.ToUpperInvariant();
            }
            string? rest = Clean(note);
            if (reasonCode != null && !string.IsNullOrWhiteSpace(reasonNote))
            {
                rest = string.IsNullOrEmpty(rest) ? "Lệch FEFO: " + reasonNote.Trim() : $"{rest} · Lệch FEFO: {reasonNote.Trim()}";
            }
            l.Note = string.IsNullOrEmpty(rest) ? null : rest.Length > 1000 ? rest[..1000] : rest;
        }
    }

    public partial class MaterialIssueService
    {
        private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

        /// <summary>Kết quả một bước quét trên một phiếu: OK (đã / sẽ ghi) · SAME (đã xác nhận trước, không đổi) · NEED_REASON · SKIP (phiếu không cần lô này) · FAIL.</summary>
        private sealed record ScanStep(string Status, string Message, decimal Moved, MaterialIssueScanModel? Need = null);

        /// <summary>
        /// LOT-TAG-1 (D-152 e, f): quét tem lô khi soạn hàng trên phiếu xuất Nháp.
        /// – Lô trùng dòng chưa xác nhận → đánh dấu đã xác nhận.
        /// – Lô khác (cùng nguyên liệu, xuất được, còn khả dụng tại kho): nếu còn lô hạn sớm hơn chưa dùng → NEED_REASON (báo "Lô X hạn dd/MM đang ở &lt;kệ&gt;"),
        ///   gửi lại kèm lý do → đổi lô cho dòng gợi ý muộn nhất (tách dòng nếu lô quét không đủ), ghi thẻ lệch FEFO; không còn lô sớm hơn → đổi luôn.
        /// – Lô hết hạn / tạm giữ / QC không đạt / khác nguyên liệu → chặn. Ghi AuditChange qua SaveChanges.
        /// </summary>
        public async Task<IResult<MaterialIssueScanModel>> ScanLot(MaterialIssueScanRequest request)
        {
            if (ScanReasonError(request.Reason, request.ReasonNote, out string? reason) is { } bad)
            {
                return Result<MaterialIssueScanModel>.Fail(bad);
            }
            string? reasonNote = request.ReasonNote?.Trim();
            decimal? want = request.Quantity is { } rq && rq > 0 ? rq : null;
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                await DbLocks.DocumentAsync(db, "MaterialIssue", request.Id);
                var issue = await db.MaterialIssue.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.Id && !x.IsDeleted);
                if (issue == null || issue.Status != MaterialIssueStatus.Draft)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MaterialIssueScanModel>.Fail(issue == null ? ConstantHelper.Message.RecordNotFoundMessage : InvalidStatus(issue, "quét lô", MaterialIssueStatus.Draft));
                }
                var (lot, lotError) = await ScanFindLotAsync(db, request.Code);
                if (lot == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MaterialIssueScanModel>.Fail(lotError!);
                }
                string number = LotCodeRules.LotNumberOf(lot);
                var step = await ScanCoreAsync(db, issue, lot, number, want, reason, reasonNote, apply: true);
                if (step.Status is "FAIL" or "SKIP")
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MaterialIssueScanModel>.Fail(step.Message);
                }
                if (step.Status == "NEED_REASON")
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MaterialIssueScanModel>.Success(step.Need!, ConstantHelper.Message.GetAllSuccessfully);
                }
                if (step.Status == "SAME")
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MaterialIssueScanModel>.Success(new MaterialIssueScanModel { Status = "OK", LotNumber = number, Message = step.Message, Detail = await DetailAsync(issue.Id) },
                        ConstantHelper.Message.GetAllSuccessfully);
                }
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<MaterialIssueScanModel>.Success(new MaterialIssueScanModel { Status = "OK", LotNumber = number, Message = step.Message, Detail = await DetailAsync(issue.Id) },
                    ConstantHelper.Message.SaveSuccess);
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<MaterialIssueScanModel>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ScanLot: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// KHO-FIX-2.1 a (D-222 b): quét tem MỘT lần cho cả ca – lô áp cho mọi phiếu xuất ca Nháp của kế hoạch × ca (× kho nếu gửi) có cùng nguyên liệu, trong MỘT transaction.
        /// Giữ đủ luật D-197 (đổi lô, tách dòng, lý do lệch FEFO, chặn lô giữ / hết hạn). "Số lấy từ lô này" chia lần lượt theo thứ tự phiếu (số phiếu).
        /// Kiểm hết các phiếu trước (không ghi gì) rồi mới ghi: một phiếu cần lý do lệch FEFO → hỏi lý do một lần, chưa phiếu nào đổi.
        /// </summary>
        public async Task<IResult<XnkShiftScanModel>> ScanShiftLot(XnkShiftScanRequest request)
        {
            if (ScanReasonError(request.Reason, request.ReasonNote, out string? reason) is { } bad)
            {
                return Result<XnkShiftScanModel>.Fail(bad);
            }
            string? reasonNote = request.ReasonNote?.Trim();
            decimal? want = request.Quantity is { } rq && rq > 0 ? rq : null;
            var ids = await ShiftDraftIdsAsync((request.Tag ?? string.Empty).Trim(), request.WarehouseId is { } w && w != Guid.Empty ? w : null);
            if (ids.Count == 0)
            {
                return Result<XnkShiftScanModel>.Fail(ConstantHelper.Message.ShiftIssueNothing);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                var (lot, lotError) = await ScanFindLotAsync(db, request.Code);
                if (lot == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<XnkShiftScanModel>.Fail(lotError!);
                }
                string number = LotCodeRules.LotNumberOf(lot);
                // Chỉ phiếu có dòng nguyên liệu của lô; khóa theo Id tăng dần (2 người quét cùng ca không khóa chéo).
                var targets = await db.MaterialIssue.AsNoTracking()
                    .Where(i => ids.Contains(i.Id) && db.MaterialIssueLine.Any(l => l.MaterialIssueId == i.Id && !l.IsDeleted && l.Quantity > 0 && l.IngredientId == lot.IngredientId))
                    .ToListAsync();
                foreach (var t in targets.OrderBy(t => t.Id))
                {
                    await DbLocks.DocumentAsync(db, "MaterialIssue", t.Id);
                }
                targets = await db.MaterialIssue.AsNoTracking().Where(i => targets.Select(t => t.Id).Contains(i.Id) && !i.IsDeleted && i.Status == MaterialIssueStatus.Draft).ToListAsync();
                targets = [.. targets.OrderBy(t => ids.IndexOf(t.Id))];
                if (targets.Count == 0)
                {
                    string ing = await db.Ingredient.AsNoTracking().Where(i => i.Id == lot.IngredientId).Select(i => i.Name).FirstOrDefaultAsync() ?? string.Empty;
                    _unitOfWork.RollbackTransaction();
                    return Result<XnkShiftScanModel>.Fail($"Lô {number} ({ing}) không thuộc nguyên liệu nào chờ xuất của ca – lấy nhầm hàng?");
                }

                // Lượt 1: kiểm, không ghi. Lượt 2: ghi lần lượt, "số lấy" giảm dần qua các phiếu.
                var plan = new List<(Model.Entity.MaterialIssue Issue, ScanStep Step)>();
                decimal? left = want;
                foreach (var t in targets)
                {
                    if (left is <= 0)
                    {
                        break;
                    }
                    var step = await ScanCoreAsync(db, t, lot, number, left, reason, reasonNote, apply: false);
                    if (step.Status == "NEED_REASON")
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<XnkShiftScanModel>.Success(new XnkShiftScanModel
                        {
                            Status = "NEED_REASON", LotNumber = number, Message = step.Need!.Message,
                            EarlierLotNumber = step.Need.EarlierLotNumber, EarlierExpiryDate = step.Need.EarlierExpiryDate, EarlierLocationName = step.Need.EarlierLocationName,
                        }, ConstantHelper.Message.GetAllSuccessfully);
                    }
                    if (step.Status == "FAIL")
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<XnkShiftScanModel>.Fail($"{t.IssueNumber ?? t.IssueNo}: {step.Message}");
                    }
                    plan.Add((t, step));
                    if (left != null && step.Status == "OK")
                    {
                        left -= step.Moved;
                    }
                }
                var apply = plan.Where(p => p.Step.Status == "OK").ToList();
                if (apply.Count == 0)
                {
                    _unitOfWork.RollbackTransaction();
                    var same = plan.FirstOrDefault(p => p.Step.Status == "SAME");
                    if (same.Step != null)
                    {
                        return Result<XnkShiftScanModel>.Success(new XnkShiftScanModel { Status = "OK", LotNumber = number, Message = $"Lô {number} đã xác nhận trước đó" },
                            ConstantHelper.Message.GetAllSuccessfully);
                    }
                    return Result<XnkShiftScanModel>.Fail(plan.Select(p => p.Step.Message).FirstOrDefault() ?? $"Lô {number} không cần cho phiếu nào của ca");
                }
                left = want;
                decimal moved = 0;
                var messages = new List<string>();
                foreach (var (t, _) in apply)
                {
                    if (left is <= 0)
                    {
                        break;
                    }
                    var step = await ScanCoreAsync(db, t, lot, number, left, reason, reasonNote, apply: true);
                    if (step.Status != "OK")
                    {
                        // Lượt 1 đã kiểm – khác kết quả nghĩa là dữ liệu vừa đổi giữa chừng: hủy cả lần quét.
                        _unitOfWork.RollbackTransaction();
                        return Result<XnkShiftScanModel>.Fail($"{t.IssueNumber ?? t.IssueNo}: {step.Message}");
                    }
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                    moved += step.Moved;
                    messages.Add(step.Message);
                    if (left != null)
                    {
                        left -= step.Moved;
                    }
                }
                // "Số lấy" còn dư (lô quét còn hàng): đổi tiếp dòng lô khác của các phiếu sang lô quét, cùng transaction – cần lý do lệch FEFO thì hủy cả lần quét.
                foreach (var t in targets)
                {
                    if (left is not > 0)
                    {
                        break;
                    }
                    var step = await ScanCoreAsync(db, t, lot, number, left, reason, reasonNote, apply: true, extend: true);
                    if (step.Status == "NEED_REASON" || step.Status == "FAIL")
                    {
                        _unitOfWork.RollbackTransaction();
                        return step.Status == "FAIL" ? Result<XnkShiftScanModel>.Fail($"{t.IssueNumber ?? t.IssueNo}: {step.Message}")
                            : Result<XnkShiftScanModel>.Success(new XnkShiftScanModel
                            {
                                Status = "NEED_REASON", LotNumber = number, Message = step.Need!.Message,
                                EarlierLotNumber = step.Need.EarlierLotNumber, EarlierExpiryDate = step.Need.EarlierExpiryDate, EarlierLocationName = step.Need.EarlierLocationName,
                            }, ConstantHelper.Message.GetAllSuccessfully);
                    }
                    if (step.Status != "OK")
                    {
                        continue;
                    }
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                    moved += step.Moved;
                    left -= step.Moved;
                    if (!apply.Any(a => a.Issue.Id == t.Id))
                    {
                        apply.Add((t, step));
                    }
                }
                _unitOfWork.CommitTransaction();
                string unit = await db.Ingredient.AsNoTracking().Where(i => i.Id == lot.IngredientId)
                    .Join(db.UnitMeasure.AsNoTracking(), i => i.BaseUnitId, u => u.Id, (i, u) => u.Name).FirstOrDefaultAsync() ?? string.Empty;
                return Result<XnkShiftScanModel>.Success(new XnkShiftScanModel
                {
                    Status = "OK", LotNumber = number, IssueCount = apply.Count, Quantity = moved,
                    Message = (apply.Count == 1 ? messages[0] : $"Lô {number}: đã xác nhận {Qty(moved)} {unit} trên {apply.Count} phiếu của ca").Replace("  ", " "),
                }, ConstantHelper.Message.SaveSuccess);
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<XnkShiftScanModel>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ScanShiftLot: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        private static string? ScanReasonError(string? raw, string? note, out string? reason)
        {
            reason = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim().ToUpperInvariant();
            if (reason != null && !LotScanTags.Reasons.ContainsKey(reason))
            {
                return "Lý do không hợp lệ (BROKEN · NOT_FOUND · OTHER)";
            }
            string? n = note?.Trim();
            if (reason == "OTHER" && (n == null || n.Length < 3))
            {
                return "Lý do khác: ghi rõ lý do (ít nhất 3 ký tự)";
            }
            return null;
        }

        /// <summary>Tìm lô theo mã / link QR và chặn lô tạm giữ / hết hạn / QC không đạt.</summary>
        private async Task<(MaterialLot? Lot, string? Error)> ScanFindLotAsync(AppDelicare.Data.Connection.DatabaseContext db, string? code)
        {
            var lot = await LotCodeRules.FindAsync(db, code);
            if (lot == null)
            {
                return (null, $"Không tìm thấy lô \"{LotCodeRules.Parse(code) ?? code?.Trim()}\"");
            }
            if (InventoryLotRules.BlockReason(lot, _clock.Today) is { } block)
            {
                return (null, block);
            }
            return (lot, null);
        }

        /// <summary>Lõi quét một lô trên một phiếu Nháp (đã khóa). <paramref name="apply"/> = false: chỉ kiểm, không đổi dòng nào. Không SaveChanges.</summary>
        private async Task<ScanStep> ScanCoreAsync(AppDelicare.Data.Connection.DatabaseContext db, Model.Entity.MaterialIssue issue, MaterialLot lot, string number, decimal? want, string? reason, string? reasonNote, bool apply, bool extend = false)
        {
            DateTime today = _clock.Today;
            var lines = await db.MaterialIssueLine.Where(l => l.MaterialIssueId == issue.Id && !l.IsDeleted && l.Quantity > 0).ToListAsync();
            var mine = lines.Where(l => l.IngredientId == lot.IngredientId).ToList();
            if (mine.Count == 0)
            {
                string ing = await db.Ingredient.AsNoTracking().Where(i => i.Id == lot.IngredientId).Select(i => i.Name).FirstOrDefaultAsync() ?? string.Empty;
                return new ScanStep("SKIP", $"Lô {number} ({ing}) không thuộc nguyên liệu nào trên phiếu – lấy nhầm hàng?", 0);
            }

            // 1) Lô đã có trên phiếu: đã xác nhận (quét lại kiện khác cùng lô) → báo, không đổi gì; chưa → xác nhận.
            var same = mine.Where(l => l.MaterialLotId == lot.Id).ToList();
            // extend (quét cả ca, "số lấy" còn dư sau khi xác nhận dòng cùng lô): đổi tiếp dòng lô khác sang lô quét.
            if (same.Count > 0 && same.All(l => LotScanTags.IsConfirmed(l)) && !(extend && mine.Any(l => !LotScanTags.IsConfirmed(l))))
            {
                return new ScanStep("SAME", $"Lô {number} đã xác nhận trước đó", 0);
            }
            var open = same.Where(l => !LotScanTags.IsConfirmed(l)).ToList();
            if (open.Count > 0)
            {
                // LOTX-1 (D-197 b): lấy một phần từ lô gợi ý (vd 1 bao 50 kg của dòng 70 kg) → tách dòng: phần đã quét xác nhận, phần còn lại chờ quét lô khác.
                if (want != null && open.Count == 1 && want.Value < open[0].Quantity)
                {
                    var rest = open[0];
                    string unit = await db.UnitMeasure.AsNoTracking().Where(u => u.Id == rest.UnitId).Select(u => u.Name).FirstOrDefaultAsync() ?? string.Empty;
                    string msg = $"Lô {number}: ghi nhận {Qty(want.Value)} {unit} – tách dòng, còn {Qty(rest.Quantity - want.Value)} {unit} chờ quét lô khác".Replace("  ", " ");
                    if (apply)
                    {
                        rest.Quantity -= want.Value;
                        var taken = NewLine(issue.Id, rest.IngredientId, lot.Id, want.Value, rest.UnitId, null);
                        LotScanTags.Mark(taken, $"Quét lô {number}: lấy {Qty(want.Value)} (tách dòng)", null, null);
                        db.MaterialIssueLine.Add(taken);
                    }
                    return new ScanStep("OK", msg, want.Value);
                }
                if (apply)
                {
                    foreach (var l in open)
                    {
                        LotScanTags.Mark(l, l.Note, null, null);
                    }
                }
                return new ScanStep("OK", $"Đúng lô {number} – đã xác nhận {open.Count} dòng", open.Sum(l => l.Quantity));
            }

            // 2) Lô khác lô gợi ý: tồn + thứ tự xuất của nguyên liệu tại kho (có tính giữ chỗ của lệnh như lúc lập phiếu).
            var candidates = mine.Where(l => !LotScanTags.IsConfirmed(l)).ToList();
            if (candidates.Count == 0)
            {
                return new ScanStep("SKIP", $"Các dòng nguyên liệu của lô {number} trên phiếu đã xác nhận đủ – không cần thêm lô", 0);
            }
            var rows = await InventoryLotRules.LoadAsync(db, today, _rules.ExpiringLotDays, issue.WarehouseId, lot.IngredientId, prepFull: _rules.Prep.IsFull, fullSince: _rules.Prep.FullSince, issueRules: _rules.Issue);
            var own = await ReservationRules.AvailableForOrderAsync(db, [lot.IngredientId], today, issue.ProductionOrderId);
            if (own != null)
            {
                foreach (var row in rows.Where(r => own.ContainsKey(r.BalanceId)))
                {
                    row.AvailableQuantity = own[row.BalanceId];
                }
            }
            bool useFefo = await InventoryLotRules.UseFefoAsync(db, issue.WarehouseId, lot.IngredientId);
            var picks = InventoryLotRules.LotsInPickOrder(rows, useFefo);
            var scanned = picks.FirstOrDefault(p => p.Row.MaterialLotId == lot.Id);
            decimal onIssue = mine.Where(l => l.MaterialLotId == lot.Id).Sum(l => l.Quantity);
            decimal free = (scanned.Row == null ? 0 : scanned.Available) - onIssue;
            if (scanned.Row == null || free <= 0)
            {
                return new ScanStep("SKIP", $"Lô {number} không còn tồn khả dụng tại kho của phiếu", 0);
            }
            // Dòng thay: dòng chưa xác nhận có lô gợi ý xuất muộn nhất (đổi ít lệch FEFO nhất).
            var rank = picks.Select((p, i) => (p.Row.MaterialLotId, i)).GroupBy(x => x.MaterialLotId).ToDictionary(g => g.Key ?? Guid.Empty, g => g.First().i);
            var target = candidates.OrderByDescending(l => rank.GetValueOrDefault(l.MaterialLotId ?? Guid.Empty, int.MaxValue)).ThenByDescending(l => l.Quantity).First();
            if (target.UnitId != scanned.Row.UnitId)
            {
                return new ScanStep("FAIL", string.Format(ConstantHelper.Message.UnitMismatch, scanned.Row.UnitName), 0);
            }
            // LOTX-1 (D-197 c): lô cũ nhất còn khả dụng (sau khi bỏ phần của dòng thay); chỉ hỏi lý do lệch FEFO khi lô quét muộn hơn QUÁ ngưỡng của nhóm hàng
            // (khô > Issue:FefoToleranceDaysDry · tươi / sơ chế / mát / đông ≥ Issue:FefoToleranceDaysFresh). Dưới ngưỡng: chỉ ghi lô thực lấy.
            DateTime? DateOf(InventoryLotBalanceModel r) => (useFefo ? r.ExpiryDate : r.ReceivedDate)?.Date;
            var earlier = picks.Where(p => p.Row.MaterialLotId != lot.Id && InventoryLotRules.IsEarlier(p.Row, scanned.Row, useFefo))
                .Select(p => (p.Row, Left: p.Available - lines.Where(l => l.MaterialLotId == p.Row.MaterialLotId && l.Id != target.Id).Sum(l => l.Quantity)))
                .Where(p => p.Left > 0).OrderBy(p => DateOf(p.Row) ?? DateTime.MaxValue).FirstOrDefault();
            bool fresh = LotPackRules.IsFresh(scanned.Row.StorageType, scanned.Row.ProcessState);
            int daysLater = earlier.Row != null && DateOf(scanned.Row) is { } sd && DateOf(earlier.Row) is { } ed ? (sd - ed).Days : 0;
            bool needReason = earlier.Row != null && LotPackRules.NeedReason(daysLater, fresh, _rules.Issue.FefoToleranceDaysDry, _rules.Issue.FefoToleranceDaysFresh);
            if (needReason && reason == null)
            {
                string? place = rows.Where(r => r.MaterialLotId == earlier.Row.MaterialLotId && r.AvailableQuantity > 0)
                    .OrderByDescending(r => r.AvailableQuantity).Select(r => r.StorageLocationName ?? r.WarehouseName).FirstOrDefault();
                DateTime? date = useFefo ? earlier.Row.ExpiryDate : earlier.Row.ReceivedDate;
                return new ScanStep("NEED_REASON", string.Empty, 0, new MaterialIssueScanModel
                {
                    Status = "NEED_REASON", LotNumber = number,
                    EarlierLotNumber = earlier.Row.LotNumber, EarlierExpiryDate = earlier.Row.ExpiryDate, EarlierLocationName = place,
                    Message = $"Lô {earlier.Row.LotNumber} {(useFefo ? "hạn" : "nhận")} {date?.ToString("dd/MM", ViCulture)} đang ở {place ?? "kho"} – sớm hơn lô {number} {daysLater} ngày, nên xuất trước. Chọn lý do nếu vẫn dùng lô {number}.",
                });
            }

            string? deviation = needReason ? reason : null;
            decimal move = Math.Min(Math.Min(want ?? target.Quantity, target.Quantity), free);
            bool partial = want != null && want.Value < target.Quantity && move == want.Value;
            bool whole = move >= target.Quantity;
            decimal remain = target.Quantity - move;
            string message = (whole ? $"Đã đổi sang lô {number}" : partial ? $"Lô {number}: ghi nhận {Qty(move)} {scanned.Row.UnitName} – tách dòng, còn {Qty(remain)} {scanned.Row.UnitName} chờ quét lô khác".Replace("  ", " ") : $"Lô {number} chỉ còn {Qty(move)} – tách dòng, còn {Qty(remain)} chờ quét lô khác")
                + (deviation != null ? $" (lệch FEFO: {LotScanTags.Reasons[deviation]})" : string.Empty);
            if (!apply)
            {
                return new ScanStep("OK", message, move);
            }
            string? oldLot = target.MaterialLotId is { } oid ? rows.FirstOrDefault(r => r.MaterialLotId == oid)?.LotNumber
                ?? await db.MaterialLot.AsNoTracking().Where(x => x.Id == oid).Select(x => x.LotNumber ?? x.LotNo).FirstOrDefaultAsync() : null;
            string swapNote = $"Đổi lô {oldLot ?? "(không lô)"} → {number}";
            if (whole)
            {
                target.MaterialLotId = lot.Id;
                target.LotId = lot.Id;
                LotScanTags.Mark(target, PurchasingRules.AppendNote(LotScanTags.Clean(target.Note), swapNote), deviation, deviation != null ? reasonNote : null);
            }
            else
            {
                target.Quantity -= move;
                var added = NewLine(issue.Id, target.IngredientId, lot.Id, move, target.UnitId, null);
                LotScanTags.Mark(added, swapNote + $" (tách {Qty(move)})", deviation, deviation != null ? reasonNote : null);
                db.MaterialIssueLine.Add(added);
            }
            return new ScanStep("OK", message, move);
        }

        /// <summary>LOT-TAG-1: thống kê dòng xuất chưa xác nhận lô / lệch FEFO trong <paramref name="days"/> ngày (màn Xuất kho, theo dõi kỷ luật quét).</summary>
        public async Task<IResult<LotScanStatsModel>> GetLotScanStats(int? days)
        {
            try
            {
                int d = Math.Clamp(days ?? 30, 1, 366);
                var db = _unitOfWork.DbContext;
                DateTime fromDate = _clock.Today.AddDays(-d + 1);
                var rows = await (from l in db.MaterialIssueLine.AsNoTracking()
                                  join i in db.MaterialIssue.AsNoTracking() on l.MaterialIssueId equals i.Id
                                  where !l.IsDeleted && !i.IsDeleted && l.MaterialLotId != null && l.Quantity > 0
                                        && ((i.Status == MaterialIssueStatus.Issued && i.IssueDate >= fromDate) || i.Status == MaterialIssueStatus.Draft)
                                  select new { i.Status, l.LotConfirmed, l.FefoDeviationReason }).ToListAsync();
                var issued = rows.Where(r => r.Status == MaterialIssueStatus.Issued).ToList();
                return Result<LotScanStatsModel>.Success(new LotScanStatsModel
                {
                    Days = d,
                    IssuedLines = issued.Count,
                    UnconfirmedLines = issued.Count(r => !r.LotConfirmed),
                    DeviationLines = issued.Count(r => !string.IsNullOrEmpty(r.FefoDeviationReason)),
                    DraftUnconfirmedLines = rows.Count(r => r.Status == MaterialIssueStatus.Draft && !r.LotConfirmed),
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetLotScanStats: ", ex.ToString()));
                throw;
            }
        }
    }
}

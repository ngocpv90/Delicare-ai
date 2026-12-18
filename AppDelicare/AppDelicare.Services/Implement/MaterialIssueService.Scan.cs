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

        /// <summary>
        /// LOT-TAG-1 (D-152 e, f): quét tem lô khi soạn hàng trên phiếu xuất Nháp.
        /// – Lô trùng dòng chưa xác nhận → đánh dấu đã xác nhận.
        /// – Lô khác (cùng nguyên liệu, xuất được, còn khả dụng tại kho): nếu còn lô hạn sớm hơn chưa dùng → NEED_REASON (báo "Lô X hạn dd/MM đang ở &lt;kệ&gt;"),
        ///   gửi lại kèm lý do → đổi lô cho dòng gợi ý muộn nhất (tách dòng nếu lô quét không đủ), ghi thẻ lệch FEFO; không còn lô sớm hơn → đổi luôn.
        /// – Lô hết hạn / tạm giữ / QC không đạt / khác nguyên liệu → chặn. Ghi AuditChange qua SaveChanges.
        /// </summary>
        public async Task<IResult<MaterialIssueScanModel>> ScanLot(MaterialIssueScanRequest request)
        {
            string? reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim().ToUpperInvariant();
            if (reason != null && !LotScanTags.Reasons.ContainsKey(reason))
            {
                return Result<MaterialIssueScanModel>.Fail("Lý do không hợp lệ (BROKEN · NOT_FOUND · OTHER)");
            }
            string? reasonNote = request.ReasonNote?.Trim();
            decimal? want = request.Quantity is { } rq && rq > 0 ? rq : null;
            if (reason == "OTHER" && (reasonNote == null || reasonNote.Length < 3))
            {
                return Result<MaterialIssueScanModel>.Fail("Lý do khác: ghi rõ lý do (ít nhất 3 ký tự)");
            }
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
                var lot = await LotCodeRules.FindAsync(db, request.Code);
                if (lot == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MaterialIssueScanModel>.Fail($"Không tìm thấy lô \"{LotCodeRules.Parse(request.Code) ?? request.Code?.Trim()}\"");
                }
                string number = LotCodeRules.LotNumberOf(lot);
                DateTime today = _clock.Today;
                if (InventoryLotRules.BlockReason(lot, today) is { } block)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MaterialIssueScanModel>.Fail(block);
                }
                var lines = await db.MaterialIssueLine.Where(l => l.MaterialIssueId == issue.Id && !l.IsDeleted && l.Quantity > 0).ToListAsync();
                var mine = lines.Where(l => l.IngredientId == lot.IngredientId).ToList();
                if (mine.Count == 0)
                {
                    string ing = await db.Ingredient.AsNoTracking().Where(i => i.Id == lot.IngredientId).Select(i => i.Name).FirstOrDefaultAsync() ?? string.Empty;
                    _unitOfWork.RollbackTransaction();
                    return Result<MaterialIssueScanModel>.Fail($"Lô {number} ({ing}) không thuộc nguyên liệu nào trên phiếu – lấy nhầm hàng?");
                }

                // 1) Lô đã có trên phiếu: đã xác nhận (quét lại kiện khác cùng lô) → báo, không đổi gì; chưa → xác nhận.
                var same = mine.Where(l => l.MaterialLotId == lot.Id).ToList();
                if (same.Count > 0 && same.All(l => LotScanTags.IsConfirmed(l)))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MaterialIssueScanModel>.Success(new MaterialIssueScanModel
                    {
                        Status = "OK", LotNumber = number, Message = $"Lô {number} đã xác nhận trước đó", Detail = await DetailAsync(issue.Id),
                    }, ConstantHelper.Message.GetAllSuccessfully);
                }
                var open = same.Where(l => !LotScanTags.IsConfirmed(l)).ToList();
                if (open.Count > 0)
                {
                    string okMessage;
                    // LOTX-1 (D-197 b): lấy một phần từ lô gợi ý (vd 1 bao 50 kg của dòng 70 kg) → tách dòng: phần đã quét xác nhận, phần còn lại chờ quét lô khác.
                    if (want != null && open.Count == 1 && want.Value < open[0].Quantity)
                    {
                        var rest = open[0];
                        rest.Quantity -= want.Value;
                        var taken = NewLine(issue.Id, rest.IngredientId, lot.Id, want.Value, rest.UnitId, null);
                        LotScanTags.Mark(taken, $"Quét lô {number}: lấy {Qty(want.Value)} (tách dòng)", null, null);
                        db.MaterialIssueLine.Add(taken);
                        string unit = await _unitOfWork.DbContext.UnitMeasure.AsNoTracking().Where(u => u.Id == rest.UnitId).Select(u => u.Name).FirstOrDefaultAsync() ?? string.Empty;
                        okMessage = $"Lô {number}: ghi nhận {Qty(want.Value)} {unit} – tách dòng, còn {Qty(rest.Quantity)} {unit} chờ quét lô khác".Replace("  ", " ");
                    }
                    else
                    {
                        foreach (var l in open)
                        {
                            LotScanTags.Mark(l, l.Note, null, null);
                        }
                        okMessage = $"Đúng lô {number} – đã xác nhận {open.Count} dòng";
                    }
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                    _unitOfWork.CommitTransaction();
                    return Result<MaterialIssueScanModel>.Success(new MaterialIssueScanModel
                    {
                        Status = "OK", LotNumber = number, Message = okMessage, Detail = await DetailAsync(issue.Id),
                    }, ConstantHelper.Message.SaveSuccess);
                }

                // 2) Lô khác lô gợi ý: tồn + thứ tự xuất của nguyên liệu tại kho (có tính giữ chỗ của lệnh như lúc lập phiếu).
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
                var candidates = mine.Where(l => !LotScanTags.IsConfirmed(l)).ToList();
                if (candidates.Count == 0)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MaterialIssueScanModel>.Fail($"Các dòng nguyên liệu của lô {number} trên phiếu đã xác nhận đủ – không cần thêm lô");
                }
                decimal onIssue = mine.Where(l => l.MaterialLotId == lot.Id).Sum(l => l.Quantity);
                decimal free = (scanned.Row == null ? 0 : scanned.Available) - onIssue;
                if (scanned.Row == null || free <= 0)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MaterialIssueScanModel>.Fail($"Lô {number} không còn tồn khả dụng tại kho của phiếu");
                }
                // Dòng thay: dòng chưa xác nhận có lô gợi ý xuất muộn nhất (đổi ít lệch FEFO nhất).
                var rank = picks.Select((p, i) => (p.Row.MaterialLotId, i)).GroupBy(x => x.MaterialLotId).ToDictionary(g => g.Key ?? Guid.Empty, g => g.First().i);
                var target = candidates.OrderByDescending(l => rank.GetValueOrDefault(l.MaterialLotId ?? Guid.Empty, int.MaxValue)).ThenByDescending(l => l.Quantity).First();
                if (target.UnitId != scanned.Row.UnitId)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<MaterialIssueScanModel>.Fail(string.Format(ConstantHelper.Message.UnitMismatch, scanned.Row.UnitName));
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
                    _unitOfWork.RollbackTransaction();
                    string? place = rows.Where(r => r.MaterialLotId == earlier.Row.MaterialLotId && r.AvailableQuantity > 0)
                        .OrderByDescending(r => r.AvailableQuantity).Select(r => r.StorageLocationName ?? r.WarehouseName).FirstOrDefault();
                    DateTime? date = useFefo ? earlier.Row.ExpiryDate : earlier.Row.ReceivedDate;
                    return Result<MaterialIssueScanModel>.Success(new MaterialIssueScanModel
                    {
                        Status = "NEED_REASON", LotNumber = number,
                        EarlierLotNumber = earlier.Row.LotNumber, EarlierExpiryDate = earlier.Row.ExpiryDate, EarlierLocationName = place,
                        Message = $"Lô {earlier.Row.LotNumber} {(useFefo ? "hạn" : "nhận")} {date?.ToString("dd/MM", ViCulture)} đang ở {place ?? "kho"} – sớm hơn lô {number} {daysLater} ngày, nên xuất trước. Chọn lý do nếu vẫn dùng lô {number}.",
                    }, ConstantHelper.Message.GetAllSuccessfully);
                }

                string? deviation = needReason ? reason : null;
                decimal move = Math.Min(Math.Min(want ?? target.Quantity, target.Quantity), free);
                bool partial = want != null && want.Value < target.Quantity && move == want.Value;
                string? oldLot = target.MaterialLotId is { } oid ? rows.FirstOrDefault(r => r.MaterialLotId == oid)?.LotNumber
                    ?? await db.MaterialLot.AsNoTracking().Where(x => x.Id == oid).Select(x => x.LotNumber ?? x.LotNo).FirstOrDefaultAsync() : null;
                string swapNote = $"Đổi lô {oldLot ?? "(không lô)"} → {number}";
                bool whole = move >= target.Quantity;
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
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<MaterialIssueScanModel>.Success(new MaterialIssueScanModel
                {
                    Status = "OK", LotNumber = number,
                    Message = (whole ? $"Đã đổi sang lô {number}" : partial ? $"Lô {number}: ghi nhận {Qty(move)} {scanned.Row.UnitName} – tách dòng, còn {Qty(target.Quantity)} {scanned.Row.UnitName} chờ quét lô khác".Replace("  ", " ") : $"Lô {number} chỉ còn {Qty(move)} – tách dòng, còn {Qty(target.Quantity)} chờ quét lô khác")
                        + (deviation != null ? $" (lệch FEFO: {LotScanTags.Reasons[deviation]})" : string.Empty),
                    Detail = await DetailAsync(issue.Id),
                }, ConstantHelper.Message.SaveSuccess);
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

using System.Text.RegularExpressions;
using AppDelicare.Services.Interface;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XK-1 (D-195): mọi lần xuất có phiếu – loại lập tay <c>EXTRA</c> (Bổ sung cho bếp, gắn lệnh + mẻ, số mẻ ghi ở Ghi chú như phiếu riêng của mẻ – GAP-PRD-04)
    /// và <c>OTHER</c> (Khác, lý do bắt buộc, không gắn lệnh – GAP-INV-02). Vượt định mức mẻ × (1 + Issue:ExtraWarnPercent) không chặn: bắt lý do,
    /// Ghi chú ghi "Vượt định mức: …" (câu đọc được, chụp lúc lập) để Trưởng kho / COO hậu kiểm ở Chứng từ kho (lọc). Không bảng / cột mới.
    /// </summary>
    public partial class MaterialIssueService
    {
        public const string OverNormText = "Vượt định mức";
        public const string ExtraRequestText = "Bếp xin xuất thêm";
        private static readonly Regex BatchTag = new(@"^" + Regex.Escape(ProductionCode.IssueBatchTag) + @"(\S+)", RegexOptions.Compiled);

        /// <summary>Kiểm loại / mẻ / lý do của phiếu lập tay (trước khi phân bổ lô) – gán lệnh SX của mẻ vào request; trả (ghi chú, lỗi).</summary>
        private async Task<(string? Note, string? Error)> PrepareManualAsync(MaterialIssueCreateRequest request, string? prefix = null)
        {
            string kind = request.IssueKind!.Trim().ToUpperInvariant();
            request.IssueKind = kind;
            string? reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
            string? extraNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            if (!MaterialIssueKind.Manual.Contains(kind))
            {
                return (null, ConstantHelper.Message.IssueKindInvalid);
            }
            if (kind == MaterialIssueKind.Other)
            {
                if (reason == null || reason.Length < 3)
                {
                    return (null, ConstantHelper.Message.IssueOtherReasonRequired);
                }
                request.ProductionOrderId = null;
                return (Join("Khác", "Lý do: " + reason, extraNote), null);
            }
            if (request.ProductionBatchId is not { } batchId || batchId == Guid.Empty)
            {
                return (null, ConstantHelper.Message.IssueExtraBatchRequired);
            }
            var check = await _batches.Value.ExtraCheckAsync(batchId, request.ListLine.Select(l => (l.IngredientId, l.Quantity)));
            if (check == null)
            {
                return (null, ConstantHelper.Message.BatchNotFound);
            }
            if (!check.CanIssue)
            {
                return (null, $"Mẻ {check.BatchNumber} đang {check.BatchStatusName} – không xuất thêm nguyên liệu");
            }
            if (check.ListOver.Count != 0 && (reason == null || reason.Length < 3))
            {
                return (null, string.Format(ConstantHelper.Message.IssueOverNormReasonRequired, string.Join("; ", check.ListOver)));
            }
            request.ProductionOrderId = check.ProductionOrderId;
            return (Join($"{ProductionCode.IssueBatchTag}{check.BatchNumber} – lệnh SX {check.OrderNumber} – {prefix ?? "Bổ sung"}",
                reason == null ? null : "Lý do: " + reason,
                check.ListOver.Count == 0 ? null : $"{OverNormText}: {string.Join("; ", check.ListOver)}",
                extraNote), null);
        }

        private static string Join(params string?[] parts) => string.Join(" – ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));

        /// <summary>
        /// XK-1 (D-195 e): yêu cầu bếp "Xin xuất thêm" = phiếu Bổ sung Nháp, dòng CHƯA chọn lô (kho chọn lô FEFO khi "Lập phiếu xuất" – <see cref="UpdateDraft"/>).
        /// Không kiểm tồn lúc xin (bếp xin cả khi kho đang thiếu – kho trả lời Không xuất). Chạy trong transaction của người gọi.
        /// </summary>
        public async Task<IResult<MaterialIssueDetailModel>> CreateExtraRequestAsync(Guid batchId, Guid warehouseId, string reason, List<MaterialIssueCreateLineRequest> lines)
        {
            var db = _unitOfWork.DbContext;
            var request = new MaterialIssueCreateRequest
            {
                WarehouseId = warehouseId, IssueKind = MaterialIssueKind.Extra, ProductionBatchId = batchId, Reason = reason, ListLine = lines,
            };
            var (note, error) = await PrepareManualAsync(request, ExtraRequestText);
            if (error == null)
            {
                error = await InventoryLotRules.CheckPlaceAsync(db, warehouseId, null)
                    ?? await ProductionRules.CountFractionErrorAsync(db, lines.Select(l => (l.IngredientId, l.UnitId, l.Quantity)));
            }
            if (error != null)
            {
                return Result<MaterialIssueDetailModel>.Fail(error);
            }
            var issue = new MaterialIssue
            {
                Id = Guid.NewGuid(), WarehouseId = warehouseId, ProductionOrderId = request.ProductionOrderId ?? Guid.Empty, IssueDate = _clock.Now,
                Status = MaterialIssueStatus.Draft, Note = note, IssueKind = MaterialIssueKind.Extra,
            };
            string number = await _documentNumberService.NextAsync(DocumentKind.MaterialIssue, _clock.Today);
            issue.IssueNumber = number;
            issue.IssueNo = number;
            _unitOfWork.MaterialIssueRepository.Add(issue);
            foreach (var l in lines)
            {
                _unitOfWork.MaterialIssueLineRepository.Add(NewLine(issue.Id, l.IngredientId, null, l.Quantity, l.UnitId!.Value, l.Note));
            }
            await _unitOfWork.MaterialIssueRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            return Result<MaterialIssueDetailModel>.Success((await DetailAsync(issue.Id))!, ConstantHelper.Message.SaveSuccess);
        }

        /// <summary>
        /// XK-1: sửa dòng / lô / số của phiếu xuất Nháp (mọi loại) – dòng không chọn lô tự phân bổ FEFO / FIFO, lô Tạm giữ / hết hạn / QC chặn (như Create).
        /// Dùng cho: kho xử lý yêu cầu bếp xin xuất thêm (chọn lô rồi ghi sổ), đổi / chia lô của phiếu ca khi lô gắn sẵn thiếu tồn (WH2-E15-1).
        /// Phiếu Bổ sung kiểm lại định mức (vượt → bắt lý do). <c>Post = true</c> → ghi sổ ngay sau khi lưu.
        /// </summary>
        public async Task<IResult<MaterialIssueDetailModel>> UpdateDraft(MaterialIssueUpdateDraftRequest request)
        {
            var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                await DbLocks.DocumentAsync(db, "MaterialIssue", request.Id);
                var issue = _unitOfWork.MaterialIssueRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
                if (issue != null && await AccountingPeriodRules.LockedMessageAsync(db, issue.IssueDate, "sửa phiếu xuất") is { } periodLocked)
                {
                    return Fail(periodLocked);
                }
                if (issue == null || issue.Status != MaterialIssueStatus.Draft)
                {
                    return Fail(issue == null ? ConstantHelper.Message.RecordNotFoundMessage : InvalidStatus(issue, "sửa phiếu xuất", MaterialIssueStatus.Draft));
                }
                string? reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
                string? note = issue.Note;
                if (issue.IssueKind == MaterialIssueKind.Extra && BatchOf(issue) is { } batchNumber)
                {
                    var batchId = await db.ProductionBatch.AsNoTracking()
                        .Where(b => b.ProductionOrderId == issue.ProductionOrderId && !b.IsDeleted && (b.BatchNumber == batchNumber || b.BatchNo == batchNumber))
                        .Select(b => (Guid?)b.Id).FirstOrDefaultAsync();
                    var check = batchId == null ? null : await _batches.Value.ExtraCheckAsync(batchId.Value, request.ListLine.Select(l => (l.IngredientId, l.Quantity)), issue.Id);
                    if (check != null && check.ListOver.Count != 0)
                    {
                        bool hasReason = reason != null && reason.Length >= 3 || (note?.Contains("Lý do:") ?? false);
                        if (!hasReason)
                        {
                            return Fail(string.Format(ConstantHelper.Message.IssueOverNormReasonRequired, string.Join("; ", check.ListOver)));
                        }
                        note = Regex.Replace(note ?? string.Empty, @"\s–\s" + OverNormText + @":[^–]*", string.Empty);
                        note = Join(note, reason == null || (note?.Contains(reason) ?? false) ? null : "Lý do kho: " + reason, $"{OverNormText}: {string.Join("; ", check.ListOver)}");
                    }
                }
                var warnings = new List<string>();
                var (_, lines, error) = await BuildIssueAsync(new MaterialIssueCreateRequest
                {
                    WarehouseId = issue.WarehouseId, ProductionOrderId = issue.ProductionOrderId == Guid.Empty ? null : issue.ProductionOrderId, ListLine = request.ListLine,
                }, warnings);
                if (error != null)
                {
                    return Fail(error);
                }
                foreach (var old in await db.MaterialIssueLine.Where(l => l.MaterialIssueId == issue.Id && !l.IsDeleted).ToListAsync())
                {
                    _unitOfWork.MaterialIssueLineRepository.Update(old);
                }
                await _unitOfWork.MaterialIssueLineRepository.CommitAsync(ConstantHelper.TypeSave.Delete);
                foreach (var line in lines!)
                {
                    line.MaterialIssueId = issue.Id;
                    _unitOfWork.MaterialIssueLineRepository.Add(line);
                }
                issue.Note = note;
                _unitOfWork.MaterialIssueRepository.Update(issue);
                await _unitOfWork.MaterialIssueRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                tran.Dispose();
                if (request.Post)
                {
                    var posted = await Post(new InventoryDocumentActionRequest { Id = issue.Id });
                    posted.Data?.ListWarning.AddRange(warnings);
                    return posted;
                }
                var detail = await DetailAsync(issue.Id);
                detail!.ListWarning.AddRange(warnings);
                return Result<MaterialIssueDetailModel>.Success(detail, ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " UpdateDraft: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                tran.Dispose();
                throw;
            }

            IResult<MaterialIssueDetailModel> Fail(string message)
            {
                _unitOfWork.RollbackTransaction();
                tran.Dispose();
                return Result<MaterialIssueDetailModel>.Fail(message);
            }
        }

        /// <summary>Số mẻ ghi ở đầu Ghi chú của phiếu riêng của mẻ / phiếu Bổ sung ("Mẻ ME-… – …").</summary>
        public static string? BatchOf(MaterialIssue issue) => issue.Note is { } n && BatchTag.Match(n) is { Success: true } m ? m.Groups[1].Value : null;

        /// <summary>Phiếu Bổ sung Nháp do bếp xin (chưa chọn lô / Ghi chú "Bếp xin xuất thêm").</summary>
        public static bool IsKitchenRequest(MaterialIssue issue) => issue.IssueKind == MaterialIssueKind.Extra && (issue.Note?.Contains(ExtraRequestText) ?? false);
    }
}

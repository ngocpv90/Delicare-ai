using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using AppDelicare.Services.Interface;
using Serilog;
using System.Net;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// BIZ-2.5 (D-77 – C4): phiếu xuất Nháp theo ca do hệ thống tạo khi phát hành lệnh (thẻ <c>[XUAT_CA:&lt;số KH&gt;|&lt;mã ca&gt;]</c> đầu Note – GAP-BIZ-02).
    /// Kho xem theo nhóm ca, sửa số / lô từng phiếu như phiếu thường rồi <b>Ghi sổ cả ca</b> (mỗi phiếu ghi như MaterialIssue/Post – kiểm lô, tồn, trừ giữ chỗ).
    /// </summary>
    public partial class MaterialIssueService
    {
        private const string ShiftTagPrefix = "[XUAT_CA:";

        /// <summary>
        /// GAP-COL-1 P2: phiếu xuất ca nhận diện bằng cột (IssueKind = SHIFT, ProductionPlanId, ShiftCode). Khóa nhóm "[XUAT_CA:&lt;số KH&gt;|&lt;mã ca&gt;]"
        /// chỉ còn là mã nhóm trả cho giao diện / PostShift (API giữ nguyên) – không lưu trong ghi chú.
        /// </summary>
        private static (string Tag, string? Plan, string? Shift)? ShiftTagOf(string? note)
        {
            if (string.IsNullOrEmpty(note) || !note.StartsWith(ShiftTagPrefix, StringComparison.Ordinal))
            {
                return null;
            }
            int end = note.IndexOf(']');
            if (end < 0)
            {
                return null;
            }
            string tag = note[..(end + 1)];
            var parts = note[ShiftTagPrefix.Length..end].Split('|');
            return (tag, parts.ElementAtOrDefault(0), parts.ElementAtOrDefault(1));
        }

        /// <summary>Phiếu xuất ca Nháp của nhóm (khóa "[XUAT_CA:số KH|ca]").</summary>
        private async Task<List<Guid>> ShiftDraftIdsAsync(string tag, Guid? warehouseId = null)
        {
            var db = _unitOfWork.DbContext;
            if (ShiftTagOf(tag) is not { } t)
            {
                return [];
            }
            var planIds = await db.ProductionPlan.AsNoTracking().Where(p => p.PlanNumber == t.Plan || p.PlanNo == t.Plan).Select(p => (Guid?)p.Id).ToListAsync();
            return await db.MaterialIssue.AsNoTracking()
                .Where(i => !i.IsDeleted && i.Status == MaterialIssueStatus.Draft && i.IssueKind == MaterialIssueKind.Shift && i.ShiftCode == t.Shift && planIds.Contains(i.ProductionPlanId)
                    && (warehouseId == null || i.WarehouseId == warehouseId))
                .OrderBy(i => i.IssueNumber).Select(i => i.Id).ToListAsync();
        }

        public async Task<IResults<MaterialIssueShiftGroupModel>> GetShiftGroups(DateTime? fromDate)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime from = (fromDate ?? _clock.Today.AddDays(-1)).Date;
                var issues = await db.MaterialIssue.AsNoTracking()
                    .Where(i => !i.IsDeleted && i.IssueKind == MaterialIssueKind.Shift && i.IssueDate >= from && i.Status != MaterialIssueStatus.Cancelled)
                    .ToListAsync();
                var planIds = issues.Where(i => i.ProductionPlanId != null).Select(i => i.ProductionPlanId!.Value).Distinct().ToList();
                var planNumbers = await db.ProductionPlan.AsNoTracking().Where(p => planIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.PlanNumber ?? p.PlanNo);
                var orderIds = issues.Select(i => i.ProductionOrderId).Distinct().ToList();
                var orderNumbers = await db.ProductionOrder.AsNoTracking().Where(o => orderIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.ProductionOrderNumber ?? o.ProductionOrderNo);
                var issueIds = issues.Select(i => i.Id).ToList();
                var lineCounts = await db.MaterialIssueLine.AsNoTracking().Where(l => issueIds.Contains(l.MaterialIssueId) && !l.IsDeleted)
                    .GroupBy(l => l.MaterialIssueId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
                // FIX-E2E-1.8: tên ca cho giao diện (không hiện mã TRUA / SANG_6H).
                var shiftNames = (await db.Shift.AsNoTracking().Where(x => !x.IsDeleted && x.Code != null).Select(x => new { x.Code, x.Name }).ToListAsync())
                    .GroupBy(x => x.Code!).ToDictionary(g => g.Key, g => g.First().Name);
                var groups = issues.Select(i => (Issue: i, Tag: ShiftTagOf(ProductionPlanService.ShiftIssueTag(i.ProductionPlanId is { } p ? planNumbers.GetValueOrDefault(p) : null, i.ShiftCode))))
                    .Where(x => x.Tag != null)
                    .GroupBy(x => x.Tag!.Value.Tag)
                    .Select(g => new MaterialIssueShiftGroupModel
                    {
                        Tag = g.Key, PlanNumber = g.First().Tag!.Value.Plan, ShiftCode = g.First().Tag!.Value.Shift, ShiftName = shiftNames.GetValueOrDefault(g.First().Tag!.Value.Shift ?? string.Empty), IssueDate = g.Min(x => x.Issue.IssueDate),
                        DraftCount = g.Count(x => x.Issue.Status == MaterialIssueStatus.Draft), IssuedCount = g.Count(x => x.Issue.Status == MaterialIssueStatus.Issued),
                        ListIssue = [.. g.OrderBy(x => x.Issue.IssueNumber).Select(x => new MaterialIssueShiftItemModel
                        {
                            Id = x.Issue.Id, IssueNumber = x.Issue.IssueNumber ?? x.Issue.IssueNo, Status = x.Issue.Status,
                            ProductionOrderNumber = orderNumbers.GetValueOrDefault(x.Issue.ProductionOrderId), LineCount = lineCounts.GetValueOrDefault(x.Issue.Id),
                        })],
                    })
                    .OrderByDescending(g => g.DraftCount > 0).ThenBy(g => g.IssueDate).ThenBy(g => g.ShiftCode).ToList();
                return new Results<MaterialIssueShiftGroupModel>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK), ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = groups, TotalRecords = groups.Count,
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetShiftGroups: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<int>> PostShift(MaterialIssueShiftRequest request)
        {
            try
            {
                return await PostShiftCoreAsync(request.Tag.Trim(), null);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PostShift: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>XNK-1.2 (D-218 d): Ghi sổ phiếu xuất ca Nháp của một kho trong nhóm kế hoạch × ca (mỗi kho một khối trên màn Xuất cho bếp).</summary>
        public async Task<IResult<int>> PostShiftByWarehouse(XnkShiftPostRequest request)
        {
            try
            {
                if (request.WarehouseId == Guid.Empty)
                {
                    return Result<int>.Fail(ConstantHelper.Message.XnkShiftWarehouseRequired, 0);
                }
                return await PostShiftCoreAsync((request.Tag ?? string.Empty).Trim(), request.WarehouseId);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PostShiftByWarehouse: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>XNK-1.2: chạy bù phiếu xuất ca (giữ chỗ + thêm phần thiếu đang có tồn) – màn Xuất cho bếp gọi khi mở.</summary>
        public async Task<IResult<ShiftIssueSyncResult>> SyncShiftIssues(XnkShiftSyncRequest request)
        {
            try
            {
                var result = await _shiftSync.Value.SyncOpenShiftsAsync((request.Date ?? _clock.Today).Date);
                return Result<ShiftIssueSyncResult>.Success(result, ConstantHelper.Message.Successfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SyncShiftIssues: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>XNK-1.1 (D-218 f): kho chọn Lấy số mới / Giữ số cũ cho ca đã giảm suất sau chốt.</summary>
        public async Task<IResult<int>> ResolveShiftDecrease(XnkShiftDecreaseRequest request)
        {
            try
            {
                return await _shiftSync.Value.ResolveDecreaseAsync(request);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ResolveShiftDecrease: ", ex.ToString()));
                throw;
            }
        }

        /// <inheritdoc/>
        public Task<List<XnkOrderNeedModel>> XnkOrderNeedsAsync(IReadOnlyCollection<Guid> productionOrderIds) => _shiftSync.Value.GetOrderNeedsAsync(productionOrderIds);

        /// <summary>
        /// KHO-FIX-2.1 d (D-222 b): hủy cả lần xuất của ca (mọi phiếu ca Đã ghi sổ của kế hoạch × ca, × kho nếu gửi). Kiểm hết trước: một phiếu không hủy được
        /// (bếp đã nhận, mẻ đã nấu, kỳ đã khóa) → không hủy phiếu nào, báo từng phiếu và lý do. Hủy trong MỘT transaction ngoài (Cancel từng phiếu dùng chung) –
        /// hàng về tồn, giữ chỗ lại cho ca như MaterialIssue/Cancel.
        /// </summary>
        public async Task<IResult<int>> CancelShift(XnkShiftCancelRequest request)
        {
            string? reason = request.Reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length < 3)
            {
                return Result<int>.Fail(ConstantHelper.Message.IssueCancelReasonRequired, 0);
            }
            var db = _unitOfWork.DbContext;
            try
            {
                if (ShiftTagOf((request.Tag ?? string.Empty).Trim()) is not { } t)
                {
                    return Result<int>.Fail(ConstantHelper.Message.ShiftIssueNothing, 0);
                }
                Guid? wh = request.WarehouseId is { } w && w != Guid.Empty ? w : null;
                var planIds = await db.ProductionPlan.AsNoTracking().Where(p => p.PlanNumber == t.Plan || p.PlanNo == t.Plan).Select(p => (Guid?)p.Id).ToListAsync();
                var issues = await db.MaterialIssue.AsNoTracking()
                    .Where(i => !i.IsDeleted && i.Status == MaterialIssueStatus.Issued && i.IssueKind == MaterialIssueKind.Shift && i.ShiftCode == t.Shift && planIds.Contains(i.ProductionPlanId)
                        && (wh == null || i.WarehouseId == wh))
                    .OrderBy(i => i.IssueNumber).ToListAsync();
                if (issues.Count == 0)
                {
                    return Result<int>.Fail(ConstantHelper.Message.ShiftCancelNothing, 0);
                }
                var blocked = new List<string>();
                foreach (var i in issues)
                {
                    string no = i.IssueNumber ?? i.IssueNo ?? "Phiếu xuất";
                    if (await AccountingPeriodRules.LockedMessageAsync(db, i.IssueDate, "hủy phiếu xuất") is { } locked)
                    {
                        blocked.Add(no + ": " + locked);
                    }
                    else if (await CancelBlockedAsync(db, i) is { } why)
                    {
                        blocked.Add(no + ": " + why);
                    }
                }
                if (blocked.Count > 0)
                {
                    return Result<int>.Fail(string.Format(ConstantHelper.Message.ShiftCancelBlocked, string.Join("; ", blocked)), 0);
                }
                await using var outer = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync() : null;
                foreach (var i in issues)
                {
                    var r = await Cancel(new MaterialIssueCancelRequest { Id = i.Id, Reason = reason });
                    if (r.ResponseCode != 200)
                    {
                        if (outer != null)
                        {
                            await outer.RollbackAsync();
                        }
                        return Result<int>.Fail(string.Format(ConstantHelper.Message.ShiftCancelBlocked, (i.IssueNumber ?? i.IssueNo) + ": " + r.ResponseMessage), 0);
                    }
                }
                if (outer != null)
                {
                    await outer.CommitAsync();
                }
                // Hủy đã giữ chỗ lại cho ca (RestoreReservationsAfterCancelAsync) nhưng chạy bù chỉ đặt phần giữ MỚI lên phiếu → lập lại phiếu Nháp từ giữ chỗ đang có
                // (giữ − đang ở phiếu Nháp, lặp lại không nhân đôi) để kho quét / ghi sổ lại ngay.
                try
                {
                    await _shiftSync.Value.CreateShiftDraftsAsync([.. issues.Select(i => i.ProductionOrderId).Where(o => o != Guid.Empty).Distinct()]);
                }
                catch (Exception ex)
                {
                    Log.Warning(string.Concat("[", GetType().Name, "]", " CancelShift – lập lại phiếu Nháp: ", ex.Message));
                }
                return Result<int>.Success(issues.Count, string.Format(ConstantHelper.Message.ShiftCancelDone, issues.Count));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CancelShift: ", ex.ToString()));
                throw;
            }
        }

        private async Task<IResult<int>> PostShiftCoreAsync(string tag, Guid? warehouseId)
        {
            {
                var ids = await ShiftDraftIdsAsync(tag, warehouseId);
                if (ids.Count == 0)
                {
                    return Result<int>.Fail(ConstantHelper.Message.ShiftIssueNothing, 0);
                }
                int posted = 0;
                var errors = new List<string>();
                var waitScan = new List<string>();
                foreach (Guid id in ids)
                {
                    string no = await _unitOfWork.DbContext.MaterialIssue.AsNoTracking().Where(i => i.Id == id).Select(i => i.IssueNumber ?? i.IssueNo).FirstOrDefaultAsync() ?? "Phiếu xuất";
                    // LOTX-1 (D-197 e): phiếu chỉ còn hàng tươi chưa quét → giữ Nháp, báo "chờ quét tem"; phiếu lẫn → dòng tươi tách sang Nháp mới, phần còn lại ghi sổ.
                    var r = await PostOrKeepDraft(id, "Ghi sổ cả ca");
                    var fresh = r.Data?.ListWarning.Where(w => w.Contains("chưa quét tem", StringComparison.Ordinal)).ToList() ?? [];
                    waitScan.AddRange(fresh);
                    if (r.ResponseCode == 200 && r.Data?.MaterialIssue?.Status == MaterialIssueStatus.Issued)
                    {
                        posted++;
                    }
                    else if (r.ResponseCode == 200)
                    {
                        continue;
                    }
                    else
                    {
                        errors.Add(no + ": " + r.ResponseMessage);
                    }
                }
                string message = string.Format(ConstantHelper.Message.ShiftIssuePosted, posted, errors.Count == 0 ? string.Empty : $" – {errors.Count} phiếu lỗi: " + string.Join("; ", errors))
                    + (waitScan.Count == 0 ? string.Empty : string.Format(ConstantHelper.Message.ShiftIssueWaitScan, string.Join("; ", waitScan)));
                return posted == 0 ? Result<int>.Fail(message, 0) : Result<int>.Success(posted, message);
            }
        }
    }
}

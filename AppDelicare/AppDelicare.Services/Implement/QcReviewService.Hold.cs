using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// QA-1.2: tab "Sự cố &amp; phản ánh" (sự cố NCC đang mở – mới / quá hạn lên đầu, phản ánh khách nhóm chất lượng / ATTP, tạm giữ khẩn cấp chờ COO),
    /// COO quyết tạm giữ (Thả / Đề xuất hủy), nhóm được giao ghi khắc phục, nhắc quá hạn (BotWatch).
    /// </summary>
    public partial class QcReviewService
    {
        public const string DecisionRelease = "RELEASE", DecisionDispose = "DISPOSE";
        private static readonly string[] QualityComplaints = ["QUALITY", "HYGIENE"];
        private static readonly string[] OpenComplaint = [ComplaintStatus.Open, ComplaintStatus.InProgress];

        private sealed record Hold(Mark Mark, string Target, DateTime DueAt, string Item, string? Reason);

        private static DateTime ParseAt(string? s, DateTime fallback)
            => DateTime.TryParseExact(s, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : fallback;

        /// <summary>Tạm giữ khẩn cấp chưa có quyết định của COO (và lô / mẻ vẫn còn giữ).</summary>
        private async Task<List<Hold>> OpenHoldListAsync(List<Mark> marks)
        {
            var decided = marks.Where(m => m.Action == ActionHoldDecide).Select(m => m.IdChange).ToHashSet();
            var holds = marks.Where(m => m.Action == ActionHold && !decided.Contains(m.IdChange)).GroupBy(m => m.IdChange).Select(g => g.Last()).Select(m =>
            {
                var parts = (m.Note ?? string.Empty).Split('|', 3);
                return new Hold(m, m.Code, ParseAt(parts.ElementAtOrDefault(0), m.At.AddHours(Rules.Qc.HoldDecideHours)), parts.ElementAtOrDefault(1) ?? string.Empty, parts.ElementAtOrDefault(2));
            }).ToList();
            if (holds.Count == 0)
            {
                return holds;
            }
            var ids = holds.Select(h => h.Mark.IdChange).ToList();
            var lotsHeld = await Db.MaterialLot.AsNoTracking().Where(l => ids.Contains(l.Id) && l.Status == MaterialLotStatus.OnHold).Select(l => l.Id).ToListAsync();
            var batchesOpen = await Db.ProductionBatch.AsNoTracking().Where(b => ids.Contains(b.Id) && b.Status != ProductionBatchStatus.Failed).Select(b => b.Id).ToListAsync();
            return [.. holds.Where(h => h.Target == "LOT" ? lotsHeld.Contains(h.Mark.IdChange) : batchesOpen.Contains(h.Mark.IdChange)).OrderBy(h => h.DueAt)];
        }

        private async Task<List<QcReviewIssueModel>> IssuesAsync(List<Mark> marks)
        {
            DateTime now = clock.Now;
            var list = new List<QcReviewIssueModel>();
            var names = await CommonAccess.UserNamesAsync(Db, marks.Where(m => m.Action == ActionHold).Select(m => m.By));
            foreach (var h in await OpenHoldListAsync(marks))
            {
                bool late = h.DueAt < now;
                list.Add(new QcReviewIssueModel
                {
                    Kind = "HOLD", Id = h.Mark.IdChange, TargetType = h.Target, At = h.Mark.At, DueAt = h.DueAt, IsOverdue = late, Tone = "r",
                    Item = $"{h.Item} · Tạm giữ khẩn cấp",
                    Who = $"QA {(h.Mark.By is { } b ? names.GetValueOrDefault(b) : null)} giữ {h.Mark.At:HH:mm dd/MM}" + (string.IsNullOrWhiteSpace(h.Reason) ? string.Empty : $" – {h.Reason}"),
                    Status = late ? $"Quá hạn COO quyết ({h.DueAt:HH:mm dd/MM})" : $"Chờ COO quyết (hạn {h.DueAt:HH:mm})",
                    Link = h.Target == "LOT" ? "#/scm-lot?id=" + h.Mark.IdChange : "#/prod-batch?id=" + h.Mark.IdChange,
                    ListTrace = TraceLines(h.Target == "LOT" ? await TraceRules.ForwardFromLotAsync(Db, h.Mark.IdChange, Rules) : await TraceRules.FromBatchAsync(Db, h.Mark.IdChange, Rules)),
                });
            }
            // KHO-FIX-1.2 (D-220): lô thô quá hạn khi đang sơ chế – giữ tồn, chặn nhập kho, QA kết luận Dùng được (hạn mới) / Không dùng (hủy).
            foreach (var e in await InventoryLotRules.ExpiredInPrepAsync(Db, clock.Today))
            {
                list.Add(new QcReviewIssueModel
                {
                    Kind = "EXP", Id = e.LotId, TargetType = "LOT", At = e.ExpiryDate, IsOverdue = true, Tone = "r",
                    Item = $"Lô {e.LotNo} · {e.IngredientName} · quá hạn {e.ExpiryDate:dd/MM} khi đang sơ chế",
                    Who = $"{e.Quantity.ToString("0.###", CultureInfo.GetCultureInfo("vi-VN"))} {e.UnitName} trong phiếu {string.Join(", ", e.Orders)} – Kho chưa nhập kho được",
                    Status = "Chờ QA kết luận", Link = "#/scm-lot?id=" + e.LotId,
                });
            }
            var issues = await (from s in Db.SupplierIssue.AsNoTracking()
                                join p in Db.Supplier.AsNoTracking() on s.SupplierId equals p.Id into pj
                                from p in pj.DefaultIfEmpty()
                                where !s.IsDeleted && s.IssueType != "RETURN" && s.IssueStatus != SupplierIssueStatus.Closed && s.IssueStatus != SupplierIssueStatus.Resolved
                                orderby s.ReportedAt descending
                                select new { s.Id, s.Description, s.IssueStatus, s.ReportedAt, s.DueAt, s.Severity, Supplier = p != null ? p.Name : null }).Take(50).ToListAsync();
            foreach (var s in issues)
            {
                bool late = s.DueAt != null && s.DueAt < now;
                bool fresh = s.IssueStatus == ReceivingCode.IssueOpen;
                list.Add(new QcReviewIssueModel
                {
                    Kind = "NCC", Id = s.Id, At = s.ReportedAt, DueAt = s.DueAt, IsOverdue = late, Tone = late ? "r" : fresh ? "b" : "o",
                    Item = $"Sự cố NCC · {s.Supplier} · {Cut(s.Description ?? string.Empty, 120)}",
                    Who = s.Severity == ReceivingCode.SeverityHigh ? "Mức cao" : "Mức trung bình",
                    Status = late ? "Quá hạn" : fresh ? "Mới" : "Đang xử lý", Link = "#/qc-supplier-issue?id=" + s.Id,
                });
            }
            var complaints = await (from c in Db.CustomerComplaint.AsNoTracking()
                                    join k in Db.Customer.AsNoTracking() on c.CustomerId equals k.Id into kj
                                    from k in kj.DefaultIfEmpty()
                                    where !c.IsDeleted && QualityComplaints.Contains(c.CategoryCode!) && OpenComplaint.Contains(c.ComplaintStatus!)
                                    orderby c.ReceivedAt descending
                                    select new { c.Id, c.ComplaintNo, c.Description, c.ComplaintStatus, c.ReceivedAt, c.SlaDueAt, Customer = k != null ? k.Name : null }).Take(30).ToListAsync();
            foreach (var c in complaints)
            {
                bool late = c.SlaDueAt != null && c.SlaDueAt < now;
                list.Add(new QcReviewIssueModel
                {
                    Kind = "KH", Id = c.Id, At = c.ReceivedAt, DueAt = c.SlaDueAt, IsOverdue = late, Tone = late ? "r" : c.ComplaintStatus == ComplaintStatus.Open ? "b" : "o",
                    Item = $"Phản ánh {c.ComplaintNo} · {c.Customer} · {Cut(c.Description ?? string.Empty, 100)}",
                    Who = "CSKH", Status = late ? "Quá hạn" : c.ComplaintStatus == ComplaintStatus.Open ? "Mới" : "Đang xử lý", Link = "#/log-complaint?id=" + c.Id,
                });
            }
            // Tạm giữ lên đầu; sau đó quá hạn → mới → còn lại (QA-E14-3 phần sắp xếp).
            return [.. list.OrderBy(i => i.Kind is "HOLD" or "EXP" ? 0 : 1).ThenByDescending(i => i.IsOverdue).ThenBy(i => i.Status == "Mới" ? 0 : 1).ThenByDescending(i => i.At)];
        }

        /// <summary>Nhóm người dùng có quyền Sửa màn của từng khu (giao việc khắc phục) – theo ma trận quyền, không theo tên nhóm.</summary>
        private async Task<List<QcReviewAssigneeModel>> AssigneesAsync()
        {
            var links = Areas.ToDictionary(a => "#/" + a.Value.Screen, a => a.Key);
            var keys = links.Keys.ToList();
            var rows = await (from r in Db.UserRole.AsNoTracking()
                              join m in Db.ObjectMenu.AsNoTracking() on r.ObjectMenuId equals m.Id
                              join g in Db.UserGroup.AsNoTracking() on r.UserGroupId equals g.Id
                              where !r.IsDeleted && !m.IsDeleted && !g.IsDeleted && r.AllowEdit && keys.Contains(m.MetaLink!)
                              select new { m.MetaLink, g.Id, g.Name }).Distinct().ToListAsync();
            return [.. rows.Select(r => new QcReviewAssigneeModel { Area = links[r.MetaLink!], UserGroupId = r.Id, Name = r.Name ?? string.Empty }).OrderBy(a => a.Area).ThenBy(a => a.Name)];
        }

        public async Task<IResult<QcReviewActResultModel>> DecideHold(QcHoldDecideRequest request)
        {
            string decision = request?.Decision?.Trim().ToUpperInvariant() ?? string.Empty;
            if (request == null || decision is not (DecisionRelease or DecisionDispose))
            {
                return Result<QcReviewActResultModel>.Fail(ConstantHelper.Message.QcHoldDecisionInvalid);
            }
            try
            {
                var me = currentActor.RequireActor().UserId;
                var hold = (await OpenHoldListAsync(await MarksAsync(clock.Today.AddDays(-31)))).FirstOrDefault(h => h.Mark.IdChange == request.Id);
                if (hold == null)
                {
                    return Result<QcReviewActResultModel>.Fail(ConstantHelper.Message.QcHoldNotFound);
                }
                string note = string.IsNullOrWhiteSpace(request.Note) ? (decision == DecisionRelease ? "COO thả" : "COO đề xuất hủy") : request.Note.Trim();
                var res = new QcReviewActResultModel();
                string? error = null;
                if (hold.Target == "LOT")
                {
                    if (decision == DecisionRelease)
                    {
                        var lot = await Db.MaterialLot.FirstAsync(l => l.Id == request.Id);
                        lot.Status = MaterialLotStatus.Available;
                        lot.Note = PurchasingRules.AppendNote(lot.Note, "Thả tạm giữ khẩn cấp – " + note);
                    }
                    else
                    {
                        var lot = await Db.MaterialLot.AsNoTracking().FirstAsync(l => l.Id == request.Id);
                        foreach (var (warehouseId, qty) in await LotBalanceAsync(request.Id))
                        {
                            var r = await disposals.Value.Propose(new StockDisposalProposeRequest
                            {
                                WarehouseId = warehouseId, IngredientId = lot.IngredientId, MaterialLotId = lot.Id, Quantity = qty, Reason = "Tạm giữ khẩn cấp QA – " + note,
                            });
                            if (r.ResponseCode == 200)
                            {
                                res.Done++;
                            }
                            else
                            {
                                error = r.ResponseMessage;
                            }
                        }
                    }
                }
                else
                {
                    var r = decision == DecisionRelease
                        ? await batches.Value.Release(new ProductionActionRequest { Id = request.Id, Note = note })
                        : await batches.Value.Reject(new ProductionActionRequest { Id = request.Id, Note = "Tạm giữ khẩn cấp QA – " + note });
                    var batch = await Db.ProductionBatch.AsNoTracking().FirstAsync(b => b.Id == request.Id);
                    // Mẻ đã chia suất không đổi được trạng thái → quyết định vẫn ghi, bếp / điều phối xử lý suất theo truy xuất.
                    if (r.ResponseCode != 200 && batch.Status is not (ProductionBatchStatus.Packed or ProductionBatchStatus.Passed))
                    {
                        error = r.ResponseMessage;
                    }
                }
                if (error != null && res.Done == 0)
                {
                    return Result<QcReviewActResultModel>.Fail(error);
                }
                Db.AuditChange.Add(NewMark(hold.Target == "LOT" ? nameof(MaterialLot) : nameof(ProductionBatch), request.Id, ActionHoldDecide, decision, note, me));
                await Db.SaveChangesAsync();
                res.Done = Math.Max(res.Done, 1);
                await BusinessNotifier.ToMenusAsync(notifications, Db, NotificationCatalog.QcReviewFail, ["#/" + Screen, hold.Target == "LOT" ? "#/scm-today" : "#/prod-batch"],
                    new { title = (decision == DecisionRelease ? "COO thả tạm giữ – " : "COO đề xuất hủy – ") + hold.Item, detail = note },
                    $"{NotificationCatalog.QcReviewFail}:decide:{request.Id:N}", except: me);
                string label = hold.Item;
                return Result<QcReviewActResultModel>.Success(res, string.Format(decision == DecisionRelease ? ConstantHelper.Message.QcHoldReleased : ConstantHelper.Message.QcHoldDisposeProposed, label)
                    + (error != null ? ". Lưu ý: " + error : string.Empty));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DecideHold: ", ex.ToString()));
                throw;
            }
        }

        public async Task<List<QcReviewIssueModel>> OpenHoldsAsync()
            => [.. (await IssuesHoldOnlyAsync())];

        private async Task<List<QcReviewIssueModel>> IssuesHoldOnlyAsync()
        {
            var holds = await OpenHoldListAsync(await MarksAsync(clock.Today.AddDays(-31)));
            DateTime now = clock.Now;
            return [.. holds.Select(h => new QcReviewIssueModel
            {
                Kind = "HOLD", Id = h.Mark.IdChange, TargetType = h.Target, At = h.Mark.At, DueAt = h.DueAt, IsOverdue = h.DueAt < now, Tone = "r",
                Item = h.Item, Who = h.Reason, Status = h.DueAt < now ? "Quá hạn" : "Chờ COO quyết",
            })];
        }

        public async Task<List<QcFixTaskModel>> OpenFixTasksAsync(Guid userId)
        {
            var groups = (await Db.UserClaim.AsNoTracking().Where(c => !c.IsDeleted && c.UserId == userId && c.UserGroupId != null).Select(c => c.UserGroupId!.Value).ToListAsync())
                .Select(g => g.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (groups.Count == 0)
            {
                return [];
            }
            var marks = await MarksAsync(clock.Today.AddDays(-7));
            var done = marks.Where(m => m.Action == ActionFixDone).Select(m => m.IdChange).ToHashSet();
            var tasks = marks.Where(m => m.Action == ActionFixTask && groups.Contains(m.Code) && !done.Contains(m.Id)).ToList();
            var names = await CommonAccess.UserNamesAsync(Db, tasks.Select(t => t.By));
            return [.. tasks.Select(t =>
            {
                var p = (t.Note ?? string.Empty).Split('|', 4);
                return new QcFixTaskModel
                {
                    Id = t.Id, DueAt = ParseAt(p.ElementAtOrDefault(0), t.At.AddHours(2)), Kind = p.ElementAtOrDefault(1) ?? string.Empty, Item = p.ElementAtOrDefault(2) ?? string.Empty,
                    Reason = p.ElementAtOrDefault(3), At = t.At, From = "QA " + (t.By is { } b ? names.GetValueOrDefault(b) : null),
                };
            }).OrderBy(t => t.DueAt)];
        }

        public async Task<IResult<bool>> FixDone(QcFixDoneRequest request)
        {
            string note = request?.Note?.Trim() ?? string.Empty;
            if (request == null || note.Length < 3)
            {
                return Result<bool>.Fail(ConstantHelper.Message.QcFixNoteRequired);
            }
            try
            {
                var me = currentActor.RequireActor().UserId;
                var task = (await OpenFixTasksAsync(me)).FirstOrDefault(t => t.Id == request.Id);
                if (task == null)
                {
                    return Result<bool>.Fail(ConstantHelper.Message.QcFixNotFound);
                }
                Db.AuditChange.Add(NewMark(nameof(AuditChange), task.Id, ActionFixDone, "DONE", note, me));
                await Db.SaveChangesAsync();
                await BusinessNotifier.ToMenusAsync(notifications, Db, NotificationCatalog.QcFixTask, ["#/" + Screen],
                    new { title = "Đã ghi khắc phục – " + task.Item, detail = note }, $"{NotificationCatalog.QcFixTask}:done:{task.Id:N}", except: me);
                return Result<bool>.Success(true, ConstantHelper.Message.QcFixDone);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " FixDone: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// BotWatch: hậu kiểm quá hạn → người có quyền Hậu kiểm QA (tối đa 6 tin / ngày – khóa theo khối 4 giờ); tạm giữ quá Qc:HoldDecideHours chưa quyết →
        /// người quyết tạm giữ (COO + CEO – Duyệt mục ẩn qc-hold), 1 tin / lần giữ.
        /// </summary>
        public async Task<int> RemindOverdueAsync(DateTime now)
        {
            int sent = 0;
            var (pending, overdue, oldest) = await CountPendingAsync();
            if (overdue > 0)
            {
                sent += await BusinessNotifier.ToMenusAsync(notifications, Db, NotificationCatalog.QcReviewOverdue, ["#/" + Screen],
                    new { title = $"{overdue} việc hậu kiểm ATTP quá hạn", detail = $"Còn {pending} dòng chờ hậu kiểm, quá hạn từ {oldest:HH:mm dd/MM} – mở Hậu kiểm QA", lines = Array.Empty<string>() },
                    $"{NotificationCatalog.QcReviewOverdue}:{now:yyyyMMdd}:{now.Hour / 4}", requireAdd: false);
            }
            foreach (var h in (await OpenHoldListAsync(await MarksAsync(now.Date.AddDays(-31)))).Where(h => h.DueAt < now))
            {
                sent += await BusinessNotifier.ToMenusAsync(notifications, Db, NotificationCatalog.QcHoldDecide, [IPermissionService.ApproveMenuPrefix + HoldScreen],
                    new { title = $"Quá hạn quyết tạm giữ – {h.Item}", detail = $"Hạn {h.DueAt:HH:mm dd/MM} – Thả hoặc Đề xuất hủy ở Hậu kiểm QA › Sự cố & phản ánh", lines = new[] { h.Reason ?? string.Empty } },
                    $"{NotificationCatalog.QcHoldDecide}:late:{h.Mark.Id:N}");
            }
            return sent;
        }
    }
}

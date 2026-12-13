using System.Globalization;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// QA-1.2 (D-190 – mockup qa-hau-kiem): Hậu kiểm QA hợp nhất. Vận hành tự kiểm và đi tiếp (QA-1.1); QA hậu kiểm sau trên 8 loại bản ghi:
    /// GR hàng nhập (dòng phiếu đã ghi sổ) · PREP sơ chế (phiếu đã nhập kho) · BATCH mẻ nấu (đã kết luận) · SAMPLE lưu mẫu (gộp ngày + ca) ·
    /// CHECK kiểm tra ATTP (gộp bộ + ngày + ca + khu) · TEMP nhiệt độ khu (lượt ngoài ngưỡng riêng, lượt đạt gộp khu / ngày) · TRAY vệ sinh khay · DLV nhiệt độ giao (theo chuyến).
    /// <para>Lưu kết quả không bảng / cột mới (D-190 i): <c>AuditChange</c> Action <see cref="ActionReview"/>, EntityName = bảng nguồn, IdChange = id bản ghi,
    /// Changes = <c>PASS|FAIL|UNDO</c> + "|" + lý do – chỉ ghi thêm, dòng mới nhất là kết quả. GR: đủ dấu mọi dòng → <c>QcInspection.Result</c> + người kiểm.</para>
    /// <para>Người hậu kiểm ≠ người ghi (D-184 e). Giao việc khắc phục / tạm giữ khẩn cấp / quyết định của COO cũng là dấu AuditChange
    /// (<see cref="ActionFixTask"/>, <see cref="ActionFixDone"/>, <see cref="ActionHold"/>, <see cref="ActionHoldDecide"/>).</para>
    /// </summary>
    public partial class QcReviewService(IUnitOfWork unitOfWork, IClock clock, ICurrentActor currentActor, IPermissionService permissionService,
        IOptions<BusinessRulesOptions> rulesOptions, INotificationService notifications, Lazy<IProductionBatchService> batches,
        Lazy<ISupplierReturnService> supplierReturns, Lazy<IStockDisposalService> disposals) : IQcReviewService
    {
        public const string Screen = "qc-review";
        /// <summary>Quyền quyết tạm giữ khẩn cấp: Duyệt mục ẩn "Phê duyệt › Tạm giữ khẩn cấp" (COO / CEO – Seeds.Menu5 Approvers5).</summary>
        public const string HoldScreen = "qc-hold";
        public const string ActionReview = "QaReview", ActionFixTask = "QaFixTask", ActionFixDone = "QaFixDone", ActionHold = "QaHold", ActionHoldDecide = "QaHoldDecide";
        public const string Pass_ = "PASS", Fail_ = "FAIL", Undo_ = "UNDO";
        public const string KindGr = "GR", KindPrep = "PREP", KindBatch = "BATCH", KindSample = "SAMPLE", KindCheck = "CHECK", KindTemp = "TEMP", KindTray = "TRAY", KindDlv = "DLV";
        public const string AreaWarehouse = "WAREHOUSE", AreaKitchen = "KITCHEN", AreaTray = "TRAY", AreaDelivery = "DELIVERY";

        public static readonly Dictionary<string, string> Kinds = new()
        {
            [KindGr] = "Hàng nhập", [KindPrep] = "Sơ chế", [KindBatch] = "Mẻ nấu", [KindSample] = "Lưu mẫu",
            [KindCheck] = "Kiểm tra ca", [KindTemp] = "Nhiệt độ", [KindTray] = "Vệ sinh khay", [KindDlv] = "Giao hàng",
        };

        /// <summary>Bảng nguồn (AuditChange.EntityName) của từng loại.</summary>
        public static readonly Dictionary<string, string> Entities = new()
        {
            [KindGr] = nameof(GoodsReceiptLine), [KindPrep] = nameof(PrepOrder), [KindBatch] = nameof(ProductionBatch), [KindSample] = nameof(FoodSafetyChecklistResult),
            [KindCheck] = nameof(FoodSafetyChecklistResult), [KindTemp] = nameof(TemperatureLog), [KindTray] = nameof(CleaningBatch), [KindDlv] = nameof(DeliveryRoute),
        };

        /// <summary>Khu → màn mà nhóm phụ trách khu có quyền Sửa (giao việc khắc phục, nhắc ATTP theo khu) – theo quyền, không theo tên nhóm (D-31).</summary>
        public static readonly Dictionary<string, (string Name, string Screen)> Areas = new()
        {
            [AreaWarehouse] = ("Kho", "scm-today"), [AreaKitchen] = ("Bếp", "prod-batch"), [AreaTray] = ("Tổ khay", "qc-cleaning"), [AreaDelivery] = ("Giao vận", "log-route"),
        };

        /// <summary>QA-1.3 (D-190): khu ATTP (FoodSafetyChecklist.AreaCode / loại kho của khu đo) → mục menu màn làm việc của khu – bot nhắc lượt ATTP đến hạn
        /// gửi người có quyền màn đó (không theo tên nhóm). Không gắn khu → người có quyền Ghi ATTP hôm nay.</summary>
        public static string RecordMenuOf(string? area) => (area ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            AreaKitchen or "PACKAGING" or AreaTray => "#/prod-kitchen-today",
            AreaWarehouse => "#/scm-today",
            AreaDelivery => "#/log-route",
            _ => "#/qc-record",
        };

        private BusinessRulesOptions Rules => rulesOptions.Value;
        private DatabaseContext Db => unitOfWork.DbContext;

        private sealed record Mark(Guid Id, Guid IdChange, string Entity, string Action, string Code, string? Note, Guid? By, DateTime At, string Raw);

        public async Task<IResult<QcReviewBoardModel>> GetBoard(QcReviewBoardRequest request)
        {
            try
            {
                var actor = currentActor.RequireActor();
                var perms = await permissionService.GetAsync(actor.UserId);
                DateTime to = (request.Date ?? clock.Today).Date;
                var board = new QcReviewBoardModel
                {
                    To = to, From = to.AddDays(-(Math.Clamp(Rules.Qc.ReviewDays, 1, 31) - 1)), Kinds = Kinds,
                    CanReview = permissionService.IsAllowed(perms, Screen, PermissionAction.Edit),
                    CanDecideHold = permissionService.IsAllowed(perms, HoldScreen, PermissionAction.Approve),
                    UndoSeconds = Rules.Ui.UndoSeconds, HoldDecideHours = Rules.Qc.HoldDecideHours,
                };
                var rows = await RowsAsync(board.From, to);
                var marks = await MarksAsync(board.From.AddDays(-1));
                await ApplyAsync(rows, marks, actor.UserId);
                board.ListRow = [.. rows.OrderBy(r => r.Result == null ? 0 : 1).ThenByDescending(r => r.IsOverdue).ThenByDescending(r => r.Priority != null).ThenByDescending(r => r.At)];
                var pending = rows.Where(r => r.Result == null).ToList();
                board.Pending = pending.Count;
                board.Overdue = pending.Count(r => r.IsOverdue);
                board.FixCount = rows.Count(r => r.IsFix);
                var week = rows.Where(r => r.At >= to.AddDays(-6)).ToList();
                board.Rate7d = week.Count == 0 ? null : Math.Round(100m * week.Count(r => r.Result != null) / week.Count, 0);
                board.ListIssue = await IssuesAsync(marks);
                board.IssueCount = board.ListIssue.Count;
                if (board.CanReview)
                {
                    board.ListAssignee = await AssigneesAsync();
                }
                return Result<QcReviewBoardModel>.Success(board, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBoard: ", ex.ToString()));
                throw;
            }
        }

        public async Task<(int Pending, int Overdue, DateTime? OldestDue)> CountPendingAsync()
        {
            DateTime to = clock.Today, from = to.AddDays(-(Math.Clamp(Rules.Qc.ReviewDays, 1, 31) - 1));
            var rows = await RowsAsync(from, to);
            await ApplyAsync(rows, await MarksAsync(from.AddDays(-1)), Guid.Empty);
            var pending = rows.Where(r => r.Result == null).ToList();
            return (pending.Count, pending.Count(r => r.IsOverdue), pending.Count == 0 ? null : pending.Min(r => r.DueAt));
        }

        // ───────────────────────── dấu AuditChange ─────────────────────────

        private static readonly string[] AllActions = [ActionReview, ActionFixTask, ActionFixDone, ActionHold, ActionHoldDecide];

        private async Task<List<Mark>> MarksAsync(DateTime since)
        {
            var rows = await Db.AuditChange.AsNoTracking()
                .Where(a => !a.IsDeleted && a.CreatedDate >= since && AllActions.Contains(a.Action!))
                .Select(a => new { a.Id, a.IdChange, a.EntityName, a.Action, a.Changes, a.CreatedBy, a.CreatedDate }).ToListAsync();
            return [.. rows.Where(r => r.IdChange != null).Select(r =>
            {
                string raw = r.Changes ?? string.Empty;
                int bar = raw.IndexOf('|');
                string code = bar < 0 ? raw.Trim() : raw[..bar].Trim();
                string? note = bar < 0 ? null : raw[(bar + 1)..].Trim();
                return new Mark(r.Id, r.IdChange!.Value, r.EntityName ?? string.Empty, r.Action!, code, string.IsNullOrEmpty(note) ? null : note, r.CreatedBy, r.CreatedDate, raw);
            }).OrderBy(m => m.At)];
        }

        private AuditChange NewMark(string entity, Guid id, string action, string code, string? note, Guid by)
            => new()
            {
                Id = Guid.NewGuid(), IdChange = id, EntityName = entity, Action = action, CreatedDate = clock.Now, CreatedBy = by, IsDeleted = false,
                Changes = code + (string.IsNullOrWhiteSpace(note) ? string.Empty : "|" + Cut(note.Trim(), 1500)),
            };

        private static string Cut(string s, int max) => s.Length > max ? s[..max] : s;

        /// <summary>Kết quả hậu kiểm của từng dòng (dòng gộp: mọi id Đạt → Đạt; có id Không đạt → Không đạt; còn lại chờ).</summary>
        private async Task ApplyAsync(List<QcReviewRowModel> rows, List<Mark> marks, Guid me)
        {
            var latest = marks.Where(m => m.Action == ActionReview).GroupBy(m => (m.Entity, m.IdChange)).ToDictionary(g => g.Key, g => g.Last());
            var names = await CommonAccess.UserNamesAsync(Db, latest.Values.Select(m => m.By).Concat(rows.Select(r => r.ByUserId)));
            DateTime now = clock.Now;
            int undoWindow = Rules.Ui.UndoSeconds + UiRulesOptions.UndoGraceSeconds;
            foreach (var r in rows)
            {
                string entity = Entities[r.Kind];
                var found = r.ListId.Select(id => latest.TryGetValue((entity, id), out var m) && m.Code != Undo_ ? m : null).ToList();
                // GR: dấu hậu kiểm của dòng ưu tiên hơn kết luận cả phiếu (kết luận phiếu chỉ là giá trị thay thế khi dòng chưa có dấu).
                if ((r.Result == null || r.Kind == KindGr) && found.Count != 0 && found.All(m => m != null))
                {
                    var last = found.OrderBy(m => m!.At).Last()!;
                    r.Result = found.Any(m => m!.Code == Fail_) ? Fail_ : Pass_;
                    r.ReviewedAt = last.At;
                    r.ReviewedBy = last.By is { } b ? names.GetValueOrDefault(b) : null;
                    r.ReviewNote = found.FirstOrDefault(m => m!.Code == Fail_)?.Note ?? last.Note;
                    r.CanUndo = r.Result == Pass_ && last.By == me && me != Guid.Empty && (now - last.At).TotalSeconds <= undoWindow;
                }
                r.By ??= r.ByUserId is { } u ? names.GetValueOrDefault(u) : null;
                r.IsMine = me != Guid.Empty && r.ByUserId == me;
                r.IsOverdue = r.Result == null && r.DueAt < now;
            }
        }

        // ───────────────────────── 8 loại ─────────────────────────

        private async Task<List<QcReviewRowModel>> RowsAsync(DateTime from, DateTime to)
        {
            DateTime end = to.AddDays(1);
            var shifts = await Db.Shift.AsNoTracking().Where(s => !s.IsDeleted && s.StartTime != null && s.EndTime != null)
                .Select(s => new { s.Id, s.Name, s.Code, Start = s.StartTime!.Value, End = s.EndTime!.Value }).ToListAsync();
            DateTime Due(DateTime at)
            {
                var t = at.TimeOfDay;
                foreach (var s in shifts)
                {
                    bool overnight = s.End <= s.Start;
                    bool inside = overnight ? t >= s.Start || t < s.End : t >= s.Start && t < s.End;
                    if (inside)
                    {
                        DateTime e = at.Date + s.End;
                        if (overnight && t >= s.Start)
                        {
                            e = e.AddDays(1);
                        }
                        return e.AddHours(Rules.Qc.ReviewHours);
                    }
                }
                return at.AddHours(Rules.Qc.ReviewHours);
            }
            string? ShiftName(Guid? id) => id is { } x ? shifts.FirstOrDefault(s => s.Id == x) is { } s ? s.Name ?? s.Code : null : null;
            var rows = new List<QcReviewRowModel>();
            await GoodsReceiptRowsAsync(rows, from, end, Due);
            await PrepRowsAsync(rows, from, end, Due);
            await BatchRowsAsync(rows, from, end, Due);
            await ChecklistRowsAsync(rows, from, end, Due, ShiftName);
            await TemperatureRowsAsync(rows, from, end, Due);
            await TrayRowsAsync(rows, from, end, Due);
            await DeliveryRowsAsync(rows, from, end, Due);
            foreach (var r in rows)
            {
                r.KindName = Kinds[r.Kind];
                r.Key = r.Kind + ":" + r.ListId[0].ToString("N");
            }
            return rows;
        }

        private static string Num(decimal? v) => v == null ? "–" : v.Value.ToString("0.#", CultureInfo.GetCultureInfo("vi-VN"));

        private async Task GoodsReceiptRowsAsync(List<QcReviewRowModel> rows, DateTime start, DateTime end, Func<DateTime, DateTime> due)
        {
            var heads = await (from r in Db.GoodsReceipt.AsNoTracking()
                               join q in Db.QcInspection.AsNoTracking() on r.Id equals q.GoodsReceiptId
                               join s in Db.Supplier.AsNoTracking() on r.SupplierId equals s.Id into sj
                               from s in sj.DefaultIfEmpty()
                               where !r.IsDeleted && !q.IsDeleted && r.Status == GoodsReceiptStatus.Posted && r.ReceiptDate >= start && r.ReceiptDate < end
                               select new { r.Id, No = r.ReceiptNumber ?? r.ReceiptNo, r.SupplierId, Supplier = s != null ? s.Name : null, r.CreatedBy, r.CreatedDate, QcId = q.Id, q.Result, q.InspectorEmployeeId, q.InspectionDate }).ToListAsync();
            if (heads.Count == 0)
            {
                return;
            }
            var ids = heads.Select(h => h.Id).ToList();
            var lines = await (from l in Db.GoodsReceiptLine.AsNoTracking()
                               join i in Db.Ingredient.AsNoTracking() on l.IngredientId equals i.Id
                               join u in Db.UnitMeasure.AsNoTracking() on l.UnitId equals u.Id into uj
                               from u in uj.DefaultIfEmpty()
                               where !l.IsDeleted && ids.Contains(l.GoodsReceiptId) && l.AcceptedQuantity > 0
                               select new { l.Id, l.GoodsReceiptId, l.LotId, l.AcceptedQuantity, l.QualityStatus, l.CreatedDate, Name = i.Name, i.QcRequired, i.RequiresPrep, Unit = u != null ? u.Name : null }).ToListAsync();
            var lineIds = lines.Select(l => (Guid?)l.Id).ToList();
            var qcLines = await Db.QcInspectionLine.AsNoTracking().Where(q => !q.IsDeleted && lineIds.Contains(q.GoodsReceiptLineId))
                .Select(q => new { q.GoodsReceiptLineId, q.Temperature, q.Remark }).ToListAsync();
            var lotIds = lines.Where(l => l.LotId != null).Select(l => l.LotId).ToList();
            var lots = await Db.MaterialLot.AsNoTracking().Where(l => lotIds.Contains(l.Id)).Select(l => new { l.Id, l.Status, l.LotNumber, l.LotNo }).ToDictionaryAsync(l => l.Id);
            var prepLots = await (from pl in Db.PrepOrderLine.AsNoTracking()
                                  join p in Db.PrepOrder.AsNoTracking() on pl.PrepOrderId equals p.Id
                                  where !pl.IsDeleted && !p.IsDeleted && p.Status != PrepOrderStatus.Cancelled && pl.LotId != null && lotIds.Contains(pl.LotId)
                                  select pl.LotId!.Value).Distinct().ToListAsync();
            var prepSet = prepLots.ToHashSet();
            foreach (var l in lines)
            {
                var h = heads.First(x => x.Id == l.GoodsReceiptId);
                var qc = qcLines.FirstOrDefault(q => q.GoodsReceiptLineId == l.Id);
                string? fix = qc?.Remark is { } rm && rm.StartsWith("Nhận có điều kiện – khắc phục:", StringComparison.Ordinal) ? rm["Nhận có điều kiện – khắc phục:".Length..].Trim() : null;
                var lot = l.LotId is { } lid ? lots.GetValueOrDefault(lid) : null;
                var row = new QcReviewRowModel
                {
                    Kind = KindGr, ListId = [l.Id], Area = AreaWarehouse,
                    Item = $"{l.Name} {Num(l.AcceptedQuantity)} {l.Unit} · {h.Supplier} · {h.No}".Replace("  ", " "),
                    Value = (qc?.Temperature != null ? Num(qc.Temperature) + " °C" : "cảm quan") + (fix != null ? " – vùng có điều kiện" : string.Empty),
                    Fix = fix, ByUserId = h.CreatedBy, At = h.CreatedDate,
                    Priority = fix != null ? "Nhận có điều kiện" : l.QcRequired == true ? "Nguyên liệu ưu tiên" : null,
                    FlowStatus = lot?.Status == MaterialLotStatus.OnHold ? "Tạm giữ" : lot != null && prepSet.Contains(lot.Id) ? "Đã vào sơ chế" : "Đã vào tồn",
                    IsFix = fix != null, LotId = l.LotId, SupplierId = h.SupplierId, GoodsReceiptId = h.Id, Link = "#/scm-gr?id=" + h.Id,
                };
                row.DueAt = due(row.At);
                if (h.Result != null)
                {
                    // Phiếu đã có kết luận (QA kết luận tại cửa kho / hậu kiểm cũ) – coi như đã hậu kiểm.
                    row.Result = h.Result == IncomingQcResult.Dat ? Pass_ : Fail_;
                    row.ReviewedAt = h.InspectionDate;
                    row.ReviewNote = IncomingQcResult.Label(h.Result);
                }
                rows.Add(row);
            }
        }

        private async Task PrepRowsAsync(List<QcReviewRowModel> rows, DateTime start, DateTime end, Func<DateTime, DateTime> due)
        {
            var list = await (from p in Db.PrepOrder.AsNoTracking()
                              join i in Db.Ingredient.AsNoTracking() on p.IngredientId equals i.Id
                              where !p.IsDeleted && p.Status == PrepOrderStatus.Posted && p.PostedAt >= start && p.PostedAt < end
                              select new { p.Id, p.PrepOrderNumber, p.OutputQuantity, p.InputQuantity, p.WastePercent, p.IsControl, p.ControlNote, p.OutputLotId, p.PostedAt, p.PostedBy, p.ModifiedBy, i.Name, i.StandardWastePercent }).ToListAsync();
            foreach (var p in list)
            {
                bool off = p.IsControl;
                var row = new QcReviewRowModel
                {
                    Kind = KindPrep, ListId = [p.Id], Area = AreaWarehouse,
                    Item = $"{p.Name} (sơ chế) · {p.PrepOrderNumber}",
                    Value = p.WastePercent != null ? $"hao hụt {Num(p.WastePercent)} %" + (p.StandardWastePercent > 0 ? $" (chuẩn {Num(p.StandardWastePercent)} %)" : string.Empty) : $"ra {Num(p.OutputQuantity)} / vào {Num(p.InputQuantity)}",
                    Fix = off ? p.ControlNote : null, ByUserId = p.PostedBy ?? p.ModifiedBy, At = p.PostedAt ?? start,
                    Priority = off ? "Lệch hao hụt" : null, FlowStatus = "Đã nhập kho", IsFix = off, LotId = p.OutputLotId, Link = "#/scm-prep?id=" + p.Id,
                };
                row.DueAt = due(row.At);
                rows.Add(row);
            }
        }

        private static readonly string[] BatchDone = [ProductionBatchStatus.Passed, ProductionBatchStatus.Packed, ProductionBatchStatus.Failed];

        private async Task BatchRowsAsync(List<QcReviewRowModel> rows, DateTime start, DateTime end, Func<DateTime, DateTime> due)
        {
            var list = await (from b in Db.ProductionBatch.AsNoTracking()
                              join d in Db.Dish.AsNoTracking() on b.DishId equals d.Id into dj
                              from d in dj.DefaultIfEmpty()
                              where !b.IsDeleted && BatchDone.Contains(b.Status!) && (b.EndDate ?? b.EndTime ?? b.ModifiedDate) >= start && (b.EndDate ?? b.EndTime ?? b.ModifiedDate) < end
                              select new { b.Id, No = b.BatchNumber ?? b.BatchNo, b.Status, b.QcStatus, b.ActualQuantity, b.ActualQty, At = b.EndDate ?? b.EndTime ?? b.ModifiedDate, b.ModifiedBy, Dish = d != null ? d.Name : null }).ToListAsync();
            if (list.Count == 0)
            {
                return;
            }
            var ids = list.Select(b => (Guid?)b.Id).ToList();
            var temps = await Db.TemperatureLog.AsNoTracking().Where(t => !t.IsDeleted && t.MeasurementType == ProductionCode.CoreMeasurement && ids.Contains(t.ProductionBatchId))
                .OrderBy(t => t.MeasuredAt).Select(t => new { t.ProductionBatchId, t.TemperatureC, t.IsWithinRange, t.CorrectiveAction }).ToListAsync();
            foreach (var b in list)
            {
                var ts = temps.Where(t => t.ProductionBatchId == b.Id).ToList();
                bool corrected = ts.Any(t => t.IsWithinRange == false);
                string? fix = ts.Where(t => !string.IsNullOrWhiteSpace(t.CorrectiveAction)).Select(t => t.CorrectiveAction).LastOrDefault();
                var row = new QcReviewRowModel
                {
                    Kind = KindBatch, ListId = [b.Id], Area = AreaKitchen, BatchId = b.Id,
                    Item = $"Mẻ {b.No} {b.Dish}".Trim(),
                    Value = (ts.Count == 0 ? "chưa đo lõi" : "lõi " + string.Join(" → ", ts.Select(t => Num(t.TemperatureC) + " °C"))) + $" · {Num(b.ActualQuantity ?? b.ActualQty)} suất",
                    Fix = corrected ? fix : null, ByUserId = b.ModifiedBy, At = b.At ?? start,
                    Priority = corrected ? "Có khắc phục" : b.Status == ProductionBatchStatus.Failed ? "Mẻ bị loại" : null,
                    FlowStatus = b.Status == ProductionBatchStatus.Failed ? "Không đạt" : b.QcStatus == BatchQcStatus.Hold ? "Tạm giữ" : b.Status == ProductionBatchStatus.Packed ? "Đã chia suất" : "Tự Đạt",
                    IsFix = corrected, Link = "#/prod-batch?id=" + b.Id,
                };
                row.DueAt = due(row.At);
                rows.Add(row);
            }
        }

        private async Task ChecklistRowsAsync(List<QcReviewRowModel> rows, DateTime start, DateTime end, Func<DateTime, DateTime> due, Func<Guid?, string?> shiftName)
        {
            var list = await (from r in Db.FoodSafetyChecklistResult.AsNoTracking()
                              join i in Db.FoodSafetyChecklistItem.AsNoTracking() on r.ChecklistItemId equals i.Id
                              join c in Db.FoodSafetyChecklist.AsNoTracking() on r.ChecklistId equals c.Id into cj
                              from c in cj.DefaultIfEmpty()
                              where !r.IsDeleted && r.CheckDate >= start && r.CheckDate < end
                              select new { r.Id, r.ChecklistId, r.CheckDate, r.ShiftId, r.WorkstationId, r.ProductionBatchId, r.ResultCode, r.CorrectiveAction, r.CheckedBy, r.CheckedAt, i.ItemCode, ItemName = i.ItemName, c.Name, c.AreaCode }).ToListAsync();
            // Lưu mẫu: gộp theo ngày + ca.
            foreach (var g in list.Where(r => r.ItemCode == ProductionCode.SampleRetainedItem).GroupBy(r => (r.CheckDate.Date, r.ShiftId)))
            {
                var first = g.OrderByDescending(r => r.CheckedAt).First();
                var row = new QcReviewRowModel
                {
                    Kind = KindSample, ListId = [.. g.Select(r => r.Id)], Area = AreaKitchen,
                    Item = $"Lưu mẫu {shiftName(g.Key.ShiftId) ?? "trong ngày"} {g.Key.Date:dd/MM}",
                    Value = $"{g.Count()} mẫu đã lưu", ByUserId = first.CheckedBy, At = first.CheckedAt, FlowStatus = "Đã ghi", Link = "#/prod-batch",
                };
                row.DueAt = due(row.At);
                rows.Add(row);
            }
            // Kiểm tra ATTP (trừ lưu mẫu): gộp theo bộ + ngày + ca + khu.
            foreach (var g in list.Where(r => r.ItemCode != ProductionCode.SampleRetainedItem).GroupBy(r => (r.ChecklistId, r.CheckDate.Date, r.ShiftId, r.WorkstationId)))
            {
                var first = g.OrderByDescending(r => r.CheckedAt).First();
                int fail = g.Count(r => FoodSafetyCode.NormalizeResult(r.ResultCode) == FoodSafetyCode.ResultFail);
                string? fix = string.Join("; ", g.Where(r => !string.IsNullOrWhiteSpace(r.CorrectiveAction)).Select(r => r.CorrectiveAction!.Trim()).Distinct());
                string area = first.AreaCode?.ToUpperInvariant() switch { "WAREHOUSE" => AreaWarehouse, "PACKAGING" => AreaTray, "DELIVERY" => AreaDelivery, _ => AreaKitchen };
                var row = new QcReviewRowModel
                {
                    Kind = KindCheck, ListId = [.. g.Select(r => r.Id)], Area = area,
                    Item = $"Bộ \"{first.Name ?? "kiểm tra ATTP"}\" · {shiftName(g.Key.ShiftId) ?? g.Key.Date.ToString("dd/MM")}",
                    Value = $"{g.Count() - fail} / {g.Count()} Đạt" + (fail > 0 ? $" · {fail} Không đạt" + (fix.Length > 0 ? " (đã khắc phục)" : string.Empty) : string.Empty),
                    Fix = fail > 0 && fix.Length > 0 ? fix : null, ByUserId = first.CheckedBy, At = first.CheckedAt,
                    Priority = fail > 0 ? (fix.Length > 0 ? "Có khắc phục" : "Không đạt") : null, FlowStatus = "Đã ghi", IsFix = fail > 0, Link = "#/qc-checklist-result",
                    BatchId = g.Select(r => r.ProductionBatchId).FirstOrDefault(x => x != null),
                };
                row.DueAt = due(row.At);
                rows.Add(row);
            }
        }

        private async Task TemperatureRowsAsync(List<QcReviewRowModel> rows, DateTime start, DateTime end, Func<DateTime, DateTime> due)
        {
            var list = await (from t in Db.TemperatureLog.AsNoTracking()
                              join z in Db.StorageZone.AsNoTracking() on t.StorageZoneId equals z.Id
                              join w in Db.Warehouse.AsNoTracking() on z.WarehouseId equals w.Id into wj
                              from w in wj.DefaultIfEmpty()
                              where !t.IsDeleted && t.StorageZoneId != null && t.MeasuredAt >= start && t.MeasuredAt < end
                              select new { t.Id, t.StorageZoneId, t.TemperatureC, t.MinAllowedC, t.MaxAllowedC, t.IsWithinRange, t.MeasuredAt, t.RecordedBy, t.SourceChannel, t.CorrectiveAction, Zone = z.Name, ZoneCode = z.Code, WhType = w != null ? w.WarehouseType : null }).ToListAsync();
            foreach (var g in list.GroupBy(t => (t.StorageZoneId, t.MeasuredAt.Date)))
            {
                var ordered = g.OrderBy(t => t.MeasuredAt).ToList();
                var head = ordered[0];
                string area = string.Equals(head.WhType, "KITCHEN", StringComparison.OrdinalIgnoreCase) ? AreaKitchen : AreaWarehouse;
                string zone = head.Zone + (string.IsNullOrWhiteSpace(head.ZoneCode) ? string.Empty : $" ({head.ZoneCode})");
                foreach (var t in ordered.Where(t => t.IsWithinRange == false))
                {
                    var next = ordered.FirstOrDefault(x => x.MeasuredAt > t.MeasuredAt);
                    string limit = t.MaxAllowedC != null ? $"ngưỡng ≤ {Num(t.MaxAllowedC)}" : t.MinAllowedC != null ? $"ngưỡng ≥ {Num(t.MinAllowedC)}" : "ngoài ngưỡng";
                    var row = new QcReviewRowModel
                    {
                        Kind = KindTemp, ListId = [t.Id], Area = area,
                        Item = $"{zone} · lượt {t.MeasuredAt:HH:mm}", Value = $"{Num(t.TemperatureC)} °C ({limit})",
                        Fix = t.CorrectiveAction, ByUserId = t.RecordedBy, By = t.RecordedBy == null ? "Cảm biến" : null, At = t.MeasuredAt,
                        Priority = "Ngoài ngưỡng", FlowStatus = next == null ? "Chưa đo lại" : $"Đo lại {Num(next.TemperatureC)} °C", IsFix = true, Link = "#/qc-temperature",
                    };
                    row.DueAt = due(row.At);
                    rows.Add(row);
                }
                var ok = ordered.Where(t => t.IsWithinRange != false).ToList();
                if (ok.Count != 0)
                {
                    var last = ok[^1];
                    bool sensor = ok.All(t => t.RecordedBy == null);
                    var row = new QcReviewRowModel
                    {
                        Kind = KindTemp, ListId = [.. ok.Select(t => t.Id)], Area = area,
                        Item = $"{zone} · {(sensor ? "cảm biến" : ok.Count + " lượt đo")} {g.Key.Date:dd/MM}",
                        Value = ok.Count == 1 ? Num(last.TemperatureC) + " °C" : $"{Num(ok.Min(t => t.TemperatureC))} → {Num(ok.Max(t => t.TemperatureC))} °C",
                        ByUserId = last.RecordedBy, By = sensor ? "Cảm biến" : null, At = last.MeasuredAt, FlowStatus = "Đạt", Link = "#/qc-temperature",
                    };
                    row.DueAt = due(row.At);
                    rows.Add(row);
                }
            }
        }

        private async Task TrayRowsAsync(List<QcReviewRowModel> rows, DateTime start, DateTime end, Func<DateTime, DateTime> due)
        {
            var list = await Db.CleaningBatch.AsNoTracking()
                .Where(c => !c.IsDeleted && c.Status == CleaningBatchStatus.Completed && (c.EndDate ?? c.EndTime ?? c.ModifiedDate) >= start && (c.EndDate ?? c.EndTime ?? c.ModifiedDate) < end)
                .Select(c => new { c.Id, No = c.CleaningBatchNumber ?? c.CleaningNo, Qty = c.ContainerQuantity != null ? (decimal?)c.ContainerQuantity : c.Quantity, c.QcResult, c.QualityStatus, At = c.EndDate ?? c.EndTime ?? c.ModifiedDate, c.ModifiedBy }).ToListAsync();
            if (list.Count == 0)
            {
                return;
            }
            var ids = list.Select(c => (Guid?)c.Id).ToList();
            var steps = await Db.CleaningChecklistResult.AsNoTracking().Where(s => !s.IsDeleted && ids.Contains(s.CleaningBatchId))
                .Select(s => new { s.CleaningBatchId, s.ResultCode }).ToListAsync();
            foreach (var c in list)
            {
                var st = steps.Where(s => s.CleaningBatchId == c.Id).ToList();
                int pass = st.Count(s => string.Equals(s.ResultCode, CleaningBatchStatus.QcPass, StringComparison.OrdinalIgnoreCase));
                bool reject = string.Equals(c.QcResult ?? c.QualityStatus, CleaningBatchStatus.QcReject, StringComparison.OrdinalIgnoreCase);
                var row = new QcReviewRowModel
                {
                    Kind = KindTray, ListId = [c.Id], Area = AreaTray,
                    Item = $"Mẻ vệ sinh khay {c.No} · {Num(c.Qty)} khay",
                    Value = st.Count == 0 ? (reject ? "Không đạt" : "Đạt") : $"{pass} / {st.Count} bước Đạt",
                    ByUserId = c.ModifiedBy, At = c.At ?? start, Priority = reject ? "Không đạt" : null, FlowStatus = "Đã kết luận", IsFix = reject, Link = "#/qc-cleaning",
                };
                row.DueAt = due(row.At);
                rows.Add(row);
            }
        }

        private async Task DeliveryRowsAsync(List<QcReviewRowModel> rows, DateTime start, DateTime end, Func<DateTime, DateTime> due)
        {
            var events = await (from e in Db.DeliveryEvent.AsNoTracking()
                                join r in Db.DeliveryRoute.AsNoTracking() on e.DeliveryRouteId equals r.Id
                                where !e.IsDeleted && !r.IsDeleted && e.EventType == DeliveryCode.EventTemperature && e.EventAt >= start && e.EventAt < end
                                orderby e.EventAt
                                select new { e.DeliveryRouteId, e.DeliveryStopId, e.TemperatureC, e.EventAt, e.RecordedBy, e.ExternalEventId, No = r.RouteNo ?? r.Code, r.Status }).ToListAsync();
            if (events.Count == 0)
            {
                return;
            }
            static Guid? LogOf(string? x) => x != null && x.StartsWith(DeliveryCode.TemperatureLogRef, StringComparison.Ordinal) && Guid.TryParse(x[DeliveryCode.TemperatureLogRef.Length..], out var g) ? g : null;
            var logIds = events.Select(e => LogOf(e.ExternalEventId)).Where(x => x != null).ToList();
            var logs = await Db.TemperatureLog.AsNoTracking().Where(t => logIds.Contains(t.Id) && t.IsWithinRange == false).ToDictionaryAsync(t => t.Id, t => t.CorrectiveAction);
            decimal min = Rules.DeliveryTempMinC;
            foreach (var g in events.GroupBy(e => e.DeliveryRouteId))
            {
                var list = g.ToList();
                var last = list[^1];
                bool low = list.Any(e => e.TemperatureC < min);
                string? fix = list.Select(e => LogOf(e.ExternalEventId) is { } id ? logs.GetValueOrDefault(id) : null).LastOrDefault(c => !string.IsNullOrWhiteSpace(c));
                var row = new QcReviewRowModel
                {
                    Kind = KindDlv, ListId = [g.Key], Area = AreaDelivery,
                    Item = $"Chuyến {last.No} · {(list.Any(e => e.DeliveryStopId != null) ? "bàn giao" : "xuất bến")}",
                    Value = string.Join(" → ", list.Take(4).Select(e => Num(e.TemperatureC) + " °C")) + (list.Count > 4 ? " …" : string.Empty),
                    Fix = low ? fix : null, ByUserId = last.RecordedBy, At = last.EventAt, Priority = low ? (fix != null ? "Có khắc phục" : "Dưới ngưỡng") : null,
                    FlowStatus = DeliveryRouteStatus.Label(last.Status), IsFix = low, Link = "#/log-route?id=" + g.Key,
                };
                row.DueAt = due(row.At);
                rows.Add(row);
            }
        }
    }
}

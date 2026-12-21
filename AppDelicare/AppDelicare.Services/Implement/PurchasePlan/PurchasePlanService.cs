using AppDelicare.Data.Repositories;
using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Serilog;

namespace AppDelicare.Services.Implement.PurchasePlan
{
    /// <summary>
    /// UI-6.51 (D-137): kế hoạch mua tự động.
    /// <list type="number">
    /// <item><b>Lập / cập nhật đề nghị</b> (job 14:00 + 20:15, nút "Tính lại ngay" / "Đặt phần hôm nay" / "Đặt ngay"): tính kế hoạch mua 7 ngày (nguồn như Kế hoạch mua
    ///   7 ngày, trừ tồn + PO sắp về + dòng đề nghị đang mở – KHÔNG trừ đề nghị Nháp của chính kế hoạch vì sẽ ghi đè), nguyên liệu đến hạn đặt → một đề nghị / ngày cần:
    ///   còn Nháp → cập nhật dòng; đã gửi duyệt → phần chênh lập đề nghị bổ sung. Quyết định thay thế của ngày được lưu (sản xuất áp đúng tỷ lệ đã mua).</item>
    /// <item><b>Duyệt theo rủi ro</b> (đề nghị do hệ thống lập): đúng định mức → tự duyệt + tự lập / tự duyệt PO; vượt → gửi duyệt 1 cấp Trưởng mua hàng
    ///   (≥ ngưỡng Giám đốc thêm COO – PurchaseRequestService.ApprovalStepScreenIdsAsync). Đề nghị lập tay giữ 2 cấp.</item>
    /// <item><b>Nhắc gửi NCC</b> lúc <c>PurchasePlan:SendTime</c> (sau giờ đó nhắc ngay khi duyệt) – KD-1.6: Mua hàng sao chép tin gửi tay + ghi đã gửi; kênh LOG chỉ "Giả lập gửi".</item>
    /// </list>
    /// </summary>
    public sealed partial class PurchasePlanService(IUnitOfWork unitOfWork, IClock clock, ICurrentActor currentActor, IOptions<BusinessRulesOptions> rules, IOptions<PurchasePlanOptions> plan,
        IMaterialRequirementService materialRequirementService, IPurchaseRequestService purchaseRequestService, IPurchaseOrderService purchaseOrderService,
        IDocumentNumberService documentNumberService, IUomConversionService uomConversionService, ISupplierOrderSendService sender, INotificationService notifications,
        Microsoft.Extensions.Configuration.IConfiguration configuration, IPermissionService permissions, ISupplierMaterialService supplierMaterialService) : IPurchasePlanService
    {
        private readonly BusinessRulesOptions _rules = rules.Value;
        private readonly PurchasePlanOptions _plan = plan.Value;
        private static readonly string[] BuyerMenus = ["#/" + PurchaseSlipRules.ScreenId]; // PM-1.4: Mua hàng = màn Mua hàng
        private static readonly string[] SlipApproverMenus = ["#/wf-inbox?type=" + PurchaseSlipRules.ApprovalScreenId];

        /// <summary>KHM-1.1 (D-167 f): nút mở đúng khối NCC ở Kế hoạch mua (khi đã cấu hình Agent:WebBaseUrl).</summary>
        private NotificationButton[]? BlockButtons(Guid? supplierId, DateTime date)
            => configuration[$"{AppDelicare.Model.Option.AgentOptions.Section}:WebBaseUrl"] is { Length: > 0 } web
                ? [new NotificationButton("Mở khối NCC", Url: web.TrimEnd('/') + "/index.html" + BlockLink(supplierId, date))] : null; // QR-FIX-1: tránh "/" bị chuyển hướng mất "#/…"

        private static string Day(DateTime d) => d.ToString("dd/MM", CultureInfo.InvariantCulture);

        private static string Qty(decimal v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        private static decimal Ceil4(decimal v) => Math.Ceiling(v * 10000m) / 10000m;

        // ------------------------------------------------------------------ chạy

        public async Task<IResult<PurchasePlanRunResultModel>> Run(PurchasePlanRunRequest request)
        {
            try
            {
                // SCB-3.2: "Tính lại ngay" / "Đặt phần hôm nay" cùng quy tắc job khi bật đơn tuần (đặt một ô cụ thể thì không bỏ qua).
                var skip = request.IngredientId == null ? await WeeklySkipAsync() : null;
                var (result, error) = await RunCoreAsync(request, "Người dùng chạy", skip: skip);
                return error != null ? Result<PurchasePlanRunResultModel>.Fail(error)
                    : Result<PurchasePlanRunResultModel>.Success(result!, result!.Created + result.Updated == 0 ? "Không có phần nào cần đặt thêm" : result.Summary);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Run: ", ex.ToString()));
                throw;
            }
        }

        public async Task<PurchasePlanRunResultModel> RunJobAsync(bool first)
        {
            // KD-1.7 s4: sau giờ chốt đặt NCC (20:00) không lập đề nghị gửi NCC cho ngày mai (D) – chỉ D+1 trở đi; phần thiếu của D → thẻ việc Bếp trưởng + Mua.
            var (result, error) = await RunCoreAsync(new PurchasePlanRunRequest { OnlyDue = true, MinNeedDate = AfterSupplierCutoff ? clock.Today.AddDays(2) : null },
                first ? "Job " + _plan.RunTime(0) : "Job " + _plan.RunTime(1), skip: await WeeklySkipAsync());
            if (error != null)
            {
                throw new InvalidOperationException(error);
            }
            await AlertAfterRunAsync(first);
            await AlertLateAsync(result!);
            return result!;
        }

        /// <param name="only">UI-6.54: chỉ lập cho các ô thỏa điều kiện (nguyên liệu, ô kế hoạch) – như "Đặt ngay" nhiều ô (không xóa dòng khác của đề nghị Nháp).</param>
        /// <param name="horizon">SCB-3.2: kỳ tính riêng (chốt đơn tuần – tới hết tuần sau); trống = 7 ngày từ mai.</param>
        /// <param name="skip">SCB-3.2: ô để đơn tuần lập (công tắc đơn tuần bật) – bỏ qua, không ghi thiếu.</param>
        private async Task<(PurchasePlanRunResultModel? Result, string? Error)> RunCoreAsync(PurchasePlanRunRequest request, string trigger, Func<Guid, MaterialHorizonCellModel, bool>? only = null,
            MaterialHorizonRequest? horizon = null, Func<MaterialHorizonCellModel, bool>? skip = null)
        {
            var db = unitOfWork.DbContext;
            DateTime today = clock.Today;
            var result = new PurchasePlanRunResultModel();
            // PM-1.4: yêu cầu mua Nháp (mọi nguồn) không trừ nhu cầu – cùng số tab Kế hoạch mua (D-180 j).
            var drafts = await db.PurchaseRequest.AsNoTracking().Where(p => !p.IsDeleted && p.Status == PurchaseRequestStatus.Draft && p.RequestKind != PurchaseRequestKind.Slip).ToListAsync();
            var (model, error) = await materialRequirementService.PlanHorizonAsync(horizon ?? new MaterialHorizonRequest { OrganizationUnitId = request.OrganizationUnitId }, [.. drafts.Select(d => d.Id)]);
            if (model == null)
            {
                return (null, error);
            }
            // PM-1.4 (D-180 h): job / "Tính lại" CHỈ TÍNH + NHẮC – không lập đề nghị / đơn mua (Mua hàng lập phiếu mua ở màn Mua hàng). Giữ: phần thiếu của ngày đã quá
            // giờ chốt NCC (báo Bếp trưởng + Mua), đề xuất giảm, bản ghi lần chạy (thẻ Việc của tôi). Tham số only / skip / NeedDate giữ chữ ký cũ, không còn tác dụng lập.
            _ = only;
            foreach (var item in model.ListItem)
            {
                foreach (var cell in item.ListDay.Where(c => c.Shortage > 0 && (skip == null || !skip(c))))
                {
                    if (request.MinNeedDate is { } min && cell.Date.Date < min.Date)
                    {
                        result.ListLate.Add(new PurchasePlanLateModel { Date = cell.Date.Date, IngredientId = item.IngredientId, IngredientName = item.IngredientName, Quantity = Ceil4(cell.Shortage), UnitName = item.UnitName });
                    }
                }
            }
            if (request.SuggestDecrease)
            {
                result.ListDecrease = await DecreaseSuggestionsAsync(model);
            }
            db.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = RunKey, EntityName = "PurchasePlanRun", Action = trigger, CreatedDate = clock.Now, CreatedBy = currentActor.Actor?.UserId, IsDeleted = false,
                Changes = JsonConvert.SerializeObject(new { at = clock.Now, trigger, result.Summary, requests = result.ListRequestNumber, late = result.ListLate, decrease = result.ListDecrease }),
            });
            await db.SaveChangesAsync(AppDelicare.Model.Helper.ConstantHelper.TypeSave.Update);
            return (result, null);
        }

        private static readonly Guid RunKey = Guid.Parse("6a51b0a1-0000-4000-8000-0000000000aa");

        /// <summary>Một ngày cần: cập nhật đề nghị Nháp của kế hoạch (dòng = phần phải đặt; không còn → xóa mềm dòng / hủy đề nghị rỗng) hoặc lập mới (bổ sung nếu đã có đề nghị gửi duyệt).</summary>
        private async Task<(Guid? PrId, bool Created, bool Changed)> UpsertDayAsync(DateTime date, Dictionary<Guid, (decimal Qty, MaterialHorizonItemModel Item, MaterialHorizonCellModel Cell)> want,
            PurchaseRequest? draft, bool single, MaterialHorizonModel model, string? note, string trigger)
        {
            var db = unitOfWork.DbContext;
            using var tran = await unitOfWork.OpenTransaction();
            try
            {
                DateTime now = clock.Now;
                Guid? by = currentActor.Actor?.UserId;
                bool created = false, changed = false;
                var lines = draft == null ? [] : await db.PurchaseRequestLine.Where(l => l.PurchaseRequestId == draft.Id && !l.IsDeleted).ToListAsync();
                if (draft == null && want.Count == 0)
                {
                    unitOfWork.RollbackTransaction();
                    return (null, false, false);
                }
                if (draft == null)
                {
                    bool supplement = await db.PurchaseRequest.AnyAsync(p => !p.IsDeleted && p.RequiredDate == date && p.RequestKind == PurchaseRequestKind.PlanAuto
                        && p.Status != PurchaseRequestStatus.Draft && p.Status != PurchaseRequestStatus.Cancelled && p.Status != PurchaseRequestStatus.Rejected);
                    string number = await documentNumberService.NextAsync(DocumentKind.PurchaseRequest, clock.Today);
                    draft = new PurchaseRequest
                    {
                        Id = Guid.NewGuid(), RequestNumber = number, RequestNo = number, RequestDate = now, RequiredDate = date, Status = PurchaseRequestStatus.Draft, RequestKind = PurchaseRequestKind.PlanAuto,
                        Note = $"Kế hoạch mua tự động – Ngày cần {date:dd/MM/yyyy}{(supplement ? " – BỔ SUNG phần tăng thêm" : string.Empty)} ({trigger})"
                            + (string.IsNullOrWhiteSpace(note) ? string.Empty : " – " + note.Trim()),
                    };
                    db.PurchaseRequest.Add(draft);
                    created = true;
                }
                foreach (var line in lines.Where(l => !want.ContainsKey(l.IngredientId) && !single))
                {
                    line.IsDeleted = true;
                    line.DeletedDate = now;
                    line.DeletedBy = by;
                    changed = true;
                }
                foreach (var (ingredientId, (qty, item, cell)) in want)
                {
                    bool overShare = IsOverShare(model, date, ingredientId);
                    string lineNote = (item.SupplierName == null ? "Chưa có NCC đạt" : $"NCC gợi ý: {item.SupplierName}")
                        + (cell.OrderByDate is { } ob ? $" – đặt trước {ob:dd/MM}" : string.Empty)
                        + SubstituteNote(model, date, ingredientId);
                    var line = lines.FirstOrDefault(l => l.IngredientId == ingredientId);
                    if (line == null)
                    {
                        db.PurchaseRequestLine.Add(new PurchaseRequestLine
                        {
                            Id = Guid.NewGuid(), PurchaseRequestId = draft.Id, IngredientId = ingredientId, Quantity = qty, UnitId = item.UnitId, UomId = item.UnitId, RequiredDate = date, Note = lineNote,
                            ComputedQuantity = qty, OverShare = overShare,
                        });
                        changed = true;
                    }
                    else if (line.Quantity != qty || line.Note != lineNote || line.ComputedQuantity != qty || line.OverShare != overShare)
                    {
                        line.Quantity = qty;
                        line.Note = lineNote;
                        line.ComputedQuantity = qty;
                        line.OverShare = overShare;
                        changed = true;
                    }
                }
                if (!created && !single && want.Count == 0)
                {
                    draft.Status = PurchaseRequestStatus.Cancelled;
                    draft.Note = PurchasingRules.AppendNote(draft.Note, "Hủy: không còn phần phải đặt (tồn / đơn mua đã đủ)");
                    changed = true;
                }
                // Lưu quyết định thay thế của ngày (cặp có nguyên liệu trong đề nghị) – sản xuất / phiếu xuất áp đúng tỷ lệ đã mua.
                foreach (var s in model.ListSubstitution.Where(s => s.Date.Date == date && (want.ContainsKey(s.StdIngredientId) || want.ContainsKey(s.SubIngredientId))))
                {
                    await SubstitutionRules.SaveAsync(db, DecisionOf(s), SubstitutionRules.ActionDecide, by, now);
                }
                await db.SaveChangesAsync(AppDelicare.Model.Helper.ConstantHelper.TypeSave.Update);
                unitOfWork.CommitTransaction();
                return (draft.Id, created, changed);
            }
            catch
            {
                unitOfWork.RollbackTransaction();
                throw;
            }
        }

        private static string SubstituteNote(MaterialHorizonModel model, DateTime date, Guid ingredientId)
        {
            var s = model.ListSubstitution.FirstOrDefault(x => x.Date.Date == date && (x.StdIngredientId == ingredientId || x.SubIngredientId == ingredientId) && x.ListDish.Any(d => d.SubGross > 0));
            if (s == null)
            {
                return string.Empty;
            }
            string over = IsOver(s) ? " (vượt tỷ lệ thay thế của công thức)" : string.Empty;
            return $" – thay thế: {s.SubIngredientName} {s.SharePct:0.#}% thay {s.StdIngredientName}" + over;
        }

        private static bool IsOver(MaterialHorizonSubstitutionModel s) => s.Source == "OVERRIDE" && s.SharePct > (s.MaxSharePct ?? 0m);

        /// <summary>Người mua đổi tỷ lệ thay thế vượt % tối đa của công thức → không tự duyệt (cột PurchaseRequestLine.OverShare – GAP-COL-1 P2, trước là thẻ trong ghi chú).</summary>
        private static bool IsOverShare(MaterialHorizonModel model, DateTime date, Guid ingredientId)
            => model.ListSubstitution.FirstOrDefault(x => x.Date.Date == date && (x.StdIngredientId == ingredientId || x.SubIngredientId == ingredientId) && x.ListDish.Any(d => d.SubGross > 0)) is { } s && IsOver(s);

        internal static SubstitutionRules.Decision DecisionOf(MaterialHorizonSubstitutionModel s) => new()
        {
            Date = s.Date.Date, StdIngredientId = s.StdIngredientId, SubIngredientId = s.SubIngredientId, Group = s.Group, SharePct = s.SharePct, MaxSharePct = s.MaxSharePct,
            StdUnitPrice = s.StdUnitPrice, SubUnitPrice = s.SubUnitPrice, StdUsablePrice = s.StdUsablePrice, SubUsablePrice = s.SubUsablePrice, StdWastePct = s.StdWastePct,
            SubWastePct = s.SubWastePct, SavingPct = s.SavingPct, StdSupplierName = s.StdSupplierName, SubSupplierName = s.SubSupplierName, Source = s.Source ?? "AUTO", Reason = s.Reason,
            StdOnlyByDish = s.ListDish.GroupBy(d => d.DishId).ToDictionary(g => g.Key, g => g.First().Portions > 0 ? Math.Round(g.First().StdOnlyPortions / g.First().Portions, 6) : 0m),
            SubQuantity = s.ListDish.Sum(d => d.SubGross), SavingAmount = s.SavingAmount,
        };

        // ------------------------------------------------------------------ duyệt theo rủi ro

        /// <summary>Kiểm định mức đề nghị do hệ thống lập: trả danh sách lý do vượt (rỗng = đúng định mức) + tổng ước tính.</summary>
        public async Task<(List<string> Reasons, decimal Total)> EvaluateNormAsync(Guid purchaseRequestId)
        {
            var db = unitOfWork.DbContext;
            var (total, lines) = await PurchasePlanRules.EstimateAsync(db, uomConversionService, _rules, _plan, clock.Today, purchaseRequestId);
            var ingIds = lines.Select(x => x.Line.IngredientId).Distinct().ToList();
            var names = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name ?? i.Code ?? string.Empty);
            var reasons = new List<string>();
            foreach (var (line, pick) in lines)
            {
                string name = names.GetValueOrDefault(line.IngredientId) ?? string.Empty;
                decimal? computed = PurchasePlanRules.ComputedOf(line);
                if (computed == null)
                {
                    reasons.Add($"{name}: dòng thêm tay");
                }
                else if (computed > 0 && line.Quantity > computed.Value * (1m + _plan.TolerancePct / 100m) + 0.0001m)
                {
                    reasons.Add($"{name}: vượt định mức {Math.Round((line.Quantity / computed.Value - 1m) * 100m, 0)}%");
                }
                if (pick.SupplierId == null)
                {
                    reasons.Add($"{name}: chưa có NCC đạt ({pick.Reason})");
                }
                if (pick.SplitManual)
                {
                    reasons.Add($"{name}: người mua sửa phần chia NCC");
                }
                var up = pick.ListCard.Where(c => c.Suggested && c.ChangePct >= _rules.ApprovalFlagPricePct).Select(c => c.ChangePct).DefaultIfEmpty(null).Max();
                if (up != null)
                {
                    reasons.Add($"{name}: giá NCC tăng {up:0.#}%");
                }
                if (line.OverShare)
                {
                    reasons.Add($"{name}: tỷ lệ thay thế vượt mức công thức");
                }
            }
            decimal cap = _rules.PurchaseOrderAutoApproveMaxAmount > 0 ? _rules.PurchaseOrderAutoApproveMaxAmount : _rules.PurchaseOrderDirectorApprovalAmount;
            if (total >= cap)
            {
                reasons.Add($"tổng {PurchasingRules.Money(total)} ≥ ngưỡng tự duyệt {PurchasingRules.Money(cap)}");
            }
            return (reasons, total);
        }

        /// <summary>Đúng định mức → tự duyệt + tự lập / duyệt PO; vượt → gửi duyệt (số cấp theo PurchaseRequestService.ApprovalStepScreenIdsAsync).</summary>
        private async Task ProcessAsync(Guid purchaseRequestId, PurchasePlanRunResultModel result)
        {
            var db = unitOfWork.DbContext;
            var (reasons, _) = await EvaluateNormAsync(purchaseRequestId);
            var pr = await db.PurchaseRequest.FirstAsync(p => p.Id == purchaseRequestId);
            string number = pr.RequestNumber ?? pr.RequestNo ?? string.Empty;
            if (reasons.Count == 0)
            {
                using (var tran = await unitOfWork.OpenTransaction())
                {
                    pr.Status = PurchaseRequestStatus.Approved;
                    pr.Note = PurchasingRules.AppendNote(pr.Note, PurchasePlanRules.AutoApprovedNote);
                    db.AuditChange.Add(new AuditChange
                    {
                        Id = Guid.NewGuid(), IdChange = pr.Id, EntityName = "PurchaseRequest", Action = "AutoApprove", CreatedDate = clock.Now, CreatedBy = currentActor.Actor?.UserId, IsDeleted = false,
                        Changes = JsonConvert.SerializeObject(new { note = PurchasePlanRules.AutoApprovedNote, tolerancePct = _plan.TolerancePct }),
                    });
                    await db.SaveChangesAsync(AppDelicare.Model.Helper.ConstantHelper.TypeSave.Update);
                    unitOfWork.CommitTransaction();
                }
                result.AutoApproved++;
                var conv = await purchaseRequestService.ConvertToPurchaseOrder(new PurchaseRequestConvertRequest { Id = pr.Id, Note = "Kế hoạch mua tự động" });
                if (conv.ResponseCode == 200 && conv.Data != null)
                {
                    result.PurchaseOrders += conv.Data.ListPurchaseOrder.Count;
                    result.ListMessage.AddRange(conv.Data.ListWarning);
                }
                else
                {
                    result.ListMessage.Add($"{number}: chưa lập được đơn mua – {conv.ResponseMessage}");
                }
                return;
            }
            var sub = await purchaseRequestService.Submit(new PurchaseActionRequest { Id = pr.Id, Note = "Cần duyệt: " + string.Join("; ", reasons.Take(5)) });
            if (sub.ResponseCode == 200)
            {
                result.Submitted++;
            }
            else
            {
                result.ListMessage.Add($"{number}: chưa gửi duyệt được – {sub.ResponseMessage}");
            }
        }

        // ------------------------------------------------------------------ gửi NCC

        public async Task<int> SendForRequestAsync(Guid purchaseRequestId)
        {
            var db = unitOfWork.DbContext;
            // PUR-MERGE-1: PO chứa dòng của đề nghị (kể cả PO gộp nhiều đề nghị cùng NCC + ngày giao).
            var ids = (await PurchaseOrderMerge.LinksAsync(db, [purchaseRequestId])).Where(l => l.Status == PurchaseOrderStatus.Approved).Select(l => l.PurchaseOrderId).Distinct().ToList();
            foreach (Guid id in ids)
            {
                await SendOneAsync(id); // KD-1.6: chỉ nhắc gửi (không đổi trạng thái)
            }
            return ids.Count;
        }

        /// <summary>
        /// KD-1.6 (D-165 l, o): KHÔNG tự gửi / tự đổi "Đã gửi NCC" nữa – Mua hàng sao chép tin gửi tay rồi ghi đã gửi (PurchaseOrder/MarkSent).
        /// Kênh tự động (IntegrationChannel) vẫn được gọi khi <c>AutoSend</c> bật: nhà cung cấp kênh <c>LOG</c> = "Giả lập gửi" (chỉ ghi nhật ký);
        /// mọi trường hợp đều nhắc Mua hàng gửi (bot, 1 tin / đơn / ngày) + thẻ Việc của tôi "Gửi đơn … cho NCC".
        /// </summary>
        /// <returns>true = đã giả lập gửi qua kênh LOG.</returns>
        private async Task<bool> SendOneAsync(Guid purchaseOrderId)
        {
            var db = unitOfWork.DbContext;
            var po = await db.PurchaseOrder.AsNoTracking().FirstAsync(o => o.Id == purchaseOrderId);
            string number = po.PurchaseOrderNumber ?? po.PONo ?? string.Empty;
            SupplierSendResult? r = _plan.AutoSend ? await sender.SendAsync(purchaseOrderId) : null;
            var supplier = await db.Supplier.AsNoTracking().Where(x => x.Id == po.SupplierId).Select(x => x.Name).FirstOrDefaultAsync();
            await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.PurchaseSendFailed, BuyerMenus, new
            {
                title = $"Gửi đơn mua {number} cho {supplier}",
                detail = "Kế hoạch mua › khối NCC → Xem tin & gửi NCC (dán Zalo / email của NCC)" + (r?.Ok == true ? $" · Giả lập gửi {r.Channel}: chưa gửi thật" : string.Empty),
                lines = new[] { $"📦 Ngày giao {(po.ExpectedDeliveryDate ?? po.ExpectedDate):dd/MM} · {PurchasingRules.Money(po.TotalAmount ?? 0m)}" },
                link = BlockLink(po.SupplierId, (po.ExpectedDeliveryDate ?? po.ExpectedDate ?? clock.Today).Date),
            }, $"{NotificationCatalog.PurchaseSendFailed}:{po.Id:N}:{clock.Today:yyyyMMdd}", buttons: BlockButtons(po.SupplierId, (po.ExpectedDeliveryDate ?? po.ExpectedDate ?? clock.Today).Date), requireAdd: true);
            return r?.Ok == true;
        }

        public async Task<(int Reminded, int Simulated, int Unconfirmed)> SendDueAsync()
        {
            var db = unitOfWork.DbContext;
            int reminded = 0, simulated = 0;
            // PM-1.4 (D-180 h): nhắc Mua hàng gửi các nhóm NCC × ngày đã duyệt chưa gửi (tab Gửi NCC) – không tự gửi.
            reminded = await PurchaseOrderService.ToSendCountAsync(db, clock.Today);
            if (reminded > 0)
            {
                await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.PurchaseSendFailed, BuyerMenus, new
                {
                    title = $"{reminded} nhóm đơn mua đã duyệt chưa gửi NCC",
                    detail = $"Mở Mua hàng › Gửi NCC – sao chép tin / tải Excel gửi NCC rồi ghi đã gửi (hạn {_plan.SupplierCutoffTime} ngày trước ngày giao)",
                    link = "#/" + PurchaseSlipRules.ScreenId + "?tab=send",
                }, $"{NotificationCatalog.PurchaseSendFailed}:SEND:{clock.Today:yyyyMMdd}", requireAdd: true);
            }
            _ = simulated;
            // Đơn đã gửi, sắp tới giờ giao (< SupplierConfirmHours), NCC chưa xác nhận (KD-1.6 – GAP-PUR-13) → nhắc Mua hàng gọi NCC xác nhận.
            DateTime limit = clock.Now.AddHours(Math.Max(1, _plan.SupplierConfirmHours));
            var soon = await db.PurchaseOrder.AsNoTracking()
                .Where(o => !o.IsDeleted && o.Status == PurchaseOrderStatus.Sent && (o.ExpectedDeliveryDate ?? o.ExpectedDate) != null && (o.ExpectedDeliveryDate ?? o.ExpectedDate) <= limit
                    && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= clock.Today).ToListAsync();
            var state = await PurchaseOrderSendLog.StateAsync(db, soon.Select(o => o.Id).ToList());
            soon = soon.Where(o => !(state.TryGetValue(o.Id, out var st) && st.ConfirmedAt != null)).ToList();
            if (soon.Count > 0)
            {
                var supIds = soon.Select(o => o.SupplierId).Distinct().ToList();
                var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
                await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.PurchaseSupplierUnconfirmed, BuyerMenus, new
                {
                    title = $"{soon.Count} đơn mua sắp tới giờ giao – gọi NCC xác nhận",
                    lines = soon.Take(10).Select(o => $"📞 {o.PurchaseOrderNumber ?? o.PONo} · {sups.GetValueOrDefault(o.SupplierId)} · giao {(o.ExpectedDeliveryDate ?? o.ExpectedDate):dd/MM}").ToList(),
                }, $"{NotificationCatalog.PurchaseSupplierUnconfirmed}:{clock.Today:yyyyMMdd}", requireAdd: true);
            }
            return (reminded, simulated, soon.Count);
        }

        // ------------------------------------------------------------------ bot sau lần chạy

        /// <summary>Sau lần chạy: nguyên liệu tới hạn / quá hạn đặt mà chưa có đơn mua (lần 14:00) → Mua hàng; ngày có thay thế → bếp trưởng (1 tin / ngày cần).</summary>
        private async Task AlertAfterRunAsync(bool first)
        {
            var db = unitOfWork.DbContext;
            await RemindSlipsAsync(first ? "1" : "2");
            var model = await materialRequirementService.PlanHorizonAsync(new MaterialHorizonRequest());
            foreach (var g in (model.Model?.ListSubstitution ?? []).Where(s => s.Stored && s.ListDish.Any(d => d.SubGross > 0)).GroupBy(s => s.Date.Date))
            {
                await BusinessNotifier.ToMenusAsync(notifications, db, NotificationCatalog.PurchaseSubstitution, ["#/menu-recipe"], new
                {
                    title = $"Ngày {Day(g.Key)} có dùng nguyên liệu thay thế",
                    lines = g.SelectMany(s => s.ListDish.Where(d => d.SubGross > 0).Select(d => $"⇄ {d.DishName}: {s.StdIngredientName} {Qty(d.StdGross)} + {s.SubIngredientName} {Qty(d.SubGross)}")).Take(12).ToList(),
                }, $"{NotificationCatalog.PurchaseSubstitution}:{g.Key:yyyyMMdd}", requireAdd: true);
            }
        }

        // ------------------------------------------------------------------ người mua sửa

        public async Task<IResult<bool>> OverrideSubstitute(PurchasePlanOverrideSubstituteRequest request)
        {
            if (request.SharePct is < 0 or > 100)
            {
                return Result<bool>.Fail("Tỷ lệ thay thế phải từ 0 đến 100%", false);
            }
            if (string.IsNullOrWhiteSpace(request.Reason))
            {
                return Result<bool>.Fail("Nhập lý do giữ chuẩn / đổi tỷ lệ", false);
            }
            var db = unitOfWork.DbContext;
            var (model, error) = await materialRequirementService.PlanHorizonAsync(new MaterialHorizonRequest { FromDate = request.NeedDate.Date, Days = 1 });
            var s = model?.ListSubstitution.FirstOrDefault(x => x.StdIngredientId == request.StdIngredientId && x.SubIngredientId == request.SubIngredientId);
            if (s == null)
            {
                return Result<bool>.Fail(error ?? $"Ngày {request.NeedDate:dd/MM/yyyy} không có món dùng cặp nguyên liệu thay thế này", false);
            }
            var d = DecisionOf(s);
            d.SharePct = request.SharePct;
            d.Source = "OVERRIDE";
            d.Reason = (request.SharePct == 0 ? "Người mua giữ 100% nguyên liệu chuẩn" : $"Người mua đổi tỷ lệ {request.SharePct:0.#}%") + " – " + request.Reason!.Trim();
            await SubstitutionRules.SaveAsync(db, d, SubstitutionRules.ActionOverride, currentActor.Actor?.UserId, clock.Now);
            await db.SaveChangesAsync(AppDelicare.Model.Helper.ConstantHelper.TypeSave.Update);
            return Result<bool>.Success(true, request.SharePct == 0 ? $"Đã giữ 100% {s.StdIngredientName} ngày {request.NeedDate:dd/MM} – bấm Tính lại ngay để cập nhật đề nghị" : $"Đã đổi tỷ lệ {s.SubIngredientName} {request.SharePct:0.#}% ngày {request.NeedDate:dd/MM}");
        }
    }
}

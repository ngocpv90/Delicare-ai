using System.Globalization;
using System.Text;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// PM-1.3 (D-180 e): tab "Gửi NCC" của màn Mua hàng – mỗi dòng = 1 NCC × 1 ngày giao: đơn Đã duyệt chưa gửi (đã gộp mọi phiếu lúc duyệt – D-152),
    /// đơn bổ sung (<c>[BO_SUNG:]</c>) hoặc đơn đã gửi bị giảm theo phiếu (<c>[BAO_GIAM]</c>). Tin nhắn gộp, Excel mẫu gửi NCC cho cả nhóm, ghi đã gửi cả nhóm
    /// (kênh + ghi chú – IntegrationLog như KD-1.6), NCC báo thiếu → phần thiếu hiện lại trên kế hoạch. Nhận hàng / QA / nhập kho không đổi.
    /// </summary>
    public partial class PurchaseOrderService
    {
        public const string KindNew = "NEW";
        public const string KindSupplement = "SUPPLEMENT";
        public const string KindDecrease = "DECREASE";
        /// <summary>MH-1.5 (D-217 g): đơn đã gửi được gộp thêm – "Cần báo bổ sung".</summary>
        public const string KindAdd = "ADD";

        public static string KindName(string kind) => kind switch { KindSupplement => "Đơn bổ sung", KindDecrease => "Báo giảm", KindAdd => "Báo bổ sung", _ => "Đơn mới" };

        private sealed record SendPo(PurchaseOrder Po, string Kind, DateTime Day);

        /// <summary>Đơn cần gửi NCC (ngày giao từ hôm nay): Đã duyệt chưa có phiếu nhập; đã gửi + cờ Báo giảm (DecreasePending) chưa nhận. Dùng chung cho số trên tab.</summary>
        private static async Task<List<SendPo>> ToSendAsync(DatabaseContext db, DateTime today)
        {
            var pos = await db.PurchaseOrder.AsNoTracking().Where(o => !o.IsDeleted && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= today
                && (o.Status == PurchaseOrderStatus.Approved || (o.Status == PurchaseOrderStatus.Sent && o.DecreasePending))).ToListAsync();
            var ids = pos.Select(o => o.Id).ToList();
            var received = (await db.GoodsReceipt.AsNoTracking().Where(g => g.PurchaseOrderId != null && ids.Contains(g.PurchaseOrderId.Value) && !g.IsDeleted && g.Status != GoodsReceiptStatus.Cancelled)
                .Select(g => g.PurchaseOrderId!.Value).Distinct().ToListAsync()).ToHashSet();
            return [.. pos.Where(o => !received.Contains(o.Id)).Select(o => new SendPo(o,
                o.Status == PurchaseOrderStatus.Sent ? (PurchaseOrderMerge.HasPendingAdd(o.Note) ? KindAdd : KindDecrease) : PurchaseOrderMerge.IsSupplement(o) ? KindSupplement : KindNew, PurchaseOrderMerge.DeliveryDay(o)!.Value))];
        }

        /// <summary>MH-1.6: đơn cần gửi / báo NCC → loại (NEW / SUPPLEMENT / ADD / DECREASE) – tab "Cần gửi NCC" + nút trên chi tiết phiếu.</summary>
        public static async Task<Dictionary<Guid, string>> ToSendKindsAsync(DatabaseContext db, DateTime today)
            => (await ToSendAsync(db, today)).GroupBy(x => x.Po.Id).ToDictionary(g => g.Key, g => g.First().Kind);

        /// <summary>Số nhóm NCC × ngày × loại chờ gửi (số trên tab Gửi NCC).</summary>
        public static async Task<int> ToSendCountAsync(DatabaseContext db, DateTime today)
            => (await ToSendAsync(db, today)).Select(x => (x.Po.SupplierId, x.Day, x.Kind)).Distinct().Count();

        public async Task<IResult<PurchaseSendBoardModel>> GetSendBoard()
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime today = _clock.Today;
                var plan = _serviceProvider.GetService<IOptions<PurchasePlanOptions>>()?.Value ?? new PurchasePlanOptions();
                TimeSpan cutoff = PurchasePlan.PurchasePlanRules.ParseTime(plan.SupplierCutoffTime, new TimeSpan(20, 0, 0));
                var board = new PurchaseSendBoardModel { Today = today, CutoffTime = plan.SupplierCutoffTime };
                board.PendingSlipCount = await db.PurchaseRequest.AsNoTracking().CountAsync(p => !p.IsDeleted && p.Status == PurchaseRequestStatus.PendingApproval && p.RequestKind == PurchaseRequestKind.Slip);
                var toSend = await ToSendAsync(db, today);
                var sentPos = await db.PurchaseOrder.AsNoTracking().Where(o => !o.IsDeleted && o.Status == PurchaseOrderStatus.Sent && (o.ExpectedDeliveryDate ?? o.ExpectedDate) >= today).ToListAsync();
                var state = await PurchaseOrderSendLog.StateAsync(db, sentPos.Select(o => o.Id).ToList());
                var waiting = sentPos.Where(o => !(state.TryGetValue(o.Id, out var s) && s.ConfirmedAt != null) && !toSend.Any(t => t.Po.Id == o.Id))
                    .Select(o => new SendPo(o, PurchaseOrderMerge.IsSupplement(o) ? KindSupplement : KindNew, PurchaseOrderMerge.DeliveryDay(o)!.Value)).ToList();
                var all = toSend.Concat(waiting).ToList();
                var poIds = all.Select(x => x.Po.Id).ToList();
                var lines = await db.PurchaseOrderLine.AsNoTracking().Where(l => poIds.Contains(l.PurchaseOrderId) && !l.IsDeleted).ToListAsync();
                var ingIds = lines.Select(l => l.IngredientId).Distinct().ToList();
                var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name ?? i.Code ?? string.Empty);
                var units = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Symbol ?? u.Name ?? u.Code ?? string.Empty);
                var supIds = all.Select(x => x.Po.SupplierId).Distinct().ToList();
                var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id);
                var prIds = lines.SelectMany(l => PurchaseOrderMerge.SourcesOf(l, all.First(x => x.Po.Id == l.PurchaseOrderId).Po.PurchaseRequestId)).Distinct().ToList();
                var slipNos = await db.PurchaseRequest.AsNoTracking().Where(p => prIds.Contains(p.Id) && p.RequestKind == PurchaseRequestKind.Slip)
                    .ToDictionaryAsync(p => p.Id, p => p.RequestNumber ?? p.RequestNo ?? string.Empty);
                var users = await CommonAccess.UserNamesAsync(db, state.Values.Select(s => s.SentBy));
                PurchaseSendGroupModel Build(IGrouping<(Guid Sup, DateTime Day, string Kind), SendPo> g)
                {
                    var sup = sups.GetValueOrDefault(g.Key.Sup);
                    var mine = lines.Where(l => g.Any(x => x.Po.Id == l.PurchaseOrderId)).ToList();
                    var st = g.Select(x => state.TryGetValue(x.Po.Id, out var s) ? s : default).Where(s => s.SentAt != null).OrderByDescending(s => s.SentAt).FirstOrDefault();
                    DateTime deadline = PurchaseSlipRules.DeadlineOf(g.Key.Day, cutoff);
                    return new PurchaseSendGroupModel
                    {
                        Key = $"{g.Key.Sup:N}|{g.Key.Day:yyyy-MM-dd}|{g.Key.Kind}", SupplierId = g.Key.Sup, SupplierName = sup?.Name ?? sup?.Code, SupplierPhone = sup?.Phone, SupplierEmail = sup?.Email,
                        Date = g.Key.Day, DeadlineAt = deadline, IsLate = deadline <= _clock.Now, Kind = g.Key.Kind, KindName = KindName(g.Key.Kind),
                        ListPurchaseOrderId = [.. g.Select(x => x.Po.Id)], ListPurchaseOrderNumber = [.. g.Select(x => Number(x.Po))],
                        ListSlipNumber = [.. mine.SelectMany(l => PurchaseOrderMerge.SourcesOf(l, g.First(x => x.Po.Id == l.PurchaseOrderId).Po.PurchaseRequestId))
                            .Where(slipNos.ContainsKey).Select(id => slipNos[id]).Distinct().Order()],
                        TotalAmount = Math.Round(mine.Sum(l => l.LineAmount), 0),
                        SentAt = st.SentAt, SentChannelName = st.Channel != null ? PurchaseOrderSendLog.Channels.GetValueOrDefault(st.Channel, st.Channel) : null,
                        SentByName = st.SentBy is { } sb ? users.GetValueOrDefault(sb) : null,
                        ListLine = [.. mine.OrderBy(l => ings.GetValueOrDefault(l.IngredientId)).Select(l => new PurchaseSendLineModel
                        {
                            PurchaseOrderLineId = l.Id, PurchaseOrderId = l.PurchaseOrderId, IngredientId = l.IngredientId, IngredientName = ings.GetValueOrDefault(l.IngredientId), Quantity = l.Quantity,
                            UnitName = units.GetValueOrDefault(l.UnitId != Guid.Empty ? l.UnitId : l.UomId), UnitPrice = l.UnitPrice, Amount = l.LineAmount,
                            ChangeText = g.Key.Kind == KindDecrease ? DecreaseText(g.First(x => x.Po.Id == l.PurchaseOrderId).Po.Note, ings.GetValueOrDefault(l.IngredientId))
                                : g.Key.Kind == KindAdd ? PurchaseOrderMerge.AddedText(g.First(x => x.Po.Id == l.PurchaseOrderId).Po.Note, l.IngredientId, l.Quantity, units.GetValueOrDefault(l.UnitId != Guid.Empty ? l.UnitId : l.UomId)) : null,
                        })],
                    };
                }
                board.ListToSend = [.. toSend.GroupBy(x => (Sup: x.Po.SupplierId, x.Day, x.Kind)).Select(Build).OrderBy(g => g.Date).ThenBy(g => g.SupplierName)];
                board.ListSent = [.. waiting.GroupBy(x => (Sup: x.Po.SupplierId, x.Day, x.Kind)).Select(Build).OrderBy(g => g.Date).ThenBy(g => g.SupplierName)];
                return Result<PurchaseSendBoardModel>.Success(board, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSendBoard: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>"Giảm Cải ngọt 45 → 40 theo phiếu mua …" gần nhất của nguyên liệu trên ghi chú đơn (Báo giảm).</summary>
        private static string? DecreaseText(string? poNote, string? ingredient)
            => string.IsNullOrEmpty(poNote) || string.IsNullOrEmpty(ingredient) ? null
                : poNote.Split(["\n", " | "], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault(s => s.StartsWith("Giảm " + ingredient + " ", StringComparison.Ordinal)) is { } t ? t.Replace(" (báo NCC)", string.Empty).Replace(PurchaseSlipRules.DecreaseTag, string.Empty).Trim() : null;

        private async Task<List<PurchaseOrderDetailModel>> GroupDetailsAsync(IReadOnlyCollection<Guid> ids)
        {
            var list = new List<PurchaseOrderDetailModel>();
            foreach (Guid id in ids.Distinct())
            {
                if (await DetailAsync(id) is { } d)
                {
                    list.Add(d);
                }
            }
            return list;
        }

        /// <summary>Tin gộp gửi NCC cho cả nhóm (Đơn mới / Đơn bổ sung / Báo giảm) – sao chép dán Zalo / email (KD-1.6).</summary>
        public async Task<IResult<PurchaseOrderSendTextModel>> GetGroupSendText(List<Guid> ids)
        {
            try
            {
                var details = await GroupDetailsAsync(ids ?? []);
                if (details.Count == 0)
                {
                    return Result<PurchaseOrderSendTextModel>.Fail(ConstantHelper.Message.PurchaseSendGroupEmpty);
                }
                var first = details[0];
                var po = first.PurchaseOrder;
                DateTime? day = po.ExpectedDeliveryDate ?? po.ExpectedDate;
                bool added = details.Any(d => d.PurchaseOrder.Status == PurchaseOrderStatus.Sent && d.PurchaseOrder.DecreasePending && PurchaseOrderMerge.HasPendingAdd(d.PurchaseOrder.Note));
                bool decrease = !added && details.Any(d => d.PurchaseOrder.Status == PurchaseOrderStatus.Sent && d.PurchaseOrder.DecreasePending);
                bool supplement = details.Any(d => PurchaseOrderMerge.IsSupplement(d.PurchaseOrder));
                var sb = new StringBuilder();
                sb.Append("Kính gửi ").Append(first.SupplierName ?? "Quý nhà cung cấp").AppendLine(",");
                sb.Append("DELI-CARE ").Append(added ? "BÁO BỔ SUNG đơn" : decrease ? "BÁO GIẢM đơn" : supplement ? "đặt BỔ SUNG theo đơn" : "đặt hàng theo đơn").Append(' ').Append(string.Join(", ", details.Select(d => Number(d.PurchaseOrder))));
                if (day is { } dd)
                {
                    sb.Append(" – giao ").Append(WeekdayVi[(int)dd.DayOfWeek]).Append(' ').Append(dd.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
                }
                sb.AppendLine(":");
                int i = 1;
                foreach (var l in details.SelectMany(d => d.ListLine).GroupBy(l => (l.IngredientId, l.UnitId, l.UnitPrice)))
                {
                    decimal q = l.Sum(x => x.Quantity), amt = l.Sum(x => x.LineAmount);
                    sb.Append(i++).Append(". ").Append(l.First().IngredientName).Append(": ").Append(PurchasingRules.Money(q)).Append(' ').Append(l.First().UnitName);
                    if (l.Key.UnitPrice > 0)
                    {
                        sb.Append(" × ").Append(PurchasingRules.Money(l.Key.UnitPrice)).Append(" = ").Append(PurchasingRules.Money(amt)).Append(" đ");
                    }
                    if (decrease && DecreaseText(string.Join("\n", details.Select(d => d.PurchaseOrder.Note)), l.First().IngredientName) is { } ch)
                    {
                        sb.Append(" (").Append(ch).Append(')');
                    }
                    if (added && PurchaseOrderMerge.AddedText(string.Join("\n", details.Select(d => d.PurchaseOrder.Note)), l.Key.IngredientId, q, l.First().UnitName) is { } add)
                    {
                        sb.Append(" (").Append(add).Append(')');
                    }
                    sb.AppendLine();
                }
                decimal total = details.Sum(d => d.SubtotalAmount);
                sb.Append("Tổng: ").Append(PurchasingRules.Money(total)).AppendLine(" đ chưa VAT");
                sb.Append("Nhờ anh/chị xác nhận lại giúp DELI-CARE. Cảm ơn!");
                return Result<PurchaseOrderSendTextModel>.Success(new PurchaseOrderSendTextModel
                {
                    Id = po.Id, PurchaseOrderNumber = string.Join(", ", details.Select(d => Number(d.PurchaseOrder))), Status = po.Status, StatusName = first.StatusName, SupplierId = po.SupplierId,
                    SupplierName = first.SupplierName, SupplierPhone = first.SupplierPhone, SupplierEmail = first.SupplierEmail, ExpectedDeliveryDate = day,
                    TotalAmount = details.Sum(d => d.TotalAmountInclVat), Text = sb.ToString(),
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetGroupSendText: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Excel mẫu gửi NCC cho cả nhóm (anh yêu cầu – D-180 e): tiêu đề NCC, ngày giao, số đơn, dòng nguyên liệu – số – đơn vị – đơn giá – thành tiền, tổng, ghi chú giao hàng.</summary>
        public async Task<IResult<(byte[] File, string Name)>> ExportGroup(List<Guid> ids)
        {
            try
            {
                var details = await GroupDetailsAsync(ids ?? []);
                if (details.Count == 0 || details.All(d => d.ListLine.Count == 0))
                {
                    return Result<(byte[], string)>.Fail(ConstantHelper.Message.PurchaseSendGroupEmpty);
                }
                foreach (var d in details.Where(d => d.PurchaseOrder.DecreasePending && PurchaseOrderMerge.HasPendingAdd(d.PurchaseOrder.Note)))
                {
                    foreach (var l in d.ListLine)
                    {
                        l.Note = PurchaseOrderMerge.AddedText(d.PurchaseOrder.Note, l.IngredientId, l.Quantity, l.UnitName) ?? l.Note; // MH-1.5: "thêm x, tổng y"
                    }
                }
                byte[] file = await BuildOrderWorkbookAsync(details);
                var po = details[0].PurchaseOrder;
                string sup = AsciiName(details[0].SupplierName);
                string name = $"Dat_hang_{sup}_{(po.ExpectedDeliveryDate ?? po.ExpectedDate ?? _clock.Today):ddMMyyyy}.xlsx";
                return Result<(byte[], string)>.Success((file, name), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportGroup: ", ex.ToString()));
                throw;
            }
        }

        private static string AsciiName(string? s)
        {
            string n = (s ?? "NCC").Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
            var chars = n.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray();
            string r = System.Text.RegularExpressions.Regex.Replace(new string(chars), "_+", "_").Trim('_');
            return r.Length == 0 ? "NCC" : r.Length > 40 ? r[..40] : r;
        }

        /// <summary>Ghi đã gửi cho cả nhóm: Đã duyệt → Đã gửi NCC (MarkSent); đơn Báo giảm → ghi lần gửi + gỡ thẻ Báo giảm.</summary>
        public async Task<IResult<int>> MarkSentGroup(PurchaseSendGroupRequest request)
        {
            var ids = (request.ListPurchaseOrderId ?? []).Distinct().ToList();
            if (ids.Count == 0)
            {
                return Result<int>.Fail(ConstantHelper.Message.PurchaseSendGroupEmpty, 0);
            }
            int done = 0;
            string? supplier = null;
            foreach (Guid id in ids)
            {
                var r = await MarkSent(new PurchaseOrderMarkSentRequest { Id = id, Channel = request.Channel, Note = request.Note });
                if (r.ResponseCode != 200)
                {
                    return done == 0 ? Result<int>.Fail(r.ResponseMessage ?? ConstantHelper.Message.InternalServer, 0)
                        : Result<int>.Success(done, $"Đã ghi gửi {done} / {ids.Count} đơn – {r.ResponseMessage}");
                }
                supplier ??= r.Data?.SupplierName;
                var db = _unitOfWork.DbContext;
                var po = await db.PurchaseOrder.FirstOrDefaultAsync(o => o.Id == id);
                if (po?.DecreasePending == true)
                {
                    bool wasAdd = PurchaseOrderMerge.HasPendingAdd(po.Note);
                    po.DecreasePending = false;
                    po.Note = PurchasingRules.AppendNote(PurchaseOrderMerge.ClearAdded(po.Note), $"Đã báo NCC phần {(wasAdd ? "bổ sung" : "giảm")} ({_clock.Now:HH:mm dd/MM})");
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                }
                done++;
            }
            string channel = PurchaseOrderSendLog.Channels.GetValueOrDefault((request.Channel ?? "ZALO").Trim().ToUpperInvariant(), request.Channel ?? "Zalo");
            return Result<int>.Success(done, string.Format(ConstantHelper.Message.PurchaseSendGroupDone, done, supplier, channel));
        }

        /// <summary>NCC báo thiếu một dòng đơn đã gửi (chưa nhận): số NCC giao được; phần thiếu hiện lại "thiếu" trên kế hoạch → Mua hàng lập phiếu mới (D-180 e).</summary>
        public async Task<IResult<PurchaseOrderDetailModel>> SupplierShort(PurchaseSupplierShortRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                var line = await db.PurchaseOrderLine.FirstOrDefaultAsync(l => l.Id == request.PurchaseOrderLineId && !l.IsDeleted);
                var po = line == null ? null : await db.PurchaseOrder.FirstOrDefaultAsync(o => o.Id == line.PurchaseOrderId && !o.IsDeleted);
                string? error = line == null || po == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : po.Status != PurchaseOrderStatus.Sent ? string.Format(ConstantHelper.Message.PurchaseDecreaseInvalidStatus, Number(po), PurchaseOrderStatus.Label(po.Status))
                    : (await ReceiptsAsync(po.Id)).Count != 0 ? string.Format(ConstantHelper.Message.PurchaseDecreaseHasReceipt, Number(po))
                    : request.Quantity < 0 || request.Quantity >= line.Quantity ? string.Format(ConstantHelper.Message.PurchaseDecreaseQuantity, PurchasingRules.Money(line.Quantity))
                    : null;
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PurchaseOrderDetailModel>.Fail(error);
                }
                decimal old = line!.Quantity;
                string ingredient = await db.Ingredient.AsNoTracking().Where(i => i.Id == line.IngredientId).Select(i => i.Name).FirstOrDefaultAsync() ?? string.Empty;
                line.Quantity = request.Quantity;
                line.LineAmount = Math.Round(request.Quantity * line.UnitPrice, 0, MidpointRounding.AwayFromZero); // UF2-Y (SCM2-E10-1): thành tiền làm tròn đồng
                line.Amount = line.LineAmount;
                po!.TotalAmount = await db.PurchaseOrderLine.Where(l => l.PurchaseOrderId == po.Id && !l.IsDeleted && l.Id != line.Id).SumAsync(l => l.LineAmount) + line.LineAmount;
                po.Note = PurchasingRules.AppendNote(po.Note, $"NCC báo thiếu {ingredient}: {PurchasingRules.Qty(old)} → {PurchasingRules.Qty(request.Quantity)}"
                    + (string.IsNullOrWhiteSpace(request.Reason) ? string.Empty : " – " + request.Reason.Trim()));
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<PurchaseOrderDetailModel>.Success((await DetailAsync(po.Id))!, string.Format(ConstantHelper.Message.PurchaseSupplierShortDone, ingredient, PurchasingRules.Qty(old), PurchasingRules.Qty(request.Quantity)));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SupplierShort: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }
    }
}

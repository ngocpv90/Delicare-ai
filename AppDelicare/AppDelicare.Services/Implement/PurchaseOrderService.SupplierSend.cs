using System.Globalization;
using System.Text;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KD-1.6 (D-165 l, o): gửi NCC kiểu sao chép. Hệ thống soạn tin đặt hàng (+ PDF in sẵn có) → Mua hàng sao chép dán Zalo / email của NCC rồi bấm
    /// "Sao chép &amp; ghi đã gửi" (người, kênh, giờ – đơn Đã duyệt chuyển Đã gửi NCC) → khi NCC trả lời bấm "NCC đã xác nhận".
    /// Không gửi tự động (Zalo cá nhân không có API). Chỗ lưu kênh / người / giờ / xác nhận: IntegrationLog (GAP-PUR-13 PROPOSED, cùng cách GAP-KD-01).
    /// </summary>
    public partial class PurchaseOrderService
    {
        private Guid? ActorId => _serviceProvider.GetService<ICurrentActor>()?.Actor?.UserId;

        public async Task<IResult<PurchaseOrderSendTextModel>> GetSendText(Guid id)
        {
            try
            {
                var detail = await DetailAsync(id);
                if (detail == null)
                {
                    return Result<PurchaseOrderSendTextModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var po = detail.PurchaseOrder;
                return Result<PurchaseOrderSendTextModel>.Success(new PurchaseOrderSendTextModel
                {
                    Id = po.Id, PurchaseOrderNumber = po.PurchaseOrderNumber ?? po.PONo, Status = po.Status, StatusName = detail.StatusName, SupplierId = po.SupplierId,
                    SupplierName = detail.SupplierName, SupplierPhone = detail.SupplierPhone, SupplierEmail = detail.SupplierEmail,
                    ExpectedDeliveryDate = po.ExpectedDeliveryDate ?? po.ExpectedDate, TotalAmount = detail.TotalAmountInclVat, Text = SupplierText(detail),
                    SentAt = detail.SentAt, SentChannelName = detail.SentChannelName, SentByName = detail.SentByName, SupplierConfirmedAt = detail.SupplierConfirmedAt,
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSendText: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Ghi đã gửi: Đã duyệt → Đã gửi NCC + dấu gửi; đơn đã gửi / đang nhận → chỉ ghi thêm lần gửi lại.</summary>
        public async Task<IResult<PurchaseOrderDetailModel>> MarkSent(PurchaseOrderMarkSentRequest request)
        {
            string channel = string.IsNullOrWhiteSpace(request.Channel) ? "ZALO" : request.Channel.Trim().ToUpperInvariant();
            if (!PurchaseOrderSendLog.Channels.ContainsKey(channel))
            {
                return Result<PurchaseOrderDetailModel>.Fail(ConstantHelper.Message.PurchaseSendChannelInvalid);
            }
            var db = _unitOfWork.DbContext;
            var po = await db.PurchaseOrder.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.Id && !x.IsDeleted);
            if (po == null)
            {
                return Result<PurchaseOrderDetailModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            string number = po.PurchaseOrderNumber ?? po.PONo ?? string.Empty;
            string supplier = await db.Supplier.AsNoTracking().Where(s => s.Id == po.SupplierId).Select(s => s.Name).FirstOrDefaultAsync() ?? string.Empty;
            string message = string.Format(ConstantHelper.Message.PurchaseMarkSentDone, number, supplier, PurchaseOrderSendLog.Channels[channel]);
            Guid? by = ActorId;
            if (po.Status == PurchaseOrderStatus.Approved)
            {
                var r = await ChangeStatus(po.Id, [PurchaseOrderStatus.Approved], PurchaseOrderStatus.Sent, "gửi PO cho NCC",
                    $"Gửi NCC qua {PurchaseOrderSendLog.Channels[channel]}" + (string.IsNullOrWhiteSpace(request.Note) ? string.Empty : ": " + request.Note!.Trim()),
                    p =>
                    {
                        PurchaseOrderSendLog.RecordSent(db, p.Id, channel, _clock.Now, by);
                        return Task.FromResult<string?>(null);
                    });
                return r.ResponseCode == 200 ? Result<PurchaseOrderDetailModel>.Success(r.Data!, message) : r;
            }
            if (po.Status is not (PurchaseOrderStatus.Sent or PurchaseOrderStatus.PartiallyReceived))
            {
                return Result<PurchaseOrderDetailModel>.Fail(string.Format(ConstantHelper.Message.PurchaseMarkSentInvalid, number, PurchaseOrderStatus.Label(po.Status)));
            }
            try
            {
                PurchaseOrderSendLog.RecordSent(db, po.Id, channel, _clock.Now, by);
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                return Result<PurchaseOrderDetailModel>.Success((await DetailAsync(po.Id))!, message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MarkSent: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>NCC đã xác nhận đơn (đơn Đã gửi NCC / đang nhận) – ghi một lần, bấm lại không ghi thêm.</summary>
        public async Task<IResult<PurchaseOrderDetailModel>> MarkSupplierConfirmed(PurchaseActionRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var po = await db.PurchaseOrder.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.Id && !x.IsDeleted);
                if (po == null)
                {
                    return Result<PurchaseOrderDetailModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                string number = po.PurchaseOrderNumber ?? po.PONo ?? string.Empty;
                if (po.Status is not (PurchaseOrderStatus.Sent or PurchaseOrderStatus.PartiallyReceived or PurchaseOrderStatus.Received))
                {
                    return Result<PurchaseOrderDetailModel>.Fail(string.Format(ConstantHelper.Message.PurchaseSupplierConfirmInvalid, number));
                }
                var state = await PurchaseOrderSendLog.StateAsync(db, [po.Id]);
                if (!(state.TryGetValue(po.Id, out var s) && s.ConfirmedAt != null))
                {
                    PurchaseOrderSendLog.RecordConfirmed(db, po.Id, _clock.Now, ActorId);
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                }
                return Result<PurchaseOrderDetailModel>.Success((await DetailAsync(po.Id))!, string.Format(ConstantHelper.Message.PurchaseSupplierConfirmedDone, number));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MarkSupplierConfirmed: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>
        /// KD-1.7 s5 (D-165 bổ sung 2): giảm số lượng một dòng đơn mua đã gửi NCC (chưa nhận hàng) khi khách giảm – báo NCC trước giờ chốt 20:00.
        /// Lý do bắt buộc, không qua duyệt (giảm không tăng chi), AuditChange tự ghi; cột sẵn có (Quantity / LineAmount / TotalAmount).
        /// </summary>
        public async Task<IResult<PurchaseOrderDetailModel>> DecreaseLine(PurchaseOrderLineDecreaseRequest request)
        {
            string? reason = request.Reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length < 3)
            {
                return Result<PurchaseOrderDetailModel>.Fail(ConstantHelper.Message.CancelReasonRequired);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                var line = await db.PurchaseOrderLine.FirstOrDefaultAsync(l => l.Id == request.Id && !l.IsDeleted);
                var po = line == null ? null : await db.PurchaseOrder.FirstOrDefaultAsync(o => o.Id == line.PurchaseOrderId && !o.IsDeleted);
                string? error = line == null || po == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : po.Status != PurchaseOrderStatus.Sent ? string.Format(ConstantHelper.Message.PurchaseDecreaseInvalidStatus, po.PurchaseOrderNumber ?? po.PONo, PurchaseOrderStatus.Label(po.Status))
                    : (await ReceiptsAsync(po.Id)).Count != 0 ? string.Format(ConstantHelper.Message.PurchaseDecreaseHasReceipt, po.PurchaseOrderNumber ?? po.PONo)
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
                line.LineAmount = Math.Round(request.Quantity * line.UnitPrice, 0);
                line.Amount = line.LineAmount;
                po!.TotalAmount = await db.PurchaseOrderLine.Where(l => l.PurchaseOrderId == po.Id && !l.IsDeleted && l.Id != line.Id).SumAsync(l => l.LineAmount) + line.LineAmount;
                po.Note = PurchasingRules.AppendNote(po.Note, $"Giảm {ingredient} {PurchasingRules.Money(old)} → {PurchasingRules.Money(request.Quantity)} (báo NCC): {reason}");
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<PurchaseOrderDetailModel>.Success((await DetailAsync(po.Id))!, string.Format(ConstantHelper.Message.PurchaseDecreaseDone, ingredient, PurchasingRules.Money(old), PurchasingRules.Money(request.Quantity), po.PurchaseOrderNumber ?? po.PONo));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DecreaseLine: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Gắn trạng thái gửi / xác nhận vào chi tiết PO (gọi trong DetailAsync).</summary>
        private async Task FillSendStateAsync(PurchaseOrderDetailModel detail)
        {
            var db = _unitOfWork.DbContext;
            var state = await PurchaseOrderSendLog.StateAsync(db, [detail.PurchaseOrder.Id]);
            if (!state.TryGetValue(detail.PurchaseOrder.Id, out var s))
            {
                return;
            }
            var names = await CommonAccess.UserNamesAsync(db, [s.SentBy, s.ConfirmedBy]);
            detail.SentAt = s.SentAt;
            detail.SentChannel = s.Channel;
            detail.SentChannelName = s.Channel != null ? PurchaseOrderSendLog.Channels.GetValueOrDefault(s.Channel, s.Channel) : null;
            detail.SentByName = s.SentBy is { } sb ? names.GetValueOrDefault(sb) : null;
            detail.SupplierConfirmedAt = s.ConfirmedAt;
            detail.SupplierConfirmedByName = s.ConfirmedBy is { } cb ? names.GetValueOrDefault(cb) : null;
        }

        private static readonly string[] WeekdayVi = ["Chủ nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy"];

        /// <summary>Tin đặt hàng gửi NCC: đơn, ngày giao, từng dòng (số lượng × đơn giá), tổng – dán Zalo / email.</summary>
        internal static string SupplierText(PurchaseOrderDetailModel d)
        {
            var po = d.PurchaseOrder;
            var sb = new StringBuilder();
            DateTime? day = po.ExpectedDeliveryDate ?? po.ExpectedDate;
            sb.Append("Kính gửi ").Append(d.SupplierName ?? "Quý nhà cung cấp").AppendLine(",");
            sb.Append("DELI-CARE đặt hàng theo đơn ").Append(po.PurchaseOrderNumber ?? po.PONo);
            if (day is { } dd)
            {
                sb.Append(" – giao ").Append(WeekdayVi[(int)dd.DayOfWeek]).Append(' ').Append(dd.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
                if (dd.TimeOfDay != TimeSpan.Zero)
                {
                    sb.Append(" lúc ").Append(dd.ToString("HH:mm", CultureInfo.InvariantCulture));
                }
            }
            sb.AppendLine(":");
            int i = 1;
            foreach (var l in d.ListLine)
            {
                sb.Append(i++).Append(". ").Append(l.IngredientName).Append(": ").Append(PurchasingRules.Money(l.Quantity)).Append(' ').Append(l.UnitName);
                if (l.UnitPrice > 0)
                {
                    sb.Append(" × ").Append(PurchasingRules.Money(l.UnitPrice)).Append(" = ").Append(PurchasingRules.Money(l.LineAmount)).Append(" đ");
                }
                if (!string.IsNullOrWhiteSpace(l.Note))
                {
                    sb.Append(" (").Append(l.Note!.Trim()).Append(')');
                }
                sb.AppendLine();
            }
            sb.Append("Tổng: ").Append(PurchasingRules.Money(d.SubtotalAmount)).Append(" đ chưa VAT");
            if (d.VatAmount > 0)
            {
                sb.Append(" · gồm VAT ").Append(PurchasingRules.Money(d.TotalAmountInclVat)).Append(" đ");
            }
            sb.AppendLine();
            sb.Append("Nhờ anh/chị xác nhận lại giúp DELI-CARE. Cảm ơn!");
            return sb.ToString();
        }
    }

    /// <summary>
    /// KD-1.6 (GAP-PUR-13 PROPOSED): dấu "đã gửi NCC" (kênh, người, giờ) và "NCC đã xác nhận" ghi vào IntegrationLog (sổ chỉ ghi thêm) – không thêm bảng / cột.
    /// Khóa: <c>PO_SENT:&lt;PO N&gt;:&lt;kênh&gt;:&lt;giờ&gt;</c> / <c>PO_CONFIRMED:&lt;PO N&gt;:&lt;giờ&gt;</c>.
    /// </summary>
    public static class PurchaseOrderSendLog
    {
        public const string SentOperation = "PO_SENT_MANUAL";
        public const string ConfirmedOperation = "PO_SUPPLIER_CONFIRMED";
        private const string SentPrefix = "PO_SENT:";
        private const string ConfirmedPrefix = "PO_CONFIRMED:";

        public static readonly IReadOnlyDictionary<string, string> Channels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ZALO"] = "Zalo", ["PHONE"] = "Điện thoại", ["EMAIL"] = "Email", ["OTHER"] = "Khác",
        };

        public static void RecordSent(DatabaseContext db, Guid poId, string channel, DateTime now, Guid? by)
            => db.IntegrationLog.Add(new IntegrationLog
            {
                Id = Guid.NewGuid(), DirectionCode = "OUT", OperationCode = SentOperation, RequestAt = now, ResponseAt = now, LogStatus = "SENT",
                CorrelationId = poId.ToString("N"), IdempotencyKey = $"{SentPrefix}{poId:N}:{channel}:{now:yyyyMMddHHmmss}", CreatedBy = by, CreatedDate = now, IsDeleted = false,
            });

        public static void RecordConfirmed(DatabaseContext db, Guid poId, DateTime now, Guid? by)
            => db.IntegrationLog.Add(new IntegrationLog
            {
                Id = Guid.NewGuid(), DirectionCode = "IN", OperationCode = ConfirmedOperation, RequestAt = now, ResponseAt = now, LogStatus = "CONFIRMED",
                CorrelationId = poId.ToString("N"), IdempotencyKey = $"{ConfirmedPrefix}{poId:N}:{now:yyyyMMddHHmmss}", CreatedBy = by, CreatedDate = now, IsDeleted = false,
            });

        /// <summary>Lần gửi gần nhất + lần xác nhận đầu tiên theo PO.</summary>
        public static async Task<Dictionary<Guid, (DateTime? SentAt, string? Channel, Guid? SentBy, DateTime? ConfirmedAt, Guid? ConfirmedBy)>> StateAsync(DatabaseContext db, IReadOnlyCollection<Guid> poIds)
        {
            var map = new Dictionary<Guid, (DateTime? SentAt, string? Channel, Guid? SentBy, DateTime? ConfirmedAt, Guid? ConfirmedBy)>();
            if (poIds.Count == 0)
            {
                return map;
            }
            var keys = poIds.Select(id => id.ToString("N")).ToList();
            var rows = await db.IntegrationLog.AsNoTracking()
                .Where(l => (l.OperationCode == SentOperation || l.OperationCode == ConfirmedOperation) && l.IdempotencyKey != null && keys.Contains(l.CorrelationId!) && !l.IsDeleted)
                .Select(l => new { l.OperationCode, l.IdempotencyKey, l.RequestAt, l.CreatedBy }).ToListAsync();
            foreach (var r in rows)
            {
                bool sent = r.OperationCode == SentOperation;
                string prefix = sent ? SentPrefix : ConfirmedPrefix, k = r.IdempotencyKey!;
                if (!k.StartsWith(prefix) || k.Length < prefix.Length + 32 || !Guid.TryParseExact(k.Substring(prefix.Length, 32), "N", out Guid id) || !poIds.Contains(id))
                {
                    continue;
                }
                map.TryGetValue(id, out var cur);
                if (sent && (cur.SentAt == null || r.RequestAt > cur.SentAt))
                {
                    string channel = k.Length > prefix.Length + 33 ? k[(prefix.Length + 33)..].Split(':')[0] : "OTHER";
                    cur = (r.RequestAt, channel, r.CreatedBy, cur.ConfirmedAt, cur.ConfirmedBy);
                }
                else if (!sent && (cur.ConfirmedAt == null || r.RequestAt < cur.ConfirmedAt))
                {
                    cur = (cur.SentAt, cur.Channel, cur.SentBy, r.RequestAt, r.CreatedBy);
                }
                map[id] = cur;
            }
            return map;
        }
    }
}

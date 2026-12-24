using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// KHO-FIX-1.2 (D-220): lô thô quá hạn khi đang nằm trong phiếu sơ chế Nháp (FULL) – job không hủy, Kho không nhập kho được, QA kết luận:
    /// Dùng được → ghi hạn mới + lý do (AuditChange ghi người làm) rồi Kho nhập kho bình thường; Không dùng → bỏ lô khỏi phiếu sơ chế (phiếu hết dòng = Hủy) và hủy tồn đúng một lần.
    /// Không thêm bảng / cột: trạng thái "chờ QA" = lô quá hạn + còn dòng phiếu sơ chế Nháp (tính, không lưu). PROPOSED – BA/PO CONFIRM.
    /// </summary>
    public partial class MaterialLotService
    {
        public const string ExpiryUse = "USE", ExpiryDiscard = "DISCARD";

        /// <summary>Người nhận cảnh báo: Quản lý kho (quyền màn Tình trạng kho) + QA (Hậu kiểm) – theo ma trận quyền, không theo tên nhóm.</summary>
        internal static readonly string[] ExpiryAlertMenus = ["#/scm-wh-status", "#/qc-review"];

        public async Task<IResult<bool>> DecideExpiry(MaterialLotExpiryDecideRequest request)
        {
            string decision = request?.Decision?.Trim().ToUpperInvariant() ?? string.Empty;
            if (request == null || decision is not (ExpiryUse or ExpiryDiscard))
            {
                return Result<bool>.Fail(ConstantHelper.Message.LotExpiryDecisionInvalid);
            }
            DateTime today = _clock.Today;
            if (decision == ExpiryUse && (request.NewExpiryDate == null || request.NewExpiryDate.Value.Date <= today))
            {
                return Result<bool>.Fail(ConstantHelper.Message.LotExpiryNewDateRequired);
            }
            if (string.IsNullOrWhiteSpace(request.Note))
            {
                return Result<bool>.Fail(ConstantHelper.Message.LotExpiryNoteRequired);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                var lot = await db.MaterialLot.FirstOrDefaultAsync(l => l.Id == request.Id && !l.IsDeleted);
                if (lot == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                string lotNo = lot.LotNumber ?? lot.LotNo ?? string.Empty;
                var held = await (from l in db.PrepOrderLine
                                  join p in db.PrepOrder on l.PrepOrderId equals p.Id
                                  where !l.IsDeleted && !p.IsDeleted && p.Status == PrepOrderStatus.Draft && (p.Mode == null || p.Mode == AppDelicare.Model.Option.PrepRulesOptions.Full) && l.LotId == lot.Id
                                  select new { Line = l, Order = p }).ToListAsync();
                if (lot.ExpiryDate == null || lot.ExpiryDate.Value.Date >= today || held.Count == 0)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(string.Format(ConstantHelper.Message.LotExpiryNotWaiting, lotNo));
                }
                string note = request.Note.Trim();
                string oldExpiry = lot.ExpiryDate.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                string message;
                if (decision == ExpiryUse)
                {
                    DateTime newExpiry = request.NewExpiryDate!.Value.Date;
                    string text = newExpiry.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                    lot.ExpiryDate = newExpiry;
                    if (string.Equals(lot.Status, MaterialLotStatus.Expired, StringComparison.OrdinalIgnoreCase))
                    {
                        lot.Status = MaterialLotStatus.Available; // KHO-FIX-1.4: lô bị job cũ chuyển Hết hạn (đã đảo bút toán hủy) – QA cho dùng lại
                    }
                    lot.Note = PurchasingRules.AppendNote(lot.Note, string.Format(ConstantHelper.Message.LotExpiryUsedNote, oldExpiry, text, note));
                    message = string.Format(ConstantHelper.Message.LotExpiryUsed, lotNo, text);
                }
                else
                {
                    string reason = string.Format(ConstantHelper.Message.LotExpiryDiscardNote, oldExpiry, note);
                    // 1) Bỏ dòng của lô khỏi phiếu sơ chế Nháp; phiếu hết dòng → Hủy (không nhập kho được nữa).
                    var orders = held.Select(h => h.Order).DistinctBy(o => o.Id).ToList();
                    foreach (var order in orders)
                    {
                        var lines = await db.PrepOrderLine.Where(l => l.PrepOrderId == order.Id && !l.IsDeleted).ToListAsync();
                        foreach (var line in lines.Where(l => l.LotId == lot.Id))
                        {
                            line.IsDeleted = true;
                        }
                        var rest = lines.Where(l => l.LotId != lot.Id).ToList();
                        if (rest.Count == 0)
                        {
                            order.Status = PrepOrderStatus.Cancelled;
                            order.Note = PurchasingRules.AppendNote(order.Note, "Hủy: " + reason);
                        }
                        else
                        {
                            order.InputQuantity = rest.Sum(l => l.InputQuantity);
                            order.InputAmount = rest.Sum(l => l.InputAmount ?? 0m);
                            PrepOrderService.ResetOutput(order, rest);
                        }
                    }
                    await db.SaveChangesAsync();
                    // 2) Hủy tồn của lô ở các kho của phiếu – đúng một lần (lô chuyển Hết hạn; bấm lại / job chạy lại không còn gì để hủy).
                    var warehouses = orders.Where(o => o.WarehouseId != null).Select(o => o.WarehouseId!.Value).Distinct().ToList();
                    var balances = await db.InventoryBalance.AsNoTracking()
                        .Where(b => !b.IsDeleted && b.MaterialLotId == lot.Id && b.OnHandQuantity > 0 && warehouses.Contains(b.WarehouseId)).ToListAsync();
                    string? number = null;
                    foreach (var b in balances)
                    {
                        number ??= await _documentNumberService.NextAsync(DocumentKind.InventoryTransaction, today);
                        await inventoryLedgerService.PostAsync(new InventoryPostRequest
                        {
                            TransactionType = "WASTE", TransactionNumber = number, TransactionDate = _clock.Now, WarehouseId = b.WarehouseId, StorageLocationId = b.StorageLocationId,
                            IngredientId = b.IngredientId, MaterialLotId = lot.Id, UnitId = b.UnitId, QuantityOut = b.OnHandQuantity, UnitCost = lot.UnitCost,
                            ReferenceType = InventoryReferenceType.LotExpiry, ReferenceId = lot.Id, Reason = reason, Note = $"Hủy tồn lô quá hạn {lotNo} theo kết luận QA",
                        });
                    }
                    lot.Status = MaterialLotStatus.Expired;
                    lot.Note = PurchasingRules.AppendNote(lot.Note, reason);
                    string unit = balances.Count == 0 ? string.Empty
                        : await db.UnitMeasure.AsNoTracking().Where(u => u.Id == balances[0].UnitId).Select(u => u.Name).FirstOrDefaultAsync() ?? string.Empty;
                    // KHO-FIX-1.4: lô đã bị job cũ hủy hết tồn → chỉ bỏ khỏi phiếu sơ chế, không hủy lần 2.
                    message = string.Format(ConstantHelper.Message.LotExpiryDiscarded, lotNo, string.Join(", ", orders.Select(o => o.PrepOrderNumber)),
                        balances.Count == 0 ? ConstantHelper.Message.LotExpiryDiscardNoStock
                            : $"hủy tồn {balances.Sum(b => b.OnHandQuantity).ToString("0.###", CultureInfo.GetCultureInfo("vi-VN"))} {unit}".Trim());
                }
                _unitOfWork.MaterialLotRepository.Update(lot);
                await _unitOfWork.MaterialLotRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, message);
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<bool>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DecideExpiry: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

    }
}

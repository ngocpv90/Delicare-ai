using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-1.4b (D-162 b, e): đo đối chứng tự lên lịch – nguyên liệu Cần sơ chế có ≥ 2 NCC giao trong <c>Waste:AvgDays</c> ngày, hệ thống chọn
    /// <c>Waste:ControlDaysPerWeek</c> ngày / tuần (Thứ 2 – Thứ 7, cố định theo nguyên liệu × tuần) yêu cầu sơ chế riêng từng NCC; ngày đó phiếu ≥ 2 NCC nhập kho
    /// không đối chứng phải ghi lý do. Quét tem lô thô (LOT-TAG-1) để giao sơ chế.
    /// </summary>
    public partial class PrepOrderService
    {
        /// <summary>
        /// Ngày <paramref name="day"/> có phải ngày đo đối chứng của nguyên liệu không: trộn ổn định (xorshift) 6 ngày Thứ 2 – Thứ 7 theo khóa nguyên liệu × tuần,
        /// lấy <paramref name="perWeek"/> ngày đầu. Cùng nguyên liệu, cùng tuần → luôn cùng kết quả (máy chủ nào cũng vậy); các nguyên liệu rải khác ngày.
        /// </summary>
        public static bool IsControlDay(Guid ingredientId, DateTime day, int perWeek)
        {
            if (perWeek <= 0)
            {
                return false;
            }
            int offset = ((int)day.DayOfWeek + 6) % 7; // Thứ 2 = 0 … Chủ nhật = 6
            if (offset == 6)
            {
                return perWeek >= 7;
            }
            if (perWeek >= 6)
            {
                return true;
            }
            long week = day.Date.AddDays(-offset).Ticks / TimeSpan.TicksPerDay;
            ulong x = BitConverter.ToUInt64(ingredientId.ToByteArray(), 0) ^ BitConverter.ToUInt64(ingredientId.ToByteArray(), 8) ^ (ulong)week * 0x9E3779B97F4A7C15UL;
            if (x == 0) x = 0x2545F4914F6CDD1DUL;
            int[] slots = [0, 1, 2, 3, 4, 5];
            for (int i = slots.Length - 1; i > 0; i--)
            {
                x ^= x << 13; x ^= x >> 7; x ^= x << 17;
                int j = (int)(x % (ulong)(i + 1));
                (slots[i], slots[j]) = (slots[j], slots[i]);
            }
            return slots.Take(perWeek).Contains(offset);
        }

        /// <summary>Phiếu có ≥ 2 NCC và hôm nay là ngày đối chứng của nguyên liệu.</summary>
        private bool ControlRequiredFor(PrepOrder order, IEnumerable<PrepOrderLine> lines)
            => order.Status == PrepOrderStatus.Draft && lines.Where(l => l.SupplierId != null).Select(l => l.SupplierId).Distinct().Count() >= 2
                && IsControlDay(order.IngredientId, order.PrepDate.Date, _rules.Waste.ControlDaysPerWeek);

        /// <summary>Nguyên liệu đo đối chứng ngày <paramref name="day"/>: Cần sơ chế (Thô), ≥ 2 NCC trên phiếu nhập đã nhập kho trong N ngày, đúng lịch.</summary>
        private async Task<List<PrepControlModel>> ControlPlanAsync(DateTime day, List<PrepOrderModel> today)
        {
            int perWeek = _rules.Waste.ControlDaysPerWeek;
            if (perWeek <= 0 || !_rules.Prep.Enabled)
            {
                return [];
            }
            var db = _unitOfWork.DbContext;
            DateTime since = day.AddDays(-Math.Max(_rules.Waste.AvgDays, 1)), next = day.AddDays(1);
            var rows = await (from l in db.GoodsReceiptLine.AsNoTracking()
                              join r in db.GoodsReceipt.AsNoTracking() on l.GoodsReceiptId equals r.Id
                              join i in db.Ingredient.AsNoTracking() on l.IngredientId equals i.Id
                              where !l.IsDeleted && !r.IsDeleted && r.Status == GoodsReceiptStatus.Posted && r.ReceiptDate >= since && r.ReceiptDate < next
                                  && l.AcceptedQuantity > 0 && i.RequiresPrep && i.ProcessState == IngredientService.ProcessStates.Raw
                              select new { l.IngredientId, i.Name, r.SupplierId }).Distinct().ToListAsync();
            var picked = rows.GroupBy(x => x.IngredientId).Where(g => g.Select(x => x.SupplierId).Distinct().Count() >= 2 && IsControlDay(g.Key, day, perWeek)).ToList();
            if (picked.Count == 0)
            {
                return [];
            }
            var supIds = picked.SelectMany(g => g.Select(x => x.SupplierId)).Distinct().ToList();
            var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code ?? string.Empty);
            return [.. picked.Select(g =>
            {
                var mine = today.Where(o => o.IngredientId == g.Key).ToList();
                var posted = mine.Where(o => o.Status == PrepOrderStatus.Posted).ToList();
                return new PrepControlModel
                {
                    IngredientId = g.Key, IngredientName = g.First().Name,
                    ListSupplierName = [.. g.Select(x => sups.GetValueOrDefault(x.SupplierId) ?? string.Empty).Distinct().OrderBy(n => n)],
                    Done = posted.Any(o => o.IsControl),
                    SkipReason = posted.Where(o => !o.IsControl && o.ControlNote != null && o.ControlNote.StartsWith(ControlSkipPrefix)).Select(o => o.ControlNote![ControlSkipPrefix.Length..]).FirstOrDefault(),
                    PrepOrderId = mine.FirstOrDefault(o => o.Status == PrepOrderStatus.Draft)?.Id,
                };
            }).OrderBy(c => c.IngredientName)];
        }

        private const string ControlSkipPrefix = "Bỏ đo đối chứng: ";

        /// <summary>
        /// D-162 e: quét tem lô thô → giao sơ chế. Lô phải là nguyên liệu Thô Cần sơ chế đã có mã Đã sơ chế, còn tồn, chưa nằm trong phiếu sơ chế khác.
        /// Thêm vào phiếu Nháp hôm nay cùng nguyên liệu + kho, chưa có thì lập phiếu SC- mới (NCC, lô, đơn giá lấy theo lô).
        /// </summary>
        public async Task<IResult<PrepOrderModel>> ScanLot(PrepOrderScanLotRequest request)
        {
            if (!_rules.Prep.Enabled)
            {
                return Result<PrepOrderModel>.Fail(ConstantHelper.Message.PrepModeOff);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                IResult<PrepOrderModel> Fail(string m)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PrepOrderModel>.Fail(m);
                }
                var lot = await LotCodeRules.FindAsync(db, request.Code);
                if (lot == null)
                {
                    return Fail($"Không tìm thấy lô \"{LotCodeRules.Parse(request.Code) ?? request.Code?.Trim()}\"");
                }
                string lotNo = LotCodeRules.LotNumberOf(lot);
                var ing = await db.Ingredient.AsNoTracking().FirstOrDefaultAsync(i => i.Id == lot.IngredientId);
                if (ing == null || !ing.RequiresPrep || ing.ProcessState != IngredientService.ProcessStates.Raw)
                {
                    return Fail(string.Format(ConstantHelper.Message.PrepScanNotPrep, lotNo, ing?.Name));
                }
                Guid? prepped = await db.Ingredient.AsNoTracking()
                    .Where(i => !i.IsDeleted && i.SourceIngredientId == ing.Id && i.ProcessState == IngredientService.ProcessStates.Prepped).Select(i => (Guid?)i.Id).FirstOrDefaultAsync();
                if (prepped == null)
                {
                    return Fail(string.Format(ConstantHelper.Message.PrepNoPreppedForm, ing.Name));
                }
                var stock = await db.InventoryBalance.AsNoTracking().Where(b => !b.IsDeleted && b.MaterialLotId == lot.Id && b.OnHandQuantity > 0)
                    .GroupBy(b => b.WarehouseId).Select(g => new { WarehouseId = g.Key, Qty = g.Sum(b => b.OnHandQuantity) }).ToListAsync();
                var wh = request.WarehouseId is { } w ? stock.FirstOrDefault(s => s.WarehouseId == w) : stock.OrderByDescending(s => s.Qty).FirstOrDefault();
                if (wh == null)
                {
                    return Fail(string.Format(ConstantHelper.Message.PrepScanNoWarehouse, lotNo));
                }
                DateTime now = _clock.Now, day = now.Date, next = day.AddDays(1);
                var order = await db.PrepOrder.FirstOrDefaultAsync(p => !p.IsDeleted && p.Status == PrepOrderStatus.Draft && p.IngredientId == ing.Id
                    && p.WarehouseId == wh.WarehouseId && p.PrepDate >= day && p.PrepDate < next);
                bool isNew = order == null;
                if (order == null)
                {
                    var unit = await db.Warehouse.AsNoTracking().Where(x => x.Id == wh.WarehouseId).Select(x => x.OrganizationUnitId).FirstOrDefaultAsync();
                    order = new PrepOrder
                    {
                        Id = Guid.NewGuid(), PrepOrderNumber = await _documentNumberService.NextAsync(DocumentKind.PrepOrder, day), PrepDate = day, WarehouseId = wh.WarehouseId,
                        OrganizationUnitId = unit, IngredientId = ing.Id, PreppedIngredientId = prepped, Mode = _rules.Prep.Mode, Status = PrepOrderStatus.Draft,
                        InputQuantity = 0m, InputAmount = 0m,
                    };
                    _unitOfWork.PrepOrderRepository.Add(order);
                }
                var lines = isNew ? [] : await db.PrepOrderLine.Where(l => l.PrepOrderId == order.Id && !l.IsDeleted).OrderBy(l => l.CreatedDate).ToListAsync();
                var (error, _) = await AddLotLineAsync(order, lines, lot.Id, request.InputQuantity, "Quét tem lô ");
                if (!string.IsNullOrEmpty(error))
                {
                    return Fail(error);
                }
                if (!isNew)
                {
                    _unitOfWork.PrepOrderRepository.Update(order);
                }
                await _unitOfWork.PrepOrderRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                var model = (await BuildAsync([order], day)).Single();
                return Result<PrepOrderModel>.Success(model, string.Format(ConstantHelper.Message.PrepScanAdded, lotNo, Fmt(lines.Last().InputQuantity, 3), ing.Name, order.PrepOrderNumber));
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<PrepOrderModel>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ScanLot: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }
    }
}

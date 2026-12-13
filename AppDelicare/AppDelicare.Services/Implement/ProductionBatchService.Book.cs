using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SX-1.3 (D-191 – mockup san-xuat › Sổ sản xuất, màn prod-book): tra cứu theo khoảng ngày sản xuất – Mẻ (lõi đầu → cuối, suất ra, kết quả) ·
    /// Sản lượng (món × ngày: kế hoạch / thực ra / chênh / dư giao kho bảo quản) · Hao hụt suất (MealWasteRecord) · Lệnh SX. Chỉ đọc; thay tab Sản lượng của Mẻ nấu + màn Hao hụt.
    /// </summary>
    public partial class ProductionBatchService
    {
        private const int BookMaxDays = 62;
        private static readonly string[] BookDone = [ProductionBatchStatus.QcPending, ProductionBatchStatus.Passed, ProductionBatchStatus.Failed, ProductionBatchStatus.Packed];

        public async Task<IResult<ProductionBookModel>> GetBook(ProductionBookRequest request)
        {
            try
            {
                DateTime to = (request.To ?? _clock.Today).Date, from = (request.From ?? to.AddDays(-6)).Date;
                if (to < from)
                {
                    return Result<ProductionBookModel>.Fail(ConstantHelper.Message.PlanDaysRangeInvalid);
                }
                if ((to - from).TotalDays >= BookMaxDays)
                {
                    return Result<ProductionBookModel>.Fail(ConstantHelper.Message.BookRangeTooLong);
                }
                return Result<ProductionBookModel>.Success(await BookAsync(from, to, request.ShiftId is { } s && s != Guid.Empty ? s : null), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBook: ", ex.ToString()));
                throw;
            }
        }

        private async Task<ProductionBookModel> BookAsync(DateTime from, DateTime to, Guid? shift)
        {
            var db = _unitOfWork.DbContext;
            DateTime end = to.AddDays(1);
            var model = new ProductionBookModel { From = from, To = to };
            var plans = await db.ProductionPlan.AsNoTracking().Where(p => !p.IsDeleted && p.ProductionDate >= from && p.ProductionDate < end)
                .Select(p => new { p.Id, p.ProductionDate }).ToListAsync();
            var planDate = plans.ToDictionary(p => p.Id, p => p.ProductionDate.Date);
            var planIds = plans.Select(p => p.Id).ToList();
            var orders = await db.ProductionOrder.AsNoTracking().Where(o => !o.IsDeleted && planIds.Contains(o.ProductionPlanId)).ToListAsync();
            var shifts = await db.Shift.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name ?? x.Code);
            model.ListShift = [.. orders.Where(o => o.ShiftId != null).Select(o => o.ShiftId!.Value).Distinct()
                .Select(id => new ProductionBookShiftModel { ShiftId = id, ShiftName = shifts.GetValueOrDefault(id) }).OrderBy(x => x.ShiftName)];
            if (shift != null)
            {
                orders = [.. orders.Where(o => o.ShiftId == shift)];
            }
            var orderById = orders.ToDictionary(o => o.Id);
            var orderIds = orders.Select(o => o.Id).ToList();
            var dishIds = orders.Select(o => o.DishId).Distinct().ToList();
            var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            DateTime DateOf(Guid orderId) => orderById.TryGetValue(orderId, out var o) ? planDate.GetValueOrDefault(o.ProductionPlanId) : default;

            model.ListOrder = [.. orders.Where(o => o.Status != ProductionOrderStatus.Cancelled).Select(o => new ProductionBookOrderModel
            {
                Id = o.Id, ProductionDate = DateOf(o.Id), ProductionOrderNumber = o.ProductionOrderNumber ?? o.ProductionOrderNo, DishName = dishes.GetValueOrDefault(o.DishId),
                ShiftName = o.ShiftId != null ? shifts.GetValueOrDefault(o.ShiftId.Value) : null, PlannedQuantity = o.PlannedQty, ActualQuantity = o.ActualQty,
                Status = o.Status, StatusName = ProductionOrderStatus.Label(o.Status),
            }).OrderByDescending(o => o.ProductionDate).ThenBy(o => o.ProductionOrderNumber)];

            var batches = await db.ProductionBatch.AsNoTracking().Where(b => !b.IsDeleted && orderIds.Contains(b.ProductionOrderId) && b.Status != ProductionBatchStatus.Cancelled).ToListAsync();
            var ids = batches.Select(b => b.Id).ToList();
            var temps = (await db.TemperatureLog.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.ProductionBatchId != null && ids.Contains(t.ProductionBatchId.Value) && t.MeasurementType == ProductionCode.CoreMeasurement)
                    .Select(t => new { Id = t.ProductionBatchId!.Value, t.TemperatureC, t.MeasuredAt, t.CreatedDate, t.CorrectiveAction }).ToListAsync())
                .GroupBy(t => t.Id).ToDictionary(g => g.Key, g => g.OrderBy(t => t.MeasuredAt).ThenBy(t => t.CreatedDate).ToList());
            model.ListBatch = [.. batches.Select(b =>
            {
                var o = orderById[b.ProductionOrderId];
                var t = temps.GetValueOrDefault(b.Id);
                return new ProductionBookBatchModel
                {
                    Id = b.Id, ProductionDate = DateOf(b.ProductionOrderId), BatchNumber = b.BatchNumber ?? b.BatchNo, DishId = b.DishId, DishName = dishes.GetValueOrDefault(b.DishId),
                    ShiftId = o.ShiftId, ShiftName = o.ShiftId != null ? shifts.GetValueOrDefault(o.ShiftId.Value) : null,
                    PlannedQuantity = b.PlannedQuantity ?? b.PlannedQty ?? 0m, ActualQuantity = b.ActualQuantity ?? b.ActualQty,
                    FirstCoreC = t?.First().TemperatureC, LastCoreC = t?.Last().TemperatureC, Corrected = t?.Any(x => !string.IsNullOrWhiteSpace(x.CorrectiveAction)) == true,
                    Status = b.Status, StatusName = ProductionBatchStatus.Label(b.Status),
                };
            }).OrderByDescending(b => b.ProductionDate).ThenBy(b => b.BatchNumber)];

            var declared = await KitchenLeftoverLog.DeclaredAsync(db, ids);
            model.ListOutput = [.. model.ListBatch.GroupBy(b => (b.ProductionDate, b.DishId)).Select(g =>
            {
                var left = g.Select(b => declared.TryGetValue(b.Id, out var d) ? d.Lines : []).SelectMany(l => l).ToList();
                return new ProductionBookOutputModel
                {
                    ProductionDate = g.Key.ProductionDate, DishId = g.Key.DishId, DishName = g.First().DishName, BatchCount = g.Count(),
                    BatchDone = g.Count(b => BookDone.Contains(b.Status)), PlannedQuantity = g.Sum(b => b.PlannedQuantity),
                    ActualQuantity = g.Where(b => BookDone.Contains(b.Status)).Sum(b => b.ActualQuantity ?? 0m),
                    LeftoverCookedKg = left.Where(l => l.Kind == "COOKED").Sum(l => l.Quantity), LeftoverReturnLines = left.Count(l => l.Kind != "COOKED"),
                };
            }).OrderByDescending(x => x.ProductionDate).ThenBy(x => x.DishName)];

            // Hao hụt suất: theo thời điểm ghi trong khoảng ngày (gồm hao hụt khi chia / đóng gói không gắn mẻ); lọc ca theo lệnh / ca của bản ghi.
            var wastes = await db.MealWasteRecord.AsNoTracking().Where(w => !w.IsDeleted && w.OccurredAt >= from && w.OccurredAt < end && (shift == null || w.ShiftId == shift
                    || (w.ProductionOrderId != null && orderIds.Contains(w.ProductionOrderId.Value)))).OrderByDescending(w => w.OccurredAt).ToListAsync();
            var wDish = wastes.Where(w => w.DishId != null && !dishes.ContainsKey(w.DishId.Value)).Select(w => w.DishId!.Value).Distinct().ToList();
            foreach (var d in await db.Dish.AsNoTracking().Where(d => wDish.Contains(d.Id)).Select(d => new { d.Id, d.Name }).ToListAsync())
            {
                dishes[d.Id] = d.Name;
            }
            var wBatch = wastes.Where(w => w.ProductionBatchId != null).Select(w => w.ProductionBatchId!.Value).Distinct().ToList();
            var batchNo = await db.ProductionBatch.AsNoTracking().Where(b => wBatch.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.BatchNumber ?? b.BatchNo);
            var userIds = wastes.Where(w => w.RecordedBy != null).Select(w => w.RecordedBy!.Value).Distinct().ToList();
            var users = await (from u in db.User.AsNoTracking().Where(u => userIds.Contains(u.Id))
                               join p in db.Person.AsNoTracking() on u.PersonId equals p.Id into pp
                               from p in pp.DefaultIfEmpty()
                               select new { u.Id, Name = p != null && p.FullName != null ? p.FullName : u.UserName }).ToDictionaryAsync(x => x.Id, x => x.Name);
            var refs = _services.GetService<IOptions<AppDelicare.Model.Option.ReferenceListsOptions>>()?.Value;
            model.ListWaste = [.. wastes.Select(w => new ProductionBookWasteModel
            {
                Id = w.Id, OccurredAt = w.OccurredAt, WasteType = w.WasteType, WasteTypeName = ReferenceCatalogs.LabelOf(refs, "WasteType", w.WasteType) ?? w.WasteType, DishName = w.DishId != null ? dishes.GetValueOrDefault(w.DishId.Value) : null,
                ProductionBatchId = w.ProductionBatchId, BatchNumber = w.ProductionBatchId != null ? batchNo.GetValueOrDefault(w.ProductionBatchId.Value) : null,
                QuantityMeals = w.QuantityMeals, QuantityKg = w.QuantityKg, Reason = w.Reason, RecordedByName = w.RecordedBy != null ? users.GetValueOrDefault(w.RecordedBy.Value) : null,
            })];
            return model;
        }

        /// <summary>SX-1.3: Xuất Excel Sổ sản xuất – 4 sheet (Mẻ · Sản lượng · Hao hụt suất · Lệnh SX) theo cùng bộ lọc.</summary>
        public async Task<IResult<byte[]>> ExportBook(ProductionBookRequest request)
        {
            try
            {
                var r = await GetBook(request);
                if (r.ResponseCode != 200 || r.Data == null)
                {
                    return Result<byte[]>.Fail(r.ResponseMessage);
                }
                var m = r.Data;
                using var wb = new XLWorkbook();
                static string Core(ProductionBookBatchModel b) => b.FirstCoreC == null ? string.Empty
                    : b.FirstCoreC == b.LastCoreC ? $"{b.LastCoreC:0.#} °C" : $"{b.FirstCoreC:0.#} → {b.LastCoreC:0.#} °C";
                Sheet(wb, "Mẻ", ["Ngày", "Mẻ", "Món", "Ca", "Lõi", "Suất kế hoạch", "Suất ra", "Trạng thái"],
                    m.ListBatch.Select(b => new object?[] { b.ProductionDate, b.BatchNumber, b.DishName, b.ShiftName, Core(b), b.PlannedQuantity, b.ActualQuantity, b.StatusName + (b.Corrected ? " (có khắc phục)" : string.Empty) }));
                Sheet(wb, "Sản lượng", ["Ngày", "Món", "Mẻ xong", "Kế hoạch", "Thực ra", "Chênh", "Thành phẩm dư (kg)", "Dòng nguyên liệu trả"],
                    m.ListOutput.Select(o => new object?[] { o.ProductionDate, o.DishName, $"{o.BatchDone}/{o.BatchCount}", o.PlannedQuantity, o.ActualQuantity, o.ActualQuantity - o.PlannedQuantity, o.LeftoverCookedKg, (decimal)o.LeftoverReturnLines }));
                Sheet(wb, "Hao hụt suất", ["Lúc", "Loại", "Món", "Mẻ", "Số suất", "Số kg", "Lý do", "Người ghi"],
                    m.ListWaste.Select(w => new object?[] { w.OccurredAt, w.WasteTypeName, w.DishName, w.BatchNumber, w.QuantityMeals, w.QuantityKg, w.Reason, w.RecordedByName }));
                Sheet(wb, "Lệnh SX", ["Ngày", "Lệnh", "Món", "Ca", "Suất", "Thực ra", "Trạng thái"],
                    m.ListOrder.Select(o => new object?[] { o.ProductionDate, o.ProductionOrderNumber, o.DishName, o.ShiftName, o.PlannedQuantity, o.ActualQuantity, o.StatusName }));
                using var ms = new MemoryStream();
                wb.SaveAs(ms);
                return Result<byte[]>.Success(ms.ToArray(), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ExportBook: ", ex.ToString()));
                throw;
            }
        }

        private static void Sheet(XLWorkbook wb, string name, string[] head, IEnumerable<object?[]> rows)
        {
            var ws = wb.AddWorksheet(name);
            for (int c = 0; c < head.Length; c++)
            {
                ws.Cell(1, c + 1).Value = head[c];
            }
            ws.Row(1).Style.Font.Bold = true;
            int r = 2;
            foreach (var row in rows)
            {
                for (int c = 0; c < row.Length; c++)
                {
                    var cell = ws.Cell(r, c + 1);
                    switch (row[c])
                    {
                        case DateTime d: cell.Value = d; cell.Style.DateFormat.Format = d.TimeOfDay == TimeSpan.Zero ? "dd/MM/yyyy" : "dd/MM/yyyy HH:mm"; break;
                        case decimal n: cell.Value = n; break;
                        case string s: cell.Value = s; break;
                        default: break;
                    }
                }
                r++;
            }
            ws.Columns().AdjustToContents(1, 300);
        }
    }
}

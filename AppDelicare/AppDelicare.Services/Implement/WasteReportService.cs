using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-1.5 (D-161 i – mockup M6): Điều hành › Hao hụt &amp; nhà cung cấp – chỉ đọc. Nguồn: phiếu sơ chế đã nhập kho / đã ghi số (PrepOrder + dòng theo NCC – SCB-1.4)
    /// và khâu giao A → B (GoodsReceiptLine: số trên phiếu giao NCC so với số nhận – SCB-1.3). Rã đông / hủy kho bảo quản có ở SCB-2 / SCB-3 → bổ sung sau.
    /// Hao hụt luôn bình quân theo khối lượng: (Σ trước − Σ sau) ÷ Σ trước. Giá thực sau sơ chế = Σ tiền mua ÷ Σ kg sau (R13).
    /// </summary>
    public partial class WasteReportService(IUnitOfWork unitOfWork, IClock clock, IOptions<BusinessRulesOptions> rules, IMemoryCache cache) : IWasteReportService
    {
        private const int ChartMonths = 6;
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IClock _clock = clock;
        private readonly BusinessRulesOptions _rules = rules.Value;

        private sealed record PrepRow(Guid Id, string? Number, DateTime Date, Guid IngredientId, decimal In, decimal Out, decimal Amount, bool IsControl = false);
        private sealed record PrepLineRow(Guid OrderId, DateTime Date, Guid IngredientId, Guid? SupplierId, decimal In, decimal? Out, decimal? Amount);

        public async Task<IResult<WasteDashboardModel>> GetDashboard(DateTime? month, Guid? ingredientId)
        {
            try
            {
                var model = await BuildAsync(month, ingredientId);
                await StagesAsync(model);
                return Result<WasteDashboardModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDashboard: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<FileContentModel>> Export(DateTime? month, Guid? ingredientId, string? tab = null)
        {
            try
            {
                var m = await BuildAsync(month, ingredientId);
                var ov = (await GetOverview(m.Month)).Data!;
                var sup = await SuppliersAsync(m.Month);
                var orders = await PostedAsync(m.Month, m.Month.AddMonths(1), null);
                var names = await IngredientNamesAsync(orders.Select(o => o.IngredientId));
                using var wb = new XLWorkbook();
                var ws = wb.AddWorksheet("Tong hop");
                ws.Cell(1, 1).Value = $"Hao hụt & nhà cung cấp – tháng {m.Month:MM/yyyy} (đến {m.ToDate:dd/MM/yyyy})";
                ws.Cell(1, 1).Style.Font.Bold = true;
                (string, object?)[] kpi =
                [
                    ("Hao hụt sơ chế TB (%)", m.PrepWastePercent), ("Tháng trước (%)", m.PrevPrepWastePercent), ("Tiền hao hụt sơ chế (đ)", m.PrepWasteAmount),
                    ("Tiền giao thiếu so phiếu giao NCC (đ)", m.DeliveryShortAmount), ("Tỷ lệ giao thiếu (%)", m.DeliveryShortPercent), ("Số phiếu sơ chế", m.PrepOrderCount),
                    ("Phiếu sơ chế thiếu số cân", m.MissingWeighCount),
                ];
                for (int i = 0; i < kpi.Length; i++)
                {
                    ws.Cell(3 + i, 1).Value = kpi[i].Item1;
                    ws.Cell(3 + i, 2).Value = kpi[i].Item2 is decimal d ? Math.Round(d, 2) : kpi[i].Item2 is int n ? n : (XLCellValue)"–";
                }
                ws.Columns().AdjustToContents();


                Sheet(wb, "So NCC", ["Nguyên liệu", "Nhà cung cấp", "Kg trước", "Kg sau", "Giá mua (đ)", "Hao hụt (%)", "Giá thực sau sơ chế (đ)", "Số phiếu", "Ghi chú"],
                    m.ListSupplier.Select(r => new object?[] { r.IngredientName, r.SupplierName, r.InputQuantity, r.OutputQuantity, r.PurchasePrice, Rd(r.WastePercent), r.RealPrice, r.SampleCount,
                        string.Join(" · ", new[] { r.IsPreppedPurchase ? "Mua sơ chế sẵn" : null, r.IsBest ? "Rẻ nhất sau sơ chế" : null, r.FewSamples ? "Ít mẫu" : null }.Where(x => x != null)) }));
                Sheet(wb, "Canh bao", ["Khâu", "Ngày", "Nguyên liệu", "Nhà cung cấp", "Chứng từ", "Giá trị (%)", "Dải từ (%)", "Dải đến (%)", "Căn cứ", "Chi tiết"],
                    m.ListAlert.Select(a => new object?[] { a.StageName, a.Date.ToString("dd/MM/yyyy"), a.IngredientName, a.SupplierName, a.DocumentNumber, Rd(a.Value), Rd(a.BandLow), Rd(a.BandHigh), a.Basis, a.Detail }));
                Sheet(wb, "Phieu so che", ["Số phiếu", "Ngày", "Nguyên liệu", "Kg trước", "Kg sau", "Hao hụt (%)", "Tiền mua (đ)", "Tiền hao hụt (đ)"],
                    orders.OrderBy(o => o.Date).Select(o => new object?[] { o.Number, o.Date.ToString("dd/MM/yyyy"), names.GetValueOrDefault(o.IngredientId), o.In, o.Out, Rd(Pct(o.In, o.Out)),
                        o.Amount, Math.Round(o.Amount * (o.In - o.Out) / o.In, 0) }));
                // SCB-4.3: định mức vs thực xuất (cả tháng) + kiểm kê & hủy hàng.
                var issue = await BuildIssueVarianceAsync(m.Month, m.ToDate.AddDays(1));
                Sheet(wb, "Dinh muc vs thuc xuat", ["Nguyên liệu", "Đơn vị", "Định mức", "Thực xuất", "Thành phẩm dư quy đổi (đã trừ)", "Chênh", "Chênh (%)", "Số mẻ", "Ghi chú"],
                    issue.ListIngredient.Select(r => new object?[] { r.IngredientName, r.UnitName, r.RequiredQuantity, r.ActualQuantity, r.LeftoverQuantity, r.VarianceQuantity, r.VariancePercent, r.BatchCount,
                        r.UnitMismatch ? "Đơn vị công thức khác đơn vị kho – không tính chênh" : null }));
                Sheet(wb, "Theo mon", ["Món", "Nguyên liệu", "Đơn vị", "Định mức", "Thực xuất", "Chênh", "Chênh (%)", "Số mẻ"],
                    issue.ListDish.Select(r => new object?[] { r.DishName, r.IngredientName, r.UnitName, r.RequiredQuantity, r.ActualQuantity, r.VarianceQuantity, r.VariancePercent, r.BatchCount }));
                var loss = await BuildStockLossAsync(m.Month);
                string? first = tab switch { "ov" => "Khau", "sup" => "NCC", "ing" => "So NCC", "iv" => "Dinh muc vs thuc xuat", "loss" => "Kiem ke theo kho", _ => null };
                Sheet(wb, "Kiem ke theo kho", ["Kho", "Chênh lệch (đ)", "Số phiếu"], loss.ListWarehouse.Select(r => new object?[] { r.Name, r.Value, r.Count }));
                Sheet(wb, "Kiem ke theo nhom", ["Nhóm hàng", "Chênh lệch (đ)", "Số dòng"], loss.ListCategory.Select(r => new object?[] { r.Name, r.Value, r.Count }));
                Sheet(wb, "Kiem ke mat hang", ["Kho", "Nhóm hàng", "Mặt hàng", "Đơn vị", "Chênh SL", "Chênh lệch (đ)"], loss.ListTopItem.Select(r => new object?[] { r.WarehouseName, r.Group, r.Name, r.UnitName, r.Quantity, r.Value }));
                Sheet(wb, "Huy hang", ["Kho", "Mặt hàng", "Đơn vị", "Số lượng", "Giá trị (đ)", "Số lần"], loss.ListDisposal.Select(r => new object?[] { r.Group, r.Name, r.UnitName, r.Quantity, r.Value, r.Count }));
                // HHN-1 (D-203 ⑤): sheet Khâu + NCC (cuối file – giữ thứ tự sheet cũ; tab đang xem đưa sheet của tab lên đầu).
                Sheet(wb, "Khau", ["Khâu", "Đo", "Tiền hao hụt (đ)", "Tỷ lệ (%)", "Chuẩn (%)", "Tháng trước (đ)", "Trạng thái", "Lý do"],
                    ov.ListStage.Select(s => new object?[] { s.Name, s.Description, s.Amount, Rd(s.Percent), Rd(s.TargetPercent), s.PrevAmount, StatusVi(s.Status), s.Reason })
                        .Append(new object?[] { "Tổng", $"{Rd(ov.PercentOfPurchase)?.ToString() ?? "–"} % giá trị nhập ({ov.PurchaseValue:N0} đ)", ov.TotalAmount, null, null, ov.PrevTotalAmount, StatusVi(ov.Status), null }));
                Sheet(wb, "NCC", ["Nhà cung cấp", "Nhóm hàng", "Hao hụt sơ chế (%)", "Chuẩn (%)", "Giao thiếu (%)", "Tiền giao thiếu (đ)", "Sự cố chưa xong", "Giao đúng hạn (%)", "Số phiếu nhập", "Tiền mất thêm (đ)", "Đánh giá", "Lý do"],
                    sup.ListSupplier.Select(s => new object?[] { s.SupplierName, s.GroupName, Rd(s.PrepWastePercent), Rd(s.PrepTargetPercent), Rd(s.ShortPercent), s.ShortAmount, s.OpenIssueCount,
                        Rd(s.OnTimePct), s.ReceiptCount, s.LostAmount, s.Rating == Bad ? "Cần xem lại" : s.Rating == Warn ? "Theo dõi" : "Tốt", s.Reason }));
                if (first != null && wb.TryGetWorksheet(first, out var fw))
                {
                    fw.Position = 1;
                    fw.SetTabActive();
                    foreach (var other in wb.Worksheets.Where(x => x != fw)) other.SetTabActive(false);
                }
                using var ms = new MemoryStream();
                wb.SaveAs(ms);
                return Result<FileContentModel>.Success(new FileContentModel
                {
                    Content = ms.ToArray(), ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", FileName = $"Hao_hut_NCC_{m.Month:yyyy_MM}.xlsx",
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Export: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>SCB-4.2: cảnh báo ngoài dải của 1 ngày (job WasteAlertDaily gửi bot hằng sáng cho ngày hôm trước).</summary>
        public async Task<List<WasteAlertModel>> AlertsOnAsync(DateTime day)
            => [.. (await BuildAsync(day.Date, null)).ListAlert.Where(a => a.Date == day.Date)];

        public async Task<IResult<IssueVarianceModel>> GetIssueVariance(DateTime? fromDate, DateTime? toDate, DateTime? month = null)
        {
            try
            {
                // HHN-1 (D-203 b, f): kỳ chung theo tháng; khoảng ngày (≤ 31) vẫn dùng được khi gửi từ / đến.
                if (month is { } mo && fromDate == null && toDate == null)
                {
                    DateTime m0 = MonthOf(mo), today = _clock.Now.Date;
                    fromDate = m0;
                    toDate = m0.AddMonths(1).AddDays(-1) < today ? m0.AddMonths(1).AddDays(-1) : today;
                    if (fromDate > toDate) toDate = fromDate;
                }
                var (from, to) = IssueRange(fromDate, toDate);
                return Result<IssueVarianceModel>.Success(await BuildIssueVarianceAsync(from, to), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetIssueVariance: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<StockLossModel>> GetStockLoss(DateTime? month)
        {
            try
            {
                DateTime m = month ?? _clock.Now.Date;
                return Result<StockLossModel>.Success(await BuildStockLossAsync(new DateTime(m.Year, m.Month, 1)), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetStockLoss: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Kỳ định mức vs thực xuất: mặc định 7 ngày tới hôm nay, tối đa 31 ngày (mỗi mẻ tính định mức riêng). <c>to</c> loại trừ.</summary>
        private (DateTime From, DateTime To) IssueRange(DateTime? fromDate, DateTime? toDate)
        {
            DateTime to = (toDate ?? _clock.Now).Date.AddDays(1);
            DateTime from = (fromDate ?? to.AddDays(-7)).Date;
            if (from >= to) from = to.AddDays(-1);
            if ((to - from).TotalDays > 31) from = to.AddDays(-31);
            return (from, to);
        }

        /// <summary>
        /// SCB-4.3: định mức = công thức (ảnh chụp lúc phát hành lệnh) × suất kế hoạch của mẻ, gồm % hao hụt công thức (ProductionRules.MaterialsAsync);
        /// thực = phiếu xuất đã ghi sổ của mẻ + cấp từ kho bảo quản (KitchenSupply) − trả lại kho bảo quản (KitchenReturn) − thành phẩm dư quy đổi.
        /// Thành phẩm dư (KitchenLeftover, mã Đã nấu trỏ mã gốc RAW) quy về nguyên liệu của dòng công thức cùng mã gốc = kg chín ÷ hệ số chín
        /// (KitchenYieldRules – cùng quy tắc giá vốn thành phẩm dư và phần "cấp cho mẻ" trừ vào số Kho xuất). PROPOSED – BA/PO CONFIRM (anh đồng ý hướng 10/12/2026).
        /// Đơn vị công thức khác đơn vị kho → không tính chênh (UnitMismatch).
        /// </summary>
        private async Task<IssueVarianceModel> BuildIssueVarianceAsync(DateTime from, DateTime to)
        {
            var db = _unitOfWork.DbContext;
            var orders = await db.ProductionOrder.AsNoTracking()
                .Where(o => !o.IsDeleted && o.Status != ProductionOrderStatus.Cancelled && o.PlannedStartDate >= from && o.PlannedStartDate < to).ToListAsync();
            var orderMap = orders.ToDictionary(o => o.Id);
            var orderIds = orderMap.Keys.ToList();
            var batches = await db.ProductionBatch.AsNoTracking()
                .Where(b => !b.IsDeleted && orderIds.Contains(b.ProductionOrderId) && b.Status != ProductionBatchStatus.Cancelled).ToListAsync();
            var batchIds = batches.Select(b => b.Id).ToList();
            var kitchen = (await db.InventoryTransaction.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.ReferenceId != null && batchIds.Contains(t.ReferenceId.Value)
                        && (t.ReferenceType == InventoryReferenceType.KitchenSupply || t.ReferenceType == InventoryReferenceType.KitchenReturn))
                    .Select(t => new { BatchId = t.ReferenceId!.Value, t.IngredientId, Net = t.QuantityOut - t.QuantityIn }).ToListAsync())
                .GroupBy(t => (t.BatchId, t.IngredientId)).ToDictionary(g => g.Key, g => g.Sum(t => t.Net));
            // SCB-4.3: thành phẩm dư theo mẻ, gom theo mã gốc RAW của mã Đã nấu.
            var leftoverTx = await (from t in db.InventoryTransaction.AsNoTracking()
                                    join c in db.Ingredient.AsNoTracking() on t.IngredientId equals c.Id
                                    where !t.IsDeleted && t.ReferenceType == InventoryReferenceType.KitchenLeftover && t.ReferenceId != null && batchIds.Contains(t.ReferenceId.Value)
                                    select new { BatchId = t.ReferenceId!.Value, Root = c.SourceIngredientId ?? c.Id, Qty = t.QuantityIn - t.QuantityOut }).ToListAsync();
            var leftover = leftoverTx.GroupBy(t => (t.BatchId, t.Root)).ToDictionary(g => g.Key, g => g.Sum(t => t.Qty));
            var rows = new List<(Guid Ing, Guid Dish, Guid RecipeUnit, decimal Req, decimal Act, Guid Batch, decimal Left)>();
            // PERF-WASTE-1: nạp nguyên liệu mọi mẻ một lượt (trước đây ~10 câu truy vấn / mẻ → tháng 549 mẻ mất ~3 giây).
            var matsOf = await ProductionRules.MaterialsManyAsync(db, [.. batches.Select(b => (orderMap[b.ProductionOrderId], b))], _rules);
            var batchMats = batches.Select(b => (Batch: b, Order: orderMap[b.ProductionOrderId], Mats: matsOf.GetValueOrDefault(b.Id) ?? [])).ToList();
            // Mã gốc RAW + hệ số chín của nguyên liệu dòng công thức (chỉ khi mẻ có thành phẩm dư).
            var matIds = batchMats.Where(x => leftover.Keys.Any(k => k.BatchId == x.Batch.Id)).SelectMany(x => x.Mats.Select(m => m.IngredientId)).Distinct().ToList();
            var rootOf = await db.Ingredient.AsNoTracking().Where(i => matIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.SourceIngredientId ?? i.Id);
            var ratios = await KitchenYieldRules.RatiosAsync(db, matIds, _clock.Now, _rules.Waste.AvgDays, _rules.KitchenStore.DefaultYieldRatio);
            foreach (var (b, order, mats) in batchMats)
            {
                var used = new HashSet<Guid>();
                foreach (var m in mats)
                {
                    decimal left = 0m;
                    if (rootOf.TryGetValue(m.IngredientId, out var root) && used.Add(root) && leftover.TryGetValue((b.Id, root), out var cooked) && cooked != 0)
                    {
                        decimal ratio = ratios.GetValueOrDefault(m.IngredientId, 1m);
                        left = ratio > 0 ? cooked / ratio : 0m;
                    }
                    rows.Add((m.IngredientId, order.DishId, m.RecipeUnitId, m.RequiredQuantity, m.IssuedQuantity + kitchen.GetValueOrDefault((b.Id, m.IngredientId)) - left, b.Id, left));
                }
                foreach (var k in kitchen.Where(k => k.Key.BatchId == b.Id && mats.All(m => m.IngredientId != k.Key.IngredientId)))
                {
                    rows.Add((k.Key.IngredientId, order.DishId, Guid.Empty, 0m, k.Value, b.Id, 0m));
                }
            }
            var ingIds = rows.Select(r => r.Ing).Distinct().ToList();
            var dishIds = rows.Select(r => r.Dish).Distinct().ToList();
            var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).Select(i => new { i.Id, i.Name, i.BaseUnitId }).ToDictionaryAsync(i => i.Id);
            var dishes = await db.Dish.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Name);
            var unitNames = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
            bool Mismatch((Guid Ing, Guid Dish, Guid RecipeUnit, decimal Req, decimal Act, Guid Batch, decimal Left) r)
                => r.RecipeUnit != Guid.Empty && ings.GetValueOrDefault(r.Ing)?.BaseUnitId is { } bu && bu != r.RecipeUnit;
            IssueVarianceRowModel Row(IEnumerable<(Guid Ing, Guid Dish, Guid RecipeUnit, decimal Req, decimal Act, Guid Batch, decimal Left)> g, Guid ing, Guid? dish)
            {
                var list = g.ToList();
                bool mismatch = list.Any(Mismatch);
                decimal req = list.Sum(r => r.Req), act = list.Sum(r => r.Act);
                Guid? baseUnit = ings.GetValueOrDefault(ing)?.BaseUnitId;
                return new IssueVarianceRowModel
                {
                    IngredientId = ing, IngredientName = ings.GetValueOrDefault(ing)?.Name, DishId = dish, DishName = dish is { } d ? dishes.GetValueOrDefault(d) : null,
                    UnitName = baseUnit is { } u ? unitNames.GetValueOrDefault(u) : null, RequiredQuantity = Math.Round(req, 3), ActualQuantity = Math.Round(act, 3), LeftoverQuantity = Math.Round(list.Sum(r => r.Left), 3),
                    VarianceQuantity = mismatch ? null : Math.Round(act - req, 3), VariancePercent = mismatch || req <= 0 ? null : Math.Round((act - req) / req * 100m, 2),
                    UnitMismatch = mismatch, BatchCount = list.Select(r => r.Batch).Distinct().Count(),
                };
            }
            var result = new IssueVarianceModel
            {
                FromDate = from, ToDate = to.AddDays(-1), BatchCount = batches.Count,
                NoRecipeDishCount = batchMats.GroupBy(x => x.Order.DishId).Count(g => g.All(x => x.Mats.Count == 0)),
                ListIngredient = [.. rows.GroupBy(r => r.Ing).Select(g => Row(g, g.Key, null)).OrderByDescending(r => Math.Abs(r.VariancePercent ?? 0m)).ThenBy(r => r.IngredientName)],
                ListDish = [.. rows.GroupBy(r => (r.Dish, r.Ing)).Select(g => Row(g, g.Key.Ing, g.Key.Dish)).OrderBy(r => r.DishName).ThenByDescending(r => Math.Abs(r.VariancePercent ?? 0m))],
            };
            // HHN-1 (D-203 f): tiền chênh = chênh × giá vốn bình quân đã xuất trong kỳ.
            var cost = await AvgIssueCostAsync(ingIds, from, to);
            foreach (var r in result.ListIngredient.Concat(result.ListDish))
            {
                r.VarianceValue = r.VarianceQuantity is { } vq && cost.TryGetValue(r.IngredientId, out var c) ? Math.Round(vq * c, 0) : null;
            }
            result.OverValue = result.ListIngredient.Where(r => r.VarianceValue > 0).Sum(r => r.VarianceValue!.Value);
            return result;
        }

        /// <summary>SCB-4.3: chênh lệch kiểm kê đã ghi sổ (VarianceValue – âm = thiếu) theo kho / nhóm hàng / mặt hàng + hủy hàng (bút toán WASTE, giá vốn) trong tháng.</summary>
        private async Task<StockLossModel> BuildStockLossAsync(DateTime month)
        {
            var db = _unitOfWork.DbContext;
            DateTime to = month.AddMonths(1);
            var lines = await (from l in db.StockCountLine.AsNoTracking()
                               join c in db.StockCount.AsNoTracking() on l.StockCountId equals c.Id
                               where !l.IsDeleted && !c.IsDeleted && c.Status == StockCountStatus.Posted && c.CountDate >= month && c.CountDate < to && l.VarianceQuantity != 0
                               select new { CountId = c.Id, c.WarehouseId, l.IngredientId, l.UnitId, l.VarianceQuantity, Value = l.VarianceValue ?? 0m }).ToListAsync();
            var waste = await db.InventoryTransaction.AsNoTracking()
                .Where(t => !t.IsDeleted && t.TransactionType == StockDisposalStatus.WasteType && t.TransactionDate >= month && t.TransactionDate < to)
                .Select(t => new { t.WarehouseId, t.IngredientId, t.UnitId, t.ReferenceType, Qty = t.QuantityOut - t.QuantityIn, t.UnitCost }).ToListAsync();
            var ingIds = lines.Select(l => l.IngredientId).Concat(waste.Select(w => w.IngredientId)).Distinct().ToList();
            var whIds = lines.Select(l => l.WarehouseId).Concat(waste.Select(w => w.WarehouseId)).Distinct().ToList();
            var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).Select(i => new { i.Id, i.Name, Cat = i.IngredientCategoryId ?? i.CategoryId }).ToDictionaryAsync(i => i.Id);
            var catIds = ings.Values.Where(i => i.Cat != null).Select(i => i.Cat!.Value).Distinct().ToList();
            var cats = await db.IngredientCategory.AsNoTracking().Where(c => catIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
            var whs = await db.Warehouse.AsNoTracking().Where(w => whIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name);
            var units = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
            string CatOf(Guid ing) => ings.GetValueOrDefault(ing)?.Cat is { } c ? cats.GetValueOrDefault(c) ?? "Chưa phân nhóm" : "Chưa phân nhóm";
            var model = new StockLossModel
            {
                Month = month, CountVarianceValue = Math.Round(lines.Sum(l => l.Value), 0), CountShortValue = Math.Round(lines.Where(l => l.Value < 0).Sum(l => l.Value), 0),
                DisposalValue = Math.Round(waste.Sum(w => w.Qty * (w.UnitCost ?? 0m)), 0), StockCountCount = lines.Select(l => l.CountId).Distinct().Count(),
                ListWarehouse = [.. lines.GroupBy(l => l.WarehouseId).Select(g => new StockLossRowModel
                {
                    Name = whs.GetValueOrDefault(g.Key), Value = Math.Round(g.Sum(l => l.Value), 0), Count = g.Select(l => l.CountId).Distinct().Count(),
                }).OrderBy(r => r.Value)],
                ListCategory = [.. lines.GroupBy(l => CatOf(l.IngredientId)).Select(g => new StockLossRowModel
                {
                    Name = g.Key, Value = Math.Round(g.Sum(l => l.Value), 0), Count = g.Count(),
                }).OrderBy(r => r.Value)],
                // HHN-1 (D-203 g): theo kho × mặt hàng (lọc kho), tối đa 200 dòng chênh nhiều nhất.
                ListTopItem = [.. lines.GroupBy(l => (l.WarehouseId, l.IngredientId, l.UnitId)).Select(g => new StockLossRowModel
                {
                    Group = CatOf(g.Key.IngredientId), Name = ings.GetValueOrDefault(g.Key.IngredientId)?.Name, UnitName = units.GetValueOrDefault(g.Key.UnitId),
                    Quantity = Math.Round(g.Sum(l => l.VarianceQuantity), 3), Value = Math.Round(g.Sum(l => l.Value), 0), Count = g.Count(), WarehouseName = whs.GetValueOrDefault(g.Key.WarehouseId),
                }).OrderBy(r => r.Value).Take(200)],
                ListDisposal = [.. waste.GroupBy(w => (w.WarehouseId, w.IngredientId, w.UnitId)).Select(g => new StockLossRowModel
                {
                    Group = whs.GetValueOrDefault(g.Key.WarehouseId), Name = ings.GetValueOrDefault(g.Key.IngredientId)?.Name, UnitName = units.GetValueOrDefault(g.Key.UnitId),
                    Quantity = Math.Round(g.Sum(w => w.Qty), 3), Value = Math.Round(g.Sum(w => w.Qty * (w.UnitCost ?? 0m)), 0), Count = g.Count(), WarehouseName = whs.GetValueOrDefault(g.Key.WarehouseId),
                }).OrderByDescending(r => r.Value)],
            };
            return model;
        }

        private static decimal? Rd(decimal? v) => v == null ? null : Math.Round(v.Value, 2);

        private static string StatusVi(string? s) => s switch { Bad => "Vượt chuẩn", Warn => "Cần chú ý", Ok => "Đạt", _ => "Chưa có số liệu" };

        private static void Sheet(XLWorkbook wb, string name, string[] head, IEnumerable<object?[]> rows)
        {
            var ws = wb.AddWorksheet(name);
            for (int c = 0; c < head.Length; c++)
            {
                ws.Cell(1, c + 1).Value = head[c];
                ws.Cell(1, c + 1).Style.Font.Bold = true;
                ws.Cell(1, c + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#EFF5E5");
            }
            int r = 2;
            foreach (var row in rows)
            {
                for (int c = 0; c < row.Length; c++)
                {
                    ws.Cell(r, c + 1).Value = row[c] switch
                    {
                        null => Blank.Value,
                        decimal d => d,
                        int i => i,
                        _ => row[c]!.ToString(),
                    };
                }
                r++;
            }
            ws.Columns().AdjustToContents();
        }

        public static decimal? Pct(decimal input, decimal output) => input > 0 ? (input - output) / input * 100m : null;

        private async Task<WasteDashboardModel> BuildAsync(DateTime? month, Guid? ingredientId)
        {
            var db = _unitOfWork.DbContext;
            DateTime today = _clock.Now.Date;
            DateTime from = new((month ?? today).Year, (month ?? today).Month, 1), to = from.AddMonths(1);
            DateTime chartFrom = from.AddMonths(1 - ChartMonths);
            decimal delta = _rules.Waste.AlertDeltaPct;
            var model = new WasteDashboardModel { Month = from, ToDate = to.AddDays(-1) < today ? to.AddDays(-1) : today, AlertDeltaPct = delta, PrepMode = _rules.Prep.Mode };

            // Phiếu đã nhập kho / ghi số từ (đầu biểu đồ − 30 ngày) để tính TB trước mỗi phiếu.
            var orders = await PostedAsync(chartFrom.AddDays(-Math.Max(_rules.Waste.AvgDays, 1)), to, null);
            var inMonth = orders.Where(o => o.Date >= from && o.Date < to).ToList();
            var prev = orders.Where(o => o.Date >= from.AddMonths(-1) && o.Date < from).ToList();
            model.PrepOrderCount = inMonth.Count;
            model.PrepWastePercent = Weighted(inMonth);
            model.PrevPrepWastePercent = Weighted(prev);
            model.PrepWasteAmount = Math.Round(inMonth.Sum(o => o.Amount * (o.In - o.Out) / o.In), 0);
            model.MissingWeighCount = await db.PrepOrder.AsNoTracking().CountAsync(p => !p.IsDeleted && p.Status == PrepOrderStatus.Draft && p.PrepDate < today);

            var orderIds = orders.Select(o => o.Id).ToList();
            var lines = (await db.PrepOrderLine.AsNoTracking().Where(l => !l.IsDeleted && orderIds.Contains(l.PrepOrderId))
                    .Select(l => new { l.PrepOrderId, l.SupplierId, l.InputQuantity, l.OutputQuantity, l.InputAmount }).ToListAsync())
                .Join(orders, l => l.PrepOrderId, o => o.Id, (l, o) => new PrepLineRow(o.Id, o.Date, o.IngredientId, l.SupplierId, l.InputQuantity, l.OutputQuantity, l.InputAmount)).ToList();
            // D-162 c: so NCC (biểu đồ theo NCC, bảng giá thực) chỉ trên phiếu 1 NCC hoặc đo đối chứng – phiếu gộp chia theo khối lượng làm mọi NCC cùng một %,
            // vẫn tính vào hao hụt tổng nguyên liệu (thẻ, TB chung) nhưng không vào so NCC.
            var controlIds = orders.Where(o => o.IsControl).Select(o => o.Id).ToHashSet();
            var unmixed = lines.GroupBy(l => l.OrderId).Where(g => controlIds.Contains(g.Key) || g.Select(l => l.SupplierId).Distinct().Count() <= 1).Select(g => g.Key).ToHashSet();
            var compare = lines.Where(l => unmixed.Contains(l.OrderId)).ToList();
            model.MixedOrderCount = inMonth.Count(o => !unmixed.Contains(o.Id));
            // D-162 f: mua thẳng mã Đã sơ chế (phiếu nhập trong tháng) – hao hụt sơ chế 0, giá thực = giá mua, so cùng bảng với mã gốc.
            var direct = await (from l in db.GoodsReceiptLine.AsNoTracking()
                                join r in db.GoodsReceipt.AsNoTracking() on l.GoodsReceiptId equals r.Id
                                join i in db.Ingredient.AsNoTracking() on l.IngredientId equals i.Id
                                where !l.IsDeleted && !r.IsDeleted && r.Status == GoodsReceiptStatus.Posted && r.ReceiptDate >= @from && r.ReceiptDate < to
                                    && l.AcceptedQuantity > 0 && i.ProcessState == IngredientService.ProcessStates.Prepped && i.SourceIngredientId != null
                                select new { r.Id, r.SupplierId, Source = i.SourceIngredientId!.Value, l.AcceptedQuantity, l.UnitCost }).ToListAsync();
            var supIds = lines.Where(l => l.SupplierId != null).Select(l => l.SupplierId!.Value).Concat(direct.Select(d => d.SupplierId)).Distinct().ToList();
            var supNames = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code);
            var chartIngs = orders.Where(o => o.Date >= chartFrom).GroupBy(o => o.IngredientId).OrderByDescending(g => g.Count()).Select(g => g.Key).ToList();
            var names = await IngredientNamesAsync(orders.Select(o => o.IngredientId).Concat(direct.Select(d => d.Source)));
            var unitIngs = chartIngs.Concat(lines.Select(l => l.IngredientId)).Concat(direct.Select(d => d.Source)).Distinct().ToList();
            var units = await (from i in db.Ingredient.AsNoTracking()
                               join u in db.UnitMeasure.AsNoTracking() on i.BaseUnitId equals u.Id
                               where unitIngs.Contains(i.Id)
                               select new { i.Id, u.Name }).ToDictionaryAsync(x => x.Id, x => x.Name);
            model.ListIngredient = [.. chartIngs.Select(id => new IdNameModel { Id = id, Name = names.GetValueOrDefault(id) }).OrderBy(x => x.Name)];

            // Biểu đồ: nguyên liệu chọn (mặc định nhiều phiếu nhất) × NCC × 6 tháng + TB chung.
            Guid? ing = ingredientId != null && chartIngs.Contains(ingredientId.Value) ? ingredientId : chartIngs.Cast<Guid?>().FirstOrDefault();
            model.IngredientId = ing;
            model.IngredientName = ing is { } gi ? names.GetValueOrDefault(gi) : null;
            var months = Enumerable.Range(0, ChartMonths).Select(i => chartFrom.AddMonths(i)).ToList();
            model.ListMonth = [.. months.Select(x => "T" + x.Month)];
            if (ing != null)
            {
                var ingLines = compare.Where(l => l.IngredientId == ing && l.Date >= chartFrom && l.Out != null).ToList();
                model.ListSeries = [.. ingLines.GroupBy(l => l.SupplierId).Select(g => new WasteSeriesModel
                {
                    SupplierId = g.Key, Name = g.Key is { } sid ? supNames.GetValueOrDefault(sid) : "Không rõ NCC",
                    ListValue = [.. months.Select(mo => WeightedLines(g.Where(l => l.Date >= mo && l.Date < mo.AddMonths(1))))],
                }).OrderBy(s => s.Name)];
                var ingOrders = orders.Where(o => o.IngredientId == ing).ToList();
                model.Overall = new WasteSeriesModel { Name = "TB chung", ListValue = [.. months.Select(mo => Weighted(ingOrders.Where(o => o.Date >= mo && o.Date < mo.AddMonths(1))))] };
            }

            // So NCC theo giá thực sau sơ chế – tháng đang xem.
            int few = Math.Max(_rules.Waste.FewSamplesPerMonth, 1);
            model.ListSupplier = [.. compare.Where(l => l.Date >= from && l.Date < to && l.Out is > 0m)
                .GroupBy(l => (l.IngredientId, l.SupplierId))
                .Select(g =>
                {
                    decimal inQ = g.Sum(l => l.In), outQ = g.Sum(l => l.Out!.Value), amount = g.Sum(l => l.Amount ?? 0m);
                    return new WasteSupplierRowModel
                    {
                        IngredientId = g.Key.IngredientId, IngredientName = names.GetValueOrDefault(g.Key.IngredientId), UnitName = units.GetValueOrDefault(g.Key.IngredientId),
                        SupplierId = g.Key.SupplierId, SupplierName = g.Key.SupplierId is { } sid ? supNames.GetValueOrDefault(sid) : "Không rõ NCC",
                        InputQuantity = inQ, OutputQuantity = outQ, PurchasePrice = inQ > 0 && amount > 0 ? Math.Round(amount / inQ, 0) : null,
                        WastePercent = Pct(inQ, outQ), RealPrice = outQ > 0 && amount > 0 ? Math.Round(amount / outQ, 0) : null,
                        SampleCount = g.Select(l => l.OrderId).Distinct().Count(), FewSamples = g.Select(l => l.OrderId).Distinct().Count() < few,
                    };
                })
                .Concat(direct.GroupBy(d => (d.Source, d.SupplierId)).Select(g =>
                {
                    decimal qty = g.Sum(d => d.AcceptedQuantity), amount = g.Sum(d => d.AcceptedQuantity * (d.UnitCost ?? 0m));
                    decimal? price = qty > 0 && amount > 0 ? Math.Round(amount / qty, 0) : null;
                    int n = g.Select(d => d.Id).Distinct().Count();
                    return new WasteSupplierRowModel
                    {
                        IngredientId = g.Key.Source, IngredientName = names.GetValueOrDefault(g.Key.Source), UnitName = units.GetValueOrDefault(g.Key.Source),
                        SupplierId = g.Key.SupplierId, SupplierName = supNames.GetValueOrDefault(g.Key.SupplierId), IsPreppedPurchase = true,
                        InputQuantity = qty, OutputQuantity = qty, PurchasePrice = price, WastePercent = 0m, RealPrice = price, SampleCount = n, FewSamples = n < few,
                    };
                }))
                .OrderBy(r => r.IngredientName).ThenBy(r => r.RealPrice ?? decimal.MaxValue)];
            foreach (var g in model.ListSupplier.GroupBy(r => r.IngredientId).Where(g => g.Count() > 1))
            {
                var best = g.Where(r => r.RealPrice != null).MinBy(r => r.RealPrice);
                if (best != null) best.IsBest = true;
            }

            // SCB-4.2 (D-162 d): cảnh báo theo dải – chuẩn đã duyệt ± K × MAD / trung vị ± K × MAD (đủ mẫu) / TB 30 ngày ± ngưỡng (xem WasteStats).
            int avgDays = Math.Max(_rules.Waste.AvgDays, 1), stdDays = Math.Max(_rules.Waste.StandardDays, 1);
            var samples = await WasteStats.SamplesAsync(db, from.AddDays(-stdDays), to);
            var standards = await WasteStats.StandardsAsync(db, chartFrom, to);
            foreach (var o in inMonth.OrderByDescending(o => o.Date))
            {
                var before = orders.Where(x => x.IngredientId == o.IngredientId && x.Date < o.Date && x.Date >= o.Date.AddDays(-avgDays)).ToList();
                var orderSups = lines.Where(l => l.OrderId == o.Id).Select(l => l.SupplierId).Distinct().ToList();
                Guid? single = orderSups.Count == 1 ? orderSups[0] : null;
                decimal? std = WasteStats.StandardOf(standards, o.IngredientId, single, WasteStandardStatus.Prep, o.Date);
                var stats = WasteStats.Compute(samples.Where(s => s.IngredientId == o.IngredientId && s.SupplierId == null && s.Stage == WasteStandardStatus.Prep
                    && s.Date < o.Date && s.Date >= o.Date.AddDays(-stdDays)));
                decimal? avg = Weighted(before), val = Pct(o.In, o.Out);
                var band = WasteStats.Band(std, stats, _rules.Waste, avg);
                // PROPOSED – BA/PO CONFIRM: chỉ báo hao hụt VƯỢT dải (phía thấp = cân sai / hàng đẹp – không báo để tránh tràn tin).
                if (band == null || val == null || val.Value <= band.High) continue;
                var sups = orderSups.Select(s => s is { } id ? supNames.GetValueOrDefault(id) : null).Where(s => s != null).Distinct();
                model.ListAlert.Add(new WasteAlertModel
                {
                    Stage = WasteStandardStatus.Prep, StageName = "Sơ chế", Date = o.Date, IngredientId = o.IngredientId, IngredientName = names.GetValueOrDefault(o.IngredientId),
                    SupplierName = string.Join(", ", sups), DocumentNumber = o.Number, DocumentId = o.Id, Value = val, Average = band.Center,
                    BandLow = band.Low, BandHigh = band.High, Standard = std, Basis = band.Basis,
                    Detail = $"{o.In:0.###} → {o.Out:0.###} kg",
                });
            }
            if (ing is { } chartIng)
            {
                decimal? std = WasteStats.StandardOf(standards, chartIng, null, WasteStandardStatus.Prep, model.ToDate);
                var stats = WasteStats.Compute(samples.Where(s => s.IngredientId == chartIng && s.SupplierId == null && s.Stage == WasteStandardStatus.Prep
                    && s.Date <= model.ToDate && s.Date > model.ToDate.AddDays(-stdDays)));
                var band = WasteStats.Band(std, stats, _rules.Waste, Weighted(orders.Where(x => x.IngredientId == chartIng && x.Date <= model.ToDate && x.Date > model.ToDate.AddDays(-avgDays))));
                model.StandardPercent = std;
                model.BandLow = band?.Low is { } bl ? Math.Round(bl, 2) : null;
                model.BandHigh = band?.High is { } bh ? Math.Round(bh, 2) : null;
                model.BandBasis = band?.Basis;
            }

            // Khâu giao A → B: số trên phiếu giao NCC so với số nhận (phiếu nhập trong tháng, có số phiếu giao).
            var gr = await (from l in db.GoodsReceiptLine.AsNoTracking()
                            join r in db.GoodsReceipt.AsNoTracking() on l.GoodsReceiptId equals r.Id
                            where !l.IsDeleted && !r.IsDeleted && r.Status != GoodsReceiptStatus.Cancelled && r.ReceiptDate >= @from && r.ReceiptDate < to
                                && l.SupplierDeclaredQuantity != null && l.SupplierDeclaredQuantity > 0
                            select new { r.Id, No = r.ReceiptNumber ?? r.ReceiptNo, r.ReceiptDate, r.SupplierId, l.IngredientId, Declared = l.SupplierDeclaredQuantity!.Value, l.ReceivedQuantity, l.UnitCost })
                .ToListAsync();
            decimal declaredSum = gr.Sum(x => x.Declared);
            model.DeliveryShortAmount = Math.Round(gr.Where(x => x.Declared > x.ReceivedQuantity).Sum(x => (x.Declared - x.ReceivedQuantity) * (x.UnitCost ?? 0m)), 0);
            model.DeliveryShortPercent = declaredSum > 0 ? gr.Where(x => x.Declared > x.ReceivedQuantity).Sum(x => x.Declared - x.ReceivedQuantity) / declaredSum * 100m : null;
            var grSup = await db.Supplier.AsNoTracking().Where(s => gr.Select(x => x.SupplierId).Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code);
            var grIng = await IngredientNamesAsync(gr.Select(x => x.IngredientId));
            foreach (var x in gr.Where(x => x.Declared > x.ReceivedQuantity).OrderByDescending(x => x.ReceiptDate))
            {
                decimal v = (x.Declared - x.ReceivedQuantity) / x.Declared * 100m;
                DateTime day = x.ReceiptDate.Date;
                decimal? std = WasteStats.StandardOf(standards, x.IngredientId, x.SupplierId, WasteStandardStatus.Delivery, day);
                var stats = WasteStats.Compute(samples.Where(s => s.IngredientId == x.IngredientId && s.SupplierId == x.SupplierId && s.Stage == WasteStandardStatus.Delivery
                    && s.Date < day && s.Date >= day.AddDays(-stdDays)));
                // Chưa chuẩn, chưa đủ mẫu → giữ ngưỡng cố định của SCB-1.5 (giao thiếu > AlertDeltaPct).
                var band = WasteStats.Band(std, stats, _rules.Waste, null) ?? new WasteStats.BandResult(null, delta, 0m, $"ngưỡng giao thiếu {WasteStats.F(delta)}%");
                if (v <= band.High) continue;
                model.ListAlert.Add(new WasteAlertModel
                {
                    Stage = WasteStandardStatus.Delivery, StageName = "Giao", Date = day, IngredientId = x.IngredientId, IngredientName = grIng.GetValueOrDefault(x.IngredientId),
                    SupplierName = grSup.GetValueOrDefault(x.SupplierId), DocumentNumber = x.No, DocumentId = x.Id, Value = v, Average = band.Center,
                    BandLow = band.Low, BandHigh = band.High, Standard = std, Basis = band.Basis,
                    Detail = $"phiếu giao {x.Declared:0.###}, cân {x.ReceivedQuantity:0.###}",
                });
            }
            // SCB-2.4b (D-162 g): khâu rã đông C → D – dòng phiếu xuất bếp đã cân nhận + sau rã đông; dải theo mẫu (không có chuẩn duyệt) / ngưỡng cố định.
            var thaw = await WasteStats.ThawRowsAsync(db, from, to);
            var thawSup = await db.Supplier.AsNoTracking().Where(s => thaw.Select(x => x.SupplierId).Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code);
            var thawIng = await IngredientNamesAsync(thaw.Select(x => x.IngredientId));
            foreach (var x in thaw.OrderByDescending(x => x.Date))
            {
                var stats = WasteStats.Compute(samples.Where(s => s.IngredientId == x.IngredientId && s.SupplierId == null && s.Stage == WasteStandardStatus.Thaw
                    && s.Date < x.Date && s.Date >= x.Date.AddDays(-stdDays)));
                var band = WasteStats.Band(null, stats, _rules.Waste, null) ?? new WasteStats.BandResult(null, delta, 0m, $"ngưỡng rã đông {WasteStats.F(delta)}%");
                if (x.Value <= band.High) continue;
                model.ListAlert.Add(new WasteAlertModel
                {
                    Stage = WasteStandardStatus.Thaw, StageName = WasteStandardStatus.StageName(WasteStandardStatus.Thaw), Date = x.Date, IngredientId = x.IngredientId,
                    IngredientName = thawIng.GetValueOrDefault(x.IngredientId), SupplierName = x.SupplierId is { } sid ? thawSup.GetValueOrDefault(sid) : null,
                    DocumentNumber = x.IssueNumber, DocumentId = x.IssueId, Value = x.Value, Average = band.Center, BandLow = band.Low, BandHigh = band.High, Basis = band.Basis,
                    Detail = $"bếp cân {x.Received:0.###}, sau rã đông {x.Thawed:0.###} kg",
                });
            }
            model.ListAlert = [.. model.ListAlert.OrderByDescending(a => a.Date)];
            return model;
        }

        /// <summary>
        /// KH-TEST-1.4 (D-199 – T2): 4 khâu theo luồng trên Tổng quan. Nhận hàng / Sơ chế = số đã có của Tổng quan; Nấu = tab "Định mức vs thực xuất" cùng tháng
        /// (dòng nguyên liệu khác đơn vị công thức / chưa có định mức không vào tỷ lệ); Chia &amp; giao = Sổ sản xuất › Hao hụt suất (suất hỏng ÷ suất mẻ đã nấu).
        /// </summary>
        private async Task StagesAsync(WasteDashboardModel model)
        {
            var db = _unitOfWork.DbContext;
            DateTime from = model.Month, to = from.AddMonths(1);
            model.ListStage.Add(new WasteStageModel
            {
                Code = "RECEIVE", Name = "Nhận hàng", Percent = model.DeliveryShortPercent is { } dp ? Math.Round(dp, 2) : null, Amount = model.DeliveryShortAmount,
                Basis = "Phiếu nhận: số nhận ít hơn số trên phiếu giao NCC", Detail = "ov",
            });
            model.ListStage.Add(new WasteStageModel
            {
                Code = "PREP", Name = "Sơ chế", Percent = model.PrepWastePercent, Amount = model.PrepWasteAmount,
                Basis = "Trước – sau sơ chế (phiếu sơ chế đã nhập kho)", Note = model.MissingWeighCount > 0 ? $"{model.MissingWeighCount} phiếu chưa cân" : null, Detail = "ov",
            });
            var iv = await BuildIssueVarianceAsync(from, to);
            var ok = iv.ListIngredient.Where(r => !r.UnitMismatch && r.RequiredQuantity > 0).ToList();
            decimal req = ok.Sum(r => r.RequiredQuantity), act = ok.Sum(r => r.ActualQuantity);
            var unitNames = ok.Select(r => r.UnitName).Distinct().ToList();
            int over = ok.Count(r => r.VariancePercent > model.AlertDeltaPct);
            model.NoRecipeDishCount = iv.NoRecipeDishCount;
            string? cookNote = string.Join(" · ", new[]
            {
                over > 0 ? $"{over} nguyên liệu vượt định mức trên {WasteStats.F(model.AlertDeltaPct)}%" : null,
                iv.NoRecipeDishCount > 0 ? $"{iv.NoRecipeDishCount} món chưa có công thức" : null,
            }.Where(s => s != null));
            model.ListStage.Add(new WasteStageModel
            {
                Code = "COOK", Name = "Nấu", Percent = req > 0 ? Math.Round((act - req) / req * 100m, 2) : null,
                Quantity = req > 0 && unitNames.Count == 1 ? Math.Round(act - req, 1) : null, UnitName = unitNames.Count == 1 ? unitNames[0] : null,
                Basis = "Thực xuất cho mẻ − định mức (đã trừ dư theo hệ số chín)", Note = cookNote.Length > 0 ? cookNote : null, Detail = "iv",
            });
            var wastes = await db.MealWasteRecord.AsNoTracking().Where(w => !w.IsDeleted && w.OccurredAt >= from && w.OccurredAt < to)
                .Select(w => new { w.QuantityMeals, w.QuantityKg }).ToListAsync();
            decimal meals = wastes.Sum(w => w.QuantityMeals ?? 0m);
            decimal cooked = await (from b in db.ProductionBatch.AsNoTracking()
                                    join o in db.ProductionOrder.AsNoTracking() on b.ProductionOrderId equals o.Id
                                    where !b.IsDeleted && !o.IsDeleted && o.PlannedStartDate >= @from && o.PlannedStartDate < @to && b.ActualQuantity != null
                                        && b.Status != ProductionBatchStatus.Cancelled
                                    select b.ActualQuantity!.Value).SumAsync();
            model.ListStage.Add(new WasteStageModel
            {
                Code = "SERVE", Name = "Chia & giao", Percent = cooked > 0 ? Math.Round(meals / cooked * 100m, 2) : null, Quantity = meals, UnitName = "suất",
                Basis = "Hao hụt suất: hỏng khi chia / đóng gói / giao ÷ suất đã nấu", Note = wastes.Count > 0 ? $"{wastes.Count} lần ghi" : null, Detail = "book",
            });
        }

        private static decimal? Weighted(IEnumerable<PrepRow> rows)
        {
            decimal i = 0, o = 0;
            foreach (var r in rows) { i += r.In; o += r.Out; }
            return Pct(i, o);
        }

        private static decimal? WeightedLines(IEnumerable<PrepLineRow> rows)
        {
            decimal i = 0, o = 0;
            foreach (var r in rows) { i += r.In; o += r.Out ?? 0m; }
            return Pct(i, o);
        }

        private async Task<List<PrepRow>> PostedAsync(DateTime from, DateTime to, Guid? ingredientId)
            => (await _unitOfWork.DbContext.PrepOrder.AsNoTracking()
                    .Where(p => !p.IsDeleted && p.Status == PrepOrderStatus.Posted && p.PrepDate >= from && p.PrepDate < to && p.InputQuantity > 0 && p.OutputQuantity != null
                        && (ingredientId == null || p.IngredientId == ingredientId))
                    .Select(p => new { p.Id, p.PrepOrderNumber, p.PrepDate, p.IngredientId, p.InputQuantity, p.OutputQuantity, p.InputAmount, p.IsControl }).ToListAsync())
                .Select(p => new PrepRow(p.Id, p.PrepOrderNumber, p.PrepDate.Date, p.IngredientId, p.InputQuantity!.Value, p.OutputQuantity!.Value, p.InputAmount ?? 0m, p.IsControl)).ToList();

        private async Task<Dictionary<Guid, string?>> IngredientNamesAsync(IEnumerable<Guid> ids)
        {
            var list = ids.Distinct().ToList();
            return await _unitOfWork.DbContext.Ingredient.AsNoTracking().Where(i => list.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
        }
    }
}

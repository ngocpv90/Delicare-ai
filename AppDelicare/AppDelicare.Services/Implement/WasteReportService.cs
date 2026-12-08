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
using Microsoft.Extensions.Options;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-1.5 (D-161 i – mockup M6): Điều hành › Hao hụt &amp; nhà cung cấp – chỉ đọc. Nguồn: phiếu sơ chế đã nhập kho / đã ghi số (PrepOrder + dòng theo NCC – SCB-1.4)
    /// và khâu giao A → B (GoodsReceiptLine: số trên phiếu giao NCC so với số nhận – SCB-1.3). Rã đông / hủy kho bảo quản có ở SCB-2 / SCB-3 → bổ sung sau.
    /// Hao hụt luôn bình quân theo khối lượng: (Σ trước − Σ sau) ÷ Σ trước. Giá thực sau sơ chế = Σ tiền mua ÷ Σ kg sau (R13).
    /// </summary>
    public class WasteReportService(IUnitOfWork unitOfWork, IClock clock, IOptions<BusinessRulesOptions> rules) : IWasteReportService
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
                return Result<WasteDashboardModel>.Success(await BuildAsync(month, ingredientId), ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDashboard: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<FileContentModel>> Export(DateTime? month, Guid? ingredientId)
        {
            try
            {
                var m = await BuildAsync(month, ingredientId);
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
                Sheet(wb, "Canh bao", ["Khâu", "Ngày", "Nguyên liệu", "Nhà cung cấp", "Chứng từ", "Giá trị (%)", "TB 30 ngày (%)", "Chi tiết"],
                    m.ListAlert.Select(a => new object?[] { a.StageName, a.Date.ToString("dd/MM/yyyy"), a.IngredientName, a.SupplierName, a.DocumentNumber, Rd(a.Value), Rd(a.Average), a.Detail }));
                Sheet(wb, "Phieu so che", ["Số phiếu", "Ngày", "Nguyên liệu", "Kg trước", "Kg sau", "Hao hụt (%)", "Tiền mua (đ)", "Tiền hao hụt (đ)"],
                    orders.OrderBy(o => o.Date).Select(o => new object?[] { o.Number, o.Date.ToString("dd/MM/yyyy"), names.GetValueOrDefault(o.IngredientId), o.In, o.Out, Rd(Pct(o.In, o.Out)),
                        o.Amount, Math.Round(o.Amount * (o.In - o.Out) / o.In, 0) }));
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

        private static decimal? Rd(decimal? v) => v == null ? null : Math.Round(v.Value, 2);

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

            // Cảnh báo sơ chế: phiếu trong tháng lệch TB N ngày trước đó > ngưỡng.
            int avgDays = Math.Max(_rules.Waste.AvgDays, 1);
            foreach (var o in inMonth.OrderByDescending(o => o.Date))
            {
                var before = orders.Where(x => x.IngredientId == o.IngredientId && x.Date < o.Date && x.Date >= o.Date.AddDays(-avgDays)).ToList();
                decimal? avg = Weighted(before), val = Pct(o.In, o.Out);
                if (avg == null || val == null || Math.Abs(val.Value - avg.Value) <= delta) continue;
                var sups = lines.Where(l => l.OrderId == o.Id).Select(l => l.SupplierId is { } s ? supNames.GetValueOrDefault(s) : null).Where(s => s != null).Distinct();
                model.ListAlert.Add(new WasteAlertModel
                {
                    Stage = "PREP", StageName = "Sơ chế", Date = o.Date, IngredientName = names.GetValueOrDefault(o.IngredientId), SupplierName = string.Join(", ", sups),
                    DocumentNumber = o.Number, DocumentId = o.Id, Value = val, Average = avg,
                    Detail = $"{o.In:0.###} → {o.Out:0.###} kg",
                });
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
            foreach (var x in gr.Where(x => x.Declared > x.ReceivedQuantity && (x.Declared - x.ReceivedQuantity) / x.Declared * 100m > delta).OrderByDescending(x => x.ReceiptDate))
            {
                model.ListAlert.Add(new WasteAlertModel
                {
                    Stage = "DELIVERY", StageName = "Giao", Date = x.ReceiptDate.Date, IngredientName = grIng.GetValueOrDefault(x.IngredientId), SupplierName = grSup.GetValueOrDefault(x.SupplierId),
                    DocumentNumber = x.No, DocumentId = x.Id, Value = (x.Declared - x.ReceivedQuantity) / x.Declared * 100m,
                    Detail = $"phiếu giao {x.Declared:0.###}, cân {x.ReceivedQuantity:0.###}",
                });
            }
            model.ListAlert = [.. model.ListAlert.OrderByDescending(a => a.Date)];
            return model;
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

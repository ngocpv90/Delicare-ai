using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// HHN-1 (D-203 c, d, j – mockup hao-hut-ncc bản 1): Tổng quan hao hụt theo chuỗi 5 khâu quy ra tiền + xu hướng 6 tháng + đánh giá NCC.
    /// Dùng lại số đã có, không đổi cách đo: ① Nhận hàng = giao thiếu so phiếu giao NCC · ② Sơ chế = phiếu sơ chế đã nhập kho · ③ Nấu = Định mức vs thực xuất
    /// (chênh vượt × giá vốn bình quân đã xuất) · ④ Chia &amp; giao = Hao hụt suất của Sổ sản xuất (suất × giá vốn suất bình quân MealCost) ·
    /// ⑤ Kho = kiểm kê thiếu + hủy hàng. Chuẩn khâu / ngưỡng NCC: <c>BusinessRules:Waste</c> (PROPOSED – BA/PO CONFIRM). Đệm theo tháng <c>Waste:CacheMinutes</c>.
    /// </summary>
    public partial class WasteReportService
    {
        public const string Receive = "RECEIVE", Prep = "PREP", Cook = "COOK", Serve = "SERVE", Stock = "STOCK";
        public const string Ok = "OK", Warn = "WARN", Bad = "BAD", None = "NONE";
        private static readonly string[] StageCodes = [Receive, Prep, Cook, Serve, Stock];

        /// <summary>Số của 5 khâu trong một tháng (đệm).</summary>
        private sealed class StageNumbers
        {
            public DateTime Month { get; init; }
            public DateTime ToDate { get; init; }
            public decimal PurchaseValue { get; set; }
            public decimal ReceiveAmount { get; set; }
            public decimal? ReceivePercent { get; set; }
            public int ShortCount { get; set; }
            public int ShortSupplierCount { get; set; }
            public decimal PrepAmount { get; set; }
            public decimal? PrepPercent { get; set; }
            public decimal? PrepTarget { get; set; }
            public int PrepOverIngredientCount { get; set; }
            public int MissingWeighCount { get; set; }
            public decimal CookAmount { get; set; }
            public decimal? CookPercent { get; set; }
            public int CookOverCount { get; set; }
            public int NoRecipeDishCount { get; set; }
            public decimal? ServeAmount { get; set; }
            public decimal? ServePercent { get; set; }
            public decimal ServeMeals { get; set; }
            public decimal StockShort { get; set; }
            public decimal StockDisposal { get; set; }
            public int DisposalCount { get; set; }
            public decimal StockAmount => StockShort + StockDisposal;
            public decimal Total => ReceiveAmount + PrepAmount + CookAmount + (ServeAmount ?? 0m) + StockAmount;
        }

        public async Task<IResult<WasteOverviewModel>> GetOverview(DateTime? month)
        {
            try
            {
                DateTime m = MonthOf(month);
                var cur = await StageNumbersAsync(m);
                var prev = await StageNumbersAsync(m.AddMonths(-1));
                var w = _rules.Waste;
                decimal Target(string code) => w.StageTargetPct.TryGetValue(code, out var t) ? t : 0m;
                var model = new WasteOverviewModel
                {
                    Month = m, ToDate = cur.ToDate, IsCurrent = m == MonthOf(null), TotalAmount = cur.Total, PrevTotalAmount = prev.Total,
                    PurchaseValue = cur.PurchaseValue, PercentOfPurchase = cur.PurchaseValue > 0 ? Math.Round(cur.Total / cur.PurchaseValue * 100m, 2) : null,
                    IvOverCount = cur.CookOverCount, NoRecipeDishCount = cur.NoRecipeDishCount, MissingWeighCount = cur.MissingWeighCount, PrepMode = _rules.Prep.Mode,
                };
                decimal? stockPct = cur.PurchaseValue > 0 ? Math.Round(cur.StockAmount / cur.PurchaseValue * 100m, 2) : null;
                model.ListStage =
                [
                    Card(Receive, "Nhận hàng", "NCC giao thiếu so phiếu giao", cur.ReceiveAmount, cur.ReceivePercent, Target(Receive), prev.ReceiveAmount, "sup", false,
                        cur.ShortCount > 0 ? $"giao thiếu {cur.ShortCount} lần · {cur.ShortSupplierCount} NCC" : "không có giao thiếu"),
                    Card(Prep, "Sơ chế", "cân trước – sau sơ chế", cur.PrepAmount, cur.PrepPercent, cur.PrepTarget ?? Target(Prep), prev.PrepAmount, "ing", cur.PrepOverIngredientCount > 0,
                        string.Join(" · ", new[]
                        {
                            cur.PrepPercent is { } pp && (cur.PrepTarget ?? Target(Prep)) is var pt && pp > pt ? $"vượt chuẩn {WasteStats.F(pp - pt)} điểm" : null,
                            cur.PrepOverIngredientCount > 0 ? $"{cur.PrepOverIngredientCount} nguyên liệu vượt chuẩn" : null,
                            cur.MissingWeighCount > 0 ? $"{cur.MissingWeighCount} phiếu chưa cân" : null,
                        }.Where(s => s != null))),
                    Card(Cook, "Nấu", "thực xuất vượt định mức", cur.CookAmount, cur.CookPercent, Target(Cook), prev.CookAmount, "iv", cur.CookOverCount > 0,
                        string.Join(" · ", new[]
                        {
                            cur.CookOverCount > 0 ? $"{cur.CookOverCount} nguyên liệu vượt > {WasteStats.F(w.AlertDeltaPct)}%" : null,
                            cur.NoRecipeDishCount > 0 ? $"{cur.NoRecipeDishCount} món chưa có công thức" : null,
                        }.Where(s => s != null))),
                    Card(Serve, "Chia & giao", "hao hụt suất khi chia, đóng gói, QC loại", cur.ServeAmount, cur.ServePercent, Target(Serve), prev.ServeAmount, "book", false,
                        cur.ServeMeals > 0 ? $"{WasteStats.F(cur.ServeMeals)} suất" + (cur.ServeAmount == null ? " · chưa tính giá vốn suất" : string.Empty) : "không có suất hỏng"),
                    Card(Stock, "Kho", "kiểm kê thiếu + hủy hàng", cur.StockAmount, stockPct, Target(Stock), prev.StockAmount, "loss", false,
                        string.Join(" · ", new[]
                        {
                            cur.StockShort > 0 ? $"kiểm kê thiếu {Money(cur.StockShort)}" : null,
                            cur.StockDisposal > 0 ? $"hủy {cur.DisposalCount} mặt hàng {Money(cur.StockDisposal)}" : null,
                        }.Where(s => s != null))),
                ];
                foreach (var s in model.ListStage.Where(s => string.IsNullOrEmpty(s.Reason)))
                {
                    s.Reason = "không có hao hụt ghi nhận";
                }
                model.BadCount = model.ListStage.Count(s => s.Status == Bad);
                model.WarnCount = model.ListStage.Count(s => s.Status == Warn);
                model.Status = model.BadCount > 0 ? Bad : model.WarnCount > 0 ? Warn : Ok;

                model.ListAlert = await AlertsWithTasksAsync(m, cur);
                var sups = await SuppliersAsync(m);
                var review = sups.ListSupplier.Where(s => s.Rating != Ok).ToList();
                model.SupplierReviewCount = review.Count;
                model.ListSupplierReview = [.. review.OrderBy(s => s.Rating == Bad ? 0 : 1).ThenByDescending(s => s.LostAmount).Take(3)];
                model.PendingStandardCount = await _unitOfWork.DbContext.ApprovalRequest.AsNoTracking()
                    .CountAsync(a => !a.IsDeleted && a.BusinessType == WasteStandardStatus.BusinessType && a.RequestStatus == ApprovalRequestService.Pending);
                return Result<WasteOverviewModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetOverview: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<WasteTrendModel>> GetTrend(DateTime? month, int? months)
        {
            try
            {
                DateTime m = MonthOf(month);
                int n = Math.Clamp(months ?? ChartMonths, 2, 12);
                var list = new List<StageNumbers>();
                for (int i = n - 1; i >= 0; i--)
                {
                    list.Add(await StageNumbersAsync(m.AddMonths(-i)));
                }
                string[] names = ["Nhận hàng", "Sơ chế", "Nấu", "Chia & giao", "Kho"];
                Func<StageNumbers, decimal>[] pick = [x => x.ReceiveAmount, x => x.PrepAmount, x => x.CookAmount, x => x.ServeAmount ?? 0m, x => x.StockAmount];
                var model = new WasteTrendModel
                {
                    ListMonth = [.. list.Select(x => "T" + x.Month.Month)], ListTotal = [.. list.Select(x => x.Total)], LastIsCurrent = m == MonthOf(null),
                    ListStage = [.. StageCodes.Select((c, i) => new WasteTrendSeriesModel { Code = c, Name = names[i], ListValue = [.. list.Select(pick[i])] })],
                };
                return Result<WasteTrendModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetTrend: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<WasteSuppliersModel>> GetSuppliers(DateTime? month, Guid? supplierId)
        {
            try
            {
                var all = await SuppliersAsync(MonthOf(month));
                var model = supplierId is { } sid
                    ? new WasteSuppliersModel { Month = all.Month, ToDate = all.ToDate, ListGroup = all.ListGroup, ListSupplier = [.. all.ListSupplier.Where(s => s.SupplierId == sid)] }
                    : all;
                return Result<WasteSuppliersModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetSuppliers: ", ex.ToString()));
                throw;
            }
        }

        private DateTime MonthOf(DateTime? month)
        {
            DateTime d = month ?? _clock.Now.Date;
            return new DateTime(d.Year, d.Month, 1);
        }

        private WasteStageCardModel Card(string code, string name, string desc, decimal? amount, decimal? pct, decimal target, decimal? prevAmount, string tab, bool extraWarn, string reason)
        {
            string status = pct == null ? (amount > 0 ? Warn : None)
                : pct > target * (1m + _rules.Waste.StageBadOverPct / 100m) ? Bad
                : pct > target || extraWarn ? Warn : Ok;
            return new WasteStageCardModel
            {
                Code = code, Name = name, Description = desc, Amount = amount, Percent = pct is { } p ? Math.Round(p, 2) : null, TargetPercent = target,
                PrevAmount = prevAmount, Status = status, Reason = reason, Tab = tab,
            };
        }

        private static string Money(decimal v) => Math.Abs(v) >= 1_000_000_000m ? Math.Round(v / 1_000_000_000m, 2).ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")) + " tỷ" : Math.Abs(v) >= 1_000_000m ? $"{WasteStats.F(Math.Round(v / 1_000_000m, 1))} tr" : Math.Round(v, 0).ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")) + " đ";

        /// <summary>Số 5 khâu của tháng – đệm <c>Waste:CacheMinutes</c> (tháng đã qua cũng đệm cùng thời gian – số có thể đổi khi ghi bù chứng từ).</summary>
        private async Task<StageNumbers> StageNumbersAsync(DateTime month)
        {
            string key = $"waste:stages:{month:yyyyMM}";
            if (cache.TryGetValue(key, out StageNumbers? hit) && hit != null)
            {
                return hit;
            }
            var v = await ComputeStageNumbersAsync(month);
            cache.Set(key, v, TimeSpan.FromMinutes(Math.Max(_rules.Waste.CacheMinutes, 0)));
            return v;
        }

        private async Task<StageNumbers> ComputeStageNumbersAsync(DateTime from)
        {
            var db = _unitOfWork.DbContext;
            DateTime today = _clock.Now.Date, to = from.AddMonths(1);
            var n = new StageNumbers { Month = from, ToDate = to.AddDays(-1) < today ? to.AddDays(-1) : today };
            if (from > today)
            {
                return n;
            }
            // Mẫu số: giá trị nhập (phiếu nhập Đã ghi sổ – cùng cách Supplier/GetTrend.ReceivedAmount).
            n.PurchaseValue = Math.Round(await (from l in db.GoodsReceiptLine.AsNoTracking()
                                                join r in db.GoodsReceipt.AsNoTracking() on l.GoodsReceiptId equals r.Id
                                                where !l.IsDeleted && !r.IsDeleted && r.Status == GoodsReceiptStatus.Posted && r.ReceiptDate >= @from && r.ReceiptDate < to
                                                select l.AcceptedQuantity * (l.UnitCost ?? 0m)).SumAsync(), 0);
            // ① Nhận hàng – cùng truy vấn BuildAsync.
            var gr = await (from l in db.GoodsReceiptLine.AsNoTracking()
                            join r in db.GoodsReceipt.AsNoTracking() on l.GoodsReceiptId equals r.Id
                            where !l.IsDeleted && !r.IsDeleted && r.Status != GoodsReceiptStatus.Cancelled && r.ReceiptDate >= @from && r.ReceiptDate < to
                                && l.SupplierDeclaredQuantity != null && l.SupplierDeclaredQuantity > 0
                            select new { r.SupplierId, Declared = l.SupplierDeclaredQuantity!.Value, l.ReceivedQuantity, l.UnitCost }).ToListAsync();
            var shortRows = gr.Where(x => x.Declared > x.ReceivedQuantity).ToList();
            decimal declared = gr.Sum(x => x.Declared);
            n.ReceiveAmount = Math.Round(shortRows.Sum(x => (x.Declared - x.ReceivedQuantity) * (x.UnitCost ?? 0m)), 0);
            n.ReceivePercent = declared > 0 ? Math.Round(shortRows.Sum(x => x.Declared - x.ReceivedQuantity) / declared * 100m, 2) : null;
            n.ShortCount = shortRows.Count;
            n.ShortSupplierCount = shortRows.Select(x => x.SupplierId).Distinct().Count();
            // ② Sơ chế.
            var orders = await PostedAsync(from, to, null);
            n.PrepAmount = Math.Round(orders.Sum(o => o.Amount * (o.In - o.Out) / o.In), 0);
            n.PrepPercent = Weighted(orders) is { } wp ? Math.Round(wp, 2) : null;
            var standards = await WasteStats.StandardsAsync(db, from, to);
            decimal stdIn = 0m, stdSum = 0m;
            foreach (var g in orders.GroupBy(o => o.IngredientId))
            {
                decimal? std = WasteStats.StandardOf(standards, g.Key, null, WasteStandardStatus.Prep, n.ToDate);
                if (std == null) continue;
                decimal inQ = g.Sum(o => o.In);
                stdIn += inQ;
                stdSum += inQ * std.Value;
                if (Weighted(g) > std) n.PrepOverIngredientCount++;
            }
            n.PrepTarget = stdIn > 0 ? Math.Round(stdSum / stdIn, 2) : null;
            n.MissingWeighCount = await db.PrepOrder.AsNoTracking().CountAsync(p => !p.IsDeleted && p.Status == PrepOrderStatus.Draft && p.PrepDate >= @from && p.PrepDate < to && p.PrepDate < today);
            // ③ Nấu – tab Định mức vs thực xuất cả tháng.
            var iv = await BuildIssueVarianceAsync(from, n.ToDate.AddDays(1));
            var ok = iv.ListIngredient.Where(r => !r.UnitMismatch && r.RequiredQuantity > 0).ToList();
            decimal req = ok.Sum(r => r.RequiredQuantity), act = ok.Sum(r => r.ActualQuantity);
            n.CookPercent = req > 0 ? Math.Round((act - req) / req * 100m, 2) : null;
            n.CookAmount = iv.OverValue;
            n.CookOverCount = ok.Count(r => r.VariancePercent > _rules.Waste.AlertDeltaPct);
            n.NoRecipeDishCount = iv.NoRecipeDishCount;
            // ④ Chia & giao – Hao hụt suất (Sổ sản xuất) × giá vốn suất bình quân tháng (MealCost của đơn ngày ăn trong tháng).
            n.ServeMeals = await db.MealWasteRecord.AsNoTracking().Where(w => !w.IsDeleted && w.OccurredAt >= @from && w.OccurredAt < to).SumAsync(w => w.QuantityMeals ?? 0m);
            decimal cooked = await (from b in db.ProductionBatch.AsNoTracking()
                                    join o in db.ProductionOrder.AsNoTracking() on b.ProductionOrderId equals o.Id
                                    where !b.IsDeleted && !o.IsDeleted && o.PlannedStartDate >= @from && o.PlannedStartDate < to && b.ActualQuantity != null
                                        && b.Status != ProductionBatchStatus.Cancelled
                                    select b.ActualQuantity!.Value).SumAsync();
            n.ServePercent = cooked > 0 ? Math.Round(n.ServeMeals / cooked * 100m, 2) : null;
            var mc = await (from c in db.MealCost.AsNoTracking()
                            join o in db.Order.AsNoTracking() on c.OrderId equals o.Id
                            where !c.IsDeleted && !o.IsDeleted && o.MealDate >= @from && o.MealDate < to && c.TotalCost != null && c.MealQty != null && c.MealQty > 0
                            select new { Cost = c.TotalCost!.Value, Meals = c.MealQty!.Value }).ToListAsync();
            decimal meals = mc.Sum(x => x.Meals);
            decimal? perMeal = meals > 0 ? mc.Sum(x => x.Cost) / meals : null;
            n.ServeAmount = n.ServeMeals == 0 ? 0m : perMeal is { } pm ? Math.Round(n.ServeMeals * pm, 0) : null;
            // ⑤ Kho – kiểm kê thiếu + hủy hàng (tab Kiểm kê & hủy).
            var loss = await BuildStockLossAsync(from);
            n.StockShort = -loss.CountShortValue;
            n.StockDisposal = loss.DisposalValue;
            n.DisposalCount = loss.ListDisposal.Count;
            return n;
        }

        /// <summary>Giá vốn bình quân đã xuất trong kỳ theo nguyên liệu (Σ SL xuất × đơn giá ÷ Σ SL xuất); không có xuất → giá nhập gần nhất (phiếu nhập Đã ghi sổ).</summary>
        private async Task<Dictionary<Guid, decimal>> AvgIssueCostAsync(List<Guid> ingIds, DateTime from, DateTime to)
        {
            var db = _unitOfWork.DbContext;
            if (ingIds.Count == 0) return [];
            var issued = await db.InventoryTransaction.AsNoTracking()
                .Where(t => !t.IsDeleted && ingIds.Contains(t.IngredientId) && t.TransactionDate >= from && t.TransactionDate < to && t.QuantityOut > 0 && t.UnitCost != null && t.UnitCost > 0)
                .GroupBy(t => t.IngredientId).Select(g => new { g.Key, Qty = g.Sum(t => t.QuantityOut), Val = g.Sum(t => t.QuantityOut * t.UnitCost!.Value) }).ToListAsync();
            var map = issued.Where(x => x.Qty > 0).ToDictionary(x => x.Key, x => x.Val / x.Qty);
            var missing = ingIds.Where(i => !map.ContainsKey(i)).ToList();
            if (missing.Count > 0)
            {
                var last = await (from l in db.GoodsReceiptLine.AsNoTracking()
                                  join r in db.GoodsReceipt.AsNoTracking() on l.GoodsReceiptId equals r.Id
                                  where !l.IsDeleted && !r.IsDeleted && r.Status == GoodsReceiptStatus.Posted && r.ReceiptDate < to && missing.Contains(l.IngredientId) && l.UnitCost != null && l.UnitCost > 0
                                  select new { l.IngredientId, r.ReceiptDate, Cost = l.UnitCost!.Value }).ToListAsync();
                foreach (var g in last.GroupBy(x => x.IngredientId))
                {
                    map[g.Key] = g.OrderByDescending(x => x.ReceiptDate).First().Cost;
                }
            }
            return map;
        }

        /// <summary>Bất thường của tháng (cách tính hiện có – sơ chế / giao / rã đông) + Nấu (nguyên liệu vượt định mức &gt; ngưỡng) kèm mức và việc đã giao.</summary>
        private async Task<List<WasteAlertModel>> AlertsWithTasksAsync(DateTime month, StageNumbers cur)
        {
            var dash = await BuildAsync(month, null);
            var list = dash.ListAlert;
            foreach (var a in list)
            {
                decimal center = a.Average ?? a.Standard ?? 0m, high = a.BandHigh ?? center;
                a.Level = a.Value is { } v && v - center >= 2m * Math.Max(high - center, 0.0001m) ? Bad : Warn;
                a.SourceKey = $"WASTE:{a.Stage}:{a.DocumentNumber ?? a.DocumentId.ToString("N")}:{a.IngredientId:N}";
            }
            if (cur.CookOverCount > 0)
            {
                var iv = await BuildIssueVarianceAsync(month, cur.ToDate.AddDays(1));
                decimal delta = _rules.Waste.AlertDeltaPct;
                foreach (var r in iv.ListIngredient.Where(r => !r.UnitMismatch && r.RequiredQuantity > 0 && r.VariancePercent > delta).OrderByDescending(r => r.VarianceValue ?? 0m))
                {
                    list.Add(new WasteAlertModel
                    {
                        Stage = Cook, StageName = "Nấu", Date = cur.ToDate, IngredientId = r.IngredientId, IngredientName = r.IngredientName,
                        DocumentNumber = $"T{month:MM/yyyy}", Value = r.VariancePercent, BandHigh = delta, Basis = $"ngưỡng ± {WasteStats.F(delta)}%",
                        Detail = $"định mức {WasteStats.F(r.RequiredQuantity)} · thực xuất {WasteStats.F(r.ActualQuantity)} {r.UnitName}" + (r.VarianceValue is { } vv ? $" · {Money(vv)}" : string.Empty),
                        Level = r.VariancePercent >= 2m * delta ? Bad : Warn, SourceKey = $"WASTE:{Cook}:{month:yyyyMM}:{r.IngredientId:N}",
                    });
                }
            }
            var keys = list.Select(a => a.SourceKey!).ToList();
            var tasks = await _unitOfWork.DbContext.WorkTask.AsNoTracking().Where(t => !t.IsDeleted && t.SourceKey != null && keys.Contains(t.SourceKey))
                .Select(t => new { t.SourceKey, t.TaskNo, t.Status, t.CreatedDate }).ToListAsync();
            foreach (var a in list)
            {
                var t = tasks.Where(x => x.SourceKey == a.SourceKey).OrderByDescending(x => x.CreatedDate).FirstOrDefault();
                a.TaskNo = t?.TaskNo;
                a.TaskStatus = t?.Status;
            }
            return [.. list.OrderBy(a => a.Level == Bad ? 0 : 1).ThenByDescending(a => a.Date)];
        }

        /// <summary>D-203 d: đánh giá NCC trong tháng (đệm).</summary>
        private async Task<WasteSuppliersModel> SuppliersAsync(DateTime month)
        {
            string key = $"waste:suppliers:{month:yyyyMM}";
            if (cache.TryGetValue(key, out WasteSuppliersModel? hit) && hit != null)
            {
                return hit;
            }
            var v = await ComputeSuppliersAsync(month);
            cache.Set(key, v, TimeSpan.FromMinutes(Math.Max(_rules.Waste.CacheMinutes, 0)));
            return v;
        }

        private async Task<WasteSuppliersModel> ComputeSuppliersAsync(DateTime from)
        {
            var db = _unitOfWork.DbContext;
            var w = _rules.Waste;
            DateTime today = _clock.Now.Date, to = from.AddMonths(1);
            var model = new WasteSuppliersModel { Month = from, ToDate = to.AddDays(-1) < today ? to.AddDays(-1) : today };
            decimal prepTargetCfg = w.StageTargetPct.TryGetValue(Prep, out var pt) ? pt : 0m;

            // Sơ chế: dòng theo NCC của phiếu 1 NCC / đo đối chứng (D-162 c – cùng tập so NCC).
            var orders = await PostedAsync(from, to, null);
            var orderIds = orders.Select(o => o.Id).ToList();
            var lines = (await db.PrepOrderLine.AsNoTracking().Where(l => !l.IsDeleted && orderIds.Contains(l.PrepOrderId))
                    .Select(l => new { l.PrepOrderId, l.SupplierId, l.InputQuantity, l.OutputQuantity, l.InputAmount }).ToListAsync())
                .Join(orders, l => l.PrepOrderId, o => o.Id, (l, o) => new PrepLineRow(o.Id, o.Date, o.IngredientId, l.SupplierId, l.InputQuantity, l.OutputQuantity, l.InputAmount)).ToList();
            var controlIds = orders.Where(o => o.IsControl).Select(o => o.Id).ToHashSet();
            var unmixed = lines.GroupBy(l => l.OrderId).Where(g => controlIds.Contains(g.Key) || g.Select(l => l.SupplierId).Distinct().Count() <= 1).Select(g => g.Key).ToHashSet();
            var prep = lines.Where(l => unmixed.Contains(l.OrderId) && l.SupplierId != null && l.Out is > 0m).ToList();
            var standards = await WasteStats.StandardsAsync(db, from, to);

            // Nhận hàng: phiếu nhập trong tháng (không hủy) – giao thiếu, đúng hạn, nhóm hàng.
            var receipts = await (from r in db.GoodsReceipt.AsNoTracking()
                                  join p in db.PurchaseOrder.AsNoTracking() on r.PurchaseOrderId equals p.Id into pp
                                  from p in pp.DefaultIfEmpty()
                                  where !r.IsDeleted && r.Status != GoodsReceiptStatus.Cancelled && r.ReceiptDate >= @from && r.ReceiptDate < to
                                  select new { r.Id, r.SupplierId, r.ReceiptDate, Expected = p == null ? null : p.ExpectedDeliveryDate ?? p.ExpectedDate }).ToListAsync();
            var rIds = receipts.Select(r => r.Id).ToList();
            var grLines = await (from l in db.GoodsReceiptLine.AsNoTracking()
                                 join i in db.Ingredient.AsNoTracking() on l.IngredientId equals i.Id
                                 where !l.IsDeleted && rIds.Contains(l.GoodsReceiptId)
                                 select new { l.GoodsReceiptId, l.IngredientId, l.SupplierDeclaredQuantity, l.ReceivedQuantity, l.UnitCost, Cat = i.IngredientCategoryId ?? i.CategoryId, i.ProcessState }).ToListAsync();
            var rSup = receipts.ToDictionary(r => r.Id, r => r.SupplierId);
            var catIds = grLines.Where(l => l.Cat != null).Select(l => l.Cat!.Value).Distinct().ToList();
            var cats = await db.IngredientCategory.AsNoTracking().Where(c => catIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
            var supIds = receipts.Select(r => r.SupplierId).Concat(prep.Select(l => l.SupplierId!.Value)).Distinct().ToList();
            var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code);
            var openIssue = (await db.SupplierIssue.AsNoTracking()
                    .Where(x => !x.IsDeleted && supIds.Contains(x.SupplierId) && (x.IssueStatus == SupplierIssueStatus.Open || x.IssueStatus == SupplierIssueStatus.InProgress))
                    .Select(x => x.SupplierId).ToListAsync())
                .GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
            var ingNames = await IngredientNamesAsync(prep.Select(l => l.IngredientId));

            foreach (var sid in supIds)
            {
                var e = new WasteSupplierEvalModel { SupplierId = sid, SupplierName = sups.GetValueOrDefault(sid) };
                // Sơ chế theo nguyên liệu: chuẩn NCC → chuẩn nguyên liệu → chuẩn khâu.
                var sp = prep.Where(l => l.SupplierId == sid).ToList();
                decimal stdIn = 0m, stdSum = 0m;
                foreach (var g in sp.GroupBy(l => l.IngredientId))
                {
                    decimal inQ = g.Sum(l => l.In), outQ = g.Sum(l => l.Out!.Value), amount = g.Sum(l => l.Amount ?? 0m);
                    decimal target = WasteStats.StandardOf(standards, g.Key, sid, WasteStandardStatus.Prep, model.ToDate) ?? prepTargetCfg;
                    decimal excessKg = Math.Max(0m, inQ * (1m - target / 100m) - outQ);
                    decimal excess = inQ > 0 ? Math.Round(excessKg * amount / inQ, 0) : 0m;
                    stdIn += inQ;
                    stdSum += inQ * target;
                    e.ListIngredient.Add(new WasteSupplierIngredientModel
                    {
                        IngredientId = g.Key, IngredientName = ingNames.GetValueOrDefault(g.Key), InputQuantity = Math.Round(inQ, 3),
                        WastePercent = Pct(inQ, outQ) is { } wp ? Math.Round(wp, 2) : null, TargetPercent = target, ExcessAmount = excess, OrderCount = g.Select(l => l.OrderId).Distinct().Count(),
                    });
                }
                e.ListIngredient = [.. e.ListIngredient.OrderByDescending(x => x.ExcessAmount).ThenBy(x => x.IngredientName)];
                e.PrepInputQuantity = Math.Round(sp.Sum(l => l.In), 3);
                e.PrepOrderCount = sp.Select(l => l.OrderId).Distinct().Count();
                e.PrepWastePercent = WeightedLines(sp) is { } p ? Math.Round(p, 2) : null;
                e.PrepTargetPercent = stdIn > 0 ? Math.Round(stdSum / stdIn, 2) : null;
                e.PrepExcessAmount = e.ListIngredient.Sum(x => x.ExcessAmount);
                // Nhận hàng.
                var sr = receipts.Where(r => r.SupplierId == sid).ToList();
                var srIds = sr.Select(r => r.Id).ToHashSet();
                var sl = grLines.Where(l => srIds.Contains(l.GoodsReceiptId)).ToList();
                e.PreppedPurchase = sp.Count == 0 && sl.Any(l => l.ProcessState == IngredientService.ProcessStates.Prepped);
                var decl = sl.Where(l => l.SupplierDeclaredQuantity is > 0m).ToList();
                var shortL = decl.Where(l => l.SupplierDeclaredQuantity > l.ReceivedQuantity).ToList();
                decimal declSum = decl.Sum(l => l.SupplierDeclaredQuantity!.Value);
                e.ShortCount = shortL.Count;
                e.ShortPercent = declSum > 0 ? Math.Round(shortL.Sum(l => l.SupplierDeclaredQuantity!.Value - l.ReceivedQuantity) / declSum * 100m, 2) : null;
                e.ShortAmount = Math.Round(shortL.Sum(l => (l.SupplierDeclaredQuantity!.Value - l.ReceivedQuantity) * (l.UnitCost ?? 0m)), 0);
                var withExp = sr.Where(r => r.Expected != null).ToList();
                e.ReceiptCount = sr.Count;
                e.OnTimePct = withExp.Count > 0 ? Math.Round(withExp.Count(r => r.ReceiptDate.Date <= r.Expected!.Value.Date) * 100m / withExp.Count, 2) : null;
                e.OpenIssueCount = openIssue.GetValueOrDefault(sid);
                e.GroupName = sl.Where(l => l.Cat != null).GroupBy(l => l.Cat!.Value).OrderByDescending(g => g.Count()).Select(g => cats.GetValueOrDefault(g.Key)).FirstOrDefault()
                    ?? (sp.Count > 0 ? "Sơ chế" : "Chưa phân nhóm");
                e.LostAmount = e.PrepExcessAmount + e.ShortAmount;
                // Đánh giá (ngưỡng cấu hình – PROPOSED – BA/PO CONFIRM).
                decimal over = e.PrepWastePercent is { } pw && e.PrepTargetPercent is { } tg ? pw - tg : 0m;
                var reasons = new List<string>();
                if (over > 0) reasons.Add($"Hao hụt sơ chế cao hơn chuẩn {WasteStats.F(over)} điểm");
                if (e.ShortCount > 0) reasons.Add($"Giao thiếu {e.ShortCount} lần" + (e.ShortPercent is { } s ? $" ({WasteStats.F(s)}%)" : string.Empty));
                if (e.OpenIssueCount > 0) reasons.Add($"{e.OpenIssueCount} sự cố chưa xong");
                // Đúng hạn chỉ vào đánh giá khi đủ Waste:FewSamplesPerMonth phiếu có ngày giao dự kiến (ít phiếu → số chưa tin cậy) – PROPOSED – BA/PO CONFIRM.
                decimal? otRate = withExp.Count >= Math.Max(1, w.FewSamplesPerMonth) ? e.OnTimePct : null;
                if (otRate is { } ot && ot < w.SupplierWarnOnTimePct) reasons.Add($"Giao đúng hạn {WasteStats.F(ot)}%");
                bool bad = e.LostAmount >= w.SupplierBadAmount || over >= w.SupplierBadOverPts || otRate < w.SupplierBadOnTimePct;
                bool warn = e.LostAmount > 0 || e.OpenIssueCount > 0 || e.ShortPercent > w.SupplierWarnShortPct || otRate < w.SupplierWarnOnTimePct;
                e.Rating = bad ? Bad : warn ? Warn : Ok;
                e.Reason = reasons.Count > 0 ? string.Join(" · ", reasons) : null;
                model.ListSupplier.Add(e);
            }
            model.ListSupplier = [.. model.ListSupplier.OrderBy(s => s.Rating == Bad ? 0 : s.Rating == Warn ? 1 : 2).ThenByDescending(s => s.LostAmount).ThenBy(s => s.SupplierName)];
            model.ListGroup = [.. model.ListSupplier.Select(s => s.GroupName!).Where(g => g != null).Distinct().OrderBy(g => g)];
            return model;
        }
    }
}

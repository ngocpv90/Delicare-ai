using System.Globalization;
using System.Text.RegularExpressions;
using AppDelicare.Data.Connection;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XK-1 (D-195 e): đọc phiếu xuất Bổ sung / Khác cho Việc kho hôm nay (khối "Bếp xin xuất thêm" + "Phiếu xuất bổ sung hôm nay"),
    /// Bếp hôm nay ("Yêu cầu xin thêm của tôi"), Việc của tôi (dòng cho NV kho, Chờ người khác / Tin báo cho bếp). Chỉ đọc – một nguồn cho mọi màn.
    /// </summary>
    public static class IssueExtraRules
    {
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
        private static readonly Regex ReasonRx = new(@"Lý do(?: kho)?: ([^–\n]+)", RegexOptions.Compiled);
        private static readonly Regex CancelRx = new(@"Hủy: (.+)$", RegexOptions.Compiled | RegexOptions.Multiline);

        /// <summary>Phiếu Bổ sung / Khác theo bộ lọc (đã sắp mới trước).</summary>
        public static async Task<List<IssueExtraRequestModel>> ListAsync(DatabaseContext db, IQueryable<MaterialIssue> query, int take = 200)
        {
            var issues = await query.Where(i => !i.IsDeleted && (i.IssueKind == MaterialIssueKind.Extra || i.IssueKind == MaterialIssueKind.Other))
                .OrderByDescending(i => i.IssueDate).Take(take).ToListAsync();
            if (issues.Count == 0)
            {
                return [];
            }
            var ids = issues.Select(i => i.Id).ToList();
            var lines = await (from l in db.MaterialIssueLine.AsNoTracking()
                               join g in db.Ingredient.AsNoTracking() on l.IngredientId equals g.Id
                               join u in db.UnitMeasure.AsNoTracking() on l.UnitId equals u.Id into uu
                               from u in uu.DefaultIfEmpty()
                               where ids.Contains(l.MaterialIssueId) && !l.IsDeleted
                               select new { l.MaterialIssueId, l.IngredientId, g.Name, l.Quantity, l.UnitId, Unit = u != null ? u.Name ?? u.Code : null }).ToListAsync();
            var warehouses = await db.Warehouse.AsNoTracking().Where(w => issues.Select(i => i.WarehouseId).Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name ?? w.Code);
            var names = await CommonAccess.UserNamesAsync(db, issues.Select(i => i.CreatedBy));
            var orderIds = issues.Select(i => i.ProductionOrderId).Where(x => x != Guid.Empty).Distinct().ToList();
            var batches = await (from b in db.ProductionBatch.AsNoTracking()
                                 join o in db.ProductionOrder.AsNoTracking() on b.ProductionOrderId equals o.Id
                                 join d in db.Dish.AsNoTracking() on o.DishId equals d.Id into dd
                                 from d in dd.DefaultIfEmpty()
                                 join s in db.Shift.AsNoTracking() on o.ShiftId equals s.Id into ss
                                 from s in ss.DefaultIfEmpty()
                                 where orderIds.Contains(b.ProductionOrderId) && !b.IsDeleted
                                 select new { b.Id, b.ProductionOrderId, Number = b.BatchNumber ?? b.BatchNo, Dish = d != null ? d.Name : null, b.StartDate,
                                     ShiftCode = s != null ? s.Code : null, ShiftName = s != null ? s.Name : null }).ToListAsync();
            var result = new List<IssueExtraRequestModel>();
            foreach (var i in issues)
            {
                string? number = MaterialIssueService.BatchOf(i);
                var batch = number == null ? null : batches.FirstOrDefault(b => b.ProductionOrderId == i.ProductionOrderId && b.Number == number);
                var my = lines.Where(l => l.MaterialIssueId == i.Id).GroupBy(l => new { l.IngredientId, l.Name, l.UnitId, l.Unit })
                    .Select(g => new IssueExtraRequestLineModel { IngredientId = g.Key.IngredientId, IngredientName = g.Key.Name, Quantity = g.Sum(x => x.Quantity), UnitId = g.Key.UnitId, UnitName = g.Key.Unit }).ToList();
                string? note = i.Note;
                result.Add(new IssueExtraRequestModel
                {
                    Id = i.Id, IssueNumber = i.IssueNumber ?? i.IssueNo, Status = i.Status, StatusName = StatusName(i),
                    BatchId = batch?.Id, BatchNumber = number, DishName = batch?.Dish,
                    // KHO-FIX-2.1 b: ngày + ca của mẻ – màn Xuất cho bếp tách yêu cầu hôm nay / ngày khác.
                    BatchDate = batch?.StartDate.Date, ShiftCode = batch?.ShiftCode, ShiftName = batch?.ShiftName,
                    WarehouseId = i.WarehouseId, WarehouseName = warehouses.GetValueOrDefault(i.WarehouseId),
                    Items = string.Join(", ", my.Select(l => $"{l.IngredientName} {l.Quantity.ToString("#,##0.###", Vi)} {l.UnitName}".Trim())),
                    Reason = note == null ? null : ReasonRx.Match(note) is { Success: true } m ? m.Groups[1].Value.Trim() : null,
                    RejectReason = i.Status == MaterialIssueStatus.Cancelled && note != null && CancelRx.Match(note) is { Success: true } c ? c.Groups[1].Value.Trim() : null,
                    IsOverNorm = note?.Contains(MaterialIssueService.OverNormText) ?? false,
                    IsKitchenRequest = MaterialIssueService.IsKitchenRequest(i),
                    Kind = i.IssueKind, KindName = MaterialIssueKind.Label(i.IssueKind),
                    RequestedByName = i.CreatedBy is { } cb ? names.GetValueOrDefault(cb) : null,
                    RequestedAt = i.IssueDate, DoneAt = i.Status == MaterialIssueStatus.Draft ? null : i.ModifiedDate ?? i.IssueDate,
                    ListLine = my,
                });
            }
            return result;
        }

        /// <summary>Nhãn theo góc nhìn bếp: Nháp = "Chờ kho", Đã xuất, Hủy = "Kho không xuất".</summary>
        public static string StatusName(MaterialIssue i) => i.Status switch
        {
            MaterialIssueStatus.Draft => MaterialIssueService.IsKitchenRequest(i) ? "Chờ kho" : "Nháp",
            MaterialIssueStatus.Cancelled => MaterialIssueService.IsKitchenRequest(i) ? "Kho không xuất" : "Hủy",
            _ => MaterialIssueStatus.Label(i.Status),
        };
    }
}

using System.Globalization;
using System.Net;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XK-1 (D-195): xuất Bổ sung cho bếp (<c>IssueKind = EXTRA</c>) – kiểm mẻ + định mức (dùng chung bảng nguyên liệu của mẻ <see cref="MaterialBoardAsync"/>,
    /// cùng số "Cần / Đã xuất" với Bếp hôm nay – KBEP-1) và bếp "Xin xuất thêm" = phiếu Bổ sung Nháp chưa chọn lô, kho chọn lô rồi ghi sổ / hủy (Không xuất).
    /// Không bảng / cột mới (D-195 e – nơi lưu yêu cầu = phiếu xuất Nháp, ghi trong DECISIONS).
    /// </summary>
    public partial class ProductionBatchService
    {
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        private static string Num(decimal q) => q.ToString("#,##0.###", Vi);

        public async Task<BatchExtraCheckModel?> ExtraCheckAsync(Guid batchId, IEnumerable<(Guid IngredientId, decimal Quantity)> lines, Guid? excludeIssueId = null)
        {
            var board = await MaterialBoardAsync(batchId);
            if (board == null)
            {
                return null;
            }
            var db = _unitOfWork.DbContext;
            var batch = await db.ProductionBatch.AsNoTracking().FirstAsync(b => b.Id == batchId);
            var order = await db.ProductionOrder.AsNoTracking().FirstAsync(o => o.Id == batch.ProductionOrderId);
            var model = new BatchExtraCheckModel
            {
                BatchId = batch.Id, ProductionOrderId = order.Id, BatchNumber = Number(batch),
                OrderNumber = order.ProductionOrderNumber ?? order.ProductionOrderNo,
                CanIssue = board.CanIssue, BatchStatusName = ProductionBatchStatus.Label(board.BatchStatus),
            };
            decimal factor = 1m + Math.Max(_rules.Issue.ExtraWarnPercent, 0m) / 100m;
            var wanted = lines.Where(l => l.Quantity > 0).GroupBy(l => l.IngredientId).Select(g => (Id: g.Key, Qty: g.Sum(x => x.Quantity))).ToList();
            var names = await db.Ingredient.AsNoTracking().Where(i => wanted.Select(w => w.Id).Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
            // Đã xuất + đang Nháp (trừ chính phiếu đang sửa – UpdateDraft) + xin thêm: phiếu nháp chưa ghi sổ vẫn là hàng sẽ ra khỏi kho cho mẻ.
            var own = excludeIssueId is { } ex
                ? await db.MaterialIssueLine.AsNoTracking().Where(l => l.MaterialIssueId == ex && !l.IsDeleted).GroupBy(l => l.IngredientId).Select(g => new { g.Key, Qty = g.Sum(x => x.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Qty)
                : [];
            foreach (var (id, qty) in wanted)
            {
                var line = board.ListLine.FirstOrDefault(l => l.IngredientId == id);
                if (line == null)
                {
                    model.ListOver.Add($"{names.GetValueOrDefault(id)} (ngoài công thức của mẻ)");
                    continue;
                }
                decimal after = line.Issued + line.Draft - own.GetValueOrDefault(id) + qty;
                if (after > line.Required * factor)
                {
                    model.ListOver.Add($"{line.IngredientName} +{Num(after - line.Required)} {line.UnitName} (định mức {Num(line.Required)} {line.UnitName})");
                }
            }
            return model;
        }

        /// <summary>
        /// XK-1 (D-195 e): Bếp hôm nay › Nấu › "Xin xuất thêm" – mỗi kho xuất 1 phiếu Bổ sung Nháp (dòng chưa chọn lô – kho chọn lô FEFO khi "Lập phiếu xuất"),
        /// Ghi chú ghi số mẻ (như phiếu riêng của mẻ) + lý do. Lý do bắt buộc. Người xin không tự ghi sổ (ghi sổ cần Sửa <c>scm-issue</c>).
        /// </summary>
        public async Task<IResult<BatchIssueShortageResult>> RequestExtra(BatchExtraRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 3)
                {
                    return FailExtra(ConstantHelper.Message.IssueExtraReasonRequired);
                }
                var lines = (request.ListLine ?? []).Where(l => l.Quantity > 0).GroupBy(l => l.IngredientId).Select(g => g.Last()).ToList();
                if (lines.Count == 0)
                {
                    return FailExtra(ConstantHelper.Message.IssueNeedsLine);
                }
                var board = await MaterialBoardAsync(request.Id);
                if (board == null)
                {
                    return FailExtra(ConstantHelper.Message.BatchNotFound);
                }
                if (!board.CanIssue)
                {
                    return FailExtra($"Mẻ {board.BatchNumber} đang {ProductionBatchStatus.Label(board.BatchStatus)} – không xuất thêm nguyên liệu");
                }
                var db = _unitOfWork.DbContext;
                // Kho xuất: theo dòng gửi lên → kho gợi ý của nguyên liệu trong mẻ → kho có tồn khả dụng nhiều nhất.
                var plan = new List<(Guid Warehouse, MaterialIssueCreateLineRequest Line)>();
                var skipped = new List<string>();
                foreach (var req in lines)
                {
                    var line = board.ListLine.FirstOrDefault(l => l.IngredientId == req.IngredientId);
                    Guid? wh = req.WarehouseId ?? line?.WarehouseId;
                    var stock = await db.InventoryBalance.AsNoTracking()
                        .Where(b => !b.IsDeleted && b.IngredientId == req.IngredientId && b.AvailableQuantity > 0)
                        .GroupBy(b => new { b.WarehouseId, b.UnitId }).Select(g => new { g.Key.WarehouseId, g.Key.UnitId, Qty = g.Sum(x => x.AvailableQuantity) })
                        .OrderByDescending(x => x.Qty).ToListAsync();
                    wh ??= stock.FirstOrDefault()?.WarehouseId;
                    Guid? unit = line?.UnitId ?? stock.FirstOrDefault(s => s.WarehouseId == wh)?.UnitId
                        ?? await db.Ingredient.AsNoTracking().Where(i => i.Id == req.IngredientId).Select(i => i.BaseUnitId).FirstOrDefaultAsync();
                    string name = line?.IngredientName ?? await db.Ingredient.AsNoTracking().Where(i => i.Id == req.IngredientId).Select(i => i.Name).FirstOrDefaultAsync() ?? string.Empty;
                    if (wh == null || unit == null)
                    {
                        skipped.Add($"{name}: chưa có tồn ở kho nào – báo Mua hàng");
                        continue;
                    }
                    bool count = line?.IsCountUnit ?? (await ProductionRules.CountUnitIdsAsync(db)).Contains(unit.Value);
                    decimal q = count ? Math.Ceiling(req.Quantity) : ProductionRules.Ceil4(req.Quantity);
                    plan.Add((wh.Value, new MaterialIssueCreateLineRequest { IngredientId = req.IngredientId, Quantity = q, UnitId = unit }));
                }
                if (plan.Count == 0)
                {
                    return FailExtra(string.Join("; ", skipped));
                }
                var result = new BatchIssueShortageResult { ListSkipped = skipped };
                var warehouseNames = await db.Warehouse.AsNoTracking().Where(w => plan.Select(p => p.Warehouse).Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.Name ?? w.Code);
                foreach (var g in plan.GroupBy(p => p.Warehouse))
                {
                    var created = await _materialIssueService.CreateExtraRequestAsync(request.Id, g.Key, request.Reason!.Trim(), [.. g.Select(p => p.Line)]);
                    if (created.ResponseCode != Convert.ToInt32(HttpStatusCode.OK) || created.Data?.MaterialIssue == null)
                    {
                        return FailExtra(created.ResponseMessage ?? ConstantHelper.Message.InternalServer);
                    }
                    var mi = created.Data.MaterialIssue;
                    result.ListCreated.Add(new BatchMaterialIssueModel
                    {
                        Id = mi.Id, IssueNumber = mi.IssueNumber ?? mi.IssueNo, Status = mi.Status, StatusName = MaterialIssueStatus.Label(mi.Status),
                        WarehouseId = g.Key, WarehouseName = warehouseNames.GetValueOrDefault(g.Key), LineCount = g.Count(), At = mi.CreatedDate,
                    });
                }
                _unitOfWork.CommitTransaction();
                return Result<BatchIssueShortageResult>.Success(result, string.Format(ConstantHelper.Message.IssueExtraRequested, string.Join(", ", result.ListCreated.Select(c => c.WarehouseName))));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " RequestExtra: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }

            IResult<BatchIssueShortageResult> FailExtra(string message)
            {
                _unitOfWork.RollbackTransaction();
                return Result<BatchIssueShortageResult>.Fail(message);
            }
        }
    }
}
